extends RefCounted
## Golden cases: the pure parts of games/ready_or_not/game.gd (C#: port/core/Modes/ReadyOrNot/RonRules.cs,
## tests: port/tests/Modes/ReadyOrNot/RonRulesTests.cs).
##   consts:   the tunables, the yard layout (BUSHES, SPOTS, COUNT_X, SHEETS_X...), round_time / camera / kill_y.
##   geom:     cover_at + leafy over random positions, _count_spot, _patio_spot, _spot_pos / _spot_via, round_spawn
##             (normal and the lab overrides).
##   lines:    timeout_winners, round_lines, hiding, freeze_in_countdown, unstuck_allowed over random states.
##   sessions: 14 seeded rounds. setup_round, then ops: a server tick (bodies move on fixed random paths, inputs,
##             _hold_seekers, round_tick: the head start, trampolines, tags by grabbing, noise, everyone found),
##             on_player_fell / spawned, bot_input (the bot seeker's line-of-sight ray is an input per hider), phase
##             changes. After every op: the calls made (announce / respawn / knock / release / sounds / fx /
##             end_round) and the rules state. end_round is the real one (side + survived) with the round machine's
##             part recorded.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). The global
## generator is seeded with seed(s) per session (C#: new GodotGlobalRandom(s)).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/ready_or_not/game.gd"
const SRC := "games/ready_or_not/game.gd"

const CONSTS := ["ROUND_TIME", "HEADSTART", "RUSTLE_SPEED", "RUSTLE_R", "STEP_SPEED", "STEP_R", "NOISE_CD", "TALK_LEVEL",
	"TALK_R", "BOT_SEE_R", "BOT_TOUCH_R", "SHEET_SEE_R", "TRAMP_VY", "HALF_X", "Z_N", "Z_S", "COUNT_Z", "COUNT_X", "BUSHES",
	"HEDGE", "HEDGE_SIZE", "SHED", "SHED_SIZE", "TREE", "DECK_Y", "DECK_HALF", "TRAMP", "TRAMP_R", "TRAMP_TOP", "POOL",
	"POOL_R", "SHEETS_Z", "SHEETS_X", "SOFA", "SPOTS"]
const VARS := ["found", "_play_t", "_released", "_noise_cd", "_noises", "_bs", "_taken", "_tramp_cd", "_now", "tags_by",
	"survived", "rustles", "first_found", "_side"]
const FUNCS := ["_init", "_flat", "cover_at", "leafy", "_player", "_nm", "_names", "_present_its", "is_seeker", "_hiders",
	"_seekers", "hiding", "freeze_in_countdown", "_count_spot", "_patio_spot", "timeout_winners", "round_spawn",
	"spawn_point", "on_player_spawned", "on_player_fell", "setup_round", "_hold_seekers", "end_round", "round_tick",
	"_trampoline", "_tick_tags", "_tag", "_tick_noise", "round_lines", "bot_input", "_brain", "_spot_pos", "_spot_via",
	"_steer", "_bot_hider", "_pick_spot", "bot_sees", "_bot_seeker", "_next_sweep", "unstuck_allowed"]

const SHIMS := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var facing := Vector3(0, 0, -1)
	var knocked := 0.0
	var vehicle = null
	var grab_target = null
	var _x_log: Array = []
	func knock(t: float) -> void:
		knocked = maxf(knocked, t)
		_x_log.append(["knock", peer_id, t])
	func _release() -> void:
		grab_target = null
		_x_log.append(["release", peer_id])


class FakeNet:
	var players := {}
	var lab := ""
	var dedicated := true


class FakeGame:
	var players_by_peer := {}
	var inputs := {}
	var said: Array = []
	func announce(text: String, big := false) -> void:
		said.append([text, big])


var Net: FakeNet = FakeNet.new()
var game = FakeGame.new()
var round_time := 0.0
var cam_dist := 0.0
var cam_pitch := 0.0
var spawn_center := Vector3.ZERO
var kill_y := 0.0
var phase := "play"
var _phase_t := 0.0
var round_n := 1
var _its: Array = []
var lab_m := {}
var _smoke := {}
var _x_every: Array = []
var _x_log: Array = []
var _x_voice := {}
var _x_los := {}


func everyone() -> Array:
	return _x_every.duplicate()


func is_it(pid: int) -> bool:
	return _its.has(pid)


func respawn(p, where = null) -> void:
	_x_log.append(["respawn", p.peer_id, [where.x, where.y, where.z]])


func _x_end(winners: Array) -> void:
	_x_log.append(["end", winners.duplicate()])


func _lab_round_end(_w: Array, _it_won: bool) -> void:
	pass


func _lab_measure(_dt: float) -> void:
	pass


func voice_level(pid: int) -> float:
	return float(_x_voice.get(pid, 0.0))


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
		"swaps": {"bot_sees": [
			["var rq := PhysicsRayQueryParameters3D.create(s.global_position + Vector3.UP * 0.7, h.global_position + Vector3.UP * 0.3)", "pass"],
			["rq.collision_mask = 1", "pass"],
			["rq.exclude = [s.get_rid(), h.get_rid()]", "pass"],
			["return s.get_world_3d().direct_space_state.intersect_ray(rq).is_empty()", "return bool(_x_los.get(h.peer_id, true))"]],
			"end_round": [["super.end_round(winners)", "_x_end(winners)"]],
			"_init": [["super._init()", "pass"]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["players", "pname_of"]})
	S = c.build("ready_or_not", ["extends RefCounted", SHIMS, body, mode_src])
	return S != null


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _vv(v) -> Array:
	return Cut.v3(v)


static func _q(v: Vector3) -> Vector3:
	return (v * 32.0).round() / 32.0


func _state(m) -> Dictionary:
	var bs: Array = []
	for pid in m._bs:
		var br: Dictionary = m._bs[pid]
		var vis: Array = []
		for v in br.visited:
			vis.append(_vv(v))
		bs.append([pid, br.spot, br.leg, br.flee_from, br.re, br.tgt, _vv(br.goal), vis, br.stuck, br.noise_t])
	var noises: Array = []
	for n in m._noises:
		noises.append([_vv(n.pos), n.t])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, _vv(p.linear_velocity), p.knocked, _vv(p.facing), p.grab_target != null])
	return {"found": m.found.duplicate(), "play_t": m._play_t, "released": m._released, "noise_cd": _pairs(m._noise_cd),
		"noises": noises, "bs": bs, "taken": _pairs(m._taken), "tramp_cd": _pairs(m._tramp_cd), "now": m._now,
		"tags_by": _pairs(m.tags_by), "survived": _pairs(m.survived), "rustles": _pairs(m.rustles),
		"first_found": _pairs(m.first_found), "side": [m._side.it, m._side.crowd], "lab_m": _pairs(m.lab_m),
		"phase": m.phase, "bodies": bodies}


func _add_body(m, pid: int, pos: Vector3, nm: String):
	var p = m.FakeP.new()
	p.peer_id = pid
	p.pname = nm
	p.global_position = pos
	p._x_log = m._x_log
	p.set_meta("is_player", true)
	m.game.players_by_peer[pid] = p
	return p


func _drain(m) -> Array:
	var calls: Array = m._x_log.duplicate()
	m._x_log.clear()
	for s in m.game.said:
		calls.append(["say", s[0], s[1]])
	m.game.said.clear()
	return calls


func _rand_pos(g: RandomNumberGenerator, m) -> Vector3:
	var roll := g.randf()
	var p: Vector3
	if roll < 0.3:
		var b: Array = m.BUSHES[g.randi_range(0, m.BUSHES.size() - 1)]
		p = Vector3(b[0] + g.randf_range(-1.5, 1.5), g.randf_range(0.9, 1.6), b[1] + g.randf_range(-1.5, 1.5))
	elif roll < 0.4:
		p = m.HEDGE + Vector3(g.randf_range(-6.5, 6.5), g.randf_range(0.9, 1.6), g.randf_range(-1.2, 1.2))
	elif roll < 0.5:
		p = m.SHED + Vector3(g.randf_range(-2.5, 2.5), g.randf_range(0.9, 2.0), g.randf_range(-2.0, 2.0))
	elif roll < 0.55:
		p = m.TREE + Vector3(g.randf_range(-2.2, 2.2), g.randf_range(2.6, 4.2), g.randf_range(-2.2, 2.2))
	elif roll < 0.62:
		p = Vector3(g.randf_range(6.0, 13.0), g.randf_range(0.9, 1.5), g.randf_range(1.2, 3.4))
	elif roll < 0.7:
		p = m.TRAMP + Vector3(g.randf_range(-1.6, 1.6), g.randf_range(1.1, 1.6), g.randf_range(-1.6, 1.6))
	else:
		p = Vector3(g.randf_range(-13, 13), 1.0 if g.randf() < 0.7 else g.randf_range(0.9, 3.0), g.randf_range(-10.5, 13))
	return _q(p)


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": {"round_time": m.ROUND_TIME, "headstart": m.HEADSTART,
		"rustle_speed": m.RUSTLE_SPEED, "rustle_r": m.RUSTLE_R, "step_speed": m.STEP_SPEED, "step_r": m.STEP_R,
		"noise_cd": m.NOISE_CD, "talk_level": m.TALK_LEVEL, "talk_r": m.TALK_R, "bot_see_r": m.BOT_SEE_R,
		"bot_touch_r": m.BOT_TOUCH_R, "sheet_see_r": m.SHEET_SEE_R, "tramp_vy": m.TRAMP_VY, "half_x": m.HALF_X, "z_n": m.Z_N,
		"z_s": m.Z_S, "count_z": m.COUNT_Z, "count_x": m.COUNT_X, "bushes": m.BUSHES, "hedge": _vv(m.HEDGE),
		"hedge_size": _vv(m.HEDGE_SIZE), "shed": _vv(m.SHED), "shed_size": _vv(m.SHED_SIZE), "tree": _vv(m.TREE),
		"deck_y": m.DECK_Y, "deck_half": m.DECK_HALF, "tramp": _vv(m.TRAMP), "tramp_r": m.TRAMP_R, "tramp_top": m.TRAMP_TOP,
		"pool": _vv(m.POOL), "pool_r": m.POOL_R, "sheets_z": m.SHEETS_Z, "sheets_x": m.SHEETS_X, "sofa": _vv(m.SOFA),
		"spots": m.SPOTS, "round_time_init": m.round_time, "cam_dist": m.cam_dist, "cam_pitch": m.cam_pitch,
		"spawn_center": _vv(m.spawn_center), "kill_y": m.kill_y}}])

	var g := RandomNumberGenerator.new()
	g.seed = 6402
	var items: Array = []
	for k in 900:
		var p := _rand_pos(g, m)
		if k % 3 == 0:
			p = Vector3(g.randf_range(-14, 14), g.randf_range(0.0, 4.5), g.randf_range(-11, 14))
		var cov: String = m.cover_at(p)
		items.append({"id": "cover#%d" % k, "in": {"kind": "cover", "pos": _vv(p)}, "out": {"cover": cov, "leafy": m.leafy(cov)}})
	for nits in [0, 1, 2, 3]:
		m = S.new()
		for k in nits:
			m._its.append(10 + k)
		for k in 4:
			items.append({"id": "count its=%d k=%d" % [nits, k], "in": {"kind": "count", "its": m._its.duplicate(), "k": k},
				"out": {"pos": _vv(m._count_spot(k))}})
		for lab in ["", "ron_hide", "ron_tag", "ron_blind"]:
			m.Net.lab = lab
			for pid in [1, 10, 11, 12, 30, 900, 901, 905]:
				for i in [0, 5, 13]:
					items.append({"id": "spawn its=%d lab=%s pid=%d i=%d" % [nits, lab, pid, i], "in": {"kind": "spawn",
						"its": m._its.duplicate(), "lab": lab, "pid": pid, "i": i}, "out": {"pos": _vv(m.round_spawn(pid, i))}})
	for i in 30:
		items.append({"id": "patio %d" % i, "in": {"kind": "patio", "i": i}, "out": {"pos": _vv(m._patio_spot(i))}})
	for i in m.SPOTS.size():
		items.append({"id": "spot %d" % i, "in": {"kind": "spot", "i": i}, "out": {"pos": _vv(m._spot_pos(i)), "via": _vv(m._spot_via(i))}})
	w.write_case("geom", SRC, items)

	items = []
	for k in 200:
		m = S.new()
		m.phase = ["play", "play", "countdown", "post", "done"][g.randi_range(0, 4)]
		m._released = g.randf() < 0.5
		m._play_t = snappedf(g.randf_range(0.0, 30.0), 1.0 / 64.0)
		m._phase_t = snappedf(g.randf_range(0.0, 3.0), 1.0 / 64.0)
		var roster: Array = []
		for j in g.randi_range(0, 8):
			var pid := 20 + j
			m._x_every.append(pid)
			var kind := g.randi_range(0, 2)   # 0 roster name + body, 1 body name only, 2 no body
			var nm := "P%d" % g.randi_range(0, 99)
			if kind == 0:
				m.Net.players[pid] = {"name": nm}
			if kind != 2:
				_add_body(m, pid, Vector3.ZERO, nm if kind == 1 else "")
			roster.append([pid, kind, nm])
		var its: Array = []
		var found: Array = []
		for r in roster:
			if its.size() < 2 and g.randf() < 0.25:
				its.append(r[0])
			elif g.randf() < 0.25:
				found.append(r[0])
		m._its = its
		m.found = found
		var uns: Array = []
		for r in roster:
			if r[1] != 2:
				var p = m.game.players_by_peer[r[0]]
				uns.append([r[0], m.unstuck_allowed(p), m.freeze_in_countdown(r[0])])
		items.append({"id": "lines#%d" % k, "in": {"phase": m.phase, "released": m._released, "play_t": m._play_t,
			"phase_t": m._phase_t, "roster": roster, "its": its, "found": found},
			"out": {"timeout": m.timeout_winners(), "lines": m.round_lines(), "hiding": m.hiding(), "unstuck": uns}})
	w.write_case("lines", SRC, items)

	items = []
	for sc in 14:
		items.append(_session(g, sc))
	w.write_case("sessions", SRC, items)


func _session(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var s := 9200 + sc
	seed(s)
	var n_hid := g.randi_range(1, 8)
	var n_it := 2 if (n_hid >= 5 and g.randf() < 0.6) else 1
	var round_n := g.randi_range(1, 3)
	var roster: Array = []
	for k in n_it:
		var pid := 10 + k
		var pos := _q(Vector3(-1.4 * k, 0.95, -10.35))
		m._x_every.append(pid)
		m._its.append(pid)
		m.Net.players[pid] = {"name": "It%d" % k}
		_add_body(m, pid, pos, "")
		roster.append([pid, 0, "It%d" % k, _vv(pos)])
	for k in n_hid:
		var pid := 30 + k
		var kind := g.randi_range(0, 3) if k > 0 else 0   # 0 roster name, 1 body name only, 2 no name, 3 no body
		var nm := "Pl%d" % g.randi_range(0, 99)
		var pos := _rand_pos(g, m)
		m._x_every.append(pid)
		if kind == 0:
			m.Net.players[pid] = {"name": nm}
		if kind != 3:
			_add_body(m, pid, pos, nm if kind == 1 else "")
		roster.append([pid, kind, nm, _vv(pos)])
	m.round_n = round_n
	m.phase = "countdown" if g.randf() < 0.5 else "play"
	var ph0: String = m.phase
	m.setup_round(round_n)
	var ops: Array = []
	var steps: Array = []
	steps.append({"calls": _drain(m), "state": _state(m)})
	var nticks := g.randi_range(90, 170)
	for t in nticks:
		var op: Array
		var extra := {}
		var roll := g.randf()
		var pids: Array = m.game.players_by_peer.keys()
		if roll < 0.01:
			var a: int = pids[g.randi_range(0, pids.size() - 1)]
			op = ["fell", a]
			m.on_player_fell(m.game.players_by_peer[a])
		elif roll < 0.12:
			var a: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.95 else 77
			var tt := g.randf_range(0.0, 60.0)
			var los: Array = []
			m._x_los = {}
			for pid in pids:
				var v := g.randf() < 0.6
				m._x_los[pid] = v
				los.append([pid, v])
			op = ["bot", a, tt, los]
			var d: Dictionary = m.bot_input(a, tt)
			var fr = null
			if not d.is_empty():
				fr = {"m": Cut.v2(d.get("m", Vector2.ZERO)), "r": Cut.v2(d.get("r", Vector2.ZERO)),
					"a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}
			extra = {"frame": fr}
		elif roll < 0.125:
			op = ["phase", ["play", "play", "countdown", "post"][g.randi_range(0, 3)], snappedf(g.randf_range(0.0, 3.0), 1.0 / 64.0)]
			m.phase = op[1]
			m._phase_t = op[2]
		elif roll < 0.13:
			var pid := 60 + t
			var pos := _rand_pos(g, m)
			op = ["join", pid, _vv(pos)]
			m._x_every.append(pid)
			_add_body(m, pid, pos, "J%d" % t)
			m.on_player_spawned(m.game.players_by_peer[pid])
		else:
			var dt := 1.0 / 60.0 if g.randf() < 0.5 else g.randf_range(0.05, 0.5)
			var moves: Array = []
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				var np: Vector3 = p.global_position
				if g.randf() < 0.05:
					np = _rand_pos(g, m)
				else:
					np = _q(np + Vector3(g.randf_range(-0.3, 0.3), 0, g.randf_range(-0.3, 0.3)))
				p.global_position = np
				var sp := 0.0 if g.randf() < 0.3 else g.randf_range(0.0, 9.0)
				var ang := g.randf_range(-PI, PI)
				p.linear_velocity = _q(Vector3(cos(ang) * sp, g.randf_range(-3, 3) if g.randf() < 0.7 else g.randf_range(0.5, 2.5), sin(ang) * sp))
				p.knocked = snappedf(maxf(0.0, p.knocked - dt) if g.randf() < 0.9 else 0.0, 1.0 / 64.0)
				p.vehicle = null if g.randf() < 0.97 else RefCounted.new()
				p.facing = _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
				var gt := -2   # -2 nothing, -1 a prop, else a body's pid
				var gr := g.randf()
				if gr < 0.15 and pids.size() > 1:
					gt = pids[g.randi_range(0, pids.size() - 1)]
				elif gr < 0.18:
					gt = -1
				p.grab_target = null if gt == -2 else (RefCounted.new() if gt == -1 else m.game.players_by_peer[gt])
				var voice := 0.0 if g.randf() < 0.85 else snappedf(g.randf_range(0.0, 0.2), 1.0 / 256.0)
				m._x_voice[pid] = voice
				var b: int = [0, 0, 16, 2, 8][g.randi_range(0, 4)]
				var mv := _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
				m.game.inputs[pid] = {"b": b, "m": Vector2(mv.x, mv.z)}
				moves.append([pid, _vv(np), _vv(p.linear_velocity), p.knocked, p.vehicle != null, _vv(p.facing), gt, voice, b,
					[mv.x, mv.z]])
			op = ["tick", dt, moves]
			m._now += dt
			m._hold_seekers()
			var held: Array = []
			for pid in m._its:
				var inp: Dictionary = m.game.inputs.get(pid, {})
				held.append([pid, int(inp.get("b", -1)), Cut.v2(inp.get("m", Vector2(9, 9)))])
			extra = {"held": held}
			if m.phase == "play":
				m.round_tick(dt)
		ops.append(op)
		var st := {"calls": _drain(m)}
		for c in st.calls:
			if c[0] == "end":
				m.phase = "post"   # (the round machine ends the round; the export continues in "post")
		st.merge(extra)
		if op[0] != "tick" or t % 10 == 0 or t == nticks - 1:
			st["state"] = _state(m)
		steps.append(st)
	return {"id": "session#%d seed=%d its=%d hiders=%d round=%d" % [sc, s, n_it, n_hid, round_n],
		"in": {"seed": s, "round_n": round_n, "phase": ph0, "roster": roster, "ops": ops}, "out": {"steps": steps}}
