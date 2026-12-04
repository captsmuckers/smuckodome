extends Node
## Backyard Paintball HUD (every peer that draws). Widgets, no sentences:
##   centre        crosshair (four ticks that open with your spread, red over an enemy), hit marker X
##                 (white, yellow for a headshot, big red for an elimination), floating damage numbers
##   round the centre  paint splats pointing at whoever just hit you; paint drips at the edges when hurt
##   bottom left   paint health bar (+ when it's coming back)
##   bottom right  AMMO: magazine big, reserve small, weapon name, a pip per ball, reload bar, low flash
##   top           score bar: RED points | round + clock | BLUE points, a pip per player (hollow = out),
##                 the round's problems as chips
##   top right     kill feed: "Ann [marker] Bob" in team colours, a target icon for headshots
##   centre panel  scoreboard: hold Tab / Back, for a few seconds after you're out, and between rounds
## Reads the mode's client state (paintball.gd _st, board, feed) and the HUD dictionary ("pb", "pbp").

const Guns = preload("res://scripts/modes/paintball/guns.gd")
const UI = preload("res://scripts/ui/theme.gd")
const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
const TEAM_NAMES := ["RED", "BLUE"]
const PROBLEMS := ["sprinklers", "dog", "blower", "mower", "storm", "supply"]   # paintball.gd PROBLEMS (the wire index)
const PROBLEM_NAMES := {"sprinklers": "SPRINKLERS", "dog": "BISCUIT", "blower": "LEAF BLOWER", "mower": "ROBO-MOWER",
	"storm": "STORM", "supply": "SUPPLY DROPS"}
const INK := Color(0.1, 0.08, 0.16)

var m = null                    # paintball.gd
var force_board := false        # screenshots
var _layer: CanvasLayer
var _c: Control
var _font: Font
var _bold: Font
var _hm := []                   # hit marker: [t0, head, kill]
var _nums: Array = []           # [pos3d, dmg, t0, head]
var _hurts: Array = []          # [from pos3d, t0]
var _shot_t := -10.0
var _out_t := -10.0
var _gust_t := -10.0
var _gust_dir := 1.0
var _over_enemy := false
var _hidden: Array = []         # HUD nodes we hid (restored on exit)


func _ready() -> void:
	_font = ThemeDB.fallback_font
	_bold = UI.bold()
	_layer = CanvasLayer.new()
	_layer.layer = 1
	add_child(_layer)
	_c = Control.new()
	_c.set_anchors_preset(Control.PRESET_FULL_RECT)
	_c.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_c.draw.connect(_draw)
	_layer.add_child(_c)


func _now() -> float:
	return Time.get_ticks_msec() * 0.001


func hit_marker(dmg: int, head: bool, kill: bool, at: Vector3) -> void:
	_hm = [_now(), head, kill]
	_nums.append([at + Vector3.UP * 0.4, dmg, _now(), head])
	if _nums.size() > 8:
		_nums.pop_front()


func hurt(from: Vector3, _dmg: int) -> void:
	_hurts.append([from, _now()])
	if _hurts.size() > 6:
		_hurts.pop_front()


func on_shot() -> void:
	_shot_t = _now()


func on_out() -> void:
	_out_t = _now()


func blower_warn(dir: float) -> void:
	_gust_t = _now()
	_gust_dir = dir


## Hide the default HUD bits we replace (the aim dot, the corner hint and player list); put them back on exit.
func _hide_defaults() -> void:
	var h = m.game.hud if m != null and m.game != null else null
	if h == null or not is_instance_valid(h):
		return
	for k in ["crosshair", "_hint", "_players"]:
		var n = h.get(k)
		if n is CanvasItem and n.visible:
			n.visible = false
			if not _hidden.has(n):
				_hidden.append(n)


func restore() -> void:
	for n in _hidden:
		if is_instance_valid(n):
			n.visible = true
	_hidden.clear()


func _exit_tree() -> void:
	restore()


func _process(_dt: float) -> void:
	if m == null or m.game == null:
		return
	var h = m.game.hud
	var show: bool = h != null and is_instance_valid(h) and h.visible and not h._results.visible and not h.blocking() and not h._pregame_on
	_layer.visible = show
	if show:
		_hide_defaults()
	_c.queue_redraw()


# ------------------------------------------------------------------ drawing

func _draw() -> void:
	if m == null or m.game == null or not multiplayer.has_multiplayer_peer():
		return
	var vs := _c.size
	var me = m._me()
	var st: Dictionary = m._st.get(Net.my_id(), {})
	var hd: Dictionary = m.game.hud.last_hud if m.game.hud != null else {}
	var pb: Array = Array(hd.get("pb", PackedInt32Array()))
	var probs: Array = []
	for i in hd.get("pbp", PackedByteArray()):
		if int(i) >= 0 and int(i) < PROBLEMS.size():
			probs.append(PROBLEMS[int(i)])
	_draw_top(vs, pb, probs)
	_draw_feed(vs)
	var alive: bool = me != null and not st.is_empty() and not (int(st.fl) & 1) and not Net.spectating
	if alive:
		_draw_hurt(vs, me, st)
		_draw_crosshair(vs, me, st)
		_draw_numbers(vs)
		_draw_health(vs, st)
		_draw_ammo(vs, st)
	var tab: bool = Input.is_action_pressed("scores") and m.get_window().has_focus() and not (m.game.hud != null and m.game.hud._practice_on)   # (practice: Tab = the how-to-play card)
	var between: bool = pb.size() > 6 and int(pb[6]) > 0 and int(pb[2]) > 0
	if tab or force_board or _now() - _out_t < 5.0 or between:
		_draw_board(vs, pb)
	if _now() - _gust_t < 2.6:
		_chip(Vector2(vs.x * 0.5, 150), "GUST " + ("v" if _gust_dir > 0 else "^"), Color(1, 0.85, 0.3), 22)


func _text(pos: Vector2, s: String, size: int, col: Color, align := HORIZONTAL_ALIGNMENT_LEFT, width := -1.0, bold := true, outline := 6) -> void:
	var f := _bold if bold else _font
	if outline > 0:
		_c.draw_string_outline(f, pos, s, align, width, size, outline, Color(INK, 0.85 * col.a))
	_c.draw_string(f, pos, s, align, width, size, col)


func _panel(r: Rect2, bg := Color(0.08, 0.06, 0.14, 0.72), radius := 10.0) -> void:
	var sb := StyleBoxFlat.new()
	sb.bg_color = bg
	sb.set_corner_radius_all(int(radius))
	sb.border_color = Color(1, 1, 1, 0.12)
	sb.set_border_width_all(2)
	sb.anti_aliasing = true
	_c.draw_style_box(sb, r)


func _chip(center: Vector2, s: String, col: Color, size := 16) -> void:
	var w := _bold.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x + 20.0
	var r := Rect2(center.x - w * 0.5, center.y - size * 0.75, w, size * 1.5)
	_panel(r, Color(0.08, 0.06, 0.14, 0.78), size * 0.5)
	_text(Vector2(r.position.x, center.y + size * 0.36), s, size, col, HORIZONTAL_ALIGNMENT_CENTER, w, true, 0)


## The crosshair: four ticks whose gap is your spread on screen, red while it's over an enemy.
func _draw_crosshair(vs: Vector2, me, st: Dictionary) -> void:
	var c := vs * 0.5
	var rig = m.game.rig
	var fov: float = rig.cam.fov if rig != null and rig.cam != null else 62.0
	var spread: float = m.my_spread()
	var px: float = tan(deg_to_rad(spread)) / tan(deg_to_rad(fov * 0.5)) * vs.y * 0.5
	var gap := clampf(px, 3.0, 140.0) + 3.0
	var kick := clampf(1.0 - (_now() - _shot_t) / 0.08, 0.0, 1.0) * 3.0
	gap += kick
	_over_enemy = _enemy_under(me)
	var col := Color(1.0, 0.25, 0.22) if _over_enemy else Color(1, 1, 1, 0.95)
	var reloading: bool = (int(st.fl) & 2) != 0
	if reloading:
		col = Color(1, 1, 1, 0.45)
	var L := 11.0
	var sh := Color(0, 0, 0, 0.6)
	for d in [Vector2(1, 0), Vector2(-1, 0), Vector2(0, 1), Vector2(0, -1)]:
		var a: Vector2 = c + d * gap
		var b: Vector2 = c + d * (gap + L)
		_c.draw_line(a, b, sh, 6.0, true)
		_c.draw_line(a, b, col, 3.0, true)
	_c.draw_circle(c, 3.4, sh)
	_c.draw_circle(c, 2.2, col)
	if reloading:
		var f: float = st.rl
		_c.draw_arc(c, 16.0, -PI * 0.5, -PI * 0.5 + TAU * f, 40, Color(0, 0, 0, 0.5), 5.0, true)
		_c.draw_arc(c, 16.0, -PI * 0.5, -PI * 0.5 + TAU * f, 40, Color(1, 0.9, 0.4), 2.5, true)
	# Hit marker
	if not _hm.is_empty():
		var age: float = _now() - float(_hm[0])
		var kill: bool = _hm[2]
		var dur := 0.45 if kill else 0.26
		if age < dur:
			var hc := Color(1.0, 0.22, 0.2) if kill else (Color(1.0, 0.85, 0.2) if _hm[1] else Color.WHITE)
			hc.a = 1.0 - age / dur
			var r0 := 9.0 + (6.0 if kill else 0.0) + age * 24.0
			var r1 := r0 + (14.0 if kill else 10.0)
			for d in [Vector2(1, 1), Vector2(-1, 1), Vector2(1, -1), Vector2(-1, -1)]:
				var dn: Vector2 = d.normalized()
				_c.draw_line(c + dn * r0, c + dn * r1, Color(0, 0, 0, hc.a * 0.6), 5.0 if kill else 4.0, true)
				_c.draw_line(c + dn * r0, c + dn * r1, hc, 3.0 if kill else 2.2, true)


## Is an enemy under the crosshair? (the camera ray against their bodies, before any wall)
func _enemy_under(me) -> bool:
	var rig = m.game.rig
	if rig == null or rig.cam == null or me == null:
		return false
	var o: Vector3 = rig.cam.global_position
	var a: Vector3 = rig.aim()
	var far := 60.0
	var rids: Array = []
	for q in m.game.players_by_peer.values():
		if is_instance_valid(q):
			rids.append(q.get_rid())
	var rq := PhysicsRayQueryParameters3D.create(o, o + a * far)
	rq.exclude = rids
	rq.collision_mask = 1
	var hit: Dictionary = m.get_world_3d().direct_space_state.intersect_ray(rq)
	var lim := 1.0 if hit.is_empty() else o.distance_to(hit["position"]) / far
	for q in m.game.players_by_peer.values():
		if not is_instance_valid(q) or q == me or q.team == me.team or q.team < 0:
			continue
		var qs: Dictionary = m._st.get(q.peer_id, {})
		if qs.is_empty() or (int(qs.fl) & 1):
			continue
		var h := Guns.capsule_hit(o, o + a * far, q.global_position, q.global_basis.y, (int(qs.fl) & 4) != 0, q.team < 2 and m._cl_heads[q.team])
		if not h.is_empty() and float(h.t) < lim:
			return true
	return false


func _draw_numbers(vs: Vector2) -> void:
	var cam = m.game.rig.cam if m.game.rig != null else null
	var keep: Array = []
	for n in _nums:
		var age: float = _now() - float(n[2])
		if age > 0.75 or cam == null:
			continue
		keep.append(n)
		var p3: Vector3 = n[0] + Vector3.UP * age * 0.9
		if cam.is_position_behind(p3):
			continue
		var sp: Vector2 = cam.unproject_position(p3)
		sp *= vs / Vector2(m.get_viewport().get_visible_rect().size)
		var col := Color(1.0, 0.85, 0.2) if n[3] else Color.WHITE
		col.a = 1.0 - maxf(0.0, age - 0.4) / 0.35
		var size := 26 if n[3] else 22
		_text(sp + Vector2(-30, 0), str(int(n[1])), size, col, HORIZONTAL_ALIGNMENT_CENTER, 60.0, true, 7)
	_nums = keep


## Got hit: a paint splat on the ring round the centre, pointing at the shooter; drips at the edges.
func _draw_hurt(vs: Vector2, me, st: Dictionary) -> void:
	var c := vs * 0.5
	var rig = m.game.rig
	var keep: Array = []
	var my_team: int = me.team
	var col: Color = TEAM_COLORS[1 - clampi(my_team, 0, 1)]
	for hu in _hurts:
		var age: float = _now() - float(hu[1])
		if age > 1.5:
			continue
		keep.append(hu)
		if rig == null:
			continue
		var to: Vector3 = (hu[0] as Vector3) - me.global_position
		var fwd: Vector3 = -rig.cam.global_basis.z
		var right: Vector3 = rig.cam.global_basis.x
		var ang := atan2(to.dot(right), to.dot(Vector3(fwd.x, 0, fwd.z).normalized()))
		var dir := Vector2(sin(ang), -cos(ang))
		var a := clampf(1.0 - age / 1.5, 0.0, 1.0)
		var at := c + dir * minf(vs.y * 0.3, 210.0)
		var cc := Color(col, 0.85 * a)
		_c.draw_circle(at, 22.0, cc)
		for k in 5:
			var off := dir.rotated(k * 1.3 - 2.6) * (22.0 + 6.0 * (k % 2))
			_c.draw_circle(at + off, 8.0 + (k % 3) * 2.0, cc)
		_c.draw_circle(at + dir * 34.0, 6.0, cc)
	_hurts = keep
	# Paint creeping in from the corners while you're low
	var hp: float = st.hp
	if hp < 40.0:
		var k: float = (40.0 - hp) / 40.0
		for cn: Vector2 in [Vector2(0, 0), Vector2(vs.x, 0), Vector2(0, vs.y), Vector2(vs.x, vs.y)]:
			for ring in 3:
				var rr: float = (90.0 + 70.0 * k) * (1.0 - ring * 0.22)
				_c.draw_circle(cn, rr, Color(col, 0.10 + 0.08 * k))
			for d in 3:
				var dv: Vector2 = (vs * 0.5 - cn).normalized().rotated((d - 1) * 0.45)
				_c.draw_circle(cn + dv * (110.0 + 60.0 * k), 9.0 + 5.0 * k, Color(col, 0.25 * k + 0.1))


func _draw_health(vs: Vector2, st: Dictionary) -> void:
	var r := Rect2(24, vs.y - 78, 320, 54)
	_panel(r)
	var hp: float = st.hp
	var f := clampf(hp / Guns.HP, 0.0, 1.0)
	var bar := Rect2(r.position.x + 96, r.position.y + 16, 208, 22)
	_c.draw_rect(bar, Color(0, 0, 0, 0.45))
	var fc := Color(0.35, 0.85, 0.45).lerp(Color(1.0, 0.8, 0.25), clampf((70.0 - hp) / 30.0, 0.0, 1.0))
	if hp < 35.0:
		fc = Color(1.0, 0.3, 0.25) if fmod(_now(), 0.6) < 0.4 else Color(1.0, 0.55, 0.4)
	_c.draw_rect(Rect2(bar.position, Vector2(bar.size.x * f, bar.size.y)), fc)
	for i in range(1, 4):   # quarter ticks
		var x := bar.position.x + bar.size.x * i / 4.0
		_c.draw_line(Vector2(x, bar.position.y), Vector2(x, bar.end.y), Color(0, 0, 0, 0.35), 2.0)
	# a paint-drop icon
	var ic := Vector2(r.position.x + 22, r.position.y + 29)
	_c.draw_circle(ic + Vector2(0, 3), 8.0, fc)
	_c.draw_colored_polygon(PackedVector2Array([ic + Vector2(-6.8, -1), ic + Vector2(0, -13), ic + Vector2(6.8, -1)]), fc)
	_text(Vector2(r.position.x + 32, r.position.y + 40), str(int(ceil(hp))), 28, Color.WHITE, HORIZONTAL_ALIGNMENT_CENTER, 60.0, true, 5)
	if int(st.fl) & 32:
		_text(Vector2(bar.end.x - 26, bar.position.y + 20), "+", 24, Color(0.75, 1.0, 0.75), HORIZONTAL_ALIGNMENT_CENTER, 22.0)


## AMMO: the magazine big, the reserve small, the weapon, a pip per ball, a reload bar, a low-ammo flash.
func _draw_ammo(vs: Vector2, st: Dictionary) -> void:
	var wid: String = Guns.IDS[int(st.w)]
	var wd := Guns.w(wid)
	var cap: int = wd.mag
	var mag: int = m.pred_mag if m.pred_mag >= 0 else int(st.mag)
	var res: int = st.res
	var reloading: bool = (int(st.fl) & 2) != 0
	var r := Rect2(vs.x - 284, vs.y - 118, 260, 94)
	var low := mag <= maxi(1, int(cap * 0.25))
	var flash := low and fmod(_now(), 0.5) < 0.25 and not reloading
	_panel(r, Color(0.35, 0.05, 0.08, 0.78) if flash else Color(0.08, 0.06, 0.14, 0.72))
	var mc := Color.WHITE
	if mag == 0:
		mc = Color(1.0, 0.3, 0.25)
	elif low:
		mc = Color(1.0, 0.62, 0.25)
	_text(Vector2(r.position.x + 14, r.position.y + 22), str(wd.name), 15, Color(1, 0.92, 0.6), HORIZONTAL_ALIGNMENT_LEFT, -1, true, 0)
	_text(Vector2(r.position.x + 10, r.position.y + 72), str(mag), 50, mc, HORIZONTAL_ALIGNMENT_RIGHT, 92.0, true, 7)
	_text(Vector2(r.position.x + 108, r.position.y + 70), "/ %d" % res, 24, Color(1, 1, 1, 0.75) if res > 0 else Color(1, 0.4, 0.3), HORIZONTAL_ALIGNMENT_LEFT, -1, true, 4)
	# Pips: one per ball in the magazine
	var px0 := r.position.x + 172.0
	var cols := 5 if cap > 10 else cap
	var rows := int(ceil(cap / float(cols)))
	var step := 15.0
	for i in cap:
		var cx := px0 + (i % cols) * step
		var cy := r.position.y + 22.0 + (i / cols) * (54.0 / maxf(rows, 1)) + (6.0 if rows <= 2 else 0.0)
		var full := i < mag
		var pr := 5.0 if cap > 10 else 6.5
		_c.draw_circle(Vector2(cx, cy), pr, Color(TEAM_COLORS[clampi(m._me().team if m._me() != null else 0, 0, 1)], 0.95) if full else Color(1, 1, 1, 0.15))
	if reloading:
		var f: float = st.rl
		var bar := Rect2(r.position.x + 12, r.end.y - 14, r.size.x - 24, 7)
		_c.draw_rect(bar, Color(0, 0, 0, 0.5))
		_c.draw_rect(Rect2(bar.position, Vector2(bar.size.x * f, bar.size.y)), Color(1, 0.85, 0.3))
		_chip(Vector2(r.position.x + r.size.x * 0.5, r.position.y - 16), "RELOADING", Color(1, 0.85, 0.3), 15)
	elif mag == 0 and res == 0:
		_chip(Vector2(r.position.x + r.size.x * 0.5, r.position.y - 16), "NO PAINT", Color(1, 0.4, 0.3), 15)


## Top: RED points | round + clock | BLUE points, a pip per player under each (hollow = out), problem chips.
func _draw_top(vs: Vector2, pb: Array, probs: Array) -> void:
	if pb.size() < 11:
		return
	var cx := vs.x * 0.5
	var y := 12.0
	var mid := Rect2(cx - 62, y, 124, 54)
	_panel(mid, Color(0.08, 0.06, 0.14, 0.8))
	var secs: int = pb[3]
	var ot: bool = pb.size() > 11 and int(pb[11]) == 1
	_text(Vector2(mid.position.x, y + 20), "OVERTIME" if ot else "ROUND %d" % maxi(1, int(pb[2])), 14, Color(1, 0.45, 0.35) if ot else Color(1, 0.92, 0.6), HORIZONTAL_ALIGNMENT_CENTER, mid.size.x, true, 0)
	var clock := "%d:%02d" % [secs / 60, secs % 60] if secs >= 0 else "--"
	_text(Vector2(mid.position.x, y + 46), clock, 26, Color(1, 0.4, 0.35) if secs >= 0 and secs <= 10 else Color.WHITE, HORIZONTAL_ALIGNMENT_CENTER, mid.size.x, true, 0)
	for t in 2:
		var w := 92.0
		var r := Rect2(cx - 62 - 6 - w if t == 0 else cx + 62 + 6, y, w, 54)
		_panel(r, Color(TEAM_COLORS[t].darkened(0.25), 0.88))
		_text(Vector2(r.position.x, y + 44), str(int(pb[t])), 38, Color.WHITE, HORIZONTAL_ALIGNMENT_CENTER, w, true, 5)
		# best of 3: two win dots
		for k in 2:
			var dx := (r.position.x + 12 + k * 14) if t == 0 else (r.end.x - 12 - k * 14)
			var won: bool = int(pb[t]) > k
			_c.draw_circle(Vector2(dx, y + 12), 4.5, Color.WHITE if won else Color(1, 1, 1, 0.25))
		# alive pips
		var n: int = pb[9 + t]
		var alive: int = pb[7 + t]
		for i in n:
			var px := (r.end.x - 9 - i * 16.0) if t == 0 else (r.position.x + 9 + i * 16.0)
			var p := Vector2(px, y + 66)
			if i < alive:
				_c.draw_circle(p, 6.0, TEAM_COLORS[t].lightened(0.3))
				_c.draw_arc(p, 6.0, 0, TAU, 16, INK, 1.5, true)
			else:
				_c.draw_arc(p, 5.0, 0, TAU, 16, Color(1, 1, 1, 0.5), 2.0, true)
				_c.draw_line(p + Vector2(-3, -3), p + Vector2(3, 3), Color(1, 1, 1, 0.5), 2.0)
	# problems
	var x0 := cx - (probs.size() - 1) * 75.0
	for i in probs.size():
		_chip(Vector2(x0 + i * 150.0, y + 94), str(PROBLEM_NAMES.get(probs[i], probs[i])), Color(1, 0.85, 0.35), 14)


## Kill feed, top right: "Ann [icon] Bob", newest at the top, 6 s each.
func _draw_feed(vs: Vector2) -> void:
	var y := 16.0
	var now: float = m._cl_t
	var rows := 0
	for i in range(m.feed.size() - 1, -1, -1):
		var e: Array = m.feed[i]
		var age: float = now - float(e[0])
		if age > 6.0 or rows >= 5:
			continue
		rows += 1
		var a := clampf((6.0 - age) / 0.5, 0.0, 1.0)
		var kn: String = m._nm(int(e[1])) if int(e[1]) != 0 else ""
		var vn: String = m._nm(int(e[2]))
		var size := 16
		var kw := _bold.get_string_size(kn, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
		var vw := _bold.get_string_size(vn, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
		var iw := 34.0 + (18.0 if e[4] else 0.0)
		var w := kw + vw + iw + 28.0
		var r := Rect2(vs.x - 16 - w, y, w, 28)
		var mine: bool = int(e[1]) == Net.my_id() or int(e[2]) == Net.my_id()
		_panel(r, Color(0.3, 0.26, 0.08, 0.8 * a) if mine else Color(0.08, 0.06, 0.14, 0.72 * a), 8)
		var kc: Color = TEAM_COLORS[clampi(int(e[5]), 0, 1)].lightened(0.35)
		var vc: Color = TEAM_COLORS[clampi(int(e[6]), 0, 1)].lightened(0.35)
		kc.a = a
		vc.a = a
		_text(Vector2(r.position.x + 10, y + 20), kn, size, kc, HORIZONTAL_ALIGNMENT_LEFT, -1, true, 0)
		var ic := Vector2(r.position.x + 14 + kw + 17, y + 14)
		_weapon_icon(ic, int(e[3]), Color(1, 1, 1, a))
		if e[4]:
			_c.draw_arc(ic + Vector2(24, 0), 6.0, 0, TAU, 16, Color(1, 0.85, 0.2, a), 2.0, true)
			_c.draw_circle(ic + Vector2(24, 0), 2.0, Color(1, 0.85, 0.2, a))
		_text(Vector2(r.end.x - 10 - vw, y + 20), vn, size, vc, HORIZONTAL_ALIGNMENT_LEFT, -1, true, 0)
		y += 32.0


## A tiny side view of a weapon (kill feed): body, barrel, hopper; a splat for the splatter.
func _weapon_icon(c: Vector2, widx: int, col: Color) -> void:
	match widx:
		1:   # slugger: long
			_c.draw_rect(Rect2(c + Vector2(-14, -3), Vector2(26, 6)), col)
			_c.draw_rect(Rect2(c + Vector2(-16, 1), Vector2(5, 8)), col)
			_c.draw_circle(c + Vector2(-2, -6), 4.0, col)
		2:   # splatter: stubby with a spread
			_c.draw_rect(Rect2(c + Vector2(-10, -4), Vector2(16, 8)), col)
			_c.draw_rect(Rect2(c + Vector2(-10, 2), Vector2(5, 8)), col)
			for k in 3:
				_c.draw_circle(c + Vector2(10, -5 + k * 5), 2.0, col)
		_:   # marker
			_c.draw_rect(Rect2(c + Vector2(-11, -3), Vector2(20, 6)), col)
			_c.draw_rect(Rect2(c + Vector2(-9, 1), Vector2(5, 8)), col)
			_c.draw_circle(c + Vector2(-2, -7), 5.0, col)
			_c.draw_circle(c + Vector2(13, 0), 2.5, col)


## The scoreboard: two team columns; name, OUTS, DOWNS, HITS, DMG. You're highlighted.
func _draw_board(vs: Vector2, pb: Array) -> void:
	var rows := [[], []]
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		if not is_instance_valid(p) or p.team < 0 or p.team > 1:
			continue
		var bd: Array = m.board.get(pid, [0, 0, 0, 0, 0, p.team])
		var st: Dictionary = m._st.get(pid, {})
		rows[p.team].append([pid, p.pname, bd, not st.is_empty() and (int(st.fl) & 1) != 0])
	for t in 2:
		rows[t].sort_custom(func(a, b): return a[2][0] > b[2][0] or (a[2][0] == b[2][0] and a[2][3] > b[2][3]))
	var n: int = maxi(rows[0].size(), rows[1].size())
	var colw := 360.0
	var h := 70.0 + n * 30.0
	var r := Rect2(vs.x * 0.5 - colw - 10, vs.y * 0.5 - h * 0.5 - 20, colw * 2 + 20, h)
	_panel(r, Color(0.06, 0.05, 0.1, 0.86), 14)
	if m.map != null:
		_text(Vector2(r.position.x, r.position.y - 10), m.map.name, 18, Color(1, 0.92, 0.6), HORIZONTAL_ALIGNMENT_CENTER, r.size.x)
	var heads := ["OUTS", "DOWNS", "HITS", "DMG"]
	for t in 2:
		var x0 := r.position.x + 10 + t * (colw + 10) - (0 if t == 0 else 10)
		var hr := Rect2(x0, r.position.y + 8, colw - 10 + (10 if t == 1 else 0), 30)
		_c.draw_rect(hr, Color(TEAM_COLORS[t].darkened(0.2), 0.9))
		_text(Vector2(hr.position.x + 10, hr.position.y + 22), TEAM_NAMES[t], 18, Color.WHITE)
		if pb.size() > 1:
			_text(Vector2(hr.position.x + 70, hr.position.y + 22), str(int(pb[t])), 18, Color(1, 0.92, 0.6))
		for k in heads.size():
			_text(Vector2(x0 + 150 + k * 52, hr.position.y + 21), heads[k], 11, Color(1, 1, 1, 0.8), HORIZONTAL_ALIGNMENT_CENTER, 50.0, true, 0)
		for i in rows[t].size():
			var row: Array = rows[t][i]
			var y: float = r.position.y + 48 + i * 30
			if int(row[0]) == Net.my_id():
				_c.draw_rect(Rect2(x0, y - 2, hr.size.x, 28), Color(1, 0.85, 0.3, 0.18))
			var nc := Color(1, 1, 1, 0.45) if row[3] else Color.WHITE
			var nm: String = row[1]
			if nm.length() > 14:
				nm = nm.substr(0, 13) + "."
			_c.draw_circle(Vector2(x0 + 14, y + 12), 5.0, TEAM_COLORS[t] if not row[3] else Color(1, 1, 1, 0.25))
			_text(Vector2(x0 + 26, y + 19), nm, 16, nc, HORIZONTAL_ALIGNMENT_LEFT, -1, true, 0)
			var bd: Array = row[2]
			var vals := [bd[0], bd[1], bd[2], bd[3]]
			for k in vals.size():
				_text(Vector2(x0 + 150 + k * 52, y + 19), str(int(vals[k])), 16, nc, HORIZONTAL_ALIGNMENT_CENTER, 50.0, true, 0)
