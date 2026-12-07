extends RefCounted
## The pre-game camera (scripts/prematch.gd): an aerial look at the level while the clock runs.
## camera_rig.gd asks plan(mode) once per mode and at(plan, t) every frame (it eases toward that).
##   path:  mode.flyover_path() (kart tracks, hot tub courses): fly along the course, high and behind,
##          looking ahead; the whole course takes about PATH_TIME seconds, then it starts over.
##   sweep: a long level (one side well over the other: Lunch Wars, Tower Wars): glide from one end to the
##          other and back, beside and above the long axis.
##   orbit: everything else: a slow circle round the middle, high enough to see it all.
##   mode:  the mode has flyover_at(t) -> Transform3D: it flies its own camera (The Floor Is Lava: inside the
##          closed garage, where an orbit only shows the outside of the house).
## The level's extent is the union of its hard-wall areas (mode.play_areas, built on every peer), else
## mode.level_box().

const PATH_TIME := 26.0      # seconds for one pass along a course
const ORBIT_TIME := 48.0     # seconds per turn round a level
const SWEEP_TIME := 26.0     # seconds from one end of a long level to the other


static func plan(mode) -> Dictionary:
	if mode.has_method("flyover_at"):
		return {"kind": "mode", "mode": mode}
	var ground: float = float(mode.spawn_center.y) - 1.5
	var path: Array = mode.flyover_path() if mode.has_method("flyover_path") else []
	if path.size() >= 2:
		var cum: Array = [0.0]
		for i in range(1, path.size()):
			cum.append(float(cum[-1]) + (path[i] as Vector3).distance_to(path[i - 1]))
		var length: float = cum[-1]
		if length > 1.0:
			return {"kind": "path", "pts": path, "cum": cum, "len": length, "speed": clampf(length / PATH_TIME, 6.0, 40.0)}
	var box := AABB()
	var first := true
	var areas: Array = mode.get("play_areas") if mode.get("play_areas") != null else []
	for a in areas:
		var ab: AABB = a
		if ab.size.x > 400.0 or ab.size.z > 400.0:
			continue
		box = ab if first else box.merge(ab)
		first = false
	if first and mode.has_method("level_box"):
		box = mode.level_box()
		first = box.size.x < 1.0
	if first:
		box = AABB(mode.spawn_center - Vector3(15, 0, 15), Vector3(30, 0, 30))
	var c := box.get_center()
	c.y = ground
	var sx := box.size.x
	var sz := box.size.z
	var long := maxf(sx, sz)
	var short := maxf(minf(sx, sz), 10.0)
	if long > 60.0 and long > 1.8 * short:
		var axis := Vector3.RIGHT if sx >= sz else Vector3.BACK
		var side := Vector3.BACK if sx >= sz else Vector3.RIGHT
		var half := maxf(long * 0.5 - short * 0.35, 4.0)
		return {"kind": "sweep", "c": c, "axis": axis, "side": side, "half": half,
			"back": short * 0.75 + 10.0, "up": short * 0.7 + 12.0}
	var r := long * 0.5
	# (aim between the middle of the walls and where people start: the walls often take in a lot of lawn)
	var sc: Vector3 = mode.spawn_center
	if box.has_point(Vector3(sc.x, box.get_center().y, sc.z)):
		c = c.lerp(Vector3(sc.x, ground, sc.z), 0.5)
	return {"kind": "orbit", "c": c, "dist": r * 0.85 + 7.0, "up": r * 0.6 + 8.0}


## The camera at t seconds into the fly-over.
static func at(p: Dictionary, t: float) -> Transform3D:
	match str(p.get("kind", "")):
		"mode":
			return p.mode.flyover_at(t)
		"path":
			var s: float = fmod(t * float(p.speed), float(p.len))
			var here := _along(p, s)
			var ahead := _along(p, minf(s + 22.0, float(p.len)))
			var back := _along(p, maxf(s - 16.0, 0.0))
			var dir := ahead - back
			dir.y = 0.0
			dir = dir.normalized() if dir.length() > 0.1 else Vector3.FORWARD
			var eye := here - dir * 16.0 + Vector3.UP * 20.0
			return _look(eye, ahead)
		"sweep":
			var k := fmod(t / SWEEP_TIME, 2.0)
			var u := k if k <= 1.0 else 2.0 - k                      # 0..1..0
			u = u * u * (3.0 - 2.0 * u)                               # eased at both ends
			var at_axis: Vector3 = p.c + p.axis * lerpf(-float(p.half), float(p.half), u)
			var eye: Vector3 = at_axis + p.side * float(p.back) + Vector3.UP * float(p.up)
			return _look(eye, at_axis)
		_:
			var ang := TAU * t / ORBIT_TIME
			var c: Vector3 = p.get("c", Vector3.ZERO)
			var eye := c + Vector3(sin(ang), 0.0, cos(ang)) * float(p.get("dist", 30.0)) + Vector3.UP * float(p.get("up", 20.0))
			return _look(eye, c)


static func _along(p: Dictionary, s: float) -> Vector3:
	var pts: Array = p.pts
	var cum: Array = p.cum
	for i in range(1, pts.size()):
		if s <= float(cum[i]) or i == pts.size() - 1:
			var seg := maxf(float(cum[i]) - float(cum[i - 1]), 0.001)
			return (pts[i - 1] as Vector3).lerp(pts[i], clampf((s - float(cum[i - 1])) / seg, 0.0, 1.0))
	return pts[0]


static func _look(eye: Vector3, target: Vector3) -> Transform3D:
	if eye.is_equal_approx(target):
		target += Vector3.FORWARD
	return Transform3D(Basis(), eye).looking_at(target, Vector3.UP)
