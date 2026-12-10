extends RefCounted
## Golden cases: the byte codecs of scripts/modes/paintball.gd (card P4-PB-01; C#: port/core/Paintball/PaintballCodec.cs,
## tests: port/tests/Paintball/PaintballCodecTests.cs). Both halves run the real code:
##   tracers: _queue_tracer x n + _flush_tracers -> the _c_tr bytes; then the real _c_tr decodes them on a client
##            (my eid, the local-shot window) -> the _start_tracer calls, the fire sounds, gf_late, own_echo_balls.
##   state:   the real _sync over random players -> the _c_state and _c_board bytes (+ net_bytes); the real
##            _c_state / _c_board decode them -> _st, _cl_wind, _cl_sprk, _cl_heads, _cl_rain, board.
##   garbage: random / truncated byte arrays through the three decoders (they must not read past the end).
##   events:  _tell_count (refusal throttle, who gets told), _hit_mark, _hurt_note: the sends and their args.
## Text swaps (the composite only): `Time.get_ticks_msec()` -> `_x_ms`, `AudioS.at(` -> `_x_audio(`,
## `multiplayer.has_multiplayer_peer()` -> `false` (_c_state: the own-state / others-reload hooks are view code).

const Cut = preload("res://tools/port_export/_cut.gd")
const Guns = preload("res://scripts/modes/paintball/guns.gd")
const Maps = preload("res://scripts/modes/paintball/maps.gd")
const PATH := "res://scripts/modes/paintball.gd"
const SRC := "scripts/modes/paintball.gd"

const CONSTS := ["FIRE_SFX"]
const VARS := ["map", "pl", "out", "head_t", "wind", "_sprk_on", "_sprk_phase", "_tr", "net_bytes", "_board_dirty",
	"outs_by", "deaths", "tags", "dmg_by", "heads", "_st", "_cl_wind", "_cl_rain", "_cl_sprk", "_cl_heads", "board",
	"_rain", "_leaves", "_last_local_shot", "gf_late", "_clock", "refusals"]
const FUNCS := ["_fresh", "_ps", "_queue_tracer", "_flush_tracers", "_net_count", "_sync", "_c_state", "_c_board", "_c_tr",
	"_tell_count", "_hit_mark", "_hurt_note"]

const SHIMS := """
const Guns = preload("res://scripts/modes/paintball/guns.gd")


class FakeP:
	var peer_id := 0
	var eid := 0
	var aim := Vector3(0, 0, -1)
	var has_cam := true


class FakeNet:
	var peers := {}
	var bots := {}
	var me := 1
	func is_peer(pid: int) -> bool:
		return peers.has(pid)
	func is_bot(pid: int) -> bool:
		return bots.has(pid)
	func my_id() -> int:
		return me


class FakeGame:
	var players_by_peer := {}


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var teams := {}
var _x_log: Array = []
var _x_ms := 0
var _x_rtt := 0.1
var _x_me = null


func players() -> Array:
	return game.players_by_peer.values()


func _me():
	return _x_me


func _on_my_state(_mine) -> void:
	pass


func _others_reload(_st: Dictionary) -> void:
	pass


func get_tree():
	return null


func _gf_rtt() -> float:
	return _x_rtt


func _x_audio(ev: String, pos: Vector3, size: float) -> void:
	_x_log.append(["audio", ev, [pos.x, pos.y, pos.z], size])


func _start_tracer(from: Vector3, to: Vector3, n: Vector3, team: int, widx: int, hit_eid: int, local: Vector3, sky: bool, look := 0) -> void:
	_x_log.append(["tracer", [from.x, from.y, from.z], [to.x, to.y, to.z], [n.x, n.y, n.z], team, widx, hit_eid,
		null if local == Vector3.INF else [local.x, local.y, local.z], sky, look])


func _send_all(method: String, args: Array) -> void:
	_x_log.append(["all", method, _x_args(args)])


func _send_to(pid: int, method: String, args: Array) -> void:
	_x_log.append(["to", pid, method, _x_args(args)])


func _x_args(args: Array) -> Array:
	var out: Array = []
	for a in args:
		out.append([a.x, a.y, a.z] if a is Vector3 else (Array(a) if a is PackedByteArray else a))
	return out
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body: String = c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_c_tr": [["Time.get_ticks_msec()", "_x_ms"], ["AudioS.at(", "_x_audio("]],
		"_c_state": [["multiplayer.has_multiplayer_peer()", "false"]]}})
	S = c.build("paintball_net", ["extends RefCounted", SHIMS, body])
	return S != null


static func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _q(g: RandomNumberGenerator, a: float, b: float) -> float:
	return roundf(g.randf_range(a, b) * 64.0) / 64.0


func _rv(g: RandomNumberGenerator, s: float) -> Vector3:
	return Vector3(_q(g, -s, s), _q(g, -s, s), _q(g, -s, s))


## Non-finite floats (half-float overflow, garbage bytes) as the strings "nan" / "inf" / "-inf" (JSON has no such numbers).
static func _fin(x):
	if x is float:
		if is_nan(x):
			return "nan"
		if is_inf(x):
			return "inf" if x > 0.0 else "-inf"
		return x
	if x is Array:
		var o: Array = []
		for e in x:
			o.append(_fin(e))
		return o
	if x is Dictionary:
		var o := {}
		for k in x:
			o[k] = _fin(x[k])
		return o
	return x


func _st_out(m) -> Array:
	var st: Array = []
	for pid in m._st:
		var e: Dictionary = m._st[pid]
		st.append([pid, e.hp, e.mag, e.res, e.fl, e.w, e.rl, e.ay])
	var bd: Array = []
	for pid in m.board:
		bd.append([pid, m.board[pid]])
	return [st, _v(m._cl_wind), m._cl_sprk, m._cl_heads, m._cl_rain, bd]


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 3301
	var items: Array = []

	# tracers
	for k in 150:
		var m = S.new()
		m.map = Maps.make("backyard")
		var trs: Array = []
		for i in g.randi_range(1, 9):
			var hit: int = 0 if g.randf() < 0.5 else g.randi_range(1, 5000)
			var tr := [_v(_rv(g, 40.0)), _v(_rv(g, 60.0)), _v(_rv(g, 1.3)), g.randi_range(0, 1), g.randi_range(-1, 3),
				g.randi_range(1, 300), hit, _v(_rv(g, 1.0)), g.randf() < 0.3, g.randf() < 0.2]
			if k % 10 == 0 and i == 0:
				tr[0] = [70000.0, -0.00001, 1e-8]   # out of half-float range / subnormal
			trs.append(tr)
			var a: Array = tr
			m._queue_tracer(Vector3(a[0][0], a[0][1], a[0][2]), Vector3(a[1][0], a[1][1], a[1][2]), Vector3(a[2][0], a[2][1], a[2][2]),
				a[3], a[4], a[5], a[6], Vector3(a[7][0], a[7][1], a[7][2]), a[8], a[9])
		m._flush_tracers()
		var sent: Array = m._x_log.duplicate(true)
		m._x_log.clear()
		var bytes: PackedByteArray = PackedByteArray(sent[0][2][0])
		# decode on a client: me = a shooter half the time; the local-shot window open or not
		var me_eid: int = trs[g.randi_range(0, trs.size() - 1)][5] if g.randf() < 0.5 else -1
		if me_eid >= 0 or g.randf() < 0.5:
			var me = m.FakeP.new()
			me.eid = me_eid if me_eid >= 0 else 9999
			m._x_me = me
		m._x_ms = g.randi_range(0, 100000)
		m._last_local_shot = m._x_ms * 0.001 - [0.0, 0.2, 0.5, 2.0][g.randi_range(0, 3)]
		m._x_rtt = [0.0, 0.1, 0.25][g.randi_range(0, 2)]
		var no_map := k % 37 == 5
		if no_map:
			m.map = null
		m._c_tr(bytes)
		items.append({"id": "tracers#%d" % k, "in": {"tracers": trs, "me_eid": m._x_me.eid if m._x_me != null else null,
			"ms": m._x_ms, "last_local_shot": m._last_local_shot, "rtt": m._x_rtt, "no_map": no_map},
			"out": {"sent": sent, "net_bytes": m.net_bytes, "decoded": _fin(m._x_log.duplicate(true)), "gf_late": m.gf_late,
				"own_echo_balls": m.get_meta("own_echo_balls", 0)}})
	w.write_case("tracers", SRC, items)

	# state + board
	items = []
	for k in 150:
		var m = S.new()
		m.map = Maps.make("park")
		var ps: Array = []
		for i in g.randi_range(0, 10):
			var pid := i + 1 if g.randf() < 0.8 else g.randi_range(100, 2147483647)
			if m.game.players_by_peer.has(pid):
				continue
			var p = m.FakeP.new()
			p.peer_id = pid
			p.aim = Vector3(0, _q(g, -1.3, 1.3), -1)
			m.game.players_by_peer[pid] = p
			var s: Dictionary = m._fresh(pid)
			s.w = ["marker", "slugger", "splatter", "nope"][g.randi_range(0, 3)]
			s.hp = _q(g, -5.0, 300.0)
			s.mag = g.randi_range(-2, 300)
			s.res = g.randi_range(-2, 300)
			s.rl = _q(g, 0.0, 2.0) if g.randf() < 0.4 else 0.0
			s.crouch = g.randf() < 0.3
			s.ads = g.randf() < 0.3
			s.slide = _q(g, 0.0, 0.6) if g.randf() < 0.2 else 0.0
			s.regen = g.randf() < 0.3
			if g.randf() < 0.3:
				m.out[pid] = true
			for dn in ["outs_by", "deaths", "tags", "heads"]:
				if g.randf() < 0.5:
					m.get(dn)[pid] = g.randi_range(0, 70000)
			if g.randf() < 0.5:
				m.dmg_by[pid] = _q(g, 0.0, 70000.0)
			if g.randf() < 0.9:
				m.teams[pid] = g.randi_range(0, 1)
			ps.append({"pid": pid, "w": s.w, "hp": s.hp, "mag": s.mag, "res": s.res, "rl": s.rl, "crouch": s.crouch,
				"ads": s.ads, "slide": s.slide, "regen": s.regen, "out": m.out.get(pid, false), "ay": p.aim.y,
				"outs": m.outs_by.get(pid, 0), "deaths": m.deaths.get(pid, 0), "tags": m.tags.get(pid, 0),
				"dmg": m.dmg_by.get(pid, 0.0), "heads": m.heads.get(pid, 0), "team": m.teams.get(pid, -1)})
		m._sprk_on = g.randf() < 0.4
		m._sprk_phase = _q(g, 0.0, 6.28)
		m.wind = Vector3(_q(g, -20, 20), 0, _q(g, -20, 20))
		m.head_t = [_q(g, 0.0, 2.0) if g.randf() < 0.3 else 0.0, _q(g, 0.0, 2.0) if g.randf() < 0.3 else 0.0]
		m._board_dirty = g.randf() < 0.7
		var dirty: bool = m._board_dirty
		m._sync()
		var sent: Array = m._x_log.duplicate(true)
		m._x_log.clear()
		var c = S.new()
		for snd in sent:
			if snd[1] == "_c_state":
				c._c_state(PackedByteArray(snd[2][0]))
			elif snd[1] == "_c_board":
				c._c_board(PackedByteArray(snd[2][0]))
		items.append({"id": "state#%d" % k, "in": {"players": ps, "sprk_on": m._sprk_on, "sprk_phase": m._sprk_phase,
			"wind": _v(m.wind), "head_t": m.head_t, "board_dirty": dirty},
			"out": {"sent": sent, "net_bytes": m.net_bytes, "board_dirty": m._board_dirty, "decoded": _fin(_st_out(c))}})
	w.write_case("state", SRC, items)

	# garbage through the decoders
	items = []
	for k in 120:
		var b := PackedByteArray()
		var n: int = [0, 1, 8, 9, 10, 19, 20, 24, 25, 30, 31, 32, 50, 56][k % 14] if k < 70 else g.randi_range(0, 80)
		for i in n:
			b.append(g.randi_range(0, 255))
		var c = S.new()
		c.map = Maps.make("backyard")
		c._c_state(b)
		c._c_board(b)
		c._c_tr(b)
		items.append({"id": "garbage#%d" % k, "in": {"bytes": Array(b)}, "out": {"state": _fin(_st_out(c)), "tr": _fin(c._x_log.duplicate(true))}})
	w.write_case("garbage", SRC, items)

	# events
	items = []
	for k in 60:
		var m = S.new()
		var p = m.FakeP.new()
		p.peer_id = g.randi_range(1, 4)
		p.has_cam = g.randf() < 0.8
		if g.randf() < 0.8:
			m.Net.peers[p.peer_id] = true
		if g.randf() < 0.3:
			m.Net.bots[p.peer_id] = true
		var s: Dictionary = m._fresh(p.peer_id)
		var ops: Array = []
		for i in g.randi_range(1, 12):
			m._clock += [0.0, 0.05, 0.1, 0.2][g.randi_range(0, 3)]
			var op := g.randi_range(0, 2)
			if op == 0:
				var why: int = [0, 1, 2, 4][g.randi_range(0, 3)]
				s.mag = g.randi_range(0, 20)
				s.fired = g.randi_range(0, 99)
				ops.append(["tell", m._clock, why, s.mag, s.fired])
				m._tell_count(p, s, why)
			elif op == 1:
				var at := _rv(g, 20.0)
				var a := [g.randi_range(0, 5), g.randi_range(0, 200), g.randf() < 0.5, g.randf() < 0.5, _v(at)]
				ops.append(["hm", m._clock] + a)
				m._hit_mark(a[0], a[1], a[2], a[3], at)
			else:
				var fr := _rv(g, 20.0)
				var a := [g.randi_range(0, 5), _v(fr), g.randi_range(0, 200)]
				ops.append(["hurt", m._clock] + a)
				m._hurt_note(a[0], fr, a[2])
		items.append({"id": "events#%d" % k, "in": {"pid": p.peer_id, "has_cam": p.has_cam, "peer": m.Net.peers.has(p.peer_id),
			"bot": m.Net.bots.has(p.peer_id), "ops": ops}, "out": {"sent": m._x_log.duplicate(true), "refusals": m.refusals,
			"ref_t": s.get("ref_t", null)}})
	w.write_case("events", SRC, items)
