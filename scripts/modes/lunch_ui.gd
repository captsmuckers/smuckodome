extends Node
## Lunch Wars client-side presentation (clients only, never the dedicated server). Everything reads the
## mode's 4 Hz client state (m._cs) and the toy stream; the only thing it sends is your raw keys (F, Ctrl+F,
## 1-6, B, shop clicks) as m.act / m._s_act. A League / Dota layout in SmuckoDome's cartoon cards, words only
## as names, numbers and key chips:
##   - Over every kid: a team-coloured HP bar with a level badge and a white shield segment. Hurt toys: thin bars.
##   - Bottom centre: portrait (hero colour, level, XP, unspent points), the 4 ability squares Q E R F (key
##     chips, rank pips, radial-ish cooldown sweep with seconds, energy cost, a pulsing "+" you can click /
##     Ctrl+key to learn, a lock chip on the signature before level 3), HP and energy bars, 6 item squares
##     (keys 1-6, cooldowns, stacks), the wallet with income.
##   - Bottom right: the minimap. Left: teammates (HP, level, ult dot, nap countdown). Top: towers per team,
##     the next wave, KOs. Top right: an icon kill feed.
##   - The SNACK SHACK panel (the shop button at the counter, or P): a grid of items, your price on each,
##     click buys (home only), right click on your own slot sells. Tooltip cards on hover (hold Alt to free
##     the mouse anywhere).
##   - Hero cards: aim at a HERO LOCKER during the pick and its kit shows.
##   - Effects: projectiles, ground rings, coin pops.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const UI = preload("res://scripts/ui/theme.gd")
const H = preload("res://scripts/modes/lunch_heroes.gd")
const IT = preload("res://scripts/modes/lunch_items.gd")
const Feel = preload("res://scripts/modes/lunch_feel.gd")
var feel = null    # combat feel: hit flashes, hit stop, numbers, shake, KO banner, target ring (lunch_feel.gd)
const PANEL_BG := Color(0.1, 0.08, 0.16, 0.88)
const GOLD := Color(1, 0.85, 0.25)
const MONEY_GREEN := Color(0.7, 1.0, 0.65)
const ENERGY_C := Color(0.35, 0.7, 1.0)
const BAR_W := 0.12
const BAR_H := 0.016
const BAR_Y := 0.032
const TOY_W := 0.06
const TOY_H := 0.007
const MAP := Rect2(-55, -21, 110, 36)
const MAP_SIZE := Vector2(300, 102)
const KEYS := [KEY_1, KEY_2, KEY_3, KEY_4, KEY_5, KEY_6]
const _Controls = preload("res://scripts/controls.gd")
const AB_KEYS := ["rotate", "use", "reload", ""]

var m            # the mode (lunch_wars.gd)
var game

var _bars := {}          # pid -> floating bar
var _tbars := {}         # toy eid -> thin bar

var _ui: Control = null
var _ui_t := 0.0
var _hud: Control
var _grp: PanelContainer
var _portrait: Panel
var _port_lbl: Label
var _lv_lbl: Label
var _pts_chip: Panel
var _pts_lbl: Label
var _xp_fill: Panel
var _pet: Array = []              # [row, fill, label, summons]
var _abil: Array = []             # per slot: {panel, icon, name, key, ov, cd, plus, pips, cost, lock}
var _hp_fill: Panel
var _hp_lbl: Label
var _sh_fill: Panel
var _en_fill: Panel
var _en_lbl: Label
var _slots: Array = []            # per slot: {panel, icon, key, ov, cd, n}
var _wal_lbl: Label
var _inc_lbl: Label
var _chan: Array = []             # [panel, fill, label]
var _nap: PanelContainer
var _nap_lbl: Label
var _bb_lbl: Label
var _top: Control
var _feed_box: VBoxContainer
var _feed: Array = []             # [[row control, born]]
var _mates: VBoxContainer
var _map: Control
var _map_panel: PanelContainer
var _prompt_box: Control
var _prompt_lbl: Label
var _prompt_row: HBoxContainer
var _pick_card: PanelContainer
var _pick_head: Label
var _pick_sub: Label
var _pick_rows: Array = []        # [[icon, name, tip]]
var _pick_chip: Label
var _tip: PanelContainer
var _tip_icon: TextureRect
var _tip_head: Label
var _tip_sub: Label
var _tip_chips: Label
var _tip_body: Label
var _shop: PanelContainer
var _shop_cells: Array = []       # [{panel, icon, price, owned, key}]
var _shop_wal: Label
var _shop_open := false
var _shop_foot: Label
var _alt := false
var _f_held := false
var _pad_slot := 0                # controller: the item slot D-pad left / right picks (R-stick click uses it)
var _pad_shop := 0                # controller: the highlighted SNACK SHACK cell; ORDER.size() + k = your item slot k (sell)
var _ind: MeshInstance3D = null   # the aim indicator (a strip, a ring at the spot, a ring round you)
var _ind_range: MeshInstance3D = null
var _looks_t := 0.0
var _hover_tip := ""              # what the tooltip shows now ("ab:N" / "it:N" / "shop:key")
var _fx: Node3D
var _shots: Array = []            # [{node, from, to, t, dur}]
var _zones: Array = []            # [{node, until}]
var _coins: Array = []            # [{label, t}]
var _rects: Array = []
var _board: PanelContainer        # the Tab scoreboard
var _force_board := OS.get_cmdline_user_args().has("--lunch-board")   # (screenshots: show it without Tab)
var _board_head: Array = []       # per team: [bar panel, KOs label, towers label, walls label]
var _board_rows: Array = []       # per team: 6 x {row, port, plbl, name, lv, k, d, a, items: [TextureRect], nw}
var _lbl_t := 0.0
var stand_lbl := {}               # (kept for the mode's old API)


func setup(mode) -> void:
	m = mode
	game = mode.game
	process_priority = 50   # after the players' own _process: we get the last word on their name tags
	_fx = Node3D.new()
	_fx.name = "LunchFx"
	m.add_child(_fx)
	_build_ui()


# ------------------------------------------------------------------ helpers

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


func _set_meter(fill: Panel, v: float, c: Color, from := 0.0) -> void:
	fill.anchor_left = clampf(from, 0.0, 1.0)
	fill.anchor_right = clampf(from + v, 0.0, 1.0)
	fill.offset_left = 0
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


func _chip(parent: Control, text: String, size: Vector2, bg: Color, ink: Color, font := 11) -> Label:
	var c := _box(parent, size, bg, Color(0.2, 0.18, 0.25), 2, 5)
	var l := _lbl(c, font, ink, true, 0)
	l.text = text
	_center_lbl(l)
	c.set_meta("lbl", l)
	return l


static func hero_short(h: Dictionary) -> String:
	var n: String = h.name
	var parts := n.split(" ")
	return parts[parts.size() - 1]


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
	# Top: towers per team, the next wave and KOs, under the clock (drawn).
	_top = Control.new()
	_anchor(_top, 0.5, 0, 0.5, 0, -300, 90, 300, 132)
	_top.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_top.draw.connect(_draw_top)
	_ui.add_child(_top)
	# Kill feed, top right.
	_feed_box = VBoxContainer.new()
	_anchor(_feed_box, 1, 0, 1, 0, -330, 64, -12, 300)
	_feed_box.alignment = BoxContainer.ALIGNMENT_BEGIN
	_feed_box.add_theme_constant_override("separation", 4)
	_feed_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(_feed_box)
	_build_bottom()
	_build_mates()
	_build_map()
	_build_pick_card()
	_build_shop()
	_build_board()
	_build_tip()
	feel = Feel.new()
	feel.name = "LunchFeel"
	add_child(feel)
	feel.setup(self, _ui)


func _build_bottom() -> void:
	# The prompt pill and the channel bar stack up from the bottom group.
	var st := VBoxContainer.new()
	_anchor(st, 0.5, 1, 0.5, 1, -300, -290, 300, -176)
	st.alignment = BoxContainer.ALIGNMENT_END
	st.add_theme_constant_override("separation", 6)
	st.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(st)
	var cp := _panel(st, PANEL_BG, Color(0.6, 0.85, 1.0, 0.8), 2, 10, 8, 3)
	cp.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	var cv := HBoxContainer.new()
	cv.add_theme_constant_override("separation", 8)
	cp.add_child(cv)
	var cl := _lbl(cv, 13, Color(0.85, 0.95, 1.0), true, 3)
	var cm := _meter(cv, 12, Color(0, 0, 0, 0.5))
	(cm[0] as Control).custom_minimum_size.x = 160
	(cm[2] as Label).visible = false
	_chan = [cp, cm[1], cl]
	var pp := _panel(st, PANEL_BG, Color(1, 0.85, 0.3, 0.9), 2, 12, 16, 4)
	pp.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	_prompt_lbl = _lbl(pp, 18, Color(1, 0.96, 0.75), true, 0)
	_prompt_lbl.visible = false
	_prompt_row = HBoxContainer.new()
	_prompt_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_prompt_row.add_theme_constant_override("separation", 18)
	pp.add_child(_prompt_row)
	_prompt_box = pp
	# The nap card (centre): countdown and the buyback key.
	_nap = _panel(_ui, Color(0.06, 0.06, 0.14, 0.85), Color(0.7, 0.75, 1.0, 0.7), 2, 14, 16, 6)
	_anchor(_nap, 0.5, 0.5, 0.5, 0.5, -110, 30, 110, 110)
	var nv := VBoxContainer.new()
	nv.alignment = BoxContainer.ALIGNMENT_CENTER
	nv.add_theme_constant_override("separation", -2)
	_nap.add_child(nv)
	_nap_lbl = _lbl(nv, 34, Color(0.85, 0.9, 1.0), true, 8)
	_nap_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_bb_lbl = _lbl(nv, 15, GOLD, true, 4)
	_bb_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	# The group: portrait | abilities + bars | items + money.
	var cc := CenterContainer.new()
	_anchor(cc, 0, 1, 1, 1, 0, -172, 0, -6)
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(cc)
	_hud = cc
	var grp := _panel(cc, PANEL_BG, Color(1, 1, 1, 0.22), 2, 18, 12, 8)
	_grp = grp
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	grp.add_child(row)
	var pv := VBoxContainer.new()
	pv.add_theme_constant_override("separation", 6)
	pv.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_child(pv)
	_portrait = _box(pv, Vector2(92, 92), Color(0.8, 0.3, 0.3), GOLD, 4, 46)
	_port_lbl = _lbl(_portrait, 22, Color.WHITE, true, 8)
	_center_lbl(_port_lbl)
	var lvb := _box(_portrait, Vector2(34, 34), Color(0.12, 0.1, 0.2), GOLD, 3, 17)
	_anchor(lvb, 1, 1, 1, 1, -30, -30, 4, 4)
	_lv_lbl = _lbl(lvb, 17, GOLD, true, 3)
	_center_lbl(_lv_lbl)
	_pts_chip = _box(_portrait, Vector2(34, 22), GOLD, Color(0.4, 0.3, 0.05), 2, 8)
	_anchor(_pts_chip, 0, 0, 0, 0, -6, -6, 30, 16)
	_pts_lbl = _lbl(_pts_chip, 13, Color(0.25, 0.15, 0.0), true, 0)
	_center_lbl(_pts_lbl)
	var xm := _meter(pv, 9, Color(0, 0, 0, 0.5))
	(xm[2] as Label).visible = false
	_xp_fill = xm[1]
	# WOOF WES: BISCUIT's card (HP, nap countdown, summons).
	var pc := HBoxContainer.new()
	pc.add_theme_constant_override("separation", 3)
	pv.add_child(pc)
	var pi := _tex(pc, Vector2(18, 18))
	pi.texture = icon("treat")
	var pm := _meter(pc, 12, Color(0, 0, 0, 0.5))
	(pm[0] as Control).custom_minimum_size.x = 50
	var pn := _lbl(pc, 11, GOLD, true, 3)
	_pet = [pc, pm[1], pm[2], pn]
	var mid := VBoxContainer.new()
	mid.add_theme_constant_override("separation", 5)
	row.add_child(mid)
	var ar := HBoxContainer.new()
	ar.add_theme_constant_override("separation", 8)
	ar.alignment = BoxContainer.ALIGNMENT_CENTER
	mid.add_child(ar)
	for k in 4:
		var col := VBoxContainer.new()
		col.add_theme_constant_override("separation", 1)
		ar.add_child(col)
		var plus := _box(col, Vector2(66, 12), Color(1, 0.85, 0.25), Color(0.4, 0.3, 0.05), 2, 6)
		var pl := _lbl(plus, 12, Color(0.25, 0.15, 0.0), true, 0)
		pl.text = "+"
		_center_lbl(pl)
		var cw := CenterContainer.new()
		cw.mouse_filter = Control.MOUSE_FILTER_IGNORE
		col.add_child(cw)
		var ap := _box(cw, Vector2(62, 62), Color(0.2, 0.18, 0.3), Color(1, 1, 1, 0.35), 3, 12)
		ap.mouse_filter = Control.MOUSE_FILTER_STOP
		ap.mouse_entered.connect(func(): _hover_tip = "ab:%d" % k)
		ap.mouse_exited.connect(func(): _hover_tip = "" if _hover_tip == "ab:%d" % k else _hover_tip)
		ap.gui_input.connect(_abil_click.bind(k))
		var ic := _tex(ap, Vector2.ZERO, 3.0)
		var nm := _lbl(ap, 10, Color.WHITE, true, 4)
		_center_lbl(nm)
		nm.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		var ov := Panel.new()
		ov.mouse_filter = Control.MOUSE_FILTER_IGNORE
		ov.add_theme_stylebox_override("panel", _sb(Color(0.03, 0.02, 0.08, 0.7), Color(0, 0, 0, 0), 0, 9, 0, 0))
		_anchor(ov, 0, 1, 1, 1, 3, 0, -3, -3)
		ap.add_child(ov)
		var cdl := _lbl(ap, 24, Color.WHITE, true, 8)
		_center_lbl(cdl)
		var kc := _box(ap, Vector2(30, 17), Color(0.95, 0.93, 0.85), Color(0.2, 0.18, 0.25), 2, 5)
		_anchor(kc, 0.5, 1, 0.5, 1, -15, -9, 15, 8)
		var kl := _lbl(kc, 11, Color(0.15, 0.12, 0.22), true, 0)
		_center_lbl(kl)
		var cost := _lbl(ap, 10, ENERGY_C.lightened(0.3), true, 4)
		_anchor(cost, 1, 0, 1, 0, -26, 1, -3, 14)
		cost.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		var lock := _box(ap, Vector2(22, 22), Color(0.15, 0.12, 0.2, 0.95), GOLD, 2, 11)
		_anchor(lock, 0, 0, 0, 0, 2, 2, 24, 24)
		var ll := _lbl(lock, 12, GOLD, true, 0)
		ll.text = "3"
		_center_lbl(ll)
		var gap := Control.new()
		gap.custom_minimum_size = Vector2(0, 7)
		gap.mouse_filter = Control.MOUSE_FILTER_IGNORE
		col.add_child(gap)
		var pips := _lbl(col, 10, GOLD, true, 3)
		pips.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_abil.append({"panel": ap, "icon": ic, "name": nm, "key": kl, "ov": ov, "cd": cdl, "plus": plus, "pips": pips, "cost": cost, "lock": lock})
	var hm := _meter(mid, 20, Color(0, 0, 0, 0.5))
	_hp_fill = hm[1]
	_hp_lbl = hm[2]
	(hm[0] as Control).custom_minimum_size.x = 290
	var shf := Panel.new()
	shf.anchor_bottom = 1.0
	shf.mouse_filter = Control.MOUSE_FILTER_IGNORE
	(hm[0] as Control).add_child(shf)
	(hm[0] as Control).move_child(shf, 1)
	_sh_fill = shf
	var em := _meter(mid, 14, Color(0, 0, 0, 0.5))
	_en_fill = em[1]
	_en_lbl = em[2]
	var rv := VBoxContainer.new()
	rv.add_theme_constant_override("separation", 5)
	rv.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_child(rv)
	var ig := GridContainer.new()
	ig.columns = 3
	ig.add_theme_constant_override("h_separation", 4)
	ig.add_theme_constant_override("v_separation", 4)
	rv.add_child(ig)
	for k in IT.SLOTS:
		var sp := _box(ig, Vector2(44, 44), Color(0, 0, 0, 0.35), Color(1, 1, 1, 0.18), 2, 8)
		sp.mouse_filter = Control.MOUSE_FILTER_STOP
		sp.mouse_entered.connect(func(): _hover_tip = "it:%d" % k)
		sp.mouse_exited.connect(func(): _hover_tip = "" if _hover_tip == "it:%d" % k else _hover_tip)
		sp.gui_input.connect(_slot_click.bind(k))
		var sl := _tex(sp, Vector2.ZERO, 2.0)
		var nm := _lbl(sp, 8, Color.WHITE, true, 3)
		_center_lbl(nm)
		nm.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		var ov := Panel.new()
		ov.mouse_filter = Control.MOUSE_FILTER_IGNORE
		ov.add_theme_stylebox_override("panel", _sb(Color(0.03, 0.02, 0.08, 0.7), Color(0, 0, 0, 0), 0, 7, 0, 0))
		_anchor(ov, 0, 1, 1, 1, 2, 0, -2, -2)
		sp.add_child(ov)
		var cdl := _lbl(sp, 16, Color.WHITE, true, 6)
		_center_lbl(cdl)
		var kl := _lbl(sp, 10, Color(1, 1, 1, 0.75), true, 3)
		_anchor(kl, 0, 0, 0, 0, 3, 0, 14, 12)
		kl.text = str(k + 1)
		var n := _lbl(sp, 11, GOLD, true, 4)
		_anchor(n, 1, 1, 1, 1, -16, -15, -3, -1)
		n.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		_slots.append({"panel": sp, "icon": sl, "name": nm, "ov": ov, "cd": cdl, "n": n})
	var mp := _panel(rv, Color(0, 0, 0, 0.35), Color(1, 0.85, 0.3, 0.7), 2, 10, 8, 0)
	var mv := VBoxContainer.new()
	mv.add_theme_constant_override("separation", -6)
	mp.add_child(mv)
	_wal_lbl = _lbl(mv, 24, GOLD, true, 6)
	_wal_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_inc_lbl = _lbl(mv, 12, MONEY_GREEN, false, 3)
	_inc_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER


func _build_mates() -> void:
	_mates = VBoxContainer.new()
	_anchor(_mates, 0, 0.5, 0, 0.5, 12, -150, 190, 150)
	_mates.alignment = BoxContainer.ALIGNMENT_CENTER
	_mates.add_theme_constant_override("separation", 6)
	_mates.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(_mates)
	for k in 5:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 6)
		row.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_mates.add_child(row)
		var cir := _box(row, Vector2(40, 40), Color(0.5, 0.5, 0.5), Color(0.1, 0.1, 0.1, 0.8), 3, 20)
		var il := _lbl(cir, 11, Color.WHITE, true, 4)
		_center_lbl(il)
		var lb := _box(cir, Vector2(18, 18), Color(0.12, 0.1, 0.2), GOLD, 2, 9)
		_anchor(lb, 1, 1, 1, 1, -14, -14, 4, 4)
		var ll := _lbl(lb, 11, GOLD, true, 2)
		_center_lbl(ll)
		var dot := _box(cir, Vector2(12, 12), GOLD, Color(0.3, 0.2, 0.0), 2, 6)
		_anchor(dot, 1, 0, 1, 0, -10, -2, 2, 10)
		var nap := _lbl(cir, 18, Color.WHITE, true, 6)
		_center_lbl(nap)
		var cv := VBoxContainer.new()
		cv.add_theme_constant_override("separation", 1)
		cv.alignment = BoxContainer.ALIGNMENT_CENTER
		row.add_child(cv)
		var nm := _lbl(cv, 12, Color(1, 1, 1, 0.9), true, 4)
		var hm := _meter(cv, 7, Color(0, 0, 0, 0.6))
		(hm[0] as Control).custom_minimum_size.x = 96
		(hm[2] as Label).visible = false
		row.set_meta("w", [cir, il, ll, hm[1], nap, dot, nm])


func _build_map() -> void:
	var mp := _panel(_ui, Color(0.08, 0.07, 0.12, 0.9), Color(1, 1, 1, 0.3), 2, 10, 4, 4)
	_anchor(mp, 1, 1, 1, 1, -MAP_SIZE.x - 22, -MAP_SIZE.y - 22, -10, -10)
	mp.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	mp.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_map_panel = mp
	_map = Control.new()
	_map.custom_minimum_size = MAP_SIZE
	_map.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_map.draw.connect(_draw_map)
	mp.add_child(_map)


func _build_pick_card() -> void:
	_pick_card = _panel(_ui, Color(0.06, 0.05, 0.12, 0.92), GOLD, 3, 14, 14, 10)
	_anchor(_pick_card, 1, 0.5, 1, 0.5, -400, -190, -16, 0)
	_pick_card.grow_vertical = Control.GROW_DIRECTION_BOTH
	_pick_card.visible = false
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 5)
	_pick_card.add_child(v)
	_pick_head = _lbl(v, 24, GOLD, true, 6)
	_pick_sub = _lbl(v, 13, Color(1, 1, 1, 0.75), true, 3)
	for k in 4:
		var r := HBoxContainer.new()
		r.add_theme_constant_override("separation", 8)
		v.add_child(r)
		var ic := _tex(r, Vector2(40, 40))
		ic.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
		var tv := VBoxContainer.new()
		tv.add_theme_constant_override("separation", -2)
		r.add_child(tv)
		var nm := _lbl(tv, 14, Color.WHITE, true, 4)
		var tp := _lbl(tv, 12, Color(1, 1, 1, 0.82), false, 3)
		tp.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		tp.custom_minimum_size.x = 300
		_pick_rows.append([ic, nm, tp])
	_pick_chip = _lbl(_ui, 22, GOLD, true, 8)
	_anchor(_pick_chip, 0.5, 0, 0.5, 0, -200, 130, 200, 160)
	_pick_chip.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER


## The Tab scoreboard (Dota / League style, icons and numbers only): per team a header (colour, KOs, towers and
## walls left) and a row per kid: hero portrait, name, level, K / D / A, the 6 item icons, net worth. Your row
## is outlined. The goals run along the bottom as 3 chips.
func _build_board() -> void:
	var cc := CenterContainer.new()
	cc.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(cc)
	_board = _panel(cc, Color(0.08, 0.06, 0.14, 0.94), Color(1, 1, 1, 0.3), 2, 16, 16, 12)
	_board.visible = false
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 4)
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_board.add_child(v)
	var cols := [["", 44], ["", 150], ["LV", 34], ["K", 34], ["D", 34], ["A", 34], ["", 6 * 30 + 10], ["$", 70]]
	for t in 2:
		var hb := HBoxContainer.new()
		hb.add_theme_constant_override("separation", 6)
		hb.mouse_filter = Control.MOUSE_FILTER_IGNORE
		v.add_child(hb)
		var bar := _box(hb, Vector2(200, 26), m.TEAM_COLORS[t], Color(0, 0, 0, 0.6), 2, 6)
		var bl := _lbl(bar, 15, Color.WHITE, true, 5)
		bl.text = ["RED", "BLUE"][t]
		_center_lbl(bl)
		var heads: Array = [bar]
		for ic in [["ko", "KO"], ["tower", "TW"], ["wall", "WL"]]:
			var chip := _box(hb, Vector2(76, 26), Color(0, 0, 0, 0.45), Color(1, 1, 1, 0.2), 1, 6)
			var tr := _tex(chip, Vector2(20, 20))
			tr.position = Vector2(4, 3)
			tr.size = Vector2(20, 20)
			tr.texture = icon(ic[0])
			var l := _lbl(chip, 14, Color.WHITE, true, 4)
			_anchor(l, 0, 0, 1, 1, 26, 0, -4, 0)
			l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
			l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			if tr.texture == null:
				l.text = ic[1]
				_anchor(l, 0, 0, 1, 1, 4, 0, -4, 0)
			heads.append(l)
		_board_head.append(heads)
		# Column heads.
		var ch := HBoxContainer.new()
		ch.add_theme_constant_override("separation", 6)
		ch.mouse_filter = Control.MOUSE_FILTER_IGNORE
		v.add_child(ch)
		for c in cols:
			var l := _lbl(ch, 11, Color(1, 1, 1, 0.55), true, 0)
			l.custom_minimum_size = Vector2(c[1], 0)
			l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			l.text = c[0]
		var rows: Array = []
		for k in 6:
			var row := _box(v, Vector2(0, 30), Color(1, 1, 1, 0.05), Color(0, 0, 0, 0), 0, 8)
			var hr := HBoxContainer.new()
			hr.add_theme_constant_override("separation", 6)
			hr.mouse_filter = Control.MOUSE_FILTER_IGNORE
			hr.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
			row.add_child(hr)
			var pw := Control.new()
			pw.custom_minimum_size = Vector2(cols[0][1], 30)
			pw.mouse_filter = Control.MOUSE_FILTER_IGNORE
			hr.add_child(pw)
			var port := _box(pw, Vector2(28, 28), Color(0.5, 0.5, 0.5), (m.TEAM_COLORS[t] as Color).lightened(0.2), 2, 14)
			port.position = Vector2(8, 1)
			port.size = Vector2(28, 28)
			var pl := _lbl(port, 9, Color.WHITE, true, 3)
			_center_lbl(pl)
			var cells: Array = []
			for c in range(1, 6):
				var l := _lbl(hr, 14 if c > 1 else 13, Color.WHITE, true, 4)
				l.custom_minimum_size = Vector2(cols[c][1], 0)
				l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER if c > 1 else HORIZONTAL_ALIGNMENT_LEFT
				l.size_flags_vertical = Control.SIZE_SHRINK_CENTER
				l.clip_text = true
				cells.append(l)
			var ib := HBoxContainer.new()
			ib.add_theme_constant_override("separation", 2)
			ib.custom_minimum_size = Vector2(cols[6][1], 0)
			ib.alignment = BoxContainer.ALIGNMENT_CENTER
			ib.mouse_filter = Control.MOUSE_FILTER_IGNORE
			hr.add_child(ib)
			var items: Array = []
			for i in 6:
				var sq := _box(ib, Vector2(26, 26), Color(0, 0, 0, 0.45), Color(1, 1, 1, 0.12), 1, 5)
				sq.size_flags_vertical = Control.SIZE_SHRINK_CENTER
				var tr := _tex(sq, Vector2(26, 26), 2.0)
				items.append(tr)
			var nw := _lbl(hr, 14, GOLD, true, 4)
			nw.custom_minimum_size = Vector2(cols[7][1], 0)
			nw.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
			nw.size_flags_vertical = Control.SIZE_SHRINK_CENTER
			rows.append({"row": row, "port": port, "plbl": pl, "name": cells[0], "lv": cells[1], "k": cells[2], "d": cells[3],
				"a": cells[4], "items": items, "nw": nw})
		_board_rows.append(rows)
		if t == 0:
			var gap := Control.new()
			gap.custom_minimum_size = Vector2(0, 6)
			gap.mouse_filter = Control.MOUSE_FILTER_IGNORE
			v.add_child(gap)
	# The goals, as 3 chips.
	var gr := HBoxContainer.new()
	gr.alignment = BoxContainer.ALIGNMENT_CENTER
	gr.add_theme_constant_override("separation", 8)
	gr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_child(gr)
	var goals := ["2 TOWERS", ">", "1 WALL", ">", "LUNCH", ">", "BLANKET"]
	for g in goals:
		if g == ">":
			var a := _lbl(gr, 16, Color(1, 1, 1, 0.6), true, 0)
			a.text = "▶"
		else:
			_chip(gr, g, Vector2(110, 26), Color(0.2, 0.17, 0.3), GOLD, 13)


func _board_tick(cs: Dictionary) -> void:
	var tab: bool = (_force_board or Input.is_action_pressed("scores") and get_window().has_focus()) and not bool(cs.get("pick", true)) and not (game.hud != null and game.hud._practice_on)   # (practice: Tab = the how-to-play card)
	m.tab_board = not bool(cs.get("pick", true))
	_board.visible = tab
	if not tab:
		return
	var kids: Dictionary = cs.get("kids", {})
	var me_id := Net.my_id()
	var by_team := [[], []]
	for pid in kids:
		var kt := clampi(int(kids[pid].t), 0, 1)
		by_team[kt].append(pid)
	var tw: Array = cs.get("tw", [[], []])
	var walls: Array = cs.get("walls", [0, 0])
	var kos: Array = cs.get("kos", [0, 0])
	for t in 2:
		var up := 0
		for hp in tw[t]:
			if int(hp) >= 0:
				up += 1
		var heads: Array = _board_head[t]
		heads[1].text = str(int(kos[t]))
		heads[2].text = "%d/5" % up
		heads[3].text = "%d/12" % int(walls[t])
		var list: Array = by_team[t]
		list.sort()
		for k in 6:
			var r: Dictionary = _board_rows[t][k]
			r.row.visible = k < list.size()
			if not r.row.visible:
				continue
			var pid: int = list[k]
			var kd: Dictionary = kids[pid]
			var hi := int(kd.h)
			var hero: Dictionary = H.HEROES[hi] if hi >= 0 and hi < H.HEROES.size() else {}
			(r.port as Panel).add_theme_stylebox_override("panel", _sb((hero.get("c", Color(0.5, 0.5, 0.5)) as Color).darkened(0.15), (m.TEAM_COLORS[t] as Color).lightened(0.2), 2, 14, 0, 0))
			r.plbl.text = hero_short(hero).left(4) if hi >= 0 else "?"
			r.name.text = m.pname_of(pid).replace("Bot ", "")
			r.lv.text = str(int(kd.lv))
			r.k.text = str(int(kd.k))
			r.d.text = str(int(kd.d))
			r.a.text = str(int(kd.a))
			for i in 6:
				var ii: int = int(kd.it[i]) - 1 if i < (kd.it as Array).size() else -1
				(r.items[i] as TextureRect).texture = icon(IT.ORDER[ii]) if ii >= 0 and ii < IT.ORDER.size() else null
			var nwv := int(kd.get("nw", 0))
			r.nw.text = ("$%.1fk" % (nwv / 1000.0)) if nwv >= 1000 else "$%d" % nwv
			(r.row as Panel).add_theme_stylebox_override("panel", _sb(Color(1, 1, 1, 0.12) if pid == me_id else Color(1, 1, 1, 0.04),
				GOLD if pid == me_id else Color(0, 0, 0, 0), 2 if pid == me_id else 0, 8, 0, 0))


func _build_tip() -> void:
	_tip = _panel(_ui, Color(0.06, 0.05, 0.1, 0.95), Color(1, 0.85, 0.3, 0.85), 2, 10, 12, 8)
	_tip.visible = false
	_tip.custom_minimum_size.x = 280
	var tv := VBoxContainer.new()
	tv.add_theme_constant_override("separation", 3)
	_tip.add_child(tv)
	var th := HBoxContainer.new()
	th.add_theme_constant_override("separation", 10)
	tv.add_child(th)
	_tip_icon = _tex(th, Vector2(48, 48))
	var thv := VBoxContainer.new()
	thv.alignment = BoxContainer.ALIGNMENT_CENTER
	thv.add_theme_constant_override("separation", -2)
	th.add_child(thv)
	_tip_head = _lbl(thv, 17, GOLD, true, 5)
	_tip_sub = _lbl(thv, 12, Color(1, 1, 1, 0.65), true, 3)
	_tip_chips = _lbl(tv, 13, MONEY_GREEN, true, 4)
	_tip_chips.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_tip_chips.custom_minimum_size.x = 260
	_tip_body = _lbl(tv, 13, Color(1, 1, 1, 0.9), false, 3)
	_tip_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_tip_body.custom_minimum_size.x = 260


## The SNACK SHACK panel: 3 rows (parts, finished, the consumable) of item cells with your price.
func _build_shop() -> void:
	_shop = _panel(_ui, Color(0.08, 0.06, 0.13, 0.95), Color(1.0, 0.45, 0.55, 0.95), 3, 16, 14, 10)
	_anchor(_shop, 0.5, 0.5, 0.5, 0.5, -330, -230, 330, 120)
	_shop.mouse_filter = Control.MOUSE_FILTER_STOP
	_shop.visible = false
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 6)
	_shop.add_child(v)
	var hr := HBoxContainer.new()
	v.add_child(hr)
	var head := _lbl(hr, 24, Color(1, 0.8, 0.85), true, 6)
	head.text = "SNACK SHACK"
	head.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_shop_wal = _lbl(hr, 22, GOLD, true, 6)
	var x := Button.new()
	x.text = " X "
	x.focus_mode = Control.FOCUS_NONE
	x.pressed.connect(close_shop)
	hr.add_child(x)
	var rows := []
	var at := 0
	for len in IT.SHOP_ROWS:
		rows.append(IT.ORDER.slice(at, at + int(len)))
		at += int(len)
	for r in rows:
		var g := HBoxContainer.new()
		g.add_theme_constant_override("separation", 6)
		v.add_child(g)
		for key in r:
			var cell := _box(g, Vector2(70, 92), Color(1, 1, 1, 0.06), Color(1, 1, 1, 0.15), 2, 10)
			cell.mouse_filter = Control.MOUSE_FILTER_STOP
			cell.mouse_entered.connect(func(): _hover_tip = "shop:" + key)
			cell.mouse_exited.connect(func(): _hover_tip = "" if _hover_tip == "shop:" + key else _hover_tip)
			cell.gui_input.connect(_shop_click.bind(key))
			var ic := _tex(cell, Vector2.ZERO)
			_anchor(ic, 0, 0, 1, 0, 8, 6, -8, 60)
			var nm := _lbl(cell, 9, Color.WHITE, true, 3)
			_anchor(nm, 0, 0, 1, 0, 2, 8, -2, 58)
			nm.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			nm.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
			nm.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
			var pr := _lbl(cell, 14, GOLD, true, 4)
			_anchor(pr, 0, 1, 1, 1, 0, -28, 0, -6)
			pr.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			var ok := _lbl(cell, 14, MONEY_GREEN, true, 4)
			_anchor(ok, 1, 0, 1, 0, -18, 2, -4, 18)
			_shop_cells.append({"panel": cell, "icon": ic, "name": nm, "price": pr, "owned": ok, "key": key})
	_shop_foot = _lbl(v, 12, Color(1, 1, 1, 0.7), true, 3)
	_shop_foot.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER


## SNACK SHACK cell index -> [row, column] (rows: IT.SHOP_ROWS), and back (the column clamped to the row).
func _shop_rc(i: int) -> Array:
	var r := 0
	for len in IT.SHOP_ROWS:
		if i < int(len):
			return [r, i]
		i -= int(len)
		r += 1
	return [IT.SHOP_ROWS.size() - 1, 0]


func _shop_cell(row: int, col: int) -> int:
	var at := 0
	for k in row:
		at += int(IT.SHOP_ROWS[k])
	return at + clampi(col, 0, int(IT.SHOP_ROWS[row]) - 1)


func _ui_vis(on: bool) -> void:
	if _ui != null:
		_ui.visible = on
	var h = game.hud if game != null else null
	if h != null and is_instance_valid(h) and h.get("_prompt") != null:
		h._prompt.modulate.a = 0.0 if on else 1.0   # our prompt pill shows that text instead
		# The generic key-hint line and the online list sit under the ability bar and the minimap: hidden while
		# our HUD is up (the Tab scoreboard lists everyone; the keys are on the Tab card).
		for n in ["_hint", "_players"]:
			var c = h.get(n)
			if c is CanvasItem:
				c.modulate.a = 0.0 if on else (0.65 if n == "_hint" else 1.0)


func _exit_tree() -> void:
	_ui_vis(false)
	m.cursor_mode = false
	var h = game.hud if game != null else null
	if h != null and is_instance_valid(h) and h.get("_prompt") != null:
		h._prompt.modulate.a = 1.0
		for n in ["_hint", "_players"]:
			var c = h.get(n)
			if c is CanvasItem:
				c.modulate.a = 0.65 if n == "_hint" else 1.0


# ------------------------------------------------------------------ input: raw keys (F, Ctrl+F, 1-6, B, P, Alt)

func _act(kind: int, arg := 0) -> void:
	if m == null:
		return
	if multiplayer.is_server():
		m.act(Net.my_id(), kind, arg)
	else:
		m.rpc_id(1, "_s_act", kind, arg)


# ------------------------------------------------------------------ pings (lunch_wars.gd PINGS)
const PING_LIFE := 4.0
const PING_COL := [Color(1.0, 0.3, 0.25), Color(0.35, 0.65, 1.0), Color(1.0, 0.85, 0.25), Color(0.4, 0.95, 0.45)]
var _pings: Array = []            # [{node, at, k, born}]
var ping_life := PING_LIFE        # (screenshots hold them)


## Ping the ground under the crosshair (60 m at most).
func _ping() -> void:
	var me = game.players_by_peer.get(Net.my_id())
	var cam := get_viewport().get_camera_3d()
	if me == null or not is_instance_valid(me) or cam == null:
		return
	var pos: Vector3 = me.global_position
	var fwd := -cam.global_basis.z
	var spot := pos + Vector3(fwd.x, 0, fwd.z).normalized() * 20.0
	if fwd.y < -0.02:
		var o := cam.global_position
		spot = o + fwd * ((0.0 - o.y) / fwd.y)
	var off := Vector3(spot.x - pos.x, 0, spot.z - pos.z).limit_length(60.0)
	var at := Vector3(pos.x + off.x, 0, pos.z + off.z)
	if multiplayer.is_server():
		m.ping(Net.my_id(), at)
	else:
		m.rpc_id(1, "_s_ping", at)


## A teammate's ping (k: 0 GO, 1 DEFEND, 2 HERE, 3 ON MY WAY): a beam with an icon on top and a ring on the
## ground, seen through walls, for 4 s; the minimap flashes it; a click.
func show_ping(k: int, at: Vector3, pid: int) -> void:
	var c: Color = PING_COL[clampi(k, 0, 3)]
	var n := Node3D.new()
	_fx.add_child(n)
	n.global_position = Vector3(at.x, 0.0, at.z)
	var beam := CylinderMesh.new()
	beam.top_radius = 0.05
	beam.bottom_radius = 0.05
	beam.height = 2.6
	_part(n, beam, Vector3(0, 1.3, 0), Color(c, 0.6)).material_override = _ind_mat(Color(c, 0.6))
	var ring := TorusMesh.new()
	ring.inner_radius = 0.75
	ring.outer_radius = 0.95
	ring.rings = 32
	ring.ring_segments = 4
	_part(n, ring, Vector3(0, 0.08, 0), c).material_override = _ind_mat(c)
	var icon := Node3D.new()
	icon.name = "icon"
	n.add_child(icon)
	icon.position = Vector3(0, 3.0, 0)
	var ink := _ind_mat(c)
	var white := _ind_mat(Color(1, 1, 1, 0.95))
	match k:
		0:   # GO: crossed swords
			for sgn in [-1.0, 1.0]:
				var bl := BoxMesh.new()
				bl.size = Vector3(0.12, 0.9, 0.06)
				_part(icon, bl, Vector3.ZERO, c, Vector3(0, 0, 40.0 * sgn)).material_override = ink
				var gd := BoxMesh.new()
				gd.size = Vector3(0.34, 0.08, 0.07)
				_part(icon, gd, Vector3(0.22 * sgn, -0.27, 0), Color.WHITE, Vector3(0, 0, 40.0 * sgn)).material_override = white
		1:   # DEFEND: a shield
			var sh := CylinderMesh.new()
			sh.top_radius = 0.4
			sh.bottom_radius = 0.4
			sh.height = 0.08
			_part(icon, sh, Vector3.ZERO, c, Vector3(90, 0, 0)).material_override = ink
			var bo := BoxMesh.new()
			bo.size = Vector3(0.12, 0.5, 0.1)
			_part(icon, bo, Vector3.ZERO, Color.WHITE).material_override = white
		2:   # HERE: a diamond
			var dm := BoxMesh.new()
			dm.size = Vector3(0.5, 0.5, 0.08)
			_part(icon, dm, Vector3.ZERO, c, Vector3(0, 0, 45)).material_override = ink
		_:   # ON MY WAY: a down arrow
			var sb := BoxMesh.new()
			sb.size = Vector3(0.16, 0.45, 0.08)
			_part(icon, sb, Vector3(0, 0.2, 0), c).material_override = ink
			for sgn in [-1.0, 1.0]:
				var hd := BoxMesh.new()
				hd.size = Vector3(0.14, 0.42, 0.08)
				_part(icon, hd, Vector3(0.12 * sgn, -0.12, 0), c, Vector3(0, 0, 45.0 * sgn)).material_override = ink
	_pings.append({"node": n, "at": at, "k": k, "born": Time.get_ticks_msec() / 1000.0, "pid": pid})
	while _pings.size() > 12:
		var old: Dictionary = _pings.pop_front()
		if is_instance_valid(old.node):
			(old.node as Node).queue_free()
	m._Audio.at("clink" if k != 3 else "tick", at, 0.7, 1.4 if k == 0 else (0.9 if k == 1 else 1.15))


func _pings_tick() -> void:
	var now := Time.get_ticks_msec() / 1000.0
	var cam := get_viewport().get_camera_3d()
	for i in range(_pings.size() - 1, -1, -1):
		var pg: Dictionary = _pings[i]
		var age := now - float(pg.born)
		if age >= ping_life or not is_instance_valid(pg.node):
			if is_instance_valid(pg.node):
				(pg.node as Node).queue_free()
			_pings.remove_at(i)
			continue
		var n: Node3D = pg.node
		var pop := 1.6 + 0.8 * maxf(0.0, 1.0 - age * 3.0)   # (pops in)
		var ic: Node3D = n.get_node("icon")
		ic.scale = Vector3.ONE * pop
		ic.position.y = 3.3 + sin(age * 5.0) * 0.08
		if cam != null:   # the icon faces the camera
			var to := cam.global_position - ic.global_position
			to.y = 0.0
			if to.length() > 0.1:
				ic.global_basis = Basis.looking_at(-to.normalized(), Vector3.UP)


func _playing() -> bool:
	var me = game.players_by_peer.get(Net.my_id()) if game != null else null
	return me != null and is_instance_valid(me) and me.team >= 0 and not m._cs.is_empty() and _ui.visible


## Pad Y first (before the HUD's unhandled "vote"): it's the ultimate, and only the vote's while one wants it
## (_y_is_vote), so one press never does both.
func _input(e: InputEvent) -> void:
	if e is InputEventJoypadButton and (e.button_index == JOY_BUTTON_Y or e.button_index == JOY_BUTTON_DPAD_UP and _practice() and not _shop_open):
		if game == null or game.hud == null or game.hud.blocking() or not _playing():
			return
		_pad_button(e)


func _unhandled_input(e: InputEvent) -> void:
	if game == null or game.hud == null or game.hud.blocking() or not _playing():
		return
	if e is InputEventJoypadButton:
		if e.button_index != JOY_BUTTON_Y and not (e.button_index == JOY_BUTTON_DPAD_UP and _practice() and not _shop_open):   # (Y: _input)
			_pad_button(e)
		return
	if e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_MIDDLE and not m.cursor_mode:
		_ping()
		get_viewport().set_input_as_handled()
		return
	if e is InputEventKey:
		var k: int = e.physical_keycode if e.physical_keycode != 0 else e.keycode
		if k == KEY_ALT:
			_alt = e.pressed
			return
		if k == KEY_F and not e.pressed:
			if _f_held:   # hold F = aim the ultimate (the indicator shows), release = cast
				_f_held = false
				_act(0, 3)
			get_viewport().set_input_as_handled()
			return
		if not e.pressed or e.echo:
			return
		if k == KEY_F:
			if e.ctrl_pressed:
				_act(1, 3)
			else:
				_f_held = true
			get_viewport().set_input_as_handled()
		elif k == KEY_B:
			_act(3)
			get_viewport().set_input_as_handled()
		elif k == KEY_G:
			_ping()
			get_viewport().set_input_as_handled()
		elif k == KEY_P:
			if _shop_open:
				close_shop()
			else:
				open_shop()
			get_viewport().set_input_as_handled()
		elif k == KEY_ESCAPE and _shop_open:
			close_shop()
			get_viewport().set_input_as_handled()
		else:
			var i := KEYS.find(k)
			if i >= 0:
				_act(2, i)
				get_viewport().set_input_as_handled()


## The controller's Lunch Wars buttons (raw, like the keys above; other modes never see them):
##   Y = ultimate (hold to aim, release to cast; LB + Y learns it), D-pad right = next item slot (wraps; left is
##   push-to-talk),
##   R-stick click = use it, L-stick click = recall (asleep: buyback; in your yard: open / close the SNACK SHACK).
##   With the shop open: D-pad left / right / up / down moves the highlight, R-stick click buys. D-pad down from
##   the last shop row moves the highlight onto your own item slots (the bottom bar): R-stick click there sells.
##   (R is pad B and E is X through lunch_wars.gd local_input_bits; Q stays LT.)
func _pad_button(e: InputEventJoypadButton) -> void:
	var bi: int = e.button_index
	# Y is also the global "vote" button: during the pre-game (practice vote) and the first press of an
	# end-match vote it's the vote's (the HUD agrees to end); after that it's the ultimate again.
	if bi == JOY_BUTTON_DPAD_UP and _practice() and not _shop_open:
		bi = JOY_BUTTON_Y   # practice warm-up: Y votes back to the pre-match (scripts/prematch.gd), the ultimate moves to D-pad up
	elif bi == JOY_BUTTON_Y and _y_is_vote(e.pressed):
		return
	if bi == JOY_BUTTON_Y and not e.pressed:
		if _f_held:
			_f_held = false
			_act(0, 3)
		get_viewport().set_input_as_handled()
		return
	if not e.pressed:
		return
	var n := IT.ORDER.size()
	match bi:
		JOY_BUTTON_Y:
			if Input.is_action_pressed("sprint") and int(m._cs.get("me", {}).get("pts", 0)) > 0:
				_act(1, 3)
			else:
				_f_held = true
		JOY_BUTTON_DPAD_LEFT, JOY_BUTTON_DPAD_RIGHT:
			var d := -1 if bi == JOY_BUTTON_DPAD_LEFT else 1
			if _shop_open and _pad_shop >= n:
				_pad_shop = n + posmod(_pad_shop - n + d, _slots.size())
				_pad_hover()
			elif _shop_open:
				_pad_shop = posmod(_pad_shop + d, n)
				_pad_hover()
			elif bi == JOY_BUTTON_DPAD_RIGHT:
				_pad_slot = posmod(_pad_slot + 1, _slots.size())   # (wraps; D-pad left stays push-to-talk outside the shop)
			else:
				return
		JOY_BUTTON_DPAD_UP, JOY_BUTTON_DPAD_DOWN:
			if not _shop_open:
				return   # (the camera zoom keeps these outside the shop)
			var up := bi == JOY_BUTTON_DPAD_UP
			var rows: Array = IT.SHOP_ROWS
			if _pad_shop >= n:   # (on your slots: up goes back to the shop's last row)
				if up:
					_pad_shop = _shop_cell(rows.size() - 1, _pad_shop - n)
			else:
				var rc := _shop_rc(_pad_shop)
				if up:
					_pad_shop = _shop_cell(maxi(0, rc[0] - 1), rc[1])
				elif rc[0] + 1 < rows.size():
					_pad_shop = _shop_cell(rc[0] + 1, rc[1])
				else:
					_pad_shop = n + mini(rc[1], _slots.size() - 1)   # (below the last row: your slots)
			_pad_hover()
		JOY_BUTTON_RIGHT_STICK:
			if not _shop_open and Input.is_action_pressed("sprint"):
				_ping()   # (LB + R-stick click: ping, as LB + an ability button learns it)
			elif _shop_open and _pad_shop >= n:
				_act(5, _pad_shop - n)
			elif _shop_open:
				_act(4, _pad_shop)
			else:
				_act(2, _pad_slot)
		JOY_BUTTON_LEFT_STICK:
			if _shop_open:
				close_shop()
			elif int(m._cs.get("me", {}).get("home", 0)) == 1 and int(m._cs.get("nap", {}).get(Net.my_id(), 0)) <= 0:
				open_shop()
				_pad_hover()
			else:
				_act(3)
		_:
			return
	get_viewport().set_input_as_handled()


var _end_voted := false   # (this end-match vote already got our Y)
var _y_vote_down := false  # (the Y press went to the vote: its release too)


## The practice warm-up runs (the HUD's {vote} is READY).
func _practice() -> bool:
	return game != null and game.hud != null and bool(game.hud.get("_practice_on"))


func _y_is_vote(pressed: bool) -> bool:
	var h = game.hud if game != null else null
	if h == null:
		return false
	if not bool(h.get("_endvote_on")):
		_end_voted = false
	if not pressed:
		var was := _y_vote_down
		_y_vote_down = false
		return was
	if bool(h.get("_practice_on")):
		_y_vote_down = true   # (practice: Y is READY; the ultimate is on D-pad up)
		return true
	if bool(h.get("_pregame_on")) or bool(h.get("_endvote_on")) and not _end_voted:
		_end_voted = bool(h.get("_endvote_on"))
		_y_vote_down = true
		return true
	return false


## The controller's shop highlight -> the tooltip (a shop cell, or one of your slots with its sell price).
func _pad_hover() -> void:
	var n := IT.ORDER.size()
	if _pad_shop >= n:
		_pad_slot = _pad_shop - n
		_hover_tip = "it:%d" % _pad_slot
	else:
		_hover_tip = "shop:" + str(IT.ORDER[_pad_shop])


func _abil_click(ev: InputEvent, slot: int) -> void:
	if ev is InputEventMouseButton and ev.pressed and ev.button_index == MOUSE_BUTTON_LEFT:
		_act(1, slot)   # (a click on an ability learns it when you can)


func _slot_click(ev: InputEvent, slot: int) -> void:
	if ev is InputEventMouseButton and ev.pressed:
		if ev.button_index == MOUSE_BUTTON_RIGHT and _shop_open:
			_act(5, slot)
		elif ev.button_index == MOUSE_BUTTON_LEFT:
			_act(2, slot)


func _shop_click(ev: InputEvent, key: String) -> void:
	if ev is InputEventMouseButton and ev.pressed and ev.button_index == MOUSE_BUTTON_LEFT:
		_act(4, IT.idx(key))


func open_shop() -> void:
	_shop_open = true


func close_shop() -> void:
	_shop_open = false
	_hover_tip = ""


# ------------------------------------------------------------------ per frame

func _process(dt: float) -> void:
	if m == null or game == null:
		return
	_bars_tick()
	_toy_bars_tick()
	_fx_tick(dt)
	_pings_tick()
	var me = game.players_by_peer.get(Net.my_id())
	_ui_tick(dt, me)
	_labels_tick(dt, me)
	_indicator_tick(me)
	_looks_t -= dt
	if _looks_t <= 0.0:
		_looks_t = 0.5
		_looks_tick()


# ------------------------------------------------------------------ aim indicators (hold Q / E / R / F)

func _ind_mat(c: Color) -> StandardMaterial3D:
	var mt := _mat(c)
	mt.no_depth_test = true
	mt.render_priority = 1
	return mt


func _indicator_tick(me) -> void:
	if _ind == null:
		_ind = MeshInstance3D.new()
		_ind.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_fx.add_child(_ind)
		_ind_range = MeshInstance3D.new()
		_ind_range.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var tm := TorusMesh.new()
		tm.inner_radius = 0.96
		tm.outer_radius = 1.0
		tm.rings = 48
		tm.ring_segments = 4
		_ind_range.mesh = tm
		_ind_range.material_override = _ind_mat(Color(1, 1, 1, 0.35))
		_fx.add_child(_ind_range)
	_ind.visible = false
	_ind_range.visible = false
	if me == null or not is_instance_valid(me) or not _ui.visible or m.cursor_mode or game.hud.blocking():
		return
	var kd := _kid(me.peer_id)
	var hi: int = int(kd.get("h", -1))
	if hi < 0 or (me.net_flags & 3) != 0:
		return
	var slot := -1
	if _f_held:
		slot = 3
	elif Input.is_action_pressed("rotate"):
		slot = 0
	elif Input.is_action_pressed("use") and str(m._wbtn.hover if m.get("_wbtn") != null else "") == "":
		slot = 1
	elif Input.is_action_pressed("reload"):
		slot = 2
	if slot < 0 or Input.is_key_pressed(KEY_CTRL):
		return
	var rk: Array = m._cs.get("me", {}).get("rk", [0, 0, 0, 0])
	if int(rk[slot]) <= 0:
		return
	var ab: Dictionary = H.ab_of(H.HEROES[hi], slot)
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	var pos: Vector3 = Interp.drawn_pos(me)   # the ground indicator sits under the drawn body
	var fwd := -cam.global_basis.z
	var fa := Vector3(fwd.x, 0, fwd.z).normalized()
	var r := float(ab.r)
	var col := Color(0.55, 0.85, 1.0, 0.4) if slot < 3 else Color(1, 0.8, 0.3, 0.45)
	match str(ab.aim):
		"line":
			var bm := BoxMesh.new()
			bm.size = Vector3(1.0 if r < 10.0 else 0.6, 0.02, r)
			_ind.mesh = bm
			_ind.material_override = _ind_mat(col)
			_ind.global_transform = Transform3D(Basis.looking_at(fa, Vector3.UP), Vector3(pos.x, 0.08, pos.z) + fa * r * 0.5)
			_ind.visible = true
		"spot":
			var spot := pos + fa * r
			if fwd.y < -0.03:
				var o := cam.global_position
				spot = o + fwd * ((0.0 - o.y) / fwd.y)
			var off := Vector3(spot.x - pos.x, 0, spot.z - pos.z).limit_length(r)
			var cm := CylinderMesh.new()
			var ar := float(ab.get("ar", 1.0))
			cm.top_radius = ar
			cm.bottom_radius = ar
			cm.height = 0.02
			cm.radial_segments = 32
			_ind.mesh = cm
			_ind.material_override = _ind_mat(col)
			_ind.global_transform = Transform3D(Basis(), Vector3(pos.x + off.x, 0.08, pos.z + off.z))
			_ind.visible = true
			_ind_range.visible = true
			_ind_range.global_transform = Transform3D(Basis().scaled(Vector3(r, 1, r)), Vector3(pos.x, 0.08, pos.z))
		_:
			var rr := float(ab.get("ar", r))
			if rr <= 0.1:
				return
			_ind_range.visible = true
			_ind_range.global_transform = Transform3D(Basis().scaled(Vector3(rr, 1, rr)), Vector3(pos.x, 0.08, pos.z))


# ------------------------------------------------------------------ hero looks (props on the body, client side)

func _looks_tick() -> void:
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var vis = p.get("_visual")
		if vis == null or not is_instance_valid(vis):
			continue
		var hi: int = int(_kid(pid).get("h", -1))
		var cur: int = int((vis as Node).get_meta("hero", -1))
		if cur == hi:
			continue
		var old = (vis as Node).get_node_or_null("HeroLook")
		if old != null:
			old.queue_free()
		(vis as Node).set_meta("hero", hi)
		if hi >= 0:
			var n := Node3D.new()
			n.name = "HeroLook"
			(vis as Node).add_child(n)
			_dress(n, str(H.HEROES[hi].id))


func _part(n: Node3D, mesh: Mesh, at: Vector3, c: Color, rot := Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	var mt := StandardMaterial3D.new()
	mt.albedo_color = c
	mt.roughness = 0.7
	if c.a < 1.0:
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mi.material_override = mt
	mi.position = at
	mi.rotation_degrees = rot
	n.add_child(mi)
	return mi


static func _bx(x: float, y: float, z: float) -> BoxMesh:
	var b := BoxMesh.new()
	b.size = Vector3(x, y, z)
	return b


static func _cy(r: float, h: float) -> CylinderMesh:
	var c := CylinderMesh.new()
	c.top_radius = r
	c.bottom_radius = r
	c.height = h
	c.radial_segments = 16
	return c


static func _sp(r: float) -> SphereMesh:
	var s := SphereMesh.new()
	s.radius = r
	s.height = r * 2.0
	s.radial_segments = 12
	s.rings = 6
	return s


## Each hero's props, from primitives (the design doc's "Hero looks"; -z is the front).
func _dress(n: Node3D, id: String) -> void:
	match id:
		"kev":   # a cardboard box over the torso, tape strips
			_part(n, _bx(0.66, 0.6, 0.52), Vector3(0, 0.02, 0), Color(0.74, 0.56, 0.36))
			_part(n, _bx(0.68, 0.07, 0.54), Vector3(0, 0.2, 0), Color(0.86, 0.78, 0.6))
			_part(n, _bx(0.08, 0.62, 0.54), Vector3(0.12, 0.02, 0), Color(0.86, 0.78, 0.6))
		"bri":   # a nurse cap with a red cross, a fanny pack
			_part(n, _cy(0.21, 0.12), Vector3(0, 0.86, 0), Color(1, 1, 1))
			_part(n, _bx(0.1, 0.03, 0.03), Vector3(0, 0.88, -0.21), Color(0.9, 0.15, 0.15))
			_part(n, _bx(0.03, 0.1, 0.03), Vector3(0, 0.88, -0.21), Color(0.9, 0.15, 0.15))
			_part(n, _bx(0.34, 0.15, 0.14), Vector3(0, -0.16, -0.24), Color(1.0, 0.5, 0.65))
		"sadie":   # a backwards cap, a slingshot in the right hand
			_part(n, _sp(0.2), Vector3(0, 0.82, 0), Color(0.35, 0.75, 0.35)).scale = Vector3(1, 0.5, 1)
			_part(n, _bx(0.26, 0.03, 0.18), Vector3(0, 0.8, 0.24), Color(0.25, 0.6, 0.25))
			_part(n, _bx(0.04, 0.22, 0.04), Vector3(0.36, -0.08, -0.12), Color(0.5, 0.32, 0.18))
			_part(n, _bx(0.04, 0.14, 0.04), Vector3(0.31, 0.08, -0.12), Color(0.5, 0.32, 0.18), Vector3(0, 0, 25))
			_part(n, _bx(0.04, 0.14, 0.04), Vector3(0.41, 0.08, -0.12), Color(0.5, 0.32, 0.18), Vector3(0, 0, -25))
		"pip":   # a pillow in hand, a sleep mask on the forehead
			_part(n, _bx(0.46, 0.26, 0.13), Vector3(0.4, -0.02, -0.08), Color(0.95, 0.95, 1.0), Vector3(0, 0, 70))
			_part(n, _bx(0.42, 0.07, 0.42), Vector3(0, 0.74, 0), Color(0.3, 0.32, 0.6))
		"finn":   # goggles, a soda bottle
			for sx in [-0.09, 0.09]:
				_part(n, _cy(0.07, 0.05), Vector3(sx, 0.64, -0.24), Color(0.6, 0.9, 1.0, 0.8), Vector3(90, 0, 0))
			_part(n, _bx(0.44, 0.04, 0.44), Vector3(0, 0.64, 0), Color(0.2, 0.2, 0.25))
			_part(n, _cy(0.06, 0.26), Vector3(0.36, -0.06, -0.12), Color(0.3, 0.8, 0.45))
		"bea":   # a hard hat, a tool belt, a toy block
			_part(n, _sp(0.23), Vector3(0, 0.82, 0), Color(1.0, 0.82, 0.15)).scale = Vector3(1, 0.6, 1)
			_part(n, _cy(0.29, 0.03), Vector3(0, 0.78, 0), Color(1.0, 0.82, 0.15))
			_part(n, _bx(0.6, 0.09, 0.5), Vector3(0, -0.2, 0), Color(0.5, 0.33, 0.18))
			_part(n, _bx(0.2, 0.2, 0.2), Vector3(0.38, -0.05, -0.12), Color(0.95, 0.35, 0.3))
		"bo":   # a bubble wand with a bubble on it
			_part(n, _cy(0.02, 0.42), Vector3(0.36, 0.02, -0.14), Color(0.9, 0.5, 0.8))
			_part(n, _cy(0.1, 0.02), Vector3(0.36, 0.25, -0.14), Color(0.9, 0.5, 0.8), Vector3(90, 0, 0))
			_part(n, _sp(0.16), Vector3(0.36, 0.48, -0.3), Color(0.75, 0.92, 1.0, 0.45))
			_part(n, _bx(0.3, 0.16, 0.3), Vector3(0, -0.78, -0.02), Color(1.0, 0.85, 0.2))
		"wes":   # floppy dog ears, a whistle
			for sx in [-0.2, 0.2]:
				_part(n, _bx(0.08, 0.26, 0.14), Vector3(sx, 0.68, 0), Color(0.55, 0.35, 0.2), Vector3(0, 0, -20.0 * signf(sx)))
			_part(n, _cy(0.04, 0.1), Vector3(0, 0.3, -0.26), Color(0.85, 0.85, 0.9), Vector3(90, 0, 0))


func _kid(pid: int) -> Dictionary:
	if m._cs.is_empty():
		return {}
	var k = m._cs.get("kids", {}).get(pid)
	return k if k is Dictionary else {}


## Floating bars over kids: team-coloured HP with a level badge and a white shield segment.
func _bars_tick() -> void:
	var hp: Dictionary = m._cs.get("hp", {}) if not m._cs.is_empty() else {}
	var fl: Dictionary = m._cs.get("fl", {}) if not m._cs.is_empty() else {}
	var my_team := -1
	var me = game.players_by_peer.get(Net.my_id())
	if me != null and is_instance_valid(me):
		my_team = me.team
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
		var f: int = int(fl.get(pid, 0))
		# SNEAK: enemies see a sneaking kid only up close (the server still sends them: a friends' game).
		var hide: bool = (f & 4) != 0 and p.team != my_team and me != null and is_instance_valid(me) and me.global_position.distance_to(p.global_position) > 4.0
		p.visible = not hide
		var kd := _kid(pid)
		var lv := str(kd.get("lv", 1))
		if (b.lv as Label3D).text != lv:
			(b.lv as Label3D).text = lv
		var a := 0.6 if pct >= 100 else 1.0
		if not is_equal_approx(float(b.a), a):
			b.a = a
			(b.bg.material_override as StandardMaterial3D).albedo_color.a = 0.8 * a
			b.pct = -1
		var pips: Array = b.pips
		(pips[0] as Node3D).visible = (f & 2) != 0
		(pips[1] as Node3D).visible = (f & 8) != 0
		(pips[2] as Node3D).visible = (f & 32) != 0
		(pips[3] as Node3D).visible = (f & 4) != 0 and p.team == my_team
		var sh := (f & 1) != 0
		if int(b.pct) != pct or bool(b.get("sh", false)) != sh:
			b.pct = pct
			b.sh = sh
			_set_bar(b, pct, p.team, BAR_W, BAR_H)
			(b.shield as MeshInstance3D).visible = sh


func _set_bar(b: Dictionary, pct: int, team: int, w: float, h: float) -> void:
	var f := clampf(pct / 100.0, 0.0, 1.0)
	var q: QuadMesh = b.fill
	q.size = Vector2(maxf(0.0005, w * f), h)
	q.center_offset = Vector3(-w * 0.5 + w * f * 0.5, float(b.y), 0.0)
	var c: Color = _tcol(team).lightened(0.15)
	if f < 0.3:
		c = c.lerp(Color(1, 0.95, 0.3), 0.35)
	c.a = float(b.get("a", 1.0))
	(b.fmi.material_override as StandardMaterial3D).albedo_color = c
	if b.has("shield"):
		var sq: QuadMesh = b.shq
		var sw := minf(w * 0.3, w)
		sq.size = Vector2(sw, h * 0.5)
		sq.center_offset = Vector3(-w * 0.5 + w * f - sw * 0.5 + 0.001, float(b.y) + h * 0.5, 0.0)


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
			var team := 0 if str(e.pname).begins_with(m.TEAM_NAMES[0]) else (1 if str(e.pname).begins_with(m.TEAM_NAMES[1]) else 2)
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
	fmi.material_override = _bar_mat(_tcol(team), 2)
	fmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(fmi)
	var out := {"root": root, "fill": fq, "fmi": fmi, "bg": bg, "pct": -1, "y": y, "a": 1.0, "team": team}
	if badge:
		var shm := MeshInstance3D.new()
		var shq := QuadMesh.new()
		shm.mesh = shq
		shm.material_override = _bar_mat(Color(1, 1, 1, 0.95), 3)
		shm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		shm.visible = false
		root.add_child(shm)
		out["shield"] = shm
		out["shq"] = shq
		# Status pips right of the bar: slowed (blue), floating / stunned (yellow), NOT NAP TIME (green), sneaking (purple).
		var pips: Array = []
		for k in 4:
			var pm := MeshInstance3D.new()
			var pq := QuadMesh.new()
			pq.size = Vector2(h, h)
			pq.center_offset = Vector3(w * 0.5 + 0.004 + h * 0.6 + k * (h + 0.002), y, 0)
			pm.mesh = pq
			pm.material_override = _bar_mat([Color(0.4, 0.7, 1.0), Color(1.0, 0.9, 0.3), Color(0.4, 1.0, 0.5), Color(0.75, 0.5, 1.0)][k], 3)
			pm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			pm.visible = false
			root.add_child(pm)
			pips.append(pm)
		out["pips"] = pips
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


func _ui_tick(dt: float, me) -> void:
	if _ui == null:
		return
	var h = game.hud
	var vis: bool = h != null and h.visible and not m._cs.is_empty() and not OS.get_cmdline_user_args().has("--no-hud")
	if vis and (h._vote.visible or h._results.visible or h._intro.visible or h._picker.visible or h._pregame_on):
		vis = false
	if vis != _ui.visible:
		_ui_vis(vis)
	var playing: bool = vis and me != null and is_instance_valid(me) and me.team >= 0
	m.cursor_mode = playing and (_shop_open or _alt or Input.is_key_pressed(KEY_ALT))
	if not vis:
		return
	if _prompt_lbl.text != h._prompt.text:
		_prompt_lbl.text = h._prompt.text
		h.fill_chips(_prompt_row, h._prompt.text, 18)
	_prompt_box.visible = h._prompt.text != ""
	_tip_tick(me)
	_feed_tick()
	_board_tick(m._cs)
	_ui_t -= dt
	if _ui_t > 0.0:
		return
	_ui_t = 0.1
	_top.queue_redraw()
	_map.queue_redraw()
	var cs: Dictionary = m._cs
	_hud.visible = playing
	_mates.visible = playing
	_shop.visible = playing and _shop_open
	_nap.visible = false
	_chan[0].visible = false
	_pick_card.visible = false
	_pick_chip.visible = false
	if not playing:
		return
	var t: int = clampi(me.team, 0, 1)
	var mine: Dictionary = cs.get("me", {})
	_bottom(me, t, mine)
	_mates_tick(me, t)
	if _shop_open:
		_shop_tick(mine, me)
	var nap: int = int(cs.get("nap", {}).get(me.peer_id, 0))
	if nap > 0:
		_nap.visible = true
		_nap_lbl.text = "NAP  %d" % nap
		var clk: float = float(cs.clk)
		var bbr: float = float(mine.get("bb", 0.0))
		_bb_lbl.text = ("[%s] WAKE UP  $%d" % ["L3" if _Controls.using_pad else "B", int(mine.get("bbc", 0))]) if bbr <= clk else "WAKE UP %ds" % ceili(bbr - clk)
		_bb_lbl.add_theme_color_override("font_color", GOLD if bbr <= clk and int(mine.get("w", 0)) >= int(mine.get("bbc", 0)) else Color(0.7, 0.7, 0.7))
	if int(mine.get("ch", 0)) > 0:
		_chan[0].visible = true
		_chan[2].text = "RECALL" if int(mine.ch) == 1 else "COMING!"
		_set_meter(_chan[1], int(mine.get("chp", 0)) / 100.0, ENERGY_C)
	if bool(cs.get("pick", false)):
		_pick_chip.visible = true
		_pick_chip.text = "PICK A HERO  %s" % _mmss(maxi(0, ceili(m.PICK_TIME - float(cs.clk))))
		if _kid(me.peer_id).get("h", -1) >= 0:
			_pick_chip.text = "GATES OPEN IN %s" % _mmss(maxi(0, ceili(m.PICK_TIME - float(cs.clk))))
	_pick_card_tick()


func _bottom(me, t: int, mine: Dictionary) -> void:
	var cs: Dictionary = m._cs
	var team_c: Color = m.TEAM_COLORS[t]
	var kd := _kid(me.peer_id)
	var hi: int = int(kd.get("h", -1))
	var lv: int = int(kd.get("lv", 1))
	var hero: Dictionary = H.HEROES[hi] if hi >= 0 else {}
	var hc: Color = hero.get("c", Color(0.5, 0.5, 0.55))
	_portrait.add_theme_stylebox_override("panel", _sb(hc.darkened(0.15), team_c.lightened(0.2), 5, 46, 0, 0))
	_port_lbl.text = hero_short(hero) if hi >= 0 else "?"
	_lv_lbl.text = str(lv)
	_set_meter(_xp_fill, int(mine.get("xp", 0)) / 100.0, Color(0.75, 0.5, 1.0))
	var pc: Array = mine.get("pet", [255, 0, 0])
	_pet[0].visible = hi >= 0 and str(hero.id) == "wes"
	if _pet[0].visible:
		var php: int = int(pc[0])
		_set_meter(_pet[1], (php / 100.0) if php != 255 else 0.0, Color(0.85, 0.6, 0.3))
		_pet[2].text = str(int(pc[1])) if php == 255 else ""
		_pet[3].text = ("+%d" % int(pc[2])) if int(pc[2]) > 0 else ""
	var pts: int = int(mine.get("pts", 0)) if hi >= 0 else 0
	_pts_chip.visible = pts > 0
	_pts_lbl.text = "+%d" % pts
	# HP, shield, energy.
	var mx: int = m.client_max_hp(me.peer_id)
	var pct: int = int(cs.get("hp", {}).get(me.peer_id, 100))
	_hp_lbl.text = "%d / %d" % [int(roundf(mx * pct / 100.0)), mx]
	_set_meter(_hp_fill, pct / 100.0, Color(1.0, 0.35, 0.25) if pct < 30 else Color(0.3, 0.8, 0.35))
	var fl: int = int(cs.get("fl", {}).get(me.peer_id, 0))
	_sh_fill.visible = (fl & 1) != 0
	if _sh_fill.visible:
		_set_meter(_sh_fill, minf(0.25, 1.0 - pct / 100.0 + 0.08), Color(1, 1, 1, 0.85), pct / 100.0 - 0.02)
	var en := int(mine.get("en", 100))
	var emx := maxi(1, int(mine.get("emx", 100)))
	_en_lbl.text = "%d / %d" % [en, emx]
	_set_meter(_en_fill, float(en) / emx, ENERGY_C)
	# Abilities.
	var clk: float = float(cs.clk)
	var hud = game.hud
	var rk: Array = mine.get("rk", [0, 0, 0, 0])
	var rd: Array = mine.get("rd", [0.0, 0.0, 0.0, 0.0])
	for k in 4:
		var a: Dictionary = _abil[k]
		if hi < 0:
			(a.panel as Control).visible = false
			(a.plus as Control).modulate.a = 0.0
			a.pips.text = ""
			continue
		(a.panel as Control).visible = true
		var ab: Dictionary = H.ab_of(hero, k)
		var r: int = int(rk[k])
		var tex := icon(str(ab.icon))
		(a.icon as TextureRect).texture = tex
		a.name.text = "" if tex != null else str(ab.name)
		a.key.text = (_cap(hud.key_of(AB_KEYS[k])) if k < 3 else "F") if not _Controls.using_pad else ["LT", "X", "B", "UP" if _practice() else "Y"][k]
		var cd := maxf(0.0, float(rd[k]) - clk)
		var full: float = float(ab.cd[maxi(0, r - 1)])
		var ov: Panel = a.ov
		ov.anchor_top = 1.0 - clampf(cd / maxf(1.0, full), 0.0, 1.0) if r > 0 else 0.0
		ov.offset_top = 0
		a.cd.text = str(ceili(cd)) if cd > 0.0 else ""
		a.cost.text = str(int(ab.en))
		var low: bool = en < int(ab.en) and cd <= 0.0
		var bc: Color = hc.lightened(0.2) if k < 3 else GOLD
		var lit: bool = r > 0 and cd <= 0.0 and not low
		(a.panel as Panel).add_theme_stylebox_override("panel", _sb(bc.darkened(0.6) if not low else Color(0.15, 0.2, 0.35), bc if lit else Color(1, 1, 1, 0.2), 3, 12, 0, 0))
		(a.icon as TextureRect).modulate = Color(1, 1, 1, 0.35) if r == 0 else (Color(0.55, 0.65, 1.0, 0.8) if low else Color.WHITE)
		var can: bool = pts > 0 and r < H.rank_cap(hero, k, lv)
		(a.plus as Control).modulate.a = (0.65 + 0.35 * sin(Time.get_ticks_msec() * 0.008)) if can else 0.0
		(a.lock as Control).visible = H.SLOTS[k] == hero.sig and lv < 3
		var mxr := 3 if k == 3 else 4
		a.pips.text = "●".repeat(r) + "○".repeat(mxr - r)
	# Items.
	var items: Array = kd.get("it", [0, 0, 0, 0, 0, 0])
	var stacks: Array = kd.get("st", [0, 0, 0, 0, 0, 0])
	var ird: Array = mine.get("ird", [0.0, 0.0, 0.0, 0.0, 0.0, 0.0])
	for k in _slots.size():
		var sl: Dictionary = _slots[k]
		var ii: int = int(items[k]) if k < items.size() else 0
		if ii > 0:
			var key: String = IT.ORDER[ii - 1]
			var itd: Dictionary = IT.ITEMS[key]
			var tex := icon(key)
			(sl.icon as TextureRect).texture = tex
			sl.name.text = "" if tex != null else str(itd.name)
			(sl.panel as Panel).add_theme_stylebox_override("panel", _sb((itd.c as Color).darkened(0.55), (itd.c as Color) if itd.has("active") else Color(0, 0, 0, 0), 2, 8, 0, 0))
			var cd := maxf(0.0, float(ird[k]) - clk) if k < ird.size() else 0.0
			var full: float = float(itd.active.cd) if itd.has("active") else 1.0
			(sl.ov as Panel).anchor_top = 1.0 - clampf(cd / maxf(1.0, full), 0.0, 1.0)
			(sl.ov as Panel).offset_top = 0
			sl.cd.text = str(ceili(cd)) if cd > 0.0 else ""
			sl.n.text = str(int(stacks[k])) if itd.has("stack") else ""
		else:
			(sl.icon as TextureRect).texture = null
			sl.name.text = ""
			sl.cd.text = ""
			sl.n.text = ""
			(sl.ov as Panel).anchor_top = 1.0
			(sl.panel as Panel).add_theme_stylebox_override("panel", _sb(Color(0, 0, 0, 0.35), Color(1, 1, 1, 0.18), 2, 8, 0, 0))
		if _Controls.using_pad and k == _pad_slot:   # (the controller's picked slot: R-stick click uses it)
			var sbp: StyleBoxFlat = (sl.panel as Panel).get_theme_stylebox("panel").duplicate()
			sbp.border_color = GOLD
			sbp.set_border_width_all(4)
			(sl.panel as Panel).add_theme_stylebox_override("panel", sbp)
	_wal_lbl.text = "$%d" % int(mine.get("w", 0))
	_inc_lbl.text = "+$%d / 10s" % int(mine.get("inc", 0))


func _mates_tick(me, t: int) -> void:
	var cs: Dictionary = m._cs
	var mates: Array = []
	for pid in game.players_by_peer:
		var q = game.players_by_peer[pid]
		if is_instance_valid(q) and q.team == t and pid != me.peer_id:
			mates.append(q)
	var hp: Dictionary = cs.get("hp", {})
	var naps: Dictionary = cs.get("nap", {})
	var fl: Dictionary = cs.get("fl", {})
	for k in _mates.get_child_count():
		var row: Control = _mates.get_child(k)
		row.visible = k < mates.size()
		if not row.visible:
			continue
		var q = mates[k]
		var w: Array = row.get_meta("w")
		var kd := _kid(q.peer_id)
		var hi: int = int(kd.get("h", -1))
		var hero: Dictionary = H.HEROES[hi] if hi >= 0 else {}
		var pct: int = int(hp.get(q.peer_id, 100))
		var nap: int = int(naps.get(q.peer_id, 0))
		(w[0] as Panel).add_theme_stylebox_override("panel", _sb((hero.get("c", Color(0.5, 0.5, 0.5)) as Color).darkened(0.15) if nap <= 0 else Color(0.25, 0.25, 0.3), (m.TEAM_COLORS[t] as Color).lightened(0.2), 3, 20, 0, 0))
		w[1].text = hero_short(hero).left(4) if nap <= 0 and hi >= 0 else ""
		w[2].text = str(kd.get("lv", 1))
		_set_meter(w[3], pct / 100.0, Color(0.3, 0.8, 0.35) if pct >= 30 else Color(1, 0.35, 0.25))
		w[4].text = str(nap) if nap > 0 else ""
		(w[5] as Control).visible = (int(fl.get(q.peer_id, 0)) & 16) != 0
		w[6].text = str(q.pname).replace("Bot ", "").left(10)


## A short key cap: "Right click" -> "RMB".
func _cap(t: String) -> String:
	if t.begins_with("Right"):
		return "RMB"
	if t.begins_with("Left"):
		return "LMB"
	return t.left(5)


# ------------------------------------------------------------------ the top strip, the minimap

func _draw_top() -> void:
	if m._cs.is_empty():
		return
	var cs: Dictionary = m._cs
	var tw: Array = cs.get("tw", [[], []])
	var font := UI.bold()
	var w := _top.size.x
	for t in 2:
		var c: Color = m.TEAM_COLORS[t]
		var x0 := w * 0.5 - 70.0 - 5 * 22.0 if t == 0 else w * 0.5 + 70.0
		for i in 5:
			var hp: int = int(tw[t][i]) if i < tw[t].size() else -1
			var r := Rect2(x0 + i * 22.0, 4, 18, 22)
			_top.draw_rect(r, Color(0, 0, 0, 0.55))
			if hp >= 0:
				_top.draw_rect(Rect2(r.position + Vector2(2, 2 + 18.0 * (1.0 - hp / 100.0)), Vector2(14, 18.0 * hp / 100.0)), c.lightened(0.25))
			else:
				_top.draw_line(r.position + Vector2(2, 2), r.end - Vector2(2, 2), Color(1, 1, 1, 0.7), 2.0)
				_top.draw_line(Vector2(r.position.x + 2, r.end.y - 2), Vector2(r.end.x - 2, r.position.y + 2), Color(1, 1, 1, 0.7), 2.0)
			_top.draw_rect(r, Color(1, 1, 1, 0.35), false, 1.0)
	var kos: Array = cs.get("kos", [0, 0])
	var nw := maxi(0, ceili(float(cs.get("wave", 0.0)) - float(cs.clk)))
	var mid := "%d  ·  %d" % [int(kos[0]), int(kos[1])]
	_top.draw_string_outline(font, Vector2(w * 0.5 - 60, 22), mid, HORIZONTAL_ALIGNMENT_CENTER, 120, 20, 6, Color(0, 0, 0, 0.9))
	_top.draw_string(font, Vector2(w * 0.5 - 60, 22), mid, HORIZONTAL_ALIGNMENT_CENTER, 120, 20, Color.WHITE)
	if bool(cs.get("pick", false)):
		return   # (the hero pick's countdown sits right under: no waves yet anyway)
	var wl := "WAVE %d  ·  NEXT %d" % [int(cs.get("wn", 0)), nw]
	if bool(cs.get("recess", false)):
		wl = "RECESS!  " + wl
	var tb := float(cs.get("truck", 0.0))
	if tb > float(cs.clk):
		wl += "  ·  TRUCK %s" % _mmss(ceili(tb - float(cs.clk)))
	elif float(cs.clk) >= 480.0:
		wl += "  ·  TRUCK UP!"
	_top.draw_string_outline(font, Vector2(w * 0.5 - 160, 40), wl, HORIZONTAL_ALIGNMENT_CENTER, 320, 13, 5, Color(0, 0, 0, 0.9))
	_top.draw_string(font, Vector2(w * 0.5 - 160, 40), wl, HORIZONTAL_ALIGNMENT_CENTER, 320, 13, Color(1, 0.95, 0.8))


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
	var broken: Array = m._cs.get("broken", [[false, false], [false, false]])
	for t in 2:
		var c: Color = m.TEAM_COLORS[t]
		var home := _mp(-m._f(t) * m.HOME.x, m.HOME.y)
		_map.draw_rect(Rect2(home - Vector2(6, 6), Vector2(12, 12)), c.darkened(0.2))
		_map.draw_rect(Rect2(home - Vector2(6, 6), Vector2(12, 12)), Color.WHITE, false, 1.5)
		for i in m.TOWERS.size():
			if i < tw[t].size() and int(tw[t][i]) >= 0:
				var tp: Vector2 = m.TOWERS[i][0]
				var at := _mp(-m._f(t) * tp.x, tp.y)
				_map.draw_rect(Rect2(at - Vector2(3.5, 3.5), Vector2(7, 7)), c.lightened(0.35))
				_map.draw_rect(Rect2(at - Vector2(3.5, 3.5), Vector2(7, 7)), Color.BLACK, false, 1.0)
		for lane in 2:
			if broken[t][lane]:
				var z: float = 0.0 if lane == 0 else m.ALLEY_Z
				var at2 := _mp(-m._f(t) * 30.0, z)
				_map.draw_rect(Rect2(at2 - Vector2(2, 8), Vector2(4, 16)), Color(1, 0.2, 0.15))
	# Vision (Dota / League minimap fog): enemies show only near what your team can see with: your kids, toys
	# and towers, your yard, and WOOF WES's pets, which see further (a guarding BISCUIT is a scout ward).
	var my_id := Net.my_id()
	var me_q = game.players_by_peer.get(my_id)
	var my_t: int = me_q.team if me_q != null and is_instance_valid(me_q) and me_q.team >= 0 else -1
	var eyes: Array = []    # [Vector2 xz, radius]
	if my_t >= 0:
		for pid in game.players_by_peer:
			var q = game.players_by_peer[pid]
			if is_instance_valid(q) and q.team == my_t:
				eyes.append([Vector2(q.global_position.x, q.global_position.z), VISION_KID])
		for i in m.TOWERS.size():
			if i < tw[my_t].size() and int(tw[my_t][i]) >= 0:
				var tp2: Vector2 = m.TOWERS[i][0]
				eyes.append([Vector2(-m._f(my_t) * tp2.x, tp2.y), VISION_TOWER])
	var ids: Array = m.toys.keys() if not m.toys.is_empty() else m.toy_hp.keys()
	var cols := [(m.TEAM_COLORS[0] as Color).lightened(0.3), (m.TEAM_COLORS[1] as Color).lightened(0.3)]
	var foes: Array = []    # [entity, colour]
	for eid in ids:
		var e = game.entities.get(eid)
		if e == null or not is_instance_valid(e):
			continue
		var nm := str(e.pname)
		var et := 0 if nm.begins_with(m.TEAM_NAMES[0]) else (1 if nm.begins_with(m.TEAM_NAMES[1]) else -1)
		var tc: Color = cols[et] if et >= 0 else Color(1, 0.85, 0.3)
		if et == my_t and my_t >= 0:
			var pet := _is_pet(nm)
			eyes.append([Vector2(e.global_position.x, e.global_position.z), VISION_PET if pet else VISION_TOY])
			_map.draw_rect(Rect2(_mp(e.global_position.x, e.global_position.z) - Vector2(1.5, 1.5), Vector2(3, 3)), tc)
			if pet:   # a scout: a ring the size of what it sees
				_map.draw_arc(_mp(e.global_position.x, e.global_position.z), VISION_PET / MAP.size.x * MAP_SIZE.x, 0, TAU, 20, Color(1, 1, 1, 0.35), 1.0)
		else:
			foes.append([e, tc])
	for f in foes:
		var fe = f[0]
		if my_t < 0 or _seen(eyes, fe.global_position, my_t):
			_map.draw_rect(Rect2(_mp(fe.global_position.x, fe.global_position.z) - Vector2(1.5, 1.5), Vector2(3, 3)), f[1])
	for pid in game.players_by_peer:
		var q = game.players_by_peer[pid]
		if not is_instance_valid(q) or q.team < 0 or not q.visible:
			continue
		if my_t >= 0 and q.team != my_t and not _seen(eyes, q.global_position, my_t):
			continue
		var at := _mp(q.global_position.x, q.global_position.z)
		_map.draw_circle(at, 5.0 if pid == my_id else 3.8, Color.WHITE if pid == my_id else Color.BLACK)
		_map.draw_circle(at, 3.2 if pid == my_id else 2.6, m.TEAM_COLORS[q.team])
	var now := Time.get_ticks_msec() / 1000.0
	for pg in _pings:
		var age := now - float(pg.born)
		var c: Color = PING_COL[clampi(int(pg.k), 0, 3)]
		var pa := _mp(float(pg.at.x), float(pg.at.z))
		_map.draw_arc(pa, 4.0 + 6.0 * fmod(age, 1.0), 0, TAU, 20, Color(c, 1.0 - fmod(age, 1.0)), 2.0)
		_map.draw_circle(pa, 2.5, c)


const VISION_KID := 12.0
const VISION_TOY := 8.0
const VISION_TOWER := 10.0
const VISION_PET := 15.0
const PET_NAMES := ["BISCUIT", "Neighbour Dog", "Alley Cat"]


func _is_pet(nm: String) -> bool:
	for k in PET_NAMES:
		if nm.contains(k):
			return true
	return false


## Can team t see this spot (their own yard always)?
func _seen(eyes: Array, pos: Vector3, t: int) -> bool:
	if m._in_yard(pos, t):
		return true
	var p2 := Vector2(pos.x, pos.z)
	for ey in eyes:
		if (ey[0] as Vector2).distance_squared_to(p2) <= float(ey[1]) * float(ey[1]):
			return true
	return false


# ------------------------------------------------------------------ hero cards (the pick), tooltips, the shop

func _pick_card_tick() -> void:
	if not bool(m._cs.get("pick", false)):
		return
	var wb = m.get("_wbtn")
	if wb == null:
		return
	var hk: String = str(wb.hover)
	if not hk.begins_with("m|pick."):
		return
	var hi := int(hk.get_slice(".", 2))
	_show_hero_card(hi)


func _show_hero_card(hi: int) -> void:
	var h: Dictionary = H.HEROES[hi]
	_pick_card.visible = true
	_pick_head.text = h.name
	_pick_head.add_theme_color_override("font_color", (h.c as Color).lightened(0.3))
	_pick_sub.text = "%s  ·  %d HP  ·  %d DMG  ·  %s %d m%s" % [h.role, int(h.hp), int(h.dmg), "RANGED" if h.ranged else "MELEE", int(h.rng), ("  ·  " + str(h.passive)) if h.has("passive") else ""]
	for k in 4:
		var ab: Dictionary = H.ab_of(h, k)
		var r: Array = _pick_rows[k]
		(r[0] as TextureRect).texture = icon(str(ab.icon))
		var keyn: String = ["Q", "E", "R", "F"][k]
		r[1].text = "[%s] %s%s" % [keyn, ab.name, "  (SIGNATURE)" if H.SLOTS[k] == h.sig else ("  (ULTIMATE)" if k == 3 else "")]
		r[2].text = str(ab.tip)


## Tooltip cards: ability squares, item slots, shop cells (mouse over, with the cursor free).
func _tip_tick(me) -> void:
	var on: bool = _hover_tip != "" and m.cursor_mode and me != null and is_instance_valid(me)
	_tip.visible = false
	if not on:
		return
	var parts := _hover_tip.split(":")
	var kd := _kid(me.peer_id)
	var mine: Dictionary = m._cs.get("me", {})
	match parts[0]:
		"ab":
			var hi: int = int(kd.get("h", -1))
			if hi < 0:
				return
			var hero: Dictionary = H.HEROES[hi]
			var k := int(parts[1])
			var ab: Dictionary = H.ab_of(hero, k)
			var r: int = int((mine.get("rk", [0, 0, 0, 0]) as Array)[k])
			_tip_icon.texture = icon(str(ab.icon))
			_tip_head.text = str(ab.name)
			_tip_sub.text = "[%s]  RANK %d/%d%s" % [["Q", "E", "R", "F"][k], r, 3 if k == 3 else 4, "  ·  SIGNATURE (LV 3)" if H.SLOTS[k] == hero.sig else ("  ·  ULTIMATE (LV 6/11/15)" if k == 3 else "")]
			var pw: Array = ab.pow
			var cds: Array = ab.cd
			_tip_chips.text = "POWER %s   ·   CD %s s   ·   %d ENERGY%s" % [_ranks(pw, r), _ranks(cds, r), int(ab.en), ("   ·   %d m" % int(ab.r)) if float(ab.r) > 0.0 else ""]
			_tip_body.text = str(ab.tip) + (("\n[LB+%s] LEARN" % ["LT", "X", "B", "UP" if _practice() else "Y"][k] if _Controls.using_pad else "\n[Ctrl+%s] or click: LEARN" % ["Q", "E", "R", "F"][k]) if int(mine.get("pts", 0)) > 0 else "")
		"it":
			var items: Array = kd.get("it", [])
			var k2 := int(parts[1])
			if k2 >= items.size() or int(items[k2]) <= 0:
				return
			_item_tip(IT.ORDER[int(items[k2]) - 1], "[%s]  SELL $%d" % ["R3" if _Controls.using_pad and _shop_open else str(k2 + 1), int(IT.total(IT.ORDER[int(items[k2]) - 1]) * IT.SELL_BACK)])
		"shop":
			_item_tip(parts[1], "")
	_tip.visible = true
	var mp := get_viewport().get_mouse_position()
	var vs := get_viewport().get_visible_rect().size
	_tip.reset_size()
	var sz := _tip.get_combined_minimum_size()
	_tip.position = Vector2(clampf(mp.x + 18.0, 4.0, vs.x - sz.x - 4.0), clampf(mp.y - sz.y - 12.0, 4.0, vs.y - sz.y - 4.0))


func _ranks(v: Array, r: int) -> String:
	var out: PackedStringArray = []
	for i in v.size():
		var s := str(int(v[i])) if float(v[i]) == floorf(float(v[i])) else str(snappedf(float(v[i]), 0.1))
		out.append(("[%s]" % s) if i == r - 1 else s)
	return "/".join(out)


func _item_tip(key: String, extra: String) -> void:
	var itd: Dictionary = IT.ITEMS[key]
	_tip_icon.texture = icon(key)
	_tip_head.text = "%s   $%d" % [itd.name, IT.total(key)]
	var rec := ""
	if not (itd.parts as Array).is_empty():
		var names: PackedStringArray = []
		for pk in itd.parts:
			names.append(str(IT.ITEMS[pk].name))
		rec = " + ".join(names) + "  +  $%d" % int(itd.fee)
	_tip_sub.text = rec if rec != "" else ("PART" if not itd.has("stack") else "x%d A STACK" % int(itd.stack))
	_tip_chips.text = "   ".join(PackedStringArray(IT.chips(key)))
	var body := ""
	if itd.has("active"):
		body = "ACTIVE %s (%d s): %s" % [itd.active.name, int(itd.active.cd), itd.active.tip]
	if extra != "":
		body += ("\n" if body != "" else "") + extra
	_tip_body.text = body
	_tip_body.visible = body != ""


func _shop_tick(mine: Dictionary, me) -> void:
	var w: int = int(mine.get("w", 0))
	var home: bool = int(mine.get("home", 0)) == 1
	_shop_wal.text = "$%d%s" % [w, "" if home else "   ·   HOME ONLY"]
	_shop_foot.text = ("[D-PAD] PICK   ·   [R3] SELL   ·   [L3] CLOSE" if _pad_shop >= IT.ORDER.size() else "[D-PAD] PICK   ·   [R3] BUY   ·   [D-PAD ▼] YOUR SLOTS   ·   [L3] CLOSE") if _Controls.using_pad else "[LMB] BUY   ·   [RMB] ON YOUR SLOT: SELL   ·   [Esc] / [P] CLOSE"
	var kd := _kid(me.peer_id)
	var items: Array = kd.get("it", [])
	var owned := {}
	for ii in items:
		if int(ii) > 0:
			owned[IT.ORDER[int(ii) - 1]] = int(owned.get(IT.ORDER[int(ii) - 1], 0)) + 1
	var fake := {"items": []}
	for ii in items:
		fake.items.append({} if int(ii) <= 0 else {"k": IT.ORDER[int(ii) - 1], "n": 1, "cd": 0.0})
	while fake.items.size() < IT.SLOTS:
		fake.items.append({})
	for c in _shop_cells:
		var key: String = c.key
		var pr: int = int(IT.price(fake, key)[0])
		var tex := icon(key)
		(c.icon as TextureRect).texture = tex
		c.name.text = "" if tex != null else str(IT.ITEMS[key].name)
		c.price.text = "$%d" % pr
		c.price.add_theme_color_override("font_color", MONEY_GREEN if w >= pr and home else Color(1, 0.4, 0.35))
		c.owned.text = "✓" if owned.has(key) else ""
		var itd: Dictionary = IT.ITEMS[key]
		var hl: bool = _Controls.using_pad and _pad_shop < IT.ORDER.size() and IT.ORDER[_pad_shop] == key
		(c.panel as Panel).add_theme_stylebox_override("panel", _sb((itd.c as Color).darkened(0.7), GOLD if hl else ((itd.c as Color) if w >= pr and home else Color(1, 1, 1, 0.12)), 4 if hl else 2, 10, 0, 0))


# ------------------------------------------------------------------ the kill feed

func feed(kind: String, an: String, ah: int, bn: String, bh: int, team: int) -> void:
	if _feed_box == null:
		return
	var row := _panel(_feed_box, Color(0.06, 0.05, 0.1, 0.8), (m.TEAM_COLORS[clampi(team, 0, 1)] as Color).lightened(0.1), 2, 10, 8, 2)
	row.size_flags_horizontal = Control.SIZE_SHRINK_END
	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 6)
	row.add_child(h)
	_feed_kid(h, an, ah, team)
	var ic := _lbl(h, 13, GOLD, true, 4)
	ic.text = {"ko": "KO", "tower": "TOWER", "wall": "WALL", "alarm": "LUNCH!", "truck": "ICE CREAM!"}.get(kind, kind.to_upper())
	if kind == "ko":
		_feed_kid(h, bn, bh, 1 - team)
	_feed.append([row, Time.get_ticks_msec()])
	while _feed.size() > 5:
		(_feed.pop_front()[0] as Control).queue_free()


func _feed_kid(h: HBoxContainer, nm: String, hi: int, team: int) -> void:
	if nm == "":
		var tl := _lbl(h, 13, (m.TEAM_COLORS[clampi(team, 0, 1)] as Color).lightened(0.4), true, 4)
		tl.text = m.TEAM_NAMES[clampi(team, 0, 1)]
		return
	var c: Color = H.HEROES[hi].c if hi >= 0 else Color(0.6, 0.6, 0.6)
	var dot := _box(h, Vector2(20, 20), c, (m.TEAM_COLORS[clampi(team, 0, 1)] as Color), 2, 10)
	dot.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var l := _lbl(h, 13, Color.WHITE, true, 4)
	l.text = nm.replace("Bot ", "").left(12)


func _feed_tick() -> void:
	var now := Time.get_ticks_msec()
	for i in range(_feed.size() - 1, -1, -1):
		var age := (now - int(_feed[i][1])) / 1000.0
		var c: Control = _feed[i][0]
		if age > 8.0:
			c.queue_free()
			_feed.remove_at(i)
		else:
			c.modulate.a = clampf(8.0 - age, 0.0, 1.0)


# ------------------------------------------------------------------ world effects: shots, ground rings, coins

const SHOT_COL := {"pebble": Color(0.6, 0.55, 0.5), "cotton": Color(1, 1, 1), "bubble": Color(0.7, 0.9, 1.0, 0.6), "ball": Color(0.8, 1.0, 0.3),
	"pea": Color(0.4, 0.85, 0.3), "rock": Color(0.5, 0.45, 0.4), "juice": Color(1.0, 0.7, 0.25), "bottle": Color(0.3, 0.8, 0.45),
	"zap": Color(0.6, 0.9, 1.0), "dart": Color(0.95, 0.3, 0.25), "water": Color(0.35, 0.65, 1.0), "brick": Color(0.85, 0.4, 0.3),
	"glue": Color(0.95, 0.95, 0.7), "block": Color(0.98, 0.78, 0.2)}
const ZONE_COL := {"juice": Color(1.0, 0.7, 0.25, 0.35), "marbles": Color(0.7, 0.75, 0.9, 0.4), "glue": Color(0.95, 0.95, 0.75, 0.45),
	"suds": Color(0.95, 0.97, 1.0, 0.45), "volcano": Color(0.9, 0.35, 0.15, 0.45), "warn": Color(1.0, 0.4, 0.2, 0.3), "heal": Color(0.5, 1.0, 0.6, 0.25),
	"bubble": Color(0.7, 0.9, 1.0, 0.35), "taunt": Color(1.0, 0.35, 0.2, 0.4), "timeout": Color(1.0, 0.85, 0.3, 0.45)}


## (2026-12-05 perf pass: shots and zones are many a second in a 6 v 6; a new material + mesh each was a GPU
## resource per shot. Both are shared now: nothing changes a shot's or a zone's material after it's made.)
var _mats := {}
var _spheres := {}


func _mat(c: Color) -> StandardMaterial3D:
	var k := c.to_html()
	if _mats.has(k):
		return _mats[k]
	var mt := StandardMaterial3D.new()
	mt.albedo_color = c
	mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	if c.a < 1.0:
		mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mt.cull_mode = BaseMaterial3D.CULL_DISABLED
	_mats[k] = mt
	return mt


func _sphere(r: float, seg: int, rings: int) -> SphereMesh:
	var k := "%.3f|%d|%d" % [r, seg, rings]
	if not _spheres.has(k):
		var sm := SphereMesh.new()
		sm.radius = r
		sm.height = r * 2.0
		sm.radial_segments = seg
		sm.rings = rings
		_spheres[k] = sm
	return _spheres[k]


func shot(from: Vector3, to: Vector3, dur: float, kind: String) -> void:
	if _fx == null or _shots.size() > 120:
		return
	var mi := MeshInstance3D.new()
	var big := kind in ["rock", "bubble", "bottle", "juice"]
	mi.mesh = _sphere(0.18 if big else 0.09, 8, 4)
	mi.material_override = _mat(SHOT_COL.get(kind, Color.WHITE))
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_fx.add_child(mi)
	mi.global_position = from
	_shots.append({"node": mi, "from": from, "to": to, "t": 0.0, "dur": maxf(0.05, dur), "arc": kind in ["juice", "bottle", "brick"], "kind": kind})
	for sx in shot_sfx(kind, dur):
		m._Audio.at(sx[0], from.lerp(to, float(sx[3])), sx[1], sx[2])


## Sounds of a projectile (every peer draws it, so no extra message): [event, size, pitch, where along 0..1].
## Towers fire (the charge-up comes from the server just before), toys' shots pew, and slow ones whoosh mid-air.
## (Heroes' own launches come from the server: lunch_heroes.gd ATTACK_SFX, with the team readability.)
static func shot_sfx(kind: String, dur: float) -> Array:
	var out: Array = []
	match kind:
		"dart":
			out.append(["lw_tower_dart", 1.1, 1.0, 0.0])
		"water":
			out.append(["lw_tower_water", 1.1, 1.0, 0.0])
		"brick", "glue":
			out.append(["lw_toy_shot", 0.6, 1.0 if kind == "brick" else 0.8, 0.0])
	if dur >= 0.35 and kind not in ["dart", "water", "zap"]:
		out.append(["lw_flight", 0.6, 1.2 if kind in ["pea", "pebble", "cotton"] else 0.9, 0.5])
	return out


func zone(pos: Vector3, r: float, dur: float, kind: String) -> void:
	if _fx == null:
		return
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = 0.04
	cm.radial_segments = 32
	mi.mesh = cm
	mi.material_override = _mat(ZONE_COL.get(kind, Color(1, 1, 1, 0.3)))
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_fx.add_child(mi)
	var ball: bool = kind in ["bubble", "timeout"]
	mi.global_position = Vector3(pos.x, 0.06 if not ball else pos.y + 0.8, pos.z)
	if ball:
		var sm := SphereMesh.new()
		sm.radius = r
		sm.height = r * 2.0
		mi.mesh = sm
	_zones.append({"node": mi, "until": Time.get_ticks_msec() / 1000.0 + dur})


## A hit event from the server (lunch_wars.gd hit_fx): the feedback is lunch_feel.gd's.
func hit(kind: int, id: int, at: Vector3, amount: int, flags: int, by_pid: int, victim: int) -> void:
	if feel != null:
		feel.hit(kind, id, at, amount, flags, by_pid, victim)


func cast_fx(pid: int, slot: int, at: Vector3, c: Color) -> void:
	if feel != null:
		feel.cast_ring(pid, slot, at, c)


func line(from: Vector3, to: Vector3, width: float, dur: float, kind: String) -> void:
	if feel != null:
		feel.line(from, to, width, dur, kind)


func callout(word: String, an: String, ah: int, bn: String, bh: int, team: int, killer: int, victim: int) -> void:
	if feel != null:
		feel.callout(word, an, ah, bn, bh, team, killer, victim)


## Gold you got: +$N rising off where it came from. The last hit on a toy (you broke it) is bigger with a coin
## sound (League / Dota's last-hit pop).
func coin(at: Vector3, amount: int, last_hit := false) -> void:
	if _fx == null or _coins.size() > 30:
		return
	if last_hit:
		m._Audio.at("slot_coins", at, 0.6, 1.25)
	var l := Label3D.new()
	l.text = "+$%d" % amount
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.no_depth_test = true
	l.fixed_size = true
	l.pixel_size = 0.0014 if last_hit else 0.001
	l.font_size = 28
	l.outline_size = 8
	l.modulate = GOLD
	l.outline_modulate = Color(0.25, 0.15, 0.0)
	_fx.add_child(l)
	l.global_position = at + Vector3.UP * 1.2
	_coins.append({"label": l, "t": 0.0})


func _fx_tick(dt: float) -> void:
	for i in range(_shots.size() - 1, -1, -1):
		var s: Dictionary = _shots[i]
		s.t = float(s.t) + dt
		var f := clampf(float(s.t) / float(s.dur), 0.0, 1.0)
		var p: Vector3 = (s.from as Vector3).lerp(s.to, f)
		if s.arc:
			p.y += sin(f * PI) * 1.2
		if is_instance_valid(s.node):
			(s.node as Node3D).global_position = p
			if feel != null and s.kind != "brick":   # (a short trail: thrown things read as shots, not dots)
				feel.trail(p, SHOT_COL.get(s.kind, Color.WHITE), 1.6 if s.kind in ["rock", "bottle", "bubble", "juice"] else 1.0)
		if f >= 1.0:
			if is_instance_valid(s.node):
				(s.node as Node).queue_free()
			_shots.remove_at(i)
	var now := Time.get_ticks_msec() / 1000.0
	for i in range(_zones.size() - 1, -1, -1):
		if now >= float(_zones[i].until):
			if is_instance_valid(_zones[i].node):
				(_zones[i].node as Node).queue_free()
			_zones.remove_at(i)
	for i in range(_coins.size() - 1, -1, -1):
		var c: Dictionary = _coins[i]
		c.t = float(c.t) + dt
		var l: Label3D = c.label
		if is_instance_valid(l):
			l.global_position += Vector3.UP * dt * 0.9
			l.modulate.a = clampf(1.6 - float(c.t), 0.0, 1.0)
		if float(c.t) > 1.6:
			if is_instance_valid(l):
				l.queue_free()
			_coins.remove_at(i)


# ------------------------------------------------------------------ world labels: no clutter behind the HUD

const TAG_NEAR := 14.0
const RECT_PAD := 14.0


func _hud_rects() -> Array:
	var out: Array = []
	if _ui == null or not _ui.visible:
		return out
	for c in [_grp, _shop, _tip, _prompt_box, _map_panel, _pick_card, _nap]:
		if c != null and (c as Control).is_visible_in_tree():
			out.append((c as Control).get_global_rect().grow_individual(RECT_PAD, RECT_PAD + 18.0, RECT_PAD, RECT_PAD))
	if _mates != null and _mates.is_visible_in_tree():
		for mc in _mates.get_children():
			if (mc as Control).visible:
				out.append((mc as Control).get_global_rect().grow(RECT_PAD))
	var vw: float = _ui.get_viewport_rect().size.x
	out.append(Rect2(vw * 0.5 - 345.0, 0.0, 690.0, 130.0))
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
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var tag = p.get("_label")
		if tag == null or not (tag as Label3D).visible:
			continue
		if not p.visible or (playing and Vector2(p.global_position.x - from.x, p.global_position.z - from.z).length() > TAG_NEAR) or covered(cam, tag.global_position):
			tag.visible = false
	for pid in _bars:
		var root: Node3D = _bars[pid].root
		var p = game.players_by_peer.get(pid)
		root.visible = p != null and is_instance_valid(p) and p.visible and not covered(cam, root.global_position)
	_lbl_t -= dt
	if _lbl_t > 0.0:
		return
	_lbl_t = 0.1
	_rects = _hud_rects()
	for eid in _tbars:
		var tr: Node3D = _tbars[eid].root
		tr.visible = not covered(cam, tr.global_position)
	for eid in game.entities:
		var e = game.entities[eid]
		if e == null or not is_instance_valid(e):
			continue
		var st = e.get("_status")
		if st != null and is_instance_valid(st):
			(st as Label3D).visible = not covered(cam, (st as Label3D).global_position)


## (The old stations API: nothing to refresh now, the chests and lockers have LEDs.)
func refresh_stands(_texts: Dictionary) -> void:
	pass


## A team's colour (2 = the neutral camps: gold).
func _tcol(team: int) -> Color:
	return m.TEAM_COLORS[team] if team == 0 or team == 1 else Color(1.0, 0.8, 0.25)
