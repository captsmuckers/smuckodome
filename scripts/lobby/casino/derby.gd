extends "res://scripts/lobby/casino/table.gd"
## THE SNAIL DERBY (casino.md 3.5): 6 wind-up snails race down a track inlaid in Earl's bar top every 2
## minutes. The tote board shows each snail's odds (2:1 to 8:1) and form. Bet at the 6 coasters at the
## south end of the bar: stand at one and press {use} (25 a press).
## The race is decided on the server (its own RNG; odds are set so a snail at N:1 wins about 0.9/(N+1)
## of the time) and sent as one event: each snail's progress curve (time, distance points, with its
## tip-overs, naps and Biscuit licks). Clients play the curves; snails are not entities.
## Rigging is legal: {slap} the bar right next to a snail during the race and it stops to "rest" for a
## moment (the server changes its curve from now on and sends it again). The board names the meddlers.

const N := 6
const NAMES := ["GARY", "SHELLY", "TURBO", "SIR SLIMES", "NUGGET", "DOT JR."]
const FORMS := ["hates loud noises", "had a big breakfast", "fast on a wet bar", "naps a lot", "Biscuit's favourite", "never finished a race"]
const COLS := [Color(1, 0.4, 0.4), Color(0.4, 0.7, 1), Color(1, 0.85, 0.3), Color(0.6, 1, 0.5), Color(0.9, 0.55, 1), Color(1, 0.6, 0.3)]
const BET := 25
const CYCLE_BETS := 80.0
const RACE := 18.0            # the winner's time
const SHOW := 8.0
const TRACK_Z0 := -1.6        # start (casino coordinates, along the bar)
const TRACK_Z1 := 9.6         # finish
const RTP := 0.9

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

# client
var cs := {}
var _snails: Array = []
var _c_curves: Array = []
var _c_t := -1.0
var _tote: Label3D = null


func _init() -> void:
	id = "derby"
	steps = [BET]
	limit = 500


static func coaster_pos(i: int) -> Vector3:
	return L.at(Vector3(L.PATRON_X, 0, L.coaster_z(i)))


func coaster_at(pos: Vector3) -> int:
	var d := pos - L.C
	if d.x < L.BAR_X - 2.3 or d.x > L.BAR_X - 0.2 or d.y > 2.5:
		return -1
	for i in N:
		if absf(d.z - L.coaster_z(i)) < L.COASTER_GAP * 0.5:
			return i
	return -1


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
		Build.box(self, Vector3(0.5, 0.012, L.COASTER_GAP - 0.1), coaster_pos(i) + Vector3(0.15, 0.007, 0), (COLS[i] as Color).darkened(0.35), Vector3.ZERO, false)
		Build.paint(self, "%d" % (i + 1), coaster_pos(i) + Vector3(0.15, 0.02, 0), 50, Color(1, 1, 0.9), -90.0)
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
	key_hint("SNAIL DERBY: {use} at a coaster", L.at(Vector3(L.PATRON_X - 0.6, 2.2, 9.0)), 6.0)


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
	# The real chances follow the posted odds (about 90% back on every snail)
	tot = 0.0
	for i in N:
		strength[i] = RTP / (int(odds[i]) + 1.0)
		tot += float(strength[i])
	for i in N:
		strength[i] = float(strength[i]) / tot
	meddle.clear()
	_dirty = true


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
## curve). Can change the winner; the board says who did it.
func meddle_with(pid: int, i: int) -> void:
	var c: Array = curves[i]
	var now := at_time(c, race_t)
	var out: Array = []
	for p in c:
		if float(p[0]) < race_t:
			out.append(p)
	out.append([race_t, now])
	out.append([race_t + 1.5, now])
	for p in c:
		if float(p[0]) > race_t:
			out.append([float(p[0]) + 1.5, p[1]])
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
	return coaster_at(p.global_position) >= 0


func legal(kind: String) -> bool:
	return kind.is_valid_int() and int(kind) >= 0 and int(kind) < N


func on_bet(pid: int, kind: String, amount: int) -> void:
	bets.append({"pid": pid, "snail": int(kind), "amt": amount})
	_dirty = true
	sfx("tick", coaster_pos(int(kind)), 0.6, 1.2)


func tick(dt: float) -> void:
	for p in inside_players():
		var pid: int = p.peer_id
		var pr := pressed(pid)
		var c := coaster_at(p.global_position)
		if c >= 0 and (pr & 8) and p.grab_target == null and phase == "bets":
			var err: String = casino.try_bet(pid, id, str(c), BET)
			if err == "balance":
				note(pid, "Not enough chips", false)
				casino.pity_check(pid)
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
	for b in bets:
		var win := int(b.snail) == first
		var pay := int(b.amt) * (int(odds[first]) + 1) if win else 0
		casino.settle(id, int(b.pid), int(b.amt), pay, true)
		if win:
			note(int(b.pid), "%s WINS THE DERBY!  +%d chips" % [NAMES[first], pay], true)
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


## The camera: during the race (and the photo finish), anyone at the coasters or along the counter watches
## the whole track from above the bar; the orbit camera comes back when betting opens or you walk away.
func focus_xf(p):
	var ph := str(cs.get("ph", "bets"))
	var d: Vector3 = p.global_position - L.C
	if ph == "bets" or d.x < L.BAR_X - 3.0 or d.x > L.BAR_X or d.z < TRACK_Z0 - 1.0 or d.z > L.BAR_Z1 or d.y > 2.5:
		return null
	var mid := (TRACK_Z0 + TRACK_Z1) * 0.5
	return Transform3D(Basis(), L.at(Vector3(L.BAR_X - 4.6, 5.2, mid))).looking_at(L.at(Vector3(L.BAR_X, L.BAR_H, mid)), Vector3.UP)


func panel(p) -> Dictionary:
	if held_by(p) != null:
		return {}
	var c := coaster_at(p.global_position)
	if c < 0:
		return {}
	var od: Array = cs.get("odds", [])
	var ph := str(cs.get("ph", "bets"))
	var card := {"title": "SNAIL DERBY", "how": "Bet on a snail at its coaster; the first one over the line pays its odds. Slap the bar by a snail and it naps.",
		"bet": "%d a bet    riding %d" % [BET, riding()]}
	if ph == "bets":
		card.bet += "    off in %d s" % int(cs.get("t", 0))
		card.keys = "{use} bet %d on %s (%s)" % [BET, NAMES[c], ("%d:1" % int(od[c])) if c < od.size() else "?"]
	else:
		card.keys = "THEY'RE OFF!    {slap} the bar next to a snail to make it rest"
		card.hot = true
	return card


func prompt(p) -> String:
	if held_by(p) != null:
		return ""
	var c := coaster_at(p.global_position)
	if c < 0:
		return ""
	var od: Array = cs.get("odds", [])
	if str(cs.get("ph", "bets")) != "bets":
		return "The race is on: {slap} the bar next to a snail to make it stop and rest"
	return "{use} bet %d on %s (%s)" % [BET, NAMES[c], ("%d:1" % int(od[c])) if c < od.size() else "?"]
