extends RefCounted
## Golden cases: the pure math of scripts/camera_rig.gd (C#: port/core/Feel/CameraMath.cs,
## tests: port/tests/Feel/CameraMathTests.cs).
##   consts:     PITCH_MIN / PITCH_MAX / UP_SHORTEN / UP_RAISE / DIST_MIN / DIST_MAX / ROOM_MARGIN.
##   room_clamp: room_clamp(p, box, m) over random points and boxes (some thinner than 2 m: lo > hi).
##   room_exit:  room_exit(o, d, box, m) from inside a box along random unit directions (some axis-aligned).
##   view:       view(body_pos, yaw, pitch, arm) -> [camera position, aim], pitch also outside the clamp range.
##   to_world:   to_world(stick) for a yaw (the rig's `yaw` var).
##   up:         _up() for a pitch (the rig's `pitch` var).
## camera_rig.gd is a Node3D that preloads engine scripts: like the mode exporters, the pieces are cut out of the real
## source with tools/port_export/_cut.gd into one RefCounted script (every line kept as written).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/camera_rig.gd"
const SRC := "scripts/camera_rig.gd"

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": ["PITCH_MIN", "PITCH_MAX", "UP_SHORTEN", "UP_RAISE", "DIST_MIN", "DIST_MAX", "ROOM_MARGIN"],
		"vars": ["yaw", "pitch"], "funcs": ["room_clamp", "room_exit", "_up", "view", "to_world"]})
	S = c.build("camera_math", ["extends RefCounted", body])
	return S != null


static func _rv(g: RandomNumberGenerator, r: float) -> Vector3:
	return Vector3(g.randf_range(-r, r), g.randf_range(-r, r), g.randf_range(-r, r))


static func _box(g: RandomNumberGenerator) -> AABB:
	var size := Vector3(g.randf_range(0.2, 20.0), g.randf_range(0.2, 8.0), g.randf_range(0.2, 20.0))
	return AABB(_rv(g, 15.0), size)


static func _bx(b: AABB) -> Array:
	return [Cut.v3(b.position), Cut.v3(b.size)]


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"pitch_min": m.PITCH_MIN, "pitch_max": m.PITCH_MAX,
		"up_shorten": m.UP_SHORTEN, "up_raise": m.UP_RAISE, "dist_min": m.DIST_MIN, "dist_max": m.DIST_MAX,
		"room_margin": m.ROOM_MARGIN, "yaw": m.yaw, "pitch": m.pitch}}])

	var g := RandomNumberGenerator.new()
	g.seed = 24485
	var items: Array = []
	for k in 300:
		var b := _box(g)
		var mm: float = [0.0, 0.35, 0.25, 1.5][k % 4] if k % 7 != 0 else g.randf_range(0.0, 6.0)
		var p := b.get_center() + _rv(g, 14.0)
		items.append({"id": "clamp#%d" % k, "in": {"p": Cut.v3(p), "box": _bx(b), "m": mm},
			"out": {"p": Cut.v3(S.room_clamp(p, b, mm))}})
	w.write_case("room_clamp", SRC, items)

	items = []
	for k in 300:
		var b := _box(g)
		var mm: float = [0.35, 0.0, 0.1][k % 3]
		var o := b.position + Vector3(g.randf(), g.randf(), g.randf()) * b.size
		var d := _rv(g, 1.0).normalized()
		if d == Vector3.ZERO:
			d = Vector3.UP
		match k % 9:
			1:
				d = Vector3(d.x, 0.0, d.z).normalized()
			2:
				d = [Vector3.UP, Vector3.DOWN, Vector3.LEFT, Vector3.RIGHT, Vector3.FORWARD, Vector3.BACK][g.randi_range(0, 5)]
			3:
				d = Vector3(d.x, 1e-7, d.z).normalized()
		items.append({"id": "exit#%d" % k, "in": {"o": Cut.v3(o), "d": Cut.v3(d), "box": _bx(b), "m": mm},
			"out": {"t": S.room_exit(o, d, b, mm)}})
	w.write_case("room_exit", SRC, items)

	items = []
	for k in 300:
		var bp := _rv(g, 30.0)
		var yaw := g.randf_range(-TAU, TAU)
		var pitch: float = g.randf_range(-90.0, 60.0) if k % 5 != 0 else [-70.0, 40.0, 0.0, -22.0, 20.0][k / 5 % 5]
		var has_arm := k % 3 != 0
		var arm := g.randf_range(2.0, 16.0)
		var v: Array = S.view(bp, yaw, pitch, arm) if has_arm else S.view(bp, yaw, pitch)
		items.append({"id": "view#%d" % k, "in": {"body": Cut.v3(bp), "yaw": yaw, "pitch": pitch, "has_arm": has_arm, "arm": arm},
			"out": {"pos": Cut.v3(v[0]), "aim": Cut.v3(v[1])}})
	w.write_case("view", SRC, items)

	items = []
	for k in 300:
		m = S.new()
		m.yaw = g.randf_range(-TAU, TAU) if k % 10 != 0 else [0.0, PI, -PI * 0.5, PI * 0.5, TAU][k / 10 % 5]
		var st := Vector2(g.randf_range(-1.0, 1.0), g.randf_range(-1.0, 1.0))
		if k % 4 == 0:
			st = st.normalized()
		items.append({"id": "to_world#%d" % k, "in": {"yaw": m.yaw, "stick": Cut.v2(st)}, "out": {"w": Cut.v2(m.to_world(st))}})
	w.write_case("to_world", SRC, items)

	items = []
	for k in 60:
		m = S.new()
		m.pitch = g.randf_range(-90.0, 60.0) if k >= 6 else [-70.0, 0.0, 40.0, 20.0, 41.0, -0.5][k]
		items.append({"id": "up#%d" % k, "in": {"pitch": m.pitch}, "out": {"up": m._up()}})
	w.write_case("up", SRC, items)
