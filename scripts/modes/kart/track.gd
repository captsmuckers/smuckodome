extends RefCounted
## One Cul-de-sac Cup track. kart_race.gd builds exactly one per race (picked by the server, sent to every peer).
## Every track: a loop of waypoints with the finish line at wp[0] = the origin, heading -Z, with the last
## ~25 m before the line running straight up x = 0 from the south (that's where the starting grid sits).
## Subclasses fill the data in define() and build their scenery in build_scene(); hazards in server_props()/tick().

const Build = preload("res://scripts/build.gd")
const ModelHull = preload("res://scripts/model_hull.gd")
const GRASS := Color(0.36, 0.62, 0.28)
const ASPHALT := Color(0.24, 0.24, 0.26)
const CONCRETE := Color(0.78, 0.77, 0.74)
const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const WHITE := Color(0.95, 0.95, 0.95)
const BLACK := Color(0.08, 0.08, 0.08)
const DIRT := Color(0.55, 0.42, 0.28)

var m            # the kart mode (everything we build goes under it)
var id := ""
var title := ""  # shown on the start gate and in the results
var blurb := ""  # one line, announced on the grid
var W := 11.0    # road width
var wp: Array = []
var cum: Array = []
var lap_len := 0.0
var cps: Array = []        # waypoint indices that are checkpoints (0 = finish line)
var box_rows: Array = []   # yard-sale rows: [waypoint a, waypoint b, t along a->b]
var box_n := 4             # boxes per row
## Shortcuts: {"name", "pts": Array[Vector2], "w": width, "from": wp index the bots leave after,
## "to": wp index they rejoin at, "speed": top-speed factor on it, "bot": chance a CPU takes it,
## "respawn": index into pts to respawn at when you fall off it (-1 = main road)}
var shortcuts: Array = []
var curb_props: Array = []  # trash cans by the curb: [segment, t, side]
var fall_y := -1.6          # below this (and not just airborne) = in the water
var offroad := 0.55         # top speed on grass
var grid_cols := 2          # starting grid columns (4 from 9 karts)
## Boost pads (orange chevrons on the road): [centre Vector2, direction Vector2]. A track can list its own in
## define(); otherwise auto_pads() puts one on each of the longest straights.
var pads: Array = []
## The track's sky and light (kart_race.gd _apply_look, on every peer that draws): any of "top", "horizon",
## "haze", "ground" (sky colours), "clouds" (cover 0-1), "sky_energy", "ambient", "sun" (energy), "sun_color",
## "sun_rot", "fog" (colour), "fog_begin", "fog_end", "exposure". {} = the game's usual afternoon.
var look := {}
var night := false   # lamps light up (kit.gd lamp: an OmniLight each), neon glows
const PAD_LEN := 3.4
const PAD_W := 3.2


func setup(mode) -> void:
	m = mode
	define()
	cum = [0.0]
	for i in wp.size():
		cum.append(cum[i] + (wp[i] as Vector2).distance_to(wp[(i + 1) % wp.size()]))
	lap_len = cum[wp.size()]
	if pads.is_empty():
		auto_pads()


## A pad 40 % of the way along each of the (up to) three longest straights, on the centre line.
func auto_pads() -> void:
	var segs: Array = []
	for i in wp.size():
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % wp.size()]
		if a.distance_to(b) >= 26.0 and i != wp.size() - 1:   # (not the grid straight)
			segs.append([a.distance_to(b), i])
	segs.sort_custom(func(x, y): return x[0] > y[0])
	for k in mini(3, segs.size()):
		var i: int = segs[k][1]
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % wp.size()]
		var c := a.lerp(b, 0.4)
		if is_water(c):
			continue
		pads.append([c, (b - a).normalized()])


## Is this spot (XZ, and the kart's height) on a boost pad?
func on_pad(p: Vector2, y: float) -> bool:
	for pd in pads:
		var c: Vector2 = pd[0]
		var d: Vector2 = pd[1]
		var rel := p - c
		if absf(rel.dot(d)) < PAD_LEN * 0.5 + 0.4 and absf(rel.dot(Vector2(-d.y, d.x))) < PAD_W * 0.5 + 0.3 \
				and absf(y - ground_h(c) - 0.42) < 1.2:
			return true
	return false


## Orange chevrons pointing the way the boost pushes, the racing direction d (no collider: you drive over them).
## Each chevron is two arms whose FRONT ends meet just ahead of `at` (owner playtest 2026-12-05: the arms used to be
## turned the other way, so the chevrons pointed back down the track).
func build_pads() -> void:
	for pd in pads:
		var c: Vector2 = pd[0]
		var d: Vector2 = pd[1]
		var y := ground_h(c)
		var yaw := rad_to_deg(yaw_of(d))
		Build.box(m, Vector3(PAD_W, 0.03, PAD_LEN), w3(c, y + 0.075), Color(0.12, 0.1, 0.1), Vector3(0, yaw, 0), false)
		for arm in chevron_arms(pd):
			Build.box(m, Vector3(0.32, 0.03, CHEVRON_ARM), w3(arm[0], y + 0.09), Color(1.0, 0.55 + int(arm[2]) * 0.12, 0.1),
				Vector3(0, arm[1], 0), false)


const CHEVRON_ARM := 1.35


## The chevron arms of one pad: [[centre Vector2, yaw degrees, chevron 0-2], ...]. Arm centres sit behind and
## beside the tip; each arm is turned so its front end leans in toward the centre line (a ">" along d).
func chevron_arms(pd: Array) -> Array:
	var c: Vector2 = pd[0]
	var d: Vector2 = pd[1]
	var yaw := rad_to_deg(yaw_of(d))
	var out: Array = []
	for k in 3:
		var at := c + d * (k - 1) * 1.0
		for side: float in [-1.0, 1.0]:
			out.append([at - d * 0.28 + Vector2(-d.y, d.x) * side * 0.55, yaw + side * 50.0, k])
	return out


## Lab check (kart_procgen): every chevron points the way its pad pushes (the arms' front ends meet ahead of
## their back ends along d). "" = fine.
func check_pad_arrows() -> String:
	for i in pads.size():
		var d: Vector2 = pads[i][1]
		var front := Vector2.ZERO
		var back := Vector2.ZERO
		for arm in chevron_arms(pads[i]):
			var ax := Vector2(-sin(deg_to_rad(arm[1])), -cos(deg_to_rad(arm[1])))   # (the arm's local -Z, as yaw_of)
			front += (arm[0] as Vector2) + ax * CHEVRON_ARM * 0.5
			back += (arm[0] as Vector2) - ax * CHEVRON_ARM * 0.5
		var spread_f := 0.0
		var spread_b := 0.0
		var arms := chevron_arms(pads[i])
		var perp := Vector2(-d.y, d.x)
		for arm in arms:
			var ax := Vector2(-sin(deg_to_rad(arm[1])), -cos(deg_to_rad(arm[1])))
			spread_f += absf(((arm[0] as Vector2) + ax * CHEVRON_ARM * 0.5 - pads[i][0]).dot(perp))
			spread_b += absf(((arm[0] as Vector2) - ax * CHEVRON_ARM * 0.5 - pads[i][0]).dot(perp))
		if (front - back).dot(d) <= 0.0 or spread_f >= spread_b:
			return "pad %d at %s points backwards" % [i, str(pads[i][0])]
		# the push is the racing direction: along the lap at the pad's spot
		var rd: Array = road_dist(pads[i][0])
		var a: Vector2 = wp[rd[1]]
		var b: Vector2 = wp[(int(rd[1]) + 1) % wp.size()]
		if d.dot((b - a).normalized()) < 0.7:
			return "pad %d at %s pushes against the racing line" % [i, str(pads[i][0])]
	return ""


# ------------------------------------------------------------------ for subclasses

func define() -> void:
	pass


func build_scene() -> void:
	pass


## Server: hazards and loose props.
func server_props() -> void:
	pass


## Server, every race tick.
func tick(_dt: float) -> void:
	pass


## Server: track features that act on one kart (trampolines...). pos is the kart's XZ.
func on_kart(_r: Dictionary, _pos: Vector2) -> void:
	pass


## Things CPU karts steer round: [[centre Vector2, radius], ...]
func obstacles() -> Array:
	return []


## CPU karts: wait here for now? (closed doors ahead...)
func bot_hold(_p: Vector2) -> bool:
	return false


func ground_h(_p: Vector2) -> float:
	return 0.0


## Over water? (falling below fall_y here = splash and respawn)
func is_water(_p: Vector2) -> bool:
	return false


## Off the road but not grass (bridges, decks...)
func no_grass(_p: Vector2) -> bool:
	return false


# ------------------------------------------------------------------ geometry helpers

func w3(p: Vector2, y := 0.0) -> Vector3:
	return Vector3(p.x, y, p.y)


## A point on the ground, dy above it.
func g3(p: Vector2, dy := 0.0) -> Vector3:
	return Vector3(p.x, ground_h(p) + dy, p.y)


static func seg(p: Vector2, a: Vector2, b: Vector2) -> Array:
	var ab := b - a
	var t := clampf((p - a).dot(ab) / maxf(ab.length_squared(), 0.0001), 0.0, 1.0)
	return [p.distance_to(a + ab * t), t]


## Distance from p to the main road centre line (and the segment index it's nearest to).
func road_dist(p: Vector2) -> Array:
	var bd := 1e9
	var bi := 0
	for i in wp.size():
		var r := seg(p, wp[i], wp[(i + 1) % wp.size()])
		if r[0] < bd:
			bd = r[0]
			bi = i
	return [bd, bi]


## Nearest shortcut: [distance to its centre line, shortcut index] ([1e9, -1] if there are none).
func shortcut_dist(p: Vector2) -> Array:
	var bd := 1e9
	var bi := -1
	for k in shortcuts.size():
		var pts: Array = shortcuts[k].pts
		for i in pts.size() - 1:
			var d: float = seg(p, pts[i], pts[i + 1])[0]
			if d < bd:
				bd = d
				bi = k
	return [bd, bi]


func dir_at(i: int) -> Vector2:
	var n := wp.size()
	return ((wp[(i + 1) % n] as Vector2) - (wp[(i - 1 + n) % n] as Vector2)).normalized()


static func yaw_of(d: Vector2) -> float:
	return atan2(-d.x, -d.y)   # local -Z points along d


func row_center(row: Array) -> Vector2:
	return (wp[row[0]] as Vector2).lerp(wp[row[1]], row[2])


func row_right(row: Array) -> Vector2:
	var d: Vector2 = ((wp[row[1]] as Vector2) - (wp[row[0]] as Vector2)).normalized()
	return Vector2(-d.y, d.x)


## Starting grid slot i (behind the line, facing -Z): two staggered columns for up to 8 karts, four for
## 9-16 (review 3.8 S2: slot 8+ used to start 21 m back). kart_race.gd sets grid_cols (sent to every peer).
func grid_pos(i: int) -> Vector3:
	if grid_cols == 4:
		var k := i % 16
		var col := k % 4
		var p4 := Vector2((col - 1.5) * 2.5, 5.0 + (k / 4) * 3.6 + (col % 2) * 1.2)
		return g3(p4, 0.75)
	var p := Vector2(-2.6 if i % 2 == 0 else 2.6, 5.0 + (i % 8) * 2.6 + (i / 8) * 21.0)
	return g3(p, 0.75)


func grid_slots() -> int:
	return 16 if grid_cols == 4 else 8


# ------------------------------------------------------------------ shared builders

func build() -> void:
	build_scene()
	build_start()
	build_signs()
	build_pads()


## Flat asphalt: a slab per segment plus a disc at each corner, centre dashes and edge lines on the straights.
func build_flat_road(color := ASPHALT, lines := true, skip_lines: Callable = Callable()) -> void:
	var n := wp.size()
	for i in n:
		var a: Vector2 = wp[i]
		var b: Vector2 = wp[(i + 1) % n]
		var d := b - a
		var mid := (a + b) * 0.5
		var yaw := rad_to_deg(yaw_of(d))
		Build.box(m, Vector3(W, 0.04, d.length()), w3(mid, 0.03), color, Vector3(0, yaw, 0), false)
		Build.cyl(m, W * 0.5, 0.04, w3(a, 0.028), color, Vector3.ZERO, false)
		if not lines or (skip_lines.is_valid() and skip_lines.call(i)):
			continue
		if d.length() > 18.0:
			var k := 3.0
			while k < d.length() - 3.0:
				Build.box(m, Vector3(0.18, 0.02, 1.8), w3(a + d.normalized() * k, 0.06), Color(0.95, 0.8, 0.2), Vector3(0, yaw, 0), false)
				k += 5.0
		for side: float in [-1.0, 1.0]:
			var off: Vector2 = Vector2(-d.y, d.x).normalized() * side * (W * 0.5 - 0.35)
			Build.box(m, Vector3(0.15, 0.02, d.length()), w3(mid + off, 0.06), Color(0.92, 0.92, 0.9), Vector3(0, yaw, 0), false)


## A flat path along a shortcut (stepping stones, gravel...).
func build_flat_path(sc: Dictionary, color: Color, skip: Callable = Callable()) -> void:
	var pts: Array = sc.pts
	for i in pts.size() - 1:
		var a: Vector2 = pts[i]
		var b: Vector2 = pts[i + 1]
		if skip.is_valid() and skip.call((a + b) * 0.5):
			continue
		var d := b - a
		Build.box(m, Vector3(sc.w * 0.7, 0.03, d.length()), w3((a + b) * 0.5, 0.02), color, Vector3(0, rad_to_deg(yaw_of(d)), 0), false)
		Build.cyl(m, sc.w * 0.35, 0.03, w3(a, 0.018), color, Vector3.ZERO, false)


func build_start() -> void:
	var y := ground_h(Vector2.ZERO)
	var cells := int(W / 0.5)
	for k in cells:
		for row in 2:
			Build.box(m, Vector3(0.5, 0.02, 0.5), Vector3(-W * 0.5 + 0.25 + k * 0.5, y + 0.065, -0.25 + row * 0.5), WHITE if (k + row) % 2 == 0 else BLACK, Vector3.ZERO, false)
	if Build.model(m, "toycar/gate-finish", Vector3(0, y, 0), Vector3(W + 2.0, 0, 0), 0.0) == null:
		for side: float in [-1.0, 1.0]:
			Build.box(m, Vector3(0.3, 4.5, 0.3), Vector3(side * (W * 0.5 + 0.8), y + 2.25, 0), WHITE, Vector3.ZERO, false)
		Build.box(m, Vector3(W + 2.0, 0.8, 0.3), Vector3(0, y + 4.5, 0), Color(0.9, 0.2, 0.3), Vector3.ZERO, false)
	for side: float in [-1.0, 1.0]:
		Build.collider(m, Vector3(0.5, 5, 0.5), Vector3(side * (W * 0.5 + 0.8), y + 2.5, 0))
	Build.hint(m, title, Vector3(0, y + 6.2, 0), 110, Color(1, 0.85, 0.3), 45.0)
	for i in grid_slots():
		var g := grid_pos(i)
		Build.box(m, Vector3(1.8, 0.02, 0.12), Vector3(g.x, g.y - 0.685, g.z - 1.2), WHITE, Vector3.ZERO, false)


## A YARD SALE sign next to each item row.
func build_signs() -> void:
	for row in box_rows:
		var c := row_center(row)
		var rt := row_right(row)
		var sp := c + rt * (W * 0.5 + 1.2)
		var y := ground_h(sp)
		Build.box(m, Vector3(0.1, 1.2, 0.1), w3(sp, y + 0.6), DARK_WOOD, Vector3.ZERO, false)
		var sy := rad_to_deg(yaw_of(rt)) + 90.0
		Build.box(m, Vector3(1.6, 0.8, 0.06), w3(sp, y + 1.4), Color(1.0, 0.95, 0.5), Vector3(0, sy, 0), false)
		for back in [false, true]:   # the words go on the board itself, both faces
			var bl := Build.label(m, "YARD SALE\nEVERYTHING FREE", w3(sp, y + 1.4) + Basis(Vector3.UP, deg_to_rad(sy)) * Vector3(0, 0, -0.035 if back else 0.035), 28, Color(0.75, 0.15, 0.1), false)
			bl.pixel_size = 0.006
			bl.outline_size = 0
			bl.shaded = true
			bl.double_sided = false
			bl.rotation_degrees.y = sy + (180.0 if back else 0.0)


## Where the item boxes of every row sit (a classic row is [a, b, t]: "full"; seeded rows add a pattern).
func box_spots() -> Array:
	var out: Array = []
	for row in box_rows:
		out += _row_spots(row)
	return out


## Knock-over trash cans by the curbs.
func spawn_curb_props() -> void:
	for k in curb_props.size():
		var p := _can_pos(k, k < curb_flip.size() and bool(curb_flip[k]))   # (a box seed may flip it to the other curb)
		m.game.spawn("prop", g3(p, 0.5), {"shape": "cyl", "radius": 0.35, "height": 0.95, "mass": 8.0, "fragility": 0.0,
			"color": Color(0.3, 0.42, 0.32), "model": "furniture/trashcan", "name": ""})


## A suburban house facing `face`, with a driveway to the road edge at `edge`, a mailbox and maybe a tree.
## All random numbers are drawn up front so every peer (with or without models) stays in sync.
func house(pos: Vector2, face: Vector2, edge: Vector2, along: Vector2, rng: RandomNumberGenerator, drive := true) -> void:
	var yaw := rad_to_deg(atan2(face.x, face.y))
	var hn: String = "suburban/" + Build.HOUSES[rng.randi() % Build.HOUSES.size()]
	var width := rng.randf_range(10.5, 12.0)
	var wall_c: Color = [Color(0.93, 0.88, 0.78), Color(0.8, 0.85, 0.95), Color(0.95, 0.85, 0.75)][rng.randi() % 3]
	var mail_c: Color = [Color(0.2, 0.3, 0.7), Color(0.8, 0.2, 0.2), BLACK][rng.randi() % 3]
	var has_tree := rng.randf() < 0.6
	var tree_n: String = Build.TREES[rng.randi() % Build.TREES.size()]
	var tree_h := rng.randf_range(5.0, 7.5)
	var tree_y := rng.randf() * 360.0
	var y := ground_h(pos)
	if Build.model(m, hn, w3(pos, y), Vector3(width, 0, 0), yaw) == null:
		Build.box(m, Vector3(8, 4.5, 8), w3(pos, y + 2.25), wall_c, Vector3(0, yaw, 0), false)
	# (the model's own triangles: the old 8.5 x 6 x 8.5 box stuck out up to 2 m round the roof and porch; houses
	# here are 10-14 m tall, so even convex pieces bridged half-metre window bays. Karts only, nobody walks on them)
	ModelHull.solid(m, hn, w3(pos, y), Vector3(width, 0, 0), yaw, false, {"kind": "trimesh"}, [Vector3(8.5, 6, 8.5), w3(pos, y + 3.0)])
	if drive:
		var dw_a := pos + face * 4.2
		var dd := edge - dw_a
		Build.box(m, Vector3(3.2, 0.03, dd.length()), w3((dw_a + edge) * 0.5, y + 0.02), Color(0.7, 0.7, 0.68), Vector3(0, rad_to_deg(yaw_of(dd)), 0), false)
		var mb := edge + along * 2.8 - face * 1.0
		Build.box(m, Vector3(0.08, 1.0, 0.08), w3(mb, y + 0.5), DARK_WOOD, Vector3.ZERO, false)
		Build.box(m, Vector3(0.3, 0.3, 0.5), w3(mb, y + 1.1), mail_c, Vector3(0, yaw, 0), false)
	if has_tree:
		var tp := pos + face * 2.0 + along * 6.5
		if road_dist(tp)[0] > W * 0.5 + 3.0 and shortcut_dist(tp)[0] > 5.0:
			Build.model(m, tree_n, g3(tp), Vector3(0, tree_h, 0), tree_y)
			ModelHull.trunk(m, tree_n, g3(tp), Vector3(0, tree_h, 0), tree_y, 0.6, 3.0)


# ------------------------------------------------------------------ seeded item-box rows (the track never changes)
# A race's box seed (0 = the classic rows) picks ROWS_PICKED of the track's row_cands, jitters each along its
# segment (ROW_JITTER of the segment), gives it a pattern and flips trash cans to the other curb. Every peer
# builds the YARD SALE signs from it (the seed rides on _c_track with the track id); the boxes and cans are
# server props. Validator: check_rows(). Lab kart_procgen (kart_race.gd).

const ROWS_PICKED := 4
const ROW_JITTER := 0.15
const ROW_CLEAR := 6.0        # m from a box to a pad, a ramp lip / hazard, a checkpoint line or the grid
const ROW_SPACING := 20.0     # m of lap between two rows
const ROW_TRIES := 8
const CAN_HAZARD_CLEAR := 16.0   # m: a trash can moved to the other curb stays this far from keep_away()
const PATTERNS := ["full", "stagger", "split"]

## Candidate rows: [waypoint a, waypoint b, t, "mouth" side (+1 right / -1 left of the road toward a shortcut
## mouth just ahead, 0 none)]. The classic rows are among them.
var row_cands: Array = []
var curb_flip: Array = []     # per curb_props entry: true = on the other curb (seeded; [] = as listed)
var box_seed := 0


## Keep-away segments for the box rows: ramp lips, hedges, moving hazards' paths ([Vector2 a, Vector2 b]).
func keep_away() -> Array:
	return []


## Use box seed s for this track's rows and cans (0 = classic). Call before build() (the signs follow the rows).
func apply_rows(s: int) -> void:
	box_seed = s
	if s <= 0:
		return
	var g := gen_rows(s)
	if not bool(g.fallback):
		box_rows = g.rows
		curb_flip = g.flip


## {"rows", "flip", "tries", "fallback", "why"}: seeded rows that pass check_rows(), or the classic ones.
func gen_rows(s: int) -> Dictionary:
	var Seeded = load("res://scripts/procgen/seeded.gd")
	var why := ""
	for attempt in ROW_TRIES:
		var r = Seeded.new(s, ["kart_rows", id, attempt])
		var rows: Array = []
		for c in r.shuffled(row_cands):
			if rows.size() >= ROWS_PICKED:
				break
			for _j in 4:   # a few jitters before giving up on this candidate
				var t := clampf(float(c[2]) + r.f(-ROW_JITTER, ROW_JITTER), 0.08, 0.92)
				var side := int(c[3]) if c.size() > 3 else 0
				var pat: String = "mouth" if side != 0 and r.chance(0.5) else r.pick(PATTERNS)
				var row := [c[0], c[1], t, pat, side]
				if _row_ok(row) == "" and _spaced(row, rows) and _cans_fit(rows + [row]):
					rows.append(row)
					break
		var flip: Array = []
		for k in curb_props.size():
			flip.append(r.chance(0.5))
		if rows.size() < ROWS_PICKED:
			why = "only %d rows fit" % rows.size()
			continue
		rows.sort_custom(func(x, y): return _row_s(x) < _row_s(y))   # lap order (the signs, the logs)
		for k in flip.size():
			if _can_ok(k, flip[k], rows) != "":
				flip[k] = not flip[k]   # (the other curb; check_rows() rejects it if neither works)
		why = check_rows(rows, flip)
		if why == "":
			return {"rows": rows, "flip": flip, "tries": attempt + 1, "fallback": false, "why": ""}
	return {"rows": box_rows, "flip": [], "tries": ROW_TRIES, "fallback": true, "why": why}


## Lap distance (m) of a row.
func _row_s(row: Array) -> float:
	return float(cum[row[0]]) + (wp[row[0]] as Vector2).distance_to(wp[row[1]]) * float(row[2])


func _spaced(row: Array, rows: Array) -> bool:
	for o in rows:
		var d := absf(_row_s(row) - _row_s(o))
		if minf(d, lap_len - d) < ROW_SPACING:
			return false
	return true


## The validator for a whole layout: "" = fine. Every row passes _row_ok, rows ROW_SPACING apart, ROWS_PICKED of
## them, and every trash can is clear of the boxes and of the shortcut mouths.
func check_rows(rows: Array, flip: Array) -> String:
	if rows.size() != ROWS_PICKED:
		return "%d rows" % rows.size()
	for k in rows.size():
		var w := _row_ok(rows[k])
		if w != "":
			return "row %d: %s" % [k, w]
		if not _spaced(rows[k], rows.slice(k + 1)):
			return "rows %d and the next are too close" % k
	for k in curb_props.size():
		var w := _can_ok(k, k < flip.size() and bool(flip[k]), rows)
		if w != "":
			return w
	return ""


## One row: every box on the road (road_dist < W/2 - 0.8) and ROW_CLEAR from pads, keep-away segments,
## checkpoint lines and the grid; its sign off the road, off the shortcuts, out of the water.
func _row_ok(row: Array) -> String:
	for p3 in _row_spots(row):
		var p := Vector2(p3.x, p3.z)
		if float(road_dist(p)[0]) >= W * 0.5 - 0.8:
			return "a box off the road"
		for pd in pads:
			var c: Vector2 = pd[0]
			var d: Vector2 = pd[1]
			var rel := p - c
			if Vector2(maxf(absf(rel.dot(d)) - PAD_LEN * 0.5, 0.0), maxf(absf(rel.dot(Vector2(-d.y, d.x))) - PAD_W * 0.5, 0.0)).length() < ROW_CLEAR:
				return "a box by a boost pad"
		for ka in keep_away():
			if float(seg(p, ka[0], ka[1])[0]) < ROW_CLEAR:
				return "a box by a ramp / hazard"
		for ci in cps:
			var c: Vector2 = wp[ci]
			var dd := dir_at(ci)
			var acr := Vector2(-dd.y, dd.x) * (W * 0.5 + 1.0)
			if float(seg(p, c - acr, c + acr)[0]) < ROW_CLEAR:
				return "a box by a checkpoint line"
		for gi in 16:
			for cols in [2, 4]:
				var g := _grid_at(gi, cols)
				if p.distance_to(g) < ROW_CLEAR:
					return "a box by the grid"
	var sp := row_center(row) + row_right(row) * (W * 0.5 + 1.2)
	if float(road_dist(sp)[0]) < W * 0.5 + 0.3 or float(shortcut_dist(sp)[0]) < 3.5 or is_water(sp):
		return "the sign is on a road or in the water"
	return ""


func _grid_at(i: int, cols: int) -> Vector2:
	var keep := grid_cols
	grid_cols = cols
	var g := grid_pos(i)
	grid_cols = keep
	return Vector2(g.x, g.z)


## Trash can k (flipped or not): clear of every box and of the shortcuts.
func _can_ok(k: int, flipped: bool, rows: Array) -> String:
	var p := _can_pos(k, flipped)
	for row in rows:
		for b in _row_spots(row):
			if p.distance_to(Vector2(b.x, b.z)) < 2.5:
				return "a trash can in a box row"
	if float(shortcut_dist(p)[0]) < 4.0:
		return "a trash can in a shortcut mouth"
	if flipped:   # (a can moved to the hazard's side narrows the way round it: Back Alley's truck, sweep 2026-12-05)
		for ka in keep_away():
			if float(seg(p, ka[0], ka[1])[0]) < CAN_HAZARD_CLEAR:
				return "a moved trash can by a hazard"
	return ""


## Can every trash can stand on one curb or the other, clear of these rows?
func _cans_fit(rows: Array) -> bool:
	for k in curb_props.size():
		if _can_ok(k, false, rows) != "" and _can_ok(k, true, rows) != "":
			return false
	return true


func _can_pos(k: int, flipped: bool) -> Vector2:
	var s: Array = curb_props[k]
	var a: Vector2 = wp[s[0]]
	var b: Vector2 = wp[(s[0] + 1) % wp.size()]
	var f := (b - a).normalized()
	return a.lerp(b, s[1]) + Vector2(-f.y, f.x) * float(s[2]) * (-1.0 if flipped else 1.0) * (W * 0.5 - 0.8)


## The boxes of one row (world): "full" = evenly across, "stagger" = every other one 1.5 m further along,
## "split" = two groups at the curbs with the middle open, "mouth" = all bunched on the side of the shortcut
## mouth just ahead (grab one and you're lined up for it).
func _row_spots(row: Array) -> Array:
	var out: Array = []
	var c := row_center(row)
	var rt := row_right(row)
	var fw := Vector2(rt.y, -rt.x)   # along the road
	var pat: String = row[3] if row.size() > 3 else "full"
	var gap := minf(2.6, (W - 1.6) / float(box_n))
	var edge := W * 0.5 - 1.3
	for k in box_n:
		var lat := (k - (box_n - 1) * 0.5) * gap
		var along := 0.0
		match pat:
			"stagger":
				along = 1.5 if k % 2 == 1 else -1.5
			"split":
				var left := k < (box_n + 1) / 2
				var j := k if left else k - (box_n + 1) / 2
				lat = (edge - j * 1.4) * (-1.0 if left else 1.0)
			"mouth":
				lat = (edge - k * 1.4) * float(row[4])
		out.append(g3(c + rt * lat + fw * along, 1.1))
	return out
