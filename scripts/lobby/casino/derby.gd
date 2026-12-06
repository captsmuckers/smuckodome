extends "res://scripts/lobby/casino/table.gd"
## THE SNAIL DERBY (casino.md 3.5), in THE BACK ROOM since 2026-12-03 (the owner: "the snail race needs work and it
## needs to be moved somewhere else"): 6 wind-up snails race down their own 9 m track, a raised table along the
## room's south half, every ~75 s. The TOTE BOARD on the far wall shows each snail's odds (2:1 to 8:1) and form;
## during the race the running order and a commentary line; after it, the winner and what a 10-chip ticket paid.
## Bet at one of the FOUR DERBY CONSOLES in front of the track (machine buttons, casino/buttons.gd: console 1 is
## the original, ids "s3" / "k5", and holds anyone; 2-4 are places "c1." "c2." "c3.", one player each): type a
## bet on its keypad (10 to 100), press a snail's button (in its shell colour, its odds on a little LED over it)
## to put it on that snail (press again for more, up to 500 a race). Under each button: your chips on it and what
## they'd pay. The race LED counts down to post time, calls the race (the lead, a nap, PHOTO FINISH) and the
## winner; wins flash on the bet LED as "WIN 125".
## The race is decided on the server at post time (its own RNG; the chances follow the posted odds, about 90%
## back on every snail, no card over 95%) and sent as one event: each snail's progress curve (time, distance
## points, with its tip-overs and naps). The curves are only the show: the winner was drawn before the bell.
## Clients play the curves (a late joiner from where the race is now). The snails are not entities.
## Nobody touches the race (2026-12-03, fair play; the owner: "Nothing in the casino should be open to be messed
## with by others").

const N := 6
const NAMES := ["GARY", "SHELLY", "TURBO", "SIR SLIMES", "NUGGET", "DOT JR."]
const FORMS := ["hates loud noises", "had a big breakfast", "fast on a wet bar", "naps a lot", "Biscuit's favourite", "never finished a race"]
const COLS := [Color(1, 0.4, 0.4), Color(0.4, 0.7, 1), Color(1, 0.85, 0.3), Color(0.6, 1, 0.5), Color(0.9, 0.55, 1), Color(1, 0.6, 0.3)]
const MIN_BET := 10
const MAX_BET := 100
const START_BET := 25
const CYCLE_BETS := 32.0      # (2026-12-04, owner: "cut it to about 60": a race every ~60 s; was 50, before that 80)
const RACE := 20.0            # the winner's time
const SHOW := 8.0
const RTP := 0.9
const RTP_MAX := 0.95       # no race card may return more than this (the posted odds are rounded and clamped)

var phase := "bets"
var timer := CYCLE_BETS
var odds: Array = []          # N:1 per snail
var strength: Array = []      # win chances
var curves: Array = []        # per snail: [[t, distance 0..1], ...]
var winner := -1
var bets: Array = []          # {"pid", "snail", "amt"}
var race_t := 0.0
var _rng := RandomNumberGenerator.new()
var _dirty := true
var _refresh := 0.0
var st := {"races": 0, "wins": {}}
var _con_of := {}             # pid -> the console they last pressed (where their LED flashes)
var kp                        # every peer: console 1's bet keypad (kps[0]; labs)
var race_led                  # console 1's race LED (race_leds[0])

# client
var cs := {}
var _snails: Array = []
var _c_curves: Array = []
var _c_t := -1.0
var _tote: Label3D = null


func _init() -> void:
	id = "derby"
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = 500


# ------------------------------------------------------------------ the track and the consoles (THE BACK ROOM)
## The track runs along x at L.TRACK_Z; the snails go from L.TRACK_X0 (east, the start) to L.TRACK_X1 (west,
## the finish): left to right for someone at the consoles facing the far (south) wall.
const LANE_W := 0.3
const TILT := 30.0
const CON_XS := [-5.4, -7.6, -9.8, -12.0]   # casino x of each console, east to west: [0] the original one (no id prefix), then c1, c2, c3
const CON_W := 1.62
const CON_D := 0.5
const SNAIL_A0 := -0.06
const SNAIL_PITCH := 0.148
const PHOTO := 0.45           # a photo finish: the runner-up this close (seconds) behind the winner


static func track_lo_z() -> float:
	return L.TRACK_Z - LANE_W * N * 0.5


## Console i's centre (world).
static func con_c(i := 0) -> Vector3:
	return L.at(Vector3(CON_XS[i], 0.98, track_lo_z() - 0.42 - 0.32))


static func pre_of(i: int) -> String:
	return "" if i == 0 else "c%d." % i


static func desk_n() -> Vector3:   # the desk's face: tilted toward the player (north)
	return Vector3(0, cos(deg_to_rad(TILT)), -sin(deg_to_rad(TILT)))


static func desk_d() -> Vector3:   # down the desk, toward the player (north)
	return Vector3(0, -sin(deg_to_rad(TILT)), -cos(deg_to_rad(TILT)))


const ACROSS := Vector3(-1, 0, 0)   # the player's right, facing the track (south)


## A point on console i: u toward the player, a across (+ = the player's right).
static func on_desk(u: float, a: float, i := 0) -> Vector3:
	return con_c(i) + desk_d() * u + ACROSS * a


## Where you stand to use console i.
static func con_spot(i := 0) -> Vector3:
	return Vector3(con_c(i).x, L.C.y, con_c(i).z - 0.75)


static func at_console(pos: Vector3) -> bool:
	for i in CON_XS.size():
		var d := pos - con_spot(i)
		if absf(d.x) < 0.75 and d.z > -0.3 and d.z < 0.5 and d.y < 2.0:
			return true
	return false


## Which console a button id is on ("s3" -> 0, "c2.s3" -> 2), and the id without the prefix.
static func con_of(bid: String) -> int:
	if bid.begins_with("c") and bid.find(".") == 2:
		return int(bid.substr(1, 1))
	return 0


static func bare(bid: String) -> String:
	return bid.substr(3) if con_of(bid) > 0 else bid


var kps: Array = []           # every peer: each console's bet keypad
var race_leds: Array = []     # each console's race LED (display-only keypads)
var _odds_ls: Array = []      # client, per console: the odds LED over each snail button
var _mine_ls: Array = []      # client, per console: my chips on each snail (and what they'd pay)


func _console(ci: int) -> void:
	var n := desk_n()
	var d := desk_d()
	var c := con_c(ci)
	var pre := pre_of(ci)
	Build.collider(self, Vector3(CON_W, 0.8, 0.34), Vector3(c.x, L.C.y + 0.42, c.z + 0.04))
	var k := Keypad.new(btn, self, pre, MIN_BET, MAX_BET, START_BET)
	k.build_keys(self, on_desk(-0.12, -0.74, ci) + n * 0.002, ACROSS, d, n, 0.066, 0.076)
	k.build_presets(self, on_desk(-0.12, -0.495, ci), ACROSS, d, n, 0.064, 0.076)
	k.build_led(self, on_desk(-0.1, -0.325, ci) + n * 0.001, -d, n, 0.17, 0.13)
	kps.append(k)
	var rl := Keypad.new(btn, self, pre + "race.", 0, 0, 0)
	rl.build_led(self, on_desk(0.075, -0.325, ci) + n * 0.001, -d, n, 0.17, 0.13)
	if rl.lim != null:
		rl.lim_text("THE RACE")
	race_leds.append(rl)
	for i in N:
		btn.add(self, pre + "s%d" % i, self, Buttons.face(on_desk(0.01, SNAIL_A0 + i * SNAIL_PITCH, ci), n, -d), {"glyph": str(i + 1), "label": "BET ON %s" % NAMES[i],
			"color": COLS[i], "size": Vector3(0.105, 0.045, 0.105), "glyph_h": 0.06, "round": true})
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(CON_W, 0.05, CON_D)
	top.mesh = bm
	top.material_override = Build.mat(L.PANEL.lightened(0.1))
	top.transform = Buttons.face(c - n * 0.025, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(CON_W + 0.02, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_desk(CON_D * 0.5, 0.0, ci) - n * 0.012, n, -d)
	add_child(trim)
	Build.box(self, Vector3(CON_W - 0.04, 0.8, 0.3), Vector3(c.x, L.C.y + 0.4, c.z + 0.04), L.PANEL, Vector3.ZERO, false)
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	var ol: Array = []
	var ml: Array = []
	for i in N:
		# the odds LED over the button, the name and my chips (and what they'd pay) under it
		var a := SNAIL_A0 + i * SNAIL_PITCH
		var scr := MeshInstance3D.new()
		var sb := BoxMesh.new()
		sb.size = Vector3(0.11, 0.01, 0.065)
		scr.mesh = sb
		scr.material_override = Build.mat(Color(0.03, 0.05, 0.04))
		scr.transform = Buttons.face(on_desk(-0.115, a, ci) + n * 0.004, n, -d)
		add_child(scr)
		ol.append(_face_label(on_desk(-0.115, a, ci) + n * 0.011, 0.035, Color(0.45, 1, 0.5), lb))
		var nm := _face_label(on_desk(0.083, a, ci) + n * 0.003, 0.019, (COLS[i] as Color).lightened(0.3), lb)
		nm.text = NAMES[i]
		ml.append(_face_label(on_desk(0.13, a, ci) + n * 0.003, 0.019, Color(1, 0.9, 0.45), lb))
	_odds_ls.append(ol)
	_mine_ls.append(ml)
	# the console's number on its front panel
	var plate := L.neon(self, "DERBY %d" % (ci + 1), Vector3(c.x, L.C.y + 0.35, c.z - 0.12), 34, Color(0.6, 1.0, 0.5), 180.0)
	plate.pixel_size = 0.0032


func _face_label(at: Vector3, h: float, col: Color, lb: Basis) -> Label3D:
	var l := Label3D.new()
	l.font_size = 40
	l.pixel_size = h / 40.0
	l.modulate = col
	l.outline_size = 6
	l.outline_modulate = Color(0.08, 0.05, 0.03)
	l.double_sided = false
	l.render_priority = 2
	l.alpha_cut = Label3D.ALPHA_CUT_DISCARD
	l.transform = Buttons.face(at, desk_n(), -desk_d()) * Transform3D(lb, Vector3.ZERO)
	add_child(l)
	return l


## The middle of lane i (casino z).
static func lane_z(i: int) -> float:
	return track_lo_z() + LANE_W * (i + 0.5)


static func snail_pos(i: int, d: float) -> Vector3:
	return L.at(Vector3(lerpf(L.TRACK_X0, L.TRACK_X1, clampf(d, 0.0, 1.0)), L.TRACK_H + 0.01, lane_z(i)))


## Where a snail is at time t of its curve (0..1 of the track).
static func at_time(curve: Array, t: float) -> float:
	if curve.is_empty():
		return 0.0
	if t <= float(curve[0][0]):
		return float(curve[0][1])
	for k in range(1, curve.size()):
		if t <= float(curve[k][0]):
			var a: Array = curve[k - 1]
			var b: Array = curve[k]
			var u := (t - float(a[0])) / maxf(float(b[0]) - float(a[0]), 0.001)
			return lerpf(float(a[1]), float(b[1]), u)
	return float(curve[curve.size() - 1][1])


## Is the snail stopped (a nap, a tip-over) at time t? (A flat stretch of its curve, short of the line.)
static func resting(curve: Array, t: float) -> bool:
	for k in range(1, curve.size()):
		if t <= float(curve[k][0]):
			return t > float(curve[k - 1][0]) and absf(float(curve[k][1]) - float(curve[k - 1][1])) < 0.0001 and float(curve[k][1]) < 1.0
	return false


func build() -> void:
	var lo := track_lo_z()
	var w := LANE_W * N
	var x_e := L.TRACK_X0 + 0.6      # the table's ends (a little past the start and the finish)
	var x_w := L.TRACK_X1 - 0.6
	var ln := x_e - x_w
	var xm := (x_e + x_w) * 0.5
	# the raised track table: solid (nobody walks across the race), a dark wood skirt and a brass edge
	Build.box(self, Vector3(ln, L.TRACK_H, w + 0.3), L.at(Vector3(xm, L.TRACK_H * 0.5, L.TRACK_Z)), L.PANEL, Vector3.ZERO, false)
	Build.collider(self, Vector3(ln, 1.2, w + 0.3), L.at(Vector3(xm, 0.6, L.TRACK_Z)))
	if not Net.dedicated:
		for i in N:   # the lanes: green felt tinted with the snail's colour, its number at the gate
			var lc: Color = (COLS[i] as Color).darkened(0.55).lerp(L.FELT, 0.5)
			Build.box(self, Vector3(ln - 0.1, 0.01, LANE_W - 0.02), L.at(Vector3(xm, L.TRACK_H + 0.005, lane_z(i))), lc if i % 2 == 0 else lc.lightened(0.12), Vector3.ZERO, false)
			var num := Build.paint(self, str(i + 1), L.at(Vector3(L.TRACK_X0 + 0.35, L.TRACK_H + 0.012, lane_z(i))), 64, (COLS[i] as Color).lightened(0.3), 90.0)
			num.pixel_size = 0.0035
		for s in [-1.0, 1.0]:
			Build.box(self, Vector3(ln, 0.06, 0.06), L.at(Vector3(xm, L.TRACK_H + 0.03, L.TRACK_Z + s * (w * 0.5 + 0.12))), L.BRASS, Vector3.ZERO, false)
		# the starting gate (a brass bar) and the finish: a checkered strip under a little arch with its sign
		Build.box(self, Vector3(0.05, 0.05, w), L.at(Vector3(L.TRACK_X0, L.TRACK_H + 0.12, L.TRACK_Z)), L.BRASS, Vector3.ZERO, false)
		for k in 12:
			for j in 2:
				Build.box(self, Vector3(0.06, 0.012, w / 12.0), L.at(Vector3(L.TRACK_X1 - 0.03 + j * 0.06, L.TRACK_H + 0.011, lo + (k + 0.5) * w / 12.0)),
					Color(0.95, 0.95, 0.95) if (k + j) % 2 == 0 else Color(0.08, 0.08, 0.08), Vector3.ZERO, false)
		# (one post, on the far rail: nothing between the finish camera and the line)
		Build.box(self, Vector3(0.05, 1.0, 0.05), L.at(Vector3(L.TRACK_X1, L.TRACK_H + 0.5, L.TRACK_Z + w * 0.5 + 0.12)), L.BRASS, Vector3.ZERO, false)
		var fin := L.neon(self, "FINISH", L.at(Vector3(L.TRACK_X1, L.TRACK_H + 1.1, L.TRACK_Z + w * 0.5 + 0.1)), 40, Color(1, 0.95, 0.6), 180.0)
		fin.pixel_size = 0.0045
		# distance posts along the far rail
		for qi in 3:
			var px := lerpf(L.TRACK_X0, L.TRACK_X1, (qi + 1) * 0.25)
			Build.box(self, Vector3(0.04, 0.35, 0.04), L.at(Vector3(px, L.TRACK_H + 0.17, L.TRACK_Z + w * 0.5 + 0.12)), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
			var ql := Build.label(self, ["1/4", "1/2", "3/4"][qi], L.at(Vector3(px, L.TRACK_H + 0.45, L.TRACK_Z + w * 0.5 + 0.12)), 30, Color(1, 1, 0.9), false)
			ql.rotation_degrees.y = 180
			ql.pixel_size = 0.004
		for i in N:   # the snails: a coloured shell with its number, a pale body, eye stalks (head toward -x: the finish)
			var sn := Node3D.new()
			sn.position = snail_pos(i, 0.0)
			add_child(sn)
			Build.box(sn, Vector3(0.26, 0.05, 0.09), Vector3(-0.02, 0.025, 0), Color(0.78, 0.86, 0.55), Vector3.ZERO, false)
			Build.cyl(sn, 0.1, 0.09, Vector3(0.03, 0.12, 0), COLS[i], Vector3(90, 0, 0), false)
			Build.cyl(sn, 0.055, 0.095, Vector3(0.03, 0.12, 0), (COLS[i] as Color).darkened(0.3), Vector3(90, 0, 0), false)
			for s in [-1.0, 1.0]:
				Build.box(sn, Vector3(0.015, 0.09, 0.015), Vector3(-0.13, 0.09, s * 0.025), Color(0.78, 0.86, 0.55), Vector3(0, 0, 20), false)
			var nl := Build.label(sn, str(i + 1), Vector3(0.03, 0.12, -0.05), 48, Color(1, 1, 1), false)
			nl.pixel_size = 0.0028
			nl.outline_size = 8
			nl.outline_modulate = Color(0.1, 0.05, 0.05)
			nl.rotation_degrees.y = 180.0   # (the number faces the consoles)
			_snails.append(sn)
		_tote_board()
	for ci in CON_XS.size():
		_console(ci)
	kp = kps[0]
	race_led = race_leds[0]


## The tote board on the far (south) wall, facing the consoles: the card (odds, form), the running order and
## the commentary during the race, the result and what it paid.
var _tote_rows: Array = []    # client: the label per snail row
var _tote_head: Label3D = null
var _tote_call: Label3D = null


func _tote_board() -> void:
	var tb := Node3D.new()
	var xm := (L.TRACK_X0 + L.TRACK_X1) * 0.5
	tb.position = L.at(Vector3(xm, 3.3, L.BACK_HI.y - 0.1))
	tb.rotation_degrees.y = 180.0   # (its face looks north, into the room)
	add_child(tb)
	Build.box(tb, Vector3(7.4, 3.1, 0.06), Vector3(0, 0, -0.02), L.BRASS, Vector3.ZERO, false)
	Build.box(tb, Vector3(7.2, 2.9, 0.08), Vector3(0, 0, 0.03), Color(0.05, 0.07, 0.05), Vector3.ZERO, false)
	L.neon(tb, "SNAIL DERBY", Vector3(0, 1.72, 0.09), 72, Color(0.6, 1.0, 0.5))
	_tote_head = _tote_label(tb, Vector3(0, 1.1, 0.08), 0.0085, Color(1, 0.85, 0.3))
	for i in N:   # a row a snail: its colour, "1 GARY", the odds, then its form (or its place in the race)
		var y := 0.66 - i * 0.33
		L.glow(tb, Vector3(0.24, 0.24, 0.02), Vector3(-3.25, y, 0.08), COLS[i], 1.6)
		var row: Array = []
		for col in [[-2.0, 0.0068, Color(0.95, 1.0, 0.85)], [-0.2, 0.0068, Color(1, 0.85, 0.3)], [1.9, 0.0062, Color(0.75, 0.9, 0.75)]]:
			var l := _tote_label(tb, Vector3(float(col[0]), y, 0.08), float(col[1]), col[2])   # (three centred columns)
			row.append(l)
		_tote_rows.append(row)
	_tote_call = _tote_label(tb, Vector3(0, -1.3, 0.08), 0.0062, Color(1, 0.6, 0.35))
	_tote = _tote_head


func _tote_label(parent: Node3D, at: Vector3, px: float, col: Color) -> Label3D:
	var l := Label3D.new()
	l.font_size = 48
	l.pixel_size = px
	l.modulate = col
	l.outline_size = 0
	l.double_sided = false
	l.position = at
	parent.add_child(l)
	return l


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))
	# (the tally outlives the casino closing when it's empty: casino/store.gd; the next race gets a fresh card)
	const Store = preload("res://scripts/lobby/casino/store.gd")
	if Store.derby.is_empty():
		Store.derby = st
	else:
		st = Store.derby
	_new_card()


## Fresh odds for the next race.
func _new_card() -> void:
	strength.clear()
	odds.clear()
	var tot := 0.0
	for i in N:
		var s := _rng.randf_range(0.4, 2.2)
		strength.append(s)
		tot += s
	for i in N:
		strength[i] = float(strength[i]) / tot
		odds.append(clampi(int(round(RTP / float(strength[i]) - 1.0)), 2, 8))
	# Every bet on a card returns 1 / sum(1 / (odds + 1)) (the chances below follow the odds): rounding and the
	# 2..8 clamp could post a card worth up to 107% (1 race in ~2,700): shorten the longest odds until it isn't.
	while card_rtp(odds) > RTP_MAX:
		var k := 0
		for j in N:
			if int(odds[j]) > int(odds[k]):
				k = j
		if int(odds[k]) <= 2:
			break
		odds[k] = int(odds[k]) - 1
	# The real chances follow the posted odds (about 90% back on every snail)
	tot = 0.0
	for i in N:
		strength[i] = RTP / (int(odds[i]) + 1.0)
		tot += float(strength[i])
	for i in N:
		strength[i] = float(strength[i]) / tot
	_dirty = true


## What every bet on a race card returns (the same on each snail).
static func card_rtp(o: Array) -> float:
	var inv := 0.0
	for x in o:
		inv += 1.0 / (int(x) + 1.0)
	return 1.0 / inv


func pick_winner() -> int:
	var r := _rng.randf()
	for i in N:
		r -= float(strength[i])
		if r <= 0.0:
			return i
	return N - 1


## A progress curve that finishes at `finish` seconds with some comedy stops on the way. style: 0 even,
## 1 a closer (slow out of the gate, flies down the stretch), 2 a front-runner (out fast, fades).
func _curve(finish: float, style := 0) -> Array:
	var pts: Array = [[0.0, 0.0]]
	var t := 0.0
	var d := 0.0
	var segs := 8
	var stops := _rng.randi_range(0, 2)
	var raw: Array = []
	var tot := 0.0
	for k in segs:
		var w := _rng.randf_range(0.5, 1.5)
		if style == 1:
			w *= 0.6 + 0.8 * float(k) / (segs - 1)
		elif style == 2:
			w *= 1.4 - 0.8 * float(k) / (segs - 1)
		raw.append(w)
		tot += w
	var move_time := finish - stops * 1.2
	for k in segs:
		var dt: float = move_time / segs
		d += float(raw[k]) / tot
		t += dt
		pts.append([t, minf(d, 1.0)])
		if stops > 0 and _rng.randf() < 0.3 and k < segs - 2:
			stops -= 1
			t += 1.2   # tipped over / a nap / Biscuit licked it
			pts.append([t, minf(d, 1.0)])
	pts[pts.size() - 1] = [finish, 1.0]
	return pts


## Post time: the winner is drawn now, at the posted odds; then the show is made up round it: the winner is
## often a closer, one other snail goes out in front and fades, and about 4 races in 10 end in a photo finish
## (the runner-up under PHOTO seconds behind). Nothing after this changes who won.
func _start_race() -> void:
	phase = "race"
	race_t = 0.0
	winner = pick_winner()
	curves.clear()
	var photo := _rng.randf() < 0.4
	var second := (winner + 1 + _rng.randi_range(0, N - 2)) % N
	var front := (winner + 1 + _rng.randi_range(0, N - 2)) % N
	for i in N:
		var fin := RACE + _rng.randf_range(0.6, 5.0)
		if i == winner:
			fin = RACE
		elif i == second:
			fin = RACE + (_rng.randf_range(0.06, PHOTO) if photo else _rng.randf_range(0.6, 1.6))
		var style := 0
		if i == winner and _rng.randf() < 0.55:
			style = 1
		elif i == front:
			style = 2
		curves.append(_curve(fin, style))
	st.races += 1
	bcast("_c_race", [curves, 0.0])
	sfx("bell", L.at(Vector3(L.TRACK_X0, 1.4, L.TRACK_Z)), 0.8, 1.3)
	_dirty = true


func _finish_time(i: int) -> float:
	var c: Array = curves[i]
	return float(c[c.size() - 1][0])


func betting_open() -> bool:
	return phase == "bets"


func in_range(p) -> bool:
	for i in CON_XS.size():
		if p.global_position.distance_to(con_c(i)) <= Buttons.REACH + 0.3:
			return true
	return false


func legal(kind: String) -> bool:
	return kind.is_valid_int() and int(kind) >= 0 and int(kind) < N


func on_bet(pid: int, kind: String, amount: int) -> void:
	bets.append({"pid": pid, "snail": int(kind), "amt": amount})
	_dirty = true
	sfx("clink", con_c(int(_con_of.get(pid, 0))), 0.6, 1.2)


## Machine buttons, on each console (a prefix "c1." .. "c3." on consoles 2-4): the keypad, "s0".."s5" (my bet
## on that snail).
func button_enabled(_pid: int, bid: String) -> bool:
	var ci := con_of(bid)
	if ci < kps.size() and kps[ci].handles(bid):
		return true
	return bare(bid).begins_with("s") and phase == "bets"


func on_button(pid: int, bid: String) -> void:
	var ci := con_of(bid)
	if ci >= kps.size():
		return
	var k = kps[ci]
	_con_of[pid] = ci
	if k.handles(bid):
		k.on_key(pid, bid, chips(pid))
		return
	var b := bare(bid)
	if not b.begins_with("s"):
		return
	var i := int(b.substr(1))
	if i < 0 or i >= N:
		return
	if not k.ok(pid, chips(pid)):
		k.flash(pid, "NOT ENOUGH CHIPS" if k.value(pid) > chips(pid) and k.value(pid) >= MIN_BET else "BET %d-%d" % [MIN_BET, MAX_BET])
		if k.value(pid) > chips(pid):
			casino.pity_check(pid)
		return
	var amt: int = k.value(pid)
	var err: String = casino.try_bet(pid, id, str(i), amt)
	k.used(pid)
	if err == "":
		k.flash(pid, "%s ON %s\nPAYS %s" % [Chips.fmt(amt), NAMES[i], Chips.fmt(amt * (int(odds[i]) + 1))], Color(0.5, 1.0, 0.45), 2.2)
	elif err == "limit":
		k.flash(pid, "LIMIT %d A RACE" % limit)
	elif err == "balance":
		k.flash(pid, "NOT ENOUGH CHIPS")
		casino.pity_check(pid)
	elif err == "closed":
		k.flash(pid, "THEY'RE OFF")


func tick(dt: float) -> void:
	match phase:
		"bets":
			timer -= dt
			if timer <= 0.0:
				_start_race()
		"race":
			race_t += dt
			var done := true
			for i in N:
				if race_t < _finish_time(i):
					done = false
			var first := 0
			for i in N:
				if _finish_time(i) < _finish_time(first):
					first = i
			if race_t >= _finish_time(first) + 0.5 and done or race_t > RACE + 12.0:
				_resolve(first)
	if phase == "show":
		timer -= dt
		if timer <= 0.0:
			phase = "bets"
			timer = CYCLE_BETS
			_new_card()
	_refresh -= dt
	if _dirty or _refresh <= 0.0:
		_dirty = false
		_refresh = 3.0   # (a slow refresh; joiners get on_join)
		bcast("_c_state", [_state()])


func _resolve(first: int) -> void:
	winner = first
	phase = "show"
	timer = SHOW
	st.wins[first] = int(st.wins.get(first, 0)) + 1
	var won := {}
	var staked := {}
	for b in bets:
		var win := int(b.snail) == first
		var pay := int(b.amt) * (int(odds[first]) + 1) if win else 0
		casino.settle(id, int(b.pid), int(b.amt), pay, true)
		won[int(b.pid)] = int(won.get(int(b.pid), 0)) + pay
		staked[int(b.pid)] = int(staked.get(int(b.pid), 0)) + int(b.amt)
	_last_paid = {}
	for pid in won:
		var k = kps[int(_con_of.get(pid, 0))]
		if int(won[pid]) > 0:
			k.flash(pid, "WIN %s" % Chips.fmt(int(won[pid])), Color(0.5, 1.0, 0.45), 6.0)
			_last_paid[pid] = int(won[pid])
		else:
			k.flash(pid, "NO LUCK", Color(1, 0.4, 0.35), 3.0)
	bets.clear()
	sfx("cash", L.at(Vector3(L.TRACK_X1, 1.4, L.TRACK_Z)), 1.0, 1.0)
	_dirty = true


var _last_paid := {}           # pid -> what the last race paid them (casino.me "derby_paid", the console label)


## Gone: tickets come back before the bell; once they're off the race decides them.
func on_gone(pid: int) -> bool:
	if phase != "bets":
		return false
	bets = bets.filter(func(b): return int(b.pid) != pid)
	_dirty = true
	return true


func teardown() -> void:
	bets.clear()


func _state() -> Dictionary:
	var gap := 9.0
	if phase != "bets" and not curves.is_empty():
		var ft: Array = []
		for i in N:
			ft.append(_finish_time(i))
		ft.sort()
		gap = float(ft[1]) - float(ft[0])
	return {"ph": phase, "t": ceili(timer) if phase == "bets" else 0, "odds": odds, "win": winner if phase == "show" else -1,
		"photo": phase != "bets" and gap < PHOTO + 0.01, "rt": snappedf(race_t, 0.05) if phase == "race" else 0.0}


## My chips on each snail (casino.me "derby_mine"), for the labels under the snail buttons, and what the last
## race paid me ("derby_paid", shown on the winner's label while the result is up).
func my_state(p) -> Dictionary:
	var mine := {}
	for b in bets:
		if int(b.pid) == p.peer_id:
			mine[int(b.snail)] = int(mine.get(int(b.snail), 0)) + int(b.amt)
	var d := {"derby_mine": mine}
	if phase == "show" and _last_paid.has(p.peer_id):
		d["derby_paid"] = int(_last_paid[p.peer_id])
	return d


## A late joiner sees the board and, mid-race, the snails from where they are now (not from the gate).
func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])
	if phase == "race":
		to_peer(pid, "_c_race", [curves, race_t])


## Labs: how often each snail wins over many sims, against its posted odds.
func lab_rtp(races: int) -> Dictionary:
	var paid := 0.0
	for r in races:
		_new_card()
		var w := pick_winner()
		paid += (int(odds[w]) + 1.0) / N   # 1 chip on every snail
	return {"rtp": snappedf(paid / races, 0.001), "ok": absf(paid / races - RTP) < 0.03}


# ------------------------------------------------------------------ client

var _call := ""                # the commentary line (tote board + race LEDs)
var _call_t := 0.0
var _leader := -1
var _rest_said := {}
var _photo_fx := false
var _flash_l: OmniLight3D = null


@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	var was := str(cs.get("ph", ""))
	cs = s
	if str(s.get("ph", "")) == "race" and _c_t >= 0.0 and absf(_c_t - float(s.get("rt", _c_t))) > 0.5:
		_c_t = float(s.rt)   # (back in step with the server's race: a hitch, or joined mid-race)
	if was == "race" and str(s.get("ph", "")) == "show" and not Net.dedicated:
		var w := int(s.get("win", 0))
		_say(("%s BY A SHELL!" if bool(s.get("photo", false)) else "%s WINS!") % NAMES[maxi(0, w)])
		AudioS.at("cash", L.at(Vector3(L.TRACK_X1, 1.6, L.TRACK_Z)), 0.8, 1.2)


@rpc("authority", "call_remote", "reliable")
func _c_race(cv: Array, at_t := 0.0) -> void:
	_c_curves = cv.duplicate(true)
	_c_t = at_t
	_leader = -1
	_rest_said.clear()
	_photo_fx = false
	_say("AND THEY'RE OFF!" if at_t < 1.0 else "")


@rpc("authority", "call_remote", "reliable")
func _c_curve(i: int, c: Array) -> void:
	if i < _c_curves.size():
		_c_curves[i] = c


func _say(t: String) -> void:
	if t == "":
		return
	_call = t
	_call_t = 2.6


## The running order now (lane indices, leader first).
func order_now() -> Array:
	var o: Array = range(N)
	if _c_curves.size() < N or _c_t < 0.0:
		return o
	var d: Array = []
	for i in N:
		d.append(at_time(_c_curves[i], _c_t))
	o.sort_custom(func(a, b): return float(d[a]) > float(d[b]) or (float(d[a]) == float(d[b]) and _fin(a) < _fin(b)))
	return o


func _fin(i: int) -> float:
	var c: Array = _c_curves[i]
	return float(c[c.size() - 1][0])


## The race caller: who leads, who stopped, the stretch, a photo finish (all from the curves, so every
## client calls the same race).
func _commentary(dt: float) -> void:
	_call_t -= dt
	if _c_t < 0.0 or _c_curves.size() < N:
		return
	var o := order_now()
	var lead: int = o[0]
	var d0 := at_time(_c_curves[lead], _c_t)
	if d0 >= 1.0:
		return
	if lead != _leader and _c_t > 1.5:
		_say("%s TAKES THE LEAD" % NAMES[lead] if _leader >= 0 else "%s GETS AWAY FIRST" % NAMES[lead])
	_leader = lead
	for i in N:
		if resting(_c_curves[i], _c_t) and not _rest_said.has(i):
			_rest_said[i] = true
			_say(["%s TIPPED OVER!", "%s STOPS FOR A NAP", "BISCUIT LICKED %s!"][i % 3] % NAMES[i])
	var d1 := at_time(_c_curves[o[1]], _c_t)
	if d0 > 0.8 and d0 - d1 < 0.04 and not _photo_fx and bool(cs.get("photo", false)):
		_photo_fx = true
		_say("NECK AND NECK...")
	elif d0 > 0.75 and _call_t < 0.0:
		_say("THE STRETCH: %s, %s" % [NAMES[o[0]], NAMES[o[1]]])


func _process(dt: float) -> void:
	if _snails.is_empty():
		return
	var ph := str(cs.get("ph", "bets"))
	if _c_t >= 0.0:
		_c_t += dt
	for i in N:
		var d := 0.0
		if ph != "bets" and i < _c_curves.size():
			d = at_time(_c_curves[i], _c_t)
		var sn: Node3D = _snails[i]
		sn.position = snail_pos(i, d)
		# a little wind-up wobble while it crawls; tipped over while it rests
		var rest: bool = ph == "race" and i < _c_curves.size() and resting(_c_curves[i], _c_t)
		sn.rotation_degrees.x = 70.0 if rest and i % 3 == 0 else 0.0
		sn.rotation_degrees.z = sin(Time.get_ticks_msec() * 0.012 + i) * 4.0 if ph == "race" and not rest and d < 1.0 else 0.0
	if ph == "bets":
		_c_t = -1.0
	if ph == "race":
		_commentary(dt)
	_photo_flash(ph, dt)
	_draw_tote(ph)
	_draw_console(ph)


## The photo-finish camera: a white flash at the line as the first two cross.
func _photo_flash(ph: String, dt: float) -> void:
	if _flash_l == null:
		_flash_l = OmniLight3D.new()
		_flash_l.position = L.at(Vector3(L.TRACK_X1, L.TRACK_H + 1.4, L.TRACK_Z - 1.0))
		_flash_l.omni_range = 5.0
		_flash_l.light_energy = 0.0
		add_child(_flash_l)
	_flash_l.light_energy = maxf(0.0, _flash_l.light_energy - dt * 30.0)
	if ph == "race" and bool(cs.get("photo", false)) and _c_curves.size() == N and _c_t >= 0.0:
		var o := order_now()
		if at_time(_c_curves[o[0]], _c_t) >= 1.0 and not _rest_said.has("flash"):
			_rest_said["flash"] = true
			_flash_l.light_energy = 8.0
			_say("PHOTO FINISH!")
			AudioS.at("click", _flash_l.position, 0.9, 0.6)


func _draw_tote(ph: String) -> void:
	if _tote_head == null:
		return
	var od: Array = cs.get("odds", [])
	var w := int(cs.get("win", -1))
	match ph:
		"bets":
			_tote_head.text = "POST TIME IN %d" % int(cs.get("t", 0))
			_tote_head.modulate = Color(1, 0.85, 0.3)
		"race":
			_tote_head.text = "AND THEY'RE OFF!"
			_tote_head.modulate = Color(1, 0.55, 0.3)
		_:
			var ow := int(od[w]) if w >= 0 and w < od.size() else 0
			_tote_head.text = "%s WINS   %d:1   10 PAYS %d" % [NAMES[maxi(0, w)], ow, 10 * (ow + 1)]
			_tote_head.modulate = Color(0.5, 1.0, 0.45)
	var o := order_now() if ph != "bets" else range(N)
	for i in N:
		var row: Array = _tote_rows[i]
		var oi := int(od[i]) if i < od.size() else 0
		(row[0] as Label3D).text = "%d  %s" % [i + 1, NAMES[i]]
		(row[1] as Label3D).text = "%d:1" % oi if oi > 0 else ""
		var col := Color(0.95, 1.0, 0.85)
		if ph == "bets":
			(row[2] as Label3D).text = FORMS[i]
		else:
			var place := o.find(i) + 1
			(row[2] as Label3D).text = ["1ST", "2ND", "3RD", "4TH", "5TH", "6TH"][place - 1]
			col = Color(0.5, 1.0, 0.45) if (ph == "show" and i == w) else (Color(1, 0.9, 0.5) if place == 1 else Color(0.8, 0.85, 0.75))
		(row[0] as Label3D).modulate = col
		(row[2] as Label3D).modulate = col
	if _tote_call != null:
		_tote_call.text = _call if _call_t > 0.0 or ph == "show" else ""


## The consoles: the odds over each snail button, my chips under it (and what they'd pay; after the race, what
## the winner paid me), the race LED.
func _draw_console(ph: String) -> void:
	if race_leds.is_empty() or _odds_ls.is_empty():
		return
	var od: Array = cs.get("odds", [])
	var mine: Dictionary = casino.me.get("derby_mine", {})
	var paid := int(casino.me.get("derby_paid", 0))
	var w := int(cs.get("win", -1))
	var txt := ""
	var col := Color(1, 0.85, 0.3)
	if ph == "bets":
		txt = "OFF IN %d" % int(cs.get("t", 0))
	elif ph == "race":
		txt = _call if _call_t > 0.0 and _call != "" else "THEY'RE\nOFF!"
		col = Color(1, 0.5, 0.3)
	else:
		txt = "%s\nWINS" % NAMES[maxi(0, w)]
		col = Color(0.5, 1, 0.45)
	for ci in _odds_ls.size():
		for i in N:
			(_odds_ls[ci][i] as Label3D).text = ("%d:1" % int(od[i])) if i < od.size() else ""
			var v := int(mine.get(i, 0))
			var ml: Label3D = _mine_ls[ci][i]
			if ph == "show" and i == w and paid > 0:
				ml.text = "PAID\n%s" % Chips.fmt(paid)
			elif v > 0 and i < od.size():
				ml.text = "%s\nPAYS %s" % [Chips.fmt(v), Chips.fmt(v * (int(od[i]) + 1))]
			else:
				ml.text = ""
		var rl = race_leds[ci]
		rl.status = txt.replace(" TAKES THE LEAD", "\nLEADS").replace(" GETS AWAY FIRST", "\nLEADS").replace("THE STRETCH: ", "STRETCH\n")
		rl.status_col = col
		rl.redraw(0)


## Where a win pops up (casino.gd _c_result): over the finish line, in the race camera's view.
func fx_pos(_pid: int) -> Vector3:
	return L.at(Vector3(L.TRACK_X1 + 0.4, L.TRACK_H + 0.7, L.TRACK_Z))


## The camera. Between races, after your first press at a console: at your eyes over it (you aim at the
## buttons). During the race, for whoever is at a console: a camera that rides along the near rail with the
## leader, then, for the last metres, sits low at the finish line looking back up the track (the photo finish).
## Walking away gives the orbit camera back.
func focus_xf(p):
	var ph := str(cs.get("ph", "bets"))
	if ph != "bets" and btn.engaged(id, 1.5):
		var lo := track_lo_z()
		var o := order_now()
		var dl := at_time(_c_curves[o[0]], _c_t) if _c_curves.size() == N and _c_t >= 0.0 else (1.0 if ph == "show" else 0.0)
		if dl > 0.82 or ph == "show":
			return Transform3D(Basis(), L.at(Vector3(L.TRACK_X1 - 1.3, L.TRACK_H + 0.95, lo - 0.9))).looking_at(L.at(Vector3(L.TRACK_X1 + 1.8, L.TRACK_H + 0.05, L.TRACK_Z)), Vector3.UP)
		var lx := lerpf(L.TRACK_X0, L.TRACK_X1, clampf(dl, 0.0, 1.0))
		var cx := clampf(lx - 0.6, L.TRACK_X1 + 1.0, L.TRACK_X0 - 1.5)
		return Transform3D(Basis(), L.at(Vector3(cx + 1.2, L.TRACK_H + 1.7, lo - 2.0))).looking_at(L.at(Vector3(cx - 0.4, L.TRACK_H, L.TRACK_Z)), Vector3.UP)
	if not btn.engaged(id):
		return null
	var ci := clampi(con_of(str(btn.last_press.get("bid", ""))), 0, CON_XS.size() - 1)
	var c := con_c(ci)
	return {"xf": Transform3D(Basis(), c + Vector3(0.25, 0.95, -1.0)).looking_at(c + Vector3(0.0, -0.05, 0.5), Vector3.UP), "key": "console%d" % ci}


func button_lit(bid: String) -> bool:
	if bare(bid).begins_with("s"):
		return str(cs.get("ph", "bets")) == "bets"
	return true


## (No card, no prompt line: the consoles' LEDs and the tote board say it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
