extends RefCounted
## Golden cases: Line Tower Wars' command card (P4-TW-14). C#: port/core/TowerWars/LtwCard*.cs; tests:
## port/tests/TowerWars/LtwCard*Tests.cs. On the ltw_build exporter's cut script (tools/port_export/ltw_build.gd), with the
## client side set from seeded yards: _cl rows, _vis_kinds / _vis_lvls / _vis_busy, my lane, the HUD's placing, _sel /
## _many, _page, _tier, _tier_seen, _cur_view, the pad flag, _cel, and work_left (the engine's clock: a table here).
##   build:    _card_build(items, gold)        research: _card_research(items, gold, me)
##   tower:    _card_tower(items, gold, li, c)  group:    _card_group(items, gold, li)
##   sends:    _n_of, _tier_tabs, _card_sends(items, gold, tgt, me)
## Out: the 12 items (null = empty) and the portrait; colors are written [r, g, b, a].

const LB = preload("res://tools/port_export/ltw_build.gd")
const SRC := "scripts/modes/line_tower_wars.gd"

var lb = null
var S = null


func run(w) -> void:
	lb = LB.new()
	if not lb._build():
		return
	S = lb.S
	var g := RandomNumberGenerator.new()
	g.seed = 1414
	for case in ["build", "research", "tower", "group", "sends"]:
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


func _client(g: RandomNumberGenerator, o, n: int) -> Dictionary:
	var nl := g.randi_range(2, 4)
	var inp: Dictionary = lb._setup_pests(g, o, n, nl, 0, [0.1, 0.25, 0.4][n % 3])
	var C: Array = S.CREEPS
	o._vis_kinds = []
	o._vis_lvls = []
	o._vis_busy = []
	o._cl = []
	o.work_lefts = {}
	for L in o.lanes:
		o._vis_kinds.append(L.kinds.duplicate())
		o._vis_lvls.append(L.lvls.duplicate())
		o._vis_busy.append(L.busy.duplicate())
		var stock: Array = []
		var rf: Array = []
		for k in C.size():
			stock.append(g.randi_range(0, int(C[k].stock)))
			rf.append(g.randi_range(0, 100))
		var res: Array = []
		var left: Array = []
		for s in 5:
			var st: int = [0, 0, 1, 2][g.randi_range(0, 3)]
			res.append(st)
			left.append(g.randi_range(1, 20) if st == 1 else 0)
		o._cl.append([L.pid, L.name, L.lives, L.alive, int(L.gold), g.randi_range(10, 90), g.randi_range(-1, nl - 1), g.randi_range(0, 900), stock, rf,
			L.towers.size(), res, left, L.race])
		for c in L.towers:
			if L.busy[c] != 0:
				o.work_lefts[L.i * 1000 + c] = g.randf_range(0.0, 4.0)
	o.my_lane = g.randi_range(0, nl - 1)
	o._cel = [0, g.randi_range(0, 900), g.randi_range(500, 1500)][g.randi_range(0, 2)]
	o._hud.placing = -1
	o._sel = -1
	o._many = []
	o._page = 0
	o._tier = g.randi_range(0, 2)
	o._tier_seen = {0: true}
	if g.randf() < 0.5:
		o._tier_seen[1] = true
	o._cur_view = -1
	o.pad_on = false
	var wl: Array = []
	for key in o.work_lefts:
		wl.append([key, o.work_lefts[key]])
	return {"lanes": o.lanes.map(func(L): return LB._lane_in(L)), "cl": o._cl.duplicate(true), "work_left": wl}


func _case(w, g: RandomNumberGenerator, case: String) -> void:
	var o = S.new()
	var items_out: Array = []
	for n in 50:
		var inp := _client(g, o, n)
		var qs: Array = []
		var outs: Array = []
		for q in 6:
			var items: Array = []
			items.resize(12)
			var gold: int = [0, 40, 150, 600, 5000][g.randi_range(0, 4)]
			var li: int = o.my_lane
			var port := {}
			var args := {"gold": gold}
			match case:
				"build":
					o._hud.placing = -1 if g.randf() < 0.3 else S.LtwHud.A_BUILD + g.randi_range(0, 6)
					args.placing = o._hud.placing
					port = o._card_build(items, gold)
				"research":
					port = o._card_research(items, gold, o._cl[li])
				"tower", "group":
					var owned: Array = o.lanes[li].towers.keys()
					if owned.is_empty():
						continue
					var c: int = owned[g.randi_range(0, owned.size() - 1)]
					o._sel = c
					args.c = c
					if case == "tower":
						port = o._card_tower(items, gold, li, c)
					else:
						var many: Array = [c]
						for c2 in owned:
							if c2 != c and o._vis_kinds[li][c2] == o._vis_kinds[li][c] and o._vis_lvls[li][c2] == o._vis_lvls[li][c]:
								many.append(c2)
						if g.randf() < 0.3:
							many.append(owned[g.randi_range(0, owned.size() - 1)])
						o._many = many
						args.many = many
						port = o._card_group(items, gold, li)
				"sends":
					o._tier = g.randi_range(0, 2)
					o._cel = g.randi_range(0, 900)
					o.pad_on = g.randf() < 0.4
					o._cur_view = [-1, S.LtwHud.A_SEND + g.randi_range(0, 4), 20][g.randi_range(0, 2)]
					var tgt: int = g.randi_range(-1, o.lanes.size() - 1)
					args.merge({"tier": o._tier, "cel": o._cel, "pad": o.pad_on, "cur_view": o._cur_view, "tgt": tgt})
					port = o._card_sends(items, gold, tgt, o._cl[li])
					args.tabs = true
					outs.append({"tabs": _j(o._tier_tabs()), "n_of": range(S.CREEPS.size()).map(func(k): return S._n_of(k)), "items": _j(items), "port": _j(port)})
					qs.append(args)
					continue
			qs.append(args)
			outs.append({"items": _j(items), "port": _j(port)})
		inp["my_lane"] = o.my_lane
		inp["cel"] = o._cel
		inp["tier"] = o._tier
		inp["tier_seen"] = o._tier_seen.keys()
		inp["q"] = qs
		items_out.append({"id": "%s %d" % [case, n], "in": inp, "out": outs})
	w.write_case(case, SRC, items_out)
