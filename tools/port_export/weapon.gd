extends RefCounted
## Golden cases: scripts/feel/weapon_feel.gd (C#: port/core/Feel/WeaponFeel.cs, tests: port/tests/Feel/WeaponFeelTests.cs).

const WF = preload("res://scripts/feel/weapon_feel.gd")
const SRC := "scripts/feel/weapon_feel.gd"


func _v2(v: Vector2) -> Array:
	return [v.x, v.y]


func _v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _table(tn: String) -> Dictionary:
	return WF.DEADLINE if tn == "deadline" else WF.PAINTBALL


func _names(tn: String) -> Array:
	var out: Array = _table(tn).keys()
	out.append_array(["", "nope", "marker" if tn == "deadline" else "P9 PISTOL"])   # unknown names -> default row
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 7104
	var items: Array

	# The tables themselves (constants and every row, as stored; null = key absent).
	items = []
	items.append({"id": "constants", "in": {}, "out": {"BUFFER_T": WF.BUFFER_T, "RECOVER_DELAY": WF.RECOVER_DELAY,
		"RECOVER_RATE": WF.RECOVER_RATE, "RESET_T": WF.RESET_T, "ADS_RECOIL": WF.ADS_RECOIL, "LOOP": WF.LOOP,
		"CLASSES": WF.CLASSES, "STAGES": WF.STAGES, "DL_SPREAD": WF.DL_SPREAD, "DL_BLOOM_HOLD": WF.DL_BLOOM_HOLD,
		"DL_BLOOM_DECAY": WF.DL_BLOOM_DECAY}})
	for tn in ["deadline", "paintball"]:
		for wn in _names(tn):
			var r: Dictionary = WF.row(_table(tn), wn)
			items.append({"id": "row %s %s" % [tn, wn], "in": {"table": tn, "name": wn},
				"out": {"class": r.get("class", "medium"), "pattern": r.get("pattern", []), "bloom": r.get("bloom"),
					"stages": r.get("stages"), "cls": WF.cls(_table(tn), wn)}})
	w.write_case("weapon_tables", SRC, items)

	# kick(table, name, i) for every weapon, shots 0..23 (past the end: the LOOP repeat).
	items = []
	for tn in ["deadline", "paintball"]:
		for wn in _names(tn):
			var ks: Array = []
			for i in 24:
				ks.append(_v2(WF.kick(_table(tn), wn, i)))
			items.append({"id": "kick %s %s" % [tn, wn], "in": {"table": tn, "name": wn, "n": 24}, "out": ks})
	w.write_case("weapon_kick", SRC, items)

	# reload_plan, ads_step, dl_spread, dl_bloom_add.
	items = []
	for tn in ["deadline", "paintball"]:
		for wn in _names(tn):
			for total in [0.0, 1.0, 1.5, 2.1, 3.3333, 0.07]:
				var p: Dictionary = WF.reload_plan(_table(tn), wn, total)
				items.append({"id": "reload %s %s %s" % [tn, wn, total], "in": {"table": tn, "name": wn, "total": total}, "out": p})
	w.write_case("weapon_reload", SRC, items)

	items = []
	for k in 400:
		var tn: String = ["deadline", "paintball"][k % 2]
		var names := _names(tn)
		var wn: String = names[g.randi_range(0, names.size() - 1)]
		var kk: float = [0.0, 1.0, g.randf(), g.randf(), -0.2, 1.3][k % 6]
		var want := g.randf() < 0.5
		var dt: float = [1.0 / 60.0, 0.0, 0.5, g.randf_range(0.0, 0.1)][k % 4]
		items.append({"id": "ads#%d" % k, "in": {"table": tn, "name": wn, "k": kk, "want": want, "dt": dt},
			"out": WF.ads_step(kk, want, _table(tn), wn, dt)})
	w.write_case("weapon_ads", SRC, items)

	items = []
	var dl_names := _names("deadline")
	for k in 400:
		var wn: String = dl_names[g.randi_range(0, dl_names.size() - 1)]
		var ads: float = [0.0, 1.0, g.randf(), -0.5, 1.5][k % 5]
		var speed: float = [0.0, 5.5, 8.25, 20.0, g.randf_range(0.0, 10.0), -3.0][k % 6]
		var air := g.randf() < 0.3
		var bloom: float = [0.0, g.randf_range(0.0, 0.02)][k % 2]
		items.append({"id": "dl_spread#%d" % k, "in": {"name": wn, "ads": ads, "speed": speed, "air": air, "bloom": bloom},
			"out": {"spread": WF.dl_spread(wn, ads, speed, air, bloom), "bloom_add": WF.dl_bloom_add(wn)}})
	w.write_case("weapon_dl_spread", SRC, items)

	# The input buffer: op scripts against one Dictionary.
	items = []
	var actions := ["fire", "reload", "swap", "melee"]
	for k in 120:
		var buf := {}
		var ops: Array = []
		var got: Array = []
		var now := 0.0
		for i in 25:
			now += [0.0, 0.05, 0.12, 0.13, g.randf_range(0.0, 0.2)][g.randi_range(0, 4)]
			var a: String = actions[g.randi_range(0, 3)]
			match g.randi_range(0, 2):
				0:
					WF.buf_press(buf, a, now)
					ops.append(["press", a, now])
					got.append(null)
				1:
					ops.append(["want", a, now])
					got.append(WF.buf_want(buf, a, now))
				2:
					WF.buf_take(buf, a)
					ops.append(["take", a, now])
					got.append(null)
		items.append({"id": "buf#%d" % k, "in": {"ops": ops}, "out": {"results": got, "keys": buf.keys().size()}})
	w.write_case("weapon_buf", SRC, items)

	# shot_rng(pid, n, k): the seed formula (64-bit wrap) and the first draws.
	items = []
	var trip: Array = [[1, 0, 0], [0, 0, 0], [0, 0, -1], [1, 1, 0], [2, 7, 3], [-1, 5, 2], [2147483647, 99999, 7],
		[123456789, 2147483647, 11], [-2147483648, -5, -2]]
	for k in 200:
		trip.append([g.randi_range(1, 2147483647), g.randi_range(0, 5000), g.randi_range(0, 11)])
	for t in trip:
		var r: RandomNumberGenerator = WF.shot_rng(t[0], t[1], t[2])
		var seed_v: int = r.seed
		var draws: Array = [r.randf(), r.randf(), r.randi(), r.randf_range(-1.0, 1.0), r.randi_range(0, 99)]
		items.append({"id": "shot_rng(%d,%d,%d)" % t, "in": {"pid": t[0], "n": t[1], "k": t[2]},
			"out": {"seed": seed_v, "draws": draws, "state": r.state}})
	w.write_case("weapon_shot_rng", SRC, items)

	# dev_of(aim, d): float32 vector math. Includes straight up / down aims (the side fallback) and d behind the aim.
	items = []
	var aims: Array = [Vector3(0, 0, -1), Vector3(0, 1, 0), Vector3(0, -1, 0), Vector3(0, 0.99999, 0.001), Vector3(1, 0, 0),
		Vector3(0, 0, 0)]
	for k in 300:
		var aim: Vector3 = aims[k] if k < aims.size() else Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1))
		var d: Vector3 = aim.normalized() + Vector3(g.randf_range(-0.1, 0.1), g.randf_range(-0.1, 0.1), g.randf_range(-0.1, 0.1))
		if k % 17 == 0:
			d = -d
		items.append({"id": "dev_of#%d" % k, "in": {"aim": _v3(aim), "d": _v3(d)}, "out": _v2(WF.dev_of(aim, d))})
	w.write_case("weapon_dev_of", SRC, items)

	# dev_match(srv_log, pid, cl).
	items = []
	for k in 200:
		var pid := g.randi_range(1, 3)
		var srv: Array = []
		var cl: Array = []
		for i in g.randi_range(0, 14):
			var n := g.randi_range(0, 6)
			var kk := g.randi_range(0, 2)
			var v := Vector2(g.randf_range(-0.03, 0.03), g.randf_range(-0.03, 0.03)) * (0.1 if g.randf() < 0.3 else 1.0)
			srv.append([g.randi_range(1, 3) if g.randf() < 0.3 else pid, n, kk, v])
			if g.randf() < 0.8:
				var c := v + Vector2(g.randf_range(-0.004, 0.004), g.randf_range(-0.004, 0.004)) * (5.0 if g.randf() < 0.2 else 1.0)
				cl.append([n if g.randf() < 0.9 else n + 1, kk, c])
		var srv_j: Array = []
		for e in srv:
			srv_j.append([e[0], e[1], e[2], _v2(e[3])])
		var cl_j: Array = []
		for e in cl:
			cl_j.append([e[0], e[1], _v2(e[2])])
		items.append({"id": "dev_match#%d" % k, "in": {"srv": srv_j, "pid": pid, "cl": cl_j}, "out": WF.dev_match(srv, pid, cl)})
	w.write_case("weapon_dev_match", SRC, items)
