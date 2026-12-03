extends Control
## The pre-game overlay (scripts/pregame.gd sends HUD key "pregame"): no sentences, just
##   the game's name and a big clock at the top (yellow for the last 5 s),
##   status chips under it: READY n/N (green once you're ready), PRACTICE n/N (the vote; yellow when it
##   passes, or the host's call: PRACTICE: HOST YES / NO PRACTICE), PRACTICE DONE before the real match,
##   key chips at the bottom: {jump} Ready · {vote} Practice · {scores} How to play · (host) {use} Start.
## During a practice round (HUD key "practice" = seconds left): one orange PRACTICE chip under the clock.

const UI = preload("res://scripts/ui/theme.gd")
const Controls = preload("res://scripts/controls.gd")

var hud
var _top: VBoxContainer
var _title: Label
var _clock: Label
var _status: HBoxContainer
var _keys_box: PanelContainer
var _keys: HBoxContainer
var _prac: PanelContainer
var _prac_l: Label
var _key_sig := ""
var _status_sig := ""


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_top = VBoxContainer.new()
	_top.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_top.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
	_top.offset_left = -400
	_top.offset_right = 400
	_top.offset_top = 14
	_top.alignment = BoxContainer.ALIGNMENT_BEGIN
	_top.add_theme_constant_override("separation", 0)
	add_child(_top)
	_title = _big_label(30)
	_top.add_child(_title)
	_clock = _big_label(104)
	_top.add_child(_clock)
	_status = HBoxContainer.new()
	_status.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_status.alignment = BoxContainer.ALIGNMENT_CENTER
	_status.add_theme_constant_override("separation", 12)
	_top.add_child(_status)
	var cc := CenterContainer.new()
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cc.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	cc.offset_left = -640
	cc.offset_right = 640
	cc.offset_top = -64
	cc.offset_bottom = -22
	add_child(cc)
	_keys_box = PanelContainer.new()
	_keys_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_keys_box.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.78), 12, 0, 0), 14, 6))
	cc.add_child(_keys_box)
	_keys = HBoxContainer.new()
	_keys.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_keys.add_theme_constant_override("separation", 22)
	_keys_box.add_child(_keys)
	# practice round: a chip under the game's own clock
	var pc := CenterContainer.new()
	pc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pc.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
	pc.offset_left = -200
	pc.offset_right = 200
	pc.offset_top = 96
	pc.offset_bottom = 136
	add_child(pc)
	_prac = _chip("PRACTICE", UI.ORANGE, Color.WHITE, 20)
	_prac_l = _prac.get_child(0)
	pc.add_child(_prac)
	visible = false


func _big_label(size: int) -> Label:
	var l := Label.new()
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", UI.CREAM)
	l.add_theme_constant_override("outline_size", 12 if size < 60 else 22)
	l.add_theme_color_override("font_outline_color", UI.INK)
	return l


func _chip(text: String, bg: Color, fg: Color, size := 20) -> PanelContainer:
	var p := PanelContainer.new()
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	p.add_theme_stylebox_override("panel", UI._pad(UI.box(bg, 10, 3, 4), 14, 3))
	var l := Label.new()
	l.text = text
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", fg)
	p.add_child(l)
	return p


## From hud.set_hud: the whole HUD dictionary (shows / hides itself).
func show_hud(h: Dictionary) -> void:
	var on := h.has("pregame")
	visible = on or h.has("practice")
	_top.visible = on
	_keys_box.get_parent().visible = on
	_prac.get_parent().visible = not on and h.has("practice")
	if not on:
		if h.has("practice"):
			var s := int(h.practice)
			_prac_l.text = "PRACTICE  %d:%02d" % [s / 60, s % 60]
		return
	var pg: Dictionary = h.pregame
	var me := multiplayer.get_unique_id() if multiplayer.has_multiplayer_peer() else 1
	var host: bool = Net.i_am_host()
	var t := int(pg.get("t", 0))
	_title.text = str(h.get("title", ""))
	_clock.text = "%d" % t if t <= 5 else "%d:%02d" % [t / 60, t % 60]
	_clock.add_theme_color_override("font_color", UI.YELLOW if t <= 5 else UI.CREAM)
	var ready: Array = pg.get("ready", [])
	var n := int(pg.get("n", 0))
	var i_ready := ready.has(me)
	var pv: Array = pg.get("pv", [])
	var parts: Array = [["READY %d/%d" % [ready.size(), n], UI.GREEN if i_ready else Color(0.08, 0.06, 0.14, 0.85), UI.CREAM]]
	if bool(pg.get("offer", false)):
		var hc := int(pg.get("host", 0))
		var yes := bool(pg.get("yes", false))
		var txt := "PRACTICE %d/%d" % [pv.size(), int(pg.get("voters", 0))]
		if hc > 0:
			txt = "PRACTICE · HOST"
		elif hc < 0:
			txt = "NO PRACTICE · HOST"
		var bg := UI.YELLOW if yes else (Color(0.08, 0.06, 0.14, 0.85) if not pv.has(me) else UI.ORANGE)
		parts.append([txt, bg, UI.INK if yes else UI.CREAM])
	elif bool(pg.get("after", false)):
		parts.append(["FOR REAL", UI.RED, Color.WHITE])
	var sig := str(parts)
	if sig != _status_sig:
		_status_sig = sig
		for c in _status.get_children():
			_status.remove_child(c)
			c.queue_free()
		for p in parts:
			_status.add_child(_chip(p[0], p[1], p[2]))
	var keys: Array = []
	if not i_ready:
		keys.append("{jump} Ready")
	if bool(pg.get("offer", false)):
		keys.append("{vote} Practice")
	keys.append("{scores} How to play")
	if host:
		keys.append("{use} Start")
	var ks := "   ·   ".join(PackedStringArray(keys)) + ("|pad" if Controls.using_pad else "")
	if ks != _key_sig:
		_key_sig = ks
		hud.fill_chips(_keys, hud.fill_prompt(ks.get_slice("|", 0)), 20)
