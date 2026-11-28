extends RefCounted
## SmuckoDome UI look: chunky cartoon cards, thick ink outlines, hard drop shadows.

const INK := Color("2b2340")
const CREAM := Color("fff6e0")
const PAPER := Color("fffdf7")
const YELLOW := Color("ffd23f")
const RED := Color("ef476f")
const GREEN := Color("3bb273")
const ORANGE := Color("ff8c42")
const BLUE := Color("4d9de0")
const MUTED := Color("7a6f8f")

static var _bold: FontVariation = null


static func bold() -> FontVariation:
	if _bold == null:
		_bold = FontVariation.new()
		_bold.base_font = ThemeDB.fallback_font
		_bold.variation_embolden = 0.9
	return _bold


static func box(bg: Color, radius := 14, border := 3, shadow := 5, border_color := INK) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = bg
	s.set_corner_radius_all(radius)
	s.set_border_width_all(border)
	s.border_color = border_color
	if shadow > 0:
		s.shadow_color = Color(INK, 0.9)
		s.shadow_size = 0
		s.shadow_offset = Vector2(0, shadow)
	s.anti_aliasing = true
	return s


static func _pad(s: StyleBoxFlat, h: float, v: float) -> StyleBoxFlat:
	s.content_margin_left = h
	s.content_margin_right = h
	s.content_margin_top = v
	s.content_margin_bottom = v
	return s


static func make() -> Theme:
	var t := Theme.new()
	t.default_font = ThemeDB.fallback_font
	t.default_font_size = 18
	# Labels
	t.set_color("font_color", "Label", INK)
	# Line edits
	var le := _pad(box(PAPER, 10, 3, 0), 12, 8)
	var lef := _pad(box(Color.WHITE, 10, 3, 0, ORANGE), 12, 8)
	t.set_stylebox("normal", "LineEdit", le)
	t.set_stylebox("focus", "LineEdit", lef)
	t.set_stylebox("read_only", "LineEdit", le)
	t.set_color("font_color", "LineEdit", INK)
	t.set_color("font_placeholder_color", "LineEdit", Color(MUTED, 0.7))
	t.set_color("caret_color", "LineEdit", INK)
	t.set_color("selection_color", "LineEdit", Color(YELLOW, 0.6))
	t.set_font("font", "LineEdit", bold())
	t.set_font_size("font_size", "LineEdit", 18)
	# Buttons (default: white chunky)
	_button(t, "Button", PAPER, INK)
	t.set_font("font", "Button", bold())
	t.set_font_size("font_size", "Button", 18)
	# Scroll bars: thin and quiet
	var grab := box(Color(INK, 0.35), 6, 0, 0)
	t.set_stylebox("grabber", "VScrollBar", grab)
	t.set_stylebox("grabber_highlight", "VScrollBar", box(Color(INK, 0.55), 6, 0, 0))
	t.set_stylebox("grabber_pressed", "VScrollBar", box(Color(INK, 0.7), 6, 0, 0))
	var sb := box(Color(INK, 0.08), 6, 0, 0)
	sb.content_margin_left = 4
	sb.content_margin_right = 4
	t.set_stylebox("scroll", "VScrollBar", sb)
	# Progress bar
	t.set_stylebox("background", "ProgressBar", box(PAPER, 9, 3, 0))
	t.set_stylebox("fill", "ProgressBar", box(GREEN, 9, 3, 0))
	t.set_color("font_color", "ProgressBar", INK)
	# Tooltips
	t.set_stylebox("panel", "TooltipPanel", _pad(box(INK, 8, 0, 0), 10, 6))
	t.set_color("font_color", "TooltipLabel", CREAM)
	return t


## Colored button variant on one Button (keeps the shared theme for everything else).
static func paint(b: Button, bg: Color, fg := Color.WHITE, size := 18) -> void:
	var t := Theme.new()
	_button(t, "Button", bg, fg)
	t.set_font("font", "Button", bold())
	t.set_font_size("font_size", "Button", size)
	b.theme = t


static func _button(t: Theme, type: String, bg: Color, fg: Color) -> void:
	var n := _pad(box(bg, 12, 3, 5), 18, 8)
	var h := _pad(box(bg.lightened(0.12), 12, 3, 6), 18, 8)
	var p := _pad(box(bg.darkened(0.08), 12, 3, 1), 18, 8)
	p.content_margin_top = 12   # sinks into its shadow when pressed
	p.content_margin_bottom = 4
	var d := _pad(box(bg.lerp(Color(0.8, 0.8, 0.8), 0.6), 12, 3, 2, Color(INK, 0.4)), 18, 8)
	t.set_stylebox("normal", type, n)
	t.set_stylebox("hover", type, h)
	t.set_stylebox("pressed", type, p)
	t.set_stylebox("hover_pressed", type, p)
	t.set_stylebox("disabled", type, d)
	var f := StyleBoxFlat.new()
	f.draw_center = false
	f.set_border_width_all(3)
	f.border_color = YELLOW
	f.set_corner_radius_all(14)
	f.expand_margin_left = 3
	f.expand_margin_right = 3
	f.expand_margin_top = 3
	f.expand_margin_bottom = 3
	t.set_stylebox("focus", type, f)
	for k in ["font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color"]:
		t.set_color(k, type, fg)
	t.set_color("font_disabled_color", type, Color(INK, 0.45))
