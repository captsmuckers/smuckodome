extends Control
## Main menu: name, server address, join / host.

const CFG := "user://settings.cfg"

var name_e: LineEdit
var addr_e: LineEdit
var port_e: LineEdit
var status_l: Label


func _ready() -> void:
	set_anchors_preset(PRESET_FULL_RECT)
	var bg := ColorRect.new()
	bg.color = Color(0.22, 0.42, 0.25)
	bg.set_anchors_preset(PRESET_FULL_RECT)
	add_child(bg)
	var cc := CenterContainer.new()
	cc.set_anchors_preset(PRESET_FULL_RECT)
	add_child(cc)
	var panel := PanelContainer.new()
	cc.add_child(panel)
	var m := MarginContainer.new()
	for side in ["left", "right", "top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 28)
	panel.add_child(m)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	v.custom_minimum_size = Vector2(460, 0)
	m.add_child(v)

	var t := Label.new()
	t.text = "SUBURBAN DISASTER"
	t.add_theme_font_size_override("font_size", 44)
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(t)
	var sub := Label.new()
	sub.text = "a physics party game of questionable quality"
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	sub.modulate = Color(1, 1, 1, 0.7)
	v.add_child(sub)

	name_e = _field(v, "Your name")
	addr_e = _field(v, "Server address")
	port_e = _field(v, "Port")

	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 10)
	v.add_child(h)
	var join := Button.new()
	join.text = "Join Server"
	join.size_flags_horizontal = SIZE_EXPAND_FILL
	join.custom_minimum_size = Vector2(0, 44)
	join.pressed.connect(_join)
	h.add_child(join)
	var host := Button.new()
	host.text = "Host && Play"
	host.size_flags_horizontal = SIZE_EXPAND_FILL
	host.pressed.connect(_host)
	h.add_child(host)
	var quit := Button.new()
	quit.text = "Quit"
	quit.pressed.connect(func(): get_tree().quit())
	h.add_child(quit)

	status_l = Label.new()
	status_l.autowrap_mode = TextServer.AUTOWRAP_WORD
	status_l.modulate = Color(1, 0.85, 0.4)
	v.add_child(status_l)

	var hint := Label.new()
	hint.text = "Move: WASD / left stick    Jump: Space / A\nGrab (hold): E, Shift, LMB / RT, RB\nSlap, or throw while grabbing: F, RMB / X, LT\nLeave: Esc twice"
	hint.modulate = Color(1, 1, 1, 0.6)
	v.add_child(hint)

	var cfg := ConfigFile.new()
	cfg.load(CFG)
	name_e.text = cfg.get_value("net", "name", "Player%d" % (randi() % 100))
	addr_e.text = cfg.get_value("net", "address", "127.0.0.1")
	port_e.text = str(cfg.get_value("net", "port", Net.DEFAULT_PORT))
	join.grab_focus()


func _field(parent: Control, label_text: String) -> LineEdit:
	var l := Label.new()
	l.text = label_text
	parent.add_child(l)
	var e := LineEdit.new()
	e.custom_minimum_size = Vector2(0, 36)
	parent.add_child(e)
	return e


func set_status(s: String) -> void:
	if status_l:
		status_l.text = s


func _save() -> void:
	var cfg := ConfigFile.new()
	cfg.set_value("net", "name", name_e.text)
	cfg.set_value("net", "address", addr_e.text)
	cfg.set_value("net", "port", int(port_e.text))
	cfg.save(CFG)


func _join() -> void:
	_save()
	get_parent().join_game(name_e.text, addr_e.text.strip_edges(), int(port_e.text))


func _host() -> void:
	_save()
	get_parent().host_game(name_e.text, int(port_e.text))
