extends Node
## Kick labs (./lab.sh kick votekick), run by the host in the lobby. They start their own headless
## clients (this process's children, --lab=kick_client) that join over real ENet, take orders through
## Kick._c_lab, and write the reason they were dropped to user://lab_kick_lab_<port>_<name>.txt.
##   kick      a non-host can't kick (over the RPC); the host kicks Bob: Bob is disconnected and told
##             "kicked by the host"; Bob rejoining is refused (ban) and told so; after the ban runs
##             out Bob gets back in
##   votekick  host + Ann, Bob, Cat + a "bot" (Robo). Ann's vote on Cat runs out with too few yes
##             votes (Cat's own vote and the bot's don't count); Ann can't start another at once
##             (cooldown); Bob's vote on Cat passes with 2 of 3 and Cat is told "vote kicked"
## Both: no client log (--log-file, user://lab_kick_lab_<port>_<name>_<n>.log) has a "multiplayer instance
## isn't currently active" line. A kicked client in the lobby printed ~230 (casino tables, voice, crosshair
## calling multiplayer.get_unique_id() in the frame after the drop; they use Net.my_id() now).

var kick
var _t0 := 0
var _kids: Array = []
var _pids := {}
var _step := 0
var _wait := 0
var _out := {}
var _ok := true
var _done := false
var _started := false
var _logs: Array = []   # every client's log file (--log-file), in spawn order


func _ready() -> void:
	_t0 = Time.get_ticks_msec()
	_start.call_deferred()


func _start() -> void:
	if Net._port == 0:   # not hosting (yet)
		get_tree().create_timer(0.2).timeout.connect(_start)
		return
	_started = true
	for nm in ["Ann", "Bob", "Cat", "Robo"]:
		DirAccess.remove_absolute(ProjectSettings.globalize_path("user://lab_kick%s_%s.txt" % [Net.Wallet.lab_tag(), nm]))
	var names := ["Ann", "Bob"] if Net.lab == "kick" else ["Ann", "Bob", "Cat", "Robo"]
	for nm in names:
		_spawn(nm)


func _exit_tree() -> void:
	for k in _kids:
		OS.kill(k)   # only our own children


## Game time in ms (labs run with --fixed-fps, faster than the wall clock; so does the vote timer).
var _clock := 0.0
func _ms() -> int:
	return int(_clock * 1000.0)


func _spawn(nm: String) -> void:
	var log_path := _log_path(nm)
	DirAccess.remove_absolute(log_path)   # (a last run's)
	var args := PackedStringArray(["--headless", "--log-file", log_path])
	_logs.append(log_path)
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--lab=kick_client"])
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


## Each client's own log (engine errors included), so the lab can read what it printed.
func _log_path(nm: String) -> String:
	return ProjectSettings.globalize_path("user://lab_kick%s_%s_%d.log" % [Net.Wallet.lab_tag(), nm, _logs.size()])


func _pid(nm: String) -> int:
	for pid in Net.players:
		if str(Net.players[pid].name) == nm:
			return pid
	return 0


func _joined(names: Array) -> bool:
	for nm in names:
		_pids[nm] = _pid(nm)
		if _pids[nm] == 0:
			return false
	return true


func _msg(nm: String) -> String:
	var f := FileAccess.open("user://lab_kick%s_%s.txt" % [Net.Wallet.lab_tag(), nm], FileAccess.READ)
	return f.get_as_text() if f != null else ""


func _cmd(nm: String, cmd: String, arg: Variant) -> void:
	if multiplayer.get_peers().has(_pids.get(nm, 0)):
		kick._c_lab.rpc_id(_pids[nm], cmd, arg)


func _check(key: String, cond: bool) -> void:
	_out[key] = cond
	if not cond:
		_ok = false


func _finish() -> void:
	if _done:
		return
	_done = true
	_quiet_logs()
	_out["ok"] = _ok
	print("LAB %s %s" % [Net.lab, JSON.stringify(_out)])
	for k in _kids:
		OS.kill(k)
	_kids.clear()
	get_tree().quit()


## The dropped clients' logs: no "isn't currently active" spam (the ones still running are read as far as they got).
func _quiet_logs() -> void:
	var n := 0
	var size := 0
	for path in _logs:
		var f := FileAccess.open(path, FileAccess.READ)
		if f == null:
			continue
		var txt := f.get_as_text()
		size += txt.length()
		n += txt.count("isn't currently active")
	_out["client_inactive_lines"] = n
	_check("client_logs_read", size > 0)
	_check("client_logs_quiet", n == 0)


## Wait this long on the game clock AND the wall clock (client RPCs take real time).
var _wait_wall := 0
func _later(ms: int) -> void:
	_wait = _ms() + ms
	_wait_wall = Time.get_ticks_msec() + ms
	_step += 1


func _process(dt: float) -> void:
	if not _started or _done:
		return
	_clock += dt
	if Time.get_ticks_msec() - _t0 > 100000:
		_out["timeout_step"] = _step
		_ok = false
		_finish()
		return
	if _ms() < _wait or Time.get_ticks_msec() < _wait_wall:
		return
	if Net.lab == "kick":
		_kick()
	else:
		_votekick()


func _kick() -> void:
	match _step:
		0:
			if _joined(["Ann", "Bob"]):
				_check("host_is_lab", Net.is_host(1))
				_cmd("Ann", "kick", _pids.Bob)   # Ann isn't the host: refused
				_cmd("Ann", "kick", 1)
				_later(1200)
		1:
			_check("non_host_cant_kick", _pid("Bob") != 0 and _pid("Ann") != 0)
			_check("cant_kick_self", not kick.kick_by(1, 1))
			_check("host_kicks", kick.kick_by(1, _pids.Bob))
			_order()
			_step += 1
		2:
			# Bob is dropped once his client has the reason (it may still be loading the lobby)
			if (_pid("Bob") != 0 or multiplayer.get_peers().has(_pids.Bob) or _msg("Bob") == "") and Time.get_ticks_msec() - _since < 15000:
				return
			_check("bob_gone", _pid("Bob") == 0 and not multiplayer.get_peers().has(_pids.Bob))
			_out["bob_msg"] = _msg("Bob")
			_check("bob_told", _msg("Bob").contains("kicked by the host"))
			_check("ann_stays", _pid("Ann") != 0)
			DirAccess.remove_absolute(ProjectSettings.globalize_path("user://lab_kick%s_Bob.txt" % Net.Wallet.lab_tag()))
			_spawn("Bob")   # tries to come straight back
			_later(500)
		3:
			# wait (wall clock: the new client has to start up) until the server turned Bob away
			if (not kick.refused.has("Bob") or _msg("Bob") == "") and Time.get_ticks_msec() - _t0 < 60000 and _pid("Bob") == 0:
				return
			_check("rejoin_refused", _pid("Bob") == 0 and kick.refused.has("Bob"))
			_out["rejoin_msg"] = _msg("Bob")
			_check("rejoin_told", _msg("Bob").contains("rejoin in 5 minutes"))
			for k in kick.bans:
				kick.bans[k] = Time.get_unix_time_from_system() - 1.0   # five minutes later...
			_spawn("Bob")
			_later(500)
		4:
			if _pid("Bob") != 0:
				_check("back_after_ban", true)
				_finish()
			elif Time.get_ticks_msec() - _t0 > 80000:
				_check("back_after_ban", false)
				_finish()


## Wait (up to 15 s of wall clock) until the server handled `n` more vote-kick requests than at the
## last order: a freshly joined client can still be building the lobby, so its RPC may take seconds.
var _handled0 := 0
var _since := 0
func _order() -> void:
	_handled0 = kick.handled
	_since = Time.get_ticks_msec()


func _arrived(n: int) -> bool:
	return kick.handled - _handled0 >= n or Time.get_ticks_msec() - _since > 15000


func _votekick() -> void:
	match _step:
		0:
			if _joined(["Ann", "Bob", "Cat", "Robo"]):
				Net.players[_pids.Robo]["bot"] = true   # stands in for a --bot client (they'd vote for games)
				kick.vote_time = 30.0
				_order()
				_cmd("Ann", "votekick", _pids.Cat)
				_step += 1
		1:
			if not _arrived(1):
				return
			_out["ann_request_ms"] = Time.get_ticks_msec() - _since
			_check("vote_started", not kick._vote.is_empty() and int(kick._vote.target) == _pids.Cat)
			_check("voters_humans_only", kick.voters(_pids.Cat).size() == 3)
			_order()
			_cmd("Cat", "vote", false)    # the target can't vote
			_cmd("Robo", "vote", true)    # bots can't vote
			_step += 1
		2:
			if not _arrived(2):
				return
			var c: Array = kick._counts() if not kick._vote.is_empty() else [-1, -1, -1]
			_out["counts_after_cat_robo"] = c
			_check("target_and_bot_ignored", c[0] == 1 and c[1] == 0)
			if not kick._vote.is_empty():
				kick._vote.t = 0.5   # nobody else votes: let it run out (30 s later...)
			_later(1500)
		3:
			_check("fails_without_majority", kick._vote.is_empty() and _pid("Cat") != 0)
			_order()
			_cmd("Ann", "votekick", _pids.Cat)   # cooldown
			_step += 1
		4:
			if not _arrived(1):
				return
			_check("cooldown", kick._vote.is_empty())
			_order()
			_cmd("Bob", "votekick", _pids.Cat)
			_step += 1
		5:
			if not _arrived(1):
				return
			_check("second_vote_started", not kick._vote.is_empty())
			_cmd("Ann", "vote", true)   # 2 of 3 others: passes
			_order()
			_step += 1
		6:
			# Cat is dropped 0.3 s after being told; then the client writes why
			if (_pid("Cat") != 0 or _msg("Cat") == "") and Time.get_ticks_msec() - _since < 15000:
				return
			_check("passes_with_majority", _pid("Cat") == 0)
			_out["cat_msg"] = _msg("Cat")
			_check("cat_told", _msg("Cat").contains("vote kicked"))
			_check("cat_banned", kick.ban_reason("Cat", 0) != "")
			_finish()
