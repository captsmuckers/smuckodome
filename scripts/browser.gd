extends Node
## Client side of the room manager protocol (see directory.gd).
## list() -> rooms_listed(rooms); create(name, pass) -> created(port) or error(msg).
## UDP can drop packets, so requests repeat every 0.5 s until answered.

signal rooms_listed(rooms: Array)
signal created(port: int, room_name: String)
signal error(msg: String)
signal downloaded(path: String)

const RETRY := 0.5
const GIVE_UP := 6.0
const CREATE_GIVE_UP := 35.0

var udp := PacketPeerUDP.new()
var address := ""
var ip := ""     # what address resolved to; joins use this so the name is looked up only once
var port := 9960
var _req := {}
var _t := 0.0
var _age := 0.0
var _limit := GIVE_UP
var info := {}   # server content info from the last list reply
var _dl: HTTPRequest = null
var _dl_sha := ""
var _dl_dest := ""
var _dl_progress := Callable()


func open(addr: String, p: int) -> bool:
	address = addr.strip_edges()
	port = p
	ip = Net.resolve(address)
	if ip == "":
		error.emit("Can't find the address '%s'." % address)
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


## Fetch the server's content pack, check its SHA-256, and install it at dest.
func download(url: String, sha: String, dest: String, on_progress := Callable()) -> void:
	if _dl != null:
		_dl.queue_free()
	_dl = HTTPRequest.new()
	_dl.use_threads = true
	_dl.timeout = 60.0
	add_child(_dl)
	_dl_sha = sha
	_dl_dest = dest
	_dl_progress = on_progress
	_dl.request_completed.connect(_on_downloaded)
	if _dl.request(url) != OK:
		error.emit("Couldn't start the download from %s." % url)


func _on_downloaded(result: int, code: int, _headers: PackedStringArray, body: PackedByteArray) -> void:
	if result != HTTPRequest.RESULT_SUCCESS or code != 200:
		error.emit("Update download failed (%s). Is TCP %s open?" % ["HTTP %d" % code if result == HTTPRequest.RESULT_SUCCESS else "network error %d" % result, str(info.get("http_port", "?"))])
		return
	var hc := HashingContext.new()
	hc.start(HashingContext.HASH_SHA256)
	hc.update(body)
	if hc.finish().hex_encode() != _dl_sha:
		error.emit("The update was damaged in transit. Try again.")
		return
	DirAccess.make_dir_recursive_absolute(_dl_dest.get_base_dir())
	var tmp := _dl_dest + ".part"
	var f := FileAccess.open(tmp, FileAccess.WRITE)
	if f == null:
		error.emit("Can't save the update to %s." % _dl_dest)
		return
	f.store_buffer(body)
	f.close()
	if FileAccess.file_exists(_dl_dest):
		DirAccess.remove_absolute(_dl_dest)
	DirAccess.rename_absolute(tmp, _dl_dest)
	downloaded.emit(_dl_dest)


func _physics_process(_dt: float) -> void:
	if _dl != null and _dl_progress.is_valid() and _dl.get_body_size() > 0:
		_dl_progress.call(float(_dl.get_downloaded_bytes()) / float(_dl.get_body_size()))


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
				if _req.get("op", "") == "list":
					_req = {}
					info = msg.get("content", {})
					rooms_listed.emit(msg.get("rooms", []))
			"created":
				if _req.get("op", "") == "create":
					_req = {}
					created.emit(int(msg.port), str(msg.get("name", "")))
			"error":
				if not _req.is_empty():
					_req = {}
					error.emit(str(msg.get("msg", "Server error.")))
			"starting":
				pass
	if not _req.is_empty() and _age > _limit:
		var was: String = _req.op
		_req = {}
		var where := address if address == ip else "%s (%s)" % [address, ip]
		error.emit("No answer from %s, port %d. Is the address right, the server app running and UDP %d open?" % [where, port, port] if was == "list" else "The server didn't start in time.")
