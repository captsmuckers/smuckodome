extends Node
## Client side of the room manager protocol (see directory.gd).
## list() -> rooms_listed(rooms); create(name, pass) -> created(port) or error(msg).
## UDP can drop packets, so requests repeat every 0.5 s until answered.

signal rooms_listed(rooms: Array)
signal created(port: int, room_name: String)
signal error(msg: String)

const RETRY := 0.5
const GIVE_UP := 6.0
const CREATE_GIVE_UP := 35.0

var udp := PacketPeerUDP.new()
var address := ""
var port := 7777
var _req := {}
var _t := 0.0
var _age := 0.0
var _limit := GIVE_UP


func open(addr: String, p: int) -> bool:
	address = addr.strip_edges()
	port = p
	var ip := address
	if not ip.is_valid_ip_address():
		ip = IP.resolve_hostname(address, IP.TYPE_IPV4)
	if ip == "":
		error.emit("Can't find a server called '%s'." % address)
		return false
	udp.close()
	if udp.connect_to_host(ip, port) != OK:
		error.emit("Can't reach %s:%d." % [address, port])
		return false
	return true


func list() -> void:
	_start({"op": "list"}, GIVE_UP)


func create(room_name: String, pw: String) -> void:
	_start({"op": "create", "name": room_name, "pass": pw, "nonce": "%d-%d" % [Time.get_ticks_usec(), randi()]}, CREATE_GIVE_UP)


func busy() -> bool:
	return not _req.is_empty()


func _start(req: Dictionary, limit: float) -> void:
	_req = req
	_limit = limit
	_age = 0.0
	_t = 0.0


func _process(dt: float) -> void:
	if _req.is_empty():
		return
	_age += dt
	_t -= dt
	if _t <= 0.0:
		_t = RETRY
		udp.put_packet(JSON.stringify(_req).to_utf8_buffer())
	while udp.get_available_packet_count() > 0:
		var msg = JSON.parse_string(udp.get_packet().get_string_from_utf8())
		if not (msg is Dictionary):
			continue
		match str(msg.get("op", "")):
			"rooms":
				if _req.op == "list":
					_req = {}
					rooms_listed.emit(msg.get("rooms", []))
			"created":
				if _req.op == "create":
					_req = {}
					created.emit(int(msg.port), str(msg.get("name", "")))
			"error":
				_req = {}
				error.emit(str(msg.get("msg", "Server error.")))
			"starting":
				pass
	if not _req.is_empty() and _age > _limit:
		var was: String = _req.op
		_req = {}
		error.emit("No answer from %s:%d. Is the server running and is UDP %d open?" % [address, port, port] if was == "list" else "The lobby didn't start in time.")
