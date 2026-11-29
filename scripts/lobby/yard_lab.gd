extends "res://scripts/lobby/part.gd"
## Headless tests for the lobby toys (./lab.sh yard_*; they run in the lobby mode):
##   yard_kart     hop in a kart, drive, flip it (it comes home), leave it out (it comes home)
##   yard_balloon  1 then 3 balloons lift you, never above the ceiling; a 4th is refused; let go = gentle fall; slap pops
##   yard_rpg      a foam rocket knocks a dummy back; the launcher has a cooldown
##   yard_paint    the paint marker fires, splats and nudges a dummy; refills at the rack; OUT OF PAINT
##   yard_hoop     a ball through the hoop counts (SWISH + streak); a real throw from the free-throw line
##   yard_bowl     a rolled ball knocks pins down, the frame is scored, pins reset (also after a hand knock)
##   yard_cornhole a bag dropped in the hole scores 3; real throws from the line land on the board / in the hole
##   yard_cans     real throws knock cans off the plank; all down = the moment, then they stand back up
##   yard_cleanup  toys everywhere, then a match loads: no toy, ball, pin or garage vehicle survives

var t := 0.0
var _prev := -1.0
var me = null
var dummy = null
var m := {}
var _x = null          # scenario scratch
var _y = null
var _ok := false


func tick(dt: float) -> void:
	if not Net.lab.begins_with("yard_"):
		return
	me = game.players_by_peer.get(1)
	if me == null:
		return
	_prev = t
	t += dt
	if t > 40.0 and Net.lab != "yard_show":
		m["timeout"] = true
		_report(false)
		return
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	match Net.lab:
		"yard_kart": _kart()
		"yard_balloon": _balloon()
		"yard_rpg": _rpg()
		"yard_paint": _paint()
		"yard_hoop": _hoop()
		"yard_bowl": _bowl()
		"yard_cornhole": _cornhole()
		"yard_cans": _cans()
		"yard_cleanup": _cleanup()
		"yard_show": _show()


func at(sec: float) -> bool:
	return _prev < sec and t >= sec


func _report(ok: bool) -> void:
	m["ok"] = ok
	for k in m.keys():
		if m[k] is float:
			m[k] = snappedf(m[k], 0.01)
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	Net.lab = "done"
	game.get_tree().quit()


func _dummy(pos: Vector3) -> void:
	dummy = game.spawn("player", pos, {"peer": 902, "name": "Dummy", "color": Color.GRAY})


func _hold(e, off := Vector3(0, 0.3, -0.9)) -> void:
	put(e, Transform3D(Basis(), me.global_position + off))
	me._grab(e)


func _aim(dir: Vector3) -> Vector3:   # level shot along dir with the default camera pitch
	var f := Vector3(dir.x, 0, dir.z).normalized()
	return (f * cos(deg_to_rad(22.0)) + Vector3.DOWN * sin(deg_to_rad(22.0))).normalized()


# ------------------------------------------------------------------ scenarios

func _kart() -> void:
	var tg = mode.toys
	var kart = tg.slot_entity("kart")
	if kart == null:
		return
	var home: Vector3 = tg.slots[int(kart.get_meta("slot"))].home.origin
	if at(0.2):
		mode.respawn(me, home + Vector3(0, 0.4, -1.6))
	elif t > 0.6 and t < 0.75:
		game.inputs[1] = {"m": Vector2.ZERO, "b": 8}
	elif at(0.9):
		m["entered"] = me.vehicle == kart
		_x = kart.global_position
	elif t > 0.9 and t < 3.4:
		game.inputs[1] = {"m": Vector2(0, -1), "r": Vector2(0, -1), "a": Vector3(0, -0.3, -1).normalized(), "b": 0}
	elif at(3.5):
		m["drove"] = Vector2(kart.global_position.x - _x.x, kart.global_position.z - _x.z).length()
		put(kart, Transform3D(Basis(Vector3.FORWARD, PI), kart.global_position + Vector3.UP * 1.0))   # upside down, driver still in
	elif at(8.0):
		m["flip_home"] = kart.global_position.distance_to(home) < 1.0 and kart.global_basis.y.dot(Vector3.UP) > 0.9
		m["driver_out"] = me.vehicle == null
		tg.abandon_v = 2.0
		put(kart, Transform3D(Basis(), Vector3(-15, 0.6, 12)))
	elif at(11.5):
		m["abandon_home"] = kart.global_position.distance_to(home) < 1.0
		m["returns"] = tg.stats.returns
		_report(m.entered and m.drove > 6.0 and m.flip_home and m.driver_out and m.abandon_home)


func _balloon() -> void:
	var tg = mode.toys
	var bs: Array = []
	for i in 4:
		bs.append(tg.slot_entity("balloon", i))
	if bs.has(null) and t < 12.0:
		return
	if at(0.2):
		_dummy(Yard.BALLOON_POST + Vector3(-3, 1, 2))
		mode.respawn(me, Yard.BALLOON_POST + Vector3(0, 1.0, 1.5))
		m["max_y"] = 0.0
		m["min_vy"] = 0.0
	if t > 0.3:
		m["max_y"] = maxf(m.max_y, me.global_position.y)
	if at(0.5):
		_hold(bs[0])
	elif at(2.2):
		m["n1"] = tg.balloons_of(1)
		m["rise1"] = me.linear_velocity.y
		_hold(bs[1])
	elif at(2.4):
		_hold(bs[2])
	elif at(3.6):
		m["n3"] = tg.balloons_of(1)
		m["rise3"] = me.linear_velocity.y
		var b4 = bs[3]
		put(b4, Transform3D(Basis(), me.global_position + Vector3(0, 0.3, -0.9)))
		me._grab(b4)
	elif at(4.0):
		m["n_after_4th"] = tg.balloons_of(1)
	elif at(11.0):
		m["hover_y"] = me.global_position.y
	elif t > 11.2 and t < 13.2:
		var k := int((t - 11.2) / 0.25)
		game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if k % 2 == 0 else 0}   # let go, one by one
	if t > 11.2 and t < 22.0 and me._ground() == null:
		m["min_vy"] = minf(m.min_vy, me.linear_velocity.y)
	if at(13.4):
		m["n_left"] = tg.balloons_of(1)
	elif at(21.0):
		m["landed"] = me._ground() != null
		var home_ok := 0
		for b in bs:
			if b != null and is_instance_valid(b) and b.global_position.distance_to(tg.home_of(b).origin) < 1.5:
				home_ok += 1
		m["back_on_post"] = home_ok
		_hold(bs[0])
	elif at(21.5):
		m["n_before_slap"] = tg.balloons_of(1)
		tg.on_slap(dummy, me)
		m["pops"] = tg.stats.pops
		m["n_after_slap"] = tg.balloons_of(1)
		_report(m.n1 == 1 and m.rise1 > 0.5 and m.n3 == 3 and m.rise3 > m.rise1 + 0.5 and m.n_after_4th == 3
			and m.max_y <= tg.MAX_H + 0.05 and m.hover_y > tg.MAX_H - 0.8 and m.n_left == 0 and m.min_vy > -(tg.FALL_V + 0.8)
			and m.landed and m.back_on_post == 4 and m.n_before_slap == 1 and m.n_after_slap == 0 and m.pops == 1)


func _rpg() -> void:
	var tg = mode.toys
	var rpg = tg.slot_entity("rpg")
	if rpg == null:
		return
	var a := _aim(Vector3(0, 0, -1))
	if at(0.2):
		mode.respawn(me, Vector3(20, 1.0, 3))
		_dummy(Vector3(20, 1.0, -2.5))
	elif at(0.5):
		_hold(rpg)
		_x = dummy.global_position
		m["moved"] = 0.0
		m["knocked"] = false
	elif t > 0.6 and t < 1.2:
		game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": 0}
	elif t >= 1.2 and t < 1.8:
		game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": 4}
	elif t >= 1.8 and t < 4.0:
		game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": 0}
	if t > 1.2 and t < 4.0:
		m["moved"] = maxf(m.moved, Vector2(dummy.global_position.x - _x.x, dummy.global_position.z - _x.z).length())
		m["knocked"] = m.knocked or dummy.knocked > 0.0
	if at(1.8):
		m["rockets_in_hold"] = tg.stats.rockets
	elif at(4.0):
		m["blasts"] = tg.stats.blasts
		m["holding"] = me.grab_target == rpg
		_report(m.rockets_in_hold == 1 and m.blasts >= 1 and m.moved > 2.0 and m.knocked)


func _paint() -> void:
	var tg = mode.toys
	var gun = tg.slot_entity("paintgun")
	if gun == null:
		return
	var a := _aim(Vector3(0, 0, -1))
	var slot := int(gun.get_meta("slot"))
	if at(0.2):
		mode.respawn(me, Vector3(20, 1.0, 3))
		_dummy(Vector3(20, 1.0, -3))
	elif at(0.5):
		_hold(gun)
		_x = dummy.global_position
	elif t > 1.0 and t < 2.5:
		game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": 4}
	elif at(3.0):
		m["shots"] = tg.stats.paint_shots
		m["hits"] = tg.stats.paint_hits
		m["splats"] = tg.stats.splats
		var blobs := 0
		for k in tg._paint:
			blobs += (tg._paint[k] as Array).size()
		m["paint_blobs_drawn"] = blobs   # (the host draws: blobs stuck on the dummy)
		m["ammo_after"] = int(tg.ammo[slot])
		m["nudge"] = Vector2(dummy.global_position.x - _x.x, dummy.global_position.z - _x.z).length()
		mode.respawn(me, Yard.RACK + Vector3(-2.5, 1.0, 1.6))
		_hold(gun)   # (teleporting drops it: hand it back)
	elif at(5.5):
		m["ammo_refilled"] = int(tg.ammo[slot])
		tg.ammo[slot] = 0.0
		mode.respawn(me, Vector3(20, 1.0, 3))
		_hold(gun)
	elif t > 6.0 and t < 6.5:
		game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": 4}
	elif at(6.6):
		m["dry_warned"] = tg._dry_t.has(1)
		m["shots_dry"] = tg.stats.paint_shots - m.shots
		_report(m.shots >= 6 and m.hits >= 1 and m.ammo_after <= tg.PAINT_MAX - 6 and m.ammo_refilled == tg.PAINT_MAX
			and m.dry_warned and m.shots_dry == 0 and m.nudge > 0.3)


func _hoop() -> void:
	var cg = mode.courts
	var b0 = alive(cg.balls[0])
	var b1 = alive(cg.balls[1])
	if b0 == null or b1 == null:
		return
	if at(0.3):
		mode.respawn(me, Vector3(Yard.HOOP.x, 1.0, Yard.HOOP.z + 4.6))
		put(b0, Transform3D(Basis(), Yard.HOOP + Vector3(0, 0.9, 0)))
		b0.linear_velocity = Vector3(0, -1.0, 0)
		b0.set_meta("last_toucher", 1)
		cg._shot[b0.eid] = {"by": 1}
	elif at(1.5):
		m["drop_make"] = cg.makes
		m["swish"] = cg.swishes
		m["streak"] = int(cg.streak.get(1, 0))
		m["best"] = cg.best[0]
	# A real throw from the free-throw line: find a camera pitch + wind-up (the player's own throw_velocity,
	# like a person adjusting their aim) whose arc drops through the rim, then throw() it.
	for i in 3:
		var t0 := 1.6 + i * 3.0
		if at(t0):
			mode.respawn(me, Vector3(Yard.HOOP.x + [0.0, -2.5, 2.0][i], 1.0, Yard.HOOP.z + [4.6, 4.0, 5.5][i]))
			_hold(b1, Vector3(0, 0.45, -0.9))
		elif at(t0 + 0.6):
			var best := [1e9, Vector3.ZERO, 0.0]
			var to: Vector3 = Yard.HOOP - me.global_position
			var flat := Vector3(to.x, 0, to.z).normalized()
			me.aim_flat = flat
			for pi in 60:
				var pitch := minf(-0.3 + pi * 0.02, deg_to_rad(preload("res://scripts/camera_rig.gd").PITCH_MAX))   # camera-legal aims only
				me.aim = (flat * cos(pitch) + Vector3.UP * sin(pitch)).normalized()
				for ci in 101:
					var e := _swish_err(b1.global_position, me.throw_velocity(ci / 100.0, b1))
					if e < best[0]:
						best = [e, me.aim, ci / 100.0]
			me.aim = best[1]
			me.throw(best[2])
	if at(15.0):
		m["throw_make"] = cg.makes - m.drop_make
		m["streak_after"] = int(cg.streak.get(1, 0))
		m["thrown_swishes"] = cg.swishes - m.swish
		_report(m.drop_make == 1 and m.swish == 1 and m.streak == 1 and m.best == 1 and m.throw_make >= 2)


## How far from the rim centre an arc crosses the rim plane on the way down (1e9 = never).
static func _swish_err(p0: Vector3, v0: Vector3) -> float:
	var p := p0
	var v := v0
	for i in 400:
		var nv := (v + Vector3.DOWN * 9.8 / 120.0) * (1.0 - 0.15 / 120.0)   # gravity + body/project damping
		var np := p + (v + nv) * 0.5 / 120.0
		if p.y >= Yard.HOOP.y and np.y < Yard.HOOP.y:
			var steep := -nv.y / maxf(Vector2(nv.x, nv.z).length(), 0.1)   # a lob drops in, a flat shot clangs
			return Vector2(np.x - Yard.HOOP.x, np.z - Yard.HOOP.z).length() + (0.0 if steep > 1.3 else 1.0)
		if np.z < Yard.BACKBOARD_Z:
			return 1e9
		p = np
		v = nv
	return 1e9


func _bowl() -> void:
	var cg = mode.courts
	var ball = alive(cg.bowl_ball)
	if ball == null:
		return
	if at(0.3):
		mode.respawn(me, Vector3(Yard.LANE_X + 1.8, 1.0, Yard.FOUL_Z + 1.0))
	if at(0.5) or (at(7.0) and cg.bowl_log.size() == 1 and cg.bowl_roll == 1):
		put(ball, Transform3D(Basis(), Vector3(Yard.LANE_X + (0.55 if t < 1.0 else 0.0), 0.3, Yard.FOUL_Z - 1.0)))
		ball.linear_velocity = Vector3(0, 0, -9.0)
		ball.set_meta("last_toucher", 1)
	if at(13.0):
		m["rolls"] = cg.bowl_log.duplicate()
		m["first_down"] = cg.bowl_log[0][1] if cg.bowl_log.size() > 0 else 0
		m["resets"] = cg.resets
		m["standing"] = _standing(cg)
		var p0 = alive(cg.pins[0])
		put(p0, Transform3D(Basis(Vector3.RIGHT, PI * 0.5), p0.global_position + Vector3(0.3, 0, 0)))   # knocked by hand
	elif at(19.0):
		m["standing_after_knock"] = _standing(cg)
		m["ball_home"] = ball.global_position.distance_to(Yard.BALL_HOME) < 0.6
		var total := 0
		for r in cg.bowl_log:
			total += int(r[1])
		m["frame_down"] = total
		_report(m.first_down >= 1 and cg.bowl_log.size() >= 1 and m.resets >= 1 and m.standing == cg.pins.size() and m.standing_after_knock == cg.pins.size() and m.ball_home)


func _standing(cg) -> int:
	var n := 0
	for i in cg.pins.size():
		var e = alive(cg.pins[i])
		if e != null and not e.freeze and not cg._pin_down(e, cg.pin_spots[i]):
			n += 1
	return n


func _throw_bag(th, i: int, target: Vector3, from: Vector3, t0: float) -> void:
	if at(t0):
		mode.respawn(me, from)
		_hold(alive(th.bags[i % th.bags.size()]), Vector3(0, 0.3, -0.7))
	elif at(t0 + 0.5):
		me.throw_at(target)


func _cornhole() -> void:
	var th = mode.throws
	var line := Vector3(Yard.HOLE.x, 1.0, Yard.THROW_LINE_Z + 0.3)
	# A bag dropped straight into the hole (the detector), then four real throws from the line.
	if at(0.3):
		var b = alive(th.bags[0])
		th._thrown[b.eid] = {"by": 1, "t": 0.0, "cans": 0}
		put(b, Transform3D(Basis(), Yard.HOLE + Vector3(0, 0.8, 0)))
	elif at(2.0):
		m["drop_hole"] = th.holes
		m["pts_after_drop"] = int(th.points.get(1, 0))
	for i in 4:
		_throw_bag(th, i + 1, Yard.HOLE if i % 2 == 0 else Yard.HOLE_BOARD + Vector3(0, Yard.BOARD_H, 0.4), line, 2.2 + i * 3.0)
	if at(15.0):
		m["holes"] = th.holes
		m["on_board"] = th.on_board
		m["points"] = int(th.points.get(1, 0))
		m["thrown_scores"] = th.holes - m.drop_hole + th.on_board
		var home := 0
		for id in th.bags:
			var b = alive(id)
			if b != null and b.global_position.distance_to(th._homes[id]) < 0.6:
				home += 1
		m["bags_home"] = home
		_report(m.drop_hole == 1 and m.pts_after_drop == 3 and m.thrown_scores >= 1 and m.bags_home >= 3)


func _cans() -> void:
	var th = mode.throws
	var from := Vector3(Yard.CAN_PLANK.x, 1.0, Yard.THROW_LINE_Z + 0.3)
	for i in 4:
		var c: Vector3 = th.can_spots[[2, 0, 4, 1][i]]
		if th._all_down < 0.0 or t < 2.0:
			_throw_bag(th, 2 + (i % 2), c + Vector3(0, 0.05, 0), from, 0.5 + i * 2.5)
	if at(10.5):
		m["knocked"] = th._cans_down()
		m["clears_by_throws"] = th.clears
		for i in th.cans.size():   # finish the job by hand so the all-down moment and the reset run
			var e = alive(th.cans[i])
			if e != null and not th._can_down(e, th.can_spots[i]):
				put(e, Transform3D(Basis(Vector3.RIGHT, PI * 0.5), e.global_position + Vector3(0, -0.5, 0.6)))
	elif at(12.0):
		m["clears"] = th.clears
	elif at(17.0):
		m["standing_after"] = th.cans.size() - th._cans_down()
		m["resets"] = th.can_resets
		_report((m.knocked >= 1 or m.clears_by_throws >= 1) and m.clears >= 1 and m.standing_after == th.cans.size() and m.resets >= 1)


## Screenshots (not in lab.sh, never quits): the host floats on three balloons by the rack, karts out on the track.
func _show() -> void:
	var tg = mode.toys
	if at(0.3):
		mode.respawn(me, Yard.BALLOON_POST + Vector3(0, 1.0, 1.5))
	for i in 3:
		if at(0.5 + i * 0.2):
			_hold(tg.slot_entity("balloon", i))
	if at(1.0):
		for i in 2:
			var k = tg.slot_entity("kart", i)
			put(k, Transform3D(Basis(Vector3.UP, PI * 0.5), Yard.TRACK + Vector3(-1.5 + i * 3.0, 0.6, 7.0)))
	if t > 2.4:
		me.global_position.y = minf(me.global_position.y, 3.2)   # hover low enough to be in the shot
		me.linear_velocity.y = minf(me.linear_velocity.y, 0.0)


func _cleanup() -> void:
	var tg = mode.toys
	if at(0.3):
		mode.respawn(me, Yard.BALLOON_POST + Vector3(0, 1.0, 1.5))
	elif at(0.5):
		_hold(tg.slot_entity("balloon", 0))
	elif at(0.8):
		_hold(tg.slot_entity("balloon", 1))
	elif at(1.5):
		m["balloons"] = tg.balloons_of(1)
		m["toys_before"] = _toys(game)
		var g = game
		Net.lab = "yard_cleanup_wait"
		g.request_mode("tug")
		_later(g, m)


## (static: this node is freed with the lobby, the check runs in the next mode)
static func _later(g, mm: Dictionary) -> void:
	g.get_tree().create_timer(2.0).timeout.connect(func(): _after_cleanup(g, mm))


static func _toys(g) -> int:
	var n := 0
	for e in g.entities.values():
		if is_instance_valid(e) and (e.has_meta("is_vehicle") or (e.get("data") != null and e.data.has("toy"))):
			n += 1
	return n


static func _after_cleanup(g, mm: Dictionary) -> void:
	mm["mode"] = g.mode_id
	mm["toys_after"] = _toys(g)
	mm["ok"] = mm.balloons == 2 and mm.toys_before > 25 and mm.toys_after == 0 and g.mode_id == "tug"
	print("LAB yard_cleanup %s" % JSON.stringify(mm))
	g.get_tree().quit()
