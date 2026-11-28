extends "res://scripts/modes/mode.gd"
## CUL-DE-SAC CUP: a 3-lap kart race through the neighbourhood.
## Elm Street north, 240 degrees round the Maple Court cul-de-sac island, east down Hedge Row and over the
## Hendersons' hedge (ramp jump), south on Oak Avenue over the creek, west on Birch Lane, and back over the
## creek to the line. A backyard shortcut (trampoline, narrow footbridge, no railings) cuts the Oak/Birch corner.
## Drive: W/S or RT/LT gas/brake, A/D or stick steer. Hold Shift/LB or Space/A while turning = drift; let go
## for a boost (longer drift = bigger boost). RMB/RB (or E/X) uses your yard-sale item.
## Yard-sale boxes hand out items; the further back you are, the better they get. Grass is slow.
## Fewer than 4 humans? The neighbours join in (CPU karts). Fall in the creek = back to the last checkpoint.

const LAPS := 3
const W := 11.0              # road width
const BASE_SPEED := 13.5
const OFFROAD := 0.55        # top speed on grass
const CPU_FILL := 4          # CPU neighbours fill the grid up to this many karts
const CREEK_Z := Vector2(30.0, 38.0)
const FALL_Y := -1.6
const RING_C := Vector2(8, -108)
const RING_R := 16.0
const KART_MODELS := ["car/kart-oodi", "car/kart-ooli", "car/kart-oopi"]
const CPU_NAMES := ["Gary Next Door", "Mrs. Henderson", "Coach Dave", "Little Timmy", "Grandpa Lou", "The Paperboy",
	"Barb (HOA)", "Pool Guy Steve", "Dentist Ron", "Twins (both)", "Mail Carrier Jo"]
## The backyard shortcut: off Oak Ave, past the trampoline, over the footbridge, onto Birch Ln.
const SHORTCUT := [Vector2(132, -6), Vector2(122, 2), Vector2(104, 14), Vector2(96, 22), Vector2(96, 46), Vector2(88, 56), Vector2(80, 62)]
const SC_W := 6.0
const TRAMPOLINE := Vector2(113, 8)
const RAMP_X := Vector2(84, 92)    # hedge jump ramp on Hedge Row (z = -100)
const HEDGE_X := 95.5
## Yard-sale item box rows: [waypoint index a, b, t along a->b]
const BOX_ROWS := [[0, 1, 0.75], [12, 13, 0.6], [16, 17, 0.5], [22, 23, 0.55]]
## Item names as shown to players
const ITEM_NAMES := {"pie": "FLYING PIE", "sprinkler": "LAWN SPRINKLER", "gnome": "GARDEN GNOME", "coupon": "COUPON",
	"blower": "LEAF BLOWER", "jet": "BLOWER JETPACK"}
const ITEM_HOW := {"pie": "throw ahead", "sprinkler": "drop a trap", "gnome": "drop a roadblock",
	"coupon": "speed boost", "blower": "blast karts ahead", "jet": "rocket boost"}

var wp: Array = []          # Vector2 main loop (finish line first)
var cum: Array = []         # arc length at each waypoint (cum[n] = lap length)
var lap_len := 0.0
var cps: Array = []         # waypoint indices that are checkpoints (0 = finish line)

var racers: Array = []      # Dictionaries, see _new_racer
var by_pid := {}
var state := "intro"        # intro -> grid -> race -> done
var race_t := 0.0
var _grid_t := 0.0
var _first_fin_t := -1.0
var _fin_order: Array = []
var boxes: Array = []       # [prop, home Vector3, respawn timer]
var traps: Array = []       # sprinklers: [prop, owner pid, life]
var gnomes: Array = []      # [prop, owner pid]
var pies: Array = []        # [prop, owner pid]
var van = null              # the minivan backing out of a driveway on Elm St
var _van_t := 0.0
var _me_t := 0.0
var _cpu_n := 0
var _clock := 0.0
# client side: what the server last told us about our own kart
var _me := {}


func _init() -> void:
	title = "CUL-DE-SAC CUP"
	blurb = "3 laps round the neighbourhood. Drift for boosts, grab yard-sale items."
	kill_y = -12.0
	time_left = 330.0
	cam_dist = 7.0
	cam_pitch = -14.0
	cam_offset = Vector3(0, 6, 9)
	cam_focus = Vector3(0, 0, 8)
	_make_track()


func _make_track() -> void:
	wp = [Vector2(0, 0), Vector2(0, -30), Vector2(0, -62)]
	for a in [250.0, 220.0, 190.0, 160.0, 130.0, 100.0, 70.0, 40.0, 10.0]:
		wp.append(RING_C + RING_R * Vector2(cos(deg_to_rad(a)), -sin(deg_to_rad(a))))
	wp += [Vector2(44, -100), Vector2(70, -100), Vector2(110, -100), Vector2(128, -88), Vector2(132, -60),
		Vector2(132, -30), Vector2(132, 0), Vector2(132, 26), Vector2(132, 46), Vector2(120, 60), Vector2(82, 62),
		Vector2(40, 62), Vector2(10, 58), Vector2(0, 42), Vector2(0, 20)]
	# 0 finish, 2 Elm St, 7 top of the cul-de-sac, 13 Hedge Row, 16 Oak Ave, 23 Birch Ln (after the shortcut rejoins), 25 creek
	cps = [0, 2, 7, 13, 16, 23, 25]
	cum = [0.0]
	for i in wp.size():
		cum.append(cum[i] + (wp[i] as Vector2).distance_to(wp[(i + 1) % wp.size()]))
	lap_len = cum[wp.size()]


# ------------------------------------------------------------------ geometry helpers

func w3(p: Vector2, y := 0.0) -> Vector3:
	return Vector3(p.x, y, p.y)


func _seg(p: Vector2, a: Vector2, b: Vector2) -> Array:
	var ab := b - a
	var t := clampf((p - a).dot(ab) / maxf(ab.length_squared(), 0.0001), 0.0, 1.0)
	return [p.distance_to(a + ab * t), t]


## Distance from p to the main road centre line (and the segment index it's nearest to).
func road_dist(p: Vector2) -> Array:
	var bd := 1e9
	var bi := 0
	for i in wp.size():
		var r := _seg(p, wp[i], wp[(i + 1) % wp.size()])
		if r[0] < bd:
			bd = r[0]
			bi = i
	return [bd, bi]


func shortcut_dist(p: Vector2) -> float:
	var bd := 1e9
	for i in SHORTCUT.size() - 1:
		bd = minf(bd, _seg(p, SHORTCUT[i], SHORTCUT[i + 1])[0])
	return bd


func dir_at(i: int) -> Vector2:
	var n := wp.size()
	return ((wp[(i + 1) % n] as Vector2) - (wp[(i - 1 + n) % n] as Vector2)).normalized()


func yaw_of(d: Vector2) -> float:
	return atan2(-d.x, -d.y)   # local -Z points along d


func in_creek(p: Vector2) -> bool:
	return p.y > CREEK_Z.x and p.y < CREEK_Z.y


# ------------------------------------------------------------------ the neighbourhood (every peer)

func build_static() -> void:
	var asphalt := Color(0.24, 0.24, 0.26)
	var concrete := Color(0.78, 0.77, 0.74)
	# Lawns, with the creek cut between them
	Build.box(self, Vector3(300, 1, 200), Vector3(70, -0.5, CREEK_Z.x - 100.0), GRASS)
	Build.box(self, Vector3(300, 1, 80), Vector3(70, -0.5, CREEK_Z.y + 40.0), GRASS)
	Build.box(self, Vector3(300, 1, 10), Vector3(70, -4.5, (CREEK_Z.x + CREEK_Z.y) * 0.5), Color(0.35, 0.3, 0.22))
	Build.box(self, Vector3(300, 0.05, CREEK_Z.y - CREEK_Z.x), Vector3(70, -2.4, (CREEK_Z.x + CREEK_Z.y) * 0.5), Color(0.3, 0.55, 0.85, 0.8), Vector3.ZERO, false)
	# Main road: a slab per segment plus a disc at each corner (visual: the lawn is the floor)
	var n := wp.size()
	for i in n:
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % n]
		var d := b - a
		var mid := (a + b) * 0.5
		var yaw := rad_to_deg(yaw_of(d))
		Build.box(self, Vector3(W, 0.04, d.length()), w3(mid, 0.03), asphalt, Vector3(0, yaw, 0), false)
		Build.cyl(self, W * 0.5, 0.04, w3(a, 0.028), asphalt, Vector3.ZERO, false)
		# yellow centre dashes on the long straights
		if d.length() > 18.0 and not _is_ring(i):
			var k := 3.0
			while k < d.length() - 3.0:
				Build.box(self, Vector3(0.18, 0.02, 1.8), w3(a + d.normalized() * k, 0.06), Color(0.95, 0.8, 0.2), Vector3(0, yaw, 0), false)
				k += 5.0
		# white edge lines
		for side: float in ([] if _is_ring(i) else [-1.0, 1.0]):
			var off: Vector2 = Vector2(-d.y, d.x).normalized() * side * (W * 0.5 - 0.35)
			Build.box(self, Vector3(0.15, 0.02, d.length()), w3(mid + off, 0.06), Color(0.92, 0.92, 0.9), Vector3(0, yaw, 0), false)
	# Backyard shortcut: a worn stepping-stone path through the grass
	for i in SHORTCUT.size() - 1:
		var a: Vector2 = SHORTCUT[i]
		var b: Vector2 = SHORTCUT[i + 1]
		var d := b - a
		if in_creek((a + b) * 0.5):
			continue
		Build.box(self, Vector3(SC_W * 0.7, 0.03, d.length()), w3((a + b) * 0.5, 0.02), Color(0.55, 0.5, 0.36), Vector3(0, rad_to_deg(yaw_of(d)), 0), false)
		Build.cyl(self, SC_W * 0.35, 0.03, w3(a, 0.018), Color(0.55, 0.5, 0.36), Vector3.ZERO, false)
	_build_bridges(concrete)
	_build_start(asphalt)
	_build_ring()
	_build_hedge_jump()
	_build_backyard()
	_build_houses()
	# Yard-sale signs next to each item row
	for row in BOX_ROWS:
		var c := _row_center(row)
		var rt := _row_right(row)
		var sp := c + rt * (W * 0.5 + 1.2)
		Build.box(self, Vector3(0.1, 1.2, 0.1), w3(sp, 0.6), DARK_WOOD, Vector3.ZERO, false)
		Build.box(self, Vector3(1.6, 0.8, 0.06), w3(sp, 1.4), Color(1.0, 0.95, 0.5), Vector3(0, rad_to_deg(yaw_of(rt)) + 90.0, 0), false)
		Build.label(self, "YARD SALE\nEVERYTHING FREE", w3(sp, 2.3), 40, Color(1, 0.9, 0.3))


func _is_ring(i: int) -> bool:
	return i >= 3 and i < 11


func _row_center(row: Array) -> Vector2:
	return (wp[row[0]] as Vector2).lerp(wp[row[1]], row[2])


func _row_right(row: Array) -> Vector2:
	var d: Vector2 = ((wp[row[1]] as Vector2) - (wp[row[0]] as Vector2)).normalized()
	return Vector2(-d.y, d.x)


func _build_bridges(concrete: Color) -> void:
	var cz := (CREEK_Z.x + CREEK_Z.y) * 0.5
	var span := CREEK_Z.y - CREEK_Z.x + 3.0
	for x in [0.0, 132.0]:
		Build.box(self, Vector3(W, 0.5, span), Vector3(x, -0.25, cz), concrete)
		Build.box(self, Vector3(W - 0.4, 0.03, span), Vector3(x, 0.02, cz), Color(0.24, 0.24, 0.26), Vector3.ZERO, false)
		for side: float in [-1.0, 1.0]:
			Build.box(self, Vector3(0.4, 0.7, span), Vector3(x + side * (W * 0.5 + 0.2), 0.35, cz), Color(0.85, 0.85, 0.82))
		Build.box(self, Vector3(3, 4, 0.8), Vector3(x, -2.0, cz), concrete.darkened(0.2))
	# The footbridge on the shortcut: a few planks and no railings
	Build.box(self, Vector3(3.2, 0.3, span), Vector3(96, -0.15, cz), WOOD)
	for k in 8:
		Build.box(self, Vector3(3.2, 0.03, 0.12), Vector3(96, 0.02, CREEK_Z.x - 1.2 + k * 1.4), DARK_WOOD, Vector3.ZERO, false)
	Build.label(self, "FOOTBRIDGE\nno karts (please)", Vector3(99.5, 2.2, CREEK_Z.x - 3.0), 36, Color(0.9, 0.9, 1))


func _build_start(asphalt: Color) -> void:
	# Checkered line
	for k in 22:
		for row in 2:
			Build.box(self, Vector3(0.5, 0.02, 0.5), Vector3(-5.25 + k * 0.5, 0.065, -0.25 + row * 0.5), WHITE if (k + row) % 2 == 0 else BLACK, Vector3.ZERO, false)
	if Build.model(self, "toycar/gate-finish", Vector3(0, 0, 0), Vector3(W + 2.0, 0, 0), 0.0) == null:
		for side: float in [-1.0, 1.0]:
			Build.box(self, Vector3(0.3, 4.5, 0.3), Vector3(side * (W * 0.5 + 0.8), 2.25, 0), WHITE, Vector3.ZERO, false)
		Build.box(self, Vector3(W + 2.0, 0.8, 0.3), Vector3(0, 4.5, 0), Color(0.9, 0.2, 0.3), Vector3.ZERO, false)
	for side: float in [-1.0, 1.0]:
		Build.collider(self, Vector3(0.5, 5, 0.5), Vector3(side * (W * 0.5 + 0.8), 2.5, 0))
	Build.label(self, "CUL-DE-SAC CUP", Vector3(0, 6.2, 0), 110, Color(1, 0.85, 0.3))
	# Grid boxes
	for i in 8:
		var g := _grid_pos(i)
		Build.box(self, Vector3(1.8, 0.02, 0.12), Vector3(g.x, 0.065, g.z - 1.2), WHITE, Vector3.ZERO, false)
	# Bleachers for the neighbours
	for side: float in [-1.0, 1.0]:
		for k in 3:
			Build.box(self, Vector3(1.2, 0.5 + k * 0.5, 12), Vector3(side * (W * 0.5 + 3.5 + k * 1.2), 0.25 + k * 0.25, 10), Color(0.7, 0.72, 0.78))


func _build_ring() -> void:
	var c := w3(RING_C)
	Build.cyl(self, RING_R + W * 0.5, 0.04, c + Vector3(0, 0.026, 0), Color(0.24, 0.24, 0.26), Vector3.ZERO, false)
	Build.cyl(self, RING_R - W * 0.5 - 0.6, 0.6, c + Vector3(0, 0.3, 0), Color(0.85, 0.82, 0.75))
	Build.cyl(self, RING_R - W * 0.5 - 1.0, 0.1, c + Vector3(0, 0.62, 0), GRASS.lightened(0.1), Vector3.ZERO, false)
	Build.cyl(self, 1.6, 1.2, c + Vector3(0, 1.2, 0), Color(0.8, 0.8, 0.82))
	Build.cyl(self, 1.3, 0.05, c + Vector3(0, 1.82, 0), Color(0.4, 0.7, 1.0, 0.85), Vector3.ZERO, false)
	Build.model(self, "nature/tree_oak", c + Vector3(5, 0.6, 3), Vector3(0, 7, 0), 20.0)
	Build.model(self, "nature/tree_fat", c + Vector3(-5, 0.6, -2), Vector3(0, 6, 0), 70.0)
	for k in 6:
		var a := k * TAU / 6.0
		Build.model(self, BUSHES_RING[k % BUSHES_RING.size()], c + Vector3(cos(a) * 7.5, 0.6, sin(a) * 7.5), Vector3(0, 1.0, 0), k * 50.0)
	Build.label(self, "MAPLE COURT\n(cul-de-sac)", c + Vector3(0, 4.0, 0), 64, Color(1, 1, 0.7))


const BUSHES_RING := ["nature/flower_redA", "nature/plant_bush", "nature/flower_yellowA", "nature/plant_bushLarge"]


func _build_hedge_jump() -> void:
	var z := -100.0
	var len := RAMP_X.y - RAMP_X.x
	Build.ramp(self, W, len, 1.5, Vector3((RAMP_X.x + RAMP_X.y) * 0.5, 0.7, z), -90.0, Color(0.72, 0.5, 0.3))
	Build.box(self, Vector3(0.2, 1.5, W), Vector3(RAMP_X.y, 0.75, z), DARK_WOOD)
	# The hedge: knee-high to hit, bigger to look at
	Build.collider(self, Vector3(2.0, 0.9, W + 6), Vector3(HEDGE_X, 0.45, z))
	if not Net.dedicated:
		var placed := 0
		for k in 7:
			if Build.model(self, "platformer/hedge", Vector3(HEDGE_X, 0, z - (W + 4) * 0.5 + 1.0 + k * (W + 4) / 7.0), Vector3(2.2, 1.6, 2.4), 0.0, true) != null:
				placed += 1
		if placed == 0:
			Build.box(self, Vector3(2.0, 1.6, W + 6), Vector3(HEDGE_X, 0.8, z), Color(0.2, 0.45, 0.2), Vector3.ZERO, false)
	Build.label(self, "THE HENDERSONS' HEDGE\nPLEASE DO NOT JUMP", Vector3(HEDGE_X + 1.0, 3.6, z), 56, Color(0.7, 1, 0.6))


func _build_backyard() -> void:
	# Fence gap off Oak Ave, a trampoline, garden furniture, the creek footbridge
	var t := w3(TRAMPOLINE)
	Build.cyl(self, 2.0, 0.3, t + Vector3(0, 0.15, 0), Color(0.2, 0.4, 0.9))
	Build.cyl(self, 1.75, 0.05, t + Vector3(0, 0.32, 0), Color(0.08, 0.08, 0.1), Vector3.ZERO, false)
	Build.label(self, "BOING", t + Vector3(0, 2.0, 0), 48, Color(0.6, 0.8, 1))
	Build.label(self, "SHORTCUT?\n(private property)", Vector3(127, 2.6, -9), 44, Color(1, 0.7, 0.5))
	# picket fences either side of the path through the yard
	for i in [1, 2]:
		var a: Vector2 = SHORTCUT[i]
		var b: Vector2 = SHORTCUT[i + 1]
		var d := (b - a).normalized()
		var r := Vector2(-d.y, d.x)
		for side: float in [-1.0, 1.0]:
			var o := r * side * (SC_W * 0.5 + 0.6)
			Build.fence_line(self, w3(a + o + d * 2.0), w3(b + o - d * 2.0))
	Build.box(self, Vector3(1.6, 0.05, 1.6), Vector3(108, 0.03, 4), Color(0.4, 0.7, 1.0), Vector3.ZERO, false)  # kiddie pool
	Build.cyl(self, 1.0, 0.3, Vector3(117, 0.15, 13), Color(0.3, 0.65, 0.95))


## Houses along both sides of every street, facing the road, each with a driveway and a mailbox.
## Deterministic (seeded) so every peer builds the same colliders.
func _build_houses() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 4242
	var placed: Array = []
	var n := wp.size()
	for i in n:
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % n]
		var d := b - a
		var L := d.length()
		var f := d / L
		var r := Vector2(-f.y, f.x)
		var k := 7.0
		while k < L - 4.0:
			for side: float in [-1.0, 1.0]:
				var out := r * side
				if _is_ring(i) and out.dot(a + f * k - RING_C) < 0.0:
					continue   # don't build inside the island
				var pos: Vector2 = a + f * k + out * (W * 0.5 + 11.0)
				if not _house_ok(pos, placed):
					continue
				placed.append(pos)
				_house(pos, -out, a + f * k + out * (W * 0.5), f, rng)
			k += 17.0
	# The cul-de-sac: houses all round Maple Court, facing the island
	for ang in [205.0, 160.0, 115.0, 70.0, 30.0, 300.0]:
		var o := Vector2(cos(deg_to_rad(ang)), -sin(deg_to_rad(ang)))
		var pos: Vector2 = RING_C + o * (RING_R + W * 0.5 + 11.0)
		if _house_ok(pos, placed):
			placed.append(pos)
			_house(pos, -o, RING_C + o * (RING_R + W * 0.5), Vector2(-o.y, o.x), rng)
	# Dad's driveway (the minivan backs out of it)
	Build.box(self, Vector3(14.0, 0.03, 3.4), Vector3(12.5, 0.02, -44), Color(0.7, 0.7, 0.68), Vector3.ZERO, false)


## One house facing `face`, with a driveway to the road edge at `edge`, a mailbox and maybe a tree.
## All random numbers are drawn up front so every peer (with or without models) stays in sync.
func _house(pos: Vector2, face: Vector2, edge: Vector2, along: Vector2, rng: RandomNumberGenerator) -> void:
	var yaw := rad_to_deg(atan2(face.x, face.y))
	var hn: String = "suburban/" + Build.HOUSES[rng.randi() % Build.HOUSES.size()]
	var width := rng.randf_range(10.5, 12.0)
	var wall_c: Color = [WALL, Color(0.8, 0.85, 0.95), Color(0.95, 0.85, 0.75)][rng.randi() % 3]
	var mail_c: Color = [Color(0.2, 0.3, 0.7), Color(0.8, 0.2, 0.2), BLACK][rng.randi() % 3]
	var has_tree := rng.randf() < 0.6
	var tree_n: String = Build.TREES[rng.randi() % Build.TREES.size()]
	var tree_h := rng.randf_range(5.0, 7.5)
	var tree_y := rng.randf() * 360.0
	if Build.model(self, hn, w3(pos), Vector3(width, 0, 0), yaw) == null:
		Build.box(self, Vector3(8, 4.5, 8), w3(pos, 2.25), wall_c, Vector3(0, yaw, 0), false)
	Build.collider(self, Vector3(8.5, 6, 8.5), w3(pos, 3.0), yaw)
	var dw_a := pos + face * 4.2
	var dd := edge - dw_a
	Build.box(self, Vector3(3.2, 0.03, dd.length()), w3((dw_a + edge) * 0.5, 0.02), Color(0.7, 0.7, 0.68), Vector3(0, rad_to_deg(yaw_of(dd)), 0), false)
	var mb := edge + along * 2.8 - face * 1.0
	Build.box(self, Vector3(0.08, 1.0, 0.08), w3(mb, 0.5), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(0.3, 0.3, 0.5), w3(mb, 1.1), mail_c, Vector3(0, yaw, 0), false)
	if has_tree:
		var tp := pos + face * 2.0 + along * 6.5
		if road_dist(tp)[0] > W * 0.5 + 3.0 and shortcut_dist(tp) > 5.0:
			Build.model(self, tree_n, w3(tp), Vector3(0, tree_h, 0), tree_y)
			Build.collider(self, Vector3(0.6, 3, 0.6), w3(tp, 1.5))


func _house_ok(pos: Vector2, placed: Array) -> bool:
	if road_dist(pos)[0] < W * 0.5 + 9.0 or shortcut_dist(pos) < 9.5:
		return false
	if pos.y > CREEK_Z.x - 7.0 and pos.y < CREEK_Z.y + 7.0:
		return false
	if pos.distance_to(TRAMPOLINE) < 8.0 or pos.distance_to(Vector2(0, 10)) < 16.0 or pos.distance_to(Vector2(16, -44)) < 10.0:
		return false
	for q in placed:
		if pos.distance_to(q) < 14.0:
			return false
	return true


# ------------------------------------------------------------------ server: setup

func _grid_pos(i: int) -> Vector3:
	return Vector3(-2.6 if i % 2 == 0 else 2.6, 0.75, 5.0 + i * 2.6)


func spawn_point(_pid: int, idx: int) -> Vector3:
	return _grid_pos(idx % 8) + Vector3(0, 1.0, 0)


func server_start() -> void:
	for row in BOX_ROWS:
		var c := _row_center(row)
		var rt := _row_right(row)
		for k in 4:
			var p := w3(c + rt * (k - 1.5) * 2.6, 1.1)
			var bx = game.spawn("prop", p, {"size": Vector3(0.9, 0.9, 0.9), "nocol": true, "frozen": true, "nograb": true,
				"fragility": 0.0, "color": Color(0.75, 0.58, 0.36), "model": "survival/box", "name": ""})
			boxes.append([bx, p, 0.0])
	# Trash cans and cones at the curbs (knock them flying)
	var spots := [[1, 0.3, 1.0], [1, 0.55, -1.0], [13, 0.2, 1.0], [17, 0.4, -1.0], [18, 0.6, 1.0], [22, 0.3, -1.0], [23, 0.7, 1.0]]
	for s in spots:
		var a: Vector2 = wp[s[0]]
		var b: Vector2 = wp[s[0] + 1]
		var f := (b - a).normalized()
		var p: Vector2 = a.lerp(b, s[1]) + Vector2(-f.y, f.x) * s[2] * (W * 0.5 - 0.8)
		game.spawn("prop", w3(p, 0.5), {"shape": "cyl", "radius": 0.35, "height": 0.95, "mass": 8.0, "fragility": 0.0,
			"color": Color(0.3, 0.42, 0.32), "model": "furniture/trashcan", "name": ""})
	for k in 6:
		var a := deg_to_rad(250.0 - k * 40.0)
		var p := RING_C + Vector2(cos(a), -sin(a)) * (RING_R - W * 0.5 + 0.9)
		game.spawn("prop", w3(p, 0.4), {"shape": "cyl", "radius": 0.2, "height": 0.7, "mass": 2.0, "fragility": 0.0,
			"color": Color(1, 0.45, 0.1), "model": "car/cone", "name": ""})
	# Dad backing the minivan out of the driveway on Elm St, over and over
	van = game.spawn("prop", Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(14, 0.8, -44)), {"size": Vector3(1.9, 1.5, 4.3),
		"frozen": true, "nograb": true, "fragility": 0.0, "mass": 900.0, "model": "car/van", "model_yaw": 180.0, "name": ""})


func _new_racer(p, cpu: bool) -> Dictionary:
	var idx := racers.size()
	var g := _grid_pos(idx % 8) + Vector3(0, 0, (idx / 8) * 21.0)
	var v = game.spawn("vehicle", Transform3D(Basis(), g), {"kind": "kart", "color": p.color, "no_exit": true,
		"model": KART_MODELS[idx % KART_MODELS.size()]})
	v.locked = state != "race"
	if p.vehicle != null and is_instance_valid(p.vehicle):
		p.vehicle.remove(p, false)
	p.global_transform = Transform3D(Basis(), g + Vector3.UP * 1.0)
	v.enter(p)
	var r := {"pid": p.peer_id, "name": p.pname, "cpu": cpu, "p": p, "kart": v, "laps": 0, "next_cp": 1, "last_cp": 0,
		"s": 0.0, "prog": 0.0, "fin": false, "fin_t": 0.0, "lap_t0": race_t, "best_lap": -1.0, "item": "", "item_t": 0.0,
		"drift": false, "drift_dir": 0.0, "charge": 0.0, "drift_fx": 0.0, "spin_t": 0.0, "jet_t": 0.0, "stuck_t": 0.0,
		"stuck_prog": 0.0, "respawns": 0, "pies_hit": 0, "spun": 0, "drifts": 0, "items": 0, "last_raw": Vector2.ZERO,
		"last_w": Vector2(99, 99), "surface": "road", "rank": idx, "lane": randf_range(-2.8, 2.8), "skill": randf_range(0.86, 0.95),
		"shortcut": randf() < 0.35, "route_i": 1, "bot_t": randf_range(1.0, 3.0), "prev_b": 0, "max_v": 0.0, "boost_v": 0.0}
	racers.append(r)
	by_pid[p.peer_id] = r
	return r


func on_player_spawned(p) -> void:
	_new_racer(p, false)


func _add_cpus(total: int) -> void:
	var humans := racers.size()
	for k in maxi(0, total - humans):
		var pid := 900 + _cpu_n
		var nm: String = CPU_NAMES[_cpu_n % CPU_NAMES.size()]
		_cpu_n += 1
		var p = game.spawn("player", _grid_pos(racers.size() % 8) + Vector3.UP * 1.5, {"peer": pid, "name": nm,
			"color": Color.from_hsv(randf(), 0.6, 0.9)})
		_new_racer(p, true)


# ------------------------------------------------------------------ server: loop

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	if state == "intro":
		state = "grid"
		_grid_t = 3.5
		var fill := CPU_FILL
		if Net.lab == "kart":
			fill = 8
		elif Net.lab == "kart_drift":
			fill = 0
		_add_cpus(fill)
	_drop_gone()
	_lab_tick(dt)
	_van_tick(dt)
	_box_tick(dt)
	if state == "grid":
		var before := ceili(_grid_t)
		_grid_t -= dt
		if ceili(_grid_t) != before and _grid_t > 0.0 and before <= 3:
			game.announce("%d" % ceili(_grid_t), true)
		if _grid_t <= 0.0:
			state = "race"
			race_t = 0.0
			for r in racers:
				r.kart.locked = false
				r.lap_t0 = 0.0
			game.announce("GO! 3 laps. Drift for boosts!", true)
		for r in racers:
			_hold_controls(r)
	elif state == "race":
		race_t += dt
		for r in racers:
			_racer_tick(r, dt)
		_rank()
		_items_tick(dt)
		# Once someone finishes, the rest get 30 seconds.
		if _first_fin_t >= 0.0 and race_t - _first_fin_t > (60.0 if Net.lab == "kart" else 30.0):
			state = "done"
		var humans_left := false
		for r in racers:
			if (not r.cpu or Net.lab == "kart") and not r.fin:
				humans_left = true   # (the 8-kart lab waits for the CPUs too)
		if not humans_left and _first_fin_t >= 0.0:
			state = "done"
	_me_t -= dt
	if _me_t <= 0.0:
		_me_t = 0.2
		_send_me()


func is_over() -> bool:
	return state == "done" or time_left == 0.0


func _drop_gone() -> void:
	for r in racers.duplicate():
		if not is_instance_valid(r.p):
			racers.erase(r)
			by_pid.erase(r.pid)
			if is_instance_valid(r.kart):
				game.despawn(r.kart.eid)


## Every tick, before the kart's own physics runs: no built-in jump-boost or ram in this mode (we own them).
func _hold_controls(r: Dictionary) -> void:
	var v = r.kart
	if not is_instance_valid(v):
		return
	v.boost_cd = 99.0
	v.action_cd = 99.0


func _racer_tick(r: Dictionary, dt: float) -> void:
	var v = r.kart
	var p = r.p
	if not is_instance_valid(v):
		return
	_hold_controls(r)
	# Back in the seat if something knocked them out
	if p.vehicle != v:
		if p.vehicle != null and is_instance_valid(p.vehicle):
			p.vehicle.remove(p, false)
		v.eject_all(false)
		v.enter(p)
	var pos := Vector2(v.global_position.x, v.global_position.z)
	r.max_v = maxf(r.max_v, v.linear_velocity.length())
	# Surface: road, shortcut or grass
	var rd: float = road_dist(pos)[0]
	var on_bridge_area := in_creek(pos)
	if rd < W * 0.5 + 0.6:
		r.surface = "road"
	elif shortcut_dist(pos) < SC_W * 0.5 + 0.4:
		if r.surface != "shortcut" and pos.distance_to(SHORTCUT[1]) < 8.0:
			lab_m["shortcut_runs"] = lab_m.get("shortcut_runs", 0) + 1
		r.surface = "shortcut"
	elif not on_bridge_area:
		r.surface = "grass"
	# Fell in the creek / off the world
	if v.global_position.y < FALL_Y:
		_respawn(r, true)
		return
	# Checkpoints and laps
	_progress(r, pos)
	if r.fin:
		v.top_speed = BASE_SPEED * 0.8
		if r.cpu:
			_bot_drive(r, dt)
		return
	# Speed: rubber band (back of the pack is a bit quicker), grass, spin-outs, the jetpack
	var n := racers.size()
	var f := float(r.rank) / float(maxi(1, n - 1)) if n > 1 else 0.5
	var spd := BASE_SPEED * (1.0 + 0.06 * f)
	if r.cpu:
		spd = BASE_SPEED * r.skill * _cpu_band(r)
	if r.surface == "grass" and r.jet_t <= 0.0:
		spd *= OFFROAD
	v.top_speed = spd
	r.jet_t = maxf(0.0, r.jet_t - dt)
	if r.jet_t > 0.0:
		v.boost_t = maxf(v.boost_t, 0.15)
		_jet_bowl(r)
	if r.spin_t > 0.0:
		r.spin_t -= dt
		v.locked = true
		v.angular_velocity = Vector3(v.angular_velocity.x, 9.0, v.angular_velocity.z)
		r.drift = false
		r.charge = 0.0
		if r.spin_t <= 0.0:
			v.locked = false
	# Trampoline in the backyard
	if pos.distance_to(TRAMPOLINE) < 2.0 and v.global_position.y < 1.2 and v.linear_velocity.y < 1.0:
		v.linear_velocity = Vector3(v.linear_velocity.x, 9.0, v.linear_velocity.z)
		game.fx("poof", v.global_position, 0.8)
		game.announce("%s: BOING" % r.name)
	if r.cpu:
		_bot_drive(r, dt)
	else:
		_human_drive(r, dt)
	# Stuck (wedged on a hedge, upside down in a flowerbed...): back to the road
	if r.prog > r.stuck_prog + 2.0:
		r.stuck_prog = r.prog
		r.stuck_t = 0.0
	else:
		r.stuck_t += dt
	if r.stuck_t > (5.0 if r.cpu else 7.0):
		lab_m["unstuck"] = lab_m.get("unstuck", 0) + 1
		_respawn(r, false)


## CPU rubber band: ahead of every human = ease off; behind every human = push.
func _cpu_band(r: Dictionary) -> float:
	var best_h := -1e9
	var worst_h := 1e9
	for o in racers:
		if not o.cpu:
			best_h = maxf(best_h, o.prog)
			worst_h = minf(worst_h, o.prog)
	if best_h < -1e8:
		return 1.0
	if r.prog > best_h + 25.0:
		return 0.9
	if r.prog < worst_h - 25.0:
		return 1.08
	return 1.0


func _progress(r: Dictionary, pos: Vector2) -> void:
	var n := wp.size()
	var a: int = cps[r.last_cp]
	var b: int = cps[r.next_cp]
	# Arc length inside the window between the last and next checkpoint
	var bd := 1e9
	var bs: float = cum[a]
	var i := a
	var guard := 0
	while i != b and guard < n:
		var res := _seg(pos, wp[i], wp[(i + 1) % n])
		if res[0] < bd:
			bd = res[0]
			bs = cum[i] + (cum[i + 1] - cum[i]) * res[1]
		i = (i + 1) % n
		guard += 1
	r.s = bs
	r.prog = r.laps * lap_len + bs
	# Passed the next checkpoint gate? (within range, and past its line)
	var c: Vector2 = wp[b]
	var gate_r := W * 0.5 + 6.0
	if pos.distance_to(c) < gate_r and (pos - c).dot(dir_at(b)) > 0.0:
		r.last_cp = r.next_cp
		r.next_cp = (r.next_cp + 1) % cps.size()
		if r.last_cp == 0:
			_lap_done(r)


func _lap_done(r: Dictionary) -> void:
	r.laps += 1
	var lt: float = race_t - r.lap_t0
	r.lap_t0 = race_t
	if r.best_lap < 0.0 or lt < r.best_lap:
		r.best_lap = lt
	if r.fin:
		return
	if r.laps >= LAPS:
		r.fin = true
		r.fin_t = race_t
		r.item = ""
		_fin_order.append(r)
		var place := _fin_order.size()
		if _first_fin_t < 0.0:
			_first_fin_t = race_t
			game.announce("%s WINS THE CUL-DE-SAC CUP! (%s)" % [r.name, _clock_str(race_t)], true)
			if racers.size() > 1:
				game.announce("Everyone else: 30 seconds!")
		else:
			game.announce("%s finishes %s (%s)" % [r.name, _ord(place), _clock_str(race_t)])
	elif r.laps == LAPS - 1:
		game.announce("%s: FINAL LAP" % r.name)


func _rank() -> void:
	var order := racers.duplicate()
	order.sort_custom(func(x, y):
		if x.fin != y.fin:
			return x.fin
		if x.fin:
			return x.fin_t < y.fin_t
		return x.prog > y.prog)
	for i in order.size():
		order[i].rank = i


func _respawn(r: Dictionary, fell: bool) -> void:
	var v = r.kart
	var pos := Vector2(v.global_position.x, v.global_position.z)
	var at: Vector2
	var face: Vector2
	if r.surface == "shortcut":
		at = SHORTCUT[3]
		face = ((SHORTCUT[4] as Vector2) - (SHORTCUT[3] as Vector2)).normalized()
	else:
		# the last waypoint behind us on the main road
		var i: int = cps[r.last_cp]
		var n := wp.size()
		var guard := 0
		while guard < n:
			var j := (i + 1) % n
			if j == cps[r.next_cp] or cum[j] > r.s or (j == 0):
				break
			i = j
			guard += 1
		at = wp[i]
		face = ((wp[(i + 1) % n] as Vector2) - at).normalized()
		if in_creek(at):
			at -= face * 8.0
	var lat: Vector2 = Vector2(-face.y, face.x) * ((r.rank % 3) - 1) * 2.5
	reset_prop(v, w3(at + lat, 0.9))
	v.global_transform = Transform3D(Basis(Vector3.UP, yaw_of(face)), w3(at + lat, 0.9))
	r.spin_t = 0.0
	v.locked = false
	r.drift = false
	r.charge = 0.0
	r.stuck_t = 0.0
	r.stuck_prog = r.prog
	r.respawns += 1
	lab_m["respawns"] = lab_m.get("respawns", 0) + 1
	if fell:
		lab_m["fell"] = lab_m.get("fell", 0) + 1
		game.fx("splash", w3(pos, -2.4), 1.5)
		game.announce("%s drove into the creek" % r.name)
	if r.p.vehicle != v:
		v.enter(r.p)


# ------------------------------------------------------------------ driving

const DRIFT_BTN := 1 | 16   # Space/A or Shift/LB
const ITEM_BTN := 4 | 8     # RMB/RB or E/X


func _human_drive(r: Dictionary, dt: float) -> void:
	var v = r.kart
	var inp: Dictionary = game.inputs.get(r.pid, {})
	var b: int = inp.get("b", 0)
	var pressed: int = b & ~int(r.prev_b)
	r.prev_b = b
	if pressed & ITEM_BTN:
		_use_item(r)
	if not inp.has("r"):
		return
	# The raw stick (fresh from the client, or our own rewrite from last tick?)
	var raw: Vector2 = inp["r"]
	if raw == r.last_w:
		raw = r.last_raw
	r.last_raw = raw
	_drift_step(r, raw, b, pressed, dt)
	if r.drift:
		# While drifting the kart always curves into the drift; the stick only tightens or widens it.
		var bent := Vector2(r.drift_dir * 0.55 + raw.x * 0.5, raw.y)
		inp["r"] = bent
		r.last_w = bent
	else:
		r.last_w = Vector2(99, 99)


func _drift_step(r: Dictionary, raw: Vector2, b: int, pressed: int, dt: float) -> void:
	var v = r.kart
	var fwd: Vector3 = -v.global_basis.z
	var speed: float = v.linear_velocity.dot(fwd)
	var held := (b & DRIFT_BTN) != 0
	var grounded: bool = v._on_ground()
	if not r.drift:
		v.grip = 7.0
		v.turn_rate = 2.7
		if (pressed & DRIFT_BTN) and grounded and r.spin_t <= 0.0:
			v.apply_central_impulse(Vector3.UP * 2.6 * v.mass)   # the hop
		if held and absf(raw.x) > 0.3 and speed > 7.0 and r.spin_t <= 0.0:
			r.drift = true
			r.drift_dir = signf(raw.x)
			r.charge = 0.0
		return
	if not held or speed < 4.0 or r.spin_t > 0.0:
		_drift_release(r)
		return
	v.grip = 2.2
	v.turn_rate = 3.3
	var into: bool = signf(raw.x) == r.drift_dir and absf(raw.x) > 0.2
	r.charge += dt * (1.0 + absf(raw.x) * 0.6 if into else 0.55)
	r.drift_fx -= dt
	if r.drift_fx <= 0.0:
		r.drift_fx = 0.18
		var lvl := _drift_level(r.charge)
		var back: Vector3 = v.global_position + v.global_basis.z * 1.0 + Vector3.DOWN * 0.2
		game.fx("fire" if lvl >= 2 else ("steam" if lvl == 1 else "poof"), back, 0.25 + lvl * 0.12)


func _drift_level(c: float) -> int:
	return 2 if c > 1.7 else (1 if c > 0.8 else 0)


func _drift_release(r: Dictionary) -> void:
	var v = r.kart
	r.drift = false
	v.grip = 7.0
	v.turn_rate = 2.7
	var lvl := _drift_level(r.charge)
	if lvl > 0:
		v.boost_t = maxf(v.boost_t, 0.55 if lvl == 1 else 1.1)
		r.drifts += 1
		lab_m["drift_boosts"] = lab_m.get("drift_boosts", 0) + 1
		lab_m["drift_level"] = maxi(int(lab_m.get("drift_level", 0)), lvl)
		game.fx("poof", v.global_position - (-v.global_basis.z) * 1.2, 0.9)
	r.charge = 0.0


## CPU neighbours: follow the route (some take the backyard shortcut), use items now and then.
func _bot_drive(r: Dictionary, dt: float) -> void:
	var v = r.kart
	var route := _route_of(r)
	var pos := Vector2(v.global_position.x, v.global_position.z)
	var i: int = r.route_i % route.size()
	var tgt: Vector2 = route[i]
	var nxt: Vector2 = route[(i + 1) % route.size()]
	var seg := (nxt - tgt).normalized()
	# switch to the next point once close, or once past it
	if pos.distance_to(tgt) < 7.5 or ((pos - tgt).dot(seg) > 0.0 and pos.distance_to(tgt) < 16.0):
		r.route_i = (i + 1) % route.size()
		if r.route_i == 0:
			r.shortcut = randf() < 0.35   # decide again each lap
	var lane: float = r.lane if not _is_route_narrow(r, i) else 0.0
	var aim := tgt + Vector2(-seg.y, seg.x) * lane * 0.5
	var to := aim - pos
	var b := 0
	r.bot_t -= dt
	if r.item != "" and r.bot_t <= 0.0:
		b = 4
		r.bot_t = randf_range(1.5, 4.0)
	var mv := to.normalized()
	if r.spin_t > 0.0:
		mv = Vector2.ZERO
	game.inputs[r.pid] = {"m": mv, "b": b}
	var pressed: int = b & ~int(r.prev_b)
	r.prev_b = b
	if pressed & ITEM_BTN and not r.fin:
		_use_item(r)


func _route_of(r: Dictionary) -> Array:
	if not r.shortcut:
		return wp
	var out: Array = wp.slice(0, 18)
	out += SHORTCUT.slice(1)
	out += wp.slice(23)
	return out


func _is_route_narrow(r: Dictionary, i: int) -> bool:
	return r.shortcut and i >= 18 and i < 18 + SHORTCUT.size() - 1


# ------------------------------------------------------------------ items

func _box_tick(dt: float) -> void:
	var spin := Basis(Vector3.UP, _clock * 2.0) * Basis(Vector3.RIGHT, 0.4)
	for bx in boxes:
		var prop = bx[0]
		if not is_instance_valid(prop):
			continue
		if bx[2] > 0.0:
			bx[2] -= dt
			if bx[2] <= 0.0:
				prop.global_transform = Transform3D(spin, bx[1])
			continue
		prop.global_transform = Transform3D(spin, (bx[1] as Vector3) + Vector3.UP * sin(_clock * 3.0) * 0.15)
		if state != "race":
			continue
		for r in racers:
			if r.fin or not is_instance_valid(r.kart):
				continue
			var d: Vector3 = r.kart.global_position - bx[1]
			if Vector2(d.x, d.z).length() < 1.9 and absf(d.y) < 2.2:
				bx[2] = 2.5
				prop.global_transform = Transform3D(Basis(), (bx[1] as Vector3) + Vector3.DOWN * 8.0)
				game.fx("poof", bx[1], 0.8)
				if r.item == "":
					r.item = _roll_item(r)
					r.item_t = 0.0
					lab_m["items_got"] = lab_m.get("items_got", 0) + 1
				break


## Rubber banding: leaders get defensive junk, the back of the pack gets the good stuff.
func _roll_item(r: Dictionary) -> String:
	var n := racers.size()
	var f := float(r.rank) / float(maxi(1, n - 1)) if n > 1 else 0.5
	var table: Dictionary
	if f < 0.34:
		table = {"sprinkler": 3, "gnome": 3, "coupon": 2, "pie": 2}
	elif f < 0.67:
		table = {"pie": 3, "coupon": 3, "blower": 2, "sprinkler": 1, "gnome": 1}
	else:
		table = {"coupon": 2, "pie": 2, "blower": 3, "jet": 3}
	var total := 0
	for k in table:
		total += table[k]
	var roll := randi() % total
	for k in table:
		roll -= table[k]
		if roll < 0:
			return k
	return "coupon"


func _use_item(r: Dictionary) -> void:
	if r.item == "" or r.fin or state != "race":
		return
	var v = r.kart
	var it: String = r.item
	r.item = ""
	r.items += 1
	lab_m["items_used"] = lab_m.get("items_used", 0) + 1
	var fwd: Vector3 = -v.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var at: Vector3 = v.global_position
	match it:
		"pie":
			var vel: Vector3 = fwd * (maxf(v.linear_velocity.dot(fwd), 0.0) + 22.0) + Vector3.UP * 1.2
			var pie = game.spawn("prop", at + fwd * 2.0 + Vector3.UP * 0.6, {"shape": "cyl", "radius": 0.3, "height": 0.12,
				"color": Color(0.85, 0.65, 0.35), "mass": 1.5, "fragility": 0.0, "splat": true, "gravity": 0.25, "life": 3.0,
				"vel": vel, "model": "food/pie", "name": "", "nograb": true})
			pie.set_meta("last_toucher", r.pid)
			pies.append([pie, r.pid])
			game.fx("poof", at + fwd * 1.5, 0.4)
		"sprinkler":
			var pos := at - fwd * 2.4
			pos.y = 0.15
			var sp = game.spawn("prop", pos, {"frozen": true, "nograb": true, "fragility": 0.0, "name": "", "parts": [
				{"shape": "cyl", "radius": 0.35, "height": 0.25, "color": Color(0.2, 0.6, 0.25), "nocol": true},
				{"size": Vector3(1.6, 0.08, 0.12), "offset": Vector3(0, 0.2, 0), "color": Color(0.9, 0.85, 0.2), "nocol": true},
			]})
			traps.append([sp, r.pid, 25.0])
		"gnome":
			var g = game.spawn("prop", at - fwd * 2.6 + Vector3.UP * 0.6, {"mass": 45.0, "fragility": 0.0, "name": "", "bounce": 0.2,
				"life": 30.0, "parts": [
				{"shape": "cyl", "radius": 0.35, "height": 0.7, "color": Color(0.2, 0.35, 0.8)},
				{"shape": "sphere", "radius": 0.28, "offset": Vector3(0, 0.55, 0), "color": Color(1.0, 0.82, 0.7)},
				{"shape": "cyl", "radius": 0.22, "height": 0.35, "offset": Vector3(0, 0.88, 0), "color": Color(0.9, 0.15, 0.15)},
				{"shape": "cyl", "radius": 0.1, "height": 0.25, "offset": Vector3(0, 1.15, 0), "color": Color(0.9, 0.15, 0.15), "nocol": true},
				{"size": Vector3(0.36, 0.25, 0.12), "offset": Vector3(0, 0.38, -0.3), "color": WHITE, "nocol": true},
			]})
			g.set_meta("last_toucher", r.pid)
			gnomes.append([g, r.pid])
		"coupon":
			v.boost_t = maxf(v.boost_t, 1.6)
			game.fx("poof", at - fwd * 1.2, 1.0)
			game.announce("%s used a COUPON: 50%% off their lap time" % r.name)
		"blower":
			game.fx("steam", at + fwd * 3.0 + Vector3.UP * 0.5, 1.2)
			game.fx("steam", at + fwd * 7.0 + Vector3.UP * 0.5, 1.8)
			var hit := 0
			for o in racers:
				if o == r or not is_instance_valid(o.kart):
					continue
				var d: Vector3 = o.kart.global_position - at
				d.y = 0.0
				if d.length() < 18.0 and d.normalized().dot(fwd) > 0.7:
					o.kart.apply_central_impulse((fwd * 5.0 + d.normalized() * 3.0 + Vector3.UP * 3.0) * o.kart.mass)
					_spin(o, 0.9, r, "leaf-blowered")
					hit += 1
			for e in game.entities.values():
				if is_instance_valid(e) and e is RigidBody3D and not e.has_meta("is_vehicle") and not e.has_meta("is_player") and not e.freeze:
					var d2: Vector3 = e.global_position - at
					if d2.length() < 14.0 and d2.normalized().dot(fwd) > 0.6:
						e.apply_central_impulse((fwd * 8.0 + Vector3.UP * 4.0) * e.mass)
			if hit == 0:
				game.announce("%s leaf-blowered nobody. The lawn looks great though." % r.name)
		"jet":
			r.jet_t = 3.0
			game.announce("%s strapped the leaf blower on backwards!" % r.name)


func _items_tick(dt: float) -> void:
	# Pies home in a little on the nearest kart ahead
	for pr in pies.duplicate():
		var pie = pr[0]
		if not is_instance_valid(pie) or pie.dead:
			pies.erase(pr)
			continue
		var vel: Vector3 = pie.linear_velocity
		var hv := Vector3(vel.x, 0, vel.z)
		if hv.length() < 1.0:
			continue
		var best = null
		var bd := 40.0
		for o in racers:
			if o.pid == pr[1] or not is_instance_valid(o.kart):
				continue
			var d: Vector3 = o.kart.global_position - pie.global_position
			var dl := d.length()
			if dl < bd and Vector3(d.x, 0, d.z).normalized().dot(hv.normalized()) > 0.8:
				bd = dl
				best = o.kart
		if best != null:
			var want: Vector3 = (best.global_position + Vector3.UP * 0.3 - pie.global_position).normalized() * hv.length()
			pie.linear_velocity = Vector3(lerpf(vel.x, want.x, 0.12), vel.y, lerpf(vel.z, want.z, 0.12))
	# Sprinklers: spin, spray, soak whoever drives over them
	for t in traps.duplicate():
		var sp = t[0]
		t[2] -= dt
		if not is_instance_valid(sp) or t[2] <= 0.0:
			if is_instance_valid(sp):
				game.despawn(sp.eid)
			traps.erase(t)
			continue
		var home: Vector3 = sp.global_position
		sp.global_transform = Transform3D(Basis(Vector3.UP, _clock * 6.0), home)
		if fmod(_clock + t[2], 0.6) < dt:
			game.fx("splash", home + Vector3.UP * 0.4, 0.5)
		for o in racers:
			if not is_instance_valid(o.kart) or (o.pid == t[1] and t[2] > 24.0):
				continue
			var d: Vector3 = o.kart.global_position - home
			if Vector2(d.x, d.z).length() < 1.7 and absf(d.y) < 1.5:
				game.fx("splash", home + Vector3.UP * 0.8, 1.6)
				_spin(o, 1.2, by_pid.get(t[1]), "soaked by a sprinkler")
				game.despawn(sp.eid)
				traps.erase(t)
				break
	# Gnomes: hit one (at speed) and you spin; the gnome goes flying
	for g in gnomes.duplicate():
		var gn = g[0]
		if not is_instance_valid(gn) or gn.dead:
			gnomes.erase(g)
			continue
		for o in racers:
			if not is_instance_valid(o.kart) or o.spin_t > 0.0:
				continue
			var d: Vector3 = o.kart.global_position - gn.global_position
			if d.length() < 1.5 and o.kart.linear_velocity.length() > 4.0:
				gn.apply_central_impulse((o.kart.linear_velocity.normalized() * 6.0 + Vector3.UP * 8.0) * gn.mass)
				_spin(o, 1.0, by_pid.get(g[1]), "gnomed")
				game.fx("poof", gn.global_position, 0.8)
				gnomes.erase(g)
				break


## The jetpack bowls over anyone it touches.
func _jet_bowl(r: Dictionary) -> void:
	for o in racers:
		if o == r or o.spin_t > 0.0 or not is_instance_valid(o.kart):
			continue
		if o.kart.global_position.distance_to(r.kart.global_position) < 2.3:
			o.kart.apply_central_impulse((r.kart.linear_velocity.normalized() * 4.0 + Vector3.UP * 4.0) * o.kart.mass)
			_spin(o, 1.0, r, "bowled over")


func _spin(o: Dictionary, t: float, by, how: String) -> void:
	if o.spin_t > 0.0:
		return
	o.spin_t = t
	o.spun += 1
	o.kart.linear_velocity *= 0.5
	o.kart.boost_t = 0.0
	o.jet_t = 0.0
	lab_m["spinouts"] = lab_m.get("spinouts", 0) + 1
	if by != null and by is Dictionary and by.pid != o.pid:
		by.pies_hit += 1
		game.announce("%s got %s by %s" % [o.name, how, by.name])
	else:
		game.announce("%s got %s" % [o.name, how])


func on_splat(prop, body) -> void:
	var owner: int = prop.get_meta("last_toucher", 0)
	if body.has_meta("is_vehicle"):
		for o in racers:
			if o.kart == body and o.pid != owner:
				game.fx("splat", body.global_position + Vector3.UP * 0.8, 1.4)
				_spin(o, 1.1, by_pid.get(owner), "pied")
				lab_m["pie_hits"] = lab_m.get("pie_hits", 0) + 1


func on_prop_fell(prop) -> void:
	for bx in boxes:
		if bx[0] == prop:
			return
	super.on_prop_fell(prop)


func on_player_fell(p) -> void:
	var r = by_pid.get(p.peer_id)
	if r != null:
		_respawn(r, true)
	else:
		respawn(p, _grid_pos(0) + Vector3.UP)


# ------------------------------------------------------------------ hazards

func _van_tick(dt: float) -> void:
	if van == null or not is_instance_valid(van):
		return
	_van_t += dt
	# Dad backs out across Elm St (beep beep beep), waits, pulls back in. Repeat forever.
	var cyc := fmod(_van_t, 9.0)
	var s := 0.0
	if cyc < 3.0:
		s = 0.0
	elif cyc < 5.0:
		s = smoothstep(3.0, 5.0, cyc)
	elif cyc < 6.5:
		s = 1.0
	else:
		s = 1.0 - smoothstep(6.5, 8.5, cyc)
	van.global_transform = Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(lerpf(14.0, 3.2, s), 0.8, -44))
	if cyc > 3.0 and cyc < 3.0 + dt:
		game.announce("(beep beep beep) Dad is backing out on Elm St")


# ------------------------------------------------------------------ HUD, prompts, results

func _ord(n: int) -> String:
	var suf := "th"
	if n % 100 < 11 or n % 100 > 13:
		suf = ["th", "st", "nd", "rd", "th", "th", "th", "th", "th", "th"][n % 10]
	return "%d%s" % [n, suf]


func _clock_str(t: float) -> String:
	return "%d:%04.1f" % [int(t) / 60, fmod(t, 60.0)]


func hud() -> Dictionary:
	var lines: Array = []
	var order := racers.duplicate()
	order.sort_custom(func(x, y): return x.rank < y.rank)
	for r in order:
		var st := ""
		if r.fin:
			st = "FINISHED %s" % _clock_str(r.fin_t)
		else:
			st = "lap %d/%d" % [mini(r.laps + 1, LAPS), LAPS]
		lines.append("%s  %s%s   %s" % [_ord(r.rank + 1), r.name, " (CPU)" if r.cpu else "", st])
	var center := ""
	if state == "grid":
		center = "GET READY" if _grid_t > 3.0 else ""
	return {"title": title, "timer": time_left, "lines": lines, "center": center}


## Each player's own kart status (position, lap, item, drift) for the prompt line.
func _send_me() -> void:
	for r in racers:
		if r.cpu:
			continue
		var d := {"pos": r.rank + 1, "n": racers.size(), "lap": mini(r.laps + 1, LAPS), "item": r.item, "fin": r.fin,
			"drift": _drift_level(r.charge) if r.drift else -1, "state": state, "jet": r.jet_t > 0.0, "spin": r.spin_t > 0.0}
		if r.pid == 1 or r.pid == multiplayer.get_unique_id():
			_c_me(d)
		elif Net.players.has(r.pid):
			rpc_id(r.pid, "_c_me", d)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_me(d: Dictionary) -> void:
	_me = d


func drive_prompt_for(_p) -> String:
	if _me.is_empty():
		return ""
	var head := "%s of %d   Lap %d/%d" % [_ord(int(_me.pos)), int(_me.n), int(_me.lap), LAPS]
	if _me.fin:
		return "%s   FINISHED! Victory lap: enjoy the neighbourhood" % _ord(int(_me.pos))
	if _me.state == "grid":
		return head + "   [RT / W] gas when it says GO   Hold [{sprint}] + steer to drift"
	var parts: Array = [head]
	var it: String = _me.item
	if it != "":
		parts.append("[{slap}] %s (%s)" % [ITEM_NAMES.get(it, it), ITEM_HOW.get(it, "")])
	else:
		parts.append("No item: hit a YARD SALE box")
	var dl: int = _me.drift
	if dl >= 0:
		parts.append(["DRIFT: keep turning...", "DRIFT: boost ready!", "DRIFT: BIG BOOST!"][dl])
	elif _me.spin:
		parts.append("WHOA")
	else:
		parts.append("Drift: hold [{sprint}] or [{jump}] + turn")
	return "    ".join(PackedStringArray(parts))


func results_text() -> String:
	_rank()
	var lines: Array = ["CUL-DE-SAC CUP", ""]
	var order := racers.duplicate()
	order.sort_custom(func(x, y): return x.rank < y.rank)
	for r in order:
		var t: String = _clock_str(r.fin_t) if r.fin else "DNF (lap %d)" % mini(r.laps + 1, LAPS)
		var bl: String = ("   best lap %.1fs" % r.best_lap) if r.best_lap > 0.0 else ""
		lines.append("%s  %s%s   %s%s" % [_ord(r.rank + 1), r.name, " (CPU)" if r.cpu else "", t, bl])
	lines.append("")
	# The win goes to the best-placed human who finished
	var humans: Array = []
	for r in order:
		if not r.cpu:
			humans.append(r)
	if not humans.is_empty() and humans[0].fin:
		var w: Dictionary = humans[0]
		if w.rank == 0:
			lines.append("%s WINS THE CUP" % w.name)
		else:
			lines.append("%s beat every other human (the neighbours were faster)" % w.name)
		note(w.pid, "Won the Cul-de-sac Cup", "win")
		for k in range(1, mini(3, humans.size())):
			if humans[k].fin:
				note(humans[k].pid, "Podium", "fame")
	elif not humans.is_empty():
		lines.append("No human finished. The neighbours are insufferable now.")
	lines.append("")
	var fastest := {}
	var drifts := {}
	var hits := {}
	var spun := {}
	var swims := {}
	for r in humans:
		if r.best_lap > 0.0:
			fastest[r.pid] = 1000.0 - r.best_lap
		if r.drifts > 0:
			drifts[r.pid] = r.drifts
		if r.pies_hit > 0:
			hits[r.pid] = r.pies_hit
		if r.spun > 0:
			spun[r.pid] = r.spun
		if r.respawns > 0:
			swims[r.pid] = r.respawns
	if not fastest.is_empty():
		var fp := top_of(fastest)
		lines.append("Fastest lap: %s (%.1fs)" % [by_pid[fp].name, 1000.0 - fastest[fp]])
		note(fp, "Fastest lap")
	_award_named(lines, drifts, "Drift royalty: %s (%d drift boosts)", "fame")
	_award_named(lines, hits, "Menace to the neighbourhood: %s (%d karts spun out)", "fame")
	_award_named(lines, spun, "Gnome magnet: %s (spun out %d times)", "shame")
	_award_named(lines, swims, "Took the scenic route: %s (%d trips back to a checkpoint)", "shame")
	if Net.lab.begins_with("kart"):
		_lab_finish(order)
	return "\n".join(PackedStringArray(lines))


func _award_named(lines: Array, d: Dictionary, fmt: String, kind: String) -> void:
	if d.is_empty():
		return
	var b := top_of(d)
	lines.append(fmt % [by_pid[b].name, d[b]])
	note(b, fmt.get_slice(":", 0).strip_edges(), kind)


# ------------------------------------------------------------------ headless lab (--lab=kart / kart_solo / kart_drift)

var _klab_t := 0.0


func _lab_tick(dt: float) -> void:
	if not Net.lab.begins_with("kart"):
		return
	_klab_t += dt
	var me = by_pid.get(1)
	if me == null:
		return
	if Net.lab == "kart_drift":
		_lab_drift(me)
		return
	# The host races on CPU autopilot like everyone else.
	if state == "race" and not me.fin:
		_bot_drive(me, dt)
	if _klab_t > 300.0:
		print("LAB %s timeout" % Net.lab)
		state = "done"


## Drift test: gas up Elm St, drift right, let go, measure the boost.
func _lab_drift(me: Dictionary) -> void:
	var v = me.kart
	var t := _klab_t - 3.6   # after the countdown
	var steer := 0.0
	var b := 0
	if t > 2.0 and t < 3.6:
		steer = 1.0 if t < 3.0 else 0.5
		b = 16
	elif t >= 3.6 and t < 4.6:
		steer = -0.6
	game.inputs[1] = {"m": Vector2.ZERO, "r": Vector2(steer, -1.0), "a": Vector3(0, 0, -1), "b": b}
	var spd: float = v.linear_velocity.length()
	if t > 1.5 and t < 2.0:
		lab_m["speed_before"] = spd
	if t > 2.4 and t < 3.6:
		lab_m["drifting"] = me.drift
		lab_m["charge"] = me.charge
	if t > 3.6 and t < 4.6:
		lab_m["speed_after"] = maxf(lab_m.get("speed_after", 0.0), spd)
	if t > 5.0:
		lab_m["prog"] = me.prog
		lab_report()


func _lab_finish(order: Array) -> void:
	var fin := 0
	var times: Array = []
	var best := 1e9
	for r in order:
		if r.fin:
			fin += 1
			times.append(snappedf(r.fin_t, 0.1))
		if r.best_lap > 0.0:
			best = minf(best, r.best_lap)
	lab_m["racers"] = order.size()
	lab_m["finished"] = fin
	lab_m["times"] = times
	lab_m["best_lap"] = best
	lab_m["lap_len"] = lap_len
	lab_m["race_t"] = race_t
	var host = by_pid.get(1)
	if host != null:
		lab_m["host_place"] = host.rank + 1
		lab_m["host_max_v"] = host.max_v
	lab_report()
