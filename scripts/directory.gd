extends Node
## Room manager ("directory"). Runs on the always-on server:
##   --directory [--port=9960] [--rooms=9961-9979] [--max-rooms=19] [--idle-exit=300]
##               [--content=content.pck] [--http-port=9980] [--content-url=https://.../content.pck]
##               [--watch=content.pck]   quit when this file changes (the start script relaunches us on it)
##               [--update-from=OWNER/REPO]
##                  check that GitHub repo's latest release at launch and every 10 min;
##                  a newer content.pck is verified and saved over --watch, which restarts us on it
## With --content, rooms run that pack and friends whose game is older download it (HTTP on --http-port,
## or from --content-url if you put it behind a reverse proxy like NPM). Run the manager on the same pack:
##   SmuckoDome.console.exe --headless -- --patch=content.pck --directory --content=content.pck
## Friends' games talk to it over plain UDP (small JSON packets) to list rooms and create new ones.
## Each room is its own headless game-server process on its own port, so rooms can't lag or crash each other.
## Rooms send a heartbeat every 2 s; rooms that die or go quiet are dropped.
##
## Protocol (one JSON object per packet):
##   client -> {"op":"list"}                                  <- {"op":"rooms","rooms":[...],"full":bool,"content":{...}}
##   client -> {"op":"create","name":s,"pass":s,"nonce":s}    <- {"op":"starting"} ... then {"op":"created","port":n}
##                                                            <- {"op":"error","msg":s}
##   room   -> {"op":"beat","port":n,"name":s,"players":n,"max":n,"mode":s,"locked":bool}

signal changed               # rooms / counts / status changed (the server GUI listens)
signal log_added(source: String, line: String)
signal bug_added(report: Dictionary)   # a bug report came in (scripts/bugs.gd); the server GUI lists it

const PROTO := 1
const LOG_KEEP := 3000
const BEAT_TIMEOUT := 15.0
const START_TIMEOUT := 30.0
const PEER_TIMEOUT := 30.0

var port := 9960
var port_lo := 9961
var port_hi := 9979
var max_rooms := 19
var idle_exit := 300
var server := UDPServer.new()
var peers: Array = []     # [PacketPeerUDP, last_seen]
var rooms := {}           # port -> {name, pid, locked, players, max, mode, last_beat, started, ready, nonce}
var _clock := 0.0
var _reap_t := 0.0
# content updates
var content_path := ""
var content_bytes := PackedByteArray()
var content_info := {}    # {"version","sha256","size","url","http_port"}
var http := TCPServer.new()
var http_conns: Array = []   # [StreamPeerTCP, request so far, opened]
var watch_path := ""
var update_repo := ""
var _update_t := 1.0
const UPDATE_EVERY := 600.0   # seconds between GitHub release checks (unauthenticated limit is 60 an hour)
var _upd_req: HTTPRequest = null
var _watch_mtime := 0
var _watch_t := 0.0
# for the server GUI
var logs: Array = []          # [time, source, line]
var log_file: FileAccess = null
var downloads := 0
var update_status := ""
var on_restart := Callable()  # GUI: restart the app instead of quitting for the start script
var started_at := 0.0
# bug reports from the lobbies (scripts/bugs.gd): one JSON line each, in user://bug_reports.jsonl and bug_file
var bug_file := ""            # also here (the server app: next to server.log)
var bug_count := -1


## Every manager line (and every lobby's, see "log" below) lands here.
func add_log(source: String, line: String) -> void:
	var t := Time.get_time_string_from_system()
	logs.append([t, source, line])
	if logs.size() > LOG_KEEP:
		logs = logs.slice(logs.size() - LOG_KEEP)
	if log_file != null:
		log_file.store_line("[%s] %-14s %s" % [t, source, line])
		log_file.flush()
	log_added.emit(source, line)


func _on_net_log(line: String) -> void:
	add_log("manager", line.substr(line.find("] ") + 2) if line.begins_with("[") else line)


func setup(opts: Dictionary) -> Error:
	started_at = Time.get_unix_time_from_system()
	if not Net.logged.is_connected(_on_net_log):
		Net.logged.connect(_on_net_log)
	if opts.has("log-file"):
		var lf := str(opts["log-file"])
		if FileAccess.file_exists(lf) and FileAccess.open(lf, FileAccess.READ).get_length() > 5_000_000:
			DirAccess.rename_absolute(lf, lf + ".old")
		log_file = FileAccess.open(lf, FileAccess.READ_WRITE) if FileAccess.file_exists(lf) else FileAccess.open(lf, FileAccess.WRITE)
		if log_file != null:
			log_file.seek_end()
	bug_file = str(opts.get("bug-file", ""))
	port = int(opts.get("port", port))
	if opts.has("rooms"):
		var r := str(opts["rooms"]).split("-")
		port_lo = int(r[0])
		port_hi = int(r[1]) if r.size() > 1 else port_lo
	max_rooms = mini(int(opts.get("max-rooms", max_rooms)), port_hi - port_lo + 1)
	idle_exit = int(opts.get("idle-exit", idle_exit))
	var err := server.listen(port)
	if err != OK:
		return err
	Net.log_line("Room manager on UDP %d. Rooms use UDP %d-%d (max %d)." % [port, port_lo, port_hi, max_rooms])
	watch_path = Boot.abs_path(str(opts.get("watch", ""))) if opts.has("watch") else ""
	update_repo = str(opts.get("update-from", ""))
	if update_repo != "" and watch_path == "":
		push_warning("--update-from needs --watch=<content.pck> to know where to save updates; updates are off.")
		update_repo = ""
	if update_repo != "":
		Net.log_line("Checking github.com/%s for updates" % update_repo)
	if watch_path != "":
		_watch_mtime = FileAccess.get_modified_time(watch_path)
	var ver := Boot.content_version()
	content_info = {"version": ver}
	if opts.has("content"):
		content_path = Boot.abs_path(str(opts["content"]))
		content_bytes = FileAccess.get_file_as_bytes(content_path)
		if content_bytes.is_empty():
			push_error("Can't read content pack %s" % content_path)
			return ERR_FILE_NOT_FOUND
		var hc := HashingContext.new()
		hc.start(HashingContext.HASH_SHA256)
		hc.update(content_bytes)
		var http_port := int(opts.get("http-port", 9980))
		content_info = {"version": ver, "sha256": hc.finish().hex_encode(), "size": content_bytes.size(),
			"url": str(opts.get("content-url", "")), "http_port": http_port}
		if http.listen(http_port) != OK:
			push_error("Can't open HTTP port %d for content downloads" % http_port)
			return ERR_CANT_OPEN
		Net.log_line("Serving content version %s (%d KB) on TCP %d%s" % [ver, content_bytes.size() / 1024, http_port,
			(" and via " + content_info.url) if content_info.url != "" else ""])
		if ver == "dev":
			push_warning("The manager isn't running the content pack, so it reports version 'dev'. Add --patch=<same pack>.")
	return OK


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
	_http_tick()
	if update_repo != "" and _upd_req == null:
		_update_t -= dt
		if _update_t <= 0.0:
			_update_t = UPDATE_EVERY   # check again later: a new release installs itself without anyone restarting the server
			_check_update()
	if watch_path != "":
		_watch_t -= dt
		if _watch_t <= 0.0:
			_watch_t = 5.0
			var mt := FileAccess.get_modified_time(watch_path)
			if mt != 0 and mt != _watch_mtime:
				Net.log_line("%s changed: restarting the manager on the new content. Running lobbies keep going." % watch_path)
				restart()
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
			_send(p, {"op": "rooms", "rooms": _room_list(), "full": _live_count() >= max_rooms, "content": content_info})
		"create":
			_create(p, msg)
		"beat":
			var rp := int(msg.get("port", 0))
			var local := p.get_packet_ip() in ["127.0.0.1", "::1", "::ffff:127.0.0.1"]
			if local and not rooms.has(rp) and rp >= port_lo and rp <= port_hi:
				# A room that outlived a manager restart: adopt it so its port isn't handed out twice.
				rooms[rp] = {"name": str(msg.get("name", "Room")), "pid": -1, "locked": bool(msg.get("locked", false)), "players": 0,
					"max": 12, "mode": "", "last_beat": _clock, "started": _clock, "ready": false, "nonce": "", "names": []}
				Net.log_line("Adopted running room '%s' on port %d" % [rooms[rp].name, rp])
			if rooms.has(rp) and local:
				var r: Dictionary = rooms[rp]
				if not r.ready:
					Net.log_line("Room '%s' is up on port %d" % [r.name, rp])
				r.ready = true
				r.last_beat = _clock
				r.players = int(msg.get("players", 0))
				r.max = int(msg.get("max", 12))
				r.mode = str(msg.get("mode", ""))
				r.names = msg.get("names", [])
				r.version = str(msg.get("version", ""))
				if r.get("closing", false):
					_send(p, {"op": "close"})
				changed.emit()
		"log":
			var lp := int(msg.get("port", 0))
			if rooms.has(lp) and p.get_packet_ip() in ["127.0.0.1", "::1", "::ffff:127.0.0.1"]:
				add_log(str(rooms[lp].name), str(msg.get("line", "")))
		"bug":
			var bp := int(msg.get("port", 0))
			if rooms.has(bp) and p.get_packet_ip() in ["127.0.0.1", "::1", "::ffff:127.0.0.1"]:
				var n := add_bug(str(rooms[bp].name), str(msg.get("line", "")))
				_send(p, {"op": "bug_ok", "tag": str(msg.get("tag", "")), "n": n})


## A lobby's bug report (one JSON line): numbered, written to both files, shown in the server GUI.
func add_bug(room: String, line: String) -> int:
	const Bugs = preload("res://scripts/bug_log.gd")
	var rep = JSON.parse_string(line)
	if not (rep is Dictionary):
		return 0
	if bug_count < 0:
		bug_count = Bugs.count_lines(bug_file if bug_file != "" else Bugs.file_path)
	bug_count += 1
	rep["n"] = bug_count
	rep["room"] = room
	var out := JSON.stringify(rep)
	Bugs.append_line(Bugs.file_path, out)
	if bug_file != "" and ProjectSettings.globalize_path(bug_file) != ProjectSettings.globalize_path(Bugs.file_path):
		Bugs.append_line(bug_file, out)
	add_log(room, "Bug report #%d from %s: %s  %s" % [bug_count, str(rep.get("player", "?")), str(rep.get("category", "")),
		str(rep.get("details", "")).get_slice("\n", 0).substr(0, 80)])
	bug_added.emit(rep)
	return bug_count


func _room_list() -> Array:
	var out: Array = []
	for rp in rooms:
		var r: Dictionary = rooms[rp]
		if r.ready:
			out.append({"name": r.name, "port": rp, "players": r.players, "max": r.max, "mode": r.mode, "locked": r.locked,
				"version": r.get("version", "")})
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
			_send(p, {"op": "error", "msg": "There's already a server called '%s'." % rname})
			return
	if _live_count() >= max_rooms:
		_send(p, {"op": "error", "msg": "No room for another server right now (%d running). Join one instead." % max_rooms})
		return
	var rp := -1
	for i in range(port_lo, port_hi + 1):
		if not rooms.has(i):
			rp = i
			break
	if rp < 0:
		_send(p, {"op": "error", "msg": "No room for another server right now (no free ports). Join one instead."})
		return
	var pw := str(msg.get("pass", "")).substr(0, 32)
	# Official release builds refuse --main-pack, so rooms load the content the same way clients load updates.
	var args := PackedStringArray(["--headless"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", ("--patch=" + content_path) if content_path != "" else "--no-patch", "--server", "--port=%d" % rp, "--room=%s" % rname, "--idle-exit=%d" % idle_exit, "--dir-port=%d" % port])
	if pw != "":
		args.append("--pass=%s" % pw)
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid <= 0:
		_send(p, {"op": "error", "msg": "Could not start the server."})
		return
	rooms[rp] = {"name": rname, "pid": pid, "locked": pw != "", "players": 0, "max": 12, "mode": "starting",
		"last_beat": _clock, "started": _clock, "ready": false, "nonce": nonce, "names": []}
	Net.log_line("Starting room '%s' on port %d (pid %d)%s" % [rname, rp, pid, " [password]" if pw != "" else ""])
	changed.emit()
	_send(p, {"op": "starting"})


## Tiny HTTP server: GET /content.pck and GET /version. Enough for game updates; put NPM in front for HTTPS.
func _http_tick() -> void:
	while http.is_listening() and http.is_connection_available():
		http_conns.append([http.take_connection(), "", _clock])
	var keep: Array = []
	for c in http_conns:
		var s: StreamPeerTCP = c[0]
		s.poll()
		if s.get_status() != StreamPeerTCP.STATUS_CONNECTED or _clock - float(c[2]) > 20.0:
			continue
		var n := s.get_available_bytes()
		if n > 0:
			c[1] += s.get_utf8_string(n)
		if c[1].contains("\r\n\r\n"):
			var path: String = c[1].get_slice("\r\n", 0).get_slice(" ", 1)
			if path == "/content.pck" and not content_bytes.is_empty():
				downloads += 1
				changed.emit()
				s.put_data(("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: %d\r\nConnection: close\r\n\r\n" % content_bytes.size()).to_utf8_buffer())
				s.put_data(content_bytes)
			elif path == "/version":
				var body := JSON.stringify(content_info).to_utf8_buffer()
				s.put_data(("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: %d\r\nConnection: close\r\n\r\n" % body.size()).to_utf8_buffer())
				s.put_data(body)
			else:
				s.put_data("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n".to_utf8_buffer())
			s.disconnect_from_host()
			continue
		keep.append(c)
	http_conns = keep


# ------------------------------------------------------------------ self-update from GitHub releases

## Semantic versions: "1.2.3" > "1.2.3-dev.abc" > "1.2.2". Anything else ("dev", or the old
## date-style "2026.11.27-2212-...") counts as 0.0.0, so it always takes a real release.
static func _ver_key(v: String) -> Array:
	var core := v.strip_edges().trim_prefix("v").get_slice("+", 0)
	var pre := ""
	if core.contains("-"):
		pre = core.substr(core.find("-") + 1)
		core = core.get_slice("-", 0)
	var p := core.split(".")
	if p.size() != 3 or not (p[0].is_valid_int() and p[1].is_valid_int() and p[2].is_valid_int()) or int(p[0]) >= 1000:
		return [0, 0, 0, 0]
	return [int(p[0]), int(p[1]), int(p[2]), 1 if pre == "" else 0]


static func is_newer(a: String, b: String) -> bool:
	var ka := _ver_key(a)
	var kb := _ver_key(b)
	for i in 4:
		if ka[i] != kb[i]:
			return ka[i] > kb[i]
	return false


func _new_req() -> HTTPRequest:
	var r := HTTPRequest.new()
	r.timeout = 30.0
	r.max_redirects = 8
	add_child(r)
	return r


func _check_update() -> void:
	_upd_req = _new_req()
	_upd_req.request_completed.connect(_on_release_info)
	var err := _upd_req.request("https://api.github.com/repos/%s/releases/latest" % update_repo,
		PackedStringArray(["User-Agent: SmuckoDome-server", "Accept: application/vnd.github+json"]))
	if err != OK:
		_update_done("couldn't start the update check (%s)" % error_string(err))


## The server GUI's "Check for updates" button.
func check_update_now() -> void:
	if update_repo != "" and _upd_req == null:
		_check_update()


func _update_done(msg: String) -> void:
	update_status = msg if msg != "" else "up to date (%s)" % Boot.content_version()
	changed.emit()
	if msg != "":
		Net.log_line("Update check: " + msg)
	if is_instance_valid(_upd_req):
		_upd_req.queue_free()
	_upd_req = null


func _on_release_info(result: int, code: int, _h: PackedStringArray, body: PackedByteArray) -> void:
	if result != HTTPRequest.RESULT_SUCCESS or code != 200:
		_update_done("GitHub didn't answer (%s)" % ("HTTP %d" % code if result == HTTPRequest.RESULT_SUCCESS else "network error %d" % result))
		return
	var rel = JSON.parse_string(body.get_string_from_utf8())
	if not (rel is Dictionary):
		_update_done("unreadable reply from GitHub")
		return
	var m := RegEx.create_from_string("Content version `([^`]+)`").search(str(rel.get("body", "")))
	if m == null:
		_update_done("latest release %s doesn't say its content version; skipping" % rel.get("tag_name", "?"))
		return
	var remote := m.get_string(1)
	var mine := Boot.content_version()
	if not is_newer(remote, mine):
		_update_done("" if remote == mine else "GitHub has %s, running newer %s; keeping it" % [remote, mine])
		return
	var url := ""
	var sha := ""
	for a in rel.get("assets", []):
		if str(a.get("name", "")) == "content.pck":
			url = str(a.get("browser_download_url", ""))
			sha = str(a.get("digest", "")).trim_prefix("sha256:")
	if url == "":
		_update_done("release %s has no content.pck" % rel.get("tag_name", "?"))
		return
	Net.log_line("Update check: downloading content %s (running %s)" % [remote, mine])
	var dl := _new_req()
	# The pack is ~300 MB: no 30 s limit (that's for the release check), and stream it to disk, not RAM.
	dl.timeout = 0.0
	dl.download_file = watch_path + ".download"
	dl.request_completed.connect(_on_pack.bind(remote, sha, dl))
	if dl.request(url, PackedStringArray(["User-Agent: SmuckoDome-server"])) != OK:
		dl.queue_free()
		_update_done("couldn't start the download")
		return
	_upd_req.queue_free()
	_upd_req = dl


func _on_pack(result: int, code: int, _h: PackedStringArray, body: PackedByteArray, remote: String, sha: String, _dl) -> void:
	var tmp := watch_path + ".download"
	var size := body.size()
	if FileAccess.file_exists(tmp):
		var rf := FileAccess.open(tmp, FileAccess.READ)
		if rf != null:
			size = rf.get_length()
			rf.close()   # (Windows can't rename an open file)
	if result != HTTPRequest.RESULT_SUCCESS or code != 200 or size < 1024:
		DirAccess.remove_absolute(tmp)
		_update_done("download failed (%s)" % ("HTTP %d" % code if result == HTTPRequest.RESULT_SUCCESS else "network error %d" % result))
		return
	if not FileAccess.file_exists(tmp):   # (no download_file: the body came in memory)
		var w := FileAccess.open(tmp, FileAccess.WRITE)
		if w == null:
			_update_done("can't write %s" % tmp)
			return
		w.store_buffer(body)
		w.close()
	if sha != "" and FileAccess.get_sha256(tmp) != sha:
		DirAccess.remove_absolute(tmp)
		_update_done("downloaded file doesn't match GitHub's checksum; not installing")
		return
	if DirAccess.rename_absolute(tmp, watch_path) != OK:
		DirAccess.remove_absolute(watch_path)
		if DirAccess.rename_absolute(tmp, watch_path) != OK:
			_update_done("can't replace %s" % watch_path)
			return
	_update_done("installed content %s; restarting on it" % remote)
	_watch_t = 0.0   # let the file watch pick it up right away


func _reap() -> void:
	for rp in rooms.keys():
		var r: Dictionary = rooms[rp]
		var why := ""
		if r.pid > 0 and not OS.is_process_running(r.pid):
			why = "closed"
		elif r.ready and _clock - float(r.last_beat) > BEAT_TIMEOUT:
			why = "stopped responding"
		elif not r.ready and _clock - float(r.started) > START_TIMEOUT:
			why = "never started"
		if why != "":
			if r.pid > 0 and OS.is_process_running(r.pid):
				OS.kill(r.pid)
			Net.log_line("Room '%s' (port %d) %s" % [r.name, rp, why])
			rooms.erase(rp)
			changed.emit()


## Ask a lobby to shut down (works for adopted lobbies too: the request rides on the heartbeat reply).
func close_room(rp: int) -> void:
	if not rooms.has(rp):
		return
	var r: Dictionary = rooms[rp]
	r.closing = true
	Net.log_line("Closing lobby '%s' (port %d)" % [r.name, rp])
	if r.pid > 0:
		get_tree().create_timer(4.0).timeout.connect(func():
			if rooms.has(rp) and r.pid > 0 and OS.is_process_running(r.pid):
				OS.kill(r.pid))


func stop_all() -> void:
	for rp in rooms.keys():
		close_room(rp)
		if rooms[rp].pid > 0 and OS.is_process_running(rooms[rp].pid):
			OS.kill(rooms[rp].pid)


func player_count() -> int:
	var n := 0
	for rp in rooms:
		n += int(rooms[rp].players)
	return n


func restart() -> void:
	if on_restart.is_valid():
		on_restart.call()
	else:
		get_tree().quit(3)   # the start script relaunches us


func _exit_tree() -> void:
	if watch_path != "":
		return   # restarting for an update: leave the lobbies running, the next manager adopts them
	for rp in rooms:
		if rooms[rp].pid > 0 and OS.is_process_running(rooms[rp].pid):
			OS.kill(rooms[rp].pid)
