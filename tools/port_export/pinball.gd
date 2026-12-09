extends RefCounted
## Golden cases: scripts/lobby/casino/pinball_sim.gd (C#: port/core/Casino/PinballSim.*.cs, tests:
## port/tests/Casino/PinballSim{A,B,C,D}Tests.cs). Card L1-24, four parts:
##   A  maths, xorshift, the static geometry, fmt, state to_array/from_array   (cases math, rand, geometry, fmt, state)
##   B  display text, lamps, small queries on a state                           (case display)
##   C  rule handlers: one call on a state -> the state after + events         (case rules)
##   D  step(): ticks from a state, and whole bot games from new_game          (cases steps, games)
## States come from real bot games (the Bot class in pinball_sim.gd, seeded). A state is to_array().

const Sim = preload("res://scripts/lobby/casino/pinball_sim.gd")
const SRC := "scripts/lobby/casino/pinball_sim.gd"


func _arr(p) -> Array:
	var out: Array = []
	for v in p:
		out.append(v)
	return out


## to_array() with packed arrays as plain Arrays (JSON writes them the same way; this keeps the types explicit).
func _state(s) -> Array:
	var out: Array = []
	for v in s.to_array():
		if v is PackedFloat64Array or v is PackedInt32Array or v is PackedInt64Array:
			out.append(_arr(v))
		else:
			out.append(v)
	return out


## Snapshots from seeded bot games: [state Array, ...].
func _snapshots(count: int, every: int, salt: int) -> Array:
	var snaps: Array = []
	var game := 0
	while snaps.size() < count:
		var s = Sim.new()
		var levels := PackedInt64Array([200000, 600000, 1500000]) if game % 2 == 0 else PackedInt64Array()
		s.new_game(1000 + game * 7919 + salt, levels)
		var bot = Sim.Bot.new([0.2, 0.6, 0.95][game % 3], 50 + game + salt)
		var t := 0
		while s.phase != Sim.P_OVER and t < 20000 and snaps.size() < count:
			s.step(bot.bits(s))
			t += 1
			if t % (every + game % 5) == 0:
				snaps.append(_state(s))
		if s.phase == Sim.P_OVER and snaps.size() < count:
			snaps.append(_state(s))
		game += 1
	return snaps


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 777
	var items: Array
	Sim.build_geometry()

	# ---- A: maths
	items = []
	for k in 300:
		var x := g.randf_range(-2.0, 2.0)
		if k < 7:
			x = [0.0, 1.0, -1.0, 0.47, -0.52, PI * 0.5, -PI * 0.5][k]
		items.append({"id": "sin_cos#%d" % k, "in": {"x": x}, "out": {"sin": Sim._sin(x), "cos": Sim._cos(x), "mx": Sim.mx(x)}})
	w.write_case("math", SRC, items)

	items = []
	for k in 60:
		var s = Sim.new()
		var r0: int = [1, 0, 2, 0x7fffffff, 0xffffffff, 12345][k] if k < 6 else g.randi()
		s.rng = r0
		var ns: Array = []
		var got: Array = []
		for i in 30:
			var n: int = [1, 2, 3, 5, 7, 100, 0, -4][(k + i) % 8]
			ns.append(n)
			got.append(s.rand_i(n))
		items.append({"id": "rand#%d" % k, "in": {"rng": r0, "n": ns}, "out": {"got": got, "rng": s.rng}})
	w.write_case("rand", SRC, items)

	items = []
	var grid: Array = []
	for c in Sim.grid:
		grid.append(_arr(c))
	items.append({"id": "geometry", "in": {}, "out": {"segs": _arr(Sim.segs), "circs": _arr(Sim.circs), "grid": grid}})
	w.write_case("geometry", SRC, items)

	items = []
	for k in 200:
		var x := snappedf(g.randf_range(-0.2, 0.7), 0.0001)
		var y := snappedf(g.randf_range(-0.3, 1.3), 0.0001)
		var side := k % 2
		var a := g.randf_range(-0.6, 0.6)
		var tip: Vector2 = Sim.flip_tip(side, a)
		items.append({"id": "cell_tip#%d" % k, "in": {"x": x, "y": y, "side": side, "a": a},
			"out": {"cell": Sim._cell(x, y), "tip": [tip.x, tip.y]}})
	w.write_case("cell_tip", SRC, items)

	items = []
	var ns := [0, 1, -1, 12, 123, 999, 1000, -1000, 1234567, -987654321, 100000, 9223372036854775807]
	for k in 100:
		ns.append(g.randi_range(-2000000000, 2000000000))
	for n in ns:
		items.append({"id": "fmt(%d)" % n, "in": {"n": n}, "out": Sim.fmt(n)})
	w.write_case("fmt", SRC, items)

	var snaps := _snapshots(200, 97, 0)
	items = []
	for k in snaps.size():
		items.append({"id": "state#%d" % k, "in": {"state": snaps[k]}, "out": snaps[k]})
	# a fresh sim, too
	items.append({"id": "state fresh", "in": {"state": _state(Sim.new())}, "out": _state(Sim.new())})
	w.write_case("state", SRC, items)

	# ---- B: display + lamps + queries
	items = []
	for k in snaps.size():
		var s = Sim.new()
		s.from_array(snaps[k])
		var inl: Array = []
		for i in Sim.MAX_BALLS:
			inl.append(s.in_lane(i))
		var lamps: Array = []
		for i in Sim.LAMPS.size():
			lamps.append(s.lamp_on(i))
		items.append({"id": "display#%d" % k, "in": {"state": snaps[k]},
			"out": {"display": s.display_text(), "msg_line": s.msg_line(), "balls_live": s.balls_live(), "in_lane": inl,
				"any_in_lane": s._any_in_lane(), "lamps": lamps, "lamp_bits": _arr(s.lamp_bits())}})
	# every message id with a few args (msg_line on a mid-game state)
	var base: Array = snaps[min(5, snaps.size() - 1)]
	for m in 24:
		for arg in [0, 1, 2, 3, 4]:
			var s = Sim.new()
			s.from_array(base)
			s.msg = m
			s.msg_arg = arg
			var st := _state(s)
			var lamps: Array = []
			for i in Sim.LAMPS.size():
				lamps.append(s.lamp_on(i))
			var inl: Array = []
			for i in Sim.MAX_BALLS:
				inl.append(s.in_lane(i))
			items.append({"id": "msg %d arg %d" % [m, arg], "in": {"state": st},
				"out": {"display": s.display_text(), "msg_line": s.msg_line(), "balls_live": s.balls_live(), "in_lane": inl,
					"any_in_lane": s._any_in_lane(), "lamps": lamps, "lamp_bits": _arr(s.lamp_bits())}})
	w.write_case("display", SRC, items)

	# ---- C: rule handlers, one call each on a snapshot
	var rsnaps := _snapshots(352, 61, 3)
	var ops := ["new_game", "_timers", "_lower_flippers", "_launch", "_nudge", "_lane_change", "_after_move", "_sensor",
		"_lane", "_bumper", "_drop", "_saucer", "_held", "_on_ramp", "_progress", "_drain", "_end_check", "_next_ball",
		"add", "_put_ball", "_serve", "_say"]
	items = []
	for k in rsnaps.size():
		var s = Sim.new()
		s.from_array(rsnaps[k])
		s.stats = {}
		s.ev = []
		var op: String = ops[k % ops.size()]
		var args: Array = []
		match op:
			"new_game": args = [g.randi_range(-5, 1 << 40), [] if k % 2 == 0 else [100000, 400000]]
			"_launch": args = [snappedf(g.randf_range(-0.2, 1.2), 0.001)]
			"_lane_change": args = [g.randi_range(0, 1)]
			"_after_move", "_saucer", "_held", "_on_ramp", "_drain": args = [g.randi_range(0, Sim.MAX_BALLS - 1)]
			"_sensor": args = [g.randi_range(0, Sim.MAX_BALLS - 1), g.randi_range(0, Sim.SENSORS.size() - 1)]
			"_lane": args = [g.randi_range(0, 2)]
			"_bumper": args = [g.randi_range(0, 2)]
			"_drop": args = [g.randi_range(0, 2)]
			"_progress": args = [g.randi_range(0, 4)]
			"add": args = [g.randi_range(0, 300000)]
			"_put_ball": args = [snappedf(g.randf_range(0.0, 0.5), 0.001), snappedf(g.randf_range(0.0, 1.0), 0.001),
				snappedf(g.randf_range(-2.0, 2.0), 0.01), snappedf(g.randf_range(-2.0, 2.0), 0.01), g.randi_range(1, 3)]
			"_serve": args = [snappedf(g.randf_range(0.0, 2.0), 0.01), g.randf() < 0.5]
			"_say": args = [g.randi_range(0, 23), g.randi_range(0, 5), snappedf(g.randf_range(0.0, 4.0), 0.1)]
		# Set the state up so the handler has something to do (half the time), then record that state as the input.
		if k % 44 < ops.size():
			match op:
				"_launch":
					s._put_ball(Sim.LANE_CX, Sim.PLUNGER_Y + Sim.R, 0.0, 0.0)
					s.save_armed = [0.0, 8.0][k % 2]
					s.skill_lane = [-1, 1][(k / 2) % 2]
				"_sensor", "_after_move":
					var i: int = args[0]
					s.bst[i] = 1
					var sen: Array = Sim.SENSORS[g.randi_range(0, Sim.SENSORS.size() - 1)]
					s.bx[i] = sen[0]
					s.by[i] = sen[1]
					s.vy[i] = snappedf(g.randf_range(-2.0, 2.0), 0.01)
					s.bsen[i] = g.randi_range(0, 4095)
				"_progress":
					s.mission = args[0]
					s.mission_n = int(Sim.MISSIONS[args[0]][2]) - 1
				"_end_check":
					for i in Sim.MAX_BALLS:
						s.bst[i] = 0
					s.ejects = 0
					s.serve_t = -1.0
					s.shoot_again = 1 if k % 3 == 0 else 0
				"_held", "_on_ramp":
					s.bst[args[0]] = 2 if op == "_held" else 3
					s.bt[args[0]] = snappedf(g.randf_range(0.0, 2.0), 0.01)
		var in_state := _state(s)
		var ret = null
		match op:
			"new_game": s.new_game(args[0], PackedInt64Array(args[1]))
			"_put_ball": ret = s._put_ball(args[0], args[1], args[2], args[3], args[4])
			_: ret = s.callv(op, args)
		items.append({"id": "rule#%d %s%s" % [k, op, JSON.stringify(args)], "in": {"state": in_state, "op": op, "args": args},
			"out": {"state": _state(s), "ev": s.ev, "stats": s.stats, "ret": ret}})
	w.write_case("rules", SRC, items)

	# ---- D: steps from snapshots (30 ticks of bot input each), and whole games
	var dsnaps := _snapshots(90, 113, 5)
	items = []
	for k in dsnaps.size():
		var s = Sim.new()
		s.from_array(dsnaps[k])
		var bot = Sim.Bot.new(0.6, 900 + k)
		var inputs: Array = []
		var evs: Array = []
		for t in 30:
			var b: int = bot.bits(s)
			if t % 11 == 5:
				b |= 8   # a nudge now and then
			inputs.append(b)
			s.ev = []
			s.step(b)
			evs.append(s.ev)
		items.append({"id": "steps#%d" % k, "in": {"state": dsnaps[k], "inputs": inputs}, "out": {"state": _state(s), "ev": evs}})
	w.write_case("steps", SRC, items)

	items = []
	for k in 5:
		var s = Sim.new()
		var levels: Array = [] if k % 2 else [150000, 500000]
		var seed_v := 31 + k * 1013
		s.new_game(seed_v, PackedInt64Array(levels))
		var bot = Sim.Bot.new([0.3, 0.7, 1.0, 0.5, 0.9][k], 77 + k)
		var inputs: Array = []
		var marks: Array = []
		for t in 1500:
			var b: int = bot.bits(s)
			inputs.append(b)
			s.ev = []
			s.step(b)
			if t % 100 == 99:
				marks.append({"tick": s.tick, "score": s.score, "bx": _arr(s.bx), "by": _arr(s.by), "phase": s.phase, "ev": s.ev})
		items.append({"id": "game#%d" % k, "in": {"seed": seed_v, "levels": levels, "inputs": inputs},
			"out": {"marks": marks, "state": _state(s)}})
	w.write_case("games", SRC, items)
