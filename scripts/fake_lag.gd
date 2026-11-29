extends RefCounted
## Debug: play as if you were far from the server.  --fake-lag=<ms>,<jitter_ms>,<loss_pct>
##   ms      round-trip delay (each direction gets half)
##   jitter  each packet's one-way delay varies by up to +-jitter/2 (so packets also arrive out of order)
##   loss    percent of packets dropped, in each direction
## Presets worth trying: 0,0,0   60,10,1   120,25,2 (about the furthest friend).
##
## - Joining client (--join, the menu, the server browser): every UDP packet both ways goes through a
##   tiny local relay (Proxy below), so ENet itself sees the lag, the jitter and the loss: snapshots,
##   RPCs, reliable resends, everything. This is the real thing.
## - Host (--host): your own body has no network, so your input is delayed by the whole round trip
##   (and dropped) on its way to the simulation. What you see is not delayed; what you do is. That is
##   the same action-to-result delay a far friend gets.
## - Labs: `Line` is the same delay queue, used to feed scripted human-style input (scripts/modes/lab.gd).

var ms := 0.0
var jitter := 0.0
var loss := 0.0
var rng := RandomNumberGenerator.new()


## "120,25,2" -> a FakeLag, or null for "", "0,0,0" or garbage.
static func parse(spec: String):
	var f := spec.split_floats(",")
	if f.is_empty():
		return null
	var l = load("res://scripts/fake_lag.gd").new()
	l.ms = maxf(0.0, f[0])
	l.jitter = maxf(0.0, f[1]) if f.size() > 1 else 0.0
	l.loss = clampf(f[2], 0.0, 100.0) if f.size() > 2 else 0.0
	l.rng.randomize()
	if l.ms <= 0.0 and l.jitter <= 0.0 and l.loss <= 0.0:
		return null
	return l


func label() -> String:
	return "%d ms, +-%d ms jitter, %s%% loss" % [int(ms), int(jitter), str(snappedf(loss, 0.1))]


## Seconds for one packet, one way.
func one_way() -> float:
	return maxf(0.0, ms * 0.5 + rng.randf_range(-jitter * 0.5, jitter * 0.5)) * 0.001


func lost() -> bool:
	return loss > 0.0 and rng.randf() * 100.0 < loss


## An unreliable_ordered channel: items arrive after the fake delay, some never; an item that arrives
## after a newer one is thrown away (like ENet's unreliable_ordered). legs = 2 delays by a round trip.
class Line:
	var lag
	var legs := 1
	var q: Array = []    # [due, seq, item]
	var _seq := 0
	var _last := 0

	func _init(l, n_legs := 1) -> void:
		lag = l
		legs = n_legs

	func push(item, now: float) -> void:
		_seq += 1
		if lag.lost():
			return
		var d: float = lag.one_way()
		if legs > 1:
			d += lag.one_way()
		q.append([now + d, _seq, item])

	## The newest item that has arrived by `now` (null if none arrived this time).
	func pop(now: float):
		var out = null
		var keep: Array = []
		for e in q:
			if e[0] <= now:
				if e[1] > _last:
					_last = e[1]
					out = e[2]
			else:
				keep.append(e)
		q = keep
		return out


## Client side: a UDP relay on 127.0.0.1 between ENet and the real server, run on its own thread so
## packet timing doesn't depend on the frame rate.
class Proxy:
	var lag
	var port := 0
	var _running := false
	var _thread: Thread = null
	var _cl := PacketPeerUDP.new()   # faces our ENet client
	var _sv := PacketPeerUDP.new()   # faces the server

	func _init(l) -> void:
		lag = l

	## Returns the local port to connect ENet to (0 = failed).
	func start(ip: String, server_port: int) -> int:
		if _cl.bind(0, "127.0.0.1") != OK:
			return 0
		if _sv.connect_to_host(ip, server_port) != OK:
			_cl.close()
			return 0
		port = _cl.get_local_port()
		_running = true
		_thread = Thread.new()
		_thread.start(_loop)
		return port

	func stop() -> void:
		_running = false
		if _thread != null and _thread.is_started():
			_thread.wait_to_finish()
		_thread = null
		_cl.close()
		_sv.close()

	func _loop() -> void:
		var up: Array = []     # [due, bytes] client -> server
		var down: Array = []   # server -> client
		var cip := ""
		var cport := 0
		while _running:
			var now := Time.get_ticks_usec() * 0.000001
			while _cl.get_available_packet_count() > 0:
				var pkt := _cl.get_packet()
				cip = _cl.get_packet_ip()
				cport = _cl.get_packet_port()
				if not lag.lost():
					up.append([now + lag.one_way(), pkt])
			while _sv.get_available_packet_count() > 0:
				var pkt := _sv.get_packet()
				if not lag.lost():
					down.append([now + lag.one_way(), pkt])
			up = _flush(up, now, _sv, "", 0)
			if cport != 0:
				down = _flush(down, now, _cl, cip, cport)
			OS.delay_usec(250)

	func _flush(q: Array, now: float, sock: PacketPeerUDP, ip: String, p: int) -> Array:
		var keep: Array = []
		for e in q:
			if e[0] <= now:
				if p != 0:
					sock.set_dest_address(ip, p)
				sock.put_packet(e[1])
			else:
				keep.append(e)
		return keep
