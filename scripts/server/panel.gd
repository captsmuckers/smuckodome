extends Control
## "SmuckoDome Server": the room manager with a window. Shows version, players, lobbies and live logs,
## and has the settings (start with Windows, tray, auto-update, ports, firewall).
## Runs the same manager as `--directory`; lobbies are still separate processes and keep running
## through a restart (the new manager adopts them).

const UI = preload("res://scripts/ui/theme.gd")
const DirectoryScript = preload("res://scripts/directory.gd")
const OSTools = preload("res://scripts/server/os_tools.gd")
const BugPage = preload("res://scripts/server/bug_page.gd")

const DEFAULTS := {
	"port": 9960, "lobby_lo": 9961, "lobby_hi": 9979, "http_port": 9980, "max_rooms": 19, "idle_min": 5,
	"auto_update": true, "repo": "captsmuckers/smuckodome", "content_url": "",
	"start_minimized": false, "close_to_tray": false, "public_name": "",
}
const SRC_COLORS := [Color("8ecae6"), Color("b5e48c"), Color("ffafcc"), Color("ffc8a2"), Color("cdb4db"), Color("a0e7e5")]

var dir
var cfg := ConfigFile.new()
var cfg_path := ""
var base := ""
var start_error := ""
# widgets
var status_pill: PanelContainer
var status_l: Label
var stat_players: Label
var stat_lobbies: Label
var stat_version: Label
var stat_update: Label
var stat_addr: Label
var stat_uptime: Label
var rooms_box: VBoxContainer
var log_view: RichTextLabel
var log_filter: OptionButton
var toast: Label
var pages := {}
var tabs := {}
var tray: StatusIndicator = null
var tray_menu: PopupMenu = null
var confirm: ConfirmationDialog
var _confirm_action := Callable()
var _dirty := true
var _rooms_sig := ""
var _tick := 0.0
var _src_color := {}
var _filter := ""
var _quitting := false
var settings_ctl := {}
var public_ip := ""
var _ip_t := 0.0
var _ip_req: HTTPRequest = null
var _ip_try := 0
var stat_public: Label
const IP_SERVICES := ["https://api.ipify.org", "https://icanhazip.com", "https://ifconfig.me/ip"]


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = UI.make()
	get_tree().set_auto_accept_quit(false)
	get_window().title = "SmuckoDome Server"
	get_window().min_size = Vector2i(980, 620)
	base = OSTools.base_dir()
	cfg_path = base.path_join("server.cfg")
	cfg.load(cfg_path)
	_start_manager()
	_build()
	_make_tray()
	_load_logs()
	if dir != null:
		dir.changed.connect(func(): _dirty = true)
		dir.log_added.connect(_on_log)
	_refresh()
	if start_error != "":
		show_toast(start_error, 0.0)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--page="):
			_show_page(a.substr(7))   # screenshots
		elif a.begins_with("--test-close-after="):   # headless test of "Close lobby"
			get_tree().create_timer(float(a.substr(19))).timeout.connect(func():
				for rp in dir.rooms.keys():
					dir.close_room(rp))
	if _opt("start_minimized") or OS.get_cmdline_user_args().has("--minimized"):
		_hide_to_tray.call_deferred()


func _opt(k: String):
	return cfg.get_value("server", k, DEFAULTS[k])


# ------------------------------------------------------------------ manager

func _start_manager() -> void:
	dir = DirectoryScript.new()
	dir.name = "Directory"
	add_child(dir)
	var opts := {
		"port": _opt("port"), "rooms": "%d-%d" % [_opt("lobby_lo"), _opt("lobby_hi")], "max-rooms": _opt("max_rooms"),
		"idle-exit": int(_opt("idle_min")) * 60, "http-port": _opt("http_port"), "log-file": base.path_join("server.log"),
		"bug-file": base.path_join("bug_reports.jsonl"),   # bug reports from the game (scripts/bugs.gd), next to server.log
	}
	if Boot.patched:
		opts["content"] = Boot.patch_path
		opts["watch"] = base.path_join("content.pck")
		if _opt("auto_update") and str(_opt("repo")) != "":
			opts["update-from"] = _opt("repo")
	if str(_opt("content_url")) != "":
		opts["content-url"] = _opt("content_url")
	dir.on_restart = restart_app
	Net.log_line("SmuckoDome Server %s starting (folder %s)" % [Boot.content_version(), base])
	var err: Error = dir.setup(opts)
	if err != OK:
		start_error = "The server couldn't start (%s). Is another SmuckoDome server already running, or is UDP %d / TCP %d used by something else?" \
			% [error_string(err), _opt("port"), _opt("http_port")]
		Net.log_line(start_error)


func restart_app(minimized := false) -> void:
	if _quitting:
		return
	_quitting = true
	var args: Array = []
	if OS.has_feature("editor"):
		args = ["--path", ProjectSettings.globalize_path("res://"), "--", "--server-gui"]
	if minimized or (get_window() != null and not get_window().visible):
		args += ["--"] if args.is_empty() else []
		args.append("--minimized")
	Net.log_line("Restarting the server app (lobbies keep running)...")
	OS.set_restart_on_exit(true, PackedStringArray(args))
	get_tree().quit()


func _really_quit() -> void:
	_quitting = true
	if dir != null:
		dir.stop_all()
	get_tree().quit()


func _ask_quit() -> void:
	var n: int = dir.player_count() if dir != null else 0
	if n > 0:
		_ask("Stop the server? %d player%s will be disconnected." % [n, "" if n == 1 else "s"], "Stop server", _really_quit)
	else:
		_really_quit()


func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST and not _quitting:
		if _opt("close_to_tray"):
			_hide_to_tray()
			show_toast("Still running (Settings: closing the window keeps it running). Use Stop server to quit.")
		else:
			_ask_quit()


# ------------------------------------------------------------------ tray

func _make_tray() -> void:
	if not DisplayServer.has_feature(DisplayServer.FEATURE_STATUS_INDICATOR):
		return
	tray = StatusIndicator.new()
	tray_menu = PopupMenu.new()
	tray_menu.name = "TrayMenu"
	tray_menu.add_item("Show SmuckoDome Server", 0)
	tray_menu.add_separator()
	tray_menu.add_item("Stop server and quit", 1)
	tray_menu.id_pressed.connect(func(id):
		if id == 0:
			_show_window()
		else:
			_show_window()
			_ask_quit())
	add_child(tray_menu)
	tray.icon = _tray_icon()
	tray.tooltip = "SmuckoDome Server"
	add_child(tray)
	tray.menu = tray.get_path_to(tray_menu)
	tray.pressed.connect(func(_b, _p): _show_window())


func _tray_icon() -> Texture2D:
	var n := 32
	var img := Image.create(n, n, false, Image.FORMAT_RGBA8)
	for y in n:
		for x in n:
			var d := Vector2(x + 0.5 - n / 2.0, y + 0.5 - n / 2.0).length()
			if d < 13.5:
				img.set_pixel(x, y, UI.YELLOW)
			elif d < 16.0:
				img.set_pixel(x, y, UI.INK)
	# a tiny smuck face: two eyes
	for e in [Vector2(11, 13), Vector2(20, 13)]:
		for y in range(-2, 3):
			for x in range(-2, 3):
				if Vector2(x, y).length() < 2.6:
					img.set_pixel(int(e.x) + x, int(e.y) + y, UI.INK)
	for x in range(10, 22):
		img.set_pixel(x, 21 + int(abs(x - 16) < 3), UI.INK)
	return ImageTexture.create_from_image(img)


## Minimize, then hide (Windows can refuse to hide the main window; then it just stays minimized,
## still in the taskbar, and the tray icon still works).
func _hide_to_tray() -> void:
	get_window().mode = Window.MODE_MINIMIZED
	if tray != null:
		get_window().hide.call_deferred()


func _show_window() -> void:
	get_window().show()
	get_window().mode = Window.MODE_WINDOWED
	get_window().move_to_foreground()
	get_window().grab_focus()


# ------------------------------------------------------------------ layout

func _build() -> void:
	var bg := ColorRect.new()
	bg.color = Color("221b35")
	bg.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(bg)
	var m := MarginContainer.new()
	m.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for side in ["left", "right", "top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 18)
	add_child(m)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 14)
	m.add_child(v)

	# header
	var head := HBoxContainer.new()
	head.add_theme_constant_override("separation", 14)
	v.add_child(head)
	var t1 := _big_label("SMUCKODOME", 34, UI.YELLOW)
	head.add_child(t1)
	var t2 := _big_label("SERVER", 34, UI.CREAM)
	head.add_child(t2)
	status_pill = PanelContainer.new()
	status_pill.size_flags_vertical = SIZE_SHRINK_CENTER
	head.add_child(status_pill)
	status_l = Label.new()
	status_l.add_theme_font_override("font", UI.bold())
	status_l.add_theme_font_size_override("font_size", 15)
	status_pill.add_child(status_l)
	var sp := Control.new()
	sp.size_flags_horizontal = SIZE_EXPAND_FILL
	head.add_child(sp)
	for page in ["Dashboard", "Bugs", "Settings"]:
		var b := Button.new()
		b.text = page
		b.size_flags_vertical = SIZE_SHRINK_CENTER
		b.pressed.connect(_show_page.bind(page))
		head.add_child(b)
		tabs[page] = b
	var hide_b := Button.new()
	hide_b.text = "Hide to tray" if DisplayServer.has_feature(DisplayServer.FEATURE_STATUS_INDICATOR) else "Minimize"
	hide_b.size_flags_vertical = SIZE_SHRINK_CENTER
	UI.paint(hide_b, Color("3d335a"), UI.CREAM, 15)
	hide_b.pressed.connect(_hide_to_tray)
	head.add_child(hide_b)
	var quit_b := Button.new()
	quit_b.text = "Stop server"
	quit_b.size_flags_vertical = SIZE_SHRINK_CENTER
	UI.paint(quit_b, UI.RED, Color.WHITE, 15)
	quit_b.pressed.connect(_ask_quit)
	head.add_child(quit_b)

	var stack := Control.new()
	stack.size_flags_vertical = SIZE_EXPAND_FILL
	v.add_child(stack)
	pages["Dashboard"] = _dashboard()
	pages["Bugs"] = _bugs_page()
	pages["Settings"] = _settings()
	for k in pages:
		pages[k].set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		stack.add_child(pages[k])

	toast = Label.new()
	toast.add_theme_font_override("font", UI.bold())
	toast.add_theme_font_size_override("font_size", 15)
	toast.add_theme_color_override("font_color", UI.INK)
	toast.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	var tp := PanelContainer.new()
	tp.add_theme_stylebox_override("panel", _pad(UI.box(UI.YELLOW, 12, 3, 4), 14, 8))
	tp.add_child(toast)
	tp.visible = false
	v.add_child(tp)

	confirm = ConfirmationDialog.new()
	confirm.title = "SmuckoDome Server"
	confirm.confirmed.connect(func():
		if _confirm_action.is_valid():
			_confirm_action.call())
	add_child(confirm)
	_show_page("Dashboard")


func _dashboard() -> Control:
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 14)
	# stat cards
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 14)
	v.add_child(row)
	var c1 := _stat_card(row, "PLAYERS ONLINE")
	stat_players = c1[0]
	var c2 := _stat_card(row, "SERVERS")
	stat_lobbies = c2[0]
	var c3 := _stat_card(row, "VERSION")
	stat_version = c3[0]
	stat_update = _small(c3[1], "", 12)
	var ub := Button.new()
	ub.text = "Check for updates"
	UI.paint(ub, UI.BLUE, Color.WHITE, 13)
	ub.pressed.connect(func():
		if dir == null or dir.update_repo == "":
			show_toast("Updates come from GitHub releases. Turn on auto-update in Settings (needs content.pck next to the exe).")
		else:
			stat_update.text = "checking..."
			dir.check_update_now())
	c3[1].add_child(ub)
	var c4 := _stat_card(row, "ADDRESS")
	stat_addr = c4[0]
	stat_addr.add_theme_font_size_override("font_size", 22)
	stat_public = _big_label("", 15, UI.INK)
	stat_public.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	c4[1].add_child(stat_public)
	stat_uptime = _small(c4[1], "", 12)
	# lobbies | log
	var split := HSplitContainer.new()
	split.size_flags_vertical = SIZE_EXPAND_FILL
	split.split_offset = 80
	v.add_child(split)
	var lc := _card()
	lc.size_flags_horizontal = SIZE_EXPAND_FILL
	split.add_child(lc)
	var lv := VBoxContainer.new()
	lv.add_theme_constant_override("separation", 8)
	lc.add_child(lv)
	lv.add_child(_caption("SERVERS"))
	var sc := ScrollContainer.new()
	sc.size_flags_vertical = SIZE_EXPAND_FILL
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	lv.add_child(sc)
	rooms_box = VBoxContainer.new()
	rooms_box.size_flags_horizontal = SIZE_EXPAND_FILL
	rooms_box.add_theme_constant_override("separation", 10)
	sc.add_child(rooms_box)

	var gc := PanelContainer.new()
	gc.add_theme_stylebox_override("panel", _pad(UI.box(Color("140f22"), 18, 3, 6, Color("4a3f6b")), 14, 12))
	gc.size_flags_horizontal = SIZE_EXPAND_FILL
	split.add_child(gc)
	var gv := VBoxContainer.new()
	gv.add_theme_constant_override("separation", 8)
	gc.add_child(gv)
	var gh := HBoxContainer.new()
	gv.add_child(gh)
	var lt := _caption("LOG")
	lt.add_theme_color_override("font_color", UI.CREAM)
	lt.size_flags_horizontal = SIZE_EXPAND_FILL
	gh.add_child(lt)
	log_filter = OptionButton.new()
	log_filter.add_theme_font_size_override("font_size", 14)
	log_filter.item_selected.connect(func(i):
		_filter = "" if i == 0 else log_filter.get_item_text(i)
		_load_logs())
	gh.add_child(log_filter)
	var of := Button.new()
	of.text = "Open log file"
	UI.paint(of, Color("3d335a"), UI.CREAM, 13)
	of.pressed.connect(func(): OS.shell_open(base.path_join("server.log")))
	gh.add_child(of)
	log_view = RichTextLabel.new()
	log_view.bbcode_enabled = true
	log_view.scroll_following = true
	log_view.selection_enabled = true
	log_view.size_flags_vertical = SIZE_EXPAND_FILL
	log_view.add_theme_font_size_override("normal_font_size", 13)
	log_view.add_theme_font_size_override("bold_font_size", 13)
	log_view.add_theme_font_override("bold_font", UI.bold())
	log_view.add_theme_color_override("default_color", Color("e8e2f4"))
	gv.add_child(log_view)
	return v


## Bug reports players sent (scripts/server/bug_page.gd); the tab shows how many are unread.
func _bugs_page() -> Control:
	var bp = BugPage.new()
	bp.setup(dir, base.path_join("bug_reports.jsonl"))
	bp.count_changed.connect(func(unread: int, total: int):
		if tabs.has("Bugs"):
			tabs["Bugs"].text = "Bug reports (%d)" % total if unread == 0 else "Bug reports (%d new)" % unread)
	return bp


func _settings() -> Control:
	var sc := ScrollContainer.new()
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	var c := _card()
	c.size_flags_horizontal = SIZE_EXPAND_FILL
	sc.add_child(c)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	c.add_child(v)

	v.add_child(_caption("RUNNING"))
	var auto := CheckButton.new()
	auto.text = "Start with %s (minimized to the tray)" % ("Windows" if OS.get_name() == "Windows" else "login")
	auto.disabled = not OSTools.autostart_supported()
	auto.button_pressed = OSTools.autostart_enabled()
	auto.toggled.connect(func(on):
		var err := OSTools.set_autostart(on)
		show_toast(err if err != "" else ("Starts with %s now." % ("Windows" if OS.get_name() == "Windows" else "your login") if on else "Won't start by itself anymore.")))
	v.add_child(_themed_check(auto))
	settings_ctl["start_minimized"] = _check(v, "Start minimized to the tray", "start_minimized")
	settings_ctl["close_to_tray"] = _check(v, "Closing the window keeps the server running in the tray", "close_to_tray")

	v.add_child(_caption("UPDATES"))
	settings_ctl["auto_update"] = _check(v, "Install new versions from GitHub when the server starts", "auto_update")
	settings_ctl["repo"] = _text_row(v, "GitHub repo", "repo", "owner/name")
	settings_ctl["content_url"] = _text_row(v, "Public download URL (optional)", "content_url", "https://your.domain/content.pck  (e.g. behind Nginx Proxy Manager)")
	settings_ctl["public_name"] = _text_row(v, "Public name friends use (optional)", "public_name", "e.g. smuckodome.yourdomain.com  (shown on the dashboard and checked)")

	v.add_child(_caption("PORTS AND LIMITS"))
	var g := GridContainer.new()
	g.columns = 4
	g.add_theme_constant_override("h_separation", 14)
	g.add_theme_constant_override("v_separation", 10)
	v.add_child(g)
	for spec in [["Server list (UDP)", "port", 1024, 65535], ["Downloads (TCP)", "http_port", 1024, 65535],
			["First server port (UDP)", "lobby_lo", 1024, 65535], ["Last server port (UDP)", "lobby_hi", 1024, 65535],
			["Max servers", "max_rooms", 1, 100], ["Close empty servers after (min)", "idle_min", 1, 240]]:
		var l := Label.new()
		l.text = spec[0]
		l.add_theme_font_size_override("font_size", 15)
		g.add_child(l)
		var sb := SpinBox.new()
		sb.min_value = spec[2]
		sb.max_value = spec[3]
		sb.value = _opt(spec[1])
		sb.custom_minimum_size = Vector2(130, 0)
		g.add_child(sb)
		settings_ctl[spec[1]] = sb

	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 10)
	v.add_child(h)
	var save := Button.new()
	save.text = "Save and restart"
	UI.paint(save, UI.GREEN, Color.WHITE, 17)
	save.pressed.connect(_save_settings)
	h.add_child(save)
	var fw := Button.new()
	fw.text = "Open ports in Windows Firewall"
	UI.paint(fw, UI.ORANGE, Color.WHITE, 15)
	fw.pressed.connect(func():
		var err := OSTools.open_firewall(int(_opt("port")), int(_opt("lobby_hi")), int(_opt("http_port")))
		show_toast(err if err != "" else "Windows will ask for permission; say Yes. Remember the router port forwards too."))
	h.add_child(fw)
	var of := Button.new()
	of.text = "Open server folder"
	of.pressed.connect(func(): OS.shell_open(base))
	h.add_child(of)
	var note := _small(v, "Router: forward UDP %d-%d and TCP %d to this PC. Friends type your address (e.g. a DNS name) into the game." \
		% [int(_opt("port")), int(_opt("lobby_hi")), int(_opt("http_port"))], 13)
	note.add_theme_color_override("font_color", UI.MUTED)
	return sc


func _save_settings() -> void:
	for k in settings_ctl:
		var c = settings_ctl[k]
		if c is SpinBox:
			cfg.set_value("server", k, int(c.value))
		elif c is CheckButton:
			cfg.set_value("server", k, c.button_pressed)
		elif c is LineEdit:
			cfg.set_value("server", k, c.text.strip_edges())
	if int(_opt("lobby_hi")) < int(_opt("lobby_lo")):
		show_toast("The last server port must be after the first one.")
		return
	cfg.save(cfg_path)
	restart_app()


# ------------------------------------------------------------------ refresh

func _process(dt: float) -> void:
	_ip_t -= dt
	if _ip_t <= 0.0 and _ip_req == null:
		_ip_t = 1800.0
		_ip_try = 0
		_fetch_public_ip()
	_tick -= dt
	if _tick <= 0.0:
		_tick = 1.0
		_dirty = true
	if _dirty:
		_dirty = false
		_refresh()


func _refresh() -> void:
	var running: bool = dir != null and start_error == ""
	var n: int = dir.player_count() if running else 0
	var rooms: Dictionary = dir.rooms if running else {}
	status_l.text = "RUNNING" if running else "NOT RUNNING"
	status_pill.add_theme_stylebox_override("panel", _pad(UI.box(UI.GREEN if running else UI.RED, 10, 3, 0), 12, 4))
	status_l.add_theme_color_override("font_color", Color.WHITE)
	stat_players.text = str(n)
	stat_lobbies.text = "%d / %d" % [rooms.size(), dir.max_rooms if dir else 0]
	stat_version.text = _vtext(Boot.content_version())
	if dir:
		stat_update.text = dir.update_status if dir.update_status != "" else ("auto-update on" if dir.update_repo != "" else "auto-update off")
	var lan: Array = OSTools.lan_addresses()
	stat_addr.text = "LAN  %s" % (lan[0] if not lan.is_empty() else "?")
	var pub := "Internet  " + (public_ip if public_ip != "" else "checking...")
	var pname := str(_opt("public_name")).strip_edges()
	if pname != "":
		pub += "\n%s %s" % [pname, _name_check(pname)]
	stat_public.text = pub
	if dir:
		var up := int(Time.get_unix_time_from_system() - dir.started_at)
		stat_uptime.text = "up %s  ·  %d update download%s served" % [_dur(up), dir.downloads, "" if dir.downloads == 1 else "s"]
	if tray:
		tray.tooltip = "SmuckoDome Server: %d player%s, %d server%s" % [n, "" if n == 1 else "s", rooms.size(), "" if rooms.size() == 1 else "s"]
	# lobby rows (rebuilt only when something visible changed)
	var sig := ""
	for rp in rooms:
		var r: Dictionary = rooms[rp]
		sig += "%d|%s|%d|%s|%s|%s|%s|%d;" % [rp, r.name, r.players, r.mode, r.get("names", []), r.get("version", ""), r.ready, int((dir._clock - r.started) / 60.0)]
	if sig != _rooms_sig or rooms_box.get_child_count() == 0:
		_rooms_sig = sig
		_rebuild_rooms(rooms)
	# filter list
	var want: Array = ["All", "manager"]
	for rp in rooms:
		want.append(str(rooms[rp].name))
	var have: Array = []
	for i in log_filter.item_count:
		have.append(log_filter.get_item_text(i))
	if want != have:
		var keep := log_filter.get_item_text(log_filter.selected) if log_filter.selected >= 0 else "All"
		log_filter.clear()
		for w in want:
			log_filter.add_item(w)
		var idx := want.find(keep)
		log_filter.select(idx if idx >= 0 else 0)


## The internet-facing address, from a "what's my IP" service (tries a few in turn).
func _fetch_public_ip() -> void:
	if _ip_try >= IP_SERVICES.size():
		_ip_req = null
		return
	_ip_req = HTTPRequest.new()
	_ip_req.timeout = 10.0
	add_child(_ip_req)
	_ip_req.request_completed.connect(func(result, code, _h, body):
		_ip_req.queue_free()
		_ip_req = null
		var ip: String = (body as PackedByteArray).get_string_from_utf8().strip_edges()
		if result == HTTPRequest.RESULT_SUCCESS and code == 200 and ip.is_valid_ip_address():
			if ip != public_ip:
				Net.log_line("Public IP: " + ip)
			public_ip = ip
			_resolved.clear()
			_dirty = true
		else:
			_ip_try += 1
			_fetch_public_ip())
	if _ip_req.request(IP_SERVICES[_ip_try], PackedStringArray(["User-Agent: SmuckoDome-server"])) != OK:
		_ip_req.queue_free()
		_ip_req = null


var _resolved := {}


## Does the public name point at this connection? (cached; a DNS lookup can take a moment)
func _name_check(pname: String) -> String:
	if public_ip == "":
		return ""
	if not _resolved.has(pname):
		_resolved[pname] = Net.resolve(pname)
	var got: String = _resolved[pname]
	if got == "":
		return "(doesn't resolve yet)"
	if got == public_ip:
		return "(points here)"
	return "(points to %s, not here!)" % got


func _rebuild_rooms(rooms: Dictionary) -> void:
	for c in rooms_box.get_children():
		c.queue_free()
	if rooms.is_empty():
		var l := Label.new()
		l.text = "No servers right now.\nThey appear here when friends start them from the game."
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		l.add_theme_color_override("font_color", UI.MUTED)
		l.custom_minimum_size = Vector2(0, 140)
		l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		rooms_box.add_child(l)
		return
	var ports := rooms.keys()
	ports.sort()
	for rp in ports:
		var r: Dictionary = rooms[rp]
		var p := PanelContainer.new()
		p.add_theme_stylebox_override("panel", _pad(UI.box(UI.PAPER, 14, 3, 4), 14, 10))
		rooms_box.add_child(p)
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 12)
		p.add_child(h)
		var v := VBoxContainer.new()
		v.add_theme_constant_override("separation", 1)
		v.size_flags_horizontal = SIZE_EXPAND_FILL
		h.add_child(v)
		var top := HBoxContainer.new()
		top.add_theme_constant_override("separation", 8)
		v.add_child(top)
		var n := _big_label(str(r.name), 19, UI.INK, 0)
		n.size_flags_horizontal = SIZE_EXPAND_FILL
		n.clip_text = true
		n.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		top.add_child(n)
		if r.locked:
			top.add_child(_tag("PASSWORD", UI.YELLOW))
		if r.pid < 0:
			top.add_child(_tag("FROM BEFORE RESTART", Color("d9d2e9")))
		if not r.ready:
			top.add_child(_tag("STARTING", UI.BLUE))
		var mode := str(r.mode).capitalize()
		var doing := "hanging out in the yard" if mode in ["", "Lobby", "The Yard"] else "playing " + mode
		var mins := int((dir._clock - r.started) / 60.0)
		_small(v, "%d/%d players  ·  %s  ·  port %d  ·  %s  ·  up %s" % [r.players, r.max, doing, rp,
			_vtext(str(r.get("version", ""))), _dur(mins * 60)], 13)
		var names: Array = r.get("names", [])
		if not names.is_empty():
			var nl := _small(v, ", ".join(PackedStringArray(names)), 13)
			nl.add_theme_color_override("font_color", UI.INK)
		var close := Button.new()
		close.text = "Close"
		close.size_flags_vertical = SIZE_SHRINK_CENTER
		UI.paint(close, UI.RED, Color.WHITE, 14)
		close.pressed.connect(func():
			if int(r.players) > 0:
				_ask("Close server '%s'? %d player%s will be kicked." % [r.name, r.players, "" if r.players == 1 else "s"], "Close server",
					func(): dir.close_room(rp))
			else:
				dir.close_room(rp))
		h.add_child(close)


func _load_logs() -> void:
	if log_view == null or dir == null:
		return
	log_view.clear()
	var lines: Array = dir.logs.slice(maxi(0, dir.logs.size() - 800))
	for e in lines:
		if _filter == "" or e[1] == _filter:
			_append(e[0], e[1], e[2])


func _on_log(source: String, line: String) -> void:
	if _filter == "" or source == _filter:
		_append(Time.get_time_string_from_system(), source, line)
	if log_view.get_paragraph_count() > 2000:
		_load_logs()


func _append(t: String, source: String, line: String) -> void:
	if not _src_color.has(source):
		_src_color[source] = UI.YELLOW if source == "manager" else SRC_COLORS[_src_color.size() % SRC_COLORS.size()]
	var c: Color = _src_color[source]
	var hot := line.to_lower()
	var lc := "e8e2f4"
	if "error" in hot or "couldn't" in hot or "failed" in hot or "can't" in hot:
		lc = "ff8fa3"
	elif "joined" in hot or "installed" in hot or "is up" in hot:
		lc = "b5e48c"
	log_view.append_text("[color=#7a6f8f]%s[/color]  [b][color=#%s]%s[/color][/b]  [color=#%s]%s[/color]\n" % [t, c.to_html(false), _esc(source), lc, _esc(line)])


static func _vtext(v: String) -> String:
	if v == "":
		return "version ?"
	return ("v" + v) if v[0].is_valid_int() else v


static func _esc(s: String) -> String:
	return s.replace("[", "[lb]")


# ------------------------------------------------------------------ small helpers

func _show_page(name: String) -> void:
	for k in pages:
		pages[k].visible = k == name
		UI.paint(tabs[k], UI.YELLOW if k == name else Color("3d335a"), UI.INK if k == name else UI.CREAM, 15)


func show_toast(msg: String, secs := 6.0) -> void:
	toast.text = msg
	toast.get_parent().visible = msg != ""
	if secs > 0.0:
		var my := msg
		get_tree().create_timer(secs).timeout.connect(func():
			if toast.text == my:
				toast.get_parent().visible = false)


func _ask(text: String, ok: String, action: Callable) -> void:
	confirm.dialog_text = text
	confirm.ok_button_text = ok
	_confirm_action = action
	_show_window()
	confirm.popup_centered()


func _dur(secs: int) -> String:
	if secs < 60:
		return "%ds" % secs
	if secs < 3600:
		return "%dm" % (secs / 60)
	if secs < 86400:
		return "%dh %dm" % [secs / 3600, (secs % 3600) / 60]
	return "%dd %dh" % [secs / 86400, (secs % 86400) / 3600]


func _pad(s: StyleBoxFlat, h: float, v: float) -> StyleBoxFlat:
	s.content_margin_left = h
	s.content_margin_right = h
	s.content_margin_top = v
	s.content_margin_bottom = v
	return s


func _card() -> PanelContainer:
	var c := PanelContainer.new()
	c.add_theme_stylebox_override("panel", _pad(UI.box(UI.CREAM, 18, 3, 6), 16, 14))
	return c


func _stat_card(parent: Control, title: String) -> Array:
	var c := _card()
	c.size_flags_horizontal = SIZE_EXPAND_FILL
	parent.add_child(c)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 2)
	c.add_child(v)
	v.add_child(_caption(title))
	var big := _big_label("-", 30, UI.INK, 0)
	big.clip_text = true
	big.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	v.add_child(big)
	return [big, v]


func _big_label(text: String, size: int, color: Color, outline := 0) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	if outline > 0:
		l.add_theme_constant_override("outline_size", outline)
		l.add_theme_color_override("font_outline_color", UI.INK)
	return l


func _caption(text: String) -> Label:
	var l := _big_label(text, 13, UI.MUTED)
	return l


func _small(parent: Control, text: String, size := 13) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", UI.MUTED)
	l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	parent.add_child(l)
	return l


func _tag(text: String, bg: Color) -> PanelContainer:
	var tag := PanelContainer.new()
	tag.add_theme_stylebox_override("panel", _pad(UI.box(bg, 8, 2, 0), 7, 1))
	tag.size_flags_vertical = SIZE_SHRINK_CENTER
	var tl := _big_label(text, 11, UI.INK)
	tag.add_child(tl)
	return tag


func _themed_check(c: CheckButton) -> CheckButton:
	c.add_theme_font_size_override("font_size", 16)
	c.add_theme_color_override("font_color", UI.INK)
	c.add_theme_color_override("font_hover_color", UI.INK)
	c.add_theme_color_override("font_pressed_color", UI.INK)
	c.add_theme_color_override("font_hover_pressed_color", UI.INK)
	c.add_theme_color_override("font_focus_color", UI.INK)
	for s in ["normal", "hover", "pressed", "hover_pressed", "focus", "disabled"]:
		c.add_theme_stylebox_override(s, StyleBoxEmpty.new())
	return c


func _check(parent: Control, text: String, key: String) -> CheckButton:
	var c := CheckButton.new()
	c.text = text
	c.button_pressed = _opt(key)
	parent.add_child(_themed_check(c))
	return c


func _text_row(parent: Control, label: String, key: String, placeholder: String) -> LineEdit:
	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 12)
	parent.add_child(h)
	var l := Label.new()
	l.text = label
	l.custom_minimum_size = Vector2(250, 0)
	l.add_theme_font_size_override("font_size", 15)
	h.add_child(l)
	var e := LineEdit.new()
	e.text = str(_opt(key))
	e.placeholder_text = placeholder
	e.size_flags_horizontal = SIZE_EXPAND_FILL
	h.add_child(e)
	return e
