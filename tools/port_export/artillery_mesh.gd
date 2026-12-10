extends RefCounted
## Golden cases: games/artillery/terrain_mesh.gd build() (C#: port/core/Artillery/TerrainMesh.cs, tests:
## port/tests/Artillery/TerrainMeshTests.cs). The vertex / normal / colour arrays of every chunk, written as counts and
## FNV-1a 32 of each array's bytes (PackedVector3Array / PackedColorArray .to_byte_array(): little-endian float32),
## plus the first three vertices in full (a mismatch shows where).
## build() is cut out of the real source with its ArrayMesh tail swapped for `return arr` (an ArrayMesh would
## compress the normals; the Unity view builds its own mesh from the arrays).
##   mesh_island:   island seed 4242 (2 squads), every chunk
##   mesh_cratered: the same island after craters (scorched rims) and steel plates
##   mesh_test:     the hand-built test map

const Cut = preload("res://tools/port_export/_cut.gd")
const Terrain = preload("res://games/artillery/terrain.gd")
const PATH := "res://games/artillery/terrain_mesh.gd"
const SRC := "games/artillery/terrain_mesh.gd"

var Comp: GDScript = null


func _build() -> bool:
	var c = Cut.new()
	var src: String = c.cut(PATH, {"consts": ["Terrain", "Z_FRONT", "Z_BACK", "SOIL_C", "ROCK_C", "STEEL_C", "GRASS_C", "CUT_C", "CAVE_C"],
		"funcs": ["build", "_square", "_quad", "_front_col"], "swaps": {"build": [
			["static func build(t, cid: int) -> ArrayMesh:", "static func build(t, cid: int):"],
			["var mesh := ArrayMesh.new()\n\tmesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)\n\tmesh.surface_set_material(0, material())\n\treturn mesh", "return arr"],
		]}})
	Comp = c.build("artillery_mesh", ["extends RefCounted", src])
	return Comp != null


static func fnv(b: PackedByteArray) -> int:
	var h := 2166136261
	for x in b:
		h = ((h ^ x) * 16777619) & 0xFFFFFFFF
	return h


func _chunks(t) -> Array:
	var items: Array = []
	for cid in t.chunks_x() * t.chunks_y():
		var arr = Comp.build(t, cid)
		var out := {"n": 0, "nn": 0, "nc": 0, "v": 0, "nrm": 0, "col": 0, "first": []}
		if arr != null:
			var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
			var nrm: PackedVector3Array = arr[Mesh.ARRAY_NORMAL]
			var col: PackedColorArray = arr[Mesh.ARRAY_COLOR]
			var first: Array = []
			for k in mini(3, v.size()):
				first.append([v[k].x, v[k].y, v[k].z, nrm[k].x, nrm[k].y, nrm[k].z, col[k].r, col[k].g, col[k].b, col[k].a])
			out = {"n": v.size(), "nn": nrm.size(), "nc": col.size(), "v": fnv(v.to_byte_array()), "nrm": fnv(nrm.to_byte_array()),
				"col": fnv(col.to_byte_array()), "first": first}
		items.append({"id": "chunk %d" % cid, "in": {"cid": cid}, "out": out})
	return items


func run(w) -> void:
	if not _build():
		return
	var t = Terrain.new()
	t.generate("island", 4242, 2)
	w.write_case("mesh_island", SRC, _chunks(t))

	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var ops: Array = []
	for k in 14:
		ops.append(["crater", g.randi_range(0, t.w * 4), g.randi_range(200, 900), g.randi_range(16, 90)])
	for k in 4:
		ops.append(["plate", g.randi_range(0, t.w * 4), g.randi_range(100, 800), g.randi_range(16, 60), g.randi_range(4, 24)])
	for op in ops:
		if op[0] == "crater":
			t.crater_q(op[1], op[2], op[3])
		else:
			t.plate_q(op[1], op[2], op[3], op[4])
	var items := _chunks(t)
	for it in items:
		it["in"]["ops"] = ops
	w.write_case("mesh_cratered", SRC, items)

	var tt = Terrain.new()
	tt.generate("test", 0, 2)
	w.write_case("mesh_test", SRC, _chunks(tt))
