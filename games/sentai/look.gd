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


## Poses the kaiju model for this frame. a: anim state {walk, swipe, breath, down, t}.
static func pose_kaiju(k: Node3D, walk: float, t: float, swipe: float, breath: float, down: float) -> void:
	var body: Node3D = k.get_node("Body")
	var stride := sin(t * 7.0) * 0.45 * walk
	body.get_node("LegL").rotation.x = stride
	body.get_node("LegR").rotation.x = -stride
	body.rotation.z = sin(t * 7.0) * 0.06 * walk        # the rubber-suit waddle
	body.position.y = absf(sin(t * 7.0)) * 0.06 * walk
	body.get_node("Tail").rotation.y = sin(t * 2.3) * 0.35
	body.get_node("ArmL").rotation.x = -swipe * 1.8 + sin(t * 3.0) * 0.1
	body.get_node("ArmR").rotation.x = -swipe * 2.2 + sin(t * 3.0 + 1.0) * 0.1
	body.get_node("ArmR").rotation.y = swipe * 0.9
	var head: Node3D = body.get_node("Head")
	head.rotation.x = -breath * 0.5 + down * 0.5
	head.get_node("Jaw").rotation.x = breath * 0.6 + swipe * 0.2
	body.rotation.x = down * 0.55
	body.position.y -= down * 0.5


# ================================================================== DAI-YARDOH (12 m tall, feet at y 0)

const SLOTS := ["head", "arm_r", "arm_l", "leg_r", "leg_l", "cannon"]


## cols: slot -> colour.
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
		part(leg, boxm(Vector3(1.3, 0.5, 1.3)), Vector3(0, -2.65, 0), steel)
		part(leg, boxm(Vector3(1.6, 2.2, 1.7)), Vector3(0, -3.9, 0), c)
		part(leg, boxm(Vector3(1.9, 0.7, 2.6)), Vector3(0, -4.85, -0.35), white)
		part(leg, boxm(Vector3(1.0, 0.8, 0.12)), Vector3(0, -1.3, -0.82), white)   # knee stripe
	part(body, boxm(Vector3(3.6, 1.2, 2.0)), Vector3(0, 5.6, 0), steel)            # hips
	part(body, boxm(Vector3(4.2, 3.0, 2.4)), Vector3(0, 7.7, 0), white)            # chest
	part(body, boxm(Vector3(3.0, 1.6, 0.3)), Vector3(0, 7.9, -1.25), Color(0.85, 0.15, 0.12))   # chest plate
	part(body, sph(0.55), Vector3(0, 7.9, -1.45), Color(1.0, 0.85, 0.2), Vector3(1, 1, 0.4), Vector3.ZERO, 1.2)   # the emblem
	for i in 5:   # five colour stripes across the belt: the squad
		part(body, boxm(Vector3(0.62, 0.45, 0.12)), Vector3(-1.3 + 0.65 * i, 6.25, -1.26), [Color(0.9, 0.1, 0.1), Color(0.1, 0.35, 0.95), Color(1.0, 0.85, 0.1), Color(0.1, 0.75, 0.25), Color(1.0, 0.45, 0.75)][i])
	for side in [-1, 1]:
		var key := "arm_l" if side < 0 else "arm_r"
		var c: Color = cols.get(key, white)
		var arm := pivot(body, Vector3(2.75 * side, 8.6, 0), "Arm%s" % ("L" if side < 0 else "R"))
		part(arm, boxm(Vector3(1.6, 1.4, 1.8)), Vector3(0.1 * side, 0.2, 0), c)   # shoulder
		part(arm, boxm(Vector3(1.1, 2.0, 1.1)), Vector3(0, -1.4, 0), c)
		var fore := pivot(arm, Vector3(0, -2.5, 0), "Fore")
		part(fore, boxm(Vector3(1.2, 1.8, 1.2)), Vector3(0, -0.8, 0), white)
		part(fore, boxm(Vector3(1.3, 1.0, 1.3)), Vector3(0, -2.1, 0), c.darkened(0.2))   # fist
	var head := pivot(body, Vector3(0, 9.3, 0), "Head")
	var hc: Color = cols.get("head", Color(0.9, 0.1, 0.1))
	part(head, boxm(Vector3(1.5, 1.4, 1.5)), Vector3(0, 0.75, 0), hc)
	part(head, boxm(Vector3(1.2, 0.4, 0.1)), Vector3(0, 0.85, -0.78), Color(0.1, 0.1, 0.12))   # visor
	part(head, boxm(Vector3(1.0, 0.12, 0.08)), Vector3(0, 0.85, -0.84), Color(0.3, 0.9, 1.0), Vector3.ONE, Vector3.ZERO, 2.0)
	for side in [-1, 1]:   # the V crest
		part(head, boxm(Vector3(0.15, 1.0, 0.15)), Vector3(0.3 * side, 1.65, -0.6), Color(1.0, 0.85, 0.2), Vector3.ONE, Vector3(0, 0, -35 * side))
	var can := pivot(body, Vector3(1.6, 9.4, 0.6), "Cannon")
	part(can, boxm(Vector3(0.8, 0.8, 1.2)), Vector3.ZERO, cols.get("cannon", steel))
	part(can, cylm(0.25, 0.3, 2.2), Vector3(0, 0.15, -1.2), cols.get("cannon", steel).darkened(0.2), Vector3.ONE, Vector3(90, 0, 0))
	var saber := pivot(body.get_node("ArmR/Fore"), Vector3(0, -2.2, 0), "Saber")
	part(saber, boxm(Vector3(0.5, 0.9, 10.0)), Vector3(0, 0, -5.1), Color(0.55, 1.0, 0.7), Vector3.ONE, Vector3.ZERO, 3.0)
	for k in 6:   # the hedge-clipper teeth
		part(saber, boxm(Vector3(0.3, 0.5, 0.4)), Vector3(0, 0.6, -1.5 - k * 1.5), Color(0.85, 0.9, 0.95), Vector3.ONE, Vector3(45, 0, 0))
	part(saber, boxm(Vector3(0.6, 0.6, 0.6)), Vector3(0, 0, 0), Color(1.0, 0.85, 0.2))
	saber.visible = false
	return root


## Poses DAI-YARDOH. walk 0..1, punch = {slot: 0..1}, lean (radians), finish 0..1 (the saber slash).
static func pose_robot(r: Node3D, walk: float, t: float, punch: Dictionary, block: Dictionary, lean: float, finish: float, assemble: float) -> void:
	var body: Node3D = r.get_node("Body")
	var stride := sin(t * 3.2) * 0.35 * walk
	body.get_node("LegL").rotation.x = stride
	body.get_node("LegR").rotation.x = -stride
	body.position.y = absf(sin(t * 3.2)) * 0.25 * walk
	body.rotation.z = lean + sin(t * 1.7) * 0.03    # it never quite stands still
	for side in ["L", "R"]:
		var arm: Node3D = body.get_node("Arm" + side)
		var p: float = punch.get("arm_" + side.to_lower(), 0.0)
		var b: float = block.get("arm_" + side.to_lower(), 0.0)
		var k := sin(clampf(p, 0.0, 1.0) * PI)
		arm.rotation.x = -k * 1.5 - b * 1.2 - 0.15
		(arm.get_node("Fore") as Node3D).rotation.x = -(1.0 - k) * 0.6 * (1.0 - b) - b * 1.4
	if finish > 0.0:   # raise the saber, then bring it down
		var arm_r: Node3D = body.get_node("ArmR")
		var up := smoothstep(0.0, 0.45, finish)
		var down := smoothstep(0.55, 0.8, finish)
		arm_r.rotation.x = -2.8 * up + 2.4 * down
		(arm_r.get_node("Fore") as Node3D).rotation.x = -0.3
	(body.get_node("ArmR/Fore/Saber") as Node3D).visible = finish > 0.0
	(body.get_node("Cannon") as Node3D).rotation.x = -0.3 * float(punch.get("cannon", 0.0))
	(body.get_node("Head") as Node3D).rotation.y = sin(t * 0.9) * 0.08
	# Assembly: the limbs fly in from far away and click on, one after another (ASSEMBLY order; the game
	# plays a fly-in whoosh as each one sets off and a CLUNK as it locks: limb_lock_at()).
	body.get_node("LegL").position = Vector3(-1.1, 5.2, 0) + Vector3(-14, -2, 6) * _limb_away(assemble, 0)
	body.get_node("LegR").position = Vector3(1.1, 5.2, 0) + Vector3(14, -2, 6) * _limb_away(assemble, 1)
	body.get_node("ArmL").position = Vector3(-2.75, 8.6, 0) + Vector3(-16, 8, 0) * _limb_away(assemble, 2)
	body.get_node("ArmR").position = Vector3(2.75, 8.6, 0) + Vector3(16, 8, 0) * _limb_away(assemble, 3)
	body.get_node("Head").position = Vector3(0, 9.3, 0) + Vector3(0, 18, 0) * _limb_away(assemble, 4)
	body.get_node("Cannon").position = Vector3(1.6, 9.4, 0.6) + Vector3(6, 14, 8) * _limb_away(assemble, 5)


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
