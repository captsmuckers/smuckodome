extends "res://scripts/modes/kart/kit.gd"
## PIRATE COVE: a harbour town of timber wharves round a deep bay. North along the quay past the galleon at
## anchor, round the lighthouse point, down the cliff road, over the drawbridge across the channel and back along
## the market wharf. The bay and the channel are deep (back to the last checkpoint).
## A cannon cart rolls out of the fort gate on the cliff road.

const BAY := Rect2(Vector2(22, -112), Vector2(78, 92))
const CHANNEL := Rect2(Vector2(62, -20), Vector2(12, 90))
const PLANK := Color(0.5, 0.36, 0.24)
const SAIL := Color(0.92, 0.88, 0.76)


func define() -> void:
	id = "harbour"
	title = "PIRATE COVE"
	blurb = "Pirate Cove: round the bay, over the drawbridge. The water's deep."
	W = 11.0
	wp = [Vector2(0, 0), Vector2(0, -40), Vector2(0, -90), Vector2(6, -114), Vector2(24, -128), Vector2(60, -132),
		Vector2(96, -128), Vector2(116, -114), Vector2(124, -90), Vector2(124, -56), Vector2(118, -30), Vector2(124, -6),
		Vector2(116, 30), Vector2(96, 50), Vector2(60, 50), Vector2(24, 52), Vector2(8, 48), Vector2(0, 34)]
	# 0 finish, 3 quay corner, 5 lighthouse point, 8 cliff road, 11 the fort, 13 drawbridge, 15 market wharf
	cps = [0, 3, 5, 8, 11, 13, 15]
	water = [BAY, CHANNEL]
	pads = [pad_at(1, 0.55), pad_at(4, 0.5), pad_at(8, 0.5)]
	box_rows = [[2, 3, 0.3], [6, 7, 0.4], [9, 10, 0.5], [14, 15, 0.3]]
	row_cands = [[2, 3, 0.3, 0], [6, 7, 0.4, 0], [9, 10, 0.5, 0], [14, 15, 0.3, 0], [5, 6, 0.4, 0], [11, 12, 0.5, 0],
		[12, 13, 0.5, 0], [0, 1, 0.8, 0]]
	curb_props = [[1, 0.3, -1.0], [4, 0.5, 1.0], [8, 0.4, -1.0], [10, 0.5, 1.0], [14, 0.8, -1.0], [15, 0.6, 1.0]]
	add_crosser("", Vector3(3.2, 1.6, 2.0), Vector2(136, -20), Vector2(123.0, -20), 90.0, 3.5, 2.4, "", 1.5, Color(0.25, 0.22, 0.2))
	ground_c = Color(0.42, 0.55, 0.32)
	look = {"top": Color(0.3, 0.5, 0.8), "horizon": Color(0.8, 0.82, 0.8), "haze": Color(1.0, 0.86, 0.62), "clouds": 0.55,
		"fog": Color(0.78, 0.8, 0.82), "fog_begin": 45.0, "fog_end": 260.0}


func build_scene() -> void:
	build_ground()
	build_flat_road(Color(0.45, 0.42, 0.4), false)   # (cobbles)
	# the drawbridge over the channel: timber deck and rails
	var cy := 50.0
	bridge(Vector2(CHANNEL.position.x - 2.0, cy), Vector2(CHANNEL.end.x + 2.0, cy))
	Build.box(m, Vector3(CHANNEL.size.x + 4.0, 0.06, W - 0.4), Vector3(CHANNEL.get_center().x, 0.04, cy), PLANK, Vector3.ZERO, false)
	for s: float in [-1.0, 1.0]:
		Build.box(m, Vector3(0.8, 7.0, 0.8), Vector3(CHANNEL.position.x - 3.0, 3.5, cy + s * (W * 0.5 + 2.6)), PLANK.darkened(0.3))
	Build.box(m, Vector3(0.5, 0.5, W + 3.6), Vector3(CHANNEL.position.x - 3.0, 7.0, cy), PLANK.darkened(0.3), Vector3.ZERO, false)
	var rng := RandomNumberGenerator.new()
	rng.seed = 7601
	_wharf()
	_galleon(Vector2(60, -70))
	_lighthouse(Vector2(70, -150))
	_fort(Vector2(146, -20))
	# market stalls and barrels along the outside of the road
	along_road(W * 0.5 + 6.0, 15.0, func(p: Vector2, face: Vector2, _f: Vector2):
		if BAY.grow(6.0).has_point(p) or CHANNEL.grow(6.0).has_point(p):
			return
		if rng.randf() < 0.5:
			if block(p, Vector3(3.0, 2.4, 2.4), Color(0.6, 0.45, 0.3), rad_to_deg(atan2(face.x, face.y))):
				Build.box(m, Vector3(3.4, 0.2, 2.8), w3(p, 2.6), [Color(0.85, 0.2, 0.2), Color(0.95, 0.9, 0.8), Color(0.2, 0.4, 0.75)][rng.randi() % 3],
					Vector3(10, rad_to_deg(atan2(face.x, face.y)), 0), false)
		else:
			solid_model("survival/barrel", p, Vector3(0, 1.1, 0), Vector3(0.9, 1.1, 0.9)))
	scatter(rng, 30, 30)
	board_sign(Vector2(-14, -20), Vector2(1, 0), "PIRATE COVE\nNO PARKING\nYOUR SHIP")


## Timber wharf edging round the bay: planks along the water's edge and mooring posts.
func _wharf() -> void:
	var r := BAY
	for spec in [[Vector2(r.position.x - 1.5, r.get_center().y), Vector3(3, 0.3, r.size.y)], [Vector2(r.get_center().x, r.position.y - 1.5), Vector3(r.size.x, 0.3, 3)],
			[Vector2(r.end.x + 1.5, r.get_center().y), Vector3(3, 0.3, r.size.y)]]:
		Build.box(m, spec[1], w3(spec[0], 0.05), PLANK, Vector3.ZERO, false)
	for k in 10:
		Build.cyl(m, 0.25, 1.2, Vector3(r.position.x + 0.3, 0.6, r.position.y + 6 + k * 9.0), DARK_WOOD)
		Build.cyl(m, 0.25, 1.2, Vector3(r.end.x - 0.3, 0.6, r.position.y + 6 + k * 9.0), DARK_WOOD)
	# a jetty out into the bay with small boats
	Build.box(m, Vector3(4, 0.4, 30), Vector3(r.position.x + 18, -0.2, r.end.y - 15), PLANK)
	for k in 3:
		Build.box(m, Vector3(2.0, 0.8, 5.0), Vector3(r.position.x + 22.5, -1.6, r.end.y - 8 - k * 9), Color(0.6, 0.3, 0.2), Vector3.ZERO, false)


## A galleon at anchor in the bay (visual: hull, decks, masts, sails, a black flag).
func _galleon(c: Vector2) -> void:
	Build.box(m, Vector3(9, 4.0, 30), w3(c, -1.0), Color(0.35, 0.22, 0.14), Vector3.ZERO, false)
	Build.box(m, Vector3(8.6, 2.5, 8), w3(c + Vector2(0, 12), 2.2), Color(0.38, 0.24, 0.15), Vector3.ZERO, false)
	Build.box(m, Vector3(9.2, 0.3, 30.2), w3(c, 1.05), Color(0.7, 0.6, 0.3), Vector3.ZERO, false)
	for k in 3:
		var mp := c + Vector2(0, -9 + k * 9)
		Build.cyl(m, 0.3, 18.0 - k * 2.0, w3(mp, 9.0 - k), DARK_WOOD, Vector3.ZERO, false)
		for j in 2:
			Build.box(m, Vector3(10 - j * 2.0, 4.5, 0.15), w3(mp, 7.0 + j * 5.0 - k), SAIL, Vector3.ZERO, false)
	Build.box(m, Vector3(2.4, 1.6, 0.05), w3(c + Vector2(1.2, -9), 18.5), Color(0.05, 0.05, 0.05), Vector3.ZERO, false)
	for k in 5:
		for s: float in [-1.0, 1.0]:
			Build.cyl(m, 0.25, 1.2, w3(c + Vector2(s * 4.7, -8 + k * 4.0), 0.4), Color(0.1, 0.1, 0.1), Vector3(0, 0, 90), false)


func _lighthouse(p: Vector2) -> void:
	if not block(p, Vector3(5, 3, 5), Color(0.6, 0.58, 0.55), 0.0, true):
		return
	for k in 6:
		Build.cyl(m, 2.2 - k * 0.15, 3.0, w3(p, 4.5 + k * 3.0), Color(0.95, 0.95, 0.95) if k % 2 == 0 else Color(0.85, 0.2, 0.2))
	Build.cyl(m, 1.6, 2.0, w3(p, 22.0), Color(0.3, 0.3, 0.32))
	glow(Vector3(2.2, 1.4, 2.2), w3(p, 22.0), Color(1.0, 0.95, 0.6), 45.0, 3.0)


## The fort on the cliff road: stone walls with a gate the cannon cart rolls out of.
func _fort(p: Vector2) -> void:
	var stone := Color(0.55, 0.53, 0.5)
	block(p + Vector2(4, -10), Vector3(8, 7, 14), stone, 0.0, true)
	block(p + Vector2(4, 10), Vector3(8, 7, 14), stone, 0.0, true)
	block(p + Vector2(14, 0), Vector3(6, 9, 34), stone.darkened(0.1), 0.0, true)
	for k in 6:
		Build.box(m, Vector3(1.0, 1.0, 1.0), w3(p + Vector2(0.5, -16 + k * 6.4), 7.5), stone, Vector3.ZERO, false)
	Build.box(m, Vector3(0.1, 1.5, 2.2), w3(p + Vector2(0, -10), 5.0), Color(0.05, 0.05, 0.05), Vector3.ZERO, false)
	no_scenery.append(Rect2(p + Vector2(-12, -5), Vector2(14, 10)))
