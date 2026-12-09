extends RefCounted
## Golden cases: scripts/procgen/reach.gd (C#: port/core/Procgen/Reach*.cs, tests: port/tests/Procgen/ReachLimitsTests.cs
## (card L1-18a: lines 1-260) and ReachGraphTests.cs (card L1-18b: lines 262-590)), and the player.gd parkour
## constants reach reads (C#: port/core/Feel/PlayerConsts.cs, tests: port/tests/Feel/PlayerConstsTests.cs).
## Rect2 is written [px, pz, sx, sz], Vector3 [x, y, z].

# reach.gd preloads player.gd, which names the Net / Boot autoloads; autoloads do not exist under --script, so
# player.gd cannot compile here. reach.gd only reads seven constants from it: this export loads the REAL reach.gd
# source with that one preload line swapped for an inner class holding those constants, copied from player.gd's own
# `const PK_... := <number>` lines (fails loudly if any line is missing or changed shape).
const SRC := "scripts/procgen/reach.gd"
const SRC_PATH := "res://scripts/procgen/reach.gd"
const PK_NAMES := ["PK_APEX_V", "PK_G_APEX", "PK_G_FALL", "PK_G_UP", "PK_JUMP", "PK_JUMP_CUT", "PK_JUMP_RUN"]
const PRELOAD_LINE := 'const Player = preload("res://scripts/entities/player.gd")'
var Reach
var pk := {}   # name -> value (float), from player.gd


func _load_reach() -> bool:
	var re := RegEx.new()
	re.compile("(?m)^const (PK_[A-Z_]+) := ([-0-9.]+)")
	for m in re.search_all(FileAccess.get_file_as_string("res://scripts/entities/player.gd")):
		if m.get_string(1) in PK_NAMES:
			pk[m.get_string(1)] = float(m.get_string(2))
	var src := FileAccess.get_file_as_string(SRC_PATH)
	if pk.size() != PK_NAMES.size() or not PRELOAD_LINE in src:
		printerr("port_export reach: player.gd PK_ constants or reach.gd's Player preload changed: fix tools/port_export/reach.gd")
		return false
	var shim := "class Player:\n"
	for nm in PK_NAMES:
		shim += "\tconst %s := %s\n" % [nm, var_to_str(pk[nm])]
	var scr := GDScript.new()
	scr.source_code = src.replace(PRELOAD_LINE, shim)
	if scr.reload() != OK:
		printerr("port_export reach: reach.gd did not compile with the Player shim")
		return false
	Reach = scr
	return true


static func _r(r: Rect2) -> Array:
	return [r.position.x, r.position.y, r.size.x, r.size.y]


static func _rr(a: Array) -> Rect2:
	return Rect2(a[0], a[1], a[2], a[3])


## A limits Dictionary as JSON: every key as is, keys sorted by the writer.
static func _lim(L: Dictionary) -> Dictionary:
	return L.duplicate(true)


func run(w) -> void:
	if not _load_reach():
		return
	_consts(w)
	_limits(w)
	_graphs(w)


func _consts(w) -> void:
	w.write_case("player_consts", "scripts/entities/player.gd", [{"id": "pk", "in": {}, "out": pk}])


func _limits(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1818
	var items: Array

	# the tables: safe / route / best / designed / theory / gravity / MEASURED / constants
	var meas := {}
	for k in Reach.MEASURED:
		var v = Reach.MEASURED[k]
		if v is Dictionary:
			var rows: Array = []
			for dy in v:
				rows.append([dy, v[dy]])
			meas[k] = rows   # [[dy, gap], ...] in the GDScript order
		else:
			meas[k] = v
	items = [{"id": "tables", "in": {}, "out": {"safe": _lim(Reach.safe()), "route": _lim(Reach.route()),
		"best": _lim(Reach.best()), "designed": Reach.designed(), "theory": Reach.theory(), "gravity": Reach.gravity(),
		"measured": meas, "margin": Reach.MARGIN, "feet_to_centre": Reach.FEET_TO_CENTRE, "profile": Reach.PROFILE,
		"hard": Reach.HARD, "t_move": Reach.T_MOVE, "t_read": Reach.T_READ, "t_read_fast": Reach.T_READ_FAST}}]
	w.write_case("tables", SRC, items)

	# _arc(v0)
	items = []
	var v0s: Array = [0.0, 0.5, 0.8, 1.0, 2.0, 4.6, 5.0, 7.0, 7.3, 12.0]
	for k in 40:
		v0s.append(g.randf_range(0.0, 15.0))
	for v0 in v0s:
		items.append({"id": "arc(%s)" % v0, "in": {"v0": v0}, "out": Reach._arc(v0)})
	w.write_case("arc", SRC, items)

	# rect_gap / _contains / runway on rect pairs (apart, touching, overlapping, nested)
	items = []
	var pairs: Array = [[[0, 0, 1, 1], [1, 0, 1, 1]], [[0, 0, 1, 1], [2, 3, 1, 1]], [[0, 0, 4, 4], [1, 1, 1, 1]],
		[[0, 0, 4, 4], [-0.04, -0.04, 4.08, 4.08]], [[0, 0, 4, 4], [-0.06, 0, 4, 4]], [[0, 0, 0, 0], [0, 0, 0, 0]],
		[[-3, -3, 1, 2], [5, -3, 1, 2]], [[0, 0, 2, 1], [0.5, -5, 1, 1]]]
	for k in 300:
		var a := [snappedf(g.randf_range(-8, 8), 0.25), snappedf(g.randf_range(-8, 8), 0.25), snappedf(g.randf_range(0, 6), 0.25), snappedf(g.randf_range(0, 6), 0.25)]
		var b := [snappedf(g.randf_range(-8, 8), 0.25), snappedf(g.randf_range(-8, 8), 0.25), snappedf(g.randf_range(0, 6), 0.25), snappedf(g.randf_range(0, 6), 0.25)]
		if k % 4 == 0:
			a = [g.randf_range(-8, 8), g.randf_range(-8, 8), g.randf_range(0, 6), g.randf_range(0, 6)]
		if k % 9 == 0:   # nested-ish
			b = [a[0] + 0.5, a[1] + 0.25, maxf(a[2] - 0.5, 0.0), maxf(a[3] - 1.0, 0.0)]
		pairs.append([a, b])
	for p in pairs:
		var ra := _rr(p[0])
		var rb := _rr(p[1])
		items.append({"id": "rects %s %s" % [p[0], p[1]], "in": {"a": _r(ra), "b": _r(rb)},
			"out": {"rect_gap": Reach.rect_gap(ra, rb), "contains": Reach._contains(ra, rb), "contains_ba": Reach._contains(rb, ra),
				"runway": Reach.runway(ra)}})
	w.write_case("rects", SRC, items)

	# _lerp_tab(tab, x)
	items = []
	var tabs: Array = [[], [[0.0, 1.0]], [[0.0, 2.75], [1.0, 2.75], [1.82, 1.45]], [[-2.0, 9.7], [-1.0, 8.97], [0.0, 9.32], [3.0, 6.95], [3.46, 1.0]],
		[[0.0, 1.0], [0.0, 5.0], [1.0, 3.0]], [[1.0, 1.0], [1.0005, 2.0]], [[-1.0, 4.43], [0.0, 5.45], [1.0, 4.31], [2.34, 0.6]]]
	for t in tabs:
		var xs: Array = [-10.0, -2.0001, -2.0, -1.0, -0.00005, 0.0, 0.00005, 0.5, 1.0, 1.0001, 1.0002, 1.5, 1.82, 1.8201, 3.0, 3.46, 3.4601, 50.0]
		for k in 30:
			xs.append(g.randf_range(-3.0, 4.0))
		for x in xs:
			items.append({"id": "lerp_tab %s @ %s" % [t, x], "in": {"tab": t, "x": x}, "out": Reach._lerp_tab(t, x)})
	w.write_case("lerp_tab", SRC, items)

	# jump_gap(L, dy, run) / long_gap(L, dy, run) for the three limit sets (L passed as input too)
	items = []
	var sets := {"safe": Reach.safe(), "route": Reach.route(), "best": Reach.best()}
	for nm in ["safe", "route", "best"]:
		var L: Dictionary = sets[nm]
		var dys: Array = [-10.0, -5.0, -3.0, -2.0, -1.5, -0.3, 0.0, 0.3, 0.5, 1.0, 1.5, 1.82, 1.83, 2.5, 3.0, 3.4, 3.46, 3.47, 4.0]
		var runs: Array = [99.0, 0.0, 0.5, 0.69, 0.7, 2.9, 2.95, 3.0, 10.0]
		for dy in dys:
			for run in runs:
				items.append({"id": "%s dy=%s run=%s" % [nm, dy, run], "in": {"limits": nm, "dy": dy, "run": run},
					"out": {"jump_gap": Reach.jump_gap(L, dy, run), "long_gap": Reach.long_gap(L, dy, run),
						"jump_gap_default": Reach.jump_gap(L, dy)}})
		for k in 60:
			var dy := g.randf_range(-6.0, 5.0)
			var run := g.randf_range(0.0, 8.0)
			items.append({"id": "%s #%d" % [nm, k], "in": {"limits": nm, "dy": dy, "run": run},
				"out": {"jump_gap": Reach.jump_gap(L, dy, run), "long_gap": Reach.long_gap(L, dy, run),
					"jump_gap_default": Reach.jump_gap(L, dy)}})
	w.write_case("gaps", SRC, items)

	# move_of(kind, gap, dy, extra)
	items = []
	var kinds := ["step", "drop", "jump", "grab", "off", "hop", "exit", "other", ""]
	var gaps := [-1.0, 0.0, 0.5, 1.0, 1.01, 2.99, 3.0, 3.01, 5.49, 5.5, 7.0]
	var dys2 := [-2.0, 0.0, 0.3, 0.31, 0.45, 0.46, 2.0]
	var extras := [0.0, 0.3, 0.31, 1.0]
	for kd in kinds:
		for gp in gaps:
			for k in 4:
				var dy: float = dys2[(k * 3 + gaps.find(gp)) % dys2.size()]
				var ex: float = extras[k]
				items.append({"id": "move_of(%s,%s,%s,%s)" % [kd, gp, dy, ex], "in": {"kind": kd, "gap": gp, "dy": dy, "extra": ex},
					"out": {"move": Reach.move_of(kd, gp, dy, ex), "move_default": Reach.move_of(kd, gp, dy)}})
	w.write_case("move_of", SRC, items)


# ------------------------------------------------------------------ graphs (card L1-18b)

static func _level(g: RandomNumberGenerator, n: int) -> Dictionary:
	var size := 10.0 + float(n % 3) * 5.0
	var surfaces: Array = [{"r": Rect2(-size, -size, size * 2.0, size * 2.0), "y": 0.0, "y0": -1.0}]
	var ns := g.randi_range(0, 22)
	for k in ns:
		var top := 1.6 + float(k) * 0.55   # a rough staircase of heights, so the floor reaches some of them
		var y := snappedf(g.randf_range(0.0, top), 0.25) if g.randf() < 0.8 else g.randf_range(0.0, top)
		var r := Rect2(snappedf(g.randf_range(-size, size - 1.0), 0.25), snappedf(g.randf_range(-size, size - 1.0), 0.25),
			snappedf(g.randf_range(0.5, 6.0), 0.25), snappedf(g.randf_range(0.5, 6.0), 0.25))
		if k > 0 and g.randf() < 0.3:   # stacked on / next to the previous one (steps, drops, covered surfaces)
			var p: Dictionary = surfaces[surfaces.size() - 1]
			var pr: Rect2 = p.r
			r = Rect2(pr.position.x + snappedf(g.randf_range(-1.0, pr.size.x), 0.25), pr.position.y + snappedf(g.randf_range(-1.0, pr.size.y), 0.25),
				snappedf(g.randf_range(0.5, 4.0), 0.25), snappedf(g.randf_range(0.5, 4.0), 0.25))
			y = float(p.y) + [0.25, 0.5, 1.0, 1.5, -0.5, -1.0, 2.0][g.randi_range(0, 6)]
		surfaces.append({"r": r, "y": y, "y0": y - 0.5})
	var climbs: Array = []
	for k in g.randi_range(0, 6):
		var y0 := snappedf(g.randf_range(0.0, 1.0 + float(ns) * 0.3), 0.5)
		climbs.append({"r": Rect2(snappedf(g.randf_range(-size, size - 1.0), 0.25), snappedf(g.randf_range(-size, size - 1.0), 0.25),
			snappedf(g.randf_range(0.2, 1.5), 0.1), snappedf(g.randf_range(0.2, 1.5), 0.1)), "y0": y0,
			"y1": y0 + snappedf(g.randf_range(0.5, 6.0), 0.25)})
	var goals: Array = []
	for k in g.randi_range(0, 3):
		# over a surface (hatches you pull up into) or a climb, or anywhere
		var gr := Rect2(snappedf(g.randf_range(-size, size - 1.0), 0.25), snappedf(g.randf_range(-size, size - 1.0), 0.25),
			snappedf(g.randf_range(0.8, 2.5), 0.1), snappedf(g.randf_range(0.8, 2.5), 0.1))
		var gy := snappedf(g.randf_range(2.0, 8.0), 0.25)
		var pick := g.randi_range(0, 2)
		if pick == 0 and surfaces.size() > 1:
			var sf: Dictionary = surfaces[g.randi_range(1, surfaces.size() - 1)]
			gr.position = (sf.r as Rect2).position + Vector2(snappedf(g.randf_range(-1.0, 1.0), 0.1), snappedf(g.randf_range(-1.0, 1.0), 0.1))
			gy = float(sf.y) + snappedf(g.randf_range(0.5, 4.0), 0.25)
		elif pick == 1 and not climbs.is_empty():
			var cl: Dictionary = climbs[g.randi_range(0, climbs.size() - 1)]
			gr.position = (cl.r as Rect2).position + Vector2(snappedf(g.randf_range(-1.0, 1.0), 0.1), snappedf(g.randf_range(-1.0, 1.0), 0.1))
			gy = float(cl.y1) + snappedf(g.randf_range(-1.0, 3.5), 0.25)
		goals.append({"r": gr, "y": gy})
	return {"surfaces": surfaces, "climbs": climbs, "goals": goals}


static func _enc_level(lv: Dictionary) -> Dictionary:
	var s: Array = []
	for x in lv.surfaces:
		s.append({"r": _r(x.r), "y": x.y, "y0": x.y0})
	var c: Array = []
	for x in lv.climbs:
		c.append({"r": _r(x.r), "y0": x.y0, "y1": x.y1})
	var gl: Array = []
	for x in lv.goals:
		gl.append({"r": _r(x.r), "y": x.y})
	return {"surfaces": s, "climbs": c, "goals": gl}


static func _enc_graph(gr: Dictionary) -> Dictionary:
	var pos: Array = []
	for p in gr.pos:
		pos.append([p.x, p.y, p.z])
	return {"adj": gr.adj, "lvl": gr.lvl, "lo": gr.lo, "pos": pos, "S": gr.S, "C": gr.C, "G": gr.G}


func _graphs(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1819
	var items: Array = []
	var sets := {"safe": Reach.safe(), "route": Reach.route(), "best": Reach.best()}
	var fast_items: Array = []
	for n in 120:
		var lv := _level(g, n)
		var nm: String = ["safe", "route", "best"][n % 3]
		var L: Dictionary = sets[nm]
		var gr: Dictionary = Reach.build(lv.surfaces, lv.climbs, lv.goals, L)
		var total: int = gr.adj.size()
		var starts: Array = [0] if n % 5 != 4 else [0, g.randi_range(0, total - 1)]
		var min_lvl: float = [-INF, 0.5, 2.0, 4.0][n % 4]
		var res: Dictionary = Reach.search(gr, starts)
		var res_min: Dictionary = Reach.search(gr, starts, min_lvl)
		var res_skip: Dictionary = Reach.search(gr, starts, -INF, Reach.HARD)
		var probe: Array = []
		for k in 4:
			var node := g.randi_range(0, total - 1)
			var kinds: Array = Reach.path_kinds(res, node)
			probe.append({"node": node, "kinds": kinds, "nodes": Reach.path_nodes(res, node), "staircase": Reach.is_staircase(kinds)})
		var link: Array = []
		for u in mini(total, 6):
			for e in gr.adj[u]:
				if link.size() >= 8:
					break
				link.append({"u": u, "e": e, "walk": Reach.link_time(gr, u, e, false), "sprint": Reach.link_time(gr, u, e, true),
					"from": Reach.link_time(gr, u, e, true, Vector3(1.5, 0, -2.5))})
		var mm := func(v):   # -INF is not JSON: written as the string "-inf"
			return "-inf" if is_inf(v) else v
		items.append({"id": "graph#%d %s S=%d C=%d G=%d" % [n, nm, gr.S, gr.C, gr.G],
			"in": {"level": _enc_level(lv), "limits": _lim(L), "starts": starts, "min_lvl": mm.call(min_lvl),
				"probe_nodes": probe.map(func(x): return x.node),
				"links": link.map(func(x): return {"u": x.u, "e": x.e})},
			"out": {"graph": _enc_graph(gr), "search": res, "search_min": res_min, "search_skip_hard": res_skip,
				"hard_count": Reach.hard_count(gr, starts),
				"probe": probe.map(func(x): return {"kinds": x.kinds, "nodes": x.nodes, "staircase": x.staircase}),
				"link_time": link.map(func(x): return [x.walk, x.sprint, x.from])}})
		# fastest(): only levels with a goal; several settings per level
		if gr.G > 0:
			var runs: Array = []
			var settings := [[false, 0, 0, [], -1], [true, 0, 3, [], -1], [false, 1, 3, [], -1], [true, 0, 1, Reach.HARD, -1],
				[true, 0, 5, [], 0], [false, 2, 2, [], -1], [true, 0, 0, ["walk"], gr.G - 1]]
			for st in settings:
				var sp := Vector3(snappedf(g.randf_range(-5, 5), 0.5), 0.0, snappedf(g.randf_range(-5, 5), 0.5))
				var f: Dictionary = Reach.fastest(gr, 0, sp, st[0], st[1], st[2], st[3], st[4])
				runs.append({"in": {"start_pos": [sp.x, sp.y, sp.z], "sprint": st[0], "h_min": st[1], "h_max": st[2], "skip": st[3], "goal": st[4]},
					"out": f})
			fast_items.append({"id": "fastest#%d %s" % [n, nm], "in": {"level": _enc_level(lv), "limits": _lim(L),
				"runs": runs.map(func(x): return x.in)}, "out": {"runs": runs.map(func(x): return x.out)}})
	w.write_case("graphs", SRC, items)
	w.write_case("fastest", SRC, fast_items)

	# is_staircase on hand-made lists
	items = []
	for kinds in [[], ["step"], ["step", "drop"], ["jump"], ["step", "grab"], ["hop"], ["off"], ["exit"], ["drop", "exit", "step"], ["walk"]]:
		items.append({"id": "staircase %s" % [kinds], "in": {"kinds": kinds}, "out": Reach.is_staircase(kinds)})
	w.write_case("staircase", SRC, items)
