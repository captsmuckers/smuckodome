extends Control
## Main menu: your name, the address, its servers. Join one or make your own.
## If the server runs newer mini-games, the game downloads them and restarts by itself.
## Looks: a live backyard behind (backdrop.gd), cartoon cards on top (theme.gd).

const CFG := "user://settings.cfg"
const BrowserScript = preload("res://scripts/browser.gd")
const BackdropScript = preload("res://scripts/ui/backdrop.gd")
const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")
const Looks = preload("res://scripts/looks.gd")
const SettingsScript = preload("res://scripts/ui/settings.gd")
const WatchMenu = preload("res://scripts/ui/watch_menu.gd")
const Models = preload("res://scripts/models.gd")
const REFRESH := 5.0

var name_e: LineEdit
var addr_e: LineEdit
var pass_e: LineEdit
var room_e: LineEdit
var list_box: VBoxContainer
var lobby_head: Label
var status_l: Label
var status_pill: PanelContainer
var bar: ProgressBar
var create_b: Button
var browser
var backdrop: Node3D
var rooms: Array = []
var _refresh_t := 0.0
var _updating := false
var _test := ""   # --menu-test=ADDR: headless check that drives the menu from code
var _logo: Control
var _sticker: Control
var _t := 0.0
var look := ""
var _look_l: Label
var _preview_world: Node3D
var _preview_char: Node3D
var _refresh_b: Button


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	theme = UI.make()
	backdrop = BackdropScript.new()
	get_parent().add_child.call_deferred(backdrop)
	tree_exiting.connect(func():
		if is_instance_valid(backdrop):
			backdrop.queue_free())
	# Soft vignette so the cards pop off the busy background.
	var shade := ColorRect.new()
	shade.color = Color(UI.INK, 0.18)
	shade.mouse_filter = MOUSE_FILTER_IGNORE
	shade.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	add_child(shade)

	var m := MarginContainer.new()
	m.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	for side in ["left", "right", "top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 40)
	add_child(m)
	var cols := HBoxContainer.new()
	cols.add_theme_constant_override("separation", 32)
	m.add_child(cols)

	# ---- left: logo, sticker, controls
	var left := VBoxContainer.new()
	left.size_flags_horizontal = SIZE_EXPAND_FILL
	cols.add_child(left)
	_logo = Control.new()
	_logo.custom_minimum_size = Vector2(540, 280)
	left.add_child(_logo)
	_make_logo(_logo)
	var spacer := Control.new()
	spacer.size_flags_vertical = SIZE_EXPAND_FILL
	left.add_child(spacer)
	left.add_child(_changes_card())   # (2026-11-29, the owner: the release notes here instead of the controls)

	# ---- right: the play card
	var card := PanelContainer.new()
	card.custom_minimum_size = Vector2(600, 0)
	var cs := UI.box(UI.CREAM, 22, 4, 8)
	cs.content_margin_left = 24
	cs.content_margin_right = 24
	cs.content_margin_top = 20
	cs.content_margin_bottom = 20
	card.add_theme_stylebox_override("panel", cs)
	cols.add_child(card)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	card.add_child(v)

	var r1 := HBoxContainer.new()
	r1.add_theme_constant_override("separation", 10)
	v.add_child(r1)
	name_e = _field(r1, "YOUR NAME", 150)
	addr_e = _field(r1, "ADDRESS", 0)
	addr_e.get_parent().size_flags_horizontal = SIZE_EXPAND_FILL
	var refresh := Button.new()
	refresh.text = "Refresh"
	refresh.tooltip_text = "Refresh the server list (also happens every few seconds)"
	refresh.size_flags_vertical = SIZE_SHRINK_END
	UI.paint(refresh, UI.BLUE, Color.WHITE, 16)
	refresh.pressed.connect(_refresh)
	r1.add_child(refresh)
	_refresh_b = refresh

	var lh := HBoxContainer.new()
	v.add_child(lh)
	lobby_head = _caption("SERVERS", 15)
	lobby_head.size_flags_horizontal = SIZE_EXPAND_FILL
	lh.add_child(lobby_head)
	var auto := _caption("updates by itself", 12)
	auto.add_theme_color_override("font_color", Color(UI.MUTED, 0.8))
	lh.add_child(auto)
	var spec_cb := CheckBox.new()   # JOIN / Direct Connect as a spectator (no body, not counted)
	spec_cb.text = "Watch only"
	spec_cb.tooltip_text = "JOIN and Direct Connect as a spectator: no character, just watch"
	spec_cb.flat = true
	spec_cb.add_theme_font_size_override("font_size", 13)
	spec_cb.add_theme_color_override("font_color", UI.MUTED)
	Net.spectating = false
	spec_cb.toggled.connect(func(on): Net.spectating = on)
	lh.add_child(spec_cb)
	var well := PanelContainer.new()
	var ws := UI.box(Color(UI.INK, 0.06), 14, 0, 0)
	ws.content_margin_left = 8
	ws.content_margin_right = 8
	ws.content_margin_top = 8
	ws.content_margin_bottom = 8
	well.add_theme_stylebox_override("panel", ws)
	well.size_flags_vertical = SIZE_EXPAND_FILL
	v.add_child(well)
	var sc := ScrollContainer.new()
	sc.custom_minimum_size = Vector2(0, 170)
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	well.add_child(sc)
	list_box = VBoxContainer.new()
	list_box.size_flags_horizontal = SIZE_EXPAND_FILL
	list_box.add_theme_constant_override("separation", 10)
	sc.add_child(list_box)
	_empty_state("Servers show up here.")

	v.add_child(_caption("START A SERVER", 15))
	var mk := HBoxContainer.new()
	mk.add_theme_constant_override("separation", 10)
	v.add_child(mk)
	room_e = _field(mk, "", 0, "Server name")
	room_e.get_parent().size_flags_horizontal = SIZE_EXPAND_FILL
	pass_e = _field(mk, "", 130, "Password")
	pass_e.tooltip_text = "Optional. Friends need it to join."
	pass_e.secret = true
	create_b = Button.new()
	create_b.text = "CREATE"
	create_b.custom_minimum_size = Vector2(120, 0)
	create_b.size_flags_vertical = SIZE_SHRINK_END
	UI.paint(create_b, UI.ORANGE, Color.WHITE, 19)
	create_b.pressed.connect(_create)
	mk.add_child(create_b)

	status_pill = PanelContainer.new()
	var ps := UI.box(UI.YELLOW, 12, 3, 0)
	ps.content_margin_left = 12
	ps.content_margin_right = 12
	ps.content_margin_top = 6
	ps.content_margin_bottom = 6
	status_pill.add_theme_stylebox_override("panel", ps)
	status_pill.visible = false
	v.add_child(status_pill)
	status_l = Label.new()
	status_l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	status_l.add_theme_font_override("font", UI.bold())
	status_l.add_theme_font_size_override("font_size", 15)
	status_pill.add_child(status_l)
	bar = ProgressBar.new()
	bar.visible = false
	bar.custom_minimum_size = Vector2(0, 22)
	v.add_child(bar)

	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 8)
	v.add_child(h)
	for spec in [["Direct Connect", "Join a server at Address:Port directly (no server list)", _direct],
			["Host Here", "Run a game on this computer; friends Direct Connect to you", _host],
			["Watch Bots", "Bots play a match on this computer while you watch (pick the game and how many)", func(): WatchMenu.open(self)]]:
		var b := Button.new()
		b.text = spec[0]
		b.tooltip_text = spec[1]
		b.flat = true
		b.add_theme_color_override("font_color", UI.MUTED)
		b.add_theme_color_override("font_hover_color", UI.INK)
		b.add_theme_font_size_override("font_size", 15)
		b.pressed.connect(spec[2])
		h.add_child(b)
	var sp2 := Control.new()
	sp2.size_flags_horizontal = SIZE_EXPAND_FILL
	h.add_child(sp2)
	var set_b := Button.new()
	set_b.text = "Settings"
	UI.paint(set_b, UI.PAPER, UI.INK, 15)
	set_b.pressed.connect(func(): SettingsScript.open(self))
	h.add_child(set_b)
	var quit := Button.new()
	quit.text = "Quit"
	UI.paint(quit, UI.PAPER, UI.INK, 15)
	quit.pressed.connect(func(): get_tree().quit())
	h.add_child(quit)


	var ver := Label.new()
	ver.text = "content %s" % Boot.content_version()
	ver.add_theme_color_override("font_color", Color(1, 1, 1, 0.55))
	ver.add_theme_font_size_override("font_size", 11)
	ver.set_anchors_and_offsets_preset(PRESET_BOTTOM_LEFT)
	ver.position = Vector2(14, -22)
	ver.grow_vertical = GROW_DIRECTION_BEGIN
	add_child(ver)

	var cfg := ConfigFile.new()
	cfg.load(CFG)
	var rng := RandomNumberGenerator.new()
	rng.seed = Time.get_ticks_usec() ^ int(Time.get_unix_time_from_system() * 1000.0)
	name_e.text = cfg.get_value("net", "name", "Player%d" % rng.randi_range(10, 99))
	if Net.local_name != "Player":
		name_e.text = Net.local_name   # --name=X
	addr_e.text = cfg.get_value("net", "address", "")
	_set_look(str(cfg.get_value("net", "look", "")))
	var saved_port := int(cfg.get_value("net", "port", Net.DEFAULT_PORT))
	if saved_port != Net.DEFAULT_PORT and addr_e.text != "" and not addr_e.text.contains(":"):
		addr_e.text += ":%d" % saved_port
	addr_e.placeholder_text = "server address"
	addr_e.text_submitted.connect(func(_s): _refresh())
	name_e.text_changed.connect(func(_t):
		if look == "":
			_set_look(""))

	browser = BrowserScript.new()
	add_child(browser)
	browser.rooms_listed.connect(_on_rooms)
	browser.created.connect(_on_created)
	browser.error.connect(_on_error)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--menu-test="):
			_test = a.substr(12)
			addr_e.text = _test
	_wire_sounds(self)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--open-settings="):   # screenshots
			var st = SettingsScript.open(self)
			st._show.call_deferred(a.substr(16))
	if OS.get_cmdline_user_args().has("--open-watch"):   # screenshots
		WatchMenu.open.call_deferred(self)
	Audio.music("menu")
	if OS.get_cmdline_user_args().has("--menu-preview"):
		# Design check: sample lobbies, no network.
		addr_e.text = "smuckodome.example.com"
		_on_rooms([
			{"name": "Taco Night", "port": 9961, "players": 5, "max": 12, "mode": "MOVING DAY", "locked": false, "version": ""},
			{"name": "Smucko's server", "port": 9962, "players": 2, "max": 12, "mode": "THE YARD", "locked": true, "version": ""},
			{"name": "Full house", "port": 9963, "players": 12, "max": 12, "mode": "TUG OF WAR", "locked": false, "version": ""},
		])
		set_status("Server 'Taco Night' is ready. Joining...")
		_updating = true
	elif addr_e.text != "":
		_refresh()
	else:
		set_status("Type the address your friend gave you, then Refresh.")
		addr_e.grab_focus()


## Click and hover sounds on every button (lobby cards get rebuilt, so this runs again for new ones).
func _wire_sounds(root: Node) -> void:
	for b in root.find_children("*", "BaseButton", true, false):
		if not b.has_meta("snd"):
			b.set_meta("snd", true)
			b.pressed.connect(func(): Audio.ui("click"))
			b.mouse_entered.connect(func():
				if not b.disabled:
					Audio.ui("hover", 0.5))


## LOOK: a spinning 3D preview of your character with < > to pick ("Surprise me" = from your name).
func _look_picker() -> Control:
	var h := HBoxContainer.new()
	h.alignment = BoxContainer.ALIGNMENT_BEGIN
	h.add_theme_constant_override("separation", 10)
	var prev := Button.new()
	prev.text = "<"
	prev.custom_minimum_size = Vector2(46, 46)
	prev.size_flags_vertical = SIZE_SHRINK_CENTER
	UI.paint(prev, UI.YELLOW, UI.INK, 22)
	prev.pressed.connect(func(): _step_look(-1))
	h.add_child(prev)
	var col := VBoxContainer.new()
	col.add_theme_constant_override("separation", 0)
	h.add_child(col)
	var svc := SubViewportContainer.new()
	svc.custom_minimum_size = Vector2(150, 165)
	svc.stretch = true
	col.add_child(svc)
	var sv := SubViewport.new()
	sv.transparent_bg = true
	sv.own_world_3d = true
	sv.msaa_3d = Viewport.MSAA_4X
	svc.add_child(sv)
	_preview_world = Node3D.new()
	sv.add_child(_preview_world)
	var cam := Camera3D.new()
	cam.fov = 30
	cam.position = Vector3(0, 1.1, 4.6)
	_preview_world.add_child(cam)
	cam.look_at(Vector3(0, 0.85, 0))
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-40, 30, 0)
	sun.light_energy = 1.3
	_preview_world.add_child(sun)
	var env := WorldEnvironment.new()
	env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_CLEAR_COLOR
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.environment.ambient_light_color = Color(0.8, 0.8, 0.9)
	env.environment.ambient_light_energy = 0.8
	_preview_world.add_child(env)
	var tag := PanelContainer.new()
	var ts := UI.box(UI.CREAM, 12, 3, 4)
	ts.content_margin_left = 12
	ts.content_margin_right = 12
	ts.content_margin_top = 4
	ts.content_margin_bottom = 4
	tag.add_theme_stylebox_override("panel", ts)
	tag.size_flags_horizontal = SIZE_SHRINK_CENTER
	col.add_child(tag)
	_look_l = Label.new()
	_look_l.add_theme_font_override("font", UI.bold())
	_look_l.add_theme_font_size_override("font_size", 18)
	_look_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	tag.add_child(_look_l)
	var nxt := Button.new()
	nxt.text = ">"
	nxt.custom_minimum_size = Vector2(46, 46)
	nxt.size_flags_vertical = SIZE_SHRINK_CENTER
	UI.paint(nxt, UI.YELLOW, UI.INK, 22)
	nxt.pressed.connect(func(): _step_look(1))
	h.add_child(nxt)
	return h


func _step_look(d: int) -> void:
	# order: Surprise me, then every look
	var i := Looks.index_of(look) + 1   # 0 = surprise
	i = posmod(i + d, Looks.LIST.size() + 1)
	_set_look("" if i == 0 else Looks.LIST[i - 1][0])
	_save()


func _set_look(l: String) -> void:
	look = l if Looks.valid(l) else ""
	Net.local_look = look
	if _look_l == null:
		return
	var shown := Looks.resolve(look, name_e.text if name_e else "Player")
	_look_l.text = Looks.nice(look) if look != "" else "Surprise me (%s)" % Looks.nice(shown)
	if _preview_char != null:
		_preview_char.queue_free()
	_preview_char = Models.place(_preview_world, "characters/" + shown, Vector3.ZERO, Vector3(0, 1.7, 0), 0.0)
	if _preview_char != null:
		var aps := _preview_char.find_children("*", "AnimationPlayer", true, false)
		if not aps.is_empty():
			var ap: AnimationPlayer = aps[0]
			for n in ["emote-yes", "idle"]:
				if ap.has_animation(n):
					ap.get_animation("idle").loop_mode = Animation.LOOP_LINEAR if ap.has_animation("idle") else Animation.LOOP_NONE
			if ap.has_animation("emote-yes"):
				ap.play("emote-yes")
				ap.queue("idle")
			elif ap.has_animation("idle"):
				ap.play("idle")


func _make_logo(holder: Control) -> void:
	var words := Control.new()
	words.position = Vector2(10, 20)
	words.rotation_degrees = -5.0
	holder.add_child(words)
	for i in 2:
		var l := Label.new()
		l.text = ["SMUCKO", "DOME"][i]
		l.add_theme_font_override("font", UI.bold())
		l.add_theme_font_size_override("font_size", 112)
		l.add_theme_color_override("font_color", UI.YELLOW if i == 0 else Color.WHITE)
		l.add_theme_color_override("font_outline_color", UI.INK)
		l.add_theme_constant_override("outline_size", 26)
		l.add_theme_color_override("font_shadow_color", UI.INK)
		l.add_theme_constant_override("shadow_offset_x", 0)
		l.add_theme_constant_override("shadow_offset_y", 10)
		l.add_theme_constant_override("shadow_outline_size", 26)
		l.position = Vector2(i * 66, i * 106)
		words.add_child(l)
	_sticker = PanelContainer.new()
	var ss := UI.box(UI.RED, 12, 4, 5)
	ss.content_margin_left = 16
	ss.content_margin_right = 16
	ss.content_margin_top = 6
	ss.content_margin_bottom = 8
	_sticker.add_theme_stylebox_override("panel", ss)
	var tl := Label.new()
	tl.text = "Smuck Happens."
	tl.add_theme_font_override("font", UI.bold())
	tl.add_theme_font_size_override("font_size", 30)
	tl.add_theme_color_override("font_color", Color.WHITE)
	_sticker.add_child(tl)
	_sticker.position = Vector2(290, 226)
	_sticker.rotation_degrees = 4.0
	holder.add_child(_sticker)
	_sticker.pivot_offset = Vector2(130, 28)


## WHAT'S NEW: the GitHub release notes of the version this game runs (2026-11-29, the owner: "just reference
## the change notes in the github release"). Fetched from the public GitHub API (releases/tags/v<content
## version>; source runs: the latest release), cached in user:// so it still shows offline. Controls live in
## Settings > Controls and on each game's how-to-play card.
const RELEASES_REPO := "captsmuckers/smuckodome"
const NOTES_CACHE := "user://release_notes.json"
var _notes_list: VBoxContainer = null
var _notes_head: Label = null


func _changes_card() -> Control:
	var p := PanelContainer.new()
	var s := UI.box(Color(UI.INK, 0.82), 16, 0, 0)
	s.content_margin_left = 16
	s.content_margin_right = 16
	s.content_margin_top = 12
	s.content_margin_bottom = 12
	p.add_theme_stylebox_override("panel", s)
	p.size_flags_horizontal = SIZE_SHRINK_BEGIN
	p.custom_minimum_size = Vector2(540, 0)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 4)
	p.add_child(v)
	_notes_head = Label.new()
	_notes_head.add_theme_font_override("font", UI.bold())
	_notes_head.add_theme_font_size_override("font_size", 16)
	_notes_head.add_theme_color_override("font_color", UI.YELLOW)
	v.add_child(_notes_head)
	var sc := ScrollContainer.new()
	sc.custom_minimum_size = Vector2(0, 150)
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	v.add_child(sc)
	_notes_list = VBoxContainer.new()
	_notes_list.size_flags_horizontal = SIZE_EXPAND_FILL
	_notes_list.add_theme_constant_override("separation", 3)
	sc.add_child(_notes_list)
	var ver := Boot.content_version()
	var tag := ("v" + ver) if ver != "dev" else ""
	var cached := _notes_cached(tag)
	_show_notes(str(cached.get("tag", tag)), str(cached.get("body", "")) if not cached.is_empty() else "")
	var req := HTTPRequest.new()
	req.timeout = 15.0
	req.use_threads = true   # (polled on its own thread: a slow first frame or a busy menu doesn't stall the TLS handshake)
	p.add_child(req)
	req.request_completed.connect(func(result: int, code: int, _h: PackedStringArray, body: PackedByteArray):
		req.queue_free()
		if result != HTTPRequest.RESULT_SUCCESS or code != 200:
			if cached.is_empty():
				_show_notes(tag, "")
			return
		var d = JSON.parse_string(body.get_string_from_utf8())
		if d is Dictionary and d.has("body"):
			var got := {"tag": str(d.get("tag_name", tag)), "body": str(d.body)}
			_save_notes(got)
			_show_notes(got.tag, got.body))
	var url := "https://api.github.com/repos/%s/releases/%s" % [RELEASES_REPO, ("tags/" + tag) if tag != "" else "latest"]
	req.request.call_deferred(url, PackedStringArray(["User-Agent: SmuckoDome", "Accept: application/vnd.github+json"]))
	return p


func _show_notes(tag: String, body: String) -> void:
	if _notes_list == null:
		return
	_notes_head.text = "WHAT'S NEW" + (("  ·  " + tag) if tag != "" else "")
	for c in _notes_list.get_children():
		c.queue_free()
	var lines: Array = []
	for raw in body.split("\n"):
		var line := str(raw).strip_edges()
		if line == "" or line.begins_with("Content version") or line.begins_with("**Players:**") or line.begins_with("**Server:**"):
			continue   # (the old releases' boilerplate)
		lines.append(line)
	if lines.is_empty():
		lines = ["Release notes show here once the game can reach GitHub."]
	for line in lines:
		var sub: bool = line.begins_with("- ") or line.begins_with("* ")
		var l := Label.new()
		l.text = ("•  " + line.substr(2)) if sub else line.replace("**", "")
		l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		l.size_flags_horizontal = SIZE_EXPAND_FILL
		l.add_theme_font_size_override("font_size", 13)
		l.add_theme_color_override("font_color", UI.CREAM if sub else UI.YELLOW)
		if not sub:
			l.add_theme_font_override("font", UI.bold())
		_notes_list.add_child(l)


func _notes_cached(tag: String) -> Dictionary:
	if not FileAccess.file_exists(NOTES_CACHE):
		return {}
	var d = JSON.parse_string(FileAccess.get_file_as_string(NOTES_CACHE))
	if not d is Dictionary or (tag != "" and str(d.get("tag", "")) != tag):
		return {}
	return d


func _save_notes(d: Dictionary) -> void:
	var f := FileAccess.open(NOTES_CACHE, FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(d))


func _caption(text: String, size := 13) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", UI.MUTED)
	return l


func _field(parent: Control, label_text: String, w: float, placeholder := "") -> LineEdit:
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 3)
	parent.add_child(box)
	if label_text != "":
		box.add_child(_caption(label_text, 12))
	var e := LineEdit.new()
	e.custom_minimum_size = Vector2(w, 42)
	e.placeholder_text = placeholder
	box.add_child(e)
	return e


func _empty_state(text: String) -> void:
	var l := Label.new()
	l.text = text
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.add_theme_color_override("font_color", Color(UI.MUTED, 0.85))
	l.add_theme_font_size_override("font_size", 16)
	l.custom_minimum_size = Vector2(0, 120)
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	l.size_flags_horizontal = SIZE_EXPAND_FILL
	list_box.add_child(l)


func set_status(s: String) -> void:
	if status_l:
		status_l.text = s
		status_pill.visible = s != ""
	if _test != "" and s != "":
		Net.log_line("[menu] " + s)


func _process(dt: float) -> void:
	_t += dt
	if _preview_char != null:
		_preview_char.rotation.y = sin(_t * 0.7) * 0.6
	if _sticker:
		_sticker.rotation_degrees = 4.0 + sin(_t * 2.2) * 2.0
		_sticker.scale = Vector2.ONE * (1.0 + sin(_t * 4.4) * 0.025)
	if _updating or addr_e.text.strip_edges() == "":
		return
	_refresh_t -= dt
	if _refresh_t <= 0.0 and not browser.busy():
		_refresh(true)


## A controller: the first press with nothing focused lands on the first JOIN (or Refresh); then the D-pad /
## left stick move between buttons and A presses (Controls adds A / B to ui_accept / ui_cancel).
func _input(e: InputEvent) -> void:
	var pad: bool = (e is InputEventJoypadButton and e.pressed) or (e is InputEventJoypadMotion and absf(e.axis_value) > 0.5)
	if pad and is_visible_in_tree() and get_viewport().gui_get_focus_owner() == null:
		_pad_focus(0)
		get_viewport().set_input_as_handled()


func _focused_join() -> int:
	var f := get_viewport().gui_get_focus_owner()
	if f == null or not list_box.is_ancestor_of(f):
		return -1
	for i in list_box.get_child_count():
		if list_box.get_child(i).is_ancestor_of(f):
			return i
	return -1


func _pad_focus(row: int) -> void:
	var joins: Array = []
	for c in list_box.get_children():
		if c.is_queued_for_deletion():
			continue
		for b in c.find_children("*", "Button", true, false):
			if not (b as Button).disabled:
				joins.append(b)
	if not joins.is_empty():
		(joins[clampi(row, 0, joins.size() - 1)] as Control).grab_focus()
	elif _refresh_b != null:
		_refresh_b.grab_focus()


func _save() -> void:
	var cfg := ConfigFile.new()
	cfg.set_value("net", "name", name_e.text)
	cfg.set_value("net", "address", addr_e.text.strip_edges())
	cfg.set_value("net", "look", look)
	if _test == "":
		cfg.save(CFG)


## "host" or "host:port" from the Server box (IPv6 needs [brackets] to carry a port).
func _host_text() -> String:
	var a := addr_e.text.strip_edges()
	if a.begins_with("["):
		return a.substr(1, a.find("]") - 1)
	if a.count(":") == 1:
		return a.get_slice(":", 0)
	return a


func _port_num() -> int:
	var a := addr_e.text.strip_edges()
	var tail := a.substr(a.rfind("]") + 1) if a.begins_with("[") else (a if a.count(":") == 1 else "")
	if tail.contains(":") and tail.get_slice(":", 1).is_valid_int():
		return int(tail.get_slice(":", 1))
	return Net.DEFAULT_PORT


func _main():
	return get_parent()


func _refresh(quiet := false) -> void:
	_refresh_t = REFRESH
	if _updating or browser.busy():
		return
	if addr_e.text.strip_edges() == "":
		set_status("Type the address first.")
		return
	_save()
	if browser.address != _host_text() or browser.port != _port_num():
		if not browser.open(_host_text(), _port_num()):
			return
	if not quiet:
		set_status("Asking %s for servers..." % _host_text())
	browser.list()


func _on_rooms(r: Array) -> void:
	rooms = r
	if _main().needs_update(browser.info):
		if Boot.enabled:
			_updating = true
			bar.visible = true
			set_status("New mini-games on the server (version %s). Downloading..." % browser.info.version)
			_main().update_and_restart(browser, browser.ip, func(f): bar.value = f * 100.0)
			return
		set_status("The server runs content %s, this copy runs %s and can't update itself (running from source?)." % [browser.info.version, Boot.content_version()])
	elif status_l.text.begins_with("Asking") or status_l.text.begins_with("No answer"):
		set_status("" if not r.is_empty() else "No servers yet. Start one!")
	var pad_at := _focused_join()   # (a controller on a JOIN button stays on that row through the refresh)
	for c in list_box.get_children():
		c.queue_free()
	lobby_head.text = "SERVERS" if r.is_empty() else "SERVERS (%d)" % r.size()
	if r.is_empty():
		_empty_state("No servers yet. Start one below!")
	for room in r:
		list_box.add_child(_lobby_card(room))
	_wire_sounds(list_box)
	if pad_at >= 0:
		_pad_focus.call_deferred(pad_at)
	if _test != "":
		Net.log_line("[menu] %d lobbies listed" % r.size())
		if not r.is_empty():
			_join_room(r[0])
		elif not _test_created:
			_test_created = true
			room_e.text = "Menu Test"
			_create()


var _test_created := false


func _lobby_card(room: Dictionary) -> Control:
	var old: bool = str(room.get("version", "")) != "" and str(room.get("version", "")) != Boot.content_version() \
		and Boot.content_version() != "dev" and str(room.version) != "dev"
	var full: bool = room.players >= room.max
	var p := PanelContainer.new()
	var s := UI.box(UI.PAPER, 14, 3, 4)
	s.content_margin_left = 14
	s.content_margin_right = 10
	s.content_margin_top = 8
	s.content_margin_bottom = 8
	p.add_theme_stylebox_override("panel", s)
	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 10)
	p.add_child(h)
	var dot := ColorRect.new()
	dot.custom_minimum_size = Vector2(8, 0)
	dot.color = UI.GREEN if not (old or full) else UI.MUTED
	h.add_child(dot)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 0)
	v.size_flags_horizontal = SIZE_EXPAND_FILL
	h.add_child(v)
	var n := Label.new()
	n.text = str(room.name)
	n.add_theme_font_override("font", UI.bold())
	n.add_theme_font_size_override("font_size", 20)
	n.clip_text = true
	n.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	if room.locked:
		var top := HBoxContainer.new()
		top.add_theme_constant_override("separation", 8)
		v.add_child(top)
		n.size_flags_horizontal = SIZE_EXPAND_FILL
		top.add_child(n)
		var tag := PanelContainer.new()
		var ts := UI.box(UI.YELLOW, 8, 2, 0)
		ts.content_margin_left = 7
		ts.content_margin_right = 7
		ts.content_margin_top = 1
		ts.content_margin_bottom = 1
		tag.add_theme_stylebox_override("panel", ts)
		tag.size_flags_vertical = SIZE_SHRINK_CENTER
		var tl := Label.new()
		tl.text = "PASSWORD"
		tl.add_theme_font_override("font", UI.bold())
		tl.add_theme_font_size_override("font_size", 11)
		tag.add_child(tl)
		top.add_child(tag)
	else:
		v.add_child(n)
	var sub := Label.new()
	var what := str(room.mode).capitalize()
	if what in ["Lobby", "The Yard"]:   # (servers before 2026-12-05 send "LOBBY")
		what = "hanging out in the yard"
	elif what != "":
		what = "playing " + what
	sub.text = "%d/%d players  ·  %s" % [room.players, room.max, "older version, finishing up" if old else what]
	sub.add_theme_font_size_override("font_size", 14)
	sub.add_theme_color_override("font_color", UI.MUTED)
	v.add_child(sub)
	var j := Button.new()
	j.text = "FULL" if full else "JOIN"
	j.custom_minimum_size = Vector2(96, 0)
	j.size_flags_vertical = SIZE_SHRINK_CENTER
	UI.paint(j, UI.GREEN, Color.WHITE, 18)
	j.disabled = full or old
	j.pressed.connect(_join_room.bind(room))
	h.add_child(j)
	return p


func _join_room(room: Dictionary) -> void:
	if room.locked and pass_e.text == "":
		set_status("'%s' is locked. Type its password in the Password box, then Join." % room.name)
		pass_e.grab_focus()
		return
	_save()
	Net.local_pass = pass_e.text
	set_status("Joining %s..." % room.name)
	_main().join_game(name_e.text, browser.ip, int(room.port))


func _create() -> void:
	if browser.busy() or _updating:
		return
	if addr_e.text.strip_edges() == "":
		set_status("Type the address first.")
		return
	_save()
	if browser.address != _host_text() or browser.port != _port_num():
		if not browser.open(_host_text(), _port_num()):
			return
	var rn := room_e.text.strip_edges()
	if rn == "":
		rn = "%s's server" % name_e.text.strip_edges()
	create_b.disabled = true
	set_status("Starting server '%s'..." % rn)
	browser.create(rn, pass_e.text)


func _on_created(rp: int, rn: String) -> void:
	create_b.disabled = false
	Net.local_pass = pass_e.text
	set_status("Server '%s' is ready. Joining..." % rn)
	_main().join_game(name_e.text, browser.ip, rp)


func _on_error(msg: String) -> void:
	create_b.disabled = false
	_updating = false
	bar.visible = false
	set_status(msg)


func _direct() -> void:
	_save()
	Net.local_pass = pass_e.text
	_main().join_game(name_e.text, _host_text(), _port_num())


func _host() -> void:
	_save()
	_main().host_game(name_e.text, _port_num())
