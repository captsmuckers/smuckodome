extends RefCounted
## ARTILLERY (working title): draws the density grid (terrain.gd) in 3D, one mesh per CHUNK x CHUNK block.
## Marching squares on the cell-centre samples gives the filled shape; the front face sits at Z_FRONT (in front
## of the play plane z = 0, so units stand "inside" the slab) and the contour is extruded back to Z_BACK as the cut
## ground face, grass-coloured where it faces up. Fully solid runs of cells are merged into one quad per row,
## so a chunk is a few thousand triangles. Only chunks a blast touched are rebuilt (game.gd / view.gd).

const Terrain = preload("res://games/artillery/terrain.gd")

const Z_FRONT := 1.0
const Z_BACK := -5.0
const SOIL_C := Color(0.6, 0.38, 0.2)
const ROCK_C := Color(0.46, 0.45, 0.47)
const STEEL_C := Color(0.36, 0.4, 0.45)
const GRASS_C := Color(0.34, 0.56, 0.2)
const CUT_C := Color(0.45, 0.28, 0.15)
const CAVE_C := Color(0.16, 0.1, 0.06)

static var _mat: StandardMaterial3D = null


static func material() -> StandardMaterial3D:
	if _mat == null:
		_mat = StandardMaterial3D.new()
		_mat.vertex_color_use_as_albedo = true
		_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
		_mat.roughness = 0.92
		var nt := NoiseTexture2D.new()
		nt.width = 256
		nt.height = 256
		nt.seamless = true
		var fn := FastNoiseLite.new()
		fn.frequency = 0.035
		fn.fractal_octaves = 4
		nt.noise = fn
		nt.color_ramp = Gradient.new()
		nt.color_ramp.set_color(0, Color(0.72, 0.72, 0.72))
		nt.color_ramp.set_color(1, Color(1.08, 1.08, 1.08))
		_mat.albedo_texture = nt
		_mat.uv1_triplanar = true
		_mat.uv1_scale = Vector3(0.18, 0.18, 0.18)
	return _mat


## The mesh of chunk cid (null if it's all air).
static func build(t, cid: int) -> ArrayMesh:
	var cxn: int = t.chunks_x()
	var i0: int = (cid % cxn) * Terrain.CHUNK
	var j0: int = (cid / cxn) * Terrain.CHUNK
	var i1: int = mini(t.w - 1, i0 + Terrain.CHUNK)
	var j1: int = mini(t.h - 1, j0 + Terrain.CHUNK)
	var v := PackedVector3Array()
	var nrm := PackedVector3Array()
	var col := PackedColorArray()
	var C: float = Terrain.CELL
	var thr := float(Terrain.SOLID)
	# each column's highest solid cell: air below it is a cave or tunnel and gets a dark back wall
	var tops := PackedInt32Array()
	for i in range(i0, i1 + 1):
		var top := -1
		for jj in range(t.h - 1, -1, -1):
			if t.d[jj * t.w + i] >= Terrain.SOLID:
				top = jj
				break
		tops.append(top)
	for j in range(j0, j1):
		var yb := (j + 0.5) * C
		var yt := yb + C
		var run_start := -1
		for i in range(i0, i1 + 1):
			var full := false
			var a := 0
			var b := 0
			var c := 0
			var e := 0
			if i < i1:
				a = t.dens(i, j)
				b = t.dens(i + 1, j)
				c = t.dens(i + 1, j + 1)
				e = t.dens(i, j + 1)
				full = a >= Terrain.SOLID and b >= Terrain.SOLID and c >= Terrain.SOLID and e >= Terrain.SOLID
			if full:
				if run_start < 0:
					run_start = i
				continue
			if run_start >= 0:   # close a run of full squares: one quad
				var xl := (run_start + 0.5) * C
				var xr := (i + 0.5) * C
				var cl := _front_col(t, run_start, j)
				var cr := _front_col(t, i, j)
				_quad(v, nrm, col, Vector3(xl, yt, Z_FRONT), Vector3(xr, yt, Z_FRONT), Vector3(xr, yb, Z_FRONT), Vector3(xl, yb, Z_FRONT),
					Vector3(0, 0, 1), [cl, cr, cr, cl])
				run_start = -1
			if i >= i1:
				break
			if j + 1 < mini(tops[i - i0], tops[i + 1 - i0]):
				var bc := CAVE_C
				_quad(v, nrm, col, Vector3(i * C + 0.5 * C, yt, Z_BACK), Vector3((i + 1.5) * C, yt, Z_BACK), Vector3((i + 1.5) * C, yb, Z_BACK),
					Vector3((i + 0.5) * C, yb, Z_BACK), Vector3(0, 0, 1), [bc, bc, bc, bc])
			var cs := (1 if a >= Terrain.SOLID else 0) | (2 if b >= Terrain.SOLID else 0) | (4 if c >= Terrain.SOLID else 0) | (8 if e >= Terrain.SOLID else 0)
			if cs == 0:
				continue
			_square(t, v, nrm, col, i, j, [a, b, c, e], thr, C)
	if v.is_empty():
		return null
	var arr := []
	arr.resize(Mesh.ARRAY_MAX)
	arr[Mesh.ARRAY_VERTEX] = v
	arr[Mesh.ARRAY_NORMAL] = nrm
	arr[Mesh.ARRAY_COLOR] = col
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)
	mesh.surface_set_material(0, material())
	return mesh


static func _square(t, v: PackedVector3Array, nrm: PackedVector3Array, col: PackedColorArray, i: int, j: int, vals: Array,
		thr: float, C: float) -> void:
	var x0 := (i + 0.5) * C
	var y0 := (j + 0.5) * C
	var corners := [Vector2(x0, y0), Vector2(x0 + C, y0), Vector2(x0 + C, y0 + C), Vector2(x0, y0 + C)]
	var pts: Array = []
	var cross: Array = []
	for k in 4:
		var va := float(vals[k])
		var vb := float(vals[(k + 1) % 4])
		var ina := va >= thr
		var inb := vb >= thr
		if ina:
			pts.append(corners[k])
			cross.append(false)
		if ina != inb:
			var tt := clampf((thr - va) / (vb - va), 0.0, 1.0)
			pts.append((corners[k] as Vector2).lerp(corners[(k + 1) % 4], tt))
			cross.append(true)
	if pts.size() < 3:
		return
	var fc := _front_col(t, i, j)
	var p0: Vector2 = pts[0]
	for k in range(1, pts.size() - 1):
		var p1: Vector2 = pts[k]
		var p2: Vector2 = pts[k + 1]
		v.append(Vector3(p0.x, p0.y, Z_FRONT))
		v.append(Vector3(p2.x, p2.y, Z_FRONT))
		v.append(Vector3(p1.x, p1.y, Z_FRONT))
		for n in 3:
			nrm.append(Vector3(0, 0, 1))
			col.append(fc)
	# the contour (crossing -> crossing edges, solid on the left): extrude it backwards
	var np := pts.size()
	for k in np:
		if not (cross[k] and cross[(k + 1) % np]):
			continue
		var p: Vector2 = pts[k]
		var q2: Vector2 = pts[(k + 1) % np]
		var dd := q2 - p
		if dd.length() < 0.0001:
			continue
		var out := Vector2(dd.y, -dd.x).normalized()
		var n3 := Vector3(out.x, out.y, 0)
		var up := out.y > 0.45
		var raw: int = t.mat(i, j) | t.mat(i + 1, j) | t.mat(i, j + 1) | t.mat(i + 1, j + 1)
		var mt: int = t.mat(i, j) & Terrain.MAT_MASK
		var scorched := (raw & Terrain.SCORCH) != 0
		if scorched:
			up = false   # (a crater's fresh cut: bare dirt, no grass)
		var cf: Color = GRASS_C if up and mt == Terrain.SOIL else (ROCK_C.darkened(0.2) if mt == Terrain.ROCK else (STEEL_C if mt == Terrain.STEEL else CUT_C))
		var cb := cf.darkened(0.45)
		_quad(v, nrm, col, Vector3(p.x, p.y, Z_FRONT), Vector3(q2.x, q2.y, Z_FRONT), Vector3(q2.x, q2.y, Z_BACK), Vector3(p.x, p.y, Z_BACK),
			n3, [cf, cf, cb, cb])
		if up and mt == Terrain.SOIL:   # a grass lip on the front face
			var g := GRASS_C.darkened(0.12)
			var z := Z_FRONT + 0.02
			_quad(v, nrm, col, Vector3(p.x, p.y - 0.3, z), Vector3(q2.x, q2.y - 0.3, z), Vector3(q2.x, q2.y, z), Vector3(p.x, p.y, z),
				Vector3(0, 0, 1), [g, g, g, g])


static func _quad(v: PackedVector3Array, nrm: PackedVector3Array, col: PackedColorArray, a: Vector3, b: Vector3, c: Vector3, d: Vector3,
		n: Vector3, cs: Array) -> void:
	v.append(a)
	v.append(b)
	v.append(c)
	v.append(a)
	v.append(c)
	v.append(d)
	for k in 6:
		nrm.append(n)
	col.append(cs[0])
	col.append(cs[1])
	col.append(cs[2])
	col.append(cs[0])
	col.append(cs[2])
	col.append(cs[3])


## Front-face colour at a cell: its material, darker deeper down, with a little seeded speckle.
static func _front_col(t, i: int, j: int) -> Color:
	var mt: int = t.mat(i, j) & Terrain.MAT_MASK
	var c: Color = SOIL_C if mt == Terrain.SOIL else (ROCK_C if mt == Terrain.ROCK else STEEL_C)
	var hsh := ((i * 73856093) ^ (j * 19349663)) & 1023
	var k := 0.92 + 0.12 * float(hsh) / 1023.0
	var depth := clampf(j * Terrain.CELL / 30.0, 0.0, 1.0)
	return Color(c.r * k * lerpf(0.72, 1.0, depth), c.g * k * lerpf(0.72, 1.0, depth), c.b * k * lerpf(0.72, 1.0, depth))
