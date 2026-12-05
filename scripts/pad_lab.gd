extends RefCounted
## Controller labs (run from mode.gd wb_pre, any mode; ./lab.sh pad_*):
##   --lab=pad_coverage  (lab mode) the action map: every action a game reads has a controller binding (except the
##                       typing / keyboard-only ones in KB_ONLY), no two actions used in the same context share a pad
##                       input (CONTEXTS; the deliberate overlaps in SHARED say why), every InputMap event matches any
##                       device (a pad that isn't device 0 works), the Godot ui_* actions have pad events (menus), and
##                       every prompt token ({grab} {use}...) shows a pad name, not a key, while a pad is in use.
##   --lab=pad_vehicles  (lobby) walk up to each garage / yard vehicle (kart, cart, office chair, mower, tub, hot tub)
##                       and, with only controller events through Input (InputEventJoypadButton / Motion, as a second
##                       pad, device 1): X gets in, RT drives (or paddles), A boosts, X gets out. The seated prompt
##                       says [X] out.
##   --lab=pad_derby     (derby) the same in Cart Derby: X hops into a spare cart, RT drives, X gets out.
##   --lab=pad_menu      (lab mode) the pause menu on a pad: Start opens it on Resume, A resumes, D-pad down x2 + A
##                       opens Settings, B closes Settings (focus back on Resume), B closes the pause menu.
##   --lab=pad_vote      (lobby) Y opens the vote menu with a card focused, D-pad moves, A looks, A again votes, B closes.

const Controls = preload("res://scripts/controls.gd")

## Typing or keyboard-only on purpose: a pad can't type, and the bug report is in the pause menu (Start).
const KB_ONLY := ["chat", "chat_team", "bug_report"]
## Actions that are live at the same time somewhere. No two in one context may share a pad input.
const CONTEXTS := {
	"on_foot": ["move_up", "move_down", "move_left", "move_right", "jump", "grab", "slap", "use", "rotate", "sprint", "crouch",
		"vote", "scores", "zoom_in", "zoom_out", "look_left", "look_right", "look_up", "look_down", "menu", "voice_ptt"],
	"shooter": ["move_up", "move_down", "move_left", "move_right", "jump", "grab", "slap", "rotate", "sprint", "reload", "crouch",
		"scores", "look_left", "look_right", "look_up", "look_down", "menu", "voice_ptt"],
	"driving": ["move_up", "move_down", "move_left", "move_right", "jump", "grab", "slap", "use", "sprint", "brake", "scores",
		"zoom_in", "zoom_out", "look_left", "look_right", "look_up", "look_down", "menu", "voice_ptt"],
}
## Deliberate pad overlaps (never in one CONTEXTS list together):
##   use + reload  X: CoD-style "X reloads, hold X to use" (Deadline: tap = reload, hold = revive; paintball has no use)
##   rotate + brake  LT: turning what you carry and braking a vehicle never happen at once
const SHARED := [["use", "reload"], ["rotate", "brake"]]
const TOKENS := ["grab", "slap", "use", "jump", "sprint", "vote", "rotate", "brake", "menu", "scores", "reload", "crouch"]
const UI_ACTIONS := ["ui_accept", "ui_cancel", "ui_up", "ui_down", "ui_left", "ui_right"]
const PAD_DEV := 1

var mode
var game
var t := 0.0
var _prev := -1.0
var m := {}
var me = null
var _done := false
var _kinds := ["kart", "cart", "chair", "mower", "tub", "hottub"]
var _i := 0
var _t0 := 0.0
var _v = null
var _x := Vector3.ZERO


func _init(md) -> void:
	mode = md
	game = md.game


func at(s: float) -> bool:
	return _prev < s and t >= s


func tick(dt: float) -> void:
	if _done:
		return
	me = game.players_by_peer.get(1)
	if me == null:
		return
	_prev = t
	t += dt
	match Net.lab:
		"pad_coverage":
			_coverage()
		"pad_vehicles":
			_vehicles()
		"pad_derby":
			_derby()
		"pad_menu":
			_menu()
		"pad_vote":
			_vote()
		_:
			_report(false)
	if t > 90.0 and not _done:
		m["timeout"] = true
		_report(false)


func _report(ok: bool) -> void:
	_done = true
	m["ok"] = ok
	for k in m.keys():
		if m[k] is float:
			m[k] = snappedf(m[k], 0.01)
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	for e in [_btn_ev(JOY_BUTTON_X, false), _btn_ev(JOY_BUTTON_A, false), _axis_ev(JOY_AXIS_TRIGGER_RIGHT, 0.0)]:
		Input.parse_input_event(e)
	game.get_tree().quit()


# ------------------------------------------------------------------ pad events (through Input, like a real pad)

func _btn_ev(b: int, down: bool) -> InputEventJoypadButton:
	var e := InputEventJoypadButton.new()
	e.device = PAD_DEV
	e.button_index = b
	e.pressed = down
	e.pressure = 1.0 if down else 0.0
	return e


func _axis_ev(a: int, v: float) -> InputEventJoypadMotion:
	var e := InputEventJoypadMotion.new()
	e.device = PAD_DEV
	e.axis = a
	e.axis_value = v
	return e


func btn(b: int, down: bool) -> void:
	Input.parse_input_event(_btn_ev(b, down))


func axis(a: int, v: float) -> void:
	Input.parse_input_event(_axis_ev(a, v))


# ------------------------------------------------------------------ pad_coverage

func _coverage() -> void:
	if not at(0.3):
		return
	var bad: Array = []
	# 1. every action a game reads has a pad binding
	for a in Controls.ORDER:
		if a in KB_ONLY:
			continue
		if (Controls.DEFAULTS[a][2] as Array).is_empty():
			bad.append("no pad: " + a)
	# 2. no shared pad input inside one context (default layout)
	for cx in CONTEXTS:
		var seen := {}
		for a in CONTEXTS[cx]:
			for c in Controls.DEFAULTS[a][2]:
				var code := _norm(str(c))
				if seen.has(code):
					bad.append("%s: %s and %s share %s" % [cx, seen[code], a, Controls.describe(str(c))])
				seen[code] = a
	# 3. every overlap anywhere in the map is listed in SHARED (or the two never meet)
	var all := {}
	for a in Controls.ORDER:
		for c in Controls.DEFAULTS[a][2]:
			var code := _norm(str(c))
			if all.has(code) and not _shared(all[code], a):
				bad.append("unlisted overlap: %s / %s on %s" % [all[code], a, Controls.describe(str(c))])
			all[code] = a
	# 4. the live InputMap matches a pad on any slot
	var dev0 := 0
	for a in Controls.ORDER:
		for e in InputMap.action_get_events(a):
			if (e is InputEventJoypadButton or e is InputEventJoypadMotion) and e.device != -1:
				dev0 += 1
	m["pad_events_one_device"] = dev0
	if dev0 > 0:
		bad.append("%d pad events only match one device" % dev0)
	for a in UI_ACTIONS:
		var has := false
		for e in InputMap.action_get_events(a):
			if e is InputEventJoypadButton or e is InputEventJoypadMotion:
				has = true
		if not has:
			bad.append("menu action without pad: " + a)
	# 5. prompts follow the device
	var hud = game.hud
	if hud != null:
		var was: bool = Controls.using_pad
		Controls.using_pad = true
		for a in TOKENS:
			var cap: String = hud.cap_of(a)
			if Controls.text_for(a, false).get_slice(" /", 0) == cap and Controls.text_for(a, true) != "-":
				bad.append("prompt shows a key on a pad: {%s} -> %s" % [a, cap])
		var line: String = hud.fill_prompt("{grab} grab    {use} hop in    {drive}    {move} move")
		m["pad_line"] = line
		if "LMB" in line or "[E]" in line or "[W" in line:
			bad.append("pad prompt line: " + line)
		Controls.using_pad = was
	m["bad"] = bad
	_report(bad.is_empty())


func _norm(code: String) -> String:
	var p := code.split(":")
	if p[0] == "a":
		return "a:%s:%d" % [p[1], 1 if float(p[2]) > 0 else -1]
	return code


func _shared(a: String, b: String) -> bool:
	for s in SHARED:
		if (s[0] == a and s[1] == b) or (s[0] == b and s[1] == a):
			return true
	return false


# ------------------------------------------------------------------ pad_vehicles (lobby garage)

## One vehicle every 4.5 s: stand beside it, X in, RT 1.4 s, A, X out.
func _vehicles() -> void:
	game.inputs.erase(902)
	if _i >= _kinds.size():
		var ok := true
		for k in _kinds:
			ok = ok and m.get(k + "_in", false) and m.get(k + "_out", false) and m.get(k + "_moved", 0.0) > 0.4
		ok = ok and str(m.get("seated_prompt", "")).contains("[X] out")
		_report(ok)
		return
	var kind: String = _kinds[_i]
	var lt := t - _t0
	if _v == null:
		_v = mode.toys.slot_entity(kind)
		if _v == null:
			if lt > 5.0:
				m[kind + "_missing"] = true
				_next()
			return
		mode.respawn(me, _v.global_position + _v.global_basis * Vector3(0, 0.4, 0) + _stand_off(_v))
		return
	_step(kind, lt)


func _stand_off(v) -> Vector3:
	# in front of the garage bay (the open side), or beside a yard tub
	if v.global_position.z > 20.0 and v.global_position.x < -15.0 and v.global_position.x > -30.0 and absf(v.global_position.z - 24.6) < 2.0:
		return Vector3(0, 0, -1.6)
	return Vector3(0, 0, -1.9)


func _step(kind: String, lt: float) -> void:
	var a0 := _t0
	if _at(a0 + 0.5):
		btn(JOY_BUTTON_X, true)
	elif _at(a0 + 0.62):
		btn(JOY_BUTTON_X, false)
	elif _at(a0 + 1.0):
		m[kind + "_in"] = me.vehicle == _v
		_x = _v.global_position
		axis(JOY_AXIS_TRIGGER_RIGHT, 1.0)
		axis(JOY_AXIS_LEFT_Y, -1.0)
	elif _at(a0 + 2.4):
		axis(JOY_AXIS_TRIGGER_RIGHT, 0.0)
		axis(JOY_AXIS_LEFT_Y, 0.0)
		m[kind + "_moved"] = Vector2(_v.global_position.x - _x.x, _v.global_position.z - _x.z).length()
		btn(JOY_BUTTON_A, true)
		if game.hud != null and game.hud._prompt != null and m.get("seated_prompt", "") == "" and me.vehicle == _v:
			m["seated_prompt"] = game.hud._prompt.text
	elif _at(a0 + 2.5):
		btn(JOY_BUTTON_A, false)
	elif _at(a0 + 3.2):
		btn(JOY_BUTTON_X, true)
	elif _at(a0 + 3.32):
		btn(JOY_BUTTON_X, false)
	elif _at(a0 + 3.8):
		m[kind + "_out"] = me.vehicle == null and m.get(kind + "_in", false)
		m["pad_mode"] = Controls.using_pad
		_next()


func _at(s: float) -> bool:
	return _prev < s and t >= s


func _next() -> void:
	_i += 1
	_t0 = t
	_v = null


# ------------------------------------------------------------------ pad_derby (Cart Derby)

func _derby() -> void:
	if _v == null:
		if t < 3.0:
			return
		var best = null
		var bd := 1e9
		for v in game.vehicles():
			if v.driver == null and not v.data.get("no_drive", false) and v.data.get("kind", "") in ["cart", "mower"]:
				var d: float = v.global_position.distance_to(me.global_position)
				if d < bd:
					bd = d
					best = v
		if best == null:
			if me.vehicle != null:
				# derby seats you in your cart at the start: X out first
				_v = me.vehicle
				_t0 = t - 3.0
				m["started_seated"] = true
			elif t > 8.0:
				m["no_cart"] = true
				_report(false)
			return
		_v = best
		_t0 = t
		mode.respawn(me, _v.global_position + Vector3(0, 0.4, 0) + _v.global_basis.x * 1.7)
		return
	var lt := t - _t0
	if lt < 3.0:
		_step("cart", lt)
		return
	if _at(_t0 + 3.2):
		btn(JOY_BUTTON_X, true)
	elif _at(_t0 + 3.32):
		btn(JOY_BUTTON_X, false)
	elif _at(_t0 + 3.8):
		m["cart_out"] = me.vehicle == null
		_report(m.get("cart_out", false) and (m.get("started_seated", false) or (m.get("cart_in", false) and m.get("cart_moved", 0.0) > 0.4)))


# ------------------------------------------------------------------ pad_menu (pause menu + Settings)

func tap(b: int, t0: float) -> void:
	if _at(t0):
		btn(b, true)
	elif _at(t0 + 0.08):
		btn(b, false)


func _focus_name() -> String:
	var f = game.get_viewport().gui_get_focus_owner()
	return str(f.name) if f != null else ""


func _menu() -> void:
	var h = game.hud
	if h == null:
		return
	tap(JOY_BUTTON_START, 1.0)
	if _at(1.4):
		m["start_opens"] = h._pause.visible
		m["focus_resume"] = _focus_name()
	tap(JOY_BUTTON_A, 1.5)
	if _at(1.9):
		m["a_resumes"] = not h._pause.visible
	tap(JOY_BUTTON_START, 2.0)
	tap(JOY_BUTTON_DPAD_DOWN, 2.4)
	tap(JOY_BUTTON_DPAD_DOWN, 2.7)
	if _at(3.0):
		m["focus_settings"] = _focus_name()
	tap(JOY_BUTTON_A, 3.1)
	if _at(3.6):
		m["settings_open"] = h._settings != null
		m["settings_focus"] = _focus_name()
	tap(JOY_BUTTON_B, 3.8)
	if _at(4.3):
		m["b_closes_settings"] = h._settings == null and h._pause.visible
		m["focus_back"] = _focus_name()
	tap(JOY_BUTTON_B, 4.5)
	if _at(5.0):
		m["b_closes_pause"] = not h._pause.visible
		_report(m.start_opens and m.focus_resume == "Resume" and m.a_resumes and m.focus_settings == "Settings" and m.settings_open
			and m.b_closes_settings and m.focus_back == "Resume" and m.b_closes_pause)


# ------------------------------------------------------------------ pad_vote (lobby vote menu)

func _vote() -> void:
	var h = game.hud
	if h == null:
		return
	var vm = h._vote
	tap(JOY_BUTTON_Y, 2.0)
	if _at(2.5):
		m["y_opens"] = vm.visible
		m["focused_card"] = _card_of(game.get_viewport().gui_get_focus_owner())
	tap(JOY_BUTTON_DPAD_RIGHT, 2.6)
	if _at(3.0):
		m["moved_to"] = _card_of(game.get_viewport().gui_get_focus_owner())
	# Space (the jump key) on a focused card must never look or vote (owner 2026-12-04: "i didnt vote").
	for k in [2.7, 2.85]:
		if _at(k) or _at(k + 0.05):
			var ev := InputEventKey.new()
			ev.keycode = KEY_SPACE
			ev.physical_keycode = KEY_SPACE
			ev.pressed = _at(k)
			Input.parse_input_event(ev)
	if _at(3.05):
		m["space_no_vote"] = str(vm.my_vote) == ""
	tap(JOY_BUTTON_A, 3.1)
	tap(JOY_BUTTON_A, 3.6)
	if _at(4.4):
		m["my_vote"] = str(vm.my_vote)
		m["voted"] = str(vm.my_vote) != "" and str(vm.my_vote) == str(m.moved_to)
	tap(JOY_BUTTON_B, 4.5)
	if _at(5.0):
		m["b_closes"] = not vm.visible
		_report(m.y_opens and m.space_no_vote and m.focused_card != "" and m.moved_to != "" and m.moved_to != m.focused_card and m.voted and m.b_closes)


func _card_of(f) -> String:
	if f == null:
		return ""
	for id in game.hud._vote.cards:
		if game.hud._vote.cards[id].button == f:
			return str(id)
	return ""
