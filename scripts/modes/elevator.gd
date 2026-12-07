extends "res://scripts/modes/mode.gd"
## An open elevator drops 10 floors, faster every floor. The platform grows with the crew (4x4 tiles for up
## to 4 riders, up to 7x7 for 10-16). FREE-FOR-ALL (owner, 2026-11-29: "everyone is fighting to be the last
## remaining on the elevator"): the last rider on board wins. It tilts hard toward wherever the weight is and
## riders slide downhill, so the lean is a weapon: crowd one side to tip a rival off, slap them over the edge.
## A red dot on the floor (and a gauge on the back wall) shows where the weight is pulling.
## The first floor is a SAFETY DEMO: a crash-test dummy lands on one edge, the floor tips toward it, the
## railing drops and the dummy slides off to the balcony. Then every floor something terrible happens
## (more from floor 5 down, more for big crews) and tiles crack and fall away. The last floor is a free fall
## that ends in a SLAM. Still 2+ on board at G: SUDDEN DEATH (railings gone, a tile drops every OT_CRACK s,
## the lean doubles) until one is left; after OT_MAX s the one nearest the middle wins.
## Fall off and you're a heckler: throw pies (2 hits on riders = back on, once, if you started as a rider)
## and press the DOOM buttons (world buttons) on the balcony to send hijinks down.

const EVENTS := ["BEES", "PIANO", "TILT", "EARTHQUAKE", "MARIACHI BAND", "GREASED FLOOR", "NO RAILINGS",
	"BOWLING BALL RAIN", "OVERWEIGHT", "FRIDGE DELIVERY", "WIND",
	"LOW BEAM", "TRAP DOOR", "BOUNCY FLOOR", "BEACH BALLS", "LARGE UNCLE", "THE FLOOR IS LAVA",
	"TELEPORTER MALFUNCTION", "SEESAW"]
const TILT_PER_M := 12.0   # degrees of tilt per metre of off-centre weight (one 60 kg player) on the 4x4 floor
const TILT_MAX := 26.0
const TILT_ALL := 28.0     # weight + event tilt together
const SAFE_DEG := 8.0      # the green ring: lean below this is safe
const SLIDE := 2.5         # downhill push on riders, x gravity along the slope
const BALCONY := Vector3(0, 3.2, -8.8)
const BALCONY_W := 12.0
const FLOORS := 10
const TILE := 1.3
const CRACK_TIME := 1.8    # warning before a cracked tile drops
const START_DELAY := 3.0
const DEMO_TIME := 9.0     # the first floor: the safety demo
const FREEFALL_TIME := 3.2
const SETTLE_TIME := 2.5
const CW_POS := Vector3(-8.6, 0, -13.2)   # counterweight: its spin carries the descent speed to clients
const TILE_COL := Color(0.45, 0.45, 0.5)
const CRACK_COL := Color(0.72, 0.36, 0.22)
const LAVA_COL := Color(1.0, 0.3, 0.05)
const GAUGE_POS := Vector3(-3.3, 1.75, -7.0)   # hung under the balcony, facing the riders:
const DIAL_POS := Vector3(3.3, 1.75, -7.0)     # the lean gauge (left) and the floor dial (right)
const GAUGE_R := 1.05
const DOOM_X := [-3.0, 0.0, 3.0]
const DOOM_NAMES := ["DROP STUFF", "SHAKE IT", "CHAOS"]
const DOOM_POOLS := [
	["PIANO", "FRIDGE DELIVERY", "BOWLING BALL RAIN", "BEACH BALLS", "LARGE UNCLE"],
	["EARTHQUAKE", "TILT", "SEESAW", "BOUNCY FLOOR", "WIND"],
	["BEES", "MARIACHI BAND", "GREASED FLOOR", "TELEPORTER MALFUNCTION", "LOW BEAM", "THE FLOOR IS LAVA", "TRAP DOOR", "OVERWEIGHT"]]
const DOOM_CD := 12.0          # each DOOM button recharges this long
const DOOM_SHARED_CD := 8.0    # and no DOOM button works for this long after any press (review 3.2 S2)
const MAX_ACTIVE := 3          # a DOOM press waits while this many hijinks are still running
const OT_MAX := 20.0           # sudden death at G: this long, then the rider nearest the middle wins
const OT_CRACK := 0.7          # sudden death: a tile cracks this often
const SLAP_KEEP := 0.6         # riders keep this share of a slap's push (a full slap launched people off a 5 m floor)
const KO_CREDIT := 4.0         # a fall within this long of a slap or shove counts for the slapper (Bouncer)
const COMEBACK_HITS := 2
const LAVA_WARN := 1.5
const LAVA_ON := 3.0
const TRAP_WARN := 1.2
const TRAP_OPEN := 2.5
const BEAM_TIME := 3.4

var grid := 4
var half := 2.6
var floors := FLOORS        # the ride (pre-match FLOORS row: 6 / 10 / 14; clients learn it from the HUD)
var floor_n := FLOORS
var floor_t := START_DELAY
var platform_xf := Transform3D()
var tiles: Array = []        # [grid*grid] entity or null
var tile_state: Array = []   # 0 intact, 1 cracked, 2 gone, 3 trap door, 4 lava
var tile_crack_t: Array = []
var frame = null             # cables, steel frame, the green ring
var dot = null               # the red weight dot on the floor
var gauge_ball = null        # the same, on the back wall
var needle = null            # floor dial
var counterweight = null
var rails: Array = []
var rail_def: Array = []     # [size, local pos]
var rail_drop := [0.0, 0.0, 0.0, 0.0]
var rail_gone := -1
var tilt := Vector3.ZERO
var tilt_target := Vector3.ZERO
var tilt_t := 0.0
var grease_t := 0.0
var norail_t := 0.0
var wind_t := 0.0
var wind_dir := Vector3.ZERO
var alive := {}
var started_with := 0
var _begun := false
var _t := 0.0
var event_name := ""
var weight_tilt := Vector3.ZERO
var overweight_t := 0.0
var _pie_t := 0.0
var _cracks_due := 0
var _crack_at := -1.0
var _bag: Array = []
var freefall_t := -1.0       # >0 while falling, then settle
var landed := false
var settle_t := -1.0
var speed := 4.0             # descent speed (visual)
var first_off := 0
var balance_s := {}          # peer -> seconds spent counter-balancing the crowd
var tile_drops := {}         # peer -> tiles that fell out from under them
var _stripes: Array = []
var _dial: Array = []        # the floor dial's number labels (_dial_marks)
var _cw_node = null          # client: the counterweight puppet
var _vis_speed := 4.0
# safety demo
var demo := true
var _demo_step := 0
var _dummy = null
# new hijinks
var seesaw_t := 0.0
var seesaw_axis := Vector3.RIGHT
var bounce_t := 0.0
var _bounce_next := 0.0
var beam = null
var beam_t := -1.0
var beam_axis := 0
var beam_dir := 1.0
var trap_t := -1.0
var trap_tiles: Array = []
var lava_t := -1.0
var lava_tiles: Array = []
var _lava_cd := {}
var _uncles: Array = []
# hecklers
var doom_caps: Array = []
var doom_cd := [0.0, 0.0, 0.0]
var doom_presses := {}       # peer -> buttons pressed
var _prev_b := {}
var comeback_hits := {}      # peer -> pie hits on riders since falling off
var came_back := {}          # peer -> true (once per round)
var _caps_client: Array = []
var doom_shared := 0.0       # the shared DOOM cooldown
var _ev_until: Array = []    # end times of the hijinks still running (MAX_ACTIVE)
# free-for-all
var winner := 0              # the last rider on (0 = none yet)
var overtime := false        # sudden death at G
var ot_t := 0.0
var _ot_crack := 0.0
var _starters := {}          # peer -> true: rode from the start (only they can pie their way back on)
var _fell_t := {}            # peer -> when they fell (the results order; a same-moment wipe)
var _last_on := {}           # peer -> last spot on the platform
var _last_hit := {}          # victim -> [attacker, time] (slaps and shoves)
var knocked_off := {}        # peer -> riders they knocked off (Bouncer)
var _end_why := ""

# lab
var _lab_noevents := false
var _lab_dummies: Array = []
var _lab_started := false
var _lab_events := 0
var _lab_recent := ""
var _lab_floor := 0
var _lab_ev_i := 0
var _lab_ev_t := 0.0
var _last_pos := {}


## Floor size for a crew: 4x4 tiles up to 4 riders, 5x5 for 5-6, 6x6 for 7-9, 7x7 for 10-16.
static func grid_for(n: int) -> int:
	if n <= 4:
		return 4
	if n <= 6:
		return 5
	if n <= 9:
		return 6
	return 7


static func _lab_crew() -> int:
	match Net.lab:
		"elev_crowd":
			return 16
		"elev_events", "elev_mid", "elev_bots":
			return 6
		"elev_heckle", "elev_ot":
			return 3
	return 4


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server.
static func settings() -> Array:
	return [
		{"id": "floors", "label": "FLOORS", "default": FLOORS, "applies": "level", "choices": [[6, "6 FLOORS"], [10, "10 FLOORS"], [14, "14 FLOORS"]],
			"help": "How far the elevator falls. Each floor is a little faster than the last."},
		{"use": "bots"},
	]


func _init() -> void:
	_set_grid(grid_for(_lab_crew() if Net.lab.begins_with("elev") else Net.players.size()))
	cam_pitch = -42.0
	title = "ELEVATOR OF DOOM"
	blurb = "Last one on the elevator wins."
	kill_y = -3.0
	cam_fixed = true
	cam_focus = Vector3(0, 0.5, -1.0)
	cam_offset = Vector3(0, 9.5, 9.0)
	spawn_center = Vector3(0, 1.3, 0)


func _set_grid(g: int) -> void:
	grid = g
	half = g * TILE * 0.5
	cam_dist = 10.0 + (g - 4) * 1.4
	var r := half - 0.05
	rail_def = [
		[Vector3(2 * r, 1.0, 0.15), Vector3(0, 0.65, -r)],
		[Vector3(2 * r, 1.0, 0.15), Vector3(0, 0.65, r)],
		[Vector3(0.15, 1.0, 2 * r), Vector3(-r, 0.65, 0)],
		[Vector3(0.15, 1.0, 2 * r), Vector3(r, 0.65, 0)],
	]


func min_tiles() -> int:
	return maxi(5, int(grid * grid * 0.35))


## Tile centres for spawning, nearest the middle first, opposite pairs next to each other (balanced).
func _spawn_spots() -> Array:
	var rings := {}
	for i in grid * grid:
		var c := _tile_local(i)
		var d := snappedf(Vector2(c.x, c.z).length(), 0.01)
		if not rings.has(d):
			rings[d] = []
		rings[d].append(c)
	var keys := rings.keys()
	keys.sort()
	var out: Array = []
	for d in keys:
		var ring: Array = rings[d]
		ring.sort_custom(func(a, b): return atan2(a.z, a.x) < atan2(b.z, b.x))
		var n := ring.size()
		var h := n / 2
		for j in h:
			out.append(ring[j])
			out.append(ring[j + h])
		if n % 2 == 1:
			out.append(ring[n - 1])
	return out


func spawn_point(_pid: int, idx: int) -> Vector3:
	var spots := _spawn_spots()
	var v: Vector3 = spots[idx % spots.size()]
	return Vector3(v.x, 1.3, v.z)


func build_static() -> void:
	wall_in(Vector3(-9.7, -20, -13.7), Vector3(9.7, 0, 9.5), 80.0)   # hard walls: nobody leaves the map (playtest 2026-11-28)
	var shaft := Color(0.25, 0.25, 0.3)
	Build.box(self, Vector3(0.5, 60, 26), Vector3(-10, 0, -3), shaft, Vector3.ZERO, false)
	Build.box(self, Vector3(0.5, 60, 26), Vector3(10, 0, -3), shaft, Vector3.ZERO, false)
	Build.box(self, Vector3(20, 60, 0.5), Vector3(0, 0, -14), shaft.darkened(0.2), Vector3.ZERO, false)
	# Loser balcony, with the DOOM buttons at the back
	var bw := BALCONY_W
	Build.box(self, Vector3(bw, 0.4, 3.4), BALCONY + Vector3(0, -0.2, 0), Color(0.5, 0.5, 0.55))
	Build.box(self, Vector3(bw, 1.0, 0.15), BALCONY + Vector3(0, 0.5, 1.65), Color(0.6, 0.6, 0.6))
	Build.box(self, Vector3(0.15, 1.0, 3.4), BALCONY + Vector3(-bw / 2, 0.5, 0), Color(0.6, 0.6, 0.6))
	Build.box(self, Vector3(0.15, 1.0, 3.4), BALCONY + Vector3(bw / 2, 0.5, 0), Color(0.6, 0.6, 0.6))
	Build.barrier(self, Vector3(bw, 6, 0.2), BALCONY + Vector3(0, 3.0, 1.8))
	Build.model(self, "furniture/trashcan", BALCONY + Vector3(-5.4, 0, -1.1), Vector3(0, 0.8, 0))
	Build.model(self, "furniture/plantSmall1", BALCONY + Vector3(5.4, 0, -1.1), Vector3(0, 0.6, 0))
	for i in 3:
		var b := BALCONY + Vector3(DOOM_X[i], 0, -1.1)
		Build.box(self, Vector3(1.1, 0.5, 1.1), b + Vector3(0, 0.25, 0), Color(0.85, 0.75, 0.2))
		# World buttons (no pads, 2026-11-29): aim at the big red cap and click. The cap itself is the server's
		# kinematic puppet (it sits pressed in while it recharges), so the button is only the picker + outline;
		# the LED on the block's front shows its name, the seconds left, or OUT (riders can't use it).
		buttons.add(self, "doom%d" % i, self, WorldButtons.face(_cap_pos(i, false), Vector3.UP, Vector3.FORWARD),
			{"label": DOOM_NAMES[i], "visual": false, "sphere": true, "size": Vector3(0.9, 0.22, 0.9), "led": "doom%d" % i})
		buttons.led(self, "doom%d" % i, self, WorldButtons.face(b + Vector3(0, 0.25, 0.555), Vector3.BACK, Vector3.UP),
			{"size": Vector2(1.0, 0.3), "text": DOOM_NAMES[i]})
	# Under the balcony: the lean gauge (where the weight is: keep the ball in the green) and the floor dial (G = WIN).
	Build.box(self, Vector3(9.6, 0.5, 0.2), BALCONY + Vector3(0, -0.45, 1.75), Color(0.35, 0.35, 0.4), Vector3.ZERO, false)
	for x in [GAUGE_POS.x, DIAL_POS.x]:
		Build.box(self, Vector3(0.08, 0.5, 0.08), Vector3(x, GAUGE_POS.y + GAUGE_R + 0.2, GAUGE_POS.z - 0.05), Color(0.2, 0.2, 0.2), Vector3.ZERO, false)
	Build.cyl(self, GAUGE_R, 0.1, GAUGE_POS, Color(0.12, 0.12, 0.14), Vector3(90, 0, 0), false)
	Build.cyl(self, GAUGE_R * SAFE_DEG / TILT_MAX, 0.12, GAUGE_POS + Vector3(0, 0, 0.01), Color(0.25, 0.7, 0.3), Vector3(90, 0, 0), false)
	Build.label(self, "LEAN", GAUGE_POS + Vector3(0, -GAUGE_R - 0.35, 0.1), 34, Color(0.7, 1, 0.7), false)
	Build.cyl(self, GAUGE_R, 0.1, DIAL_POS, Color(0.12, 0.12, 0.14), Vector3(90, 0, 0), false)
	Build.label(self, "FLOOR", DIAL_POS + Vector3(0, -GAUGE_R - 0.35, 0.1), 34, Color(0.7, 1, 0.7), false)
	if game == null or game.is_server:
		floors = int(setting("floors")) if game != null else FLOORS
		floor_n = floors
	_dial_marks()
	# Floor stripes that scroll upward so it feels like falling (visual only, every peer animates its own,
	# at the speed the counterweight's spin reports).
	if not Net.dedicated:
		for i in 12:
			for x in [-9.7, 9.7]:
				_stripes.append(Build.box(self, Vector3(0.1, 0.3, 26), Vector3(x, -20 + i * 4.0, -3), Color(0.9, 0.75, 0.2), Vector3.ZERO, false))
			_stripes.append(Build.box(self, Vector3(19, 0.25, 0.1), Vector3(0, -20 + i * 4.0 + 2.0, -13.7), Color(0.75, 0.6, 0.15), Vector3.ZERO, false))


## The floor dial's numbers (G .. floors). A client builds them for the default ride, then again when the HUD
## says the server's FLOORS setting is another one (elev_fl).
func _dial_marks() -> void:
	for n in _dial:
		if is_instance_valid(n):
			n.queue_free()
	_dial.clear()
	for f in range(floors, -1, -1):
		var a := PI * float(f) / floors
		var txt := "G" if f == 0 else str(f)
		_dial.append(Build.label(self, txt, DIAL_POS + Vector3(cos(a), sin(a), 0) * GAUGE_R * 0.82 + Vector3(0, 0, 0.1),
			26 if f > 0 else 44, Color(0.4, 1, 0.4) if f == 0 else Color(1, 1, 1), false))


func _process(dt: float) -> void:
	if Net.dedicated:
		return
	if not game.is_server and game.hud != null and int(game.hud.last_hud.get("elev_fl", floors)) != floors:
		floors = int(game.hud.last_hud.elev_fl)
		_dial_marks()
	# Riders get the fixed overview (no crosshair); hecklers aim pies and DOOM buttons, so they get one.
	var me = game.players_by_peer.get(Net.my_id()) if multiplayer.has_multiplayer_peer() else null
	cam_fixed = not (me != null and is_instance_valid(me) and (int(me.net_flags) & 8) != 0)
	if _cw_node == null or not is_instance_valid(_cw_node):
		_cw_node = null
		for n in game.entities.values():
			if is_instance_valid(n) and n is AnimatableBody3D and absf(n.global_position.x - CW_POS.x) < 0.1 and absf(n.global_position.z - CW_POS.z) < 0.1:
				_cw_node = n
				break
	if _cw_node != null:
		_vis_speed = lerpf(_vis_speed, absf(_cw_node.global_basis.get_euler().y) * 20.0, 1.0 - exp(-4.0 * dt))
	for s in _stripes:
		s.position.y += dt * _vis_speed
		if s.position.y > 28.0:
			s.position.y -= 48.0


func server_start() -> void:
	_build_platform()
	counterweight = game.spawn("kinematic", CW_POS + Vector3(0, 8, 0), {"parts": [
		{"shape": "cyl", "radius": 0.45, "height": 2.2, "color": Color(0.35, 0.32, 0.3), "nocol": true},
		{"shape": "cyl", "radius": 0.03, "height": 30, "offset": Vector3(0, 16, 0), "color": Color(0.2, 0.2, 0.2), "nocol": true}]})
	gauge_ball = game.spawn("kinematic", GAUGE_POS + Vector3(0, 0, 0.15), {"parts": [
		{"shape": "sphere", "radius": 0.17, "color": Color(1, 0.15, 0.1), "nocol": true}]})
	needle = game.spawn("kinematic", DIAL_POS, {"parts": [
		{"size": Vector3(0.1, GAUGE_R * 0.62, 0.05), "offset": Vector3(0, GAUGE_R * 0.31, 0.12), "color": Color(1, 0.2, 0.15), "nocol": true},
		{"shape": "cyl", "radius": 0.14, "height": 0.1, "rot": Vector3(90, 0, 0), "offset": Vector3(0, 0, 0.12), "color": Color(0.9, 0.9, 0.9), "nocol": true}]})
	for i in 3:
		doom_caps.append(game.spawn("kinematic", _cap_pos(i, false), {"parts": [
			{"shape": "cyl", "radius": 0.42, "height": 0.22, "color": Color(0.95, 0.12, 0.1)}]}))


func _cap_pos(i: int, down: bool) -> Vector3:
	return BALCONY + Vector3(DOOM_X[i], 0.6 - (0.14 if down else 0.0), -1.1)


## Frame, tiles, rails and the weight dot for the current grid size (rebuilt if the crew grew before the start).
func _build_platform() -> void:
	for e in [frame, dot] + tiles + rails:
		if e != null and is_instance_valid(e):
			game.despawn(e.eid)
	tiles = []
	tile_state = []
	tile_crack_t = []
	rails = []
	var parts: Array = []
	var c := half - 0.2
	for x in [-c, c]:
		for z in [-c, c]:
			parts.append({"size": Vector3(0.06, 30, 0.06), "color": Color(0.2, 0.2, 0.2), "nocol": true, "offset": Vector3(x, 15, z)})
	# a thin steel frame under the tiles so holes read as holes
	for s in [-1, 1]:
		parts.append({"size": Vector3(2 * half + 0.1, 0.12, 0.12), "color": Color(0.3, 0.3, 0.33), "nocol": true, "offset": Vector3(0, -0.2, s * half)})
		parts.append({"size": Vector3(0.12, 0.12, 2 * half + 0.1), "color": Color(0.3, 0.3, 0.33), "nocol": true, "offset": Vector3(s * half, -0.2, 0)})
	# the green ring: keep the red dot inside it
	var rr := half * SAFE_DEG / TILT_MAX
	for k in 20:
		var a := TAU * k / 20.0
		parts.append({"size": Vector3(0.1, 0.03, rr * TAU / 20.0 * 0.8), "color": Color(0.2, 0.95, 0.3), "nocol": true,
			"offset": Vector3(cos(a) * rr, 0.17, sin(a) * rr), "rot": Vector3(0, -rad_to_deg(a), 0)})
	frame = game.spawn("kinematic", platform_xf, {"parts": parts})
	for i in grid * grid:
		tiles.append(game.spawn("kinematic", platform_xf * _tile_local(i), {"parts": [_tile_part(TILE_COL)]}))
		tile_state.append(0)
		tile_crack_t.append(0.0)
	for r in rail_def:
		rails.append(game.spawn("kinematic", platform_xf * r[1], {"parts": [{"size": r[0], "color": Color(0.85, 0.7, 0.2)}]}))
	dot = game.spawn("kinematic", platform_xf * Vector3(0, 0.18, 0), {"parts": [
		{"shape": "cyl", "radius": 0.3, "height": 0.04, "color": Color(1, 0.12, 0.08), "nocol": true},
		{"shape": "cyl", "radius": 0.12, "height": 0.05, "color": Color(1, 1, 1), "nocol": true}]})


func _tile_part(c: Color) -> Dictionary:
	return {"size": Vector3(TILE - 0.04, 0.3, TILE - 0.04), "color": c}


func _cracked_parts() -> Array:
	var dark := Color(0.15, 0.1, 0.08)
	return [_tile_part(CRACK_COL),
		{"size": Vector3(1.5, 0.02, 0.06), "offset": Vector3(0, 0.16, 0), "rot": Vector3(0, 40, 0), "color": dark, "nocol": true},
		{"size": Vector3(0.9, 0.02, 0.05), "offset": Vector3(0.2, 0.16, 0.15), "rot": Vector3(0, -55, 0), "color": dark, "nocol": true},
		{"size": Vector3(0.6, 0.02, 0.05), "offset": Vector3(-0.3, 0.16, -0.2), "rot": Vector3(0, 100, 0), "color": dark, "nocol": true}]


func _tile_local(i: int) -> Vector3:
	var o := (grid - 1) * 0.5
	return Vector3((i % grid - o) * TILE, 0, (i / grid - o) * TILE)


func _tile_at(pos: Vector3) -> int:
	var lp := platform_xf.affine_inverse() * pos
	var gx := int(floor(lp.x / TILE + grid * 0.5))
	var gz := int(floor(lp.z / TILE + grid * 0.5))
	if gx < 0 or gx >= grid or gz < 0 or gz >= grid:
		return -1
	return gz * grid + gx


func _on_platform(pos: Vector3, top := 1.8) -> bool:
	return absf(pos.x) < half + 0.2 and absf(pos.z) < half + 0.2 and pos.y > -0.5 and pos.y < top


func on_player_spawned(p) -> void:
	if _begun:
		p.eliminated = true
		respawn(p, _balcony_spot())
	else:
		alive[p.peer_id] = true


func _balcony_spot() -> Vector3:
	return BALCONY + Vector3(randf_range(-BALCONY_W / 2 + 1, BALCONY_W / 2 - 1), 1.2, 0.3)


func on_player_fell(p) -> void:
	p.gravity_scale = 1.0
	if p.eliminated:
		respawn(p, _balcony_spot())
		return
	alive.erase(p.peer_id)
	p.eliminated = true
	comeback_hits[p.peer_id] = 0
	_fell_t[p.peer_id] = _t
	_fell_floor[p.peer_id] = floor_n
	var lh: Array = _last_hit.get(p.peer_id, [])
	if not lh.is_empty() and _t - float(lh[1]) <= KO_CREDIT and int(lh[0]) != p.peer_id:
		bump(knocked_off, int(lh[0]))
	if Net.lab != "":
		print("ELEV fell %d t=%.1f floor=%d events=%s tiles=%d at=%s" % [p.peer_id, _t, floor_n, _lab_recent.replace(" ", "_"), intact_tiles(), _last_pos.get(p.peer_id, Vector3.ZERO).snapped(Vector3.ONE * 0.1)])
	if first_off == 0 and _begun:
		first_off = p.peer_id
	game.announce("%s OUT" % p.pname)
	respawn(p, _balcony_spot())


func on_prop_fell(prop) -> void:
	if prop == _dummy:
		_dummy = null
	_uncles.erase(prop)
	game.despawn(prop.eid)


func _riders() -> Array:
	var out: Array = []
	for pid in alive:
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			out.append(p)
	return out


func server_tick(dt: float) -> void:
	if Net.lab.begins_with("elev") and not _lab_started:
		if not game.players_by_peer.has(1):
			return
		_lab_started = true
		_lab_setup()
	_lab_tick_elev(dt)   # first: the host's lab inputs must be in place before the buttons are read
	_tick(dt)


func _tick(dt: float) -> void:
	_t += dt
	if not _begun:
		if alive.is_empty():
			return  # wait for someone to ride
		_begun = true
		started_with = alive.size()
		for pid in alive:
			_starters[pid] = true
		if grid_for(started_with) > grid:
			# more riders joined than the floor was built for: build a bigger one under them
			_set_grid(grid_for(started_with))
			_build_platform()
			var spots := _spawn_spots()
			var k := 0
			for p in _riders():
				respawn(p, Vector3(spots[k % spots.size()].x, 1.3, spots[k % spots.size()].z))
				k += 1
		if demo:
			floor_t = DEMO_TIME
			game.announce("SAFETY DEMO", true)
		else:
			game.announce("GOING DOWN", true)
	for pid in alive.keys():
		if not game.players_by_peer.has(pid):
			alive.erase(pid)  # disconnected
		elif game.players_by_peer[pid].global_position.y > -0.3:
			_last_pos[pid] = game.players_by_peer[pid].global_position
	_check_winner()
	if winner != 0:
		return
	# no slapping on the first floor (the start / the safety demo): the fight starts when it goes down
	for p in players():
		p.button_mask = (-1 & ~4) if (floor_n == floors and alive.has(p.peer_id)) else -1

	_move_platform(dt)
	_tick_tiles(dt)
	_tick_hazards(dt)
	_tick_hecklers(dt)
	if demo and floor_n == floors:
		_tick_demo()

	# Hecklers get pies.
	_pie_t -= dt
	if _pie_t <= 0.0:
		_pie_t = 2.0
		if alive.size() < started_with:
			stock_pies(BALCONY + Vector3(0, 0.1, 0.6), clampi(started_with - alive.size() + 3, 4, 10), BALCONY_W * 0.4)

	if freefall_t > 0.0:
		_tick_freefall(dt)
		return
	if settle_t > 0.0:
		settle_t -= dt
		if settle_t <= 0.0 and alive.size() >= 2:
			_start_overtime()
		return
	if overtime:
		_tick_overtime(dt)
		return
	if landed:
		return

	floor_t -= dt
	if floor_t <= 0.0:
		floor_n -= 1
		var k := floors - floor_n   # floors passed: 1..floors
		speed = 4.0 + k * 1.6
		if floor_n <= 0:
			_start_freefall()
			return
		floor_t = floor_time(k)
		game.announce("FLOOR %d" % floor_n)
		game.sfx("ding", DIAL_POS, 1.2, 1.0 + k * 0.03)   # the floor bell
		if _dummy != null and is_instance_valid(_dummy):
			_send_dummy_to_balcony()
		if not _lab_noevents:
			for j in events_for(k, alive.size()):
				_event()
			if k == 5:
				rail_gone = randi() % 4
				game.announce("THE DOORS ARE STUCK OPEN", true)
			if k >= 2:
				_cracks_due += 1 + (grid - 4) / 2
				_crack_at = _t + 1.5 + randf() * 1.5


# ------------------------------------------------------------------ free-for-all: the last one on wins

## The round ends the moment one rider is left (2+ started), or when everyone is gone (the last to fall wins).
func _check_winner() -> void:
	if winner != 0 or not _begun or Net.lab in ["elev_tilt", "elev_tiles", "elev_demo", "elev_heckle", "elev_events"]:
		return
	var rs := alive.keys()
	if started_with >= 2 and rs.size() == 1:
		_win(int(rs[0]), "last")
	elif rs.is_empty() and started_with >= 2:
		# a same-moment wipe: the one who fell last, then the one who was nearest the middle
		var best := 0
		for pid in _fell_t:
			if not game.players_by_peer.has(pid):
				continue
			if best == 0 or float(_fell_t[pid]) > float(_fell_t[best]) + 0.01 or (absf(float(_fell_t[pid]) - float(_fell_t[best])) <= 0.01 and _mid_d(pid) < _mid_d(best)):
				best = int(pid)
		if best != 0:
			_win(best, "wipe")
	elif started_with == 1 and landed and settle_t <= 0.0 and rs.size() == 1:
		_win(int(rs[0]), "solo")


func _mid_d(pid: int) -> float:
	var v: Vector3 = _last_pos.get(pid, Vector3.ONE * 99.0)
	return Vector2(v.x, v.z).length()


func _win(pid: int, why: String) -> void:
	winner = pid
	_end_why = why
	overtime = false
	game.announce("%s WINS" % pname_of(pid), true)
	if Net.lab != "":
		print("ELEV winner %d why=%s t=%.1f floor=%d" % [pid, why, _t, floor_n])


## Still 2+ on board at G: the floor keeps falling apart until one is left.
func _start_overtime() -> void:
	overtime = true
	ot_t = OT_MAX
	_ot_crack = 0.6
	norail_t = OT_MAX + 1.0
	game.announce("SUDDEN DEATH", true)


func _tick_overtime(dt: float) -> void:
	ot_t -= dt
	norail_t = maxf(norail_t, 1.0)
	_ot_crack -= dt
	if _ot_crack <= 0.0:
		_ot_crack = OT_CRACK * 4.0 / grid   # (faster on the bigger floors)
		_crack(_pick_tile())
	if ot_t <= 0.0:
		# time: the rider nearest the middle of the platform
		var best := 0
		for p in _riders():
			var lp: Vector3 = platform_xf.affine_inverse() * p.global_position
			var d := Vector2(lp.x, lp.z).length()
			if best == 0 or d < _ot_d:
				best = p.peer_id
				_ot_d = d
		if best != 0:
			_win(best, "closest")


var _ot_d := 0.0


func on_slap(a, b) -> void:
	if b != null and b.has_meta("is_player") and a != null and a.has_meta("is_player") and alive.has(b.peer_id):
		_last_hit[b.peer_id] = [a.peer_id, _t]
		# a slap on this small floor is a shove, not a launch: keep SLAP_KEEP of the push (the lean and the
		# slide do the rest)
		b.linear_velocity = Vector3(b.linear_velocity.x * SLAP_KEEP, minf(b.linear_velocity.y, 1.2), b.linear_velocity.z * SLAP_KEEP)


func on_shove(a, b) -> void:
	on_slap(a, b)


## How many things go wrong on floor k (1..9): one, two from floor 5, three on the last floors for big crews.
static func events_for(k: int, riders: int) -> int:
	return 1 + (1 if k >= 5 else 0) + (1 if k >= 7 and riders >= 7 else 0)


# ------------------------------------------------------------------ the safety demo (first floor)

func _tick_demo() -> void:
	var e := DEMO_TIME - floor_t
	var side := Vector3(half - 0.55, 0, 0)    # the right edge (as the camera sees it)
	if _demo_step == 0 and e >= 0.8:
		_demo_step = 1
		_dummy = game.spawn("prop", platform_xf * (side + Vector3.UP * 3.0), {"size": Vector3(0.5, 1.6, 0.4),
			"color": Color(1, 0.85, 0.2), "model": "characters/character-male-c", "mass": 110.0, "fragility": 0.0,
			"name": "", "nograb": true, "friction": 0.6, "lock_tilt": true, "ai": "dummy"})
	elif _demo_step == 1 and e >= 2.2:
		_demo_step = 2
		game.announce("IT TIPS TOWARD THE WEIGHT", true)
	elif _demo_step == 2 and e >= 4.8:
		_demo_step = 3
		game.announce("FALL OFF = YOU'RE OUT", true)
	elif _demo_step == 3 and e >= 7.2:
		_demo_step = 4
		game.announce("LAST ONE ON WINS", true)
	# the railing on the dummy's side drops and he gets shoved off
	if _demo_step >= 3 and _demo_step < 4 and _dummy != null and is_instance_valid(_dummy):
		rail_drop[3] = move_toward(rail_drop[3], 3.0, 0.2)
		var out: Vector3 = platform_xf.basis.x
		_dummy.apply_central_force((out * 5.0 - Vector3(_dummy.linear_velocity.x, 0, _dummy.linear_velocity.z)) * 4.0 * _dummy.mass)
	if _dummy != null and is_instance_valid(_dummy) and _dummy.global_position.y < -1.5:
		_send_dummy_to_balcony()


func _send_dummy_to_balcony() -> void:
	game.fx("poof", _dummy.global_position, 1.0)
	game.despawn(_dummy.eid)
	_dummy = null
	game.spawn("prop", BALCONY + Vector3(-BALCONY_W / 2 + 0.8, 0.9, -1.0), {"size": Vector3(0.5, 1.6, 0.4),
		"color": Color(1, 0.85, 0.2), "model": "characters/character-male-c", "mass": 110.0, "fragility": 0.0,
		"name": "", "nograb": true, "frozen": true})
	if Net.lab == "elev_demo":
		lab_m["dummy_on_balcony_t"] = DEMO_TIME - floor_t if floor_n == floors else 99.0


## Platform motion: rattle that grows as it speeds up, event tilts, and the tilt toward the weight.
func _move_platform(dt: float) -> void:
	tilt_t -= dt
	if seesaw_t > 0.0:
		seesaw_t -= dt
		tilt_target = seesaw_axis * deg_to_rad(13.0) * (1.0 if sin(_t * 2.4) > 0.0 else -1.0)
		tilt_t = 0.1
	if tilt_t <= 0.0 or settle_t > 0.0:
		tilt_target = Vector3.ZERO
	overweight_t = maxf(0.0, overweight_t - dt)
	var moment := Vector3.ZERO
	for n in game.entities.values():
		if not is_instance_valid(n) or not (n is RigidBody3D) or n.freeze:
			continue
		var pos: Vector3 = n.global_position
		if absf(pos.x) > half + 0.1 or absf(pos.z) > half + 0.1 or pos.y < -0.5 or pos.y > 3.0:
			continue
		if n.has_meta("is_player") and n.eliminated:
			continue
		moment += Vector3(pos.x, 0, pos.z) * (n.mass / 60.0)
	# A bigger floor has longer levers: scale so one rider at the edge leans it the same on every size.
	# grease already makes you slide on any slope, so the platform leans less while it lasts
	var gain := TILT_PER_M * (2.6 / half) * (2.0 if overweight_t > 0.0 or overtime else 1.0) * (0.5 if grease_t > 0.0 else 1.0) / 3.0
	if settle_t > 0.0:
		gain = 0.0   # (review 3.2 S5: no lean and no slide during the 2.5 s settle after the SLAM)
	var wt := Vector3(deg_to_rad(clampf(moment.z * gain, -TILT_MAX, TILT_MAX)), 0, deg_to_rad(clampf(-moment.x * gain, -TILT_MAX, TILT_MAX)))
	weight_tilt = weight_tilt.lerp(wt, 1.0 - exp(-3.0 * dt))
	tilt = tilt.lerp(tilt_target, 1.0 - exp(-3.0 * dt))
	var t_all := tilt + weight_tilt
	t_all.x = clampf(t_all.x, -deg_to_rad(TILT_ALL), deg_to_rad(TILT_ALL))
	t_all.z = clampf(t_all.z, -deg_to_rad(TILT_ALL), deg_to_rad(TILT_ALL))
	var amp := 1.0 + minf(speed, 20.0) * 0.06
	var shake := Vector3(sin(_t * 37.0) * 0.02, sin(_t * 23.0) * 0.03, cos(_t * 31.0) * 0.02) * amp
	platform_xf = Transform3D(Basis.from_euler(t_all), shake)
	frame.global_transform = platform_xf
	# the weight dot: where the crew's weight is pulling, out to the edge at full lean
	var lean := Vector2(-rad_to_deg(weight_tilt.z), rad_to_deg(weight_tilt.x)) / TILT_MAX
	dot.global_transform = platform_xf * Transform3D(Basis(), Vector3(lean.x * (half - 0.35), 0.18, lean.y * (half - 0.35)))
	gauge_ball.global_position = GAUGE_POS + Vector3(lean.x * GAUGE_R * 0.85, -lean.y * GAUGE_R * 0.85, 0.15)
	# the floor dial: the needle creeps from this floor toward the next one, G at the end
	var fdur := floor_time(floors - floor_n) if floor_n < floors else (DEMO_TIME if demo and _begun else START_DELAY)
	var dial_f := float(floor_n - 1) + clampf(floor_t / maxf(fdur, 0.1), 0.0, 1.0)
	if freefall_t > 0.0 or landed:
		dial_f = 0.0
	var ang := PI * clampf(dial_f, 0.0, floors) / floors
	needle.global_transform = Transform3D(Basis(Vector3.BACK, ang - PI / 2), DIAL_POS)
	norail_t = maxf(0.0, norail_t - dt)
	for i in 4:
		var want := 3.0 if (norail_t > 0.0 or i == rail_gone) else 0.0
		if not (demo and floor_n == floors and i == 3 and _demo_step == 3):
			rail_drop[i] = move_toward(rail_drop[i], want, dt * 6.0)
		rails[i].global_transform = platform_xf * Transform3D(Basis(), rail_def[i][1] + Vector3.DOWN * rail_drop[i])
	counterweight.global_transform = Transform3D(Basis(Vector3.UP, minf(speed, 60.0) / 20.0), CW_POS + Vector3(0, 8.0 + sin(_t * 0.3) * 3.0, 0))
	# Riders slide downhill: the player controller would otherwise hold any slope.
	var up := platform_xf.basis.y
	var downhill := Vector3.DOWN - up * up.dot(Vector3.DOWN)
	# the safety demo only teaches: riders slide a little while it tips, not at all while the railing is down
	var slide := 0.0 if grease_t > 0.0 or settle_t > 0.0 else SLIDE
	if demo and floor_n == floors:
		slide *= 0.4 if _demo_step < 3 else 0.0
	for p in _riders():
		if _on_platform(p.global_position) and p.vehicle == null:
			p.apply_central_force(downhill * 9.8 * slide * p.mass)
	# Counter-balancing award: standing on the opposite side of where the weight is.
	if moment.length() > 0.8:
		for p in _riders():
			if Vector3(p.global_position.x, 0, p.global_position.z).dot(moment) < -0.5:
				balance_s[p.peer_id] = balance_s.get(p.peer_id, 0.0) + dt


func _tick_tiles(dt: float) -> void:
	if _cracks_due > 0 and _crack_at >= 0.0 and _t >= _crack_at:
		_cracks_due -= 1
		_crack_at = _t + 0.9
		_crack(_pick_tile())
	var trap_ang := 0.0
	if trap_t >= 0.0:
		trap_t += dt
		var o := trap_t - TRAP_WARN
		trap_ang = clampf(minf(o / 0.35, (TRAP_OPEN + 0.5 - o) / 0.5), 0.0, 1.0) * deg_to_rad(100.0)
		if trap_t >= TRAP_WARN + TRAP_OPEN + 0.5:
			trap_t = -1.0
			for i in trap_tiles:
				if tile_state[i] == 3:
					tile_state[i] = 0
					_flag(i, false)
			trap_tiles.clear()
	if lava_t >= 0.0:
		lava_t += dt
		if lava_t - dt < LAVA_WARN and lava_t >= LAVA_WARN:
			for i in lava_tiles:
				if tile_state[i] == 4:
					_reskin(i, [_tile_part(LAVA_COL)])
			game.announce("HOT HOT HOT", true)
		if lava_t >= LAVA_WARN + LAVA_ON:
			lava_t = -1.0
			for i in lava_tiles:
				if tile_state[i] == 4:
					tile_state[i] = 0
					_reskin(i, [_tile_part(TILE_COL)])
			lava_tiles.clear()
	for i in tiles.size():
		match tile_state[i]:
			0, 4:
				var jit := Vector3.ZERO
				if tile_state[i] == 4 and lava_t < LAVA_WARN:
					jit = Vector3(0, absf(sin(_t * 30.0 + i)) * 0.04, 0)
				tiles[i].global_transform = platform_xf * Transform3D(Basis(), _tile_local(i) + jit)
			1:
				tile_crack_t[i] -= dt
				var k: float = 1.0 - tile_crack_t[i] / CRACK_TIME
				var jit := Vector3(sin(_t * 61.0 + i), 0, cos(_t * 53.0 + i)) * 0.03 * k
				var sag := Basis.from_euler(Vector3(sin(_t * 40.0) * 0.04 * k, 0, cos(_t * 47.0) * 0.04 * k))
				tiles[i].global_transform = platform_xf * Transform3D(sag, _tile_local(i) + jit + Vector3.DOWN * 0.12 * k)
				if tile_crack_t[i] <= 0.0:
					_drop_tile(i)
			3:
				# a trap door: shakes while it warns, then swings down on its hinge (the tile's -z edge)
				var c := _tile_local(i)
				var hinge := c + Vector3(0, 0, -TILE * 0.5)
				var sh := Vector3(sin(_t * 50.0 + i), 0, 0) * 0.03 if trap_t < TRAP_WARN else Vector3.ZERO
				var xf := Transform3D(Basis(), hinge) * Transform3D(Basis(Vector3.RIGHT, trap_ang), c - hinge + sh)
				tiles[i].global_transform = platform_xf * xf


func _flag(i: int, on: bool) -> void:
	if tiles[i] == null:
		return
	tiles[i].net_flags = 1 if on else 0
	if not Net.dedicated:
		tiles[i]._tint()


func _reskin(i: int, parts: Array) -> void:
	var xf: Transform3D = tiles[i].global_transform
	game.despawn(tiles[i].eid)
	tiles[i] = game.spawn("kinematic", xf, {"parts": parts})
	if grease_t > 0.0:
		tiles[i].set_slippery(true)


func intact_tiles() -> int:
	var n := 0
	for s in tile_state:
		if s == 0 or s >= 3:
			n += 1
	return n


## Which tile cracks next: usually one somebody is standing on (move!), otherwise the outer ring first.
func _pick_tile() -> int:
	if intact_tiles() <= (1 if overtime else min_tiles()):
		return -1
	var under: Array = []
	for p in _riders():
		var t := _tile_at(p.global_position)
		if t >= 0 and tile_state[t] == 0:
			under.append(t)
	if not under.is_empty() and randf() < 0.6:
		return under[randi() % under.size()]
	var outer: Array = []
	var inner: Array = []
	for i in tiles.size():
		if tile_state[i] != 0:
			continue
		var gx := i % grid
		var gz := i / grid
		if gx == 0 or gz == 0 or gx == grid - 1 or gz == grid - 1:
			outer.append(i)
		else:
			inner.append(i)
	var pool := outer if not outer.is_empty() else inner
	return pool[randi() % pool.size()] if not pool.is_empty() else -1


func _crack(i: int) -> void:
	if i < 0 or tile_state[i] != 0:
		return
	tile_state[i] = 1
	tile_crack_t[i] = CRACK_TIME
	_reskin(i, _cracked_parts())
	game.fx("poof", tiles[i].global_position + Vector3.UP * 0.2, 0.5)


func _drop_tile(i: int) -> void:
	tile_state[i] = 2
	var xf: Transform3D = tiles[i].global_transform
	for p in _riders():
		if _tile_at(p.global_position) == i:
			tile_drops[p.peer_id] = tile_drops.get(p.peer_id, 0) + 1
	game.despawn(tiles[i].eid)
	tiles[i] = null
	game.spawn("prop", xf, {"parts": [_tile_part(CRACK_COL)], "mass": 40.0, "fragility": 0.0, "life": 3.0,
		"nograb": true, "name": "", "vel": Vector3.DOWN * 2.0})
	game.fx("impact_heavy", xf.origin, 1.0)


func _set_grease(on: bool) -> void:
	for t in tiles:
		if t != null:
			t.set_slippery(on)


func _tick_hazards(dt: float) -> void:
	if grease_t > 0.0:
		grease_t -= dt
		if grease_t <= 0.0:
			_set_grease(false)
	if wind_t > 0.0:
		wind_t -= dt
		var gust := 0.6 + 0.4 * sin(_t * 3.0)
		for p in _riders():
			p.apply_central_force(wind_dir * (2.0 if grease_t > 0.0 else 5.0) * gust * p.mass)
	if bounce_t > 0.0:
		bounce_t -= dt
		_bounce_next -= dt
		if _bounce_next <= 0.0:
			_bounce_next = 1.1
			game.fx("poof", platform_xf.origin, 1.5)
			for p in _riders():
				if _on_platform(p.global_position, 1.4) and p.linear_velocity.y < 1.0:
					var side := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)) * 1.2
					p.apply_central_impulse((Vector3.UP * 6.5 + side) * p.mass)
	if beam_t >= 0.0:
		beam_t += dt
		var k := clampf((beam_t - 0.9) / BEAM_TIME, 0.0, 1.0)   # sits at the edge for a moment first
		var s := lerpf(-half - 0.6, half + 0.6, k) * beam_dir
		var lp := Vector3(s, 0.45, 0) if beam_axis == 0 else Vector3(0, 0.45, s)
		beam.global_transform = platform_xf * Transform3D(Basis(Vector3.UP, 0.0 if beam_axis == 0 else PI / 2), lp)
		if beam_t >= BEAM_TIME + 1.2:
			game.despawn(beam.eid)
			beam = null
			beam_t = -1.0
	if lava_t >= LAVA_WARN:
		for p in _riders():
			var t := _tile_at(p.global_position)
			if t >= 0 and lava_tiles.has(t) and tile_state[t] == 4 and _on_platform(p.global_position, 1.3) and _t >= _lava_cd.get(p.peer_id, 0.0):
				_lava_cd[p.peer_id] = _t + 0.8
				var away := -Vector3(_tile_local(t).x, 0, _tile_local(t).z).normalized()
				p.apply_central_impulse((Vector3.UP * 6.0 + away * 2.5) * p.mass)
				p.knock(0.4)
				game.fx("poof", p.global_position, 0.6)
	# Large Uncle shuffles toward the low side of the floor (he does not care about your balance)
	for u in _uncles.duplicate():
		if not is_instance_valid(u):
			_uncles.erase(u)
			continue
		var up := platform_xf.basis.y
		var downhill := Vector3.DOWN - up * up.dot(Vector3.DOWN)
		downhill.y = 0.0
		var want: Vector3 = downhill.normalized() * 1.1 if downhill.length() > 0.02 else -Vector3(u.global_position.x, 0, u.global_position.z).normalized() * 0.6
		var hv := Vector3(u.linear_velocity.x, 0, u.linear_velocity.z)
		if _on_platform(u.global_position, 2.5):
			u.apply_central_force((want - hv) * 3.0 * u.mass)


func _start_freefall() -> void:
	freefall_t = FREEFALL_TIME
	_lab_recent = "FREEFALL"
	speed = 45.0
	game.announce("THE CABLE SNAPPED! FREE FALL!", true)
	for p in _riders():
		p.gravity_scale = 0.45
	game.fx("boom", Vector3(0, 9, -12), 1.0)


func _tick_freefall(dt: float) -> void:
	freefall_t -= dt
	# drifting around in near-zero g, the platform yawing on its broken cable
	if randf() < dt * 1.5:
		tilt_target = Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized() * deg_to_rad(8.0)
		tilt_t = 1.0
	if freefall_t <= 0.0:
		freefall_t = -1.0
		landed = true
		settle_t = SETTLE_TIME
		speed = 0.0
		game.announce("SLAM!", true)
		game.fx("boom", Vector3(0, -0.5, 0), 2.0)
		tilt_target = Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized() * deg_to_rad(8.0)
		tilt_t = 0.5
		_lab_recent = "SLAM"
		for p in _riders():
			p.gravity_scale = 1.0
			var side := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
			p.apply_central_impulse((side * 1.0 + Vector3.DOWN * 3.0) * p.mass)


func _next_event() -> String:
	if _bag.is_empty():
		_bag = EVENTS.duplicate()
		_bag.shuffle()
	var e: String = _bag.pop_back()
	if e == event_name and _bag.size() > 0:
		_bag.push_front(e)
		e = _bag.pop_back()
	return e


## Riders standing on the floor (not already sliding off or falling).
func _standing() -> Array:
	return _riders().filter(func(p): return _on_platform(p.global_position, 1.6) and p.global_position.y > 0.4 and p.linear_velocity.y > -2.0)


func _rnd_on(margin := 0.6) -> Vector3:
	var r := half - margin
	return Vector3(randf_range(-r, r), 0, randf_range(-r, r))


func _event(forced := "", dur_cap := 99.0) -> String:
	var e := forced if forced != "" else _next_event()
	# hijinks that need something to work on
	if e == "TELEPORTER MALFUNCTION" and _standing().size() < 2:
		e = "BEES"
	if (e == "TRAP DOOR" and trap_t >= 0.0) or (e == "THE FLOOR IS LAVA" and lava_t >= 0.0) or (e == "LOW BEAM" and beam != null):
		e = "BOWLING BALL RAIN"
	_lab_events += 1
	_lab_recent = e if _lab_recent == "" or _lab_floor != floor_n else _lab_recent + "+" + e
	_lab_floor = floor_n
	event_name = e
	if forced == "":
		game.announce(e, true)
	var dur := minf(floor_t + 1.0, dur_cap)
	_ev_until.append(_t + minf(dur, 6.0))
	match e:
		"BEES":
			for i in 6 + grid:
				game.spawn("prop", _rnd_on(0.8) + Vector3.UP * (3.0 + randf() * 2.0), {
					"shape": "sphere", "radius": 0.15, "color": Color(1, 0.85, 0.1), "mass": 0.5,
					"ai": "bee", "gravity": 0.0, "damp": 2.0, "life": dur + 2.0, "fragility": 0.0, "name": ""})
		"PIANO":
			game.spawn("prop", _rnd_on(1.1) + Vector3.UP * 12, {"parts": [
				{"size": Vector3(1.5, 1.2, 0.6), "color": BLACK},
				{"size": Vector3(1.5, 0.06, 0.25), "offset": Vector3(0, 0.1, -0.42), "color": WHITE},
			], "mass": 200.0, "life": dur, "fragility": 0.0, "name": ""})
		"TILT":
			tilt_target = Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized() * deg_to_rad(14.0)
			tilt_t = 2.5
		"EARTHQUAKE":
			var dir := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
			for p in _riders():
				p.apply_central_impulse((dir * 3.5 + Vector3.UP * 1.5) * p.mass)
				p.knock(0.6)
		"MARIACHI BAND":
			var who := ["characters/character-male-a", "characters/character-female-b", "characters/character-male-d", "characters/character-female-e"]
			for i in 4 + (grid - 4):
				game.spawn("prop", _rnd_on(0.8) + Vector3.UP * 2.5, {"parts": [
					{"size": Vector3(0.45, 1.1, 0.35), "color": Color(0.9, 0.3, 0.2)},
				], "model": who[i % who.size()], "mass": 10.0, "ai": "hop", "life": dur + 3.0, "bounce": 0.3, "fragility": 0.0, "name": ""})
		"GREASED FLOOR":
			grease_t = minf(dur, 5.0)
			_set_grease(true)
		"NO RAILINGS":
			norail_t = dur
		"OVERWEIGHT":
			overweight_t = dur
			game.announce("BALANCE IT OR ELSE")
		"BOWLING BALL RAIN":
			for i in 3 + grid / 2:
				game.spawn("prop", _rnd_on(0.6) + Vector3.UP * (8.0 + i * 1.5), {
					"shape": "sphere", "radius": 0.3, "color": Color(0.15, 0.1, 0.3), "mass": 12.0,
					"life": dur + 2.0, "bounce": 0.2, "fragility": 0.0, "name": ""})
		"FRIDGE DELIVERY":
			# 120 kg on one edge: twice a person. Shove it off or counter-balance it.
			var a := randi() % 4
			var r := half - 0.7
			var w := half - 1.1
			var spot: Vector3 = [Vector3(-r, 0, randf_range(-w, w)), Vector3(r, 0, randf_range(-w, w)),
				Vector3(randf_range(-w, w), 0, -r), Vector3(randf_range(-w, w), 0, r)][a]
			game.spawn("prop", spot + Vector3.UP * 7.0, {"size": Vector3(0.8, 1.7, 0.75), "color": WHITE,
				"model": "furniture/kitchenFridge", "mass": 120.0, "life": 20.0, "fragility": 0.0, "name": "", "friction": 0.9})
		"WIND":
			var ang := randf() * TAU
			wind_dir = Vector3(cos(ang), 0, sin(ang))
			wind_t = minf(dur, 6.0)
			var names := {Vector3.RIGHT: "LEFT", Vector3.LEFT: "RIGHT", Vector3.BACK: "THE BALCONY", Vector3.FORWARD: "THE FRONT"}
			var best := Vector3.RIGHT
			for d in names:
				if d.dot(wind_dir) > best.dot(wind_dir):
					best = d
			game.announce("WIND FROM %s" % names[best])
			# junk blowing through so you can see which way it goes
			for i in 5:
				game.spawn("prop", -wind_dir * (half + 3.5) + Vector3(randf_range(-2, 2), 1.0 + randf() * 2.0, randf_range(-2, 2)), {
					"size": Vector3(0.4, 0.02, 0.3), "color": Color(0.9, 0.9, 0.85), "mass": 0.3, "gravity": 0.1,
					"damp": 0.2, "life": 4.0, "fragility": 0.0, "name": "", "nograb": true, "vel": wind_dir * 7.0})
		"LOW BEAM":
			# a girder sweeps across the floor at shin height: JUMP it or get herded to one side
			beam_axis = randi() % 2
			beam_dir = 1.0 if randf() < 0.5 else -1.0
			beam_t = 0.0
			beam = game.spawn("kinematic", platform_xf * Vector3(-half * beam_dir, 0.45, 0), {"parts": [
				{"size": Vector3(0.25, 0.25, 2 * half + 0.6), "color": Color(0.95, 0.45, 0.1)},
				{"size": Vector3(0.27, 0.08, 2 * half + 0.62), "offset": Vector3(0, 0.0, 0), "color": BLACK, "nocol": true}]})
			game.announce("JUMP!")
		"TRAP DOOR":
			# the middle opens up: the one place everybody likes to stand
			var rad := TILE * (1.5 if grid >= 7 else 1.05)
			trap_tiles.clear()
			for i in tiles.size():
				var c := _tile_local(i)
				if tile_state[i] == 0 and Vector2(c.x, c.z).length() <= rad:
					trap_tiles.append(i)
					tile_state[i] = 3
					_flag(i, true)
			trap_t = 0.0
			game.announce("GET OUT OF THE MIDDLE")
		"BOUNCY FLOOR":
			bounce_t = minf(dur, 5.5)
			_bounce_next = 0.6
			game.announce("BOING BOING BOING")
		"BEACH BALLS":
			var cols := [Color(1, 0.3, 0.3), Color(0.3, 0.6, 1), Color(1, 0.9, 0.2), Color(0.4, 0.9, 0.4)]
			for i in 3 + grid / 2:
				game.spawn("prop", _rnd_on(0.8) + Vector3.UP * (5.0 + i), {"shape": "sphere", "radius": 0.6,
					"color": cols[i % cols.size()], "mass": 3.0, "bounce": 0.75, "damp": 0.1, "life": dur + 3.0,
					"fragility": 0.0, "name": ""})
		"LARGE UNCLE":
			var u = game.spawn("prop", _rnd_on(1.0) + Vector3.UP * 4.0, {"size": Vector3(0.9, 1.9, 0.7),
				"color": Color(0.5, 0.35, 0.7), "model": "characters/character-male-e", "mass": 150.0, "fragility": 0.0,
				"name": "", "lock_tilt": true, "friction": 0.9, "ai": "uncle", "life": 25.0})
			_uncles.append(u)
			game.announce("He walks to the low side. Shove him off!")
		"THE FLOOR IS LAVA":
			# one half of the floor gets hot: everybody crowds onto the other half... and it tips
			var ax := randi() % 2
			var sg := 1.0 if randf() < 0.5 else -1.0
			lava_tiles.clear()
			for i in tiles.size():
				var c := _tile_local(i)
				var v := c.x if ax == 0 else c.z
				if tile_state[i] == 0 and v * sg > 0.1:
					lava_tiles.append(i)
					tile_state[i] = 4
					_flag(i, true)
			lava_t = 0.0
			game.announce("GET OFF THE GLOWING TILES")
		"TELEPORTER MALFUNCTION":
			# only riders standing on the floor (review 3.2 S3: not someone already falling off)
			var rs: Array = _standing()
			var spots: Array = []
			for p in rs:
				spots.append(p.global_position)
			# a full rotation: everyone ends up where somebody else was
			for i in rs.size():
				var to: Vector3 = spots[(i + 1) % rs.size()]
				game.fx("poof", rs[i].global_position, 0.7)
				respawn(rs[i], to + Vector3.UP * 0.3)
				rs[i].knock(0.3)
			game.announce("Wait, where am I?")
		"SEESAW":
			seesaw_axis = Vector3.RIGHT if randf() < 0.5 else Vector3.BACK
			seesaw_t = minf(dur, 6.0)
	return e


# ------------------------------------------------------------------ hecklers: DOOM buttons and the comeback

func _tick_hecklers(dt: float) -> void:
	doom_shared = maxf(0.0, doom_shared - dt)
	for i in 3:
		doom_cd[i] = maxf(0.0, doom_cd[i] - dt)
		doom_caps[i].global_position = _cap_pos(i, doom_cd[i] > 0.0)
		# the LED: its name when it works, the seconds until it does, a dash while it can't
		var wait := maxf(doom_cd[i], doom_shared)
		if not doom_ready() or winner != 0:
			buttons.set_led("m", "doom%d" % i, "-", Color(0.5, 0.5, 0.5))
		elif wait > 0.0:
			buttons.set_led("m", "doom%d" % i, "%d" % ceili(wait), Color(1, 0.35, 0.25))
		elif _active_events() >= MAX_ACTIVE:
			buttons.set_led("m", "doom%d" % i, "WAIT", Color(1, 0.7, 0.25))
		else:
			buttons.set_led("m", "doom%d" % i, DOOM_NAMES[i], Color(0.4, 1, 0.45))


func _active_events() -> int:
	var n := 0
	for u in _ev_until:
		if float(u) > _t:
			n += 1
	return n


func doom_ready() -> bool:
	return _begun and floor_n < floors and floor_n > 0 and freefall_t < 0.0 and not landed


func doom_free(i: int) -> bool:
	return doom_cd[i] <= 0.0 and doom_shared <= 0.0 and doom_ready() and not alive.is_empty() and _active_events() < MAX_ACTIVE and winner == 0


# World buttons (scripts/world_buttons.gd): only hecklers (out players) may press.
func button_enabled(pid: int, bid: String) -> bool:
	var p = game.players_by_peer.get(pid)
	return p != null and p.eliminated and not p.benched and doom_free(int(bid.substr(4)))


func button_lit(_bid: String) -> bool:
	var me = game.players_by_peer.get(Net.my_id())
	return me != null and is_instance_valid(me) and (int(me.net_flags) & 8) != 0


func button_refused(pid: int, bid: String, _why: String) -> void:
	var p = game.players_by_peer.get(pid)
	if p != null and not p.eliminated:
		buttons.flash(pid, "m", bid, "OUT ONLY", 1.2)


func on_button(pid: int, bid: String) -> void:
	if bid.begins_with("doom"):
		press_doom(pid, int(bid.substr(4)))


func press_doom(pid: int, i: int) -> void:
	if not doom_free(i):
		return
	doom_cd[i] = DOOM_CD
	doom_shared = DOOM_SHARED_CD
	var pool: Array = DOOM_POOLS[i]
	var e := _event(pool[randi() % pool.size()], 6.0)
	doom_presses[pid] = doom_presses.get(pid, 0) + 1
	game.announce(e, true)
	game.fx("poof", _cap_pos(i, false), 0.6)


func on_splat(prop, body) -> void:
	count_pie_hit(prop, body)
	if not body.has_meta("is_player") or not alive.has(body.peer_id):
		return
	var who: int = prop.get_meta("last_toucher", 0)
	var p = game.players_by_peer.get(who)
	if p == null or not p.eliminated or who == body.peer_id:
		return
	heckler_hit(who)


## Can this heckler still pie their way back on? (started as a rider, not back yet, floor 3 or higher)
func comeback_open(pid: int) -> bool:
	return _starters.has(pid) and not came_back.has(pid) and floor_n >= 3 and freefall_t <= 0.0 and not landed and winner == 0


## A heckler landed a pie on a rider: two of those and they jump back on (once, only players who started
## the round as riders (review 3.2 S4), and not on the last floors).
func heckler_hit(pid: int) -> void:
	if not comeback_open(pid):
		return
	comeback_hits[pid] = comeback_hits.get(pid, 0) + 1
	var p = game.players_by_peer.get(pid)
	if comeback_hits[pid] < COMEBACK_HITS or p == null:
		return
	var best := -1
	var bd := 1e9
	for i in tiles.size():
		if tile_state[i] == 0:
			var d := _tile_local(i).length()
			if d < bd:
				bd = d
				best = i
	if best < 0:
		return
	came_back[pid] = true
	p.eliminated = false
	p.gravity_scale = 1.0
	alive[pid] = true
	_fell_t.erase(pid)
	respawn(p, platform_xf * _tile_local(best) + Vector3.UP * 2.5)
	game.fx("poof", p.global_position, 1.0)
	game.announce("%s IS BACK" % p.pname, true)


func is_over() -> bool:
	if Net.lab in ["elev_tilt", "elev_tiles", "elev_demo", "elev_heckle", "elev_events"] and not lab_tl.is_empty():
		return false   # the scripted tests report themselves
	var over := winner != 0 or (_begun and alive.is_empty() and (started_with == 1 or _fell_t.is_empty()))
	if over and Net.lab in ["elev_run", "elev_crowd", "elev_mid", "elev_ot", "elev_ffa", "elev_bots"] and not lab_tl.is_empty():
		lab_m["survivors"] = alive.size()
		lab_m["landed"] = landed
		lab_m["round_s"] = _t
		lab_m["schedule_s"] = schedule_s()
		lab_m["winner"] = winner
		lab_m["why"] = _end_why
		lab_m["bouncer"] = knocked_off.duplicate()
		var ok := winner != 0 and alive.size() <= 1 or _end_why == "closest"
		if Net.lab == "elev_ot":
			ok = ok and landed and _end_why in ["last", "closest", "wipe"] and lab_m.get("_ot_seen", false)
			lab_m["overtime_ran"] = lab_m.get("_ot_seen", false)
		if Net.lab == "elev_ffa":
			ok = ok and not knocked_off.is_empty()
		if Net.lab == "elev_bots":
			# a real fight: riders last into the lower floors, knock each other off, hecklers pie and press DOOM
			lab_m["pies"] = _lab_pies
			lab_m["dooms"] = _lab_dooms
			ok = ok and int(lab_m.get("riders_at_5", 0)) >= 2 and _lab_pies >= 2 and _t > 40.0
		lab_m["ok"] = ok
		lab_report()
	return over


func hud() -> Dictionary:
	var center := ""
	if freefall_t > 0.0:
		center = "FREE FALL!"
	elif overtime:
		center = "SUDDEN DEATH"
	var fl := "G" if floor_n <= 0 else str(floor_n)
	var back := {}
	for pid in comeback_hits:
		if comeback_open(pid):
			back[pid] = comeback_hits[pid]
	return {"title": title, "timer": ot_t if overtime else -1.0, "lines": [], "center": center,
		"chips": "FLOOR %s  ·  %d ON" % [fl, alive.size()], "elev_back": back, "elev_fl": floors}


func prompt_for(p) -> String:
	if not (int(p.net_flags) & 8):
		return ""
	if int(p.net_flags) & 1:
		return ""
	# a heckler: the pie keys, and the comeback count while it's still open (S6: hidden when it isn't)
	var back: Dictionary = game.hud.last_hud.get("elev_back", {}) if game.hud != null else {}
	var k = back.get(p.peer_id, back.get(str(p.peer_id), null))
	if k != null:
		return "{grab} pie    {slap} throw    BACK ON %d/%d" % [int(k), COMEBACK_HITS]
	return "{grab} pie    {slap} throw"


func _cap_entity(i: int):
	if not doom_caps.is_empty():
		return doom_caps[i]
	if _caps_client.size() != 3 or _caps_client.any(func(c): return not is_instance_valid(c)):
		_caps_client = [null, null, null]
		for n in game.entities.values():
			if is_instance_valid(n) and n is AnimatableBody3D:
				for k in 3:
					var c := _cap_pos(k, false)
					if absf(n.global_position.x - c.x) < 0.05 and absf(n.global_position.z - c.z) < 0.05:
						_caps_client[k] = n
	return _caps_client[i]


## Everyone who rode, best first: the winner, then whoever fell last.
func finish_order() -> Array:
	var ids: Array = []
	for pid in _starters.keys() + came_back.keys():
		if not ids.has(pid) and game.players_by_peer.has(pid):
			ids.append(pid)
	ids.sort_custom(func(a, b):
		if a == winner or b == winner:
			return a == winner
		return float(_fell_t.get(a, 1e9)) > float(_fell_t.get(b, 1e9)))
	return ids


func results_text() -> String:
	for p in players():
		p.gravity_scale = 1.0
		p.button_mask = -1
	var lines: Array = []
	if winner != 0:
		var how := {"last": "the last one on", "closest": "nearest the middle when time ran out", "wipe": "the last to fall",
			"solo": "rode it all the way down"}
		lines.append("%s WINS THE ELEVATOR (%s)" % [pname_of(winner), how.get(_end_why, "")])
		note_all([winner], "Last one on the elevator")
	else:
		lines.append("NOBODY SURVIVED THE ELEVATOR (made it to floor %d)." % maxi(floor_n, 0))
	var order := finish_order()
	for i in order.size():
		var pid: int = order[i]
		var f := "" if pid == winner else "  (out at %s)" % _floor_of(pid)
		lines.append("%d. %s%s" % [i + 1, pname_of(pid), f])
	lines.append("")
	award(lines, knocked_off, "Bouncer: %s (%d riders knocked off)")
	award(lines, pie_hits, "Heckler of the day: %s (%d pies landed)")
	award(lines, doom_presses, "Agent of doom: %s (%d buttons pressed)")
	var back := {}
	for pid in came_back:
		back[pid] = 1
	award(lines, back, "Comeback kid: %s (pied their way back on)")
	if first_off != 0 and started_with > 1:
		lines.append("First off the elevator: %s" % pname_of(first_off))
		note(first_off, "First off the elevator", "shame")
	return "\n".join(PackedStringArray(lines))


var _fell_floor := {}   # peer -> the floor they fell at


func _floor_of(pid: int) -> String:
	var f := int(_fell_floor.get(pid, -1))
	return "?" if f < 0 else ("G" if f <= 0 else "floor %d" % f)


# ------------------------------------------------------------------ lab (headless)
## elev_tilt: 4 riders bunch on one side, then spread; measures lean and who slides off.
## elev_tiles: crack the tile under the host; it must warn, drop, and take the host with it.
## elev_run: a full round, 4 balancing bots (safety demo and events on); length, tiles left, survivors.
## elev_mid / elev_crowd: the same with 6 / 12 bots on the 5x5 / 7x7 floor.
## elev_demo: the safety demo alone: the dummy tips the floor, slides off to the balcony, nobody else falls.
## elev_events: 6 bots; each new hijink in turn on a calm floor, counting who falls to each.
## elev_heckle: the host falls off, presses a DOOM button (an event fires), lands 2 pie hits, is back on.

func _lab_setup() -> void:
	_lab_noevents = Net.lab in ["elev_tilt", "elev_tiles", "elev_demo", "elev_events", "elev_heckle", "elev_ot"]
	demo = Net.lab in ["elev_run", "elev_crowd", "elev_mid", "elev_demo", "elev_bots"]
	var spots := _spawn_spots()
	respawn(game.players_by_peer[1], Vector3(spots[0].x, 1.3, spots[0].z))
	var n := _lab_crew() - 1
	if Net.lab == "elev_tiles":
		n = 1   # a balancing rider so the round doesn't end when the host drops
	for i in n:
		var s: Vector3 = spots[(i + 1) % spots.size()]
		var d = game.spawn("player", Vector3(s.x, 1.3, s.z), {"peer": 901 + i, "name": "Rider%d" % i, "color": Color.GRAY})
		alive[901 + i] = true
		_lab_dummies.append(d)
	var z := Vector2.ZERO
	match Net.lab:
		"elev_tilt":
			# the host starts on an inner tile; balanced, then steps to the edge, then everyone crowds one side with no rails
			respawn(game.players_by_peer[1], Vector3(-0.65, 1.3, -0.65))
			_lab_dummies[0].global_position = Vector3(0.65, 1.3, 0.65)
			_lab_dummies[1].global_position = Vector3(0.65, 1.3, -0.65)
			_lab_dummies[2].global_position = Vector3(-0.65, 1.3, 0.65)
			lab_run([[2.0, z, 0, "balanced"], [0.35, Vector2(1, 0), 0, "step_out"], [1.5, z, 0, "one_off"],
				[0.1, z, 0, "norails"], [1.0, Vector2(1, 0), 0, "crowd"], [2.5, z, 0, "crowded"]])
		"elev_tiles":
			respawn(game.players_by_peer[1], Vector3(-0.65, 1.3, -0.65))
			_lab_dummies[0].global_position = Vector3(0.65, 1.3, 0.65)
			lab_run([[1.0, z, 0, "settle"], [0.1, z, 0, "crack"], [CRACK_TIME + 1.5, z, 0, "falling"]])
		"elev_run", "elev_calm", "elev_crowd", "elev_mid", "elev_ffa", "elev_bots":
			lab_run([[150.0, z, 0, "ride"]])
		"elev_ot":
			# straight to the last floor: three balancing riders land together, sudden death has to pick one
			floor_n = 1
			floor_t = 1.0
			lab_run([[60.0, z, 0, "ride"]])
		"elev_demo":
			lab_run([[DEMO_TIME + 0.5, z, 0, "demo"]])
		"elev_events":
			floor_t = 1000.0   # stay on one floor; events are fired by the lab
			lab_run([[(EVENTS.size() - 11) * 7.0 + 1.0, z, 0, "events"]])
		"elev_heckle":
			floor_n = 7
			floor_t = 1000.0
			lab_run([[0.5, z, 0, "settle"], [0.1, z, 0, "fall"], [1.5, z, 0, "walk"], [0.1, z, 8, "press"],
				[0.5, z, 0, "pressed"], [0.1, z, 8, "press_again"], [0.3, z, 0, "pies"], [2.0, z, 0, "back"]])


func _lab_tick_elev(dt: float) -> void:
	if not Net.lab.begins_with("elev") or lab_tl.is_empty():
		return
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	var phase := lab_tick(dt)
	if phase == "":
		return
	var lean := rad_to_deg(weight_tilt.length())
	match Net.lab:
		"elev_tilt":
			var mv := Vector2(1, 0) if phase == "crowd" else Vector2.ZERO
			for d in _lab_dummies:
				game.inputs[d.peer_id] = {"m": mv, "b": 0}
			if phase == "balanced":
				lab_m["balanced_lean"] = maxf(lab_m.get("balanced_lean", 0.0), lean)
			elif phase == "one_off":
				lab_m["one_off_lean"] = lean
				lab_m["host_x"] = me.global_position.x
			elif phase == "norails":
				norail_t = 6.0
			elif phase == "crowd" or phase == "crowded":
				lab_m["crowded_lean"] = maxf(lab_m.get("crowded_lean", 0.0), lean)
				lab_m["fell_crowded_no_rails"] = 4 - alive.size()
		"elev_tiles":
			if phase == "crack":
				var t := _tile_at(me.global_position)
				lab_m["host_tile"] = t
				if tile_state[t] == 0:
					_crack(t)
				lab_m["_crack_t"] = _t
			elif phase == "falling":
				var t: int = lab_m["host_tile"]
				if tile_state[t] == 2 and not lab_m.has("dropped_after_s"):
					lab_m["dropped_after_s"] = _t - lab_m["_crack_t"]
					lab_m["host_tile_at_drop"] = _tile_at(me.global_position)
				if tile_state[t] == 1:
					lab_m["host_still_on_cracked"] = _tile_at(me.global_position) == t
				lab_m["host_out"] = me.eliminated
				lab_m["tiles_left"] = intact_tiles()
		"elev_run", "elev_calm", "elev_crowd", "elev_mid", "elev_ot", "elev_ffa", "elev_bots":
			if Net.lab == "elev_bots":   # the networked-bot brain (bot_input, docs/designs/bots.md)
				for q in [me] + _lab_dummies:
					if is_instance_valid(q):
						game.inputs[q.peer_id] = bot_input(q.peer_id, _t)
				if floor_n <= 5 and not lab_m.has("riders_at_5"):
					lab_m["riders_at_5"] = alive.size()
			else:
				_lab_bots(null, Net.lab == "elev_ffa")
			if overtime:
				lab_m["_ot_seen"] = true
				lab_m["ot_tiles_min"] = mini(int(lab_m.get("ot_tiles_min", 99)), intact_tiles())
			lab_m["grid"] = grid
			lab_m["floor"] = floor_n
			lab_m["tiles_left"] = intact_tiles()
			lab_m["survivors"] = alive.size()
			lab_m["max_lean"] = maxf(lab_m.get("max_lean", 0.0), lean)
			lab_m["events"] = _lab_events
			lab_m["t"] = _t
			if floor_n == floors:
				lab_m["demo_falls"] = started_with - alive.size()
		"elev_demo":
			# first-timers: everyone stands still and watches
			lab_m["max_lean"] = maxf(lab_m.get("max_lean", 0.0), lean)
			lab_m["max_dot_m"] = maxf(lab_m.get("max_dot_m", 0.0), Vector2((platform_xf.affine_inverse() * dot.global_position).x, (platform_xf.affine_inverse() * dot.global_position).z).length())
			lab_m["riders_fell"] = started_with - alive.size()
			lab_m["dummy_gone"] = _dummy == null
			lab_m["demo_step"] = _demo_step
		"elev_events":
			_lab_bots()
			_lab_ev_t -= dt
			if _lab_ev_t <= 0.0 and _lab_ev_i < EVENTS.size() - 11:
				_lab_ev_t = 7.0
				var e: String = EVENTS[11 + _lab_ev_i]
				_lab_ev_i += 1
				lab_m["_cur"] = e
				lab_m["_alive0"] = alive.size()
				_event(e, 5.0)
			var cur: String = lab_m.get("_cur", "")
			if cur != "":
				lab_m["fell_" + cur.split(" ")[cur.split(" ").size() - 1].to_lower()] = int(lab_m["_alive0"]) - alive.size()
			lab_m["max_lean"] = maxf(lab_m.get("max_lean", 0.0), lean)
			lab_m["riders_left"] = alive.size()
			lab_m["tiles_now"] = intact_tiles()
		"elev_heckle":
			_lab_bots(me)
			if phase == "fall":
				if not me.eliminated:
					on_player_fell(me)
				lab_m["host_out"] = me.eliminated
			elif phase == "walk":
				respawn(me, _cap_pos(1, false) + Vector3(0, 0.3, 1.1))
			elif phase == "press" or phase == "press_again":
				# a real world-button press (reach, sight, the heckler check, the shared cooldown)
				if not lab_m.has("_pressed_" + phase):
					lab_m["_pressed_" + phase] = true
					lab_m["_ev_before"] = _lab_events
					buttons.aim_at(1, "m|doom1")
					lab_m["press_" + phase] = buttons.press(1, "m", "doom1")
					if phase == "press_again":
						lab_m["doom0_shared_blocked"] = not doom_free(0)
						lab_m["rider_refused"] = not button_enabled(_lab_dummies[0].peer_id, "doom2")
			elif phase == "pressed":
				lab_m["event_from_button"] = event_name
				lab_m["cap_down"] = doom_caps[1].global_position.y < _cap_pos(1, false).y - 0.07
			elif phase == "press_again":
				lab_m["_ev_before"] = _lab_events
			elif phase == "pies":
				lab_m["second_press_blocked"] = _lab_events == lab_m.get("_ev_before", -1)
				if not lab_m.has("_hit"):
					lab_m["_hit"] = true
					heckler_hit(1)
					lab_m["back_after_1_hit"] = not me.eliminated
					heckler_hit(1)
			elif phase == "back":
				lab_m["back_on"] = alive.has(1) and not me.eliminated
				lab_m["host_on_platform"] = _on_platform(me.global_position, 3.0)
				lab_m["riders"] = alive.size()
				lab_m["ok"] = str(lab_m.get("press_press", "x")) == "" and str(lab_m.get("press_press_again", "")) != "" and bool(lab_m.get("doom0_shared_blocked", false)) and bool(lab_m.get("rider_refused", false)) and bool(lab_m.get("second_press_blocked", false)) and bool(lab_m.get("back_on", false)) and not bool(lab_m.get("back_after_1_hit", true))


## Simple balancing bots: walk uphill (toward the light side), step off cracked or hot tiles toward the
## middle, jump the low beam.
func _lab_bots(skip = null, shove := false) -> void:
	var up := platform_xf.basis.y
	var downhill := Vector3.DOWN - up * up.dot(Vector3.DOWN)
	var rs := _riders()
	for p in rs:
		if p == skip:
			continue
		var pos: Vector3 = p.global_position
		var want := -downhill * 3.0
		var aim := Vector3.ZERO
		var slap := false
		if shove and p.peer_id != 1:
			# free-for-all bots: go for the nearest rival and slap them toward the edge
			var tgt = null
			for o in rs:
				if o != p and (tgt == null or o.global_position.distance_to(pos) < tgt.global_position.distance_to(pos)):
					tgt = o
			if tgt != null:
				var to: Vector3 = tgt.global_position - pos
				to.y = 0.0
				want = to.normalized() * 2.0
				aim = to.normalized()
				slap = to.length() < 1.2 and int(_t * 3.0 + p.peer_id) % 2 == 0
		var t := _tile_at(pos)
		if t < 0 or (tile_state[t] != 0 and tile_state[t] != 4) or (tile_state[t] == 4 and lava_t >= 0.0) or (tile_state[t] == 3):
			var best := Vector3.ZERO
			var bd := 1e9
			for i in tiles.size():
				if tile_state[i] == 0:
					var c := platform_xf * _tile_local(i)
					var dd := Vector2(c.x - pos.x, c.z - pos.z).length()
					if dd < bd:
						bd = dd
						best = Vector3(c.x - pos.x, 0, c.z - pos.z)
			want = best.normalized() * 2.0
		want += -Vector3(pos.x, 0, pos.z) * 0.3
		var mv := Vector2(want.x, want.z)
		var b := 0
		if beam != null:
			var lp := platform_xf.affine_inverse() * pos
			var bl: Vector3 = platform_xf.affine_inverse() * beam.global_position
			var dd := absf(lp.x - bl.x) if beam_axis == 0 else absf(lp.z - bl.z)
			if dd < 0.9:
				b = 1
		if slap:
			b |= 4
		var inp := {"m": mv.limit_length(1.0) if mv.length() > 0.15 else Vector2.ZERO, "b": b}
		if aim != Vector3.ZERO:
			inp["a"] = aim
		game.inputs[p.peer_id] = inp


## Seconds from the first floor to the end of the round, by the floor schedule.
func schedule_s() -> float:
	var s := (DEMO_TIME if demo else START_DELAY) + FREEFALL_TIME + SETTLE_TIME
	for k in range(1, floors):
		s += floor_time(k)
	return s


func floor_time(k: int) -> float:
	return 9.0 - 0.4 * k


# ------------------------------------------------------------------ bots (docs/designs/bots.md)
## Riders: lean against the tilt (walk uphill), step off cracked / trap / hot tiles toward the middle, hop
## the low beam, and go after a rival who is nearer the edge than they are (slap them downhill). Sharp bots
## see cracks sooner and pick fights better; sloppy ones wander and hesitate.
## Hecklers (out): take a pie from the balcony and lob it at a rider (2 hits = back on, once), and press a
## DOOM button when one is lit.
const BotBrain = preload("res://scripts/bot_brain.gd")
var _lab_pies := 0
var _lab_dooms := 0


func bot_input(pid: int, _tt: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or winner != 0:
		return {}
	var bm := BotBrain.mem(self, pid)
	if p.eliminated:
		return _bot_heckle(p, bm)
	if not alive.has(pid):
		return {}
	return _bot_ride(p, bm)


func _bot_ride(p, bm: Dictionary) -> Dictionary:
	var sk: float = bm._sk
	var up := platform_xf.basis.y
	var downhill := Vector3.DOWN - up * up.dot(Vector3.DOWN)
	var pos: Vector3 = p.global_position
	var rs := _riders()
	var want := -downhill * (1.5 + 2.0 * sk)
	var aim := Vector3.ZERO
	var b := 0
	# A fight: the nearest rival, if they're nearer the edge than me (and I'm not on the edge myself).
	var tgt = null
	var td := 1e9
	for o in rs:
		if o == p:
			continue
		var d: float = o.global_position.distance_to(pos)
		if d < td:
			td = d
			tgt = o
	var my_edge := maxf(absf(pos.x), absf(pos.z))
	var fighting := false
	if tgt != null and td < 3.0 + 2.0 * sk and _begun:
		var their_edge := maxf(absf(tgt.global_position.x), absf(tgt.global_position.z))
		# pick fights you can win: a rival near the edge (lower floors), the last two, sudden death
		var brave: bool = (their_edge > half - 1.4 and their_edge > my_edge - 0.2 and floor_n <= 8) or overtime or rs.size() == 2
		if brave and my_edge < half - 0.5 and (bool(bm.get("fight", false)) or randf() < 0.01 + 0.03 * sk):
			fighting = true
			var to: Vector3 = tgt.global_position - pos
			to.y = 0.0
			# come at them from the middle side, so the slap sends them outward
			var from_mid := Vector3(tgt.global_position.x, 0, tgt.global_position.z).normalized() * -0.9
			var stand: Vector3 = tgt.global_position + from_mid - pos
			stand.y = 0.0
			want = stand.normalized() * 2.0 if to.length() > 1.3 else to.normalized()
			aim = to.normalized()
			if to.length() < 1.3:
				b |= BotBrain.press(bm, 4, _t > float(bm.get("slap_t", 0.0)))
				if b & 4:
					bm["slap_t"] = _t + lerpf(1.2, 0.45, sk)
	bm["fight"] = fighting
	# Bad tile under me (seen after my reaction time): the nearest good one.
	var ti := _tile_at(pos)
	var bad: bool = ti < 0 or (tile_state[ti] != 0 and tile_state[ti] != 4) or (tile_state[ti] == 4 and lava_t >= 0.0) or tile_state[ti] == 3
	if bad:
		bm["bad_t"] = float(bm.get("bad_t", 0.0)) + 1.0 / 60.0
	else:
		bm["bad_t"] = 0.0
	if bad and float(bm.bad_t) > BotBrain.reaction(p.peer_id) * 0.6:
		var best := Vector3.ZERO
		var bd := 1e9
		for i in tiles.size():
			if tile_state[i] == 0:
				var c := platform_xf * _tile_local(i)
				var dd := Vector2(c.x - pos.x, c.z - pos.z).length()
				if dd < bd:
					bd = dd
					best = Vector3(c.x - pos.x, 0, c.z - pos.z)
		want = best.normalized() * 2.0
	want += -Vector3(pos.x, 0, pos.z) * (0.15 + 0.25 * sk)
	if beam != null:
		var lp := platform_xf.affine_inverse() * pos
		var bl: Vector3 = platform_xf.affine_inverse() * beam.global_position
		var dd2 := absf(lp.x - bl.x) if beam_axis == 0 else absf(lp.z - bl.z)
		if dd2 < 0.6 + 0.5 * sk:
			b |= 1
	var mv := Vector2(want.x, want.z)
	var inp := {"m": mv.limit_length(1.0) if mv.length() > 0.15 else Vector2.ZERO, "b": b}
	if aim != Vector3.ZERO:
		inp["a"] = aim
	return inp


func _bot_heckle(p, bm: Dictionary) -> Dictionary:
	var held = p.grab_target
	var rs := _riders()
	if held != null and is_instance_valid(held):
		if held.get("data") == null or not held.data.get("splat", false) or rs.is_empty():
			return {"m": Vector2.ZERO, "b": 0}
		if _t < float(bm.get("throw_at", 0.0)):
			return {"m": Vector2.ZERO, "b": 2}
		var tgt = rs[randi() % rs.size()]
		p.throw_at(tgt.global_position + tgt.linear_velocity * 0.4 + BotBrain.aim_error(p.peer_id, 2.0))
		_lab_pies += 1
		return {"m": Vector2.ZERO, "b": 0}
	# A lit DOOM button: go press it (now and then, not every time it lights).
	if str(bm.get("job", "")) == "" and _t > float(bm.get("doom_t", 0.0)):
		bm["doom_t"] = _t + randf_range(3.0, 8.0)
		for i in 3:
			if doom_free(i) and randf() < 0.5:
				bm["job"] = "doom%d" % i
				break
	if str(bm.get("job", "")) != "":
		var i := int(str(bm.job).substr(4))
		if not doom_free(i):
			bm.erase("job")
		else:
			var key := "m|doom%d" % i
			var at: Vector3 = buttons.pos_of(key)
			var spot := Vector3(at.x, p.global_position.y, at.z + 1.0)
			if Vector2(spot.x - p.global_position.x, spot.z - p.global_position.z).length() < 0.6:
				if _t >= float(bm.get("press_t", 0.0)):
					bm["press_t"] = _t + 0.5
					buttons.aim_at(p.peer_id, key)
					var why: String = buttons.press(p.peer_id, "m", "doom%d" % i)
					buttons.aim_at(p.peer_id, "")
					if why == "":
						_lab_dooms += 1
					if why not in ["sight", "range", "rate"]:
						bm.erase("job")
				return {"m": Vector2.ZERO, "b": 0}
			var st := BotBrain.steer(self, p, spot, 0.3)
			return {"m": st.m, "b": int(st.b)}
	# Fetch a pie.
	var best = null
	var bd := 1e9
	for id in _pie_pile:
		var e = game.entities.get(id)
		if e == null or not is_instance_valid(e) or int(e.get_meta("grabbers", 0)) > 0:
			continue
		var d: float = e.global_position.distance_to(p.global_position)
		if d < bd:
			bd = d
			best = e
	if best == null or rs.is_empty():
		return {"m": Vector2.ZERO, "b": 0}
	var to: Vector3 = best.global_position - p.global_position
	to.y = 0.0
	if to.length() < 1.1:
		bm["throw_at"] = _t + BotBrain.reaction(p.peer_id) * 1.5
		return {"m": Vector2(to.x, to.z).normalized() * 0.3, "a": (to.normalized() + Vector3(0, -0.4, 0)).normalized(), "b": 2}
	var st2 := BotBrain.steer(self, p, best.global_position, 0.8)
	return {"m": st2.m, "b": int(st2.b)}


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## A rider: the intact tile nearest the middle of the platform (it tilts, so through platform_xf).
## Out already: the balcony.
func unstuck_point(p) -> Vector3:
	if p.eliminated or not alive.has(p.peer_id):
		return _balcony_spot()
	var best := -1
	var bd := 1e9
	for i in tiles.size():
		if tile_state[i] == 0 and _tile_local(i).length() < bd:
			bd = _tile_local(i).length()
			best = i
	return platform_xf * _tile_local(best) + Vector3.UP * 1.2 if best >= 0 else _balcony_spot()


func unstuck_allowed(p) -> String:
	if freefall_t > 0.0 and alive.has(p.peer_id):
		return "Hang on: the elevator is in free fall!"
	return ""


func unstuck(p, at: Vector3) -> void:
	p.gravity_scale = 1.0
	respawn(p, at)
