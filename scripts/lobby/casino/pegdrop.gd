extends "res://scripts/lobby/casino/table.gd"
## THE PEG DROP (casino.md 3.7): a 9 m peg board in the north-east corner, played with a big glossy
## bowling ball (playtest 2026-11-28: "should use a ball not a player"; it used to launch YOU).
## Play it from the STAND in front of the board (machine buttons, casino/buttons.gd; 2026-11-29, the owner:
## no floor pads): type a bet on its keypad (25 to 100), pick where the ball goes in with the five DROP AT
## buttons (1 = far left .. 5 = far right; a marker in your colour shows it on the dropper rail), press DROP:
## the bet buys a ball that drops in there, bounces down the pegs and lands in one of 7 slots:
## 0x 1x 3x 10x 3x 1x 0x (the odds don't depend on where it goes in). The camera frames the board and follows
## your ball down; it lets go when the ball lands or you walk off. Several people can drop at once (each ball
## rolls in its own lane through the glass box, so they pass by each other). Drunk hands wobble the drop point.
##
## The balls: a small deterministic 2D sim on the board plane (pegs and slot dividers as circles and
## segments, gravity, bounces; sim()), the same code on every peer, exactly like pachinko.gd. The server
## picks each ball's slot with its own RNG (roll_slot(): fixed odds, the same anywhere on the pad, ~94% back;
## casino_pegdrop checks it), then picks a launch from a cache of simulated launches from that part of
## the top that really end in that slot, and sends it as ONE packed int per ball; every client runs the
## same sim and watches the ball land there. The chips are paid when the ball lands. No Jolt bodies.

const PAYS := [0, 1, 3, 10, 3, 1, 0]
## The odds of each slot (server roll). RTP = 2(.14 x 1) + 2(.06 x 3) + .03 x 10 = 0.94.
const ODDS := [0.285, 0.14, 0.06, 0.03, 0.06, 0.14, 0.285]
const MIN_BET := 25
const MAX_BET := 100
const COST := 50               # the keypad's starting bet
const POS_U := [0.6, 1.8, 3.0, 4.2, 5.4]   # the DROP AT buttons: where the ball goes in (metres from the board's left edge)
const COOLDOWN := 0.8          # between your own drops
const W := 6.0                 # board width (x)
const H := 9.0
const DEPTH := 1.1
const SLOT_H := 1.0

# ---- the ball sim (board space: u = metres from the board's left edge, v = height)
const BALL_R := 0.32           # a big bowling ball (0.64 m), readable from across the room
const PEG_R := 0.12
const DIV_R := 0.04            # slot dividers: segments with round tops
const ENTRY_V := H - 0.55
const G := 9.0                 # about real gravity: the ride lasts ~4 s
const REST := 0.5
const SIM_DT := 1.0 / 120.0
const SAMPLE := 4              # a path point every 4 sim steps (30 a second)
const MAX_T := 14.0
const SETTLE := 0.6            # seconds rolled about in the slot before the ball counts as landed
const DROP_T := 0.35           # the ball pops in at the top (drawn, not simulated)
const BINS := 12               # where along the top a launch starts (the launch cache)
const LANES := [0.0, -0.24, 0.24, -0.12]   # (z offsets in the glass box: concurrent balls pass each other)

var _rng := RandomNumberGenerator.new()
var _now := 0.0
var flying: Array = []         # server: balls in the air {"pid", "stake", "slot", "land"}
var cache := []                # server: per start bin, per slot: [[lu, lv, seed, t]]
var _warm := 0
var pos_of := {}               # pid -> DROP AT index (default the middle)
var kp                         # every peer: the stand's keypad
var info_led                   # the stand's second LED (display only)
var _cool := {}                # pid -> time of the last drop
var _lane := 0
var force_slot := -1           # labs: the next drop lands here
var st := {"drops": 0, "paid": 0, "staked": 0, "slots": [0, 0, 0, 0, 0, 0, 0], "landed": 0, "sims": 0,
	"misfit": 0, "shifted": 0, "max_shift": 0.0, "max_ride": 0.0}

# client
var _balls: Array = []         # {"pid", "path", "t", "slot", "lane", "u_prev", "spin", "hits", "hit_i"}
var _pool: Array = []          # ball meshes
var drawn_max := 0             # labs: most balls drawn at once
var client_misfits := 0        # labs: balls whose client sim ended somewhere else than the server said


func _init() -> void:
	id = "pegdrop"
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = 400                # (a few balls of yours in the air at once)


static func x0() -> float:
	return L.PEG.x - W * 0.5


static func board_z() -> float:
	return L.PEG.z


static func pad_pos() -> Vector3:
	return L.at(Vector3(L.PEG.x, 0, board_z() + DEPTH * 0.5 + 0.55))


func on_pad(pos: Vector3) -> bool:   # (in front of the stand: where you play from)
	var d := pos - stand_spot()
	return absf(d.x) < 0.8 and d.z > -0.3 and d.z < 0.6 and d.y < 2.0


# ------------------------------------------------------------------ the stand (in front of the board's middle, facing south)
const TILT := 32.0
const STAND_W := 1.52
const STAND_D := 0.46


static func stand_c() -> Vector3:
	return L.at(Vector3(L.PEG.x, 0.98, board_z() + DEPTH * 0.5 + 0.5))


static func desk_n() -> Vector3:
	return Vector3(0, cos(deg_to_rad(TILT)), sin(deg_to_rad(TILT)))


static func desk_d() -> Vector3:   # along the desk, toward the player (south)
	return Vector3(0, -sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)))


## A point on the stand: u toward the player, a across (+ = the player's right = +X).
static func on_desk(u: float, a: float) -> Vector3:
	return stand_c() + desk_d() * u + Vector3(a, 0, 0)


static func stand_spot() -> Vector3:
	return Vector3(stand_c().x, L.C.y, stand_c().z + 0.75)


const POS_A0 := -0.06
const POS_PITCH := 0.125


func _stand() -> void:
	var n := desk_n()
	var d := desk_d()
	var across := Vector3(1, 0, 0)
	var c := stand_c()
	Build.collider(self, Vector3(STAND_W, 0.8, 0.32), Vector3(c.x, L.C.y + 0.42, c.z - 0.02))
	kp = Keypad.new(btn, self, "", MIN_BET, MAX_BET, COST)
	kp.build_keys(self, on_desk(-0.115, -0.7) + n * 0.002, across, d, n, 0.064, 0.076)
	kp.build_presets(self, on_desk(-0.115, -0.46), across, d, n, 0.062, 0.076)
	kp.build_led(self, on_desk(-0.09, -0.295) + n * 0.001, -d, n, 0.16, 0.12)
	info_led = Keypad.new(btn, self, "i.", 0, 0, 0)
	info_led.build_led(self, on_desk(0.08, -0.295) + n * 0.001, -d, n, 0.16, 0.12)
	if info_led.lim != null:
		info_led.lim_text("PEG DROP")
	for k in POS_U.size():
		btn.add(self, "at%d" % k, self, Buttons.face(on_desk(-0.09, POS_A0 + k * POS_PITCH), n, -d), {"glyph": ["<<", "<", "|", ">", ">>"][k],
			"label": "DROP AT %d (%s)" % [k + 1, ["FAR LEFT", "LEFT", "MIDDLE", "RIGHT", "FAR RIGHT"][k]], "color": Color(0.55, 0.85, 1.0),
			"size": Vector3(0.1, 0.04, 0.09), "glyph_h": 0.04})
	btn.add(self, "drop", self, Buttons.face(on_desk(0.08, POS_A0 + 2 * POS_PITCH), n, -d), {"glyph": "DROP", "label": "DROP A BALL",
		"color": Color(1.0, 0.4, 0.7), "size": Vector3(0.6, 0.055, 0.12), "glyph_h": 0.07})
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(STAND_W, 0.05, STAND_D)
	top.mesh = bm
	top.material_override = Build.mat(Color(0.2, 0.12, 0.25))
	top.transform = Buttons.face(c - n * 0.025, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(STAND_W + 0.02, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_desk(STAND_D * 0.5, 0.0) - n * 0.012, n, -d)
	add_child(trim)
	Build.box(self, Vector3(STAND_W - 0.04, 0.8, 0.28), Vector3(c.x, L.C.y + 0.4, c.z - 0.02), Color(0.25, 0.14, 0.3), Vector3.ZERO, false)
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	var head := Label3D.new()
	head.text = "WHERE IT GOES IN"
	head.font_size = 40
	head.pixel_size = 0.02 / 40.0
	head.modulate = Color(0.7, 0.9, 1.0)
	head.outline_size = 6
	head.outline_modulate = Color(0.05, 0.03, 0.08)
	head.double_sided = false
	head.transform = Buttons.face(on_desk(-0.175, POS_A0 + 2 * POS_PITCH) + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
	add_child(head)
	# my drop point: a ghost ball in my colour on the dropper rail
	_marker = MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.2
	sm.height = 0.4
	_marker.mesh = sm
	_marker_mat = StandardMaterial3D.new()
	_marker_mat.albedo_color = Color(1, 1, 1, 0.55)
	_marker_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_marker_mat.emission_enabled = true
	_marker_mat.emission_energy_multiplier = 0.6
	_marker.material_override = _marker_mat
	_marker.visible = false
	add_child(_marker)


var _marker: MeshInstance3D = null
var _marker_mat: StandardMaterial3D = null


## Close enough to the board to keep watching your ball (the camera lets go past this).
func watching(pos: Vector3) -> bool:
	var d := pos - pad_pos()
	return absf(d.x) < W * 0.5 + 1.0 and d.z > -0.8 and d.z < 2.5 and d.y < 2.5


## Board u (metres from the left edge) -> slot.
static func slot_of(u: float) -> int:
	return clampi(int(u / (W / 7.0)), 0, 6)


## A point on the board (u, v) in world space, lane k's depth.
static func board_point(uv: Vector2, lane := 0) -> Vector3:
	return L.at(Vector3(x0() + uv.x, uv.y, board_z() + float(LANES[lane % LANES.size()])))


## Where one ball goes (the server's roll, fixed odds).
func roll_slot() -> int:
	var r := _rng.randf()
	var acc := 0.0
	for k in 7:
		acc += float(ODDS[k])
		if r < acc:
			return k
	return 0


# ------------------------------------------------------------------ the ball sim (every peer, deterministic)

static var _pegs_c: Array = []       # [Vector2]
static var _rows_c: Array = []       # [[row v, [peg indices]]]


## The pegs: 9 staggered rows 0.8 m apart, 7.9 m down to 1.5 m, two slot widths (1.71 m) between pegs
## and every peg right over a slot divider (or a half-peg in a side wall), so a ball coming off a peg
## drops into the slot either side of it, and one through a gap lands on a divider and picks a side.
const ROW_TOP := 7.9
const ROW_GAP := 0.8
const ROWS := 9
static func pegs() -> Array:
	if not _pegs_c.is_empty():
		return _pegs_c
	for r in ROWS:
		var v := ROW_TOP - r * ROW_GAP
		var row: Array = []
		for k in range(r % 2, 8, 2):
			row.append(_pegs_c.size())
			_pegs_c.append(Vector2(k * W / 7.0, v))
		_rows_c.append([v, row])
	return _pegs_c


static func _lcg(s: int) -> int:
	return (s * 1103515245 + 12345) & 0x7fffffff


static func lu_to_u(lu: int) -> float:
	return BALL_R + 0.02 + float(lu) / 1023.0 * (W - 2.0 * BALL_R - 0.04)


static func u_to_lu(u: float) -> int:
	return clampi(int(roundf((u - BALL_R - 0.02) / (W - 2.0 * BALL_R - 0.04) * 1023.0)), 0, 1023)


## One ball dropped in at lu (0..1023 along the top), sideways speed lv (0..255), with seed (0..65535)
## for the little rattles. Returns {"slot": 0..6, "t": seconds from the top to landed, "path":
## PackedVector2Array at 30 a second (if want_path), "hits": peg-hit times, "end": Vector2}.
static func sim(lu: int, lv: int, seed_v: int, want_path := true) -> Dictionary:
	var pl := pegs()
	var u := lu_to_u(lu)
	var v := ENTRY_V
	var vu := (float(lv) / 255.0 - 0.5) * 1.2
	var vv := 0.0
	var rs := seed_v + 11
	var path := PackedVector2Array()
	var hits := PackedFloat32Array()
	var t := 0.0
	var slow := 0.0
	var in_slot := 0.0
	var n := 0
	var rr := BALL_R + PEG_R
	var rd := BALL_R + DIV_R
	var last_hit := -1.0
	while t < MAX_T:
		vv -= G * SIM_DT
		u += vu * SIM_DT
		v += vv * SIM_DT
		if u < BALL_R:
			u = BALL_R
			vu = absf(vu) * 0.55
		elif u > W - BALL_R:
			u = W - BALL_R
			vu = -absf(vu) * 0.55
		if v < BALL_R:   # the slot floor
			v = BALL_R
			if vv < 0.0:
				vv = -vv * 0.3
			vu *= 0.9
		var ri := roundi((ROW_TOP - v) / ROW_GAP)   # (rows are further apart than a ball: one row at most)
		if ri >= 0 and ri < ROWS and absf(ROW_TOP - ri * ROW_GAP - v) < rr:
			for k in _rows_c[ri][1]:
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
					vu *= 0.9
					vv *= 0.9
					rs = _lcg(rs)
					vu += (float(rs % 1000) / 1000.0 - 0.5) * 0.9
					if vn < -0.6 and t - last_hit > 0.12:
						last_hit = t
						hits.append(t)
		if v < SLOT_H + BALL_R:   # the slot dividers (segments, round tops)
			for k in range(1, 7):
				var du := u - k * W / 7.0
				if absf(du) >= rd:
					continue
				var dv := v - minf(v, SLOT_H)
				var d2 := du * du + dv * dv
				if d2 >= rd * rd or d2 < 1e-10:
					continue
				var d := sqrt(d2)
				var nx := du / d
				var ny := dv / d
				u = k * W / 7.0 + nx * rd
				v = minf(v, SLOT_H) + ny * rd
				var vn := vu * nx + vv * ny
				if vn < 0.0:
					vu -= (1.0 + REST) * vn * nx
					vv -= (1.0 + REST) * vn * ny
					if absf(nx) < 0.3:   # (balanced on a divider top: roll off)
						rs = _lcg(rs)
						vu += 0.6 if rs % 2 == 0 else -0.6
		t += SIM_DT
		n += 1
		if want_path and n % SAMPLE == 0:
			path.append(Vector2(u, v))
		if v < SLOT_H - 0.1:
			in_slot += SIM_DT
			if in_slot > SETTLE:
				break
		if vu * vu + vv * vv < 0.01 and v > SLOT_H + 0.2:
			slow += SIM_DT
			if slow > 0.4:   # resting on a peg somehow: a nudge (never stuck)
				slow = 0.0
				rs = _lcg(rs)
				vu = 0.8 if rs % 2 == 0 else -0.8
		else:
			slow = 0.0
	if want_path:
		path.append(Vector2(u, v))
	return {"slot": slot_of(u), "t": t, "path": path, "hits": hits, "end": Vector2(u, v)}


## One ball as one int: its slot, lane, the launch (lu, lv, seed) and how long ago it was dropped.
static func pack(slot: int, lane: int, lu: int, lv: int, seed_v: int, age: float) -> int:
	return slot | (lane << 3) | (lu << 5) | (lv << 15) | (seed_v << 23) | (clampi(int(age * 20.0), 0, 31) << 39)


static func unpack(code: int) -> Array:
	return [code & 7, (code >> 3) & 3, (code >> 5) & 1023, (code >> 15) & 255, (code >> 23) & 65535, float((code >> 39) & 31) / 20.0]


static func bin_of(lu: int) -> int:
	return clampi(lu * BINS / 1024, 0, BINS - 1)


## Server: simulate one random launch from start bin b and file it under the slot it really ends in.
func _warm_one(b: int) -> void:
	var lu := clampi(int((b + _rng.randf()) / BINS * 1024.0), 0, 1023)
	var lv := _rng.randi() % 256
	var sd := _rng.randi() % 65536
	var r := sim(lu, lv, sd, false)
	st.sims += 1
	var lst: Array = cache[b][int(r.slot)]
	if lst.size() < 16 and float(r.t) < 5.5:   # (only the lively ones: no ball dawdling for 8 s)
		lst.append([lu, lv, sd, float(r.t)])


func _cache_ready(b: int) -> bool:
	for k in 7:
		if (cache[b][k] as Array).size() < 3:
			return false
	return true


## A launch from start bin b (or the nearest bin that has one) that ends in slot k, or [] if none yet.
func _launch_for(b: int, k: int) -> Array:
	for tries in 6:
		if not (cache[b][k] as Array).is_empty():
			break
		_warm_one(b)   # (still warming up: try a few right now)
	for dist in BINS:
		for bb in [b - dist, b + dist]:
			if bb >= 0 and bb < BINS and not (cache[bb][k] as Array).is_empty():
				var lst: Array = cache[bb][k]
				return lst[_rng.randi() % lst.size()]
	return []


# ------------------------------------------------------------------ build

func build() -> void:
	pegs()
	var c := L.at(Vector3(L.PEG.x, 0, board_z()))
	var bz := c.z
	# Glass front + back panel (solid, tall), side walls: nobody climbs in (the pegs are drawn only)
	Build.collider(self, Vector3(W + 0.4, H + 1.0, 0.1), Vector3(c.x, (H + 1.0) * 0.5, bz + DEPTH * 0.5 + 0.05))
	Build.collider(self, Vector3(W + 0.4, H + 1.0, 0.1), Vector3(c.x, (H + 1.0) * 0.5, bz - DEPTH * 0.5 - 0.05))
	for s in [-1.0, 1.0]:
		Build.collider(self, Vector3(0.15, H + 1.0, DEPTH + 0.2), Vector3(c.x + s * (W * 0.5 + 0.075), (H + 1.0) * 0.5, bz))
	L.visual(self, "peg_drop", Transform3D(Basis(), c), _look)
	_stand()


## Placeholder look (Layout.MODELS["peg_drop"]): origin = the bottom centre of the board. The pegs and
## dividers are drawn from the same numbers the sim uses.
func _look(root: Node3D) -> void:
	Build.box(root, Vector3(W + 0.4, H + 0.6, 0.06), Vector3(0, (H + 0.6) * 0.5, -DEPTH * 0.5 - 0.05), Color(0.2, 0.12, 0.25), Vector3.ZERO, false)
	var glass := Color(0.8, 0.9, 1.0, 0.07)
	Build.box(root, Vector3(W + 0.4, H + 0.6, 0.03), Vector3(0, (H + 0.6) * 0.5, DEPTH * 0.5 + 0.05), glass, Vector3.ZERO, false)
	for s in [-1.0, 1.0]:
		Build.box(root, Vector3(0.15, H + 0.6, DEPTH + 0.2), Vector3(s * (W * 0.5 + 0.075), (H + 0.6) * 0.5, 0), L.BRASS, Vector3.ZERO, false)
	Build.box(root, Vector3(W + 0.4, 0.12, DEPTH + 0.2), Vector3(0, ENTRY_V + BALL_R + 0.12, 0), L.BRASS, Vector3.ZERO, false)   # the dropper rail
	for k in 7:
		var x := -W * 0.5 + (k + 0.5) * W / 7.0
		var col := Color(1, 0.85, 0.2) if PAYS[k] == 10 else (Color(0.5, 0.9, 0.5) if PAYS[k] > 0 else Color(0.5, 0.5, 0.55))
		Build.box(root, Vector3(W / 7.0 - 0.1, 0.03, DEPTH), Vector3(x, 0.02, 0), col, Vector3.ZERO, false)
		var l := Build.label(root, "%dx" % PAYS[k], Vector3(x, SLOT_H + 0.25, DEPTH * 0.5 + 0.09), 48, col.lightened(0.3), false)
		l.pixel_size = 0.008
	for k in range(1, 7):
		Build.box(root, Vector3(DIV_R * 2.0, SLOT_H, DEPTH), Vector3(-W * 0.5 + k * W / 7.0, SLOT_H * 0.5, 0), Color(0.9, 0.9, 0.95), Vector3.ZERO, false)
	L.neon(root, "PEG DROP", Vector3(0, H + 0.2, DEPTH * 0.5 + 0.1), 70, Color(1, 0.4, 0.7))
	if Net.dedicated:
		return
	var pl := pegs()
	var pm := MultiMeshInstance3D.new()
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	var cm := CylinderMesh.new()
	cm.top_radius = PEG_R
	cm.bottom_radius = PEG_R
	cm.height = DEPTH
	cm.radial_segments = 12
	mm.mesh = cm
	mm.instance_count = pl.size()
	for k in pl.size():
		var p: Vector2 = pl[k]
		mm.set_instance_transform(k, Transform3D(Basis(Vector3(1, 0, 0), PI * 0.5), Vector3(-W * 0.5 + p.x, p.y, 0)))
	pm.multimesh = mm
	pm.material_override = Build.mat(Color(0.95, 0.4, 0.5))
	pm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(pm)


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))
	cache.clear()
	for b in BINS:
		var per: Array = []
		for k in 7:
			per.append([])
		cache.append(per)


func betting_open() -> bool:
	return true


func in_range(p) -> bool:
	return p.global_position.distance_to(stand_c()) <= Buttons.REACH + 0.3


func legal(kind: String) -> bool:
	return kind == "drop"


func bet_for(pid: int) -> int:
	return kp.value(pid)


## Machine buttons: the keypad, "at0".."at4" (where the ball goes in), "drop".
func on_button(pid: int, bid: String) -> void:
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	if bid.begins_with("at"):
		pos_of[pid] = clampi(int(bid.substr(2)), 0, POS_U.size() - 1)
		return
	if bid == "drop":
		if not kp.ok(pid, chips(pid)):
			kp.flash(pid, "NOT ENOUGH CHIPS" if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET else "BET %d-%d" % [MIN_BET, MAX_BET])
			if kp.value(pid) > chips(pid):
				casino.pity_check(pid)
			return
		drop(pid, kp.value(pid), float(POS_U[int(pos_of.get(pid, 2))]))
		kp.used(pid)


## A ball is bought (its stake is in escrow): pick its slot, a launch from where you stood that lands
## there, and pay when it lands (tick).
func on_bet(pid: int, _kind: String, amount: int) -> void:
	var u := _drop_u
	if u < 0.0:
		var p = game.players_by_peer.get(pid)
		u = p.global_position.x - L.C.x - x0() if p != null else W * 0.5
	var drunk: bool = casino.bar != null and casino.bar.level_of(pid) >= 2
	u += _rng.randf_range(-1.0, 1.0) * (1.3 if drunk else 0.15)   # (a drunk hand wobbles the drop point)
	var lu := u_to_lu(u)
	var slot := roll_slot() if force_slot < 0 else force_slot
	force_slot = -1
	var ln: Array = _launch_for(bin_of(lu), slot)
	if ln.is_empty():
		st.misfit += 1   # (no launch for that slot yet: it still pays what it was dealt)
		ln = [lu, 128, 0, 4.0]
	else:
		var shift := absf(lu_to_u(int(ln[0])) - lu_to_u(lu))
		if bin_of(int(ln[0])) != bin_of(lu):
			st.shifted += 1
		st.max_shift = maxf(float(st.max_shift), shift)
	_lane = (_lane + 1) % LANES.size()
	st.drops += 1
	st.staked += amount
	st.max_ride = maxf(float(st.max_ride), DROP_T + float(ln[3]))
	flying.append({"pid": pid, "stake": amount, "slot": slot, "land": _now + DROP_T + float(ln[3])})
	bcast("_c_drop", [pid, pack(slot, _lane, int(ln[0]), int(ln[1]), int(ln[2]), 0.0)])


func _landed(f: Dictionary) -> void:
	var pid := int(f.pid)
	var slot := int(f.slot)
	var pay := int(f.stake) * int(PAYS[slot])
	st.landed += 1
	st.slots[slot] = int(st.slots[slot]) + 1
	st.paid += pay
	casino.settle(id, pid, int(f.stake), pay, true)
	var p = game.players_by_peer.get(pid)
	info_led.flash(pid, "%dx%s" % [PAYS[slot], ("\n+%s" % Chips.fmt(pay)) if pay > 0 else ""], Color(0.5, 1.0, 0.45) if pay > int(f.stake) else (Color(1, 0.9, 0.5) if pay > 0 else Color(1, 0.4, 0.35)), 3.0)
	if PAYS[slot] >= 10 and p != null:
		callout("%s hit the 10x slot on the Peg Drop!" % p.pname)
	sfx("cash" if pay > 0 else "trombone", board_point(Vector2((slot + 0.5) * W / 7.0, 0.5)), 1.0, 1.0)


func tick(dt: float) -> void:
	_now += dt
	# Warm the launch cache a few sims a tick until every start bin has launches for every slot
	if _warm < BINS * 400:
		for k in 2:
			var b := _warm % BINS
			_warm += 1
			if not _cache_ready(b):
				_warm_one(b)
	for f in flying.duplicate():
		if _now >= float(f.land):
			flying.erase(f)
			_landed(f)   # (left the server mid-drop: it still lands as rolled; settle pays their wallet file)


## Server: player pid buys a ball for `bet` chips (MIN_BET..MAX_BET), dropped in x metres from the board's left
## edge (-1 = above where they stand). Every check (range, balance, limit, rate) is casino.try_bet's;
## returns its error ("" = the ball is on its way). (A DROP button can call this directly.)
var _drop_u := -1.0
func drop(pid: int, bet: int, x := -1.0) -> String:
	if _now - float(_cool.get(pid, -99.0)) < COOLDOWN:
		return "cooldown"
	_cool[pid] = _now
	_drop_u = x
	var err: String = casino.try_bet(pid, id, "drop", bet)
	_drop_u = -1.0
	if err == "balance":
		kp.flash(pid, "NOT ENOUGH CHIPS")
		casino.pity_check(pid)
	elif err == "limit":
		kp.flash(pid, "LET ONE LAND")
	return err


## Gone: a ball in the air lands where it was rolled and pays as usual.
func on_gone(_pid: int) -> bool:
	return false


func teardown() -> void:
	flying.clear()   # (casino.teardown refunds the escrow: balls in the air go back)


func my_state(p) -> Dictionary:
	return {"ppos": int(pos_of.get(p.peer_id, 2))}


## Labs: n server rolls (the RTP and the slot spread the odds give).
func lab_rtp(n: int) -> Dictionary:
	_rng.seed = 2025
	var back := 0
	var slots := [0, 0, 0, 0, 0, 0, 0]
	for k in n:
		var s := roll_slot()
		slots[s] += 1
		back += int(PAYS[s])
	var rtp := float(back) / n
	return {"rtp": snappedf(rtp, 0.001), "slots": slots, "ok": rtp > 0.92 and rtp < 0.96}


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_drop(pid: int, code: int) -> void:
	if Net.dedicated:
		return
	var b := unpack(code)
	if _balls.size() >= 16:
		_balls.pop_front()
	var r := sim(int(b[2]), int(b[3]), int(b[4]))
	if int(r.slot) != int(b[0]):
		client_misfits += 1
	var col := Color(0.25, 0.1, 0.45)
	var p = game.players_by_peer.get(pid) if game != null else null
	if p != null and is_instance_valid(p):
		col = p.color as Color
	AudioS.at("clunk", board_point(Vector2(lu_to_u(int(b[2])), ENTRY_V)), 0.9, 0.8)   # (in it goes: no separate sfx message)
	_balls.append({"pid": pid, "path": r.path, "hits": r.hits, "hit_i": 0, "t": float(b[5]), "slot": int(b[0]),
		"lane": int(b[1]), "col": col, "spin": 0.0, "u_prev": lu_to_u(int(b[2]))})


## Where a ball is t seconds after it was dropped (board u, v), and its scale (it pops in at the top).
static func ball_at(path: PackedVector2Array, t: float) -> Vector2:
	if path.is_empty():
		return Vector2(W * 0.5, BALL_R)
	if t < DROP_T:
		return path[0] + Vector2(0, 0.25 * (1.0 - t / DROP_T))
	var f := (t - DROP_T) * 30.0
	var i := int(f)
	if i >= path.size() - 1:
		return path[path.size() - 1]
	return path[i].lerp(path[i + 1], f - i)


static func ride_t(b: Dictionary) -> float:
	return DROP_T + (b.path as PackedVector2Array).size() / 30.0


func _ball_mesh(i: int) -> MeshInstance3D:
	while _pool.size() <= i:
		var mi := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = BALL_R
		sm.height = BALL_R * 2.0
		sm.radial_segments = 24
		sm.rings = 12
		mi.mesh = sm
		var mat := StandardMaterial3D.new()   # a glossy bowling ball
		mat.metallic = 0.25
		mat.roughness = 0.12
		mat.clearcoat_enabled = true
		mat.clearcoat = 1.0
		mat.clearcoat_roughness = 0.05
		mat.emission_enabled = true   # (a little self-light so it reads in the dim casino)
		mi.material_override = mat
		for k in 3:   # the finger holes
			var hole := MeshInstance3D.new()
			var hm := SphereMesh.new()
			hm.radius = 0.045
			hm.height = 0.09
			hole.mesh = hm
			hole.material_override = Build.mat(Color(0.05, 0.05, 0.06))
			var a: Vector2 = [Vector2(-0.07, 0.07), Vector2(0.07, 0.07), Vector2(0.0, -0.06)][k]
			hole.position = Vector3(a.x, a.y, sqrt(BALL_R * BALL_R - a.length_squared()) - 0.025)
			mi.add_child(hole)
		var rim := MeshInstance3D.new()   # a dark outline shell, so it reads against the pink board
		rim.mesh = sm
		var rm := StandardMaterial3D.new()
		rm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		rm.cull_mode = BaseMaterial3D.CULL_FRONT
		rm.albedo_color = Color(0.05, 0.03, 0.08)
		rim.material_override = rm
		rim.scale = Vector3.ONE * 1.1
		mi.add_child(rim)
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mi)
		_pool.append(mi)
	return _pool[i]


func _process(dt: float) -> void:
	_draw_stand()
	if _balls.is_empty() and _pool.is_empty():
		return
	for b in _balls:
		b.t = float(b.t) + dt
	_balls = _balls.filter(func(b): return float(b.t) < ride_t(b) + 1.2)
	var k := 0
	for b in _balls:
		var uv := ball_at(b.path, float(b.t))
		var hits: PackedFloat32Array = b.hits
		while int(b.hit_i) < hits.size() and float(b.t) - DROP_T >= hits[int(b.hit_i)]:
			b.hit_i = int(b.hit_i) + 1
			AudioS.at("clunk", board_point(uv, int(b.lane)), 0.5, randf_range(1.3, 1.6))
		var mi := _ball_mesh(k)
		mi.visible = true
		b.spin = float(b.spin) - (uv.x - float(b.u_prev)) / BALL_R   # (it rolls the way it moves)
		b.u_prev = uv.x
		var s := clampf(float(b.t) / DROP_T, 0.2, 1.0)
		var over := float(b.t) - ride_t(b)
		if over > 0.6:
			s *= clampf(1.0 - (over - 0.6) / 0.6, 0.0, 1.0)   # (gone from the slot after a moment)
		mi.transform = Transform3D(Basis(Vector3(0, 0, 1), float(b.spin)).scaled(Vector3(s, s, s)), board_point(uv, int(b.lane)))
		var mat := mi.material_override as StandardMaterial3D
		mat.albedo_color = b.col
		mat.emission = (b.col as Color) * 0.5
		k += 1
	for j in range(k, _pool.size()):
		(_pool[j] as MeshInstance3D).visible = false
	drawn_max = maxi(drawn_max, k)


## Your newest ball still falling, or {}.
func my_ball() -> Dictionary:
	var me_id := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	for i in range(_balls.size() - 1, -1, -1):
		var b: Dictionary = _balls[i]
		if int(b.pid) == me_id and float(b.t) < ride_t(b):
			return b
	return {}


## The camera: while your ball falls (and you stay by the board), it frames the board face on and
## follows the ball down; the ball lands or you walk off, it lets go.
func focus_xf(p):
	var b := my_ball()
	if b.is_empty() or not watching(p.global_position):
		if not btn.engaged(id):
			return null
		var c := stand_c()
		# (2026-12-03: further back and up: the keypad and the WHERE IT GOES IN buttons sat under the bottom of the
		# screen, the view was the bottom slots close up; now the stand and the slot row under the board both fit)
		return {"xf": Transform3D(Basis(), c + Vector3(0, 1.35, 1.6)).looking_at(c + Vector3(0, -0.09, -1.0), Vector3.UP), "key": "stand"}
	var uv := ball_at(b.path, float(b.t))
	var y := clampf(uv.y, 2.8, H - 2.6)
	var c := L.at(Vector3(L.PEG.x, 0, board_z()))
	return Transform3D(Basis(), c + Vector3(0, y + 0.8, 7.5)).looking_at(c + Vector3(0, y - 0.3, 0), Vector3.UP)


## Client: my drop point on the rail, and the stand's second LED (where it goes in / ROLLING).
func _draw_stand() -> void:
	if _marker == null:
		return
	var k := int(casino.me.get("ppos", 2))
	var near: bool = btn.engaged(id)
	_marker.visible = near
	if near:
		var me_p = btn._me()
		if me_p != null:
			_marker_mat.albedo_color = Color(me_p.color.r, me_p.color.g, me_p.color.b, 0.6)
			_marker_mat.emission = me_p.color
		_marker.position = board_point(Vector2(float(POS_U[k]), ENTRY_V + 0.15), 0) + Vector3(0, 0, DEPTH * 0.5 + 0.25)
	if info_led != null:
		info_led.status = "ROLLING..." if not my_ball().is_empty() else "DROP AT %d" % (k + 1)
		info_led.status_col = Color(1, 0.6, 0.85) if not my_ball().is_empty() else Color(0.6, 0.85, 1.0)
		info_led.redraw(0)


## (No card, no prompt line: the stand's LEDs, the marker on the rail and the slots say it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
