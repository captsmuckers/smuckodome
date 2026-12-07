extends "res://scripts/modes/round_mode.gd"
## SPRINKLER JUMP: a giant lawn-sprinkler arm sweeps the yard at shin height and keeps speeding up.
## Jump it or get knocked flat and soaked (out for the round). Shoving people into it is legal.
## Last one dry wins the round, best of 3. Design: jobs/sprinkler_jump.md.
##
## Builder's notes (2026-11-28)
## - Hits are worked out in code, not by physics: the arm itself has no collider. Every tick each arm's
##   sweep (last angle -> this angle, widened by the arm + body radius at that distance) is tested against
##   every player's angle around the hub. Low arm: hit if your feet are below LOW_TOP. High arm: hit if
##   your head is above HIGH_BOT (standing heads are 1.7 m, so you only get hit if you jump into it).
## - What to tune: ROUNDS_CFG (start speed, step, cap per round), STEP (seconds between speed-ups),
##   WARN (hiss + spray warning before each change), round_time. The labs measure it:
##   sj_jump (timed jumps clear the arm, slow and fast), sj_hit (standing still gets you knocked out),
##   sj_duck (staying down clears the high arm, jumping into it doesn't), sj_match (8 bots, whole match).
## - Rounds: 1 = one low arm. 2 = two low arms + reversals. 3 = low arm + high blue arm + reversals.
##   Puddles (slippery) are on the lawn every round: the sprinkler made them.
## - Bots time the arm from its real angle and speed, with an error that grows with the speed, and
##   shove neighbours just before the arm reaches them. They don't jump while the high arm is close.
## - Unfinished / ideas: knocked-out players only watch from the porch (a hose to spray the survivors
##   would be fun); there is no sit/lie pose for the soaked, they just ragdoll from the knock.

const META := {
	"id": "sprinkler_jump",
	"name": "SPRINKLER JUMP",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Jump the giant sprinkler arm every time it sweeps past. Last one dry wins the round.",
		"how": [
			"{jump} the yellow arm: it sweeps at shin height and hisses before it speeds up or reverses.",
			"{slap} shoves people into its path. The puddles are slippery.",
			"Round 2: two arms. Round 3: a high blue arm too: stay DOWN for that one.",
			"Best of 3. After %d s it speeds up every %.1f s; at the buzzer it's two arms, flat out, until one is dry." % [OVERTIME, OT_STEP],
		],
		"tip": "A friendly shove right before the arm arrives is just good lawn care.",
		"score": "Last one dry takes the round. {rounds}. The arm knocks you flat: soaked, out for the round.",
		"controls": [["{move}", "Move"], ["{jump}", "Jump the arm"], ["{slap}", "Shove someone"]],
		"team": "Free-for-all",
	},
	"settings": [
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,11,13,0,0,0",
	"labs": ["sj_jump", "sj_hit", "sj_duck", "sj_match", "sj_grace", "sj_overtime", "sj_big", "sprinkler_jump_settings"],
}

const ARM_R := 7.0          # arm reach from the hub
const YARD_R := 7.7         # fence ring
const HUB_R := 0.6
const HUB_H := 1.6          # tall enough that nobody can stand on it to dodge the low arm
const LOW_Y := 0.33         # low arm centre height
const PIPE_R := 0.17
const LOW_TOP := 0.45       # feet below this when the low arm passes = hit
const HIGH_Y := 2.05        # high arm centre height
const HIGH_BOT := 1.9       # head above this when the high arm passes = hit (standing head ~1.7)
const BODY_R := 0.35
const HALF_H := 0.85        # player capsule: centre to feet
const STEP := 6.0           # seconds between speed changes
const OVERTIME := 40.0      # from here on a speed-up every OT_STEP s (round_time is 55)
const OT_STEP := 2.5
const OT_ADD := 0.5         # rad/s added at each of those (review 3.13 S2: was step x 0.6)
const OT_CAP := 1.7
const GRACE := PI * 0.5     # no hits until the arm has turned this far after GO (review 3.13 S1)
const BUZZER_STEP := 1.5    # overtime (the clock ran out with 2+ dry): two low arms, +BUZZER_ADD every this many s
const BUZZER_ADD := 0.5
const BUZZER_CAP := 7.0     # at this speed two arms come round faster than anyone can stay in the air
const WARN := 1.6           # hiss + spray this long before each change
const SPIN_ACCEL := 2.6     # rad/s^2: how fast the arm reaches a new speed (and turns round on a reversal)
const OUT_DELAY := 1.4      # lie on the lawn this long, then you're sent to the porch
const PORCH := Vector3(0, 0, 11.0)
## Per round: arms ("low", "low2" = two low arms, "lowhigh"), start speed, step, cap (rad/s), reversals.
const ROUNDS_CFG := [
	{"arms": "low", "w0": 1.6, "step": 0.42, "cap": 4.4, "rev": false, "name": "ONE ARM"},
	{"arms": "low2", "w0": 1.2, "step": 0.28, "cap": 2.8, "rev": true, "name": "TWO ARMS"},
	{"arms": "lowhigh", "w0": 1.3, "step": 0.3, "cap": 2.6, "rev": true, "name": "HIGH ARM TOO"},
]
const PUDDLES := [[3.2, 0.4, 1.0], [5.4, 1.9, 1.2], [2.4, 2.9, 0.8], [4.8, 3.9, 1.1], [5.6, 5.2, 0.9], [3.8, 5.9, 1.0]]
const BOT_NAMES := ["Gnome", "Hosepipe", "Mulch", "Daisy", "Turf", "Rake", "Clover", "Divot", "Hedge", "Weed", "Pansy",
	"Nozzle", "Sod", "Thatch", "Puddle"]

var arm = null              # the kinematic arm entity (server)
var cfg: Dictionary = {}
var ang := 0.0              # arm angle (around +Y; same sense as atan2(-z, x))
var prev_ang := 0.0
var omega := 0.0            # signed rad/s
var target_w := 0.0         # unsigned target speed
var spin_dir := 1.0
var _clock := 0.0
var _events := 0
var _next_t := STEP
var _ot_first := -1
var _warned := false
var _next_kind := "faster"
var _spray_t := 0.0
var out := {}               # pid -> true (out this round)
var _pending := {}          # pid -> seconds until sent to the porch
var _hit_this_tick: Array = []
var last_shove := {}        # victim pid -> [shover pid, clock]
var cleared := {}           # pid -> arms jumped (whole match)
var shoves_in := {}         # pid -> people shoved into the arm (whole match)
var first_out := {}         # pid -> times first one soaked
var my_bots: Array = []
var _bt := 0.0
var _round_lens: Array = []
var _timeouts: Array = []      # survivors at each timeout (labs)
var _hits_total := 0
var _lab_phase := 0
var _sj_t := 0.0
var _ducked := 0
var _tick_dt := 1.0 / 60.0
var _travel := 0.0          # how far the arm has turned since GO (hits start at GRACE)
var _buzz_t := 0.0          # overtime: seconds to the next speed-up
var _start_clear: Array = []   # labs: start angle's clearance / half the biggest gap, per round
var _grace_hits := 0        # labs: hits during the grace (must stay 0)
var _ot_rounds := 0
var _ended_in_ot := false
var _ot_len := 0.0


func _init() -> void:
	round_time = 55.0
	cam_dist = 11.0
	cam_pitch = -36.0
	spawn_center = Vector3(0, 1.0, 4.5)
	kill_y = -6.0


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	wall_in(Vector3(-13, -3, -13), Vector3(13, 0, 13))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(26, 1, 26), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(10, 10), 7, "nwe")
	# Hub: a big brass sprinkler head on a riser (tall, so nobody stands on it to skip the arm).
	Build.cyl(self, HUB_R, HUB_H, Vector3(0, HUB_H * 0.5, 0), Color(0.3, 0.55, 0.3))
	Build.cyl(self, HUB_R + 0.25, 0.25, Vector3(0, 0.12, 0), Color(0.5, 0.5, 0.52), Vector3.ZERO, false)
	Build.cyl(self, HUB_R * 0.8, 0.3, Vector3(0, HUB_H + 0.15, 0), Color(0.85, 0.65, 0.25), Vector3.ZERO, false)
	# Fence ring: tall invisible colliders (you can't hop out), short fence models on top.
	var n := 28
	for i in n:
		var a0 := TAU * i / n
		var a1 := TAU * (i + 1) / n
		var p0 := Vector3(cos(a0), 0, sin(a0)) * YARD_R
		var p1 := Vector3(cos(a1), 0, sin(a1)) * YARD_R
		var d := p1 - p0
		var yaw := rad_to_deg(atan2(-d.z, d.x))
		Build.collider(self, Vector3(d.length() + 0.05, 2.6, 0.3), (p0 + p1) * 0.5 + Vector3(0, 1.3, 0), yaw)
		if Net.dedicated or not Build.Models.exists("suburban/fence"):
			Build.box(self, Vector3(d.length(), 0.9, 0.12), (p0 + p1) * 0.5 + Vector3(0, 0.45, 0), Color(0.95, 0.95, 0.9), Vector3(0, yaw, 0), false)
		else:
			Build.fence_line(self, p0, p1, "suburban/fence", d.length(), 0.9)
	# Puddles: the sprinkler made them. Slippery underfoot.
	for pd in PUDDLES:
		var pos := Vector3(cos(pd[1]) * pd[0], 0.02, sin(pd[1]) * pd[0])
		var pb = Build.cyl(self, pd[2], 0.04, pos, Color(0.35, 0.7, 1.0, 0.55))
		pb.set_meta("slippery", true)
		var pm := PhysicsMaterial.new()
		pm.friction = 0.05
		pb.physics_material_override = pm
	# The porch where the soaked dry off.
	Build.box(self, Vector3(9, 0.3, 3.2), PORCH + Vector3(0, 0.15, 0.4), WOOD)
	Build.board(self, "DRYING OFF", PORCH + Vector3(0, 0.3, 1.8), 0.0, 40)
	Build.board(self, "SPRINKLER JUMP", Vector3(0, 0, -YARD_R - 1.4), 0.0, 56)
	for x in [-3.0, 0.0, 3.0]:
		Build.model(self, "holiday/bench", PORCH + Vector3(x, 0.3, 1.0), Vector3(1.8, 0, 0), 180.0)
	Build.model(self, "survival/bucket", PORCH + Vector3(4.0, 0.3, -0.6), Vector3(0, 0.5, 0))


# ------------------------------------------------------------------ rounds (server)

func round_spawn(_pid: int, i: int) -> Vector3:
	var n := maxi(everyone().size(), 1)
	var r := 4.2
	if n > 6:
		r = 3.0 if i % 2 == 0 else 5.4
	var a := TAU * i / n + 0.3
	return Vector3(cos(a) * r, 1.0, sin(a) * r)


func setup_round(n: int) -> void:
	if Net.lab == "sj_match" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(7)
	elif Net.lab == "sj_big" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(15)   # 16 players: the lobby cap
	elif Net.lab == "sj_overtime" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(2)
	cfg = ROUNDS_CFG[clampi(n - 1, 0, ROUNDS_CFG.size() - 1)]
	if Net.lab == "sj_duck":
		cfg = {"arms": "high", "w0": 2.0, "step": 0.0, "cap": 2.0, "rev": false, "name": "HIGH ARM ONLY"}
	elif Net.lab in ["sj_jump", "sj_hit", "sj_grace"]:
		cfg = {"arms": "low", "w0": 2.0, "step": 0.0, "cap": 2.0, "rev": false, "name": "LAB"}
	_clock = 0.0
	_events = 0
	_next_t = STEP
	_ot_first = -1
	_warned = false
	_next_kind = "faster"
	out.clear()
	_pending.clear()
	last_shove.clear()
	_travel = 0.0
	for pid in everyone():
		var p = game.players_by_peer.get(pid)
		if p != null:
			p.eliminated = false
	ang = _gap_angle()
	if Net.lab in ["sj_jump", "sj_hit", "sj_duck", "sj_grace"]:
		ang = 0.0
		round_time = 999.0
		var host = game.players_by_peer.get(1)
		if host != null:
			# 4 m out, about 1.6 s ahead of the arm (sj_grace: right in front of it, 0.3 rad)
			var a := 0.3 if Net.lab == "sj_grace" else 3.2
			respawn(host, Vector3(cos(a) * 4.0, 1.0, -sin(a) * 4.0))
	elif Net.lab == "sj_overtime":
		round_time = 7.0   # the buzzer goes with all three dry
	prev_ang = ang
	omega = 0.0
	target_w = cfg.w0
	spin_dir = 1.0 if randf() < 0.5 or Net.lab != "" else -1.0
	_spawn_arm()


## The round banner names the arms ("ROUND 2 · TWO ARMS").
func round_banner() -> String:
	return "ROUND %d  ·  %s" % [round_n, str(cfg.get("name", ""))]


## Start the arm in the middle of the biggest gap between players (review 3.13 S1), so nobody is under it.
func _gap_angle() -> float:
	var phis: Array = []
	for pid in everyone():
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			phis.append(atan2(-p.global_position.z, p.global_position.x))
	if phis.is_empty():
		return randf() * TAU
	phis.sort()
	var best := TAU
	var at := float(phis[0]) + PI
	if phis.size() > 1:
		best = 0.0
		for j in phis.size():
			var a0: float = phis[j]
			var a1: float = phis[(j + 1) % phis.size()] + (TAU if j == phis.size() - 1 else 0.0)
			if a1 - a0 > best:
				best = a1 - a0
				at = a0 + (a1 - a0) * 0.5
	var clear := TAU
	for f in phis:
		clear = minf(clear, absf(wrapf(float(f) - at, -PI, PI)))
	_start_clear.append(snappedf(clear / maxf(best * 0.5, 0.001), 0.01))
	return wrapf(at, -PI, PI)


func _arm_parts(high: bool, side: float) -> Array:
	var y := HIGH_Y if high else LOW_Y
	var col := Color(0.25, 0.5, 0.95) if high else Color(1.0, 0.82, 0.1)
	var tip := Color(0.9, 0.2, 0.15)
	var parts: Array = [
		{"shape": "cyl", "radius": PIPE_R, "height": ARM_R - HUB_R, "offset": Vector3(side * (ARM_R + HUB_R) * 0.5, y, 0),
			"rot": Vector3(0, 0, 90), "color": col, "nocol": true},
		{"shape": "sphere", "radius": 0.26, "offset": Vector3(side * ARM_R, y, 0), "color": tip, "nocol": true},
	]
	for k in 3:
		parts.append({"shape": "sphere", "radius": 0.21, "offset": Vector3(side * (2.0 + k * 1.6), y, 0), "color": tip, "nocol": true})
	if high:
		parts.append({"shape": "cyl", "radius": 0.12, "height": 0.5, "offset": Vector3(0, HUB_H + 0.25, 0), "color": col, "nocol": true})
	return parts


func _spawn_arm() -> void:
	if arm != null and is_instance_valid(arm):
		game.despawn(arm.eid)
	var parts: Array = []
	match cfg.arms:
		"low":
			parts = _arm_parts(false, 1.0)
		"low2":
			parts = _arm_parts(false, 1.0) + _arm_parts(false, -1.0)
		"lowhigh":
			parts = _arm_parts(false, 1.0) + _arm_parts(true, -1.0)
		"high":
			parts = _arm_parts(true, 1.0)
	arm = game.spawn("kinematic", Transform3D(Basis(Vector3.UP, ang), Vector3.ZERO), {"parts": parts})


## [angle offset, high?] for each arm in this round.
func _arms() -> Array:
	match cfg.get("arms", "low"):
		"low2":
			return [[0.0, false], [PI, false]]
		"lowhigh":
			return [[0.0, false], [PI, true]]
		"high":
			return [[0.0, true]]
	return [[0.0, false]]


func server_tick(dt: float) -> void:
	_bt += dt
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab in ["sj_match", "sj_big", "sj_overtime"]:
		game.inputs[1] = bot_input(1, _bt)
	if Net.lab == "sj_overtime" and phase == "post" and not lab_m.has("_done"):
		lab_m = {"_done": true, "winners": _last_winners.size(), "overtimes": _ot_rounds, "ended_in_overtime": _ended_in_ot,
			"overtime_s": snappedf(_ot_len, 0.1), "omega": snappedf(absf(omega), 0.1), "hits": _hits_total}
		if _ot_rounds < 1 or not _ended_in_ot or _last_winners.size() != 1 or _ot_len >= OVERTIME_MAX - 0.5:
			lab_m["FAIL"] = "a buzzer with three dry didn't end in overtime with one winner (before the 20 s cap)"
		lab_report()
	super.server_tick(dt)
	_spin_tick(dt)
	_pending_tick(dt)


func _spin_tick(dt: float) -> void:
	var want := target_w * spin_dir if phase == "play" else (0.4 * spin_dir if phase == "post" else 0.0)
	omega = move_toward(omega, want, SPIN_ACCEL * dt)
	prev_ang = ang
	ang = wrapf(ang + omega * dt, -PI, PI)
	if arm != null and is_instance_valid(arm):
		arm.global_transform = Transform3D(Basis(Vector3.UP, ang), Vector3.ZERO)
	if phase != "play" or absf(omega) < 0.3:
		return
	_spray_t -= dt
	if _spray_t <= 0.0:
		_spray_t = 0.55
		for a in _arms():
			var aa: float = ang + a[0]
			var y: float = HIGH_Y if a[1] else LOW_Y
			game.fx("splash", Vector3(cos(aa) * ARM_R, y + 0.3, -sin(aa) * ARM_R), 0.3)
			# the arm swishing round (faster arm = higher swish)
			game.sfx("whoosh", Vector3(cos(aa) * ARM_R * 0.6, y, -sin(aa) * ARM_R * 0.6), 0.7, clampf(0.8 + absf(omega) * 0.12, 0.8, 1.5))


func _pending_tick(dt: float) -> void:
	for pid in _pending.keys():
		_pending[pid] -= dt
		if _pending[pid] <= 0.0:
			_pending.erase(pid)
			var p = game.players_by_peer.get(pid)
			if p != null and is_instance_valid(p):
				_to_porch(p)


func _to_porch(p) -> void:
	respawn(p, PORCH + Vector3(randf_range(-3.5, 3.5), 1.4, randf_range(-0.6, 1.2)))
	p.eliminated = true


func round_tick(dt: float) -> void:
	_clock += dt
	_tick_dt = dt
	_hit_this_tick.clear()
	_schedule_tick()
	_hits_tick()
	_escape_tick()
	_sj_tick(dt)
	if Net.lab in ["sj_jump", "sj_hit", "sj_duck", "sj_grace"]:
		return
	var alive := alive_ids()
	var n := everyone().size()
	if n >= 2 and alive.size() <= 1:
		end_round(alive if not alive.is_empty() else _hit_this_tick.duplicate())
	elif n == 1 and alive.is_empty():
		end_round([])



## Names for the calls: test bots aren't in Net.players, so fall back to the body's name.
func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return Net.players[pid].name
	var p = game.players_by_peer.get(pid) if game else null
	if p != null and is_instance_valid(p) and str(p.pname) != "":
		return p.pname
	return "someone"


func alive_ids() -> Array:
	var ids: Array = []
	for pid in everyone():
		if not out.has(pid) and game.players_by_peer.has(pid):
			ids.append(pid)
	return ids


func timeout_winners() -> Array:
	_timeouts.append(alive_ids().size())
	return alive_ids()   # 2+ still dry: overtime (below), never a shared round


## The buzzer with 2+ dry: two low arms, no reversals, faster every BUZZER_STEP s up to BUZZER_CAP, where
## nobody can clear both. It always ends well inside the machine's 20 s.
func overtime_begin(_tied: Array) -> bool:
	_ot_rounds += 1
	var two: bool = cfg.get("arms", "") == "low2"
	cfg = cfg.duplicate()
	cfg["arms"] = "low2"
	if not two:
		_spawn_arm()
	cfg["rev"] = false
	target_w = maxf(target_w, float(cfg.cap))
	_buzz_t = BUZZER_STEP
	game.fx("steam", Vector3(0, HUB_H + 0.4, 0), 2.0)
	return true


func overtime_center() -> Vector3:
	return Vector3.ZERO   # (the machine's 20 s fallback: closest to the hub)


func end_round(winners: Array) -> void:
	if phase == "play":
		_round_lens.append(snappedf(_clock, 0.1))
		_ended_in_ot = overtime
		_ot_len = overtime_t if overtime else 0.0
	super.end_round(winners)


## Benched players (joined mid-round, or not in the sudden-death round) watch from the porch.
func bench_spot(_p):
	return PORCH + Vector3(randf_range(-3.5, 3.5), 1.4, randf_range(-0.6, 1.2))


## Speed-ups (and reversals from round 2) every STEP seconds, each one warned by a hiss and a spray.
## From OVERTIME on, the hose is "stuck on full": a speed-up every OT_STEP seconds past the cap, no reversals,
## so rounds end instead of timing out.
func _schedule_tick() -> void:
	if overtime:
		_buzz_t -= _tick_dt
		if _buzz_t <= 0.0:
			_buzz_t = BUZZER_STEP
			target_w = minf(target_w + BUZZER_ADD, BUZZER_CAP)
			game.fx("steam", Vector3(0, HUB_H + 0.4, 0), 1.2)
		return
	if float(cfg.step) <= 0.0 and not cfg.rev:
		return
	var ot := _next_t >= OVERTIME
	var warn := WARN if not ot else 0.9
	if not _warned and _clock >= _next_t - warn:
		_warned = true
		_next_kind = "faster"
		if not ot and cfg.rev and _events % 3 == 1:
			_next_kind = "reverse"
		elif not ot and target_w >= float(cfg.cap) - 0.01:
			_next_kind = "reverse" if cfg.rev else "none"
		if _next_kind != "none":
			game.fx("steam", Vector3(0, HUB_H + 0.4, 0), 1.6)
			for a in _arms():
				var aa: float = ang + a[0]
				game.fx("steam", Vector3(cos(aa) * ARM_R * 0.6, 0.6, -sin(aa) * ARM_R * 0.6), 1.0)
			if not ot:
				game.announce("HSSSSS...")
	if _clock >= _next_t:
		_events += 1
		_warned = false
		if _next_kind == "reverse":
			spin_dir = -spin_dir
			game.announce("REVERSE!", true)
		elif _next_kind == "faster":
			var cap := float(cfg.cap) * (OT_CAP if ot else 1.0)
			target_w = minf(target_w + (OT_ADD if ot else float(cfg.step)), cap)
			if ot and _events == _ot_first:
				game.announce("FULL BLAST!", true)
			elif not ot:
				game.announce("FASTER!")
		_next_t = _next_t + (STEP if _next_t + STEP < OVERTIME else OT_STEP)
		if _next_t >= OVERTIME and _ot_first < 0:
			_ot_first = _events + 1


func _hits_tick() -> void:
	var dang := wrapf(ang - prev_ang, -PI, PI)
	_travel += absf(dang)
	if _travel < GRACE:
		return   # the arm has to turn GRACE after GO before it can soak anyone
	for pid0 in everyone():
		var p = game.players_by_peer.get(pid0)
		if p == null or not is_instance_valid(p):
			continue
		var pid: int = p.peer_id
		if out.has(pid):
			continue
		var pos: Vector3 = p.global_position
		var r := Vector2(pos.x, pos.z).length()
		if r > ARM_R + BODY_R or r < HUB_R - 0.2:
			continue
		var phi := atan2(-pos.z, pos.x)
		var w := (PIPE_R + BODY_R) / maxf(r, 0.5)
		for a in _arms():
			var a0: float = prev_ang + a[0]
			var d0 := wrapf(phi - a0, -PI, PI)
			var d1 := d0 - dang
			var crossing := absf(d0) < 1.0 and signf(d0) != signf(d1)
			if not crossing and minf(absf(d0), absf(d1)) >= w:
				continue
			var high: bool = a[1]
			var hit := (pos.y + HALF_H > HIGH_BOT) if high else (pos.y - HALF_H < LOW_TOP)
			if hit:
				_knock_out(p, high, signf(dang) if dang != 0.0 else 1.0, r)
				break
			if crossing:
				if high:
					_ducked += 1
				else:
					bump(cleared, pid)


func _knock_out(p, high: bool, dirn: float, r: float) -> void:
	var pid: int = p.peer_id
	out[pid] = true
	_hit_this_tick.append(pid)
	_hits_total += 1
	_pending[pid] = OUT_DELAY
	var pos: Vector3 = p.global_position
	var radial := Vector3(pos.x, 0, pos.z).normalized()
	# The arm moves along +ang: tangent of (cos a, 0, -sin a) is (-sin a, 0, -cos a).
	var phi := atan2(-pos.z, pos.x)
	var tangent := Vector3(-sin(phi), 0, -cos(phi)) * dirn
	var spd := clampf(absf(omega) * r * 0.5, 4.0, 9.0)
	var up := 3.0 if high else 5.0
	p.apply_central_impulse((tangent * spd + radial * 1.5 + Vector3.UP * up) * p.mass)
	p.knock(3.0)
	game.fx("splash", pos, 1.4)
	var left := alive_ids().size()
	if out.size() == 1 and players().size() >= 3:
		first_out[pid] = first_out.get(pid, 0) + 1
	var sh: Array = last_shove.get(pid, [0, -100.0])
	if _clock - float(sh[1]) < 2.0 and int(sh[0]) != pid and int(sh[0]) != 0:
		bump(shoves_in, int(sh[0]))
	game.announce("%s: SOAKED%s" % [pname_of(pid).to_upper(), ("  ·  %d LEFT" % left) if left > 1 else ""], left <= 2)


## Somehow out of the yard (over the fence, through the floor) = out.
func _escape_tick() -> void:
	for pid0 in everyone():
		var p = game.players_by_peer.get(pid0)
		if p == null or not is_instance_valid(p) or out.has(pid0):
			continue
		var pos: Vector3 = p.global_position
		if Vector2(pos.x, pos.z).length() > YARD_R + 0.6 or pos.y < -2.0:
			out[p.peer_id] = true
			_hit_this_tick.append(p.peer_id)
			_to_porch(p)
			game.announce("%s: SOAKED" % pname_of(p.peer_id).to_upper())


func on_player_fell(p) -> void:
	if phase == "play" and not out.has(p.peer_id):
		out[p.peer_id] = true
	_to_porch(p)


func on_player_spawned(p) -> void:
	if round_n > 0 and phase == "play":
		out[p.peer_id] = true
		_to_porch(p)   # joined mid-round: watch this one


func on_slap(a, b) -> void:
	if a != null and b != null and b.get("peer_id") != null:
		last_shove[b.peer_id] = [a.peer_id, _clock]


# ------------------------------------------------------------------ HUD, prompts, results

## No extra HUD lines: the arm is the speedometer, the SOAKED call says how many are left.
func round_lines() -> Array:
	return []


func prompt_for(player) -> String:
	if int(player.net_flags) & 8:
		return "OUT"
	return ""   # the Tab card explains the arm; nothing to press until it comes


func extra_results() -> Array:
	var lines: Array = []
	award(lines, cleared, "Lawn hurdler: %s (%d arms jumped)")
	award(lines, shoves_in, "Yard bully: %s (%d people shoved into the arm)")
	award(lines, first_out, "First one soaked: %s (%d times)", "shame")
	return lines


# ------------------------------------------------------------------ bots

## Seconds until arm `a` reaches angle phi (INF if it's barely turning).
func _eta(phi: float, a: Array) -> float:
	if absf(omega) < 0.25:
		return INF
	var aa: float = ang + a[0]
	var d := fposmod(phi - aa, TAU) if omega > 0.0 else fposmod(aa - phi, TAU)
	return d / absf(omega)


const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	if out.has(pid) or phase != "play":
		var idle := Vector2(sin(t * 0.5 + pid), cos(t * 0.4 + pid)) * 0.2 if phase != "play" else Vector2.ZERO
		return {"m": idle, "b": 0}
	var pos: Vector3 = p.global_position
	var r := Vector2(pos.x, pos.z).length()
	var phi := atan2(-pos.z, pos.x)
	# hold a favourite distance from the hub, drifting around a little
	var want_r := 2.4 + fmod(pid * 1.37, 3.4)
	var radial := Vector3(pos.x, 0, pos.z).normalized() if r > 0.1 else Vector3.RIGHT
	var mv := radial * clampf((want_r - r) * 0.8, -1.0, 1.0)
	mv += Vector3(sin(t * 0.6 + pid), 0, cos(t * 0.7 + pid * 1.7)) * 0.25
	var b := 0
	# shove: a neighbour the arm reaches in about half a second
	var near = null
	var nd := 1.4
	for o in players():
		if o == p or out.has(o.peer_id):
			continue
		var d: float = o.global_position.distance_to(pos)
		if d < nd:
			nd = d
			near = o
	if near != null:
		var op: Vector3 = near.global_position
		var ophi := atan2(-op.z, op.x)
		var soon := INF
		for a in _arms():
			if not a[1]:
				soon = minf(soon, _eta(ophi, a))
		if soon > 0.3 and soon < 0.7 and fmod(t * 1.7 + pid * 0.37, 1.0) < 0.5:
			var to := op - pos
			mv = Vector3(to.x, 0, to.z).normalized()
			if p.slap_cd <= 0.0 and nd < 1.2:
				b |= 4
	# jump the low arm(s); stay down for the high one
	var low_eta := INF
	var high_eta := INF
	for a in _arms():
		var e := _eta(phi, a)
		if a[1]:
			high_eta = minf(high_eta, e)
		else:
			low_eta = minf(low_eta, e)
	var err := ((0.1 + 0.06 * absf(omega)) * sin(t * 1.9 + pid * 2.3) + 0.06 * sin(t * 5.3 + pid)) * lerpf(1.6, 0.5, BotBrain.skill(pid))
	var perfect := Net.lab == "sj_jump" or (Net.lab == "sj_overtime" and not overtime)
	var lead := 0.5 + (err if not perfect else 0.0)   # sj_jump (and sj_overtime until the buzzer): perfect jumpers
	if absf(low_eta - lead) < 0.035 and not (high_eta < 1.15 and low_eta > 0.3):
		b |= 1
	var m := Vector2(mv.x, mv.z).limit_length(1.0)
	return {"m": m, "a": Vector3(m.x, 0, m.y) if (b & 4) == 0 else mv, "b": b}


func _spawn_my_bots(count: int) -> void:
	for k in count:
		var pid := 930 + k
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": BOT_NAMES[k], "color": Color.from_hsv(fmod(k * 0.14 + 0.05, 1.0), 0.65, 0.95)})
		game.spawn("player", round_spawn(pid, k + 1), d)
		my_bots.append(pid)
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1


# ------------------------------------------------------------------ labs

func _sj_tick(dt: float) -> void:
	if not Net.lab in ["sj_jump", "sj_hit", "sj_duck", "sj_grace"]:
		return
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	_sj_t += dt
	match Net.lab:
		"sj_jump":
			# The host plays like a bot (timed jumps) at 2 rad/s, then at 3.6 rad/s.
			game.inputs[1] = bot_input(1, _bt)
			var c: int = cleared.get(1, 0)
			lab_m["_feet"] = maxf(float(lab_m.get("_feet", 0.0)), host.global_position.y - HALF_H)
			if c >= 3 and _lab_phase == 0:
				_lab_phase = 1
				target_w = 3.6
			if out.has(1):
				lab_m = {"cleared": c, "omega": absf(omega), "t": _sj_t, "FAIL": "a timed jump got hit"}
				lab_report()
			elif c >= 7:
				lab_m = {"cleared": c, "omega": absf(omega), "t": _sj_t, "jump_feet": lab_m.get("_feet", 0.0)}
				lab_report()
			elif _sj_t > 40.0:
				lab_m = {"cleared": c, "FAIL": "too few passes"}
				lab_report()
		"sj_grace":
			# Standing right in front of the arm at GO: its first pass (inside the grace) must not soak you;
			# the next one does.
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if _lab_phase == 0:
				_lab_phase = 1   # (the host's body arrives after setup_round: put it just ahead of the arm at GO)
				var a0 := ang + 0.3 * signf(spin_dir)
				respawn(host, Vector3(cos(a0) * 4.0, 1.0, -sin(a0) * 4.0))
				lab_m["travel_at_go"] = snappedf(_travel, 0.01)
			elif out.has(1):
				lab_m = {"travel_at_hit": snappedf(_travel, 0.01), "grace": snappedf(GRACE, 0.01), "t": snappedf(_sj_t, 0.01)}
				if _travel < GRACE:
					lab_m["FAIL"] = "soaked inside the grace"
				lab_report()
			elif _sj_t > 12.0:
				lab_m = {"FAIL": "never soaked after the grace"}
				lab_report()
		"sj_hit":
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if out.has(1) and _lab_phase == 0:
				_lab_phase = 1
				lab_m = {"hit_at": _sj_t, "knocked": host.knocked > 0.0, "fling": 0.0}
				_sj_t = 0.0
			elif _lab_phase == 1 and _sj_t < 0.3:
				lab_m.fling = maxf(lab_m.fling, host.linear_velocity.length())
			elif _lab_phase == 1 and _sj_t > OUT_DELAY + 0.3:
				lab_m["on_porch"] = host.global_position.distance_to(PORCH) < 6.0
				lab_m["eliminated"] = host.eliminated
				if not (lab_m.knocked and lab_m.on_porch and lab_m.eliminated and float(lab_m.fling) > 3.0):
					lab_m["FAIL"] = "hit didn't knock out properly"
				lab_report()
			elif _lab_phase == 0 and _sj_t > 8.0:
				lab_m = {"FAIL": "standing still never got hit"}
				lab_report()
		"sj_duck":
			# Stand still under 3 high-arm passes, then jump into it on purpose.
			if _lab_phase == 0:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
				if out.has(1):
					lab_m = {"ducked": _ducked, "FAIL": "standing still got hit by the high arm"}
					lab_report()
				elif _ducked >= 3:
					_lab_phase = 1
					lab_m["ducked"] = _ducked
			else:
				var pos: Vector3 = host.global_position
				var e := _eta(atan2(-pos.z, pos.x), [0.0, true])
				game.inputs[1] = {"m": Vector2.ZERO, "b": 1 if absf(e - 0.45) < 0.035 else 0}
				if out.has(1):
					lab_m["jump_into_high"] = "hit"
					lab_report()
				elif _ducked >= 6:
					lab_m["FAIL"] = "jumping into the high arm didn't hit"
					lab_report()
			if _sj_t > 40.0:
				lab_m["FAIL"] = "timeout"
				lab_report()


func is_over() -> bool:
	var over := super.is_over()
	if over and Net.lab in ["sj_match", "sj_big"] and not lab_m.has("_done"):
		lab_m = {"_done": true, "rounds": round_n, "winners": match_winners().size(), "round_lens": _round_lens, "timeout_survivors": _timeouts,
			"cleared": _sum(cleared), "hits": _hits_total, "shoved_in": _sum(shoves_in), "players": players().size(),
			"overtimes": _ot_rounds, "start_clear": _start_clear}
		if match_winners().size() != 1:
			lab_m["FAIL"] = "the match should end with one winner"
		elif _sum(cleared) < 10:
			lab_m["FAIL"] = "bots hardly jumped anything"
		for c in _start_clear:
			if float(c) < 0.99:
				lab_m["FAIL"] = "the arm didn't start in the biggest gap"
		for l in _round_lens:
			if float(l) < 3.0 or float(l) > round_time + OVERTIME_MAX:
				lab_m["FAIL"] = "round length %.1f s out of range" % l
		lab_report()
	return over


func _sum(d: Dictionary) -> int:
	var s := 0
	for k in d:
		s += int(d[k])
	return s


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Out: the porch. Still dry in a round: no (any spot in the yard is under the arm; it's a short round).
func unstuck_point(p) -> Vector3:
	if out.has(p.peer_id) or p.eliminated:
		return safe_spot(p, [PORCH + Vector3(0, 1.2, 0), PORCH + Vector3(1.5, 1.2, 0)])
	return super(p)


func unstuck_allowed(p) -> String:
	if out.has(p.peer_id) or p.eliminated:
		return ""
	if _pending.has(p.peer_id):
		return "You're soaked: off to the porch!"
	if phase == "play":
		return "Keep jumping! Unstuck works between rounds or once you're out."
	return ""
