extends RefCounted
## Golden cases: scripts/camera_rig.gd _profile_follow, the camera profile's eased parts (C#: port/core/Feel/CameraFollow.cs,
## tests: port/tests/Feel/CameraFollowTests.cs).
##   follow: 48 runs of 50-90 frames. A body moves on a fixed random path (walking, sprinting, falling, a teleport now
##           and then), dt is 60 / 144 Hz or random (sometimes 0), on_foot flips now and then; the camera profile is a
##           real Profiles.CAM row (sometimes with random lead / fall_drop / speed_fov). After each frame: the filter
##           state (_body_prev, _body_v, _lead, _drop, _sfov).
## The function and its vars are cut out of the real camera_rig.gd with tools/port_export/_cut.gd into a RefCounted
## (as snap.gd copies the puppet follow); `game.mode` is a stand-in whose move_profile names the profile, so
## Profiles.move(game.mode).walk runs as written.

const Cut = preload("res://tools/port_export/_cut.gd")
const Profiles = preload("res://scripts/feel/profiles.gd")
const PATH := "res://scripts/camera_rig.gd"
const SRC := "scripts/camera_rig.gd"

const SHIMS := """
const Profiles = preload("res://scripts/feel/profiles.gd")


class FakeGame:
	var mode := {}


var game = FakeGame.new()
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"vars": ["_body_prev", "_body_v", "_lead", "_drop", "_sfov"], "funcs": ["_profile_follow"]})
	S = c.build("camera_follow", ["extends RefCounted", SHIMS, body])
	return S != null


static func _st(m) -> Array:
	return [Cut.v3(m._body_prev), Cut.v3(m._body_v), Cut.v3(m._lead), m._drop, m._sfov]


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 31337
	var names := ["party", "shooter", "platformer"]
	var items: Array = []
	for k in 48:
		var m = S.new()
		var prof: String = names[k % 3]
		m.game.mode = {"move_profile": prof}
		var pc: Dictionary = Profiles.CAM[prof].duplicate()
		if k % 4 == 3:
			pc.lead = g.randf_range(0.0, 2.0)
			pc.fall_drop = g.randf_range(0.0, 1.5)
			pc.speed_fov = g.randf_range(0.0, 8.0)
		var bp := Vector3(g.randf_range(-20, 20), g.randf_range(0, 10), g.randf_range(-20, 20))
		var v := Vector3.ZERO
		var on_foot := k % 8 != 5
		var frames: Array = []
		var steps: Array = []
		var n := g.randi_range(50, 90)
		for f in n:
			var dt: float
			var r := g.randf()
			if r < 0.4:
				dt = 1.0 / 60.0
			elif r < 0.7:
				dt = 1.0 / 144.0
			elif r < 0.97:
				dt = g.randf_range(0.001, 0.1)
			else:
				dt = 0.0
			if g.randf() < 0.05:
				on_foot = not on_foot
			var mode_roll := g.randf()
			if mode_roll < 0.1:
				v = Vector3(g.randf_range(-9, 9), 0, g.randf_range(-9, 9))   # sprint / slide
			elif mode_roll < 0.2:
				v = Vector3(v.x, g.randf_range(-14, 3), v.z)   # falling / hop
			elif mode_roll < 0.3:
				v = Vector3(g.randf_range(-5, 5), 0, g.randf_range(-5, 5))
			if g.randf() < 0.03:
				bp += Vector3(g.randf_range(-12, 12), g.randf_range(-3, 3), g.randf_range(-12, 12))   # teleport
			else:
				bp += v * dt
			frames.append([Cut.v3(bp), on_foot, dt])
			m._profile_follow(bp, pc, on_foot, dt)
			steps.append(_st(m))
		items.append({"id": "follow#%d %s" % [k, prof], "in": {"profile": prof, "lead": pc.lead, "fall_drop": pc.fall_drop,
			"speed_fov": pc.speed_fov, "frames": frames}, "out": {"steps": steps}})
	w.write_case("follow", SRC, items)
