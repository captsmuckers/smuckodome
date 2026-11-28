extends "res://scripts/modes/mode.gd"
## Carry the furniture out of the house and into the truck. Paid for whatever survives.

const FLOOR_Y := 0.5
const TRUCK_LO := Vector3(-1.75, 0.85, 14.0)
const TRUCK_HI := Vector3(1.75, 4.5, 21.0)

var props: Array = []  # entity ids
var total := 0
var in_truck := 0.0
var broken := 0
var _scan_t := 0.0
var _finished_early := false
# Grandma is asleep in her recliner and must be moved too. Jostle her and she wakes up swinging.
var grandma_id := -1
var annoyance := 0.0
var awake_t := 0.0
var wakeups := 0
var _slap_t := 0.0


func _init() -> void:
	cam_dist = 8.0
	cam_pitch = -25.0
	title = "MOVING DAY"
	blurb = "Get everything into the truck. Paid for whatever survives.\nGrandma is asleep in the back room. She's coming too."
	time_left = 180.0
	spawn_center = Vector3(0, 1.3, 8.5)
	cam_offset = Vector3(0, 12, 10)


func build_static() -> void:
	Build.box(self, Vector3(70, 1, 60), Vector3(0, -0.5, 5), GRASS)
	Build.box(self, Vector3(70, 0.02, 10), Vector3(0, 0.01, 17.5), ASPHALT, Vector3.ZERO, false)
	for c in [["car/sedan", -22.0, 90.0], ["car/suv", -14.0, -90.0], ["car/van", 16.0, 90.0], ["car/hatchback-sports", 25.0, -90.0]]:
		if Build.model(self, c[0], Vector3(c[1], 0, 20.5), Vector3(4.6, 0, 0), c[2]) != null:
			Build.collider(self, Vector3(4.4, 1.6, 2.0), Vector3(c[1], 0.8, 20.5))
	Build.box(self, Vector3(70, 0.02, 1.5), Vector3(0, 0.02, 11.6), Color(0.7, 0.7, 0.68), Vector3.ZERO, false)
	# House
	Build.box(self, Vector3(14, FLOOR_Y, 10), Vector3(0, FLOOR_Y * 0.5, 0), Color(0.6, 0.45, 0.3))
	var h := 2.2
	Build.wall(self, -7, -5, 7, -5, FLOOR_Y, h, WALL)
	Build.wall(self, -7, -5, -7, 5, FLOOR_Y, h, WALL)
	Build.wall(self, 7, -5, 7, 5, FLOOR_Y, h, WALL)
	Build.wall(self, -7, 5, -0.8, 5, FLOOR_Y, h, WALL_SEE)
	Build.wall(self, 0.8, 5, 7, 5, FLOOR_Y, h, WALL_SEE)
	Build.wall(self, -7, -0.5, 2.5, -0.5, FLOOR_Y, h, WALL)
	Build.wall(self, 4.0, -0.5, 7, -0.5, FLOOR_Y, h, WALL)
	Build.ramp(self, 3.0, 2.0, FLOOR_Y, Vector3(0, FLOOR_Y * 0.5 - 0.1, 6.0), 0, Color(0.6, 0.6, 0.6))
	Build.box(self, Vector3(4, 0.02, 3), Vector3(-4.5, FLOOR_Y + 0.01, 2.5), Color(0.5, 0.25, 0.45), Vector3.ZERO, false)
	Build.label(self, "LIVING ROOM", Vector3(3, 0.52, 2.5), 40, Color(1, 1, 1, 0.5), false).rotation_degrees.x = -90
	Build.label(self, "BACK ROOM", Vector3(2, 0.52, -2.0), 40, Color(1, 1, 1, 0.5), false).rotation_degrees.x = -90
	# Truck
	Build.box(self, Vector3(3.5, 0.3, 7), Vector3(0, 0.85, 17.5), Color(0.85, 0.85, 0.85))
	Build.wall(self, -1.85, 14, -1.85, 21, 1.0, 2.4, Color(0.95, 0.5, 0.15), 0.2)
	Build.wall(self, 1.85, 14, 1.85, 21, 1.0, 2.4, Color(0.95, 0.5, 0.15), 0.2)
	Build.wall(self, -1.95, 21, 1.95, 21, 1.0, 2.4, Color(0.95, 0.5, 0.15), 0.2)
	Build.box(self, Vector3(3.5, 2.4, 2.2), Vector3(0, 1.3, 22.3), Color(0.95, 0.5, 0.15))
	Build.box(self, Vector3(3.2, 0.9, 0.05), Vector3(0, 1.9, 23.42), Color(0.5, 0.7, 0.9), Vector3.ZERO, false)
	for x in [-1.6, 1.6]:
		for z in [15.0, 20.0, 22.5]:
			Build.cyl(self, 0.45, 0.35, Vector3(x, 0.45, z), BLACK, Vector3(0, 0, 90), false)
	Build.ramp(self, 2.4, 3.0, 1.0, Vector3(0, 0.4, 12.5), 180, Color(0.55, 0.55, 0.58))
	Build.label(self, "TRUCK", Vector3(0, 4.2, 17.5), 72, Color(1, 0.8, 0.4))
	Build.label(self, "LOAD IT UP", Vector3(0, 3.6, 17.5), 40)
	# Neighborhood junk
	for i in 6:
		Build.box(self, Vector3(1.2, 1.0, 1.2), Vector3(-30 + i * 12, 0.5, -12), Color(0.2, 0.5, 0.2))
	Build.cyl(self, 0.2, 3.5, Vector3(9, 1.75, 11), Color(0.4, 0.3, 0.2))
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 5), Vector2(35, 30), 11)

func server_start() -> void:
	var fy := FLOOR_Y
	var red := Color(0.62, 0.16, 0.16)
	_add("Couch", {"parts": [
		{"size": Vector3(2.0, 0.45, 0.9), "color": red},
		{"size": Vector3(2.0, 0.5, 0.2), "offset": Vector3(0, 0.45, 0.35), "color": red.darkened(0.1)},
		{"size": Vector3(0.2, 0.3, 0.9), "offset": Vector3(-0.9, 0.35, 0), "color": red.darkened(0.1)},
		{"size": Vector3(0.2, 0.3, 0.9), "offset": Vector3(0.9, 0.35, 0), "color": red.darkened(0.1)},
	], "mass": 45.0, "value": 300, "fragility": 0.8}, Vector3(-4.5, fy + 0.23, 3.4))
	_add("TV Stand", {"size": Vector3(1.6, 0.5, 0.45), "color": WOOD, "mass": 20.0, "value": 100, "fragility": 0.6}, Vector3(-4.5, fy + 0.25, 0.1))
	_add("TV", {"size": Vector3(1.3, 0.75, 0.1), "color": BLACK, "mass": 15.0, "value": 900, "fragility": 3.0}, Vector3(-4.5, fy + 0.88, 0.1))
	_add("Lamp", {"parts": [
		{"shape": "cyl", "radius": 0.05, "height": 1.4, "color": Color(0.3, 0.3, 0.3)},
		{"shape": "cyl", "radius": 0.22, "height": 0.06, "offset": Vector3(0, -0.67, 0), "color": Color(0.3, 0.3, 0.3)},
		{"shape": "cyl", "radius": 0.28, "height": 0.3, "offset": Vector3(0, 0.6, 0), "color": Color(1, 0.95, 0.75)},
	], "mass": 5.0, "value": 120, "fragility": 3.0, "label_h": 1.3}, Vector3(-6.3, fy + 0.71, 4.3))
	_add("Fish Tank", {"parts": [
		{"size": Vector3(1.0, 0.6, 0.5), "color": Color(0.5, 0.8, 1.0, 0.5)},
		{"shape": "sphere", "radius": 0.07, "offset": Vector3(0.2, 0.05, 0), "color": Color(1, 0.5, 0.1), "nocol": true},
		{"shape": "sphere", "radius": 0.06, "offset": Vector3(-0.25, -0.1, 0.05), "color": Color(1, 0.8, 0.1), "nocol": true},
	], "mass": 30.0, "value": 600, "fragility": 5.0}, Vector3(1.8, fy + 0.31, 4.3))
	_add("Bookshelf", {"size": Vector3(1.0, 1.8, 0.35), "color": WOOD, "mass": 30.0, "value": 150, "fragility": 0.8, "label_h": 1.4}, Vector3(5.5, fy + 0.91, 4.6))
	_add("Grandfather Clock", {"parts": [
		{"size": Vector3(0.5, 2.0, 0.4), "color": DARK_WOOD},
		{"shape": "cyl", "radius": 0.17, "height": 0.04, "offset": Vector3(0, 0.65, -0.21), "rot": Vector3(90, 0, 0), "color": WHITE, "nocol": true},
	], "mass": 40.0, "value": 700, "fragility": 2.0, "label_h": 1.5}, Vector3(6.3, fy + 1.01, 1.5))
	for i in 4:
		_add("Box", {"size": Vector3(0.5, 0.5, 0.5), "color": Color(0.72, 0.56, 0.36), "mass": 8.0, "value": 40, "fragility": 1.0, "label_h": 0.8}, Vector3(1.4 + (i % 2) * 0.6, fy + 0.26 + (i / 2) * 0.52, 1.6))
	_add("Gaming PC", {"parts": [
		{"size": Vector3(0.25, 0.5, 0.5), "color": Color(0.12, 0.12, 0.14)},
		{"size": Vector3(0.02, 0.4, 0.4), "offset": Vector3(0.13, 0, 0), "color": Color(1, 0.2, 0.9), "nocol": true},
	], "mass": 12.0, "value": 2500, "fragility": 3.0, "label_h": 0.9}, Vector3(3.6, fy + 0.26, 3.0))
	# Back room
	_add("Piano", {"parts": [
		{"size": Vector3(1.5, 1.2, 0.6), "color": BLACK},
		{"size": Vector3(1.5, 0.06, 0.25), "offset": Vector3(0, 0.1, -0.42), "color": WHITE},
	], "mass": 150.0, "value": 2000, "fragility": 1.2, "label_h": 1.3}, Vector3(-4.5, fy + 0.61, -4.3))
	_add("Fridge", {"size": Vector3(0.8, 1.8, 0.75), "color": WHITE, "mass": 80.0, "value": 600, "fragility": 0.8, "label_h": 1.4}, Vector3(5.8, fy + 0.91, -4.2))
	_add("Microwave", {"size": Vector3(0.5, 0.3, 0.35), "color": Color(0.75, 0.75, 0.78), "mass": 12.0, "value": 150, "fragility": 2.5, "label_h": 0.7}, Vector3(4.6, fy + 0.16, -4.3))
	_add("Bed Frame", {"size": Vector3(1.5, 0.4, 2.1), "color": WOOD, "mass": 35.0, "value": 150, "fragility": 0.6}, Vector3(-1.2, fy + 0.21, -2.8))
	_add("Mattress", {"size": Vector3(1.4, 0.3, 2.0), "color": Color(0.7, 0.8, 0.95), "mass": 25.0, "value": 200, "fragility": 0.2}, Vector3(-1.2, fy + 0.58, -2.8))
	_add("Toilet", {"parts": [
		{"size": Vector3(0.45, 0.4, 0.55), "color": WHITE},
		{"size": Vector3(0.45, 0.4, 0.2), "offset": Vector3(0, 0.4, 0.25), "color": WHITE},
	], "mass": 30.0, "value": 250, "fragility": 2.5}, Vector3(2.4, fy + 0.21, -4.4))
	_add("Priceless Painting", {"parts": [
		{"size": Vector3(1.0, 0.7, 0.06), "color": Color(0.85, 0.65, 0.2)},
		{"size": Vector3(0.85, 0.55, 0.01), "offset": Vector3(0, 0, -0.035), "color": Color(0.3, 0.5, 0.8), "nocol": true},
	], "mass": 4.0, "value": 1200, "fragility": 4.0, "label_h": 0.9}, Vector3(0.6, fy + 0.36, -4.6))

	_add("Wedding Cake (don't ask)", {"parts": [
		{"size": Vector3(1.0, 0.08, 1.0), "color": Color(0.8, 0.8, 0.85)},
		{"shape": "cyl", "radius": 0.42, "height": 0.3, "offset": Vector3(0, 0.19, 0), "color": WHITE},
		{"shape": "cyl", "radius": 0.3, "height": 0.26, "offset": Vector3(0, 0.47, 0), "color": Color(1, 0.85, 0.92)},
		{"shape": "cyl", "radius": 0.18, "height": 0.24, "offset": Vector3(0, 0.72, 0), "color": WHITE},
	], "mass": 18.0, "value": 1500, "fragility": 2.5, "label_h": 1.3}, Vector3(-1.8, fy + 0.05, 1.8))
	var lav := Color(0.65, 0.55, 0.85)
	var chair := Color(0.45, 0.3, 0.25)
	var g = game.spawn("prop", Vector3(2.6, fy + 0.26, -2.2), {"parts": [
		{"size": Vector3(1.0, 0.5, 1.0), "color": chair},
		{"size": Vector3(1.0, 1.0, 0.25), "offset": Vector3(0, 0.6, 0.45), "color": chair.darkened(0.1)},
		{"size": Vector3(0.18, 0.3, 1.0), "offset": Vector3(-0.5, 0.35, 0), "color": chair.darkened(0.15)},
		{"size": Vector3(0.18, 0.3, 1.0), "offset": Vector3(0.5, 0.35, 0), "color": chair.darkened(0.15)},
		{"shape": "cyl", "radius": 0.26, "height": 0.6, "offset": Vector3(0, 0.55, 0.1), "color": lav, "nocol": true},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 1.02, 0.08), "color": Color(1.0, 0.82, 0.7), "nocol": true},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 1.1, 0.16), "color": Color(0.85, 0.85, 0.88), "nocol": true},
	], "mass": 75.0, "fragility": 0.0, "friction": 0.5, "label_h": 1.5,
		"status": ["Grandma\nzzz", "GRANDMA\n!!! AWAKE !!!"],
		"model": "furniture/loungeChair", "model_yaw": 180.0,
		"extra": [{"name": "characters/character-female-f", "pos": Vector3(0, 0.0, 0.0), "h": 1.45, "yaw": 180.0, "anim": "sit"}]})
	grandma_id = g.eid


func _grandma():
	var g = game.entities.get(grandma_id)
	return g if g != null and is_instance_valid(g) else null


func on_prop_jolt(prop, dv: float) -> void:
	if prop.eid == grandma_id and awake_t <= 0.0:
		annoyance += (dv - 1.2) * 16.0


func _grandma_tick(dt: float) -> void:
	var g = _grandma()
	if g == null:
		return
	if awake_t > 0.0:
		awake_t -= dt
		_slap_t -= dt
		if _slap_t <= 0.0:
			_slap_t = 0.7
			g.apply_central_impulse(Vector3.UP * 2.5 * g.mass)
			for p in players():
				var to: Vector3 = p.global_position - g.global_position
				if to.length() < 3.0 and p.vehicle == null:
					to.y = 0.0
					p.apply_central_impulse((to.normalized() * 6.0 + Vector3.UP * 3.0) * p.mass)
					p.knock(1.2)
		if awake_t <= 0.0:
			g.state = 0
			annoyance = 0.0
			game.announce("Grandma fell back asleep.")
	else:
		annoyance = maxf(0.0, annoyance - 7.0 * dt)
		if annoyance >= 100.0:
			awake_t = 5.0
			_slap_t = 0.0
			wakeups += 1
			g.state = 1
			game.announce("GRANDMA IS AWAKE AND FURIOUS", true)


func _grandma_bonus() -> int:
	var g = _grandma()
	if g == null or not in_box(g.global_position, TRUCK_LO, TRUCK_HI):
		return 0
	return maxi(0, 1500 - wakeups * 400)


## Kenney Furniture Kit models drawn over each item's physics shapes.
const LOOKS := {
	"Couch": "furniture/loungeSofa", "TV Stand": "furniture/cabinetTelevision", "TV": "furniture/televisionModern",
	"Lamp": "furniture/lampRoundFloor", "Bookshelf": "furniture/bookcaseOpen", "Box": "furniture/cardboardBoxClosed",
	"Fridge": "furniture/kitchenFridgeLarge", "Microwave": "furniture/kitchenMicrowave", "Bed Frame": "furniture/bedDouble",
	"Toilet": "furniture/toilet", "Gaming PC": "furniture/computerScreen",
}


func _add(pname: String, d: Dictionary, pos: Vector3) -> void:
	if LOOKS.has(pname) and not d.has("model"):
		d["model"] = LOOKS[pname]
		if pname == "Bed Frame":
			d["model"] = "furniture/bedDouble"
	var p := furniture(pname, d, pos)
	props.append(p.eid)
	total += int(d["value"])


func _alive_props() -> Array:
	var out: Array = []
	for id in props:
		var p = game.entities.get(id)
		if p != null and is_instance_valid(p) and not p.dead:
			out.append(p)
	return out


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_grandma_tick(dt)
	_scan_t -= dt
	if _scan_t > 0:
		return
	_scan_t = 0.25
	in_truck = 0.0
	var alive := _alive_props()
	var loaded := 0
	for p in alive:
		if in_box(p.global_position, TRUCK_LO, TRUCK_HI):
			in_truck += p.value * p.health
			loaded += 1
	var alive_value := 0
	for p in alive:
		alive_value += p.value
	broken = total - alive_value
	if loaded > 0 and loaded == alive.size() and _grandma_bonus() > 0:
		_finished_early = true


func on_prop_fell(prop) -> void:
	if props.has(prop.eid) or prop.eid == grandma_id:
		reset_prop(prop, Vector3(0, 2, 8))
	else:
		super.on_prop_fell(prop)


func is_over() -> bool:
	return time_left == 0.0 or _finished_early


func hud() -> Dictionary:
	return {"title": title, "timer": time_left, "lines": [
		"In truck: $%d" % int(in_truck),
		"Broken: $%d" % broken,
		"House total: $%d" % total,
		"Grandma: %s (woken %dx)" % ["IN TRUCK" if _grandma_bonus() > 0 else ("AWAKE!" if awake_t > 0 else "zzz"), wakeups],
	]}


func results_text() -> String:
	credit_by.clear()
	for p in _alive_props():
		if in_box(p.global_position, TRUCK_LO, TRUCK_HI):
			var who: int = p.get_meta("last_toucher", 0)
			if who != 0:
				credit_by[who] = credit_by.get(who, 0.0) + p.value * p.health
	var pct := in_truck / maxf(1.0, float(total))
	var rating := "You have been banned from the moving industry."
	if pct >= 0.9:
		rating = "Five stars. Suspiciously good."
	elif pct >= 0.6:
		rating = "The client is... fine with this."
	elif pct >= 0.3:
		rating = "The client is calling a lawyer."
	var lines := ["MOVING DAY: DONE" + (" (EARLY!)" if _finished_early else ""), "",
		"Delivered: $%d of $%d" % [int(in_truck), total], "Broken: $%d" % broken,
		("Grandma tip: $%d (woken %dx)" % [_grandma_bonus(), wakeups]) if _grandma_bonus() > 0 else "Grandma was left behind. She is calling everyone.",
		rating, ""]
	if pct >= 0.6:
		note_all(everyone(), "Moving Day crew")
	award(lines, credit_by, "Employee of the month: %s ($%d loaded)")
	award(lines, damage_by, "FIRED: %s ($%d in damages)", "shame")
	return "\n".join(PackedStringArray(lines))
