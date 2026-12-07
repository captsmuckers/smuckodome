extends Control
## Lobby vote menu (V / Y). Built to hold a lot of games (35+):
## - VOTED row on top: every game (or Random pick) somebody voted for jumps up there, most votes
##   first, with who voted for it (name chips in their colours) and the count. Your own vote is
##   yellow with a YOUR VOTE tag. It doesn't care about the filter, so no vote is ever hidden.
## - filter chips (All, Quick, Teams, Free-for-all...): click them, or LB / RB on a controller,
##   plus a search box (type part of a name)
## - a grid of small tiles (picture, name, type) that reflows to the window width
## - a details panel for the tile you hover or focus: big picture, goal, how to play, who voted
## - a RANDOM button that votes "random from the current filter"; if Random wins, the lobby picks
##   one (never the game you just played)
## Click a tile (or focus it + A) to vote. Change your mind any time.

const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")
const Intros = preload("res://scripts/intros.gd")
const Lobby = preload("res://scripts/modes/lobby.gd")
const Controls = preload("res://scripts/controls.gd")
const MapVote = preload("res://scripts/map_vote.gd")

const TILE_W := 196.0
const DETAIL_W := 380.0

var cards := {}        # id -> {"button", "count" Label, "voters" HFlowContainer, "mine" Label, "home" index}
var my_vote := ""
var filter := "all"
var search := ""
var voted_ids: Array = []   # the VOTED row, in order (labs read it)
var _status: Label
var _tally: Label
var _grid: GridContainer
var _voted_grid: GridContainer
var _voted_box: VBoxContainer
var _all_head: Label
var _scroll: ScrollContainer
var _search: LineEdit
var _chips := {}       # filter -> Button
var _random: Button
var _start: Button
var _practice: Button   # host: PRACTICE ON / OFF, the pre-game's practice vote at all (scripts/prematch.gd)
var _by_game := {}
var _shown := ""       # id in the details panel (= the selected card)
var _start_shown := "" # the tile shown when the host last pressed Start now
## 2026-11-29, the owner: "a single click shouldn't be a vote; you naturally want to click on a card to look
## at it", and a yellow outline on the card you're looking at. A click (or A) SELECTS a card: a thick yellow
## outline, its details on the right. The VOTE button there votes; so does a double click, or A again on the
## selected card (controller). Hovering a card outlines it thinly.
var _d_vote: Button = null
var _mouse_t := -10000         # msec of the last mouse click on a tile (a mouse re-click selects, never votes)
var _d_img: TextureRect
var _d_clip = null                    # scripts/ui/level_clip.gd over _d_img (modes with a map vote)
const LevelClip = preload("res://scripts/ui/level_clip.gd")
var _d_name: Label
var _d_tag: Label
var _d_goal: Label
var _d_how: Label
var _d_votes: Label
var _d_types: HBoxContainer = null   # TOWER WARS: FREE-FOR-ALL / TEAMS (picked on its card)
var tower_pick := ""                 # my TOWER WARS type: "towers:ltw" / "towers:tltw" ("" = by player count)
var _n_shown := -1                   # the player count the tiles were last greyed for
var _d_map: Button = null            # host: the DEFAULT MAP of a mode with a map vote (scripts/map_vote.gd), click cycles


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
	_practice = Button.new()
	_practice.tooltip_text = "You're the host: offer a PRACTICE round vote before each match"
	_practice.visible = false
	_practice.pressed.connect(func():
		Audio.ui("click")
		var g = get_node_or_null("/root/Main/Game")
		if g != null:
			g.pregame_local("practice_off" if _practice_on() else "practice_on")
			_paint_practice(not _practice_on()))
	head.add_child(_practice)
	var close := Button.new()
	close.text = "Back to the yard"
	UI.paint(close, UI.PAPER, UI.INK, 16)
	close.pressed.connect(func(): get_parent().close_vote())
	head.add_child(close)

	# Filters, search, random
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
	_search = LineEdit.new()
	_search.placeholder_text = "Search..."
	_search.custom_minimum_size = Vector2(170, 0)
	_search.size_flags_horizontal = SIZE_EXPAND_FILL
	_search.clear_button_enabled = true
	_search.text_changed.connect(func(s: String):
		search = s.strip_edges().to_lower()
		_apply_filter())
	bar.add_child(_search)
	_random = Button.new()
	_random.custom_minimum_size = Vector2(220, 0)
	_random.pressed.connect(func(): _select("random"))
	bar.add_child(_random)

	_tally = _label("", 15, UI.CREAM, true)
	_tally.clip_text = true
	v.add_child(_tally)

	# Grid (VOTED row + all games) | details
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
	var col := VBoxContainer.new()
	col.size_flags_horizontal = SIZE_EXPAND_FILL
	col.add_theme_constant_override("separation", 8)
	_scroll.add_child(col)
	_voted_box = VBoxContainer.new()
	_voted_box.add_theme_constant_override("separation", 6)
	_voted_box.visible = false
	col.add_child(_voted_box)
	_voted_box.add_child(_label("VOTED  ·  most votes first", 16, UI.YELLOW, true))
	_voted_grid = _new_grid()
	_voted_box.add_child(_voted_grid)
	var gap2 := Control.new()
	gap2.custom_minimum_size = Vector2(0, 6)
	_voted_box.add_child(gap2)
	_all_head = _label("ALL GAMES", 16, UI.CREAM, true)
	col.add_child(_all_head)
	_grid = _new_grid()
	col.add_child(_grid)
	for gm in Lobby.all_games():
		_grid.add_child(_tile(gm[0], gm[1], gm[2]))
	body.add_child(_details())
	_set_filter("all")


func _new_grid() -> GridContainer:
	var g := GridContainer.new()
	g.columns = 4
	g.add_theme_constant_override("h_separation", 10)
	g.add_theme_constant_override("v_separation", 10)
	g.size_flags_horizontal = SIZE_EXPAND_FILL
	return g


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
	b.custom_minimum_size = Vector2(TILE_W - 10, 178)
	b.size_flags_horizontal = SIZE_EXPAND_FILL
	b.clip_contents = true
	UI.paint(b, UI.CREAM, UI.INK, 14)
	b.pressed.connect(_select.bind(id))
	b.gui_input.connect(func(e: InputEvent):
		if e is InputEventMouseButton and e.button_index == MOUSE_BUTTON_LEFT:
			_mouse_t = Time.get_ticks_msec()
			if e.double_click and e.pressed:
				_select(id)
				_vote(id))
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
	img.custom_minimum_size = Vector2(0, 80)
	img.size_flags_vertical = SIZE_EXPAND_FILL
	img.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	img.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	img.texture = _picture(id)
	img.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(img)
	# vote count badge over the picture's corner, and YOUR VOTE in the other one
	var count := _label("", 18, Color.WHITE, true)
	count.add_theme_stylebox_override("normal", _badge(UI.GREEN))
	count.visible = false
	count.position = Vector2(4, 4)
	img.add_child(count)
	var n := _label(title, 15, UI.INK, true)
	n.clip_text = true
	v.add_child(n)
	var row := HBoxContainer.new()
	row.mouse_filter = MOUSE_FILTER_IGNORE
	v.add_child(row)
	var tag := _label(_tag_text(id, kind), 11, UI.RED if kind == "Teams" else (UI.ORANGE if id.begins_with("random") else UI.BLUE), true)
	tag.size_flags_horizontal = SIZE_EXPAND_FILL
	tag.clip_text = true
	row.add_child(tag)
	var mine := _label("YOUR VOTE", 10, UI.CREAM, true)
	mine.add_theme_stylebox_override("normal", _badge(UI.INK))
	mine.visible = false
	row.add_child(mine)
	var voters := HFlowContainer.new()
	voters.add_theme_constant_override("h_separation", 3)
	voters.add_theme_constant_override("v_separation", 3)
	voters.mouse_filter = MOUSE_FILTER_IGNORE
	voters.custom_minimum_size = Vector2(0, 18)
	v.add_child(voters)
	cards[id] = {"button": b, "count": count, "voters": voters, "mine": mine, "home": cards.size(), "sig": "", "tag": tag, "kind": kind}
	return b


func _badge(bg: Color) -> StyleBoxFlat:
	var s := UI.box(bg, 7, 2, 0)
	s.content_margin_left = 6
	s.content_margin_right = 6
	return s


func _tag_text(id: String, kind: String) -> String:
	if id.begins_with("random"):
		return "RANDOM PICK"
	var note := Lobby.range_note(id, _humans())
	return kind.to_upper() + "  ·  " + Lobby.length_of(id) + (("  ·  " + note) if note != "" else "")


func _humans() -> int:
	return maxi(1, Net.players.size())


## My TOWER WARS vote id: what I picked on its card, else teams from 4 players.
func tower_vote() -> String:
	if tower_pick != "":
		return tower_pick
	return "towers:tltw" if _humans() >= 4 else "towers:ltw"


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
	# (2026-11-29, the owner: the menu's height followed the details text: long text pushed the card grid off
	# the bottom, short text left a strip of the yard showing, and it flickered as you hovered. The details
	# scroll inside the panel now, so their text never sizes the menu.)
	p.size_flags_vertical = SIZE_EXPAND_FILL
	var dsc := ScrollContainer.new()
	dsc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	dsc.size_flags_vertical = SIZE_EXPAND_FILL
	p.add_child(dsc)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 8)
	v.size_flags_horizontal = SIZE_EXPAND_FILL
	v.size_flags_vertical = SIZE_EXPAND_FILL
	dsc.add_child(v)
	_d_img = TextureRect.new()
	_d_img.custom_minimum_size = Vector2(0, 150)
	_d_img.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_d_img.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	v.add_child(_d_img)
	_d_clip = LevelClip.new()   # a mode with maps: the animated preview of the host's DEFAULT MAP over the picture
	_d_clip.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_d_clip.visible = false
	_d_img.add_child(_d_clip)
	_d_name = _label("", 26, UI.INK, true)
	_d_name.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(_d_name)
	_d_tag = _label("", 13, UI.BLUE, true)
	v.add_child(_d_tag)
	_d_types = HBoxContainer.new()
	_d_types.add_theme_constant_override("separation", 8)
	_d_types.visible = false
	v.add_child(_d_types)
	for t in Lobby.TOWER_TYPES:
		var tb := Button.new()
		tb.text = str(t[2])
		tb.name = str(t[1])
		tb.size_flags_horizontal = SIZE_EXPAND_FILL
		tb.pressed.connect(func():
			tower_pick = str(t[0])
			Audio.ui("click")
			if my_vote == "towers":
				_vote("towers")   # (re-cast with the new type)
			_show("towers"))
		_d_types.add_child(tb)
	_d_map = Button.new()
	_d_map.name = "DefaultMap"
	_d_map.visible = false
	_d_map.tooltip_text = "You're the host: the map this game loads first (the pre-game's map vote can still change it)"
	_d_map.pressed.connect(func():
		Audio.ui("click")
		var nxt := next_default(_shown)
		var g = get_node_or_null("/root/Main/Game")
		if g != null:
			g.pregame_local("map_default:%s:%s" % [_shown, nxt])
		_def_sent[_shown] = nxt
		_def_sent_t = Time.get_ticks_msec()
		_paint_default(_shown, nxt))
	v.add_child(_d_map)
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
	_d_vote = Button.new()
	_d_vote.text = "VOTE"
	_d_vote.custom_minimum_size = Vector2(0, 46)
	UI.paint(_d_vote, UI.GREEN, UI.CREAM, 20)
	_d_vote.pressed.connect(func():
		if _shown != "":
			_vote(_random_id() if _shown == "random" else _shown))
	v.add_child(_d_vote)
	var hint := _label(_vote_hint(), 12, UI.MUTED, false)
	hint.name = "VoteHint"
	hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(hint)
	return p


## Level picture: Godot's import, or the raw file from a content update. Falls back to a plain colour.
func _picture(id: String) -> Texture2D:
	var path := "res://ui/levels/%s.png" % ("ltw" if id == "towers" else id)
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


## Select a card: show it (a second press of A on the selected card votes; a mouse re-click just selects).
func _select(id: String) -> void:
	var again := id == _shown
	_show(id)
	_paint()
	if again and Time.get_ticks_msec() - _mouse_t > 400:
		_vote(_random_id() if id == "random" else id)


func _show(id: String) -> void:
	_shown = id
	if id.begins_with("random"):
		var rid := _random_id() if id == "random" else id
		var f := Lobby.filter_of(rid)
		_d_img.texture = _picture("random")
		_d_name.text = Lobby.random_name(rid)
		_d_tag.text = "%d GAMES IN THE HAT" % Lobby.pool(f, _humans(), true).size()
		_d_tag.add_theme_color_override("font_color", UI.ORANGE)
		_d_goal.text = "Can't decide? Let fate pick."
		_d_how.text = "If Random gets the most votes, the yard picks a game%s at random that fits this many players. It never picks the game you just played%s." % ["" if f == "all" else " from the %s filter" % _chip_name(f), ", or a LONG game" if f == "all" else ""]
		_d_votes.text = _voters_text(rid)
		_d_map.visible = false
		_d_clip.visible = false
		return
	var title := ""
	var kind := ""
	for gm in Lobby.all_games():
		if gm[0] == id:
			title = gm[1]
			kind = gm[2]
	var card_id := id
	_d_types.visible = id == "towers"
	if id == "towers":
		var tv := tower_vote()
		card_id = tv.get_slice(":", 1)
		for b in _d_types.get_children():
			UI.paint(b, UI.YELLOW if "towers:" + str(b.name) == tv else UI.PAPER, UI.INK, 15)
	_d_map.visible = Net.i_am_host() and MapVote.has_maps(id)
	_d_clip.visible = false
	_d_map_sig = ""
	if MapVote.has_maps(id):   # (everyone sees the clip; only the host has the button)
		_paint_default(id, default_map(id))
	var card: Dictionary = Intros.card(card_id)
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
	for k in _chips:
		UI.paint(_chips[k], UI.YELLOW if k == f else UI.PAPER, UI.INK, 15)
	_random.text = "?  " + Lobby.random_name(_random_id())
	_apply_filter()
	_scroll.scroll_vertical = 0


## Does the main grid show this game? (filter chip + search box)
func passes(id: String) -> bool:
	if id.begins_with("random") or not Lobby.pool(filter).has(id):
		return false
	return search == "" or _title_of(id).to_lower().contains(search) or id.contains(search)


func _apply_filter() -> void:
	var n := 0
	for id in cards:
		var b: Button = cards[id].button
		if b.get_parent() == _grid:
			b.visible = passes(id)
			if b.visible:
				n += 1
	_all_head.text = ("ALL GAMES" if filter == "all" else _chip_name(filter).to_upper()) + ("  ·  \"%s\"" % search if search != "" else "") + "  (%d)" % n
	_paint()
	if _shown == "" or (_shown != "random" and not _shown.begins_with("random") and not passes(_shown) and not voted_ids.has(_shown)):
		var first := _first_visible()
		_show(first if first != "" else "random")   # (the first card starts selected)


func _first_visible() -> String:
	for b in _grid.get_children():
		if b.visible:
			for id in cards:
				if cards[id].button == b:
					return id
	return ""


## Columns follow the width, so the grid works from 720p to 4K and with any number of games.
func _reflow() -> void:
	var c := maxi(2, int(_scroll.size.x / TILE_W))
	_grid.columns = c
	_voted_grid.columns = c


## Keyboard Space/Enter never press a tile or button here (owner 2026-12-04: "i didnt vote" but a Sentai vote
## went in). A mouse click leaves the tile focused; Space (the jump key) then "pressed" it again = a vote. The
## mouse clicks and the pad's A still work; typing in the search box still works (it's a LineEdit).
func _input(e: InputEvent) -> void:
	if not visible or not (e is InputEventKey) or not e.is_action("ui_accept"):
		return
	if get_viewport().gui_get_focus_owner() is BaseButton:
		get_viewport().set_input_as_handled()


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
	for g in [_voted_grid, _grid]:
		for b in g.get_children():
			if b.visible:
				(b as Control).grab_focus.call_deferred()
				return


func _vote_hint() -> String:
	return ("A to look, A again to vote, LB / RB to filter." if Controls.using_pad else "Click a game to look, VOTE (or double-click) to vote.") + " Change your mind any time."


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
	if _paint_dirty:
		_refresh_open()
	_pad_shown = not Controls.using_pad   # force a refresh next frame
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	var hint = find_child("PadHint", true, false)
	if hint != null:
		hint.visible = Controls.using_pad
	if cards.has(my_vote) and cards[my_vote].button.visible:
		cards[my_vote].button.grab_focus.call_deferred()
	else:
		_focus_first()


func _notification(what: int) -> void:
	if what == NOTIFICATION_VISIBILITY_CHANGED and visible and _paint_dirty and is_node_ready():
		_refresh_open()   # (shown some other way than open())


## Brings a menu that was hidden through HUD updates up to date (show_votes skips the painting while hidden).
func _refresh_open() -> void:
	if _shown != "":
		_d_votes.text = _voters_text(_random_id() if _shown == "random" else _shown)
	if _d_map.visible and _shown != "":
		_paint_default(_shown, default_map(_shown))
	_paint()


## The host's DEFAULT map for a mode, as the server last sent it (HUD key "map_def"; "" = the rotation).
func default_map(mode_id: String) -> String:
	var h = get_parent().get("last_hud")
	var d = h.get("map_def", {}) if h is Dictionary else {}
	var srv := str(d.get(mode_id, "")) if d is Dictionary else ""
	if _def_sent.has(mode_id):
		if _def_sent[mode_id] != srv and Time.get_ticks_msec() - _def_sent_t < 2000:
			return _def_sent[mode_id]   # (my click, before the server's HUD has it)
		_def_sent.erase(mode_id)
	return srv


var _def_sent := {}
var _def_sent_t := 0


## The next DEFAULT map on a click: ROTATION, then each map in turn.
func next_default(mode_id: String) -> String:
	var ids: Array = [""] + MapVote.default_choices(mode_id).map(func(c): return str(c.id))
	return ids[(ids.find(default_map(mode_id)) + 1) % ids.size()]


var _d_map_sig := ""


func _paint_default(mode_id: String, id: String) -> void:
	if _d_map_sig == mode_id + ":" + id:
		return
	_d_map_sig = mode_id + ":" + id
	var nm := "ROTATION"
	var levels: Array = []
	for c in MapVote.default_choices(mode_id):
		if c.id == id:
			nm = str(c.name)
		if (id == "" and not c.get("single", false)) or c.id == id:
			levels += c.clip[1]
	_d_map.text = "MAP: " + nm
	_d_clip.show_levels(MapVote.choices_for(mode_id, 0)[0].clip[0], levels)   # (the picked map's clip; ROTATION: all of them)
	_d_clip.visible = true
	UI.paint(_d_map, UI.YELLOW if id != "" else UI.PAPER, UI.INK, 15)


## The host setting as the server last sent it (HUD key "practice_ok").
func _practice_on() -> bool:
	var h = get_parent().get("last_hud")
	return bool(h.get("practice_ok", true)) if h is Dictionary else true


var _practice_shown = null


func _paint_practice(on: bool) -> void:
	if _practice_shown == on:
		return
	_practice_shown = on
	_practice.text = "PRACTICE ON" if on else "PRACTICE OFF"
	UI.paint(_practice, UI.YELLOW if on else UI.PAPER, UI.INK, 16)


func _start_now() -> void:
	Audio.ui("click")
	var g = get_node_or_null("/root/Main/Game")
	if g == null or g.mode == null or not g.mode.has_method("start_now_by"):
		return
	# The tile the host is LOOKING AT starts (owner 2026-12-04: Yard Sale selected, Start now, and their earlier
	# Sentai vote started instead). No tile shown = their vote.
	var sel := _shown
	if sel == "random":
		sel = _random_id()
	var pick := sel if sel != "" else my_vote
	if pick == "towers":
		pick = tower_vote()
	if multiplayer.is_server():
		g.mode.start_now_by(Net.my_id(), pick)
	else:
		g.mode.rpc_id(1, "start_now", pick)
	_start.disabled = true
	_start_shown = _shown


func _vote(id: String) -> void:
	if not id.begins_with("random") and Lobby.range_note(id, _humans()) != "" and not Net.i_am_host():
		Audio.ui("click")
		return   # out of its player range (the tile says why); the host may still pick it
	my_vote = id
	Audio.ui("click")
	if id == "towers":
		id = tower_vote()
	var g = get_node_or_null("/root/Main/Game")
	if g == null or g.mode == null or not g.mode.has_method("cast"):
		return
	if multiplayer.is_server():
		g.mode.cast(Net.my_id(), id)
	else:
		g.mode.rpc_id(1, "cast_vote", id)
	_paint()


## Ids with votes, most first (ties: by name), for the VOTED row.
static func voted_order(by_game: Dictionary) -> Array:
	var ids: Array = []
	for id in by_game:
		if (by_game[id] as Array).size() > 0:
			ids.append(id)
	ids.sort_custom(func(a, b):
		var na: int = by_game[a].size()
		var nb: int = by_game[b].size()
		return na > nb or (na == nb and _title_of(a) < _title_of(b)))
	return ids


## Called with the server's {mode id: [voter names]} a few times a second.
func show_votes(by_game: Dictionary, line: String) -> void:
	_by_game = by_game
	var me := str(Net.players.get(Net.my_id(), {}).get("name", ""))
	for id in by_game:
		if me != "" and (by_game[id] as Array).has(me):
			my_vote = id   # what the server counted for me
	var order := voted_order(by_game)
	for id in order:
		if not cards.has(id):
			_grid.add_child(_tile(id, Lobby.random_name(id), ""))   # a Random pick someone voted for
	if order != voted_ids:
		voted_ids = order
		for id in cards:
			var b: Button = cards[id].button
			var want: Node = _voted_grid if order.has(id) else _grid
			if b.get_parent() != want:
				var had_focus := b.has_focus()
				b.get_parent().remove_child(b)
				want.add_child(b)
				if had_focus:
					b.grab_focus.call_deferred()
		for i in order.size():
			_voted_grid.move_child(cards[order[i]].button, i)
		var homes: Array = []
		for b in _grid.get_children():
			for id in cards:
				if cards[id].button == b:
					homes.append([cards[id].home, b])
		homes.sort_custom(func(a, b): return a[0] < b[0])
		for i in homes.size():
			_grid.move_child(homes[i][1], i)
		_voted_box.visible = not order.is_empty()
		for id in order:
			cards[id].button.visible = true
		_apply_filter()
	for id in cards:
		var names: Array = by_game.get(id, [])
		var c: Dictionary = cards[id]
		var n := names.size()
		c.count.text = "%d" % n
		c.count.visible = n > 0
		var sig := ",".join(PackedStringArray(names))
		if sig != c.sig:
			c.sig = sig
			_chips_for(c.voters, names)
	_tally.text = tally_text(by_game, "   ·   ", 99) if not order.is_empty() else "No votes yet. Pick something!"
	_status.text = line
	_start.visible = Net.i_am_host()
	_practice.visible = false   # (practice now happens only when the host or a vote on the pre-match screen asks: scripts/prematch.gd; the button goes in the vote board cleanup)
	if _practice.visible:
		_paint_practice(_practice_on())
	if not line.contains(" in ") or _start_shown != _shown:
		_start.disabled = false   # re-enabled once the countdown is over / reset, or the host picks another tile
	if visible:
		_refresh_open()
	else:
		_paint_dirty = true


## "Elevator of Doom 3 · Cul-de-Sac Cup 2" (the HUD uses the short form too).
static func tally_text(by_game: Dictionary, sep := " · ", most := 3) -> String:
	var parts: Array = []
	var order := voted_order(by_game)
	for id in order.slice(0, most):
		parts.append("%s %d" % [nice_name(id), by_game[id].size()])
	if order.size() > most:
		parts.append("+%d more" % (order.size() - most))
	return sep.join(PackedStringArray(parts))


## "ELEVATOR OF DOOM" -> "Elevator of Doom"; Random picks -> "Random", "Random Teams".
static func nice_name(id: String) -> String:
	if id.begins_with("random"):
		var f := Lobby.filter_of(id)
		return "Random" if f == "" or f == "all" else "Random " + f.capitalize()
	var words: Array = []
	for w in _title_of(id).split(" "):
		var lw := w.to_lower()
		if not words.is_empty() and lw in ["of", "the", "a", "and", "in", "on"]:
			words.append(lw)
		else:
			var parts: Array = []
			for p in lw.split("-"):
				parts.append(p.substr(0, 1).to_upper() + p.substr(1) if p.length() > 0 and parts.is_empty() or p.length() > 3 else p)
			words.append("-".join(PackedStringArray(parts)))
	return " ".join(PackedStringArray(words))


## Name chips in each voter's colour.
func _chips_for(box: HFlowContainer, names: Array) -> void:
	for ch in box.get_children():
		ch.queue_free()
	var colors := {}
	for pid in Net.players:
		colors[str(Net.players[pid].name)] = Net.players[pid].get("color", UI.BLUE)
	var shown := names.slice(0, 4)
	for nm in shown:
		var col: Color = colors.get(nm, UI.BLUE)
		var l := _label(str(nm).substr(0, 9), 11, Color.WHITE if col.get_luminance() < 0.6 else UI.INK, true)
		var s := UI.box(col, 6, 2, 0)
		s.content_margin_left = 4
		s.content_margin_right = 4
		l.add_theme_stylebox_override("normal", s)
		box.add_child(l)
	if names.size() > shown.size():
		box.add_child(_label("+%d" % (names.size() - shown.size()), 11, UI.INK, true))


static func _title_of(id: String) -> String:
	for gm in Lobby.all_games():
		if gm[0] == id:
			return gm[1]
	return Lobby.random_name(id)


## Repaints only what changed, and only while the menu is open (perf 2026-12-07: show_votes runs with every
## HUD update, 5x a second, menu open or not, and re-styling all 27 cards cost ~5 ms a time on the owner's PC).
## A hidden menu is marked dirty and painted in open().
var _paint_dirty := true


func _paint() -> void:
	if not visible:
		_paint_dirty = true
		return
	_paint_dirty = false
	var n := _humans()
	if n != _n_shown:
		_n_shown = n
		for id in cards:   # (the tags carry the player-count note)
			var tg = cards[id].get("tag")
			if tg != null:
				tg.text = _tag_text(id, str(cards[id].get("kind", "")))
	for id in cards:
		var out: bool = not id.begins_with("random") and Lobby.range_note(id, n) != ""
		var mod := Color(1, 1, 1, 0.45) if out else Color.WHITE
		if (cards[id].button as Control).modulate != mod:
			(cards[id].button as Control).modulate = mod
	for id in cards:
		var mine: bool = id == my_vote
		var voted: bool = voted_ids.has(id)
		_look(cards[id].button, UI.YELLOW if mine else (UI.PAPER if voted else UI.CREAM), 14, id == _shown, mine)
		if cards[id].mine.visible != mine:
			cards[id].mine.visible = mine
	var rmine := my_vote.begins_with("random")
	_look(_random, UI.YELLOW if rmine else UI.ORANGE, 17, _shown == "random" or _shown.begins_with("random:"), rmine)
	if _d_vote != null:
		var sid := _random_id() if _shown == "random" else _shown
		var is_mine := sid == my_vote or (sid == "towers" and my_vote == "towers")
		var dv := "YOUR VOTE" if is_mine else "VOTE"
		if _d_vote.text != dv or _d_vote.theme == null or not _d_vote.has_meta("vm_mine") or bool(_d_vote.get_meta("vm_mine")) != is_mine:
			_d_vote.text = dv
			_d_vote.set_meta("vm_mine", is_mine)
			UI.paint(_d_vote, UI.YELLOW if is_mine else UI.GREEN, UI.INK if is_mine else UI.CREAM, 20)
		var blocked := not sid.begins_with("random") and Lobby.range_note(sid, _humans()) != "" and not Net.i_am_host()
		_d_vote.disabled = blocked or sid == ""


## One shared Theme per card look (colour, font size, selected, mine): a card only gets a new theme when its
## look changes, and the looks are built once (no StyleBox allocation per repaint).
static var _looks := {}


func _look(b: Button, bg: Color, size: int, selected: bool, mine: bool) -> void:
	var key := "%s|%d|%d|%d" % [bg.to_html(), size, int(selected), int(mine)]
	if b.get_meta("vm_look", "") == key:
		return
	var t: Theme = _looks.get(key)
	if t == null:
		UI.paint(b, bg, UI.INK, size)
		_outline(b, selected, mine)
		t = b.theme
		_looks[key] = t
	b.theme = t
	b.set_meta("vm_look", key)


## The look of a card: hovered = a thin yellow outline, selected (the one in the details) = a thick one
## (orange on your own yellow voted card, so it still shows).
func _outline(b: Button, selected: bool, mine: bool) -> void:
	var t: Theme = b.theme
	if t == null:
		return
	var col := UI.ORANGE if mine else UI.YELLOW
	for st in ["hover", "normal", "focus", "pressed", "hover_pressed"]:
		var sb = t.get_stylebox(st, "Button")
		if not sb is StyleBoxFlat:
			continue
		var f: StyleBoxFlat = (sb as StyleBoxFlat).duplicate()
		if selected:
			f.border_color = col
			f.set_border_width_all(6)
		elif st == "hover":
			f.border_color = col
			f.set_border_width_all(4)
		else:
			continue
		t.set_stylebox(st, "Button", f)
