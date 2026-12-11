extends RefCounted
## Golden cases: the casino bet keypad and button ids (P4-CAS-08). C#: port/core/Casino/Keypad.Rules.cs,
## ButtonRules.cs, Keypad.cs; tests: port/tests/Casino/KeypadRulesTests.cs, KeypadTests.cs.
##   apply:     keypad.gd apply(v, k, lo, hi, chips) + valid(result, lo, hi, chips) over every key id (and odd ones).
##   place_of:  buttons.gd place_of(bid) over real and odd button ids.
##   session:   seeded sessions on a REAL Keypad (fake buttons node and table): on_key / used / value / ok / handles;
##              after every op the result and the server state (pend, typing) as [pid, value] pairs in order.

const Keypad = preload("res://scripts/lobby/casino/keypad.gd")
const Buttons = preload("res://scripts/lobby/casino/buttons.gd")
const SRC := "scripts/lobby/casino/keypad.gd"

const ODD_KEYS := ["k", "kx", "k12", "k+5", "k-3", "k 5", "k5 ", "k007", "K5", "p", "pMIN ", "pq", "spin", "", "k٣"]


class FakeBtn:
	var keypads := {}
	var mirrored := 0
	func mirror(_pid: int, _kp) -> void:
		mirrored += 1


class FakeTable:
	var id := "m3"


func _all_keys() -> Array:
	var out: Array = []
	for e in Keypad.KEYS + Keypad.PRESETS:
		out.append(e[1])
	return out + ODD_KEYS


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 6061
	var keys := _all_keys()
	var items: Array = []
	for n in 1500:
		var lo: int = [1, 5, 10, 25, 100][g.randi_range(0, 4)]
		var hi: int = lo * [1, 10, 25, 100][g.randi_range(0, 3)]
		var chips: int = [0, lo - 1, lo, hi, hi + 1, g.randi_range(0, hi * 3), g.randi_range(0, 2000000)][g.randi_range(0, 6)]
		var v: int = [0, lo, hi, g.randi_range(0, hi), g.randi_range(0, 99)][g.randi_range(0, 4)]
		var k: String = keys[n % keys.size()] if n < keys.size() * 4 else keys[g.randi_range(0, keys.size() - 1)]
		var r: int = Keypad.apply(v, k, lo, hi, chips)
		items.append({"id": "apply %d %s" % [n, k], "in": {"v": v, "k": k, "lo": lo, "hi": hi, "chips": chips},
			"out": {"v": r, "valid": Keypad.valid(r, lo, hi, chips), "valid_in": Keypad.valid(v, lo, hi, chips)}})
	w.write_case("apply", SRC, items)

	items = []
	for bid in ["s2.hit", "m1.k5", "spin", "k5", "led.", "s.hit", "S2.hit", "s22.play", "ab1.x", "a1b.x", "z0.", ".x", "s2", "s2..x",
			"m10.pALL", "x9.k000", "é1.x", "s-1.x", "a1.b.c", "q99999.z", "", "1a.x", "s٣.x"]:
		items.append({"id": "place_of %s" % bid, "in": {"bid": bid}, "out": Buttons.place_of(bid)})
	w.write_case("place_of", "scripts/lobby/casino/buttons.gd", items)

	items = []
	for sess in 30:
		var pre: String = ["m3.", "s0.", "s5.", "", "tbl."][sess % 5]
		var lo: int = [10, 1, 25][sess % 3]
		var hi: int = lo * [25, 10, 100][(sess / 3) % 3]
		var start: int = clampi(lo * 2, lo, hi)
		var kp = Keypad.new(FakeBtn.new(), FakeTable.new(), pre, lo, hi, start)
		var ops: Array = []
		for step in 60:
			var pid: int = [1, 2, 7, 1000001][g.randi_range(0, 3)]
			var r := g.randf()
			var op: Array
			var res = null
			if r < 0.7:
				var k: String = keys[g.randi_range(0, keys.size() - 1)] if g.randf() < 0.9 else ["kC", "k000"][g.randi_range(0, 1)]
				var chips: int = [0, lo, hi, g.randi_range(0, hi * 2), 1000000][g.randi_range(0, 4)]
				op = ["key", pid, pre + k, chips]
				kp.on_key(pid, pre + k, chips)
			elif r < 0.8:
				op = ["used", pid]
				kp.used(pid)
			elif r < 0.9:
				var chips: int = g.randi_range(0, hi * 2)
				op = ["ok", pid, chips]
				res = [kp.value(pid), kp.ok(pid, chips)]
			else:
				var bid: String = (pre if g.randf() < 0.7 else "zz.") + keys[g.randi_range(0, keys.size() - 1)]
				op = ["handles", bid]
				res = kp.handles(bid)
			ops.append({"op": op, "res": res, "pend": _pairs(kp.pend), "typing": kp.typing.keys()})
		kp.btn.keypads.clear()   # (the keypad registers itself on the buttons node: break the cycle)
		items.append({"id": "session %d" % sess, "in": {"pre": pre, "lo": lo, "hi": hi, "start": start, "ops": ops.map(func(x): return x.op)},
			"out": ops.map(func(x): return {"res": x.res, "pend": x.pend, "typing": x.typing})})
	w.write_case("session", SRC, items)


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out
