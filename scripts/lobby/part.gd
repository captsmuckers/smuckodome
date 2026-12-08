extends Node3D
## Base for the lobby's toy areas (toys.gd, courts.gd, throws.gd). Each one is a child node of the
## lobby mode with the same name on every peer, so its RPCs line up. The lobby calls:
##   build()         every peer, from build_static (static scenery is in yard.gd)
##   server_start()  server: spawn the entities
##   tick(dt)        server, every physics tick
##   prompt(p)       client: extra prompt for your own player ("" = nothing)
## Everything here is freed with the lobby when a match loads, so no toy ever leaks into a game.

const Build = preload("res://scripts/build.gd")
const Yard = preload("res://scripts/lobby/yard.gd")
const Fx = preload("res://scripts/fx.gd")
const AudioS = preload("res://scripts/audio.gd")

var mode
var game


func build() -> void:
	pass


## A small help sign that floats near a toy and names the buttons ({slap} etc.) for the device you
## last touched (refreshed live). Client only; fades out unless you're close.
var _hints: Array = []   # [Label3D, template]
func key_hint(text: String, pos: Vector3, near := 11.0) -> void:
	if Net.dedicated:
		return
	var l := Build.hint(self, text, pos, 24, Color(1, 1, 0.9), near)
	_hints.append([l, text])
	_fill_hints()


func _fill_hints() -> void:
	if game == null or game.hud == null:
		return
	for h in _hints:
		if is_instance_valid(h[0]):
			(h[0] as Label3D).text = game.hud._fill(h[1])


var _hint_t := 0.0
func _physics_process(dt: float) -> void:
	if _hints.is_empty():
		return
	_hint_t -= dt
	if _hint_t <= 0.0:
		_hint_t = 0.5
		_fill_hints()


func server_start() -> void:
	pass


func tick(_dt: float) -> void:
	pass


func prompt(_p) -> String:
	return ""


## Run a client method here (if this peer draws) and on every connected client that has this node.
func bcast(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid) and _peer_ok(pid) and (Net.players.has(pid) or _spec_ok(pid)):
			callv("rpc_id", [pid, method] + args)


## Run a client method for one player only (the host player runs it directly).
func to_peer(pid: int, method: String, args: Array) -> void:
	if pid == Net.my_id():
		if not Net.dedicated:
			callv(method, args)
	elif multiplayer.get_peers().has(pid) and _peer_ok(pid):
		callv("rpc_id", [pid, method] + args)


## Does this client have this node (so its RPCs can land)? Every yard part is on every client; the casino's
## nodes only on the clients down there (casino.gd, casino/table.gd and casino/buttons.gd: casino_area.gd).
func _peer_ok(_pid: int) -> bool:
	return true


## Do spectators (not in Net.players) get this part's broadcasts too? The yard's parts: no, as always. The
## casino's nodes: the ones that built it to watch someone down there (casino_area.gd s_ready).
func _spec_ok(_pid: int) -> bool:
	return false


## A sound for everyone (no visual).
func sfx(ev: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	bcast("_c_sfx", [ev, pos, size, pitch])


@rpc("authority", "call_remote", "unreliable")
func _c_sfx(ev: String, pos: Vector3, size: float, pitch: float) -> void:
	AudioS.at(ev, pos, size, pitch)


## A big personal message on one player's screen (placeholders like {grab} work).
func note(pid: int, text: String, big := true) -> void:
	to_peer(pid, "_c_note", [text, big])


@rpc("authority", "call_remote", "reliable")
func _c_note(text: String, big: bool) -> void:
	if game != null and game.hud != null:
		game.hud.announce(text, big)


static func held(e) -> bool:
	return int(e.get_meta("grabbers", 0)) > 0


static func toy_of(e) -> String:
	if e == null or not is_instance_valid(e) or e.get("data") == null:
		return ""
	return str(e.data.get("toy", ""))


## The thing in this player's hands, as the client sees it (from the player's net flags).
func held_by(p):
	if not (int(p.net_flags) & 1):
		return null
	var e = game.entities.get(int(p.net_flags) >> 8)
	return e if e != null and is_instance_valid(e) else null


func alive(id: int):
	var e = game.entities.get(id)
	return e if e != null and is_instance_valid(e) else null


## Put a body back somewhere, still (props, vehicles, balls).
static func put(e, xf: Transform3D) -> void:
	e.global_transform = xf
	e.linear_velocity = Vector3.ZERO
	e.angular_velocity = Vector3.ZERO
	if e.get("last_v") != null:
		e.last_v = Vector3.ZERO


## Everyone holding this lets go.
func drop_all(e) -> void:
	for q in game.players_by_peer.values():
		if is_instance_valid(q) and q.grab_target == e:
			q._release()
			q.grab_lock = true
