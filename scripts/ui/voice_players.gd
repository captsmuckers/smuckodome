extends VBoxContainer
## Pause menu: everyone in the lobby. The host has a HOST tag. For everyone else: a voice mute toggle
## (saved by name in user://settings.cfg [voice] muted; only on your side, they still hear you), KICK
## (the host only, press twice to confirm) and VOTE KICK (anyone; scripts/kick.gd). While a vote kick
## runs, a Yes / No row sits on top.

const UI = preload("res://scripts/ui/theme.gd")
const VoicePrefs = preload("res://scripts/voice.gd")

var _box: VBoxContainer
var _scroll: ScrollContainer


func _ready() -> void:
	add_theme_constant_override("separation", 6)
	var t := Label.new()
	t.text = "PLAYERS"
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
	_kickrow = HBoxContainer.new()
	_kickrow.add_theme_constant_override("separation", 8)
	add_child(_kickrow)
	move_child(_kickrow, 0)
	visibility_changed.connect(refresh)
	Net.players_updated.connect(func():
		if is_visible_in_tree():
			refresh())
	Net.kick.changed.connect(func():
		if is_visible_in_tree():
			_refresh_vote())
	refresh()


var _kickrow: HBoxContainer
var _armed := {}   # peer -> Button waiting for the confirm press


## The running vote kick: "Kick Bob? 1/3 yes  [Yes] [No]".
func _refresh_vote() -> void:
	for c in _kickrow.get_children():
		c.queue_free()
	var st: Dictionary = Net.kick.state
	_kickrow.visible = not st.is_empty()
	if st.is_empty():
		return
	var l := Label.new()
	l.text = "KICK %s?  %d/%d yes, need %d  ·  %d s" % [st.name, int(st.yes), (st.voters as Array).size(), int(st.need), int(st.t)]
	l.size_flags_horizontal = SIZE_EXPAND_FILL
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", 15)
	l.add_theme_color_override("font_color", UI.RED)
	_kickrow.add_child(l)
	if not Net.kick.can_vote():
		return
	var mv: int = Net.kick.my_vote()
	for yes in [true, false]:
		var b := Button.new()
		b.text = "Yes" if yes else "No"
		b.custom_minimum_size = Vector2(60, 30)
		var on: bool = mv == (1 if yes else -1)
		UI.paint(b, (UI.RED if yes else UI.GREEN) if on else UI.PAPER, Color.WHITE if on else UI.INK, 14)
		b.pressed.connect(func(): Net.kick.request_vote(yes))
		_kickrow.add_child(b)


func _process(_dt: float) -> void:
	if is_visible_in_tree() and not Net.kick.state.is_empty() and Engine.get_process_frames() % 15 == 0:
		_refresh_vote()   # the countdown


func refresh() -> void:
	for c in _box.get_children():
		c.queue_free()
	_refresh_vote()
	_armed.clear()
	var muted: Array = VoicePrefs.pref("muted")
	var n := 0
	var me := multiplayer.get_unique_id()
	var ids: Array = Net.players.keys()
	ids.sort_custom(func(a, b): return int(Net.players[a].get("seq", 0)) < int(Net.players[b].get("seq", 0)))
	for pid in ids:
		var nm := str(Net.players[pid].name)
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 8)
		if Net.players[pid].get("host", false):
			var tag := Label.new()
			tag.text = "HOST"
			tag.tooltip_text = "The lobby host: can start the next game and kick players"
			tag.mouse_filter = MOUSE_FILTER_PASS
			tag.add_theme_font_override("font", UI.bold())
			tag.add_theme_font_size_override("font_size", 12)
			tag.add_theme_color_override("font_color", UI.INK)
			var sb := UI.box(UI.YELLOW, 6, 2, 0)
			sb.content_margin_left = 5
			sb.content_margin_right = 5
			tag.add_theme_stylebox_override("normal", sb)
			tag.size_flags_vertical = SIZE_SHRINK_CENTER
			h.add_child(tag)
		var l := Label.new()
		l.text = nm + ("  (you)" if pid == me else "") + ("  [bot]" if Net.players[pid].get("bot", false) else "")
		l.size_flags_horizontal = SIZE_EXPAND_FILL
		l.add_theme_font_size_override("font_size", 16)
		l.add_theme_color_override("font_color", UI.INK)
		h.add_child(l)
		_box.add_child(h)
		if pid == me:
			continue
		n += 1
		if Net.i_am_host() and not (pid == 1 and not Net.dedicated):
			var k := Button.new()
			k.text = "Kick"
			k.tooltip_text = "Disconnect %s (they can't rejoin for 5 minutes)" % nm
			k.custom_minimum_size = Vector2(70, 30)
			UI.paint(k, UI.PAPER, UI.RED, 14)
			k.pressed.connect(_kick_pressed.bind(pid, k))
			h.add_child(k)
		elif not (pid == 1 and not Net.dedicated):
			var vk := Button.new()
			vk.text = "Vote kick"
			vk.tooltip_text = "Start a vote to kick %s (more than half of the others must agree in 30 s)" % nm
			vk.custom_minimum_size = Vector2(90, 30)
			vk.disabled = not Net.kick.state.is_empty()
			UI.paint(vk, UI.PAPER, UI.RED, 14)
			vk.pressed.connect(func(): Net.kick.request_votekick(pid))
			h.add_child(vk)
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
	_scroll.custom_minimum_size = Vector2(420, mini(n + 1, 6) * 34)
	_title().text = "PLAYERS" if n > 0 else "Nobody else here yet."


func _title() -> Label:
	for c in get_children():
		if c is Label:
			return c
	return null


## Kick needs a second press within 3 s ("Sure?").
func _kick_pressed(pid: int, b: Button) -> void:
	if _armed.get(pid) == b:
		_armed.erase(pid)
		Net.kick.request_kick(pid)
		return
	_armed[pid] = b
	b.text = "Sure?"
	UI.paint(b, UI.RED, Color.WHITE, 14)
	get_tree().create_timer(3.0).timeout.connect(func():
		if is_instance_valid(b) and _armed.get(pid) == b:
			_armed.erase(pid)
			b.text = "Kick"
			UI.paint(b, UI.PAPER, UI.RED, 14))


func _paint(b: Button) -> void:
	b.text = "Muted" if b.button_pressed else "Mute"
	UI.paint(b, UI.RED if b.button_pressed else UI.PAPER, Color.WHITE if b.button_pressed else UI.INK, 14)
