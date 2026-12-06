extends "res://scripts/modes/kart/kit.gd"
## JUNGLE RUINS: a stone causeway through the rainforest. Up the avenue of idols (a stone block slides out of the
## wall and back), round the great stepped pyramid, down the far side past the fallen heads, back through the
## S-bends among the broken pillars. Shortcut: across the sunken COURTYARD (old flagstones) instead of the S-bends.

const PYRAMID := Vector2(74, -60)
const COURT := Rect2(Vector2(38, -16), Vector2(26, 30))
const STONE_ROAD := Color(0.62, 0.58, 0.48)
const MOSS := Color(0.36, 0.48, 0.3)
const RUIN := Color(0.58, 0.56, 0.5)


func define() -> void:
	id = "jungle"
	title = "JUNGLE RUINS"
	blurb = "Jungle Ruins: round the pyramid, mind the sliding stone."
	W = 11.0
	wp = [Vector2(0, 0), Vector2(0, -40), Vector2(0, -72), Vector2(8, -92), Vector2(26, -104), Vector2(60, -106),
		Vector2(92, -104), Vector2(110, -92), Vector2(118, -70), Vector2(118, -40), Vector2(112, -16), Vector2(96, -4),
		Vector2(76, -8), Vector2(60, -22), Vector2(44, -28), Vector2(32, -20), Vector2(28, -2), Vector2(32, 18),
		Vector2(40, 36), Vector2(32, 56), Vector2(14, 64), Vector2(0, 50), Vector2(0, 26)]
	# 0 finish, 3 first corner, 6 behind the pyramid, 9 far side, 12 the heads, 16 S-bends, 19 last bend
	cps = [0, 3, 6, 9, 12, 17, 19]   # (none inside the courtyard shortcut: 13 -> 17)
	shortcuts = [{"name": "courtyard", "pts": [Vector2(57, -19), Vector2(48, -6), Vector2(38, 8), Vector2(33, 16)], "w": 6.0,
		"from": 13, "to": 17, "speed": 0.92, "bot": 0.35, "respawn": 0}]
	pads = [pad_at(1, 0.5), pad_at(5, 0.4), pad_at(8, 0.5)]
	box_rows = [[4, 5, 0.45], [9, 10, 0.5], [12, 13, 0.4], [17, 18, 0.55]]
	row_cands = [[4, 5, 0.45, 0], [9, 10, 0.5, 0], [12, 13, 0.4, -1], [17, 18, 0.55, 0], [2, 3, 0.4, 0], [6, 7, 0.5, 0],
		[19, 20, 0.5, 0], [10, 11, 0.5, 0]]
	curb_props = [[1, 0.3, 1.0], [5, 0.7, -1.0], [9, 0.25, 1.0], [11, 0.5, -1.0], [18, 0.3, 1.0], [20, 0.5, -1.0]]
	add_crosser("", Vector3(9.0, 3.0, 3.0), Vector2(-16.5, -28), Vector2(-5.5, -28), 0.0, 3.5, 2.2, "", 1.0, RUIN.darkened(0.1))
	no_scenery = [COURT, Rect2(Vector2(-23, -33), Vector2(17, 10))]
	ground_c = Color(0.22, 0.42, 0.18)
	look = {"top": Color(0.35, 0.55, 0.6), "horizon": Color(0.7, 0.8, 0.62), "haze": Color(0.95, 0.9, 0.6),
		"fog": Color(0.55, 0.68, 0.5), "fog_begin": 30.0, "fog_end": 180.0, "clouds": 0.6, "sun_color": Color(1.0, 0.92, 0.7)}


func build_scene() -> void:
	build_ground()
	build_flat_road(STONE_ROAD, false)
	_court()
	build_flat_path(shortcuts[0], Color(0.5, 0.48, 0.42))
	var rng := RandomNumberGenerator.new()
	rng.seed = 7101
	_pyramid()
	_idols()
	# broken pillars along the causeway, some fallen, mossy tops
	along_road(W * 0.5 + 4.2, 14.0, func(p: Vector2, _face: Vector2, f: Vector2):
		var h := rng.randf_range(1.5, 6.0)
		if rng.randf() < 0.3:
			if block(p, Vector3(1.3, 1.3, 4.0), RUIN, rad_to_deg(yaw_of(f)) + rng.randf_range(-20, 20)):
				Build.box(m, Vector3(1.35, 0.15, 4.0), w3(p, 1.35), MOSS, Vector3(0, rad_to_deg(yaw_of(f)), 0), false)
		elif block(p, Vector3(1.3, h, 1.3), RUIN):
			Build.box(m, Vector3(1.5, 0.3, 1.5), w3(p, h + 0.15), MOSS, Vector3.ZERO, false))
	# the jungle: tall trees thick round the outside, ferns everywhere
	scatter(rng, 160, 140, extent().grow(26.0))   # (thick near the road)
	scatter(rng, 120, 60)
	# the stone block's slot in the wall
	block(Vector2(-16.5, -34), Vector3(12, 5, 3), RUIN, 0.0, true)
	block(Vector2(-16.5, -22), Vector3(12, 5, 3), RUIN, 0.0, true)


## The great stepped pyramid inside the loop: solid steps, a shrine on top.
func _pyramid() -> void:
	var p := PYRAMID
	for k in 6:
		var s := 34.0 - k * 5.0
		Build.box(m, Vector3(s, 3.0, s), w3(p, 1.5 + k * 3.0), RUIN.darkened(0.04 * (k % 2)))
		Build.box(m, Vector3(s + 0.2, 0.2, s + 0.2), w3(p, 3.05 + k * 3.0), MOSS, Vector3.ZERO, false)
	Build.box(m, Vector3(6, 5, 6), w3(p, 20.5), RUIN.darkened(0.15))
	Build.box(m, Vector3(2.2, 3.0, 0.2), w3(p + Vector2(0, 3.05), 20.0), Color(0.08, 0.08, 0.06), Vector3.ZERO, false)
	# stairs up the front
	for k in 18:
		Build.box(m, Vector3(6, 0.2, 1.0), w3(p + Vector2(0, 17.5 - k * 0.83), 0.5 + k), RUIN.lightened(0.08), Vector3.ZERO, false)
	claim(p, 25.0)
	glow(Vector3(1.4, 1.4, 0.1), w3(p + Vector2(0, 3.15), 21.0), Color(0.3, 1.0, 0.6), 0.0, 1.5)


## Giant stone heads along the far side (solid) and a pair of idols by the start.
func _idols() -> void:
	for spec in [[Vector2(132, -76), -90.0], [Vector2(132, -50), -90.0], [Vector2(92, 12), 180.0], [Vector2(-14, -66), 90.0]]:
		var p: Vector2 = spec[0]
		var yaw: float = spec[1]
		if not block(p, Vector3(4, 6, 4), RUIN, yaw):
			continue
		var f := Vector2(-sin(deg_to_rad(yaw)), -cos(deg_to_rad(yaw)))   # (the face looks along local -Z)
		var r := Vector2(f.y, -f.x)
		for s: float in [-1.0, 1.0]:
			Build.box(m, Vector3(0.9, 0.5, 0.2), w3(p - f * 2.02 + r * s * 0.9, 4.2), Color(0.12, 0.12, 0.1), Vector3(0, yaw, 0), false)
		Build.box(m, Vector3(0.8, 1.6, 0.6), w3(p - f * 2.2, 3.0), RUIN.darkened(0.1), Vector3(0, yaw, 0), false)
		Build.box(m, Vector3(2.4, 0.4, 0.2), w3(p - f * 2.02, 1.6), Color(0.12, 0.12, 0.1), Vector3(0, yaw, 0), false)
		Build.box(m, Vector3(4.2, 0.4, 4.2), w3(p, 6.2), MOSS, Vector3(0, yaw, 0), false)


## The sunken courtyard: flagstones and a ring of stubby columns.
func _court() -> void:
	var c := COURT.get_center()
	Build.box(m, Vector3(COURT.size.x, 0.03, COURT.size.y), w3(c, 0.015), Color(0.5, 0.48, 0.42), Vector3.ZERO, false)
	var xfs: Array = []
	for i in 9:
		for j in 11:
			if (i + j) % 2 == 0:
				xfs.append([w3(COURT.position + Vector2(1.5 + i * 2.9, 1.4 + j * 2.7), 0.035), 0.0])
	multi_box(xfs, Vector3(2.6, 0.02, 2.4), Color(0.58, 0.55, 0.48))
