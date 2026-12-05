extends "res://scripts/lobby/casino/table.gd"
## COSMIC COOKOUT (casino.md 3.18): a real pinball machine in THE REC ROOM, against the north wall east of
## the archway. Dad's backyard barbecue has gone to space: flip the patties, light the coals, ride the SKY RAMP.
## The table itself (physics + rules) is casino/pinball_sim.gd; this node is the cabinet, the money, the
## network and the look.
##
## Play: aim at the cabinet ([LMB] Play), then press PLAY 10 / PLAY 25 / PLAY 50 on the lockdown bar: that many
## chips for a 3-ball game. You're stood at the machine (seated, frozen: your keys are the machine's) and the
## camera looks down the playfield. Flippers: LMB / A / Left / Left Shift / Z and RMB / D / Right / Right Shift /
## slash; pad LB or LT and RB or RT. Plunger: hold S / Down (pad: L-stick down or B), let go to launch. Nudge:
## W / Up (pad: L-stick up). Space / E (pad A / X) leaves. Game over: the score pays by the paytable on the
## apron (PAYTABLE), the knocker fires when you pass a level.
##
## Network (server-authoritative, responsive for the player): the player's own client runs the same
## deterministic sim (predicted) from the server's start state, steps it with its own inputs at once (no
## round trip before a flipper moves) and sends the input bits per tick to the server, which steps the
## authoritative sim with those bits at those ticks. The server waits for the inputs (up to MAXLAG behind its
## clock; then it steps on with the last bits: a stalled or lagging client can't hold the game), never runs
## ahead of real time, and sends its state back every SYNC_EVERY ticks: where the prediction differs (a late
## input, a lost packet) the client rewinds to the server's state and replays its inputs. The score, the drains
## and the payout are only ever the server's; the client can't send anything but flipper/plunger/nudge bits.
## Everyone else near the cabinet gets a small view packet (balls, flippers, lamps, sounds) 20 times a second.
## Fair play: one player at a time; nobody else can press its buttons, touch the player (casino/fair.gd), or
## change the game: the only inputs are the player's.

const Sim = preload("res://scripts/lobby/casino/pinball_sim.gd")
const Controls = preload("res://scripts/controls.gd")
const SPOT := Vector3(11.4, 0, 13.95)     # casino space: the cabinet's front edge, on the floor
const YAW := 0.0                          # (0: the player stands south of it, facing north; the backbox against the wall)
const PRICES := [10, 25, 50]
## The paytable: score -> payout (x the price). Measured by --lab=casino_pinball (bot players, docs/designs/casino.md).
const PAY := [[115000, 1], [270000, 2], [625000, 3]]
const TILT_DEG := 6.5
const FIELD_O := Vector3(0.0, 0.86, -0.08)   # cabinet space: the playfield's front edge, middle
const AHEAD := 6                          # server: ticks the client may be ahead of the server's clock
const MAXLAG := 30                        # server: ticks the server waits for a lagging client's inputs
const SYNC_EVERY := 6
const VIEW_EVERY := 3
const WATCH_R := 14.0
const HIST := 150                         # client: ticks of predicted states kept for rewinds
const HS_N := 5

# server
var sim                                   # the authoritative table
var player := 0                           # the player at the machine (0 = nobody)
var price := 0
var gid := 0                              # game id (packets from an old game are dropped)
var ins := {}                             # tick -> input bits from the player
var chead := 0                            # newest tick the player sent bits for
var frames := 0                           # server ticks since the game started
var last_bits := 0
var playing := false
var _sync_t := 0
var _view_t := 0
var _evq := PackedByteArray()             # events since the last view packet
var hs: Array = []                        # high scores [[name, score]]
var st := {"games": 0, "bet": 0, "paid": 0, "forced": 0, "late": 0, "syncs": 0, "abandoned": 0}
var lab_bot = null                        # labs / screenshots: a Sim.Bot plays for the player on the server
var lab_lag := 0                          # labs: the player client's inputs and syncs held back this many ticks
var lab_reports := {}                     # labs (server): what the net lab's clients saw

# client
var cs := {}                              # the machine's state for everyone: own, nm, on, price, hs, last
var psim = null                           # my predicted sim (my game, as a remote client)
var _pgid := 0
var _phist := {}                          # tick -> state array (predicted)
var _pins := {}                           # tick -> bits I applied
var corrections := 0                      # (labs) rewinds after a server sync
var resims := 0
var _outq: Array = []                     # (labs) delayed sends [due_tick, args]
var _inq: Array = []                      # (labs) delayed syncs
var _view = null                          # spectators: a Sim used as a display buffer
var _vgid := 0
var _vlamps := PackedByteArray()
var _vprev := {}                          # ball positions of the previous view packet (interpolation)
var _vt := 0.0
var _vtext := ""
var view_seen := {}                       # (labs) the last view: tick, score, phase
var _lshift := false
var _rshift := false

# visuals (client)
var root: Node3D
var field: Node3D
var _balls: Array = []
var _flip: Array = []
var _drops: Array = []
var _plunger: Node3D = null
var _lamps: Array = []                    # MeshInstance3D per lamp
var _lamp_on: Array = []
var _lamp_mat_on: Array = []
var _lamp_mat_off: Array = []
var _bump_caps: Array = []
var _dmd: Label3D = null
var _dmd2: Label3D = null
var _bulbs: Array = []
var _hs_l: Label3D = null
var _ramp: Curve3D = null
var _fbtn: Array = []                     # the flipper buttons on the cabinet sides
var _flash_l: OmniLight3D = null
var _attract_t := 0.0
var _mats := {}
var _knock_t := 0.0


func _init() -> void:
	id = "pinball"
	steps = PRICES.duplicate()
	bet_min = PRICES[0]
	bet_max = PRICES[-1]
	limit = PRICES[-1]


func xf() -> Transform3D:
	return Transform3D(Basis(Vector3.UP, deg_to_rad(YAW)), L.at(SPOT))


func w(v: Vector3) -> Vector3:
	return xf() * v


## A point on the playfield (sim u, v; h above the wood) in cabinet space.
static func fp(u: float, v: float, h := 0.0) -> Vector3:
	return Vector3(u - Sim.W * 0.5, h, -v)


## The field's transform in cabinet space (field space: X right, Y off the wood, -Z up the table).
static func field_xf() -> Transform3D:
	return Transform3D(Basis(Vector3.RIGHT, deg_to_rad(TILT_DEG)), FIELD_O)


## Where the player stands (cabinet space): seated (frozen) at the lockdown bar.
static func stand_local() -> Vector3:
	return Vector3(0.0, 1.0, 0.5)


func stand_pos() -> Vector3:
	return w(stand_local())


static func payout(p: int, score: int) -> int:
	var m := 0
	for t in PAY:
		if score >= int(t[0]):
			m = int(t[1])
	return p * m


static func levels() -> PackedInt64Array:
	var out := PackedInt64Array()
	for t in PAY:
		out.append(int(t[0]))
	return out


# ------------------------------------------------------------------ build (every peer)

func build() -> void:
	sim = Sim.new()
	sim.prizes = levels()
	root = Node3D.new()
	root.name = "Cabinet"
	root.transform = xf()
	add_child(root)
	# the body blocks walking through it (one box: legs, body and backbox)
	Build.collider(self, Vector3(0.78, 1.9, 1.45), w(Vector3(0, 0.95, -0.745)), YAW)
	# the PLAY buttons on the lockdown bar (aim at them from where you stand)
	for k in PRICES.size():
		var px := -0.17 + k * 0.17
		btn.add(self, "g%d" % PRICES[k], root, Buttons.face(Vector3(px, 0.875, 0.035), Vector3(0, 0, 1), Vector3(0, 1, 0)),
			{"glyph": "PLAY %d" % PRICES[k], "label": "PLAY %d CHIPS (3 BALLS)" % PRICES[k], "color": [Color(0.4, 0.9, 1.0), Color(1.0, 0.8, 0.2), Color(1.0, 0.35, 0.3)][k],
			"size": Vector3(0.14, 0.035, 0.07), "glyph_h": 0.028})
	if Net.dedicated:
		return
	_build_cabinet()
	field = Node3D.new()
	field.name = "Field"
	field.transform = field_xf()
	root.add_child(field)
	_build_field()
	_build_backbox()
	_draw_idle()


func server_start() -> void:
	hs = _load_hs()
	_send_state()


# ------------------------------------------------------------------ materials

func _m(c: Color, rough := 0.6, metal := 0.0, glow := 0.0) -> StandardMaterial3D:
	var k := "%s/%.2f/%.2f/%.2f" % [c.to_html(), rough, metal, glow]
	if not _mats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = c
		m.roughness = rough
		m.metallic = metal
		if c.a < 0.99:
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		if glow > 0.0:
			m.emission_enabled = true
			m.emission = c
			m.emission_energy_multiplier = glow
		_mats[k] = m
	return _mats[k]


func _box(p: Node, size: Vector3, pos: Vector3, mat: Material, rot := Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = mat
	mi.position = pos
	mi.rotation = rot
	p.add_child(mi)
	return mi


func _cyl(p: Node, r: float, h: float, pos: Vector3, mat: Material, r2 := -1.0, seg := 20) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r if r2 < 0.0 else r2
	cm.height = h
	cm.radial_segments = seg
	cm.rings = 1
	mi.mesh = cm
	mi.material_override = mat
	mi.position = pos
	p.add_child(mi)
	return mi


func _flat_label(p: Node, text: String, pos: Vector3, h: float, col: Color, yaw := 0.0) -> Label3D:
	var l := Label3D.new()
	l.text = text
	l.font_size = 48
	l.pixel_size = h / 48.0
	l.modulate = col
	l.outline_size = 8
	l.outline_modulate = Color(0.02, 0.02, 0.06)
	l.double_sided = false
	l.position = pos
	l.rotation = Vector3(-PI * 0.5, yaw, 0)
	l.render_priority = 1
	p.add_child(l)
	return l


# ------------------------------------------------------------------ the cabinet

const WOOD := Color(0.13, 0.08, 0.22)
const TRIM := Color(0.95, 0.55, 0.12)
const CHROME := Color(0.85, 0.86, 0.9)


func _build_cabinet() -> void:
	var body := _m(WOOD, 0.55)
	var chrome := _m(CHROME, 0.2, 0.9)
	var art := _m(Color(0.95, 0.45, 0.1), 0.5)
	# the body: a box under the playfield, its top following the tilt
	var b := _box(root, Vector3(0.74, 0.34, 1.42), Vector3(0, 0.0, 0), body)
	b.transform = Transform3D(Basis(Vector3.RIGHT, deg_to_rad(TILT_DEG)), Vector3(0, 0.74, -0.72))
	# side art stripes (flames) and the orange trim along the top edges
	for s in [-1.0, 1.0]:
		var stripe := _box(root, Vector3(0.006, 0.07, 1.3), Vector3(s * 0.373, 0.0, 0), art)
		stripe.transform = Transform3D(Basis(Vector3.RIGHT, deg_to_rad(TILT_DEG)), Vector3(s * 0.373, 0.72, -0.72))
		var rail := _box(root, Vector3(0.05, 0.05, 1.44), Vector3.ZERO, chrome)
		rail.transform = Transform3D(Basis(Vector3.RIGHT, deg_to_rad(TILT_DEG)), Vector3(s * 0.35, 0.925, -0.72))
		# legs (chrome) with feet
		for z in [-0.05, -1.36]:
			_box(root, Vector3(0.06, 0.6, 0.06), Vector3(s * 0.33, 0.3, z), chrome)
			_box(root, Vector3(0.1, 0.03, 0.1), Vector3(s * 0.33, 0.015, z), chrome)
		# the flipper buttons on the sides, by your hands
		var fb := _cyl(root, 0.018, 0.02, Vector3(s * 0.375, 0.86, -0.12), _m(Color(1.0, 0.85, 0.2), 0.3, 0.0, 0.6))
		fb.rotation = Vector3(0, 0, PI * 0.5)
		_fbtn.append(fb)
	# the front: coin door and the lockdown bar
	_box(root, Vector3(0.74, 0.34, 0.03), Vector3(0, 0.75, 0.0), body)
	_box(root, Vector3(0.3, 0.17, 0.012), Vector3(0, 0.69, 0.018), _m(Color(0.2, 0.2, 0.22), 0.35, 0.8))
	for k in 2:
		_box(root, Vector3(0.05, 0.03, 0.012), Vector3(-0.06 + k * 0.12, 0.73, 0.025), _m(Color(1.0, 0.2, 0.15), 0.4, 0.0, 1.5))
	_box(root, Vector3(0.78, 0.05, 0.14), Vector3(0, 0.955, -0.01), chrome)
	# the plunger knob (front right; it slides out as you pull)
	_plunger = Node3D.new()
	_plunger.position = Vector3(0.25, 0.86, 0.02)
	root.add_child(_plunger)
	var rod := _cyl(_plunger, 0.006, 0.1, Vector3(0, 0, 0.05), chrome)
	rod.rotation = Vector3(PI * 0.5, 0, 0)
	var knob := _cyl(_plunger, 0.02, 0.03, Vector3(0, 0, 0.1), _m(Color(1, 0.3, 0.2), 0.3, 0.2, 0.3))
	knob.rotation = Vector3(PI * 0.5, 0, 0)
	# the glass over the playfield (barely there) and the apron
	# the backbox neck
	_box(root, Vector3(0.74, 0.12, 0.26), Vector3(0, 1.0, -1.3), body)
	# a light inside the cabinet over the playfield (the GI) and a flasher for the big moments
	if DisplayServer.get_name() != "headless":
		var gi := OmniLight3D.new()
		gi.position = Vector3(0, 1.25, -0.6)
		gi.light_color = Color(1.0, 0.92, 0.8)
		gi.light_energy = 0.45
		gi.omni_range = 1.2
		gi.shadow_enabled = false
		root.add_child(gi)
		_flash_l = OmniLight3D.new()
		_flash_l.position = Vector3(0, 1.2, -0.9)
		_flash_l.light_color = Color(1.0, 0.5, 0.15)
		_flash_l.light_energy = 0.0
		_flash_l.omni_range = 2.5
		_flash_l.shadow_enabled = false
		root.add_child(_flash_l)


# ------------------------------------------------------------------ the playfield

const SPACE := Color(0.04, 0.05, 0.2)


func _build_field() -> void:
	var W: float = Sim.W
	var H: float = Sim.H
	# the wood: a deep-space board with a sunset band and a lawn at the flipper end
	_box(field, Vector3(0.62, 0.02, H + 0.08), fp(W * 0.5, H * 0.5 - 0.02, -0.01), _m(SPACE, 0.7))
	_box(field, Vector3(0.46, 0.002, 0.28), fp(0.238, 0.15, 0.0005), _m(Color(0.12, 0.42, 0.16), 0.8))      # the lawn
	_box(field, Vector3(0.46, 0.002, 0.06), fp(0.238, 0.31, 0.0006), _m(Color(0.75, 0.3, 0.12), 0.8))       # sunset
	_box(field, Vector3(0.46, 0.002, 0.05), fp(0.238, 0.36, 0.0006), _m(Color(0.55, 0.15, 0.35), 0.8))
	# a picket fence along the lawn
	for k in 14:
		_box(field, Vector3(0.008, 0.002, 0.03), fp(0.07 + k * 0.026, 0.27, 0.0012), _m(Color(0.95, 0.95, 0.9), 0.8))
	# a ringed planet in the middle (it's a giant meatball) and stars
	_cyl(field, 0.045, 0.002, fp(0.238, 0.595, 0.0008), _m(Color(0.55, 0.28, 0.16), 0.7))
	for q in [Vector3(0.225, 0.6, 0.012), Vector3(0.25, 0.585, 0.009), Vector3(0.245, 0.615, 0.007)]:
		_cyl(field, q.z, 0.002, fp(q.x, q.y, 0.0012), _m(Color(0.4, 0.18, 0.1), 0.8))
	# nebula swirls (purple / teal) up the board
	for q in [Vector3(0.12, 0.72, 0.06), Vector3(0.36, 0.9, 0.05), Vector3(0.33, 0.45, 0.045), Vector3(0.1, 0.95, 0.04)]:
		_cyl(field, q.z, 0.001, fp(q.x, q.y, 0.0006), _m(Color(0.22, 0.1, 0.4) if q.x < 0.2 else Color(0.06, 0.22, 0.35), 0.8))
	var rs := RandomNumberGenerator.new()
	rs.seed = 7
	for k in 70:
		var u := rs.randf_range(0.03, 0.46)
		var v := rs.randf_range(0.42, 1.06)
		_box(field, Vector3(0.004, 0.002, 0.004), fp(u, v, 0.0008), _m(Color(1, 1, 0.9), 0.5, 0.0, 0.5))
	# walls and rubbers from the sim's own geometry
	var segs: PackedFloat64Array = Sim.segs
	var wall := _m(Color(0.82, 0.82, 0.86), 0.25, 0.85)
	var rubber := _m(Color(0.97, 0.97, 0.95), 0.6)
	var sling_m := _m(Color(1.0, 0.95, 0.9), 0.5, 0.0, 0.2)
	for i in segs.size() / 7:
		var o := i * 7
		var a := Vector2(segs[o], segs[o + 1])
		var b := Vector2(segs[o + 2], segs[o + 3])
		var kind := int(segs[o + 5])
		var ln := a.distance_to(b)
		if ln < 0.001:
			continue
		var mid := (a + b) * 0.5
		var ang := atan2(b.y - a.y, b.x - a.x)
		var t := 0.004 if kind == 0 else 0.007
		var h := 0.03 if kind == 0 else 0.022
		var mat: Material = wall if kind == 0 else (sling_m if kind == 2 else rubber)
		if kind == 3:
			mat = _m(Color(0.9, 0.9, 0.95), 0.2, 0.9)
			h = 0.004
			t = 0.003
		var mi := _box(field, Vector3(ln, h, t), fp(mid.x, mid.y, h * 0.5 if kind != 3 else 0.02), mat)
		mi.rotation.y = ang
	# the slingshots' plastic tops (coloured triangles)
	for side in 2:
		var ax: float = 0.082 if side == 0 else Sim.mx(0.082)
		var cx: float = 0.127 if side == 0 else Sim.mx(0.127)
		var pts := PackedVector3Array([fp(ax, 0.31, 0.024), fp(ax, 0.236, 0.024), fp(cx, 0.207, 0.024)])
		_tri(field, pts, _m(Color(1.0, 0.45, 0.1, 0.85), 0.4, 0.0, 0.4))
	# posts and the pop bumpers
	var circs: PackedFloat64Array = Sim.circs
	for j in circs.size() / 5:
		var o := j * 5
		var c := Vector2(circs[o], circs[o + 1])
		var r: float = circs[o + 2]
		if int(circs[o + 4]) >= 0:
			_bumper(c, r, int(circs[o + 4]))
		elif r > 0.004:
			_cyl(field, r, 0.026, fp(c.x, c.y, 0.013), _m(Color(1.0, 0.85, 0.2), 0.3, 0.6))
			_cyl(field, r + 0.003, 0.008, fp(c.x, c.y, 0.012), rubber)
	# the drop targets (B-U-N)
	for j in 3:
		var dt := _box(field, Vector3(Sim.DROP_HW * 2.0 - 0.002, 0.03, 0.007), fp(Sim.DROPS[j], Sim.DROP_Y, 0.015), _m(Color(1.0, 0.85, 0.15), 0.4, 0.0, 0.25))
		_flat_label(dt, "BUN"[j], Vector3(0, 0.0, 0.0045), 0.02, Color(0.3, 0.1, 0.05)).rotation = Vector3.ZERO
		_drops.append(dt)
	# the GRILL saucer: a dark cup with a grill grate
	_cyl(field, 0.018, 0.002, fp(Sim.SAUCER.x, Sim.SAUCER.y, 0.0015), _m(Color(0.02, 0.02, 0.02), 0.9))
	for k in 3:
		_box(field, Vector3(0.03, 0.002, 0.002), fp(Sim.SAUCER.x, Sim.SAUCER.y - 0.008 + k * 0.008, 0.0025), _m(Color(0.5, 0.5, 0.5), 0.3, 0.8))
	# the plunger tip in the shooter lane
	# the flippers
	for s in 2:
		var pv := Node3D.new()
		var p: Vector2 = Sim.PIVOTS[s]
		pv.position = fp(p.x, p.y, 0.0)
		field.add_child(pv)
		var body := Node3D.new()
		pv.add_child(body)
		var white := _m(Color(0.97, 0.97, 0.97), 0.35)
		var red := _m(Color(0.9, 0.12, 0.1), 0.6)
		_cyl(body, Sim.FL_RP, 0.02, Vector3(0, 0.012, 0), white)
		_cyl(body, Sim.FL_RT, 0.02, Vector3(Sim.FL_LEN, 0.012, 0), white)
		var mid := _box(body, Vector3(Sim.FL_LEN, 0.02, (Sim.FL_RP + Sim.FL_RT)), Vector3(Sim.FL_LEN * 0.5, 0.012, 0), white)
		mid.scale = Vector3(1, 1, 1)
		_box(body, Vector3(Sim.FL_LEN, 0.008, (Sim.FL_RP + Sim.FL_RT) + 0.003), Vector3(Sim.FL_LEN * 0.5, 0.012, 0), red)
		_cyl(field, 0.004, 0.026, fp(p.x, p.y, 0.013), _m(CHROME, 0.2, 0.9))
		_flip.append(pv)
	# the SKY RAMP: a chrome wireform from the ramp's mouth up over the top and down to the left inlane
	_ramp = Curve3D.new()
	for q in [Vector3(0.395, 0.62, 0.0), Vector3(0.395, 0.72, 0.035), Vector3(0.39, 0.86, 0.085), Vector3(0.3, 0.96, 0.12), Vector3(0.18, 0.97, 0.12),
			Vector3(0.09, 0.9, 0.105), Vector3(0.045, 0.78, 0.085), Vector3(0.05, 0.6, 0.06), Vector3(0.0625, 0.45, 0.03), Vector3(0.0625, 0.34, 0.004)]:
		_ramp.add_point(fp(q.x, q.y, q.z))
	_ramp.bake_interval = 0.01
	var rail := _m(Color(0.9, 0.92, 0.98), 0.15, 1.0)
	var n := 48
	var prev := []
	for k in n + 1:
		var f := float(k) / n
		var c := _ramp.sample_baked(f * _ramp.get_baked_length())
		var c2 := _ramp.sample_baked(minf(1.0, f + 0.01) * _ramp.get_baked_length())
		var dir := (c2 - c).normalized() if c2 != c else Vector3(0, 0, -1)
		var side := dir.cross(Vector3.UP).normalized() * 0.016
		var pts := [c + side + Vector3(0, R_RAIL, 0), c - side + Vector3(0, R_RAIL, 0)]
		if not prev.is_empty():
			for r in 2:
				_rod(field, prev[r], pts[r], 0.002, rail)
		if k % 8 == 4 and c.y > 0.03:
			_rod(field, c, c - Vector3(0, c.y, 0), 0.0025, rail)   # (a post down to the wood)
		prev = pts
	_flat_label(field, "SKY RAMP", fp(0.395, 0.585, 0.002), 0.016, Color(0.5, 1.0, 0.6), 0.0)
	_flat_label(field, "GRILL", fp(Sim.SAUCER.x + 0.035, Sim.SAUCER.y - 0.025, 0.002), 0.014, Color(1.0, 0.7, 0.3))
	_flat_label(field, "ORBIT", fp(0.0425, 0.53, 0.002), 0.011, Color(0.5, 1.0, 0.6), PI * 0.5)
	_flat_label(field, "KICK\nBACK", fp(0.0275, 0.125, 0.002), 0.008, Color(0.6, 1.0, 0.5), PI * 0.5)
	_flat_label(field, "COSMIC COOKOUT", fp(0.238, 0.205, 0.002), 0.022, Color(1.0, 0.85, 0.3))
	_flat_label(field, "SHOOT AGAIN", fp(0.238, 0.062, 0.002), 0.011, Color(1.0, 0.5, 0.4))
	for k in 3:
		_flat_label(field, "BBQ"[k], fp(Sim.LANES[k], 0.99, 0.002), 0.02, Color(1.0, 0.85, 0.3))
	# the inserts (lamps)
	for i in Sim.LAMPS.size():
		var lp: Array = Sim.LAMPS[i]
		var col: Color = Sim.LAMP_COLS[int(lp[3])]
		_lamp_mat_on.append(_m(col.lightened(0.2), 0.3, 0.0, 4.0))
		_lamp_mat_off.append(_m(col.darkened(0.72), 0.5))
		var nm: String = lp[0]
		var mi: MeshInstance3D
		if nm.begins_with("b") and nm.length() == 2:
			mi = _bump_caps[int(nm.substr(1))]
		elif nm.begins_with("arrow"):
			mi = _arrow(Vector2(lp[1], lp[2]), {"arrow_c": PI * 0.75, "arrow_l": PI * 0.55, "arrow_r": PI * 0.5}[nm])
		else:
			mi = _cyl(field, 0.0105 if nm.length() > 2 else 0.009, 0.002, fp(lp[1], lp[2], 0.0016), _lamp_mat_off[i], -1.0, 14)
		_lamps.append(mi)
		_lamp_on.append(false)
	for k in 4:
		var l: Array = Sim.LAMPS[17 + k]
		_flat_label(field, "%dX" % (k + 2), fp(l[1], l[2] - 0.016, 0.002), 0.008, Color(1, 1, 1))
	for k in 5:
		var l: Array = Sim.LAMPS[21 + k]
		_flat_label(field, (Sim.MISSIONS[k][0] as String).split(" ")[-1], fp(l[1], l[2] + 0.014, 0.002), 0.007, Color(1, 0.8, 1))
	# the balls
	for i in Sim.MAX_BALLS:
		var mi := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = Sim.R
		sm.height = Sim.R * 2.0
		sm.radial_segments = 16
		sm.rings = 8
		mi.mesh = sm
		mi.material_override = _m(Color(0.92, 0.93, 0.97), 0.12, 1.0)
		mi.visible = false
		field.add_child(mi)
		_balls.append(mi)
	# the paytable card on the apron (bottom right)
	var pay := "PAYTABLE\n"
	for t in PAY:
		pay += "%s  x%d\n" % [Sim.fmt(int(t[0])), int(t[1])]
	_flat_label(field, pay.strip_edges(), fp(0.37, 0.07, 0.002), 0.009, Color(1, 0.95, 0.8))


const R_RAIL := 0.012


func _rod(p: Node, a: Vector3, b: Vector3, r: float, mat: Material) -> void:
	var ln := a.distance_to(b)
	if ln < 0.0005:
		return
	var mi := _cyl(p, r, ln, (a + b) * 0.5, mat, -1.0, 6)
	var y := (b - a).normalized()
	var x := y.cross(Vector3.FORWARD if absf(y.dot(Vector3.FORWARD)) < 0.9 else Vector3.RIGHT).normalized()
	mi.basis = Basis(x, y, x.cross(y))


func _tri(p: Node, pts: PackedVector3Array, mat: Material) -> void:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for q in [pts[0], pts[2], pts[1], pts[0], pts[1], pts[2]]:
		st.add_vertex(q)
	st.generate_normals()
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	p.add_child(mi)


func _arrow(at: Vector2, ang: float) -> MeshInstance3D:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var d := Vector2(cos(ang), sin(ang))
	var n := Vector2(-d.y, d.x)
	var tip := at + d * 0.018
	var l := at - d * 0.01 + n * 0.011
	var r := at - d * 0.01 - n * 0.011
	for q in [tip, r, l]:
		st.add_vertex(fp(q.x, q.y, 0.0016))
	st.generate_normals()
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	field.add_child(mi)
	return mi


func _bumper(c: Vector2, r: float, k: int) -> void:
	_cyl(field, r, 0.012, fp(c.x, c.y, 0.006), _m(Color(0.95, 0.95, 0.95), 0.4))                 # the base
	_cyl(field, r * 0.92, 0.012, fp(c.x, c.y, 0.018), _m(Color(0.15, 0.15, 0.2), 0.3, 0.7))       # the ring
	var cap := _cyl(field, r * 0.95, 0.012, fp(c.x, c.y, 0.03), _m(Color(1.0, 0.3, 0.15), 0.4), r * 0.8)
	_flat_label(field, "HOT", fp(c.x, c.y, 0.0365), 0.012, Color(1, 1, 0.9))
	_bump_caps.append(cap)
	cap.set_meta("k", k)


# ------------------------------------------------------------------ the backbox

func _build_backbox() -> void:
	var bb := Node3D.new()
	bb.name = "Backbox"
	bb.position = Vector3(0, 1.06, -1.32)
	bb.rotation.x = deg_to_rad(-8.0)   # (leans back a little, toward the wall)
	root.add_child(bb)
	_box(bb, Vector3(0.76, 0.8, 0.24), Vector3(0, 0.4, -0.1), _m(WOOD, 0.55))
	# the backglass: a starry sky, the moon's barbecue, the title
	_box(bb, Vector3(0.68, 0.72, 0.01), Vector3(0, 0.42, 0.025), _m(Color(0.06, 0.03, 0.18), 0.6, 0.0, 0.3))
	var rs := RandomNumberGenerator.new()
	rs.seed = 3
	for k in 40:
		_box(bb, Vector3(0.006, 0.006, 0.004), Vector3(rs.randf_range(-0.32, 0.32), rs.randf_range(0.28, 0.76), 0.031), _m(Color(1, 1, 0.85), 0.5, 0.0, 1.2))
	# the moon (a grey disc) with Dad on it at a grill, a rocket-shaped spatula
	var moon := _cyl(bb, 0.17, 0.008, Vector3(0.12, 0.33, 0.033), _m(Color(0.75, 0.75, 0.8), 0.8, 0.0, 0.25))
	moon.rotation.x = PI * 0.5
	for c in [Vector3(0.06, 0.38, 0.038), Vector3(0.18, 0.28, 0.038), Vector3(0.2, 0.4, 0.038)]:
		var cr := _cyl(bb, 0.025, 0.004, c, _m(Color(0.55, 0.55, 0.6), 0.9))
		cr.rotation.x = PI * 0.5
	# the grill (a kettle) and Dad (helmet, apron)
	var kettle := _cyl(bb, 0.05, 0.006, Vector3(-0.1, 0.32, 0.04), _m(Color(0.1, 0.1, 0.12), 0.4, 0.5))
	kettle.rotation.x = PI * 0.5
	_box(bb, Vector3(0.012, 0.08, 0.004), Vector3(-0.13, 0.25, 0.04), _m(Color(0.1, 0.1, 0.12), 0.4))
	_box(bb, Vector3(0.012, 0.08, 0.004), Vector3(-0.07, 0.25, 0.04), _m(Color(0.1, 0.1, 0.12), 0.4))
	for k in 3:
		_box(bb, Vector3(0.02, 0.05, 0.004), Vector3(-0.12 + k * 0.02, 0.38, 0.042), _m(Color(1.0, 0.45 + k * 0.15, 0.1), 0.5, 0.0, 2.5))   # flames
	_box(bb, Vector3(0.07, 0.11, 0.004), Vector3(-0.22, 0.3, 0.04), _m(Color(0.95, 0.95, 1.0), 0.6, 0.0, 0.2))       # the suit
	_box(bb, Vector3(0.06, 0.06, 0.004), Vector3(-0.22, 0.29, 0.043), _m(Color(1.0, 0.3, 0.4), 0.6))                  # KISS THE COOK apron
	var helmet := _cyl(bb, 0.038, 0.004, Vector3(-0.22, 0.4, 0.04), _m(Color(0.6, 0.85, 1.0, 0.9), 0.1, 0.3, 0.6))
	helmet.rotation.x = PI * 0.5
	_box(bb, Vector3(0.012, 0.07, 0.004), Vector3(-0.17, 0.36, 0.042), _m(CHROME, 0.3, 0.8)).rotation.z = -0.6       # the spatula
	# a burger patty orbiting
	var patty := _cyl(bb, 0.025, 0.004, Vector3(0.27, 0.6, 0.04), _m(Color(0.45, 0.25, 0.12), 0.8, 0.0, 0.3))
	patty.rotation.x = PI * 0.5
	# the title
	var t := Label3D.new()
	t.text = "COSMIC\nCOOKOUT"
	t.font_size = 96
	t.pixel_size = 0.0011
	t.line_spacing = -18
	t.modulate = Color(1.0, 0.75, 0.2) * 1.6
	t.outline_size = 18
	t.outline_modulate = Color(0.7, 0.1, 0.05)
	t.double_sided = false
	t.position = Vector3(-0.06, 0.63, 0.045)
	t.rotation.z = 0.06
	bb.add_child(t)
	# the score display (an orange dot-matrix window) under the art
	_box(bb, Vector3(0.6, 0.14, 0.01), Vector3(0, 0.1, 0.03), _m(Color(0.02, 0.01, 0.0), 0.9))
	_dmd = Label3D.new()
	_dmd.font_size = 64
	_dmd.pixel_size = 0.0008
	_dmd.modulate = Color(1.0, 0.5, 0.08) * 1.5
	_dmd.outline_size = 0
	_dmd.double_sided = false
	_dmd.alpha_cut = Label3D.ALPHA_CUT_DISCARD
	_dmd.position = Vector3(0, 0.1, 0.037)
	_dmd.line_spacing = -6
	_dmd.width = 700
	_dmd.autowrap_mode = TextServer.AUTOWRAP_OFF
	bb.add_child(_dmd)
	# chaser bulbs round the glass
	for k in 26:
		var u := float(k) / 26.0
		var p: Vector3
		if u < 0.3:
			p = Vector3(-0.35 + u / 0.3 * 0.7, 0.8, 0.04)
		elif u < 0.5:
			p = Vector3(0.35, 0.8 - (u - 0.3) / 0.2 * 0.62, 0.04)
		elif u < 0.8:
			p = Vector3(0.35 - (u - 0.5) / 0.3 * 0.7, 0.18, 0.04)
		else:
			p = Vector3(-0.35, 0.18 + (u - 0.8) / 0.2 * 0.62, 0.04)
		var b := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.009
		sm.height = 0.018
		sm.radial_segments = 8
		sm.rings = 4
		b.mesh = sm
		b.position = p
		bb.add_child(b)
		_bulbs.append(b)
	# the high-score card on the backbox's side panel, facing the room (TODAY'S... no: all-time GRILLMASTERS)
	_hs_l = Label3D.new()
	_hs_l.font_size = 40
	_hs_l.pixel_size = 0.0011
	_hs_l.modulate = Color(1, 0.9, 0.6)
	_hs_l.outline_size = 6
	_hs_l.outline_modulate = Color(0.05, 0.02, 0.1)
	_hs_l.double_sided = false
	_hs_l.position = Vector3(0.385, 0.45, -0.1)
	_hs_l.rotation.y = PI * 0.5
	bb.add_child(_hs_l)
	_box(bb, Vector3(0.004, 0.5, 0.22), Vector3(0.382, 0.45, -0.1), _m(Color(0.05, 0.02, 0.12), 0.8))


# ------------------------------------------------------------------ server: the money and the machine

func betting_open() -> bool:
	return not playing


func in_range(p) -> bool:
	return p.peer_id == player and p.global_position.distance_to(stand_pos()) < 2.5


func legal(kind: String) -> bool:
	return kind == "game"


func owner_of(_place: String) -> int:
	if player != 0:
		return player
	for o in btn.inside:
		if str(btn.inside[o].tid) == id:
			return int(o)
	return 0


func button_enabled(pid: int, _bid: String) -> bool:
	if player != 0 and player != pid:
		return false   # someone else's machine: hands off
	return not playing


func on_button(pid: int, bid: String) -> void:
	if not bid.begins_with("g") or playing:
		return
	var pr := int(bid.substr(1))
	if not PRICES.has(pr):
		return
	player = pid
	var err: String = casino.try_bet(pid, id, "game", pr)
	if err == "balance":
		casino.pity_check(pid)
		casino.pop(pid, w(Vector3(0, 1.5, 0.1)), "NOT ENOUGH CHIPS", casino.POP_RED, 0.8)
	_send_state()


## The chips are in escrow: the game starts.
func on_bet(pid: int, _kind: String, amount: int) -> void:
	var p = game.players_by_peer.get(pid)
	player = pid
	price = amount
	gid += 1
	playing = true
	ins.clear()
	chead = 0
	frames = 0
	last_bits = 0
	_sync_t = 0
	_view_t = 0
	_evq.clear()
	st.games += 1
	st.bet += amount
	var seed_v := randi()
	sim.new_game(seed_v, levels())
	if OS.get_cmdline_user_args().has("--pinball-bot"):
		lab_bot = Sim.Bot.new(0.85, seed_v)   # (screenshots: a bot plays)
	if p != null and not casino.seats.has(pid):
		casino.sit(p, id, 0, Transform3D(Basis(Vector3.UP, deg_to_rad(YAW)), stand_pos()))
	to_peer(pid, "_c_start", [gid, sim.to_array(), frames])
	_send_state()


## The game is over (or abandoned): pay by the score, high scores.
func _finish(why: String) -> void:
	if not playing:
		return
	playing = false
	var score: int = sim.score
	var pay := payout(price, score)
	if why == "over":
		_send_sync()   # (the player's prediction ends on the server's own last state)
	casino.settle(id, player, price, pay, true)
	st.paid += pay
	if why != "over":
		st.abandoned += 1
		sim.phase = Sim.P_OVER
	var nm: String = mode.pname_of(player) if mode != null else "?"
	if _hs_add(nm, score):
		_save_hs()
	if pay >= price * 3:
		callout("%s scored %s on COSMIC COOKOUT!" % [nm, Sim.fmt(score)])
	if _closing:
		return   # (the lobby is closing: nobody to show it to)
	_send_view(true)
	bcast("_c_over", [gid, score, pay, price])
	_send_state()


## Leaving mid-game (stood up, walked off, dropped): the game ends there and pays what the score has reached.
func _abandon() -> void:
	_finish("left")


func on_stand(pid: int, _idx: int) -> void:
	if pid == player:
		_abandon()
		btn.drop(pid)
		player = 0
		_send_state()


func on_gone(_pid: int) -> bool:
	return false   # (a game under way is riding: tick() ends it and pays the score so far)


var _closing := false


func cash_up() -> void:
	_closing = true
	_abandon()


func teardown() -> void:
	playing = false
	player = 0


func tick(dt: float) -> void:
	if player != 0:
		var p = game.players_by_peer.get(player)
		var gone: bool = p == null or not is_instance_valid(p)
		var away: bool = not gone and not casino.seats.has(player) and str(btn.in_of(player).get("tid", "")) != id
		if gone or away:
			_abandon()
			if not gone and casino.seats.has(player):
				casino.stand(p)
			player = 0
			_send_state()
		elif casino.seats.has(player) and casino.pressed_of(player) & 1:
			casino.stand(p)   # ({jump} at the machine: up and away (on_stand ends a game under way))
			btn.drop(player)
	if not playing:
		return
	frames += 1
	_server_steps()
	if sim.phase == Sim.P_OVER:
		_finish("over")
		return
	_sync_t += 1
	if _sync_t >= SYNC_EVERY:
		_sync_t = 0
		_send_sync()
	_view_t += 1
	if _view_t >= VIEW_EVERY:
		_view_t = 0
		_send_view(false)


## Step the authoritative sim with the player's bits: as far as they've sent (never ahead of the clock), or on
## with the last bits once they're MAXLAG behind.
func _server_steps() -> void:
	var local: bool = player == Net.my_id() and not Net.dedicated
	if lab_bot != null:
		ins[sim.tick + 1] = lab_bot.bits(sim)
		chead = sim.tick + 1
	elif local:
		ins[sim.tick + 1] = read_bits()
		chead = sim.tick + 1
	var n := 0
	while n < 6 and sim.tick < mini(chead, frames + AHEAD):
		_step_one()
		n += 1
	while n < 6 and sim.tick < frames - MAXLAG:
		st.forced += 1
		_step_one()
		n += 1


func _step_one() -> void:
	var t: int = sim.tick + 1
	var b: int = int(ins.get(t, last_bits))
	ins.erase(t)
	last_bits = b
	sim.step(b)
	for e in sim.ev:
		if _evq.size() < 120:
			_evq.append(int(e[0]))
			_evq.append(clampi(int(e[1]), 0, 255))
	if Net.dedicated or player != Net.my_id() or lab_bot != null:
		sim.ev.clear()   # (the host's own game plays its sounds from sim.ev in _process)


@rpc("any_peer", "call_remote", "unreliable_ordered")
func s_in(g: int, head: int, bits: PackedByteArray) -> void:
	if not multiplayer.is_server():
		return
	_s_in(multiplayer.get_remote_sender_id(), g, head, bits)


func _s_in(pid: int, g: int, head: int, bits: PackedByteArray) -> void:
	if pid != player or g != gid or not playing:
		return
	if head > frames + AHEAD + 120:
		return   # (nonsense: way ahead of the clock)
	for k in bits.size():
		var t := head - bits.size() + 1 + k
		if t <= sim.tick:
			if k == bits.size() - 1:
				st.late += 1
			continue
		ins[t] = int(bits[k]) & 15
	chead = maxi(chead, head)


@rpc("any_peer", "call_remote", "reliable")
func s_quit() -> void:
	if not multiplayer.is_server():
		return
	var pid := multiplayer.get_remote_sender_id()
	_quit(pid)


func _quit(pid: int) -> void:
	if pid != player:
		return
	var p = game.players_by_peer.get(pid)
	if p != null and casino.seats.has(pid):
		casino.stand(p)   # (on_stand ends the game)
	else:
		on_stand(pid, 0)


func _send_sync() -> void:
	if player == Net.my_id() or lab_bot != null:
		return
	st.syncs += 1
	to_peer(player, "_c_sync", [gid, sim.to_array(), frames])


## The view packet (everyone near the cabinet but the player): balls, flippers, plunger, lamps, events.
func _send_view(final: bool) -> void:
	var buf := StreamPeerBuffer.new()
	buf.put_u32(sim.tick)
	buf.put_u8(sim.phase)
	buf.put_u8(sim.ball_n)
	buf.put_64(sim.score)
	buf.put_u8(sim.drops)
	buf.put_u8(int(sim.pull * 255.0))
	buf.put_16(int(sim.fa[0] * 10000.0))
	buf.put_16(int(sim.fa[1] * 10000.0))
	var nb := 0
	for i in Sim.MAX_BALLS:
		if sim.bst[i] != 0:
			nb += 1
	buf.put_u8(nb)
	for i in Sim.MAX_BALLS:
		if sim.bst[i] != 0:
			buf.put_u8(sim.bst[i])
			buf.put_16(int(clampf(sim.bx[i], -0.1, 1.5) * 20000.0) - 10000)
			buf.put_16(int(clampf(sim.by[i] if sim.bst[i] != 3 else sim.bt[i], -0.1, 1.5) * 20000.0) - 10000)
	var lb: PackedByteArray = sim.lamp_bits()
	buf.put_u8(lb.size())
	buf.put_data(lb)
	buf.put_u8(_evq.size() / 2)
	buf.put_data(_evq)
	_evq.clear()
	buf.put_utf8_string(sim.display_text())
	var pkt := buf.data_array
	for q in inside_players():
		var pid: int = q.peer_id
		if pid == player and lab_bot == null:
			continue
		if q.global_position.distance_to(w(Vector3(0, 1, -0.6))) > WATCH_R and not final:
			continue
		to_peer(pid, "_c_view", [gid, pkt])


## The machine's state for everyone (reliable, on changes): who's playing, the high scores, the last game.
func _send_state() -> void:
	if not is_inside_tree():
		return
	var s := {"own": player, "nm": mode.pname_of(player) if player != 0 and mode != null else "", "on": playing, "price": price, "gid": gid,
		"hs": hs.duplicate(true), "last": cs.get("last", 0)}
	if not playing and sim.phase == Sim.P_OVER:
		s["last"] = sim.score
	bcast("_c_st", [s])


func on_join(pid: int) -> void:
	_send_state.call_deferred()
	if pid == 0:
		pass


# ------------------------------------------------------------------ high scores (server, saved)

func _hs_path() -> String:
	return "user://pinball_scores%s.json" % Net.Wallet.lab_tag()


func _load_hs() -> Array:
	var f := FileAccess.open(_hs_path(), FileAccess.READ)
	var d = JSON.parse_string(f.get_as_text()) if f != null else null
	if d is Array:
		return d
	return [["DAD", 400000], ["GRANDMA", 250000], ["UNCLE RICK", 150000], ["EARL", 100000], ["DALE", 50000]]


func _save_hs() -> void:
	var f := FileAccess.open(_hs_path(), FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(hs))


func _hs_add(nm: String, score: int) -> bool:
	if score <= 0:
		return false
	if hs.size() >= HS_N and score <= int(hs[-1][1]):
		return false
	hs.append([nm.substr(0, 12).to_upper(), score])
	hs.sort_custom(func(a, b): return int(a[1]) > int(b[1]))
	hs.resize(mini(hs.size(), HS_N))
	return true


# ------------------------------------------------------------------ client: input

## My flipper / plunger / nudge bits right now (only while the window has focus and no menu or chat is open).
func read_bits() -> int:
	if Net.dedicated or game == null or game.hud == null or game.hud.blocking() or not get_window().has_focus():
		return 0
	return bits_from_input()


## The keys and pad buttons -> bits (through the rebindable actions where there is one, so Settings > Controls
## and any pad (device -1) work):
##   left flipper   LMB, A / Left (move_left), Left Shift / pad LB (sprint), Q / pad LT (rotate, brake), Z
##   right flipper  RMB / pad RB (slap), D / Right (move_right), pad RT (grab, when it isn't the mouse), Right Shift, /
##   plunger        S / Down / L-stick down (move_down), C / pad B (crouch)
##   nudge          W / Up / L-stick up (move_up)
func bits_from_input() -> int:
	var b := 0
	var lmb := Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT)
	var sprint := Input.is_action_pressed("sprint") and not (_rshift and not _lshift)
	if lmb or Input.is_action_pressed("move_left") or sprint or Input.is_action_pressed("rotate") or Input.is_action_pressed("brake") \
			or Input.is_physical_key_pressed(KEY_Z):
		b |= 1
	if Input.is_action_pressed("slap") or Input.is_action_pressed("move_right") or (Input.is_action_pressed("grab") and not lmb) \
			or _rshift or Input.is_physical_key_pressed(KEY_SLASH):
		b |= 2
	if Input.is_action_pressed("move_down") or Input.is_action_pressed("crouch"):
		b |= 4
	if Input.is_action_pressed("move_up"):
		b |= 8
	return b


func _input(e: InputEvent) -> void:
	if e is InputEventKey and (e as InputEventKey).keycode == KEY_SHIFT:
		var k := e as InputEventKey
		if k.location == KEY_LOCATION_RIGHT:
			_rshift = k.pressed
		else:
			_lshift = k.pressed


## Am I the one playing this machine right now?
func my_game() -> bool:
	return multiplayer.has_multiplayer_peer() and Net.my_id() != 0 and int(cs.get("own", 0)) == Net.my_id() and bool(cs.get("on", false))


## Seated at this machine (my game or between games)?
func seated_here() -> bool:
	var s: Array = casino.me.get("seat", []) if casino != null else []
	return not s.is_empty() and str(s[0]) == id


# ------------------------------------------------------------------ client: my predicted game

@rpc("authority", "call_remote", "reliable")
func _c_start(g: int, state: Array, f: int) -> void:
	if Net.am_server():
		return   # (the host plays the server's own sim)
	_clock(f)
	psim = Sim.new()
	psim.from_array(state)
	psim.prizes = levels()
	_pgid = g
	if Net.lab == "casino_pinball_client":
		lab_client_bot = Sim.Bot.new(0.85, 5)   # (the net lab: a bot plays, with 100 ms of extra lag each way)
		lab_lag = 6
	_phist.clear()
	_pins.clear()
	_phist[psim.tick] = psim.to_array()
	corrections = 0
	resims = 0


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_sync(g: int, state: Array, f: int) -> void:
	if lab_lag > 0:
		_inq.append([Engine.get_physics_frames() + lab_lag, g, state, f])
		return
	_apply_sync(g, state, f)


## The server's clock (its ticks since the game started) as it was when it sent this, so I can keep my predicted
## game just ahead of it: never so far ahead that it drops my inputs, never so far behind that it steps on without them.
var _srv_f := 0
var _srv_at := 0


func _clock(f: int) -> void:
	_srv_f = f
	_srv_at = Engine.get_physics_frames()


func server_clock() -> int:
	return _srv_f + Engine.get_physics_frames() - _srv_at


func _apply_sync(g: int, state: Array, f: int) -> void:
	if psim == null or g != _pgid or state.is_empty():
		return
	if f >= _srv_f:
		_clock(f)
	var t := int(state[0])
	if _phist.has(t) and Sim.same(_phist[t], state):
		return
	# the server saw something else at tick t: rewind there and replay my inputs since
	corrections += 1
	var now: int = psim.tick
	psim.from_array(state)
	psim.quiet = true
	_phist[t] = psim.to_array()
	while psim.tick < now:
		var b := int(_pins.get(psim.tick + 1, 0))
		psim.step(b)
		resims += 1
		_phist[psim.tick] = psim.to_array()
	psim.quiet = false
	psim.ev.clear()


func _physics_process(_dt: float) -> void:
	if Net.dedicated or casino == null:
		return
	# (labs: delayed syncs)
	while not _inq.is_empty() and int(_inq[0][0]) <= Engine.get_physics_frames():
		var q: Array = _inq.pop_front()
		_apply_sync(q[1], q[2], q[3])
	if seated_here() and game != null and game.hud != null and not game.hud.blocking() and get_window().has_focus() \
			and (Input.is_action_just_pressed("jump")):
		_leave()
	if Net.lab.begins_with("casino_pinball_") and not Net.am_server():
		pace()
	if psim == null or Net.am_server():
		return
	if psim.phase == Sim.P_OVER:
		if lab_client_bot != null and not _lab_sent:
			_lab_sent = true
			rpc_id(1, "s_lab_report", "Flipper", {"pred": psim.score, "corrections": corrections, "resims": resims, "tick": psim.tick, "bits": _lab_bits, "held": held_frames})
		return
	var mine := my_game() and int(cs.get("gid", 0)) == _pgid
	if not mine and lab_client_bot == null:
		return
	# keep just ahead of the server's clock (a slow or fast server, a hitch here): hold a frame when far ahead,
	# step twice when behind
	var lead: int = psim.tick - server_clock()
	var n := 1
	if lead > LEAD_MAX:
		n = 0
		held_frames += 1
	elif lead < -8:
		n = 2
	for k in n:
		_pstep()
	while not _outq.is_empty() and int(_outq[0][0]) <= Engine.get_physics_frames():
		var q: Array = _outq.pop_front()
		rpc_id(1, "s_in", q[1], q[2], q[3])


const LEAD_MAX := 24
var held_frames := 0                      # (labs) frames my game waited for the server's clock


func _pstep() -> void:
	var b: int = read_bits() if lab_client_bot == null else lab_client_bot.bits(psim)
	if lab_client_bot != null and psim.tick > LAB_DRAIN_TICK:
		b &= 4   # (net lab: after 90 s the bot stops flipping, so the game ends inside the lab's 150 s window)
	if b != 0:
		_lab_bits += 1
	psim.step(b)
	_pins[psim.tick] = b
	_phist[psim.tick] = psim.to_array()
	_phist.erase(psim.tick - HIST)
	_pins.erase(psim.tick - HIST)
	_play_events(psim.ev)
	psim.ev.clear()
	var hist := PackedByteArray()
	for k in range(7, -1, -1):
		hist.append(int(_pins.get(psim.tick - k, 0)))
	if lab_lag > 0:
		_outq.append([Engine.get_physics_frames() + lab_lag, _pgid, psim.tick, hist])
	else:
		rpc_id(1, "s_in", _pgid, psim.tick, hist)


var lab_client_bot = null   # (labs: a bot plays my predicted game)
## (casino_pinball_net, 2026-12-05) The client bot's game used to run as long as it kept the ball: a good one
## (1.5M points, 9,000+ ticks) outlasted the lab's 150 s, and the lab compared the client's final score with the
## server's score mid-game (failed so on 2026-12-04 too; on v0.22.0, 2 of 16 games ran 126-131 s). After
## this tick the bot only plunges: the balls drain and the game ends on its own, every check stays exact.
const LAB_DRAIN_TICK := 5400
var _lab_sent := false
var _lab_bits := 0


@rpc("any_peer", "call_remote", "reliable")
func s_lab_report(nm: String, d: Dictionary) -> void:
	if multiplayer.is_server() and Net.lab == "casino_pinball_net":
		lab_reports[nm] = d


## (labs) Hold each frame to the wall clock: --fixed-fps alone runs flat out, and the net lab's processes must
## keep the same time.
static var _pace_us := 0
static var _pace_n := 0


static func pace() -> void:
	if _pace_us == 0:
		_pace_us = Time.get_ticks_usec()
	_pace_n += 1
	var due := _pace_us + _pace_n * 1000000 / 60
	var now := Time.get_ticks_usec()
	if due > now:
		OS.delay_usec(due - now)
	elif now - due > 200000:
		_pace_us = now
		_pace_n = 0


func _leave() -> void:
	_reenter_t = Time.get_ticks_msec() + 1500   # (no taking it back while the server stands me up)
	casino.leave_machine()
	if Net.am_server():
		_quit(Net.my_id())
	else:
		rpc_id(1, "s_quit")


# ------------------------------------------------------------------ client: what everyone sees

@rpc("authority", "call_remote", "reliable")
func _c_st(s: Dictionary) -> void:
	var was_on := bool(cs.get("on", false))
	cs = s
	if _hs_l != null:
		var t := "GRILLMASTERS\n"
		for r in cs.get("hs", []):
			t += "%s  %s\n" % [str(r[0]), Sim.fmt(int(r[1]))]
		_hs_l.text = t.strip_edges()
	if was_on and not bool(cs.get("on", false)) and psim != null and int(cs.get("own", 0)) == Net.my_id():
		pass


@rpc("authority", "call_remote", "reliable")
func _c_over(g: int, score: int, pay: int, pr: int) -> void:
	if Net.dedicated:
		return
	if psim != null and g == _pgid:
		psim.score = score
		psim.phase = Sim.P_OVER
	_last_over = {"gid": g, "score": score, "pay": pay, "price": pr, "t": Time.get_ticks_msec()}
	var at := w(Vector3(0, 1.6, -1.3))
	AudioS.at("pb_gameover", at, 0.9, 1.0)
	if pay > pr:
		AudioS.at("pb_knock", at, 1.0, 1.0)


var _last_over := {}
var _views_n := 0


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_view(g: int, pkt: PackedByteArray) -> void:
	if Net.dedicated:
		return
	var buf := StreamPeerBuffer.new()
	buf.data_array = pkt
	if _view == null or g != _vgid:
		_view = Sim.new()
		_vgid = g
		_vprev.clear()
	var v = _view
	var tk := buf.get_u32()
	if tk < v.tick:
		return   # (an old packet)
	# keep the previous ball positions for interpolation
	_vprev.clear()
	for i in Sim.MAX_BALLS:
		if v.bst[i] != 0:
			_vprev[i] = Vector3(v.bx[i], v.by[i], v.bt[i])
	v.tick = tk
	v.phase = buf.get_u8()
	v.ball_n = buf.get_u8()
	v.score = buf.get_64()
	v.drops = buf.get_u8()
	v.pull = buf.get_u8() / 255.0
	v.fa[0] = buf.get_16() / 10000.0
	v.fa[1] = buf.get_16() / 10000.0
	var nb := buf.get_u8()
	for i in Sim.MAX_BALLS:
		v.bst[i] = 0
	for i in nb:
		v.bst[i] = buf.get_u8()
		v.bx[i] = (buf.get_16() + 10000) / 20000.0
		var y := (buf.get_16() + 10000) / 20000.0
		if v.bst[i] == 3:
			v.bt[i] = y
		else:
			v.by[i] = y
	var nl := buf.get_u8()
	_vlamps = buf.get_data(nl)[1]
	var ne := buf.get_u8()
	var evs: PackedByteArray = buf.get_data(ne * 2)[1]
	_vtext = buf.get_utf8_string()
	_vt = 0.0
	var arr: Array = []
	for k in ne:
		arr.append([int(evs[k * 2]), int(evs[k * 2 + 1])])
	_play_events(arr)
	view_seen = {"tick": tk, "score": v.score, "phase": v.phase, "balls": nb}
	_views_n += 1
	if Net.lab == "casino_pinball_watch" and v.phase == Sim.P_OVER and not _lab_sent:
		_lab_sent = true
		rpc_id(1, "s_lab_report", "Watcher", {"seen": v.score, "views": _views_n})


var _reenter_t := -100000


func _process(dt: float) -> void:
	if Net.dedicated:
		return
	# Seated at the machine but not "in" it on this client: casino.gd lets go of a machine when you jump in
	# position, and being stood at the cabinet is such a jump. Take the machine (and its camera) back.
	if seated_here() and casino != null:
		casino._left_at.erase(id)
		var now := Time.get_ticks_msec()
		if btn.at.is_empty() and now - _reenter_t > 600:
			_reenter_t = now
			btn.ask_enter("@" + id + "|")
	if field == null:
		return
	_attract_t += dt
	_vt += dt
	var src = null
	var lamps := Callable()
	var text := ""
	if Net.am_server() and playing:
		src = sim
		if player == Net.my_id() and lab_bot == null:
			_play_events(sim.ev)
			sim.ev.clear()
	elif my_game() and psim != null:
		src = psim
	elif _view != null and bool(cs.get("on", false)) and int(cs.get("gid", 0)) == _vgid:
		src = _view
	if src == null:
		_draw_idle()
		return
	if src == _view:
		var vb := _vlamps
		lamps = func(i: int) -> bool: return i / 8 < vb.size() and (vb[i / 8] & (1 << (i % 8))) != 0
		text = _vtext
	else:
		lamps = src.lamp_on
		text = src.display_text()
	_draw(src, lamps, text)


func _draw_idle() -> void:
	if field == null:
		return
	for b in _balls:
		(b as Node3D).visible = false
	for s in 2:
		_flip[s].rotation.y = Sim.FL_REST if s == 0 else PI - Sim.FL_REST
	var tick := int(_attract_t * 60.0)
	for i in _lamps.size():
		var y: float = Sim.LAMPS[i][2]
		var wave := int(y * 20.0)
		_set_lamp(i, (tick / 3 + 60 - wave) % 12 < 4)
	for j in 3:
		_drops[j].position.y = 0.015
	_bulbs_tick(tick, true)
	var pages: Array = ["COSMIC COOKOUT\nPLAY 10 - 25 - 50", "PAYS UP TO X%d\n%s" % [int(PAY[-1][1]), Sim.fmt(int(PAY[-1][0]))]]
	var hsr: Array = cs.get("hs", [])
	if not hsr.is_empty():
		pages.append("GRILLMASTER\n%s %s" % [str(hsr[0][0]), Sim.fmt(int(hsr[0][1]))])
	if int(cs.get("last", 0)) > 0:
		pages.append("LAST GAME\n%s" % Sim.fmt(int(cs.last)))
	if _dmd != null:
		_dmd.text = pages[int(_attract_t / 3.0) % pages.size()]
		if not _last_over.is_empty() and Time.get_ticks_msec() - int(_last_over.t) < 7000:
			var pay := int(_last_over.pay)
			_dmd.text = "GAME OVER %s\n%s" % [Sim.fmt(int(_last_over.score)), ("WIN %s CHIPS" % Sim.fmt(pay)) if pay > 0 else "NO PRIZE"]
	if _flash_l != null:
		_flash_l.light_energy = maxf(0.0, _flash_l.light_energy - 0.05)


func _draw(src, lamps: Callable, text: String) -> void:
	var tick: int = src.tick
	var k := clampf(_vt / (VIEW_EVERY / 60.0), 0.0, 1.0) if src == _view else 1.0
	for i in Sim.MAX_BALLS:
		var mi: MeshInstance3D = _balls[i]
		var stt: int = src.bst[i]
		mi.visible = stt != 0
		if stt == 0:
			continue
		var x: float = src.bx[i]
		var y: float = src.by[i]
		var pr: float = src.bt[i]
		if src == _view and _vprev.has(i):
			var pv: Vector3 = _vprev[i]
			x = lerpf(pv.x, x, k)
			y = lerpf(pv.y, y, k)
			pr = lerpf(pv.z, pr, k) if stt == 3 else pr
		if stt == 3 and _ramp != null:
			mi.position = _ramp.sample_baked(clampf(pr, 0.0, 1.0) * _ramp.get_baked_length()) + Vector3(0, Sim.R + 0.004, 0)
		elif stt == 2:
			mi.position = fp(x, y, Sim.R - 0.006)
		else:
			mi.position = fp(x, y, Sim.R)
	for s in 2:
		var a: float = src.fa[s]
		_flip[s].rotation.y = a if s == 0 else PI - a
		if s < _fbtn.size():
			(_fbtn[s] as Node3D).position.x = (-0.375 if s == 0 else 0.375) * (0.97 if a > Sim.FL_REST + 0.05 else 1.0)
	if _plunger != null:
		_plunger.position.z = 0.02 + float(src.pull) * 0.06
	for j in 3:
		var down: bool = (int(src.drops) & (1 << j)) != 0
		_drops[j].position.y = -0.02 if down else 0.015
	for i in _lamps.size():
		_set_lamp(i, lamps.call(i))
	_bulbs_tick(tick, int(src.phase) == Sim.P_OVER)
	if _dmd != null:
		_dmd.text = text
	if _flash_l != null:
		_flash_l.light_energy = maxf(0.0, _flash_l.light_energy - 0.08)
	_knock_t = maxf(0.0, _knock_t - 1.0 / 60.0)


func _set_lamp(i: int, on: bool) -> void:
	if _lamp_on[i] == on:
		return
	_lamp_on[i] = on
	var nm: String = Sim.LAMPS[i][0]
	var mi: MeshInstance3D = _lamps[i]
	if nm.begins_with("b") and nm.length() == 2:
		mi.material_override = _m(Color(1.0, 0.85, 0.4), 0.3, 0.0, 3.5) if on else _m(Color(1.0, 0.3, 0.15), 0.4)
		return
	mi.material_override = _lamp_mat_on[i] if on else _lamp_mat_off[i]


func _bulbs_tick(tick: int, attract: bool) -> void:
	for k in _bulbs.size():
		var on := (k + tick / 5) % 4 == 0 if attract else (k + tick / 3) % 2 == 0
		var mi: MeshInstance3D = _bulbs[k]
		mi.material_override = _m(Color(1.0, 0.85, 0.4), 0.3, 0.0, 3.0) if on else _m(Color(0.5, 0.35, 0.15), 0.5)


## Sounds (and the flasher) for sim events, at the cabinet.
func _play_events(evs: Array) -> void:
	if Net.dedicated or root == null:
		return
	var at := w(Vector3(0, 1.0, -0.6))
	for e in evs:
		var k := int(e[0])
		match k:
			Sim.E_FLIP: AudioS.at("pb_flip", at, 0.8, 1.0)
			Sim.E_FLIP_DOWN: AudioS.at("pb_flip_down", at, 0.4, 1.0)
			Sim.E_BUMP: AudioS.at("pb_bump", at, 0.9, 0.95 + 0.05 * int(e[1]))
			Sim.E_SLING: AudioS.at("pb_sling", at, 0.8, 1.0)
			Sim.E_DROP: AudioS.at("pb_drop", at, 0.8, 1.0)
			Sim.E_DROP_BANK: AudioS.at("pb_bank", at, 0.9, 1.0)
			Sim.E_LANE, Sim.E_INLANE: AudioS.at("pb_lane", at, 0.6, 1.0 + 0.1 * int(e[1]))
			Sim.E_LANES: AudioS.at("pb_bonusx", at, 0.9, 1.0)
			Sim.E_SKILL: AudioS.at("pb_skill", at, 1.0, 1.0)
			Sim.E_ORBIT: AudioS.at("pb_orbit", at, 0.8, 1.0)
			Sim.E_RAMP_IN: AudioS.at("pb_ramp", at, 0.8, 1.0)
			Sim.E_RAMP_OUT: AudioS.at("pb_lane", at, 0.5, 0.8)
			Sim.E_SAUCER, Sim.E_LOCK: AudioS.at("pb_saucer", at, 0.9, 1.0)
			Sim.E_EJECT: AudioS.at("pb_kick", at, 0.8, 1.0)
			Sim.E_MULTIBALL: AudioS.at("pb_multiball", at, 1.1, 1.0)
			Sim.E_JACKPOT: AudioS.at("pb_jackpot", at, 1.2, 1.0)
			Sim.E_KICKBACK: AudioS.at("pb_kick", at, 1.0, 0.8)
			Sim.E_DRAIN: AudioS.at("pb_drain", at, 0.9, 1.0)
			Sim.E_SAVE: AudioS.at("pb_save", at, 0.9, 1.0)
			Sim.E_EXTRA, Sim.E_SHOOT_AGAIN: AudioS.at("pb_extra", at, 1.0, 1.0)
			Sim.E_MISSION: AudioS.at("pb_mission", at, 0.9, 1.0)
			Sim.E_MISSION_DONE, Sim.E_RANK: AudioS.at("pb_rank", at, 1.1, 1.0)
			Sim.E_TILT: AudioS.at("pb_tilt", at, 1.0, 1.0)
			Sim.E_DANGER: AudioS.at("pb_danger", at, 1.0, 1.0)
			Sim.E_NUDGE: AudioS.at("clunk", at, 0.5, 0.8)
			Sim.E_LAUNCH: AudioS.at("pb_launch", at, 0.9, 1.0)
			Sim.E_PRIZE: AudioS.at("pb_knock", at, 1.2, 1.0)
			Sim.E_BONUS_TICK: AudioS.at("pb_tick", at, 0.6, 1.0)
			Sim.E_START: AudioS.at("pb_start", at, 1.0, 1.0)
			Sim.E_WALL: AudioS.at("pb_wall", at, clampf(int(e[1]) / 100.0, 0.15, 0.6), 1.0)
		if _flash_l != null and k in [Sim.E_JACKPOT, Sim.E_MULTIBALL, Sim.E_SKILL, Sim.E_MISSION_DONE, Sim.E_PRIZE, Sim.E_EXTRA]:
			_flash_l.light_energy = 6.0
		elif _flash_l != null and k in [Sim.E_BUMP, Sim.E_SLING, Sim.E_DROP_BANK, Sim.E_KICKBACK]:
			_flash_l.light_energy = maxf(_flash_l.light_energy, 1.5)


# ------------------------------------------------------------------ the camera and the card

## In a game: a fixed camera over the lockdown bar looking down the playfield. Between games (seated, or just
## entered): a vantage over the bar, so you can aim at the PLAY buttons.
func focus_xf(p):
	if not btn.engaged(id, 1.5) and not seated_here():
		return null
	if my_game() or (Net.am_server() and playing and player == Net.my_id()):
		var ph: int = (psim.phase if psim != null and not Net.am_server() else sim.phase)
		if ph != Sim.P_OVER:
			return {"xf": Transform3D(Basis(), w(Vector3(0, 1.52, 0.42))).looking_at(w(FIELD_O + Vector3(0, 0.07, -0.56)), Vector3.UP), "fixed": true}
	return {"xf": Transform3D(Basis(), w(Vector3(0, 1.62, 0.55))).looking_at(w(Vector3(0, 1.0, -0.35)), Vector3.UP), "key": id}


## The key chips while you're at the machine: the HUD's prompt line while seated (casino.seat_prompt), so the
## casino's own "{grab} press {jump} leave" bar steps aside ("-").
func chips_line() -> String:
	return "-" if seated_here() else ""


func seat_prompt(_p) -> String:
	if not (my_game() or (Net.am_server() and playing and player == Net.my_id())):
		return "{grab} press   {jump} leave"
	if Controls.using_pad:
		return "[LB] [RB] flippers   [L-stick v] plunger   [L-stick ^] nudge   {jump} leave"
	return "[LMB] [RMB] flippers   [S] plunger   [W] nudge   {jump} leave"


func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""


func button_lit(_bid: String) -> bool:
	var own := int(cs.get("own", 0))
	if own != 0 and multiplayer.has_multiplayer_peer() and own != Net.my_id():
		return false
	return not bool(cs.get("on", false))


## Walk-up zone (casino_layout): in front of the cabinet.
func zone_at(pos: Vector3) -> bool:
	var d := xf().affine_inverse() * pos
	return d.z > 0.1 and d.z < 1.4 and absf(d.x) < 0.5 and d.y < 2.0
