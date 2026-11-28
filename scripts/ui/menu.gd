extends Control
## Main menu: your name, the server, its lobbies. Join one or make your own.
## If the server runs newer mini-games, the game downloads them and restarts by itself.

const CFG := "user://settings.cfg"
const BrowserScript = preload("res://scripts/browser.gd")
const REFRESH := 5.0

var name_e: LineEdit
var addr_e: LineEdit
var port_e: LineEdit
var pass_e: LineEdit
var room_e: LineEdit
var list_box: VBoxContainer
var status_l: Label
var bar: ProgressBar
var create_b: Button
var browser
var rooms: Array = []
var _refresh_t := 0.0
var _updating := false
var _test := ""   # --menu-test=ADDR: headless check that drives the menu from code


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
		m.add_theme_constant_override("margin_" + side, 24)
	panel.add_child(m)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 8)
	v.custom_minimum_size = Vector2(620, 0)
	m.add_child(v)

	var t := Label.new()
	t.text = "SMUCKODOME"
	t.add_theme_font_size_override("font_size", 40)
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(t)
	var sub := Label.new()
	sub.text = "Smuck Happens."
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	sub.add_theme_font_size_override("font_size", 22)
	sub.modulate = Color(1, 0.8, 0.5)
	v.add_child(sub)
	var ver := Label.new()
	ver.text = "content %s" % Boot.content_version()
	ver.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	ver.modulate = Color(1, 1, 1, 0.4)
	ver.add_theme_font_size_override("font_size", 12)
	v.add_child(ver)

	var top := HBoxContainer.new()
	top.add_theme_constant_override("separation", 8)
	v.add_child(top)
	name_e = _field(top, "Your name", 160)
	addr_e = _field(top, "Server", 0)
	addr_e.get_parent().size_flags_horizontal = SIZE_EXPAND_FILL
	port_e = _field(top, "Port", 70)
	var refresh := Button.new()
	refresh.text = "Refresh"
	refresh.size_flags_vertical = SIZE_SHRINK_END
	refresh.custom_minimum_size = Vector2(0, 36)
	refresh.pressed.connect(_refresh)
	top.add_child(refresh)

	var lh := Label.new()
	lh.text = "LOBBIES"
	lh.modulate = Color(1, 0.9, 0.5)
	v.add_child(lh)
	var sc := ScrollContainer.new()
	sc.custom_minimum_size = Vector2(0, 190)
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	v.add_child(sc)
	list_box = VBoxContainer.new()
	list_box.size_flags_horizontal = SIZE_EXPAND_FILL
	list_box.add_theme_constant_override("separation", 4)
	sc.add_child(list_box)

	var mk := HBoxContainer.new()
	mk.add_theme_constant_override("separation", 8)
	v.add_child(mk)
	room_e = _field(mk, "New lobby name", 0)
	room_e.get_parent().size_flags_horizontal = SIZE_EXPAND_FILL
	pass_e = _field(mk, "Password (optional)", 180)
	pass_e.secret = true
	create_b = Button.new()
	create_b.text = "Create Lobby"
	create_b.size_flags_vertical = SIZE_SHRINK_END
	create_b.custom_minimum_size = Vector2(130, 36)
	create_b.pressed.connect(_create)
	mk.add_child(create_b)

	status_l = Label.new()
	status_l.autowrap_mode = TextServer.AUTOWRAP_WORD
	status_l.modulate = Color(1, 0.85, 0.4)
	v.add_child(status_l)
	bar = ProgressBar.new()
	bar.visible = false
	bar.custom_minimum_size = Vector2(0, 18)
	v.add_child(bar)

	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 8)
	v.add_child(h)
	var direct := Button.new()
	direct.text = "Direct Connect"
	direct.tooltip_text = "Join a game server at Server:Port directly (no lobby list)"
	direct.pressed.connect(_direct)
	h.add_child(direct)
	var host := Button.new()
	host.text = "Host && Play Here"
	host.tooltip_text = "Run a game on this computer; friends Direct Connect to you"
	host.pressed.connect(_host)
	h.add_child(host)
	var spacer := Control.new()
	spacer.size_flags_horizontal = SIZE_EXPAND_FILL
	h.add_child(spacer)
	var quit := Button.new()
	quit.text = "Quit"
	quit.pressed.connect(func(): get_tree().quit())
	h.add_child(quit)

	var hint := Label.new()
	hint.text = "Move: WASD / left stick    Jump: Space / A    Grab (hold): E, Shift, LMB / RT, RB\nSlap, or throw while grabbing: F, RMB / X, LT    Use / tape / vehicles: Q / Y    Leave: Esc twice"
	hint.modulate = Color(1, 1, 1, 0.55)
	hint.add_theme_font_size_override("font_size", 13)
	v.add_child(hint)

	var cfg := ConfigFile.new()
	cfg.load(CFG)
	var rng := RandomNumberGenerator.new()
	rng.seed = Time.get_ticks_usec() ^ int(Time.get_unix_time_from_system() * 1000.0)
	name_e.text = cfg.get_value("net", "name", "Player%d" % rng.randi_range(10, 99))
	if Net.local_name != "Player":
		name_e.text = Net.local_name   # --name=X
	addr_e.text = cfg.get_value("net", "address", "")
	port_e.text = str(cfg.get_value("net", "port", Net.DEFAULT_PORT))
	addr_e.placeholder_text = "e.g. gaming.example.com"
	addr_e.text_submitted.connect(func(_s): _refresh())

	browser = BrowserScript.new()
	add_child(browser)
	browser.rooms_listed.connect(_on_rooms)
	browser.created.connect(_on_created)
	browser.error.connect(_on_error)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--menu-test="):
			_test = a.substr(12)
			addr_e.text = _test.get_slice(":", 0)
			if _test.contains(":"):
				port_e.text = _test.get_slice(":", 1)
	if addr_e.text != "":
		_refresh()
	else:
		set_status("Type the server address and press Refresh.")
	refresh.grab_focus()


func _field(parent: Control, label_text: String, w: float) -> LineEdit:
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 2)
	parent.add_child(box)
	var l := Label.new()
	l.text = label_text
	l.add_theme_font_size_override("font_size", 13)
	box.add_child(l)
	var e := LineEdit.new()
	e.custom_minimum_size = Vector2(w, 36)
	box.add_child(e)
	return e


func set_status(s: String) -> void:
	if status_l:
		status_l.text = s
	if _test != "" and s != "":
		Net.log_line("[menu] " + s)


func _process(dt: float) -> void:
	if _updating or addr_e.text.strip_edges() == "":
		return
	_refresh_t -= dt
	if _refresh_t <= 0.0 and not browser.busy():
		_refresh(true)


func _save() -> void:
	var cfg := ConfigFile.new()
	cfg.set_value("net", "name", name_e.text)
	cfg.set_value("net", "address", addr_e.text.strip_edges())
	cfg.set_value("net", "port", int(port_e.text))
	if _test == "":
		cfg.save(CFG)


func _main():
	return get_parent()


func _refresh(quiet := false) -> void:
	_refresh_t = REFRESH
	if _updating or browser.busy():
		return
	if addr_e.text.strip_edges() == "":
		set_status("Type the server address first.")
		return
	_save()
	if browser.address != addr_e.text.strip_edges() or browser.port != int(port_e.text):
		if not browser.open(addr_e.text, int(port_e.text)):
			return
	if not quiet:
		set_status("Asking %s for lobbies..." % addr_e.text.strip_edges())
	browser.list()


func _on_rooms(r: Array) -> void:
	rooms = r
	if _main().needs_update(browser.info):
		if Boot.enabled:
			_updating = true
			bar.visible = true
			set_status("New mini-games on the server (version %s). Downloading..." % browser.info.version)
			_main().update_and_restart(browser, browser.address, func(f): bar.value = f * 100.0)
			return
		set_status("The server runs content %s, this copy runs %s and can't update itself (running from source?)." % [browser.info.version, Boot.content_version()])
	elif status_l.text.begins_with("Asking") or status_l.text.begins_with("No answer"):
		set_status("" if not r.is_empty() else "No lobbies yet. Make one!")
	for c in list_box.get_children():
		c.queue_free()
	for room in r:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 8)
		list_box.add_child(row)
		var l := Label.new()
		var old: bool = str(room.get("version", "")) != "" and str(room.get("version", "")) != Boot.content_version() and Boot.content_version() != "dev" and str(room.version) != "dev"
		l.text = "%s%s%s" % [room.name, "  [locked]" if room.locked else "", "  (older version, finishing up)" if old else ""]
		l.size_flags_horizontal = SIZE_EXPAND_FILL
		l.clip_text = true
		row.add_child(l)
		var info := Label.new()
		info.text = "%d/%d   %s" % [room.players, room.max, str(room.mode).capitalize()]
		info.custom_minimum_size = Vector2(190, 0)
		info.modulate = Color(1, 1, 1, 0.7)
		row.add_child(info)
		var j := Button.new()
		j.text = "Join"
		j.custom_minimum_size = Vector2(80, 32)
		j.disabled = room.players >= room.max or old
		j.pressed.connect(_join_room.bind(room))
		row.add_child(j)
	if _test != "":
		Net.log_line("[menu] %d lobby rows" % list_box.get_child_count())
		if not r.is_empty():
			_join_room(r[0])
		elif not _test_created:
			_test_created = true
			room_e.text = "Menu Test"
			_create()


var _test_created := false


func _join_room(room: Dictionary) -> void:
	if room.locked and pass_e.text == "":
		set_status("'%s' is locked. Type its password in the Password box, then Join." % room.name)
		pass_e.grab_focus()
		return
	_save()
	Net.local_pass = pass_e.text
	set_status("Joining %s..." % room.name)
	_main().join_game(name_e.text, browser.address, int(room.port))


func _create() -> void:
	if browser.busy() or _updating:
		return
	if addr_e.text.strip_edges() == "":
		set_status("Type the server address first.")
		return
	_save()
	if browser.address != addr_e.text.strip_edges() or browser.port != int(port_e.text):
		if not browser.open(addr_e.text, int(port_e.text)):
			return
	var rn := room_e.text.strip_edges()
	if rn == "":
		rn = "%s's lobby" % name_e.text.strip_edges()
	create_b.disabled = true
	set_status("Starting lobby '%s'..." % rn)
	browser.create(rn, pass_e.text)


func _on_created(rp: int, rn: String) -> void:
	create_b.disabled = false
	Net.local_pass = pass_e.text
	set_status("Lobby '%s' is ready. Joining..." % rn)
	_main().join_game(name_e.text, browser.address, rp)


func _on_error(msg: String) -> void:
	create_b.disabled = false
	_updating = false
	bar.visible = false
	set_status(msg)


func _direct() -> void:
	_save()
	Net.local_pass = pass_e.text
	_main().join_game(name_e.text, addr_e.text.strip_edges(), int(port_e.text))


func _host() -> void:
	_save()
	_main().host_game(name_e.text, int(port_e.text))
