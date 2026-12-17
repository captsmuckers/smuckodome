extends RefCounted
## Golden cases: Line Tower Wars' minimap and its hover (line_tower_wars.gd _map_data: the yards, their send boards,
## the gadgets, the pests, the other kids, you; _ui_map_hover: a yard's lives / income / pests coming / target).
## C#: port/core/TowerWars/LtwRules.Map.cs; tests: port/tests/TowerWars/LtwMapTests.cs. On the ltw_build cut script with
## ltw_card's seeded client, pests drawn (_cv), kids (players_by_peer, FakeBody), my id and a lane-of-pid table
## (_lane_of_pid is the server's; the map's swapped to map_lanes). Out: the map (Rect2 [x, y, w, h], Vector2 [x, y],
## Color [r, g, b, a]) and the hovers.

const LB = preload("res://tools/port_export/ltw_build.gd")
const LC = preload("res://tools/port_export/ltw_card.gd")
const SRC := "scripts/modes/line_tower_wars.gd"


static func _m(v):
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Rect2:
		return [v.position.x, v.position.y, v.size.x, v.size.y]
	if v is Vector2:
		return [v.x, v.y]
	if v is Array:
		return (v as Array).map(func(x): return _m(x))
	if v is Dictionary:
		var o := {}
		for k in v:
			o[k] = _m(v[k])
		return o
	return v


func run(w) -> void:
	var lc = LC.new()
	lc.lb = LB.new()
	if not lc.lb._build():
		return
	lc.S = lc.lb.S
	var S = lc.S
	var g := RandomNumberGenerator.new()
	g.seed = 3333
	var o = S.new()
	var items: Array = []
	var hov: Array = []
	for n in 50:
		var inp: Dictionary = lc._client(g, o, n)
		var nl: int = o._cl.size()
		o.n_lanes = nl if g.randf() < 0.95 else 0
		inp.merge({"my_lane": o.my_lane, "cel": o._cel, "tier": o._tier, "tier_seen": o._tier_seen.keys()})
		for i in nl:
			if g.randf() < 0.2:
				o._cl[i][3] = false
		inp["cl"] = o._cl.duplicate(true)
		o._cc = []
		for i in nl:
			var row: Array = []
			for k in S.CREEPS.size():
				row.append(g.randi_range(0, 4) if g.randf() < 0.2 else 0)
			o._cc.append(row)
		o.Net.me_id = g.randi_range(1, 9)
		o.map_lanes = {}
		var lanes_of: Array = []
		for pid in range(1, 10):
			if g.randf() < 0.7:
				o.map_lanes[pid] = g.randi_range(0, max(0, nl - 1))
				lanes_of.append([pid, o.map_lanes[pid]])
		o._cv = {}
		var pests: Array = []
		for p in g.randi_range(0, 8):
			var nd := Node3D.new()
			nd.position = Vector3(g.randf_range(-60, 60), 0, g.randf_range(-14, 14))
			var k: int = g.randi_range(0, S.CREEPS.size() - 1)
			o._cv[p] = {"n": nd, "k": k}
			pests.append([k, nd.position.x, nd.position.z])
		o.game.players_by_peer = {}
		var kids: Array = []
		for pid in range(1, 10):
			if g.randf() < 0.5:
				var b = S.FakeBody.new()
				b.global_position = Vector3(g.randf_range(-60, 60), 1, g.randf_range(-14, 14))
				o.game.players_by_peer[pid] = b
				kids.append([pid, b.global_position.x, b.global_position.z])
		var d: Dictionary = o._map_data()
		var hs: Array = []
		var xs: Array = []
		for q in 6:
			var x := g.randf_range(-70, 70)
			if q < 3 and nl > 0:
				x = S.lane_x(g.randi_range(0, nl - 1), nl) + g.randf_range(-6, 6)
			if q == 5 and nl > 0:   # (exactly between two yards: round() goes away from zero)
				x = S.lane_x(g.randi_range(0, nl - 1), nl) + S.SPACING * 0.5 * (1 if g.randf() < 0.5 else -1)
			xs.append(x)
			hs.append(_m(o._ui_map_hover(Vector2(x, g.randf_range(-10, 10)))))
		for p in o._cv:
			(o._cv[p].n as Node).free()
		items.append({"id": "client#%d" % n, "in": {"client": inp, "n_lanes": o.n_lanes, "cc": o._cc, "me_id": o.Net.me_id, "lanes_of": lanes_of,
			"pests": pests, "kids": kids, "hover_x": xs}, "out": {"map": _m(d), "hover": hs}})
	w.write_case("map", SRC, items)
