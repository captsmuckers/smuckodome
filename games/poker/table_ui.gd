extends CanvasLayer
## Backyard Poker: your own screen. Your hole cards, the betting panel when it's your turn, what you
## peeked at, and the cheat meters. Reads the state the server sends you (mode._cs); sends your
## betting choice back with mode.send_act(). Everything here is client-side and per player.
##
## Betting panel, any device: move left/right (A/D, stick) picks FOLD / CHECK-CALL / RAISE / ALL IN,
## move up/down (W/S, stick) or the mouse wheel sets the raise, {jump} or {grab} confirms.

const Cards = preload("res://games/poker/cards.gd")
const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")
const ATLAS := "res://games/poker/cards.png"
const CW := 140
const CH := 190

var mode = null
var _tex: Texture2D = null
var _root: Control
var _cards: Array = []        # 2 TextureRect
var _hand_l: Label
var _panel: HBoxContainer
var _boxes: Array = []        # [PanelContainer, Label]
var _timer_bg: ColorRect
var _timer_fill: ColorRect
var _hint: Label
var _peek_l: Label
var _note_l: Label
var _meter_bg: ColorRect
var _meter_fill: ColorRect
var _meter_l: Label
var _turn_l: Label

var sel := 1
var amount := 0
var _tid := -1               # turn id we already answered
var _seen_tid := -1
var _rep_t := 0.0
var _rep_dir := 0
var _note_t := 0.0
var _last_note := ""
var _was_turn := false


func _init(m) -> void:
	mode = m
	layer = 5


func _ready() -> void:
	if ResourceLoader.exists(ATLAS):
		_tex = load(ATLAS)
	_root = Control.new()
	_root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_root)

	# your hole cards, bottom centre (above the HUD's prompt line)
	var cbox := HBoxContainer.new()
	cbox.add_theme_constant_override("separation", 8)
	cbox.anchor_left = 0.5
	cbox.anchor_right = 0.5
	cbox.anchor_top = 1.0
	cbox.anchor_bottom = 1.0
	cbox.offset_left = -118
	cbox.offset_right = 118
	cbox.offset_top = -268
	cbox.offset_bottom = -110
	cbox.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(cbox)
	for i in 2:
		var tr := TextureRect.new()
		tr.custom_minimum_size = Vector2(112, 152)
		tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
		cbox.add_child(tr)
		_cards.append(tr)
	_hand_l = _label(22, Color(1, 0.95, 0.7))
	_hand_l.anchor_left = 0.5
	_hand_l.anchor_right = 0.5
	_hand_l.anchor_top = 1.0
	_hand_l.anchor_bottom = 1.0
	_hand_l.offset_left = -300
	_hand_l.offset_right = 300
	_hand_l.offset_top = -108
	_hand_l.offset_bottom = -78
	_hand_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER

	# betting panel (only on your turn), right of the cards
	_panel = HBoxContainer.new()
	_panel.add_theme_constant_override("separation", 10)
	_panel.anchor_left = 0.5
	_panel.anchor_right = 0.5
	_panel.anchor_top = 1.0
	_panel.anchor_bottom = 1.0
	_panel.offset_left = -330
	_panel.offset_right = 330
	_panel.offset_top = -380
	_panel.offset_bottom = -296
	_panel.alignment = BoxContainer.ALIGNMENT_CENTER
	_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(_panel)
	for i in 4:
		var pc := PanelContainer.new()
		pc.custom_minimum_size = Vector2(150, 76)
		pc.mouse_filter = Control.MOUSE_FILTER_IGNORE
		var l := Label.new()
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		l.add_theme_font_override("font", UI.bold())
		l.add_theme_font_size_override("font_size", 20)
		pc.add_child(l)
		_panel.add_child(pc)
		_boxes.append([pc, l])
	_timer_bg = ColorRect.new()
	_timer_bg.color = Color(0, 0, 0, 0.55)
	_timer_bg.anchor_left = 0.5
	_timer_bg.anchor_right = 0.5
	_timer_bg.anchor_top = 1.0
	_timer_bg.anchor_bottom = 1.0
	_timer_bg.offset_left = -320
	_timer_bg.offset_right = 320
	_timer_bg.offset_top = -290
	_timer_bg.offset_bottom = -280
	_timer_bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(_timer_bg)
	_timer_fill = ColorRect.new()
	_timer_fill.color = UI.YELLOW
	_timer_fill.anchor_bottom = 1.0
	_timer_fill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_timer_bg.add_child(_timer_fill)
	_turn_l = _label(30, UI.YELLOW)
	_turn_l.anchor_left = 0.5
	_turn_l.anchor_right = 0.5
	_turn_l.anchor_top = 1.0
	_turn_l.anchor_bottom = 1.0
	_turn_l.offset_left = -400
	_turn_l.offset_right = 400
	_turn_l.offset_top = -424
	_turn_l.offset_bottom = -386
	_turn_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_hint = _label(17, Color(1, 1, 1, 0.9))
	_hint.anchor_left = 0.5
	_hint.anchor_right = 0.5
	_hint.anchor_top = 1.0
	_hint.anchor_bottom = 1.0
	_hint.offset_left = -500
	_hint.offset_right = 500
	_hint.offset_top = -78
	_hint.offset_bottom = -52
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER

	# cheat meter (peek / sleeve), above the cards
	_meter_bg = ColorRect.new()
	_meter_bg.color = Color(0, 0, 0, 0.55)
	_meter_bg.anchor_left = 0.5
	_meter_bg.anchor_right = 0.5
	_meter_bg.anchor_top = 1.0
	_meter_bg.anchor_bottom = 1.0
	_meter_bg.offset_left = -150
	_meter_bg.offset_right = 150
	_meter_bg.offset_top = -296
	_meter_bg.offset_bottom = -280
	_meter_bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(_meter_bg)
	_meter_fill = ColorRect.new()
	_meter_fill.color = UI.RED
	_meter_fill.anchor_bottom = 1.0
	_meter_fill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_meter_bg.add_child(_meter_fill)
	_meter_l = _label(18, Color(1, 0.8, 0.8))
	_meter_l.anchor_left = 0.5
	_meter_l.anchor_right = 0.5
	_meter_l.anchor_top = 1.0
	_meter_l.anchor_bottom = 1.0
	_meter_l.offset_left = -300
	_meter_l.offset_right = 300
	_meter_l.offset_top = -324
	_meter_l.offset_bottom = -298
	_meter_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER

	# what you peeked at (right side) and private notes
	_peek_l = _label(20, Color(0.8, 0.95, 1.0))
	_peek_l.anchor_left = 1.0
	_peek_l.anchor_right = 1.0
	_peek_l.offset_left = -420
	_peek_l.offset_right = -20
	_peek_l.offset_top = 120
	_peek_l.offset_bottom = 400
	_peek_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_note_l = _label(26, Color(0.75, 1, 0.75))
	_note_l.anchor_left = 0.5
	_note_l.anchor_right = 0.5
	_note_l.offset_left = -400
	_note_l.offset_right = 400
	_note_l.offset_top = 150
	_note_l.offset_bottom = 190
	_note_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	if OS.get_cmdline_user_args().has("--no-hud"):
		visible = false


func _label(size: int, c: Color) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_constant_override("outline_size", 8)
	l.add_theme_color_override("font_outline_color", Color.BLACK)
	l.add_theme_color_override("font_color", c)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(l)
	return l


func card_tex(c: int) -> Texture2D:
	if _tex == null:
		return null
	var at := AtlasTexture.new()
	at.atlas = _tex
	var col := 13 if c < 0 else c / 4
	var row := 0 if c < 0 else c % 4
	at.region = Rect2(col * CW, row * CH, CW, CH)
	return at


func _hud():
	return mode.game.hud if mode != null and mode.game != null else null


func _k(a: String) -> String:
	var h = _hud()
	return h.key_of(a) if h != null else a


func _fill(t: String) -> String:
	var h = _hud()
	return h._fill(t) if h != null else t


## Short name for two hole cards before the flop: "Pocket Kings", "Ace-King suited".
static func preflop_name(h: Array) -> String:
	var a: int = Cards.rank(h[0])
	var b: int = Cards.rank(h[1])
	if a == b:
		return "Pocket %s" % Cards.RANK_PLURAL[a]
	var hi := maxi(a, b)
	var lo := mini(a, b)
	return "%s-%s %s" % [Cards.RANK_WORD[hi], Cards.RANK_WORD[lo], "suited" if Cards.suit(h[0]) == Cards.suit(h[1]) else "offsuit"]


func _process(dt: float) -> void:
	if mode == null:
		return
	var cs: Dictionary = mode._cs
	var me: int = int(cs.get("me", -1))
	var hole: Array = cs.get("hole", [])
	var board: Array = cs.get("brd", [])
	# hole cards
	for i in 2:
		var tr: TextureRect = _cards[i]
		tr.visible = i < hole.size()
		if tr.visible:
			var c: int = hole[i]
			if int(tr.get_meta("c", -9)) != c:
				tr.set_meta("c", c)
				tr.texture = card_tex(c)
	var seats: Array = cs.get("s", [])
	var folded := me >= 0 and me < seats.size() and (int(seats[me][4]) & 2) != 0
	for tr in _cards:
		tr.modulate = Color(1, 1, 1, 0.45) if folded else Color.WHITE
	if hole.size() == 2:
		var txt := preflop_name(hole) if board.size() < 3 else Cards.describe(Cards.eval(hole + board))
		_hand_l.text = ("(folded) " if folded else "") + txt
	elif me >= 0 and me < seats.size() and int(seats[me][1]) <= 0 and str(cs.get("st", "")) != "done":
		_hand_l.text = "BUSTED: slap chairs to spill chips, carry them to YOUR chair to buy back in"
	else:
		_hand_l.text = "" if me >= 0 else "Watching: the table is full. Heckle freely."

	# my turn?
	var my_turn: bool = me >= 0 and int(cs.get("act", -1)) == me and str(cs.get("st", "")) == "bet" and cs.has("opt")
	var tid: int = int(cs.get("tid", -1))
	if my_turn and tid != _seen_tid:
		_seen_tid = tid
		sel = 1
		amount = int(cs.opt.get("min", 0))
		Audio.ui("announce", 1.0)
	if my_turn and not _was_turn:
		pass
	_was_turn = my_turn
	var answered := tid == _tid
	_panel.visible = my_turn and not answered
	_timer_bg.visible = _panel.visible
	_turn_l.visible = _panel.visible
	if _panel.visible:
		_turn_l.text = "YOUR TURN  ·  %d" % ceili(float(cs.get("at", 0.0)))
		_panel_input(cs, dt)
		_draw_panel(cs)
		var frac := clampf(float(cs.get("at", 0.0)) / maxf(float(cs.get("tt", 1.0)), 0.1), 0.0, 1.0)
		_timer_fill.anchor_right = frac
		_timer_fill.offset_right = 0
		_timer_fill.color = UI.YELLOW if frac > 0.3 else UI.RED
		_hint.text = "%s/%s choose    %s/%s or wheel: amount    %s or %s: confirm" % [_k("move_left"), _k("move_right"), _k("move_up"), _k("move_down"), _k("jump"), _k("grab")]
	else:
		_hint.text = ""   # (the seated controls are in the HUD's prompt line: mode.drive_prompt_for)

	# cheat meter
	var pt := float(cs.get("pt", 0.0))
	var sw := float(cs.get("sw", 0.0))
	_meter_bg.visible = pt > 0.0 or sw > 0.0
	_meter_l.visible = _meter_bg.visible
	if _meter_bg.visible:
		var v := maxf(pt, sw)
		_meter_fill.anchor_right = clampf(v, 0.0, 1.0)
		_meter_fill.offset_right = 0
		_meter_l.text = ("PEEKING at %s... don't let Grandma see!" % str(cs.get("ptn", "?"))) if pt > 0.0 else "SLEEVE SWAP... keep it casual..."
	# peeks
	var pk: Dictionary = cs.get("pk", {})
	var lines: Array = []
	for si in pk:
		var nm := "?"
		if int(si) < seats.size():
			nm = str(seats[int(si)][0])
		var cl: Array = []
		for c in pk[si]:
			cl.append(Cards.long(int(c)))
		lines.append("You peeked: %s has the %s" % [nm, ", ".join(PackedStringArray(cl))])
	_peek_l.text = "\n".join(PackedStringArray(lines))
	# private notes
	var note := str(cs.get("note", ""))
	var nid := str(cs.get("nid", ""))
	if note != "" and nid != _last_note:
		_last_note = nid
		_note_t = 4.0
		_note_l.text = note
	_note_t = maxf(_note_t - dt, 0.0)
	_note_l.modulate.a = clampf(_note_t, 0.0, 1.0)


func _focused() -> bool:
	var h = _hud()
	return get_window().has_focus() and not (h != null and h.blocking())


func _panel_input(cs: Dictionary, dt: float) -> void:
	if not _focused():
		return
	var o: Dictionary = cs.opt
	var step := maxi(int(cs.get("bb", 10)), 1)
	if Input.is_action_just_pressed("move_left"):
		sel = posmod(sel - 1, 4)
		Audio.ui("click", 0.6)
	if Input.is_action_just_pressed("move_right"):
		sel = posmod(sel + 1, 4)
		Audio.ui("click", 0.6)
	var dir := 0
	if Input.is_action_pressed("move_up"):
		dir = 1
	elif Input.is_action_pressed("move_down"):
		dir = -1
	if dir != 0:
		if dir != _rep_dir:
			_rep_dir = dir
			_rep_t = 0.35
			_bump(dir * step, o)
		else:
			_rep_t -= dt
			if _rep_t <= 0.0:
				_rep_t = 0.06
				_bump(dir * step, o)
	else:
		_rep_dir = 0
	if Input.is_action_just_pressed("jump") or Input.is_action_just_pressed("grab"):
		_confirm(cs)


func _bump(d: int, o: Dictionary) -> void:
	if not bool(o.get("raise", false)):
		return
	sel = 2
	amount = clampi(amount + d, int(o.get("min", 0)), int(o.get("max", 0)))


func _input(e: InputEvent) -> void:
	if not _panel.visible or mode == null or not mode._cs.has("opt"):
		return
	if e is InputEventMouseButton and e.pressed and e.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		var step := maxi(int(mode._cs.get("bb", 10)), 1)
		_bump(step if e.button_index == MOUSE_BUTTON_WHEEL_UP else -step, mode._cs.opt)


func _confirm(cs: Dictionary) -> void:
	var o: Dictionary = cs.opt
	var to_call: int = int(o.get("call", 0))
	var kind := ""
	var amt := 0
	match sel:
		0: kind = "fold"
		1: kind = "check" if to_call == 0 else "call"
		2:
			if not bool(o.get("raise", false)):
				kind = "check" if to_call == 0 else "call"
			else:
				kind = "raise"
				amt = amount
		3: kind = "allin"
	_tid = int(cs.get("tid", -1))
	Audio.ui("click", 1.0)
	mode.send_act(kind, amt)


func _draw_panel(cs: Dictionary) -> void:
	var o: Dictionary = cs.opt
	var to_call: int = int(o.get("call", 0))
	var stack: int = int(o.get("stack", 0))
	var can_raise: bool = bool(o.get("raise", false))
	var cb: int = int(o.get("cb", 0))
	amount = clampi(amount, int(o.get("min", 0)), int(o.get("max", 0)))
	var texts := [
		"FOLD",
		("CHECK" if to_call == 0 else ("CALL\nALL IN %d" % stack if to_call >= stack else "CALL\n%d" % to_call)),
		(("BET\n%d" if cb == 0 else "RAISE TO\n%d") % amount) if can_raise else "(no raise)",
		"ALL IN\n%d" % (stack + int(o.get("mine", 0))),
	]
	var cols := [UI.RED, UI.GREEN, UI.ORANGE, UI.BLUE]
	for i in 4:
		var pc: PanelContainer = _boxes[i][0]
		var l: Label = _boxes[i][1]
		l.text = texts[i]
		var on := i == sel
		var bg: Color = cols[i] if on else Color(cols[i], 0.35)
		pc.add_theme_stylebox_override("panel", UI.box(bg, 12, 4 if on else 2, 5 if on else 2, UI.YELLOW if on else UI.INK))
		l.add_theme_color_override("font_color", Color.WHITE if on else Color(1, 1, 1, 0.75))
		pc.scale = Vector2.ONE * (1.08 if on else 1.0)
		pc.pivot_offset = pc.size * 0.5
