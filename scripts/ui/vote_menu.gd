extends Control
## Lobby vote menu (V / Y): a card per game with a picture of its level, what kind of game it is,
## the one-line goal, and who voted for it. Click a card (or focus it + A) to vote.

const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")
const Intros = preload("res://scripts/intros.gd")
const Lobby = preload("res://scripts/modes/lobby.gd")

var cards := {}        # mode id -> {"button", "voters" Label}
var my_vote := ""
var _status: Label


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = UI.make()
	visible = false
	var dim := ColorRect.new()
	dim.color = Color(UI.INK, 0.6)
	dim.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(dim)
	var m := MarginContainer.new()
	m.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for side in ["left", "right"]:
		m.add_theme_constant_override("margin_" + side, 40)
	m.add_theme_constant_override("margin_top", 26)
	m.add_theme_constant_override("margin_bottom", 26)
	add_child(m)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	m.add_child(v)
	var head := HBoxContainer.new()
	v.add_child(head)
	var t := Label.new()
	t.text = "WHAT ARE WE PLAYING?"
	t.add_theme_font_override("font", UI.bold())
	t.add_theme_font_size_override("font_size", 34)
	t.add_theme_color_override("font_color", UI.YELLOW)
	t.size_flags_horizontal = SIZE_EXPAND_FILL
	head.add_child(t)
	_status = Label.new()
	_status.add_theme_font_override("font", UI.bold())
	_status.add_theme_font_size_override("font_size", 18)
	_status.add_theme_color_override("font_color", UI.CREAM)
	_status.size_flags_vertical = SIZE_SHRINK_CENTER
	head.add_child(_status)
	var close := Button.new()
	close.text = "Back to the yard"
	UI.paint(close, UI.PAPER, UI.INK, 16)
	close.pressed.connect(func(): get_parent().close_vote())
	head.add_child(close)
	var sc := ScrollContainer.new()
	sc.size_flags_vertical = SIZE_EXPAND_FILL
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	v.add_child(sc)
	var g := GridContainer.new()
	g.columns = 5
	g.add_theme_constant_override("h_separation", 14)
	g.add_theme_constant_override("v_separation", 14)
	g.size_flags_horizontal = SIZE_EXPAND_FILL
	sc.add_child(g)
	for gm in Lobby.GAMES:
		g.add_child(_card(gm[0], gm[1], gm[2]))
	g.add_child(_card("random", "SURPRISE ME", "?"))


func _card(id: String, title: String, kind: String) -> Control:
	var b := Button.new()
	b.custom_minimum_size = Vector2(228, 250)
	b.size_flags_horizontal = SIZE_EXPAND_FILL
	b.toggle_mode = false
	UI.paint(b, UI.CREAM, UI.INK, 14)
	b.pressed.connect(_vote.bind(id))
	var v := VBoxContainer.new()
	v.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	v.offset_left = 8
	v.offset_right = -8
	v.offset_top = 8
	v.offset_bottom = -8
	v.add_theme_constant_override("separation", 4)
	v.mouse_filter = MOUSE_FILTER_IGNORE
	b.add_child(v)
	var img := TextureRect.new()
	img.custom_minimum_size = Vector2(0, 112)
	img.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	img.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	img.texture = _picture(id)
	img.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(img)
	var top := HBoxContainer.new()
	top.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(top)
	var n := Label.new()
	n.text = title
	n.add_theme_font_override("font", UI.bold())
	n.add_theme_font_size_override("font_size", 16)
	n.add_theme_color_override("font_color", UI.INK)
	n.size_flags_horizontal = SIZE_EXPAND_FILL
	n.clip_text = true
	n.mouse_filter = MOUSE_FILTER_IGNORE
	top.add_child(n)
	var tag := Label.new()
	tag.text = kind.to_upper()
	tag.add_theme_font_override("font", UI.bold())
	tag.add_theme_font_size_override("font_size", 11)
	tag.add_theme_color_override("font_color", UI.BLUE if kind != "Teams" else UI.RED)
	tag.mouse_filter = MOUSE_FILTER_IGNORE
	top.add_child(tag)
	var goal := Label.new()
	goal.text = (str(Intros.CARDS[id].goal) if Intros.CARDS.has(id) else "Can't decide? Let fate pick.").replace("{vote}", "V")
	goal.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	goal.add_theme_font_size_override("font_size", 12)
	goal.add_theme_color_override("font_color", UI.MUTED)
	goal.size_flags_vertical = SIZE_EXPAND_FILL
	goal.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(goal)
	var voters := Label.new()
	voters.add_theme_font_override("font", UI.bold())
	voters.add_theme_font_size_override("font_size", 13)
	voters.add_theme_color_override("font_color", UI.GREEN.darkened(0.2))
	voters.clip_text = true
	voters.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(voters)
	cards[id] = {"button": b, "voters": voters}
	return b


## Level picture: Godot's import, or the raw file from a content update. Falls back to a plain colour.
func _picture(id: String) -> Texture2D:
	var path := "res://ui/levels/%s.png" % id
	if ResourceLoader.exists(path):
		var t = load(path)
		if t is Texture2D:
			return t
	if FileAccess.file_exists(path):
		var img := Image.load_from_file(path)
		if img != null:
			return ImageTexture.create_from_image(img)
	var im := Image.create(16, 9, false, Image.FORMAT_RGB8)
	im.fill(UI.BLUE.darkened(0.3) if id != "random" else UI.YELLOW)
	return ImageTexture.create_from_image(im)


func open() -> void:
	visible = true
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	var first = cards.get(my_vote, cards.get(Lobby.GAMES[0][0]))
	first.button.grab_focus.call_deferred()


func _vote(id: String) -> void:
	my_vote = id
	Audio.ui("click")
	var g = get_node_or_null("/root/Main/Game")
	if g == null or g.mode == null or not g.mode.has_method("cast"):
		return
	if multiplayer.is_server():
		g.mode.cast(multiplayer.get_unique_id(), id)
	else:
		g.mode.rpc_id(1, "cast_vote", id)
	_paint()


## Called with the server's {mode id: [voter names]} a few times a second.
func show_votes(by_game: Dictionary, line: String) -> void:
	for id in cards:
		var names: Array = by_game.get(id, [])
		cards[id].voters.text = ("%d: %s" % [names.size(), ", ".join(PackedStringArray(names))]) if not names.is_empty() else ""
	_status.text = line
	_paint()


func _paint() -> void:
	for id in cards:
		UI.paint(cards[id].button, UI.YELLOW if id == my_vote else UI.CREAM, UI.INK, 14)
