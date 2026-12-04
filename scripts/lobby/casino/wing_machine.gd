extends "res://scripts/lobby/casino/table.gd"
## Base for the Rec Room's one-player machines (HI-LO, KENO, TREEHOUSE CLIMB, CROSS THE STREET; casino.md
## 3.11-3.15). Each is a cabinet against a wall with a slanted console in front of it, built from machine
## buttons (casino/buttons.gd): the bet keypad + its LED + presets on the left, the game's own buttons on the
## right; a status LED on the cabinet says BET / the multiplier / the result, and results pop up over the
## machine. No floor pads, no screen text: the only screen text is the hover label of an aimed button.
##
## One player at a time: your first press takes the machine; walking out of reach frees it. A round:
##   PLAY      takes the keypad bet through casino.try_bet (chips into escrow) and starts the round
##   the game  steps the multiplier up (or busts: the stake is lost, settle(..., 0))
##   CASH OUT  pays floor(bet x multiplier) through casino.settle
## Walking away mid-round cashes out what you've got (the stake back if you haven't stepped yet); so do leaving the
## game (a disconnect) and the lobby ending (cash_up(), before the casino refunds the escrow).
##
## Machine space (root): +X toward the player, +Y up, +Z the player's left. The machine stands at L.at(spot)
## turned by `yaw` (0: faces +X, the west wall; 180: faces -X, the east wall).
## A game overrides: begin(pid) (the round dict is set up), act(pid, bid) (its own buttons), can(pid, bid) /
## lit(bid) (server / client: legal now?), view() (state for clients), draw() (client), and builds its own
## look in build_game().

const MIN_BET := 10
const MAX_BET := 100
const START_BET := 25

var spot := Vector3.ZERO     # casino space, floor
var yaw := 0.0
var root: Node3D
var kp
var title := ""
var tint := Color(0.9, 0.3, 0.3)
var desk_w := 1.5

# server
var player := 0
var rnd := {}                # the live round: {"pid", "bet", "mult", ...}; {} = none
var _rng := RandomNumberGenerator.new()
var _dirty := true
var st := {"rounds": 0, "bet": 0, "paid": 0, "cashouts": 0, "busts": 0}

# client
var cs := {}                 # the machine's state from the server ("own", "nm", "on", "bet", "mult", + the game's)
var _led: Label3D = null     # the status LED on the cabinet
var _pop: Label3D = null


func _init() -> void:
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = MAX_BET


func xf() -> Transform3D:
	return Transform3D(Basis(Vector3.UP, deg_to_rad(yaw)), L.at(spot))


## A machine-space point in world space.
func w(v: Vector3) -> Vector3:
	return xf() * v


func build() -> void:
	root = Node3D.new()
	root.name = "Machine"
	root.transform = xf()
	add_child(root)
	_console()
	build_game()
	if not Net.dedicated:
		_pop = Label3D.new()
		_pop.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		_pop.font_size = 72
		_pop.pixel_size = 0.006
		_pop.outline_size = 14
		_pop.no_depth_test = true
		_pop.render_priority = 3
		_pop.modulate.a = 0.0
		_pop.position = Vector3(0.4, 2.7, 0)
		root.add_child(_pop)
		draw()


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


func build_game() -> void:
	pass


# ------------------------------------------------------------------ the console (every peer: its buttons are pickable on the server)

const DESK := Vector3(0.64, 0.9, 0.0)
const TILT := 35.0
const DESK_DEPTH := 0.48


static func desk_n() -> Vector3:
	return Vector3(sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)), 0)


static func desk_d() -> Vector3:   # along the desk, toward the player
	return Vector3(cos(deg_to_rad(TILT)), -sin(deg_to_rad(TILT)), 0)


## A point on the desk top (machine space): u along it toward the player (0 = the middle), z across (+Z = left).
static func on_desk(u: float, z: float) -> Vector3:
	return DESK + desk_d() * u + Vector3(0, 0, z)


## A button on the desk (machine space u, z).
func desk_btn(bid: String, u: float, z: float, opts: Dictionary) -> Dictionary:
	return btn.add(self, bid, root, Buttons.face(on_desk(u, z), desk_n(), -desk_d()), opts)


func _console() -> void:
	var n := desk_n()
	var d := desk_d()
	var across := Vector3(0, 0, -1)
	var hw := desk_w * 0.5
	Build.collider(self, Vector3(0.42, 0.72, desk_w), w(Vector3(0.61, 0.36, 0)), yaw)
	kp = Keypad.new(btn, self, "", MIN_BET, MAX_BET, START_BET)
	kp.build_keys(root, on_desk(-0.138, hw - 0.06) + n * 0.002, across, d, n, 0.08, 0.092)
	# (2026-12-03: 0.135 wide between the keys and the presets: at 0.17 it ran 5 cm under the keypad's right
	# column, which hid "BET 10-100" and half the number)
	kp.build_led(root, on_desk(-0.07, hw - 0.357) + n * 0.001, -d, n, 0.135, 0.2)
	kp.build_presets(root, on_desk(-0.138, hw - 0.48), across, d, n, 0.08, 0.092)
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(desk_w, 0.05, DESK_DEPTH)
	top.mesh = bm
	top.material_override = Build.mat(tint.darkened(0.55))
	top.transform = Buttons.face(DESK - n * 0.025, n, -d)
	root.add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(desk_w + 0.02, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_desk(DESK_DEPTH * 0.5, 0.0) - n * 0.012, n, -d)
	root.add_child(trim)
	Build.box(root, Vector3(0.4, 0.78, desk_w), Vector3(0.6, 0.39, 0), tint.darkened(0.4), Vector3.ZERO, false)
	Build.box(root, Vector3(0.15, 0.18, desk_w), Vector3(0.47, 0.82, 0), tint.darkened(0.4), Vector3.ZERO, false)


## A label lying on the desk (u, z), reading toward the player.
func desk_text(text: String, u: float, z: float, h: float, col: Color) -> Label3D:
	if Net.dedicated:
		return null
	var l := Label3D.new()
	l.text = text
	l.font_size = 40
	l.pixel_size = h / 40.0
	l.modulate = col
	l.outline_size = 6
	l.outline_modulate = Color(0.08, 0.04, 0.03)
	l.double_sided = false
	l.transform = Buttons.face(on_desk(u, z) + desk_n() * 0.003, desk_n(), -desk_d()) * Transform3D(Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0)), Vector3.ZERO)
	root.add_child(l)
	return l


## The status LED: a dark screen on the cabinet face (machine space centre c, facing +X), w x h metres.
func build_led(c: Vector3, wd: float, ht: float) -> void:
	if Net.dedicated:
		return
	Build.box(root, Vector3(0.05, ht + 0.06, wd + 0.06), c + Vector3(-0.03, 0, 0), Color(0.12, 0.1, 0.1), Vector3.ZERO, false)
	L.glow(root, Vector3(0.02, ht, wd), c, Color(0.02, 0.04, 0.03), 0.2)
	_led = Label3D.new()
	_led.font_size = 64
	_led.pixel_size = ht * 0.28 / 64.0
	_led.outline_size = 0
	_led.double_sided = false
	_led.alpha_cut = Label3D.ALPHA_CUT_DISCARD
	_led.render_priority = 2
	_led.width = 4000
	_led.rotation_degrees.y = 90
	_led.position = c + Vector3(0.015, 0, 0)
	_led.set_meta("fit", wd * 0.92)
	root.add_child(_led)


var _hold := 0


## The LED's idle line (not while a result is held on it).
func led_idle(txt: String, col: Color) -> void:
	if Time.get_ticks_msec() >= _hold:
		led_text(txt, col)


## A result on the LED for `secs` (the idle line waits).
func led_hold(txt: String, col: Color, secs := 3.5) -> void:
	led_text(txt, col)
	_hold = Time.get_ticks_msec() + int(secs * 1000.0)


## The cabinet's status LED: three short lines (BET / the multiplier / the result), shrunk to fit.
func led_text(txt: String, col: Color) -> void:
	if _led == null:
		return
	_led.text = txt
	_led.modulate = col
	var longest := 0
	for ln in txt.split("\n"):
		longest = maxi(longest, ln.length())
	var em := 0.6 * _led.pixel_size * 64.0
	_led.scale = Vector3.ONE * minf(1.0, float(_led.get_meta("fit")) / maxf(0.001, longest * em))


# ------------------------------------------------------------------ server

func betting_open() -> bool:
	return rnd.is_empty()


func in_range(p) -> bool:
	return p.peer_id == player and p.global_position.distance_to(w(DESK)) <= Buttons.REACH + 0.3


func legal(kind: String) -> bool:
	return kind == "play"


## The bet is in escrow: the round starts.
func on_bet(pid: int, _kind: String, amount: int) -> void:
	rnd = {"pid": pid, "bet": amount, "mult": 1.0, "step": 0}
	st.rounds += 1
	st.bet += amount
	begin(pid)
	_dirty = true


func begin(_pid: int) -> void:
	pass


func act(_pid: int, _bid: String) -> void:
	pass


func can(_pid: int, _bid: String) -> bool:
	return true


## One player at a time (2026-12-03, fair play): the machine is its player's, or, before anyone has pressed
## anything, whoever stepped up to it first; nobody else can step in beside them.
func owner_of(_place: String) -> int:
	if player != 0:
		return player
	for o in btn.inside:
		if str(btn.inside[o].tid) == id:
			return int(o)
	return 0


func button_enabled(pid: int, bid: String) -> bool:
	if player != 0 and player != pid:
		return false   # someone else's machine: hands off
	if kp.handles(bid):
		return true
	return can(pid, bid)


func on_button(pid: int, bid: String) -> void:
	if player != pid:
		player = pid
		_dirty = true
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	act(pid, bid)


## PLAY: take the keypad's bet (LED messages when it can't).
func play(pid: int) -> bool:
	if not rnd.is_empty():
		return false
	if not kp.ok(pid, chips(pid)):
		if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET:
			kp.flash(pid, "NOT ENOUGH CHIPS")
			casino.pity_check(pid)
		else:
			kp.flash(pid, "BET %d-%d" % [MIN_BET, MAX_BET])
		return false
	var err: String = casino.try_bet(pid, id, "play", kp.value(pid))
	kp.used(pid)
	if err == "balance":
		kp.flash(pid, "NOT ENOUGH CHIPS")
		casino.pity_check(pid)
	return err == ""


## The round is won at `mult` (floored to 2 decimals): pays floor(bet x mult). Returns the payout.
func cash_out(why := "cash") -> int:
	if rnd.is_empty():
		return 0
	var pid := int(rnd.pid)
	var bet := int(rnd.bet)
	var mult := snapped_mult(float(rnd.mult))
	var pay := pay_of(bet, mult)
	casino.settle(id, pid, bet, pay, true)
	st.paid += pay
	st.cashouts += 1
	if pay > bet and is_inside_tree():   # (cash_up() at the lobby closing: nobody to flash at)
		kp.flash(pid, "WIN %s" % Chips.fmt(pay), Color(0.5, 1.0, 0.45), 3.0)
	if mult >= 20.0:
		callout("%s cashed out %s chips at %s on %s!" % [mode.pname_of(pid), Chips.fmt(pay), mult_s(mult), title])
	bcast("_c_end", [why, pay, mult])
	rnd = {}
	_dirty = true
	return pay


## The round is lost: the stake stays with the house.
func bust(why := "bust") -> void:
	if rnd.is_empty():
		return
	var pid := int(rnd.pid)
	casino.settle(id, pid, int(rnd.bet), 0, true)
	st.busts += 1
	bcast("_c_end", [why, 0, float(rnd.mult)])
	rnd = {}
	_dirty = true
	if casino.chips_of(pid) < MIN_BET:
		casino.pity_check(pid)


static func snapped_mult(m: float) -> float:
	return floorf(m * 100.0 + 0.0001) / 100.0


static func pay_of(bet: int, mult: float) -> int:
	return int(floor(bet * snapped_mult(mult) + 0.0001))


static func mult_s(m: float) -> String:
	return "x%.2f" % m if m < 100.0 else "x%d" % int(m)


func tick(_dt: float) -> void:
	if player != 0:
		var p = game.players_by_peer.get(player)
		if p == null or not is_instance_valid(p):
			walk_away()   # (gone: cashed out like walking off; casino.settle finds their wallet, 2026-12-03:
			player = 0    #  it used to give back only the stake, so a disconnect at x5 lost the x5)
			_dirty = true
		elif not casino.is_inside(p) or p.global_position.distance_to(w(DESK)) > Buttons.REACH + 0.6:
			walk_away()
			player = 0
			_dirty = true
	game_tick(_dt)
	if _dirty:
		_dirty = false
		bcast("_c_st", [state()])


func game_tick(_dt: float) -> void:
	pass


## Walked off mid-round: cash out what you've got (the stake back before your first step).
func walk_away() -> void:
	if rnd.is_empty():
		return
	if int(rnd.get("step", 0)) <= 0:
		rnd.mult = 1.0
	cash_out("away")


## Gone: tick() cashes the round out like walking off (the stake back before the first step); a decided
## round (a Keno draw shown) pays what it drew. Nothing is refunded early.
func on_gone(_pid: int) -> bool:
	return false


## The lobby is closing (casino.teardown calls this before it refunds the escrow): cash out like walking off.
func cash_up() -> void:
	walk_away()


func teardown() -> void:
	rnd = {}   # (cash_up() paid a live round; the casino refunds any escrow left)
	player = 0


func state() -> Dictionary:
	var s := {"own": player, "nm": mode.pname_of(player) if player != 0 else "", "on": not rnd.is_empty(),
		"bet": int(rnd.get("bet", 0)), "mult": float(rnd.get("mult", 1.0)), "step": int(rnd.get("step", 0))}
	s.merge(view(), true)
	return s


func view() -> Dictionary:
	return {}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_st", [state()])


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_st(s: Dictionary) -> void:
	cs = s
	draw()


@rpc("authority", "call_remote", "reliable")
func _c_end(why: String, pay: int, mult: float) -> void:
	ended(why, pay, mult)


func draw() -> void:
	pass


func ended(_why: String, _pay: int, _mult: float) -> void:
	pass


func mine() -> bool:
	return multiplayer.has_multiplayer_peer() and int(cs.get("own", 0)) == Net.my_id()


## Client: lit = it's mine (or free) and the game says it's legal now.
func button_lit(bid: String) -> bool:
	var own := int(cs.get("own", 0))
	if own != 0 and multiplayer.has_multiplayer_peer() and own != Net.my_id():
		return false
	if kp.handles(bid):
		return true
	return lit(bid)


func lit(_bid: String) -> bool:
	return true


## Pop a line of text over the machine: it springs up, floats, fades.
func pop(text: String, c: Color, size := 1.0, life := 2.0) -> void:
	if _pop == null:
		return
	if _pop.has_meta("tw"):
		var old: Tween = _pop.get_meta("tw")
		if old != null and old.is_valid():
			old.kill()
	_pop.text = text
	_pop.modulate = c
	_pop.outline_modulate = Color(c.r * 0.25, c.g * 0.12, 0.05, 1.0)
	_pop.position = Vector3(0.5, 2.45, 0)
	_pop.scale = Vector3.ONE * 0.2 * size
	var tw := _pop.create_tween()
	tw.tween_property(_pop, "scale", Vector3.ONE * size * 1.2, 0.16).set_ease(Tween.EASE_OUT)
	tw.tween_property(_pop, "scale", Vector3.ONE * size, 0.12)
	tw.parallel().tween_property(_pop, "position:y", 2.75, life).set_ease(Tween.EASE_OUT)
	tw.tween_property(_pop, "modulate:a", 0.0, 0.35)
	_pop.set_meta("tw", tw)


## A little kid figure (blocky, cartoon: legs, a striped shirt, a head, a red cap), facing +X. Client only.
static func make_kid(shirt := Color(1.0, 0.45, 0.2)) -> Node3D:
	var k := Node3D.new()
	k.name = "Kid"
	Build.box(k, Vector3(0.05, 0.12, 0.05), Vector3(0, 0.06, 0.035), Color(0.2, 0.3, 0.65), Vector3.ZERO, false)
	Build.box(k, Vector3(0.05, 0.12, 0.05), Vector3(0, 0.06, -0.035), Color(0.2, 0.3, 0.65), Vector3.ZERO, false)
	Build.box(k, Vector3(0.09, 0.13, 0.14), Vector3(0, 0.185, 0), shirt, Vector3.ZERO, false)
	Build.box(k, Vector3(0.095, 0.035, 0.145), Vector3(0, 0.2, 0), Color(1, 1, 1), Vector3.ZERO, false)
	var head := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.07
	sm.height = 0.14
	head.mesh = sm
	head.material_override = Build.mat(Color(1.0, 0.8, 0.62))
	head.position = Vector3(0, 0.32, 0)
	k.add_child(head)
	Build.box(k, Vector3(0.1, 0.03, 0.12), Vector3(0.03, 0.37, 0), Color(0.9, 0.15, 0.15), Vector3.ZERO, false)
	for s in [-1.0, 1.0]:   # eyes, toward +X
		Build.box(k, Vector3(0.01, 0.018, 0.012), Vector3(0.068, 0.33, s * 0.025), Color(0.05, 0.05, 0.05), Vector3.ZERO, false)
	k.scale = Vector3.ONE * 1.25
	return k


## A coin burst out of the machine toward the player (wins).
func coins(amount := 40) -> void:
	if Net.dedicated or root == null:
		return
	var p := Fx.emitter({"amount": amount, "life": 1.2, "vel": [2.0, 3.8], "dir": Vector3(0.7, 1.0, 0).normalized(), "spread": 30.0,
		"grav": Vector3(0, -9.8, 0), "scale": [0.8, 1.2], "one_shot": true, "burst": 0.85, "box": Vector3(0.05, 0.05, 0.3)})
	var coin := CylinderMesh.new()
	coin.top_radius = 0.045
	coin.bottom_radius = 0.045
	coin.height = 0.012
	coin.radial_segments = 10
	coin.rings = 1
	coin.material = L.glow_mat(Color(1.0, 0.78, 0.2), 1.3)
	p.draw_pass_1 = coin
	p.position = Vector3(0.5, 1.0, 0)
	root.add_child(p)
	p.emitting = true
	p.finished.connect(p.queue_free)


## The standard win / loss show at the end of a round (pop + sounds + coins).
func show_end(why: String, pay: int, mult: float, lose_text := "BUSTED!") -> void:
	var at := w(Vector3(0.5, 1.6, 0))
	if pay > 0 and mult > 1.0:
		var big := mult >= 5.0
		pop(("BIG WIN!\n" if big else "WIN!  ") + Chips.fmt(pay), Color(1, 0.9, 0.3), 1.1 if big else 0.85, 3.0 if big else 2.0)
		AudioS.at("slot_bigwin" if big else "slot_win", at, 1.1 if big else 0.9, 1.0)
		AudioS.at("slot_coins", at, 0.9, 1.0)
		coins(70 if big else 35)
	elif pay > 0:
		pop("+%s" % Chips.fmt(pay), Color(1, 0.95, 0.6), 0.7, 1.5)
		AudioS.at("cash", at, 0.7, 1.0)
	else:
		pop(lose_text, Color(1, 0.45, 0.35), 0.9, 2.0)
		AudioS.at("trombone", at, 0.6, 1.0)


## The camera: after your first press, at your eyes in front of the console (casino.gd focus_now).
func focus_xf(_p):
	if not btn.engaged(id):
		return null
	return {"xf": Transform3D(Basis(), w(cam_from())).looking_at(w(cam_to()), Vector3.UP), "key": id}


func cam_from() -> Vector3:
	return Vector3(1.75, 1.78, 0.0)


func cam_to() -> Vector3:
	return Vector3(0.45, 1.15, 0.0)


## Where you stand to play (labs, bots), world space.
func stand_pos() -> Vector3:
	return w(Vector3(1.55, 1.0, 0.0))


## Walk-up zone (casino_layout): in front of the console.
func zone_at(pos: Vector3) -> bool:
	var d := xf().affine_inverse() * pos
	return d.x > 0.9 and d.x < 2.3 and absf(d.z) < desk_w * 0.5 and d.y < 2.0


## (No card, no prompt line: the machine says it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
