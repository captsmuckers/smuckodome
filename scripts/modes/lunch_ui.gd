extends Node
## Lunch Wars client-side presentation (clients only, never the dedicated server). Everything reads the
## mode's 4 Hz client state (m._cs) and the toy stream; nothing here sends anything. Laid out like a lane
## battler's HUD, in SmuckoDome's own cartoon cards:
##   - Over every kid: a team-coloured HP bar with a level badge (above the name tag). Hurt toys: thin bars.
##   - Bottom centre: your portrait with level + XP, the ability row (slap, Q signature, E belly flop) with
##     cooldown sweeps, seconds and "+" when you have a skill point, your HP and ENERGY bars with numbers,
##     6 item slots, your money ("$133", "+8 in 6s") and a small income feed.
##   - Bottom right: a minimap of both lanes (kids, toys, towers, clubhouses), teammates' portraits with HP
##     above it, and the team pot card. Top: walls as the HUD bars, KOs and the next phase under the clock.
##   - Right: a context panel on a station; the SNACK SHACK list (DOTA-style rows) with a tooltip on the shop.
##   - Live text on the station stands (costs, owners, cooldowns), registered by the mode's build_static.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const UI = preload("res://scripts/ui/theme.gd")
const C = preload("res://scripts/modes/lunch_combat.gd")
const PANEL_BG := Color(0.1, 0.08, 0.16, 0.86)
const GOLD := Color(1, 0.85, 0.25)
const MONEY_GREEN := Color(0.7, 1.0, 0.65)
const ENERGY_C := Color(0.35, 0.7, 1.0)
const BAR_W := 0.12         # floating HP bar in fixed-size units (~75 x 10 px; the name tag's glyphs are ~0.036 tall)
const BAR_H := 0.016
const BAR_Y := 0.032
const TOY_W := 0.06
const TOY_H := 0.007
const INC_NAMES := ["allowance", "battery", "split the pot"]
const MAP := Rect2(-55, -21, 110, 36)       # world x / z shown on the minimap
const MAP_SIZE := Vector2(330, 112)
const PROMPT_W := 560.0     # the prompt pill wraps past this

var m            # the mode (lunch_wars.gd)
var game

var _bars := {}          # pid -> floating bar
var _tbars := {}         # toy eid -> thin bar

var _ui: Control = null
var _ui_t := 0.0
var _team_lbl: Array = []
var _phase_lbl: Label
var _kos_lbl: Label
var _feed: VBoxContainer
var _hud: Control                 # the bottom centre group
var _portrait: Panel
var _port_lbl: Label
var _lv_lbl: Label
var _xp_fill: Panel
var _abil: Array = []             # [[panel, name label, key label, cd overlay, cd label, plus, pips, picture]]
var _lvup: Label
var _hp_fill: Panel
var _hp_lbl: Label
var _en_fill: Panel
var _en_lbl: Label
var _slots: Array = []            # [[panel, picture]]
var _wal_lbl: Label
var _inc_lbl: Label
var _nap_lbl: Label
var _pot_card: PanelContainer
var _pot_lbl: Label
var _pot_buys: Label
var _mates: HBoxContainer
var _map: Control
var _corner_box: Control
var _prompt_box: Control
var _prompt_lbl: Label
var _prompt_row: HBoxContainer
var _side: PanelContainer
var _side_head: Label
var _side_desc: Label
var _side_rows: Array = []
var _side_prog: Panel
var _side_prog_fill: Panel
var _side_foot: Label
var _shop: PanelContainer
var _shop_head: Label
var _shop_rows: Array = []        # [[panel, icon, name, stat, price]]
var _shop_foot: Label
var _tip: PanelContainer
var _tip_head: Label
var _tip_body: Label
var _tip_icon: TextureRect
var _tip_cat: Label

var stand_lbl := {}
var _grp: PanelContainer          # the bottom group's panel
var _prompt_pill: PanelContainer
var _map_panel: PanelContainer
var _lbl_t := 0.0
var _rects: Array = []            # screen rects of the HUD panels shown right now (canvas units)


func setup(mode) -> void:
	m = mode
	game = mode.game
	process_priority = 50   # after the players' own _process: we get the last word on their name tags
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


func _panel(parent: Node, bg := PANEL_BG, border := Color(1, 1, 1, 0.25), bw := 2, r := 14, ph := 12.0, pv := 6.0) -> PanelContainer:
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel", _sb(bg, border, bw, r, ph, pv))
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(p)
	return p


func _box(parent: Node, size: Vector2, bg: Color, border := Color(0, 0, 0, 0.7), bw := 2, r := 8) -> Panel:
	var p := Panel.new()
	p.custom_minimum_size = size
	p.add_theme_stylebox_override("panel", _sb(bg, border, bw, r, 0, 0))
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(p)
	return p


func _meter(parent: Node, h: float, bg := Color(1, 1, 1, 0.15)) -> Array:
	var pb := _box(parent, Vector2(0, h), bg, Color(0, 0, 0, 0.6), 1, int(h * 0.4))
	var pf := Panel.new()
	pf.anchor_bottom = 1.0
	pf.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pb.add_child(pf)
	var l := _lbl(pb, maxi(8, int(h * 0.72)), Color.WHITE, true, 5)
	l.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	return [pb, pf, l]


func _set_meter(fill: Panel, v: float, c: Color) -> void:
	fill.anchor_right = clampf(v, 0.0, 1.0)
	fill.offset_right = 0
	fill.add_theme_stylebox_override("panel", _sb(c, Color(0, 0, 0, 0), 0, 4, 0, 0))


func _mmss(s: int) -> String:
	return "%d:%02d" % [s / 60, s % 60]


func _anchor(c: Control, l: float, t: float, r: float, b: float, ol: float, ot: float, orr: float, ob: float) -> void:
	c.anchor_left = l
	c.anchor_top = t
	c.anchor_right = r
	c.anchor_bottom = b
	c.offset_left = ol
	c.offset_top = ot
	c.offset_right = orr
	c.offset_bottom = ob


## Item / ability pictures (ui/lunch/<key>.png, drawn by tools/gen_lunch_icons.py).
var _icons := {}


func icon(key: String) -> Texture2D:
	if not _icons.has(key):
		var path := "res://ui/lunch/%s.png" % key
		_icons[key] = load(path) if ResourceLoader.exists(path) else null
	return _icons[key]


func _tex(parent: Node, size: Vector2, inset := 0.0) -> TextureRect:
	var tr := TextureRect.new()
	tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	tr.custom_minimum_size = size
	parent.add_child(tr)
	if inset > 0.0:
		tr.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		tr.offset_left = inset
		tr.offset_top = inset
		tr.offset_right = -inset
		tr.offset_bottom = -inset
	return tr


func _center_lbl(l: Label) -> void:
	l.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER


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
	# --- top: toys + pot under each team's wall bar, KOs and the next phase under the clock.
	for i in 2:
		var l := _lbl(_ui, 15, (m.TEAM_COLORS[i] as Color).lightened(0.7), false, 6)
		_anchor(l, 0.5, 0, 0.5, 0, -330.0 if i == 0 else 70.0, 86, -70.0 if i == 0 else 330.0, 106)
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_team_lbl.append(l)
	_kos_lbl = _lbl(_ui, 17, Color.WHITE, true, 6)
	_anchor(_kos_lbl, 0.5, 0, 0.5, 0, -120, 94, 120, 116)
	_kos_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_phase_lbl = _lbl(_ui, 15, Color(1, 0.95, 0.8), true, 6)
	_anchor(_phase_lbl, 0.5, 0, 0.5, 0, -140, 116, 140, 136)
	_phase_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_build_side()
	_build_shop()
	_build_bottom()
	_build_corner()


func _build_side() -> void:
	_side = PanelContainer.new()
	_anchor(_side, 1, 0.5, 1, 0.5, -336, -190, -16, 0)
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
	(mt[2] as Label).visible = false
	_side_prog = mt[0]
	_side_prog_fill = mt[1]
	_side_foot = _lbl(sv, 13, Color(1, 1, 1, 0.75), false, 4)


## The SNACK SHACK: item rows by category (icon, name, one-line stat, price), the picked one lit,
## the ones you can't afford dimmed with a red price, owned ones marked. A tooltip card to its left.
func _build_shop() -> void:
	# The tooltip card and the list sit in one row from the right edge, so the list never runs off screen.
	var sr := HBoxContainer.new()
	_anchor(sr, 1, 0, 1, 0, -12, 142, -12, 142)
	sr.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	sr.alignment = BoxContainer.ALIGNMENT_END
	sr.add_theme_constant_override("separation", 10)
	sr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(sr)
	_tip = PanelContainer.new()
	_tip.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	sr.add_child(_tip)
	_shop = PanelContainer.new()
	_shop.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
	_shop.add_theme_stylebox_override("panel", _sb(PANEL_BG, Color(1.0, 0.45, 0.55, 0.9), 3, 14, 10, 8))
	_shop.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_shop.visible = false
	sr.add_child(_shop)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 2)
	_shop.add_child(v)
	_shop_head = _lbl(v, 20, Color(1, 0.8, 0.85), true, 6)
	var last_cat := -1
	for i in C.ITEMS.size():
		var it: Dictionary = C.ITEMS[i]
		if int(it.cat) != last_cat:
			last_cat = int(it.cat)
			var hdr := _lbl(v, 12, Color(1, 1, 1, 0.55), true, 3)
			hdr.text = C.CATS[last_cat]
		var rp := _panel(v, Color(1, 1, 1, 0.04), Color(0, 0, 0, 0), 0, 8, 6, 1)
		rp.tooltip_text = "%s: %s ($%d)" % [it.name, it.stat, it.cost]
		var rh := HBoxContainer.new()
		rh.add_theme_constant_override("separation", 8)
		rp.add_child(rh)
		var ic := _tex(rh, Vector2(32, 32))
		ic.texture = icon(it.key)
		ic.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		var nv := VBoxContainer.new()
		nv.add_theme_constant_override("separation", -3)
		nv.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		rh.add_child(nv)
		var nm := _lbl(nv, 15, Color.WHITE, true, 4)
		nm.text = it.name
		var st := _lbl(nv, 11, Color(0.75, 1.0, 0.75), false, 3)
		st.text = it.stat
		st.clip_text = true      # (the tooltip card has the whole line; keeps the list narrow at 720p)
		st.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		nm.custom_minimum_size.x = 196
		var pr := _lbl(rh, 16, GOLD, true, 4)
		pr.custom_minimum_size.x = 64
		pr.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		_shop_rows.append([rp, ic, nm, st, pr])
	_shop_foot = _lbl(v, 12, Color(1, 1, 1, 0.8), false, 4)
	_shop_foot.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_shop_foot.custom_minimum_size.x = 300
	_tip.add_theme_stylebox_override("panel", _sb(Color(0.06, 0.05, 0.1, 0.94), Color(1, 0.85, 0.3, 0.8), 2, 10, 12, 8))
	_tip.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_tip.visible = false
	var tv := VBoxContainer.new()
	_tip.add_child(tv)
	var th := HBoxContainer.new()
	th.add_theme_constant_override("separation", 10)
	tv.add_child(th)
	_tip_icon = _tex(th, Vector2(56, 56))
	var thv := VBoxContainer.new()
	thv.alignment = BoxContainer.ALIGNMENT_CENTER
	thv.add_theme_constant_override("separation", -2)
	th.add_child(thv)
	_tip_head = _lbl(thv, 17, GOLD, true, 5)
	_tip_cat = _lbl(thv, 12, Color(1, 1, 1, 0.6), true, 3)
	_tip_body = _lbl(tv, 14, Color(1, 1, 1, 0.92), false, 4)
	_tip_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_tip_body.custom_minimum_size.x = 230


func _build_bottom() -> void:
	# The income feed and the prompt pill sit above the bottom group.
	_feed = VBoxContainer.new()
	_anchor(_feed, 0.5, 1, 0.5, 1, -580, -290, -330, -214)
	_feed.alignment = BoxContainer.ALIGNMENT_END
	_feed.add_theme_constant_override("separation", 0)
	_feed.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(_feed)
	for k in 4:
		_lbl(_feed, 15, MONEY_GREEN, true, 5)
	# The level-up line and the prompt pill stack up from the bottom group; a long prompt wraps (at 720p
	# it used to run under the team pot card).
	var st := VBoxContainer.new()
	_anchor(st, 0.5, 1, 0.5, 1, -PROMPT_W * 0.5 - 20, -330, PROMPT_W * 0.5 + 20, -182)
	st.alignment = BoxContainer.ALIGNMENT_END
	st.add_theme_constant_override("separation", 4)
	st.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(st)
	_lvup = _lbl(st, 16, GOLD, true, 6)
	_lvup.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	var pp := _panel(st, PANEL_BG, Color(1, 0.85, 0.3, 0.9), 2, 12, 16, 4)
	pp.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	_prompt_pill = pp
	_prompt_lbl = _lbl(pp, 18, Color(1, 0.96, 0.75), true, 0)
	_prompt_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_prompt_lbl.visible = false   # holds the text; _prompt_row draws it as key-cap chips (hud.fill_chips)
	_prompt_row = HBoxContainer.new()
	_prompt_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_prompt_row.add_theme_constant_override("separation", 18)
	pp.add_child(_prompt_row)
	_prompt_box = pp
	# The group: portrait | abilities + bars | items + money.
	var cc := CenterContainer.new()
	_anchor(cc, 0, 1, 1, 1, 0, -178, 0, -6)
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(cc)
	_hud = cc
	var grp := _panel(cc, PANEL_BG, Color(1, 1, 1, 0.22), 2, 18, 12, 8)
	_grp = grp
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	grp.add_child(row)
	# Portrait with level and XP.
	var pv := VBoxContainer.new()
	pv.add_theme_constant_override("separation", 6)
	pv.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_child(pv)
	_portrait = _box(pv, Vector2(96, 96), Color(0.8, 0.3, 0.3), GOLD, 4, 48)
	_port_lbl = _lbl(_portrait, 44, Color.WHITE, true, 8)
	_center_lbl(_port_lbl)
	var lvb := _box(_portrait, Vector2(34, 34), Color(0.12, 0.1, 0.2), GOLD, 3, 17)
	_anchor(lvb, 1, 1, 1, 1, -30, -30, 4, 4)
	_lv_lbl = _lbl(lvb, 17, GOLD, true, 3)
	_center_lbl(_lv_lbl)
	var xm := _meter(pv, 9, Color(0, 0, 0, 0.5))
	(xm[2] as Label).visible = false
	_xp_fill = xm[1]
	(xm[0] as Control).tooltip_text = "XP: break toys, knock out kids and tear down walls near your team"
	(xm[0] as Control).mouse_filter = Control.MOUSE_FILTER_PASS
	# Abilities and bars.
	var mid := VBoxContainer.new()
	mid.add_theme_constant_override("separation", 5)
	row.add_child(mid)
	var ar := HBoxContainer.new()
	ar.add_theme_constant_override("separation", 10)
	ar.alignment = BoxContainer.ALIGNMENT_CENTER
	mid.add_child(ar)
	for k in 3:
		# A square picture card (LoL-style): the key cap on its bottom edge, the cooldown sweep and seconds
		# over the picture, the name and rank pips under it, a "+" bar over it when a point can go there.
		var col := VBoxContainer.new()
		col.add_theme_constant_override("separation", 1)
		ar.add_child(col)
		var plus := _box(col, Vector2(84, 12), Color(1, 0.85, 0.25), Color(0.4, 0.3, 0.05), 2, 6)
		var pl := _lbl(plus, 12, Color(0.25, 0.15, 0.0), true, 0)
		pl.text = "+"
		_center_lbl(pl)
		var cw := CenterContainer.new()
		cw.mouse_filter = Control.MOUSE_FILTER_IGNORE
		col.add_child(cw)
		var ap := _box(cw, Vector2(64, 64), Color(0.2, 0.18, 0.3), Color(1, 1, 1, 0.35), 3, 12)
		ap.mouse_filter = Control.MOUSE_FILTER_PASS
		var ic := _tex(ap, Vector2.ZERO, 3.0)
		var ov := Panel.new()
		ov.mouse_filter = Control.MOUSE_FILTER_IGNORE
		ov.add_theme_stylebox_override("panel", _sb(Color(0.03, 0.02, 0.08, 0.66), Color(0, 0, 0, 0), 0, 9, 0, 0))
		_anchor(ov, 0, 1, 1, 1, 3, 0, -3, -3)
		ap.add_child(ov)
		var cdl := _lbl(ap, 28, Color.WHITE, true, 8)
		_center_lbl(cdl)
		var kc := _box(ap, Vector2(34, 17), Color(0.95, 0.93, 0.85), Color(0.2, 0.18, 0.25), 2, 5)
		_anchor(kc, 0.5, 1, 0.5, 1, -17, -9, 17, 8)
		var kl := _lbl(kc, 11, Color(0.15, 0.12, 0.22), true, 0)
		_center_lbl(kl)
		var gap := Control.new()
		gap.custom_minimum_size = Vector2(0, 7)
		gap.mouse_filter = Control.MOUSE_FILTER_IGNORE
		col.add_child(gap)
		var gl := _lbl(col, 11, Color(1, 1, 1, 0.92), true, 4)
		gl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		gl.custom_minimum_size.x = 84
		var pips := _lbl(col, 10, GOLD, true, 3)
		pips.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_abil.append([ap, gl, kl, ov, cdl, plus, pips, ic])
	var hm := _meter(mid, 20, Color(0, 0, 0, 0.5))
	_hp_fill = hm[1]
	_hp_lbl = hm[2]
	(hm[0] as Control).custom_minimum_size.x = 300
	var em := _meter(mid, 15, Color(0, 0, 0, 0.5))
	_en_fill = em[1]
	_en_lbl = em[2]
	# Items and money.
	var rv := VBoxContainer.new()
	rv.add_theme_constant_override("separation", 5)
	rv.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_child(rv)
	var ig := GridContainer.new()
	ig.columns = 3
	ig.add_theme_constant_override("h_separation", 4)
	ig.add_theme_constant_override("v_separation", 4)
	rv.add_child(ig)
	for k in C.SLOTS:
		var sp := _box(ig, Vector2(44, 44), Color(0, 0, 0, 0.35), Color(1, 1, 1, 0.18), 2, 8)
		sp.mouse_filter = Control.MOUSE_FILTER_PASS
		var sl := _tex(sp, Vector2.ZERO, 1.0)
		_slots.append([sp, sl])
	var mp := _panel(rv, Color(0, 0, 0, 0.35), Color(1, 0.85, 0.3, 0.7), 2, 10, 8, 0)
	var mv := VBoxContainer.new()
	mv.add_theme_constant_override("separation", -6)
	mp.add_child(mv)
	_wal_lbl = _lbl(mv, 26, GOLD, true, 6)
	_wal_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_inc_lbl = _lbl(mv, 12, MONEY_GREEN, false, 3)
	_inc_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_nap_lbl = _lbl(_ui, 30, Color(0.8, 0.85, 1.0), true, 8)
	_anchor(_nap_lbl, 0.5, 0.5, 0.5, 0.5, -200, 40, 200, 80)
	_nap_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER


func _build_corner() -> void:
	var v := VBoxContainer.new()
	_anchor(v, 1, 1, 1, 1, -MAP_SIZE.x - 22, -360, -12, -8)
	v.alignment = BoxContainer.ALIGNMENT_END
	v.add_theme_constant_override("separation", 6)
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(v)
	_corner_box = v
	_pot_card = _panel(v, PANEL_BG, Color(0.5, 0.95, 0.5, 0.6), 2, 12, 10, 4)
	var tv := VBoxContainer.new()
	tv.add_theme_constant_override("separation", -2)
	_pot_card.add_child(tv)
	_pot_lbl = _lbl(tv, 17, Color(0.85, 1.0, 0.8), true, 5)
	_pot_buys = _lbl(tv, 12, Color(1, 1, 1, 0.85), false, 3)
	_pot_buys.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_pot_buys.custom_minimum_size.x = MAP_SIZE.x - 10
	_mates = HBoxContainer.new()
	_mates.alignment = BoxContainer.ALIGNMENT_END
	_mates.add_theme_constant_override("separation", 6)
	_mates.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_child(_mates)
	for k in 5:
		var mc := VBoxContainer.new()
		mc.add_theme_constant_override("separation", 2)
		mc.mouse_filter = Control.MOUSE_FILTER_PASS
		_mates.add_child(mc)
		var cir := _box(mc, Vector2(42, 42), Color(0.5, 0.5, 0.5), Color(0.1, 0.1, 0.1, 0.8), 3, 21)
		var il := _lbl(cir, 19, Color.WHITE, true, 5)
		_center_lbl(il)
		var lb := _box(cir, Vector2(18, 18), Color(0.12, 0.1, 0.2), GOLD, 2, 9)
		_anchor(lb, 1, 1, 1, 1, -14, -14, 4, 4)
		var ll := _lbl(lb, 11, GOLD, true, 2)
		_center_lbl(ll)
		var hm := _meter(mc, 6, Color(0, 0, 0, 0.6))
		(hm[2] as Label).visible = false
		var nap := _lbl(cir, 18, Color.WHITE, true, 6)
		_center_lbl(nap)
		mc.set_meta("w", [cir, il, ll, hm[1], nap])
	var mp := _panel(v, Color(0.08, 0.07, 0.12, 0.9), Color(1, 1, 1, 0.3), 2, 10, 4, 4)
	_map_panel = mp
	_map = Control.new()
	_map.custom_minimum_size = MAP_SIZE
	_map.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_map.draw.connect(_draw_map)
	mp.add_child(_map)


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
	_toy_bars_tick()
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	_ui_tick(dt, me)
	_labels_tick(dt, me)


func _kpack(pid: int) -> PackedByteArray:
	if m._cs.is_empty():
		return PackedByteArray()
	var kk = m._cs.get("k", {}).get(pid)
	return kk if kk is PackedByteArray else PackedByteArray()


## Floating bars over kids: team-coloured HP with a level badge; faint at full HP.
func _bars_tick() -> void:
	var hp: Dictionary = m._cs.get("hp", {}) if not m._cs.is_empty() else {}
	for pid in _bars.keys():
		if not game.players_by_peer.has(pid) or not is_instance_valid(game.players_by_peer[pid]):
			(_bars[pid].root as Node3D).queue_free()
			_bars.erase(pid)
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p) or p.team < 0:
			continue
		var pct: int = int(hp.get(pid, 100))
		var b = _bars.get(pid)
		if b == null:
			b = _make_bar(p.team, BAR_W, BAR_H, true)
			_bars[pid] = b
		var root: Node3D = b.root
		root.global_position = Interp.drawn_pos(p) + Vector3.UP * 1.35
		var kp := _kpack(pid)
		var lv := str(kp[0]) if kp.size() > 0 else "1"
		if (b.lv as Label3D).text != lv:
			(b.lv as Label3D).text = lv
		var a := 0.6 if pct >= 100 else 1.0
		if not is_equal_approx(float(b.a), a):
			b.a = a
			(b.bg.material_override as StandardMaterial3D).albedo_color.a = 0.8 * a
			b.pct = -1
		if int(b.pct) != pct:
			b.pct = pct
			_set_bar(b, pct, p.team, BAR_W, BAR_H)


func _set_bar(b: Dictionary, pct: int, team: int, w: float, h: float) -> void:
	var f := clampf(pct / 100.0, 0.0, 1.0)
	var q: QuadMesh = b.fill
	q.size = Vector2(maxf(0.0005, w * f), h)
	q.center_offset = Vector3(-w * 0.5 + w * f * 0.5, float(b.y), 0.0)
	var c: Color = (m.TEAM_COLORS[clampi(team, 0, 1)] as Color).lightened(0.15)
	if f < 0.3:
		c = c.lerp(Color(1, 0.95, 0.3), 0.35)
	c.a = float(b.get("a", 1.0))
	(b.fmi.material_override as StandardMaterial3D).albedo_color = c


## Thin bars over hurt toys (from the toy stream's HP byte; the host reads its own toys).
func _toy_bars_tick() -> void:
	var ids: Array = m.toys.keys() if not m.toys.is_empty() else m.toy_hp.keys()
	var seen := {}
	for eid in ids:
		var pct: int = m.toy_hp_pct(eid)
		if pct >= 100:
			continue
		var e = game.entities.get(eid)
		if e == null or not is_instance_valid(e):
			continue
		seen[eid] = true
		var b = _tbars.get(eid)
		if b == null:
			if _tbars.size() >= 220:
				continue
			var team := 0 if str(e.pname).begins_with(m.TEAM_NAMES[0]) else 1
			b = _make_bar(team, TOY_W, TOY_H, false)
			_tbars[eid] = b
		(b.root as Node3D).global_position = Interp.drawn_pos(e) + Vector3.UP * 0.6
		if int(b.pct) != pct:
			b.pct = pct
			_set_bar(b, pct, int(b.team), TOY_W, TOY_H)
	for eid in _tbars.keys():
		if not seen.has(eid):
			(_tbars[eid].root as Node3D).queue_free()
			_tbars.erase(eid)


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


func _make_bar(team: int, w: float, h: float, badge: bool) -> Dictionary:
	var y := BAR_Y if badge else 0.0
	var root := Node3D.new()
	root.top_level = true
	m.add_child(root)
	var bg := MeshInstance3D.new()
	var bq := QuadMesh.new()
	bq.size = Vector2(w + 0.004, h + 0.004)
	bq.center_offset = Vector3(0, y, -0.0001)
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
	var out := {"root": root, "fill": fq, "fmi": fmi, "bg": bg, "pct": -1, "y": y, "a": 1.0, "team": team}
	if badge:
		# The level badge: a dark team-coloured square left of the bar with the number on it.
		var sq := MeshInstance3D.new()
		var sqm := QuadMesh.new()
		var bs := h + 0.01
		sqm.size = Vector2(bs, bs)
		sqm.center_offset = Vector3(-w * 0.5 - bs * 0.5 - 0.003, y, 0)
		sq.mesh = sqm
		sq.material_override = _bar_mat((m.TEAM_COLORS[clampi(team, 0, 1)] as Color).darkened(0.55), 2)
		sq.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		root.add_child(sq)
		var lv := Label3D.new()
		lv.text = "1"
		lv.fixed_size = true
		lv.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		lv.no_depth_test = true
		lv.pixel_size = 0.0009
		lv.font_size = 22
		lv.outline_size = 0
		lv.modulate = Color(1, 0.92, 0.5)
		lv.render_priority = 4
		lv.offset = Vector2((-w * 0.5 - bs * 0.5 - 0.003) / 0.0009, y / 0.0009)
		root.add_child(lv)
		out["lv"] = lv
	return out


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
	if _prompt_lbl.text != h._prompt.text:
		_prompt_lbl.text = h._prompt.text
		h.fill_chips(_prompt_row, h._prompt.text, 18)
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
	var kos: Array = cs.get("kos", [0, 0])
	_kos_lbl.text = "%d   KOs   %d" % [int(kos[0]), int(kos[1])]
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
	_map.queue_redraw()
	var playing: bool = me != null and is_instance_valid(me) and me.team >= 0
	_hud.visible = playing
	_feed.visible = playing
	_lvup.visible = false
	_side.visible = false
	_shop.visible = false
	_tip.visible = false
	_nap_lbl.visible = false
	if not playing:
		_pot_card.visible = false
		_corner_box.visible = true
		return
	var t: int = clampi(me.team, 0, 1)
	var mine: Array = cs.me.get(me.peer_id, [])
	var kp := _kpack(me.peer_id)
	_bottom(me, t, mine, kp)
	_corner(me, t)
	var nap: int = int(cs.get("nap", {}).get(me.peer_id, 0))
	if nap > 0:
		_nap_lbl.visible = true
		_nap_lbl.text = "NAP TIME  %d" % nap
	if m.on_shop(me, t):
		_show_shop(mine, kp)
	else:
		var info: Array = m.client_pad_panel(me, mine)
		if not info.is_empty():
			_show_side(info)
	# (the right-hand panels sit where the pot card and teammates go)
	_pot_card.visible = not (_shop.visible or _side.visible)
	_mates.visible = _pot_card.visible
	_corner_box.visible = not _shop.visible   # the shop list runs down the whole right side


func _bottom(me, t: int, mine: Array, kp: PackedByteArray) -> void:
	var cs: Dictionary = m._cs
	var team_c: Color = m.TEAM_COLORS[t]
	var ok := kp.size() >= 9
	var lv := int(kp[0]) if ok else 1
	# Portrait.
	_portrait.add_theme_stylebox_override("panel", _sb((me.color as Color).darkened(0.1), team_c.lightened(0.2), 5, 48, 0, 0))
	_port_lbl.text = str(me.pname).left(1).to_upper()
	_lv_lbl.text = str(lv)
	_set_meter(_xp_fill, (kp[1] / 100.0) if ok else 0.0, Color(0.75, 0.5, 1.0))
	# HP and energy.
	var mx: int = m.client_max_hp(me.peer_id, t)
	var pct: int = int(cs.get("hp", {}).get(me.peer_id, 100))
	_hp_lbl.text = "%d / %d" % [int(roundf(mx * pct / 100.0)), mx]
	_set_meter(_hp_fill, pct / 100.0, Color(1.0, 0.35, 0.25) if pct < 30 else Color(0.3, 0.8, 0.35))
	var en := int(kp[2]) if ok else 100
	var emx := int(kp[3]) if ok else 100
	_en_lbl.text = "%d / %d" % [en, emx]
	_set_meter(_en_fill, float(en) / maxf(1.0, emx), ENERGY_C)
	# Abilities: slap, Q signature, E belly flop.
	var tree: int = maxi(0, int(mine[2])) if not mine.is_empty() else 0
	var sg: Dictionary = C.SIG[tree]
	var rq := (int(kp[6]) & 15) if ok else 1
	var re := (int(kp[6]) >> 4) if ok else 1
	var pts := int(kp[7]) if ok else 0
	var hud = game.hud
	var rows := [
		["SLAP", hud.key_of("slap"), 0, 1.0, 0, 0, "SLAP: your basic hit (%d damage; more with levels and weapons)." % int(14 * (1.0 + C.DMG_PER_LV * (lv - 1)))],
		[str(sg.name), hud.key_of("rotate"), int(kp[4]) if ok else 0, float(sg.cd[rq - 1]), rq, int(C.Q_COST), "%s (rank %d): %s %d energy, %d s cooldown." % [sg.name, rq, sg.desc, int(C.Q_COST), int(sg.cd[rq - 1])]],
		["BELLY FLOP", hud.key_of("use"), int(kp[5]) if ok else 0, float(C.FLOP.cd[re - 1]), re, int(C.E_COST), "BELLY FLOP (rank %d): %s %d energy, %d s cooldown." % [re, C.FLOP.desc, int(C.E_COST), int(C.FLOP.cd[re - 1])]],
	]
	var keys := ["slap", str(sg.key), "flop"]
	for k in 3:
		var a: Array = _abil[k]
		var r: Array = rows[k]
		a[1].text = r[0]
		(a[7] as TextureRect).texture = icon(keys[k])
		a[2].text = _cap(str(r[1]))
		(a[0] as Control).tooltip_text = r[6]
		var cd: int = r[2]
		var ov: Panel = a[3]
		ov.anchor_top = 1.0 - clampf(float(cd) / maxf(1.0, float(r[3])), 0.0, 1.0)
		ov.offset_top = 0
		a[4].text = str(cd) if cd > 0 else ""
		var low: bool = k > 0 and en < int(r[5]) and cd <= 0
		var bc: Color = team_c.lightened(0.25) if k == 1 else (Color(1, 0.6, 0.3) if k == 2 else Color(0.75, 0.75, 0.85))
		(a[0] as Panel).add_theme_stylebox_override("panel", _sb(bc.darkened(0.55) if not low else Color(0.15, 0.2, 0.35), bc if cd <= 0 and not low else Color(1, 1, 1, 0.2), 3, 12, 0, 0))
		(a[7] as TextureRect).modulate = Color(0.55, 0.65, 1.0, 0.8) if low else Color.WHITE
		(a[5] as Control).modulate.a = 1.0 if k > 0 and pts > 0 and int(r[4]) < 3 else 0.0
		a[6].text = "" if k == 0 else "●".repeat(int(r[4])) + "○".repeat(3 - int(r[4]))
	if pts > 0:
		_lvup.visible = true
		_lvup.text = "LEVEL UP! +%d   %s+%s  or  %s+%s" % [pts, hud.key_of("sprint"), hud.key_of("rotate"), hud.key_of("sprint"), hud.key_of("use")]
	# Items.
	var items: Array = []
	for i in range(9, kp.size()):
		items.append(int(kp[i]))
	for k in _slots.size():
		var sl: Array = _slots[k]
		if k < items.size() and items[k] < C.ITEMS.size():
			var it: Dictionary = C.ITEMS[items[k]]
			(sl[0] as Panel).add_theme_stylebox_override("panel", _sb(Color(0, 0, 0, 0.35), Color(0, 0, 0, 0), 0, 8, 0, 0))
			(sl[1] as TextureRect).texture = icon(it.key)
			(sl[0] as Control).tooltip_text = "%s: %s" % [it.name, it.stat]
		else:
			(sl[0] as Panel).add_theme_stylebox_override("panel", _sb(Color(0, 0, 0, 0.35), Color(1, 1, 1, 0.18), 2, 8, 0, 0))
			(sl[1] as TextureRect).texture = null
			(sl[0] as Control).tooltip_text = "Empty slot: buy items at the SNACK SHACK"
	# Money + income feed.
	if mine.is_empty():
		_wal_lbl.text = "$--"
		_inc_lbl.text = "no toy box"
	else:
		_wal_lbl.text = "$%d" % int(mine[0])
		_inc_lbl.text = "+%d in %ds" % [int(int(mine[1]) * m.PERSONAL), int(cs.get("tick", 0))]
	var feed: Array = cs.get("inc", {}).get(me.peer_id, [])
	for i in _feed.get_child_count():
		var l: Label = _feed.get_child(_feed.get_child_count() - 1 - i)
		l.visible = i < feed.size()
		if l.visible:
			var e: Array = feed[i]
			l.text = "+$%d  %s" % [int(e[0]), INC_NAMES[clampi(int(e[1]), 0, INC_NAMES.size() - 1)]]
			l.modulate.a = clampf(1.0 - float(e[2]) / 8.0, 0.25, 1.0)


func _corner(me, t: int) -> void:
	var cs: Dictionary = m._cs
	var pot_t: int = int(cs.get("pot", [0, 0])[t])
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
	# Teammates.
	var mates: Array = []
	for pid in game.players_by_peer:
		var q = game.players_by_peer[pid]
		if is_instance_valid(q) and q.team == t and pid != me.peer_id:
			mates.append(q)
	var hp: Dictionary = cs.get("hp", {})
	var naps: Dictionary = cs.get("nap", {})
	for k in _mates.get_child_count():
		var mc: Control = _mates.get_child(k)
		mc.visible = k < mates.size()
		if not mc.visible:
			continue
		var q = mates[k]
		var w: Array = mc.get_meta("w")
		var pct: int = int(hp.get(q.peer_id, 100))
		var nap: int = int(naps.get(q.peer_id, 0))
		(w[0] as Panel).add_theme_stylebox_override("panel", _sb((q.color as Color).darkened(0.1) if nap <= 0 else Color(0.25, 0.25, 0.3), (m.TEAM_COLORS[t] as Color).lightened(0.2), 3, 21, 0, 0))
		w[1].text = str(q.pname).replace("Bot ", "").left(1).to_upper() if nap <= 0 else ""
		var kp := _kpack(q.peer_id)
		w[2].text = str(kp[0]) if kp.size() > 0 else "1"
		_set_meter(w[3], pct / 100.0, Color(0.3, 0.8, 0.35) if pct >= 30 else Color(1, 0.35, 0.25))
		w[4].text = str(nap) if nap > 0 else ""
		mc.tooltip_text = q.pname


## A short key cap: "Right click" -> "RMB".
func _cap(t: String) -> String:
	if t.begins_with("Right"):
		return "RMB"
	if t.begins_with("Left"):
		return "LMB"
	return t.left(5)


func _mp(x: float, z: float) -> Vector2:
	return Vector2((x - MAP.position.x) / MAP.size.x * MAP_SIZE.x, (z - MAP.position.y) / MAP.size.y * MAP_SIZE.y)


func _draw_map() -> void:
	_map.draw_rect(Rect2(Vector2.ZERO, MAP_SIZE), Color(0.22, 0.36, 0.2))
	for t in 2:
		var x0: float = -55.0 if t == 0 else 31.0
		_map.draw_rect(Rect2(_mp(x0, -21.0), Vector2(24.0 / 110.0 * MAP_SIZE.x, MAP_SIZE.y)), Color(m.TEAM_COLORS[t], 0.25))
	_map.draw_rect(Rect2(_mp(-31, -6), _mp(31, 6) - _mp(-31, -6)), Color(0.3, 0.3, 0.33))
	_map.draw_rect(Rect2(_mp(-31, -18.5), _mp(31, -14) - _mp(-31, -18.5)), Color(0.5, 0.45, 0.38))
	_map.draw_rect(Rect2(_mp(-4, -5), _mp(4, 5) - _mp(-4, -5)), Color(0.75, 0.66, 0.45))
	_map.draw_circle(_mp(m.POOL.x, m.POOL.y), 3.0, Color(0.3, 0.65, 0.95))
	if m._cs.is_empty():
		return
	var tw: Array = m._cs.get("tw", [[], []])
	for t in 2:
		var c: Color = m.TEAM_COLORS[t]
		var home := _mp(-m._f(t) * m.HOME.x, m.HOME.y)
		_map.draw_rect(Rect2(home - Vector2(7, 7), Vector2(14, 14)), c.darkened(0.2))
		_map.draw_rect(Rect2(home - Vector2(7, 7), Vector2(14, 14)), Color.WHITE, false, 1.5)
		for i in 4:
			if i < tw[t].size() and tw[t][i]:
				var tp: Vector2 = m.TOWER_PLOTS[i][0]
				var at := _mp(-m._f(t) * tp.x, tp.y)
				_map.draw_rect(Rect2(at - Vector2(3, 3), Vector2(6, 6)), c.lightened(0.35))
				_map.draw_rect(Rect2(at - Vector2(3, 3), Vector2(6, 6)), Color.BLACK, false, 1.0)
	var ids: Array = m.toys.keys() if not m.toys.is_empty() else m.toy_hp.keys()
	var cols := [(m.TEAM_COLORS[0] as Color).lightened(0.3), (m.TEAM_COLORS[1] as Color).lightened(0.3)]
	for eid in ids:
		var e = game.entities.get(eid)
		if e == null or not is_instance_valid(e):
			continue
		var tc: Color = cols[0 if str(e.pname).begins_with(m.TEAM_NAMES[0]) else 1]
		_map.draw_rect(Rect2(_mp(e.global_position.x, e.global_position.z) - Vector2(1.5, 1.5), Vector2(3, 3)), tc)
	var my_id := multiplayer.get_unique_id()
	for pid in game.players_by_peer:
		var q = game.players_by_peer[pid]
		if not is_instance_valid(q) or q.team < 0:
			continue
		var at := _mp(q.global_position.x, q.global_position.z)
		_map.draw_circle(at, 5.0 if pid == my_id else 3.8, Color.WHITE if pid == my_id else Color.BLACK)
		_map.draw_circle(at, 3.2 if pid == my_id else 2.6, m.TEAM_COLORS[q.team])


func _show_shop(mine: Array, kp: PackedByteArray) -> void:
	_shop.visible = true
	var wallet: int = int(mine[0]) if not mine.is_empty() else 0
	var sel := int(kp[8]) if kp.size() >= 9 else 0
	var owned := {}
	for i in range(9, kp.size()):
		owned[int(kp[i])] = true
	var full := owned.size() >= C.SLOTS
	_shop_head.text = "SNACK SHACK      $%d" % wallet
	for i in _shop_rows.size():
		var r: Array = _shop_rows[i]
		var it: Dictionary = C.ITEMS[i]
		var can: bool = wallet >= int(it.cost) and not owned.has(i) and not full
		r[4].text = "OWNED" if owned.has(i) else "$%d" % it.cost
		r[4].add_theme_color_override("font_color", MONEY_GREEN if owned.has(i) else (GOLD if wallet >= int(it.cost) else Color(1, 0.4, 0.35)))
		var hi := i == sel
		(r[0] as PanelContainer).add_theme_stylebox_override("panel", _sb(Color(1, 0.85, 0.25, 0.22) if hi else Color(1, 1, 1, 0.04),
			Color(1, 0.85, 0.25) if hi else Color(0, 0, 0, 0), 2 if hi else 0, 8, 6, 1))
		(r[0] as Control).modulate = Color(1, 1, 1, 1.0 if can or owned.has(i) or hi else 0.55)
	var hud = game.hud
	_shop_foot.text = "%s next  ·  %s buy  ·  %s+%s sell (half back)  ·  %d/%d slots" % [hud.key_of("rotate"), hud.key_of("use"), hud.key_of("sprint"), hud.key_of("use"), owned.size(), C.SLOTS]
	var it2: Dictionary = C.ITEMS[clampi(sel, 0, C.ITEMS.size() - 1)]
	_tip.visible = true
	_tip_head.text = "%s   $%d" % [it2.name, it2.cost]
	_tip_icon.texture = icon(it2.key)
	_tip_cat.text = C.CATS[int(it2.cat)]
	var why := ""
	if owned.has(sel):
		why = "You have it. %s+%s sells it for $%d." % [hud.key_of("sprint"), hud.key_of("use"), int(it2.cost * C.SELL_BACK)]
	elif full:
		why = "Your 6 slots are full: sell something first."
	elif wallet < int(it2.cost):
		why = "You need $%d more." % (int(it2.cost) - wallet)
	else:
		why = "%s buys it." % hud.key_of("use")
	_tip_body.text = "%s.\n\n%s" % [str(it2.stat).left(1).to_upper() + str(it2.stat).substr(1), why]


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
				l.set_meta("c", v[1])


# ------------------------------------------------------------------ world labels: no clutter behind the HUD
## With the HUD and the shop up, pad names, costs, name tags and status text used to pile up behind the
## panels. Now:
##   - a stand's NAME shows only for the few stands nearest your kid (within NAME_NEAR m, fading out over
##     NAME_FADE m); its COST line only within COST_NEAR m. Walk up to a pad and both are there.
##   - other kids' name tags (teammates too) only within TAG_NEAR m (the HP bars and minimap still show them).
##   - anything whose anchor point is under a HUD panel (the bottom group, the shop, the side panel, the
##     minimap corner, the prompt pill, the clock and wall bars) is hidden.
## Spectators (no kid) keep the old rule: stand text within 42 m of the camera.
const NAME_NEAR := 8.0
const NAME_FADE := 3.0
const NAMES_MAX := 4
const COST_NEAR := 4.5
const COST_FADE := 2.0
const TAG_NEAR := 14.0
const RECT_PAD := 14.0


func _hud_rects() -> Array:
	var out: Array = []
	if _ui == null or not _ui.visible:
		return out
	for c in [_grp, _shop, _tip, _side, _prompt_pill, _pot_card, _map_panel]:
		if c != null and (c as Control).is_visible_in_tree():
			out.append((c as Control).get_global_rect().grow_individual(RECT_PAD, RECT_PAD + 18.0, RECT_PAD, RECT_PAD))
	if _mates != null and _mates.is_visible_in_tree():
		for mc in _mates.get_children():
			if (mc as Control).visible:
				out.append((mc as Control).get_global_rect().grow(RECT_PAD))
	# The clock, the team wall bars and our lines under them.
	var vw: float = _ui.get_viewport_rect().size.x
	out.append(Rect2(vw * 0.5 - 345.0, 0.0, 690.0, _phase_lbl.get_global_rect().end.y + 6.0))
	return out


func covered(cam: Camera3D, at: Vector3) -> bool:
	if _rects.is_empty() or cam.is_position_behind(at):
		return false
	var sp := cam.unproject_position(at)
	for r in _rects:
		if (r as Rect2).has_point(sp):
			return true
	return false


func _labels_tick(dt: float, me) -> void:
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	var playing: bool = me != null and is_instance_valid(me) and me.team >= 0
	var from: Vector3 = me.global_position if playing else cam.global_position
	# Name tags: player.gd sets them every frame; this runs after it (process_priority) and only hides more.
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var tag = p.get("_label")
		if tag == null or not (tag as Label3D).visible:
			continue
		if (playing and Vector2(p.global_position.x - from.x, p.global_position.z - from.z).length() > TAG_NEAR) or covered(cam, tag.global_position):
			tag.visible = false
	# Our floating HP bars.
	for pid in _bars:
		var root: Node3D = _bars[pid].root
		root.visible = not covered(cam, root.global_position)
	_lbl_t -= dt
	if _lbl_t > 0.0:
		return
	_lbl_t = 0.1
	_rects = _hud_rects()
	for eid in _tbars:
		var tr: Node3D = _tbars[eid].root
		tr.visible = not covered(cam, tr.global_position)
	# Stands: rank by distance from your kid.
	var near: Array = []
	for k in stand_lbl:
		if str(k).begins_with("n:"):
			continue
		var cl: Label3D = stand_lbl[k]
		if cl == null or not is_instance_valid(cl):
			continue
		var at: Vector3 = cl.global_position
		near.append([Vector2(at.x - from.x, at.z - from.z).length() if playing else at.distance_to(from), k])
	near.sort_custom(func(a, b): return a[0] < b[0])
	for i in near.size():
		var d: float = near[i][0]
		var k: String = near[i][1]
		var na := 1.0
		var ca := 1.0
		if playing:
			na = clampf((NAME_NEAR + NAME_FADE - d) / NAME_FADE, 0.0, 1.0) if i < NAMES_MAX else 0.0
			ca = clampf((COST_NEAR + COST_FADE - d) / COST_FADE, 0.0, 1.0)
			if i == 0 and d < 1.8 and (_side.visible or _shop.visible):
				ca = 0.0    # standing on it: the panel says the same thing (and the name sat on your head)
				na = 0.0
		else:
			na = 1.0 if d < 42.0 else 0.0
			ca = na
		_fade_lbl(stand_lbl.get("n:" + k), na, cam)
		_fade_lbl(stand_lbl[k], ca, cam)
	# Status text on props (wall HP, the lunch box): hidden under a panel.
	for eid in game.entities:
		var e = game.entities[eid]
		if e == null or not is_instance_valid(e):
			continue
		var st = e.get("_status")
		if st != null and is_instance_valid(st):
			(st as Label3D).visible = not covered(cam, (st as Label3D).global_position)


func _fade_lbl(l, a: float, cam: Camera3D) -> void:
	if l == null or not is_instance_valid(l):
		return
	var lb: Label3D = l
	if lb.visibility_range_end > 0.0:
		lb.visibility_range_end = 0.0    # (we fade it ourselves now)
	var show := a > 0.02 and lb.text != "" and not covered(cam, lb.global_position)
	lb.visible = show
	if show:
		var c: Color = lb.get_meta("c", lb.modulate)
		if not lb.has_meta("c"):
			lb.set_meta("c", c)
		lb.modulate = Color(c.r, c.g, c.b, c.a * a)
		lb.outline_modulate.a = 0.85 * a
