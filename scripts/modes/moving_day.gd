extends "res://scripts/modes/mode.gd"
## MOVING DAY: rival movers. Teams.
## LOAD: Red and Blue empty their own two-story house into their own truck (tight doors and a staircase:
##   pivot the couch!). Steal from the other house or straight out of the other truck.
## LEAVE EARLY: a team's driver can sit in the cab and hold gas to hit the road before loading time is up
##   (the crew is pulled into the back). The other team then only has LAST_CALL seconds left to load.
## DRIVE: each team's driver races the truck across town to the new houses while the crew rides in the
##   back holding the furniture down. Paid for what's in the truck when it ARRIVES (counted and locked at
##   arrival), plus a bonus for arriving first; a truck that never arrives counts half (UNARRIVED).
## Review 3.1 (2026-11-29): half pay for a parked truck, strength scaled by team size (STRENGTH_TEAM), only
## your own team can sit in your cab, an arrived truck can't be emptied, Grandma wakes at most GRANDMA_WAKES
## times and doesn't slap while the truck moves, lighter piano / fridge / Grandma, LOAD_TIME 150 -> 120.

const Audio = preload("res://scripts/audio.gd")
const ModelHull = preload("res://scripts/model_hull.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const Walk = preload("res://scripts/procgen/walk.gd")
const LOAD_TIME := 120.0
const DRIVE_TIME := 100.0
const FLOOR_Y := 0.5
const FLOOR2_Y := 3.6
const HOUSE_FRONT := 8.0       # |z| of each house's front wall
const HOUSE_DEPTH := 9.0
const LANE := 3.6              # |z| of each team's lane / truck
const TRUCK_X := 3.0           # trucks park here (tail toward the front door at x ~ -1)
const FINISH_X := 168.0
const FIRST_BONUS := 2000
const LEAVE_HOLD := 1.5        # seconds of gas from the driver's seat to leave early
const LAST_CALL := 30.0        # loading time the other team has left once one truck leaves
const UNARRIVED := 0.5         # a truck that never reached the new houses pays this share of its cargo
const STRENGTH_TEAM := 3.0     # grip strength x clamp(STRENGTH_TEAM / team size, 1, 2): small crews can lift the piano
const GRANDMA_WAKES := 3       # per Grandma per match

## Kenney Furniture Kit models drawn over each item's physics shapes.
const LOOKS := {
	"Couch": "furniture/loungeSofa", "TV Stand": "furniture/cabinetTelevision", "TV": "furniture/televisionModern",
	"Lamp": "furniture/lampRoundFloor", "Bookshelf": "furniture/bookcaseOpen", "Box": "furniture/cardboardBoxClosed",
	"Fridge": "furniture/kitchenFridgeLarge", "Microwave": "furniture/kitchenMicrowave", "Bed Frame": "furniture/bedDouble",
	"Toilet": "furniture/toilet", "Gaming PC": "furniture/computerScreen",
}

var phase := "load"          # load -> drive -> done
var phase_t := LOAD_TIME
var trucks: Array = [null, null]
var props: Array = []        # entity ids
var origin := {}             # eid -> team whose house it came from
var total := [0, 0]
var grandmas := {}           # eid -> {"team", "annoy", "awake", "slap", "wakeups"}
var arrived := [-1.0, -1.0]  # time each truck reached the new houses
var delivered := [0, 0]      # final scores
var cargo_value := [0, 0]    # live (HUD)
var stolen_by := {}          # peer -> $ of the other team's stuff they got into their own truck
var rams := {}               # peer (driver) -> truck-on-truck hits
var _ram_cd := 0.0
var _scan_t := 0.0
var _clock := 0.0
var _left_behind := {}       # peer -> seconds far from their truck during the drive
var left := [false, false]   # team's truck has hit the road (early, or when loading time ran out)
var _leave_hold := [0.0, 0.0]
var _seated := [0, 0]        # peer of the own-team driver sitting in each cab during loading
var arrived_value := [0, 0]  # cargo counted the moment each truck arrived (then locked)
var _bed_of := {}            # eid -> truck (team) it sits in, -1 none (load / steal sounds)


func _init() -> void:
	title = "MOVING DAY"
	blurb = "Red vs Blue movers: load your truck, steal theirs, race to the new houses."
	time_left = LOAD_TIME + DRIVE_TIME + 5.0
	kill_y = -8.0
	cam_dist = 8.0
	cam_pitch = -25.0
	cam_offset = Vector3(0, 12, 10)


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


## Team side: Red houses are on the -z side of the street, Blue on +z.
func _s(t: int) -> float:
	return -1.0 if t == 0 else 1.0


## Team identity (scripts/ui/team_banner.gd): the camera starts turned toward your own house (the one you empty).
func home_dir(team: int, from: Vector3) -> Vector3:
	return Vector3(0, 0, _s(team) * (HOUSE_FRONT + HOUSE_DEPTH * 0.5)) - from


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	return Vector3(-2.0 + (idx % 4) * 1.2, 1.3, _s(t) * (HOUSE_FRONT - 1.5 - (idx / 4 % 2) * 1.2))


# ------------------------------------------------------------------ the street, the houses, the road

func build_static() -> void:
	if game == null or game.is_server:
		level_seed = LevelSeed.pick(game, "movers")   # (here: a practice round's replay_level is still set)
	# Starting street and both yards
	Build.box(self, Vector3(60, 1, 44), Vector3(0, -0.5, 0), GRASS)
	Build.box(self, Vector3(60, 0.02, 2 * LANE + 4.0), Vector3(0, 0.01, 0), ASPHALT, Vector3.ZERO, false)
	for t in 2:
		_build_house(t)
		# loading ramp from the lawn up to where the tailgate parks
		Build.ramp(self, 2.6, 2.4, 0.75, Vector3(-1.9, 0.33, _s(t) * LANE), -90.0, Color(0.55, 0.55, 0.58))
		Build.banner(self, TEAM_NAMES[t] + " MOVERS", Vector3(-8.6, 0, _s(t) * (HOUSE_FRONT - 0.8)), TEAM_COLORS[t], 0.0 if t == 0 else 180.0, 64, 2.2)
	_build_road()
	Build.surround(self, Vector3(-4, 0, 0), Vector2(26, 20), 11, "nsw")
	# Hard walls round the yards and the whole street out to the new houses (the trucks drive through them),
	# with a floor under the lawn beside the street (it was only a picture)
	wall_in(Vector3(-30, 0, -22), Vector3(FINISH_X + 12.0, 0, 22), 45.0, true)


## A two-story house, front door toward the street. Exterior walls you can see through from the street.
func _build_house(t: int) -> void:
	var s := _s(t)
	var f := s * HOUSE_FRONT                   # front wall z
	var b := s * (HOUSE_FRONT + HOUSE_DEPTH)    # back wall z
	var cz := (f + b) * 0.5
	var col: Color = TEAM_COLORS[t].lerp(WALL, 0.75)
	var see := Color(col, 0.38)
	var h := 2.9
	# ground floor slab and upstairs floor (with the stair opening at the west end)
	Build.box(self, Vector3(13, FLOOR_Y, HOUSE_DEPTH), Vector3(0, FLOOR_Y * 0.5, cz), Color(0.6, 0.45, 0.3))
	Build.box(self, Vector3(10.2, 0.3, HOUSE_DEPTH), Vector3(1.4, FLOOR2_Y - 0.15, cz), Color(0.55, 0.42, 0.3))
	Build.box(self, Vector3(2.8, 0.3, 1.6), Vector3(-5.1, FLOOR2_Y - 0.15, b - s * 0.8), Color(0.55, 0.42, 0.3))
	# staircase along the west wall: from the front up to the back landing
	Build.ramp(self, 2.2, HOUSE_DEPTH - 2.0, FLOOR2_Y - FLOOR_Y, Vector3(-5.2, (FLOOR_Y + FLOOR2_Y) * 0.5 - 0.1, cz - s * 0.6), 0.0 if s > 0 else 180.0, Color(0.5, 0.36, 0.25))
	for k in 8:
		var z := f + s * (1.4 + k * 0.85)
		Build.box(self, Vector3(2.2, 0.06, 0.12), Vector3(-5.2, FLOOR_Y + (k + 0.6) * (FLOOR2_Y - FLOOR_Y) / 8.5, z), DARK_WOOD, Vector3.ZERO, false)
	for fl in [FLOOR_Y, FLOOR2_Y]:
		var hh: float = h if fl == FLOOR_Y else 2.6
		# back wall solid, side walls and front see-through
		Build.wall(self, -6.5, b, 6.5, b, fl, hh, col)
		Build.wall(self, -6.5, f, -6.5, b, fl, hh, see)
		Build.wall(self, 6.5, f, 6.5, b, fl, hh, see)
		if fl == FLOOR_Y:
			Build.wall(self, -6.5, f, -0.7, f, fl, hh, see)    # front door: 1.4 m
			Build.wall(self, 0.7, f, 6.5, f, fl, hh, see)
			# kitchen wall (back half) with a narrow 1.2 m door
			Build.wall(self, -4.0, cz, 2.6, cz, fl, hh, col.darkened(0.08))
			Build.wall(self, 3.8, cz, 6.5, cz, fl, hh, col.darkened(0.08))
		else:
			Build.wall(self, -6.5, f, 6.5, f, fl, 1.0, see)     # balcony rail (things go over it...)
			Build.wall(self, -4.0, cz, 0.0, cz, fl, hh, col.darkened(0.08))   # bedroom wall, wide gap
	# a little stoop and a path to the curb
	Build.box(self, Vector3(2.4, FLOOR_Y, 1.0), Vector3(0, FLOOR_Y * 0.5 - 0.02, f - s * 0.5), Color(0.62, 0.62, 0.6))
	Build.hint(self, "UPSTAIRS", Vector3(-5.2, FLOOR2_Y + 1.4, b - s * 1.0), 28, Color(1, 1, 1, 0.85))


## The drive: east along the street, out to the new houses. Bumps, a hill, parked cars and cones
## that push the trucks into each other's lane.
func _build_road() -> void:
	var w := 2 * LANE + 6.0
	Build.box(self, Vector3(FINISH_X - 25.0, 1, w + 16.0), Vector3((25.0 + FINISH_X) * 0.5 + 2.5, -0.5, 0), GRASS.darkened(0.05))
	Build.box(self, Vector3(FINISH_X - 25.0, 0.02, w), Vector3((25.0 + FINISH_X) * 0.5 + 2.5, 0.01, 0), ASPHALT, Vector3.ZERO, false)
	for x in range(30, int(FINISH_X), 6):
		Build.box(self, Vector3(2.0, 0.02, 0.15), Vector3(x, 0.02, 0), Color(0.95, 0.85, 0.3), Vector3.ZERO, false)
	# speed bumps
	for x in [42.0, 50.0, 96.0, 132.0]:
		Build.cyl(self, 0.25, w, Vector3(x, -0.13, 0), Color(0.95, 0.8, 0.2), Vector3(90, 0, 0))
	# the hill
	Build.ramp(self, w, 12.0, 1.2, Vector3(69, 0.6, 0), -90.0, ASPHALT.lightened(0.05))
	Build.box(self, Vector3(6, 1.2, w), Vector3(78, 0.6, 0), ASPHALT.lightened(0.05))
	Build.ramp(self, w, 12.0, 1.2, Vector3(87, 0.6, 0), 90.0, ASPHALT.lightened(0.05))
	# parked cars blocking a lane at a time
	for c in [[108.0, 1.0, "car/sedan"], [118.0, -1.0, "car/suv"], [146.0, 1.0, "car/van"], [154.0, -1.0, "car/taxi"]]:
		var p := Vector3(c[0], 0, c[1] * LANE)
		# Each car's own shape (2026-12-05 hitbox pass: the old 4.4 x 1.6 x 2 box was up to 1 m of air over the
		# hood). Kenney cars point along their own z: the model is now fitted 2 m wide x 4.4 m long like that box
		# (it was fitted 4.6 m WIDE, a 4 m tall, 8 m long car round a 1.6 m box).
		ModelHull.solid(self, c[2], p, Vector3(2.0, 0, 4.4), 90.0, true, {"slice": 0.6, "band": 0.35}, [Vector3(4.4, 1.6, 2.0), p + Vector3(0, 0.8, 0), 0.0])
		if Build.model(self, c[2], p, Vector3(2.0, 0, 4.4), 90.0, true) == null:
			Build.box(self, Vector3(4.4, 1.4, 2.0), p + Vector3(0, 0.7, 0), Color(0.3, 0.5, 0.8), Vector3.ZERO, false)
	# road edges: low curbs so trucks can still bounce off them
	for side in [-1.0, 1.0]:
		Build.box(self, Vector3(FINISH_X - 25.0, 0.35, 0.4), Vector3((25.0 + FINISH_X) * 0.5 + 2.5, 0.17, side * (w * 0.5 + 0.2)), Color(0.8, 0.8, 0.78))
	# the new houses
	Build.box(self, Vector3(16, 0.02, w), Vector3(FINISH_X + 4, 0.03, 0), Color(0.95, 0.95, 0.95, 0.5), Vector3.ZERO, false)
	Build.banner(self, "NEW HOUSES", Vector3(FINISH_X + 12.6, 0, 0), Color(0.85, 0.6, 0.1), -90.0, 90, 2.4)
	for t in 2:
		Build.model(self, "suburban/building-type-" + ["d", "n"][t], Vector3(FINISH_X + 4, 0, _s(t) * (LANE + 12.0)), Vector3(13, 0, 0), 0.0 if t == 1 else 180.0)
	Build.surround(self, Vector3((25.0 + FINISH_X) * 0.5 + 6.0, 0, 0), Vector2((FINISH_X - 25.0) * 0.5 + 4.0, w * 0.5 + 6.0), 21, "nse", 7.0)


# ------------------------------------------------------------------ setup

func level_key() -> String:
	return LevelSeed.level_key("movers", level_seed)


func server_start() -> void:
	if Net.lab == "movers_procgen":
		_lab_procgen()   # (reports and quits)
	furnish_plan = _plan(level_seed).plan if level_seed > 0 else {}
	for t in 2:
		trucks[t] = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, -PI * 0.5), Vector3(TRUCK_X, 1.2, _s(t) * LANE)),
			{"kind": "movingtruck", "color": TEAM_COLORS[t]})
		trucks[t].locked = true
		_furnish(t)


## The furniture (the same for both houses). Each entry: name, prop data, where it stands in the classic
## house (x, height of its centre over its floor "y", depth into the house from the front wall "z", "up" =
## upstairs), and its footprint "fp" (x, z). "pin": stays where it is on every seed (it fits no door: it goes
## over the balcony rail). "on": sits on that entry (the TV on its stand).
static func _defs() -> Array:
	var red := Color(0.62, 0.16, 0.16)
	var out: Array = [
		{"name": "Couch", "d": {"parts": [
			{"size": Vector3(2.0, 0.45, 0.9), "color": red},
			{"size": Vector3(2.0, 0.5, 0.2), "offset": Vector3(0, 0.45, 0.35), "color": red.darkened(0.1)},
		], "mass": 45.0, "value": 300, "fragility": 0.8}, "x": 3.5, "y": 0.25, "z": 2.2, "up": false, "fp": Vector2(2.0, 0.9)},
		{"name": "TV Stand", "d": {"size": Vector3(1.6, 0.5, 0.45), "color": WOOD, "mass": 20.0, "value": 100, "fragility": 0.6}, "x": 3.5, "y": 0.25, "z": 3.9, "up": false, "fp": Vector2(1.6, 0.45)},
		{"name": "TV", "d": {"size": Vector3(1.3, 0.75, 0.1), "color": BLACK, "mass": 15.0, "value": 900, "fragility": 3.0}, "x": 3.5, "y": 0.9, "z": 3.9, "up": false, "fp": Vector2(1.3, 0.1), "on": 1},
		{"name": "Lamp", "d": {"parts": [
			{"shape": "cyl", "radius": 0.05, "height": 1.4, "color": Color(0.3, 0.3, 0.3)},
			{"shape": "cyl", "radius": 0.28, "height": 0.3, "offset": Vector3(0, 0.6, 0), "color": Color(1, 0.95, 0.75)},
		], "mass": 5.0, "value": 120, "fragility": 3.0, "label_h": 1.3}, "x": 5.8, "y": 0.71, "z": 1.0, "up": false, "fp": Vector2(0.56, 0.56)},
	]
	for i in 3:
		out.append({"name": "Box", "d": {"size": Vector3(0.5, 0.5, 0.5), "color": Color(0.72, 0.56, 0.36), "mass": 8.0, "value": 40, "fragility": 1.0, "label_h": 0.8},
			"x": -2.0 + i * 0.6, "y": 0.26, "z": 1.5, "up": false, "fp": Vector2(0.5, 0.5)})
	out += [
		{"name": "Bookshelf", "d": {"size": Vector3(1.0, 1.8, 0.35), "color": WOOD, "mass": 30.0, "value": 150, "fragility": 0.8, "label_h": 1.4}, "x": -2.5, "y": 0.91, "z": 4.1, "up": false, "fp": Vector2(1.0, 0.35)},
		# kitchen (back half)
		{"name": "Fridge", "d": {"size": Vector3(0.8, 1.8, 0.75), "color": WHITE, "mass": 60.0, "value": 600, "fragility": 0.8, "label_h": 1.4}, "x": 5.6, "y": 0.91, "z": 8.2, "up": false, "fp": Vector2(0.8, 0.75)},
		{"name": "Microwave", "d": {"size": Vector3(0.5, 0.3, 0.35), "color": Color(0.75, 0.75, 0.78), "mass": 12.0, "value": 150, "fragility": 2.5, "label_h": 0.7}, "x": 4.4, "y": 0.16, "z": 8.4, "up": false, "fp": Vector2(0.5, 0.35)},
		{"name": "Piano", "d": {"parts": [
			{"size": Vector3(1.5, 1.2, 0.6), "color": BLACK},
			{"size": Vector3(1.5, 0.06, 0.25), "offset": Vector3(0, 0.1, -0.42), "color": WHITE},
		], "mass": 100.0, "value": 2000, "fragility": 1.2, "label_h": 1.3}, "x": 0.5, "y": 0.61, "z": 8.4, "up": false, "fp": Vector2(1.5, 0.9)},
		{"name": "Wedding Cake (don't ask)", "d": {"parts": [
			{"size": Vector3(1.0, 0.08, 1.0), "color": Color(0.8, 0.8, 0.85)},
			{"shape": "cyl", "radius": 0.42, "height": 0.3, "offset": Vector3(0, 0.19, 0), "color": WHITE},
			{"shape": "cyl", "radius": 0.3, "height": 0.26, "offset": Vector3(0, 0.47, 0), "color": Color(1, 0.85, 0.92)},
		], "mass": 18.0, "value": 1500, "fragility": 2.5, "label_h": 1.2, "model": "food/cake-birthday", "model_uniform": true}, "x": 2.4, "y": 0.05, "z": 7.6, "up": false, "fp": Vector2(1.0, 1.0)},
		# upstairs: bedroom and bathroom
		{"name": "Bed Frame", "d": {"size": Vector3(1.5, 0.4, 2.1), "color": WOOD, "mass": 35.0, "value": 150, "fragility": 0.6}, "x": 3.8, "y": 0.21, "z": 6.5, "up": true, "fp": Vector2(1.5, 2.1), "pin": true},
		{"name": "Mattress", "d": {"size": Vector3(1.4, 0.3, 2.0), "color": Color(0.7, 0.8, 0.95), "mass": 25.0, "value": 200, "fragility": 0.2}, "x": 3.8, "y": 0.6, "z": 6.5, "up": true, "fp": Vector2(1.4, 2.0), "pin": true},
		{"name": "Gaming PC", "d": {"parts": [
			{"size": Vector3(0.25, 0.5, 0.5), "color": Color(0.12, 0.12, 0.14)},
			{"size": Vector3(0.02, 0.4, 0.4), "offset": Vector3(0.13, 0, 0), "color": Color(1, 0.2, 0.9), "nocol": true},
		], "mass": 12.0, "value": 2500, "fragility": 3.0, "label_h": 0.9}, "x": 0.8, "y": 0.26, "z": 1.6, "up": true, "fp": Vector2(0.3, 0.5)},
		{"name": "Priceless Painting", "d": {"parts": [
			{"size": Vector3(1.0, 0.7, 0.06), "color": Color(0.85, 0.65, 0.2)},
			{"size": Vector3(0.85, 0.55, 0.01), "offset": Vector3(0, 0, -0.035), "color": Color(0.3, 0.5, 0.8), "nocol": true},
		], "mass": 4.0, "value": 1200, "fragility": 4.0, "label_h": 0.9}, "x": -1.6, "y": 0.36, "z": 8.6, "up": true, "fp": Vector2(1.0, 0.1)},
		{"name": "Toilet", "d": {"parts": [
			{"size": Vector3(0.45, 0.4, 0.55), "color": WHITE},
			{"size": Vector3(0.45, 0.4, 0.2), "offset": Vector3(0, 0.4, 0.25), "color": WHITE},
		], "mass": 30.0, "value": 250, "fragility": 2.5}, "x": -2.6, "y": 0.21, "z": 1.0, "up": true, "fp": Vector2(0.45, 0.65)},
		{"name": "Fish Tank", "d": {"parts": [
			{"size": Vector3(1.0, 0.6, 0.5), "color": Color(0.5, 0.8, 1.0, 0.5)},
			{"shape": "sphere", "radius": 0.07, "offset": Vector3(0.2, 0.05, 0), "color": Color(1, 0.5, 0.1), "nocol": true},
		], "mass": 30.0, "value": 600, "fragility": 5.0}, "x": 5.5, "y": 0.31, "z": 1.2, "up": true, "fp": Vector2(1.0, 0.5)},
	]
	return out


func _furnish(t: int) -> void:
	var s := _s(t)
	var f := s * HOUSE_FRONT
	var fy := FLOOR_Y
	var plan: Array = furnish_plan.get("items", [])   # [] = the classic house
	var defs := _defs()
	for k in defs.size():
		var e: Dictionary = defs[k]
		var at: Dictionary = plan[k] if not plan.is_empty() else e
		var yaw := float(at.get("yaw", 0.0))
		if t == 0 and not plan.is_empty():
			yaw = rad_to_deg(Seeded.yaw_mirror_z(deg_to_rad(yaw)))   # RED's house is BLUE's mirrored across the street
		var y: float = (FLOOR2_Y if bool(at.up) else FLOOR_Y) + float(e.y)
		_add(t, e.name, e.d, Vector3(float(at.x), y, f + s * float(at.z)), yaw)
	# Grandma, asleep in her recliner in the living room. She's coming too.
	var chair := Color(0.45, 0.3, 0.25)
	var g = game.spawn("prop", Vector3(-0.5, fy + 0.26, f + s * 3.4), {"parts": [
		{"size": Vector3(1.0, 0.5, 1.0), "color": chair},
		{"size": Vector3(1.0, 1.0, 0.25), "offset": Vector3(0, 0.6, 0.45), "color": chair.darkened(0.1)},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 1.02, 0.08), "color": Color(1.0, 0.82, 0.7), "nocol": true},
	], "mass": 60.0, "fragility": 0.0, "friction": 0.5, "label_h": 1.5, "value": 1500, "name": "Grandma",
		"status": ["Grandma\nzzz", "GRANDMA\n!!! AWAKE !!!"],
		"model": "furniture/loungeChair", "model_yaw": 180.0 if s < 0 else 0.0,
		"extra": [{"name": "characters/character-female-f", "pos": Vector3.ZERO, "h": 1.45, "yaw": 180.0 if s < 0 else 0.0, "anim": "sit"}]})
	props.append(g.eid)
	origin[g.eid] = t
	total[t] += 1500
	grandmas[g.eid] = {"team": t, "annoy": 0.0, "awake": 0.0, "slap": 0.0, "wakeups": 0}


func _add(t: int, pname: String, d: Dictionary, pos: Vector3, yaw := 0.0) -> void:
	if LOOKS.has(pname) and not d.has("model"):
		d["model"] = LOOKS[pname]
	var p := furniture(pname, d, pos, yaw)
	props.append(p.eid)
	origin[p.eid] = t
	total[t] += int(d["value"])


# ------------------------------------------------------------------ seeded furnishing (server; pure data first)
# One plan per match from the seed: every movable item gets a room (living / kitchen downstairs, bedroom / bath
# upstairs) and a spot + quarter turn in it. Both houses get the same plan, mirrored across the street by the
# `s` sign in _furnish (so both teams' stuff is worth the same and is as far from the truck). House-space:
# x as in the world, z = metres into the house from its front wall. Validator: _check_plan(). Lab movers_procgen.

## Rooms (house space): the floor rect each room's furniture may use, upstairs or not, the door it's reached by.
const ROOMS := {
	"living": {"up": false, "rect": Rect2(-3.9, 0.2, 10.2, 4.1)},
	"kitchen": {"up": false, "rect": Rect2(-3.9, 4.7, 10.2, 4.1)},
	"bedroom": {"up": true, "rect": Rect2(-3.5, 4.7, 9.8, 4.1)},
	"bath": {"up": true, "rect": Rect2(-3.5, 0.2, 9.8, 4.1)},
}
const ROOM_IDS := ["living", "kitchen", "bedroom", "bath"]
const FRONT_DOOR := 1.4      # m (the front wall's gap)
const KITCHEN_DOOR := 1.2
const STAIR_W := 2.2
const DOOR_MARGIN := 0.2     # an item's smallest side must be this much under the door
const STAIR_MASS := 70.0     # kg: heavier things don't go upstairs (the piano)
const ITEM_GAP := 0.15
const PLAN_TRIES := 8
## Kept clear (house space, [upstairs, rect]): the front door, both ends of the stairs (down and up), the kitchen
## door (both sides).
const KEEP_CLEAR := [[false, Rect2(-1.1, 0.0, 2.2, 1.8)], [false, Rect2(-4.1, 0.2, 1.6, 2.0)], [false, Rect2(-4.1, 6.2, 1.6, 2.6)],
	[false, Rect2(2.4, 3.4, 1.6, 2.2)], [true, Rect2(-3.7, 0.2, 1.4, 1.6)], [true, Rect2(-3.7, 6.8, 1.7, 2.0)]]

var level_seed := 0          # 0 = the classic house (LevelSeed prefix "movers"; server only: props are entities)
var furnish_plan := {}       # {"items": [per _defs() entry: {"x", "z", "up", "yaw", "room"}]} or {} = classic


## Can this item go in that room? Its smallest side through the front door (and the kitchen door), and up
## the stairs (width, and not too heavy to carry up).
static func _fits(e: Dictionary, room: String) -> bool:
	var fp: Vector2 = e.fp
	var mn := minf(fp.x, fp.y)
	if mn > FRONT_DOOR - DOOR_MARGIN:
		return false
	if room == "kitchen" and mn > KITCHEN_DOOR - DOOR_MARGIN:
		return false
	if bool(ROOMS[room].up) and (mn > STAIR_W - DOOR_MARGIN or float(e.d.mass) > STAIR_MASS):
		return false
	return true


## The floor rect an item covers (house space) at (x, z) with a quarter turn yaw (degrees).
static func _foot(fp: Vector2, x: float, z: float, yaw: float) -> Rect2:
	var sz := fp if int(round(absf(yaw) / 90.0)) % 2 == 0 else Vector2(fp.y, fp.x)
	return Rect2(Vector2(x, z) - sz * 0.5, sz)


static func _room_of(e: Dictionary) -> String:
	var z: float = e.z
	if bool(e.up):
		return "bedroom" if z > HOUSE_DEPTH * 0.5 else "bath"
	return "kitchen" if z > HOUSE_DEPTH * 0.5 else "living"


## {"plan": {"items": [...]} or {} (classic), "tries", "fallback", "why"}.
static func _plan(s: int) -> Dictionary:
	var defs := _defs()
	var why := ""
	for attempt in PLAN_TRIES:
		var r := Seeded.new(s, ["movers", attempt])
		var items := _gen_plan(r, defs)
		if items.is_empty():
			why = "an item found no room"
			continue
		var p := {"items": items}
		why = _check_plan(p, defs)
		if why == "":
			return {"plan": p, "tries": attempt + 1, "fallback": false, "why": ""}
	return {"plan": {}, "tries": PLAN_TRIES, "fallback": true, "why": why}


static func _gen_plan(r, defs: Array) -> Array:
	var items: Array = []
	items.resize(defs.size())
	var placed: Array = []   # [upstairs, rect]
	for k in defs.size():
		var e: Dictionary = defs[k]
		if bool(e.get("pin", false)):
			items[k] = {"x": e.x, "z": e.z, "up": e.up, "yaw": 0.0, "room": _room_of(e)}
			placed.append([bool(e.up), _foot(e.fp, e.x, e.z, 0.0)])
	var order: Array = r.shuffled(range(defs.size()))
	for k in order:
		var e: Dictionary = defs[k]
		if bool(e.get("pin", false)) or e.has("on"):
			continue
		var rooms: Array = r.shuffled(ROOM_IDS.filter(func(rm): return _fits(e, rm)))
		var spot := {}
		for rm in rooms:
			var up: bool = ROOMS[rm].up
			var rr: Rect2 = ROOMS[rm].rect
			for _t in 40:
				var yaw: float = r.pick([0.0, 90.0])
				var sz: Vector2 = _foot(e.fp, 0, 0, yaw).size
				if sz.x > rr.size.x or sz.y > rr.size.y:
					continue
				var x: float = r.on_grid(rr.position.x + sz.x * 0.5, rr.end.x - sz.x * 0.5, 0.1)
				var z: float = r.on_grid(rr.position.y + sz.y * 0.5, rr.end.y - sz.y * 0.5, 0.1)
				var fr := _foot(e.fp, x, z, yaw)
				if _clashes(fr, up, placed):
					continue
				spot = {"x": x, "z": z, "up": up, "yaw": yaw, "room": rm}
				placed.append([up, fr])
				break
			if not spot.is_empty():
				break
		if spot.is_empty():
			return []
		items[k] = spot
	for k in defs.size():
		if defs[k].has("on"):
			items[k] = (items[int(defs[k].on)] as Dictionary).duplicate()
	return items


static func _clashes(fr: Rect2, up: bool, placed: Array) -> bool:
	for kc in KEEP_CLEAR:
		if bool(kc[0]) == up and fr.intersects(kc[1]):
			return true
	for pl in placed:
		if bool(pl[0]) == up and fr.grow(ITEM_GAP).intersects(pl[1]):
			return true
	return false


## The validator: "" = fine, else why not. The same items and values as the classic house; each in a room it
## fits (doors, stairs); inside its room, clear of the doors / stairs and of every other item; and walkable:
## the front door, both ends of the stairs, the kitchen door and the bedroom gap all connected, every item
## with a side you can walk up to (scripts/procgen/walk.gd, a 0.35 m body).
static func _check_plan(p: Dictionary, defs: Array) -> String:
	var items: Array = p.items
	if items.size() != defs.size():
		return "the item list changed"
	var fr: Array = []
	for k in defs.size():
		var e: Dictionary = defs[k]
		var it: Dictionary = items[k]
		var rm: String = it.room
		if not ROOMS.has(rm) or bool(ROOMS[rm].up) != bool(it.up):
			return "%s: bad room" % e.name
		if bool(e.get("pin", false)):
			if absf(float(it.x) - float(e.x)) > 0.001 or absf(float(it.z) - float(e.z)) > 0.001:
				return "%s moved" % e.name
		elif not _fits(e, rm):
			return "%s doesn't fit through to the %s" % [e.name, rm]
		var f := _foot(e.fp, it.x, it.z, it.yaw)
		if e.has("on"):
			var b: Dictionary = items[int(e.on)]
			if float(b.x) != float(it.x) or float(b.z) != float(it.z) or bool(b.up) != bool(it.up):
				return "%s isn't on its %s" % [e.name, defs[int(e.on)].name]
			fr.append(null)
			continue
		if not bool(e.get("pin", false)):
			if not (ROOMS[rm].rect as Rect2).grow(0.01).encloses(f):
				return "%s sticks out of the %s" % [e.name, rm]
			for kc in KEEP_CLEAR:
				if bool(kc[0]) == bool(it.up) and f.intersects(kc[1]):
					return "%s blocks a door or the stairs" % e.name
		fr.append(f)
	for a in defs.size():
		for b in range(a + 1, defs.size()):
			if fr[a] == null or fr[b] == null or bool(items[a].up) != bool(items[b].up):
				continue
			if (defs[a].name == "Mattress" or defs[b].name == "Mattress") and (defs[a].name == "Bed Frame" or defs[b].name == "Bed Frame"):
				continue
			if (fr[a] as Rect2).intersects(fr[b]):
				return "%s overlaps %s" % [defs[a].name, defs[b].name]
	for up in [false, true]:
		var w: Walk = _floor_walk(up)
		for k in defs.size():
			if fr[k] != null and bool(items[k].up) == up:
				w.block_rect(fr[k])
		var ents: Array = [Vector2(-3.3, 1.0), Vector2(-4.8, 8.2), Vector2(3.2, 4.5)] if up \
			else [Vector2(0, 0.7), Vector2(-3.5, 1.0), Vector2(-3.5, 7.2), Vector2(3.2, 4.0), Vector2(3.2, 5.1)]
		var cut: Array = w.unreachable(ents)
		if not cut.is_empty():
			return "%s: a door / the stairs are cut off" % ("upstairs" if up else "downstairs")
		for k in defs.size():
			if fr[k] == null or bool(items[k].up) != up:
				continue
			var rc: Rect2 = fr[k]
			var c := rc.get_center()
			var hx := rc.size.x * 0.5 + 0.45
			var hz := rc.size.y * 0.5 + 0.45
			if not [c + Vector2(hx, 0), c - Vector2(hx, 0), c + Vector2(0, hz), c - Vector2(0, hz)].any(func(q): return w.is_free(q) and w.connected(ents[0], q)):
				return "%s can't be reached" % defs[k].name
	return ""


## One floor of the house as a walk grid (house space): outer walls, the stairs / stair hole, inner walls.
static func _floor_walk(up: bool) -> Walk:
	var w := Walk.new(Rect2(-6.5, 0.0, 13.0, HOUSE_DEPTH), 0.25, 0.35)
	w.snap = 0.4
	w.block_border()
	if up:
		w.block_rect(Rect2(-6.5, 0.0, 2.8, 7.4))      # the stair hole
		w.block_rect(Rect2(-4.0, 4.35, 4.0, 0.3))     # bedroom wall (wide gap east of it)
	else:
		w.block_rect(Rect2(-6.3, 0.4, 2.2, 7.0))      # the stairs
		w.block_rect(Rect2(-4.0, 4.35, 6.6, 0.3))     # kitchen wall, 1.2 m door, wall
		w.block_rect(Rect2(3.8, 4.35, 2.7, 0.3))
	return w


## Where plan item k stands in team t's house (world), and its yaw (degrees): BLUE's house is the plan, RED's
## its mirror across the street (Seeded.mirror_z / yaw_mirror_z).
func _plan_world(k: int, t: int, defs: Array) -> Array:
	var at: Dictionary = furnish_plan.items[k]
	var s := _s(t)
	var y: float = (FLOOR2_Y if bool(at.up) else FLOOR_Y) + float(defs[k].y)
	var yaw := float(at.yaw)
	if t == 0:
		yaw = rad_to_deg(Seeded.yaw_mirror_z(deg_to_rad(yaw)))
	return [Vector3(float(at.x), y, s * HOUSE_FRONT + s * float(at.z)), yaw]


## lab movers_procgen: 200 seeds through the planner + validator, twice each (determinism), and the two houses
## checked against each other (mirror images, equal value). Nothing is built.
func _lab_procgen() -> void:
	var n_seeds := 200
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--seeds="):
			n_seeds = int(str(a).substr(8))
	var defs := _defs()
	var t0 := Time.get_ticks_usec()
	var rerolls := 0
	var falls := 0
	var nondet := 0
	var bad := 0
	var unfair := 0
	var seen := {}
	var per_room := {}
	var up_value := 0.0
	var moved := 0
	var slow := 0.0
	var why := {}
	for s in range(1, n_seeds + 1):
		var ts := Time.get_ticks_usec()
		var g1 := _plan(s)
		var g2 := _plan(s)
		rerolls += int(g1.tries) - 1
		slow = maxf(slow, (Time.get_ticks_usec() - ts) / 2000.0)
		if bool(g1.fallback):
			falls += 1
			why[str(g1.why)] = int(why.get(str(g1.why), 0)) + 1
			continue
		var h := Seeded.layout_hash(g1.plan)
		if h != Seeded.layout_hash(g2.plan):
			nondet += 1
		seen[h] = true
		if _check_plan(g1.plan, defs) != "":
			bad += 1
		furnish_plan = g1.plan
		var val := [0, 0]
		for k in defs.size():
			var a := _plan_world(k, 0, defs)
			var b := _plan_world(k, 1, defs)
			if (Seeded.mirror_z(a[0] as Vector3) as Vector3).distance_to(b[0]) > 0.001 or absf(angle_difference(Seeded.yaw_mirror_z(deg_to_rad(b[1])), deg_to_rad(a[1]))) > 0.001:
				unfair += 1
			val[0] += int(defs[k].d.value)
			val[1] += int(defs[k].d.value)
			var rm: String = furnish_plan.items[k].room
			per_room[rm] = int(per_room.get(rm, 0)) + 1
			if bool(furnish_plan.items[k].up):
				up_value += float(defs[k].d.value)
			if rm != _room_of(defs[k]):
				moved += 1
		if val[0] != val[1]:
			unfair += 1
	furnish_plan = {}
	var ok := maxi(n_seeds - falls, 1)
	var total := 0.0
	for e in defs:
		total += float(e.d.value)
	lab_m = {"seeds": n_seeds, "rerolls": rerolls, "fallbacks": falls, "fallback_why": why, "nondeterministic": nondet,
		"failed_validator": bad, "unfair": unfair, "distinct": seen.size(), "items_per_room": per_room.keys().map(func(k): return "%s %.1f" % [k, float(per_room[k]) / ok]),
		"upstairs_value_share": up_value / ok / total, "items_off_their_classic_room": float(moved) / ok,
		"ms_per_seed": (Time.get_ticks_usec() - t0) / 1000.0 / n_seeds, "slowest_seed_ms": slow, "seed0_classic": level_seed == 0 and furnish_plan.is_empty()}
	var f: Array = []
	if nondet > 0:
		f.append("%d plans differ between two runs of the same seed" % nondet)
	if bad > 0:
		f.append("%d accepted plans fail the validator" % bad)
	if unfair > 0:
		f.append("%d mismatches between the two houses" % unfair)
	if falls > n_seeds / 10:
		f.append("%d of %d seeds fell back to classic" % [falls, n_seeds])
	if seen.size() < (n_seeds - falls) * 9 / 10:
		f.append("only %d distinct plans" % seen.size())
	if not f.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	lab_report()


# ------------------------------------------------------------------ the trucks

## Is this point inside a truck's cargo bed?
func _in_bed(t: int, pos: Vector3) -> bool:
	return _in_truck(trucks[t], pos)


func _in_truck(tr, pos: Vector3) -> bool:
	if tr == null or not is_instance_valid(tr):
		return false
	var l: Vector3 = tr.global_transform.affine_inverse() * pos
	return absf(l.x) < 1.45 and l.z > -1.9 and l.z < 4.1 and l.y > -0.4 and l.y < 3.0


func _bed_spot(t: int, k: int) -> Vector3:
	return trucks[t].global_transform * Vector3(-0.8 + (k % 3) * 0.8, 1.2, 0.0 + (k / 3) * 1.2)


func _scan() -> void:
	for t in 2:
		cargo_value[t] = 0
	for id in props:
		var p = game.entities.get(id)
		if p == null or not is_instance_valid(p):
			continue
		var now := -1
		for t in 2:
			if _in_bed(t, p.global_position):
				cargo_value[t] += int(p.value * p.health)
				now = t
		_bed_sound(id, p, now)


## Sounds as furniture goes in and out of the trucks (on every peer, game.sfx): a thunk when it lands in
## a truck, plus a sneaky slide when it's the other team's stuff, or when the other team pulls it out.
func _bed_sound(id: int, p, now: int) -> void:
	var was: int = _bed_of.get(id, -2)
	_bed_of[id] = now
	if was == -2 or was == now or phase == "done":
		return
	var pos: Vector3 = p.global_position
	if now >= 0:
		game.sfx("load_thunk", pos, clampf(0.6 + float(p.mass) / 60.0, 0.6, 1.3))
		if int(origin.get(id, now)) != now:
			game.sfx("steal", pos, 0.9)
	elif was >= 0:
		var who: int = int(p.get_meta("last_toucher", 0))
		if who != 0 and int(teams.get(who, was)) != was:
			game.sfx("steal", pos, 0.9, 0.85)


# ------------------------------------------------------------------ phases

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	_grandma_tick(dt)
	_scan_t -= dt
	if _scan_t <= 0.0:
		_scan_t = 0.3
		_scan()
		_scale_strength()
	_lab_movers(dt)
	phase_t -= dt
	if phase != "done" and (left[0] or left[1]):
		_drive_tick(dt)
	match phase:
		"load":
			_leave_tick(dt)
			if phase_t <= 0.0 or _all_left():
				_start_drive()
		"drive":
			if phase_t <= 0.0 or (_team_done(0) and _team_done(1)):
				_finish()


## Small crews grip harder (review 3.1 S2): x clamp(STRENGTH_TEAM / team size, 1, 2), through player.mods.
func _scale_strength() -> void:
	for p in players():
		if p.team < 0:
			continue
		var k := clampf(STRENGTH_TEAM / maxf(1.0, team_players(p.team).size()), 1.0, 2.0)
		if absf(float(p.mods.get("strength", 1.0)) - k) > 0.001:
			p.mods["strength"] = k


func _team_done(t: int) -> bool:
	return arrived[t] >= 0.0 or team_ids(t).is_empty() or trucks[t] == null


func _all_left() -> bool:
	for t in 2:
		if not (left[t] or team_ids(t).is_empty() or trucks[t] == null):
			return false
	return true


## Is this player holding gas? (raw stick up or RT / left click; bots and autopilots send a move)
func _gas(p) -> bool:
	var inp: Dictionary = game.inputs.get(p.peer_id, {})
	if inp.has("r"):
		return -float((inp["r"] as Vector2).y) > 0.5 or (int(inp.get("b", 0)) & 2) != 0
	return (inp.get("m", Vector2.ZERO) as Vector2).length() > 0.5


## Loading: a team's own driver holding gas for LEAVE_HOLD seconds takes the truck out early.
func _leave_tick(dt: float) -> void:
	for t in 2:
		var tr = trucks[t]
		if left[t] or tr == null or not is_instance_valid(tr):
			continue
		var d = tr.driver
		# Only the truck's own team may sit in its cab (review 3.1 S3: a squatter blocked leaving early).
		if d != null and is_instance_valid(d) and d.team != t:
			tr.remove(d, true)
			d = null
		var mine: bool = d != null and is_instance_valid(d) and d.team == t
		var who: int = d.peer_id if mine else 0
		if who != _seated[t]:
			_seated[t] = who
			_leave_hold[t] = 0.0
		if mine and _gas(d):
			if _leave_hold[t] == 0.0:
				game.announce("%s LEAVING..." % TEAM_NAMES[t], true)
				game.sfx("truck_horn", tr.global_position, 1.2)
			_leave_hold[t] += dt
			if _leave_hold[t] >= LEAVE_HOLD:
				_depart(t, true)
		else:
			_leave_hold[t] = 0.0


## A team's truck hits the road: unlock it, make sure one of them drives, pull the crew into the back.
func _depart(t: int, early: bool) -> void:
	var tr = trucks[t]
	if left[t] or tr == null or not is_instance_valid(tr):
		return
	left[t] = true
	_leave_hold[t] = 0.0
	tr.locked = false
	game.sfx("truck_start", tr.global_position, 1.4)
	var crew: Array = team_players(t)
	if tr.driver != null and (not is_instance_valid(tr.driver) or tr.driver.team != t):
		if is_instance_valid(tr.driver):
			tr.remove(tr.driver, true)   # the other team's squatter gets thrown out of the cab
		else:
			tr.driver = null
	if tr.driver == null and not crew.is_empty():
		var pick = crew[randi() % crew.size()]
		if pick.vehicle != null:
			pick.vehicle.remove(pick, false)
		tr.enter(pick)
	var k := 0
	for p in crew:
		if p.vehicle == tr:
			continue
		if p.vehicle != null:
			p.vehicle.remove(p, false)
		if not _in_bed(t, p.global_position):
			respawn(p, _bed_spot(t, k))
			k += 1
	if early:
		var o := 1 - t
		if phase == "load" and not left[o] and not team_ids(o).is_empty():
			phase_t = minf(phase_t, LAST_CALL)
			game.announce("%s LEFT! %s: %d s TO LOAD" % [TEAM_NAMES[t], TEAM_NAMES[o], int(ceil(phase_t))], true)
		else:
			game.announce("%s MOVERS HIT THE ROAD!" % TEAM_NAMES[t], true)


func _start_drive() -> void:
	phase = "drive"
	phase_t = DRIVE_TIME
	var late := false
	for t in 2:
		if not left[t] and trucks[t] != null:
			_depart(t, false)
			late = true
	if late:
		game.announce("DRIVE!", true)


func _drive_tick(dt: float) -> void:
	# arrivals
	for t in 2:
		var tr = trucks[t]
		if not left[t] or tr == null or not is_instance_valid(tr) or arrived[t] >= 0.0:
			continue
		if tr.global_position.x > FINISH_X - 4.0:
			arrived[t] = _clock
			var first: bool = arrived[1 - t] < 0.0
			game.announce("%s MOVERS ARRIVED%s" % [TEAM_NAMES[t], " FIRST! (+$%d)" % FIRST_BONUS if first else ""], true)
			game.fx("poof", tr.global_position + Vector3.UP * 2, 1.5)
			game.sfx("truck_horn", tr.global_position, 1.4, 1.1)
			tr.locked = true
			_lock_cargo(t)
	# truck-on-truck ramming
	_ram_cd -= dt
	if left[0] and left[1] and trucks[0] != null and trucks[1] != null and _ram_cd <= 0.0:
		var a = trucks[0]
		var b = trucks[1]
		if a.global_position.distance_to(b.global_position) < 4.2 and (a.linear_velocity - b.linear_velocity).length() > 3.0:
			_ram_cd = 1.0
			var faster = a if a.linear_velocity.length() > b.linear_velocity.length() else b
			if faster.driver != null:
				rams[faster.driver.peer_id] = rams.get(faster.driver.peer_id, 0) + 1
			game.fx("poof", (a.global_position + b.global_position) * 0.5 + Vector3.UP, 1.2)
	# Fell off and left far behind? The moving company puts you back in the truck.
	for p in players():
		var t: int = p.team
		if t < 0 or not left[t] or trucks[t] == null or p.vehicle != null:
			continue
		var far: bool = p.global_position.distance_to(trucks[t].global_position) > 22.0
		_left_behind[p.peer_id] = float(_left_behind.get(p.peer_id, 0.0)) + dt if far else 0.0
		if _left_behind[p.peer_id] > 2.5:
			_left_behind[p.peer_id] = 0.0
			respawn(p, _bed_spot(t, randi() % 6))


## A truck that arrives is counted right then and its cargo is locked (review 3.1 S4: the late team could
## empty it): frozen in place, nobody can grab it.
func _lock_cargo(t: int) -> void:
	_scan()
	arrived_value[t] = cargo_value[t]
	for id in props:
		var p = game.entities.get(id)
		if p != null and is_instance_valid(p) and _in_bed(t, p.global_position):
			for q in players():
				if q.grab_target == p:
					q._release()
			p.set_meta("nograb", true)
			p.freeze = true


func _finish() -> void:
	phase = "done"
	_lab_movers(0.0)
	_scan()
	for t in 2:
		# arrived: what was in it at arrival; never arrived: half of what's in it now (review 3.1 S1)
		delivered[t] = arrived_value[t] if arrived[t] >= 0.0 else int(cargo_value[t] * UNARRIVED)
		if arrived[t] >= 0.0 and (arrived[1 - t] < 0.0 or arrived[t] < arrived[1 - t]):
			delivered[t] += FIRST_BONUS
	# who got the other team's stuff into their own truck
	for id in props:
		var p = game.entities.get(id)
		if p == null or not is_instance_valid(p):
			continue
		for t in 2:
			if origin.get(id, t) != t and _in_bed(t, p.global_position):
				var who: int = p.get_meta("last_toucher", 0)
				if who != 0 and teams.get(who, -1) == t:
					stolen_by[who] = stolen_by.get(who, 0) + int(p.value * p.health)
	time_left = 0.0
	if Net.lab == "movers_rules":
		_lab_rules_done()


func is_over() -> bool:
	return phase == "done" or time_left == 0.0


func on_player_fell(p) -> void:
	if p.team >= 0 and left[p.team] and trucks[p.team] != null:
		respawn(p, _bed_spot(p.team, randi() % 6))
	else:
		respawn(p, spawn_point(p.peer_id, randi() % 4))


## Client prompts: tell people what this phase wants from them. Runs on clients, where `phase` and
## `left` aren't synced, so it reads the world: a truck that has pulled away from its spot has left.
func prompt_for(p) -> String:
	if p.team < 0:
		return ""
	var tr = _truck_of(p.team)
	if tr == null:
		return ""
	if tr.global_position.x > TRUCK_X + 2.5:
		if not (int(p.net_flags) & 1) and _in_truck(tr, p.global_position):
			return "{grab} hold furniture"
		return ""
	if not (int(tr.net_flags) & 1) and p.global_position.distance_to(tr.global_position) < 2.6:   # where {use} seats you
		return "{use} drive (leave early)"
	return ""


## This team's truck on any peer (clients find it by its color).
func _truck_of(t: int):
	if trucks[t] != null and is_instance_valid(trucks[t]):
		return trucks[t]
	for v in game.vehicles():
		if is_instance_valid(v) and v.data.get("kind", "") == "movingtruck" and v.data.get("color") == TEAM_COLORS[t]:
			trucks[t] = v
			return v
	return null


# ------------------------------------------------------------------ Grandma(s)

func on_prop_jolt(prop, dv: float) -> void:
	if grandmas.has(prop.eid):
		var g: Dictionary = grandmas[prop.eid]
		if g.awake <= 0.0:
			g.annoy += (dv - 1.2) * 16.0


func _grandma_tick(dt: float) -> void:
	for id in grandmas:
		var gm: Dictionary = grandmas[id]
		var g = game.entities.get(id)
		if g == null or not is_instance_valid(g):
			continue
		if gm.awake > 0.0:
			gm.awake -= dt
			gm.slap -= dt
			# no slapping while she rides in a moving truck (review 3.1 S5: she knocked the crew off the back)
			var riding := false
			for tr in trucks:
				if tr != null and is_instance_valid(tr) and _in_truck(tr, g.global_position) and tr.linear_velocity.length() > 1.5:
					riding = true
			if gm.slap <= 0.0 and not riding:
				gm.slap = 0.7
				g.apply_central_impulse(Vector3.UP * 2.5 * g.mass)
				for p in players():
					var to: Vector3 = p.global_position - g.global_position
					if to.length() < 3.0 and p.vehicle == null:
						to.y = 0.0
						p.apply_central_impulse((to.normalized() * 6.0 + Vector3.UP * 3.0) * p.mass)
						p.knock(1.2)
			if gm.awake <= 0.0:
				g.state = 0
				gm.annoy = 0.0
				pass
		else:
			gm.annoy = maxf(0.0, gm.annoy - 7.0 * dt)
			if gm.annoy >= 100.0 and int(gm.wakeups) < GRANDMA_WAKES:
				gm.awake = 5.0
				gm.slap = 0.0
				gm.wakeups += 1
				g.state = 1
				g.value = maxi(300, g.value - 300)   # she's worth less every time you wake her
				game.announce("GRANDMA IS AWAKE", true)


# ------------------------------------------------------------------ HUD and results

## Owner HUD rule: the phase clock and a chip with what each truck is worth now (ARRIVED when it's in).
func hud() -> Dictionary:
	var parts: Array = ["LOAD" if phase == "load" else ("DRIVE" if phase == "drive" else "")]
	for t in 2:
		if team_ids(t).is_empty():
			continue
		var v: int = arrived_value[t] if arrived[t] >= 0.0 else cargo_value[t]
		parts.append("%s $%d%s" % [TEAM_NAMES[t], v, " ARRIVED" if arrived[t] >= 0.0 else ""])
	return {"title": title, "timer": phase_t, "lines": [], "chips": "  ·  ".join(PackedStringArray(parts))}


func results_text() -> String:
	if phase != "done":
		_finish()
	var lines: Array = ["MOVING DAY", ""]
	var playing: Array = []
	for t in 2:
		if not team_ids(t).is_empty():
			playing.append(t)
			lines.append("%s MOVERS delivered $%d%s" % [TEAM_NAMES[t], delivered[t],
				"  (first to arrive +$%d)" % FIRST_BONUS if arrived[t] >= 0.0 and (arrived[1 - t] < 0.0 or arrived[t] < arrived[1 - t]) else
				("  (never arrived: half pay)" if arrived[t] < 0.0 else "")])
	if playing.size() == 2 and delivered[0] != delivered[1]:
		var w := 0 if delivered[0] > delivered[1] else 1
		lines.append("")
		lines.append("%s MOVERS WIN" % TEAM_NAMES[w])
		note_all(team_ids(w), "Won Moving Day")
	elif playing.size() == 1 and delivered[playing[0]] > total[playing[0]] / 2:
		note_all(team_ids(playing[0]), "Moving Day crew")
	lines.append("")
	credit_by.clear()
	for id in props:
		var p = game.entities.get(id)
		if p != null and is_instance_valid(p):
			for t in 2:
				if _in_bed(t, p.global_position):
					var who: int = p.get_meta("last_toucher", 0)
					if who != 0:
						credit_by[who] = credit_by.get(who, 0.0) + p.value * p.health
	award(lines, credit_by, "Employee of the month: %s ($%d loaded)")
	award(lines, stolen_by, "Grand Theft Furniture: %s ($%d of the other team's stuff)")
	award(lines, rams, "Road Rage: %s (%d truck rams)")
	award(lines, damage_by, "FIRED: %s ($%d in damages)", "shame")
	lines.append(LevelSeed.label(level_seed, "Houses", "Classic houses"))
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ headless lab
## --lab=movers: skip loading, fill the red truck with boxes, autopilot it to the finish and count what's left.
## --lab=movers_ride: same, with the host standing in the back of the truck.
## --lab=movers_rules: review 3.1 in one run: a RED squatter in BLUE's cab is thrown out, small crews grip
##   harder (mods strength), Grandma wakes at most GRANDMA_WAKES times, RED's truck arrives (counted and its
##   cargo locked: frozen, nograb), BLUE's never does (half pay).
## --lab=movers_leave: Red's driver holds gas during loading: Red leaves early, the host (Red) is pulled into
##   the back, Blue (a dummy) drops to LAST_CALL seconds of loading, and Red's truck gets going.

var _lab_started := false
var _lab_boxes: Array = []
var _lab_driver = null


func _lab_movers(_dt: float) -> void:
	if not Net.lab.begins_with("movers"):
		return
	var me = game.players_by_peer.get(1)
	if me == null or trucks[0] == null:
		return
	if Net.lab == "movers_rules":
		_lab_rules(me)
		return
	if not _lab_started and _clock > 0.5:
		_lab_started = true
		teams[1] = 0
		me.team = 0
		teams[900] = 0
		_lab_driver = game.spawn("player", Vector3(0, 1.3, -6), {"peer": 900, "name": "Driver", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
		trucks[0].enter(_lab_driver)
		for k in 6:
			var b = game.spawn("prop", _bed_spot(0, k), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "fragility": 0.0, "value": 100, "name": ""})
			props.append(b.eid)
			origin[b.eid] = 0
			_lab_boxes.append(b)
		if Net.lab == "movers_ride":
			respawn(me, _bed_spot(0, 4) + Vector3.UP * 0.4)
		if Net.lab == "movers_leave":
			teams[901] = 1
			game.spawn("player", spawn_point(901, 0), {"peer": 901, "name": "Blue", "color": Color.GRAY, "team": 1, "hat": TEAM_COLORS[1]})
			return   # stay in the loading phase: the driver leaves early
		phase_t = 0.01   # load phase over: drive
		return
	if Net.lab == "movers_leave":
		if _clock > 1.5 and not left[0]:
			game.inputs[900] = {"m": Vector2(1, 0), "b": 0}   # hold gas from the driver's seat
		if left[0] and not lab_m.has("left_at"):
			lab_m["left_at"] = _clock
			lab_m["blue_load_left"] = phase_t
			lab_m["host_in_bed"] = _in_bed(0, me.global_position) or me.vehicle == trucks[0]
		if _clock > 9.0:
			lab_m["phase"] = phase
			lab_m["blue_left"] = left[1]
			lab_m["truck_x"] = trucks[0].global_position.x
			lab_m["ok"] = lab_m.has("left_at") and float(lab_m.left_at) < 3.5 and phase == "load" and not left[1] \
				and float(lab_m.blue_load_left) <= LAST_CALL + 0.1 and bool(lab_m.host_in_bed) and float(lab_m.truck_x) > TRUCK_X + 8.0
			lab_report()
			return
	if phase == "done" and lab_m.has("truck_x"):
		lab_m["arrived"] = arrived[0] >= 0.0
		lab_m["delivered"] = delivered[0]
		lab_report()
		return
	if left[0]:
		var tr = trucks[0]
		# autopilot: east, dodging the parked cars into the other lane
		var x: float = tr.global_position.x
		var want_z := -LANE
		for c in [[108.0, 1.0], [118.0, -1.0], [146.0, 1.0], [154.0, -1.0]]:
			if x > c[0] - 14.0 and x < c[0] + 3.0 and signf(c[1]) == signf(want_z):
				want_z = -want_z
		var dz: float = want_z - tr.global_position.z
		game.inputs[900] = {"m": Vector2(1, clampf(dz * 0.15, -0.5, 0.5)).normalized(), "b": 0}
		var lost := 0
		for bx in _lab_boxes:
			if not (is_instance_valid(bx) and _in_bed(0, bx.global_position)):
				lost += 1
		if lost > int(lab_m.get("_lost", 0)):
			lab_m["_lost"] = lost
			lab_m["lost_at_x"] = str(lab_m.get("lost_at_x", "")) + "%d " % int(x)
		if Net.lab == "movers_ride":
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
		lab_m["truck_x"] = tr.global_position.x
		var kept := 0
		for bx in _lab_boxes:
			if is_instance_valid(bx) and _in_bed(0, bx.global_position):
				kept += 1
		lab_m["boxes_kept"] = kept
		lab_m["host_in_bed"] = _in_bed(0, me.global_position)
		lab_m["t"] = _clock
		if arrived[0] >= 0.0 or _clock > 70.0:
			lab_m["arrived"] = arrived[0] >= 0.0
			lab_report()


func _lab_rules(me) -> void:
	if phase == "done":
		return
	if not _lab_started and _clock > 0.5:
		_lab_started = true
		teams[1] = 0
		me.team = 0
		teams[901] = 1
		game.spawn("player", spawn_point(901, 0), {"peer": 901, "name": "Blue", "color": Color.GRAY, "team": 1, "hat": TEAM_COLORS[1]})
		# a RED player climbs into BLUE's cab during loading
		trucks[1].enter(me)
		for k in 6:
			var b = game.spawn("prop", _bed_spot(0, k), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "fragility": 0.0, "value": 100, "name": ""})
			props.append(b.eid)
			origin[b.eid] = 0
			_lab_boxes.append(b)
		for k in 2:
			var b = game.spawn("prop", _bed_spot(1, k), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "fragility": 0.0, "value": 100, "name": ""})
			props.append(b.eid)
			origin[b.eid] = 1
		# Sounds: one of RED's own things and one of BLUE's (RED took it) land in RED's truck.
		_scan()
		var picked := {}
		for id in props:
			var it = game.entities.get(id)
			var o := int(origin.get(id, -1))
			if it != null and not picked.has(o) and not _lab_boxes.has(it) and int(_bed_of.get(id, -1)) < 0:
				picked[o] = true
				it.global_position = _bed_spot(0, 6 + o)
				it.linear_velocity = Vector3.ZERO
				it.set_meta("last_toucher", 1)
		_scan()
		return
	if not _lab_started:
		return
	if not lab_m.has("squatter_out") and _clock > 0.7:
		lab_m["squatter_out"] = trucks[1].driver != me
		lab_m["strength_red"] = float(me.mods.get("strength", 1.0))
		# Grandma: annoy her awake five times; she only wakes GRANDMA_WAKES times
		for id in grandmas:
			if grandmas[id].team == 0:
				for k in 5:
					grandmas[id].awake = 0.0
					grandmas[id].annoy = 150.0
					_grandma_tick(0.0)
				lab_m["grandma_wakes"] = int(grandmas[id].wakeups)
				grandmas[id].awake = 0.0
		# RED hits the road and teleports to the new houses: counted at arrival, cargo locked
		_depart(0, true)
		var xf: Transform3D = trucks[0].global_transform
		var delta := Vector3(FINISH_X - 2.0, 1.2, -LANE) - xf.origin
		for bx in _lab_boxes:
			if is_instance_valid(bx):
				bx.global_position += delta
				bx.linear_velocity = Vector3.ZERO
		xf.origin += delta
		trucks[0].global_transform = xf
		trucks[0].linear_velocity = Vector3.ZERO
		lab_m["_t_arr"] = _clock
		return
	if lab_m.has("_t_arr") and not lab_m.has("arrived_value") and arrived[0] >= 0.0:
		lab_m["arrived_value"] = arrived_value[0]
		var locked := 0
		for bx in _lab_boxes:
			if is_instance_valid(bx) and bx.freeze and bool(bx.get_meta("nograb", false)):
				locked += 1
		lab_m["locked"] = locked
		phase_t = 0.01   # loading over; then the drive: BLUE never leaves the street
	if phase == "drive" and not lab_m.has("_drive"):
		lab_m["_drive"] = true
		phase_t = 0.5
	if _clock > 12.0 and phase != "done":
		lab_m["ok"] = false
		lab_m["phase"] = phase
		lab_report()


## Called from _finish(): the movers_rules verdict.
func _lab_rules_done() -> void:
	lab_m["delivered"] = delivered.duplicate()
	lab_m["blue_cargo"] = cargo_value[1]
	lab_m["ok"] = bool(lab_m.get("squatter_out", false)) and absf(float(lab_m.get("strength_red", 0.0)) - 2.0) < 0.01 \
		and int(lab_m.get("grandma_wakes", 0)) == GRANDMA_WAKES and int(lab_m.get("locked", 0)) >= 4 \
		and delivered[0] == int(lab_m.get("arrived_value", -1)) + FIRST_BONUS and int(lab_m.get("arrived_value", 0)) >= 400 and delivered[1] == int(cargo_value[1] * UNARRIVED)
	var sfx := {}
	for e in ["load_thunk", "steal", "truck_start", "truck_horn"]:
		sfx[e] = int(Audio.tally.get(e, 0))
	lab_m["sfx"] = sfx   # loaded, stolen, the truck starting, honking out (early leave) and arriving
	lab_m["ok"] = lab_m.ok and sfx.load_thunk >= 2 and sfx.steal >= 1 and sfx.truck_start >= 1 and sfx.truck_horn >= 1
	lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Once your truck has left: its bed (where falling puts you too). Before: your own front lawn.
func unstuck_point(p) -> Vector3:
	if p.team >= 0 and left[p.team] and trucks[p.team] != null:
		return _bed_spot(p.team, randi() % 6)
	return super(p)


func debug_summary(p) -> String:
	return "phase %s, %.0f s, truck left %s" % [phase, phase_t, str(left[p.team]) if p.team >= 0 else "-"]
