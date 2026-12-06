extends RefCounted
## The input map, built in code. Players can rebind each action (Settings > Controls); their choices
## live in user://settings.cfg [controls] as short codes:
##   k:<physical keycode>   m:<mouse button>   b:<joypad button>   a:<axis>:<+1/-1>

const CFG := "user://settings.cfg"

## action -> [label, keyboard/mouse codes, controller codes]
const DEFAULTS := {
	"move_up": ["Move forward", ["k:%d" % KEY_W, "k:%d" % KEY_UP], ["a:%d:-1" % JOY_AXIS_LEFT_Y]],
	"move_down": ["Move back", ["k:%d" % KEY_S, "k:%d" % KEY_DOWN], ["a:%d:1" % JOY_AXIS_LEFT_Y]],
	"move_left": ["Move left", ["k:%d" % KEY_A, "k:%d" % KEY_LEFT], ["a:%d:-1" % JOY_AXIS_LEFT_X]],
	"move_right": ["Move right", ["k:%d" % KEY_D, "k:%d" % KEY_RIGHT], ["a:%d:1" % JOY_AXIS_LEFT_X]],
	"jump": ["Jump / boost", ["k:%d" % KEY_SPACE], ["b:%d" % JOY_BUTTON_A]],
	"grab": ["Grab (tap: pick up / place, hold: hang on) / paddle", ["m:%d" % MOUSE_BUTTON_LEFT], ["a:%d:1" % JOY_AXIS_TRIGGER_RIGHT]],
	"slap": ["Slap / throw (hold to throw further) / ram", ["m:%d" % MOUSE_BUTTON_RIGHT], ["b:%d" % JOY_BUTTON_RIGHT_SHOULDER]],
	"use": ["Interact (get in / out, tape...)", ["k:%d" % KEY_E], ["b:%d" % JOY_BUTTON_X]],
	"rotate": ["Turn what you carry", ["k:%d" % KEY_Q], ["a:%d:1" % JOY_AXIS_TRIGGER_LEFT]],
	"sprint": ["Sprint", ["k:%d" % KEY_SHIFT], ["b:%d" % JOY_BUTTON_LEFT_SHOULDER]],
	"reload": ["Reload (shooters; pad: shares X with Interact)", ["k:%d" % KEY_R], ["b:%d" % JOY_BUTTON_X]],
	"crouch": ["Crouch / slide (paintball)", ["k:%d" % KEY_C, "k:%d" % KEY_CTRL], ["b:%d" % JOY_BUTTON_B]],
	"brake": ["Brake / reverse (driving)", [], ["a:%d:1" % JOY_AXIS_TRIGGER_LEFT]],
	"vote": ["Vote for the next game (the yard)", ["k:%d" % KEY_V], ["b:%d" % JOY_BUTTON_Y]],
	"scores": ["How to play / scores (hold)", ["k:%d" % KEY_TAB], ["b:%d" % JOY_BUTTON_BACK]],
	"zoom_in": ["Camera zoom in", ["m:%d" % MOUSE_BUTTON_WHEEL_UP], ["b:%d" % JOY_BUTTON_DPAD_UP]],
	"zoom_out": ["Camera zoom out", ["m:%d" % MOUSE_BUTTON_WHEEL_DOWN], ["b:%d" % JOY_BUTTON_DPAD_DOWN]],
	"look_left": ["Look left", [], ["a:%d:-1" % JOY_AXIS_RIGHT_X]],
	"look_right": ["Look right", [], ["a:%d:1" % JOY_AXIS_RIGHT_X]],
	"look_up": ["Look up", [], ["a:%d:-1" % JOY_AXIS_RIGHT_Y]],
	"look_down": ["Look down", [], ["a:%d:1" % JOY_AXIS_RIGHT_Y]],
	"menu": ["Pause menu", ["k:%d" % KEY_ESCAPE], ["b:%d" % JOY_BUTTON_START]],
	"chat": ["Text chat (Tab: All / Team)", ["k:%d" % KEY_ENTER, "k:%d" % KEY_KP_ENTER], []],
	"chat_team": ["Team chat", ["k:%d" % KEY_Y], []],
	"voice_ptt": ["Push to talk (voice)", ["k:%d" % KEY_T], ["b:%d" % JOY_BUTTON_DPAD_LEFT]],
	"bug_report": ["Report a bug", ["k:%d" % KEY_F8], []],
}
## The old layout's saved bindings (E grab / F slap / Q use) are dropped once: the scheme changed.
const SCHEME := 2
const ORDER := ["move_up", "move_down", "move_left", "move_right", "jump", "grab", "slap", "use", "rotate", "sprint", "reload", "crouch", "brake", "vote", "scores",
	"zoom_in", "zoom_out", "look_left", "look_right", "look_up", "look_down", "menu", "chat", "chat_team", "voice_ptt", "bug_report"]


## Which device the player touched last, so prompts show the right buttons.
static var using_pad := false
## Tower Wars: Warcraft 3 grid hotkeys (a 4x3 command card on QWER / ASDF / ZXCV) instead of 1-=.
## Saved as [controls] ltw_grid; Settings > Controls toggles it.
static var ltw_grid := false


static func set_ltw_grid(on: bool) -> void:
	ltw_grid = on
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	cfg.set_value("controls", "ltw_grid", on)
	cfg.save(CFG)


static func note_event(e: InputEvent) -> void:
	if e is InputEventJoypadButton or (e is InputEventJoypadMotion and absf(e.axis_value) > 0.5):
		using_pad = true
	elif e is InputEventKey or e is InputEventMouseButton or (e is InputEventMouseMotion and e.relative.length() > 4.0):
		using_pad = false


static func setup() -> void:
	if OS.get_cmdline_user_args().has("--pad"):
		using_pad = true   # screenshots/tests: show controller wording without a controller
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	if int(cfg.get_value("controls", "scheme", 1)) != SCHEME:
		if cfg.has_section("controls"):
			cfg.erase_section("controls")
		cfg.set_value("controls", "scheme", SCHEME)
		cfg.save(CFG)
	ltw_grid = bool(cfg.get_value("controls", "ltw_grid", false)) or OS.get_cmdline_user_args().has("--ltw-grid")
	for action in ORDER:
		var kb: Array = cfg.get_value("controls", action + ".kb", DEFAULTS[action][1])
		var pad: Array = cfg.get_value("controls", action + ".pad", DEFAULTS[action][2])
		_apply(action, kb + pad)
	_menu_pad()


## Godot's built-in menu actions have no controller confirm / back: A presses the focused button, B backs out
## (the D-pad / left stick already move the focus). Pad events match any pad slot.
static func _menu_pad() -> void:
	for pair in [["ui_accept", JOY_BUTTON_A], ["ui_cancel", JOY_BUTTON_B]]:
		if not InputMap.has_action(pair[0]):
			continue
		var has := false
		for e in InputMap.action_get_events(pair[0]):
			if e is InputEventJoypadButton and e.button_index == pair[1]:
				has = true
		if not has:
			var e := InputEventJoypadButton.new()
			e.device = -1
			e.button_index = pair[1]
			InputMap.action_add_event(pair[0], e)
	# (the built-in focus / scroll actions: make their pad events match any pad slot too)
	for a in ["ui_up", "ui_down", "ui_left", "ui_right", "ui_page_up", "ui_page_down"]:
		if InputMap.has_action(a):
			for e in InputMap.action_get_events(a):
				if e is InputEventJoypadButton or e is InputEventJoypadMotion:
					e.device = -1


static func _apply(action: String, codes: Array) -> void:
	if InputMap.has_action(action):
		InputMap.erase_action(action)
	InputMap.add_action(action, 0.3)
	for c in codes:
		var e := event_of(str(c))
		if e != null:
			InputMap.action_add_event(action, e)


## Every event matches any device (-1): an event built in code is device 0 by default, so a controller the OS
## lists in another slot (a second pad, Steam's virtual pad, DS4Windows, a wheel or headset registered first)
## showed controller prompts but moved nothing.
static func event_of(code: String) -> InputEvent:
	var e := _event_of(code)
	if e != null:
		e.device = -1
	return e


static func _event_of(code: String) -> InputEvent:
	var p := code.split(":")
	match p[0]:
		"k":
			var e := InputEventKey.new()
			e.physical_keycode = int(p[1])
			return e
		"m":
			var e := InputEventMouseButton.new()
			e.button_index = int(p[1])
			return e
		"b":
			var e := InputEventJoypadButton.new()
			e.button_index = int(p[1])
			return e
		"a":
			var e := InputEventJoypadMotion.new()
			e.axis = int(p[1])
			e.axis_value = float(p[2])
			return e
	return null


## The code for an event the player just pressed (for rebinding), or "" if it isn't bindable.
static func code_of(e: InputEvent) -> String:
	if e is InputEventKey and e.pressed and not e.echo:
		var k: int = e.physical_keycode if e.physical_keycode != 0 else e.keycode
		return "k:%d" % k
	if e is InputEventMouseButton and e.pressed and e.button_index in [MOUSE_BUTTON_LEFT, MOUSE_BUTTON_RIGHT, MOUSE_BUTTON_MIDDLE, MOUSE_BUTTON_XBUTTON1, MOUSE_BUTTON_XBUTTON2, MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		return "m:%d" % e.button_index
	if e is InputEventJoypadButton and e.pressed:
		return "b:%d" % e.button_index
	if e is InputEventJoypadMotion and absf(e.axis_value) > 0.6:
		return "a:%d:%d" % [e.axis, 1 if e.axis_value > 0 else -1]
	return ""


static func is_pad(code: String) -> bool:
	return code.begins_with("b:") or code.begins_with("a:")


static func bindings(action: String) -> Array:
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	return [cfg.get_value("controls", action + ".kb", DEFAULTS[action][1]), cfg.get_value("controls", action + ".pad", DEFAULTS[action][2])]


static func rebind(action: String, code: String) -> void:
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	cfg.set_value("controls", action + (".pad" if is_pad(code) else ".kb"), [code])
	cfg.save(CFG)
	setup()


static func reset() -> void:
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	if cfg.has_section("controls"):
		cfg.erase_section("controls")
	cfg.set_value("controls", "scheme", SCHEME)
	cfg.save(CFG)
	setup()


const PAD_NAMES := {JOY_BUTTON_A: "A", JOY_BUTTON_B: "B", JOY_BUTTON_X: "X", JOY_BUTTON_Y: "Y",
	JOY_BUTTON_LEFT_SHOULDER: "LB", JOY_BUTTON_RIGHT_SHOULDER: "RB", JOY_BUTTON_BACK: "Back",
	JOY_BUTTON_START: "Start", JOY_BUTTON_LEFT_STICK: "L-stick click", JOY_BUTTON_RIGHT_STICK: "R-stick click",
	JOY_BUTTON_DPAD_UP: "D-pad up", JOY_BUTTON_DPAD_DOWN: "D-pad down", JOY_BUTTON_DPAD_LEFT: "D-pad left",
	JOY_BUTTON_DPAD_RIGHT: "D-pad right", JOY_BUTTON_GUIDE: "Guide"}


static func describe(code: String) -> String:
	var p := code.split(":")
	match p[0]:
		"k":
			var s := OS.get_keycode_string(int(p[1]))
			return s if s != "" else "Key %s" % p[1]
		"m":
			return {MOUSE_BUTTON_LEFT: "Left click", MOUSE_BUTTON_RIGHT: "Right click", MOUSE_BUTTON_MIDDLE: "Middle click",
				MOUSE_BUTTON_XBUTTON1: "Mouse 4", MOUSE_BUTTON_XBUTTON2: "Mouse 5", MOUSE_BUTTON_WHEEL_UP: "Wheel up",
				MOUSE_BUTTON_WHEEL_DOWN: "Wheel down"}.get(int(p[1]), "Mouse %s" % p[1])
		"b":
			return PAD_NAMES.get(int(p[1]), "Button %s" % p[1])
		"a":
			var ax := int(p[1])
			var pos := float(p[2]) > 0
			match ax:
				JOY_AXIS_LEFT_X:
					return "L-stick right" if pos else "L-stick left"
				JOY_AXIS_LEFT_Y:
					return "L-stick down" if pos else "L-stick up"
				JOY_AXIS_RIGHT_X:
					return "R-stick right" if pos else "R-stick left"
				JOY_AXIS_RIGHT_Y:
					return "R-stick down" if pos else "R-stick up"
				JOY_AXIS_TRIGGER_LEFT:
					return "LT"
				JOY_AXIS_TRIGGER_RIGHT:
					return "RT"
			return "Axis %d%s" % [ax, "+" if pos else "-"]
	return code


## "E / Shift / Left mouse" style text for an action (keyboard first).
static func text_for(action: String, pad := false) -> String:
	var b := bindings(action)
	var parts: Array = []
	if (b[1] if pad else b[0]).is_empty():
		return "-"
	for c in (b[1] if pad else b[0]):
		parts.append(describe(str(c)))
	return " / ".join(PackedStringArray(parts))
