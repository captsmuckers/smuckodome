extends RefCounted
## Golden cases: Line Tower Wars' drag box (line_tower_wars.gd 3040-3066 _ui_pick_box: your gadgets inside the screen
## rectangle; the group is the most common kind + level, ties to the later group unless it's a sprinkler, at most
## MANY_MAX). C#: port/core/TowerWars/LtwRules.Box.cs; tests: port/tests/TowerWars/LtwBoxTests.cs. On the ltw_build
## cut script with ltw_card's seeded client and a fake top-down camera (screen = world x / z x scale + offset; behind past
## a z): the projection is Unity's job, so each case lists the cells inside the box (by the same fake camera) and the
## C# side is handed that set. Out: _sel and _many.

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
	g.seed = 3040
	var o = S.new()
	var items: Array = []
	for n in 60:
		var inp: Dictionary = lc._client(g, o, n)
		var nl: int = o._cl.size()
		o.n_lanes = nl
		inp.merge({"my_lane": o.my_lane, "cel": o._cel, "tier": o._tier, "tier_seen": o._tier_seen.keys()})
		var qs: Array = []
		for q in 6:
			var cam = o.fake_cam
			cam.sc = g.randf_range(4.0, 30.0)
			cam.off = Vector2(g.randf_range(-400, 1200), g.randf_range(-200, 800))
			cam.behind_z = g.randf_range(-15.0, 15.0) if g.randf() < 0.3 else 99.0
			var a := Vector2(g.randf_range(0, 1280), g.randf_range(0, 720))
			var r := Rect2(a, Vector2.ZERO).expand(Vector2(g.randf_range(0, 1280), g.randf_range(0, 720)))
			if q == 0:
				r = Rect2(-99999, -99999, 199998, 199998)   # (everything)
			var inside: Array = []
			var li: int = o._my_lane()
			if li >= 0:
				for c in S.COLS * S.ROWS:
					var wp: Vector3 = o._w(li, S.cell_center(c), 0.3)
					if not cam.is_position_behind(wp) and r.has_point(cam.unproject_position(wp)):
						inside.append(c)
			o._sel = 5
			o._many = [1, 2]
			o._ui_pick_box(r)
			qs.append({"inside": inside, "sel": o._sel, "many": o._many.duplicate()})
		items.append({"id": "client#%d" % n, "in": {"client": inp, "q": qs.map(func(x): return x.inside)},
			"out": {"sel": qs.map(func(x): return x.sel), "many": qs.map(func(x): return x.many)}})
	w.write_case("box", SRC, items)
