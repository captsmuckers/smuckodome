extends RefCounted
## Golden cases: Team Line Tower Wars view text and command card (P4-TW-23, 24). C#: port/core/TowerWars/TltwRules.View*.cs,
## TltwRules.Card*.cs; tests: port/tests/TowerWars/TltwView*Tests.cs, TltwCard*Tests.cs. On the tltw_rules exporter's cut
## script and tltw_more's match set-up. The client side comes from a seeded match: _cs = _client_state(), _occ from the towers
## ([L, ci, k, lvl, owner yard, busy]), my pid (Net.my_id) and body team (_me), the HUD's placing, _sel / _many, _tier,
## _tier_seen, _cur_view, the pad flag, and work_left (the engine's clock: a table here).
##   rows:     TOWER_COL per kind, CREEP_COL, HOA_COL.
##   tips:     _tower_tip(k, lvl) for every kind and level; pest_tip(k, hp); tower_tip(key) on seeded matches.
##   build / research / tower / group / sends / hoa: the card functions.
## Colors are written [r, g, b, a]; int-keyed dictionaries as [key, value] pairs.

const TR = preload("res://tools/port_export/tltw_rules.gd")
const TM = preload("res://tools/port_export/tltw_more.gd")
const SRC := "scripts/modes/team_line_tower_wars.gd"

var tr = null
var tm = null
var S = null


func run(w) -> void:
	tr = TR.new()
	if not tr._build():
		return
	S = tr.S
	tm = TM.new()
	tm.tr = tr
	tm.S = S
	var g := RandomNumberGenerator.new()
	g.seed = 1515
	_rows(w)
	_tips(w, g)
	for case in ["build", "research", "tower", "group", "sends", "hoa"]:
		_case(w, g, case)


static func _j(v):
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Array:
		return (v as Array).map(func(x): return _j(x))
	if v is Dictionary:
		var o := {}
		for k in v:
			o[k] = _j(v[k])
		return o
	return v


func _rows(w) -> void:
	var items: Array = []
	for k in S.TOWERS.size():
		items.append({"id": "kind %d" % k, "in": {"k": k}, "out": {"col": _j(S.TOWER_COL[k])}})
	items.append({"id": "colors", "in": {"k": -1}, "out": {"creep": _j(S.CREEP_COL), "hoa": _j(S.HOA_COL)}})
	w.write_case("rows", SRC, items)


## A seeded match and its client side; returns the input form.
func _client(g: RandomNumberGenerator, o, n: int) -> Dictionary:
	var open: Array = []
	while open.is_empty():
		open = tm._setup(g, o, n, "view")
	for L in open:
		o.slots[L].kit = 0
	o._cs = o._client_state()
	o._occ = {}
	o.work_lefts = {}
	for key in o.towers:
		var tw: Dictionary = o.towers[key]
		o._occ[key] = [tw.L, tw.ci, tw.k, tw.lvl, tw.os, tw.busy]
		if int(tw.busy) != 0:
			o.work_lefts[key] = g.randf_range(0.0, 4.0)
	var pids: Array = o._cs.me.keys()
	o.Net.me_id = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.9 else 777
	o.me_body = null
	if g.randf() < 0.8:
		o.me_body = S.FakeMe.new()
		o.me_body.peer_id = o.Net.me_id
		o.me_body.team = g.randi_range(0, 1)
	o._ui.placing = -1
	o._sel = -1
	o._many = []
	o._tier = g.randi_range(0, 2)
	o._tier_seen = {0: true}
	if g.randf() < 0.5:
		o._tier_seen[1] = true
	o._cur_view = -1
	o.pad_on = false
	var inp: Dictionary = tm._input(o, open)
	inp["cs"] = TM._cs_json(o._cs)
	inp["occ"] = TR._pairs(o._occ)
	inp["my_id"] = o.Net.me_id
	inp["body"] = [] if o.me_body == null else [o.me_body.peer_id, o.me_body.team]
	inp["tier"] = o._tier
	inp["tier_seen"] = o._tier_seen.keys()
	inp["work_left"] = TR._pairs(o.work_lefts)
	return inp


func _tips(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for k in S.TOWERS.size():
		var lines: Array = []
		for lvl in range(1, 6):
			lines.append(o._tower_tip(k, lvl))
		items.append({"id": "tower %d" % k, "in": {"op": "tower", "k": k}, "out": lines})
	for k in S.CREEPS.size():
		for hp in [1.0, 0.37, 0.0]:
			items.append({"id": "pest %d %s" % [k, hp], "in": {"op": "pest", "k": k, "hp": hp}, "out": _j(o.pest_tip(k, hp))})
	for n in 40:
		var inp := _client(g, o, n)
		var keys: Array = o._occ.keys()
		var q: Array = []
		var outs: Array = []
		for j in mini(6, keys.size()):
			var key: int = keys[g.randi_range(0, keys.size() - 1)]
			q.append(key)
			outs.append(_j(o.tower_tip(key)))
		inp["op"] = "occ"
		inp["q"] = q
		items.append({"id": "occ %d" % n, "in": inp, "out": outs})
	w.write_case("tips", SRC, items)


func _case(w, g: RandomNumberGenerator, case: String) -> void:
	var o = S.new()
	var out_items: Array = []
	for n in 40:
		var inp := _client(g, o, n)
		var qs: Array = []
		var outs: Array = []
		var mine: Array = o._cs.me.get(o.Net.me_id, [])
		for q in 6:
			var items: Array = []
			items.resize(12)
			var gold: int = [0, 30, 150, 600, 5000][g.randi_range(0, 4)]
			var args := {"gold": gold}
			var port := {}
			match case:
				"build":
					o._ui.placing = -1 if g.randf() < 0.3 else S.LtwHud.A_BUILD + g.randi_range(0, 5)
					args.placing = o._ui.placing
					port = o._card_build(items, gold)
				"research":
					port = o._card_research(items, gold, mine)
				"tower", "group":
					var keys: Array = o._occ.keys()
					if keys.is_empty():
						continue
					var key: int = keys[g.randi_range(0, keys.size() - 1)]
					o._sel = key
					args.sel = key
					var my_l: int = int(mine[3]) if mine.size() > 3 else g.randi_range(-1, 15)
					args.my_l = my_l
					if case == "tower":
						port = o._card_tower(items, gold, my_l, o.me_body)
					else:
						var many: Array = [key]
						for k2 in keys:
							if k2 != key and k2 / S.N == key / S.N and o._occ[k2][2] == o._occ[key][2] and o._occ[k2][3] == o._occ[key][3]:
								many.append(k2)
						if g.randf() < 0.3:
							many.append(keys[g.randi_range(0, keys.size() - 1)])
						o._many = many
						args.many = many
						port = o._card_group(items, gold, my_l, o.me_body)
				"sends":
					o._tier = g.randi_range(0, 2)
					o.pad_on = g.randf() < 0.4
					o._cur_view = [-1, S.LtwHud.A_SEND + g.randi_range(0, 4), 20][g.randi_range(0, 2)]
					var L: int = g.randi_range(0, 15)
					args.merge({"tier": o._tier, "pad": o.pad_on, "cur_view": o._cur_view, "L": L})
					port = o._card_sends(items, L, gold, mine)
					qs.append(args)
					outs.append({"tabs": _j(o._tier_tabs()), "items": _j(items), "port": _j(port)})
					continue
				"hoa":
					var t := g.randi_range(0, 1)
					o._cur_view = [-1, S.LtwHud.A_HOA + g.randi_range(0, 3), 20][g.randi_range(0, 2)]
					args.merge({"t": t, "cur_view": o._cur_view})
					port = o._card_hoa(items, t, gold, o._cs.team[t])
			qs.append(args)
			outs.append({"items": _j(items), "port": _j(port)})
		inp["q"] = qs
		out_items.append({"id": "%s %d" % [case, n], "in": inp, "out": outs})
	w.write_case(case, SRC, out_items)
