extends RefCounted
## Golden cases: scripts/lobby/casino/wheel.gd rules (C#: port/core/Casino/WheelRules.cs,
## tests: port/tests/Casino/WheelRulesTests.cs). Card L1-39 wheel (the Big Spin).
##   consts:  SEGS (name, x, slots), ORDER, the physics/bet constants, slots().
##   win:     win_of(seg, amt) for every segment x amounts; legal(kind).
##   seg_at:  seg_at(a) round the wheel (edges and seeded angles) and stop_angle(a0, w0).
##   spin:    spin(pid) with a seeded _rng: the start angle, speed, result, timer, the drunk fall draw, rng state.
##   resolve: _resolve() settlement (every casino.settle, in order) and the new resting angle.
##   bets:    on_bet rows, _state's per-segment totals and my_state per player.
##   weights: lab_weights(n) (seeded).
## Instance methods run on Wheel.new() off the scene tree with fakes (bcast/sfx do nothing off-tree).

const Wheel = preload("res://scripts/lobby/casino/wheel.gd")
const SRC := "scripts/lobby/casino/wheel.gd"


class FakeBar:
	extends RefCounted
	var lv := 0
	func level_of(_pid) -> int:
		return lv


class FakeCasino:
	extends RefCounted
	var settles: Array = []
	var escrow := {}
	var bar = null
	func settle(_tid, pid, amt, pay, flag) -> void:
		settles.append([pid, amt, pay, flag])
	func callout(_t) -> void:
		pass
	func pop(_a, _b, _c, _d, _e) -> void:
		pass
	func inside_players() -> Array:
		return []
	var POP_PINK := Color.PINK


class FakeKp:
	extends RefCounted
	func flash(_pid, _t = "", _c = Color.WHITE, _s = 0.0) -> void:
		pass


class FakeMode:
	extends RefCounted
	func pname_of(pid) -> String:
		return "P%d" % pid


class FakePlayer:
	extends RefCounted
	var mass := 1.0
	var peer_id := 0
	var knocked := false
	func apply_central_impulse(_v) -> void:
		pass
	func knock(_t) -> void:
		knocked = true


class FakeGame:
	extends RefCounted
	var players_by_peer := {}


func _table():
	var t = Wheel.new()
	t.casino = FakeCasino.new()
	t.mode = FakeMode.new()
	t.game = FakeGame.new()
	t.kp = FakeKp.new()
	return t


func _rows(bets: Array) -> Array:
	var out: Array = []
	for b in bets:
		out.append([int(b.pid), int(b.seg), int(b.amt)])
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2525
	var items: Array

	items = [{"id": "consts", "in": {}, "out": {"segs": Wheel.SEGS.map(func(s): return [s[0], s[1], s[2]]), "order": Wheel.ORDER,
		"friction": Wheel.FRICTION, "speed_min": Wheel.SPEED_MIN, "speed_max": Wheel.SPEED_MAX, "bet": Wheel.BET,
		"min_bet": Wheel.MIN_BET, "max_bet": Wheel.MAX_BET, "show": Wheel.SHOW, "last_call": Wheel.LAST_CALL,
		"limit": 500, "slots": Wheel.slots()}}]
	w.write_case("consts", SRC, items)

	items = []
	var t = _table()
	for seg in Wheel.SEGS.size():
		var pays: Array = []
		for a in [0, 1, 10, 25, 99, 250, 500, -3]:
			pays.append(Wheel.win_of(seg, a))
		items.append({"id": "win_of seg=%d" % seg, "in": {"seg": seg, "amts": [0, 1, 10, 25, 99, 250, 500, -3]}, "out": {"pays": pays}})
	for k in ["0", "1", "2", "3", "4", "5", "-1", "", "a", "+1", "01", " 1", "1 ", "4.0", "seg1"]:
		items.append({"id": "legal %s" % JSON.stringify(k), "in": {"kind": k}, "out": {"legal": t.legal(k)}})
	w.write_case("win", SRC, items)

	items = []
	var n: int = t.layout.size()
	var angs: Array = [0.0, -0.0, TAU, -TAU, PI, -PI, 1e-12, -1e-12, TAU - 1e-12, 100.0, -100.0, 12345.678]
	for k in n + 1:
		angs.append(TAU * k / n)
		angs.append(TAU * k / n + 1e-9)
		angs.append(TAU * k / n - 1e-9)
	for k in 300:
		angs.append(g.randf_range(-50.0, 200.0) + g.randf())
	for a in angs:
		var w0 := g.randf_range(0.0, 16.0)
		items.append({"id": "seg_at %s" % str(a), "in": {"a": a, "w0": w0},
			"out": {"seg": t.seg_at(a), "stop": Wheel.stop_angle(a, w0), "stop_seg": t.seg_at(Wheel.stop_angle(a, w0))}})
	w.write_case("seg_at", SRC, items)

	items = []
	for k in 120:
		var s: int = g.randi_range(-1000, 1000000) if k > 3 else [0, 1, 2, 99][k]
		t.free()
		t = _table()
		t._rng.seed = s
		var a := g.randf_range(-20.0, 40.0)
		t.angle = a
		var lv := g.randi_range(0, 4)
		var present := g.randf() < 0.6
		var has_bar := g.randf() < 0.8
		var p := FakePlayer.new()
		if present:
			t.game.players_by_peer[3] = p
		if has_bar:
			t.casino.bar = FakeBar.new()
			t.casino.bar.lv = lv
		t.ready_to_spin = {1: true}
		t.call_t = 4.0
		t.spin(3)
		items.append({"id": "spin#%d" % k, "in": {"seed": s, "angle": a, "drunk": present and has_bar and lv >= 3},
			"out": {"a0": t.angle, "speed": t.spin_speed, "result": t.result, "timer": t.timer, "fell": p.knocked,
				"state": t._rng.state, "phase": t.phase, "spinner": t.spinner, "call_t": t.call_t, "ready": t.ready_to_spin.size()}})
	w.write_case("spin", SRC, items)

	items = []
	for k in 150:
		t.free()
		t = _table()
		var rows: Array = []
		for m in g.randi_range(0, 10):
			var b := {"pid": g.randi_range(1, 5), "seg": g.randi_range(0, 4), "amt": g.randi_range(10, 250)}
			rows.append([b.pid, b.seg, b.amt])
			t.bets.append(b)
		t.result = k % 5 if k < 10 else t.layout[g.randi_range(0, 24)]
		t.angle = g.randf_range(0.0, TAU)
		t.spin_speed = g.randf_range(Wheel.SPEED_MIN, Wheel.SPEED_MAX)
		var a0: float = t.angle
		var sp: float = t.spin_speed
		var res: int = t.result
		t._resolve()
		items.append({"id": "resolve#%d" % k, "in": {"bets": rows, "result": res, "angle": a0, "speed": sp},
			"out": {"settles": t.casino.settles, "angle": t.angle, "phase": t.phase, "timer": t.timer, "bets_left": t.bets.size()}})
	w.write_case("resolve", SRC, items)

	items = []
	for k in 80:
		t.free()
		t = _table()
		var ops: Array = []
		for m in g.randi_range(0, 12):
			var op := [g.randi_range(1, 4), str(g.randi_range(0, 4)), g.randi_range(10, 250)]
			ops.append(op)
			t.on_bet(op[0], op[1], op[2])
		var st: Dictionary = t._state()
		var tot: Array = []
		for sk in st.bets:
			tot.append([sk, st.bets[sk]])
		var mine: Array = []
		for pid in range(1, 5):
			var p := FakePlayer.new()
			p.peer_id = pid
			var m: Dictionary = t.my_state(p).spin_mine
			var rows2: Array = []
			for sk in m:
				rows2.append([sk, m[sk]])
			mine.append(rows2)
		items.append({"id": "bets#%d" % k, "in": {"ops": ops}, "out": {"bets": _rows(t.bets), "totals": tot, "mine": mine}})
	w.write_case("bets", SRC, items)

	items = []
	for n2 in [1, 20, 200]:
		var lw: Dictionary = t.lab_weights(n2)
		var share: Array = []
		for s in Wheel.SEGS:
			share.append(lw.share[s[0]])
		items.append({"id": "lab_weights n=%d" % n2, "in": {"n": n2}, "out": {"ok": lw.ok, "share": share, "spins": lw.spins}})
	t.free()
	w.write_case("weights", SRC, items)
