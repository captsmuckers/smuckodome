extends Control
## Chat box (bottom left, above the player list). Enter opens it (Settings > Controls: "Chat"),
## the team-chat key opens it in Team; Tab switches All / Team while typing (team matches only);
## Enter sends, Esc closes. Recent lines fade out after a few seconds; the whole history shows while
## typing. While it's open the HUD counts as a menu (hud.blocking()), so nothing moves your player.

const UI = preload("res://scripts/ui/theme.gd")
const VoicePrefs = preload("res://scripts/voice.gd")
const SHOW_T := 10.0       # seconds a new line stays up
const FADE_T := 2.0
const KEEP := 60
const SHOWN := 7           # lines visible when not typing

var chat                   # scripts/chat.gd
var typing := false
var team := false
var _panel: PanelContainer
var _bg: StyleBoxFlat
var _scroll: ScrollContainer
var _list: VBoxContainer
var _row: HBoxContainer
var _chan: Label
var _edit: LineEdit
var _lines: Array = []     # [RichTextLabel, time]


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_IGNORE
	_panel = PanelContainer.new()
	_panel.anchor_top = 1.0
	_panel.anchor_bottom = 1.0
	_panel.offset_left = 12
	_panel.offset_right = 12 + 500
	_panel.offset_bottom = -40
	_panel.offset_top = -40 - 250
	_panel.mouse_filter = MOUSE_FILTER_IGNORE
	_bg = StyleBoxFlat.new()
	_bg.bg_color = Color(0.05, 0.04, 0.1, 0.0)
	_bg.set_corner_radius_all(10)
	for side in ["left", "right", "top", "bottom"]:
		_bg.set("content_margin_" + side, 8)
	_panel.add_theme_stylebox_override("panel", _bg)
	add_child(_panel)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 6)
	v.mouse_filter = MOUSE_FILTER_IGNORE
	_panel.add_child(v)
	_scroll = ScrollContainer.new()
	_scroll.size_flags_vertical = SIZE_EXPAND_FILL
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_SHOW_NEVER
	_scroll.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(_scroll)
	_list = VBoxContainer.new()
	_list.size_flags_horizontal = SIZE_EXPAND_FILL
	_list.size_flags_vertical = SIZE_SHRINK_END | SIZE_EXPAND
	_list.alignment = BoxContainer.ALIGNMENT_END
	_list.add_theme_constant_override("separation", 2)
	_list.mouse_filter = MOUSE_FILTER_IGNORE
	_scroll.add_child(_list)
	_row = HBoxContainer.new()
	_row.add_theme_constant_override("separation", 8)
	_row.visible = false
	v.add_child(_row)
	_chan = Label.new()
	_chan.add_theme_font_override("font", UI.bold())
	_chan.add_theme_font_size_override("font_size", 17)
	_chan.custom_minimum_size = Vector2(62, 0)
	_row.add_child(_chan)
	_edit = LineEdit.new()
	_edit.size_flags_horizontal = SIZE_EXPAND_FILL
	_edit.max_length = 120
	_edit.placeholder_text = "Say something (Enter sends, Esc closes)"
	_edit.add_theme_font_size_override("font_size", 17)
	_edit.context_menu_enabled = false
	_edit.text_submitted.connect(_submit)
	_edit.gui_input.connect(_edit_input)
	_edit.focus_exited.connect(func():
		if typing:
			close())
	_row.add_child(_edit)


func _unhandled_input(e: InputEvent) -> void:
	if typing or not bool(VoicePrefs.pref("chat_on")):
		return
	var t := e.is_action_pressed("chat_team")
	if not (t or e.is_action_pressed("chat")):
		return
	var hud = get_parent()
	if hud != null and hud.has_method("blocking") and hud.blocking():
		return
	get_viewport().set_input_as_handled()
	open(t and chat.my_team() >= 0)


func open(as_team := false) -> void:
	typing = true
	team = as_team
	_row.visible = true
	_bg.bg_color.a = 0.55
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_scroll.mouse_filter = MOUSE_FILTER_PASS
	_edit.text = ""
	_show_chan()
	_edit.grab_focus.call_deferred()
	_scroll_down.call_deferred()


func close() -> void:
	typing = false
	_row.visible = false
	_bg.bg_color.a = 0.0
	_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_SHOW_NEVER
	_scroll.mouse_filter = MOUSE_FILTER_IGNORE
	if _edit.has_focus():
		_edit.release_focus()
	_scroll_down.call_deferred()


func _show_chan() -> void:
	_chan.text = "TEAM:" if team else "ALL:"
	_chan.add_theme_color_override("font_color", Color(0.55, 1.0, 0.55) if team else Color(1, 1, 1))


func _edit_input(e: InputEvent) -> void:
	if not (e is InputEventKey and e.pressed):
		return
	if e.physical_keycode == KEY_ESCAPE or e.is_action_pressed("ui_cancel"):
		_edit.accept_event()
		close()
	elif e.physical_keycode == KEY_TAB:
		_edit.accept_event()
		if chat.my_team() >= 0:
			team = not team
			_show_chan()


func _submit(text: String) -> void:
	if text.strip_edges() != "":
		chat.send(text, team and chat.my_team() >= 0)
	close()


static func esc(s: String) -> String:
	return s.replace("[", "[lb]")


## line = [kind (0 system, 1 all, 2 team), peer, name, colour, text]
func add_line(line: Array) -> void:
	var r := RichTextLabel.new()
	r.bbcode_enabled = true
	r.fit_content = true
	r.scroll_active = false
	r.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	r.mouse_filter = MOUSE_FILTER_IGNORE
	r.size_flags_horizontal = SIZE_EXPAND_FILL
	r.add_theme_font_size_override("normal_font_size", 17)
	r.add_theme_font_size_override("bold_font_size", 17)
	r.add_theme_font_size_override("italics_font_size", 16)
	r.add_theme_constant_override("outline_size", 6)
	r.add_theme_color_override("font_outline_color", Color.BLACK)
	var kind: int = line[0]
	var txt := esc(str(line[4]))
	if kind == 0:
		r.text = "[i][color=#d8d0b8]%s[/color][/i]" % txt
	else:
		var c: Color = line[3]
		var tag := "[color=#7dff7d][lb]TEAM][/color] " if kind == 2 else ""
		r.text = "%s[b][color=#%s]%s[/color][/b]: %s" % [tag, c.lightened(0.25).to_html(false), esc(str(line[2])), txt]
	_list.add_child(r)
	_lines.append([r, Time.get_ticks_msec() / 1000.0])
	while _lines.size() > KEEP:
		_lines.pop_front()[0].queue_free()
	_scroll_down.call_deferred()


func _scroll_down() -> void:
	if is_inside_tree():
		await get_tree().process_frame
		_scroll.scroll_vertical = int(_scroll.get_v_scroll_bar().max_value)


func _process(_dt: float) -> void:
	var now := Time.get_ticks_msec() / 1000.0
	var n := _lines.size()
	for k in n:
		var r: RichTextLabel = _lines[k][0]
		if typing:
			r.visible = true
			r.modulate.a = 1.0
			continue
		var age: float = now - _lines[k][1]
		var a := clampf((SHOW_T - age) / FADE_T, 0.0, 1.0) if k >= n - SHOWN else 0.0
		r.visible = a > 0.0
		r.modulate.a = a
