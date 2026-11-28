extends RefCounted
## The input map, built in code. Players can rebind each action (Settings > Controls); their choices
## live in user://settings.cfg [controls] as short codes:
##   k:<physical keycode>   m:<mouse button>   b:<joypad button>   a:<axis>:<+1/-1>

const CFG := "user://settings.cfg"

## action -> [label, keyboard/mouse codes, controller codes]
const DEFAULTS := {
	"move_up": ["Move up", ["k:%d" % KEY_W, "k:%d" % KEY_UP], ["a:%d:-1" % JOY_AXIS_LEFT_Y]],
	"move_down": ["Move down", ["k:%d" % KEY_S, "k:%d" % KEY_DOWN], ["a:%d:1" % JOY_AXIS_LEFT_Y]],
	"move_left": ["Move left", ["k:%d" % KEY_A, "k:%d" % KEY_LEFT], ["a:%d:-1" % JOY_AXIS_LEFT_X]],
	"move_right": ["Move right", ["k:%d" % KEY_D, "k:%d" % KEY_RIGHT], ["a:%d:1" % JOY_AXIS_LEFT_X]],
	"jump": ["Jump", ["k:%d" % KEY_SPACE], ["b:%d" % JOY_BUTTON_A]],
	"grab": ["Grab (hold)", ["k:%d" % KEY_E, "k:%d" % KEY_SHIFT, "m:%d" % MOUSE_BUTTON_LEFT], ["b:%d" % JOY_BUTTON_RIGHT_SHOULDER, "a:%d:1" % JOY_AXIS_TRIGGER_RIGHT]],
	"slap": ["Slap / throw", ["k:%d" % KEY_F, "m:%d" % MOUSE_BUTTON_RIGHT], ["b:%d" % JOY_BUTTON_X, "a:%d:1" % JOY_AXIS_TRIGGER_LEFT]],
	"use": ["Use / tape / vehicles", ["k:%d" % KEY_Q], ["b:%d" % JOY_BUTTON_Y]],
	"menu": ["Pause menu", ["k:%d" % KEY_ESCAPE], ["b:%d" % JOY_BUTTON_START]],
}
const ORDER := ["move_up", "move_down", "move_left", "move_right", "jump", "grab", "slap", "use", "menu"]


static func setup() -> void:
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	for action in ORDER:
		var kb: Array = cfg.get_value("controls", action + ".kb", DEFAULTS[action][1])
		var pad: Array = cfg.get_value("controls", action + ".pad", DEFAULTS[action][2])
		_apply(action, kb + pad)


static func _apply(action: String, codes: Array) -> void:
	if InputMap.has_action(action):
		InputMap.erase_action(action)
	InputMap.add_action(action, 0.3)
	for c in codes:
		var e := event_of(str(c))
		if e != null:
			InputMap.action_add_event(action, e)


static func event_of(code: String) -> InputEvent:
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
	if e is InputEventMouseButton and e.pressed and e.button_index in [MOUSE_BUTTON_LEFT, MOUSE_BUTTON_RIGHT, MOUSE_BUTTON_MIDDLE, MOUSE_BUTTON_XBUTTON1, MOUSE_BUTTON_XBUTTON2]:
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
			return {MOUSE_BUTTON_LEFT: "Left mouse", MOUSE_BUTTON_RIGHT: "Right mouse", MOUSE_BUTTON_MIDDLE: "Middle mouse",
				MOUSE_BUTTON_XBUTTON1: "Mouse 4", MOUSE_BUTTON_XBUTTON2: "Mouse 5"}.get(int(p[1]), "Mouse %s" % p[1])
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
	for c in (b[1] if pad else b[0]):
		parts.append(describe(str(c)))
	return " / ".join(PackedStringArray(parts))
