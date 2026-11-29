extends "res://scripts/modes/round_mode.gd"
## DEADLINE: co-op wave survival on Floor 13 of SmuckCorp Tower (design: docs/designs/wave_survival.md).
## Each round is an hour of the working day. Survive 9 to 5, then get in the elevator to clock out
## (or stay for overtime). One match is one work shift.
##
## Files: game.gd (this: rules, money, weapons, downs, rounds, HUD, prompts, bots, labs),
## crowd.gd (the coworkers: server arrays + a 10 Hz packet + client visuals), floor.gd (the map).
##
## It extends the kit's round_mode.gd for META / the card / smoke-test plumbing, but runs its own
## round machine: rounds are hours, not a best of 3.

const META := {
	"id": "deadline",
	"name": "DEADLINE",
	"type": "Co-op",
	"quick": false,
	"players": [1, 12],
	"author": "Claude",
	"card": {
		"goal": "Survive the work day: hold out until 5 PM, then get in the elevator.",
		"how": [
			"{slap} fires your weapon. {grab} picks up office junk, and {slap} throws it.",
			"Hits and kills earn $. Press {use} to buy doors, weapons, snacks and the Secret Santa box.",
			"Hold {use} on a downed coworker to revive them. Use {grab} to drag them out of danger first.",
		],
		"tip": "The elevator leaves at 5. Nobody said you had to wait for Kevin.",
		"team": "Co-op: everyone vs the coworkers",
	},
	"shot_cam": "0,30,22,0,0,-1",
	"labs": ["deadline_down", "deadline_scale", "deadline_path"],
}

const Floor = preload("res://games/deadline/floor.gd")
const Crowd = preload("res://games/deadline/crowd.gd")
const Grid = preload("res://games/deadline/grid.gd")
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")
const Models = preload("res://scripts/models.gd")

# ------------------------------------------------------------------ tuning
const START_MONEY := 500
const HITS := 3                 # hits before you go down
const REGEN_T := 4.0            # no hits for this long = health back
const BLEED_T := 30.0
const REVIVE_T := 4.0
const REVIVE_R := 1.6
const BREAK_T := 8.0
const FIRST_BREAK := 6.0
const CAP := 24
const BOARD_T := 0.9            # seconds per board you put back
const BOARD_CAP := 200          # $ per round per player from boards
const HIT_PAY := 10
const KILL_PAY := {"gun": 60, "prop": 100, "melee": 130, "trap": 60, "boom": 60}

## Weapons: dmg, cooldown, ammo (-1 = infinite), kind, price (wall), ammo price
const WEAPONS := {
	"STAPLER": {"dmg": 25.0, "cd": 0.42, "ammo": -1, "kind": "line", "push": 1.5},
	"STAPLE GUN": {"dmg": 25.0, "cd": 0.13, "ammo": 160, "kind": "line", "push": 1.2, "price": 500, "refill": 250},
	"FIRE EXTINGUISHER": {"dmg": 9.0, "cd": 0.1, "ammo": 110, "kind": "cone", "push": 5.5, "price": 750, "refill": 300},
	"TONER GRENADES": {"dmg": 380.0, "cd": 0.8, "ammo": 3, "kind": "nade", "push": 9.0, "price": 250, "refill": 250},
	"GOLF CLUB": {"dmg": 520.0, "cd": 0.55, "ammo": -1, "kind": "club", "push": 11.0, "price": 1500, "refill": 0},
}

## Break-room snacks: price, needs power, model (worn on your shoulders)
const PERK_INFO := {
	"DONUT": {"price": 2500, "model": "food/donut-sprinkles", "what": "take 5 hits instead of 3"},
	"ESPRESSO": {"price": 2000, "model": "", "what": "+30% sprint and fire rate"},
	"ENERGY DRINK": {"price": 1500, "model": "food/soda-can", "what": "revive twice as fast (solo: pick yourself up, 3 times)"},
	"OFFICE BURRITO": {"price": 2000, "model": "food/burger", "what": "going down lets out a stink blast"},
	"SECOND MONITOR": {"price": 4000, "model": "furniture/computerScreen", "what": "a second weapon slot ({rotate} swaps)"},
}
const MAX_PERKS := 4
const PERK_LETTER := {"DONUT": "D", "ESPRESSO": "E", "ENERGY DRINK": "N", "OFFICE BURRITO": "B", "SECOND MONITOR": "M"}

enum { UP, DOWN, BENCH, OUT, HIRE }
const ST_NAMES := ["", "OUT COLD", "balcony", "clocked out", "new hire"]

var crowd: Node3D = null
var grid = null
var nodes := {}
var boards: Array = []           # per window: boards left (0..5)
var door_paid: Array = []        # per door: $ paid so far, -1 = open
var room_open: Array = []        # per room
var pl := {}                     # SERVER: pid -> player state
var stage := "break"             # break, wave, elevator, wait, over
var stage_t := FIRST_BREAK
var round_no := 0
var shift_end := 8               # last round of the shift (5 PM after it)
var queue := 0                   # coworkers still to spawn this round
var round_total := 0
var spawned_round := 0
var spawn_t := 0.0
var last_t := 0.0                # how long only one coworker has been left
var laid_off := false
var _now := 0.0
var _st_t := 0.0
var _entries: Array = []
var _bot_goals := {}
var _shot_n := 0
var stats := {"shots": 0, "kills": 0, "downs": 0}
var power := false
var _junk: Array = []            # supply-cabinet slots: [junk index, entity id]
var _junk_t := 0.0
var _nades: Array = []


func _init() -> void:
	title = "DEADLINE"
	cam_dist = 10.5
	cam_pitch = -48.0
	spawn_center = Floor.START
	kill_y = -8.0
	allow_place = true


# ================================================================== level (every peer)

func build_static() -> void:
	nodes = Floor.build(self)
	crowd = Crowd.new()
	crowd.name = "Crowd"
	add_child(crowd)
	crowd.mode = self
	boards.resize(Floor.WINDOWS.size())
	boards.fill(Floor.BOARDS)
	door_paid.resize(Floor.DOORS.size())
	door_paid.fill(0)
	room_open.resize(Floor.ROOMS.size())
	room_open.fill(false)
	room_open[Floor.FARM] = true
	if not Net.dedicated:
		_build_overlay()


func spawn_point(_pid: int, idx: int) -> Vector3:
	return Floor.START + Vector3((idx % 6) * 1.2 - 3.0, 0.2, (idx / 6) * 1.2)


# ================================================================== server: start

func server_start() -> void:
	grid = Grid.new()
	crowd.grid = grid
	if Net.lab == "smoke" or Net.short_rounds:
		shift_end = 2
	if Net.lab == "smoke":
		_spawn_bots()
	_build_entries()
	_spawn_junk()
	_lab_start()
	phase = "play"


func _build_entries() -> void:
	_entries.clear()
	for w in Floor.WINDOWS.size():
		var g := Floor.window_geo(w)
		_entries.append({"kind": "window", "w": w, "room": Floor.WINDOWS[w][0], "pos": g[0] - (g[1] as Vector2) * 0.8})
	for v in Floor.VENTS:
		_entries.append({"kind": "vent", "room": v[0], "pos": Vector2(v[1], v[2])})
	_entries.append({"kind": "stairs", "room": Floor.STAIRS[0], "pos": Vector2(Floor.STAIRS[1], Floor.STAIRS[2])})


## Office junk to throw, refilled from the supply cabinets when a piece is gone (out the window...).
func _spawn_junk() -> void:
	for i in Floor.JUNK.size():
		_junk.append([i, _junk_prop(i)])


func _junk_prop(i: int) -> int:
	var j: Array = Floor.JUNK[i]
	var size: Vector3 = j[2]
	var d := {"name": j[0], "mass": float(j[3]), "fragility": 0.0}
	if j[0] == "Water-cooler jug":
		d["parts"] = [{"shape": "cyl", "radius": 0.18, "height": 0.5, "color": Color(0.45, 0.7, 1.0, 0.85)}]
	elif j[0] == "Coffee pot":
		d["parts"] = [{"shape": "cyl", "radius": 0.1, "height": 0.28, "color": Color(0.3, 0.2, 0.12)}]
	else:
		var col := Color(0.85, 0.85, 0.8)
		match str(j[0]):
			"Stapler": col = Color(0.15, 0.15, 0.17)
			"Keyboard": col = Color(0.2, 0.2, 0.22)
			"Paper ream": col = Color(0.97, 0.97, 0.95)
			"Trophy": col = Color(0.95, 0.78, 0.2)
			"Plunger": col = Color(0.75, 0.15, 0.12)
		d["parts"] = [{"shape": "box", "size": size, "color": col}]
	if str(j[1]) != "":
		d["model"] = j[1]
	if j[0] == "Desk chair":
		d["friction"] = 0.15
	var e: Node3D = game.spawn("prop", Vector3(j[5], size.y * 0.5 + 0.05, j[6]), d)
	return e.eid


func _junk_tick(dt: float) -> void:
	_junk_t -= dt
	if _junk_t > 0.0:
		return
	_junk_t = 15.0
	for slot in _junk:
		if not game.entities.has(int(slot[1])):
			slot[1] = _junk_prop(int(slot[0]))
			return   # one at a time


func _pstate(pid: int) -> Dictionary:
	if not pl.has(pid):
		var p = game.players_by_peer.get(pid)
		pl[pid] = {"$": START_MONEY, "hp": HITS, "max": HITS, "st": UP, "bleed": 0.0, "hit_t": 99.0,
			"slots": [_weapon("STAPLER")], "cur": 0, "perks": [], "cd": 0.0, "prev": 0, "rev": 0.0, "rev_by": 0,
			"board_t": 0.0, "board_cash": 0, "kills": 0, "downs": 0, "revives": 0, "spins": 0, "blame": 0,
			"name": p.pname if p != null else pname_of(pid), "earn": 0, "self_rev": 3, "rounds": 0}
	return pl[pid]


func _weapon(wname: String) -> Dictionary:
	var w: Dictionary = WEAPONS.get(wname, WEAPONS["STAPLER"])
	return {"w": wname, "ammo": int(w.ammo), "up": false}


func on_player_spawned(p) -> void:
	if not game.is_server:
		return
	var fresh := not pl.has(p.peer_id)
	var s := _pstate(p.peer_id)
	if fresh and round_no >= 1 and stage in ["wave", "elevator"]:
		# late joiner: THE NEW HIRE, from the next round
		s.st = HIRE
		s["$"] = START_MONEY + 150 * round_no
		_to_balcony(p)
		game.announce("%s is THE NEW HIRE (starts next round)" % s.name)


func on_player_fell(p) -> void:
	respawn(p, Floor.START + Vector3.UP)


# ================================================================== server: the loop

func server_tick(dt: float) -> void:
	_now += dt
	for p in players():
		if not pl.has(p.peer_id):
			on_player_spawned(p)   # lab / smoke bots are spawned directly, not through game.spawn_player
	_lab_tick(dt)   # (first: lab scripts set this tick's inputs)
	_drive_bots(dt)
	_players_tick(dt)
	match stage:
		"break":
			stage_t -= dt
			if stage_t <= 0.0:
				_start_round()
		"wave":
			_wave_tick(dt)
		"wait":
			stage_t -= dt
			if stage_t <= 0.0:
				stage = "over"
	_junk_tick(dt)
	_nade_tick(dt)
	if Net.lab != "deadline_path":
		_set_targets()
	crowd.tick(dt)
	_crowd_rules(dt)
	_check_wipe()
	_st_t -= dt
	if _st_t <= 0.0:
		_st_t = 0.25
		_broadcast()


func is_over() -> bool:
	return stage == "over"


func _shift_n() -> int:
	var n := 0
	for pid in pl:
		if game.players_by_peer.has(pid) and int(pl[pid].st) != OUT:
			n += 1
	return maxi(n, 1)


static func count_for(r: int, n: int) -> int:
	return int(round((4.0 + 3.0 * r) * (0.6 + 0.3 * n)))


static func cap_for(n: int) -> int:
	return mini(CAP, 6 + 2 * n)


static func hp_for(r: int) -> float:
	var hp := 100.0 + 60.0 * (mini(r, 8) - 1)
	if r > 8:
		hp *= pow(1.12, r - 8)
	return hp


func _start_round() -> void:
	round_no += 1
	round_n = round_no
	var n := _shift_n()
	round_total = count_for(round_no, n)
	queue = round_total
	spawned_round = 0
	last_t = 0.0
	spawn_t = 1.0
	stage = "wave"
	for pid in pl:
		var s: Dictionary = pl[pid]
		s.board_cash = 0
		if int(s.st) in [BENCH, HIRE]:
			_back_to_work(pid)
		if int(s.st) == UP:
			s.rounds += 1
	game.announce("%s  ·  ROUND %d" % [clock_text(round_no), round_no], true)
	if round_no == 1 and n >= 9:
		_open_door(4, 0)
		_open_door(5, 0)
		_say("Big team: the Break Room and Reception are open for free.", false)
	if round_no == 1:
		_say("INTERNS: the basics. Shoot them, fix the windows.", false)


func _end_round() -> void:
	stage = "break"
	stage_t = BREAK_T
	if Net.short_rounds or Net.lab == "smoke":
		stage_t = 3.0
	if round_no >= shift_end:
		_shift_over()
		return
	Audio.at("jingle", Floor.START, 0.6)
	game.announce("%s. Next wave soon." % clock_text(round_no + 1), true)


func _shift_over() -> void:
	# M0: the shift simply ends here (the elevator comes in M3)
	for pid in pl:
		if int(pl[pid].st) in [UP, DOWN]:
			note(pid, "CLOCKED OUT", "win")
	game.announce("5:00 PM. CLOCKED OUT!", true)
	stage = "wait"
	stage_t = 3.0


static func clock_text(r: int) -> String:
	var h := 8 + r
	var ampm := "AM" if h < 12 or h >= 24 else "PM"
	var h12 := h % 12
	if h12 == 0:
		h12 = 12
	if h >= 24:
		return "MIDNIGHT"
	return "%d:00 %s" % [h12, ampm]


func _wave_tick(dt: float) -> void:
	var n := _shift_n()
	spawn_t -= dt
	if queue > 0 and crowd.alive() < cap_for(n) and spawn_t <= 0.0:
		spawn_t = randf_range(0.45, 1.0) / (1.0 + n * 0.08)
		_spawn_one()
	# re-queue stuck or lost coworkers at a better entry (COD does this quietly)
	for id in crowd.z.keys():
		var d: Dictionary = crowd.z[id]
		if float(d.stuck) > 6.0 or float(d.far) > 5.0:
			crowd.kill(id, Vector2.ZERO, 0, "", true)
			queue += 1
			spawned_round -= 1
	var left: int = queue + crowd.alive()
	if left == 1:
		last_t += dt
		if last_t > 60.0:
			for d in crowd.z.values():
				if d.k != Crowd.CEO and float(d.spd) < Crowd.SPRINT:
					d.spd = Crowd.SPRINT
					_say("The last one is ANGRY.", false)
	if left == 0:
		_end_round()


func _spawn_one() -> void:
	var e := _pick_entry()
	if e.is_empty():
		return
	var k := _pick_kind()
	var hp := hp_for(round_no) * float(Crowd.KINDS[k][0])
	crowd.spawn(k, e, hp, _pick_speed(k))
	queue -= 1
	spawned_round += 1


func _pick_kind() -> int:
	return Crowd.INTERN


func _pick_speed(_k: int) -> float:
	var r := round_no
	var jog := 0.0
	var sprint := 0.0
	if r >= 4:
		jog = 0.25
	if r >= 6:
		jog = 0.5
	if r >= 7:
		sprint = clampf(0.15 + (r - 7) * 0.07, 0.15, 0.5)
	var x := randf()
	if x < sprint:
		return Crowd.SPRINT
	if x < sprint + jog:
		return Crowd.JOG
	return Crowd.WALK * randf_range(0.9, 1.15)


## Active entries (rooms that are open), weighted toward the players.
func _pick_entry() -> Dictionary:
	var cands: Array = []
	var total := 0.0
	var ps := _standing_positions()
	for e in _entries:
		if not room_open[int(e.room)]:
			continue
		var best := 60.0
		for q in ps:
			best = minf(best, (q as Vector2).distance_to(e.pos))
		var wgt := 1.0 / (1.0 + best / 7.0)
		cands.append([e, wgt])
		total += wgt
	if cands.is_empty():
		return {}
	var x := randf() * total
	for c in cands:
		x -= float(c[1])
		if x <= 0.0:
			return c[0]
	return cands[-1][0]


func _standing_positions() -> Array:
	var out: Array = []
	for pid in pl:
		var p = game.players_by_peer.get(pid)
		if p != null and int(pl[pid].st) == UP and _on_floor(p.global_position):
			out.append(Vector2(p.global_position.x, p.global_position.z))
	return out


func _on_floor(pos: Vector3) -> bool:
	return pos.y < 3.0 and Floor.cell_at(pos.x, pos.z) >= 0 and grid.room[Floor.cell_at(pos.x, pos.z)] >= 0


## Coworkers only chase standing players on the floor (they walk past the downed).
func _set_targets() -> void:
	var t: Array = []
	for pid in pl:
		var p = game.players_by_peer.get(pid)
		if p != null and int(pl[pid].st) == UP and _on_floor(p.global_position):
			t.append([pid, Vector2(p.global_position.x, p.global_position.z)])
	crowd.targets = t


func _check_wipe() -> void:
	if stage in ["wait", "over"] or round_no < 1:
		return
	var present := 0
	var standing := 0
	for pid in pl:
		if not game.players_by_peer.has(pid):
			continue
		var st := int(pl[pid].st)
		if st == OUT:
			continue
		present += 1
		if st == UP:
			standing += 1
	if present > 0 and standing == 0:
		laid_off = true
		game.announce("EVERYONE GOT LAID OFF.  (made it to %s)" % clock_text(round_no), true)
		stage = "wait"
		stage_t = 4.0
		if Net.lab == "deadline_down":
			lab_m["game_over"] = true


# ================================================================== server: players

func _players_tick(dt: float) -> void:
	for pid in pl.keys():
		var p = game.players_by_peer.get(pid)
		if p == null:
			continue
		var s: Dictionary = pl[pid]
		var inp: Dictionary = game.inputs.get(pid, {})
		var b: int = int(inp.get("b", 0))
		var pressed: int = b & ~int(s.prev)
		s.prev = b
		s.cd = maxf(0.0, float(s.cd) - dt)
		s.hit_t = float(s.hit_t) + dt
		match int(s.st):
			UP:
				s.max = 5 if (s.perks as Array).has("DONUT") else HITS
				if int(s.hp) < int(s.max) and float(s.hit_t) > REGEN_T:
					s.hp = s.max
				if (s.perks as Array).has("ESPRESSO") and (b & 16) and p.grab_target == null and p.knocked <= 0.0:
					var mv: Vector2 = inp.get("m", Vector2.ZERO)
					p.apply_central_force(Vector3(mv.x, 0, mv.y) * p.mass * 9.0)
				if (pressed & 64) and p.grab_target == null and (s.slots as Array).size() > 1:
					s.cur = 1 - int(s.cur)
					_private_say(pid, "Swapped to the %s" % _wname(_cur_weapon(s)))
				_fire_tick(p, s, b, pressed, dt)
				_use_tick(p, s, b, pressed, dt)
			DOWN:
				_down_tick(p, s, inp, b, pressed, dt)
			BENCH, HIRE:
				if p.global_position.y < Floor.BALCONY_Y - 1.0:
					_to_balcony(p)
			OUT:
				pass


# ------------------------------------------------------------------ weapons

func _cur_weapon(s: Dictionary) -> Dictionary:
	var slots: Array = s.slots
	if slots.is_empty():
		slots.append(_weapon("STAPLER"))
	s.cur = clampi(int(s.cur), 0, slots.size() - 1)
	return slots[int(s.cur)]


func _fire_tick(p, s: Dictionary, b: int, pressed: int, _dt: float) -> void:
	if p.grab_target != null or p.knocked > 0.0 or p.vehicle != null:
		return
	if not (b & 4) or float(s.cd) > 0.0:
		return
	# a coworker right in front of you: the slap is a shove (melee) instead of a shot
	if pressed & 4:
		var m := _melee_target(p)
		if m > 0:
			_melee(p, s, m)
			return
	var w := _cur_weapon(s)
	_fire(p, s, w, pressed)


func _melee_target(p) -> int:
	var o := Vector2(p.global_position.x, p.global_position.z)
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	var best := 0
	var bd := 1e9
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o
		var dist := rel.length()
		if dist < 1.35 + float(d.r) and dist > 0.01 and f.angle_to(rel / dist) < deg_to_rad(70.0) and dist < bd:
			bd = dist
			best = id
	return best


func _melee(p, s: Dictionary, id: int) -> void:
	s.cd = 0.45
	var d: Dictionary = crowd.z[id]
	var dir := (Vector2(d.x, d.z) - Vector2(p.global_position.x, p.global_position.z)).normalized()
	var dmg := 90.0
	_hit(p.peer_id, id, dmg, dir * 6.0, "melee", 0.7)
	_fx_all("_c_sound", ["slap", Vector3(d.x, 1.2, d.z), 0.9, 0.9])


func _fire(p, s: Dictionary, w: Dictionary, pressed: int) -> void:
	var spec: Dictionary = WEAPONS.get(str(w.w), WEAPONS["STAPLER"])
	if int(w.ammo) == 0:
		s.cd = 0.5
		if pressed & 4:
			_private_say(p.peer_id, "OUT OF AMMO: buy more at the wall")
		return
	var kind: String = spec.kind
	if kind in ["nade"] and not (pressed & 4):
		return   # throwables: one per press
	s.cd = float(spec.cd) * (0.77 if (s.perks as Array).has("ESPRESSO") else 1.0)
	if int(w.ammo) > 0:
		w.ammo = int(w.ammo) - 1
	stats.shots += 1
	var up := bool(w.up)
	var dmg: float = float(spec.dmg) * (2.0 if up else 1.0)
	match kind:
		"cone":
			_cone(p, 5.5, 35.0, dmg, float(spec.push), 0.3 if not up else 2.0, "gun", 1)
		"nade":
			_throw_nade(p, "toner", up)
		"club":
			_club(p, dmg, float(spec.push))
		_:
			_shoot_line(p, dmg, float(spec.push), 1, 0)


## A cone in front of you (extinguisher foam, speakerphone): pushes coworkers (and friends) away.
func _cone(p, rng: float, deg: float, dmg: float, push: float, stun: float, how: String, vis: int) -> void:
	var o := Vector2(p.global_position.x, p.global_position.z)
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	p.facing = Vector3(f.x, 0, f.y)
	for id in crowd.z.keys():
		if not crowd.z.has(id):
			continue
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o
		var dist := rel.length()
		if dist < rng + float(d.r) and dist > 0.05 and absf(f.angle_to(rel / dist)) < deg_to_rad(deg):
			_hit(p.peer_id, id, dmg, (rel / dist) * push, how, stun)
	for q in players():
		if q == p or q.eliminated:
			continue
		var rel2 := Vector2(q.global_position.x, q.global_position.z) - o
		var dist2 := rel2.length()
		if dist2 < rng * 0.8 and dist2 > 0.05 and absf(f.angle_to(rel2 / dist2)) < deg_to_rad(deg):
			q.apply_central_force(Vector3(rel2.x / dist2, 0, rel2.y / dist2) * push * q.mass * 6.0)
	var t := int(_now * 10.0)
	if t % 2 == 0:
		_fx_all("_c_spray", [_muzzle(p), Vector3(f.x, 0, f.y), vis])


## Golf club: a wide swing that launches coworkers.
func _club(p, dmg: float, push: float) -> void:
	var o := Vector2(p.global_position.x, p.global_position.z)
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	var n := 0
	for id in crowd.z.keys():
		if n >= 3 or not crowd.z.has(id):
			continue
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o
		var dist := rel.length()
		if dist < 2.1 + float(d.r) and dist > 0.05 and absf(f.angle_to(rel / dist)) < deg_to_rad(80.0):
			_hit(p.peer_id, id, dmg, (rel / dist) * push, "melee", 1.2)
			n += 1
	p.slap_anim = 0.25
	_fx_all("_c_sound", ["slap" if n > 0 else "kart_skid", p.global_position, 1.0, 0.7])


## Thrown grenades (toner, cake): one launch event; every client flies the same arc, the server
## sends the boom. Nothing here is a synced entity.
func _throw_nade(p, kind: String, up: bool) -> void:
	var o: Vector3 = p.global_position + Vector3.UP * 0.8 + p.aim_flat * 0.5
	var pitch: float = clampf(p.aim.y + 0.35, 0.1, 0.9)
	var v: Vector3 = p.aim_flat * 10.0 * cos(pitch) + Vector3.UP * (3.0 + 7.0 * sin(pitch))
	_shot_n += 1
	_nades.append({"id": _shot_n, "pos": o, "vel": v, "t": 0.0, "kind": kind, "by": p.peer_id, "up": up, "rest": false})
	_fx_all("_c_nade", [_shot_n, o, v, kind])


func _nade_tick(dt: float) -> void:
	if _nades.is_empty():
		return
	var space := get_world_3d().direct_space_state
	var keep: Array = []
	for nd in _nades:
		nd.t = float(nd.t) + dt
		var pos: Vector3 = nd.pos
		var v: Vector3 = nd.vel
		if not nd.rest:
			v.y -= 9.8 * dt
			var nxt := pos + v * dt
			var rq := PhysicsRayQueryParameters3D.create(pos, nxt)
			rq.collision_mask = 1
			var hit := space.intersect_ray(rq)
			if not hit.is_empty():
				var nrm: Vector3 = hit.normal
				v = v.bounce(nrm) * 0.4
				nxt = hit.position + nrm * 0.05
			if nxt.y < 0.12:
				nxt.y = 0.12
				v.y = absf(v.y) * 0.3
				v.x *= 0.6
				v.z *= 0.6
				if v.length() < 0.6:
					nd.rest = true
					v = Vector3.ZERO
			pos = nxt
		nd.pos = pos
		nd.vel = v
		if _nade_done(nd):
			continue
		keep.append(nd)
	_nades = keep


## true = it went off (removed)
func _nade_done(nd: Dictionary) -> bool:
	var pos: Vector3 = nd.pos
	if str(nd.kind) == "toner" and float(nd.t) >= 1.4:
		_boom(nd, pos, 3.5, 380.0 * (2.0 if nd.up else 1.0), 9.0)
		return true
	return false


func _boom(nd: Dictionary, pos: Vector3, r: float, dmg: float, push: float) -> void:
	var by := int(nd.by)
	for id in crowd.blast(Vector2(pos.x, pos.z), r, dmg, push, by, "boom", 1.0):
		if crowd.z.has(id) and by > 0:
			_earn(by, HIT_PAY)
	_knock_players(Vector2(pos.x, pos.z), r * 0.85, push * 0.7, by)
	_fx_all("_c_boom", [int(nd.id), pos, str(nd.kind)])


## Friendly fire is knockback only: friends get sent sprawling, never hurt. Counts for the blame award.
func _knock_players(at: Vector2, r: float, push: float, by: int) -> void:
	for q in players():
		if q.eliminated:
			continue
		var rel := Vector2(q.global_position.x, q.global_position.z) - at
		var d := rel.length()
		if d < r:
			var dir := rel / d if d > 0.05 else Vector2(1, 0)
			q.apply_central_impulse(Vector3(dir.x, 0.6, dir.y) * push * q.mass * 0.6)
			q.knock(1.0)
			if by > 0 and by != q.peer_id and pl.has(by):
				pl[by].blame = int(pl[by].blame) + 1


func _muzzle(p) -> Vector3:
	return p.global_position + Vector3.UP * 0.35 + p.aim_flat * 0.45


## Aim assist (like paintball's): snap to a coworker within ~10 degrees in front, in sight.
func _aim(p, o: Vector3, deg := 10.0, rng := 24.0) -> Vector2:
	var f := Vector2(p.aim_flat.x, p.aim_flat.z).normalized()
	var best := f
	var ba := deg_to_rad(deg)
	var o2 := Vector2(o.x, o.z)
	var space: PhysicsDirectSpaceState3D = p.get_world_3d().direct_space_state
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o2
		var dist := rel.length()
		if dist < 0.3 or dist > rng:
			continue
		var a := f.angle_to(rel / dist)
		if absf(a) >= ba:
			continue
		var rq := PhysicsRayQueryParameters3D.create(o, Vector3(d.x, o.y, d.z))
		rq.exclude = [p.get_rid()]
		rq.collision_mask = 1
		var hit := space.intersect_ray(rq)
		if not hit.is_empty() and not (hit.collider is RigidBody3D and not hit.collider.freeze):
			continue
		ba = absf(a)
		best = rel / dist
	return best


## Hitscan line (staples, shirts): hits the first `pierce` coworkers before a wall. Returns the end point.
func _shoot_line(p, dmg: float, push: float, pierce: int, vis: int, rng := 26.0, spread := 0.0) -> Vector3:
	var o := _muzzle(p)
	var dir := _aim(p, o)
	if spread > 0.0:
		dir = dir.rotated(randf_range(-spread, spread))
	p.facing = Vector3(dir.x, 0, dir.y)
	var o2 := Vector2(o.x, o.z)
	var space: PhysicsDirectSpaceState3D = p.get_world_3d().direct_space_state
	var rq := PhysicsRayQueryParameters3D.create(o, o + Vector3(dir.x, 0, dir.y) * rng)
	rq.exclude = [p.get_rid()]
	rq.collision_mask = 1
	var hit := space.intersect_ray(rq)
	var wall := rng
	if not hit.is_empty():
		wall = o.distance_to(hit.position)
		var c = hit.collider
		if c is RigidBody3D and not c.freeze:
			c.apply_impulse(Vector3(dir.x, 0, dir.y) * 3.0, hit.position - c.global_position)
	var cands: Array = []
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		var rel := Vector2(d.x, d.z) - o2
		var along := rel.dot(dir)
		if along < 0.0 or along > wall:
			continue
		if absf(rel.cross(dir)) < float(d.r) + 0.12:
			cands.append([along, id])
	cands.sort_custom(func(a, b): return a[0] < b[0])
	var end := o + Vector3(dir.x, 0, dir.y) * wall
	var n := 0
	for c in cands:
		if n >= pierce:
			break
		var d: Dictionary = crowd.z[c[1]]
		end = Vector3(d.x, o.y, d.z)
		_hit(p.peer_id, c[1], dmg, dir * push, "gun", 0.15)
		n += 1
	_fx_all("_c_shot", [o, end, vis])
	return end


## Damage a coworker and pay for it.
func _hit(pid: int, id: int, dmg: float, push: Vector2, how: String, stun := 0.0) -> void:
	var r: int = crowd.damage(id, dmg, push, pid, how, stun)
	if r == 1 and pid > 0:
		_earn(pid, HIT_PAY)


# ------------------------------------------------------------------ money

func _earn(pid: int, n: int) -> void:
	if not pl.has(pid) or n == 0:
		return
	var s: Dictionary = pl[pid]
	s["$"] = int(s["$"]) + n
	s.earn = int(s.earn) + n


func _spend(pid: int, n: int) -> bool:
	var s: Dictionary = pl.get(pid, {})
	if s.is_empty() or int(s["$"]) < n:
		return false
	s["$"] = int(s["$"]) - n
	return true


# ------------------------------------------------------------------ use: buy, fix, revive

func _use_tick(p, s: Dictionary, b: int, pressed: int, dt: float) -> void:
	var pos := Vector2(p.global_position.x, p.global_position.z)
	# hold: revive a downed coworker (wins over everything else)
	var downed := _downed_near(p)
	if downed > 0:
		if b & 8:
			_revive_tick(p.peer_id, downed, dt)
		return
	# hold: fix a window
	var w := _window_near(pos)
	if w >= 0 and boards[w] < Floor.BOARDS:
		if b & 8:
			s.board_t = float(s.board_t) + dt
			if float(s.board_t) >= BOARD_T:
				s.board_t = 0.0
				boards[w] += 1
				_fx_all("_c_sound", ["impact_light", Vector3(pos.x, 1.0, pos.y), 0.8, 1.4])
				if int(s.board_cash) < BOARD_CAP:
					s.board_cash = int(s.board_cash) + 10
					_earn(p.peer_id, 10)
		else:
			s.board_t = 0.0
		return
	if not (pressed & 8):
		return
	var it := _interact_at(pos, _cl_like())
	if not it.is_empty():
		_interact(p, s, it)


func _window_near(pos: Vector2) -> int:
	for w in Floor.WINDOWS.size():
		var g := Floor.window_geo(w)
		var inside: Vector2 = g[0] - (g[1] as Vector2) * 0.9
		if pos.distance_to(inside) < 1.7:
			return w
	return -1


func _downed_near(p) -> int:
	var best := 0
	var bd := REVIVE_R
	for pid in pl:
		if pid == p.peer_id or int(pl[pid].st) != DOWN:
			continue
		var q = game.players_by_peer.get(pid)
		if q == null:
			continue
		var d: float = q.global_position.distance_to(p.global_position)
		if d < bd:
			bd = d
			best = pid
	return best


func _revive_tick(by: int, pid: int, dt: float) -> void:
	var s: Dictionary = pl[pid]
	if int(s.rev_by) != by:
		s.rev_by = by
		s.rev = 0.0
	var t := REVIVE_T * (0.5 if (pl[by].perks as Array).has("ENERGY DRINK") else 1.0)
	s.rev = float(s.rev) + dt / t
	s.rev_held = _now
	if float(s.rev) >= 1.0:
		_revive(pid, by)


## Interactables: [kind, index, position, radius]. Shared by the server (use) and the client (prompt).
func _interact_list(cs: Dictionary) -> Array:
	var out: Array = []
	var dp: Array = cs.get("d", door_paid)
	for d in Floor.DOORS.size():
		if int(dp[d]) >= 0:
			out.append(["door", d, Floor.door_center(Floor.DOORS[d]), 2.2])
	for i in Floor.WALLBUYS.size():
		var wb: Array = Floor.WALLBUYS[i]
		if WEAPONS.has(wb[0]):
			out.append(["wall", i, Vector2(wb[2], wb[3]) + _face_off(float(wb[4])), 1.8])
	for i in Floor.PERKS.size():
		var pk: Array = Floor.PERKS[i]
		out.append(["perk", i, Vector2(pk[2], pk[3]) + _face_off(float(pk[4])) * 1.2, 1.7])
	out.append(["breaker", 0, Floor.BREAKER, 1.8])
	return out


## A step out from a wall thing, into the room (yaw 0 = facing +z).
static func _face_off(yaw: float) -> Vector2:
	var a := deg_to_rad(yaw)
	return Vector2(sin(a), cos(a)) * 0.7


func _interact_at(pos: Vector2, cl: Dictionary) -> Array:
	var best: Array = []
	var bd := 1e9
	for it in _interact_list(cl):
		var d: float = (it[2] as Vector2).distance_to(pos)
		if d < float(it[3]) and d < bd:
			bd = d
			best = it
	return best


## The server's view in the same shape the clients get (so _interact_list works on both).
func _cl_like() -> Dictionary:
	return {"d": door_paid, "pw": power}


func _interact(p, s: Dictionary, it: Array) -> void:
	match str(it[0]):
		"wall":
			_buy_wall(p, s, int(it[1]))
		"door":
			_pay_door(p, s, int(it[1]))
		"perk":
			_buy_perk(p, s, int(it[1]))
		"breaker":
			if not power:
				_power_on(p.peer_id)


## Doors: pay the rest if you can, otherwise chip in $250 at a time.
func _pay_door(p, s: Dictionary, d: int) -> void:
	if door_paid[d] < 0:
		return
	var price: int = Floor.DOORS[d][1]
	var rest: int = price - door_paid[d]
	var have := int(s["$"])
	if have >= rest:
		_spend(p.peer_id, rest)
		door_paid[d] = price
		s.chipped = int(s.get("chipped", 0)) + rest
		_open_door(d, p.peer_id)
	elif have >= 250:
		_spend(p.peer_id, 250)
		door_paid[d] += 250
		s.chipped = int(s.get("chipped", 0)) + 250
		game.announce("%s chipped in $250 for the %s door (%d / %d)" % [s.name, Floor.DOORS[d][0], door_paid[d], price])
		_fx_all("_c_sound", ["click", p.global_position, 1.0, 1.2])
	else:
		_private_say(p.peer_id, "Not enough $ (chip-ins are $250)")


func _open_door(d: int, by: int) -> void:
	if door_paid[d] < 0:
		return
	door_paid[d] = -1
	grid.set_door(d, true)
	var dd: Array = Floor.DOORS[d]
	room_open[int(dd[2])] = true
	room_open[int(dd[3])] = true
	_door_node(d, false)
	var c := Floor.door_center(dd)
	game.fx("poof", Vector3(c.x, 1.0, c.y), 1.2)
	_fx_all("_c_sound", ["kart_door", Vector3(c.x, 1.0, c.y), 1.0, 1.0])
	game.announce("The %s is open%s" % [dd[0], (" (thanks, %s)" % pl[by].name) if pl.has(by) else ""], false)


## Hide a door and drop its collider (every peer).
func _door_node(d: int, closed: bool) -> void:
	var list: Array = nodes.get("doors", [])
	if d >= list.size():
		return
	var n: Node3D = list[d]
	if not is_instance_valid(n):
		return
	n.visible = closed
	for c in n.get_children():
		if c is CollisionShape3D:
			(c as CollisionShape3D).set_deferred("disabled", not closed)


func _buy_perk(p, s: Dictionary, i: int) -> void:
	var pk: String = Floor.PERKS[i][0]
	var perks: Array = s.perks
	if perks.has(pk):
		_private_say(p.peer_id, "You already have the %s" % pk)
		return
	var solo := _shift_n() == 1
	if not power and not (solo and pk == "ENERGY DRINK"):
		_private_say(p.peer_id, "No power. The breaker is in the IT Closet")
		return
	if perks.size() >= MAX_PERKS:
		_private_say(p.peer_id, "Max %d snacks" % MAX_PERKS)
		return
	var price := _perk_price(pk, solo)
	if not _spend(p.peer_id, price):
		_private_say(p.peer_id, "Not enough $ for the %s" % pk)
		return
	perks.append(pk)
	if pk == "DONUT":
		s.max = 5
		s.hp = 5
	game.announce("%s ate the %s: %s" % [s.name, pk, PERK_INFO[pk].what], false)
	_fx_all("_c_sound", ["jingle", p.global_position, 0.7, 1.5])


static func _perk_price(pk: String, solo: bool) -> int:
	if pk == "ENERGY DRINK" and solo:
		return 500
	return int(PERK_INFO[pk].price)


func _power_on(by: int) -> void:
	power = true
	game.announce("THE LIGHTS ARE ON. THE COFFEE MACHINE IS ON. THE COPIER IS... WARMING UP.", true)
	if pl.has(by):
		pl[by].power = true
	_fx_all("_c_sound", ["kart_charge", Vector3(Floor.BREAKER.x, 1.5, Floor.BREAKER.y), 1.2, 0.8])


func _buy_wall(p, s: Dictionary, i: int) -> void:
	var wname: String = Floor.WALLBUYS[i][0]
	var spec: Dictionary = WEAPONS[wname]
	var owned := -1
	for k in (s.slots as Array).size():
		if str(s.slots[k].w) == wname:
			owned = k
	if owned >= 0:
		var price := int(spec.refill)
		if int(s.slots[owned].ammo) >= int(spec.ammo) * (2 if bool(s.slots[owned].up) else 1):
			_private_say(p.peer_id, "Already full")
			return
		if _spend(p.peer_id, price):
			s.slots[owned].ammo = int(spec.ammo) * (2 if bool(s.slots[owned].up) else 1)
			_fx_all("_c_sound", ["click", p.global_position, 1.0, 1.0])
		return
	if _spend(p.peer_id, int(spec.price)):
		_give_weapon(s, wname)
		_fx_all("_c_sound", ["jingle", p.global_position, 0.6, 1.3])
		game.announce("%s bought the %s" % [s.name, wname])


func _give_weapon(s: Dictionary, wname: String, up := false) -> void:
	var w := _weapon(wname)
	w.up = up
	if up and int(w.ammo) > 0:
		w.ammo = int(w.ammo) * 2
	var slots: Array = s.slots
	var nslots := 2 if (s.perks as Array).has("SECOND MONITOR") else 1
	if slots.size() < nslots:
		slots.append(w)
		s.cur = slots.size() - 1
	else:
		slots[int(s.cur)] = w


# ------------------------------------------------------------------ downs

func _hurt(pid: int, n: int, from: Vector2, knock := 0.35, push := 4.0) -> void:
	var s: Dictionary = pl.get(pid, {})
	var p = game.players_by_peer.get(pid)
	if s.is_empty() or p == null or int(s.st) != UP:
		return
	if Net.lab == "deadline_scale":
		return   # the scale lab's bots are invincible
	s.hp = int(s.hp) - n
	s.hit_t = 0.0
	var away := Vector2(p.global_position.x, p.global_position.z) - from
	away = away.normalized() if away.length() > 0.01 else Vector2(1, 0)
	p.apply_central_impulse(Vector3(away.x, 0.3, away.y) * push * p.mass)
	p.knock(knock)
	_fx_all("_c_sound", ["oof", p.global_position, 0.8, 1.0])
	# whoever was reviving someone gets interrupted
	for q in pl:
		if int(pl[q].rev_by) == pid:
			pl[q].rev = 0.0
			pl[q].rev_by = 0
	if int(s.hp) <= 0:
		_go_down(pid)


func _go_down(pid: int) -> void:
	var s: Dictionary = pl[pid]
	var p = game.players_by_peer.get(pid)
	s.st = DOWN
	s.bleed = BLEED_T
	s.rev = 0.0
	s.rev_by = 0
	s.downs = int(s.downs) + 1
	s.down_t = 0.0
	stats.downs += 1
	s["$"] = int(int(s["$"]) * 0.9)
	if p != null and (s.perks as Array).has("OFFICE BURRITO"):
		crowd.blast(Vector2(p.global_position.x, p.global_position.z), 5.0, 30.0, 9.0, pid, "boom", 1.6)
		_fx_all("_c_boom", [0, p.global_position, "stink"])
	var solo := _shift_n() == 1
	var keep_energy: bool = solo and (s.perks as Array).has("ENERGY DRINK") and int(s.self_rev) > 0
	s.perks = ["ENERGY DRINK"] if keep_energy else []
	if (s.slots as Array).size() > 1:
		s.slots = [s.slots[int(s.cur)]]
		s.cur = 0
	if p != null:
		p.knock(1.5)
		if p.grab_target != null:
			p._release()
	game.announce("%s is OUT COLD! Hold {use} on them to revive" % s.name, false)


func _down_tick(p, s: Dictionary, inp: Dictionary, b: int, pressed: int, dt: float) -> void:
	p.knocked = maxf(p.knocked, 0.25)
	s.down_t = float(s.get("down_t", 0.0)) + dt
	# crawl slowly
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
	if p.get_meta("grabbers", 0) == 0:
		p.apply_central_force((Vector3(m.x, 0, m.y) * 1.1 - hv) * 5.0 * p.mass)
	# fire the stapler from the floor
	if (b & 4) and float(s.cd) <= 0.0:
		s.cd = WEAPONS["STAPLER"].cd
		stats.shots += 1
		s.down_shots = int(s.get("down_shots", 0)) + 1
		_shoot_line(p, WEAPONS["STAPLER"].dmg, 1.0, 1, 0)
	# a revive that stopped being held fades
	if int(s.rev_by) != 0 and _now - float(s.get("rev_held", 0.0)) > 0.25:
		s.rev = 0.0
		s.rev_by = 0
	# solo: ENERGY DRINK picks you back up
	if _shift_n() == 1 and (s.perks as Array).has("ENERGY DRINK") and int(s.self_rev) > 0 and float(s.down_t) > 3.0:
		s.self_rev = int(s.self_rev) - 1
		_revive(p.peer_id, 0)
		if int(s.self_rev) <= 0:
			s.perks.erase("ENERGY DRINK")
		return
	s.bleed = float(s.bleed) - dt
	if float(s.bleed) <= 0.0:
		_bench(p.peer_id)


func _revive(pid: int, by: int) -> void:
	var s: Dictionary = pl[pid]
	s.st = UP
	s.hp = 1
	s.hit_t = 0.0
	s.rev = 0.0
	s.rev_by = 0
	var p = game.players_by_peer.get(pid)
	if p != null:
		p.knocked = 0.0
		p.apply_central_impulse(Vector3.UP * 2.0 * p.mass)
		game.fx("poof", p.global_position, 0.6)
	if by > 0 and pl.has(by):
		pl[by].revives = int(pl[by].revives) + 1
		_earn(by, 50)
		game.announce("%s revived %s" % [pl[by].name, s.name])
	else:
		game.announce("%s got back up (ENERGY DRINK)" % s.name)


func _bench(pid: int) -> void:
	var s: Dictionary = pl[pid]
	s.st = BENCH
	var p = game.players_by_peer.get(pid)
	if p != null:
		_to_balcony(p)
	game.announce("%s bled out: BENCHED until next round" % s.name)


func _to_balcony(p) -> void:
	p.knocked = 0.0
	p.eliminated = true
	if p.grab_target != null:
		p._release()
	var lo := Floor.BALCONY_LO
	var hi := Floor.BALCONY_HI
	respawn(p, Vector3(randf_range(lo.x + 1, hi.x - 1), Floor.BALCONY_Y + 1.0, randf_range(lo.y + 0.8, hi.y - 0.8)))
	stock_pies(Vector3(0, Floor.BALCONY_Y + 0.2, (lo.y + hi.y) * 0.5), 5, 6.0)


func _back_to_work(pid: int) -> void:
	var s: Dictionary = pl[pid]
	s.st = UP
	s.hp = s.max
	s.perks = []
	s.slots = [_weapon("STAPLER")]
	s.cur = 0
	var p = game.players_by_peer.get(pid)
	if p != null:
		p.eliminated = false
		respawn(p, Floor.START + Vector3(randf_range(-2, 2), 1.0, randf_range(-0.5, 0.5)))


# ================================================================== crowd callbacks (crowd.gd)

func tear_board(w: int, d: Dictionary) -> void:
	boards[w] = maxi(0, boards[w] - 1)
	_fx_all("_c_sound", ["impact", Vector3(d.x, 1.0, d.z), 0.7, 0.9])


func crowd_landed(d: Dictionary) -> void:
	_fx_all("_c_sound", ["impact_heavy", Vector3(d.x, 0.5, d.z), 0.6, 1.1])


func crowd_attack(d: Dictionary) -> void:
	var p = game.players_by_peer.get(int(d.tgt))
	if p == null:
		return
	var reach: float = 1.5 + float(d.r)
	var to := Vector2(p.global_position.x, p.global_position.z)
	if to.distance_to(Vector2(d.x, d.z)) <= reach:
		_hurt(int(d.tgt), 1, Vector2(d.x, d.z))


func crowd_pop(d: Dictionary, _pid: int) -> void:
	crowd.kill(int(d.id), Vector2.ZERO, 0, "pop")


func crowd_grab_start(_d: Dictionary, _pid: int) -> bool:
	return false


func crowd_grab_tick(_d: Dictionary, _dt: float) -> bool:
	return false


func crowd_sees(d: Dictionary, tgt: Array) -> bool:
	var space := get_world_3d().direct_space_state
	var tp: Vector2 = tgt[1]
	var rq := PhysicsRayQueryParameters3D.create(Vector3(d.x, 1.0, d.z), Vector3(tp.x, 1.0, tp.y))
	rq.collision_mask = 1
	var hit := space.intersect_ray(rq)
	return hit.is_empty() or (hit.collider is RigidBody3D)


func crowd_charge_start(_d: Dictionary) -> void:
	pass


func crowd_charge_hits(_d: Dictionary) -> void:
	pass


func crowd_crash(_d: Dictionary) -> void:
	pass


func crowd_boss(_d: Dictionary, _tgt: Array, _td: float, _dt: float) -> void:
	pass


func crowd_died(d: Dictionary, by: int, how: String, _push: Vector2) -> void:
	stats.kills += 1
	if by > 0 and pl.has(by):
		pl[by].kills = int(pl[by].kills) + 1
		_earn(by, int(KILL_PAY.get(how, 60)))


## Rules that touch both coworkers and the physics world, at 20 Hz: thrown junk hits coworkers,
## coworkers shove props, players get nudged out of a crowd.
var _rules_t := 0.0
var _prop_cd := {}


func _crowd_rules(dt: float) -> void:
	_rules_t -= dt
	if _rules_t > 0.0:
		return
	_rules_t = 0.05
	if crowd.z.is_empty():
		return
	var list: Array = crowd.z.values()
	for e in game.entities.values():
		if not is_instance_valid(e) or e.has_meta("is_player") or not (e is RigidBody3D) or e.freeze:
			continue
		var v: Vector3 = e.linear_velocity
		var spd := v.length()
		var ep: Vector3 = e.global_position
		if ep.y > 2.6 or ep.y < -1.0:
			continue
		for d in list:
			var dx: float = ep.x - d.x
			var dz: float = ep.z - d.z
			var rr: float = float(d.r) + float(e.radius) * 0.6
			if dx * dx + dz * dz > rr * rr:
				continue
			if spd > 4.0:
				var key := "%d:%d" % [e.eid, d.id]
				if _now < float(_prop_cd.get(key, 0.0)):
					continue
				_prop_cd[key] = _now + 0.6
				var dmg: float = e.mass * spd * 1.6
				var pie: bool = e.data.get("splat", false)
				if pie:
					dmg = 25.0
				var by: int = e.get_meta("last_toucher", 0)
				var push := Vector2(v.x, v.z) * clampf(e.mass / 15.0, 0.25, 1.4)
				var r: int = crowd.damage(int(d.id), dmg, push, by, "prop", 1.6 if pie else 0.9)
				if r == 1 and by > 0:
					_earn(by, HIT_PAY)
				_fx_all("_c_sound", ["impact", ep, minf(1.0, e.mass / 10.0), 1.0])
				e.linear_velocity *= 0.6
			elif d.st == Crowd.S_WALK and e.get_meta("grabbers", 0) == 0:
				# coworkers shove furniture out of their way (slowly): furniture barricades work, a bit
				var away := Vector3(dx, 0, dz).normalized()
				e.apply_central_impulse(away * minf(e.mass, 30.0) * 0.35)
	if _prop_cd.size() > 400:
		_prop_cd.clear()
	# a crowd leans on players (they're data, so players would walk through them otherwise)
	for p in players():
		var pp: Vector3 = p.global_position
		for d in list:
			var dx2: float = pp.x - d.x
			var dz2: float = pp.z - d.z
			var rr2: float = float(d.r) + 0.4
			var d2 := dx2 * dx2 + dz2 * dz2
			if d2 < rr2 * rr2 and d2 > 0.0001 and absf(pp.y - 0.9 - d.y) < 1.5:
				var dd := sqrt(d2)
				p.apply_central_impulse(Vector3(dx2 / dd, 0, dz2 / dd) * (rr2 - dd) * p.mass * 2.0)


# ================================================================== client sync

func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	for pid in Net.players.keys():
		if pid != 1 and multiplayer.get_peers().has(pid):
			callv("rpc_id", [pid, method] + args)


func _say(text: String, big := true) -> void:
	game.announce(text, big)


func _private_say(pid: int, text: String) -> void:
	if pid == 1 or pid >= 900:
		if pid == 1 and game.hud:
			game.hud.announce(text, false)
		return
	if multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_private", text)


@rpc("authority", "call_remote", "reliable")
func _c_private(text: String) -> void:
	if game.hud:
		game.hud.announce(text, false)


@rpc("authority", "call_remote", "unreliable")
func _c_sound(event: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(event, pos, size, pitch)


## 4x a second: everything the clients need for prompts, the HUD overlay and world toggles.
func _broadcast() -> void:
	var ps := {}
	for pid in pl:
		var s: Dictionary = pl[pid]
		var w := _cur_weapon(s)
		var other := ""
		if (s.slots as Array).size() > 1:
			other = str(s.slots[1 - int(s.cur)].w)
		ps[pid] = [int(s["$"]), int(s.hp), int(s.max), int(s.st), snappedf(float(s.bleed), 0.1), s.perks, _wname(w), int(w.ammo), snappedf(float(s.rev), 0.01), other, s.name]
	var st := {"s": stage, "r": round_no, "t": snappedf(stage_t, 0.1), "q": queue + crowd.alive(), "b": boards, "d": door_paid, "p": ps}
	_extra_state(st)
	_fx_all("_c_state", [st])
	# money popups for each earner (only to that player)
	for pid in pl:
		var e := int(pl[pid].earn)
		if e != 0:
			pl[pid].earn = 0
			if pid == 1 and not Net.dedicated:
				_c_earn(e)
			elif pid != 1 and multiplayer.get_peers().has(pid):
				rpc_id(pid, "_c_earn", e)


func _extra_state(st: Dictionary) -> void:
	st["pw"] = power


func _wname(w: Dictionary) -> String:
	return str(w.w)


var _cl := {}


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(st: Dictionary) -> void:
	var old := _cl
	_cl = st
	if Net.dedicated:
		return
	# boards on the windows
	var bd: Array = st.get("b", [])
	var planks: Array = nodes.get("boards", [])
	for w in mini(bd.size(), planks.size()):
		var list: Array = planks[w]
		for k in list.size():
			(list[k] as Node3D).visible = k < int(bd[w])
	_apply_state(old, st)


func _apply_state(old: Dictionary, st: Dictionary) -> void:
	var dp: Array = st.get("d", [])
	for d in dp.size():
		if int(dp[d]) < 0:
			_door_node(d, false)
	if bool(st.get("pw", false)) != bool(old.get("pw", false)) or old.is_empty():
		_lights(bool(st.get("pw", false)))
	_perk_wear(st.get("p", {}))


## Before the power: dim, with red emergency lights. After: warm office lights.
var _lamps: Array = []


func _lights(on: bool) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	for l in _lamps:
		if is_instance_valid(l):
			l.queue_free()
	_lamps.clear()
	for l in get_tree().get_nodes_in_group("main_sun"):
		(l as DirectionalLight3D).light_energy = float(l.get_meta("base_energy", 1.0)) * (1.0 if on else 0.35)
	if DisplayServer.get_name() == "headless":
		return
	var spots: Array = [Vector3(-12, 2.4, -1), Vector3(12, 2.4, -1), Vector3(0, 2.4, 11), Vector3(-18, 2.4, 11), Vector3(18, 2.4, 11),
		Vector3(-18, 2.4, -12), Vector3(-6, 2.4, -12), Vector3(6, 2.4, -12), Vector3(18, 2.4, -12)]
	for sp in spots:
		var ol := OmniLight3D.new()
		ol.light_color = Color(1.0, 0.9, 0.75) if on else Color(1.0, 0.15, 0.1)
		ol.light_energy = 1.2 if on else 1.6
		ol.omni_range = 11.0
		add_child(ol)
		ol.position = sp
		_lamps.append(ol)


## Snacks you can see: small food props riding on each player's shoulders (client only).
var _worn := {}   # pid -> {perk: node}


func _perk_wear(ps: Dictionary) -> void:
	for pid in ps:
		var p = game.players_by_peer.get(pid)
		if p == null:
			continue
		var perks: Array = ps[pid][5]
		var have: Dictionary = _worn.get(pid, {})
		for k in have.keys():
			if not perks.has(k) or not is_instance_valid(have[k]):
				if is_instance_valid(have[k]):
					(have[k] as Node3D).queue_free()
				have.erase(k)
		var slot := 0
		for k in perks:
			if not have.has(k):
				var holder := Node3D.new()
				p.add_child(holder)
				var info: Dictionary = PERK_INFO.get(k, {})
				var m: Node3D = null
				if str(info.get("model", "")) != "":
					m = Models.place(holder, str(info.model), Vector3.ZERO, Vector3(0.22, 0, 0), 0.0)
				if m == null:
					Build.cyl(holder, 0.07, 0.14, Vector3(0, 0.07, 0), Color(0.35, 0.2, 0.12) if k == "ESPRESSO" else Color(0.8, 0.8, 0.8), Vector3.ZERO, false)
				have[k] = holder
			var off: Vector3 = [Vector3(0.3, 0.62, 0.05), Vector3(-0.3, 0.62, 0.05), Vector3(0.0, 1.05, 0.0), Vector3(0.0, 0.35, 0.3)][mini(slot, 3)]
			(have[k] as Node3D).position = off
			slot += 1
		_worn[pid] = have


func _my_id() -> int:
	return multiplayer.get_unique_id() if multiplayer.has_multiplayer_peer() else 1


func _me() -> Array:
	return (_cl.get("p", {}) as Dictionary).get(_my_id(), [])


@rpc("authority", "call_remote", "reliable")
func _c_earn(n: int) -> void:
	_pop_amount += n
	_pop_t = 0.8
	_pop_merge = 0.5


@rpc("authority", "call_remote", "unreliable")
func _c_shot(from: Vector3, to: Vector3, vis: int) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	var len := 0.35 if vis == 0 else 0.6
	bm.size = Vector3(0.05, 0.05, len) if vis == 0 else Vector3(0.25, 0.25, 0.25)
	mi.mesh = bm
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = [Color(0.9, 0.92, 1.0), Color(1, 0.3, 0.5), Color(0.5, 0.3, 0.15)][clampi(vis, 0, 2)]
	mi.material_override = m
	add_child(mi)
	mi.global_position = from
	if from.distance_to(to) > 0.05:
		mi.look_at(to, Vector3.UP)
	var t := maxf(0.04, from.distance_to(to) / 45.0)
	var tw := mi.create_tween()
	tw.tween_property(mi, "global_position", to, t)
	tw.tween_callback(func():
		Fx.spawn(self, "poof", to, 0.12)
		mi.queue_free())
	Audio.at("impact_light", from, 0.3, 2.2)


@rpc("authority", "call_remote", "unreliable")
func _c_spray(pos: Vector3, dir: Vector3, vis: int) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var col: Color = [Color(1, 1, 1, 0.8), Color(0.95, 0.95, 1.0, 0.9), Color(0.8, 0.5, 0.25, 0.8)][clampi(vis, 0, 2)]
	var p := Fx.emitter({"one_shot": true, "burst": 0.9, "life": 0.6, "sphere": 0.1, "spread": 16.0, "grav": Vector3(0, -1.5, 0),
		"damp": 2.0, "amount": 10, "vel": [6.0, 9.0], "scale": [0.3, 0.6], "dir": dir, "colors": [[0.0, col], [1.0, Color(col, 0.0)]]})
	add_child(p)
	p.global_position = pos
	p.emitting = true
	p.finished.connect(p.queue_free)
	Audio.at("steam", pos, 0.35, 1.4)


var _cl_nades := {}


@rpc("authority", "call_remote", "reliable")
func _c_nade(id: int, pos: Vector3, vel: Vector3, kind: String) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var mi: Node3D = null
	if kind == "cake":
		mi = Models.place(self, "food/cake-birthday", Vector3.ZERO, Vector3(0.45, 0, 0))
	if mi == null:
		var m := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(0.3, 0.18, 0.18)
		m.mesh = bm
		m.material_override = Build.mat(Color(0.08, 0.08, 0.1) if kind == "toner" else Color(1, 0.85, 0.9))
		add_child(m)
		mi = m
	mi.global_position = pos
	_cl_nades[id] = [mi, vel]


@rpc("authority", "call_remote", "reliable")
func _c_boom(id: int, pos: Vector3, kind: String) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var e: Array = _cl_nades.get(id, [])
	if not e.is_empty():
		if is_instance_valid(e[0]):
			(e[0] as Node3D).queue_free()
		_cl_nades.erase(id)
	match kind:
		"toner":
			Fx.spawn(self, "boom", pos, 0.8)
			_puff(pos, Color(0.05, 0.05, 0.08, 0.9), 30, 3.0)
			Audio.at("boom", pos, 1.0, 1.1)
		"stink":
			_puff(pos, Color(0.55, 0.7, 0.2, 0.7), 26, 2.5)
			Audio.at("steam", pos, 1.0, 0.6)
		"cake":
			_puff(pos, Color(1.0, 0.8, 0.9, 0.95), 36, 3.5)
			Fx.spawn(self, "boom", pos, 0.6)
			Audio.at("splat", pos, 1.2, 0.8)
		_:
			Fx.spawn(self, "boom", pos, 0.6)


func _puff(pos: Vector3, col: Color, n: int, spd: float) -> void:
	var p := Fx.emitter({"one_shot": true, "burst": 0.95, "life": 1.3, "sphere": 0.5, "spread": 180.0, "grav": Vector3(0, 0.3, 0),
		"damp": 3.0, "amount": n, "vel": [spd * 0.5, spd], "scale": [0.6, 1.3], "colors": [[0.0, col], [1.0, Color(col, 0.0)]]})
	add_child(p)
	p.global_position = pos + Vector3.UP * 0.4
	p.emitting = true
	p.finished.connect(p.queue_free)


func _physics_process(dt: float) -> void:
	# client-side arcs for thrown grenades (the server sends the boom)
	for id in _cl_nades.keys():
		var e: Array = _cl_nades[id]
		var n: Node3D = e[0]
		if not is_instance_valid(n):
			_cl_nades.erase(id)
			continue
		var v: Vector3 = e[1]
		v.y -= 9.8 * dt
		var np := n.global_position + v * dt
		if np.y < 0.12:
			np.y = 0.12
			v = Vector3(v.x * 0.6, absf(v.y) * 0.3, v.z * 0.6)
		n.global_position = np
		n.rotation.x += dt * 6.0
		e[1] = v


# ================================================================== client: prompts, HUD

func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var me: Array = (_cl.get("p", {}) as Dictionary).get(p.peer_id, [])
	if me.is_empty():
		return ""
	var st := int(me[3])
	match st:
		DOWN:
			return "=OUT COLD %d s!  Crawl with {move}, {slap} fires your stapler. Yell for help!" % ceili(float(me[4]))
		BENCH:
			return "=Benched: {grab} a pie and {slap} throws it at coworkers. Back at the next round"
		HIRE:
			return "=THE NEW HIRE: you start at the next round. Pies on the balcony: {grab}, then {slap}"
		OUT:
			return "=CLOCKED OUT. Watch the overtime crew from the security office"
	var pos := Vector2(p.global_position.x, p.global_position.z)
	# a downed friend next to you
	for pid in (_cl.get("p", {}) as Dictionary):
		var o: Array = _cl.p[pid]
		if pid == p.peer_id or int(o[3]) != DOWN:
			continue
		var q = game.players_by_peer.get(pid)
		if q != null and q.global_position.distance_to(p.global_position) < REVIVE_R:
			return "Hold {use} Revive %s  (%d%%)    {grab} Drag %s" % [o[10], int(float(o[8]) * 100.0), o[10]]
	var bd: Array = _cl.get("b", [])
	var w := _window_near(pos)
	if w >= 0 and w < bd.size() and int(bd[w]) < Floor.BOARDS:
		return "Hold {use} Fix window (+$10)   %d/%d boards" % [int(bd[w]), Floor.BOARDS]
	var it := _interact_at(pos, _cl)
	if not it.is_empty():
		return _prompt_text(it, me)
	if str(me[9]) != "":
		return "{rotate} Swap to the %s" % me[9]
	return ""


func _afford(price: int, me: Array) -> String:
	var have := int(me[0])
	return "" if have >= price else "  (need $%d more)" % (price - have)


func _prompt_text(it: Array, me: Array) -> String:
	var pw := bool(_cl.get("pw", false))
	match str(it[0]):
		"door":
			var dd: Array = Floor.DOORS[int(it[1])]
			var price: int = dd[1]
			var paid := int((_cl.get("d", []) as Array)[int(it[1])])
			var rest := price - paid
			if int(me[0]) >= rest:
				return "{use} Open the %s: $%d%s" % [dd[0], rest, "  (%d / %d chipped in)" % [paid, price] if paid > 0 else ""]
			if int(me[0]) >= 250:
				return "{use} Chip in $250 for the %s (%d / %d)" % [dd[0], paid, price]
			return "{use} Open the %s: $%d%s" % [dd[0], rest, _afford(rest, me)]
		"perk":
			var pk: String = Floor.PERKS[int(it[1])][0]
			var solo := (_cl.get("p", {}) as Dictionary).size() == 1
			var price2 := _perk_price(pk, solo)
			if (me[5] as Array).has(pk):
				return "=%s: you've had one (%s)" % [pk, PERK_INFO[pk].what]
			if not pw and not (solo and pk == "ENERGY DRINK"):
				return "%s needs power (the breaker is in the IT Closet)" % pk
			if (me[5] as Array).size() >= MAX_PERKS:
				return "=%s: max %d snacks" % [pk, MAX_PERKS]
			return "{use} %s: $%d  (%s)%s" % [pk, price2, PERK_INFO[pk].what, _afford(price2, me)]
		"breaker":
			return "=The power is on" if pw else "{use} Flip the breaker (POWER)"
		"wall":
			var wname: String = Floor.WALLBUYS[int(it[1])][0]
			var spec: Dictionary = WEAPONS[wname]
			if str(me[6]).begins_with(wname) or str(me[9]).begins_with(wname):
				return "{use} Ammo for the %s: $%d%s" % [wname, spec.refill, _afford(int(spec.refill), me)]
			return "{use} Buy %s: $%d%s" % [wname, spec.price, _afford(int(spec.price), me)]
	return ""


func hud() -> Dictionary:
	var lines: Array = []
	var center := ""
	match stage:
		"break":
			center = "%s  ·  next wave in %d" % [clock_text(round_no + 1), ceili(stage_t)] if round_no > 0 else "9:00 AM  ·  first wave in %d" % ceili(stage_t)
		"wave":
			lines.append("%s  ·  ROUND %d" % [clock_text(round_no), round_no])
			lines.append("%d coworkers left" % (queue + crowd.alive()))
	if not power and round_no >= 2:
		lines.append("No power: the breaker is in the IT Closet")
	lines.append("")
	for pid in pl:
		if not game.players_by_peer.has(pid):
			continue
		var s: Dictionary = pl[pid]
		var tag := ""
		match int(s.st):
			DOWN:
				tag = "  OUT COLD %d" % ceili(float(s.bleed))
			BENCH:
				tag = "  (balcony)"
			HIRE:
				tag = "  (new hire)"
			OUT:
				tag = "  (clocked out)"
		lines.append("%s  $%d%s%s" % [s.name, int(s["$"]), _perk_icons(s.perks), tag])
	return {"title": "DEADLINE", "timer": -1.0, "lines": lines, "center": center}


func _perk_icons(perks: Array) -> String:
	if perks.is_empty():
		return ""
	var out := " "
	for k in perks:
		out += "[%s]" % PERK_LETTER.get(k, "?")
	return out


# ------------------------------------------------------------------ own overlay (bottom right, near the crosshair)

var _ov: CanvasLayer = null
var _ov_money: Label = null
var _ov_weapon: Label = null
var _ov_pop: Label = null
var _ov_hp: Label = null
var _ov_red: ColorRect = null
var _pop_amount := 0
var _pop_t := 0.0
var _pop_merge := 0.0


func _build_overlay() -> void:
	_ov = CanvasLayer.new()
	_ov.layer = 5
	add_child(_ov)
	_ov_red = ColorRect.new()
	_ov_red.set_anchors_preset(Control.PRESET_FULL_RECT)
	_ov_red.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov_red.color = Color(0.8, 0.0, 0.0, 0.0)
	_ov.add_child(_ov_red)
	_ov_money = _ov_label(40, Color(0.6, 1.0, 0.55))
	_ov_money.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_RIGHT)
	_ov_money.offset_left = -420
	_ov_money.offset_top = -150
	_ov_money.offset_right = -30
	_ov_money.offset_bottom = -100
	_ov_money.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_ov_weapon = _ov_label(26, Color(1, 1, 1))
	_ov_weapon.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_RIGHT)
	_ov_weapon.offset_left = -520
	_ov_weapon.offset_top = -100
	_ov_weapon.offset_right = -30
	_ov_weapon.offset_bottom = -64
	_ov_weapon.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_ov_hp = _ov_label(28, Color(1, 0.45, 0.4))
	_ov_hp.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_RIGHT)
	_ov_hp.offset_left = -420
	_ov_hp.offset_top = -195
	_ov_hp.offset_right = -30
	_ov_hp.offset_bottom = -150
	_ov_hp.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_ov_pop = _ov_label(34, Color(0.6, 1.0, 0.5))
	_ov_pop.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	_ov_pop.offset_left = 40
	_ov_pop.offset_top = -80
	_ov_pop.offset_right = 300
	_ov_pop.offset_bottom = -40


func _ov_label(size: int, col: Color) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", col)
	l.add_theme_constant_override("outline_size", 10)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ov.add_child(l)
	return l


func _process(dt: float) -> void:
	if _ov == null:
		return
	var hide_all: bool = OS.get_cmdline_user_args().has("--no-hud")
	_ov.visible = not hide_all
	var me := _me()
	if me.is_empty() or Net.spectating:
		_ov_money.text = ""
		_ov_weapon.text = ""
		_ov_hp.text = ""
		_ov_red.color.a = 0.0
		return
	_ov_money.text = "$%d" % int(me[0])
	var ammo := int(me[7])
	_ov_weapon.text = "%s  %s" % [me[6], "∞" if ammo < 0 else str(ammo)]
	var st := int(me[3])
	if st == UP:
		_ov_hp.text = "HEALTH %d/%d" % [int(me[1]), int(me[2])]
	else:
		_ov_hp.text = ST_NAMES[st].to_upper()
	var red := 0.0
	if st == DOWN:
		red = 0.28 + 0.08 * sin(Time.get_ticks_msec() * 0.006)
	elif st == UP and int(me[1]) == 1 and int(me[2]) > 1:
		red = 0.16
	_ov_red.color.a = lerpf(_ov_red.color.a, red, clampf(dt * 6.0, 0.0, 1.0))
	if _pop_t > 0.0:
		_pop_t -= dt
		_pop_merge -= dt
		_ov_pop.text = "+$%d" % _pop_amount if _pop_amount >= 0 else "-$%d" % -_pop_amount
		_ov_pop.modulate.a = clampf(_pop_t / 0.4, 0.0, 1.0)
		if _pop_t <= 0.0:
			_pop_amount = 0
	else:
		_ov_pop.text = ""


# ================================================================== voice

func voice_fx(pid: int) -> String:
	var s: Dictionary = pl.get(pid, {})
	if s.is_empty():
		return ""
	match int(s.st):
		DOWN:
			return "panic"
		BENCH, HIRE:
			return "muffled"
		OUT:
			return "radio"
	return ""


# ================================================================== results

func results_text() -> String:
	var lines: Array = []
	if laid_off:
		lines.append("EVERYONE GOT LAID OFF")
		lines.append("Made it to %s (round %d)" % [clock_text(round_no), round_no])
	else:
		lines.append("CLOCKED OUT at %s" % clock_text(round_no + 1))
	lines.append("")
	lines.append_array(extra_results())
	return "\n".join(PackedStringArray(lines))


func extra_results() -> Array:
	var lines: Array = []
	var kills := {}
	var revs := {}
	var downs := {}
	for pid in pl:
		kills[pid] = int(pl[pid].kills)
		if int(pl[pid].revives) > 0:
			revs[pid] = int(pl[pid].revives)
		if int(pl[pid].downs) > 0:
			downs[pid] = int(pl[pid].downs)
	award(lines, kills, "EMPLOYEE OF THE MONTH: %s (%d kills)")
	award(lines, revs, "TEAM PLAYER: %s (%d revives)")
	award(lines, downs, "FIRED: %s (down %d times)", "shame")
	return lines


func pname_of(pid: int) -> String:
	if pl.has(pid):
		return str(pl[pid].name)
	return super(pid)


# ================================================================== bots

## Test bots (smoke, labs, --bot clients): revive, fight, fix windows, buy, hang out.
func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not pl.has(pid):
		return {}
	var s: Dictionary = pl[pid]
	var pos := Vector2(p.global_position.x, p.global_position.z)
	var out := {"m": Vector2.ZERO, "a": p.aim_flat, "b": 0}
	var tick := int(t * 10.0) % 2 == 0
	match int(s.st):
		DOWN:
			var z := _nearest_z(pos, 14.0)
			if z > 0:
				var d: Dictionary = crowd.z[z]
				out.a = Vector3(d.x - pos.x, 0, d.z - pos.y).normalized()
				out.b = 4 if tick else 0
			return out
		BENCH, HIRE:
			return _bot_heckle(p, t)
		OUT:
			return out
	# 1. revive a downed friend nobody's chewing on
	for q in pl:
		if q == pid or int(pl[q].st) != DOWN:
			continue
		var qp = game.players_by_peer.get(q)
		if qp == null:
			continue
		var qpos := Vector2(qp.global_position.x, qp.global_position.z)
		if qpos.distance_to(pos) < 12.0 and _nearest_z(qpos, 3.0) == 0:
			if qpos.distance_to(pos) < REVIVE_R * 0.8:
				out.b = 8
			else:
				out.m = _bot_go(pos, qpos)
			return out
	# 2. fight
	var zid := _nearest_z(pos, 18.0, true)
	if zid > 0:
		var d: Dictionary = crowd.z[zid]
		var zp := Vector2(d.x, d.z)
		out.a = Vector3(zp.x - pos.x, 0, zp.y - pos.y).normalized()
		out.b = 4 if tick else 0
		var dist := zp.distance_to(pos)
		if dist < 3.0:
			out.m = (pos - zp).normalized()      # back off
		elif dist > 9.0:
			out.m = _bot_go(pos, zp) * 0.6
		else:
			out.m = Vector2(-(zp - pos).y, (zp - pos).x).normalized() * (0.4 if int(t / 3.0 + pid) % 2 == 0 else -0.4)
		return out
	# 3. fix a broken window in this room when it's quiet
	var w := _bot_window(pos)
	if w >= 0:
		var g := Floor.window_geo(w)
		var inside: Vector2 = g[0] - (g[1] as Vector2) * 0.9
		if inside.distance_to(pos) < 1.2:
			out.b = 8
		else:
			out.m = _bot_go(pos, inside)
		return out
	# 4. spend
	var goal := _bot_spend_goal(pid, s)
	if not goal.is_empty():
		var gp: Vector2 = goal[0]
		if gp.distance_to(pos) < 1.1:
			out.b = 8 if tick else 0
		else:
			out.m = _bot_go(pos, gp)
		return out
	# 6. hang out: the room centre, drifting
	var c := Vector2(Floor.START.x, Floor.START.z) + Vector2(cos(t * 0.3 + pid), sin(t * 0.3 + pid)) * 3.0
	if c.distance_to(pos) > 1.0:
		out.m = _bot_go(pos, c) * 0.6
	return out


func _bot_heckle(p, t: float) -> Dictionary:
	var out := {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 0}
	if p.grab_target == null:
		var best = null
		var bd := 1e9
		for id in _pie_pile:
			var e = game.entities.get(id)
			if e != null and is_instance_valid(e):
				var d: float = e.global_position.distance_to(p.global_position)
				if d < bd:
					bd = d
					best = e
		if best != null:
			var to: Vector3 = best.global_position - p.global_position
			out.m = Vector2(to.x, to.z).limit_length(1.0)
			out.b = 2
	else:
		out.b = 2 | (4 if fmod(t, 1.5) < 0.1 else 0)
		var z := _nearest_z(Vector2(p.global_position.x, p.global_position.z), 30.0)
		if z > 0:
			var d2: Dictionary = crowd.z[z]
			out.a = Vector3(d2.x - p.global_position.x, -0.4, d2.z - p.global_position.z).normalized()
	return out


func _nearest_z(pos: Vector2, rng: float, inside_only := false) -> int:
	var best := 0
	var bd := rng
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		if inside_only and d.st == Crowd.S_OUT:
			continue
		var dist := Vector2(d.x, d.z).distance_to(pos)
		if dist < bd:
			bd = dist
			best = id
	return best


func _bot_window(pos: Vector2) -> int:
	var r := Floor.room_at(pos.x, pos.y)
	for w in Floor.WINDOWS.size():
		if boards[w] >= Floor.BOARDS or int(Floor.WINDOWS[w][0]) != r:
			continue
		var g := Floor.window_geo(w)
		if _nearest_z(g[0], 6.0) == 0:
			return w
	return -1


func _bot_spend_goal(_pid: int, s: Dictionary) -> Array:
	var money := int(s["$"])
	var r := _room_of_pos(_bot_pos(_pid))
	# the next door on the path to the power: Copy Room, then IT Closet (chip in above $500)
	for d in [1, 3]:
		if door_paid[d] >= 0:
			if money > 500 and room_open[int(Floor.DOORS[d][2])]:
				return [_door_side(d, r)]
			break
	if str(_cur_weapon(s).w) == "STAPLER" and money >= 500:
		var wb: Array = Floor.WALLBUYS[0]
		return [Vector2(wb[2], wb[3]) + _face_off(float(wb[4]))]
	if not power and door_paid[3] < 0:
		return [Floor.BREAKER + Vector2(-0.8, 0)]
	if power and door_paid[4] >= 0 and money > 900:
		return [_door_side(4, r)]
	if power and door_paid[4] < 0:
		for pk in ["DONUT", "ENERGY DRINK"]:
			var i := _perk_index(pk)
			if not (s.perks as Array).has(pk) and money >= int(PERK_INFO[pk].price):
				var pp: Array = Floor.PERKS[i]
				return [Vector2(pp[2], pp[3]) + _face_off(float(pp[4])) * 1.2]
	return []


func _perk_index(pk: String) -> int:
	for i in Floor.PERKS.size():
		if Floor.PERKS[i][0] == pk:
			return i
	return -1


func _bot_pos(pid: int) -> Vector2:
	var p = game.players_by_peer.get(pid)
	return Vector2(p.global_position.x, p.global_position.z) if p != null else Vector2.ZERO


func _room_of_pos(v: Vector2) -> int:
	return Floor.room_at(v.x, v.y)


## The point in front of a door on the side you're on.
func _door_side(d: int, _r: int) -> Vector2:
	var dd: Array = Floor.DOORS[d]
	var c := Floor.door_center(dd)
	var a := Floor.room_center(int(dd[2]))
	var off := Vector2(0, signf(a.y - c.y)) if dd[4] == "z" else Vector2(signf(a.x - c.x), 0)
	return c + off * 0.9


## Path for bots: downhill on a breadth-first field from the goal (cached ~1 s per goal cell).
func _bot_go(from: Vector2, to: Vector2) -> Vector2:
	if from.distance_to(to) < 2.0:
		return (to - from).limit_length(1.0)
	var gc := Floor.cell_at(to.x, to.y)
	var e: Array = _bot_goals.get(gc, [])
	if e.is_empty() or _now - float(e[1]) > 1.0:
		e = [grid.bfs([crowd._walk_cell(to)]), _now]
		_bot_goals[gc] = e
		if _bot_goals.size() > 40:
			_bot_goals.clear()
	var dir: Vector2 = grid.downhill(e[0], from.x, from.y)
	if dir == Vector2.ZERO:
		return (to - from).limit_length(1.0)
	return dir


func _drive_bots(dt: float) -> void:
	_bot_t += dt
	for pid in _bots:
		game.inputs[pid] = bot_input(pid, _bot_t)
	if Net.lab == "smoke":
		game.inputs[1] = bot_input(1, _bot_t)
		if stage == "over" or (stage == "wait" and stage_t <= dt):
			_smoke["rounds"] = round_no
			_smoke["laid_off"] = laid_off
			_smoke["kills"] = stats.kills
			_smoke["shots"] = stats.shots
			_smoke["t"] = snappedf(_bot_t, 0.1)
			_smoke["results_chars"] = results_text().length()
			print("LAB smoke %s" % JSON.stringify(_smoke))
			_bots.clear()
			game.get_tree().quit()
		elif _bot_t > 900.0:
			print("LAB smoke FAIL: the shift never ended (%.0f s)" % _bot_t)
			game.get_tree().quit()


# ================================================================== labs

var _lab := {}


func _lab_bot(pid: int, nm: String, pos: Vector3, driven := true) -> void:
	game.spawn("player", pos, {"peer": pid, "name": nm, "color": Color.from_hsv(fmod(pid * 0.17, 1.0), 0.6, 0.9)})
	if driven:
		_bots.append(pid)


func _lab_start() -> void:
	match Net.lab:
		"deadline_down":
			stage = "lab"
			_lab = {"step": 0, "t": 0.0}
		"deadline_path":
			stage = "lab"
			_lab = {"sets": [[], [0], [0, 2], [1, 3], [4], [5, 6], [0, 1, 2, 3, 4, 5, 6]], "si": -1, "rooms": [], "ri": 0, "t": 0.0,
				"fails": [], "tests": 0, "max_stuck": 0.0, "closed_ok": true, "board_ok": true, "times": []}
		"deadline_scale":
			stage = "lab"
			shift_end = 99
			_lab = {"n": 1, "ns": [1, 4, 12], "ni": 0, "r": 0, "t": 0.0, "max_alive": 0, "max_packet": 0,
				"chunks": 0, "snaps": 0, "bytes": 0, "counts": {}, "bad_counts": [], "last": {}}


func _lab_tick(dt: float) -> void:
	match Net.lab:
		"deadline_down":
			_lab_down(dt)
		"deadline_scale":
			_lab_scale(dt)
		"deadline_path":
			_lab_path(dt)


const ROOM_SPOTS := {0: Vector2(0, -0.5), 1: Vector2(-18, 10), 2: Vector2(0, 13), 3: Vector2(17, 11), 4: Vector2(4, -12),
	5: Vector2(16, -12.5), 6: Vector2(-6, -9.3), 7: Vector2(-15, -9.3)}


## deadline_path: for each set of open doors and each open room, coworkers from every active entry
## reach a dummy in that room within 25 s; closed doors keep them out; none stays stuck 6 s;
## boarded windows are torn down before anyone climbs through.
func _lab_path(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	if (_lab.rooms as Array).is_empty() or int(_lab.ri) >= (_lab.rooms as Array).size():
		_lab.si = int(_lab.si) + 1
		if int(_lab.si) >= (_lab.sets as Array).size():
			lab_m["tests"] = _lab.tests
			lab_m["fails"] = _lab.fails
			lab_m["max_stuck_s"] = snappedf(float(_lab.max_stuck), 0.1)
			lab_m["closed_doors_stop_them"] = _lab.closed_ok
			lab_m["boards_first"] = _lab.board_ok
			var tt: Array = _lab.times
			tt.sort()
			lab_m["slowest_s"] = tt[-1] if not tt.is_empty() else 0.0
			var ok: bool = (_lab.fails as Array).is_empty() and bool(_lab.closed_ok) and bool(_lab.board_ok) and float(_lab.max_stuck) < 6.0
			lab_m["result"] = "ok" if ok else "FAIL"
			lab_report()
			return
		# reset doors to this set
		for d in Floor.DOORS.size():
			door_paid[d] = 0
			grid.set_door(d, false)
		room_open.fill(false)
		room_open[Floor.FARM] = true
		for d in _lab.sets[_lab.si]:
			_open_door(d, 0)
		var rooms: Array = []
		for r in 8:
			if room_open[r]:
				rooms.append(r)
		_lab.rooms = rooms
		_lab.ri = 0
		_lab.t = 0.0
		_lab.phase = "new"
		if (_lab.sets[_lab.si] as Array).is_empty():
			_lab.closed_test = true
		return
	var room: int = _lab.rooms[_lab.ri]
	var goal: Vector2 = ROOM_SPOTS[room]
	var host = game.players_by_peer.get(1)
	if host != null and host.global_position.z < 20.0:
		respawn(host, Floor.SECURITY + Vector3(0, 1, 0))
	if str(_lab.phase) == "new":
		crowd.clear_all()
		boards.fill(1)
		for e in _entries:
			if room_open[int(e.room)]:
				crowd.spawn(Crowd.INTERN, e, 9999.0, Crowd.JOG)
		_lab.n = crowd.alive()
		_lab.t = 0.0
		_lab.phase = "run"
		_lab.reached = {}
		return
	crowd.targets = [[1, goal]]
	for id in crowd.z:
		var d: Dictionary = crowd.z[id]
		_lab.max_stuck = maxf(float(_lab.max_stuck), float(d.stuck))
		if float(d.stuck) > 6.0 and float(d.stuck) - dt <= 6.0:
			print("STUCK %s at %.1f,%.1f st=%d entry=%s goal=%s" % [id, d.x, d.z, d.st, str(d.e.pos), str(goal)])
		if d.st == Crowd.S_CLIMB and str(d.e.kind) == "window" and boards[int(d.e.w)] > 0:
			_lab.board_ok = false
		if Vector2(d.x, d.z).distance_to(goal) < 1.8:
			_lab.reached[id] = true
		var cr := Floor.room_at(d.x, d.z)
		if cr >= 0 and cr < 8 and not room_open[cr]:
			_lab.closed_ok = false
	if (_lab.reached as Dictionary).size() >= int(_lab.n) or float(_lab.t) > 25.0:
		_lab.tests = int(_lab.tests) + 1
		_lab.times.append(snappedf(float(_lab.t), 0.1))
		if (_lab.reached as Dictionary).size() < int(_lab.n):
			_lab.fails.append("doors%s_room%d_%d/%d" % [str(_lab.sets[_lab.si]), room, (_lab.reached as Dictionary).size(), _lab.n])
		# closed-door check: farm only, aim at the (closed) Conference Room: nobody gets in
		if bool(_lab.get("closed_test", false)):
			_lab.closed_test = false
			crowd.clear_all()
			for e in _entries:
				if room_open[int(e.room)]:
					crowd.spawn(Crowd.INTERN, e, 9999.0, Crowd.JOG)
			_lab.phase = "closed"
			_lab.t = 0.0
			return
		_lab.ri = int(_lab.ri) + 1
		_lab.phase = "new"
	if str(_lab.get("phase", "")) == "closed":
		crowd.targets = [[1, ROOM_SPOTS[6]]]


func _lab_p(pid: int):
	return game.players_by_peer.get(pid)


## deadline_down: hits, down, crawl, fire, revive (4 s / 2 s ENERGY DRINK), interrupt, bleed out,
## back next round, solo self-revive x3, everyone down = game over.
func _lab_down(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	var t: float = _lab.t
	var host = _lab_p(1)
	if host == null:
		return
	_pstate(1)
	var s: Dictionary = pl[1]
	var next := func() -> void:
		_lab.step = int(_lab.step) + 1
		_lab.t = 0.0
	match int(_lab.step):
		0:   # solo: ENERGY DRINK self-revives 3 times, the 4th down sticks
			if t < 0.05:
				s.perks = ["ENERGY DRINK"]
				lab_m["self_revives"] = 0
			if int(s.st) == UP and int(s.get("_was_down", 0)) == 1:
				lab_m["self_revives"] = int(lab_m["self_revives"]) + 1
			if int(s.st) == UP and t > 0.3:
				for k in HITS:
					_hurt(1, 1, Vector2(host.global_position.x + 1, host.global_position.z))
			s._was_down = 1 if int(s.st) == DOWN else 0
			if t > 18.0:
				lab_m["solo_stays_down_4th"] = int(s.st) == DOWN
				_revive(1, 0)
				s.perks = []
				_lab_bot(900, "Helper", host.global_position + Vector3(3, 0.5, 0), false)
				next.call()
		1:   # 2 hits = still up, 3rd = down
			if t > 1.0 and t - dt <= 1.0:
				s.hp = s.max
				_hurt(1, 1, Vector2(0, 5))
				_hurt(1, 1, Vector2(0, 5))
				lab_m["up_after_2"] = int(s.st) == UP
				s.hit_t = 0.0
				_hurt(1, 1, Vector2(0, 5))
				lab_m["down_after_3"] = int(s.st) == DOWN
				_lab.x0 = host.global_position
				s.down_shots = 0
			elif t > 1.0:
				game.inputs[1] = {"m": Vector2(1, 0), "b": 4 if int(t * 10) % 3 == 0 else 0}
				if t > 3.5:
					var moved: float = Vector2(host.global_position.x - _lab.x0.x, host.global_position.z - _lab.x0.z).length()
					lab_m["crawl_m"] = moved
					lab_m["crawls"] = moved > 0.5 and moved < 5.0
					lab_m["fired_down"] = int(s.get("down_shots", 0)) > 0
					game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
					next.call()
		2, 3:   # revive: 4 s plain, then 2 s with ENERGY DRINK
			var bot = _lab_p(900)
			if t < dt * 1.5:
				if int(_lab.step) == 3:
					pl[900].perks = ["ENERGY DRINK"]
					if int(s.st) == UP:
						s.hit_t = 0.0
						for k in HITS:
							_hurt(1, 1, Vector2(0, 5))
				respawn(bot, host.global_position + Vector3(0.9, 0.3, 0))
				_lab.started = -1.0
			var bs: Dictionary = pl[900]
			bs.hp = bs.max
			if bot.global_position.distance_to(host.global_position) > 1.2:
				respawn(bot, host.global_position + Vector3(0.9, 0.3, 0))
			game.inputs[900] = {"m": Vector2.ZERO, "b": 8}
			if float(_lab.started) < 0.0 and float(s.rev) > 0.0:
				_lab.started = t
			if int(s.st) == UP:
				var took: float = t - maxf(float(_lab.started), 0.0)
				lab_m["revive_s" if int(_lab.step) == 2 else "revive_energy_s"] = snappedf(took, 0.05)
				game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
				next.call()
			elif t > 10.0:
				lab_m["revive_failed_%d" % _lab.step] = true
				next.call()
		4:   # a hit interrupts the revive
			var bot2 = _lab_p(900)
			if t < dt * 1.5:
				pl[900].perks = []
				s.hit_t = 0.0
				for k in HITS:
					_hurt(1, 1, Vector2(0, 5))
				respawn(bot2, host.global_position + Vector3(0.9, 0.3, 0))
			game.inputs[900] = {"m": Vector2.ZERO, "b": 8 if t < 4.5 else 0}
			if bot2.global_position.distance_to(host.global_position) > 1.2:
				respawn(bot2, host.global_position + Vector3(0.9, 0.3, 0))
			if t > 2.0 and t - dt <= 2.0:
				var before := float(s.rev)
				_hurt(900, 1, Vector2(host.global_position.x - 2, host.global_position.z))
				lab_m["interrupted"] = before > 0.3 and float(s.rev) == 0.0
			if t > 5.0:
				game.inputs[900] = {"m": Vector2.ZERO, "b": 0}
				next.call()
		5:   # nobody helps: bleed out to the balcony
			if t > BLEED_T + 1.0:
				lab_m["benched"] = int(s.st) == BENCH
				lab_m["on_balcony"] = host.global_position.y > Floor.BALCONY_Y - 0.5
				_start_round()
				stage = "lab"
				crowd.clear_all()
				queue = 0
				lab_m["back_next_round"] = int(s.st) == UP and host.global_position.y < 3.0
				next.call()
		6:   # everyone down = game over
			if t > 0.5 and t - dt <= 0.5:
				for pid in [1, 900]:
					pl[pid].hit_t = 0.0
					for k in HITS:
						_hurt(pid, 1, Vector2(0, 5))
			if t > 1.0:
				lab_m["game_over"] = bool(lab_m.get("game_over", false))
				var ok: bool = lab_m.get("down_after_3", false) and lab_m.get("up_after_2", false) and lab_m.get("crawls", false) \
					and lab_m.get("fired_down", false) and absf(float(lab_m.get("revive_s", 0)) - REVIVE_T) < 0.35 \
					and absf(float(lab_m.get("revive_energy_s", 0)) - REVIVE_T * 0.5) < 0.35 and lab_m.get("interrupted", false) \
					and lab_m.get("benched", false) and lab_m.get("on_balcony", false) and lab_m.get("back_next_round", false) \
					and lab_m.get("game_over", false) and int(lab_m.get("self_revives", 0)) == 3 and lab_m.get("solo_stays_down_4th", false)
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()


## deadline_scale: rounds 1-10 at n = 1, 4 and 12 (bots are invincible, coworkers drop after 9 s):
## counts match the formula, never more than 24 alive, packet <= 400 B, snapshot chunks per tick.
func _lab_scale(dt: float) -> void:
	_lab.t = float(_lab.t) + dt
	if stage == "lab":
		# set up the next n
		var want: int = _lab.ns[_lab.ni]
		var have := players().size()
		for k in range(have, want):
			_lab_bot(900 + k, "Bot%d" % k, Floor.START + Vector3((k % 6) * 1.5 - 4, 0.5, (k / 6) * 1.5))
		for pid in _bots:
			_pstate(pid)
		_pstate(1)
		round_no = 0
		_lab.r = 0
		stage = "break"
		stage_t = 0.5
		return
	for pid in pl:
		game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
	# coworkers drop after a few seconds so rounds move on
	for id in crowd.z.keys():
		if float(crowd.z[id].life) > 9.0:
			crowd.kill(id, Vector2(1, 0), 0, "lab")
	_lab.max_alive = maxi(int(_lab.max_alive), crowd.alive())
	_lab.max_packet = maxi(int(_lab.max_packet), crowd.last_packet)
	if crowd.alive() > CAP:
		_lab.over_cap = true
	# snapshot chunks (same rule as game.gd: entities that moved, 32 per packet), 30 Hz
	_lab.snap_t = float(_lab.get("snap_t", 0.0)) + dt
	if float(_lab.snap_t) >= 1.0 / 30.0:
		_lab.snap_t = 0.0
		var moved := 0
		var last: Dictionary = _lab.last
		for id in game.entities:
			var e = game.entities[id]
			if not is_instance_valid(e) or not e.net_sync:
				continue
			var pos: Vector3 = e.global_position
			if not last.has(id) or (last[id] as Vector3).distance_squared_to(pos) > 0.000004:
				moved += 1
			last[id] = pos
		_lab.chunks = int(_lab.chunks) + ceili(moved / 32.0)
		_lab.snaps = int(_lab.snaps) + 1
	_lab.bytes = int(_lab.bytes) + 0
	if stage == "wave" and int(_lab.r) != round_no:
		_lab.r = round_no
		var n := _shift_n()
		var k := "n%d_r%d" % [n, round_no]
		_lab.counts[k] = round_total
		if round_total != count_for(round_no, n):
			_lab.bad_counts.append(k)
	if stage == "break" and round_no >= 10:
		var n2 := _shift_n()
		lab_m["n%d_max_alive" % n2] = _lab.max_alive
		lab_m["n%d_cap" % n2] = cap_for(n2)
		lab_m["n%d_r10" % n2] = _lab.counts.get("n%d_r10" % n2, 0)
		lab_m["n%d_kbs_per_client" % n2] = snappedf(float(_lab.max_packet) * Crowd.SEND_HZ / 1024.0, 0.01)
		if int(_lab.max_alive) > cap_for(n2):
			_lab.over_cap = true
		_lab.max_alive = 0
		_lab.ni = int(_lab.ni) + 1
		if int(_lab.ni) >= (_lab.ns as Array).size():
			lab_m["max_packet_bytes"] = _lab.max_packet
			lab_m["chunks_per_snapshot"] = snappedf(float(_lab.chunks) / maxf(1.0, float(_lab.snaps)), 0.01)
			lab_m["bad_counts"] = _lab.bad_counts
			lab_m["over_cap"] = _lab.get("over_cap", false)
			var ok: bool = (_lab.bad_counts as Array).is_empty() and not bool(lab_m.over_cap) and int(_lab.max_packet) <= 400 \
				and float(lab_m.chunks_per_snapshot) <= 1.5
			lab_m["result"] = "ok" if ok else "FAIL"
			lab_report()
			return
		stage = "lab"
		crowd.clear_all()
		queue = 0
	# skip the long breaks
	if stage == "break" and stage_t > 0.5:
		stage_t = 0.5
