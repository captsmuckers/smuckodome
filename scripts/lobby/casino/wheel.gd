extends "res://scripts/lobby/casino/table.gd"
## THE BIG SPIN (casino.md 3.4): an upright carnival money wheel on the west wall (south of the slots). 5 floor pads, one per
## symbol: stand on one and press {use} to bet 25 on it. Anyone can be the spinner: stand on the SPIN
## spot and press {use}. Every spin is a standard one: the server picks a random speed, so nobody can aim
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
const BET := 25
const SHOW := 4.0

var layout: Array = []        # segment index for each of the 25 slots round the wheel
var bets: Array = []          # {"pid", "seg", "amt"}
var phase := "bets"           # bets -> spin -> show
var timer := 0.0
var angle := 0.0
var spin_speed := 0.0
var result := -1
var spinner := 0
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


## The wheel faces east (+X) from the west wall; the pads run along it, the SPIN spot is past the last one.
const OUT := 1.0              # +1: the wheel faces +X

static func pad_pos(i: int) -> Vector3:
	return L.at(Vector3(L.SPIN.x + OUT * 2.0, 0, L.SPIN.z - 0.4 * (SEGS.size() - 1) + i * 0.8))


static func spin_spot() -> Vector3:
	return L.at(Vector3(L.SPIN.x + OUT * 0.65, 0, L.SPIN.z + 2.3))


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
		Build.box(self, Vector3(1.0, 0.02, 0.72), pad_pos(i) + Vector3(0, 0.012, 0), (s[3] as Color).darkened(0.1 if i == 0 else 0.3), Vector3.ZERO, false)
		# (text runs along the pad's 0.72 m side, reading towards the wheel)
		var ink := Color(0.22, 0.13, 0.08) if i == 0 else Color(1, 1, 0.95)
		if str(s[0]).length() > 3:
			Build.paint(self, str(s[0]), pad_pos(i) + Vector3(-OUT * 0.3, 0.025, 0), 13, ink, OUT * 90.0)
		Build.paint(self, "%dx" % int(s[1]), pad_pos(i) + Vector3(-OUT * 0.04, 0.025, 0), 28, ink, OUT * 90.0)
		Build.paint(self, "pays %d" % win_of(i, BET), pad_pos(i) + Vector3(OUT * 0.3, 0.025, 0), 11, ink if i == 0 else Color(1, 0.95, 0.7), OUT * 90.0)
	Build.box(self, Vector3(1.0, 0.02, 1.0), spin_spot() + Vector3(0, 0.012, 0), Color(0.85, 0.65, 0.2), Vector3.ZERO, false)
	Build.paint(self, "SPIN", spin_spot() + Vector3(0, 0.025, 0), 50, Color(0.2, 0.1, 0.05), OUT * 90.0)
	if not Net.dedicated:
		# (the placeholder is built facing -X; turned round to face the room)
		_disc = L.visual(self, "big_spin", Transform3D(Basis(Vector3.UP, PI if OUT > 0.0 else 0.0), L.at(L.SPIN)), _placeholder)
		_board = Build.label(self, "THE BIG SPIN", L.at(L.SPIN + Vector3(OUT * 0.3, 2.15, 0)), 30, Color(1, 0.95, 0.8))
		_board.pixel_size = 0.006
	key_hint("Stand on a pad: {use} bet %d.  On SPIN: {use} spins the wheel" % BET, L.at(Vector3(L.SPIN.x + OUT * 0.8, L.SPIN.y + L.SPIN_R + 0.6, L.SPIN.z)), 7.0)   # (over the wheel, not in your face)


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
	return pad_at(p.global_position) >= 0


func legal(kind: String) -> bool:
	return kind.is_valid_int() and int(kind) >= 0 and int(kind) < SEGS.size()


func on_bet(pid: int, kind: String, amount: int) -> void:
	bets.append({"pid": pid, "seg": int(kind), "amt": amount})
	_dirty = true
	sfx("tick", pad_pos(int(kind)), 0.7, 1.1)


## Server: a standard spin at a random speed.
func spin(pid: int) -> void:
	phase = "spin"
	spinner = pid
	spin_speed = _rng.randf_range(SPEED_MIN, SPEED_MAX)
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
		p.apply_central_impulse((Vector3(-OUT, 0.4, 0)) * 5.0 * p.mass)   # (into the wheel)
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
			if on_spot(p.global_position) and p.grab_target == null and (pr & 8) and phase == "bets":
				spin(pid)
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
		note(pid, "THE BIG SPIN: %s!  It pays %s chips" % [s[0], Chips.fmt(int(won[pid]))], true)
		if int(s[1]) >= 12:
			callout("%s hit %s on the Big Spin!" % [mode.pname_of(pid), s[0]])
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
			AudioS.at("tick", L.at(L.SPIN + Vector3(OUT * 0.3, L.SPIN_R, 0)), 0.5)
		if _c_t > _c_w0 / FRICTION + 1.0:
			_c_t = -1.0
	# The disc turns so the segment at angle a sits under the flapper (top)
	_disc.rotation.x = -_c_a
	if _board != null:
		var ph := str(cs.get("ph", "bets"))
		var r := int(cs.get("res", -1))
		var txt := "THE BIG SPIN\n"
		if ph == "show" and r >= 0:
			txt += "%s!" % SEGS[r][0] if str(SEGS[r][0]).length() <= 3 else "%s! %dx" % [SEGS[r][0], int(SEGS[r][1])]
		elif ph == "spin":
			txt += "SPINNING (%s)" % cs.get("by", "")
		else:
			txt += "PLACE YOUR BETS"
		var on: Array = []
		var tot: Dictionary = cs.get("bets", {})
		for i in SEGS.size():
			if int(tot.get(i, 0)) > 0:
				on.append("%s %d" % [SEGS[i][0], int(tot[i])])
		if not on.is_empty() and ph != "show":
			txt += "\n" + "   ".join(PackedStringArray(on))
		_board.text = txt


## The camera: while the wheel spins (and the result shows), anyone at the pads or the SPIN spot watches it
## face on; the orbit camera comes back when betting opens again or you walk away.
func focus_xf(p):
	var ph := str(cs.get("ph", "bets"))
	if ph == "bets" or (p.global_position * Vector3(1, 0, 1)).distance_to(L.at(L.SPIN) * Vector3(1, 0, 1)) > 5.5:
		return null
	var w := L.at(L.SPIN)
	return Transform3D(Basis(), w + Vector3(OUT * 5.4, 0.5, 0.3)).looking_at(w + Vector3(0, -0.1, 0), Vector3.UP)


func panel(p) -> Dictionary:
	if held_by(p) != null:
		return {}
	var i := pad_at(p.global_position)
	var spot := on_spot(p.global_position)
	if i < 0 and not spot:
		return {}
	var ph := str(cs.get("ph", "bets"))
	var card := {"title": "THE BIG SPIN", "how": "Bet on a pad, then anyone on SPIN spins. Where the flapper stops pays: 2x 4x 6x, GRANDMA 12x, SMUCK 24x.",
		"bet": "%d a bet    riding %d" % [BET, riding()]}
	if ph != "bets":
		card.keys = "The wheel is spinning..."
		card.hot = true
	elif i >= 0:
		card.keys = "{use} bet %d on %s (a win pays %d)" % [BET, SEGS[i][0], win_of(i, BET)]
	else:
		card.keys = "{use} SPIN THE WHEEL"
	return card


func prompt(p) -> String:
	if held_by(p) != null:
		return ""
	var i := pad_at(p.global_position)
	if i >= 0:
		return "{use} bet %d on %s (a win pays %d)" % [BET, SEGS[i][0], win_of(i, BET)] if str(cs.get("ph", "bets")) == "bets" else "The wheel is spinning"
	if on_spot(p.global_position):
		return "{use} SPIN THE WHEEL" if str(cs.get("ph", "bets")) == "bets" else ""
	return ""
