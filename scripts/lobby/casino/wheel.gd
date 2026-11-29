extends "res://scripts/lobby/casino/table.gd"
## THE BIG SPIN (casino.md 3.4): an upright carnival money wheel on the east wall. 7 floor pads, one per
## symbol: stand on one and press {use} to bet 25 on it. Anyone can be the spinner: stand on the SPIN
## spot and hold {slap} (the wind-up sets the speed), let go to spin. The server adds a random 0-35% on
## top, so nobody can aim it. The wheel is a 1D sim (angle, speed, constant friction) sent as one event
## {start angle, speed}; every client plays the same spin exactly, and the server already knows the
## segment it stops on.
## Segments (54): 1x 24, 2x 13, 5x 7, 10x 4, 20x 2, SMUCK 40x 1, GRANDMA 10x + a drink for everyone at the
## wheel 3. "Nx" pays N to 1.

const SEGS := [["1x", 1, 24, Color(0.95, 0.95, 0.9)], ["2x", 2, 13, Color(0.4, 0.7, 1.0)], ["5x", 5, 7, Color(1.0, 0.6, 0.25)],
	["10x", 10, 4, Color(0.6, 0.9, 0.4)], ["20x", 20, 2, Color(0.85, 0.5, 1.0)], ["SMUCK", 40, 1, Color(1.0, 0.3, 0.6)],
	["GRANDMA", 10, 3, Color(1.0, 0.85, 0.3)]]
const FRICTION := 1.1         # rad/s^2
const SPEED_MIN := 4.0
const SPEED_MAX := 11.0
const CHARGE := 1.0           # seconds of wind-up for full power
const BET := 25
const SHOW := 4.0

var layout: Array = []        # segment index for each of the 54 slots round the wheel
var bets: Array = []          # {"pid", "seg", "amt"}
var phase := "bets"           # bets -> spin -> show
var timer := 0.0
var angle := 0.0
var spin_speed := 0.0
var result := -1
var spinner := 0
var _charge := {}
var _rng := RandomNumberGenerator.new()
var _dirty := true
var _refresh := 0.0
var st := {"spins": 0, "grandma": 0}

# client
var cs := {}
var _disc: Node3D = null
var _c_t := -1.0
var _c_a0 := 0.0
var _c_w0 := 0.0
var _c_a := 0.0
var _board: Label3D = null
var _last_tick := 0


func _init() -> void:
	id = "spin"
	steps = [BET]
	limit = 500
	# Spread the segments round the wheel deterministically (same order on every peer)
	var pool: Array = []
	for i in SEGS.size():
		for k in int(SEGS[i][2]):
			pool.append(i)
	var n := pool.size()
	var placed := []
	placed.resize(n)
	placed.fill(-1)
	var order := range(SEGS.size())
	order.reverse()   # rarest first, spaced evenly
	for si in order:
		var cnt := int(SEGS[si][2])
		for k in cnt:
			var at := int(round(float(k) * n / cnt + si * 3)) % n
			while placed[at] != -1:
				at = (at + 1) % n
			placed[at] = si
	layout = placed


static func slots() -> int:
	var n := 0
	for s in SEGS:
		n += int(s[2])
	return n


## Which segment is at the flapper (top) for a wheel angle.
func seg_at(a: float) -> int:
	var n := layout.size()
	var k := int(floor(fposmod(a, TAU) / TAU * n)) % n
	return layout[k]


static func stop_angle(a0: float, w0: float) -> float:
	return a0 + w0 * w0 / (2.0 * FRICTION)


static func pad_pos(i: int) -> Vector3:
	return L.at(Vector3(12.55, 0, L.SPIN.z - 2.1 + i * 0.8))


static func spin_spot() -> Vector3:
	return L.at(Vector3(13.9, 0, L.SPIN.z + 2.5))


func pad_at(pos: Vector3) -> int:
	for i in SEGS.size():
		var d := pos - pad_pos(i)
		if absf(d.x) < 0.55 and absf(d.z) < 0.4 and d.y < 2.0:
			return i
	return -1


static func on_spot(pos: Vector3) -> bool:
	var d := pos - spin_spot()
	return absf(d.x) < 0.6 and absf(d.z) < 0.6 and d.y < 2.0


func build() -> void:
	for i in SEGS.size():
		var s: Array = SEGS[i]
		Build.box(self, Vector3(1.0, 0.02, 0.72), pad_pos(i) + Vector3(0, 0.012, 0), (s[3] as Color).darkened(0.3), Vector3.ZERO, false)
		Build.paint(self, str(s[0]), pad_pos(i) + Vector3(0, 0.025, 0), 40, Color(1, 1, 0.95), -90.0)
	Build.box(self, Vector3(1.0, 0.02, 1.0), spin_spot() + Vector3(0, 0.012, 0), Color(0.85, 0.65, 0.2), Vector3.ZERO, false)
	Build.paint(self, "SPIN", spin_spot() + Vector3(0, 0.025, 0), 50, Color(0.2, 0.1, 0.05), -90.0)
	if not Net.dedicated:
		_disc = L.visual(self, "big_spin", Transform3D(Basis(), L.at(L.SPIN)), _placeholder)
		_board = Build.label(self, "THE BIG SPIN", L.at(L.SPIN + Vector3(-0.3, 2.15, 0)), 30, Color(1, 0.95, 0.8))
		_board.pixel_size = 0.006
	key_hint("Stand on a pad: {use} bet %d.  On SPIN: hold {slap}, let go" % BET, L.at(Vector3(12.0, 1.8, L.SPIN.z)), 6.0)


## Placeholder look (a bought model can replace it: Layout.MODELS["big_spin"]). Faces west (-X); the
## disc turns about X. Returned node is what spins.
func _placeholder(root: Node3D) -> Node3D:
	Build.box(root, Vector3(0.15, 4.0, 0.3), Vector3(0.1, -0.0, 0), L.PANEL, Vector3.ZERO, false)
	var disc := Node3D.new()
	disc.name = "Disc"
	root.add_child(disc)
	var n := layout.size()
	Build.cyl(disc, L.SPIN_R, 0.12, Vector3(-0.1, 0, 0), Color(0.2, 0.12, 0.08), Vector3(0, 0, 90), false)
	for k in n:
		var a := TAU * (k + 0.5) / n
		var s: Array = SEGS[layout[k]]
		var dir := Vector3(0, cos(a), sin(a))
		var seg := Build.box(disc, Vector3(0.04, 0.6, TAU * L.SPIN_R * 0.85 / n - 0.01), Vector3(-0.17, 0, 0) + dir * L.SPIN_R * 0.82, s[3], Vector3.ZERO, false)
		seg.rotation.x = -a
		var l := Build.label(disc, str(s[0]), Vector3(-0.2, 0, 0) + dir * L.SPIN_R * 0.82, 16 if str(s[0]).length() > 3 else 22, Color(0.1, 0.05, 0.05), false)
		l.rotation = Vector3(-a - PI / 2, -PI / 2, 0)
		l.rotation_order = EULER_ORDER_YXZ
		l.pixel_size = 0.005
		l.outline_size = 0
	Build.cyl(disc, 0.25, 0.2, Vector3(-0.2, 0, 0), L.BRASS, Vector3(0, 0, 90), false)
	Build.box(root, Vector3(0.2, 0.3, 0.08), Vector3(-0.3, L.SPIN_R + 0.1, 0), Color(0.5, 0.25, 0.1), Vector3.ZERO, false)   # the flapper
	return disc


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


# ------------------------------------------------------------------ betting + spinning

func betting_open() -> bool:
	return phase == "bets"


func in_range(p) -> bool:
	return pad_at(p.global_position) >= 0


func legal(kind: String) -> bool:
	return kind.is_valid_int() and int(kind) >= 0 and int(kind) < SEGS.size()


func on_bet(pid: int, kind: String, amount: int) -> void:
	bets.append({"pid": pid, "seg": int(kind), "amt": amount})
	_dirty = true
	sfx("tick", pad_pos(int(kind)), 0.7, 1.1)


## Server: spin with a wind-up `c` (0..1) + the server's random 0-35%.
func spin(pid: int, c: float) -> void:
	phase = "spin"
	spinner = pid
	spin_speed = lerpf(SPEED_MIN, SPEED_MAX, clampf(c, 0.0, 1.0)) * (1.0 + _rng.randf_range(0.0, 0.35))
	var a0 := fposmod(angle, TAU)
	angle = a0
	result = seg_at(stop_angle(a0, spin_speed))
	timer = spin_speed / FRICTION + 0.3
	st.spins += 1
	bcast("_c_spin", [a0, spin_speed])
	_dirty = true
	# Drunk spinners may fall into the wheel
	var p = game.players_by_peer.get(pid)
	if p != null and casino.bar != null and casino.bar.level_of(pid) >= 3 and _rng.randf() < 0.4:
		p.apply_central_impulse((Vector3(1, 0.4, 0)) * 5.0 * p.mass)
		p.knock(1.5)


func tick(dt: float) -> void:
	for p in inside_players():
		var pid: int = p.peer_id
		var pr := pressed(pid)
		if phase == "bets":
			var i := pad_at(p.global_position)
			if i >= 0 and (pr & 8) and p.grab_target == null:
				var err: String = casino.try_bet(pid, id, str(i), BET)
				if err == "balance":
					note(pid, "Not enough chips", false)
					casino.pity_check(pid)
			if on_spot(p.global_position) and p.grab_target == null:
				p.slap_cd = maxf(p.slap_cd, 0.1)   # (the slap button winds the wheel up here)
				if buttons(pid) & 4:
					_charge[pid] = float(_charge.get(pid, 0.0)) + dt
				elif _charge.has(pid):
					var c: float = _charge[pid] / CHARGE
					_charge.erase(pid)
					spin(pid, c)
			else:
				_charge.erase(pid)
	if phase == "spin":
		timer -= dt
		if timer <= 0.0:
			_resolve()
	elif phase == "show":
		timer -= dt
		if timer <= 0.0:
			phase = "bets"
			_dirty = true
	_refresh -= dt
	if _dirty or _refresh <= 0.0:
		_dirty = false
		_refresh = 3.0   # (a slow refresh; joiners get on_join)
		bcast("_c_state", [_state()])


func _resolve() -> void:
	phase = "show"
	timer = SHOW
	angle = stop_angle(angle, spin_speed)
	var s: Array = SEGS[result]
	for b in bets:
		var win := int(b.seg) == result
		var pay := int(b.amt) * (int(s[1]) + 1) if win else 0
		casino.settle(id, int(b.pid), int(b.amt), pay, true)
		if win:
			note(int(b.pid), "THE BIG SPIN: %s!  +%s chips" % [s[0], Chips.fmt(pay)], true)
			if int(s[1]) >= 20:
				callout("%s hit %s on the Big Spin!" % [mode.pname_of(int(b.pid)), s[0]])
	bets.clear()
	if s[0] == "GRANDMA":
		st.grandma += 1
		game.announce("GRANDMA! She buys everyone at the wheel a drink")
		if casino.bar != null:
			for p in inside_players():
				if p.global_position.distance_to(L.at(L.SPIN)) < 6.0:
					casino.bar._queue.append([p.peer_id, 0])
	sfx("cash", L.at(L.SPIN), 1.0, 1.0)
	_dirty = true


func teardown() -> void:
	bets.clear()


## Labs: n spins with random wind-ups land on each segment as often as its share of the wheel.
func lab_weights(n: int) -> Dictionary:
	var counts := {}
	var r := RandomNumberGenerator.new()
	r.seed = 99
	for i in n * 50:
		var w0 := lerpf(SPEED_MIN, SPEED_MAX, r.randf()) * (1.0 + r.randf_range(0.0, 0.35))
		var k := seg_at(stop_angle(r.randf() * TAU, w0))
		counts[SEGS[k][0]] = int(counts.get(SEGS[k][0], 0)) + 1
	var ok := true
	var share := {}
	for s in SEGS:
		var want := float(s[2]) / slots()
		var got := float(counts.get(s[0], 0)) / (n * 50)
		share[s[0]] = snappedf(got, 0.001)
		ok = ok and absf(got - want) < maxf(0.012, want * 0.25)
	return {"ok": ok, "share": share, "spins": n * 50}


func _state() -> Dictionary:
	var tot := {}
	for b in bets:
		tot[int(b.seg)] = int(tot.get(int(b.seg), 0)) + int(b.amt)
	return {"ph": phase, "res": result if phase == "show" else -1, "bets": tot, "by": mode.pname_of(spinner) if spinner != 0 else ""}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	cs = s


@rpc("authority", "call_remote", "reliable")
func _c_spin(a0: float, w0: float) -> void:
	_c_t = 0.0
	_c_a0 = a0
	_c_w0 = w0


func _process(dt: float) -> void:
	if _disc == null:
		return
	if _c_t >= 0.0:
		_c_t += dt
		var tt := minf(_c_t, _c_w0 / FRICTION)
		_c_a = _c_a0 + _c_w0 * tt - 0.5 * FRICTION * tt * tt
		var tick_n := int(_c_a / TAU * layout.size())
		if tick_n != _last_tick:
			_last_tick = tick_n
			AudioS.at("tick", L.at(L.SPIN + Vector3(-0.3, L.SPIN_R, 0)), 0.5)
		if _c_t > _c_w0 / FRICTION + 1.0:
			_c_t = -1.0
	# The disc turns so the segment at angle a sits under the flapper (top)
	_disc.rotation.x = -_c_a
	if _board != null:
		var ph := str(cs.get("ph", "bets"))
		var r := int(cs.get("res", -1))
		_board.text = "THE BIG SPIN\n" + (("%s!" % SEGS[r][0]) if ph == "show" and r >= 0 else ("SPINNING (%s)" % cs.get("by", "") if ph == "spin" else "PLACE YOUR BETS"))


func prompt(p) -> String:
	if held_by(p) != null:
		return ""
	var i := pad_at(p.global_position)
	if i >= 0:
		return "{use} bet %d on %s (pays %d to 1)" % [BET, SEGS[i][0], SEGS[i][1]] if str(cs.get("ph", "bets")) == "bets" else "The wheel is spinning"
	if on_spot(p.global_position):
		return "Hold {slap} to wind up, let go to SPIN THE WHEEL" if str(cs.get("ph", "bets")) == "bets" else ""
	return ""
