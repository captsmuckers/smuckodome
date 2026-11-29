extends "res://scripts/lobby/casino/table.gd"
## BACKYARD CRAPS (casino.md 3.3): a felt pit with a padded back wall and two oversized fuzzy dice, played
## from two button consoles on the north rail (machine buttons, casino/buttons.gd; 2026-11-29, the owner: "I
## want the casino machines/games to have interactive buttons. I don't want to walk into some space on the
## floor"). Each console: the bet keypad (10 to 100) with its LED, PASS (with the shooter), DON'T PASS
## (against), ROLL, and the table's LED (the point, the last roll, who's shooting). Bets only on the come-out.
##   come-out: 7 / 11 = PASS wins; 2 / 3 = DON'T wins; 12 = PASS loses, DON'T pushes; else = the POINT
##   point:    the point again = PASS wins; a 7 first = seven out, DON'T wins
## ROLL: whoever presses it on the come-out is the SHOOTER and keeps the dice until they seven out (or walk
## away from the consoles); Cousin Dale's tray at the west end throws both dice hard at the padded back wall:
## real Jolt dice, a random speed, spread and spin from the server, now and then far too hard (more when
## drunk: Dale fetches them). A roll counts only if the dice left at 3 m/s or more, hit the back wall and each
## turned a full 360 degrees; then the server reads the up faces once both are still (or after 4 s). A cocked
## die (no face within 15 deg of up) = NO ROLL. The dice can't be picked up; once thrown, anything that knocks
## them still counts (the board says who touched them last).

const MIN_BET := 10
const MAX_BET := 100
const START_BET := 25
const ROLL_SPEED := [7.2, 8.6]  # m/s out of the tray (a hard throw at the back wall)
const WILD := 0.03             # a throw that sails off the table (drunk: WILD_DRUNK)
const WILD_DRUNK := 0.25
const SHOOTER_REACH := 4.5     # the shooter walking further than this from the consoles gives up the dice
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
var shooter := 0              # pid with the dice (0 = anyone's)
var _con_of := {}             # pid -> the console they last pressed (their LED)
var led := "COME OUT"         # the table LED's text
var _rng := RandomNumberGenerator.new()
var _dirty := true
var _refresh := 0.0
var st := {"throws": 0, "rolls": 0, "no_roll": 0, "off": 0, "cocked": 0, "placed": 0, "totals": {}, "wild": 0}

# client
var cs := {}
var _board: Label3D = null
var _puck: Label3D = null
var kps: Array = []           # every peer: each console's bet keypad
var leds: Array = []          # each console's table LED (a display-only keypad)


func _init() -> void:
	id = "craps"
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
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


## Where the dice leave Dale's tray (the west end of the pit), world space.
static func launch_pos(k: int) -> Vector3:
	return L.at(Vector3(pit_lo().x + 0.35, 1.15, L.PIT.z - 0.2 + k * 0.4))


# ------------------------------------------------------------------ the consoles (north rail, facing north)
const CONS := 2
const CON_X := [4.6, 7.4]
const TILT := 32.0
const CON_W := 1.34
const CON_D := 0.46


static func con_c(i: int) -> Vector3:
	return L.at(Vector3(CON_X[i], 0.98, pit_lo().z - 0.47))


static func desk_n() -> Vector3:
	return Vector3(0, cos(deg_to_rad(TILT)), -sin(deg_to_rad(TILT)))


static func desk_d() -> Vector3:   # along the desk, toward the player (north)
	return Vector3(0, -sin(deg_to_rad(TILT)), -cos(deg_to_rad(TILT)))


## A point on console i: u toward the player, a across (+ = the player's right, facing the pit = -X).
static func on_desk(i: int, u: float, a: float) -> Vector3:
	return con_c(i) + desk_d() * u + Vector3(-a, 0, 0)


## Where you stand to use console i.
static func con_spot(i: int) -> Vector3:
	return Vector3(con_c(i).x, L.C.y, con_c(i).z - 0.75)


## The floor in front of a console, or -1 (casino_layout).
static func at_console(pos: Vector3) -> int:
	for i in CONS:
		var d := pos - con_spot(i)
		if absf(d.x) < 0.6 and d.z > -0.5 and d.z < 0.3 and d.y < 2.0:
			return i
	return -1


## Button ids: "c<i>.<key>" (keypad), "c<i>.pass", "c<i>.dont", "c<i>.roll".
static func _split(bid: String) -> Array:
	var dot := bid.find(".")
	if not bid.begins_with("c") or dot < 2 or not bid.substr(1, dot - 1).is_valid_int():
		return [-1, ""]
	return [int(bid.substr(1, dot - 1)), bid.substr(dot + 1)]


func _console(i: int) -> void:
	var n := desk_n()
	var d := desk_d()
	var across := Vector3(-1, 0, 0)
	var pre := "c%d." % i
	Build.collider(self, Vector3(CON_W, 0.8, 0.34), Vector3(con_c(i).x, L.C.y + 0.42, con_c(i).z + 0.04))
	var kp := Keypad.new(btn, self, pre, MIN_BET, MAX_BET, START_BET)
	kps.append(kp)
	kp.build_keys(self, on_desk(i, -0.12, -0.58) + n * 0.002, across, d, n, 0.066, 0.076)
	kp.build_presets(self, on_desk(i, -0.12, -0.335), across, d, n, 0.064, 0.076)
	kp.build_led(self, on_desk(i, -0.1, -0.165) + n * 0.001, -d, n, 0.17, 0.13)
	var lk := Keypad.new(btn, self, pre + "t.", 0, 0, 0)
	leds.append(lk)
	lk.build_led(self, on_desk(i, 0.075, -0.165) + n * 0.001, -d, n, 0.17, 0.13)
	if lk.lim != null:
		lk.lim.text = "THE TABLE"
	btn.add(self, pre + "pass", self, Buttons.face(on_desk(i, -0.1, 0.08), n, -d), {"glyph": "PASS", "label": "BET ON PASS",
		"color": Color(0.3, 0.8, 0.35), "size": Vector3(0.2, 0.045, 0.13), "glyph_h": 0.05})
	btn.add(self, pre + "dont", self, Buttons.face(on_desk(i, -0.1, 0.32), n, -d), {"glyph": "DON'T\nPASS", "label": "BET ON DON'T PASS",
		"color": Color(0.9, 0.25, 0.2), "size": Vector3(0.2, 0.045, 0.13), "glyph_h": 0.034})
	btn.add(self, pre + "roll", self, Buttons.face(on_desk(i, 0.09, 0.2), n, -d), {"glyph": "ROLL", "label": "ROLL THE DICE",
		"color": Color(1.0, 0.95, 0.9), "size": Vector3(0.44, 0.05, 0.12), "glyph_h": 0.06, "ink": Color(0.8, 0.1, 0.15)})
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(CON_W, 0.05, CON_D)
	top.mesh = bm
	top.material_override = Build.mat(Color(0.45, 0.15, 0.12).darkened(0.2))
	top.transform = Buttons.face(con_c(i) - n * 0.025, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(CON_W + 0.02, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_desk(i, CON_D * 0.5, 0.0) - n * 0.012, n, -d)
	add_child(trim)
	Build.box(self, Vector3(CON_W - 0.04, 0.8, 0.3), Vector3(con_c(i).x, L.C.y + 0.4, con_c(i).z + 0.04), Color(0.35, 0.12, 0.1), Vector3.ZERO, false)
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	for t in [["PAYS 1:1 · WITH THE SHOOTER", 0.08], ["PAYS 1:1 · 12 PUSHES", 0.32]]:
		var l := Label3D.new()
		l.text = t[0]
		l.font_size = 40
		l.pixel_size = 0.0145 / 40.0
		l.modulate = Color(1, 0.9, 0.6)
		l.outline_size = 6
		l.outline_modulate = Color(0.1, 0.05, 0.03)
		l.double_sided = false
		l.transform = Buttons.face(on_desk(i, -0.19, float(t[1])) + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
		add_child(l)
	var head := Label3D.new()
	head.text = "BETS ON THE COME-OUT ROLL ONLY"
	head.font_size = 40
	head.pixel_size = 0.016 / 40.0
	head.modulate = Color(1, 0.95, 0.75)
	head.outline_size = 6
	head.outline_modulate = Color(0.1, 0.05, 0.03)
	head.double_sided = false
	head.transform = Buttons.face(on_desk(i, 0.17, 0.2) + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
	add_child(head)


static func tray_pos(k: int) -> Vector3:
	return L.at(Vector3(pit_lo().x - 0.45, 0.95 + DIE * 0.5 + 0.02, pit_hi().z - 0.3 - k * 0.4))


func build() -> void:
	var lo := pit_lo()
	var hi := pit_hi()
	var c := L.PIT
	Build.box(self, Vector3(L.PIT_SIZE.x, 0.03, L.PIT_SIZE.y), L.at(c + Vector3(0, 0.015, 0)), L.FELT, Vector3.ZERO, false)
	Build.paint(self, "BACKYARD CRAPS", L.at(c + Vector3(-0.6, 0.035, 0.3)), 70, Color(1, 0.95, 0.75), 180.0)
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
	# Dale's dice tray at the west end (ROLL throws from here), the consoles on the north rail
	Build.box(self, Vector3(0.5, 0.95, 0.9), L.at(Vector3(lo.x - 0.45, 0.475, hi.z - 0.5)), Color(0.32, 0.2, 0.12))
	for i in CONS:
		_console(i)
	if not Net.dedicated:   # the POINT puck on the felt (OFF on the come-out)
		Build.cyl(self, 0.22, 0.05, L.at(Vector3(c.x + 1.6, 0.055, lo.z + 0.6)), Color(0.12, 0.12, 0.12), Vector3.ZERO, false)
		_puck = Build.label(self, "OFF", L.at(Vector3(c.x + 1.6, 0.085, lo.z + 0.6)), 48, Color(1, 1, 1), false)
		_puck.rotation_degrees.x = -90
		_puck.pixel_size = 0.004
		_puck.outline_size = 0
	# Cousin Dale with his hook stick
	L.npc(self, "character-male-d", L.at(Vector3(hi.x + 0.9, 0, lo.z - 0.6)), -120.0)
	Build.hint(self, "COUSIN DALE", L.at(Vector3(hi.x + 0.9, 2.1, lo.z - 0.6)), 18, Color(1, 0.85, 0.7), 6.0)
	if not Net.dedicated:
		_board = Build.label(self, "", L.at(Vector3(c.x + 0.8, 2.6, c.z)), 28, Color(1, 0.95, 0.8))
		_board.pixel_size = 0.006
	key_hint("CRAPS: aim at a button on a console, {grab} to press it", L.at(Vector3(c.x, 2.0, lo.z - 0.2)), 6.0)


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
	return {"toy": "die", "name": "fuzzy die", "parts": parts, "nograb": true, "mass": 1.2, "bounce": 0.35, "friction": 0.6, "fragility": 0.0, "damp": 0.1, "adamp": 0.5}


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
	for i in CONS:
		if p.global_position.distance_to(con_c(i)) <= Buttons.REACH + 0.3:
			return true
	return false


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
	sfx("clink", L.at(L.PIT), 0.7, 1.2)


## Machine buttons.
func button_enabled(pid: int, bid: String) -> bool:
	var sp := _split(bid)
	if sp[0] < 0 or sp[0] >= CONS:
		return false
	if kps[sp[0]].handles(bid):
		return true
	match str(sp[1]):
		"pass", "dont":
			return betting_open()
		"roll":
			return roll == null and (shooter == 0 or shooter == pid)
	return false


func on_button(pid: int, bid: String) -> void:
	var sp := _split(bid)
	var i: int = sp[0]
	var kp = kps[i]
	_con_of[pid] = i
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	match str(sp[1]):
		"roll":
			throw_dice(pid)
		"pass", "dont":
			if not kp.ok(pid, chips(pid)):
				kp.flash(pid, "NOT ENOUGH CHIPS" if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET else "BET %d-%d" % [MIN_BET, MAX_BET])
				if kp.value(pid) > chips(pid):
					casino.pity_check(pid)
				return
			var err: String = casino.try_bet(pid, id, str(sp[1]), kp.value(pid))
			kp.used(pid)
			if err == "closed":
				kp.flash(pid, "COME-OUT ONLY")
			elif err == "limit":
				kp.flash(pid, "LIMIT %d" % limit)
			elif err == "balance":
				kp.flash(pid, "NOT ENOUGH CHIPS")
				casino.pity_check(pid)


## ROLL: Dale's tray throws both dice hard at the back wall (real physics from here on). The presser is the
## shooter until they seven out.
func throw_dice(pid: int) -> void:
	var ds := _dice()
	if ds.size() < 2 or roll != null:
		return
	shooter = pid
	var drunk: bool = casino.bar != null and casino.bar.level_of(pid) >= 2
	var wild := _rng.randf() < (WILD_DRUNK if drunk else WILD)
	var speed := _rng.randf_range(ROLL_SPEED[0], ROLL_SPEED[1]) * (1.9 if wild else 1.0)
	var dir := Vector3(1.0, 0.36 if not wild else 0.7, _rng.randf_range(-0.12, 0.12)).normalized()
	_home_t = -1.0
	for k in 2:
		var e = ds[k]
		drop_all(e)
		e.freeze = false
		e.set_meta("nograb", true)
		var b := Basis.from_euler(Vector3(_rng.randf() * TAU, _rng.randf() * TAU, _rng.randf() * TAU))
		e.global_transform = Transform3D(b, launch_pos(k))
		e.linear_velocity = dir.rotated(Vector3.UP, _rng.randf_range(-0.05, 0.05)) * speed * _rng.randf_range(0.95, 1.05)
		var spin := Vector3(_rng.randf_range(-1, 1), _rng.randf_range(-0.4, 0.4), _rng.randf_range(-1, 1))
		e.angular_velocity = spin.normalized() * _rng.randf_range(18.0, 26.0)
		if e.get("last_v") != null:
			e.last_v = e.linear_velocity
		e.set_meta("last_toucher", pid)
		e.set_meta("idle", 0.0)
	_held_by.clear()
	st.throws += 1
	if wild:
		st.wild += 1
	touched = mode.pname_of(pid)
	roll = {"by": pid, "t": 0.0, "speed": speed, "rot": [0.0, 0.0], "wall": false, "still": 0.0, "shooter": true}
	led = "ROLLING..."
	sfx("dice", launch_pos(0), 0.6, 1.3)
	_dirty = true


func tick(dt: float) -> void:
	if shooter != 0:   # the shooter left (or walked away from the consoles): the dice are anyone's
		var p = game.players_by_peer.get(shooter)
		var near := false
		if p != null and is_instance_valid(p):
			for i in CONS:
				near = near or p.global_position.distance_to(con_c(i)) <= SHOOTER_REACH
		if not near and roll == null:
			shooter = 0
			_dirty = true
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
		b.linear_velocity = v.rotated(Vector3.UP, _rng.randf_range(-0.12, 0.12)) * _rng.randf_range(0.92, 1.05)
		b.set_meta("last_toucher", pid)
	var thrown := v.length() >= MIN_SPEED * 0.5
	if not thrown:
		st.placed += 1
		_home_t = 3.0   # set down: never counts; Dale tidies up
		return
	# A good tumble out of the hand (physics does the rest)
	for e in [a, b]:
		e.angular_velocity = Vector3(_rng.randf_range(-14, 14), _rng.randf_range(-6, 6), _rng.randf_range(-14, 14))
	st.throws += 1
	roll = {"by": pid, "t": 0.0, "speed": v.length(), "rot": [0.0, 0.0], "wall": false, "still": 0.0, "shooter": false}   # (only ROLL counts)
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
		var why := "NO ROLL: only ROLL counts" if not roll.shooter else ("NO ROLL: hit the back wall" if not roll.wall else "NO ROLL: throw harder")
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
	led = "OFF THE TABLE" if why.begins_with("DICE OFF") else ("COCKED DIE" if why.begins_with("COCKED") else "NO ROLL")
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
		e.set_meta("nograb", true)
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
	if res.pass == "":
		led = "%d\nPOINT IS %d" % [tot, res.point] if point == 0 else "%d\nPOINT %d" % [tot, point]
	elif res.pass == "win":
		led = "%d\nPASS WINS" % tot
	else:
		led = "%d\n%s" % [tot, "SEVEN OUT" if point != 0 else "CRAPS"]
	if point != 0 and res.pass == "lose":
		shooter = 0   # seven out: the dice pass on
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
		var kp = kps[int(_con_of.get(int(b.pid), 0))]
		if pay > amt:
			kp.flash(int(b.pid), "WIN +%s" % Chips.fmt(pay), Color(0.5, 1.0, 0.45), 4.0)
		elif pay == amt:
			kp.flash(int(b.pid), "PUSH", Color(1, 0.9, 0.5), 3.0)
		else:
			kp.flash(int(b.pid), "LOSE %s" % Chips.fmt(amt), Color(1, 0.4, 0.35), 3.0)
	bets.clear()
	sfx("cash", L.at(L.PIT + Vector3(0, 1, 0)), 0.9, 1.0)


func teardown() -> void:
	bets.clear()


func _state() -> Dictionary:
	var bl := {"pass": 0, "dont": 0}
	for b in bets:
		bl[b.kind] = int(bl[b.kind]) + int(b.amt)
	return {"point": point, "msg": msg, "last": last_rolls, "touched": touched, "bets": bl, "flying": roll != null, "led": led,
		"sh": shooter, "shn": mode.pname_of(shooter) if shooter != 0 else ""}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])


func my_state(p) -> Dictionary:
	var mine := {}
	for b in bets:
		if int(b.pid) == p.peer_id:
			mine[str(b.kind)] = int(mine.get(str(b.kind), 0)) + int(b.amt)
	return {"craps_mine": mine}


@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	cs = s
	if _board == null:
		return
	var ls: Array = []
	for n in s.get("last", []):
		ls.append(str(n))
	_board.text = "%s\n%s\nlast: %s   touched last: %s\nPASS %d   DON'T %d%s" % [
		("POINT: %d" % int(s.point)) if int(s.get("point", 0)) > 0 else "COME OUT ROLL", str(s.get("msg", "")),
		" ".join(PackedStringArray(ls)), str(s.get("touched", "")), int(s.bets.pass), int(s.bets.dont),
		("\nSHOOTER: %s" % s.shn) if str(s.get("shn", "")) != "" else ""]
	if _puck != null:
		_puck.text = str(int(s.point)) if int(s.get("point", 0)) > 0 else "OFF"
		_puck.modulate = Color(1, 1, 1) if int(s.get("point", 0)) > 0 else Color(0.6, 0.6, 0.6)


func _me_id() -> int:
	return multiplayer.get_unique_id() if multiplayer.has_multiplayer_peer() else 1


## The table LED on each console: the point, the last roll, who's shooting; my bets under it.
func _process(_dt: float) -> void:
	if leds.is_empty() or Net.dedicated:
		return
	var txt := str(cs.get("led", "COME OUT"))
	var mine: Dictionary = casino.me.get("craps_mine", {})
	var col := Color(1, 0.85, 0.3)
	if txt.contains("WINS"):
		col = Color(0.5, 1, 0.45)
	elif txt.contains("SEVEN OUT") or txt.contains("CRAPS") or txt.contains("NO ROLL") or txt.contains("OFF") or txt.contains("COCKED"):
		col = Color(1, 0.45, 0.35)
	if not txt.contains("\n"):
		if not mine.is_empty():
			txt += "\n" + ("PASS %d" % int(mine["pass"]) if mine.has("pass") else "") + (" DP %d" % int(mine["dont"]) if mine.has("dont") else "")
		elif int(cs.get("sh", 0)) != 0 and not bool(cs.get("flying", false)):
			txt += "\n" + ("YOU SHOOT" if int(cs.sh) == _me_id() else str(cs.get("shn", "")).to_upper().substr(0, 10))
	for lk in leds:
		lk.status = txt.strip_edges()
		lk.status_col = col
		lk.redraw(0)


## The camera: once the dice are thrown, whoever is playing at the consoles watches them tumble from behind Dale's
## tray; between rolls, after your first press at a console, it's at your eyes over that console (the pit
## beyond it; you aim at the buttons). Walking away gives the orbit camera back.
func focus_xf(p):
	var d: Vector3 = p.global_position - L.C
	var lo := pit_lo()
	var hi := pit_hi()
	if bool(cs.get("flying", false)) and btn.engaged(id, 2.5) and not (d.x < lo.x - 3.0 or d.x > hi.x + 1.5 or d.z < lo.z - 2.5 or d.z > hi.z + 2.5 or d.y > 2.5):
		return Transform3D(Basis(), L.at(Vector3(lo.x - 1.6, 3.4, L.PIT.z))).looking_at(L.at(Vector3(L.PIT.x + 1.0, 0.2, L.PIT.z)), Vector3.UP)
	if not btn.engaged(id):
		return null
	var i: int = _split(str(btn.last_press.bid))[0]
	if i < 0 or i >= CONS:
		return null
	var c := con_c(i)
	return {"xf": Transform3D(Basis(), c + Vector3(0, 1.2, -1.05)).looking_at(c + Vector3(0, -0.35, 0.9), Vector3.UP), "key": i}


## Client: lit = I can press it now.
func button_lit(bid: String) -> bool:
	var sp := _split(bid)
	if sp[0] < 0:
		return false
	if kps[sp[0]].handles(bid):
		return true
	var flying := bool(cs.get("flying", false))
	match str(sp[1]):
		"pass", "dont":
			return int(cs.get("point", 0)) == 0 and not flying
		"roll":
			return not flying and int(cs.get("sh", 0)) in [0, _me_id()]
	return true


## (No card, no prompt line: the consoles' LEDs, the puck and the board say it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
