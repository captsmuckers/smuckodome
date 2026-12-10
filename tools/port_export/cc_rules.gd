extends RefCounted
## Golden cases (area cc_rules; port/PHASE4.md P4-CC-01): Critter Court's rules, groups A1-A4 of the split map
## (games/critter_court/game.gd). C#: port/core/Modes/CritterCourt/CourtRules.*.cs, tests:
## port/tests/Modes/CritterCourt/CcRulesATests.cs. (critter_court_rules is the older pure-core area: consts, geometry,
## aim, pack, the Pen ring, teams; critter_court is the cover generator.)
##   court:   A1: spawn_data's team pick, _drop_point / _ladder_point (global RNG), pname_of, hud, round_lines, _solo_lab.
##   fire:    A2: _seg_seg_dist / closest points, _axis, _tick_golds, _fire (+ launch, _cands, _muzzle).
##   rockets: A3: 36 seeded sessions on the court: fires, rocket ticks (people first, then the scripted ray: floor and
##            cover spheres), catches (grab pressed in time, facing the rocket), butterfingers, human shields, gold and
##            soft (rain) rockets, direct explode() calls, _turn / _roll (global RNG).
##   rounds:  A4: 12 seeded rounds through setup_round + round_tick (the clock and round_left advanced by the driver)
##            with random inputs, buzzers (end_round(timeout_winners()), NEXT HIT WINS) and the Pen (all of group B runs
##            inside round_tick: these cases are the integration test).
## Every session item: in {seed, setup, w0, ops}, out {s0, steps: [{calls, d}]}; see tools/port_export/_cc_src.gd.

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
	_court(w)
	_fire(w)
	_rockets(w)
	_rounds(w)


# ------------------------------------------------------------------ court (A1)

func _court(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1393
	var items: Array = []
	for lab in ["", "critter_rocket", "critter_pen", "critter_balance", "critter_reload", "critter_ui", "cc_procgen", "critter_match"]:
		var m = Src.make(S, lab)
		items.append({"id": "solo %s" % lab, "in": {"kind": "solo", "lab": lab}, "out": {"solo": m._solo_lab()}})
	for k in 60:
		var m = Src.make(S)
		var roster: Array = []
		for j in g.randi_range(0, 7):
			var pid := 30 + j if g.randf() < 0.6 else 940 + j
			if m.game.players_by_peer.has(pid):
				continue
			var t := g.randi_range(0, 1)
			var bot := pid >= 940 and g.randf() < 0.8
			var body := g.randf() < 0.85
			if body:
				Src.add_body(m, pid, t, Vector3.ZERO)
			elif g.randf() < 0.7:
				m.teams[pid] = t
			if bot:
				m.my_bots.append(pid)
			roster.append([pid, t, body, bot, m.teams.has(pid)])
		var q := 20 + g.randi_range(0, 6)
		var peer := g.randf() < 0.7
		if peer:
			m.Net.peers[q] = true
		if g.randf() < 0.3:
			m.team_plan[q] = g.randi_range(0, 1)
		var plan = m.team_plan.get(q)
		var had: bool = m.teams.has(q)
		if had or g.randf() < 0.2:
			m.teams[q] = g.randi_range(0, 1)
			if g.randf() < 0.3:
				m.my_bots.append(q)
		var pre := Src._pairs(m.teams)
		var d: Dictionary = m.spawn_data(q)
		items.append({"id": "spawn_data#%d" % k, "in": {"kind": "spawn_data", "pid": q, "peer": peer, "plan": plan, "roster": roster,
			"teams": pre, "bots": m.my_bots.duplicate()}, "out": {"team": d["team"], "hat": Cut.v3(Vector3(d["hat"].r, d["hat"].g, d["hat"].b)),
			"teams": Src._pairs(m.teams)}})
	for lab in ["", "critter_balance"]:
		for si in 3:
			for k in 12:
				var m = Src.make(S, lab)
				m.size_i = si
				m._pen_t = _qf(g.randf_range(0.0, 100.0))
				var sd := 5000 + k * 7 + si
				seed(sd)
				var pts: Array = []
				for t in 2:
					pts.append(Cut.v3(m._drop_point(t)))
					pts.append(Cut.v3(m._ladder_point(t)))
				items.append({"id": "points %s s=%d #%d" % [lab, si, k], "in": {"kind": "points", "lab": lab, "size_i": si,
					"pen_t": m._pen_t, "seed": sd}, "out": {"pts": pts}})
	for k in 40:
		var m = Src.make(S)
		var rows: Array = []
		for j in g.randi_range(0, 9):
			var pid := 30 + j if g.randf() < 0.7 else 940 + j
			if m.game.players_by_peer.has(pid):
				continue
			var t := g.randi_range(0, 1) if g.randf() < 0.9 else 2
			var nm := "" if g.randf() < 0.2 else "N%d" % j
			var body := g.randf() < 0.85
			if body:
				var p = Src.add_body(m, pid, t, Vector3.ZERO)
				p.pname = nm
				if t == 2:
					m.teams.erase(pid)
			var net := g.randf() < 0.5
			if net:
				m.Net.players[pid] = {"name": "Net%d" % pid, "bot": false}
			var form := 0 if g.randf() < 0.6 else 1
			if body or g.randf() < 0.3:
				m._ensure(pid)["form"] = form
			rows.append([pid, t, nm, body, net, form, m.ps.has(pid)])
		m.round_n = g.randi_range(0, 2)
		m.cc_ot = g.randf() < 0.4
		m.phase = ["play", "post", "countdown"][g.randi_range(0, 2)]
		var names: Array = []
		for pid in [30, 31, 32, 940, 941, 99]:
			names.append(m.pname_of(pid))
		var h: Dictionary = m.hud()
		items.append({"id": "hud#%d" % k, "in": {"kind": "hud", "rows": rows, "round_n": m.round_n, "ot": m.cc_ot, "phase": m.phase},
			"out": {"names": names, "hud": _jj(h), "lines": m.round_lines(), "ps": m.ps.keys()}})
	w.write_case("court", SRC, items)


# ------------------------------------------------------------------ fire (A2)

func _fire(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1394
	var items: Array = []
	var m = Src.make(S)
	for k in 400:
		var a := _q(Vector3(g.randf_range(-5, 5), g.randf_range(-1, 3), g.randf_range(-5, 5)))
		var b := _q(Vector3(g.randf_range(-5, 5), g.randf_range(-1, 3), g.randf_range(-5, 5)))
		var c := _q(Vector3(g.randf_range(-5, 5), g.randf_range(-1, 3), g.randf_range(-5, 5)))
		var d := _q(Vector3(g.randf_range(-5, 5), g.randf_range(-1, 3), g.randf_range(-5, 5)))
		match k % 8:
			1:
				b = a   # a point
			2:
				d = c + (b - a) * 0.5   # parallel
			3:
				c = a + Vector3(0, 0.25, 0)
				d = b + Vector3(0, 0.25, 0)
			4:
				d = c
		var cps := Geometry3D.get_closest_points_between_segments(a, b, c, d)
		var cp := Geometry3D.get_closest_point_to_segment(c, a, b)
		items.append({"id": "seg#%d" % k, "in": {"kind": "seg", "p": [Cut.v3(a), Cut.v3(b), Cut.v3(c), Cut.v3(d)]},
			"out": {"dist": m._seg_seg_dist(a, b, c, d), "ps": Cut.v3(cps[0]), "qt": Cut.v3(cps[1]), "cp": Cut.v3(cp)}})
	for k in 60:
		m = Src.make(S)
		var p = Src.add_body(m, 30, 0, _q(Vector3(g.randf_range(-9, 9), g.randf_range(0.5, 2), g.randf_range(-9, 9))))
		var tilt := g.randf_range(-1.6, 1.6) if k % 3 != 0 else 0.0
		p.global_basis = Basis(Vector3.RIGHT, tilt) if k % 2 == 0 else Basis(Vector3.FORWARD, tilt)
		var st: Dictionary = m._ensure(30)
		st["form"] = k % 2
		var ax: Array = m._axis(p, st)
		items.append({"id": "axis#%d" % k, "in": {"kind": "axis", "pos": Cut.v3(p.global_position), "up": Cut.v3(p.global_basis.y), "form": st.form},
			"out": {"ax": [Cut.v3(ax[0]), Cut.v3(ax[1])], "muzzle": Cut.v3(m._muzzle(p))}})
	w.write_case("fire_geom", SRC, items)

	# golds and shots: one-op sessions over random courts
	items = []
	for k in 160:
		var sd := 9100 + k
		seed(sd)
		m = Src.make(S)
		m.size_i = g.randi_range(0, 2)
		var n := g.randi_range(1, 8)
		var setup := _court_bodies(m, g, n, 0.25)
		var s: Dictionary = m.size_of(m.size_i)
		for t in 2:
			for j in int(s.gold) / 2:
				m.golds.append([_q(Vector3(m.side(t) * m.GOLD_X, 0.35, m.court_cz(m.size_i) + g.randf_range(-5, 5))), t])
		for pid in m.game.players_by_peer:
			var p = m.game.players_by_peer[pid]
			if g.randf() < 0.5 and not m.golds.is_empty():
				var gg = m.golds[g.randi_range(0, m.golds.size() - 1)]
				p.global_position = _q(gg[0] + Vector3.UP * 0.5 + Vector3(g.randf_range(-1.3, 1.3), 0, g.randf_range(-1.3, 1.3)))
		setup["golds"] = m.golds.map(func(x): return [Cut.v3(x[0]), x[1]])
		var rec := Src.rec_new(m, g)
		for j in 6:
			if j % 2 == 0:
				Src.rec_op(rec, {"k": "golds"}, func(): m._tick_golds(), 0.05)
			else:
				var who: Array = []
				for pid in m.game.players_by_peer:
					who.append(pid)
				var pid: int = who[g.randi_range(0, who.size() - 1)]
				Src.rec_op(rec, {"k": "fire", "pid": pid}, func(): m._fire(m.game.players_by_peer[pid], m._ensure(pid)), 0.05)
		items.append(_item("golds#%d" % k, sd, setup, rec))
	w.write_case("fire", SRC, items)


## n random bodies on the court (both teams), some knocked / tilted / holding a teammate or a prop, some animals or in
## the beat, random launcher state. Returns the set-up (what the C# side rebuilds).
func _court_bodies(m, g: RandomNumberGenerator, n: int, animals: float) -> Dictionary:
	var s: Dictionary = m.size_of(m.size_i)
	var rows: Array = []
	for j in n:
		var t := j % 2
		var pid := 30 + j if g.randf() < 0.7 else 940 + j
		var pos := _q(Vector3(m.side(t) * g.randf_range(0.5, float(s.hx) - 0.5), 1.0, m.court_cz(m.size_i) + g.randf_range(-float(s.hz) + 0.5, float(s.hz) - 0.5)))
		var p = Src.add_body(m, pid, t, pos, "P%d" % pid)
		p.aim = _q(Vector3(-m.side(t) + g.randf_range(-0.6, 0.6), g.randf_range(-0.5, 0.4), g.randf_range(-0.6, 0.6)).normalized())
		p.aim_flat = Vector3(p.aim.x, 0, p.aim.z).normalized()
		p.facing = p.aim_flat
		if g.randf() < 0.1:
			p.knocked = _qf(g.randf_range(0.1, 1.0))
		if g.randf() < 0.1:
			p.global_basis = Basis(Vector3.RIGHT, g.randf_range(-1.5, 1.5))
		var st: Dictionary = m._ensure(pid)
		st["tube"] = g.randi_range(0, 1)
		st["spare"] = g.randi_range(0, 3)
		st["gold"] = g.randi_range(0, 2) if g.randf() < 0.3 else 0
		st["reload"] = _qf(g.randf_range(0.0, 0.9)) if g.randf() < 0.3 else 0.0
		st["prot"] = _qf(g.randf_range(0.0, 2.0)) if g.randf() < 0.2 else 0.0
		st["last_kind"] = g.randi_range(-1, 7)
		if g.randf() < animals:
			st["form"] = 1
			st["kind"] = g.randi_range(0, 7)
			st["beat"] = _qf(g.randf_range(0.0, 1.2)) if g.randf() < 0.4 else 0.0
		rows.append([pid, t, "P%d" % pid, st.tube, st.spare, st.gold, st.reload, st.prot, st.last_kind, st.form, st.kind, st.beat])
	# grabs: some hold a teammate (human shields), some a prop
	var holds: Array = []
	for pid in m.game.players_by_peer:
		var p = m.game.players_by_peer[pid]
		if g.randf() < 0.15:
			var mates: Array = []
			for q in m.game.players_by_peer:
				if q != pid and m.game.players_by_peer[q].team == p.team:
					mates.append(q)
			if not mates.is_empty():
				var q: int = mates[g.randi_range(0, mates.size() - 1)]
				p.grab_target = m.game.players_by_peer[q]
				holds.append([pid, q])
		elif g.randf() < 0.05:
			p.grab_target = m.FakeProp.new()
			holds.append([pid, -1])
	return {"size_i": m.size_i, "lab": m.Net.lab, "rows": rows, "holds": holds}


static func _item(id: String, sd: int, setup: Dictionary, rec: Dictionary) -> Dictionary:
	Src.cleanup(rec.m)
	return {"id": id, "in": {"seed": sd, "setup": setup, "w0": rec.w0, "ops": rec.ops}, "out": {"s0": rec.s0, "b0": rec.b0, "steps": rec.steps}}


# ------------------------------------------------------------------ rockets (A3)

func _rockets(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1395
	var items: Array = []
	for k in 24:
		var sd := 9300 + k
		seed(sd)
		var m = Src.make(S)
		m.size_i = g.randi_range(0, 2)
		m._clock = _qf(g.randf_range(0.0, 50.0))
		var setup := _court_bodies(m, g, g.randi_range(2, 10), 0.2)
		# cover props the ray can hit (and explode() shoves)
		var cov: Array = []
		var s: Dictionary = m.size_of(m.size_i)
		for j in g.randi_range(0, 4):
			var e = m.FakeProp.new()
			e.eid = 700 + j
			e._x_log = m.game._x_log
			e.mass = [45.0, 14.0, 30.0][j % 3]
			e._x_dyn = g.randf() < 0.8
			e.global_position = _q(Vector3(g.randf_range(-float(s.hx), float(s.hx)), 0.5, m.court_cz(m.size_i) + g.randf_range(-float(s.hz), float(s.hz))))
			m.covers.append(e)
			m._x_rays.append([e.global_position, 0.8, e])
			cov.append([e.eid, Cut.v3(e.global_position), e.mass, e._x_dyn])
		# sometimes a player's capsule is in the ray's way too (a wider net than the 0.5 m axis test)
		if g.randf() < 0.5:
			var pids: Array = m.game.players_by_peer.keys()
			var p = m.game.players_by_peer[pids[g.randi_range(0, pids.size() - 1)]]
			m._x_rays.append([p.global_position, 0.75, p])
			cov.append([-p.peer_id, Cut.v3(p.global_position), 0.0, false])
		setup["covers"] = cov
		setup["clock"] = m._clock
		var rec := Src.rec_new(m, g)
		var dt := 1.0 / 30.0
		for j in 80:
			var r := g.randf()
			var pids: Array = m.game.players_by_peer.keys()
			if r < 0.12:
				var pid: int = pids[g.randi_range(0, pids.size() - 1)]
				var p = m.game.players_by_peer[pid]
				# aim at someone on the other team (or anywhere)
				var tgt = m.game.players_by_peer[pids[g.randi_range(0, pids.size() - 1)]]
				var to: Vector3 = tgt.global_position - p.global_position
				p.aim = _q((to + Vector3(g.randf_range(-1, 1), g.randf_range(0, 3), g.randf_range(-1, 1))).normalized()) if to.length() > 0.5 else p.aim
				p.aim_flat = Vector3(p.aim.x, 0, p.aim.z).normalized() if Vector3(p.aim.x, 0, p.aim.z).length() > 0.05 else p.aim_flat
				Src.rec_op(rec, {"k": "fire", "pid": pid}, func(): m._fire(p, m._ensure(pid)))
			elif r < 0.17:
				var at := _q(Vector3(g.randf_range(-float(s.hx), float(s.hx)), 14.0, m.court_cz(m.size_i) + g.randf_range(-float(s.hz), float(s.hz))))
				var soft := g.randf() < 0.7
				var by: int = 0 if soft else pids[g.randi_range(0, pids.size() - 1)]
				var vel := Vector3(0, -9.0, 0) if soft else _q(Vector3(g.randf_range(-6, 6), -12.0, g.randf_range(-6, 6)))
				var gold := g.randf() < 0.3
				var team: int = -1 if soft else m.game.players_by_peer[by].team
				Src.rec_op(rec, {"k": "launch", "by": by, "pos": Cut.v3(at), "vel": Cut.v3(vel), "team": team, "gold": gold, "soft": soft}, func():
					m.launch(by, at, vel, team, gold)
					if soft:
						m.rockets[-1]["soft"] = true)
			elif r < 0.25:
				# a grab press (a catch attempt): the raw button held and grab_t stamped, or let go
				var pid: int = pids[g.randi_range(0, pids.size() - 1)]
				var hold := g.randf() < 0.7
				var gt: float = m._clock - _qf(g.randf_range(0.0, 1.5))
				Src.rec_op(rec, {"k": "set", "raw": [[pid, 2 if hold else 0]], "ps": [[pid, "grab_t", gt]]}, func():
					m._raw[pid] = {"b": 2 if hold else 0}
					m._ensure(pid)["grab_t"] = gt)
			elif r < 0.28:
				var at2 := _q(Vector3(g.randf_range(-float(s.hx), float(s.hx)), g.randf_range(0.0, 2.5), m.court_cz(m.size_i) + g.randf_range(-float(s.hz), float(s.hz))))
				var by2: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.9 else 0
				var direct: int = pids[g.randi_range(0, pids.size() - 1)] if g.randf() < 0.4 else 0
				var team2: int = m.game.players_by_peer[by2].team if by2 != 0 else -1
				var gold2 := g.randf() < 0.3
				var soft2 := g.randf() < 0.15
				Src.rec_op(rec, {"k": "explode", "by": by2, "at": Cut.v3(at2), "team": team2, "gold": gold2, "soft": soft2, "direct": direct}, func():
					var rr := {"id": 999, "pos": at2, "vel": Vector3.ZERO, "team": team2, "by": by2, "t": 0.0, "gold": gold2, "rid": RID()}
					if soft2:
						rr["soft"] = true
					m.explode(rr, at2, m.game.players_by_peer.get(direct)))
			else:
				Src.rec_op(rec, {"k": "rockets", "dt": dt}, func():
					m._clock += dt
					m._tick_rockets(dt), dt)
		items.append(_item("rockets#%d" % k, sd, setup, rec))
	w.write_case("rockets", SRC, items)


# ------------------------------------------------------------------ rounds (A4 + everything round_tick runs)

func _rounds(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1396
	var items: Array = []
	for k in 12:
		var sd := 9500 + k
		seed(sd)
		var m = Src.make(S, "critter_balance" if k == 11 else "")
		var n: int = [2, 4, 6, 8, 12, 3, 5, 10, 7, 9, 4, 2][k]
		m.size_i = m._size_for(n)
		var setup := _court_bodies(m, g, n, 0.0)
		for pid in m.game.players_by_peer:
			if pid < 940:
				m.Net.players[pid] = {"name": "Net%d" % pid, "bot": false}
		setup["net"] = m.Net.players.keys()
		m.round_n = 1 + k % 3
		m.round_left = 75.0 if k % 4 != 2 else 6.0
		m._clock = _qf(g.randf_range(0.0, 10.0))
		setup["round_n"] = m.round_n
		setup["round_left"] = m.round_left
		setup["clock"] = m._clock
		var rec := Src.rec_new(m, g)
		Src.rec_op(rec, {"k": "setup", "n": m.round_n}, func(): m.setup_round(m.round_n))
		if k % 4 == 1:
			Src.rec_op(rec, {"k": "set", "m": [["round_t", 37.5]]}, func(): m._round_t = 37.5)
		var dt := 0.1
		var steer := {}
		var last := {}
		var ended := false
		for j in 200:
			var pids: Array = m.game.players_by_peer.keys()
			if j == 150 and k in [2, 4, 8]:
				Src.rec_op(rec, {"k": "buzz"}, func():
					m.round_left = 0.0
					m.end_round(m.timeout_winners()), dt)
				for c in rec.steps[-1].calls:
					if c[0] == "end":
						ended = true
				if ended:
					break
				continue
			var rows: Array = []
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				if not steer.has(pid) or g.randf() < 0.08:
					steer[pid] = Vector2(g.randf_range(-1, 1), g.randf_range(-1, 1))
				var mv: Vector2 = steer[pid]
				# drift toward the net and away from the walls
				var to_mid := Vector2(-p.global_position.x * 0.05, (m.court_cz(m.size_i) - p.global_position.z) * 0.05)
				if p.global_position.z < m.EDGE_Z - 1.0:
					to_mid = Vector2(m.PEN.x - p.global_position.x, m.PEN.z - p.global_position.z) * 0.3
				mv = ((mv + to_mid) * 8.0).round() / 8.0
				var b := 0
				var rr := g.randf()
				if rr < 0.05:
					b |= 4
				if g.randf() < 0.05:
					b |= 2
				if g.randf() < 0.02:
					b |= 8
				if g.randf() < 0.04:
					b |= 1
				var a: Vector3 = last[pid][3] if last.has(pid) and g.randf() < 0.85 else Vector3.ZERO
				if a == Vector3.ZERO:
					var foes: Array = pids.filter(func(q): return m.game.players_by_peer[q].team != p.team)
					var foe: Vector3 = m.game.players_by_peer[foes[g.randi_range(0, foes.size() - 1)]].global_position if not foes.is_empty() else Vector3.ZERO
					a = _q((foe - p.global_position + Vector3(g.randf_range(-1, 1), g.randf_range(-1.5, 0.5), g.randf_range(-1, 1))).normalized(), 16.0)
					if a.length() < 0.1:
						a = Vector3(0, 0, -1)
				var row := [pid, Cut.v2(mv), b, Cut.v3(a), false]
				if last.has(pid) and last[pid][0] == mv and last[pid][1] == b and last[pid][2] == j - 1 and last[pid][3] == a:
					last[pid][2] = j
					continue   # the same input again: not sent (the filtered copy stays, which filters the same)
				last[pid] = [mv, b, j, a]
				rows.append(row)
			Src.set_inputs(m, rows)
			Src.rec_op(rec, {"k": "tick", "dt": dt, "in": rows}, func():
				m._clock += dt
				m.round_left -= dt
				m.round_tick(dt), dt)
			for c in rec.steps[-1].calls:
				if c[0] == "end":
					ended = true
			if ended:
				break
		items.append(_item("round#%d" % k, sd, setup, rec))
	w.write_case("rounds", SRC, items)


static func _jj(v):
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Array:
		return v.map(func(x): return _jj(x))
	if v is Dictionary:
		var d := {}
		for k in v:
			d[k] = _jj(v[k])
		return d
	return v
