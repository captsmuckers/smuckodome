extends RefCounted
## Golden cases: games/big_rick/game.gd groups B1-B7 (PHASE4 P4-BR-06): Rick's brain, every attack, snacks, kegs,
## the finale, the aim maths and the bots. C#: port/core/Modes/BigRick/RickRules.*.cs + RickAim.cs; tests:
## port/tests/Modes/BigRick/BrRulesBTests.cs. Every function is the real one (tools/port_export/_big_rick_base.gd:
## the fake rick reads the pose table; bodies and props are moved by this script between ticks, a crude stand-in
## for the physics, and those moves are ops the C# test replays). The global generator is seeded with seed(s)
## per session (game.gd:496 --br-seed maps to the same seed()).
##   ai:       (B1) Rick's brain with attacks off: facing, walking (course 2+), hiccups, laughs, the attack pick and
##             the swat / burp tells (stopped before the hit), between courses (_tick_idle: snoring, the party).
##   attacks:  (B2) APPETIZERS / MAIN COURSE fights: swat (grill cover), burp (food burped back), stomp, the grab's
##             tell and its miss, laughs, DOWN from stomps; food being thrown meanwhile.
##   m4:       (B3) DESSERT fights: belly flop, double stomp (crews of 7+), the cannonball run, jump, splash and wave.
##   snacks:   (B4) grabs (attack and direct), wriggling, rescues by face hits and mouth hits, swallow, chew, spit,
##             landing DOWN, friends thrown into the mouth (fed a friend).
##   kegs:     (B5) PUMP buttons held / clicked, hoses taken / dropped / tethered, spraying (mouth, face, people),
##             WOBBLE, tipping over, face slaps, the keg chug (walk, chug, stopped).
##   finale:   (B6) the cake finale (walk, burps, carriers, a bad cake, the lap, Cake Boss); _in_decal, _human_aims,
##             the no-camera throw_velocity.
##   bots:     (B7) whole matches (round_tick + setup_round between courses) with every player a bot (bot_input each
##             tick: dodging, the wave, the cake crew, revives, keg jobs, pumping, feeding with _bot_throw).

const Base = preload("res://tools/port_export/_big_rick_base.gd")
const SRC := "games/big_rick/game.gd"

var B: Base = null
var _ops: Array = []
var _steps: Array = []


func run(w) -> void:
	B = Base.new()
	if not B.build("big_rick_boss"):
		return
	_ai(w)
	_attacks(w)
	_m4(w)
	_snacks(w)
	_kegs(w)
	_finale(w)
	_bots(w)


# ------------------------------------------------------------------ helpers

func _begin() -> void:
	_ops = []
	_steps = []


func _do(m, op: Array) -> void:
	_ops.append(op)
	B.apply(m, op)


func _mark(m, keys: Array) -> void:
	_ops.append(["|", keys])
	_steps.append(B.dump(m, keys))


func _item(name: String, s: int, roster: Array) -> Dictionary:
	return {"id": name, "in": {"seed": s, "roster": roster, "ops": _ops}, "out": {"steps": _steps}}


func _crew(m, g: RandomNumberGenerator, n: int, base: int, near := Vector3(0, 0, 4), spread := 9.0) -> Array:
	var roster: Array = []
	for k in n:
		var pid := base + k
		var pos := B.q(near + Vector3(g.randf_range(-spread, spread), 0, g.randf_range(-spread * 0.6, spread * 0.6)))
		pos.y = 1.0
		pos.x = clampf(pos.x, -20, 20)
		pos.z = clampf(pos.z, -10, 15)
		B.add_player(m, pid, "P%d" % pid, pos)
		roster.append([pid, "P%d" % pid, B.vv(pos)])
	return roster


static func _grab_of(m, p) -> int:
	var t = p.grab_target
	if t == null:
		return 0
	if t is Object and t.get("eid") != null and m.game.entities.has(t.eid):
		return t.eid
	return -1 if not (t is Object and t.has_meta("food")) else 0


## A crude stand-in for the physics: walk toward a goal (unless knocked), carry the velocity the rules gave, fall to
## the lawn, damp. Frozen bodies (in his hand or mouth) are the rules'.
func _phys(m, g: RandomNumberGenerator, dt: float, goals: Dictionary, speed := 3.0) -> void:
	for pid in m.game.players_by_peer.keys():
		var p = m.game.players_by_peer[pid]
		if p.freeze:
			continue
		var vel: Vector3 = p.linear_velocity
		var pos: Vector3 = p.global_position
		if p.knocked <= 0.0 and goals.has(pid):
			var to: Vector3 = goals[pid] - pos
			to.y = 0.0
			pos += to.limit_length(speed * dt)
		pos += vel * dt
		vel.y -= 9.8 * dt
		if pos.y <= 1.0:
			pos.y = 1.0
			vel.y = maxf(vel.y, 0.0)
		vel.x *= 0.85
		vel.z *= 0.85
		if vel.length() < 0.05:
			vel = Vector3.ZERO
		pos.x = clampf(pos.x, -24, 24)
		pos.z = clampf(pos.z, -19, 19)
		_do(m, ["body", pid, B.vv(B.q(pos)), B.vv(B.q(vel)), snappedf(maxf(0.0, p.knocked - dt), 1.0 / 64.0), _grab_of(m, p), false])


func _goals(m, g: RandomNumberGenerator, goals: Dictionary, around: Vector3, r0: float, r1: float, p := 0.03) -> void:
	for pid in m.game.players_by_peer:
		if not goals.has(pid) or g.randf() < p:
			var a := g.randf_range(-PI, PI)
			var r := g.randf_range(r0, r1)
			goals[pid] = B.q(around + Vector3(sin(a) * r, 0, cos(a) * r))


func _buttons(m, g: RandomNumberGenerator, odds: Dictionary) -> void:
	for pid in m.game.players_by_peer:
		_do(m, ["prev", pid, int(m.game.inputs.get(pid, {}).get("b", 0))])
		var b := 0
		for bit in odds:
			if g.randf() < float(odds[bit]):
				b |= int(bit)
		_do(m, ["in", pid, b])


## Fly every loose food the script threw (and the burp reversed): ballistic, landing on the lawn.
func _fly_food(m, dt: float) -> void:
	for id in m._food.keys():
		var e = m.game.entities.get(id)
		if e == null or int(e.get_meta("grabbers", 0)) > 0:
			continue
		var vel: Vector3 = e.linear_velocity
		if vel.length() == 0.0:
			continue
		var pos: Vector3 = e.global_position
		vel = (vel + Vector3(0, -9.8, 0) * dt) * (1.0 - 0.15 * dt)
		pos += vel * dt
		if pos.y < 0.2:
			pos.y = 0.2
			vel = Vector3.ZERO
		_do(m, ["ent", id, B.vv(B.q(pos)), B.vv(B.q(vel)), 0, int(e.get_meta("last_toucher", 0))])


## Someone picks up food near them and throws it at his mouth / face / belly (with noise) a few ticks later.
func _feed(m, g: RandomNumberGenerator, held: Dictionary, odds := 0.04, aim_head := 0.3) -> void:
	for id in held.keys():
		var e = m.game.entities.get(id)
		var pid: int = held[id][0]
		var p = m.game.players_by_peer.get(pid)
		if e == null or p == null:
			held.erase(id)
			continue
		held[id][1] -= 1
		if held[id][1] > 0:
			_do(m, ["ent", id, B.vv(B.q(p.global_position + Vector3(0, 0.9, 0.3))), [0, 0, 0], 1, pid])
			continue
		held.erase(id)
		var pos: Vector3 = p.global_position + Vector3(0, 0.9, 0.3)
		var aim: Vector3 = m.mouth_pos() if g.randf() > aim_head else m.rick.head_world()
		aim += Vector3(g.randf_range(-0.8, 0.8), g.randf_range(-0.8, 0.8), g.randf_range(-0.8, 0.8))
		var tf := g.randf_range(0.7, 1.3)
		var vel := (aim - pos - Vector3(0, -4.9, 0) * tf * tf) / tf
		_do(m, ["ent", id, B.vv(B.q(pos)), B.vv(B.q(vel)), 0, pid])
	if g.randf() < odds and not m._food.is_empty():
		var id: int = m._food.keys()[g.randi_range(0, m._food.size() - 1)]
		var e = m.game.entities.get(id)
		if e != null and not held.has(id) and not m._food[id]["fly"]:
			var pid: int = m.game.players_by_peer.keys()[g.randi_range(0, m.game.players_by_peer.size() - 1)]
			var p = m.game.players_by_peer[pid]
			if not p.freeze:
				held[id] = [pid, g.randi_range(2, 5)]
				_do(m, ["ent", id, B.vv(B.q(p.global_position + Vector3(0, 0.9, 0.3))), [0, 0, 0], 1, pid])


func _stock(m, g: RandomNumberGenerator, n: int) -> void:
	for k in n:
		var kind: String = m.FOOD.keys()[g.randi_range(0, m.FOOD.size() - 2)]
		_do(m, ["call", "_spawn_food", kind, B.vv(B.q(Vector3(g.randf_range(-10, 10), 0.3, g.randf_range(0, 12)))), [0, 0, 0], false])


func _base(m, g: RandomNumberGenerator, course: int, total := 400.0) -> void:
	_do(m, ["set", "round_n", course])
	_do(m, ["set", "round_time", m.COURSE_TIME[course - 1]])
	_do(m, ["set", "round_left", m.COURSE_TIME[course - 1]])
	_do(m, ["set", "total", total])
	_do(m, ["set", "awake", snappedf(total * g.randf_range(0.5, 0.95), 0.5)])
	_do(m, ["rick", B.vv(m.RICK_HOME)])
	_do(m, ["call", "_push_rick"])


# ------------------------------------------------------------------ B1 ai

const AI_KEYS := ["calls", "rick", "crew"]


func _ai(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 767
	var items: Array = []
	for sc in 10:
		var m = B.make()
		var s := 7670 + sc
		seed(s)
		_begin()
		var roster := _crew(m, g, g.randi_range(1, 6), 100)
		_base(m, g, 1 + sc % 3)
		_do(m, ["set", "_attacks_on", false])
		var goals := {}
		var dt := 0.05
		var tell_left := -1
		for t in 160:
			_goals(m, g, goals, m.rick.global_position, 3.0, 14.0)
			_phys(m, g, dt, goals)
			var roll := g.randf()
			var pids: Array = m.game.players_by_peer.keys()
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			if roll < 0.05:
				_do(m, ["call", "_damage", pid, [4.0, 10.0, 0.5][g.randi_range(0, 2)]])
			elif roll < 0.07:
				_do(m, ["call", "down_player", pid, "stomp"])
			elif roll < 0.09 and tell_left < 0 and m._st == "idle":
				if g.randf() < 0.5:
					_do(m, ["call", "_start", ["swat", "burp"][g.randi_range(0, 1)], pid])
				else:
					_do(m, ["set", "round_n", 1])
					_do(m, ["call", "_choose_attack"])
				if m._st == "tell":
					tell_left = g.randi_range(2, 12)
			elif roll < 0.1:
				_do(m, ["set", "_laugh_cd", 0.0])
			elif roll < 0.11:
				_do(m, ["set", "round_n", g.randi_range(1, 3)])
			if tell_left >= 0:
				tell_left -= 1
				if tell_left < 0 or m._st_t + dt >= float(m._atk.get("T", 99.0)):
					_do(m, ["set", "_st", "idle"])
					tell_left = -1
			_do(m, ["now", dt])
			if sc >= 8 and t > 80:
				if t == 81:
					_do(m, ["set", "phase", ["post", "done"][sc % 2]])
					_do(m, ["set", "round_n", 3])
					_do(m, ["set", "_won", sc == 9])
				_do(m, ["call", "_tick_idle", dt])
			else:
				_do(m, ["call", "_tick_rick", dt])
			_do(m, ["call", "_push_rick"])
			_mark(m, AI_KEYS if t % 3 == 0 else ["calls"])
		items.append(_item("ai#%d seed=%d" % [sc, s], s, roster))
	w.write_case("ai", SRC, items)


# ------------------------------------------------------------------ B2 attacks

const ATK_KEYS := ["calls", "rick", "crew", "bodies", "food", "decals", "tally"]


func _attacks(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 940
	var items: Array = []
	for sc in 12:
		var m = B.make()
		var s := 9400 + sc
		seed(s)
		_begin()
		var roster := _crew(m, g, g.randi_range(2, 7), 200)
		_base(m, g, 1 + sc % 2)
		_do(m, ["set", "_cool", 1.0])
		_do(m, ["set", "_snack_cd", 999.0])   # (no grabs: their hit is the snack card's)
		_stock(m, g, 4)
		var goals := {}
		var held := {}
		var dt := 0.05
		for t in 240:
			# Some stand behind the grill, most crowd him.
			_goals(m, g, goals, m.rick.global_position if g.randf() < 0.8 else m.GRILL + Vector3(0, 0, -2.5), 2.0, 10.0, 0.02)
			_phys(m, g, dt, goals)
			_feed(m, g, held)
			_fly_food(m, dt)
			_buttons(m, g, {1: 0.2})
			_do(m, ["now", dt])
			_do(m, ["call", "_tick_rick", dt])
			if m._held_pid != 0:   # (a grab that landed: let go at once, the snack card covers the lift)
				_do(m, ["call", "_drop_held", true])
			_do(m, ["call", "_tick_food", dt])
			_do(m, ["call", "_tick_downs", dt])
			_do(m, ["call", "_push_rick"])
			_mark(m, ATK_KEYS if t % 4 == 0 else ["calls"])
		items.append(_item("attacks#%d seed=%d" % [sc, s], s, roster))
	w.write_case("attacks", SRC, items)


# ------------------------------------------------------------------ B3 m4

const M4_KEYS := ["calls", "rick", "crew", "bodies", "decals", "m4", "hp"]


func _m4(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 3428
	var items: Array = []
	for sc in 14:
		var m = B.make()
		var s := 34280 + sc
		seed(s)
		_begin()
		var roster := _crew(m, g, [3, 5, 7, 8, 10, 12, 9][sc % 7], 300)
		_base(m, g, 3, 800.0)
		_do(m, ["set", "_snack_cd", 999.0])
		_do(m, ["set", "_cool", 0.5])
		_do(m, ["set", "round_left", snappedf(75.0 - g.randf_range(25.0, 34.0), 0.05)])
		var goals := {}
		var dt := 0.05
		for t in 360:
			var around: Vector3 = m.rick.global_position if g.randf() < 0.7 else m.POOL
			_goals(m, g, goals, around, 1.5, 9.0, 0.02)
			_phys(m, g, dt, goals)
			# Some jump the wave.
			if not m._wave.is_empty():
				for pid in m.game.players_by_peer:
					var p = m.game.players_by_peer[pid]
					if not p.freeze and g.randf() < 0.08 and p.global_position.y <= 1.0:
						_do(m, ["body", pid, B.vv(B.q(p.global_position)), [0, 4.5, 0], p.knocked, _grab_of(m, p), false])
			_buttons(m, g, {1: 0.2})
			_do(m, ["now", dt])
			_do(m, ["clock", dt])
			_do(m, ["call", "_tick_rick", dt])
			if m._held_pid != 0:
				_do(m, ["call", "_drop_held", true])
			_do(m, ["call", "_tick_downs", dt])
			_do(m, ["call", "_push_rick"])
			_mark(m, M4_KEYS if t % 4 == 0 else ["calls"])
		items.append(_item("m4#%d seed=%d" % [sc, s], s, roster))
	w.write_case("m4", SRC, items)


# ------------------------------------------------------------------ B4 snacks

const SNACK_KEYS := ["calls", "rick", "crew", "bodies", "tally", "food", "hp"]


func _snacks(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2829
	var items: Array = []
	for sc in 12:
		var m = B.make()
		var s := 28290 + sc
		seed(s)
		_begin()
		var roster := _crew(m, g, g.randi_range(2, 6), 400, Vector3(0, 0, 3), 5.0)
		_base(m, g, 2)
		_do(m, ["set", "_attacks_on", sc % 3 == 0])
		_do(m, ["set", "_cool", 0.5])
		_stock(m, g, 6)
		var goals := {}
		var held := {}
		var dt := 0.05
		var mode := sc % 4   # 0 grab attack, 1 direct grab + feeders, 2 direct grab nobody helps, 3 thrown friend
		var throw_t := g.randi_range(20, 60)
		for t in 260:
			_goals(m, g, goals, m.rick.global_position, 2.0, 7.0, 0.02)
			_phys(m, g, dt, goals)
			if mode == 1:
				_feed(m, g, held, 0.25, 0.5)
			_fly_food(m, dt)
			_buttons(m, g, {1: 0.5 if mode != 2 else 0.1})
			if t == 10:
				var pid: int = m.game.players_by_peer.keys()[0]
				if mode == 0:
					_do(m, ["call", "_start", "grab", pid])
				elif mode in [1, 2]:
					_do(m, ["call", "_grab_player", pid])
			if mode == 3 and t == throw_t:
				# A friend carries another friend, then throws them at his mouth.
				var ks: Array = m.game.players_by_peer.keys()
				var who: int = ks[0]
				var by: int = ks[1]
				var p = m.game.players_by_peer[who]
				_do(m, ["meta", who, 1, by])
				_do(m, ["call", "_check_snacks"])
				var aim: Vector3 = m.mouth_pos() + Vector3(g.randf_range(-0.5, 0.5), g.randf_range(-0.5, 0.5), 0)
				var tf := g.randf_range(0.8, 1.2)
				var pos: Vector3 = p.global_position
				var vel := (aim - pos - Vector3(0, -4.9, 0) * tf * tf) / tf
				_do(m, ["meta", who, 0, by if g.randf() < 0.8 else who])
				_do(m, ["body", who, B.vv(B.q(pos)), B.vv(B.q(vel)), 0.0, 0, false])
				throw_t = t + g.randi_range(60, 90)
			_do(m, ["now", dt])
			_do(m, ["call", "_tick_rick", dt])
			_do(m, ["call", "_tick_food", dt])
			_do(m, ["call", "_tick_downs", dt])
			_do(m, ["call", "_tick_spat"])
			_do(m, ["call", "_check_snacks"])
			_do(m, ["call", "_push_rick"])
			_mark(m, SNACK_KEYS if t % 3 == 0 else ["calls"])
		items.append(_item("snacks#%d seed=%d mode=%d" % [sc, s, mode], s, roster))
	w.write_case("snacks", SRC, items)


# ------------------------------------------------------------------ B5 kegs

const KEG_KEYS := ["calls", "rick", "kegs", "bodies", "tally", "hp", "crew"]


func _kegs(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 3051
	var items: Array = []
	for sc in 14:
		var m = B.make()
		var s := 30510 + sc
		seed(s)
		_begin()
		var roster := _crew(m, g, [2, 3, 4, 6][sc % 4] if sc < 12 else 4, 500)
		_base(m, g, 2 + sc % 2, 600.0)
		_do(m, ["set", "_snack_cd", 999.0])
		_do(m, ["set", "_attacks_on", sc % 3 != 0 and sc < 12])
		_do(m, ["set", "_cool", 2.0])
		_do(m, ["call", "_spawn_hoses"])
		if sc % 2 == 1:
			_do(m, ["set", "_chug_cd", 0.0])
			_do(m, ["set", "_unmanned_t", 7.0])
			_do(m, ["set", "awake", 300.0])
		var pids: Array = m.game.players_by_peer.keys()
		var roles := {}
		for k in pids.size():
			roles[pids[k]] = ["hose0", "pump0", "hose1", "pump1", "slap", "idle"][(k + sc) % 6]
		var dt := 0.05
		for t in 400:
			var goals := {}
			var active := not (sc % 2 == 1 and t < 160)   # (the chug sessions: nobody on the kegs at first)
			for pid in pids:
				var role: String = roles[pid] if active else "idle"
				if role.begins_with("hose"):
					var i := int(role.substr(4))
					goals[pid] = m._hose_home(i) if m._hose_by[i] != pid else m.KEGS[i] + Vector3(signf(-m.KEGS[i].x) * 6.5, 0, 5.5 + g.randf_range(-1, 1))
				elif role.begins_with("pump"):
					goals[pid] = m._pump_pos(int(role.substr(4)))
				elif role == "slap":
					goals[pid] = m.rick.global_position + Vector3(0, 0, 2.5)
				else:
					goals[pid] = Vector3(g.randf_range(-6, 6), 1, g.randf_range(2, 8))
			_phys(m, g, dt, goals)
			for pid in pids:
				var p = m.game.players_by_peer[pid]
				var role: String = roles[pid] if active else "idle"
				var b := 0
				if role.begins_with("hose"):
					var i := int(role.substr(4))
					if m._hose_by[i] == pid:
						var to: Vector3 = m.mouth_pos() - p.global_position
						var fl := Vector3(to.x, 0, to.z).normalized()
						var aim := (to.normalized() + Vector3(g.randf_range(-0.08, 0.08), g.randf_range(-0.08, 0.08), g.randf_range(-0.08, 0.08))).normalized()
						_do(m, ["aim", pid, B.vv(aim), B.vv(fl), B.vv(fl)])
						b = 4 if g.randf() < 0.8 else (8 if g.randf() < 0.1 else 0)
					else:
						b = 2 if g.randf() < 0.5 else 0
				elif role == "slap":
					b = 4 if g.randf() < 0.4 else 0
				elif role.begins_with("pump") and g.randf() < 0.85:
					_do(m, ["call", "on_hold", pid, "pump" + role.substr(4), dt] if g.randf() < 0.9 else ["call", "on_button", pid, "pump" + role.substr(4)])
				_do(m, ["prev", pid, int(m.game.inputs.get(pid, {}).get("b", 0))])
				_do(m, ["in", pid, b])
			if g.randf() < 0.01:
				var pid: int = pids[g.randi_range(0, pids.size() - 1)]
				_do(m, ["flags", pid, 0, 0.0, g.randf() < 0.5])
			_do(m, ["now", dt])
			_do(m, ["call", "_tick_rick", dt])
			if m._held_pid != 0:
				_do(m, ["call", "_drop_held", true])
			_do(m, ["call", "_tick_kegs", dt])
			_do(m, ["call", "_tick_face_slaps"])
			_do(m, ["call", "_push_rick"])
			_mark(m, KEG_KEYS if t % 4 == 0 else ["calls"])
		items.append(_item("kegs#%d seed=%d" % [sc, s], s, roster))
	w.write_case("kegs", SRC, items)


# ------------------------------------------------------------------ B6 finale + aim maths

const FIN_KEYS := ["calls", "rick", "m4", "decals", "bodies", "tally", "hp", "crew"]


func _finale(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 3565
	var items: Array = []
	for sc in 10:
		var m = B.make()
		var s := 35650 + sc
		seed(s)
		_begin()
		var roster := _crew(m, g, [2, 4, 6, 9, 11][sc % 5], 600, Vector3(0, 0, -4), 6.0)
		_base(m, g, 3, 500.0)
		_do(m, ["set", "awake", 40.0])
		_stock(m, g, 3)
		var pids: Array = m.game.players_by_peer.keys()
		if sc % 3 == 1:
			_do(m, ["call", "_grab_player", pids[0]])
		elif sc % 3 == 2:
			_do(m, ["call", "_swallow", pids[0], 0])
		_do(m, ["call", "_start_finale"])
		var dt := 0.05
		var carriers := {}
		var bad := sc % 4 == 3
		for t in 420:
			var cake = m._cake
			var goals := {}
			if cake != null:
				for k in pids.size():
					var pid: int = pids[k]
					var a: float = TAU * k / pids.size()
					goals[pid] = cake.global_position + Vector3(sin(a), 0, cos(a)) * 1.2
			_phys(m, g, dt, goals)
			if cake != null:
				var hands := 0
				for pid in pids:
					var p = m.game.players_by_peer[pid]
					if not carriers.has(pid) and p.global_position.distance_to(cake.global_position) < 2.0 and p.knocked <= 0.0 and g.randf() < 0.3:
						carriers[pid] = true
						_do(m, ["body", pid, B.vv(B.q(p.global_position)), [0, 0, 0], 0.0, cake.eid, false])
					elif carriers.has(pid) and (p.knocked > 0.0 or g.randf() < 0.01):
						carriers.erase(pid)
						_do(m, ["body", pid, B.vv(B.q(p.global_position)), B.vv(B.q(p.linear_velocity)), p.knocked, 0, false])
					if carriers.has(pid):
						hands += 1
				var cp: Vector3 = cake.global_position
				var goal: Vector3 = m.rick.lap_world() if not bad else m.POOL
				if hands >= m._cake_needed() and m._st == "finale":
					cp += (goal - cp).limit_length(1.6 * dt) * Vector3(1, 0, 1)
				_do(m, ["ent", cake.eid, B.vv(B.q(cp)), [0, 0, 0], hands, pids[0]])
				if bad and t == 300:
					bad = false
			_do(m, ["now", dt])
			_do(m, ["call", "_tick_rick", dt])
			_do(m, ["call", "_tick_downs", dt])
			_do(m, ["call", "_push_rick"])
			if m._cake == null and m._won:
				_mark(m, FIN_KEYS)
				break
			if m._cake != cake:
				carriers.clear()
			_mark(m, FIN_KEYS if t % 5 == 0 else ["calls"])
		items.append(_item("finale#%d seed=%d" % [sc, s], s, roster))
	# _in_decal
	var m = B.make()
	for k in 300:
		var kind: String = ["wedge", "circle", "hand", "rect", "ring", "land"][k % 6]
		var d := {"k": kind, "p": B.q(Vector3(g.randf_range(-5, 5), 0, g.randf_range(-5, 5))), "yaw": g.randf_range(-4, 4),
			"a": g.randf_range(1, 10), "b": g.randf_range(10, 60) if kind == "wedge" else g.randf_range(1, 10)}
		var pos := B.q(Vector3(g.randf_range(-12, 12), g.randf_range(0, 3), g.randf_range(-12, 12)))
		items.append({"id": "decal#%d" % k, "in": {"kind": "decal", "d": [d.k, B.vv(d.p), d.yaw, d.a, d.b], "pos": B.vv(pos)},
			"out": {"in": m._in_decal(pos, d)}})
	# _human_aims and the no-camera throw
	for k in 60:
		var p = m.FakeP.new()
		var fl := Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)).normalized()
		p.aim_flat = fl
		var step: float = [6.0, 10.0, 15.0, 7.5][k % 4]
		items.append({"id": "aims#%d" % k, "in": {"kind": "aims", "flat": B.vv(fl), "step": step}, "out": {"aims": m._human_aims(p, step).map(func(v): return B.vv(v))}})
	for k in 120:
		var p = m.FakeP.new()
		p.aim = Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1)).normalized()
		p.aim_flat = Vector3(p.aim.x, 0, p.aim.z).normalized()
		p.linear_velocity = B.q(Vector3(g.randf_range(-4, 4), g.randf_range(-2, 2), g.randf_range(-4, 4)))
		var t = m.FakeE.new()
		t.mass = [0.4, 0.5, 0.6, 1.5, 12.0, 0.05, 5.0][k % 7]
		var isp := k % 9 == 0
		if isp:
			t.set_meta("is_player", true)
		var c := g.randf_range(0.0, 1.2)
		items.append({"id": "throw#%d" % k, "in": {"kind": "throw", "c": c, "mass": t.mass, "player": isp, "vel": B.vv(p.linear_velocity),
			"aim": B.vv(p.aim), "flat": B.vv(p.aim_flat)}, "out": {"v": B.vv(p.throw_velocity(c, t))}})
	w.write_case("finale", SRC, items)


# ------------------------------------------------------------------ B7 bots: whole matches

const BOT_KEYS := ["calls", "rick", "crew", "kegs", "m4", "bots", "round", "hp", "tally", "food"]


func _bots(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1897
	var items: Array = []
	for sc in 6:
		var m = B.make()
		var s := 18970 + sc
		seed(s)
		_begin()
		var n: int = [2, 3, 4, 5, 7, 10][sc]
		var roster := _crew(m, g, n, 900, Vector3(0, 0, 9), 6.0)
		var start := 1 + sc % 3
		_do(m, ["set", "_x_difficulty", "easy"])
		if start > 1:
			_do(m, ["set", "round_n", start])
		_do(m, ["call", "setup_round", start])
		var pids: Array = m.game.players_by_peer.keys()
		var dt := 0.1
		var clock := 0.0
		for t in 700:
			clock += dt
			# Bodies: carry the velocity the rules gave; the bots' inputs move them below.
			_phys(m, g, dt, {})
			for pid in pids:
				var p = m.game.players_by_peer.get(pid)
				if p == null:
					continue
				_do(m, ["call", "bot_input", pid, clock])
				var inp: Dictionary = m._x_log[-1][2] if m._x_log[-1][0] == "bot" else {}
				var b := int(inp.get("b", 0))
				_do(m, ["prev", pid, int(m.game.inputs.get(pid, {}).get("b", 0))])
				_do(m, ["in", pid, b])
				if inp.has("a"):
					var a: Array = inp["a"]
					var av := Vector3(a[0], a[1], a[2])
					var fl: Vector3 = Vector3(av.x, 0, av.z).normalized() if Vector3(av.x, 0, av.z).length() > 0.01 else p.aim_flat
					_do(m, ["aim", pid, B.vv(av), B.vv(fl), B.vv(fl)])
				if p.freeze:
					continue
				var pos: Vector3 = p.global_position
				if inp.has("m"):
					var mv: Array = inp["m"]
					pos += Vector3(mv[0], 0, mv[1]) * (6.0 if b & 16 else 4.0) * dt
				if b & 1 and pos.y <= 1.0 and p.knocked <= 0.0:
					_do(m, ["body", pid, B.vv(B.q(pos)), [0, 4.0, 0], p.knocked, _grab_of(m, p), false])
				else:
					_do(m, ["body", pid, B.vv(B.q(pos)), B.vv(B.q(p.linear_velocity)), p.knocked, _grab_of(m, p), false])
				# {grab}: food within reach, the cake, or the PUMP button the bot aims at.
				if b & 2 and p.grab_target == null and p.knocked <= 0.0:
					var key: String = m.buttons.hover_of(pid)
					if key.begins_with("m|pump"):
						_do(m, ["call", "on_hold", pid, key.substr(2), dt])
					elif m._cake != null and m._cake.global_position.distance_to(pos) < 2.6:
						_do(m, ["body", pid, B.vv(B.q(pos)), [0, 0, 0], 0.0, m._cake.eid, false])
					else:
						for id in m._food:
							var e = m.game.entities.get(id)
							if e != null and int(e.get_meta("grabbers", 0)) == 0 and e.global_position.distance_to(pos) < 1.6:
								_do(m, ["body", pid, B.vv(B.q(pos)), [0, 0, 0], 0.0, id, false])
								break
			# Props: held food follows its holder, thrown food flies, the cake goes where its carriers walk.
			var cake_hands := 0
			var cake_move := Vector3.ZERO
			var holding := {}
			for pid in pids:
				var p = m.game.players_by_peer.get(pid)
				if p == null or p.grab_target == null:
					continue
				var gt = p.grab_target
				if m._cake != null and gt == m._cake:
					cake_hands += 1
					cake_move += Vector3(p.global_position.x, 0, p.global_position.z)
				elif gt.get("eid") != null and m._food.has(gt.eid) and m.game.entities.has(gt.eid):
					holding[gt.eid] = pid
					_do(m, ["ent", gt.eid, B.vv(B.q(p.global_position + Vector3(0, 0.9, 0.3))), [0, 0, 0], 1, pid])
			for id in m._food.keys():
				var e = m.game.entities.get(id)
				if e == null or holding.has(id):
					continue
				if int(e.get_meta("grabbers", 0)) > 0:   # just thrown (or put down): hands off
					_do(m, ["ent", id, B.vv(B.q(e.global_position)), B.vv(B.q(e.linear_velocity)), 0, int(e.get_meta("last_toucher", 0))])
			_fly_food(m, dt)
			if m._cake != null:
				var cp: Vector3 = m._cake.global_position
				if cake_hands >= m._cake_needed():
					var lap: Vector3 = m.rick.lap_world()
					cp += (lap - cp).limit_length(1.4 * dt) * Vector3(1, 0, 1)
				_do(m, ["ent", m._cake.eid, B.vv(B.q(cp)), [0, 0, 0], cake_hands, pids[0]])
			_do(m, ["now", dt])
			if m.phase == "play":
				_do(m, ["clock", dt])
				_do(m, ["call", "round_tick", dt])
			else:
				_do(m, ["call", "_tick_idle", dt])
			_do(m, ["call", "_push_rick"])
			var ended := false
			for c in m._x_log:
				if c[0] == "end_round":
					ended = true
			if t % 10 == 0 or ended:
				_mark(m, BOT_KEYS)
			else:
				_mark(m, ["calls"])
			if ended or (m.phase == "play" and m.round_left <= 0.0):
				if m.round_n >= 3 or m._won:
					_do(m, ["set", "phase", "done"])
				else:
					_do(m, ["set", "round_n", m.round_n + 1])
					_do(m, ["call", "setup_round", m.round_n])
					_do(m, ["set", "round_left", m.round_time])
			if m.phase == "done" and t % 50 == 49:
				break
		items.append(_item("bots#%d seed=%d crew=%d" % [sc, s, n], s, roster))
	w.write_case("bots", SRC, items)
