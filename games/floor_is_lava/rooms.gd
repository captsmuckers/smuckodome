extends RefCounted
## THE FLOOR IS LAVA: room layouts for the generated floors (2026-12-08, owner: the rooms read as random clutter;
## "a kitchen should look like a kitchen"). procgen.gd lays its ways up out of real furniture from here, and
## furnishes the rest of the room the way a real one is laid out:
##  - every piece comes out of the catalogue (catalogue.gd) at a real size: a height a real one comes in, and
##    the footprint its model has at that height (the same scale on every axis: no giant fridges);
##  - the ways' perches up to the room's furniture height (fmax()) are furniture: a counter, a fridge, a
##    wardrobe, the car... (perch_pick()), against the walls where the piece belongs there (procgen.gd lays the
##    ways along the walls), out in the room for the free-standing ones (an island, a table, a car, a bed);
##  - plan(): the room's own furniture groups, placed in what's left: runs along the walls (counters with a
##    fridge, a workbench with tool chests, washers and dryers, a wall of bookcases), sets out in the room (the
##    kitchen island, the dining table and chairs on a rug, sofa + coffee table + armchair, the car), tall
##    pieces against the walls and things hung from the ceiling over them (a pot rack, a chandelier, a storage
##    rack). Each is one extra for procgen.gd's validator (it can drop one that spoils the floor).
## Furniture is solid (one box collider over the whole piece, "blk" from the floor); chairs, stools, rugs, lamps
## and small things are dressing ("prop" records: decor.gd draws them, nothing collides with them).
## Records are plain data like the rest of procgen.gd's: the same seed makes the same room on every peer, and a
## dedicated server builds the colliders without loading a model.

const Cat = preload("res://games/floor_is_lava/catalogue.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")

const HX := 12.5
const HZ := 7.5
const WALL_GAP := 0.04        # furniture against a wall stands this far off it
const MAX_USE := 3            # a model at most this many times on a floor (while another one fits)
const PERCH_DEPTH := 0.58     # a way's furniture perch is at least this deep (a shelving unit isn't: you miss it)
const PILE_W := 1.6          # how often a pile is a way's step next to a piece of furniture that fits (weight)
const PERCH_MAX := 4.3       # ... and no longer than this (a car or a sofa at the room's scale is a set, not a step)
const MAX_USE_SHELF := 5      # (the library's walls of bookcases: three kinds of tall bookcase, five each)
## SHRUNK-PLAYER ROOMS (owner, 2026-12-08): every room is a real room scaled up by K, so the players are toy-
## sized in it. The catalogue holds real heights; a piece stands at K times a real one, give or take PIECE_VAR
## (the same scale on every axis). The 8.7 m room is a real room 2.6 m high. Critters and anything else that
## should match the furniture scale by room_scale(theme).
const K := 2.6
const PIECE_VAR := 0.12
const TOP_MAX := 7.4          # (nothing standing reaches higher: the ceiling is at 8.7)
const VEHICLES := ["car", "truck", "van"]
## Pieces that say which room this is: picked more often for a way's perch when they fit.
const HERO := {"bench": 3.0, "toolchest": 2.5, "car": 2.0, "truck": 1.5, "van": 1.5, "tank": 1.2, "fridge": 1.5,
	"counter": 3.0, "counter2": 2.0, "fridgebig": 2.0, "island": 1.5, "pantry": 1.5,
	"bed": 2.0, "bunk": 2.5, "desk": 1.5, "dresser": 1.5, "wardrobe": 1.5, "blocks2": 1.5, "blocks3": 1.5,
	"washer": 3.0, "stack": 2.5, "utility": 1.5, "heater": 1.5,
	"sofa": 3.0, "armchair": 1.5, "fireplace": 2.0, "sideboard": 1.5, "bookcase": 2.0, "display": 1.5,
	"lowcase": 1.5, "catalogue": 1.5, "readtable": 1.5,
	"trunk": 2.5, "boxes": 1.5, "chest": 1.5, "sofa_sheet": 2.0}

var th := 0
var rng: Seeded                 # (procgen.gd's, so the floor's stream stays one stream)
var uses := {}                 # model -> times placed on this floor
var idn := {}                  # item id -> times placed


func _init(theme: int, r: Seeded) -> void:
	th = theme
	rng = r


## How much bigger than real this room is (the same for every room now; per room so a room may differ later).
static func room_scale(_theme: int) -> float:
	return K


## The heights a piece stands at in the room: [lo, hi] (real heights times K, PIECE_VAR either way).
static func hr(it: Dictionary) -> Array:
	return [float(it.h[0]) * K * (1.0 - PIECE_VAR), minf(float(it.h[1]) * K * (1.0 + PIECE_VAR), TOP_MAX)]


## The highest furniture perch this room has: over it a way's perch hangs or is fixed to a wall (procgen.gd).
func fmax() -> float:
	var m := 0.0
	for it in Cat.CAT[th]:
		if bool(it.perch):
			m = maxf(m, float(hr(it)[1]))
	return minf(m, 6.9)


func item(id: String) -> Dictionary:
	for it in Cat.CAT[th]:
		if str(it.id) == id:
			return it
	return {}


## A piece of furniture for a way's perch with its top in [lo, hi]: {"it", "h"} or {}. wall / free: may it
## stand against a wall / out in the room (the way's layout tries both when it can).
func perch_pick(lo: float, hi: float, maxlen := PERCH_MAX) -> Dictionary:
	var opts: Array = []
	var ws: Array = []
	for it in Cat.CAT[th]:
		if not bool(it.perch):
			continue
		var a := maxf(lo, float(hr(it)[0]))
		var b := minf(hi, float(hr(it)[1]))
		if b < a - 0.001:
			continue
		if str(it.id) in VEHICLES and _veh() >= 1:
			continue
		if cap_left(it) < 1:
			continue
		b = minf(b, maxlen / maxf(float(it.r[0]), float(it.r[1])))   # (a way's perch no longer than PERCH_MAX)
		if b < a - 0.001:
			continue
		if float(it.r[1]) * b < PERCH_DEPTH:
			continue   # (too shallow to land a jump on, even at its tallest here)
		if float(it.r[1]) * a < PERCH_DEPTH:
			a = PERCH_DEPTH / float(it.r[1])
		var w := float(HERO.get(it.id, 1.0)) / (1.0 + 1.5 * float(idn.get(it.id, 0)))
		opts.append([it, a, b])
		ws.append(w)
	# piles of small things: a step of any height up to STACK_MAX
	for pl in piles(lo, hi):
		opts.append([pl.it, float(pl.h), float(pl.h)])
		ws.append(PILE_W)
	if opts.is_empty():
		return {}
	var o: Array = opts[rng.pick_weighted(ws)]
	var h := snappedf(rng.f(float(o[1]), float(o[2])), 0.05)
	h = clampf(h, float(o[1]), float(o[2]))
	return {"it": o[0], "h": snappedf(h, 0.01)}


## Other pieces that come in height h (exactly: the way's heights are fixed by then), shuffled, the ones out of
## variety left out: [{"it", "h"}].
func alts(h: float, not_id: String, no_vehicle: bool) -> Array:
	var out: Array = []
	for it in Cat.CAT[th]:
		if not bool(it.perch) or str(it.id) == not_id or h < float(hr(it)[0]) - 0.001 or h > float(hr(it)[1]) + 0.001:
			continue
		if str(it.id) in VEHICLES and (no_vehicle or _veh() >= 1):
			continue
		if _fresh(it) == "" or float(it.r[1]) * h < PERCH_DEPTH or maxf(float(it.r[0]), float(it.r[1])) * h > PERCH_MAX:
			continue
		out.append({"it": it, "h": h})
	for st in STACKS[th]:
		if h <= STACK_MAX:
			var pit := stack_item(st, h)
			if not pit.is_empty() and float(pit.r[1]) * h >= PERCH_DEPTH and _fresh(pit) != "":
				out.append({"it": pit, "h": h})
	return rng.shuffled(out)


func _veh() -> int:
	var n := 0
	for v in VEHICLES:
		n += int(idn.get(v, 0))
	return n


## How many side by side for a perch (wide enough to land on: about a metre or more) and the footprint
## [width along its front, depth]. pair: back to back (out in the room).
func perch_n(it: Dictionary, h: float) -> int:
	var w := float(it.r[0]) * h
	var n := 1
	var most := mini(int(it.n), maxi(1, cap_left(it)))
	while n < most and n * w < 0.95:
		n += 1
	if n < most and rng.chance(0.3) and (n + 1) * w < 2.4:
		n += 1
	return n


## A model at most this many times on a floor.
func _cap(it: Dictionary) -> int:
	return MAX_USE_SHELF if th == 5 and str(it.id) in ["bookcase", "tallshelf"] else MAX_USE


## How many more of the item's units this floor can take (its models under their cap).
func cap_left(it: Dictionary) -> int:
	var n := 0
	for m in it.v:
		n += maxi(0, _cap(it) - int(uses.get(m, 0)))
	return n


static func foot(it: Dictionary, h: float, n: int, pair: bool) -> Vector2:
	return Vector2(float(it.r[0]) * h * n, float(it.r[1]) * h * (2.0 if pair else 1.0))


## The world rect of a piece centred on c, its front facing f (an axis), footprint fp (width, depth).
static func rect_of(c: Vector2, f: Vector2, fp: Vector2) -> Rect2:
	var s := Vector2(fp.y, fp.x) if absf(f.x) > 0.5 else fp
	return Rect2(c - s * 0.5, s)


static func yaw_of(f: Vector2) -> float:
	return snappedf(rad_to_deg(atan2(f.x, f.y)), 0.01)


## The least used model of the item still under MAX_USE ("" when all are at it).
func _fresh(it: Dictionary) -> String:
	var best := ""
	var bu := 999
	for m in it.v:
		var u := int(uses.get(m, 0))
		if u < _cap(it) and u < bu:
			bu = u
			best = m
	return best


func _variant(it: Dictionary) -> String:
	var opts: Array = []
	var lo := 999
	for m in it.v:
		lo = mini(lo, int(uses.get(m, 0)))
	for m in it.v:
		if int(uses.get(m, 0)) == lo or int(uses.get(m, 0)) < _cap(it) and rng.chance(0.35):
			opts.append(m)   # (the least used, now and then another one still under its cap: not always in turn)
	var m: String = opts[rng.i(0, opts.size() - 1)]
	uses[m] = int(uses.get(m, 0)) + 1
	return m


## The records of one piece (it at height h, n side by side, pair back to back, centred on c, front facing f):
## one collider box over all of it (the perch) whose "parts" are the models decor.gd draws. y0 > 0: it hangs on
## a wall at that height (upper cabinets).
func emit(it: Dictionary, h: float, n: int, pair: bool, c: Vector2, f: Vector2, col: Color, y0 := 0.0) -> Dictionary:
	idn[it.id] = int(idn.get(it.id, 0)) + 1
	var fp := foot(it, h, n, pair)
	var r := rect_of(c, f, fp)
	var uw := fp.x / n
	var ud := float(it.r[1]) * h
	var along := Vector2(-f.y, f.x)
	var parts: Array = []
	var st := int(it.get("stack", 1))
	for q in (2 if pair else 1):
		var fq := f if q == 0 else -f
		var back := f * (ud * 0.5) * (1.0 if q == 0 else -1.0) if pair else Vector2.ZERO
		for i in n:
			var p := c + along * ((i + 0.5) * uw - fp.x * 0.5) + back
			var m := _variant(it)
			for j in st:
				var part := {"m": m, "x": snappedf(p.x, 0.001), "z": snappedf(p.y, 0.001), "y": snappedf(y0 + (h - y0) * j / st, 0.001),
					"w": snappedf(uw, 0.001), "h": snappedf((h - y0) / st, 0.001), "d": snappedf(ud, 0.001), "yaw": yaw_of(fq) + (90.0 * (j % 2) if st > 1 and m.ends_with("2x2") else 0.0)}
				if it.tint != null:
					part["tint"] = it.tint
				if st > 1:
					part["toy"] = rng.i(0, 4)
				parts.append(part)
	return {"f": "blk", "x": snappedf(r.get_center().x, 0.001), "z": snappedf(r.get_center().y, 0.001), "w": snappedf(r.size.x, 0.001),
		"d": snappedf(r.size.y, 0.001), "top": h, "y0": y0, "col": col, "fur": str(it.id), "parts": parts}


## A dressing record: model m standing at p (y up), height h (footprint from its own proportions, or fp), facing f.
func prop(m: String, p: Vector3, h: float, f: Vector2, fp := Vector2.ZERO, yaw_add := 0.0) -> Dictionary:
	var r: Array = Cat.DRESS.get(m, [1.0, 1.0])
	var s := fp if fp != Vector2.ZERO else Vector2(float(r[0]) * h, float(r[1]) * h)
	if int(uses.get(m, 0)) >= MAX_USE:
		return {"f": "skip", "x": p.x, "z": p.z}   # (layout() drops these: a model at most MAX_USE times, dressing too)
	uses[m] = int(uses.get(m, 0)) + 1
	return {"f": "prop", "m": m, "x": snappedf(p.x, 0.001), "z": snappedf(p.z, 0.001), "y": snappedf(p.y, 0.001), "w": snappedf(s.x, 0.001),
		"h": snappedf(h, 0.001), "d": snappedf(s.y, 0.001), "yaw": yaw_of(f) + yaw_add}


# ------------------------------------------------------------------ the room's own furniture (plan)

## The groups a room is furnished with after its ways up, in the order they're placed (the biggest first):
## ["run", [[id, nmin, nmax], ...], extra] (a run along a wall, the pieces side by side), ["set", name] (a
## composed group out in the room), ["tall", id] (one tall piece against a wall), ["tease", look] (a thing hung
## from the ceiling, out of reach). Several runs of one recipe may come out; some are left to chance.
const PLAN := [
	[   # garage: the car in the middle, a workshop wall, shelving, drums and tyres, the old fridge, storage racks over head
		["set", "vehicle"], ["run", [["toolchest", 1, 1], ["bench", 1, 2], ["toolchest", 0, 2]], "workshop"],
		["run", [["shelving", 2, 3]], ""], ["run", [["drum", 2, 3], ["tank", 0, 1]], ""], ["run", [["tires", 1, 2]], "tires"],
		["run", [["bench", 1, 2], ["toolchest", 1, 1]], "workshop"], ["tall", "fridge"], ["run", [["washer", 2, 2]], ""],
		["run", [["shelving", 1, 2]], ""], ["run", [["longchest", 1, 1]], "workshop"], ["run", [["tires", 1, 1], ["drum", 1, 2]], "tires"],
		["tease", "rack"], ["tease", "rack"], ["tease", "rack"],
	],
	[   # kitchen: counter runs with a fridge and wall cabinets on most walls, the island, the dining table, the pantry
		["run", [["fridgebig", 1, 1], ["counter", 3, 6]], "counter"], ["set", "island"], ["set", "dining"],
		["run", [["counter", 3, 6]], "counter"], ["run", [["counter2", 2, 4]], "counter"], ["tall", "pantry"],
		["run", [["counter", 2, 4], ["fridge", 1, 1]], "counter"], ["run", [["counter2", 2, 4], ["pantry", 1, 1]], "counter"],
		["tall", "hutch"], ["tall", "minifridge"], ["run", [["counter", 2, 4]], "counter"], ["tall", "pantry"],
		["tease", "potrack"], ["tease", "potrack"], ["tease", "pendant"],
	],
	[   # kids' room: beds with their heads on a wall, the play rug with the blocks, desks, dressers and toy shelves
		["set", "bed"], ["set", "play"], ["set", "bed"], ["run", [["desk", 1, 1]], "desk"], ["run", [["dresser", 1, 1], ["lowshelf", 1, 2]], "toys"],
		["tall", "wardrobe"], ["run", [["toyshelf", 1, 2]], "toys"], ["run", [["toychest", 1, 1], ["cabinet", 0, 1]], "toys"],
		["run", [["lowshelf", 2, 3]], "toys"], ["tall", "wardrobe"], ["run", [["desk", 1, 1]], "desk"], ["run", [["cabinet", 1, 2], ["toychest", 0, 1]], "toys"],
		["set", "play"], ["tease", "lamp"], ["tease", "swing"], ["tease", "lamp"],
	],
	[   # laundry: rows of washers and dryers, stacked pairs, utility sinks, the folding table, shelving, drying racks
		["run", [["washer", 2, 4], ["utility", 0, 2]], "laundry"], ["run", [["washer", 2, 4]], "laundry"], ["run", [["stack", 1, 2]], ""],
		["set", "fold"], ["run", [["sinktable", 1, 1], ["utility", 1, 2]], "laundry"], ["tall", "heater"], ["run", [["shelving", 2, 2]], ""],
		["tall", "cupboard"], ["run", [["hamper", 1, 2]], ""], ["run", [["stack", 1, 2], ["washer", 1, 2]], "laundry"], ["set", "fold"],
		["run", [["utility", 2, 3]], "laundry"], ["tease", "dryrack"], ["tease", "dryrack"], ["tease", "dryrack"],
	],
	[   # living room: the TV corner with the sofa on a rug, the fireplace, bookcases, sideboards, display cabinets
		["set", "lounge"], ["run", [["fireplace", 1, 1]], "fireplace"], ["run", [["bookcase", 2, 3]], ""], ["run", [["sideboard", 1, 1]], "sideboard"],
		["tall", "display"], ["set", "reading"], ["run", [["curio", 1, 2]], ""], ["tall", "highboy"], ["tall", "clock"],
		["run", [["sideboard", 1, 1]], "sideboard"], ["run", [["bookcase", 1, 2], ["display", 1, 1]], ""], ["set", "reading"],
		["tease", "chandelier"], ["tease", "chandelier"],
	],
	[   # library: walls of bookcases, the stacks, reading tables, desks, the card catalogue
		["run", [["bookcase", 3, 4]], ""], ["set", "reading"], ["run", [["bookcase", 3, 4]], ""], ["set", "stacks"],
		["run", [["bookcase", 2, 4]], ""], ["set", "stacks"], ["run", [["tallshelf", 2, 3]], ""], ["run", [["desk", 1, 1]], "desk"],
		["run", [["catalogue", 1, 1], ["cabinet", 0, 1]], ""], ["run", [["lowcase", 2, 3]], ""], ["tall", "clock"], ["set", "reading"],
		["run", [["bookcase", 2, 3]], ""], ["set", "stacks"], ["tease", "chandelier"], ["tease", "chandelier"],
	],
	[   # attic: furniture under dust sheets, trunks, boxes and crates, an old dresser and wardrobe, barrels
		["set", "sheets"], ["run", [["trunk", 1, 2], ["trunkm", 0, 1]], ""], ["run", [["boxes", 1, 1], ["crates", 0, 1]], ""],
		["run", [["dresser", 1, 1]], "attic"], ["tall", "wardrobe"], ["run", [["barrel", 1, 2], ["box", 0, 2]], ""], ["tall", "clock"],
		["run", [["chest", 1, 1]], ""], ["set", "sheets"], ["run", [["trunk", 1, 2], ["box", 1, 2]], ""], ["run", [["trunkm", 1, 2], ["barrel", 0, 1]], ""],
		["tall", "wardrobe"], ["tease", "lantern"], ["tease", "lantern"],
	],
]


## What lines the walls' free stretches after the plan (procgen.gd _fill_walls): [run segments, extra] per room.
const FILL := [
	[[[["toolchest", 1, 2], ["bench", 1, 1]], "workshop"], [[["drum", 2, 3]], ""], [[["tires", 1, 2]], "tires"], [[["shelving", 1, 2]], ""],
		[[["washer", 1, 2]], ""], [[["tank", 1, 1], ["drum", 1, 1]], ""], [[["bench", 1, 1], ["toolchest", 1, 1]], "workshop"]],
	[[[["counter", 2, 5]], "counter"], [[["counter2", 2, 4]], "counter"], [[["counter", 1, 3], ["fridge", 1, 1]], "counter"],
		[[["pantry", 1, 1], ["counter", 1, 3]], "counter"]],
	[[[["lowshelf", 1, 3]], "toys"], [[["toychest", 1, 1], ["cabinet", 1, 1]], "toys"], [[["dresser", 1, 1]], "toys"], [[["toyshelf", 1, 1]], "toys"],
		[[["desk", 1, 1]], "desk"], [[["wardrobe", 1, 1]], ""]],
	[[[["washer", 2, 4]], "laundry"], [[["utility", 1, 3]], "laundry"], [[["stack", 1, 2]], ""], [[["shelving", 1, 2]], ""],
		[[["hamper", 1, 1], ["utility", 1, 1]], "laundry"], [[["cupboard", 1, 1]], ""]],
	[[[["sideboard", 1, 1]], "sideboard"], [[["curio", 1, 2]], ""], [[["bookcase", 1, 2]], ""], [[["display", 1, 1], ["sideboard", 1, 1]], ""],
		[[["highboy", 1, 1]], ""], [[["armchair", 1, 1]], ""]],
	[[[["bookcase", 2, 4]], ""], [[["lowcase", 1, 3]], ""], [[["lowwide", 1, 3]], ""], [[["lowshelf", 1, 2]], ""], [[["tallshelf", 1, 3]], ""], [[["cabinet", 1, 1], ["catalogue", 1, 1]], ""],
		[[["bookcase", 1, 3]], ""]],
	[[[["trunk", 1, 2]], ""], [[["box", 1, 2], ["barrel", 1, 1]], ""], [[["trunkm", 1, 2]], ""], [[["boxes", 1, 1]], ""], [[["dresser", 1, 1]], "attic"],
		[[["chest", 1, 1]], ""], [[["wardrobe", 1, 1]], ""]],
]


## A group laid out (not placed yet): {"pieces": [{"rect", "top"}], "recs", "rect" (all of it)} around the origin,
## front facing +z (into the room); procgen.gd turns and moves it (place()). run groups: their length along the
## wall in "len". {} when the room has run out of a piece (variety) or the recipe can't be made.
func layout(g: Array, col: Color) -> Dictionary:
	var out := _layout(g, col)   # (in real metres)
	if not out.is_empty():
		_scale_lay(out, K * (1.0 + rng.f(-PIECE_VAR, PIECE_VAR)))
		out.recs = (out.recs as Array).filter(func(r): return str(r.f) != "skip")
		var solid := false
		for r in out.recs:
			solid = solid or str(r.f) == "blk"
		if not solid:
			return {}
	return out


func _layout(g: Array, col: Color) -> Dictionary:
	match str(g[0]):
		"run":
			return _run(g[1], str(g[2]), col)
		"tall":
			var it := item(str(g[1]))
			if it.is_empty() or _fresh(it) == "":
				return {}
			return _run([[str(g[1]), 1, 1]], "", col)
		"set":
			return _make_set(str(g[1]), col)
	return {}


## A run along a wall: the pieces side by side, backs on the wall (z = 0 is the wall, the run faces +z).
func _run(segs: Array, extra: String, col: Color) -> Dictionary:
	var seq: Array = []
	var want := {}   # units of each item this run takes (within what the floor has left of it)
	for s in segs:
		var it := item(str(s[0]))
		if it.is_empty():
			continue
		var n := mini(rng.i(int(s[1]), int(s[2])), cap_left(it) - int(want.get(it.id, 0)))
		want[it.id] = int(want.get(it.id, 0)) + maxi(n, 0)
		if n > 0:
			seq.append([it, n])
	if seq.is_empty():
		return {}
	if rng.chance(0.5):
		seq.reverse()
	var recs: Array = []
	var pieces: Array = []
	var x := 0.0
	var hs := {}
	for e in seq:
		var it: Dictionary = e[0]
		if not hs.has(it.id):
			hs[it.id] = snappedf(rng.f(float(it.h[0]), float(it.h[1])), 0.05)
		var h := clampf(float(hs[it.id]), float(it.h[0]), float(it.h[1]))
		var fp := foot(it, h, 1, false)
		for i in int(e[1]):
			var c := Vector2(x + fp.x * 0.5, fp.y * 0.5 + WALL_GAP)
			recs.append(emit(it, h, 1, false, c, Vector2(0, 1), col))
			pieces.append({"rect": rect_of(c, Vector2(0, 1), fp), "top": h})
			x += fp.x
	var len := x
	var ends: Array = []
	for p in pieces:
		ends.append(p.rect.end.x - len * 0.5)
	# centre it on x = 0
	for r in recs:
		_shift(r, Vector2(-len * 0.5, 0))
	for p in pieces:
		p.rect = Rect2(p.rect.position - Vector2(len * 0.5, 0), p.rect.size)
	_run_extra(extra, recs, pieces, len)
	# which unit of the run each record and piece goes with (from where it is along the run): procgen.gd keeps
	# the units that fit from one end when the whole run doesn't
	for r in recs:
		r["_g"] = _unit_at(ends, float(r.x))
	for p in pieces:
		p["g"] = _unit_at(ends, (p.rect as Rect2).get_center().x)
	return {"recs": recs, "pieces": pieces, "len": len, "units": ends.size()}


static func _unit_at(ends: Array, x: float) -> int:
	for i in ends.size():
		if x <= float(ends[i]) + 0.001:
			return i
	return ends.size() - 1


## What goes with a run: upper cabinets over kitchen counters, a toolbox and a pegboard at a workbench, things
## on the counters, a chair at a desk, a fire screen and a rug at the fireplace.
func _run_extra(extra: String, recs: Array, pieces: Array, len: float) -> void:
	var low: Array = []   # the run's low pieces (counters, benches): [rec]
	for r in recs:
		if float(r.top) < 1.2 and str(r.f) == "blk":
			low.append(r)
	match extra:
		"counter":
			# upper cabinets on the wall over the counters (1.5 - 2.2 m; solid: you can stand on top of them)
			var cabs := ["furniture/kitchenCabinetUpper", "furniture/kitchenCabinetUpperDouble", "kaykit_kitchen/kitchencabinet"]
			for r in low:
				if rng.chance(0.75):
					var cw := float(r.w)
					var n := maxi(1, int(round(cw / 0.8)))
					var parts: Array = []
					for i in n:
						var m: String = cabs[rng.i(0, cabs.size() - 1)]
						for cm in rng.shuffled(cabs):
							if int(uses.get(cm, 0)) < MAX_USE:
								m = cm
						if int(uses.get(m, 0)) >= MAX_USE:
							continue
						uses[m] = int(uses.get(m, 0)) + 1
						parts.append({"m": m, "x": snappedf(float(r.x) - cw * 0.5 + (i + 0.5) * cw / n, 0.001), "z": snappedf(WALL_GAP + 0.19, 0.001),
							"y": 1.5, "w": snappedf(cw / n, 0.001), "h": 0.7, "d": 0.38, "yaw": 0.0})
					if parts.size() == n:
						recs.append({"f": "blk", "x": float(r.x), "z": snappedf(WALL_GAP + 0.19, 0.001), "w": cw, "d": 0.38, "top": 2.2, "y0": 1.5,
							"col": r.col, "fur": "upper", "parts": parts})
						pieces.append({"rect": Rect2(float(r.x) - cw * 0.5, WALL_GAP, cw, 0.38), "top": 2.2})
				var tp := float(r.top)
				if rng.chance(0.5):
					var m2: String = ["furniture/kitchenMicrowave", "kaykit_kitchen/pot_A", "kaykit_kitchen/jar_A_large", "kaykit_kitchen/bowl"][rng.i(0, 3)]
					recs.append(prop(m2, Vector3(float(r.x) + rng.f(-0.2, 0.2), tp, 0.35), 0.3 if m2 != "kaykit_kitchen/bowl" else 0.12, Vector2(0, 1)))
		"workshop":
			for r in low:
				if rng.chance(0.6):
					recs.append(prop("props/toolbox", Vector3(float(r.x) + rng.f(-0.2, 0.2), float(r.top), 0.45), 0.25, Vector2(1, 0)))
			if not low.is_empty() and int(uses.get("pegboard", 0)) < 2:
				recs.append({"f": "prop", "m": "pegboard", "x": 0.0, "z": 0.06, "y": 1.35, "w": minf(len, 2.6), "h": 1.3, "d": 0.06, "yaw": 0.0})
				uses["pegboard"] = int(uses.get("pegboard", 0)) + 1
		"tires":
			recs.append(prop("props/traffic-cone", Vector3(len * 0.5 + 0.35, 0, 0.35), 0.6, Vector2(0, 1)))
		"desk":
			recs.append(prop("furniture/chairDesk", Vector3(0, 0, 1.05), 0.95, Vector2(0, -1)))
			recs.append(prop("furniture/computerScreen" if th == 2 else "furniture/radio", Vector3(0.2, 0.75, 0.25), 0.38, Vector2(0, 1)))
			recs.append(prop("kaykit_furniture/lamp_standing", Vector3(len * 0.5 + 0.4, 0, 0.35), 1.6, Vector2(0, 1)))
		"toys":
			for r in low:
				if rng.chance(0.5):
					var tm: String = ["furniture/bear", "props/doll", "props/rubber-duck", "lunch/windup-robot"][rng.i(0, 3)]
					recs.append(prop(tm, Vector3(float(r.x), float(r.top), 0.3), 0.35, Vector2(0, 1), Vector2.ZERO, rng.f(-25, 25)))
		"laundry":
			for r in low:
				if rng.chance(0.5):
					var lm: String = ["props/container-bottle", "props/hand-wash-bottle", "kaykit_proto/Box_C"][rng.i(0, 2)]
					recs.append(prop(lm, Vector3(float(r.x) + rng.f(-0.15, 0.15), float(r.top), 0.35), 0.35 if lm != "kaykit_proto/Box_C" else 0.25, Vector2(0, 1)))
		"fireplace":
			recs.append(prop("kaykit_dungeon/candle_triple", Vector3(-0.4, float(recs[0].top), 0.3), 0.35, Vector2(0, 1)))
			recs.append({"f": "prop", "m": "rug:house/Carpet_Round", "x": 0.0, "z": 1.35, "y": 0.0, "w": 2.0, "h": 0.02, "d": 1.4, "yaw": 0.0})
			pieces.append({"rect": Rect2(-1.0, 0.7, 2.0, 1.4), "top": 0.0})
		"sideboard":
			recs.append(prop("house/Houseplant_8", Vector3(len * 0.5 + 0.35, 0, 0.35), 1.3, Vector2(0, 1)))
		"attic":
			recs.append(prop("props/mirror", Vector3(len * 0.5 + 0.5, 0, 0.2), 1.5, Vector2(0, 1), Vector2(1.1, 0.1), -10.0))


## Sets out in the room: a composed group around the origin, front +z.
## (the pieces after the first are optional: procgen.gd leaves out the ones that don't fit, rugs first)
func _make_set(name: String, col: Color) -> Dictionary:
	_sg = 0
	var out := _make_set_in(name, col)
	if not out.is_empty():
		out["units"] = 10
	return out


var _sg := 0   # the optional group the set's next pieces belong to (0 = the core)


func _make_set_in(name: String, col: Color) -> Dictionary:
	var recs: Array = []
	var pieces: Array = []
	match name:
		"vehicle":
			var vs: Array = []
			for v in VEHICLES:
				if not item(v).is_empty():
					vs.append(v)
			if _veh() >= 1 or vs.is_empty():
				return {}
			var v: String = vs[rng.i(0, vs.size() - 1)]
			if not _add(recs, pieces, col, v, Vector2.ZERO, Vector2(0, 1)):
				return {}
			var vr: Rect2 = pieces[0].rect
			recs.append(prop("car/debris-tire", Vector3(vr.end.x + 0.45, 0, vr.position.y + 0.6), 0.6, Vector2(1, 0), Vector2.ZERO, 70.0))
			recs.append(prop("props/traffic-cone", Vector3(vr.position.x - 0.4, 0, vr.end.y - 0.3), 0.6, Vector2(0, 1)))
			pieces.append({"rect": Rect2(vr.position - Vector2(0.7, 0.0), vr.size + Vector2(1.5, 0.0)), "top": 0.0})
		"kart":
			if not _add(recs, pieces, col, "tractor", Vector2.ZERO, Vector2(0, 1)):
				return {}
		"island":
			var it := item("island")
			if it.is_empty():
				return {}
			var n := rng.i(2, 3)
			var h := snappedf(rng.f(float(it.h[0]), float(it.h[1])), 0.05)
			_add(recs, pieces, col, "island", Vector2.ZERO, Vector2(0, 1), n, true, h)
			var fp := foot(it, h, n, true)
			for i in n:
				var x := -fp.x * 0.5 + (i + 0.5) * fp.x / n
				recs.append(prop("furniture/stoolBar", Vector3(x, 0, fp.y * 0.5 + 0.35), 0.75, Vector2(0, -1)))
			pieces.append({"rect": Rect2(-fp.x * 0.5, -fp.y * 0.5, fp.x, fp.y + 0.7), "top": 0.0})
		"dining":
			var id: String = "table" if rng.chance(0.6) else "tablesq"
			if not _add(recs, pieces, col, id, Vector2.ZERO, Vector2(0, 1)):
				if not _add(recs, pieces, col, "tableround", Vector2.ZERO, Vector2(0, 1)):
					return {}
			var tr: Rect2 = pieces[0].rect
			var chair: String = ["kaykit_kitchen/chair_A", "kaykit_kitchen/chair_B"][rng.i(0, 1)]
			var nx := maxi(1, int(tr.size.x / 0.75))
			for i in nx:
				var x := tr.position.x + (i + 0.5) * tr.size.x / nx
				recs.append(prop(chair, Vector3(x, 0, tr.position.y - 0.3), 0.95, Vector2(0, 1)))
				recs.append(prop(chair, Vector3(x, 0, tr.end.y + 0.3), 0.95, Vector2(0, -1)))
			_rug(recs, pieces, Vector2.ZERO, tr.size + Vector2(1.6, 1.8), ["kaykit_furniture/rug_rectangle_A", "kaykit_furniture/rug_rectangle_B"][rng.i(0, 1)])
		"bed":
			# a bed with its head on the wall (z = 0), a nightstand beside it, a rug at its side
			var it := item("bed")
			if it.is_empty() or _fresh(it) == "":
				return {}
			var h := snappedf(rng.f(float(it.h[0]), float(it.h[1])), 0.05)
			var fp := foot(it, h, 1, false)
			_add(recs, pieces, col, "bed", Vector2(0, fp.y * 0.5 + WALL_GAP), Vector2(0, 1), 1, false, h)
			recs.append(prop("house/NightStand_1", Vector3(fp.x * 0.5 + 0.4, 0, 0.35), 0.6, Vector2(0, 1)))
			recs.append(prop("kaykit_furniture/pillow_A", Vector3(0, h, 0.35), 0.18, Vector2(0, 1), Vector2(0.55, 0.4)))
			_rug(recs, pieces, Vector2(-fp.x * 0.5 - 0.7, fp.y * 0.5 + 0.2), Vector2(1.2, 1.8), "kaykit_furniture/rug_oval_A")
			pieces.append({"rect": Rect2(fp.x * 0.5, 0, 0.8, 0.7), "top": 0.0})
			return {"recs": recs, "pieces": pieces, "wall": true}
		"play":
			var it := item("playtable")
			if it.is_empty():
				return {}
			_add(recs, pieces, col, "playtable", Vector2.ZERO, Vector2(0, 1))
			_sg = 1
			_add(recs, pieces, col, "blocks2", Vector2(1.6, 0.4), Vector2(0, 1))
			_sg = 2
			if rng.chance(0.6):
				_add(recs, pieces, col, "blocks3", Vector2(-1.6, -0.2), Vector2(1, 0))
			recs.append(prop("lunch/toy-tank", Vector3(0.3, 0, 1.2), 0.45, Vector2(0, 1), Vector2.ZERO, 30.0))
			recs.append(prop("kaykit_furniture/pillow_B", Vector3(-0.2, 0, -0.9), 0.2, Vector2(0, 1)))
			_rug(recs, pieces, Vector2.ZERO, Vector2(3.0, 2.6), ["kaykit_furniture/rug_oval_A", "kaykit_furniture/rug_rectangle_stripes_A", "furniture/rugRound"][rng.i(0, 2)])
		"fold":
			if not _add(recs, pieces, col, "foldtable", Vector2.ZERO, Vector2(0, 1)):
				return {}
			var tr2: Rect2 = pieces[0].rect
			recs.append(prop("kaykit_proto/Box_C", Vector3(tr2.position.x + 0.4, float(pieces[0].top), 0), 0.25, Vector2(0, 1)))
			recs.append(prop("props/towel", Vector3(0.3, float(pieces[0].top), 0.1), 0.08, Vector2(0, 1), Vector2(0.5, 0.5), 20.0))
			_sg = 1
			_add(recs, pieces, col, "hamper", Vector2(tr2.end.x + 0.5, 0.3), Vector2(0, 1))
			recs.append(prop("props/bucket", Vector3(tr2.position.x - 0.4, 0, 0.4), 0.45, Vector2(0, 1)))
		"lounge":
			# the TV wall at z = 0 (a TV unit and the TV), the sofa facing it 3 m out, a coffee table between, an
			# armchair at the side, all on a rug
			if not _add(recs, pieces, col, "tvunit", Vector2(0, 0.3 + WALL_GAP), Vector2(0, 1)):
				return {}
			var tv: Rect2 = pieces[0].rect
			recs.append(prop("furniture/televisionModern", Vector3(0, float(pieces[0].top), tv.get_center().y), 0.75, Vector2(0, 1)))
			if not _add(recs, pieces, col, "sofa", Vector2(0, 2.9), Vector2(0, -1)):
				if not _add(recs, pieces, col, "loveseat", Vector2(0, 2.9), Vector2(0, -1)):
					return {}
			var sr: Rect2 = pieces[pieces.size() - 1].rect
			_sg = 1
			_add(recs, pieces, col, "coffee", Vector2(0, (tv.end.y + sr.position.y) * 0.5 + 0.2), Vector2(0, 1))
			_sg = 2
			_add(recs, pieces, col, "armchair", Vector2(sr.end.x + 0.9, (tv.end.y + sr.position.y) * 0.5 + 0.3), Vector2(-1, 0))
			recs.append(prop(["house/Light_Floor2", "furniture/lampRoundFloor", "house/Light_Stand1"][rng.i(0, 2)], Vector3(sr.position.x - 0.45, 0, sr.get_center().y), 1.6, Vector2(0, -1)))
			_rug(recs, pieces, Vector2(0, (tv.end.y + sr.end.y) * 0.5), Vector2(sr.size.x + 1.8, sr.end.y - tv.end.y + 0.4), ["house/Carpet_1", "house/Carpet_2", "kaykit_furniture/rug_rectangle_stripes_B"][rng.i(0, 2)])
			return {"recs": recs, "pieces": pieces, "wall": true}
		"reading":
			var id2: String = "readtable" if not item("readtable").is_empty() else "armchair"
			if id2 == "readtable":
				if not _add(recs, pieces, col, "readtable" if rng.chance(0.6) else "table", Vector2.ZERO, Vector2(1, 0)):
					return {}
				var rr: Rect2 = pieces[0].rect
				var ny := maxi(1, int(rr.size.y / 0.9))
				for i in ny:
					var z := rr.position.y + (i + 0.5) * rr.size.y / ny
					recs.append(prop("kaykit_dungeon/chair", Vector3(rr.position.x - 0.35, 0, z), 1.0, Vector2(1, 0)))
					recs.append(prop("kaykit_dungeon/chair", Vector3(rr.end.x + 0.35, 0, z), 1.0, Vector2(-1, 0)))
				recs.append(prop("kaykit_furniture/book_set", Vector3(rr.get_center().x, float(pieces[0].top), rr.get_center().y), 0.25, Vector2(1, 0)))
				recs.append(prop("props/globe", Vector3(rr.end.x + 1.2, 0, rr.end.y), 1.0, Vector2(-1, 0)))
				_rug(recs, pieces, rr.get_center(), rr.size + Vector2(2.2, 1.6), ["house/Carpet_2", "kaykit_furniture/rug_rectangle_B"][rng.i(0, 1)])
			else:
				if not _add(recs, pieces, col, "armchair", Vector2(-0.8, 0), Vector2(1, 0)):
					return {}
				_sg = 1
				_add(recs, pieces, col, "armchair", Vector2(0.8, 0), Vector2(-1, 0))
				recs.append(prop("furniture/sideTable", Vector3(0, 0, -0.6), 0.5, Vector2(0, 1), Vector2(0.6, 0.45)))
				recs.append(prop("house/Light_Floor2", Vector3(0, 0, 0.9), 1.6, Vector2(0, 1)))
				_rug(recs, pieces, Vector2.ZERO, Vector2(3.4, 2.4), "house/Carpet_Round")
		"stacks":
			# free-standing double-sided bookcases in a row (a library's stacks)
			var it3 := item("bookcase")
			if it3.is_empty():
				return {}
			var h3 := snappedf(rng.f(1.9, 2.4), 0.05)
			var n3 := rng.i(2, 3)
			_add(recs, pieces, col, "bookcase", Vector2.ZERO, Vector2(0, 1), n3, true, h3)
		"sheets":
			# old furniture under dust sheets round a dress form
			if not _add(recs, pieces, col, "sofa", Vector2(0, 0), Vector2(0, 1)):
				return {}
			_sg = 1
			_add(recs, pieces, col, "chair", Vector2(1.9, 0.5), Vector2(-1, 0))
			recs.append(prop("props/mannequin", Vector3(-1.6, 0, 0.3), 1.7, Vector2(0, 1), Vector2.ZERO, 25.0))
			recs.append(prop("props/rocking-chair", Vector3(0.4, 0, 1.5), 1.0, Vector2(0, -1), Vector2.ZERO, -20.0))
			recs.append(prop("kaykit_dungeon/trunk_small_B", Vector3(-0.6, 0, 1.3), 0.45, Vector2(0, 1), Vector2.ZERO, 15.0))
	if recs.is_empty():
		return {}
	return {"recs": recs, "pieces": pieces}



func _add(recs: Array, pieces: Array, col: Color, id: String, c: Vector2, f: Vector2, n := 1, pair := false, h := -1.0) -> bool:
	var it := item(id)
	if it.is_empty() or cap_left(it) < n * (2 if pair else 1):
		return false
	var hh := h if h > 0.0 else snappedf(rng.f(float(it.h[0]), float(it.h[1])), 0.05)
	hh = clampf(hh, float(it.h[0]), float(it.h[1]))
	var fp := foot(it, hh, n, pair)
	var r := emit(it, hh, n, pair, c, f, col)
	r["_g"] = _sg
	recs.append(r)
	pieces.append({"rect": rect_of(c, f, fp), "top": hh, "g": _sg})
	return true


static func _rug(recs: Array, pieces: Array, c: Vector2, s: Vector2, m: String) -> void:
	recs.append({"f": "prop", "m": "rug:" + m, "x": c.x, "z": c.y, "y": 0.0, "w": s.x, "h": 0.02, "d": s.y, "yaw": 0.0, "_g": 9})
	pieces.append({"rect": Rect2(c - s * 0.5, s), "top": 0.0, "g": 9})

## A group laid out in real metres made f times bigger (about the origin: every position and size), and the
## small things in it that are now big enough to stand on made solid (a chair, a microwave, a bucket: a box
## collider over the model, which is still drawn at its size); rugs, the pegboard and lamps hung out of reach stay
## dressing.
func _scale_lay(lay: Dictionary, f: float) -> void:
	for r in lay.recs:
		for key in ["x", "z", "w", "d", "y", "h", "top", "y0"]:
			if r.has(key):
				r[key] = snappedf(float(r[key]) * f, 0.001)
		if r.has("parts"):
			for q in r.parts:
				for key in ["x", "z", "y", "w", "h", "d"]:
					q[key] = snappedf(float(q[key]) * f, 0.001)
	for pc in lay.pieces:
		var rr: Rect2 = pc.rect
		pc.rect = Rect2(rr.position * f, rr.size * f)
		pc.top = float(pc.top) * f
	if lay.has("len"):
		lay.len = float(lay.len) * f
	var out: Array = []
	for r in lay.recs:
		var m := str(r.get("m", ""))
		if str(r.f) == "prop" and float(r.h) >= SOLID_PROP and not m.begins_with("rug:") and not m.begins_with("hang:") and m != "pegboard":
			var yaw := float(r.yaw)
			var side := absf(sin(deg_to_rad(yaw)))
			var cs := absf(cos(deg_to_rad(yaw)))
			var ex := Vector2(float(r.w) * cs + float(r.d) * side, float(r.w) * side + float(r.d) * cs) * 0.9
			var b := {"f": "blk", "x": r.x, "z": r.z, "w": snappedf(ex.x, 0.001), "d": snappedf(ex.y, 0.001), "top": snappedf(float(r.y) + float(r.h), 0.001),
				"y0": r.y, "col": Color(0.6, 0.5, 0.4), "fur": "prop", "parts": [{"m": m, "x": r.x, "z": r.z, "y": r.y, "w": r.w, "h": r.h, "d": r.d, "yaw": yaw}]}
			if r.has("_g"):
				b["_g"] = r._g
			out.append(b)
			lay.pieces.append({"rect": Rect2(Vector2(float(r.x), float(r.z)) - ex * 0.5, ex), "top": float(b.top), "g": int(r.get("_g", 0)), "prop": true})
		else:
			out.append(r)
	lay.recs = out


## Dressing this tall or more (in the room) is solid.
const SOLID_PROP := 0.5


static func _shift(r: Dictionary, d: Vector2) -> void:
	r.x = snappedf(float(r.x) + d.x, 0.001)
	r.z = snappedf(float(r.z) + d.y, 0.001)
	if r.has("parts"):
		for p in r.parts:
			p.x = snappedf(float(p.x) + d.x, 0.001)
			p.z = snappedf(float(p.z) + d.y, 0.001)


## A laid-out group turned to face f (its +z goes to f) and moved to c.
static func place(lay: Dictionary, c: Vector2, f: Vector2) -> Dictionary:
	var rot := func(p: Vector2) -> Vector2:   # +z -> f
		return Vector2(p.y * f.x + p.x * f.y, p.y * f.y - p.x * f.x)
	var recs: Array = []
	for r0 in lay.recs:
		var r: Dictionary = (r0 as Dictionary).duplicate(true)
		var p := rot.call(Vector2(float(r.x), float(r.z))) as Vector2 + c
		var ext := Vector2(float(r.w), float(r.d))
		if absf(f.x) > 0.5:
			ext = Vector2(ext.y, ext.x)
		if str(r.f) == "blk":
			r.w = snappedf(ext.x, 0.001)
			r.d = snappedf(ext.y, 0.001)
		r.x = snappedf(p.x, 0.001)
		r.z = snappedf(p.y, 0.001)
		var turn := yaw_of(f)
		if str(r.f) == "prop":
			r.yaw = snappedf(float(r.yaw) + turn, 0.01)
		if r.has("parts"):
			for q in r.parts:
				var pp := rot.call(Vector2(float(q.x), float(q.z))) as Vector2 + c
				q.x = snappedf(pp.x, 0.001)
				q.z = snappedf(pp.y, 0.001)
				q.yaw = snappedf(float(q.yaw) + turn, 0.01)
		recs.append(r)
	var pieces: Array = []
	for pc in lay.pieces:
		var rr: Rect2 = pc.rect
		var a := rot.call(rr.position) as Vector2
		var b := rot.call(rr.end) as Vector2
		var lo := Vector2(minf(a.x, b.x), minf(a.y, b.y)) + c
		var hi := Vector2(maxf(a.x, b.x), maxf(a.y, b.y)) + c
		pieces.append({"rect": Rect2(lo, hi - lo), "top": pc.top, "g": int(pc.get("g", 0))})
	return {"recs": recs, "pieces": pieces}


# ------------------------------------------------------------------ things on the walls and hung from the ceiling

## A way's perch higher up that isn't furniture: something fixed to a wall (a wall cabinet, a shelf) or hung from
## the ceiling (a pendant lamp, a chandelier, the pot rack, a drying rack), at its real size times K (the same
## scale on every axis; PIECE_VAR either way). No decks on chains: a perch in mid-air is only ever a thing that
## really hangs in that room, and one that doesn't fit moves to the wall. Per room: [id, "hang" / "wall", models,
## real width, real depth, real collider thickness (its top), real look height (a lamp hangs below its top), cord
## ("cord" / "chain" / "" none), roles it can play: "any" (a perch), "land" (a small landing past a long jump),
## "run" (a runway for a long jump: 3.2 m+ long), "square" (a runway between two long jumps: 3.2 m+ both ways),
## "rim" (the perch under a hatch: 1.6 m+ both ways; on a wall 2 m+ deep, the hatch must clear the wall)].
const UPPER := [
	[   # garage
		["striplight", "hang", ["furniture/lampSquareCeiling"], 1.3, 0.3, 0.12, 0.2, "chain", ["run", "any"]],
		["shade", "hang", ["house/Light_Ceiling1", "house/Light_Ceiling2", "house/Light_Ceiling3", "house/Light_Ceiling4", "house/Light_Ceiling5", "house/Light_Ceiling6", "house/Light_CeilingSingle", "kaykit_halloween/lantern_hanging"], 0.38, 0.38, 0.12, 0.45, "cord", ["land", "any"]],
		["shelf", "wall", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.0, 0.32, 0.1, 0.25, "", ["run", "any"]],
		["loft", "wall", ["kaykit_dungeon/floor_wood_large"], 1.0, 0.66, 0.1, 0.1, "", ["rim", "any"]],
	],
	[   # kitchen
		["pendant", "hang", ["house/Light_Ceiling1", "house/Light_Ceiling2", "house/Light_Ceiling3", "house/Light_Ceiling4", "house/Light_Ceiling5", "house/Light_Ceiling6", "house/Light_CeilingSingle", "kaykit_halloween/lantern_hanging"], 0.42, 0.42, 0.12, 0.45, "cord", ["land", "any"]],
		["potrack", "hang", ["kaykit_kitchen/towelrail"], 1.3, 0.45, 0.1, 0.12, "chain", ["run", "any"]],
		["potrack_sq", "hang", ["kaykit_kitchen/towelrail"], 1.32, 1.32, 0.1, 0.1, "chain", ["square", "rim"]],
		["upper", "wall", ["furniture/kitchenCabinetUpper", "furniture/kitchenCabinetUpperDouble", "kaykit_kitchen/kitchencabinet"], 0.8, 0.36, 0.7, 0.7, "", ["run", "any"]],
		["shelf", "wall", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.0, 0.28, 0.1, 0.2, "", ["run", "any"]],
	],
	[   # kids' room
		["paperlamp", "hang", ["house/Light_Ceiling1", "house/Light_Ceiling2", "house/Light_Ceiling3", "house/Light_Ceiling4", "house/Light_Ceiling5", "house/Light_Ceiling6", "house/Light_CeilingSingle", "kaykit_halloween/lantern_hanging"], 0.5, 0.5, 0.15, 0.5, "cord", ["land", "any", "rim"]],
		["bigpaperlamp", "hang", ["house/Light_Ceiling4"], 1.32, 1.32, 0.2, 0.9, "cord", ["square", "rim"]],
		["shelf", "wall", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.0, 0.28, 0.1, 0.2, "", ["run", "any"]],
		["wallcube", "wall", ["kaykit_furniture/cabinet_small"], 0.45, 0.45, 0.45, 0.45, "", ["any"]],
		["ropeshelf", "hang", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.3, 0.3, 0.08, 0.2, "cord", ["run", "any"]],
	],
	[   # laundry
		["airer", "hang", ["kaykit_kitchen/towelrail"], 1.3, 0.42, 0.08, 0.16, "cord", ["run", "any"]],
		["airer_sq", "hang", ["kaykit_kitchen/towelrail"], 1.32, 1.32, 0.08, 0.08, "cord", ["square", "rim"]],
		["bulb", "hang", ["house/Light_Ceiling1", "house/Light_Ceiling2", "house/Light_Ceiling3", "house/Light_Ceiling4", "house/Light_Ceiling5", "house/Light_Ceiling6", "house/Light_CeilingSingle", "kaykit_halloween/lantern_hanging"], 0.4, 0.4, 0.12, 0.45, "cord", ["land", "any"]],
		["striplight", "hang", ["furniture/lampSquareCeiling"], 1.3, 0.3, 0.12, 0.2, "chain", ["run"]],
		["upper", "wall", ["furniture/kitchenCabinetUpper", "kaykit_kitchen/kitchencabinet"], 0.8, 0.36, 0.7, 0.7, "", ["run", "any"]],
		["shelf", "wall", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.0, 0.28, 0.1, 0.2, "", ["run", "any"]],
	],
	[   # living room
		["chandelier", "hang", ["house/Light_Chandelier"], 0.8, 0.8, 0.12, 0.55, "chain", ["any", "rim"]],
		["bigchandelier", "hang", ["house/Light_Chandelier"], 1.32, 1.32, 0.15, 0.65, "chain", ["square", "rim"]],
		["pendant", "hang", ["house/Light_Ceiling1", "house/Light_Ceiling2", "house/Light_Ceiling3", "house/Light_Ceiling4", "house/Light_Ceiling5", "house/Light_Ceiling6", "house/Light_CeilingSingle", "kaykit_halloween/lantern_hanging"], 0.45, 0.45, 0.1, 0.15, "cord", ["land", "any"]],
		["ropeshelf", "hang", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.3, 0.3, 0.08, 0.2, "cord", ["run", "any"]],
		["shelf", "wall", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.0, 0.28, 0.1, 0.2, "", ["run", "any"]],
	],
	[   # library
		["chandelier", "hang", ["house/Light_Chandelier"], 0.8, 0.8, 0.12, 0.55, "chain", ["any", "rim"]],
		["bigchandelier", "hang", ["house/Light_Chandelier"], 1.32, 1.32, 0.15, 0.65, "chain", ["square", "rim"]],
		["lantern", "hang", ["house/Light_Ceiling1", "house/Light_Ceiling2", "house/Light_Ceiling3", "house/Light_Ceiling4", "house/Light_Ceiling5", "house/Light_Ceiling6", "house/Light_CeilingSingle", "kaykit_halloween/lantern_hanging"], 0.32, 0.32, 0.12, 0.6, "chain", ["land", "any"]],
		["ropeshelf", "hang", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.3, 0.32, 0.08, 0.25, "chain", ["run", "any"]],
		["shelf", "wall", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.0, 0.32, 0.1, 0.25, "", ["run", "any"]],
	],
	[   # attic
		["lantern", "hang", ["house/Light_Ceiling1", "house/Light_Ceiling2", "house/Light_Ceiling3", "house/Light_Ceiling4", "house/Light_Ceiling5", "house/Light_Ceiling6", "house/Light_CeilingSingle", "kaykit_halloween/lantern_hanging"], 0.32, 0.32, 0.12, 0.6, "cord", ["land", "any"]],
		["wheel", "hang", ["house/Light_Chandelier"], 1.32, 1.32, 0.15, 0.6, "chain", ["square", "rim", "any"]],
		["ropeshelf", "hang", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.3, 0.3, 0.08, 0.2, "cord", ["run", "any"]],
		["shelf", "wall", ["kaykit_dungeon/shelf_large", "kaykit_furniture/shelf_A_big", "kaykit_furniture/shelf_B_large", "kaykit_kitchen/shelf_papertowel", "kaykit_furniture/shelf_A_small"], 1.0, 0.32, 0.1, 0.25, "", ["run", "any"]],
	],
]


## A thing for a perch playing `role` ("any", "land", "run", "square", "rim"), hung (wall false) or on a wall:
## {"o": entry, "w": width along its front, "d": depth, "t": collider thickness, "lh": look height, "n": units side
## by side (a run of wall cabinets)} in the room's metres, or {} when the room has none for it.
func upper_pick(role: String, wall: bool) -> Dictionary:
	var opts: Array = []
	for o in UPPER[th]:
		if (str(o[1]) == "wall") != wall or not (o[8] as Array).has(role):
			continue
		var free_m := false
		for m in o[2]:
			free_m = free_m or int(uses.get(m, 0)) < MAX_USE
		if not free_m and role in ["any", "land", "run"]:
			continue   # (every model of it used MAX_USE times on this floor already)
		opts.append(o)
	if opts.is_empty():
		return {}
	var o: Array = opts[rng.i(0, opts.size() - 1)]
	var rw := float(o[3])
	var rd := float(o[4])
	var s := K * (1.0 + rng.f(-PIECE_VAR, PIECE_VAR))
	var n := 1
	match role:
		"run":
			if not wall:
				s = maxf(s, 3.25 / rw)   # (a hung thing: one, a little bigger; a wall: a row of cabinets)
			while rw * s * n < 3.2 and n < 3:
				n += 1
			if rw * s * n < 3.2:
				s = 3.25 / (rw * n)
		"square":
			s = maxf(s, 3.25 / minf(rw, rd))
		"rim":
			if wall:
				s = maxf(s, 2.08 / rd)
			else:
				s = maxf(s, 1.65 / minf(rw, rd))
	if s > K * (1.0 + 2.0 * PIECE_VAR) or s < K * (1.0 - 2.0 * PIECE_VAR):
		return {}   # (it would have to be far bigger or smaller than its scale)
	var w := maxf(rw * s * n, 0.9)
	var d := maxf(rd * s, 0.9)
	return {"o": o, "w": snappedf(w, 0.05), "d": snappedf(d, 0.05), "t": maxf(float(o[5]) * s, 0.3), "lh": float(o[6]) * s, "n": n, "s": s}


## The records of one such thing centred on c, its top at `top`, facing f (the room side of its wall, or for a
## hung one the way its long side runs across: f is then the direction of its depth): a collider over it (a
## wall cabinet is solid down to its bottom; a hung thing is a slab its own thickness), its model(s), the cord or
## chain up to the ceiling, the pans under the pot rack, the washing on the airer.
func emit_upper(sel: Dictionary, c: Vector2, top: float, f: Vector2, col: Color) -> Array:
	var o: Array = sel.o
	var w := float(sel.w)
	var d := float(sel.d)
	var n := int(sel.n)
	var t := float(sel.t)
	var lh := float(sel.lh)
	var s := Vector2(d, w) if absf(f.x) > 0.5 else Vector2(w, d)
	var along := Vector2(-f.y, f.x)
	var parts: Array = []
	var models: Array = o[2]
	for i in n:
		var p := c + along * ((i + 0.5) * w / n - w * 0.5)
		var m: String = models[rng.i(0, models.size() - 1)]
		for mm in rng.shuffled(models):
			if int(uses.get(mm, 0)) < int(uses.get(m, 0)):
				m = mm
		uses[m] = int(uses.get(m, 0)) + 1
		parts.append({"m": m, "x": snappedf(p.x, 0.001), "z": snappedf(p.y, 0.001), "y": snappedf(top - lh, 0.001), "w": snappedf(w / n, 0.001),
			"h": snappedf(lh, 0.001), "d": snappedf(d, 0.001), "yaw": yaw_of(f), "fit": "stretch" if str(o[0]) in STRETCH_OK else "uniform"})
	var out: Array = [{"f": "blk", "x": snappedf(c.x, 0.001), "z": snappedf(c.y, 0.001), "w": snappedf(s.x, 0.001), "d": snappedf(s.y, 0.001),
		"top": top, "y0": snappedf(top - t, 0.001), "col": col, "fur": str(o[0]), "parts": parts, "hung": str(o[1]) == "hang"}]
	var ch := 8.7 - top
	match str(o[7]):
		"cord":
			out.append({"f": "prop", "m": "cord", "x": c.x, "z": c.y, "y": top, "w": 0.06, "h": ch, "d": 0.06, "yaw": 0.0})
		"chain":
			for e in ([-0.4, 0.4] if w > 1.6 else [0.0]):
				var q: Vector2 = c + along * w * float(e)
				out.append({"f": "prop", "m": "chain", "x": q.x, "z": q.y, "y": top, "w": 0.08, "h": ch, "d": 0.08, "yaw": 0.0})
	match str(o[0]):
		"potrack", "potrack_sq":
			var np := maxi(2, int(w / 1.3))
			for i in np:
				var q := c + along * ((i + 0.5) * w / np - w * 0.5)
				var pm: String = ["kaykit_kitchen/pot_A", "kaykit_kitchen/pan_A", "kaykit_kitchen/pot_B", "kaykit_kitchen/pan_B"][rng.i(0, 3)]
				out.append({"f": "prop", "m": pm, "x": q.x, "z": q.y, "y": top - t - 1.3, "w": 1.0, "h": 0.9, "d": 1.0, "yaw": rng.f(0, 360)})
				out.append({"f": "prop", "m": "cord", "x": q.x, "z": q.y, "y": top - t - 0.4, "w": 0.04, "h": 0.4, "d": 0.04, "yaw": 0.0})
		"airer", "airer_sq":
			var nt := maxi(2, int(w / 1.4))
			for i in nt:
				var q := c + along * ((i + 0.5) * w / nt - w * 0.5)
				out.append({"f": "prop", "m": ["props/towel", "house/Bathroom_Towel"][rng.i(0, 1)], "x": q.x, "z": q.y, "y": top - t - 2.2, "w": 1.2,
					"h": 2.2, "d": 0.15, "yaw": yaw_of(f)})
	return out


## Flat things whose model may be fitted to their slab (a plank, a rack): the rest keep their proportions.
const STRETCH_OK := ["loft", "potrack_sq", "airer_sq", "striplight"]


# ------------------------------------------------------------------ piles (the small things, stacked)

## Small real things piled up: at the room's scale a pile is a step of any height up to STACK_MAX (one more
## or one fewer in it, each a little bigger or smaller), the size a tiny person climbs: tyres and boxes in the
## garage, crates in the kitchen, toy bricks and floor cushions in the kids' room, books... Per room: [id, models,
## real height of one, [width, depth] per metre of that height (the model's own proportions)].
const STACKS := [
	[["tires", ["props/tires"], 0.3, [1.614, 1.051]], ["boxes", ["kaykit_proto/Box_C"], 0.3, [1.99, 1.508]]],
	[["crates", ["kaykit_kitchen/crate"], 0.25, [2.5, 2.5]], ["boxes", ["kaykit_proto/Box_A"], 0.35, [0.896, 0.91]]],
	[["bricks", ["bricks/round-lq-brick-2x4"], 0.25, [2.789, 1.386]], ["cushions", ["kaykit_furniture/pillow_A", "kaykit_furniture/pillow_B"], 0.15, [3.25, 2.5]]],
	[["boxes", ["kaykit_proto/Box_C"], 0.3, [1.99, 1.508]], ["crates", ["kaykit_kitchen/crate"], 0.25, [2.5, 2.5]]],
	[["cushions", ["kaykit_furniture/pillow_A", "kaykit_furniture/pillow_B"], 0.15, [3.25, 2.5]], ["books", ["furniture/books"], 0.3, [1.448, 0.909]]],
	[["books", ["furniture/books"], 0.3, [1.448, 0.909]], ["boxes", ["kaykit_proto/Box_A"], 0.35, [0.896, 0.91]]],
	[["boxes", ["kaykit_dungeon/box_large"], 0.45, [1.0, 1.0]], ["trunks", ["kaykit_dungeon/trunk_small_A", "kaykit_dungeon/trunk_small_B"], 0.4, [1.395, 1.205]]],
]
const STACK_MAX := 3.6
## The most of each in one pile (a pile of cushions stays a pile of cushions).
const STACK_N := {"tires": 6, "boxes": 4, "crates": 5, "bricks": 5, "cushions": 5, "books": 4, "trunks": 3}


## A pile for a perch `top` high: an item (the same shape as the catalogue's, "stack" units of it) or {}.
func stack_item(st: Array, top: float) -> Dictionary:
	var u := float(st[2]) * K
	var n := maxi(1, int(round(top / u)))
	var most := int(STACK_N.get(str(st[0]), 4))
	for tries in 3:
		var s := top / (n * u)
		if absf(s - 1.0) <= 0.16 and n <= most:
			var r: Array = st[3]
			return {"id": "pile_" + str(st[0]), "v": st[1], "h": [top / K / 1.1, top / K / 0.9], "r": [float(r[0]) / n, float(r[1]) / n],
				"wall": 1, "n": 1, "pair": false, "perch": true, "tint": null, "stack": n}
		n += 1 if s > 1.0 else -1
		if n < 1:
			return {}
	return {}


## Piles that make a perch with its top in [lo, hi] (at most STACK_MAX): [{"it", "h"}].
func piles(lo: float, hi: float) -> Array:
	var out: Array = []
	if lo > STACK_MAX:
		return out
	for st in STACKS[th]:
		var top := snappedf(rng.f(lo, minf(hi, STACK_MAX)), 0.05)
		var it := stack_item(st, top)
		if not it.is_empty() and float(it.r[1]) * top >= PERCH_DEPTH and _fresh(it) != "":
			out.append({"it": it, "h": top})
	return out
