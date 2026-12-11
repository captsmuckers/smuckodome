extends RefCounted
## Golden cases: Line Tower Wars bots and the network packing (P4-TW-11, 12). C#: port/core/TowerWars/LtwBots*.cs,
## LtwNet.cs; tests: port/tests/TowerWars/LtwBot*Tests.cs, LtwNetTests.cs. Uses the ltw_build exporter's cut script and
## yard helpers (tools/port_export/ltw_build.gd), so the state forms are the same (LtwBuildData in C#).
##   plan:     _bot_plan(i) (global random) for every race, and _defence_vs(L) on seeded yards.
##   pick:     _bot_launcher / _bot_econ on seeded yards with a bot brain.
##   defend:   _bot_defend / _bot_tech (global random) on seeded yards with a bot brain.
##   send:     _bot_send (global random) on seeded matches.
##   bots:     sessions of _bots_tick(dt) (+ work / stock / clock) over whole seeded matches: the brains, yards, pests.
##   net:      _send_creeps' packet, _res_left, _race_shown, _shared_state on seeded matches.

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
	g.seed = 1616
	_plan(w, g)
	_pick(w, g)
	_defend(w, g)
	_send(w, g)
	_bots(w, g)
	_net(w, g)


static func _act(a: Dictionary) -> Array:
	if a.is_empty():
		return []
	return [a.do, int(a.get("cell", -1)), int(a.get("kind", -1)), a.at.x, a.at.y, int(a.get("b", -1))]


static func _brain(br: Dictionary) -> Array:
	if br.is_empty():
		return []
	var plan: Array = br.plan
	return [float(br.think), int(br.pi), float(br.skill), float(br.walk), _act(br.act), br.fav.duplicate() if br.has("fav") else null,
		plan.size(), plan.slice(0, 3)]


static func _brain_in(br: Dictionary) -> Dictionary:
	if br.is_empty():
		return {}
	var d := {"think": float(br.think), "plan": br.plan.duplicate(true), "pi": int(br.pi), "skill": float(br.skill), "act": _act(br.act),
		"walk": float(br.walk)}
	if br.has("fav"):
		d["fav"] = br.fav.duplicate()
	return d


## A seeded match for the bots: yards with races, stock, brains (made with the real _bot_plan when wanted).
func _match(g: RandomNumberGenerator, o, n: int, nl: int, np: int, dens: float, brains: bool) -> Dictionary:
	var inp: Dictionary = lb._setup_pests(g, o, n, nl, np, dens)
	o._clock = [60.0, 200.0, 350.0, 500.0, 700.0, 900.0][n % 6] + g.randf_range(0.0, 40.0)
	o.sent_gold = {}
	o._tier_sent = [0, 0, 0]
	var C: Array = S.CREEPS
	for L in o.lanes:
		L.bot = true
		L.rnd = false
		L.threat = [0.0, g.randf_range(0.0, 800.0)][g.randi_range(0, 1)]
		L.lost_at = [-100.0, o._clock - g.randf_range(0.0, 50.0)][g.randi_range(0, 1)]
		var stock: Array = []
		var st_t: Array = []
		for k in C.size():
			stock.append(g.randi_range(0, int(C[k].stock)))
			st_t.append(g.randf_range(0.0, float(C[k].rs)))
		L.stock = stock
		L.st_t = st_t
		if g.randf() < 0.4:
			o.sent_gold[L.pid] = g.randi_range(0, 900)
		L.brain = {}
		if brains:
			seed(g.randi())
			L.brain = {"think": g.randf_range(-0.5, 2.0), "plan": o._bot_plan(L.i), "pi": [0, g.randi_range(0, 60), 999][g.randi_range(0, 2)],
				"skill": g.randf_range(0.8, 1.2), "act": {}, "walk": 0.0}
			if g.randf() < 0.3:
				var fav: Array = []
				for k in S.TOWERS.size():
					fav.append(g.randi_range(0, 1))
				L.brain.fav = fav
	inp.lanes = o.lanes.map(func(L): return _lane_in3(L))
	inp.clock = o._clock
	inp["sent_gold"] = lb._pairs(o.sent_gold)
	return inp


func _lane_in3(L: Dictionary) -> Dictionary:
	var d: Dictionary = lb._lane_in2(L)
	d["threat"] = float(L.threat)
	d["brain"] = _brain_in(L.brain)
	return d


func _plan(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 40:
		lb._fresh(o)
		o.n_lanes = 1
		var L: Dictionary = lb._lane(g, o, 0, n, [0.0, 0.15, 0.3, 0.5][n % 4])
		L.race = n % 5
		o.lanes.append(L)
		var seed_v := g.randi()
		seed(seed_v)
		var plan: Array = o._bot_plan(0)
		var dv: Dictionary = o._defence_vs(L)
		var dvo: Array = []
		for arm in dv:
			dvo.append([arm, dv[arm]])
		items.append({"id": "plan %d" % n, "in": {"lane": lb._lane_in2(L), "seed": seed_v}, "out": {"plan": plan, "defence": dvo,
			"after": randi()}})
	w.write_case("plan", SRC, items)


func _queries(w, g: RandomNumberGenerator, case: String, count: int, fns: Array) -> void:
	var o = S.new()
	var items: Array = []
	for n in count:
		var nl := g.randi_range(2, 4)
		var inp := _match(g, o, n, nl, g.randi_range(0, 12), [0.05, 0.15, 0.3, 0.45][n % 4], true)
		var outs: Array = []
		var seed_v := g.randi()
		seed(seed_v)
		inp["seed"] = seed_v
		for i in nl:
			var L: Dictionary = o.lanes[i]
			var row: Array = []
			for f in fns:
				row.append(_act(o.call(f, L)))
			row.append(_brain(L.brain))
			outs.append(row)
		items.append({"id": "%s %d" % [case, n], "in": inp, "out": {"lanes": outs, "after": randi()}})
	w.write_case(case, SRC, items)


func _pick(w, g: RandomNumberGenerator) -> void:
	_queries(w, g, "pick", 60, ["_bot_launcher", "_bot_econ"])


func _defend(w, g: RandomNumberGenerator) -> void:
	_queries(w, g, "defend", 60, ["_bot_defend", "_bot_tech"])


func _send(w, g: RandomNumberGenerator) -> void:
	_queries(w, g, "send", 60, ["_bot_send", "_bot_send"])


func _bots(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 16:
		var nl := g.randi_range(2, 4)
		var inp := _match(g, o, n, nl, g.randi_range(0, 8), [0.0, 0.1, 0.25][n % 3], n % 2 == 1)
		o._bots_on = n % 7 != 3
		o._instant = n % 5 == 2
		o._autopilot = false
		for L in o.lanes:
			L.bot = g.randf() < 0.85
		inp.lanes = o.lanes.map(func(L): return _lane_in3(L))
		var seed_v := g.randi()
		seed(seed_v)
		inp["seed"] = seed_v
		inp["bots_on"] = o._bots_on
		var ops: Array = []
		var steps: Array = []
		for step in 40:
			var r := g.randf()
			var op: Array
			if r < 0.7:
				var dt: float = [0.25, 0.5, 1.0, 2.0][g.randi_range(0, 3)]
				op = ["bots", dt]
				o._bots_tick(dt)
			elif r < 0.85:
				var dt: float = [0.5, 2.0][g.randi_range(0, 1)]
				op = ["work", dt]
				o._work_tick(dt)
				o._stock_tick(dt)
			else:
				var dt: float = g.randf_range(5.0, 90.0)
				op = ["clock", dt]
				o._clock += dt
			ops.append(op)
			var out: Dictionary = lb._match_out(o)
			var yards: Array = []
			for L in o.lanes:
				yards.append({"build": lb._lane_build(L), "brain": _brain(L.brain), "stock": L.stock.duplicate(), "threat": float(L.threat),
					"queue": L.queue.size()})
			out["yards"] = yards
			out["sent_gold"] = lb._pairs(o.sent_gold)
			out["tier_sent"] = o._tier_sent.duplicate()
			steps.append(out)
			o.tells = []
			o.grid_log = []
			o.game.said = []
		inp["ops"] = ops
		items.append({"id": "bots %d" % n, "in": inp, "out": {"steps": steps}})
	w.write_case("bots", SRC, items)


func _net(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 60:
		var nl := g.randi_range(1, 6)
		var inp := _match(g, o, n, nl, g.randi_range(0, 30), [0.0, 0.15, 0.3][n % 3], false)
		o._picking = n % 4 == 1
		o._pick_t = g.randf_range(0.0, 20.0)
		o._income_t = g.randf_range(0.0, 12.0)
		for L in o.lanes:
			if g.randf() < 0.2:
				L.race = -1
			L.rnd = g.randf() < 0.3
			L.inc = float(g.randi_range(0, 80))
			L.gold = g.randf_range(0.0, 3000.0)
		o._shots = PackedByteArray()
		o._nshots = 0
		for k in g.randi_range(0, 30):
			o._shot(g.randi_range(0, nl - 1), g.randi_range(0, 197), g.randi_range(1, 65000))
		inp.lanes = o.lanes.map(func(L): return _lane_in3(L))
		inp["picking"] = o._picking
		inp["pick_t"] = o._pick_t
		inp["income_t"] = o._income_t
		inp["shots"] = Array(o._shots)
		inp["nshots"] = o._nshots
		var res_left: Array = []
		var shown: Array = []
		for L in o.lanes:
			res_left.append(o._res_left(L))
			shown.append(o._race_shown(L))
		var st: Dictionary = o._shared_state()
		var l: Array = []
		for r in st.l:
			l.append([r[0], r[1], r[2], r[3], r[4], r[5], r[6], r[7], Array(r[8])])
		var c: Array = []
		for pb in st.c:
			c.append(Array(pb))
		var sto := {"l": l, "c": c, "it": st.it, "el": st.el, "rush": st.rush}
		if st.has("pick"):
			sto["pick"] = st.pick
		o._send_creeps()
		items.append({"id": "net %d" % n, "in": inp, "out": {"res_left": res_left, "shown": shown, "state": sto, "packet": Array(o.last_buf),
			"nshots": o._nshots, "shots": Array(o._shots)}})
	w.write_case("net", SRC, items)
