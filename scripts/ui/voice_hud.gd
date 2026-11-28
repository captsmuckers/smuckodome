extends Control
## Voice on the HUD: a mic badge (bottom right) while you're transmitting, and a list of who's
## talking (top right, under the Smuckbucks) with a little mic by each name.

const Mode = preload("res://scripts/modes/mode.gd")

var voice                  # scripts/voice.gd
var _badge: HBoxContainer
var _badge_l: Label
var _list: VBoxContainer
var _rows := {}            # peer -> HBoxContainer


class MicIcon extends Control:
	var col := Color(0.4, 1.0, 0.45)

	func _init(sz := 26.0) -> void:
		custom_minimum_size = Vector2(sz * 0.8, sz)
		mouse_filter = MOUSE_FILTER_IGNORE

	func _draw() -> void:
		var w := size.x
		var h := size.y
		var ink := Color(0, 0, 0, 0.7)
		var head := Rect2(w * 0.3, h * 0.05, w * 0.4, h * 0.55)
		for pass_i in 2:
			var c := ink if pass_i == 0 else col
			var grow := 1.5 if pass_i == 0 else 0.0
			var sb := StyleBoxFlat.new()
			sb.bg_color = c
			sb.set_corner_radius_all(int(w * 0.2 + grow))
			draw_style_box(sb, head.grow(grow))
			var lw := maxf(2.0, w * 0.09) + grow * 2.0
			draw_arc(Vector2(w * 0.5, h * 0.38), w * 0.33, 0.15, PI - 0.15, 12, c, lw, true)
			draw_line(Vector2(w * 0.5, h * 0.72), Vector2(w * 0.5, h * 0.9), c, lw, true)
			draw_line(Vector2(w * 0.28, h * 0.92), Vector2(w * 0.72, h * 0.92), c, lw, true)


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_IGNORE
	_badge = HBoxContainer.new()
	_badge.add_theme_constant_override("separation", 6)
	_badge.anchor_left = 1.0
	_badge.anchor_right = 1.0
	_badge.anchor_top = 1.0
	_badge.anchor_bottom = 1.0
	_badge.offset_left = -170
	_badge.offset_right = -16
	_badge.offset_top = -78
	_badge.offset_bottom = -42
	_badge.alignment = BoxContainer.ALIGNMENT_END
	_badge.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_badge)
	_badge.add_child(MicIcon.new(32))
	_badge_l = _lab(17)
	_badge_l.text = "ON AIR"
	_badge_l.add_theme_color_override("font_color", Color(0.55, 1.0, 0.55))
	_badge.add_child(_badge_l)
	_badge.visible = false
	_list = VBoxContainer.new()
	_list.anchor_left = 1.0
	_list.anchor_right = 1.0
	_list.offset_left = -260
	_list.offset_right = -16
	_list.offset_top = 52
	_list.offset_bottom = 400
	_list.add_theme_constant_override("separation", 2)
	_list.mouse_filter = MOUSE_FILTER_IGNORE
	add_child(_list)


func _lab(sz: int) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", sz)
	l.add_theme_constant_override("outline_size", 8)
	l.add_theme_color_override("font_outline_color", Color.BLACK)
	l.mouse_filter = MOUSE_FILTER_IGNORE
	return l


func _process(_dt: float) -> void:
	if voice == null:
		return
	_badge.visible = voice.transmitting
	if _badge.visible:
		var m: String = ["", " (TEAM)", " (TEAM+NEAR)"][voice.voice_mode()] if _my_team() >= 0 else ""
		_badge_l.text = "ON AIR" + m
	var want := {}
	for pid in Net.players:
		if pid != multiplayer.get_unique_id() and voice.is_talking(pid):
			want[pid] = true
	for pid in _rows.keys():
		if not want.has(pid):
			_rows[pid].queue_free()
			_rows.erase(pid)
	for pid in want:
		if _rows.has(pid):
			continue
		var h := HBoxContainer.new()
		h.alignment = BoxContainer.ALIGNMENT_END
		h.add_theme_constant_override("separation", 6)
		h.mouse_filter = MOUSE_FILTER_IGNORE
		var muted: bool = voice.is_muted(pid)
		var l := _lab(17)
		l.text = str(Net.players[pid].name) + (" (muted)" if muted else "")
		var c := _color_of(pid)
		l.add_theme_color_override("font_color", Color(0.6, 0.6, 0.6) if muted else c.lightened(0.3))
		h.add_child(l)
		var ic := MicIcon.new(22)
		ic.col = Color(0.6, 0.6, 0.6) if muted else c.lightened(0.3)
		h.add_child(ic)
		_list.add_child(h)
		_rows[pid] = h


func _my_team() -> int:
	var c = voice.game.get_node_or_null("Chat")
	return c.my_team() if c != null else -1


func _color_of(pid: int) -> Color:
	var g = voice.game
	var p = g.players_by_peer.get(pid)
	if p != null and is_instance_valid(p) and int(p.team) >= 0 and int(p.team) < Mode.TEAM_COLORS.size():
		return Mode.TEAM_COLORS[int(p.team)]
	return Net.players.get(pid, {}).get("color", Color.WHITE)
