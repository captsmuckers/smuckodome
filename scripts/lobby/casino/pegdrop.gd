extends "res://scripts/lobby/casino/table.gd"
## THE HUMAN PEG DROP (casino.md 3.7): a 9 m peg board in the north-east corner, and YOU are the ball.
## Stand on the pad in front of it and press {use}: 50 chips, up you go (where you stood along the pad is
## where you drop in, along the top). You tumble down real padded pegs (your own body, real physics: no
## extra entities) into one of 7 slots: 0x 1x 3x 10x 3x 1x 0x. Anyone can pay and drop in after you to
## knock you sideways. Stuck on a peg for 3 s: a padded boot shoves you. The slot is read when you've
## been in it for 0.5 s; then you're popped out the front. Drunk players bounce more (express lane).

const PAYS := [0, 1, 3, 10, 3, 1, 0]
const COST := 50
const W := 6.0                 # board width (x)
const H := 9.0
const DEPTH := 1.1
const PEG_R := 0.17
const ROW_GAP := 1.15
const PEG_GAP := 1.8
const SLOT_H := 1.0
const STUCK := 2.0
const SETTLE := 0.5

var riders := {}               # pid -> {"t", "still", "slot", "in_t", "stake"}
var st := {"drops": 0, "paid": 0, "boots": 0, "slots": [0, 0, 0, 0, 0, 0, 0], "max_ride": 0.0}


func _init() -> void:
	id = "pegdrop"
	steps = [COST]
	limit = COST


static func x0() -> float:
	return L.PEG.x - W * 0.5


static func board_z() -> float:
	return L.PEG.z


static func pad_pos() -> Vector3:
	return L.at(Vector3(L.PEG.x, 0, board_z() + DEPTH * 0.5 + 0.55))


func on_pad(pos: Vector3) -> bool:
	var d := pos - pad_pos()
	return absf(d.x) < W * 0.5 and absf(d.z) < 0.6 and d.y < 2.0


static func slot_of(x: float) -> int:
	return clampi(int((x - x0()) / (W / 7.0)), 0, 6)


var _slick: PhysicsMaterial


func build() -> void:
	_slick = PhysicsMaterial.new()   # padded, bouncy, slippery pegs: nobody balances on one for long
	_slick.friction = 0.0
	_slick.bounce = 0.55
	var c := L.at(Vector3(L.PEG.x, 0, board_z()))
	var bz := c.z
	# Glass front + back panel (solid, tall), side walls
	Build.collider(self, Vector3(W + 0.4, H + 1.0, 0.1), Vector3(c.x, (H + 1.0) * 0.5, bz + DEPTH * 0.5 + 0.05))
	Build.collider(self, Vector3(W + 0.4, H + 1.0, 0.1), Vector3(c.x, (H + 1.0) * 0.5, bz - DEPTH * 0.5 - 0.05))
	for s in [-1.0, 1.0]:
		Build.collider(self, Vector3(0.15, H + 1.0, DEPTH + 0.2), Vector3(c.x + s * (W * 0.5 + 0.075), (H + 1.0) * 0.5, bz))
	# Pegs (solid cylinders, axis through the board)
	var rows := int((H - SLOT_H - 1.6) / ROW_GAP)
	for r in rows:
		var y := SLOT_H + 0.9 + r * ROW_GAP
		var off := (PEG_GAP * 0.5) if r % 2 else 0.0
		var x := x0() + 0.45 + off
		while x < x0() + W - 0.3:
			var peg := Build.cyl(self, PEG_R, DEPTH, Vector3(x, y, bz), Color(0.95, 0.4, 0.5), Vector3(90, 0, 0))
			if peg is StaticBody3D:
				(peg as StaticBody3D).physics_material_override = _slick
			x += PEG_GAP
	# Slot dividers
	for k in range(1, 7):
		var dv := Build.box(self, Vector3(0.08, SLOT_H, DEPTH), Vector3(x0() + k * W / 7.0, SLOT_H * 0.5, bz), Color(0.9, 0.9, 0.95))
		if dv is StaticBody3D:
			(dv as StaticBody3D).physics_material_override = _slick
	L.visual(self, "peg_drop", Transform3D(Basis(), c), _look)
	Build.box(self, Vector3(W, 0.02, 1.0), pad_pos() + Vector3(0, 0.012, 0), Color(0.85, 0.65, 0.2), Vector3.ZERO, false)
	Build.paint(self, "HUMAN PEG DROP  %d" % COST, pad_pos() + Vector3(0, 0.025, 0), 60, Color(0.25, 0.1, 0.05))
	key_hint("{use} pay %d and drop in (where you stand is where you fall)" % COST, pad_pos() + Vector3(0, 2.2, 0.3), 6.0)


## Placeholder look (Layout.MODELS["peg_drop"]): origin = the bottom centre of the board.
func _look(root: Node3D) -> void:
	Build.box(root, Vector3(W + 0.4, H + 0.6, 0.06), Vector3(0, (H + 0.6) * 0.5, -DEPTH * 0.5 - 0.05), Color(0.2, 0.12, 0.25), Vector3.ZERO, false)
	var glass := Color(0.8, 0.9, 1.0, 0.18)
	Build.box(root, Vector3(W + 0.4, H + 0.6, 0.03), Vector3(0, (H + 0.6) * 0.5, DEPTH * 0.5 + 0.05), glass, Vector3.ZERO, false)
	for s in [-1.0, 1.0]:
		Build.box(root, Vector3(0.15, H + 0.6, DEPTH + 0.2), Vector3(s * (W * 0.5 + 0.075), (H + 0.6) * 0.5, 0), L.BRASS, Vector3.ZERO, false)
	for k in 7:
		var x := -W * 0.5 + (k + 0.5) * W / 7.0
		var col := Color(1, 0.85, 0.2) if PAYS[k] == 10 else (Color(0.5, 0.9, 0.5) if PAYS[k] > 0 else Color(0.5, 0.5, 0.55))
		Build.box(root, Vector3(W / 7.0 - 0.1, 0.03, DEPTH), Vector3(x, 0.02, 0), col, Vector3.ZERO, false)
		var l := Build.label(root, "%dx" % PAYS[k], Vector3(x, SLOT_H + 0.25, DEPTH * 0.5 + 0.09), 48, col.lightened(0.3), false)
		l.pixel_size = 0.008
	L.neon(root, "HUMAN PEG DROP", Vector3(0, H + 0.2, DEPTH * 0.5 + 0.1), 70, Color(1, 0.4, 0.7))


func betting_open() -> bool:
	return true


func in_range(p) -> bool:
	return on_pad(p.global_position) and not riders.has(p.peer_id)


func legal(kind: String) -> bool:
	return kind == "drop"


func on_bet(pid: int, _kind: String, amount: int) -> void:
	var p = game.players_by_peer.get(pid)
	var x := clampf(p.global_position.x, L.C.x + x0() + 0.4, L.C.x + x0() + W - 0.4)
	mode.respawn(p, Vector3(x, H - 0.3, L.C.z + board_z()))
	to_peer(pid, "_c_fade", [])
	p.knock(60.0)   # limp for the ride (cleared when the slot reads)
	var drunk: bool = casino.bar != null and casino.bar.level_of(pid) >= 2
	p.apply_central_impulse(Vector3(randf_range(-1, 1) * (3.0 if drunk else 1.0), 0, 0) * p.mass)
	riders[pid] = {"t": 0.0, "still": 0.0, "slot": -1, "in_t": 0.0, "stake": amount, "drunk": drunk}
	st.drops += 1


@rpc("authority", "call_remote", "reliable")
func _c_fade() -> void:
	casino._c_fade()


func tick(dt: float) -> void:
	for p in inside_players():
		if (pressed(p.peer_id) & 8) and p.grab_target == null and casino.seat_of(p).is_empty() and on_pad(p.global_position):
			var err: String = casino.try_bet(p.peer_id, id, "drop", COST)
			if err == "balance":
				note(p.peer_id, "The Peg Drop costs %d chips" % COST, false)
				casino.pity_check(p.peer_id)
	for pid in riders.keys():
		var p = game.players_by_peer.get(pid)
		var r: Dictionary = riders[pid]
		if p == null or not is_instance_valid(p):
			casino.refund(id, pid)
			riders.erase(pid)
			continue
		r.t = float(r.t) + dt
		st.max_ride = maxf(float(st.max_ride), float(r.t))
		var d: Vector3 = p.global_position - L.C
		p.knocked = maxf(p.knocked, 0.5)
		if r.drunk and p.linear_velocity.y < -0.5 and randf() < 0.02:
			p.linear_velocity.x *= 1.4   # the express lane
		if absf(d.z - board_z()) > DEPTH or d.x < x0() - 0.6 or d.x > x0() + W + 0.6:
			_done(p, -1)   # out of the board somehow: refund
			continue
		if d.y < SLOT_H + 0.6:   # (in a slot, or lying on a divider: the slot your middle is over)
			var s := slot_of(d.x)
			if s == int(r.slot):
				r.in_t = float(r.in_t) + dt
			else:
				r.slot = s
				r.in_t = 0.0
			r.zone_t = float(r.get("zone_t", 0.0)) + dt
			if float(r.in_t) >= SETTLE or float(r.zone_t) > 2.5:   # (lying across a divider: the slot your middle is over)
				_done(p, s)
				continue
		else:
			# Not getting any lower for a while (balanced on a peg, wedged, jiggling): the padded boot
			if d.y < float(r.get("low", 99.0)) - 0.4:
				r.low = d.y
				r.still = 0.0
			else:
				r.still = float(r.still) + dt
			if float(r.still) > STUCK:
				r.still = 0.0
				r.low = d.y
				st.boots += 1
				p.apply_central_impulse(Vector3((1.0 if randf() < 0.5 else -1.0) * randf_range(3.0, 5.0), 2.0, 0) * p.mass)
				sfx("oof", p.global_position, 0.8, 1.2)
		if float(r.t) > 40.0:
			_done(p, slot_of(d.x))


func _done(p, slot: int) -> void:
	var pid: int = p.peer_id
	var r: Dictionary = riders[pid]
	riders.erase(pid)
	p.knocked = 0.0
	if slot < 0:
		casino.refund(id, pid)
	else:
		var pay := int(r.stake) * int(PAYS[slot])
		st.slots[slot] = int(st.slots[slot]) + 1
		st.paid += pay
		casino.settle(id, pid, int(r.stake), pay, true)
		note(pid, "PEG DROP: %dx!%s" % [PAYS[slot], ("  +%d chips" % pay) if pay > 0 else ""], PAYS[slot] >= 10)
		if PAYS[slot] >= 10:
			callout("%s hit the 10x slot on the Human Peg Drop!" % p.pname)
		sfx("cash" if pay > 0 else "trombone", p.global_position, 1.0, 1.0)
	mode.respawn(p, pad_pos() + Vector3(clampf(p.global_position.x - pad_pos().x, -2.5, 2.5), 1.0, 0.2))


func teardown() -> void:
	riders.clear()


func my_state(p) -> Dictionary:
	return {"peg": riders.has(p.peer_id)}


## The camera: while you ride, it frames the board face on and follows you down; you land, it lets go.
func focus_xf(p):
	if not bool(casino.me.get("peg", false)):
		return null
	var y := clampf(p.global_position.y - L.C.y, 2.6, H - 2.4)
	var c := L.at(Vector3(L.PEG.x, 0, board_z()))
	return Transform3D(Basis(), c + Vector3(0, y + 0.6, 7.0)).looking_at(c + Vector3(0, y - 0.3, 0), Vector3.UP)


func panel(p) -> Dictionary:
	var riding_now := bool(casino.me.get("peg", false))
	if not riding_now and (not on_pad(p.global_position) or held_by(p) != null):
		return {}
	var card := {"title": "HUMAN PEG DROP", "how": "You are the ball: where you stand on the pad is where you drop in. The slot you land in pays.",
		"bet": "%d to play    slots 0x 1x 3x 10x 3x 1x 0x" % COST}
	if riding_now:
		card.keys = "Wheeee!"
		card.hot = true
	else:
		card.keys = "{use} pay %d and drop in above the %dx slot" % [COST, PAYS[slot_of(p.global_position.x - L.C.x)]]
	return card


func prompt(p) -> String:
	if bool(casino.me.get("peg", false)):
		return "Wheeee!"
	if on_pad(p.global_position) and held_by(p) == null:
		var k := slot_of(p.global_position.x - L.C.x)
		return "{use} pay %d and drop in above the %dx slot" % [COST, PAYS[k]]
	return ""
