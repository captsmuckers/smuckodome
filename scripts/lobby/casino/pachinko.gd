extends "res://scripts/lobby/casino/table.gd"
## PEGGY'S PACHINKO (casino.md 3.6): 3 tall upright cabinets at the north end of the slot row.
## Stand in front of one: hold {grab} = auto-fire a ball every 0.5 s (1 chip each), {choose} (stick up /
## down) turns the launch knob, {slap} nudges the cabinet (3 nudges in 10 s = TILT: lights out, 10 s
## lockout, a sad trombone). Side TULIPS pay 5 balls; the centre START pocket opens FEVER: 15 s where
## the tulips stay wide open and every catch pays 15. About 92% back at a good knob setting.
## Network review: the server decides where each ball goes (its own RNG; the knob shifts the odds) and
## sends one small event per ball {cabinet, pocket}; clients animate it bouncing down to that pocket.
## No balls are synced. Slapping SOMEONE ELSE's cabinet only goes clunk: it can't tilt them or scatter their balls.

const N := 3
const FIRE := 0.5
const P_TULIP := 0.185       # at the sweet spot
const P_START := 0.012
const P_FEVER := 0.06        # a catch in FEVER (tulips wide open)
const TULIP_PAY := 5
const FEVER_PAY := 15
const FEVER_TIME := 15.0
const SWEET := 0.68
const TILT_SLAPS := 3
const TILT_TIME := 10.0

var cabs: Array = []         # {"pid", "power", "fire", "fever", "tilt", "slaps": [times], "scatter"}
var _rng := RandomNumberGenerator.new()
var _now := 0.0
var _out: Array = []         # balls to send: [cab, pocket, power]
var _send_t := 0.0
var st := {"balls": 0, "tulips": 0, "starts": 0, "fever_catches": 0, "tilts": 0}

# client
var _balls: Array = []       # [cab, pocket, t, power, seed]
var _mm: MultiMeshInstance3D = null
var _cab_l: Array = []
var cs := {}


func _init() -> void:
	id = "pachinko"
	steps = [1]
	limit = 40


static func cab_pos(i: int) -> Vector3:
	return L.at(Vector3(L.SLOT_X - 0.2, 0, L.PACH_Z[i]))


static func spot(i: int) -> Vector3:
	return cab_pos(i) + Vector3(1.2, 0, 0)


func cab_at(pos: Vector3) -> int:
	for i in N:
		var d := pos - spot(i)
		if absf(d.x) < 0.7 and absf(d.z) < 0.75 and d.y < 2.0:
			return i
	return -1


## How good the knob setting is (1 at the sweet spot, 0.6 at the ends).
static func knob(power: float) -> float:
	return clampf(1.0 - absf(power - SWEET) * 0.9, 0.55, 1.0)


## Where one ball ends up: "out", "tulip", "start" (or "fever" = a catch during FEVER).
func drop(power: float, fever: bool) -> String:
	var q := knob(power)
	var r := _rng.randf()
	if fever:
		return "fever" if r < P_FEVER * (0.8 + 0.2 * q) else "out"
	if r < P_START * q:
		return "start"
	if r < P_START * q + P_TULIP * q:
		return "tulip"
	return "out"


func build() -> void:
	for i in N:
		cabs.append({"pid": 0, "power": 0.5, "fire": 0.0, "fever": 0.0, "tilt": 0.0, "slaps": [], "scatter": 0})
		Build.collider(self, Vector3(0.7, 2.6, 1.3), cab_pos(i) + Vector3(0, 1.3, 0))
		L.visual(self, "pachinko", Transform3D(Basis(), cab_pos(i)), _look.bind(i))
		Build.box(self, Vector3(0.9, 0.015, 1.1), spot(i) + Vector3(0, 0.008, 0), Color(0.3, 0.25, 0.4), Vector3.ZERO, false)
		if not Net.dedicated:
			var l := Build.label(self, "", cab_pos(i) + Vector3(0.4, 2.45, 0), 24, Color(1, 0.9, 0.5), false)
			l.rotation_degrees.y = 90
			l.pixel_size = 0.004
			_cab_l.append(l)
	if not Net.dedicated:
		_mm = MultiMeshInstance3D.new()
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		var sm := SphereMesh.new()
		sm.radius = 0.03
		sm.height = 0.06
		mm.mesh = sm
		mm.instance_count = 48
		mm.visible_instance_count = 0
		_mm.multimesh = mm
		_mm.material_override = Build.mat(Color(0.85, 0.85, 0.9))
		add_child(_mm)
	key_hint("PACHINKO: hold {grab} to fire, {choose} power, {slap} nudge", L.at(Vector3(L.SLOT_X + 2.4, 2.0, L.PACH_Z[1])), 6.0)


## Placeholder cabinet (Layout.MODELS["pachinko"]): origin on the floor, glass facing +X. The ball board
## is the plane x = +0.36, 0.6..2.3 m up, 1.0 m wide (clients draw balls there).
func _look(root: Node3D, i: int) -> void:
	var col: Color = [Color(1, 0.5, 0.7), Color(0.5, 0.8, 1), Color(1, 0.85, 0.4)][i]
	Build.box(root, Vector3(0.7, 2.6, 1.3), Vector3(0, 1.3, 0), col.darkened(0.3), Vector3.ZERO, false)
	Build.box(root, Vector3(0.04, 1.8, 1.1), Vector3(0.34, 1.45, 0), Color(0.95, 0.95, 0.98), Vector3.ZERO, false)
	for row in 8:
		for k in 7:
			var z := -0.45 + k * 0.15 + (0.075 if row % 2 else 0.0)
			Build.box(root, Vector3(0.03, 0.02, 0.02), Vector3(0.37, 2.2 - row * 0.2, z), L.BRASS, Vector3.ZERO, false)
	L.glow(root, Vector3(0.03, 0.08, 0.14), Vector3(0.37, 0.95, -0.35), Color(1, 0.4, 0.6), 2.0)   # tulips
	L.glow(root, Vector3(0.03, 0.08, 0.14), Vector3(0.37, 0.95, 0.35), Color(1, 0.4, 0.6), 2.0)
	L.glow(root, Vector3(0.03, 0.1, 0.16), Vector3(0.37, 0.8, 0.0), Color(0.4, 1, 0.6), 2.0)   # start pocket
	Build.cyl(root, 0.07, 0.06, Vector3(0.38, 0.55, 0.42), Color(0.2, 0.2, 0.22), Vector3(0, 0, 90), false)   # the knob


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


func betting_open() -> bool:
	return true


func in_range(p) -> bool:
	var seat: Array = casino.seat_of(p)
	return not seat.is_empty() and seat[0] == id and float(cabs[int(seat[1])].tilt) <= 0.0


func legal(kind: String) -> bool:
	return kind.is_valid_int() and int(kind) >= 0 and int(kind) < N


func on_bet(pid: int, kind: String, _amount: int) -> void:
	var i := int(kind)
	var c: Dictionary = cabs[i]
	var fever := float(c.fever) > 0.0
	var r := drop(float(c.power), fever)
	if int(c.scatter) > 0:
		c.scatter = int(c.scatter) - 1
		r = "out"
	st.balls += 1
	var pay := 0
	match r:
		"tulip":
			pay = TULIP_PAY
			st.tulips += 1
		"fever":
			pay = FEVER_PAY
			st.fever_catches += 1
		"start":
			st.starts += 1
			c.fever = FEVER_TIME
			sfx("jingle", cab_pos(i) + Vector3(0.4, 1.5, 0), 1.0, 1.1)
			note(pid, "FEVER! 15 seconds of wide-open tulips", true)
	casino.settle(id, pid, 1, pay, false)
	_out.append([i, r, snappedf(float(c.power), 0.01)])


func tick(dt: float) -> void:
	_now += dt
	for i in N:
		var c: Dictionary = cabs[i]
		c.fever = maxf(0.0, float(c.fever) - dt)
		c.tilt = maxf(0.0, float(c.tilt) - dt)
		c.fire = maxf(0.0, float(c.fire) - dt)
		c.pid = 0
	for p in inside_players():
		var pid: int = p.peer_id
		var seat: Array = casino.seat_of(p)
		if seat.is_empty():
			var j := cab_at(p.global_position)
			if j >= 0 and p.grab_target == null:
				if (pressed(pid) & 8) and casino.seated_in(id, j) == null:
					casino.sit(p, id, j, Transform3D(Basis.looking_at(Vector3(-1, 0, 0), Vector3.UP), spot(j) + Vector3(0, 0.9, 0)))
				elif pressed(pid) & 4:
					nudge(pid, j)   # someone else's cabinet
			continue
		if seat[0] != id:
			continue
		var i := int(seat[1])
		var c: Dictionary = cabs[i]
		c.pid = pid
		var inp: Dictionary = game.inputs.get(pid, {})
		var stick: Vector2 = inp.get("r", inp.get("m", Vector2.ZERO))
		if absf(stick.y) > 0.3:
			c.power = clampf(float(c.power) - stick.y * dt * 0.6, 0.0, 1.0)
			if Engine.get_physics_frames() % 10 == 0:
				_sync()
		if (buttons(pid) & 2) and float(c.fire) <= 0.0 and float(c.tilt) <= 0.0:
			c.fire = FIRE
			var err: String = casino.try_bet(pid, id, str(i), 1)
			if err == "balance":
				note(pid, "Out of chips", false)
				casino.pity_check(pid)
		if pressed(pid) & 4:
			nudge(pid, i)
	_send_t -= dt
	if not _out.is_empty() and _send_t <= 0.0:
		_send_t = 0.25
		bcast("_c_balls", [_out.duplicate()])
		_out.clear()
		_sync()


## A slap on a cabinet: shakes the balls (cosmetic); 3 in 10 s on your own = TILT. On someone else's:
## nothing but the clunk (0.9.2 let it tilt them or scatter their FEVER balls).
func nudge(pid: int, i: int) -> void:
	var c: Dictionary = cabs[i]
	sfx("clunk", cab_pos(i) + Vector3(0.4, 1.2, 0), 0.9, 1.2)
	if int(c.pid) != pid:
		return   # someone else's cabinet: a clunk, nothing else (players can't touch other people's bets)
	var sl: Array = (c.slaps as Array).filter(func(x): return _now - float(x) < 10.0)
	sl.append(_now)
	c.slaps = sl
	if sl.size() >= TILT_SLAPS:
		c.slaps = []
		c.tilt = TILT_TIME
		c.fever = 0.0
		st.tilts += 1
		sfx("trombone", cab_pos(i) + Vector3(0.4, 1.5, 0), 1.0, 1.0)
		note(pid, "TILT! (10 s)", true)
	_sync()


var _cabs_sent: Array = []
func _sync(force := false) -> void:
	var s: Array = []
	for c in cabs:
		s.append([ceili(float(c.fever)), ceili(float(c.tilt)), snappedf(float(c.power), 0.05)])
	if s == _cabs_sent and not force:
		return
	_cabs_sent = s
	bcast("_c_cabs", [s])


func on_join(pid: int) -> void:
	_sync(true)


## Labs: n balls at the sweet spot, auto-fire timing (a FEVER lasts FEVER_TIME / FIRE balls).
func lab_rtp(n: int) -> Dictionary:
	_rng.seed = 2024
	var cost := 0
	var back := 0
	var fever_left := 0
	for k in n:
		cost += 1
		var r := drop(SWEET, fever_left > 0)
		if fever_left > 0:
			fever_left -= 1
		match r:
			"tulip": back += TULIP_PAY
			"fever": back += FEVER_PAY
			"start": fever_left = int(FEVER_TIME / FIRE)
	var rtp := float(back) / cost
	return {"rtp": snappedf(rtp, 0.001), "ok": absf(rtp - 0.92) < 0.03}


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "unreliable")
func _c_balls(lst: Array) -> void:
	for b in lst:
		if _balls.size() < 48:
			_balls.append([int(b[0]), str(b[1]), 0.0, float(b[2]), randf()])


@rpc("authority", "call_remote", "reliable")
func _c_cabs(s: Array) -> void:
	cs = {"cabs": s}


## A ball's spot at time t (0..1.4 s) of its fall to `pocket` (board plane, cabinet-local z and y).
static func path(pocket: String, t: float, seed_v: float) -> Vector2:
	var u := clampf(t / 1.4, 0.0, 1.0)
	var end_z: float = {"tulip": -0.35 if seed_v < 0.5 else 0.35, "fever": -0.35 if seed_v < 0.5 else 0.35, "start": 0.0}.get(pocket, (seed_v - 0.5) * 0.9)
	var z := lerpf((seed_v - 0.5) * 0.6, float(end_z), u) + sin(u * 22.0 + seed_v * 9.0) * 0.08 * (1.0 - u)
	var y := lerpf(2.25, 0.8 if pocket != "out" else 0.62, u * u)
	return Vector2(z, y)


func _process(dt: float) -> void:
	if _mm == null:
		return
	var mm := _mm.multimesh
	var k := 0
	for b in _balls:
		b[2] = float(b[2]) + dt
	_balls = _balls.filter(func(b): return float(b[2]) < 1.5)
	for b in _balls:
		var pz := path(str(b[1]), float(b[2]), float(b[4]))
		mm.set_instance_transform(k, Transform3D(Basis(), cab_pos(int(b[0])) + Vector3(0.39, pz.y, pz.x)))
		k += 1
	mm.visible_instance_count = k
	var cl: Array = cs.get("cabs", [])
	for i in mini(_cab_l.size(), cl.size()):
		var c: Array = cl[i]
		(_cab_l[i] as Label3D).text = ("TILT %d" % int(c[1])) if int(c[1]) > 0 else (("FEVER %d!" % int(c[0])) if int(c[0]) > 0 else "PEGGY'S")


func prompt(p) -> String:
	if cab_at(p.global_position) >= 0 and held_by(p) == null:
		return "{use} play pachinko"
	return ""


func seat_prompt(_p) -> String:
	var s: Array = casino.me.get("seat", [])
	var cl: Array = cs.get("cabs", [])
	var i: int = int(s[1]) if s.size() > 1 else 0
	var pw := float(cl[i][2]) if i < cl.size() else 0.5
	return "hold {grab} to fire (1 chip a ball)    {choose} power %d%%    {slap} nudge    {use} stand up" % int(pw * 100)
