extends CanvasLayer
const Audio = preload("res://scripts/audio.gd")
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
	_hint.text = "WASD/stick move | Space/A jump | hold E/LMB/RT grab | F/RMB/X slap (throw while grabbing) | Esc x2 leave"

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
	if _ann_t > 0:
		_ann_t -= dt
		_ann.modulate.a = clampf(_ann_t, 0.0, 1.0)


func _unhandled_input(e: InputEvent) -> void:
	if e.is_action_pressed("menu"):
		if _esc_t > 0:
			get_node("/root/Main").leave()
		else:
			_esc_t = 2.0
			announce("Press Esc again to leave")
