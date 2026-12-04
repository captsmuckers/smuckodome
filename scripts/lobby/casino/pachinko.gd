extends "res://scripts/lobby/casino/table.gd"
## PEGGY'S PACHINKO (casino.md 3.6): 3 tall upright cabinets at the north end of the slot row, played
## with real little steel balls (the Peg Drop, pegdrop.gd, drops a big bowling ball the same way).
## Each cabinet has a control deck under the glass (machine buttons, casino/buttons.gd; 2026-11-29, the
## owner: "interactive buttons", no stepping up to a spot): a keypad for how many balls a FIRE loads (1 to
## 40; a ball is 1 chip) with its LED, FIRE (press: that many balls shoot one every 0.5 s; hold {use} on it:
## it keeps firing), the launch knob as POWER - / POWER + (the power and FEVER / TILT on the second LED) and
## NUDGE. Your first press takes the cabinet; walking away frees it (and empties its tray). A ball shoots up
## the rail on the left, over the top, and rattles down through the brass pins. Side TULIPS pay 5 balls; the
## centre START pocket opens FEVER: 15 s where the tulips stay wide open and every catch pays 15. NUDGE
## shakes your cabinet (3 nudges in 10 s = TILT: lights out, 10 s lockout, a sad trombone). About 92% back
## at a good knob setting.
##
## The balls: a small deterministic 2D sim on the board plane (pins as circles, gravity, bounces; sim()),
## the same code on every peer. The server picks each ball's pocket with its own RNG (drop(): the odds
## the casino_odds lab checks, the knob shifts them), then picks a launch from a cache of simulated
## launches that really end in that pocket, and sends that launch as ONE packed int per ball; every
## client runs the same sim and watches the ball bounce into that pocket. The chips are paid when the
## ball lands. No ball positions are synced, no Jolt bodies. Nobody can touch someone else's cabinet.

const N := 3
const FIRE := 0.5
const P_TULIP := 0.185       # at the sweet spot
const P_START := 0.012
const P_FEVER := 0.06        # a catch in FEVER (tulips wide open)
const TULIP_PAY := 5
const FEVER_PAY := 15
const FEVER_TIME := 15.0
const SWEET := 0.68
const TILT_SLAPS := 3
const TILT_TIME := 10.0
const BALLS_MAX := 40        # the keypad: balls a FIRE loads
const BALLS_START := 10
const POWER_STEP := 0.05

# ---- the board (cabinet space: the glass faces +X; u = along the board (cabinet z), v = height)
const BOARD_X := 0.37        # the plane the balls roll on
const BALL_R := 0.032        # a big steel ball, so it reads from the camera
const PIN_R := 0.011
const WALL_U := 0.47
const ENTRY_V := 2.2
const OUT_V := 0.7
const G := 3.0               # the board leans back: gravity along it is gentle
const REST := 0.45
const SIM_DT := 1.0 / 120.0
const SAMPLE := 4            # a path point every 4 sim steps (30 a second)
const MAX_T := 8.0
const LAUNCH_T := 0.4        # up the rail and over the top (drawn, not simulated)
const CATCH_W := 0.034
const TULIPS := [Vector2(-0.27, 1.0), Vector2(0.27, 1.0)]
const START := Vector2(0.0, 0.86)
const BINS := 10             # launch-knob bins in the launch cache
const POCKET_CODE := {"out": 0, "tulip": 1, "start": 2, "fever": 1}

var fx_batch := 1.5          # results: one pop-up per 1.5 s of balls (casino.gd _flush_results), not one per ball
var cabs: Array = []         # {"pid" (owner), "power", "fire", "fever", "tilt", "slaps": [times], "scatter", "queue"}
var kps: Array = []          # every peer: each cabinet's ball keypad
var leds: Array = []         # each cabinet's power LED (a display-only keypad)
var _rng := RandomNumberGenerator.new()
var _now := 0.0
var _out: Array = []         # packed balls to send
var _send_t := 0.0
var flying: Array = []       # server: balls in the air {"cab", "pid", "pay", "r", "land"}
var cache := []              # server: per knob bin {"out": [[lu, lv, seed, t]], "tulip": [...], "start": [...]}
var _warm := 0
var st := {"balls": 0, "tulips": 0, "starts": 0, "fever_catches": 0, "tilts": 0, "landed": 0, "sims": 0, "misfit": 0}

# client
var _balls: Array = []       # {"cab", "path": PackedVector2Array, "end", "t", "pocket"}
var _mm: MultiMeshInstance3D = null
var _cab_l: Array = []
var _cab_root: Array = []    # the cabinet visuals (nudges shake them)
var _tulip_m: Array = []     # per cabinet: the tulip glow meshes (FEVER lights them up)
var _shake := [0.0, 0.0, 0.0]
var cs := {}
var _cl_drawn: Array = []
var drawn_max := 0           # labs: most balls drawn at once
var client_misfits := 0      # labs: balls whose client sim ended somewhere else than the server said


func _init() -> void:
	id = "pachinko"
	steps = [1]
	limit = BALLS_MAX


static func cab_pos(i: int) -> Vector3:
	return L.at(Vector3(L.SLOT_X - 0.2, 0, L.PACH_Z[i]))


## Where you stand to play cabinet i (in front of its control deck).
static func spot(i: int) -> Vector3:
	return cab_pos(i) + Vector3(1.4, 0, 0)


## A point on cabinet i's board (u along it, v up) in world space.
static func board_point(i: int, uv: Vector2, out := 0.0) -> Vector3:
	return cab_pos(i) + Vector3(BOARD_X + BALL_R + out, uv.y, uv.x)


func cab_at(pos: Vector3) -> int:
	for i in N:
		var d := pos - spot(i)
		if absf(d.x) < 0.5 and absf(d.z) < 0.6 and d.y < 2.0:
			return i
	return -1


# ------------------------------------------------------------------ the control deck (under the glass, facing +X)
const DECK := Vector3(0.62, 0.74, 0.0)   # cabinet space: the deck's centre
const DECK_TILT := 40.0
const DECK_W := 1.2
const DECK_D := 0.4


static func deck_n() -> Vector3:
	return Vector3(sin(deg_to_rad(DECK_TILT)), cos(deg_to_rad(DECK_TILT)), 0)


static func deck_d() -> Vector3:   # along the deck, toward the player
	return Vector3(cos(deg_to_rad(DECK_TILT)), -sin(deg_to_rad(DECK_TILT)), 0)


## A point on cabinet i's deck (world space): u toward the player, a across (+ = the player's right = -Z).
static func on_deck(i: int, u: float, a: float) -> Vector3:
	return cab_pos(i) + DECK + deck_d() * u + Vector3(0, 0, -a)


static func deck_c(i: int) -> Vector3:
	return cab_pos(i) + DECK


## Button ids: "c<i>.<key>" (the ball keypad), "c<i>.fire", "c<i>.pm" / "c<i>.pp" (power), "c<i>.nudge".
static func _split(bid: String) -> Array:
	var dot := bid.find(".")
	if not bid.begins_with("c") or dot < 2 or not bid.substr(1, dot - 1).is_valid_int():
		return [-1, ""]
	return [int(bid.substr(1, dot - 1)), bid.substr(dot + 1)]


func _deck(i: int) -> void:
	var n := deck_n()
	var d := deck_d()
	var across := Vector3(0, 0, -1)
	var pre := "c%d." % i
	Build.collider(self, Vector3(0.42, 0.62, DECK_W), cab_pos(i) + Vector3(0.6, 0.31, 0))
	var kp := Keypad.new(btn, self, pre, 1, BALLS_MAX, BALLS_START)
	kps.append(kp)
	kp.build_keys(self, on_deck(i, -0.111, -0.55) + n * 0.002, across, d, n, 0.062, 0.074)
	kp.build_presets(self, on_deck(i, -0.111, -0.315), across, d, n, 0.06, 0.074)
	kp.build_led(self, on_deck(i, -0.085, -0.155) + n * 0.001, -d, n, 0.15, 0.12)
	if kp.lim != null:
		kp.lim_text("BALLS A FIRE (1 CHIP EACH)")
	var lk := Keypad.new(btn, self, pre + "t.", 0, 0, 0)
	leds.append(lk)
	lk.build_led(self, on_deck(i, 0.08, -0.155) + n * 0.001, -d, n, 0.15, 0.12)
	if lk.lim != null:
		lk.lim_text("LAUNCH KNOB")
	btn.add(self, pre + "pm", self, Buttons.face(on_deck(i, -0.075, 0.025), n, -d), {"glyph": "-", "label": "POWER -",
		"color": Color(0.35, 0.6, 1.0), "size": Vector3(0.1, 0.04, 0.08), "glyph_h": 0.07})
	btn.add(self, pre + "pp", self, Buttons.face(on_deck(i, -0.075, 0.14), n, -d), {"glyph": "+", "label": "POWER +",
		"color": Color(0.35, 0.6, 1.0), "size": Vector3(0.1, 0.04, 0.08), "glyph_h": 0.07})
	btn.add(self, pre + "nudge", self, Buttons.face(on_deck(i, 0.08, 0.083), n, -d), {"glyph": "NUDGE", "label": "NUDGE (3 = TILT)",
		"color": Color(1.0, 0.6, 0.15), "size": Vector3(0.22, 0.04, 0.08), "glyph_h": 0.034})
	btn.add(self, pre + "fire", self, Buttons.face(on_deck(i, 0.0, 0.37), n, -d), {"glyph": "FIRE", "label": "FIRE (HOLD TO KEEP FIRING)",
		"color": Color(1.0, 0.25, 0.3), "size": Vector3(0.21, 0.06, 0.21), "glyph_h": 0.06, "round": true})
	if Net.dedicated:
		return
	var col: Color = [Color(1, 0.5, 0.7), Color(0.5, 0.8, 1), Color(1, 0.85, 0.4)][i]
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(DECK_W, 0.05, DECK_D)
	top.mesh = bm
	top.material_override = Build.mat(col.darkened(0.55))
	top.transform = Buttons.face(deck_c(i) - n * 0.025, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(DECK_W + 0.02, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_deck(i, DECK_D * 0.5, 0.0) - n * 0.012, n, -d)
	add_child(trim)
	Build.box(self, Vector3(0.38, 0.6, DECK_W - 0.04), cab_pos(i) + Vector3(0.58, 0.3, 0), col.darkened(0.4), Vector3.ZERO, false)
	var pw := Label3D.new()
	pw.text = "POWER"
	pw.font_size = 40
	pw.pixel_size = 0.02 / 40.0
	pw.modulate = Color(0.6, 0.8, 1.0)
	pw.outline_size = 6
	pw.outline_modulate = Color(0.05, 0.05, 0.1)
	pw.double_sided = false
	pw.transform = Buttons.face(on_deck(i, -0.14, 0.083) + n * 0.003, n, -d) * Transform3D(Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0)), Vector3.ZERO)
	add_child(pw)






## How good the knob setting is (1 at the sweet spot, 0.6 at the ends).
static func knob(power: float) -> float:
	return clampf(1.0 - absf(power - SWEET) * 0.9, 0.55, 1.0)


## Where one ball ends up: "out", "tulip", "start" (or "fever" = a catch during FEVER).
func drop(power: float, fever: bool) -> String:
	var q := knob(power)
	var r := _rng.randf()
	if fever:
		return "fever" if r < P_FEVER * (0.8 + 0.2 * q) else "out"
	if r < P_START * q:
		return "start"
	if r < P_START * q + P_TULIP * q:
		return "tulip"
	return "out"


# ------------------------------------------------------------------ the ball sim (every peer, deterministic)

static var _pins_c: Array = []       # [Vector2]
static var _rows_c: Array = []       # [[row v, [pin indices]]]
static var _guards_c: Array = []     # pin indices of the pocket petals (always checked)


## The brass pins: 13 staggered rows, the pocket mouths left open, two petals beside every pocket.
static func pins() -> Array:
	if not _pins_c.is_empty():
		return _pins_c
	var mouths: Array = TULIPS + [START]
	for r in 13:
		var v := 2.08 - r * 0.085
		var row: Array = []
		var u := -0.30 if r % 2 == 0 else -0.36   # (no pin closer than a ball to the side walls: nothing wedges)
		while u <= 0.3601:
			var open := false
			for mo in mouths:
				if absf(u - (mo as Vector2).x) < 0.05 and v - (mo as Vector2).y < 0.1 and v > (mo as Vector2).y:
					open = true
			if not open:
				row.append(_pins_c.size())
				_pins_c.append(Vector2(u, v))
			u += 0.12
		_rows_c.append([v, row])
	for mo in mouths:
		for s in [-1.0, 1.0]:
			_guards_c.append(_pins_c.size())
			_pins_c.append((mo as Vector2) + Vector2(s * 0.052, 0.022))
	return _pins_c


static func _lcg(s: int) -> int:
	return (s * 1103515245 + 12345) & 0x7fffffff


## One ball: launched over the top at lu (0..1023 across the board), sideways speed lv (0..255), with
## seed (0..65535) for the little rattles. Returns {"pocket": "out"/"tulip"/"start", "t": seconds from
## the top to the pocket, "path": PackedVector2Array at 30 a second (if want_path), "end": Vector2}.
static func sim(lu: int, lv: int, seed_v: int, want_path := true) -> Dictionary:
	var pl := pins()
	var u := -0.40 + float(lu) / 1023.0 * 0.80
	var v := ENTRY_V
	var vu := (float(lv) / 255.0 - 0.5) * 0.5
	var vv := -0.15
	var rs := seed_v + 7
	var path := PackedVector2Array()
	var t := 0.0
	var slow := 0.0
	var n := 0
	var rr := BALL_R + PIN_R
	var pocket := "out"
	while t < MAX_T:
		var pv := v
		vv -= G * SIM_DT
		u += vu * SIM_DT
		v += vv * SIM_DT
		if u < -WALL_U + BALL_R:
			u = -WALL_U + BALL_R
			vu = absf(vu) * 0.5
		elif u > WALL_U - BALL_R:
			u = WALL_U - BALL_R
			vu = -absf(vu) * 0.5
		var near: Array = []
		for row in _rows_c:
			if absf(float(row[0]) - v) < rr:
				near.append_array(row[1])
		near.append_array(_guards_c)
		for k in near:
			var p: Vector2 = pl[k]
			var dx := u - p.x
			if absf(dx) >= rr:
				continue
			var dy := v - p.y
			var d2 := dx * dx + dy * dy
			if d2 >= rr * rr or d2 < 1e-10:
				continue
			var d := sqrt(d2)
			var nx := dx / d
			var ny := dy / d
			u = p.x + nx * rr
			v = p.y + ny * rr
			var vn := vu * nx + vv * ny
			if vn < 0.0:
				vu -= (1.0 + REST) * vn * nx
				vv -= (1.0 + REST) * vn * ny
				vu *= 0.93
				vv *= 0.93
				rs = _lcg(rs)
				vu += (float(rs % 1000) / 1000.0 - 0.5) * 0.06
		var caught := ""
		for k in TULIPS.size():
			var tp: Vector2 = TULIPS[k]
			if absf(u - tp.x) < CATCH_W and pv > tp.y and v <= tp.y:
				caught = "tulip"
		if absf(u - START.x) < CATCH_W and pv > START.y and v <= START.y:
			caught = "start"
		t += SIM_DT
		n += 1
		if want_path and n % SAMPLE == 0:
			path.append(Vector2(u, v))
		if caught != "":
			pocket = caught
			break
		if v < OUT_V:
			break
		if vu * vu + vv * vv < 0.0025:
			slow += SIM_DT
			if slow > 0.3:   # resting on a pin: a nudge (never stuck)
				slow = 0.0
				rs = _lcg(rs)
				vu = (float(rs % 1000) / 1000.0 - 0.5) * 0.6
				vv = 0.15
		else:
			slow = 0.0
	if want_path:
		path.append(Vector2(u, v))
	return {"pocket": pocket, "t": t, "path": path, "end": Vector2(u, v)}


## One ball as one int: cabinet, pocket, the launch (lu, lv, seed) and how long ago it was fired.
static func pack(cab: int, pocket: int, lu: int, lv: int, seed_v: int, age: float) -> int:
	return cab | (pocket << 2) | (lu << 4) | (lv << 14) | (seed_v << 22) | (clampi(int(age * 20.0), 0, 31) << 38)


static func unpack(code: int) -> Array:
	return [code & 3, (code >> 2) & 3, (code >> 4) & 1023, (code >> 14) & 255, (code >> 22) & 65535, float((code >> 38) & 31) / 20.0]


## Server: simulate one random launch in knob bin b and file it under the pocket it really ends in.
func _warm_one(b: int) -> void:
	var lu := clampi(int((b + _rng.randf()) / BINS * 1023.0), 0, 1023)
	var lv := _rng.randi() % 256
	var sd := _rng.randi() % 65536
	var r := sim(lu, lv, sd, false)
	st.sims += 1
	var lst: Array = cache[b][r.pocket]
	if lst.size() < 24 and float(r.t) < 4.0:   # (only the lively ones: no ball dawdling for 6 s)
		lst.append([lu, lv, sd, float(r.t)])


func _cache_ready(b: int) -> bool:
	return (cache[b].tulip as Array).size() >= 4 and (cache[b].start as Array).size() >= 2 and (cache[b].out as Array).size() >= 4


## A launch from knob bin b (or the nearest bin that has one) that ends in `kind`, or [] if none yet.
func _launch_for(b: int, kind: String) -> Array:
	for tries in 4:
		if not (cache[b][kind] as Array).is_empty():
			break
		_warm_one(b)   # (still warming up: try a few right now)
	for dist in BINS:
		for bb in [b - dist, b + dist]:
			if bb >= 0 and bb < BINS and not (cache[bb][kind] as Array).is_empty():
				var lst: Array = cache[bb][kind]
				return lst[_rng.randi() % lst.size()]
	return []


# ------------------------------------------------------------------ build

func build() -> void:
	pins()
	for i in N:
		cabs.append({"pid": 0, "power": 0.5, "fire": 0.0, "fever": 0.0, "tilt": 0.0, "slaps": [], "scatter": 0})
		Build.collider(self, Vector3(0.7, 2.6, 1.3), cab_pos(i) + Vector3(0, 1.3, 0))
		_cab_root.append(L.visual(self, "pachinko", Transform3D(Basis(), cab_pos(i)), _look.bind(i)))
		cabs[i]["queue"] = 0
		_deck(i)
		if not Net.dedicated:
			var l := Build.label(self, "", cab_pos(i) + Vector3(0.4, 2.45, 0), 24, Color(1, 0.9, 0.5), false)
			l.rotation_degrees.y = 90
			l.pixel_size = 0.004
			_cab_l.append(l)
	if not Net.dedicated:
		_mm = MultiMeshInstance3D.new()
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		var sm := SphereMesh.new()
		sm.radius = BALL_R
		sm.height = BALL_R * 2.0
		sm.radial_segments = 12
		sm.rings = 6
		mm.mesh = sm
		mm.instance_count = 64
		mm.visible_instance_count = 0
		_mm.multimesh = mm
		var steel := StandardMaterial3D.new()
		steel.albedo_color = Color(0.86, 0.87, 0.92)
		steel.metallic = 0.9
		steel.roughness = 0.2
		steel.emission_enabled = true   # (a little self-light so they read in the dim casino)
		steel.emission = Color(0.35, 0.35, 0.4)
		_mm.material_override = steel
		_mm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(_mm)


## Placeholder cabinet (Layout.MODELS["pachinko"]): origin on the floor, glass facing +X. The ball board
## is the plane x = BOARD_X, 0.7..2.3 m up, 0.94 m wide; the pins, pockets and rail are drawn from the
## same numbers the sim uses.
func _look(root: Node3D, i: int) -> void:
	var col: Color = [Color(1, 0.5, 0.7), Color(0.5, 0.8, 1), Color(1, 0.85, 0.4)][i]
	Build.box(root, Vector3(0.7, 2.6, 1.3), Vector3(0, 1.3, 0), col.darkened(0.3), Vector3.ZERO, false)
	Build.box(root, Vector3(0.03, 1.72, 1.0), Vector3(BOARD_X - 0.03, 1.5, 0), Color(0.97, 0.95, 0.9), Vector3.ZERO, false)   # the board
	Build.box(root, Vector3(0.12, 0.3, 1.2), Vector3(0.38, 0.5, 0), col.darkened(0.45), Vector3.ZERO, false)   # the ball tray
	Build.box(root, Vector3(0.12, 0.22, 1.2), Vector3(0.38, 2.45, 0), col.darkened(0.45), Vector3.ZERO, false)  # the header
	for s in [-1.0, 1.0]:   # side rails (the walls the sim bounces off)
		Build.box(root, Vector3(0.09, 1.72, 0.03), Vector3(BOARD_X + 0.03, 1.5, s * (WALL_U + 0.015)), L.BRASS, Vector3.ZERO, false)
	# The launch rail up the left side and round the top
	for k in 9:
		var a := PI * float(k) / 8.0
		var p := Vector2(-0.2 + -0.26 * cos(a), ENTRY_V + 0.03 + 0.09 * sin(a))
		Build.box(root, Vector3(0.05, 0.02, 0.07), Vector3(BOARD_X + 0.02, p.y + BALL_R + 0.012, p.x), L.BRASS, Vector3(-rad_to_deg(a) + 90.0, 0, 0), false)
	if Net.dedicated:
		return
	# The pins: one multimesh per cabinet, exactly where the sim's pins are
	var pl := pins()
	var pm := MultiMeshInstance3D.new()
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	var cm := CylinderMesh.new()
	cm.top_radius = PIN_R
	cm.bottom_radius = PIN_R
	cm.height = 0.07
	cm.radial_segments = 6
	mm.mesh = cm
	mm.instance_count = pl.size()
	for k in pl.size():
		var p: Vector2 = pl[k]
		mm.set_instance_transform(k, Transform3D(Basis(Vector3(0, 0, 1), PI * 0.5), Vector3(BOARD_X + 0.035, p.y, p.x)))
	pm.multimesh = mm
	pm.material_override = Build.mat(L.BRASS)
	pm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(pm)
	# Pockets: two tulips (pink, wide open in FEVER) and the green START pocket in the middle
	var tl: Array = []
	for tp in TULIPS:
		var g := L.glow(root, Vector3(0.03, 0.05, CATCH_W * 2.4), Vector3(BOARD_X + 0.01, (tp as Vector2).y - 0.03, (tp as Vector2).x), Color(1, 0.4, 0.6), 1.2)
		tl.append(g)
		var tl5 := Build.label(root, "5", Vector3(BOARD_X + 0.03, (tp as Vector2).y - 0.1, (tp as Vector2).x), 40, Color(1, 0.8, 0.9), false)
		tl5.rotation_degrees.y = 90
		tl5.pixel_size = 0.0022
	_tulip_m.append(tl)
	L.glow(root, Vector3(0.03, 0.05, CATCH_W * 2.4), Vector3(BOARD_X + 0.01, START.y - 0.03, START.x), Color(0.4, 1, 0.6), 2.0)
	var sl := Build.label(root, "FEVER", Vector3(BOARD_X + 0.03, START.y - 0.1, START.x), 32, Color(0.6, 1, 0.7), false)
	sl.rotation_degrees.y = 90
	sl.pixel_size = 0.0018
	Build.box(root, Vector3(0.04, 0.03, WALL_U * 2.0), Vector3(BOARD_X + 0.01, OUT_V - 0.02, 0), Color(0.15, 0.12, 0.15), Vector3.ZERO, false)   # the out hole


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))
	cache.clear()
	for b in BINS:
		cache.append({"out": [], "tulip": [], "start": []})


func betting_open() -> bool:
	return true


func _mine(pid: int) -> int:
	for i in N:
		if int(cabs[i].pid) == pid:
			return i
	return -1


## Your own cabinet, in reach, not tilted.
func in_range(p) -> bool:
	var i := _mine(p.peer_id)
	return i >= 0 and float(cabs[i].tilt) <= 0.0 and p.global_position.distance_to(deck_c(i)) <= Buttons.REACH + 0.3


func _claim(i: int, pid: int) -> void:
	if int(cabs[i].pid) == pid:
		return
	var old := _mine(pid)
	if old >= 0:
		_release(old)
	cabs[i].pid = pid
	_sync()


func _release(i: int) -> void:
	cabs[i].pid = 0
	cabs[i].queue = 0
	_sync()


func owner_of(place: String) -> int:
	var i: int = _split(place + ".x")[0]
	return int(cabs[i].pid) if i >= 0 and i < cabs.size() else 0


func button_enabled(pid: int, bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0 or i >= N:
		return false
	var c: Dictionary = cabs[i]
	if int(c.pid) != 0 and int(c.pid) != pid:
		return false   # someone else's cabinet: hands off
	if str(sp[1]) in ["fire", "nudge"]:
		return float(c.tilt) <= 0.0
	return true


func on_button(pid: int, bid: String) -> void:
	var sp := _split(bid)
	var i: int = sp[0]
	var c: Dictionary = cabs[i]
	var kp = kps[i]
	_claim(i, pid)
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	match str(sp[1]):
		"pm", "pp":
			c.power = clampf(snappedf(float(c.power) + (POWER_STEP if sp[1] == "pp" else -POWER_STEP), 0.01), 0.0, 1.0)
			_sync()
		"nudge":
			nudge(pid, i)
		"fire":
			if not kp.ok(pid, chips(pid)):
				kp.flash(pid, "NOT ENOUGH CHIPS" if kp.value(pid) > chips(pid) and kp.value(pid) >= 1 else "1-%d BALLS" % BALLS_MAX)
				if kp.value(pid) > chips(pid):
					casino.pity_check(pid)
				return
			c.queue = mini(BALLS_MAX, int(c.queue) + kp.value(pid))
			kp.used(pid)
			_sync()


func legal(kind: String) -> bool:
	return kind.is_valid_int() and int(kind) >= 0 and int(kind) < N


## A ball is fired (its chip is in escrow): decide where it goes, pick a launch that goes there, and
## pay when it lands (tick).
func on_bet(pid: int, kind: String, _amount: int) -> void:
	var i := int(kind)
	var c: Dictionary = cabs[i]
	var fever := float(c.fever) > 0.0
	var r := drop(float(c.power), fever)
	if int(c.scatter) > 0:
		c.scatter = int(c.scatter) - 1
		r = "out"
	st.balls += 1
	var pay := 0
	match r:
		"tulip":
			pay = TULIP_PAY
		"fever":
			pay = FEVER_PAY
	var b := clampi(int(float(c.power) * BINS), 0, BINS - 1)
	var kind_c := "tulip" if r == "fever" else r
	var ln: Array = _launch_for(b, kind_c)
	var land := LAUNCH_T + (float(ln[3]) if not ln.is_empty() else 2.0)
	if ln.is_empty():
		st.misfit += 1   # (no launch for that pocket yet: it still pays what it was dealt)
		ln = [512, 128, 0, 2.0]
	flying.append({"cab": i, "pid": pid, "pay": pay, "r": r, "land": _now + land})
	_out.append([i, int(POCKET_CODE[r]), int(ln[0]), int(ln[1]), int(ln[2]), _now])


func _landed(f: Dictionary) -> void:
	var pid := int(f.pid)
	var i := int(f.cab)
	st.landed += 1
	match str(f.r):
		"tulip":
			st.tulips += 1
		"fever":
			st.fever_catches += 1
		"start":
			st.starts += 1
			cabs[i].fever = FEVER_TIME
			sfx("jingle", cab_pos(i) + Vector3(0.4, 1.5, 0), 1.0, 1.1)
			leds[i].flash(pid, "FEVER!", Color(0.5, 1.0, 0.45), 3.0)
			_sync()
	casino.settle(id, pid, 1, int(f.pay), false)
	if int(f.pay) > 0:
		sfx("tick", cab_pos(i) + Vector3(0.4, 1.0, 0), 0.6, 1.6)


func tick(dt: float) -> void:
	_now += dt
	# Warm the launch cache a few sims a tick until every knob bin has launches for every pocket
	if _warm < BINS * 80:
		for k in 2:
			var b := _warm % BINS
			_warm += 1
			if not _cache_ready(b):
				_warm_one(b)
	for f in flying.duplicate():
		if _now >= float(f.land):
			flying.erase(f)
			_landed(f)
	for i in N:
		var c: Dictionary = cabs[i]
		c.fever = maxf(0.0, float(c.fever) - dt)
		c.tilt = maxf(0.0, float(c.tilt) - dt)
		c.fire = maxf(0.0, float(c.fire) - dt)
		var pid := int(c.pid)
		if pid == 0:
			continue
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p) or not casino.is_inside(p) or p.global_position.distance_to(deck_c(i)) > Buttons.REACH + 0.5:
			_release(i)   # walked away (or gone): the cabinet is free and its tray empty
			continue
		# FIRE loads `queue` balls; holding {grab} (or {use}) on FIRE keeps it going
		var holding: bool = (buttons(pid) & 10) != 0 and str(btn._hover_of.get(pid, "")) == "%s|c%d.fire" % [id, i]
		if (int(c.queue) > 0 or holding) and float(c.fire) <= 0.0 and float(c.tilt) <= 0.0:
			c.fire = FIRE
			var err: String = casino.try_bet(pid, id, str(i), 1)
			if err == "":
				c.queue = maxi(0, int(c.queue) - 1)
			else:
				c.queue = 0
				if err == "balance":
					kps[i].flash(pid, "OUT OF CHIPS")
					casino.pity_check(pid)
			# (the tray count reaches the LEDs with the next batch of balls: _sync() below)
	_send_t -= dt
	if not _out.is_empty() and _send_t <= 0.0:
		_send_t = 0.25
		var codes: Array = []
		for o in _out:
			codes.append(pack(int(o[0]), int(o[1]), int(o[2]), int(o[3]), int(o[4]), _now - float(o[5])))
		bcast("_c_balls", [codes])
		_out.clear()
		_sync()


## A slap on a cabinet: shakes it (cosmetic); 3 in 10 s on your own = TILT. On someone else's:
## nothing but the clunk (0.9.2 let it tilt them or scatter their FEVER balls).
func nudge(pid: int, i: int) -> void:
	var c: Dictionary = cabs[i]
	sfx("clunk", cab_pos(i) + Vector3(0.4, 1.2, 0), 0.9, 1.2)
	if int(c.pid) != pid:
		return   # someone else's cabinet: a clunk, nothing else (players can't touch other people's bets)
	bcast("_c_nudge", [i])
	var sl: Array = (c.slaps as Array).filter(func(x): return _now - float(x) < 10.0)
	sl.append(_now)
	c.slaps = sl
	if sl.size() >= TILT_SLAPS:
		c.slaps = []
		c.tilt = TILT_TIME
		c.fever = 0.0
		st.tilts += 1
		sfx("trombone", cab_pos(i) + Vector3(0.4, 1.5, 0), 1.0, 1.0)
		c.queue = 0
	_sync()


## Gone: balls already in the air land and pay as usual (the escrow holds only those).
func on_gone(_pid: int) -> bool:
	return false


func teardown() -> void:
	flying.clear()   # (casino.teardown refunds the escrow: balls in the air go back)


var _cabs_sent: Array = []
func _sync(force := false) -> void:
	var s: Array = []
	for c in cabs:
		s.append([ceili(float(c.fever)), ceili(float(c.tilt)), snappedf(float(c.power), 0.01), int(c.pid), int(c.get("queue", 0))])
	if s == _cabs_sent and not force:
		return
	_cabs_sent = s
	bcast("_c_cabs", [s])


func on_join(pid: int) -> void:
	_sync(true)


## Labs: n balls at the sweet spot, auto-fire timing (a FEVER lasts FEVER_TIME / FIRE balls).
func lab_rtp(n: int) -> Dictionary:
	_rng.seed = 2024
	var cost := 0
	var back := 0
	var fever_left := 0
	for k in n:
		cost += 1
		var r := drop(SWEET, fever_left > 0)
		if fever_left > 0:
			fever_left -= 1
		match r:
			"tulip": back += TULIP_PAY
			"fever": back += FEVER_PAY
			"start": fever_left = int(FEVER_TIME / FIRE)
	var rtp := float(back) / cost
	return {"rtp": snappedf(rtp, 0.001), "ok": absf(rtp - 0.92) < 0.03}


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "unreliable")
func _c_balls(lst: Array) -> void:
	if Net.dedicated:
		return
	for code in lst:
		var b := unpack(int(code))
		if _balls.size() >= 64:
			break
		var r := sim(int(b[2]), int(b[3]), int(b[4]))
		var want: String = ["out", "tulip", "start", "out"][int(b[1])]
		if str(r.pocket) != want:
			client_misfits += 1
		_balls.append({"cab": int(b[0]), "path": r.path, "end": r.end, "t": float(b[5]), "pocket": want})


@rpc("authority", "call_remote", "reliable")
func _c_cabs(s: Array) -> void:
	cs = {"cabs": s}


@rpc("authority", "call_remote", "unreliable")
func _c_nudge(i: int) -> void:
	if i >= 0 and i < _shake.size():
		_shake[i] = 0.35


## Where a ball is t seconds after it was fired (board u, v): up the rail and over the top, then its path.
static func ball_at(path: PackedVector2Array, t: float) -> Vector2:
	if path.is_empty():
		return Vector2(-0.46, OUT_V)
	if t < LAUNCH_T:
		var s := t / LAUNCH_T
		var top := Vector2(-0.46, ENTRY_V + 0.02)
		if s < 0.55:
			return Vector2(-0.46, lerpf(OUT_V + 0.05, top.y, s / 0.55))
		var k := (s - 0.55) / 0.45   # over the top: a little arc to where the sim starts
		var e: Vector2 = path[0]
		var mid := Vector2((top.x + e.x) * 0.5, ENTRY_V + 0.1)
		return top.lerp(mid, k).lerp(mid.lerp(e, k), k)
	var f := (t - LAUNCH_T) * 30.0
	var i := int(f)
	if i >= path.size() - 1:
		return path[path.size() - 1]
	return path[i].lerp(path[i + 1], f - i)


func _process(dt: float) -> void:
	if _mm == null:
		return
	var mm := _mm.multimesh
	if _balls.is_empty() and mm.visible_instance_count == 0:
		_draw_cabs(dt)
		return
	var k := 0
	for b in _balls:
		b.t = float(b.t) + dt
	_balls = _balls.filter(func(b): return float(b.t) < LAUNCH_T + (b.path as PackedVector2Array).size() / 30.0 + 0.35)
	for b in _balls:
		var uv := ball_at(b.path, float(b.t))
		var end_t := LAUNCH_T + (b.path as PackedVector2Array).size() / 30.0
		if float(b.t) > end_t:
			uv.y -= (float(b.t) - end_t) * (0.25 if str(b.pocket) != "out" else 0.8)   # into the pocket / out the bottom
		if k < mm.instance_count:
			mm.set_instance_transform(k, Transform3D(Basis(), board_point(int(b.cab), uv)))
			k += 1
	mm.visible_instance_count = k
	drawn_max = maxi(drawn_max, k)
	_draw_cabs(dt)


func _draw_cabs(dt: float) -> void:
	var cl: Array = cs.get("cabs", [])
	_draw_leds(cl)
	if cl == _cl_drawn and _shake == [0.0, 0.0, 0.0]:
		return   # (nothing changed: leave the cabinets alone)
	_cl_drawn = cl.duplicate(true)
	for i in mini(_cab_l.size(), cl.size()):
		var c: Array = cl[i]
		(_cab_l[i] as Label3D).text = ("TILT %d" % int(c[1])) if int(c[1]) > 0 else (("FEVER %d!" % int(c[0])) if int(c[0]) > 0 else "PEGGY'S")
		if i < _tulip_m.size():
			var fever := int(c[0]) > 0
			var tilt := int(c[1]) > 0
			for g in _tulip_m[i]:
				if g != null:
					(g as MeshInstance3D).scale = Vector3(1, 1, 1.6 if fever else 1.0)
					(g as MeshInstance3D).visible = not tilt
	for i in _cab_root.size():
		if _shake[i] > 0.0 and _cab_root[i] != null:
			_shake[i] = maxf(0.0, _shake[i] - dt)
			(_cab_root[i] as Node3D).position = cab_pos(i) + Vector3(0, 0, sin(_shake[i] * 60.0) * 0.02 * _shake[i] / 0.35)


func _me_id() -> int:
	return Net.my_id() if multiplayer.has_multiplayer_peer() else 1


## Each cabinet's knob LED: POWER 68% (and FEVER / TILT / balls in the tray), or IN USE on someone else's.
func _draw_leds(cl: Array) -> void:
	for i in mini(leds.size(), cl.size()):
		var c: Array = cl[i]
		var own := int(c[3]) if c.size() > 3 else 0
		var txt := "POWER %d%%" % int(roundf(float(c[2]) * 100.0))
		var col := Color(0.55, 0.8, 1.0)
		if int(c[1]) > 0:
			txt = "TILT %d" % int(c[1])
			col = Color(1, 0.35, 0.3)
		elif int(c[0]) > 0:
			txt += "\nFEVER %d" % int(c[0])
			col = Color(0.5, 1, 0.45)
		elif c.size() > 4 and int(c[4]) > 0:
			txt += "\nTRAY %d" % int(c[4])
		leds[i].status = txt
		leds[i].status_col = col
		leds[i].redraw(0)
		kps[i].status = "IN USE" if own != 0 and own != _me_id() else ""
		kps[i].status_col = Color(1, 0.6, 0.3)


## The camera: after your first press at a cabinet (while you're still in reach) it's at your eyes in front
## of the glass, the deck under it (you aim at its buttons). Walking away gives the orbit camera back.
func focus_xf(_p):
	if not btn.engaged(id):
		return null
	var i: int = _split(str(btn.last_press.bid))[0]
	if i < 0 or i >= N:
		return null
	var o := cab_pos(i)
	# (2026-12-03: further back and up, looking a bit lower: the deck's keypad, POWER LED and NUDGE sat under the key
	# chips at the bottom of the screen; now the whole deck and the whole board fit, the close camera's 50 degree lens)
	return {"xf": Transform3D(Basis(), o + Vector3(2.6, 2.4, 0.0)).looking_at(o + Vector3(0.4, 1.355, 0.0), Vector3.UP), "key": i}


## Client: lit = I can press it (not someone else's cabinet; FIRE / NUDGE not while tilted).
func button_lit(bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	var cl: Array = cs.get("cabs", [])
	if i < 0 or i >= cl.size():
		return i >= 0
	var c: Array = cl[i]
	var own := int(c[3]) if c.size() > 3 else 0
	if own != 0 and own != _me_id():
		return false
	if str(sp[1]) in ["fire", "nudge"]:
		return int(c[1]) <= 0
	return true


## (No card, no prompt line: the cabinet's deck, its LEDs and the sign on top say it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
