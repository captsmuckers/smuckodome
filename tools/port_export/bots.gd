extends RefCounted
## Golden cases: scripts/bot_brain.gd + scripts/bots.gd (C#: port/core/Bots/Bots.cs BotRules,
## tests: port/tests/Bots/BotRulesTests.cs). Card L1-32.
## Net.players is set per item (the export runs with the Net autoload in the tree) and restored at the end.
## steer() is not golden: it reads Engine.get_physics_frames() (always 0 here); the C# tests check it by scenario.

const BB = preload("res://scripts/bot_brain.gd")
const Bots = preload("res://scripts/bots.gd")
const SRC := "scripts/bot_brain.gd"
const SRC2 := "scripts/bots.gd"

const NAMES := ["", "Smucko", "Bot Barb", "Bot Pip", "a", "Zed 99", "  spaced  ", "é", "日本", "x_y-z", "NAME", "Bot Opal"]


func _v2(v: Vector2) -> Array:
	return [v.x, v.y]


func _v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func run(w) -> void:
	var saved: Dictionary = Net.players.duplicate(true)
	var g := RandomNumberGenerator.new()
	g.seed = 5309
	var items: Array

	# skill(pid): global seed(s), salt drawn once (randi() % 100000), then a hash. "next" = the next randi() after
	# the call (proves exactly one draw, or none when the roster has a skill).
	items = []
	for k in 400:
		var s: int = k * 7919 + 13
		var pid: int = [1, 2, 800, 801, 814, 900, 1234567, 2147483647, 0, -5][k % 10] if k < 40 else g.randi_range(1, 99999)
		var nm: String = NAMES[k % NAMES.size()] if k % 13 != 0 else ""
		var has_entry := k % 17 != 5
		var roster = null
		if k % 9 == 4:
			roster = [0.5, -0.3, 1.7, 0.0, 1.0, 0.123456789, 0.99][(k / 9) % 7]
		Net.players = {}
		if has_entry:
			Net.players[pid] = {"name": nm}
			if roster != null:
				Net.players[pid]["skill"] = roster
		BB._salt = -1
		seed(s)
		var sk := BB.skill(pid)
		var salt_after: int = BB._salt
		var nxt := randi()
		items.append({"id": "skill#%d pid=%d" % [k, pid],
			"in": {"seed": s, "pid": pid, "name": nm if has_entry else "", "roster": roster if has_entry else null},
			"out": {"skill": sk, "salt": salt_after, "next": nxt}})
	w.write_case("skill", SRC, items)

	# skill twice in a row: the salt is drawn once only.
	items = []
	for k in 60:
		var s := 100 + k
		Net.players = {}
		var a := g.randi_range(1, 2000)
		var b := g.randi_range(1, 2000)
		BB._salt = -1
		seed(s)
		var s1 := BB.skill(a)
		var s2 := BB.skill(b)
		var s3 := BB.skill(a)
		items.append({"id": "skill2#%d" % k, "in": {"seed": s, "a": a, "b": b},
			"out": {"s1": s1, "s2": s2, "s3": s3, "salt": BB._salt, "next": randi()}})
	w.write_case("skill_twice", SRC, items)

	# reaction(skill) over 0..1 (the roster sets the skill; no draw).
	items = []
	for k in 201:
		var sk: float = float(k) / 200.0 if k < 200 else 0.35
		Net.players = {7: {"skill": sk}}
		items.append({"id": "reaction#%d" % k, "in": {"skill": sk}, "out": BB.reaction(7)})
	w.write_case("reaction", SRC, items)

	# aim_error(skill, worst): two global randf_range draws after seed(s).
	items = []
	for k in 300:
		var sk: float = [0.0, 1.0, 0.35, 0.5][k % 4] if k < 8 else snappedf(g.randf(), 0.001)
		var worst: float = [2.0, 0.0, 5.5, 1.0][k % 4] if k % 3 == 0 else snappedf(g.randf_range(0.0, 6.0), 0.01)
		var s := 4000 + k
		Net.players = {3: {"skill": sk}}
		seed(s)
		var e: Vector3
		var used_default := k % 5 == 0
		if used_default:
			e = BB.aim_error(3)
			worst = 2.0
		else:
			e = BB.aim_error(3, worst)
		items.append({"id": "aim#%d" % k, "in": {"seed": s, "skill": sk, "worst": worst, "default_worst": used_default},
			"out": {"e": _v3(e), "next": randi()}})
	w.write_case("aim_error", SRC, items)

	# press(m, bit, want) sequences on one memory.
	items = []
	for k in 120:
		var m := {}
		var ops: Array = []
		var got: Array = []
		for j in 25:
			var bit: int = [1, 2, 4, 8, 16, 32, 64, 128, 256][g.randi_range(0, 8)] if k % 4 != 0 else [1, 2][g.randi_range(0, 1)]
			var want := g.randf() < 0.65
			ops.append([bit, want])
			got.append(BB.press(m, bit, want))
		items.append({"id": "press#%d" % k, "in": {"ops": ops}, "out": got})
	w.write_case("press", SRC, items)

	# flat_dir(a, b)
	items = []
	var fixed := [[Vector3.ZERO, Vector3.ZERO], [Vector3.ZERO, Vector3(0, 5, 0)], [Vector3.ZERO, Vector3(0.005, 0, 0.005)],
		[Vector3.ZERO, Vector3(0.01, 0, 0)], [Vector3.ZERO, Vector3(0.0101, 3, 0)], [Vector3(1, 2, 3), Vector3(4, -2, 7)],
		[Vector3(-3, 0, -3), Vector3(3, 0, 3)], [Vector3(100, 0, 0), Vector3(-100, 0, 0.0001)]]
	for p in fixed:
		items.append({"id": "flat %s->%s" % [p[0], p[1]], "in": {"a": _v3(p[0]), "b": _v3(p[1])}, "out": _v3(BB.flat_dir(p[0], p[1]))})
	for k in 300:
		var sc: float = [0.01, 1.0, 50.0][k % 3]
		var a := Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1)) * sc
		var b := Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1)) * sc
		items.append({"id": "flat#%d" % k, "in": {"a": _v3(a), "b": _v3(b)}, "out": _v3(BB.flat_dir(a, b))})
	w.write_case("flat_dir", SRC, items)

	# clock(): frames / ticks per second. Only the current values can be read here, so a few items.
	items = [{"id": "clock now", "in": {"frames": Engine.get_physics_frames(), "tps": Engine.physics_ticks_per_second},
		"out": BB.clock()}]
	w.write_case("clock", SRC, items)

	# wander(pid, t) (bots.gd) and round_mode's default bot_input (needs an instance: a bare RoundMode node).
	items = []
	var rm = load("res://scripts/modes/round_mode.gd").new()
	for k in 400:
		var pid: int = [800, 801, 814, 1, 0, 960][k % 6] if k < 60 else g.randi_range(1, 3000)
		var t: float = float(k) * 0.05 if k < 200 else snappedf(g.randf_range(0.0, 600.0), 0.001)
		var a: Dictionary = Bots.wander(pid, t)
		var b: Dictionary = rm.bot_input(pid, t)
		items.append({"id": "wander#%d pid=%d t=%s" % [k, pid, t], "in": {"pid": pid, "t": t},
			"out": {"wander": {"m": _v2(a.m), "b": a.b}, "round": {"m": _v2(b.m), "b": b.b}}})
	rm.free()
	w.write_case("wander", SRC2, items)

	# vote_ok(n, lo, hi, bots_on)
	items = []
	for n in range(0, 10):
		for lo in range(1, 6):
			for hi in [1, 2, 4, 8, 16]:
				for on in [false, true]:
					items.append({"id": "vote n=%d lo=%d hi=%d on=%s" % [n, lo, hi, on], "in": {"n": n, "lo": lo, "hi": hi, "on": on},
						"out": Bots.vote_ok(n, lo, hi, on)})
	w.write_case("vote_ok", SRC2, items)

	# filler(k): name and colour of the k-th generic filler. fill() needs a running game, so the two expressions of
	# bots.gd:115 are evaluated here exactly as written (NAMES[k % NAMES.size()], Color.from_hsv(...)).
	items = []
	for k in 40:
		var c := Color.from_hsv(fmod(0.13 + k * 0.29, 1.0), 0.55, 0.9)
		items.append({"id": "filler#%d" % k, "in": {"k": k},
			"out": {"name": Bots.NAMES[k % Bots.NAMES.size()], "color": [c.r, c.g, c.b, c.a]}})
	w.write_case("filler", SRC2, items)

	Net.players = saved
	BB._salt = -1
