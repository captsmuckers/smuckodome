extends "res://scripts/modes/mode.gd"
## Carry a sleeping grandma (in her recliner) across a busy street to bingo night.
## Jostle her too much and she wakes up swinging.

const HALL_LO := Vector3(14.0, -1.0, -5.5)
const HALL_HI := Vector3(24.0, 4.0, 5.5)
const RECLINER_POS := Vector3(-28, 0.3, 0)

var recliner_id := -1
var cars: Array = []
var car_dirs: Array = []
var annoyance := 0.0
var awake_t := 0.0
var wakeups := 0
var _slap_t := 0.0
var delivered := false


func _init() -> void:
	title = "GRANDMA EXPRESS"
	blurb = "Carry Grandma to bingo night.\nDo NOT wake her up."
	time_left = 150.0
	spawn_center = Vector3(-24, 1.3, -1.5)
	cam_offset = Vector3(0, 13, 11)


func build_static() -> void:
	Build.box(self, Vector3(80, 1, 30), Vector3(0, -0.5, 0), GRASS)
	Build.box(self, Vector3(12, 1, 100), Vector3(0, -0.49, 0), ASPHALT)
	for z in range(-48, 49, 4):
		Build.box(self, Vector3(0.15, 0.02, 2), Vector3(0, 0.02, z), Color(1, 0.9, 0.3), Vector3.ZERO, false)
	for s in [-1, 1]:
		Build.box(self, Vector3(0.4, 0.15, 30), Vector3(6.2 * s, 0.075, 0), Color(0.75, 0.75, 0.72))
		Build.box(self, Vector3(34, 1.0, 0.2), Vector3(-23, 0.5, 14.5 * s), Color(0.95, 0.95, 0.9))
		Build.box(self, Vector3(34, 1.0, 0.2), Vector3(23, 0.5, 14.5 * s), Color(0.95, 0.95, 0.9))
	# Grandma's house
	Build.box(self, Vector3(12, 0.02, 12), Vector3(-26, 0.01, 0), Color(0.6, 0.45, 0.35), Vector3.ZERO, false)
	Build.wall(self, -32, -6, -32, 6, 0, 2.2, WALL)
	Build.wall(self, -32, -6, -20, -6, 0, 2.2, WALL)
	Build.wall(self, -32, 6, -20, 6, 0, 2.2, WALL_SEE)
	Build.wall(self, -20, -6, -20, -1.3, 0, 2.2, WALL)
	Build.wall(self, -20, 1.3, -20, 6, 0, 2.2, WALL)
	Build.label(self, "GRANDMA'S HOUSE", Vector3(-26, 3.4, 0), 64)
	# Yard hedges: a little slalom
	Build.box(self, Vector3(1.0, 1.2, 6.0), Vector3(-15, 0.6, -3.5), Color(0.15, 0.4, 0.15))
	Build.box(self, Vector3(1.0, 1.2, 6.0), Vector3(-11, 0.6, 3.5), Color(0.15, 0.4, 0.15))
	# Bingo hall
	Build.box(self, Vector3(16, 0.02, 14), Vector3(17, 0.01, 0), Color(0.55, 0.15, 0.2), Vector3.ZERO, false)
	Build.wall(self, 9, -7, 9, -1.3, 0, 2.6, WALL_SEE)
	Build.wall(self, 9, 1.3, 9, 7, 0, 2.6, WALL_SEE)
	Build.wall(self, 25, -7, 25, 7, 0, 2.6, WALL)
	Build.wall(self, 9, -7, 25, -7, 0, 2.6, WALL)
	Build.wall(self, 9, 7, 25, 7, 0, 2.6, WALL_SEE)
	Build.label(self, "BINGO NIGHT", Vector3(17, 4.2, 0), 96, Color(1, 0.9, 0.3))
	Build.box(self, Vector3(10, 0.02, 11), Vector3(19, 0.03, 0), Color(0.9, 0.75, 0.2), Vector3.ZERO, false)
	Build.label(self, "GRANDMA GOES HERE", Vector3(19, 1.6, 0), 40)
	for i in 3:
		Build.box(self, Vector3(1.2, 0.8, 3.0), Vector3(22.5, 0.4, -4 + i * 4), WOOD)


func server_start() -> void:
	var lav := Color(0.65, 0.55, 0.85)
	var skin := Color(1.0, 0.82, 0.7)
	var chair := Color(0.45, 0.3, 0.25)
	var r = game.spawn("prop", RECLINER_POS + Vector3(0, 0.26, 0), {"parts": [
		{"size": Vector3(1.0, 0.5, 1.0), "color": chair},
		{"size": Vector3(1.0, 1.0, 0.25), "offset": Vector3(0, 0.6, 0.45), "color": chair.darkened(0.1)},
		{"size": Vector3(0.18, 0.3, 1.0), "offset": Vector3(-0.5, 0.35, 0), "color": chair.darkened(0.15)},
		{"size": Vector3(0.18, 0.3, 1.0), "offset": Vector3(0.5, 0.35, 0), "color": chair.darkened(0.15)},
		{"shape": "cyl", "radius": 0.26, "height": 0.6, "offset": Vector3(0, 0.55, 0.1), "color": lav, "nocol": true},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 1.02, 0.08), "color": skin, "nocol": true},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 1.1, 0.16), "color": Color(0.85, 0.85, 0.88), "nocol": true},
	], "mass": 75.0, "fragility": 0.0, "friction": 0.5, "label_h": 1.5,
		"status": ["Grandma\nzzz", "GRANDMA\n!!! AWAKE !!!"]})
	recliner_id = r.eid
	var colors := [Color(0.85, 0.15, 0.15), Color(0.2, 0.4, 0.9), Color(0.95, 0.75, 0.1), Color(0.2, 0.7, 0.3)]
	for i in 4:
		var lane := -2.6 if i % 2 == 0 else 2.6
		var dir := 1.0 if i % 2 == 0 else -1.0
		var z := -45.0 + i * 22.0
		cars.append(game.spawn("kinematic", Transform3D(Basis(Vector3.UP, 0.0 if dir > 0 else PI), Vector3(lane, 0.55, z)), {"parts": [
			{"size": Vector3(2.0, 0.9, 4.0), "color": colors[i]},
			{"size": Vector3(1.8, 0.7, 2.0), "offset": Vector3(0, 0.8, 0.2), "color": Color(0.6, 0.8, 0.95)},
		]}))
		car_dirs.append(dir * (9.0 + i * 1.5))
	for i in 6:
		game.spawn("prop", Vector3(-17 + (i % 3) * 3.0, 0.4, -5 + (i / 3) * 10.0), {"parts": [
			{"shape": "cyl", "radius": 0.18, "height": 0.5, "color": Color(0.2, 0.4, 0.9)},
			{"shape": "sphere", "radius": 0.16, "offset": Vector3(0, 0.35, 0), "color": Color(1, 0.85, 0.7)},
			{"shape": "cyl", "radius": 0.02, "height": 0.35, "offset": Vector3(0, 0.6, 0), "color": Color(0.9, 0.1, 0.1), "nocol": true},
		], "mass": 3.0, "fragility": 0.0})


func _recliner():
	var r = game.entities.get(recliner_id)
	if r == null or not is_instance_valid(r):
		return null
	return r


func on_prop_jolt(prop, dv: float) -> void:
	if prop.eid == recliner_id and awake_t <= 0.0:
		annoyance += (dv - 1.2) * 16.0


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	for i in cars.size():
		var c = cars[i]
		var p: Vector3 = c.global_position
		p.z += car_dirs[i] * dt
		if p.z > 48.0:
			p.z = -48.0
		elif p.z < -48.0:
			p.z = 48.0
		c.global_position = p
	var r = _recliner()
	if r == null:
		return
	if awake_t > 0.0:
		awake_t -= dt
		_slap_t -= dt
		if _slap_t <= 0.0:
			_slap_t = 0.7
			r.apply_central_impulse(Vector3.UP * 2.5 * r.mass)
			for p in players():
				var to: Vector3 = p.global_position - r.global_position
				if to.length() < 3.0:
					to.y = 0.0
					p.apply_central_impulse((to.normalized() * 6.0 + Vector3.UP * 3.0) * p.mass)
					p.knock(1.4)
		if awake_t <= 0.0:
			r.state = 0
			annoyance = 0.0
			game.announce("Grandma fell back asleep.")
	else:
		annoyance = maxf(0.0, annoyance - 7.0 * dt)
		if annoyance >= 100.0:
			awake_t = 6.0
			_slap_t = 0.0
			wakeups += 1
			r.state = 1
			game.announce("GRANDMA IS AWAKE AND FURIOUS", true)
	if in_box(r.global_position, HALL_LO, HALL_HI):
		delivered = true


func on_prop_fell(prop) -> void:
	if prop.eid == recliner_id:
		reset_prop(prop, RECLINER_POS + Vector3(0, 1, 0))
		game.announce("Grandma has been returned to her house. She is unimpressed.")
	else:
		super.on_prop_fell(prop)


func is_over() -> bool:
	return delivered or time_left == 0.0


func hud() -> Dictionary:
	var bars := int(clampf(annoyance, 0, 100) / 10.0)
	var meter := "AWAKE!" if awake_t > 0 else "[" + "#".repeat(bars) + "-".repeat(10 - bars) + "]"
	return {"title": title, "timer": time_left, "lines": ["Grumpiness: " + meter, "Times woken: %d" % wakeups]}


func results_text() -> String:
	var lines: Array = []
	if delivered:
		var score := maxi(100, 3000 - wakeups * 500 + int(time_left * 10.0))
		lines = ["GRANDMA MADE IT TO BINGO!", "", "Times woken: %d" % wakeups, "Tip from Grandma: $%d" % score]
		if wakeups == 0:
			lines.append("She never even knew. Legendary.")
		elif wakeups < 3:
			lines.append("She has some notes.")
		else:
			lines.append("She is writing you out of the will.")
	else:
		lines = ["BINGO STARTED WITHOUT GRANDMA.", "", "Times woken: %d" % wakeups, "She will be telling the whole family."]
	return "\n".join(PackedStringArray(lines))
