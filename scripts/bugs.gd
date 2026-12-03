extends Node
## Bug reports + UNSTUCK. Lives at /root/Main/Game/Bugs on every peer (like Chat and Voice).
##
## Bug report (pause menu > Report a bug, or F8): a category, the player's text and an "attached info"
## block the client collects (where you are, camera, ping, your last log lines and errors). The server
## checks it (size, types, rate), adds its own view (your body as the server sees it, the mode's summary,
## its last log lines) and appends ONE JSON line per report to user://bug_reports.jsonl. A lobby run by
## the room manager forwards it to the manager instead (loopback UDP, like its log lines), which writes it
## there and next to server.log on the server app (scripts/directory.gd, panel.gd "Bug reports" page).
## The client keeps its own copy in user://my_bug_reports.jsonl. Nothing goes to any outside service.
##
## UNSTUCK (pause menu): the server asks the mode where you belong (mode.gd unstuck_point / unstuck_allowed
## / unstuck), drops what you hold, frees you from whoever holds you, clears your knock-out and puts you
## there. Your camera goes back to the normal one. Every unstuck files a "Stuck (auto)" report with the
## situation from before the teleport; a toast then offers to add a note (F8).

const BugLog = preload("res://scripts/bug_log.gd")
const Registry = preload("res://scripts/registry.gd")
const LobbyMode = preload("res://scripts/modes/lobby.gd")
const Casino = preload("res://scripts/lobby/casino.gd")

const MAX_TEXT := 2000
const MAX_RPC_BYTES := 24000      # what a client may send us (var_to_bytes of the whole report)
const MAX_LINE_BYTES := 32000     # one written JSON line, most (fits one loopback UDP packet to the manager)
const REPORT_GAP := 30.0          # seconds between a player's reports
const UNSTUCK_GAP := 20.0         # seconds between a player's unstucks
const MAX_PER_PEER := 30          # reports a connection can file, ever
const LOG_LINES := 30
const AUTO_CAT := "Stuck (auto)"
const FIXED := ["Lobby", "Casino (general)", "Controls / Camera", "Physics / Grabbing / Throwing", "Voice / Chat",
	"UI / Menus", "Performance / Lag", "Other"]

static var my_path := "user://my_bug_reports.jsonl"   # the client's own copies

var game
var lab = null
# server
var _last_report := {}    # peer -> msec of their last report
var _count := {}          # peer -> reports filed
var _last_unstuck := {}   # peer -> msec of their last unstuck
var _n := -1              # reports in our file (when we write it ourselves)
var _udp: PacketPeerUDP = null
var _pending := {}        # tag -> [Callable(n), msec sent, report]
var _tag := 0
var stats := {"written": 0, "forwarded": 0, "rejected": {}}
var forward_port := 0     # labs: forward to a manager on this local port as if we were a managed lobby
# client
var follow_up := {}       # the last auto report: {"n", "cat", "ctx", "until"} (the "add a note?" toast)

signal report_result(ok: bool, n: int, msg: String)   # client: the server's answer
signal unstuck_result(d: Dictionary)


func _ready() -> void:
	if Net.lab.begins_with("bugreport_") or Net.lab.begins_with("unstuck") or Net.lab.begins_with("netswitch"):
		lab = load("res://scripts/bugs_lab.gd").new()
		lab.name = "Lab"
		lab.bugs = self
		lab.game = game
		add_child(lab)


func _process(_dt: float) -> void:
	if _udp == null:
		return
	while _udp.get_available_packet_count() > 0:
		var msg = JSON.parse_string(_udp.get_packet().get_string_from_utf8())
		if msg is Dictionary and str(msg.get("op", "")) == "bug_ok" and _pending.has(str(msg.get("tag", ""))):
			var e: Array = _pending[str(msg.tag)]
			_pending.erase(str(msg.tag))
			stats.forwarded += 1
			e[0].call(int(msg.get("n", 0)))
	# The manager didn't answer (not running?): write it ourselves so nothing is lost.
	for tag in _pending.keys():
		var e: Array = _pending[tag]
		if Time.get_ticks_msec() - int(e[1]) > 4000:
			_pending.erase(tag)
			e[0].call(_write_local(e[2]))


# ------------------------------------------------------------------ categories (same list on every peer)

static func _pretty(s: String) -> String:
	var out := ""
	for i in s.length():
		if i > 0 and s[i] == s[i].to_upper() and s[i] != s[i].to_lower() and s[i - 1] == s[i - 1].to_lower():
			out += " "
		out += s[i]
	return out


static func casino_tables() -> Array:
	var out: Array = []
	for t in Casino.TABLES:
		out.append(_pretty(str(t[0])))
	return out


static func game_names() -> Dictionary:
	var out := {}   # mode id -> display name
	for g in LobbyMode.GAMES + Registry.game_rows():
		out[str(g[0])] = str(g[1])
	return out


## Every category, in dropdown order (without the "where I am" line on top).
static func categories() -> Array:
	var out: Array = ["Lobby", "Casino (general)"]
	for t in casino_tables():
		out.append("Casino: " + t)
	var names := game_names()
	var ids := names.keys()
	ids.sort_custom(func(a, b): return str(names[a]) < str(names[b]))
	for id in ids:
		out.append(game_label(str(id)))
	for f in FIXED.slice(2):
		out.append(f)
	return out


static func game_label(id: String) -> String:
	var names := game_names()
	if not names.has(id):
		return "Other"
	var nm := str(names[id])
	return "Game: " + (nm.capitalize() if nm == nm.to_upper() else nm)


static func valid_category(c: String) -> bool:
	return c == AUTO_CAT or categories().has(c)


# ------------------------------------------------------------------ client: what's my situation?

func _me():
	return game.players_by_peer.get(multiplayer.get_unique_id())


func _casino():
	return game.mode.get("casino") if game.mode != null and game.mode_id == "lobby" else null


## The category for where I am right now (preselected in the dropdown).
func where_category() -> String:
	if game.mode_id == "lobby":
		var c = _casino()
		if c != null and bool(c.me.get("in", false)):
			var seat: Array = c.me.get("seat", [])
			if not seat.is_empty() and c.tables.has(str(seat[0])):
				return "Casino: " + _pretty(str(c.tables[str(seat[0])].name))
			return "Casino (general)"
		return "Lobby"
	return game_label(game.mode_id)


func ping_ms() -> int:
	var ep = multiplayer.multiplayer_peer
	if multiplayer.is_server() or not (ep is ENetMultiplayerPeer):
		return 0
	var sp: ENetPacketPeer = ep.get_peer(1)
	return int(sp.get_statistic(ENetPacketPeer.PEER_ROUND_TRIP_TIME)) if sp != null else -1


static func _v(v: Vector3) -> Array:
	return [snappedf(v.x, 0.01), snappedf(v.y, 0.01), snappedf(v.z, 0.01)]


## The attached info: everything this client knows about its situation.
func client_context() -> Dictionary:
	var d := {"version": Boot.content_version(), "mode": game.mode_id, "where": where_category(),
		"os": OS.get_name(), "window": [get_window().size.x, get_window().size.y] if get_window() != null else [0, 0],
		"ping_ms": ping_ms(), "fps": int(Engine.get_frames_per_second()), "host": multiplayer.is_server(),
		"spectating": Net.spectating, "room": Net.room_name}
	if game.mode != null:
		d["mode_title"] = str(game.mode.title)
	var me = _me()
	if me != null and is_instance_valid(me):
		var fl: int = int(me.net_flags)
		d["pos"] = _v(me.global_position)
		d["holding"] = bool(fl & 1)
		d["held_eid"] = fl >> 8 if fl & 1 else 0
		d["knocked"] = bool(fl & 2)
		d["eliminated"] = bool(fl & 8)
		d["in_vehicle"] = bool(fl & 16)
	else:
		d["pos"] = null
	var c = _casino()
	if c != null:
		d["casino"] = {"in": bool(c.me.get("in", false)), "seat": c.me.get("seat", []), "chips": int(c.me.get("chips", -1))}
	var rig = game.rig
	if rig != null:
		d["camera"] = {"pitch": snappedf(float(rig.pitch), 0.1), "yaw": snappedf(float(rig.yaw), 0.01), "dist": snappedf(float(rig.dist), 0.1),
			"override": rig.override_xf != null, "watch_peer": int(rig.watch_peer)}
	d["log"] = BugLog.recent(LOG_LINES)
	d["errors"] = BugLog.errors(10)
	return d


# ------------------------------------------------------------------ client: send

## Send a report. follow_n > 0: it's a note on that earlier (auto) report.
func send_report(category: String, text: String, ctx: Dictionary, follow_n := 0) -> void:
	var d := {"cat": category, "text": text.substr(0, MAX_TEXT), "ctx": ctx, "re": follow_n}
	_keep_mine(d, 0)
	if multiplayer.is_server():
		_receive(multiplayer.get_unique_id(), d)
	else:
		_s_report.rpc_id(1, d)


## Unstuck me (the pause menu button).
func request_unstuck() -> void:
	var ctx := client_context()
	if multiplayer.is_server():
		_unstuck(multiplayer.get_unique_id(), ctx)
	else:
		_s_unstuck.rpc_id(1, ctx)


func _keep_mine(d: Dictionary, n: int) -> void:
	var f := FileAccess.open(my_path, FileAccess.READ_WRITE) if FileAccess.file_exists(my_path) else FileAccess.open(my_path, FileAccess.WRITE)
	if f == null:
		return
	f.seek_end()
	var row := {"time": Time.get_datetime_string_from_system(), "n": n, "cat": d.get("cat", ""), "text": d.get("text", ""),
		"re": d.get("re", 0), "ctx": d.get("ctx", {})}
	f.store_line(JSON.stringify(row))
	f.close()


@rpc("authority", "call_remote", "reliable")
func _c_report(ok: bool, n: int, msg: String) -> void:
	_report_done(ok, n, msg)


func _report_done(ok: bool, n: int, msg: String) -> void:
	if ok:
		follow_up = {}
	report_result.emit(ok, n, msg)
	if game.hud != null and game.hud.has_method("bug_toast"):
		game.hud.bug_toast(("Thanks! Report #%d sent." % n) if ok else msg, false)


@rpc("authority", "call_remote", "reliable")
func _c_unstuck(d: Dictionary) -> void:
	_unstuck_done(d)


func _unstuck_done(d: Dictionary) -> void:
	if bool(d.get("ok", false)):
		if game.rig != null:
			game.rig.override_xf = null   # back to the normal camera
		follow_up = {"n": int(d.get("n", 0)), "cat": str(d.get("where", "")), "ctx": d.get("ctx", {}),
			"until": Time.get_ticks_msec() + 60000}
	unstuck_result.emit(d)
	if game.hud != null and game.hud.has_method("bug_toast"):
		if bool(d.get("ok", false)):
			game.hud.bug_toast("Unstuck! Report #%d was sent. Add a note?" % int(d.get("n", 0)), true)
		else:
			game.hud.bug_toast(str(d.get("why", "Can't unstuck right now.")), false)


## The pending "add a note?" for the last unstuck (empty if none or it's too old).
func pending_follow_up() -> Dictionary:
	if follow_up.is_empty() or Time.get_ticks_msec() > int(follow_up.get("until", 0)):
		return {}
	return follow_up


# ------------------------------------------------------------------ server: receive + check

@rpc("any_peer", "call_remote", "reliable")
func _s_report(d) -> void:
	if multiplayer.is_server():
		_receive(multiplayer.get_remote_sender_id(), d)


@rpc("any_peer", "call_remote", "reliable")
func _s_unstuck(ctx) -> void:
	if multiplayer.is_server():
		_unstuck(multiplayer.get_remote_sender_id(), ctx)


func _answer(pid: int, ok: bool, n: int, msg: String) -> void:
	if pid == multiplayer.get_unique_id():
		_report_done(ok, n, msg)
	elif multiplayer.get_peers().has(pid):
		_c_report.rpc_id(pid, ok, n, msg)


func _reject(pid: int, why: String, msg: String) -> void:
	stats.rejected[why] = int(stats.rejected.get(why, 0)) + 1
	Net.log_line("Bug report from peer %d refused (%s)" % [pid, why])
	_answer(pid, false, 0, msg)


## Server: a report from a player (pid). Returns "" or why it was refused (labs read it).
func _receive(pid: int, d) -> String:
	if not (Net.players.has(pid) or Net.spectators.has(pid)):
		return "unknown"
	if not (d is Dictionary):
		_reject(pid, "malformed", "That report didn't make sense to the server.")
		return "malformed"
	if var_to_bytes(d).size() > MAX_RPC_BYTES:
		_reject(pid, "too_big", "That report is too big.")
		return "too_big"
	if not (d.get("cat") is String) or not (d.get("text") is String) or not (d.get("ctx", {}) is Dictionary) or not (d.get("re", 0) is int):
		_reject(pid, "malformed", "That report didn't make sense to the server.")
		return "malformed"
	var cat: String = d.cat
	if cat == AUTO_CAT or not valid_category(cat):
		_reject(pid, "bad_category", "Pick a category for the report.")
		return "bad_category"
	var text := clean_text(d.text, MAX_TEXT)
	var now := Time.get_ticks_msec()
	if _last_report.has(pid) and now - int(_last_report[pid]) < REPORT_GAP * 1000.0:
		_reject(pid, "rate", "One report every %d s, please (%d s to go)." % [int(REPORT_GAP), ceili(REPORT_GAP - (now - int(_last_report[pid])) / 1000.0)])
		return "rate"
	if int(_count.get(pid, 0)) >= MAX_PER_PEER:
		_reject(pid, "too_many", "That's a lot of reports! Thanks, the server has enough for now.")
		return "too_many"
	_last_report[pid] = now
	_count[pid] = int(_count.get(pid, 0)) + 1
	var rep := _report(pid, "manual" if int(d.re) <= 0 else "note", cat, text, clean_value(d.get("ctx", {}), 0))
	if int(d.re) > 0:
		rep["re"] = int(d.re)
	deliver(rep, func(n: int): _answer(pid, true, n, ""))
	return ""


## Control characters and bidi tricks out, length capped. Newlines and tabs stay.
static func clean_text(s: String, cap: int) -> String:
	var out := ""
	for ch in s.substr(0, cap * 2):
		var c := ch.unicode_at(0)
		if c == 10 or c == 9 or (c >= 32 and c != 127 and not (c >= 0x200B and c <= 0x200F) and not (c >= 0x202A and c <= 0x202E) and not (c >= 0x2066 and c <= 0x2069)):
			out += ch
	return out.strip_edges().substr(0, cap)


## Whatever the client attached, made JSON-safe and small: strings capped, at most 3 levels deep,
## 40 keys / 40 items per level.
static func clean_value(v, depth: int):
	if v == null or v is bool or v is int:
		return v
	if v is float:
		return v if is_finite(v) else 0.0
	if v is String or v is StringName:
		return clean_text(str(v), 400)
	if v is Vector2 or v is Vector3:
		return clean_value(Array([v.x, v.y] if v is Vector2 else [v.x, v.y, v.z]), depth)
	if depth >= 3:
		return null
	if v is Array:
		var a: Array = []
		for x in v.slice(0, 40):
			a.append(clean_value(x, depth + 1))
		return a
	if v is Dictionary:
		var o := {}
		for k in v.keys().slice(0, 40):
			o[clean_text(str(k), 40)] = clean_value(v[k], depth + 1)
		return o
	return null


# ------------------------------------------------------------------ server: build + deliver

## The server's own view of a player right now.
func server_view(pid: int) -> Dictionary:
	var d := {"state": str(game.get("_state")), "mode": game.mode_id, "players": Net.players.size()}
	var m = game.mode
	if m != null:
		d["mode_title"] = str(m.title)
		d["time_left"] = snappedf(float(m.time_left), 0.1)
		for k in ["round_n", "phase", "countdown"]:
			if m.get(k) != null:
				d[k] = m.get(k)
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p):
		d["pos"] = _v(p.global_position)
		d["vel"] = _v(p.linear_velocity)
		d["speed"] = snappedf(p.linear_velocity.length(), 0.01)
		d["on_floor"] = p._ground() != null
		d["knocked"] = snappedf(float(p.knocked), 0.01)
		d["eliminated"] = bool(p.eliminated)
		d["team"] = int(p.team)
		d["frozen"] = bool(p.freeze)
		var t = p.grab_target
		d["holding"] = _thing(t) if is_instance_valid(t) else ""
		var by: Array = []
		for o in game.players_by_peer.values():
			if is_instance_valid(o) and o != p and o.grab_target == p:
				by.append(str(o.pname))
		d["held_by"] = by
		d["vehicle"] = str(p.vehicle.kind) if p.vehicle != null and is_instance_valid(p.vehicle) else ""
		if m != null:
			if m.has_method("debug_summary"):
				d["summary"] = str(m.debug_summary(p)).substr(0, 600)
			var c = m.get("casino") if game.mode_id == "lobby" else null
			if c != null:
				d["casino"] = {"in": c.is_inside(p), "seat": c.seat_of(p)}
			if m.scores.has(pid):
				d["score"] = m.scores[pid]
			if m.lives.has(pid):
				d["lives"] = m.lives[pid]
	else:
		d["pos"] = null
	return d


static func _thing(t) -> String:
	if t == null or not is_instance_valid(t):
		return ""
	if t.has_meta("is_player"):
		return "player " + str(t.pname)
	var nm = t.get("pname")
	return "%s #%d" % [str(nm) if nm != null and str(nm) != "" else t.get_class(), int(t.get("eid")) if t.get("eid") != null else 0]


func _report(pid: int, kind: String, cat: String, text: String, ctx) -> Dictionary:
	var info: Dictionary = Net.players.get(pid, Net.spectators.get(pid, {}))
	return {"time": Time.get_datetime_string_from_system(), "unix": int(Time.get_unix_time_from_system()),
		"room": Net.room_name if Net.room_name != "" else ("host" if not Net.dedicated else "server"),
		"version": Boot.content_version(), "player": str(info.get("name", "?")), "peer": pid, "kind": kind,
		"category": cat, "details": text, "client": ctx if ctx is Dictionary else {}, "server": server_view(pid),
		"server_log": BugLog.recent(LOG_LINES)}


## One JSON line, made to fit MAX_LINE_BYTES (logs get shortened first).
static func to_line(rep: Dictionary) -> String:
	var line := JSON.stringify(rep)
	var cut := 0
	while line.to_utf8_buffer().size() > MAX_LINE_BYTES and cut < 6:
		cut += 1
		for holder in [rep, rep.get("client", {})]:
			for k in ["server_log", "log"]:
				if holder is Dictionary and holder.get(k) is Array:
					var a: Array = holder[k]
					holder[k] = a.slice(a.size() / 2)
		if cut >= 4 and rep.get("client") is Dictionary:
			rep.client = {"trimmed": true, "where": rep.client.get("where", "")}
		line = JSON.stringify(rep)
	return line


## Write (or forward to the room manager) and call done(n) with the report's number.
func deliver(rep: Dictionary, done: Callable) -> void:
	var mgr := forward_port if forward_port > 0 else (Net.dir_port if Net.dedicated and Net._port > 0 else 0)
	if mgr > 0:
		if _udp == null:
			_udp = PacketPeerUDP.new()
			_udp.connect_to_host("127.0.0.1", mgr)
		_tag += 1
		var tag := "%d-%d" % [Net._port, _tag]
		var line := to_line(rep)
		_pending[tag] = [done, Time.get_ticks_msec(), rep]
		_udp.put_packet(JSON.stringify({"op": "bug", "port": Net._port, "tag": tag, "line": line}).to_utf8_buffer())
		Net.log_line("Bug report from %s (%s): forwarded to the server app" % [rep.player, rep.category])
		return
	var n := _write_local(rep)
	done.call(n)


func _write_local(rep: Dictionary) -> int:
	if _n < 0:
		_n = BugLog.count_lines(BugLog.file_path)
	_n += 1
	rep["n"] = _n
	BugLog.append_line(BugLog.file_path, to_line(rep))
	stats.written += 1
	Net.log_line("Bug report #%d from %s: %s  %s" % [_n, rep.player, rep.category, str(rep.details).get_slice("\n", 0).substr(0, 80)])
	return _n


# ------------------------------------------------------------------ server: unstuck

func _unstuck_answer(pid: int, d: Dictionary) -> void:
	if pid == multiplayer.get_unique_id():
		_unstuck_done(d)
	elif multiplayer.get_peers().has(pid):
		_c_unstuck.rpc_id(pid, d)


## Server: unstuck player pid. Returns "" or why not (labs read it).
func _unstuck(pid: int, ctx) -> String:
	var why := unstuck_refusal(pid)
	if why != "":
		_unstuck_answer(pid, {"ok": false, "why": why})
		return why
	var p = game.players_by_peer[pid]
	_last_unstuck[pid] = Time.get_ticks_msec()
	var before := server_view(pid)
	var to: Vector3 = game.mode.unstuck_point(p)
	free_player(p)
	game.mode.unstuck(p, to)
	# Where you really are now (a kart reset works out its own spot on the track).
	if p.vehicle != null and is_instance_valid(p.vehicle):
		to = p.vehicle.global_position
	elif p.global_position.distance_to(to) > 0.5:
		to = p.global_position
	Net.log_line("UNSTUCK %s in %s: %s -> %s" % [p.pname, game.mode_id, str(before.get("pos")), str(_v(to))])
	var c: Dictionary = clean_value(ctx, 0) if ctx is Dictionary else {}
	var where := str(c.get("where", ""))
	if not valid_category(where) or where == AUTO_CAT:
		where = game_label(game.mode_id) if game.mode_id != "lobby" else "Lobby"
	var rep := _report(pid, "auto", AUTO_CAT, "", c)
	rep["server"] = before
	rep["where"] = where
	rep["unstuck"] = {"from": before.get("pos"), "to": _v(to), "mode": game.mode_id}
	deliver(rep, func(n: int): _unstuck_answer(pid, {"ok": true, "n": n, "to": _v(to), "where": where, "ctx": c}))
	return ""


## "" if pid may unstuck right now, else the reason (shown to them).
func unstuck_refusal(pid: int) -> String:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or game.mode == null:
		return "You don't have a body right now."
	var now := Time.get_ticks_msec()
	if _last_unstuck.has(pid) and now - int(_last_unstuck[pid]) < UNSTUCK_GAP * 1000.0:
		return "Unstuck is cooling down: %d s." % ceili(UNSTUCK_GAP - (now - int(_last_unstuck[pid])) / 1000.0)
	if str(game.get("_state")) == "results":
		return "The game is over: you'll be back in the yard in a moment."
	return str(game.mode.unstuck_allowed(p))


## Drop what you hold, get out of anyone's hands, wake up.
static func free_player(p) -> void:
	if p.grab_target != null:
		p._release()
	for o in p.game.players_by_peer.values():
		if is_instance_valid(o) and o != p and o.grab_target == p:
			o._release()
	p.knocked = 0.0
	p.charge = -1.0
