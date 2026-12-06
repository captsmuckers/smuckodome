extends Control
## Main menu > Watch Bots: pick a game (or the lobby, where the bots vote) and how many bots, then this
## game starts a local headless server + bot processes (scripts/watch.gd) and joins it as a spectator.

const UI = preload("res://scripts/ui/theme.gd")
const Watch = preload("res://scripts/watch.gd")
const Lobby = preload("res://scripts/modes/lobby.gd")

var menu   # scripts/ui/menu.gd (for the name field and the status line)
var game_o: OptionButton
var bots_s: SpinBox
var ids: Array = []


static func open(parent: Control) -> Control:
	var w = load("res://scripts/ui/watch_menu.gd").new()
	w.menu = parent
	parent.add_child(w)
	return w


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = UI.make()
	mouse_filter = MOUSE_FILTER_STOP
	var dim := ColorRect.new()
	dim.color = Color(UI.INK, 0.55)
	dim.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(dim)
	var cc := CenterContainer.new()
	cc.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(cc)
	var card := PanelContainer.new()
	var cs := UI.box(UI.CREAM, 22, 4, 8)
	for side in ["left", "right", "top", "bottom"]:
		cs.set("content_margin_" + side, 24)
	card.add_theme_stylebox_override("panel", cs)
	card.custom_minimum_size = Vector2(520, 0)
	cc.add_child(card)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	card.add_child(v)
	var t := Label.new()
	t.text = "WATCH BOTS"
	t.add_theme_font_override("font", UI.bold())
	t.add_theme_font_size_override("font_size", 28)
	t.add_theme_color_override("font_color", UI.INK)
	v.add_child(t)
	var sub := Label.new()
	sub.text = "Bots play a match on this computer while you watch.\nQ / E or arrows: next player   ·   1-9: jump to   ·   F: free camera"
	sub.add_theme_font_size_override("font_size", 14)
	sub.add_theme_color_override("font_color", UI.MUTED)
	v.add_child(sub)

	v.add_child(_caption("GAME"))
	game_o = OptionButton.new()
	ids = [["lobby", "The yard: the bots vote, then play on"], ["random", "Random game"]]
	for g in Lobby.all_games():
		ids.append([str(g[0]), "%s  (%s)" % [str(g[1]).capitalize(), g[2]]])
	for row in ids:
		game_o.add_item(row[1])
	v.add_child(game_o)

	v.add_child(_caption("BOTS"))
	bots_s = SpinBox.new()
	bots_s.min_value = 2
	bots_s.max_value = Net.MAX_PLAYERS
	bots_s.value = 6
	v.add_child(bots_s)

	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 10)
	h.alignment = BoxContainer.ALIGNMENT_END
	v.add_child(h)
	var cancel := Button.new()
	cancel.text = "Cancel"
	UI.paint(cancel, UI.PAPER, UI.INK, 16)
	cancel.pressed.connect(queue_free)
	h.add_child(cancel)
	var go := Button.new()
	go.text = "START WATCHING"
	UI.paint(go, UI.GREEN, Color.WHITE, 18)
	go.pressed.connect(_start)
	h.add_child(go)
	go.grab_focus.call_deferred()


func _caption(text: String) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", 13)
	l.add_theme_color_override("font_color", UI.MUTED)
	return l


func _unhandled_input(e: InputEvent) -> void:
	if e.is_action_pressed("ui_cancel"):
		queue_free()
		get_viewport().set_input_as_handled()


func _start() -> void:
	var mode: String = ids[game_o.selected][0]
	var port := Watch.start(mode, int(bots_s.value))
	if port == 0:
		if menu != null:
			menu.set_status("Could not start the bot server (%s)." % OS.get_executable_path().get_file())
		queue_free()
		return
	var main = get_tree().root.get_node_or_null("Main")
	var who: String = menu.name_e.text if menu != null and menu.name_e.text.strip_edges() != "" else "Spectator"
	if menu != null:
		menu.set_status("Starting %d bots on port %d. Joining as a spectator..." % [int(bots_s.value), port])
	Net.spectating = true
	Net.local_pass = ""
	# Give the headless server a moment to open its port (ENet keeps retrying the connect meanwhile).
	get_tree().create_timer(2.5).timeout.connect(func():
		if main != null and Watch.running():
			main.join_game(who, "127.0.0.1", port))
	queue_free()
