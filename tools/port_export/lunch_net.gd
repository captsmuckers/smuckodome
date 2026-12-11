extends RefCounted
## Golden cases: scripts/modes/lunch_wars.gd's client state on the wire (4360-4594: _pack_slow, _pack_fast with its
## per-recipient deltas and keyframes, _c_slow, _c_fast, _cl_rebuild). The real functions run on a subclass of the mode
## whose engine lookups (players, _me_record, _truck_back, _pieces_up) return the case's values; a second instance
## decodes the bytes, as a remote client would.
## C#: port/core/LunchWars/LunchNet.cs, tests: port/tests/LunchWars/LunchNetTests.cs.

const SRC := "scripts/modes/lunch_wars.gd"


class Probe extends "res://scripts/modes/lunch_wars.gd":
	var t_players: Array = []
	var t_me := {}
	var t_truck := 0.0
	var t_pieces := [0, 0]

	func players() -> Array:
		return t_players

	func _me_record(_pid: int) -> Dictionary:
		return t_me

	func _truck_back() -> float:
		return t_truck

	func _pieces_up(t: int) -> int:
		return t_pieces[t]


func _bytes(b: PackedByteArray) -> Array:
	return Array(b)


func _me(g: RandomNumberGenerator) -> Dictionary:
	if g.randf() < 0.2:
		return {}
	var rd: Array = []
	for i in 4:
		rd.append(snappedf(g.randf_range(0.0, 900.0), 0.01))
	var ird: Array = []
	for i in 6:
		ird.append(0.0 if g.randf() < 0.5 else snappedf(g.randf_range(0.0, 900.0), 0.01))
	return {"w": g.randi_range(-20, 70000), "inc": g.randi_range(0, 300), "en": g.randi_range(0, 300), "emx": g.randi_range(50, 300),
		"rk": [g.randi_range(0, 4), g.randi_range(0, 4), g.randi_range(0, 4), g.randi_range(0, 3)], "pts": g.randi_range(0, 20),
		"rd": rd, "ird": ird, "xp": g.randi_range(0, 100), "ch": g.randi_range(0, 2), "chp": g.randi_range(0, 100),
		"bb": snappedf(g.randf_range(0.0, 900.0), 0.01), "bbc": g.randi_range(0, 70000), "home": g.randi_range(0, 1),
		"pet": [g.randi_range(0, 9), g.randi_range(0, 3), g.randi_range(0, 100)]}


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2727
	var items: Array = []
	for c in 40:
		var enc := Probe.new()
		var dec := Probe.new()
		var npl: int = [0, 1, 2, 6, 12][c % 5]
		var pids: Array = []
		for i in npl:
			pids.append(-900 - i if g.randf() < 0.3 else g.randi_range(2, 2000000000))
		var players: Array = []
		for pid in pids:
			players.append({"peer_id": pid})
		enc.t_players = players
		enc.t_truck = 0.0 if g.randf() < 0.4 else snappedf(g.randf_range(0.0, 900.0), 0.01)
		enc.t_pieces = [g.randi_range(0, 40), g.randi_range(0, 40)]
		enc.lunch_state = [g.randi_range(0, 3), g.randi_range(0, 3)]
		enc.chest_q = [[[], []], [[], []]]
		for t in 2:
			for lane in 2:
				for k in [0, 1, 3, 300][g.randi_range(0, 3)]:
					enc.chest_q[t][lane].append([0])
		enc.boss_at = [[snappedf(g.randf_range(0.0, 900.0), 0.01), 0.0], [snappedf(g.randf_range(0.0, 900.0), 0.01), snappedf(g.randf_range(0.0, 7000.0), 0.01)]]
		var tw := [[], []]
		for t in 2:
			for i in enc.TOWERS.size():
				tw[t].append(-1 if g.randf() < 0.25 else g.randi_range(1, 100))
		var kids := {}
		for pid in pids:
			var it: Array = []
			var st: Array = []
			for i in 6:
				it.append(0 if g.randf() < 0.4 else g.randi_range(1, 40))
				st.append(0 if it[i] == 0 else g.randi_range(0, 300))
			kids[pid] = {"h": g.randi_range(-1, 9), "t": g.randi_range(0, 1), "lv": g.randi_range(1, 25), "k": g.randi_range(0, 300),
				"d": g.randi_range(0, 300), "a": g.randi_range(0, 300), "it": it, "st": st, "nw": g.randi_range(0, 255) * 50}
		enc._clock = snappedf(g.randf_range(0.0, 900.0), 0.01)
		enc.time_left = snappedf(g.randf_range(-5.0, 1500.0), 0.01)
		enc.team_kos = [g.randi_range(0, 400), g.randi_range(0, 400)]
		enc._wave_at = snappedf(g.randf_range(0.0, 900.0), 0.01)
		enc._waves = g.randi_range(0, 300)
		enc._recess = g.randf() < 0.3
		enc._cs = {"tw": tw, "kids": kids, "hp": {}, "nap": {}, "fl": {}}
		var clk0: float = enc._clock
		var slow := enc._pack_slow()
		dec._c_slow(slow)
		var steps: Array = []
		var steps_in: Array = []
		for s in 6:
			var hp := {}
			var nap := {}
			var fl := {}
			for pid in pids:
				if g.randf() < 0.5:
					hp[pid] = g.randi_range(0, 99)
				if g.randf() < 0.3:
					nap[pid] = g.randi_range(1, 400)
				if g.randf() < 0.4:
					fl[pid] = g.randi_range(1, 127)
			if s > 0 and g.randf() < 0.5:
				hp = enc._cs.hp.duplicate()   # (nothing changed: the delta is empty)
				nap = enc._cs.nap.duplicate()
				fl = enc._cs.fl.duplicate()
			enc._cs.hp = hp
			enc._cs.nap = nap
			enc._cs.fl = fl
			enc.t_me = _me(g)
			var key: bool = s % 4 == 0
			var to := 77
			var fast := enc._pack_fast(to, key)
			dec._c_fast(fast)
			steps_in.append({"hp": hp, "nap": nap, "fl": fl, "me": enc.t_me, "key": key})
			steps.append({"fast": _bytes(fast), "cs": dec._cs.duplicate(true)})
			enc._clock = snappedf(enc._clock + 0.25, 0.01)
		items.append({"id": "state#%d (%d kids)" % [c, npl], "in": {"players": pids, "truck": enc.t_truck, "pieces": enc.t_pieces, "ls": enc.lunch_state,
			"q": [[enc.chest_q[0][0].size(), enc.chest_q[0][1].size()], [enc.chest_q[1][0].size(), enc.chest_q[1][1].size()]],
			"boss": enc.boss_at, "tw": tw, "kids": kids, "clk": clk0, "tl": enc.time_left, "kos": enc.team_kos,
			"wave": enc._wave_at, "wn": enc._waves, "recess": enc._recess, "steps": steps_in},
			"out": {"slow": _bytes(slow), "steps": steps}})
		enc.free()
		dec.free()
	w.write_case("wire", SRC, items)

	# Short and broken frames: the decoders' guards (nothing changes) and a truncated kid list.
	items = []
	for n in [0, 5, 14, 26, 27, 40]:
		var b := PackedByteArray()
		b.resize(n)
		for i in n:
			b[i] = (i * 37 + 11) % 256
		var dec := Probe.new()
		dec._c_slow(b)
		var slow_ok := not dec._cl_slow.is_empty()
		var dec2 := Probe.new()
		dec2._c_fast(b)
		var fast_ok := not dec2._cl_fast.is_empty()
		items.append({"id": "bytes(%d)" % n, "in": {"b": _bytes(b)}, "out": {"slow_ok": slow_ok, "slow": dec._cl_slow.duplicate(true), "fast_ok": fast_ok, "fast": dec2._cl_fast.duplicate(true)}})
		dec.free()
		dec2.free()
	w.write_case("frames", SRC, items)
