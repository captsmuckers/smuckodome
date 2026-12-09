extends RefCounted
## Golden cases: scripts/lobby/casino/cigars.gd rules (C#: port/core/Casino/CigarsRules.cs,
## tests: port/tests/Casino/CigarsRulesTests.cs).
##   consts: the tunables.
##   ops: the REAL humidor table (cigars.gd instance, not in the tree) driven through buy / on_button("out") /
##        puff / tick with stand-in casino, game, buttons and LED objects. After every op: the result, every lit
##        cigar [pid, left, seq, auto, cd] in the server's order, the synced state [pid, ceil(left), seq] and
##        the table RNG's state (every randf_range draw counted).

const Cigars = preload("res://scripts/lobby/casino/cigars.gd")
const SRC := "scripts/lobby/casino/cigars.gd"


class FakePlayer:
	var grab_target = null
	var knocked := 0.0
	var vehicle = null
	var global_position := Vector3(500, 0, 500)


class FakeCasino:
	var wallets := {}       # pid -> wallet dict ({} = none)
	var spendable := {}     # pid -> bool
	var pressed := {}       # pid -> button bits
	var tables := {}
	var seats := {}
	func wallet(pid: int) -> Dictionary:
		return wallets.get(pid, {})
	func spend(pid: int, _n: int) -> bool:
		return bool(spendable.get(pid, false))
	func _touch(_pid: int, _b: bool) -> void:
		pass
	func pressed_of(pid: int) -> int:
		return int(pressed.get(pid, 0))


class FakeBtn:
	func in_of(_pid: int) -> Dictionary:
		return {}


class FakeLed:
	func flash(_pid: int, _t: String, _c := Color.WHITE, _d := 1.0) -> void:
		pass


class FakeGame:
	var players_by_peer := {}


func _snap(t) -> Dictionary:
	var lit: Array = []
	for pid in t.lit:
		var c: Dictionary = t.lit[pid]
		lit.append([pid, float(c.left), int(c.seq), float(c.auto), float(c.cd)])
	var sync: Array = []
	for pid in t._sent:
		sync.append([pid, int(t._sent[pid][0]), int(t._sent[pid][1])])
	return {"lit": lit, "sync": sync, "state": t._rng.state}


func run(w) -> void:
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"price": Cigars.PRICE, "price_bucks": Cigars.PRICE_BUCKS,
		"burn": Cigars.BURN, "puff_gap": Cigars.PUFF_GAP, "auto": [Cigars.AUTO.x, Cigars.AUTO.y]}}])

	var g := RandomNumberGenerator.new()
	g.seed = 4711
	var items: Array = []
	for sc in 40:
		var t = Cigars.new()
		var cas := FakeCasino.new()
		var game := FakeGame.new()
		t.casino = cas
		t.game = game
		t.btn = FakeBtn.new()
		t.led = FakeLed.new()
		var seed := g.randi_range(1, 1000000)
		t._rng.seed = seed
		var pids := [2, 3, 4, 5]
		for pid in pids:
			game.players_by_peer[pid] = FakePlayer.new()
		var steps: Array = []
		for k in 60:
			var r := g.randf()
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			var step := {}
			if r < 0.25:
				var bucks := g.randf() < 0.4
				var w_empty := g.randf() < 0.1
				var coins := g.randi_range(0, 4)
				var can := g.randf() < 0.8
				cas.wallets[pid] = {} if w_empty else {"coins": coins}
				cas.spendable[pid] = can
				var res: String = t.buy(pid, bucks)
				step = {"op": ["buy", pid, bucks, w_empty, coins, can], "res": res}
			elif r < 0.33:
				t.on_button(pid, "out")
				step = {"op": ["out", pid], "res": ""}
			elif r < 0.43:
				t.puff(pid)
				step = {"op": ["puff", pid], "res": ""}
			else:
				var dt: float = [0.016666666666666666, 0.5, 1.0, 2.5, 7.0, 60.0][g.randi_range(0, 5)]
				var press: Array = []
				for q in pids:
					var bits := 8 if g.randf() < 0.3 else (g.randi_range(0, 7) if g.randf() < 0.3 else 0)
					cas.pressed[q] = bits
					if bits & 8:
						press.append(q)
				t.tick(dt)
				step = {"op": ["tick", dt, press], "res": ""}
			step.merge(_snap(t))
			steps.append(step)
		items.append({"id": "humidor seed=%d" % seed, "in": {"seed": seed, "ops": steps.map(func(s): return s.op)},
			"out": {"steps": steps.map(func(s): return {"res": s.res, "lit": s.lit, "sync": s.sync, "state": s.state})}})
		t.free()
	w.write_case("ops", SRC, items)
