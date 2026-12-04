extends "res://scripts/lobby/casino/table.gd"
## BALLOON POP (casino.md 3.12), the Rec Room's big one against the south wall: a striped helium tank with a
## giant balloon on its nozzle, a scoreboard over it, and 4 stations in an arc in front (each a console: the
## bet keypad + LED, PLAY, CASH OUT). One shared round for everyone at the stations:
##   BETS   someone presses PLAY: a 6 s betting window opens (everyone else can PLAY in too)
##   UP     the balloon inflates and the multiplier climbs from x1.00 (x2 in about 6 s, x10 in 19 s)
##          press CASH OUT before it pops: you're paid your bet x the multiplier right then, and your name
##          pops up over the balloon for everyone
##   POP    BANG, confetti: everyone still in loses their bet
## The maths: the server picks the pop point when the balloon starts to inflate, from P(pop point > x) =
## 0.95 / x (5% of rounds pop at x1.00 straight away), and never sends it before the pop. Cashing out at any
## x wins x with chance 0.95 / x: 95% back whatever you do (minus rounding down to 0.01x and whole chips).
## --lab=casino_balloon measures it over 200k rounds of random cash-out targets.
## Walking away from your station while you're in cashes you out at the multiplier right then.

const EDGE := 0.95
const RATE := 0.12            # the multiplier is e^(RATE x seconds)
const CAP := 100.0
const BET_T := 6.0
const POP_T := 3.5
const STATIONS := 4
const ANGLES := [-48.0, -16.0, 16.0, 48.0]
const R0 := 1.9               # a station's origin, out from the balloon
const MIN_BET := 10
const MAX_BET := 250
const START_BET := 25

var phase := "idle"           # idle -> bets -> up -> pop -> idle
var timer := 0.0
var t_up := 0.0
var pop_at := 1.0             # server only: never sent before the pop
var bets := {}                # pid -> {"bet", "st", "out" (0 = still in)}
var seat_of := [0, 0, 0, 0]   # station -> pid (0 = free)
var kps: Array = []           # each station's keypad
var force_pop := -1.0         # labs: the next round's pop point
var _rng := RandomNumberGenerator.new()
var _dirty := true
var st := {"rounds": 0, "bet": 0, "paid": 0, "cashouts": 0, "popped": 0}


func _init() -> void:
	id = "balloon"
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = MAX_BET


static func mult_at(t: float) -> float:
	return minf(CAP, floorf(exp(RATE * maxf(0.0, t)) * 100.0 + 0.0001) / 100.0)


## The pop point for a uniform u in (0, 1]: 0.95 / u, floored to 0.01, at least 1.00, capped.
static func pop_point(u: float) -> float:
	return clampf(floorf(EDGE / maxf(u, 1e-9) * 100.0) / 100.0, 1.0, CAP)


static func pay_of(bet: int, m: float) -> int:
	return int(floor(bet * m + 0.0001))


## Labs: n rounds with random cash-out targets (x1.01 to x20, log-spread), the server's maths.
static func lab_rtp(n: int, seed_v := 71) -> Dictionary:
	var r := RandomNumberGenerator.new()
	r.seed = seed_v
	var bet := 0
	var paid := 0
	var wins := 0
	var instant := 0
	for i in n:
		var b := 10 + 5 * r.randi_range(0, 18)
		var target := floorf(exp(r.randf_range(log(1.01), log(20.0))) * 100.0) / 100.0
		var m := pop_point(1.0 - r.randf())
		bet += b
		if m <= 1.0:
			instant += 1
		if target < m:
			paid += pay_of(b, target)
			wins += 1
	return {"rounds": n, "rtp": float(paid) / bet, "won": float(wins) / n, "instant": float(instant) / n}


# ------------------------------------------------------------------ positions

static func centre() -> Vector3:
	return L.at(L.BALLOON)


static func station_xf(i: int) -> Transform3D:
	var a := deg_to_rad(ANGLES[i])
	var o := L.BALLOON + Vector3(sin(a), 0, -cos(a)) * R0
	return Transform3D(Basis(Vector3.UP, PI * 0.5 - a), L.at(o))


## Where you stand to play station i (labs, bots), world space.
static func stand_pos(i: int) -> Vector3:
	return station_xf(i) * Vector3(1.5, 1.0, 0.0)


static func desk_at(i: int) -> Vector3:
	return station_xf(i) * SD


## A station's console: steeper and higher than the other machines' (you see the balloon over it).
const SD := Vector3(0.62, 1.12, 0.0)
const STILT := 58.0
const SD_DEPTH := 0.48


static func sd_n() -> Vector3:
	return Vector3(sin(deg_to_rad(STILT)), cos(deg_to_rad(STILT)), 0)


static func sd_d() -> Vector3:
	return Vector3(cos(deg_to_rad(STILT)), -sin(deg_to_rad(STILT)), 0)


static func on_sd(u: float, z: float) -> Vector3:
	return SD + sd_d() * u + Vector3(0, 0, z)


## Walk-up zone (casino_layout): in front of a station.
static func zone_at(pos: Vector3) -> bool:
	for i in STATIONS:
		var d := station_xf(i).affine_inverse() * pos
		if d.x > 0.9 and d.x < 2.2 and absf(d.z) < 0.5 and d.y < 2.0:
			return true
	return false


const WM = preload("res://scripts/lobby/casino/wing_machine.gd")


# ------------------------------------------------------------------ build (every peer: the buttons are pickable on the server)

var _roots: Array = []


func build() -> void:
	var n := sd_n()
	var dd := sd_d()
	var across := Vector3(0, 0, -1)
	for i in STATIONS:
		var root := Node3D.new()
		root.name = "Station%d" % i
		root.transform = station_xf(i)
		add_child(root)
		_roots.append(root)
		Build.collider(self, Vector3(0.4, 1.0, 1.0), station_xf(i) * Vector3(0.62, 0.5, 0), 90.0 - ANGLES[i])
		var kp := Keypad.new(btn, self, "s%d." % i, MIN_BET, MAX_BET, START_BET)
		kps.append(kp)
		kp.build_keys(root, on_sd(-0.138, 0.44) + n * 0.002, across, dd, n, 0.08, 0.092)
		kp.build_led(root, on_sd(-0.07, 0.12) + n * 0.001, -dd, n, 0.17, 0.2)
		kp.build_presets(root, on_sd(-0.138, -0.04), across, dd, n, 0.08, 0.092)
		btn.add(self, "s%d.play" % i, root, Buttons.face(on_sd(-0.09, -0.3), n, -dd), {"glyph": "PLAY", "label": "PLAY (BET IN)",
			"color": Color(0.35, 0.9, 0.3), "size": Vector3(0.3, 0.05, 0.16), "glyph_h": 0.07})
		btn.add(self, "s%d.cash" % i, root, Buttons.face(on_sd(0.12, -0.3), n, -dd), {"glyph": "CASH OUT", "label": "CASH OUT",
			"color": Color(1.0, 0.75, 0.15), "size": Vector3(0.3, 0.05, 0.16), "glyph_h": 0.05})
		if not Net.dedicated:
			_station_look(root, i)
	Build.collider(self, Vector3(1.0, 1.3, 1.0), centre() + Vector3(0, 0.65, 0))
	if not Net.dedicated:
		_look()


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


# ------------------------------------------------------------------ server

func betting_open() -> bool:
	return phase == "idle" or phase == "bets"


func _station(pid: int) -> int:
	return seat_of.find(pid)


func in_range(p) -> bool:
	var i := _station(p.peer_id)
	return i >= 0 and p.global_position.distance_to(desk_at(i)) <= Buttons.REACH + 0.3


func legal(kind: String) -> bool:
	return kind == "play"


func on_bet(pid: int, _kind: String, amount: int) -> void:
	bets[pid] = {"bet": amount, "st": _station(pid), "out": 0.0}
	st.bet += amount
	if phase == "idle":
		phase = "bets"
		timer = BET_T
	_dirty = true
	sfx("clink", desk_at(_station(pid)), 0.7, 1.1)


static func _split(bid: String) -> Array:
	var dot := bid.find(".")
	if not bid.begins_with("s") or dot < 2 or not bid.substr(1, dot - 1).is_valid_int():
		return [-1, ""]
	return [int(bid.substr(1, dot - 1)), bid.substr(dot + 1)]


## (a station is someone's while their chips ride on the round from it)
func owner_of(place: String) -> int:
	var i: int = _split(place + ".x")[0]
	if i < 0 or i >= STATIONS or int(seat_of[i]) == 0:
		return 0
	var o := int(seat_of[i])
	return o if bets.has(o) and int(bets[o].st) == i else 0


func button_enabled(pid: int, bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0 or i >= STATIONS:
		return false
	if seat_of[i] != 0 and seat_of[i] != pid:
		return false
	if bets.has(pid) and int(bets[pid].st) != i:
		return false   # (you're in the round from another station)
	match str(sp[1]):
		"play":
			return betting_open() and not bets.has(pid)
		"cash":
			return phase == "up" and bets.has(pid) and float(bets[pid].out) <= 0.0
	return true


func on_button(pid: int, bid: String) -> void:
	var sp := _split(bid)
	var i: int = sp[0]
	if seat_of[i] != pid:
		var old := _station(pid)
		if old >= 0 and not bets.has(pid):
			seat_of[old] = 0
		seat_of[i] = pid
		_dirty = true
	var kp = kps[i]
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	match str(sp[1]):
		"play":
			if not kp.ok(pid, chips(pid)):
				kp.flash(pid, "NOT ENOUGH CHIPS" if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET else "BET %d-%d" % [MIN_BET, MAX_BET])
				if kp.value(pid) > chips(pid):
					casino.pity_check(pid)
				return
			var err: String = casino.try_bet(pid, id, "play", kp.value(pid))
			kp.used(pid)
			if err == "balance":
				kp.flash(pid, "NOT ENOUGH CHIPS")
		"cash":
			cash_out(pid)


## Cash out now (server time). Returns the payout (0 = too late or not in).
func cash_out(pid: int) -> int:
	if phase != "up" or not bets.has(pid) or float(bets[pid].out) > 0.0:
		return 0
	var m := mult_at(t_up)
	if m >= pop_at:
		return 0   # (it's popping this very tick)
	var b: Dictionary = bets[pid]
	var pay := pay_of(int(b.bet), m)
	b.out = m
	casino.settle(id, pid, int(b.bet), pay, true)
	st.paid += pay
	st.cashouts += 1
	kps[int(b.st)].flash(pid, "WIN %s" % Chips.fmt(pay), Color(0.5, 1.0, 0.45), 3.0)
	if m >= 20.0:
		callout("%s cashed out at x%.2f on BALLOON POP!" % [mode.pname_of(pid), m])
	bcast("_c_out", [mode.pname_of(pid), m, pay, int(b.st)])
	_dirty = true
	return pay


func tick(dt: float) -> void:
	# stations: walked away = free (and cashed out if still in a rising round)
	for i in STATIONS:
		var pid: int = seat_of[i]
		if pid == 0:
			continue
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			# Gone (a disconnect): like walking off, cashed out at the multiplier now if it's rising (2026-12-03:
			# it only gave the stake back); the bet back before the start. casino.settle finds their wallet.
			if bets.has(pid) and float(bets[pid].out) <= 0.0:
				if phase == "up":
					cash_out(pid)
				elif phase == "bets":
					casino.settle(id, pid, int(bets[pid].bet), int(bets[pid].bet), true)
			seat_of[i] = 0
			bets.erase(pid)
			_dirty = true
		elif not casino.is_inside(p) or p.global_position.distance_to(desk_at(i)) > Buttons.REACH + 0.6:
			if bets.has(pid):
				if phase == "up":
					cash_out(pid)
				elif phase == "bets" and float(bets[pid].out) <= 0.0:
					casino.settle(id, pid, int(bets[pid].bet), int(bets[pid].bet), true)   # (left before it started: the bet back)
					bets.erase(pid)
			if not bets.has(pid) or float(bets[pid].out) > 0.0 or phase != "up":
				seat_of[i] = 0
				_dirty = true
	match phase:
		"bets":
			timer -= dt
			if bets.is_empty():
				phase = "idle"
				_dirty = true
			elif timer <= 0.0:
				_start()
		"up":
			t_up += dt
			if mult_at(t_up) >= pop_at:
				_pop()
			elif _all_out():
				pass   # (it keeps going for the show: nobody's left to lose)
		"pop":
			timer -= dt
			if timer <= 0.0:
				phase = "idle"
				bets.clear()
				_dirty = true
	if _dirty:
		_dirty = false
		bcast("_c_state", [_state()])


func _all_out() -> bool:
	for pid in bets:
		if float(bets[pid].out) <= 0.0:
			return false
	return true


func _start() -> void:
	phase = "up"
	t_up = 0.0
	pop_at = force_pop if force_pop >= 1.0 else pop_point(1.0 - _rng.randf())
	force_pop = -1.0
	st.rounds += 1
	bcast("_c_up", [])
	_dirty = true


func _pop() -> void:
	phase = "pop"
	timer = POP_T
	st.popped += 1
	for pid in bets:
		var b: Dictionary = bets[pid]
		if float(b.out) <= 0.0 and game.players_by_peer.has(pid):
			casino.settle(id, pid, int(b.bet), 0, true)
			if casino.chips_of(pid) < MIN_BET:
				casino.pity_check(pid)
	bcast("_c_pop", [pop_at])
	_dirty = true


## Gone: tick() hands the bet back before the start and cashes a rising balloon out at the multiplier then.
func on_gone(_pid: int) -> bool:
	return false


func teardown() -> void:
	bets.clear()   # (the casino refunds the escrow)
	phase = "idle"


func _state() -> Dictionary:
	var who: Array = []
	for pid in bets:
		var b: Dictionary = bets[pid]
		who.append([mode.pname_of(pid), int(b.st), int(b.bet), float(b.out), int(pid)])
	return {"ph": phase, "left": timer, "t": t_up, "who": who, "seats": seat_of.duplicate()}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])


# ------------------------------------------------------------------ client

var cs := {"ph": "idle", "who": [], "seats": [0, 0, 0, 0]}
var _t := 0.0                 # client: seconds since the inflate began
var _balloon: Node3D = null
var _skin: MeshInstance3D = null
var _knot: Node3D = null
var _mlabel: Label3D = null   # the multiplier on the balloon
var _board: Label3D = null    # the scoreboard over it
var _confetti: GPUParticles3D = null
var _names: Array = []        # pooled pop-up labels for cash-outs
var _name_i := 0
var _scrap: Node3D = null
var _squeak := 0.0
var _st_l: Array = []         # each station's little status sign


@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	var was := str(cs.get("ph", ""))
	cs = s
	if str(s.ph) == "up" and was != "up":
		_t = float(s.get("t", 0.0))
	_draw()


@rpc("authority", "call_remote", "reliable")
func _c_up() -> void:
	_t = 0.0
	if _balloon != null:
		_balloon.visible = true
		_scrap.visible = false
		AudioS.at("steam", centre() + Vector3(0, 1.6, 0), 0.6, 1.4)


@rpc("authority", "call_remote", "reliable")
func _c_out(nm: String, m: float, pay: int, i: int) -> void:
	if _balloon == null:
		return
	var l: Label3D = _names[_name_i % _names.size()]
	_name_i += 1
	var side := -1.0 if i < 2 else 1.0
	l.text = "%s\n×%.2f  +%s" % [nm, m, Chips.fmt(pay)]
	l.position = centre() + Vector3(side * (0.9 + 0.25 * (i % 2)), 2.4 + 0.35 * (_name_i % 3), -0.6)
	l.modulate = Color(0.6, 1.0, 0.5)
	l.scale = Vector3.ONE * 0.3
	var tw := l.create_tween()
	tw.tween_property(l, "scale", Vector3.ONE * 1.15, 0.15)
	tw.tween_property(l, "scale", Vector3.ONE, 0.1)
	tw.parallel().tween_property(l, "position:y", l.position.y + 0.8, 2.2)
	tw.tween_property(l, "modulate:a", 0.0, 0.4)
	AudioS.at("cash", centre() + Vector3(0, 2.0, -1.0), 0.8, 1.0 + 0.1 * (i % 3))
	if multiplayer.has_multiplayer_peer() and int(cs.seats[i]) == Net.my_id():
		AudioS.at("slot_coins", desk_at(i), 0.9, 1.0)


@rpc("authority", "call_remote", "reliable")
func _c_pop(m: float) -> void:
	if _balloon == null:
		return
	var at := _balloon.global_position + Vector3(0, _radius(m), 0)
	_balloon.visible = false
	_scrap.visible = true
	_confetti.global_position = at
	_confetti.restart()
	_confetti.emitting = true
	Fx.spawn(self, "poof", at, 2.0)
	AudioS.at("boom", at, 1.6, 1.4)
	AudioS.at("kart_pop", at, 1.4, 0.8)
	_board.text = "POP!  ×%.2f" % m
	_board.modulate = Color(1.0, 0.4, 0.35)
	var lose := false
	for w in cs.get("who", []):
		if multiplayer.has_multiplayer_peer() and int(w[4]) == Net.my_id() and float(w[3]) <= 0.0:
			lose = true
	if lose:
		AudioS.at("trombone", centre() + Vector3(0, 2, -2), 0.7, 1.0)


static func _radius(m: float) -> float:
	return 0.45 + 0.32 * log(maxf(1.0, m))


## The tank (striped), the nozzle, the balloon, the scoreboard on the wall, the confetti.
func _look() -> void:
	var c := centre()
	Build.cyl(self, 0.45, 1.0, c + Vector3(0, 0.5, 0), Color(0.95, 0.95, 0.95), Vector3.ZERO, false)
	for k in 4:
		Build.cyl(self, 0.455, 0.12, c + Vector3(0, 0.18 + k * 0.22, 0), Color(0.95, 0.15, 0.25), Vector3.ZERO, false)
	Build.cyl(self, 0.3, 0.12, c + Vector3(0, 1.04, 0), Color(0.6, 0.6, 0.65), Vector3.ZERO, false)
	Build.cyl(self, 0.06, 0.3, c + Vector3(0, 1.2, 0), L.BRASS, Vector3.ZERO, false)
	Build.cyl(self, 0.11, 0.05, c + Vector3(0.0, 0.8, -0.46), Color(0.2, 0.2, 0.22), Vector3(90, 0, 0), false)   # a gauge
	L.glow(self, Vector3(0.12, 0.02, 0.015), c + Vector3(0, 0.8, -0.49), Color(1, 0.3, 0.2), 2.0)
	_balloon = Node3D.new()
	_balloon.position = c + Vector3(0, 1.32, 0)
	add_child(_balloon)
	_skin = MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 1.0
	sm.height = 2.2
	sm.radial_segments = 32
	sm.rings = 16
	_skin.mesh = sm
	var bm := StandardMaterial3D.new()
	bm.albedo_color = Color(1.0, 0.2, 0.45)
	bm.roughness = 0.25
	bm.metallic_specular = 0.8
	bm.rim_enabled = true
	bm.rim = 0.4
	_skin.material_override = bm
	_balloon.add_child(_skin)
	var shine := MeshInstance3D.new()   # the highlight
	var hs := SphereMesh.new()
	hs.radius = 0.18
	hs.height = 0.3
	shine.mesh = hs
	shine.material_override = L.glow_mat(Color(1, 0.85, 0.92), 1.2)
	shine.position = Vector3(0.35, 1.45, -0.62)
	_skin.add_child(shine)
	_knot = Node3D.new()
	Build.cyl(_knot, 0.05, 0.1, Vector3.ZERO, Color(0.9, 0.15, 0.4), Vector3.ZERO, false)
	_balloon.add_child(_knot)
	_mlabel = Label3D.new()
	_mlabel.font_size = 96
	_mlabel.pixel_size = 0.004
	_mlabel.outline_size = 16
	_mlabel.outline_modulate = Color(0.45, 0.02, 0.15)
	_mlabel.modulate = Color(1, 1, 1)
	_mlabel.double_sided = false
	_mlabel.rotation_degrees.y = 180
	_mlabel.render_priority = 2
	_balloon.add_child(_mlabel)
	_scrap = Node3D.new()
	Build.box(_scrap, Vector3(0.25, 0.04, 0.2), Vector3(0, 0, 0), Color(1.0, 0.2, 0.45), Vector3(0, 30, 20), false)
	_scrap.position = c + Vector3(0, 1.3, 0)
	_scrap.visible = false
	add_child(_scrap)
	# the scoreboard on the wall over the balloon, and the name
	var wz := L.WING_HI.y - 0.06
	Build.box(self, Vector3(4.2, 1.2, 0.1), L.at(Vector3(L.BALLOON.x, 5.1, wz)), Color(0.06, 0.04, 0.08), Vector3.ZERO, false)
	for i in 22:
		var u := float(i) / 21.0
		L.glow(self, Vector3(0.08, 0.08, 0.04), L.at(Vector3(L.BALLOON.x - 2.05 + u * 4.1, 5.73 if i % 2 == 0 else 4.47, wz - 0.06)), Color(1, 0.8, 0.4), 2.8)
	_board = Build.label(self, "BALLOON POP", L.at(Vector3(L.BALLOON.x, 5.1, wz - 0.07)), 120, Color(1, 0.95, 0.6), false)
	_board.pixel_size = 0.0068
	_board.rotation_degrees.y = 180
	_board.outline_size = 0
	_board.double_sided = false
	L.neon(self, "BALLOON POP", L.at(Vector3(L.BALLOON.x, 6.4, wz - 0.02)), 100, Color(1.0, 0.45, 0.7), 180.0)
	_confetti = Fx.emitter({"amount": 140, "life": 2.4, "vel": [3.0, 7.0], "spread": 180.0, "grav": Vector3(0, -3.0, 0), "damp": 1.2,
		"scale": [0.06, 0.12], "one_shot": true, "burst": 0.95, "sphere": 0.6, "quad": Vector2(1.0, 0.6),
		"colors": [[0.0, Color(1, 0.3, 0.4)], [0.25, Color(1, 0.85, 0.2)], [0.5, Color(0.3, 0.8, 1.0)], [0.75, Color(0.5, 1.0, 0.4)], [1.0, Color(0.9, 0.5, 1.0)]]})
	_confetti.emitting = false
	add_child(_confetti)
	for i in 6:
		var l := Label3D.new()
		l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		l.font_size = 64
		l.pixel_size = 0.0045
		l.outline_size = 12
		l.outline_modulate = Color(0.05, 0.2, 0.05)
		l.no_depth_test = true
		l.render_priority = 3
		l.modulate.a = 0.0
		add_child(l)
		_names.append(l)
	_draw()


func _station_look(root: Node3D, i: int) -> void:
	var n := sd_n()
	var dd := sd_d()
	var col: Color = [Color(1.0, 0.3, 0.5), Color(0.3, 0.6, 1.0), Color(1.0, 0.8, 0.2), Color(0.4, 0.9, 0.45)][i]
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(1.0, 0.3, SD_DEPTH)
	top.mesh = bm
	top.material_override = Build.mat(col.darkened(0.55))
	top.transform = Buttons.face(SD - n * 0.15, n, -dd)
	root.add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(1.02, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_sd(SD_DEPTH * 0.5, 0.0) - n * 0.012, n, -dd)
	root.add_child(trim)
	Build.box(root, Vector3(0.34, 0.95, 1.0), Vector3(0.6, 0.475, 0), col.darkened(0.35), Vector3.ZERO, false)
	var l := Label3D.new()   # a little status sign on a post at the station's far corner
	l.font_size = 48
	l.pixel_size = 0.0015
	l.outline_size = 10
	l.outline_modulate = Color(0.05, 0.03, 0.05)
	l.modulate = Color(1, 0.95, 0.7)
	l.double_sided = false
	l.rotation_degrees.y = 90
	l.position = Vector3(0.78, 0.55, 0)   # (on the pedestal's front, under the console: for the people behind you)
	root.add_child(l)
	_st_l.append(l)


func _draw() -> void:
	if _board == null:
		return
	var ph := str(cs.get("ph", "idle"))
	var who: Array = cs.get("who", [])
	match ph:
		"idle":
			_board.text = "×1.00"
			_board.modulate = Color(1, 0.95, 0.6)
		"bets":
			_board.text = "BETS IN: %d\nINFLATING IN %d" % [who.size(), ceili(float(cs.get("left", 0.0)))]
			_board.modulate = Color(0.6, 1.0, 0.7)
	for i in STATIONS:
		var txt := ""
		var col := Color(1, 0.95, 0.7)
		for wv in who:
			if int(wv[1]) == i:
				if float(wv[3]) > 0.0:
					txt = "%s\nOUT ×%.2f" % [wv[0], float(wv[3])]
					col = Color(0.5, 1.0, 0.5)
				else:
					txt = "%s\nIN %s" % [wv[0], Chips.fmt(int(wv[2]))]
					col = Color(1, 0.85, 0.35)
		(_st_l[i] as Label3D).text = txt
		(_st_l[i] as Label3D).modulate = col
		var kp = kps[i]
		var mine: bool = multiplayer.has_multiplayer_peer() and int((cs.get("seats", [0, 0, 0, 0]) as Array)[i]) == Net.my_id()
		kp.status = ""
		if mine:
			for wv in who:
				if int(wv[4]) == Net.my_id():
					kp.status = ("OUT ×%.2f" % float(wv[3])) if float(wv[3]) > 0.0 else ("IN " + Chips.fmt(int(wv[2])))
					kp.status_col = Color(0.5, 1.0, 0.5) if float(wv[3]) > 0.0 else Color(1, 0.85, 0.3)
	if ph == "idle" and _balloon != null and not _balloon.visible and not _confetti.emitting:
		_balloon.visible = true
		_scrap.visible = false
		_t = 0.0


func _process(dt: float) -> void:
	if _balloon == null:
		return
	var ph := str(cs.get("ph", "idle"))
	var m := 1.0
	if ph == "up":
		_t += dt
		m = mult_at(_t)
	var r := _radius(m)
	var wob := 1.0 + 0.02 * sin(Time.get_ticks_msec() * 0.006) * (1.0 if ph == "up" else 0.3)
	_skin.scale = Vector3(r * wob, r / wob, r * wob)
	_skin.position = Vector3(0, r * 1.1, 0)
	_mlabel.position = Vector3(0, r * 1.1, -r - 0.02)
	_mlabel.text = "×%.2f" % m if ph == "up" else ("" if ph != "bets" else "%d" % ceili(maxf(0.0, float(cs.get("left", 0.0)) - 0.0)))
	_mlabel.pixel_size = 0.0028 + 0.0016 * r
	if ph == "up":
		_board.text = "×%.2f" % m
		_board.modulate = Color(0.45, 1.0, 0.55) if m < 2.0 else (Color(1.0, 0.9, 0.3) if m < 5.0 else Color(1.0, 0.45, 0.35))
		_squeak -= dt
		if _squeak <= 0.0:
			_squeak = maxf(0.25, 0.9 - 0.08 * m)
			AudioS.at("tick", centre() + Vector3(0, 1.6, -0.5), 0.35, 0.8 + 0.15 * log(m + 1.0))
	elif ph == "bets":
		cs.left = maxf(0.0, float(cs.get("left", 0.0)) - dt)
		_board.text = "BETS IN: %d\nINFLATING IN %d" % [(cs.get("who", []) as Array).size(), ceili(float(cs.left))]
	_skin.visible = true
	# the rec room's arch bulbs chase (the casino animates its own marquee only)
	var k := int(Time.get_ticks_msec() / 120)
	var cas := get_parent()
	for i in 16:
		var b := cas.get_node_or_null("RecChaser%d" % i) as Node3D
		if b != null:
			b.visible = (i + k) % 3 != 0


func button_lit(bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0:
		return false
	var me := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var own := int((cs.get("seats", [0, 0, 0, 0]) as Array)[i])
	if own != 0 and own != me:
		return false
	var mine := {}
	for wv in cs.get("who", []):
		if int(wv[4]) == me:
			mine = {"st": int(wv[1]), "out": float(wv[3])}
	if not mine.is_empty() and int(mine.st) != i:
		return false
	var ph := str(cs.get("ph", "idle"))
	match str(sp[1]):
		"play":
			return (ph == "idle" or ph == "bets") and mine.is_empty()
		"cash":
			return ph == "up" and not mine.is_empty() and float(mine.out) <= 0.0
	return true


func button_label(bid: String) -> String:
	var sp := _split(bid)
	if str(sp[1]) == "cash" and str(cs.get("ph", "")) == "up":
		for wv in cs.get("who", []):
			if multiplayer.has_multiplayer_peer() and int(wv[4]) == Net.my_id() and float(wv[3]) <= 0.0:
				return "CASH OUT %s" % Chips.fmt(pay_of(int(wv[2]), mult_at(_t)))
	return ""


## The camera: while the balloon is up (or popping) everyone at a station watches it from behind their
## console; before that, after your first press, at your eyes in front of your station.
func focus_xf(p):
	var i := -1
	if btn.engaged(id):
		i = _split(str(btn.last_press.bid))[0]
	if i < 0:
		return null
	var xf := station_xf(i)
	return {"xf": Transform3D(Basis(), xf * CAM_FROM).looking_at(xf * Vector3(-1.5, 1.75, 0), Vector3.UP), "key": "st%d" % i}


const CAM_FROM := Vector3(3.0, 1.45, 0)


func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
