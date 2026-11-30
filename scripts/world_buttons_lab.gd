extends RefCounted
## World-button labs (scripts/world_buttons.gd), run from mode.gd wb_pre() before the input mask, in any mode:
##   --lab=wbtn_basic     (lab mode) a test board beside a crate:
##       pick      the crosshair ray from an orbit-camera pose finds the button; one behind the board, one out of
##                 reach and one off the ray find nothing
##       refuse    range / sight / team / disabled / cooldown / rate refusals, and the presses that pass
##       mask      a grab press that starts on a button never grabs the crate beside it, even after the aim
##                 leaves while it's still held; the same press with no button aimed at grabs it (control);
##                 the same with press counters ("pc", the real client path): no grab, no phantom grab later
##       hold      holding {grab} on a hold button calls on_hold for as long as it's held (and in reach)
##       led       set_led() shows on the LED; flash() shows for one player, then the LED goes back
##   --lab=wbtn_paintball (paintball) LMB held while aiming at a button never fires the marker; without the
##                 button it fires (control)

const WB = preload("res://scripts/world_buttons.gd")
const Build = preload("res://scripts/build.gd")

var mode
var game
var id := "wbl"
var t := 0.0
var m := {}
var me = null
var crate = null
var presses := {}
var held := 0.0
var _prev := -1.0
var _pc := 0
var _done := false


func _init(md) -> void:
	mode = md
	game = md.game


# ------------------------------------------------------------------ handler (the test board)

func on_button(pid: int, bid: String) -> void:
	presses[bid] = int(presses.get(bid, 0)) + 1
	m["last_by"] = pid


func button_enabled(_pid: int, bid: String) -> bool:
	return bid != "off"


func on_hold(_pid: int, bid: String, dt: float) -> void:
	if bid == "hold":
		held += dt


func led_text(_lid: String):
	return null   # (the server's text)


# ------------------------------------------------------------------ driver

func at(s: float) -> bool:
	return _prev < s and t >= s


func inp(b: int, pc := -1) -> void:
	var d := {"m": Vector2.ZERO, "b": b}
	if pc >= 0:
		d["pc"] = pc   # (the real client path: press counters, a stick and a camera aim; a tap keeps the thing)
		d["r"] = Vector2.ZERO
		d["a"] = Vector3(0, -0.35, -1).normalized()
	game.inputs[1] = d


func tick(dt: float) -> void:
	if _done:
		return
	me = game.players_by_peer.get(1)
	if me == null:
		return
	_prev = t
	t += dt
	match Net.lab:
		"wbtn_basic":
			_basic()
		"wbtn_paintball":
			_paintball()
		_:
			_done = true
			m["error"] = "unknown wbtn lab"
			_report(false)


func _report(ok: bool) -> void:
	_done = true
	m["ok"] = ok
	m["stats"] = mode.buttons.stats
	mode.lab_m = m
	mode.lab_report()


func _key(bid: String) -> String:
	return id + "|" + bid


func _build_board() -> void:
	var B = mode.buttons
	# A board 1.5 m ahead and to the right of the host, a crate right in front of the host.
	var o: Vector3 = me.global_position
	o.y = 0.0
	Build.box(mode, Vector3(1.4, 0.9, 0.1), o + Vector3(1.0, 1.0, -1.5), Color(0.4, 0.3, 0.2))
	var fz := o.z - 1.45
	var f := func(x: float, y: float) -> Transform3D: return WB.face(Vector3(o.x + x, y, fz), Vector3(0, 0, 1), Vector3.UP)
	B.add(self, "a", mode, f.call(0.5, 1.2), {"label": "PLAIN", "glyph": "A"})
	B.add(self, "red", mode, f.call(0.85, 1.2), {"label": "RED BOARD", "glyph": "R", "team": 0})
	B.add(self, "cd", mode, f.call(1.2, 1.2), {"label": "COOLDOWN", "glyph": "C", "cooldown": 1.0})
	B.add(self, "off", mode, f.call(1.55, 1.2), {"label": "OFF", "glyph": "X"})
	B.add(self, "hold", mode, f.call(0.5, 0.8), {"label": "PUMP", "glyph": "H", "hold": true})
	B.add(self, "back", mode, WB.face(Vector3(o.x + 1.55, 0.75, o.z - 1.56), Vector3(0, 0, -1), Vector3.UP), {"label": "BEHIND"})
	B.add(self, "far", mode, WB.face(o + Vector3(7.0, 1.0, -1.0), Vector3(0, 0, 1), Vector3.UP), {"label": "FAR"})
	B.led(self, "led", mode, f.call(1.2, 0.8), {"size": Vector2(0.5, 0.16), "text": "--"})
	crate = game.spawn("prop", o + Vector3(0, 0.26, -1.1), {"size": Vector3(0.5, 0.5, 0.5), "mass": 8.0, "color": Color(0.55, 0.38, 0.22)})


func _basic() -> void:
	var B = mode.buttons
	if at(0.3):
		mode.respawn(me, Vector3(0, 1.0, 0))
		inp(0)
	elif at(0.5):
		_build_board()
		inp(0)
	elif at(0.8):
		# pick: an orbit camera 6 m behind and 3 m up, aimed through the button
		var space: PhysicsDirectSpaceState3D = mode.get_world_3d().direct_space_state
		var body: Vector3 = me.global_position
		var cam := body + Vector3(0.6, 2.6, 6.0)
		var ex := [me.get_rid()]
		var pa: Dictionary = WB.pick(space, cam, B.pos_of(_key("a")) - cam, body, ex)
		var pb: Dictionary = WB.pick(space, cam, B.pos_of(_key("back")) - cam, body, ex)
		var pf: Dictionary = WB.pick(space, cam, B.pos_of(_key("far")) - cam, body, ex)
		var pn: Dictionary = WB.pick(space, cam, Vector3(-3, 1, -2) - cam, body, ex)
		m["pick"] = {"a": pa.get("key", ""), "back": pb.get("key", ""), "far": pf.get("key", ""), "none": pn.get("key", "")}
		# refusals and passes, through the server path
		var r := {}
		r["range"] = B.press(1, id, "far")
		r["sight"] = B.press(1, id, "back")
		mode.teams[1] = 1
		r["team"] = B.press(1, id, "red")
		mode.teams[1] = 0
		r["team_ok"] = B.press(1, id, "red")
		r["disabled"] = B.press(1, id, "off")
		r["unknown"] = B.press(1, id, "nope")
		r["cd1"] = B.press(1, id, "cd")
		r["cd2"] = B.press(1, id, "cd")
		m["refuse"] = r
		B.set_led(id, "led", "$25")
		inp(0)
	elif at(1.05):
		var lbl = B.leds[_key("led")].label
		m["led"] = {"srv": lbl.text if lbl != null else "(dedicated)"}
		B.flash(1, id, "led", "NOPE", 0.3)
		m.led["flash"] = lbl.text if lbl != null else ""
	elif at(1.5):
		var lbl = B.leds[_key("led")].label
		B._refresh()
		m.led["after"] = lbl.text if lbl != null else ""
		# rate: 9 presses in one tick (8 a second at most)
		var ok_n := 0
		var last := ""
		for i in 9:
			last = B.press(1, id, "a")
			ok_n += 1 if last == "" else 0
		m["rate"] = {"ok": ok_n, "last": last}
	# mask, plain bits: aim at the button and press grab (held 0.5 s)
	elif at(2.2):
		m.refuse["cd_after"] = B.press(1, id, "cd")   # (1.4 s later: open again)
		B.aim_at(1, _key("a"))
		inp(2)
	elif t > 2.2 and t < 2.7:
		inp(2)
	elif at(2.7):
		m["mask"] = {"grabbed_on_button": me.grab_target != null, "hovering": B.hovering(1)}
		B.aim_at(1, "")   # the aim leaves while grab is still down: still the button's
		inp(2)
	elif t > 2.7 and t < 3.0:
		inp(2)
	elif at(3.0):
		m.mask["grabbed_after_aim_left"] = me.grab_target != null
		inp(0)
	elif t > 3.0 and t < 3.2:
		inp(0)
	elif t >= 3.2 and t < 3.6:
		inp(2)   # control: no button aimed at
	elif at(3.6):
		m.mask["control_grabbed"] = me.grab_target == crate and crate != null
		inp(0)
	elif t > 3.6 and t < 4.2:
		inp(0)
		if me.grab_target != null and t > 4.0:
			me._release()
	# mask, press counters (the real client path): a tap on the button, then no phantom grab after
	elif at(4.2):
		mode.respawn(me, Vector3(0, 1.0, 0))
		reset_crate()
		_pc = 5
		inp(0, _pc)
	elif t > 4.2 and t < 4.5:
		inp(0, _pc)
	elif at(4.5):
		B.aim_at(1, _key("a"))
		_pc += 1
		inp(2, _pc)
	elif t > 4.5 and t < 4.6:
		inp(2, _pc)
	elif t >= 4.6 and t < 4.8:
		inp(0, _pc)
	elif at(4.8):
		B.aim_at(1, "")
		m["mask_pc"] = {"grabbed_on_button": me.grab_target != null}
		inp(0, _pc)
	elif t > 4.8 and t < 5.2:
		inp(0, _pc)
	elif at(5.2):
		m.mask_pc["phantom_grab"] = me.grab_target != null
		_pc += 1
		inp(2, _pc)   # control: a fresh tap with no button aimed at
	elif t > 5.2 and t < 5.3:
		inp(2, _pc)
	elif t >= 5.3 and t < 5.6:
		inp(0, _pc)
	elif at(5.6):
		m.mask_pc["control_grabbed"] = me.grab_target != null
		m.mask_pc["cand"] = str(me.grab_cand)
		if me.grab_target != null:
			me._release()
		inp(0)
	# hold: 1.0 s on the PUMP
	elif at(5.8):
		mode.respawn(me, Vector3(0, 1.0, 0))
		B.aim_at(1, _key("hold"))
		inp(0)
	elif at(5.85):
		m["hold_press"] = B.press(1, id, "hold")
		held = 0.0
		inp(2)
	elif t > 5.85 and t < 6.85:
		inp(2)
	elif at(6.85):
		inp(0)
		m["hold"] = {"held_s": snappedf(held, 0.01), "pressed": int(presses.get("hold", 0))}
		B.aim_at(1, "")
	elif at(7.0):
		m["hold"]["after_release_s"] = snappedf(held, 0.01)
		m["presses"] = presses
		m.mask_pc.erase("cand")
		var r: Dictionary = m.refuse
		var pk: Dictionary = m.pick
		var ok: bool = pk.a == _key("a") and pk.back == "" and pk.far == "" and pk.none == "" \
			and r.range == "range" and r.sight == "sight" and r.team == "team" and r.team_ok == "" and r.disabled == "disabled" \
			and r.unknown == "unknown" and r.cd1 == "" and r.cd2 == "cooldown" and r.cd_after == "" \
			and int(m.rate.ok) <= 8 and m.rate.last == "rate" \
			and not m.mask.grabbed_on_button and m.mask.hovering and not m.mask.grabbed_after_aim_left and m.mask.control_grabbed \
			and not m.mask_pc.grabbed_on_button and not m.mask_pc.phantom_grab and m.mask_pc.control_grabbed \
			and float(m.hold.held_s) > 0.85 and float(m.hold.held_s) < 1.1 and float(m.hold.after_release_s) == float(m.hold.held_s) and m.hold_press == "" and int(m.hold.pressed) == 1 \
			and (Net.dedicated or (m.led.srv == "$25" and m.led.flash == "NOPE" and m.led.after == "$25"))
		_report(ok)


func reset_crate() -> void:
	if crate != null and is_instance_valid(crate):
		mode.reset_prop(crate, Vector3(0, 0.26, -1.1))


var _shots0 := 0


func _paintball() -> void:
	var B = mode.buttons
	if at(0.4):
		inp(0)
		var o: Vector3 = me.global_position
		B.add(self, "a", mode, WB.face(o + Vector3(0.8, 0.2, 0), Vector3(-1, 0, 0), Vector3.UP), {"label": "TEST"})
	elif at(0.6):
		_shots0 = int(mode.shots_fired)
		B.aim_at(1, _key("a"))
		inp(2)
	elif t > 0.6 and t < 1.2:
		inp(2)
	elif at(1.2):
		m["fired_on_button"] = int(mode.shots_fired) - _shots0
		m["hovering"] = B.hovering(1)
		B.aim_at(1, "")
		inp(2)
	elif t > 1.2 and t < 1.4:
		inp(2)
	elif at(1.4):
		m["fired_after_aim_left"] = int(mode.shots_fired) - _shots0
		inp(0)
	elif t > 1.4 and t < 1.5:
		inp(0)
	elif t >= 1.5 and t < 1.9:
		inp(2)
	elif at(1.9):
		inp(0)
		m["control_fired"] = int(mode.shots_fired) - _shots0
		_report(m.fired_on_button == 0 and m.hovering and m.fired_after_aim_left == 0 and int(m.control_fired) > 0)
