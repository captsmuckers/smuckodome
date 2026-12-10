extends RefCounted
## Golden cases: the pure core of games/big_rick/game.gd (C#: port/core/Modes/BigRick/RickRules.cs,
## tests: port/tests/Modes/BigRick/RickRulesTests.cs).
##   consts:   the tunables (courses, notches, radii, HP, tells, callouts, attacks, keg, dessert), FOOD (name, mass,
##             damage), GRILL_FOOD / TABLE_FOOD, the backyard layout, VOICE.
##   statics:  _flat / _flat3, _seg_dist, _fly, _closest, _height_at, _in_wedge, _cake_status, _sumf / _sum.
##   hp:       _hp_for over difficulties and crew sizes; _rescale_hp / _resize_hp sequences (joins, leaves, damage).
##   rules:    _course_i, _tell_len, round_spawn, bench_spot, _round_result_text, _match_decided, _food_cap,
##             _attack_options (+ _more, _m4, _chug_wanted) over random states.
##   downs:    16 seeded lawns: down_player, _tick_downs (getting up by the clock or tapping jump, WIPE), on_slap
##             revives, the laugh trigger, the up grace, players leaving / benched.
##   supply:   6 seeded supply runs: _tick_supply (grill flips, table stock, decals), _spawn_food with _cap_food /
##             _drop_food, food moving, held, landing (the flight itself is _tick_food: engine side for now) or gone.
##   fight:    16 seeded fights: damage, aggro, _pick_target, _choose_attack (its _start is recorded, not run) with
##             bodies moving, players DOWN / held / eaten / benched, the clock, the course.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). Rick's body
## (rick.gd) is a fake with a position. The global generator is seeded with seed(s) per fight.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/big_rick/game.gd"
const SRC := "games/big_rick/game.gd"

const CONSTS := ["COURSES", "COURSE_TIME", "NOTCH", "MOUTH_R", "WIDE_R", "HEAD_R", "BOOP", "HP_SCALE", "DIFFICULTY_HP",
	"ASSIST_R", "ASSIST_K", "FLIP_EVERY", "TABLE_EVERY", "TABLE_STOCK", "OOB_T", "TELL", "CALLOUT", "SWAT_R", "SWAT_HALF",
	"BURP_R", "BURP_HALF", "LAUGH_T", "DOWN_T", "WIPE_HEAL", "REVIVE_SLAPS", "UP_GRACE", "AGGRO_BOOP", "AGGRO_ANKLE",
	"WALK_SPEED", "STOMP_R", "GRAB_R", "LIFT_T", "RESCUE_HITS", "CHEW_T", "SNACK_DMG", "SNACK_CAP", "HOSE_TETHER",
	"WOBBLE_RATE", "SELF_PUMP", "PSI_UP", "PSI_DOWN", "TRICKLE", "WOBBLE_DECAY", "TIPPED_T", "FACE_SLAP", "CHUG_HEAL",
	"CHUG_MAX", "FLOP_W", "FLOP_L", "FLOP_LIE", "CANNON_AT", "CANNON_AIR", "POOL_SIT", "WAVE_SPEED", "WAVE_MAX", "WAVE_H",
	"FINISH_AT", "CAKE_SPOT", "FINALE_SPOT", "CAKE_R", "CAKE_BURP", "HALF", "GRILL", "GRILL_SIZE", "RICK_HOME", "DECK_LO",
	"DECK_HI", "DECK_Y", "TABLES", "KEGS", "TRAMP", "TRAMP_R", "POOL", "POOL_R", "COOLER", "FOOD", "GRILL_FOOD",
	"TABLE_FOOD", "VOICE"]
const VARS := ["total", "awake", "_now", "_won", "_yaw", "_target", "dealt", "_cool", "_last_atk", "_last_atk2", "_down",
	"_aggro", "_held_pid", "_eaten_pid", "_snack_cd", "_hoses", "_chug_cd", "_unmanned_t", "_cannon_done", "_jobs",
	"_laugh_cd", "_laugh_pending", "_attacks_on", "_prev_b", "_up_t", "medic", "downs", "wipes", "_flip_t", "_table_t",
	"_food", "_food_order", "_decals"]
const FUNCS := ["_init", "_player", "_crew_n", "_flat", "_flat3", "_seg_dist", "_course_i", "_match_decided",
	"timeout_winners", "_round_result_text", "round_spawn", "pname_of", "_hp_for", "_rescale_hp", "_resize_hp",
	"recompute_target", "bench_spot", "_choose_attack", "_attack_options", "_tell_len", "_hittable", "_in_wedge",
	"_aggro_add", "_pick_target", "_food_cap", "_damage", "_fly", "_closest", "_height_at", "_attack_options_more",
	"_chug_wanted", "_attack_options_m4", "_cake_status", "_sumf", "_sum", "_in_play", "_maybe_laugh", "down_player",
	"_tick_downs", "_back_up", "on_slap", "_spawn_food", "_cap_food", "_drop_food", "_stock_table", "_grill_flip",
	"_tick_supply", "_add_decal"]

const SHIMS := """
const ROUNDS := 3


class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var knocked := 0.0
	var _x_log: Array = []
	func knock(t: float) -> void:
		knocked = maxf(knocked, t)
		_x_log.append(["knock", peer_id, t])


class FakeRick:
	var global_position := Vector3.ZERO


class FakeNet:
	var players := {}
	var lab := ""
	var short_rounds := false


class FakeE:
	var eid := 0
	var global_position := Vector3.ZERO


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var entities := {}
	var _eid := 6000
	var _x_log: Array = []
	func spawn(_kind: String, xf: Transform3D, data: Dictionary):
		_eid += 1
		var e := FakeE.new()
		e.eid = _eid
		e.global_position = xf.origin
		entities[e.eid] = e
		var v = data.get("vel", null)
		_x_log.append(["spawn", e.eid, data.name, [xf.origin.x, xf.origin.y, xf.origin.z], [v.x, v.y, v.z] if v != null else null,
			[xf.basis.x.x, xf.basis.x.y, xf.basis.x.z]])
		return e
	func despawn(id) -> void:
		entities.erase(id)
		_x_log.append(["despawn", id])
	var said: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])
	func fx(_k: String, _p: Vector3, _s := 1.0) -> void:
		pass


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var rick = FakeRick.new()
var round_time := 0.0
var round_left := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var round_n := 1
var _x_every: Array = []
var _x_bench := {}
var _x_difficulty = "normal"
var _x_log: Array = []


func everyone() -> Array:
	return _x_every.duplicate()


func in_round(pid: int) -> bool:
	return not _x_bench.has(pid)


func setting(_id: String):
	return _x_difficulty


func add_points(pid: int, n: float) -> void:
	_x_log.append(["points", pid, n])


func _start(id: String, tp) -> void:
	_x_log.append(["start", id, tp.peer_id])


func _voice(n: String, _at = null) -> void:
	_x_log.append(["voice", n] + ([[_at.x, _at.y, _at.z]] if _at != null else []))


func _lab_t_hit(_pid: int, _by: String) -> void:
	pass


func _sound(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	_x_log.append(["sound", event, [pos.x, pos.y, pos.z], size, pitch])


func _fx_all(method: String, args: Array) -> void:
	var a: Array = []
	for x in args:
		a.append([x.x, x.y, x.z] if x is Vector3 else x)
	_x_log.append(["fx", method, a])
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS,
		"swaps": {"_init": [["super._init()", "pass"]],
			"pname_of": [["return super(pid)", "return _mode_pname_of(pid)"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of"], "rename": {"pname_of": "_mode_pname_of"}})
	S = c.build("big_rick", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _vv(v) -> Array:
	return Cut.v3(v)


static func _q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var food: Array = []
	for k in m.FOOD:
		food.append([k, m.FOOD[k].name, m.FOOD[k].model, m.FOOD[k].mass, m.FOOD[k].dmg])
	var out := {"food": food}
	for c in CONSTS:
		if c == "FOOD":
			continue
		var v = m.get(c)
		if v is Vector3:
			v = _vv(v)
		elif v is Vector2:
			v = Cut.v2(v)
		elif v is Array and not v.is_empty() and v[0] is Vector3:
			v = v.map(func(x): return _vv(x))
		out[c.to_lower()] = v
	out["round_time_init"] = m.round_time
	out["cam_dist"] = m.cam_dist
	out["cam_pitch"] = m.cam_pitch
	out["spawn_center"] = _vv(m.spawn_center)
	out["kill_y"] = m.kill_y
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 3814
	var items: Array = []
	for k in 300:
		var a := _q(Vector3(g.randf_range(-10, 10), g.randf_range(0, 5), g.randf_range(-10, 10)))
		var b := _q(Vector3(g.randf_range(-10, 10), g.randf_range(0, 5), g.randf_range(-10, 10)))
		if k % 30 == 0:
			b = a
		var c := _q(Vector3(g.randf_range(-10, 10), g.randf_range(0, 5), g.randf_range(-10, 10)))
		var yaw := g.randf_range(-7, 7)
		var r := g.randf_range(0.5, 15.0)
		var half := g.randf_range(10.0, 90.0)
		items.append({"id": "geo#%d" % k, "in": {"kind": "geo", "a": _vv(a), "b": _vv(b), "c": _vv(c), "yaw": yaw, "r": r, "half": half},
			"out": {"seg": m._seg_dist(a, b, c), "flat": Cut.v2(m._flat(a)), "flat3": _vv(m._flat3(a)), "wedge": m._in_wedge(c, a, yaw, r, half)}})
	for k in 120:
		var p0 := _q(Vector3(g.randf_range(-8, 8), g.randf_range(0.5, 4.0), g.randf_range(-2, 14)))
		var v0 := _q(Vector3(g.randf_range(-8, 8), g.randf_range(-2, 14), g.randf_range(-16, 4)))
		var tgt := _q(Vector3(g.randf_range(-3, 3), g.randf_range(3, 8), g.randf_range(-5, 0)))
		var t := g.randf_range(0.0, 2.5)
		items.append({"id": "throw#%d" % k, "in": {"kind": "throw", "p0": _vv(p0), "v0": _vv(v0), "tgt": _vv(tgt), "t": t},
			"out": {"fly": _vv(m._fly(p0, v0, t)), "closest": m._closest(p0, v0, tgt), "height": m._height_at(p0, v0, tgt)}})
	for k in 6:
		items.append({"id": "cake %d" % k, "in": {"kind": "cake", "k": k}, "out": {"status": m._cake_status(k)}})
	for k in 40:
		var d := {}
		for j in g.randi_range(0, 6):
			d[10 + j] = g.randf_range(0.0, 40.0) if g.randf() < 0.7 else float(g.randi_range(0, 9))
		items.append({"id": "sum#%d" % k, "in": {"kind": "sum", "d": _pairs(d)}, "out": {"sumf": m._sumf(d), "sum": m._sum(d)}})
	w.write_case("statics", SRC, items)

	items = []
	for diff in ["easy", "normal", "hard", "", "bogus"]:
		for n in [0.0, 1.0, 2.0, 2.5, 3.0, 4.0, 5.0, 7.0, 8.0, 12.0, 16.0]:
			m = S.new()
			m._x_difficulty = diff
			items.append({"id": "hp %s %s" % [diff, n], "in": {"kind": "hp", "diff": diff, "n": n}, "out": {"hp": m._hp_for(n)}})
	for k in 60:
		m = S.new()
		m._x_difficulty = ["easy", "normal", "hard"][g.randi_range(0, 2)]
		m.total = snappedf(g.randf_range(50.0, 800.0), 0.5)
		m.awake = snappedf(m.total * g.randf(), 0.25)
		m.round_n = g.randi_range(1, 3)
		m._won = g.randf() < 0.1
		var total0: float = m.total
		var awake0: float = m.awake
		var ops: Array = []
		var steps: Array = []
		for j in 12:
			var roll := g.randf()
			if roll < 0.4:
				var n := g.randi_range(0, 16)
				m._x_every = range(n)
				ops.append(["rescale", n])
				m._rescale_hp()
			elif roll < 0.7:
				var n := g.randi_range(0, 16)
				m._x_every = range(n)
				ops.append(["recompute", n])
				m.recompute_target()
			else:
				var want := snappedf(g.randf_range(50.0, 800.0), 0.5)
				if g.randf() < 0.1:
					want = m.total
				ops.append(["resize", want])
				m._resize_hp(want)
			steps.append([m.total, m.awake])
		items.append({"id": "hpseq#%d" % k, "in": {"kind": "hpseq", "diff": m._x_difficulty, "round_n": m.round_n, "won": m._won,
			"total0": total0, "awake0": awake0, "ops": ops}, "out": {"steps": steps}})
	w.write_case("hp", SRC, items)

	items = []
	for k in 400:
		m = S.new()
		m.round_n = g.randi_range(0, 4)
		m._won = g.randf() < 0.2
		m._x_every = range(g.randi_range(0, 12))
		m._snack_cd = g.randf_range(-2.0, 3.0)
		m._chug_cd = g.randf_range(-2.0, 3.0)
		m._unmanned_t = g.randf_range(0.0, 10.0)
		m.total = 300.0
		m.awake = g.randf_range(0.0, 300.0)
		m._hoses = [] if g.randf() < 0.5 else [1, 2]
		m._cannon_done = g.randf() < 0.5
		m.round_time = [60.0, 70.0, 75.0][g.randi_range(0, 2)]
		m.round_left = g.randf_range(0.0, m.round_time)
		var tp = m.FakeP.new()
		tp.global_position = _q(Vector3(0, g.randf_range(0.5, 3.0), 0))
		var d := g.randf_range(0.0, 16.0)
		var ang := g.randf_range(0.0, 180.0)
		var tells: Array = []
		for id in ["swat", "burp", "stomp", "grab", "flop", "double", "cannon", "chug", "nope"]:
			tells.append(m._tell_len(id))
		var i := g.randi_range(0, 30)
		var pid := g.randi_range(-30, 30)
		var bp = m.FakeP.new()
		bp.peer_id = pid
		items.append({"id": "rules#%d" % k, "in": {"kind": "rules", "round_n": m.round_n, "won": m._won, "crew": m._x_every.size(),
			"snack_cd": m._snack_cd, "chug_cd": m._chug_cd, "unmanned_t": m._unmanned_t, "awake": m.awake, "hoses": m._hoses.size(),
			"cannon_done": m._cannon_done, "round_time": m.round_time, "round_left": m.round_left, "tp_y": tp.global_position.y,
			"d": d, "ang": ang, "i": i, "pid": pid},
			"out": {"course": m._course_i(), "tells": tells, "spawn": _vv(m.round_spawn(0, i)), "bench": _vv(m.bench_spot(bp)),
				"result": m._round_result_text(), "decided": m._match_decided(), "food_cap": m._food_cap(),
				"opts": m._attack_options(tp, d, ang), "timeout": m.timeout_winners()}})
	w.write_case("rules", SRC, items)

	items = []
	for sc in 16:
		items.append(_fight(g, sc))
	w.write_case("fight", SRC, items)

	items = []
	for sc in 16:
		items.append(_downs(g, sc))
	w.write_case("downs", SRC, items)

	items = []
	for sc in 6:
		items.append(_supply(g, sc))
	w.write_case("supply", SRC, items)


func _supply(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 4100 + sc
	seed(s)
	var n := g.randi_range(1, 8)
	for k in n:
		m._x_every.append(20 + k)
	var ops: Array = []
	var steps: Array = []
	for k in 100:
		var op: Array
		var roll := g.randf()
		var ids: Array = m._food.keys()
		if roll < 0.05 and not ids.is_empty():
			var id: int = ids[g.randi_range(0, ids.size() - 1)]
			op = ["gone", id]
			m.game.entities.erase(id)
		elif roll < 0.08 and ids.size() > 0:
			var id: int = ids[g.randi_range(0, ids.size() - 1)]
			op = ["land", id]
			m._food[id]["fly"] = false
		elif roll < 0.1:
			op = ["crew", g.randi_range(1, 12)]
			m._x_every = range(op[1])
		else:
			var dt := snappedf(g.randf_range(0.0, 1.2), 1.0 / 64.0)
			var moves: Array = []
			for id in ids:
				var e = m.game.entities.get(id)
				if e == null:
					continue
				if g.randf() < 0.2:
					var t: Vector3 = m.TABLES[g.randi_range(0, 1)]
					e.global_position = _q(t + Vector3(g.randf_range(-2, 2), g.randf_range(0.2, 1.3), g.randf_range(-2, 2))) if g.randf() < 0.5 else _q(Vector3(g.randf_range(-15, 15), 0.2, g.randf_range(-2, 14)))
				e.set_meta("grabbers", 1 if g.randf() < 0.1 else 0)
				moves.append([id, _vv(e.global_position), e.get_meta("grabbers")])
			op = ["tick", dt, moves]
			m._now += dt
			m._tick_supply(dt)
		ops.append(op)
		var calls: Array = m._x_log.duplicate()
		m._x_log.clear()
		for c in m.game._x_log:
			calls.append(c)
		m.game._x_log.clear()
		var food: Array = []
		for id in m._food:
			var f: Dictionary = m._food[id]
			food.append([id, f.k, f.fly, f.held, f.by, f.flip, _vv(f.prev), f.t, f.boop])
		var dec: Array = []
		for d in m._decals:
			dec.append([d.k, _vv(d.p), d.yaw, d.a, d.b, d.t, d.T])
		var st := {"calls": calls, "timers": [m._flip_t, m._table_t]}
		if k % 8 == 0 or k == 99:
			st["food"] = food
			st["order"] = m._food_order.duplicate()
			st["decals"] = dec
		steps.append(st)
	return {"id": "supply#%d seed=%d crew=%d" % [sc, s, n], "in": {"seed": s, "crew": n, "ops": ops}, "out": {"steps": steps}}


func _downs(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var n := g.randi_range(1, 6)
	var roster: Array = []
	for k in n:
		var pid := 40 + k
		var p = m.FakeP.new()
		p.peer_id = pid
		p.pname = "Guest%d" % k
		p._x_log = m._x_log
		p.set_meta("is_player", true)
		m.game.players_by_peer[pid] = p
		m._x_every.append(pid)
		roster.append(pid)
	m.round_n = g.randi_range(1, 3)
	m.total = 300.0
	m.awake = snappedf(g.randf_range(50.0, 300.0), 0.5)
	m._attacks_on = g.randf() < 0.9
	var init := {"roster": roster, "round_n": m.round_n, "awake": m.awake, "attacks_on": m._attacks_on}
	var ops: Array = []
	var steps: Array = []
	for k in 150:
		var op: Array
		var dt := snappedf(g.randf_range(0.0, 0.4), 1.0 / 64.0)
		m._now += dt
		m._laugh_cd -= dt
		var roll := g.randf()
		var pids: Array = m.game.players_by_peer.keys()
		if pids.is_empty():
			break
		var pid: int = pids[g.randi_range(0, pids.size() - 1)]
		if roll < 0.3:
			op = ["down", dt, pid]
			m.down_player(m.game.players_by_peer[pid])
		elif roll < 0.4:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			op = ["slap", dt, a, pid]
			m.on_slap(m.game.players_by_peer[a], m.game.players_by_peer[pid])
		elif roll < 0.43:
			op = ["slap_prop", dt, pid]
			m.on_slap(m.game.players_by_peer[pid], RefCounted.new())
		elif roll < 0.46:
			op = ["status", dt, pid, ["held", "eaten", "free", "bench", "unbench"][g.randi_range(0, 4)]]
			match op[3]:
				"held": m._held_pid = pid
				"eaten": m._eaten_pid = pid
				"free":
					m._held_pid = 0
					m._eaten_pid = 0
				"bench": m._x_bench[pid] = true
				"unbench": m._x_bench.erase(pid)
		elif roll < 0.47 and pids.size() > 1:
			op = ["leave", dt, pid]
			m.game.players_by_peer.erase(pid)
			m._x_every.erase(pid)
		else:
			var inp: Array = []
			for q in pids:
				var b := 1 if g.randf() < 0.3 else 0
				var pb := 1 if g.randf() < 0.5 else 0
				m.game.inputs[q] = {"b": b}
				m._prev_b[q] = pb
				inp.append([q, b, pb])
			op = ["tick", dt, inp]
			m._tick_downs(dt)
		ops.append(op)
		var dn: Array = []
		for q in m._down:
			dn.append([q, m._down[q].t, m._down[q].slaps])
		var kn: Array = []
		for q in m.game.players_by_peer:
			kn.append([q, m.game.players_by_peer[q].knocked])
		var calls: Array = m._x_log.duplicate()
		m._x_log.clear()
		for x in m.game.said:
			calls.append(["say", x[0], x[1]])
		m.game.said.clear()
		steps.append({"calls": calls, "down": dn, "up_t": _pairs(m._up_t), "downs": _pairs(m.downs), "medic": _pairs(m.medic),
			"wipes": m.wipes, "awake": m.awake, "laugh": [m._laugh_cd, m._laugh_pending], "knocked": kn})
	return {"id": "downs#%d crew=%d" % [sc, n], "in": init.merged({"ops": ops}), "out": {"steps": steps}}


func _fight(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 3900 + sc
	seed(s)
	var n := g.randi_range(1, 10)
	var roster: Array = []
	for k in n:
		var pid := 20 + k
		var p = m.FakeP.new()
		p.peer_id = pid
		p.pname = "Eater%d" % k
		p.global_position = _q(Vector3(g.randf_range(-12, 12), 1.0, g.randf_range(-8, 14)))
		m.game.players_by_peer[pid] = p
		m._x_every.append(pid)
		var named := g.randf() < 0.6
		if named:
			m.Net.players[pid] = {"name": p.pname}
		roster.append([pid, p.pname, named, _vv(p.global_position)])
	m.round_n = g.randi_range(1, 3)
	m.total = 400.0
	m.awake = snappedf(g.randf_range(100.0, 400.0), 0.5)
	m.round_time = [60.0, 70.0, 75.0][m.round_n - 1]
	m.round_left = m.round_time
	m._hoses = [] if g.randf() < 0.5 else [1, 2]
	var init := {"seed": s, "roster": roster, "round_n": m.round_n, "awake": m.awake, "hoses": m._hoses.size()}
	var ops: Array = []
	var steps: Array = []
	for k in 120:
		var op: Array
		var roll := g.randf()
		var dt := snappedf(g.randf_range(0.0, 0.5), 1.0 / 64.0)
		m._now += dt
		m.round_left -= dt
		m._snack_cd -= dt
		m._chug_cd -= dt
		m._unmanned_t += dt
		var by: int = 20 + g.randi_range(0, n - 1) if g.randf() < 0.9 else 0
		if roll < 0.35:
			var dmg: float = [4.0, 5.0, 10.0, 0.5, 12.0][g.randi_range(0, 4)]
			op = ["damage", dt, by, dmg]
			m._damage(by, dmg)
		elif roll < 0.45:
			var amt: float = [3.0, 4.0, 1.5][g.randi_range(0, 2)]
			op = ["aggro", dt, by, amt]
			m._aggro_add(by, amt)
		elif roll < 0.6:
			op = ["pick", dt]
			m._pick_target()
		elif roll < 0.75:
			op = ["choose", dt, g.randf_range(-PI, PI)]
			m._yaw = op[2]
			m._choose_attack()
		elif roll < 0.85:
			var moves: Array = []
			for pid in m.game.players_by_peer:
				var p = m.game.players_by_peer[pid]
				p.global_position = _q(Vector3(g.randf_range(-12, 12), 1.0 if g.randf() < 0.8 else g.randf_range(1.0, 4.0), g.randf_range(-8, 14)))
				moves.append([pid, _vv(p.global_position)])
			m.rick.global_position = _q(Vector3(g.randf_range(-3, 3), 0, g.randf_range(-5, 0)))
			op = ["move", dt, moves, _vv(m.rick.global_position)]
		elif roll < 0.95:
			var pid: int = 20 + g.randi_range(0, n - 1)
			var what: String = ["down", "up", "held", "eaten", "free", "bench", "unbench"][g.randi_range(0, 6)]
			op = ["status", dt, pid, what]
			match what:
				"down": m._down[pid] = {"t": 0.0, "slaps": 0}
				"up": m._down.erase(pid)
				"held": m._held_pid = pid
				"eaten": m._eaten_pid = pid
				"free":
					m._held_pid = 0
					m._eaten_pid = 0
				"bench": m._x_bench[pid] = true
				"unbench": m._x_bench.erase(pid)
		else:
			m.round_n = clampi(m.round_n + 1, 1, 3)
			m.round_time = m.COURSE_TIME[m.round_n - 1]
			m.round_left = m.round_time
			op = ["course", dt, m.round_n]
		ops.append(op)
		var aggro: Array = []
		for e in m._aggro:
			aggro.append([e[0], e[1], e[2]])
		steps.append({"calls": m._x_log.duplicate(), "awake": m.awake, "dealt": _pairs(m.dealt), "aggro": aggro, "target": m._target,
			"cool": m._cool, "last": [m._last_atk, m._last_atk2]})
		m._x_log.clear()
	return {"id": "fight#%d seed=%d crew=%d" % [sc, s, n], "in": init.merged({"ops": ops}), "out": {"steps": steps}}
