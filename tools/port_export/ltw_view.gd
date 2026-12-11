extends RefCounted
## Golden cases: Line Tower Wars view text (P4-TW-13). C#: port/core/TowerWars/LtwView*.cs; tests:
## port/tests/TowerWars/LtwView*Tests.cs. On the ltw_build exporter's cut script (tools/port_export/ltw_build.gd).
##   rows:  TOWER_COL / ROLE per kind, CREEP_COL, LANE_COLORS (checks the C# data tables).
##   tips:  _tower_tip(k, lv) for every kind and level, _armor_line(arm), _dmg_line(dt).
##   text:  pest_tip(k, hp) at seeded clocks, tower_tip(li, c) on seeded yards, _mmss(s), hud() on seeded matches.
## Colors are written [r, g, b, a].

const LB = preload("res://tools/port_export/ltw_build.gd")
const SRC := "scripts/modes/line_tower_wars.gd"

var lb = null
var S = null


func run(w) -> void:
	lb = LB.new()
	if not lb._build():
		return
	S = lb.S
	var g := RandomNumberGenerator.new()
	g.seed = 1313
	_rows(w)
	_tips(w)
	_text(w, g)


static func _c(c: Color) -> Array:
	return [c.r, c.g, c.b, c.a]


static func _tip(t: Dictionary) -> Dictionary:
	var o := t.duplicate()
	o.c = _c(t.c)
	return o


func _rows(w) -> void:
	var items: Array = []
	for k in S.TOWERS.size():
		items.append({"id": "kind %d" % k, "in": {"k": k}, "out": {"col": _c(S.TOWER_COL[k]), "role": S.ROLE[k]}})
	var cc: Array = []
	for c in S.CREEP_COL:
		cc.append(_c(c))
	var lc: Array = []
	for c in S.LANE_COLORS:
		lc.append(_c(c))
	items.append({"id": "colors", "in": {"k": -1}, "out": {"creep": cc, "lane": lc}})
	w.write_case("rows", SRC, items)


func _tips(w) -> void:
	var o = S.new()
	var items: Array = []
	for k in range(1, S.TOWERS.size()):
		var lines: Array = []
		for lv in range(1, 6):
			lines.append(o._tower_tip(k, lv))
		items.append({"id": "tower %d" % k, "in": {"op": "tower", "k": k}, "out": lines})
	for arm in ["plain", "ceramic", "fur", "metal", "stone"]:
		items.append({"id": "arm %s" % arm, "in": {"op": "arm", "arm": arm}, "out": o._armor_line(arm)})
	for dt in S.MULT:
		items.append({"id": "dt %s" % dt, "in": {"op": "dt", "dt": dt}, "out": o._dmg_line(dt)})
	w.write_case("tips", SRC, items)


func _text(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for k in S.CREEPS.size():
		for j in 3:
			o._cel = [0, g.randi_range(0, 2000), g.randi_range(1200, 3000)][j]
			var hp: float = [1.0, g.randf(), 0.0][j]
			items.append({"id": "pest %d %d" % [k, j], "in": {"op": "pest", "k": k, "hp": hp, "cel": o._cel}, "out": _tip(o.pest_tip(k, hp))})
	for s in [0, 5, 59, 60, 61, 125, 600, 3599, 3600, 7322]:
		items.append({"id": "mmss %d" % s, "in": {"op": "mmss", "s": s}, "out": o._mmss(s)})
	for n in 60:
		var nl := g.randi_range(2, 4)
		var inp: Dictionary = lb._setup_pests(g, o, n, nl, 0, [0.1, 0.25, 0.4][n % 3])
		o._vis_kinds = []
		o._vis_lvls = []
		o._cl = []
		for L in o.lanes:
			o._vis_kinds.append(L.kinds.duplicate())
			o._vis_lvls.append(L.lvls.duplicate())
			o._cl.append([L.pid, L.name])
		o.my_lane = g.randi_range(-1, nl - 1)
		var cells: Array = []
		var outs: Array = []
		for j in 6:
			var li := g.randi_range(0, nl - 1)
			var owned: Array = o.lanes[li].towers.keys()
			if owned.is_empty():
				continue
			var c: int = owned[g.randi_range(0, owned.size() - 1)]
			o._sel = c if g.randf() < 0.3 else -1
			cells.append([li, c, o._sel])
			outs.append(_tip(o.tower_tip(li, c)))
		o._picking = n % 9 == 4
		o._clock = [0.0, 100.0, 400.0, 800.0, 1500.0][n % 5] + g.randf_range(0.0, 50.0)
		o._income_t = g.randf_range(0.0, 12.0)
		o.time_left = [-1.0, 12.5][g.randi_range(0, 1)]
		for L in o.lanes:
			L.alive = g.randf() < 0.8
		var hud: Dictionary = o.hud()
		inp["lanes"] = o.lanes.map(func(L): return LB._lane_in(L))
		inp["my_lane"] = o.my_lane
		inp["cells"] = cells
		inp["picking"] = o._picking
		inp["clock"] = o._clock
		inp["income_t"] = o._income_t
		inp["time_left"] = o.time_left
		items.append({"id": "yard %d" % n, "in": inp, "out": {"tips": outs, "hud": hud}})
	w.write_case("text", SRC, items)
