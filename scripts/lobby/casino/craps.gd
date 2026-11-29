extends "res://scripts/lobby/casino/table.gd"
## BACKYARD CRAPS (casino.md 3.3): a felt pit with a padded back wall and two oversized fuzzy dice
## you actually throw with the normal grab/throw. The dice are the casino's only always-there
## entities (2 props). Grab one and the other rides along in your hand (a pair); throw from the
## SHOOTER pad. Everyone bets on the shooter: stand on PASS (with) or DON'T PASS (against) and press
## {use} ({grab} changes the chip). Bets only on the come-out roll.
##   come-out: 7 / 11 = PASS wins; 2 / 3 = DON'T wins; 12 = PASS loses, DON'T pushes; else = the POINT
##   point:    the point again = PASS wins; a 7 first = seven out, DON'T wins
## A roll counts only if the dice left the shooter's hand at 3 m/s or more, hit the back wall and
## each turned a full 360 degrees; then the server reads the up faces once both are still (or after
## 4 s). A cocked die (no face within 15 deg of up) = NO ROLL. Off the table = Cousin Dale fetches
## them. A die put down instead of thrown never counts. Once they're thrown, anything that knocks
## them still counts (the board says who touched them last). Others can {use} to blow on the dice.

const CHIPS := [10, 25, 50, 100]
const MIN_SPEED := 3.0
const SETTLE := 0.3
const READ_AFTER := 4.0
const GIVE_UP := 6.0
const COCKED := 15.0
const DIE := 0.3
const BACK_X := 9.0           # the padded back wall (casino coordinates)

var dice: Array = []          # 2 entity ids
var point := 0
var bets: Array = []          # {"pid", "kind", "amt"}
var roll = null               # the throw in flight: {"by", "t", "speed", "rot", "wall", "still", "dead"}
var last_rolls: Array = []
var msg := "Shooter wanted: step up!"
var touched := ""
var _held_by := {}            # die eid -> pid holding it last tick
var _home_t := -1.0
var _step := {}
var _rng := RandomNumberGenerator.new()
var _dirty := true
var _refresh := 0.0
var st := {"throws": 0, "rolls": 0, "no_roll": 0, "off": 0, "cocked": 0, "placed": 0, "totals": {}, "blows": 0}

# client
var cs := {}
var _board: Label3D = null


func _init() -> void:
	id = "craps"
	steps = CHIPS
	limit = 500


static func pit_lo() -> Vector3:
	return L.PIT - Vector3(L.PIT_SIZE.x * 0.5, 0, L.PIT_SIZE.y * 0.5)


static func pit_hi() -> Vector3:
	return L.PIT + Vector3(L.PIT_SIZE.x * 0.5, 0, L.PIT_SIZE.y * 0.5)


## Inside the pit (world position)? Bar napping here gets you thrown out.
func in_pit(pos: Vector3) -> bool:
	var d := pos - L.C
	var lo := pit_lo()
	var hi := pit_hi()
	return d.x > lo.x and d.x < hi.x and d.z > lo.z and d.z < hi.z and d.y < 2.0


static func shooter_spot() -> Vector3:
	return L.at(Vector3(pit_lo().x - 0.9, 0, L.PIT.z))


static func on_shooter(pos: Vector3) -> bool:
	var d := pos - shooter_spot()
	return absf(d.x) < 0.6 and absf(d.z) < 0.7 and d.y < 2.0


## "pass" / "dont" / "" for where you stand.
static func pad_at(pos: Vector3) -> String:
	var d := pos - L.C
	if d.x < pit_lo().x + 0.3 or d.x > pit_hi().x - 0.3 or d.y > 2.0:
		return ""
	if d.z > pit_lo().z - 1.1 and d.z < pit_lo().z - 0.25:
		return "pass"
	if d.z < pit_hi().z + 1.1 and d.z > pit_hi().z + 0.25:
		return "dont"
	return ""


static func tray_pos(k: int) -> Vector3:
	return L.at(Vector3(pit_lo().x - 0.45, 0.95 + DIE * 0.5 + 0.02, pit_hi().z - 0.3 - k * 0.4))


func build() -> void:
	var lo := pit_lo()
	var hi := pit_hi()
	var c := L.PIT
	Build.box(self, Vector3(L.PIT_SIZE.x, 0.03, L.PIT_SIZE.y), L.at(c + Vector3(0, 0.015, 0)), L.FELT, Vector3.ZERO, false)
	Build.paint(self, "BACKYARD CRAPS", L.at(c + Vector3(-0.6, 0.035, 0)), 70, Color(1, 0.95, 0.75))
	var rail := Color(0.45, 0.15, 0.12)
	for s in [-1.0, 1.0]:   # long rails (north / south)
		Build.box(self, Vector3(L.PIT_SIZE.x + 0.4, 0.5, 0.2), L.at(Vector3(c.x, 0.25, c.z + s * (L.PIT_SIZE.y * 0.5 + 0.1))), rail)
	Build.box(self, Vector3(0.2, 0.5, L.PIT_SIZE.y), L.at(Vector3(lo.x - 0.1, 0.25, c.z)), rail)
	for s in [-1.0, 1.0]:   # clear guards above the long rails and the back wall: dice bounce back in
		Build.collider(self, Vector3(L.PIT_SIZE.x + 0.4, 1.5, 0.2), L.at(Vector3(c.x, 1.25, c.z + s * (L.PIT_SIZE.y * 0.5 + 0.1))))
	Build.collider(self, Vector3(0.3, 1.2, L.PIT_SIZE.y + 0.4), L.at(Vector3(hi.x + 0.15, 1.7, c.z)))
	# The padded back wall with rubber pyramids
	Build.box(self, Vector3(0.3, 1.1, L.PIT_SIZE.y + 0.4), L.at(Vector3(hi.x + 0.15, 0.55, c.z)), Color(0.15, 0.15, 0.18))
	if not Net.dedicated:
		for i in 7:
			for j in 3:
				Build.box(self, Vector3(0.1, 0.14, 0.14), L.at(Vector3(hi.x - 0.03, 0.25 + j * 0.3, lo.z + 0.3 + i * 0.4)), Color(0.25, 0.25, 0.3), Vector3(45, 0, 0), false)
	# Pads, the shooter spot, the dice tray
	Build.box(self, Vector3(L.PIT_SIZE.x - 0.6, 0.02, 0.8), L.at(Vector3(c.x, 0.012, lo.z - 0.65)), Color(0.15, 0.45, 0.2), Vector3.ZERO, false)
	Build.paint(self, "PASS", L.at(Vector3(c.x, 0.025, lo.z - 0.65)), 80, Color(1, 1, 0.9))
	Build.box(self, Vector3(L.PIT_SIZE.x - 0.6, 0.02, 0.8), L.at(Vector3(c.x, 0.012, hi.z + 0.65)), Color(0.5, 0.15, 0.15), Vector3.ZERO, false)
	Build.paint(self, "DON'T PASS", L.at(Vector3(c.x, 0.025, hi.z + 0.65)), 80, Color(1, 1, 0.9))
	Build.box(self, Vector3(1.0, 0.02, 1.2), shooter_spot() + Vector3(0, 0.012, 0), Color(0.85, 0.65, 0.2), Vector3.ZERO, false)
	Build.paint(self, "SHOOTER", shooter_spot() + Vector3(0, 0.025, 0), 50, Color(0.2, 0.1, 0.05), 90.0)
	Build.box(self, Vector3(0.5, 0.95, 0.9), L.at(Vector3(lo.x - 0.45, 0.475, hi.z - 0.5)), Color(0.32, 0.2, 0.12))
	# Cousin Dale with his hook stick
	L.npc(self, "character-male-d", L.at(Vector3(hi.x + 0.9, 0, lo.z - 0.6)), -120.0)
	Build.hint(self, "COUSIN DALE", L.at(Vector3(hi.x + 0.9, 2.1, lo.z - 0.6)), 18, Color(1, 0.85, 0.7), 6.0)
	if not Net.dedicated:
		_board = Build.label(self, "", L.at(Vector3(c.x + 0.8, 2.3, lo.z - 1.3)), 28, Color(1, 0.95, 0.8))
		_board.pixel_size = 0.006
	key_hint("Shooter: {grab} the dice, hold {slap} and throw at the back wall", shooter_spot() + Vector3(-0.3, 1.9, 0), 6.0)


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))
	for k in 2:
		var e = casino.spawn_prop(tray_pos(k), _die_data())
		dice.append(e.eid)


func _die_data() -> Dictionary:
	# A fuzzy die: a white cube with pips on all six faces (1 up, 6 down, 2 +X, 5 -X, 3 +Z, 4 -Z)
	var parts: Array = [{"size": Vector3(DIE, DIE, DIE), "color": Color(0.97, 0.95, 0.9)}]
	var h := DIE * 0.5 + 0.003
	var o := DIE * 0.25
	var faces := {Vector3.UP: 1, Vector3.DOWN: 6, Vector3.RIGHT: 2, Vector3.LEFT: 5, Vector3.BACK: 3, Vector3.FORWARD: 4}
	var pips := {1: [Vector2(0, 0)], 2: [Vector2(-1, -1), Vector2(1, 1)], 3: [Vector2(-1, -1), Vector2(0, 0), Vector2(1, 1)],
		4: [Vector2(-1, -1), Vector2(1, -1), Vector2(-1, 1), Vector2(1, 1)], 5: [Vector2(-1, -1), Vector2(1, -1), Vector2(0, 0), Vector2(-1, 1), Vector2(1, 1)],
		6: [Vector2(-1, -1), Vector2(1, -1), Vector2(-1, 0), Vector2(1, 0), Vector2(-1, 1), Vector2(1, 1)]}
	for n in faces:
		var nv: Vector3 = n
		var u := Vector3.RIGHT if absf(nv.x) < 0.5 else Vector3.BACK
		var v := nv.cross(u)
		for pp in pips[faces[n]]:
			var at: Vector3 = nv * h + u * (pp as Vector2).x * o + v * (pp as Vector2).y * o
			parts.append({"size": Vector3(0.05, 0.05, 0.05) - nv.abs() * 0.04, "offset": at, "color": Color(0.85, 0.1, 0.15) if faces[n] == 1 else Color(0.1, 0.1, 0.12), "nocol": true})
	return {"toy": "die", "name": "fuzzy die", "parts": parts, "mass": 1.2, "bounce": 0.35, "friction": 0.6, "fragility": 0.0, "damp": 0.1, "adamp": 0.5}


## The up face of a die (1..6), or 0 if it's cocked (no face within COCKED degrees of up).
static func up_face(b: Basis) -> int:
	var faces := [[b.y, 1], [-b.y, 6], [b.x, 2], [-b.x, 5], [b.z, 3], [-b.z, 4]]
	var best := 0
	var bd := -2.0
	for f in faces:
		var d: float = (f[0] as Vector3).normalized().dot(Vector3.UP)
		if d > bd:
			bd = d
			best = f[1]
	return best if bd >= cos(deg_to_rad(COCKED)) else 0


# ------------------------------------------------------------------ betting

func betting_open() -> bool:
	return point == 0 and roll == null


func in_range(p) -> bool:
	return pad_at(p.global_position) != ""


func legal(kind: String) -> bool:
	return kind in ["pass", "dont"]


func on_bet(pid: int, kind: String, amount: int) -> void:
	for b in bets:
		if int(b.pid) == pid and b.kind == kind:
			b.amt = int(b.amt) + amount
			_dirty = true
			return
	bets.append({"pid": pid, "kind": kind, "amt": amount})
	_dirty = true
	sfx("tick", L.at(L.PIT), 0.7, 1.2)


func tick(dt: float) -> void:
	for p in inside_players():
		var pid: int = p.peer_id
		var pr := pressed(pid)
		var pad := pad_at(p.global_position)
		if pad != "" and p.grab_target == null:
			if pr & 2:
				_step[pid] = (int(_step.get(pid, 1)) + 1) % CHIPS.size()
				p.grab_lock = true
				note(pid, "Chip: %d" % CHIPS[_step[pid]], false)
			if pr & 8:
				var err: String = casino.try_bet(pid, id, pad, CHIPS[int(_step.get(pid, 1))])
				if err == "closed":
					note(pid, "Bets only on the come-out roll", false)
				elif err == "balance":
					note(pid, "Not enough chips", false)
					casino.pity_check(pid)
		# Blow on the dice (superstition: no effect)
		if (pr & 8) and p.grab_target == null and pad == "":
			for e in _dice():
				if held(e) and e.global_position.distance_to(p.global_position) < 1.8 and _holder(e) != p:
					st.blows += 1
					sfx("puff", e.global_position, 0.8, 1.3)
					game.fx("poof", e.global_position, 0.25)
					break
	_tick_dice(dt)
	_refresh -= dt
	if _dirty or _refresh <= 0.0:
		_dirty = false
		_refresh = 3.0   # (a slow refresh; joiners get on_join)
		bcast("_c_state", [_state()])


func _dice() -> Array:
	var out: Array = []
	for id in dice:
		var e = casino.alive(id)
		if e != null:
			out.append(e)
	return out


func _holder(e):
	for p in mode.players():
		if p.grab_target == e:
			return p
	return null


func _tick_dice(dt: float) -> void:
	var ds := _dice()
	if ds.size() < 2:
		for k in 2:
			if casino.alive(dice[k]) == null:
				dice[k] = casino.spawn_prop(tray_pos(k), _die_data()).eid
		return
	# A pair: hold one and the other rides in your hand
	var held_i := -1
	for k in 2:
		if held(ds[k]):
			held_i = k
	for k in 2:
		var e = ds[k]
		var h = _holder(e)
		if h != null:
			if not _held_by.has(e.eid):
				if roll != null:   # grabbed in flight: picked up, not thrown
					_no_roll("Picked up mid-roll: NO ROLL", false)
			_held_by[e.eid] = h.peer_id
			e.set_meta("last_toucher", h.peer_id)
			touched = h.pname
	if held_i >= 0:
		var a = ds[held_i]
		var b = ds[1 - held_i]
		var h = _holder(a)
		if not held(b) and h != null:
			b.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
			b.freeze = true
			b.set_meta("nograb", true)
			var side := Vector3(-h.facing.z, 0, h.facing.x) * (DIE + 0.05)
			b.global_transform = Transform3D(a.global_basis, a.global_position + side)
	# Released?
	for k in 2:
		var e = ds[k]
		if _held_by.has(e.eid) and not held(e):
			var pid: int = _held_by[e.eid]
			_held_by.erase(e.eid)
			_released(e, ds[1 - k], pid)
	if roll != null:
		_track(ds, dt)
	elif _home_t >= 0.0:
		_home_t -= dt
		if _home_t <= 0.0:
			_home_t = -1.0
			_go_home(ds)
	else:
		# Dice lying around away from the tray with nothing happening: Dale brings them back
		for e in ds:
			if not held(e) and e.global_position.distance_to(tray_pos(0)) > 1.2 and e.linear_velocity.length() < 0.05:
				e.set_meta("idle", float(e.get_meta("idle", 0.0)) + dt)
				if float(e.get_meta("idle")) > 6.0:
					_go_home(ds)
					break
			else:
				e.set_meta("idle", 0.0)


func _released(a, b, pid: int) -> void:
	# The rider leaves with the thrown die
	var v: Vector3 = a.linear_velocity
	if b.freeze:
		b.freeze = false
		b.remove_meta("nograb")
		b.linear_velocity = v.rotated(Vector3.UP, _rng.randf_range(-0.12, 0.12)) * _rng.randf_range(0.92, 1.05)
		b.set_meta("last_toucher", pid)
	var p = game.players_by_peer.get(pid)
	var thrown := v.length() >= MIN_SPEED * 0.5
	if not thrown:
		st.placed += 1
		_home_t = 3.0   # set down: never counts; Dale tidies up
		return
	# A good tumble out of the hand (physics does the rest)
	for e in [a, b]:
		e.angular_velocity = Vector3(_rng.randf_range(-14, 14), _rng.randf_range(-6, 6), _rng.randf_range(-14, 14))
	st.throws += 1
	var shooter: bool = p != null and on_shooter(p.global_position)
	roll = {"by": pid, "t": 0.0, "speed": v.length(), "rot": [0.0, 0.0], "wall": false, "still": 0.0, "shooter": shooter}
	_dirty = true


func _track(ds: Array, dt: float) -> void:
	roll.t = float(roll.t) + dt
	var still := true
	for k in 2:
		var e = ds[k]
		roll.rot[k] = float(roll.rot[k]) + e.angular_velocity.length() * dt
		var d: Vector3 = e.global_position - L.C
		if d.x > BACK_X - DIE * 0.5 - 0.12:
			roll.wall = true
		var lo := pit_lo()
		var hi := pit_hi()
		if d.y < -0.5 or d.y > 6.0 or d.x < lo.x - 0.6 or d.x > hi.x + 0.5 or d.z < lo.z - 0.6 or d.z > hi.z + 0.6:
			if float(roll.t) > 0.25 or d.y < -0.5:
				st.off += 1
				_no_roll("DICE OFF THE TABLE!  (Dale's fetching them)", true)
				return
		if e.linear_velocity.length() > 0.06 or e.angular_velocity.length() > 0.12:
			still = false
	roll.still = float(roll.still) + dt if still else 0.0
	if float(roll.still) < SETTLE and float(roll.t) < READ_AFTER:
		return
	if float(roll.t) > GIVE_UP:
		_no_roll("NO ROLL", true)
		return
	# Read them
	var ok: bool = roll.shooter and float(roll.speed) >= MIN_SPEED and roll.wall and float(roll.rot[0]) >= TAU and float(roll.rot[1]) >= TAU
	if not ok:
		var why := "NO ROLL: throw them from the SHOOTER spot" if not roll.shooter else ("NO ROLL: hit the back wall" if not roll.wall else "NO ROLL: throw harder")
		_no_roll(why, true)
		return
	var f1 := up_face(ds[0].global_basis)
	var f2 := up_face(ds[1].global_basis)
	if f1 == 0 or f2 == 0:
		if float(roll.still) < SETTLE:
			return   # still moving at READ_AFTER: wait for GIVE_UP
		st.cocked += 1
		_no_roll("COCKED DIE: NO ROLL", true)
		return
	_rolled(int(roll.by), f1, f2)


func _no_roll(why: String, home: bool) -> void:
	st.no_roll += 1
	roll = null
	msg = why
	_dirty = true
	sfx("clunk", L.at(L.PIT), 0.8, 0.8)
	if home:
		_home_t = 1.5


func _go_home(ds: Array) -> void:
	for k in ds.size():
		var e = ds[k]
		drop_all(e)
		if e.freeze:
			e.freeze = false
			e.remove_meta("nograb")
		game.fx("poof", e.global_position, 0.3)
		put(e, Transform3D(Basis(), tray_pos(k)))
		e.set_meta("idle", 0.0)


func _rolled(by: int, f1: int, f2: int) -> void:
	var tot := f1 + f2
	st.rolls += 1
	st.totals[tot] = int(st.totals.get(tot, 0)) + 1
	roll = null
	_home_t = 2.0
	last_rolls.push_front(tot)
	if last_rolls.size() > 8:
		last_rolls.resize(8)
	var who: String = mode.pname_of(by)
	sfx("dice", L.at(L.PIT), 1.0, 1.0)
	var res := decide(point, tot)   # {"point": new point, "pass": "win"/"lose"/"", "dont": ...}
	var head := "%d (%d + %d) by %s" % [tot, f1, f2, who]
	if res.pass == "":
		if point == 0:
			msg = "%s. POINT IS %d" % [head, res.point]
		else:
			msg = "%s. Point is still %d" % [head, point]
	elif res.pass == "win":
		msg = "%s. %s! PASS WINS" % [head, "WINNER" if point == 0 else "POINT MADE"]
	else:
		msg = "%s. %s DON'T PASS WINS" % [head, "SEVEN OUT!" if point != 0 else "CRAPS!"]
	point = res.point
	if res.pass != "":
		_pay(res)
	_dirty = true


## Pure craps maths (labs): the new point and how PASS / DON'T PASS bets resolve for a roll.
static func decide(cur_point: int, tot: int) -> Dictionary:
	if cur_point == 0:
		if tot == 7 or tot == 11:
			return {"point": 0, "pass": "win", "dont": "lose"}
		if tot == 2 or tot == 3:
			return {"point": 0, "pass": "lose", "dont": "win"}
		if tot == 12:
			return {"point": 0, "pass": "lose", "dont": "push"}
		return {"point": tot, "pass": "", "dont": ""}
	if tot == cur_point:
		return {"point": 0, "pass": "win", "dont": "lose"}
	if tot == 7:
		return {"point": 0, "pass": "lose", "dont": "win"}
	return {"point": cur_point, "pass": "", "dont": ""}


func _pay(res: Dictionary) -> void:
	for b in bets:
		var out: String = res["pass"] if b.kind == "pass" else res["dont"]
		var amt := int(b.amt)
		var pay := amt * 2 if out == "win" else (amt if out == "push" else 0)
		casino.settle(id, int(b.pid), amt, pay, true)
		if pay > amt:
			note(int(b.pid), "%s wins: +%d chips" % ["PASS" if b.kind == "pass" else "DON'T PASS", pay], false)
	bets.clear()
	sfx("cash", L.at(L.PIT + Vector3(0, 1, 0)), 0.9, 1.0)


func teardown() -> void:
	bets.clear()


func _state() -> Dictionary:
	var bl := {"pass": 0, "dont": 0}
	for b in bets:
		bl[b.kind] = int(bl[b.kind]) + int(b.amt)
	return {"point": point, "msg": msg, "last": last_rolls, "touched": touched, "bets": bl, "flying": roll != null}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])


func my_state(p) -> Dictionary:
	return {"cchip": CHIPS[int(_step.get(p.peer_id, 1))]}


@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	cs = s
	if _board == null:
		return
	var ls: Array = []
	for n in s.get("last", []):
		ls.append(str(n))
	_board.text = "%s\n%s\nlast: %s   touched last: %s\nPASS %d   DON'T %d" % [
		("POINT: %d" % int(s.point)) if int(s.get("point", 0)) > 0 else "COME OUT ROLL", str(s.get("msg", "")),
		" ".join(PackedStringArray(ls)), str(s.get("touched", "")), int(s.bets.pass), int(s.bets.dont)]


## The camera: once the dice leave the shooter's hand, everyone around the pit watches them tumble from
## behind the SHOOTER spot (the throw itself stays on the orbit camera: it's what you aim with); the orbit
## camera comes back as soon as they're read.
func focus_xf(p):
	if not bool(cs.get("flying", false)):
		return null
	var d: Vector3 = p.global_position - L.C
	var lo := pit_lo()
	var hi := pit_hi()
	if d.x < lo.x - 3.0 or d.x > hi.x + 1.5 or d.z < lo.z - 2.5 or d.z > hi.z + 2.5 or d.y > 2.5:
		return null
	return Transform3D(Basis(), L.at(Vector3(lo.x - 1.6, 3.4, L.PIT.z))).looking_at(L.at(Vector3(L.PIT.x + 1.0, 0.2, L.PIT.z)), Vector3.UP)


func panel(p) -> Dictionary:
	var pad := pad_at(p.global_position)
	var h = held_by(p)
	var shooter := on_shooter(p.global_position)
	if pad == "" and not shooter and toy_of(h) != "die":
		return {}
	var pt := int(cs.get("point", 0))
	var card := {"title": "BACKYARD CRAPS", "how": "The shooter throws both dice off the back wall. Come-out 7/11: PASS wins; else roll the POINT again before a 7.",
		"bet": ("POINT %d" % pt if pt > 0 else "Come-out roll") + "    chip %d    riding %d" % [int(casino.me.get("cchip", 25)), riding()]}
	if pad != "" and h == null:
		card.keys = "Bets only on the come-out roll" if pt > 0 or cs.get("flying", false) else "{use} bet %s    {grab} change chip" % ("PASS" if pad == "pass" else "DON'T PASS")
	elif toy_of(h) == "die":
		card.keys = "hold {slap} and throw at the back wall" if shooter else "Throw from the SHOOTER spot"
	else:
		card.keys = "{grab} pick up the dice"
	return card


func prompt(p) -> String:
	var pad := pad_at(p.global_position)
	if pad != "" and held_by(p) == null:
		if int(cs.get("point", 0)) > 0 or cs.get("flying", false):
			return "Bets only on the come-out roll"
		return "{use} bet %s    {grab} change chip" % ("PASS" if pad == "pass" else "DON'T PASS")
	var h = held_by(p)
	if toy_of(h) == "die":
		return "Hold {slap} and throw at the back wall" if on_shooter(p.global_position) else "Throw from the SHOOTER spot"
	if on_shooter(p.global_position):
		return "{grab} pick up the dice"
	return ""
