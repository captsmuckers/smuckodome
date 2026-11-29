extends RefCounted
## Aim at the crosshair. The orbit camera (scripts/camera_rig.gd) looks from -70 to +40 degrees and the
## crosshair dot sits at the screen centre, so "where I aim" is the point the camera ray through the screen
## centre reaches. Throws (player.gd throw_velocity) and shots (paintball aim_shot, the lobby toys) arc to it.
## Runs on the server (camera origin "o" + aim "a" from the input) and on clients (reticles, previews).
##   cam_point    where the camera ray points: the first thing it hits, or a declared target it passes close to
##   launch_dir   the launch direction that brings something fired at `speed` to a point: the low arc if it
##                can get there, else the arc that comes closest; "lob" targets take the high arc when the
##                low one would still be rising there (a ball has to drop into a hoop)
##   add_target   a mode marks something people throw at (a hoop): the crosshair snaps to it when it's close

const RAY := 80.0
const GROUP := "aim_target"


## Mark a throw target at `pos` (in `parent`'s space; a child of it, freed with it). Within `r` metres of
## the camera ray the aim snaps to it. lob: arrive coming down (hoops). Build it on every peer.
static func add_target(parent: Node, pos: Vector3, r: float, lob := false) -> Node3D:
	var n := Node3D.new()
	n.name = "AimTarget"
	n.set_meta("r", r)
	n.set_meta("lob", lob)
	n.position = pos
	n.add_to_group(GROUP)
	parent.add_child(n)
	return n


## Where the camera ray from `o` along `a` points: {"p": point, "lob": bool, "hit": bool (false = sky),
## "n": surface normal there (ZERO for sky and declared targets)}.
## `ex` = RIDs the ray ignores (you, what you hold).
static func cam_point(space: PhysicsDirectSpaceState3D, tree: SceneTree, o: Vector3, a: Vector3, ex: Array = []) -> Dictionary:
	a = a.normalized()
	var q := PhysicsRayQueryParameters3D.create(o, o + a * RAY)
	q.exclude = ex
	q.collision_mask = 1
	var hit := space.intersect_ray(q)
	var far := RAY
	var out := {"p": o + a * RAY, "lob": false, "hit": false, "n": Vector3.ZERO}
	if not hit.is_empty():
		far = o.distance_to(hit["position"])
		out = {"p": hit["position"], "lob": false, "hit": true, "n": hit["normal"]}
	if tree != null:
		var best := INF
		for n in tree.get_nodes_in_group(GROUP):
			if not (n is Node3D) or not n.is_inside_tree():
				continue
			var v: Vector3 = n.global_position - o
			var along := v.dot(a)
			var r := float(n.get_meta("r", 0.5))
			if along < 0.5 or along > far + r:
				continue
			var perp := (v - a * along).length()
			if perp <= r and perp / r < best:
				best = perp / r
				out = {"p": n.global_position, "lob": bool(n.get_meta("lob", false)), "hit": true, "n": Vector3.ZERO}
	return out


## Unit launch direction from `p0` so a body launched at `speed` (gravity `g`, linear damping `k` per second,
## as Godot applies it) reaches `target`. Low arc if reachable; else the arc that gets highest at the target's
## distance (or, beyond all reach, the furthest-reaching one). lob: if the low arc is still rising at the
## target, take the high arc. `flat_dir` is used when the target is straight above/below.
static func launch_dir(p0: Vector3, target: Vector3, speed: float, g := 9.8, k := 0.0, lob := false, flat_dir := Vector3(0, 0, -1)) -> Vector3:
	var to := target - p0
	var flat := Vector3(to.x, 0, to.z)
	var d := flat.length()
	var f := flat / d if d > 0.05 else Vector3(flat_dir.x, 0, flat_dir.z).normalized()
	d = maxf(d, 0.3)
	var h := to.y
	speed = maxf(speed, 0.1)
	const N := 59
	const LO := -60.0
	const STEP := 2.5
	var ys: Array = []
	var bi := -1
	var by := -INF
	for i in N:
		var y := height_at(deg_to_rad(LO + i * STEP), speed, d, g, k)
		ys.append(y)
		if y > by:
			by = y
			bi = i
	var th: float
	if bi < 0 or by == -INF:
		th = deg_to_rad(40.0) + atan2(h, d) * 0.5   # out of reach at every angle: the furthest throw
	elif by < h:
		th = deg_to_rad(LO + bi * STEP)              # can't get that high there: as close as it gets
	else:
		var lo_i := 0
		while lo_i < bi and float(ys[lo_i]) < h:
			lo_i += 1
		th = _bisect(maxi(lo_i - 1, 0), lo_i, h, speed, d, g, k, true)
		if lob and rising_at(th, speed, d, g, k):
			var hi_i := N - 1
			while hi_i > bi and float(ys[hi_i]) < h:
				hi_i -= 1
			th = _bisect(hi_i, mini(hi_i + 1, N - 1), h, speed, d, g, k, false)
	th = clampf(th, deg_to_rad(LO), deg_to_rad(85.0))
	return (f * cos(th) + Vector3.UP * sin(th)).normalized()


## Height (relative to the launch point) at horizontal distance d for launch angle th; -INF if it never gets there.
static func height_at(th: float, speed: float, d: float, g: float, k: float) -> float:
	var vx := speed * cos(th)
	var vy := speed * sin(th)
	if vx < 0.001:
		return -INF
	if k < 0.0001:
		var t := d / vx
		return vy * t - 0.5 * g * t * t
	var u := k * d / vx
	if u >= 0.999:
		return -INF
	var t2 := -log(1.0 - u) / k
	return (vy + g / k) * d / vx - g * t2 / k


static func rising_at(th: float, speed: float, d: float, g: float, k: float) -> bool:
	var vx := speed * cos(th)
	var vy := speed * sin(th)
	if vx < 0.001:
		return true
	if k < 0.0001:
		return vy - g * d / vx > 0.0
	var u := k * d / vx
	return (vy + g / k) * (1.0 - u) - g / k > 0.0


## Angle between sample indices i0..i1 where the height at d crosses h. up: height grows with the index.
static func _bisect(i0: int, i1: int, h: float, speed: float, d: float, g: float, k: float, up: bool) -> float:
	var a := deg_to_rad(-60.0 + i0 * 2.5)
	var b := deg_to_rad(-60.0 + i1 * 2.5)
	for it in 22:
		var mid := (a + b) * 0.5
		var above := height_at(mid, speed, d, g, k) >= h
		if above == up:
			b = mid
		else:
			a = mid
	return (a + b) * 0.5


## Gravity and damping of a body, the way Godot applies them (project damping 0.1 + the body's own).
static func gravity_of(b) -> float:
	if b != null and is_instance_valid(b) and b is RigidBody3D:
		return 9.8 * b.gravity_scale
	return 9.8


static func drag_of(b) -> float:
	if b != null and is_instance_valid(b) and b is RigidBody3D:
		return 0.1 + b.linear_damp
	return 0.1
