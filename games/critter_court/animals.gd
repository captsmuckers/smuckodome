extends RefCounted
## CRITTER COURT: the eight animals (plus Pete the Possum), as data: stats and a look built from primitives
## (no Kenney animal models exist). Pure data + a visual builder; the rules live in game.gd.
##
## Every look is built around the animal's body centre (the player capsule's centre while it's an animal:
## a 1.0 m capsule, so the feet are at y = -0.5). Forward is -Z. Parts tagged "wing" flap, "leg" bob,
## "tail" wag, "shell" is the snail's shell (it grows while bunkered).

const Build = preload("res://scripts/build.gd")

const KINDS := ["bee", "skunk", "chicken", "goat", "snail", "spider", "pig", "beetle"]
const PETE := 8   # index used for Pete the Possum's look

## weight: knockback taken is divided by this (and the body mass is 60 kg x weight).
## speed: top walking speed (m/s). cd: attack cooldown (s). keys: the prompt's key chips (short). line: the long
## description (docs and the design doc; not shown on screen).
const STATS := {
	"bee": {"name": "BEE", "weight": 0.6, "speed": 7.5, "cd": 1.3, "top": 0.34,
		"keys": "{slap} sting dash    hold {jump} hover",
		"line": "{slap} STING DASH (5 m dash, hard shove)   hold {jump} in the air to HOVER back to the ring"},
	"skunk": {"name": "SKUNK", "weight": 1.15, "speed": 6.5, "cd": 2.0, "top": 0.25,
		"keys": "{slap} stink cloud    {jump} hop",
		"line": "{slap} STINK CLOUD (enemies inside get DIZZY: mirrored controls)   {jump} hop"},
	"chicken": {"name": "CHICKEN", "weight": 0.75, "speed": 6.2, "cd": 1.1, "top": 0.5,
		"keys": "{slap} peck    {jump} flap",
		"line": "{slap} PECK FLURRY (4 pecks, the last one shoves)   {jump} up to 3 times in the air"},
	"goat": {"name": "GOAT", "weight": 1.6, "speed": 5.2, "cd": 2.0, "top": 0.55,
		"keys": "hold {slap} charge    {jump} hop",
		"line": "hold {slap} to wind up, let go to CHARGE (the ring-out king)   {jump} hop"},
	"snail": {"name": "SNAIL", "weight": 1.4, "speed": 3.6, "cd": 2.0, "top": 0.5,
		"keys": "hold {slap} shell",
		"line": "hold {slap} to hide in your SHELL: nothing can shove you, chargers bounce off   (no jumping)"},
	"spider": {"name": "SPIDER", "weight": 0.9, "speed": 6.0, "cd": 3.0, "top": 0.25,
		"keys": "{slap} web    hold {jump} cling",
		"line": "{slap} WEB SHOT: roots them, then yanks them to you   hold {jump} off the edge to CLING"},
	"pig": {"name": "PIG", "weight": 1.8, "speed": 5.0, "cd": 2.5, "top": 0.45,
		"keys": "{jump} + {slap} belly flop    {slap} shove",
		"line": "{jump} then {slap} in the air: BELLY FLOP shockwave   {slap} on the ground: shove"},
	"beetle": {"name": "DUNG BEETLE", "weight": 1.5, "speed": 5.0, "cd": 1.6, "top": 0.35,
		"keys": "{slap} kick ball    {jump} hop",
		"line": "{slap} KICK your dung ball (it rolls back to you and flattens everyone)   {jump} hop"},
}
const PETE_STATS := {"name": "PETE THE POSSUM", "weight": 1.4, "speed": 3.8, "cd": 2.0, "top": 0.3}

# colours
const YEL := Color(1.0, 0.82, 0.1)
const BLK := Color(0.08, 0.08, 0.09)
const WHT := Color(0.97, 0.97, 0.95)
const RED := Color(0.9, 0.12, 0.1)
const ORG := Color(1.0, 0.55, 0.1)
const GRY := Color(0.62, 0.62, 0.6)
const PINK := Color(1.0, 0.62, 0.7)
const GRN := Color(0.45, 0.75, 0.3)
const BRN := Color(0.55, 0.33, 0.15)
const WING := Color(0.85, 0.95, 1.0, 0.45)


static func stats(kind: int) -> Dictionary:
	if kind == PETE:
		return PETE_STATS
	return STATS[KINDS[clampi(kind, 0, KINDS.size() - 1)]]


static func label(kind: int) -> String:
	return str(stats(kind)["name"])


## Part list: {"s": box|sphere|cyl|cone, "z": size (box) / Vector3(r, h, r2) (cyl/cone), "r": radius (sphere),
## "o": offset, "c": colour, "rot": degrees, "k": scale, "t": tag}
static func parts(kind: int) -> Array:
	match kind:
		0:   # bee
			return [
				{"s": "sphere", "r": 0.3, "o": Vector3(0, 0.0, 0), "c": YEL, "k": Vector3(1, 1, 1.25)},
				{"s": "cyl", "z": Vector3(0.305, 0.08, 0), "o": Vector3(0, 0, 0.02), "c": BLK, "rot": Vector3(90, 0, 0), "k": Vector3(1, 1, 0.97)},
				{"s": "cyl", "z": Vector3(0.27, 0.08, 0), "o": Vector3(0, 0, 0.2), "c": BLK, "rot": Vector3(90, 0, 0)},
				{"s": "sphere", "r": 0.17, "o": Vector3(0, 0.05, -0.36), "c": BLK},
				{"s": "sphere", "r": 0.06, "o": Vector3(-0.08, 0.1, -0.49), "c": WHT},
				{"s": "sphere", "r": 0.06, "o": Vector3(0.08, 0.1, -0.49), "c": WHT},
				{"s": "cone", "z": Vector3(0.0, 0.22, 0.07), "o": Vector3(0, -0.02, 0.45), "c": BLK, "rot": Vector3(-90, 0, 0)},
				{"s": "box", "z": Vector3(0.42, 0.02, 0.26), "o": Vector3(-0.3, 0.3, 0.02), "c": WING, "t": "wing"},
				{"s": "box", "z": Vector3(0.42, 0.02, 0.26), "o": Vector3(0.3, 0.3, 0.02), "c": WING, "t": "wing"},
				{"s": "cyl", "z": Vector3(0.015, 0.2, 0), "o": Vector3(-0.07, 0.26, -0.42), "c": BLK, "rot": Vector3(-25, 0, 0)},
				{"s": "cyl", "z": Vector3(0.015, 0.2, 0), "o": Vector3(0.07, 0.26, -0.42), "c": BLK, "rot": Vector3(-25, 0, 0)},
			]
		1:   # skunk
			return [
				{"s": "box", "z": Vector3(0.5, 0.38, 0.75), "o": Vector3(0, -0.15, 0), "c": BLK},
				{"s": "box", "z": Vector3(0.14, 0.04, 0.76), "o": Vector3(0, 0.05, 0), "c": WHT},
				{"s": "sphere", "r": 0.2, "o": Vector3(0, -0.05, -0.45), "c": BLK},
				{"s": "box", "z": Vector3(0.06, 0.2, 0.05), "o": Vector3(0, 0.0, -0.62), "c": WHT},
				{"s": "sphere", "r": 0.045, "o": Vector3(-0.08, 0.0, -0.62), "c": WHT},
				{"s": "sphere", "r": 0.045, "o": Vector3(0.08, 0.0, -0.62), "c": WHT},
				{"s": "sphere", "r": 0.2, "o": Vector3(0, 0.0, 0.45), "c": BLK, "t": "tail"},
				{"s": "sphere", "r": 0.23, "o": Vector3(0, 0.3, 0.55), "c": BLK, "t": "tail"},
				{"s": "sphere", "r": 0.19, "o": Vector3(0, 0.58, 0.48), "c": WHT, "t": "tail"},
				{"s": "box", "z": Vector3(0.1, 0.2, 0.1), "o": Vector3(-0.17, -0.4, -0.25), "c": BLK, "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.2, 0.1), "o": Vector3(0.17, -0.4, -0.25), "c": BLK, "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.2, 0.1), "o": Vector3(-0.17, -0.4, 0.25), "c": BLK, "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.2, 0.1), "o": Vector3(0.17, -0.4, 0.25), "c": BLK, "t": "leg"},
			]
		2:   # chicken
			return [
				{"s": "sphere", "r": 0.32, "o": Vector3(0, -0.1, 0.03), "c": WHT, "k": Vector3(1, 1, 1.15)},
				{"s": "sphere", "r": 0.19, "o": Vector3(0, 0.28, -0.18), "c": WHT},
				{"s": "box", "z": Vector3(0.05, 0.12, 0.18), "o": Vector3(0, 0.49, -0.18), "c": RED},
				{"s": "box", "z": Vector3(0.05, 0.1, 0.06), "o": Vector3(0, 0.18, -0.36), "c": RED},
				{"s": "cone", "z": Vector3(0.0, 0.16, 0.07), "o": Vector3(0, 0.27, -0.42), "c": ORG, "rot": Vector3(-90, 0, 0)},
				{"s": "sphere", "r": 0.04, "o": Vector3(-0.1, 0.33, -0.33), "c": BLK},
				{"s": "sphere", "r": 0.04, "o": Vector3(0.1, 0.33, -0.33), "c": BLK},
				{"s": "box", "z": Vector3(0.08, 0.22, 0.32), "o": Vector3(-0.31, -0.08, 0.05), "c": Color(0.9, 0.9, 0.88), "t": "wing"},
				{"s": "box", "z": Vector3(0.08, 0.22, 0.32), "o": Vector3(0.31, -0.08, 0.05), "c": Color(0.9, 0.9, 0.88), "t": "wing"},
				{"s": "box", "z": Vector3(0.22, 0.2, 0.06), "o": Vector3(0, 0.05, 0.38), "c": WHT, "rot": Vector3(-30, 0, 0), "t": "tail"},
				{"s": "cyl", "z": Vector3(0.03, 0.22, 0), "o": Vector3(-0.1, -0.42, 0), "c": ORG, "t": "leg"},
				{"s": "cyl", "z": Vector3(0.03, 0.22, 0), "o": Vector3(0.1, -0.42, 0), "c": ORG, "t": "leg"},
			]
		3:   # goat
			return [
				{"s": "box", "z": Vector3(0.48, 0.42, 0.85), "o": Vector3(0, -0.02, 0.05), "c": GRY},
				{"s": "box", "z": Vector3(0.3, 0.32, 0.38), "o": Vector3(0, 0.25, -0.5), "c": Color(0.7, 0.7, 0.68)},
				{"s": "box", "z": Vector3(0.2, 0.14, 0.12), "o": Vector3(0, 0.17, -0.72), "c": Color(0.5, 0.5, 0.5)},
				{"s": "box", "z": Vector3(0.1, 0.18, 0.06), "o": Vector3(0, 0.03, -0.66), "c": WHT},
				{"s": "cyl", "z": Vector3(0.045, 0.34, 0), "o": Vector3(-0.1, 0.48, -0.42), "c": Color(0.85, 0.8, 0.65), "rot": Vector3(40, 0, -12)},
				{"s": "cyl", "z": Vector3(0.045, 0.34, 0), "o": Vector3(0.1, 0.48, -0.42), "c": Color(0.85, 0.8, 0.65), "rot": Vector3(40, 0, 12)},
				{"s": "box", "z": Vector3(0.12, 0.06, 0.16), "o": Vector3(-0.2, 0.33, -0.48), "c": GRY, "rot": Vector3(0, 0, 30)},
				{"s": "box", "z": Vector3(0.12, 0.06, 0.16), "o": Vector3(0.2, 0.33, -0.48), "c": GRY, "rot": Vector3(0, 0, -30)},
				{"s": "sphere", "r": 0.04, "o": Vector3(-0.1, 0.33, -0.69), "c": BLK},
				{"s": "sphere", "r": 0.04, "o": Vector3(0.1, 0.33, -0.69), "c": BLK},
				{"s": "box", "z": Vector3(0.1, 0.3, 0.1), "o": Vector3(-0.16, -0.36, -0.28), "c": Color(0.45, 0.45, 0.45), "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.3, 0.1), "o": Vector3(0.16, -0.36, -0.28), "c": Color(0.45, 0.45, 0.45), "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.3, 0.1), "o": Vector3(-0.16, -0.36, 0.35), "c": Color(0.45, 0.45, 0.45), "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.3, 0.1), "o": Vector3(0.16, -0.36, 0.35), "c": Color(0.45, 0.45, 0.45), "t": "leg"},
				{"s": "box", "z": Vector3(0.08, 0.14, 0.06), "o": Vector3(0, 0.18, 0.5), "c": GRY, "t": "tail"},
			]
		4:   # snail
			return [
				{"s": "box", "z": Vector3(0.36, 0.22, 1.0), "o": Vector3(0, -0.39, -0.05), "c": GRN},
				{"s": "sphere", "r": 0.17, "o": Vector3(0, -0.2, -0.5), "c": GRN},
				{"s": "sphere", "r": 0.42, "o": Vector3(0, 0.08, 0.15), "c": Color(0.78, 0.45, 0.2), "t": "shell"},
				{"s": "sphere", "r": 0.3, "o": Vector3(0.17, 0.12, 0.15), "c": Color(0.95, 0.75, 0.45), "t": "shell"},
				{"s": "sphere", "r": 0.17, "o": Vector3(0.33, 0.14, 0.15), "c": Color(0.7, 0.35, 0.15), "t": "shell"},
				{"s": "cyl", "z": Vector3(0.025, 0.32, 0), "o": Vector3(-0.08, 0.02, -0.55), "c": GRN, "rot": Vector3(-15, 0, -10)},
				{"s": "cyl", "z": Vector3(0.025, 0.32, 0), "o": Vector3(0.08, 0.02, -0.55), "c": GRN, "rot": Vector3(-15, 0, 10)},
				{"s": "sphere", "r": 0.06, "o": Vector3(-0.11, 0.18, -0.6), "c": WHT},
				{"s": "sphere", "r": 0.06, "o": Vector3(0.11, 0.18, -0.6), "c": WHT},
				{"s": "sphere", "r": 0.03, "o": Vector3(-0.11, 0.18, -0.65), "c": BLK},
				{"s": "sphere", "r": 0.03, "o": Vector3(0.11, 0.18, -0.65), "c": BLK},
			]
		5:   # spider
			var sp: Array = [
				{"s": "sphere", "r": 0.24, "o": Vector3(0, -0.12, -0.18), "c": BLK},
				{"s": "sphere", "r": 0.33, "o": Vector3(0, -0.02, 0.25), "c": Color(0.15, 0.1, 0.12)},
				{"s": "box", "z": Vector3(0.12, 0.02, 0.2), "o": Vector3(0, 0.3, 0.25), "c": RED},
				{"s": "sphere", "r": 0.045, "o": Vector3(-0.07, -0.02, -0.39), "c": RED},
				{"s": "sphere", "r": 0.045, "o": Vector3(0.07, -0.02, -0.39), "c": RED},
				{"s": "sphere", "r": 0.035, "o": Vector3(-0.13, -0.07, -0.36), "c": RED},
				{"s": "sphere", "r": 0.035, "o": Vector3(0.13, -0.07, -0.36), "c": RED},
			]
			for i in 4:
				for sx in [-1.0, 1.0]:
					var z := -0.3 + i * 0.16
					sp.append({"s": "box", "z": Vector3(0.62, 0.04, 0.04), "o": Vector3(sx * 0.36, -0.2, z), "c": BLK,
						"rot": Vector3(0, (i - 1.5) * -14.0 * sx, sx * -28.0), "t": "leg"})
			return sp
		6:   # pig
			return [
				{"s": "sphere", "r": 0.4, "o": Vector3(0, -0.07, 0.05), "c": PINK, "k": Vector3(1, 0.95, 1.25)},
				{"s": "sphere", "r": 0.25, "o": Vector3(0, 0.1, -0.42), "c": PINK},
				{"s": "cyl", "z": Vector3(0.1, 0.08, 0), "o": Vector3(0, 0.06, -0.66), "c": Color(0.95, 0.5, 0.6), "rot": Vector3(90, 0, 0)},
				{"s": "sphere", "r": 0.02, "o": Vector3(-0.04, 0.06, -0.71), "c": BLK},
				{"s": "sphere", "r": 0.02, "o": Vector3(0.04, 0.06, -0.71), "c": BLK},
				{"s": "sphere", "r": 0.035, "o": Vector3(-0.1, 0.2, -0.62), "c": BLK},
				{"s": "sphere", "r": 0.035, "o": Vector3(0.1, 0.2, -0.62), "c": BLK},
				{"s": "box", "z": Vector3(0.12, 0.14, 0.04), "o": Vector3(-0.15, 0.35, -0.42), "c": Color(0.95, 0.5, 0.6), "rot": Vector3(-20, 0, 25)},
				{"s": "box", "z": Vector3(0.12, 0.14, 0.04), "o": Vector3(0.15, 0.35, -0.42), "c": Color(0.95, 0.5, 0.6), "rot": Vector3(-20, 0, -25)},
				{"s": "sphere", "r": 0.06, "o": Vector3(0, 0.05, 0.55), "c": Color(0.95, 0.5, 0.6), "t": "tail"},
				{"s": "cyl", "z": Vector3(0.07, 0.18, 0), "o": Vector3(-0.17, -0.41, -0.22), "c": PINK, "t": "leg"},
				{"s": "cyl", "z": Vector3(0.07, 0.18, 0), "o": Vector3(0.17, -0.41, -0.22), "c": PINK, "t": "leg"},
				{"s": "cyl", "z": Vector3(0.07, 0.18, 0), "o": Vector3(-0.17, -0.41, 0.3), "c": PINK, "t": "leg"},
				{"s": "cyl", "z": Vector3(0.07, 0.18, 0), "o": Vector3(0.17, -0.41, 0.3), "c": PINK, "t": "leg"},
			]
		7:   # dung beetle
			var bt: Array = [
				{"s": "sphere", "r": 0.34, "o": Vector3(0, -0.12, 0.05), "c": Color(0.1, 0.22, 0.16), "k": Vector3(1, 0.7, 1.35)},
				{"s": "box", "z": Vector3(0.02, 0.05, 0.85), "o": Vector3(0, 0.12, 0.08), "c": Color(0.3, 0.5, 0.35)},
				{"s": "sphere", "r": 0.17, "o": Vector3(0, -0.12, -0.45), "c": Color(0.08, 0.12, 0.1)},
				{"s": "cone", "z": Vector3(0.0, 0.3, 0.06), "o": Vector3(0, 0.05, -0.55), "c": Color(0.15, 0.15, 0.12), "rot": Vector3(-30, 0, 0)},
				{"s": "sphere", "r": 0.035, "o": Vector3(-0.08, -0.07, -0.6), "c": WHT},
				{"s": "sphere", "r": 0.035, "o": Vector3(0.08, -0.07, -0.6), "c": WHT},
			]
			for i in 3:
				for sx in [-1.0, 1.0]:
					bt.append({"s": "box", "z": Vector3(0.4, 0.04, 0.04), "o": Vector3(sx * 0.32, -0.33, -0.2 + i * 0.25), "c": BLK,
						"rot": Vector3(0, 0, sx * -25.0), "t": "leg"})
			return bt
		_:   # Pete the Possum
			return [
				{"s": "box", "z": Vector3(0.46, 0.4, 0.85), "o": Vector3(0, -0.15, 0.05), "c": Color(0.55, 0.55, 0.58)},
				{"s": "box", "z": Vector3(0.36, 0.3, 0.32), "o": Vector3(0, -0.02, -0.5), "c": Color(0.85, 0.85, 0.85)},
				{"s": "sphere", "r": 0.07, "o": Vector3(0, -0.05, -0.7), "c": PINK},
				{"s": "box", "z": Vector3(0.1, 0.12, 0.04), "o": Vector3(-0.14, 0.17, -0.48), "c": BLK},
				{"s": "box", "z": Vector3(0.1, 0.12, 0.04), "o": Vector3(0.14, 0.17, -0.48), "c": BLK},
				{"s": "sphere", "r": 0.04, "o": Vector3(-0.09, 0.04, -0.67), "c": BLK},
				{"s": "sphere", "r": 0.04, "o": Vector3(0.09, 0.04, -0.67), "c": BLK},
				{"s": "cyl", "z": Vector3(0.04, 0.8, 0), "o": Vector3(0, -0.2, 0.8), "c": PINK, "rot": Vector3(80, 0, 0), "t": "tail"},
				{"s": "box", "z": Vector3(0.1, 0.18, 0.1), "o": Vector3(-0.15, -0.42, -0.25), "c": BLK, "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.18, 0.1), "o": Vector3(0.15, -0.42, -0.25), "c": BLK, "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.18, 0.1), "o": Vector3(-0.15, -0.42, 0.3), "c": BLK, "t": "leg"},
				{"s": "box", "z": Vector3(0.1, 0.18, 0.1), "o": Vector3(0.15, -0.42, 0.3), "c": BLK, "t": "leg"},
			]


## Shared primitive meshes per shape + size (2026-12-05 perf pass: every turn built ~20 new meshes per animal,
## a dozen animals at a round change at once; the PC run froze 605 ms around Critter Court's round 1 -> 2).
static var _meshes := {}


static func _mesh(p: Dictionary) -> Mesh:
	var sh := str(p["s"])
	var key := "%s|%s|%s" % [sh, p.get("r", 0.0), p.get("z", Vector3.ZERO)]
	if _meshes.has(key):
		return _meshes[key]
	var m: Mesh
	match sh:
		"sphere":
			var sm := SphereMesh.new()
			sm.radius = float(p["r"])
			sm.height = float(p["r"]) * 2.0
			sm.radial_segments = 12
			sm.rings = 6
			m = sm
		"cyl", "cone":
			var z: Vector3 = p["z"]
			var cm := CylinderMesh.new()
			cm.top_radius = z.x
			cm.bottom_radius = z.x if sh == "cyl" else z.z
			cm.height = z.y
			cm.radial_segments = 10
			cm.rings = 1
			m = cm
		_:
			var bm := BoxMesh.new()
			bm.size = p["z"]
			m = bm
	_meshes[key] = m
	return m


## Builds the look under `parent`. Returns {"root": Node3D, "wing": [...], "leg": [...], "tail": [...], "shell": [...]}.
static func build(parent: Node3D, kind: int, hat: Color) -> Dictionary:
	var root := Node3D.new()
	root.name = "Critter"
	parent.add_child(root)
	var out := {"root": root, "wing": [], "leg": [], "tail": [], "shell": []}
	for p in parts(kind):
		var mi := MeshInstance3D.new()
		mi.mesh = _mesh(p)
		mi.position = p.get("o", Vector3.ZERO)
		mi.rotation_degrees = p.get("rot", Vector3.ZERO)
		mi.scale = p.get("k", Vector3.ONE)
		var c: Color = p.get("c", Color.WHITE)
		mi.material_override = Build.mat(c)
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if c.a > 0.99 else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		root.add_child(mi)
		var tag := str(p.get("t", ""))
		if tag != "":
			(out[tag] as Array).append([mi, mi.position, mi.rotation])
	# the team hat sits on top of every animal
	if hat.a > 0.0:
		var top: float = float(stats(kind)["top"])
		var hm := MeshInstance3D.new()
		hm.mesh = _mesh({"s": "sphere", "r": 0.16})
		hm.scale = Vector3(1, 0.6, 1)
		hm.position = Vector3(0, top + 0.05, -0.15 if kind != 0 else -0.3)
		hm.material_override = Build.mat(hat)
		root.add_child(hm)
		var brim := MeshInstance3D.new()
		brim.mesh = _mesh({"s": "cyl", "z": Vector3(0.22, 0.025, 0)})
		brim.position = hm.position + Vector3(0, -0.03, 0)
		brim.material_override = Build.mat(hat)
		root.add_child(brim)
	return out


## The same look as a prop part list (Build.add_parts format): one simple collider first, then the look
## (no collisions). Used for Pete the Possum, who is a mode-driven prop. Cones become cylinders.
static func prop_parts(kind: int) -> Array:
	var out: Array = [{"size": Vector3(0.6, 0.7, 0.9), "color": Color(0.55, 0.55, 0.58, 0.0), "offset": Vector3(0, -0.15, 0)}]
	for p in parts(kind):
		var d := {"color": p.get("c", Color.WHITE), "offset": p.get("o", Vector3.ZERO), "rot": p.get("rot", Vector3.ZERO), "nocol": true}
		match str(p["s"]):
			"sphere":
				d["shape"] = "sphere"
				d["radius"] = float(p["r"])
			"cyl", "cone":
				var z: Vector3 = p["z"]
				d["shape"] = "cyl"
				d["radius"] = maxf(z.x, z.z) * 0.7 if str(p["s"]) == "cone" else z.x
				d["height"] = z.y
			_:
				d["size"] = p["z"]
		out.append(d)
	return out


## Per-frame wiggle: wings flap, legs bob while moving, tails wag.
static func animate(look: Dictionary, t: float, speed: float) -> void:
	var walk := clampf(speed / 4.0, 0.0, 1.0)
	var i := 0
	for w in look.get("wing", []):
		var mi: MeshInstance3D = w[0]
		if is_instance_valid(mi):
			var side := -1.0 if (w[1] as Vector3).x < 0.0 else 1.0
			mi.rotation = (w[2] as Vector3) + Vector3(0, 0, side * sin(t * 38.0) * 0.6)
	for l in look.get("leg", []):
		var mi: MeshInstance3D = l[0]
		if is_instance_valid(mi):
			mi.position = (l[1] as Vector3) + Vector3(0, absf(sin(t * 12.0 + i * 1.7)) * 0.06 * walk, 0)
		i += 1
	for tl in look.get("tail", []):
		var mi: MeshInstance3D = tl[0]
		if is_instance_valid(mi):
			mi.rotation = (tl[2] as Vector3) + Vector3(0, sin(t * 6.0) * 0.25, 0)
