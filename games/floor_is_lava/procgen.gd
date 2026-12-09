extends RefCounted
## THE FLOOR IS LAVA: procedural floors from hand-made pieces (2026-12-05 pilot; design doc section 0b).
## The host picks a seed; every peer runs generate(seed) and builds the same tower (game.gd _build_layout).
## seed 0 = the classic hand-built tower (game.gd _f_*), which stays as it was.
##
## How a floor is made (gen_floor):
##  1. The floor keeps its room (the theme). Garage first, attic last; the five rooms between are shuffled.
##  2. Three ROUTE pieces of that theme (each a hand-made climb that ends in its own hatch: a ladder, a rope or
##     pipe, climbing holds, or a perch under the hatch to pull yourself up) are picked (lower floors lean to
##     the easy ones, higher floors to the hard ones; different exit kinds when the theme has them) and put
##     against a wall: which wall, where along it (a 0.5 m grid), mirrored or not. Hatches end up >= SPREAD
##     apart, clear of the ceiling lamps, of the roof's water tower (attic) and of the landing spots.
##  3. Three or four DECOY pieces (climbables that go nowhere) go in the room's free wall space, away from
##     the routes, plus the odd prop.
##  4. validate(): scripts/procgen/reach.gd proves every hatch can be climbed to from the floor with the
##     movement a bot always manages (Reach.safe()), that no hatch is too easy (RAMP_MIN / RAMP_SUM moves,
##     no plain staircase), that nothing reaches a hatch in two moves even for a great jumper (Reach.best())
##     and that every decoy is a real dead end for that great jumper (it can't reach a hatch from the top of
##     one without going back down). Any failure rerolls the floor with seed + attempt.
##  5. MAX_ATT failures: that floor falls back to its classic hand-built room.
## Pieces are written in the classic room's coordinates (most are the classic routes, unchanged), with the
## wall they stand against (home). Ctx moves them: it rotates the home wall onto the target wall, mirrors,
## slides along it and records boxes / ladders / ropes as plain data (recs). Nothing is built until the whole
## floor is valid; game.gd then builds recs with the same builders the classic rooms use.
##
## Since the room layouts (2026-12-08, owner: "it reads as random clutter"; rooms.gd, catalogue.gd) steps 2-3
## are generated: every way up is a chain of the designed moves (_way_try, _fast_try) whose perches up to the
## room's furniture height are real furniture at real sizes (a counter, the fridge beside it, a wardrobe, the
## car), standing against the walls where that piece belongs (the chain runs along the wall while it's on
## furniture), and over HUNG_MIN things hung from the ceiling or fixed to a wall; the dead ends are false chains
## built the same way; then the room is furnished (rooms.gd PLAN: counter runs, the dining table, the sofa and
## TV...). The hand-made pieces (USE_LIB) are left out (the classic tower and the fallback rooms are game.gd's).

const Seeded = preload("res://scripts/procgen/seeded.gd")
const Reach = preload("res://scripts/procgen/reach.gd")
const Walk = preload("res://scripts/procgen/walk.gd")
const Rooms = preload("res://games/floor_is_lava/rooms.gd")

const NF := 7
const THEMES := ["garage", "kitchen", "kids", "laundry", "living", "library", "attic"]
const MAX_ATT := 40           # floor rerolls before the classic room is used
const TRIES := 28             # places tried per piece
const SPREAD := 7.0           # hatches at least this far apart (centres)
const MARGIN := 0.5           # between two pieces
const DECOY_AWAY := 2.5       # between a decoy and a route piece
const LAMPS := [Vector2(-7.0, 0.0), Vector2(0.0, 0.0), Vector2(7.0, 0.0)]   # ceiling lamps (game.gd _room)
const SPAWN := Rect2(-8.0, 3.4, 14.0, 4.1)                                    # the garage spawn rows (round_spawn)
const CAM_KEEP := [Vector2(-10.5, 5.5), Vector2(10.5, -5.5)]
## The roof's fixtures (game.gd _f_roof): the attic's hatches stay clear of them.
const ROOF_KEEP := [Rect2(-2.4, -0.4, 2.8, 2.8), Rect2(3.3, 2.5, 1.4, 1.0), Rect2(5.2, -3.1, 1.2, 1.2), Rect2(11.0, 3.6, 1.2, 2.4), Rect2(-9.5, 3.7, 1.0, 1.0)]
## Difficulty ramp per floor (garage .. attic): the fewest moves (Reach.safe()) to the nearest hatch, and to
## all three together; decoys per floor; how much stretch pieces may be pulled apart (wider gaps).
## (2026-12-05 owner: "too easy to find the path ... 0 challenge": was min 4 4 4 4 4 4 5, sum 13 13 14 14 14 15 16,
## decoys 3 3 3 4 4 4 4; now generated chains, false chains and clutter, below.)
const RAMP_MIN := [5, 5, 5, 6, 6, 6, 6]
const RAMP_SUM := [16, 17, 17, 18, 19, 19, 20]
const RAMP_DECOYS := [0, 0, 0, 0, 0, 0, 0]   # (hand decoys: none since the room layouts, 2026-12-08; see USE_LIB)
const RAMP_STRETCH := [0.0, 0.03, 0.05, 0.07, 0.09, 0.11, 0.12]
## Generated pieces (2026-12-05, design doc 0c): per floor, garage .. attic.
const CHAIN_P := [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0]   # a way up is a generated chain of perches (else a hand piece)
## The hand-made pieces (the library below: the classic rooms' routes and decoys, moved to a wall) are out of
## the generated floors since the room layouts (2026-12-08): their boxes were sized for the old coloured blocks
## and no real furniture fits them. Every way up is a chain of furniture (rooms.gd), every dead end a false chain.
const USE_LIB := false
const FALSE_N := [4, 4, 4, 5, 5, 5, 6]        # false chains: they look like the real ones and end in the air
## (MID_N / TEASE_N / JUNK_N, the scattered furniture, clutter and hung shelves: replaced by the room's own
## furniture groups, rooms.gd PLAN, 2026-12-08)
const MANTLE_P := [0.6, 0.55, 0.5, 0.45, 0.4, 0.35, 0.3]   # a chain link is a pull-up (else a jump across a gap)
const ROPE_P := [0.0, 0.1, 0.15, 0.2, 0.25, 0.3, 0.3]      # ... or a rope to climb (from 2 m up)
const DROP_P := [0.0, 0.0, 0.06, 0.08, 0.1, 0.12, 0.14]    # ... or a jump down to a lower perch (a longer way)
const FALSE_AWAY := 2.8       # a false chain's perches over 2.5 m stay this far from the real ways up
## The ways up (fable review 3, Part 2; 2026-12-08). Every generated link is one of the designed moves
## (Reach.designed(): a short jump 2.5 m, a long sprint jump 5.75 m off a 3 m runway, a lunge 1.4 m up between
## two ropes) or a pull-up / climb. Per floor, the kinds of its three ways up:
##   safe  short jumps, pull-ups and ropes (or a hand piece)
##   long1 / long2  the same up to a runway, then one / two long jumps to the top (what comes after a long jump
##         stands alone: nothing else within ISO of it, so there is no way round it)
##   fast  a rope column with two lunges into the hatch, or a lunge and a long jump: quick, for the skilled
## HARD_MIN: every way up from the floor takes at least this many hard moves (long jumps, lunges) even for a
## great jumper (Reach.best()). Floors 1-2 have a fully safe way; from the middle the safe way has one long
## jump; the top floors have no way with fewer than two. Every floor also has a fast way (>= 2 hard moves, at
## least FAST_GAIN quicker than the safe way by Reach.fastest()).
## (Two long-jump ways in one room almost never fit: each needs its landings ISO clear and a runway in line,
## and the room is 25 x 15 m. So from the middle up the third way is a second fast way: both still take the
## hard moves the floor asks for.)
const WAYS := [["safe", "safe", "fast"], ["safe", "safe", "fast"], ["long1", "fast", "fast"], ["long1", "fast", "fast"],
	["long1", "fast", "fast"], ["long2", "fast", "fast"], ["long2", "fast", "fast"]]
const WAY_ORDER := {"long2": 0, "long1": 1, "fast": 2, "safe": 3}   # placed in this order (the biggest first)
const HARD_MIN := [0, 0, 1, 1, 1, 2, 2]
const FAST_GAIN := 0.3        # the fast way is at least this much quicker (estimated) than the safe one
const JUMP_TOP := 5.3         # the highest take-off for a jump (higher, the head hits the 8.7 m ceiling at the top of the arc)
const ISO := 3.0              # nothing whose top is less than ISO_UP under a perch past a long jump comes this close to it
const ISO_UP := 3.5           # (Reach.best() step 3.46: from lower than that nothing reaches up onto it)
const ROPE_UP := 3.3          # (Reach.best() grab_up 3.26: a rope whose foot is higher over you than this you can't jump to)
const BAND_DY := 1.0          # the forbidden band (Reach.designed().band) between surfaces this close in height
const MIN_DECOYS := 3         # dead ends a floor keeps (hand decoys and false chains)
const ELEV := 1.2             # surfaces under this are floor clutter (you walk over them): not in the band rule
const HUNG_MIN := 3.0         # a perch over the room's furniture hangs at least this high (head room under it)
const UP_P := 0.45            # a perch over HUNG_MIN + 0.4 is a wall or hung thing (rooms.gd UPPER) rather than furniture this often
const FALSE_PERCH_MAX := 2.6  # (a false chain's furniture: the small things, they fit where the ways' big pieces left room)
const FILL_MAX := 16          # runs lining the walls' free stretches at most (_fill_walls)
const TALL_DEAD := 3.6         # the room's pieces this tall count as dead ends (a wardrobe you climb that leads nowhere)

var _iso: Array = []          # the perches past a long jump (and the fast way's high ropes) on the floor being made: {"r", "top"}
var _wayp: Array = []         # every perch of the generated ways up: {"r", "top"} (the band rule)
var _elev: Array = []         # every surface / climb of the ways up placed so far: {"r", "top"} (the iso rule for new perches)
var _rm: Rooms = null         # the room being furnished (rooms.gd): its furniture used so far on this floor
var _high := {}               # Rect2 -> top of the things hung over head height on this floor (furniture may stand under them)
const ROOM_IN := Rect2(-12.47, -7.47, 24.94, 14.94)   # where things go (furniture stands against the walls: rooms.gd WALL_GAP)

const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const WHITE := Color(0.95, 0.95, 0.95)

var classic_holes: Array = []   # game.gd HOLES (the fallback)
var lib: Array = []             # per theme: {"routes": [piece], "decoys": [piece], "props": [piece]}


func _init(holes: Array) -> void:
	classic_holes = holes
	_make_lib()


# ------------------------------------------------------------------ the layout

## The theme on each floor: garage, five shuffled, attic.
static func floor_order(tseed: int) -> Array:
	if tseed == 0:
		return [0, 1, 2, 3, 4, 5, 6]
	var r := Seeded.new(tseed, ["fil", "order"])
	return [0] + r.shuffled([1, 2, 3, 4, 5]) + [6]


## The whole tower: {"seed", "order", "floors": [floor]}. floor = {"theme", "holes": [[x, z, w, d]],
## "recs", "routes", "decoys", "attempt", "fallback", "moves", "fails"}. All plain data; game.gd builds it.
func generate(tseed: int) -> Dictionary:
	var order := floor_order(tseed)
	var floors: Array = []
	var below: Array = []
	for k in NF:
		var f := gen_floor(tseed, k, int(order[k]), below)
		floors.append(f)
		below = f.holes
	return {"seed": tseed, "order": order, "floors": floors}


func gen_floor(tseed: int, k: int, theme: int, below: Array) -> Dictionary:
	var fails := {}
	for att in MAX_ATT:
		var rng := Seeded.new(tseed, ["fil", k, THEMES[theme], att])
		var f := _try_floor(rng, k, theme, below)
		if f.has("why"):
			var w := str(f.why)
			fails[w] = int(fails.get(w, 0)) + 1
			continue
		f["attempt"] = att
		f["fails"] = fails
		return f
	return {"theme": theme, "fallback": true, "holes": classic_holes[theme].duplicate(true), "recs": [], "routes": [],
		"decoys": [], "attempt": MAX_ATT, "fails": fails, "moves": []}


func _try_floor(rng: Seeded, k: int, theme: int, below: Array) -> Dictionary:
	var L: Dictionary = lib[theme]
	var reserved: Array = []
	for h in below:
		reserved.append(hole_rect(h).grow(1.0))   # people come up there: keep the column clear
	for a: Vector2 in arrivals(k, below):
		reserved.append(Rect2(a - Vector2(0.7, 0.7), Vector2(1.4, 1.4)))   # (and where they step off it)
	if k == 0:
		reserved.append(SPAWN)
	for cam in CAM_KEEP:   # (two spots kept clear: the room previews' eye-level cameras stand there)
		reserved.append(Rect2(cam - Vector2(0.9, 0.9), Vector2(1.8, 1.8)))
	var used: Array = []
	var route_rects: Array = []
	var holes: Array = []
	var recs: Array = []
	var routes: Array = []
	var decoys: Array = []
	var ids: Array = []
	var ways: Array = []   # per hatch: the kind of way up to it (WAYS)
	_iso = []
	_wayp = []
	_elev = []
	_rm = Rooms.new(theme, rng)
	_high = {}
	# The ways up (WAYS): the big ones first (a fast way, the long-jump ways), the safe ones after. A safe way on
	# a floor that allows one is a hand piece unless CHAIN_P says a generated chain.
	var kinds: Array = (WAYS[k] as Array).duplicate()
	kinds.sort_custom(func(a, b): return int(WAY_ORDER[a]) < int(WAY_ORDER[b]))
	var hand_n := 0
	for kd in kinds:
		if kd == "safe" and not rng.chance(float(CHAIN_P[k])):
			hand_n += 1
	var hand := _pick_routes(rng, L.routes, k, hand_n) if hand_n > 0 else []
	for kd in kinds:
		if kd == "safe" and not hand.is_empty():
			var pc: Dictionary = hand.pop_front()
			var c := _place(rng, pc, k, used, reserved, holes, route_rects)
			if c == null:
				return {"why": "no room for a route"}
			used.append(c.rect)
			route_rects.append(c.rect)
			holes.append(c.holes[0])
			recs.append_array(c.recs)
			for rt in c.routes:
				(rt[0] as Dictionary)["way"] = "hand"
			routes.append_array(c.routes)
			ids.append(pc.id)
			ways.append("hand")
			continue
		var it := _way(rng, k, theme, kd, used, reserved, holes, route_rects)
		if it.is_empty():
			return {"why": "no room for a %s way" % kd}
		used.append_array(it.rects)
		route_rects.append_array(it.rects)
		holes.append(it.hole)
		recs.append_array(it.recs)
		routes.append_array(it.routes)
		ids.append("way." + kd)
		ways.append(kd)
	# The hand decoys: extras like the rest since 2026-12-08 (a decoy that a great jumper can leave for a hatch,
	# Reach.best(), goes; the floor needs MIN_DECOYS dead ends in the end, these and the false chains)
	var extra: Array = []
	var want: int = RAMP_DECOYS[k]
	var got := 0
	for pc in (rng.shuffled(L.decoys) if USE_LIB else []):
		if got >= want:
			break
		var c := _place(rng, pc, k, used, reserved, [], route_rects)
		if c == null:
			continue
		used.append(c.rect)
		extra.append({"kind": "decoy", "recs": c.recs, "rects": [c.rect], "routes": [], "decoys": c.decoys, "id": pc.id})
		got += 1
	for pc in (L.props if USE_LIB else []):
		if rng.chance(0.7):
			var c := _place(rng, pc, k, used, reserved, [], route_rects)
			if c != null:
				used.append(c.rect)
				recs.append_array(c.recs)
				ids.append(pc.id)
	# The extras (2026-12-05): false chains, furniture, hung shelves, floor clutter. Each is one item that the
	# validator may throw out again (below) without rerolling the floor.
	for j in int(FALSE_N[k]):
		var it := _way(rng, k, theme, "false", used, reserved, holes, route_rects)
		if not it.is_empty():
			used.append_array(it.rects)
			extra.append(it)
	if extra.size() + decoys.size() < 1:
		return {"why": "too few dead ends (%d)" % (extra.size() + decoys.size())}   # (before the room is furnished and checked)
	# The room's own furniture (rooms.gd PLAN): runs along the walls, sets out in the room, tall pieces, things
	# hung from the ceiling. Each group is one extra.
	var sets: Array = []
	for g in Rooms.PLAN[theme]:
		var it := _room_group(rng, k, theme, g, used, reserved, holes, route_rects, sets)
		if not it.is_empty():
			used.append_array(it.rects)
			extra.append(it)
			if str(g[0]) == "set":
				sets.append(it.rects[0])
	extra.append_array(_fill_walls(rng, theme, used, reserved, route_rects))
	# Validate everything; an extra that spoils the floor goes: a false chain whose top leads to a hatch (its
	# own decoy leaks), else (a shortcut, a walled-in corner) the first extra that spoils it (found by halving:
	# the core with the first m extras passes, with m + 1 it doesn't), one at a time.
	var core_ok := false
	var dropped := 0
	for pass_i in 40:
		var rep := _check_with(k, recs, decoys, extra, extra.size(), holes, routes, ways, below)
		if not rep.has("why") and int(rep.ndec) < MIN_DECOYS:
			return {"why": "too few dead ends (%d)" % int(rep.ndec)}
		if not rep.has("why"):
			var all_recs := recs.duplicate()
			var all_dec := decoys.duplicate()
			for it in extra:
				all_recs.append_array(it.recs)
				all_dec.append_array(it.decoys)
				if it.has("id"):
					ids.append(it.id)
			return {"theme": theme, "fallback": false, "holes": holes, "recs": all_recs, "routes": routes, "decoys": all_dec,
				"moves": rep.moves, "best": rep.best, "pieces": ids, "extras": extra.size(), "dropped": dropped, "ways": ways,
				"hard": rep.hard, "hard_route": rep.hard_route, "decoys_open": rep.decoys_open, "t_safe": rep.t_safe, "t_fast": rep.t_fast, "h_safe": rep.h_safe, "h_fast": rep.h_fast,
				"safe_moves": rep.safe_moves, "fast_moves": rep.fast_moves}
		if extra.is_empty():
			return {"why": rep.why}
		if rep.has("decoy") and int(rep.own) >= 0:
			extra.remove_at(int(rep.own))
			dropped += 1
			continue
		if not core_ok:
			var rc := _check_with(k, recs, decoys, extra, 0, holes, routes, ways, below)
			if rc.has("why"):
				return {"why": rc.why}
			core_ok = true
		var lo := 0
		var hi := extra.size()
		while hi - lo > 1:
			var mid := (lo + hi) / 2
			if _check_with(k, recs, decoys, extra, mid, holes, routes, ways, below).has("why"):
				hi = mid
			else:
				lo = mid
		extra.remove_at(hi - 1)
		dropped += 1
	return {"why": "extras never settled"}


## validate() and the walk check on the core and the first m extras: the report, with "ndec" (dead ends) and,
## when a decoy leaks, "own" (the extra it belongs to, -1 the core's).
func _check_with(k: int, recs: Array, decoys: Array, extra: Array, m: int, holes: Array, routes: Array, ways: Array, below: Array) -> Dictionary:
	var all_recs := recs.duplicate()
	var all_dec := decoys.duplicate()
	var own: Array = []
	for d in decoys:
		own.append(-1)
	for x in m:
		all_recs.append_array(extra[x].recs)
		for d in extra[x].decoys:
			all_dec.append(d)
			own.append(x)
	var rep := validate(k, all_recs, holes, routes, all_dec, ways, arrivals(k, below))
	if not rep.has("why"):
		var wk := _walk_check(k, all_recs, routes, below)
		if wk.has("why"):
			rep = wk
	rep["ndec"] = all_dec.size()
	if rep.has("decoy"):
		rep["own"] = own[int(rep.decoy)]
	return rep


## Bots walk the floor round anything they can't step onto (game.gd _nav_grid): from where people arrive (the
## garage's spawn rows, the hatches of the floor below) they must get to the foot of every way up.
static func _walk_check(k: int, recs: Array, routes: Array, below: Array) -> Dictionary:
	var rects: Array = []
	for r in recs:
		var f := str(r.f)
		var rr := Rect2()
		var y0 := 0.0
		var top := 0.0
		if f in ["blk", "plat", "hang", "mdl"]:
			rr = Rect2(float(r.x) - float(r.w) * 0.5, float(r.z) - float(r.d) * 0.5, r.w, r.d)
			top = float(r.top)
			y0 = float(r.get("y0", 0.0)) if f in ["blk", "mdl"] else top - 0.25
		elif f == "tower":
			rr = Rect2(float(r.x) - float(r.s) * 0.5, float(r.z) - float(r.s) * 0.5, r.s, r.s)
			top = float(r.top)
		elif f == "solid":
			var sz: Vector3 = r.size
			var c: Vector3 = r.c
			rr = Rect2(c.x - sz.x * 0.5, c.z - sz.z * 0.5, sz.x, sz.z)
			top = c.y + sz.y * 0.5
			y0 = c.y - sz.y * 0.5
		else:
			continue
		if y0 <= 1.6 and top > 1.15:
			rects.append(rr)
	var w = Walk.from_rects(Rect2(-Ctx.HX, -Ctx.HZ, Ctx.HX * 2.0, Ctx.HZ * 2.0), rects, 0.42, 0.5)   # (a bot needs a little more than its body: big furniture makes narrow lanes)
	w.snap = 1.4
	var pts: Array = []
	if k == 0:
		pts.append(SPAWN.get_center())
	for h in below:
		pts.append(Vector2(float(h[0]), float(h[1])))
	for rt in routes:
		var p: Vector3 = rt[0].p
		pts.append(Vector2(p.x, p.z))
	if not w.unreachable(pts).is_empty():
		return {"why": "a way up walled in"}
	return {}


## n route pieces: weighted toward the floor's tier, different exits where the theme has them.
func _pick_routes(rng: Seeded, all: Array, k: int, n := 3) -> Array:
	var want_t := float(k) / 3.0   # 0 on the garage .. 2 in the attic
	var pool: Array = []
	for pc in all:
		if int(pc.moves) >= int(RAMP_MIN[k]):   # (a piece shorter than the floor's minimum would only be rerolled)
			pool.append(pc)
	var out: Array = []
	var exits: Array = []
	while out.size() < n and not pool.is_empty():
		var w: Array = []
		for pc in pool:
			var x := 1.0 / (1.0 + absf(float(pc.tier) - want_t) * 1.5)
			if str(pc.exit) in exits:
				x *= 0.15
			w.append(x)
		var i := rng.pick_weighted(w)
		out.append(pool[i])
		exits.append(str(pool[i].exit))
		pool.remove_at(i)
	return out


## A place for one piece (or null): a wall it fits on, mirrored or not, slid along on a 0.5 m grid.
func _place(rng: Seeded, pc: Dictionary, k: int, used: Array, reserved: Array, holes: Array, route_rects: Array) -> Ctx:
	var is_route := str(pc.kind) == "route"
	for t in TRIES:
		var wall: String = rng.pick(pc.walls)
		var m := -1.0 if rng.chance(0.5) else 1.0
		var db := 0.0
		if float(pc.slide) > 0.0:
			db = rng.on_grid(-float(pc.slide), float(pc.slide), 0.5)
		var s := 1.0
		if bool(pc.stretch):
			s = 1.0 + snappedf(rng.f(0.0, float(RAMP_STRETCH[k])), 0.01)
		var c := Ctx.new()
		c.setup(str(pc.home), wall, m, 0.0, db, s)
		(pc.fn as Callable).call(c)
		var Lw := Ctx.wall_len(wall)
		var lo := -Lw * 0.5 - c.ext_a.x
		var hi := Lw * 0.5 - c.ext_a.y
		if hi < lo - 0.001 or c.ext_b.x < -0.01 or c.ext_b.y > Ctx.wall_len(Ctx.side_of(wall)) - 0.01:
			continue
		var du := 0.0
		if int(pc.corner) != 0:
			du = lo if int(pc.corner) * m < 0.0 else hi
		else:
			var g0 := ceilf(lo / 0.5 - 0.001) * 0.5
			var g1 := floorf(hi / 0.5 + 0.001) * 0.5
			if g1 < g0:
				continue
			du = g0 + 0.5 * float(rng.i(0, int(round((g1 - g0) / 0.5))))
		var c2 := Ctx.new()
		c2.setup(str(pc.home), wall, m, du, db, s)
		(pc.fn as Callable).call(c2)
		var r := c2.rect
		if not Rect2(-Ctx.HX, -Ctx.HZ, Ctx.HX * 2.0, Ctx.HZ * 2.0).grow(0.02).encloses(r):
			continue
		var ok := true
		for u in used:
			if r.grow(MARGIN).intersects(u):
				ok = false
				break
		for u in reserved:
			if ok and r.intersects(u):
				ok = false
		if ok and not _clear_of_ways(r, _top_of(c2.recs)):
			ok = false
		if ok and is_route:
			var hr := hole_rect(c2.holes[0])
			var hc := hr.get_center()
			for h in holes:
				if hc.distance_to(hole_rect(h).get_center()) < SPREAD:
					ok = false
			for lp in LAMPS:
				if Reach.rect_gap(hr, Rect2(lp - Vector2(0.35, 0.35), Vector2(0.7, 0.7))) < 0.3:
					ok = false
			if k == NF - 1:
				for rk in ROOF_KEEP:
					if hr.intersects((rk as Rect2).grow(1.0)):
						ok = false
		elif ok:
			for rr in route_rects:
				if r.grow(DECOY_AWAY).intersects(rr):
					ok = false
		if ok:
			return c2
	return null


## The highest point of a piece's records (surfaces and climbs).
static func _top_of(recs: Array) -> float:
	var t := 0.0
	for r in recs:
		if r.has("top"):
			t = maxf(t, float(r.top))
		if r.has("y1"):
			t = maxf(t, minf(float(r.y1), Ctx.CLEAR))
		if str(r.f) == "solid":
			t = maxf(t, float(r.c.y) + float(r.size.y) * 0.5)
	return t


static func hole_rect(h: Array) -> Rect2:
	return Rect2(float(h[0]) - float(h[2]) * 0.5, float(h[1]) - float(h[3]) * 0.5, float(h[2]), float(h[3]))


# ------------------------------------------------------------------ generated pieces (2026-12-05, design doc 0c)
# Owner: "need a lot more objects per room; it's too easy to find the path ... I can find a path in a second
# or 2". So besides the hand-made pieces against the walls, every floor gets free-standing things made here:
#  - chains: perches climbing from the floor (pull-ups, jumps across gaps, ropes, the odd drop), anywhere in
#    the room. A "real" chain ends in a new hatch (a perch right under it, or a rope down through it); a
#    "false" chain is built the same way and ends in the air, nowhere near a hatch (a soft decoy).
#  - mid: furniture 1.4-2.6 m; tease: shelves hung 3.4-5.4 m up; junk: floor clutter up to 1.1 m (you walk
#    over it, so it never walls anything in).
# Each returns {"kind", "recs", "rects" (each footprint, kept apart on its own), "routes", "decoys", "hole"}
# or {} when it found no room. Everything lies on a 0.1 m grid, axis-aligned.

## A Ctx that places things where they are written (no turning, no mirroring).
static func _ident() -> Ctx:
	var c := Ctx.new()
	c.setup("n", "n", 1.0, 0.0, 0.0, 1.0)
	return c


## r is free: inside the room, off the reserved areas, `margin` clear of everything in used (and of `more`).
## r is free: inside the room, off the reserved areas, `margin` clear of everything in used (and of `more`);
## top (its highest point; INF = unknown, treated as tall): ISO clear of the perches past a long jump unless
## it is ISO_UP lower, and not in the forbidden band from a perch of a way up at about the same height.
## _free() for the room's furniture: it may stand under a thing hung over it with HEAD_ROOM to spare.
const HEAD_ROOM := 2.4


func _free_under(r: Rect2, used: Array, reserved: Array, margin: float, top: float) -> bool:
	return _free(r, _not_over(used, top), reserved, margin, [], top)


## rects less the things hung HEAD_ROOM over a piece `top` high.
func _not_over(rects: Array, top: float) -> Array:
	var keep: Array = []
	for u in rects:
		if not (_high.has(u) and float(_high[u]) - 0.25 >= top + HEAD_ROOM):
			keep.append(u)
	return keep


func _free(r: Rect2, used: Array, reserved: Array, margin: float, more: Array = [], top := INF) -> bool:
	if not ROOM_IN.encloses(r):
		return false
	if top < 3.0:
		# flush on a wall or well off it: no slot to get stuck in between (hung things over head height may be anywhere)
		for g in [r.position.x + Ctx.HX, Ctx.HX - r.end.x, r.position.y + Ctx.HZ, Ctx.HZ - r.end.y]:
			if float(g) > 0.1 and float(g) < 0.6:
				return false
	for u in reserved:
		if r.intersects(u):
			return false
	for u in used:
		if r.grow(margin).intersects(u):
			return false
	for u in more:
		if r.grow(margin).intersects(u):
			return false
	return _clear_of_ways(r, top)


## The iso and band rules alone (see _free).
func _clear_of_ways(r: Rect2, top: float) -> bool:
	for e in _iso:
		if top > float(e.top) - ISO_UP and Reach.rect_gap(r, e.r) < ISO:
			return false
	if top >= ELEV and top < INF:
		var band: Array = Reach.designed().band
		for w in _wayp:
			if absf(top - float(w.top)) <= BAND_DY:
				var g := Reach.rect_gap(r, w.r)
				if g > float(band[0]) and g < float(band[1]):
					return false
	return true


static func _away(r: Rect2, rects: Array, d: float) -> bool:
	for u in rects:
		if Reach.rect_gap(r, u) < d:
			return false
	return true


## A hatch at c (1.4 x 1.4) is fine: in the room, SPREAD from the others, off the lamps and the roof's fixtures.
static func _hatch_ok(c: Vector2, k: int, holes: Array) -> bool:
	var hr := Rect2(c - Vector2(0.7, 0.7), Vector2(1.4, 1.4))
	if not Rect2(-Ctx.HX, -Ctx.HZ, Ctx.HX * 2.0, Ctx.HZ * 2.0).grow(-0.3).encloses(hr):
		return false
	for h in holes:
		if c.distance_to(hole_rect(h).get_center()) < SPREAD:
			return false
	for lp in LAMPS:
		if Reach.rect_gap(hr, Rect2(lp - Vector2(0.35, 0.35), Vector2(0.7, 0.7))) < 0.3:
			return false
	if k == NF - 1:
		for rk in ROOF_KEEP:
			if hr.intersects((rk as Rect2).grow(1.0)):
				return false
	return true


const DIRS := [Vector2(1, 0), Vector2(0, 1), Vector2(-1, 0), Vector2(0, -1)]


## A way up (kind: a WAYS kind: "safe", "long1", "long2", "fast") ending in a new hatch, or a "false" chain built
## the same way that ends in the air (a soft decoy). Each link is a designed move (Reach.designed()) or a
## pull-up / rope. {} when it found no room.
func _way(rng: Seeded, k: int, theme: int, kind: String, used: Array, reserved: Array, holes: Array, route_rects: Array) -> Dictionary:
	for t in (40 if kind in ["safe", "long1", "long2"] else 80):
		var r := _fast_try(rng, k, theme, used, reserved, holes) if kind == "fast" else _way_try(rng, k, theme, kind, used, reserved, holes, route_rects)
		if not r.is_empty():
			if kind != "false":
				_wayp.append_array(r.perches)
				_iso.append_array(r.iso)
			_elev.append_array(r.elev)
			for pp in (r.get("perches", []) if kind == "false" else []):   # (not under the ways up: a body climbing beside one hits it)
				if float(pp.top) >= HUNG_MIN:
					_high[pp.r] = float(pp.top)
			return r
	return {}


## No surface or climb placed so far reaches r: nothing whose top is over `low` within ISO of it.
func _iso_clear(r: Rect2, low: float, mine: Array = []) -> bool:
	for e in _elev:
		if float(e.top) > low and Reach.rect_gap(r, e.r) < ISO:
			return false
	for e in mine:
		if float(e.top) > low and Reach.rect_gap(r, e.r) < ISO:
			return false
	return true


## The band rule for a new perch of a way up (r, top) against everything placed so far and its own perches.
func _band_clear(r: Rect2, top: float, mine: Array) -> bool:
	if top < ELEV:
		return true
	var band: Array = Reach.designed().band
	for e in _elev + mine:
		if float(e.top) >= ELEV and absf(top - float(e.top)) <= BAND_DY:
			var g := Reach.rect_gap(r, e.r)
			if g > float(band[0]) and g < float(band[1]):
				return false
	return true


func _way_try(rng: Seeded, k: int, theme: int, kind: String, used: Array, reserved: Array, holes: Array, route_rects: Array) -> Dictionary:
	var real := kind != "false"
	var D := Reach.designed()
	var fm := _rm.fmax()
	var exit := "none"
	var goal := 0.0
	if real:
		exit = "rim" if rng.chance(0.6) else "rope"
		goal = Ctx.TOPP if exit == "rim" else snappedf(rng.f(4.6, 5.4), 0.1)
	else:
		goal = snappedf(rng.f(3.6, 5.8), 0.1)
	var nlong := 1 if kind == "long1" else (2 if kind == "long2" else 0)
	if not real and k >= 2 and rng.chance(0.5):
		nlong = 1   # (a false chain looks like the real ones: a long jump to nowhere)
	# the long jumps near the top, from the top down (each rises 0 .. the designed rise). They land at JUMP_TOP
	# at most (a jump from higher hits the ceiling); then the exit: a pull-up onto the shelf under the hatch
	# (rim: the landing 1.8 m under it at most) or the rope down through the hatch next to the landing.
	var tail: Array = []
	var target := goal
	if nlong > 0:
		var hl := snappedf(rng.f(Ctx.TOPP - 1.75, JUMP_TOP) if exit == "rim" else rng.f(minf(goal, JUMP_TOP) - 0.6, minf(goal, JUMP_TOP)), 0.1)
		if exit == "rim":
			tail.append(["mantle", goal, {}])
		target = hl
		for i in nlong:
			tail.push_front(["long", target, {}])
			target = snappedf(target - rng.f(0.0, float(D.long.rise)), 0.1)
		if target < ISO_UP + 0.6:
			return {}   # (what's past a long jump must be out of reach from the floor)
	# the climb, as links: [kind, top, furniture]. Up to the room's furniture height (Rooms.fmax()) a perch is a
	# real piece of furniture, its top the height that piece really has (rooms.gd perch_pick()); higher, a thing
	# hung from the ceiling or fixed to a wall.
	var pmax := Rooms.PERCH_MAX if real else FALSE_PERCH_MAX
	var it0 := _rm.perch_pick(0.75, 1.25, pmax)
	if it0.is_empty():
		return {}
	var h0 := float(it0.h)
	var h := h0
	var links: Array = []
	var last_max := 1.5
	var veh := str(it0.it.id) in Rooms.VEHICLES
	while target - h > last_max and links.size() < 10:
		var x := rng.f(0.0, 1.0)
		var lk := "jump"
		# (a real way climbs at least 0.6 m a jump: then a perch two links back is always over BAND_DY lower, so a
		# turn never leaves two of its own perches a band gap apart at one height; no drops on a real way for that)
		var win := [0.6, 0.9] if real else [0.2, 0.9]
		var rise := snappedf(rng.f(float(win[0]), float(win[1])), 0.1)
		if x < float(ROPE_P[k]) and h >= 2.0 and target - h >= 2.6:
			lk = "rope"
			rise = snappedf(rng.f(2.0, 2.4), 0.1)
		elif not real and x < float(ROPE_P[k]) + float(DROP_P[k]) and h >= 3.0 and links.size() >= 2 and str(links[-1][0]) != "drop":
			lk = "drop"
			win = [-0.9, -0.4]
			rise = -snappedf(rng.f(0.4, 0.9), 0.1)
		elif rng.chance(float(MANTLE_P[k])) or h > JUMP_TOP:
			lk = "mantle"   # (over JUMP_TOP a jump hits the ceiling: pull-ups only)
			win = [1.1, 1.5]
			rise = snappedf(rng.f(1.1, 1.5), 0.1)
		var top := snappedf(h + rise, 0.1)
		var itm := {}
		# (up high, now and then a thing on the wall or hung from the ceiling instead of furniture: a wall cabinet,
		# a shelf, a lamp, the pot rack)
		var up_obj := top > HUNG_MIN + 0.4 and rng.chance(UP_P if real else 0.8)
		if lk != "rope" and top <= fm + 0.001 and not up_obj:
			itm = _rm.perch_pick(h + float(win[0]), minf(h + float(win[1]), fm), pmax)
			if itm.is_empty() and lk == "mantle":
				itm = _rm.perch_pick(h + 0.8, minf(h + 1.7, fm), pmax)   # (a shorter or a longer pull-up onto furniture)
			if not itm.is_empty() and veh and str(itm.it.id) in Rooms.VEHICLES:
				itm = {}
			if itm.is_empty():
				if top < HUNG_MIN and h + float(win[1]) < HUNG_MIN:
					return {}
			else:
				top = float(itm.h)
				veh = veh or str(itm.it.id) in Rooms.VEHICLES
		if itm.is_empty() and lk != "rope" and top <= HUNG_MIN:
			# over the furniture but under HUNG_MIN: a thing hung there leaves no head room under it (a body
			# climbing onto the piece beside it hits it): a pull-up to HUNG_MIN instead, if the rise allows
			var t2 := snappedf(maxf(top, HUNG_MIN + 0.05), 0.1)
			if t2 - h > 1.75 + 0.001 or lk == "drop":   # (a pull-up of up to 1.75 m: under Reach.safe() step 1.82)
				return {}
			if lk == "jump" and t2 - h > 0.9 + 0.001:
				lk = "mantle"
			top = t2
		h = top
		links.append([lk, h, itm])
	if target - h > last_max:
		return {}
	var plain := true   # (pull-ups only would be a staircase: the validator throws that out)
	for l in links:
		if str(l[0]) != "mantle":
			plain = false
	if plain and real and nlong == 0:
		return {}
	var fin := target - h
	if fin > 0.05 or (real and exit == "rim" and nlong == 0):
		if fin < 1.0 and h > JUMP_TOP:
			return {}
		links.append(["mantle" if fin >= 1.0 else "jump", target, {}])
	links.append_array(tail)
	if real and links.size() < int(RAMP_MIN[k]) - 1:
		return {}   # (too short for this floor: a real way is at least as long as the floor's minimum + 1)
	var iso_from := links.size() - tail.size()   # from here on: the long jumps (and the pull-up onto the hatch shelf after them): what they land on stands alone
	# lay the perches out: a walk on the grid's axes, turning now and then, each perch clear of the others. The
	# furniture stands where it belongs: a piece that goes against a wall starts the way there and the way runs
	# along that wall while it's on furniture (a counter, the fridge beside it, a jump to the pantry...).
	var col: Array = PAL[theme]
	var pr: Array = []      # perches: {"r": Rect2, "top", "how", "d", "gap", "run_d", "it", "n", "pair", "f", "wall"}
	var ropes: Array = []   # mid-way ropes: {"p": Vector2, "y0", "y1", "at": link index}
	var p0 := _first_perch(rng, it0, h0, used, reserved, real)
	if p0.is_empty():
		return {}
	var r0: Rect2 = p0.r
	if not _free(r0, used, reserved, 0.5, [], h0) or not _chain_away(real, r0, h0, route_rects):
		return {}
	if real and not _band_clear(r0, h0, []):
		return {}
	p0["top"] = h0
	pr.append(p0)
	var dir: Vector2 = DIRS[rng.i(0, 3)]
	if p0.wall != Vector2.ZERO:
		dir = Vector2(-p0.wall.y, p0.wall.x) * (1.0 if rng.chance(0.5) else -1.0)   # (along its wall)
	for li in links.size():
		var lk := str(links[li][0])
		var top := float(links[li][1])
		var itm: Dictionary = links[li][2]
		var a: Rect2 = pr[-1].r
		var aw: Vector2 = pr[-1].get("wall", Vector2.ZERO)
		var last := li == links.size() - 1
		var nxt := str(links[li + 1][0]) if li + 1 < links.size() else ""
		var iso := real and li >= iso_from
		var ok := false
		var cand: Array = [dir, Vector2(dir.y, -dir.x), Vector2(-dir.y, dir.x)]
		if lk == "long" and pr[-1].get("run_d") != null:
			cand = [pr[-1].run_d]   # straight on off the runway's far end
		else:
			# on, left or right (never back): along the wall while on furniture, else the way toward the middle of
			# the room first (a way of 2.5 m jumps and long jumps leaves the room fast), with some chance in it
			var mid := -a.get_center() / Vector2(Ctx.HX, Ctx.HZ)
			var sc := {}
			for q: Vector2 in cand:
				var along := 1.0 if aw != Vector2.ZERO and absf(q.dot(aw)) < 0.1 else 0.0
				sc[q] = q.dot(mid) + rng.f(-0.6, 0.6) + (0.25 if q == dir else 0.0) + (1.5 * along if not itm.is_empty() else 0.9 * along)
			cand.sort_custom(func(x, y): return float(sc[x]) > float(sc[y]))
		# the piece of furniture picked for this height, else another one that comes in that height (one that
		# stands out in the room when the wall pieces don't fit)
		var alts: Array = [itm]
		if not itm.is_empty():
			var vb := false
			for q in pr:
				vb = vb or q.has("it") and str(q.it.id) in Rooms.VEHICLES
			alts.append_array(_rm.alts(top, str(itm.it.id), vb))
		for ai in alts.size() * cand.size():
			var alt: Dictionary = alts[ai / cand.size()]
			var d: Vector2 = cand[ai % cand.size()]
			var gap := 0.0
			match lk:
				"mantle":
					gap = 0.45 if alt.is_empty() and pr[-1].has("it") else 0.0   # (furniture -> a hung shelf: off its edge, not over a head on it)
				"jump", "drop":
					gap = snappedf(rng.f(float(D.short.gap) - 0.2, float(D.short.gap) + 0.2), 0.1)
				"long":
					gap = snappedf(rng.f(float(D.long.gap) - 0.2, float(D.long.gap) + 0.2), 0.1)
				"rope":
					gap = snappedf(rng.f(0.7, 0.9), 0.1) + 0.3 + 0.35
			var ha := absf(d.x) * a.size.x * 0.5 + absf(d.y) * a.size.y * 0.5
			var side := Vector2(absf(d.y), absf(d.x))
			# where this perch can go off a, in direction d: furniture (flush on a wall where it belongs, or out in
			# the room), or the hung / wall-fixed kind
			var opts: Array = _fur_opts(rng, a, aw, d, gap, alt, top) if not alt.is_empty() else _upper_opts(rng, k, a, aw, d, gap, lk, nxt, last, real, exit)
			var placed := false
			for o in opts:
				var b: Rect2 = o.r
				var bs := b.size
				var bc := b.get_center()
				var hb := absf(d.x) * bs.x * 0.5 + absf(d.y) * bs.y * 0.5
				var run_d = o.get("run_d")
				if run_d != null and not ROOM_IN.has_point(bc + d * (hb + float(D.long.gap) + 1.2)):
					continue   # (no room past this runway for the long jump and its landing)
				if nxt == "long" and run_d == null:
					# a square runway between two long jumps: the next one goes on or turns; one of them must fit
					var fits := false
					for d2: Vector2 in [d, Vector2(d.y, -d.x), Vector2(-d.y, d.x)]:
						if ROOM_IN.has_point(bc + d2 * (bs.x * 0.5 + float(D.long.gap) + 1.2)):
							fits = true
					if not fits:
						continue
				# clear of everything else, and of this way's perches but the one it comes from
				var mine: Array = []
				var mine_t: Array = []
				for q in pr.size() - 1:
					mine.append(pr[q].r)
				for q in pr.size():
					mine_t.append({"r": pr[q].r, "top": float(pr[q].top)})
				if not _free(b, used, reserved, 0.5, mine, top) or not _chain_away(real, b, top, route_rects):
					continue
				if real and not _band_clear(b, top, mine_t.slice(0, mine_t.size() - 1)):
					continue
				if iso and not _iso_clear(b, top - ISO_UP, mine_t.slice(0, mine_t.size() - 1)):   # (but the perch it comes from by design)
					continue
				var rope_c := Vector2.INF
				if lk == "rope":
					var off := (bc - a.get_center()).dot(side)
					rope_c = a.get_center() + d * (ha + gap - 0.35 - 0.15) + side * off * 0.5
					var rr := Rect2(rope_c - Vector2(0.15, 0.15), Vector2(0.3, 0.3))
					if not _free(rr, used, reserved, 0.4, mine, top + 0.3):
						continue
				if last and real:
					var hc := bc if exit == "rim" else bc + d * (hb + 1.15)
					if not _hatch_ok(hc, k, holes):
						continue
					if exit == "rope":
						var rr2 := Rect2(hc - Vector2(0.6, 0.6), Vector2(1.2, 1.2))
						if not _free(rr2, used, reserved, 0.3, mine) or rr2.intersects(b):
							continue
				if lk == "rope":
					ropes.append({"p": rope_c, "y0": snappedf(float(pr[-1].top) + rng.f(0.0, 0.4), 0.1), "y1": top + 0.3, "at": li})
				var e := {"r": b, "top": top, "how": lk, "d": d, "gap": gap, "run_d": run_d, "iso": iso, "wall": o.get("wall", Vector2.ZERO)}
				if not alt.is_empty():
					e.merge({"it": alt.it, "n": o.n, "pair": o.pair, "f": o.f})
				elif o.has("up"):
					e["up"] = o.up
				pr.append(e)
				dir = d
				placed = true
				break
			if placed:
				ok = true
				break
		if not ok:
			return {}
	if not real:
		# a false chain's top stays well away from the hatches (it's a dead end, not a near miss you can make)
		var tp: Rect2 = pr[-1].r
		for hh2 in holes:
			if Reach.rect_gap(tp, hole_rect(hh2)) < 2.5:
				return {}
	# build it
	var c := _ident()
	var wps: Array = []
	var rects: Array = []
	var perches: Array = []
	var isos: Array = []
	var elev: Array = []
	for i in pr.size():
		var p: Dictionary = pr[i]
		var r: Rect2 = p.r
		var top := float(p.top)
		var cc := r.get_center()
		var n0 := c.recs.size()
		if p.has("it"):
			c.recs.append(_rm.emit(p.it, top, int(p.n), bool(p.pair), cc, p.f, col[rng.i(0, col.size() - 1)]))
		else:
			_upper(c, rng, cc, top, col, p.up)
		if real:
			c.recs[n0]["way"] = true   # (the perch's own box, not its bands)
		rects.append(r)
		if i > 0 and str(p.get("how", "")) in ["jump", "long", "drop", "rope"]:
			# the air between the two perches stays clear too (no counter or wall cabinet under the arc)
			rects.append((pr[i - 1].r as Rect2).merge(r).grow(0.2))
		perches.append({"r": r, "top": top})
		elev.append({"r": r, "top": top})
		if bool(p.get("iso", false)):
			isos.append({"r": r, "top": top})
		var how := str(p.get("how", "mantle"))
		if how == "rope":
			var rp: Dictionary = {}
			for q in ropes:
				if int(q.at) == i - 1:
					rp = q
			c.rope(rp.p.x, rp.p.y, float(rp.y0), float(rp.y1))
			var rrect := Rect2(rp.p - Vector2(0.15, 0.15), Vector2(0.3, 0.3))
			rects.append(rrect)
			elev.append({"r": rrect, "top": float(rp.y1)})
			wps.append(c.clmb(rp.p.x, float(pr[i - 1].top), rp.p.y, Vector3.ZERO, float(rp.y0), float(rp.y1)))
			wps.append(_hs(c.go(cc.x, top, cc.y), r))
		elif i == 0 or how == "mantle":
			wps.append(_hs(c.go(cc.x, top, cc.y), r))
		elif how == "long":
			wps.append(_hs(_long_wp(c, pr[i - 1], p), r))
		else:
			var w := _hs(c.jp(cc.x, top, cc.y), r)
			var dd: Vector2 = p.d
			w["jd"] = snappedf(absf(dd.x) * r.size.x * 0.5 + absf(dd.y) * r.size.y * 0.5 + float(p.gap) + 0.2, 0.01)
			wps.append(w)
	var hole: Array = []
	if real:
		var lp: Dictionary = pr[-1]
		var lr: Rect2 = lp.r
		var d: Vector2 = lp.get("d", Vector2.RIGHT)
		var hc := lr.get_center()
		if exit == "rope":
			var hb := absf(d.x) * lr.size.x * 0.5 + absf(d.y) * lr.size.y * 0.5
			hc = lr.get_center() + d * (hb + 1.15)
		c.hatch(hc.x, hc.y, 1.4, 1.4)
		hole = c.holes[0]
		# where you come out on the floor above: 1.7 m off the hatch, toward the middle of the room
		var upc := hc + (Vector2(-signf(hc.x), 0.0) if absf(hc.x) / Ctx.HX > absf(hc.y) / Ctx.HZ else Vector2(0.0, -signf(hc.y))) * 1.7
		if exit == "rim":
			wps.append(c.up(upc.x, upc.y))
		else:
			var y0 := snappedf(float(lp.top) + 0.4, 0.1)
			c.rope(hc.x, hc.y, y0, Ctx.FH + 0.3)
			var hr := Rect2(hc - Vector2(0.15, 0.15), Vector2(0.3, 0.3))
			rects.append(hr)
			elev.append({"r": hr, "top": Ctx.FH})
			if nlong > 0:
				isos.append({"r": hr, "top": y0 - 0.3})   # (the hatch rope: nothing tall next to it either)
			wps.append(c.clmb(hc.x, float(lp.top), hc.y, Vector3.ZERO, y0, Ctx.FH + 0.3, Vector3(hc.x, Ctx.FH, hc.y)))
		(wps[0] as Dictionary)["way"] = kind
		c.route(wps)
	else:
		var tp2: Rect2 = pr[-1].r
		c.decoys.append({"what": "false chain", "p": Vector3(tp2.get_center().x, float(pr[-1].top), tp2.get_center().y), "soft": true})
	return {"kind": kind if real else "false", "recs": c.recs, "rects": rects, "routes": c.routes, "decoys": c.decoys, "hole": hole,
		"perches": perches, "iso": isos, "elev": elev}


## The inward normal of the wall r stands flush against (its back within a few cm of it), else ZERO.
static func _wall_of(r: Rect2) -> Vector2:
	var g := Rooms.WALL_GAP + 0.03
	if r.position.y < -Ctx.HZ + g:
		return Vector2(0, 1)
	if r.end.y > Ctx.HZ - g:
		return Vector2(0, -1)
	if r.position.x < -Ctx.HX + g:
		return Vector2(1, 0)
	if r.end.x > Ctx.HX - g:
		return Vector2(-1, 0)
	return Vector2.ZERO


## Where a piece stands flush on the wall with inward normal wn: its centre's coordinate along wn's axis.
static func _flush(wn: Vector2, depth: float) -> float:
	var half := Ctx.HX if absf(wn.x) > 0.5 else Ctx.HZ
	return -half + Rooms.WALL_GAP + depth * 0.5   # (in the wall's own direction: times wn's sign below)


## The first perch of a way: its furniture against a random wall (where that piece belongs on one), else out
## in the room. {"r", "it", "n", "pair", "f", "wall"} or {}.
func _first_perch(rng: Seeded, it0: Dictionary, h0: float, used: Array, reserved: Array, real: bool) -> Dictionary:
	var it: Dictionary = it0.it
	var n := _rm.perch_n(it, h0)
	var out := {}
	for t in 8:
		var walled := int(it.wall) == 2 or int(it.wall) == 1 and rng.chance(0.6 if real else 0.45)
		if walled:
			var wn: Vector2 = DIRS[rng.i(0, 3)]
			var fp := Rooms.foot(it, h0, n, false)
			var s := Vector2(fp.y, fp.x) if absf(wn.x) > 0.5 else fp
			var c := Vector2.ZERO
			var fl := _flush(wn, fp.y)
			var half := Ctx.HZ if absf(wn.x) > 0.5 else Ctx.HX
			var hs := (s.y if absf(wn.x) > 0.5 else s.x) * 0.5
			var u := snappedf(rng.f(-half + hs + Rooms.WALL_GAP, half - hs - Rooms.WALL_GAP), 0.05)
			# (into the corner rather than a slot beside it)
			if u - hs < -half + 0.65:
				u = -half + hs + Rooms.WALL_GAP
			elif u + hs > half - 0.65:
				u = half - hs - Rooms.WALL_GAP
			c = Vector2(fl * wn.x, u) if absf(wn.x) > 0.5 else Vector2(u, fl * wn.y)
			out = {"r": Rect2(c - s * 0.5, s), "it": it, "n": n, "pair": false, "f": wn, "wall": wn}
		elif int(it.wall) <= 1:
			var pair := bool(it.pair) and rng.chance(0.5)
			var f: Vector2 = DIRS[rng.i(0, 3)]
			var fp2 := Rooms.foot(it, h0, n, pair)
			var s2 := Vector2(fp2.y, fp2.x) if absf(f.x) > 0.5 else fp2
			var c2 := Vector2(rng.on_grid(-Ctx.HX + 1.5, Ctx.HX - 1.5, 0.05), rng.on_grid(-Ctx.HZ + 1.5, Ctx.HZ - 1.5, 0.05))
			out = {"r": Rect2(c2 - s2 * 0.5, s2), "it": it, "n": n, "pair": pair, "f": f, "wall": Vector2.ZERO}
		else:
			continue
		if _free(out.r, used, reserved, 0.5, [], h0):
			return out
	return out


## Where a piece of furniture (itm at top) can stand off perch a in direction d across `gap`: [{"r", "f", "n",
## "pair", "wall"}], the likeliest first. Along the wall a stands on (its back flush on that wall, beside a: a run
## of furniture), with its back on the wall ahead (the gap a little longer or shorter to meet it), or out in the
## room for the pieces that stand free.
func _fur_opts(rng: Seeded, a: Rect2, aw: Vector2, d: Vector2, gap: float, itm: Dictionary, top: float) -> Array:
	var it: Dictionary = itm.it
	var n := _rm.perch_n(it, top)
	var out: Array = []
	var side := Vector2(absf(d.y), absf(d.x))
	var ha := absf(d.x) * a.size.x * 0.5 + absf(d.y) * a.size.y * 0.5
	var ac := a.get_center()
	var fp := Rooms.foot(it, top, n, false)
	var wall_ok := int(it.wall) >= 1
	var free_ok := int(it.wall) <= 1
	# 1. along a's wall
	if wall_ok and aw != Vector2.ZERO and absf(aw.dot(d)) < 0.1:
		var s := Vector2(fp.y, fp.x) if absf(aw.x) > 0.5 else fp
		var hb := absf(d.x) * s.x * 0.5 + absf(d.y) * s.y * 0.5
		var bc := ac + d * (ha + gap + hb)
		var fl := _flush(aw, fp.y)
		if absf(aw.x) > 0.5:
			bc.x = fl * aw.x
		else:
			bc.y = fl * aw.y
		out.append({"r": Rect2(bc - s * 0.5, s), "f": aw, "n": n, "pair": false, "wall": aw})
	# 2. its back on the wall ahead (a jump: the gap may give 0.2 m to meet it)
	if wall_ok and gap > 0.0:
		var f := -d
		var s2 := Vector2(fp.y, fp.x) if absf(f.x) > 0.5 else fp
		var hb2 := absf(d.x) * s2.x * 0.5 + absf(d.y) * s2.y * 0.5
		var lim := (Ctx.HX if absf(d.x) > 0.5 else Ctx.HZ) - Rooms.WALL_GAP   # the wall ahead, along d
		var edge := ac.dot(d) + ha
		var g2 := lim - edge - hb2 * 2.0
		if absf(g2 - gap) <= 0.2:
			var la := absf(d.y) * a.size.x * 0.5 + absf(d.x) * a.size.y * 0.5
			var lb := absf(d.y) * s2.x * 0.5 + absf(d.x) * s2.y * 0.5
			var om := minf(la, lb) - 0.35
			var off := snappedf(rng.f(-om, om), 0.05) if om > 0.0 else 0.0
			var bc2 := ac + d * (ha + g2 + hb2) + side * off
			out.append({"r": Rect2(bc2 - s2 * 0.5, s2), "f": f, "n": n, "pair": false, "wall": f})
	# 3. out in the room
	if free_ok:
		var pair := bool(it.pair) and rng.chance(0.5)
		var fp3 := Rooms.foot(it, top, n, pair)
		var f3: Vector2 = d if rng.chance(0.5) else side
		var s3 := Vector2(fp3.y, fp3.x) if absf(f3.x) > 0.5 else fp3
		var hb3 := absf(d.x) * s3.x * 0.5 + absf(d.y) * s3.y * 0.5
		var la3 := absf(d.y) * a.size.x * 0.5 + absf(d.x) * a.size.y * 0.5
		var lb3 := absf(d.y) * s3.x * 0.5 + absf(d.x) * s3.y * 0.5
		var om3 := minf(la3, lb3) - 0.35
		var off3 := snappedf(rng.f(-om3, om3), 0.05) if om3 > 0.0 else 0.0
		var bc3 := ac + d * (ha + gap + hb3) + side * off3
		var r3 := Rect2(bc3 - s3 * 0.5, s3)
		if _wall_of(r3) == Vector2.ZERO:
			out.append({"r": r3, "f": f3, "n": n, "pair": pair, "wall": Vector2.ZERO})
	return out


## Where a perch over the furniture can go off a in direction d: a thing on a's wall (a wall cabinet, a shelf)
## when the way runs along it, or one hung from the ceiling (rooms.gd UPPER) at its real size times the room's
## scale, playing the part the way needs there (a runway for a long jump, a small landing past one, the perch
## under a hatch): [{"r", "run_d", "wall", "up": {"sel", "f"}}].
func _upper_opts(rng: Seeded, k: int, a: Rect2, aw: Vector2, d: Vector2, gap: float, lk: String, nxt: String, last: bool, real: bool, exit: String) -> Array:
	var role := "any"
	var run_d = null
	if nxt == "long":
		role = "square" if lk == "long" else "run"
	elif lk == "long" and k >= 2:
		role = "land"
	if last and real and exit == "rim":
		role = "rim"
	var side := Vector2(absf(d.y), absf(d.x))
	var ha := absf(d.x) * a.size.x * 0.5 + absf(d.y) * a.size.y * 0.5
	var la := absf(d.y) * a.size.x * 0.5 + absf(d.x) * a.size.y * 0.5
	var out: Array = []
	if aw != Vector2.ZERO and absf(aw.dot(d)) < 0.1:
		# on a's wall: a wall cabinet or a shelf, its back on the wall, its length along it
		var sel := _rm.upper_pick(role, true)
		if not sel.is_empty():
			var bs := Rooms.rect_of(Vector2.ZERO, aw, Vector2(float(sel.w), float(sel.d))).size
			var hb := absf(d.x) * bs.x * 0.5 + absf(d.y) * bs.y * 0.5
			var fc := a.get_center() + d * (ha + gap + hb)
			var fl := _flush(aw, float(sel.d))
			if absf(aw.x) > 0.5:
				fc.x = fl * aw.x
			else:
				fc.y = fl * aw.y
			out.append({"r": Rect2(fc - bs * 0.5, bs), "run_d": d if role == "run" else null, "wall": aw, "up": {"sel": sel, "f": aw}})
	for pick in 2:
		var sel2 := _rm.upper_pick(role, false)
		if sel2.is_empty():
			continue
		# hung: a runway's long side along d, else either way round
		var f: Vector2 = side if role == "run" or rng.chance(0.5) else d
		var bs2 := Rooms.rect_of(Vector2.ZERO, f, Vector2(float(sel2.w), float(sel2.d))).size
		if role == "run":
			run_d = d
		var hb2 := absf(d.x) * bs2.x * 0.5 + absf(d.y) * bs2.y * 0.5
		var lb := absf(d.y) * bs2.x * 0.5 + absf(d.x) * bs2.y * 0.5
		var off_max := minf(la, lb) - 0.35
		var offs: Array = [snappedf(rng.f(-off_max, off_max), 0.05) if off_max > 0.0 else 0.0]
		if off_max > 0.0:
			offs.append_array([-off_max, off_max])
		for off in offs:
			var bc := a.get_center() + d * (ha + gap + hb2) + side * float(off)
			bc = Vector2(snappedf(bc.x, 0.05), snappedf(bc.y, 0.05))
			var r := Rect2(bc - bs2 * 0.5, bs2)
			out.append({"r": r, "run_d": run_d, "wall": Vector2.ZERO, "up": {"sel": sel2, "f": f}})
	return out


## A bot waypoint onto a perch, with the perch's half size ("hs": bots see when they're on it, or next to it).
static func _hs(w: Dictionary, r: Rect2) -> Dictionary:
	w["hs"] = r.size * 0.5
	return w


## The bot waypoint of a long jump from runway `a` (a perch dict) onto `b`: "p" the landing, "e" the take-off
## edge, "rb" the back of the runway (a bot walks back there, then sprints off the edge).
func _long_wp(c: Ctx, a: Dictionary, b: Dictionary) -> Dictionary:
	var ra: Rect2 = a.r
	var rb: Rect2 = b.r
	var d: Vector2 = b.d
	var ha := absf(d.x) * ra.size.x * 0.5 + absf(d.y) * ra.size.y * 0.5
	var ac := ra.get_center()
	var e := ac + d * (ha - 0.05)
	var back := ac - d * maxf(ha - 0.45, 0.0)
	var w := c.go(rb.get_center().x, float(b.top), rb.get_center().y)
	w.a = "long"
	w["e"] = Vector3(e.x, float(a.top), e.y)
	w["rb"] = Vector3(back.x, float(a.top), back.y)
	return w


## The fast way (WAYS "fast"): two hard moves. Either a rope column under the hatch, three ropes with a gap
## between each that only a lunge crosses, or a rope with a lunge up to a second rope that leaves you on a runway,
## and a long jump from it onto the shelf under the hatch.
func _fast_try(rng: Seeded, k: int, theme: int, used: Array, reserved: Array, holes: Array) -> Dictionary:
	var D := Reach.designed()
	var col: Array = PAL[theme]
	var c := _ident()
	var lunge := func() -> float:
		return snappedf(rng.f(float(D.lunge.up) - 0.15, float(D.lunge.up) + 0.15), 0.1)
	var wps: Array = []
	var rects: Array = []
	var isos: Array = []
	var elev: Array = []
	var perches: Array = []
	var mid := func(p: Vector2) -> Vector2:   # a step toward the middle of the room from p
		return Vector2(-signf(p.x), 0.0) if absf(p.x) / Ctx.HX > absf(p.y) / Ctx.HZ else Vector2(0.0, -signf(p.y))
	if rng.chance(0.5):
		var hc := Vector2(rng.on_grid(-Ctx.HX + 1.6, Ctx.HX - 1.6, 0.1), rng.on_grid(-Ctx.HZ + 1.6, Ctx.HZ - 1.6, 0.1))
		if not _hatch_ok(hc, k, holes):
			return {}
		var a1 := snappedf(rng.f(2.6, 3.2), 0.1)
		var b0 := snappedf(a1 + float(lunge.call()), 0.1)
		var b1 := snappedf(b0 + rng.f(1.2, 1.7), 0.1)
		var c0 := snappedf(b1 + float(lunge.call()), 0.1)
		if c0 > Ctx.CLEAR - 0.6:
			return {}
		var rr := Rect2(hc - Vector2(0.15, 0.15), Vector2(0.3, 0.3))
		if not _free(rr.grow(0.45), used, reserved, 0.5, [], INF) or not _iso_clear(rr, b0 - ROPE_UP):
			return {}
		var st: Vector2 = hc + (mid.call(hc) as Vector2) * 1.3
		if not _free(Rect2(st - Vector2(0.3, 0.3), Vector2(0.6, 0.6)), used, reserved, 0.2):
			return {}
		c.rope(hc.x, hc.y, 0.4, a1)
		c.rope(hc.x, hc.y, b0, b1)
		c.rope(hc.x, hc.y, c0, Ctx.FH + 0.3)
		c.hatch(hc.x, hc.y, 1.4, 1.4)
		rects.append_array([rr, Rect2(st - Vector2(1.4, 1.4), Vector2(2.8, 2.8))])   # (and where the bots set off: kept clear)
		elev.append({"r": rr, "top": Ctx.FH})
		isos.append({"r": rr, "top": b0 - 0.3})
		var wa := c.clmb(hc.x, 0.0, hc.y, Vector3.ZERO, 0.4, a1)
		wa["lunge"] = true
		var wb := c.clmb(hc.x, a1, hc.y, Vector3.ZERO, b0, b1)
		wb["lunge"] = true
		wps = [c.go(st.x, 0.0, st.y), wa, wb, c.clmb(hc.x, b1, hc.y, Vector3.ZERO, c0, Ctx.FH + 0.3, Vector3(hc.x, Ctx.FH, hc.y))]
	else:
		# a rope, a lunge up to a second rope that leaves you on a runway (JUMP_TOP at most: no room for the arc
		# higher), a long jump onto a small landing, and the rope down through the hatch beside it
		var d: Vector2 = DIRS[rng.i(0, 3)]
		var hR := snappedf(rng.f(4.4, JUMP_TOP - 0.1), 0.1)
		var hL := snappedf(minf(hR + rng.f(0.0, float(D.long.rise)), JUMP_TOP), 0.1)
		var selR := _rm.upper_pick("run", false)
		var selL := _rm.upper_pick("land" if k >= 2 else "any", false)
		if selR.is_empty() or selL.is_empty():
			return {}
		var fR := Vector2(absf(d.y), absf(d.x))   # (its long side along d)
		var ln := float(selR.w)
		var fL: Vector2 = DIRS[rng.i(0, 3)]
		var lsz := Rooms.rect_of(Vector2.ZERO, fL, Vector2(float(selL.w), float(selL.d))).size
		var ls := absf(d.x) * lsz.x + absf(d.y) * lsz.y   # (the landing's length along d)
		var gap := snappedf(rng.f(float(D.long.gap) - 0.2, float(D.long.gap) + 0.2), 0.1)
		# the runway's middle, then the rope behind its back end, the landing past its front end, the hatch past that
		var ac := Vector2(rng.on_grid(-Ctx.HX + 1.0, Ctx.HX - 1.0, 0.1), rng.on_grid(-Ctx.HZ + 1.0, Ctx.HZ - 1.0, 0.1))
		var asz := Rooms.rect_of(Vector2.ZERO, fR, Vector2(float(selR.w), float(selR.d))).size
		var ra := Rect2(ac - asz * 0.5, asz)
		var bc := ac + d * (ln * 0.5 + gap + ls * 0.5)
		var rb := Rect2(bc - lsz * 0.5, lsz)
		var hc := bc + d * (ls * 0.5 + 1.15)
		var rp := ac - d * (ln * 0.5 + 0.5)
		var rr := Rect2(rp - Vector2(0.15, 0.15), Vector2(0.3, 0.3))
		var rh := Rect2(hc - Vector2(0.15, 0.15), Vector2(0.3, 0.3))
		if not _hatch_ok(hc, k, holes):
			return {}
		var b0 := snappedf(rng.f(3.5, hR - 0.8), 0.1)
		var a1 := snappedf(b0 - float(lunge.call()), 0.1)
		if a1 < 2.0:
			return {}
		if not _free(ra, used, reserved, 0.5, [], hR) or not _free(rb, used, reserved, 0.5, [ra], hL) or not _free(rr.grow(0.3), used, reserved, 0.4, [rb], INF):
			return {}
		if not _free(Rect2(hc - Vector2(0.6, 0.6), Vector2(1.2, 1.2)), used, reserved, 0.3, [ra], INF):
			return {}
		var st: Vector2 = rp - d * 1.3
		if not _free(Rect2(st - Vector2(0.3, 0.3), Vector2(0.6, 0.6)), used, reserved, 0.2):
			return {}
		if not _iso_clear(rr, b0 - ROPE_UP) or not _iso_clear(ra, hR - ISO_UP) or not _iso_clear(rb, hL - ISO_UP) or not _iso_clear(rh, hL + 0.4 - ROPE_UP):
			return {}
		if not _band_clear(ra, hR, []) or not _band_clear(rb, hL, [{"r": ra, "top": hR}]):
			return {}
		var y0 := snappedf(hL + 0.4, 0.1)
		c.rope(rp.x, rp.y, 0.4, a1)
		c.rope(rp.x, rp.y, b0, hR + 0.3)
		c.rope(hc.x, hc.y, y0, Ctx.FH + 0.3)
		var n0 := c.recs.size()
		_upper(c, rng, ac, hR, col, {"sel": selR, "f": fR})
		c.recs[n0]["way"] = true
		n0 = c.recs.size()
		_upper(c, rng, bc, hL, col, {"sel": selL, "f": fL})
		c.recs[n0]["way"] = true
		c.hatch(hc.x, hc.y, 1.4, 1.4)
		rects.append_array([ra, rb, rr, rh, Rect2(st - Vector2(1.4, 1.4), Vector2(2.8, 2.8)), ra.merge(rb).grow(0.2), rr.merge(ra).grow(0.2)])
		perches.append_array([{"r": ra, "top": hR}, {"r": rb, "top": hL}])
		elev.append_array([{"r": ra, "top": hR}, {"r": rb, "top": hL}, {"r": rr, "top": hR + 0.3}, {"r": rh, "top": Ctx.FH}])
		isos.append_array([{"r": rr, "top": b0 - 0.3}, {"r": ra, "top": hR}, {"r": rb, "top": hL}, {"r": rh, "top": y0 - 0.3}])
		var wa := c.clmb(rp.x, 0.0, rp.y, Vector3.ZERO, 0.4, a1)
		wa["lunge"] = true
		var wb := c.clmb(rp.x, a1, rp.y, Vector3.ZERO, b0, hR + 0.3)
		wps = [c.go(st.x, 0.0, st.y), wa, wb, c.go(ac.x - d.x * (ln * 0.5 - 0.6), hR, ac.y - d.y * (ln * 0.5 - 0.6)),
			_hs(_long_wp(c, {"r": ra, "top": hR}, {"r": rb, "top": hL, "d": d}), rb),
			c.clmb(hc.x, hL, hc.y, Vector3.ZERO, y0, Ctx.FH + 0.3, Vector3(hc.x, Ctx.FH, hc.y))]
	(wps[0] as Dictionary)["way"] = "fast"
	c.route(wps)
	return {"kind": "fast", "recs": c.recs, "rects": rects, "routes": c.routes, "decoys": [], "hole": c.holes[0],
		"perches": perches, "iso": isos, "elev": elev}


## A false chain's perches over 2.5 m keep FALSE_AWAY from the real ways up (so its top is a dead end).
static func _chain_away(real: bool, r: Rect2, top: float, route_rects: Array) -> bool:
	if real or top < 2.5:
		return true
	return _away(r, route_rects, FALSE_AWAY)


## A perch that isn't furniture: the wall or hung thing up = {"sel": rooms.gd upper_pick(), "f"} (rooms.gd
## emit_upper(): its collider, models, cord or chain).
func _upper(c: Ctx, rng: Seeded, cc: Vector2, top: float, col: Array, up: Dictionary) -> void:
	c.recs.append_array(_rm.emit_upper(up.sel, cc, top, up.f, col[rng.i(0, col.size() - 1)]))


## One of the room's furniture groups (rooms.gd PLAN entry g) where it fits: a run or a tall piece against a
## wall, a set out in the room (or with its back to a wall: the bed, the TV), a thing hung from the ceiling
## (over a set when it can: a pot rack over the island, a chandelier over the table). {"kind", "recs", "rects",
## "routes", "decoys"} or {}.
func _room_group(rng: Seeded, k: int, theme: int, g: Array, used: Array, reserved: Array, holes: Array, route_rects: Array, sets: Array) -> Dictionary:
	var col: Array = PAL[theme]
	var kind := str(g[0])
	if kind == "tease":
		return _tease(rng, str(g[1]), col, used, reserved, holes, route_rects, sets)
	var snap_u := _rm.uses.duplicate()
	var snap_i := _rm.idn.duplicate()
	var lay := _rm.layout(g, col[rng.i(0, col.size() - 1)])
	if lay.is_empty():
		return {}
	var walled := kind != "set" or bool(lay.get("wall", false))
	for t in (36 if kind == "set" else 20):
		var f: Vector2 = DIRS[rng.i(0, 3)]
		var c := Vector2.ZERO
		if walled:
			# z = 0 of the layout on the wall whose inward normal is f
			var half_u := Ctx.HZ if absf(f.x) > 0.5 else Ctx.HX
			var len := float(lay.get("len", 2.0))
			var span := half_u - len * 0.5 - 0.1
			if span < 0.0:
				continue
			c = _wall_c(f, snappedf(rng.f(-span, span), 0.05))
		else:
			c = Vector2(rng.on_grid(-Ctx.HX + 2.5, Ctx.HX - 2.5, 0.05), rng.on_grid(-Ctx.HZ + 2.2, Ctx.HZ - 2.2, 0.05))
		var res := _try_place(lay, kind, f, c, used, reserved, route_rects)
		if not res.is_empty():
			return res
	_rm.uses = snap_u
	_rm.idn = snap_i
	return {}


## The point on the wall whose inward normal is f, u along it.
static func _wall_c(f: Vector2, u: float) -> Vector2:
	return Vector2(-Ctx.HX * f.x, u) if absf(f.x) > 0.5 else Vector2(u, -Ctx.HZ * f.y)


## A laid-out group turned to f at c, if it fits (a run keeps the units that fit from its start). {} if not.
func _try_place(lay: Dictionary, kind: String, f: Vector2, c: Vector2, used: Array, reserved: Array, route_rects: Array) -> Dictionary:
	var pl := Rooms.place(lay, c, f)
	var cut := 999   # a run: the first unit that doesn't fit (the ones before it stay)
	for pc in pl.pieces:
		var r: Rect2 = pc.rect
		var top := float(pc.top)
		var solid := top > 0.0
		var fits := ROOM_IN.encloses(r) and _free_under(r, used, reserved, 0.4 if solid else 0.05, top if solid else 0.0)
		if fits and solid and not _away(r, _not_over(route_rects, top), 0.4 if top < ELEV else 0.8):
			fits = false
		if not fits:
			if not lay.has("units"):
				return {}
			cut = mini(cut, int(pc.g))
	if cut == 0:
		return {}
	if cut < 999:
		var keep: Array = []
		for r in pl.recs:
			if int(r.get("_g", 0)) < cut:
				keep.append(r)
		var kp: Array = []
		for pc in pl.pieces:
			if int(pc.g) < cut:
				kp.append(pc)
		pl = {"recs": keep, "pieces": kp}
	var rects: Array = []
	for pc in pl.pieces:
		rects.append(pc.rect)
	# the whole group as one rect first (sets: tease placement looks for it)
	var all := rects[0] as Rect2
	for r in rects:
		all = all.merge(r)
	rects.push_front(all)
	var decs: Array = []   # (a tall piece is a dead end too: you climb it and it goes nowhere)
	for pc in pl.pieces:
		if float(pc.top) >= TALL_DEAD and not pc.get("prop", false):
			var cr: Rect2 = pc.rect
			decs.append({"what": "tall furniture", "p": Vector3(cr.get_center().x, float(pc.top), cr.get_center().y), "soft": true})
	return {"kind": kind, "recs": pl.recs, "rects": rects, "routes": [], "decoys": decs}


## The walls' free stretches lined with the room's low furniture (rooms.gd FILL): along each wall from one end,
## a run wherever one fits, a little floor left between runs. Each run is one extra. -> the extras made.
func _fill_walls(rng: Seeded, theme: int, used: Array, reserved: Array, route_rects: Array) -> Array:
	var out: Array = []
	var col: Array = PAL[theme]
	var fills: Array = Rooms.FILL[theme]
	for wi in rng.shuffled([0, 1, 2, 3]):
		var f: Vector2 = DIRS[wi]
		var half := Ctx.HZ if absf(f.x) > 0.5 else Ctx.HX
		var u := -half + 0.1
		var tries := 0
		while u < half - 0.8 and tries < 40 and out.size() < FILL_MAX:
			tries += 1
			var snap_u := _rm.uses.duplicate()
			var snap_i := _rm.idn.duplicate()
			var fe: Array = fills[rng.i(0, fills.size() - 1)]
			var lay := _rm.layout(["run", fe[0], fe[1]], col[rng.i(0, col.size() - 1)])
			if lay.is_empty():
				u += 0.6
				continue
			var len := float(lay.len)
			var res := _try_place(lay, "fill", f, _wall_c(f, u + len * 0.5), used, reserved, route_rects)
			if res.is_empty():
				_rm.uses = snap_u
				_rm.idn = snap_i
				u += 0.6
				continue
			used.append_array(res.rects)
			out.append(res)
			var all: Rect2 = res.rects[0]
			u = (all.end.y if absf(f.x) > 0.5 else all.end.x) + rng.f(0.2, 0.9)
	return out


## Something hung from the ceiling 3.4-5.4 m up that nothing reaches (a tease: it looks like a way up). Over a
## set where it can (a pot rack over the island, a chandelier over the table, the storage rack over the car),
## else anywhere clear. Small ones (a lamp, a lantern) are dressing.
const TEASE_SIZE := {"rack": Vector2(2.2, 1.4), "potrack": Vector2(1.6, 0.8), "pendant": Vector2(0.6, 0.6), "lamp": Vector2(0.7, 0.7),
	"swing": Vector2(1.0, 0.6), "dryrack": Vector2(1.8, 0.8), "chandelier": Vector2(1.4, 1.4), "lantern": Vector2(0.6, 0.6)}


func _tease(rng: Seeded, _look: String, col: Array, used: Array, reserved: Array, holes: Array, route_rects: Array, sets: Array) -> Dictionary:
	for t in 14:
		var sel := _rm.upper_pick("any", false)
		if sel.is_empty():
			return {}
		var cc := Vector2(rng.on_grid(-Ctx.HX + 2.0, Ctx.HX - 2.0, 0.1), rng.on_grid(-Ctx.HZ + 2.0, Ctx.HZ - 2.0, 0.1))
		if t < 6 and not sets.is_empty():
			cc = (sets[rng.i(0, sets.size() - 1)] as Rect2).get_center()   # (over a set: the lamp over the table)
		var f: Vector2 = DIRS[rng.i(0, 3)]
		var tsz := Rooms.rect_of(Vector2.ZERO, f, Vector2(float(sel.w), float(sel.d))).size
		var r := Rect2(cc - tsz * 0.5, tsz)
		var th := snappedf(rng.f(5.6, 7.4), 0.1)
		var near := false
		for h in holes:
			if Reach.rect_gap(r, hole_rect(h)) < 2.0:
				near = true
		if near or not _away(r, route_rects, 2.5):
			continue
		var free := true
		for u in used:
			var ur := u as Rect2
			if r.grow(0.8).intersects(ur) and not _in_sets(ur, sets):
				free = false
				break
		if not free or not ROOM_IN.encloses(r) or not _clear_of_ways(r, th):
			continue
		var recs := _rm.emit_upper(sel, cc, th, f, col[rng.i(0, col.size() - 1)])
		_high[r] = th
		return {"kind": "tease", "recs": recs, "rects": [r], "routes": [], "decoys": []}
	return {}


static func _in_sets(r: Rect2, sets: Array) -> bool:
	for s in sets:
		if (s as Rect2).grow(0.05).encloses(r):
			return true
	return false


## Colours per theme (perches and clutter).
const PAL := [
	[Color(0.45, 0.48, 0.52), Color(0.78, 0.16, 0.14), Color(0.55, 0.38, 0.22), Color(0.3, 0.45, 0.3), Color(0.85, 0.65, 0.2)],   # garage
	[Color(0.95, 0.95, 0.92), Color(0.5, 0.75, 0.92), Color(0.55, 0.38, 0.22), Color(0.85, 0.35, 0.3)],                          # kitchen
	[Color(0.95, 0.35, 0.3), Color(0.3, 0.7, 0.95), Color(0.98, 0.85, 0.25), Color(0.4, 0.85, 0.4), Color(0.75, 0.45, 0.9)],     # kids
	[Color(0.95, 0.96, 0.97), Color(0.6, 0.85, 0.9), Color(0.7, 0.7, 0.72), Color(0.55, 0.38, 0.22)],                            # laundry
	[Color(0.32, 0.2, 0.12), Color(0.35, 0.5, 0.78), Color(0.6, 0.55, 0.4), Color(0.75, 0.2, 0.25)],                             # living
	[Color(0.32, 0.2, 0.12), Color(0.6, 0.2, 0.2), Color(0.2, 0.35, 0.6), Color(0.25, 0.5, 0.3), Color(0.55, 0.38, 0.22)],       # library
	[Color(0.45, 0.3, 0.2), Color(0.62, 0.46, 0.28), Color(0.5, 0.36, 0.22), Color(0.4, 0.3, 0.22)],                              # attic
]

# ------------------------------------------------------------------ validation (scripts/procgen/reach.gd)

## Reach input from recs: surfaces (the floor first), climbs, goals (this floor's hatches; rim at FH).
static func reach_input(recs: Array, holes: Array) -> Dictionary:
	var S: Array = [{"r": Rect2(-Ctx.HX, -Ctx.HZ, Ctx.HX * 2.0, Ctx.HZ * 2.0), "y": 0.0, "y0": -0.3}]
	var C: Array = []
	for r in recs:
		match str(r.f):
			"blk", "plat", "hang", "mdl":
				S.append({"r": Rect2(float(r.x) - float(r.w) * 0.5, float(r.z) - float(r.d) * 0.5, r.w, r.d), "y": float(r.top),
					"y0": float(r.y0) if str(r.f) in ["blk", "mdl"] else float(r.top) - 0.25, "way": bool(r.get("way", false))})
			"tower":
				S.append({"r": Rect2(float(r.x) - float(r.s) * 0.5, float(r.z) - float(r.s) * 0.5, r.s, r.s), "y": float(r.top), "y0": 0.0})
			"wshelf":
				var n: Vector3 = r.n
				var ax := absf(n.z) > 0.5
				var sx: float = float(r.w) if ax else float(r.d)
				var sz: float = float(r.d) if ax else float(r.w)
				var c: Vector3 = r.c
				S.append({"r": Rect2(c.x - sx * 0.5, c.z - sz * 0.5, sx, sz), "y": float(r.top), "y0": float(r.top) - 0.2})
			"solid":
				var sz3: Vector3 = r.size
				var c3: Vector3 = r.c
				S.append({"r": Rect2(c3.x - sz3.x * 0.5, c3.z - sz3.z * 0.5, sz3.x, sz3.z), "y": c3.y + sz3.y * 0.5, "y0": c3.y - sz3.y * 0.5})
			"ladder":
				var b := Ctx.ladder_box(r.at, r.n)
				C.append({"r": b, "y0": float(r.y0), "y1": float(r.y1)})
			"rope":
				C.append({"r": Rect2(float(r.x) - 0.15, float(r.z) - 0.15, 0.3, 0.3), "y0": float(r.y0), "y1": float(r.y1)})
			"holds":
				C.append({"r": Ctx.holds_box(r.at, r.n, float(r.w)), "y0": float(r.y0), "y1": float(r.y1)})
	var G: Array = []
	for h in holes:
		G.append({"r": hole_rect(h), "y": Ctx.FH})
	return {"s": S, "c": C, "g": G}


## Why a floor is no good ({"why": ...}) or its numbers (check()). ways: the kind of way up to each hatch
## (WAYS; "hand" for a hand piece); arrive: where people come onto the floor (the route times start there).
func validate(k: int, recs: Array, holes: Array, routes: Array, decoys: Array, ways: Array = [], arrive: Array = []) -> Dictionary:
	var rep := check(k, reach_input(recs, holes), holes, routes, decoys, ways, arrive)
	if rep.has("why"):
		return rep
	var band := band_pairs(reach_input(recs, holes))
	if band > 0:
		return {"why": "a gap in the forbidden band (%d)" % band}
	return rep


## Where people come onto floor k: the garage's spawn rows, else beside the hatches of the floor below (1.7 m
## off toward the middle of the room, where a climb through one leaves you: the bots' "up" waypoints).
static func arrivals(k: int, below: Array) -> Array:
	if k == 0:
		return [SPAWN.get_center()]
	var out: Array = []
	for h in below:
		var hc := Vector2(float(h[0]), float(h[1]))
		out.append(hc + (Vector2(-signf(hc.x), 0.0) if absf(hc.x) / Ctx.HX > absf(hc.y) / Ctx.HZ else Vector2(0.0, -signf(hc.y))) * 1.7)
	return out


## Surfaces of the ways up (recs marked "way") and anything else over ELEV at about the same height (BAND_DY)
## whose gap is in Reach.designed()'s forbidden band: a jump there is neither clearly a hop nor clearly a sprint.
static func band_pairs(inp: Dictionary) -> int:
	var band: Array = Reach.designed().band
	var S: Array = inp.s
	var n := 0
	for i in S.size():
		if not bool(S[i].get("way", false)):
			continue
		for j in S.size():
			if i == j or float(S[j].y) < ELEV or bool(S[j].get("way", false)) and j < i:
				continue
			if absf(float(S[i].y) - float(S[j].y)) > BAND_DY:
				continue
			var g := Reach.rect_gap(S[i].r, S[j].r)
			if g > float(band[0]) and g < float(band[1]):
				n += 1
	return n


## The same on any Reach input (game.gd also runs it on the colliders it built: labs lava_procgen, lava_decoys).
## Numbers: "moves" (fewest moves to each hatch, Reach.route()), "best" (Reach.best()), "kinds", "hard" (the
## fewest hard moves on any way to each hatch, Reach.best()), "t_safe" / "t_fast" (s, Reach.fastest() from the
## worst place to arrive: the safe way with at most HARD_MIN hard moves, walking; the fast way with 2+,
## sprinting), "h_safe" / "h_fast" (the highest surface on each), "safe_moves" / "fast_moves".
static func check(k: int, inp_raw: Dictionary, holes: Array, routes: Array, decoys_raw: Array, ways: Array = [], arrive: Array = []) -> Dictionary:
	# Everything to the millimetre first: the generator works in doubles, the built colliders come back as
	# float32 (Vector3 / AABB), and a decoy 1.0 m over a perch sat exactly on the "no going back down" line
	# (seed 103613: accepted when generated, a leak when built). Snapped, both see the same numbers.
	var inp := _snap_input(inp_raw)
	var decoys: Array = []
	for d in decoys_raw:
		var dd: Dictionary = (d as Dictionary).duplicate()
		dd["p"] = (d.p as Vector3).snapped(Vector3.ONE * 0.001)
		decoys.append(dd)
	var S: Array = inp.s
	var nS := S.size()
	var nC: int = (inp.c as Array).size()
	# 1. every hatch can be climbed to with the designed moves (Reach.route(): what the bots do, sprinting the
	# long jumps), and none too easily (the fast way is quick on purpose: it's left out of the move counts)
	var g := Reach.build(S, inp.c, inp.g, Reach.route())
	var res := Reach.search(g, [0])
	if OS.get_environment("FIL_DEBUG") == "1":
		_debug(k, inp, g, res, "route")
		var g2 := Reach.build(S, inp.c, inp.g, Reach.best())
		_debug(k, inp, g2, Reach.search(g2, [0]), "best")
	var moves: Array = []
	var kinds: Array = []
	var slow: Array = []
	for i in holes.size():
		var d: int = res.dist[nS + nC + i]
		if d < 0:
			return {"why": "a hatch can't be reached"}
		var pk := Reach.path_kinds(res, nS + nC + i)
		if Reach.is_staircase(pk):
			return {"why": "a staircase"}
		moves.append(d)
		kinds.append(pk)
		if i >= ways.size() or str(ways[i]) != "fast":
			slow.append(d)
	var tot := 0
	for m in slow:
		tot += int(m)
	if slow.min() < int(RAMP_MIN[k]):
		return {"why": "too easy (a hatch in %d moves)" % slow.min()}
	if tot * 3 < int(RAMP_SUM[k]) * slow.size():
		return {"why": "too easy (%d moves in all)" % tot}
	# 2. a great jumper (Reach.best(); every decoy's top a surface too): no hatch within two moves of the floor,
	# every way up takes HARD_MIN hard moves, and every decoy is a dead end (no hatch from its top without going
	# more than DROP_BACK back down)
	var S2 := S.duplicate()
	for j in decoys.size():
		var P: Vector3 = decoys[j].p
		S2.append({"r": Rect2(P.x - 0.3, P.z - 0.3, 0.6, 0.6), "y": P.y, "y0": P.y})
	var gb := Reach.build(S2, inp.c, inp.g, Reach.best())
	var nS2 := S2.size()
	var rb := Reach.search(gb, [0])
	var best: Array = []
	for i in holes.size():
		var d: int = rb.dist[nS2 + nC + i]
		best.append(d)
		if d >= 0 and d <= 2:
			return {"why": "a hatch two moves from the floor"}
	# (HARD_MIN 2, the top floors: proven for the designed moves (Reach.route(), below); for a great jumper one
	# hard move at least. A 7-9 m sprint-and-catch onto a hatch shelf from anything 4 m up stands in for both long
	# jumps of a way, and a 25 x 15 m room with three ways in it has no place 9 m from everything that high.)
	var hc := Reach.hard_count(gb, [0])
	var hr := Reach.hard_count(g, [0])
	var hard_n: Array = []
	for i in holes.size():
		var hn := int(hc[nS2 + nC + i])
		hard_n.append(hn)
		if int(hr[nS + nC + i]) < int(HARD_MIN[k]):
			return {"why": "a way up with %d designed hard moves (want %d)" % [int(hr[nS + nC + i]), int(HARD_MIN[k])]}
		if hn < mini(int(HARD_MIN[k]), 1):
			if OS.get_environment("FIL_DEBUG") != "":
				var fp := Reach.fastest(gb, 0, Vector3.ZERO, false, 0, int(HARD_MIN[k]) - 1)
				var parts: Array = []
				for v in fp.get("nodes", []):
					var pv: Vector3 = gb.pos[v]
					parts.append("%s%d(%.1f,%.1f,%.1f)" % ["S" if v < nS2 else ("C" if v < nS2 + nC else "G"), v, pv.x, pv.y, pv.z])
				print("F%d hatch %d (%s): %d hard moves (want %d): %s %s" % [k + 1, i, str(ways[i]) if i < ways.size() else "?", hn, int(HARD_MIN[k]), " ".join(PackedStringArray(parts)), str(fp.get("moves", []))])
			return {"why": "a way up with %d hard moves (want %d)" % [hn, int(HARD_MIN[k])]}
	# A decoy is a dead end: from its top no hatch without going more than DROP_BACK back down or making a hard
	# move. (Measured 2026-12-08, a great jumper catches a ledge 8.9 m off with a sprint and leaves a rope's top
	# 5.2 m sideways: in these rooms practically every decoy reaches something with such a leap, so "no exit at
	# all" can't hold; "no exit without a long jump or a lunge" can, and with the decoys' tops counted every way
	# up from the floor still takes HARD_MIN hard moves (above). "open" counts the decoys a great jumper leaves.)
	var open := 0
	for j in decoys.size():
		var P2: Vector3 = decoys[j].p
		var rd := Reach.search(gb, [nS + j], P2.y - DROP_BACK, Reach.HARD)
		for i in holes.size():
			if int(rd.dist[nS2 + nC + i]) >= 0:
				if OS.get_environment("FIL_DEBUG") == "1":
					var inp2 := {"s": S2, "c": inp.c, "g": inp.g}
					print("F%d decoy %s at %s leaks:" % [k + 1, str(decoys[j].get("what", j)), str(P2)])
					_debug(k, inp2, gb, rd, "decoy")
				return {"why": "a decoy that isn't a dead end", "decoy": j}
		var ro := Reach.search(gb, [nS + j], P2.y - DROP_BACK)
		for i in holes.size():
			if int(ro.dist[nS2 + nC + i]) >= 0:
				open += 1
				break
	# 3. a safe way and a fast way, timed (the lava is set from these: game.gd)
	var tm := timings(k, g, arrive)
	if tm.has("why"):
		return tm
	# 4. the bots' waypoints stand on something
	for rt in routes:
		for w in rt:
			if str(w.a) in ["go", "jump", "long"]:
				var p: Vector3 = w.p
				var on := false
				for s in S:
					if absf(float(s.y) - p.y) < 0.06 and (s.r as Rect2).grow(0.06).has_point(Vector2(p.x, p.z)):
						on = true
						break
				if not on:
					return {"why": "a bot waypoint in the air"}
	var hard_r: Array = []
	for i in holes.size():
		hard_r.append(int(hr[nS + nC + i]))
	var out := {"moves": moves, "best": best, "kinds": kinds, "hard": hard_n, "hard_route": hard_r, "decoys_open": open}
	out.merge(tm)
	return out


## The safe way (the quickest with at most HARD_MIN[k] hard moves and no lunges, walking) and the fast way (the quickest with
## two or more, sprinting) from the worst of the places people arrive (Reach.fastest() on a Reach.route() graph).
## {"why"} when one is missing, or the fast way isn't FAST_GAIN quicker.
static func timings(k: int, g: Dictionary, arrive: Array) -> Dictionary:
	var pts: Array = arrive if not arrive.is_empty() else [Vector2.ZERO]
	var out := {"t_safe": 0.0, "t_fast": 0.0, "h_safe": 0.0, "h_fast": 0.0, "safe_moves": [], "fast_moves": []}
	for a: Vector2 in pts:
		var at := Vector3(a.x, 0.0, a.y)
		var sp := Reach.fastest(g, 0, at, false, 0, int(HARD_MIN[k]), ["lunge"])
		if sp.is_empty():
			return {"why": "no safe way up"}
		var fp := Reach.fastest(g, 0, at, true, 2, 99)
		if fp.is_empty():
			return {"why": "no fast way up"}
		if float(fp.t) > (1.0 - FAST_GAIN) * float(sp.t):
			return {"why": "the fast way isn't fast (%.1f vs %.1f s)" % [float(fp.t), float(sp.t)]}
		if float(sp.t) > float(out.t_safe):
			out.t_safe = snappedf(float(sp.t), 0.01)
			out.h_safe = _top_level(g, sp.nodes)
			out.safe_moves = sp.moves
		if float(fp.t) > float(out.t_fast):
			out.t_fast = snappedf(float(fp.t), 0.01)
			out.h_fast = _top_level(g, fp.nodes)
			out.fast_moves = fp.moves
	return out


## The highest surface or climb bottom on a way (not the hatch): the lava has to get there to catch you on it.
static func _top_level(g: Dictionary, nodes: Array) -> float:
	var h := 0.0
	for v in nodes:
		if int(v) < int(g.S) + int(g.C):
			h = maxf(h, float(g.lo[v]))
	return snappedf(h, 0.01)


## A dead-end check may go this far back down (a little over 1 m, so a perch exactly 1 m lower counts).
const DROP_BACK := 1.02


static func _snap_input(inp: Dictionary) -> Dictionary:
	var sn := func(r: Rect2) -> Rect2:
		return Rect2(snappedf(r.position.x, 0.001), snappedf(r.position.y, 0.001), snappedf(r.size.x, 0.001), snappedf(r.size.y, 0.001))
	var out := {"s": [], "c": [], "g": []}
	for x in inp.s:
		out.s.append({"r": sn.call(x.r), "y": snappedf(float(x.y), 0.001), "y0": snappedf(float(x.y0), 0.001), "way": bool(x.get("way", false))})
	for x in inp.c:
		out.c.append({"r": sn.call(x.r), "y0": snappedf(float(x.y0), 0.001), "y1": snappedf(float(x.y1), 0.001)})
	for x in inp.g:
		out.g.append({"r": sn.call(x.r), "y": snappedf(float(x.y), 0.001)})
	return out


## FIL_DEBUG=1: every node, and the way found to each hatch.
static func _debug(k: int, inp: Dictionary, g: Dictionary, res: Dictionary, what: String) -> void:
	var S: Array = inp.s
	var C: Array = inp.c
	var name := func(v: int) -> String:
		if v < S.size():
			return "S%d(y%.1f %s)" % [v, float(S[v].y), str((S[v].r as Rect2))]
		if v < S.size() + C.size():
			var c: Dictionary = C[v - S.size()]
			return "C%d(%.1f-%.1f %s)" % [v - S.size(), float(c.y0), float(c.y1), str(c.r)]
		return "G%d" % (v - S.size() - C.size())
	for i in (inp.g as Array).size():
		var gi: int = S.size() + C.size() + i
		var parts: Array = []
		for v in Reach.path_nodes(res, gi):
			parts.append(name.call(v) + ("<-" + str(res.how[v]) if str(res.how[v]) != "" else ""))
		print("F%d %s hatch %d %s: %d moves: %s" % [k + 1, what, i, str(inp.g[i].r), int(res.dist[gi]), " ".join(PackedStringArray(parts))])


# ------------------------------------------------------------------ a piece, placed (plain data)

class Ctx:
	const HX := 12.5
	const HZ := 7.5
	const FH := 9.0
	const CLEAR := 8.7
	const TOPP := CLEAR - 1.8
	var recs: Array = []
	var holes: Array = []
	var routes: Array = []
	var decoys: Array = []
	var rect := Rect2()
	var _has := false
	var ext_a := Vector2(INF, -INF)
	var ext_b := Vector2(INF, -INF)
	var home := "n"
	var wall := "n"
	var v := ""   # a look for the records made next (decor.gd: "car", "fridge", ...); never read by the generator
	var m := 1.0
	var du := 0.0
	var db := 0.0
	var s := 1.0
	var swap := false
	var nh: Array = []   # the hatch, native
	var _tw := 0

	static func O(w: String) -> Vector2:
		match w:
			"s":
				return Vector2(0, HZ)
			"w":
				return Vector2(-HX, 0)
			"e":
				return Vector2(HX, 0)
		return Vector2(0, -HZ)

	static func T(w: String) -> Vector2:
		match w:
			"s":
				return Vector2(-1, 0)
			"w":
				return Vector2(0, -1)
			"e":
				return Vector2(0, 1)
		return Vector2(1, 0)

	static func Nn(w: String) -> Vector2:
		match w:
			"s":
				return Vector2(0, -1)
			"w":
				return Vector2(1, 0)
			"e":
				return Vector2(-1, 0)
		return Vector2(0, 1)

	static func wall_len(w: String) -> float:
		return HX * 2.0 if w == "n" or w == "s" else HZ * 2.0

	## A wall at right angles (its length is the room's depth seen from w).
	static func side_of(w: String) -> String:
		return "e" if w == "n" or w == "s" else "n"

	static func ladder_box(at: Vector3, n: Vector3) -> Rect2:
		var t := n.cross(Vector3.UP)
		var c := at + n * 0.17
		var sx := absf(t.x) * 0.8 + absf(n.x) * 0.45
		var sz := absf(t.z) * 0.8 + absf(n.z) * 0.45
		return Rect2(c.x - sx * 0.5, c.z - sz * 0.5, sx, sz)

	static func holds_box(at: Vector3, n: Vector3, w: float) -> Rect2:
		var t := n.cross(Vector3.UP)
		var c := at + n * 0.2
		var sx := absf(t.x) * w + absf(n.x) * 0.45
		var sz := absf(t.z) * w + absf(n.z) * 0.45
		return Rect2(c.x - sx * 0.5, c.z - sz * 0.5, sx, sz)

	func setup(h: String, w: String, mirror: float, slide_u: float, slide_b: float, stretch: float) -> void:
		home = h
		wall = w
		m = mirror
		du = slide_u
		db = slide_b
		s = stretch
		swap = (h == "n" or h == "s") != (w == "n" or w == "s")

	## Native (classic room) point -> placed.
	func P(x: float, z: float) -> Vector2:
		var d := Vector2(x, z) - O(home)
		var a := d.dot(T(home)) * s * m + du
		var b := d.dot(Nn(home)) + db
		return O(wall) + T(wall) * a + Nn(wall) * b

	func P3(v: Vector3) -> Vector3:
		var p := P(v.x, v.z)
		return Vector3(p.x, v.y, p.y)

	## Native direction -> placed.
	func V(v: Vector3) -> Vector3:
		var d := Vector2(v.x, v.z)
		var r := T(wall) * (d.dot(T(home)) * m) + Nn(wall) * d.dot(Nn(home))
		return Vector3(r.x, v.y, r.y)

	func Sz(w: float, d: float) -> Vector2:
		return Vector2(d, w) if swap else Vector2(w, d)

	func _foot(r: Rect2) -> void:
		rect = r if not _has else rect.merge(r)
		_has = true
		for c in [r.position, r.end, Vector2(r.position.x, r.end.y), Vector2(r.end.x, r.position.y)]:
			var d: Vector2 = c - O(wall)
			var a := d.dot(T(wall))
			var b := d.dot(Nn(wall))
			ext_a = Vector2(minf(ext_a.x, a), maxf(ext_a.y, a))
			ext_b = Vector2(minf(ext_b.x, b), maxf(ext_b.y, b))

	func _box(f: String, x: float, z: float, w: float, d: float, top: float, col: Color, y0: float) -> void:
		var p := P(x, z)
		var sz := Sz(w, d)
		recs.append({"f": f, "x": p.x, "z": p.y, "w": sz.x, "d": sz.y, "top": top, "y0": y0, "col": col})
		_look()
		_foot(Rect2(p.x - sz.x * 0.5, p.y - sz.y * 0.5, sz.x, sz.y))

	## (the tag `v` on the record just made, for decor.gd)
	func _look() -> void:
		if v != "":
			recs[recs.size() - 1]["v"] = v

	# ---- building blocks (native coordinates, y local to the floor; the same as game.gd's builders)
	func blk(x: float, z: float, w: float, d: float, top: float, col: Color, y0 := 0.0) -> void:
		_box("blk", x, z, w, d, top, col, y0)

	func plat(x: float, z: float, w: float, d: float, top: float, col: Color) -> void:
		_box("plat", x, z, w, d, top, col, top - 0.25)

	func hang(x: float, z: float, w: float, d: float, top: float, col: Color) -> void:
		_box("hang", x, z, w, d, top, col, top - 0.25)

	## A stack of toy blocks (s wide) up to top.
	func tower(x: float, z: float, sz: float, top: float) -> void:
		var p := P(x, z)
		recs.append({"f": "tower", "x": p.x, "z": p.y, "s": sz, "top": top, "i": _tw})
		_tw += 1
		_foot(Rect2(p.x - sz * 0.5, p.y - sz * 0.5, sz, sz))

	func wshelf(wn: String, u: float, w: float, d: float, top: float, col: Color) -> void:
		var r := on_wall(wn, u, d * 0.5)
		var c: Vector3 = r[0]
		var ax := wn == "n" or wn == "s"
		var p := P(c.x, c.z)
		var n := V(r[1])
		recs.append({"f": "wshelf", "c": Vector3(p.x, 0, p.y), "n": n, "w": w, "d": d, "top": top, "col": col})
		_look()
		var sz := Sz(w if ax else d, d if ax else w)
		_foot(Rect2(p.x - sz.x * 0.5, p.y - sz.y * 0.5, sz.x, sz.y))

	func deco(size: Vector3, c: Vector3, col: Color) -> void:
		_sized("deco", size, c, col)

	func solid(size: Vector3, c: Vector3, col: Color) -> void:
		_sized("solid", size, c, col)

	func _sized(f: String, size: Vector3, c: Vector3, col: Color) -> void:
		var p := P(c.x, c.z)
		var sz := Sz(size.x, size.z)
		recs.append({"f": f, "size": Vector3(sz.x, size.y, sz.y), "c": Vector3(p.x, c.y, p.y), "col": col})
		_look()
		_foot(Rect2(p.x - sz.x * 0.5, p.y - sz.y * 0.5, sz.x, sz.y))

	## A cylinder (looks only). rot (90, 0, 0) = lying along z (natively); turned with the piece.
	func cyl(r: float, h: float, c: Vector3, col: Color, rot := Vector3.ZERO) -> void:
		var p := P(c.x, c.z)
		var rr := rot
		if swap and rot == Vector3(90, 0, 0):
			rr = Vector3(0, 0, 90)
		recs.append({"f": "cyl", "r": r, "h": h, "c": Vector3(p.x, c.y, p.y), "col": col, "rot": rr})
		_look()

	func ladder(at: Vector3, n: Vector3, y0: float, col: Color, y1 := FH + 0.3) -> void:
		var p := P(at.x, at.z)
		var nn := V(n)
		recs.append({"f": "ladder", "at": Vector3(p.x, 0, p.y), "n": nn, "y0": y0, "y1": y1, "col": col})
		_foot(ladder_box(Vector3(p.x, 0, p.y), nn))

	func rope(x: float, z: float, y0: float, y1 := FH + 0.3, pipe := false) -> void:
		var p := P(x, z)
		recs.append({"f": "rope", "x": p.x, "z": p.y, "y0": y0, "y1": y1, "pipe": pipe})
		_foot(Rect2(p.x - 0.15, p.y - 0.15, 0.3, 0.3))

	func holds(at: Vector3, n: Vector3, w: float, y0: float, col: Color, y1 := FH + 0.3) -> void:
		var p := P(at.x, at.z)
		var nn := V(n)
		recs.append({"f": "holds", "at": Vector3(p.x, 0, p.y), "n": nn, "w": w, "y0": y0, "y1": y1, "col": col})
		_foot(holds_box(Vector3(p.x, 0, p.y), nn, w))

	## The piece's hatch (in the ceiling).
	func hatch(x: float, z: float, w: float, d: float) -> void:
		nh = [x, z, w, d]
		var p := P(x, z)
		var sz := Sz(w, d)
		holes.append([p.x, p.y, sz.x, sz.y])
		_foot(Rect2(p.x - sz.x * 0.5, p.y - sz.y * 0.5, sz.x, sz.y))

	# ---- native wall helpers (game.gd _on_wall / _wall_at)
	static func on_wall(wn: String, u: float, off: float) -> Array:
		match wn:
			"n":
				return [Vector3(u, 0, -HZ + off), Vector3(0, 0, 1)]
			"s":
				return [Vector3(u, 0, HZ - off), Vector3(0, 0, -1)]
			"w":
				return [Vector3(-HX + off, 0, u), Vector3(1, 0, 0)]
		return [Vector3(HX - off, 0, u), Vector3(-1, 0, 0)]

	func wall_at(wn: String) -> Array:
		match wn:
			"w":
				return [Vector3(-HX + 0.05, 0, float(nh[1])), Vector3(1, 0, 0)]
			"e":
				return [Vector3(HX - 0.05, 0, float(nh[1])), Vector3(-1, 0, 0)]
			"s":
				return [Vector3(float(nh[0]), 0, HZ - 0.05), Vector3(0, 0, -1)]
		return [Vector3(float(nh[0]), 0, -HZ + 0.05), Vector3(0, 0, 1)]

	# ---- exits (game.gd _x_ladder / _x_rope / _x_holds)
	func x_ladder(wn: String, y0: float, y: float, col: Color) -> Dictionary:
		var wa := wall_at(wn)
		ladder(wa[0], wa[1], y0, col)
		return clmb(wa[0].x, y, wa[0].z, wa[1], y0, FH + 0.3, Vector3(float(nh[0]), FH, float(nh[1])) + (wa[1] as Vector3) * 0.9)

	func x_rope(y0: float, y: float, pipe := false) -> Dictionary:
		rope(nh[0], nh[1], y0, FH + 0.3, pipe)
		return clmb(nh[0], y, nh[1], Vector3.ZERO, y0, FH + 0.3, Vector3(float(nh[0]), FH, float(nh[1])))

	func x_holds(wn: String, w: float, off: float, y0: float, y: float, from: Vector2, col: Color) -> Dictionary:
		var wa := wall_at(wn)
		var n: Vector3 = wa[1]
		var t := n.cross(Vector3.UP)
		holds(wa[0] + t * off, n, w, y0, col)
		var wallp: Vector3 = wa[0] + t * ((Vector3(from.x, 0, from.y) - wa[0]).dot(t))
		return clmb(wallp.x, y, wallp.z, n, y0, FH + 0.3, Vector3(float(nh[0]), FH, float(nh[1])) + n * 0.5)

	# ---- bot waypoints (game.gd _go / _jp / _clmb / _up; y local)
	func go(x: float, y: float, z: float) -> Dictionary:
		return {"a": "go", "p": P3(Vector3(x, y, z))}

	func jp(x: float, y: float, z: float) -> Dictionary:
		return {"a": "jump", "p": P3(Vector3(x, y, z))}

	func clmb(x: float, y: float, z: float, n: Vector3, y0: float, top: float, c = null) -> Dictionary:
		var cc: Vector3 = c if c != null else Vector3(x, top, z)
		return {"a": "climb", "p": P3(Vector3(x, y, z)), "n": V(n), "c": P3(cc), "t": top, "b": y0}

	func up(x: float, z: float) -> Dictionary:
		return {"a": "up", "p": P3(Vector3(x, FH, z))}

	func route(wps: Array) -> void:
		routes.append(wps)

	## (soft: a dead end for Reach.safe(). Since 2026-12-05 every decoy on a generated floor is: with three
	## dozen things in a room, a great jumper's 5.5 m leap links nearly anything to something.)
	func decoy(what: String, top: Vector3) -> void:
		decoys.append({"what": what, "p": P3(top), "soft": true})


# ------------------------------------------------------------------ the piece library

## A piece: fn (builds it into a Ctx, in the classic room's coordinates), home (the wall it stands against
## there), walls (where it may go), kind (route / decoy / prop), exit (route: ladder / rope / holds / rim),
## tier (0 easy .. 2 hard), slide (m it may move out from the wall), corner (-1 / +1: its low / high end must
## touch the side wall), stretch (gaps may grow on higher floors).
func _pc(id: String, fn: Callable, home: String, kind: String, extra := {}) -> Dictionary:
	var d := {"id": id, "fn": fn, "home": home, "kind": kind, "walls": ["n", "s", "e", "w"], "exit": "", "tier": 1,
		"slide": 0.0, "corner": 0, "stretch": false, "moves": 0}
	d.merge(extra, true)
	if kind == "route":
		# its own length: the fewest Reach.safe() moves from the floor to its hatch, standing alone where it was made
		var c := Ctx.new()
		c.setup(home, home, 1.0, 0.0, 0.0, 1.0)
		fn.call(c)
		var inp := reach_input(c.recs, c.holes)
		var g := Reach.build(inp.s, inp.c, inp.g, Reach.safe())
		var res := Reach.search(g, [0])
		d.moves = int(res.dist[(inp.s as Array).size() + (inp.c as Array).size()])
	return d


func _make_lib() -> void:
	lib = [
		{"routes": [
			_pc("garage.rack", _r_garage_rack, "n", "route", {"exit": "ladder", "tier": 0}),
			_pc("garage.car", _r_garage_car, "n", "route", {"exit": "rope", "tier": 1, "walls": ["n", "s"], "slide": 1.0}),
			_pc("garage.pipe", _r_garage_pipe, "s", "route", {"exit": "rim", "tier": 1}),
			_pc("garage.loft", _r_garage_loft, "n", "route", {"exit": "holds", "tier": 1}),
		], "decoys": [
			_pc("garage.paint", _d_garage_paint, "w", "decoy"),
			_pc("garage.hook", _d_garage_hook, "s", "decoy", {"slide": 2.0}),
			_pc("garage.pegboard", _d_garage_peg, "n", "decoy"),
			_pc("garage.heater", _d_garage_heater, "s", "decoy"),
		], "props": []},
		{"routes": [
			_pc("kitchen.cabinets", _r_kitchen_cab, "n", "route", {"exit": "rim", "tier": 1, "stretch": true}),
			_pc("kitchen.hutch", _r_kitchen_hutch, "w", "route", {"exit": "holds", "tier": 0}),
			_pc("kitchen.potrack", _r_kitchen_pots, "s", "route", {"exit": "rope", "tier": 1, "slide": 1.0}),
			_pc("kitchen.fridge", _r_kitchen_fridge, "n", "route", {"exit": "ladder", "tier": 2}),
		], "decoys": [
			_pc("kitchen.tall", _d_kitchen_tall, "e", "decoy"),
			_pc("kitchen.hood", _d_kitchen_hood, "n", "decoy"),
			_pc("kitchen.pendants", _d_kitchen_pendants, "s", "decoy", {"slide": 2.0}),
			_pc("kitchen.shelves", _d_kitchen_shelves, "n", "decoy"),
		], "props": [_pc("kitchen.bigfridge", _p_kitchen_fridge, "n", "prop")]},
		{"routes": [
			_pc("kids.bunk", _r_kids_bunk, "e", "route", {"exit": "ladder", "tier": 0}),
			_pc("kids.blocks", _r_kids_blocks, "s", "route", {"exit": "rim", "tier": 2, "stretch": true, "walls": ["n", "s"]}),
			_pc("kids.frame", _r_kids_frame, "n", "route", {"exit": "rope", "tier": 1}),
			_pc("kids.climbwall", _r_kids_wall, "w", "route", {"exit": "holds", "tier": 0}),
		], "decoys": [
			_pc("kids.swing", _d_kids_swing, "n", "decoy", {"slide": 2.0}),
			_pc("kids.bookshelf", _d_kids_bookshelf, "w", "decoy"),
			_pc("kids.kite", _d_kids_kite, "s", "decoy"),
			_pc("kids.tower", _d_kids_tower, "n", "decoy"),
		], "props": []},
		{"routes": [
			_pc("laundry.shelves", _r_laundry_shelves, "n", "route", {"exit": "rim", "tier": 1, "stretch": true}),
			_pc("laundry.loft", _r_laundry_loft, "s", "route", {"exit": "ladder", "tier": 0}),
			_pc("laundry.boiler", _r_laundry_boiler, "s", "route", {"exit": "rope", "tier": 0, "slide": 1.5}),
			_pc("laundry.tiles", _r_laundry_tiles, "e", "route", {"exit": "holds", "tier": 1}),
		], "decoys": [
			_pc("laundry.sheet", _d_laundry_sheet, "w", "decoy", {"slide": 1.5}),
			_pc("laundry.corner", _d_laundry_corner, "e", "decoy"),
			_pc("laundry.detergent", _d_laundry_det, "w", "decoy"),
			_pc("laundry.airing", _d_laundry_airing, "n", "decoy"),
		], "props": []},
		{"routes": [
			_pc("living.bookcase", _r_living_holds, "n", "route", {"exit": "holds", "tier": 0}),
			_pc("living.chandelier", _r_living_chandelier, "w", "route", {"exit": "rim", "tier": 2, "slide": 1.0}),
			_pc("living.chimney", _r_living_chimney, "e", "route", {"exit": "ladder", "tier": 1}),
			_pc("living.bellpull", _r_living_bell, "s", "route", {"exit": "rope", "tier": 1}),
		], "decoys": [
			_pc("living.curtains", _d_living_curtains, "s", "decoy"),
			_pc("living.tallcase", _d_living_bookcase, "w", "decoy"),
			_pc("living.picture", _d_living_picture, "s", "decoy"),
			_pc("living.display", _d_living_display, "n", "decoy"),
		], "props": []},
		{"routes": [
			_pc("library.gallery", _r_library_gallery, "w", "route", {"exit": "ladder", "tier": 1}),
			_pc("library.stacks", _r_library_stacks, "n", "route", {"exit": "rim", "tier": 2, "walls": ["n", "s"], "slide": 1.5, "stretch": true}),
			_pc("library.balcony", _r_library_balcony, "s", "route", {"exit": "holds", "tier": 1}),
			_pc("library.lamp", _r_library_lamp, "e", "route", {"exit": "rope", "tier": 2}),
		], "decoys": [
			_pc("library.gallery2", _d_library_gallery2, "e", "decoy"),
			_pc("library.loft", _d_library_loft, "n", "decoy"),
			_pc("library.bell", _d_library_bell, "s", "decoy", {"slide": 2.0}),
			_pc("library.steps", _d_library_steps, "n", "decoy"),
		], "props": [_pc("library.globe", _p_library_globe, "s", "prop", {"slide": 1.5})]},
		{"routes": [
			_pc("attic.beam", _r_attic_beam, "n", "route", {"exit": "rope", "tier": 1}),
			_pc("attic.shelf", _r_attic_shelf, "s", "route", {"exit": "rim", "tier": 2}),
			_pc("attic.chimney", _r_attic_chimney, "e", "route", {"exit": "ladder", "tier": 1, "corner": -1}),
			_pc("attic.gable", _r_attic_gable, "w", "route", {"exit": "holds", "tier": 1}),
		], "decoys": [
			_pc("attic.ridge", _d_attic_ridge, "n", "decoy", {"slide": 2.0}),
			_pc("attic.storage", _d_attic_storage, "s", "decoy"),
			_pc("attic.rafter", _d_attic_rafter, "w", "decoy"),
			_pc("attic.dormer", _d_attic_dormer, "n", "decoy"),
		], "props": []},
	]


# ---- GARAGE
const G_METAL := Color(0.45, 0.48, 0.52)
const G_RED := Color(0.78, 0.16, 0.14)

## Workbench -> tool cabinet -> pallet rack -> a ladder up the wall into the hatch (classic route A).
func _r_garage_rack(c: Ctx) -> void:
	c.v = "workbench"
	c.blk(-6.0, -6.9, 3.0, 1.2, 1.0, WOOD)
	c.v = ""
	c.v = "pegboard"
	c.deco(Vector3(3.0, 1.6, 0.05), Vector3(-6.0, 2.2, -Ctx.HZ + 0.06), Color(0.75, 0.62, 0.42))
	c.v = ""
	c.v = "toolchest"
	c.blk(-8.2, -6.95, 1.2, 1.1, 2.6, G_RED)
	c.v = ""
	c.plat(-10.8, -6.0, 3.0, 3.0, 4.4, G_METAL)
	c.v = "crate"
	c.solid(Vector3(1.0, 0.9, 1.0), Vector3(-11.4, 4.85, -5.2), Color(0.75, 0.6, 0.4))
	c.v = ""
	c.hatch(-10.6, -6.8, 1.6, 1.4)
	var x := c.x_ladder("n", 4.4, 4.4, G_METAL)
	c.route([c.go(-6.0, 1.0, -6.6), c.go(-8.2, 2.6, -6.8), c.go(-10.0, 4.4, -6.3), x])


## The car -> two hanging storage lofts -> the rope in the hatch (classic route B).
func _r_garage_car(c: Ctx) -> void:
	c.v = "car"
	c.blk(-5.8, -2.0, 4.4, 2.0, 1.1, G_RED, 0.3)
	c.v = ""
	c.v = "carcab"
	c.blk(-5.8, -2.0, 2.2, 1.8, 1.7, Color(0.7, 0.82, 0.92), 1.1)
	c.v = ""
	c.v = "wheel"
	for wx in [-7.2, -4.4]:
		for wz in [-2.9, -1.1]:
			c.cyl(0.34, 0.26, Vector3(wx, 0.34, wz), Color(0.1, 0.1, 0.1), Vector3(90, 0, 0))
	c.v = ""
	c.hang(-2.6, -2.0, 3.0, 2.0, 3.4, WOOD)
	c.hang(0.95, -2.0, 2.9, 2.0, 5.0, WOOD)
	c.hatch(3.4, -2.0, 1.6, 1.6)
	var x := c.x_rope(5.4, 5.0)
	c.route([c.go(-4.4, 1.1, -2.0), c.go(-5.6, 1.7, -2.0), c.go(-3.3, 3.4, -2.0), c.jp(1.2, 5.0, -2.0), x])


## Tyres -> steel shelving -> the drain pipe -> a hung shelf under the hatch (classic route C; the shelf
## hangs on chains now, so it stands anywhere).
func _r_garage_pipe(c: Ctx) -> void:
	c.v = "tires"
	c.blk(6.0, 6.2, 1.0, 1.0, 1.0, Color(0.12, 0.12, 0.13))
	c.v = ""
	c.v = "rack"
	c.blk(7.8, 6.6, 1.6, 1.0, 2.6, G_METAL)
	c.v = ""
	c.v = "rack"
	c.blk(9.9, 6.6, 1.6, 1.0, 4.4, G_METAL)
	c.v = ""
	c.rope(11.3, 5.5, 4.2, Ctx.TOPP + 0.3, true)
	c.hang(11.3, 4.1, 2.4, 1.8, Ctx.TOPP, G_METAL)
	c.hatch(10.9, 4.0, 1.4, 1.6)
	c.route([c.go(6.0, 1.0, 6.2), c.go(7.8, 2.6, 6.6), c.go(9.9, 4.4, 6.6),
		c.clmb(11.3, 4.4, 5.5, Vector3.ZERO, 4.2, Ctx.TOPP + 0.3), c.go(10.9, Ctx.TOPP, 4.0), c.up(10.9, 2.4)])


## (new) Workbench -> steel cabinet -> a wall storage loft -> pegboard holds sideways into the hatch.
func _r_garage_loft(c: Ctx) -> void:
	c.v = "workbench"
	c.blk(4.5, -6.9, 2.4, 1.2, 1.0, WOOD)
	c.v = ""
	c.v = "pegboard"
	c.deco(Vector3(2.4, 1.2, 0.05), Vector3(4.5, 2.0, -Ctx.HZ + 0.06), Color(0.75, 0.62, 0.42))
	c.v = ""
	c.v = "toolchest"
	c.blk(2.6, -7.0, 1.2, 1.0, 2.6, G_METAL)
	c.v = ""
	c.wshelf("n", 0.6, 2.0, 1.2, 4.2, WOOD)
	c.hatch(-2.0, -6.8, 1.6, 1.4)
	var x := c.x_holds("n", 3.0, -0.8, 3.9, 4.2, Vector2(-0.2, -7.0), Color(0.7, 0.58, 0.4))
	c.route([c.go(4.5, 1.0, -6.9), c.go(2.6, 2.6, -7.0), c.go(1.0, 4.2, -6.9), x])


func _d_garage_paint(c: Ctx) -> void:
	c.ladder(Vector3(-Ctx.HX + 0.05, 0, 1.6), Vector3(1, 0, 0), 0.0, Color(0.7, 0.7, 0.72), 4.3)
	c.wshelf("w", 3.0, 1.6, 0.9, 4.0, WOOD)
	c.v = "paint"
	c.deco(Vector3(0.5, 0.4, 1.0), Vector3(-12.1, 4.2, 3.0), Color(0.3, 0.5, 0.8))
	c.v = ""
	c.decoy("paint shelf", Vector3(-12.0, 4.0, 3.0))


func _d_garage_hook(c: Ctx) -> void:
	c.rope(-1.0, 5.0, 1.6, 5.0)
	c.decoy("hook rope", Vector3(-1.0, 5.0, 5.0))


func _d_garage_peg(c: Ctx) -> void:
	c.holds(Vector3(8.0, 0, -Ctx.HZ + 0.05), Vector3(0, 0, 1), 3.0, 0.4, Color(0.7, 0.58, 0.4), 4.3)
	c.wshelf("n", 8.0, 3.0, 0.8, 4.0, WOOD)
	c.decoy("pegboard ledge", Vector3(8.0, 4.0, -7.1))


func _d_garage_heater(c: Ctx) -> void:
	c.v = "heater"
	c.blk(-11.6, 6.6, 1.1, 1.1, 2.2, WHITE)
	c.v = ""
	c.rope(-11.6, 6.6, 2.2, 6.4, true)
	c.decoy("flue pipe", Vector3(-11.6, 6.4, 6.6))


# ---- KITCHEN
const K_CAB := Color(0.95, 0.95, 0.92)
const K_TILE := Color(0.5, 0.75, 0.92)
const K_TOP := Color(0.35, 0.35, 0.38)

## Counter -> pantry -> upper cabinets (a gap) -> the top shelf under the hatch (classic A).
func _r_kitchen_cab(c: Ctx) -> void:
	c.v = "counter"
	c.blk(-7.9, -7.0, 1.8, 1.0, 1.0, K_CAB)
	c.v = ""
	c.deco(Vector3(1.8, 0.05, 1.0), Vector3(-7.9, 1.02, -7.0), K_TOP)
	c.v = "pantry"
	c.blk(-6.4, -7.0, 1.2, 1.0, 2.6, K_CAB)
	c.v = ""
	c.v = "upper"
	c.blk(-5.1, -7.15, 1.4, 0.7, 4.2, K_CAB, 3.6)
	c.v = ""
	c.v = "upper"
	c.blk(-2.6, -7.15, 1.6, 0.7, 5.6, K_CAB, 5.0)
	c.v = ""
	c.v = "upper"
	c.blk(-0.2, -6.9, 2.0, 1.2, Ctx.TOPP, K_CAB, Ctx.TOPP - 0.3)
	c.v = ""
	c.hatch(-0.2, -6.8, 1.6, 1.4)
	c.route([c.go(-7.9, 1.0, -7.0), c.go(-6.4, 2.6, -7.0), c.go(-5.1, 4.2, -7.15), c.jp(-2.6, 5.6, -7.15),
		c.go(-0.2, Ctx.TOPP, -6.9), c.up(-0.2, -5.2)])


## Bench -> china hutch -> tile climbing wall sideways into the hatch (classic B).
func _r_kitchen_hutch(c: Ctx) -> void:
	c.blk(-10.2, 4.4, 1.4, 0.8, 1.0, WOOD)
	c.v = "hutch"
	c.blk(-11.8, 4.4, 1.4, 1.6, 2.4, DARK_WOOD)
	c.v = ""
	c.hatch(-11.9, 1.5, 1.2, 1.6)
	var x := c.x_holds("w", 4.0, 1.2, 3.4, 2.4, Vector2(-11.8, 4.4), K_TILE)
	c.route([c.go(-10.2, 1.0, 4.4), c.go(-11.6, 2.4, 4.4), x])


## The island -> baker's rack -> the hanging pot rack -> the chain in the hatch (classic C).
func _r_kitchen_pots(c: Ctx) -> void:
	c.v = "counter"
	c.blk(2.5, 5.0, 4.0, 2.0, 1.0, K_CAB)
	c.v = ""
	c.deco(Vector3(4.1, 0.06, 2.1), Vector3(2.5, 1.03, 5.0), K_TOP)
	c.v = "rack"
	c.blk(5.4, 6.2, 1.2, 1.2, 2.6, Color(0.2, 0.2, 0.22))
	c.v = ""
	c.v = "potrack"
	c.hang(7.4, 5.8, 2.0, 1.6, 4.2, Color(0.55, 0.35, 0.2))
	c.v = ""
	c.v = "pot"
	for i in 3:
		c.cyl(0.18, 0.2, Vector3(6.8 + i * 0.6, 3.8, 5.8), Color(0.75, 0.45, 0.25))
	c.v = ""
	c.hatch(6.0, 3.5, 1.6, 1.6)
	var x := c.x_rope(5.0, 4.2)
	c.route([c.go(3.8, 1.0, 5.0), c.go(5.4, 2.6, 6.2), c.go(7.2, 4.2, 5.8), x])


## (new) Counter -> the fridge -> the pantry tower -> an upper cabinet (a gap) -> a jump to the ladder.
func _r_kitchen_fridge(c: Ctx) -> void:
	c.v = "counter"
	c.blk(4.0, -7.0, 2.0, 1.0, 1.0, K_CAB)
	c.v = ""
	c.deco(Vector3(2.0, 0.05, 1.0), Vector3(4.0, 1.02, -7.0), K_TOP)
	c.v = "fridge"
	c.blk(6.0, -6.95, 1.4, 1.1, 2.4, WHITE)                                           # fridge
	c.v = ""
	c.deco(Vector3(0.06, 0.9, 0.06), Vector3(5.5, 1.4, -6.37), Color(0.6, 0.6, 0.62))   # its handle
	c.v = "pantry"
	c.blk(7.6, -7.0, 1.0, 1.0, 4.0, K_CAB)                                            # pantry tower
	c.v = ""
	c.v = "upper"
	c.blk(9.6, -7.15, 1.4, 0.7, 5.4, K_CAB, 4.8)                                      # upper cabinet
	c.v = ""
	c.hatch(11.6, -6.8, 1.4, 1.4)
	var x := c.x_ladder("n", 5.6, 5.4, Color(0.8, 0.8, 0.82))
	c.route([c.go(4.0, 1.0, -7.0), c.go(6.0, 2.4, -6.95), c.go(7.6, 4.0, -7.0), c.jp(9.6, 5.4, -7.15), x])


func _d_kitchen_tall(c: Ctx) -> void:
	c.v = "pantry"
	c.blk(12.0, -3.5, 1.0, 3.0, 3.5, K_CAB)
	c.v = ""
	c.ladder(Vector3(11.5, 0, -3.5), Vector3(-1, 0, 0), 0.0, Color(0.8, 0.8, 0.82), 3.8)
	c.decoy("cabinet top", Vector3(12.0, 3.5, -3.5))


func _d_kitchen_hood(c: Ctx) -> void:
	c.v = "stove"
	c.blk(9.0, -6.9, 1.4, 1.2, 1.0, Color(0.2, 0.2, 0.22))
	c.v = ""
	c.v = "hood"
	c.blk(9.0, -7.1, 1.6, 0.8, 2.8, Color(0.75, 0.75, 0.78), 2.2)
	c.v = ""
	c.rope(9.0, -7.2, 2.8, 7.5, true)
	c.decoy("hood duct", Vector3(9.0, 7.5, -7.2))


func _d_kitchen_pendants(c: Ctx) -> void:
	c.v = "pendant"
	c.hang(-1.2, 2.5, 0.9, 0.9, 2.9, Color(0.95, 0.85, 0.5))
	c.v = ""
	c.v = "pendant"
	c.hang(-3.5, 2.0, 0.9, 0.9, 4.4, Color(0.95, 0.85, 0.5))
	c.v = ""
	c.decoy("pendant lamp", Vector3(-3.5, 4.4, 2.0))


## (new) Open shelving: a step ladder up to the top shelf (spices and nothing else).
func _d_kitchen_shelves(c: Ctx) -> void:
	c.v = "counter"
	c.blk(0.0, -7.0, 2.0, 1.0, 1.0, K_CAB)
	c.v = ""
	c.deco(Vector3(2.0, 0.05, 1.0), Vector3(0.0, 1.02, -7.0), K_TOP)
	c.wshelf("n", 0.0, 2.0, 0.6, 2.6, WOOD)
	c.wshelf("n", 0.0, 2.0, 0.6, 4.1, WOOD)
	c.ladder(Vector3(1.4, 0, -7.45), Vector3(0, 0, 1), 0.0, Color(0.8, 0.8, 0.82), 4.4)
	c.decoy("spice shelf", Vector3(0.0, 4.1, -7.2))


func _p_kitchen_fridge(c: Ctx) -> void:
	c.v = "fridge"
	c.solid(Vector3(1.6, 3.4, 1.4), Vector3(-8.5, 1.7, -6.8), WHITE)   # the big fridge (nothing on it)
	c.v = ""


# ---- KIDS' ROOM
const TOY := [Color(0.95, 0.35, 0.3), Color(0.3, 0.7, 0.95), Color(0.98, 0.85, 0.25), Color(0.4, 0.85, 0.4), Color(0.75, 0.45, 0.9)]

## Toy chest -> bunk -> top bunk -> the ladder up the wall (classic A).
func _r_kids_bunk(c: Ctx) -> void:
	c.v = "toychest"
	c.blk(9.1, -0.3, 1.0, 1.0, 0.8, TOY[1])
	c.v = ""
	c.v = "bunk"
	c.plat(11.15, -0.6, 2.7, 2.0, 2.2, Color(0.95, 0.6, 0.5))
	c.v = ""
	c.v = "bunk"
	c.plat(11.4, -3.7, 2.2, 2.6, 4.0, Color(0.5, 0.75, 0.95))
	c.v = ""
	c.deco(Vector3(2.0, 0.25, 2.4), Vector3(11.4, 4.12, -3.7), Color(0.95, 0.95, 0.85))
	c.hatch(11.9, -3.6, 1.2, 1.6)
	var x := c.x_ladder("e", 4.0, 4.0, WOOD)
	c.route([c.go(9.1, 0.8, -0.3), c.go(11.0, 2.2, -0.6), c.go(11.2, 4.0, -2.8), x])


## Giant toy blocks climbing round to the one under the hatch (classic B; the last two are jumps).
func _r_kids_blocks(c: Ctx) -> void:
	var blocks := [[-1.5, 5.8, 1.0], [-3.0, 6.4, 2.4], [-4.6, 6.6, 3.8], [-6.6, 6.2, 5.2], [-6.0, 4.0, Ctx.TOPP]]
	for b in blocks:
		c.tower(b[0], b[1], 1.2, b[2])
	c.hatch(-6.0, 4.0, 1.6, 1.6)
	c.route([c.go(-1.5, 1.0, 5.8), c.go(-3.0, 2.4, 6.4), c.go(-4.6, 3.8, 6.6), c.jp(-6.6, 5.2, 6.4),
		c.jp(-6.0, Ctx.TOPP, 4.2), c.up(-6.0, 2.3)])


## Dresser -> wardrobe -> the climbing frame -> the rope in the hatch (classic C).
func _r_kids_frame(c: Ctx) -> void:
	c.v = "dresser"
	c.blk(5.5, -7.1, 1.8, 0.8, 1.2, Color(0.95, 0.95, 0.9))
	c.v = ""
	c.v = "wardrobe"
	c.blk(3.5, -7.0, 1.8, 1.0, 2.8, Color(0.6, 0.8, 0.6))
	c.v = ""
	c.plat(2.5, -5.6, 1.8, 1.2, 4.4, TOY[0])
	c.hatch(2.5, -4.0, 1.4, 1.4)
	var x := c.x_rope(5.2, 4.4)
	c.route([c.go(5.5, 1.2, -7.1), c.go(3.5, 2.8, -7.0), c.go(2.5, 4.4, -5.6), x])


## (new) Beanbag -> desk -> toy shelf -> the kids' climbing wall sideways into the hatch.
func _r_kids_wall(c: Ctx) -> void:
	c.v = "beanbag"
	c.blk(-9.8, -4.0, 1.0, 1.0, 0.6, Color(0.95, 0.6, 0.25))                           # beanbag
	c.v = ""
	c.v = "desk"
	c.blk(-11.7, -4.0, 1.6, 1.4, 1.2, Color(0.95, 0.95, 0.9))                          # desk
	c.v = ""
	c.v = "toyshelf"
	c.blk(-12.0, -6.0, 1.0, 1.4, 2.8, TOY[2])                                          # toy shelf
	c.v = ""
	c.hatch(-11.9, -3.0, 1.2, 1.4)
	var x := c.x_holds("w", 4.0, -1.5, 3.4, 2.8, Vector2(-12.0, -5.8), Color(0.6, 0.85, 0.95))
	c.route([c.go(-9.8, 0.6, -4.0), c.go(-11.7, 1.2, -4.0), c.go(-12.0, 2.8, -5.8), x])


func _d_kids_swing(c: Ctx) -> void:
	c.rope(-8.0, -2.0, 1.0, 6.0)
	c.v = "swing"
	c.deco(Vector3(0.9, 0.08, 0.35), Vector3(-8.0, 1.0, -2.0), TOY[0])
	c.v = ""
	c.decoy("swing rope", Vector3(-8.0, 6.0, -2.0))


func _d_kids_bookshelf(c: Ctx) -> void:
	c.v = "bookcase"
	c.blk(-12.0, -4.5, 1.0, 3.0, 4.6, Color(0.95, 0.85, 0.5))
	c.v = ""
	c.ladder(Vector3(-11.5, 0, -4.5), Vector3(1, 0, 0), 0.0, WOOD, 4.9)
	c.decoy("bookshelf top", Vector3(-12.0, 4.6, -4.5))


func _d_kids_kite(c: Ctx) -> void:
	c.holds(Vector3(7.5, 0, Ctx.HZ - 0.05), Vector3(0, 0, -1), 3.0, 0.4, Color(0.6, 0.85, 0.95), 4.8)
	c.wshelf("s", 7.5, 3.0, 0.8, 4.5, WOOD)
	c.decoy("kite shelf", Vector3(7.5, 4.5, 7.1))


## (new) A toy-block tower with a little ladder up its front.
func _d_kids_tower(c: Ctx) -> void:
	c.tower(-1.0, -6.8, 1.2, 4.8)
	c.ladder(Vector3(-1.0, 0, -6.2), Vector3(0, 0, 1), 0.0, WOOD, 5.1)
	c.decoy("block tower", Vector3(-1.0, 4.8, -6.8))


# ---- LAUNDRY
const L_APPL := Color(0.95, 0.96, 0.97)

## Washer -> washer + dryer -> wall shelves (a gap) -> the top shelf under the hatch (classic A).
func _r_laundry_shelves(c: Ctx) -> void:
	c.v = "washer"
	c.blk(-2.3, -7.05, 1.0, 0.9, 1.0, L_APPL)
	c.v = ""
	c.v = "washerdryer"
	c.blk(-3.5, -7.05, 1.0, 0.9, 2.6, L_APPL)
	c.v = ""
	c.deco(Vector3(0.6, 0.6, 0.05), Vector3(-3.5, 1.9, -6.58), Color(0.3, 0.35, 0.4))
	c.wshelf("n", -5.3, 1.8, 0.8, 4.2, WOOD)
	c.wshelf("n", -7.3, 0.8, 0.8, 5.6, WOOD)
	c.v = "upper"
	c.blk(-9.0, -6.9, 1.8, 1.2, Ctx.TOPP, WOOD, Ctx.TOPP - 0.25)
	c.v = ""
	c.hatch(-9.0, -6.8, 1.6, 1.4)
	c.route([c.go(-2.3, 1.0, -7.0), c.go(-3.5, 2.6, -7.0), c.go(-5.3, 4.2, -7.1), c.jp(-7.3, 5.6, -7.1),
		c.go(-9.0, Ctx.TOPP, -6.8), c.up(-9.0, -5.2)])


## Sink -> tall cabinet -> the drying loft -> its ladder up into the hatch (classic B).
func _r_laundry_loft(c: Ctx) -> void:
	c.v = "sink"
	c.blk(8.2, 7.05, 1.6, 0.9, 1.0, L_APPL)
	c.v = ""
	c.v = "cupboard"
	c.blk(6.6, 7.0, 1.2, 1.0, 2.6, Color(0.7, 0.85, 0.85))
	c.v = ""
	c.plat(4.0, 6.65, 2.4, 1.7, 4.2, WOOD)
	c.deco(Vector3(2.6, 0.03, 0.03), Vector3(3.9, 3.58, 5.9), WHITE)   # the washing line
	var wc := [Color(0.95, 0.5, 0.5), Color(0.5, 0.7, 0.95), WHITE, Color(0.95, 0.85, 0.4)]
	c.v = "clothes"
	for i in 4:
		c.deco(Vector3(0.5, 0.7, 0.04), Vector3(3.0 + i * 0.6, 3.2, 5.9), wc[i])
	c.v = ""
	c.hatch(4.0, 6.8, 1.6, 1.4)
	var x := c.x_ladder("s", 4.2, 4.2, Color(0.7, 0.7, 0.72))
	c.route([c.go(8.2, 1.0, 7.0), c.go(6.6, 2.6, 7.0), c.go(4.9, 4.2, 6.4), x])


## Laundry baskets -> the boiler -> the drain pipe through the hatch (classic C).
func _r_laundry_boiler(c: Ctx) -> void:
	c.v = "basket"
	c.blk(6.0, 4.4, 1.0, 1.0, 1.0, Color(0.85, 0.85, 0.9))
	c.v = ""
	c.v = "boiler"
	c.blk(7.5, 2.7, 1.4, 1.4, 2.4, Color(0.75, 0.3, 0.2))
	c.v = ""
	c.hatch(9.0, 1.0, 1.4, 1.4)
	var x := c.x_rope(4.2, 2.4, true)
	c.route([c.go(6.0, 1.0, 4.4), c.go(7.5, 2.4, 2.7), x])


## (new) Folding table -> stacked dryers -> a shelf -> tiled holds sideways into the hatch.
func _r_laundry_tiles(c: Ctx) -> void:
	c.v = "foldtable"
	c.blk(10.8, 3.0, 1.2, 2.4, 1.0, WHITE)                                             # folding table
	c.v = ""
	c.v = "washerdryer"
	c.blk(11.9, 0.8, 1.2, 1.0, 2.6, L_APPL)                                            # stacked dryers
	c.v = ""
	c.deco(Vector3(0.05, 0.6, 0.6), Vector3(11.28, 1.9, 0.8), Color(0.3, 0.35, 0.4))
	c.wshelf("e", -1.4, 1.6, 0.8, 4.2, WOOD)
	c.hatch(11.9, -4.0, 1.2, 1.6)
	var x := c.x_holds("e", 3.6, -1.0, 4.0, 4.2, Vector2(12.1, -1.6), Color(0.6, 0.85, 0.9))
	c.route([c.go(10.8, 1.0, 3.0), c.go(11.9, 2.6, 0.8), c.go(12.1, 4.2, -1.4), x])


func _d_laundry_sheet(c: Ctx) -> void:
	c.rope(-10.0, 0.0, 1.6, 6.5)
	c.v = "sheet"
	c.deco(Vector3(1.2, 2.0, 0.05), Vector3(-10.0, 4.0, 0.15), Color(0.95, 0.95, 1.0))
	c.v = ""
	c.decoy("bed-sheet rope", Vector3(-10.0, 6.5, 0.0))


func _d_laundry_corner(c: Ctx) -> void:
	c.v = "shelving"
	c.blk(12.1, -6.75, 0.8, 1.5, 4.6, Color(0.7, 0.85, 0.85))
	c.v = ""
	c.ladder(Vector3(11.7, 0, -6.75), Vector3(-1, 0, 0), 0.0, Color(0.7, 0.7, 0.72), 4.9)
	c.decoy("corner shelving", Vector3(12.1, 4.6, -6.75))


func _d_laundry_det(c: Ctx) -> void:
	c.holds(Vector3(-Ctx.HX + 0.05, 0, 1.0), Vector3(1, 0, 0), 2.0, 0.3, Color(0.6, 0.85, 0.9), 5.3)
	c.wshelf("w", 1.0, 2.0, 0.8, 5.0, WOOD)
	c.decoy("detergent shelf", Vector3(-12.1, 5.0, 1.0))


## (new) The airing cupboard, a ladder up its front.
func _d_laundry_airing(c: Ctx) -> void:
	c.v = "cupboard"
	c.blk(0.0, -6.9, 1.6, 1.2, 4.4, WHITE)
	c.v = ""
	c.ladder(Vector3(0.0, 0, -6.3), Vector3(0, 0, 1), 0.0, Color(0.7, 0.7, 0.72), 4.7)
	c.decoy("airing cupboard", Vector3(0.0, 4.4, -6.9))


# ---- LIVING ROOM
## Sofa -> the low bookcase -> the bookcase wall (holds) sideways into the hatch (classic A).
func _r_living_holds(c: Ctx) -> void:
	c.v = "sofa"
	c.blk(6.3, -6.0, 2.6, 1.0, 1.0, Color(0.35, 0.5, 0.78))
	c.v = ""
	c.v = "bookcase"
	c.blk(5.6, -7.1, 2.4, 0.8, 2.6, DARK_WOOD)
	c.v = ""
	c.hatch(3.0, -6.8, 1.4, 1.4)
	var x := c.x_holds("n", 4.2, -1.5, 3.6, 2.6, Vector2(5.6, -7.1), Color(0.4, 0.25, 0.16))
	c.route([c.go(6.3, 1.0, -6.0), c.go(5.6, 2.6, -7.0), x])


## Piano -> cabinet -> curtain rope -> the chandelier under the hatch (classic B).
func _r_living_chandelier(c: Ctx) -> void:
	c.v = "piano"
	c.blk(-9.0, 2.4, 2.0, 1.2, 1.4, Color(0.1, 0.1, 0.12))
	c.v = ""
	c.v = "cabinet"
	c.blk(-7.2, 2.3, 1.2, 1.4, 3.0, DARK_WOOD)
	c.v = ""
	c.rope(-5.4, 1.2, 3.4, Ctx.TOPP + 0.3)
	c.v = "chandelier"
	c.hang(-4.0, 0.5, 2.2, 2.2, Ctx.TOPP, Color(0.95, 0.8, 0.35))
	c.v = ""
	c.hatch(-4.0, 0.5, 1.6, 1.6)
	c.route([c.go(-9.0, 1.4, 2.4), c.go(-7.2, 3.0, 2.3), c.clmb(-5.4, 3.0, 1.2, Vector3.ZERO, 3.4, Ctx.TOPP + 0.3),
		c.go(-4.0, Ctx.TOPP, 0.5), c.up(-4.0, -1.2)])


## Armchair -> the mantelpiece -> the niche -> the iron ladder up the chimney into the hatch (classic C).
func _r_living_chimney(c: Ctx) -> void:
	var brick := Color(0.62, 0.32, 0.25)
	c.v = "armchair"
	c.blk(10.4, 4.5, 1.0, 1.0, 1.0, Color(0.6, 0.55, 0.4))
	c.v = ""
	c.v = "fireplace"
	c.blk(11.85, 4.5, 1.3, 2.2, 2.4, brick)
	c.v = ""
	c.deco(Vector3(0.05, 0.9, 1.2), Vector3(11.18, 0.6, 4.5), Color(0.12, 0.08, 0.06))
	c.v = "chimney"
	c.blk(12.0, 2.4, 1.0, 1.4, 4.0, brick)
	c.v = ""
	c.hatch(11.8, 4.5, 1.4, 1.6)
	var x := c.x_ladder("e", 5.6, 4.0, Color(0.25, 0.25, 0.27))
	c.route([c.go(10.4, 1.0, 4.5), c.go(11.8, 2.4, 4.6), c.go(12.0, 4.0, 2.6), x])


## (new) Armchair -> sideboard -> a high shelf -> the bell-pull rope through the hatch.
func _r_living_bell(c: Ctx) -> void:
	c.v = "armchair"
	c.blk(-2.0, 6.2, 1.0, 1.0, 1.0, Color(0.6, 0.55, 0.4))                              # armchair
	c.v = ""
	c.v = "cabinet"
	c.blk(0.0, 7.0, 2.0, 1.0, 2.4, DARK_WOOD)                                          # sideboard
	c.v = ""
	c.v = "painting"
	c.deco(Vector3(1.4, 1.0, 0.05), Vector3(0.0, 3.6, Ctx.HZ - 0.06), Color(0.85, 0.7, 0.3))   # a painting
	c.v = ""
	c.wshelf("s", 2.4, 1.6, 0.8, 4.0, DARK_WOOD)
	c.hatch(4.4, 5.6, 1.4, 1.4)
	var x := c.x_rope(4.6, 4.0)
	c.route([c.go(-2.0, 1.0, 6.2), c.go(0.0, 2.4, 7.0), c.go(2.4, 4.0, 7.1), x])


func _d_living_curtains(c: Ctx) -> void:
	for x in [-10.0, -8.6]:
		c.rope(x, 7.1, 0.8, 6.0)
		c.v = "curtain"
		c.deco(Vector3(1.1, 6.0, 0.08), Vector3(x, 4.0, 7.3), Color(0.75, 0.2, 0.25))
		c.v = ""
	c.decoy("curtain", Vector3(-10.0, 6.0, 7.1))


func _d_living_bookcase(c: Ctx) -> void:
	c.v = "bookcase"
	c.blk(-12.0, -1.5, 1.0, 3.0, 4.4, DARK_WOOD)
	c.v = ""
	c.ladder(Vector3(-11.5, 0, -1.5), Vector3(1, 0, 0), 0.0, WOOD, 4.7)
	c.decoy("tall bookcase", Vector3(-12.0, 4.4, -1.5))


func _d_living_picture(c: Ctx) -> void:
	c.holds(Vector3(1.5, 0, Ctx.HZ - 0.05), Vector3(0, 0, -1), 3.0, 0.4, Color(0.85, 0.75, 0.55), 4.7)
	c.wshelf("s", 1.5, 3.0, 0.8, 4.4, WOOD)
	c.decoy("picture ledge", Vector3(1.5, 4.4, 7.1))


## (new) A display cabinet with a library ladder hooked on it, a mirror over it.
func _d_living_display(c: Ctx) -> void:
	c.v = "cabinet"
	c.blk(0.0, -6.9, 1.6, 1.2, 3.6, DARK_WOOD)
	c.v = ""
	c.v = "mirror"
	c.deco(Vector3(1.2, 1.4, 0.05), Vector3(0.0, 5.0, -Ctx.HZ + 0.06), Color(0.75, 0.85, 0.9))
	c.v = ""
	c.ladder(Vector3(0.0, 0, -6.3), Vector3(0, 0, 1), 0.0, WOOD, 3.9)
	c.decoy("display cabinet", Vector3(0.0, 3.6, -6.9))


# ---- LIBRARY
const BOOKS := [Color(0.6, 0.2, 0.2), Color(0.2, 0.35, 0.6), Color(0.25, 0.5, 0.3), Color(0.7, 0.55, 0.2)]

## Desk -> filing cabinet -> the gallery along the wall -> the library ladder into the hatch (classic A).
func _r_library_gallery(c: Ctx) -> void:
	c.v = "desk"
	c.blk(-8.7, -0.5, 1.8, 1.0, 0.8, WOOD)
	c.v = ""
	c.v = "filing"
	c.blk(-10.4, -0.8, 0.8, 0.8, 2.6, Color(0.5, 0.52, 0.55))
	c.v = ""
	c.v = "gallery"
	c.blk(-12.05, -2.5, 0.9, 7.0, 4.4, DARK_WOOD, 4.1)
	c.v = ""
	c.hatch(-11.8, -3.0, 1.4, 1.6)
	var x := c.x_ladder("w", 4.4, 4.4, WOOD)
	c.route([c.go(-8.7, 0.8, -0.5), c.go(-10.4, 2.6, -0.8), c.go(-12.0, 4.4, -1.0), x])


## Reading chair -> book stacks, each higher, with gaps -> the last stack under the hatch (classic B).
func _r_library_stacks(c: Ctx) -> void:
	c.v = "armchair"
	c.blk(-1.1, -1.5, 1.0, 1.0, 1.0, Color(0.5, 0.25, 0.2))
	c.v = ""
	var stacks := [[0.4, 0.8, 1.8, 2.4], [2.3, 0.6, 1.4, 3.8], [4.1, 0.6, 1.4, 5.4], [6.4, 1.2, 1.4, Ctx.TOPP]]
	c.v = "bookcase"
	for i in stacks.size():
		var st: Array = stacks[i]
		c.blk(st[0], -1.5, st[1], st[2], st[3], BOOKS[i % BOOKS.size()])
	c.v = ""
	c.hatch(6.4, -1.5, 1.4, 1.4)
	c.route([c.go(-1.1, 1.0, -1.5), c.go(0.4, 2.4, -1.5), c.jp(2.3, 3.8, -1.5), c.jp(4.1, 5.4, -1.5),
		c.jp(6.4, Ctx.TOPP, -1.5), c.up(6.4, -3.1)])


## Footstool -> a rope up to the reading balcony -> its holds sideways into the hatch (classic C).
func _r_library_balcony(c: Ctx) -> void:
	c.v = "stool"
	c.blk(3.4, 5.6, 0.8, 0.8, 0.6, Color(0.5, 0.25, 0.2))
	c.v = ""
	c.rope(2.4, 6.0, 1.8, 4.5)
	c.wshelf("s", 0.9, 1.8, 0.9, 4.2, DARK_WOOD)
	c.hatch(-2.0, 6.8, 1.4, 1.4)
	var x := c.x_holds("s", 4.4, 1.6, 5.2, 4.2, Vector2(1.0, 7.0), Color(0.3, 0.2, 0.12))
	c.route([c.go(3.4, 0.6, 5.6), c.clmb(2.4, 0.6, 6.0, Vector3.ZERO, 1.8, 4.5), c.go(1.0, 4.2, 7.0), x])


## (new) Armchair -> card catalogue -> bookcase -> a jump to the hanging reading lamp -> the rope.
func _r_library_lamp(c: Ctx) -> void:
	c.v = "armchair"
	c.blk(10.0, -3.0, 1.0, 1.0, 1.0, Color(0.5, 0.25, 0.2))                            # armchair
	c.v = ""
	c.v = "filing"
	c.blk(11.8, -3.0, 1.4, 1.2, 2.4, WOOD)                                             # card catalogue
	c.v = ""
	c.v = "bookcase"
	c.blk(12.05, -0.5, 0.9, 2.4, 4.2, DARK_WOOD)                                       # bookcase
	c.v = ""
	c.v = "lamp"
	c.hang(9.8, 0.8, 1.2, 1.2, 5.6, Color(0.85, 0.7, 0.3))                             # reading lamp
	c.v = ""
	c.hatch(8.0, 2.4, 1.4, 1.4)
	var x := c.x_rope(6.2, 5.6)
	c.route([c.go(10.0, 1.0, -3.0), c.go(11.8, 2.4, -3.0), c.go(12.0, 4.2, -0.5), c.jp(9.8, 5.6, 0.8), x])


func _d_library_gallery2(c: Ctx) -> void:
	c.v = "gallery"
	c.blk(12.05, -4.0, 0.9, 4.0, 4.4, DARK_WOOD, 4.1)
	c.v = ""
	c.ladder(Vector3(11.55, 0, -4.0), Vector3(-1, 0, 0), 0.0, WOOD, 4.7)
	c.decoy("right gallery", Vector3(12.0, 4.4, -4.0))


func _d_library_loft(c: Ctx) -> void:
	c.plat(9.5, -6.7, 3.0, 1.6, 4.0, WOOD)
	c.ladder(Vector3(9.5, 0, -5.9), Vector3(0, 0, 1), 0.0, WOOD, 4.3)
	c.decoy("reading loft", Vector3(9.5, 4.0, -6.7))


func _d_library_bell(c: Ctx) -> void:
	c.rope(-8.5, 3.0, 1.8, 6.0)
	c.decoy("bell rope", Vector3(-8.5, 6.0, 3.0))


## (new) A tall stack of books against the wall, library steps up its front.
func _d_library_steps(c: Ctx) -> void:
	c.v = "bookcase"
	c.blk(0.0, -7.0, 1.2, 1.0, 4.8, BOOKS[1])
	c.v = ""
	c.ladder(Vector3(0.0, 0, -6.5), Vector3(0, 0, 1), 0.0, WOOD, 5.1)
	c.decoy("book tower", Vector3(0.0, 4.8, -7.0))


func _p_library_globe(c: Ctx) -> void:
	c.v = "globe"
	c.solid(Vector3(1.0, 1.6, 1.0), Vector3(-5.0, 0.8, 4.5), Color(0.4, 0.3, 0.2))
	c.v = ""


# ---- ATTIC
const BEAM := Color(0.5, 0.36, 0.22)

## Trunk -> box pile -> wardrobe -> the collar beam (on two posts) -> the rope through the roof hatch (classic A).
func _r_attic_beam(c: Ctx) -> void:
	c.v = "trunk"
	c.blk(-3.4, -7.0, 1.2, 0.8, 0.8, Color(0.45, 0.3, 0.2))
	c.v = ""
	c.v = "boxes"
	c.blk(-5.0, -7.0, 1.2, 1.0, 2.2, Color(0.75, 0.6, 0.4))
	c.v = ""
	c.v = "wardrobe"
	c.blk(-6.8, -7.05, 1.2, 0.9, 3.6, Color(0.4, 0.3, 0.22))
	c.v = ""
	c.v = "beam"
	c.blk(-7.0, -5.55, 6.0, 0.9, 5.2, BEAM, 4.9)   # (0.9 deep, not 0.6: bots stopped on it)
	c.v = ""
	c.v = "post"
	for x in [-10.15, -3.85]:
		c.solid(Vector3(0.3, Ctx.CLEAR, 0.3), Vector3(x, Ctx.CLEAR * 0.5, -5.6), BEAM)
	c.v = ""
	c.hatch(-6.0, -3.8, 1.4, 1.4)   # (0.2 m nearer the beam than the classic one)
	var x := c.x_rope(6.0, 5.2)
	c.route([c.go(-3.4, 0.8, -7.0), c.go(-5.0, 2.2, -7.0), c.go(-6.8, 3.6, -7.05), c.go(-6.8, 5.2, -5.6), x])


## Crate -> dresser -> old wardrobe -> the beam from the wall -> a crate on a hanging shelf under the hatch (classic B).
func _r_attic_shelf(c: Ctx) -> void:
	c.v = "crate"
	c.blk(1.5, 3.5, 1.0, 1.0, 1.0, Color(0.62, 0.46, 0.28))
	c.v = ""
	c.v = "dresser"
	c.blk(3.4, 3.5, 1.2, 1.2, 2.4, Color(0.55, 0.42, 0.3))
	c.v = ""
	c.v = "wardrobe"
	c.blk(5.2, 5.4, 1.0, 1.2, 4.0, Color(0.4, 0.3, 0.22))
	c.v = ""
	c.v = "beam"
	c.blk(6.4, 6.05, 0.6, 2.9, 5.6, BEAM, 5.3)
	c.v = ""
	c.hang(8.0, 3.5, 2.0, 2.0, Ctx.TOPP, Color(0.62, 0.46, 0.28))
	c.hatch(8.0, 3.5, 1.4, 1.4)
	c.route([c.go(1.5, 1.0, 3.5), c.go(3.4, 2.4, 3.5), c.jp(5.2, 4.0, 5.4), c.go(6.4, 5.6, 5.4),
		c.jp(8.0, Ctx.TOPP, 3.5), c.up(8.0, 1.9)])


## Steamer trunks in the corner -> a hanging lamp -> the iron rungs up the chimney into the hatch (classic C).
func _r_attic_chimney(c: Ctx) -> void:
	c.v = "trunk"
	c.blk(9.5, -7.05, 1.0, 0.9, 1.2, Color(0.45, 0.3, 0.2))
	c.v = ""
	c.v = "trunks"
	c.blk(10.8, -7.1, 0.8, 0.8, 2.8, Color(0.5, 0.35, 0.25))
	c.v = ""
	c.v = "lamp"
	c.hang(10.4, -5.0, 0.8, 0.8, 4.2, Color(0.95, 0.85, 0.5))
	c.v = ""
	c.v = "chimneywall"
	c.deco(Vector3(0.04, Ctx.CLEAR, 2.4), Vector3(Ctx.HX - 0.06, Ctx.CLEAR * 0.5, -5.0), Color(0.62, 0.32, 0.25))
	c.v = ""
	c.hatch(11.8, -5.0, 1.4, 1.6)
	var x := c.x_ladder("e", 6.2, 4.2, Color(0.25, 0.25, 0.27))
	c.route([c.go(9.5, 1.2, -7.0), c.go(10.8, 2.8, -7.1), c.jp(10.4, 4.2, -5.0), x])


## (new) Suitcase -> crate stack -> an old dresser -> holds on the gable wall into the hatch.
func _r_attic_gable(c: Ctx) -> void:
	c.v = "trunk"
	c.blk(-9.8, 1.0, 1.0, 1.4, 0.8, Color(0.45, 0.3, 0.2))                             # suitcase
	c.v = ""
	c.v = "boxes"
	c.blk(-11.5, 1.0, 1.4, 1.4, 2.2, Color(0.62, 0.46, 0.28))                          # crates
	c.v = ""
	c.v = "wardrobe"
	c.blk(-11.9, -1.2, 1.2, 1.4, 3.8, DARK_WOOD)                                       # dresser
	c.v = ""
	c.hatch(-11.9, -4.6, 1.2, 1.4)
	var x := c.x_holds("w", 4.4, 1.5, 4.4, 3.8, Vector2(-12.0, -1.2), Color(0.55, 0.45, 0.35))
	c.route([c.go(-9.8, 0.8, 1.0), c.go(-11.5, 2.2, 1.0), c.go(-11.9, 3.8, -1.2), x])


func _d_attic_ridge(c: Ctx) -> void:
	c.rope(0.0, -1.0, 2.0, 6.5)
	c.decoy("ridge rope", Vector3(0.0, 6.5, -1.0))


func _d_attic_storage(c: Ctx) -> void:
	c.plat(-11.0, 6.0, 3.0, 3.0, 4.8, WOOD)
	c.ladder(Vector3(-11.0, 0, 4.5), Vector3(0, 0, -1), 0.0, WOOD, 5.1)
	c.decoy("storage platform", Vector3(-11.0, 4.8, 6.0))


func _d_attic_rafter(c: Ctx) -> void:
	c.holds(Vector3(-Ctx.HX + 0.05, 0, 1.5), Vector3(1, 0, 0), 2.6, 0.4, Color(0.55, 0.45, 0.35), 4.3)
	c.wshelf("w", 1.5, 2.6, 0.8, 4.0, BEAM)
	c.decoy("rafter ledge", Vector3(-12.1, 4.0, 1.5))


## (new) Trunks stacked up to a dormer ledge.
func _d_attic_dormer(c: Ctx) -> void:
	c.v = "trunk"
	c.blk(-1.0, -7.05, 1.2, 0.9, 1.0, Color(0.45, 0.3, 0.2))
	c.v = ""
	c.v = "trunks"
	c.blk(0.4, -7.05, 1.0, 0.9, 2.4, Color(0.5, 0.35, 0.25))
	c.v = ""
	c.wshelf("n", 2.2, 1.6, 0.8, 3.8, BEAM)
	c.decoy("dormer ledge", Vector3(2.2, 3.8, -7.1))
