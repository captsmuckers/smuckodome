extends Control
## DEADLINE: the minimap (client only; game.gd `_build_overlay` adds it to its CanvasLayer, one line).
##
## A round radar in the TOP-LEFT corner (the core HUD's top-left text lines are empty in Deadline; the
## wallet sits top-right, the round/clock bottom-left, money/ammo and the squad list right). It ROTATES with
## the camera, CoD-style: what's in front of your crosshair is always up, and your arrow is fixed pointing up.
## M cycles: small radar -> the whole floor big in the middle (north up, your arrow turns) -> hidden.
##
## What it draws, all from data every client already has:
## - the floor plan, baked ONCE into a texture from floor.gd's tables (ROOMS, WALLS, OUTER, blocks(),
##   WINDOWS, DOORS): the same data the level is built from, so a changed layout redraws itself;
## - rooms nobody has opened yet dimmed (a BFS from the Farm through the open doors in the state packet `d`);
##   locked doors as amber bars (debris heaps brown), open doors as a gap;
## - you (a white arrow), teammates (their colour; DOWN ones flash red; benched / clocked out / new hires hidden);
## - coworkers as red dots only within NEAR metres or in your line of sight (one ray each, 15x a second);
## - icons: the box wherever it is (always shown: CoD's later maps show it too, and the box moving is
##   announced in the world anyway), BUDGET SURPLUS boxes, perk machines in their colours (grey until the
##   power is on), THE AUGMENTOR, the breaker (power), the elevator (pulses while it's waiting).
## Cost: the plan is one texture; the dots and door states refresh at REFRESH_HZ; between refreshes it only
## redraws when the camera turned or you moved.

const Floor = preload("res://games/deadline/floor.gd")
const Interp = preload("res://scripts/interp.gd")

const PX := 6                  # texture pixels per metre
const SIZE := 140.0            # radar diameter in the 1280x720 canvas (210 px at 1080p: stretch mode canvas_items)
const MARGIN := Vector2(16, 14)
const RANGE := 22.0            # metres from the centre to the rim (small radar)
const NEAR := 12.0             # coworkers this close always show
const SIGHT := 30.0            # ...and further ones in your line of sight up to this far
const REFRESH_HZ := 15.0
const BIG_PX := 7.0            # canvas px per metre on the big map
const BIG_UP := 62.0           # the big map sits this far above the middle

const COL_BG := Color(0.04, 0.05, 0.06, 0.85)   # (children are clipped to this alpha: it is the whole map's opacity)
const COL_FLOOR := Color(0.36, 0.4, 0.44, 1.0)
const COL_BLOCK := Color(0.26, 0.29, 0.32, 1.0)
const COL_WALL := Color(0.86, 0.9, 0.92, 1.0)
const COL_WINDOW := Color(0.45, 0.7, 0.95, 1.0)
const COL_DIM := Color(0.04, 0.05, 0.06, 0.62)
const COL_LOCKED := Color(1.0, 0.68, 0.15)
const COL_DEBRIS := Color(0.62, 0.42, 0.22)
const COL_ZED := Color(1.0, 0.16, 0.1)
const COL_RIM := Color(0.9, 0.92, 0.9, 0.85)

enum { SMALL, BIG, HIDDEN }
const ST_UP := 0               # game.gd's enum { UP, DOWN, BENCH, OUT, HIRE }
const ST_DOWN := 1

var mode                       # the Deadline game mode (game.gd)
var view := SMALL
var tex: ImageTexture = null
var _map: Control = null       # the clipped child everything is drawn on
var _t := 0.0
var _m_was := false
var _last_view_key := Vector4.INF
## Refreshed at REFRESH_HZ (labs read these):
var center := Vector2.ZERO     # world x, z the radar is centred on
var yaw := 0.0                 # the camera yaw the radar is turned by
var have_me := false           # a body to centre on (else: the camera)
var mates: Array = []          # [[pid, Vector2, Color, downed], ...] (not me)
var zeds: Array = []           # [Vector2, ...] the coworkers shown
var rooms_open: Array = []     # per Floor.ROOMS
var doors: Array = []          # per Floor.DOORS: 0 locked, 1 open
var icons: Array = []          # [[kind, Vector2, Color], ...]
var power := false
var elevator_here := false


## game.gd's one hook: the radar on the Deadline overlay layer.
static func attach(m, layer: CanvasLayer) -> Control:
	var mm = load("res://games/deadline/minimap.gd").new()
	mm.name = "Minimap"
	mm.mode = m
	layer.add_child(mm)
	return mm


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	clip_children = CanvasItem.CLIP_CHILDREN_AND_DRAW
	_map = Control.new()
	_map.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_map.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_map.draw.connect(_draw_map)
	add_child(_map)
	rooms_open.resize(Floor.ROOMS.size())
	rooms_open.fill(false)
	rooms_open[Floor.FARM] = true
	doors.resize(Floor.DOORS.size())
	doors.fill(0)
	tex = ImageTexture.create_from_image(bake_plan())
	_set_view(BIG if "--minimap=big" in OS.get_cmdline_user_args() else SMALL)   # (screenshots)
	_refresh()


func _set_view(v: int) -> void:
	view = v
	visible = v != HIDDEN
	if v == SMALL:
		set_anchors_and_offsets_preset(Control.PRESET_TOP_LEFT)
		position = MARGIN
		size = Vector2(SIZE, SIZE)
	elif v == BIG:
		var sz := Vector2(Floor.W, Floor.H) * BIG_PX + Vector2(24, 24)
		set_anchors_and_offsets_preset(Control.PRESET_CENTER)
		offset_left = -sz.x * 0.5
		offset_right = sz.x * 0.5
		offset_top = -sz.y * 0.5 - BIG_UP   # (clear of the power-up chips bottom centre)
		offset_bottom = sz.y * 0.5 - BIG_UP
	queue_redraw()
	if _map != null:
		_map.queue_redraw()


# ------------------------------------------------------------------ the plan (baked once)

## The floor plan as an image, PX pixels a metre, (0, 0) = world (Floor.X0, Floor.Z0).
static func bake_plan() -> Image:
	var img := Image.create(Floor.W * PX, Floor.H * PX, false, Image.FORMAT_RGBA8)
	img.fill(Color(0, 0, 0, 0))
	for r in Floor.ROOMS.size():
		var R: Array = Floor.ROOMS[r]
		_fill(img, float(R[1]), float(R[2]), float(R[3]), float(R[4]), COL_FLOOR)
	for b in Floor.blocks():
		_fill(img, float(b[0]), float(b[1]), float(b[2]), float(b[3]), COL_BLOCK)
	var th := 0.17   # half a wall's thickness (drawn a little thicker than the 0.3 m walls so they read)
	for wl in Floor.WALLS + Floor.OUTER:
		var a := float(wl[2])
		var b := float(wl[3])
		var cuts: Array = Floor._gaps_for(wl)
		cuts.sort_custom(func(p, q): return p[0] < q[0])
		var cur := a
		var pieces: Array = []
		for g in cuts:
			if float(g[0]) > cur:
				pieces.append([cur, float(g[0])])
			cur = maxf(cur, float(g[1]))
		if cur < b:
			pieces.append([cur, b])
		for p in pieces:
			_wall(img, wl, float(p[0]) - th, float(p[1]) + th, th, COL_WALL)
	for w in Floor.WINDOWS:
		_wall(img, [w[1], w[2]], float(w[3]) - 1.0, float(w[3]) + 1.0, th * 0.6, COL_WINDOW)
	return img


static func _wall(img: Image, wl: Array, lo: float, hi: float, th: float, col: Color) -> void:
	var c := float(wl[1])
	if wl[0] == "z":
		_fill(img, lo, hi, c - th, c + th, col)
	else:
		_fill(img, c - th, c + th, lo, hi, col)


static func _fill(img: Image, x0: float, x1: float, z0: float, z1: float, col: Color) -> void:
	var r := Rect2i(int(round((x0 - Floor.X0) * PX)), int(round((z0 - Floor.Z0) * PX)), 0, 0)
	r.end = Vector2i(int(round((x1 - Floor.X0) * PX)), int(round((z1 - Floor.Z0) * PX)))
	r = r.intersection(Rect2i(0, 0, img.get_width(), img.get_height()))
	if r.size.x > 0 and r.size.y > 0:
		img.fill_rect(r, col)


# ------------------------------------------------------------------ data (REFRESH_HZ)

func _process(dt: float) -> void:
	if mode == null or not is_instance_valid(mode):
		return
	if Net.lab == "deadline_minimap" and multiplayer.is_server():
		_lab_tick(dt)
	var m_down := Input.is_physical_key_pressed(KEY_M) and get_window().has_focus() and not _typing()
	if m_down and not _m_was:
		_set_view((view + 1) % 3)
	_m_was = m_down
	if view == HIDDEN:
		return
	_t -= dt
	if _t <= 0.0:
		_t = 1.0 / REFRESH_HZ
		_refresh()
		queue_redraw()
		_map.queue_redraw()
		return
	# between refreshes: only follow the camera / your drawn position
	var cy := _cam_yaw()
	var c := _centre()
	var key := Vector4(c.x, c.y, cy, view)
	if not key.is_equal_approx(_last_view_key):
		_last_view_key = key
		yaw = cy
		center = c
		_map.queue_redraw()


func _typing() -> bool:
	var f := get_viewport().gui_get_focus_owner()
	return f is LineEdit or f is TextEdit


func _game():
	return mode.get("game") if mode != null else null


func _cam_yaw() -> float:
	var g = _game()
	if g != null and g.get("rig") != null:
		return float(g.rig.yaw)
	return 0.0


func _my_body():
	var g = _game()
	if g == null:
		return null
	var b = g.players_by_peer.get(mode._my_id())
	return b if b != null and is_instance_valid(b) else null


func _centre() -> Vector2:
	var b = _my_body()
	if b != null and not Net.spectating:
		var p: Vector3 = Interp.drawn_pos(b)
		return Vector2(p.x, p.z)
	var g = _game()
	if g != null and g.get("rig") != null and is_instance_valid(g.rig):
		var q: Vector3 = (g.rig as Node3D).global_position
		return Vector2(q.x, q.z)
	return Vector2(Floor.START.x, Floor.START.z)


func _refresh() -> void:
	var cl: Dictionary = mode.get("_cl") if mode.get("_cl") != null else {}
	yaw = _cam_yaw()
	center = _centre()
	have_me = _my_body() != null and not Net.spectating
	power = bool(cl.get("pw", false))
	elevator_here = str(cl.get("s", "")) == "elevator"
	# doors + the rooms they've opened (BFS from the Farm through open doors)
	var dp = cl.get("d", [])
	for d in Floor.DOORS.size():
		doors[d] = 1 if d < dp.size() and int(dp[d]) < 0 else 0
	rooms_open.fill(false)
	rooms_open[Floor.FARM] = true
	rooms_open[Floor.CAB] = true
	var grew := true
	while grew:
		grew = false
		for d in Floor.DOORS.size():
			if doors[d] == 0:
				continue
			var a := int(Floor.DOORS[d][2])
			var b := int(Floor.DOORS[d][3])
			if rooms_open[a] != rooms_open[b]:
				rooms_open[a] = true
				rooms_open[b] = true
				grew = true
	# teammates (UP shows, DOWN flashes; BENCH / OUT / HIRE are off the floor)
	mates.clear()
	var ps: Dictionary = cl.get("p", {})
	var g = _game()
	var me: int = mode._my_id()
	if g != null:
		for pid in ps:
			if pid == me and not Net.spectating:
				continue
			var st := int(ps[pid][3])
			if st != ST_UP and st != ST_DOWN:
				continue
			var q = g.players_by_peer.get(pid)
			if q == null or not is_instance_valid(q):
				continue
			var qp: Vector3 = Interp.drawn_pos(q)
			mates.append([pid, Vector2(qp.x, qp.z), q.get("color") if q.get("color") is Color else Color.WHITE, st == ST_DOWN])
	# coworkers: near, or seen
	zeds.clear()
	var cr = mode.get("crowd")
	if cr != null and is_instance_valid(cr):
		var eye := Vector3(center.x, 1.5, center.y)
		var b = _my_body()
		if b != null:
			eye = Interp.drawn_pos(b) + Vector3.UP * 1.4
		var space: PhysicsDirectSpaceState3D = null
		if is_inside_tree() and mode is Node3D:
			space = (mode as Node3D).get_world_3d().direct_space_state
		var ex: Array[RID] = []
		if b is CollisionObject3D:
			ex.append((b as CollisionObject3D).get_rid())
		for zp in _zed_positions(cr):
			var d2 := (zp as Vector2).distance_to(Vector2(eye.x, eye.z))
			if d2 <= NEAR:
				zeds.append(zp)
			elif d2 <= SIGHT and space != null:
				var rq := PhysicsRayQueryParameters3D.create(eye, Vector3(zp.x, 1.2, zp.y))
				rq.exclude = ex
				rq.collide_with_areas = false
				var hit := space.intersect_ray(rq)
				if hit.is_empty():
					zeds.append(zp)
	# icons
	icons.clear()
	var pk: Array = mode.get("perks") if mode.get("perks") is Array and not (mode.get("perks") as Array).is_empty() else Floor.classic_perks()
	for i in Floor.PERKS.size():
		var P: Array = Floor.PERKS[i]
		var nm := str(pk[i]) if i < pk.size() else str(P[0])
		var col: Color = Floor.PERK_COL.get(nm, Color.WHITE)
		icons.append(["perk", Vector2(P[2], P[3]), col if power else col.lerp(Color(0.5, 0.5, 0.5), 0.65)])
	icons.append(["power", Floor.BREAKER, Color(1.0, 0.85, 0.2) if not power else Color(0.55, 0.95, 0.4)])
	icons.append(["augmentor", Floor.COPIER, Color(0.75, 0.4, 1.0) if power else Color(0.5, 0.42, 0.58)])
	icons.append(["elevator", Vector2((Floor.CAB_LO.x + Floor.CAB_HI.x) * 0.5, (Floor.CAB_LO.y + Floor.CAB_HI.y) * 0.5), Color(0.6, 0.85, 1.0)])
	var spots: Array = mode._cl_box_spots() if mode.has_method("_cl_box_spots") else []
	var bx = cl.get("bx", [])
	for s in spots:
		var B: Array = Floor.BOX_SPOTS[int(s)]
		var real: bool = bx is Array and not (bx as Array).is_empty() and int(bx[0]) == int(s)
		icons.append(["box", Vector2(B[1], B[2]), Color(0.3, 0.85, 1.0) if real else Color(0.3, 0.85, 1.0, 0.6)])


## Where every coworker is (world x, z). The client copies in crowd.gd `_v`; a headless host draws none,
## so it reads the server's own table instead (the labs).
static func _zed_positions(cr) -> Array:
	var out: Array = []
	var v: Dictionary = cr.get("_v") if cr.get("_v") is Dictionary else {}
	if not v.is_empty():
		for id in v:
			var n = v[id].get("n")
			if n != null and is_instance_valid(n):
				var p: Vector3 = (n as Node3D).position
				out.append(Vector2(p.x, p.z))
		return out
	var z: Dictionary = cr.get("z") if cr.get("z") is Dictionary else {}
	for id in z:
		out.append(Vector2(float(z[id].x), float(z[id].z)))
	return out


# ------------------------------------------------------------------ drawing

## World (x, z) -> this control's pixels.
func xform() -> Transform2D:
	if view == BIG:
		var off := Vector2(12, 12) - Vector2(Floor.X0, Floor.Z0) * BIG_PX
		return Transform2D(0.0, Vector2(BIG_PX, BIG_PX), 0.0, off)
	var s := (SIZE * 0.5) / RANGE
	return Transform2D(yaw, Vector2(s, s), 0.0, size * 0.5) * Transform2D(0.0, -center)


## Where a world point lands on the radar (pixels in this control) and whether it's inside the disc.
func to_map(p: Vector2) -> Vector2:
	return xform() * p


func on_disc(p: Vector2) -> bool:
	if view == BIG:
		return Rect2(Vector2.ZERO, size).has_point(to_map(p))
	return to_map(p).distance_to(size * 0.5) <= SIZE * 0.5


func _draw() -> void:
	# the clip shape (children are clipped to what this draws)
	if view == BIG:
		var sb := StyleBoxFlat.new()
		sb.bg_color = Color(COL_BG, 0.97)
		sb.set_corner_radius_all(14)
		draw_style_box(sb, Rect2(Vector2.ZERO, size))
	else:
		draw_circle(size * 0.5, SIZE * 0.5, COL_BG)


func _draw_map() -> void:
	var c := _map
	var xf := xform()
	var unit := 1.0 / xf.get_scale().x     # one canvas pixel in metres
	c.draw_set_transform_matrix(xf)
	c.draw_texture_rect(tex, Rect2(Floor.X0, Floor.Z0, Floor.W, Floor.H), false)
	for r in Floor.ROOMS.size():
		if not rooms_open[r]:
			var R: Array = Floor.ROOMS[r]
			c.draw_rect(Rect2(R[1], R[3], float(R[2]) - float(R[1]), float(R[4]) - float(R[3])), COL_DIM)
	for d in Floor.DOORS.size():
		if doors[d] == 1:
			continue
		var D: Array = Floor.DOORS[d]
		var debris: bool = D.size() > 8 and str(D[8]) == "debris"
		var a := float(D[6])
		var b := float(D[7])
		var k := float(D[5])
		var p0 := Vector2(a, k) if D[4] == "z" else Vector2(k, a)
		var p1 := Vector2(b, k) if D[4] == "z" else Vector2(k, b)
		c.draw_line(p0, p1, COL_DEBRIS if debris else COL_LOCKED, maxf(0.45, 3.0 * unit))
	c.draw_set_transform_matrix(Transform2D.IDENTITY)
	# icons, upright and a fixed pixel size
	var big := view == BIG
	var ic := 4.2 if not big else 6.0
	var pulse := 0.5 + 0.5 * sin(Time.get_ticks_msec() * 0.008)
	for e in icons:
		var wp: Vector2 = e[1]
		if not on_disc(wp):
			continue
		var sp := xf * wp
		var col: Color = e[2]
		match str(e[0]):
			"perk":
				c.draw_circle(sp, ic * 0.85 + 1.0, Color(0, 0, 0, 0.8))
				c.draw_circle(sp, ic * 0.85, col)
			"box":
				var r := Rect2(sp - Vector2(ic, ic * 0.75), Vector2(ic * 2.0, ic * 1.5))
				c.draw_rect(r.grow(1.0), Color(0, 0, 0, 0.85))
				c.draw_rect(r, col)
				c.draw_line(sp - Vector2(0, ic * 0.75), sp + Vector2(0, ic * 0.75), Color(1, 1, 1, 0.9), 1.0)
				c.draw_line(sp - Vector2(ic, 0), sp + Vector2(ic, 0), Color(1, 1, 1, 0.9), 1.0)
			"power":
				var bolt := PackedVector2Array([sp + Vector2(0.8, -ic), sp + Vector2(-ic * 0.6, ic * 0.15), sp + Vector2(0, ic * 0.15),
					sp + Vector2(-0.8, ic), sp + Vector2(ic * 0.6, -ic * 0.15), sp + Vector2(0, -ic * 0.15)])
				c.draw_circle(sp, ic + 1.5, Color(0, 0, 0, 0.8))
				c.draw_colored_polygon(bolt, col)
			"augmentor":
				var dia := PackedVector2Array([sp + Vector2(0, -ic * 1.1), sp + Vector2(ic * 1.1, 0), sp + Vector2(0, ic * 1.1), sp + Vector2(-ic * 1.1, 0)])
				c.draw_colored_polygon(PackedVector2Array([sp + Vector2(0, -ic * 1.1 - 1.5), sp + Vector2(ic * 1.1 + 1.5, 0),
					sp + Vector2(0, ic * 1.1 + 1.5), sp + Vector2(-ic * 1.1 - 1.5, 0)]), Color(0, 0, 0, 0.85))
				c.draw_colored_polygon(dia, col)
			"elevator":
				var ec := col if not elevator_here else col.lerp(Color(0.4, 1.0, 0.45), pulse)
				var er := Rect2(sp - Vector2(ic, ic), Vector2(ic, ic) * 2.0)
				c.draw_rect(er.grow(1.0), Color(0, 0, 0, 0.85))
				c.draw_rect(er, ec, false, 1.5)
				c.draw_colored_polygon(PackedVector2Array([sp + Vector2(-ic * 0.5, -ic * 0.15), sp + Vector2(0, -ic * 0.7), sp + Vector2(ic * 0.5, -ic * 0.15)]), ec)
				c.draw_colored_polygon(PackedVector2Array([sp + Vector2(-ic * 0.5, ic * 0.15), sp + Vector2(ic * 0.5, ic * 0.15), sp + Vector2(0, ic * 0.7)]), ec)
	# coworkers
	var zr := 2.3 if not big else 3.0
	for zp in zeds:
		if on_disc(zp):
			var sz := xf * (zp as Vector2)
			c.draw_circle(sz, zr + 1.0, Color(0, 0, 0, 0.8))
			c.draw_circle(sz, zr, COL_ZED)
	# teammates
	var flash := fmod(Time.get_ticks_msec() * 0.001, 0.5) < 0.25
	var mr := 3.4 if not big else 4.5
	for e in mates:
		var wp2: Vector2 = e[1]
		if not view == BIG and not on_disc(wp2):
			# off the radar: pinned to the rim so you know which way they are
			var dir := (xf * wp2 - size * 0.5).normalized()
			var rim := size * 0.5 + dir * (SIZE * 0.5 - mr - 2.0)
			c.draw_circle(rim, mr * 0.8 + 1.0, Color(0, 0, 0, 0.8))
			c.draw_circle(rim, mr * 0.8, Color(1, 0.2, 0.15) if bool(e[3]) and flash else (e[2] as Color))
			continue
		var sm := xf * wp2
		var col2: Color = e[2]
		if bool(e[3]):
			col2 = Color(1.0, 0.15, 0.1) if flash else Color(1, 1, 1)
		c.draw_circle(sm, mr + 1.2, Color(0, 0, 0, 0.9))
		c.draw_circle(sm, mr, col2)
	# you: an arrow (up on the radar; turned by the camera on the big map)
	if have_me or view == SMALL:
		var at := xf * center
		var ang := 0.0 if view == SMALL else -yaw
		var a := 6.5 if not big else 8.0
		var tri := PackedVector2Array([Vector2(0, -a), Vector2(a * 0.7, a * 0.75), Vector2(0, a * 0.35), Vector2(-a * 0.7, a * 0.75)])
		var tf := Transform2D(ang, at)
		var out := PackedVector2Array()
		var inner := PackedVector2Array()
		for v in tri:
			out.append(tf * (v * 1.35))
			inner.append(tf * v)
		c.draw_colored_polygon(out, Color(0, 0, 0, 0.9))
		c.draw_colored_polygon(inner, Color(1, 1, 1))
	# the rim and north
	if view == SMALL:
		var cc := size * 0.5
		c.draw_arc(cc, SIZE * 0.5 - 1.5, 0.0, TAU, 64, COL_RIM, 2.0, true)
		var north := Vector2(0, -1).rotated(yaw) * (SIZE * 0.5 - 9.0) + cc
		c.draw_circle(north, 6.5, Color(0, 0, 0, 0.85))
		var f := get_theme_default_font()
		c.draw_string(f, north + Vector2(-4.0, 4.5), "N", HORIZONTAL_ALIGNMENT_LEFT, -1, 12, Color(1, 0.85, 0.4))


# ------------------------------------------------------------------ the deadline_minimap lab (headless host)
## It builds, the plan matches floor.gd, you're in the middle with what's in front of the camera straight up,
## teammates show (a downed one marked, a benched one hidden), a coworker beside you shows and one behind a
## wall 20 m away doesn't, a locked door's room is dimmed until the door opens, and the box has an icon.

var _lab := {}


func _lab_tick(dt: float) -> void:
	_lab["t"] = float(_lab.get("t", 0.0)) + dt
	var t: float = _lab.t
	if not _lab.has("set") and t > 0.6:
		_lab.set = true
		mode.stage = "lab"
		mode._lab_bot(900, "Kevin", Floor.START + Vector3(4.0, 0.5, 0.0), false)
		mode._lab_bot(901, "Jess", Floor.START + Vector3(-6.0, 0.5, 3.0), false)
		mode._lab_bot(902, "Barb", Floor.START + Vector3(2.0, 0.5, 3.0), false)
		var cr = mode.crowd
		for zid in cr.z.keys():
			cr.kill(zid, Vector2.ZERO, 0, "", true)
		_lab.near = cr.spawn(0, {"kind": "stairs", "pos": Vector2(Floor.START.x + 3.0, Floor.START.z - 4.0)}, 9999.0, 0.0)
		_lab.walled = cr.spawn(0, {"kind": "stairs", "pos": Vector2(-18.0, -12.0)}, 9999.0, 0.0)   # the Corner Office
	if _lab.has("set") and not _lab.has("states") and t > 1.2:
		_lab.states = true
		mode._go_down(901)
		mode._pstate(902).st = 2   # BENCH
	if _lab.has("states") and not _lab.has("checked") and t > 2.4:
		_lab.checked = true
		_lab.fails = _lab_checks()
		mode._open_door(0, 0)   # the Conference Room
	if _lab.has("checked") and t > 3.6:
		var fails: Array = _lab.fails
		if rooms_open[Floor.CONFERENCE] != true or doors[0] != 1:
			fails.append("door 0 opened but the Conference Room is still dim (doors[0]=%d)" % doors[0])
		if rooms_open[Floor.CORNER]:
			fails.append("the Corner Office shows open behind a locked door")
		var line := "mates=%d zeds=%d open=%d size=%s" % [mates.size(), zeds.size(), rooms_open.count(true), str(size)]
		if fails.is_empty():
			print("LAB deadline_minimap ok %s" % line)
		else:
			print("LAB deadline_minimap FAIL %s | %s" % [" ; ".join(fails), line])
		get_tree().quit()


func _lab_checks() -> Array:
	var f: Array = []
	_refresh()
	# the plan
	if tex == null or tex.get_width() != Floor.W * PX or tex.get_height() != Floor.H * PX:
		f.append("no plan texture")
	var img := bake_plan()
	var px := func(x: float, z: float) -> Color:
		return img.get_pixel(int((x - Floor.X0) * PX), int((z - Floor.Z0) * PX))
	var same := func(a: Color, b: Color) -> bool:   # (RGBA8: 1/255 steps)
		return absf(a.r - b.r) < 0.01 and absf(a.g - b.g) < 0.01 and absf(a.b - b.b) < 0.01 and absf(a.a - b.a) < 0.01
	if not same.call(px.call(-18.0, -7.0), COL_WALL):
		f.append("no wall at the Farm's north wall (-18, -7)")
	if same.call(px.call(-6.0, -7.0), COL_WALL):
		f.append("the Conference door gap (-6, -7) is drawn as a wall")
	if not same.call(px.call(0.0, -0.5), COL_FLOOR):
		f.append("no floor in the Farm")
	if not same.call(px.call(-10.0, -3.0), COL_BLOCK):
		f.append("no cubicle island at (-10, -3)")
	if (px.call(-30.0, 0.0) as Color).a > 0.01:
		f.append("the light well (-30, 0) has a floor")
	# you: in the middle, and the camera's forward straight up
	var me = _my_body()
	if me == null:
		f.append("no body for the host")
	elif center.distance_to(Vector2(me.global_position.x, me.global_position.z)) > 0.5:
		f.append("centre %s is not the host %s" % [str(center), str(me.global_position)])
	if to_map(center).distance_to(size * 0.5) > 0.5:
		f.append("you are not in the middle of the radar")
	if absf(size.x - SIZE) > 0.5 or position.x > 40 or position.y > 40:
		f.append("not a %d px radar in the top-left (pos %s size %s)" % [SIZE, str(position), str(size)])
	var keep := yaw
	for yw in [0.0, 0.7, -2.2]:
		yaw = yw
		var fwd := Vector2(-sin(yw), -cos(yw))
		var up := to_map(center + fwd * 5.0) - size * 0.5
		var right := to_map(center + Vector2(cos(yw), -sin(yw)) * 5.0) - size * 0.5
		if absf(up.x) > 0.5 or up.y > -1.0 or absf(right.y) > 0.5 or right.x < 1.0:
			f.append("yaw %.1f: forward lands at %s, right at %s" % [yw, str(up), str(right)])
	yaw = keep
	# teammates
	var seen := {}
	for e in mates:
		seen[int(e[0])] = bool(e[3])
	if not seen.has(900) or seen[900]:
		f.append("Kevin (up) missing or marked down: %s" % str(seen))
	if not seen.has(901) or not seen[901]:
		f.append("Jess (down) missing or not marked down: %s" % str(seen))
	if seen.has(902):
		f.append("Barb (benched) shows")
	if seen.has(mode._my_id()):
		f.append("you are listed as a teammate")
	# coworkers
	var cr = mode.crowd
	var near_p := Vector2(float(cr.z[_lab.near].x), float(cr.z[_lab.near].z)) if cr.z.has(_lab.near) else Vector2.INF
	var wall_p := Vector2(float(cr.z[_lab.walled].x), float(cr.z[_lab.walled].z)) if cr.z.has(_lab.walled) else Vector2.INF
	var got_near := false
	var got_wall := false
	for zp in zeds:
		got_near = got_near or (zp as Vector2).distance_to(near_p) < 0.5
		got_wall = got_wall or (zp as Vector2).distance_to(wall_p) < 0.5
	if not got_near:
		f.append("the coworker 4 m away isn't shown")
	if got_wall:
		f.append("the coworker behind the Corner Office wall is shown")
	# rooms + icons
	if not rooms_open[Floor.FARM] or rooms_open[Floor.CONFERENCE]:
		f.append("rooms_open wrong before any door: %s" % str(rooms_open))
	var kinds := {}
	for e in icons:
		kinds[str(e[0])] = int(kinds.get(str(e[0]), 0)) + 1
	if int(kinds.get("box", 0)) < 1 or int(kinds.get("perk", 0)) != Floor.PERKS.size() or not kinds.has("power") or not kinds.has("augmentor") or not kinds.has("elevator"):
		f.append("icons %s" % str(kinds))
	return f
