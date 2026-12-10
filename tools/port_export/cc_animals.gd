extends RefCounted
## Golden cases (area cc_animals; port/PHASE4.md P4-CC-06): Critter Court's rules, groups B1-B6 of the split map
## (games/critter_court/game.gd + animals.gd:1-69). C#: port/core/Modes/CritterCourt/CourtRules.*.cs + CcAnimals.cs,
## tests: port/tests/Modes/CritterCourt/CcRulesBTests.cs. The shared fakes and recorder: tools/port_export/_cc_src.gd.
##   kit:    B1: animals.gd stats/label, _animal_move / _animal_buttons / _attacks_allowed over random states,
##           _fighters / _enemies / _nearest_enemy / _contact / _in_front / _near / _home_pull over random Pens (Pete too).
##   tick:   B2: 32 sessions (4 per animal kind) of _tick_animal for every animal in the Pen, scripted buttons
##           (taps, holds, jumps), the driver moving bodies (falls into the mud, ring-outs, comebacks happen).
##   shove:  B3: 30 sessions of direct calls: _shove (snails in their shell, Pete, credit), _fell_in_mud, _ringout,
##           _comeback, _fire_back, _tick_landing, _give_ball / _drop_ball / _tick_balls, _to_pen / _make_animal /
##           _make_human (A4's state halves, which group B needs).
##   pen:    B4: 24 sessions of _tick_animal + _tick_pen (clouds, webs, slime, balls, the shrinking ring, Pete waddling in
##           when one team is alone, driving, falling off, leaving), on_player_fell.
##   events: B5: 18 sessions of the half-time events (_tick_event: sprinklers, rocket rain with _tick_rockets, stampede
##           cows), with queries (voice_fx, unstuck_point / unstuck_allowed, extra_results, _sync's state dict).
##   bots:   B6: 20 sessions of bot_input for court and Pen bots (global RNG), state nudged by "set" ops, rockets flying.
## Queries log their answers as ["q", ...] calls (the C# test logs the same).

const Src = preload("res://tools/port_export/_cc_src.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const SRC := "games/critter_court/game.gd"

var S = null


static func _q(v: Vector3, k := 64.0) -> Vector3:
	return (v * k).round() / k


static func _qf(x: float, k := 64.0) -> float:
	return roundf(x * k) / k


func run(w) -> void:
	S = Src.build()
	if S == null:
		return
	_kit(w)
	_tick(w)
	_shove(w)
	_pen(w)
	_events(w)
	_bots(w)


# ------------------------------------------------------------------ set-ups

## A random player state (as a ps row the C# side can load).
func _rand_st(m, g: RandomNumberGenerator, st: Dictionary, animal: bool, kind: int) -> void:
	if animal:
		st["form"] = 1
		st["kind"] = kind
		st["in_pen"] = g.randf() < 0.9
		st["ticket"] = g.randf() < 0.6
		st["cone"] = g.randf() < 0.3
		st["tube"] = 0
		st["spare"] = 0
		if g.randf() < 0.1:
			st["mud_t"] = _qf(g.randf_range(0.0, 2.5))
		if g.randf() < 0.07:
			st["launch_t"] = _qf(g.randf_range(0.0, 1.5))
		if g.randf() < 0.15:
			st["root_t"] = _qf(g.randf_range(0.0, 0.7))
			st["yank_by"] = 0
		if g.randf() < 0.15:
			st["dizzy_t"] = _qf(g.randf_range(0.0, 4.0))
		if g.randf() < 0.2:
			st["atk_cd"] = _qf(g.randf_range(0.0, 2.0))
		if g.randf() < 0.1:
			st["slime_t"] = _qf(g.randf_range(0.0, 0.25))
		if g.randf() < 0.1:
			st["denied_t"] = m._clock + _qf(g.randf_range(-2.0, 8.0))
		if kind == 3 and g.randf() < 0.3:
			st["wind"] = _qf(g.randf_range(0.0, 1.0))
		if kind == 3 and g.randf() < 0.2:
			st["charge_t"] = _qf(g.randf_range(0.0, 0.55))
			st["charge_dir"] = _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)).normalized())
			st["charge_v"] = _qf(g.randf_range(6.0, 11.0))
			st["charge_k"] = _qf(g.randf_range(0.1, 1.0))
		if kind == 0 and g.randf() < 0.2:
			st["dash_t"] = _qf(g.randf_range(0.0, 0.36))
			st["dash_dir"] = _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)).normalized())
		if kind == 4 and g.randf() < 0.2:
			st["shell"] = true
			st["shell_t"] = _qf(g.randf_range(0.0, 2.0))
		if kind == 2 and g.randf() < 0.2:
			st["peck_n"] = g.randi_range(1, 4)
			st["peck_t"] = _qf(g.randf_range(0.0, 0.15))
		if kind == 6 and g.randf() < 0.15:
			st["flop"] = true
		if g.randf() < 0.3:
			st["last_shove"] = g.randi_range(30, 37)
			st["last_shove_t"] = m._clock - _qf(g.randf_range(0.0, 6.0))
	else:
		st["tube"] = g.randi_range(0, 1)
		st["spare"] = g.randi_range(0, 3)
		st["cone"] = g.randf() < 0.2
		if g.randf() < 0.1:
			st["flying"] = true
			st["land_t"] = _qf(g.randf_range(-0.2, 1.8))
		if g.randf() < 0.15:
			st["beat"] = _qf(g.randf_range(0.0, 1.2))


## n players (pids 30.., both teams): `animals` of them animals in the Pen (on the ring), the rest humans on the court.
## kinds: the animals' kinds in order (random when short). pete: Pete waddles about too. balls: beetles get a ball.
func _pop(m, g: RandomNumberGenerator, n: int, animals: int, kinds: Array, pete: bool, teams := []) -> Dictionary:
	var rows: Array = []
	var s: Dictionary = m.size_of(m.size_i)
	var r: float = m._pen_r()
	for j in n:
		var pid := 30 + j
		var t: int = teams[j] if j < teams.size() else j % 2
		var animal := j < animals
		var pos: Vector3
		if animal:
			var a := g.randf_range(0, TAU)
			var rr := g.randf_range(0.0, r + (0.6 if g.randf() < 0.2 else -0.2))
			pos = _q(m.PEN + Vector3(cos(a) * rr, m.PEN_Y + 0.5 + (g.randf_range(0, 1.5) if g.randf() < 0.2 else 0.0), sin(a) * rr))
		else:
			pos = _q(Vector3(m.side(t) * g.randf_range(0.5, float(s.hx) - 0.5), 1.0, m.court_cz(m.size_i) + g.randf_range(-float(s.hz) + 0.5, float(s.hz) - 0.5)))
		var p = Src.add_body(m, pid, t, pos, "P%d" % pid)
		var f := Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1))
		f = _q(f.normalized()) if f.length() > 0.2 else Vector3(0, 0, -1)
		p.facing = f
		p.aim_flat = f if g.randf() < 0.7 else _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)).normalized())
		p.aim = _q((p.aim_flat + Vector3(0, -0.3, 0)).normalized())
		p.linear_velocity = _q(Vector3(g.randf_range(-3, 3), g.randf_range(-1, 1), g.randf_range(-3, 3)))
		p.grounded = g.randf() < 0.75
		var st: Dictionary = m._ensure(pid)
		var kind: int = kinds[j] if j < kinds.size() else g.randi_range(0, 7)
		_rand_st(m, g, st, animal, kind)
		if animal:
			p.mass = 60.0 * float(m.Animals.stats(kind)["weight"])
			p.set_meta("cc_shape", true)
			p.axis_lock_angular_x = true
			p.axis_lock_angular_z = true
			p.set_meta("feel_off", ["jump"])
		rows.append(pid)
	var balls: Array = []
	for pid in m.game.players_by_peer:
		var st: Dictionary = m.ps[pid]
		if int(st.form) != 0 and int(st.kind) == 7 and bool(st.in_pen) and g.randf() < 0.85:
			var b = m.FakeProp.new()
			b.eid = 650 + balls.size()
			b.kind = "ball"
			b.mass = m.BALL_MASS
			b._x_log = m.game._x_log
			var p = m.game.players_by_peer[pid]
			b.global_position = _q(p.global_position + Vector3(g.randf_range(-2, 2), 0, g.randf_range(-2, 2)))
			b.linear_velocity = _q(Vector3(g.randf_range(-6, 6), 0, g.randf_range(-6, 6)))
			m.game.entities[b.eid] = b
			st["ball"] = b
			st["ball_t"] = _qf(g.randf_range(0.0, 6.0))
			m.balls[b.eid] = pid
			balls.append([b.eid, pid])
	var pt = null
	if pete:
		var e = m.FakeProp.new()
		e.eid = 600
		e.kind = "pete"
		e.mass = 60.0 * 1.4
		e._x_log = m.game._x_log
		var a := g.randf_range(0, TAU)
		e.global_position = _q(m.PEN + Vector3(cos(a) * r * 0.6, m.PEN_Y + 0.5, sin(a) * r * 0.6))
		m.game.entities[600] = e
		m.pete = e
		m.pete_st = {"last_shove": 0, "last_shove_t": -99.0, "mud_t": 0.0, "cd": _qf(g.randf_range(0.0, 1.0)), "dead_t": 0.0,
			"dead_cd": 5.0, "root_t": 0.0, "yank_by": 0}
		pt = [600, Src.snap(m).pete_st]
	var ps := {}
	for pid in m.ps:
		ps[str(pid)] = Src._st_row(m.ps[pid])
	var bodies: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		bodies.append([pid, p.team, p.pname, p.mass, p.has_meta("cc_shape"), p.axis_lock_angular_x, p.has_meta("feel_off")])
	return {"size_i": m.size_i, "lab": m.Net.lab, "clock": m._clock, "pen_t": m._pen_t, "bodies": bodies, "ps": ps, "balls": balls,
		"pete": pt, "props": balls.map(func(x): return [x[0], "ball", m.BALL_MASS]) + ([[600, "pete", 84.0]] if pete else [])}


static func _item(id: String, sd: int, setup: Dictionary, rec: Dictionary) -> Dictionary:
	Src.cleanup(rec.m)
	return {"id": id, "in": {"seed": sd, "setup": setup, "w0": rec.w0, "ops": rec.ops}, "out": {"s0": rec.s0, "b0": rec.b0, "steps": rec.steps}}


## Scripted buttons for the animals this tick: [[pid, raw_b, press], ...] (set into _raw / _press).
func _buttons(m, g: RandomNumberGenerator, held: Dictionary, subject: int) -> Array:
	var rows: Array = []
	for pid in m.game.players_by_peer:
		var st: Dictionary = m.ps[pid]
		if int(st.form) == 0:
			continue
		var prev: int = int(held.get(pid, 0))
		var b := prev
		var hold: bool = pid == subject
		if g.randf() < (0.25 if hold else 0.12):
			b ^= 4
		if g.randf() < 0.15:
			b ^= 1
		if g.randf() < 0.03:
			b ^= 2
		held[pid] = b
		rows.append([pid, b, b & ~prev])
	return rows


static func _set_rp(m, rows: Array) -> void:
	for r in rows:
		m._raw[r[0]] = {"b": r[1]}
		m._press[r[0]] = r[2]


static func _tick_animals(m, dt: float) -> void:
	for p in m.players():
		var st: Dictionary = m._ensure(p.peer_id)
		if int(st["form"]) != 0:
			m._tick_animal(p, st, dt)


# ------------------------------------------------------------------ kit (B1)

func _kit(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1397
	var items: Array = []
	var m0 = Src.make(S)
	var st_out: Array = []
	for k in range(-1, 10):
		var a: Dictionary = m0.Animals.stats(k)
		st_out.append([a.name, a.weight, a.speed, a.cd, a.top, a.get("keys", ""), a.get("line", ""), m0.Animals.label(k)])
	items.append({"id": "stats", "in": {"kind": "stats"}, "out": {"stats": st_out, "kinds": m0.Animals.KINDS, "pete": m0.Animals.PETE,
		"voices": m0.VOICES}})
	for k in 400:
		var m = Src.make(S)
		var p = Src.add_body(m, 30, k % 2, Vector3.ZERO)
		p.aim_flat = _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)).normalized()) if g.randf() < 0.9 else Vector3(0.05, 0, 0.0)
		p.linear_velocity = _q(Vector3(g.randf_range(-6, 6), g.randf_range(-2, 2), g.randf_range(-6, 6)))
		var st: Dictionary = m._ensure(30)
		_rand_st(m, g, st, true, g.randi_range(0, 7))
		var mv := Vector2(_qf(g.randf_range(-1.4, 1.4)), _qf(g.randf_range(-1.4, 1.4)))
		var b := g.randi_range(0, 31)
		items.append({"id": "move#%d" % k, "in": {"kind": "move", "st": Src._st_row(st), "aim_flat": Cut.v3(p.aim_flat),
			"vel": Cut.v3(p.linear_velocity), "m": Cut.v2(mv), "b": b},
			"out": {"m": Cut.v2(m._animal_move(p, st, mv)), "b": m._animal_buttons(p, st, b), "atk": m._attacks_allowed(st)}})
	for k in 80:
		var sd := 9700 + k
		seed(sd)
		var m = Src.make(S)
		m.size_i = g.randi_range(0, 2)
		m._clock = _qf(g.randf_range(0, 60))
		var n := g.randi_range(1, 8)
		var su := _pop(m, g, n, g.randi_range(0, n), [], g.randf() < 0.4)
		var res: Array = []
		var fighters: Array = m._fighters()
		var all: Array = fighters.duplicate()
		for pid in m.game.players_by_peer:
			if not all.has(m.game.players_by_peer[pid]):
				all.append(m.game.players_by_peer[pid])
		for b in all:
			var dir := _q(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)).normalized())
			var reach := _qf(g.randf_range(0.8, 2.0))
			var cone := _qf(g.randf_range(30.0, 90.0))
			var rr := _qf(g.randf_range(0.5, 6.0))
			var spd := _qf(g.randf_range(1.0, 4.0))
			res.append([Src._bid(b), m._team_of_body(b), m._enemies(b).map(func(e): return Src._bid(e)), Src._bid(m._nearest_enemy(b, rr)),
				Src._bid(m._contact(b, reach, dir)), m._in_front(b, reach, dir, cone).map(func(e): return Src._bid(e)),
				m._near(b, rr).map(func(e): return Src._bid(e)), Cut.v3(m._home_pull(b, spd)), [Cut.v3(dir), reach, cone, rr, spd]])
		var w0: Dictionary = Src.world(m)
		Src.cleanup(m)
		items.append({"id": "near#%d" % k, "in": {"kind": "near", "seed": sd, "setup": su, "w0": w0},
			"out": {"fighters": fighters.map(func(e): return Src._bid(e)), "res": res}})
	w.write_case("kit", SRC, items)


# ------------------------------------------------------------------ tick (B2)

func _tick(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1398
	var items: Array = []
	for kind in 8:
		for v in 4:
			var sd := 9800 + kind * 10 + v
			seed(sd)
			var m = Src.make(S, "critter_balance" if v == 3 else "")
			m.size_i = g.randi_range(0, 2)
			m._clock = _qf(g.randf_range(0, 60))
			m._pen_t = _qf(g.randf_range(0, 40))
			var n := g.randi_range(2, 5)
			var kinds := [kind]
			for j in n - 1:
				kinds.append(g.randi_range(0, 7))
			var su := _pop(m, g, n + (1 if v == 2 else 0), n, kinds, v == 1)
			var rec := Src.rec_new(m, g)
			var held := {}
			var dt := 1.0 / 30.0
			for j in 90:
				var rows := _buttons(m, g, held, 30)
				_set_rp(m, rows)
				Src.rec_op(rec, {"k": "atick", "dt": dt, "rp": rows}, func():
					m._clock += dt
					_tick_animals(m, dt), dt)
			items.append(_item("tick k=%d #%d" % [kind, v], sd, su, rec))
	w.write_case("tick", SRC, items)


# ------------------------------------------------------------------ shove (B3)

func _shove(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1399
	var items: Array = []
	for k in 30:
		var sd := 9900 + k
		seed(sd)
		var m = Src.make(S)
		m.size_i = g.randi_range(0, 2)
		m._clock = _qf(g.randf_range(0, 60))
		var n := g.randi_range(2, 7)
		var su := _pop(m, g, n, g.randi_range(1, n), [], g.randf() < 0.4)
		var rec := Src.rec_new(m, g)
		var dt := 1.0 / 30.0
		for j in 50:
			var pids: Array = m.game.players_by_peer.keys()
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			var p = m.game.players_by_peer[pid]
			var st: Dictionary = m._ensure(pid)
			var r := g.randf()
			if r < 0.25:
				var tgt: int = pid if g.randf() < 0.85 or m.pete == null else -1
				var byk := g.randi_range(-2, pids.size() - 1)   # -2 nobody, -1 Pete
				var by: int = 0 if byk == -2 else (-1 if byk == -1 else pids[byk])
				var dir := _q(Vector3(g.randf_range(-1, 1), g.randf_range(-0.5, 0.5), g.randf_range(-1, 1))) if g.randf() < 0.9 else Vector3.ZERO
				var spd := _qf(g.randf_range(1, 12))
				var up := _qf(g.randf_range(0.5, 3))
				Src.rec_op(rec, {"k": "shove", "b": tgt, "by": by, "dir": Cut.v3(dir), "spd": spd, "up": up}, func():
					var bb = m.pete if tgt == -1 else p
					var byb = null if by == 0 else (m.pete if by == -1 else m.game.players_by_peer[by])
					if bb != null:
						m._shove(bb, dir, spd, up, byb), dt)
			elif r < 0.35 and int(st.form) != 0:
				Src.rec_op(rec, {"k": "mud", "pid": pid}, func(): m._fell_in_mud(p, st), dt)
			elif r < 0.45:
				var who: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.85 else m.PETE_ID
				var vic: int = -1 if m.pete != null and g.randf() < 0.3 else pid
				Src.rec_op(rec, {"k": "ringout", "who": who, "vic": vic}, func(): m._ringout(who, m.pete if vic == -1 else p), dt)
			elif r < 0.5 and int(st.form) != 0:
				Src.rec_op(rec, {"k": "comeback", "pid": pid}, func(): m._comeback(p, st), dt)
			elif r < 0.55 and int(st.form) != 0:
				Src.rec_op(rec, {"k": "fire_back", "pid": pid}, func(): m._fire_back(p, st), dt)
			elif r < 0.62:
				Src.rec_op(rec, {"k": "landing", "pid": pid}, func(): m._tick_landing(p, st), dt)
			elif r < 0.67 and int(st.form) != 0:
				Src.rec_op(rec, {"k": "give_ball", "pid": pid}, func(): m._give_ball(p, st), dt)
			elif r < 0.7:
				Src.rec_op(rec, {"k": "drop_ball", "pid": pid}, func(): m._drop_ball(st), dt)
			elif r < 0.75 and int(st.form) != 0:
				Src.rec_op(rec, {"k": "to_pen", "pid": pid}, func(): m._to_pen(p), dt)
			elif r < 0.78:
				Src.rec_op(rec, {"k": "make_human", "pid": pid}, func(): m._make_human(p), dt)
			elif r < 0.8:
				var kd := g.randi_range(0, 7)
				Src.rec_op(rec, {"k": "make_animal", "pid": pid, "kind": kd}, func(): m._make_animal(p, kd), dt)
			else:
				Src.rec_op(rec, {"k": "balls", "dt": dt}, func():
					m._clock += dt
					m._tick_balls(dt), dt)
		items.append(_item("shove#%d" % k, sd, su, rec))
	w.write_case("shove", SRC, items)


# ------------------------------------------------------------------ pen (B4)

func _pen(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1400
	var items: Array = []
	for k in 24:
		var sd := 10000 + k
		seed(sd)
		var m = Src.make(S, "critter_balance" if k % 6 == 5 else "")
		m.size_i = g.randi_range(0, 2)
		m._clock = _qf(g.randf_range(0, 60))
		m._pen_t = _qf(g.randf_range(0, 45))
		m._last_out = m._clock - _qf(g.randf_range(0, 15))
		var n := g.randi_range(2, 6)
		var lonely := k % 3 == 0
		var teams: Array = []
		for j in n:
			teams.append(0 if lonely and j < n - 1 else j % 2)
		var na := n - 1 if lonely else g.randi_range(1, n)
		var su := _pop(m, g, n, na, [], k % 4 == 1, teams)
		su["last_out"] = m._last_out
		var rec := Src.rec_new(m, g)
		var held := {}
		var dt := 1.0 / 20.0
		for j in 150:
			if g.randf() < 0.02:
				var pids: Array = m.game.players_by_peer.keys()
				var pid: int = pids[g.randi_range(0, pids.size() - 1)]
				Src.rec_op(rec, {"k": "fell", "pid": pid}, func(): m.on_player_fell(m.game.players_by_peer[pid]), dt)
				continue
			var rows := _buttons(m, g, held, -1)
			_set_rp(m, rows)
			Src.rec_op(rec, {"k": "ptick", "dt": dt, "rp": rows}, func():
				m._clock += dt
				_tick_animals(m, dt)
				m._tick_pen(dt), dt)
		items.append(_item("pen#%d" % k, sd, su, rec))
	w.write_case("pen", SRC, items)


# ------------------------------------------------------------------ events (B5)

## The queries a tick's state answers: voice_fx and unstuck per player, extra_results, _sync's dict.
static func _query(m) -> void:
	var v: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		v.append([pid, m.voice_fx(pid), Cut.v3(m.unstuck_point(p)), m.unstuck_allowed(p)])
	v.append([99, m.voice_fx(99), null, null])
	m.awarded.clear()
	m.award_detail.clear()
	var lines: Array = m.extra_results()
	m._x_log_add(["q", v, lines, m.awarded.duplicate(true), Src._pairs(m.award_detail)])
	m._sync()


func _events(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1401
	var items: Array = []
	for k in 18:
		var sd := 10100 + k
		seed(sd)
		var m = Src.make(S, "critter_event" if k % 3 == 0 else ("critter_pen" if k == 17 else ""))
		m.size_i = g.randi_range(0, 2)
		m.round_n = 1 + k % 4
		m._clock = _qf(g.randf_range(0, 60))
		m._round_t = 38.0 + _qf(g.randf_range(0.0, 2.0))
		m.round_left = 75.0 - m._round_t if k % 5 != 4 else 7.0
		m.level_seed = -1 if k % 2 == 0 else k
		m.phase = "play" if k % 7 != 6 else "post"
		m.cc_ot = k % 4 == 3
		var n := g.randi_range(2, 8)
		var su := _pop(m, g, n, g.randi_range(0, n / 2), [], k % 5 == 2)
		for pid in m.game.players_by_peer:
			if pid % 3 != 0:
				m.Net.players[pid] = {"name": "Net%d" % pid, "bot": pid % 7 == 0}
		# some match stats for the awards
		for d in [m.zookeeper, m.catches, m.rocket_jumps, m.butterfingers, m.shield_holder, m.shield_taken, m.friendly_fire, m.apex,
				m.comeback_kid, m.denied, m.self_falls, m.trampled, m.soaked]:
			for j in g.randi_range(0, 3):
				d[30 + g.randi_range(0, n + 1)] = g.randi_range(0, 5)
		su["net"] = m.Net.players.keys().map(func(pid): return [pid, m.Net.players[pid].bot])
		su["stats"] = [Src._pairs(m.zookeeper), Src._pairs(m.catches), Src._pairs(m.rocket_jumps), Src._pairs(m.butterfingers),
			Src._pairs(m.shield_holder), Src._pairs(m.shield_taken), Src._pairs(m.friendly_fire), Src._pairs(m.apex),
			Src._pairs(m.comeback_kid), Src._pairs(m.denied), Src._pairs(m.self_falls), Src._pairs(m.trampled), Src._pairs(m.soaked)]
		su["round"] = [m.round_n, m._round_t, m.round_left, m.level_seed, m.phase, m.cc_ot]
		var rec := Src.rec_new(m, g)
		var dt := 0.1
		for j in 170:
			if j % 25 == 0:
				Src.rec_op(rec, {"k": "query"}, func(): _query(m))
			Src.rec_op(rec, {"k": "etick", "dt": dt}, func():
				m._clock += dt
				m._round_t += dt
				m.round_left -= dt
				m._tick_event(dt)
				m._tick_rockets(dt), dt)
		Src.rec_op(rec, {"k": "query"}, func(): _query(m))
		items.append(_item("events#%d" % k, sd, su, rec))
	w.write_case("events", SRC, items)


# ------------------------------------------------------------------ bots (B6)

func _bots(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1402
	var items: Array = []
	for k in 20:
		var sd := 10200 + k
		seed(sd)
		var m = Src.make(S)
		m.size_i = g.randi_range(0, 2)
		m._clock = _qf(g.randf_range(0, 60))
		m._pen_t = _qf(g.randf_range(0, 30))
		var n := g.randi_range(2, 8)
		var su := _pop(m, g, n, g.randi_range(0, n), [], k % 4 == 1)
		var s: Dictionary = m.size_of(m.size_i)
		for t in 2:
			if g.randf() < 0.6:
				m.golds.append([_q(Vector3(m.side(t) * m.GOLD_X, 0.35, m.court_cz(m.size_i) + g.randf_range(-4, 4))), t])
		su["golds"] = m.golds.map(func(x): return [Cut.v3(x[0]), x[1]])
		var rec := Src.rec_new(m, g)
		var dt := 0.1
		for j in 120:
			var pids: Array = m.game.players_by_peer.keys()
			var r := g.randf()
			if r < 0.06:
				# a rocket at someone (enemy rockets make the court bots dodge or catch)
				var by: int = pids[g.randi_range(0, pids.size() - 1)]
				var tgt = m.game.players_by_peer[pids[g.randi_range(0, pids.size() - 1)]]
				var from: Vector3 = m.game.players_by_peer[by].global_position + Vector3.UP * 0.5
				var vel := _q((tgt.global_position - from).normalized() * m.R_SPEED) if (tgt.global_position - from).length() > 0.5 else Vector3(0, 0, -17)
				var team: int = m.game.players_by_peer[by].team
				Src.rec_op(rec, {"k": "launch", "by": by, "pos": Cut.v3(from), "vel": Cut.v3(vel), "team": team, "gold": false, "soft": false},
					func(): m.launch(by, from, vel, team, false))
				continue
			if r < 0.12:
				var pid: int = pids[g.randi_range(0, pids.size() - 1)]
				var key: String = ["atk_cd", "wind", "charge_t", "dash_t", "peck_n", "shell", "tube", "reload", "beat"][g.randi_range(0, 8)]
				var val
				match key:
					"peck_n", "tube":
						val = g.randi_range(0, 1 if key == "tube" else 4)
					"shell":
						val = g.randf() < 0.5
					_:
						val = _qf(g.randf_range(0.0, 1.0))
				Src.rec_op(rec, {"k": "set", "ps": [[pid, key, val]]}, func(): m._ensure(pid)[key] = val)
				continue
			Src.rec_op(rec, {"k": "bots", "dt": dt}, func():
				m._clock += dt
				m._bt += dt
				var outs: Array = []
				for pid in m.game.players_by_peer:
					var inp: Dictionary = m.bot_input(pid, m._bt)
					m.game.inputs[pid] = inp
					outs.append([pid, Src.inp_row(pid, inp) if not inp.is_empty() else null])
				m._x_log_add(["q", outs])
				m._tick_rockets(dt), dt)
		items.append(_item("bots#%d" % k, sd, su, rec))
	w.write_case("bots", SRC, items)
