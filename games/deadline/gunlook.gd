extends RefCounted
## DEADLINE: small look-only models of every weapon (client). The Secret Santa box cycles them while it
## rolls (CoD's mystery box), and THE BIG COPIER's tray shows your COPY glowing. Built from primitives
## (there are no Kenney office weapons), about 0.5 m long, centred on the origin, barrel along -z.

const Build = preload("res://scripts/build.gd")
const Models = preload("res://scripts/models.gd")

const ORANGE := Color(0.95, 0.5, 0.12)
const DARK := Color(0.18, 0.19, 0.22)
const STEEL := Color(0.7, 0.72, 0.76)
const BEIGE := Color(0.86, 0.82, 0.7)
const GOLD := Color(1.0, 0.8, 0.2)


## A new Node3D holding the model of `wname` (a COPY gets a gold trim).
static func make(wname: String, up := false) -> Node3D:
	var n := Node3D.new()
	n.name = "Gun"
	match wname:
		"STAPLER":
			_b(n, Vector3(0.12, 0.06, 0.4), Vector3(0, 0, 0), DARK)
			_b(n, Vector3(0.1, 0.06, 0.36), Vector3(0, 0.07, 0.02), Color(0.75, 0.1, 0.1), Vector3(-6, 0, 0))
		"STAPLE GUN":
			_b(n, Vector3(0.12, 0.14, 0.42), Vector3(0, 0.05, 0), ORANGE)
			_b(n, Vector3(0.1, 0.22, 0.1), Vector3(0, -0.12, 0.12), DARK, Vector3(-15, 0, 0))
			_b(n, Vector3(0.08, 0.04, 0.12), Vector3(0, -0.01, -0.24), STEEL)
		"FIRE EXTINGUISHER":
			_c(n, 0.09, 0.42, Vector3(0, 0, 0), Color(0.85, 0.1, 0.1))
			_b(n, Vector3(0.05, 0.05, 0.22), Vector3(0, 0.22, -0.08), DARK)
			_c(n, 0.03, 0.1, Vector3(0, 0.26, 0.05), DARK)
		"TONER GRENADES":
			_b(n, Vector3(0.12, 0.12, 0.38), Vector3.ZERO, DARK)
			_b(n, Vector3(0.13, 0.02, 0.1), Vector3(0, 0.07, -0.1), ORANGE)
		"GOLF CLUB":
			_c(n, 0.015, 0.9, Vector3(0, 0.1, 0), STEEL)
			_b(n, Vector3(0.06, 0.08, 0.14), Vector3(0, -0.36, -0.05), DARK)
			_c(n, 0.025, 0.22, Vector3(0, 0.46, 0), DARK)
		"HOLE PUNCH":
			_b(n, Vector3(0.3, 0.07, 0.16), Vector3.ZERO, STEEL)
			_b(n, Vector3(0.28, 0.04, 0.12), Vector3(0, 0.08, 0.01), DARK, Vector3(-8, 0, 0))
			for x in [-0.07, 0.07]:
				_c(n, 0.025, 0.06, Vector3(x, 0.05, -0.04), DARK)
		"T-SHIRT CANNON":
			_c(n, 0.08, 0.55, Vector3.ZERO, Color(0.2, 0.4, 0.85), Vector3(90, 0, 0))
			_c(n, 0.07, 0.1, Vector3(0, 0, -0.27), Color(0.95, 0.95, 0.95), Vector3(90, 0, 0))
			_b(n, Vector3(0.08, 0.2, 0.08), Vector3(0, -0.14, 0.1), DARK)
		"FAX MACHINE":
			_b(n, Vector3(0.36, 0.14, 0.3), Vector3.ZERO, BEIGE)
			_b(n, Vector3(0.26, 0.004, 0.2), Vector3(0, 0.08, 0.12), Color(1, 1, 1), Vector3(25, 0, 0))
			_b(n, Vector3(0.08, 0.03, 0.08), Vector3(0.11, 0.085, -0.06), DARK)
		"BIRTHDAY CAKE":
			if Models.place(n, "food/cake-birthday", Vector3(0, -0.1, 0), Vector3(0.32, 0, 0)) == null:
				_c(n, 0.15, 0.14, Vector3.ZERO, Color(1.0, 0.75, 0.85))
		"SPEAKERPHONE":
			_c(n, 0.17, 0.05, Vector3.ZERO, DARK)
			_c(n, 0.05, 0.02, Vector3(0, 0.03, 0), Color(0.3, 0.9, 0.4))
		"LASER POINTER":
			_c(n, 0.018, 0.3, Vector3.ZERO, STEEL, Vector3(90, 0, 0))
			_c(n, 0.012, 0.02, Vector3(0, 0, -0.16), Color(1, 0.1, 0.1), Vector3(90, 0, 0))
		"PAPER SHREDDER":
			_b(n, Vector3(0.32, 0.26, 0.2), Vector3.ZERO, DARK)
			_b(n, Vector3(0.24, 0.01, 0.03), Vector3(0, 0.13, 0), Color(0.05, 0.05, 0.05))
			_b(n, Vector3(0.2, 0.002, 0.14), Vector3(0, 0.2, 0.02), Color(1, 1, 1), Vector3(70, 0, 0))
		"COFFEE CANNON":
			_c(n, 0.09, 0.45, Vector3.ZERO, Color(0.4, 0.25, 0.15), Vector3(90, 0, 0))
			_c(n, 0.08, 0.12, Vector3(0, 0.12, 0.08), Color(0.95, 0.95, 0.92))
		"PARTICIPATION TROPHY":
			_c(n, 0.07, 0.04, Vector3(0, -0.12, 0), DARK)
			_c(n, 0.015, 0.12, Vector3(0, -0.04, 0), GOLD)
			_c(n, 0.07, 0.1, Vector3(0, 0.06, 0), GOLD)
		"RUBBER BAND GATLING":
			for k in 6:
				var a := k * TAU / 6.0
				_c(n, 0.025, 0.5, Vector3(cos(a) * 0.06, sin(a) * 0.06, 0), Color(0.85, 0.75, 0.55), Vector3(90, 0, 0))
			_c(n, 0.1, 0.06, Vector3(0, 0, 0.2), Color(0.85, 0.2, 0.2), Vector3(90, 0, 0))
			_b(n, Vector3(0.06, 0.16, 0.06), Vector3(0, -0.12, 0.12), DARK)
		"LABEL MAKER":
			_b(n, Vector3(0.13, 0.12, 0.36), Vector3(0, 0, 0.02), Color(0.95, 0.8, 0.15))
			_b(n, Vector3(0.1, 0.02, 0.12), Vector3(0, 0.07, 0.06), DARK)
			_b(n, Vector3(0.05, 0.03, 0.16), Vector3(0, 0.0, -0.24), Color(0.95, 0.95, 0.95))
			_b(n, Vector3(0.08, 0.2, 0.08), Vector3(0, -0.13, 0.12), DARK, Vector3(-15, 0, 0))
		_:
			_b(n, Vector3(0.12, 0.12, 0.4), Vector3.ZERO, DARK)
	if up:
		for c in n.get_children():
			for mi in c.find_children("*", "MeshInstance3D", true, false):
				var m := StandardMaterial3D.new()
				var base: Color = (mi.material_override as StandardMaterial3D).albedo_color if mi.material_override is StandardMaterial3D else Color.WHITE
				m.albedo_color = base.lerp(GOLD, 0.35)
				m.emission_enabled = true
				m.emission = GOLD
				m.emission_energy_multiplier = 0.6
				mi.material_override = m
	return n


static func _b(n: Node3D, size: Vector3, pos: Vector3, col: Color, rot := Vector3.ZERO) -> Node3D:
	return Build.box(n, size, pos, col, rot, false)


static func _c(n: Node3D, r: float, h: float, pos: Vector3, col: Color, rot := Vector3.ZERO) -> Node3D:
	return Build.cyl(n, r, h, pos, col, rot, false)
