extends RefCounted
## Golden cases: Team Line Tower Wars' minimap and its hover (team_line_tower_wars.gd _map_data: the street, each open
## yard's patio and lawn (a gold edge for yours, else its team colour), the towers, the pests, the other kids, you;
## _ui_map_hover: a yard's team, flamingos, pests in / at the gate). C#: port/core/TowerWars/TltwRules.Map.cs; tests:
## port/tests/TowerWars/TltwMapTests.cs. On the tltw_rules cut script with tltw_view's seeded client, pests drawn (_cv)
## and kids (players_by_peer, FakeMe). Out: the map (Rect2 [x, y, w, h], Vector2 [x, y], Color [r, g, b, a]) and hovers.

const TV = preload("res://tools/port_export/tltw_view.gd")
const TR = preload("res://tools/port_export/tltw_rules.gd")
const TM = preload("res://tools/port_export/tltw_more.gd")
const LM = preload("res://tools/port_export/ltw_map.gd")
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
	g.seed = 4444
	var items: Array = []
	for n in 50:
		var o = S.new()
		var inp: Dictionary = tv._client(g, o, n)
		o._cv = {}
		var pests: Array = []
		for p in g.randi_range(0, 8):
			var nd := Node3D.new()
			nd.position = Vector3(g.randf_range(-100, 100), 0, g.randf_range(-14, 14))
			var k: int = g.randi_range(0, S.CREEPS.size() - 1)
			o._cv[p] = {"n": nd, "k": k}
			pests.append([k, nd.position.x, nd.position.z])
		o.game.players_by_peer = {}
		var kids: Array = []
		var pids: Array = o._cs.me.keys()
		pids.append(o.Net.me_id)
		for pid in pids:
			if g.randf() < 0.6 and not o.game.players_by_peer.has(pid):
				var b = S.FakeMe.new()
				b.peer_id = pid
				b.team = g.randi_range(-1, 2)
				b.global_position = Vector3(g.randf_range(-100, 100), 1, g.randf_range(-14, 14))
				o.game.players_by_peer[pid] = b
				kids.append([pid, b.team, b.global_position.x, b.global_position.z])
		var d: Dictionary = o._map_data()
		var hs: Array = []
		var xs: Array = []
		var lanes: Array = o._cs.get("lanes", {}).keys()
		for q in 6:
			var x := g.randf_range(-120, 120)
			if q < 3 and not lanes.is_empty():
				x = o._lane_x(lanes[g.randi_range(0, lanes.size() - 1)]) + g.randf_range(-5, 5)
			xs.append(x)
			hs.append(LM._m(o._ui_map_hover(Vector2(x, 0))))
		for p in o._cv:
			(o._cv[p].n as Node).free()
		items.append({"id": "client#%d" % n, "in": {"client": inp, "pests": pests, "kids": kids, "hover_x": xs}, "out": {"map": LM._m(d), "hover": hs}})
	w.write_case("map", SRC, items)
