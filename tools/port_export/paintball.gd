extends RefCounted
## Golden cases: scripts/modes/paintball/guns.gd (C#: port/core/Paintball/Guns.cs, tests: port/tests/Paintball/PaintballGunsTests.cs).
## capsule_hit is not here (Geometry3D: ported with the engine-side paintball code).

const Guns = preload("res://scripts/modes/paintball/guns.gd")
const SRC := "scripts/modes/paintball/guns.gd"


func _v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _rv(g: RandomNumberGenerator, s: float) -> Vector3:
	return Vector3(g.randf_range(-s, s), g.randf_range(-s, s), g.randf_range(-s, s))


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 9152
	var items: Array
	var ids: Array = Guns.IDS.duplicate()
	ids.append_array(["", "nope", "MARKER"])   # unknown ids fall back to the marker

	items = [{"id": "constants", "in": {}, "out": {"IDS": Guns.IDS, "HP": Guns.HP, "BLOOM_DECAY": Guns.BLOOM_DECAY,
		"BLOOM_HOLD": Guns.BLOOM_HOLD, "CROUCH_K": Guns.CROUCH_K, "AIR_SPREAD": Guns.AIR_SPREAD,
		"SPRINT_SPREAD": Guns.SPRINT_SPREAD, "CAP_R": Guns.CAP_R, "CAP_LO": Guns.CAP_LO, "CAP_HI": Guns.CAP_HI,
		"CAP_HI_CROUCH": Guns.CAP_HI_CROUCH, "HEAD_Y": Guns.HEAD_Y, "HEAD_Y_CROUCH": Guns.HEAD_Y_CROUCH,
		"BIG_HEAD_R": Guns.BIG_HEAD_R, "BIG_HEAD_Y": Guns.BIG_HEAD_Y, "HIST_LEN": Guns.HIST_LEN,
		"INTERP_DELAY": Guns.INTERP_DELAY, "REWIND_MAX": Guns.REWIND_MAX}}]
	for id in ids:
		items.append({"id": "w(%s)" % id, "in": {"wid": id}, "out": Guns.w(id)})
	w.write_case("guns_table", SRC, items)

	items = []
	for k in 500:
		var id: String = ids[k % ids.size()]
		var ads: float = [0.0, 1.0, g.randf(), -0.5, 1.5][k % 5]
		var speed: float = [0.0, 5.5, 8.25, 30.0, g.randf_range(0.0, 10.0), -2.0][k % 6]
		var crouch := g.randf() < 0.3
		var air := g.randf() < 0.3
		var sprint := g.randf() < 0.3
		var bloom: float = [0.0, g.randf_range(0.0, 2.0)][k % 2]
		items.append({"id": "spread#%d" % k, "in": {"wid": id, "ads": ads, "crouch": crouch, "speed": speed, "air": air,
			"sprint": sprint, "bloom": bloom}, "out": Guns.spread(id, ads, crouch, speed, air, sprint, bloom)})
	w.write_case("guns_spread", SRC, items)

	# cone(dir, deg, rng): a seeded generator per item; the state afterwards proves the number of draws.
	items = []
	var dirs: Array = [Vector3(0, 0, -1), Vector3(0, 1, 0), Vector3(0, -1, 0), Vector3(0, 0.99999, 0.001), Vector3(3, 0, 0),
		Vector3(0, 0, 0), Vector3(1, 1, 1)]
	for k in 400:
		var dir: Vector3 = dirs[k] if k < dirs.size() else _rv(g, 1.0)
		var deg: float = [0.0, 0.001, 0.0011, 2.0, 5.5, 45.0, g.randf_range(0.0, 10.0)][k % 7]
		var seed_v := g.randi_range(0, 1000000) + k
		var rng := RandomNumberGenerator.new()
		rng.seed = seed_v
		var shots: Array = []
		for i in 3:
			shots.append(_v3(Guns.cone(dir, deg, rng)))
		items.append({"id": "cone#%d" % k, "in": {"dir": _v3(dir), "deg": deg, "seed": seed_v},
			"out": {"shots": shots, "state": rng.state}})
	w.write_case("guns_cone", SRC, items)

	items = []
	for k in 400:
		var id: String = ids[k % ids.size()]
		var dist: float = [0.0, 6.0, 18.0, 24.0, 48.0, 80.0, 200.0, g.randf_range(0.0, 100.0)][k % 8]
		var head := k % 3 == 0
		items.append({"id": "damage#%d" % k, "in": {"wid": id, "dist": dist, "head": head}, "out": Guns.damage(id, dist, head)})
	w.write_case("guns_damage", SRC, items)

	# The history ring: push samples (some past HIST_LEN), query times before / inside / after the ring.
	items = []
	for k in 120:
		var h: Array = []
		var ops: Array = []
		var got: Array = []
		var t := g.randf_range(0.0, 100.0)
		for i in g.randi_range(0, 45):
			if g.randf() < 0.75:
				t += [1.0 / 60.0, 0.0, 0.05][g.randi_range(0, 2)]
				var pos := _rv(g, 20.0)
				var up := (Vector3.UP + _rv(g, 0.3)).normalized()
				var crouch := g.randf() < 0.3
				Guns.hist_push(h, t, pos, up, crouch)
				ops.append(["push", t, _v3(pos), _v3(up), crouch])
				got.append(h.size())
			else:
				var q: float = t + [-10.0, 0.0, 1.0, -0.01, -0.3, -1.0 / 120.0][g.randi_range(0, 5)]
				var r: Array = Guns.hist_at(h, q)
				ops.append(["at", q])
				got.append([] if r.is_empty() else [_v3(r[0]), _v3(r[1]), r[2]])
		items.append({"id": "hist#%d" % k, "in": {"ops": ops}, "out": got})
	w.write_case("guns_hist", SRC, items)

	items = []
	for r in [-50.0, 0.0, 0.001, 1.0, 50.0, 100.0, 199.9, 200.0, 250.0, 1000.0]:
		items.append({"id": "rewind(%s)" % r, "in": {"rtt": r}, "out": Guns.rewind_for(r)})
	for k in 100:
		var r := g.randf_range(-10.0, 400.0)
		items.append({"id": "rewind#%d" % k, "in": {"rtt": r}, "out": Guns.rewind_for(r)})
	w.write_case("guns_rewind", SRC, items)
