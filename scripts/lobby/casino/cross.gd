extends "res://scripts/lobby/casino/wing_machine.gd"
## CROSS THE STREET (casino.md 3.15), in the Rec Room on the east wall: a little suburban street under glass on
## the machine (a sidewalk with a mailbox and a hedge, 8 lanes of toy traffic, the far sidewalk with an ice
## cream truck). Type a bet, press GO: the kid steps up to the curb. Every STEP hops one lane across: each
## lane is a bit busier and pays a bit more (the multiplier is painted on the lane). CASH OUT any time after
## the first lane; reach the far sidewalk and it cashes out for you. A car might come along: BONK! (stars,
## a spin, a lie-down; nobody gets hurt) and the stake is gone.
##
## The maths: lane k bonks with chance BONK[k] (10% on the first, 35% on the last), rolled on the server when
## you STEP. After k lanes the multiplier is 0.95 / (the chance of getting that far), so a fair game with one
## 5% cut: every way of playing returns 95% (minus rounding down). --lab=casino_cross measures it.

const LANES := 8
const EDGE := 0.95
const BONK := [0.10, 0.12, 0.15, 0.18, 0.20, 0.25, 0.30, 0.35]

var force: Array = []         # labs: the next steps' outcomes (true = bonk), in order


func _init() -> void:
	super()
	id = "cross"
	title = "CROSS THE STREET"
	spot = L.CROSS
	yaw = 180.0
	tint = Color(0.95, 0.55, 0.05)


## The multiplier after crossing `k` lanes.
static func mult_at(k: int) -> float:
	var p := 1.0
	for i in k:
		p *= 1.0 - float(BONK[i])
	return EDGE / p if k > 0 else 1.0


func _bonk(lane: int) -> bool:
	if not force.is_empty():
		return bool(force.pop_front())
	return _rng.randf() < float(BONK[lane])


## Labs: n random rounds (cash out at a random lane 1..8), the server's maths.
static func lab_rtp(n: int, seed_v := 61) -> Dictionary:
	var r := RandomNumberGenerator.new()
	r.seed = seed_v
	var bet := 0
	var paid := 0
	var made := 0
	for i in n:
		var b := 10 + 5 * r.randi_range(0, 18)
		var target := r.randi_range(1, LANES)
		bet += b
		var k := 0
		var ok := true
		while ok and k < target:
			if r.randf() < float(BONK[k]):
				ok = false
			else:
				k += 1
		if ok:
			paid += pay_of(b, mult_at(k))
			made += 1 if k == LANES else 0
	return {"rounds": n, "rtp": float(paid) / bet, "made_it": made}


# ------------------------------------------------------------------ server

func can(_pid: int, bid: String) -> bool:
	var on := not rnd.is_empty()
	match bid:
		"play":
			return not on
		"step":
			return on
		"cash":
			return on and int(rnd.step) > 0
	return false


func act(pid: int, bid: String) -> void:
	match bid:
		"play":
			play(pid)
		"step":
			step()
		"cash":
			cash_out()


func step() -> void:
	if rnd.is_empty():
		return
	var lane := int(rnd.step)
	if _bonk(lane):
		rnd.bonk = lane
		bcast("_c_st", [state()])   # (the bonk shows before the round ends)
		bust("bonk")
		return
	rnd.step = lane + 1
	rnd.mult = mult_at(int(rnd.step))
	_dirty = true
	if int(rnd.step) >= LANES:
		cash_out("made")


func view() -> Dictionary:
	if rnd.is_empty():
		return {}
	return {"bonk": int(rnd.get("bonk", -1))}


# ------------------------------------------------------------------ the look

## The street board: slanted 38 degrees, behind the console. Machine space: a = across (+ = the player's
## right, the far side), b = down the board toward the player.
const STREET := Vector3(-0.05, 1.34, 0.0)
const STREET_TILT := 38.0
const LANE_W := 0.15
const WALK_W := 0.2
const DEPTH := 0.8

var _kid: Node3D = null
var _kid_lane := -1
var _cars: Array = []         # [node, lane, speed, phase]
var _bonk_car: Node3D = null
var _bonk_t := -1.0
var _stars: Node3D = null
var _clock := 0.0
var _lane_l: Array = []


static func st_n() -> Vector3:
	return Vector3(sin(deg_to_rad(STREET_TILT)), cos(deg_to_rad(STREET_TILT)), 0)


static func st_d() -> Vector3:
	return Vector3(cos(deg_to_rad(STREET_TILT)), -sin(deg_to_rad(STREET_TILT)), 0)


static func on_street(a: float, b: float, h := 0.0) -> Vector3:
	return STREET + Vector3(0, 0, -a) + st_d() * b + st_n() * h


## Across position of lane k's middle (-1 = the near sidewalk, LANES = the far one).
static func lane_a(k: int) -> float:
	var x0 := -(LANES * LANE_W) * 0.5
	if k < 0:
		return x0 - WALK_W * 0.5
	if k >= LANES:
		return -x0 + WALK_W * 0.5
	return x0 + (k + 0.5) * LANE_W


func build_game() -> void:
	desk_btn("play", 0.12, -0.02, {"glyph": "GO", "label": "GO (START)", "color": Color(0.35, 0.9, 0.3), "size": Vector3(0.24, 0.05, 0.12), "glyph_h": 0.07})
	desk_btn("step", -0.08, -0.12, {"glyph": "STEP", "label": "STEP", "color": Color(0.3, 0.65, 1.0), "size": Vector3(0.5, 0.06, 0.18), "glyph_h": 0.085})
	desk_btn("cash", 0.12, -0.42, {"glyph": "CASH OUT", "label": "CASH OUT", "color": Color(1.0, 0.75, 0.15), "size": Vector3(0.34, 0.05, 0.12), "glyph_h": 0.05})
	Build.collider(self, Vector3(0.9, 2.6, 1.9), w(Vector3(-0.15, 1.3, 0)), yaw)
	if Net.dedicated:
		return
	var n := st_n()
	var d := st_d()
	var body := tint
	Build.box(root, Vector3(0.9, 1.0, 1.9), Vector3(-0.15, 0.5, 0), body.darkened(0.3), Vector3.ZERO, false)
	Build.box(root, Vector3(0.3, 1.6, 1.9), Vector3(-0.5, 1.8, 0), body.darkened(0.3), Vector3.ZERO, false)
	var width := LANES * LANE_W + WALK_W * 2.0
	# the board: asphalt with lane lines, the sidewalks, a frame
	_slab(on_street(0, 0, -0.06), Vector3(width + 0.12, 0.12, DEPTH + 0.12), body.darkened(0.5))
	_slab(on_street(0, 0, 0.0), Vector3(LANES * LANE_W, 0.01, DEPTH), Color(0.22, 0.22, 0.26))
	for s in [-1.0, 1.0]:
		_slab(on_street(s * (LANES * LANE_W + WALK_W) * 0.5, 0, 0.012), Vector3(WALK_W, 0.035, DEPTH), Color(0.78, 0.76, 0.72))
	for k in range(1, LANES):
		for j in 5:
			_slab(on_street(lane_a(k) - LANE_W * 0.5, -DEPTH * 0.5 + 0.08 + j * 0.16, 0.006), Vector3(0.012, 0.004, 0.08), Color(1, 0.92, 0.5))
	# the near side: a mailbox and a hedge; the far side: a little ice cream truck and a flag
	var near := lane_a(-1)
	var far := lane_a(LANES)
	Build.box(root, Vector3(0.05, 0.05, 0.09), on_street(near, -0.25, 0.12), Color(0.2, 0.35, 0.85), Vector3(0, 0, -STREET_TILT), false)
	Build.box(root, Vector3(0.02, 0.1, 0.02), on_street(near, -0.25, 0.05), Color(0.4, 0.3, 0.2), Vector3(0, 0, -STREET_TILT), false)
	Build.box(root, Vector3(0.12, 0.09, WALK_W * 0.7), on_street(near, 0.25, 0.06), Color(0.2, 0.6, 0.2), Vector3(0, 0, -STREET_TILT), false)
	Build.box(root, Vector3(0.22, 0.12, 0.12), on_street(far, 0.0, 0.08), Color(1, 0.95, 0.95), Vector3(0, 0, -STREET_TILT), false)
	Build.box(root, Vector3(0.08, 0.04, 0.13), on_street(far, -0.06, 0.16), Color(1.0, 0.55, 0.75), Vector3(0, 0, -STREET_TILT), false)
	L.glow(root, Vector3(0.03, 0.03, 0.03), on_street(far, 0.25, 0.18), Color(1, 0.9, 0.3), 2.0)
	# the lane multipliers along the top edge, the board's title over it
	for k in LANES:
		var l := Label3D.new()
		l.text = mult_s(mult_at(k + 1)).replace("x", "×")
		l.font_size = 40
		l.pixel_size = 0.0011
		l.outline_size = 6
		l.outline_modulate = Color(0.05, 0.05, 0.08)
		l.modulate = Color(1, 1, 0.9)
		l.double_sided = false
		l.transform = Buttons.face(on_street(lane_a(k), -DEPTH * 0.5 + 0.05, 0.008), n, -d) * Transform3D(Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0)), Vector3.ZERO)
		root.add_child(l)
		_lane_l.append(l)
	L.neon(root, "CROSS THE STREET", Vector3(-0.34, 2.3, 0), 56, Color(1.0, 0.75, 0.3), 90.0)
	build_led(Vector3(-0.33, 1.93, 0), 1.5, 0.26)
	# traffic: two little cars a lane, going up or down it (cosmetic; the kid's lane is clear)
	var cols := [Color(0.95, 0.2, 0.2), Color(0.2, 0.5, 1.0), Color(1.0, 0.85, 0.2), Color(0.3, 0.85, 0.4), Color(0.85, 0.45, 1.0), Color(1, 1, 1)]
	for k in LANES:
		for j in 2:
			var car := _car(cols[(k * 2 + j) % cols.size()])
			root.add_child(car)
			_cars.append([car, k, (0.22 + 0.04 * (k % 3)) * (1.0 if k % 2 == 0 else -1.0), j * 0.5 + k * 0.13])
	_bonk_car = _car(Color(0.95, 0.4, 0.1))
	_bonk_car.visible = false
	root.add_child(_bonk_car)
	_kid = make_kid(Color(0.3, 0.7, 1.0))
	_kid.scale = Vector3.ONE * 0.55
	root.add_child(_kid)
	_place_kid(-1)
	_stars = Node3D.new()
	for k in 4:
		var s := L.glow(_stars, Vector3(0.03, 0.03, 0.03), Vector3(cos(k * PI / 2) * 0.06, 0, sin(k * PI / 2) * 0.06), Color(1, 0.95, 0.3), 3.0)
		s.rotation_degrees = Vector3(0, 45, 45)
	_stars.visible = false
	root.add_child(_stars)


func _slab(at: Vector3, size: Vector3, col: Color) -> void:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = Build.mat(col)
	mi.transform = Buttons.face(at, st_n(), -st_d())
	root.add_child(mi)


## A toy car (body, cabin, 4 wheels), pointing along the lane (local +X up the board, toward -d).
func _car(col: Color) -> Node3D:
	var c := Node3D.new()
	Build.box(c, Vector3(0.1, 0.035, 0.14), Vector3(0, 0.03, 0), col, Vector3.ZERO, false)
	Build.box(c, Vector3(0.08, 0.03, 0.08), Vector3(0, 0.06, 0.01), col.lightened(0.3), Vector3.ZERO, false)
	for sx in [-1.0, 1.0]:
		for sz in [-1.0, 1.0]:
			Build.cyl(c, 0.017, 0.015, Vector3(sx * 0.055, 0.017, sz * 0.045), Color(0.08, 0.08, 0.08), Vector3(0, 0, 90), false)
	return c


## The transform for something standing on the board at (a, b): up = the board's normal.
func _on(a: float, b: float, h := 0.0) -> Transform3D:
	return Buttons.face(on_street(a, b, h), st_n(), -st_d())


func _place_kid(lane: int) -> void:
	if _kid == null:
		return
	var to := _on(lane_a(lane), 0.12, 0.012)
	to.basis = to.basis * Basis(Vector3.UP, PI * 0.5) * Basis.from_scale(Vector3.ONE * 0.55)
	if lane == _kid_lane or _kid_lane < -1:
		_kid.transform = to
	else:
		var tw := _kid.create_tween()
		var up := to
		up.origin = (_kid.transform.origin + to.origin) * 0.5 + st_n() * 0.08
		tw.tween_property(_kid, "transform", up, 0.12).set_ease(Tween.EASE_OUT)
		tw.tween_property(_kid, "transform", to, 0.12).set_ease(Tween.EASE_IN)
	_kid_lane = lane


func lit(bid: String) -> bool:
	var on: bool = cs.get("on", false)
	match bid:
		"play":
			return not on
		"step":
			return on and int(cs.get("bonk", -1)) < 0
		"cash":
			return on and int(cs.get("step", 0)) > 0
	return false


func button_label(bid: String) -> String:
	if not cs.get("on", false):
		return ""
	var k := int(cs.get("step", 0))
	if bid == "step" and k < LANES:
		return "STEP · LANE %d %s · %d%% SAFE" % [k + 1, mult_s(mult_at(k + 1)).replace("x", "×"), int(round((1.0 - float(BONK[k])) * 100.0))]
	if bid == "cash" and k > 0:
		return "CASH OUT %s" % Chips.fmt(pay_of(int(cs.bet), float(cs.mult)))
	return ""


func draw() -> void:
	if _kid == null:
		return
	var on: bool = cs.get("on", false)
	var k := int(cs.get("step", 0))
	var bk := int(cs.get("bonk", -1))
	if on and bk >= 0:
		_place_kid(bk)
		_bonk_t = 0.0
		_bonk_car.visible = true
	elif on:
		_place_kid(k - 1)
		if k > 0:
			AudioS.at("jump", w(on_street(lane_a(k - 1), 0)), 0.45, 1.4)
	for i in LANES:
		(_lane_l[i] as Label3D).modulate = Color(0.5, 1.0, 0.5) if on and i < k else (Color(1, 0.9, 0.3) if on and i == k else Color(1, 1, 0.9, 0.85))
	if on:
		var m := float(cs.get("mult", 1.0))
		led_text("BET %s   LANE %d/%d   %s\nCASH OUT %s" % [Chips.fmt(int(cs.bet)), k, LANES, mult_s(m).replace("x", "×"),
			Chips.fmt(pay_of(int(cs.bet), m)) if k > 0 else "-"], Color(0.45, 1.0, 0.55))
	else:
		led_idle("LOOK BOTH WAYS!\nTYPE A BET, GO", Color(1.0, 0.85, 0.35))


func _process(dt: float) -> void:
	if _kid == null:
		return
	_clock += dt
	for c in _cars:
		var car: Node3D = c[0]
		var lane := int(c[1])
		var v := float(c[2])
		var u := fposmod(float(c[3]) + _clock * v / (DEPTH + 0.3), 1.0)
		var b := -DEPTH * 0.5 - 0.15 + u * (DEPTH + 0.3)
		var show := absf(b) < DEPTH * 0.5 - 0.05 and lane != _kid_lane and not (_bonk_t >= 0.0 and lane == _kid_lane)
		car.visible = show
		if show:
			var xf := _on(lane_a(lane), b, 0.006)
			if v > 0.0:
				xf.basis = xf.basis * Basis(Vector3.UP, PI)
			car.transform = xf
	if _bonk_t >= 0.0:
		_bonk_t += dt
		var lane := maxi(0, _kid_lane)
		var k := minf(1.0, _bonk_t / 0.35)
		_bonk_car.transform = _on(lane_a(lane), -DEPTH * 0.5 + k * (DEPTH * 0.5 + 0.12 - 0.08), 0.006)
		if k >= 1.0 and _bonk_t - dt < 0.35:
			Fx.spawn(root, "poof", w(on_street(lane_a(lane), 0.12, 0.05)), 0.35)
			AudioS.at("kart_horn", w(on_street(lane_a(lane), 0.0)), 0.7, 1.3)
			AudioS.at("impact_light", w(on_street(lane_a(lane), 0.0)), 0.9, 1.4)
			pop("BONK!", Color(1, 0.55, 0.2), 1.0, 1.4)
		if _bonk_t > 0.35:   # the kid: up, a spin, a lie-down; stars round his head
			var s := minf(1.0, (_bonk_t - 0.35) / 0.6)
			var base := _on(lane_a(lane), 0.12, 0.012 + sin(s * PI) * 0.15)
			base.basis = base.basis * Basis(Vector3.UP, PI * 0.5 + s * TAU * 2.0) * Basis(Vector3(1, 0, 0), s * PI * 0.5) * Basis.from_scale(Vector3.ONE * 0.55)
			_kid.transform = base
			_stars.visible = s >= 1.0
			if _stars.visible:
				_stars.position = on_street(lane_a(lane), 0.12, 0.08)
				_stars.basis = Basis(st_n(), _bonk_t * 6.0)
		if _bonk_t > 3.2:
			_bonk_t = -1.0
			_bonk_car.visible = false
			_stars.visible = false
			_kid_lane = -2
			_place_kid(-1)


func ended(why: String, pay: int, mult: float) -> void:
	get_tree().create_timer(0.9 if why == "bonk" else 0.2).timeout.connect(_end_show.bind(why, pay, mult))
	if why != "bonk":
		get_tree().create_timer(2.0).timeout.connect(func() -> void:
			if is_instance_valid(_kid) and not cs.get("on", false):
				_kid_lane = -2
				_place_kid(-1))


func _end_show(why: String, pay: int, mult: float) -> void:
	show_end(why, pay, mult, "BONK!")
	if pay > 0:
		led_hold(("MADE IT ACROSS!\n" if why == "made" else "SAFE ON THE CURB\n") + "WIN +%s   %s" % [Chips.fmt(pay), mult_s(mult).replace("x", "×")], Color(1.0, 0.9, 0.3))
	else:
		led_hold("BONK!\nSEE STARS, LOSE THE BET", Color(1.0, 0.45, 0.35))


func cam_from() -> Vector3:
	return Vector3(2.9, 1.75, 0.0)


func cam_to() -> Vector3:
	return Vector3(0.1, 1.3, 0.0)
