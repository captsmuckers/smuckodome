extends Node
## Room manager ("directory"). Runs on the always-on server:
##   --directory [--port=7777] [--rooms=7778-7787] [--max-rooms=10] [--idle-exit=300]
## Friends' games talk to it over plain UDP (small JSON packets) to list rooms and create new ones.
## Each room is its own headless game-server process on its own port, so rooms can't lag or crash each other.
## Rooms send a heartbeat every 2 s; rooms that die or go quiet are dropped.
##
## Protocol (one JSON object per packet):
##   client -> {"op":"list"}                                  <- {"op":"rooms","rooms":[...],"full":bool}
##   client -> {"op":"create","name":s,"pass":s,"nonce":s}    <- {"op":"starting"} ... then {"op":"created","port":n}
##                                                            <- {"op":"error","msg":s}
##   room   -> {"op":"beat","port":n,"name":s,"players":n,"max":n,"mode":s,"locked":bool}

const PROTO := 1
const BEAT_TIMEOUT := 15.0
const START_TIMEOUT := 30.0
const PEER_TIMEOUT := 30.0

var port := 7777
var port_lo := 7778
var port_hi := 7787
var max_rooms := 10
var idle_exit := 300
var server := UDPServer.new()
var peers: Array = []     # [PacketPeerUDP, last_seen]
var rooms := {}           # port -> {name, pid, locked, players, max, mode, last_beat, started, ready, nonce}
var _clock := 0.0
var _reap_t := 0.0


func setup(opts: Dictionary) -> Error:
	port = int(opts.get("port", port))
	if opts.has("rooms"):
		var r := str(opts["rooms"]).split("-")
		port_lo = int(r[0])
		port_hi = int(r[1]) if r.size() > 1 else port_lo
	max_rooms = mini(int(opts.get("max-rooms", max_rooms)), port_hi - port_lo + 1)
	idle_exit = int(opts.get("idle-exit", idle_exit))
	var err := server.listen(port)
	if err == OK:
		Net.log_line("Room manager on UDP %d. Rooms use UDP %d-%d (max %d)." % [port, port_lo, port_hi, max_rooms])
	return err


func _process(dt: float) -> void:
	_clock += dt
	server.poll()
	while server.is_connection_available():
		peers.append([server.take_connection(), _clock])
	var keep: Array = []
	for pe in peers:
		var p: PacketPeerUDP = pe[0]
		while p.get_available_packet_count() > 0:
			pe[1] = _clock
			var msg = JSON.parse_string(p.get_packet().get_string_from_utf8())
			if msg is Dictionary:
				_handle(p, msg)
		if _clock - float(pe[1]) < PEER_TIMEOUT:
			keep.append(pe)
	peers = keep
	_reap_t -= dt
	if _reap_t <= 0.0:
		_reap_t = 1.0
		_reap()


func _send(p: PacketPeerUDP, d: Dictionary) -> void:
	d["proto"] = PROTO
	p.put_packet(JSON.stringify(d).to_utf8_buffer())


func _handle(p: PacketPeerUDP, msg: Dictionary) -> void:
	match str(msg.get("op", "")):
		"list":
			_send(p, {"op": "rooms", "rooms": _room_list(), "full": _live_count() >= max_rooms})
		"create":
			_create(p, msg)
		"beat":
			var rp := int(msg.get("port", 0))
			if rooms.has(rp) and p.get_packet_ip() in ["127.0.0.1", "::1", "::ffff:127.0.0.1"]:
				var r: Dictionary = rooms[rp]
				if not r.ready:
					Net.log_line("Room '%s' is up on port %d" % [r.name, rp])
				r.ready = true
				r.last_beat = _clock
				r.players = int(msg.get("players", 0))
				r.max = int(msg.get("max", 12))
				r.mode = str(msg.get("mode", ""))


func _room_list() -> Array:
	var out: Array = []
	for rp in rooms:
		var r: Dictionary = rooms[rp]
		if r.ready:
			out.append({"name": r.name, "port": rp, "players": r.players, "max": r.max, "mode": r.mode, "locked": r.locked})
	out.sort_custom(func(a, b): return a.name.naturalnocasecmp_to(b.name) < 0)
	return out


func _live_count() -> int:
	return rooms.size()


func _clean_name(s: String) -> String:
	var out := ""
	for c in s.strip_edges():
		if c.unicode_at(0) >= 32 and c != "\"" and c != "\\":
			out += c
	return out.substr(0, 24)


func _create(p: PacketPeerUDP, msg: Dictionary) -> void:
	var nonce := str(msg.get("nonce", ""))
	# Clients retry every half second until the room is ready: answer retries for the same request.
	for rp in rooms:
		if rooms[rp].nonce == nonce and nonce != "":
			_send(p, {"op": "created", "port": rp, "name": rooms[rp].name} if rooms[rp].ready else {"op": "starting"})
			return
	var rname := _clean_name(str(msg.get("name", "")))
	if rname == "":
		rname = "Room %d" % (rooms.size() + 1)
	for rp in rooms:
		if rooms[rp].name.to_lower() == rname.to_lower():
			_send(p, {"op": "error", "msg": "There's already a lobby called '%s'." % rname})
			return
	if _live_count() >= max_rooms:
		_send(p, {"op": "error", "msg": "The server is full (%d lobbies). Join one instead." % max_rooms})
		return
	var rp := -1
	for i in range(port_lo, port_hi + 1):
		if not rooms.has(i):
			rp = i
			break
	if rp < 0:
		_send(p, {"op": "error", "msg": "No free ports."})
		return
	var pw := str(msg.get("pass", "")).substr(0, 32)
	var args := PackedStringArray(["--headless"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--server", "--port=%d" % rp, "--room=%s" % rname, "--idle-exit=%d" % idle_exit, "--dir-port=%d" % port])
	if pw != "":
		args.append("--pass=%s" % pw)
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid <= 0:
		_send(p, {"op": "error", "msg": "Could not start the lobby process."})
		return
	rooms[rp] = {"name": rname, "pid": pid, "locked": pw != "", "players": 0, "max": 12, "mode": "starting",
		"last_beat": _clock, "started": _clock, "ready": false, "nonce": nonce}
	Net.log_line("Starting room '%s' on port %d (pid %d)%s" % [rname, rp, pid, " [password]" if pw != "" else ""])
	_send(p, {"op": "starting"})


func _reap() -> void:
	for rp in rooms.keys():
		var r: Dictionary = rooms[rp]
		var why := ""
		if not OS.is_process_running(r.pid):
			why = "closed"
		elif r.ready and _clock - float(r.last_beat) > BEAT_TIMEOUT:
			why = "stopped responding"
		elif not r.ready and _clock - float(r.started) > START_TIMEOUT:
			why = "never started"
		if why != "":
			if OS.is_process_running(r.pid):
				OS.kill(r.pid)
			Net.log_line("Room '%s' (port %d) %s" % [r.name, rp, why])
			rooms.erase(rp)


func _exit_tree() -> void:
	for rp in rooms:
		if OS.is_process_running(rooms[rp].pid):
			OS.kill(rooms[rp].pid)
