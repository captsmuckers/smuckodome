extends "res://scripts/modes/kart/track.gd"
## PINECONE PARK: the hillside. Up Park Drive, two switchback hairpins up Pinecone Hill (drift them), along
## the ridge past the lookout, then the long descent down Sledding Hill over the whoops, round the duck pond
## and the bandstand hairpin back to the line.
## Shortcuts: the BMX dirt trail straight up between the switchbacks (bumpy, slower surface), and the DUCK POND
## JUMP: a plywood ramp over the pond. You only clear it with a boost (drift boost, coupon, jetpack); otherwise, ducks.
## The ground is a heightmap built in code; the road is pressed flat into it.

const CELL := 3.0
const ORIGIN := Vector2(-114.0, -186.0)   # heightmap corner (x, z)
const NX := 86
const NZ := 96
const HILL := Vector2(-20, -112)
const POND := Vector2(79, 5)
const POND_R := 8.5
const WATER_Y := -0.7
const RAMP_TOP := Vector2(80.6, -3.5)
const JUMP_DIR := Vector2(-0.22, 0.975)
const MOWER_A := Vector2(60, -70)
const MOWER_B := Vector2(96, -66)

var h := PackedFloat32Array()    # heightmap, x fastest
var prof_tab: Array = []         # road height every 2 m along the lap
var _cum: Array = []
var mower = null
var _mow_t := 0.0
var balls: Array = []


func define() -> void:
	id = "park"
	title = "PINECONE PARK"
	blurb = "Pinecone Park: hairpins up the hill, whoops down it. Boost the duck pond jump or swim."
	W = 10.0
	wp = [Vector2(0, 0), Vector2(0, -36), Vector2(-6, -62), Vector2(-28, -74), Vector2(-58, -76),
		Vector2(-73, -82), Vector2(-77, -92), Vector2(-70, -102), Vector2(-48, -107), Vector2(-16, -108),
		Vector2(4, -118), Vector2(14, -136), Vector2(38, -144), Vector2(62, -132), Vector2(74, -110),
		Vector2(70, -86), Vector2(80, -62), Vector2(78, -40), Vector2(86, -20), Vector2(97, 0), Vector2(93, 22),
		Vector2(72, 36), Vector2(46, 38), Vector2(30, 52), Vector2(18, 60), Vector2(6, 52), Vector2(0, 30)]
	# 0 finish, 2 foot of the hill, 8 top switchback, 11 lookout, 14 Sledding Hill, 18 pond, 22 playground, 25 bandstand
	cps = [0, 2, 8, 11, 14, 18, 22, 25]
	box_rows = [[0, 1, 0.7], [9, 10, 0.3], [16, 17, 0.5], [22, 23, 0.2]]
	shortcuts = [
		{"name": "bmx", "pts": [Vector2(-50, -76), Vector2(-54, -84), Vector2(-56, -94), Vector2(-52, -106)], "w": 5.0,
			"from": 3, "to": 8, "speed": 0.8, "bot": 0.4, "respawn": 0, "flat": true},
		{"name": "jump", "pts": [Vector2(83, -16), RAMP_TOP, POND + JUMP_DIR * 13.0, Vector2(72, 32)], "w": 6.0,
			"from": 18, "to": 21, "speed": 1.0, "bot": 0.0, "respawn": -1, "flat": false},
	]
	row_cands = [[0, 1, 0.7, 0], [9, 10, 0.3, 0], [16, 17, 0.5, 0], [22, 23, 0.2, 0], [2, 3, 0.5, 1], [17, 18, 0.3, 1], [12, 13, 0.5, 0], [22, 23, 0.5, 0]]
	# Trash cans and benches by the road (here, not in server_props: a box seed flips them before they spawn)
	curb_props = [[1, 0.4, 1.0], [9, 0.5, -1.0], [17, 0.4, 1.0], [21, 0.5, -1.0], [22, 0.6, 1.0]]
	fall_y = WATER_Y - 0.4
	offroad = 0.6
	_make_ground()


# ------------------------------------------------------------------ the ground

## The hill, the whoops on Sledding Hill and the pond, before the road is pressed in.
func nat(x: float, z: float) -> float:
	var dx := x - HILL.x
	var dz := z - HILL.y
	var y := 11.0 * exp(-(dx * dx / (2.0 * 55.0 * 55.0) + dz * dz / (2.0 * 30.0 * 30.0)))
	# a second, smaller hump under the ridge so the lookout stays high
	var ex := x - 30.0
	var ez := z + 140.0
	y += 3.5 * exp(-(ex * ex + ez * ez) / (2.0 * 22.0 * 22.0))
	# whoops on the way down (rollers across the road)
	for wz: float in [-120.0, -97.0, -74.0, -51.0]:
		var d := z - wz
		y += 0.9 * exp(-d * d / (2.0 * 4.0 * 4.0)) * clampf(1.0 - absf(x - 76.0) / 25.0, 0.0, 1.0)
	# the duck pond
	var pd := Vector2(x, z).distance_to(POND)
	if pd < POND_R + 6.0:
		y -= 2.6 * (1.0 - smoothstep(POND_R - 3.0, POND_R + 6.0, pd))
	# gentle rolling lawns everywhere else
	y += 0.35 * sin(x * 0.07 + 1.3) * sin(z * 0.06)
	return y


func _idx(ix: int, iz: int) -> int:
	return iz * NX + ix


func _make_ground() -> void:
	h.resize(NX * NZ)
	for iz in NZ:
		for ix in NX:
			h[_idx(ix, iz)] = nat(ORIGIN.x + ix * CELL, ORIGIN.y + iz * CELL)
	var n := wp.size()
	_cum = [0.0]
	for i in n:
		_cum.append(_cum[i] + (wp[i] as Vector2).distance_to(wp[(i + 1) % n]))
	# Road profile every 2 m: the natural height smoothed along the road (hairpins stay drivable, whoops stay bumpy)
	var L: float = _cum[n]
	var raw: Array = []
	var k := 0
	while k * 2.0 < L:
		var p := _at_s(k * 2.0)
		raw.append(nat(p.x, p.y))
		k += 1
	prof_tab.resize(raw.size())
	for j in raw.size():
		var acc := 0.0
		for o in range(-4, 5):
			acc += raw[posmod(j + o, raw.size())]
		prof_tab[j] = maxf(acc / 9.0, 0.2)
	# flat at the start line
	for j in range(-14, 14):
		prof_tab[posmod(j, raw.size())] = prof_tab[0]
	# Press the road (and the BMX trail) into the ground: [a, b, height at a or s at a, ..., half width, on the road?]
	var best := PackedFloat32Array()
	best.resize(NX * NZ)
	best.fill(1e9)
	var want := PackedFloat32Array()
	want.resize(NX * NZ)
	var segs: Array = []
	for i in n:
		segs.append([wp[i], wp[(i + 1) % n], _cum[i], _cum[i + 1], W * 0.5, true])
	for sc in shortcuts:
		if not sc.flat:
			continue
		var pts: Array = sc.pts
		var hs: Array = []
		for q in pts:
			hs.append(_road_h_near(q))
		for i in pts.size() - 1:
			segs.append([pts[i], pts[i + 1], hs[i], hs[i + 1], sc.w * 0.5, false])
	for s in segs:
		var a: Vector2 = s[0]
		var b: Vector2 = s[1]
		var reach: float = s[4] + 12.0
		var x0 := maxi(0, int(floor((minf(a.x, b.x) - reach - ORIGIN.x) / CELL)))
		var x1 := mini(NX - 1, int(ceil((maxf(a.x, b.x) + reach - ORIGIN.x) / CELL)))
		var z0 := maxi(0, int(floor((minf(a.y, b.y) - reach - ORIGIN.y) / CELL)))
		var z1 := mini(NZ - 1, int(ceil((maxf(a.y, b.y) + reach - ORIGIN.y) / CELL)))
		for iz in range(z0, z1 + 1):
			for ix in range(x0, x1 + 1):
				var p := Vector2(ORIGIN.x + ix * CELL, ORIGIN.y + iz * CELL)
				var r := seg(p, a, b)
				var kk := _idx(ix, iz)
				var d: float = r[0] - s[4]
				if d < best[kk]:
					best[kk] = d
					want[kk] = prof_at(lerpf(s[2], s[3], r[1])) if s[5] else lerpf(s[2], s[3], r[1]) + _roller(p)
	for kk in NX * NZ:
		if best[kk] < 12.0:
			h[kk] = lerpf(want[kk], h[kk], smoothstep(3.2, 12.0, best[kk]))


## BMX rollers: humps across the trail (part of the ground, so there's no lip to get stuck on).
func _roller(p: Vector2) -> float:
	var pts: Array = shortcuts[0].pts
	var y := 0.0
	for rl in [[1, 0.3], [1, 0.9], [2, 0.55]]:
		var a: Vector2 = pts[rl[0]]
		var b: Vector2 = pts[rl[0] + 1]
		var c := a.lerp(b, rl[1])
		var d := (b - a).normalized()
		var along := (p - c).dot(d)
		var lat := absf((p - c).dot(Vector2(-d.y, d.x)))
		if lat < shortcuts[0].w * 0.5 + 2.0:
			y += 0.7 * exp(-along * along / (2.0 * 2.2 * 2.2))
	return y


## Road height d metres along the lap.
func prof_at(s: float) -> float:
	var n := prof_tab.size()
	var f := fposmod(s, float(_cum[wp.size()])) / 2.0
	var j := int(floor(f))
	return lerpf(prof_tab[j % n], prof_tab[(j + 1) % n], f - j)


## The point s metres along the lap.
func _at_s(s: float) -> Vector2:
	var n := wp.size()
	var j := 0
	while j < n - 1 and _cum[j + 1] <= s:
		j += 1
	var a: Vector2 = wp[j]
	var b: Vector2 = wp[(j + 1) % n]
	return a.lerp(b, clampf((s - _cum[j]) / maxf(a.distance_to(b), 0.001), 0.0, 1.0))


func _road_h_near(p: Vector2) -> float:
	var rd := road_dist(p)
	var i: int = rd[1]
	var t: float = seg(p, wp[i], wp[(i + 1) % wp.size()])[1]
	var rh: float = prof_at(lerpf(_cum[i], _cum[i + 1], t))
	# off the road (the middle of the trail) follow the ground instead
	return lerpf(rh, maxf(nat(p.x, p.y), 0.2), smoothstep(W * 0.5, W * 0.5 + 8.0, rd[0]))


func ground_h(p: Vector2) -> float:
	var fx := (p.x - ORIGIN.x) / CELL
	var fz := (p.y - ORIGIN.y) / CELL
	var ix := clampi(int(floor(fx)), 0, NX - 2)
	var iz := clampi(int(floor(fz)), 0, NZ - 2)
	var tx := clampf(fx - ix, 0.0, 1.0)
	var tz := clampf(fz - iz, 0.0, 1.0)
	var a := lerpf(h[_idx(ix, iz)], h[_idx(ix + 1, iz)], tx)
	var b := lerpf(h[_idx(ix, iz + 1)], h[_idx(ix + 1, iz + 1)], tx)
	return lerpf(a, b, tz)


func is_water(p: Vector2) -> bool:
	return p.distance_to(POND) < POND_R


# ------------------------------------------------------------------ building

func build_scene() -> void:
	_build_ground()
	_build_road()
	_build_trail()
	_build_jump()
	_build_scenery()


func _build_ground() -> void:
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var hm := HeightMapShape3D.new()
	hm.map_width = NX
	hm.map_depth = NZ
	hm.map_data = h
	cs.shape = hm
	cs.scale = Vector3(CELL, 1.0, CELL)
	sb.add_child(cs)
	# HeightMapShape3D is centred on its node
	sb.position = Vector3(ORIGIN.x + (NX - 1) * CELL * 0.5, 0.0, ORIGIN.y + (NZ - 1) * CELL * 0.5)
	m.add_child(sb)
	# a big flat skirt far below, so nothing falls forever off the edge
	Build.box(m, Vector3(600, 1, 600), Vector3(0, -6.0, -50), GRASS.darkened(0.3))
	if Net.dedicated:
		return
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for iz in NZ - 1:
		for ix in NX - 1:
			var q: Array = []
			for c in [[0, 0], [1, 0], [1, 1], [0, 1]]:
				var jx: int = ix + c[0]
				var jz: int = iz + c[1]
				var y := h[_idx(jx, jz)]
				var px := ORIGIN.x + jx * CELL
				var pz := ORIGIN.y + jz * CELL
				var shade := 0.93 + 0.07 * sin(px * 0.37 + pz * 0.21) * sin(pz * 0.29 - px * 0.13)
				var col := GRASS.lerp(Color(0.45, 0.68, 0.3), clampf(y / 10.0, 0.0, 1.0)) * shade
				if y < -0.3:
					col = Color(0.45, 0.38, 0.25)   # muddy pond bed
				# smooth normals from the heightmap, tipped up a little: soft rolling lawns, no black banks
				var hl := h[_idx(maxi(jx - 1, 0), jz)]
				var hr := h[_idx(mini(jx + 1, NX - 1), jz)]
				var hd := h[_idx(jx, maxi(jz - 1, 0))]
				var hu := h[_idx(jx, mini(jz + 1, NZ - 1))]
				var nrm := (Vector3(hl - hr, 2.0 * CELL, hd - hu).normalized() + Vector3.UP * 0.5).normalized()
				q.append([Vector3(px, y, pz), col, nrm])
			for tri in [[0, 2, 1], [0, 3, 2]]:
				for vi in tri:
					st.set_color(q[vi][1])
					st.set_normal(q[vi][2])
					st.add_vertex(q[vi][0])
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.vertex_color_is_srgb = true
	mat.roughness = 0.95
	mi.material_override = mat
	m.add_child(mi)
	# the pond's water
	Build.cyl(m, POND_R + 1.5, 0.05, Vector3(POND.x, WATER_Y, POND.y), Color(0.3, 0.55, 0.85, 0.8), Vector3.ZERO, false)


## The road, draped over the ground: a strip per segment and a disc per corner.
func _drape_strip(st: SurfaceTool, a: Vector2, b: Vector2, w: float, lift: float, col: Color) -> void:
	var d := b - a
	var L := d.length()
	if L < 0.01:
		return
	var f := d / L
	var r := Vector2(-f.y, f.x)
	var steps := maxi(1, int(ceil(L / 2.0)))
	var cols := 3
	for i in steps:
		for j in cols:
			var p00 := a + f * (L * i / steps) + r * w * (j / float(cols) - 0.5)
			var p10 := a + f * (L * (i + 1) / steps) + r * w * (j / float(cols) - 0.5)
			var p01 := a + f * (L * i / steps) + r * w * ((j + 1) / float(cols) - 0.5)
			var p11 := a + f * (L * (i + 1) / steps) + r * w * ((j + 1) / float(cols) - 0.5)
			var v := [g3(p00, lift), g3(p10, lift), g3(p11, lift), g3(p01, lift)]
			_tri(st, col, v[0], v[1], v[2])
			_tri(st, col, v[0], v[2], v[3])


func _drape_disc(st: SurfaceTool, c: Vector2, rad: float, lift: float, col: Color) -> void:
	var seg_n := 14
	for k in seg_n:
		var a0 := TAU * k / seg_n
		var a1 := TAU * (k + 1) / seg_n
		var p0 := c + Vector2(cos(a0), sin(a0)) * rad
		var p1 := c + Vector2(cos(a1), sin(a1)) * rad
		var pm := c + Vector2(cos(a0), sin(a0)) * rad * 0.5
		var pn := c + Vector2(cos(a1), sin(a1)) * rad * 0.5
		_tri(st, col, g3(c, lift), g3(pn, lift), g3(pm, lift))
		_tri(st, col, g3(pm, lift), g3(pn, lift), g3(p1, lift))
		_tri(st, col, g3(pm, lift), g3(p1, lift), g3(p0, lift))


## One upward-facing triangle (winding fixed so it's never culled from above).
func _tri(st: SurfaceTool, col: Color, a: Vector3, b: Vector3, c: Vector3) -> void:
	st.set_color(col)
	st.set_normal(Vector3.UP)
	if (b - a).cross(c - a).y > 0.0:
		var t := b
		b = c
		c = t
	st.add_vertex(a)
	st.add_vertex(b)
	st.add_vertex(c)


func _mesh(st: SurfaceTool) -> void:
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var mat := StandardMaterial3D.new()
	mat.vertex_color_use_as_albedo = true
	mat.vertex_color_is_srgb = true
	mat.roughness = 0.9
	mi.material_override = mat
	m.add_child(mi)


## Left/right edge points of a closed polyline, mitred at the corners (offset `off` from the centre line).
func _miters(pts: Array, off: float, closed := true) -> Array:
	var out: Array = []
	var n := pts.size()
	for i in n:
		var a: Vector2 = pts[(i - 1 + n) % n] if (closed or i > 0) else (pts[0] as Vector2) * 2.0 - (pts[1] as Vector2)
		var b: Vector2 = pts[i]
		var c: Vector2 = pts[(i + 1) % n] if (closed or i < n - 1) else (pts[n - 1] as Vector2) * 2.0 - (pts[n - 2] as Vector2)
		var f0 := (b - a).normalized()
		var f1 := (c - b).normalized()
		var n0 := Vector2(-f0.y, f0.x)
		var mi := (n0 + Vector2(-f1.y, f1.x)).normalized()
		var k := off / maxf(mi.dot(n0), 0.45)
		out.append([b - mi * k, b + mi * k])
	return out


## A draped quad strip between two edge lines (lists of [left, right] points), subdivided to follow the ground.
func _drape_ribbon(st: SurfaceTool, edges: Array, lift: float, col: Color, closed := true) -> void:
	var n := edges.size()
	for i in (n if closed else n - 1):
		var l0: Vector2 = edges[i][0]
		var r0: Vector2 = edges[i][1]
		var l1: Vector2 = edges[(i + 1) % n][0]
		var r1: Vector2 = edges[(i + 1) % n][1]
		var steps := maxi(1, int(ceil(maxf(l0.distance_to(l1), r0.distance_to(r1)) / 2.0)))
		var cols := 4
		for u in steps:
			for v in cols:
				var q: Array = []
				for c in [[u, v], [u + 1, v], [u + 1, v + 1], [u, v + 1]]:
					var tu: float = float(c[0]) / steps
					var tv: float = float(c[1]) / cols
					var p := l0.lerp(l1, tu).lerp(r0.lerp(r1, tu), tv)
					q.append(g3(p, lift))
				_tri(st, col, q[0], q[1], q[2])
				_tri(st, col, q[0], q[2], q[3])


func _build_road() -> void:
	if Net.dedicated:
		return
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var n := wp.size()
	_drape_ribbon(st, _miters(wp, W * 0.5), 0.12, ASPHALT)
	for i in n:
		_drape_disc(st, wp[i], W * 0.5, 0.115, ASPHALT)
	# white edge lines (slightly inset)
	for side: float in [-1.0, 1.0]:
		var inner := _miters(wp, W * 0.5 - 0.3)
		var outer := _miters(wp, W * 0.5 - 0.5)
		var edges: Array = []
		for i in n:
			edges.append([inner[i][0 if side < 0 else 1], outer[i][0 if side < 0 else 1]])
		_drape_ribbon(st, edges, 0.16, Color(0.92, 0.92, 0.9))
	_mesh(st)


func _build_trail() -> void:
	var sc: Dictionary = shortcuts[0]
	var pts: Array = sc.pts
	if not Net.dedicated:
		var st := SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		_drape_ribbon(st, _miters(pts, sc.w * 0.5, false), 0.1, DIRT, false)
		_mesh(st)
	Build.hint(m, "BMX TRAIL\n(bikes only)", g3(pts[0] + Vector2(-5, 2), 2.6), 44, Color(1, 0.8, 0.5), 35.0)


func _build_jump() -> void:
	var y := ground_h(RAMP_TOP - JUMP_DIR * 2.0)
	var top_y := maxf(y, WATER_Y + 0.4) + 1.6
	var yaw := rad_to_deg(yaw_of(JUMP_DIR))
	var base := RAMP_TOP - JUMP_DIR * 6.0
	var base_y := ground_h(base) - 0.08
	Build.ramp(m, 6.0, 6.0, top_y - base_y, Vector3((base.x + RAMP_TOP.x) * 0.5, (base_y + top_y) * 0.5 - 0.1, (base.y + RAMP_TOP.y) * 0.5), yaw, Color(0.78, 0.62, 0.4))
	# a solid block under the lip (kept below the ramp surface) so you can't drive under it
	Build.box(m, Vector3(6.0, top_y - y + 0.2, 0.6), Vector3(RAMP_TOP.x, (top_y + y) * 0.5 - 0.5, RAMP_TOP.y) - w3(JUMP_DIR * 0.6), DARK_WOOD, Vector3(0, yaw, 0))
	Build.hint(m, "DUCK POND JUMP", Vector3(base.x + 5.0, y + 3.2, base.y), 48, Color(0.6, 0.9, 1), 35.0)
	# lily pads and ducks (visual)
	for k in 5:
		var a := k * 1.3
		Build.model(m, "nature/lily_large", Vector3(POND.x + cos(a) * 4.5, WATER_Y + 0.03, POND.y + sin(a) * 4.0), Vector3(1.4, 0, 1.4), k * 70.0)
	for k in 3:
		var p := POND + Vector2(cos(k * 2.1 + 0.4), sin(k * 2.1 + 0.4)) * 3.0
		Build.box(m, Vector3(0.35, 0.25, 0.5), Vector3(p.x, WATER_Y + 0.12, p.y), Color(1, 0.95, 0.6), Vector3(0, k * 50.0, 0), false)
		Build.box(m, Vector3(0.2, 0.2, 0.2), Vector3(p.x, WATER_Y + 0.35, p.y - 0.2), Color(0.2, 0.55, 0.3), Vector3.ZERO, false)


func _ok_spot(p: Vector2, clear: float) -> bool:
	if road_dist(p)[0] < W * 0.5 + clear or shortcut_dist(p)[0] < 4.0 + clear:
		return false
	if p.distance_to(POND) < POND_R + 3.0 or p.distance_to(Vector2(0, 12)) < 14.0:
		return false
	return true


func _build_scenery() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 777
	# Pine woods on the hill, oaks on the lawns
	var placed := 0
	var tries := 0
	while placed < 150 and tries < 1200:
		tries += 1
		var p := Vector2(rng.randf_range(-105, 130), rng.randf_range(-180, 85))
		var tall := rng.randf_range(5.0, 9.0)
		var yaw := rng.randf() * 360.0
		var pine := ground_h(p) > 3.0 or rng.randf() < 0.35
		if not _ok_spot(p, 3.0):
			continue
		placed += 1
		var tn: String = "nature/tree_pineRoundA" if pine else Build.TREES[rng.randi() % Build.TREES.size()]
		Build.model(m, tn, g3(p), Vector3(0, tall, 0), yaw)
		ModelHull.trunk(m, tn, g3(p), Vector3(0, tall, 0), yaw, 0.7, 4.0)
	# Lookout point: benches and a telescope on the ridge
	var lk := Vector2(22, -150)
	for k in 3:
		Build.model(m, "holiday/bench", g3(lk + Vector2(k * 3.0 - 3.0, -2.0)), Vector3(2.0, 0, 0), 180.0)
	Build.cyl(m, 0.08, 1.3, g3(lk + Vector2(5, 0), 0.65), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)
	Build.hint(m, "LOOKOUT POINT", g3(lk, 3.5), 56, Color(1, 1, 0.7), 35.0)
	# Sledding Hill sign
	Build.hint(m, "SLEDDING HILL\n(no sleds in summer)", g3(Vector2(88, -118), 3.0), 48, Color(0.8, 0.95, 1), 35.0)
	# Playground by the pond: swings and a slide (solid)
	var pg := Vector2(50, 52)
	for x in [-2.0, 2.0]:
		Build.box(m, Vector3(0.15, 2.6, 0.15), g3(pg + Vector2(x, -1), 1.3), Color(0.9, 0.3, 0.2))
		Build.box(m, Vector3(0.15, 2.6, 0.15), g3(pg + Vector2(x, 1), 1.3), Color(0.9, 0.3, 0.2))
	Build.box(m, Vector3(4.3, 0.15, 0.15), g3(pg, 2.6), Color(0.9, 0.3, 0.2), Vector3.ZERO, false)
	Build.box(m, Vector3(1.2, 2.0, 1.2), g3(pg + Vector2(7, 0), 1.0), Color(0.3, 0.6, 0.95))
	Build.ramp(m, 1.0, 3.0, 2.0, g3(pg + Vector2(7, 2.6), 1.0), 180.0, Color(0.95, 0.8, 0.2))
	Build.hint(m, "PLAYGROUND", g3(pg, 3.6), 48, Color(1, 0.9, 0.5), 35.0)
	# The bandstand inside the last hairpin
	var bs := Vector2(16, 46)
	Build.cyl(m, 3.2, 0.6, g3(bs, 0.3), Color(0.92, 0.9, 0.85))
	for k in 6:
		var a := k * TAU / 6.0
		Build.cyl(m, 0.12, 2.6, g3(bs + Vector2(cos(a), sin(a)) * 2.8, 1.9), WHITE, Vector3.ZERO, false)
	Build.cyl(m, 3.5, 0.3, g3(bs, 3.3), Color(0.75, 0.25, 0.2), Vector3.ZERO, false)
	Build.hint(m, "BANDSTAND", g3(bs, 4.6), 48, Color(1, 0.9, 0.9), 35.0)
	Build.hint(m, "PINECONE PARK\nest. 1962", g3(Vector2(-10, -20), 3.0), 56, Color(0.8, 1, 0.7), 35.0)
	Build.hint(m, "SWITCHBACKS", g3(Vector2(-84, -90), 3.0), 48, Color(1, 0.85, 0.5), 35.0)


# ------------------------------------------------------------------ server

func server_props() -> void:
	# The park mower crosses Sledding Hill's S-bend on a loop
	mower = m.game.spawn("prop", Transform3D(Basis(), g3(MOWER_A, 0.8)), {"size": Vector3(1.4, 1.3, 2.2),
		"frozen": true, "nograb": true, "fragility": 0.0, "mass": 300.0, "model": "car/tractor", "model_yaw": 180.0, "name": ""})
	# Footballs left on the lawn by the playground
	for k in 4:
		var p := Vector2(40 + k * 4.0, 28 + (k % 2) * 3.0)
		balls.append(m.game.spawn("prop", g3(p, 0.6), {"shape": "sphere", "radius": 0.35, "mass": 1.5, "fragility": 0.0,
			"bounce": 0.6, "color": Color(0.95, 0.95, 0.95), "name": ""}))
	spawn_curb_props()   # (trash cans by the road: curb_props in define())


## Box rows keep ROW_CLEAR from the duck pond jump ramp and the mower's run.
func keep_away() -> Array:
	return [[RAMP_TOP - JUMP_DIR * 6.0, RAMP_TOP], [MOWER_A, MOWER_B]]


func obstacles() -> Array:
	if mower == null or not is_instance_valid(mower):
		return []
	return [[Vector2(mower.global_position.x, mower.global_position.z), 1.8]]


func tick(dt: float) -> void:
	if mower == null or not is_instance_valid(mower):
		return
	_mow_t += dt
	var cyc := fmod(_mow_t, 16.0)
	var s := smoothstep(0.0, 7.0, cyc) if cyc < 8.0 else 1.0 - smoothstep(8.0, 15.0, cyc)
	var p := MOWER_A.lerp(MOWER_B, s)
	var dir := (MOWER_B - MOWER_A).normalized() * (1.0 if cyc < 8.0 else -1.0)
	mower.global_transform = Transform3D(Basis(Vector3.UP, yaw_of(dir)), g3(p, 0.75))
