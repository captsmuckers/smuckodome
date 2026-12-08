extends Node
## Labs for SMUCKO'S as its own area (scripts/lobby/casino_area.gd). A node on /root (the same path on every
## peer), so it lives through a match and back to the yard.
##
##   casino_area      host only. The yard starts with no casino; the doors' handle (world buttons, the server
##                    path: reach, sight) builds it and takes you down; chips on a table; the push bar takes you
##                    up; the empty casino waits while a table holds chips, then closes and pays them back; the
##                    86'd timer, the High Rollers callout and the derby tally outlive it; going down again builds
##                    it again with them; chips on a table when a match starts come back; after the match the
##                    yard has no casino and nobody is in it.
##   casino_area_net  the host and two real clients (headless children, no --bot): Yardie stays in the yard,
##                    Gambler goes down through the doors. Gambler's client builds the casino, Yardie's never
##                    does; neither gets the other's bodies (Yardie moved while Gambler was down: Gambler's copy
##                    of Yardie stays put; Gambler's teleport down never reaches Yardie); each sees the other
##                    hidden; the casino's RPCs go to Gambler only; proximity voice doesn't cross. Gambler votes
##                    from the casino (the vote menu's own RPC) and the match pulls everyone in, Gambler's chips
##                    on a table paid back; after the match both are in the yard and nobody has a casino.
##   casino_area_batch  static batching vs --no-batch on two real clients: nothing drawn goes missing
##                    (scripts/lobby/casino_batch_lab.gd).

const L = preload("res://scripts/lobby/casino/layout.gd")
const Store = preload("res://scripts/lobby/casino/store.gd")
const LabTable = preload("res://scripts/lobby/casino_lab.gd").LabTable

var game
var t := 0.0
var _prev := 0.0
var step := 0
var _st := 0.0                 # time the step started
var m := {}
var _kids: Array = []
var _done := false
var _reports := {}             # tag -> {name: report}
var _ids := {}                 # name -> pid
var _far := Vector3(20, 1.0, 3)
var _batch = null              # casino_area_batch (scripts/lobby/casino_batch_lab.gd)


static func handles(lab: String) -> bool:
	return lab.trim_suffix("_client").begins_with("casino_area")


static func attach(g) -> void:
	if not handles(Net.lab) or g.get_tree().root.has_node("CasinoAreaLab"):
		return
	var n = load("res://scripts/lobby/casino_area_lab.gd").new()
	n.name = "CasinoAreaLab"
	n.game = g
	g.get_tree().root.add_child.call_deferred(n)


func is_client() -> bool:
	return Net.lab.ends_with("_client")


func base() -> String:
	return Net.lab.trim_suffix("_client")


func _ready() -> void:
	process_physics_priority = -50
	if base() == "casino_area_batch":
		_batch = load("res://scripts/lobby/casino_batch_lab.gd").new(self)
	if base() in ["casino_area_net", "casino_area_batch"] and not is_client():
		_spawn_kids.call_deferred()


func _spawn_kids() -> void:
	if Net._port == 0:
		get_tree().create_timer(0.2).timeout.connect(_spawn_kids)
		return
	if _batch != null:
		_batch.prepare()
	for nm in (_batch.NAMES if _batch != null else ["Yardie", "Gambler"]):
		var args := PackedStringArray(["--headless"])
		var extra: Array = _batch.client_args(nm) if _batch != null else [PackedStringArray(), PackedStringArray()]
		args.append_array(extra[0])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--lab=" + Net.lab + "_client"])
		args.append_array(extra[1])
		var pid := OS.create_process(OS.get_executable_path(), args)
		if pid > 0:
			_kids.append(pid)


func _exit_tree() -> void:
	for k in _kids:
		OS.kill(k)   # only our own children


func _area():
	return game.mode.get("casino_area") if game != null and game.mode != null and game.mode_id == "lobby" else null


func at(sec: float) -> bool:
	return _prev < sec and t >= sec


func _next() -> void:
	step += 1
	_st = t


func since() -> float:
	return t - _st


func _physics_process(dt: float) -> void:
	if _batch != null and is_client() and game != null:
		_batch.client_tick()
	if is_client() or _done or game == null:
		return
	_prev = t
	t += dt
	var limit := 140.0 if base() == "casino_area_net" else (240.0 if _batch != null else 60.0)
	if t > limit:
		m["timeout_step"] = step
		_report(false)
		return
	if base() == "casino_area":
		_host_lab()
	elif _batch != null:
		_batch.host_tick()
	else:
		_net_lab()


func _report(ok: bool) -> void:
	if _done:
		return
	_done = true
	m["ok"] = ok
	for k in m.keys():
		if m[k] is float:
			m[k] = snappedf(m[k], 0.01)
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	for k in _kids:
		OS.kill(k)
	_kids.clear()
	Net.lab = "done"
	get_tree().quit()


func _me():
	return game.players_by_peer.get(1)


func _wallet(pid: int) -> Dictionary:
	var e: Dictionary = Net._wallets.get(pid, {})
	return e.get("w", {}) if not e.is_empty() else {}


## Two chips stacks on a lab table that never decides (a hand nobody finishes): they stay held until the
## casino closes or the match starts.
func _bet_two(c, pid: int) -> String:
	if not c.tables.has("lab"):
		var lt := LabTable.new()
		lt.name = "LabTable"
		lt.casino = c
		lt.mode = game.mode
		lt.game = game
		c.add_child(lt)
		c.tables["lab"] = lt
	c._rate.clear()
	return c.try_bet(pid, "lab", "red", 25) + c.try_bet(pid, "lab", "red", 25)


# ------------------------------------------------------------------ casino_area (host)

func _host_lab() -> void:
	var A = _area()
	var me = _me()
	match step:
		0:
			if A == null or me == null or t < 0.5:
				return
			m["closed_at_start"] = game.mode.casino == null and game.mode.get_node_or_null("Casino") == null
			m["builds_at_start"] = Store.builds
			A.idle_free = 1.5
			A.idle_max = 5.0
			game.spawn("player", Vector3(-4, 1.0, 8), {"peer": 901, "name": "Cousin", "color": Color.ORANGE})
			mode().respawn(me, game.mode.casino_area.door_spot())
			_next()
		1:
			if since() < 0.4:
				return
			m["press_in"] = mode().buttons.press(1, "casino_door", "enter")
			_next()
		2:
			if since() < 0.5:
				return
			var c = game.mode.casino
			m["went_in"] = L.inside(me.global_position)
			m["built"] = c != null and Store.builds == int(m.builds_at_start) + 1
			m["build_ms"] = A.stats.build_ms
			m["zones"] = [A.zone_of_peer(1), A.zone_of_peer(901), A.zone_of_entity(me)]
			if c == null:
				_report(false)
				return
			var w := _wallet(1)
			w["chips"] = 500
			m["bet"] = _bet_two(c, 1)
			m["held"] = c.held_all()
			m["chips_after_bet"] = int(w.chips)
			c.callout("AREA TEST")
			c.banned[901] = 300.0
			c.tables.derby.st["races"] = 7
			# (v0.25.2 review) the slots' pot must outlive the close; the casino's props (craps dice) must not
			c.tables.slots.set_jackpot(int(c.tables.slots.jackpot) + 2777)
			m["jackpot_open"] = int(c.tables.slots.jackpot)
			m["props_open"] = _casino_props()
			if c.bar != null:
				c.bar.buzz[901] = 85.0   # (Cousin, up in the yard, WASTED: the close must not leave a hangover behind)
			var cr = c.tables.get("craps")
			if cr != null:   # (a die rolled off: awake or asleep, it must go with the room)
				var d = game.entities.get(int(cr.dice[0]))
				if d != null:
					d.sleeping = true
			mode().respawn(me, game.mode.casino_area.exit_spot())
			_next()
		3:
			if since() < 0.4:
				return
			m["press_out"] = mode().buttons.press(1, "casino_door", "exit")
			_next()
		4:
			if since() < 0.5:
				return
			m["came_out"] = not L.inside(me.global_position) and me.global_position.distance_to(L.OUTSIDE) < 2.5
			m["zone_out"] = A.zone_of_peer(1)
			m["still_open_while_held"] = game.mode.casino != null   # (chips on the lab table: it waits)
			_next()
		5:
			if game.mode.casino != null:
				return
			m["closed_after_s"] = since()   # (idle_max 5 s: the held chips keep it open that long)
			m["teardowns"] = Store.teardowns
			m["chips_refunded"] = int(_wallet(1).chips)
			_next()
		6:
			if since() < 0.2:
				return
			m["node_gone"] = game.mode.get_node_or_null("Casino") == null
			m["banned_kept"] = Store.banned.has(901)
			m["props_closed"] = _casino_props()
			m["hangovers"] = game.find_children("CasinoHangover*", "", false, false).size()
			m["press_in2"] = mode().buttons.press(1, "casino_door", "enter")
			_next()
		7:
			if since() < 0.5:
				return
			var c = game.mode.casino
			m["rebuilt"] = c != null and Store.builds == int(m.builds_at_start) + 2
			m["build2_ms"] = A.stats.build_ms
			if c == null:
				_report(false)
				return
			m["hot_kept"] = c.hot == "AREA TEST"
			m["jackpot_kept"] = int(c.tables.slots.jackpot)
			m["props_reopen"] = _casino_props()
			m["ban_kept"] = c.banned.has(901) and float(c.banned[901]) > 250.0
			m["derby_kept"] = int(c.tables.derby.st.races) == 7
			m["chips_kept"] = int(_wallet(1).chips)
			m["bet2"] = _bet_two(c, 1)
			m["held2"] = c.held_all()
			game.request_mode("tug")   # (a match: the yard and its casino go; teardown pays the table back)
			_next()
		8:
			if game.mode_id != "tug" or since() < 0.5:
				return
			m["match_refund"] = int(_wallet(1).chips)
			game.request_mode("lobby")
			_next()
		9:
			if game.mode_id != "lobby" or _area() == null or since() < 1.0:
				return
			var A2 = _area()
			var me2 = _me()
			m["back_in_yard"] = me2 != null and not L.inside(me2.global_position)
			m["closed_after_match"] = game.mode.casino == null and A2.zones.is_empty()
			m["yard_nodes"] = _count(game.mode)
			_report(m.closed_at_start and m.press_in == "" and m.went_in and m.built and m.zones == ["casino", "yard", "casino"] \
				and m.bet == "" and m.held == 50 and m.chips_after_bet == 450 and m.press_out == "" and m.came_out and m.zone_out == "yard" \
				and m.still_open_while_held and m.teardowns >= 1 and m.chips_refunded == 500 and m.node_gone and m.banned_kept \
				and m.press_in2 == "" and m.rebuilt and m.hot_kept and m.ban_kept and m.derby_kept and m.chips_kept == 500 \
				and m.bet2 == "" and m.held2 == 50 and m.match_refund == 500 and m.back_in_yard and m.closed_after_match \
				and m.closed_after_s > 3.0 and m.yard_nodes < 3000 \
				and m.jackpot_kept == m.jackpot_open and m.props_closed == 0 and m.props_reopen == m.props_open and m.props_open > 0 \
				and m.hangovers == 0)


func mode():
	return game.mode


## Entities SMUCKO'S spawned (casino.gd spawn_prop tags them zone "casino"; players carry the meta too).
func _casino_props() -> int:
	var n := 0
	for e in game.entities.values():
		if is_instance_valid(e) and not e.has_meta("is_player") and str(e.get_meta("zone", "")) == "casino":
			n += 1
	return n


static func _count(n: Node) -> int:
	var c := 1
	for k in n.get_children():
		c += _count(k)
	return c


# ------------------------------------------------------------------ casino_area_net (host + 2 clients)

func _net_lab() -> void:
	match step:
		0:
			var A = _area()
			if A == null or t < 1.0:
				return
			for pid in Net.players:
				var nm := str(Net.players[pid].get("name", ""))
				if nm in ["Yardie", "Gambler"] and game.players_by_peer.has(pid):
					_ids[nm] = pid
			if _ids.size() < 2 or _wallet(_ids.Gambler).is_empty():
				return
			m["joined_s"] = t
			var g = game.players_by_peer[_ids.Gambler]
			game.mode.respawn(g, game.mode.casino_area.door_spot())
			_next()
		1:
			if since() < 0.5:
				return
			var A = _area()
			m["press_in"] = game.mode.buttons.press(_ids.Gambler, "casino_door", "enter")   # (what the client's click RPC runs)
			_next()
		2:
			var A = _area()
			if not A.loaded.has(_ids.Gambler):
				if since() > 15.0:
					m["gambler_never_ready"] = true
					_report(false)
				return
			m["ready_s"] = since()
			var c = game.mode.casino
			var w := _wallet(_ids.Gambler)
			w["chips"] = 400
			m["bet"] = _bet_two(c, _ids.Gambler)
			m["held"] = c.held_all()
			# Yardie moves in the yard while Gambler is down there: Gambler's client must not hear of it.
			game.mode.respawn(game.players_by_peer[_ids.Yardie], _far)
			_next()
		3:
			if since() < 2.0:
				return
			var A = _area()
			var c = game.mode.casino
			m["rpc_to_gambler"] = A.peer_ok(_ids.Gambler) and c._sent.has(_ids.Gambler)
			m["rpc_to_yardie"] = A.peer_ok(_ids.Yardie) or c._sent.has(_ids.Yardie)
			m["snap_zones"] = [game.mode.peer_zone(_ids.Gambler), game.mode.peer_zone(_ids.Yardie)]
			var v = game.get_node_or_null("Voice")
			if v != null:
				var to: Array = v.relay_targets(_ids.Gambler, v.PROX).map(func(e): return int(e[0]))
				m["voice_crosses"] = to.has(_ids.Yardie)
			_ask("down")
			_next()
		4:
			if not _have("down"):
				return
			var y: Dictionary = _reports.down.Yardie
			var g: Dictionary = _reports.down.Gambler
			m["yardie"] = y
			m["gambler"] = g
			# Gambler sees the casino, Yardie hidden and where Gambler last got him (not where he went).
			m["gambler_has_casino"] = bool(g.has_casino)
			m["gambler_no_yard_updates"] = (_v(g.players.Yardie.pos) as Vector3).distance_to(_far) > 3.0 and not bool(g.players.Yardie.vis)
			m["yardie_no_casino"] = not bool(y.has_casino) and int(y.nodes) < 6000
			m["yardie_no_casino_updates"] = not L.inside(_v(y.players.Gambler.pos)) and not bool(y.players.Gambler.vis)
			m["yardie_sees_yardie_move"] = (_v(y.players.Yardie.pos) as Vector3).distance_to(_far) < 2.0
			# The vote from the casino: the vote menu's own RPC (cast_vote) from Gambler's client; then everyone.
			_tell(_ids.Gambler, "c_vote", ["tug"])
			_next()
		5:
			if not game.mode.votes.has(_ids.Gambler):
				if since() > 5.0:
					m["vote_lost"] = true
					_report(false)
				return
			m["voted_from_casino"] = str(game.mode.votes[_ids.Gambler])
			_tell(_ids.Yardie, "c_vote", ["tug"])
			game.mode.cast(1, "tug")
			_next()
		6:
			if game.mode_id != "tug":
				if since() > 20.0:
					m["no_match"] = true
					_report(false)
				return
			m["match_refund"] = int(_wallet(_ids.Gambler).chips)
			_next()
		7:
			if since() < 2.0:
				return
			_ask("match")
			_next()
		8:
			if not _have("match"):
				return
			m["pulled"] = _reports.match.Yardie.mode == "tug" and _reports.match.Gambler.mode == "tug" \
				and bool(_reports.match.Yardie.has_me) and bool(_reports.match.Gambler.has_me)
			game.request_mode("lobby")
			_next()
		9:
			if game.mode_id != "lobby" or _area() == null or since() < 3.0:
				return
			_ask("after")
			_next()
		10:
			if not _have("after"):
				return
			var ga: Dictionary = _reports.after.Gambler
			m["after"] = ga
			m["gambler_back_in_yard"] = ga.mode == "lobby" and not bool(ga.has_casino) and not bool(ga.me_inside)
			m["server_closed"] = game.mode.casino == null and _area().zones.is_empty()
			_report(m.press_in == "" and m.bet == "" and m.held == 50 and m.rpc_to_gambler and not m.rpc_to_yardie \
				and m.snap_zones == ["casino", "yard"] and not bool(m.get("voice_crosses", false)) and m.gambler_has_casino \
				and m.gambler_no_yard_updates and m.yardie_no_casino and m.yardie_no_casino_updates and m.yardie_sees_yardie_move \
				and m.voted_from_casino == "tug" and m.match_refund == 400 and m.pulled and m.gambler_back_in_yard and m.server_closed)


static func _v(a) -> Vector3:
	return Vector3(float(a[0]), float(a[1]), float(a[2])) if a is Array else Vector3.INF


func _ask(tag: String) -> void:
	_reports[tag] = {}
	for nm in _ids:
		_tell(_ids[nm], "c_report", [tag])


func _have(tag: String) -> bool:
	return (_reports.get(tag, {}) as Dictionary).size() >= _ids.size()


func _tell(pid: int, method: String, args: Array) -> void:
	if multiplayer.get_peers().has(pid):
		callv("rpc_id", [pid, method] + args)


@rpc("any_peer", "call_remote", "reliable")
func s_report(tag: String, d: Dictionary) -> void:
	if not multiplayer.is_server():
		return
	var pid := multiplayer.get_remote_sender_id()
	for nm in _ids:
		if _ids[nm] == pid:
			if not _reports.has(tag):
				_reports[tag] = {}
			_reports[tag][nm] = d


# ------------------------------------------------------------------ client side

@rpc("authority", "call_remote", "reliable")
func c_report(tag: String) -> void:
	var gm = game.mode
	var d := {"mode": game.mode_id, "nodes": get_tree().get_node_count(),
		"has_casino": gm != null and gm.get_node_or_null("Casino") != null and gm.get("casino") != null,
		"has_me": game.players_by_peer.has(Net.my_id()), "players": {}}
	var me = game.players_by_peer.get(Net.my_id())
	d["me_inside"] = me != null and L.inside(me.global_position)
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if is_instance_valid(p):
			var pos: Vector3 = p.global_position
			d.players[str(p.pname)] = {"pos": [pos.x, pos.y, pos.z], "vis": p.visible}
	var A = gm.get("casino_area") if gm != null else null
	if A != null:
		d["zones"] = A.zones.keys()
		d["loads"] = A.loads
		d["load_ms"] = snappedf(A.load_ms, 0.1)
	rpc_id(1, "s_report", tag, d)


@rpc("authority", "call_remote", "reliable")
func c_vote(id: String) -> void:
	if game.mode != null and game.mode.has_method("cast"):
		game.mode.rpc_id(1, "cast_vote", id)   # (scripts/ui/vote_menu.gd: what clicking a card sends)
