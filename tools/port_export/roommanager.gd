extends RefCounted
## Golden cases: the room manager (scripts/directory.gd) and the pure helpers of the server app
## (scripts/server/panel.gd _dur/_vtext, scripts/server/os_tools.gd _private_rank).
## C#: port/core/RoomManager/*.cs; tests: port/tests/RoomManager/*Tests.cs.
##
## directory.gd is a Node that names the Net and Boot autoloads and opens sockets, so it does not compile under
## --script. This export builds ONE flat script from the REAL function sources (cut out by name, every line kept as
## written) plus small shims:
##   - `Net` is a fake that records log_line(); `OS.` inside the cut functions is swapped for a fake `_os.` that hands out
##     pids 1000, 1001, ... and records create_process / kill (is_process_running answers from the scenario);
##   - add_bug's `preload("res://scripts/bug_log.gd")` is swapped for a fake that counts and records lines in memory;
##   - add_log's clock is a fixed "12:00:00"; close_room's get_tree().create_timer(4.0) becomes _x_timer(4.0, ...), which
##     the scenario runner counts down like a SceneTreeTimer (time_left -= dt, fires at <= 0) AFTER each _process;
##   - _process runs as written with the UDP server / HTTP lines swapped out (packets are fed by the scenario instead,
##     each one through the real _handle with a fake PacketPeerUDP that records what is sent back).
## Every scenario op is followed by a snapshot: packets sent, Net lines, add_log entries, spawned commands, kills, the
## full rooms table, _room_list() and player_count(). Any function or line missing from the sources fails the export.

const DIR_SRC := "res://scripts/directory.gd"
const PANEL_SRC := "res://scripts/server/panel.gd"
const OSTools = preload("res://scripts/server/os_tools.gd")
const SRC := "scripts/directory.gd"

const FUNCS := ["add_log", "_process", "_send", "_handle", "add_bug", "_room_list", "_live_count", "_clean_name",
	"_create", "_ver_key", "is_newer", "_reap", "close_room", "stop_all", "player_count"]
const CONSTS := ["PROTO", "LOG_KEEP", "BEAT_TIMEOUT", "START_TIMEOUT", "PEER_TIMEOUT", "UPDATE_EVERY"]
const VARS := ["port", "port_lo", "port_hi", "max_rooms", "idle_exit", "peers", "rooms", "_clock", "_reap_t",
	"content_path", "content_info", "watch_path", "update_repo", "_update_t", "_upd_req", "_watch_mtime", "_watch_t",
	"logs", "log_file", "bug_file", "bug_count"]
const PANEL_FUNCS := ["_dur", "_vtext"]

const SHIMS := """
signal changed
signal log_added(source: String, line: String)
signal bug_added(report: Dictionary)


class FakeNet:
	var lines: Array = []
	func log_line(s: String) -> void:
		lines.append(s)


class FakeOS:
	var next_pid := 1000
	var fail_next := false
	var running := {}
	var spawned: Array = []
	var killed: Array = []
	func has_feature(_f: String) -> bool:
		return false
	func get_executable_path() -> String:
		return "/srv/smuckodome/SmuckoDome.x86_64"
	func create_process(exe: String, args: PackedStringArray) -> int:
		if fail_next:
			fail_next = false
			return -1
		var pid := next_pid
		next_pid += 1
		running[pid] = true
		spawned.append([pid, exe, Array(args)])
		return pid
	func is_process_running(pid: int) -> bool:
		return running.has(pid)
	func kill(pid: int) -> int:
		killed.append(pid)
		running.erase(pid)
		return OK


class FakeBugs:
	var file_path := "user://bug_reports.jsonl"
	var counts := {}
	var written: Array = []
	func count_lines(path: String) -> int:
		return int(counts.get(path, 0))
	func append_line(path: String, line: String) -> bool:
		written.append([path, line])
		return true


class FakePeer:
	var id := ""
	var ip := ""
	var out: Array = []
	func get_packet_ip() -> String:
		return ip
	func put_packet(b: PackedByteArray) -> int:
		out.append([id, b.get_string_from_utf8()])
		return OK


var Net = FakeNet.new()
var _os = FakeOS.new()
var _bugs = FakeBugs.new()
var _x_timers: Array = []
var _x_changed := 0
var server = null   # (the UDP server: packets come from the scenario)


func _check_update() -> void:   # (never reached: update_repo is "")
	pass


func restart() -> void:   # (never reached: watch_path is "")
	pass


## JSON.parse_string without the error print (port_export.sh fails on any ERROR line); same result.
static func _x_parse(text: String):
	var j := JSON.new()
	return j.data if j.parse(text) == OK else null


func _x_on_changed() -> void:
	_x_changed += 1


func _x_time() -> String:
	return "12:00:00"


func _x_timer(secs: float, f: Callable) -> void:
	_x_timers.append([secs, f])


func _x_fire(dt: float) -> void:
	var keep: Array = []
	var due: Array = []
	for t in _x_timers:
		t[0] -= dt
		if t[0] <= 0.0:
			due.append(t[1])
		else:
			keep.append(t)
	_x_timers = keep
	for f in due:
		f.call()
"""

var M: GDScript = null
var _err := ""


static func _func_src(src: String, fname: String) -> String:
	var lines := src.split("\n")
	for i in lines.size():
		if lines[i].begins_with("func %s(" % fname) or lines[i].begins_with("static func %s(" % fname):
			var out := PackedStringArray([lines[i]])
			var j := i + 1
			while j < lines.size() and (lines[j] == "" or lines[j].begins_with("\t")):
				out.append(lines[j])
				j += 1
			while out.size() > 1 and out[out.size() - 1].strip_edges() == "":
				out.remove_at(out.size() - 1)
			return "\n".join(out)
	return ""


static func _decl(src: String, kw: String, name: String) -> String:
	var re := RegEx.new()
	re.compile("(?m)^%s %s\\b.*$" % [kw, name])
	var m := re.search(src)
	return m.get_string() if m != null else ""


func _need(s: String, what: String) -> String:
	if s == "":
		_err += "missing %s; " % what
	return s


func _swap(s: String, a: String, b: String, what: String) -> String:
	if not a in s:
		_err += "no '%s' in %s; " % [a, what]
	return s.replace(a, b)


func _build() -> bool:
	var ds := FileAccess.get_file_as_string(DIR_SRC)
	var ps := FileAccess.get_file_as_string(PANEL_SRC)
	var parts := PackedStringArray(["extends RefCounted", SHIMS])
	for c in CONSTS:
		parts.append(_need(_decl(ds, "const", c), "directory.gd const " + c))
	for v in VARS:
		var d := _need(_decl(ds, "var", v), "directory.gd var " + v)
		parts.append(d.replace("TCPServer.new()", "null"))
	for f in FUNCS:
		var s := _need(_func_src(ds, f), "directory.gd func " + f)
		match f:
			"add_log":
				s = _swap(s, "Time.get_time_string_from_system()", "_x_time()", f)
			"_process":
				s = _swap(s, "server.poll()", "pass", f)
				s = _swap(s, "server.is_connection_available()", "false", f)
				s = _swap(s, "_http_tick()", "pass", f)
			"add_bug":
				s = _swap(s, "JSON.parse_string(line)", "_x_parse(line)", f)
				s = _swap(s, "const Bugs = preload(\"res://scripts/bug_log.gd\")", "var Bugs = _bugs", f)
			"_create":
				s = _swap(s, "OS.", "_os.", f)
				s = _swap(s, "p: PacketPeerUDP", "p", f)
			"_handle", "_send":
				s = _swap(s, "p: PacketPeerUDP", "p", f)
				if f == "_handle":   # (p is untyped now, so := can't infer the type)
					s = _swap(s, "var local := ", "var local: bool = ", f)
			"_reap", "stop_all":
				s = _swap(s, "OS.", "_os.", f)
			"close_room":
				s = _swap(s, "get_tree().create_timer(4.0).timeout.connect(func():", "_x_timer(4.0, func():", f)
				s = _swap(s, "OS.", "_os.", f)
		parts.append(s)
	for f in PANEL_FUNCS:
		parts.append(_need(_func_src(ps, f), "panel.gd func " + f))
	if _err != "":
		printerr("port_export roommanager: the sources changed shape: %s fix tools/port_export/roommanager.gd" % _err)
		return false
	var scr := GDScript.new()
	scr.source_code = "\n\n\n".join(parts) + "\n"
	if scr.reload() != OK:
		printerr("port_export roommanager: the composite directory script did not compile")
		return false
	M = scr
	return true


# ------------------------------------------------------------------ scenarios

func _new_dir(cfg: Dictionary):
	var d = M.new()
	for k in ["port", "port_lo", "port_hi", "max_rooms", "idle_exit", "content_path", "bug_file"]:
		if cfg.has(k):
			d.set(k, cfg[k])
	d.content_info = cfg.get("content_info", {"version": "dev"})
	if cfg.has("bug_counts"):
		d._bugs.counts = cfg["bug_counts"]
	d.changed.connect(d._x_on_changed)
	return d


func _rooms_snap(d) -> Array:
	var out: Array = []
	for rp in d.rooms:
		var r: Dictionary = d.rooms[rp]
		out.append({"port": rp, "name": r.name, "pid": r.pid, "locked": r.locked, "players": r.players, "max": r.max,
			"mode": r.mode, "last_beat": r.last_beat, "started": r.started, "ready": r.ready, "nonce": r.nonce,
			"names": r.get("names", []), "version": r.get("version", ""), "closing": r.get("closing", false)})
	return out


func _run(cfg: Dictionary, ops: Array) -> Dictionary:
	var d = _new_dir(cfg)
	var peers := {}
	var sent: Array = []
	var snaps: Array = []
	var n_net := 0
	var n_logs := 0
	var n_spawn := 0
	var n_kill := 0
	var n_bugs := 0
	var n_sent := 0
	for op in ops:
		match str(op[0]):
			"pkt":
				var who := str(op[1])
				if not peers.has(who):
					var p = d.FakePeer.new()
					p.id = who
					p.ip = who.substr(0, who.rfind(":")).trim_prefix("[").trim_suffix("]")
					p.out = sent
					peers[who] = p
				var msg = M._x_parse(str(op[2]))
				if msg is Dictionary:
					d._handle(peers[who], msg)
			"tick":
				for k in int(op[1]):
					d._process(float(op[2]))
					d._x_fire(float(op[2]))
			"exit":
				d._os.running.erase(int(op[1]))
			"fail_spawn":
				d._os.fail_next = true
			"close":
				d.close_room(int(op[1]))
			"stop_all":
				d.stop_all()
			"set":
				d.set(str(op[1]), op[2])
		var logs: Array = []
		for e in d.logs.slice(n_logs):
			logs.append([e[1], e[2]])
		snaps.append({"sent": sent.slice(n_sent), "net": d.Net.lines.slice(n_net), "logs": logs,
			"spawned": d._os.spawned.slice(n_spawn), "killed": d._os.killed.slice(n_kill),
			"bugs": d._bugs.written.slice(n_bugs), "rooms": _rooms_snap(d), "list": d._room_list(),
			"players": d.player_count(), "changed": d._x_changed, "bug_count": d.bug_count,
			"full": d._live_count() >= d.max_rooms})
		n_sent = sent.size()
		n_net = d.Net.lines.size()
		n_logs = d.logs.size()
		n_spawn = d._os.spawned.size()
		n_kill = d._os.killed.size()
		n_bugs = d._bugs.written.size()
	d._x_timers.clear()
	return {"snaps": snaps}


static func _beat(port: int, name: String, players: int, extra := {}) -> String:
	var b := {"op": "beat", "port": port, "name": name, "players": players, "names": [], "max": 12, "mode": "THE YARD",
		"locked": false, "version": "1.2.3"}
	for i in players:
		b.names.append("P%d" % (i + 1))
	b.merge(extra, true)
	return JSON.stringify(b)


static func _mk(name: String, pw: String, nonce: String) -> String:
	return JSON.stringify({"op": "create", "name": name, "pass": pw, "nonce": nonce})


const C := "10.0.0.5:40000"
const C2 := "203.0.113.9:51000"
const L := "127.0.0.1:50001"
const L6 := "[::1]:50002"


func _scenarios() -> Array:
	var cfg := {"port": 7884, "port_lo": 7885, "port_hi": 7889, "max_rooms": 5, "idle_exit": 300}
	var s: Array = []
	s.append({"id": "create, retry, ready, list", "cfg": cfg, "ops": [
		["pkt", C, "{\"op\":\"list\"}"],
		["pkt", C, _mk("Fun Room", "", "n1")],
		["pkt", C, _mk("Fun Room", "", "n1")],
		["tick", 4, 0.25],
		["pkt", L, _beat(7885, "Fun Room", 0)],
		["pkt", C, _mk("Fun Room", "", "n1")],
		["pkt", C, "{\"op\":\"list\"}"],
		["pkt", L, _beat(7885, "Fun Room", 3, {"mode": "SPRINKLER JUMP", "version": "1.2.4"})],
		["pkt", C2, "{\"op\":\"list\"}"],
		["tick", 3, 0.5]]})
	s.append({"id": "names, passwords, duplicates", "cfg": cfg, "ops": [
		["pkt", C, _mk("  \tHello\"World\\\b\f  ", "secret", "a")],
		["pkt", C, _mk("helloworld", "", "b")],
		["pkt", C, _mk("", "", "c")],
		["pkt", C, _mk("", "", "d")],
		["pkt", C, _mk("ROOM 3", "", "e")],
		["pkt", C, _mk("A name that is far too long for the list, really", "0123456789012345678901234567890123456789", "f")],
		["pkt", C, JSON.stringify({"op": "create", "name": 42, "pass": 7, "nonce": 9})],
		["pkt", C, _mk("Ünïcödé 🎉 room", "", "")],
		["pkt", C, _mk("Ünïcödé 🎉 room", "", "")],
		["tick", 1, 0.5]]})
	s.append({"id": "full and no free ports", "cfg": {"port": 7884, "port_lo": 7885, "port_hi": 7886, "max_rooms": 2, "idle_exit": 60}, "ops": [
		["pkt", C, _mk("one", "", "1")],
		["pkt", C, _mk("two", "", "2")],
		["pkt", C, _mk("three", "", "3")],
		["pkt", C, "{\"op\":\"list\"}"],
		["set", "max_rooms", 9],
		["pkt", C, _mk("four", "", "4")],
		["exit", 1000],
		["tick", 1, 0.1],
		["pkt", C, _mk("five", "", "5")],
		["fail_spawn"],
		["exit", 1001],
		["tick", 2, 0.6],
		["pkt", C, _mk("six", "", "6")],
		["pkt", C, _mk("six", "", "6")]]})
	s.append({"id": "reap: closed, silent, never started", "cfg": cfg, "ops": [
		["pkt", C, _mk("quits", "", "q")],
		["pkt", C, _mk("hangs", "", "h")],
		["pkt", C, _mk("never", "", "v")],
		["tick", 2, 0.5],
		["pkt", L, _beat(7885, "quits", 1)],
		["pkt", L, _beat(7886, "hangs", 2)],
		["tick", 4, 1.0],
		["exit", 1000],
		["tick", 2, 0.5],
		["tick", 12, 1.0],
		["pkt", L, _beat(7886, "hangs", 2)],
		["tick", 16, 1.0],
		["tick", 10, 1.0],
		["pkt", C, "{\"op\":\"list\"}"]]})
	s.append({"id": "adopt after restart", "cfg": cfg, "ops": [
		["pkt", L, _beat(7887, "Old Room", 2, {"locked": true})],
		["pkt", L, _beat(7887, "Old Room", 4)],
		["pkt", L6, _beat(7888, "Six", 0)],
		["pkt", "::ffff:127.0.0.1:5", _beat(7889, "Mapped", 0)],
		["pkt", C, _beat(7886, "Remote", 1)],
		["pkt", L, _beat(9000, "Out of range", 1)],
		["pkt", L, _beat(7884, "Manager port", 1)],
		["pkt", C, _mk("new", "", "z")],
		["pkt", C, "{\"op\":\"list\"}"],
		["tick", 20, 1.0],
		["pkt", C, "{\"op\":\"list\"}"]]})
	s.append({"id": "close room (spawned and adopted)", "cfg": cfg, "ops": [
		["pkt", C, _mk("Busy", "pw", "b1")],
		["pkt", L, _beat(7885, "Busy", 2)],
		["pkt", L, _beat(7887, "Adopted", 1)],
		["close", 7885],
		["close", 7887],
		["close", 7999],
		["pkt", L, _beat(7885, "Busy", 2)],
		["pkt", L, _beat(7887, "Adopted", 1)],
		["tick", 3, 1.0],
		["tick", 2, 1.0],
		["tick", 2, 1.0]]})
	s.append({"id": "close room that exits by itself", "cfg": cfg, "ops": [
		["pkt", C, _mk("Polite", "", "p1")],
		["pkt", L, _beat(7885, "Polite", 0)],
		["close", 7885],
		["pkt", L, _beat(7885, "Polite", 0)],
		["exit", 1000],
		["tick", 5, 1.0]]})
	s.append({"id": "logs and bugs", "cfg": {"port": 7884, "port_lo": 7885, "port_hi": 7889, "max_rooms": 5, "idle_exit": 300,
			"bug_file": "/srv/bugs.jsonl", "bug_counts": {"/srv/bugs.jsonl": 7}}, "ops": [
		["pkt", C, _mk("Buggy", "", "x")],
		["pkt", L, "{\"op\":\"log\",\"port\":7885,\"line\":\"Player one joined\"}"],
		["pkt", C, "{\"op\":\"log\",\"port\":7885,\"line\":\"spoofed\"}"],
		["pkt", L, "{\"op\":\"log\",\"port\":7889,\"line\":\"no such room\"}"],
		["pkt", L, JSON.stringify({"op": "bug", "port": 7885, "tag": "7885-1", "line": JSON.stringify({"player": "Smucko",
			"category": "Stuck", "details": "fell through the floor\nsecond line", "peer": 5, "time": "2026-12-09T10:00:00",
			"pos": [1.5, 2, -3.25]})})],
		["pkt", L, JSON.stringify({"op": "bug", "port": 7885, "tag": "7885-2", "line": JSON.stringify({"category": "Other",
			"details": "x".repeat(120), "unstuck": {"mode": "fire"}})})],
		["pkt", L, JSON.stringify({"op": "bug", "port": 7885, "tag": "7885-3", "line": "not json"})],
		["pkt", L, JSON.stringify({"op": "bug", "port": 7885, "tag": 3, "line": "[1,2]"})],
		["pkt", C, JSON.stringify({"op": "bug", "port": 7885, "tag": "c", "line": "{}"})],
		["pkt", L, JSON.stringify({"op": "bug", "port": 7885, "line": "{\"player\":12}"})]]})
	s.append({"id": "bugs with no bug file", "cfg": {"port": 7884, "port_lo": 7885, "port_hi": 7889, "max_rooms": 5, "idle_exit": 300,
			"bug_counts": {"user://bug_reports.jsonl": 2}}, "ops": [
		["pkt", C, _mk("R", "", "x")],
		["pkt", L, JSON.stringify({"op": "bug", "port": 7885, "tag": "t", "line": "{\"player\":\"A\",\"category\":\"Bug\"}"})],
		["pkt", L, JSON.stringify({"op": "bug", "port": 7885, "tag": "u", "line": "{\"player\":\"B\",\"category\":\"Bug\",\"n\":99,\"room\":\"fake\"}"})]]})
	s.append({"id": "junk packets", "cfg": cfg, "ops": [
		["pkt", C, "not json"],
		["pkt", C, "[1,2,3]"],
		["pkt", C, "{}"],
		["pkt", C, "{\"op\":\"nope\"}"],
		["pkt", C, "{\"op\":7}"],
		["pkt", C, "{\"op\":\"create\"}"],
		["pkt", C, "{\"op\":\"create\"}"],
		["pkt", L, "{\"op\":\"beat\"}"],
		["pkt", L, "{\"op\":\"beat\",\"port\":\"7886\",\"players\":\"3\",\"max\":8.9,\"mode\":5,\"name\":\"str port\"}"],
		["pkt", L, "{\"op\":\"beat\",\"port\":7885.7,\"players\":2.9,\"locked\":true}"],
		["pkt", C, "{\"op\":\"list\",\"extra\":[1]}"]]})
	s.append({"id": "stop all", "cfg": cfg, "ops": [
		["pkt", C, _mk("a", "", "1")],
		["pkt", C, _mk("b", "", "2")],
		["pkt", L, _beat(7887, "adopted", 1)],
		["pkt", L, _beat(7885, "a", 1)],
		["stop_all"],
		["tick", 5, 1.0]]})
	# Seeded random traffic: creates, beats, logs, lists, exits, closes and clock steps.
	var g := RandomNumberGenerator.new()
	g.seed = 7884
	for k in 8:
		var ops: Array = []
		var names := ["Alpha", "beta", "Gamma 2", "gamma 10", "Delta", "alpha", "Room 3", "zed", "Ω mega", "x"]
		for i in 70:
			var r := g.randi_range(0, 99)
			var rp := g.randi_range(7884, 7890)
			if r < 22:
				ops.append(["pkt", [C, C2, "192.168.1.4:1"][g.randi_range(0, 2)],
					_mk(names[g.randi_range(0, names.size() - 1)], "" if g.randf() < 0.7 else "pw", "n%d" % g.randi_range(0, 12))])
			elif r < 50:
				ops.append(["pkt", L if g.randf() < 0.9 else C, _beat(rp, names[g.randi_range(0, names.size() - 1)], g.randi_range(0, 6),
					{"locked": g.randf() < 0.2, "mode": ["THE YARD", "FIRE", "PROP HUNT"][g.randi_range(0, 2)]})])
			elif r < 58:
				ops.append(["pkt", C, "{\"op\":\"list\"}"])
			elif r < 62:
				ops.append(["pkt", L, JSON.stringify({"op": "log", "port": rp, "line": "line %d" % i})])
			elif r < 70:
				ops.append(["exit", g.randi_range(1000, 1012)])
			elif r < 74:
				ops.append(["close", rp])
			elif r < 76:
				ops.append(["fail_spawn"])
			else:
				ops.append(["tick", g.randi_range(1, 8), [0.25, 0.5, 1.0, 2.0][g.randi_range(0, 3)]])
		s.append({"id": "random #%d" % k, "cfg": {"port": 7884, "port_lo": 7885, "port_hi": 7889, "max_rooms": 4, "idle_exit": 120}, "ops": ops})
	return s


func run(w) -> void:
	if not _build():
		return
	var items: Array = []
	for sc in _scenarios():
		items.append({"id": sc.id, "in": {"cfg": sc.cfg, "ops": sc.ops}, "out": _run(sc.cfg, sc.ops)})
	w.write_case("protocol", SRC, items)

	# versions: _ver_key and is_newer
	var vs := ["1.2.3", "1.2.3-dev.abc", "1.2.2", "v1.2.3", " 1.2.3 ", "1.2.3+build5", "1.2.3-rc1+meta", "dev", "",
		"2026.11.27-2212-abc", "999.0.0", "1000.0.0", "0.0.0", "0.11.0", "0.9.3", "0.10.3", "1.2", "1.2.3.4", "a.b.c",
		"01.02.03", "-1.2.3", "1.-2.3", "+1.2.3", "1.2.3-", "V1.2.3", "vv1.2.3", "0.23.1", "0.23.10", "1.2.x", "1..3"]
	var vitems: Array = []
	for a in vs:
		var cmp: Array = []
		for b in vs:
			cmp.append(M.is_newer(a, b))
		vitems.append({"id": "ver '%s'" % a, "in": {"v": a, "others": vs}, "out": {"key": M._ver_key(a), "newer": cmp}})
	w.write_case("versions", SRC, vitems)

	# names: _clean_name and String.naturalnocasecmp_to (the room list order)
	var d = M.new()
	var ns := ["Room 1", "room 2", "Room 10", "room 9", "ROOM 09", "Alpha", "alpha", "ALPHA", "Beta", "_under", "[brack",
		"Zed", "zed", "éclair", "Éclair", "Ω mega", "ω mega", "a2b", "a10b", "a2", "a", "", "10", "9", "009", ".hidden",
		"..dots", "a.b", "x y", "x  y", "🎉 party", "Ünïcödé", "straße", "STRASSE", "a0001", "a1", "a01b", "Ñandu", "nandu"]
	var nitems: Array = []
	for a in ns:
		var cmp: Array = []
		for b in ns:
			cmp.append(a.naturalnocasecmp_to(b))
		nitems.append({"id": "natural '%s'" % a, "in": {"a": a, "others": ns}, "out": {"cmp": cmp}})
	w.write_case("natural", "scripts/directory.gd (_room_list sort: String.naturalnocasecmp_to)", nitems)
	var raw := ["Fun Room", "  spaced  ", "\ttabbed\n", "quo\"te", "back\\slash", "ctl\u0001\u001fchars", "del\u007f",
		"x".repeat(30), "Ünïcödé 🎉 room with a long tail", "🎉".repeat(30), "", "   ", " nbsp ", "a​b",
		"line\nbreak", "日本語の部屋の名前はとても長いですね本当に長い"]
	var citems: Array = []
	for t in raw:
		# (inputs as code points: Godot writes control characters raw, and strict JSON readers refuse them)
		var cps: Array = []
		for c in t:
			cps.append(c.unicode_at(0))
		citems.append({"id": "clean #%d" % citems.size(), "in": {"cps": cps}, "out": {"clean": d._clean_name(t)}})
	w.write_case("clean_name", SRC, citems)

	# panel.gd _dur / _vtext, os_tools.gd _private_rank
	var pitems: Array = []
	for secs in [0, 1, 59, 60, 61, 119, 3599, 3600, 3661, 7322, 86399, 86400, 90061, 1000000, -5]:
		pitems.append({"id": "dur %d" % secs, "in": {"kind": "dur", "x": secs}, "out": {"text": d._dur(secs)}})
	for v in ["", "1.2.3", "0.11.0", "dev", "v1.2.3", "2026.11.27", "x1"]:
		pitems.append({"id": "vtext '%s'" % v, "in": {"kind": "vtext", "x": v}, "out": {"text": d._vtext(v)}})
	for a in ["192.168.1.4", "10.0.0.1", "172.16.0.1", "172.31.255.255", "172.15.0.1", "172.32.0.1", "8.8.8.8",
		"127.0.0.1", "fe80::1", "172.x.0.1", "192.168.", "100.64.0.1"]:
		pitems.append({"id": "rank %s" % a, "in": {"kind": "rank", "x": a}, "out": {"rank": OSTools._private_rank(a)}})
	w.write_case("panel", "scripts/server/panel.gd, scripts/server/os_tools.gd", pitems)
