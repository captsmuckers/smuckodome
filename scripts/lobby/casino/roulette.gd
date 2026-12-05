extends "res://scripts/lobby/casino/table.gd"
## THE BIG WHEEL OF MAYBE (casino.md 3.2): a giant 19-pocket wheel on a platform, and in front of it the
## BETTING TABLE: a felt layout with the bets on it, and four betting consoles on its rail (machine buttons,
## casino/buttons.gd; 2026-11-29, the owner: "I want the casino machines/games to have interactive buttons. I
## don't want to walk into some space on the floor"). Type a bet on a console's keypad (10 to 100), then press
## a bet button: a number (0, 1..18) or RED / BLACK / ODD / EVEN / 1-9 / 10-18. Each press puts the keypad's
## bet there (press again for more, up to 1,000 on the table). Your chips stand on the felt layout as a stack
## in your colour, so everyone sees every bet; nobody can touch anyone else's (only you bet your chips).
## The first bet starts Aunt Dot's 20 s clock (the console LEDs count it down); SPIN NOW (only with a bet
## of yours down) says you're ready, and once everyone with chips down has pressed it the clock is cut to 3 s
## (2026-12-03, fair play: one player's SPIN NOW used to cut everyone's betting short). Then the whistle: NO MORE BETS, the wheel spins, the number shows on the
## LEDs and over the wheel, the stacks pay out.
## The spin (network review): the server picks the pocket with its own RNG and sends one event
## {pocket}; every client spins the wheel and drops the ball into that pocket. (Slapping the platform used to
## shake the wheel under everyone's eyes: gone with fair play, 2026-12-03.)
## Rules: 0 and 1..18. A number pays 17:1; RED/BLACK, ODD/EVEN, 1-9/10-18 pay 1:1; 0 takes the even bets.

const N := 19
const ORDER := [0, 11, 4, 15, 2, 13, 6, 17, 8, 1, 12, 5, 16, 3, 14, 7, 18, 9, 10]   # pockets round the wheel
const REDS := [1, 3, 5, 7, 9, 12, 14, 16, 18]
const MIN_BET := 10
const MAX_BET := 100
const START_BET := 25
const BET_TIME := 20.0         # once the first chip is down
const HURRY := 3.0             # SPIN NOW: the whistle this soon
const SPIN_TIME := 7.5
const SHOW_TIME := 4.0
const OUTSIDE := [["red", "RED", Color(0.85, 0.15, 0.15)], ["black", "BLACK", Color(0.16, 0.16, 0.18)], ["odd", "ODD", Color(0.25, 0.55, 0.95)],
	["even", "EVEN", Color(0.25, 0.55, 0.95)], ["low", "1-9", Color(0.95, 0.75, 0.2)], ["high", "10-18", Color(0.95, 0.75, 0.2)]]

var phase := "bets"            # bets -> spin -> show -> bets
var timer := -1.0
var bets: Array = []           # [{"pid", "sq", "amt", "col"}] (one row per player per square)
var pocket := -1
var last: Array = []
var _con_of := {}              # server: pid -> the console they last pressed (their LED)
var ready_to_spin := {}        # pid -> true: pressed SPIN NOW this round
var _rng := RandomNumberGenerator.new()
var _dirty := false
var _send_t := 0.0
var _refresh_t := 0.0
var st := {"spins": 0, "bets": 0, "hurried": 0}

# every peer
var kps: Array = []            # each console's bet keypad
var leds: Array = []           # each console's clock LED (a display-only keypad)

# client
var cs := {}                   # client: the table state
var _bet_rows: Array = []      # client: the stacks (_c_bets), kept across _c_state
var _bets_sent := PackedInt32Array()   # server: the stacks as last sent
var _wheel: Node3D = null
var _ball: MeshInstance3D = null
var _spin_t := -1.0
var _spin_pocket := 0
var _wheel_a := 0.0
var _w0 := 0.0
var _stack_mm: MultiMeshInstance3D = null
var _rim_mm: MultiMeshInstance3D = null
var _board: Label3D = null
var _shake := 0.0


func _init() -> void:
	id = "roulette"
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = 1000


static func is_red(n: int) -> bool:
	return REDS.has(n)


## What a bet of `amt` on `sq` pays back if the ball lands in `n` (0 = lost).
static func payout(sq: String, n: int, amt: int) -> int:
	if sq.begins_with("n"):
		return amt * 18 if int(sq.substr(1)) == n else 0
	if n == 0:
		return 0
	var win := false
	match sq:
		"red": win = is_red(n)
		"black": win = not is_red(n)
		"odd": win = n % 2 == 1
		"even": win = n % 2 == 0
		"low": win = n <= 9
		"high": win = n >= 10
	return amt * 2 if win else 0


static func label_of(sq: String) -> String:
	if sq.begins_with("n"):
		return sq.substr(1)
	return {"red": "RED", "black": "BLACK", "odd": "ODD", "even": "EVEN", "low": "1-9", "high": "10-18"}.get(sq, sq)


static func is_square(sq: String) -> bool:
	if sq.begins_with("n"):
		return sq.substr(1).is_valid_int() and int(sq.substr(1)) >= 0 and int(sq.substr(1)) < N and str(int(sq.substr(1))) == sq.substr(1)
	return ["red", "black", "odd", "even", "low", "high"].has(sq)


# ------------------------------------------------------------------ the betting table (casino coordinates)
## L.ROU_TABLE is the centre of the felt; L.ROU_SIZE its size. Rows from the wheel side: 1-9, 10-18,
## 0 / RED / BLACK, ODD / EVEN / 1-9 / 10-18 (the old floor mat, shrunk onto a table).
const TOP := 0.9
const CONS := 4                # consoles along the south rail
const CON_GAP := 1.5


static func felt_lo() -> Vector2:
	return Vector2(L.ROU_TABLE.x - L.ROU_SIZE.x * 0.5 + 0.25, L.ROU_TABLE.z - L.ROU_SIZE.y * 0.5 + 0.1)


static func felt_size() -> Vector2:
	return Vector2(L.ROU_SIZE.x - 0.5, L.ROU_SIZE.y - 0.2)


## The middle of a square on the felt (world space, on the felt top), and its size.
static func square_rect(sq: String) -> Rect2:
	var lo := felt_lo()
	var fs := felt_size()
	var rh := fs.y / 4.0
	var row := 0
	var k := 0
	var cells := 9
	if sq.begins_with("n"):
		var n := int(sq.substr(1))
		if n == 0:
			row = 2
			cells = 3
		else:
			row = 0 if n <= 9 else 1
			k = (n - 1) % 9
	elif sq in ["red", "black"]:
		row = 2
		cells = 3
		k = 1 if sq == "red" else 2
	else:
		row = 3
		cells = 4
		k = ["odd", "even", "low", "high"].find(sq)
	var w := fs.x / cells
	return Rect2(lo.x + w * k, lo.y + rh * row, w, rh)


static func square_pos(sq: String) -> Vector3:
	var r := square_rect(sq)
	return L.at(Vector3(r.get_center().x, TOP, r.get_center().y))


## Console i: its frame (world space). The desk leans toward the player standing south of the table.
const TILT := 32.0


static func con_c(i: int) -> Vector3:
	return L.at(Vector3(L.ROU_TABLE.x + (i - (CONS - 1) * 0.5) * CON_GAP, TOP + 0.08, L.ROU_TABLE.z + L.ROU_SIZE.y * 0.5 + 0.26))


static func desk_n() -> Vector3:
	return Vector3(0, cos(deg_to_rad(TILT)), sin(deg_to_rad(TILT)))


static func desk_d() -> Vector3:   # along the desk, toward the player
	return Vector3(0, -sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)))


## A point on console i: u toward the player, x across (+X = the player's right).
static func on_desk(i: int, u: float, x: float) -> Vector3:
	return con_c(i) + desk_d() * u + Vector3(x, 0, 0)


## Where you stand to use console i.
static func con_spot(i: int) -> Vector3:
	return con_c(i) * Vector3(1, 0, 1) + Vector3(0, L.C.y, 0.75)


## The floor in front of a console (where you stand to use it), or -1. (casino_layout: nothing overlaps.)
static func at_console(pos: Vector3) -> int:
	for i in CONS:
		var d := pos - con_spot(i)
		if absf(d.x) < 0.65 and d.z > -0.3 and d.z < 0.5 and d.y < 2.0:
			return i
	return -1


const NUM_X0 := 0.0            # the number grid: 0 on the left, 1-9 / 10-18 in two rows
const NUM_PITCH := 0.08
const NUM_U := [-0.165, -0.085]
const OUT_U := 0.008
const OUT_PITCH := 0.13
const CON_W := 1.44
const CON_D := 0.56


## Button ids: "c<i>.<key>" (keypad), "c<i>.n<k>" (a number), "c<i>.red" .. "c<i>.high", "c<i>.spin".
static func _split(bid: String) -> Array:
	var dot := bid.find(".")
	if not bid.begins_with("c") or dot < 2 or not bid.substr(1, dot - 1).is_valid_int():
		return [-1, ""]
	return [int(bid.substr(1, dot - 1)), bid.substr(dot + 1)]


func _console(i: int) -> void:
	var n := desk_n()
	var d := desk_d()
	var across := Vector3(1, 0, 0)
	var pre := "c%d." % i
	Build.collider(self, Vector3(CON_W, 0.8, 0.3), con_c(i) * Vector3(1, 0, 1) + Vector3(0, L.C.y + 0.42, 0.02))
	var kp := Keypad.new(btn, self, pre, MIN_BET, MAX_BET, START_BET)
	kps.append(kp)
	kp.build_keys(self, on_desk(i, -0.165, -0.64) + n * 0.002, across, d, n, 0.068, 0.078)
	kp.build_presets(self, on_desk(i, -0.165, -0.39), across, d, n, 0.066, 0.078)
	kp.build_led(self, on_desk(i, -0.12, -0.215) + n * 0.001, -d, n, 0.17, 0.13)
	var lk := Keypad.new(btn, self, pre + "t.", 0, 0, 0)
	leds.append(lk)
	lk.build_led(self, on_desk(i, 0.075, -0.215) + n * 0.001, -d, n, 0.17, 0.13)
	if lk.lim != null:
		lk.lim_text("AUNT DOT'S CLOCK")
	# the numbers: 0 (tall, green) then 1-9 over 10-18, coloured like the wheel
	btn.add(self, pre + "n0", self, Buttons.face(on_desk(i, (NUM_U[0] + NUM_U[1]) * 0.5, NUM_X0), n, -d), {"glyph": "0", "label": "BET ON 0",
		"color": Color(0.15, 0.6, 0.3), "size": Vector3(0.068, 0.028, 0.15), "glyph_h": 0.045})
	for k in range(1, N):
		var row := 0 if k <= 9 else 1
		var col := (k - 1) % 9
		btn.add(self, pre + "n%d" % k, self, Buttons.face(on_desk(i, NUM_U[row], NUM_X0 + NUM_PITCH * (col + 1)), n, -d), {"glyph": str(k),
			"label": "BET ON %d" % k, "color": Color(0.85, 0.15, 0.15) if is_red(k) else Color(0.16, 0.16, 0.18), "size": Vector3(0.068, 0.028, 0.068),
			"glyph_h": 0.034 if k < 10 else 0.03})
	for k in OUTSIDE.size():
		var o: Array = OUTSIDE[k]
		btn.add(self, pre + str(o[0]), self, Buttons.face(on_desk(i, OUT_U, NUM_X0 + 0.02 + OUT_PITCH * k), n, -d), {"glyph": o[1],
			"label": "BET ON %s" % o[1], "color": o[2], "size": Vector3(0.118, 0.032, 0.072), "glyph_h": 0.028 if str(o[1]).length() > 3 else 0.032})
	btn.add(self, pre + "spin", self, Buttons.face(on_desk(i, 0.15, 0.36), n, -d), {"glyph": "SPIN NOW", "label": "SPIN NOW",
		"color": Color(0.35, 0.9, 0.25), "size": Vector3(0.62, 0.045, 0.085), "glyph_h": 0.05})
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(CON_W, 0.05, CON_D)
	top.mesh = bm
	top.material_override = Build.mat(L.PANEL.lightened(0.1))
	top.transform = Buttons.face(con_c(i) - n * 0.025, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(CON_W + 0.02, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_desk(i, CON_D * 0.5, 0.0) - n * 0.012, n, -d)
	add_child(trim)
	Build.box(self, Vector3(CON_W - 0.04, 0.8, 0.26), con_c(i) * Vector3(1, 0, 1) + Vector3(0, L.C.y + 0.4, 0.0), L.PANEL, Vector3.ZERO, false)
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	var pays := Label3D.new()
	pays.text = "NUMBER PAYS 17:1     RED BLACK ODD EVEN 1-9 10-18 PAY 1:1 (0 TAKES THEM)"
	pays.font_size = 40
	pays.pixel_size = 0.017 / 40.0
	pays.modulate = Color(1, 0.85, 0.5)
	pays.outline_size = 6
	pays.outline_modulate = Color(0.1, 0.05, 0.03)
	pays.double_sided = false
	pays.transform = Buttons.face(on_desk(i, 0.066, 0.36) + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
	add_child(pays)


func build() -> void:
	# The betting table: a wooden body, a brass rail, the felt layout painted square by square
	var tc := L.at(Vector3(L.ROU_TABLE.x, 0, L.ROU_TABLE.z))
	Build.box(self, Vector3(L.ROU_SIZE.x, TOP - 0.04, L.ROU_SIZE.y), tc + Vector3(0, (TOP - 0.04) * 0.5, 0), L.PANEL)
	Build.box(self, Vector3(L.ROU_SIZE.x + 0.12, 0.04, L.ROU_SIZE.y + 0.12), tc + Vector3(0, TOP - 0.02, 0), L.BRASS, Vector3.ZERO, false)
	Build.box(self, Vector3(L.ROU_SIZE.x - 0.1, 0.02, L.ROU_SIZE.y - 0.1), tc + Vector3(0, TOP + 0.005, 0), L.FELT, Vector3.ZERO, false)
	var sqs: Array = []
	for k in N:
		sqs.append("n%d" % k)
	sqs.append_array(["red", "black", "odd", "even", "low", "high"])
	for sq in sqs:
		var r := square_rect(sq)
		var col := L.FELT.darkened(0.15)
		if sq.begins_with("n"):
			var nn := int(sq.substr(1))
			col = Color(0.1, 0.5, 0.25) if nn == 0 else (Color(0.7, 0.12, 0.12) if is_red(nn) else Color(0.12, 0.12, 0.14))
		elif sq == "red":
			col = Color(0.7, 0.12, 0.12)
		elif sq == "black":
			col = Color(0.12, 0.12, 0.14)
		Build.box(self, Vector3(r.size.x - 0.04, 0.012, r.size.y - 0.04), L.at(Vector3(r.get_center().x, TOP + 0.016, r.get_center().y)), col, Vector3.ZERO, false)
		if not Net.dedicated:
			var pl := Build.paint(self, label_of(sq), L.at(Vector3(r.get_center().x, TOP + 0.024, r.get_center().y + r.size.y * 0.28)), 28, Color(1, 0.95, 0.8))
			pl.pixel_size = 0.0045
	for i in CONS:
		_console(i)
	if not Net.dedicated:
		_build_wheel()
		_stack_mm = _chips_mm(Color.WHITE)
		_rim_mm = _chips_mm(Color(1, 1, 1))
		# (2026-11-29: no floating board over the wheel: the clock and your result are on the console LEDs;
		# the rules are on the {scores} card)
	# (the croupier figure is gone, 2026-12-04: the owner, "the npcs in here are just standing around... remove them")


## The chip stacks on the felt: one multimesh of stacks (a cylinder, scaled to the stack's height, in its
## owner's colour) and one of thin white stripes round them, so a stack reads as chips.
func _chips_mm(_c: Color) -> MultiMeshInstance3D:
	var mi := MultiMeshInstance3D.new()
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	var cm := CylinderMesh.new()
	cm.top_radius = 0.055
	cm.bottom_radius = 0.055
	cm.height = 1.0
	cm.radial_segments = 16
	mm.mesh = cm
	mm.instance_count = 160
	mm.visible_instance_count = 0
	mi.multimesh = mm
	var tm := StandardMaterial3D.new()
	tm.vertex_color_use_as_albedo = true
	tm.roughness = 0.5
	mi.material_override = tm
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	return mi


## Placeholder wheel (Layout.MODELS["roulette_wheel"] can replace it): origin = the wheel centre on the
## platform top, pocket k of ORDER at angle TAU*k/N counter-clockwise from +X. The returned node spins.
func _wheel_look(root: Node3D) -> Node3D:
	Build.cyl(root, L.WHEEL_R, 0.18, Vector3(0, 0.09, 0), Color(0.35, 0.2, 0.1), Vector3.ZERO, false)
	Build.cyl(root, L.WHEEL_R * 0.55, 0.22, Vector3(0, 0.11, 0), L.BRASS, Vector3.ZERO, false)
	Build.cyl(root, 0.12, 0.6, Vector3(0, 0.3, 0), L.BRASS, Vector3.ZERO, false)
	for k in N:
		var n: int = ORDER[k]
		var a := TAU * k / N
		var dir := Vector3(cos(a), 0, sin(a))
		var col := Color(0.1, 0.55, 0.25) if n == 0 else (Color(0.75, 0.1, 0.1) if is_red(n) else Color(0.1, 0.1, 0.12))
		var seg := Build.box(root, Vector3(0.55, 0.06, TAU * L.WHEEL_R * 0.8 / N - 0.03), dir * L.WHEEL_R * 0.78 + Vector3(0, 0.2, 0), col, Vector3.ZERO, false)
		seg.rotation.y = -a
		var div := Build.box(root, Vector3(0.5, 0.1, 0.03), Vector3(cos(a + PI / N), 0, sin(a + PI / N)) * L.WHEEL_R * 0.78 + Vector3(0, 0.24, 0), L.BRASS, Vector3.ZERO, false)
		div.rotation.y = -(a + PI / N)
		var l := Build.label(root, str(n), dir * L.WHEEL_R * 0.95 + Vector3(0, 0.25, 0), 40, Color(1, 1, 0.9), false)
		l.rotation = Vector3(-PI / 2, -a + PI / 2, 0)
		l.pixel_size = 0.006
	return root


func _build_wheel() -> void:
	_wheel = L.visual(self, "roulette_wheel", Transform3D(Basis(), L.at(L.WHEEL + Vector3(0, L.PLATFORM_H, 0))), _wheel_look)
	_ball = MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.13
	sm.height = 0.26
	_ball.mesh = sm
	_ball.material_override = Build.mat(Color(0.97, 0.97, 0.95))
	add_child(_ball)
	_ball.position = _wheel.position + Vector3(L.WHEEL_R * 0.92, 0.35, 0)


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


# ------------------------------------------------------------------ betting

func betting_open() -> bool:
	return phase == "bets"


## Within reach of one of the consoles.
func in_range(p) -> bool:
	for i in CONS:
		if p.global_position.distance_to(con_c(i)) <= Buttons.REACH + 0.3:
			return true
	return false


func legal(kind: String) -> bool:
	return is_square(kind)


func on_bet(pid: int, kind: String, amount: int) -> void:
	var p = game.players_by_peer.get(pid)
	var found := false
	for b in bets:
		if int(b.pid) == pid and str(b.sq) == kind:
			b.amt = int(b.amt) + amount
			found = true
	if not found:
		bets.append({"pid": pid, "sq": kind, "amt": amount, "col": p.color if p != null else Color.WHITE})
	st.bets += 1
	if timer < 0.0:
		timer = BET_TIME
	_dirty = true
	sfx("cs_chip_lay", square_pos(kind), 0.8, 1.0)


func button_enabled(pid: int, bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0 or i >= CONS:
		return false
	var k: String = sp[1]
	if kps[i].handles(bid):
		return true
	if k == "spin":
		return phase == "bets" and timer > HURRY and casino.held_on(id, pid) > 0 and not ready_to_spin.has(pid)
	return phase == "bets"


func on_button(pid: int, bid: String) -> void:
	var sp := _split(bid)
	var i: int = sp[0]
	var k: String = sp[1]
	var kp = kps[i]
	_con_of[pid] = i
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	if k == "spin":
		if phase == "bets" and timer > HURRY:
			ready_to_spin[pid] = true
			kp.flash(pid, "READY", Color(0.5, 1.0, 0.45), 1.5)
			if all_ready():
				timer = HURRY
				st.hurried += 1
				_dirty = true
				sfx("bell", L.at(L.WHEEL + Vector3(2.5, 1.5, 0)), 0.8, 1.2)
		return
	if not is_square(k):
		return
	if not kp.ok(pid, chips(pid)):
		kp.flash(pid, "NOT ENOUGH CHIPS" if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET else "BET %d-%d" % [MIN_BET, MAX_BET])
		if kp.value(pid) > chips(pid):
			casino.pity_check(pid)
		return
	var err: String = casino.try_bet(pid, id, k, kp.value(pid))
	kp.used(pid)
	if err == "limit":
		kp.flash(pid, "LIMIT %s ON THE TABLE" % Chips.fmt(limit))
	elif err == "balance":
		kp.flash(pid, "NOT ENOUGH CHIPS")
		casino.pity_check(pid)
	elif err == "closed":
		kp.flash(pid, "NO MORE BETS")


## Everyone with chips on the table has pressed SPIN NOW (nobody cuts anyone else's betting short).
func all_ready() -> bool:
	for pid in casino.escrow.get(id, {}):
		if int(casino.escrow[id][pid]) > 0 and not ready_to_spin.has(int(pid)):
			return false
	return true


func pick_pocket() -> int:
	return _rng.randi() % N


func tick(dt: float) -> void:
	match phase:
		"bets":
			if timer >= 0.0:
				timer -= dt
				if timer <= 0.0:
					_whistle()
		"spin":
			timer -= dt
			if timer <= 0.0:
				_resolve()
		"show":
			timer -= dt
			if timer <= 0.0:
				phase = "bets"
				timer = -1.0
				_dirty = true
	_send_t -= dt
	_refresh_t -= dt
	if (_dirty and _send_t <= 0.0) or _refresh_t <= 0.0:
		_dirty = false
		_send_t = 0.15
		_refresh_t = 1.0   # (the clock on the LEDs)
		var pb := packed_bets()
		if pb != _bets_sent:
			_bets_sent = pb
			bcast("_c_bets", [pb])   # (reliable, only when they change: the stacks on the felt)
		bcast("_c_state", [_state()])


func _whistle() -> void:
	phase = "spin"
	timer = SPIN_TIME
	pocket = pick_pocket()
	ready_to_spin.clear()
	st.spins += 1
	sfx("whistle", L.at(L.WHEEL + Vector3(2.5, 2, 0)), 1.2, 1.0)
	bcast("_c_spin", [pocket])
	_dirty = true


func _resolve() -> void:
	phase = "show"
	timer = SHOW_TIME
	last.push_front(pocket)
	if last.size() > 10:
		last.resize(10)
	var won := {}
	var staked := {}
	for b in bets:
		var pid := int(b.pid)
		var pay := payout(str(b.sq), pocket, int(b.amt))
		casino.settle(id, pid, int(b.amt), pay, false)
		won[pid] = int(won.get(pid, 0)) + pay
		staked[pid] = int(staked.get(pid, 0)) + int(b.amt)
	bets.clear()
	for pid in won:
		casino._flush(pid)
		var net := int(won[pid]) - int(staked[pid])
		var kp = kps[int(_con_of.get(pid, 0))]
		if int(won[pid]) > 0:
			kp.flash(pid, "WIN %s" % Chips.fmt(int(won[pid])), Color(0.5, 1.0, 0.45), 4.0)
			if net >= 20 * 25:
				callout("%s won %s on the wheel!" % [mode.pname_of(pid), Chips.fmt(net)])
		else:
			kp.flash(pid, "LOSE %s" % Chips.fmt(int(staked[pid])), Color(1, 0.4, 0.35), 3.0)
	sfx("cash" if not won.is_empty() else "tick", L.at(L.WHEEL + Vector3(0, 1, 0)), 1.0, 1.0)
	_dirty = true


## Gone: bets still on the felt come back (the spin hasn't started); once the ball's away they ride.
func on_gone(pid: int) -> bool:
	if phase != "bets":
		return false
	bets = bets.filter(func(b): return int(b.pid) != pid)
	ready_to_spin.erase(pid)
	_dirty = true
	return true


func teardown() -> void:
	bets.clear()   # (casino.teardown refunds the escrow)


## The clock, the phase and the last numbers: small, unreliable, 1 s refresh. The bets go separately
## (packed_bets, reliable): a busy felt (20-odd stacks) used to push this over the MTU, and a fragmented
## unreliable packet is lost whenever any piece is, so the stacks and YOURS on the LEDs went stale.
func _state() -> Dictionary:
	return {"ph": phase, "t": snappedf(maxf(timer, 0.0), 0.1), "last": last, "n": pocket if phase == "show" else -1}


## Every stack on the felt, 3 ints each: square code (0-18 a number, 100+ an outside bet), amount, pid.
func packed_bets() -> PackedInt32Array:
	var out := PackedInt32Array()
	for b in bets:
		var sq := str(b.sq)
		var code := int(sq.substr(1)) if sq.begins_with("n") else 100 + OUTSIDE.map(func(o): return o[0]).find(sq)
		out.append_array([code, int(b.amt), int(b.pid)])
	return out


static func square_of(code: int) -> String:
	return "n%d" % code if code < 100 else str(OUTSIDE[clampi(code - 100, 0, OUTSIDE.size() - 1)][0])


func on_join(pid: int) -> void:
	to_peer(pid, "_c_bets", [packed_bets()])
	to_peer(pid, "_c_state", [_state()])


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(s: Dictionary) -> void:
	s["bets"] = _bet_rows
	cs = s


## The stacks: [[square, amount, colour (the bettor's), pid]] (cs.bets, as the felt and the LEDs read it).
@rpc("authority", "call_remote", "reliable")
func _c_bets(pb: PackedInt32Array) -> void:
	var rows: Array = []
	for k in range(0, pb.size() - 2, 3):
		var pid := pb[k + 2]
		var p = game.players_by_peer.get(pid) if game != null else null
		rows.append([square_of(pb[k]), pb[k + 1], p.color if p != null and is_instance_valid(p) else Color.WHITE, pid])
	_bet_rows = rows
	cs["bets"] = rows


@rpc("authority", "call_remote", "reliable")
func _c_spin(n: int) -> void:
	AudioS.at("cs_roulette", L.at(L.WHEEL + Vector3(0, 1, 0)), 1.0)   # the ball rolling round, slowing, dropping in
	_spin_t = 0.0
	_spin_pocket = n
	_w0 = _wheel_a


@rpc("authority", "call_remote", "unreliable")
func _c_shake() -> void:
	_shake = 0.5


func _me_id() -> int:
	return Net.my_id() if multiplayer.has_multiplayer_peer() else 1


func _process(dt: float) -> void:
	if Net.dedicated or _wheel == null:
		return
	_shake = maxf(0.0, _shake - dt)
	var off := Vector3(sin(Time.get_ticks_msec() * 0.07), 0, cos(Time.get_ticks_msec() * 0.09)) * _shake * 0.06
	_wheel.position = L.at(L.WHEEL + Vector3(0, L.PLATFORM_H, 0)) + off
	var ball_a := 0.0
	var ball_r := L.WHEEL_R * 0.92
	var ball_y := 0.35
	if _spin_t >= 0.0:
		_spin_t += dt
		var u := clampf(_spin_t / (SPIN_TIME - 0.5), 0.0, 1.0)
		var ease := 1.0 - pow(1.0 - u, 3.0)
		_wheel_a = _w0 + ease * TAU * 3.0
		# The ball runs the other way round the rim, spirals in and drops into its pocket at the end
		var k := float(ORDER.find(_spin_pocket))
		var rel_end := TAU * k / N
		ball_a = _wheel_a + rel_end - (1.0 - ease) * TAU * 7.0
		ball_r = lerpf(L.WHEEL_R * 0.92, L.WHEEL_R * 0.78, smoothstep(0.6, 0.95, u))
		ball_y = 0.35 + absf(sin(u * 40.0)) * 0.12 * smoothstep(0.55, 0.75, u) * (1.0 - smoothstep(0.85, 1.0, u))
		if _spin_t > SPIN_TIME + SHOW_TIME:
			_spin_t = -1.0
	else:
		_wheel_a += dt * 0.15
		var k := float(ORDER.find(maxi(0, int(cs.get("n", _spin_pocket)))))
		ball_a = _wheel_a + TAU * k / N
		ball_r = L.WHEEL_R * 0.78 if int(cs.get("n", -1)) >= 0 else L.WHEEL_R * 0.92
		if int(cs.get("n", -1)) < 0:
			ball_a = 0.0
	_wheel.rotation.y = -_wheel_a
	_ball.position = _wheel.position + Vector3(cos(ball_a), 0, sin(ball_a)) * ball_r + Vector3(0, ball_y, 0)
	_draw_stacks()
	_draw_leds()


## Each stack stands in its square, one spot per player (up to 6 side by side in a square), a chip
## (1.2 cm) per 10 bet, at most 24 high.
const SPOTS := [Vector2(-0.3, -0.2), Vector2(0.0, -0.2), Vector2(0.3, -0.2), Vector2(-0.3, 0.15), Vector2(0.0, 0.15), Vector2(0.3, 0.15)]
var _stacks_drawn: Array = []


func _draw_stacks() -> void:
	var bl: Array = cs.get("bets", [])
	if bl == _stacks_drawn:
		return
	_stacks_drawn = bl.duplicate(true)
	var mm := _stack_mm.multimesh
	var rm := _rim_mm.multimesh
	var used := {}   # square -> spots taken
	var k := 0
	var kr := 0
	for b in bl:
		if k >= mm.instance_count:
			break
		var sq := str(b[0])
		var slot := int(used.get(sq, 0))
		used[sq] = slot + 1
		var r := square_rect(sq)
		var sp: Vector2 = SPOTS[slot % SPOTS.size()]
		var at := L.at(Vector3(r.get_center().x + sp.x * minf(r.size.x, 0.9), TOP + 0.022, r.get_center().y + sp.y * r.size.y))
		var chips_n := clampi(ceili(int(b[1]) / 10.0), 1, 24)
		var h := chips_n * 0.012
		mm.set_instance_transform(k, Transform3D(Basis().scaled(Vector3(1, h, 1)), at + Vector3(0, h * 0.5, 0)))
		mm.set_instance_color(k, b[2])
		k += 1
		for c in range(1, chips_n + 1, 2):   # (a white edge on every other chip)
			if kr >= rm.instance_count:
				break
			rm.set_instance_transform(kr, Transform3D(Basis().scaled(Vector3(1.04, 0.004, 1.04)), at + Vector3(0, c * 0.012 - 0.006, 0)))
			rm.set_instance_color(kr, Color(0.97, 0.95, 0.9))
			kr += 1
	mm.visible_instance_count = k
	rm.visible_instance_count = kr


## The clock LED on every console: SPIN IN 12 / PLACE BETS / NO MORE BETS / 17 RED, and your chips riding.
func _draw_leds() -> void:
	var ph := str(cs.get("ph", "bets"))
	var txt := ""
	var col := Color(1, 0.85, 0.3)
	if ph == "bets":
		var tl := float(cs.get("t", 0))
		txt = ("SPIN IN %d" % ceili(tl)) if tl > 0.0 else "PLACE BETS"
		col = Color(1, 0.4, 0.3) if tl > 0.0 and tl <= HURRY else Color(1, 0.85, 0.3)
	elif ph == "spin":
		txt = "NO MORE BETS"
		col = Color(1, 0.5, 0.3)
	else:
		var n := int(cs.get("n", 0))
		txt = "%d %s" % [n, "GREEN" if n == 0 else ("RED" if is_red(n) else "BLACK")]
		col = Color(0.4, 1, 0.5) if n == 0 else (Color(1, 0.35, 0.3) if is_red(n) else Color(0.9, 0.9, 0.9))
	var mine := 0
	for b in cs.get("bets", []):
		if int(b[3]) == _me_id():
			mine += int(b[1])
	if mine > 0 and ph != "show":
		txt += "\nYOURS %s" % Chips.fmt(mine)
	for lk in leds:
		lk.status = txt
		lk.status_col = col
		lk.redraw(0)


## Where your win pops up (casino.gd _c_result): over the wheel, where the spin camera looks.
func fx_pos(_pid: int) -> Vector3:
	return L.at(L.WHEEL + Vector3(0, 1.5, 1.0))


## The camera: while the wheel spins (and the number shows) and you're at the table, it looks down on the
## wheel and the betting table; between spins, after your first press at a console, it's at your eyes over
## that console (the felt and its stacks beyond it; you aim at the buttons). Walking away gives it back.
func focus_xf(p):
	var ph := str(cs.get("ph", "bets"))
	var d: Vector3 = p.global_position - L.C
	var near: bool = absf(d.x - L.ROU_TABLE.x) < L.ROU_SIZE.x * 0.5 + 1.5 and d.z > L.WHEEL.z - L.PLATFORM_R - 1.0 and d.z < L.ROU_TABLE.z + L.ROU_SIZE.y * 0.5 + 2.5
	if ph != "bets" and near and btn.engaged(id, 1.5):   # (only while you play here: never everyone with a bet down, 2026-11-29)
		return Transform3D(Basis(), L.at(L.WHEEL + Vector3(0, 4.6, 4.4))).looking_at(L.at(L.WHEEL + Vector3(0, 0.5, 0.4)), Vector3.UP)
	if not btn.engaged(id):
		return null
	var i: int = _split(str(btn.last_press.bid))[0]
	if i < 0 or i >= CONS:
		return null
	var c := con_c(i)
	return {"xf": Transform3D(Basis(), c + Vector3(0, 0.95, 0.95)).looking_at(c + Vector3(0, -0.12, -0.45), Vector3.UP), "key": i}


## Client: lit = I can press it now (bets only between spins; SPIN NOW only with a bet of mine down).
func button_lit(bid: String) -> bool:
	var sp := _split(bid)
	if sp[0] < 0:
		return false
	if kps[int(sp[0])].handles(bid):
		return true
	var ph := str(cs.get("ph", "bets"))
	if sp[1] == "spin":
		return ph == "bets" and float(cs.get("t", 0)) > HURRY and riding() > 0
	return ph == "bets"


## (No card, no prompt line: the consoles' LEDs, the stacks on the felt and the board over the wheel.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
