extends "res://scripts/modes/mode.gd"
## Carry a seven-thousand-dollar cake from the bakery to the altar.
## Sprinklers, a plank over a ditch, a golden retriever, and church steps.

const CAKE_VALUE := 5000
const GOAL_LO := Vector3(32.5, 1.3, -2.5)
const GOAL_HI := Vector3(38.0, 5.0, 2.5)
const TABLE_POS := Vector3(-30, 0.9, 0)

var cake_id := -1
var dog_id := -1
var sprinklers: Array = []
var _ang := 0.0
var delivered := false
var lost := false
var lost_reason := ""
var _health_at_end := 0.0


func _init() -> void:
	title = "WEDDING CAKE"
	blurb = "Deliver the cake to the altar.\nIt cost $5,000. Do not drop it."
	time_left = 150.0
	kill_y = -4.0
	spawn_center = Vector3(-27, 1.3, -1.5)
	cam_offset = Vector3(0, 12, 11)


func build_static() -> void:
	var tile := Color(0.85, 0.8, 0.75)
	Build.box(self, Vector3(140, 0.1, 80), Vector3(0, -3.4, 0), Color(0.22, 0.38, 0.2), Vector3.ZERO, false)
	# Bakery
	Build.box(self, Vector3(12, 0.5, 10), Vector3(-28, -0.25, 0), tile)
	Build.wall(self, -34, -5, -34, 5, 0, 2.2, WALL)
	Build.wall(self, -34, -5, -22, -5, 0, 2.2, WALL)
	Build.wall(self, -34, 5, -22, 5, 0, 2.2, WALL_SEE)
	Build.wall(self, -22, -5, -22, -1.1, 0, 2.2, WALL)
	Build.wall(self, -22, 1.1, -22, 5, 0, 2.2, WALL)
	Build.box(self, Vector3(1.6, 0.9, 1.2), Vector3(TABLE_POS.x, 0.45, 0), WOOD)
	Build.label(self, "BAKERY", Vector3(-28, 3.4, 0), 72, Color(1, 0.8, 0.9))
	# Garden path with sprinklers
	Build.box(self, Vector3(16, 0.5, 10), Vector3(-14, -0.25, 0), GRASS)
	Build.cyl(self, 0.15, 0.7, Vector3(-16, 0.35, 0), Color(0.3, 0.3, 0.3))
	Build.cyl(self, 0.15, 0.7, Vector3(-10, 0.35, 0), Color(0.3, 0.3, 0.3))
	# The ditch
	Build.box(self, Vector3(12, 0.1, 30), Vector3(0, -3.2, 0), Color(0.25, 0.45, 0.7), Vector3.ZERO, false)
	Build.box(self, Vector3(13, 0.2, 1.6), Vector3(0, -0.1, 0), WOOD)
	Build.label(self, "CAREFUL", Vector3(0, 1.5, 0), 60, Color(1, 0.4, 0.3))
	# Second stretch
	Build.box(self, Vector3(20, 0.5, 10), Vector3(16, -0.25, 0), GRASS)
	Build.box(self, Vector3(20, 0.02, 2.4), Vector3(16, 0.01, 0), Color(0.75, 0.7, 0.6), Vector3.ZERO, false)
	# Church steps and altar
	for i in 6:
		var hgt := 0.25 * (i + 1)
		Build.box(self, Vector3(0.7, hgt, 6), Vector3(26.35 + 0.7 * i, hgt * 0.5, 0), Color(0.8, 0.8, 0.82))
	Build.box(self, Vector3(8, 1.5, 10), Vector3(34.2, 0.75, 0), Color(0.82, 0.82, 0.85))
	for z in [-2.4, 2.4]:
		Build.box(self, Vector3(0.4, 3.0, 0.4), Vector3(35, 3.0, z), WHITE)
	Build.box(self, Vector3(0.6, 0.4, 5.2), Vector3(35, 4.7, 0), Color(1, 0.7, 0.85))
	Build.box(self, Vector3(4, 0.02, 4.4), Vector3(35.2, 1.51, 0), Color(1, 0.6, 0.8), Vector3.ZERO, false)
	Build.label(self, "PUT CAKE HERE", Vector3(35.2, 2.4, 0), 48, Color(1, 0.8, 0.9))
	Build.label(self, "JUST MARRIED (almost)", Vector3(35, 5.6, 0), 56)
	for i in 4:
		for side in [-1, 1]:
			Build.box(self, Vector3(0.5, 0.5, 0.5), Vector3(31 + i * 1.6, 1.75, side * 4.2), Color(0.95, 0.95, 1.0), Vector3.ZERO, false)


func server_start() -> void:
	var cake := furniture("Wedding Cake", {"parts": [
		{"size": Vector3(1.2, 0.08, 1.2), "color": Color(0.8, 0.8, 0.85)},
		{"shape": "cyl", "radius": 0.5, "height": 0.35, "offset": Vector3(0, 0.215, 0), "color": WHITE},
		{"shape": "cyl", "radius": 0.38, "height": 0.3, "offset": Vector3(0, 0.54, 0), "color": Color(1, 0.85, 0.92)},
		{"shape": "cyl", "radius": 0.25, "height": 0.28, "offset": Vector3(0, 0.83, 0), "color": WHITE},
		{"shape": "sphere", "radius": 0.08, "offset": Vector3(0, 1.05, 0), "color": Color(0.9, 0.2, 0.3), "nocol": true},
	], "mass": 20.0, "value": CAKE_VALUE, "fragility": 2.5, "label_h": 1.6}, TABLE_POS + Vector3(0, 0.05, 0))
	cake_id = cake.eid
	for x in [-16.0, -10.0]:
		sprinklers.append(game.spawn("kinematic", Vector3(x, 0.5, 0), {"parts": [
			{"size": Vector3(4.6, 0.25, 0.25), "color": Color(0.95, 0.85, 0.2)},
		]}))


func _cake():
	var c = game.entities.get(cake_id)
	if c == null or not is_instance_valid(c) or c.dead:
		return null
	return c


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_ang += dt
	for i in sprinklers.size():
		var s = sprinklers[i]
		var a := _ang * (1.6 if i == 0 else -2.1)
		s.global_transform = Transform3D(Basis(Vector3.UP, a), s.global_position)
	var c = _cake()
	if c == null:
		if not lost and not delivered:
			lost = true
			lost_reason = "The cake was destroyed."
		return
	_health_at_end = c.health
	if dog_id < 0 and c.global_position.x > 3.0:
		var dog = game.spawn("prop", Vector3(18, 0.6, 3.5), {"parts": [
			{"size": Vector3(0.9, 0.45, 0.4), "color": Color(0.85, 0.6, 0.25)},
			{"size": Vector3(0.38, 0.35, 0.35), "offset": Vector3(-0.58, 0.25, 0), "color": Color(0.85, 0.6, 0.25)},
			{"size": Vector3(0.4, 0.08, 0.08), "offset": Vector3(0.6, 0.2, 0), "rot": Vector3(0, 0, 30), "color": Color(0.8, 0.55, 0.2), "nocol": true},
		], "mass": 25.0, "ai": "chase", "target": cake_id, "lock_tilt": true, "friction": 0.4, "fragility": 0.0})
		dog_id = dog.eid
		game.announce("A GOLDEN RETRIEVER HAS SPOTTED THE CAKE", true)
	if in_box(c.global_position, GOAL_LO, GOAL_HI) and c.linear_velocity.length() < 1.0:
		delivered = true


func on_player_fell(p) -> void:
	# Respawn at the last checkpoint the cake has passed.
	var c = _cake()
	var x := -27.0
	if c != null:
		for cp in [-8.0, 8.0, 24.0]:
			if c.global_position.x > cp:
				x = cp
	respawn(p, Vector3(x, 1.5, randf_range(-2, 2)))


func on_prop_fell(prop) -> void:
	if prop.eid == cake_id:
		lost = true
		lost_reason = "The cake fell in the ditch."
		_health_at_end = 0.0
	elif prop.eid == dog_id:
		reset_prop(prop, Vector3(18, 1, 3.5))
		return
	super.on_prop_fell(prop)


func is_over() -> bool:
	return delivered or lost or time_left == 0.0


func hud() -> Dictionary:
	var c = _cake()
	var cond := "GONE" if c == null else "%d%%" % int(c.health * 100)
	return {"title": title, "timer": time_left, "lines": ["Cake condition: %s" % cond]}


func results_text() -> String:
	var lines: Array = []
	if delivered:
		var payout := int(CAKE_VALUE * _health_at_end + time_left * 10.0)
		lines = ["THE CAKE ARRIVED!", "", "Condition: %d%%" % int(_health_at_end * 100), "Payout: $%d" % payout]
		if _health_at_end > 0.8:
			lines.append("The couple weeps tears of joy.")
		elif _health_at_end > 0.4:
			lines.append("The couple politely pretends it looks fine.")
		else:
			lines.append("Is that... cake? The guests are concerned.")
	elif lost:
		lines = ["THE WEDDING IS RUINED.", "", lost_reason, "The bride is crying. The groom is also crying."]
	else:
		lines = ["OUT OF TIME.", "", "The wedding started without cake.", "Everyone is eating breadsticks."]
	var blame := blame_lines()
	if not blame.is_empty():
		lines.append("")
		lines.append("Blame:")
		lines.append_array(blame)
	return "\n".join(PackedStringArray(lines))
