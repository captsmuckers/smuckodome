extends "res://scripts/lobby/casino/table.gd"
## THE BIG SPIN (casino.md 3.4): an upright carnival money wheel on the west wall (south of the slots), and in
## front of it the STAND: a console of machine buttons (casino/buttons.gd). Type a bet on its keypad (10 to 250),
## then press a segment button (2x, 4x, 6x, GRANDMA 12x, SMUCK 24x) to put that bet on it (press again for
## more, up to 500 riding); the big SPIN is pressed by players with chips riding (2026-12-03, fair play:
## anyone used to spin it, cutting off everyone's betting): once everyone with chips riding has pressed it,
## it spins; else the first press starts LAST_CALL seconds of last bets (their LEDs say so), then it spins. A win pays the segment's multiple (2x
## on 25 = 50 back), the same odds as before. The LED and the chips shown on each segment are yours; the
## board over the wheel says what's happening. No floor pads, no screen text. Every spin is a standard one: the server picks a random speed, so nobody can aim
## it (owner's call 2026-11-29: no wind-up). The wheel is a 1D sim (angle, speed, constant friction) sent as one event
## {start angle, speed}; every client plays the same spin exactly, and the server already knows the
## segment it stops on.
## Segments (25): 2x 12, 4x 6, 6x 4, GRANDMA 12x 2 (+ a drink for everyone at the wheel), SMUCK 24x 1.
## "Nx" = a win pays back N times the bet (2x on 25 = 50 back). Every pad returns 96% (count x N / 25):
## a touch better than roulette (94.7%), a touch under the slots (96.6%).
## Spin: 12-15 rad/s against 3 rad/s^2 of friction = 4-5 s and 3.8-6 turns. The random speed alone moves
## the stop over 2 full turns, so where it lands can't be aimed or timed.

const SEGS := [["2x", 2, 12, Color(0.97, 0.95, 0.88)], ["4x", 4, 6, Color(0.12, 0.42, 1.0)], ["6x", 6, 4, Color(1.0, 0.42, 0.08)],
	["GRANDMA", 12, 2, Color(1.0, 0.75, 0.05)], ["SMUCK", 24, 1, Color(1.0, 0.1, 0.5)]]
## Slot k round the wheel -> segment index (0 2x, 1 4x, 2 6x, 3 GRANDMA, 4 SMUCK). Every other slot is a
## 2x; the big ones are spread out: SMUCK at the top, the two GRANDMAs opposite each other.
const ORDER := [4, 0, 1, 0, 2, 0, 1, 0, 3, 0, 1, 0, 2, 0, 1, 0, 2, 0, 1, 0, 3, 0, 2, 0, 1]
const FRICTION := 3.0         # rad/s^2
const SPEED_MIN := 12.0       # rad/s: a 4 s spin...
const SPEED_MAX := 15.0       # ...to a 5 s one
const BET := 25               # the keypad's starting bet
const MIN_BET := 10
const MAX_BET := 250
const SHOW := 4.0
const LAST_CALL := 8.0        # the first SPIN press when not everyone with chips riding is ready: last bets

var layout: Array = []        # segment index for each of the 25 slots round the wheel
var bets: Array = []          # {"pid", "seg", "amt"}
var phase := "bets"           # bets -> spin -> show
var timer := 0.0
var angle := 0.0
var spin_speed := 0.0
var result := -1
var spinner := 0
var ready_to_spin := {}       # pid -> true: pressed SPIN this round
var call_t := -1.0            # last bets: seconds left (-1 = no SPIN pressed yet)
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
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = 500
	layout = ORDER.duplicate()


static func slots() -> int:
	var n := 0
	for s in SEGS:
		n += int(s[2])
	return n


## What a winning bet of `amt` on segment `seg` pays back (stake included).
static func win_of(seg: int, amt: int) -> int:
	return amt * int(SEGS[seg][1])


## Which segment is at the flapper (top) for a wheel angle.
func seg_at(a: float) -> int:
	var n := layout.size()
	var k := int(floor(fposmod(a, TAU) / TAU * n)) % n
	return layout[k]


static func stop_angle(a0: float, w0: float) -> float:
	return a0 + w0 * w0 / (2.0 * FRICTION)


## The wheel faces east (+X) from the west wall; the STAND (its console of buttons) is in front of it.
const OUT := 1.0              # +1: the wheel faces +X
const STAND_DX := 2.3         # the stand's console, out from the wheel
const TILT := 30.0
const DESK_W := 1.7
const DESK_DEPTH := 0.5

var kp                        # the stand's keypad (every peer)
var _riding_l: Array = []     # client: my chips on each segment (a label by each button)


## The stand's console top (centre), world space.
static func stand_pos() -> Vector3:
	return L.at(Vector3(L.SPIN.x + OUT * STAND_DX, 0.95, L.SPIN.z))


## Standing in front of the stand (where you play from).
static func at_stand(pos: Vector3) -> bool:
	var d := pos - stand_pos()
	return d.x * OUT > 0.35 and d.x * OUT < 1.6 and absf(d.z) < DESK_W * 0.5 + 0.3 and d.y < 1.2


static func desk_n() -> Vector3:
	return Vector3(OUT * sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)), 0)


static func desk_d() -> Vector3:   # along the desk, toward the player
	return Vector3(OUT * cos(deg_to_rad(TILT)), -sin(deg_to_rad(TILT)), 0)


## A point on the console (u toward the player, z across: +Z is the player's left), world space.
static func on_desk(u: float, z: float) -> Vector3:
	return stand_pos() + desk_d() * u + Vector3(0, 0, z * OUT)


const SEG_Z := [0.07, -0.105, -0.28, -0.455, -0.63]


func _stand() -> void:
	var n := desk_n()
	var d := desk_d()
	var across := Vector3(0, 0, -OUT)
	var c := stand_pos()
	Build.collider(self, Vector3(0.45, 0.8, DESK_W), c + Vector3(-OUT * 0.05, -0.55, 0))
	kp = Keypad.new(btn, self, "", MIN_BET, MAX_BET, BET)
	kp.build_keys(self, on_desk(-0.138, 0.75) + n * 0.002, across, d, n, 0.08, 0.092)
	kp.build_led(self, on_desk(-0.07, 0.42) + n * 0.001, -d, n, 0.17, 0.2)
	kp.build_presets(self, on_desk(-0.138, 0.25), across, d, n, 0.08, 0.092)
	for k in SEGS.size():
		var sg: Array = SEGS[k]
		btn.add(self, "seg%d" % k, self, Buttons.face(on_desk(-0.075, SEG_Z[k]), n, -d), {"glyph": "%dx" % int(sg[1]),
			"label": "BET ON %s" % (sg[0] if str(sg[0]).length() > 3 else "%dx" % int(sg[1])), "color": sg[3], "size": Vector3(0.15, 0.045, 0.15), "glyph_h": 0.06})
	btn.add(self, "spin", self, Buttons.face(on_desk(0.13, -0.28), n, -d), {"glyph": "SPIN", "label": "SPIN BUTTON",
		"color": Color(0.35, 0.9, 0.25), "size": Vector3(0.72, 0.06, 0.14), "glyph_h": 0.08})
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(DESK_W, 0.05, DESK_DEPTH)
	top.mesh = bm
	top.material_override = Build.mat(L.PANEL.lightened(0.1))
	top.transform = Buttons.face(c - n * 0.025, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(DESK_W + 0.02, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_desk(DESK_DEPTH * 0.5, 0.0) - n * 0.012, n, -d)
	add_child(trim)
	Build.box(self, Vector3(0.42, 0.78, DESK_W - 0.04), c + Vector3(-OUT * 0.04, -0.56, 0), L.PANEL, Vector3.ZERO, false)
	Build.box(self, Vector3(0.44, 0.04, DESK_W), c + Vector3(-OUT * 0.04, -0.93, 0), L.BRASS, Vector3.ZERO, false)
	# the segment names over their buttons, and my chips on each one under them
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	for k in SEGS.size():
		var sg: Array = SEGS[k]
		var nm := Label3D.new()
		nm.text = str(sg[0]) if str(sg[0]).length() > 3 else "pays %dx" % int(sg[1])
		nm.font_size = 40
		nm.pixel_size = 0.028 / 40.0
		nm.modulate = (sg[3] as Color).lightened(0.35)
		nm.outline_size = 6
		nm.outline_modulate = Color(0.1, 0.05, 0.03)
		nm.double_sided = false
		nm.transform = Buttons.face(on_desk(-0.212, SEG_Z[k]) + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
		add_child(nm)
		var rl := Label3D.new()
		rl.font_size = 40
		rl.pixel_size = 0.026 / 40.0
		rl.modulate = Color(1, 0.9, 0.45)
		rl.outline_size = 6
		rl.outline_modulate = Color(0.1, 0.05, 0.03)
		rl.double_sided = false
		rl.transform = Buttons.face(on_desk(0.017, SEG_Z[k]) + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
		add_child(rl)
		_riding_l.append(rl)


func build() -> void:
	_stand()
	if not Net.dedicated:
		# (the placeholder is built facing -X; turned round to face the room)
		_disc = L.visual(self, "big_spin", Transform3D(Basis(Vector3.UP, PI if OUT > 0.0 else 0.0), L.at(L.SPIN)), _placeholder)
		# its name on a plate over the wheel (2026-11-29: no floating status text; the rules are on the card)
		_board = Build.label(self, "THE BIG SPIN", L.at(L.SPIN + Vector3(OUT * 0.3, 2.1, 0)), 64, Color(1, 0.9, 0.55), false)
		_board.pixel_size = 0.0075
		_board.rotation_degrees.y = 90.0 if OUT > 0.0 else -90.0
		_board.double_sided = false
		_board.outline_size = 10
		_board.outline_modulate = Color(0.3, 0.1, 0.02)
		# on a dark marquee board (a sign, not text in the air)
		Build.box(self, Vector3(0.05, 0.62, 2.7), L.at(L.SPIN + Vector3(OUT * 0.25, 2.1, 0)), Color(0.14, 0.06, 0.1), Vector3.ZERO, false)
		Build.box(self, Vector3(0.04, 0.7, 2.8), L.at(L.SPIN + Vector3(OUT * 0.22, 2.1, 0)), L.BRASS, Vector3.ZERO, false)


## Placeholder look (a bought model can replace it: Layout.MODELS["big_spin"]). Faces west (-X); the
## disc turns about X. Returned node is what spins.
func _placeholder(root: Node3D) -> Node3D:
	Build.box(root, Vector3(0.15, 4.0, 0.3), Vector3(0.1, -0.0, 0), L.PANEL, Vector3.ZERO, false)
	var disc := Node3D.new()
	disc.name = "Disc"
	root.add_child(disc)
	var n := layout.size()
	Build.cyl(disc, L.SPIN_R, 0.12, Vector3(-0.1, 0, 0), Color(0.2, 0.12, 0.08), Vector3(0, 0, 90), false)
	# The face (x = -0.17, facing west): slot k is the wedge from angle TAU*k/n to TAU*(k+1)/n, measured
	# from the top (+Y) towards +Z, the same slots seg_at() reads.
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var r0 := 0.42
	var r1 := L.SPIN_R * 0.97
	for k in n:
		var col: Color = SEGS[layout[k]][3]
		for j in 4:   # 4 strips per slot so the rim is round
			var a0 := TAU * (k + j / 4.0) / n
			var a1 := TAU * (k + (j + 1) / 4.0) / n
			var p := [Vector3(-0.17, cos(a0) * r0, sin(a0) * r0), Vector3(-0.17, cos(a0) * r1, sin(a0) * r1),
				Vector3(-0.17, cos(a1) * r1, sin(a1) * r1), Vector3(-0.17, cos(a1) * r0, sin(a1) * r0)]
			for q in [0, 1, 2, 0, 2, 3]:
				st.set_color(col)
				st.set_normal(Vector3(-1, 0, 0))
				st.add_vertex(p[q])
	var face := MeshInstance3D.new()
	face.mesh = st.commit()
	var fm := StandardMaterial3D.new()
	fm.vertex_color_use_as_albedo = true
	fm.cull_mode = BaseMaterial3D.CULL_DISABLED
	fm.roughness = 0.6
	face.material_override = fm
	disc.add_child(face)
	for k in n:
		var a := TAU * float(k) / n
		var dir := Vector3(0, cos(a), sin(a))
		# A brass divider on every slot edge, with a peg at the rim for the flapper to tick over
		var div := Build.box(disc, Vector3(0.03, r1 - r0, 0.025), Vector3(-0.19, 0, 0) + dir * (r0 + r1) * 0.5, L.BRASS, Vector3.ZERO, false)
		div.basis = _on_face(a)
		Build.cyl(disc, 0.03, 0.12, Vector3(-0.24, 0, 0) + dir * (L.SPIN_R - 0.04), L.BRASS, Vector3(0, 0, 90), false)
		# The label, upright when its slot is at the top: big multiplier, the name above it on GRANDMA/SMUCK
		var s: Array = SEGS[layout[k]]
		var mid := TAU * (k + 0.5) / n
		var mdir := Vector3(0, cos(mid), sin(mid))
		var ink := Color(0.1, 0.05, 0.05) if layout[k] == 0 else Color(1, 1, 0.96)
		var big := str(s[0]).length() > 3
		_face_label(disc, "%dx" % int(s[1]), mdir * (0.66 if big else 0.72) * L.SPIN_R, mid, 0.15 if big else 0.2, ink)
		if big:
			_face_label(disc, str(s[0]), mdir * 0.87 * L.SPIN_R, mid, 0.085, ink)
	Build.cyl(disc, 0.45, 0.06, Vector3(-0.2, 0, 0), L.PANEL, Vector3(0, 0, 90), false)
	Build.cyl(disc, 0.25, 0.2, Vector3(-0.2, 0, 0), L.BRASS, Vector3(0, 0, 90), false)
	Build.box(root, Vector3(0.2, 0.3, 0.08), Vector3(-0.3, L.SPIN_R + 0.1, 0), Color(0.5, 0.25, 0.1), Vector3.ZERO, false)   # the flapper
	return disc


## Disc space (the face looks west, -X) at angle a from the top: x = out of the face (east), y = outwards
## along the spoke, z = along the rim.
static func _on_face(a: float) -> Basis:
	return Basis(Vector3(1, 0, 0), Vector3(0, cos(a), sin(a)), Vector3(0, -sin(a), cos(a)))


## Text lying on the face, upright (reading left to right) when its slot is under the flapper. em = the
## font's height in metres.
func _face_label(disc: Node3D, text: String, at: Vector3, a: float, em: float, ink: Color) -> void:
	var l := Build.label(disc, text, Vector3(-0.21, 0, 0) + at, 48, ink, false)
	l.basis = Basis(Vector3(0, -sin(a), cos(a)), Vector3(0, cos(a), sin(a)), Vector3(-1, 0, 0))
	l.pixel_size = em / 48.0
	l.double_sided = false
	l.outline_size = 0 if ink.v < 0.5 else 10
	l.outline_modulate = Color(0.15, 0.05, 0.05)


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


# ------------------------------------------------------------------ betting + spinning

func betting_open() -> bool:
	return phase == "bets"


func in_range(p) -> bool:
	return p.global_position.distance_to(stand_pos()) <= Buttons.REACH + 0.3


func legal(kind: String) -> bool:
	return kind.is_valid_int() and int(kind) >= 0 and int(kind) < SEGS.size()


func on_bet(pid: int, kind: String, amount: int) -> void:
	bets.append({"pid": pid, "seg": int(kind), "amt": amount})
	_dirty = true
	sfx("clink", stand_pos(), 0.7, 1.1)


## Server: a standard spin at a random speed.
func spin(pid: int) -> void:
	phase = "spin"
	spinner = pid
	ready_to_spin.clear()
	call_t = -1.0
	spin_speed = _rng.randf_range(SPEED_MIN, SPEED_MAX)
	var a0 := fposmod(angle, TAU)
	angle = a0
	result = seg_at(stop_angle(a0, spin_speed))
	timer = spin_speed / FRICTION + 0.3
	st.spins += 1
	bcast("_c_spin", [a0, spin_speed, 0.0])
	_dirty = true
	# Drunk spinners may fall into the wheel
	var p = game.players_by_peer.get(pid)
	if p != null and casino.bar != null and casino.bar.level_of(pid) >= 3 and _rng.randf() < 0.4:
		p.apply_central_impulse((Vector3(-OUT, 0.4, 0)) * 5.0 * p.mass)   # (into the wheel)
		p.knock(1.5)


## Machine buttons: the keypad's keys, "seg0".."seg4" (put my bet on that segment), "spin".
func button_enabled(pid: int, bid: String) -> bool:
	if bid == "spin":
		return phase == "bets" and casino.held_on(id, pid) > 0 and not ready_to_spin.has(pid)
	if bid.begins_with("seg"):
		return phase == "bets"
	return true


func on_button(pid: int, bid: String) -> void:
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
	elif bid == "spin":
		if phase == "bets":
			ready_to_spin[pid] = true
			if all_ready():
				spin(pid)
			elif call_t < 0.0:
				call_t = LAST_CALL
				spinner = pid
				for b in casino.escrow.get(id, {}):
					kp.flash(int(b), "SPIN IN %d" % int(LAST_CALL), Color(1.0, 0.85, 0.3), 2.5)
	elif bid.begins_with("seg"):
		var k := int(bid.substr(3))
		if not kp.ok(pid, chips(pid)):
			kp.flash(pid, "NOT ENOUGH CHIPS" if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET else "BET %d-%d" % [MIN_BET, MAX_BET])
			if kp.value(pid) > chips(pid):
				casino.pity_check(pid)
			return
		var err: String = casino.try_bet(pid, id, str(k), kp.value(pid))
		kp.used(pid)
		if err == "limit":
			kp.flash(pid, "LIMIT %d A SPIN" % limit)
		elif err == "balance":
			kp.flash(pid, "NOT ENOUGH CHIPS")
			casino.pity_check(pid)


## Everyone with chips riding has pressed SPIN.
func all_ready() -> bool:
	for pid in casino.escrow.get(id, {}):
		if int(casino.escrow[id][pid]) > 0 and not ready_to_spin.has(int(pid)):
			return false
	return true


func tick(dt: float) -> void:
	if phase == "bets" and call_t >= 0.0:
		call_t -= dt
		if call_t <= 0.0:
			spin(spinner)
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
	var won := {}
	for b in bets:
		var win := int(b.seg) == result
		var pay := win_of(result, int(b.amt)) if win else 0
		casino.settle(id, int(b.pid), int(b.amt), pay, true)
		if win:
			won[int(b.pid)] = int(won.get(int(b.pid), 0)) + pay
	for pid in won:
		kp.flash(pid, "WIN %s" % Chips.fmt(int(won[pid])), Color(0.5, 1.0, 0.45), 3.5)
		if int(s[1]) >= 12:
			callout("%s hit %s on the Big Spin!" % [mode.pname_of(pid), s[0]])
	bets.clear()
	if s[0] == "GRANDMA":
		st.grandma += 1
		casino.pop(-1, L.at(L.SPIN + Vector3(0, 3.2, 0.6)), "GRANDMA'S ROUND!", casino.POP_PINK, 1.5)   # (she buys everyone at the wheel a drink)
		if casino.bar != null:
			for p in inside_players():
				if p.global_position.distance_to(stand_pos()) < 4.0:
					casino.bar._queue.append([p.peer_id, 0])
	sfx("cash", L.at(L.SPIN), 1.0, 1.0)
	_dirty = true


## Gone: bets come back before the spin; once the wheel's turning they ride.
func on_gone(pid: int) -> bool:
	if phase != "bets":
		return false
	bets = bets.filter(func(b): return int(b.pid) != pid)
	ready_to_spin.erase(pid)
	_dirty = true
	return true


func teardown() -> void:
	bets.clear()


## Labs: n random spins land on each segment as often as its share of the wheel.
func lab_weights(n: int) -> Dictionary:
	var counts := {}
	var r := RandomNumberGenerator.new()
	r.seed = 99
	for i in n * 50:
		var w0 := r.randf_range(SPEED_MIN, SPEED_MAX)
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
	# "a": where the wheel rests (the spin's start while it turns), so a late joiner's wheel shows the last result
	# under the flapper, not segment 0 (2026-12-03 bug pass)
	return {"ph": phase, "res": result if phase == "show" else -1, "bets": tot, "by": mode.pname_of(spinner) if spinner != 0 else "",
		"a": snappedf(angle, 0.0001)}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])
	if phase == "spin":   # (joined mid-spin: the same spin, that far along)
		to_peer(pid, "_c_spin", [angle, spin_speed, maxf(0.0, spin_speed / FRICTION + 0.3 - timer)])


## My own chips on each segment (casino.me "spin_mine"), for the labels by the segment buttons.
func my_state(p) -> Dictionary:
	var mine := {}
	for b in bets:
		if int(b.pid) == p.peer_id:
			mine[int(b.seg)] = int(mine.get(int(b.seg), 0)) + int(b.amt)
	return {"spin_mine": mine}


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	cs = s
	if _c_t < 0.0 and s.has("a"):
		_c_a = float(s.a)


@rpc("authority", "call_remote", "reliable")
func _c_spin(a0: float, w0: float, t0: float) -> void:
	_c_t = t0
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
			AudioS.at("tick", L.at(L.SPIN + Vector3(OUT * 0.3, L.SPIN_R, 0)), 0.5)
		if _c_t > _c_w0 / FRICTION + 1.0:
			_c_t = -1.0
	# The disc turns so the segment at angle a sits under the flapper (top)
	_disc.rotation.x = -_c_a
	var mine: Dictionary = casino.me.get("spin_mine", {})
	for k in _riding_l.size():
		var v := int(mine.get(k, 0))
		(_riding_l[k] as Label3D).text = Chips.fmt(v) if v > 0 else ""

## Where a win pops up (casino.gd _c_result): in front of the wheel's face, where the spin camera looks.
func fx_pos(_pid: int) -> Vector3:
	return L.at(L.SPIN) + Vector3(OUT * 1.2, -0.2, 0)


## The camera: while the wheel spins (and the result shows), whoever is playing at the stand watches it face on; between
## spins, after your first press at the stand, the camera is at your eyes in front of the console (you aim at
## its buttons). Walking away gives the orbit camera back.
func focus_xf(p):
	var ph := str(cs.get("ph", "bets"))
	var w := L.at(L.SPIN)
	if ph != "bets" and btn.engaged(id, 1.5) and (p.global_position * Vector3(1, 0, 1)).distance_to(stand_pos() * Vector3(1, 0, 1)) < 4.0:
		return Transform3D(Basis(), w + Vector3(OUT * 6.4, 0.5, 0.3)).looking_at(w + Vector3(0, -0.1, 0), Vector3.UP)
	if not btn.engaged(id):
		return null
	var c := stand_pos()
	# (looking down a little more since 2026-12-03: the keypad's lower rows and the GRANDMA / SMUCK buttons sat under
	# the bottom of the screen, behind the key chips; the spin camera still shows the whole wheel)
	return {"xf": Transform3D(Basis(), c + Vector3(OUT * 1.35, 0.85, 0)).looking_at(c + Vector3(-OUT * 0.9, 0.15, 0), Vector3.UP), "key": "stand"}


func button_lit(bid: String) -> bool:
	if bid == "spin" or bid.begins_with("seg"):
		return str(cs.get("ph", "bets")) == "bets"
	return true


## Outside: the whole wheel is the PLAY zone too (buttons.gd), so aiming at it from the stand says "Play".
func play_zone(_place: String) -> Array:
	return [[Transform3D(Basis(), L.at(L.SPIN) + Vector3(OUT * 0.1, 0, 0)), Vector3(0.6, L.SPIN_R * 2.0, L.SPIN_R * 2.0)]]


## (No card, no prompt line: the stand and its LED say it all; the rules are on the {scores} card.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
