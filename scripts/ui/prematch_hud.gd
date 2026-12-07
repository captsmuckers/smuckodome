extends Control
## THE PRE-MATCH SCREEN (docs/designs/prematch_screen.md section 2), drawn from the HUD key "prematch"
## (scripts/prematch.gd hud()), and the practice badge (HUD key "practice"). A Super Mario Party style screen:
##   title bar      the game's name, its tags (type · length · players), the small soft clock, SETTINGS: X chip
##   left           HOW IT PLAYS: the gameplay clip (scripts/ui/level_clip.gd, ui/clips/<mode>_play.jpg; no clip
##                  yet = the vote tile's still picture + CLIP SOON) | THE MAP (kart: the cup / track flipbook;
##                  paintball: the map's picture), the goal line (★, card "goal") and the scoring line (●, card
##                  "score", else the card's how line that says how you win; {rounds}-style tokens are filled
##                  from the settings), MORE: the how-to-play lines + tip and the RECORDS panel
##                  (scripts/records.gd: Net.request_records(mode, level) -> Net.records_received; kart passes
##                  the selected track as the level, for its per-track times).
##   right, tabbed  CONTROLS (card "controls" rows [token, action] / "controls_pad"; else read from the card's
##                  lines; KB+M / PAD previews the other device), SETTINGS (scripts/prematch_settings.gd rows: the
##                  host / acting host steps ◀ value ▶, everyone else sees the value and can suggest; MAP is
##                  everyone's vote with the host's LOCK; MORE OPTIONS, RESET, suggestion chips, the focused row's
##                  help), TEAMS (team games: the two columns, read-only).
##   ready bar      portraits (green ring = READY, BOT tag), n / N ready, STARTING IN 20 (most ready), the
##                  practice vote (who called it, YES / NO), PRACTICE, START (host), READY ({vote}).
##   centre         MATCH IN 5..1 / PRACTICE IN 3..1.
## Background: plain and themed (no fly-over): the mode's vote picture, blurred and darkened.
## Input: mouse; {vote} (V / pad Y) toggles READY; a pad moves focus with the D-pad / stick, A presses, B closes
## MORE, LB / RB switch the right-hand tabs. Never Space / Enter for READY, START or PRACTICE (they're swallowed
## on those buttons; the vote menu learned that). Spectators see it all read-only.
## Practice: a badge row under the game's own clock: PRACTICE m:ss, the end-practice vote, key chips
## ({vote} Back to the pre-match), then BACK IN 3..1 in the middle of the screen.

const UI = preload("res://scripts/ui/theme.gd")
const Controls = preload("res://scripts/controls.gd")
const Audio = preload("res://scripts/audio.gd")
const Intros = preload("res://scripts/intros.gd")
const LevelClip = preload("res://scripts/ui/level_clip.gd")
const Portrait = preload("res://scripts/ui/portrait.gd")
const S = preload("res://scripts/prematch_settings.gd")
const MapVote = preload("res://scripts/map_vote.gd")
const Registry = preload("res://scripts/registry.gd")
const DARK := Color(0.08, 0.06, 0.14, 0.92)
const DARK2 := Color(0.13, 0.1, 0.22, 0.95)

var hud
var screen: Control
var _bg: TextureRect
var _bg_id := ""
var _title: Label
var _tags: Label
var _clock: Label
var _acting: PanelContainer
var _tab_play: Button
var _tab_map: Button
var _left_view := "play"
var _clip: Control
var _clip_soon: PanelContainer
var _map_pic: TextureRect
var _clip_sig := ""
var _goal: Label
var _score: Label
var _more_btn: Button
var _more: PanelContainer
var _more_how: Label
var _rec_rows: VBoxContainer
var _rtabs := {}                  # "controls" / "settings" / "teams" -> Button
var _rtab := "controls"
var _pages := {}                  # same keys -> Control
var _controls: VBoxContainer
var _ctl_sig := ""
var _preview_pad := false
var _dev_btn: Button
var _rows_box: VBoxContainer
var _rows := {}                   # row id -> {"btn", "side", "lock"}
var _rows_sig := ""
var _help: Label
var _reset: Button
var _more_opts: Button
var _show_adv := false
var _sug: HBoxContainer
var _sug_sig := ""
var _take: PanelContainer
var _teams: HBoxContainer
var _teams_sig := ""
var _faces: HBoxContainer
var _face := {}                   # pid -> {"panel", "look"}
var _faces_sig := ""
var _count: Label
var _soon: PanelContainer
var _pv: HBoxContainer
var _pv_l: Label
var _pv_yes: Button
var _pv_no: Button
var _b_practice: Button
var _b_hold: Button
var _set_tags: HBoxContainer
var _seen_flash := {}
var _badge := false
var _b_start: Button
var _b_ready: Button
var _big: VBoxContainer
var _big_l: Label
var _big_n: Label
var _mode := ""
var _h := {}                      # the last "prematch" entry
var _was_on := false
# practice
var _prow: HBoxContainer
var _prow_sig := ""
var _pkeys: HBoxContainer
var _pkeys_sig := ""


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_build_screen()
	_build_practice()
	_build_big()
	visible = false


# ------------------------------------------------------------------ building

func _label(size: int, color := UI.CREAM, bold := true, outline := 0) -> Label:
	var l := Label.new()
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	if bold:
		l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	if outline > 0:
		l.add_theme_constant_override("outline_size", outline)
		l.add_theme_color_override("font_outline_color", UI.INK)
	return l


func _chip(text: String, bg: Color, fg: Color, size := 16) -> PanelContainer:
	var p := PanelContainer.new()
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	p.add_theme_stylebox_override("panel", UI._pad(UI.box(bg, 9, 2, 3), 10, 2))
	var l := _label(size, fg)
	l.text = text
	p.add_child(l)
	return p


func _panel(bg: Color, pad := 12, border := 3, frame := UI.INK) -> PanelContainer:
	var p := PanelContainer.new()
	p.add_theme_stylebox_override("panel", UI._pad(UI.box(bg, 14, border, 4, frame), pad, pad))
	return p


func _button(text: String, bg: Color, fg := Color.WHITE, size := 17) -> Button:
	var b := Button.new()
	b.text = text
	b.focus_mode = Control.FOCUS_ALL
	UI.paint(b, bg, fg, size)
	b.pressed.connect(func(): Audio.ui("click"))
	return b


## Enter / Space never press this button (pad A and the mouse do).
func _no_keys(b: Button) -> void:
	b.gui_input.connect(func(e):
		if e is InputEventKey and (e.is_action("ui_accept") or e.is_action("jump")):
			b.accept_event())


func _build_screen() -> void:
	screen = Control.new()
	screen.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	screen.theme = UI.make()
	add_child(screen)
	var base := ColorRect.new()
	base.color = Color(0.1, 0.08, 0.18)
	base.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	base.mouse_filter = Control.MOUSE_FILTER_STOP   # (the screen takes the mouse: nothing behind it is clicked)
	screen.add_child(base)
	_bg = TextureRect.new()
	_bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_bg.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_bg.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	_bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_bg.modulate = Color(0.42, 0.38, 0.55, 0.55)
	screen.add_child(_bg)
	var shade := ColorRect.new()   # (a vignette band top and bottom keeps the text readable)
	shade.color = Color(0.06, 0.04, 0.12, 0.35)
	shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	shade.mouse_filter = Control.MOUSE_FILTER_IGNORE
	screen.add_child(shade)
	var m := MarginContainer.new()
	m.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for side in ["left", "right"]:
		m.add_theme_constant_override("margin_" + side, 22)
	m.add_theme_constant_override("margin_top", 12)
	m.add_theme_constant_override("margin_bottom", 12)
	m.mouse_filter = Control.MOUSE_FILTER_IGNORE
	screen.add_child(m)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	m.add_child(v)
	# title bar
	var tb := HBoxContainer.new()
	tb.add_theme_constant_override("separation", 14)
	tb.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_child(tb)
	_title = _label(32, UI.YELLOW, true, 10)
	tb.add_child(_title)
	var sp := Control.new()
	sp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	sp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	tb.add_child(sp)
	_set_tags = HBoxContainer.new()   # non-default settings, always in sight (non-hosts sit on CONTROLS)
	_set_tags.add_theme_constant_override("separation", 6)
	_set_tags.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	tb.add_child(_set_tags)
	_acting = _chip("", UI.ORANGE, UI.INK, 14)
	_acting.visible = false
	tb.add_child(_acting)
	_tags = _label(16, UI.CREAM, true, 6)
	_tags.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	tb.add_child(_tags)
	_clock = _label(20, UI.CREAM, true, 6)
	_clock.custom_minimum_size.x = 58
	_clock.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_clock.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	tb.add_child(_clock)
	# middle: the clip side and the tabbed panel
	var mid := HBoxContainer.new()
	mid.add_theme_constant_override("separation", 14)
	mid.size_flags_vertical = Control.SIZE_EXPAND_FILL
	mid.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_child(mid)
	_build_left(mid)
	_build_right(mid)
	_build_bar(v)
	_build_take()


func _build_left(mid: HBoxContainer) -> void:
	var lp := _panel(DARK, 10)
	lp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	lp.size_flags_stretch_ratio = 1.25
	mid.add_child(lp)
	var lv := VBoxContainer.new()
	lv.add_theme_constant_override("separation", 6)
	lp.add_child(lv)
	var tabs := HBoxContainer.new()
	tabs.add_theme_constant_override("separation", 6)
	lv.add_child(tabs)
	_tab_play = _button("HOW IT PLAYS", UI.YELLOW, UI.INK, 14)
	_tab_play.pressed.connect(func(): _set_left("play"))
	tabs.add_child(_tab_play)
	_tab_map = _button("THE MAP", UI.PAPER, UI.INK, 14)
	_tab_map.pressed.connect(func(): _set_left("map"))
	tabs.add_child(_tab_map)
	var ar := AspectRatioContainer.new()
	ar.ratio = 16.0 / 9.0
	ar.size_flags_vertical = Control.SIZE_EXPAND_FILL
	ar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	lv.add_child(ar)
	var cf := PanelContainer.new()
	cf.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cf.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0, 0, 0, 0.6), 10, 3, 0, UI.YELLOW), 3, 3))
	ar.add_child(cf)
	var holder := Control.new()
	holder.clip_contents = true
	holder.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cf.add_child(holder)
	_clip = LevelClip.new()
	_clip.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	holder.add_child(_clip)
	_map_pic = TextureRect.new()
	_map_pic.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_map_pic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_map_pic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	_map_pic.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_map_pic.visible = false
	holder.add_child(_map_pic)
	_clip_soon = _chip("CLIP SOON", DARK, UI.CREAM, 12)
	_clip_soon.position = Vector2(8, 8)
	holder.add_child(_clip_soon)
	# MORE: how to play + records, over the clip
	_more = _panel(Color(0.08, 0.06, 0.14, 0.96), 14, 3, UI.YELLOW)
	_more.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_more.visible = false
	holder.add_child(_more)
	var mh := HBoxContainer.new()
	mh.add_theme_constant_override("separation", 14)
	_more.add_child(mh)
	var sc := ScrollContainer.new()
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	sc.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	sc.size_flags_stretch_ratio = 1.7
	mh.add_child(sc)
	_more_how = _label(13, UI.CREAM, false)
	_more_how.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_more_how.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	sc.add_child(_more_how)
	# RECORDS (scripts/records.gd: your bests, the server's top entries, the last match's MVP)
	var rp := _panel(DARK2, 10, 2, UI.YELLOW)
	rp.name = "Records"
	rp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	mh.add_child(rp)
	var rsc := ScrollContainer.new()
	rsc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	rp.add_child(rsc)
	_rec_rows = VBoxContainer.new()
	_rec_rows.add_theme_constant_override("separation", 4)
	_rec_rows.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	rsc.add_child(_rec_rows)
	Net.records_received.connect(func(mid, _sum):
		if mid == _mode:
			_fill_records())
	_goal = _label(16, UI.CREAM, true, 6)
	_goal.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_goal.max_lines_visible = 3
	lv.add_child(_goal)
	_score = _label(15, UI.CREAM, false, 5)
	_score.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_score.max_lines_visible = 2
	lv.add_child(_score)
	var mr := HBoxContainer.new()
	lv.add_child(mr)
	_more_btn = _button("MORE: HOW TO PLAY & RECORDS", UI.BLUE, Color.WHITE, 14)
	_more_btn.name = "More"
	_more_btn.pressed.connect(_toggle_more)
	mr.add_child(_more_btn)


func _build_right(mid: HBoxContainer) -> void:
	var rp := _panel(DARK, 10)
	rp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	mid.add_child(rp)
	var rv := VBoxContainer.new()
	rv.add_theme_constant_override("separation", 8)
	rp.add_child(rv)
	var tabs := HBoxContainer.new()
	tabs.add_theme_constant_override("separation", 6)
	rv.add_child(tabs)
	for k in [["controls", "CONTROLS"], ["settings", "SETTINGS"], ["teams", "TEAMS"]]:
		var b := _button(k[1], UI.PAPER, UI.INK, 14)
		b.name = "Tab" + k[1].capitalize()
		var id: String = k[0]
		b.pressed.connect(func(): _set_tab(id))
		tabs.add_child(b)
		_rtabs[id] = b
	var lbrb := _label(11, UI.MUTED, true)
	lbrb.name = "LbRb"
	lbrb.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	tabs.add_child(lbrb)
	# CONTROLS
	var cp := VBoxContainer.new()
	cp.size_flags_vertical = Control.SIZE_EXPAND_FILL
	cp.add_theme_constant_override("separation", 6)
	rv.add_child(cp)
	_pages["controls"] = cp
	var ch := HBoxContainer.new()
	cp.add_child(ch)
	var ct := _label(15, UI.YELLOW)
	ct.text = "CONTROLS"
	ct.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	ch.add_child(ct)
	_dev_btn = _button("KB+M ▸ PAD", UI.PAPER, UI.INK, 12)
	_dev_btn.pressed.connect(func():
		_preview_pad = not _preview_pad
		_ctl_sig = "")
	ch.add_child(_dev_btn)
	_controls = VBoxContainer.new()
	_controls.add_theme_constant_override("separation", 5)
	cp.add_child(_controls)
	# SETTINGS
	var sp := VBoxContainer.new()
	sp.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sp.add_theme_constant_override("separation", 6)
	rv.add_child(sp)
	_pages["settings"] = sp
	_rows_box = VBoxContainer.new()
	_rows_box.add_theme_constant_override("separation", 6)
	sp.add_child(_rows_box)
	var sr := HBoxContainer.new()
	sr.add_theme_constant_override("separation", 8)
	sp.add_child(sr)
	_more_opts = _button("MORE OPTIONS", UI.PAPER, UI.INK, 13)
	_more_opts.pressed.connect(func():
		_show_adv = not _show_adv
		_rows_sig = "")
	sr.add_child(_more_opts)
	_reset = _button("RESET", UI.ORANGE, UI.INK, 13)
	_reset.name = "Reset"
	_reset.pressed.connect(func(): _send("reset"))
	sr.add_child(_reset)
	_sug = HBoxContainer.new()
	_sug.add_theme_constant_override("separation", 6)
	sp.add_child(_sug)
	var gap := Control.new()
	gap.size_flags_vertical = Control.SIZE_EXPAND_FILL
	sp.add_child(gap)
	_help = _label(13, UI.MUTED, false)
	_help.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	sp.add_child(_help)
	# TEAMS
	_teams = HBoxContainer.new()
	_teams.add_theme_constant_override("separation", 12)
	_teams.size_flags_vertical = Control.SIZE_EXPAND_FILL
	rv.add_child(_teams)
	_pages["teams"] = _teams
	_set_tab("controls")


func _build_bar(v: VBoxContainer) -> void:
	var bar := _panel(DARK, 8)
	bar.custom_minimum_size.y = 86
	v.add_child(bar)
	var bh := HBoxContainer.new()
	bh.add_theme_constant_override("separation", 10)
	bar.add_child(bh)
	var al := _label(18, UI.YELLOW, true, 6)
	al.text = "ALL\nREADY?"
	al.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	bh.add_child(al)
	_faces = HBoxContainer.new()
	_faces.add_theme_constant_override("separation", 6)
	_faces.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	bh.add_child(_faces)
	_b_practice = _button("PRACTICE", UI.ORANGE, UI.INK, 16)   # (away from READY: a misclick raises a banner for everyone)
	_b_practice.name = "Practice"
	_b_practice.custom_minimum_size = Vector2(120, 44)
	_b_practice.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_b_practice.pressed.connect(func(): _send("practice"))
	_no_keys(_b_practice)
	bh.add_child(_b_practice)
	var cv := VBoxContainer.new()
	cv.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	cv.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	cv.alignment = BoxContainer.ALIGNMENT_CENTER
	bh.add_child(cv)
	_count = _label(17, UI.CREAM, true, 5)
	cv.add_child(_count)
	_soon = _chip("STARTING IN 20", UI.YELLOW, UI.INK, 14)
	_soon.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	cv.add_child(_soon)
	_pv = HBoxContainer.new()
	_pv.add_theme_constant_override("separation", 6)
	_pv.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	bh.add_child(_pv)
	_pv_l = _label(15, UI.YELLOW, true, 5)
	_pv.add_child(_pv_l)
	_pv_yes = _button("YES", UI.GREEN, Color.WHITE, 15)
	_pv_yes.name = "PracticeYes"
	_pv_yes.pressed.connect(func(): _send("practice_yes"))
	_no_keys(_pv_yes)
	_pv.add_child(_pv_yes)
	_pv_no = _button("NO", UI.RED, Color.WHITE, 15)
	_pv_no.name = "PracticeNo"
	_pv_no.pressed.connect(func(): _send("practice_no"))
	_no_keys(_pv_no)
	_pv.add_child(_pv_no)
	_b_hold = _button("HOLD", UI.RED, Color.WHITE, 18)
	_b_hold.name = "Hold"
	_b_hold.custom_minimum_size = Vector2(110, 52)
	_b_hold.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_b_hold.pressed.connect(func(): _send("hold"))
	_no_keys(_b_hold)
	bh.add_child(_b_hold)
	_b_start = _button("START", UI.BLUE, Color.WHITE, 18)
	_b_start.name = "Start"
	_b_start.custom_minimum_size = Vector2(110, 52)
	_b_start.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_b_start.pressed.connect(func(): _send("start"))
	_no_keys(_b_start)
	bh.add_child(_b_start)
	_b_ready = _button("READY", UI.GREEN, Color.WHITE, 20)
	_b_ready.name = "Ready"
	_b_ready.custom_minimum_size = Vector2(170, 56)
	_b_ready.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_b_ready.pressed.connect(func(): _send("ready"))
	_no_keys(_b_ready)
	bh.add_child(_b_ready)


func _build_take() -> void:
	_take = _panel(UI.CREAM, 12, 3, UI.INK)
	_take.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	_take.offset_left = -190
	_take.offset_right = 190
	_take.offset_top = -60
	_take.offset_bottom = 60
	_take.visible = false
	screen.add_child(_take)
	var tv := VBoxContainer.new()
	tv.add_theme_constant_override("separation", 8)
	_take.add_child(tv)
	var tl := _label(18, UI.INK)
	tl.text = "HOST IS AWAY"
	tl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	tv.add_child(tl)
	var tb := _button("TAKE OVER SETTINGS", UI.GREEN, Color.WHITE, 16)
	tb.name = "TakeOver"
	tb.pressed.connect(func():
		_send("take_over")
		_take.visible = false)
	tv.add_child(tb)
	var nb := _button("NO THANKS", UI.PAPER, UI.INK, 14)
	nb.pressed.connect(func(): _take.visible = false)
	tv.add_child(nb)


func _build_big() -> void:
	_big = VBoxContainer.new()
	_big.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_big.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	_big.offset_left = -320
	_big.offset_right = 320
	_big.offset_top = -150
	_big.offset_bottom = 10
	_big.add_theme_constant_override("separation", -10)
	add_child(_big)
	_big_l = _label(34, UI.CREAM, true, 12)
	_big_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_big.add_child(_big_l)
	_big_n = _label(110, UI.YELLOW, true, 22)
	_big_n.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_big.add_child(_big_n)
	_big.visible = false


func _build_practice() -> void:
	var pc := VBoxContainer.new()
	pc.name = "PracticeBadge"
	pc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pc.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
	pc.offset_left = -500
	pc.offset_right = 500
	pc.offset_top = 128   # (under the game's own clock and Paintball's twist chips)
	pc.offset_bottom = 208
	pc.add_theme_constant_override("separation", 6)
	add_child(pc)
	_prow = HBoxContainer.new()
	_prow.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_prow.alignment = BoxContainer.ALIGNMENT_CENTER
	_prow.add_theme_constant_override("separation", 10)
	pc.add_child(_prow)
	var kc := CenterContainer.new()
	kc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pc.add_child(kc)
	var kb := PanelContainer.new()
	kb.mouse_filter = Control.MOUSE_FILTER_IGNORE
	kb.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.78), 10, 0, 0), 10, 3))
	kc.add_child(kb)
	_pkeys = HBoxContainer.new()
	_pkeys.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_pkeys.add_theme_constant_override("separation", 16)
	kb.add_child(_pkeys)


# ------------------------------------------------------------------ showing

func _me() -> int:
	return Net.my_id() if multiplayer.has_multiplayer_peer() else 1


func _editor() -> bool:
	return Net.i_am_host() or (int(_h.get("acting", 0)) != 0 and int(_h.get("acting", 0)) == _me())


func _game():
	return get_node_or_null("/root/Main/Game")


func _send(what: String) -> void:
	var g = _game()
	if g != null:
		g.pregame_local(what)


## From hud.set_hud: the whole HUD dictionary (shows / hides itself).
func show_hud(h: Dictionary) -> void:
	if Net.lab == "prematch_settings_client" and h.has("prematch"):   # (scripts/prematch_settings_lab.gd: a real client)
		preload("res://scripts/prematch_settings_lab.gd").client_tick(h)
	var on := h.has("prematch")
	var prac: bool = not on and h.get("practice") is Dictionary
	visible = on or prac
	screen.visible = on
	_prow.get_parent().visible = prac
	if on:
		_h = h.prematch
		_show_screen(h)
	else:
		_h = {}
		_take.visible = false
		if prac:
			_show_practice(h.practice)
		else:
			_big.visible = false
	if on and not _was_on:
		_opened()
	if hud != null and on != _was_on:   # (the screen covers every mode's own HUD layers: the minimap, the MOBA bar...)
		hud.layer = 20 if on else 1
	_was_on = on


## The screen just came up: the first tab, focus for a pad.
func _opened() -> void:
	_more.visible = false
	_set_left("play")
	if Controls.using_pad and _b_ready.visible:
		_b_ready.grab_focus.call_deferred()


func _show_screen(h: Dictionary) -> void:
	var g = _game()
	var mid: String = g.mode_id if g != null else ""
	if mid != _mode:
		_mode = mid
		_clip_sig = ""
		_ctl_sig = ""
		_rows_sig = ""
		_teams_sig = ""
		_show_adv = false
		_set_bg(mid)
		_rec_level = "?"
		_ask_records()
	var pm: Dictionary = _h
	var me := _me()
	var spect := Net.spectating
	_title.text = str(h.get("title", "")).to_upper()
	_tags.text = _tags_for(mid)
	var t := int(pm.get("t", 0))
	_clock.text = "%d:%02d" % [t / 60, t % 60]
	var acting := int(pm.get("acting", 0))
	_acting.visible = acting != 0
	if acting != 0:
		(_acting.get_child(0) as Label).text = "SETTINGS: %s (HOST AWAY)" % str(Net.players.get(acting, {}).get("name", "?")).to_upper()
	# left
	var card := Intros.card(mid)
	var vals: Dictionary = pm.get("set", {}).get("s", {})
	_goal.text = "★  " + _fill(str(card.get("goal", "")), vals)
	_score.text = "●  " + _fill(score_line(card), vals)
	_tab_map.visible = map_tab(mid)
	if not _tab_map.visible and _left_view == "map":
		_set_left("play")
	_show_clip(mid, pm)
	_ask_records()
	# right
	_rtabs.teams.visible = pm.has("teams")
	if _rtab == "teams" and not pm.has("teams"):
		_set_tab("controls")
	(_rtabs.controls.get_parent().get_node("LbRb") as Label).text = "LB / RB" if Controls.using_pad else ""
	_show_controls(mid)
	_show_settings(mid, pm)
	_show_set_tags(mid, pm)
	if pm.has("teams"):
		_show_teams(pm.teams)
	# the take-over offer
	var offer: bool = (pm.get("take", []) as Array).has(me) and not spect
	if offer and not _take.visible:
		_take.visible = true
	elif not offer:
		_take.visible = false
	# the ready bar
	_show_faces(pm)
	var ready: Array = pm.get("ready", [])
	var people: Array = pm.get("people", [])
	var n_ready := people.filter(func(p): return ready.has(p)).size()
	_count.text = "%d / %d ready" % [n_ready, people.size()]
	var go := int(pm.get("go", -1))
	var pin := int(pm.get("pin", -1))
	_soon.visible = bool(pm.get("most", false)) and go < 0 and pin < 0
	(_soon.get_child(0) as Label).text = "STARTING IN %d" % t
	var pv: Dictionary = pm.get("pv", {})
	_pv.visible = not pv.is_empty()
	if not pv.is_empty():
		var by := str(Net.players.get(int(pv.get("by", 0)), {}).get("name", "?")).to_upper()
		_pv_l.text = "%s WANTS PRACTICE  %d/%d  ·  %d" % [by, (pv.get("yes", []) as Array).size(), people.size(), int(pv.get("t", 0))]
		var voted_yes: bool = (pv.get("yes", []) as Array).has(me)
		var voted_no: bool = (pv.get("no", []) as Array).has(me)
		_pv_yes.visible = not spect and not voted_yes
		_pv_no.visible = not spect and not voted_no
	var host := Net.i_am_host()
	var i_ready := ready.has(me)
	_b_ready.visible = not spect
	_b_ready.text = ("UNREADY  [%s]" if i_ready else "READY  [%s]") % hud.cap_of("vote") if hud != null else "READY"
	UI.paint(_b_ready, UI.PAPER if i_ready else UI.GREEN, UI.INK if i_ready else Color.WHITE, 19)
	_b_start.visible = host and not spect
	_b_practice.visible = not spect and bool(pm.get("offer", true)) and pv.is_empty() and pin < 0 \
		and (host or not bool(pm.get("pv_used", false)))
	_b_hold.visible = not spect and go >= 0 and str(pm.get("why", "")) == "auto"
	_b_practice.text = "PRACTICE" if host else "VOTE PRACTICE"
	# MATCH IN / PRACTICE IN
	var was := _big.visible
	var txt := ""
	if pin >= 0:
		_big_l.text = "PRACTICE IN"
		txt = str(maxi(pin, 1))
	elif go >= 0:
		_big_l.text = "STARTING IN" if str(pm.get("why", "")) == "auto" else "MATCH IN"
		txt = str(maxi(go, 1))
	_big.visible = txt != ""
	if txt != "" and (txt != _big_n.text or not was):
		_big_n.text = txt
		Audio.ui("click")


func _tags_for(id: String) -> String:
	var L = load("res://scripts/modes/lobby.gd")
	var r: Array = L.players_of(id)
	var ty := str(L.type_of(id))
	if ty == "":
		ty = str(Registry.meta(id).get("type", ""))
	var parts: Array = [ty.to_upper(), str(L.length_of(id)), "%d-%d" % [int(r[0]), int(r[1])]]
	return "  ·  ".join(PackedStringArray(parts.filter(func(p): return p != "")))


## {rounds}-style tokens from the settings ({rounds} -> the ROUNDS row's label), then the key tokens.
func _fill(text: String, vals: Dictionary) -> String:
	for k in vals:
		if "{%s}" % k in text:
			var r := S.row(_mode, str(k))
			text = text.replace("{%s}" % k, S.label_of(_mode, r, vals[k]) if not r.is_empty() else str(vals[k]))
	return hud._fill(text) if hud != null else text


## The scoring line: the card's "score", else the how line that says how you win, else the first.
static func score_line(card: Dictionary) -> String:
	if card.has("score"):
		return str(card.score)
	var how: Array = card.get("how", [])
	for w in ["Best of", "wins", "Most ", "points", "Ends when", "Last "]:
		for l in how:
			if str(l).contains(w):
				return str(l)
	return str(how[0]) if not how.is_empty() else ""


## THE MAP tab: only where it adds something (kart: the cup / track flipbook; map-vote modes: the map picture).
static func map_tab(id: String) -> bool:
	return MapVote.has_maps(id)


func _set_left(which: String) -> void:
	_left_view = which
	UI.paint(_tab_play, UI.YELLOW if which == "play" else UI.PAPER, UI.INK, 14)
	UI.paint(_tab_map, UI.YELLOW if which == "map" else UI.PAPER, UI.INK, 14)
	_clip_sig = ""


func _set_tab(which: String) -> void:
	_rtab = which
	for k in _rtabs:
		UI.paint(_rtabs[k], UI.YELLOW if k == which else UI.PAPER, UI.INK, 14)
		_pages[k].visible = k == which
	_link_focus()


## Pad / arrows: up from the ready bar goes to the open tab's first settings row (or the tab button).
func _link_focus() -> void:
	if _b_ready == null:
		return
	var up: Control = _rtabs.get(_rtab)
	if _rtab == "settings" and _rows_box != null and _rows_box.get_child_count() > 0:
		for rid in _rows:
			up = _rows[rid].btn
			break
	if up == null:
		return
	for b in [_b_ready, _b_start, _b_practice]:
		if b != null and b.is_inside_tree() and up.is_inside_tree():
			b.focus_neighbor_top = b.get_path_to(up)


func _toggle_more() -> void:
	_more.visible = not _more.visible
	if _more.visible:
		var card := Intros.card(_mode)
		var lines: Array = []
		for l in card.get("how", []):
			lines.append("•  " + _fill(str(l), _h.get("set", {}).get("s", {})))
		if card.has("tip"):
			lines.append("\nTIP  " + _fill(str(card.tip), {}))
		_more_how.text = "\n".join(PackedStringArray(lines))
		_ask_records(true)
	_more_btn.text = "BACK TO THE CLIP" if _more.visible else "MORE: HOW TO PLAY & RECORDS"


var _rec_level := "?"


## Ask the server for this game's records (scripts/records.gd via Net.request_records). Kart: the selected
## track (my MAP pick, else the vote's leader; a cup or ROTATION has no single track: "") as the level, so its
## per-track race times show.
func _ask_records(force := false) -> void:
	if _mode == "" or not multiplayer.has_multiplayer_peer():
		return
	var level := _records_level()
	if level == _rec_level and not force:
		return
	_rec_level = level
	Net.request_records(_mode, level)
	_fill_records()


func _records_level() -> String:
	if _mode != "kart":
		return ""
	var mv: Dictionary = _h.get("maps", {})
	var pick := str(mv.get("v", {}).get(_me(), mv.get("v", {}).get(str(_me()), "")))
	if pick == "":
		pick = str(mv.get("lead", mv.get("cur", "")))
	var KartRace = load("res://scripts/modes/kart_race.gd")
	return pick if KartRace.TRACK_IDS.has(pick) else ""


## The RECORDS panel from the last summary the server sent (Net.records[mode]).
func _fill_records() -> void:
	for c in _rec_rows.get_children():
		_rec_rows.remove_child(c)
		c.queue_free()
	var head := _label(15, UI.YELLOW)
	head.text = "RECORDS"
	_rec_rows.add_child(head)
	var rec: Dictionary = Net.records.get(_mode, {})
	if rec.is_empty():
		_rec_rows.add_child(_rec_line("", "—"))
		return
	_rec_rows.add_child(_rec_head("YOURS"))
	var mine: Array = rec.get("personal", [])
	if mine.is_empty():
		_rec_rows.add_child(_rec_line("", "—"))
	for st in mine:
		var v := str(st.get("value", ""))
		if str(st.get("note", "")) != "":
			v += "  " + str(st.note)
		if int(st.get("rank", 0)) > 0:
			v += "  #%d" % int(st.rank)
		_rec_rows.add_child(_rec_line(str(st.get("label", "")), v))
	for tb in rec.get("server", []):
		_rec_rows.add_child(_rec_head("SERVER: " + str(tb.get("label", "")).to_upper()))
		var rows: Array = tb.get("rows", [])
		for r in rows.slice(0, 3):
			var l := _rec_line("%d. %s" % [int(r.get("rank", 0)), str(r.get("name", ""))], str(r.get("value", "")) + ("  " + str(r.note) if str(r.get("note", "")) != "" else ""))
			if bool(r.get("you", false)):
				l.modulate = UI.YELLOW
			_rec_rows.add_child(l)
		if rows.is_empty():
			_rec_rows.add_child(_rec_line("", "—"))
	_rec_rows.add_child(_rec_head("LAST MATCH " + str(rec.get("last_mvp", {}).get("label", "MVP"))))
	var mvp: Dictionary = rec.get("last_mvp", {})
	if mvp.is_empty():
		_rec_rows.add_child(_rec_line("", "—"))
	else:
		_rec_rows.add_child(_rec_line(str(mvp.get("name", "")), "%s  %s" % [str(mvp.get("value", "")), str(mvp.get("ago", ""))]))


func _rec_head(t: String) -> Label:
	var a := _label(11, UI.MUTED)
	a.text = t
	return a


func _rec_line(name: String, value: String) -> HBoxContainer:
	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 8)
	var a := _label(13, UI.CREAM, false)
	a.text = name
	a.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	a.clip_text = true
	h.add_child(a)
	var b := _label(13, UI.CREAM)
	b.text = value
	h.add_child(b)
	return h


# ------------------------------------------------------------------ background and the clip

func _set_bg(id: String) -> void:
	if id == _bg_id:
		return
	_bg_id = id
	_bg.texture = blurred(picture(id))


## The vote tile's picture (vote_menu.gd's paths).
static func picture(id: String) -> Texture2D:
	for path in ["res://ui/levels/%s.png" % id, "res://ui/levels/%s.png" % ("ltw" if id in ["tltw", "towers"] else id), Registry.picture_path(id)]:
		if ResourceLoader.exists(path):
			var t = load(path)
			if t is Texture2D:
				return t
	return null


## Blurred: shrunk to a few dozen pixels and scaled back up (once per mode, on the client).
static func blurred(t: Texture2D) -> Texture2D:
	if t == null:
		return null
	var img := t.get_image()
	if img == null or img.is_empty():
		return t
	img = img.duplicate()
	if img.is_compressed():
		img.decompress()
	img.resize(40, 22, Image.INTERPOLATE_BILINEAR)
	img.resize(320, 180, Image.INTERPOLATE_CUBIC)
	return ImageTexture.create_from_image(img)


## HOW IT PLAYS: the gameplay clip (ui/clips/<mode>_play.jpg) or the still picture; THE MAP: the voted map.
func _show_clip(id: String, pm: Dictionary) -> void:
	var sig := _left_view
	var mv: Dictionary = pm.get("maps", {})
	var pick := ""
	if _left_view == "map":
		pick = str(mv.get("v", {}).get(_me(), mv.get("v", {}).get(str(_me()), "")))
		if pick == "":
			pick = str(mv.get("lead", mv.get("cur", "")))
		if pick == "" or pick == "rotation":
			pick = str(pm.get("set", {}).get("v", {}).get("map", ""))
		sig += ":" + pick
	if sig == _clip_sig:
		return
	_clip_sig = sig
	_map_pic.visible = false
	_clip.visible = true
	_clip_soon.visible = false
	if _left_view == "play":
		if LevelClip.has_clip(id, "play"):
			_clip.show_level(id, "play")
		else:
			_clip.show_still(picture(id))
			_clip_soon.visible = true
		return
	if id == "kart":   # the cup's four tracks in turn, or one track (RANDOM / ROTATION: every cup)
		var levels: Array = []
		for c in mv.get("c", []):
			if str(c.id) == pick or pick in ["random", "rotation", ""]:
				levels += c.get("clip", ["kart", []])[1]
		if levels.is_empty() and pick != "":
			levels = [pick]
		_clip.show_levels("kart", levels)
		return
	var pic: Texture2D = null   # paintball (and other map-vote modes): the map's picture
	for c in mv.get("c", []):
		if str(c.id) == pick and ResourceLoader.exists(str(c.pic)):
			pic = load(str(c.pic))
	if pic == null and ResourceLoader.exists("res://ui/levels/%s_%s.png" % [id, pick]):
		pic = load("res://ui/levels/%s_%s.png" % [id, pick])
	_clip.visible = false
	_map_pic.visible = true
	_map_pic.texture = pic if pic != null else picture(id)


# ------------------------------------------------------------------ CONTROLS

## The CONTROLS rows: [[token, action], ...] from the card's "controls" (pad: "controls_pad" if any), else
## read from the card's lines: each {token} and the words after it (the card's own wording), plus Move.
static func controls_rows(card: Dictionary, pad: bool) -> Array:
	if pad and card.has("controls_pad"):
		return card.controls_pad
	if card.has("controls"):
		return card.controls
	var out: Array = [["{move}", "Move"]]
	var seen := {"{move}": true}
	var re := RegEx.create_from_string("(\\{[a-z_]+(?:\\|[a-z_]+)?\\})([^{.,;:!?()]*)")
	var src: Array = [str(card.get("goal", ""))] + card.get("how", []) + [str(card.get("tip", ""))]
	var names := {"{grab}": "Grab", "{slap}": "Slap / throw", "{use}": "Use", "{jump}": "Jump", "{sprint}": "Sprint",
		"{drive}": "Drive", "{reload}": "Reload", "{crouch}": "Crouch", "{rotate}": "Rotate", "{brake}": "Brake"}
	for line in src:
		for m in re.search_all(str(line)):
			var tok := m.get_string(1)
			if seen.has(tok) or tok in ["{vote}", "{scores}", "{menu}", "{camera}", "{zoom}", "{choose}", "{aim}", "{talk}", "{chat}"]:
				continue
			var words: Array = Array(m.get_string(2).strip_edges().split(" ", false))
			while not words.is_empty() and str(words[0]).to_lower() in ["to", "and", "or", "then", "=", "-"]:
				words.pop_front()
			words = words.slice(0, 4)
			while not words.is_empty() and str(words[-1]).to_lower() in ["to", "it", "the", "a", "an", "and", "or", "your", "on", "in", "at", "of", "for"]:
				words.pop_back()
			var act := " ".join(PackedStringArray(words)).strip_edges()
			if act == "" or act.length() > 26 or str(words[0]).to_lower() in ["by", "on", "at", "near", "in", "back", "from", "with", "over", "a", "the"]:
				act = names.get(tok, tok.trim_prefix("{").trim_suffix("}").capitalize())
			seen[tok] = true
			out.append([tok, act.substr(0, 1).to_upper() + act.substr(1)])
			if out.size() >= 8:
				return out
	return out


func _show_controls(id: String) -> void:
	var pad: bool = Controls.using_pad != _preview_pad
	var sig := id + str(pad)
	if sig == _ctl_sig or hud == null:
		return
	_ctl_sig = sig
	_dev_btn.text = ("PAD ▸ KB+M" if pad else "KB+M ▸ PAD")
	for c in _controls.get_children():
		_controls.remove_child(c)
		c.queue_free()
	var was: bool = Controls.using_pad
	Controls.using_pad = pad   # (preview the other device's glyphs; put back below, same frame)
	for r in controls_rows(Intros.card(id), pad):
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 10)
		_controls.add_child(row)
		var keys := HBoxContainer.new()
		keys.custom_minimum_size.x = 150
		keys.alignment = BoxContainer.ALIGNMENT_END
		row.add_child(keys)
		hud.fill_chips(keys, hud.fill_prompt(str(r[0])), 15)
		for chip in keys.get_children():   # (only the key caps: the action has its own column)
			for k in chip.get_children():
				if k is Label:
					k.visible = false
		var a := _label(16, UI.CREAM)
		a.text = str(r[1])
		row.add_child(a)
	Controls.using_pad = was


# ------------------------------------------------------------------ SETTINGS

func _show_settings(id: String, pm: Dictionary) -> void:
	var st: Dictionary = pm.get("set", {})
	var vals: Dictionary = st.get("v", {})
	var editor := _editor()
	var rows: Array = S.schema(id)
	var shown: Array = rows.filter(func(r): return S.shown(r, vals) and (_show_adv or not bool(r.advanced)))
	var sig := str(shown.map(func(r): return r.id)) + str(editor)
	if sig != _rows_sig:
		_rows_sig = sig
		_rows.clear()
		for c in _rows_box.get_children():
			_rows_box.remove_child(c)
			c.queue_free()
		for r in shown:
			_make_row(r, editor)
		_link_focus.call_deferred()
	_more_opts.visible = rows.any(func(r): return bool(r.advanced))
	_more_opts.text = "FEWER OPTIONS" if _show_adv else "MORE OPTIONS"
	_reset.visible = editor
	var flash: Dictionary = st.get("flash", {})
	var np := int(st.get("np", 0))
	var mv: Dictionary = pm.get("maps", {})
	var me := _me()
	for rid in _rows:
		var k: Dictionary = _rows[rid]
		var r := S.row(id, rid)
		var txt := ""
		var side := ""
		if str(r.type) == "map" and not mv.is_empty():
			var mine := str(mv.get("v", {}).get(me, mv.get("v", {}).get(str(me), "")))
			var lead := str(mv.get("lead", ""))
			txt = S.label_of(id, r, mine if mine != "" else lead)
			var n := int(mv.get("n", {}).get(lead, 0))
			if str(mv.get("lock", "")) != "":
				side = "LOCKED: " + S.label_of(id, r, lead)
			elif n > 0:
				side = "LEADS: %s  ·  %d" % [S.label_of(id, r, lead), n]
			if mine != "":
				txt += "  (YOU)"
			if k.lock != null:
				k.lock.text = "UNLOCK" if str(mv.get("lock", "")) != "" else "LOCK"
		else:
			var v = vals.get(rid, r.default)
			txt = S.label_of(id, r, v)
			if str(r.id) == "bots" and str(v) == "yard":
				txt += " (%s)" % str(Net.bots_mode).to_upper()
			var why := S.fit_reason(id, r, v, np)
			if why != "":
				side = why
		if flash.has(rid):
			side = str(flash[rid]) if str(flash[rid]) != "" else "CHANGED"
		var b: Button = k.btn
		b.text = ("◀  %s  ▶" % txt) if (editor or bool(r.votable)) else txt
		UI.paint(b, UI.YELLOW if flash.has(rid) else (UI.CREAM if editor or bool(r.votable) else DARK2), UI.INK if flash.has(rid) or editor or bool(r.votable) else UI.CREAM, 15)
		(k.side as Label).text = side
	# suggestions (the host's panel)
	var sug: Array = pm.get("sug", [])
	var ssig := str(sug) + str(editor)
	if ssig != _sug_sig:
		_sug_sig = ssig
		for c in _sug.get_children():
			_sug.remove_child(c)
			c.queue_free()
		if editor:
			for s in sug:
				var r := S.row(id, str(s.row))
				if r.is_empty():
					continue
				var who := str(Net.players.get(int(s.pid), {}).get("name", "?")).to_upper()
				_sug.add_child(_chip("%s WANTS %s: %s" % [who, str(r.label), S.label_of(id, r, s.value)], UI.ORANGE, UI.INK, 12))


func _make_row(r: Dictionary, editor: bool) -> void:
	var rid := str(r.id)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	_rows_box.add_child(row)
	var l := _label(15, UI.CREAM)
	l.text = str(r.label)
	l.custom_minimum_size.x = 92
	l.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(l)
	var b := _button("", UI.CREAM, UI.INK, 15)
	b.name = "Row_" + rid
	b.custom_minimum_size = Vector2(210, 34)
	b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	b.size_flags_stretch_ratio = 1.4
	b.clip_text = true
	row.add_child(b)
	b.gui_input.connect(func(e): _row_input(b, rid, e))
	b.focus_entered.connect(func(): _help.text = str(r.help))
	b.mouse_entered.connect(func(): _help.text = str(r.help))
	var side := _label(12, UI.YELLOW)
	side.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	side.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	side.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	row.add_child(side)
	var lk = null
	if str(r.type) == "map" and editor:
		lk = _button("LOCK", UI.ORANGE, UI.INK, 12)
		lk.name = "Lock_" + rid
		lk.pressed.connect(func(): _send("lock:" + rid))
		row.add_child(lk)
	_rows[rid] = {"btn": b, "side": side, "lock": lk}


## A row: the mouse's left / right half steps back / on; a pad's left / right steps (A steps on).
func _row_input(b: Button, rid: String, e: InputEvent) -> void:
	var d := 0
	if e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
		d = -1 if e.position.x < b.size.x * 0.5 else 1
	elif e.is_action_pressed("ui_left"):
		d = -1
	elif e.is_action_pressed("ui_right"):
		d = 1
	elif e is InputEventJoypadButton and e.is_action_pressed("ui_accept"):
		d = 1
	if d == 0:
		return
	b.accept_event()
	step_row(rid, d)
	Audio.ui("click")


## Step a row: the host / acting host sets it, MAP is everyone's vote, anyone else suggests (scripts/prematch.gd).
func step_row(rid: String, d: int) -> void:
	var r := S.row(_mode, rid)
	if r.is_empty():
		return
	if str(r.type) == "map":
		_send("set:map:step%s" % ("+1" if d > 0 else "-1"))
		return
	var st: Dictionary = _h.get("set", {})
	var cur = st.get("v", {}).get(rid, r.default)
	var cs: Array = S.choices(_mode, r, int(st.get("np", 0)))
	if cs.is_empty():
		return
	var i := -1
	for k in cs.size():
		if S._same(cs[k][0], cur):
			i = k
	var nxt = null
	for k in range(1, cs.size() + 1):
		var c: Array = cs[posmod(i + d * k, cs.size())]
		if str(c[2]) == "":
			nxt = c[0]
			break
	if nxt == null:
		return
	_send(("set:%s:%s" if _editor() else "suggest:%s:%s") % [rid, str(nxt)])


## Title-bar tags for every setting that isn't its default ("BOTS: OFF"), and a badge on the SETTINGS tab when
## a row changes while you're on another tab.
func _show_set_tags(id: String, pm: Dictionary) -> void:
	var st: Dictionary = pm.get("set", {})
	var vals: Dictionary = st.get("v", {})
	var tags: Array = []
	for r in S.schema(id):
		var v = vals.get(str(r.id), r.default)
		if S.shown(r, vals) and not S._same(v, r.default):
			tags.append("%s: %s" % [str(r.label), S.label_of(id, r, v)])
	var sig := str(tags)
	if sig != str(_set_tags.get_meta("sig", "")):
		_set_tags.set_meta("sig", sig)
		for c in _set_tags.get_children():
			_set_tags.remove_child(c)
			c.queue_free()
		for tg in tags:
			_set_tags.add_child(_chip(tg, UI.YELLOW, UI.INK, 13))
	var flash: Dictionary = st.get("flash", {})
	for k in flash:
		if not _seen_flash.has(k) and _rtab != "settings":
			_badge = true
	_seen_flash = flash.duplicate()
	if _rtab == "settings":
		_badge = false
	var b: Button = _rtabs.settings
	var want := "SETTINGS  ●" if _badge else "SETTINGS"
	if b.text != want:
		b.text = want
		UI.paint(b, UI.YELLOW if _rtab == "settings" else (UI.ORANGE if _badge else UI.PAPER), UI.INK, 14)


# ------------------------------------------------------------------ TEAMS

func _show_teams(plan: Dictionary) -> void:
	var sig := str(plan) + str(Net.players.size())
	if sig == _teams_sig:
		return
	_teams_sig = sig
	for c in _teams.get_children():
		_teams.remove_child(c)
		c.queue_free()
	var names := ["RED", "BLUE"]
	var cols := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
	for t in 2:
		var col := VBoxContainer.new()
		col.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		col.add_theme_constant_override("separation", 4)
		_teams.add_child(col)
		col.add_child(_chip(names[t], cols[t], Color.WHITE, 16))
		for pid in plan:
			if int(plan[pid]) == t:
				var l := _label(15, UI.CREAM)
				l.text = str(Net.players.get(int(pid), {}).get("name", "?"))
				col.add_child(l)


# ------------------------------------------------------------------ portraits

func _show_faces(pm: Dictionary) -> void:
	var people: Array = pm.get("people", [])
	var bots: Array = pm.get("bots", [])
	var ready: Array = pm.get("ready", [])
	var sig := str(people) + str(bots)
	if sig != _faces_sig:
		_faces_sig = sig
		_face.clear()
		for c in _faces.get_children():
			_faces.remove_child(c)
			c.queue_free()
		for pid in people + bots:
			_face[pid] = _make_face(int(pid), bots.has(pid))
	for pid in _face:
		var f: Dictionary = _face[pid]
		var on: bool = ready.has(pid) or f.bot
		(f.panel as PanelContainer).add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.2, 0.17, 0.3) if not on else Color(0.16, 0.4, 0.26), 30, 4,
			0, UI.GREEN if on and not f.bot else (UI.MUTED if f.bot else Color(0.45, 0.42, 0.5))), 2, 2))
		f.panel.modulate = Color(1, 1, 1, 0.6) if f.bot else Color.WHITE


func _make_face(pid: int, bot: bool) -> Dictionary:
	var p := PanelContainer.new()
	p.mouse_filter = Control.MOUSE_FILTER_PASS
	var info: Dictionary = Net.players.get(pid, {})
	p.tooltip_text = str(info.get("name", "?"))
	_faces.add_child(p)
	var box := Control.new()
	box.custom_minimum_size = Vector2(54, 54)
	box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	p.add_child(box)
	var tex: Texture2D = null
	if not bot and _faces.get_child_count() <= 12:
		tex = Portrait.make(self, str(info.get("look", "")), info.get("outfit", {}), null, Vector2i(96, 96))
	if tex != null:
		var tr := TextureRect.new()
		tr.texture = tex
		tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		tr.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
		box.add_child(tr)
	else:
		var l := _label(20, UI.CREAM)
		var parts: Array = Array(str(info.get("name", "?")).split(" ", false))
		l.text = (str(parts[-1]).substr(0, 2) if bot and not parts.is_empty() else str(info.get("name", "?")).substr(0, 2)).to_upper()
		l.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		box.add_child(l)
	if bot:
		var tag := _chip("BOT", UI.MUTED, Color.WHITE, 10)
		tag.position = Vector2(8, 36)
		box.add_child(tag)
	var nm := _label(10, UI.CREAM, true, 4)
	nm.text = str(info.get("name", "")).substr(0, 8)
	nm.position = Vector2(0, -2)
	nm.custom_minimum_size.x = 54
	nm.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	if not bot:
		box.add_child(nm)
	return {"panel": p, "bot": bot}


# ------------------------------------------------------------------ input

func _unhandled_input(e: InputEvent) -> void:
	if not visible or not screen.visible or (hud != null and (hud._pause.visible or hud._settings != null)):
		return
	if e is InputEventJoypadButton and e.pressed and e.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
		var order: Array = ["controls", "settings"] + (["teams"] if _rtabs.teams.visible else [])
		var i := order.find(_rtab)
		_set_tab(order[posmod(i + (1 if e.button_index == JOY_BUTTON_RIGHT_SHOULDER else -1), order.size())])
		Audio.ui("click")
		get_viewport().set_input_as_handled()
	elif e.is_action_pressed("ui_cancel") and _more.visible:
		_toggle_more()
		get_viewport().set_input_as_handled()
	elif e.is_action_pressed("ui_cancel") and _take.visible:
		_take.visible = false
		get_viewport().set_input_as_handled()
	elif Controls.using_pad and get_viewport().gui_get_focus_owner() == null and (e.is_action_pressed("ui_down") or e.is_action_pressed("ui_up") or e.is_action_pressed("ui_left") or e.is_action_pressed("ui_right")):
		_b_ready.grab_focus()   # (a pad with nothing focused: start on READY)
		get_viewport().set_input_as_handled()


func _process(dt: float) -> void:
	if Net.lab == "prematch_net_client" and visible:   # (scripts/prematch_lab.gd: a real client)
		preload("res://scripts/prematch_lab.gd").client_tick(self, dt)
	elif Net.lab == "prematch_map_client" and visible:   # (scripts/map_vote_lab.gd: a real client votes)
		preload("res://scripts/map_vote_lab.gd").client_tick(self, dt)


# ------------------------------------------------------------------ practice warm-up

func _show_practice(p: Dictionary) -> void:
	var s := int(p.get("t", 0))
	var back := int(p.get("back", -1))
	var ep: Dictionary = p.get("ep", {})
	var bg := UI.RED if s <= 10 else (UI.YELLOW if s <= 60 else UI.ORANGE)
	var parts: Array = [["PRACTICE  %d:%02d" % [s / 60, s % 60], bg, UI.INK if bg == UI.YELLOW else Color.WHITE]]
	if not ep.is_empty():
		parts.append(["START?  %d/%d  ·  %d" % [int(ep.get("y", 0)), int(p.get("n", 0)), int(ep.get("t", 0))], UI.BLUE, Color.WHITE])
	var sig := str(parts)
	if sig != _prow_sig:
		_prow_sig = sig
		for c in _prow.get_children():
			_prow.remove_child(c)
			c.queue_free()
		for q in parts:
			_prow.add_child(_chip(q[0], q[1], q[2], 20))
	var me := _me()
	var voted: bool = (ep.get("yes", []) as Array).has(me)
	var go := int(p.get("go", -1))
	var keys: Array = []
	if back < 0 and go < 0:
		keys.append("{vote} " + ("Voted: start" if voted else ("Agree: start the match" if not ep.is_empty() else "Vote: start the match")))
	keys.append("{scores} How to play")
	var ks := " · ".join(PackedStringArray(keys)) + ("|pad" if Controls.using_pad else "")
	if ks != _pkeys_sig and hud != null:
		_pkeys_sig = ks
		hud.fill_chips(_pkeys, hud.fill_prompt(ks.get_slice("|", 0)), 17)
	var was := _big.visible
	_big.visible = back >= 0 or go >= 0
	if _big.visible:
		_big_l.text = "BACK TO SETTINGS IN" if back >= 0 else "MATCH IN"
		var txt := str(maxi(back if back >= 0 else go, 1))
		if txt != _big_n.text or not was:
			_big_n.text = txt
			Audio.ui("click")
