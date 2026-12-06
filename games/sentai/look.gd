extends RefCounted
## SENTAI vs KAIJU visuals (client side only): the rubber-suit kaiju, the DAI-YARDOH robot, hero suits,
## coloured explosions and the variety-TV captions. Everything is primitives built in code (original look).

const Build = preload("res://scripts/build.gd")

static var _mats := {}


static func mat(c: Color, glow := 0.0) -> StandardMaterial3D:
	var k := "%s|%.2f" % [c.to_html(), glow]
	if not _mats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = c
		m.roughness = 0.55
		if glow > 0.0:
			m.emission_enabled = true
			m.emission = c
			m.emission_energy_multiplier = glow
		if c.a < 0.99:
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_mats[k] = m
	return _mats[k]


static func part(parent: Node3D, mesh: Mesh, pos: Vector3, c: Color, scl := Vector3.ONE, rot := Vector3.ZERO, glow := 0.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat(c, glow)
	mi.position = pos
	mi.scale = scl
	mi.rotation_degrees = rot
	parent.add_child(mi)
	return mi


static func boxm(s: Vector3) -> BoxMesh:
	var b := BoxMesh.new()
	b.size = s
	return b


static func sph(r: float) -> SphereMesh:
	var s := SphereMesh.new()
	s.radius = r
	s.height = r * 2.0
	s.radial_segments = 16
	s.rings = 8
	return s


static func cylm(r0: float, r1: float, h: float) -> CylinderMesh:
	var c := CylinderMesh.new()
	c.top_radius = r0
	c.bottom_radius = r1
	c.height = h
	c.radial_segments = 12
	return c


static func pivot(parent: Node3D, pos: Vector3, nm: String) -> Node3D:
	var n := Node3D.new()
	n.name = nm
	n.position = pos
	parent.add_child(n)
	return n


# ================================================================== the kaiju (2.6 m tall at scale 1, feet at y 0)

## A rubber-suit monster: big feet, belly plate, back spikes, a tail, a snout, tiny arms, a back zipper.
static func kaiju(skin: Color, belly: Color, spikes: Color) -> Node3D:
	var root := Node3D.new()
	root.name = "Kaiju"
	var body := pivot(root, Vector3(0, 0, 0), "Body")
	for side in [-1, 1]:
		var leg := pivot(body, Vector3(0.36 * side, 0.95, 0), "Leg%s" % ("L" if side < 0 else "R"))
		part(leg, cylm(0.26, 0.32, 0.9), Vector3(0, -0.45, 0), skin)
		part(leg, boxm(Vector3(0.5, 0.22, 0.75)), Vector3(0, -0.85, -0.12), skin.darkened(0.15))
		for t in 3:   # toe claws
			part(leg, boxm(Vector3(0.1, 0.1, 0.18)), Vector3(-0.15 + 0.15 * t, -0.9, -0.52), Color(0.95, 0.92, 0.8))
	part(body, sph(0.7), Vector3(0, 1.35, 0), skin, Vector3(1.0, 1.15, 0.9))
	part(body, sph(0.55), Vector3(0, 1.3, -0.25), belly, Vector3(0.95, 1.1, 0.6))
	for i in 5:   # belly plates
		part(body, boxm(Vector3(0.62 - absf(i - 2) * 0.06, 0.06, 0.05)), Vector3(0, 0.95 + i * 0.16, -0.58), belly.darkened(0.15))
	part(body, boxm(Vector3(0.04, 0.9, 0.04)), Vector3(0, 1.45, 0.66), Color(0.25, 0.25, 0.25))   # the zipper
	var head := pivot(body, Vector3(0, 2.05, -0.1), "Head")
	part(head, sph(0.42), Vector3(0, 0.05, 0), skin, Vector3(1.0, 0.9, 1.1))
	part(head, boxm(Vector3(0.5, 0.28, 0.5)), Vector3(0, -0.02, -0.42), skin)   # snout
	var jaw := pivot(head, Vector3(0, -0.16, -0.2), "Jaw")
	part(jaw, boxm(Vector3(0.46, 0.12, 0.62)), Vector3(0, -0.04, -0.22), skin.darkened(0.2))
	for t in 4:
		part(head, boxm(Vector3(0.06, 0.08, 0.06)), Vector3(-0.18 + 0.12 * t, -0.18, -0.64), Color(1, 1, 0.95))
	for side in [-1, 1]:
		part(head, sph(0.1), Vector3(0.24 * side, 0.18, -0.3), Color(1.0, 0.85, 0.1), Vector3.ONE, Vector3.ZERO, 1.5)
		part(head, sph(0.045), Vector3(0.25 * side, 0.18, -0.39), Color(0.05, 0.05, 0.05))
		var arm := pivot(body, Vector3(0.62 * side, 1.65, -0.2), "Arm%s" % ("L" if side < 0 else "R"))
		part(arm, cylm(0.12, 0.15, 0.6), Vector3(0, -0.2, -0.15), skin, Vector3.ONE, Vector3(50, 0, 0))
		for t in 3:
			part(arm, boxm(Vector3(0.05, 0.05, 0.16)), Vector3(-0.07 + 0.07 * t, -0.42, -0.42), Color(0.95, 0.92, 0.8))
	var tail := pivot(body, Vector3(0, 1.0, 0.55), "Tail")
	var r := 0.34
	var at := Vector3.ZERO
	for i in 6:
		part(tail, sph(r), at, skin)
		if i % 2 == 0:
			part(tail, boxm(Vector3(0.06, r * 1.1, r * 1.1)), at + Vector3(0, r * 0.8, 0), spikes, Vector3.ONE, Vector3(45, 0, 0))
		at += Vector3(0, -0.12, 0.36)
		r *= 0.82
	for i in 5:   # back spikes
		var h := 0.42 - absf(i - 1.5) * 0.06
		part(body, boxm(Vector3(0.07, h, h)), Vector3(0, 1.25 + i * 0.22, 0.62 - i * 0.04), spikes, Vector3.ONE, Vector3(45, 0, 0))
	return root


## Poses the kaiju model for this frame. raise 0..1: the claw cocked up over its head (the model faces -Z: a
## positive X rotation swings an arm forward and up); follow 0..1: the claw has come down and swings on through.
## (Before 2026-12-05 the signs were the other way round: the claw "swiped" backwards over its shoulder.)
static func pose_kaiju(k: Node3D, walk: float, t: float, raise: float, follow: float, breath: float, down: float) -> void:
	var swipe := maxf(raise, follow)
	var body: Node3D = k.get_node("Body")
	var stride := sin(t * 7.0) * 0.45 * walk
	body.get_node("LegL").rotation.x = stride
	body.get_node("LegR").rotation.x = -stride
	body.rotation.z = sin(t * 7.0) * 0.06 * walk        # the rubber-suit waddle
	body.position.y = absf(sin(t * 7.0)) * 0.06 * walk
	body.get_node("Tail").rotation.y = sin(t * 2.3) * 0.35
	body.get_node("ArmL").rotation.x = raise * 1.5 - follow * 0.5 + sin(t * 3.0) * 0.1
	body.get_node("ArmR").rotation.x = raise * 2.3 - follow * 0.7 + sin(t * 3.0 + 1.0) * 0.1
	body.get_node("ArmR").rotation.y = -raise * 0.5 + follow * 0.6
	body.rotation.y = -raise * 0.25 + follow * 0.3   # the whole suit twists into the swing
	var head: Node3D = body.get_node("Head")
	head.rotation.x = -breath * 0.5 + down * 0.5
	head.get_node("Jaw").rotation.x = breath * 0.6 + swipe * 0.2
	body.rotation.x = down * 0.55
	body.position.y -= down * 0.5


## The FINAL FORM: the same rubber suit, darker and shifted to magenta, with the city's wreckage stuck all over it
## (cardboard blocks with windows), a crown of horns, glowing spikes, eyes and a core in its chest, and its own
## light that turns the set red. A different silhouette from the giant: spikier, plated, lumpy with rubble.
static func kaiju_final(skin: Color, belly: Color, spikes: Color) -> Node3D:
	var sk := skin.lerp(Color(0.4, 0.05, 0.22), 0.5).darkened(0.25)
	var root := kaiju(sk, belly.lerp(Color(1.0, 0.35, 0.2), 0.5), spikes.lerp(Color(1.0, 0.15, 0.4), 0.7))
	var body: Node3D = root.get_node("Body")
	var head: Node3D = body.get_node("Head")
	var hot := Color(1.0, 0.25, 0.55)
	for side in [-1, 1]:   # the crown and the shoulder horns
		part(head, boxm(Vector3(0.1, 0.55, 0.1)), Vector3(0.22 * side, 0.45, 0.05), hot, Vector3.ONE, Vector3(-20, 0, -25 * side), 1.6)
		part(head, boxm(Vector3(0.08, 0.35, 0.08)), Vector3(0.12 * side, 0.4, -0.2), hot, Vector3.ONE, Vector3(-35, 0, -10 * side), 1.6)
		part(head, sph(0.11), Vector3(0.24 * side, 0.18, -0.3), Color(1.0, 0.1, 0.2), Vector3.ONE, Vector3.ZERO, 4.0)
		part(body, boxm(Vector3(0.14, 0.6, 0.14)), Vector3(0.75 * side, 1.95, 0.05), hot, Vector3.ONE, Vector3(0, 0, -50 * side), 1.4)
		part(body, boxm(Vector3(0.5, 0.35, 0.45)), Vector3(0.62 * side, 1.7, 0.0), sk.darkened(0.2))   # shoulder plates
	var core := part(body, sph(0.24), Vector3(0, 1.45, -0.6), Color(1.0, 0.35, 0.6), Vector3(1, 1, 0.5), Vector3.ZERO, 4.0)
	core.name = "Core"
	var rng := RandomNumberGenerator.new()
	rng.seed = 99
	var tints := [Color(0.78, 0.62, 0.42), Color(0.82, 0.78, 0.7), Color(0.72, 0.74, 0.78), Color(0.85, 0.7, 0.55)]
	for i in 11:   # the city's wreckage, stuck on
		var s := Vector3(rng.randf_range(0.18, 0.38), rng.randf_range(0.3, 0.6), rng.randf_range(0.18, 0.32))
		var at := Vector3(rng.randf_range(-0.6, 0.6), rng.randf_range(0.9, 2.0), rng.randf_range(0.25, 0.7))
		var mi := part(body, boxm(s), at, Color.WHITE, Vector3.ONE, Vector3(rng.randf_range(-40, 40), rng.randf_range(-40, 40), rng.randf_range(-40, 40)))
		mi.material_override = building_mat(tints[i % tints.size()])
	var tail: Node3D = body.get_node("Tail")
	for i in 3:
		part(tail, boxm(Vector3(0.3, 0.4, 0.3)), Vector3(0, 0.3 - i * 0.12, 0.2 + i * 0.6), Color.WHITE, Vector3.ONE, Vector3(30, i * 40, 10)).material_override = building_mat(tints[i])
	var light := OmniLight3D.new()
	light.name = "Glow"
	light.light_color = Color(1.0, 0.3, 0.5)
	light.light_energy = 2.0
	light.omni_range = 9.0
	light.position = Vector3(0, 1.6, -1.2)
	body.add_child(light)
	return root


## The final form's glow: the core and the light swell as it charges the breath beam.
static func glow_kaiju(k: Node3D, charge: float, t: float) -> void:
	var core = k.get_node_or_null("Body/Core")
	if core == null:
		return
	(core as Node3D).scale = Vector3(1, 1, 0.5) * (1.0 + 1.6 * charge + 0.12 * sin(t * 5.0))
	var l = k.get_node_or_null("Body/Glow")
	if l is OmniLight3D:
		(l as OmniLight3D).light_energy = 1.6 + 5.0 * charge + 0.4 * sin(t * 3.0)


## The sweeping breath beam (length r): a hot core inside a wide glow, pointing down -Z.
static func breath_beam(r: float) -> Node3D:
	var n := Node3D.new()
	n.name = "BreathBeam"
	for k in 2:
		var mi := MeshInstance3D.new()
		mi.mesh = boxm(Vector3(1.0 if k == 0 else 2.6, 1.0 if k == 0 else 2.6, r))
		var mt := StandardMaterial3D.new()
		mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mt.albedo_color = Color(1.0, 0.95, 1.0, 0.95) if k == 0 else Color(1.0, 0.25, 0.65, 0.45)
		mi.material_override = mt
		mi.position = Vector3(0, 0, -r * 0.5)
		n.add_child(mi)
	return n


## Pieces of the flattened city fly into the kaiju as it rises (pure decoration).
static func wreckage_in(parent: Node, city: Array, flat: Array, to: Vector3, t: float) -> void:
	var list := flat.duplicate()
	list.shuffle()
	for j in mini(16, list.size()):
		var b: Dictionary = city[int(list[j])]
		var s: Vector3 = b.s
		var mi := MeshInstance3D.new()
		mi.mesh = boxm(Vector3(s.x * 0.5, minf(s.y * 0.4, 2.0), s.z * 0.5))
		mi.material_override = building_mat(Color(0.8, 0.7, 0.55))
		parent.add_child(mi)
		mi.global_position = (b.p as Vector3) + Vector3.UP * 0.5
		var tw := mi.create_tween()
		var d := t * (0.5 + 0.5 * float(j) / 16.0)
		tw.set_parallel(true)
		tw.tween_property(mi, "global_position", to + Vector3(randf_range(-2, 2), randf_range(0, 4), randf_range(-2, 2)), d).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
		tw.tween_property(mi, "rotation", Vector3(randf_range(-6, 6), randf_range(-6, 6), randf_range(-6, 6)), d)
		tw.tween_property(mi, "scale", Vector3.ONE * 0.3, d).set_delay(d * 0.6)
		tw.chain().tween_callback(mi.queue_free)


# ================================================================== DAI-YARDOH (12 m tall, feet at y 0)

const SLOTS := ["head", "arm_r", "arm_l", "leg_r", "leg_l", "cannon"]


## cols: slot -> colour. The robot faces -Z. Hierarchy (v3, 2026-12-05): Body (bobs) holds the legs (hip pivots, each
## with a Shin pivot at the knee) and the hips; Torso (a pivot at the waist, twists into punches and leans) holds the
## chest, the emblem, the arms (shoulder pivots, each with a Fore pivot at the elbow), the head, the cannon and the
## SUPER pack. Every limb pivot hangs down its own -Y: a POSITIVE X rotation swings it FORWARD (toward -Z).
static func robot(cols: Dictionary) -> Node3D:
	var root := Node3D.new()
	root.name = "Robot"
	var body := pivot(root, Vector3.ZERO, "Body")
	var white := Color(0.93, 0.93, 0.95)
	var steel := Color(0.55, 0.58, 0.64)
	for side in [-1, 1]:
		var key := "leg_l" if side < 0 else "leg_r"
		var leg := pivot(body, Vector3(1.1 * side, 5.2, 0), "Leg%s" % ("L" if side < 0 else "R"))
		var c: Color = cols.get(key, white)
		part(leg, boxm(Vector3(1.5, 2.6, 1.6)), Vector3(0, -1.3, 0), c)
		part(leg, boxm(Vector3(1.0, 0.8, 0.12)), Vector3(0, -1.3, -0.82), white)   # thigh stripe
		var shin := pivot(leg, Vector3(0, -2.65, 0), "Shin")
		part(shin, boxm(Vector3(1.3, 0.6, 1.3)), Vector3.ZERO, steel)                 # knee
		part(shin, boxm(Vector3(1.0, 0.5, 0.2)), Vector3(0, 0.05, -0.7), white)      # knee cap
		part(shin, boxm(Vector3(1.6, 2.2, 1.7)), Vector3(0, -1.25, 0), c)
		part(shin, boxm(Vector3(1.9, 0.7, 2.6)), Vector3(0, -2.2, -0.35), white)     # foot
	part(body, boxm(Vector3(3.6, 1.2, 2.0)), Vector3(0, 5.6, 0), steel)            # hips
	var torso := pivot(body, Vector3(0, 5.6, 0), "Torso")
	part(torso, boxm(Vector3(4.2, 3.0, 2.4)), Vector3(0, 2.1, 0), white)            # chest
	part(torso, boxm(Vector3(3.0, 1.6, 0.3)), Vector3(0, 2.3, -1.25), Color(0.85, 0.15, 0.12))   # chest plate
	var emb := part(torso, sph(0.55), Vector3(0, 2.3, -1.45), Color(1.0, 0.85, 0.2), Vector3(1, 1, 0.4), Vector3.ZERO, 1.2)   # the emblem
	emb.name = "Emblem"
	var core := part(torso, sph(0.5), Vector3(0, 2.3, -1.5), Color(1.0, 0.95, 0.6), Vector3(1, 1, 0.4), Vector3.ZERO, 5.0)   # (the EMBLEM BUSTER's glow)
	core.name = "EmblemGlow"
	core.visible = false
	for i in 5:   # five colour stripes across the belt: the squad
		part(torso, boxm(Vector3(0.62, 0.45, 0.12)), Vector3(-1.3 + 0.65 * i, 0.65, -1.26), [Color(0.9, 0.1, 0.1), Color(0.1, 0.35, 0.95), Color(1.0, 0.85, 0.1), Color(0.1, 0.75, 0.25), Color(1.0, 0.45, 0.75)][i])
	for side in [-1, 1]:
		var key := "arm_l" if side < 0 else "arm_r"
		var c: Color = cols.get(key, white)
		var arm := pivot(torso, Vector3(2.75 * side, 3.0, 0), "Arm%s" % ("L" if side < 0 else "R"))
		part(arm, boxm(Vector3(1.6, 1.4, 1.8)), Vector3(0.1 * side, 0.2, 0), c)   # shoulder
		part(arm, boxm(Vector3(1.1, 2.0, 1.1)), Vector3(0, -1.4, 0), c)
		var fore := pivot(arm, Vector3(0, -2.5, 0), "Fore")
		part(fore, boxm(Vector3(0.9, 0.9, 0.9)), Vector3.ZERO, steel)              # elbow
		part(fore, boxm(Vector3(1.2, 1.8, 1.2)), Vector3(0, -0.8, 0), white)
		part(fore, boxm(Vector3(1.3, 1.0, 1.3)), Vector3(0, -2.1, 0), c.darkened(0.2))   # fist
		part(fore, boxm(Vector3(1.32, 0.25, 0.5)), Vector3(0, -2.1, -0.45), Color(1.0, 0.85, 0.2))   # knuckle guard
	var head := pivot(torso, Vector3(0, 3.7, 0), "Head")
	var hc: Color = cols.get("head", Color(0.9, 0.1, 0.1))
	part(head, boxm(Vector3(1.5, 1.4, 1.5)), Vector3(0, 0.75, 0), hc)
	part(head, boxm(Vector3(1.2, 0.4, 0.1)), Vector3(0, 0.85, -0.78), Color(0.1, 0.1, 0.12))   # visor
	part(head, boxm(Vector3(1.0, 0.12, 0.08)), Vector3(0, 0.85, -0.84), Color(0.3, 0.9, 1.0), Vector3.ONE, Vector3.ZERO, 2.0)
	for side in [-1, 1]:   # the V crest
		part(head, boxm(Vector3(0.15, 1.0, 0.15)), Vector3(0.3 * side, 1.65, -0.6), Color(1.0, 0.85, 0.2), Vector3.ONE, Vector3(0, 0, -35 * side))
	var can := pivot(torso, Vector3(1.6, 3.8, 0.6), "Cannon")
	part(can, boxm(Vector3(0.8, 0.8, 1.2)), Vector3.ZERO, cols.get("cannon", steel))
	part(can, cylm(0.25, 0.3, 2.2), Vector3(0, 0.15, -1.2), cols.get("cannon", steel).darkened(0.2), Vector3.ONE, Vector3(90, 0, 0))
	# the HEDGE-CLIPPER SABER grows out of the right fist along the arm's line (-Y of the forearm)
	var saber := pivot(body.get_node("Torso/ArmR/Fore"), Vector3(0, -2.2, 0), "Saber")
	part(saber, boxm(Vector3(0.45, 10.0, 0.9)), Vector3(0, -5.3, 0), Color(0.55, 1.0, 0.7), Vector3.ONE, Vector3.ZERO, 3.0)
	for k in 6:   # the hedge-clipper teeth
		part(saber, boxm(Vector3(0.3, 0.4, 0.5)), Vector3(0, -1.7 - k * 1.5, -0.6), Color(0.85, 0.9, 0.95), Vector3.ONE, Vector3(45, 0, 0))
	part(saber, boxm(Vector3(0.6, 0.6, 0.6)), Vector3(0, 0, 0), Color(1.0, 0.85, 0.2))
	saber.visible = false
	# SUPER GATTAI: GOLD's twin cannon pack (docks on the back for the final form) with a pair of fins
	var sup := pivot(torso, Vector3(0, 3.0, 1.4), "Super")
	var gold := Color(1.0, 0.78, 0.22)
	part(sup, boxm(Vector3(3.2, 1.6, 1.4)), Vector3.ZERO, gold)
	for side in [-1, 1]:
		part(sup, cylm(0.42, 0.5, 4.6), Vector3(1.2 * side, 1.3, -1.4), gold.darkened(0.25), Vector3.ONE, Vector3(70, 0, 0))
		part(sup, sph(0.32), Vector3(1.2 * side, 2.1, -3.5), Color(1.0, 0.95, 0.6), Vector3.ONE, Vector3.ZERO, 2.5)
		part(sup, boxm(Vector3(2.8, 0.18, 1.4)), Vector3(2.4 * side, 0.4, 0.4), gold, Vector3.ONE, Vector3(0, 20 * side, 25 * side))
	part(sup, sph(0.5), Vector3(0, 0.3, 0.75), Color(1.0, 0.3, 0.2), Vector3(1, 1, 0.5), Vector3.ZERO, 2.0)
	sup.visible = false
	return root


## Arm punch timing (seconds since the press; game.gd ARM_WIND is the wind-up and when the blow lands).
const PUNCH_WIND := 0.42
const PUNCH_SNAP := 0.09    # the fist shoots out this fast ...
const PUNCH_HOLD := 0.16    # ... stays out (the follow-through) ...
const PUNCH_BACK := 0.4     # ... and comes back to the guard over this long
## The fighting stance: upper arms a little forward, forearms up, fists in front of the chest.
const GUARD_UP := 0.35
const GUARD_FORE := 1.25


## One arm's punch at time t since its press: [upper arm X, forearm X, torso twist share, forward lean], or null when idle.
static func _punch_curve(t: float):
	if t < 0.0 or t > PUNCH_WIND + PUNCH_SNAP + PUNCH_HOLD + PUNCH_BACK:
		return null
	if t < PUNCH_WIND:   # wind-up: the shoulder pulls back, the elbow bends hard, the torso turns away
		var u := smoothstep(0.0, PUNCH_WIND, t)
		return [lerpf(GUARD_UP, -0.6, u), lerpf(GUARD_FORE, 1.8, u), -0.32 * u, 0.06 * u]
	t -= PUNCH_WIND
	if t < PUNCH_SNAP:   # the snap: the fist shoots straight out, the torso whips round into it
		var u := 1.0 - pow(1.0 - t / PUNCH_SNAP, 3.0)
		return [lerpf(-0.6, 1.6, u), lerpf(1.8, 0.0, u), lerpf(-0.32, 0.38, u), lerpf(0.06, -0.16, u)]
	t -= PUNCH_SNAP
	if t < PUNCH_HOLD:   # follow-through: it holds out there, leaning in
		return [1.6, 0.0, 0.38, -0.16]
	t -= PUNCH_HOLD
	var u := smoothstep(0.0, PUNCH_BACK, t)
	return [lerpf(1.6, GUARD_UP, u), lerpf(0.0, GUARD_FORE, u), lerpf(0.38, 0.0, u), lerpf(-0.16, 0.0, u)]


## Poses DAI-YARDOH. d: walk 0..1, t (the animation clock), pt {slot: seconds since its last action; 9 = long ago},
## block {arm_l / arm_r: 0..1}, lean (radians, sideways), fwd (forward speed -1..1), fin_t (seconds into the FINAL
## ATTACK, 0 = none: the saber comes up, a slow slash, then the held frame, FIN_SLASH / FIN_FREEZE), assemble 0..1,
## sup (SUPER GATTAI docking 0..1, -1 = none), bust (seconds into the EMBLEM BUSTER, -1 = none), gauge 0..1,
## parry (seconds since a parry).
static func pose_robot(r: Node3D, d: Dictionary) -> void:
	var t: float = d.get("t", 0.0)
	var walk: float = d.get("walk", 0.0)
	var pt: Dictionary = d.get("pt", {})
	var block: Dictionary = d.get("block", {})
	var fin_t: float = d.get("fin_t", 0.0)
	var bust: float = d.get("bust", -1.0)
	var body: Node3D = r.get_node("Body")
	var torso: Node3D = body.get_node("Torso")
	# ---- legs: thigh swing, the knee bends as each foot comes through, the body dips at each footfall
	var ph := t * 3.2
	for side in ["L", "R"]:
		var p := ph + (0.0 if side == "L" else PI)
		var leg: Node3D = body.get_node("Leg" + side)
		var thigh := sin(p) * 0.42 * walk
		var knee := -maxf(0.0, cos(p)) * 0.75 * walk
		var st: float = pt.get("leg_" + side.to_lower(), 9.0)
		if st < 0.6:   # a stomp: the knee comes up high, then the foot slams down
			var u := sin(clampf(st / 0.5, 0.0, 1.0) * PI)
			thigh += 0.85 * u
			knee -= 1.1 * u
		leg.rotation.x = thigh
		(leg.get_node("Shin") as Node3D).rotation.x = knee
	body.position.y = (0.18 - absf(sin(ph)) * 0.36) * walk
	body.rotation.z = float(d.get("lean", 0.0)) + sin(ph) * 0.04 * walk + sin(t * 1.7) * 0.02   # it never quite stands still
	# ---- arms: the guard, punches (wind, snap, follow-through, back), blocking, the walk's swing
	var twist := 0.0
	var lean_f := -0.1 * float(d.get("fwd", 0.0))   # leaning into the walk (a negative X tips the top forward)
	for side in ["L", "R"]:
		var sg := -1.0 if side == "L" else 1.0
		var arm: Node3D = torso.get_node("Arm" + side)
		var fore: Node3D = arm.get_node("Fore")
		var up := GUARD_UP - sg * sin(ph) * 0.25 * walk
		var fx := GUARD_FORE
		var spread := 0.0
		var c = _punch_curve(pt.get("arm_" + side.to_lower(), 9.0))
		if c != null:
			up = c[0]
			fx = c[1]
			twist += float(c[2]) * sg
			lean_f += float(c[3])
		var b: float = block.get("arm_" + side.to_lower(), 0.0)
		if b > 0.0 and c == null:   # the guard: forearm up across the face
			up = lerpf(up, 1.05, b)
			fx = lerpf(fx, 1.95, b)
			spread = -0.45 * b
		if bust >= 0.0:   # the EMBLEM BUSTER: arms flung wide, then braced
			var u := smoothstep(0.0, 0.35, bust)
			up = lerpf(up, 0.25, u)
			fx = lerpf(fx, 0.35, u)
			spread = 1.25 * u
		arm.rotation = Vector3(up, 0, spread * sg)
		fore.rotation.x = fx
	if bust >= 0.0:
		var bu := smoothstep(0.0, 0.5, bust)
		lean_f += 0.16 * bu if bust < 0.9 else -0.12   # rears back while it charges, then braces into the beam
	# ---- the FINAL ATTACK: the saber comes up overhead (and a little behind), then a slow slash down and forward
	var arm_r: Node3D = torso.get_node("ArmR")
	var saber: Node3D = arm_r.get_node("Fore/Saber")
	saber.visible = fin_t > 0.0
	if fin_t > 0.0:
		var up := smoothstep(0.15, 1.5, fin_t)
		var down := smoothstep(FIN_SLASH - 0.4, FIN_FREEZE, fin_t)
		arm_r.rotation = Vector3(3.3 * up - 2.3 * down, 0, 0)
		(arm_r.get_node("Fore") as Node3D).rotation.x = 0.0
		saber.scale = Vector3(1, clampf(fin_t / 0.5, 0.05, 1.0), 1)
		twist = -0.35 * up + 0.8 * down
		lean_f = 0.1 * up - 0.3 * down
	torso.rotation = Vector3(clampf(lean_f, -0.4, 0.3), clampf(twist, -0.6, 0.8), 0)
	# ---- the emblem: brighter as the gauge fills; it blazes for the BUSTER
	var g: float = d.get("gauge", 0.0)
	var glow: MeshInstance3D = torso.get_node("EmblemGlow")
	glow.visible = g >= 1.0 or bust >= 0.0
	if glow.visible:
		var pulse := 1.0 + 0.15 * sin(t * 9.0)
		glow.scale = Vector3(1, 1, 0.4) * (pulse * (1.0 + 1.6 * smoothstep(0.0, 0.9, bust)) if bust >= 0.0 else pulse)
	(torso.get_node("Emblem") as Node3D).scale = Vector3(1, 1, 0.4) * (1.0 + 0.4 * g)
	var sp: Node3D = torso.get_node("Super")
	var sup: float = d.get("sup", -1.0)
	sp.visible = sup >= 0.0
	if sup >= 0.0:   # GOLD's cannon drops in from the sky and docks on the back
		var away := 1.0 - smoothstep(0.0, SUPER_LOCK, sup)
		sp.position = Vector3(0, 3.0, 1.4) + Vector3(0, 34, 14) * away * away
		sp.rotation = Vector3(0, away * 3.0, 0)
	var ct: float = pt.get("cannon", 9.0)   # the cannon kicks up when it fires
	(torso.get_node("Cannon") as Node3D).rotation.x = 0.35 * (1.0 - smoothstep(0.0, 0.35, ct)) if ct < 0.35 else 0.0
	var ht: float = pt.get("head", 9.0)
	var head: Node3D = torso.get_node("Head")
	head.rotation = Vector3(0.12 * (1.0 - smoothstep(0.0, 0.3, ht)) if ht < 0.3 else 0.0, sin(t * 0.9) * 0.08 - twist * 0.6, 0)
	# Assembly: the limbs fly in from far away and click on, one after another (ASSEMBLY order; the game
	# plays a fly-in whoosh as each one sets off and a CLUNK as it locks: limb_lock_at()).
	var assemble: float = d.get("assemble", 1.0)
	body.get_node("LegL").position = Vector3(-1.1, 5.2, 0) + Vector3(-14, -2, 6) * _limb_away(assemble, 0)
	body.get_node("LegR").position = Vector3(1.1, 5.2, 0) + Vector3(14, -2, 6) * _limb_away(assemble, 1)
	torso.get_node("ArmL").position = Vector3(-2.75, 3.0, 0) + Vector3(-16, 8, 0) * _limb_away(assemble, 2)
	torso.get_node("ArmR").position = Vector3(2.75, 3.0, 0) + Vector3(16, 8, 0) * _limb_away(assemble, 3)
	head.position = Vector3(0, 3.7, 0) + Vector3(0, 18, 0) * _limb_away(assemble, 4)
	torso.get_node("Cannon").position = Vector3(1.6, 3.8, 0.6) + Vector3(6, 14, 8) * _limb_away(assemble, 5)


## The EMBLEM BUSTER's beam: a gold core inside a wide glow, out of the chest along -Z, length r.
static func buster_beam(r: float) -> Node3D:
	var n := Node3D.new()
	n.name = "BusterBeam"
	for k in 3:
		var mi := MeshInstance3D.new()
		var w: float = [1.4, 3.0, 4.6][k]
		mi.mesh = boxm(Vector3(w, w, r))
		var mt := StandardMaterial3D.new()
		mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mt.albedo_color = [Color(1.0, 1.0, 0.92, 0.95), Color(1.0, 0.85, 0.3, 0.55), Color(1.0, 0.55, 0.15, 0.25)][k]
		mi.material_override = mt
		mi.position = Vector3(0, 0, -r * 0.5)
		n.add_child(mi)
	return n


const FIN_SLASH := 2.0      # (seconds into the FINAL ATTACK) the slash is coming down: its sound
const FIN_FREEZE := 2.6     # the freeze frame, until the boom at game.gd FINISH_ANIM
const SUPER_LOCK := 0.7     # (docking progress) GOLD's cannon locks on

const LIMB_STAGGER := 0.1   # each limb sets off this much (of the assembly) after the one before ...
const LIMB_FLIGHT := 0.5    # ... and takes this much of it to arrive


## Limb i's distance still to go (1 = far away, 0 = locked on) at assembly progress 0..1.
static func _limb_away(assemble: float, i: int) -> float:
	return 1.0 - clampf((assemble - i * LIMB_STAGGER) / LIMB_FLIGHT, 0.0, 1.0)


## When limb i sets off / locks on (assembly progress 0..1).
static func limb_fly_at(i: int) -> float:
	return i * LIMB_STAGGER


static func limb_lock_at(i: int) -> float:
	return i * LIMB_STAGGER + LIMB_FLIGHT


# ================================================================== hero suit

## A helmet with a black visor, on the player's visual (follows it, hides with it).
static func helmet(c: Color) -> Node3D:
	var h := Node3D.new()
	h.name = "SentaiHelmet"
	part(h, sph(0.24), Vector3(0, 0, 0), c, Vector3(1.0, 1.05, 1.05))
	part(h, boxm(Vector3(0.34, 0.12, 0.12)), Vector3(0, 0.0, -0.2), Color(0.06, 0.06, 0.08))
	part(h, boxm(Vector3(0.06, 0.2, 0.08)), Vector3(0, -0.1, -0.21), Color(0.06, 0.06, 0.08))   # the T visor
	part(h, boxm(Vector3(0.05, 0.12, 0.28)), Vector3(0, 0.22, 0.0), Color(0.95, 0.95, 0.95))   # crest
	return h


static func belt() -> Node3D:
	var b := Node3D.new()
	b.name = "SentaiBelt"
	part(b, cylm(0.205, 0.205, 0.07), Vector3.ZERO, Color(0.97, 0.97, 0.97))
	part(b, boxm(Vector3(0.12, 0.09, 0.04)), Vector3(0, 0, -0.21), Color(1.0, 0.82, 0.2), Vector3.ONE, Vector3.ZERO, 0.8)
	return b


# ================================================================== effects

## A coloured explosion: a bright flash, a fireball in that colour, smoke. Pure decoration.
static func boom(parent: Node, pos: Vector3, c: Color, size := 1.0) -> void:
	for k in 3:
		var mi := MeshInstance3D.new()
		mi.mesh = sph(0.5)
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		var col: Color = [Color(1, 1, 0.9, 0.95), c, c.darkened(0.3)][k]
		m.albedo_color = col
		mi.material_override = m
		parent.add_child(mi)
		var off := Vector3(sin(k * 2.1) * 0.5, k * 0.35, cos(k * 2.1) * 0.5) * size
		mi.global_position = pos + off
		mi.scale = Vector3.ONE * 0.3 * size
		var life := 0.35 + 0.18 * k
		var tw := mi.create_tween()
		tw.set_parallel(true)
		tw.tween_property(mi, "scale", Vector3.ONE * (2.2 + k * 0.9) * size, life).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
		tw.tween_property(m, "albedo_color:a", 0.0, life).set_delay(life * 0.3)
		tw.chain().tween_callback(mi.queue_free)
	var fx := preload("res://scripts/fx.gd")
	fx.spawn(parent, "poof", pos + Vector3.UP * 0.4 * size, size * 1.2)


## A straight beam (visor beam, cannon, sneeze) that fades out.
static func beam(parent: Node, a: Vector3, b: Vector3, c: Color, width := 0.5, life := 0.35) -> void:
	var mi := MeshInstance3D.new()
	var len := a.distance_to(b)
	if len < 0.1:
		return
	mi.mesh = boxm(Vector3(width, width, len))
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_color = c
	mi.material_override = m
	parent.add_child(mi)
	mi.global_position = (a + b) * 0.5
	mi.look_at(b, Vector3.UP if absf((b - a).normalized().y) < 0.95 else Vector3.RIGHT)
	var tw := mi.create_tween()
	tw.tween_property(m, "albedo_color:a", 0.0, life)
	tw.tween_callback(mi.queue_free)


## A spark burst: a hero gets hit and goes flying (dir = the way they fly).
static func sparks(parent: Node, pos: Vector3, dir: Vector3, c: Color, size := 1.0) -> void:
	for k in 10:
		var mi := MeshInstance3D.new()
		mi.mesh = boxm(Vector3(0.06, 0.06, 0.5) * size)
		var mt := StandardMaterial3D.new()
		mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mt.albedo_color = Color(1, 1, 0.85) if k % 3 == 0 else c
		mi.material_override = mt
		parent.add_child(mi)
		mi.global_position = pos
		var v := (dir * 0.8 + Vector3(randf_range(-1, 1), randf_range(-0.2, 1.2), randf_range(-1, 1))).normalized()
		mi.look_at(pos + v, Vector3.UP if absf(v.y) < 0.95 else Vector3.RIGHT)
		var tw := mi.create_tween()
		tw.set_parallel(true)
		tw.tween_property(mi, "global_position", pos + v * randf_range(1.2, 2.4) * size, 0.3).set_ease(Tween.EASE_OUT)
		tw.tween_property(mt, "albedo_color:a", 0.0, 0.3).set_delay(0.08)
		tw.chain().tween_callback(mi.queue_free)
	var fl := MeshInstance3D.new()   # the white star at the hit
	fl.mesh = sph(0.4 * size)
	var fm := StandardMaterial3D.new()
	fm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	fm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	fm.albedo_color = Color(1, 1, 1, 0.95)
	fl.material_override = fm
	parent.add_child(fl)
	fl.global_position = pos
	var tf := fl.create_tween()
	tf.set_parallel(true)
	tf.tween_property(fl, "scale", Vector3.ONE * 2.2, 0.15)
	tf.tween_property(fm, "albedo_color:a", 0.0, 0.15)
	tf.chain().tween_callback(fl.queue_free)


## A ring of dust rolling out along the ground (giant impacts).
static func dust_ring(parent: Node, pos: Vector3, c: Color, size := 1.0) -> void:
	var mi := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.7
	tm.outer_radius = 1.0
	mi.mesh = tm
	var mt := StandardMaterial3D.new()
	mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mt.albedo_color = Color(c, 0.8)
	mi.material_override = mt
	parent.add_child(mi)
	mi.global_position = Vector3(pos.x, 0.4, pos.z)
	mi.scale = Vector3(2, 1.5, 2) * size
	var tw := mi.create_tween()
	tw.set_parallel(true)
	tw.tween_property(mi, "scale", Vector3(12, 3, 12) * size, 0.9).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	tw.tween_property(mt, "albedo_color:a", 0.0, 0.9).set_delay(0.2)
	tw.chain().tween_callback(mi.queue_free)
	var fx := preload("res://scripts/fx.gd")
	for k in 6:
		var a := TAU * k / 6.0
		fx.spawn(parent, "poof", Vector3(pos.x, 0.5, pos.z) + Vector3(cos(a), 0, sin(a)) * 3.0 * size, 1.4 * size)


## The LAUNCHER: streaks of the hero's colour shooting up from the kaiju.
static func launch_streak(parent: Node, pos: Vector3, c: Color) -> void:
	for k in 3:
		var mi := MeshInstance3D.new()
		mi.mesh = boxm(Vector3(0.18, 5.0, 0.18))
		var mt := StandardMaterial3D.new()
		mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mt.albedo_color = Color(1, 1, 1, 0.9) if k == 0 else Color(c, 0.8)
		mi.material_override = mt
		parent.add_child(mi)
		mi.global_position = pos + Vector3(sin(k * 2.1) * 0.6, 2.5, cos(k * 2.1) * 0.6)
		var tw := mi.create_tween()
		tw.set_parallel(true)
		tw.tween_property(mi, "global_position", mi.global_position + Vector3.UP * 4.0, 0.4)
		tw.tween_property(mt, "albedo_color:a", 0.0, 0.4)
		tw.chain().tween_callback(mi.queue_free)
	var fx := preload("res://scripts/fx.gd")
	fx.spawn(parent, "poof", pos, 1.4)


## A spinning ring at a hero's feet: their SPECIAL is armed.
static func aura(c: Color) -> Node3D:
	var n := Node3D.new()
	n.name = "SentaiAura"
	var mi := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.5
	tm.outer_radius = 0.62
	mi.mesh = tm
	mi.material_override = mat(c, 2.5)
	n.add_child(mi)
	for k in 3:
		part(n, boxm(Vector3(0.08, 0.5, 0.08)), Vector3(cos(k * TAU / 3.0) * 0.56, 0.25, sin(k * TAU / 3.0) * 0.56), c.lightened(0.3), Vector3.ONE, Vector3.ZERO, 2.0)
	n.visible = false
	return n


## A floating word that pops up where something happened ("COMBO!", "TRIP!").
static func pop_word(parent: Node, pos: Vector3, text: String, c: Color, size := 1.0) -> void:
	var l := Label3D.new()
	l.text = text
	l.font_size = 72
	l.pixel_size = 0.012 * size
	l.modulate = c
	l.outline_size = 18
	l.outline_modulate = Color(0.05, 0.05, 0.1)
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.no_depth_test = true
	parent.add_child(l)
	l.global_position = pos
	var tw := l.create_tween()
	tw.set_parallel(true)
	tw.tween_property(l, "global_position", pos + Vector3.UP * 1.5 * size, 0.9)
	tw.tween_property(l, "modulate:a", 0.0, 0.9).set_delay(0.4)
	tw.chain().tween_callback(l.queue_free)


# ================================================================== cardboard city

static var _win_tex: Texture2D = null


## Kraft-paper texture with felt-pen windows (the same on every screen).
static func window_tex() -> Texture2D:
	if _win_tex != null:
		return _win_tex
	var im := Image.create(64, 64, false, Image.FORMAT_RGB8)
	im.fill(Color(1, 1, 1))
	for y in 64:
		for x in 64:
			var n := 0.93 + 0.07 * sin(x * 1.7 + y * 0.3) * cos(y * 2.3)
			im.set_pixel(x, y, Color(n, n, n))
	for wy in 4:
		for wx in 4:
			var lit := (wx * 7 + wy * 3) % 5 == 0
			var col := Color(1.0, 0.95, 0.6) if lit else Color(0.28, 0.32, 0.4)
			for y in range(6 + wy * 15, 15 + wy * 15):
				for x in range(5 + wx * 15, 13 + wx * 15):
					im.set_pixel(x, y, col)
	var t := ImageTexture.create_from_image(im)
	_win_tex = t
	return t


static func building_mat(c: Color) -> StandardMaterial3D:
	var k := "bld|" + c.to_html()
	if not _mats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = c
		m.albedo_texture = window_tex()
		m.roughness = 0.95
		m.uv1_triplanar = true
		m.uv1_scale = Vector3(0.28, 0.28, 0.28)
		m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
		_mats[k] = m
	return _mats[k]
