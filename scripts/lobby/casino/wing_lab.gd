extends RefCounted
## Headless labs for THE REC ROOM's machines (./lab.sh casino_hilo casino_balloon casino_keno casino_climb
## casino_cross), run from casino_lab.gd (its tick hands these over), plus the Rec Room parts of
## casino_buttons, casino_pay and casino_layout. Each game lab:
##   rtp      the game's own maths over 200k simulated rounds of random play (92-96% back)
##   round    a full round played only with button presses through the server path (keypad bet, PLAY, the
##            game's buttons, CASH OUT) with forced outcomes: the chips come out exactly right
##   bust     a forced loss takes exactly the stake
##   away     walking off mid-round cashes out what you had (and gives the camera back)
##   camera   the first press takes the camera to the machine (casino.cam_by)
##   others   someone else's machine is hands off
## A step list runs in order: each step is a Callable(lab) -> bool (true = done, false = ask again next tick).

const L = preload("res://scripts/lobby/casino/layout.gd")
const LABS := ["casino_hilo", "casino_balloon", "casino_keno", "casino_climb", "casino_cross"]
const TIDS := ["hilo", "balloon", "keno", "climb", "cross"]

static var s := {}


static func handles(lab_id: String) -> bool:
	return LABS.has(lab_id)


static func _t(lab) -> Dictionary:
	return lab.casino.tables


static func _chips(lab) -> int:
	return lab.casino.chips_of(1)


static func _set_chips(lab, n: int) -> void:
	var w: Dictionary = lab.casino.wallet(1)
	w.chips = n
	w.earned = 10


static func _keys(lab, tid: String, pre: String, n: int) -> Array:
	var out: Array = []
	for k in ["kC"] + Array(str(n).split("")).map(func(c): return "k" + c):
		out.append(lab.bp(tid, pre + k))
	return out


static func _away(lab) -> void:
	lab.mode.respawn(lab.me, L.at(Vector3(8.8, 1.0, 18.5)))   # (the middle of the Rec Room: out of every machine's reach)


## Run the scenario's steps, one at a time.
static func run(lab) -> void:
	if s.is_empty():
		s = {"i": 0, "wait": 0.0, "steps": _plan(Net.lab), "t0": 0.0}
		lab.m["steps"] = []
	if lab.t < 0.4:
		return
	var steps: Array = s.steps
	if int(s.i) >= steps.size():
		return
	if float(s.wait) > 0.0:
		s.wait = float(s.wait) - 1.0 / 60.0
		return
	var st: Array = steps[int(s.i)]
	if float(s.t0) == 0.0:
		s.t0 = lab.t
	var done: bool = (st[1] as Callable).call(lab)
	if done:
		(lab.m.steps as Array).append(st[0])
		s.i = int(s.i) + 1
		s.wait = float(st[2]) if st.size() > 2 else 0.0
		s.t0 = 0.0
	elif lab.t - float(s.t0) > 30.0:
		lab.m["stuck"] = st[0]
		lab._report(false)


static func _near(a, b: float) -> bool:
	return absf(float(a) - b) < 0.0006


static func since(lab) -> float:
	return lab.t - float(s.t0)


static func _plan(lab_id: String) -> Array:
	match lab_id:
		"casino_hilo":
			return _hilo()
		"casino_balloon":
			return _balloon()
		"casino_keno":
			return _keno()
		"casino_climb":
			return _climb()
		"casino_cross":
			return _cross()
	return []


## The shared steps round a game: the RTP, the start (chips, stand at the machine), the end (report).
static func _rtp_step(tid: String, lo := 0.92, hi := 0.96) -> Array:
	return ["rtp", func(lab) -> bool:
		var r: Dictionary = _t(lab)[tid].lab_rtp(200000)
		r.rtp = snappedf(float(r.rtp), 0.0001)
		lab.m["rtp"] = r
		lab.m["rtp_ok"] = float(r.rtp) >= lo and float(r.rtp) <= hi
		return true]


static func _start_step(tid: String) -> Array:
	return ["start", func(lab) -> bool:
		_set_chips(lab, 1000)
		lab.mode.respawn(lab.me, _t(lab)[tid].stand_pos())
		return true, 0.3]


static func _cam_step(tid: String) -> Array:
	return ["camera", func(lab) -> bool:
		lab.m["cam_at_machine"] = lab.casino.cam_by
		return true]


static func _away_cam_step() -> Array:
	return ["cam_back", func(lab) -> bool:
		lab.m["cam_after_away"] = lab.casino.cam_by
		return true]


static func _report_step(checks: Callable) -> Array:
	return ["report", func(lab) -> bool:
		var ok: bool = checks.call(lab.m)
		ok = ok and bool(lab.m.get("rtp_ok", false)) and str(lab.m.get("cam_after_away", "x")) == "" and str(lab.m.get("cam_at_machine", "")) != ""
		lab._report(ok)
		return true]


## Someone else's machine: a dummy takes it, the host's press is refused; then the dummy walks off.
static func _others_steps(tid: String, bid: String) -> Array:
	return [["others_take", func(lab) -> bool:
		var at: Vector3 = _t(lab)[tid].stand_pos()
		lab.mode.respawn(lab.me, at)
		lab._y = lab.game.spawn("player", at + Vector3(0, 0, 0.3), {"peer": 907, "name": "Cousin", "color": Color.ORANGE})
		lab.casino.wallet(907).chips = 500
		lab.casino.btn._rate.clear()
		lab.m["others_dummy"] = lab.casino.btn.use(907, tid, bid)
		return true, 0.1],
		["others_refused", func(lab) -> bool:
		var r: String = lab.bp(tid, bid)
		lab.m["others_refused"] = "disabled" if r == "taken" else r   # (since 2026-12-03 fair play: you can't even step in beside them)
		lab._y.global_position = L.at(Vector3(8.8, 1.0, 14.0))
		return true, 0.3]]


# ------------------------------------------------------------------ HI-LO

static func _hilo() -> Array:
	var H := func(lab): return _t(lab).hilo
	return [_rtp_step("hilo"), _start_step("hilo"),
		["round", func(lab) -> bool:   # 25 on 5s: HIGHER (a 10: right), HIGHER again (a 10: SAME, a push), LOWER (a 3: right), CASH OUT
			var h = H.call(lab)
			var r: Array = _keys(lab, "hilo", "", 25)
			h.force = [4, 9, 22, 15]
			r.append(lab.bp("hilo", "play"))
			r.append(lab.bp("hilo", "cash"))   # (nothing to cash yet: refused)
			r.append(lab.bp("hilo", "hi"))
			lab.m["mult_1"] = snappedf(float(h.rnd.mult), 0.0001)
			r.append(lab.bp("hilo", "hi"))
			lab.m["same_mult"] = snappedf(float(h.rnd.mult), 0.0001)
			lab.m["same_last"] = str(h.rnd.last)
			r.append(lab.bp("hilo", "lo"))
			lab.m["mult_2"] = snappedf(float(h.rnd.mult), 0.0001)
			lab.m["held"] = lab.casino.held_on("hilo", 1)
			r.append(lab.bp("hilo", "cash"))
			lab.m["round_presses"] = r
			lab.m["round_chips"] = [_chips(lab), 1000 - 25 + 47]   # 0.95 x 12/8 x 12/9 = x1.90: 47
			lab.m["round_label"] = h.button_label("hi")
			return true, 0.3],
		_cam_step("hilo"),
		["ace", func(lab) -> bool:   # an ace: LOWER can't win (dark), HIGHER just turns the next card
			var h = H.call(lab)
			var c0 := _chips(lab)
			_keys(lab, "hilo", "", 10)
			h.force = [0, 30, 1]   # A, then a 5 (HIGHER on an ace: nothing changes), then LOWER on the 5: a 2 (right)
			var r: Array = [lab.bp("hilo", "play"), lab.bp("hilo", "lo"), lab.bp("hilo", "hi")]
			lab.m["ace_step"] = [int(h.rnd.step), str(h.rnd.last), snappedf(float(h.rnd.mult), 0.001)]
			r.append(lab.bp("hilo", "lo"))
			r.append(lab.bp("hilo", "cash"))
			lab.m["ace_presses"] = r
			lab.m["ace_chips"] = [_chips(lab), c0 - 10 + 28]   # 0.95 x 12/4 = x2.85: 28
			return true, 0.2],
		["bust", func(lab) -> bool:
			var h = H.call(lab)
			var c0 := _chips(lab)
			_keys(lab, "hilo", "", 25)
			h.force = [4, 1]   # a 5, HIGHER, a 2: wrong
			lab.m["bust_presses"] = [lab.bp("hilo", "play"), lab.bp("hilo", "hi")]
			lab.m["bust_chips"] = [_chips(lab), c0 - 25]
			lab.m["bust_over"] = h.rnd.is_empty()
			return true, 0.2],
		["away", func(lab) -> bool:
			var h = H.call(lab)
			s["c0"] = _chips(lab)
			_keys(lab, "hilo", "", 25)
			h.force = [4, 9]
			lab.m["away_presses"] = [lab.bp("hilo", "play"), lab.bp("hilo", "hi")]
			_away(lab)
			return true, 0.3],
		["away_paid", func(lab) -> bool:
			lab.m["away_chips"] = [_chips(lab), int(s.c0) - 25 + 35]   # x1.425 -> 1.42: 35
			lab.m["away_free"] = H.call(lab).player == 0
			return true, 0.2],
		_away_cam_step(),
		]+ _others_steps("hilo", "play") + [
		_report_step(func(m) -> bool:
			return m.round_presses == ["", "", "", "", "disabled", "", "", "", ""] and _near(m.mult_1, 1.425) and _near(m.same_mult, 1.425) and m.same_last == "same" \
				and _near(m.mult_2, 1.9) and m.held == 25 and m.round_chips[0] == m.round_chips[1] \
				and m.ace_presses == ["", "disabled", "", "", ""] and m.ace_step == [0, "next", 1.0] and m.ace_chips[0] == m.ace_chips[1] \
				and m.bust_presses == ["", ""] and m.bust_chips[0] == m.bust_chips[1] and m.bust_over \
				and m.away_chips[0] == m.away_chips[1] and m.away_free and m.others_dummy == "" and m.others_refused == "disabled")]


# ------------------------------------------------------------------ KENO

static func _keno() -> Array:
	var K := func(lab): return _t(lab).keno
	return [_rtp_step("keno"), ["exact", func(lab) -> bool:
			var ex: Dictionary = K.call(lab).lab_exact()
			var ok := true
			for k in ex:
				ok = ok and float(ex[k]) >= 0.92 and float(ex[k]) <= 0.96
			lab.m["exact"] = ex
			lab.m["exact_ok"] = ok
			return true],
		_start_step("keno"),
		["picks", func(lab) -> bool:
			var k = K.call(lab)
			var r: Array = []
			for x in [1, 2, 3, 4, 5]:
				r.append(lab.bp("keno", "n%d" % x))
			r.append(lab.bp("keno", "n1"))   # un-pick
			lab.m["unpicked"] = k.picks.size()
			r.append(lab.bp("keno", "n1"))
			lab.m["picks_presses"] = r
			lab.m["picks"] = k.picks.duplicate()
			_keys(lab, "keno", "", 20)
			k.force = [1, 2, 3, 4, 40, 39, 38, 37, 36, 35]   # 4 of my 5: x25
			lab.m["play"] = lab.bp("keno", "play")
			lab.m["held"] = lab.casino.held_on("keno", 1)
			lab.m["pick_while_drawing"] = lab.bp("keno", "n9")
			return true, 0.2],
		_cam_step("keno"),
		["draw_paid", func(lab) -> bool:
			if not K.call(lab).rnd.is_empty():
				return false
			lab.m["draw_s"] = snappedf(since(lab) + 0.2, 0.1)
			lab.m["round_chips"] = [_chips(lab), 1000 - 20 + 500]
			return true, 0.1],
		["max_picks", func(lab) -> bool:
			var r: Array = [lab.bp("keno", "clear")]
			for x in range(11, 21):
				r.append(lab.bp("keno", "n%d" % x))
			r.append(lab.bp("keno", "n21"))   # an 11th: refused
			lab.m["max_last"] = r[-1]
			lab.m["max_n"] = K.call(lab).picks.size()
			r = [lab.bp("keno", "quick")]
			lab.m["quick_n"] = K.call(lab).picks.size()
			r.append(lab.bp("keno", "clear"))
			r.append(lab.bp("keno", "play"))   # nothing picked: refused
			lab.m["clear_play"] = r
			return true],
		["bust", func(lab) -> bool:
			var k = K.call(lab)
			s["c0"] = _chips(lab)
			for x in [1, 2]:
				lab.bp("keno", "n%d" % x)
			_keys(lab, "keno", "", 30)
			k.force = [11, 12, 13, 14, 15, 16, 17, 18, 19, 20]
			lab.m["bust_play"] = lab.bp("keno", "play")
			return true],
		["bust_paid", func(lab) -> bool:
			if not K.call(lab).rnd.is_empty():
				return false
			lab.m["bust_chips"] = [_chips(lab), int(s.c0) - 30]
			return true, 0.1],
		["away", func(lab) -> bool:   # walk off mid-draw: the draw (3 of 5: x4) is paid at once
			var k = K.call(lab)
			s["c0"] = _chips(lab)
			lab.bp("keno", "clear")
			for x in [1, 2, 3, 4, 5]:
				lab.bp("keno", "n%d" % x)
			_keys(lab, "keno", "", 25)
			k.force = [1, 2, 3, 30, 31, 32, 33, 34, 35, 36]
			lab.m["away_play"] = lab.bp("keno", "play")
			return true, 0.8],
		["away_go", func(lab) -> bool:
			_away(lab)
			return true, 0.2],
		["away_paid", func(lab) -> bool:
			lab.m["away_chips"] = [_chips(lab), int(s.c0) - 25 + 100]
			lab.m["away_done"] = K.call(lab).rnd.is_empty()
			return true, 0.2],
		_away_cam_step(),
		] + _others_steps("keno", "n7") + [
		_report_step(func(m) -> bool:
			return m.exact_ok and m.picks_presses == ["", "", "", "", "", "", ""] and m.unpicked == 4 and m.picks.size() == 5 and m.play == "" \
				and m.held == 20 and m.pick_while_drawing == "disabled" and m.round_chips[0] == m.round_chips[1] and m.draw_s >= 4.0 \
				and m.max_last == "disabled" and m.max_n == 10 and m.quick_n == 10 and m.clear_play == ["", "", "disabled"] \
				and m.bust_play == "" and m.bust_chips[0] == m.bust_chips[1] and m.away_play == "" and m.away_chips[0] == m.away_chips[1] \
				and m.away_done and m.others_dummy == "" and m.others_refused == "disabled")]


# ------------------------------------------------------------------ TREEHOUSE CLIMB

static func _climb() -> Array:
	var C := func(lab): return _t(lab).climb
	return [_rtp_step("climb"), _start_step("climb"),
		["round", func(lab) -> bool:   # MEDIUM (3 boards, 1 rotten): two good rows, then CASH OUT at x2.13
			var c = C.call(lab)
			var r: Array = [lab.bp("climb", "d1")]
			r += _keys(lab, "climb", "", 25)
			var rot: Array = []
			for i in 8:
				rot.append([2] if i % 2 == 0 else [0])
			c.force_rot = rot
			r.append(lab.bp("climb", "play"))
			r.append(lab.bp("climb", "b3"))   # MEDIUM has no 4th board
			r.append(lab.bp("climb", "b0"))
			r.append(lab.bp("climb", "b1"))
			lab.m["mult"] = snappedf(float(c.rnd.mult), 0.0001)
			lab.m["held"] = lab.casino.held_on("climb", 1)
			lab.m["secret"] = c.view().rot.size()   # (only the rows stepped on are shown)
			r.append(lab.bp("climb", "d2"))   # can't change difficulty mid-climb
			r.append(lab.bp("climb", "cash"))
			lab.m["round_presses"] = r
			lab.m["round_chips"] = [_chips(lab), 1000 - 25 + 53]
			return true, 0.3],
		_cam_step("climb"),
		["bust", func(lab) -> bool:
			var c = C.call(lab)
			var c0 := _chips(lab)
			var rot: Array = []
			for i in 8:
				rot.append([0])
			c.force_rot = rot
			lab.m["bust_presses"] = [lab.bp("climb", "play"), lab.bp("climb", "b1"), lab.bp("climb", "b0")]
			lab.m["bust_chips"] = [_chips(lab), c0 - 25]
			return true, 0.2],
		["top", func(lab) -> bool:   # EASY, all 8 rows: the top cashes out for you (x9.48 on 10)
			var c = C.call(lab)
			var c0 := _chips(lab)
			lab.bp("climb", "d0")
			_keys(lab, "climb", "", 10)
			var rot: Array = []
			for i in 8:
				rot.append([3])
			c.force_rot = rot
			var r: Array = [lab.bp("climb", "play")]
			for i in 8:
				r.append(lab.bp("climb", "b%d" % (i % 3)))
			lab.m["top_presses"] = r
			lab.m["top_chips"] = [_chips(lab), c0 - 10 + 94]
			lab.m["top_over"] = c.rnd.is_empty()
			return true, 0.2],
		["away", func(lab) -> bool:
			var c = C.call(lab)
			s["c0"] = _chips(lab)
			lab.bp("climb", "d2")
			_keys(lab, "climb", "", 20)
			c.force_rot = [[0, 1], [0, 1], [0, 1], [0, 1], [0, 1], [0, 1], [0, 1], [0, 1]]
			lab.m["away_presses"] = [lab.bp("climb", "play"), lab.bp("climb", "b2")]   # HARD: one row, x1.90
			_away(lab)
			return true, 0.3],
		["away_paid", func(lab) -> bool:
			lab.m["away_chips"] = [_chips(lab), int(s.c0) - 20 + 38]
			return true, 0.2],
		_away_cam_step(),
		] + _others_steps("climb", "d0") + [
		_report_step(func(m) -> bool:
			return m.round_presses == ["", "", "", "", "", "disabled", "", "", "disabled", ""] and _near(m.mult, 2.1375) and m.held == 25 and m.secret == 2 \
				and m.round_chips[0] == m.round_chips[1] and m.bust_presses == ["", "", ""] and m.bust_chips[0] == m.bust_chips[1] \
				and m.top_presses == ["", "", "", "", "", "", "", "", ""] and m.top_chips[0] == m.top_chips[1] and m.top_over \
				and m.away_chips[0] == m.away_chips[1] and m.others_dummy == "" and m.others_refused == "disabled")]


# ------------------------------------------------------------------ CROSS THE STREET

static func _cross() -> Array:
	var X := func(lab): return _t(lab).cross
	return [_rtp_step("cross"), _start_step("cross"),
		["round", func(lab) -> bool:   # 3 lanes, then CASH OUT (x1.41 on 25)
			var x = X.call(lab)
			var r: Array = _keys(lab, "cross", "", 25)
			x.force = [false, false, false]
			r.append(lab.bp("cross", "play"))
			r.append(lab.bp("cross", "cash"))   # (nothing crossed yet)
			for i in 3:
				r.append(lab.bp("cross", "step"))
			lab.m["mult"] = snappedf(float(x.rnd.mult), 0.0001)
			lab.m["held"] = lab.casino.held_on("cross", 1)
			lab.m["label"] = x.button_label("step")
			r.append(lab.bp("cross", "cash"))
			lab.m["round_presses"] = r
			lab.m["round_chips"] = [_chips(lab), 1000 - 25 + 35]
			return true, 0.3],
		_cam_step("cross"),
		["bust", func(lab) -> bool:
			var x = X.call(lab)
			var c0 := _chips(lab)
			x.force = [false, true]
			lab.m["bust_presses"] = [lab.bp("cross", "play"), lab.bp("cross", "step"), lab.bp("cross", "step")]
			lab.m["bust_chips"] = [_chips(lab), c0 - 25]
			return true, 0.2],
		["made", func(lab) -> bool:   # all 8 lanes: the far curb cashes out for you
			var x = X.call(lab)
			var c0 := _chips(lab)
			_keys(lab, "cross", "", 10)
			x.force = [false, false, false, false, false, false, false, false]
			var r: Array = [lab.bp("cross", "play")]
			for i in 8:
				r.append(lab.bp("cross", "step"))
			lab.m["made_presses"] = r
			lab.m["made_mult"] = snappedf(x.mult_at(8), 0.01)
			lab.m["made_chips"] = [_chips(lab), c0 - 10 + int(floor(10 * floorf(x.mult_at(8) * 100.0 + 0.0001) / 100.0 + 0.0001))]
			return true, 0.2],
		["away", func(lab) -> bool:
			var x = X.call(lab)
			s["c0"] = _chips(lab)
			_keys(lab, "cross", "", 20)
			x.force = [false]
			lab.m["away_presses"] = [lab.bp("cross", "play"), lab.bp("cross", "step")]
			_away(lab)
			return true, 0.3],
		["away_paid", func(lab) -> bool:
			lab.m["away_chips"] = [_chips(lab), int(s.c0) - 20 + 21]   # x1.0555 -> 1.05: 21
			return true, 0.2],
		_away_cam_step(),
		] + _others_steps("cross", "play") + _room_steps() + [
		_report_step(func(m) -> bool:
			return m.room_ok and m.round_presses == ["", "", "", "", "disabled", "", "", "", ""] and _near(m.mult, 1.4112) and m.held == 25 \
				and m.round_chips[0] == m.round_chips[1] \
				and m.bust_presses == ["", "", ""] and m.bust_chips[0] == m.bust_chips[1] and m.made_presses.count("") == 9 \
				and m.made_chips[0] == m.made_chips[1] and m.away_chips[0] == m.away_chips[1] and m.others_dummy == "" and m.others_refused == "disabled")]


## The Rec Room itself (in casino_cross): the casino's zone covers it and the archway, UNSTUCK from it puts you
## at the foot of the casino stairs, and a player flung hard in 8 directions from its middle (32 m/s out, 15 up,
## knocked flat, like the wall audit) stays inside the closed rooms.
static func _room_steps() -> Array:
	var out: Array = [["room_zone", func(lab) -> bool:
		var ins: Array = []
		for v in [Vector3(8.8, 1.0, 20.0), Vector3(7.2, 1.0, 12.2), Vector3(3.2, 1.0, 27.8), Vector3(14.6, 1.0, 13.0)]:
			ins.append(L.inside(L.at(v)))
		lab.m["room_inside"] = ins
		lab.m["room_outside"] = [L.inside(L.at(Vector3(0.0, 1.0, 20.0))), L.inside(L.at(Vector3(8.8, 1.0, 30.0)))]
		lab.mode.respawn(lab.me, L.at(Vector3(12.0, 1.0, 25.5)))
		var u: Vector3 = lab.mode.unstuck_point(lab.me)
		lab.m["room_unstuck"] = snappedf(Vector2(u.x, u.z).distance_to(Vector2(L.at(L.ARRIVE).x, L.at(L.ARRIVE).z)), 0.01)
		lab.m["room_flings"] = []
		return true]]
	for k in 8:
		out.append(["fling%d" % k, func(lab) -> bool:
			var a := TAU * k / 8.0
			lab.mode.respawn(lab.me, L.at(Vector3(8.8, 1.3, 20.0)))
			lab.me.knock(3.0)
			lab.me.linear_velocity = Vector3(sin(a), 0, cos(a)) * 32.0 + Vector3.UP * 15.0
			lab.me.last_v = lab.me.linear_velocity
			return true, 2.6])
		out.append(["landed%d" % k, func(lab) -> bool:
			var pos: Vector3 = lab.me.global_position
			(lab.m.room_flings as Array).append(L.inside(pos) and pos.y > L.C.y - 1.0)
			return true])
	out.append(["room", func(lab) -> bool:
		lab.mode.respawn(lab.me, L.at(Vector3(8.8, 1.0, 18.5)))
		lab.m["room_ok"] = lab.m.room_inside == [true, true, true, true] and lab.m.room_outside == [false, false] \
			and float(lab.m.room_unstuck) < 2.5 and (lab.m.room_flings as Array).count(true) == 8
		return true, 0.3])
	return out


# ------------------------------------------------------------------ BALLOON POP

static func _balloon() -> Array:
	var B := func(lab): return _t(lab).balloon
	return [_rtp_step("balloon"), ["start", func(lab) -> bool:
			_set_chips(lab, 1000)
			lab.mode.respawn(lab.me, B.call(lab).stand_pos(1))
			# a cousin at station 2 plays the same round
			lab._y = lab.game.spawn("player", B.call(lab).stand_pos(2), {"peer": 908, "name": "Cousin", "color": Color.ORANGE})
			lab.casino.wallet(908).chips = 500
			return true, 0.3],
		["bets", func(lab) -> bool:
			var b = B.call(lab)
			var r: Array = _keys(lab, "balloon", "s1.", 50)
			r.append(lab.bp("balloon", "s1.play"))
			r.append(lab.bp("balloon", "s1.play"))   # one bet a round
			r.append(lab.bp("balloon", "s1.cash"))   # not up yet
			lab.casino.btn._rate.clear()
			r.append(lab.casino.btn.use(908, "balloon", "s2.play"))   # the cousin: 25 (the keypad's start)
			r.append(lab.casino.btn.use(908, "balloon", "s1.k5"))     # not his station
			lab.m["bets_presses"] = r
			lab.m["phase_bets"] = b.phase
			lab.m["held"] = [lab.casino.held_on("balloon", 1), lab.casino.held_on("balloon", 908)]
			b.force_pop = 3.0
			b.timer = 0.01
			return true],
		["up", func(lab) -> bool:
			var b = B.call(lab)
			if b.phase != "up":
				return false
			var st: Dictionary = b._state()
			lab.m["no_leak"] = not st.has("pop") and not st.has("pop_at")
			lab.m["state_keys"] = st.keys()
			return true],
		_cam_step("balloon"),
		["cash", func(lab) -> bool:
			var b = B.call(lab)
			if b.mult_at(b.t_up) < 1.5:
				return false
			var m: float = b.mult_at(b.t_up)
			lab.m["cash_at"] = m
			lab.m["cash"] = lab.bp("balloon", "s1.cash")
			lab.m["cash_again"] = lab.bp("balloon", "s1.cash")
			lab.m["round_chips"] = [_chips(lab), 1000 - 50 + int(floor(50 * m + 0.0001))]
			return true],
		["cousin_cash", func(lab) -> bool:
			var b = B.call(lab)
			if b.mult_at(b.t_up) < 2.0:
				return false
			lab.casino.btn._rate.clear()
			lab.m["cousin_cash"] = lab.casino.btn.use(908, "balloon", "s2.cash")
			lab.m["cousin_out"] = float(b.bets[908].out)
			return true],
		["pop", func(lab) -> bool:
			var b = B.call(lab)
			if b.phase != "pop":
				return false
			lab.m["popped_at"] = snappedf(b.mult_at(b.t_up), 0.01)
			lab.m["after_pop_chips"] = _chips(lab)
			return true],
		["bust", func(lab) -> bool:   # in, never cashed: the pop takes the stake
			var b = B.call(lab)
			if b.phase != "idle":
				return false
			s["c0"] = _chips(lab)
			lab.m["bust_play"] = lab.bp("balloon", "s1.play")   # (50 again)
			b.force_pop = 1.2
			b.timer = 0.01
			return true],
		["bust_pop", func(lab) -> bool:
			var b = B.call(lab)
			if b.phase != "pop":
				return false
			lab.m["bust_chips"] = [_chips(lab), int(s.c0) - 50]
			return true],
		["away", func(lab) -> bool:   # walking off while it's up cashes you out at that moment
			var b = B.call(lab)
			if b.phase != "idle":
				return false
			s["c0"] = _chips(lab)
			lab.m["away_play"] = lab.bp("balloon", "s1.play")
			b.force_pop = 50.0
			b.timer = 0.01
			return true],
		["away_go", func(lab) -> bool:
			var b = B.call(lab)
			if b.phase != "up" or b.mult_at(b.t_up) < 1.3:
				return false
			s["m_away"] = b.mult_at(b.t_up)
			_away(lab)
			return true],
		["away_paid", func(lab) -> bool:
			var b = B.call(lab)
			var pay: int = lab.casino.chips_of(1) - (int(s.c0) - 50)
			lab.m["away_pay"] = pay
			lab.m["away_ok"] = absi(pay - int(floor(50 * float(s.m_away)))) <= 1 and float(b.bets[1].out) > 0.0
			lab.m["away_free"] = b.seat_of[1] == 0
			return true, 0.2],
		_away_cam_step(),
		_report_step(func(m) -> bool:
			return m.bets_presses == ["", "", "", "", "disabled", "disabled", "", "taken"] and m.phase_bets == "bets" and m.held == [50, 25] \
				and m.no_leak and not m.state_keys.has("pop_at") and m.cash == "" and m.cash_again == "disabled" and m.round_chips[0] == m.round_chips[1] \
				and m.cousin_cash == "" and m.cousin_out >= 2.0 and m.popped_at >= 3.0 and m.after_pop_chips == m.round_chips[1] \
				and m.bust_play == "" and m.bust_chips[0] == m.bust_chips[1] and m.away_play == "" and m.away_ok and m.away_free)]


# ------------------------------------------------------------------ the shared labs' Rec Room parts

## casino_layout: the Rec Room's walk-up zones at a point.
static func zones(T: Dictionary, pos: Vector3) -> Array:
	var out: Array = []
	for tid in ["hilo", "keno", "climb", "cross"]:
		if T.has(tid) and T[tid].zone_at(pos):
			out.append(tid)
	if T.has("balloon") and T.balloon.zone_at(pos):
		out.append("balloon")
	return out


## casino_buttons: from every Rec Room machine's own camera vantage the crosshair picks its buttons, and a
## dummy holding the machine makes it hands off. Returns {"ok", ...}.
static func buttons_check(lab) -> Dictionary:
	var T: Dictionary = lab.casino.tables
	var BT = lab.casino.btn
	var out := {}
	var ok := true
	var ex: Array = []
	for p in lab.game.players_by_peer.values():
		ex.append(p.get_rid())
	var space: PhysicsDirectSpaceState3D = lab.get_world_3d().direct_space_state
	for pair in [["hilo", "hi"], ["keno", "n20"], ["climb", "b1"], ["cross", "step"], ["balloon", "s1.play"]]:
		var tid: String = pair[0]
		var t = T[tid]
		var body: Vector3 = t.stand_pos(1) if tid == "balloon" else t.stand_pos()
		var vant: Vector3
		if tid == "balloon":
			vant = t.station_xf(1) * t.CAM_FROM
		else:
			vant = t.w(t.cam_from())
		var key := tid + "|" + str(pair[1])
		var at: Vector3 = BT.pos_of(key)
		var got := str(BT.pick(space, vant, at - vant, body, ex).get("key", ""))
		out[tid] = got
		ok = ok and got == key
	# keno: every number and console button from its camera (2026-12-03: the cabinet's collider hid the top
	# two rows, and this check only aimed at n20)
	var kt = T.keno
	var kv: Vector3 = kt.w(kt.cam_from())
	var missed: Array = []
	for bid in Array(range(1, kt.N + 1)).map(func(x): return "n%d" % x) + ["play", "quick", "clear"]:
		var key := "keno|" + str(bid)
		var at: Vector3 = BT.pos_of(key)
		if str(BT.pick(space, kv, at - kv, kt.stand_pos(), ex).get("key", "")) != key:
			missed.append(bid)
	out["keno_missed"] = missed
	ok = ok and missed.is_empty()
	out["ok"] = ok
	return out


## casino_pay: one winning round at each Rec Room machine, played with buttons; checked like the others
## (lab._pay_got: the server's chips, then the HUD and the wallet copy a moment later). Returns true when done.
static func pay_tick(lab) -> bool:
	var T: Dictionary = lab.casino.tables
	if not s.has("pay"):
		s["pay"] = {"st": "hilo", "t": 0.0}
	var p: Dictionary = s.pay
	p.t = float(p.t) + 1.0 / 60.0
	var tt := float(p.t)
	var go := func(st: String) -> void:
		p.st = st
		p.t = 0.0
	match str(p.st):
		"hilo":
			if tt < 0.02:
				if lab.casino.seats.has(1):
					lab.casino.stand(lab.me)   # (off the pachinko stool)
				_set_chips(lab, 1000)
				lab.mode.respawn(lab.me, T.hilo.stand_pos())
			elif tt > 0.3:
				_keys(lab, "hilo", "", 25)
				T.hilo.force = [4, 9]
				lab.bp("hilo", "play")
				lab.bp("hilo", "hi")
				lab.bp("hilo", "cash")
				lab._pay_got("hilo", 1000 - 25 + 35)
				go.call("keno")
		"keno":
			if tt < 0.02:
				_set_chips(lab, 1000)
				lab.mode.respawn(lab.me, T.keno.stand_pos())
			elif tt > 0.3 and tt < 0.32:
				lab.bp("keno", "clear")
				for x in [5, 6]:
					lab.bp("keno", "n%d" % x)
				_keys(lab, "keno", "", 25)
				T.keno.force = [5, 6, 1, 2, 3, 4, 7, 8, 9, 10]
				lab.bp("keno", "play")
			elif tt > 0.5 and T.keno.rnd.is_empty():
				lab._pay_got("keno", 1000 - 25 + 212)   # 2 of 2: x8.5
				go.call("climb")
		"climb":
			if tt < 0.02:
				_set_chips(lab, 1000)
				lab.mode.respawn(lab.me, T.climb.stand_pos())
			elif tt > 0.3:
				lab.bp("climb", "d0")
				_keys(lab, "climb", "", 25)
				T.climb.force_rot = [[3], [3], [3], [3], [3], [3], [3], [3]]
				lab.bp("climb", "play")
				lab.bp("climb", "b0")
				lab.bp("climb", "cash")
				lab._pay_got("climb", 1000 - 25 + 31)   # x1.2666 -> 1.26
				go.call("cross")
		"cross":
			if tt < 0.02:
				_set_chips(lab, 1000)
				lab.mode.respawn(lab.me, T.cross.stand_pos())
			elif tt > 0.3:
				_keys(lab, "cross", "", 50)
				T.cross.force = [false, false]
				lab.bp("cross", "play")
				lab.bp("cross", "step")
				lab.bp("cross", "step")
				lab.bp("cross", "cash")
				lab._pay_got("cross", 1000 - 50 + 59)   # x1.1994 -> 1.19
				go.call("balloon")
		"balloon":
			var b = T.balloon
			if tt < 0.02:
				_set_chips(lab, 1000)
				lab.mode.respawn(lab.me, b.stand_pos(0))
			elif tt > 0.3 and tt < 0.32:
				_keys(lab, "balloon", "s0.", 40)
				lab.bp("balloon", "s0.play")
				b.force_pop = 5.0
				b.timer = 0.01
			elif tt > 0.5 and b.phase == "up" and b.mult_at(b.t_up) >= 2.0 and not p.has("bm"):
				p["bm"] = b.mult_at(b.t_up)
				lab.bp("balloon", "s0.cash")
				lab._pay_got("balloon", 1000 - 40 + int(floor(40 * float(p.bm) + 0.0001)))
				go.call("done")
			elif tt > 20.0:
				go.call("done")
		"done":
			return true
	return false


## casino_show screenshots: --wing=TID:cards|... sets up a mid-round view. Called once at 0.5 s.
static func show(lab, arg: String) -> void:
	var T: Dictionary = lab.casino.tables
	var parts := arg.split(":")
	match parts[0]:
		"hilo":
			T.hilo.force = [4, 33]
		"climb":
			T.climb.force_rot = [[2], [0], [1], [2], [0], [1], [2], [0]]
		"cross":
			T.cross.force = [false, false, false, false]
		"keno":
			T.keno.force = [3, 9, 12, 21, 30, 33, 2, 38, 40, 15]
		"balloon":
			T.balloon.force_pop = 30.0
