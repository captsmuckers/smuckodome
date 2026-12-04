extends RefCounted
## COSMIC COOKOUT (casino.md 3.16): the pinball table's simulation and rules, a deterministic 2D sim on the
## playfield plane. No Node, no engine physics: the same code runs on the server (the authority), on the
## player's own client (predicted, so the flippers answer at once; casino/pinball.gd reconciles it against the
## server) and in the labs (thousands of bot games for the paytable).
##
## Units: metres on the playfield. x 0 (left rail) .. W (right rail), y 0 (the drain end) .. H (the top arch).
## A real-size table: 0.52 x 1.09 m, a 27 mm steel ball. One tick = 1/60 s, split into substeps so nothing
## moves more than STEP_MAX in one (no tunnelling through a flipper, even at the speed cap).
##
## Determinism: only + - * / and sqrt (IEEE exact everywhere) in the sim; the flipper angles use our own
## polynomial sine (_sin/_cos), so a Windows server and a Linux client compute the same bits. The rules'
## random picks come from an xorshift in the state. Inputs per tick: bit 1 left flipper, 2 right flipper,
## 4 plunger held, 8 nudge (an edge).
##
## The table (an original layout; the classic parts every pinball has):
##   shooter lane (right) + plunger -> the top arch -> 3 rollover lanes B-B-Q (the SKILL SHOT: the flashing one)
##   3 pop bumpers (the COALS), a centre bank of 3 drop targets (B-U-N), the GRILL saucer (left), the left
##   ORBIT lane round the arch, the SKY RAMP (right; it drops the ball into the left inlane), 2 slingshots,
##   inlanes / outlanes, a KICKBACK in the left outlane, 2 flippers.
## The rules: missions (lit at the GRILL, picked by the slingshots) raise your RANK; BBQ lanes raise the bonus
## multiplier and light LOCK; 2 locks = 3-ball MULTIBALL with the SKY RAMP lit for JACKPOTS; the bank of drop
## targets lights the KICKBACK, then EXTRA BALL; BALL SAVE for 8 s after a launch; 3 nudge warnings = TILT;
## end-of-ball bonus x multiplier.

const W := 0.52
const H := 1.09
const R := 0.0135
const G := 1.9                 # gravity along the playfield (a 6.5 deg table, a bit livelier than life)
const DT := 1.0 / 60.0
const VMAX := 4.6              # speed cap (m/s)
const STEP_MAX := 0.0055       # most a ball (or a flipper tip, relative) moves in one substep
const MAX_BALLS := 4
const DRAG := 0.06             # rolling loss per second (fraction of speed)

# flippers
const FL_LEN := 0.081
const FL_RP := 0.012           # pivot radius
const FL_RT := 0.0065          # tip radius
const FL_REST := -0.52         # rest angle (rad, from horizontal, pointing to the middle)
const FL_UP := 0.47
const FL_W_UP := 38.0          # rad/s (about 25 ms from rest to up)
const FL_W_DOWN := 15.0
const FL_E := 0.5
const PIVOTS := [Vector2(0.143, 0.14), Vector2(0.333, 0.14)]

# plunger / shooter lane
const LANE_X0 := 0.466
const LANE_X1 := 0.50
const LANE_CX := 0.483
const PLUNGER_Y := 0.035
const PULL_TIME := 0.9
const LAUNCH_MIN := 1.6
const LAUNCH_MAX := 3.9

# features
const BUMPERS := [Vector2(0.168, 0.79), Vector2(0.302, 0.79), Vector2(0.235, 0.705)]
const BUMPER_R := 0.027
const BUMP_KICK := 1.75
const SLING_KICK := 1.55
const DROPS := [0.2, 0.238, 0.276]
const DROP_Y := 0.50
const DROP_HW := 0.0175
const SAUCER := Vector2(0.108, 0.61)
const SAUCER_HOLD := 0.9
const RAMP_V := 1.05            # the ramp's lip: slower than this and the ball rolls back
const RAMP_T := 1.15            # seconds on the wireform
const RAMP_OUT := Vector2(0.0625, 0.33)
const LANES := [0.15, 0.238, 0.326]
const LANE_Y := 0.935
const BALL_SAVE := 8.0
const MB_SAVE := 12.0
const KICK_V := 3.1

# sensors: [x, y, r, id]
enum {S_LANE0, S_LANE1, S_LANE2, S_INL, S_INR, S_OUTL, S_OUTR, S_ORBIT, S_RAMP, S_SHOOT, S_KICK, S_SAUCER}
const SENSORS := [
	[0.15, LANE_Y, 0.013, S_LANE0], [0.238, LANE_Y, 0.013, S_LANE1], [0.326, LANE_Y, 0.013, S_LANE2],
	[0.0625, 0.28, 0.014, S_INL], [0.4135, 0.28, 0.014, S_INR], [0.0275, 0.24, 0.014, S_OUTL], [0.4485, 0.24, 0.014, S_OUTR],
	[0.0425, 0.56, 0.02, S_ORBIT], [0.395, 0.655, 0.03, S_RAMP], [LANE_CX, 0.86, 0.03, S_SHOOT], [0.0275, 0.085, 0.014, S_KICK],
	[0.108, 0.61, 0.014, S_SAUCER]]

# phases
enum {P_IDLE, P_PLAY, P_BONUS, P_OVER}

const MISSIONS := [
	["LIGHT THE COALS", "POP BUMPERS", 12],
	["FLIP THE BUNS", "DROP TARGETS", 5],
	["ORBIT THE YARD", "ORBITS", 2],
	["SKY RAMP RUN", "RAMPS", 2],
	["HIT THE LANES", "TOP LANES", 4],
]
const RANKS := ["BACKYARD ROOKIE", "LAWN RANGER", "PATIO PILOT", "GRILL SERGEANT", "PITMASTER", "SPACE CHEF", "COSMIC GRILLMASTER"]

# display messages (msg ids)
enum {M_NONE, M_SKILL, M_JACKPOT, M_MULTIBALL, M_SAVED, M_EXTRA, M_EXTRA_LIT, M_BBQ, M_KICK_LIT, M_KICKBACK, M_LOCK_LIT,
	M_LOCKED, M_MISSION, M_MISSION_DONE, M_RANK, M_DANGER, M_TILT, M_PRIZE, M_RAMP, M_ORBIT, M_SHOOT_AGAIN, M_BONUS, M_GAME_OVER, M_BUNS}

# events (sounds / flashes on the client): [kind, arg]
enum {E_FLIP, E_FLIP_DOWN, E_BUMP, E_SLING, E_DROP, E_DROP_BANK, E_LANE, E_LANES, E_SKILL, E_ORBIT, E_RAMP_IN, E_RAMP_OUT, E_RAMP_FAIL,
	E_SAUCER, E_EJECT, E_LOCK, E_MULTIBALL, E_JACKPOT, E_KICKBACK, E_DRAIN, E_SAVE, E_EXTRA, E_MISSION, E_MISSION_DONE,
	E_TILT, E_DANGER, E_NUDGE, E_LAUNCH, E_PRIZE, E_BONUS_TICK, E_GAME_OVER, E_START, E_WALL, E_INLANE, E_OUTLANE, E_RANK, E_SHOOT_AGAIN}

# ------------------------------------------------------------------ static geometry (built once)
static var segs := PackedFloat64Array()   # stride 7: ax ay bx by e kind id   (kind 0 wall, 1 rubber, 2 sling face, 3 one-way gate)
static var circs := PackedFloat64Array()  # stride 5: cx cy r e kind/id (kind: -1 post, >=0 bumper index)
static var grid: Array = []               # cell -> PackedInt32Array (segment i, or -(circle j) - 1)
const CELL := 0.05
const GW := 11
const GH := 23
static var _built := false

# ------------------------------------------------------------------ state (everything below is the game state)
var tick := 0
var bx := PackedFloat64Array()
var by := PackedFloat64Array()
var vx := PackedFloat64Array()
var vy := PackedFloat64Array()
var bst := PackedInt32Array()      # 0 none, 1 free, 2 held in the saucer, 3 on the ramp
var bt := PackedFloat64Array()     # timer (held / ramp progress)
var bsen := PackedInt32Array()     # sensors the ball is over (bit per sensor)
var bstill := PackedFloat64Array() # seconds without real movement (ball search)
var fa := PackedFloat64Array([FL_REST, FL_REST])
var fw := PackedFloat64Array([0.0, 0.0])
var pull := 0.0
var prev_in := 0
var phase := P_IDLE
var score := 0
var ball_n := 0                   # 1..3
var balls_per := 3
var shoot_again := 0
var extra_lit := false
var extra_got := false
var save_t := 0.0                 # ball save seconds left (counting once the ball is in play)
var save_armed := 0.0             # seconds of save to start when the ball leaves the shooter lane
var skill_lane := -1              # the SKILL SHOT lane while the ball is in the shooter lane / on its way
var skill_t := 0.0
var lanes := 0                    # BBQ lane bits
var bonus := 0
var bonus_x := 1
var drops := 0                    # drop target bits (down)
var drop_reset := 0.0
var banks := 0                    # drop banks completed this game
var kick_lit := false
var kick_t := 0.0                 # kickback just fired (lamp flash)
var lock_lit := false
var locked := 0
var multiball := false
var jackpots := 0
var mission := -1                 # the running mission (-1 = none)
var mission_sel := 0
var mission_n := 0                # progress
var missions_done := 0
var rank := 0
var tilted := false
var tilt_warn := 0
var last_nudge := -100.0
var ejects := 0                   # balls waiting to come out of the saucer (multiball)
var eject_t := 0.0
var serve_t := -1.0               # > 0: a ball comes to the shooter lane (and auto-launches if auto_launch)
var auto_launch := false
var bonus_t := 0.0
var bonus_shown := 0
var msg := M_NONE
var msg_arg := 0
var msg_t := 0.0
var rng := 1
var prizes := PackedInt64Array()  # paytable score levels (the knocker and PRIZE message when you pass one)
var prize_got := 0
var orbits := 0
var ramps := 0
var bumps := 0
var flash := PackedFloat64Array([0, 0, 0, 0, 0, 0, 0, 0])   # lamp flashes: 0-2 bumpers, 3 slings, 4 saucer, 5 ramp, 6 orbit, 7 jackpot
var stats := {}                    # (labs) feature counts this game

const STATE := ["tick", "bx", "by", "vx", "vy", "bst", "bt", "bsen", "bstill", "fa", "fw", "pull", "prev_in", "phase", "score",
	"ball_n", "balls_per", "shoot_again", "extra_lit", "extra_got", "save_t", "save_armed", "skill_lane", "skill_t", "lanes", "bonus",
	"bonus_x", "drops", "drop_reset", "banks", "kick_lit", "kick_t", "lock_lit", "locked", "multiball", "jackpots", "mission",
	"mission_sel", "mission_n", "missions_done", "rank", "tilted", "tilt_warn", "last_nudge", "ejects", "eject_t", "serve_t",
	"auto_launch", "bonus_t", "bonus_shown", "msg", "msg_arg", "msg_t", "rng", "prizes", "prize_got", "orbits", "ramps", "bumps", "flash"]

var ev: Array = []                 # events from the last step (not state)
var quiet := false                 # (resimulating: no events)


func _init() -> void:
	build_geometry()
	bx.resize(MAX_BALLS)
	by.resize(MAX_BALLS)
	vx.resize(MAX_BALLS)
	vy.resize(MAX_BALLS)
	bst.resize(MAX_BALLS)
	bt.resize(MAX_BALLS)
	bsen.resize(MAX_BALLS)
	bstill.resize(MAX_BALLS)


# ------------------------------------------------------------------ serialise

func to_array() -> Array:
	var out: Array = []
	for k in STATE:
		var v = get(k)
		out.append(v.duplicate() if v is PackedFloat64Array or v is PackedInt32Array or v is PackedInt64Array else v)
	return out


func from_array(a: Array) -> void:
	for i in mini(a.size(), STATE.size()):
		var v = a[i]
		set(STATE[i], v.duplicate() if v is PackedFloat64Array or v is PackedInt32Array or v is PackedInt64Array else v)


func copy():
	var s = (get_script() as GDScript).new()
	s.from_array(to_array())
	return s


static func same(a: Array, b: Array) -> bool:
	if a.size() != b.size():
		return false
	for i in a.size():
		if typeof(a[i]) != typeof(b[i]) or a[i] != b[i]:
			return false
	return true


# ------------------------------------------------------------------ deterministic maths

## sin(x) for |x| < 2 (the flipper angles), a 9th-order Taylor series: only * and +, so bit-identical anywhere.
static func _sin(x: float) -> float:
	var x2 := x * x
	return x * (1.0 - x2 / 6.0 * (1.0 - x2 / 20.0 * (1.0 - x2 / 42.0 * (1.0 - x2 / 72.0 * (1.0 - x2 / 110.0)))))


static func _cos(x: float) -> float:
	var x2 := x * x
	return 1.0 - x2 / 2.0 * (1.0 - x2 / 12.0 * (1.0 - x2 / 30.0 * (1.0 - x2 / 56.0 * (1.0 - x2 / 90.0 * (1.0 - x2 / 132.0)))))


func rand_i(n: int) -> int:
	var x := rng
	x ^= (x << 13) & 0xffffffff
	x ^= x >> 17
	x ^= (x << 5) & 0xffffffff
	x &= 0xffffffff
	if x == 0:
		x = 0x1234567
	rng = x
	return x % maxi(1, n)


# ------------------------------------------------------------------ the table

static func _seg(ax: float, ay: float, bx_: float, by_: float, e := 0.45, kind := 0, id := 0) -> void:
	segs.append_array([ax, ay, bx_, by_, e, kind, id])


static func _poly(pts: Array, e := 0.45, kind := 0) -> void:
	for i in pts.size() - 1:
		_seg(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, e, kind)


static func _post(x: float, y: float, r: float, e := 0.6, id := -1) -> void:
	circs.append_array([x, y, r, e, id])


## Mirror a left-side x to the right side (the table is symmetric about the middle of the playfield, x 0.238).
static func mx(x: float) -> float:
	return 0.476 - x


static func build_geometry() -> void:
	if _built:
		return
	_built = true
	# the cabinet: left rail, the shooter lane, the arch over the top
	_seg(0.01, -0.1, 0.01, 0.84)
	_seg(LANE_X1, -0.1, LANE_X1, 0.84)
	_seg(LANE_X0, -0.1, LANE_X0, 0.80)
	_post(LANE_X0, 0.80, 0.003, 0.4)
	var arch: Array = []
	var c := Vector2(0.255, 0.84)
	var rr := 0.245
	for i in 33:
		var a := PI * float(i) / 32.0 - PI * 0.5   # (our own sine, |a| <= pi/2: the same points on every peer)
		arch.append(c + Vector2(-_sin(a), _cos(a)) * rr)
	_poly(arch, 0.35)
	_seg(LANE_X0, 0.80, LANE_X1, 0.825, 0.3, 3, 0)         # the one-way gate at the top of the shooter lane (lets balls out, not in; a ball on it rolls off left)
	# the plunger's tip (the ball rests on it)
	_seg(LANE_X0, PLUNGER_Y, LANE_X1, PLUNGER_Y, 0.2)
	# top lane guides (B-B-Q): short walls with posts at their feet
	for gx in [0.106, 0.194, 0.282, 0.37]:
		_seg(gx, 0.905, gx, 0.975, 0.4)
		_post(gx, 0.905, 0.0045, 0.55)
	# the left orbit's inner wall, and a post at its foot
	_seg(0.075, 0.43, 0.075, 0.795, 0.4)
	_post(0.075, 0.43, 0.006, 0.6)
	_post(0.075, 0.795, 0.006, 0.5)
	_seg(0.01, 0.835, 0.075, 0.795, 0.3, 3, 1)               # the orbit's one-way gate (up and round the arch only; slanted, so a ball on it rolls off to the right)
	# both sides: outlane / inlane divider, inlane guide to the flipper, slingshot
	for side in 2:
		var f := func(x: float) -> float: return x if side == 0 else mx(x)
		_seg(f.call(0.045), 0.0, f.call(0.045), 0.33, 0.4)
		_post(f.call(0.045), 0.33, 0.005, 0.65)
		_seg(f.call(0.045), 0.21, f.call(0.131), 0.152, 0.35)
		# the slingshot triangle: A top, B bottom outer, C bottom inner; A-C is the kicking rubber
		var ax: float = f.call(0.082)
		var cx: float = f.call(0.127)
		_seg(ax, 0.31, ax, 0.236, 0.5, 1)
		_seg(ax, 0.236, cx, 0.207, 0.5, 1)
		_seg(ax, 0.31, cx, 0.207, 0.6, 2, side)
		_post(ax, 0.31, 0.007, 0.6)
		_post(cx, 0.207, 0.007, 0.6)
		_post(ax, 0.236, 0.006, 0.5)
	# the right side above the sling: a short return wall so the right outlane has a top
	# the drop target bank: end posts (the targets themselves are dynamic)
	_post(DROPS[0] - DROP_HW - 0.004, DROP_Y, 0.006, 0.5)
	_post(DROPS[2] + DROP_HW + 0.004, DROP_Y, 0.006, 0.5)
	# the SKY RAMP's mouth (right): two guides and a back stop above the lip
	_seg(0.355, 0.56, 0.355, 0.70, 0.4)
	_seg(0.435, 0.42, 0.435, 0.70, 0.4)
	_seg(0.355, 0.70, 0.435, 0.70, 0.3)
	_seg(0.355, 0.70, LANE_X0, 0.745, 0.3)                    # the ramp's roof: a ball landing on it rolls off to the left
	_seg(0.435, 0.42, LANE_X0, 0.48, 0.4)                     # (closes the pocket between the ramp and the shooter lane)
	_post(0.355, 0.56, 0.006, 0.6)
	_post(0.435, 0.42, 0.006, 0.6)
	# the GRILL saucer's back rim (a little cup open to the bottom right)
	_poly([Vector2(0.087, 0.60), Vector2(0.09, 0.625), Vector2(0.108, 0.634), Vector2(0.126, 0.626)], 0.3)
	# pop bumpers
	for i in BUMPERS.size():
		_post(BUMPERS[i].x, BUMPERS[i].y, BUMPER_R, 0.6, i)
	# grid
	grid.clear()
	grid.resize(GW * GH)
	for k in grid.size():
		grid[k] = PackedInt32Array()
	var m := R + 0.012
	for i in segs.size() / 7:
		var o := i * 7
		_add_box(minf(segs[o], segs[o + 2]) - m, minf(segs[o + 1], segs[o + 3]) - m, maxf(segs[o], segs[o + 2]) + m, maxf(segs[o + 1], segs[o + 3]) + m, i)
	for j in circs.size() / 5:
		var o := j * 5
		var r2: float = circs[o + 2] + m
		_add_box(circs[o] - r2, circs[o + 1] - r2, circs[o] + r2, circs[o + 1] + r2, -j - 1)


static func _add_box(x0: float, y0: float, x1: float, y1: float, ref: int) -> void:
	for gy in range(clampi(int(floor((y0 + 0.1) / CELL)), 0, GH - 1), clampi(int(floor((y1 + 0.1) / CELL)), 0, GH - 1) + 1):
		for gx in range(clampi(int(floor(x0 / CELL)), 0, GW - 1), clampi(int(floor(x1 / CELL)), 0, GW - 1) + 1):
			var cl: PackedInt32Array = grid[gy * GW + gx]
			cl.append(ref)
			grid[gy * GW + gx] = cl   # (a packed array out of an Array is a copy: put it back)


static func _cell(x: float, y: float) -> int:
	return clampi(int(floor((y + 0.1) / CELL)), 0, GH - 1) * GW + clampi(int(floor(x / CELL)), 0, GW - 1)


## A flipper's tip (side 0 left, 1 right) at angle a.
static func flip_tip(side: int, a: float) -> Vector2:
	var p: Vector2 = PIVOTS[side]
	var s := 1.0 if side == 0 else -1.0
	return p + Vector2(s * _cos(a), _sin(a)) * FL_LEN


# ------------------------------------------------------------------ game flow

func new_game(seed_v: int, levels: PackedInt64Array = PackedInt64Array()) -> void:
	var keep := prizes
	from_array((get_script() as GDScript).new().to_array())
	prizes = levels if not levels.is_empty() else keep
	rng = (seed_v & 0x7fffffff) | 1
	phase = P_PLAY
	ball_n = 1
	tick = 0
	stats = {}
	_ev(E_START, 0)
	_serve(0.6, false)
	save_armed = BALL_SAVE


func _serve(after: float, auto: bool) -> void:
	serve_t = after
	auto_launch = auto


func _put_ball(x: float, y: float, vx0: float, vy0: float, st := 1) -> int:
	for i in MAX_BALLS:
		if bst[i] == 0:
			bx[i] = x
			by[i] = y
			vx[i] = vx0
			vy[i] = vy0
			bst[i] = st
			bt[i] = 0.0
			bsen[i] = 0
			bstill[i] = 0.0
			return i
	return -1


func balls_live() -> int:
	var n := 0
	for i in MAX_BALLS:
		if bst[i] != 0:
			n += 1
	return n + ejects + (1 if serve_t > 0.0 else 0)


func in_lane(i: int) -> bool:
	return bst[i] == 1 and bx[i] > LANE_X0 and by[i] < 0.8


func _ev(k: int, a: int) -> void:
	if not quiet:
		ev.append([k, a])


func _say(m: int, arg := 0, secs := 2.0) -> void:
	msg = m
	msg_arg = arg
	msg_t = secs


func add(points: int) -> void:
	if tilted or phase != P_PLAY:
		return
	score += points
	while prize_got < prizes.size() and score >= prizes[prize_got]:
		prize_got += 1
		_ev(E_PRIZE, prize_got)
		_say(M_PRIZE, prize_got, 2.5)


func _stat(k: String) -> void:
	stats[k] = int(stats.get(k, 0)) + 1


# ------------------------------------------------------------------ the step

## One tick (1/60 s) with these input bits.
func step(inp: int) -> void:
	tick += 1
	var edge := inp & ~prev_in
	var fell := prev_in & ~inp
	prev_in = inp
	if phase == P_IDLE or phase == P_OVER:
		_lower_flippers()
		return
	var live := phase == P_PLAY and not tilted
	# flippers (they work in the bonus count too, like a real machine: they just flap)
	for s in 2:
		var bit := 1 << s
		if edge & bit and live:
			_ev(E_FLIP, s)
			_lane_change(s)
		if fell & bit and live:
			_ev(E_FLIP_DOWN, s)
	# the plunger
	if inp & 4 and phase == P_PLAY:
		pull = minf(1.0, pull + DT / PULL_TIME)
	elif pull > 0.0:
		_launch(pull)
		pull = 0.0
	if edge & 8 and phase == P_PLAY:
		_nudge()
	_timers()
	# the physics
	var held := [(inp & 1) != 0 and live, (inp & 2) != 0 and live]
	var vmax := 0.0
	for i in MAX_BALLS:
		if bst[i] == 1:
			vmax = maxf(vmax, absf(vx[i]) + absf(vy[i]))
	var fmov := 0.0
	for s in 2:
		var want: float = FL_UP if held[s] else FL_REST
		if fa[s] != want:
			fmov = FL_W_UP * FL_LEN
	var n := clampi(int(ceil((vmax + fmov) * DT / STEP_MAX)), 2, 40)
	var h := DT / n
	for k in n:
		for s in 2:
			var want: float = FL_UP if held[s] else FL_REST
			if want > fa[s]:
				fw[s] = FL_W_UP
				fa[s] = minf(want, fa[s] + FL_W_UP * h)
			elif want < fa[s]:
				fw[s] = -FL_W_DOWN
				fa[s] = maxf(want, fa[s] - FL_W_DOWN * h)
			else:
				fw[s] = 0.0
		for i in MAX_BALLS:
			if bst[i] == 1:
				_move(i, h)
		_ball_pairs()
	for i in MAX_BALLS:
		if bst[i] == 1:
			_after_move(i)
		elif bst[i] == 2:
			_held(i)
		elif bst[i] == 3:
			_on_ramp(i)
	_end_check()


func _lower_flippers() -> void:
	for s in 2:
		fa[s] = maxf(FL_REST, fa[s] - FL_W_DOWN * DT)
		fw[s] = 0.0


func _timers() -> void:
	msg_t = maxf(0.0, msg_t - DT)
	if msg_t == 0.0:
		msg = M_NONE
	if save_t > 0.0 and not _any_in_lane():
		save_t = maxf(0.0, save_t - DT)
	skill_t = maxf(0.0, skill_t - DT)
	kick_t = maxf(0.0, kick_t - DT)
	for k in flash.size():
		flash[k] = maxf(0.0, flash[k] - DT)
	if drop_reset > 0.0:
		drop_reset -= DT
		if drop_reset <= 0.0:
			drops = 0
	if serve_t > 0.0:
		serve_t -= DT
		if serve_t <= 0.0:
			serve_t = -1.0
			var i := _put_ball(LANE_CX, PLUNGER_Y + R + 0.0005, 0.0, 0.0)
			if mission < 0 and not auto_launch:
				mission = mission_sel
				mission_n = 0
				_ev(E_MISSION, mission)
				_say(M_MISSION, mission, 2.5)
			if auto_launch:
				_launch(0.62 + 0.1 * float(rand_i(3)))
			else:
				skill_lane = rand_i(3)
				skill_t = 0.0
			if i < 0:
				serve_t = -1.0
	if ejects > 0 and serve_t <= 0.0:
		eject_t -= DT
		if eject_t <= 0.0:
			ejects -= 1
			eject_t = 0.7
			var j := _put_ball(SAUCER.x, SAUCER.y, 0.0, 0.0, 2)
			if j >= 0:
				bt[j] = SAUCER_HOLD - 0.25
	if phase == P_BONUS:
		bonus_t -= DT
		var total := bonus * bonus_x
		if tick % 5 == 0 and bonus_shown < total:
			bonus_shown = mini(total, bonus_shown + maxi(1, total / 20))
			_ev(E_BONUS_TICK, 0)
		if bonus_t <= 0.0:
			_next_ball()


func _any_in_lane() -> bool:
	for i in MAX_BALLS:
		if in_lane(i):
			return true
	return false


func _launch(power: float) -> void:
	for i in MAX_BALLS:
		if in_lane(i) and by[i] < PLUNGER_Y + R + 0.03:
			vy[i] = LAUNCH_MIN + clampf(power, 0.0, 1.0) * (LAUNCH_MAX - LAUNCH_MIN)
			vx[i] = 0.0
			if save_armed > 0.0:
				save_t = maxf(save_t, save_armed)
				save_armed = 0.0
			skill_t = 3.0 if skill_lane >= 0 else 0.0
			_ev(E_LAUNCH, int(power * 100.0))
			return


func _nudge() -> void:
	if tilted:
		return
	var t := float(tick) * DT
	_ev(E_NUDGE, 0)
	for i in MAX_BALLS:
		if bst[i] == 1 and not in_lane(i):
			vy[i] += 0.32
			vx[i] += 0.12 if bx[i] < 0.238 else -0.12
	if t - last_nudge < 1.6:
		tilt_warn += 1
		if tilt_warn >= 2:
			tilted = true
			_say(M_TILT, 0, 4.0)
			_ev(E_TILT, 0)
			_stat("tilts")
		else:
			_say(M_DANGER, tilt_warn, 1.5)
			_ev(E_DANGER, tilt_warn)
	last_nudge = t


func _lane_change(s: int) -> void:
	if lanes == 0 or lanes == 7:
		return
	if s == 0:
		lanes = ((lanes >> 1) | ((lanes & 1) << 2)) & 7
	else:
		lanes = ((lanes << 1) | (lanes >> 2)) & 7


# ------------------------------------------------------------------ ball motion and contacts

func _move(i: int, h: float) -> void:
	var x := bx[i]
	var y := by[i]
	var ux := vx[i]
	var uy := vy[i] - G * h
	var k := 1.0 - DRAG * h
	ux *= k
	uy *= k
	var sp := sqrt(ux * ux + uy * uy)
	if sp > VMAX:
		ux *= VMAX / sp
		uy *= VMAX / sp
	x += ux * h
	y += uy * h
	# static colliders near the ball
	var cell: PackedInt32Array = grid[_cell(x, y)]
	for ref in cell:
		if ref >= 0:
			var o := ref * 7
			var ax: float = segs[o]
			var ay: float = segs[o + 1]
			var ex: float = segs[o + 2] - ax
			var ey: float = segs[o + 3] - ay
			var ll := ex * ex + ey * ey
			if ll <= 0.0:
				continue
			var t := ((x - ax) * ex + (y - ay) * ey) / ll
			t = clampf(t, 0.0, 1.0)
			var qx := ax + ex * t
			var qy := ay + ey * t
			var dx := x - qx
			var dy := y - qy
			var d2 := dx * dx + dy * dy
			if d2 >= R * R:
				continue
			var kind := int(segs[o + 5])
			var d := sqrt(d2)
			var nx: float
			var ny: float
			if d > 1e-9:
				nx = dx / d
				ny = dy / d
			else:
				var el := sqrt(ll)
				nx = -ey / el
				ny = ex / el
			if kind == 3:
				# one-way gate: solid only for a ball on its upper side coming down (balls pass up through it)
				var el := sqrt(ll)
				var gx := -ey / el
				var gy := ex / el
				if gy < 0.0:
					gx = -gx
					gy = -gy
				var side := (x - ax) * gx + (y - ay) * gy
				if side < 0.0 or ux * gx + uy * gy > 0.0:
					continue
				nx = gx
				ny = gy
				d = side
			x += nx * (R - d)
			y += ny * (R - d)
			var vn := ux * nx + uy * ny
			if vn < 0.0:
				var e: float = segs[o + 4]
				if kind == 2 and not tilted and -vn > 0.12:
					var out := maxf(SLING_KICK, -vn * 0.7)
					ux += (out - vn) * nx
					uy += (out - vn) * ny
					var sd := int(segs[o + 6])
					flash[3] = 0.15
					_ev(E_SLING, sd)
					_stat("slings")
					add(110)
					bonus += 50
					if mission < 0:
						mission_sel = (mission_sel + 1) % MISSIONS.size()
				else:
					ux -= (1.0 + e) * vn * nx
					uy -= (1.0 + e) * vn * ny
					var tx := ux - (ux * nx + uy * ny) * nx
					var ty := uy - (ux * nx + uy * ny) * ny
					ux -= tx * 0.03
					uy -= ty * 0.03
					if -vn > 0.9:
						_ev(E_WALL, int(minf(-vn, 4.0) * 25.0))
		else:
			var o := (-ref - 1) * 5
			var cx: float = circs[o]
			var cy: float = circs[o + 1]
			var rr: float = circs[o + 2] + R
			var dx := x - cx
			var dy := y - cy
			var d2 := dx * dx + dy * dy
			if d2 >= rr * rr:
				continue
			var d := sqrt(d2)
			var nx := dx / d if d > 1e-9 else 0.0
			var ny := dy / d if d > 1e-9 else 1.0
			x = cx + nx * rr
			y = cy + ny * rr
			var vn := ux * nx + uy * ny
			var id := int(circs[o + 4])
			if id >= 0:
				# a pop bumper: it fires the ball away hard
				if vn < 0.25 and not tilted:
					var out := maxf(BUMP_KICK, -vn * 0.8)
					ux += (out - vn) * nx
					uy += (out - vn) * ny
					_bumper(id)
				elif vn < 0.0:
					ux -= 1.6 * vn * nx
					uy -= 1.6 * vn * ny
			elif vn < 0.0:
				var e: float = circs[o + 3]
				ux -= (1.0 + e) * vn * nx
				uy -= (1.0 + e) * vn * ny
	# the drop targets (up ones are walls; a hit from the front knocks one down)
	if absf(y - DROP_Y) < R + 0.01 and x > DROPS[0] - DROP_HW - R and x < DROPS[2] + DROP_HW + R:
		for j in 3:
			if drops & (1 << j):
				continue
			var ax: float = DROPS[j] - DROP_HW
			var t := clampf((x - ax) / (2.0 * DROP_HW), 0.0, 1.0)
			var qx := ax + 2.0 * DROP_HW * t
			var dx := x - qx
			var dy := y - DROP_Y
			var d2 := dx * dx + dy * dy
			var rr := R + 0.004
			if d2 >= rr * rr:
				continue
			var d := sqrt(d2)
			var nx := dx / d if d > 1e-9 else 0.0
			var ny := dy / d if d > 1e-9 else -1.0
			x = qx + nx * rr
			y = DROP_Y + ny * rr
			var vn := ux * nx + uy * ny
			if vn < 0.0:
				ux -= 1.35 * vn * nx
				uy -= 1.35 * vn * ny
				if ny < -0.3 and -vn > 0.25 and not tilted:
					_drop(j)
	# the flippers
	for s in 2:
		var p: Vector2 = PIVOTS[s]
		var sg := 1.0 if s == 0 else -1.0
		var c := _cos(fa[s])
		var sn := _sin(fa[s])
		var dxs := sg * c
		var dys := sn
		var rx := x - p.x
		var ry := y - p.y
		var t := clampf((rx * dxs + ry * dys) / FL_LEN, 0.0, 1.0)
		var qx := p.x + dxs * FL_LEN * t
		var qy := p.y + dys * FL_LEN * t
		var dx := x - qx
		var dy := y - qy
		var rad := FL_RP + (FL_RT - FL_RP) * t + R
		var d2 := dx * dx + dy * dy
		if d2 >= rad * rad:
			continue
		var d := sqrt(d2)
		var nx: float
		var ny: float
		if d > 1e-9:
			nx = dx / d
			ny = dy / d
		else:
			nx = -dys * sg
			ny = dxs * sg
		x = qx + nx * rad
		y = qy + ny * rad
		# the flipper's surface velocity at the contact point
		var l := FL_LEN * t
		var w := fw[s]
		var svx := w * l * (-sg * sn)
		var svy := w * l * c
		var rvx := ux - svx
		var rvy := uy - svy
		var vn := rvx * nx + rvy * ny
		if vn < 0.0:
			rvx -= (1.0 + FL_E) * vn * nx
			rvy -= (1.0 + FL_E) * vn * ny
			# a little grip along the rubber
			var tvx := rvx - (rvx * nx + rvy * ny) * nx
			var tvy := rvy - (rvx * nx + rvy * ny) * ny
			rvx -= tvx * 0.04
			rvy -= tvy * 0.04
			ux = rvx + svx
			uy = rvy + svy
	bx[i] = x
	by[i] = y
	vx[i] = ux
	vy[i] = uy


func _ball_pairs() -> void:
	for i in MAX_BALLS:
		if bst[i] != 1:
			continue
		for j in range(i + 1, MAX_BALLS):
			if bst[j] != 1:
				continue
			var dx := bx[j] - bx[i]
			var dy := by[j] - by[i]
			var d2 := dx * dx + dy * dy
			if d2 >= 4.0 * R * R or d2 < 1e-12:
				continue
			var d := sqrt(d2)
			var nx := dx / d
			var ny := dy / d
			var push := (2.0 * R - d) * 0.5
			bx[i] -= nx * push
			by[i] -= ny * push
			bx[j] += nx * push
			by[j] += ny * push
			var vn := (vx[j] - vx[i]) * nx + (vy[j] - vy[i]) * ny
			if vn < 0.0:
				var imp := -0.95 * vn
				vx[i] -= imp * nx
				vy[i] -= imp * ny
				vx[j] += imp * nx
				vy[j] += imp * ny


## After a tick's substeps: sensors, the drain, the saucer, the ramp, ball search.
func _after_move(i: int) -> void:
	var x := bx[i]
	var y := by[i]
	var now := 0
	for sd in SENSORS:
		var dx: float = x - sd[0]
		var dy: float = y - sd[1]
		var r: float = sd[2]
		if dx * dx + dy * dy < r * r:
			now |= 1 << int(sd[3])
	var entered := now & ~bsen[i]
	bsen[i] = now
	if entered != 0:
		for sid in 12:
			if entered & (1 << sid):
				_sensor(i, sid)
				if bst[i] != 1:
					return
	# a ball left on the plunger for 15 s launches itself (nobody holds the machine by never plunging)
	if in_lane(i) and y < PLUNGER_Y + R + 0.01 and absf(vy[i]) < 0.03 and pull == 0.0:
		bstill[i] += DT
		if bstill[i] > 15.0:
			bstill[i] = 0.0
			_launch(0.7)
		return
	# ball search: a ball that hasn't really moved for 4 s (off the plunger, out of the saucer) gets a kick
	if not in_lane(i) and absf(vx[i]) + absf(vy[i]) < 0.03:
		bstill[i] += DT
		if bstill[i] > 4.0:
			bstill[i] = 0.0
			vx[i] = 0.6 if x < 0.238 else -0.6
			vy[i] = 0.9
			_ev(E_EJECT, 1)
	else:
		bstill[i] = 0.0
	if y < -0.03 or x < -0.05 or x > W + 0.05 or y > H + 0.1:
		_drain(i)


func _sensor(i: int, sid: int) -> void:
	match sid:
		S_LANE0, S_LANE1, S_LANE2:
			_lane(sid - S_LANE0)
		S_INL, S_INR:
			if vy[i] < 0.0:
				add(1000)
				bonus += 500
				_ev(E_INLANE, sid - S_INL)
		S_OUTL, S_OUTR:
			if vy[i] < 0.0:
				add(5000)
				bonus += 500
				_ev(E_OUTLANE, sid - S_OUTL)
				_stat("outlanes")
		S_KICK:
			if kick_lit and not tilted:
				kick_lit = false
				kick_t = 1.0
				vy[i] = KICK_V
				vx[i] = 0.05
				_ev(E_KICKBACK, 0)
				_say(M_KICKBACK, 0, 1.5)
				_stat("kickbacks")
		S_ORBIT:
			if vy[i] > 0.5:
				orbits += 1
				flash[6] = 0.6
				add(5000)
				bonus += 1000
				_ev(E_ORBIT, 0)
				_say(M_ORBIT, orbits, 1.2)
				_progress(2)
				_stat("orbits")
		S_RAMP:
			if vy[i] > RAMP_V:
				bst[i] = 3
				bt[i] = 0.0
				_ev(E_RAMP_IN, 0)
			elif vy[i] > 0.0:
				_ev(E_RAMP_FAIL, 0)
		S_SHOOT:
			if vy[i] > 0.0:
				# the ball is out of the shooter lane: ball save starts
				pass
		S_SAUCER:
			var sp := absf(vx[i]) + absf(vy[i])
			if sp < 2.0:
				bst[i] = 2
				bt[i] = 0.0
				bx[i] = SAUCER.x
				by[i] = SAUCER.y
				vx[i] = 0.0
				vy[i] = 0.0
				_saucer(i)


func _lane(k: int) -> void:
	add(2000)
	bonus += 1000
	_ev(E_LANE, k)
	if skill_t > 0.0 and k == skill_lane:
		add(50000)
		_say(M_SKILL, 0, 2.5)
		_ev(E_SKILL, 0)
		_stat("skill")
	skill_t = 0.0
	skill_lane = -1
	_progress(4)
	lanes |= 1 << k
	if lanes == 7:
		lanes = 0
		add(10000)
		bonus_x = mini(5, bonus_x + 1)
		_ev(E_LANES, bonus_x)
		_say(M_BBQ, bonus_x, 2.0)
		if not multiball and not lock_lit:
			lock_lit = true
			_say(M_LOCK_LIT, 0, 2.0)
		_stat("bbq")


func _bumper(id: int) -> void:
	flash[id] = 0.12
	bumps += 1
	add(1000 if mission != 0 else 2000)
	bonus += 100
	_ev(E_BUMP, id)
	_progress(0)
	_stat("bumps")


func _drop(j: int) -> void:
	drops |= 1 << j
	add(2500)
	bonus += 500
	_ev(E_DROP, j)
	_progress(1)
	_stat("drops")
	if drops == 7:
		banks += 1
		drop_reset = 0.8
		add(10000 * banks)
		_ev(E_DROP_BANK, banks)
		if not kick_lit:
			kick_lit = true
			_say(M_KICK_LIT, 0, 2.0)
		elif not extra_got and not extra_lit and banks >= 2:
			extra_lit = true
			_say(M_EXTRA_LIT, 0, 2.0)
		else:
			_say(M_BUNS, banks, 1.5)


func _saucer(i: int) -> void:
	add(5000)
	bonus += 1000
	flash[4] = 0.8
	_ev(E_SAUCER, 0)
	_stat("saucer")
	if extra_lit:
		extra_lit = false
		extra_got = true
		shoot_again += 1
		_ev(E_EXTRA, 0)
		_say(M_EXTRA, 0, 2.5)
		_stat("extra")
	if mission < 0 and not multiball:
		mission = mission_sel
		mission_n = 0
		_ev(E_MISSION, mission)
		_say(M_MISSION, mission, 2.5)
	if lock_lit and not multiball:
		lock_lit = false
		locked += 1
		_ev(E_LOCK, locked)
		if locked >= 2:
			locked = 0
			multiball = true
			jackpots = 0
			ejects = 2
			eject_t = 1.2
			save_t = MB_SAVE
			_say(M_MULTIBALL, 0, 3.0)
			_ev(E_MULTIBALL, 0)
			_stat("multiball")
		else:
			# the ball stays locked in the grill: a new one comes to the plunger
			bst[i] = 0
			_say(M_LOCKED, locked, 2.0)
			_serve(0.8, false)
			save_armed = BALL_SAVE


func _held(i: int) -> void:
	bt[i] += DT
	if bt[i] >= SAUCER_HOLD:
		bst[i] = 1
		bx[i] = SAUCER.x + 0.012
		by[i] = SAUCER.y - 0.012
		vx[i] = 0.95 + 0.02 * float(rand_i(5))
		vy[i] = -0.55
		bsen[i] = 1 << S_SAUCER
		_ev(E_EJECT, 0)


func _on_ramp(i: int) -> void:
	bt[i] += DT / RAMP_T
	if bt[i] >= 1.0:
		bst[i] = 1
		bx[i] = RAMP_OUT.x
		by[i] = RAMP_OUT.y
		vx[i] = 0.0
		vy[i] = -0.6
		bsen[i] = 0
		ramps += 1
		flash[5] = 0.8
		add(10000)
		bonus += 2000
		_ev(E_RAMP_OUT, 0)
		_progress(3)
		_stat("ramps")
		if multiball:
			jackpots += 1
			add(100000 + 50000 * (jackpots - 1))
			flash[7] = 1.5
			_say(M_JACKPOT, jackpots, 2.5)
			_ev(E_JACKPOT, jackpots)
			_stat("jackpots")
		elif not lock_lit:
			lock_lit = true
			_say(M_LOCK_LIT, 0, 2.0)
		else:
			_say(M_RAMP, ramps, 1.2)


func _progress(m: int) -> void:
	if mission != m or tilted:
		return
	mission_n += 1
	if mission_n >= int(MISSIONS[m][2]):
		missions_done += 1
		rank = mini(RANKS.size() - 1, rank + 1)
		add(25000 * rank)
		bonus += 10000
		mission = -1
		mission_n = 0
		mission_sel = (m + 1 + rand_i(MISSIONS.size() - 1)) % MISSIONS.size()
		_say(M_MISSION_DONE, rank, 3.0)
		_ev(E_MISSION_DONE, rank)
		_stat("missions")


func _drain(i: int) -> void:
	bst[i] = 0
	bsen[i] = 0
	if tilted:
		_ev(E_DRAIN, 0)
		return
	if save_t > 0.0:
		_ev(E_SAVE, 0)
		_say(M_SAVED, 0, 2.0)
		_serve(0.5, true)
		_stat("saves")
		return
	_ev(E_DRAIN, 0)


func _end_check() -> void:
	if phase != P_PLAY:
		return
	var n := balls_live()
	if multiball and n <= 1:
		multiball = false
		_say(M_NONE)
	if n > 0:
		return
	# the last ball is gone: count the bonus (none after a TILT)
	phase = P_BONUS
	bonus_t = 2.2 if not tilted and bonus > 0 else 0.8
	bonus_shown = 0
	if not tilted:
		_say(M_BONUS, bonus, bonus_t)


func _next_ball() -> void:
	if not tilted:
		score += bonus * bonus_x
		phase = P_PLAY
		add(0)
	tilted = false
	tilt_warn = 0
	bonus = 0
	bonus_x = 1
	multiball = false
	lanes = 0
	ejects = 0
	if shoot_again > 0:
		shoot_again -= 1
		phase = P_PLAY
		_say(M_SHOOT_AGAIN, 0, 2.0)
		_ev(E_SHOOT_AGAIN, 0)
		_serve(1.0, false)
		save_armed = BALL_SAVE
		return
	ball_n += 1
	if ball_n > balls_per:
		phase = P_OVER
		ball_n = balls_per
		_say(M_GAME_OVER, 0, 999.0)
		_ev(E_GAME_OVER, 0)
		return
	phase = P_PLAY
	_serve(1.0, false)
	save_armed = BALL_SAVE


# ------------------------------------------------------------------ what the cabinet shows

func display_text() -> String:
	var sc := fmt(score)
	if phase == P_IDLE:
		return "COSMIC\nCOOKOUT"
	if phase == P_OVER:
		return "GAME OVER\n%s" % sc
	if msg != M_NONE:
		var t := msg_line()
		if t != "":
			return t
	if phase == P_BONUS:
		return "BONUS %s\nX%d" % [fmt(bonus_shown), bonus_x]
	if mission >= 0:
		return "%s\n%s %d/%d" % [sc, MISSIONS[mission][1], mission_n, int(MISSIONS[mission][2])]
	return "%s\nBALL %d" % [sc, ball_n]


func msg_line() -> String:
	match msg:
		M_SKILL: return "SKILL SHOT\n50,000"
		M_JACKPOT: return "JACKPOT!\n%s" % fmt(100000 + 50000 * (msg_arg - 1))
		M_MULTIBALL: return "MULTIBALL!\nSHOOT THE RAMP"
		M_SAVED: return "BALL SAVED\nDON'T MOVE"
		M_EXTRA: return "EXTRA BALL!\nSHOOT AGAIN"
		M_EXTRA_LIT: return "EXTRA BALL\nIS LIT"
		M_BBQ: return "B-B-Q!\nBONUS X%d" % msg_arg
		M_KICK_LIT: return "KICKBACK\nIS LIT"
		M_KICKBACK: return "KICKBACK!"
		M_LOCK_LIT: return "LOCK IS LIT\nSHOOT THE GRILL"
		M_LOCKED: return "BALL %d\nLOCKED" % msg_arg
		M_MISSION: return "MISSION\n%s" % MISSIONS[msg_arg][0]
		M_MISSION_DONE: return "MISSION DONE!\n%s" % RANKS[msg_arg]
		M_DANGER: return "DANGER\n" + "!".repeat(msg_arg)
		M_TILT: return "TILT"
		M_PRIZE: return "REPLAY!" if msg_arg == 1 else "PRIZE %d!" % msg_arg
		M_RAMP: return "SKY RAMP\n%d" % msg_arg
		M_ORBIT: return "ORBIT\n%d" % msg_arg
		M_SHOOT_AGAIN: return "SHOOT AGAIN"
		M_BONUS: return "BONUS %s\nX%d" % [fmt(bonus_shown), bonus_x]
		M_GAME_OVER: return "GAME OVER\n%s" % fmt(score)
		M_BUNS: return "BUNS FLIPPED\nX%d" % msg_arg
	return ""


static func fmt(n: int) -> String:
	var s := str(absi(n))
	var out := ""
	var k := 0
	for i in range(s.length() - 1, -1, -1):
		out = s[i] + out
		k += 1
		if k % 3 == 0 and i > 0:
			out = "," + out
	return ("-" if n < 0 else "") + out


# ------------------------------------------------------------------ lamps
## Every lamp on the playfield: [name, x, y, colour index]; lamp_on(i) says if it's lit this tick (chases and
## flashes from the tick count, so they look the same on every screen).
const LAMP_COLS := [Color(1.0, 0.25, 0.2), Color(1.0, 0.75, 0.15), Color(0.3, 0.9, 1.0), Color(0.45, 1.0, 0.35), Color(1.0, 0.45, 0.95), Color(1, 1, 1)]
const LAMPS := [
	["lane0", 0.15, 0.965, 1], ["lane1", 0.238, 0.965, 1], ["lane2", 0.326, 0.965, 1],
	["drop0", 0.2, 0.47, 0], ["drop1", 0.238, 0.47, 0], ["drop2", 0.276, 0.47, 0],
	["kick", 0.0275, 0.15, 3], ["inl", 0.0625, 0.24, 2], ["inr", 0.4135, 0.24, 2], ["outl", 0.0275, 0.2, 0], ["outr", 0.4485, 0.2, 0],
	["lock", 0.135, 0.565, 2], ["extra", 0.15, 0.6, 1], ["mission", 0.123, 0.535, 4],
	["ramp", 0.395, 0.62, 3], ["jackpot", 0.395, 0.585, 0], ["orbit", 0.0425, 0.5, 3],
	["x2", 0.19, 0.39, 1], ["x3", 0.214, 0.405, 1], ["x4", 0.262, 0.405, 1], ["x5", 0.286, 0.39, 1],
	["m0", 0.17, 0.33, 4], ["m1", 0.204, 0.355, 4], ["m2", 0.238, 0.363, 4], ["m3", 0.272, 0.355, 4], ["m4", 0.306, 0.33, 4],
	["r0", 0.193, 0.26, 2], ["r1", 0.208, 0.278, 2], ["r2", 0.223, 0.29, 2], ["r3", 0.238, 0.294, 2], ["r4", 0.253, 0.29, 2], ["r5", 0.268, 0.278, 2],
	["again", 0.238, 0.085, 0], ["save", 0.238, 0.115, 3],
	["b0", BUMPERS[0].x, BUMPERS[0].y, 0], ["b1", BUMPERS[1].x, BUMPERS[1].y, 0], ["b2", BUMPERS[2].x, BUMPERS[2].y, 0],
	["sl", 0.105, 0.255, 5], ["sr", 0.371, 0.255, 5], ["grill", SAUCER.x, SAUCER.y, 1],
	["arrow_c", 0.238, 0.56, 1], ["arrow_l", 0.06, 0.44, 3], ["arrow_r", 0.395, 0.53, 3],
]


func lamp_on(i: int) -> bool:
	var nm: String = LAMPS[i][0]
	var blink := (tick / 8) % 2 == 0
	var fast := (tick / 4) % 2 == 0
	if phase == P_IDLE or phase == P_OVER:
		# attract mode: a chase up the table
		var y: float = LAMPS[i][2]
		var wave := int(y * 20.0)
		return (tick / 3 + 60 - wave) % 12 < 4
	if tilted:
		return false
	match nm:
		"lane0", "lane1", "lane2":
			var k := int(nm.substr(4))
			if skill_lane == k and (skill_t > 0.0 or _any_in_lane()):
				return fast
			return (lanes & (1 << k)) != 0
		"drop0", "drop1", "drop2":
			return (drops & (1 << int(nm.substr(4)))) != 0 or (drop_reset > 0.0 and fast)
		"kick":
			return kick_lit or (kick_t > 0.0 and fast)
		"inl", "inr":
			return blink and multiball
		"outl":
			return kick_lit
		"outr":
			return false
		"lock":
			return lock_lit and blink or locked > 0 and not lock_lit
		"extra":
			return extra_lit and fast
		"mission":
			return mission < 0 and not multiball and blink
		"ramp":
			return (multiball and fast) or flash[5] > 0.0 or (mission == 3 and blink)
		"jackpot":
			return multiball and blink or flash[7] > 0.0 and fast
		"orbit":
			return flash[6] > 0.0 and fast or (mission == 2 and blink)
		"x2", "x3", "x4", "x5":
			return bonus_x >= int(nm.substr(1))
		"m0", "m1", "m2", "m3", "m4":
			var k := int(nm.substr(1))
			if mission == k:
				return blink
			return mission < 0 and mission_sel == k
		"r0", "r1", "r2", "r3", "r4", "r5":
			return rank > int(nm.substr(1))
		"again":
			return shoot_again > 0
		"save":
			return (save_t > 0.0 or save_armed > 0.0 and _any_in_lane()) and blink
		"b0", "b1", "b2":
			return flash[int(nm.substr(1))] > 0.0 or (mission == 0 and blink)
		"sl", "sr":
			return flash[3] > 0.0
		"grill":
			return flash[4] > 0.0 and fast or ((lock_lit or extra_lit or mission < 0 and not multiball) and blink)
		"arrow_c":
			return (lock_lit or extra_lit) and fast
		"arrow_l":
			return mission == 2 and fast
		"arrow_r":
			return (multiball or mission == 3) and fast
	return false


## Every lamp as bits (the spectators' packet).
func lamp_bits() -> PackedByteArray:
	var out := PackedByteArray()
	out.resize((LAMPS.size() + 7) / 8)
	for i in LAMPS.size():
		if lamp_on(i):
			out[i / 8] |= 1 << (i % 8)
	return out


# ------------------------------------------------------------------ the bot (labs: the paytable's return)
## A simulated player: flips when a ball comes into reach of a flipper (after a reaction delay, with misses),
## holds a cradled ball now and then, plunges with a random pull. skill 0..1.
class Bot:
	var skill := 0.6
	var r := RandomNumberGenerator.new()
	var hold := [0, 0]           # ticks to keep holding
	var wait := [0, 0]           # ticks until a decided flip
	var cool := [0, 0]           # ticks of not looking (a miss)
	var pulling := 0
	var pull_for := 0

	func _init(sk: float, seed_v: int) -> void:
		skill = sk
		r.seed = seed_v

	func bits(sim) -> int:
		var b := 0
		if sim.phase != sim.P_PLAY:
			return 0
		# the plunger: pull for a while, then let go
		var lane := false
		for i in sim.MAX_BALLS:
			if sim.in_lane(i) and sim.by[i] < 0.08 and absf(sim.vy[i]) < 0.05:
				lane = true
		if lane:
			if pull_for == 0:
				pull_for = r.randi_range(25, 58)
			pulling += 1
			if pulling < pull_for:
				b |= 4
			else:
				pulling = 0
				pull_for = 0
		for s in 2:
			if cool[s] > 0:
				cool[s] -= 1
			if wait[s] > 0:
				wait[s] -= 1
				if wait[s] == 0:
					hold[s] = r.randi_range(8, 16)
			if hold[s] > 0:
				hold[s] -= 1
				b |= 1 << s
				continue
			if wait[s] > 0 or cool[s] > 0:
				continue
			# a ball coming at this flipper? (where it will cross the flipper line, and how soon)
			var p: Vector2 = sim.PIVOTS[s]
			var lo: float = p.x - 0.005 if s == 0 else p.x - 0.08
			var hi: float = p.x + 0.08 if s == 0 else p.x + 0.005
			for i in sim.MAX_BALLS:
				if sim.bst[i] != 1 or sim.in_lane(i):
					continue
				var x: float = sim.bx[i]
				var y: float = sim.by[i]
				var uy: float = sim.vy[i]
				var line := p.y + 0.015 - absf(x - p.x) * 0.25
				var soon := 99.0
				if uy < -0.05:
					soon = (y - line) / -uy * 60.0
				elif y < line + 0.05 and absf(sim.vx[i]) < 0.6:
					soon = 0.0   # (rolling about on the flipper)
				var xi: float = x + sim.vx[i] * soon / 60.0
				if xi < lo or xi > hi or y < p.y - 0.03 or soon > 4.0 + 3.0 * (1.0 - skill):
					continue
				if r.randf() < 0.15 + 0.85 * skill:
					wait[s] = maxi(1, int(soon) - r.randi_range(1, 3) + int((1.0 - skill) * r.randi_range(-2, 4)))
				else:
					cool[s] = 25   # (looked away: no flip this time)
				break
		return b
