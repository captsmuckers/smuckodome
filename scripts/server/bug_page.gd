extends VBoxContainer
## Server app: the "Bug reports" page (scripts/server/panel.gd). Lists the reports players sent from the
## game (scripts/bugs.gd), newest first: time, player, category, first line. Click one for the whole
## report. "Mark read" remembers it in bug_reports_read.json next to the file; "Open file" opens the
## .jsonl (one JSON object per line).

signal count_changed(unread: int, total: int)

const UI = preload("res://scripts/ui/theme.gd")
const BugLog = preload("res://scripts/bug_log.gd")

var dir
var path := ""
var reports: Array = []     # oldest first
var read := {}              # report number (as String) -> true
var _list: ItemList
var _view: RichTextLabel
var _sel := -1


func setup(d, file: String) -> void:
	dir = d
	path = file
	_read_marks()
	reports = BugLog.load_reports(path, 500)
	if dir != null and not dir.bug_added.is_connected(_on_bug):
		dir.bug_added.connect(_on_bug)


func _ready() -> void:
	add_theme_constant_override("separation", 10)
	var head := HBoxContainer.new()
	head.add_theme_constant_override("separation", 10)
	add_child(head)
	var t := Label.new()
	t.text = "BUG REPORTS"
	t.add_theme_font_override("font", UI.bold())
	t.add_theme_font_size_override("font_size", 18)
	t.add_theme_color_override("font_color", UI.CREAM)
	t.size_flags_horizontal = SIZE_EXPAND_FILL
	head.add_child(t)
	for b in [["Mark read", _mark_sel], ["Mark all read", _mark_all], ["Open file", func(): OS.shell_open(ProjectSettings.globalize_path(path))]]:
		var btn := Button.new()
		btn.text = b[0]
		UI.paint(btn, Color("3d335a"), UI.CREAM, 13)
		btn.pressed.connect(b[1])
		head.add_child(btn)
	var where := Label.new()
	where.text = "From the game's pause menu (Report a bug / Unstuck). Saved in %s" % ProjectSettings.globalize_path(path)
	where.add_theme_font_size_override("font_size", 12)
	where.add_theme_color_override("font_color", Color("b8aed0"))
	add_child(where)
	var split := HSplitContainer.new()
	split.size_flags_vertical = SIZE_EXPAND_FILL
	add_child(split)
	_list = ItemList.new()
	_list.custom_minimum_size = Vector2(430, 0)
	_list.add_theme_font_size_override("font_size", 13)
	_list.item_selected.connect(_show)
	split.add_child(_list)
	_view = RichTextLabel.new()
	_view.selection_enabled = true
	_view.size_flags_horizontal = SIZE_EXPAND_FILL
	_view.add_theme_font_size_override("normal_font_size", 13)
	_view.add_theme_color_override("default_color", Color("e8e2f4"))
	_view.text = "Pick a report on the left."
	split.add_child(_view)
	_fill()


func _read_path() -> String:
	return path.get_base_dir().path_join("bug_reports_read.json")


func _read_marks() -> void:
	var d = JSON.parse_string(FileAccess.get_file_as_string(_read_path())) if FileAccess.file_exists(_read_path()) else null
	read = d if d is Dictionary else {}


func _save_marks() -> void:
	var f := FileAccess.open(_read_path(), FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(read))


func unread() -> int:
	var n := 0
	for r in reports:
		if not read.has(str(int(r.get("n", 0)))):
			n += 1
	return n


func _on_bug(rep: Dictionary) -> void:
	reports.append(rep)
	if reports.size() > 500:
		reports.remove_at(0)
	_fill()


func _row(r: Dictionary) -> String:
	var first := str(r.get("details", "")).get_slice("\n", 0).substr(0, 60)
	if first == "" and r.has("unstuck"):
		first = "unstuck in %s" % str(r.unstuck.get("mode", "?"))
	return "%s#%d  %s  %s  ·  %s  ·  %s" % ["" if read.has(str(int(r.get("n", 0)))) else "● ", int(r.get("n", 0)),
		str(r.get("time", "")).replace("T", " ").substr(5, 11), str(r.get("player", "?")), str(r.get("category", "")), first]


func _fill() -> void:
	if _list == null:
		return
	_list.clear()
	for i in range(reports.size() - 1, -1, -1):
		var idx := _list.add_item(_row(reports[i]))
		_list.set_item_metadata(idx, i)
		if not read.has(str(int(reports[i].get("n", 0)))):
			_list.set_item_custom_fg_color(idx, UI.YELLOW)
	count_changed.emit(unread(), reports.size())


func _show(idx: int) -> void:
	_sel = int(_list.get_item_metadata(idx))
	var r: Dictionary = reports[_sel]
	var head := "#%d  %s  %s  (peer %d, %s)\nRoom: %s   Version: %s   Kind: %s\nCategory: %s\n" % [int(r.get("n", 0)), str(r.get("time", "")),
		str(r.get("player", "?")), int(r.get("peer", 0)), str(r.get("where", "")), str(r.get("room", "")), str(r.get("version", "")),
		str(r.get("kind", "")), str(r.get("category", ""))]
	if r.has("re"):
		head += "A note on report #%d\n" % int(r.re)
	head += "\n" + (str(r.get("details", "")) if str(r.get("details", "")) != "" else "(no text)") + "\n\n"
	var rest := r.duplicate(true)
	for k in ["n", "time", "player", "peer", "room", "version", "kind", "category", "details", "re", "where"]:
		rest.erase(k)
	_view.text = head + JSON.stringify(rest, "  ", false)


func _mark_sel() -> void:
	if _sel >= 0 and _sel < reports.size():
		read[str(int(reports[_sel].get("n", 0)))] = true
		_save_marks()
		_fill()


func _mark_all() -> void:
	for r in reports:
		read[str(int(r.get("n", 0)))] = true
	_save_marks()
	_fill()
