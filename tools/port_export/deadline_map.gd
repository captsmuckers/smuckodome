extends RefCounted
## Golden cases: the pure parts of games/deadline/minimap.gd (C#: port/core/Deadline/MinimapPlan.cs; test:
## port/tests/Deadline/DeadlineMapTests.cs). Card P4-DL-02 (for P4-DL-09).
##   plan:  bake_plan / _wall / _fill (minimap.gd:119-160): the 480 x 312 floor-plan image as rows of runs
##          [colour index, length]; colour index 0 = transparent, 1 COL_FLOOR, 2 COL_BLOCK, 3 COL_WALL, 4 COL_WINDOW.
##   xform: xform / to_map / on_disc (minimap.gd:320-336) for both views, random centres, yaws, sizes and points.
##   zeds:  _zed_positions (minimap.gd:340-351) from a server table (the client branch reads scene nodes: engine).
## minimap.gd extends Control and names the Net autoload: _cut.gd lifts the real functions into a RefCounted
## with `view`, `yaw`, `center` and `size` as plain vars.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/deadline/minimap.gd"
const SRC := "games/deadline/minimap.gd"
const COLS := ["COL_FLOOR", "COL_BLOCK", "COL_WALL", "COL_WINDOW"]


class FakeCrowd:
	var z := {}


func run(w) -> void:
	var c = Cut.new()
	var body: String = c.cut(PATH, {
		"consts": ["PX", "SIZE", "RANGE", "BIG_PX", "COL_FLOOR", "COL_BLOCK", "COL_WALL", "COL_WINDOW"],
		"funcs": ["bake_plan", "_wall", "_fill", "_zed_positions", "xform", "to_map", "on_disc"]})
	var head := "extends RefCounted\nconst Floor = preload(\"res://games/deadline/floor.gd\")\nenum { SMALL, BIG, HIDDEN }\n" \
		+ "var view := SMALL\nvar center := Vector2.ZERO\nvar yaw := 0.0\nvar size := Vector2(140, 140)\n"
	var scr: GDScript = c.build("deadline_map", [head, body])
	if scr == null:
		return
	var m = scr.new()
	var consts: Dictionary = scr.get_script_constant_map()

	# plan
	var img: Image = scr.bake_plan()
	var cols: Array = [Color(0, 0, 0, 0)]
	for nm in COLS:
		cols.append(consts[nm])
	var codes: Array = []   # each colour as the RGBA8 image stores it
	var one := Image.create(1, 1, false, Image.FORMAT_RGBA8)
	for col in cols:
		one.set_pixelv(Vector2i.ZERO, col)
		codes.append(one.get_pixel(0, 0).to_rgba32())
	var rows: Array = []
	for y in img.get_height():
		var runs: Array = []
		var cur := -9
		var n := 0
		for x in img.get_width():
			var px := img.get_pixel(x, y)
			var k := -1
			for i in cols.size():
				if px.to_rgba32() == int(codes[i]):
					k = i
					break
			if k == cur:
				n += 1
			else:
				if n > 0:
					runs.append([cur, n])
				cur = k
				n = 1
		runs.append([cur, n])
		rows.append({"id": "row %d" % y, "in": {"y": y}, "out": {"runs": runs}})
	rows.push_front({"id": "size", "in": {"size": true}, "out": {"w": img.get_width(), "h": img.get_height()}})
	w.write_case("plan", SRC, rows)

	# xform
	var g := RandomNumberGenerator.new()
	g.seed = 5940
	var items: Array = []
	for k in 200:
		m.view = 1 if k % 3 == 0 else 0
		m.center = Vector2(snappedf(g.randf_range(-40.0, 40.0), 0.01), snappedf(g.randf_range(-31.0, 17.0), 0.01))
		m.yaw = snappedf(g.randf_range(-PI, PI), 0.001) if k % 5 != 0 else 0.0
		m.size = Vector2(140, 140) if k % 2 == 0 else Vector2(float(g.randi_range(300, 700)), float(g.randi_range(200, 500)))
		var pts: Array = []
		var outs: Array = []
		for j in 6:
			var p: Vector2 = m.center + Vector2(snappedf(g.randf_range(-30.0, 30.0), 0.01), snappedf(g.randf_range(-30.0, 30.0), 0.01))
			pts.append([p.x, p.y])
			var q: Vector2 = m.to_map(p)
			outs.append([q.x, q.y, m.on_disc(p)])
		var t: Transform2D = m.xform()
		items.append({"id": "xf#%d" % k, "in": {"view": m.view, "center": [m.center.x, m.center.y], "yaw": m.yaw,
			"size": [m.size.x, m.size.y], "points": pts},
			"out": {"xform": [t.x.x, t.x.y, t.y.x, t.y.y, t.origin.x, t.origin.y], "points": outs}})
	w.write_case("xform", SRC, items)

	# zeds (server table)
	items = []
	for k in 10:
		var cr := FakeCrowd.new()
		var ids: Array = []
		for j in g.randi_range(0, 6):
			var id: int = g.randi_range(1, 500)
			cr.z[id] = {"x": snappedf(g.randf_range(-40.0, 40.0), 0.01), "y": 0.0, "z": snappedf(g.randf_range(-31.0, 17.0), 0.01)}
			ids.append([id, cr.z[id].x, cr.z[id].z])
		var got: Array = []
		for v in scr._zed_positions(cr):
			got.append([v.x, v.y])
		items.append({"id": "zeds#%d" % k, "in": {"z": ids}, "out": {"pos": got}})
	w.write_case("zeds", SRC, items)
