extends SkeletonModifier3D
## Backyard Paintball: how a character holds the marker (clients only, visual). Playtest 2026-11-29: the
## marker floated by the hip while the arms hung down ("looks broken rather than a style"). Now it's a
## two-handed shouldered hold: the gun sits along the right forearm against the chest, pointing where the
## player aims (body yaw + the synced aim pitch), the right hand on the grip and the left hand on the
## foregrip. Runs after the character's animation each frame (a SkeletonModifier3D under its Skeleton3D):
## the legs, hips and head keep animating; the arms are solved here with a two-bone IK per arm.
## paintball.gd makes one per character (_process: everyone's marker) and sets body, gun, kind, pitch.

const BONES := ["RightArm", "RightForeArm", "RightHand", "LeftArm", "LeftForeArm", "LeftHand"]
## Per weapon (gun-local, -Z = the barrel): where the right hand holds the grip and the left the foregrip.
const HOLD := {
	"marker": {"grip": Vector3(0, -0.11, 0.12), "fore": Vector3(0, -0.08, -0.2)},
	"slugger": {"grip": Vector3(0, -0.12, 0.15), "fore": Vector3(0, -0.09, -0.24)},
	"splatter": {"grip": Vector3(0, -0.12, 0.12), "fore": Vector3(0, -0.1, -0.17)},
}
## Where the gun sits from the right shoulder (body frame: right, up, along the aim).
const SEAT := Vector3(-0.02, -0.1, 0.3)

var body: Node3D = null        # the player
var gun: Node3D = null         # the marker's visual (paintball.gd gun_parts)
var kind := "marker"
var pitch := 0.0               # aim pitch, radians (up +)
var _ids: Array = []


func _process_modification() -> void:
	var skel := get_skeleton()
	if skel == null or body == null or gun == null or not is_instance_valid(body) or not is_instance_valid(gun):
		return
	if _ids.is_empty():
		for n in BONES:
			_ids.append(skel.find_bone(n))
	if _ids.has(-1):
		return
	var sx := skel.global_transform
	var sxi := sx.affine_inverse()
	var up := Vector3.UP
	var fwd := -body.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized() if fwd.length() > 0.01 else Vector3.FORWARD
	var right := fwd.cross(up).normalized()
	var p := clampf(pitch, deg_to_rad(-55.0), deg_to_rad(55.0))
	var dir := (fwd * cos(p) + up * sin(p)).normalized()
	# The gun: off the right shoulder, along the aim.
	var sh: Vector3 = sx * skel.get_bone_global_pose(_ids[0]).origin
	var at := sh + right * SEAT.x + up * SEAT.y + dir * SEAT.z
	var gx := Transform3D(Basis.looking_at(dir, up), at)
	gun.global_transform = gx
	var hold: Dictionary = HOLD.get(kind, HOLD.marker)
	# Right hand on the grip (elbow down and out), left hand on the foregrip (elbow down, a bit out left).
	_ik(skel, 0, sxi * (gx * (hold.grip as Vector3)), sxi.basis * (-up + right * 0.7 - fwd * 0.25))
	_ik(skel, 3, sxi * (gx * (hold.fore as Vector3)), sxi.basis * (-up - right * 0.35))


## Two-bone IK in skeleton space: bones k, k+1, k+2 (upper arm, forearm, hand) so the hand (wrist) reaches
## `target`, the elbow bending toward `pole`.
func _ik(skel: Skeleton3D, k: int, target: Vector3, pole: Vector3) -> void:
	var ua: int = _ids[k]
	var fa: int = _ids[k + 1]
	var hd: int = _ids[k + 2]
	var a := skel.get_bone_global_pose(ua).origin
	var b := skel.get_bone_global_pose(fa).origin
	var c := skel.get_bone_global_pose(hd).origin
	var l1 := a.distance_to(b)
	var l2 := b.distance_to(c)
	if l1 < 0.0001 or l2 < 0.0001:
		return
	var to := target - a
	var d := clampf(to.length(), 0.01, (l1 + l2) * 0.999)
	var u := to.normalized()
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


## Rotate bone `i` (in skeleton space) so its `cur` direction points along `want`.
func _turn(skel: Skeleton3D, i: int, cur: Vector3, want: Vector3) -> void:
	if cur.length() < 0.0001 or want.length() < 0.0001:
		return
	var g := skel.get_bone_global_pose(i)
	var q := Quaternion(cur.normalized(), want.normalized())
	var nb := Basis(q) * g.basis
	var par := skel.get_bone_parent(i)
	var pb := skel.get_bone_global_pose(par).basis if par >= 0 else Basis()
	skel.set_bone_pose_rotation(i, (pb.inverse() * nb).get_rotation_quaternion())
