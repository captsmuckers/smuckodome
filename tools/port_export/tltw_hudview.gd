extends RefCounted
## Golden cases: Team Line Tower Wars' HUD view (team_line_tower_wars.gd 3216-3297 _view + 3300-3305 _send_from_client:
## the dictionary ui/ltw_hud.gd show_view draws). C#: port/core/TowerWars/TltwRules.View.cs; tests:
## port/tests/TowerWars/TltwHudViewTests.cs. On the tltw_rules cut script with the real card functions and tltw_view's
## seeded client (_cs, _occ, my id, the body), plus the HOA page / research page, the selection, and where the body stands
## (a teammate's yard: the sends go from there).
## Out: the view (colors [r, g, b, a]).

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
	g.seed = 3216
	var items: Array = []
	for n in 50:
		var o = S.new()
		var inp: Dictionary = tv._client(g, o, n)
		for q in 4:
			o._page = 1 if g.randf() < 0.25 else 0
			o._tpage = 1 if g.randf() < 0.25 else 0
			o._sel = -1
			o._many = []
			var keys: Array = o._occ.keys()
			if not keys.is_empty() and g.randf() < 0.4:
				o._sel = keys[g.randi_range(0, keys.size() - 1)]
				o._many = [o._sel]
				if g.randf() < 0.4:
					o._many.append(keys[g.randi_range(0, keys.size() - 1)])
			var x := 0.0
			if o.me_body != null:
				x = [0.0, -40.0, 40.0, g.randf_range(-120.0, 120.0)][g.randi_range(0, 3)]
				o.me_body.global_position = Vector3(x, 0, 0)
			o._ui.placing = -1 if g.randf() < 0.6 else S.LtwHud.A_BUILD + g.randi_range(0, 4)
			var args := {"page": o._page, "tpage": o._tpage, "sel": o._sel, "many": o._many.duplicate(), "x": x, "placing": o._ui.placing,
				"lane_at": o._lane_at(x) if o.me_body != null else -9}
			o._cs["el"] = [int(o._cs.get("el", 0)), 1200, 1199, 600, 0][g.randi_range(0, 4)]
			var fd: Array = []
			for k in g.randi_range(0, 4):
				fd.append([g.randi_range(0, 1), ["RED sent 6 gnomes", "BLUE bought a flamingo", "Doug's yard is overrun", "BLOCK PARTY!"][k]])
			o._cs["feed"] = fd
			var ci: Dictionary = inp.duplicate(true)
			ci["cs"] = TM._cs_json(o._cs)
			var pn := {}
			for pid in o._cs.me.keys():
				pn[pid] = o.pname_of(int(pid))
			pn[o.Net.me_id] = o.pname_of(int(o.Net.me_id))
			ci["names"] = TR._pairs(pn)   # (pname_of: people's names, "Bot " + a bot slot's)
			var v: Dictionary = o._view(o.me_body)
			items.append({"id": "client#%d q%d" % [n, q], "in": {"client": ci, "args": args}, "out": {"view": TV._j(v)}})
	w.write_case("view", SRC, items)
