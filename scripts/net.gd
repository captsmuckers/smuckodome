extends Node
## Autoload "Net": connection setup and the player roster.
## The server (dedicated or listen) owns the roster and pushes it to every client.

signal connected
signal failed(msg: String)
signal player_joined(id: int)
signal player_left(id: int)
signal players_updated

const DEFAULT_PORT := 7777
const MAX_PLAYERS := 12
const PALETTE := [
	Color("e6194b"), Color("3cb44b"), Color("ffe119"), Color("4363d8"),
	Color("f58231"), Color("911eb4"), Color("46f0f0"), Color("f032e6"),
	Color("bcf60c"), Color("fabebe"), Color("008080"), Color("9a6324"),
]

var players := {}  # peer id -> {"name": String, "color": Color}
var dedicated := false
var local_name := "Player"
var last_error := ""
var start_mode := "lobby"
var short_rounds := false  # debug: rounds last 15 s
var debug := false  # periodic status lines
var lab := ""  # control-lab scenario name
var _color_i := 0


func _ready() -> void:
	multiplayer.connected_to_server.connect(func(): connected.emit())
	multiplayer.connection_failed.connect(func(): failed.emit("Could not connect to the server."))
	multiplayer.server_disconnected.connect(func(): failed.emit("Disconnected from the server."))
	multiplayer.peer_disconnected.connect(_on_peer_disconnected)


func host(port: int, as_dedicated: bool) -> Error:
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_server(port, MAX_PLAYERS)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = peer
	dedicated = as_dedicated
	if not dedicated:
		_add_player(1, local_name)
	return OK


func join(address: String, port: int) -> Error:
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_client(address, port)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = peer
	return OK


func close() -> void:
	if multiplayer.multiplayer_peer:
		multiplayer.multiplayer_peer.close()
	multiplayer.multiplayer_peer = OfflineMultiplayerPeer.new()
	players.clear()
	dedicated = false
	_color_i = 0


@rpc("any_peer", "call_remote", "reliable")
func register(pname: String) -> void:
	if not multiplayer.is_server():
		return
	var id := multiplayer.get_remote_sender_id()
	if players.has(id):
		return
	pname = pname.strip_edges().substr(0, 16)
	if pname == "":
		pname = "Player%d" % (players.size() + 1)
	_add_player(id, pname)


func _add_player(id: int, pname: String) -> void:
	players[id] = {"name": pname, "color": PALETTE[_color_i % PALETTE.size()]}
	_color_i += 1
	log_line("%s joined (peer %d). %d player(s) online." % [pname, id, players.size()])
	_sync()
	player_joined.emit(id)


func _sync() -> void:
	for pid in players:
		if pid != 1:
			rpc_id(pid, "_c_players", players)
	players_updated.emit()


@rpc("authority", "call_remote", "reliable")
func _c_players(p: Dictionary) -> void:
	players = p
	players_updated.emit()


func _on_peer_disconnected(id: int) -> void:
	if not multiplayer.is_server() or not players.has(id):
		return
	log_line("%s left." % players[id].name)
	players.erase(id)
	_sync()
	player_left.emit(id)


func log_line(s: String) -> void:
	print("[%s] %s" % [Time.get_time_string_from_system(), s])
