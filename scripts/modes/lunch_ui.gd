extends Node
## Lunch Wars client-side presentation (clients only, never the dedicated server). Everything reads the
## mode's 4 Hz client state (m._cs); nothing here sends anything.
##   - Floating HP bars over every kid (team coloured, hidden at full HP), fed by _cs.hp.
##   - On-screen UI in the Team LTW style: a bottom bar (your HP, your wallet + "+N in Ns", the team pot
##     and what it can buy), the prompt pill above it, a small income feed, each team's toys/pot under the
##     generic HUD's wall bars, a phase tag under the clock, and a context panel while you stand on a pad.
##   - Live text on the station stands (costs, owners, cooldowns), registered by the mode's build_static.

const UI = preload("res://scripts/ui/theme.gd")
const PANEL_BG := Color(0.1, 0.08, 0.16, 0.82)
const GOLD := Color(1, 0.85, 0.25)
const MONEY_GREEN := Color(0.7, 1.0, 0.65)
const BAR_W := 0.12         # floating HP bar size in fixed-size units (~75 x 10 px; the name tag's glyphs are ~0.036 tall)
const BAR_H := 0.016
const INC_NAMES := ["allowance", "battery", "split the pot"]

var m            # the mode (lunch_wars.gd)
var game

# --- floating HP bars: pid -> {root, fill: QuadMesh, fmi, bg, pct}
var _bars := {}

# --- on-screen UI
var _ui: Control = null
var _ui_t := 0.0
var _team_lbl: Array = []
var _phase_lbl: Label
var _feed: VBoxContainer
var _bar: Control
var _hp_fill: Panel
var _hp_lbl: Label
var _wal_lbl: Label
var _inc_lbl: Label
var _pot_lbl: Label
var _pot_buys: Label
var _prompt_box: Control
var _prompt_lbl: Label
var _side: PanelContainer
var _side_head: Label
var _side_desc: Label
var _side_rows: Array = []      # [[row HBox, key Label, value Label]]
var _side_prog: Panel
var _side_prog_fill: Panel
var _side_foot: Label

# --- world labels on the station stands: key -> Label3D (filled in by the mode while building the stands)
var stand_lbl := {}


func setup(mode) -> void:
	m = mode
	game = mode.game
	_build_ui()


# ------------------------------------------------------------------ helpers (same look as Team LTW)

func _sb(bg: Color, border := Color(0, 0, 0, 0), bw := 0, r := 10, pad_h := 10.0, pad_v := 6.0) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.set_corner_radius_all(r)
	s.set_border_width_all(bw)
	s.border_color = border
	s.content_margin_left = pad_h
	s.content_margin_right = pad_h
	s.content_margin_top = pad_v
	s.content_margin_bottom = pad_v
	s.anti_aliasing = true
	return s


func _lbl(parent: Node, size: int, c := Color.WHITE, bold := false, outline := 6) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", c)
	if outline > 0:
		l.add_theme_constant_override("outline_size", outline)
		l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	if bold:
		l.add_theme_font_override("font", UI.bold())
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _panel(parent: Node, bg := PANEL_BG, border := Color(1, 1, 1, 0.25), bw := 2) -> PanelContainer:
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel", _sb(bg, border, bw, 14, 12, 6))
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(p)
	return p


func _meter(parent: Node, h: float, bg := Color(1, 1, 1, 0.15)) -> Array:
	var pb := Panel.new()
	pb.custom_minimum_size = Vector2(0, h)
	pb.add_theme_stylebox_override("panel", _sb(bg, Color(0, 0, 0, 0.6), 1, int(h * 0.5), 0, 0))
	pb.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(pb)
	var pf := Panel.new()
	pf.anchor_bottom = 1.0
	pf.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pb.add_child(pf)
	return [pb, pf]


func _set_meter(fill: Panel, v: float, c: Color) -> void:
	fill.anchor_right = clampf(v, 0.0, 1.0)
	fill.offset_right = 0
	fill.add_theme_stylebox_override("panel", _sb(c, Color(0, 0, 0, 0), 0, 4, 0, 0))


func _mmss(s: int) -> String:
	return "%d:%02d" % [s / 60, s % 60]


# ------------------------------------------------------------------ build

func _build_ui() -> void:
	var cl := CanvasLayer.new()
	cl.layer = 2
	add_child(cl)
	_ui = Control.new()
	_ui.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_ui.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.visible = false
	cl.add_child(_ui)
	# --- top: each team's toys and pot under its wall bar (the bars sit at x = centre -330..-70 / 70..330).
	for i in 2:
		var l := _lbl(_ui, 15, (m.TEAM_COLORS[i] as Color).lightened(0.7), false, 6)
		l.anchor_left = 0.5
		l.anchor_right = 0.5
		l.offset_left = -330.0 if i == 0 else 70.0
		l.offset_right = -70.0 if i == 0 else 330.0
		l.offset_top = 86
		l.offset_bottom = 106
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_team_lbl.append(l)
	_phase_lbl = _lbl(_ui, 16, Color(1, 0.95, 0.8), true, 6)
	_phase_lbl.anchor_left = 0.5
	_phase_lbl.anchor_right = 0.5
	_phase_lbl.offset_left = -120
	_phase_lbl.offset_right = 120
	_phase_lbl.offset_top = 96
	_phase_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	# --- right middle: what the pad you stand on does.
	_side = PanelContainer.new()
	_side.anchor_left = 1.0
	_side.anchor_right = 1.0
	_side.anchor_top = 0.5
	_side.anchor_bottom = 0.5
	_side.offset_left = -336
	_side.offset_right = -16
	_side.offset_top = -150
	_side.grow_vertical = Control.GROW_DIRECTION_BOTH
	_side.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(1, 1, 1, 0.25), 2, 14, 12, 10))
	_side.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_side.visible = false
	_ui.add_child(_side)
	var sv := VBoxContainer.new()
	sv.add_theme_constant_override("separation", 4)
	_side.add_child(sv)
	_side_head = _lbl(sv, 22, GOLD, true, 6)
	_side_desc = _lbl(sv, 15, Color(1, 1, 1, 0.9), false, 4)
	_side_desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_side_desc.custom_minimum_size.x = 290
	for k in 6:
		var rh := HBoxContainer.new()
		rh.add_theme_constant_override("separation", 8)
		sv.add_child(rh)
		var kl := _lbl(rh, 15, Color(1, 1, 1, 0.7), false, 4)
		kl.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		var vl := _lbl(rh, 16, Color.WHITE, true, 4)
		vl.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		_side_rows.append([rh, kl, vl])
	var mt := _meter(sv, 8)
	_side_prog = mt[0]
	_side_prog_fill = mt[1]
	_side_foot = _lbl(sv, 13, Color(1, 1, 1, 0.75), false, 4)
	# --- bottom: the income feed, the prompt pill, then the bar (HP, wallet, team pot).
	_feed = VBoxContainer.new()
	_feed.anchor_left = 0.5
	_feed.anchor_right = 0.5
	_feed.anchor_top = 1.0
	_feed.anchor_bottom = 1.0
	_feed.offset_left = -430
	_feed.offset_right = -180
	_feed.offset_top = -262
	_feed.offset_bottom = -184
	_feed.alignment = BoxContainer.ALIGNMENT_END
	_feed.add_theme_constant_override("separation", 0)
	_feed.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(_feed)
	for k in 4:
		_lbl(_feed, 16, MONEY_GREEN, true, 5)
	var pr := CenterContainer.new()
	pr.anchor_left = 0.0
	pr.anchor_right = 1.0
	pr.anchor_top = 1.0
	pr.anchor_bottom = 1.0
	pr.offset_top = -178
	pr.offset_bottom = -136
	pr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(pr)
	var pp := PanelContainer.new()
	pp.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(1, 0.85, 0.3, 0.9), 2, 12, 16, 5))
	pp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pr.add_child(pp)
	_prompt_lbl = _lbl(pp, 19, Color(1, 0.96, 0.75), true, 0)
	_prompt_box = pr
	var bar := HBoxContainer.new()
	bar.anchor_left = 0.5
	bar.anchor_right = 0.5
	bar.anchor_top = 1.0
	bar.anchor_bottom = 1.0
	bar.offset_left = -440
	bar.offset_right = 440
	bar.offset_top = -128
	bar.offset_bottom = -38
	bar.alignment = BoxContainer.ALIGNMENT_CENTER
	bar.add_theme_constant_override("separation", 8)
	bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(bar)
	_bar = bar
	# Your HP: a big bar.
	var hp := _panel(bar)
	hp.custom_minimum_size.x = 250
	var hv := VBoxContainer.new()
	hv.alignment = BoxContainer.ALIGNMENT_CENTER
	hv.add_theme_constant_override("separation", 4)
	hp.add_child(hv)
	var hh := HBoxContainer.new()
	hv.add_child(hh)
	var ht := _lbl(hh, 15, Color(1, 1, 1, 0.8), true, 4)
	ht.text = "HEALTH"
	ht.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_hp_lbl = _lbl(hh, 18, Color.WHITE, true, 5)
	var hm := _meter(hv, 22, Color(0, 0, 0, 0.45))
	_hp_fill = hm[1]
	# Your wallet, big, with the next allowance.
	var wp := _panel(bar, PANEL_BG, Color(1, 0.85, 0.3, 0.8))
	wp.custom_minimum_size.x = 150
	var wv := VBoxContainer.new()
	wv.alignment = BoxContainer.ALIGNMENT_CENTER
	wv.add_theme_constant_override("separation", -4)
	wp.add_child(wv)
	_wal_lbl = _lbl(wv, 42, GOLD, true, 8)
	_wal_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_inc_lbl = _lbl(wv, 14, MONEY_GREEN, false, 4)
	_inc_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	# The team pot and what it can buy right now.
	var tp := _panel(bar)
	tp.custom_minimum_size.x = 330
	var tv := VBoxContainer.new()
	tv.alignment = BoxContainer.ALIGNMENT_CENTER
	tv.add_theme_constant_override("separation", 0)
	tp.add_child(tv)
	_pot_lbl = _lbl(tv, 22, Color(1, 0.95, 0.8), true, 5)
	_pot_buys = _lbl(tv, 13, Color(1, 1, 1, 0.85), false, 4)
	_pot_buys.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_pot_buys.custom_minimum_size.x = 300


func _ui_vis(on: bool) -> void:
	if _ui != null:
		_ui.visible = on
	var h = game.hud if game != null else null
	if h != null and is_instance_valid(h) and h.get("_prompt") != null:
		h._prompt.modulate.a = 0.0 if on else 1.0   # our prompt pill shows that text instead


func _exit_tree() -> void:
	_ui_vis(false)
	var h = game.hud if game != null else null
	if h != null and is_instance_valid(h) and h.get("_prompt") != null:
		h._prompt.modulate.a = 1.0


# ------------------------------------------------------------------ per frame

func _process(dt: float) -> void:
	if m == null or game == null:
		return
	_bars_tick()
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	_ui_tick(dt, me)


## Floating HP bars: a small team-coloured bar above the name tag, only while hurt.
func _bars_tick() -> void:
	var hp: Dictionary = m._cs.get("hp", {}) if not m._cs.is_empty() else {}
	for pid in _bars.keys():
		if not game.players_by_peer.has(pid) or not is_instance_valid(game.players_by_peer[pid]):
			(_bars[pid].root as Node3D).queue_free()
			_bars.erase(pid)
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var pct: int = int(hp.get(pid, 100))
		var b = _bars.get(pid)
		if b == null:
			if pct >= 100:
				continue
			b = _make_bar(p.team)
			_bars[pid] = b
		var root: Node3D = b.root
		root.visible = pct < 100
		if not root.visible:
			continue
		root.global_position = p.global_position + Vector3.UP * 1.35
		if int(b.pct) != pct:
			b.pct = pct
			var f := clampf(pct / 100.0, 0.0, 1.0)
			var q: QuadMesh = b.fill
			q.size = Vector2(maxf(0.0005, BAR_W * f), BAR_H)
			q.center_offset = Vector3(-BAR_W * 0.5 + BAR_W * f * 0.5, 0.032, 0.0)
			var c: Color = (m.TEAM_COLORS[clampi(p.team, 0, 1)] as Color).lightened(0.15) if p.team >= 0 else Color(0.9, 0.9, 0.9)
			if f < 0.3:
				c = c.lerp(Color(1, 0.95, 0.3), 0.35)
			(b.fmi.material_override as StandardMaterial3D).albedo_color = c


func _bar_mat(c: Color, prio: int) -> StandardMaterial3D:
	var mt := StandardMaterial3D.new()
	mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mt.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	mt.fixed_size = true
	mt.no_depth_test = true
	mt.albedo_color = c
	mt.render_priority = prio
	mt.cull_mode = BaseMaterial3D.CULL_DISABLED
	return mt


func _make_bar(team: int) -> Dictionary:
	var root := Node3D.new()
	root.top_level = true
	m.add_child(root)
	var bg := MeshInstance3D.new()
	var bq := QuadMesh.new()
	bq.size = Vector2(BAR_W + 0.004, BAR_H + 0.004)
	bq.center_offset = Vector3(0, 0.032, -0.0001)
	bg.mesh = bq
	bg.material_override = _bar_mat(Color(0.05, 0.04, 0.08, 0.8), 1)
	bg.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(bg)
	var fmi := MeshInstance3D.new()
	var fq := QuadMesh.new()
	fmi.mesh = fq
	fmi.material_override = _bar_mat(m.TEAM_COLORS[clampi(team, 0, 1)], 2)
	fmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(fmi)
	return {"root": root, "fill": fq, "fmi": fmi, "bg": bg, "pct": -1}


## Every frame: show/hide and mirror the prompt line; the rest at 10 Hz.
func _ui_tick(dt: float, me) -> void:
	if _ui == null:
		return
	var h = game.hud
	var vis: bool = h != null and h.visible and not m._cs.is_empty() and not OS.get_cmdline_user_args().has("--no-hud")
	if vis and (h._vote.visible or h._results.visible or h._intro.visible or h._picker.visible):
		vis = false
	if vis != _ui.visible:
		_ui_vis(vis)
	if not vis:
		return
	_prompt_lbl.text = h._prompt.text
	_prompt_box.visible = h._prompt.text != ""
	_ui_t -= dt
	if _ui_t > 0.0:
		return
	_ui_t = 0.1
	var cs: Dictionary = m._cs
	var potv: Array = cs.get("pot", [0, 0])
	var toysv: Array = cs.get("toys", [0, 0])
	for t in 2:
		_team_lbl[t].text = "toys %d/%d  ·  pot $%d" % [int(toysv[t]), m.SUPPLY_CAP, int(potv[t])]
	var tl: int = int(cs.get("tl", 0))
	if bool(cs.get("pick", false)):
		_phase_lbl.text = "PICK A TOY BOX  %s" % _mmss(int(cs.get("pick_t", 0)))
	elif bool(cs.get("recess", false)):
		_phase_lbl.text = "SUDDEN RECESS!"
	elif tl > m.SUPER_LEFT:
		_phase_lbl.text = "supers in %s" % _mmss(tl - int(m.SUPER_LEFT))
	elif tl > m.RECESS_LEFT:
		_phase_lbl.text = "recess in %s" % _mmss(tl - int(m.RECESS_LEFT))
	else:
		_phase_lbl.text = ""
	var mine: Array = []
	if me != null and is_instance_valid(me):
		mine = cs.me.get(me.peer_id, [])
	_side.visible = false
	_bar.visible = me != null and is_instance_valid(me) and me.team >= 0
	if not _bar.visible:
		_feed.visible = false
		return
	var t: int = clampi(me.team, 0, 1)
	# Health.
	var mx: int = m.client_max_hp(me.peer_id, t)
	var pct: int = int(cs.get("hp", {}).get(me.peer_id, 100))
	var cur := int(roundf(mx * pct / 100.0))
	_hp_lbl.text = "%d / %d" % [cur, mx]
	var hc: Color = (m.TEAM_COLORS[t] as Color).lightened(0.1)
	if pct < 30:
		hc = Color(1.0, 0.35, 0.25)
	_set_meter(_hp_fill, pct / 100.0, hc)
	# Wallet.
	if mine.is_empty():
		_wal_lbl.text = "$--"
		_inc_lbl.text = "helping out (no toy box)"
	else:
		_wal_lbl.text = "$%d" % int(mine[0])
		_inc_lbl.text = "+%d in %ds" % [int(int(mine[1]) * m.PERSONAL), int(cs.get("tick", 0))]
	# Team pot and what it buys.
	var pot_t: int = int(potv[t])
	_pot_lbl.text = "TEAM POT  $%d" % pot_t
	var can: Array = []
	var next := ""
	var next_c := 1 << 30
	for b in m.client_pot_buys(t):
		if b[2]:
			can.append(str(b[0]) if int(b[1]) < 0 else "%s $%d" % [b[0], b[1]])
		elif int(b[1]) >= 0 and int(b[1]) < next_c and b[3]:
			next_c = int(b[1])
			next = "%s $%d" % [b[0], b[1]]
	if not can.is_empty():
		_pot_buys.text = "can buy: " + "  ·  ".join(PackedStringArray(can.slice(0, 4)))
	elif next != "":
		_pot_buys.text = "saving up: next is %s" % next
	else:
		_pot_buys.text = "everything's bought"
	# Income feed (newest first, fading).
	var feed: Array = cs.get("inc", {}).get(me.peer_id, [])
	_feed.visible = true
	for i in _feed.get_child_count():
		var l: Label = _feed.get_child(_feed.get_child_count() - 1 - i)
		l.visible = i < feed.size()
		if l.visible:
			var e: Array = feed[i]
			l.text = "+$%d  %s" % [int(e[0]), INC_NAMES[clampi(int(e[1]), 0, INC_NAMES.size() - 1)]]
			l.modulate.a = clampf(1.0 - float(e[2]) / 8.0, 0.25, 1.0)
	# The pad you're on.
	var info: Array = m.client_pad_panel(me, mine)
	if not info.is_empty():
		_show_side(info)


## info = [title, colour, description, [[key, value], ...], progress (-1 = none), footer]
func _show_side(info: Array) -> void:
	_side.visible = true
	_side_head.text = info[0]
	_side_head.add_theme_color_override("font_color", (info[1] as Color).lightened(0.25))
	_side.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(info[1], 0.85), 3, 14, 12, 10))
	_side_desc.text = info[2]
	var rows: Array = info[3]
	for i in _side_rows.size():
		var r: Array = _side_rows[i]
		(r[0] as Control).visible = i < rows.size()
		if i < rows.size():
			r[1].text = str(rows[i][0])
			r[2].text = str(rows[i][1])
			r[2].add_theme_color_override("font_color", rows[i][2] if rows[i].size() > 2 else Color.WHITE)
	var prog: float = info[4]
	_side_prog.visible = prog >= 0.0
	if prog >= 0.0:
		_set_meter(_side_prog_fill, prog, info[1])
	_side_foot.text = info[5]
	_side_foot.visible = str(info[5]) != ""


# ------------------------------------------------------------------ station stands (world text)

## Refresh the live text on the stands from the client state (called by the mode at 4 Hz).
func refresh_stands(texts: Dictionary) -> void:
	for k in texts:
		var l: Label3D = stand_lbl.get(k)
		if l != null and is_instance_valid(l):
			var v = texts[k]
			var txt: String = v[0] if v is Array else str(v)
			if l.text != txt:
				l.text = txt
			if v is Array and v.size() > 1:
				l.modulate = v[1]
