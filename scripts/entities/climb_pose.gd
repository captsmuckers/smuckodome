extends SkeletonModifier3D
## Climbing and mantling, drawn on the Kenney rig (Floor is Lava; any mode with `parkour`). Owner 2026-12-07:
## "the climbing animation ... just puts the character in a static animation like a mummy with the arms
## forward". The rig has no climb clip, so this poses the limbs itself after the animation each frame (a
## SkeletonModifier3D under the character's Skeleton3D, like paintball's pb_grip.gd): two-bone IK per arm
## and leg toward targets it works out here.
## - Ladders, climbing holds, pipes on walls: hand over hand up the wall in front of you, one hand reaching
##   to the next hold while the other pulls down past the shoulder, the opposite foot stepping up with the
##   reaching hand (frog knees out to the sides), the head tipped up. The cycle runs off how far the DRAWN
##   body moved (up = forward, down = backward, still = both hands on, a slow hang sway), so the hands keep
##   still on the wall while the body passes them (no sliding) and every screen shows the same thing.
## - Ropes: hand over hand on the rope itself (its axis, from the climb volume), legs wrapped round it,
##   pulling up together; swinging gently when you hang still.
## - Mantle: both hands planted on the ledge top (found with a ray when it starts), the body rises past them
##   (arms go from overhead to pressing down), the leg kicks, then the left knee swings up onto the ledge.
## Everything comes from what every peer already has: net_flags 32 (climbing or mantling), the drawn body
## and the static level (climb volumes are built on every peer). No extra network data.
## Blends in and out over BLEND_T (Skeleton3D's modifier influence) and between climb and mantle (top-outs).
## Cost: nothing while off (inactive); on, one shape query and one or two rays per physics tick and 4 IKs a frame.

const CLIMB_LAYER := 1 << 23   # player.gd CLIMB_LAYER (not preloaded: player.gd preloads this)
const Interp = preload("res://scripts/interp.gd")

const BLEND_T := 0.15
const NONE := 0
const WALL := 1
const ROPE := 2
const MANTLE := 3
## Stroke (skeleton units, the rig is ~2.9 tall): how far a hand travels per half cycle (from below the
## shoulder to a straight arm over the head: the big heads hide anything smaller). Feet take shorter steps.
## SLIP > 1 lets the hands slip a little so the cycle isn't frantic at full climb speed (2.7 m/s: ~2.6 cycles/s).
const STROKE := 0.95
const FOOT_STROKE := 0.6
const SLIP := 1.5

var body: Node3D = null          # the player
var want := false                # set by the player every tick: climbing or mantling (net_flags 32)
var _was := false

var _kind := NONE
var _ids := {}
var _dims := {}
# physics-side facts (tick), world space
var _n := Vector3.ZERO           # wall: outward normal
var _wall_d := 0.42              # body centre -> wall (m)
var _rope := Vector3.ZERO        # rope: a point on its axis
var _hands: Array = []           # mantle: [left, right] hand spots on the ledge
var _ledge_y := 0.0
var _edge := Vector3.ZERO
var _fwd := Vector3.FORWARD
var _has_ledge := false
# frame-side
var _phase := 0.0
var _t := 0.0
var _last_y := INF
var _last_xz := Vector3.ZERO
var _speed := 0.0                # smoothed climb speed (m/s, along the climb)
var _usec := 0
var _sw := 1.0                   # climb <-> mantle switch blend
var _prev: Array = []            # last targets (skeleton space): lh, rh, lf, rf
var _snap: Array = []


func _ready() -> void:
	influence = 0.0
	active = false


## Physics tick (player._animate): what you're on, from the static level. Turns the modifier on.
func tick() -> void:
	var rise := want and not _was
	_was = want
	if body == null or not is_instance_valid(body) or not want:
		return
	if not active:
		active = true
		_kind = NONE
		_last_y = INF
		_vy_est = 0.0
	elif rise and _kind == MANTLE:
		_set_kind(NONE)   # (grabbed again while the last mantle was still fading out: decide afresh)
	var pos: Vector3 = body.global_position
	var space := body.get_world_3d().direct_space_state
	var f: Vector3 = -body.global_basis.z
	f.y = 0.0
	f = f.normalized() if f.length() > 0.01 else Vector3.FORWARD
	if _kind != MANTLE:
		var c = _climb_vol(space, pos)
		var vy := _speed_y()
		# a top-out (the server starts a mantle at the top of the climb, still inside the volume): rising fast
		# near its top. (Not just fast: you can jump onto a ladder still rising.)
		if c == null or vy > 3.6 and pos.y + 0.6 >= float(c.get_meta("climb_top", INF)):
			_start_mantle(space, pos, f)
		else:
			var n: Vector3 = c.get_meta("climb_n", Vector3.ZERO)
			_set_kind(ROPE if n == Vector3.ZERO else WALL)
			if _kind == ROPE:
				_rope = c.global_position
			else:
				_n = n
				var q := PhysicsRayQueryParameters3D.create(pos + Vector3.UP * 0.3, pos + Vector3.UP * 0.3 - n * 1.2, 1)
				q.exclude = [body.get_rid()]
				var h := space.intersect_ray(q)
				var d := 0.42
				if not h.is_empty():
					d = clampf((pos - (h["position"] as Vector3)).dot(n), 0.3, 0.9)
				_wall_d = d if _wall_d <= 0.0 else lerpf(_wall_d, d, 0.3)


var _vy_est := 0.0
func _speed_y() -> float:
	return _vy_est


func _set_kind(k: int) -> void:
	if k == _kind:
		return
	if _kind != NONE and _prev.size() == 4:
		_snap = _prev.duplicate()
		_sw = 0.0
	_kind = k


static var _sphere: SphereShape3D = null
func _climb_vol(space: PhysicsDirectSpaceState3D, pos: Vector3):
	if _sphere == null:
		_sphere = SphereShape3D.new()
		_sphere.radius = 0.45
	var q := PhysicsShapeQueryParameters3D.new()
	q.shape = _sphere
	q.transform = Transform3D(Basis(), pos + Vector3.UP * 0.25)
	q.collision_mask = CLIMB_LAYER
	q.collide_with_areas = false
	var hits := space.intersect_shape(q, 1)
	return null if hits.is_empty() else hits[0]["collider"]


## The ledge you're pulling up onto: its top under a ray just ahead of you, its face with a ray at that height.
func _start_mantle(space: PhysicsDirectSpaceState3D, pos: Vector3, f: Vector3) -> void:
	_set_kind(MANTLE)
	_fwd = f
	var r := f.cross(Vector3.UP).normalized()
	_has_ledge = false
	var a := pos + f * 0.62 + Vector3.UP * 1.4
	var q := PhysicsRayQueryParameters3D.create(a, a + Vector3.DOWN * 2.6, 1)
	q.exclude = [body.get_rid()]
	var h := space.intersect_ray(q)
	if not h.is_empty() and (h["normal"] as Vector3).y > 0.6:
		_has_ledge = true
		_ledge_y = (h["position"] as Vector3).y
		var b := Vector3(pos.x, _ledge_y - 0.08, pos.z)
		var q2 := PhysicsRayQueryParameters3D.create(b, b + f * 1.0, 1)
		q2.exclude = [body.get_rid()]
		var h2 := space.intersect_ray(q2)
		_edge = Vector3(pos.x, _ledge_y, pos.z) + f * (0.45 if h2.is_empty() else (h2["position"] - b).dot(f))
	else:
		_ledge_y = pos.y + 0.9
		_edge = Vector3(pos.x, _ledge_y, pos.z) + f * 0.45
	_hands = [_edge + f * 0.1 - r * 0.2 + Vector3.UP * 0.04, _edge + f * 0.1 + r * 0.2 + Vector3.UP * 0.04]


# ------------------------------------------------------------------ posing (every frame, after the animation)

func _setup(skel: Skeleton3D) -> bool:
	for n in ["Hips", "Spine", "UpperChest", "Neck", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand",
			"LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToes", "RightUpLeg", "RightLeg", "RightFoot", "RightToes"]:
		var i := skel.find_bone(n)
		if i < 0:
			return false
		_ids[n] = i
	var g := func(n: String) -> Vector3: return skel.get_bone_global_rest(_ids[n]).origin
	_dims = {
		"sh": (g.call("LeftArm") as Vector3).y,
		"hip": (g.call("LeftUpLeg") as Vector3).y,
		"arm": (g.call("LeftArm") as Vector3).distance_to(g.call("LeftForeArm")) + (g.call("LeftForeArm") as Vector3).distance_to(g.call("LeftHand")),
		"leg": (g.call("LeftUpLeg") as Vector3).distance_to(g.call("LeftLeg")) + (g.call("LeftLeg") as Vector3).distance_to(g.call("LeftFoot")),
		"ax": absf((g.call("LeftArm") as Vector3).x),
		"lx": absf((g.call("LeftUpLeg") as Vector3).x),
		"ankle": (g.call("LeftFoot") as Vector3).y,
	}
	return true


func _process_modification() -> void:
	var skel := get_skeleton()
	if skel == null or body == null or not is_instance_valid(body):
		return
	if _ids.is_empty() and not _setup(skel):
		active = false
		return
	var now := Time.get_ticks_usec()
	var dt := clampf((now - _usec) / 1000000.0, 0.0, 0.1) if _usec > 0 else 0.0
	_usec = now
	influence = move_toward(influence, 1.0 if want else 0.0, dt / BLEND_T)
	if influence <= 0.0 and not want:
		active = false
		_usec = 0
		return
	if _kind == NONE:
		return
	_t += dt
	_sw = minf(_sw + dt / BLEND_T, 1.0)
	# Skeleton space from the DRAWN body (physics interpolation), so ledge points don't swim.
	var dx := Interp.drawn(body)
	var rel: Transform3D = body.global_transform.affine_inverse() * skel.global_transform
	var sx: Transform3D = dx * rel
	var sxi := sx.affine_inverse()
	var su: float = sx.basis.get_scale().y   # metres per skeleton unit
	var pos := dx.origin
	# climb travel since last frame (drives the cycle)
	if _last_y == INF:
		_last_y = pos.y
		_last_xz = pos
	var dy := pos.y - _last_y
	var side_m := Vector2(pos.x - _last_xz.x, pos.z - _last_xz.z).length()
	_last_y = pos.y
	_last_xz = pos
	if absf(dy) > 1.0 or side_m > 1.0:
		dy = 0.0   # (teleport)
		side_m = 0.0
	if dt > 0.0:
		_vy_est = lerpf(_vy_est, dy / dt, 0.35)
		_speed = lerpf(_speed, (absf(dy) + side_m) / dt, 0.25)
	var travel := dy + (side_m if _kind == WALL else 0.0) * (1.0 if dy >= 0.0 else -1.0)
	if _kind == WALL or _kind == ROPE:
		_phase += travel / (2.0 * STROKE * su * SLIP)
		if _speed < 0.3:   # hanging still: settle with both hands on (phase 0 or 0.5)
			var tgt := roundf(_phase * 2.0) * 0.5
			_phase = move_toward(_phase, tgt, dt * 0.8)
	var T: Array
	match _kind:
		WALL:
			T = _wall_targets(skel, sxi, su)
		ROPE:
			T = _rope_targets(skel, sxi, su)
		_:
			T = _mantle_targets(skel, sxi, su, pos)
	if _sw < 1.0 and _snap.size() == 4:
		var w := smoothstep(0.0, 1.0, _sw)
		for i in 4:
			T[i] = (_snap[i] as Vector3).lerp(T[i], w)
	_prev = T.duplicate()
	# body: a little hip sway with the strokes, head up toward the next hold (climbing) or ahead (mantle)
	var p := _phase * TAU
	if _kind == WALL or _kind == ROPE:
		var sway := sin(p) * 0.09 * clampf(_speed, 0.0, 1.0) + sin(_t * 1.7) * 0.04
		_spin(skel, _ids.Hips, Quaternion(Vector3.BACK, sway))
		_spin(skel, _ids.UpperChest, Quaternion(Vector3.RIGHT, 0.12))   # chest in toward the wall / rope
		_spin(skel, _ids.Neck, Quaternion(Vector3.RIGHT, -0.45))        # look up
	else:
		# hanging off the ledge: lean back, look up at it; pressing over the top: lean in over the hands
		var over := smoothstep(1.2, 0.6, _ledge_y - (pos.y - 0.85))
		_spin(skel, _ids.UpperChest, Quaternion(Vector3.RIGHT, lerpf(-0.3, 0.3, over)))
		_spin(skel, _ids.Neck, Quaternion(Vector3.RIGHT, lerpf(-0.4, 0.0, over)))
	# elbows out and down; knees out to the sides on a wall (frog), forward round a rope
	var ep_l := Vector3(1.0, -0.8, -0.4)
	var ep_r := Vector3(-1.0, -0.8, -0.4)
	if _kind == ROPE:
		ep_l = Vector3(1.0, -0.2, -0.2)   # elbows out wide round the rope
		ep_r = Vector3(-1.0, -0.2, -0.2)
	elif _kind == MANTLE:
		ep_l = Vector3(0.6, 0.2, -1.0)
		ep_r = Vector3(-0.6, 0.2, -1.0)
	var kp_l := Vector3(1.0, 0.1, 0.5)
	var kp_r := Vector3(-1.0, 0.1, 0.5)
	if _kind == ROPE or _kind == MANTLE:
		kp_l = Vector3(0.35, 0.2, 1.0)
		kp_r = Vector3(-0.35, 0.2, 1.0)
	_ik(skel, "LeftArm", "LeftForeArm", "LeftHand", T[0], ep_l)
	_ik(skel, "RightArm", "RightForeArm", "RightHand", T[1], ep_r)
	_ik(skel, "LeftUpLeg", "LeftLeg", "LeftFoot", T[2], kp_l)
	_ik(skel, "RightUpLeg", "RightLeg", "RightFoot", T[3], kp_r)
	# feet: toes into the wall / rope, a bit down
	var toe := Vector3(0, -0.35, 1.0) if _kind != MANTLE else Vector3(0, -0.6, 1.0)
	for s: String in ["Left", "Right"]:
		var fi: int = _ids[s + "Foot"]
		var ti: int = _ids[s + "Toes"]
		_turn(skel, fi, skel.get_bone_global_pose(ti).origin - skel.get_bone_global_pose(fi).origin, toe)


## Hand / foot height in a cycle: holding (0..0.5: the hold slides down past you as you rise) then reaching
## (0.5..1: up to the next). Returns [height 0..1 of the stroke (1 = top), lift 0..1 (off the wall)].
static func _stroke(ph: float) -> Vector2:
	var q := fposmod(ph, 1.0)
	if q < 0.5:
		return Vector2(1.0 - q * 2.0, 0.0)
	var u := (q - 0.5) * 2.0
	return Vector2(smoothstep(0.0, 1.0, u), sin(u * PI))


func _wall_targets(_skel: Skeleton3D, _sxi: Transform3D, su: float) -> Array:
	var sh: float = _dims.sh
	var hip: float = _dims.hip
	var leg: float = _dims.leg
	var wz := _wall_d / su                       # the wall, skeleton units in front
	var hz := clampf(wz - 0.1, 0.35, 1.2)
	var fz := clampf(wz - 0.3, 0.2, 1.0)
	var idle := sin(_t * 2.0) * 0.025 * (1.0 - clampf(_speed, 0.0, 1.0))
	var out: Array = []
	for s: float in [1.0, -1.0]:   # left (+x), right
		var a := _stroke(_phase + (0.0 if s > 0.0 else 0.5))
		var y := lerpf(sh - 0.12, sh + STROKE - 0.12, a.x) + idle * s
		out.append(Vector3(s * (0.48 + 0.3 * a.x + 0.08 * a.y), y, hz - 0.28 * a.y))   # a V: the big heads hide hands overhead
	for s: float in [1.0, -1.0]:   # feet: with the opposite hand
		var a := _stroke(_phase + (0.5 if s > 0.0 else 0.0))
		var y := lerpf(hip - leg * 0.93, hip - leg * 0.93 + FOOT_STROKE, a.x)
		out.append(Vector3(s * (0.38 + 0.06 * a.y), y + 0.12 * a.y, fz - 0.3 * a.y))
	return out


func _rope_targets(_skel: Skeleton3D, sxi: Transform3D, _su: float) -> Array:
	var sh: float = _dims.sh
	var hip: float = _dims.hip
	var leg: float = _dims.leg
	var r := sxi * Vector3(_rope.x, body.global_position.y, _rope.z)   # the rope's axis at your height
	var rx := clampf(r.x, -0.3, 0.3)
	var rz := clampf(r.z, 0.3, 1.0)
	var still := 1.0 - clampf(_speed, 0.0, 1.0)
	var swing := sin(_t * 2.3) * 0.14 * still
	var out: Array = []
	for s: float in [1.0, -1.0]:
		var a := _stroke(_phase + (0.0 if s > 0.0 else 0.5))
		var y := lerpf(sh - 0.15, sh + STROKE - 0.15, a.x)
		out.append(Vector3(rx + s * 0.05, y, rz - 0.06 - 0.2 * a.y))
	# legs wrapped round the rope below: knees up and squeeze, push down, twice a hand cycle (both together)
	var k := 0.5 + 0.5 * sin(_phase * TAU * 2.0)
	for s: float in [1.0, -1.0]:
		var y: float = lerpf(hip - leg * 0.95, hip - leg * 0.55, k)
		out.append(Vector3(rx - s * 0.04, y, rz - 0.12 - 0.04 * s + swing))
	return out


func _mantle_targets(_skel: Skeleton3D, sxi: Transform3D, _su: float, pos: Vector3) -> Array:
	var sh: float = _dims.sh
	var hip: float = _dims.hip
	var leg: float = _dims.leg
	var ax: float = _dims.ax
	var out: Array = []
	var feet := pos.y - 0.85
	var rise := _ledge_y - feet                         # how far the ledge still is above your feet (m)
	var past := (Vector3(pos.x, 0, pos.z) - Vector3(_edge.x, 0, _edge.z)).dot(_fwd)   # >0: over the top
	var let_go := smoothstep(0.0, 0.45, past)
	for i in 2:
		var s := 1.0 if i == 0 else -1.0
		var h := sxi * (_hands[i] as Vector3)
		var down := Vector3(s * (ax + 0.12), sh - 0.95, 0.05)   # arms down at the sides (done)
		out.append(h.lerp(down, let_go))
	# legs: a scrambling kick while the ledge is above your hips, then the left knee swings up onto it
	var knee := smoothstep(1.15, 0.55, rise)
	var stand := smoothstep(0.2, -0.05, rise) * smoothstep(-0.1, 0.35, past)
	var kick := sin(_t * 15.0)
	var lx: float = _dims.lx
	var top_l := sxi * (_edge + _fwd * 0.12 + _fwd.cross(Vector3.UP).normalized() * -0.12 + Vector3.UP * 0.1)
	for i in 2:
		var s := 1.0 if i == 0 else -1.0
		var hang := Vector3(s * lx, hip - leg * 0.9 + 0.06 * kick * s, 0.12 + 0.18 * kick * s)
		var f := hang
		if i == 0:
			f = hang.lerp(top_l, knee)
		else:
			f = hang.lerp(Vector3(-lx, hip - leg * 0.85, -0.15), knee)   # the other leg trails
		f = f.lerp(Vector3(s * lx, _dims.ankle, 0.03), stand)
		out.append(f)
	return out


## Two-bone IK in skeleton space: the end bone's origin reaches `target`, the middle joint bends toward `pole`.
func _ik(skel: Skeleton3D, n1: String, n2: String, n3: String, target: Vector3, pole: Vector3) -> void:
	var ua: int = _ids[n1]
	var fa: int = _ids[n2]
	var hd: int = _ids[n3]
	var a := skel.get_bone_global_pose(ua).origin
	var b := skel.get_bone_global_pose(fa).origin
	var c := skel.get_bone_global_pose(hd).origin
	var l1 := a.distance_to(b)
	var l2 := b.distance_to(c)
	if l1 < 0.0001 or l2 < 0.0001:
		return
	var to := target - a
	var d := clampf(to.length(), absf(l1 - l2) + 0.02, (l1 + l2) * 0.995)
	var u := to.normalized() if to.length() > 0.0001 else Vector3.DOWN
	var ca := clampf((l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d), -1.0, 1.0)
	var sa := sqrt(1.0 - ca * ca)
	var v := pole - u * pole.dot(u)
	if v.length() < 0.0001:
		v = u.cross(Vector3.RIGHT if absf(u.x) < 0.9 else Vector3.UP)
	v = v.normalized()
	var b2 := a + (u * ca + v * sa) * l1
	var c2 := a + u * d
	_turn(skel, ua, b - a, b2 - a)
	var gb := skel.get_bone_global_pose(fa).origin
	var gc := skel.get_bone_global_pose(hd).origin
	_turn(skel, fa, gc - gb, c2 - gb)


## Rotate bone `i` (skeleton space) so its `cur` direction points along `want`.
func _turn(skel: Skeleton3D, i: int, cur: Vector3, want_dir: Vector3) -> void:
	if cur.length() < 0.0001 or want_dir.length() < 0.0001:
		return
	_spin(skel, i, Quaternion(cur.normalized(), want_dir.normalized()))


## Rotate bone `i` by q in skeleton space (on top of what it has).
func _spin(skel: Skeleton3D, i: int, q: Quaternion) -> void:
	var g := skel.get_bone_global_pose(i)
	var nb := Basis(q) * g.basis.orthonormalized()
	var par := skel.get_bone_parent(i)
	var pb := skel.get_bone_global_pose(par).basis.orthonormalized() if par >= 0 else Basis()
	skel.set_bone_pose_rotation(i, (pb.inverse() * nb).get_rotation_quaternion())
