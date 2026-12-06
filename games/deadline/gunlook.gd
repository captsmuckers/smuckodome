extends RefCounted
## DEADLINE: the look of every weapon (client). Real gun models (CC0, models/weapons/, see models/CREDITS.txt:
## Quaternius, CreativeTrio and Pichuliru on poly.pizza) at about real size, centred on the origin, barrel
## along -z; a few with no CC0 model (minigun, flamethrower, chainsaw, beeper decoy) are built from parts.
## Used for the gun in your hands (game.gd _held_guns), the Black Budget crate's cycling roll, THE
## AUGMENTOR's tray and the wall buys. An upgrade glows gold.

const Build = preload("res://scripts/build.gd")
const Models = preload("res://scripts/models.gd")

const GUNMETAL := Color(0.16, 0.17, 0.19)
const STEEL := Color(0.55, 0.57, 0.6)
const OLIVE := Color(0.28, 0.31, 0.2)
const RED := Color(0.7, 0.08, 0.06)
const GOLD := Color(1.0, 0.8, 0.2)

## weapon -> [model (models/<it>.glb), length in metres (its longest side), rotation (degrees) that turns the
## model's barrel to -z]. The Quaternius guns lie along x (barrel +x unless the yaw says otherwise).
const LOOK := {
	"P9 PISTOL": ["weapons/pistol", 0.24, Vector3(0, 90, 0)],
	"KR-45 SMG": ["weapons/smg", 0.6, Vector3(0, 90, 0)],
	"BR-3 BURST": ["weapons/burst", 0.85, Vector3(0, 90, 0)],
	"12G PUMP": ["weapons/shotgun", 0.95, Vector3(0, -90, 0)],
	"AR-7 RIFLE": ["weapons/rifle", 0.9, Vector3(0, 90, 0)],
	"DMR-14 MARKSMAN": ["weapons/sniper", 1.15, Vector3(0, 90, 0)],
	"MK-40 LMG": ["weapons/rifle-b", 1.0, Vector3(0, 90, 0)],
	".50 HAND CANNON": ["weapons/revolver", 0.34, Vector3(0, 90, 0)],
	"ROCKET LAUNCHER": ["weapons/bazooka", 1.1, Vector3(0, 0, 0)],
	"FLARE GUN": ["weapons/flare-gun", 0.26, Vector3(0, 90, 0)],
	"SONIC CANNON": ["weapons/scifi-launcher", 0.75, Vector3(0, 90, 0)],
	"THE MELTDOWN": ["weapons/ray-gun", 0.42, Vector3(0, 0, 0)],
	"RIPSAW DISC": ["weapons/saw-blade", 0.42, Vector3(90, 0, 0)],
	"MACHETE": ["weapons/machete", 0.62, Vector3(0, 0, 90)],
	"FRAG GRENADES": ["weapons/frag", 0.13, Vector3.ZERO],
	"DUD GRENADE": ["weapons/hand-grenade", 0.14, Vector3.ZERO],
}


## A new Node3D holding the model of `wname` (an upgrade glows gold).
static func make(wname: String, up := false) -> Node3D:
	var n := Node3D.new()
	n.name = "Gun"
	var lk: Array = LOOK.get(wname, [])
	if lk.is_empty() or _model(n, str(lk[0]), float(lk[1]), lk[2]) == null:
		_parts(n, wname)
	if wname == "MK-40 LMG":   # the rifle body with a box magazine and a bipod
		_b(n, Vector3(0.1, 0.12, 0.14), Vector3(0.03, -0.07, -0.02), OLIVE)
		for s in [-1.0, 1.0]:
			_c(n, 0.008, 0.2, Vector3(s * 0.04, -0.1, -0.38), GUNMETAL, Vector3(0, 0, s * 18.0))
	if wname == "THE MELTDOWN":   # a glowing green cell on the prototype
		var cell := _c(n, 0.03, 0.08, Vector3(0, 0.05, 0.05), Color(0.4, 1.0, 0.3))
		_glow(cell, Color(0.4, 1.0, 0.3), 2.0)
	if up:
		var m := StandardMaterial3D.new()
		m.albedo_color = Color(GOLD, 0.35)
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.emission_enabled = true
		m.emission = GOLD
		m.emission_energy_multiplier = 0.9
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		for mi in n.find_children("*", "MeshInstance3D", true, false):
			(mi as MeshInstance3D).material_overlay = m
	return n


## A glb model, turned so its barrel runs along -z, scaled so its longest side is `length`, centred.
static func _model(n: Node3D, path: String, length: float, rot: Vector3) -> Node3D:
	var m := Models.spawn(path)
	if m == null:
		return null
	var piv := Node3D.new()
	n.add_child(piv)
	piv.add_child(m)
	m.rotation_degrees = rot
	var b := Models.bounds(piv)
	var s := length / maxf(0.001, maxf(b.size.x, maxf(b.size.y, b.size.z)))
	piv.scale = Vector3.ONE * s
	piv.position = -b.get_center() * s
	for mi in m.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return piv


## The weapons with no CC0 model, from parts (about real size, barrel -z).
static func _parts(n: Node3D, wname: String) -> void:
	match wname:
		"MINIGUN":
			for k in 6:
				var a := k * TAU / 6.0
				_c(n, 0.014, 0.75, Vector3(cos(a) * 0.04, sin(a) * 0.04, -0.12), GUNMETAL, Vector3(90, 0, 0))
			_c(n, 0.07, 0.06, Vector3(0, 0, -0.46), STEEL, Vector3(90, 0, 0))
			_c(n, 0.075, 0.3, Vector3(0, 0, 0.3), GUNMETAL, Vector3(90, 0, 0))
			_b(n, Vector3(0.16, 0.16, 0.2), Vector3(0.12, -0.06, 0.28), OLIVE)   # the ammo box
			_b(n, Vector3(0.04, 0.14, 0.04), Vector3(0, 0.12, 0.25), GUNMETAL)   # the carry handle
		"FLAMETHROWER":
			_c(n, 0.03, 0.6, Vector3(0, 0, -0.15), STEEL, Vector3(90, 0, 0))
			_c(n, 0.045, 0.12, Vector3(0, 0, -0.45), GUNMETAL, Vector3(90, 0, 0))
			_c(n, 0.09, 0.32, Vector3(0, -0.08, 0.12), RED, Vector3(90, 0, 0))   # the fuel tank
			_b(n, Vector3(0.04, 0.12, 0.05), Vector3(0, -0.08, -0.1), GUNMETAL, Vector3(-15, 0, 0))
			var pilot := _c(n, 0.012, 0.03, Vector3(0, -0.03, -0.53), Color(0.4, 0.7, 1.0), Vector3(90, 0, 0))
			_glow(pilot, Color(0.4, 0.7, 1.0), 3.0)
		"CHAINSAW":
			_b(n, Vector3(0.16, 0.2, 0.34), Vector3(0, 0, 0.18), Color(0.85, 0.45, 0.08))   # the motor
			_b(n, Vector3(0.03, 0.09, 0.55), Vector3(0, -0.02, -0.25), STEEL)               # the bar
			_b(n, Vector3(0.035, 0.11, 0.57), Vector3(0, -0.02, -0.25), GUNMETAL)           # the chain
			_c(n, 0.015, 0.16, Vector3(0, 0.13, 0.1), GUNMETAL, Vector3(0, 0, 90))          # the handle
		"BEEPER DECOY":
			_c(n, 0.035, 0.22, Vector3.ZERO, Color(0.35, 0.36, 0.38), Vector3(90, 0, 0))   # a pipe bomb
			for z in [-0.11, 0.11]:
				_c(n, 0.042, 0.03, Vector3(0, 0, z), GUNMETAL, Vector3(90, 0, 0))
			_b(n, Vector3(0.05, 0.03, 0.08), Vector3(0, 0.045, 0), Color(0.1, 0.3, 0.12))
			var led := _c(n, 0.008, 0.01, Vector3(0, 0.065, 0.02), Color(1, 0.1, 0.05))
			_glow(led, Color(1, 0.1, 0.05), 4.0)
			_c(n, 0.003, 0.12, Vector3(0.02, 0.05, -0.04), RED, Vector3(0, 0, 60))   # the wires
		_:
			_b(n, Vector3(0.05, 0.1, 0.4), Vector3.ZERO, GUNMETAL)
			_b(n, Vector3(0.04, 0.12, 0.06), Vector3(0, -0.1, 0.12), GUNMETAL, Vector3(-15, 0, 0))


static func _glow(node: Node3D, col: Color, e: float) -> void:
	for mi in node.find_children("*", "MeshInstance3D", true, true) + ([node] if node is MeshInstance3D else []):
		var m := StandardMaterial3D.new()
		m.albedo_color = col
		m.emission_enabled = true
		m.emission = col
		m.emission_energy_multiplier = e
		(mi as MeshInstance3D).material_override = m


static func _b(n: Node3D, size: Vector3, pos: Vector3, col: Color, rot := Vector3.ZERO) -> Node3D:
	return Build.box(n, size, pos, col, rot, false)


static func _c(n: Node3D, r: float, h: float, pos: Vector3, col: Color, rot := Vector3.ZERO) -> Node3D:
	return Build.cyl(n, r, h, pos, col, rot, false)
