extends RefCounted
## Golden cases: Line Tower Wars' build ghost (line_tower_wars.gd 2958-2984 ghost_problem + 2146-2149 _would_block: why a
## gadget can't go on a cell, client side). C#: port/core/TowerWars/LtwRules.Ghost.cs; tests:
## port/tests/TowerWars/LtwGhostTests.cs. On the ltw_build cut script with ltw_card's seeded client, the pests drawn
## (_cv: their kind and where they stand), a lane, a cell and a kind; some cells next to pests, the gate cells, full yards.
## Out: the reason ("" = fine).

const LB = preload("res://tools/port_export/ltw_build.gd")
const LC = preload("res://tools/port_export/ltw_card.gd")
const SRC := "scripts/modes/line_tower_wars.gd"


func run(w) -> void:
	var lc = LC.new()
	lc.lb = LB.new()
	if not lc.lb._build():
		return
	lc.S = lc.lb.S
	var S = lc.S
	var g := RandomNumberGenerator.new()
	g.seed = 2958
	var o = S.new()
	var items: Array = []
	for n in 40:
		var inp: Dictionary = lc._client(g, o, n)
		inp.merge({"my_lane": o.my_lane, "cel": o._cel, "tier": o._tier, "tier_seen": o._tier_seen.keys()})
		var nl: int = o._cl.size()
		o.n_lanes = nl
		o._cv = {}
		var pests: Array = []
		for p in g.randi_range(0, 12):
			var li: int = g.randi_range(0, nl - 1)
			var k: int = g.randi_range(0, S.CREEPS.size() - 1)
			var c: int = g.randi_range(0, S.COLS * S.ROWS - 1)
			var cc: Vector2 = S.cell_center(c)
			var pos := Vector3(S.lane_x(li, nl) + cc.x + g.randf_range(-0.6, 0.6), 0.0, cc.y + g.randf_range(-0.6, 0.6))
			var nd := Node3D.new()
			nd.position = pos
			o._cv[p] = {"n": nd, "k": k}
			pests.append([k, pos.x, pos.z])
		var qs: Array = []
		var outs: Array = []
		for q in 12:
			var li: int = g.randi_range(0, nl - 1)
			var c: int = [g.randi_range(0, S.COLS * S.ROWS - 1), S.ENTRY, S.EXIT, g.randi_range(0, S.COLS * S.ROWS - 1)][g.randi_range(0, 3)]
			if q < 3 and not pests.is_empty():   # (right next to a pest)
				var pk: Array = pests[g.randi_range(0, pests.size() - 1)]
				li = 0
				for i in nl:
					if absf(pk[1] - S.lane_x(i, nl)) < absf(pk[1] - S.lane_x(li, nl)):
						li = i
				c = S.cell_at(pk[1] - S.lane_x(li, nl), pk[2])
				if c < 0:
					c = 0
			var k: int = g.randi_range(1, S.TOWERS.size() - 1)
			qs.append({"li": li, "c": c, "k": k})
			outs.append(o.ghost_problem(li, c, k))
		for p in o._cv:
			(o._cv[p].n as Node).free()
		items.append({"id": "client#%d" % n, "in": {"client": inp, "n_lanes": nl, "pests": pests, "q": qs}, "out": {"why": outs}})
	w.write_case("ghost", SRC, items)
