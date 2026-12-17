extends RefCounted
## Golden cases: Team Line Tower Wars' build ghost (team_line_tower_wars.gd 2826-2844 ghost_problem, 2557-2569
## _client_can_build, 2781-2786 _key_at: why a tower can't go on a cell, client side). C#: port/core/TowerWars/
## TltwRules.Ghost.cs; tests: port/tests/TowerWars/TltwGhostTests.cs. On the tltw_rules cut script with tltw_view's seeded
## client, the pests drawn (_cv: kind, where), keys (open yards' cells, built ones, right by a pest) and kinds; and world
## points for _key_at.
## Out: the reasons ("" = fine) and the keys.

const TV = preload("res://tools/port_export/tltw_view.gd")
const TR = preload("res://tools/port_export/tltw_rules.gd")
const TM = preload("res://tools/port_export/tltw_more.gd")
const SRC := "scripts/modes/team_line_tower_wars.gd"


func run(w) -> void:
	var tv = TV.new()
	tv.tr = TR.new()
	if not tv.tr._build():
		return
	tv.S = tv.tr.S
	tv.tm = TM.new()
	tv.tm.tr = tv.tr
	tv.tm.S = tv.S
	var S = tv.S
	var g := RandomNumberGenerator.new()
	g.seed = 2826
	var items: Array = []
	for n in 40:
		var o = S.new()
		var inp: Dictionary = tv._client(g, o, n)
		var lanes: Array = o._cs.get("lanes", {}).keys()
		o._cv = {}
		var pests: Array = []
		for p in g.randi_range(0, 10):
			var L: int = lanes[g.randi_range(0, lanes.size() - 1)] if not lanes.is_empty() else 0
			var v: Vector2 = o._cell_xz(L, g.randi_range(0, S.N - 1))
			var pos := Vector3(v.x + g.randf_range(-0.8, 0.8), 0.0, v.y + g.randf_range(-0.8, 0.8))
			var nd := Node3D.new()
			nd.position = pos
			var k: int = g.randi_range(0, S.CREEPS.size() - 1)
			o._cv[p] = {"n": nd, "k": k}
			pests.append([k, pos.x, pos.z])
		var qs: Array = []
		var outs: Array = []
		var occ: Array = o._occ.keys()
		for q in 12:
			var key: int
			var r := g.randi_range(0, 3)
			if r == 0 and not occ.is_empty():
				key = occ[g.randi_range(0, occ.size() - 1)]
			elif r == 1 and not pests.is_empty():
				var pk: Array = pests[g.randi_range(0, pests.size() - 1)]
				key = o._key_at(Vector3(pk[1], 0, pk[2]))
				if key < 0:
					key = 0
			else:
				var L: int = lanes[g.randi_range(0, lanes.size() - 1)] if not lanes.is_empty() and g.randf() < 0.9 else g.randi_range(0, 2 * S.MAX_LANES - 1)
				key = L * S.N + g.randi_range(0, S.N - 1)
			var k: int = g.randi_range(0, S.TOWERS.size() - 1)
			qs.append({"key": key, "k": k})
			outs.append(o.ghost_problem(key, k))
		var ats: Array = []
		var keys: Array = []
		for q in 10:
			var x := g.randf_range(-130.0, 130.0)
			var z := g.randf_range(-20.0, 14.0)
			if q < 4 and not lanes.is_empty():
				var v: Vector2 = o._cell_xz(lanes[g.randi_range(0, lanes.size() - 1)], g.randi_range(0, S.N - 1))
				x = v.x + g.randf_range(-0.9, 0.9)
				z = v.y + g.randf_range(-0.9, 0.9)
			ats.append([x, z])
			keys.append(o._key_at(Vector3(x, 0, z)))
		for p in o._cv:
			(o._cv[p].n as Node).free()
		items.append({"id": "client#%d" % n, "in": {"client": inp, "pests": pests, "q": qs, "at": ats}, "out": {"why": outs, "key": keys}})
	w.write_case("ghost", SRC, items)
