extends RefCounted
## "Watch bots": a local headless server plus N headless --bot clients, and this game joins as a spectator.
## Started from the main menu (scripts/ui/watch_menu.gd) or by tools/watch.sh. The child processes run this
## same executable (OS.get_executable_path(), plus --path when running from source), so it works in the
## Windows / Linux exports too. They are killed when you leave or quit (stop()); as a backup the server
## runs with --close-when-unwatched (Guard below) and bots quit when their server goes away.

const Lobby = preload("res://scripts/modes/lobby.gd")
const BOT_NAMES := ["Barb", "Chuck", "Doreen", "Gus", "Marge", "Rusty", "Tammy", "Vern", "Wanda", "Earl", "Lou", "Peg"]
const PORT_LO := 27900   # far from the real game's 9960-9980
const PORT_HI := 27999

static var pids: Array = []   # child processes we started (survive the menu <-> game scene reload)


## The engine arguments a child needs to run this same game: --path when running from source.
static func base_args() -> Array:
	var a: Array = ["--headless"]
	if not OS.has_feature("template"):
		a.append_array(["--path", ProjectSettings.globalize_path("res://")])
	return a


## A UDP port nobody is using (we just bind and let go).
static func free_port() -> int:
	for i in 40:
		var p := randi_range(PORT_LO, PORT_HI)
		var u := PacketPeerUDP.new()
		if u.bind(p, "*") == OK:
			u.close()
			return p
	return PORT_LO


## Start the server and the bots. mode: a game id, or "lobby" (bots vote), or "random".
## Returns the port to join as a spectator (0 = could not start).
static func start(mode: String, bots: int, port := 0) -> int:
	stop()
	var vote := "random" if mode in ["lobby", "random"] else mode   # after a game the bots vote for it again
	if mode == "random":
		mode = Lobby.random_pick("all")
	if port <= 0:
		port = free_port()
	var exe := OS.get_executable_path()
	var srv := base_args() + ["--", "--server", "--port=%d" % port, "--mode=%s" % mode, "--close-when-unwatched"]
	var pid := OS.create_process(exe, PackedStringArray(srv))
	if pid <= 0:
		return 0
	pids.append(pid)
	for k in clampi(bots, 1, Net.MAX_PLAYERS):
		var b := base_args() + ["--", "--join=127.0.0.1", "--port=%d" % port, "--name=Bot %s" % BOT_NAMES[k % BOT_NAMES.size()],
			"--bot", "--bot-vote=%s" % vote, "--mute"]
		var bp := OS.create_process(exe, PackedStringArray(b))
		if bp > 0:
			pids.append(bp)
	return port


static func running() -> bool:
	return not pids.is_empty()


static func stop() -> void:
	for pid in pids:
		if OS.is_process_running(pid):
			OS.kill(pid)
	pids.clear()


## Server side (--close-when-unwatched): quit once a spectator has come and gone (or none ever shows up).
class Guard extends Node:
	var _seen := false
	var _empty_t := 0.0

	func _process(dt: float) -> void:
		if not Net.spectators.is_empty():
			_seen = true
			_empty_t = 0.0
			return
		_empty_t += dt
		if (_seen and _empty_t > 8.0) or (not _seen and _empty_t > 90.0):
			Net.log_line("No spectator any more: closing the watch server.")
			get_tree().quit()


## Bot client: in the lobby, vote after a few seconds (what = a game id, or "random").
class BotVoter extends Node:
	var what := "random"
	var _t := 0.0
	var _lobby_id := 0

	func _init(vote := "random") -> void:
		what = vote
		name = "BotVoter"

	func _process(dt: float) -> void:
		var g = get_parent()
		if g == null or g.mode == null or g.mode_id != "lobby" or g.is_server:
			_lobby_id = 0
			return
		if what == "none":
			return   # (--bot-vote=none: never votes; tools/casino_smoke.sh keeps its bots in the lobby's casino)
		if _lobby_id != g.mode.get_instance_id():   # a fresh lobby (after every game): vote again
			_lobby_id = g.mode.get_instance_id()
			_t = randf_range(3.0, 8.0)
		if _t <= 0.0:
			return
		_t -= dt
		if _t <= 0.0 and g.mode.has_method("cast_vote"):
			var id := what
			if id != "random" and not g.has_mode(id):
				id = "random"
			g.mode.rpc_id(1, "cast_vote", id)
