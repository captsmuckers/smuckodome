extends Node
## Kicking players: /root/Net/Kick on every peer (Net adds it), so its RPCs line up.
## - The lobby host (Net.host_id: Host Here = you; a dedicated room = the first one in, passed on
##   when they leave) can kick anyone from the pause menu's player list.
## - Anyone can start a VOTE KICK on someone else. It passes when more than half of the other humans
##   (everyone but the target; bots don't vote) agree within VOTE_TIME. One vote at a time, and each
##   starter waits COOLDOWN before starting another.
## - A kicked player is disconnected with a reason and can't come back for BAN_TIME (by name and peer id).
## Everything is decided on the server; clients only ask (ask_*) and draw the state it sends (_c_state).

signal changed   # client: the vote-kick state changed

const BAN_TIME := 300.0
const COOLDOWN := 90.0
const MIN_VOTERS := 2   # a vote kick needs at least this many other humans (3 people in the lobby)
var vote_time := 30.0   # (labs shorten it)

var bans := {}      # server: "name:<lowercase name>" / "peer:<id>" -> unix time the ban ends
var refused := []   # server: names turned away by a ban (labs)
var _cool := {}     # server: starter peer -> unix time they may start another vote
var _vote := {}     # server: {"target", "name", "starter", "yes": {pid: true}, "no": {pid: true}, "t"}
var _send_t := 0.0
var state := {}     # every peer: the vote as the server last sent it ({} = no vote)
var lab = null      # scripts/kick_lab.gd (--lab=kick / votekick)
var handled := 0    # server: vote-kick requests handled so far (labs wait on it instead of a fixed delay)


var _lab_seen := ""


## (Net.lab is set by main.gd after we're made: look at it on the first frames.)
func _lab_setup() -> void:
	_lab_seen = Net.lab
	if Net.lab in ["kick", "votekick"]:
		lab = load("res://scripts/kick_lab.gd").new()
		lab.kick = self
		add_child(lab)
	elif Net.lab == "kick_client":
		# Labs: remember why the server dropped us (the lab reads the file).
		Net.failed.connect(func(msg: String):
			var f := FileAccess.open("user://lab_kick%s_%s.txt" % [Net.Wallet.lab_tag(), Net.local_name], FileAccess.WRITE)
			if f != null:
				f.store_string(msg))


static func _now() -> float:
	return Time.get_unix_time_from_system()


# ------------------------------------------------------------------ bans

## Server: why this name / peer may not join right now ("" = they may).
func ban_reason(pname: String, pid: int) -> String:
	var now := _now()
	for k in bans.keys():
		if float(bans[k]) <= now:
			bans.erase(k)
	var until := maxf(float(bans.get("name:" + pname.strip_edges().to_lower(), 0.0)), float(bans.get("peer:%d" % pid, 0.0)))
	if until <= now:
		return ""
	refused.append(pname)
	var mins := ceili((until - now) / 60.0)
	return "You were removed from this lobby. You can rejoin in %d minute%s." % [mins, "" if mins == 1 else "s"]


func _ban(pid: int) -> void:
	var until := _now() + BAN_TIME
	bans["peer:%d" % pid] = until
	bans["name:" + str(Net.players[pid].name).to_lower()] = until


## Server: drop a player with a reason they will see, and ban them for BAN_TIME.
func remove(pid: int, msg: String, why: String) -> void:
	if not multiplayer.is_server() or not Net.players.has(pid):
		return
	var nm := str(Net.players[pid].name)
	_ban(pid)
	Net.log_line("%s was removed (%s)." % [nm, why])
	_announce("%s was %s" % [nm, why])
	if not _vote.is_empty() and int(_vote.target) == pid:
		_end_vote()
	if multiplayer.get_peers().has(pid):
		# Tell them why, then drop them once they've read it: a client still loading the level gets the
		# reason and the disconnect in one poll, and the disconnect wins ("Disconnected from the server.").
		# _c_bye rides the same reliable channel after the reason; their answer (_s_bye) drops them.
		Net.rpc_id(pid, "_c_rejected", msg)
		rpc_id(pid, "_c_bye")
		_leaving[pid] = true
		get_tree().create_timer(5.0).timeout.connect(_drop.bind(pid))   # (a client that never answers)
	else:
		Net._on_peer_disconnected(pid)   # not a real connection (lab dummies)


var _leaving := {}   # server: removed peers we're about to disconnect


func _drop(pid: int) -> void:
	if not _leaving.has(pid):
		return
	_leaving.erase(pid)
	if multiplayer.multiplayer_peer != null and multiplayer.get_peers().has(pid):
		multiplayer.multiplayer_peer.disconnect_peer(pid)


@rpc("authority", "call_remote", "reliable")
func _c_bye() -> void:
	_s_bye.rpc_id(1)   # (Net._c_rejected ran before this: we have the reason)


@rpc("any_peer", "call_remote", "reliable")
func _s_bye() -> void:
	if multiplayer.is_server():
		_drop(multiplayer.get_remote_sender_id())


func _announce(text: String) -> void:
	var g = get_node_or_null("/root/Main/Game")
	if g != null:
		g.announce(text)


func _tell(pid: int, text: String) -> void:
	if pid == multiplayer.get_unique_id():
		_c_tell(text)
	elif multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_tell", text)


@rpc("authority", "call_remote", "reliable")
func _c_tell(text: String) -> void:
	var g = get_node_or_null("/root/Main/Game")
	if g != null and g.hud != null:
		g.hud.announce(text)


# ------------------------------------------------------------------ host kick

@rpc("any_peer", "call_remote", "reliable")
func ask_kick(target: int) -> void:
	if multiplayer.is_server():
		kick_by(multiplayer.get_remote_sender_id(), target)


## Server: the host kicks someone. Returns true if they were kicked.
func kick_by(pid: int, target: int) -> bool:
	if pid == 0:
		pid = 1
	if not multiplayer.is_server() or not Net.is_host(pid) or not Net.players.has(target) or target == pid:
		return false
	if target == 1 and not Net.dedicated:
		return false   # the listen-server host can't be disconnected from their own game
	remove(target, "You were kicked by the host.", "kicked by the host")
	return true


# ------------------------------------------------------------------ vote kick

@rpc("any_peer", "call_remote", "reliable")
func ask_votekick(target: int) -> void:
	if multiplayer.is_server():
		votekick_by(multiplayer.get_remote_sender_id(), target)


@rpc("any_peer", "call_remote", "reliable")
func ask_vote(yes: bool) -> void:
	if multiplayer.is_server():
		vote_by(multiplayer.get_remote_sender_id(), yes)


## Humans who get a say on kicking `target`: everyone else in the lobby but bots.
func voters(target: int) -> Array:
	var out: Array = []
	for pid in Net.players:
		if pid != target and not Net.is_bot(pid):
			out.append(pid)
	return out


## Server: start a vote kick. Returns "" or why not (the starter is told).
func votekick_by(pid: int, target: int) -> String:
	if pid == 0:
		pid = 1
	handled += 1
	if not multiplayer.is_server():
		return "not the server"
	var why := ""
	if not Net.players.has(pid) or Net.is_bot(pid):
		why = "Only players in the lobby can start a vote kick."
	elif not Net.players.has(target) or target == pid:
		why = "Pick someone else to kick."
	elif target == 1 and not Net.dedicated:
		why = "The host of this game can't be vote kicked (they're running it)."
	elif not _vote.is_empty():
		why = "A vote kick is already running."
	elif float(_cool.get(pid, 0.0)) > _now():
		why = "Wait %d s before starting another vote kick." % ceili(float(_cool[pid]) - _now())
	elif voters(target).size() < MIN_VOTERS:
		why = "A vote kick needs at least %d players besides the target." % MIN_VOTERS
	if why != "":
		if Net.lab != "":
			Net.log_line("vote kick refused: " + why)
		_tell(pid, why)
		return why
	_cool[pid] = _now() + COOLDOWN
	_vote = {"target": target, "name": str(Net.players[target].name), "starter": pid, "yes": {pid: true}, "no": {}, "t": vote_time}
	Net.log_line("%s started a vote to kick %s." % [Net.players[pid].name, _vote.name])
	_announce("%s wants to KICK %s: vote in the pause menu (%d s)" % [Net.players[pid].name, _vote.name, int(vote_time)])
	_check()
	_send()
	return ""


## Server: a vote. The target, bots and spectators don't count.
func vote_by(pid: int, yes: bool) -> void:
	if pid == 0:
		pid = 1
	handled += 1
	if _vote.is_empty() or not voters(int(_vote.target)).has(pid):
		return
	_vote.yes.erase(pid)
	_vote.no.erase(pid)
	(_vote.yes if yes else _vote.no)[pid] = true
	_check()
	_send()


func _counts() -> Array:
	var v := voters(int(_vote.target))
	var y := 0
	var n := 0
	for pid in v:
		if _vote.yes.has(pid):
			y += 1
		elif _vote.no.has(pid):
			n += 1
	return [y, n, v.size()]


## Yes votes needed: more than half of the other humans.
static func need_of(voter_count: int) -> int:
	return voter_count / 2 + 1


func _check() -> void:
	if _vote.is_empty():
		return
	if not Net.players.has(int(_vote.target)):
		_announce("%s left: vote kick cancelled" % _vote.name)
		_end_vote()
		return
	var c := _counts()
	if c[0] >= need_of(c[2]):
		var target := int(_vote.target)
		var line := "vote kicked (%d of %d)" % [c[0], c[2]]
		_end_vote()
		remove(target, "You were vote kicked from the lobby.", line)
	elif c[2] - c[1] < need_of(c[2]) or float(_vote.t) <= 0.0:
		_announce("Vote kick on %s failed (%d of %d, needed %d)" % [_vote.name, c[0], c[2], need_of(c[2])])
		Net.log_line("Vote kick on %s failed." % _vote.name)
		_end_vote()


func _end_vote() -> void:
	_vote = {}
	_send()


func _process(dt: float) -> void:
	if Net.lab != _lab_seen:
		_lab_setup()
	if _vote.is_empty() or not multiplayer.has_multiplayer_peer() or not multiplayer.is_server():
		return
	_vote.t = float(_vote.t) - dt
	_check()
	_send_t -= dt
	if _send_t <= 0.0:
		_send()


## Server -> everyone: the vote as plain data.
func _send() -> void:
	_send_t = 0.5
	var s := {}
	if not _vote.is_empty():
		var c := _counts()
		s = {"target": int(_vote.target), "name": str(_vote.name), "starter": str(Net.players.get(int(_vote.starter), {}).get("name", "?")),
			"yes": c[0], "no": c[1], "voters": voters(int(_vote.target)), "need": need_of(c[2]), "t": ceili(maxf(float(_vote.t), 0.0)),
			"yes_ids": _vote.yes.keys(), "no_ids": _vote.no.keys()}
	_c_state(s)
	for pid in Net.audience():
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_state", s)


@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	state = s
	changed.emit()


# ------------------------------------------------------------------ client helpers (the UI calls these)

func request_kick(target: int) -> void:
	if multiplayer.is_server():
		kick_by(multiplayer.get_unique_id(), target)
	else:
		ask_kick.rpc_id(1, target)


func request_votekick(target: int) -> void:
	if multiplayer.is_server():
		votekick_by(multiplayer.get_unique_id(), target)
	else:
		ask_votekick.rpc_id(1, target)


func request_vote(yes: bool) -> void:
	if multiplayer.is_server():
		vote_by(multiplayer.get_unique_id(), yes)
	else:
		ask_vote.rpc_id(1, yes)


## Client: my vote in the running vote kick (1 yes, -1 no, 0 none / can't vote).
func my_vote() -> int:
	var me := multiplayer.get_unique_id()
	if state.get("yes_ids", []).has(me):
		return 1
	if state.get("no_ids", []).has(me):
		return -1
	return 0


func can_vote() -> bool:
	return not state.is_empty() and state.get("voters", []).has(multiplayer.get_unique_id())


## One line for the HUD while a vote kick runs ("" = none).
func hud_line() -> String:
	if state.is_empty():
		return ""
	var s := "KICK %s?  %d / %d yes (need %d)  ·  %d s" % [state.name, int(state.yes), (state.voters as Array).size(), int(state.need), int(state.t)]
	if can_vote():
		var mv := my_vote()
		s += "  ·  " + ("you voted YES" if mv > 0 else ("you voted NO" if mv < 0 else "vote in the pause menu"))
	return s


# ------------------------------------------------------------------ labs (scripts/kick_lab.gd)

@rpc("authority", "call_remote", "reliable")
func _c_lab(cmd: String, arg: Variant) -> void:
	match cmd:
		"kick":
			request_kick(int(arg))
		"votekick":
			request_votekick(int(arg))
		"vote":
			request_vote(bool(arg))
