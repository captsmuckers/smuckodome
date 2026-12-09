extends RefCounted
## Golden cases: games/deadline/grid.gd and the grid helpers of games/deadline/floor.gd (C#:
## port/core/Deadline/Grid.cs, Floor.cs; tests: port/tests/Deadline/DeadlineGridTests.cs). Card L1-36 (57b).

const Floor = preload("res://games/deadline/floor.gd")
const Grid = preload("res://games/deadline/grid.gd")
const SRC := "games/deadline/grid.gd"
const SRC_F := "games/deadline/floor.gd"


func _pt(g: RandomNumberGenerator) -> Array:
	# whole/half metres often (edges and centres), otherwise any point, a bit past the grid on every side
	match g.randi_range(0, 3):
		0:
			return [float(g.randi_range(-42, 42)), float(g.randi_range(-33, 23))]
		1:
			return [g.randi_range(-42, 42) + 0.5, g.randi_range(-33, 23) + 0.5]
		_:
			return [snappedf(g.randf_range(-42.0, 42.0), 0.001), snappedf(g.randf_range(-33.0, 23.0), 0.001)]


func _doors(g: RandomNumberGenerator, n_doors: int) -> Array:
	var out: Array = []
	for d in n_doors:
		if g.randf() < 0.5:
			out.append(d)
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 6061
	var items: Array
	var n_doors: int = Floor.DOORS.size() + 1

	# floor.gd helpers
	items = []
	for k in 500:
		var p := _pt(g)
		items.append({"id": "pt#%d" % k, "in": {"x": p[0], "z": p[1]},
			"out": {"cell": Floor.cell_at(p[0], p[1]), "room": Floor.room_at(p[0], p[1])}})
	for c in range(0, Floor.W * Floor.H, 7):
		var v: Vector2 = Floor.center(c)
		items.append({"id": "center %d" % c, "in": {"c": c}, "out": {"center": [v.x, v.y]}})
	items.append({"id": "blocks", "in": {"blocks": true}, "out": {"blocks": Floor.blocks()}})
	w.write_case("floor", SRC_F, items)

	# the grid as built
	var gr = Grid.new()
	items = [{"id": "build", "in": {}, "out": {"room": Array(gr.room), "open": Array(gr.open), "door_edges": gr.door_edges}}]
	w.write_case("build", SRC, items)

	# set_door sequences: the open bits afterwards
	items = []
	for k in 12:
		var gd = Grid.new()
		var ops: Array = []
		for j in g.randi_range(1, 40):
			var d := g.randi_range(0, n_doors - 1)
			var o := g.randf() < 0.6
			ops.append([d, o])
			gd.set_door(d, o)
		var wk: Array = []
		for c in [0, 100, 1000, 1500, 2000, 2400, 2500, 3000, 3700, 4000, Floor.cell_at(0.5, 18.5)]:
			wk.append(gd.walkable(c))
		items.append({"id": "doors#%d" % k, "in": {"ops": ops}, "out": {"open": Array(gd.open), "walkable": wk, "walkable_neg": gd.walkable(-1)}})
	w.write_case("doors", SRC, items)

	# bfs from sources with some doors open
	items = []
	for k in 8:
		var gd = Grid.new()
		var opened := _doors(g, n_doors) if k > 0 else []
		for d in opened:
			gd.set_door(d, true)
		var src: Array = []
		for j in g.randi_range(0, 4) if k != 1 else 0:
			var p := _pt(g)
			src.append(Floor.cell_at(p[0], p[1]))
		if k == 2:
			src = [-1, Floor.cell_at(0.5, 0.5), Floor.cell_at(0.5, 0.5)]
		items.append({"id": "bfs#%d" % k, "in": {"doors": opened, "sources": src}, "out": Array(gd.bfs(src))})
	w.write_case("bfs", SRC, items)

	# downhill on fields from bfs
	items = []
	for k in 40:
		var gd = Grid.new()
		var opened := _doors(g, n_doors) if k % 4 != 0 else []
		for d in opened:
			gd.set_door(d, true)
		var src: Array = []
		for j in g.randi_range(1, 3):
			var p := _pt(g)
			src.append(Floor.cell_at(p[0], p[1]))
		var dist: PackedInt32Array = gd.bfs(src)
		var pts: Array = []
		var got: Array = []
		for j in 40:
			var p := _pt(g)
			pts.append(p)
			var v: Vector2 = gd.downhill(dist, p[0], p[1])
			got.append([v.x, v.y])
		items.append({"id": "downhill#%d" % k, "in": {"doors": opened, "sources": src, "points": pts}, "out": got})
	w.write_case("downhill", SRC, items)

	# slide
	items = []
	for k in 40:
		var gd = Grid.new()
		var opened := _doors(g, n_doors) if k % 3 != 0 else []
		for d in opened:
			gd.set_door(d, true)
		var ops: Array = []
		var got: Array = []
		for j in 40:
			var p := _pt(g)
			var dx: float = snappedf(g.randf_range(-1.2, 1.2), 0.001) if j % 5 != 0 else [0.0, 1.0, -1.0, 0.7, -0.7][j / 5 % 5]
			var dz: float = snappedf(g.randf_range(-1.2, 1.2), 0.001) if j % 7 != 0 else [0.0, 1.0, -1.0, 0.5][j / 7 % 4]
			var use_default := j % 2 == 0
			var margin: float = 0.3 if use_default else snappedf(g.randf_range(0.0, 0.5), 0.01)
			ops.append([p[0], p[1], dx, dz, margin, use_default])
			var v: Vector2 = gd.slide(p[0], p[1], dx, dz) if use_default else gd.slide(p[0], p[1], dx, dz, margin)
			got.append([v.x, v.y])
		items.append({"id": "slide#%d" % k, "in": {"doors": opened, "ops": ops}, "out": got})
	w.write_case("slide", SRC, items)
