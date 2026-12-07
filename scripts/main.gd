extends Node
## Entry point. Command line (after "--"):
##   --server [--port=9960]           dedicated server (use with --headless)
##   --host [--name=X]                listen server: host and play
##   --join=ADDRESS [--port=] [--name=]
##   --bot                            random inputs (testing); votes in the lobby (--bot-vote=ID, default random; none = never)
##   --spectate                       join to watch only: no body (scripts/spectator.gd; --free-cam starts in free-fly)
##   --watch-bots[=MODE] [--bots=N]   what Main menu > Watch Bots does (local server + bots, join to watch)
##   --close-when-unwatched           server: quit once the last spectator leaves (tools/watch.sh, scripts/watch.gd)
##   --mode=moving|elevator|bombs|derby|hottub|bridge|fire|tug|siege|lab first mode the server loads
##   --lab=SCENARIO                   control-lab scenario (with --mode=lab)
##   --short                          15-second rounds (testing)
##   --debug                          print status every 4 s
##   --perf=OUT.json                  frame-time probe (scripts/perf_probe.gd; tools/perf_mode.sh)
##   --fake-lag=MS,JITTER,LOSS%       play as if far from the server, e.g. 120,25,2 (scripts/fake_lag.gd)
## Server app with a window (dashboard, logs, settings, tray): --server-gui (built in to "SmuckoDome Server.exe")
## Room manager (the always-on server; see directory.gd):
##   --directory [--port=9960] [--rooms=9961-9979] [--max-rooms=19] [--idle-exit=300]
## Room servers get --room=NAME --pass=X --idle-exit=S --dir-port=P from the manager.
## Server browser from the command line:
##   --browse=ADDRESS [--port=9960]   list lobbies and quit
##     [--create=NAME] [--pass=X]     ...or make a lobby and join it
##     [--room=NAME] [--pass=X]       ...or join a lobby by name

const Controls = preload("res://scripts/controls.gd")
const GameScript = preload("res://scripts/game.gd")
const MenuScript = preload("res://scripts/ui/menu.gd")
const DirectoryScript = preload("res://scripts/directory.gd")
const BrowserScript = preload("res://scripts/browser.gd")
const ServerPanel = preload("res://scripts/server/panel.gd")
const AudioScript = preload("res://scripts/audio.gd")
const Video = preload("res://scripts/video.gd")
const Watch = preload("res://scripts/watch.gd")

var menu: Control = null
var game: Node = null
var opts := {}


func _ready() -> void:
	# Physics interpolation: bodies move in 60 Hz physics ticks; on a faster screen each position was shown
	# for 2+ frames (a doubled, "motion blurred" look at 120 Hz). It's opt-in per node: off from the root
	# down, switched on only for the networked bodies (game.gd _make). Everything moved at render rate
	# (camera, UI, mode decorations animated in _process) must not be interpolated (it would lag a tick
	# and judder); code that places things by a body each frame uses scripts/interp.gd. Teleports:
	# game.gd _interp_guard / _c_snap. Dedicated servers turn it off again (game.gd).
	get_tree().physics_interpolation = true
	get_tree().root.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	Controls.setup()
	var snd := AudioScript.new()
	snd.name = "Audio"
	add_child(snd)
	Video.apply.call_deferred(get_tree())
	opts = _parse_args()
	Net.connected.connect(_on_connected)
	Net.failed.connect(_on_failed)
	Net.start_mode = str(opts.get("mode", "lobby"))
	Net.short_rounds = opts.has("short")
	Net.debug = opts.has("debug")
	Net.lab = str(opts.get("lab", ""))
	if opts.has("fake-lag"):   # --fake-lag=<ms>,<jitter_ms>,<loss_pct> (scripts/fake_lag.gd)
		Net.fake_lag = Net.FakeLag.parse(str(opts["fake-lag"]))
	var port := int(opts.get("port", Net.DEFAULT_PORT))
	if opts.has("name"):
		Net.local_name = str(opts["name"])
	Net.local_pass = str(opts.get("pass", ""))
	Net.local_look = str(opts.get("look", ""))   # --look=character-male-c (tests)
	if opts.has("spectate"):
		Net.spectating = true
	# --clip-rec=DIR: record a mode's gameplay clip (scripts/clip_lab.gd, tools/clips.sh). Made before the game
	# starts: it sets how many filler bots the match gets.
	var clip_lab: Node = preload("res://scripts/clip_lab.gd").new(str(opts["clip-rec"]), opts) if opts.has("clip-rec") else null
	var headless_role: bool = opts.has("server") or opts.has("directory") or opts.has("browse") or opts.has("host") or opts.has("join")
	if opts.has("server-gui") or (OS.has_feature("server_gui") and not headless_role):
		# "SmuckoDome Server.exe": the room manager with a window.
		add_child(ServerPanel.new())
		if opts.has("screenshot"):
			_screenshot(str(opts["screenshot"]), float(opts.get("shot-delay", 2.0)))
		return
	if opts.has("model-info"):   # dev: what's inside some .glb files
		for path in str(opts["model-info"]).split("|"):
			var doc := GLTFDocument.new()
			var st := GLTFState.new()
			var err := doc.append_from_file(path, st)
			var names: Array = []
			for an in st.get_animations():
				names.append(an.original_name)
			var root: Node = doc.generate_scene(st) if err == OK else null
			var aabb := AABB()
			var first := true
			if root != null:
				for mi in root.find_children("*", "MeshInstance3D", true, false):
					var b: AABB = (mi as MeshInstance3D).get_aabb()
					aabb = b if first else aabb.merge(b)
					first = false
				root.free()
			print("MODEL %s err=%d size=%s anims=%s" % [path.get_file(), err, aabb.size, names])
		get_tree().quit()
		return
	if opts.has("video-check"):   # dev: does the view follow the window after apply()?
		await get_tree().create_timer(1.0).timeout
		print("VIDEO window=%s root=%s visible_rect=%s mode=%d" % [DisplayServer.window_get_size(), get_tree().root.size, get_viewport().get_visible_rect().size, get_tree().root.mode])
		get_tree().quit()
		return
	if opts.has("controls-check"):   # dev: rebind -> InputMap -> reset
		Controls.rebind("jump", "k:%d" % KEY_J)
		var has_j := false
		for e in InputMap.action_get_events("jump"):
			if e is InputEventKey and e.physical_keycode == KEY_J:
				has_j = true
		var txt := Controls.text_for("jump")
		Controls.reset()
		print("CONTROLS rebind_ok=%s text=%s after_reset=%s pad=%s" % [has_j, txt, Controls.text_for("jump"), Controls.text_for("grab", true)])
		get_tree().quit()
		return
	if opts.has("clip-plan"):   # tools/clips.sh: which modes get a gameplay clip, their rev, stale or not (scripts/clips.gd)
		preload("res://scripts/clips.gd").print_plan()
		get_tree().quit()
		return
	if opts.has("clip-preview"):   # dev: --clip-preview=paintball,tug [--screenshot=X.png]: the clip player, one tile each
		var row := HBoxContainer.new()
		row.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		add_child(row)
		for id in str(opts["clip-preview"]).split(",", false):
			var c: Control = preload("res://scripts/ui/level_clip.gd").new()
			c.custom_minimum_size = Vector2(400, 225)
			c.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
			row.add_child(c)
			Net.log_line("clip preview %s: %s" % [id, "clip" if c.show_mode_clip(id) else "still"])
		if opts.has("screenshot"):
			_screenshot(str(opts["screenshot"]), float(opts.get("shot-delay", 2.0)))
		return
	if Net.lab == "clip_present":   # every votable mode has a gameplay clip or a still picture (scripts/clips.gd)
		preload("res://scripts/clips.gd").lab_present()
		get_tree().quit()
		return
	if opts.has("audio-check"):   # which sounds this build can load
		var d := DirAccess.open("res://audio")
		var line := ""
		if d != null:
			for ev in d.get_directories():
				line += "%s=%d " % [ev, AudioScript.load_event(ev).size()]
		print("AUDIO " + line)
		get_tree().quit()
		return
	if opts.has("directory"):
		var d := DirectoryScript.new()
		d.name = "Directory"
		add_child(d)
		if d.setup(opts) != OK:
			push_error("Could not open the room manager port %d" % port)
			get_tree().quit(1)
		return
	if opts.has("browse"):
		_browse()
		return
	if opts.has("server"):
		var err := Net.host(port, true)
		if err != OK:
			push_error("Could not start server on port %d: %s" % [port, error_string(err)])
			get_tree().quit(1)
			return
		Net.room_name = str(opts.get("room", ""))
		Net.room_pass = str(opts.get("pass", ""))
		Net.idle_exit = float(opts.get("idle-exit", 0))
		Net.dir_port = int(opts.get("dir-port", 0))
		Net.log_line("SmuckoDome dedicated server listening on UDP port %d%s" % [port, (" (room '%s')" % Net.room_name) if Net.room_name != "" else ""])
		if opts.has("close-when-unwatched"):
			add_child(Watch.Guard.new())
		_start_game()
	elif opts.has("host"):
		host_game(Net.local_name, port)
	elif opts.has("join"):
		join_game(Net.local_name, str(opts["join"]), port)
	elif opts.has("watch-bots"):   # = Main menu > Watch Bots: --watch-bots[=MODE] [--bots=N]
		var wport := Watch.start(str(opts["watch-bots"]) if opts["watch-bots"] is String else "lobby", int(opts.get("bots", 6)), int(opts.get("port", 0)))
		Net.spectating = true
		get_tree().create_timer(2.5).timeout.connect(func(): join_game(Net.local_name, "127.0.0.1", wport))
	else:
		_show_menu()
	if opts.has("screenshot"):
		_screenshot(str(opts["screenshot"]), float(opts.get("shot-delay", 2.0)))
	if opts.has("perf") or Net.lab.begins_with("perf_"):   # --perf=OUT.json [--perf-warm=S ...]: frame-time probe; labs perf_* (scripts/perf_probe.gd)
		add_child(preload("res://scripts/perf_probe.gd").new(str(opts.get("perf", "")), opts))
	if clip_lab != null:
		add_child(clip_lab)
	if opts.has("clip"):   # --clip=OUT.jpg: a level's preview clip sheet (scripts/clip_render.gd, tools/level_clips.sh)
		add_child(preload("res://scripts/clip_render.gd").new(str(opts["clip"]), float(opts.get("clip-delay", 5.0))))


## Command-line server browser (also how the bot tests find lobbies).
func _browse() -> void:
	var b := BrowserScript.new()
	add_child(b)
	var addr := str(opts["browse"])
	var dport := int(opts.get("port", Net.DEFAULT_PORT))
	b.error.connect(func(msg):
		Net.log_line(msg)
		get_tree().quit(1))
	if not b.open(addr, dport):
		return
	b.rooms_listed.connect(func(rooms):
		if needs_update(b.info):
			if opts.has("updated"):
				Net.log_line("Still on version %s after updating (server has %s)." % [Boot.content_version(), b.info.version])
				get_tree().quit(1)
				return
			if Boot.enabled:
				update_and_restart(b, b.ip)
				return
			Net.log_line("Server runs content %s; this copy runs %s and can't self-update." % [b.info.version, Boot.content_version()])
		if opts.has("create"):
			b.created.connect(func(rp, rn):
				Net.log_line("Lobby '%s' is on port %d. Joining." % [rn, rp])
				join_game(Net.local_name, b.ip, rp))
			b.create(str(opts["create"]), Net.local_pass)
			return
		if opts.has("room"):
			for r in rooms:
				if str(r.name).to_lower() == str(opts["room"]).to_lower():
					join_game(Net.local_name, b.ip, int(r.port))
					return
			Net.log_line("No lobby called '%s'." % opts["room"])
			get_tree().quit(1)
			return
		Net.log_line("%d lobbies on %s:" % [rooms.size(), addr])
		for r in rooms:
			Net.log_line("  %s  %d/%d  %s%s  (port %d)" % [r.name, r.players, r.max, r.mode, "  [password]" if r.locked else "", r.port])
		get_tree().quit())
	b.list()


# ------------------------------------------------------------------ content updates

## The server runs newer (or different) mini-games than this copy of the game.
func needs_update(info: Dictionary) -> bool:
	var v := str(info.get("version", "dev"))
	return v != "dev" and v != Boot.content_version() and info.has("sha256")


func update_and_restart(b, addr: String, on_progress := Callable()) -> void:
	var info: Dictionary = b.info
	var url := str(info.get("url", ""))
	if url == "":
		url = "http://%s:%d/content.pck" % [addr, int(info.get("http_port", 9980))]
	Net.log_line("Updating content %s -> %s from %s" % [Boot.content_version(), info.version, url])
	b.downloaded.connect(func(_path):
		Net.log_line("Update installed. Restarting.")
		restart_game(), CONNECT_ONE_SHOT)
	b.download(url, str(info.sha256), Boot.patch_path, on_progress)


## Relaunch with the same command line (plus --updated, so a bad update can't loop forever).
## Godot strips --headless / --path / --main-pack from get_cmdline_args(), so put those back by hand.
## (--engine-args=a,b is for tests that run from a --main-pack.)
func restart_game() -> void:
	var engine: Array = []
	if DisplayServer.get_name() == "headless":
		engine.append("--headless")
	if opts.has("engine-args"):
		engine.append_array(str(opts["engine-args"]).split(",", false))
	elif OS.has_feature("editor"):
		engine.append_array(["--path", ProjectSettings.globalize_path("res://")])
	var user := Array(OS.get_cmdline_user_args())
	if not user.has("--updated"):
		user.append("--updated")
	OS.set_restart_on_exit(true, PackedStringArray(engine + ["--"] + user))
	get_tree().quit()


## --screenshot=FILE.png [--shot-delay=S]: save what's on screen after S seconds, then quit (design checks).
func _screenshot(path: String, delay: float) -> void:
	await get_tree().create_timer(delay).timeout
	# (frame_post_draw sometimes never fires while other windows render; two process frames is enough)
	await get_tree().process_frame
	await get_tree().process_frame
	get_viewport().get_texture().get_image().save_png(path)
	Net.log_line("Saved screenshot " + path)
	get_tree().quit()


func _input(e: InputEvent) -> void:
	Controls.note_event(e)


func _parse_args() -> Dictionary:
	var d := {}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--"):
			var kv := a.substr(2).split("=", true, 1)
			d[kv[0]] = kv[1] if kv.size() > 1 else true
	return d


func _show_menu() -> void:
	menu = MenuScript.new()
	add_child(menu)
	if Net.last_error != "":
		menu.set_status(Net.last_error)
		Net.last_error = ""


func host_game(pname: String, port: int) -> void:
	Net.local_name = pname
	var err := Net.host(port, false)
	if err != OK:
		_fail("Could not host on port %d: %s" % [port, error_string(err)])
		return
	_start_game()


func join_game(pname: String, address: String, port: int) -> void:
	Net.local_name = pname
	var err := Net.join(address, port)
	if err == ERR_CANT_RESOLVE:
		_fail("Can't find a server called '%s'. Check the address (or wait a minute if it was just set up)." % address)
		return
	if err != OK:
		_fail("Could not connect to %s:%d: %s" % [address, port, error_string(err)])
		return
	if menu:
		menu.set_status("Connecting to %s:%d ..." % [address, port])


func _on_connected() -> void:
	_start_game()
	if Net.spectating:   # watch only: no body, no look, no wallet
		Net.register_spectator.rpc_id(1, Net.local_name, Net.local_pass, Boot.content_version())
		return
	Net.register.rpc_id(1, Net.local_name, Net.local_pass, Boot.content_version())
	Net.set_look.rpc_id(1, Net.local_look)
	Net.wallet_hello.rpc_id(1, Net.Wallet.local_token(), Net.Wallet.my_copies())
	if opts.has("bot"):
		Net.i_am_bot.rpc_id(1)
	if opts.has("records-print"):
		Net.records_print(str(opts["records-print"]))   # (tests: the records over the wire, scripts/records.gd)


func _on_failed(msg: String) -> void:
	_fail(msg)


func _fail(msg: String) -> void:
	Net.log_line(msg)
	if opts.has("join") or opts.has("host") or opts.has("browse"):
		get_tree().quit(1)
		return
	Net.last_error = msg
	leave()


func _start_game() -> void:
	if menu:
		menu.queue_free()
		menu = null
	game = GameScript.new()
	game.name = "Game"
	game.bot = opts.has("bot")
	add_child(game)
	if game.bot:
		game.add_child(Watch.BotVoter.new(str(opts.get("bot-vote", "random"))))


func leave() -> void:
	Watch.stop()   # Watch bots: the local server + bots go too
	Net.close()
	get_tree().reload_current_scene()
