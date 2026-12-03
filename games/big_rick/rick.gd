extends Node3D
## BIG RICK's body: a Kenney character (farmerA) scaled up to 8.4 m and stretched wide, plus a belly,
## apron, cap, nose, cheeks, a mouth with a glowing inside, and a spatula, all on bones.
## Built the same on every peer (games/big_rick/game.gd build_static). The server moves it and reads the
## mouth / hand positions off the skeleton, so what you see is where the hitbox is.
##
## Network: Rick is ONE normal synced entity (an invisible frozen prop, see game.gd _rick_entity). Its
## snapshot carries his position and yaw, and its flags carry the pose id (plus a restart counter). On
## clients this body follows that entity and plays the pose locally.
##
## Poses: Rick's whole look is one pose name from POSES. bend = degrees of forward lean over the spine,
## drop = metres the body sinks (sitting on the lawn), pitch = the whole body tips forward around the feet
## (belly flop), mouth = 0 closed .. 1 WIDE OPEN, hold = clip time where the clip stops (a held windup),
## swell = belly inhale, cheeks = chewing.

const Models = preload("res://scripts/models.gd")
const Build = preload("res://scripts/build.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)

const H := 8.4                                   # standing height (metres)
const MODEL := "characters/character-male-c"
const STRETCH := Vector3(1.5, 1.0, 1.35)         # wide, not just tall
const MOUTH_LOCAL := Vector3(0, 0.27, 0.5)       # mouth centre in head-bone space (model units)
const HEAD_LOCAL := Vector3(0, 0.5, 0.05)        # middle of the (big) head
const SHIRT := Color(0.96, 0.92, 0.84)
const LOOPS := ["idle", "walk", "sprint", "holding-both", "sit", "fall", "emote-yes", "crouch", "crouch-walk"]

# name: [clip, speed, bend, drop, pitch, mouth, hold, swell, cheeks]
# A throw from the lawn tops out under 3 m (the camera can't look above level), so whenever he's there to be
# fed he squats and leans in: mouth about 3.4 m up (it was 6 m). Attack windups stand him back up (6+ m).
# Lab boss_mouth_reach prints every pose's mouth height.
const POSES := {
	"idle": ["crouch", 0.8, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0],
	"walk": ["crouch-walk", 0.6, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0],
	"swat_tell": ["attack-swing", 1.0, 4.0, 0.0, 0.0, 0.0, 0.35, 0.0, 0.0],
	"swat": ["attack-swing", 1.3, 4.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0],
	"burp_tell": ["idle", 0.5, -8.0, 0.0, 0.0, 0.2, -1.0, 1.0, 0.0],
	"burp": ["idle", 1.0, 6.0, 0.0, 0.0, 0.45, -1.0, 0.0, 0.0],
	"laugh": ["emote-yes", 1.0, 70.0, 0.0, 0.0, 1.0, -1.0, 0.0, 0.0],
	"stomp_tell": ["attack-kick-right", 1.0, 0.0, 0.0, 0.0, 0.0, 0.55, 0.0, 0.0],
	"stomp": ["attack-kick-right", 1.4, 0.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0],
	"grab_tell": ["pick-up", 1.0, 10.0, 0.0, 0.0, 0.3, 1.1, 0.0, 0.0],
	"lift": ["interact-right", 0.25, 60.0, 0.0, 0.0, 0.6, 0.85, 0.0, 0.0],
	"chew": ["crouch", 1.0, 45.0, 0.0, 0.0, 0.0, -1.0, 0.0, 1.0],
	"spit": ["attack-melee-right", 1.0, 20.0, 0.0, 0.0, 0.7, -1.0, 0.0, 0.0],
	"tipped": ["sit", 1.0, 40.0, 2.2, 0.0, 1.0, -1.0, 0.0, 0.0],
	"chug": ["holding-both", 1.0, 50.0, 0.0, 0.0, 0.3, -1.0, 0.0, 0.0],
	"flop_tell": ["fall", 1.0, 28.0, 0.0, 0.0, 0.3, -1.0, 0.0, 0.0],
	"flop_lie": ["fall", 0.4, 0.0, -0.4, 80.0, 1.0, -1.0, 0.0, 0.0],
	"run": ["sprint", 0.8, 14.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0],
	"cannon_air": ["jump", 0.6, 0.0, 0.0, 0.0, 0.5, -1.0, 0.0, 0.0],
	"pool_sit": ["sit", 1.0, 25.0, 1.6, 0.0, 1.0, -1.0, 0.0, 0.0],
	"finale": ["sit", 0.6, 22.0, 2.2, 0.0, 0.45, -1.0, 0.0, 0.0],
	"out": ["die", 0.4, 0.0, 0.0, 0.0, 0.2, -1.0, 0.0, 0.0],
	"party": ["walk", 0.7, 4.0, 0.0, 0.0, 0.0, -1.0, 0.0, 0.0],
}
const POSE_NAMES := ["idle", "walk", "swat_tell", "swat", "burp_tell", "burp", "laugh", "stomp_tell", "stomp",
	"grab_tell", "lift", "chew", "spit", "tipped", "chug", "flop_tell", "flop_lie", "run", "cannon_air",
	"pool_sit", "finale", "out", "party"]

var pose := "idle"
var restart := 0               # bumped by the server to replay the same clip from the start
var _restart_seen := 0
var bend := 10.0
var pitch := 0.0
var drop := 0.0
var mouth := 0.0
var swell := 0.0
var cheeks := 0.0
var hop := 0.0                 # hiccup hop (metres)
var jig := 0.0                 # belly jiggle (spring), kicked by hits and laughs
var _jig_v := 0.0
var follow: Node3D = null      # clients: the synced entity this body follows
var _t := 0.0

var tilt: Node3D               # pitch / drop pivot at the feet
var holder: Node3D             # the scaled model
var skel: Skeleton3D = null
var ap: AnimationPlayer = null
var body: AnimatableBody3D
var _bi := {}                  # bone name -> index
var _mouth_mi: MeshInstance3D
var _glow_mi: MeshInstance3D
var _belly_mi: MeshInstance3D
var _cheek_mis: Array = []
var _cur := ""
var s := 1.0                   # uniform model scale (model units -> metres)


func build(visual: bool) -> void:
	tilt = Node3D.new()
	tilt.name = "Tilt"
	add_child(tilt)
	holder = Models.place(tilt, MODEL, Vector3.ZERO, Vector3(0, H, 0))
	if holder != null:
		holder.scale = STRETCH
		var inst: Node3D = holder.get_child(0)
		s = inst.scale.y
		var sk := holder.find_children("*", "Skeleton3D", true, false)
		if not sk.is_empty():
			skel = sk[0]
			for i in skel.get_bone_count():
				_bi[skel.get_bone_name(i)] = i
		var aps := holder.find_children("*", "AnimationPlayer", true, false)
		if not aps.is_empty():
			ap = aps[0]
			ap.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
			for n in LOOPS:
				if ap.has_animation(n):
					ap.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	# The only collider: a fat capsule for the legs and belly (the head is a hit test, not a body).
	body = AnimatableBody3D.new()
	body.name = "Body"
	# Follow Rick directly. With sync_to_physics on, the capsule stayed where it was built (the world origin,
	# 3 m in front of him at home) once he was moved, and blocked throws at his mouth.
	body.sync_to_physics = false
	var cs := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 1.45
	cap.height = 5.0
	cs.shape = cap
	cs.position = Vector3(0, 2.5, 0.2)
	body.add_child(cs)
	tilt.add_child(body)
	if visual and skel != null:
		_dress()


func _part(parent: Node, mesh: Mesh, pos: Vector3, c: Color, sc := Vector3.ONE, ink := true) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.position = pos
	mi.scale = sc
	mi.material_override = Build.mat(c)
	parent.add_child(mi)
	if ink and c.a > 0.99:
		Build.ink(mi)
	return mi


static func _sphere(r: float) -> SphereMesh:
	var m := SphereMesh.new()
	m.radius = r
	m.height = r * 2.0
	m.radial_segments = 20
	m.rings = 10
	return m


static func _box(sz: Vector3) -> BoxMesh:
	var m := BoxMesh.new()
	m.size = sz
	return m


func _attach(bone: String) -> Node3D:
	var ba := BoneAttachment3D.new()
	ba.bone_name = bone
	skel.add_child(ba)
	return ba


## Belly, apron, cap, face and spatula (model units: the whole thing is scaled with the body).
func _dress() -> void:
	var sp := _attach("Spine")
	_belly_mi = _part(sp, _sphere(0.5), Vector3(0, 0.02, 0.32), SHIRT)
	var apron := _part(sp, _box(Vector3(0.62, 0.8, 0.03)), Vector3(0, 0.02, 0.84), Color(0.97, 0.97, 0.95), Vector3.ONE, false)
	apron.rotation_degrees.x = -6.0
	var l := Label3D.new()
	l.text = "KISS\nTHE\nCOOK"
	l.font_size = 64
	l.pixel_size = 0.0032
	l.modulate = Color(0.85, 0.12, 0.12)
	l.outline_size = 0
	l.position = Vector3(0, 0.02, 0.02)
	l.billboard = BaseMaterial3D.BILLBOARD_DISABLED
	l.shaded = false
	apron.add_child(l)
	var hd := _attach("Head")
	var red := Color(0.86, 0.16, 0.14)
	_part(hd, CylinderMesh.new(), Vector3(0, 1.02, 0), red, Vector3(1.04, 0.14, 1.04))       # cap crown (CylinderMesh: r 0.5, h 2)
	_part(hd, _box(Vector3(0.6, 0.04, 0.4)), Vector3(0, 0.9, -0.62), red)                      # brim, worn backwards
	_part(hd, _sphere(0.11), Vector3(0, 0.46, 0.56), Color(0.92, 0.2, 0.18))                   # red nose
	for x in [-0.3, 0.3]:
		_cheek_mis.append(_part(hd, _sphere(0.12), Vector3(x, 0.36, 0.48), Color(1.0, 0.45, 0.42), Vector3(1, 0.8, 0.6), false))
	_mouth_mi = _part(hd, _sphere(0.25), MOUTH_LOCAL, Color(0.25, 0.04, 0.05), Vector3(1.3, 0.55, 0.45), false)
	var gm := StandardMaterial3D.new()
	gm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	gm.albedo_color = Color(1.0, 0.85, 0.3)
	gm.no_depth_test = true          # WIDE OPEN shows through his own face when he lies down or sits
	gm.render_priority = 2
	_glow_mi = MeshInstance3D.new()
	_glow_mi.mesh = _sphere(0.2)
	_glow_mi.material_override = gm
	_glow_mi.position = MOUTH_LOCAL + Vector3(0, 0, -0.02)
	_glow_mi.scale = Vector3(1.2, 0.8, 0.5)
	_glow_mi.visible = false
	hd.add_child(_glow_mi)
	var rh := _attach("RightHand")
	_part(rh, _box(Vector3(0.07, 0.9, 0.07)), Vector3(0, 0.45, 0), Color(0.45, 0.3, 0.18))
	_part(rh, _box(Vector3(0.42, 0.5, 0.04)), Vector3(0, 1.1, 0), Color(0.75, 0.77, 0.8))


## Pose id <-> name (synced in the entity's flags).
static func pose_id(n: String) -> int:
	return maxi(0, POSE_NAMES.find(n))


static func pose_name(i: int) -> String:
	return POSE_NAMES[i] if i >= 0 and i < POSE_NAMES.size() else "idle"


static func pose_mouth(n: String) -> float:
	return float(POSES.get(n, POSES["idle"])[5])


## Advance the clip and lay the pose on top. Called every frame on every peer.
func step(dt: float) -> void:
	_t += dt
	if follow != null and is_instance_valid(follow):
		var fx: Transform3D = Interp.drawn(follow)   # every frame: where his entity is drawn, not its last tick
		global_position = fx.origin
		rotation.y = fx.basis.get_euler().y
	var P: Array = POSES.get(pose, POSES["idle"])
	var k := 1.0 - exp(-6.0 * dt)
	bend = lerpf(bend, float(P[2]), k)
	drop = lerpf(drop, float(P[3]), k)
	pitch = lerpf(pitch, float(P[4]), 1.0 - exp(-4.0 * dt))
	mouth = move_toward(mouth, float(P[5]), dt * 4.0)
	swell = move_toward(swell, float(P[7]), dt * (1.0 if float(P[7]) > swell else 4.0))
	cheeks = move_toward(cheeks, float(P[8]), dt * 3.0)
	hop = move_toward(hop, 0.0, dt * 2.5)
	if tilt != null:
		tilt.rotation.x = deg_to_rad(pitch)
		tilt.position.y = -drop + hop
	_jig_v += (-jig * 90.0 - _jig_v * 7.0) * dt
	jig += _jig_v * dt
	if skel == null or ap == null:
		return
	if restart != _restart_seen or str(P[0]) != _cur:
		_restart_seen = restart
		_cur = str(P[0])
		if ap.has_animation(_cur):
			ap.play(_cur, 0.2)
			ap.seek(0.0, false)
	var spd := float(P[1])
	if float(P[6]) >= 0.0 and ap.current_animation_position >= float(P[6]):
		spd = 0.0
	skel.reset_bone_poses()
	ap.advance(dt * spd)
	# Drunk sway + the bend, spread over the three spine bones.
	var sway := sin(_t * 0.9) * 2.5 + sin(_t * 1.7 + 1.3) * 1.5
	var q := Quaternion(Vector3.RIGHT, deg_to_rad(bend / 3.0)) * Quaternion(Vector3.FORWARD, deg_to_rad(sway / 3.0))
	for bn in ["Spine", "Chest", "UpperChest"]:
		var i: int = _bi.get(bn, -1)
		if i >= 0:
			skel.set_bone_pose_rotation(i, skel.get_bone_pose_rotation(i) * q)
	if _mouth_mi != null:
		var o := clampf(mouth, 0.0, 1.0)
		_mouth_mi.scale = Vector3(1.3 + o * 0.5, 0.55 + o * 1.5 + absf(sin(_t * 9.0)) * 0.15 * cheeks, 0.45)
		_glow_mi.visible = o > 0.5
		_glow_mi.scale = Vector3(1.2, 0.8, 0.5) * (1.0 + 0.15 * sin(_t * 12.0))
		var kk := 1.0 + swell * 0.35 + jig * 0.12
		_belly_mi.scale = Vector3(kk, 1.0 + swell * 0.25 - jig * 0.08, kk)
		for c in _cheek_mis:
			(c as MeshInstance3D).scale = Vector3(1, 0.8, 0.6) * (1.0 + cheeks * (0.8 + 0.2 * sin(_t * 14.0)))


func kick_jiggle(amount: float) -> void:
	_jig_v += amount * 6.0


func _bone_xf(bone: String) -> Transform3D:
	var i: int = _bi.get(bone, -1)
	if skel == null or i < 0:
		return global_transform * Transform3D(Basis(), Vector3(0, H * 0.7, 0.6))
	return skel.global_transform * skel.get_bone_global_pose(i)


## Where the mouth is right now (world).
func mouth_world() -> Vector3:
	if skel == null:
		return global_transform * (tilt.transform * Vector3(0, H * 0.72, 2.5))
	return _bone_xf("Head") * MOUTH_LOCAL


func head_world() -> Vector3:
	if skel == null:
		return global_transform * (tilt.transform * Vector3(0, H * 0.8, 2.0))
	return _bone_xf("Head") * HEAD_LOCAL


func hand_world() -> Vector3:
	if skel == null:
		return global_transform * Vector3(-1.5, 3.0, 1.5)
	return _bone_xf("RightHand") * Vector3(0, 0.3, 0)


func lap_world() -> Vector3:
	var hips := _bone_xf("Hips").origin
	return Vector3(hips.x, 0.0, hips.z) + forward() * 2.2


func forward() -> Vector3:
	var f := global_basis.z
	f.y = 0.0
	return f.normalized() if f.length() > 0.01 else Vector3.BACK
