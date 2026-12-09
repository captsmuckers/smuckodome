extends RefCounted
## Golden cases: scripts/lobby/casino/pegdrop.gd rules (C#: port/core/Casino/PegdropRules.cs,
## tests: port/tests/Casino/PegdropRulesTests.cs). Card L1-39 pegdrop.
##   consts: PAYS, ODDS, bet limits, POS_U, COOLDOWN, board and sim constants.
##   roll:   roll_slot() with seeded _rng + rng state; lab_rtp(n) (it seeds _rng itself).
##   bet:    on_bet's server roll: the drop-point wobble (drunk or not) then roll_slot, the pay per slot.
##   pegs:   pegs(), _lcg, slot_of, lu_to_u, u_to_lu, bin_of.
##   sim:    sim(lu, lv, seed) for edge and seeded launches: slot, t, end, hits, path.
##   pack:   pack / unpack of a ball.
## Left out: the launch cache (_warm_one, _cache_ready, _launch_for: which simulated path shows the dealt slot),
## ball_at / ride_t (client drawing), the stand geometry, networking.

const Peg = preload("res://scripts/lobby/casino/pegdrop.gd")
const SRC := "scripts/lobby/casino/pegdrop.gd"


func _v2(v: Vector2) -> Array:
	return [v.x, v.y]


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 9191
	var items: Array

	items = [{"id": "consts", "in": {}, "out": {"pays": Peg.PAYS, "odds": Peg.ODDS, "min_bet": Peg.MIN_BET, "max_bet": Peg.MAX_BET,
		"cost": Peg.COST, "pos_u": Peg.POS_U, "cooldown": Peg.COOLDOWN, "w": Peg.W, "h": Peg.H, "slot_h": Peg.SLOT_H,
		"ball_r": Peg.BALL_R, "peg_r": Peg.PEG_R, "div_r": Peg.DIV_R, "entry_v": Peg.ENTRY_V, "g": Peg.G, "rest": Peg.REST,
		"settle": Peg.SETTLE, "drop_t": Peg.DROP_T, "bins": Peg.BINS, "limit": 400}}]
	w.write_case("consts", SRC, items)

	items = []
	var t = Peg.new()
	for k in 60:
		var s: int = g.randi_range(-1000, 100000000)
		t._rng.seed = s
		var outs: Array = []
		for m in 200:
			outs.append(t.roll_slot())
		items.append({"id": "roll#%d" % k, "in": {"seed": s, "n": 200}, "out": {"slots": outs, "state": t._rng.state}})
	for n in [1, 100, 10000]:
		items.append({"id": "lab_rtp n=%d" % n, "in": {"lab": n}, "out": t.lab_rtp(n)})
	w.write_case("roll", SRC, items)

	items = []
	for k in 200:
		var s: int = g.randi_range(1, 100000000)
		t._rng.seed = s
		var u: float = Peg.POS_U[k % 5] if k % 3 else g.randf_range(-1.0, 7.0)
		var drunk := k % 4 == 1
		var u2: float = u + t._rng.randf_range(-1.0, 1.0) * (1.3 if drunk else 0.15)
		var lu: int = Peg.u_to_lu(u2)
		var slot: int = t.roll_slot()
		var stake := g.randi_range(25, 100)
		items.append({"id": "bet#%d" % k, "in": {"seed": s, "u": u, "drunk": drunk, "stake": stake},
			"out": {"lu": lu, "slot": slot, "pay": stake * int(Peg.PAYS[slot]), "state": t._rng.state}})
	t.free()
	w.write_case("bet", SRC, items)

	items = []
	var pl: Array = Peg.pegs()
	items.append({"id": "pegs", "in": {}, "out": {"pegs": pl.map(func(v): return _v2(v)), "rows": Peg._rows_c.map(func(r): return [r[0], r[1]])}})
	for s in [0, 1, 11, 65546, 2147483647, 99999999999]:
		var seq: Array = []
		var x: int = s
		for m in 20:
			x = Peg._lcg(x)
			seq.append(x)
		items.append({"id": "lcg %d" % s, "in": {"s": s}, "out": {"seq": seq}})
	var us: Array = [-1.0, 0.0, 0.857142857, 0.8571428571428571, 0.86, 3.0, 5.99, 6.0, 7.5, 0.32, 0.34, 5.66, 5.68]
	for k in 60:
		us.append(g.randf_range(-0.5, 6.5))
	for u in us:
		items.append({"id": "u %s" % str(u), "in": {"u": u}, "out": {"slot_of": Peg.slot_of(u), "u_to_lu": Peg.u_to_lu(u)}})
	for lu in [0, 1, 85, 86, 511, 512, 1022, 1023, 1024, 2000, -5]:
		items.append({"id": "lu %d" % lu, "in": {"lu": lu}, "out": {"lu_to_u": Peg.lu_to_u(lu), "bin_of": Peg.bin_of(lu)}})
	w.write_case("pegs", SRC, items)

	items = []
	var launches: Array = [[0, 0, 0], [1023, 255, 65535], [512, 128, 0], [0, 255, 1], [1023, 0, 2], [300, 64, 77]]
	for k in 100:
		launches.append([g.randi_range(0, 1023), g.randi_range(0, 255), g.randi_range(0, 65535)])
	for ln in launches:
		var r: Dictionary = Peg.sim(ln[0], ln[1], ln[2], true)
		var r2: Dictionary = Peg.sim(ln[0], ln[1], ln[2], false)
		items.append({"id": "sim %d,%d,%d" % ln, "in": {"lu": ln[0], "lv": ln[1], "seed": ln[2]},
			"out": {"slot": r.slot, "t": r.t, "end": _v2(r.end), "hits": Array(r.hits), "path": Array(r.path).map(func(v): return _v2(v)),
				"nopath_slot": r2.slot, "nopath_len": r2.path.size()}})
	w.write_case("sim", SRC, items)

	items = []
	for k in 200:
		var a := [g.randi_range(0, 7), g.randi_range(0, 3), g.randi_range(0, 1023), g.randi_range(0, 255), g.randi_range(0, 65535),
			[0.0, 0.05, 1.55, 1.6, 2.0, 100.0, -1.0, 0.049999][k % 8] if k < 16 else g.randf_range(0.0, 3.0)]
		var code: int = Peg.pack(a[0], a[1], a[2], a[3], a[4], a[5])
		items.append({"id": "pack#%d" % k, "in": {"a": a}, "out": {"code": code, "unpack": Peg.unpack(code)}})
	w.write_case("pack", SRC, items)
