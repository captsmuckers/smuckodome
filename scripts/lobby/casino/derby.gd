extends "res://scripts/lobby/casino/table.gd"
## THE SNAIL DERBY (casino.md 3.5): 6 wind-up snails race down a track inlaid in Earl's bar top every 80 s.
## The tote board over the bar shows each snail's odds (2:1 to 8:1) and form. Bet at the DERBY CONSOLE in
## front of the south end of the bar (machine buttons, casino/buttons.gd; 2026-11-29, the owner: no floor
## spots): type a bet on its keypad (10 to 100), press a snail's button (in its shell colour, its odds on a
## little LED over it) to put the bet on it (press again for more, up to 500 a race). The race LED counts
## down to post time and calls the winner; wins flash on the bet LED.
## The race is decided on the server (its own RNG; odds are set so a snail at N:1 wins about 0.9/(N+1)
## of the time) and sent as one event: each snail's progress curve (time, distance points, with its
## tip-overs, naps and Biscuit licks). Clients play the curves; snails are not entities.
## Rigging is legal: {slap} the bar right next to a snail during the race and it stops to "rest" for a
## moment (the server changes its curve from now on and sends it again). The board names the meddlers. It
## can't change the winner (meddle_with), so it's comedy, not an edge.

const N := 6
const NAMES := ["GARY", "SHELLY", "TURBO", "SIR SLIMES", "NUGGET", "DOT JR."]
const FORMS := ["hates loud noises", "had a big breakfast", "fast on a wet bar", "naps a lot", "Biscuit's favourite", "never finished a race"]
const COLS := [Color(1, 0.4, 0.4), Color(0.4, 0.7, 1), Color(1, 0.85, 0.3), Color(0.6, 1, 0.5), Color(0.9, 0.55, 1), Color(1, 0.6, 0.3)]
const MIN_BET := 10
const MAX_BET := 100
const START_BET := 25
const CYCLE_BETS := 80.0
const RACE := 18.0            # the winner's time
const SHOW := 8.0
const TRACK_Z0 := -1.6        # start (casino coordinates, along the bar)
const TRACK_Z1 := 9.6         # finish
const RTP := 0.9
const RTP_MAX := 0.95       # no race card may return more than this (the posted odds are rounded and clamped)
const REST := 1.5           # a slapped snail stops this long

var phase := "bets"
var timer := CYCLE_BETS
var odds: Array = []          # N:1 per snail
var strength: Array = []      # win chances
var curves: Array = []        # per snail: [[t, distance 0..1], ...]
var winner := -1
var bets: Array = []          # {"pid", "snail", "amt"}
var meddle := {}              # pid -> times
var race_t := 0.0
var _rng := RandomNumberGenerator.new()
var _dirty := true
var _refresh := 0.0
var st := {"races": 0, "meddles": 0, "wins": {}}
var _con_of := {}             # (one console: kept for the LED flashes)
var kp                        # every peer: the console's bet keypad
var race_led                  # the race LED (a display-only keypad)

# client
var cs := {}
var _snails: Array = []
var _c_curves: Array = []
var _c_t := -1.0
var _tote: Label3D = null
var _odds_l: Array = []       # the odds LED over each snail button
var _mine_l: Array = []       # my chips on each snail (under its button)


func _init() -> void:
	id = "derby"
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = 500


# ------------------------------------------------------------------ the console (a stand against the bar front, facing west)
const TILT := 30.0
const CON_Z := 9.0            # casino coordinates: its middle, along the bar (past the finish line)
const CON_W := 1.62
const CON_D := 0.5


static func con_c() -> Vector3:
	return L.at(Vector3(L.BAR_X - L.BAR_D * 0.5 - 0.32, 0.98, CON_Z))


static func desk_n() -> Vector3:
	return Vector3(-sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)), 0)


static func desk_d() -> Vector3:   # along the desk, toward the player (west)
	return Vector3(-cos(deg_to_rad(TILT)), -sin(deg_to_rad(TILT)), 0)


## A point on the console: u toward the player, a across (+ = the player's right, facing the bar = +Z).
static func on_desk(u: float, a: float) -> Vector3:
	return con_c() + desk_d() * u + Vector3(0, 0, a)


## Where you stand to use it.
static func con_spot() -> Vector3:
	return Vector3(con_c().x - 0.75, L.C.y, con_c().z)


static func at_console(pos: Vector3) -> bool:
	var d := pos - con_spot()
	return absf(d.z) < 0.75 and d.x > -0.5 and d.x < 0.3 and d.y < 2.0


const SNAIL_A0 := -0.06
const SNAIL_PITCH := 0.148      # (2026-12-03: was 0.125, the round caps crowded each other in the console camera)


func _console() -> void:
	var n := desk_n()
	var d := desk_d()
	var across := Vector3(0, 0, 1)
	var c := con_c()
	Build.collider(self, Vector3(0.34, 0.8, CON_W), Vector3(c.x + 0.04, L.C.y + 0.42, c.z))
	kp = Keypad.new(btn, self, "", MIN_BET, MAX_BET, START_BET)
	kp.build_keys(self, on_desk(-0.12, -0.74) + n * 0.002, across, d, n, 0.066, 0.076)
	kp.build_presets(self, on_desk(-0.12, -0.495), across, d, n, 0.064, 0.076)
	kp.build_led(self, on_desk(-0.1, -0.325) + n * 0.001, -d, n, 0.17, 0.13)
	race_led = Keypad.new(btn, self, "race.", 0, 0, 0)
	race_led.build_led(self, on_desk(0.075, -0.325) + n * 0.001, -d, n, 0.17, 0.13)
	if race_led.lim != null:
		race_led.lim_text("POST TIME")
	for i in N:
		btn.add(self, "s%d" % i, self, Buttons.face(on_desk(0.01, SNAIL_A0 + i * SNAIL_PITCH), n, -d), {"glyph": str(i + 1), "label": "BET ON %s" % NAMES[i],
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
	trim.transform = Buttons.face(on_desk(CON_D * 0.5, 0.0) - n * 0.012, n, -d)
	add_child(trim)
	Build.box(self, Vector3(0.3, 0.8, CON_W - 0.04), Vector3(c.x + 0.04, L.C.y + 0.4, c.z), L.PANEL, Vector3.ZERO, false)
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	for i in N:
		# the odds LED over the button, the name and my chips under it
		var a := SNAIL_A0 + i * SNAIL_PITCH
		var scr := MeshInstance3D.new()
		var sb := BoxMesh.new()
		sb.size = Vector3(0.11, 0.01, 0.065)
		scr.mesh = sb
		scr.material_override = Build.mat(Color(0.03, 0.05, 0.04))
		scr.transform = Buttons.face(on_desk(-0.115, a) + n * 0.004, n, -d)
		add_child(scr)
		_odds_l.append(_face_label(on_desk(-0.115, a) + n * 0.011, 0.035, Color(0.45, 1, 0.5), lb))
		var nm := _face_label(on_desk(0.083, a) + n * 0.003, 0.019, (COLS[i] as Color).lightened(0.3), lb)
		nm.text = NAMES[i]
		_mine_l.append(_face_label(on_desk(0.118, a) + n * 0.003, 0.022, Color(1, 0.9, 0.45), lb))
	var sign := L.neon(self, "SNAIL DERBY", Vector3(c.x - 0.05, L.C.y + 0.6, c.z), 40, Color(0.6, 1.0, 0.5), -90.0)
	sign.pixel_size = 0.005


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


static func lane_x(i: int) -> float:
	return L.BAR_X - L.BAR_D * 0.5 + 0.09 + i * ((L.BAR_D - 0.18) / (N - 1))


static func snail_pos(i: int, d: float) -> Vector3:
	return L.at(Vector3(lane_x(i), L.BAR_H + 0.04, lerpf(TRACK_Z0, TRACK_Z1, clampf(d, 0.0, 1.0))))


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


func build() -> void:
	for i in N:
		Build.box(self, Vector3(0.02, 0.005, TRACK_Z1 - TRACK_Z0), L.at(Vector3(lane_x(i) + 0.055, L.BAR_H + 0.003, (TRACK_Z0 + TRACK_Z1) * 0.5)), Color(0.9, 0.9, 0.85), Vector3.ZERO, false)
	Build.box(self, Vector3(L.BAR_D, 0.006, 0.04), L.at(Vector3(L.BAR_X, L.BAR_H + 0.004, TRACK_Z1)), Color(0.95, 0.95, 0.95), Vector3.ZERO, false)
	if not Net.dedicated:
		for i in N:
			var s := Node3D.new()
			s.position = snail_pos(i, 0.0)
			add_child(s)
			Build.cyl(s, 0.045, 0.06, Vector3(0, 0.035, 0), COLS[i], Vector3(90, 0, 0), false)
			Build.box(s, Vector3(0.03, 0.02, 0.1), Vector3(0, 0.01, 0.02), Color(0.75, 0.85, 0.5), Vector3.ZERO, false)
			_snails.append(s)
		var tb := Node3D.new()
		tb.position = L.at(Vector3(L.BAR_X + 0.6, 3.0, 8.5))
		add_child(tb)
		Build.box(tb, Vector3(0.08, 1.3, 3.4), Vector3(0.05, 0, 0), Color(0.08, 0.1, 0.08), Vector3.ZERO, false)
		_tote = Build.label(tb, "", Vector3(-0.01, 0, 0), 20, Color(0.95, 1.0, 0.85), false)
		_tote.rotation_degrees.y = -90
		_tote.pixel_size = 0.005
		_tote.outline_size = 0
		_tote.double_sided = false
	_console()


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))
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
	meddle.clear()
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


## A progress curve that finishes at `finish` seconds with some comedy stops on the way.
func _curve(finish: float) -> Array:
	var pts: Array = [[0.0, 0.0]]
	var t := 0.0
	var d := 0.0
	var segs := 8
	var stops := _rng.randi_range(0, 2)
	var raw: Array = []
	var tot := 0.0
	for k in segs:
		var w := _rng.randf_range(0.5, 1.5)
		raw.append(w)
		tot += w
	var move_time := finish - stops * 1.2
	for k in segs:
		var dt: float = move_time / segs
		d += float(raw[k]) / tot
		t += dt
		pts.append([t, minf(d, 1.0)])
		if stops > 0 and _rng.randf() < 0.3 and k < segs - 1:
			stops -= 1
			t += 1.2   # tipped over / a nap / Biscuit licked it
			pts.append([t, minf(d, 1.0)])
	pts[pts.size() - 1] = [finish, 1.0]
	return pts


func _start_race() -> void:
	phase = "race"
	race_t = 0.0
	winner = pick_winner()
	curves.clear()
	for i in N:
		var fin := RACE if i == winner else RACE + _rng.randf_range(0.4, 5.0)
		curves.append(_curve(fin))
	st.races += 1
	bcast("_c_race", [curves])
	sfx("bell", L.at(Vector3(L.BAR_X, 1.4, TRACK_Z0)), 0.8, 1.3)
	_dirty = true


## Slapping the bar next to a snail mid-race: it stops to rest for 1.5 s from now (the server re-draws its
## curve); the board says who did it. It never changes the winner (2026-12-03 casino bug pass: a player
## could bet a long shot and slap every leader back, about +4,000 chips a race): the winner was drawn at post
## time at the posted odds, so a slapped winner rests (less near the line), then sprints to its old finish time,
## and a slapped loser only loses by more.
func meddle_with(pid: int, i: int) -> void:
	var c: Array = curves[i]
	var now := at_time(c, race_t)
	var fin := _finish_time(i)
	var rest := REST if i != winner else clampf(fin - 0.4 - race_t, 0.0, REST)
	var out: Array = []
	for p in c:
		if float(p[0]) < race_t:
			out.append(p)
	out.append([race_t, now])
	out.append([race_t + rest, now])
	var from := race_t + rest
	for p in c:
		if float(p[0]) > race_t:
			var tt := float(p[0]) + rest
			if i == winner and fin > race_t:   # (squeezed back into the time it had left: it still finishes at fin)
				tt = from + (float(p[0]) - race_t) / (fin - race_t) * (fin - from)
			out.append([tt, p[1]])
	curves[i] = out
	meddle[pid] = int(meddle.get(pid, 0)) + 1
	st.meddles += 1
	bcast("_c_curve", [i, out])
	_dirty = true


func _finish_time(i: int) -> float:
	var c: Array = curves[i]
	return float(c[c.size() - 1][0])


func betting_open() -> bool:
	return phase == "bets"


func in_range(p) -> bool:
	return p.global_position.distance_to(con_c()) <= Buttons.REACH + 0.3


func legal(kind: String) -> bool:
	return kind.is_valid_int() and int(kind) >= 0 and int(kind) < N


func on_bet(pid: int, kind: String, amount: int) -> void:
	bets.append({"pid": pid, "snail": int(kind), "amt": amount})
	_dirty = true
	sfx("clink", con_c(), 0.6, 1.2)


## Machine buttons: the keypad, "s0".."s5" (my bet on that snail).
func button_enabled(_pid: int, bid: String) -> bool:
	if kp.handles(bid):
		return true
	return bid.begins_with("s") and phase == "bets"


func on_button(pid: int, bid: String) -> void:
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	var i := int(bid.substr(1))
	if i < 0 or i >= N:
		return
	if not kp.ok(pid, chips(pid)):
		kp.flash(pid, "NOT ENOUGH CHIPS" if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET else "BET %d-%d" % [MIN_BET, MAX_BET])
		if kp.value(pid) > chips(pid):
			casino.pity_check(pid)
		return
	var err: String = casino.try_bet(pid, id, str(i), kp.value(pid))
	kp.used(pid)
	if err == "limit":
		kp.flash(pid, "LIMIT %d A RACE" % limit)
	elif err == "balance":
		kp.flash(pid, "NOT ENOUGH CHIPS")
		casino.pity_check(pid)
	elif err == "closed":
		kp.flash(pid, "THEY'RE OFF")


func tick(dt: float) -> void:
	for p in inside_players():
		var pid: int = p.peer_id
		var pr := pressed(pid)
		if phase == "race" and (pr & 4) and p.grab_target == null:
			var d: Vector3 = p.global_position - L.C
			if d.x > L.BAR_X - 1.6 and d.x < L.BAR_X:
				for i in N:
					var sp := snail_pos(i, at_time(curves[i], race_t))
					if absf(sp.z - p.global_position.z) < 0.9 and _finish_time(i) > race_t:
						meddle_with(pid, i)
						sfx("clunk", sp, 0.8, 1.3)
						break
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
	for b in bets:
		var win := int(b.snail) == first
		var pay := int(b.amt) * (int(odds[first]) + 1) if win else 0
		casino.settle(id, int(b.pid), int(b.amt), pay, true)
		won[int(b.pid)] = int(won.get(int(b.pid), 0)) + pay
	for pid in won:
		if int(won[pid]) > 0:
			kp.flash(pid, "WIN %s" % Chips.fmt(int(won[pid])), Color(0.5, 1.0, 0.45), 5.0)
		else:
			kp.flash(pid, "NO LUCK", Color(1, 0.4, 0.35), 3.0)
	bets.clear()
	sfx("cash", L.at(Vector3(L.BAR_X, 1.4, TRACK_Z1)), 1.0, 1.0)
	_dirty = true


func teardown() -> void:
	bets.clear()


func _state() -> Dictionary:
	var md: Array = []
	var tot := 0
	for pid in meddle:
		tot += int(meddle[pid])
		md.append("%s x%d" % [mode.pname_of(pid), int(meddle[pid])])
	return {"ph": phase, "t": ceili(timer) if phase == "bets" else 0, "odds": odds, "win": winner if phase == "show" else -1, "meddle": "%d (%s)" % [tot, ", ".join(PackedStringArray(md))] if tot > 0 else ""}


## My chips on each snail (casino.me "derby_mine"), for the labels under the snail buttons.
func my_state(p) -> Dictionary:
	var mine := {}
	for b in bets:
		if int(b.pid) == p.peer_id:
			mine[int(b.snail)] = int(mine.get(int(b.snail), 0)) + int(b.amt)
	return {"derby_mine": mine}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])
	if phase == "race":
		to_peer(pid, "_c_race", [curves])


## Labs: how often each snail wins over many sims, against its posted odds.
func lab_rtp(races: int) -> Dictionary:
	var paid := 0.0
	for r in races:
		_new_card()
		var w := pick_winner()
		paid += (int(odds[w]) + 1.0) / N   # 1 chip on every snail
	return {"rtp": snappedf(paid / races, 0.001), "ok": absf(paid / races - RTP) < 0.03}


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	cs = s


@rpc("authority", "call_remote", "reliable")
func _c_race(cv: Array) -> void:
	_c_curves = cv.duplicate(true)
	_c_t = 0.0


@rpc("authority", "call_remote", "reliable")
func _c_curve(i: int, c: Array) -> void:
	if i < _c_curves.size():
		_c_curves[i] = c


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
		(_snails[i] as Node3D).position = snail_pos(i, d)
	if ph == "bets":
		_c_t = -1.0
	if _tote != null:
		var lines: Array = ["SNAIL DERBY", ("POST TIME IN %d" % int(cs.get("t", 0))) if ph == "bets" else ("AND THEY'RE OFF!" if ph == "race" else "%s WINS!" % NAMES[maxi(0, int(cs.get("win", 0)))])]
		var od: Array = cs.get("odds", [])
		for i in mini(N, od.size()):
			lines.append("%d %s  %d:1  (%s)" % [i + 1, NAMES[i], int(od[i]), FORMS[i]])
		if str(cs.get("meddle", "")) != "":
			lines.append("Interference: %s" % cs.meddle)
		_tote.text = "\n".join(PackedStringArray(lines))
	_draw_console(ph)


## The console: the odds over each snail button, my chips under it, the race LED.
func _draw_console(ph: String) -> void:
	if race_led == null or _odds_l.is_empty():
		return
	var od: Array = cs.get("odds", [])
	var mine: Dictionary = casino.me.get("derby_mine", {})
	for i in N:
		(_odds_l[i] as Label3D).text = ("%d:1" % int(od[i])) if i < od.size() else ""
		var v := int(mine.get(i, 0))
		(_mine_l[i] as Label3D).text = Chips.fmt(v) if v > 0 else ""
	var txt := ""
	var col := Color(1, 0.85, 0.3)
	if ph == "bets":
		txt = "OFF IN %d" % int(cs.get("t", 0))
	elif ph == "race":
		txt = "THEY'RE\nOFF!"
		col = Color(1, 0.5, 0.3)
	else:
		txt = "%s\nWINS" % NAMES[maxi(0, int(cs.get("win", 0)))]
		col = Color(0.5, 1, 0.45)
	race_led.status = txt
	race_led.status_col = col
	race_led.redraw(0)


## Where a win pops up (casino.gd _c_result): over the finish line, in the race camera's view.
func fx_pos(_pid: int) -> Vector3:
	return L.at(Vector3((lane_x(0) + lane_x(5)) * 0.5, L.BAR_H + 0.6, TRACK_Z1))


## The camera: during the race (and the photo finish), whoever is playing at the console watches the
## whole track from above the bar; between races, after your first press at the console, it's at your eyes
## over it (you aim at the buttons). Walking away gives the orbit camera back.
func focus_xf(p):
	var ph := str(cs.get("ph", "bets"))
	var d: Vector3 = p.global_position - L.C
	var near: bool = not (d.x < L.BAR_X - 3.0 or d.x > L.BAR_X or d.z < TRACK_Z0 - 1.0 or d.z > L.BAR_Z1 or d.y > 2.5)
	if ph != "bets" and near and btn.engaged(id, 1.5):
		var mid := (TRACK_Z0 + TRACK_Z1) * 0.5
		return Transform3D(Basis(), L.at(Vector3(L.BAR_X - 4.6, 5.2, mid))).looking_at(L.at(Vector3(L.BAR_X, L.BAR_H, mid)), Vector3.UP)
	if not btn.engaged(id):
		return null
	var c := con_c()
	return {"xf": Transform3D(Basis(), c + Vector3(-1.0, 0.95, -0.25)).looking_at(c + Vector3(0.5, -0.05, 0.0), Vector3.UP), "key": "console"}


func button_lit(bid: String) -> bool:
	if bid.begins_with("s"):
		return str(cs.get("ph", "bets")) == "bets"
	return true


## (No card, no prompt line: the console's LEDs and the tote board say it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
