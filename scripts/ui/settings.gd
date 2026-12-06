extends Control
## Settings window (Video / Audio / Voice / Controls / Profile / Credits). Opened from the main menu and the in-game pause menu:
##   SettingsScript.open(parent)
## Esc / Start closes it (unless it's waiting for a key to rebind).

signal closed

const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")
const Controls = preload("res://scripts/controls.gd")
const Video = preload("res://scripts/video.gd")

var pages := {}
var tabs := {}
var _listen: Array = []     # [action, "kb"/"pad", button] while waiting for a key
var _controls_box: GridContainer
var _ltw_grid_check: CheckButton
var _res_opt: OptionButton
var _first: Control


static func open(parent: Node) -> Control:
	var s = load("res://scripts/ui/settings.gd").new()
	parent.add_child(s)
	return s


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = UI.make()
	mouse_filter = MOUSE_FILTER_STOP
	var dim := ColorRect.new()
	dim.color = Color(UI.INK, 0.55)
	dim.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(dim)
	var cc := CenterContainer.new()
	cc.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(cc)
	var card := PanelContainer.new()
	var cs := UI.box(UI.CREAM, 22, 4, 8)
	cs.content_margin_left = 24
	cs.content_margin_right = 24
	cs.content_margin_top = 18
	cs.content_margin_bottom = 18
	card.add_theme_stylebox_override("panel", cs)
	card.custom_minimum_size = Vector2(820, 540)
	cc.add_child(card)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	card.add_child(v)
	var head := HBoxContainer.new()
	head.add_theme_constant_override("separation", 10)
	v.add_child(head)
	var t := Label.new()
	t.text = "SETTINGS"
	t.add_theme_font_override("font", UI.bold())
	t.add_theme_font_size_override("font_size", 30)
	t.size_flags_horizontal = SIZE_EXPAND_FILL
	head.add_child(t)
	for p in ["Video", "Audio", "Voice", "Controls", "Profile", "Credits"]:
		var b := Button.new()
		b.text = p
		b.pressed.connect(_show.bind(p))
		head.add_child(b)
		tabs[p] = b
	var close := Button.new()
	close.text = "Done"
	UI.paint(close, UI.GREEN, Color.WHITE, 17)
	close.pressed.connect(_close)
	head.add_child(close)
	var stack := Control.new()
	stack.size_flags_vertical = SIZE_EXPAND_FILL
	v.add_child(stack)
	pages["Video"] = _video()
	pages["Audio"] = _audio()
	pages["Voice"] = load("res://scripts/ui/voice_settings.gd").new()   # voice + text chat
	pages["Voice"].settings = self
	pages["Controls"] = _controls()
	pages["Profile"] = _profile()
	pages["Credits"] = load("res://scripts/ui/credits.gd").page()   # from audio/CREDITS.txt etc.
	for k in pages:
		pages[k].set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		stack.add_child(pages[k])
	_show("Video")
	for b in find_children("*", "BaseButton", true, false):
		b.pressed.connect(func(): Audio.ui("click"))


func _show(p: String) -> void:
	for k in pages:
		pages[k].visible = k == p
		UI.paint(tabs[k], UI.YELLOW if k == p else UI.PAPER, UI.INK, 16)
	tabs[p].grab_focus()


func _close() -> void:
	closed.emit()
	queue_free()


func _unhandled_input(e: InputEvent) -> void:
	# Start / Esc, or B on a controller (ui_cancel), closes Settings
	if _listen.is_empty() and (e.is_action_pressed("menu") or (e is InputEventJoypadButton and e.is_action_pressed("ui_cancel"))):
		get_viewport().set_input_as_handled()
		_close()


# ------------------------------------------------------------------ pages

const Wallet = preload("res://scripts/wallet.gd")


## Your Smuckbucks and wearables are saved on the server under this code. Keep it to move to a
## new PC (or after reinstalling): paste it here and rejoin.
func _profile() -> Control:
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	var info := Label.new()
	info.text = "Your Smuckbucks and everything you've bought are saved on the server, under your profile code.\nYour name doesn't matter. Playing on a new PC, or reinstalled? Copy this code first, then paste it there."
	info.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	info.add_theme_font_size_override("font_size", 16)
	v.add_child(info)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 10)
	v.add_child(row)
	var code := Label.new()
	code.text = _pretty(Wallet.local_token())
	code.add_theme_font_override("font", UI.bold())
	code.add_theme_font_size_override("font_size", 22)
	code.size_flags_horizontal = SIZE_EXPAND_FILL
	row.add_child(code)
	var copy := Button.new()
	copy.text = "Copy"
	copy.pressed.connect(func():
		DisplayServer.clipboard_set(Wallet.local_token())
		copy.text = "Copied!")
	row.add_child(copy)
	var row2 := HBoxContainer.new()
	row2.add_theme_constant_override("separation", 10)
	v.add_child(row2)
	var edit := LineEdit.new()
	edit.placeholder_text = "Paste a profile code from your other PC"
	edit.size_flags_horizontal = SIZE_EXPAND_FILL
	row2.add_child(edit)
	var use := Button.new()
	use.text = "Use this code"
	row2.add_child(use)
	var msg := Label.new()
	msg.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(msg)
	use.pressed.connect(func():
		var t := edit.text.strip_edges().replace("-", "").replace(" ", "").to_lower()
		if t.length() != 32 or not t.is_valid_hex_number():
			msg.text = "That doesn't look like a profile code (32 letters and numbers)."
			return
		var cfg := ConfigFile.new()
		cfg.load("user://settings.cfg")
		cfg.set_value("profile", "old_token", Wallet.local_token())
		cfg.set_value("profile", "token", t)
		cfg.save("user://settings.cfg")
		code.text = _pretty(t)
		edit.text = ""
		msg.text = "Done. Leave and rejoin the server to load that profile. (Your old code is kept in settings.cfg as old_token, just in case.)")
	return v


func _pretty(t: String) -> String:
	var parts: Array = []
	for i in range(0, t.length(), 4):
		parts.append(t.substr(i, 4).to_upper())
	return "-".join(PackedStringArray(parts))


func _grid() -> GridContainer:
	var g := GridContainer.new()
	g.columns = 2
	g.add_theme_constant_override("h_separation", 24)
	g.add_theme_constant_override("v_separation", 12)
	return g


func _row_label(g: Control, text: String) -> void:
	var l := Label.new()
	l.text = text
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", 17)
	l.custom_minimum_size = Vector2(210, 0)
	g.add_child(l)


func _option(g: Control, label: String, items: Array, current, on_pick: Callable) -> OptionButton:
	_row_label(g, label)
	var o := OptionButton.new()
	o.custom_minimum_size = Vector2(320, 40)
	# Long entries (microphone device names) used to stretch the whole page past the panel.
	o.fit_to_longest_item = false
	o.clip_text = true
	o.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	for i in items.size():
		o.add_item(str(items[i][1]), i)
		if items[i][0] == current or (items[i][0] is float and current is float and absf(items[i][0] - current) < 0.01):
			o.select(i)
	o.item_selected.connect(func(i): on_pick.call(items[i][0]))
	g.add_child(o)
	return o


func _check(g: Control, label: String, on: bool, on_toggle: Callable) -> CheckButton:
	_row_label(g, label)
	var c := CheckButton.new()
	c.button_pressed = on
	c.toggled.connect(on_toggle)
	g.add_child(c)
	return c


func _video() -> Control:
	var g := _grid()
	var tree := get_tree()
	_option(g, "Window", Video.MODES, Video.get_value("mode"), func(v):
		Video.set_value(tree, "mode", v)
		_res_opt.disabled = v != "windowed")
	var res: Array = []
	for r in Video.RESOLUTIONS:
		res.append([r, r.replace("x", " x ")])
	_res_opt = _option(g, "Window size", res, Video.get_value("resolution"), func(v): Video.set_value(tree, "resolution", v))
	_res_opt.disabled = Video.get_value("mode") != "windowed"
	_check(g, "VSync (no tearing)", Video.get_value("vsync"), func(on): Video.set_value(tree, "vsync", on))
	_option(g, "Frame rate limit", Video.FPS, int(Video.get_value("max_fps")), func(v): Video.set_value(tree, "max_fps", v))
	_option(g, "3D resolution", Video.SCALES, float(Video.get_value("scale")), func(v): Video.set_value(tree, "scale", v))
	_option(g, "Anti-aliasing", Video.MSAA, int(Video.get_value("msaa")), func(v): Video.set_value(tree, "msaa", v))
	_option(g, "Graphics quality", Video.QUALITY, str(Video.get_value("quality")), func(v): Video.set_value(tree, "quality", v))
	_check(g, "Shadows", Video.get_value("shadows"), func(on): Video.set_value(tree, "shadows", on))
	_option(g, "Screen effects", Video.SCREEN_FX, str(Video.get_value("screen_fx")), func(v): Video.set_value(tree, "screen_fx", v))
	return g


func _audio() -> Control:
	var g := _grid()
	for spec in [["Master", "Master"], ["Sound effects", "SFX"], ["Music", "Music"], ["Menus and announcer", "UI"]]:
		_row_label(g, spec[0])
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 12)
		g.add_child(h)
		var sl := HSlider.new()
		sl.min_value = 0.0
		sl.max_value = 1.0
		sl.step = 0.05
		sl.custom_minimum_size = Vector2(300, 30)
		sl.value = Audio.get_volume(spec[1])
		var pct := Label.new()
		pct.custom_minimum_size = Vector2(50, 0)
		pct.text = "%d%%" % int(round(sl.value * 100))
		var bus: String = spec[1]
		sl.value_changed.connect(func(val):
			Audio.set_volume(bus, val)
			pct.text = "%d%%" % int(round(val * 100))
			if bus != "Music":
				Audio.ui("click", 1.0))
		h.add_child(sl)
		h.add_child(pct)
	return g


func _controls() -> Control:
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	var og := _grid()   # Tower Wars: the Warcraft 3 command-card hotkeys instead of 1-=
	v.add_child(og)
	_ltw_grid_check = _check(og, "Tower Wars: grid hotkeys (QWER / ASDF / ZXCV)", Controls.ltw_grid, func(on): Controls.set_ltw_grid(on))
	# Camera feel (scripts/camera_rig.gd reads these from [controls]; set live on the running camera too)
	_option(og, "Mouse sensitivity", [[0.12, "Low"], [0.18, "Lower"], [0.25, "Normal"], [0.35, "Higher"], [0.5, "High"]],
		float(_cam_pref("mouse_sens", 0.25)), func(x): _set_cam_pref("mouse_sens", "sens", x))
	_option(og, "Controller look speed", [[100.0, "Slow"], [130.0, "Slower"], [160.0, "Normal"], [210.0, "Faster"], [270.0, "Fast"]],
		float(_cam_pref("pad_sens", 160.0)), func(x): _set_cam_pref("pad_sens", "pad_sens", x))
	_check(og, "Invert look up / down", bool(_cam_pref("invert_y", false)), func(on): _set_cam_pref("invert_y", "invert_y", on))
	var sc := ScrollContainer.new()
	sc.size_flags_vertical = SIZE_EXPAND_FILL
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	v.add_child(sc)
	_controls_box = GridContainer.new()
	_controls_box.columns = 3
	_controls_box.add_theme_constant_override("h_separation", 14)
	_controls_box.add_theme_constant_override("v_separation", 8)
	_controls_box.size_flags_horizontal = SIZE_EXPAND_FILL
	sc.add_child(_controls_box)
	var h := HBoxContainer.new()
	v.add_child(h)
	var hint := Label.new()
	hint.text = "Click a binding (or A on a controller), then press the new key / mouse button / controller button. Esc (Back) cancels."
	hint.add_theme_font_size_override("font_size", 13)
	hint.add_theme_color_override("font_color", UI.MUTED)
	hint.size_flags_horizontal = SIZE_EXPAND_FILL
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	h.add_child(hint)
	var reset := Button.new()
	reset.text = "Reset to defaults"
	UI.paint(reset, UI.RED, Color.WHITE, 15)
	reset.pressed.connect(func():
		Controls.reset()
		_ltw_grid_check.set_pressed_no_signal(Controls.ltw_grid)
		_fill_controls())
	h.add_child(reset)
	_fill_controls()
	return v


func _cam_pref(key: String, def):
	var cfg := ConfigFile.new()
	cfg.load(Controls.CFG)
	return cfg.get_value("controls", key, def)


func _set_cam_pref(key: String, prop: String, val) -> void:
	var cfg := ConfigFile.new()
	cfg.load(Controls.CFG)
	cfg.set_value("controls", key, val)
	cfg.save(Controls.CFG)
	var g = get_node_or_null("/root/Main/Game")
	if g != null and g.get("rig") != null:
		g.rig.set(prop, val)


func _fill_controls() -> void:
	for c in _controls_box.get_children():
		c.queue_free()
	for head in ["ACTION", "KEYBOARD / MOUSE", "CONTROLLER"]:
		var l := Label.new()
		l.text = head
		l.add_theme_font_override("font", UI.bold())
		l.add_theme_font_size_override("font_size", 13)
		l.add_theme_color_override("font_color", UI.MUTED)
		_controls_box.add_child(l)
	for action in Controls.ORDER:
		_row_label(_controls_box, Controls.DEFAULTS[action][0])
		# Long action names ("Grab (tap: pick up / place, hold: hang on) / paddle") wrap instead of
		# pushing the binding columns past the panel's right edge.
		var al: Label = _controls_box.get_child(_controls_box.get_child_count() - 1)
		al.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		al.custom_minimum_size = Vector2(290, 0)
		al.size_flags_horizontal = SIZE_EXPAND_FILL
		for col in ["kb", "pad"]:
			var b := Button.new()
			b.text = Controls.text_for(action, col == "pad")
			b.custom_minimum_size = Vector2(210, 36)
			b.clip_text = true
			b.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
			b.add_theme_font_size_override("font_size", 14)
			b.set_meta("bind", action + "." + col)
			b.pressed.connect(_start_listen.bind(action, col, b))
			_controls_box.add_child(b)


func _start_listen(action: String, col: String, b: Button) -> void:
	b.text = "Press a %s..." % ("controller button" if col == "pad" else "key or mouse button")
	UI.paint(b, UI.YELLOW, UI.INK, 14)
	# start next frame so the click that opened this doesn't bind itself
	await get_tree().process_frame
	await get_tree().process_frame
	_listen = [action, col, b]


func _input(e: InputEvent) -> void:
	if _listen.is_empty():
		return
	var pad_cancel: bool = e is InputEventJoypadButton and e.pressed and e.button_index == JOY_BUTTON_BACK and _listen[1] == "pad" and _listen[0] != "scores"
	if (e is InputEventKey and e.pressed and e.physical_keycode == KEY_ESCAPE and _listen[0] != "menu") or pad_cancel:
		# Esc (or Back on a controller) cancels, unless you're rebinding that very key
		get_viewport().set_input_as_handled()
		var was: Array = _listen
		_listen = []
		_fill_controls()
		_refocus.call_deferred(was[0], was[1])
		return
	var code := Controls.code_of(e)
	if code == "":
		return
	if (_listen[1] == "pad") != Controls.is_pad(code):
		return   # keyboard column takes keys/mouse, controller column takes the pad
	get_viewport().set_input_as_handled()
	Controls.rebind(_listen[0], code)
	var was: Array = _listen
	_listen = []
	_fill_controls.call_deferred()
	_refocus.call_deferred(was[0], was[1])


## After the binding buttons are rebuilt, a controller keeps its place: focus the button that was rebound.
func _refocus(action: String, col: String) -> void:
	for b in _controls_box.get_children():
		if b is Button and not b.is_queued_for_deletion() and b.get_meta("bind", "") == action + "." + col:
			b.grab_focus()
			return
