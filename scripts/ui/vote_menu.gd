extends Control
## Lobby vote menu (V / Y). Built to hold a lot of games:
## - filter chips (All, Quick, Teams, Free-for-all...): click them, or LB / RB on a controller
## - a grid of small tiles (picture, name, type, vote count) that reflows to the window width
## - a details panel for the tile you hover or focus: big picture, goal, how to play, who voted
## - a RANDOM button that votes "random from the current filter"; if Random wins, the lobby picks
##   one (never the game you just played)
## Click a tile (or focus it + A) to vote. Votes for everything show in the tally line at the top.

const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")
const Intros = preload("res://scripts/intros.gd")
const Lobby = preload("res://scripts/modes/lobby.gd")
const Controls = preload("res://scripts/controls.gd")

const TILE_W := 196.0
const DETAIL_W := 400.0

var cards := {}        # mode id -> {"button", "count" Label}
var my_vote := ""
var filter := "all"
var _status: Label
var _tally: Label
var _grid: GridContainer
var _scroll: ScrollContainer
var _chips := {}       # filter -> Button
var _random: Button
var _start: Button
var _by_game := {}
var _shown := ""       # id in the details panel
var _d_img: TextureRect
var _d_name: Label
var _d_tag: Label
var _d_goal: Label
var _d_how: Label
var _d_votes: Label


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = UI.make()
	visible = false
	var dim := ColorRect.new()
	dim.color = Color(UI.INK, 0.72)
	dim.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(dim)
	var m := MarginContainer.new()
	m.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for side in ["left", "right"]:
		m.add_theme_constant_override("margin_" + side, 32)
	m.add_theme_constant_override("margin_top", 22)
	m.add_theme_constant_override("margin_bottom", 22)
	add_child(m)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	m.add_child(v)

	# Title, status (countdown), back
	var head := HBoxContainer.new()
	head.add_theme_constant_override("separation", 14)
	v.add_child(head)
	var t := _label("WHAT ARE WE PLAYING?", 32, UI.YELLOW, true)
	head.add_child(t)
	_status = _label("", 18, UI.CREAM, true)
	_status.size_flags_horizontal = SIZE_EXPAND_FILL
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_status.size_flags_vertical = SIZE_SHRINK_CENTER
	head.add_child(_status)
	_start = Button.new()
	_start.text = "Start now"
	_start.tooltip_text = "You're the host: start the next game without waiting (votes so far decide; none = random)"
	UI.paint(_start, UI.GREEN, UI.CREAM, 16)
	_start.visible = false
	_start.pressed.connect(_start_now)
	head.add_child(_start)
	var close := Button.new()
	close.text = "Back to the yard"
	UI.paint(close, UI.PAPER, UI.INK, 16)
	close.pressed.connect(func(): get_parent().close_vote())
	head.add_child(close)

	# Filters + random
	var bar := HBoxContainer.new()
	bar.add_theme_constant_override("separation", 8)
	v.add_child(bar)
	for f in Lobby.FILTERS:
		if Lobby.pool(f[0]).is_empty():
			continue   # no Quick games yet, etc.
		var c := Button.new()
		c.text = "%s  %d" % [f[1], Lobby.pool(f[0]).size()]
		c.focus_mode = FOCUS_NONE   # keep the controller's focus in the grid; LB / RB switch filters
		c.pressed.connect(_set_filter.bind(f[0]))
		bar.add_child(c)
		_chips[f[0]] = c
	var hint := _label("LB / RB", 13, UI.CREAM.darkened(0.3), false)
	hint.size_flags_vertical = SIZE_SHRINK_CENTER
	hint.visible = Controls.using_pad
	hint.name = "PadHint"
	bar.add_child(hint)
	var gap := Control.new()
	gap.size_flags_horizontal = SIZE_EXPAND_FILL
	bar.add_child(gap)
	_random = Button.new()
	_random.custom_minimum_size = Vector2(220, 0)
	_random.pressed.connect(func(): _vote("random:" + filter if filter != "all" else "random"))
	_random.mouse_entered.connect(_show.bind("random"))
	_random.focus_entered.connect(_show.bind("random"))
	bar.add_child(_random)

	_tally = _label("", 15, UI.CREAM, true)
	_tally.clip_text = true
	v.add_child(_tally)

	# Grid | details
	var body := HBoxContainer.new()
	body.size_flags_vertical = SIZE_EXPAND_FILL
	body.add_theme_constant_override("separation", 16)
	v.add_child(body)
	_scroll = ScrollContainer.new()
	_scroll.size_flags_horizontal = SIZE_EXPAND_FILL
	_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_scroll.follow_focus = true
	_scroll.resized.connect(_reflow)
	body.add_child(_scroll)
	_grid = GridContainer.new()
	_grid.columns = 4
	_grid.add_theme_constant_override("h_separation", 10)
	_grid.add_theme_constant_override("v_separation", 10)
	_grid.size_flags_horizontal = SIZE_EXPAND_FILL
	_scroll.add_child(_grid)
	for gm in Lobby.all_games():
		_grid.add_child(_tile(gm[0], gm[1], gm[2]))
	body.add_child(_details())
	_set_filter("all")


func _label(text: String, size: int, color: Color, bold: bool) -> Label:
	var l := Label.new()
	l.text = text
	if bold:
		l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	l.mouse_filter = MOUSE_FILTER_IGNORE
	return l


func _tile(id: String, title: String, kind: String) -> Control:
	var b := Button.new()
	b.custom_minimum_size = Vector2(TILE_W - 10, 156)
	b.size_flags_horizontal = SIZE_EXPAND_FILL
	UI.paint(b, UI.CREAM, UI.INK, 14)
	b.pressed.connect(_vote.bind(id))
	b.mouse_entered.connect(_show.bind(id))
	b.focus_entered.connect(_show.bind(id))
	var v := VBoxContainer.new()
	v.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	v.offset_left = 6
	v.offset_right = -6
	v.offset_top = 6
	v.offset_bottom = -6
	v.add_theme_constant_override("separation", 3)
	v.mouse_filter = MOUSE_FILTER_IGNORE
	b.add_child(v)
	var img := TextureRect.new()
	img.custom_minimum_size = Vector2(0, 92)
	img.size_flags_vertical = SIZE_EXPAND_FILL
	img.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	img.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	img.texture = _picture(id)
	img.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(img)
	var n := _label(title, 15, UI.INK, true)
	n.clip_text = true
	v.add_child(n)
	var row := HBoxContainer.new()
	row.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(row)
	var tag := _label(_tag_text(id, kind), 11, UI.RED if kind == "Teams" else UI.BLUE, true)
	tag.size_flags_horizontal = SIZE_EXPAND_FILL
	row.add_child(tag)
	var count := _label("", 13, UI.GREEN.darkened(0.25), true)
	row.add_child(count)
	cards[id] = {"button": b, "count": count}
	return b


func _tag_text(id: String, kind: String) -> String:
	return kind.to_upper() + ("  ·  QUICK" if Lobby.is_quick(id) else "")


func _details() -> Control:
	var p := PanelContainer.new()
	p.custom_minimum_size = Vector2(DETAIL_W, 0)
	var sb := StyleBoxFlat.new()
	sb.bg_color = UI.CREAM
	sb.border_color = UI.INK
	sb.set_border_width_all(4)
	sb.set_corner_radius_all(16)
	sb.set_content_margin_all(14)
	p.add_theme_stylebox_override("panel", sb)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 8)
	p.add_child(v)
	_d_img = TextureRect.new()
	_d_img.custom_minimum_size = Vector2(0, 150)
	_d_img.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_d_img.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	v.add_child(_d_img)
	_d_name = _label("", 26, UI.INK, true)
	_d_name.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(_d_name)
	_d_tag = _label("", 13, UI.BLUE, true)
	v.add_child(_d_tag)
	_d_goal = _label("", 16, UI.INK, true)
	_d_goal.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(_d_goal)
	_d_how = _label("", 13, UI.MUTED, false)
	_d_how.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_d_how.size_flags_vertical = SIZE_EXPAND_FILL
	v.add_child(_d_how)
	_d_votes = _label("", 14, UI.GREEN.darkened(0.25), true)
	_d_votes.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(_d_votes)
	var hint := _label(_vote_hint(), 12, UI.MUTED, false)
	hint.name = "VoteHint"
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(hint)
	return p


## Level picture: Godot's import, or the raw file from a content update. Falls back to a plain colour.
func _picture(id: String) -> Texture2D:
	var path := "res://ui/levels/%s.png" % id
	if not ResourceLoader.exists(path) and not FileAccess.file_exists(path):
		path = "res://games/%s/level.png" % id   # add-on games keep their picture in their folder
	if ResourceLoader.exists(path):
		var t = load(path)
		if t is Texture2D:
			return t
	if FileAccess.file_exists(path):
		var img := Image.load_from_file(path)
		if img != null:
			return ImageTexture.create_from_image(img)
	var im := Image.create(16, 9, false, Image.FORMAT_RGB8)
	im.fill(UI.BLUE.darkened(0.3) if not id.begins_with("random") else UI.YELLOW)
	return ImageTexture.create_from_image(im)


func _fill(text: String) -> String:
	var h = get_parent()
	return h._fill(text) if h != null and h.has_method("_fill") else text


func _random_id() -> String:
	return "random:" + filter if filter != "all" else "random"


func _show(id: String) -> void:
	_shown = id
	if id == "random":
		var rid := _random_id()
		_d_img.texture = _picture("random")
		_d_name.text = Lobby.random_name(rid)
		_d_tag.text = "%d GAMES IN THE HAT" % Lobby.pool(filter).size()
		_d_tag.add_theme_color_override("font_color", UI.ORANGE)
		_d_goal.text = "Can't decide? Let fate pick."
		_d_how.text = "If Random gets the most votes, the lobby picks a game%s at random. It never picks the game you just played." % ("" if filter == "all" else " from the %s filter" % _chip_name(filter))
		_d_votes.text = _voters_text(rid)
		return
	var title := ""
	var kind := ""
	for gm in Lobby.all_games():
		if gm[0] == id:
			title = gm[1]
			kind = gm[2]
	var card: Dictionary = Intros.card(id)
	_d_img.texture = _picture(id)
	_d_name.text = title
	_d_tag.text = _tag_text(id, kind)
	_d_tag.add_theme_color_override("font_color", UI.RED if kind == "Teams" else UI.BLUE)
	_d_goal.text = _fill(str(card.get("goal", "")))
	var how: Array = card.get("how", [])
	var lines: Array = []
	for l in how:
		lines.append("•  " + _fill(str(l)))
	_d_how.text = "\n".join(PackedStringArray(lines))
	_d_votes.text = _voters_text(id)


func _voters_text(id: String) -> String:
	var names: Array = _by_game.get(id, [])
	return ("Voted: " + ", ".join(PackedStringArray(names))) if not names.is_empty() else ""


func _chip_name(f: String) -> String:
	for x in Lobby.FILTERS:
		if x[0] == f:
			return x[1]
	return f


func _set_filter(f: String) -> void:
	filter = f
	var ids := Lobby.pool(f)
	for id in cards:
		cards[id].button.visible = ids.has(id)
	for k in _chips:
		UI.paint(_chips[k], UI.YELLOW if k == f else UI.PAPER, UI.INK, 15)
	_random.text = "?  " + Lobby.random_name(_random_id())
	_paint()
	if _shown == "random" or (_shown != "" and not ids.has(_shown)) or _shown == "":
		_show(ids[0] if not ids.is_empty() and _shown != "random" else "random")
	_scroll.scroll_vertical = 0


## Columns follow the width, so the grid works from 720p to 4K and with any number of games.
func _reflow() -> void:
	_grid.columns = maxi(2, int(_scroll.size.x / TILE_W))


func _unhandled_input(e: InputEvent) -> void:
	if not visible:
		return
	if e is InputEventJoypadButton and e.pressed and e.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
		var keys: Array = _chips.keys()
		var i := keys.find(filter)
		i = wrapi(i + (1 if e.button_index == JOY_BUTTON_RIGHT_SHOULDER else -1), 0, keys.size())
		_set_filter(keys[i])
		Audio.ui("click")
		_focus_first()
		get_viewport().set_input_as_handled()


func _focus_first() -> void:
	for id in cards:
		if cards[id].button.visible:
			cards[id].button.grab_focus.call_deferred()
			return


func _vote_hint() -> String:
	return ("A to vote, LB / RB to filter." if Controls.using_pad else "Click to vote.") + " Change your mind any time."


var _pad_shown := false


## Re-word the hints the moment the player switches between mouse and controller.
func _process(_dt: float) -> void:
	if not visible or Controls.using_pad == _pad_shown:
		return
	_pad_shown = Controls.using_pad
	var hint = find_child("PadHint", true, false)
	if hint != null:
		hint.visible = _pad_shown
	var vh = find_child("VoteHint", true, false)
	if vh != null:
		vh.text = _vote_hint()


func open() -> void:
	visible = true
	_pad_shown = not Controls.using_pad   # force a refresh next frame
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	var hint = find_child("PadHint", true, false)
	if hint != null:
		hint.visible = Controls.using_pad
	if cards.has(my_vote) and cards[my_vote].button.visible:
		cards[my_vote].button.grab_focus.call_deferred()
	else:
		_focus_first()


func _start_now() -> void:
	Audio.ui("click")
	var g = get_node_or_null("/root/Main/Game")
	if g == null or g.mode == null or not g.mode.has_method("start_now_by"):
		return
	if multiplayer.is_server():
		g.mode.start_now_by(multiplayer.get_unique_id())
	else:
		g.mode.rpc_id(1, "start_now")
	_start.disabled = true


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
	_by_game = by_game
	for id in cards:
		var n: int = by_game.get(id, []).size()
		cards[id].count.text = ("%d vote%s" % [n, "" if n == 1 else "s"]) if n > 0 else ""
	# Everything that has votes, most first (so votes for games filtered out of view still show).
	var ids: Array = by_game.keys()
	ids.sort_custom(func(a, b): return by_game[a].size() > by_game[b].size())
	var parts: Array = []
	for id in ids:
		parts.append("%s %d" % [_title_of(id), by_game[id].size()])
	_tally.text = ("Votes:  " + "   ·   ".join(PackedStringArray(parts))) if not parts.is_empty() else "No votes yet. Pick something!"
	_status.text = line
	_start.visible = Net.i_am_host()
	if not line.contains(" in "):
		_start.disabled = false   # re-enabled once the countdown is over / reset
	if _shown != "":
		_d_votes.text = _voters_text(_random_id() if _shown == "random" else _shown)
	_paint()


func _title_of(id: String) -> String:
	for gm in Lobby.all_games():
		if gm[0] == id:
			return gm[1]
	return Lobby.random_name(id)


func _paint() -> void:
	for id in cards:
		UI.paint(cards[id].button, UI.YELLOW if id == my_vote else UI.CREAM, UI.INK, 14)
	UI.paint(_random, UI.YELLOW if my_vote.begins_with("random") else UI.ORANGE, UI.INK, 17)
