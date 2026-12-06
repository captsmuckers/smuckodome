extends Node
## Lunch Wars combat feel (round 5; client presentation only, owned by lunch_ui.gd). What makes a League / Dota
## hit read as a hit, on our toy kids:
##   - hit flash: the target goes white for a few frames (orange on a crit);
##   - hit stop: the attacker's and the target's animations freeze ~70 ms when you are one of them;
##   - flinch: toys squash; kids get knocked back by the server already;
##   - sparks and a pop at the impact, an impact sound by what was hit;
##   - numbers that punch in: white, orange "CRIT!", violet ability damage, gold killing blow, red on yourself;
##   - a red edge on the screen when you get hurt, screen shake only on big hits (your crits, KOs, ultimates,
##     tower shots, hits over 12% of your HP) and never with Settings > Video > Screen effects off;
##   - a red ring under what your basic attack would hit (target feel) and an instant local swing on the press;
##   - KO callouts: a banner with both kids and one or two words (FIRST BLOOD, DOUBLE KO...);
##   - ground telegraphs (line()).
## The server sends hit events (lunch_wars.gd hit_fx); nothing here changes the game.

const H = preload("res://scripts/modes/lunch_heroes.gd")
const Audio = preload("res://scripts/audio.gd")
const Video = preload("res://scripts/video.gd")
const Interp = preload("res://scripts/interp.gd")
const Teams = preload("res://scripts/teams.gd")

const FLASH_T := 0.08
const STOP_T := 0.07
const SQUASH_T := 0.16
const SHAKE_MAX := 0.35         # metres of camera offset at full trauma
const C_CRIT := Color(1.0, 0.55, 0.15)
const C_ABIL := Color(0.78, 0.55, 1.0)
const C_KILL := Color(1.0, 0.85, 0.2)
const C_HURT := Color(1.0, 0.3, 0.25)

var ui                      # lunch_ui.gd
var m                       # the mode
var game
var _root: Node3D           # world fx
var _flash := {}            # node instance id -> {until, saved: [[mesh, overlay]]}
var _stops: Array = []      # [[AnimationPlayer, until]]
var _squash := {}           # node instance id -> {node, t, base: [[child, scale]]}
var _sparks: Array = []     # [{node, v, t, life}]
var _nums: Array = []       # [{label, t, base}]
var _lines: Array = []      # [{node, born, dur}]
var _trauma := 0.0
var _hurt := 0.0
var _vig: ColorRect
var _banner: PanelContainer
var _banner_t := -1.0
var _ring: MeshInstance3D
var _mats := {}
var _swing_cd := 0.0
var _swing_off := 0.0
var _was_slap := false
var stats := {"hits": 0, "flashes": 0, "stops": 0, "shakes": 0, "nums": 0, "callouts": 0, "first_hit_ms": -1}   # (labs / screenshots)


func setup(owner_ui, hud_root: Control) -> void:
	ui = owner_ui
	m = ui.m
	game = ui.game
	_root = Node3D.new()
	_root.name = "LunchFeel"
	m.add_child(_root)
	# The red edge when you get hurt.
	_vig = ColorRect.new()
	_vig.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_vig.set_anchors_preset(Control.PRESET_FULL_RECT)
	var sm := ShaderMaterial.new()
	var sh := Shader.new()
	sh.code = """shader_type canvas_item;
uniform float amount = 0.0;
void fragment() {
	vec2 d = UV - vec2(0.5);
	float e = smoothstep(0.28, 0.75, length(d * vec2(1.25, 1.0)));
	COLOR = vec4(0.85, 0.05, 0.05, e * amount);
}"""
	sm.shader = sh
	_vig.material = sm
	hud_root.add_child(_vig)
	hud_root.move_child(_vig, 0)
	# The KO banner (top middle, under the score bar).
	_banner = PanelContainer.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.08, 0.05, 0.12, 0.88)
	sb.border_color = Color(1, 0.85, 0.3, 0.9)
	sb.set_border_width_all(3)
	sb.set_corner_radius_all(16)
	sb.content_margin_left = 16
	sb.content_margin_right = 16
	sb.content_margin_top = 6
	sb.content_margin_bottom = 6
	_banner.add_theme_stylebox_override("panel", sb)
	_banner.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_banner.anchor_left = 0.5
	_banner.anchor_right = 0.5
	_banner.offset_top = 150
	_banner.visible = false
	hud_root.add_child(_banner)
	# The target ring.
	_ring = MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.5
	tm.outer_radius = 0.62
	tm.rings = 24
	tm.ring_segments = 6
	_ring.mesh = tm
	_ring.material_override = _mat(Color(1.0, 0.25, 0.2, 0.85))
	_ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_ring.scale = Vector3(1, 0.15, 1)
	_ring.visible = false
	_root.add_child(_ring)


## Shared spark / puff meshes by size (2026-12-05 perf pass: a new mesh per spark was a GPU upload each,
## dozens a second in a big fight). Nothing resizes them after they're made (sparks scale the node).
var _meshes := {}


func _box(e: float) -> BoxMesh:
	var k := "b%.3f" % e
	if not _meshes.has(k):
		var bm := BoxMesh.new()
		bm.size = Vector3(e, e, e)
		_meshes[k] = bm
	return _meshes[k]


func _sphere(r: float, seg: int, rings: int) -> SphereMesh:
	var k := "s%.3f|%d|%d" % [r, seg, rings]
	if not _meshes.has(k):
		var sp := SphereMesh.new()
		sp.radius = r
		sp.height = r * 2.0
		sp.radial_segments = seg
		sp.rings = rings
		_meshes[k] = sp
	return _meshes[k]


func _mat(c: Color, add := false) -> StandardMaterial3D:
	var k := "%s%s" % [c.to_html(), add]
	if _mats.has(k):
		return _mats[k]
	var mt := StandardMaterial3D.new()
	mt.albedo_color = c
	mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	if add:
		mt.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	mt.cull_mode = BaseMaterial3D.CULL_DISABLED
	_mats[k] = mt
	return mt


func _fx_scale() -> float:
	match Video.screen_fx():
		"off":
			return 0.0
		"reduced":
			return 0.4
	return 1.0


# ------------------------------------------------------------------ hits

func _node(kind: int, id: int):
	var n = game.players_by_peer.get(id) if kind == 0 else game.entities.get(id)
	return n if n != null and is_instance_valid(n) else null


func hit(kind: int, id: int, at: Vector3, amount: int, flags: int, by_pid: int, victim: int) -> void:
	var me_id: int = Net.my_id()
	var me = game.players_by_peer.get(me_id)
	var mine := by_pid == me_id and me_id != 0
	var on_me := victim == me_id and me_id != 0
	if not mine and not on_me and (me == null or not is_instance_valid(me) or me.global_position.distance_to(at) > 40.0):
		return
	stats.hits += 1
	var crit := (flags & H.HF_CRIT) != 0
	var abil := (flags & H.HF_ABIL) != 0
	var kill := (flags & H.HF_KILL) != 0
	var big := (flags & H.HF_BIG) != 0
	var tower := (flags & H.HF_TOWER) != 0
	var n = _node(kind, id)
	if n != null:
		at = Interp.drawn_pos(n)
		flash(n, C_CRIT if crit else Color(1, 1, 1), FLASH_T * (1.5 if crit or kill else 1.0))
		if kind == 1:
			squash(n, 1.6 if crit or kill else 1.0)
	var mid := at + Vector3.UP * (0.7 if kind == 0 else 0.4)
	var c := C_CRIT if crit else (C_ABIL if abil else (Color(0.6, 0.85, 1.0) if tower else Color(1, 0.95, 0.75)))
	sparks(mid, c, 9 if crit or kill else 5, 1.4 if crit or kill else 1.0)
	# Sound: a kid getting hit grunts; toys clack; crits and kills land heavy.
	var loud := 1.0 if (mine or on_me) else 0.55
	if crit or kill:
		Audio.at("impact_heavy", mid, 1.1 * loud, 1.1 if crit else 0.9)
	elif kind == 0:
		Audio.at("oof", mid, 0.7 * loud)
	else:
		Audio.at("impact_light", mid, 0.8 * loud, 1.1)
	# Hit stop when you're in it (melee feels like it connects).
	if mine or on_me:
		var t_stop := STOP_T * (1.6 if crit or kill else 1.0)
		hit_stop(n, t_stop)
		if mine and game.players_by_peer.has(by_pid):
			hit_stop(game.players_by_peer[by_pid], t_stop)
	# Numbers.
	if mine:
		var txt := str(amount) + ("!" if crit else "")
		number(mid, txt, C_KILL if kill else c, 1.45 if crit else (1.25 if kill else 1.0))
		if stats.first_hit_ms < 0:
			stats.first_hit_ms = Time.get_ticks_msec()
	if on_me:
		number(mid + Vector3(0.35, 0.2, 0), "-%d" % amount, C_HURT, 0.85)
		var mx: float = float(maxi(1, m.client_max_hp(me_id)))
		_hurt = clampf(_hurt + 0.25 + 2.0 * amount / mx, 0.0, 0.9)
	# Shake: big hits only.
	if on_me and (big or tower or kill):
		shake(0.22 if not kill else 0.35)
	elif mine and (crit or kill or (big and abil)):
		shake(0.1 if crit else 0.2)


func flash(n: Node, c: Color, secs: float) -> void:
	var key := n.get_instance_id()
	var now := Time.get_ticks_msec() / 1000.0
	var mat := _mat(Color(c.r, c.g, c.b, 0.55), true)
	if _flash.has(key):
		_flash[key].until = now + secs
		for pair in _flash[key].saved:
			if is_instance_valid(pair[0]):
				(pair[0] as MeshInstance3D).material_overlay = mat
		return
	var saved: Array = []
	for mi in n.find_children("*", "MeshInstance3D", true, false):
		if not (mi as MeshInstance3D).visible:
			continue
		saved.append([mi, (mi as MeshInstance3D).material_overlay])
		(mi as MeshInstance3D).material_overlay = mat
	_flash[key] = {"until": now + secs, "saved": saved}
	stats.flashes += 1


func hit_stop(n, secs: float) -> void:
	if n == null or not is_instance_valid(n):
		return
	var now := Time.get_ticks_msec() / 1000.0
	for ap in (n as Node).find_children("*", "AnimationPlayer", true, false):
		var a := ap as AnimationPlayer
		if a.is_playing():
			a.pause()
			_stops.append([a, now + secs])
			stats.stops += 1


func squash(n: Node, amt: float) -> void:
	var key := n.get_instance_id()
	if not _squash.has(key):
		var base: Array = []
		for ch in n.get_children():
			if ch is Node3D and not (ch is Label3D) and not (ch is CollisionShape3D):
				base.append([ch, (ch as Node3D).scale])
		_squash[key] = {"node": n, "t": 0.0, "amt": amt, "base": base}
	else:
		_squash[key].t = 0.0
		_squash[key].amt = maxf(float(_squash[key].amt), amt)


func sparks(at: Vector3, c: Color, count: int, size: float) -> void:
	if _sparks.size() > 160:
		return
	var mat := _mat(c, true)
	for i in count:
		var mi := MeshInstance3D.new()
		mi.mesh = _box(0.07 * size)
		mi.material_override = mat
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_root.add_child(mi)
		mi.global_position = at
		var v := Vector3(randf_range(-1, 1), randf_range(0.2, 1.2), randf_range(-1, 1)).normalized() * randf_range(3.0, 5.5) * size
		_sparks.append({"node": mi, "v": v, "t": 0.0, "life": randf_range(0.16, 0.26)})
	# A quick pop (a sphere that grows and fades) on top.
	var pop := MeshInstance3D.new()
	pop.mesh = _sphere(0.16 * size, 12, 6)
	pop.material_override = _mat(Color(c.r, c.g, c.b, 0.4), true)
	pop.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_root.add_child(pop)
	pop.global_position = at
	_sparks.append({"node": pop, "v": Vector3.ZERO, "t": 0.0, "life": 0.14, "pop": true})


## A puff left behind a flying shot (fades in 0.18 s).
func trail(at: Vector3, c: Color, size: float) -> void:
	if _sparks.size() > 200:
		return
	var mi := MeshInstance3D.new()
	mi.mesh = _sphere(0.07 * size, 6, 3)
	mi.material_override = _mat(Color(c.r, c.g, c.b, 0.5), true)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_root.add_child(mi)
	mi.global_position = at
	_sparks.append({"node": mi, "v": Vector3.ZERO, "t": 0.0, "life": 0.18, "fade": true})


func number(at: Vector3, txt: String, c: Color, size: float) -> void:
	if _nums.size() > 40:
		return
	var l := Label3D.new()
	l.text = txt
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.no_depth_test = true
	l.fixed_size = true
	l.pixel_size = 0.0009 * size
	l.font_size = 36
	l.outline_size = 10
	l.modulate = c
	l.outline_modulate = Color(0.12, 0.04, 0.06)
	l.render_priority = 5
	_root.add_child(l)
	l.global_position = at + Vector3(randf_range(-0.35, 0.35), 0.45, randf_range(-0.35, 0.35))
	_nums.append({"label": l, "t": 0.0, "base": 0.0009 * size, "dx": randf_range(-0.6, 0.6)})
	stats.nums += 1


func shake(amt: float) -> void:
	var k := _fx_scale()
	if k <= 0.0:
		return
	_trauma = minf(1.0, _trauma + amt * k)
	stats.shakes += 1


## An ability cast: a ring in the hero's colour bursts out along the ground (ultimates: two, bigger, and a shake
## for the caster), with a column of sparks.
func cast_ring(pid: int, slot: int, at: Vector3, c: Color) -> void:
	var ult := slot == 3
	for k in (2 if ult else 1):
		var mi := MeshInstance3D.new()
		var tm := TorusMesh.new()
		tm.inner_radius = 0.85
		tm.outer_radius = 1.0
		tm.rings = 32
		tm.ring_segments = 6
		mi.mesh = tm
		mi.material_override = _mat(Color(c.r, c.g, c.b, 0.8), true).duplicate()
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_root.add_child(mi)
		mi.global_position = Vector3(at.x, at.y - 0.75 + 0.1, at.z)
		_sparks.append({"node": mi, "v": Vector3.ZERO, "t": -0.08 * k, "life": 0.35 if not ult else 0.55, "ring": 3.0 if ult else 1.8})
	sparks(at + Vector3.UP * 0.4, c.lightened(0.3), 10 if ult else 5, 1.2 if ult else 0.9)
	if ult and pid == Net.my_id():
		shake(0.18)


# ------------------------------------------------------------------ telegraphs and callouts

func line(from: Vector3, to: Vector3, width: float, dur: float, kind: String) -> void:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	var len := Vector2(to.x - from.x, to.z - from.z).length()
	bm.size = Vector3(width, 0.03, len)
	mi.mesh = bm
	var c := Color(1.0, 0.3, 0.2, 0.4) if kind == "warn" else Color(1, 1, 1, 0.3)
	mi.material_override = _mat(c).duplicate()
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_root.add_child(mi)
	var mid := (from + to) * 0.5
	mi.global_position = Vector3(mid.x, 0.07, mid.z)
	mi.look_at(Vector3(to.x, 0.07, to.z), Vector3.UP)
	_lines.append({"node": mi, "born": Time.get_ticks_msec() / 1000.0, "dur": dur, "c": c})


func callout(word: String, an: String, ah: int, bn: String, bh: int, team: int, killer: int, victim: int) -> void:
	stats.callouts += 1
	for ch in _banner.get_children():
		ch.queue_free()
	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 12)
	h.alignment = BoxContainer.ALIGNMENT_CENTER
	_banner.add_child(h)
	_face(h, an, ah, team)
	var l := Label.new()
	l.text = word
	l.add_theme_font_size_override("font_size", 34 if word != "KO" else 28)
	var col := C_KILL if word in ["FIRST BLOOD", "SHUT DOWN"] else (C_CRIT if "KO" in word and word != "KO" else Color.WHITE)
	l.add_theme_color_override("font_color", col)
	l.add_theme_color_override("font_outline_color", Color(0.1, 0.03, 0.05))
	l.add_theme_constant_override("outline_size", 8)
	h.add_child(l)
	_face(h, bn, bh, 1 - team)
	_banner.visible = true
	_banner.modulate.a = 1.0
	_banner_t = 0.0
	_banner.reset_size()
	_banner.offset_left = -_banner.get_combined_minimum_size().x * 0.5
	_banner.offset_right = _banner.get_combined_minimum_size().x * 0.5
	_banner.pivot_offset = _banner.get_combined_minimum_size() * 0.5
	Audio.ui("announce_big" if word != "KO" else "announce", 0.8)
	var me_id: int = Net.my_id()
	if killer == me_id or victim == me_id:
		shake(0.3)
		if killer == me_id:
			Audio.ui("slot_coins", 0.7)


func _face(h: HBoxContainer, nm: String, hi: int, team: int) -> void:
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 0)
	h.add_child(box)
	var dot := Panel.new()
	dot.custom_minimum_size = Vector2(44, 44)
	dot.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	var sb := StyleBoxFlat.new()
	sb.bg_color = H.HEROES[hi].c if hi >= 0 else Color(0.5, 0.5, 0.5)
	sb.border_color = m.TEAM_COLORS[clampi(team, 0, 1)]
	sb.set_border_width_all(3)
	sb.set_corner_radius_all(22)
	dot.add_theme_stylebox_override("panel", sb)
	box.add_child(dot)
	var tag := Label.new()
	tag.text = str(H.HEROES[hi].id).to_upper() if hi >= 0 else ("TOYS" if nm == "" else "")
	tag.add_theme_font_size_override("font_size", 13)
	tag.add_theme_color_override("font_outline_color", Color(0.1, 0.05, 0.1))
	tag.add_theme_constant_override("outline_size", 5)
	tag.set_anchors_preset(Control.PRESET_FULL_RECT)
	tag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	tag.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	dot.add_child(tag)
	var name_l := Label.new()
	name_l.text = nm.replace("Bot ", "").left(10)
	name_l.add_theme_font_size_override("font_size", 12)
	name_l.add_theme_color_override("font_color", (m.TEAM_COLORS[clampi(team, 0, 1)] as Color).lightened(0.45))
	name_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	box.add_child(name_l)


# ------------------------------------------------------------------ per frame

func _process(dt: float) -> void:
	if m == null or game == null:
		return
	var now := Time.get_ticks_msec() / 1000.0
	for key in _flash.keys():
		var f: Dictionary = _flash[key]
		if now >= float(f.until):
			for pair in f.saved:
				if is_instance_valid(pair[0]):
					(pair[0] as MeshInstance3D).material_overlay = pair[1]
			_flash.erase(key)
	for i in range(_stops.size() - 1, -1, -1):
		if now >= float(_stops[i][1]):
			var a = _stops[i][0]
			if is_instance_valid(a) and not (a as AnimationPlayer).is_playing():
				(a as AnimationPlayer).play()
			_stops.remove_at(i)
	for key in _squash.keys():
		var s: Dictionary = _squash[key]
		s.t = float(s.t) + dt
		var f := clampf(float(s.t) / SQUASH_T, 0.0, 1.0)
		var k := sin(f * PI) * 0.2 * float(s.amt) * (1.0 - f * 0.5)
		for pair in s.base:
			if is_instance_valid(pair[0]):
				(pair[0] as Node3D).scale = (pair[1] as Vector3) * Vector3(1.0 + k, 1.0 - k, 1.0 + k)
		if f >= 1.0 or not is_instance_valid(s.node):
			for pair in s.base:
				if is_instance_valid(pair[0]):
					(pair[0] as Node3D).scale = pair[1]
			_squash.erase(key)
	for i in range(_sparks.size() - 1, -1, -1):
		var sp: Dictionary = _sparks[i]
		sp.t = float(sp.t) + dt
		var n: MeshInstance3D = sp.node
		var f2 := float(sp.t) / float(sp.life)
		if f2 >= 1.0 or not is_instance_valid(n):
			if is_instance_valid(n):
				n.queue_free()
			_sparks.remove_at(i)
			continue
		if sp.has("ring"):
			var rf := maxf(0.0, f2)
			n.visible = float(sp.t) >= 0.0
			n.scale = Vector3(1, 0.3, 1) * (0.3 + float(sp.ring) * rf)
			var rc: Color = (n.material_override as StandardMaterial3D).albedo_color
			(n.material_override as StandardMaterial3D).albedo_color = Color(rc.r, rc.g, rc.b, 0.8 * (1.0 - rf))
		elif sp.get("fade", false):
			n.scale = Vector3.ONE * (1.0 - f2)
		elif sp.get("pop", false):
			n.scale = Vector3.ONE * (0.6 + 1.0 * f2)
		else:
			sp.v = (sp.v as Vector3) + Vector3.DOWN * 12.0 * dt
			n.global_position += (sp.v as Vector3) * dt
			n.scale = Vector3.ONE * (1.0 - f2)
	for i in range(_nums.size() - 1, -1, -1):
		var nm: Dictionary = _nums[i]
		nm.t = float(nm.t) + dt
		var l: Label3D = nm.label
		if not is_instance_valid(l) or float(nm.t) > 1.0:
			if is_instance_valid(l):
				l.queue_free()
			_nums.remove_at(i)
			continue
		var t := float(nm.t)
		var punch := 1.0 + 0.8 * maxf(0.0, 1.0 - t / 0.12)   # (pops in big, settles)
		l.pixel_size = float(nm.base) * punch
		l.global_position += Vector3(float(nm.dx) * dt, (1.6 - t * 1.4) * dt, 0.0)
		l.modulate.a = clampf((1.0 - t) / 0.35, 0.0, 1.0)
	for i in range(_lines.size() - 1, -1, -1):
		var ln: Dictionary = _lines[i]
		var f3 := (now - float(ln.born)) / float(ln.dur)
		var lm: MeshInstance3D = ln.node
		if f3 >= 1.0 or not is_instance_valid(lm):
			if is_instance_valid(lm):
				lm.queue_free()
			_lines.remove_at(i)
			continue
		var c: Color = ln.c
		(lm.material_override as StandardMaterial3D).albedo_color = Color(c.r, c.g, c.b, c.a * (0.6 + 0.4 * sin(f3 * TAU * 3.0)) + 0.25 * f3)
	# Camera shake (trauma squared: small hits barely move it).
	var cam: Camera3D = game.rig.cam if game.rig != null else null
	if cam != null and is_instance_valid(cam):
		if _trauma > 0.0:
			var a := _trauma * _trauma * SHAKE_MAX
			cam.h_offset = randf_range(-a, a)
			cam.v_offset = randf_range(-a, a) * 0.7
			_trauma = maxf(0.0, _trauma - dt * 1.8)
		elif cam.h_offset != 0.0 or cam.v_offset != 0.0:
			cam.h_offset = 0.0
			cam.v_offset = 0.0
	_hurt = maxf(0.0, _hurt - dt * 1.6)
	(_vig.material as ShaderMaterial).set_shader_parameter("amount", _hurt * (1.0 if _fx_scale() > 0.0 else 0.5))
	_vig.visible = _hurt > 0.01
	if _banner_t >= 0.0:
		_banner_t += dt
		var s2 := 1.0 + 0.35 * maxf(0.0, 1.0 - _banner_t / 0.15)
		_banner.scale = Vector2(s2, s2)
		_banner.modulate.a = clampf((2.6 - _banner_t) / 0.4, 0.0, 1.0)
		if _banner_t > 2.6:
			_banner.visible = false
			_banner_t = -1.0
	_target_tick(dt)
	_toy_models_tick(dt)
	if _dbg and Engine.get_process_frames() % 120 == 0:
		print("FEEL ", stats)


var _dbg: bool = OS.get_cmdline_user_args().has("--lunch-fight")


## The model toys (lunch_wars.gd TOY_MODELS): the team tint and outline once, then walk / idle by speed.
const MODEL_UP := 1.2
const MODEL_UPS := {"dino": 0.45, "mega-mech": 0.55, "windup-robot": 0.75, "toy-tank": 0.7}   # (tuned on --lunch-lineup shots: their bind-pose bounds understate how tall they stand)
const WALK_KEYS :=["Walk", "Run", "Flying", "Fast_Flying"]
const IDLE_KEYS := ["Idle", "Flying_Idle", "Flying"]
var _toy_anim := {}     # eid -> {ap, walk, idle, last (pos), cur}


func _anim_named(ap: AnimationPlayer, keys: Array) -> String:
	for k in keys:
		for a in ap.get_animation_list():
			var short := str(a).get_slice("|", str(a).get_slice_count("|") - 1)
			if short == k or short.ends_with("_" + k) or short == "Robot_" + k + "ing" or short.begins_with(k):
				return str(a)
	return ""


func _toy_models_tick(dt: float) -> void:
	var ids: Array = m.toys.keys() if not m.toys.is_empty() else m.toy_hp.keys()
	var seen := {}
	for eid in ids:
		var e = game.entities.get(eid)
		if e == null or not is_instance_valid(e):
			continue
		var model = e.get("_model")
		if model == null or not is_instance_valid(model):
			continue
		seen[eid] = true
		var st = _toy_anim.get(eid)
		if st == null:
			# (The team shows on the stand under the toy and on its bar: a team tint muddied the toys' own colours.)
			# Drawn a bit bigger than the collider box (they read as toys next to the kids; the box stays).
			if (model as Node).get_child_count() > 0 and (model as Node).get_child(0) is Node3D:
				var inner := (model as Node).get_child(0) as Node3D   # (Models.place: the model under its holder)
				var up: float = MODEL_UPS.get(str((model as Node).name), MODEL_UP)
				inner.scale *= up
				inner.position *= up
			st = {"ap": null, "walk": "", "idle": "", "last": e.global_position, "cur": "", "v": 0.0}
			var aps: Array = (model as Node).find_children("*", "AnimationPlayer", true, false)
			if not aps.is_empty():
				var ap: AnimationPlayer = aps[0]
				st.ap = ap
				st.walk = _anim_named(ap, WALK_KEYS)
				st.idle = _anim_named(ap, IDLE_KEYS)
				for a in [st.walk, st.idle]:
					if a != "":
						ap.get_animation(a).loop_mode = Animation.LOOP_LINEAR
			_toy_anim[eid] = st
		if st.ap == null or not is_instance_valid(st.ap):
			continue
		var p: Vector3 = e.global_position
		var v := Vector2(p.x - (st.last as Vector3).x, p.z - (st.last as Vector3).z).length() / maxf(dt, 0.001)
		st.last = p
		st.v = lerpf(float(st.v), v, 0.2)
		var want: String = st.walk if float(st.v) > 0.5 and st.walk != "" else st.idle
		if want != "" and want != st.cur:
			st.cur = want
			(st.ap as AnimationPlayer).play(want, 0.2)
		if want == st.walk:
			(st.ap as AnimationPlayer).speed_scale = clampf(float(st.v) / 2.2, 0.6, 1.8)
	if _toy_anim.size() > seen.size() + 40:
		for k in _toy_anim.keys():
			if not seen.has(k):
				_toy_anim.erase(k)


## Target feel: the red ring under what your basic attack would hit now (same rule as the server's
## target_at_aim: within reach, inside 50 degrees of the aim for melee and 18 for throws), and an instant local
## swing on the press (the server's own swing arrives a round trip later on a client).
func _target_tick(dt: float) -> void:
	_ring.visible = false
	var me_id: int = Net.my_id()
	var me = game.players_by_peer.get(me_id)
	if me == null or not is_instance_valid(me) or game.rig == null:
		return
	var hi: int = m._cl_hero(me_id)
	var my_t: int = m._cl_team(me_id)
	if hi < 0 or my_t < 0 or int(me.net_flags) & 2:
		return
	var h: Dictionary = H.HEROES[hi]
	var rng: float = float(h.rng)
	var deg: float = 18.0 if h.ranged else 50.0
	var aim: Vector3 = game.rig.aim()
	var fa := Vector3(aim.x, 0, aim.z).normalized()
	var pos: Vector3 = Interp.drawn_pos(me)
	var best = null
	var bs := 1e9
	for q in game.players_by_peer.values():
		if not is_instance_valid(q) or q == me or int(q.team) != 1 - my_t or (int(q.net_flags) & 2) or not q.visible:
			continue
		var sc := _score(pos, fa, Interp.drawn_pos(q), rng + 0.4, deg)
		if sc < bs:
			bs = sc
			best = q
	if best == null:   # (kids first, like the server; then toys)
		var ids: Array = m.toys.keys() if not m.toys.is_empty() else m.toy_hp.keys()
		var tn: String = m.TEAM_NAMES[1 - my_t]
		for eid in ids:
			var e = game.entities.get(eid)
			if e == null or not is_instance_valid(e) or not str(e.pname).begins_with(tn):
				continue
			var sc2 := _score(pos, fa, e.global_position, rng + float(e.radius) * 0.5, deg)
			if sc2 < bs:
				bs = sc2
				best = e
	if best != null:
		var bp: Vector3 = Interp.drawn_pos(best) if best.has_meta("is_player") else best.global_position
		_ring.global_position = Vector3(bp.x, maxf(0.06, bp.y - (0.9 if best.has_meta("is_player") else float(best.radius) * 0.7)), bp.z)
		_ring.visible = true
	# Local swing on the press (prediction): the animation starts this frame, not a round trip later.
	_swing_cd -= dt
	var slap: bool = Input.is_action_pressed("slap") and m.cursor_mode == false and not Net.am_server()
	if slap and not _was_slap and _swing_cd <= 0.0 and me.grab_target == null:
		_swing_cd = float(h.acd) * 0.9
		me.set_meta("anim_override", "attack-melee-right")
		_swing_off = 0.22
	_was_slap = slap
	if _swing_off > 0.0:
		_swing_off -= dt
		if _swing_off <= 0.0 and me.has_meta("anim_override") and str(me.get_meta("anim_override")) == "attack-melee-right":
			me.remove_meta("anim_override")


func _score(pos: Vector3, fa: Vector3, at: Vector3, r: float, deg: float) -> float:
	var to := Vector3(at.x - pos.x, 0, at.z - pos.z)
	var d := to.length()
	if d > r:
		return 1e9
	var ang := 0.0 if d < 0.8 else rad_to_deg(fa.angle_to(to / d))
	if ang > deg:
		return 1e9
	return ang + d * 2.0


func _exit_tree() -> void:
	var cam: Camera3D = game.rig.cam if game != null and game.rig != null else null
	if cam != null and is_instance_valid(cam):
		cam.h_offset = 0.0
		cam.v_offset = 0.0
	for key in _flash.keys():
		for pair in _flash[key].saved:
			if is_instance_valid(pair[0]):
				(pair[0] as MeshInstance3D).material_overlay = pair[1]
	if is_instance_valid(_root):
		_root.queue_free()
