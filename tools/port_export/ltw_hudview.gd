extends RefCounted
## Golden cases: Line Tower Wars' HUD view (line_tower_wars.gd 3285-3352 _view, the dictionary ui/ltw_hud.gd show_view
## draws: the top strip, the YARDS board, the portrait and the command card). C#: port/core/TowerWars/LtwRules.View.cs;
## tests: port/tests/TowerWars/LtwViewTests.cs. On the ltw_build exporter's cut script with the real card functions, the
## client set like ltw_card's (seeded yards) plus the income timer, rush, the pests coming per yard per kind, the lives
## the HUD last showed (a drop flashes "-N"), whether you have a body.
## Out: the view (colors [r, g, b, a]) and the flashes.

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
	g.seed = 3285
	var o = S.new()
	var items: Array = []
	var body := RefCounted.new()
	for n in 60:
		var inp: Dictionary = lc._client(g, o, n)
		var nl: int = o._cl.size()
		for i in nl:   # (bots' names: the target's lives bar drops "Bot ")
			if g.randf() < 0.35:
				o._cl[i][1] = "Bot " + str(o._cl[i][1])
		inp["cl"] = o._cl.duplicate(true)
		for q in 4:
			o._cit = g.randi_range(0, 12)
			o._crush = g.randf() < 0.25
			o._cel = [0, g.randi_range(0, 780), g.randi_range(780, 1500), 1300, 1200, 780, 1199][g.randi_range(0, 6)]
			o._cc = []
			for i in nl:
				var row: Array = []
				for k in S.CREEPS.size():
					row.append(g.randi_range(0, 4) if g.randf() < 0.15 else 0)
				o._cc.append(row)
			var li: int = [o.my_lane, o.my_lane, o.my_lane, -1, nl][g.randi_range(0, 4)]
			var p = body if g.randf() < 0.9 else null
			o._sel = -1
			o._many = []
			o._page = g.randi_range(0, 1)
			o._hud.placing = -1 if g.randf() < 0.6 else S.LtwHud.A_BUILD + g.randi_range(1, 5)
			o._hud.flashes = []
			if li >= 0 and li < nl:
				var owned: Array = o.lanes[li].towers.keys()
				if not owned.is_empty() and g.randf() < 0.4:
					o._sel = owned[g.randi_range(0, owned.size() - 1)]
					o._many = [o._sel]
					if g.randf() < 0.4 and owned.size() > 1:
						o._many.append(owned[g.randi_range(0, owned.size() - 1)])
				o._my_lives = [-1, int(o._cl[li][2]), int(o._cl[li][2]) + g.randi_range(1, 5)][g.randi_range(0, 2)]
			else:
				o._my_lives = -1
			var args := {"cit": o._cit, "crush": o._crush, "cel": o._cel, "cc": o._cc.duplicate(true), "li": li, "body": p != null, "sel": o._sel,
				"many": o._many.duplicate(), "page": o._page, "placing": o._hud.placing, "my_lives": o._my_lives, "tier": o._tier, "tier_seen": o._tier_seen.keys()}
			var v: Dictionary = o._view(p, li)
			var ci: Dictionary = inp.duplicate(true)
			ci.merge({"my_lane": o.my_lane, "cel": o._cel, "tier": o._tier, "tier_seen": o._tier_seen.keys()})
			items.append({"id": "client#%d q%d" % [n, q], "in": {"client": ci, "args": args},
				"out": {"view": LC._j(v), "flashes": o._hud.flashes.duplicate(), "my_lives": o._my_lives}})
	w.write_case("view", SRC, items)
