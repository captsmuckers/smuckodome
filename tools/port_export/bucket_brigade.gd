extends RefCounted
## Golden cases: the pure parts of games/bucket_brigade/game.gd (C#: port/core/Modes/BucketBrigade/BucketRules.cs,
## tests: port/tests/Modes/BucketBrigade/BucketRules*Tests.cs).
##   consts:   tunables.
##   misc:     side, pool_c, noz, _flat, _bucket_home, _pool_at, round_spawn, home_dir, bench_spot, spawn_data's team
##             pick, timeout_winners, hud's pool bars, _rounded.
##   tap:      _best_tap(pos) over random players.
##   bots:     bot_input(pid, t) over random states (its raid timers draw from the global generator: seeded).
##   sessions: 20 seeded rounds through the real round_tick (hands and steals, _player_tick's sprint push and pool
##             sloshing, _bucket_tick's throws, splashes, pours, spills, taps, idle resets, the full pool), with
##             fixed random players and buckets every tick, plus on_slap and on_prop_fell. After every tick the rules
##             state and every engine call (release, force, impulse, knock, reset_prop, bucket mass, sounds with
##             their pitch, announce, end_round) in order.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/bucket_brigade/game.gd"
const SRC := "games/bucket_brigade/game.gd"

const CONSTS := ["ROUND_T", "BUCKET_L", "FILL_RATE", "POUR_RATE", "WALK_SPILL", "WALK_FREE", "SPRINT_V", "SPRINT_SPILL",
	"JOLT_DV", "JOLT_K", "TIP_UP", "TIP_RATE", "HIT_SPILL", "STEAL_SPILL", "THROWN_V", "SPLASH_R", "SPLASH_MIN",
	"SPLASH_KEEP", "SLOSH_L", "SLOSH_CD", "STEAL_LOCK", "MAX_PLAYERS", "POOL_CAP_BASE", "POOL_CAP_PER", "IDLE_RESET",
	"HX", "HZ", "POOL_X", "POOL_R", "RIM_H", "POST_H", "GAUGE_H", "NOZ_Y", "NOZ_R", "NOZ_FILL_R", "B_R", "B_H", "B_NAME",
	"HANDLE", "BOT_NAMES"]
const VARS := ["pool", "cap", "buckets", "lvl", "holder", "thrower", "fly_t", "_pv", "_rel_t", "_rel_by", "_idle",
	"_fx_acc", "_fx_t", "_wob", "_slosh_cd", "_steal_t", "my_bots", "_bstate", "_bt", "_prev_b", "poured", "spilled",
	"stolen", "sloshed", "splashed", "total", "_lab", "_fill_snd", "_fill_glug", "_pool_q", "_held_last"]
const FUNCS := ["_init", "side", "pool_c", "noz", "pname_of", "_flat", "spawn_data", "bench_spot", "home_dir",
	"spawn_point", "round_spawn", "_bucket_home", "round_tick", "_player_tick", "_bucket_tick", "_nearest_under", "_home",
	"_pool_at", "_pour", "_spill", "_splash", "on_slap", "on_prop_fell", "timeout_winners", "hud", "_rounded",
	"bot_input", "_best_tap"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var team := 0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var aim_flat := Vector3(0, 0, -1)
	var knocked := 0.0
	var benched := false
	var mass := 1.0
	var grab_target = null
	var grab_lock := false
	var grab_local := Vector3.ZERO
	var _x_log: Array = []
	func _release() -> void:
		_x_log.append(["release", peer_id])
		grab_target = null
	func apply_central_force(v: Vector3) -> void:
		_x_log.append(["force", peer_id, [v.x, v.y, v.z]])
	func apply_central_impulse(v: Vector3) -> void:
		_x_log.append(["imp", peer_id, [v.x, v.y, v.z]])
	func knock(t: float) -> void:
		_x_log.append(["knock", peer_id, t])
	func has_meta2(_k) -> bool:
		return true


class FakeBasis:
	var y := Vector3.UP


class FakeBucket:
	var eid := 0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var global_basis = FakeBasis.new()
	var inertia := Vector3.ONE
	var _x_log: Array = []
	var _mass := 1.5
	var mass: float:
		get:
			return _mass
		set(v):
			_mass = v
			_x_log.append(["mass", eid, v])


class FakeNet:
	var players := {}
	var lab := ""
	var peers := {}
	func is_peer(pid: int) -> bool:
		return peers.has(pid)


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass
	func sfx(k: String, _p: Vector3, _v := 1.0, pitch := 1.0) -> void:
		_x_log.append(["sfx", k, pitch])


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var phase := "play"
var round_n := 1
var teams := {}
var team_plan := {}
var _x_hud := {}


func _init_super() -> void:
	pass


func respawn(p, where = null) -> void:
	game._x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func reset_prop(prop, pos: Vector3) -> void:
	game._x_log.append(["reset", prop.eid, [pos.x, pos.y, pos.z]])
	prop.global_position = pos
	prop.linear_velocity = Vector3.ZERO
	prop.angular_velocity = Vector3.ZERO


func end_round(winners: Array) -> void:
	game._x_log.append(["end", winners.duplicate()])


func _log(_msg: String) -> void:
	pass
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_init": [["super._init()", "_init_super()"]],
		"hud": [["super.hud()", "_x_hud.duplicate()"]],
		"on_slap": [["b.has_meta(\"is_player\")", "b.has_meta2(\"is_player\")"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"consts": ["TEAM_NAMES", "TEAM_COLORS"],
		"funcs": ["players", "team_of", "team_ids", "team_players", "team_spawn_data"]})
	S = c.build("bucket_brigade", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _drain(m) -> Array:
	var calls: Array = m.game._x_log.duplicate()
	m.game._x_log.clear()
	return calls


func _q(x: float) -> float:
	return roundf(x * 32.0) / 32.0


func _qv(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


func _body(m, pid: int, team: int, pos: Vector3, nm := ""):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.team = team
	p.global_position = pos
	p._x_log = m.game._x_log
	m.game.players_by_peer[pid] = p
	m.teams[pid] = team
	return p


func _bucket(m, eid: int, pos: Vector3, litres: float):
	var b = m.FakeBucket.new()
	b.eid = eid
	b.global_position = pos
	b._x_log = m.game._x_log
	m.buckets.append(b)
	m.lvl[eid] = litres
	return b


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		var v = m.get(c)
		out[c.to_lower()] = Cut.v3(v) if v is Vector3 else v
	out["round_time"] = m.round_time
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var items: Array = []
	for t in 2:
		items.append({"id": "side %d" % t, "in": {"op": "side", "t": t}, "out": {"v": [m.side(t), Cut.v3(m.pool_c(t))]}})
	for k in 4:
		items.append({"id": "noz %d" % k, "in": {"op": "noz", "k": k}, "out": {"v": Cut.v3(m.noz(k))}})
	for n in range(1, 13):
		for i in n:
			items.append({"id": "home %d/%d" % [i, n], "in": {"op": "home", "i": i, "n": n}, "out": {"v": Cut.v3(m._bucket_home(i, n))}})
	for k in 200:
		var a := _qv(Vector3(g.randf_range(-12, 12), g.randf_range(-1, 3), g.randf_range(-3, 3)))
		if k % 3 == 0:
			a = m.pool_c(k % 2) + _qv(Vector3(g.randf_range(-1.8, 1.8), g.randf_range(-0.5, 3.0), g.randf_range(-1.8, 1.8)))
		var b := _qv(Vector3(g.randf_range(-12, 12), g.randf_range(-1, 3), g.randf_range(-8, 8)))
		items.append({"id": "pool_at#%d" % k, "in": {"op": "pool_at", "a": Cut.v3(a), "b": Cut.v3(b)},
			"out": {"v": [m._pool_at(a), m._flat(a, b)]}})
	items.append({"id": "bench", "in": {"op": "bench"}, "out": {"v": Cut.v3(m.bench_spot(null))}})
	for k in 50:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(1, 12):
			var pid := 10 + g.randi_range(0, 40)
			if m.teams.has(pid):
				continue
			var t := g.randi_range(0, 1)
			var hasb := g.randf() < 0.85
			if hasb:
				_body(m, pid, t, Vector3.ZERO)
			else:
				m.teams[pid] = t
			rows.append([pid, t, hasb])
		var froms: Array = []
		var spots: Array = []
		for r in rows:
			var from := _qv(Vector3(g.randf_range(-13, 13), 1, g.randf_range(-8, 8)))
			froms.append(Cut.v3(from))
			spots.append([Cut.v3(m.round_spawn(r[0], 0)), Cut.v3(m.home_dir(r[1], from))])
		items.append({"id": "spawn#%d" % k, "in": {"op": "spawn", "rows": rows, "froms": froms}, "out": {"v": spots}})
	for k in 120:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(0, 8):
			var pid := 30 + j
			var bot := g.randf() < 0.5
			var hasb := g.randf() < 0.85
			var t := g.randi_range(0, 1)
			m.teams[pid] = t
			if bot:
				m.my_bots.append(pid)
			if hasb:
				_body(m, pid, t, Vector3.ZERO)
			rows.append([pid, t, bot, hasb])
		var peer := g.randf() < 0.85
		if peer:
			m.Net.peers[77] = true
		var already := g.randi_range(0, 1) if g.randf() < 0.1 else -1
		if already >= 0:
			m.teams[77] = already
		items.append({"id": "team#%d" % k, "in": {"op": "team", "rows": rows, "peer": peer, "already": already},
			"out": {"v": m.spawn_data(77).team}})
	for k in 60:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(0, 8):
			_body(m, 50 + j, g.randi_range(0, 1), Vector3.ZERO)
			rows.append([50 + j, m.teams[50 + j]])
		m.pool = [_q(g.randf_range(0, 150)), _q(g.randf_range(0, 150))]
		if k % 5 == 0:
			m.pool[1] = m.pool[0] + [0.0, 0.25, 0.5, -0.4][k % 4]
		m.cap = [60.0, 90.0, 150.0, 0.5][k % 4]
		var d := {}
		for j in g.randi_range(0, 5):
			d[60 + j] = g.randf_range(-1.0, 4.0) if g.randf() < 0.8 else float(g.randi_range(0, 3)) + 0.5
		var bars: Array = []
		for bar in m.hud().bars:
			bars.append([bar.text, bar.v])
		items.append({"id": "rules#%d" % k, "in": {"op": "rules", "rows": rows, "pool": m.pool, "cap": m.cap, "d": _pairs(d)},
			"out": {"v": [m.timeout_winners(), bars, _pairs(m._rounded(d))]}})
	w.write_case("misc", SRC, items)

	items = []
	for k in 150:
		m = S.new()
		var rows: Array = []
		for j in g.randi_range(0, 8):
			var pos := _qv(Vector3(g.randf_range(-2, 2), 1, g.randf_range(-2, 2)))
			_body(m, 70 + j, 0, pos)
			rows.append(Cut.v3(pos))
		var pos := _qv(Vector3(g.randf_range(-4, 4), 1, g.randf_range(-4, 4)))
		if k % 10 == 0 and not rows.is_empty():
			pos = m.game.players_by_peer[70].global_position
		items.append({"id": "tap#%d" % k, "in": {"rows": rows, "pos": Cut.v3(pos)}, "out": {"tap": m._best_tap(pos)}})
	w.write_case("tap", SRC, items)

	items = []
	for k in 400:
		items.append(_bot_item(g, k))
	w.write_case("bots", SRC, items)

	items = []
	for sc in 16:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _rand_bucket_pos(m, g: RandomNumberGenerator) -> Dictionary:
	var r := g.randf()
	var pos: Vector3
	var up := 1.0
	var v := _qv(Vector3(g.randf_range(-2, 2), g.randf_range(-0.5, 0.5), g.randf_range(-2, 2)))
	if r < 0.3:
		pos = m.noz(g.randi_range(0, 3)) + Vector3(g.randf_range(-0.45, 0.45), 0.2, g.randf_range(-0.45, 0.45))
	elif r < 0.55:
		pos = m.pool_c(g.randi_range(0, 1)) + Vector3(g.randf_range(-1.7, 1.7), 0.8, g.randf_range(-1.7, 1.7))
	elif r < 0.9:
		pos = Vector3(g.randf_range(-12, 12), 0.3, g.randf_range(-7, 7))
	else:
		pos = Vector3(g.randf_range(-16, 16), g.randf_range(-3, 3), g.randf_range(-10, 10))
	if g.randf() < 0.1:
		up = g.randf_range(0.0, 0.8)
	if g.randf() < 0.15:
		v = _qv(Vector3(g.randf_range(-8, 8), g.randf_range(-1, 3), g.randf_range(-8, 8)))
	return {"pos": _qv(pos), "up": _q(up), "vel": v}


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 6600 + sc
	seed(s)
	var rows: Array = []
	var n := g.randi_range(2, 6)
	for j in n:
		var pid := 80 + j
		var t := j % 2 if g.randf() < 0.85 else g.randi_range(0, 1)
		var kind := g.randi_range(0, 1)
		var nm := "W%d" % j
		_body(m, pid, t, _qv(Vector3(g.randf_range(-10, 10), 1, g.randf_range(-6, 6))), nm if kind == 1 else "")
		m.game.players_by_peer[pid].mass = 70.0
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		rows.append([pid, t, kind, nm])
	m.cap = [30.0, 60.0, 120.0][g.randi_range(0, 2)]
	var nb := g.randi_range(2, 6)
	var bks: Array = []
	for i in nb:
		var l := _q(g.randf_range(0, 10)) if g.randf() < 0.7 else 0.0
		_bucket(m, 500 + i, m._bucket_home(i, nb), l)
		bks.append(l)
	var hi_p: float = 0.97 if sc % 2 == 0 else 0.8
	m.pool = [_q(g.randf_range(0, m.cap * hi_p)), _q(g.randf_range(0, m.cap * hi_p))]
	var pool0: Array = m.pool.duplicate()
	var ops: Array = []
	var steps: Array = []
	var holds := {}
	var flying := {}
	for k in g.randi_range(120, 300):
		var dt := 1.0 / 60.0 if g.randf() < 0.6 else g.randf_range(0.05, 0.2)
		var op := {"dt": dt}
		var roll := g.randf()
		if roll < 0.03:
			var pid: int = rows[g.randi_range(0, rows.size() - 1)][0]
			var p = m.game.players_by_peer[pid]
			op["slap"] = pid
			m.on_slap(m.game.players_by_peer[rows[0][0]], p)
		elif roll < 0.04:
			var i := g.randi_range(0, nb - 1)
			op["fell"] = i
			m.on_prop_fell(m.buckets[i])
		var bl: Array = []
		for b in m.buckets:
			var bp := _rand_bucket_pos(m, g) if g.randf() < 0.25 else {"pos": b.global_position, "up": b.global_basis.y.y,
				"vel": _qv(b.linear_velocity + Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))}
			var fl: int = flying.get(b.eid, 0)
			if fl > 0:   # just let go: a throw flies a few ticks, then lands (slow)
				flying[b.eid] = fl - 1
				bp["vel"] = _qv(Vector3(6.5, 1.0, 0.5)) if fl > 1 else Vector3(0.5, 0, 0)
				bp["pos"] = _qv(b.global_position + Vector3(0.3, 0, 0))
			b.global_position = bp.pos
			b.global_basis.y = Vector3(0, bp.up, 0)
			b.linear_velocity = bp.vel
			if g.randf() < 0.1:
				b.set_meta("last_toucher", rows[g.randi_range(0, rows.size() - 1)][0])
			bl.append([Cut.v3(bp.pos), bp.up, Cut.v3(bp.vel), b.get_meta("last_toucher", 0)])
		var pl: Array = []
		for r in rows:
			var p = m.game.players_by_peer[r[0]]
			var hi: int = holds.get(r[0], -1)
			if g.randf() < 0.15:
				hi = g.randi_range(-1, nb - 1)
			holds[r[0]] = hi
			p.grab_target = m.buckets[hi] if hi >= 0 else null
			if hi >= 0:
				p.global_position = m.buckets[hi].global_position + Vector3(0.4, 0.2, 0.0)
			elif g.randf() < 0.2:
				p.global_position = _qv(Vector3(g.randf_range(-12, 12), 1, g.randf_range(-7, 7)))
				if g.randf() < 0.4:
					p.global_position = m.pool_c(g.randi_range(0, 1)) + _qv(Vector3(g.randf_range(-2.5, 2.5), 0, g.randf_range(-2.5, 2.5)))
			p.linear_velocity = _qv(Vector3(g.randf_range(-6, 6), 0, g.randf_range(-6, 6)))
			p.aim_flat = _qv(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
			p.knocked = 0.0 if g.randf() < 0.9 else 0.5
			p.benched = g.randf() < 0.03
			var b := 0
			var rb := g.randf()
			if rb < 0.1:
				b = 16
			elif rb < 0.25:
				b = 4
			elif rb < 0.4:
				b = g.randi_range(0, 31)
			var mv := _qv(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
			m.game.inputs[r[0]] = {"b": b, "m": Vector2(mv.x, mv.z)}
			pl.append([r[0], hi, Cut.v3(p.global_position), Cut.v3(p.linear_velocity), Cut.v3(p.aim_flat), p.knocked, p.benched,
				b, [mv.x, mv.z]])
		op["buckets"] = bl
		op["players"] = pl
		m._bt += dt
		m.round_tick(dt)
		for r in rows:   # a release this tick drops the bucket: the next tick starts empty-handed
			if m.game.players_by_peer[r[0]].grab_target == null:
				holds[r[0]] = -1
		for i in nb:
			if m.holder.get(m.buckets[i].eid, 0) != 0 and g.randf() < 0.08:
				for r in rows:
					if holds[r[0]] == i:
						holds[r[0]] = -1
				flying[m.buckets[i].eid] = g.randi_range(2, 6)
		ops.append(op)
		var st := {"calls": _drain(m)}
		var big := false
		for c in st.calls:
			if not c[0] in ["force", "mass", "sfx", "release"]:
				big = true
		if k % 12 == 0 or big:
			st["state"] = _state(m)
		steps.append(st)
		if m.pool[0] >= m.cap or m.pool[1] >= m.cap:
			break   # (the round machine ends the round)
	return {"id": "session#%d seed=%d" % [sc, s], "in": {"seed": s, "rows": rows, "cap": m.cap, "lvl": bks, "pool": pool0,
		"ops": ops}, "out": {"steps": steps}}


func _state(m) -> Dictionary:
	var grab: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		grab.append([pid, m.buckets.find(p.grab_target) if p.grab_target != null else -1, p.grab_lock])
	var bk: Array = []
	for b in m.buckets:
		bk.append([b.eid, Cut.v3(b.global_position), b.mass])
	var pv: Array = []
	for e in m._pv:
		pv.append([e, Cut.v3(m._pv[e])])
	var held: Array = []
	for pid in m._held_last:
		held.append([pid, m._held_last[pid].eid])
	return {"pool": m.pool.duplicate(), "wob": m._wob.duplicate(), "lvl": _pairs(m.lvl), "holder": _pairs(m.holder),
		"thrower": _pairs(m.thrower), "fly_t": _pairs(m.fly_t), "pv": pv, "rel_t": _pairs(m._rel_t), "rel_by": _pairs(m._rel_by),
		"idle": _pairs(m._idle), "fx_acc": _pairs(m._fx_acc), "fx_t": _pairs(m._fx_t), "slosh_cd": _pairs(m._slosh_cd),
		"steal_t": _pairs(m._steal_t), "prev_b": _pairs(m._prev_b), "poured": _pairs(m.poured), "spilled": _pairs(m.spilled),
		"stolen": _pairs(m.stolen), "sloshed": _pairs(m.sloshed), "splashed": _pairs(m.splashed), "total": m.total.duplicate(),
		"pool_q": m._pool_q.duplicate(), "fill_snd": _pairs(m._fill_snd), "fill_glug": _pairs(m._fill_glug), "held": held,
		"grab": grab, "buckets": bk}


func _bot_item(g: RandomNumberGenerator, k: int) -> Dictionary:
	var m = S.new()
	var s := 1200 + k
	seed(s)
	m.phase = "play" if g.randf() < 0.95 else "post"
	var rows: Array = []
	var n := g.randi_range(1, 6)
	for j in n:
		var pos := _qv(Vector3(g.randf_range(-12, 12), 1, g.randf_range(-7, 7)))
		_body(m, 90 + j, g.randi_range(0, 1), pos)
		rows.append([90 + j, m.teams[90 + j], Cut.v3(pos)])
	var bks: Array = []
	for i in g.randi_range(0, 6):
		var bp := _rand_bucket_pos(m, g)
		var b = _bucket(m, 600 + i, bp.pos, _q(g.randf_range(0, 10)) if g.randf() < 0.7 else 0.0)
		var h := -1
		if g.randf() < 0.4:
			h = g.randi_range(0, n - 1)
			m.game.players_by_peer[90 + h].grab_target = b
			b.global_position = m.game.players_by_peer[90 + h].global_position + Vector3(0.4, 0.2, 0)
		var hp: int = 0 if g.randf() < 0.6 else rows[g.randi_range(0, n - 1)][0]
		if hp != 0:
			m.holder[b.eid] = hp
		bks.append([Cut.v3(b.global_position), m.lvl[b.eid], h, hp])
	var pid := 90 if g.randf() < 0.95 else 99
	var bs = null
	if g.randf() < 0.7:
		bs = [_q(g.randf_range(0, 60)), _q(g.randf_range(0, 60)), g.randi_range(-1, 1)]
		m._bstate[pid] = {"raid_at": bs[0], "raid_end": bs[1]}
		if bs[2] >= 0:
			m._bstate[pid]["go"] = bs[2] == 1
	var t := _q(g.randf_range(0.0, 60.0))
	var d: Dictionary = m.bot_input(pid, t)
	var st = m._bstate.get(pid)
	return {"id": "bot#%d" % k, "in": {"seed": s, "phase": m.phase, "rows": rows, "buckets": bks, "pid": pid, "bstate": bs, "t": t},
		"out": {"m": Cut.v2(d.get("m", Vector2.ZERO)), "a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0)),
			"bstate": [st.raid_at, st.raid_end, (1 if st.go else 0) if st.has("go") else -1] if st != null else null}}
