extends CanvasLayer
const Audio = preload("res://scripts/audio.gd")
const UI = preload("res://scripts/ui/theme.gd")
const Controls = preload("res://scripts/controls.gd")
const SettingsScript = preload("res://scripts/ui/settings.gd")
var _pause: Control
var _settings: Control = null
const Intros = preload("res://scripts/intros.gd")
var _intro: Control
var _intro_title: Label
var _intro_team: Label
var _intro_goal: Label
var _intro_steps: VBoxContainer
var _intro_tip: Label
var _intro_foot: Label
var _intro_id := ""
var _intro_manual := false
## In-game HUD. The server sends HUD dictionaries; this just draws them.

var _title: Label
var _timer: Label
var _lines: Label
var _center: Label
var _ann: Label
var _players: Label
var _hint: Label
var _results: CenterContainer
var _results_l: Label
var _ann_t := 0.0
var _esc_t := 0.0


func _ready() -> void:
	_title = _label(30, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_TOP)
	_title.offset_top = 8
	_timer = _label(42, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_TOP)
	_timer.offset_top = 44
	_lines = _label(22, HORIZONTAL_ALIGNMENT_LEFT, VERTICAL_ALIGNMENT_TOP)
	_lines.offset_left = 16
	_lines.offset_top = 12
	_center = _label(48, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_CENTER)
	_ann = _label(34, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_CENTER)
	_ann.offset_bottom = -260
	_players = _label(20, HORIZONTAL_ALIGNMENT_LEFT, VERTICAL_ALIGNMENT_BOTTOM)
	_players.offset_left = 16
	_players.offset_bottom = -12
	_hint = _label(16, HORIZONTAL_ALIGNMENT_RIGHT, VERTICAL_ALIGNMENT_BOTTOM)
	_hint.offset_right = -16
	_hint.offset_bottom = -12
	_hint.modulate = Color(1, 1, 1, 0.65)
	refresh_hint()

	_results = CenterContainer.new()
	_results.set_anchors_preset(Control.PRESET_FULL_RECT)
	_results.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_results)
	var panel := PanelContainer.new()
	_results.add_child(panel)
	var m := MarginContainer.new()
	for side in ["left", "right", "top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 30)
	panel.add_child(m)
	_results_l = Label.new()
	_results_l.add_theme_font_size_override("font_size", 26)
	_results_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	m.add_child(_results_l)
	_results.visible = false

	Net.players_updated.connect(_refresh_players)
	_refresh_players()
	_build_pause()
	_build_intro()
	if OS.get_cmdline_user_args().has("--open-pause"):   # screenshots
		_set_paused.call_deferred(true)


func refresh_hint() -> void:
	_hint.text = "Jump %s  |  Grab (hold) %s  |  Slap / throw %s  |  Use %s  |  Pause %s" % [
		Controls.text_for("jump").get_slice(" /", 0), Controls.text_for("grab").get_slice(" /", 0),
		Controls.text_for("slap").get_slice(" /", 0), Controls.text_for("use").get_slice(" /", 0), Controls.text_for("menu").get_slice(" /", 0)]


## Esc / Start: Resume, Settings, Leave. (Online, so the game keeps going underneath.)
func _build_pause() -> void:
	_pause = Control.new()
	_pause.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_pause.theme = UI.make()
	_pause.visible = false
	add_child(_pause)
	var dim := ColorRect.new()
	dim.color = Color(UI.INK, 0.45)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_pause.add_child(dim)
	var cc := CenterContainer.new()
	cc.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_pause.add_child(cc)
	var card := PanelContainer.new()
	var cs := UI.box(UI.CREAM, 22, 4, 8)
	for side in ["left", "right", "top", "bottom"]:
		cs.set("content_margin_" + side, 26)
	card.add_theme_stylebox_override("panel", cs)
	cc.add_child(card)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	v.custom_minimum_size = Vector2(320, 0)
	card.add_child(v)
	var t := Label.new()
	t.text = "PAUSED"
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	t.add_theme_font_override("font", UI.bold())
	t.add_theme_font_size_override("font_size", 32)
	v.add_child(t)
	var sub := Label.new()
	sub.text = "(it's online: the game keeps going)"
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	sub.add_theme_font_size_override("font_size", 13)
	sub.add_theme_color_override("font_color", UI.MUTED)
	v.add_child(sub)
	var specs := [["Resume", UI.GREEN, func(): _set_paused(false)],
		["How to play", UI.YELLOW, func():
			_set_paused(false)
			show_how_to_play()],
		["Settings", UI.BLUE, func():
			_settings = SettingsScript.open(self)
			_settings.closed.connect(func():
				_settings = null
				refresh_hint()
				_pause.find_child("Resume", true, false).grab_focus.call_deferred())],
		["Leave lobby", UI.RED, func(): get_node("/root/Main").leave()]]
	for sp in specs:
		var b := Button.new()
		b.text = sp[0]
		b.name = sp[0].replace(" ", "")
		b.custom_minimum_size = Vector2(0, 46)
		UI.paint(b, sp[1], UI.INK if sp[1] == UI.YELLOW else Color.WHITE, 19)
		b.pressed.connect(sp[2])
		b.pressed.connect(func(): Audio.ui("click"))
		v.add_child(b)


func _set_paused(on: bool) -> void:
	_pause.visible = on
	if on:
		_pause.find_child("Resume", true, false).grab_focus.call_deferred()


## True while a menu is open: the game sends no movement then.
func blocking() -> bool:
	return _pause.visible or _settings != null or (_intro.visible and _intro_manual)


# ------------------------------------------------------------------ how-to-play card

func _key(action: String) -> String:
	var kb := Controls.text_for(action).get_slice(" /", 0)
	var pad := Controls.text_for(action, true).get_slice(" /", 0)
	return "%s (%s)" % [kb, pad] if pad != "" else kb


func _fill(text: String) -> String:
	for a in ["grab", "slap", "use", "jump"]:
		text = text.replace("{%s}" % a, _key(a))
	return text


func _build_intro() -> void:
	_intro = CenterContainer.new()
	_intro.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_intro.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_intro.theme = UI.make()
	_intro.visible = false
	add_child(_intro)
	var card := PanelContainer.new()
	var cs := UI.box(UI.CREAM, 22, 4, 8)
	for side in ["left", "right"]:
		cs.set("content_margin_" + side, 30)
	cs.content_margin_top = 22
	cs.content_margin_bottom = 22
	card.add_theme_stylebox_override("panel", cs)
	card.custom_minimum_size = Vector2(760, 0)
	_intro.add_child(card)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	card.add_child(v)
	var top := HBoxContainer.new()
	top.add_theme_constant_override("separation", 14)
	v.add_child(top)
	_intro_title = Label.new()
	_intro_title.add_theme_font_override("font", UI.bold())
	_intro_title.add_theme_font_size_override("font_size", 40)
	_intro_title.add_theme_color_override("font_color", UI.INK)
	_intro_title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	top.add_child(_intro_title)
	var tp := PanelContainer.new()
	var tps := UI.box(UI.BLUE, 10, 3, 0)
	tps.content_margin_left = 12
	tps.content_margin_right = 12
	tps.content_margin_top = 3
	tps.content_margin_bottom = 3
	tp.add_theme_stylebox_override("panel", tps)
	tp.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	top.add_child(tp)
	_intro_team = Label.new()
	_intro_team.add_theme_font_override("font", UI.bold())
	_intro_team.add_theme_font_size_override("font_size", 16)
	_intro_team.add_theme_color_override("font_color", Color.WHITE)
	tp.add_child(_intro_team)
	_intro_goal = Label.new()
	_intro_goal.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_intro_goal.add_theme_font_override("font", UI.bold())
	_intro_goal.add_theme_font_size_override("font_size", 22)
	_intro_goal.add_theme_color_override("font_color", UI.INK)
	v.add_child(_intro_goal)
	_intro_steps = VBoxContainer.new()
	_intro_steps.add_theme_constant_override("separation", 8)
	v.add_child(_intro_steps)
	var tip := PanelContainer.new()
	var tts := UI.box(UI.RED, 12, 3, 4)
	tts.content_margin_left = 14
	tts.content_margin_right = 14
	tts.content_margin_top = 8
	tts.content_margin_bottom = 8
	tip.add_theme_stylebox_override("panel", tts)
	v.add_child(tip)
	_intro_tip = Label.new()
	_intro_tip.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_intro_tip.add_theme_font_override("font", UI.bold())
	_intro_tip.add_theme_font_size_override("font_size", 17)
	_intro_tip.add_theme_color_override("font_color", Color.WHITE)
	tip.add_child(_intro_tip)
	_intro_foot = Label.new()
	_intro_foot.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_intro_foot.add_theme_font_override("font", UI.bold())
	_intro_foot.add_theme_font_size_override("font_size", 17)
	_intro_foot.add_theme_color_override("font_color", UI.MUTED)
	v.add_child(_intro_foot)


func _show_intro(id: String, title: String) -> void:
	if not Intros.CARDS.has(id):
		return
	var was := _intro.visible
	_intro.visible = true
	if id == _intro_id and was:
		return
	_intro_id = id
	var c: Dictionary = Intros.CARDS[id]
	_intro_title.text = title
	_intro_team.text = str(c.get("team", "")).to_upper()
	_intro_goal.text = _fill(str(c.goal))
	for ch in _intro_steps.get_children():
		ch.queue_free()
	var n := 0
	for step in c.how:
		n += 1
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 12)
		_intro_steps.add_child(h)
		var num := PanelContainer.new()
		var ns := UI.box(UI.YELLOW, 16, 3, 0)
		ns.content_margin_left = 10
		ns.content_margin_right = 10
		num.add_theme_stylebox_override("panel", ns)
		num.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
		var nl := Label.new()
		nl.text = str(n)
		nl.add_theme_font_override("font", UI.bold())
		nl.add_theme_font_size_override("font_size", 18)
		num.add_child(nl)
		h.add_child(num)
		var l := Label.new()
		l.text = _fill(str(step))
		l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		l.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		l.add_theme_font_size_override("font_size", 18)
		l.add_theme_color_override("font_color", UI.INK)
		h.add_child(l)
	_intro_tip.text = "HIJINKS: " + _fill(str(c.tip))


## Pause menu > How to play.
func show_how_to_play() -> void:
	var g = get_node_or_null("/root/Main/Game")
	if g == null or not Intros.CARDS.has(g.mode_id):
		announce("The lobby: stand on a pad to vote for a game.")
		return
	_intro_id = ""
	_intro_manual = true
	_show_intro(g.mode_id, g.mode.title if g.mode else "")
	_intro_foot.text = "Press %s to close" % _key("menu")


func _label(size: int, h: HorizontalAlignment, v: VerticalAlignment) -> Label:
	var l := Label.new()
	l.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	l.horizontal_alignment = h
	l.vertical_alignment = v
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_constant_override("outline_size", 10)
	l.add_theme_color_override("font_outline_color", Color.BLACK)
	add_child(l)
	return l


func set_hud(h: Dictionary) -> void:
	if h.has("intro"):
		var it: Dictionary = h.intro
		_show_intro(str(it.id), str(h.get("title", "")))
		_intro_foot.text = "Starting in %d   ·   Ready %d/%d  (press %s to skip)" % [it.t, it.ready, it.total, _key("jump")]
	elif _intro.visible and not _intro_manual:
		_intro.visible = false
		Audio.ui("round_start")
	_title.text = h.get("title", "")
	var t: float = h.get("timer", -1.0)
	_timer.text = "" if t < 0 else "%d:%02d" % [int(t) / 60, int(t) % 60]
	_lines.text = "\n".join(PackedStringArray(h.get("lines", [])))
	_center.text = h.get("center", "")


func announce(text: String, big := false) -> void:
	Audio.ui("announce_big" if big else "announce", 0.9)
	_ann.text = text
	_ann.add_theme_font_size_override("font_size", 52 if big else 32)
	_ann.modulate.a = 1.0
	_ann_t = 3.5 if big else 2.5


func show_results(text: String) -> void:
	if text != "" and not _results.visible:
		Audio.ui("results")
		Audio.ui("jingle", 0.8)
		Audio.music("")
	_results.visible = text != ""
	_results_l.text = text


func _refresh_players() -> void:
	var names: Array = []
	for pid in Net.players:
		names.append(Net.players[pid].name)
	_players.text = "Online (%d): %s" % [names.size(), ", ".join(PackedStringArray(names))]


func _process(dt: float) -> void:
	_esc_t = maxf(_esc_t - dt, 0.0)
	# Keep the cursor in the window while playing (Steam's controller-as-mouse can't wander off
	# to other monitors); free it in menus, on the results screen and when the window isn't focused.
	var want := Input.MOUSE_MODE_CAPTURED if get_window().has_focus() and not blocking() and not _results.visible else Input.MOUSE_MODE_VISIBLE
	if OS.get_cmdline_user_args().has("--bot") or DisplayServer.get_name() == "headless":
		want = Input.MOUSE_MODE_VISIBLE
	if Input.mouse_mode != want:
		Input.mouse_mode = want
	if _ann_t > 0:
		_ann_t -= dt
		_ann.modulate.a = clampf(_ann_t, 0.0, 1.0)


func _unhandled_input(e: InputEvent) -> void:
	if e.is_action_pressed("menu") and _intro_manual and _intro.visible:
		_intro.visible = false
		_intro_manual = false
		get_viewport().set_input_as_handled()
		return
	if e.is_action_pressed("menu") and _settings == null:
		_set_paused(not _pause.visible)
		get_viewport().set_input_as_handled()
