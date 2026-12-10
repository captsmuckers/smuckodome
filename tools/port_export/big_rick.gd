extends RefCounted
## Golden cases: games/big_rick/game.gd groups A0-A3 (PHASE4 P4-BR-01). C#: port/core/Modes/BigRick/RickTypes.cs
## (+ RickRules*.cs); tests: port/tests/Modes/BigRick/RickRulesTests.cs (the older cases) and BrRulesATests.cs.
##   consts:   the tunables (courses, notches, radii, HP, tells, callouts, attacks, keg, dessert), FOOD (name, mass,
##             damage), GRILL_FOOD / TABLE_FOOD, the backyard layout, VOICE.
##   statics:  _flat / _flat3, _seg_dist, _fly, _closest, _height_at, _in_wedge, _cake_status, _sumf / _sum.
##   hp:       _hp_for over difficulties and crew sizes; _rescale_hp / _resize_hp sequences (joins, leaves, damage).
##   rules:    _course_i, _tell_len, round_spawn, bench_spot, _round_result_text, _match_decided, _food_cap,
##             _attack_options (+ _more, _m4, _chug_wanted) over random states.
##   downs:    16 seeded lawns: down_player, _tick_downs (getting up by the clock or tapping jump, WIPE), on_slap
##             revives, the laugh trigger, the up grace, players leaving / benched.
##   supply:   6 seeded supply runs: _tick_supply (grill flips, table stock, decals), _spawn_food with _cap_food /
##             _drop_food, food moving, held, landing or gone.
##   fight:    16 seeded fights: damage, aggro, _pick_target, _choose_attack (its _start is recorded, not run) with
##             bodies moving, players DOWN / held / eaten / benched, the clock, the course.
##   poses:    (A0) rick.gd POSES / POSE_NAMES / pose_id / pose_name / pose_mouth, and the socket table the fake rick
##             uses (tools/port_export/big_rick_poses.json means: see _big_rick_base.gd) at random spots and yaws.
##   course:   (A1) 10 seeded setup_round sessions (courses 1-3, labs, short rounds, joins/leaves, someone held or
##             eaten, hoses), _win, _wide / _mouth_r per pose, _cake_needed, _spawns_ok, spawn_point.
##   food:     (A2) 12 seeded feeding sessions: _tick_food with thrown food (aim assist, mouth / WIDE mouth, boops on
##             his head and belly, friendly fire, grill flips bonking heads, held / dropped / landing / gone),
##             _push_rick, Rick posing and moving, a lift in progress, trampoline heroes.
##   crew:     (A3) 10 seeded sessions of _tick_players (trampoline, ankle slaps, out of bounds), on_player_fell,
##             on_prop_fell, voice_fx, _voice_range, hud; 40 results_text / extra_results tallies; _bar.
## Built from the real source with tools/port_export/_cut.gd via _big_rick_base.gd (game.gd does not compile under
## --script). The global generator is seeded with seed(s) per session; _voice draws its pitch from it.

const Base = preload("res://tools/port_export/_big_rick_base.gd")
const SRC := "games/big_rick/game.gd"

## The older cases record _start instead of running it (the Rick brain is the big_rick_boss area).
const START_SHIM := """
func _start(id: String, tp) -> void:
	_x_log.append(["start", id, tp.peer_id])
"""

var B: Base = null
var _ops: Array = []
var _steps: Array = []


func run(w) -> void:
	B = Base.new()
	var funcs: Array = Base.FUNCS.duplicate()
	funcs.erase("_start")
	if not B.build("big_rick", funcs, START_SHIM):
		return
	_old_cases(w)
	_poses(w)
	_course(w)
	_food(w)
	_crew(w)


# ------------------------------------------------------------------ session helpers

func _begin() -> void:
	_ops = []
	_steps = []


func _do(m, op: Array) -> void:
	_ops.append(op)
	B.apply(m, op)


func _mark(m, keys: Array) -> void:
	_ops.append(["|", keys])
	_steps.append(B.dump(m, keys))


# ------------------------------------------------------------------ A0 poses

func _poses(w) -> void:
	var m = B.make()
	var R = m.Rick
	var items: Array = []
	for n in R.POSE_NAMES:
		var row: Dictionary = B.table[n]
		items.append({"id": "pose " + n, "in": {"kind": "pose", "pose": n}, "out": {"id": R.pose_id(n), "mouth_open": R.pose_mouth(n),
			"row": R.POSES[n], "mouth": B.vv(row.mouth), "head": B.vv(row.head), "hand": B.vv(row.hand), "lap": B.vv(row.lap)}})
	for n in ["", "nope", "IDLE"]:
		items.append({"id": "pose ?" + n, "in": {"kind": "pose?", "pose": n}, "out": {"id": R.pose_id(n), "mouth_open": R.pose_mouth(n)}})
	for i in range(-2, 26):
		items.append({"id": "name %d" % i, "in": {"kind": "name", "i": i}, "out": {"name": R.pose_name(i)}})
	var g := RandomNumberGenerator.new()
	g.seed = 1107974
	for k in 120:
		var n: String = R.POSE_NAMES[g.randi_range(0, R.POSE_NAMES.size() - 1)]
		var pos := B.q(Vector3(g.randf_range(-20, 20), 0.0 if g.randf() < 0.8 else g.randf_range(0, 7), g.randf_range(-12, 15)))
		var yaw: float = g.randf_range(-7.0, 7.0) if g.randf() < 0.8 else [0.0, PI, -PI, PI / 2][k % 4]
		m.rick.global_position = pos
		m.rick.rotation.y = yaw
		m.rick.pose = n
		items.append({"id": "rig#%d" % k, "in": {"kind": "rig", "pose": n, "pos": B.vv(pos), "yaw": yaw},
			"out": {"mouth": B.vv(m.rick.mouth_world()), "head": B.vv(m.rick.head_world()), "hand": B.vv(m.rick.hand_world()),
				"lap": B.vv(m.rick.lap_world()), "fwd": B.vv(m.rick.forward())}})
	w.write_case("poses", "games/big_rick/rick.gd + tools/port_export/big_rick_poses.json", items)


# ------------------------------------------------------------------ A1 course

const COURSE_KEYS := ["calls", "hp", "round", "food", "decals", "kegs", "crew", "rick", "m4", "bodies"]


func _course(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 556
	var items: Array = []
	for sc in 10:
		var m = B.make()
		var s := 5560 + sc
		seed(s)
		_begin()
		var n := g.randi_range(1, 10)
		var roster: Array = []
		for k in n:
			var pid := 30 + k
			var pos := B.q(Vector3(g.randf_range(-12, 12), 1.0, g.randf_range(-8, 14)))
			B.add_player(m, pid, "Cook%d" % k, pos)
			roster.append([pid, "Cook%d" % k, B.vv(pos)])
		var lab: String = ["", "", "", "boss_mouth", "boss_keg", "boss_run", "boss_scale"][g.randi_range(0, 6)]
		var init := {"seed": s, "roster": roster, "lab": lab}
		_do(m, ["set", "lab", lab])
		_do(m, ["set", "_x_difficulty", ["easy", "normal", "hard"][g.randi_range(0, 2)]])
		_do(m, ["set", "short", g.randf() < 0.3])
		var first := 1 if sc % 4 != 3 else 2
		_do(m, ["call", "setup_round", first])
		_mark(m, COURSE_KEYS)
		for c in range(first, 4):
			# Mess the yard up: damage, a snack in his hand or mouth, the hoses, food lying around, Rick off home.
			_do(m, ["call", "_damage", 30 + g.randi_range(0, n - 1), snappedf(g.randf_range(0, 60), 0.5)])
			_do(m, ["call", "_spawn_food", "melon", B.vv(B.q(Vector3(g.randf_range(-5, 5), 0.3, g.randf_range(0, 8)))), [0, 0, 0], false])
			_do(m, ["rick", B.vv(B.q(Vector3(g.randf_range(-8, 8), 0, g.randf_range(-6, 6))))])
			_do(m, ["set", "_yaw", g.randf_range(-3, 3)])
			_do(m, ["set", "_st", ["lift", "chew", "tipped", "idle"][g.randi_range(0, 3)]])
			if g.randf() < 0.5:
				var hp := 30 + g.randi_range(0, n - 1)
				_do(m, ["body", hp, [1, 5, 2], [0, 0, 0], 0.3, 0, true])
				_do(m, ["set", "_held_pid" if g.randf() < 0.5 else "_eaten_pid", hp])
			if g.randf() < 0.4:
				_do(m, ["call", "_spawn_hoses"])
			if g.randf() < 0.3 and m.game.players_by_peer.size() > 1:
				var lp: int = m.game.players_by_peer.keys()[-1]
				_do(m, ["leave", lp])
				_do(m, ["call", "recompute_target"])
			elif g.randf() < 0.3:
				var jp := 60 + c
				_do(m, ["join", jp])
			_do(m, ["set", "round_n", c + 1 if c < 3 else 3])
			_mark(m, COURSE_KEYS)
			_do(m, ["call", "setup_round", c + 1 if c < 3 else 3])
			_mark(m, COURSE_KEYS)
		if g.randf() < 0.5:
			_do(m, ["call", "_win", ["food", "cake"][g.randi_range(0, 1)]])
			_do(m, ["call", "_win", "food"])   # (twice: once only)
			_mark(m, COURSE_KEYS)
		items.append({"id": "course#%d seed=%d crew=%d lab=%s" % [sc, s, n, lab], "in": init.merged({"ops": _ops}), "out": {"steps": _steps}})
	# Pure bits.
	var m = B.make()
	for p in m.Rick.POSE_NAMES:
		m._pose = p
		items.append({"id": "wide " + p, "in": {"kind": "wide", "pose": p}, "out": {"wide": m._wide(), "r": m._mouth_r()}})
	for k in 21:
		m._x_every = range(k)
		items.append({"id": "crew %d" % k, "in": {"kind": "crew", "n": k}, "out": {"cake": m._cake_needed(), "spawns_ok": m._spawns_ok(k),
			"spawn": B.vv(m.spawn_point(k, k)), "status": m._cake_status(m._cake_needed())}})
	w.write_case("course", SRC, items)


# ------------------------------------------------------------------ A2 food

const FOOD_KEYS := ["calls", "hp", "food", "tally", "crew"]
const FEED_POSES := ["idle", "walk", "laugh", "grab_tell", "lift", "chew", "tipped", "chug", "pool_sit", "finale", "burp", "spit", "flop_lie"]


func _food(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1217
	var items: Array = []
	for sc in 12:
		var m = B.make()
		var s := 12170 + sc
		seed(s)
		_begin()
		var n := g.randi_range(2, 8)
		var roster: Array = []
		for k in n:
			var pid := 50 + k
			var pos := B.q(Vector3(g.randf_range(-10, 10), 1.0, g.randf_range(2, 12)))
			B.add_player(m, pid, "Feeder%d" % k, pos)
			roster.append([pid, "Feeder%d" % k, B.vv(pos)])
		var init := {"seed": s, "roster": roster}
		_do(m, ["set", "round_n", g.randi_range(1, 3)])
		_do(m, ["set", "total", 400.0])
		_do(m, ["set", "awake", 300.0])
		_do(m, ["rick", B.vv(m.RICK_HOME)])
		_do(m, ["call", "_push_rick"])
		for k in 6:
			var kind: String = m.FOOD.keys()[g.randi_range(0, m.FOOD.size() - 1)]
			_do(m, ["call", "_spawn_food", kind, B.vv(B.q(Vector3(g.randf_range(-10, 10), 0.3, g.randf_range(0, 12)))), [0, 0, 0], false])
		var dt := 1.0 / 20.0
		var held := {}   # eid -> [pid, ticks]
		for t in 160:
			var roll := g.randf()
			if roll < 0.04:
				_do(m, ["set", "_pose", FEED_POSES[g.randi_range(0, FEED_POSES.size() - 1)]])
				_do(m, ["set", "_yaw", g.randf_range(-1.2, 1.2)])
				_do(m, ["call", "_push_rick"])
			elif roll < 0.06:
				_do(m, ["rick", B.vv(B.q(Vector3(g.randf_range(-4, 4), 0, g.randf_range(-5, 1))))])
			elif roll < 0.08:
				_do(m, ["set", "_st", ["idle", "lift", "recover", "laugh"][g.randi_range(0, 3)]])
				if m._st == "lift":
					_do(m, ["hold"])
			elif roll < 0.09:
				_do(m, ["set", "_assist_on", g.randf() < 0.6])
			elif roll < 0.1:
				var tp := 50 + g.randi_range(0, n - 1)
				_do(m, ["tramp", tp])
			elif roll < 0.12:
				_do(m, ["call", "_spawn_food", m.GRILL_FOOD[g.randi_range(0, 4)], B.vv(B.q(m.GRILL + Vector3(g.randf_range(-2, 2), 1.3, 0))),
					B.vv(B.q(Vector3(g.randf_range(-6, 6), g.randf_range(3, 7), g.randf_range(2, 9)))), true])
			elif roll < 0.13 and not m._food.is_empty():
				_do(m, ["gone", m._food.keys()[g.randi_range(0, m._food.size() - 1)]])
			elif roll < 0.15:
				var kind: String = m.FOOD.keys()[g.randi_range(0, m.FOOD.size() - 1)]
				_do(m, ["call", "_spawn_food", kind, B.vv(B.q(Vector3(g.randf_range(-10, 10), 0.3, g.randf_range(0, 12)))), [0, 0, 0], false])
			# Players: wander a bit, jump now and then (the trampoline heroes are high up).
			for pid in m.game.players_by_peer:
				var p = m.game.players_by_peer[pid]
				var np: Vector3 = p.global_position + Vector3(g.randf_range(-0.3, 0.3), 0, g.randf_range(-0.3, 0.3))
				np.y = 1.0 if g.randf() < 0.9 else g.randf_range(1.0, 4.5)
				_do(m, ["body", pid, B.vv(B.q(np)), [0, 0, 0], 0.0, 0, false])
			# Food: pick up, throw (at the mouth, his head, his belly, a friend, or wild), fly, land.
			for id in m._food.keys():
				var e = m.game.entities.get(id)
				if e == null:
					continue
				var grab := 0
				var by := int(e.get_meta("last_toucher", 0))
				var pos: Vector3 = e.global_position
				var vel: Vector3 = e.linear_velocity
				if held.has(id):
					var hp: int = held[id][0]
					var p = m.game.players_by_peer.get(hp)
					held[id][1] -= 1
					if p == null:
						held.erase(id)
					elif held[id][1] > 0:
						grab = 1
						by = hp
						pos = p.global_position + Vector3(0, 0.9, 0.4)
						vel = Vector3.ZERO
					else:
						held.erase(id)
						by = hp
						var aim: Vector3
						var r2 := g.randf()
						if r2 < 0.45:
							aim = m.mouth_pos()
						elif r2 < 0.6:
							aim = m.rick.head_world() + Vector3(g.randf_range(-1, 1), g.randf_range(-0.5, 1), 0)
						elif r2 < 0.7:
							aim = m.rick.global_position + Vector3(g.randf_range(-1, 1), g.randf_range(1, 4), g.randf_range(-1, 1))
						elif r2 < 0.85:
							var fr = m.game.players_by_peer.values()[g.randi_range(0, m.game.players_by_peer.size() - 1)]
							aim = fr.global_position + Vector3.UP * 0.4
						else:
							aim = pos + Vector3(g.randf_range(-8, 8), g.randf_range(0, 4), g.randf_range(-8, 8))
						aim += Vector3(g.randf_range(-0.6, 0.6), g.randf_range(-0.6, 0.6), g.randf_range(-0.6, 0.6))
						var tf := g.randf_range(0.7, 1.4)
						vel = B.q((aim - pos - Vector3(0, -4.9, 0) * tf * tf) / tf)
				elif e.global_position.y < 0.6 and vel.length() < 0.5 and g.randf() < 0.05:
					var hp := 50 + g.randi_range(0, n - 1)
					if m.game.players_by_peer.has(hp):
						held[id] = [hp, g.randi_range(2, 6)]
						grab = 1
						by = hp
				if grab == 0 and vel.length() > 0.0:
					vel = (vel + Vector3(0, -9.8, 0) * dt) * (1.0 - 0.15 * dt)
					pos += vel * dt
					if pos.y < 0.2:
						pos.y = 0.2
						vel = Vector3.ZERO if vel.length() < 4.0 else Vector3(vel.x * 0.3, 0, vel.z * 0.3)
				_do(m, ["ent", id, B.vv(B.q(pos)), B.vv(B.q(vel)), grab, by])
			_do(m, ["now", dt])
			_do(m, ["call", "_tick_food", dt])
			_mark(m, FOOD_KEYS if t % 4 == 0 or t == 159 else ["calls", "hp"])
		items.append({"id": "food#%d seed=%d crew=%d" % [sc, s, n], "in": init.merged({"ops": _ops}), "out": {"steps": _steps}})
	w.write_case("food", SRC, items)


# ------------------------------------------------------------------ A3 crew

const CREW_KEYS := ["calls", "crew", "bodies", "tally", "vfx", "hud"]


func _crew(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1373
	var items: Array = []
	for sc in 10:
		var m = B.make()
		var s := 13730 + sc
		seed(s)
		_begin()
		var n := g.randi_range(1, 8)
		var roster: Array = []
		for k in n:
			var pid := 70 + k
			var pos := B.q(Vector3(g.randf_range(-12, 12), 1.0, g.randf_range(-8, 14)))
			B.add_player(m, pid, "Mate%d" % k, pos, k % 3 != 2)
			roster.append([pid, "Mate%d" % k, B.vv(pos), k % 3 != 2])
		var init := {"seed": s, "roster": roster}
		_do(m, ["rick", B.vv(B.q(Vector3(g.randf_range(-4, 4), 0, g.randf_range(-5, 2))))])
		_do(m, ["set", "phase", ["play", "countdown"][sc % 2]])
		var dt := 1.0 / 20.0
		for t in 120:
			var roll := g.randf()
			var pids: Array = m.game.players_by_peer.keys()
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			if roll < 0.04:
				_do(m, ["set", ["_held_pid", "_eaten_pid"][g.randi_range(0, 1)], pid if g.randf() < 0.7 else 0])
			elif roll < 0.06:
				_do(m, ["call", "down_player", pid, "stomp"])
			elif roll < 0.07:
				_do(m, ["call", "on_player_fell", pid])
			elif roll < 0.08:
				_do(m, ["call", "_spawn_food", "pie", B.vv(B.q(Vector3(g.randf_range(-5, 5), 0.3, g.randf_range(0, 8)))), [0, 0, 0], false])
			elif roll < 0.09 and not m._food.is_empty():
				_do(m, ["call", "on_prop_fell", m._food.keys()[0]])
			elif roll < 0.1:
				_do(m, ["call", "_win", "food"])
			elif roll < 0.11:
				_do(m, ["set", "phase", ["play", "countdown", "post"][g.randi_range(0, 2)]])
			for q in pids:
				var p = m.game.players_by_peer[q]
				var where := g.randf()
				var pos: Vector3
				var vel := Vector3.ZERO
				if where < 0.15:   # on the trampoline mat
					pos = m.TRAMP + Vector3(g.randf_range(-2.4, 2.4), g.randf_range(0.7, 2.1), g.randf_range(-2.4, 2.4))
					vel = Vector3(0, g.randf_range(-3, 1.5), 0)
				elif where < 0.3:   # at his ankles
					pos = m.rick.global_position + Vector3(g.randf_range(-3.8, 3.8), 1.0, g.randf_range(-3.8, 3.8))
				elif where < 0.4:   # over the fence / under the world
					pos = Vector3(g.randf_range(-26, 26), g.randf_range(-3, 2), g.randf_range(-20, 20))
				else:
					pos = p.global_position + Vector3(g.randf_range(-0.5, 0.5), 0, g.randf_range(-0.5, 0.5))
					pos.y = 1.0
				_do(m, ["body", q, B.vv(B.q(pos)), B.vv(B.q(vel)), 0.0 if g.randf() < 0.85 else 0.4, 0 if g.randf() < 0.85 else -1, false])
				_do(m, ["prev", q, m.game.inputs.get(q, {}).get("b", 0)])
				_do(m, ["in", q, [0, 4, 4, 1, 5, 0, 0][g.randi_range(0, 6)]])
			_do(m, ["now", dt])
			_do(m, ["call", "_tick_players", dt])
			_do(m, ["call", "_voice_range"])
			_mark(m, CREW_KEYS if t % 4 == 0 or t == 119 else ["calls"])
		items.append({"id": "crew#%d seed=%d crew=%d" % [sc, s, n], "in": init.merged({"ops": _ops}), "out": {"steps": _steps}})
	# results_text / extra_results over random tallies.
	for k in 40:
		var m = B.make()
		var n := g.randi_range(1, 7)
		var roster: Array = []
		for j in n:
			var pid := 80 + j
			var named := g.randf() < 0.8
			B.add_player(m, pid, "Eater%d" % j, Vector3.ZERO, named)
			roster.append([pid, "Eater%d" % j, named])
		var tallies := {}
		for t in ["dealt", "long_shot", "hero", "cake_boss", "medic", "poured", "rescues", "eaten", "fed_friend", "friendly", "downs", "mad_s", "burped"]:
			var d := {}
			if g.randf() < 0.6:
				for j in g.randi_range(1, n):
					var pid := 80 + g.randi_range(0, n - 1)
					if t in ["dealt", "long_shot", "mad_s", "poured"]:
						d[pid] = snappedf(g.randf_range(0.0, 30.0), 0.01) if t != "poured" else snappedf(g.randf(), 0.001)
					else:
						d[pid] = g.randi_range(0, 9)
			m.get(t).merge(d)
			tallies[t] = B.pairs(d)
		m._won = g.randf() < 0.5
		m._finish = ["food", "cake", ""][g.randi_range(0, 2)]
		m.round_left = snappedf(g.randf_range(0, 75), 0.01)
		m.total = 400.0
		m.awake = snappedf(g.randf_range(0, 400), 0.01)
		m.wipes = g.randi_range(0, 3) if g.randf() < 0.5 else 0
		m.tips = g.randi_range(0, 3) if g.randf() < 0.5 else 0
		var txt: String = m.results_text()
		var aw: Array = m.awarded.duplicate()
		items.append({"id": "results#%d" % k, "in": {"kind": "results", "roster": roster, "tallies": tallies, "won": m._won, "finish": m._finish,
			"round_left": m.round_left, "total": m.total, "awake": m.awake, "wipes": m.wipes, "tips": m.tips},
			"out": {"text": txt, "awarded": aw, "detail": m.award_detail}})
	var mm = B.make()
	for v in [-0.5, 0.0, 0.024, 0.025, 0.026, 0.5, 0.97, 0.975, 1.0, 1.4]:
		for nn in [20, 10, 1]:
			items.append({"id": "bar %s %d" % [v, nn], "in": {"kind": "bar", "v": v, "n": nn}, "out": {"bar": mm._bar(v, nn)}})
	w.write_case("crew", SRC, items)


# ------------------------------------------------------------------ the older cases

func _old_cases(w) -> void:
	var m = B.make()
	var food: Array = []
	for k in m.FOOD:
		food.append([k, m.FOOD[k].name, m.FOOD[k].model, m.FOOD[k].mass, m.FOOD[k].dmg])
	var out := {"food": food}
	for c in Base.CONSTS:
		if c == "FOOD":
			continue
		var v = m.get(c)
		if v is Vector3:
			v = B.vv(v)
		elif v is Vector2:
			v = B.Cut.v2(v)
		elif v is Array and not v.is_empty() and v[0] is Vector3:
			v = v.map(func(x): return B.vv(x))
		out[c.to_lower()] = v
	out["round_time_init"] = m.round_time
	out["cam_dist"] = m.cam_dist
	out["cam_pitch"] = m.cam_pitch
	out["spawn_center"] = B.vv(m.spawn_center)
	out["kill_y"] = m.kill_y
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 3814
	var items: Array = []
	for k in 300:
		var a := B.q(Vector3(g.randf_range(-10, 10), g.randf_range(0, 5), g.randf_range(-10, 10)))
		var b := B.q(Vector3(g.randf_range(-10, 10), g.randf_range(0, 5), g.randf_range(-10, 10)))
		if k % 30 == 0:
			b = a
		var c := B.q(Vector3(g.randf_range(-10, 10), g.randf_range(0, 5), g.randf_range(-10, 10)))
		var yaw := g.randf_range(-7, 7)
		var r := g.randf_range(0.5, 15.0)
		var half := g.randf_range(10.0, 90.0)
		items.append({"id": "geo#%d" % k, "in": {"kind": "geo", "a": B.vv(a), "b": B.vv(b), "c": B.vv(c), "yaw": yaw, "r": r, "half": half},
			"out": {"seg": m._seg_dist(a, b, c), "flat": B.Cut.v2(m._flat(a)), "flat3": B.vv(m._flat3(a)), "wedge": m._in_wedge(c, a, yaw, r, half)}})
	for k in 120:
		var p0 := B.q(Vector3(g.randf_range(-8, 8), g.randf_range(0.5, 4.0), g.randf_range(-2, 14)))
		var v0 := B.q(Vector3(g.randf_range(-8, 8), g.randf_range(-2, 14), g.randf_range(-16, 4)))
		var tgt := B.q(Vector3(g.randf_range(-3, 3), g.randf_range(3, 8), g.randf_range(-5, 0)))
		var t := g.randf_range(0.0, 2.5)
		items.append({"id": "throw#%d" % k, "in": {"kind": "throw", "p0": B.vv(p0), "v0": B.vv(v0), "tgt": B.vv(tgt), "t": t},
			"out": {"fly": B.vv(m._fly(p0, v0, t)), "closest": m._closest(p0, v0, tgt), "height": m._height_at(p0, v0, tgt)}})
	for k in 6:
		items.append({"id": "cake %d" % k, "in": {"kind": "cake", "k": k}, "out": {"status": m._cake_status(k)}})
	for k in 40:
		var d := {}
		for j in g.randi_range(0, 6):
			d[10 + j] = g.randf_range(0.0, 40.0) if g.randf() < 0.7 else float(g.randi_range(0, 9))
		items.append({"id": "sum#%d" % k, "in": {"kind": "sum", "d": B.pairs(d)}, "out": {"sumf": m._sumf(d), "sum": m._sum(d)}})
	w.write_case("statics", SRC, items)

	items = []
	for diff in ["easy", "normal", "hard", "", "bogus"]:
		for n in [0.0, 1.0, 2.0, 2.5, 3.0, 4.0, 5.0, 7.0, 8.0, 12.0, 16.0]:
			m = B.make()
			m._x_difficulty = diff
			items.append({"id": "hp %s %s" % [diff, n], "in": {"kind": "hp", "diff": diff, "n": n}, "out": {"hp": m._hp_for(n)}})
	for k in 60:
		m = B.make()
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
		m = B.make()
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
		tp.global_position = B.q(Vector3(0, g.randf_range(0.5, 3.0), 0))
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
			"out": {"course": m._course_i(), "tells": tells, "spawn": B.vv(m.round_spawn(0, i)), "bench": B.vv(m.bench_spot(bp)),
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
	var m = B.make()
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
					e.global_position = B.q(t + Vector3(g.randf_range(-2, 2), g.randf_range(0.2, 1.3), g.randf_range(-2, 2))) if g.randf() < 0.5 else B.q(Vector3(g.randf_range(-15, 15), 0.2, g.randf_range(-2, 14)))
				e.set_meta("grabbers", 1 if g.randf() < 0.1 else 0)
				moves.append([id, B.vv(e.global_position), e.get_meta("grabbers")])
			op = ["tick", dt, moves]
			m._now += dt
			m._tick_supply(dt)
		ops.append(op)
		var calls: Array = m._x_log.duplicate()
		m._x_log.clear()
		var food: Array = []
		for id in m._food:
			var f: Dictionary = m._food[id]
			food.append([id, f.k, f.fly, f.held, f.by, f.flip, B.vv(f.prev), f.t, f.boop])
		var dec: Array = []
		for d in m._decals:
			dec.append([d.k, B.vv(d.p), d.yaw, d.a, d.b, d.t, d.T])
		var st := {"calls": calls, "timers": [m._flip_t, m._table_t]}
		if k % 8 == 0 or k == 99:
			st["food"] = food
			st["order"] = m._food_order.duplicate()
			st["decals"] = dec
		steps.append(st)
	return {"id": "supply#%d seed=%d crew=%d" % [sc, s, n], "in": {"seed": s, "crew": n, "ops": ops}, "out": {"steps": steps}}


func _downs(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = B.make()
	var s := 4300 + sc
	seed(s)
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
	var init := {"seed": s, "roster": roster, "round_n": m.round_n, "awake": m.awake, "attacks_on": m._attacks_on}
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
		steps.append({"calls": calls, "down": dn, "up_t": B.pairs(m._up_t), "downs": B.pairs(m.downs), "medic": B.pairs(m.medic),
			"wipes": m.wipes, "awake": m.awake, "laugh": [m._laugh_cd, m._laugh_pending], "knocked": kn})
	return {"id": "downs#%d crew=%d" % [sc, n], "in": init.merged({"ops": ops}), "out": {"steps": steps}}


func _fight(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = B.make()
	var s := 3900 + sc
	seed(s)
	var n := g.randi_range(1, 10)
	var roster: Array = []
	for k in n:
		var pid := 20 + k
		var p = m.FakeP.new()
		p.peer_id = pid
		p.pname = "Eater%d" % k
		p.global_position = B.q(Vector3(g.randf_range(-12, 12), 1.0, g.randf_range(-8, 14)))
		m.game.players_by_peer[pid] = p
		m._x_every.append(pid)
		var named := g.randf() < 0.6
		if named:
			m.Net.players[pid] = {"name": p.pname}
		roster.append([pid, p.pname, named, B.vv(p.global_position)])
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
				p.global_position = B.q(Vector3(g.randf_range(-12, 12), 1.0 if g.randf() < 0.8 else g.randf_range(1.0, 4.0), g.randf_range(-8, 14)))
				moves.append([pid, B.vv(p.global_position)])
			m.rick.global_position = B.q(Vector3(g.randf_range(-3, 3), 0, g.randf_range(-5, 0)))
			op = ["move", dt, moves, B.vv(m.rick.global_position)]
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
		steps.append({"calls": m._x_log.duplicate(), "awake": m.awake, "dealt": B.pairs(m.dealt), "aggro": aggro, "target": m._target,
			"cool": m._cool, "last": [m._last_atk, m._last_atk2]})
		m._x_log.clear()
	return {"id": "fight#%d seed=%d crew=%d" % [sc, s, n], "in": init.merged({"ops": ops}), "out": {"steps": steps}}
