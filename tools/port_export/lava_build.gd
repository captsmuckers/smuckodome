extends RefCounted
## Golden cases: THE FLOOR IS LAVA builders, games/floor_is_lava/game.gd (card P4-FIL-01; C#: port/core/FloorIsLava/
## LavaBuild*.cs, tests: port/tests/FloorIsLava/LavaBuild*Tests.cs). What the tower is made of once the layout is known:
## every Build call (box / collider / cyl / model, in order, with its parent and its show/collide flags), every climb
## volume and hatch lid, the fixtures / climbs / routes / decoys records and the two hashes (layout_hash, built_hash).
##   prims   the primitives one call at a time (_blk .. _x_holds, _on_wall, _wall_at, _B, floor_of), seeded inputs   (FIL-04)
##   classic the classic rooms (_classic -> _f_garage .. _f_attic), theme th on floor k                         (FIL-05)
##   shell   _slab, _lids, _f_roof, _hits_hatch                                                               (FIL-06)
##   spans   _busy_on_back_wall + _free_spans on generated floors' records                                     (FIL-07)
##   tower   _build_layout(seed): seed 0 (classic) + the 20 lava_tower seeds; seed 0 + 3 seeds again dedicated   (FIL-07)
## Ops (one JSON array each):
##   ["box", par, size, pos, col, rot, collide]   ["collider", par, size, pos, yaw]   ["cyl", par, r, h, pos, col, rot, collide]
##   ["model", par, name, pos, fit, yaw, stretch]  ["climb", c, size, n, top] (_climb_vol)   ["lid", k, c, w, d] (_lids)
##   ["room", k, gen] (_room: walls / lamps, PC FIL-15)   ["dress", th, k, recs] (_dress: looks, PC FIL-18)
##   ["decor", k, theme, recs] (decor.gd on a generated floor, PC FIL-18)
## par: "root" (the mode), "f<k>" (floor k's node), "lid" (a hatch lid's hinge: pos is local to c + (0, -0.02, -d/2)).
## dedicated = Net.dedicated (no looks at all); otherwise a client with decor.gd (generated floors draw no boxes: show false).
## Floats: Vector3/Color are 32-bit (Tol.Float32 or exact through float casts); INF (a waypoint's "t") is the string "INF".
## Built from the real source with tools/port_export/_cut.gd + _fil_load.gd (procgen.gd needs the Reach shim).

const Cut = preload("res://tools/port_export/_cut.gd")
const FilLoad = preload("res://tools/port_export/_fil_load.gd")
const PATH := "res://games/floor_is_lava/game.gd"
const SRC := "games/floor_is_lava/game.gd"

const CONSTS := ["FH", "SLAB", "CLEAR", "TOPP", "NF", "HX", "HZ", "WALL_T", "ROOF_Y", "TANK_TOP", "FLOOR_COLS", "WALL_COLS",
	"SIDING", "HOLES", "OPEN_H", "PAUSES", "SURGE0", "SURGE_STEP", "SPARE_SAFE", "SURGE_MIN", "SURGE_MAX", "TOY"]
const MODE_CONSTS := ["GRASS", "ASPHALT", "WALL", "WOOD", "DARK_WOOD", "WHITE", "BLACK"]
const VARS := ["fixtures", "routes", "decoys", "climbs", "lids", "_fl", "_par", "tower_seed", "order", "holes", "layout",
	"layout_hash", "surge_k", "built_hash", "decor_ms", "_vis_k"]
const FUNCS := ["_B", "floor_of", "_build_layout", "_classic", "_commit", "_busy_on_back_wall", "_free_spans", "_hits_hatch",
	"_slab", "_lids", "_blk", "_plat", "_hang", "_wshelf", "_wshelf_at", "_tower", "_on_wall", "_deco", "_solid", "_climb_vol",
	"_wall_at", "_ladder", "_rope", "_holds", "_wp", "_go", "_jp", "_clmb", "_up", "_route", "_decoy", "_x_ladder", "_x_rope",
	"_x_holds", "_f_garage", "_f_kitchen", "_f_kids", "_f_laundry", "_f_living", "_f_library", "_f_attic", "_f_roof", "surge_for"]

const SHIMS := """
class FakeNet:
	var dedicated := false
	var lab := ""
	var lines: Array = []
	func log_line(s: String) -> void:
		lines.append(s)


class FakeBuild:
	var m = null
	func _init(mode) -> void:
		m = mode
	func box(parent, size: Vector3, pos: Vector3, color: Color, rot_deg := Vector3.ZERO, collide := true):
		m._x_op(["box", m._x_par(parent), size, pos, color, rot_deg, collide])
		return null
	func collider(parent, size: Vector3, pos: Vector3, yaw_deg := 0.0):
		m._x_op(["collider", m._x_par(parent), size, pos, yaw_deg])
		return null
	func cyl(parent, radius: float, height: float, pos: Vector3, color: Color, rot_deg := Vector3.ZERO, collide := true):
		m._x_op(["cyl", m._x_par(parent), radius, height, pos, color, rot_deg, collide])
		return null
	func model(parent, name: String, pos: Vector3, fit := Vector3.ZERO, yaw_deg := 0.0, stretch := false):
		m._x_op(["model", m._x_par(parent), name, pos, fit, yaw_deg, stretch])
		return null


class FakeDecor:
	var k := 0
	var th := 0
	var n := 0
	func _init(_par, k_: int, th_: int, _b: float, recs: Array, _h: Array, _hb: Array, _seed: int) -> void:
		k = k_
		th = th_
		n = recs.size()
	func piece(_r) -> void:
		pass
	func shell(m) -> void:
		m._x_op(["decor", k, th, n])
	func dress() -> void:
		pass
	func stats() -> Dictionary:
		return {}


var Net: FakeNet = FakeNet.new()
var Build = null
var Decor = FakeDecor
const Procgen = preload("user://port_export_fil/procgen.gd")   # (procgen.gd with _fil_load.gd's Reach shim: see _build)
const Seeded = preload("res://scripts/procgen/seeded.gd")
var OLD_LOOK := false
var _fronts: Array = []


func _apply_lids() -> void:   # (a client's lids; never reached: game is null)
	pass
var game = null
var _x_ops: Array = []


func _x_op(o: Array) -> void:
	_x_ops.append(o)


func _x_par(p) -> String:
	if p == self:
		return "root"
	var i := _fl.find(p)
	if i >= 0:
		return "f%d" % i
	return "lid"


func _room(k: int, gen := false) -> void:
	_x_op(["room", k, gen])


func _dress(th: int, k: int, recs: Array) -> void:
	_x_op(["dress", th, k, recs.size()])


func _x_setup(P, dedicated: bool) -> void:
	Build = FakeBuild.new(self)
	Net.dedicated = dedicated
	for k in NF + 1:
		var n := Node3D.new()
		n.name = "Floor%d" % k
		add_child(n)
		_fl.append(n)


## A clean slate (build_static's first lines; the classic tower's holes and order).
func _x_reset() -> void:
	for c in get_children():
		if not c in _fl:
			c.free()
	for f in _fl:
		for c in (f as Node).get_children():
			c.free()
	routes.clear()
	decoys.clear()
	climbs.clear()
	fixtures.clear()
	lids.clear()
	for k in NF + 1:
		routes.append([])
		decoys.append([])
	_par = self
	tower_seed = -1
	order = [0, 1, 2, 3, 4, 5, 6, 7]
	holes = HOLES.duplicate(true)
	layout = {}
	layout_hash = ""
	surge_k = []
	built_hash = ""
	_x_ops.clear()
"""

var S = null
var P = null


func _build() -> bool:
	var L = FilLoad.new()
	P = L.load_procgen()
	if P == null or L.err != "":
		printerr("port_export lava_build: %s: fix tools/port_export/_fil_load.gd" % L.err)
		return false
	var f := FileAccess.open(FilLoad.DIR.path_join("procgen.gd"), FileAccess.WRITE)   # (a const preload types its statics)
	f.store_string(P.source_code)
	f.close()
	P = load(FilLoad.DIR.path_join("procgen.gd"))
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_climb_vol": [["func _climb_vol(c: Vector3, size: Vector3, n: Vector3, top: float) -> void:\n",
			"func _climb_vol(c: Vector3, size: Vector3, n: Vector3, top: float) -> void:\n\t_x_op([\"climb\", c, size, n, top])\n"]],
		"_lids": [["\t\tvar sb := StaticBody3D.new()", "\t\t_x_op([\"lid\", k, c, w, d])\n\t\tvar sb := StaticBody3D.new()"]]}})
	var mode := c.cut("res://scripts/modes/mode.gd", {"consts": MODE_CONSTS})
	var pl := c.need(Cut.decl(FileAccess.get_file_as_string("res://scripts/entities/player.gd"), "const", "CLIMB_LAYER"), "player.gd CLIMB_LAYER")
	var player := "class PlayerScript:\n\t" + pl
	S = c.build("lava_build", ["extends Node3D", SHIMS, player, mode, body])
	return S != null


## Godot values -> JSON (Vector3 [x, y, z], Vector2 [x, y], Color [r, g, b, a], AABB / Rect2 [pos..., size...], INF "INF").
static func j(v):
	match typeof(v):
		TYPE_FLOAT:
			return "INF" if is_inf(v) else v
		TYPE_VECTOR2:
			return [v.x, v.y]
		TYPE_VECTOR3:
			return [v.x, v.y, v.z]
		TYPE_RECT2:
			return [v.position.x, v.position.y, v.size.x, v.size.y]
		TYPE_AABB:
			return [v.position.x, v.position.y, v.position.z, v.size.x, v.size.y, v.size.z]
		TYPE_COLOR:
			return [v.r, v.g, v.b, v.a]
		TYPE_ARRAY:
			var out: Array = []
			for x in v:
				out.append(j(x))
			return out
		TYPE_DICTIONARY:
			var d := {}
			for k in v:
				d[str(k)] = j(v[k])
			return d
		TYPE_OBJECT:
			return null
	return v


## The records a build made: fixtures, climbs, lids (c, size), routes and decoys per floor.
func _recs(m) -> Dictionary:
	var lids: Array = []
	for fl in m.lids:
		var o: Array = []
		for l in fl:
			o.append({"c": j(l.c), "size": j((l.cs as CollisionShape3D).shape.size)})
		lids.append(o)
	return {"fixtures": j(m.fixtures), "climbs": j(m.climbs), "routes": j(m.routes), "decoys": j(m.decoys), "lids": lids}


func _mk(dedicated: bool):
	var m = S.new()
	m._x_setup(P, dedicated)
	m._x_reset()
	return m


static func _r(g: RandomNumberGenerator, a: float, b: float) -> float:
	return snappedf(g.randf_range(a, b), 0.05)


static func _col(g: RandomNumberGenerator) -> Color:
	return Color(snappedf(g.randf(), 0.01), snappedf(g.randf(), 0.01), snappedf(g.randf(), 0.01))


static func _n(g: RandomNumberGenerator) -> Vector3:
	return [Vector3(0, 0, 1), Vector3(0, 0, -1), Vector3(1, 0, 0), Vector3(-1, 0, 0)][g.randi_range(0, 3)]


func run(w) -> void:
	if not _build():
		return
	_prims(w)
	_classic_case(w)
	_shell(w)
	var towers := _tower_seeds()
	_spans(w, towers)
	_towers(w, towers)


func _one(m, items: Array, id: String, fn: String, args: Array, dedicated: bool) -> void:
	m._x_reset()
	m._par = m._fl[args[0]] if args.size() > 0 and args[0] is int and args[0] >= 0 and args[0] <= 7 else m   # (a builder's floor node)
	var ret = m.callv(fn, args)
	var out := {"ret": j(ret), "ops": j(m._x_ops)}
	out.merge(_recs(m))
	items.append({"id": id, "in": {"fn": fn, "args": j(args), "dedicated": dedicated}, "out": out})


func _prims(w) -> void:
	var items: Array = []
	for dedicated in [false, true]:
		var m = _mk(dedicated)
		var g := RandomNumberGenerator.new()
		g.seed = 4101 if not dedicated else 4102
		var dn := "ded" if dedicated else "cl"
		var walls := ["n", "s", "w", "e"]
		for i in 12:
			var k := g.randi_range(0, 7)
			_one(m, items, "%s _blk %d" % [dn, i], "_blk", [k, _r(g, -12, 12), _r(g, -7, 7), _r(g, 0.3, 4), _r(g, 0.3, 3), _r(g, 0.5, 7),
				_col(g), [0.0, 0.3, _r(g, 0, 0.5)][i % 3], i % 4 != 3], dedicated)
		for fn in ["_plat", "_hang"]:
			for i in 6:
				var k := g.randi_range(0, 7)
				_one(m, items, "%s %s %d" % [dn, fn, i], fn, [k, _r(g, -12, 12), _r(g, -7, 7), _r(g, 0.5, 4), _r(g, 0.5, 3),
					_r(g, 1, 7), _col(g), i % 3 != 2], dedicated)
		for i in 8:
			_one(m, items, "%s _wshelf %d" % [dn, i], "_wshelf", [g.randi_range(0, 6), walls[i % 4], _r(g, -6, 6), _r(g, 1, 3),
				_r(g, 0.4, 1.2), _r(g, 1, 6.5), _col(g)], dedicated)
		for i in 8:
			var n := _n(g)
			_one(m, items, "%s _wshelf_at %d" % [dn, i], "_wshelf_at", [g.randi_range(0, 6), Vector3(_r(g, -12, 12), 0, _r(g, -7, 7)), n,
				_r(g, 1, 3), _r(g, 0.4, 1.2), _r(g, 1, 6.5), _col(g), i % 3 != 2], dedicated)
		for i in 8:
			_one(m, items, "%s _tower %d" % [dn, i], "_tower", [g.randi_range(0, 6), _r(g, -12, 12), _r(g, -7, 7), _r(g, 0.6, 1.4),
				_r(g, 0.4, 6.9), g.randi_range(0, 9), i % 3 != 2], dedicated)
		for i in 8:
			_one(m, items, "%s _on_wall %d" % [dn, i], "_on_wall", [walls[i % 4], _r(g, -7, 7), _r(g, 0, 1)], dedicated)
		for i in 8:
			var h: Array = HOLES_PICK(g)
			_one(m, items, "%s _wall_at %d" % [dn, i], "_wall_at", [h, walls[i % 4]], dedicated)
		for fn in ["_deco", "_solid"]:
			for i in 5:
				_one(m, items, "%s %s %d" % [dn, fn, i], fn, [g.randi_range(0, 7), Vector3(_r(g, 0.1, 3), _r(g, 0.02, 2), _r(g, 0.1, 3)),
					Vector3(_r(g, -12, 12), _r(g, 0, 8), _r(g, -7, 7)), _col(g)], dedicated)
		for i in 6:
			var c := Vector3(_r(g, -12, 12), _r(g, 0, 60), _r(g, -7, 7))
			_one(m, items, "%s _climb_vol %d" % [dn, i], "_climb_vol", [c, Vector3(_r(g, 0.3, 2), _r(g, 1, 9), _r(g, 0.3, 2)), _n(g),
				c.y + _r(g, 0.5, 5)], dedicated)
		for i in 8:
			var k := g.randi_range(0, 7)
			var n := _n(g)
			var args: Array = [k, Vector3(_r(g, -12, 12), 0, _r(g, -7, 7)), n, _r(g, 0, 4)]
			if i % 2 == 0:
				args.append_array([_col(g), _r(g, 4.5, 9.3), i % 4 != 2])
			_one(m, items, "%s _ladder %d" % [dn, i], "_ladder", args, dedicated)
		for i in 8:
			var args: Array = [g.randi_range(0, 7), _r(g, -12, 12), _r(g, -7, 7), _r(g, 0.5, 5)]
			if i % 2 == 0:
				args.append_array([_r(g, 5.5, 9.3), i % 4 == 0])
			_one(m, items, "%s _rope %d" % [dn, i], "_rope", args, dedicated)
		for i in 6:
			var args: Array = [g.randi_range(0, 7), Vector3(_r(g, -12, 12), 0, _r(g, -7, 7)), _n(g), _r(g, 0.8, 2.5), _r(g, 0, 5), _col(g)]
			if i % 2 == 0:
				args.append_array([_r(g, 5.5, 9.3), i % 3 != 2])
			_one(m, items, "%s _holds %d" % [dn, i], "_holds", args, dedicated)
		for i in 4:
			var k := g.randi_range(0, 7)
			_one(m, items, "%s _wp %d" % [dn, i], "_wp", [k, _r(g, -12, 12), _r(g, 0, 7), _r(g, -7, 7), ["go", "jump", "long", "x"][i],
				_n(g), Vector3(_r(g, -12, 12), _r(g, 0, 70), _r(g, -7, 7))], dedicated)
		for fn in ["_go", "_jp"]:
			for i in 3:
				_one(m, items, "%s %s %d" % [dn, fn, i], fn, [g.randi_range(0, 7), _r(g, -12, 12), _r(g, 0, 7), _r(g, -7, 7)], dedicated)
		for i in 6:
			var args: Array = [g.randi_range(0, 7), _r(g, -12, 12), _r(g, 0, 7), _r(g, -7, 7), _n(g), _r(g, 0, 4), _r(g, 4, 9.3)]
			if i % 2 == 0:
				args.append(Vector3(_r(g, -12, 12), _r(g, 0, 70), _r(g, -7, 7)))
			_one(m, items, "%s _clmb %d" % [dn, i], "_clmb", args, dedicated)
		for i in 3:
			_one(m, items, "%s _up %d" % [dn, i], "_up", [g.randi_range(0, 7), _r(g, -12, 12), _r(g, -7, 7)], dedicated)
		for i in 4:
			_one(m, items, "%s _decoy %d" % [dn, i], "_decoy", [g.randi_range(0, 7), "thing %d" % i, Vector3(_r(g, -12, 12), _r(g, 0, 7), _r(g, -7, 7)),
				i % 2 == 0], dedicated)
		for i in 7:
			var k := i
			var hi := g.randi_range(0, 2)
			_one(m, items, "%s _x_ladder %d" % [dn, i], "_x_ladder", [k, hi, walls[g.randi_range(0, 3)], _r(g, 0, 5), _r(g, 0, 5)] + ([_col(g)] if i % 2 == 0 else []), dedicated)
		for i in 7:
			_one(m, items, "%s _x_rope %d" % [dn, i], "_x_rope", [i, g.randi_range(0, 2), _r(g, 0.5, 6), _r(g, 0, 6)] + ([i % 4 == 0] if i % 2 == 0 else []), dedicated)
		for i in 7:
			_one(m, items, "%s _x_holds %d" % [dn, i], "_x_holds", [i, g.randi_range(0, 2), walls[g.randi_range(0, 3)], _r(g, 0.8, 2.5), _r(g, -1.5, 1.5),
				_r(g, 0, 5), _r(g, 0, 5), Vector2(_r(g, -12, 12), _r(g, -7, 7)), _col(g)], dedicated)
		for i in 12:
			_one(m, items, "%s _B %d" % [dn, i], "_B", [i - 2], dedicated)
			_one(m, items, "%s floor_of %d" % [dn, i], "floor_of", [_r(g, -3, 75)], dedicated)
		m.free()
	w.write_case("prims", SRC, items)


static func HOLES_PICK(g: RandomNumberGenerator) -> Array:
	return [_r(g, -11, 11), _r(g, -6.5, 6.5), _r(g, 1.2, 1.6), _r(g, 1.2, 1.6)]


## The classic rooms: theme th on its own floor (the classic tower) and on another (a generated floor's fallback),
## holes[k] = HOLES[th]. On a client and dedicated.
func _classic_case(w) -> void:
	var items: Array = []
	for dedicated in [false, true]:
		var m = _mk(dedicated)
		for th in 7:
			for k in ([th, (th + 3) % 7] if not dedicated else [th]):
				m._x_reset()
				m.holes[k] = m.HOLES[th].duplicate(true)
				m._par = m._fl[k]
				m._classic(th, k)
				var out := {"ops": j(m._x_ops)}
				out.merge(_recs(m))
				items.append({"id": "classic th=%d k=%d%s" % [th, k, " ded" if dedicated else ""], "in": {"th": th, "k": k, "dedicated": dedicated}, "out": out})
		m.free()
	w.write_case("classic", SRC, items)


## _slab (holes per floor, the classic and seeded random ones), _lids, _f_roof, _hits_hatch.
func _shell(w) -> void:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 4103
	for dedicated in [false, true]:
		var m = _mk(dedicated)
		for k in 7:
			for v in 2:
				m._x_reset()
				var hs: Array = m.HOLES[k].duplicate(true) if v == 0 else [HOLES_PICK(g), HOLES_PICK(g), HOLES_PICK(g)]
				m.holes[k] = hs
				var col := _col(g)
				m._slab(k, m._B(k) + m.FH, hs, col)
				m._lids(k)
				var out := {"ops": j(m._x_ops)}
				out.merge(_recs(m))
				var hh: Array = []
				for i in 8:
					var r := Rect2(_r(g, -12, 12), _r(g, -7, 7), _r(g, 0.1, 3), _r(g, 0.1, 3))
					hh.append([j(r), m._hits_hatch(k, r)])
				out["hits"] = hh
				items.append({"id": "shell k=%d v=%d%s" % [k, v, " ded" if dedicated else ""], "in": {"k": k, "holes": hs, "col": j(col), "dedicated": dedicated}, "out": out})
		m._x_reset()
		m._par = m._fl[7]
		m._f_roof(7)
		var out := {"ops": j(m._x_ops)}
		out.merge(_recs(m))
		items.append({"id": "roof%s" % (" ded" if dedicated else ""), "in": {"k": 7, "dedicated": dedicated}, "out": out})
		m.free()
	w.write_case("shell", SRC, items)


## seed 0 + lava_tower's 20 seeds (tools/port_export/lava_tower.gd: the same list, the same generator).
func _tower_seeds() -> Array:
	var g := RandomNumberGenerator.new()
	g.seed = 2609
	var seeds: Array = [1, 2, 3, 7, 42, 77, 1234, 99991, -5, 2147483648]
	for k in 10:
		seeds.append(g.randi_range(1, 999999))
	return seeds


## _busy_on_back_wall + _free_spans on generated floors (holes and records of 4 towers).
func _spans(w, seeds: Array) -> void:
	var items: Array = []
	var m = _mk(false)
	for s in seeds.slice(0, 4):
		var t: Dictionary = P.new(m.HOLES).generate(s)
		m._x_reset()
		for k in (t.floors as Array).size():
			m.holes[k] = t.floors[k].holes
		for k in (t.floors as Array).size():
			var f: Dictionary = t.floors[k]
			for y in [7.4, 4.0]:
				var busy: Array = m._busy_on_back_wall(k, f.recs, y)
				var b0: Array = busy.duplicate(true)
				var free: Array = m._free_spans(-12.4, 12.4, busy)
				items.append({"id": "spans s=%d k=%d y=%s" % [s, k, str(y)], "in": {"s": s, "k": k, "y": y},
					"out": {"busy": b0, "sorted": busy, "free": free}})
	m.free()
	w.write_case("spans", SRC, items)


func _towers(w, seeds: Array) -> void:
	var items: Array = []
	var runs: Array = []
	for s in [0] + seeds:
		runs.append([s, false])
	for s in [0, 1, 42, seeds[12]]:
		runs.append([s, true])
	for r in runs:
		var m = _mk(r[1])
		m._build_layout(r[0])
		var out := {"order": j(m.order), "holes": j(m.holes), "surge_k": j(m.surge_k), "layout_hash": m.layout_hash,
			"built_hash": m.built_hash, "ops": j(m._x_ops)}
		out.merge(_recs(m))
		items.append({"id": "tower s=%d%s" % [r[0], " ded" if r[1] else ""], "in": {"s": r[0], "dedicated": r[1]}, "out": out})
		m.free()
	w.write_case("tower", SRC, items)
