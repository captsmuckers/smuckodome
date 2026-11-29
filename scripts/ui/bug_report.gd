extends Control
## The bug report window (pause menu > Report a bug, or F8). BugReport.open(hud, bugs, follow) where
## follow is {} or the pending "add a note" of the last unstuck ({"n", "cat", "ctx"}).
## A category dropdown (preselected: where you are), the details box (2000 characters), the attached
## info (collapsed; exactly what gets sent) and Send / Cancel. Esc closes it. While it's open the HUD
## counts as a menu (hud.blocking()), so typing doesn't move your player or fire hotkeys.

signal closed

const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")
const MAX := 2000

var bugs
var follow := {}
var ctx := {}
var cats: Array = []
var _opt: OptionButton
var _text: TextEdit
var _count: Label
var _info_b: Button
var _info: TextEdit
var _status: Label
var _send: Button
var _sent := false


static func open(parent: Node, b, follow_up := {}) -> Control:
	var w = load("res://scripts/ui/bug_report.gd").new()
	w.bugs = b
	w.follow = follow_up
	w.name = "BugReport"
	parent.add_child(w)
	return w


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = UI.make()
	mouse_filter = MOUSE_FILTER_STOP
	ctx = follow.get("ctx", {}) if not follow.is_empty() else bugs.client_context()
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
		cs.set("content_margin_" + side, 22)
	card.add_theme_stylebox_override("panel", cs)
	card.custom_minimum_size = Vector2(minf(640, get_viewport_rect().size.x - 40), 0)
	cc.add_child(card)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	card.add_child(v)
	var t := Label.new()
	t.text = "ADD A NOTE TO REPORT #%d" % int(follow.n) if not follow.is_empty() else "REPORT A BUG"
	t.add_theme_font_override("font", UI.bold())
	t.add_theme_font_size_override("font_size", 28)
	v.add_child(t)
	var sub := Label.new()
	sub.text = "It goes to whoever runs this server, with the info below. Nothing leaves the server." \
		if follow.is_empty() else "You were unstuck and the report was sent. Tell us what happened (optional)."
	sub.add_theme_font_size_override("font_size", 14)
	sub.add_theme_color_override("font_color", UI.MUTED)
	sub.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(sub)

	v.add_child(_caption("What is it about?"))
	_opt = OptionButton.new()
	_opt.name = "Category"
	var here := str(follow.get("cat", "")) if not follow.is_empty() else str(ctx.get("where", ""))
	cats = bugs.categories()
	if here != "" and cats.has(here):
		_opt.add_item("Where I am: " + here)
		_opt.set_item_metadata(0, here)
	for c in cats:
		_opt.add_item(c)
		_opt.set_item_metadata(_opt.item_count - 1, c)
	_opt.select(0)
	_opt.get_popup().max_size = Vector2i(600, 420)
	v.add_child(_opt)

	v.add_child(_caption("What happened? (and what did you expect?)"))
	_text = TextEdit.new()
	_text.name = "Details"
	_text.placeholder_text = "What happened? What did you expect?\nE.g. \"I fell through the floor by the slots after a throw.\""
	_text.custom_minimum_size = Vector2(0, 170)
	_text.wrap_mode = TextEdit.LINE_WRAPPING_BOUNDARY
	_text.text_changed.connect(_on_text)
	_paper(_text)
	v.add_child(_text)
	_count = Label.new()
	_count.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_count.add_theme_font_size_override("font_size", 13)
	_count.add_theme_color_override("font_color", UI.MUTED)
	v.add_child(_count)
	_on_text()

	_info_b = Button.new()
	_info_b.name = "Info"
	_info_b.flat = true
	_info_b.alignment = HORIZONTAL_ALIGNMENT_LEFT
	_info_b.add_theme_font_size_override("font_size", 15)
	_info_b.pressed.connect(_toggle_info)
	v.add_child(_info_b)
	_info = TextEdit.new()
	_info.editable = false
	_info.text = _info_text()
	_info.custom_minimum_size = Vector2(0, 160)
	_info.add_theme_font_size_override("font_size", 12)
	_info.visible = false
	_paper(_info)
	v.add_child(_info)
	_set_info_label()

	_status = Label.new()
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_status.add_theme_font_size_override("font_size", 16)
	v.add_child(_status)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 10)
	row.alignment = BoxContainer.ALIGNMENT_END
	v.add_child(row)
	var cancel := Button.new()
	cancel.name = "Cancel"
	cancel.text = "Cancel" if follow.is_empty() else "No thanks"
	cancel.custom_minimum_size = Vector2(130, 44)
	UI.paint(cancel, UI.PAPER, UI.INK, 17)
	cancel.pressed.connect(close)
	row.add_child(cancel)
	_send = Button.new()
	_send.name = "Send"
	_send.text = "Send report" if follow.is_empty() else "Send note"
	_send.custom_minimum_size = Vector2(170, 44)
	UI.paint(_send, UI.GREEN, Color.WHITE, 17)
	_send.pressed.connect(_on_send)
	row.add_child(_send)
	bugs.report_result.connect(_on_result)
	_text.grab_focus.call_deferred()


## The theme only styles LineEdits: give the text boxes the same paper look.
func _paper(t: TextEdit) -> void:
	for st in [["normal", UI.PAPER, UI.INK], ["focus", Color.WHITE, UI.ORANGE], ["read_only", Color(UI.PAPER, 0.85), UI.INK]]:
		var b := UI.box(st[1], 10, 3, 0, st[2])
		for side in ["left", "right", "top", "bottom"]:
			b.set("content_margin_" + side, 10)
		t.add_theme_stylebox_override(st[0], b)
	t.add_theme_color_override("font_color", UI.INK)
	t.add_theme_color_override("font_readonly_color", UI.INK)
	t.add_theme_color_override("font_placeholder_color", Color(UI.MUTED, 0.75))
	t.add_theme_color_override("caret_color", UI.INK)
	t.add_theme_color_override("selection_color", Color(UI.YELLOW, 0.6))


func _caption(s: String) -> Label:
	var l := Label.new()
	l.text = s
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", 16)
	return l


func _on_text() -> void:
	if _text.text.length() > MAX:
		var line := _text.get_caret_line()
		var col := _text.get_caret_column()
		_text.text = _text.text.substr(0, MAX)
		_text.set_caret_line(line)
		_text.set_caret_column(col)
	_count.text = "%d / %d" % [_text.text.length(), MAX]


func _set_info_label() -> void:
	_info_b.text = ("Attached info %s  (where you are, camera, ping, your last log lines)" % ("▾" if _info.visible else "▸"))


func _toggle_info() -> void:
	_info.visible = not _info.visible
	_set_info_label()


func _info_text() -> String:
	var shown := ctx.duplicate(true)
	var lines := "\n".join(PackedStringArray(shown.get("log", [])))
	shown.erase("log")
	return JSON.stringify(shown, "  ", false) + "\n\nLast log lines:\n" + lines + "\n\n(The server adds its own view of you and its last log lines.)"


func category() -> String:
	return str(_opt.get_item_metadata(_opt.selected))


func _on_send() -> void:
	if _sent:
		return
	if follow.is_empty() and _text.text.strip_edges() == "":
		_status.add_theme_color_override("font_color", UI.RED)
		_status.text = "Tell us what happened first (a sentence is plenty)."
		return
	if not follow.is_empty() and _text.text.strip_edges() == "":
		close()
		return
	_sent = true
	_send.disabled = true
	_status.add_theme_color_override("font_color", UI.MUTED)
	_status.text = "Sending..."
	Audio.ui("click")
	bugs.send_report(category(), _text.text, ctx, int(follow.get("n", 0)))


func _on_result(ok: bool, n: int, msg: String) -> void:
	if ok:
		_status.add_theme_color_override("font_color", UI.GREEN)
		_status.text = "Thanks! Report #%d sent." % n
		get_tree().create_timer(1.4).timeout.connect(close)
	else:
		_sent = false
		_send.disabled = false
		_status.add_theme_color_override("font_color", UI.RED)
		_status.text = msg


func close() -> void:
	if is_queued_for_deletion():
		return
	closed.emit()
	queue_free()


func _unhandled_input(e: InputEvent) -> void:
	if e.is_action_pressed("menu") or e.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		close()
