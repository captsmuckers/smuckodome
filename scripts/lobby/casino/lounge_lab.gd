extends RefCounted
## Headless labs for the 2026-12-04 casino pass (run from casino_lab.gd like pass_lab.gd):
##   casino_lounge  every seat in the casino can be sat in: aim-click (the server path) sits you in the sit pose
##                  (everyone's copy), {jump} stands you up in front of it, clear of anything solid; a taken seat
##                  refuses, you can move from seat to seat; from a bar stool you order, Earl's mug stops by you, you
##                  pick it up and sip without getting up; a slap knocks you off (lounge seats aren't guarded); a cigar
##                  puffs in a chair; the jukebox moves the music on (once per 6 s, anyone's click)
##   casino_bar     the redesigned EARL'S: a short L counter, every drink on the rail orders from its spot and is
##                  served, the bell, the mug reaches a stool on the west side and one on the north return, every
##                  stool is "at the counter", Earl stands in the aisle behind the counter (in nothing solid)
##   casino_sign    THE BACK ROOM's sign: both lines fit on the board, no chaser bulb sits on the text, and nothing
##                  (solid or drawn) stands between the sign and the main floor, the foot of the stairs or the stairs
##                  (the owner's angle); the doorway is a clear 2 m lane
##   casino_selftag your own floating labels (a CHAMPION title, the name tag) are off your own screen anywhere in the
##                  casino (the orbit camera too, not only machine cameras), everyone else's aren't, your body is
##                  drawn, and up in the yard it all comes back
## Same step-list runner as pass_lab.gd: [name, Callable(lab) -> bool (true = done), wait seconds after].

const L = preload("res://scripts/lobby/casino/layout.gd")
const Lounge = preload("res://scripts/lobby/casino/lounge.gd")
const Bar = preload("res://scripts/lobby/casino/bar.gd")
const BackRoom = preload("res://scripts/lobby/casino/back_room.gd")
const Build = preload("res://scripts/build.gd")
const LABS := ["casino_lounge", "casino_bar", "casino_sign", "casino_selftag"]
const DUMMY := 951

static var s := {}


static func handles(lab_id: String) -> bool:
	return LABS.has(lab_id)


static func run(lab) -> void:
	if s.is_empty():
		s = {"i": 0, "wait": 0.0, "steps": _plan(Net.lab), "t0": 0.0, "k": 0, "ph": 0, "tt": 0.0}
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
		s.k = 0
		s.ph = 0
		s.tt = lab.t
	elif lab.t - float(s.t0) > 60.0:
		lab.m["stuck"] = st[0]
		lab._report(false)


static func _plan(lab_id: String) -> Array:
	match lab_id:
		"casino_lounge":
			return [["setup", _setup, 0.2], ["every_seat", _every_seat], ["stand_clear", _stand_clear], ["taken", _taken],
				["move_over", _move_over], ["own_seat", _own_seat], ["stool_drink", _stool_drink], ["slapped_off", _slapped_off], ["cigar", _cigar],
				["jukebox", _jukebox], ["report", _lounge_report]]
		"casino_bar":
			return [["setup", _setup, 0.2], ["shape", _bar_shape], ["every_drink", _every_drink], ["bell", _bell],
				["mug_west", _mug_at.bind(0)], ["mug_return", _mug_at.bind(6)], ["report", _bar_report]]
		"casino_sign":
			return [["sign", _sign, 0.2]]
		"casino_selftag":
			return [["setup", _setup, 0.2], ["selftag", _selftag]]
	return []


static func _lo(lab):
	return lab.casino.tables.lounge


static func _since(lab) -> float:
	return lab.t - float(s.tt)


static func _next_ph(lab) -> void:
	s.ph = int(s.ph) + 1
	s.tt = lab.t


static func _fail(lab, what: String, v) -> void:
	var f: Dictionary = lab.m.get("fail", {})
	f[what] = v
	lab.m["fail"] = f


static func _setup(lab) -> bool:
	var w: Dictionary = lab.casino.wallet(1)
	w.chips = 5000
	lab.mode.respawn(lab.me, L.at(Vector3(4.0, 1.0, 2.0)))
	if lab.game.players_by_peer.get(DUMMY) == null:
		lab.game.spawn("player", L.at(Vector3(6.0, 1.0, 2.0)), {"peer": DUMMY, "name": "Cousin", "color": Color.ORANGE})
	return true


static func _seated_in(lab, pid: int) -> Array:
	var p = lab.game.players_by_peer.get(pid)
	return lab.casino.seat_of(p)


# ------------------------------------------------------------------ casino_lounge

## Sit in every seat (the click's server path: enter the seat's place), check the pose, stand up with {jump}.
static func _every_seat(lab) -> bool:
	var Lo = _lo(lab)
	var i := int(s.k)
	if i >= Lo.seat_count():
		return true
	match int(s.ph):
		0:
			lab.mode.respawn(lab.me, Lo.stand_spot(i))
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.casino.btn._rate.clear()
				var err: String = lab.casino.btn.enter(1, "lounge", "c%d" % i, true)
				if err != "":
					_fail(lab, "enter%d" % i, err)
				_next_ph(lab)
		2:
			if _since(lab) > 0.5:
				var at: Array = lab.casino.seat_of(lab.me)
				var xf: Transform3D = Lo.seat_xf(i)
				var ok: bool = at == ["lounge", i] and lab.me.global_position.distance_to(xf.origin) < 0.05 \
					and int(Lo.sitters.get(1, -1)) == i and str(lab.me.get_meta("anim_override", "")) == "sit" \
					and not lab.casino.fair.is_guarded(1) and (lab.me.facing as Vector3).dot(Lo.facing_of(i)) > 0.95
				if not ok:
					_fail(lab, "sit%d" % i, [at, snappedf(lab.me.global_position.distance_to(xf.origin), 0.01), Lo.sitters.get(1, -1),
						lab.me.get_meta("anim_override", ""), lab.casino.fair.is_guarded(1)])
				lab.press(1)   # {jump}
				_next_ph(lab)
		3:
			if _since(lab) > 0.5:
				var sp: Vector3 = Lo.stand_spot(i)
				var flat: float = (lab.me.global_position * Vector3(1, 0, 1)).distance_to(sp * Vector3(1, 0, 1))
				var ok: bool = lab.casino.seat_of(lab.me).is_empty() and not lab.me.has_meta("anim_override") and flat < 0.6 and not lab.me.freeze
				if not ok:
					_fail(lab, "stand%d" % i, [lab.casino.seat_of(lab.me), lab.me.get_meta("anim_override", ""), snappedf(flat, 0.01)])
				lab.m["seats_done"] = i + 1
				s.k = i + 1
				s.ph = 0
	return false


## Where every seat stands you up is free floor: no wall, table, chair or counter in your body there.
static func _stand_clear(lab) -> bool:
	var Lo = _lo(lab)
	var space: PhysicsDirectSpaceState3D = lab.get_world_3d().direct_space_state
	var q := PhysicsShapeQueryParameters3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.36
	cap.height = 1.6
	q.shape = cap
	q.collision_mask = 1
	var bad: Array = []
	for i in Lo.seat_count():
		q.transform = Transform3D(Basis(), Lo.stand_spot(i) + Vector3(0, 0.05, 0))
		var hits: Array = space.intersect_shape(q, 4).filter(func(h): return not (h.collider as Object).has_meta("is_player"))
		if not hits.is_empty():
			bad.append([i, str((hits[0].collider as Node).name)])
	lab.m["stand_blocked"] = bad
	return true


## A seat someone's in refuses anyone else (strict: no sliding into a neighbour's).
static func _taken(lab) -> bool:
	var Lo = _lo(lab)
	var d = lab.game.players_by_peer.get(DUMMY)
	match int(s.ph):
		0:
			lab.mode.respawn(d, Lo.stand_spot(0))
			lab.mode.respawn(lab.me, Lo.stand_spot(0) + Vector3(0, 0, 0.6))
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.m["dummy_sits"] = Lo.sit_down(d, 0)
				lab.casino.btn._rate.clear()
				lab.m["taken"] = lab.casino.btn.enter(1, "lounge", "c0", true)
				_next_ph(lab)
		2:
			if _since(lab) > 0.3:
				lab.m["taken_seat"] = lab.casino.seat_of(lab.me)
				lab.casino.stand(d)
				return true
	return false


## From one seat to the next without getting up first.
static func _move_over(lab) -> bool:
	var Lo = _lo(lab)
	match int(s.ph):
		0:
			lab.mode.respawn(lab.me, Lo.stand_spot(1))
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.m["sit1"] = Lo.sit_down(lab.me, 1)
				_next_ph(lab)
		2:
			if _since(lab) > 0.3:
				lab.casino.btn._rate.clear()
				lab.casino.btn.enter(1, "lounge", "c2", true)
				_next_ph(lab)
		3:
			if _since(lab) > 0.4:
				lab.m["moved_to"] = lab.casino.seat_of(lab.me)
				return true
	return false


## Seated on a stool, the crosshair over that stool shows nothing (no "[LMB] Sit" for the seat you're in); over the
## next stool it still says Sit (move over); over the rail nothing is shown (the owner dropped the "[LMB] Order" hint,
## 2026-12-05) but the rail is still the hovered place, so a click orders.
static func _own_seat(lab) -> bool:
	var Lo = _lo(lab)
	var BT = lab.casino.btn
	var top := func(i: int) -> Vector3: return L.at(Lo.seats()[i].at) + Vector3.UP * float(Lo.seats()[i].h)
	match int(s.ph):
		0:
			if not lab.casino.seat_of(lab.me).is_empty():
				lab.casino.stand(lab.me)
			lab.mode.respawn(lab.me, Lo.stand_spot(1))
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.m["own_sit"] = Lo.sit_down(lab.me, 1)
				_next_ph(lab)
		2, 3, 4:
			var to: Vector3 = [top.call(1), top.call(0), lab.casino.bar.rail_c(lab.casino.bar.rail_of(0))][int(s.ph) - 2]
			lab._aim(to)
			if _since(lab) > 0.6:
				lab.m[["own_hover", "next_hover", "rail_label"][int(s.ph) - 2]] = BT.play_shown if int(s.ph) == 4 else BT.hover
				if int(s.ph) == 4:
					lab.m["rail_hover"] = BT.hover
				_next_ph(lab)
		5:
			lab.casino.stand(lab.me)
			return true
	return false


## From a bar stool: order on the rail, Earl's mug stops by you, pick it up, three sips, still seated.
static func _stool_drink(lab) -> bool:
	var bar = lab.casino.bar
	match int(s.ph):
		0:
			if lab.casino.seat_of(lab.me) != ["lounge", 2]:
				lab.casino.stand(lab.me)
				_lo(lab).sit_down(lab.me, 2)
			bar.cut.erase(1)
			bar.buzz[1] = 0.0
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.m["stool_order"] = lab.bp("bar", "d0")
				_next_ph(lab)
		2:
			if _since(lab) > 3.5:
				var best = null
				for id in bar.mugs:
					var e = lab.casino.alive(id)
					if e != null and int(bar.mugs[id].by) == 1:
						best = e
				lab.m["stool_mug_d"] = snappedf(best.global_position.distance_to(lab.me.global_position), 0.01) if best != null else -1.0
				if best != null:
					lab.me._grab(best)
					s["mug"] = best
				_next_ph(lab)
		3, 4, 5:
			if _since(lab) > 0.25:
				lab.press(8)   # a sip
				_next_ph(lab)
		6:
			if _since(lab) > 0.4:
				lab.m["stool_buzz"] = snappedf(bar.buzz_of(1), 0.1)
				lab.m["stool_still_seated"] = lab.casino.seat_of(lab.me) == ["lounge", 2]
				var mg = s.get("mug")
				lab.m["stool_sips_left"] = int(bar.mugs[mg.eid].sips) if mg != null and is_instance_valid(mg) and bar.mugs.has(mg.eid) else -1
				if lab.me.grab_target != null:
					lab.me._release()
				return true
	return false


## A slap knocks you off your stool (lounge seats aren't guarded: the bar is the hijinks corner).
static func _slapped_off(lab) -> bool:
	var d = lab.game.players_by_peer.get(DUMMY)
	match int(s.ph):
		0:
			lab.m["guarded_on_stool"] = lab.casino.fair.is_guarded(1)
			lab.mode.respawn(d, lab.me.global_position + Vector3(-0.9, 0, 0))
			_next_ph(lab)
		1:
			if _since(lab) > 0.2:
				lab.casino.on_slap(d, lab.me)
				_next_ph(lab)
		2:
			if _since(lab) > 0.2:
				lab.m["slapped_off"] = lab.casino.seat_of(lab.me).is_empty() and lab.me.knocked > 0.0
				return true
	return false


## A cigar in a club chair: bought at the humidor, then {use} in the chair puffs it.
static func _cigar(lab) -> bool:
	var Lo = _lo(lab)
	var cg = lab.casino.tables.cigar
	match int(s.ph):
		0:
			if _since(lab) > 1.5:   # (up off the floor after the slap)
				lab.mode.respawn(lab.me, cg.spot() + Vector3(0, 1.0, 0))
				_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.m["cigar_buy"] = lab.bp("cigar", "buy")
				lab.casino.btn.drop(1)
				lab.mode.respawn(lab.me, Lo.stand_spot(12))
				_next_ph(lab)
		2:
			if _since(lab) > 0.3:
				lab.m["chair_sit"] = Lo.sit_down(lab.me, 12)
				s["puffs0"] = int(cg.st.puffs)
				_next_ph(lab)
		3:
			if _since(lab) > 2.2:
				lab.press(8)
				_next_ph(lab)
		4:
			if _since(lab) > 0.3:
				lab.m["chair_puffed"] = int(cg.st.puffs) > int(s.puffs0) and lab.casino.seat_of(lab.me) == ["lounge", 12]
				cg.put_out(1)
				lab.casino.stand(lab.me)
				return true
	return false


## The jukebox: a click moves the music on, once per JUKE_GAP whoever clicks.
static func _jukebox(lab) -> bool:
	var Lo = _lo(lab)
	match int(s.ph):
		0:
			lab.mode.respawn(lab.me, L.at(Lounge.JUKE + Vector3(-1.2, 1.0, 0)))
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.casino.btn._rate.clear()
				lab.casino.btn.enter(1, "lounge", "j0", true)   # (the click on its PLAY zone)
				_next_ph(lab)
		2:
			if _since(lab) > 0.3:
				lab.m["juke_songs"] = [int(Lo.st.songs), int(Lo.songs_heard)]
				lab.m["juke_again"] = lab.bp("lounge", "j0.next")   # (too soon: nothing)
				_next_ph(lab)
		3:
			if _since(lab) > 0.3:
				lab.m["juke_soon"] = int(Lo.st.songs)
				lab.m["juke_in"] = lab.casino.btn.in_of(1).is_empty()
				return true
	return false


static func _lounge_report(lab) -> bool:
	var m: Dictionary = lab.m
	var ok: bool = not m.has("fail") and int(m.get("seats_done", 0)) == _lo(lab).seat_count() and _lo(lab).seat_count() >= 19 \
		and (m.stand_blocked as Array).is_empty() \
		and str(m.dummy_sits) == "" and str(m.taken) == "taken" and (m.taken_seat as Array).is_empty() \
		and str(m.sit1) == "" and m.moved_to == ["lounge", 2] \
		and str(m.own_sit) == "" and not str(m.own_hover).begins_with("@lounge|c1") and str(m.next_hover) == "@lounge|c0" \
		and str(m.rail_label) == "" and str(m.get("rail_hover", "")).begins_with("@bar") \
		and str(m.stool_order) == "" and float(m.stool_mug_d) >= 0.0 and float(m.stool_mug_d) < 1.6 \
		and float(m.stool_buzz) > 10.0 and m.stool_still_seated and int(m.stool_sips_left) == 0 \
		and not m.guarded_on_stool and m.slapped_off \
		and str(m.cigar_buy) == "" and str(m.chair_sit) == "" and m.chair_puffed \
		and m.juke_songs == [1, 1] and int(m.juke_soon) == 1 and m.juke_in
	lab._report(ok)
	return true


# ------------------------------------------------------------------ casino_bar

static func _bar_shape(lab) -> bool:
	var bar = lab.casino.bar
	lab.m["counter_len"] = snappedf(L.BAR_Z1 - L.BAR_Z0, 0.01)
	lab.m["return_len"] = snappedf(L.RET_X1 - L.BAR_X, 0.01)
	# the rail: every item on the counter's face, none on top of another
	var zs: Array = []
	for k in Bar.RAIL.size():
		zs.append(Bar.rail_z(k))
	var on := true
	for z in zs:
		on = on and float(z) > L.BAR_Z0 + 0.2 and float(z) < L.BAR_Z1 - 0.2
	lab.m["rail_on_counter"] = on and Bar.RAIL_GAP >= 0.42
	# the humidor past the rail's end, still on the counter
	var hz: float = lab.casino.tables.cigar.STAND_Z
	lab.m["humidor"] = hz - 0.6 > float(zs[zs.size() - 1]) + 0.2 and hz + 0.6 < L.BAR_Z1 + 0.3
	# every bar stool is at the counter (the bell's round, shouting at Earl)
	var Lo = _lo(lab)
	var stools := 0
	var at_bar := 0
	for i in Lo.seat_count():
		if str(Lo.seats()[i].kind) == "stool":
			stools += 1
			if Bar.at_counter(Lo.seat_xf(i).origin):
				at_bar += 1
	lab.m["stools"] = [stools, at_bar]
	# Earl: in the aisle behind the counter, in front of the back bar, in nothing solid
	var earl := L.at(Vector3(L.EARL_X, 0, Bar.EARL_Z))
	var aisle: bool = L.EARL_X > L.BAR_X + L.BAR_D * 0.5 + 0.3 and L.EARL_X < L.SHELF_X - 0.35 - 0.3 and Bar.EARL_Z > L.BACK_Z0 and Bar.EARL_Z < L.BACK_Z1
	var q := PhysicsShapeQueryParameters3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.3
	cap.height = 1.5
	q.shape = cap
	q.collision_mask = 1
	q.transform = Transform3D(Basis(), earl + Vector3(0, 0.85, 0))
	var hits: Array = lab.get_world_3d().direct_space_state.intersect_shape(q, 4)
	lab.m["earl"] = [aisle, hits.size()]
	bar.buzz[1] = 0.0
	return true


## Every drink on the rail orders from in front of its button, and Earl serves it.
static func _every_drink(lab) -> bool:
	var bar = lab.casino.bar
	var i := int(s.k)
	if i >= bar.DRINKS.size():
		return true
	match int(s.ph):
		0:
			lab.mode.respawn(lab.me, Bar.drink_spot(i) + Vector3(0, 1.0, 0))
			bar.cut.erase(1)
			bar.buzz[1] = 0.0
			s["served0"] = int(bar.st.served)
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				var r: String = lab.bp("bar", "d%d" % i)
				if r != "":
					_fail(lab, "order%d" % i, r)
				_next_ph(lab)
		2:
			if _since(lab) > 1.3:
				if int(bar.st.served) <= int(s.served0):
					_fail(lab, "served%d" % i, int(bar.st.served))
				lab.casino.btn.drop(1)
				lab.m["drinks_done"] = i + 1
				s.k = i + 1
				s.ph = 0
	return false


static func _bell(lab) -> bool:
	var bar = lab.casino.bar
	match int(s.ph):
		0:
			lab.mode.respawn(lab.me, Bar.bell_spot() + Vector3(0, 1.0, 0))
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.m["bell"] = lab.bp("bar", "bell")
				lab.casino.btn.drop(1)
				return true
	return false


## Sitting on stool `i`, order a SUDS: the mug ends up within reach.
static func _mug_at(lab, i: int) -> bool:
	var bar = lab.casino.bar
	var Lo = _lo(lab)
	match int(s.ph):
		0:
			for id in bar.mugs.keys():
				bar._drop_mug(id)
			lab.casino.stand(lab.me)
			lab.mode.respawn(lab.me, Lo.stand_spot(i))
			_next_ph(lab)
		1:
			if _since(lab) > 0.3:
				lab.m["sat%d" % i] = Lo.sit_down(lab.me, i)
				lab.m["order%d" % i] = lab.bp("bar", "k0.r0" if str(Lo.seats()[i].kind) == "stool" and Lo.seats()[i].yaw == 180.0 else "d0")
				_next_ph(lab)
		2:
			if _since(lab) > 4.0:
				var best := -1.0
				for id in bar.mugs:
					var e = lab.casino.alive(id)
					if e != null and int(bar.mugs[id].by) == 1:
						best = e.global_position.distance_to(lab.me.global_position)
				lab.m["mug_d%d" % i] = snappedf(best, 0.01)
				lab.casino.btn.drop(1)
				lab.casino.stand(lab.me)
				return true
	return false


static func _bar_report(lab) -> bool:
	var m: Dictionary = lab.m
	var ok: bool = not m.has("fail") and float(m.counter_len) <= 9.0 and float(m.return_len) <= 3.5 and m.rail_on_counter and m.humidor \
		and int(m.drinks_done) == lab.casino.bar.DRINKS.size() and str(m.bell) == "" \
		and int(m.stools[0]) >= 6 and m.stools[0] == m.stools[1] and m.earl == [true, 0] \
		and str(m.sat0) == "" and str(m.order0) == "" and float(m.mug_d0) >= 0.0 and float(m.mug_d0) < 1.6 \
		and str(m.sat6) == "" and str(m.order6) == "" and float(m.mug_d6) >= 0.0 and float(m.mug_d6) < 1.6
	lab._report(ok)
	return true


# ------------------------------------------------------------------ casino_sign

static func _sign(lab) -> bool:
	var cas: Node = lab.casino
	var sign := cas.find_child("BackRoomSign", true, false) as Label3D
	var sub := cas.find_child("BackRoomArrow", true, false) as Label3D
	var m: Dictionary = lab.m
	if sign == null or sub == null:
		m["no_sign"] = true
		lab._report(false)
		return true
	# both lines fit on the board (with a margin for the frame and the bulbs)
	var board_lo := Vector2(sign.global_position.x - BackRoom.SIGN_W * 0.5, L.C.y + BackRoom.SIGN_Y - BackRoom.SIGN_H * 0.5)
	var rects: Array = []
	var fit := true
	for l in [sign, sub]:
		var sz := Build.text_size(l.text, l.font_size, l.pixel_size)
		var r := Rect2(Vector2(l.global_position.x - sz.x * 0.5, l.global_position.y - sz.y * 0.5), sz)
		rects.append(r)
		fit = fit and r.position.x > board_lo.x + 0.15 and r.end.x < board_lo.x + BackRoom.SIGN_W - 0.15 \
			and r.position.y > board_lo.y + 0.05 and r.end.y < board_lo.y + BackRoom.SIGN_H - 0.05
	m["fits"] = fit
	m["title_w"] = snappedf((rects[0] as Rect2).size.x, 0.01)
	# no bulb on the text (each bulb 8 cm; the label's box is its whole line, so this is strict)
	var on_text := 0
	var bulbs: Array = BackRoom.sign_bulbs()
	for b in bulbs:
		var w: Vector3 = L.at(b)
		for r in rects:
			if (r as Rect2).grow(0.04).has_point(Vector2(w.x, w.y)):
				on_text += 1
	m["bulbs"] = [bulbs.size(), on_text]
	# nothing between the sign and where people look at it from: solid things (rays) and drawn ones (mesh boxes)
	var eyes := {"floor": Vector3(-4.8, 1.7, 3.0), "roulette": Vector3(0.0, 1.7, 2.6), "stairs_foot": Vector3(0.0, 1.7, 4.4),
		"stairs": Vector3(-1.0, 2.6, 6.0), "landing": Vector3(0.6, 3.6, 11.2), "blackjack": Vector3(-8.5, 1.7, 9.5)}
	var targets: Array = []
	var cx := sign.global_position.x
	for dx in [-1.0, 0.0, 1.0]:
		for dy in [-0.3, 0.0, 0.3]:
			targets.append(Vector3(cx + dx * (BackRoom.SIGN_W * 0.5 - 0.15), L.C.y + BackRoom.SIGN_Y + dy, L.C.z + L.HALF.y - 0.17))   # (on the neon, just in front of the board)
	var space: PhysicsDirectSpaceState3D = lab.get_world_3d().direct_space_state
	var meshes: Array = []
	for mi in lab.game.find_children("*", "MeshInstance3D", true, false):
		var g := mi as MeshInstance3D
		if not g.is_visible_in_tree() or g.mesh == null or _sign_part(g):
			continue
		if _is_player_part(g):
			continue
		meshes.append([g, g.global_transform * g.get_aabb()])
	# (what you'd see: every drawn mesh, tested in its own frame (a slanted ramp or hand rail is its own box, not
	# the world box round it). Invisible colliders don't count: the stairs' side blocks are taller than the rail.)
	var blocked := {}
	for ek in eyes:
		var from := L.at(eyes[ek])
		for t in targets:
			for e in meshes:
				var ab: AABB = e[1]
				if not ab.intersects_segment(from, t):
					continue
				var g: MeshInstance3D = e[0]
				var inv := g.global_transform.affine_inverse()
				if g.get_aabb().intersects_segment(inv * from, inv * t):
					blocked[ek] = "mesh:" + str(g.get_parent().name) + "/" + str(g.name) + " at " + str(g.global_position - L.C)
					break
			if blocked.has(ek):
				break
	m["blocked"] = blocked
	# the doorway: a clear 2 m lane, knee to head height, from the floor into the Back Room
	var lane := []
	var pq := PhysicsPointQueryParameters3D.new()
	pq.collision_mask = 1
	var dx0 := (L.BDOOR_X0 + L.BDOOR_X1) * 0.5
	for i in 31:
		var z := 9.0 + i * 0.2
		for j in 9:
			for hy in [0.35, 0.9, 1.6]:
				pq.position = L.at(Vector3(dx0 - 1.0 + j * 0.25, hy, z))
				var hits: Array = space.intersect_point(pq, 2).filter(func(h): return not (h.collider as Object).has_meta("is_player"))
				if not hits.is_empty() and lane.size() < 5:
					lane.append([snappedf(z, 0.1), str((hits[0].collider as Node).name)])
	m["door_lane"] = lane
	lab._report(fit and int(m.bulbs[0]) >= 20 and int(m.bulbs[1]) == 0 and blocked.is_empty() and lane.is_empty())
	return true


## The sign's own parts (its board, frame and bulbs sit at the sign: they are the sign).
static func _sign_part(g: MeshInstance3D) -> bool:
	var p := g.global_position - L.C
	return absf(p.z - L.HALF.y) < 0.3 and p.y > 3.2 and p.y < 4.7 and absf(p.x - (L.BDOOR_X0 + L.BDOOR_X1) * 0.5) < BackRoom.SIGN_W * 0.5 + 0.2 \
		or g.name.begins_with("BackChaser")


static func _is_player_part(n: Node) -> bool:
	var p := n.get_parent()
	while p != null:
		if p.has_meta("is_player"):
			return true
		p = p.get_parent()
	return false


# ------------------------------------------------------------------ casino_selftag

static func _selftag(lab) -> bool:
	var cas = lab.casino
	var d = lab.game.players_by_peer.get(DUMMY)
	match int(s.ph):
		0:
			lab.mode.respawn(lab.me, L.at(Vector3(-1.0, 1.0, 3.0)))   # (by the foot of the stairs, under the signs)
			if lab.me.find_child("LabTitle", true, false) == null:
				var t: Label3D = Build.label(lab.me, "CHAMPION", Vector3(0, 2.2, 0), 48, Color(1, 0.85, 0.3))
				t.name = "LabTitle"
			if d.find_child("LabTitle", true, false) == null:
				var t2: Label3D = Build.label(d, "LOSER", Vector3(0, 2.2, 0), 48, Color(0.7, 0.7, 1))
				t2.name = "LabTitle"
			_next_ph(lab)
		1:
			if _since(lab) > 1.0:
				var mine: Array = lab.me.find_children("*", "Label3D", true, false)
				var theirs: Array = d.find_children("*", "Label3D", true, false)
				var body: Array = lab.me.find_children("*", "VisualInstance3D", true, false).filter(func(v): return not v is Label3D)
				var cam: Camera3D = lab.game.rig.cam
				lab.m["in_mine"] = [mine.size(), mine.filter(func(l): return (l as Label3D).layers == cas.SELF_LAYER).size()]
				lab.m["in_theirs"] = theirs.filter(func(l): return (l as Label3D).layers == cas.SELF_LAYER).size()
				lab.m["in_body"] = body.filter(func(v): return (v as VisualInstance3D).layers == cas.SELF_LAYER).size()
				lab.m["in_cam_hides"] = (cam.cull_mask & cas.SELF_LAYER) == 0 and (lab.game.rig.close_cam.cull_mask & cas.SELF_LAYER) == 0
				lab.m["in_cam_shows_labels"] = (cam.cull_mask & 1) != 0
				lab.mode.respawn(lab.me, Vector3(0, 1.0, 0))   # (up in the yard)
				_next_ph(lab)
		2:
			if _since(lab) > 1.0:
				var mine: Array = lab.me.find_children("*", "Label3D", true, false)
				var cam: Camera3D = lab.game.rig.cam
				lab.m["out_inside"] = L.inside(lab.me.global_position)
				lab.m["out_mine"] = mine.filter(func(l): return (l as Label3D).layers == cas.SELF_LAYER).size()
				lab.m["out_cam"] = (cam.cull_mask & cas.SELF_LAYER) != 0
				var m: Dictionary = lab.m
				lab._report(int(m.in_mine[0]) >= 1 and m.in_mine[0] == m.in_mine[1] and int(m.in_theirs) == 0 and int(m.in_body) == 0
					and m.in_cam_hides and m.in_cam_shows_labels and not m.out_inside and int(m.out_mine) == 0 and m.out_cam)
				return true
	return false
