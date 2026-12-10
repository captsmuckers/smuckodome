extends RefCounted
## Golden cases (area sentai_squad): the squad side of games/sentai/game.gd, groups B1-B8 of port/PHASE4.md (C#:
## port/core/Modes/Sentai/SentaiRules*.cs, tests: port/tests/Modes/Sentai/SentaiRulesBTests.cs). The builder, fakes,
## dumps and fake world are sentai_rules.gd's (area sentai_rules: groups A0-A4).
##   hero_b:     12 fights of direct calls: _punch (chains, launchers, juggles, toes), _dive / _dive_tick, _launch,
##               _connect, _team_attack, _pose (team poses), with bodies placed round the kaiju.
##   special:    12 fights: _special for every colour (MAX or not, aimed), _hero_vo, and queries (_target_of, tire,
##               _people_share, _squad_w, _sync_ok, _final_out, _hero_color).
##   hero_a:     12 fights of _hero_tick for every hero (every button), the fake world moving the bodies.
##   robot_hits: 12 fights with robots put together by hand ("robot" ops) and giants ("giant" ops): _robot_hit
##               (blocks, parries, falling apart), _arm_lands (single / double punches, misses), _act (FULL BURST).
##   robot:      12 fights of _robot_tick: pilots' inputs (legs, arms, guard, head, cannon, EMBLEM BUSTER, the
##               FINAL ATTACK presses) and autopilot slots against giants that wind up, kneel and rise.
##   squad:      12 fights of _squad_tick: the GATTAI window (sync presses, loosening, forcing), assembling, the robot,
##               SUPER GATTAI, the FINAL ATTACK sequence.
##   route:      the bots' street routing on 4 cities with some buildings down: _route (with its cache), _corners,
##               _clear_line, _seg_box, _steer, _nearest_building, _nearest_small_hero.
##   prompt:     prompt_for on the state message (_send_state) of crafted fights.
##   bots:       12 fights of bot_input calls (kaiju street / giant with fight-or-wreck, heroes on foot, pilots, the sync
##               window), _pulse, _jit.
##   matches:    6 whole matches of round_tick (fillers are bots; people press random buttons), the fake world moving
##               the bodies: every call each tick (the state message every 10th), the rules state every 60 ticks.

const A = preload("res://tools/port_export/sentai_rules.gd")
const SRC := "games/sentai/game.gd"

var a = null
var S = null


func run(w) -> void:
	a = A.new()
	if not a._build():
		return
	S = a.S
	var g := RandomNumberGenerator.new()
	g.seed = 78002
	var items: Array = []
	for sc in 12:
		items.append(_hero_b(g, sc))
	w.write_case("hero_b", SRC, items)
	items = []
	for sc in 12:
		items.append(_special(g, sc))
	w.write_case("special", SRC, items)
	items = []
	for sc in 12:
		items.append(_hero_a(g, sc))
	w.write_case("hero_a", SRC, items)
	items = []
	for sc in 12:
		items.append(_robot_hits(g, sc))
	w.write_case("robot_hits", SRC, items)
	items = []
	for sc in 12:
		items.append(_robot(g, sc))
	w.write_case("robot", SRC, items)
	items = []
	for sc in 12:
		items.append(_squad(g, sc))
	w.write_case("squad", SRC, items)
	w.write_case("route", SRC, _route(g))
	items = []
	for sc in 10:
		items.append(_prompt(g, sc))
	w.write_case("prompt", SRC, items)
	items = []
	for sc in 12:
		items.append(_bots(g, sc))
	w.write_case("bots", SRC, items)
	items = []
	for sc in 6:
		items.append(_match(g, sc))
	w.write_case("matches", SRC, items)


static func q(x: float, step := 1.0 / 64.0) -> float:
	return snappedf(x, step)


static func qv(v: Vector3, step := 1.0 / 64.0) -> Vector3:
	return Vector3(snappedf(v.x, step), snappedf(v.y, step), snappedf(v.z, step))


static func j(v):
	return A.j(v)


func _pick(g: RandomNumberGenerator, arr: Array):
	return arr[g.randi_range(0, arr.size() - 1)] if not arr.is_empty() else 0


## A fight on a city: setup_round, then every kaiju's K.pos at its body and the heroes placed round it.
func _fight(g: RandomNumberGenerator, m, s: int, opt := {}) -> Dictionary:
	var inp: Dictionary = a.scenario(g, m, s, opt)
	m.setup_round(1)
	for pid in m.K:
		var kb = m.game.players_by_peer[pid]
		m.K[pid].pos = Vector3(kb.global_position.x, 0, kb.global_position.z)
		for h in m.HR:
			if g.randf() < 0.8:
				m.game.players_by_peer[h].global_position = a.spot(g, m, kb.global_position, float(opt.get("r", 3.0)))
	inp["moved"] = []
	for pid in m.game.players_by_peer:
		inp.moved.append([pid, j(m.game.players_by_peer[pid].global_position)])
	return inp


## "giant" op: kaiju pid becomes a giant (st 2) at pos facing yaw (form 1 or 2), with hp.
func giant(m, pid: int, pos: Vector3, yaw: float, form: int, hp: float) -> Array:
	var k: Dictionary = m.K[pid]
	k.st = 2
	k.form = form
	k.pos = pos
	k.yaw = yaw
	k.hp = hp
	k.hpmax = maxf(hp, 100.0)
	return ["giant", pid, j(pos), yaw, form, hp]


## "robot" op: squad k is put together by hand (st 2) at pos facing yaw, the given pilots in their colour's slot,
## parked inside it (as _combine and _park_pilots leave it).
func robot(m, k: int, pos: Vector3, yaw: float, sup: bool) -> Array:
	var s: Dictionary = m.SQ[k]
	s.st = 2
	s.pos = pos
	s.yaw = yaw
	s.hp = m.ROBOT_HP
	s.sup = sup
	s.slots = {}
	s.pc = {}
	s.cd = {}
	for slot in m.SLOTS:
		s.slots[slot] = 0
		s.pc[slot] = 0
		s.cd[slot] = 0.0
	for qid in s.ids:
		if m.HR.has(qid) and m.game.players_by_peer.has(qid):
			s.slots[m.SLOTS[int(m.HR[qid].ci)]] = qid
			m._park(m.game.players_by_peer[qid], true)
			m.game.players_by_peer[qid].global_position = pos + Vector3.UP * m.GIANT_Y
	return ["robot", k, j(pos), yaw, sup]


# ------------------------------------------------------------------ B2 heroes (punch / dive / launch / connect / pose)

func _hero_b(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var inp := _fight(g, m, 85000 + sc, {"nk": 1 if sc % 4 else 2, "nh": g.randi_range(2, 7), "r": 2.5})
	var steps: Array = [a.step(m, ["setup", 1])]
	m.phase = "play"
	for t in 80:
		m._now = q(m._now + g.randf_range(0.0, 0.5))
		var now0: float = m._now
		var roll := g.randf()
		var heroes: Array = m.HR.keys()
		var ks: Array = m.K.keys()
		var op: Array
		if heroes.is_empty():
			break
		var pid: int = _pick(g, heroes)
		var p = m.game.players_by_peer.get(pid)
		if p == null:
			continue
		var h: Dictionary = m.HR[pid]
		if roll < 0.12:
			var kp: int = _pick(g, ks)
			var f: String = _pick(g, ["st", "air", "jn", "launch_cd", "form"])
			var v
			match f:
				"st":
					v = _pick(g, [0, 0, 0, 2, 3])
				"air":
					v = q(g.randf_range(0.0, 1.4))
				"jn":
					v = g.randi_range(0, 5)
				"launch_cd":
					v = q(g.randf_range(0.0, 4.0)) if g.randf() < 0.5 else 0.0
				"form":
					v = g.randi_range(1, 2)
			op = a.setf(m, "k", kp, f, v)
		elif roll < 0.2:
			var f: String = _pick(g, ["chain", "chain_t", "combo_t", "sp_t", "hit_t"])
			var v = g.randi_range(0, 3) if f == "chain" else q(m._now - g.randf_range(0.0, 2.0))
			op = a.setf(m, "h", pid, f, v)
		elif roll < 0.32:
			# bodies round a kaiju: some up in the air (juggles), aims toward it or anywhere
			var kp: int = _pick(g, ks)
			var kb = m.game.players_by_peer[kp]
			var pl: Array = []
			for qid in m.game.players_by_peer:
				var b = m.game.players_by_peer[qid]
				if g.randf() < 0.5:
					continue
				var pos: Vector3 = a.spot(g, m, kb.global_position, 3.0) if qid != kp else b.global_position
				if g.randf() < 0.3:
					pos.y = q(g.randf_range(1.0, 5.0))
				var to: Vector3 = kb.global_position - pos
				var aim := Vector3(to.x, 0, to.z).normalized() if g.randf() < 0.7 and Vector2(to.x, to.z).length() > 0.1 else Vector3(cos(g.randf() * 6.0), 0, sin(g.randf() * 6.0))
				aim = qv(aim, 1.0 / 256.0)
				var air := q(g.randf_range(0.0, 1.0)) if pos.y > 1.0 else 0.0
				b.global_position = pos
				b.aim_flat = aim
				b._air_t = air
				b.linear_velocity = qv(Vector3(g.randf_range(-3, 3), g.randf_range(-3, 3), g.randf_range(-3, 3)))
				pl.append([qid, j(pos), j(aim), air, j(b.linear_velocity)])
			op = ["place", pl]
		elif roll < 0.6:
			op = ["punch", pid]
			m._punch(pid, h, p)
		elif roll < 0.68:
			op = ["dive", pid]
			m._dive(pid, h, p)
		elif roll < 0.78:
			var dt := q(g.randf_range(0.01, 0.2))
			op = ["dive_tick", pid, dt]
			m._dive_tick(pid, h, p, dt)
		elif roll < 0.83:
			var kp: int = _pick(g, ks)
			var f := qv(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)))
			var by: int = _pick(g, [pid, 0, kp])
			op = ["launch", kp, j(f), by]
			op.append(m._launch(kp, f, by))
		elif roll < 0.9:
			var kp: int = _pick(g, ks)
			var spc := g.randf() < 0.4
			op = ["connect", pid, kp, spc]
			m._connect(pid, kp, spc)
		elif roll < 0.93:
			var kp: int = _pick(g, ks)
			var k := g.randi_range(0, m.SQ.size() - 1)
			op = ["team", k, kp, pid]
			m._team_attack(k, kp, pid)
		else:
			op = ["pose", pid]
			m._pose(pid)
		var st: Dictionary = a.step(m, op)
		st["now"] = now0
		steps.append(st)
	return {"id": "hero_b#%d seed=%d" % [sc, inp.seed], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ B3 specials and squad helpers

func _special(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var inp := _fight(g, m, 86000 + sc, {"nk": 1 if sc % 3 else 2, "nh": g.randi_range(2, 8), "r": 6.0,
		"people": g.randi_range(0, 3), "host_bot": sc % 4 == 0})
	var steps: Array = [a.step(m, ["setup", 1])]
	m.phase = "play"
	for t in 60:
		m._now = q(m._now + g.randf_range(0.0, 0.5))
		var now0: float = m._now
		var roll := g.randf()
		var heroes: Array = m.HR.keys()
		var ks: Array = m.K.keys()
		var op: Array
		var pid: int = _pick(g, heroes)
		if roll < 0.15:
			var kp: int = _pick(g, ks)
			var f: String = _pick(g, ["st", "form", "pos", "pt", "air"])
			var v
			match f:
				"st":
					v = _pick(g, [0, 0, 2, 2, 3, 4, 5])
				"form":
					v = g.randi_range(0, 2)
				"pos":
					var at: Vector3 = a.spot(g, m)
					v = [at.x, 0.0, at.z]
				"pt":
					v = q(g.randf_range(0.0, 120.0))
				"air":
					v = q(g.randf_range(0.0, 1.0))
			op = a.setf(m, "k", kp, f, v)
		elif roll < 0.25 and pid != 0:
			var f: String = _pick(g, ["ci", "sp_max"])
			op = a.setf(m, "h", pid, f, g.randi_range(0, 5) if f == "ci" else g.randf() < 0.5)
		elif roll < 0.32:
			var k := g.randi_range(0, m.SQ.size() - 1)
			if g.randf() < 0.5:
				var at: Vector3 = a.spot(g, m)
				op = a.setf(m, "s", k, "pos", [at.x, 0.0, at.z])
			else:
				var d := {}
				for qid in m.SQ[k].ids:
					if g.randf() < 0.8:
						d[qid] = q(m._now - g.randf_range(0.0, 2.5))
				m.SQ[k].press = d
				op = ["set", "s", k, "press", j(d)]
		elif roll < 0.6 and pid != 0:
			var p = m.game.players_by_peer.get(pid)
			if p == null:
				continue
			var kp: int = _pick(g, ks)
			var kb = m.game.players_by_peer.get(kp)
			if kb == null:
				continue
			var pos: Vector3 = a.spot(g, m, kb.global_position, 9.0)
			p.global_position = pos
			var to: Vector3 = kb.global_position - pos
			var aim := Vector3(to.x, 0, to.z).normalized() if g.randf() < 0.7 else Vector3(cos(g.randf() * 6.0), 0, sin(g.randf() * 6.0))
			p.aim_flat = qv(aim, 1.0 / 256.0)
			var ia = null
			if g.randf() < 0.7:
				ia = qv(Vector3(to.x, g.randf_range(-1, 1), to.z).normalized(), 1.0 / 256.0) if g.randf() < 0.7 else Vector3.ZERO
				m.game.inputs[pid] = {"a": ia}
			else:
				m.game.inputs[pid] = {}
			m.HR[pid].sp = 1.0
			op = ["special", pid, j(pos), j(p.aim_flat), j(ia)]
			m._special(pid)
		elif roll < 0.7 and pid != 0:
			var line: String = _pick(g, ["call", "sp", "kiai", "yatta", "nani"])
			var dl := q(g.randf_range(0.0, 1.0)) if g.randf() < 0.5 else 0.0
			op = ["vo", pid, line, dl]
			m._hero_vo(pid, line, dl)
		elif roll < 0.75:
			var qid: int = a._rand_pid(g, m)
			op = ["gone", qid]
			m.game.players_by_peer.erase(qid)
		else:
			var tg: Array = []
			var sw: Array = []
			var ps: Array = []
			var so: Array = []
			for k in m.SQ.size():
				tg.append(m._target_of(k))
				sw.append(m._squad_w(k))
				ps.append(m._people_share(k))
				var ids: Array = m._present(m.SQ[k].ids)
				so.append([m._sync_ok(m.SQ[k], ids, 1.0), m._sync_ok(m.SQ[k], ids, 2.0), m._sync_ok(m.SQ[k], [], 1.0)])
			var ti: Array = []
			for kp in m.K:
				ti.append(m.tire(m.K[kp]))
			var col: Array = []
			for qid in m.game.players_by_peer.keys() + [777]:
				col.append(j(m._hero_color(qid)))
			op = ["query"]
			steps.append({"now": now0, "op": op, "calls": a.drain(m), "out": {"target": tg, "squad_w": sw, "share": ps,
				"sync": so, "tire": ti, "final_out": m._final_out(), "color": col, "sw_out": [m._squad_w(-1), m._people_share(9)]}})
			continue
		var st: Dictionary = a.step(m, op)
		st["now"] = now0
		steps.append(st)
	return {"id": "special#%d seed=%d" % [sc, inp.seed], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ B1 heroes on foot (the tick)

func _hero_a(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var inp := _fight(g, m, 87000 + sc, {"nk": 1 if sc % 3 else 2, "nh": g.randi_range(2, 6), "r": 3.0})
	var steps: Array = [a.step(m, ["setup", 1])]
	m.phase = "play"
	var prev := {}
	for t in 200:
		var roll := g.randf()
		var op: Array
		var heroes: Array = m.HR.keys()
		if roll < 0.06:
			var kp: int = a._rand_k_pid(g, m)
			var f: String = _pick(g, ["st", "air", "wind", "form"])
			var v
			match f:
				"st":
					v = _pick(g, [0, 0, 0, 2])
				"air":
					v = q(g.randf_range(0.0, 1.4))
				"wind":
					v = _pick(g, [0, 5, 1])
				"form":
					v = g.randi_range(1, 2)
			op = a.setf(m, "k", kp, f, v)
		elif roll < 0.1:
			var k := g.randi_range(0, m.SQ.size() - 1)
			op = a.setf(m, "s", k, "open", _pick(g, [0, 0, 1]))
		elif roll < 0.13 and not heroes.is_empty():
			var pid: int = _pick(g, heroes)
			var f: String = _pick(g, ["sp", "hold", "ko_t", "flung"])
			var v
			match f:
				"sp":
					v = q(g.randf_range(0.0, 3.0))
				"hold":
					v = q(g.randf_range(0.0, 1.8))
				"ko_t":
					v = q(g.randf_range(0.0, 0.5))
				"flung":
					v = true
			op = a.setf(m, "h", pid, f, v)
		elif roll < 0.15 and not heroes.is_empty():
			var pid: int = _pick(g, heroes)
			var pos: Vector3 = m.game.players_by_peer[pid].global_position
			op = a.setf(m, "b", pid, "global_position", [pos.x, q(g.randf_range(1.5, 4.0)), pos.z])
			a.setf(m, "b", pid, "_air_t", 0.25)
			op = ["multi", [op, ["set", "b", pid, "_air_t", 0.25]]]
		else:
			var dt := 1.0 / 30.0 if g.randf() < 0.8 else q(g.randf_range(0.05, 0.2))
			var wd: Array = a.world(g, m, dt)
			var ins: Array = []
			var prs := {}
			for pid in m.game.players_by_peer:
				if not m.HR.has(pid):
					continue
				var e: Array = a.rand_input(g, m, pid, [1, 2, 4, 8, 256])
				# hold {slap} for a while sometimes (heavies)
				if int(prev.get(pid, 0)) & 4 and g.randf() < 0.85:
					e[3] = int(e[3]) | 4
					m.game.inputs[pid]["b"] = e[3]
				ins.append(e)
				prs[pid] = int(e[3]) & ~int(prev.get(pid, 0))
				prev[pid] = int(e[3])
			m._now += dt
			op = ["tick", dt, wd, ins]
			for pid in m.HR.keys():
				m._hero_tick(pid, dt, int(prs.get(pid, 0)))
			if t % 8 != 0:
				steps.append({"op": op, "calls": a.drain(m)})
				continue
		steps.append(a.step(m, op))
	return {"id": "hero_a#%d seed=%d" % [sc, inp.seed], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ B6 robot hits

func _robot_setup(g: RandomNumberGenerator, m, s: int, steps: Array) -> Dictionary:
	var nk := 1 if g.randf() < 0.7 else 2
	var inp := _fight(g, m, s, {"nk": nk, "nh": g.randi_range(2, 10) if nk == 2 else g.randi_range(1, 6), "r": 5.0})
	steps.append(a.step(m, ["setup", 1]))
	m.phase = "play"
	for kp in m.K:
		var at: Vector3 = a.spot(g, m)
		steps.append(a.step(m, giant(m, kp, Vector3(at.x, 0, at.z), q(g.randf_range(-PI, PI)), g.randi_range(1, 2), q(g.randf_range(200.0, 1500.0)))))
	for k in m.SQ.size():
		if m.SQ[k].ids.is_empty():
			continue
		var kp: int = m.K.keys()[mini(k, m.K.size() - 1)]
		var near: Vector3 = m.K[kp].pos
		var at: Vector3 = a.spot(g, m, near, 12.0)
		var to: Vector3 = near - at
		steps.append(a.step(m, robot(m, k, Vector3(at.x, 0, at.z), q(atan2(-to.x, -to.z) + g.randf_range(-0.6, 0.6)), g.randf() < 0.3)))
	return inp


func _robot_hits(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var steps: Array = []
	var inp := _robot_setup(g, m, 88000 + sc, steps)
	for t in 70:
		m._now = q(m._now + g.randf_range(0.0, 0.5))
		var now0: float = m._now
		var roll := g.randf()
		var op: Array
		var k := g.randi_range(0, m.SQ.size() - 1)
		var s: Dictionary = m.SQ[k]
		var tp: int = a._rand_k_pid(g, m)
		if roll < 0.15:
			var slot: String = _pick(g, ["arm_l", "arm_r"])
			var on := g.randf() < 0.6
			var bt := q(m._now - g.randf_range(0.0, 0.8))
			s.block[slot] = on
			s.blk_t[slot] = bt
			op = ["guard", k, slot, on, bt]
		elif roll < 0.22:
			var f: String = _pick(g, ["st", "sup_t", "hp", "yaw"])
			var v
			match f:
				"st":
					v = _pick(g, [2, 2, 2, 0, 1])
				"sup_t":
					v = 0.0 if g.randf() < 0.7 else q(g.randf_range(0.0, 2.0))
				"hp":
					v = q(g.randf_range(1.0, 220.0))
				"yaw":
					v = q(g.randf_range(-PI, PI))
			op = a.setf(m, "s", k, f, v)
		elif roll < 0.5:
			var dmg := q(g.randf_range(0.5, 40.0))
			var to: Vector3 = (s.pos as Vector3) - m.K[tp].pos if g.randf() < 0.8 else Vector3.ZERO
			var fd := qv(Vector3(to.x, 0, to.z).normalized(), 1.0 / 256.0)
			var by: int = _pick(g, [tp, 0, a._rand_pid(g, m)])
			var fx := g.randf() < 0.85
			op = ["rhit", k, dmg, j(fd), by, fx]
			m._robot_hit(k, dmg, fd, by, fx)
		elif roll < 0.75:
			var slot: String = _pick(g, ["arm_l", "arm_r"])
			var qid: int = m._pilot_of(s, slot) if g.randf() < 0.7 else 0
			var inf := g.randf() < 0.7
			var face := float(s.yaw) + float(s.yoff)
			var fwd := Vector3(-sin(face), 0, -cos(face))
			var chest: Vector3 = (m.K[tp].pos as Vector3) + Vector3.UP * 6.0
			var tpp: int = tp if g.randf() < 0.9 else 0
			if g.randf() < 0.3:
				s.last_arm["arm_l" if slot == "arm_r" else "arm_r"] = q(m._now - g.randf_range(0.0, 0.6))
			op = ["arm", k, slot, qid, tpp, inf, j(s.pos), j(fwd), j(chest), j(s.last_arm)]
			m._arm_lands(k, slot, qid, tpp, inf, s.pos, fwd, chest)
		elif roll < 0.92:
			var slot: String = _pick(g, m.SLOTS)
			var tpp: int = tp if g.randf() < 0.9 else 0
			if g.randf() < 0.4:
				for sl in m.SLOTS:
					if g.randf() < 0.6:
						s.act[sl] = q(m._now - g.randf_range(0.0, 1.5))
			if g.randf() < 0.2:
				s.burst_t = q(m._now - g.randf_range(0.0, 10.0))
			op = ["act", k, slot, tpp, j(s.act), float(s.burst_t)]
			m._act(k, slot, tpp)
		else:
			op = a.setf(m, "k", tp, "st", _pick(g, [2, 2, 3, 0, 4]))
		var st: Dictionary = a.step(m, op)
		st["now"] = now0
		steps.append(st)
	return {"id": "robot_hits#%d seed=%d" % [sc, inp.seed], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ B5 robot tick

func _robot(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var steps: Array = []
	var inp := _robot_setup(g, m, 89000 + sc, steps)
	var prev := {}
	var walk := {}
	for t in 240:
		var roll := g.randf()
		var op: Array
		var tp: int = a._rand_k_pid(g, m)
		if roll < 0.05:
			var f: String = _pick(g, ["st", "wind", "form", "pos", "hp"])
			var v
			match f:
				"st":
					v = _pick(g, [2, 2, 3, 3, 0])
				"wind":
					v = _pick(g, [0, 1, 3, 2])
				"form":
					v = g.randi_range(1, 2)
				"pos":
					var at: Vector3 = a.spot(g, m)
					v = [at.x, 0.0, at.z]
				"hp":
					v = q(g.randf_range(10.0, 900.0))
			op = a.setf(m, "k", tp, f, v)
			if f == "wind" and v != 0:
				a.setf(m, "k", tp, "wind_t", 0.5)
				op = ["multi", [op, ["set", "k", tp, "wind_t", 0.5]]]
		elif roll < 0.09:
			var k := g.randi_range(0, m.SQ.size() - 1)
			var f: String = _pick(g, ["gauge", "sup", "stag", "st", "hp"])
			var v
			match f:
				"gauge":
					v = 1.0
				"sup":
					v = g.randf() < 0.6
				"stag":
					v = q(g.randf_range(0.0, 1.0))
				"st":
					v = _pick(g, [2, 2, 2, 0])
				"hp":
					v = q(g.randf_range(1.0, 220.0))
			op = a.setf(m, "s", k, f, v)
		else:
			var dt := 1.0 / 30.0 if g.randf() < 0.85 else q(g.randf_range(0.05, 0.25))
			var ins: Array = []
			var prs := {}
			for k in m.SQ.size():
				var s: Dictionary = m.SQ[k]
				for slot in s.slots:
					var qid := int(s.slots[slot])
					if qid == 0 or not m.game.players_by_peer.has(qid):
						continue
					var e: Array = a.rand_input(g, m, qid, [2, 4, 8])
					# the legs mostly agree (walk together), now and then pull apart (trip)
					if slot.begins_with("leg"):
						if not walk.has(k) or g.randf() < 0.05:
							walk[k] = Vector2(q(g.randf_range(-1, 1), 1.0 / 32.0), q(g.randf_range(-1, 1), 1.0 / 32.0))
						var wv: Vector2 = walk[k]
						if slot == "leg_r" and g.randf() < 0.2:
							wv = -wv
						e[1] = j(wv)
						m.game.inputs[qid]["m"] = wv
						m.game.inputs[qid]["r"] = wv
					ins.append(e)
					prs[qid] = int(e[3]) & ~int(prev.get(qid, 0))
					prev[qid] = int(e[3])
			m._now += dt
			op = ["tick", dt, ins]
			for k in m.SQ.size():
				if int(m.SQ[k].st) == 2:
					m._robot_tick(k, dt, prs)
			if t % 8 != 0:
				steps.append({"op": op, "calls": a.drain(m)})
				continue
		steps.append(a.step(m, op))
	return {"id": "robot#%d seed=%d" % [sc, inp.seed], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ B4 squad tick

func _squad(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var nk := 1 if sc % 3 else 2
	var inp := _fight(g, m, 90000 + sc, {"nk": nk, "nh": g.randi_range(2, 10) if nk == 2 else g.randi_range(1, 6), "r": 8.0})
	var steps: Array = [a.step(m, ["setup", 1])]
	m.phase = "play"
	var prev := {}
	for t in 300:
		var roll := g.randf()
		var op: Array
		var tp: int = a._rand_k_pid(g, m)
		if t == 5 or roll < 0.015:
			var at: Vector3 = a.spot(g, m)
			op = giant(m, tp, Vector3(at.x, 0, at.z), q(g.randf_range(-PI, PI)), g.randi_range(1, 2), q(g.randf_range(100.0, 900.0)))
		elif roll < 0.04:
			var f: String = _pick(g, ["st", "form"])
			var v = _pick(g, [2, 3, 5, 4, 0]) if f == "st" else g.randi_range(1, 2)
			op = a.setf(m, "k", tp, f, v)
		elif roll < 0.06:
			var k := g.randi_range(0, m.SQ.size() - 1)
			var f: String = _pick(g, ["hp", "ccd", "open_t", "sup"])
			var v
			match f:
				"hp":
					v = q(g.randf_range(1.0, 30.0))
				"ccd":
					v = 0.0
				"open_t":
					v = q(g.randf_range(10.0, 21.0))
				"sup":
					v = g.randf() < 0.5
			op = a.setf(m, "s", k, f, v)
		elif roll < 0.12:
			# heroes press {use} in the GATTAI window (what _hero_acts does with s.press)
			var k := g.randi_range(0, m.SQ.size() - 1)
			var s: Dictionary = m.SQ[k]
			var pr: Array = []
			if int(s.open) == 1:
				for qid in s.ids:
					if g.randf() < 0.6:
						s.press[qid] = m._now
						pr.append(qid)
			op = ["press", k, pr]
		else:
			var dt := 1.0 / 30.0 if g.randf() < 0.85 else q(g.randf_range(0.05, 0.25))
			var ins: Array = []
			var prs := {}
			for k in m.SQ.size():
				var s: Dictionary = m.SQ[k]
				for qid in s.ids:
					if not m.game.players_by_peer.has(qid) or g.randf() < 0.5:
						continue
					var e: Array = a.rand_input(g, m, qid, [2, 4, 8])
					ins.append(e)
					prs[qid] = int(e[3]) & ~int(prev.get(qid, 0))
					prev[qid] = int(e[3])
			m._now += dt
			op = ["tick", dt, ins]
			for k in m.SQ.size():
				m._squad_tick(k, dt, prs)
			if t % 8 != 0:
				steps.append({"op": op, "calls": a.drain(m)})
				continue
		steps.append(a.step(m, op))
	return {"id": "squad#%d seed=%d" % [sc, inp.seed], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ B8 routing

func _route(g: RandomNumberGenerator) -> Array:
	var items: Array = []
	for lseed in [0, 11, 523, 90210]:
		var m = S.new()
		a.city(m, a.layout(lseed))
		var down: Array = []
		for i in m.city.size():
			if g.randf() < 0.15:
				m.city[i].up = false
				down.append(i)
		var qs: Array = []
		for k in 250:
			var from: Vector3 = a.spot(g, m)
			var goal: Vector3 = a.spot(g, m, from, 20.0) if g.randf() < 0.7 else a.spot(g, m)
			var pid := 940 + g.randi_range(0, 3)
			m._now = q(m._now + (g.randf_range(0.0, 0.6) if g.randf() < 0.7 else 0.0))
			if g.randf() < 0.3 and m._routes.has(pid):
				from = qv((m._routes[pid][1] as Vector3) + Vector3(g.randf_range(-2, 2), 0, g.randf_range(-2, 2)))
			var mv := Vector2(q(g.randf_range(-1, 1), 1.0 / 32.0), q(g.randf_range(-1, 1), 1.0 / 32.0))
			var sa := Vector2(q(g.randf_range(-6, 6)), q(g.randf_range(-6, 6)))
			var sb := Vector2(q(g.randf_range(-6, 6)), q(g.randf_range(-6, 6)))
			if g.randf() < 0.1:
				sb.x = sa.x
			var sh := Vector2(q(g.randf_range(0.2, 4)), q(g.randf_range(0.2, 4)))
			var corners: Array = []
			for c in m._corners(from):
				corners.append(j(c))
			qs.append({"in": [pid, m._now, j(from), j(goal), j(mv), j(sa), j(sb), j(sh)],
				"out": [j(m._route(pid, from, goal)), m._clear_line(from, goal), corners, j(m._steer(from, mv)),
					m._nearest_building(from), m._seg_box(sa, sb, sh), j(m._routes.get(pid, []))]})
		items.append({"id": "route lseed=%d" % lseed, "in": {"lseed": lseed, "down": down}, "out": {"qs": qs}})
	return items


# ------------------------------------------------------------------ B8 prompts

func _prompt(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var steps: Array = []
	var inp := _robot_setup(g, m, 91000 + sc, steps)
	for t in 40:
		var op: Array
		var roll := g.randf()
		if roll < 0.4:
			var kp: int = a._rand_k_pid(g, m)
			op = a.setf(m, "k", kp, _pick(g, ["st", "form"]), _pick(g, [0, 2, 2, 1, 3]))
		elif roll < 0.75:
			var k := g.randi_range(0, m.SQ.size() - 1)
			var f: String = _pick(g, ["st", "open", "gauge"])
			var v
			match f:
				"st":
					v = _pick(g, [0, 1, 2, 3])
				"open":
					v = _pick(g, [0, 1, 2])
				"gauge":
					v = _pick(g, [0.0, 0.5, 1.0])
			op = a.setf(m, "s", k, f, v)
		else:
			var heroes: Array = m.HR.keys()
			if heroes.is_empty():
				continue
			op = a.setf(m, "h", _pick(g, heroes), "sp", _pick(g, [0.0, 1.0]))
		m._send_state()
		a.drain(m)
		m._cl = m._x_last_st
		var out: Array = []
		for pid in m.game.players_by_peer.keys() + [4321]:
			var p = m.FakeP.new()
			p.peer_id = pid
			out.append([pid, m.prompt_for(p)])
		steps.append({"op": op, "out": out})
	return {"id": "prompt#%d seed=%d" % [sc, inp.seed], "in": inp, "out": {"steps": steps}}


# ------------------------------------------------------------------ B7 bots

func _brain(m) -> Array:
	var out: Array = []
	for pid in m.K:
		out.append([pid, str(m.K[pid].get("bmode", "")), float(m.K[pid].get("bmode_t", -99.0))])
	var rs: Array = []
	for pid in m._routes:
		rs.append([pid, float(m._routes[pid][0]), j(m._routes[pid][1])])
	return [out, rs]


static func frame(d) -> Variant:
	if d == null or (d as Dictionary).is_empty():
		return null
	return [j(d.get("m", Vector2.ZERO)), j(d.get("r", Vector2.ZERO)), j(d.get("a")) if d.has("a") else null, int(d.get("b", 0))]


func _bots(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var steps: Array = []
	var inp := _fight(g, m, 92000 + sc, {"nk": 1 if sc % 3 else 2, "nh": g.randi_range(2, 8), "r": 6.0})
	steps.append(a.step(m, ["setup", 1]))
	m.phase = "play"
	for t in 160:
		var roll := g.randf()
		var op: Array
		m._now = q(m._now + g.randf_range(0.0, 0.3))
		var now0: float = m._now
		var tp: int = a._rand_k_pid(g, m)
		if roll < 0.04:
			var at: Vector3 = a.spot(g, m)
			op = giant(m, tp, Vector3(at.x, 0, at.z), q(g.randf_range(-PI, PI)), g.randi_range(1, 2), q(g.randf_range(100.0, 1500.0)))
		elif roll < 0.07:
			var k := g.randi_range(0, m.SQ.size() - 1)
			if m.SQ[k].ids.is_empty():
				continue
			var near: Vector3 = m.K[tp].pos
			var at: Vector3 = a.spot(g, m, near, 20.0)
			op = robot(m, k, Vector3(at.x, 0, at.z), q(g.randf_range(-PI, PI)), g.randf() < 0.3)
		elif roll < 0.12:
			var f: String = _pick(g, ["st", "wind", "wind_t", "hp", "sl", "sw", "air"])
			var v
			match f:
				"st":
					v = _pick(g, [0, 2, 3, 1])
				"wind":
					v = _pick(g, [0, 1, 3, 5])
				"wind_t":
					v = q(g.randf_range(0.0, 1.0))
				"hp":
					v = q(g.randf_range(10.0, 1500.0))
				"sl", "sw":
					v = g.randi_range(0, 9)
				"air":
					v = q(g.randf_range(0.0, 1.0))
			op = a.setf(m, "k", tp, f, v)
		elif roll < 0.16:
			var k := g.randi_range(0, m.SQ.size() - 1)
			var f: String = _pick(g, ["open", "gauge", "bust_t", "hp", "st"])
			var v
			match f:
				"open":
					v = _pick(g, [0, 1])
				"gauge":
					v = _pick(g, [0.5, 1.0])
				"bust_t":
					v = _pick(g, [-1.0, 0.5])
				"hp":
					v = q(g.randf_range(10.0, 220.0))
				"st":
					v = _pick(g, [0, 2])
			op = a.setf(m, "s", k, f, v)
		elif roll < 0.2 and not m.HR.is_empty():
			var pid: int = _pick(g, m.HR.keys())
			var f: String = _pick(g, ["sp", "pose_cd", "combo_t", "ko_t", "roll_cd"])
			var v = q(m._now - g.randf_range(0.0, 2.0)) if f == "combo_t" else q(g.randf_range(0.0, 1.0)) if g.randf() < 0.6 else 0.0
			op = a.setf(m, "h", pid, f, v)
		elif roll < 0.3:
			var pl: Array = []
			for qid in m.game.players_by_peer:
				var b = m.game.players_by_peer[qid]
				if b.freeze or g.randf() < 0.5:
					continue
				var kp: int = tp
				var pos: Vector3 = a.spot(g, m, m.game.players_by_peer[kp].global_position, 8.0) if qid != kp else a.spot(g, m)
				b.global_position = pos
				b.knocked = 0.0 if g.randf() < 0.85 else 0.5
				pl.append([qid, j(pos), b.knocked])
			op = ["place", pl]
		else:
			var pids: Array = m.game.players_by_peer.keys()
			var pid: int = _pick(g, pids)
			if g.randf() < 0.05:
				m.phase = "post"
			var d: Dictionary = m.bot_input(pid, q(g.randf_range(0, 100)))
			op = ["bot", pid, m.phase]
			m.phase = "play"
			steps.append({"now": now0, "op": op, "frame": frame(d), "brain": _brain(m), "calls": a.drain(m)})
			continue
		var st: Dictionary = a.step(m, op)
		st["now"] = now0
		steps.append(st)
	var pj: Array = []
	for k in 200:
		var pid := g.randi_range(1, 2000)
		var n := g.randi_range(-5, 400)
		var tt := q(g.randf_range(0.0, 300.0))
		var per := q(g.randf_range(0.2, 3.0))
		var off := q(g.randf_range(0.0, 2.0))
		pj.append([pid, n, tt, per, off, m._jit(pid, n, 1.25), m._pulse(tt, per, off), absi(hash(Vector2i(pid, n)))])
	return {"id": "bots#%d seed=%d" % [sc, inp.seed], "in": inp, "out": {"steps": steps, "pj": pj}}


# ------------------------------------------------------------------ whole matches

func _match(g: RandomNumberGenerator, sc: int) -> Dictionary:
	var m = S.new()
	var nk := 1 if sc % 4 else 2
	var nh := g.randi_range(3, 5) if nk == 1 else g.randi_range(6, 10)
	var inp: Dictionary = a.scenario(g, m, 93000 + sc, {"nk": nk, "nh": nh, "people": g.randi_range(0, 2), "bots": 0,
		"host_bot": false})
	m.setup_round(1)
	m.phase = "play"
	var steps: Array = []
	var pre: Array = []
	# speed it up: the kaiju is about to grow, the squad hits harder (the labs' --sentai-dmg)
	for kp in m.K:
		pre.append(a.setf(m, "k", kp, "grow", q(g.randf_range(0.7, 0.95))))
	pre.append(a.setf(m, "g", 0, "_lab_dmg", q(g.randf_range(2.0, 5.0))))
	inp["pre"] = pre
	steps.append(a.step(m, ["setup", 1]))
	var dt := 1.0 / 20.0
	var people: Array = []
	for pid in m.Net.players:
		people.append(pid)
	for t in 2400:
		var wd: Array = a.world(g, m, dt)
		var ins: Array = []
		for pid in people:
			if m.game.players_by_peer.has(pid) and g.randf() < 0.3:
				ins.append(a.rand_input(g, m, pid, [1, 2, 4, 8, 256]))
		m.round_tick(dt)
		var calls: Array = a.drain(m)
		if t % 10 != 0:
			calls = calls.filter(func(c): return not (c[0] == "all" and c[1] == "_c_st"))
		var st := {"op": ["tick", dt, wd, ins], "calls": calls}
		if t % 60 == 0 or m.phase != "play":
			st["state"] = a.state(m)
		steps.append(st)
		if m.phase != "play":
			break
	return {"id": "match#%d seed=%d k=%d h=%d" % [sc, inp.seed, nk, nh], "in": inp, "out": {"steps": steps}}
