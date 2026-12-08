extends Node
## Autoload "Net": connection setup and the player roster.
## The server (dedicated or listen) owns the roster and pushes it to every client.

signal connected
signal failed(msg: String)
signal player_joined(id: int)
signal player_left(id: int)
signal players_updated
signal logged(line: String)
signal look_changed(id: int)
signal wallet_changed(earned: int, msg: String)   # client: my Smuckbucks / items changed
signal spectator_joined(id: int)                   # server: a watcher connected (scripts/spectator.gd)

const Looks = preload("res://scripts/looks.gd")
const Wallet = preload("res://scripts/wallet.gd")
const Cosmetics = preload("res://scripts/cosmetics.gd")

const DEFAULT_PORT := 9960
const MAX_PLAYERS := 16   # (12 -> 16, owner 2026-11-29; games out of their META "players" range grey out in the vote menu)
const PALETTE := [
	Color("e6194b"), Color("3cb44b"), Color("ffe119"), Color("4363d8"),
	Color("f58231"), Color("911eb4"), Color("46f0f0"), Color("f032e6"),
	Color("bcf60c"), Color("fabebe"), Color("008080"), Color("9a6324"),
]

var players := {}  # peer id -> {"name": String, "color": Color}
## Watchers (--spectate / "Watch only"): connected peers with no body. Kept OUT of `players` on purpose,
## so no mode, team, round, vote or payout ever counts them; broadcasts use audience() instead.
var spectators := {}  # peer id -> {"name": String}
var spectating := false  # client: I joined to watch
const MAX_SPECTATORS := 4
var dedicated := false
var local_name := "Player"
var last_error := ""
var start_mode := "lobby"
var short_rounds := false  # debug: rounds last 15 s
var debug := false  # periodic status lines
var lab := ""  # control-lab scenario name
const FakeLag = preload("res://scripts/fake_lag.gd")
var fake_lag = null   # debug --fake-lag=<ms>,<jitter_ms>,<loss_pct> (scripts/fake_lag.gd); null = off
var _lag_proxy = null
var _lag_log_t := 0.0
# Rooms (a game server started by the room manager)
var room_name := ""
var room_pass := ""
var local_pass := ""      # client: password to send when joining
var local_look := ""      # client: character look ("" = from your name)
var idle_exit := 0.0      # >0: quit after this many seconds with nobody connected
var dir_port := 0         # >0: send heartbeats to the room manager on this local port
var _idle := 0.0
var _beat_t := 0.0
var _beat := PacketPeerUDP.new()
var _rejected := ""
var _color_i := 0


func _ready() -> void:
	load("res://scripts/bug_log.gd").install()   # last log lines + errors for bug reports (scripts/bugs.gd)
	multiplayer.connected_to_server.connect(_on_connected)
	multiplayer.peer_connected.connect(_on_peer_connected)
	multiplayer.connection_failed.connect(func(): failed.emit("Could not connect to the server."))
	multiplayer.server_disconnected.connect(func(): failed.emit(_rejected if _rejected != "" else "Disconnected from the server."))
	multiplayer.peer_disconnected.connect(_on_peer_disconnected)
	kick = load("res://scripts/kick.gd").new()
	kick.name = "Kick"
	add_child(kick)


## Host kick + vote kick + the rejoin ban (scripts/kick.gd, /root/Net/Kick).
var kick


func host(port: int, as_dedicated: bool) -> Error:
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_server(port, MAX_PLAYERS + MAX_SPECTATORS)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = peer
	_port = port
	dedicated = as_dedicated
	if not dedicated:
		_add_player(1, local_name)
	return OK


## Resolve names ourselves (IPv4 first): ENet's own lookup asks for IPv4-or-IPv6 and reports
## a failed lookup as "Can't create", which is what broke joining by DNS name.
static func resolve(address: String) -> String:
	address = address.strip_edges()
	if address.is_valid_ip_address():
		return address
	var ip := IP.resolve_hostname(address, IP.TYPE_IPV4)
	if ip == "":
		ip = IP.resolve_hostname(address, IP.TYPE_ANY)
	return ip


func join(address: String, port: int) -> Error:
	var ip := resolve(address)
	if ip == "":
		return ERR_CANT_RESOLVE
	var peer := ENetMultiplayerPeer.new()
	if fake_lag != null:
		# Fake lag: talk to the server through a local relay that delays and drops packets.
		_stop_lag_proxy()
		_lag_proxy = FakeLag.Proxy.new(fake_lag)
		var lp: int = _lag_proxy.start(ip, port)
		if lp > 0:
			log_line("Fake lag on: %s" % fake_lag.label())
			ip = "127.0.0.1"
			port = lp
		else:
			_lag_proxy = null
	var err := peer.create_client(ip, port)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = peer
	return OK


## ENet's packet throttle drops unreliable packets (voice frames, snapshots) whenever the round trip
## time wobbles, even on localhost under load: voice came out with 130-450 ms holes while the talker sent
## every frame (the voice_level lab). Our traffic is small, so keep the throttle at full (deceleration 0).
## Throttle settings travel to the other end too, but each side sets them anyway.
func _on_connected() -> void:
	_no_throttle(1)
	connected.emit()


func _on_peer_connected(id: int) -> void:
	if multiplayer.is_server():
		_no_throttle(id)


func _no_throttle(id: int) -> void:
	var ep := multiplayer.multiplayer_peer as ENetMultiplayerPeer
	if ep == null or ep.host == null:
		return
	var pp := ep.get_peer(id)
	if pp != null:
		pp.throttle_configure(5000, 2, 0)


func _stop_lag_proxy() -> void:
	if _lag_proxy != null:
		_lag_proxy.stop()
		_lag_proxy = null


func _exit_tree() -> void:
	_stop_lag_proxy()


func _process(dt: float) -> void:
	if _lag_proxy != null:
		_lag_log_t += dt
		if _lag_log_t > 5.0:
			_lag_log_t = 0.0
			var ep = multiplayer.multiplayer_peer
			if ep is ENetMultiplayerPeer and ep.get_connection_status() == MultiplayerPeer.CONNECTION_CONNECTED:
				var sp: ENetPacketPeer = ep.get_peer(1)
				if sp != null:
					log_line("Fake lag: ENet round trip %d ms (%s)" % [int(sp.get_statistic(ENetPacketPeer.PEER_ROUND_TRIP_TIME)), fake_lag.label()])
	if not dedicated:
		return
	if idle_exit > 0.0:
		_idle = _idle + dt if players.is_empty() else 0.0
		if _idle > idle_exit:
			log_line("Nobody here for %d s. Closing room '%s'." % [int(idle_exit), room_name])
			get_tree().quit()
			return
	if dir_port > 0:
		_beat_t -= dt
		if _beat_t <= 0.0:
			_beat_t = 2.0
			if not _beat.is_socket_connected():
				_beat.connect_to_host("127.0.0.1", dir_port)
			var g = get_tree().root.get_node_or_null("Main/Game")
			var mode_title := "THE YARD"
			if g != null and g.mode != null:
				mode_title = g.mode.title
			var names: Array = []
			for pid in players:
				names.append(players[pid].name)
			_dir_send({"op": "beat", "port": _port, "name": room_name, "players": players.size(), "names": names,
				"max": MAX_PLAYERS, "mode": mode_title, "locked": room_pass != "", "version": Boot.content_version()})
		# The manager answers heartbeats; it may ask us to close (the server GUI's "Close lobby").
		while _beat.get_available_packet_count() > 0:
			var msg = JSON.parse_string(_beat.get_packet().get_string_from_utf8())
			if msg is Dictionary and msg.get("op", "") == "close":
				log_line("Closed by the server admin.")
				get_tree().quit()
				return


var _port := 0


## My peer id, or 0 while there's no live connection (a client in the frames after the server dropped it,
## before main.gd quits or reloads). Per-frame code uses this, not multiplayer.get_unique_id() / is_server():
## those print "The multiplayer instance isn't currently active" on every call then (a kicked client sitting
## in the lobby printed ~230 of them, mostly casino tables). Same value as get_unique_id() otherwise.
## Is this player id a real network endpoint (a person, or a --bot test client), not a bot the server made
## itself? Never compare ids to a number to tell: on a dedicated server ENet gives people big random ids
## (the old "< 900 = person" rule made Deadline end at once on the real server, 2026-12-03).
func is_peer(pid: int) -> bool:
	if pid == 1:
		return not dedicated
	if multiplayer == null or not multiplayer.has_multiplayer_peer():
		return false
	return multiplayer.get_peers().has(pid)


static func my_id() -> int:
	var tree := Engine.get_main_loop() as SceneTree
	if tree == null:
		return 0
	var mp := tree.get_multiplayer()
	if mp == null or not mp.has_multiplayer_peer():
		return 0
	if mp.multiplayer_peer.get_connection_status() != MultiplayerPeer.CONNECTION_CONNECTED:
		return 0
	return mp.get_unique_id()


## Am I the server (and still connected)? The quiet is_server() for per-frame code (see my_id).
static func am_server() -> bool:
	return my_id() == 1


func close() -> void:
	if multiplayer.multiplayer_peer:
		multiplayer.multiplayer_peer.close()
	multiplayer.multiplayer_peer = OfflineMultiplayerPeer.new()
	_stop_lag_proxy()
	players.clear()
	spectators.clear()
	kick.state = {}
	dedicated = false
	_color_i = 0


@rpc("any_peer", "call_remote", "reliable")
func register(pname: String, pw: String, ver: String) -> void:
	if not multiplayer.is_server():
		return
	var id := multiplayer.get_remote_sender_id()
	if players.has(id):
		return
	var mine := Boot.content_version()
	if ver != mine and ver != "dev" and mine != "dev":
		log_line("Version mismatch from %s: %s (server %s)" % [pname, ver, mine])
		rpc_id(id, "_c_rejected", "Your game is version %s but this server runs %s. Restart the game to update." % [ver, mine])
		get_tree().create_timer(0.5).timeout.connect(func():
			if multiplayer.multiplayer_peer:
				multiplayer.multiplayer_peer.disconnect_peer(id))
		return
	if room_pass != "" and pw != room_pass:
		log_line("Wrong password from peer %d (%s)" % [id, pname])
		rpc_id(id, "_c_rejected", "Wrong password for '%s'." % room_name)
		get_tree().create_timer(0.5).timeout.connect(func():
			if multiplayer.multiplayer_peer:
				multiplayer.multiplayer_peer.disconnect_peer(id))
		return
	pname = pname.strip_edges().substr(0, 16)
	var banned: String = kick.ban_reason(pname, id)
	if banned != "":
		log_line("Refused %s: kicked a little while ago." % pname)
		rpc_id(id, "_c_rejected", banned)
		get_tree().create_timer(0.5).timeout.connect(func():
			if multiplayer.multiplayer_peer:
				multiplayer.multiplayer_peer.disconnect_peer(id))
		return
	if pname == "":
		pname = "Player%d" % (players.size() + 1)
	var base := pname
	var n := 2
	while _name_taken(pname):
		pname = "%s %d" % [base.substr(0, 13), n]
		n += 1
	_add_player(id, pname)


func _name_taken(pname: String) -> bool:
	for pid in players:
		if str(players[pid].name).to_lower() == pname.to_lower():
			return true
	return false


func _add_player(id: int, pname: String) -> void:
	_join_seq += 1
	players[id] = {"name": pname, "color": PALETTE[_color_i % PALETTE.size()], "look": local_look if id == 1 else "", "outfit": {}, "seq": _join_seq}
	_pick_host()
	_color_i += 1
	log_line("%s joined (peer %d). %d player(s) online." % [pname, id, players.size()])
	if id == 1:
		_wallet_open(1, Wallet.local_token(), Wallet.my_copies())   # the host's own wallet (Host Here)
	_sync()
	player_joined.emit(id)


## The lobby host: whoever made the lobby (the first one in; on Host Here, you). If they leave, the
## player who has been here longest takes over. Hosts can start the next game without waiting for votes.
var host_id := 0
var _join_seq := 0


func _pick_host() -> void:
	if not players.has(host_id):
		host_id = 0
		var best := 1 << 30
		for pid in players:
			if int(players[pid].get("seq", 0)) < best:
				best = int(players[pid].get("seq", 0))
				host_id = pid
		if host_id != 0 and players.size() > 1:
			log_line("%s is the server host now." % players[host_id].name)
	for pid in players:
		players[pid]["host"] = pid == host_id


func is_host(pid: int) -> bool:
	return pid != 0 and pid == host_id


## Client: am I the host? (from the roster the server sends)
func i_am_host() -> bool:
	return bool(players.get(my_id(), {}).get("host", false))


func host_name() -> String:
	for pid in players:
		if players[pid].get("host", false):
			return str(players[pid].name)
	return ""


func _sync() -> void:
	for pid in audience():
		if pid != 1:
			rpc_id(pid, "_c_players", players)
			rpc_id(pid, "_c_bots_mode", BotsS.setting)   # (BOTS ON / OFF: joiners get it too)
	players_updated.emit()


## Client -> server: "I want to look like this". Server stores it and (in the lobby) re-dresses the player.
@rpc("any_peer", "call_remote", "reliable")
func set_look(look: String) -> void:
	if not multiplayer.is_server():
		return
	var id := multiplayer.get_remote_sender_id()
	if id == 0:
		id = 1
	change_look(id, look)


func change_look(id: int, look: String) -> void:
	if not players.has(id):
		return
	look = look if Looks.valid(look) else ""
	if str(players[id].get("look", "")) == look:
		return
	players[id].look = look
	log_line("%s is now %s" % [players[id].name, Looks.nice(look) if look != "" else "a surprise"])
	_sync()
	look_changed.emit(id)


## Everyone who should receive broadcasts: players and spectators.
func audience() -> Array:
	return players.keys() + spectators.keys()


## Client -> server instead of register(): "I only want to watch". Same version / password checks.
@rpc("any_peer", "call_remote", "reliable")
func register_spectator(pname: String, pw: String, ver: String) -> void:
	if not multiplayer.is_server():
		return
	var id := multiplayer.get_remote_sender_id()
	if players.has(id) or spectators.has(id):
		return
	var mine := Boot.content_version()
	var why := ""
	if ver != mine and ver != "dev" and mine != "dev":
		why = "Your game is version %s but this server runs %s. Restart the game to update." % [ver, mine]
	elif room_pass != "" and pw != room_pass:
		why = "Wrong password for '%s'." % room_name
	elif kick.ban_reason(pname.strip_edges().substr(0, 16), id) != "":
		why = kick.ban_reason(pname.strip_edges().substr(0, 16), id)
	elif spectators.size() >= MAX_SPECTATORS:
		why = "This server already has %d spectators." % MAX_SPECTATORS
	if why != "":
		rpc_id(id, "_c_rejected", why)
		get_tree().create_timer(0.5).timeout.connect(func():
			if multiplayer.multiplayer_peer:
				multiplayer.multiplayer_peer.disconnect_peer(id))
		return
	add_spectator(id, pname)


func add_spectator(id: int, pname: String) -> void:
	spectators[id] = {"name": pname.strip_edges().substr(0, 16)}
	log_line("%s is watching (spectator, peer %d)." % [spectators[id].name, id])
	if multiplayer.get_peers().has(id):
		rpc_id(id, "_c_players", players)
	spectator_joined.emit(id)


## Client -> server: "I'm a --bot". The server then drives me with the mode's bot_input() if it has one.
@rpc("any_peer", "call_remote", "reliable")
func i_am_bot() -> void:
	var id := multiplayer.get_remote_sender_id()
	if multiplayer.is_server() and players.has(id):
		players[id]["bot"] = true


func is_bot(pid: int) -> bool:
	return bool(players.get(pid, {}).get("bot", false))


# ------------------------------------------------------------------ BOTS ON / OFF (scripts/bots.gd)
## The server-session setting every game's filler reads: "on" / "off". Clients get a copy (vote ranges, UI).
## Hosts change it with request_bots_mode() (any UI: today the yard's BOTS box, later the pre-match screen);
## a single match can override it with Bots.set_match_override() (docs/designs/prematch_screen.md).
const BotsS = preload("res://scripts/bots.gd")
signal bots_mode_changed(mode: String)

var bots_mode: String:
	get:
		return BotsS.setting


## Client or server UI -> server: the host sets BOTS ON / OFF. Returns nothing; everyone gets _c_bots_mode.
func request_bots_mode(m: String) -> void:
	if multiplayer.is_server():
		set_bots_mode_by(my_id(), m)
	else:
		rpc_id(1, "s_bots_mode", m)


@rpc("any_peer", "call_remote", "reliable")
func s_bots_mode(m: String) -> void:
	if multiplayer.is_server():
		set_bots_mode_by(multiplayer.get_remote_sender_id(), m)


## Server: pid asks for BOTS m ("on" / "off"). Only the host (or the listen-server's own player). "" = done,
## else why not ("host" / "value").
func set_bots_mode_by(pid: int, m: String) -> String:
	if not (m in ["on", "off"]):
		return "value"
	if not (is_host(pid) or (pid == 1 and not dedicated)):
		return "host"
	var was := BotsS.setting
	BotsS.set_on(m == "on")
	if was != BotsS.setting:
		log_line("Bots %s (%s)" % [BotsS.setting, players.get(pid, {}).get("name", "?")])
	_bcast_bots_mode()
	return ""


func _bcast_bots_mode() -> void:
	for pid in audience():
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_bots_mode", BotsS.setting)
	bots_mode_changed.emit(BotsS.setting)


@rpc("authority", "call_remote", "reliable")
func _c_bots_mode(m: String) -> void:
	BotsS.setting = m
	bots_mode_changed.emit(m)


@rpc("authority", "call_remote", "reliable")
func _c_rejected(msg: String) -> void:
	_rejected = msg


@rpc("authority", "call_remote", "reliable")
func _c_players(p: Dictionary) -> void:
	players = p
	players_updated.emit()


func _on_peer_disconnected(id: int) -> void:
	if multiplayer.is_server() and spectators.erase(id):
		log_line("A spectator left (peer %d)." % id)
		return
	if not multiplayer.is_server() or not players.has(id):
		return
	log_line("%s left." % players[id].name)
	Records.remember(id)   # (their records for this match still count: scripts/records.gd)
	players.erase(id)
	_wallets.erase(id)
	_records_asked.erase(id)
	_pick_host()
	_sync()
	player_left.emit(id)


# ------------------------------------------------------------------ party ledger
## Survives mode changes (Net is an autoload). Keyed by name so reconnecting keeps your record.
var ledger := {}       # name -> {"pts": int, "wins": int, "titles": {title: count}, "shame": {title: count}}
var rounds_played := 0
var played := {}       # name -> finished games they were in (the lobby's dunce cap only goes to people who played)
const POINTS := {"win": 3, "fame": 1, "shame": 0}


func record_round(awarded: Array) -> void:
	rounds_played += 1
	_pay_round(awarded)
	for pid in players:
		played[players[pid].name] = int(played.get(players[pid].name, 0)) + 1
	for a in awarded:
		var pid: int = a[0]
		if not players.has(pid):
			continue
		if str(a[2]).begins_with("pay:"):
			continue   # coins only (Wallet.earnings): no points, no title
		var nm: String = players[pid].name
		if not ledger.has(nm):
			ledger[nm] = {"pts": 0, "wins": 0, "titles": {}, "shame": {}}
		var e: Dictionary = ledger[nm]
		var kind: String = a[2]
		e.pts += POINTS.get(kind, 0)
		if kind == "win":
			e.wins += 1
		var bucket: Dictionary = e.shame if kind == "shame" else e.titles
		if kind != "win":
			bucket[a[1]] = bucket.get(a[1], 0) + 1


func standings() -> Array:
	var names := ledger.keys()
	names.sort_custom(func(a, b): return ledger[a].pts > ledger[b].pts)
	return names


## One line for the bottom of every results screen.
func standings_line() -> String:
	var parts: Array = []
	for nm in standings():
		parts.append("%s %d" % [nm, ledger[nm].pts])
	return "PARTY POINTS:  " + "   ".join(PackedStringArray(parts))


func _fmt_titles(d: Dictionary) -> String:
	var parts: Array = []
	var ks := d.keys()
	ks.sort_custom(func(a, b): return d[a] > d[b])
	for k in ks:
		parts.append(k + (" x%d" % d[k] if d[k] > 1 else ""))
	return ", ".join(PackedStringArray(parts.slice(0, 3)))


## The lobby board.
func board_text() -> String:
	if rounds_played == 0:
		return "HALL OF FAME\n\nNo games played yet.\nGo make some bad decisions."
	var lines: Array = ["HALL OF FAME  (%d round%s)" % [rounds_played, "" if rounds_played == 1 else "s"], ""]
	var i := 0
	for nm in standings():
		i += 1
		var e: Dictionary = ledger[nm]
		var crown := "  <- party MVP" if i == 1 and e.pts > 0 else ""
		lines.append("%d. %s  %d pts%s" % [i, nm, e.pts, crown])
		if not e.titles.is_empty():
			lines.append("     " + _fmt_titles(e.titles))
	var worst := ""
	var wn := 0
	for nm in ledger:
		var n := 0
		for k in ledger[nm].shame:
			n += ledger[nm].shame[k]
		if n > wn:
			wn = n
			worst = nm
	if worst != "":
		lines.append("")
		lines.append("HALL OF SHAME")
		lines.append("%s: %s" % [worst, _fmt_titles(ledger[worst].shame)])
	return "\n".join(PackedStringArray(lines))


func log_line(s: String) -> void:
	var line := "[%s] %s" % [Time.get_time_string_from_system(), s]
	print(line)
	logged.emit(line)
	if dedicated and dir_port > 0 and _port > 0:
		_dir_send({"op": "log", "port": _port, "line": s})   # shows up in the server GUI


func _dir_send(d: Dictionary) -> void:
	if not _beat.is_socket_connected():
		_beat.connect_to_host("127.0.0.1", dir_port)
	_beat.put_packet(JSON.stringify(d).to_utf8_buffer())


# ------------------------------------------------------------------ Smuckbucks + the mirror shop
## Server: peer -> {"key", "w": wallet}. Wallet files: scripts/wallet.gd. Items: scripts/cosmetics.gd.
var _wallets := {}
## Client: my own wallet as the server last sent it ({"coins", "owned", "outfit"}).
var my_wallet := {}


## Client -> server, right after register(): "here's my wallet token".
## copies: the player's signed backups ({server id: copy}); used if ours is missing or older.
@rpc("any_peer", "call_remote", "reliable")
func wallet_hello(token: String, copies: Dictionary) -> void:
	if multiplayer.is_server():
		_wallet_open(multiplayer.get_remote_sender_id(), token, copies)


func _wallet_open(pid: int, token: String, copies := {}) -> void:
	if not players.has(pid) or token.length() < 16 or token.length() > 128:
		return
	var key := Wallet.key_of(token)
	var w := Wallet.load_wallet(key)
	var theirs := Wallet.check_copy(copies.get(Wallet.server_id()), key)
	if not theirs.is_empty() and int(theirs.rev) > int(w.rev):
		log_line("Restored %s's Smuckbucks from their backup ($%d, %d items)" % [players[pid].name, int(theirs.coins), theirs.owned.size()])
		w = theirs
	w.name = players[pid].name
	_wallets[pid] = {"key": key, "w": w}
	Wallet.save_wallet(key, w)
	_dress(pid)
	_send_wallet(pid, 0, "")


## Client -> server: buy (if needed) and wear an item.
@rpc("any_peer", "call_remote", "reliable")
func shop_buy(id: String) -> void:
	if multiplayer.is_server():
		shop_do(multiplayer.get_remote_sender_id(), "buy", id, "")


## Client -> server: wear something you own ("" = take off that slot).
@rpc("any_peer", "call_remote", "reliable")
func shop_wear(slot: String, id: String) -> void:
	if multiplayer.is_server():
		shop_do(multiplayer.get_remote_sender_id(), "wear", id, slot)


## Server (the host calls it directly for itself).
func shop_do(pid: int, what: String, id: String, slot: String) -> void:
	if pid == 0:
		pid = 1
	if not _wallets.has(pid):
		return
	var e: Dictionary = _wallets[pid]
	var had: int = int(e.w.coins)
	var err := Wallet.buy(e.w, id) if what == "buy" else Wallet.wear(e.w, slot, id)
	if err == "":
		Wallet.save_wallet(e.key, e.w)
		if what == "buy" and int(e.w.coins) < had:
			log_line("%s bought %s" % [players[pid].name, Cosmetics.ITEMS[id].name])
		_dress(pid)
	_send_wallet(pid, 0, err)


func _dress(pid: int) -> void:
	var outfit: Dictionary = _wallets[pid].w.outfit.duplicate()
	if players[pid].get("outfit", {}) == outfit:
		return
	players[pid].outfit = outfit
	_sync()
	look_changed.emit(pid)   # the lobby re-dresses you where you stand


## After every finished game: everyone who played earns Smuckbucks (more for awards).
var last_pay := {}   # peer -> Smuckbucks the last finished game paid them (the results card shows it)
func _pay_round(awarded: Array) -> void:
	last_pay.clear()
	for pid in players:
		if not _wallets.has(pid):
			continue
		var e: Dictionary = _wallets[pid]
		var n := Wallet.earnings(pid, awarded)
		last_pay[pid] = n
		e.w.coins = int(e.w.coins) + n
		e.w.earned = int(e.w.get("earned", 0)) + n
		Wallet.save_wallet(e.key, e.w)
		_send_wallet(pid, n, "")


func _send_wallet(pid: int, earned: int, msg: String) -> void:
	var w: Dictionary = _wallets[pid].w
	var mine := {"coins": int(w.coins), "chips": int(w.get("chips", 0)), "owned": w.owned.duplicate(), "outfit": w.outfit.duplicate(),
		"backup": Wallet.signed_copy(_wallets[pid].key, w)}
	if pid == 1 and multiplayer.is_server() and not dedicated:
		_c_wallet(mine, earned, msg)
	elif pid != 1:
		rpc_id(pid, "_c_wallet", mine, earned, msg)


@rpc("authority", "call_remote", "reliable")
func _c_wallet(w: Dictionary, earned: int, msg: String) -> void:
	if w.get("backup") is Dictionary:
		Wallet.keep_copy(w.backup)
		w.erase("backup")
	my_wallet = w
	wallet_changed.emit(earned, msg)
	# Network test (--lab=nettest on a joining client): buy a cap over the wire, then report.
	if lab == "nettest" and not multiplayer.is_server():
		if not w.owned.has("ballcap"):
			shop_request_buy("ballcap")
		else:
			print("LAB nettest %s" % JSON.stringify({"coins": w.coins, "owned": w.owned, "outfit": w.outfit, "copies": Wallet.my_copies().size(), "host": i_am_host()}))
			get_tree().quit()


## Client side helpers for the shop UI.
func shop_request_buy(id: String) -> void:
	if multiplayer.is_server():
		shop_do(1, "buy", id, "")
	else:
		shop_buy.rpc_id(1, id)


func shop_request_wear(slot: String, id: String) -> void:
	if multiplayer.is_server():
		shop_do(1, "wear", id, slot)
	else:
		shop_wear.rpc_id(1, slot, id)


# ------------------------------------------------------------------ records (scripts/records.gd)
## The pre-match screen's MORE: personal bests, the server's records and the last MVP of one game.
## Any screen calls request_records(mode_id[, level]); the server answers with Records.summary() for that
## player; it lands in records[mode_id] and fires records_received. (The host gets it at once.)
const Records = preload("res://scripts/records.gd")
signal records_received(mode_id: String, summary: Dictionary)
var records := {}   # client: mode id -> the last summary the server sent
var _records_asked := {}   # server: peer -> when (msec) they were last answered (one a second)
var _records_late := {}    # server: peer -> [mode, level] waiting for that second to pass


func request_records(mode_id: String, level := "") -> void:
	if multiplayer.is_server():
		_c_records(mode_id, Records.summary(mode_id, 1, level))
	elif my_id() != 0:
		records_ask.rpc_id(1, mode_id, level)


## Client -> server.
@rpc("any_peer", "call_remote", "reliable")
func records_ask(mode_id: String, level: String) -> void:
	if not multiplayer.is_server() or mode_id.length() > 64 or level.length() > 64:
		return
	records_ask_from(multiplayer.get_remote_sender_id(), mode_id, level)


## (Its own function so the records lab can call it without a network peer.)
func records_ask_from(pid: int, mode_id: String, level: String) -> void:
	var g = get_tree().root.get_node_or_null("Main/Game")
	if g == null or not g.has_mode(mode_id) or mode_id in Records.SKIP_MODES:
		return   # (a made-up id would cost two file opens and a cache entry)
	var wait := 0
	if _records_asked.has(pid):
		wait = 1000 - (Time.get_ticks_msec() - int(_records_asked[pid]))
	if wait > 0:   # one answer per peer per second: the latest ask waits its turn (the kart track can change fast)
		if not _records_late.has(pid):
			get_tree().create_timer(wait / 1000.0).timeout.connect(_records_send.bind(pid))
		_records_late[pid] = [mode_id, level]
		return
	_records_late[pid] = [mode_id, level]
	_records_send(pid)


func _records_send(pid: int) -> void:
	var q = _records_late.get(pid)
	_records_late.erase(pid)
	if q == null or not (players.has(pid) or spectators.has(pid)):
		return
	_records_asked[pid] = Time.get_ticks_msec()
	if multiplayer.has_multiplayer_peer() and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_records", q[0], Records.summary(q[0], pid, q[1]))


@rpc("authority", "call_remote", "reliable")
func _c_records(mode_id: String, summary: Dictionary) -> void:
	records[mode_id] = summary
	records_received.emit(mode_id, summary)
	if _records_print != "":
		print("RECORDS %s" % JSON.stringify(summary))


## (tests) --records-print=<mode>[@level] on a joined client: ask for that game's records every 5 s and print
## each answer as one "RECORDS <json>" line (tools and hand checks over the real network).
var _records_print := ""


func records_print(what: String) -> void:
	_records_print = what
	while my_id() != 0 and is_inside_tree():
		var p := what.split("@")
		request_records(p[0], p[1] if p.size() > 1 else "")
		await get_tree().create_timer(5.0).timeout
