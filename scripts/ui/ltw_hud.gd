extends CanvasLayer
## The on-screen UI both Line Tower Wars modes share (solo `ltw`, Team `tltw`). The layout follows the
## classic tower-wars console, drawn in SmuckoDome's cartoon look (ink panels, chunky outlines):
##   top:          lives / flamingo bars | the clock medallion | gold, income, pests, status
##   top left:     [Tab] Help and [B] Board keys (pad: Back / L3), then the last few sends (small)
##   top right:    NEXT INCOME countdown, then the scoreboard (every player in their colour; B or L-stick click folds it)
##   bottom:       minimap | the selected thing (portrait, stats, level pips, a bar) | 6x2 command card
##                 (top row: build, bottom row: send); tooltips pop up over whatever the cursor points at
##
## Client only, built in code, scaled from a 1280x720 layout to the window. The mode keeps every rule:
## it calls show_view(v) ~10x a second with what to show, gives us a minimap source (map_src) and gets
## the player's picks back through the signals; it sends them to the server itself (its own RPC).
##
## RTS controls (the mode sets cursor_mode = true: hud.gd frees the mouse, the camera rig stops orbiting):
##   mouse        points. Hover a tower, pest, card button or the minimap: a tooltip (hover_src / map_hover_src)
##   card / 1-=   a build button picks a tower: its ghost follows the cursor (ghost_src draws it, green/red);
##                LMB places it (Shift+LMB keeps placing), RMB / Esc cancels. Other buttons do their thing.
##   LMB          on the world: select what's there (pick), on the minimap: look there. Drag: a WC3
##                selection box (pick_box); double-click / Ctrl+click: every tower like it (pick_all)
##   RMB / Esc    cancel placing / deselect (unpick)
##   camera       wheel zoom, middle-drag turns and tilts, the screen edges pan, F1 back to your kid
##   controller   right stick moves a cursor (against a screen edge: pans), {grab} (RT) clicks, {slap} (RB)
##                cancels; D-pad < > walks the card and {use} presses it; D-pad up/down zooms; R-stick click
##                back to your kid; LB the send tiers
## Nothing here reads or writes the network.
##
## View dictionary (every key optional):
##   lives:   [{"text", "v" 0..1, "c" Color}]  one or two bars left of the clock
##   clock:   seconds left (-1 hides), clock_sub: small line under the medallion
##   res:     [[glyph, text, Color]]  gold / income / pests ...; status: [text, Color]
##   next:    seconds to the next income (-1 hides)
##   board:   {"title", "cols": [..], "rows": [{"name", "c", "v": [..], "out", "me", "head"}]}
##   feed:    [[text, Color]]
##   port:    {"icon" id | "glyph", "c", "title", "sub", "stats": [[k, v]], "pips": [n, lv], "bar": [v, text, Color]}
##   card:    {"title", "items": [12 x null | {"a", "icon" | "glyph", "c", "name", "cost", "state" (0 ok,
##            1 can't afford, 2 locked, 3 not now), "note", "sel", "tip": [lines], "why", "confirm",
##            "stock" (WC3 send stock in the corner, -1 hides), "cd" (0..1 refill progress: a dark sweep)}]}
##   prompt:  text (already filled with key names)
## Tooltip dictionary (hover_src, map_hover_src): {"title", "cost", "lines": [..], "why", "c"}.

signal command(action: int)      # a card slot that isn't a build: do it now
signal cursor(action: int)       # the controller's card cursor moved (-1 = none): the portrait can show it
signal place(action: int, at: Vector3)   # LMB with a tower ghost up: build it there (the mode checks the cell)
signal pick(at: Vector3)         # LMB on the world (not placing): select what's there, or nothing
signal unpick()                  # RMB / Esc with nothing to cancel: deselect
signal pick_box(rect: Rect2)     # LMB dragged over the world (WC3 drag box): select your towers inside this screen rect
signal pick_all(at: Vector3)     # double-click / Ctrl+LMB on a tower (WC3): every one like it in your yard

const UI = preload("res://scripts/ui/theme.gd")
const Controls = preload("res://scripts/controls.gd")
const Audio = preload("res://scripts/audio.gd")

const REF := Vector2(1280, 720)
const INK := Color("2b2340")
const PANEL := Color(0.13, 0.11, 0.2, 0.9)
const EDGE := Color("5b4b80")
const CREAM := Color("fff6e0")
const GOLD := Color("ffd23f")
const GREEN := Color("7ee081")
const RED := Color("ff6b6b")
const MUTED := Color("a99fc0")
const CELL := 54.0
const CARD_COLS := 6
const CON_H := 170.0             # bottom console height
const MID_W := 500.0             # the middle (selected thing) panel
const KEYS := [KEY_1, KEY_2, KEY_3, KEY_4, KEY_5, KEY_6, KEY_7, KEY_8, KEY_9, KEY_0, KEY_MINUS, KEY_EQUAL]
const KP := [KEY_KP_1, KEY_KP_2, KEY_KP_3, KEY_KP_4, KEY_KP_5, KEY_KP_6, KEY_KP_7, KEY_KP_8, KEY_KP_9, KEY_KP_0]
const KEY_NAMES := ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "="]
## Warcraft 3 grid hotkeys (Controls.ltw_grid): the 12 slots on a 4x3 card.
const GRID_KEYS := [KEY_Q, KEY_W, KEY_E, KEY_R, KEY_A, KEY_S, KEY_D, KEY_F, KEY_Z, KEY_X, KEY_C, KEY_V]
const GRID_NAMES := ["Q", "W", "E", "R", "A", "S", "D", "F", "Z", "X", "C", "V"]
const GRID_COLS := 4
## Card actions (the modes understand these): build kit k (starts placing), upgrade / sell the selected
## tower, deselect, send pest k, HOA buy k (Team LTW), open / close a sub-card (PAGE + n).
const A_BUILD := 16
const A_UPGRADE := 32
const A_SELL := 33
const A_SEND := 48
const A_HOA := 64
const A_DESELECT := 34
const A_ALL := 36                # select every tower like the selected one (WC3 double-click; the pad's way in)
const A_PAGE := 80
const A_TIER := 112              # a send-tier tab (A_TIER + tier): the mode switches the bottom row
const EDGE_PX := 10.0            # edge pan: the cursor this close to the window edge

var game = null                  # set by the mode
var map_src: Callable            # -> {"bounds": Rect2, "rects": [[Rect2, fill, border]], "dots": [[Vector2, Color, r]], "me": Vector2}
var ghost_src: Callable          # (action, ground point) -> {"ok": bool, "why": String}; draws the ghost. action -1 hides it
var hover_src: Callable          # (ground point, ray origin, ray dir) -> tooltip dict ({} = nothing there)
var map_hover_src: Callable      # (world xz) -> tooltip dict for the minimap
var cursor_on := false           # the mode is a cursor mode (set by the mode)
var placing := -1                # the build action whose ghost follows the cursor (-1 = none)
var home_pan := Vector3.ZERO     # where the camera rests relative to your kid (F1 goes back here)
var selected := false            # the mode has something selected (RMB / Esc deselects before anything else)
var icons := {}                  # id -> Texture2D (rendered once at startup)

var _root: Control
var _v := {}
var _on := false
var _board_open := true
var _focus := -1                 # card slot the tooltip talks about
var _focus_t := 0.0
var _armed := -1                 # a "press twice" slot (sell) waiting for its second press
var _armed_t := 0.0
var _pad_cur := -1
var _card_title := ""
var _map_t := 0.0
var _hidden_hud: Array = []

# widgets
var _lives_box: HBoxContainer
var _lives: Array = []           # [[bg Panel, fill Panel, Label]]
var _clock: Label
var _clock_sub: Label
var _res_box: HBoxContainer
var _res: Array = []             # [[Glyph, Label]]
var _status: Label
var _status_panel: PanelContainer
var _next_lbl: Label
var _next_panel: PanelContainer
var _board: PanelContainer
var _board_head: Array = []      # [title Label, col Labels..., key Label]
var _board_rows: Array = []      # [[HBox, swatch, name, v0, v1]]
var _feed: VBoxContainer
var _help_keys: Array = []
var _map: Control
var _port_icon: TextureRect
var _port_glyph: Control
var _port_frame: PanelContainer
var _port_title: Label
var _port_sub: Label
var _port_stats: GridContainer
var _port_pips: HBoxContainer
var _port_bar: Control
var _port_bar_fill: Panel
var _port_bar_lbl: Label
var _card_head: Label
var _card_foot: Label
var _cells: Array = []           # [{"p": Panel, "icon", "glyph", "key", "cost", "note", "ring"}]
var _tip: PanelContainer
var _tip_title: Label
var _tip_cost: Label
var _tip_body: Label
var _tip_why: Label
var _prompt_box: Control
var _prompt: Label
var _prompt_row: HBoxContainer
var _flash: Label
var _flash_t := 0.0
var _s := 1.0                    # root scale (window px per layout px)
var _pan := Vector3.ZERO
var _pan_set := false
var _mouse := Vector2(-1, -1)    # last mouse position (viewport px), -1 until it moves
var _vc := Vector2.ZERO          # controller cursor (viewport px)
var _vcur: Control               # ...drawn here
var _drag := false               # middle-drag turning the camera
var _ghost := {}                 # last ghost_src answer
var _hover_tip := {}             # tooltip for what's under the cursor (world / minimap)
var _hover_cell := -1            # card slot under the cursor
var _ui_rects: Array = []        # Controls that swallow clicks (the console panels, top bar, board)
var _card_panel: Control
var _card_grid: GridContainer
var _card_tab: Control
var _grid_on := false            # the card is laid out 4x3 for grid hotkeys
var _stolen: Array = []          # grid hotkeys: [action, event] key bindings lifted off while the card owns QWER...
var _tiers: Array = []           # send-tier tabs in the card's header: [{"p": Panel, "l": Label}]
var _hover_tier := -1            # tier tab under the cursor
var _box_from := Vector2(-1, -1) # LMB went down on the world here (a drag box may follow)
var _box: Panel                  # the drag box
const BOX_MIN := 8.0             # px the mouse must move before a click becomes a drag box


# ------------------------------------------------------------------ small builders

static func sb(bg: Color, border := EDGE, bw := 2, r := 12, ph := 8.0, pv := 6.0, shadow := 0) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.set_corner_radius_all(r)
	s.set_border_width_all(bw)
	s.border_color = border
	s.content_margin_left = ph
	s.content_margin_right = ph
	s.content_margin_top = pv
	s.content_margin_bottom = pv
	if shadow > 0:
		s.shadow_color = Color(0.05, 0.03, 0.1, 0.75)
		s.shadow_offset = Vector2(0, shadow)
	s.anti_aliasing = true
	return s


func _lbl(parent: Node, size: int, c := CREAM, bold := false, outline := 5) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", c)
	if outline > 0:
		l.add_theme_constant_override("outline_size", outline)
		l.add_theme_color_override("font_outline_color", Color(0.06, 0.04, 0.12, 0.95))
	if bold:
		l.add_theme_font_override("font", UI.bold())
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _panel(parent: Node, style: StyleBox) -> PanelContainer:
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel", style)
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(p)
	return p


func _at(c: Control, al: float, at: float, ar: float, ab: float, ol: float, ot: float, orr: float, ob: float) -> void:
	c.anchor_left = al
	c.anchor_top = at
	c.anchor_right = ar
	c.anchor_bottom = ab
	c.offset_left = ol
	c.offset_top = ot
	c.offset_right = orr
	c.offset_bottom = ob


func _keycap(parent: Node, text: String, size := 13) -> Label:
	var cap := _panel(parent, sb(CREAM, INK, 2, 6, 5, 0))
	cap.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var l := _lbl(cap, size, INK, true, 0)
	l.text = text
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	return l


# ------------------------------------------------------------------ build

func _ready() -> void:
	layer = 2
	_root = Control.new()
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.visible = false
	add_child(_root)
	_build_top()
	_build_right()
	_build_console()
	_ui_rects.append_array([_lives_box, _res_box.get_parent(), _board, _next_panel])
	_vcur = VCursor.new()
	_root.add_child(_vcur)
	_root.move_child(_tip, -1)
	_root.move_child(_flash, -1)
	_root.move_child(_vcur, -1)
	_fit()
	_vc = get_viewport().get_visible_rect().size * 0.5
	_box = Panel.new()
	_box.add_theme_stylebox_override("panel", sb(Color(0.4, 1.0, 0.45, 0.12), Color(0.45, 1.0, 0.5), 2, 0, 0, 0))
	_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_box.visible = false
	add_child(_box)


func _build_top() -> void:
	# Left of the clock: the lives / flamingo bars.
	_lives_box = HBoxContainer.new()
	_lives_box.add_theme_constant_override("separation", 8)
	_lives_box.alignment = BoxContainer.ALIGNMENT_END
	_lives_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_at(_lives_box, 0.5, 0, 0.5, 0, -420, 10, -50, 44)
	_root.add_child(_lives_box)
	for i in 2:
		var bg := Panel.new()
		bg.custom_minimum_size = Vector2(176, 30)
		bg.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		bg.add_theme_stylebox_override("panel", sb(PANEL, EDGE, 2, 10, 0, 0, 3))
		bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_lives_box.add_child(bg)
		var fill := Panel.new()
		fill.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_at(fill, 0, 0, 1, 1, 3, 3, -3, -3)
		bg.add_child(fill)
		var l := _lbl(bg, 15, Color.WHITE, true, 5)
		l.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		_lives.append([bg, fill, l])
	# The clock medallion.
	var med := Panel.new()
	med.add_theme_stylebox_override("panel", sb(Color("3d2f5e"), GOLD, 3, 40, 0, 0, 4))
	med.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_at(med, 0.5, 0, 0.5, 0, -46, 4, 46, 52)
	_root.add_child(med)
	_clock = _lbl(med, 24, CREAM, true, 6)
	_clock.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_clock.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_clock.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_clock_sub = _lbl(_root, 14, Color(1, 0.93, 0.75), true, 5)
	_at(_clock_sub, 0.5, 0, 0.5, 0, -120, 54, 120, 74)
	_clock_sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	# Right of the clock: resources, then the status pill.
	var rp := _panel(_root, sb(PANEL, EDGE, 2, 12, 10, 3, 3))
	_at(rp, 0.5, 0, 0.5, 0, 52, 10, 52, 44)
	_res_box = HBoxContainer.new()
	_res_box.add_theme_constant_override("separation", 14)
	_res_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	rp.add_child(_res_box)
	for i in 3:
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 5)
		h.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_res_box.add_child(h)
		var g := Glyph.new()
		g.custom_minimum_size = Vector2(20, 20)
		g.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		h.add_child(g)
		var l := _lbl(h, 18, CREAM, true, 4)
		l.custom_minimum_size.x = 44
		_res.append([g, l, h])
	_status_panel = _panel(_res_box, sb(Color("3bb273"), INK, 2, 9, 8, 0))
	_status_panel.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_status = _lbl(_status_panel, 14, Color.WHITE, true, 4)
	# Top left: help keys and the send feed.
	var hk := HBoxContainer.new()
	hk.add_theme_constant_override("separation", 6)
	hk.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_at(hk, 0, 0, 0, 0, 10, 10, 260, 38)
	_root.add_child(hk)
	for pair in [["scores", "Help"], ["", "Board"]]:
		var p := _panel(hk, sb(PANEL, EDGE, 2, 9, 6, 2, 2))
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 5)
		p.add_child(h)
		var cap := _keycap(h, "B" if pair[0] == "" else "Tab", 12)
		_lbl(h, 14, CREAM, true, 4).text = pair[1]
		_help_keys.append([cap, pair[0]])
	_feed = VBoxContainer.new()
	_feed.add_theme_constant_override("separation", 0)
	_feed.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_at(_feed, 0, 0, 0, 0, 12, 44, 460, 140)
	_root.add_child(_feed)
	for k in 4:
		_lbl(_feed, 14, Color.WHITE, false, 5)


func _build_right() -> void:
	_next_panel = _panel(_root, sb(PANEL, GOLD.darkened(0.25), 2, 10, 10, 2, 3))
	_at(_next_panel, 1, 0, 1, 0, -282, 54, -10, 82)
	var nh := HBoxContainer.new()
	nh.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_next_panel.add_child(nh)
	var nl := _lbl(nh, 15, Color(1, 0.92, 0.7), true, 4)
	nl.text = "Next income"
	nl.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_next_lbl = _lbl(nh, 16, GOLD, true, 4)
	_board = _panel(_root, sb(PANEL, EDGE, 2, 12, 8, 6, 3))
	_at(_board, 1, 0, 1, 0, -282, 88, -10, 88)
	var bv := VBoxContainer.new()
	bv.add_theme_constant_override("separation", 1)
	bv.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_board.add_child(bv)
	var hh := HBoxContainer.new()
	hh.add_theme_constant_override("separation", 4)
	bv.add_child(hh)
	var bt := _lbl(hh, 14, GOLD, true, 4)
	bt.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_board_head = [bt]
	for i in 2:
		var cl := _lbl(hh, 13, MUTED, true, 3)
		cl.custom_minimum_size.x = 50
		cl.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		_board_head.append(cl)
	for k in 18:   # (Team LTW: 2 team rows + 8 yards a side)
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 4)
		row.mouse_filter = Control.MOUSE_FILTER_IGNORE
		bv.add_child(row)
		var sw := Panel.new()
		sw.custom_minimum_size = Vector2(10, 10)
		sw.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		sw.mouse_filter = Control.MOUSE_FILTER_IGNORE
		row.add_child(sw)
		var nm := _lbl(row, 14, CREAM, false, 4)
		nm.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		nm.clip_text = true
		var v0 := _lbl(row, 14, CREAM, true, 4)
		v0.custom_minimum_size.x = 50
		v0.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		var v1 := _lbl(row, 14, CREAM, true, 4)
		v1.custom_minimum_size.x = 50
		v1.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		_board_rows.append([row, sw, nm, v0, v1])


func _build_console() -> void:
	var h := CON_H
	# Minimap (left).
	var mp := _panel(_root, sb(PANEL, EDGE, 3, 14, 8, 8, 4))
	_at(mp, 0, 1, 0, 1, 10, -h - 10, 300, -10)
	_map = MiniMap.new()
	_map.hud = self
	mp.add_child(_map)
	_ui_rects.append(mp)
	# Command card (right): a header tab, the 6x2 grid (top row build, bottom row send), or with grid
	# hotkeys on (Settings > Controls) the Warcraft 3 4x3 card on QWER / ASDF / ZXCV (same slots, read
	# left to right, top to bottom). _layout_card() sizes it.
	var cp := _panel(_root, sb(PANEL, EDGE, 3, 14, 10, 8, 4))
	_ui_rects.append(cp)
	_card_panel = cp
	var cv := VBoxContainer.new()
	cv.add_theme_constant_override("separation", 4)
	cv.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cp.add_child(cv)
	var grid := GridContainer.new()
	grid.columns = CARD_COLS
	grid.add_theme_constant_override("h_separation", 5)
	grid.add_theme_constant_override("v_separation", 5)
	grid.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cv.add_child(grid)
	_card_grid = grid
	for i in 12:
		_cells.append(_make_cell(grid, i))
	var tab := _panel(_root, sb(Color("3d2f5e"), EDGE, 2, 8, 10, 1))
	_ui_rects.append(tab)
	_card_tab = tab
	var th := HBoxContainer.new()
	th.mouse_filter = Control.MOUSE_FILTER_IGNORE
	tab.add_child(th)
	_card_head = _lbl(th, 13, GOLD, true, 4)
	_card_head.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_card_head.clip_text = true
	_card_head.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_card_head.custom_minimum_size.x = 60
	# WC3 LTW (Reforged) send tiers: small tabs that switch the bottom row (` or LB cycles them).
	var tb := HBoxContainer.new()
	tb.add_theme_constant_override("separation", 4)
	tb.mouse_filter = Control.MOUSE_FILTER_IGNORE
	th.add_child(tb)
	for j in 4:
		var tp := Panel.new()
		tp.custom_minimum_size = Vector2(28, 18)
		tp.mouse_filter = Control.MOUSE_FILTER_IGNORE
		tp.visible = false
		tb.add_child(tp)
		var tl := _lbl(tp, 12, CREAM, true, 3)
		tl.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		tl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		tl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		_tiers.append({"p": tp, "l": tl})
	_card_foot = _lbl(th, 11, MUTED, false, 3)
	_card_foot.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_layout_card()
	# Selected thing (middle): portrait, name, pips, stats, a bar.
	var sp := _panel(_root, sb(PANEL, EDGE, 3, 14, 12, 10, 4))
	_at(sp, 0.5, 1, 0.5, 1, -MID_W * 0.5, -h - 10, MID_W * 0.5, -10)
	_ui_rects.append(sp)
	var sh := HBoxContainer.new()
	sh.add_theme_constant_override("separation", 14)
	sh.mouse_filter = Control.MOUSE_FILTER_IGNORE
	sp.add_child(sh)
	_port_frame = _panel(sh, sb(Color("3d2f5e"), GOLD.darkened(0.2), 3, 14, 4, 4))
	_port_frame.custom_minimum_size = Vector2(124, 124)
	_port_frame.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var pc := Control.new()
	pc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_port_frame.add_child(pc)
	_port_icon = TextureRect.new()
	_port_icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_port_icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_port_icon.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_port_icon.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pc.add_child(_port_icon)
	_port_glyph = Glyph.new()
	_port_glyph.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	pc.add_child(_port_glyph)
	var iv := VBoxContainer.new()
	iv.add_theme_constant_override("separation", 2)
	iv.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	iv.mouse_filter = Control.MOUSE_FILTER_IGNORE
	sh.add_child(iv)
	var tr := HBoxContainer.new()
	tr.add_theme_constant_override("separation", 10)
	iv.add_child(tr)
	_port_title = _lbl(tr, 20, GOLD, true, 5)
	_port_pips = HBoxContainer.new()
	_port_pips.add_theme_constant_override("separation", 3)
	_port_pips.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	tr.add_child(_port_pips)
	for k in 6:
		var pip := _panel(_port_pips, sb(Color("3d2f5e"), EDGE, 2, 5, 4, 0))
		var pl := _lbl(pip, 12, MUTED, true, 0)
		pl.text = str(k + 1)
	_port_sub = _lbl(iv, 14, Color(0.85, 0.82, 0.95), false, 4)
	_port_sub.clip_text = true
	_port_sub.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_port_stats = GridContainer.new()
	_port_stats.columns = 4
	_port_stats.add_theme_constant_override("h_separation", 10)
	_port_stats.add_theme_constant_override("v_separation", 0)
	_port_stats.mouse_filter = Control.MOUSE_FILTER_IGNORE
	iv.add_child(_port_stats)
	for k in 8:
		var kl := _lbl(_port_stats, 14, MUTED, false, 3)
		kl.custom_minimum_size.x = 64
		var vl := _lbl(_port_stats, 15, CREAM, true, 4)
		vl.custom_minimum_size.x = 96
	var spacer := Control.new()
	spacer.size_flags_vertical = Control.SIZE_EXPAND_FILL
	spacer.mouse_filter = Control.MOUSE_FILTER_IGNORE
	iv.add_child(spacer)
	_port_bar = Panel.new()
	_port_bar.custom_minimum_size = Vector2(0, 20)
	_port_bar.add_theme_stylebox_override("panel", sb(Color(0, 0, 0, 0.45), EDGE, 2, 8, 0, 0))
	_port_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	iv.add_child(_port_bar)
	_port_bar_fill = Panel.new()
	_port_bar_fill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_at(_port_bar_fill, 0, 0, 0.5, 1, 2, 2, -2, -2)
	_port_bar.add_child(_port_bar_fill)
	_port_bar_lbl = _lbl(_port_bar, 13, Color.WHITE, true, 4)
	_port_bar_lbl.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_port_bar_lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_port_bar_lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	# Tooltip: above the card for card buttons, next to the cursor for things in the world / the minimap.
	_tip = _panel(_root, sb(Color(0.1, 0.08, 0.17, 0.95), GOLD.darkened(0.3), 2, 12, 12, 8, 4))
	_at(_tip, 0, 0, 0, 0, 0, 0, 0, 0)
	var tv := VBoxContainer.new()
	tv.add_theme_constant_override("separation", 2)
	tv.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_tip.add_child(tv)
	_tip_title = _lbl(tv, 17, GOLD, true, 4)
	_tip_cost = _lbl(tv, 14, Color(1, 0.9, 0.55), true, 3)
	_tip_body = _lbl(tv, 14, CREAM, false, 3)
	_tip_body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_tip_body.custom_minimum_size.x = 260
	_tip_why = _lbl(tv, 14, RED, true, 3)
	_tip.visible = false
	# The prompt pill (what {use} does right here).
	var pr := CenterContainer.new()
	pr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_at(pr, 0.5, 1, 0.5, 1, -MID_W * 0.5, -h - 52, MID_W * 0.5, -h - 16)
	_flash = _lbl(_root, 16, RED, true, 6)   # a short "can't" next to the cursor
	_at(_flash, 0, 0, 0, 0, 0, 0, 0, 0)
	_root.add_child(pr)
	var pp := _panel(pr, sb(Color(0.1, 0.08, 0.17, 0.9), GOLD, 2, 14, 14, 4, 3))
	_prompt = _lbl(pp, 17, Color(1, 0.96, 0.78), true, 0)
	_prompt.visible = false   # holds the text; _prompt_row draws it as key-cap chips (hud.fill_chips)
	_prompt_row = HBoxContainer.new()
	_prompt_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_prompt_row.add_theme_constant_override("separation", 18)
	pp.add_child(_prompt_row)
	_prompt_box = pr


## Size the command card for the hotkey layout: 6x2 on 1-= (default) or the WC3 4x3 on QWER / ASDF / ZXCV.
func _layout_card() -> void:
	_grid_on = Controls.ltw_grid
	var cols := GRID_COLS if _grid_on else CARD_COLS
	var rows := 12 / cols
	var cw := CELL * cols + 5 * (cols - 1) + 20
	var ch := CELL * rows + 5 * (rows - 1) + 16
	_card_grid.columns = cols
	_at(_card_panel, 1, 1, 1, 1, -cw - 10, -ch - 10, -10, -10)
	_at(_card_tab, 1, 1, 1, 1, -cw - 2, -ch - 30, -12, -ch - 8)
	for i in _cells.size():
		(_cells[i].key as Label).text = key_name(i)


## The hotkey of card slot i.
func key_name(i: int) -> String:
	return GRID_NAMES[i] if _grid_on else KEY_NAMES[i]


## Grid hotkeys: while the card is up, the letters belong to it (WASD stops walking your kid, E / Q / R /
## C / V stop doing their usual thing); the bindings come back when it goes away or the option is off.
## (Arrow keys still walk.)
func _steal_keys(want: bool) -> void:
	if want and _stolen.is_empty():
		for action in InputMap.get_actions():
			if str(action).begins_with("ui_"):
				continue
			for ev in InputMap.action_get_events(action):
				if ev is InputEventKey and (GRID_KEYS.has((ev as InputEventKey).physical_keycode) or GRID_KEYS.has((ev as InputEventKey).keycode)):
					InputMap.action_erase_event(action, ev)
					_stolen.append([action, ev])
	elif not want and not _stolen.is_empty():
		for s in _stolen:
			if InputMap.has_action(s[0]) and not InputMap.action_has_event(s[0], s[1]):
				InputMap.action_add_event(s[0], s[1])
		_stolen = []


func _make_cell(parent: Node, i: int) -> Dictionary:
	var p := Panel.new()
	p.custom_minimum_size = Vector2(CELL, CELL)
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(p)
	var icon := TextureRect.new()
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_at(icon, 0, 0, 1, 1, 2, 2, -2, -2)
	icon.mouse_filter = Control.MOUSE_FILTER_IGNORE
	p.add_child(icon)
	var g := Glyph.new()
	_at(g, 0, 0, 1, 1, 5, 5, -5, -5)
	p.add_child(g)
	var key := _lbl(p, 12, INK, true, 0)
	key.add_theme_stylebox_override("normal", sb(CREAM, INK, 1, 5, 4, 0))
	_at(key, 0, 0, 0, 0, -3, -3, 13, 13)
	key.text = key_name(i)
	var cost := _lbl(p, 12, GOLD, true, 3)
	cost.add_theme_stylebox_override("normal", sb(Color(0.08, 0.06, 0.14, 0.85), Color(0, 0, 0, 0), 0, 5, 3, 0))
	_at(cost, 1, 1, 1, 1, -40, -17, 2, 2)
	cost.grow_horizontal = Control.GROW_DIRECTION_BEGIN
	cost.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	# WC3 stock: a cooldown sweep (dark, shrinking from the top) and the stock count in the top-right corner.
	var sweep := Panel.new()
	sweep.mouse_filter = Control.MOUSE_FILTER_IGNORE
	sweep.add_theme_stylebox_override("panel", sb(Color(0, 0, 0, 0.5), Color(0, 0, 0, 0), 0, 8, 0, 0))
	_at(sweep, 0, 0, 1, 0, 2, 2, -2, 0)
	sweep.visible = false
	p.add_child(sweep)
	p.move_child(sweep, 2)   # (under the key and cost labels)
	var stock := _lbl(p, 12, CREAM, true, 4)
	_at(stock, 1, 0, 1, 0, -18, -2, -2, 14)
	stock.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	stock.visible = false
	var note := _lbl(p, 11, Color.WHITE, true, 4)
	note.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	note.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	note.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	var ring := Panel.new()
	ring.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_at(ring, 0, 0, 1, 1, -3, -3, 3, 3)
	ring.add_theme_stylebox_override("panel", sb(Color(0, 0, 0, 0), Color(0.55, 0.95, 1.0), 3, 11, 0, 0))
	ring.mouse_filter = Control.MOUSE_FILTER_IGNORE
	ring.visible = false
	p.add_child(ring)
	return {"p": p, "icon": icon, "glyph": g, "key": key, "cost": cost, "note": note, "ring": ring, "stock": stock, "sweep": sweep}


# ------------------------------------------------------------------ per frame

func _fit() -> void:
	var vs := get_viewport().get_visible_rect().size
	var s := minf(vs.x / REF.x, vs.y / REF.y)
	_s = s
	_root.scale = Vector2(s, s)
	_root.position = Vector2.ZERO
	_root.size = vs / s


func _process(dt: float) -> void:
	_fit()
	var h = game.hud if game != null else null
	var vis: bool = h != null and is_instance_valid(h) and h.visible and not _v.is_empty() and not OS.get_cmdline_user_args().has("--no-hud")
	if vis and (h._vote.visible or h._results.visible or h._intro.visible or h._picker.visible or h._pregame_on):
		vis = false
	if vis != _on:
		_set_on(vis, h)
	if Controls.ltw_grid != _grid_on:
		_layout_card()
	_steal_keys(vis and _grid_on and not h.blocking() and not _v.get("card", {}).get("items", []).is_empty())
	if not vis:
		if placing >= 0:
			cancel_place()
		_vcur.visible = false
		return
	if _prompt.text != h._prompt.text:
		_prompt.text = h._prompt.text
		h.fill_chips(_prompt_row, h._prompt.text, 17)
	_prompt_box.visible = h._prompt.text != ""
	_focus_t -= dt
	_armed_t -= dt
	_flash_t -= dt
	_flash.modulate.a = clampf(_flash_t, 0.0, 1.0)
	if _armed_t <= 0.0:
		_armed = -1
	if cursor_on:
		_cursor_tick(dt, h)
	_tip_tick()
	_fade_labels(dt)
	_map_t -= dt
	if _map_t <= 0.0:
		_map_t = 0.1
		_map.queue_redraw()


var _labels: Array = []          # the world's Label3Ds (yard signs, name tags...), refreshed every second
var _labels_t := 0.0
var _faded := {}                 # Label3D -> true: ones we hid behind a panel


## World labels (a yard's sign, "PESTS FROM ...", a kid's name tag) that sit behind one of our panels
## (the YARDS board, the next-income box, the minimap...) are hidden instead of poking out half-covered
## round its edge. Uses GeometryInstance3D.transparency, so it doesn't fight whoever sets their colour.
func _fade_labels(dt: float) -> void:
	_labels_t -= dt
	if _labels_t <= 0.0 and game != null:
		_labels_t = 1.0
		_labels = game.find_children("*", "Label3D", true, false)
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	for l in _labels:
		if not is_instance_valid(l):
			continue
		var lb: Label3D = l
		var under := false
		if lb.visible and lb.text != "" and not cam.is_position_behind(lb.global_position):
			var sp := cam.unproject_position(lb.global_position)
			for o in [Vector2(-40, 0), Vector2(0, 0), Vector2(40, 0), Vector2(-30, 12), Vector2(30, 12), Vector2(0, -10)]:
				if over_ui(sp + o * _s):
					under = true
					break
		if under and not _faded.has(lb):
			_faded[lb] = true
			lb.transparency = 1.0
		elif not under and _faded.has(lb):
			_faded.erase(lb)
			lb.transparency = 0.0


func _unfade_labels() -> void:
	for lb in _faded:
		if is_instance_valid(lb):
			(lb as Label3D).transparency = 0.0
	_faded = {}


# ------------------------------------------------------------------ the RTS cursor

## Where the cursor is (viewport px): the mouse, or the controller's cursor.
func cursor_pos() -> Vector2:
	if Controls.using_pad:
		return _vc
	if _mouse.x < 0.0:
		return get_viewport().get_mouse_position()
	return _mouse


## The ground point (y = 0) under a screen point, and the ray: [point, origin, dir]. Empty if the ray misses.
func ground_ray(sp: Vector2) -> Array:
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return []
	var o := cam.project_ray_origin(sp)
	var d := cam.project_ray_normal(sp)
	if d.y > -0.02:
		return []
	var t := -o.y / d.y
	return [o + d * t, o, d]


## Is a screen point over one of our panels (so a click there isn't a click on the lawn)?
func over_ui(sp: Vector2) -> bool:
	for c in _ui_rects:
		if c is Control and (c as Control).is_visible_in_tree() and _rect_of(c).has_point(sp):
			return true
	return false


func _rect_of(c: Control) -> Rect2:
	var xf := c.get_global_transform()
	return Rect2(xf.origin, c.size * xf.get_scale())


func _cell_at(sp: Vector2) -> int:
	for i in _cells.size():
		var p: Control = _cells[i].p
		if p.is_visible_in_tree() and _rect_of(p).has_point(sp):
			return i
	return -1


func _tier_at(sp: Vector2) -> int:
	for j in _tiers.size():
		var p: Control = _tiers[j].p
		if p.is_visible_in_tree() and _rect_of(p).grow(2.0).has_point(sp):
			return j
	return -1


## ` / LB: the next send tier that's open (wraps round; locked ones are skipped).
func cycle_tier() -> void:
	var c: Dictionary = _v.get("card", {})
	var tiers: Array = c.get("tiers", [])
	if tiers.is_empty():
		return
	var cur := int(c.get("tier", 0))
	for s in range(1, tiers.size() + 1):
		var j := (cur + s) % tiers.size()
		if int(tiers[j].get("state", 0)) != 2:
			if j != cur:
				Audio.ui("click", 0.6)
				command.emit(A_TIER + j)
			return


## The world point (x, z) under a screen point on the minimap, or null.
func _map_point(sp: Vector2):
	if not _rect_of(_map).has_point(sp) or not map_src.is_valid():
		return null
	var d: Dictionary = map_src.call()
	if d.is_empty():
		return null
	var b: Rect2 = d.bounds
	var sz: Vector2 = _map.size
	var s := minf(sz.x / b.size.x, sz.y / b.size.y)
	var off := (sz - b.size * s) * 0.5 - b.position * s
	var local: Vector2 = (sp - _rect_of(_map).position) / _s
	return (local - off) / s


func _rig():
	return game.rig if game != null and game.get("rig") != null else null


func _me():
	if game == null or not multiplayer.has_multiplayer_peer():
		return null
	var me = game.players_by_peer.get(Net.my_id())
	return me if me != null and is_instance_valid(me) else null


## Per frame in a cursor mode: the controller cursor, the camera (edge pan, F1), the ghost and the hover.
func _cursor_tick(dt: float, h) -> void:
	var vs := get_viewport().get_visible_rect().size
	var focus: bool = get_window().has_focus() and not h.blocking()
	var pad := Controls.using_pad
	if pad and focus:
		var look := Input.get_vector("look_left", "look_right", "look_up", "look_down")
		if look.length() > 0.15:
			_vc += look * 900.0 * dt * clampf(look.length(), 0.3, 1.0)
		_vc = _vc.clamp(Vector2(4, 4), vs - Vector2(4, 4))
		if Input.is_action_just_pressed("grab"):
			_click(_vc, false)
		if Input.is_action_just_pressed("slap"):
			_cancel()
	_vcur.visible = pad
	_vcur.position = _vc / _s
	var rig = _rig()
	if rig != null:
		if not _pan_set:
			_pan_set = true
			_pan = home_pan
		# Edge pan (mouse only, and only once the mouse has really been in the window).
		var sp := cursor_pos()
		var e := Vector2.ZERO
		var w := get_window()
		var inside := Rect2i(w.position, w.size).has_point(DisplayServer.mouse_get_position())   # (not when it has left the window)
		if focus and inside and not pad and _mouse.x >= 0.0 and Rect2(Vector2.ZERO, vs).has_point(sp) and not _drag:
			if sp.x < EDGE_PX:
				e.x = -1
			elif sp.x > vs.x - EDGE_PX:
				e.x = 1
			if sp.y < EDGE_PX:
				e.y = -1
			elif sp.y > vs.y - EDGE_PX:
				e.y = 1
		elif focus and pad and not over_ui(_vc):
			# controller: pushing the cursor against a screen edge pans, like the mouse at the edge
			var pe := EDGE_PX * 1.5
			e.x = -1.0 if _vc.x < pe else (1.0 if _vc.x > vs.x - pe else 0.0)
			e.y = -1.0 if _vc.y < pe else (1.0 if _vc.y > vs.y - pe else 0.0)
		if e != Vector2.ZERO:
			var yb := Basis(Vector3.UP, float(rig.yaw))
			_pan += (yb * Vector3(e.x, 0, e.y)) * dt * (14.0 + float(rig.dist) * 0.8)
		_pan = _pan.limit_length(70.0)
		rig.focus_offset = Vector3(_pan.x, 0, _pan.z)
	# The ghost (placing) or the hover tooltip.
	var sp2 := cursor_pos()
	_hover_cell = -1
	_hover_tip = {}
	var gr := [] if over_ui(sp2) else ground_ray(sp2)
	if placing >= 0:
		if ghost_src.is_valid():
			_ghost = ghost_src.call(placing, gr[0] if not gr.is_empty() else Vector3.INF)
	_hover_tier = -1
	if over_ui(sp2):
		_hover_cell = _cell_at(sp2)
		_hover_tier = _tier_at(sp2)
		var mp = _map_point(sp2)
		if mp != null and map_hover_src.is_valid():
			_hover_tip = map_hover_src.call(mp)
	elif placing < 0 and not gr.is_empty() and hover_src.is_valid():
		_hover_tip = hover_src.call(gr[0], gr[1], gr[2])


func cancel_place() -> void:
	if placing < 0:
		return
	placing = -1
	_ghost = {}
	if ghost_src.is_valid():
		ghost_src.call(-1, Vector3.INF)
	_show_card(_v.get("card", {}))


## RMB / Esc / {slap} on the controller: cancel placing, else deselect. True if it did something.
func _cancel() -> bool:
	if placing >= 0:
		cancel_place()
		return true
	if selected:
		unpick.emit()
		return true
	return false


## A click (LMB, or the controller's {grab}) at a screen point. all: double-click / Ctrl (select every
## tower like the one clicked).
func _click(sp: Vector2, shift: bool, all := false) -> void:
	if over_ui(sp):
		var i := _cell_at(sp)
		if i >= 0:
			press(i)
			return
		var tj := _tier_at(sp)
		if tj >= 0:
			var tiers: Array = _v.get("card", {}).get("tiers", [])
			if tj < tiers.size() and int(tiers[tj].get("state", 0)) == 2:
				flash(str(tiers[tj].get("why", "")))
				Audio.ui("clunk", 0.6)
			else:
				Audio.ui("click", 0.6)
				command.emit(A_TIER + tj)
			return
		var mp = _map_point(sp)
		if mp != null:
			look_at_world(Vector3(mp.x, 0, mp.y))
		return
	var gr := ground_ray(sp)
	if gr.is_empty():
		return
	if placing >= 0:
		var g: Dictionary = ghost_src.call(placing, gr[0]) if ghost_src.is_valid() else {}
		if not bool(g.get("ok", false)):
			flash(str(g.get("why", "Can't build there")))
			Audio.ui("clunk", 0.6)
			return
		var a := placing
		if not shift:
			cancel_place()
		place.emit(a, gr[0])
		return
	if all:
		pick_all.emit(gr[0])
	else:
		pick.emit(gr[0])


## Point the camera at a world spot (the minimap, labs).
func look_at_world(at: Vector3) -> void:
	var me = _me()
	if me == null:
		return
	_pan = Vector3(at.x - me.global_position.x, 0, at.z - me.global_position.z).limit_length(70.0)


## F1: back to your kid's resting view.
func recenter() -> void:
	_pan = home_pan


func _input(e: InputEvent) -> void:
	if not cursor_on or not _on or game == null or game.hud == null or game.hud.blocking():
		return
	if e is InputEventMouseMotion:
		_mouse = e.position
		if _drag:
			var rig = _rig()
			if rig != null:
				rig.yaw -= e.relative.x * 0.006
				rig.pitch = clampf(rig.pitch - e.relative.y * 0.25, -80.0, -25.0)
		if _box_from.x >= 0.0 and (_box.visible or e.position.distance_to(_box_from) > BOX_MIN):
			var r := Rect2(_box_from, Vector2.ZERO).expand(e.position)
			_box.position = r.position
			_box.size = r.size
			_box.visible = true
	elif e is InputEventMouseButton:
		_mouse = e.position
		if e.button_index == MOUSE_BUTTON_MIDDLE:
			_drag = e.pressed
			get_viewport().set_input_as_handled()
		elif e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
			_click(e.position, e.shift_pressed, e.double_click or e.ctrl_pressed or e.meta_pressed)
			_box_from = e.position if placing < 0 and not over_ui(e.position) else Vector2(-1, -1)
			get_viewport().set_input_as_handled()
		elif not e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
			if _box.visible:
				pick_box.emit(Rect2(_box_from, Vector2.ZERO).expand(e.position))
				get_viewport().set_input_as_handled()
			_box.visible = false
			_box_from = Vector2(-1, -1)
		elif e.pressed and e.button_index == MOUSE_BUTTON_RIGHT:
			_cancel()
	elif e is InputEventKey and e.pressed and not e.echo:
		var k: int = e.physical_keycode if e.physical_keycode != 0 else e.keycode
		if k == KEY_ESCAPE and _cancel():
			get_viewport().set_input_as_handled()
		elif k == KEY_F1:
			recenter()
			get_viewport().set_input_as_handled()
	elif e is InputEventJoypadButton and e.pressed and e.button_index == JOY_BUTTON_RIGHT_STICK:
		recenter()   # R-stick click: back to your kid (F1)
		get_viewport().set_input_as_handled()
	elif e is InputEventJoypadButton and e.pressed and e.is_action_pressed("use") and _pad_cur >= 0:
		press(_pad_cur)
		get_viewport().set_input_as_handled()


## Our panels replace the generic HUD's corner text, prompt line and player list while we're up.
func _set_on(on: bool, h) -> void:
	_on = on
	_root.visible = on
	if h == null or not is_instance_valid(h):
		return
	if on:
		_hidden_hud = []
		for n in ["_prompt", "_players", "_hint", "_lines", "_title", "_timer"]:
			var c = h.get(n)
			if c is CanvasItem:
				_hidden_hud.append(c)
				c.modulate.a = 0.0
		# Announcements (RUSH HOUR, a yard overrun...) wrap between the side panels instead of running
		# under the YARDS board.
		var ann = h.get("_ann")
		if ann is Label and _ann_saved.is_empty():
			_ann_saved = [ann, ann.offset_left, ann.offset_right, ann.autowrap_mode]
			var m := 300.0 * _s
			ann.offset_left = m
			ann.offset_right = -m
			ann.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	else:
		_restore()
		_unfade_labels()


var _ann_saved: Array = []       # the generic HUD's announcement label + its offsets / wrap while we narrow it


func _restore() -> void:
	for c in _hidden_hud:
		if is_instance_valid(c):
			c.modulate.a = 1.0
	_hidden_hud = []
	if not _ann_saved.is_empty() and is_instance_valid(_ann_saved[0]):
		var ann: Label = _ann_saved[0]
		ann.offset_left = _ann_saved[1]
		ann.offset_right = _ann_saved[2]
		ann.autowrap_mode = _ann_saved[3]
	_ann_saved = []


func _exit_tree() -> void:
	_restore()
	_steal_keys(false)
	_unfade_labels()


## A short red note next to the cursor ("Need $12 more").
func flash(text: String) -> void:
	if _flash != null and text != "":
		_flash.text = text
		_flash_t = 2.5


## The mode's view of the world, ~10x a second.
func show_view(v: Dictionary) -> void:
	_v = v
	if _root == null:
		return
	_show_top(v)
	_show_board(v.get("board", {}))
	_show_port(v.get("port", {}))
	_show_card(v.get("card", {}))


func _show_top(v: Dictionary) -> void:
	var lv: Array = v.get("lives", [])
	for i in _lives.size():
		var w: Array = _lives[i]
		(w[0] as Control).visible = i < lv.size()
		if i >= lv.size():
			continue
		var b: Dictionary = lv[i]
		var f: Panel = w[1]
		f.anchor_right = clampf(float(b.get("v", 0.0)), 0.0, 1.0)
		f.offset_right = -3 if f.anchor_right >= 0.99 else 0
		f.visible = f.anchor_right > 0.01
		f.add_theme_stylebox_override("panel", sb(b.get("c", Color.WHITE), Color(0, 0, 0, 0), 0, 8, 0, 0))
		w[2].text = str(b.get("text", ""))
	var t := float(v.get("clock", -1.0))
	_clock.text = "" if t < 0 else "%d:%02d" % [int(t) / 60, int(t) % 60]
	_clock_sub.text = str(v.get("clock_sub", ""))
	var res: Array = v.get("res", [])
	for i in _res.size():
		var w: Array = _res[i]
		(w[2] as Control).visible = i < res.size()
		if i < res.size():
			(w[0] as Glyph).set_kind(str(res[i][0]), res[i][2])
			w[1].text = str(res[i][1])
			w[1].add_theme_color_override("font_color", res[i][2])
	var st: Array = v.get("status", [])
	_status_panel.visible = not st.is_empty()
	if not st.is_empty():
		_status.text = str(st[0])
		_status_panel.add_theme_stylebox_override("panel", sb(st[1], INK, 2, 9, 8, 1))
	var nx := int(v.get("next", -1))
	_next_panel.visible = nx >= 0
	_next_lbl.text = "0:%02d" % nx if nx < 60 else "%d:%02d" % [nx / 60, nx % 60]
	var fd: Array = v.get("feed", [])
	for i in _feed.get_child_count():
		var l: Label = _feed.get_child(i)
		l.visible = i < fd.size()
		if l.visible:
			l.text = str(fd[i][0])
			l.add_theme_color_override("font_color", fd[i][1])
			l.modulate.a = 1.0 - i * 0.2
	for hk in _help_keys:
		if hk[1] != "" and game != null and game.hud != null:
			hk[0].text = game.hud.key_of(hk[1])
		elif hk[1] == "":
			hk[0].text = _board_key()


func _show_board(b: Dictionary) -> void:
	_board.visible = not b.is_empty()
	if b.is_empty():
		return
	_board_head[0].text = str(b.get("title", "")) + ("" if _board_open else "   (%s)" % _board_key())
	var cols: Array = b.get("cols", [])
	for i in 2:
		_board_head[i + 1].text = str(cols[i]) if i < cols.size() and _board_open else ""
	var rows: Array = b.get("rows", [])
	for k in _board_rows.size():
		var w: Array = _board_rows[k]
		var on: bool = _board_open and k < rows.size()
		(w[0] as Control).visible = on
		if not on:
			continue
		var r: Dictionary = rows[k]
		var c: Color = r.get("c", CREAM)
		var out := bool(r.get("out", false))
		var head := bool(r.get("head", false))
		var me := bool(r.get("me", false))
		(w[1] as Panel).add_theme_stylebox_override("panel", sb(c if not out else Color(0.4, 0.4, 0.45), INK, 1, 3 if head else 5, 0, 0))
		(w[1] as Control).custom_minimum_size = Vector2(12, 12) if head else Vector2(10, 10)
		w[2].text = ("> " if me else "") + str(r.get("name", ""))
		var nc := c.lightened(0.35) if not head else c.lightened(0.5)
		if out:
			nc = Color(0.55, 0.53, 0.6)
		w[2].add_theme_color_override("font_color", nc)
		w[2].add_theme_font_override("font", UI.bold() if head or me else ThemeDB.fallback_font)
		var vals: Array = r.get("v", [])
		for i in 2:
			var vl: Label = w[3 + i]
			vl.text = str(vals[i]) if i < vals.size() else ""
			vl.add_theme_color_override("font_color", Color(0.55, 0.53, 0.6) if out else (GOLD if head else CREAM))
		(w[0] as Control).modulate.a = 0.75 if out else 1.0


func _show_port(p: Dictionary) -> void:
	var id := str(p.get("icon", ""))
	_port_icon.texture = icons.get(id)
	(_port_glyph as Glyph).set_kind(str(p.get("glyph", "")) if _port_icon.texture == null else "", p.get("c", CREAM), str(p.get("title", "?")))
	_port_frame.add_theme_stylebox_override("panel", sb(Color("3d2f5e"), (p.get("c", GOLD) as Color).lightened(0.1), 3, 14, 4, 4))
	_port_title.text = str(p.get("title", ""))
	_port_sub.text = str(p.get("sub", ""))
	var st: Array = p.get("stats", [])
	for k in 8:
		var kl: Label = _port_stats.get_child(k * 2)
		var vl: Label = _port_stats.get_child(k * 2 + 1)
		kl.visible = k < st.size()
		vl.visible = kl.visible
		if kl.visible:
			kl.text = str(st[k][0])
			vl.text = str(st[k][1])
	var pips: Array = p.get("pips", [])
	_port_pips.visible = not pips.is_empty()
	if not pips.is_empty():
		for k in _port_pips.get_child_count():
			var pip: PanelContainer = _port_pips.get_child(k)
			pip.visible = k < int(pips[0])
			var lit: bool = k < int(pips[1])
			pip.add_theme_stylebox_override("panel", sb(GOLD if lit else Color("3d2f5e"), INK if lit else EDGE, 2, 5, 4, 0))
			(pip.get_child(0) as Label).add_theme_color_override("font_color", INK if lit else MUTED)
	var bar: Array = p.get("bar", [])
	_port_bar.visible = not bar.is_empty()
	if not bar.is_empty():
		var f := clampf(float(bar[0]), 0.0, 1.0)
		_port_bar_fill.anchor_right = f
		_port_bar_fill.visible = f > 0.01
		_port_bar_fill.add_theme_stylebox_override("panel", sb(bar[2], Color(0, 0, 0, 0), 0, 6, 0, 0))
		_port_bar_lbl.text = str(bar[1])


func _show_card(c: Dictionary) -> void:
	var title := str(c.get("title", ""))
	if title != _card_title:
		_card_title = title
		_focus = -1
		_armed = -1
		if _pad_cur >= 0:
			_pad_cur = -1
			cursor.emit(-1)
	_card_head.text = title
	var pad := Controls.using_pad
	var use_key: String = game.hud.key_of("use") if game != null and game.hud != null else "E"
	_card_foot.text = ("D-pad  %s" % use_key) if pad else ""
	var tiers: Array = c.get("tiers", [])
	for j in _tiers.size():
		var tw: Dictionary = _tiers[j]
		var tp: Panel = tw.p
		tp.visible = j < tiers.size()
		if not tp.visible:
			continue
		var t: Dictionary = tiers[j]
		var on: bool = j == int(c.get("tier", 0))
		var locked: bool = int(t.get("state", 0)) == 2
		tp.add_theme_stylebox_override("panel", sb(GOLD if on else (Color(0.16, 0.13, 0.24) if locked else Color("3d2f5e")),
			CREAM if on else (GOLD if bool(t.get("new", false)) else EDGE), 2, 6, 0, 0))
		(tw.l as Label).text = str(t.get("text", ""))
		(tw.l as Label).add_theme_color_override("font_color", INK if on else (MUTED if locked else CREAM))
		(tw.l as Label).add_theme_constant_override("outline_size", 0 if on else 3)
	var items: Array = c.get("items", [])
	for i in _cells.size():
		var w: Dictionary = _cells[i]
		var it = items[i] if i < items.size() else null
		var p: Panel = w.p
		var empty: bool = it == null
		w.key.visible = not empty and not pad
		w.cost.visible = not empty
		w.ring.visible = not empty and pad and i == _pad_cur
		if empty:
			p.add_theme_stylebox_override("panel", sb(Color(0.07, 0.05, 0.12, 0.85), Color(0.22, 0.18, 0.32), 2, 10, 0, 0))
			w.icon.texture = null
			(w.glyph as Glyph).set_kind("", Color.WHITE)
			w.note.text = ""
			w.stock.visible = false
			w.sweep.visible = false
			continue
		var stt := int(it.get("state", 0))
		var sel := bool(it.get("sel", false)) or i == _armed or (placing >= 0 and int(it.a) == placing)
		var col: Color = it.get("c", CREAM)
		var bg := Color("3d2f5e") if stt == 0 else Color(0.16, 0.13, 0.24)
		var border := GOLD if sel else (col.darkened(0.15) if stt == 0 else Color(0.32, 0.28, 0.42))
		p.add_theme_stylebox_override("panel", sb(bg, border, 3 if sel else 2, 10, 0, 0))
		var tex = icons.get(str(it.get("icon", "")))
		w.icon.texture = tex
		(w.glyph as Glyph).set_kind(str(it.get("glyph", "")) if tex == null else "", col, str(it.get("name", "")))
		var dim := stt != 0
		w.icon.modulate = Color(1, 1, 1) if not dim else (Color(0.45, 0.45, 0.5) if stt != 1 else Color(0.75, 0.6, 0.6))
		(w.glyph as Control).modulate = w.icon.modulate
		w.cost.text = str(it.get("cost", ""))
		w.cost.add_theme_color_override("font_color", RED if stt == 1 else (GOLD if stt == 0 else MUTED))
		w.note.text = str(it.get("note", "")) if stt == 2 else ("SELL?" if i == _armed else "")
		var st := int(it.get("stock", -1))
		w.stock.visible = st >= 0
		w.stock.text = str(st)
		w.stock.add_theme_color_override("font_color", RED if st == 0 else CREAM)
		var cdf := clampf(float(it.get("cd", 0.0)), 0.0, 1.0)
		w.sweep.visible = cdf > 0.0 and cdf < 1.0
		w.sweep.anchor_bottom = 1.0 - cdf
		w.key.add_theme_color_override("font_color", INK if stt != 3 else Color(0.55, 0.5, 0.62))


func _tip_tick() -> void:
	var items: Array = _v.get("card", {}).get("items", [])
	var i := -1
	if _armed >= 0:
		i = _armed
	elif _hover_cell >= 0 and not Controls.using_pad:
		i = _hover_cell
	elif _pad_cur >= 0 and Controls.using_pad:
		i = _pad_cur
	elif _focus_t > 0.0 and placing < 0:
		i = _focus
	var it = items[i] if i >= 0 and i < items.size() else null
	var sp := cursor_pos() / _s
	var d := {}
	var near := false
	if it != null:
		d = {"title": str(it.get("name", "")), "key": "" if Controls.using_pad else key_name(i), "cost": str(it.get("cost_long", it.get("cost", ""))),
			"lines": it.get("tip", []), "why": str(it.get("why", ""))}
		if i == _armed:
			d.why = "Press %s again to sell" % key_name(i)
			d.gold = true
	elif _hover_tier >= 0 and _hover_tier < _v.get("card", {}).get("tiers", []).size() and not Controls.using_pad:
		var t: Dictionary = _v.card.tiers[_hover_tier]
		d = {"title": str(t.get("name", "")), "key": "`", "cost": "", "lines": t.get("tip", []), "why": str(t.get("why", ""))}
	elif placing >= 0:
		for x in items:
			if x != null and int(x.a) == placing:
				d = {"title": str(x.get("name", "")), "cost": str(x.get("cost", "")), "lines": [], "why": str(_ghost.get("why", ""))}
		near = true
	elif not _hover_tip.is_empty():
		d = _hover_tip
		near = true
	if _flash_t > 0.0:
		_flash.position = sp + Vector2(18, -30)
	_tip.visible = not d.is_empty()
	if d.is_empty():
		return
	_tip_title.text = str(d.get("title", "")) + (("   [%s]" % d.key) if str(d.get("key", "")) != "" else "")
	_tip_title.add_theme_color_override("font_color", (d.get("c", GOLD) as Color).lightened(0.25) if d.has("c") else GOLD)
	_tip_cost.text = str(d.get("cost", ""))
	_tip_cost.visible = _tip_cost.text != ""
	var lines: Array = d.get("lines", [])
	_tip_body.text = "\n".join(PackedStringArray(lines))
	_tip_body.visible = not lines.is_empty()
	var why := str(d.get("why", ""))
	var hint := why == "" and str(d.get("hint", "")) != ""
	if hint:
		why = str(d.hint)
	_tip_why.text = why
	_tip_why.visible = why != ""
	_tip_why.add_theme_color_override("font_color", MUTED if hint else (GOLD if d.get("gold", false) else RED))
	_tip.reset_size()
	var tsz: Vector2 = _tip.get_combined_minimum_size()
	var root_sz: Vector2 = _root.size
	var pos: Vector2
	if near:
		pos = sp + Vector2(22, 18)
		if pos.x + tsz.x > root_sz.x - 6:
			pos.x = sp.x - tsz.x - 14
		if pos.y + tsz.y > root_sz.y - 6:
			pos.y = sp.y - tsz.y - 10
	else:   # card buttons: just above the card, right-aligned (WC3 style)
		var cr := _rect_of(_card_panel)
		pos = Vector2(root_sz.x - 10 - tsz.x, cr.position.y / _s - 34 - tsz.y)
	_tip.position = pos.clamp(Vector2(4, 4), root_sz - tsz - Vector2(4, 4))


# ------------------------------------------------------------------ input

func _unhandled_input(e: InputEvent) -> void:
	if not _on or game == null or game.hud == null or game.hud.blocking():
		return
	if e is InputEventKey and e.pressed and not e.echo:
		var k: int = e.physical_keycode if e.physical_keycode != 0 else e.keycode
		if k == KEY_B:
			toggle_board()
			get_viewport().set_input_as_handled()
			return
		if k == KEY_QUOTELEFT and not _v.get("card", {}).get("tiers", []).is_empty():
			cycle_tier()
			get_viewport().set_input_as_handled()
			return
		var i := GRID_KEYS.find(k) if _grid_on and not (k == KEY_V and bool(game.hud.get("_practice_on"))) else -1   # (practice: V is READY)
		if i < 0:
			i = KEYS.find(k)
		if i < 0:
			i = KP.find(k)
		if i >= 0 and not _v.get("card", {}).get("items", []).is_empty():   # (spectators keep 1-9 for the camera)
			press(i)
			get_viewport().set_input_as_handled()
	elif e is InputEventJoypadButton and e.pressed and e.button_index == JOY_BUTTON_LEFT_STICK:
		toggle_board()   # L-stick click: the pad's B (R-stick click recentres; Back is Help, as Tab)
		get_viewport().set_input_as_handled()
	elif e is InputEventJoypadButton and e.pressed and e.button_index in [JOY_BUTTON_DPAD_LEFT, JOY_BUTTON_DPAD_RIGHT]:
		step_cursor(1 if e.button_index == JOY_BUTTON_DPAD_RIGHT else -1)
		get_viewport().set_input_as_handled()
	elif e is InputEventJoypadButton and e.pressed and e.button_index == JOY_BUTTON_LEFT_SHOULDER and not _v.get("card", {}).get("tiers", []).is_empty():
		cycle_tier()
		get_viewport().set_input_as_handled()


## B / L-stick click: fold or unfold the YARDS board.
func toggle_board() -> void:
	_board_open = not _board_open
	_show_board(_v.get("board", {}))


func _board_key() -> String:
	return "L3" if Controls.using_pad else "B"


## A card slot was pressed (a hotkey, or a lab): tell the mode, unless it's greyed out.
func press(i: int) -> void:
	var items: Array = _v.get("card", {}).get("items", [])
	var it = items[i] if i >= 0 and i < items.size() else null
	_focus = i
	_focus_t = 3.0
	if it == null:
		return
	var stt := int(it.get("state", 0))
	if stt == 2 or stt == 3:
		flash(str(it.get("why", "")))
		return   # locked / not now: the tooltip says why
	var a := int(it.a)
	if cursor_on and a >= A_BUILD and a < A_BUILD + 16:
		if stt == 1:
			flash(str(it.get("why", "")))
			Audio.ui("clunk", 0.6)
			return
		if placing == a:
			cancel_place()
			return
		placing = a
		_ghost = {}
		if Controls.using_pad:
			_vc = get_viewport().get_visible_rect().size * Vector2(0.5, 0.42)
		Audio.ui("click", 0.6)
		_show_card(_v.get("card", {}))
		return
	if bool(it.get("confirm", false)) and _armed != i:
		_armed = i
		_armed_t = 2.0
		_show_card(_v.get("card", {}))
		return
	_armed = -1
	Audio.ui("click", 0.6)
	command.emit(a)


## Controller: move the cursor to the next / previous filled slot.
func step_cursor(d: int) -> void:
	var items: Array = _v.get("card", {}).get("items", [])
	var n := items.size()
	if n == 0:
		return
	var i := _pad_cur
	for tries in n:
		i = posmod(i + d, n) if i >= 0 else (0 if d > 0 else n - 1)
		if items[i] != null:
			break
	if items[i] == null:
		return
	_pad_cur = i
	_focus = i
	_focus_t = 4.0
	cursor.emit(int(items[i].a))
	_show_card(_v.get("card", {}))


# ------------------------------------------------------------------ icons: little 3D renders, once

## makers: id -> Callable() returning a Node3D (not in the tree). Rendered into 128 px textures.
func render_icons(makers: Dictionary, px := 128) -> void:
	if DisplayServer.get_name() == "headless" or Net.dedicated or makers.is_empty():
		return
	var vps := {}
	for id in makers:
		var vp := SubViewport.new()
		vp.size = Vector2i(px, px)
		vp.transparent_bg = true
		vp.own_world_3d = true
		vp.msaa_3d = Viewport.MSAA_4X
		vp.render_target_update_mode = SubViewport.UPDATE_ONCE
		add_child(vp)
		var env := WorldEnvironment.new()
		var en := Environment.new()
		en.background_mode = Environment.BG_CLEAR_COLOR
		en.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
		en.ambient_light_color = Color(1, 0.97, 0.92)
		en.ambient_light_energy = 0.75
		env.environment = en
		vp.add_child(env)
		var sun := DirectionalLight3D.new()
		sun.rotation_degrees = Vector3(-48, 35, 0)
		sun.light_energy = 1.25
		vp.add_child(sun)
		var model: Node3D = makers[id].call()
		vp.add_child(model)
		var box := _aabb(model)
		var cam := Camera3D.new()
		cam.fov = 30.0
		vp.add_child(cam)
		var c := box.get_center()
		var r := maxf(0.3, box.size.length() * 0.5)
		var dir := Vector3(0.55, 0.62, -1.0).normalized()
		cam.position = c + dir * (r / sin(deg_to_rad(cam.fov * 0.5)) * 0.92)
		cam.look_at(c, Vector3.UP)
		vps[id] = vp
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	for id in vps:
		var vp: SubViewport = vps[id]
		var img := vp.get_texture().get_image()
		if img != null and not img.is_empty():
			icons[id] = ImageTexture.create_from_image(img)
		vp.queue_free()
	if not _v.is_empty():
		show_view(_v)


static func _aabb(n: Node3D) -> AABB:
	var out := AABB()
	var first := true
	var stack: Array = [n]
	while not stack.is_empty():
		var x = stack.pop_back()
		stack.append_array(x.get_children())
		if x is VisualInstance3D and x.visible:
			var b: AABB = (x as VisualInstance3D).global_transform * (x as VisualInstance3D).get_aabb()
			out = b if first else out.merge(b)
			first = false
	return out


# ------------------------------------------------------------------ drawn pieces

## A little drawn icon: coin, income arrow, pests, upgrade arrow, sell, water, party, gift, a face.
class Glyph extends Control:
	var kind := ""
	var col := Color.WHITE
	var text := ""

	func _init() -> void:
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func set_kind(k: String, c: Color, t := "") -> void:
		if k == kind and c == col and t == text:
			return
		kind = k
		col = c
		text = t
		queue_redraw()

	func _draw() -> void:
		if kind == "":
			return
		var s := size
		var c := s * 0.5
		var r := minf(s.x, s.y) * 0.5
		var ink := Color("2b2340")
		var f := ThemeDB.fallback_font
		match kind:
			"gold", "sell":
				draw_circle(c, r * 0.92, ink)
				draw_circle(c, r * 0.8, Color("ffd23f"))
				draw_circle(c, r * 0.55, Color("ffb400"))
				var fs := int(r * 1.1)
				draw_string(f, Vector2(c.x - fs * 0.3, c.y + fs * 0.36), "$", HORIZONTAL_ALIGNMENT_LEFT, -1, fs, ink)
				if kind == "sell":
					_arrow(Vector2(c.x + r * 0.55, c.y + r * 0.1), r * 0.5, false, Color("ff6b6b"))
			"income":
				draw_rect(Rect2(c.x - r * 0.8, c.y + r * 0.15, r * 0.4, r * 0.7), col)
				draw_rect(Rect2(c.x - r * 0.2, c.y - r * 0.15, r * 0.4, r * 1.0), col)
				draw_rect(Rect2(c.x + r * 0.4, c.y - r * 0.5, r * 0.4, r * 1.35), col)
				draw_rect(Rect2(c.x - r * 0.9, c.y + r * 0.85, r * 1.8, r * 0.12), ink)
			"pests":
				draw_circle(c + Vector2(0, r * 0.15), r * 0.62, ink)
				draw_circle(c + Vector2(0, r * 0.15), r * 0.5, col)
				draw_circle(c + Vector2(0, -r * 0.5), r * 0.32, ink)
				draw_circle(c + Vector2(0, -r * 0.5), r * 0.22, col)
				for sx in [-1.0, 1.0]:
					draw_line(c + Vector2(sx * r * 0.45, 0), c + Vector2(sx * r * 0.95, -r * 0.2), ink, 2.0)
					draw_line(c + Vector2(sx * r * 0.45, r * 0.4), c + Vector2(sx * r * 0.95, r * 0.6), ink, 2.0)
			"lives":
				var pts := PackedVector2Array()
				for k in 24:
					var t := k / 24.0 * TAU
					pts.append(c + Vector2(16 * pow(sin(t), 3), -(13 * cos(t) - 5 * cos(2 * t) - 2 * cos(3 * t) - cos(4 * t))) * r / 17.0)
				draw_colored_polygon(pts, col)
				draw_polyline(pts + PackedVector2Array([pts[0]]), ink, 2.0, true)
			"up":
				_arrow(c, r * 0.95, true, Color("7ee081"))
			"research":   # a lab flask (WC3's research button)
				var fl := PackedVector2Array([c + Vector2(-r * 0.18, -r * 0.85), c + Vector2(r * 0.18, -r * 0.85), c + Vector2(r * 0.18, -r * 0.25),
					c + Vector2(r * 0.75, r * 0.75), c + Vector2(-r * 0.75, r * 0.75), c + Vector2(-r * 0.18, -r * 0.25)])
				draw_colored_polygon(fl, Color(0.85, 0.95, 1.0))
				var liq := PackedVector2Array([c + Vector2(-r * 0.42, r * 0.2), c + Vector2(r * 0.42, r * 0.2), c + Vector2(r * 0.75, r * 0.75), c + Vector2(-r * 0.75, r * 0.75)])
				draw_colored_polygon(liq, col)
				draw_polyline(fl + PackedVector2Array([fl[0]]), ink, 2.5, true)
				draw_circle(c + Vector2(r * 0.15, r * 0.45), r * 0.1, Color(1, 1, 1, 0.8))
			"back":   # a curved "go back" arrow
				draw_arc(c + Vector2(r * 0.1, r * 0.1), r * 0.55, -PI * 0.5, PI * 0.5, 16, ink, r * 0.34)
				draw_arc(c + Vector2(r * 0.1, r * 0.1), r * 0.55, -PI * 0.5, PI * 0.5, 16, Color("a99fc0"), r * 0.2)
				var tip := PackedVector2Array([c + Vector2(-r * 0.75, -r * 0.45), c + Vector2(r * 0.1, -r * 0.95), c + Vector2(r * 0.1, r * 0.05)])
				draw_colored_polygon(tip, Color("a99fc0"))
				draw_polyline(tip + PackedVector2Array([tip[0]]), ink, 2.0, true)
			"all":   # WC3 drag box: a dashed green rectangle round three little towers
				for k in 3:
					var p := c + Vector2((k - 1) * r * 0.5, r * 0.15)
					draw_rect(Rect2(p.x - r * 0.18, p.y - r * 0.3, r * 0.36, r * 0.6), ink)
					draw_rect(Rect2(p.x - r * 0.12, p.y - r * 0.24, r * 0.24, r * 0.48), col)
				draw_dashed_line(c + Vector2(-r * 0.9, -r * 0.7), c + Vector2(r * 0.9, -r * 0.7), Color("7ee081"), 3.0, r * 0.25)
				draw_dashed_line(c + Vector2(-r * 0.9, r * 0.8), c + Vector2(r * 0.9, r * 0.8), Color("7ee081"), 3.0, r * 0.25)
				draw_dashed_line(c + Vector2(-r * 0.9, -r * 0.7), c + Vector2(-r * 0.9, r * 0.8), Color("7ee081"), 3.0, r * 0.25)
				draw_dashed_line(c + Vector2(r * 0.9, -r * 0.7), c + Vector2(r * 0.9, r * 0.8), Color("7ee081"), 3.0, r * 0.25)
			"cancel":   # WC3 cancel: a red X
				draw_circle(c, r * 0.9, ink)
				draw_circle(c, r * 0.78, Color("ff6b6b"))
				draw_line(c + Vector2(-r * 0.4, -r * 0.4), c + Vector2(r * 0.4, r * 0.4), Color("fff6e0"), r * 0.22)
				draw_line(c + Vector2(r * 0.4, -r * 0.4), c + Vector2(-r * 0.4, r * 0.4), Color("fff6e0"), r * 0.22)
			"water":
				var pts := PackedVector2Array([c + Vector2(0, -r * 0.95)])
				for k in 13:
					var a := PI * 0.15 - k / 12.0 * PI * 1.3
					pts.append(c + Vector2(cos(a), -sin(a)) * r * 0.6 + Vector2(0, r * 0.25))
				draw_colored_polygon(pts, Color("4d9de0"))
				draw_polyline(pts + PackedVector2Array([pts[0]]), ink, 2.5, true)
				draw_circle(c + Vector2(-r * 0.2, r * 0.2), r * 0.12, Color(1, 1, 1, 0.8))
			"party":
				for b in [[Vector2(-0.4, -0.3), Color("ff6fb5")], [Vector2(0.35, -0.45), Color("ffd23f")], [Vector2(0.0, -0.05), Color("4d9de0")]]:
					var p: Vector2 = c + b[0] * r
					draw_line(p + Vector2(0, r * 0.38), c + Vector2(0, r * 0.95), ink, 1.5)
					draw_circle(p, r * 0.42, ink)
					draw_circle(p, r * 0.34, b[1])
			"gift":
				draw_rect(Rect2(c.x - r * 0.75, c.y - r * 0.35, r * 1.5, r * 1.2), ink)
				draw_rect(Rect2(c.x - r * 0.65, c.y - r * 0.25, r * 1.3, r * 1.0), Color("7ee081"))
				draw_rect(Rect2(c.x - r * 0.12, c.y - r * 0.35, r * 0.24, r * 1.2), Color("ff6b6b"))
				draw_circle(c + Vector2(-r * 0.25, -r * 0.5), r * 0.22, Color("ff6b6b"))
				draw_circle(c + Vector2(r * 0.25, -r * 0.5), r * 0.22, Color("ff6b6b"))
			"face":
				var skin := Color(1.0, 0.84, 0.7)
				draw_circle(c + Vector2(0, r * 0.12), r * 0.8, ink)
				draw_circle(c + Vector2(0, r * 0.12), r * 0.7, skin)
				var cap := PackedVector2Array()
				for k in 13:
					var a := PI + k / 12.0 * PI
					cap.append(c + Vector2(cos(a), sin(a)) * r * 0.74 + Vector2(0, -r * 0.05))
				cap.append(c + Vector2(r * 0.95, -r * 0.05))
				cap.append(c + Vector2(r * 0.95, r * 0.08))
				cap.append(c + Vector2(-r * 0.74, r * 0.08))
				draw_colored_polygon(cap, col)
				draw_polyline(cap + PackedVector2Array([cap[0]]), ink, maxf(2.0, r * 0.06), true)
				c += Vector2(0, r * 0.25)
				draw_circle(c + Vector2(-r * 0.25, -r * 0.12), r * 0.08, ink)
				draw_circle(c + Vector2(r * 0.25, -r * 0.12), r * 0.08, ink)
				draw_arc(c + Vector2(0, -r * 0.02), r * 0.32, 0.4, PI - 0.4, 12, ink, maxf(2.0, r * 0.07))
			_:
				draw_circle(c, r * 0.9, ink)
				draw_circle(c, r * 0.78, col)
				var fs := int(r * 0.8)
				var t := text.substr(0, 2).to_upper()
				draw_string(f, Vector2(c.x - r, c.y + fs * 0.35), t, HORIZONTAL_ALIGNMENT_CENTER, r * 2.0, fs, ink)

	func _arrow(c: Vector2, r: float, up: bool, fill: Color) -> void:
		var d := -1.0 if up else 1.0
		var pts := PackedVector2Array([c + Vector2(0, d * r * 0.9), c + Vector2(r * 0.75, d * r * 0.05), c + Vector2(r * 0.3, d * r * 0.05),
			c + Vector2(r * 0.3, -d * r * 0.85), c + Vector2(-r * 0.3, -d * r * 0.85), c + Vector2(-r * 0.3, d * r * 0.05), c + Vector2(-r * 0.75, d * r * 0.05)])
		draw_colored_polygon(pts, fill)
		draw_polyline(pts + PackedVector2Array([pts[0]]), Color("2b2340"), 2.5, true)


## The minimap: every yard as a rectangle, towers and pests as dots, you as a ringed dot. Pure drawing
## from what the client already has (map_src), so it costs no network.
class MiniMap extends Control:
	var hud

	func _init() -> void:
		mouse_filter = Control.MOUSE_FILTER_IGNORE
		size_flags_horizontal = Control.SIZE_EXPAND_FILL
		size_flags_vertical = Control.SIZE_EXPAND_FILL
		clip_contents = true

	func _draw() -> void:
		if hud == null or not hud.map_src.is_valid():
			return
		var d: Dictionary = hud.map_src.call()
		if d.is_empty():
			return
		var b: Rect2 = d.bounds
		var s := minf(size.x / b.size.x, size.y / b.size.y)
		var off := (size - b.size * s) * 0.5 - b.position * s
		draw_rect(Rect2(Vector2.ZERO, size), Color(0.2, 0.32, 0.18, 0.55))
		for r in d.get("rects", []):
			var rr: Rect2 = r[0]
			var rect := Rect2(rr.position * s + off, rr.size * s)
			draw_rect(rect, r[1])
			if r.size() > 2 and r[2] != null:
				draw_rect(rect, r[2], false, 1.5)
		for t in d.get("towers", []):
			var p: Vector2 = t[0] * s + off
			var hs: float = maxf(1.5, float(t[2]) * s * 0.5)
			draw_rect(Rect2(p - Vector2(hs, hs), Vector2(hs, hs) * 2.0), t[1])
		for p in d.get("dots", []):
			draw_circle(p[0] * s + off, p[2], p[1])
		if d.has("me"):
			var m: Vector2 = d.me * s + off
			draw_circle(m, 5.0, Color("2b2340"))
			draw_circle(m, 3.6, Color.WHITE)
			draw_arc(m, 7.5, 0, TAU, 20, Color(1, 1, 1, 0.9), 1.5)


## The controller's cursor: a little arrow (the mouse has the system one).
class VCursor extends Control:
	func _init() -> void:
		mouse_filter = Control.MOUSE_FILTER_IGNORE
		visible = false

	func _draw() -> void:
		var pts := PackedVector2Array([Vector2(0, 0), Vector2(0, 22), Vector2(6, 17), Vector2(10, 26), Vector2(14, 24), Vector2(10, 15), Vector2(17, 15)])
		draw_colored_polygon(pts, Color.WHITE)
		draw_polyline(pts + PackedVector2Array([pts[0]]), Color("2b2340"), 2.0, true)
