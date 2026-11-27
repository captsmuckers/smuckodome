extends "res://scripts/modes/mode.gd"
## Backyard hangout. Stand on a pad to vote; when everyone is on a pad the vote starts.

const PADS := [
	["moving", "MOVING\nDAY", Color(0.9, 0.5, 0.2)],
	["elevator", "ELEVATOR\nOF DOOM", Color(0.85, 0.2, 0.2)],
	["hotpotato", "HOT\nPOTATO", Color(1.0, 0.45, 0.1)],
	["derby", "CART\nDERBY", Color(0.3, 0.6, 0.95)],
]
const PAD_Z := -7.0
const PAD_HALF := 1.7
const COMING_SOON := "COMING SOON\nMower Sumo\nOffice Chair Grand Prix\nBathtub Rally\nTow Truck Tug of War\nFurniture Mechs\nTrebuchet Neighbors\nGarage Rockets\nDuct Tape Bridge\nCardboard Castle Siege\nAquarium Transfer\nInflatable Fight Club\nRagdoll Firefighters\n\nTry the vehicles! Q / Y"

var countdown := -1.0
var voted := 0
var total := 0
var _leader := -1


func _init() -> void:
	title = "LOBBY"
	spawn_center = Vector3(0, 1.3, 4)
	cam_offset = Vector3(0, 11, 11)


func _pad_x(i: int) -> float:
	return (i - (PADS.size() - 1) * 0.5) * 6.0


func build_static() -> void:
	Build.box(self, Vector3(40, 1, 40), Vector3(0, -0.5, 0), GRASS)
	for s in [-1, 1]:
		Build.box(self, Vector3(40, 1.0, 0.2), Vector3(0, 0.5, 20 * s), Color(0.95, 0.95, 0.9))
		Build.box(self, Vector3(0.2, 1.0, 40), Vector3(20 * s, 0.5, 0), Color(0.95, 0.95, 0.9))
	for i in PADS.size():
		var x := _pad_x(i)
		Build.box(self, Vector3(PAD_HALF * 2, 0.1, PAD_HALF * 2), Vector3(x, 0.05, PAD_Z), PADS[i][2])
		Build.label(self, PADS[i][1], Vector3(x, 1.6, PAD_Z), 48, PADS[i][2].lightened(0.4))
	Build.label(self, "SUBURBAN DISASTER", Vector3(0, 6.5, -14), 160, Color(1, 0.95, 0.6))
	Build.label(self, "Stand on a pad to vote for the next game", Vector3(0, 4.6, -14), 60)
	# House facade behind the yard
	Build.box(self, Vector3(16, 6, 1), Vector3(0, 3, -18.5), WALL)
	Build.box(self, Vector3(17, 0.6, 3), Vector3(0, 6.3, -18), Color(0.55, 0.2, 0.2))
	Build.box(self, Vector3(1.6, 2.6, 0.2), Vector3(0, 1.3, -17.9), DARK_WOOD)
	# Coming-soon board
	Build.box(self, Vector3(0.3, 5.5, 4.5), Vector3(14, 2.75, 2), DARK_WOOD)
	var l := Build.label(self, COMING_SOON, Vector3(13.8, 2.9, 2), 34, Color(1, 1, 0.85), false)
	l.rotation_degrees.y = -90
	# Grill and a sad kiddie pool for vibes
	Build.cyl(self, 0.5, 0.9, Vector3(-12, 0.45, 6), BLACK)
	Build.cyl(self, 1.8, 0.35, Vector3(-11, 0.17, -1), Color(0.3, 0.7, 1.0))


func server_start() -> void:
	# Joyride corner: try out the vehicles while waiting.
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-14, 0.7, 12)), {"kind": "cart"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-12, 0.7, 12)), {"kind": "chair"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-9.5, 0.7, 12)), {"kind": "mower"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-6.5, 0.8, 13)), {"kind": "tub"})
	for i in 5:
		furniture("Trash Can", {"shape": "cyl", "radius": 0.35, "height": 0.9, "color": Color(0.4, 0.45, 0.4), "mass": 6.0, "fragility": 0.0}, Vector3(-6 + i * 0.9, 0.5, 10))
	game.spawn("prop", Vector3(3, 1, 2), {"shape": "sphere", "radius": 0.45, "color": Color(1, 0.3, 0.3), "mass": 1.0, "bounce": 0.8, "fragility": 0.0})
	game.spawn("prop", Vector3(-3, 1, 2), {"shape": "sphere", "radius": 0.45, "color": Color(0.3, 0.5, 1), "mass": 1.0, "bounce": 0.8, "fragility": 0.0})
	for i in 6:
		game.spawn("prop", Vector3(8 + (i % 3) * 0.6, 0.3 + (i / 3) * 0.55, -2), {"size": Vector3(0.5, 0.5, 0.5), "color": Color(0.7, 0.55, 0.35), "mass": 5.0, "fragility": 0.0})
	for i in 3:
		game.spawn("prop", Vector3(-8 + i * 1.5, 0.4, 12), {"parts": [
			{"shape": "cyl", "radius": 0.18, "height": 0.5, "color": Color(0.2, 0.4, 0.9)},
			{"shape": "sphere", "radius": 0.16, "offset": Vector3(0, 0.35, 0), "color": Color(1, 0.85, 0.7)},
			{"shape": "cyl", "radius": 0.02, "height": 0.35, "offset": Vector3(0, 0.6, 0), "color": Color(0.9, 0.1, 0.1), "nocol": true},
		], "mass": 3.0, "fragility": 0.0})


func server_tick(dt: float) -> void:
	var counts := []
	counts.resize(PADS.size())
	counts.fill(0)
	voted = 0
	total = 0
	for p in players():
		total += 1
		for i in PADS.size():
			var pos: Vector3 = p.global_position
			if absf(pos.x - _pad_x(i)) < PAD_HALF and absf(pos.z - PAD_Z) < PAD_HALF and pos.y < 3.0:
				counts[i] += 1
				voted += 1
				break
	if total > 0 and voted == total:
		if countdown < 0:
			countdown = 5.0
		countdown -= dt
		var best := 0
		for i in PADS.size():
			if counts[i] > counts[best]:
				best = i
		_leader = best
		if countdown <= 0:
			countdown = -1.0
			game.request_mode(PADS[best][0])
	else:
		countdown = -1.0
		_leader = -1


func is_over() -> bool:
	return false


func hud() -> Dictionary:
	var center := ""
	if countdown >= 0 and _leader >= 0:
		center = "%s in %d" % [PADS[_leader][1].replace("\n", " "), ceili(countdown)]
	return {
		"title": "LOBBY",
		"timer": -1.0,
		"lines": ["Stand on a pad to vote", "%d / %d voted" % [voted, total]],
		"center": center,
	}
