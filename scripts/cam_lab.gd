extends RefCounted
## cam_block lab (run by scripts/modes/lab.gd): the orbit camera stays out of scenery that has no collider
## (Build.cam_block / cam_clear, used by camera_rig.gd). Builds a neighbourhood (Build.surround) round the
## lab floor, then for every registered house and tree: an arm from the middle of the yard aimed at its
## middle must stop short of its box, and the same arm aimed the other way (open lawn) keeps its length.
## Also: no physics body is added for them (a collider would be hit by every all-layers query).

const Build = preload("res://scripts/build.gd")


static func run(lab: Node3D) -> Dictionary:
	var before := lab.find_children("*", "CollisionObject3D", true, false).size()
	Build.cam_boxes.clear()
	Build.surround(lab, Vector3.ZERO, Vector2(10, 10), 3, "nswe")
	var bodies := lab.find_children("*", "CollisionObject3D", true, false).size() - before
	var from := Vector3(0, 2.0, 0)
	var n := 0
	var stopped := 0
	var open_ok := 0
	var worst := 0.0
	for e in Build.cam_boxes:
		var h: Node3D = e[0]
		var b: AABB = e[1]
		var mid: Vector3 = h.global_transform * b.get_center()
		mid.y = clampf(mid.y, 1.0, 4.0)
		var to := mid - from
		var dir := to.normalized()
		var len := to.length() + 6.0
		var got := Build.cam_clear(from, dir, len)
		n += 1
		# where the box starts along this line (the arm must end before it)
		var enter := _enter(h, b, from, dir)
		if enter >= 0.0 and got <= enter:
			stopped += 1
		else:
			worst = maxf(worst, got - enter)
		var back := Build.cam_clear(from, -dir, 8.0)
		if is_equal_approx(back, 8.0):
			open_ok += 1
	return {"boxes": n, "stopped": stopped, "open_ok": open_ok, "bodies_added": bodies, "worst_m": snappedf(worst, 0.01),
		"ok": n >= 8 and stopped == n and open_ok == n and bodies == 0}


## Entry distance of the ray into the box (brute force: 1 cm steps), -1 if it never enters within 60 m.
static func _enter(h: Node3D, b: AABB, from: Vector3, dir: Vector3) -> float:
	var inv := h.global_transform.affine_inverse()
	var t := 0.0
	while t < 60.0:
		if b.has_point(inv * (from + dir * t)):
			return t
		t += 0.01
	return -1.0
