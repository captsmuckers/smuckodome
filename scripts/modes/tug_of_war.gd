extends "res://scripts/modes/mode.gd"
## Teams. RED vs BLUE, one rope over a mud pit. Pull the flag past your line. Best of 3.
## A drum keeps the beat. Hold the rope (grab) and press Slap/Throw to HEAVE: on the beat it's strong,
## the whole crew on the same beat is huge, off the beat is a feeble tug. Space just jumps.
## Water balloons by each stump: let go, throw one, knock them off the rope.
## Use while holding the rope next to your stump tapes it there; next to theirs, rips their tape.
## On-beat heaves from the other team tear your tape loose.
## Every round: a 3 s countdown (players and rope frozen), then a ROUND_TIME clock; in its last SD_FROM s the
## win lines slide in from WIN_X to SD_WIN_X (sudden death), and at 0 the side the flag is on takes the round.
## (Review 3.6: one shared 180 s clock and no countdown before; the tow trucks of round 3 are gone.)

const SEGS := 25
const SEG_LEN := 0.8
const WIN_X := 5.0
const SD_WIN_X := 2.5          # the win lines slide in to here by the end of a round...
const SD_FROM := 15.0          # ...starting this many seconds before its end
const ROUND_TIME := 50.0       # per round (review 3.6 S1)
const COUNTDOWN := 3.0         # before every round: players and rope frozen
const TAPE_REACH := 3.0        # rope to stump for a tape (2.3 -> 3.0: the rope rests 2.5 m from it, review 3.6 S2)
const MUD_HALF := 3.0          # mud from -3 to +3: no footing, heaves count half
const STUMPS := [Vector3(-11.5, 0.5, -1.6), Vector3(11.5, 0.5, -1.6)]   # beside the rope, not in your way
const DRUM := Vector3(0, 0, -6.5)
const BEAT := 0.8              # seconds per drum beat (75 BPM)
const EARLY := 0.12            # a heave this early still counts as on the beat...
const LATE := 0.2              # ...or this late (a bit more: your press travels to the server)
const HEAVE_NOW := 0.4         # share of an on-beat heave that lands at once (the rest comes with the crew)
const OFF_BEAT := 0.08         # off-beat heave: a feeble tug
const FULL_CREW := 1.3         # the whole team (2+) on the beat: x1.3 on top
const YANK := 1.0              # metres a full beat moves an evenly-pulled rope
const YANK_TIME := 0.25
const LEG_DAMP := 840.0        # N per m/s: how hard a player's legs resist being dragged (player ACCEL * mass)
const LEASH_K := 5000.0        # N/m: legs-to-rope spring...
const LEASH_SLACK := 0.5
const GRIP := 4000.0           # ...capped above what legs can push, so you only slip off when knocked
const BIG_CREW := 3.0          # rope tension tops out at this many pullers a side (see _leash)
const TAPE_HP := 3             # on-beat heaves (per enemy player) it takes to tear a tape loose
const BALLOONS := 3            # balloons kept in each team's pile
const SPLASH := 1.8            # balloon splash radius: knocks people off the rope
const MALLET_UP := 1.2         # mallet swing (radians)

var rope: Array = []      # segment entities
var joints: Array = []
var flag_idx := SEGS / 2
var points := [0, 0]
var round_n := 1
var _pause := 0.0
var _prev_b := {}
var _heaved := {}         # peer -> beat index of their last heave (one heave per beat)
var _crew := [{}, {}]     # team -> {beat index: [peers on the beat]}
var _crew_last := ["", ""]  # team -> how the last beat went (HUD)
var _crew_ann := [0.0, 0.0]
var beats := {}           # peer -> on-beat heaves (award)
var crews := {}           # peer -> full-crew heaves
var soaks := {}           # peer -> people knocked off by their balloons
var tapes := {}
var rips := {}
var stumps: Array = []
var _tape := [{}, {}]     # team -> {"seg", "anchor", "hp"} while taped
var round_left := ROUND_TIME
var round_time := ROUND_TIME
var wins_needed := 2       # round wins that take the match (pre-match ROUNDS: best of 1 / 3 / 5)
var _countdown := COUNTDOWN
var _round_beats := [0, 0] # on-beat heaves per team this round (a dead-centre flag at the clock)
var win_lines: Array = []  # the two win-line markers (synced kinematics that slide in during sudden death)
var _balloons := [[], []]
var _drum_beat := -1
var _yanks: Array = []    # [signed power, time left]
var _on_rope_t := {}      # peer -> last time they held the rope (a splat knocks them off before we hear of it)
var mallet = null
var _clock := 0.0
var _winner := -1


func _init() -> void:
	cam_dist = 11.0
	cam_pitch = -28.0
	title = "TUG OF WAR"
	blurb = "Pull the flag past your line."
	time_left = -1.0   # (a clock per round: round_left)
	allow_tape = false   # the rope's tape is handled here (Use next to a stump); nothing else gets taped
	cam_focus = Vector3(0, 0, 0)


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


## Slot i of a team: pairs along the rope, one each side of it (8 a side fit: x 5.0 .. 8.3).
func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	var side := -1.0 if t == 0 else 1.0
	var i := idx / 2
	return Vector3(side * (5.0 + (i / 2 % 4) * 1.1), 1.3, (0.9 if i % 2 == 0 else -0.9) + randf_range(-0.1, 0.1))

# (no home_dir: the default side-on view sees the whole rope and both lines; payout_lab team_id_tug)


func build_static() -> void:
	wall_in(Vector3(-20, -5, -10), Vector3(20, 0, 10), 50.0)   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(40, 1, 20), Vector3(0, -0.5, 0), GRASS)
	var mud := Build.box(self, Vector3(MUD_HALF * 2.0, 0.06, 20), Vector3(0, 0.02, 0), Color(0.36, 0.25, 0.14))
	mud.set_meta("slippery", true)
	(mud as StaticBody3D).physics_material_override = PhysicsMaterial.new()
	(mud as StaticBody3D).physics_material_override.friction = 0.05
	# Wet puddles in the mud (visual only)
	for i in 7:
		var z := -8.0 + i * 2.6
		var x := sin(i * 2.3) * 1.6
		var c := Build.cyl(self, 0.6 + fmod(i * 0.37, 0.5), 0.02, Vector3(x, 0.06, z), Color(0.3, 0.24, 0.17), Vector3.ZERO, false)
		c.scale = Vector3(1.6, 1, 1)
	for t in 2:
		var side := -1.0 if t == 0 else 1.0
		# (the win lines are synced kinematics now, see server_start: they slide in during sudden death)
		Build.box(self, Vector3(0.12, 0.03, 20), Vector3(side * SD_WIN_X, 0.025, 0), TEAM_COLORS[t].darkened(0.45), Vector3.ZERO, false)
		Build.banner(self, TEAM_NAMES[t], Vector3(side * 12, 0, -9.4), TEAM_COLORS[t], 0.0, 110)
	# The drum (the mallet is a synced prop, see _make_drum)
	Build.box(self, Vector3(0.1, 0.1, 0.1), DRUM + Vector3(0, 0.05, 0), DARK_WOOD, Vector3.ZERO, false)
	Build.fence_wall(self, Vector3(40, 1.0, 0.2), Vector3(0, 0.5, -10))
	Build.fence_wall(self, Vector3(40, 1.0, 0.2), Vector3(0, 0.5, 10))
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 0), Vector2(20, 10), 16, "nwe")


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server.
static func settings() -> Array:
	return [
		{"use": "rounds", "applies": "level"},
		{"id": "round_time", "label": "ROUND TIME", "default": 50, "applies": "level", "choices": [[50, "50 S"], [90, "90 S"]],
			"help": "Each round's clock. In its last 15 s the lines slide in; at 0 the flag's side takes it."},
		{"use": "bots"},
	]


func server_start() -> void:
	round_time = float(setting("round_time"))
	round_left = round_time
	wins_needed = (int(setting("rounds")) + 1) / 2
	for t in 2:
		stumps.append(game.spawn("prop", STUMPS[t], {"shape": "cyl", "radius": 0.6, "height": 1.0, "color": DARK_WOOD, "model": "nature/stump_round",
			"frozen": true, "nograb": true, "fragility": 0.0, "mass": 500.0, "name": "%s stump" % TEAM_NAMES[t]}))
	_make_drum()
	_make_rope()
	for t in 2:
		_stock_balloons(t)
		win_lines.append(game.spawn("kinematic", Vector3(_side(t) * WIN_X, 0.03, 0), {"parts": [
			{"size": Vector3(0.3, 0.05, 20), "color": TEAM_COLORS[t], "nocol": true}]}))
	if Net.lab.begins_with("tug") and Net.lab not in ["tug_clock"]:
		_countdown = 0.0   # (the older labs start pulling at once)
	if Net.lab == "tug_clock":
		round_time = 18.0
		round_left = round_time


func _side(t: int) -> float:
	return -1.0 if t == 0 else 1.0


## Where the flag has to go this second: WIN_X, sliding in to SD_WIN_X over the last SD_FROM s.
func win_x() -> float:
	return lerpf(WIN_X, SD_WIN_X, clampf((SD_FROM - round_left) / SD_FROM, 0.0, 1.0))


func _freeze_round(on: bool) -> void:
	for p in players():
		p.frozen = on
	for s in rope:
		if is_instance_valid(s):
			s.freeze = on


func _make_drum() -> void:
	game.spawn("prop", DRUM + Vector3(0, 0.45, 0), {"parts": [
		{"shape": "cyl", "radius": 0.8, "height": 0.9, "color": Color(0.8, 0.15, 0.12)},
		{"shape": "cyl", "radius": 0.78, "height": 0.04, "offset": Vector3(0, 0.46, 0), "color": Color(0.96, 0.92, 0.8), "nocol": true},
		{"shape": "cyl", "radius": 0.83, "height": 0.08, "offset": Vector3(0, 0.4, 0), "color": Color(0.9, 0.75, 0.2), "nocol": true},
		{"shape": "cyl", "radius": 0.83, "height": 0.08, "offset": Vector3(0, -0.4, 0), "color": Color(0.9, 0.75, 0.2), "nocol": true},
	], "frozen": true, "nograb": true, "fragility": 0.0, "mass": 200.0, "name": "drum"})
	# Mallet: its origin is the pivot; the head hangs over the drum skin. Swung by _swing_mallet every tick.
	mallet = game.spawn("prop", DRUM + Vector3(1.3, 1.1, 0), {"parts": [
		{"shape": "cyl", "radius": 0.05, "height": 1.2, "offset": Vector3(-0.6, 0, 0), "rot": Vector3(0, 0, 90), "color": WOOD},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(-1.2, 0, 0), "color": WHITE},
	], "frozen": true, "nograb": true, "fragility": 0.0, "mass": 5.0, "name": "", "tug": "mallet"})


## Mallet angle for a beat phase (0..1, the hit at 0): lift slowly, slam at the end.
static func mallet_angle(ph: float) -> float:
	if ph < 0.7:
		return MALLET_UP * sin(ph / 0.7 * PI * 0.5)
	var f := (ph - 0.7) / 0.3
	return MALLET_UP * (1.0 - f * f)


func _swing_mallet() -> void:
	if mallet == null or not is_instance_valid(mallet):
		return
	var ph := fmod(_clock, BEAT) / BEAT
	mallet.global_transform = Transform3D(Basis(Vector3(0, 0, 1), -mallet_angle(ph)), DRUM + Vector3(1.3, 1.1, 0))
	var k := int(floor(_clock / BEAT))
	if k != _drum_beat:
		_drum_beat = k
		game.fx("impact_heavy", DRUM + Vector3(0, 1.0, 0), 0.8)


func _make_rope() -> void:
	for j in joints:
		if is_instance_valid(j):
			j.queue_free()
	joints.clear()
	for s in rope:
		if is_instance_valid(s):
			game.untape(s)
			game.despawn(s.eid)
	rope.clear()
	_tape = [{}, {}]
	var x0 := -(SEGS - 1) * SEG_LEN * 0.5
	for i in SEGS:
		var parts: Array = [{"shape": "cyl", "radius": 0.11, "height": SEG_LEN, "rot": Vector3(0, 0, 90), "color": Color(0.85, 0.75, 0.5)}]
		if i == flag_idx:
			parts.append({"shape": "cyl", "radius": 0.03, "height": 1.2, "offset": Vector3(0, 0.6, 0), "color": WHITE, "nocol": true})
			parts.append({"size": Vector3(0.6, 0.4, 0.03), "offset": Vector3(0.3, 1.0, 0), "color": Color(1, 0.9, 0.1), "nocol": true})
		# "tool" routes Slap/Throw (and Use) to this mode instead of throwing the rope; "rope" lets clients spot it.
		var seg = game.spawn("prop", Vector3(x0 + i * SEG_LEN, 0.15, 0), {"parts": parts, "mass": 4.0, "fragility": 0.0,
			"damp": 0.3, "adamp": 2.0, "friction": 0.6, "tool": "rope", "rope": i, "name": "the rope"})
		seg.set_meta("rope", i)
		seg.set_meta("haul", true)
		rope.append(seg)
	for i in SEGS - 1:
		var j := PinJoint3D.new()
		add_child(j)
		j.global_position = Vector3(x0 + (i + 0.5) * SEG_LEN, 0.15, 0)
		j.node_a = j.get_path_to(rope[i])
		j.node_b = j.get_path_to(rope[i + 1])
		joints.append(j)


func _pile_spot(t: int, n: int) -> Vector3:
	return Vector3(_side(t) * (12.6 + (n % 2) * 0.5), 0.3, 2.2 + n * 0.55)


## Keep BALLOONS on each pile. Only balloons lying on the pile count (review 3.6 S3: held or thrown ones used
## to block the restock).
func _stock_balloons(t: int) -> void:
	var live: Array = []
	for id in _balloons[t]:
		var e = game.entities.get(id)
		if e != null and is_instance_valid(e) and int(e.get_meta("grabbers", 0)) == 0 and e.global_position.distance_to(_pile_spot(t, 1)) < 1.8:
			live.append(id)
	_balloons[t] = live
	var colors := [Color(0.3, 0.75, 1.0), Color(1.0, 0.45, 0.75), Color(0.5, 1.0, 0.5)]
	for n in BALLOONS:
		if _balloons[t].size() >= BALLOONS:
			break
		var taken := false
		for id in _balloons[t]:
			if game.entities[id].global_position.distance_to(_pile_spot(t, n)) < 0.35:
				taken = true
		if taken:
			continue
		var b = game.spawn("prop", _pile_spot(t, n), {"parts": [
			{"shape": "sphere", "radius": 0.22, "color": colors[n % 3]},
			{"shape": "sphere", "radius": 0.05, "offset": Vector3(0, 0.22, 0), "color": colors[n % 3].darkened(0.3), "nocol": true},
		], "mass": 1.0, "fragility": 0.0, "splat": true, "name": "water balloon", "bounce": 0.0, "balloon": true})
		_balloons[t].append(b.eid)


func _start_round() -> void:
	_make_rope()
	for p in players():
		respawn(p, spawn_point(p.peer_id, _slot_of(p)))
	_heaved.clear()
	_crew = [{}, {}]
	round_left = round_time
	_round_beats = [0, 0]
	_countdown = COUNTDOWN
	_freeze_round(true)
	game.announce("ROUND %d" % round_n, true)


func _slot_of(p) -> int:
	var mates := team_players(p.team)
	return maxi(0, mates.find(p)) * 2


# ------------------------------------------------------------------ heave / tape

func _held_rope(p):
	var seg = p.grab_target
	if seg == null or not is_instance_valid(seg) or not seg.has_meta("rope"):
		return null
	return seg


func _heave(p, seg) -> void:
	var t: int = p.team
	var k := int(round(_clock / BEAT))
	var off := _clock - k * BEAT
	if int(_heaved.get(p.peer_id, -99)) == k:
		return   # one heave per beat: mashing doesn't help
	_heaved[p.peer_id] = k
	var size := maxi(1, team_players(t).size())
	var w := 0.5 if absf(p.global_position.x) < MUD_HALF else 1.0   # no footing in the mud
	if off >= -EARLY and off <= LATE:
		beats[p.peer_id] = beats.get(p.peer_id, 0) + 1
		_round_beats[t] += 1
		var c: Dictionary = _crew[t]
		if not c.has(k):
			c[k] = {}
		c[k][p.peer_id] = w
		_yank(t, HEAVE_NOW * w / size)
		game.fx("poof", seg.global_position, 0.5)
	else:
		_yank(t, OFF_BEAT * w / size)
		game.fx("tape", seg.global_position, 0.4)


## The whole rope lurches toward team t: every segment and everyone holding it gets the same push
## (spread over YANK_TIME), so nothing inside the chain strains. power 1.0 = about YANK metres of rope.
func _yank(t: int, power: float) -> void:
	if power > 0.0:
		_yanks.append([(-1.0 if t == 0 else 1.0) * power, YANK_TIME])


func _apply_yanks(dt: float) -> void:
	if _yanks.is_empty():
		return
	var bodies: Array = []
	var m := 0.0
	var holders := 0
	for s in rope:
		if is_instance_valid(s):
			bodies.append(s)
			m += s.mass
	for p in players():
		if _held_rope(p) != null:
			bodies.append(p)
			m += p.mass
			holders += 1
	var pw := 0.0
	for y in _yanks:
		var step := minf(dt, y[1])
		pw += y[0] * step / YANK_TIME
		y[1] -= step
	_yanks = _yanks.filter(func(y): return y[1] > 0.0)
	if m <= 0.0:
		return
	# Every player's legs damp the rope by LEG_DAMP; this total impulse moves it about YANK * power metres.
	var dv := pw * YANK * LEG_DAMP * maxi(2, holders) / m
	for body in bodies:
		body.apply_central_impulse(Vector3(dv * body.mass, 0, 0))


## After a beat's window closes, the crew bonus lands: power grows with the square of the share of
## the team that hit it, so one person alone barely moves a big rope and a full crew is a WHUMP.
func _resolve_crews() -> void:
	for t in 2:
		var c: Dictionary = _crew[t]
		for k in c.keys():
			if _clock < k * BEAT + LATE + 0.02:
				continue
			var on: Dictionary = c[k]
			c.erase(k)
			var size := maxi(1, team_players(t).size())
			var n := on.size()
			var share := 0.0
			for pid in on:
				share += float(on[pid])
			share /= size
			var full := size >= 2 and n >= size
			var power := share * share * (FULL_CREW if full else 1.0) - HEAVE_NOW * share
			_crew_last[t] = "%d/%d on the beat%s" % [n, size, "  FULL CREW!" if full else ""]
			_yank(t, power)
			_tear_tape(1 - t, n, on.keys()[0])
			if full:
				for pid in on:
					crews[pid] = crews.get(pid, 0) + 1
				var flag = rope[flag_idx] if flag_idx < rope.size() and is_instance_valid(rope[flag_idx]) else null
				if flag != null:
					game.fx("boom", flag.global_position + Vector3.UP * 0.8, 0.3 + n * 0.1)
				if _clock - _crew_ann[t] > 3.0:
					_crew_ann[t] = _clock
					game.announce("FULL CREW!")


## Your legs pull the rope: walking away from your grip turns into rope tension (the grab alone slips).
## A smaller team pulls harder per head, so 2 can hold 3 (heaving in sync still decides it).
func _leash(dt: float) -> void:
	var sizes := [team_players(0).size(), team_players(1).size()]
	var big := maxi(sizes[0], sizes[1])
	for p in players():
		var seg = _held_rope(p)
		if seg == null:
			continue
		_on_rope_t[p.peer_id] = _clock
		var gp: Vector3 = seg.to_global(p.grab_local)
		var hold: Vector3 = p.global_position + p.facing * 0.9 + Vector3.UP * 0.45
		var d := gp - hold
		d.y = 0.0
		var dist := d.length()
		if dist < LEASH_SLACK:
			continue
		var f := d / dist * minf((dist - LEASH_SLACK) * LEASH_K, GRIP)
		p.apply_central_force(f)
		# Each team's grips add up to min(the bigger team, BIG_CREW) pullers: a smaller team pulls harder per
		# head (2 can hold 3), and big crews (6-8 a side) don't stretch the rope's pin joints apart.
		var mine := float(sizes[p.team]) if p.team >= 0 and sizes[p.team] > 0 else 1.0
		seg.apply_central_force(-f * minf(float(big), BIG_CREW) / mine)


## On-beat heaves from the other team tear at a tape.
func _tear_tape(t: int, n: int, by: int) -> void:
	var tp: Dictionary = _tape[t]
	if tp.is_empty() or n <= 0:
		return
	tp["hp"] = int(tp["hp"]) - n
	if tp["hp"] <= 0:
		var seg = tp["seg"]
		_tape[t] = {}
		if is_instance_valid(seg):
			game.untape(seg)
		rips[by] = rips.get(by, 0) + 1
		game.announce("*RRRIP*")


func _use(p, seg) -> void:
	var t: int = p.team
	# Holding a taped bit of rope: rip it off (yours or theirs).
	for tt in 2:
		var tp: Dictionary = _tape[tt]
		if not tp.is_empty() and tp["seg"] == seg:
			_tape[tt] = {}
			game.untape(seg, p.peer_id)
			return
	# Next to their anchor? Rip whatever they taped there.
	var theirs: Dictionary = _tape[1 - t]
	if not theirs.is_empty() and is_instance_valid(theirs["anchor"]) and p.global_position.distance_to(theirs["anchor"].global_position) < TAPE_REACH:
		_tape[1 - t] = {}
		if is_instance_valid(theirs["seg"]):
			game.untape(theirs["seg"], p.peer_id)
		return
	var anchor = _anchor_near(t, seg.global_position)
	if anchor == null:
		return
	if not _tape[t].is_empty():
		var old = _tape[t]["seg"]
		if is_instance_valid(old):
			game.untape(old)
	game.tape(seg, anchor, p.peer_id)
	var size := maxi(1, team_players(1 - t).size())
	_tape[t] = {"seg": seg, "anchor": anchor, "hp": TAPE_HP * size}


func _anchor_near(t: int, at: Vector3):
	if t < stumps.size() and is_instance_valid(stumps[t]):
		var s: Vector3 = stumps[t].global_position
		if Vector2(at.x - s.x, at.z - s.z).length() < TAPE_REACH:
			return stumps[t]
	return null


# ------------------------------------------------------------------ server

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	_swing_mallet()
	_lab(dt)
	if _winner >= 0:
		return
	if _pause > 0.0:
		_pause -= dt
		if _pause <= 0.0:
			_start_round()
		return
	if _countdown > 0.0:
		_countdown -= dt
		_freeze_round(_countdown > 0.0)
		if _countdown <= 0.0:
			game.announce("PULL!", true)
		return
	round_left = maxf(0.0, round_left - dt)
	for t in win_lines.size():
		if is_instance_valid(win_lines[t]):
			win_lines[t].global_position = Vector3(_side(t) * win_x(), 0.03, 0)
	for p in players():
		var b: int = game.inputs.get(p.peer_id, {}).get("b", 0)
		var pressed: int = b & ~int(_prev_b.get(p.peer_id, 0))
		_prev_b[p.peer_id] = b
		var seg = _held_rope(p)
		if seg == null or p.team < 0:
			continue
		if pressed & 4:
			_heave(p, seg)
		if pressed & 8:
			_use(p, seg)
	_leash(dt)
	_resolve_crews()
	_apply_yanks(dt)
	if int(_clock * 2.0) % 4 == 0:
		for t in 2:
			_stock_balloons(t)
	# Score
	var flag = rope[flag_idx] if flag_idx < rope.size() else null
	if flag != null and is_instance_valid(flag):
		var fx: float = flag.global_position.x
		var t := -1
		var wx := win_x()
		if fx < -wx:
			t = 0
		elif fx > wx:
			t = 1
		elif round_left <= 0.0:
			# the clock: the side the flag is on; dead centre: more on-beat heaves this round, then a coin
			if absf(fx) > 0.02:
				t = 0 if fx < 0.0 else 1
			elif _round_beats[0] != _round_beats[1]:
				t = 0 if _round_beats[0] > _round_beats[1] else 1
			else:
				t = randi() % 2
		if t >= 0:
			points[t] += 1
			game.announce("%s TAKES ROUND %d" % [TEAM_NAMES[t], round_n], true)
			game.fx("boom", flag.global_position, 0.8)
			round_n += 1
			if points[t] >= wins_needed:
				_winner = t
			else:
				_pause = 2.0


func on_player_fell(p) -> void:
	respawn(p, spawn_point(p.peer_id, _slot_of(p)))


func on_prop_fell(prop) -> void:
	if rope.has(prop):
		_pause = 0.1  # rope got yeeted, re-rack it
		return
	super.on_prop_fell(prop)


func on_splat(prop, body) -> void:
	if not prop.data.get("balloon", false):
		return
	var who: int = prop.get_meta("last_toucher", 0)
	var thrower = game.players_by_peer.get(who)
	game.fx("splash", prop.global_position, 1.0)
	for p in players():
		if p.global_position.distance_to(prop.global_position) > SPLASH and p != body:
			continue
		if thrower != null and p.team == thrower.team:
			continue   # enemies only (review 3.6 S3)
		var was_on: bool = _clock - float(_on_rope_t.get(p.peer_id, -9.0)) < 0.1
		p.knock(0.9)   # soaked: lets go of everything
		if was_on and who != 0 and (thrower == null or thrower.team != p.team):
			soaks[who] = soaks.get(who, 0) + 1


func on_tape(_a, _b, by := 0) -> void:
	if by != 0:
		tapes[by] = tapes.get(by, 0) + 1


func on_untape(_a, by: int) -> void:
	rips[by] = rips.get(by, 0) + 1


func is_over() -> bool:
	if _winner >= 0 and Net.lab == "tug_bots":
		_tug_bots_end()
	return _winner >= 0


## tug_bots: decided by pulling (not just the clock coin), mostly on the beat, crews on the rope, balloons thrown.
func _tug_bots_end() -> void:
	lab_m["winner"] = _winner
	lab_m["rounds"] = round_n - 1
	lab_m["points"] = points
	lab_m["rope_share"] = float(lab_m.get("held_frames_total", 0)) / maxf(1.0, float(lab_m.get("frames", 0)))
	lab_m.erase("held_frames_total")
	lab_m.erase("frames")
	lab_m.erase("flag_each_s")
	_lab_done(_winner >= 0 and int(lab_m.get("on_beat", 0)) > 40 and float(lab_m.rope_share) > 0.6 and _lab_throws >= 1)


func _flag_x() -> float:
	var flag = rope[flag_idx] if flag_idx < rope.size() else null
	return flag.global_position.x if flag != null and is_instance_valid(flag) else 0.0


func hud() -> Dictionary:
	# Owner HUD rule: the round clock and the score, nothing else (the beat bar is drawn by _ready()).
	var center := "%d" % ceili(_countdown) if _countdown > 0.0 and _winner < 0 and _pause <= 0.0 else ""
	return {"title": title, "timer": round_left if _winner < 0 else -1.0, "lines": [], "center": center,
		"chips": "RED %d - %d BLUE" % [points[0], points[1]]}


func results_text() -> String:
	var lines: Array = ["TUG OF WAR", ""]
	var w := _winner
	var how := ""
	if w < 0:
		w = 0 if points[0] > points[1] else (1 if points[1] > points[0] else -1)
	if w >= 0:
		var names: Array = []
		for pid in teams:
			if teams[pid] == w and game.players_by_peer.has(pid):
				names.append(pname_of(pid))
		lines.append("%s WINS %d-%d%s" % [TEAM_NAMES[w], points[w], points[1 - w], how])
		note_all(team_ids(w), "Won tug of war")
		lines.append(", ".join(PackedStringArray(names)))
	else:
		lines.append("A DRAW. Everyone is covered in mud for nothing.")
	lines.append("")
	award(lines, beats, "Drum major: %s (%d heaves on the beat)")
	award(lines, crews, "Heave captain: %s (%d full-crew heaves)")
	award(lines, soaks, "Water bomber: %s (soaked %d off the rope)")
	award(lines, tapes, "Rules lawyer: %s (taped the rope %d times)", "shame")
	award(lines, rips, "Tape ripper: %s (%d)")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ client: prompt + drum beat bar

## What the local player is holding, judged from synced positions (clients don't know grab targets).
func _held_kind(p) -> String:
	if not (int(p.net_flags) & 1):
		return ""
	var hand: Vector3 = p.global_position + (-p.global_basis.z) * 0.9 + Vector3.UP * 0.2
	var best := ""
	var bd := 1.3
	for e in game.entities.values():
		if not is_instance_valid(e) or e.get("data") == null or e.has_meta("is_player"):
			continue
		var kind := "rope" if e.data.has("rope") else ("balloon" if e.data.get("balloon", false) else "")
		if kind == "":
			continue
		var d: float = e.global_position.distance_to(hand)
		if d < bd:
			bd = d
			best = kind
	return best


func prompt_for(p) -> String:
	var kind := _held_kind(p)
	if kind == "rope":
		var parts: Array = ["{slap} HEAVE on BOOM"]
		var t: int = p.team
		if t >= 0:
			var mine: Vector3 = STUMPS[t]
			var theirs: Vector3 = STUMPS[1 - t]
			if p.global_position.distance_to(theirs) < TAPE_REACH + 0.5:
				parts.append("{use} rip tape")
			elif p.global_position.distance_to(mine) < TAPE_REACH + 0.5:
				parts.append("{use} tape rope")
		parts.append("{grab} let go: drop")
		return "=" + "    ".join(PackedStringArray(parts))
	if kind == "balloon":
		return "={slap} throw    {grab} let go: drop"
	return ""


var _ui: CanvasLayer
var _track: ColorRect
var _target: ColorRect
var _notes: Array = []
var _fb: Label
var _fb_t := 0.0
var _since := 0.0         # seconds since the last BOOM (clients: local estimate)
var _mallet_up := false
var _flash := 0.0


func _ready() -> void:
	if Net.dedicated:
		return
	_ui = CanvasLayer.new()
	_ui.layer = 2
	add_child(_ui)
	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_CENTER_TOP)
	root.position = Vector2(0, 118)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(root)
	_track = ColorRect.new()
	_track.color = Color(0, 0, 0, 0.35)
	_track.size = Vector2(440, 8)
	_track.position = Vector2(-220, 16)
	root.add_child(_track)
	for i in 4:
		var n := ColorRect.new()
		n.color = Color(1, 0.85, 0.3, 0.9)
		n.size = Vector2(10, 30)
		root.add_child(n)
		_notes.append(n)
	_target = ColorRect.new()
	_target.size = Vector2(40, 40)
	_target.pivot_offset = Vector2(20, 20)
	_target.position = Vector2(-20, 0)
	root.add_child(_target)
	var lbl := Label.new()
	lbl.text = "BOOM"
	lbl.add_theme_font_size_override("font_size", 14)
	lbl.add_theme_color_override("font_color", Color(0.1, 0.05, 0.0))
	lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	lbl.size = Vector2(40, 40)
	_target.add_child(lbl)
	_fb = Label.new()
	_fb.add_theme_font_size_override("font_size", 26)
	_fb.add_theme_constant_override("outline_size", 6)
	_fb.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	_fb.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_fb.size = Vector2(400, 34)
	_fb.position = Vector2(-200, 44)
	root.add_child(_fb)


func _process(dt: float) -> void:
	if _ui == null or game == null:
		return
	_track_beat(dt)
	var ph := clampf(_since / BEAT, 0.0, 1.0)
	# Notes slide in from both sides and meet the target on the BOOM (two beats visible each side).
	for i in 4:
		var n: ColorRect = _notes[i]
		var lead := float(i / 2)          # 0: the next beat, 1: the one after
		var dist := (1.0 - ph + lead) * 105.0
		var s := -1.0 if i % 2 == 0 else 1.0
		n.position = Vector2(s * dist - 5.0, 5)
		n.modulate.a = 1.0 if lead == 0.0 else 0.45
	_flash = maxf(0.0, _flash - dt * 4.0)
	_target.color = Color(1, 0.85, 0.3).lerp(Color(1, 1, 1), _flash)
	_target.scale = Vector2.ONE * (1.0 + _flash * 0.45)
	var me = game.players_by_peer.get(Net.my_id()) if multiplayer.has_multiplayer_peer() else null
	if me != null and is_instance_valid(me) and Input.is_action_just_pressed("slap") and _held_kind(me) == "rope":
		var off := _since if _since < BEAT * 0.5 else _since - BEAT
		if off >= -EARLY and off <= LATE:
			_feedback("ON THE BEAT!", Color(0.5, 1, 0.4))
		elif off < 0.0:
			_feedback("too early", Color(0.8, 0.8, 0.8))
		else:
			_feedback("too late", Color(0.8, 0.8, 0.8))
	_fb_t = maxf(0.0, _fb_t - dt)
	_fb.modulate.a = clampf(_fb_t * 2.0, 0.0, 1.0)


func _feedback(text: String, c: Color) -> void:
	_fb.text = text
	_fb.add_theme_color_override("font_color", c)
	_fb_t = 0.8


## Keep a local beat clock. The host reads the real one; clients run their own and correct it on the
## mallet's slam (seen ~0.07 s late through snapshot smoothing).
func _track_beat(dt: float) -> void:
	if game.is_server:
		var prev := _since
		_since = fmod(_clock, BEAT)
		if _since < prev:
			_flash = 1.0
		return
	_since += dt
	if _since >= BEAT:
		_since -= BEAT
		_flash = 1.0
	var m = mallet
	if m == null or not is_instance_valid(m):
		mallet = null
		for e in game.entities.values():
			if is_instance_valid(e) and e.get("data") != null and e.data.get("tug", "") == "mallet":
				mallet = e
				break
		m = mallet
	if m == null:
		return
	var ang: float = -m.global_basis.get_euler().z
	if ang > MALLET_UP * 0.5:
		_mallet_up = true
	elif _mallet_up and ang < MALLET_UP * 0.2:
		_mallet_up = false
		if _since > BEAT * 0.5:
			_flash = 1.0   # our clock was running slow: the BOOM is now
		_since = 0.07


# ------------------------------------------------------------------ headless tests
## --lab=tug       3v3: BLUE heaves together on the beat, RED mashes off the beat. BLUE should take it.
## --lab=tug_1v1   1v1: 6 s of plain pulling (should hold near the middle), then RED heaves on the beat and wins.
## --lab=tug_2v3   2 vs 3: plain pulling holds (small-team handicap), then the 2 heave in sync and win.
## --lab=tug_even  3v3, both full crews on the beat: a real fight (no instant win).
## --lab=tug_balloon  BLUE dummy holds the rope; the host throws a balloon from RED's pile and soaks them off it.
## --lab=tug_tape  rope dragged to RED's stump, host tapes it; BLUE heaves on the beat and tears it loose.

var _dummies: Array = []
var _lab_x := 0.0
var _lab_throws := 0


func _lab_team(n_red: int, n_blue: int, wide := false) -> void:
	var me = game.players_by_peer.get(1)
	teams[1] = 0
	me.team = 0
	var k := 0
	for t in 2:
		var n := (n_red - 1) if t == 0 else n_blue
		for i in n:
			var pid := 900 + k
			teams[pid] = t
			var side := -1.0 if t == 0 else 1.0
			var slot := i + (1 if t == 0 else 0)
			var at := Vector3(side * (5.0 + slot * 1.6), 1.3, 0.9)
			if wide:
				at = Vector3(side * (5.0 + (slot / 2) * 1.1), 1.3, 0.9 if slot % 2 == 0 else -0.9)
			_dummies.append(game.spawn("player", at, {"peer": pid, "name": "D%d" % k,
				"color": Color.GRAY, "team": t, "hat": TEAM_COLORS[t]}))
			k += 1
	respawn(me, Vector3(-5.0, 1.3, 0.9))


func _lab_pull(p, heave: String) -> void:
	var side := -1.0 if p.team == 0 else 1.0
	var b := 2
	var ph := fmod(_clock, BEAT)
	match heave:
		"beat":
			if ph < 0.05:
				b |= 4
		"mash":
			if fmod(_clock, 0.3) < 0.05:
				b |= 4
	var m := Vector2(0, -signf(p.global_position.z)) if _clock < 0.4 or (Net.lab == "tug_8v8" and _clock < 0.6) else Vector2(side, 0)
	if Net.lab == "tug_8v8" and _held_rope(p) == null:
		# not on the rope yet: step to it and grab again (a grab is a press)
		m = Vector2(0, -signf(p.global_position.z)) * 0.6
		if fmod(_clock + p.peer_id * 0.07, 0.5) < 0.05:
			b = 0
	game.inputs[p.peer_id] = {"m": m, "b": b}
	if _held_rope(p) != null:
		lab_m["held_frames"] = lab_m.get("held_frames", 0) + 1


func _lab_common() -> void:
	var gap := 0.0
	for i in rope.size() - 1:
		if is_instance_valid(rope[i]) and is_instance_valid(rope[i + 1]):
			gap = maxf(gap, rope[i].global_position.distance_to(rope[i + 1].global_position))
	lab_m["max_seg_gap"] = maxf(lab_m.get("max_seg_gap", 0.0), gap)
	lab_m["flag_x"] = _flag_x()
	if fmod(_clock, 1.0) < 1.0 / 60.0:
		lab_m["flag_each_s"] = str(lab_m.get("flag_each_s", "")) + "%.1f " % _flag_x()
	lab_m["points"] = points
	lab_m["on_beat"] = beats.values().reduce(func(a, c): return a + c, 0)
	lab_m["full_crew"] = crews.values().reduce(func(a, c): return a + c, 0)


func _lab_done(ok: bool) -> void:
	lab_m["t"] = _clock
	lab_m["ok"] = ok
	lab_report()


func _lab(_dt: float) -> void:
	if not Net.lab.begins_with("tug"):
		return
	var me = game.players_by_peer.get(1)
	var all: Array = []
	match Net.lab:
		"tug_bots":
			# 3v3, every player (the host too) is a bot (bot_input): a whole best of 3 must be decided by pulling
			if _dummies.is_empty():
				_lab_team(3, 3)
			for p in _dummies + [me]:
				game.inputs[p.peer_id] = bot_input(p.peer_id, _clock)
			_lab_common()
			var hv := 0
			for q in _dummies + [me]:
				if _held_rope(q) != null:
					hv += 1
			lab_m["held_frames_total"] = int(lab_m.get("held_frames_total", 0)) + hv
			lab_m["frames"] = int(lab_m.get("frames", 0)) + _dummies.size() + 1
			lab_m["soaks"] = soaks.values().reduce(func(a, c): return a + c, 0)
			lab_m["throws"] = _lab_throws
			if _clock > 240.0:
				_tug_bots_end()
		"tug", "tug_even":
			if _dummies.is_empty():
				_lab_team(3, 3)
			all = _dummies + [me]
			for p in all:
				var mode := "beat" if p.team == 1 or Net.lab == "tug_even" else "mash"
				_lab_pull(p, mode if _clock > 3.0 else "")
			_lab_common()
			if Net.lab == "tug":
				if points[0] + points[1] > 0 or _clock > 25.0:
					_lab_done(points == [0, 1] and lab_m["max_seg_gap"] < 1.3)
			else:
				lab_m["max_abs_flag"] = maxf(lab_m.get("max_abs_flag", 0.0), absf(_flag_x()))
				if points[0] + points[1] > 0 or _clock > 15.0:
					lab_m["t_first_point"] = _clock if points[0] + points[1] > 0 else -1.0
					_lab_done(_clock > 8.0 and lab_m["max_seg_gap"] < 1.3)
		"tug_8v8":
			# 16 players: everyone gets a grip on the 20 m rope, two full crews heave; the rope holds together
			if _dummies.is_empty():
				_lab_team(8, 8, true)
			all = _dummies + [me]
			for p in all:
				_lab_pull(p, "beat" if _clock > 3.0 else "")
			_lab_common()
			var held := 0
			for p in all:
				if _held_rope(p) != null:
					held += 1
			lab_m["holding"] = maxi(int(lab_m.get("holding", 0)), held)
			if points[0] + points[1] > 0 or _clock > 15.0:
				_lab_done(int(lab_m["holding"]) >= 14 and lab_m["max_seg_gap"] < 1.3)
		"tug_clock":
			# the round flow: a frozen countdown, then an 18 s round (lab) with both pulling evenly and nobody
			# heaving; the win lines slide in and the clock gives the round to the flag's side.
			if _dummies.is_empty():
				_lab_team(1, 1)
				lab_m["_x0"] = me.global_position.x
				lab_m["_seg0"] = rope[0].global_position.x
			all = _dummies + [me]
			for p in all:
				_lab_pull(p, "")
			if _countdown > 0.0 and _clock > 0.5:
				game.inputs[1] = {"m": Vector2(-1, 0), "b": 2}
				lab_m["moved_in_countdown"] = absf(me.global_position.x - float(lab_m["_x0"]))
				lab_m["rope_moved_in_countdown"] = absf(rope[0].global_position.x - float(lab_m["_seg0"]))
				lab_m["frozen"] = me.frozen
			if _countdown <= 0.0:
				lab_m["min_win_x"] = minf(float(lab_m.get("min_win_x", 99.0)), win_x())
				lab_m["round_left"] = round_left
			_lab_common()
			if points[0] + points[1] > 0 or _clock > 40.0:
				lab_m["scored_at_left"] = round_left
				_lab_done(points[0] + points[1] == 1 and bool(lab_m.get("frozen", false)) and float(lab_m.get("moved_in_countdown", 9.0)) < 0.05 \
					and float(lab_m.get("rope_moved_in_countdown", 9.0)) < 0.01 and float(lab_m["min_win_x"]) < WIN_X)
		"tug_2v3":
			# 2 RED vs 3 BLUE, nobody heaves for 8 s (the handicap should hold it), then RED heaves in sync.
			if _dummies.is_empty():
				_lab_team(2, 3)
			all = _dummies + [me]
			for p in all:
				_lab_pull(p, "beat" if p.team == 0 and _clock > 8.0 else "")
			_lab_common()
			if _clock > 1.5 and _clock < 8.0:
				lab_m["pull_drift"] = maxf(lab_m.get("pull_drift", 0.0), absf(_flag_x()))
			if points[0] + points[1] > 0 or _clock > 25.0:
				lab_m["t_heaving"] = _clock - 8.0
				_lab_done(points == [1, 0] and lab_m.get("pull_drift", 9.0) < 2.0)
		"tug_1v1":
			if _dummies.is_empty():
				_lab_team(1, 1)
			for p in _dummies + [me]:
				_lab_pull(p, "beat" if p == me and _clock > 7.0 else "")
			_lab_common()
			if _clock > 1.5 and _clock < 7.0:
				lab_m["pull_drift"] = maxf(lab_m.get("pull_drift", 0.0), absf(_flag_x()))
			if points[0] + points[1] > 0 or _clock > 25.0:
				lab_m["t_heaving"] = _clock - 7.0
				_lab_done(points == [1, 0] and lab_m.get("pull_drift", 9.0) < 2.0)
		"tug_balloon":
			if _dummies.is_empty():
				_lab_team(2, 1)
				respawn(me, Vector3(-11.6, 1.3, 2.2))
			var d = _dummies[1]
			_lab_pull(_dummies[0], "")
			_lab_pull(d, "")
			var to_d: Vector3 = d.global_position - me.global_position
			to_d.y = 0.0
			if lab_m.has("thrown_at"):
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
				if _held_rope(d) == null and not lab_m.has("knocked_off_at"):
					lab_m["knocked_off_at"] = _clock
			elif me.grab_target == null:
				# reach for a balloon in RED's pile
				var bl = null
				for id in _balloons[0]:
					bl = game.entities.get(id)
					if bl != null:
						break
				var to: Vector3 = (bl.global_position - me.global_position) if bl != null else Vector3(-1, 0, 0)
				to.y = 0.0
				game.inputs[1] = {"m": Vector2(to.x, to.z).normalized() * (0.5 if to.length() > 0.8 else 0.0), "b": 2, "a": to.normalized()}
			else:
				lab_m["holding_balloon"] = bool(me.grab_target.data.get("balloon", false))
				if to_d.length() > 10.0:
					game.inputs[1] = {"m": Vector2(to_d.x, to_d.z).normalized(), "b": 2, "a": to_d.normalized()}
					lab_m["_stop"] = _clock
				elif _clock < float(lab_m.get("_stop", 0.0)) + 0.8:
					game.inputs[1] = {"m": Vector2.ZERO, "b": 2, "a": to_d.normalized()}
				else:
					# lob for the range: throws go 7 m/s flat and (3.5 + 8 * aim.y) m/s up
					var r := to_d.length() - 0.9
					var sy := clampf((r * 9.8 / 14.0 - 3.5) / 8.0, -0.3, 0.8)
					var fl := to_d.normalized() * sqrt(1.0 - sy * sy)
					game.inputs[1] = {"m": Vector2.ZERO, "b": 2 | 4, "a": Vector3(fl.x, sy, fl.z)}
					lab_m["thrown_at"] = _clock
					lab_m["throw_dist"] = to_d.length()
					lab_m["dummy_on_rope"] = _held_rope(d) != null
			if _clock > 12.0 or (lab_m.has("thrown_at") and _clock > lab_m["thrown_at"] + 3.0):
				lab_m["soaks"] = soaks.get(1, 0)
				_lab_done(lab_m.get("dummy_on_rope", false) and lab_m.has("knocked_off_at") and soaks.get(1, 0) == 1)
		"tug_tape":
			if _dummies.is_empty():
				_lab_team(1, 1)
				# Drag the rope 2.5 m toward RED: its end now sits by RED's stump.
				for s in rope:
					reset_prop(s, s.global_position + Vector3(-2.3, 0, 0))
				respawn(me, Vector3(-11.0, 1.3, 0.9))
				respawn(_dummies[0], Vector3(5.0 - 2.3, 1.3, 0.9))
			var d = _dummies[0]
			_lab_pull(d, "beat" if _clock > 4.0 else "")
			if _clock < 1.0:
				game.inputs[1] = {"m": Vector2(0, -1), "b": 2}
			elif _clock < 2.0:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 2 | (8 if _clock > 1.5 and _clock < 1.55 else 0)}
			else:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}   # let go: the tape holds the rope
			if not _tape[0].is_empty() and not lab_m.has("taped_at"):
				lab_m["taped_at"] = _clock
			if lab_m.has("taped_at") and _clock - float(lab_m["taped_at"]) < 1.0:
				_lab_x = _flag_x()   # the rope stretches a bit once RED lets go; measure after that
			if lab_m.has("taped_at") and _tape[0].is_empty() and not lab_m.has("torn_at"):
				lab_m["torn_at"] = _clock
				lab_m["flag_move_while_taped"] = absf(_flag_x() - _lab_x)
			_lab_common()
			if lab_m.has("torn_at") or _clock > 15.0:
				_lab_done(lab_m.has("taped_at") and lab_m.has("torn_at") and lab_m.get("flag_move_while_taped", 9.0) < 1.0)


# ------------------------------------------------------------------ bots (docs/designs/bots.md)
## Grab the rope on your side and lean back; heave on the drum beat (timing and missed beats by skill);
## tape the rope to your stump when it's dragged within reach and you're winning; one bot a side (crews of 2+)
## now and then lets go, takes a balloon from its pile and soaks an enemy off the rope.
const BotBrain = preload("res://scripts/bot_brain.gd")


func bot_input(pid: int, _t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or p.team < 0:
		return {}
	var bm := BotBrain.mem(self, pid)
	var sk: float = bm._sk
	var side := _side(p.team)
	if _countdown > 0.0 or _pause > 0.0 or _winner >= 0:
		bm.erase("job")
		return {"m": Vector2.ZERO, "b": 0}
	var seg = _held_rope(p)
	var held = p.grab_target
	# The skirmisher: the last bot of a crew of 2+ goes for a balloon every so often.
	var mates := team_players(p.team)
	var mine := BotBrain.driven(self, mates)
	var skirm: bool = mates.size() >= 2 and not mine.is_empty() and mine.back() == p
	if not bm.has("next_balloon"):
		bm["next_balloon"] = _clock + randf_range(8.0, 16.0) + (1.0 - sk) * 10.0
	if skirm and str(bm.get("job", "")) == "" and _clock > float(bm.next_balloon) and _enemy_on_rope(p.team) != null:
		bm["job"] = "balloon"
		bm["job_until"] = _clock + 9.0
	if str(bm.get("job", "")) == "balloon":
		if _clock > float(bm.job_until):
			bm.erase("job")
			bm["next_balloon"] = _clock + randf_range(10.0, 18.0) + (1.0 - sk) * 10.0
		else:
			return _bot_balloon(p, bm, held)
	# Not on the rope: walk to my spot beside it and reach for it.
	if seg == null:
		if held != null:
			return {"m": Vector2.ZERO, "b": 0}   # holding something else: drop it
		var spot := spawn_point(pid, _slot_of(p))
		var z := signf(p.global_position.z) if absf(p.global_position.z) > 0.2 else 1.0
		if absf(p.global_position.x - spot.x) > 1.2:
			var st := BotBrain.steer(self, p, Vector3(spot.x, 0, z * 1.0), 0.5)
			return {"m": st.m, "b": st.b}
		return {"m": Vector2(0, -z) * 0.8, "b": 2}   # step in, facing the rope, grab held
	# On the rope: lean back, heave on the beat.
	var b := 2
	var k := int(floor((_clock + 1.0 / 60.0) / BEAT + 0.5))
	if int(bm.get("beat_k", -1)) != k:
		bm["beat_k"] = k
		var sigma := lerpf(0.12, 0.04, sk)
		bm["beat_at"] = k * BEAT + 0.03 + randfn(0.0, sigma)
		bm["beat_skip"] = randf() < (1.0 - sk) * 0.2
		bm["beat_done"] = false
	var now := _clock + 1.0 / 60.0
	if not bool(bm.beat_skip) and not bool(bm.beat_done) and now >= float(bm.beat_at):
		bm["beat_done"] = true
		b |= 4
	# Tape it home when it's within reach of my stump and we're ahead.
	if _tape[p.team].is_empty() and _anchor_near(p.team, seg.global_position) != null and _flag_x() * side > 0.5:
		b |= BotBrain.press(bm, 8, true)
	return {"m": Vector2(side, 0) * 0.9, "b": b}


func _enemy_on_rope(t: int):
	for q in team_players(1 - t):
		if _held_rope(q) != null:
			return q
	return null


func _bot_balloon(p, bm: Dictionary, held) -> Dictionary:
	if held != null and held.get("data") != null and held.data.get("balloon", false):
		var tgt = _enemy_on_rope(p.team)
		if tgt == null:
			bm.erase("job")
			return {"m": Vector2.ZERO, "b": 2}
		var d: float = p.global_position.distance_to(tgt.global_position)
		if d > 7.0:
			var st := BotBrain.steer(self, p, tgt.global_position, 6.0)
			return {"m": st.m, "b": 2 | int(st.b)}
		p.throw_at(tgt.global_position + BotBrain.aim_error(p.peer_id, 2.5))
		_lab_throws += 1
		bm.erase("job")
		bm["next_balloon"] = _clock + randf_range(10.0, 18.0) + (1.0 - float(bm._sk)) * 10.0
		return {"m": Vector2.ZERO, "b": 0}
	if held != null:
		return {"m": Vector2.ZERO, "b": 0}   # let go of the rope first
	var best = null
	for id in _balloons[p.team]:
		var e = game.entities.get(id)
		if e != null and is_instance_valid(e) and int(e.get_meta("grabbers", 0)) == 0:
			if best == null or e.global_position.distance_to(p.global_position) < best.global_position.distance_to(p.global_position):
				best = e
	if best == null:
		bm.erase("job")
		return {"m": Vector2.ZERO, "b": 0}
	var to: Vector3 = best.global_position - p.global_position
	to.y = 0.0
	if to.length() < 1.1:
		return {"m": Vector2(to.x, to.z).normalized() * 0.3, "b": 2, "a": to.normalized()}
	var st2 := BotBrain.steer(self, p, best.global_position, 0.8)
	return {"m": st2.m, "b": st2.b}


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your side, your slot (where falling puts you). The rope is let go first (bugs.gd).
func unstuck_point(p) -> Vector3:
	return safe_spot(p, [spawn_point(p.peer_id, _slot_of(p)), spawn_point(p.peer_id, 0)])
