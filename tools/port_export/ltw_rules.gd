extends RefCounted
## Golden cases: Line Tower Wars rules (P4-TW-03, 05, 07, 08). C#: port/core/TowerWars/LtwTables.cs (data),
## LtwRules.*.cs; tests: port/tests/TowerWars/Ltw*Tests.cs.
##   rows:    every TOWERS[k] / BRANCH[k] row and every CREEPS row (checks the C# data tables).
##   stat:    stat(k, lv) for every kind, lv 0..5 (kind 0: lv 0..3).
##   misc:    spent_at, kind_for, race_of_kind, slot_of, vis_of, bold_at.
##   hits:    _on_hit(d, S, mul, li) on seeded pests (S = a real stat(), sometimes with specials added).
##   bounce:  _bounce(d, L, n) on seeded grids (L.kinds, L.dist from compute_dist), 6 pests per grid.
##   auras:   _auras(L) on seeded yards (towers, levels, busy sites).
##   econ:    seeded sessions of send(i, k) / target_of(i) / _stock_tick(dt) / clock steps over 2-8 yards; after each op
##            every yard's [gold, inc, stock, st_t, threat, queue size, last queue entry or []], sent_gold pairs, _tier_sent.
## line_tower_wars.gd extends mode.gd (Net autoload, engine scripts), so the real functions are cut out with _cut.gd.

const Cut = preload("res://tools/port_export/_cut.gd")
const LTW := "res://scripts/modes/line_tower_wars.gd"
const SRC := "scripts/modes/line_tower_wars.gd"

const SHIMS := """
const Races = preload("res://scripts/modes/ltw_races.gd")
class FakeNet:
	var lab := ""
var Net: FakeNet = FakeNet.new()
var lanes: Array = []
var creeps := {}
var n_lanes := 0
var _clock := 0.0
var sent_gold := {}
var _tier_sent := [0, 0, 0]
var _lab_x := {}
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var src := FileAccess.get_file_as_string(LTW)
	var statics: Array = [c.need(Cut.decl(src, "static var", "TOWERS"), "static var TOWERS"),
		c.need(Cut.decl(src, "static var", "BRANCH"), "static var BRANCH")]
	S = c.build("ltw_rules", ["extends RefCounted", SHIMS, "\n".join(statics), c.cut(LTW, {
		"consts": ["COLS", "ROWS", "CELL", "HALF_W", "HALF_L", "ENTRY", "EXIT", "TOWERS0", "BRANCH0", "RESEARCH0", "TOWER_COL0",
			"ROLE0", "CREEPS", "TIER_N", "OVERTIME_AT", "OVERTIME_T", "BOLD_T", "MAX_QUEUE", "BOUNCE_IMMUNE"],
		"funcs": ["_race_table", "_cap1", "stat", "spent_at", "kind_for", "race_of_kind", "slot_of", "vis_of", "bold_at",
			"cell_center", "cell_at", "compute_dist", "busy_of", "_on_hit", "_bounce", "_auras", "target_of", "unlocked", "send",
			"_stock_tick"]})])
	return S != null


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var o = S.new()
	var T: Array = S.TOWERS
	var C: Array = S.CREEPS

	var items: Array = []
	for k in T.size():
		items.append({"id": "tower %d" % k, "in": {"k": k}, "out": {"row": T[k], "branch": S.BRANCH[k]}})
	for k in C.size():
		var row: Dictionary = (C[k] as Dictionary).duplicate()
		if row.has("col"):
			row.col = [row.col.r, row.col.g, row.col.b, row.col.a]
		items.append({"id": "creep %d" % k, "in": {"creep": k}, "out": row})
	w.write_case("rows", SRC, items)

	items = []
	for k in T.size():
		for lv in (range(0, 4) if k == 0 else range(0, 6)):
			items.append({"id": "stat %d %d" % [k, lv], "in": {"k": k, "lv": lv}, "out": S.stat(k, lv)})
	w.write_case("stat", SRC, items)

	items = []
	for k in range(1, T.size()):
		for lv in 6:
			items.append({"id": "spent %d %d" % [k, lv], "in": {"op": "spent_at", "k": k, "lv": lv}, "out": S.spent_at(k, lv)})
		items.append({"id": "kind %d" % k, "in": {"op": "kind", "k": k}, "out": [S.race_of_kind(k), S.slot_of(k)]})
	for r in 5:
		for s in 5:
			items.append({"id": "kind_for %d %d" % [r, s], "in": {"op": "kind_for", "r": r, "s": s}, "out": S.kind_for(r, s)})
	for k in C.size():
		items.append({"id": "vis %d" % k, "in": {"op": "vis_of", "k": k}, "out": S.vis_of(k)})
	var ts: Array = [0.0, 1.0, 299.9, 300.0, 1199.0, 1200.0, 1200.001, 1500.0, 1800.0, 2400.0, 3600.0]
	for k in 60:
		ts.append(g.randf_range(0.0, 3000.0))
	for t in ts:
		items.append({"id": "bold %s" % t, "in": {"op": "bold_at", "t": t}, "out": S.bold_at(t)})
	w.write_case("misc", SRC, items)

	_hits(w, g, o, T)
	_bounce(w, g, o)
	_auras(w, g, o, T)
	_econ(w, g, o)


static func _pest(g: RandomNumberGenerator, id: int, k: int) -> Dictionary:
	return {"id": id, "lane": 0, "k": k, "x": g.randf_range(-7.0, 7.0), "z": g.randf_range(-12.0, 12.0), "hp": 100.0, "max": 100.0,
		"slow": [0.0, 0.3, 0.6][g.randi_range(0, 2)], "slow_t": g.randf_range(-1.0, 1.0), "from": -1, "hop": g.randf_range(0.0, 0.6),
		"imm": [0.0, 1.5][g.randi_range(0, 1)], "dot": g.randf_range(0.0, 30.0), "dot_t": g.randf_range(-1.0, 3.0),
		"dot_by": g.randi_range(0, 3), "amp": g.randf_range(0.0, 0.5), "amp_t": g.randf_range(-1.0, 3.0),
		"stun_t": [0.0, 0.0, 0.7][g.randi_range(0, 2)], "stun_imm": g.randf_range(-1.0, 2.0)}


const PEST_KEYS := ["id", "lane", "k", "x", "z", "hp", "max", "slow", "slow_t", "from", "hop", "imm", "dot", "dot_t", "dot_by", "amp",
	"amp_t", "stun_t", "stun_imm"]


static func _pest_out(d: Dictionary) -> Dictionary:
	var out := {}
	for key in PEST_KEYS:
		out[key] = d[key]
	return out


func _hits(w, g: RandomNumberGenerator, o, T: Array) -> void:
	var items: Array = []
	for n in 250:
		var k := g.randi_range(1, T.size() - 1)
		var lv := g.randi_range(1, 5)
		var st: Dictionary = S.stat(k, lv)
		if g.randf() < 0.65:   # specials the tables rarely combine
			for key in ["chill", "dot", "amp", "stun"]:
				if g.randf() < 0.4:
					st[key] = [0.0, g.randf_range(0.1, 6.0)][g.randi_range(0, 1)]
		var ck := g.randi_range(0, S.CREEPS.size() - 1)
		var d := _pest(g, 1 + n, ck)
		o.creeps = {} if n % 17 == 3 else {d.id: d}
		var inp := {"pest": _pest_out(d), "S": st, "mul": [1.0, 1.25, g.randf_range(1.0, 2.0)][g.randi_range(0, 2)], "li": g.randi_range(0, 3),
			"present": not o.creeps.is_empty()}
		o._on_hit(d, st, inp.mul, inp.li)
		items.append({"id": "hit %d" % n, "in": inp, "out": _pest_out(d)})
	w.write_case("hits", SRC, items)


func _bounce(w, g: RandomNumberGenerator, o) -> void:
	var items: Array = []
	var n_cells: int = S.COLS * S.ROWS
	for n in 40:
		var kinds := PackedByteArray()
		kinds.resize(n_cells)
		var dens: float = [0.0, 0.1, 0.2, 0.3][n % 4]
		for c in n_cells:
			if g.randf() < dens:
				kinds[c] = g.randi_range(1, 25)
		kinds[S.EXIT] = 0
		var dist: PackedFloat32Array = S.compute_dist(kinds)
		var L := {"kinds": kinds, "dist": dist}
		var dfl: Array = []
		for x in dist:
			dfl.append("inf" if is_inf(x) else float(x))
		var ins: Array = []
		var outs: Array = []
		for j in 6:
			var d := _pest(g, 1, 0)
			if j == 5:
				d.z = g.randf_range(-14.0, -12.0)   # off the lawn
			var steps := g.randi_range(1, 7)
			ins.append({"pest": _pest_out(d), "n": steps})
			o._bounce(d, L, steps)
			outs.append(_pest_out(d))
		items.append({"id": "bounce %d" % n, "in": {"kinds": Array(kinds), "dist": dfl, "pests": ins}, "out": outs})
	w.write_case("bounce", SRC, items)


func _auras(w, g: RandomNumberGenerator, o, T: Array) -> void:
	var items: Array = []
	var n_cells: int = S.COLS * S.ROWS
	for n in 250:
		var towers := {}
		var lvls := PackedByteArray()
		lvls.resize(n_cells)
		var race := g.randi_range(0, 4)
		var cnt := g.randi_range(0, 18)
		var cells: Array = []
		for j in cnt:
			var c := g.randi_range(0, n_cells - 1)
			if towers.has(c):
				continue
			var k: int = S.kind_for(race if g.randf() < 0.8 else g.randi_range(0, 4), g.randi_range(0, 4))
			var tw := {"k": k, "cd": 0.0}
			if g.randf() < 0.2:
				tw["bt"] = [0.0, g.randf_range(0.1, 3.0)][g.randi_range(0, 1)]
			towers[c] = tw
			lvls[c] = g.randi_range(1, 5)
			cells.append([c, k, int(lvls[c]), float(tw.get("bt", -1.0))])
		var L := {"towers": towers, "lvls": lvls, "aura": {"stale": true}, "tgold": -1}
		o._auras(L)
		var aura: Array = []
		for c in L.aura:
			aura.append([c, L.aura[c].x, L.aura[c].y])
		items.append({"id": "auras %d" % n, "in": {"towers": cells}, "out": {"tgold": L.tgold, "aura": aura}})
	w.write_case("auras", SRC, items)


const NAMES := ["Doris", "Hank", "Zoë", "Earl", "", "Bev", "日本", "Walt"]


func _lane_snap(L: Dictionary) -> Array:
	return [float(L.gold), float(L.inc), L.stock.duplicate(), L.st_t.duplicate(), float(L.threat), L.queue.size(), L.queue.back() if not L.queue.is_empty() else []]


func _econ(w, g: RandomNumberGenerator, o) -> void:
	var items: Array = []
	var C: Array = S.CREEPS
	for sess in 16:
		var n := g.randi_range(2, 8)
		o.n_lanes = n
		o.lanes = []
		o._clock = [0.0, 100.0, 400.0, 700.0][sess % 4] + g.randf_range(0.0, 60.0)
		var clock0: float = o._clock
		o.sent_gold = {}
		o._tier_sent = [0, 0, 0]
		var start: Array = []
		for i in n:
			var stock: Array = []
			var st_t: Array = []
			for k in C.size():
				stock.append(g.randi_range(0, int(C[k].stock)) if g.randf() < 0.5 else int(C[k].stock))
				st_t.append(g.randf_range(0.0, float(C[k].rs)) if g.randf() < 0.3 else 0.0)
			var L := {"i": i, "pid": -(i + 1) if g.randf() < 0.5 else 10 + i, "name": NAMES[(i + sess) % NAMES.size()],
				"gold": [60.0, 250.0, 1500.0, 20000.0][g.randi_range(0, 3)], "inc": float(g.randi_range(0, 30)), "alive": g.randf() < 0.85,
				"stock": stock, "st_t": st_t, "threat": 0.0, "queue": []}
			for q in g.randi_range(0, 42) if g.randf() < 0.3 else 0:
				L.queue.append([g.randi_range(0, 5), g.randi_range(-1, n - 1)])
			o.lanes.append(L)
			start.append({"pid": L.pid, "name": L.name, "gold": L.gold, "inc": L.inc, "alive": L.alive, "stock": stock.duplicate(),
				"st_t": st_t.duplicate(), "queue": L.queue.duplicate(true)})
		var ops: Array = []
		for step in 30:
			var r := g.randf()
			var op: Array
			var res
			if r < 0.6:
				var i := g.randi_range(0, n - 1)
				var k := g.randi_range(0, C.size() - 1) if g.randf() < 0.6 else g.randi_range(0, 5)
				op = ["send", i, k]
				res = o.send(i, k)
			elif r < 0.75:
				var i := g.randi_range(0, n - 1)
				op = ["target", i]
				res = o.target_of(i)
			elif r < 0.92:
				var dt: float = [0.1, 0.5, 1.0, 2.5, 15.0][g.randi_range(0, 4)]
				op = ["stock", dt]
				o._stock_tick(dt)
				res = null
			else:
				var dt := g.randf_range(5.0, 200.0)
				op = ["clock", dt]
				o._clock += dt
				res = null
			var snap: Array = []
			for L in o.lanes:
				snap.append(_lane_snap(L))
			ops.append({"op": op, "res": res, "lanes": snap, "sent_gold": _pairs(o.sent_gold), "tier_sent": o._tier_sent.duplicate()})
		items.append({"id": "econ %d" % sess, "in": {"clock": clock0, "lanes": start,
			"ops": ops.map(func(x): return x.op)}, "out": {"steps": ops.map(func(x): return {"res": x.res, "lanes": x.lanes,
			"sent_gold": x.sent_gold, "tier_sent": x.tier_sent})}})
	w.write_case("econ", SRC, items)


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out
