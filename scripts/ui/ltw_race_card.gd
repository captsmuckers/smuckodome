extends CanvasLayer
## The builder RACE PICK card (WC3 Line Tower Wars' builder pick), shared by Line Tower Wars and Team Line
## Tower Wars. A row of race cards (+ RANDOM) across the screen at the start of the match: each shows its
## gadgets' icons and what the race is about; the strip underneath lists the focused race's gadgets.
## Who picked what shows on the cards as name chips (a RANDOM pick stays hidden until the pick ends).
##
## Keys: A / D or Left / Right (or 1-6) choose, Enter / Space lock in, R = random. Mouse: hover chooses, click
## locks in. Controller: D-pad / left stick choose, A locks in, Y = random. The mode feeds it with show_pick().

signal chosen(race: int)        # lock in this race (Races.RANDOM = random)

const UI = preload("res://scripts/ui/theme.gd")
const Hud = preload("res://scripts/ui/ltw_hud.gd")
const REF := Vector2(1280, 720)
const CARD_W := 192.0
const CARD_H := 300.0
const GAP := 10.0

var races: Array = []           # [{name, tag, lines, col}]
var towers: Array = []          # per race: [[icon id, name, tip], ...]
var icons := {}                 # icon id -> Texture2D (the LTW HUD renders them)
var game = null                 # set by the mode (chat / the pause menu keep their keys)
var _root: Control
var _cards: Array = []          # [{"p": Panel, "chips": HFlowContainer, "icons": [TextureRect], "lock": Label}]
var _focus := 0
var _locked := -1
var _time: Label
var _title: Label
var _strip: HBoxContainer
var _strip_cols: Array = []     # [[TextureRect, name Label, tip Label]]
var _keys: Label
var _stick_t := 0.0
var _shown_focus := -2
var _last: Dictionary = {}


func _ready() -> void:
	layer = 4
	_root = Control.new()
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_root)
	var dim := ColorRect.new()
	dim.color = Color(0.04, 0.03, 0.08, 0.55)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.add_child(dim)
	_title = _lbl(_root, 34, Hud.GOLD, true, 8)
	_title.text = "PICK YOUR BUILDER"
	_title.position = Vector2(0, 26)
	_title.size = Vector2(REF.x, 44)
	_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	var tp := PanelContainer.new()
	tp.add_theme_stylebox_override("panel", Hud.sb(Hud.PANEL, Hud.GOLD, 3, 12, 14, 4))
	tp.position = Vector2(REF.x - 150, 26)
	tp.size = Vector2(120, 44)
	tp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(tp)
	_time = _lbl(tp, 26, Hud.CREAM, true, 4)
	_time.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_keys = _lbl(_root, 15, Hud.MUTED, true, 4)
	_keys.position = Vector2(0, 632)
	_keys.size = Vector2(REF.x, 24)
	_keys.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	visible = false


func _lbl(parent: Node, size: int, c := Hud.CREAM, bold := false, outline := 5) -> Label:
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


## Build the cards once races / towers are set.
func setup(r: Array, t: Array) -> void:
	races = r
	towers = t
	var n := races.size() + 1
	var x0 := (REF.x - n * CARD_W - (n - 1) * GAP) * 0.5
	for i in n:
		var rnd := i == races.size()
		var col: Color = Color(0.75, 0.72, 0.85) if rnd else races[i].col
		var p := Panel.new()
		p.position = Vector2(x0 + i * (CARD_W + GAP), 92)
		p.size = Vector2(CARD_W, CARD_H)
		p.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_root.add_child(p)
		var band := Panel.new()
		band.add_theme_stylebox_override("panel", Hud.sb(col.darkened(0.15), Color(0, 0, 0, 0), 0, 10, 0, 0))
		band.position = Vector2(6, 6)
		band.size = Vector2(CARD_W - 12, 46)
		band.mouse_filter = Control.MOUSE_FILTER_IGNORE
		p.add_child(band)
		var nm := _lbl(band, 20 if not rnd else 22, Hud.CREAM, true, 6)
		nm.text = "RANDOM" if rnd else str(races[i].name)
		nm.size = band.size
		nm.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		nm.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		var tag := _lbl(p, 15, col.lightened(0.35), true, 4)
		tag.text = "Any race, by chance" if rnd else str(races[i].tag)
		tag.position = Vector2(0, 56)
		tag.size = Vector2(CARD_W, 22)
		tag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		var ics: Array = []
		if not rnd:
			for j in towers[i].size():
				var tr := TextureRect.new()
				tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
				tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
				tr.size = Vector2(34, 34)
				tr.position = Vector2(8 + j * 35.5, 84)
				tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
				p.add_child(tr)
				ics.append(tr)
		else:
			var q := _lbl(p, 64, Hud.GOLD, true, 8)
			q.text = "?"
			q.position = Vector2(0, 70)
			q.size = Vector2(CARD_W, 80)
			q.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		var lines: Array = ["A random race", "Revealed when", "the pick ends"] if rnd else races[i].lines
		for j in lines.size():
			var l := _lbl(p, 13, Hud.CREAM, false, 3)
			l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART   # (before the size: it would grow to the unwrapped text)
			l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
			l.position = Vector2(8, 130 + j * 30)
			l.size = Vector2(CARD_W - 16, 28)
			l.text = str(lines[j])
		var chips := HFlowContainer.new()
		chips.position = Vector2(8, 238)
		chips.size = Vector2(CARD_W - 16, 56)
		chips.add_theme_constant_override("h_separation", 4)
		chips.add_theme_constant_override("v_separation", 3)
		chips.mouse_filter = Control.MOUSE_FILTER_IGNORE
		p.add_child(chips)
		var lock := _lbl(p, 22, Hud.GREEN, true, 7)
		lock.text = "LOCKED IN"
		lock.position = Vector2(0, 196)
		lock.size = Vector2(CARD_W, 30)
		lock.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		lock.rotation_degrees = -6
		lock.visible = false
		_cards.append({"p": p, "chips": chips, "icons": ics, "lock": lock, "col": col})
	# The focused race's gadgets, one column each.
	var sp := PanelContainer.new()
	sp.add_theme_stylebox_override("panel", Hud.sb(Hud.PANEL, Hud.EDGE, 2, 12, 12, 8))
	sp.position = Vector2(40, 404)
	sp.size = Vector2(REF.x - 80, 270)
	sp.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(sp)
	_strip = HBoxContainer.new()
	_strip.add_theme_constant_override("separation", 10)
	_strip.mouse_filter = Control.MOUSE_FILTER_IGNORE
	sp.add_child(_strip)
	for j in 5:
		var v := VBoxContainer.new()
		v.custom_minimum_size = Vector2(228, 0)
		v.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_strip.add_child(v)
		var tr := TextureRect.new()
		tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		tr.custom_minimum_size = Vector2(0, 110)
		tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
		v.add_child(tr)
		var nm := _lbl(v, 17, Hud.GOLD, true, 5)
		nm.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		var tip := _lbl(v, 14, Hud.CREAM, false, 3)
		tip.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		tip.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		tip.custom_minimum_size = Vector2(228, 0)
		_strip_cols.append([tr, nm, tip])
	_root.move_child(_keys, -1)
	_fit()


func _fit() -> void:
	var vs := get_viewport().get_visible_rect().size
	var s := minf(vs.x / REF.x, vs.y / REF.y)
	_root.scale = Vector2(s, s)
	_root.position = (vs - REF * s) * 0.5
	_root.size = REF


## t: seconds left (-1 hides the card). mine: my locked race (-1 none). picks: [[name, Color, race]].
func show_pick(t: int, mine: int, picks: Array) -> void:
	var on := t >= 0 and not _cards.is_empty()
	if on != visible:
		visible = on
	if not on:
		return
	_locked = mine
	if mine >= 0:
		_focus = mine
	_time.text = "0:%02d" % t
	for i in _cards.size():
		var c: Dictionary = _cards[i]
		var chips: HFlowContainer = c.chips
		for ch in chips.get_children():
			ch.queue_free()
		for pk in picks:
			if int(pk[2]) == i:
				var cp := PanelContainer.new()
				cp.add_theme_stylebox_override("panel", Hud.sb((pk[1] as Color).darkened(0.35), pk[1], 2, 6, 5, 1))
				cp.mouse_filter = Control.MOUSE_FILTER_IGNORE
				chips.add_child(cp)
				var l := _lbl(cp, 11, Hud.CREAM, true, 2)
				l.text = str(pk[0]).left(10)
	_refresh()


func _refresh() -> void:
	for i in _cards.size():
		var c: Dictionary = _cards[i]
		var p: Panel = c.p
		var foc := i == _focus
		var lk := i == _locked
		var border: Color = Hud.GREEN if lk else (Hud.GOLD if foc else Hud.EDGE)
		p.add_theme_stylebox_override("panel", Hud.sb(Color(0.12, 0.1, 0.19, 0.96) if not foc else Color(0.18, 0.15, 0.28, 0.98), border, 4 if foc or lk else 2, 12, 0, 0, 6))
		p.position.y = 84 if foc else 92
		(c.lock as Label).visible = lk
		var ics: Array = c.icons
		for j in ics.size():
			(ics[j] as TextureRect).texture = icons.get(str(towers[i][j][0]))
	if _shown_focus != _focus:
		_shown_focus = _focus
	for j in _strip_cols.size():
		var col: Array = _strip_cols[j]
		var have: bool = _focus < towers.size() and j < towers[_focus].size()
		(col[0] as TextureRect).texture = icons.get(str(towers[_focus][j][0])) if have else null
		(col[1] as Label).text = str(towers[_focus][j][1]) if have else ("?" if j == 2 else "")
		(col[2] as Label).text = str(towers[_focus][j][2]) if have else ("A random race" if j == 2 else "")
	var pad: bool = Hud.Controls.using_pad
	if _locked >= 0:
		_keys.text = "LOCKED IN"
	else:
		_keys.text = "D-pad: choose    A: lock in    Y: random" if pad else "A / D: choose    Enter / click: lock in    R: random"


func _process(dt: float) -> void:
	if not visible:
		return
	_fit()
	_stick_t -= dt
	if _locked < 0 and _stick_t <= 0.0:
		var x := Input.get_joy_axis(0, JOY_AXIS_LEFT_X) if Input.get_connected_joypads().size() > 0 else 0.0
		if absf(x) > 0.6:
			_move(1 if x > 0.0 else -1)
			_stick_t = 0.28


func _move(d: int) -> void:
	_focus = wrapi(_focus + d, 0, _cards.size())
	_refresh()


func _lock(i: int) -> void:
	if _locked >= 0 or i < 0 or i >= _cards.size():
		return
	_focus = i
	chosen.emit(i)
	_refresh()


func _card_at(sp: Vector2) -> int:
	var lp := (sp - _root.position) / _root.scale.x
	for i in _cards.size():
		var p: Panel = _cards[i].p
		if Rect2(p.position, p.size).has_point(lp):
			return i
	return -1


func _input(e: InputEvent) -> void:
	if not visible or (game != null and game.hud != null and game.hud.blocking()):
		return   # (chat, the pause menu...)
	var used := true
	if e is InputEventMouseMotion:
		var i := _card_at(e.position)
		if i >= 0 and i != _focus and _locked < 0:
			_focus = i
			_refresh()
		used = false
	elif e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
		var i := _card_at(e.position)
		if i >= 0:
			_lock(i)
		else:
			used = false
	elif e is InputEventKey and e.pressed and not e.echo:
		var k: int = e.physical_keycode if e.physical_keycode != 0 else e.keycode
		match k:
			KEY_LEFT, KEY_A:
				if _locked < 0:
					_move(-1)
			KEY_RIGHT, KEY_D:
				if _locked < 0:
					_move(1)
			KEY_ENTER, KEY_KP_ENTER, KEY_SPACE:
				_lock(_focus)
			KEY_R:
				_lock(_cards.size() - 1)
			_:
				if k >= KEY_1 and k < KEY_1 + _cards.size():
					if _locked < 0:
						_focus = k - KEY_1
						_refresh()
				else:
					used = false
	elif e is InputEventJoypadButton and e.pressed:
		match e.button_index:
			JOY_BUTTON_DPAD_LEFT:
				if _locked < 0:
					_move(-1)
			JOY_BUTTON_DPAD_RIGHT:
				if _locked < 0:
					_move(1)
			JOY_BUTTON_A:
				_lock(_focus)
			JOY_BUTTON_Y:
				_lock(_cards.size() - 1)
			_:
				used = false
	else:
		used = false
	if used:
		get_viewport().set_input_as_handled()


## Labs: press like a player would (key / pad button / a click on card i).
func lab_key(code: int) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.pressed = true
	_input(e)


func lab_pad(button: int) -> void:
	var e := InputEventJoypadButton.new()
	e.button_index = button
	e.pressed = true
	e.device = -1
	_input(e)


func focus() -> int:
	return _focus
