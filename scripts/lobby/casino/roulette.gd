extends "res://scripts/lobby/casino/table.gd"
## THE BIG WHEEL OF MAYBE (casino.md 3.2): a giant 19-pocket wheel on a platform, bet on by WALKING.
## Stand on a square of the 10 x 4 m mat and press {use} to drop a chip token there ({grab} changes the
## chip: 10/25/50/100). Tokens are server-side positions (no entities), drawn in their owner's colour:
## a token stays exactly where it was dropped: nobody (you included) can kick, move or take it. When Aunt
## Dot blows the whistle the square each token sits on is its bet, paid to whoever dropped it.
## (0.9.2 let anyone walking through a token drag it along, its owner too: walking off the mat after
## betting dragged your own chip off it, so winning bets were lost. Owner's call 2026-11-29: players
## can't touch other people's bets at all.)
## The spin (network review): the server picks the pocket with its own RNG and sends one event
## {pocket}; every client spins the wheel and drops the ball into that pocket. The platform shakes when
## slapped (once per spin each; cosmetic: the server already knows where it lands).
## Rules: 0 and 1..18. A number pays 17:1; RED/BLACK, ODD/EVEN, 1-9/10-18 pay 1:1; 0 takes the even bets.

const N := 19
const ORDER := [0, 11, 4, 15, 2, 13, 6, 17, 8, 1, 12, 5, 16, 3, 14, 7, 18, 9, 10]   # pockets round the wheel
const REDS := [1, 3, 5, 7, 9, 12, 14, 16, 18]
const CHIPS := [10, 25, 50, 100]
const BET_TIME := 20.0         # once the first token is down
const SPIN_TIME := 7.5
const SHOW_TIME := 4.0

var phase := "bets"            # bets -> spin -> show -> bets
var timer := -1.0
var tokens: Array = []         # [{"pid", "amt", "x", "z", "col"}] (casino coordinates)
var pocket := -1
var last: Array = []
var _step := {}                # pid -> chip index
var _shook := {}
var _rng := RandomNumberGenerator.new()
var _dirty := false
var _send_t := 0.0
var _refresh_t := 0.0
var st := {"spins": 0, "lost_off": 0, "tokens": 0}

# client
var cs := {}                   # client: the table state
var _wheel: Node3D = null
var _ball: MeshInstance3D = null
var _spin_t := -1.0
var _spin_pocket := 0
var _wheel_a := 0.0
var _w0 := 0.0
var _tok_mm: MultiMeshInstance3D = null
var _tok_l: Array = []
var _board: Label3D = null
var _shake := 0.0


func _init() -> void:
	id = "roulette"
	steps = CHIPS
	limit = 1000


static func is_red(n: int) -> bool:
	return REDS.has(n)


## The bet a point on the mat is (casino coordinates), or "" off the mat.
static func square_at(x: float, z: float) -> String:
	var lx := x - (L.MAT.x - L.MAT_SIZE.x * 0.5)
	var lz := z - (L.MAT.z - L.MAT_SIZE.y * 0.5)
	if lx < 0.0 or lx >= L.MAT_SIZE.x or lz < 0.0 or lz >= L.MAT_SIZE.y:
		return ""
	var row := int(lz)
	match row:
		0:
			return "n%d" % (1 + mini(8, int(lx / (L.MAT_SIZE.x / 9.0))))
		1:
			return "n%d" % (10 + mini(8, int(lx / (L.MAT_SIZE.x / 9.0))))
		2:
			return ["n0", "red", "black"][mini(2, int(lx / (L.MAT_SIZE.x / 3.0)))]
		_:
			return ["odd", "even", "low", "high"][mini(3, int(lx / (L.MAT_SIZE.x / 4.0)))]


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


func build() -> void:
	# The mat, painted square by square
	var x0 := L.MAT.x - L.MAT_SIZE.x * 0.5
	var z0 := L.MAT.z - L.MAT_SIZE.y * 0.5
	Build.box(self, Vector3(L.MAT_SIZE.x + 0.3, 0.02, L.MAT_SIZE.y + 0.3), L.at(L.MAT + Vector3(0, 0.01, 0)), L.BRASS, Vector3.ZERO, false)
	for row in 4:
		var cells := 9 if row < 2 else (3 if row == 2 else 4)
		var w := L.MAT_SIZE.x / cells
		for k in cells:
			var cx := x0 + w * (k + 0.5)
			var cz := z0 + row + 0.5
			var sq := square_at(cx, cz)
			var col := L.FELT
			if sq.begins_with("n"):
				var n := int(sq.substr(1))
				col = Color(0.1, 0.5, 0.25) if n == 0 else (Color(0.7, 0.12, 0.12) if is_red(n) else Color(0.12, 0.12, 0.14))
			elif sq == "red":
				col = Color(0.7, 0.12, 0.12)
			elif sq == "black":
				col = Color(0.12, 0.12, 0.14)
			Build.box(self, Vector3(w - 0.06, 0.025, 0.94), L.at(Vector3(cx, 0.015, cz)), col, Vector3.ZERO, false)
			if not Net.dedicated:
				Build.paint(self, label_of(sq), L.at(Vector3(cx, 0.03, cz)), 64 if sq.begins_with("n") else 56, Color(1, 0.95, 0.8))
	if not Net.dedicated:
		_build_wheel()
		_tok_mm = MultiMeshInstance3D.new()
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.use_colors = true
		var cm := CylinderMesh.new()
		cm.top_radius = 0.16
		cm.bottom_radius = 0.16
		cm.height = 0.08
		mm.mesh = cm
		mm.instance_count = 64
		mm.visible_instance_count = 0
		_tok_mm.multimesh = mm
		var tm := StandardMaterial3D.new()
		tm.vertex_color_use_as_albedo = true
		_tok_mm.material_override = tm
		add_child(_tok_mm)
		_board = Build.label(self, "", L.at(L.WHEEL + Vector3(0, 3.5, 0)), 30, Color(1, 0.95, 0.8))
		_board.pixel_size = 0.006
	L.npc(self, "character-female-b", L.at(L.WHEEL + Vector3(L.PLATFORM_R + 0.5, 0, 0.6)), -60.0)
	Build.hint(self, "AUNT DOT", L.at(L.WHEEL + Vector3(L.PLATFORM_R + 0.5, 2.1, 0.6)), 20, Color(1, 0.85, 0.7), 9.0)
	key_hint("Stand on a square, {use} drop a chip there", L.at(L.MAT + Vector3(0, 1.6, 2.6)), 6.0)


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


func in_range(p) -> bool:
	var d: Vector3 = p.global_position - L.C
	return square_at(d.x, d.z) != "" and d.y < 1.6


func legal(kind: String) -> bool:
	return kind == "tok"


func on_bet(pid: int, _kind: String, amount: int) -> void:
	var p = game.players_by_peer.get(pid)
	var d: Vector3 = p.global_position - L.C
	var f := Vector3.ZERO   # (right under your feet: the square the prompt named)
	tokens.append({"pid": pid, "amt": amount, "x": d.x + f.x, "z": d.z + f.z, "col": p.color})
	st.tokens += 1
	if timer < 0.0:
		timer = BET_TIME
	_dirty = true
	sfx("tick", p.global_position, 0.8, 1.2)


func pick_pocket() -> int:
	return _rng.randi() % N


func tick(dt: float) -> void:
	for p in inside_players():
		var pid: int = p.peer_id
		var pr := pressed(pid)
		var d: Vector3 = p.global_position - L.C
		var on_mat := square_at(d.x, d.z) != "" and d.y < 1.6
		if on_mat and phase == "bets" and p.grab_target == null:
			if pr & 2:
				_step[pid] = (int(_step.get(pid, 1)) + 1) % CHIPS.size()
				note(pid, "Chip: %d" % CHIPS[_step[pid]], false)
				p.grab_lock = true
			if pr & 8:
				var err: String = casino.try_bet(pid, id, "tok", CHIPS[int(_step.get(pid, 1))])
				if err == "balance":
					note(pid, "Not enough chips", false)
					casino.pity_check(pid)
				elif err == "limit":
					note(pid, "Table limit: %d on the mat" % limit, false)
		if phase == "spin" and (pr & 4) and not _shook.has(pid) and p.global_position.distance_to(L.at(L.WHEEL)) < L.PLATFORM_R + 1.2:
			_shook[pid] = true
			bcast("_c_shake", [])
			sfx("clunk", L.at(L.WHEEL + Vector3(0, 0.6, 0)), 1.3, 0.6)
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
		_refresh_t = 3.0
		bcast("_c_state", [_state()])


func _whistle() -> void:
	phase = "spin"
	timer = SPIN_TIME
	pocket = pick_pocket()
	_shook.clear()
	st.spins += 1
	sfx("whistle", L.at(L.WHEEL + Vector3(2.5, 2, 0)), 1.2, 1.0)
	for p in inside_players():
		if p.global_position.distance_to(L.at(L.MAT)) < 9.0:
			note(p.peer_id, "Aunt Dot: \"NO MORE BETS!\"", false)
	bcast("_c_spin", [pocket])
	_dirty = true


func _resolve() -> void:
	phase = "show"
	timer = SHOW_TIME
	last.push_front(pocket)
	if last.size() > 10:
		last.resize(10)
	var won := {}
	for t in tokens:
		var pid := int(t.pid)
		var sq := square_at(float(t.x), float(t.z))
		var pay := payout(sq, pocket, int(t.amt)) if sq != "" else 0
		if sq == "":
			st.lost_off += 1
		casino.settle(id, pid, int(t.amt), pay, false)
		won[pid] = int(won.get(pid, 0)) + pay - int(t.amt)
	tokens.clear()
	for pid in won:
		casino._flush(pid)
		if int(won[pid]) > 0:
			note(pid, "%d %s!  +%s chips" % [pocket, "GREEN" if pocket == 0 else ("RED" if is_red(pocket) else "BLACK"), Chips.fmt(int(won[pid]))], true)
			if int(won[pid]) >= 20 * 25:
				callout("%s won %s on the wheel!" % [mode.pname_of(pid), Chips.fmt(int(won[pid]))])
	sfx("cash" if not won.is_empty() else "tick", L.at(L.WHEEL + Vector3(0, 1, 0)), 1.0, 1.0)
	_dirty = true


func teardown() -> void:
	tokens.clear()   # (casino.teardown refunds the escrow)


func _state() -> Dictionary:
	var toks: Array = []
	for t in tokens:
		toks.append([snappedf(float(t.x), 0.01), snappedf(float(t.z), 0.01), int(t.amt), t.col])
	return {"ph": phase, "t": snappedf(maxf(timer, 0.0), 0.1), "tok": toks, "last": last, "n": pocket if phase == "show" else -1}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])


func my_state(p) -> Dictionary:
	return {"rchip": CHIPS[int(_step.get(p.peer_id, 1))]}


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(s: Dictionary) -> void:
	cs = s


@rpc("authority", "call_remote", "reliable")
func _c_spin(n: int) -> void:
	_spin_t = 0.0
	_spin_pocket = n
	_w0 = _wheel_a


@rpc("authority", "call_remote", "unreliable")
func _c_shake() -> void:
	_shake = 0.5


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
	# Tokens
	var toks: Array = cs.get("tok", [])
	var mm := _tok_mm.multimesh
	mm.visible_instance_count = mini(toks.size(), mm.instance_count)
	for i in mm.visible_instance_count:
		var t: Array = toks[i]
		mm.set_instance_transform(i, Transform3D(Basis(), L.at(Vector3(float(t[0]), 0.07, float(t[1])))))
		mm.set_instance_color(i, t[3])
	# Board: last 10, the phase
	var ph := str(cs.get("ph", "bets"))
	var txt := "THE BIG WHEEL OF MAYBE\n"
	if ph == "bets":
		txt += ("BETS CLOSE IN %d" % ceili(float(cs.get("t", 0)))) if float(cs.get("t", 0)) > 0.0 else "PLACE YOUR BETS"
	elif ph == "spin":
		txt += "NO MORE BETS"
	else:
		var n := int(cs.get("n", 0))
		txt += "%d %s" % [n, "GREEN" if n == 0 else ("RED" if is_red(n) else "BLACK")]
	var ls: Array = []
	for n in cs.get("last", []):
		ls.append(str(n))
	txt += "\nlast: " + " ".join(PackedStringArray(ls))
	_board.text = txt


## The camera: while the wheel spins (and the number shows) and you're at the table, it looks down on the
## wheel from above the mat; the orbit camera comes back when the next betting round opens or you walk off.
func focus_xf(p):
	var ph := str(cs.get("ph", "bets"))
	var d: Vector3 = p.global_position - L.C
	if ph == "bets" or absf(d.x) > L.MAT_SIZE.x * 0.5 + 1.5 or d.z < L.WHEEL.z - L.PLATFORM_R - 1.0 or d.z > L.MAT.z + L.MAT_SIZE.y * 0.5 + 1.5:
		return null
	return Transform3D(Basis(), L.at(L.WHEEL + Vector3(0, 4.6, 4.4))).looking_at(L.at(L.WHEEL + Vector3(0, 0.5, 0.4)), Vector3.UP)


func panel(p) -> Dictionary:
	var d: Vector3 = p.global_position - L.C
	var sq := square_at(d.x, d.z)
	var watching := riding() > 0 and focus_xf(p) != null
	if (sq == "" or d.y > 1.6) and not watching:
		return {}
	var ph := str(cs.get("ph", "bets"))
	var card := {"title": "THE BIG WHEEL OF MAYBE", "how": "Stand on a square and drop chips; at the whistle the wheel picks a number. A number pays 17:1, the rest 1:1.",
		"bet": "Chip %d    on the mat %d" % [int(casino.me.get("rchip", 25)), riding()]}
	if ph != "bets":
		card.keys = "NO MORE BETS: the wheel is spinning"
		card.hot = true
	else:
		if float(cs.get("t", 0.0)) > 0.0:
			card.bet += "    whistle in %d s" % ceili(float(cs.t))
		card.keys = "{use} drop a chip on %s    {grab} change chip" % label_of(sq) if sq != "" else ""
	return card


func prompt(p) -> String:
	var d: Vector3 = p.global_position - L.C
	var sq := square_at(d.x, d.z)
	if sq == "" or d.y > 1.6:
		return ""
	if str(cs.get("ph", "bets")) != "bets":
		return "NO MORE BETS"
	return "{use} drop a chip on %s    {grab} change chip" % label_of(sq)
