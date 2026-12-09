extends RefCounted
## Golden cases: scripts/lobby/casino/lounge.gd rules (C#: port/core/Casino/LoungeRules.cs,
## tests: port/tests/Casino/LoungeRulesTests.cs). Card L1-39 lounge (no gambling: seats and the jukebox).
##   consts: SIT_UP, SIT_BACK, STAND_OUT, SEAT_H, JUKE_GAP; every seat's kind, yaw (degrees) and seat height; seat_count.
##   look:   _look(from, to) on seeded points.
##   juke:   next_song / tick sequences (the jukebox cooldown) with a fake casino.
##   sit:    sit_down(p, i) decisions on random states (seat, seated, busy, taken, moving over) with a fake casino.
## Left out (geometry): seat positions and stand-out offsets, seat_xf, stand_spot, facing_of, play_zone.

const Lounge = preload("res://scripts/lobby/casino/lounge.gd")
const SRC := "scripts/lobby/casino/lounge.gd"


class FakeBtn:
	extends RefCounted
	var inside := {}
	func in_of(_pid) -> Dictionary:
		return {}
	func drop(_pid) -> void:
		pass


class FakeP:
	extends RefCounted
	var peer_id := 0
	var vehicle = null
	var knocked := 0.0


class FakeCasino:
	extends RefCounted
	var seats := {}
	var taken := {}       # seat idx -> FakeP
	var sit_ok := true
	var stood: Array = []
	func seated_in(_tid, i):
		return taken.get(i, null)
	func stand(p, _quiet := false) -> void:
		stood.append(p.peer_id)
	func sit(_p, _tid, _i, _xf) -> bool:
		return sit_ok
	func pressed_of(_pid) -> int:
		return 0


func _table():
	var t = Lounge.new()
	t.casino = FakeCasino.new()
	t.btn = FakeBtn.new()
	return t


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 7575
	var items: Array

	var seats: Array = []
	for s in Lounge.seats():
		seats.append([s.kind, float(s.yaw), float(s.h)])
	items = [{"id": "consts", "in": {}, "out": {"sit_up": Lounge.SIT_UP, "sit_back": Lounge.SIT_BACK, "stand_out": Lounge.STAND_OUT,
		"seat_h": [Lounge.SEAT_H.stool, Lounge.SEAT_H.club, Lounge.SEAT_H.booth], "juke_gap": Lounge.JUKE_GAP,
		"seats": seats, "seat_count": Lounge.seat_count()}}]
	w.write_case("consts", SRC, items)

	items = []
	for k in 100:
		var a := Vector3(g.randf_range(-20, 20), 0, g.randf_range(-20, 30))
		var b: Vector3 = Vector3(g.randf_range(-20, 20), 0, g.randf_range(-20, 30)) if k > 3 else a + [Vector3(1, 0, 0), Vector3(0, 0, 1), Vector3(-1, 0, 0), Vector3(0, 0, -1)][k]
		items.append({"id": "look#%d" % k, "in": {"from": [a.x, a.y, a.z], "to": [b.x, b.y, b.z]}, "out": {"yaw": Lounge._look(a, b)}})
	w.write_case("look", SRC, items)

	items = []
	var t = _table()
	for k in 40:
		t._juke_cd = 0.0
		var ops: Array = []
		var outs: Array = []
		for m in 25:
			if g.randf() < 0.4:
				var r: String = t.next_song(1)
				ops.append(["next"])
				outs.append([r, t._juke_cd])
			else:
				var dt: float = [0.016666666666666666, 0.5, 1.0, 2.5, 7.0][g.randi_range(0, 4)]
				t.tick(dt)
				ops.append(["tick", dt])
				outs.append(["", t._juke_cd])
		items.append({"id": "juke#%d" % k, "in": {"ops": ops}, "out": {"steps": outs}})
	w.write_case("juke", SRC, items)

	items = []
	for k in 200:
		t.free()
		t = _table()
		var p := FakeP.new()
		p.peer_id = 3
		var i := g.randi_range(-2, Lounge.seat_count() + 1)
		var seated: String = ["", "", "lounge", "poker"][g.randi_range(0, 3)]
		if seated != "":
			t.casino.seats[3] = {"tid": seated, "idx": 0}
		var taken := g.randf() < 0.3
		if taken and i >= 0:
			var o := FakeP.new()
			o.peer_id = 9
			t.casino.taken[i] = o
		var busy := g.randi_range(0, 3)   # 1 = in a vehicle, 2 = knocked
		if busy == 1:
			p.vehicle = FakeP.new()
		elif busy == 2:
			p.knocked = 1.5
		t.casino.sit_ok = g.randf() < 0.8
		var r: String = t.sit_down(p, i)
		items.append({"id": "sit#%d" % k, "in": {"i": i, "seated": seated, "taken": taken, "busy": busy, "sit_ok": t.casino.sit_ok},
			"out": {"r": r, "moved": t.casino.stood.size() > 0, "sync_t": t._sync_t}})
	t.free()
	w.write_case("sit", SRC, items)
