extends Node
## Entry point. Command line (after "--"):
##   --server [--port=7777]           dedicated server (use with --headless)
##   --host [--name=X]                listen server: host and play
##   --join=ADDRESS [--port=] [--name=]
##   --bot                            random inputs (testing)
##   --mode=moving|elevator|bombs|derby|hottub|bridge|fire|tug|siege|lab first mode the server loads
##   --lab=SCENARIO                   control-lab scenario (with --mode=lab)
##   --short                          15-second rounds (testing)
##   --debug                          print status every 4 s

const Controls = preload("res://scripts/controls.gd")
const GameScript = preload("res://scripts/game.gd")
const MenuScript = preload("res://scripts/ui/menu.gd")

var menu: Control = null
var game: Node = null
var opts := {}


func _ready() -> void:
	Controls.setup()
	opts = _parse_args()
	Net.connected.connect(_on_connected)
	Net.failed.connect(_on_failed)
	Net.start_mode = str(opts.get("mode", "lobby"))
	Net.short_rounds = opts.has("short")
	Net.debug = opts.has("debug")
	Net.lab = str(opts.get("lab", ""))
	var port := int(opts.get("port", Net.DEFAULT_PORT))
	if opts.has("name"):
		Net.local_name = str(opts["name"])
	if opts.has("server"):
		var err := Net.host(port, true)
		if err != OK:
			push_error("Could not start server on port %d: %s" % [port, error_string(err)])
			get_tree().quit(1)
			return
		Net.log_line("Suburban Disaster dedicated server listening on UDP port %d" % port)
		_start_game()
	elif opts.has("host"):
		host_game(Net.local_name, port)
	elif opts.has("join"):
		join_game(Net.local_name, str(opts["join"]), port)
	else:
		_show_menu()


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
	if err != OK:
		_fail("Could not connect: %s" % error_string(err))
		return
	if menu:
		menu.set_status("Connecting to %s:%d ..." % [address, port])


func _on_connected() -> void:
	_start_game()
	Net.register.rpc_id(1, Net.local_name)


func _on_failed(msg: String) -> void:
	_fail(msg)


func _fail(msg: String) -> void:
	Net.log_line(msg)
	if opts.has("join") or opts.has("host"):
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


func leave() -> void:
	Net.close()
	get_tree().reload_current_scene()
