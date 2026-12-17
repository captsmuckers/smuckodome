extends RefCounted
## Golden cases: Team Line Tower Wars' drag box (team_line_tower_wars.gd 2908-2934 _ui_pick_box: your team's towers inside
## the screen rectangle; the group is the most common yard + kind + level, ties to the later group unless it's kind 0, at
## most MANY_MAX). C#: port/core/TowerWars/TltwRules.Box.cs; tests: port/tests/TowerWars/TltwBoxTests.cs. On the
## tltw_rules cut script with tltw_view's seeded client and a fake top-down camera; each case lists the keys inside the
## box (by the same fake camera), the C# side is handed that set. Out: _sel and _many.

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
	g.seed = 2908
	var items: Array = []
	for n in 60:
		var o = S.new()
		var inp: Dictionary = tv._client(g, o, n)
		var qs: Array = []
		for q in 6:
			var cam = o.fake_cam
			cam.sc = g.randf_range(2.0, 12.0)
			cam.off = Vector2(g.randf_range(-800, 1600), g.randf_range(-200, 800))
			cam.behind_z = g.randf_range(-15.0, 10.0) if g.randf() < 0.3 else 99.0
			var a := Vector2(g.randf_range(0, 1280), g.randf_range(0, 720))
			var r := Rect2(a, Vector2.ZERO).expand(Vector2(g.randf_range(0, 1280), g.randf_range(0, 720)))
			if q == 0:
				r = Rect2(-99999, -99999, 199998, 199998)
			var inside: Array = []
			for key in o._occ:
				var wp: Vector3 = o._cell_pos(key / S.N, key % S.N, 0.3)
				if not cam.is_position_behind(wp) and r.has_point(cam.unproject_position(wp)):
					inside.append(key)
			o._sel = 5
			o._many = [1, 2]
			o._ui_pick_box(r)
			qs.append({"inside": inside, "sel": o._sel, "many": o._many.duplicate()})
		items.append({"id": "client#%d" % n, "in": {"client": inp, "q": qs.map(func(x): return x.inside)},
			"out": {"sel": qs.map(func(x): return x.sel), "many": qs.map(func(x): return x.many)}})
	w.write_case("box", SRC, items)
