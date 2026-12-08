extends Node
## Bug report + unstuck labs (./lab.sh bugreport_send bugreport_forward unstuck_lobby unstuck_casino unstuck_tltw
## unstuck_fuse_box unstuck_siege unstuck_lunch unstuck_kart unstuck_patio unstuck_all).
##   bugreport_send  a real headless client ("Reporter") sends a report over ENet: one JSON line lands in the
##                server's file with every context field (client + server); a second report right after is
##                rate-limited; a non-Dictionary, an unknown category, an oversized one and wrong types are
##                refused; the client got "Report #1" back and kept its own copy
##   bugreport_forward  a lobby under a room manager: the report goes over loopback UDP to an in-process
##                manager (scripts/directory.gd), which numbers it, writes it and acks
##   unstuck_<m>  (in mode m) put the host inside the floor / out of bounds, unstuck: lands on the mode's
##                safe spot, on floor, stays there for a second, camera override cleared, a "Stuck (auto)"
##                report written with the spot; a second unstuck is refused (cooldown); the mode's own
##                "not allowed" case is refused
##   unstuck_all  every mode (built-in and add-on): the unstuck spot has floor under it, above kill_y,
##                and the player is still standing there a second later
##   netswitch    (bug hunt 2026-12-03) a real client ("Switcher") through lobby -> hottub -> lobby -> bombs ->
##                hottub -> lobby: each mode node is named per mode on both ends (a stale unreliable mode RPC
##                was dispatched by method index onto the NEXT mode's script: "lobby.gd::cast_vote: cannot
##                convert Dictionary"), the server holds _c_hand until the client has its body (acked), and
##                the client logged no RPC / node-not-found errors

const BugLog = preload("res://scripts/bug_log.gd")
const Registry = preload("res://scripts/registry.gd")

var bugs
var game
var _t := 0.0
var _step := 0
var _wait := 0.0
var _m := {}
var _fail: Array = []
var _kids: Array = []
var _client := {}           # client report (bugreport_send)
var _expect := {}
var _modes: Array = []
var _mi := -1
var _dir = null


func _ready() -> void:
	BugLog.file_path = "user://lab_bug_reports_%s.jsonl" % Net.lab   # (labs run side by side)
	bugs.my_path = "user://lab_my_bug_reports_%d.jsonl" % OS.get_process_id()
	if multiplayer.is_server():
		for f in [BugLog.file_path]:
			if FileAccess.file_exists(f):
				DirAccess.remove_absolute(ProjectSettings.globalize_path(f))
		if Net.lab == "bugreport_send":
			_spawn_client("Reporter")
		if Net.lab == "netswitch":
			_spawn_client("Switcher", "netswitch_client")
	elif FileAccess.file_exists(bugs.my_path):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(bugs.my_path))


func _exit_tree() -> void:
	for k in _kids:
		OS.kill(k)   # only the clients this lab started
	if _dir != null and is_instance_valid(_dir):
		_dir.queue_free()


func _spawn_client(nm: String, lab := "bugreport_client") -> void:
	var args := PackedStringArray(["--headless"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--lab=" + lab])
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


static func _rep(x, n: int) -> Array:
	var a: Array = []
	for i in n:
		a.append(x)
	return a


func _check(ok: bool, what: String) -> void:
	if not ok:
		_fail.append(what)


func _done() -> void:
	_m["ok"] = _fail.is_empty()
	if not _fail.is_empty():
		_m["fail"] = _fail
	print("LAB %s %s" % [Net.lab, JSON.stringify(_m)])
	get_tree().quit()


func _me():
	return game.players_by_peer.get(multiplayer.get_unique_id())


func _physics_process(dt: float) -> void:
	_t += dt
	if _wait > 0.0:
		_wait -= dt
		return
	match Net.lab:
		"bugreport_client":
			_client_tick()
		"bugreport_send":
			_report_tick()
		"bugreport_forward":
			_forward_tick()
		"netswitch":
			_switch_tick()
		"netswitch_client":
			_switch_client_tick()
		"unstuck_all":
			_all_tick()
		_:
			if Net.lab.begins_with("unstuck_"):
				_unstuck_tick()
	if _t > 200.0:
		_fail.append("timeout at step %d" % _step)
		_done()


# ------------------------------------------------------------------ bugreport_send (network)

func _client_tick() -> void:
	if _step == 0:
		if _me() == null or game.mode == null:
			return
		bugs.report_result.connect(func(ok: bool, n: int, msg: String):
			if not _client.has("answers"):
				_client["answers"] = []
			_client.answers.append([ok, n, msg]))
		var ctx: Dictionary = bugs.client_context()
		bugs.send_report("Physics / Grabbing / Throwing", "I threw a couch and fell through the floor.\nLine two.", ctx)
		_step = 1
		_wait = 0.4
	elif _step == 1:
		bugs._s_report.rpc_id(1, "garbage")                                                   # malformed
		bugs._s_report.rpc_id(1, {"cat": "Nope", "text": "x", "ctx": {}, "re": 0})           # bad category
		bugs._s_report.rpc_id(1, {"cat": "Other", "text": 12, "ctx": {}, "re": 0})           # wrong types
		bugs._s_report.rpc_id(1, {"cat": "Other", "text": "big", "ctx": {"log": _rep("x".repeat(300), 120)}, "re": 0})   # too big
		bugs._s_report.rpc_id(1, {"cat": "Stuck (auto)", "text": "fake", "ctx": {}, "re": 0})  # clients can't file auto ones
		_step = 2
		_wait = 0.4
	elif _step == 2:
		bugs.send_report("Other", "second one, too soon", {})                                 # rate-limited
		_step = 3
		_wait = 1.5
	elif _step == 3:
		_client["mine"] = BugLog.count_lines(bugs.my_path)
		DirAccess.remove_absolute(ProjectSettings.globalize_path(bugs.my_path))
		_s_client.rpc_id(1, _client)
		_step = 4


@rpc("any_peer", "call_remote", "reliable")
func _s_client(d: Dictionary) -> void:
	_client = d
	_client["_in"] = true


func _report_tick() -> void:
	if _step == 0:
		if not _client.get("_in", false):
			if _t > 60.0 and Time.get_ticks_msec() > 60000:   # (wall clock: the spawned client loads in real time)
				_fail.append("the client never reported back")
				_done()
			return
		var reps := BugLog.load_reports(BugLog.file_path)
		_m["lines"] = reps.size()
		_m["rejected"] = bugs.stats.rejected
		_m["answers"] = _client.get("answers", [])
		_m["client_copies"] = int(_client.get("mine", 0))
		_check(reps.size() == 1, "exactly one report written (got %d)" % reps.size())
		if reps.size() >= 1:
			var r: Dictionary = reps[0]
			for k in ["n", "time", "room", "version", "player", "peer", "kind", "category", "details", "client", "server", "server_log"]:
				_check(r.has(k), "report field " + k)
			_check(str(r.get("player", "")) == "Reporter", "player name")
			_check(str(r.get("category", "")) == "Physics / Grabbing / Throwing", "category")
			_check(str(r.get("details", "")).contains("Line two"), "details kept (with the newline)")
			var c: Dictionary = r.get("client", {})
			for k in ["version", "mode", "where", "os", "window", "ping_ms", "pos", "holding", "knocked", "in_vehicle", "camera", "log", "errors"]:
				_check(c.has(k), "client field " + k)
			_check(c.get("camera", {}).has("pitch") and c.get("camera", {}).has("override"), "camera pitch + override")
			_check(str(c.get("where", "")) == "The yard", "where = The yard")
			var s: Dictionary = r.get("server", {})
			for k in ["pos", "vel", "on_floor", "knocked", "holding", "held_by", "vehicle", "state", "mode", "summary"]:
				_check(s.has(k), "server field " + k)
			_check(r.get("server_log", []).size() > 0, "server log lines")
			_m["n"] = int(r.get("n", 0))
			_m["bytes"] = JSON.stringify(r).length()
		var rj: Dictionary = bugs.stats.rejected
		_check(int(rj.get("malformed", 0)) >= 2, "malformed refused (non-Dictionary, wrong types)")
		_check(int(rj.get("bad_category", 0)) >= 2, "unknown / auto category refused")
		_check(int(rj.get("too_big", 0)) >= 1, "oversized refused")
		_check(int(rj.get("rate", 0)) >= 1, "second report rate-limited")
		var ans: Array = _client.get("answers", [])
		_check(not ans.is_empty() and bool(ans[0][0]) and int(ans[0][1]) == 1, "client got 'Report #1'")
		_check(ans.any(func(a): return not bool(a[0]) and str(a[2]).contains("One report every")), "client told about the rate limit")
		_check(int(_client.get("mine", 0)) >= 1, "client kept its own copy")
		# The text cleaner and the size cap of a written line.
		_check(bugs.clean_text("a\u202Eb\u0007c\nd", 100) == "abc\nd", "control / bidi characters stripped")
		var big := {"player": "x", "category": "Other", "details": "y", "client": {"log": _rep("z".repeat(390), 40)}, "server_log": _rep("w".repeat(390), 60)}
		_check(bugs.to_line(big).to_utf8_buffer().size() <= bugs.MAX_LINE_BYTES, "a written line fits MAX_LINE_BYTES")
		_done()


# ------------------------------------------------------------------ bugreport_forward (room manager over loopback UDP)

# ------------------------------------------------------------------ netswitch (network, mode changes)

const SWITCH_SEQ := ["hottub", "lobby", "bombs", "lobby", "hottub", "lobby"]


func _switch_client_tick() -> void:
	if game.mode == null or _t < 1.0:
		return
	_wait = 0.5
	var errs: Array = []
	for e in BugLog.errors(200):
		var t := str(e)
		if t.contains("Node not found") or t.contains("RPC") or t.contains("cache_config") or t.contains("Invalid packet"):
			errs.append(t.substr(0, 160))
	_s_client.rpc_id(1, {"mode": game.mode_id, "node": str(game.mode.name), "errs": errs.slice(0, 5), "n_errs": errs.size()})


func _switch_tick() -> void:
	match _step:
		0:
			if not _client.get("_in", false):
				if _t > 90.0 and Time.get_ticks_msec() > 90000:   # (wall clock: the spawned client loads in real time)
					_fail.append("client never reported")
					_done()
				return
			_step = 1
		1, 2, 3, 4, 5, 6:
			var i := _step - 1
			if i > 0:
				_check(str(game.mode.name) == "Mode_" + str(SWITCH_SEQ[i - 1]), "server node name in " + str(SWITCH_SEQ[i - 1]))
			game.request_mode(SWITCH_SEQ[i])
			_step += 1
			_wait = 2.5
		7:
			_check(str(game.mode.name) == "Mode_lobby", "server node name back in lobby")
			_step = 8
			_wait = 3.0
		8:
			var me = null
			for pid in game.players_by_peer:
				if pid != 1:
					me = game.players_by_peer[pid]
			_m["client"] = _client
			_check(me != null and me._body_acked, "client body acked")
			_check(str(_client.get("mode", "")) == "lobby" and str(_client.get("node", "")) == "Mode_lobby", "client node name")
			_check(int(_client.get("n_errs", -1)) == 0, "client RPC errors")
			_done()


func _forward_tick() -> void:
	if _step == 0:
		if _me() == null:
			return
		_dir = load("res://scripts/directory.gd").new()
		_dir.name = "LabDirectory"
		get_tree().root.add_child(_dir)
		var port := Net._port + 1
		var err: Error = _dir.setup({"port": port, "rooms": "%d-%d" % [Net._port, Net._port], "bug-file": "user://lab_bug_reports_panel_%d.jsonl" % OS.get_process_id()})
		_check(err == OK, "manager listens")
		if FileAccess.file_exists(_dir.bug_file):
			DirAccess.remove_absolute(ProjectSettings.globalize_path(_dir.bug_file))
		_dir.rooms[Net._port] = {"name": "LabRoom", "pid": -1, "locked": false, "players": 1, "max": 12, "mode": "", "last_beat": 0.0,
			"started": 0.0, "ready": true, "nonce": "", "names": []}
		_dir.bug_added.connect(func(r): _m["signal_n"] = int(r.get("n", 0)))
		bugs.forward_port = port
		bugs.report_result.connect(func(ok: bool, n: int, _msg: String): _m["answer"] = [ok, n])
		bugs.send_report("The yard", "forwarded through the manager", bugs.client_context())
		_step = 1
	elif _step == 1:
		if not _m.has("answer"):
			if _t > 20.0:
				_fail.append("no ack from the manager")
				_done()
			return
		var reps := BugLog.load_reports(BugLog.file_path)
		var panel := BugLog.load_reports(_dir.bug_file)
		_m["lines"] = reps.size()
		_m["panel_lines"] = panel.size()
		_check(bool(_m.answer[0]) and int(_m.answer[1]) >= 1, "client got the manager's number")
		_check(reps.size() == 1 and panel.size() == 1, "written to user:// and next to server.log")
		_check(not reps.is_empty() and str(reps[0].get("room", "")) == "LabRoom", "the manager stamped the room name")
		_check(int(_m.get("signal_n", 0)) == int(_m.answer[1]), "the server GUI was told (bug_added)")
		_check(int(bugs.stats.forwarded) == 1 and int(bugs.stats.written) == 0, "forwarded, not written by the lobby")
		_done()


# ------------------------------------------------------------------ unstuck in one mode

func _floor_under(p) -> float:
	var q := PhysicsRayQueryParameters3D.create(p.global_position, p.global_position + Vector3.DOWN * 2.5)
	var ex: Array = []
	for o in game.players_by_peer.values():
		ex.append(o.get_rid())
	if p.vehicle != null and is_instance_valid(p.vehicle):
		ex.append(p.vehicle.get_rid())
	q.exclude = ex
	var hit: Dictionary = game.mode.get_world_3d().direct_space_state.intersect_ray(q)
	return INF if hit.is_empty() else p.global_position.y - hit.position.y


func _bad_spot(p) -> Vector3:
	# alternately: sunk into the floor, or far out of bounds in the air
	return p.global_position + Vector3(0, -0.7, 0) if _step % 2 == 0 else Vector3(260, 6, 260)


func _last_auto() -> Dictionary:
	var reps := BugLog.load_reports(BugLog.file_path)
	for i in range(reps.size() - 1, -1, -1):
		if str(reps[i].get("category", "")) == "Stuck (auto)":
			return reps[i]
	return {}


## The mode's own "not allowed" case: set it up, return [expected words, undo].
func _not_allowed_case(p) -> Array:
	var m = game.mode
	match game.mode_id:
		"fuse_box":
			m.hold[p.peer_id] = 3.0
			return ["Zap", func(): m.hold.erase(p.peer_id)]
		"siege":
			var t: int = m.team_of(p.peer_id)
			var old = m.cats[t].gunner
			m.cats[t].gunner = p.peer_id
			return ["catapult", func(): m.cats[t].gunner = old]
		"lunch":
			m.lunch_carriers[0].append(p.peer_id)
			return ["lunch box", func(): m.lunch_carriers[0].erase(p.peer_id)]
		"patio_panic":
			var old_c: String = m.cyc
			var old_ph: String = m.phase
			m.cyc = "warn"
			m.phase = "play"
			return ["boards", func():
				m.cyc = old_c
				m.phase = old_ph]
		"kart":
			var old_s: String = m.state
			m.state = "grid"
			return ["green light", func(): m.state = old_s]
	return []


func _unstuck_tick() -> void:
	var p = _me()
	var m = game.mode
	if p == null or m == null:
		return
	match _step:
		0:
			# Let the mode settle (kart: until the race is on; casino: walk in first).
			if game.mode_id == "kart" and str(m.state) != "race":
				return
			if _t < 2.0:
				return
			if Net.lab == "unstuck_casino":
				m.casino_area.go_in(p)   # (the casino is its own area: the way in builds it)
				_wait = 0.5
			_step = 1
		1:
			if Net.lab == "unstuck_casino":
				# Sat at the bar, then sunk into the floor of the casino: unstuck stands you up and puts you at the stairs.
				var xf := Transform3D(Basis(), m.casino.L.stool_pos(1) + Vector3.UP * 0.9)
				_check(m.casino.sit(p, "bar", 1, xf), "sat on a bar stool")
			var nc := _not_allowed_case(p)
			if not nc.is_empty():
				var why: String = bugs._unstuck(p.peer_id, {"where": "x"})
				_m["refused"] = why
				_check(why.contains(nc[0]), "not-allowed case refused (%s): got '%s'" % [nc[0], why])
				nc[1].call()
			_m["from"] = bugs._v(p.global_position)
			if Net.lab != "unstuck_casino":
				m.respawn(p, _bad_spot(p))
			if game.rig != null:
				game.rig.override_xf = Transform3D(Basis(), Vector3(0, 50, 0))
			_m["r_before"] = int(m.by_pid[p.peer_id].respawns) if game.mode_id == "kart" else 0
			var ctx: Dictionary = bugs.client_context()
			var why2: String = bugs._unstuck(p.peer_id, ctx)
			_check(why2 == "", "unstuck allowed: '%s'" % why2)
			_m["at"] = bugs._v(p.global_position)
			_step = 2
			_wait = 1.0
		2:
			var auto := _last_auto()
			_check(not auto.is_empty(), "auto report written")
			var to: Vector3 = Vector3.ZERO
			if not auto.is_empty():
				var a: Array = auto.get("unstuck", {}).get("to", [0, 0, 0])
				to = Vector3(a[0], a[1], a[2])
				_check(auto.has("client") and auto.client.has("camera") and auto.has("server") and auto.server.has("pos"), "auto report has the context")
				_check(str(auto.get("where", "")) != "", "auto report knows where you were")
			_m["to"] = bugs._v(to)
			_m["now"] = bugs._v(p.global_position)
			var fl := _floor_under(p)
			_m["floor_gap"] = snappedf(fl, 0.01)
			_check(fl < 1.6, "standing on a floor a second later (gap %.2f)" % fl)
			_check(p.global_position.y > m.kill_y + 1.0, "above kill_y")
			_check(game.rig == null or game.rig.override_xf == null, "camera override cleared")
			_check(p.knocked <= 0.0 and p.grab_target == null, "not knocked, not holding")
			_expect_spot(p, to)
			var why3: String = bugs._unstuck(p.peer_id, {})
			_m["again"] = why3
			_check(why3.contains("cooling down"), "second unstuck refused by the cooldown")
			_done()


## Per-mode: is the player where that mode's unstuck should put them?
func _expect_spot(p, to: Vector3) -> void:
	var m = game.mode
	var pos: Vector3 = p.global_position
	var near := func(a: Vector3, r: float) -> bool: return Vector2(pos.x - a.x, pos.z - a.z).length() < r
	if Net.lab.begins_with("unstuck_paintball_"):
		_m["map"] = m.map_id
		_check(near.call(m.map.bases[m.team_of(p.peer_id)], m.map.base_r + 3.5), "at your own base (%s)" % m.map_id)
		return
	match Net.lab:
		"unstuck_lobby":
			_check(not m.CasinoL.inside(p.global_position) and near.call(to, 2.0), "in the yard at the unstuck spot")
		"unstuck_casino":
			_check(m.casino.is_inside(p) and near.call(m.casino.L.at(m.casino.L.ARRIVE), 2.5), "at the foot of the casino stairs")
			_check(not m.casino.seats.has(p.peer_id) and not p.freeze, "stood up from the stool")
		"unstuck_tltw":
			var s = m._slot_of(p.peer_id)
			var L: int = s.L if s != null else 0
			_check(absf(pos.z - (m.PATIO_Z + 1.4)) < 1.5 and absf(pos.x - m._lane_x(L)) < 3.5, "on your own patio")
		"unstuck_fuse_box":
			_check(near.call(m._bleacher_for(p.peer_id), 1.5), "behind the glass on your bleacher")
		"unstuck_siege":
			var t: int = m.team_of(p.peer_id)
			_check(pos.x * m._f(t) < 0.0, "in your own yard")
		"unstuck_lunch":
			var t2: int = m.teams.get(p.peer_id, 0)
			_check(near.call(m._at(t2, m.HOME, 0.0), m.CLUB + 1.0), "in your clubhouse")
		"unstuck_kart":
			var r = m.by_pid[p.peer_id]
			_check(p.vehicle == r.kart, "back in your kart")
			_check(int(r.respawns) == int(_m.r_before) + 1, "kart reset at the last checkpoint")
		"unstuck_patio":
			pass


# ------------------------------------------------------------------ unstuck_all

func _all_tick() -> void:
	if _mi < 0:
		if _me() == null:
			return
		_modes = game.MODES.keys() + Registry.ids()
		_modes.erase("lobby")
		_modes.erase("lab")   # (the control lab runs its own scenario and quits)
		_modes.push_front("lobby")
		_m["modes"] = {}
		_mi = 0
		_step = 0
	if _mi >= _modes.size():
		_m["count"] = _modes.size()
		_done()
		return
	var id: String = _modes[_mi]
	match _step:
		0:
			if game.mode_id != id:
				game.server_load_mode(id)
			_step = 1
			_wait = 1.5
		1:
			var p = _me()
			if p == null or game.mode == null:
				_step = 3
				return
			var m = game.mode
			m.respawn(p, Vector3(300, 8, 300))
			var to: Vector3 = m.unstuck_point(p)
			bugs.free_player(p)
			m.unstuck(p, to)
			_expect = {"to": to, "allowed": str(m.unstuck_allowed(p))}
			_step = 2
			_wait = 1.0
		2:
			var p = _me()
			var m = game.mode
			var r := {"to": bugs._v(_expect.to)}
			if p == null:
				r["err"] = "no body"
			else:
				var fl := _floor_under(p)
				r["gap"] = snappedf(minf(fl, 99.0), 0.01)
				r["moved"] = snappedf(Vector2(p.global_position.x - _expect.to.x, p.global_position.z - _expect.to.z).length(), 0.01)
				r["no"] = _expect.allowed
				var bad := ""
				if fl > 1.6:
					bad = "no floor under (gap %.2f)" % fl
				elif p.global_position.y < m.kill_y + 1.0:
					bad = "below kill_y"
				elif float(r.moved) > 4.0 and p.vehicle == null and not game.mode.has_method("_respawn"):
					bad = "slid %.1f m away" % float(r.moved)
				if bad != "":
					r["err"] = bad
					_fail.append("%s: %s" % [id, bad])
			_m.modes[id] = r
			_step = 3
		3:
			bugs._last_unstuck.clear()
			_mi += 1
			_step = 0
