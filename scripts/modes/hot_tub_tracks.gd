extends RefCounted
## Hot Tub Rally courses. hot_tub_rally.gd builds exactly one per match: the server picks it (next in the
## rotation, or --track=ID) and tells every peer. Every course runs downhill from wp[0] (the start pad, heading -Z)
## to the last waypoint (the finish line, the last stretch heading roughly -Z).
##   name / blurb   shown on the start gantry, the HUD title, the results and the run-1 announcement
##   w              drivable width (between the curbs / the foot of the banks / the fairway edges)
##   rough          golf only: a slow strip of rough this wide on each side of the fairway
##   lane           autopilot lane (RED keeps -lane, BLUE +lane)
##   edge           "curb" (MAPLE HILL: curbs with gaps), "bank" (STORM DRAIN: sloped concrete banks with a lip),
##                  "rough" (THE BACK NINE: no curbs, hedges on the outside of the bends)
##   obstacles      [segment, t along it, lateral offset, kind]
##   dynamic        [segment, t, kind, (side)]  moving hazards (gusher / range: which side, +1 = right;
##                  spinner: metres off the centre line)
##   split          STORM DRAIN only: [segment, t0, t1, island width]: a concrete island splits the channel
##                  into the RAMP side (left) and the PIPE side (right, a ribbed culvert)

const IDS := ["hill", "creek", "golf"]

const TRACKS := {
	"hill": {
		"name": "MAPLE HILL DRIVE",
		"blurb": "Down the winding street: parked cars, backing-out neighbours, sprinklers, rolling bins.",
		"w": 11.0, "rough": 0.0, "lane": 2.0, "edge": "curb",
		"road": Color(0.3, 0.3, 0.33),
		"wp": [
			Vector3(0, 20, 0), Vector3(0, 17.5, -30), Vector3(18, 15, -48), Vector3(18, 12.5, -76),
			Vector3(-6, 10, -94), Vector3(-6, 7.5, -116), Vector3(14, 5, -132), Vector3(14, 3, -154),
			Vector3(-2, 1.4, -170), Vector3(-2, 0, -190),
		],
		"obstacles": [
			[0, 0.8, 3.0, "cans"],
			[1, 0.5, 0.0, "ramp"],
			[2, 0.3, 3.0, "car"], [2, 0.75, -3.0, "boxes"],
			[3, 0.25, 1.0, "pool"], [3, 0.75, -2.5, "cans"],
			[4, 0.7, -3.0, "car"], [4, 0.75, 2.5, "boxes"],
			[5, 0.35, 0.0, "ramp"],
			[6, 0.3, -2.5, "cans"], [6, 0.8, 3.1, "car"],
			[7, 0.55, 0.0, "boxes"],
		],
		"dynamic": [
			[0, 0.45, "crosser"], [1, 0.15, "roller"], [2, 0.55, "spinner"], [3, 0.5, "crosser"],
			[5, 0.15, "roller"], [5, 0.7, "spinner"], [6, 0.55, "crosser"], [7, 0.3, "spinner"], [8, 0.2, "roller"],
		],
		## Which side curbs exist per segment [left, right] (gaps = shortcuts into the void)
		"curbs": [[1, 1], [1, 0], [0, 1], [1, 1], [1, 0], [0, 1], [1, 1], [1, 0], [1, 1]],
	},
	"creek": {
		"name": "STORM DRAIN RUN",
		"blurb": "Down the concrete creek: a spillway JUMP, the RAMP or the PIPE, then three hairpins.",
		"w": 10.0, "rough": 0.0, "lane": 2.0, "edge": "bank",
		"road": Color(0.6, 0.6, 0.58),
		"wp": [
			Vector3(0, 20, 0), Vector3(0, 18.5, -22), Vector3(-14, 16.5, -42), Vector3(-14, 15.5, -62),
			Vector3(-14, 11.5, -72), Vector3(-14, 10, -108), Vector3(12, 8, -122), Vector3(-10, 6, -138),
			Vector3(14, 4, -154), Vector3(-6, 2, -170), Vector3(-6, 0, -190),
		],
		"obstacles": [
			[0, 0.7, 2.5, "tires"],
			[1, 0.5, -2.0, "trolley"],
			[2, 0.85, 0.0, "kicker"],
			[4, 0.5, -2.9, "ramp"],
			[5, 0.4, 2.0, "ducks"],
			[6, 0.45, -2.0, "tires"],
			[7, 0.5, 2.0, "trolley"],
			[8, 0.45, -2.0, "ducks"],
			[9, 0.4, 2.5, "tires"],
		],
		"dynamic": [
			[1, 0.2, "roller"], [1, 0.65, "swing"], [2, 0.3, "gusher", 1], [5, 0.3, "roller"], [5, 0.75, "gusher", -1],
			[6, 0.5, "swing"], [7, 0.55, "gusher", 1], [8, 0.45, "swing"], [9, 0.5, "gusher", -1],
		],
		"split": [4, 0.2, 0.8, 1.6],
	},
	"golf": {
		"name": "THE BACK NINE",
		"blurb": "Straight down the country club fairway: sand traps, the pond, golf carts, the driving range.",
		"w": 16.0, "rough": 2.5, "lane": 3.5, "edge": "rough",
		"road": Color(0.3, 0.52, 0.24),
		"floor": Color(0.2, 0.34, 0.17),   # the valley far below, darker so the fairway's edge reads
		"wp": [
			Vector3(0, 30, 0), Vector3(0, 28, -30), Vector3(10, 25, -64), Vector3(10, 21, -96),
			Vector3(-8, 16.5, -130), Vector3(-8, 12, -160), Vector3(6, 7.5, -192), Vector3(6, 3.5, -218),
			Vector3(0, 0, -246),
		],
		"obstacles": [
			[0, 0.75, 3.5, "balls"],
			[0, 0.6, -9.3, "tree"], [1, 0.45, -3.5, "sand"], [1, 0.8, 9.3, "tree"],
			[2, 0.55, 5.5, "gcart"], [2, 0.3, -9.3, "tree"],
			[3, 0.3, 4.0, "sand"], [3, 0.72, -3.0, "sand"],
			[4, 0.5, 0.0, "pond"], [4, 0.2, 9.3, "tree"],
			[5, 0.25, -6.0, "gcart"], [5, 0.6, 3.5, "sand"],
			[6, 0.2, 0.0, "ramp"], [6, 0.3, 9.3, "tree"], [6, 0.7, -4.0, "sand"],
			[7, 0.5, -9.3, "tree"],
		],
		"dynamic": [
			[1, 0.2, "golfcart"], [2, 0.25, "spinner", -4.5], [2, 0.8, "range", 1], [3, 0.5, "spinner", 4.5],
			[4, 0.15, "golfcart"], [5, 0.4, "range", -1], [5, 0.85, "spinner", -4.5], [6, 0.85, "golfcart"], [7, 0.5, "range", 1],
		],
	},
}


static func has(id: String) -> bool:
	return TRACKS.has(id)


static func get_track(id: String) -> Dictionary:
	return TRACKS.get(id, TRACKS["hill"])


## The rotation: the next course after the last one played (a fresh match starts on a random one).
static func next_after(last: String) -> String:
	var i := IDS.find(last)
	if i < 0:
		return IDS[randi() % IDS.size()]
	return IDS[(i + 1) % IDS.size()]


# ------------------------------------------------------------------ building (every peer; m = the mode)

const Build = preload("res://scripts/build.gd")
const GRASS := Color(0.36, 0.62, 0.28)
const WATER := Color(0.3, 0.6, 1.0, 0.6)
const TRICKLE := Color(0.35, 0.7, 1.0, 0.55)
const CONCRETE := Color(0.72, 0.71, 0.68)
const LIP := Color(0.62, 0.62, 0.6)
const SAND := Color(0.93, 0.84, 0.6)
const RIB := Color(0.55, 0.56, 0.58)
## Slow-zone radius per obstacle kind (golf)
const ZONE_R := {"sand": 2.6, "pond": 3.4}
## A golf cart: white body, green canopy on posts (crosses the fairway; its long axis is local X)
const GOLF_CART_PARTS := [
	{"size": Vector3(2.4, 0.7, 1.3), "color": Color(0.95, 0.95, 0.92)},
	{"size": Vector3(0.9, 0.5, 1.2), "offset": Vector3(0.2, 0.6, 0), "color": Color(0.2, 0.45, 0.25)},
	{"size": Vector3(2.0, 0.08, 1.4), "offset": Vector3(-0.1, 1.75, 0), "color": Color(0.15, 0.5, 0.25)},
	{"size": Vector3(0.07, 1.1, 0.07), "offset": Vector3(-1.0, 1.2, 0.6), "color": Color(0.8, 0.8, 0.8), "nocol": true},
	{"size": Vector3(0.07, 1.1, 0.07), "offset": Vector3(-1.0, 1.2, -0.6), "color": Color(0.8, 0.8, 0.8), "nocol": true},
	{"size": Vector3(0.07, 1.1, 0.07), "offset": Vector3(0.8, 1.2, 0.6), "color": Color(0.8, 0.8, 0.8), "nocol": true},
	{"size": Vector3(0.07, 1.1, 0.07), "offset": Vector3(0.8, 1.2, -0.6), "color": Color(0.8, 0.8, 0.8), "nocol": true},
	{"shape": "cyl", "radius": 0.18, "height": 0.9, "offset": Vector3(1.0, 0.7, 0), "color": Color(0.25, 0.2, 0.15), "nocol": true},
	{"shape": "sphere", "radius": 0.25, "offset": Vector3(-0.8, -0.3, 0.6), "color": Color(0.1, 0.1, 0.1), "nocol": true},
	{"shape": "sphere", "radius": 0.25, "offset": Vector3(-0.8, -0.3, -0.6), "color": Color(0.1, 0.1, 0.1), "nocol": true},
	{"shape": "sphere", "radius": 0.25, "offset": Vector3(0.8, -0.3, 0.6), "color": Color(0.1, 0.1, 0.1), "nocol": true},
	{"shape": "sphere", "radius": 0.25, "offset": Vector3(0.8, -0.3, -0.6), "color": Color(0.1, 0.1, 0.1), "nocol": true},
]


## A box with any basis (Build.box only takes euler angles).
static func _box(m, size: Vector3, pos: Vector3, c: Color, b: Basis, collide := true) -> Node3D:
	var n := Build.box(m, size, pos, c, Vector3.ZERO, collide)
	n.transform.basis = b
	return n


## A basis whose local X is x and local Y is y (both unit, at right angles).
static func _xy(x: Vector3, y: Vector3) -> Basis:
	return Basis(x, y, x.cross(y))


## One strip of sloped concrete bank: n = outward (horizontal), u = the road's up, length along the road.
## The slope starts at the road edge `edge` and climbs 1.8 m over 1.8 m to a lip.
static func _bank(m, edge: Vector3, n: Vector3, u: Vector3, length: float) -> void:
	var c := cos(PI * 0.25)
	var xs := (n * c + u * c).normalized()
	var ys := (-n * c + u * c).normalized()
	_box(m, Vector3(2.6, 0.3, length), edge + n * 0.9 + u * 0.9 - ys * 0.15, CONCRETE, _xy(xs, ys))
	_box(m, Vector3(0.35, 0.6, length), edge + n * 1.95 + u * 2.0, LIP, _xy(n, u))


static func build_scene(m, id: String) -> void:
	match id:
		"creek":
			_build_creek(m)
		"golf":
			_build_golf(m)


static func _build_creek(m) -> void:
	var W: float = m.ROAD_W
	var wp: Array = m.WP
	var sp: Array = m.TR.split
	for i in wp.size() - 1:
		var fr: Dictionary = m._seg_frame(i)
		var a: Vector3 = fr.a
		var b: Vector3 = fr.b
		var bx: Basis = m.seg_basis(i)
		var mid := (a + b) * 0.5 + Vector3.DOWN * 0.1
		var slope := sqrt(fr.len * fr.len + (a.y - b.y) * (a.y - b.y))
		# the trickle of water down the middle (a sheet of it, with foam bands, down the spillway)
		var steep: bool = (a.y - b.y) / fr.len > 0.2
		if i == int(sp[0]):
			for sd in [-1.0, 1.0]:
				_box(m, Vector3(1.4, 0.02, slope * 0.98), mid + bx.y * 0.115 + bx.x * sd * 2.9, TRICKLE, bx, false)
		else:
			_box(m, Vector3(W - 0.4 if steep else 2.2, 0.02, slope * 0.98), mid + bx.y * 0.115, TRICKLE, bx, false)
		if steep:
			for k in 3:
				_box(m, Vector3(W - 0.6, 0.04, 0.35), mid + bx.y * 0.14 + bx.z * (k - 1) * slope * 0.3, Color(0.9, 0.96, 1.0), bx, false)
		# drain grates every so often
		if i % 3 == 1:
			_box(m, Vector3(1.6, 0.03, 1.0), mid + bx.y * 0.12 + bx.x * (W * 0.5 - 1.2), Color(0.2, 0.2, 0.22), bx, false)
		# the banks, trimmed on the inside of the bends like the curbs on MAPLE HILL
		for side in 2:
			var sgn := -1.0 if side == 0 else 1.0
			var t0: float = m._inside_trim(i, i - 1, sgn)
			var t1: float = m._inside_trim(i, i + 1, sgn)
			var length := slope - t0 - t1
			if length <= 0.5:
				continue
			var n: Vector3 = bx.x * sgn
			var edge := mid + bx.y * 0.1 + n * (W * 0.5) + bx.z * ((t0 - t1) * 0.5)
			_bank(m, edge, n, bx.y, length)
			# Inside a hairpin the two banks meet in a V that a corner-cutting tub climbs into and wedges:
			# a straight concrete wall at the foot of the bank there instead (it slides off it).
			var hairpin := W * 0.5 * tan(deg_to_rad(35.0)) + 0.6
			for e in [[t0, 1.0], [t1, -1.0]]:
				if float(e[0]) < hairpin:
					continue
				var zc: float = (-slope * 0.5 + float(e[0]) + 4.0) * float(e[1])
				_box(m, Vector3(0.4, 1.3, 8.0), mid + bx.y * 0.75 + n * (W * 0.5 + 0.1) + bx.z * zc, LIP, bx)
			# backyard fences along the top of the bank
			if not steep and length > 6.0:
				var top := edge + n * 2.3 + bx.y * 2.3
				Build.fence_line(m, top - bx.z * length * 0.45, top + bx.z * length * 0.45)
	# The outside of every bend: a ring of bank pieces round the joint
	for i in range(1, wp.size() - 1):
		var f0: Vector3 = m._seg_frame(i - 1).f
		var f1: Vector3 = m._seg_frame(i).f
		var ang := f0.signed_angle_to(f1, Vector3.UP)
		if absf(ang) < 0.1:
			continue
		Build.cyl(m, 1.1, 0.02, (wp[i] as Vector3) + Vector3.UP * 0.015, TRICKLE, Vector3.ZERO, false)
		var r0: Vector3 = m._seg_frame(i - 1).right
		var n0: Vector3 = r0 if ang > 0.0 else -r0   # turning left (CCW from above): the outside is on the right
		var steps := maxi(2, ceili(absf(ang) / deg_to_rad(18.0)))
		var piece := 2.0 * (W * 0.5 + 1.8) * tan(absf(ang) / steps * 0.5) + 0.4
		for k in steps:
			var n := n0.rotated(Vector3.UP, ang * (k + 0.5) / steps)
			_bank(m, (wp[i] as Vector3) + n * (W * 0.5), n, Vector3.UP, piece)
		# Hairpins: a round concrete footbridge pier fills the V where the two inside banks meet, so a tub
		# cutting the corner glances off it instead of wedging in the V.
		if absf(ang) > deg_to_rad(70.0):
			var r1: Vector3 = m._seg_frame(i).right
			var bis := (-(r0 + r1) if ang > 0.0 else (r0 + r1)).normalized()
			var tip: Vector3 = (wp[i] as Vector3) + bis * (W * 0.5 / cos(absf(ang) * 0.5) + 0.6)
			Build.cyl(m, 1.7, 4.4, tip + Vector3.UP * 0.6, CONCRETE)
			# the footbridge itself, high over the inside of the bend (visual)
			var deck := tip + Vector3.UP * 3.0
			Build.cyl(m, 2.2, 0.35, deck, Color(0.6, 0.45, 0.3), Vector3.ZERO, false)
	# The split: a concrete island, the RAMP side on the left and a ribbed PIPE (culvert) on the right
	var si := int(sp[0])
	var sbx: Basis = m.seg_basis(si)
	var iw := float(sp[3])
	var p0: Vector3 = m.road_point(si, sp[1], 0.0)
	var p1: Vector3 = m.road_point(si, sp[2], 0.0)
	var il := p0.distance_to(p1)
	_box(m, Vector3(iw, 1.0, il), (p0 + p1) * 0.5 + sbx.y * 0.5, CONCRETE, sbx)
	for e in [p0, p1]:
		Build.cyl(m, iw * 0.5, 1.0, e + Vector3.UP * 0.5, CONCRETE)
	Build.board(m, "< RAMP        PIPE >", p0 + Vector3.UP * 1.0, m._seg_yaw(si), 40, Build.SIGN_INK, Build.SIGN_FACE, 0.5)
	var right: Vector3 = -sbx.x
	var rb := _xy(right, sbx.y)
	var ribs := int(il / 3.0)
	for k in ribs + 1:
		var c: Vector3 = p0.lerp(p1, float(k) / ribs) + sbx.y * 0.1
		var x0 := iw * 0.5
		var x1 := W * 0.5 + 0.6
		for xx in [x0, x1]:
			_box(m, Vector3(0.3, 3.9, 0.35), c + right * xx + sbx.y * 1.95, RIB, rb, false)
		_box(m, Vector3(x1 - x0 + 0.3, 0.3, 0.35), c + right * (x0 + x1) * 0.5 + sbx.y * 3.9, RIB, rb, false)
	# Tyre swings hang from an oak branch over the creek
	for dz in m.DYNAMIC:
		if dz[2] != "swing":
			continue
		var pos: Vector3 = m.road_point(dz[0], dz[1], 0.0)
		var rt: Vector3 = m._seg_frame(dz[0]).right
		Build.model(m, "nature/tree_oak", pos + rt * (W * 0.5 + 3.4) + Vector3.UP * 1.8, Vector3(0, 8, 0), 30.0)
		_box(m, Vector3(W * 0.5 + 3.4, 0.3, 0.3), pos + rt * (W * 0.25 + 1.7) + Vector3.UP * 4.95, Color(0.36, 0.25, 0.16), _xy(rt, Vector3.UP), false)
	# Storm pipes in the banks where the gushers are
	for dz in m.DYNAMIC:
		if dz[2] != "gusher":
			continue
		var out: Vector3 = (m._seg_frame(dz[0]).right as Vector3) * float(dz[3])
		var pp: Vector3 = m.road_point(dz[0], dz[1], 0.0) + out * (W * 0.5 + 0.8) + Vector3.UP * 0.9
		var along: Vector3 = Vector3.UP.cross(out).normalized()
		_cyl_along(m, 0.75, 1.6, pp, Color(0.45, 0.45, 0.47), out, along)
		_cyl_along(m, 0.55, 1.65, pp, Color(0.08, 0.08, 0.1), out, along)


## A visual cylinder lying with its axis along `axis` (side = any vector at right angles to it).
static func _cyl_along(m, r: float, h: float, pos: Vector3, c: Color, axis: Vector3, side: Vector3) -> void:
	var n := Build.cyl(m, r, h, pos, c, Vector3.ZERO, false)
	n.transform.basis = Basis(side, axis, side.cross(axis))


static func _build_golf(m) -> void:
	var W: float = m.ROAD_W
	var fw: float = m.full_w()
	var wp: Array = m.WP
	var stripe := Color(0.45, 0.72, 0.34)
	var rng := RandomNumberGenerator.new()
	rng.seed = 18
	for i in wp.size() - 1:
		var fr: Dictionary = m._seg_frame(i)
		var a: Vector3 = fr.a
		var b: Vector3 = fr.b
		var bx: Basis = m.seg_basis(i)
		var mid := (a + b) * 0.5 + Vector3.DOWN * 0.1
		var slope := sqrt(fr.len * fr.len + (a.y - b.y) * (a.y - b.y))
		# the fairway (the slab under it is the rough) and its mowing stripes
		_box(m, Vector3(W, 0.02, slope), mid + bx.y * 0.11, GRASS, bx, false)
		for k in 4:
			var lat := -W * 0.5 + W / 8.0 * (2 * k + 1)
			_box(m, Vector3(W / 8.0, 0.02, slope * 0.99), mid + bx.y * 0.125 + bx.x * lat, stripe, bx, false)
		# white out-of-bounds stakes along the rough
		var nst := int(slope / 8.0)
		for k in nst:
			for sd in [-1.0, 1.0]:
				var p: Vector3 = mid + bx.y * 0.1 + bx.z * (-slope * 0.5 + (k + 0.5) * slope / nst) + bx.x * sd * (fw * 0.5 - 0.3)
				Build.box(m, Vector3(0.1, 0.7, 0.1), p + Vector3.UP * 0.35, Color(0.97, 0.97, 0.97), Vector3.ZERO, false)
		# trees down the slopes either side
		for sd in [-1.0, 1.0]:
			for k in 3:
				var tp: Vector3 = a.lerp(b, (k + 0.5) / 3.0) + (fr.right as Vector3) * sd * (fw * 0.5 + rng.randf_range(4.0, 9.0))
				if m._near_road(tp, fw * 0.5 + 2.0):
					continue
				Build.model(m, Build.TREES[rng.randi() % Build.TREES.size()], tp + Vector3.DOWN * rng.randf_range(3.0, 5.0),
					Vector3(0, rng.randf_range(7.0, 10.0), 0), rng.randf() * 360.0)
	for i in range(1, wp.size() - 1):
		Build.cyl(m, W * 0.5, 0.02, (wp[i] as Vector3) + Vector3.UP * 0.01, GRASS, Vector3.ZERO, false)
		# hedges round the outside of every bend
		var f0: Vector3 = m._seg_frame(i - 1).f
		var f1: Vector3 = m._seg_frame(i).f
		var ang := f0.signed_angle_to(f1, Vector3.UP)
		var r0: Vector3 = m._seg_frame(i - 1).right
		var n0: Vector3 = r0 if ang > 0.0 else -r0
		for k in 5:
			var n := n0.rotated(Vector3.UP, ang * 0.5 + (k - 2) * 0.2)
			var hp: Vector3 = (wp[i] as Vector3) + n * (fw * 0.5 + 0.5)
			var yaw := rad_to_deg(atan2(n.x, n.z)) + 90.0
			Build.collider(m, Vector3(2.4, 1.0, 0.8), hp + Vector3.UP * 0.5, yaw)
			if Build.model(m, "platformer/hedge", hp, Vector3(2.4, 1.0, 0.8), yaw, true) == null:
				Build.box(m, Vector3(2.4, 1.0, 0.8), hp + Vector3.UP * 0.5, Color(0.2, 0.45, 0.2), Vector3(0, yaw, 0), false)
	# The tee: blue tee markers either side of the start pad
	var s0: Vector3 = wp[0]
	for sd in [-1.0, 1.0]:
		Build.cyl(m, 0.25, 0.3, s0 + Vector3(sd * 6.0, 0.15, 3.0), Color(0.2, 0.4, 0.95), Vector3.ZERO, false)
	# The 18th green past the finish line: the flag, the hole, and the clubhouse behind
	var fin: Vector3 = wp[wp.size() - 1]
	Build.cyl(m, 6.5, 0.04, fin + Vector3(0, 0.02, -6.5), Color(0.4, 0.78, 0.36), Vector3.ZERO, false)
	Build.cyl(m, 0.25, 0.06, fin + Vector3(3, 0.03, -7), Color(0.05, 0.05, 0.05), Vector3.ZERO, false)
	Build.box(m, Vector3(0.08, 3.2, 0.08), fin + Vector3(3, 1.6, -7), Color(0.95, 0.95, 0.95), Vector3.ZERO, false)
	Build.box(m, Vector3(0.9, 0.6, 0.04), fin + Vector3(3.45, 2.9, -7), Color(0.95, 0.2, 0.2), Vector3.ZERO, false)
	if Build.model(m, "suburban/building-type-q", fin + Vector3(0, 0, -20), Vector3(14, 0, 0), 0.0) == null:
		Build.box(m, Vector3(14, 5, 8), fin + Vector3(0, 2.5, -20), Color(0.93, 0.88, 0.78), Vector3.ZERO, false)
	Build.board(m, "COUNTRY CLUB", fin + Vector3(0, 0, -13.5), 0.0, 70)
	# The driving range nets on the side the balls come from
	for dz in m.DYNAMIC:
		if dz[2] != "range":
			continue
		var rt: Vector3 = (m._seg_frame(dz[0]).right as Vector3) * float(dz[3])
		var base: Vector3 = m.road_point(dz[0], dz[1], 0.0) + rt * (fw * 0.5 + 4.0)
		var along: Vector3 = m._seg_frame(dz[0]).f
		for k in [-1.0, 1.0]:
			Build.box(m, Vector3(0.2, 7.0, 0.2), base + along * k * 5.0 + Vector3.UP * 1.0, Color(0.85, 0.85, 0.85), Vector3.ZERO, false)
		_box(m, Vector3(10.0, 5.0, 0.05), base + Vector3.UP * 2.0, Color(0.2, 0.25, 0.2, 0.35), _xy(along, Vector3.UP), false)
		Build.board(m, "DRIVING RANGE", base + rt * 1.5, rad_to_deg(atan2(-rt.x, -rt.z)), 40)


## Static obstacles the mode doesn't build itself (the creek kicker, golf sand traps, the pond, carts, trees).
static func build_obstacle(m, o: Array, pos: Vector3, yaw: float) -> void:
	var seg := int(o[0])
	var bx: Basis = m.seg_basis(seg)
	match o[3]:
		"kicker":
			# full width: everybody gets air off the spillway
			Build.box(m, Vector3(m.ROAD_W - 0.6, 0.25, 3.5), pos + Vector3.UP * 0.42, Color(0.75, 0.55, 0.25), Vector3(13, yaw, 0))
			for k in 3:
				var off: Vector3 = bx.x * (k - 1) * (m.ROAD_W * 0.3)
				Build.box(m, Vector3(0.6, 0.02, 3.2), pos + Vector3.UP * 0.56 + off, Color(0.95, 0.85, 0.2), Vector3(13, yaw, 0), false)
		"sand":
			var sr: float = ZONE_R["sand"]
			Build.cyl(m, sr, 0.03, pos + bx.y * 0.13, SAND, Vector3.ZERO, false).transform.basis = bx
			Build.cyl(m, sr * 0.7, 0.03, pos + bx.y * 0.13 + bx.z * sr * 0.75 + bx.x * sr * 0.3, SAND, Vector3.ZERO, false).transform.basis = bx
		"pond":
			var pr: float = ZONE_R["pond"]
			Build.cyl(m, pr, 0.05, pos + bx.y * 0.14, WATER, Vector3.ZERO, false).transform.basis = bx
			for k in 6:
				var ang := k * TAU / 6.0 + 0.4
				var lp := pos + Vector3(cos(ang), 0, sin(ang)) * (pr - 0.5) + Vector3.UP * 0.16
				Build.model(m, "nature/lily_large" if k % 2 == 0 else "nature/grass_large", lp, Vector3(0, 0.5, 0), k * 50.0)
		"gcart":
			var yb := Basis(Vector3.UP, deg_to_rad(yaw))
			Build.box(m, Vector3(1.3, 0.8, 2.4), pos + Vector3.UP * 0.7, Color(0.95, 0.95, 0.92), Vector3(0, yaw, 0))
			Build.box(m, Vector3(1.4, 0.08, 2.0), pos + Vector3.UP * 2.05, Color(0.15, 0.5, 0.25), Vector3(0, yaw, 0), false)
			for sx in [-0.6, 0.6]:
				for sz in [-0.9, 0.8]:
					Build.box(m, Vector3(0.07, 1.0, 0.07), pos + yb * Vector3(sx, 1.55, sz), Color(0.8, 0.8, 0.8), Vector3.ZERO, false)
			Build.cyl(m, 0.2, 0.9, pos + yb * Vector3(0, 1.3, 1.0), Color(0.25, 0.2, 0.15), Vector3.ZERO, false)
		"tree":
			Build.cyl(m, 0.4, 3.0, pos + Vector3.UP * 1.5, Color(0.4, 0.28, 0.18))
			Build.model(m, "nature/tree_oak", pos, Vector3(0, 7.5, 0), seg * 40.0)
