extends "res://scripts/modes/mode.gd"
## Teams. RED vs BLUE, one rope, one mud pit. Pull the flag past your line. Best of 3.
## Jump while holding the rope = HEAVE. Teammates heaving on the same beat get a big SYNCED bonus.
## Slap opponents off the rope. Tape the rope to your stump (Use); the other team can rip it off (Use again).
## Final round: tow trucks.

const SEGS := 25
const SEG_LEN := 0.8
const WIN_X := 5.0
const STUMPS := [Vector3(-13.5, 0.5, 0), Vector3(13.5, 0.5, 0)]
const HEAVE := 28.0
const SYNC_WINDOW := 0.35

var rope: Array = []      # segment entities
var joints: Array = []
var flag_idx := SEGS / 2
var points := [0, 0]
var round_n := 1
var _pause := 0.0
var _prev_b := {}
var _heave_t := {}        # peer -> time of last heave
var heaves := {}          # peer -> synced heaves
var tapes := {}
var rips := {}
var trucks: Array = []
var _clock := 0.0
var _winner := -1


func _init() -> void:
	cam_dist = 11.0
	cam_pitch = -30.0
	title = "TUG OF WAR"
	blurb = "Pull the flag past your line. JUMP while holding = HEAVE (in sync with your team!).\nSlap them off the rope. Use = tape the rope to your stump."
	time_left = 180.0
	allow_tape = true
	cam_fixed = true
	cam_focus = Vector3(0, 0, 0)
	cam_offset = Vector3(0, 16, 15)


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	var side := -1.0 if t == 0 else 1.0
	return Vector3(side * (6.5 + (idx / 2 % 3) * 1.6), 1.3, ((idx / 2) % 2) * 1.2 - 0.6 + randf_range(-0.2, 0.2))


func build_static() -> void:
	Build.box(self, Vector3(40, 1, 20), Vector3(0, -0.5, 0), GRASS)
	var mud := Build.box(self, Vector3(4.5, 0.06, 20), Vector3(0, 0.02, 0), Color(0.35, 0.25, 0.15))
	mud.set_meta("slippery", true)
	(mud as StaticBody3D).physics_material_override = PhysicsMaterial.new()
	(mud as StaticBody3D).physics_material_override.friction = 0.05
	for t in 2:
		var side := -1.0 if t == 0 else 1.0
		Build.box(self, Vector3(0.25, 0.04, 20), Vector3(side * WIN_X, 0.03, 0), TEAM_COLORS[t], Vector3.ZERO, false)
		Build.label(self, TEAM_NAMES[t], Vector3(side * 12, 3.0, -6), 110, TEAM_COLORS[t])
		Build.label(self, "pull the flag\npast this line", Vector3(side * WIN_X, 0.06, 4.5), 36, TEAM_COLORS[t].lightened(0.3), false).rotation_degrees.x = -90
	Build.fence_wall(self, Vector3(40, 1.0, 0.2), Vector3(0, 0.5, -10))
	Build.fence_wall(self, Vector3(40, 1.0, 0.2), Vector3(0, 0.5, 10))
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 0), Vector2(20, 10), 16, "nwe")

func server_start() -> void:
	for t in 2:
		game.spawn("prop", STUMPS[t], {"shape": "cyl", "radius": 0.6, "height": 1.0, "color": DARK_WOOD, "model": "nature/stump_round",
			"frozen": true, "nograb": true, "fragility": 0.0, "mass": 500.0})
	_make_rope()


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
	var x0 := -(SEGS - 1) * SEG_LEN * 0.5
	for i in SEGS:
		var parts: Array = [{"shape": "cyl", "radius": 0.11, "height": SEG_LEN, "rot": Vector3(0, 0, 90), "color": Color(0.85, 0.75, 0.5)}]
		if i == flag_idx:
			parts.append({"shape": "cyl", "radius": 0.03, "height": 1.2, "offset": Vector3(0, 0.6, 0), "color": WHITE, "nocol": true})
			parts.append({"size": Vector3(0.6, 0.4, 0.03), "offset": Vector3(0.3, 1.0, 0), "color": Color(1, 0.9, 0.1), "nocol": true})
		var seg = game.spawn("prop", Vector3(x0 + i * SEG_LEN, 0.15, 0), {"parts": parts, "mass": 4.0, "fragility": 0.0,
			"damp": 0.3, "adamp": 2.0, "friction": 0.6})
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


func _start_round() -> void:
	_make_rope()
	for p in players():
		respawn(p, spawn_point(p.peer_id, randi() % 6))
	if round_n == 3 or (points[0] == 1 and points[1] == 1):
		_bring_trucks()
	game.announce("ROUND %d" % round_n, true)


func _bring_trucks() -> void:
	if not trucks.is_empty():
		return
	for t in 2:
		var side := -1.0 if t == 0 else 1.0
		trucks.append(game.spawn("vehicle", Transform3D(Basis(Vector3.UP, -side * PI * 0.5), Vector3(side * 15.5, 1.0, -4.0)), {"kind": "towtruck", "color": TEAM_COLORS[t]}))
	game.announce("FINAL ROUND: TOW TRUCKS. Tape the rope to one!", true)


var _dummies: Array = []


## Headless test (--lab=tug): host + 1 dummy on RED, 2 dummies on BLUE, everyone grabs and pulls.
func _lab_tug(dt: float) -> void:
	if Net.lab != "tug":
		return
	if _dummies.is_empty():
		teams[900] = 0
		teams[901] = 1
		teams[902] = 1
		for k in 3:
			var pid := 900 + k
			var t: int = teams[pid]
			var x := (-4.5 - k * 0.8) if t == 0 else (4.0 + k * 1.2)
			_dummies.append(game.spawn("player", Vector3(x, 1.3, 0.9), {"peer": pid, "name": "D%d" % k, "color": Color.GRAY, "team": t, "hat": TEAM_COLORS[t]}))
		var me = game.players_by_peer.get(1)
		teams[1] = 0
		me.team = 0
		respawn(me, Vector3(-5.5, 1.3, 0.9))
	var all: Array = _dummies + [game.players_by_peer.get(1)]
	for p in all:
		var side := -1.0 if p.team == 0 else 1.0
		var b := 2
		if p.team == 1 and fmod(_clock, 1.0) < 0.05 and _clock > 3.0:
			b |= 1  # blue heaves in sync once a second
		var m := Vector2(0, -1) if _clock < 1.0 else Vector2(side, 0)
		game.inputs[p.peer_id] = {"m": m, "b": b}
		var held: bool = p.grab_target != null and is_instance_valid(p.grab_target) and p.grab_target.has_meta("rope")
		lab_m["held_frames"] = lab_m.get("held_frames", 0) + (1 if held else 0)
	var gap := 0.0
	for i in rope.size() - 1:
		if is_instance_valid(rope[i]) and is_instance_valid(rope[i + 1]):
			gap = maxf(gap, rope[i].global_position.distance_to(rope[i + 1].global_position))
	lab_m["max_seg_gap"] = maxf(lab_m.get("max_seg_gap", 0.0), gap)
	if is_instance_valid(rope[flag_idx]):
		lab_m["flag_x"] = rope[flag_idx].global_position.x
	lab_m["points"] = points
	lab_m["synced_heaves"] = heaves.values().reduce(func(a, c): return a + c, 0)
	if _clock > 12.0 or points[0] + points[1] > 0:
		lab_m["t"] = _clock
		lab_report()


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	_lab_tug(dt)
	if _winner >= 0:
		return
	if _pause > 0.0:
		_pause -= dt
		if _pause <= 0.0:
			_start_round()
		return
	# HEAVE
	for p in players():
		var b: int = game.inputs.get(p.peer_id, {}).get("b", 0)
		var pressed: int = b & ~int(_prev_b.get(p.peer_id, 0))
		_prev_b[p.peer_id] = b
		var seg = p.grab_target
		if not (pressed & 1) or seg == null or not is_instance_valid(seg) or not seg.has_meta("rope") or p.team < 0:
			continue
		var mates := 0
		for q in team_players(p.team):
			if q != p and _clock - float(_heave_t.get(q.peer_id, -10.0)) < SYNC_WINDOW:
				mates += 1
		_heave_t[p.peer_id] = _clock
		var side := -1.0 if p.team == 0 else 1.0
		var k := HEAVE * (1.0 + mates * 1.5)
		seg.apply_central_impulse(Vector3(side * k, 0, 0))
		p.apply_central_impulse(Vector3(side * k * 0.5, 0, 0))
		if mates > 0:
			heaves[p.peer_id] = heaves.get(p.peer_id, 0) + 1
			game.fx("poof", seg.global_position, 0.5 + mates * 0.3)
			game.announce("%s: SYNCED HEAVE x%d" % [TEAM_NAMES[p.team], mates + 1])
	# Score
	var flag = rope[flag_idx] if flag_idx < rope.size() else null
	if flag != null and is_instance_valid(flag):
		var fx: float = flag.global_position.x
		var t := -1
		if fx < -WIN_X:
			t = 0
		elif fx > WIN_X:
			t = 1
		if t >= 0:
			points[t] += 1
			game.announce("%s TAKES ROUND %d" % [TEAM_NAMES[t], round_n], true)
			game.fx("boom", flag.global_position, 0.8)
			round_n += 1
			if points[t] >= 2:
				_winner = t
			else:
				_pause = 3.0


func on_player_fell(p) -> void:
	respawn(p, spawn_point(p.peer_id, randi() % 6))


func on_prop_fell(prop) -> void:
	if rope.has(prop):
		_pause = 0.1  # rope got yeeted, re-rack it
		return
	super.on_prop_fell(prop)


func on_tape(_a, _b, by := 0) -> void:
	if by != 0:
		tapes[by] = tapes.get(by, 0) + 1
		game.announce("%s taped the rope down!" % pname_of(by))


func on_untape(_a, by: int) -> void:
	rips[by] = rips.get(by, 0) + 1
	game.announce("%s ripped the tape!" % pname_of(by))


## Client prompt while holding the rope.
func prompt_for(p) -> String:
	if not (int(p.net_flags) & 1):
		return ""
	for s in rope:
		if is_instance_valid(s) and s.global_position.distance_to(p.global_position) < 1.6:
			return "{jump} HEAVE (on the same beat as your team!)"
	return ""


func is_over() -> bool:
	return _winner >= 0 or time_left == 0.0


func hud() -> Dictionary:
	var lines: Array = ["RED %d  -  %d BLUE" % [points[0], points[1]], "Round %d" % round_n]
	var flag = rope[flag_idx] if flag_idx < rope.size() else null
	if flag != null and is_instance_valid(flag):
		var fx: float = flag.global_position.x
		var bar := ""
		for i in 21:
			var x := -WIN_X + i * WIN_X / 10.0
			bar += "|" if absf(x - fx) < WIN_X / 20.0 else "-"
		lines.append("RED [%s] BLUE" % bar)
	return {"title": title, "timer": time_left, "lines": lines}


func results_text() -> String:
	var lines: Array = ["TUG OF WAR", ""]
	var w := _winner
	if w < 0:
		w = 0 if points[0] > points[1] else (1 if points[1] > points[0] else -1)
	if w >= 0:
		var names: Array = []
		for pid in teams:
			if teams[pid] == w and game.players_by_peer.has(pid):
				names.append(pname_of(pid))
		lines.append("%s WINS %d-%d" % [TEAM_NAMES[w], points[w], points[1 - w]])
		note_all(team_ids(w), "Won tug of war")
		lines.append(", ".join(PackedStringArray(names)))
	else:
		lines.append("A DRAW. Everyone is covered in mud for nothing.")
	lines.append("")
	award(lines, heaves, "Heave captain: %s (%d synced heaves)")
	award(lines, tapes, "Rules lawyer: %s (taped the rope %d times)", "shame")
	award(lines, rips, "Tape ripper: %s (%d)")
	return "\n".join(PackedStringArray(lines))
