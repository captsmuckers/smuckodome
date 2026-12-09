extends RefCounted
## Golden cases: scripts/lobby/casino/craps.gd rules (C#: port/core/Casino/CrapsRules.cs,
## tests: port/tests/Casino/CrapsRulesTests.cs). Card L1-39 craps.
##   consts:  the rule constants.
##   decide:  decide(cur_point, tot) for every point x every total (and out-of-range values).
##   legal:   legal(kind) on bet kinds and junk.
##   up_face: up_face(basis) on axis-aligned, seeded random and nearly-cocked bases.
##   bets:    on_bet merging, _state's bet totals and my_state per player.
##   rolls:   _rolled(by, f1, f2) sequences: point, msg, led, last rolls, shooter, totals and every casino.settle.
## Instance methods run on Craps.new() off the scene tree with a fake casino/mode (bcast and sfx do nothing off-tree).

const Craps = preload("res://scripts/lobby/casino/craps.gd")
const SRC := "scripts/lobby/casino/craps.gd"


class FakeCasino:
	extends RefCounted
	var settles: Array = []
	func settle(_tid, pid, amt, pay, flag) -> void:
		settles.append([pid, amt, pay, flag])
	func callout(_t) -> void:
		pass


class FakeKp:
	extends RefCounted
	func flash(_pid, _t = "", _c = Color.WHITE, _s = 0.0) -> void:
		pass


class FakeMode:
	extends RefCounted
	func pname_of(pid) -> String:
		return "P%d" % pid


class FakeP:
	extends RefCounted
	var peer_id := 0


func _table():
	var t = Craps.new()
	t.casino = FakeCasino.new()
	t.mode = FakeMode.new()
	t.kps = [FakeKp.new(), FakeKp.new()]
	return t


func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _rows(bets: Array) -> Array:
	var out: Array = []
	for b in bets:
		out.append([int(b.pid), str(b.kind), int(b.amt)])
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 5150
	var items: Array

	items = [{"id": "consts", "in": {}, "out": {"min_bet": Craps.MIN_BET, "max_bet": Craps.MAX_BET,
		"start_bet": Craps.START_BET, "shooter_idle": Craps.SHOOTER_IDLE, "cocked": Craps.COCKED, "limit": 500}}]
	w.write_case("consts", SRC, items)

	items = []
	for p in [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13]:
		for tot in range(0, 15):
			var d: Dictionary = Craps.decide(p, tot)
			items.append({"id": "decide p=%d tot=%d" % [p, tot], "in": {"point": p, "tot": tot},
				"out": {"point": d.point, "pass": d["pass"], "dont": d.dont}})
	w.write_case("decide", SRC, items)

	items = []
	var t = _table()
	for k in ["pass", "dont", "", "PASS", "don't", "pass ", "come", "field", "roll"]:
		items.append({"id": "legal %s" % JSON.stringify(k), "in": {"kind": k}, "out": {"legal": t.legal(k)}})
	t.free()
	w.write_case("legal", SRC, items)

	items = []
	var bases: Array = []
	for rx in [0.0, PI * 0.5, PI, -PI * 0.5]:
		for rz in [0.0, PI * 0.5, PI, -PI * 0.5]:
			bases.append(Basis.from_euler(Vector3(rx, 0.3, rz)))
	for k in 300:
		bases.append(Basis.from_euler(Vector3(g.randf() * TAU, g.randf() * TAU, g.randf() * TAU)))
	for k in 60:   # around the 15 degree cocked limit
		var tilt := deg_to_rad(g.randf_range(13.0, 17.0))
		bases.append(Basis.from_euler(Vector3(tilt if k % 2 == 0 else 0.0, g.randf() * TAU, 0.0 if k % 2 == 0 else tilt)))
	for k in 40:   # a scaled basis (normalized() inside)
		var b := Basis.from_euler(Vector3(g.randf() * TAU, g.randf() * TAU, g.randf() * TAU)).scaled(Vector3(0.3, 2.0, 1.5))
		bases.append(b)
	for i in bases.size():
		var b: Basis = bases[i]
		items.append({"id": "up_face#%d" % i, "in": {"x": _v(b.x), "y": _v(b.y), "z": _v(b.z)}, "out": {"face": Craps.up_face(b)}})
	w.write_case("up_face", SRC, items)

	items = []
	for k in 100:
		t = _table()
		var ops: Array = []
		for m in g.randi_range(0, 10):
			var op := [g.randi_range(1, 4), "pass" if g.randf() < 0.5 else "dont", g.randi_range(10, 100)]
			ops.append(op)
			t.on_bet(op[0], op[1], op[2])
		var st: Dictionary = t._state()
		var mine: Array = []
		for pid in range(1, 5):
			var p := FakeP.new()
			p.peer_id = pid
			mine.append(t.my_state(p).craps_mine)
		items.append({"id": "bets#%d" % k, "in": {"ops": ops},
			"out": {"bets": _rows(t.bets), "totals": st.bets, "mine": mine}})
		t.free()
	w.write_case("bets", SRC, items)

	items = []
	for k in 150:
		t = _table()
		t.point = [0, 0, 4, 5, 6, 8, 9, 10][g.randi_range(0, 7)]
		t.shooter = g.randi_range(0, 3)
		var rows: Array = []
		for m in g.randi_range(0, 6):
			var b := {"pid": g.randi_range(1, 4), "kind": "pass" if g.randf() < 0.6 else "dont", "amt": g.randi_range(10, 500)}
			rows.append([b.pid, b.kind, b.amt])
			t.bets.append(b)
		var last: Array = []
		for m in g.randi_range(0, 9):
			last.append(g.randi_range(2, 12))
		t.last_rolls = last.duplicate()
		var start := {"point": t.point, "shooter": t.shooter, "bets": rows, "last": last}
		var rolls: Array = []
		var steps: Array = []
		for r in g.randi_range(1, 8):
			var by := g.randi_range(1, 4)
			var f1 := g.randi_range(1, 6)
			var f2 := g.randi_range(1, 6)
			rolls.append([by, f1, f2])
			t.casino.settles = []
			t._rolled(by, f1, f2)
			steps.append({"point": t.point, "msg": t.msg, "led": t.led, "last": t.last_rolls.duplicate(),
				"shooter": t.shooter, "settles": t.casino.settles, "bets": _rows(t.bets)})
		var totals: Array = []
		for tot in range(2, 13):
			totals.append(int(t.st.totals.get(tot, 0)))
		items.append({"id": "rolls#%d" % k, "in": {"start": start, "rolls": rolls},
			"out": {"steps": steps, "totals": totals, "rolls": t.st.rolls}})
		t.free()
	w.write_case("rolls", SRC, items)
