extends RefCounted
## The bet keypad on a machine, built from machine buttons (buttons.gd): 1-9, C, 0, 000 in a 4 x 3 grid, an
## LED display with the table's MIN / MAX, and the yellow presets MIN, 1/4, 1/2 and ALL.
## The pending bet lives on the server, per player per keypad (pend), and is mirrored to that player only
## (their LED shows their own number; everyone else's LED shows theirs). Typing a digit appends it (capped
## at the table's MAX), 000 multiplies by 1,000 (capped), C clears; MIN sets the table minimum, 1/4 and 1/2
## take that share of your chips or the table max (whichever is smaller, never under MIN), ALL is your chips
## capped at MAX (the first digit after a preset, a spin or a deal starts a new number). Below MIN or above your chips the LED says "Invalid" in red, and the machine won't take it.
## The table decides what the bet is for: kp.value(pid) and kp.ok(pid, chips) when its PLAY / SPIN is pressed.
## No words on the player's screen: messages ("NOT ENOUGH CHIPS", "WIN 50": what it paid) flash on this LED (flash()), or
## the table sets a standing line (status, client) like "YOUR TURN".
##
##   var kp := Keypad.new(btn, table, "m3.", 10, 100, 25)
##   kp.build_keys(root, top_left_key, across, down, normal)      # then build_led() and build_presets()
##   (server) if kp.handles(bid): kp.on_key(pid, bid, chips(pid))

const Chips = preload("res://scripts/lobby/casino/chips.gd")
const KEYS := [["1", "k1"], ["2", "k2"], ["3", "k3"], ["4", "k4"], ["5", "k5"], ["6", "k6"], ["7", "k7"], ["8", "k8"], ["9", "k9"],
	["C", "kC"], ["0", "k0"], ["000", "k000"]]
const PRESETS := [["MIN", "pMIN", "MIN BET"], ["1/4", "pQ", "1/4 BET"], ["1/2", "pH", "1/2 BET"], ["ALL", "pALL", "ALL IN"]]
const KEY_COL := Color(0.96, 0.93, 0.86)
const CLEAR_COL := Color(0.92, 0.2, 0.18)
const PRESET_COL := Color(1.0, 0.76, 0.12)

var btn                        # the Buttons node
var h                          # the table
var pre := ""                  # button id prefix ("m3." = slot machine 3)
var mn := 1
var mx := 100
var dflt := 25
var pend := {}                 # server: pid -> pending bet
var typing := {}               # server: pid -> true while they're typing a number (digits append)
var shown := -1                # client: my pending bet (-1 = not set yet: the default)
var status := ""               # client: a standing line the table puts on the LED instead of the bet ("" = the bet)
var status_col := Color(1, 0.85, 0.3)
var _msg := ""                 # client: a flashed message, until _msg_until
var _msg_col := Color.WHITE
var _msg_until := 0
var led: Label3D = null
var lim: Label3D = null
var _last := ""


func _init(b, table, prefix: String, lo: int, hi: int, start: int) -> void:
	btn = b
	h = table
	pre = prefix
	mn = lo
	mx = hi
	dflt = start
	btn.keypads[key()] = self


func key() -> String:
	return str(h.id) + "|" + pre


func handles(bid: String) -> bool:
	if not bid.begins_with(pre):
		return false
	var k := bid.substr(pre.length())
	return _IDS.has(k)


static var _IDS: Dictionary = (func() -> Dictionary:
	var d := {}
	for e in KEYS + PRESETS:
		d[e[1]] = true
	return d).call()


# ------------------------------------------------------------------ the rules (pure)

static func apply(v: int, k: String, lo: int, hi: int, chips: int) -> int:
	var top := mini(chips, hi)
	match k:
		"kC":
			return 0
		"k000":
			return mini(v * 1000, hi)
		"pMIN":
			return lo
		"pQ":
			return clampi(top / 4, lo, hi)
		"pH":
			return clampi(top / 2, lo, hi)
		"pALL":
			return clampi(top, 0, hi)
	if k.begins_with("k") and k.substr(1).is_valid_int():
		return mini(v * 10 + int(k.substr(1)), hi)
	return v


static func valid(v: int, lo: int, hi: int, chips: int) -> bool:
	return v >= lo and v <= hi and v <= chips


# ------------------------------------------------------------------ server

func value(pid: int) -> int:
	return int(pend.get(pid, dflt))


func ok(pid: int, chips: int) -> bool:
	return valid(value(pid), mn, mx, chips)


func on_key(pid: int, bid: String, chips: int) -> void:
	var k := bid.substr(pre.length())
	var v := value(pid)
	if k.begins_with("k") and k != "kC" and not typing.has(pid):
		v = 0   # (the first digit starts a new number: the shown bet isn't typed onto)
	pend[pid] = apply(v, k, mn, mx, chips)
	if k.begins_with("k"):
		typing[pid] = true
	else:
		typing.erase(pid)
	btn.mirror(pid, self)


## The bet was used (a spin, a deal): the next digit typed starts a new number.
func used(pid: int) -> void:
	typing.erase(pid)


## A message on this player's LED for a moment ("NOT ENOUGH CHIPS", "WIN 250").
func flash(pid: int, text: String, col := Color(1, 0.35, 0.3), secs := 1.8) -> void:
	btn.to_peer(pid, "_c_flash", [key(), text, col, secs])


# ------------------------------------------------------------------ building (every peer: the keys are pickable on the server too)

## The 4 x 3 grid. o: the top-left key's centre (parent space); across: to the right; down: toward the player
## (rows); normal: out of the face. key: key size, pitch: centre to centre.
func build_keys(parent: Node3D, o: Vector3, across: Vector3, down: Vector3, normal: Vector3, ksize := 0.07, pitch := 0.082) -> void:
	var B = btn
	for i in KEYS.size():
		var pos := o + across * (i % 3) * pitch + down * (i / 3) * pitch
		var g: String = KEYS[i][0]
		var c := CLEAR_COL if g == "C" else KEY_COL
		btn.add(h, pre + KEYS[i][1], parent, B.face(pos, normal, -down), {"glyph": g, "color": c, "size": Vector3(ksize, ksize * 0.4, ksize),
			"label": "CLEAR" if g == "C" else "KEY " + g, "glyph_h": ksize * (0.36 if g == "000" else 0.55)})


## The presets in a column (o: the top one's centre).
func build_presets(parent: Node3D, o: Vector3, across: Vector3, down: Vector3, normal: Vector3, ksize := 0.07, pitch := 0.082) -> void:
	var B = btn
	for i in PRESETS.size():
		var pos := o + down * i * pitch
		btn.add(h, pre + PRESETS[i][1], parent, B.face(pos, normal, -down), {"glyph": PRESETS[i][0], "color": PRESET_COL,
			"size": Vector3(ksize * 1.25, ksize * 0.4, ksize), "label": PRESETS[i][2], "glyph_h": ksize * 0.38})


## The LED: a dark screen (w x hgt metres, centre c) with the bet in big green digits and MIN / MAX above it.
## up: the screen's up, on its face.
var _lim_box := Vector2(0.2, 0.13)


## The small line over the LED's number (the bet range, or a table's own caption), as big as fits.
func lim_text(t: String) -> void:
	if lim == null:
		return
	lim.text = t
	lim.pixel_size = minf(_lim_box.y * 0.19, _lim_box.x * 0.9 / (maxi(t.length(), 4) * 0.6)) / 40.0


func build_led(parent: Node3D, c: Vector3, up: Vector3, normal: Vector3, w := 0.2, hgt := 0.13) -> void:
	if Net.dedicated:
		return
	var B = btn
	var xf: Transform3D = B.face(c, normal, up)
	var scr := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(w, 0.012, hgt)
	scr.mesh = bm
	var sm := StandardMaterial3D.new()
	sm.albedo_color = Color(0.03, 0.05, 0.04)
	sm.roughness = 0.25
	scr.material_override = sm
	scr.transform = xf * Transform3D(Basis(), Vector3(0, 0.006, 0))
	parent.add_child(scr)
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))   # (a label lying on the face)
	lim = Label3D.new()
	lim.font_size = 40
	_lim_box = Vector2(w, hgt)
	lim_text("BET %s-%s" % [Chips.fmt(mn), Chips.fmt(mx)])   # (2026-12-03: was "MIN 10   MAX 100", too small to read at the machine)
	lim.outline_size = 0
	lim.double_sided = false
	lim.modulate = Color(0.55, 1.0, 0.65, 0.85)
	lim.render_priority = 2
	lim.alpha_cut = Label3D.ALPHA_CUT_DISCARD   # (a blended label's empty quad hid the number under it)
	lim.transform = xf * Transform3D(lb, Vector3(0, 0.016, -hgt * 0.32))
	parent.add_child(lim)
	led = Label3D.new()
	led.font_size = 64
	led.pixel_size = hgt * 0.42 / 64.0
	led.outline_size = 0
	led.render_priority = 2
	led.alpha_cut = Label3D.ALPHA_CUT_DISCARD
	led.double_sided = false
	led.width = 4000
	led.transform = xf * Transform3D(lb, Vector3(0, 0.016, hgt * 0.12))
	parent.add_child(led)
	_fit = w * 0.9
	redraw(0)


var _fit := 0.2


# ------------------------------------------------------------------ client

func _flash_now(text: String, col: Color, secs: float) -> void:
	_msg = text
	_msg_col = col
	_msg_until = Time.get_ticks_msec() + int(secs * 1000.0)


## The LED (5 times a second from buttons.gd, and whenever my bet changes).
func redraw(chips: int) -> void:
	if led == null:
		return
	var txt := ""
	var col := Color(0.4, 1.0, 0.5)
	if _msg != "" and Time.get_ticks_msec() < _msg_until:
		txt = _msg
		col = _msg_col
	elif status != "":
		txt = status
		col = status_col
	else:
		var v := shown if shown >= 0 else dflt
		if v == 0:
			txt = "0"
			col = Color(0.3, 0.6, 0.35)
		elif valid(v, mn, mx, chips):
			txt = Chips.fmt(v)
		else:
			txt = "Invalid"
			col = Color(1, 0.3, 0.25)
	var k := txt + col.to_html()
	if k == _last:
		return
	_last = k
	led.text = txt
	led.modulate = col
	# long words shrink to fit the screen
	var em := 0.6 * led.pixel_size * 64.0
	var longest := 0
	for ln in txt.split("\n"):
		longest = maxi(longest, ln.length())
	var lines := txt.count("\n") + 1
	led.scale = Vector3.ONE * minf(minf(1.0, _fit / maxf(0.001, longest * em)), 1.6 / lines)
