extends VBoxContainer
## Pause menu: everyone else in the lobby, with a voice mute toggle each (saved by name in
## user://settings.cfg [voice] muted). Muting is only on your side: they still hear you.

const UI = preload("res://scripts/ui/theme.gd")
const VoicePrefs = preload("res://scripts/voice.gd")

var _box: VBoxContainer
var _scroll: ScrollContainer


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	var t := Label.new()
	t.text = "PLAYERS  (mute their voice)"
	t.add_theme_font_override("font", UI.bold())
	t.add_theme_font_size_override("font_size", 14)
	t.add_theme_color_override("font_color", UI.MUTED)
	add_child(t)
	_scroll = ScrollContainer.new()
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	add_child(_scroll)
	_box = VBoxContainer.new()
	_box.size_flags_horizontal = SIZE_EXPAND_FILL
	_box.add_theme_constant_override("separation", 4)
	_scroll.add_child(_box)
	visibility_changed.connect(refresh)
	Net.players_updated.connect(func():
		if is_visible_in_tree():
			refresh())
	refresh()


func refresh() -> void:
	for c in _box.get_children():
		c.queue_free()
	var muted: Array = VoicePrefs.pref("muted")
	var n := 0
	for pid in Net.players:
		if pid == multiplayer.get_unique_id():
			continue
		n += 1
		var nm := str(Net.players[pid].name)
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 8)
		var l := Label.new()
		l.text = nm
		l.size_flags_horizontal = SIZE_EXPAND_FILL
		l.add_theme_font_size_override("font_size", 16)
		l.add_theme_color_override("font_color", UI.INK)
		h.add_child(l)
		var b := Button.new()
		b.toggle_mode = true
		b.button_pressed = nm in muted
		b.custom_minimum_size = Vector2(96, 30)
		_paint(b)
		b.toggled.connect(func(on: bool):
			var m: Array = VoicePrefs.pref("muted")
			m.erase(nm)
			if on:
				m.append(nm)
			VoicePrefs.set_pref("muted", m)
			_paint(b))
		h.add_child(b)
		_box.add_child(h)
	_scroll.custom_minimum_size = Vector2(0, mini(n, 5) * 34)
	get_child(0).text = "PLAYERS  (mute their voice)" if n > 0 else "Nobody else here yet."


func _paint(b: Button) -> void:
	b.text = "Muted" if b.button_pressed else "Mute"
	UI.paint(b, UI.RED if b.button_pressed else UI.PAPER, Color.WHITE if b.button_pressed else UI.INK, 14)
