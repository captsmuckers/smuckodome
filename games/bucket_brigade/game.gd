extends "res://scripts/modes/round_mode.gd"
## BUCKET BRIGADE: a SmuckoDome mini-game (Teams, best of 3). Brief: jobs/bucket_brigade.md.
##
## RED (west, -x) and BLUE (east, +x) each have a kiddie pool. A spigot in the middle of the yard has four
## taps; a bucket held (or set down) under a tap fills up. Carry it to your pool and hold it over the water
## to pour. The fuller pool when the clock runs out (60 s) wins the round; a pool filled to the brim wins
## it early.
## Water is real here: walking spills a little, {sprint} (allowed with a bucket in this game, faster) spills
## a lot, a bump or a slap spills some, a bucket on its side empties. Throwing a bucket ({slap}) splashes
## it all where it lands and knocks over the other team (a splash in a pool keeps 60% of it). Grab a
## bucket out of an enemy's hands to steal it, and {slap} the enemy pool to slosh water out.
## Every drop of spilt water lands somewhere: spill over a pool and it goes into that pool.
##
## Tuning knobs: the constants block (FILL_*, POUR_*, *_SPILL, JOLT_*, SPLASH_*, SLOSH_*, POOL_CAP_*).
## BUCKET_LOG=1 prints a trace (throws, splashes, steals, sloshes, bot raids).
## Labs: bucket_deliver (fill at a tap, walk it home, the pool rises by what was poured), bucket_spill
## (tipped / walked / sprinted / slapped / thrown buckets lose the right amounts; a splash knocks an enemy),
## bucket_bots (4 v 4 bots play a whole match and it ends with a winner), bucket_rules (slosh amount and
## cooldown, steal lock, a fast release over your own pool pours).
## Mode-side helpers: the sprint boost for carriers is a force from the mode (player.gd doesn't sprint
## while carrying); buckets are found by name ("BUCKET") on clients and get a water disc drawn inside.

const META := {
	"id": "bucket_brigade",
	"name": "BUCKET BRIGADE",
	"type": "Teams",
	"music": "sporty",   # scripts/music.gd
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Fill your team's kiddie pool with water from the spigot in the middle.",
		"how": [
			"{grab} a bucket, hold it under a tap, carry it home: any bucket over any pool pours into it.",
			"{sprint} is faster but spills. {slap} throws it: a splash that knocks people over.",
			"Grab buckets out of enemy hands, slap carriers, {slap} their pool to slosh a little out.",
			"Fill your pool to the brim, or have the fuller pool after 60 s, to take the round. Best of 3.",
		],
		"tip": "Spilt water lands somewhere. Trip a carrier over your own pool and say thank you.",
		"score": "A brim-full pool, or the fuller one at 60 s, takes the round. {rounds}. Sprinting spills.",
		"controls": [["{move}", "Move"], ["{grab}", "Pick up / steal a bucket"], ["{sprint}", "Run (spills water)"], ["{slap}", "Throw: a splash / slosh a pool"], ["{jump}", "Jump"]],
		"team": "Teams",
	},
	"settings": [
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,13,13.5,0,0,0.5",
	"labs": ["bucket_deliver", "bucket_spill", "bucket_bots", "bucket_rules", "bucket_brigade_settings"],
}

# ------------------------------------------------------------------ tuning
const ROUND_T := 60.0
const BUCKET_L := 10.0        # litres in a full bucket
const FILL_RATE := 5.0        # L/s under a tap
const POUR_RATE := 16.0       # L/s out of a bucket over a pool
const WALK_SPILL := 0.45      # L/s per m/s of carrying speed above WALK_FREE
const WALK_FREE := 2.6
const SPRINT_V := 5.6         # m/s carrying speed while sprinting (walking with a bucket is 3.85)
const SPRINT_SPILL := 0.8     # extra L/s while sprinting with a bucket (review 3.29 S3: was 2.0)
const JOLT_DV := 3.0          # a bucket's speed changing more than this in one tick spills...
const JOLT_K := 0.6           # ...this many L per m/s over it
const TIP_UP := 0.5           # a bucket tipped further than this (up.y) pours out...
const TIP_RATE := 14.0        # ...at this many L/s
const HIT_SPILL := 0.35       # share lost when the carrier gets slapped
const STEAL_SPILL := 0.2      # share lost when it's yanked out of someone's hands
const THROWN_V := 4.5         # released at this speed: it was thrown
const SPLASH_R := 1.9         # a thrown bucket's splash knocks enemies within this
const SPLASH_MIN := 2.0       # litres needed for a splash to knock anyone
const SPLASH_KEEP := 0.6      # share of a splash that lands in the pool it's over
const SLOSH_L := 1.0          # litres out of the enemy pool per {slap} (review 3.29 S2: was 3; carrying nets ~1.2 L/s)
const SLOSH_CD := 2.0         # (was 1.0)
const STEAL_LOCK := 1.0       # s a stolen bucket can't be stolen straight back (review 3.29 S4)
const MAX_PLAYERS := 16
const POOL_CAP_BASE := 30.0   # pool holds BASE + PER * (biggest team) litres; brim full wins the round
const POOL_CAP_PER := 30.0
const IDLE_RESET := 12.0      # an empty bucket lying far from everything goes back to the spigot

# ------------------------------------------------------------------ the yard
const HX := 13.0
const HZ := 8.0
const POOL_X := 9.0
const POOL_R := 1.7
const RIM_H := 0.55
const POST_H := 1.7
const GAUGE_H := 2.2
const NOZ_Y := 1.55           # tap height
const NOZ_R := 0.62           # taps stick out this far from the post
const NOZ_FILL_R := 0.5       # a bucket this close (flat) under a tap fills
const B_R := 0.24             # bucket radius / height
const B_H := 0.36
const B_NAME := "BUCKET"
const HANDLE := Vector3(0, 0.08, 0)   # where hands hold a bucket (local)
const BOT_NAMES := ["Chet", "Deb", "Lou", "Kit", "Moe", "Ida", "Sal", "Viv", "Ray", "Fay", "Hal"]
const Audio = preload("res://scripts/audio.gd")

var pool := [0.0, 0.0]        # litres in each pool
var cap := 120.0
var buckets: Array = []
var lvl := {}                 # bucket eid -> litres
var holder := {}              # bucket eid -> peer holding it (last tick)
var thrower := {}             # bucket eid -> peer who threw it (while it flies)
var fly_t := {}               # bucket eid -> seconds in the air
var _pv := {}                 # bucket eid -> last velocity
var _rel_t := {}              # bucket eid -> seconds since someone let go of it on purpose
var _rel_by := {}
var _idle := {}
var _fx_acc := {}             # bucket eid -> litres spilt since the last splash puff
var _fx_t := {}
var _wob := [0.0, 0.0]        # pool wobble (client visual)
var _slosh_cd := {}
var _steal_t := {}            # bucket eid -> _bt when it was last stolen
var my_bots: Array = []
var _bstate := {}
var _bt := 0.0
var _sync_t := 0.0
var _prev_b := {}
# Stats.
var poured := {}
var spilled := {}
var stolen := {}
var sloshed := {}
var splashed := {}
var total := [0.0, 0.0]
# Labs.
var _lab := {}
var _lab_done := false
# Client.
var _cl := {}
var _pool_water: Array = [null, null]
var _gauge: Array = [null, null]
var _discs := {}


func _init() -> void:
	super._init()
	round_time = ROUND_T
	cam_dist = 9.5
	cam_pitch = -34.0
	spawn_center = Vector3(0, 1.0, 0)


static func side(t: int) -> float:
	return -1.0 if t == 0 else 1.0


static func pool_c(t: int) -> Vector3:
	return Vector3(side(t) * POOL_X, 0, 0)


## The spot under tap k (flat, on the ground).
static func noz(k: int) -> Vector3:
	var a := deg_to_rad(45.0 + 90.0 * k)
	return Vector3(cos(a), 0, sin(a)) * NOZ_R


func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return Net.players[pid].name
	var p = game.players_by_peer.get(pid) if game != null else null
	return str(p.pname) if p != null and is_instance_valid(p) else "someone"


static func _flat(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	wall_in(Vector3(-40, -3, -40), Vector3(40, 0, 40))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(80, 1, 80), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(HX + 1.0, HZ + 1.0), 33)
	for x in [-HX, HX]:
		Build.fence_wall(self, Vector3(0.2, 1.2, HZ * 2.0), Vector3(x, 0.6, 0))
	for z in [-HZ, HZ]:
		Build.fence_wall(self, Vector3(HX * 2.0, 1.2, 0.2), Vector3(0, 0.6, z))
	# Team halves: a faint tint on the lawn, and a line down the middle.
	for t in 2:
		var tc: Color = TEAM_COLORS[t]
		Build.box(self, Vector3(HX - 0.2, 0.01, HZ * 2.0 - 0.3), Vector3(side(t) * (HX * 0.5 + 0.1), 0.005, 0), GRASS.lerp(tc, 0.12), Vector3.ZERO, false)
		_pool(t, tc)
	# The spigot: a concrete pad, a pipe with a cap, four taps with their water running.
	Build.cyl(self, 1.9, 0.04, Vector3(0, 0.02, 0), Color(0.72, 0.72, 0.7), Vector3.ZERO, false)
	Build.box(self, Vector3(0.22, POST_H, 0.22), Vector3(0, POST_H * 0.5, 0), Color(0.55, 0.42, 0.3))
	Build.cyl(self, 0.16, 0.08, Vector3(0, POST_H + 0.04, 0), Color(0.6, 0.62, 0.66), Vector3.ZERO, false)
	for k in 4:
		var s := noz(k)
		var dir := s.normalized()
		var yaw := rad_to_deg(atan2(dir.x, dir.z))
		# Pipe out to the tap, a red handle on top, the spout pointing down.
		Build.cyl(self, 0.045, NOZ_R, Vector3(s.x * 0.5, NOZ_Y + 0.08, s.z * 0.5), Color(0.62, 0.64, 0.68), Vector3(90, yaw, 0), false)
		Build.cyl(self, 0.05, 0.14, Vector3(s.x, NOZ_Y + 0.03, s.z), Color(0.62, 0.64, 0.68), Vector3.ZERO, false)
		Build.cyl(self, 0.08, 0.03, Vector3(s.x * 0.8, NOZ_Y + 0.2, s.z * 0.8), Color(0.85, 0.15, 0.12), Vector3.ZERO, false)
		Build.cyl(self, 0.03, NOZ_Y - 0.04, Vector3(s.x, (NOZ_Y - 0.04) * 0.5, s.z), WATER, Vector3.ZERO, false)   # the stream
		Build.cyl(self, NOZ_FILL_R, 0.01, Vector3(s.x, 0.045, s.z), Color(0.35, 0.6, 0.9, 0.55), Vector3.ZERO, false)   # wet patch
	Build.board(self, "SPIGOT", Vector3(0, 0, -2.4), 0.0, 40)
	Build.model(self, "suburban/tree-large", Vector3(-4.0, 0, HZ + 3.5), Vector3(0, 6.0, 0))
	Build.model(self, "suburban/tree-small", Vector3(5.0, 0, -HZ - 3.0), Vector3(0, 4.0, 0))


## A kiddie pool: inflatable rim (colliding segments you can hop over), floor, and the water (its height is
## the team's score; clients scale it).
func _pool(t: int, tc: Color) -> void:
	var c := pool_c(t)
	var plastic: Color = tc.lerp(Color.WHITE, 0.35)
	Build.cyl(self, POOL_R, 0.04, c + Vector3(0, 0.02, 0), tc.lerp(Color.WHITE, 0.6), Vector3.ZERO, false)
	var n := 16
	var seg := TAU * POOL_R / n + 0.05
	for i in n:
		var a := TAU * i / n
		var pos := c + Vector3(cos(a), 0, sin(a)) * POOL_R + Vector3(0, RIM_H * 0.5, 0)
		Build.box(self, Vector3(seg, RIM_H, 0.2), pos, plastic if i % 2 == 0 else plastic.lerp(Color.WHITE, 0.45), Vector3(0, 90.0 - rad_to_deg(a), 0))
	_pool_water[t] = Build.cyl(self, POOL_R - 0.08, 0.99, c + Vector3(0, 0.05, 0), WATER, Vector3.ZERO, false)
	_pool_water[t].scale = Vector3(1, 0.02, 1)
	# A big measuring stick behind the pool (fills with the team colour as the pool fills).
	var gp := c + Vector3(0, 0, -(POOL_R + 0.55))
	Build.box(self, Vector3(0.62, GAUGE_H + 0.16, 0.12), gp + Vector3(0, (GAUGE_H + 0.16) * 0.5, -0.05), Color(0.96, 0.96, 0.94))
	for q in 5:
		Build.box(self, Vector3(0.64 if q % 2 == 0 else 0.4, 0.04, 0.14), gp + Vector3(0, 0.08 + GAUGE_H * q / 4.0, -0.05), Color(0.2, 0.2, 0.22), Vector3.ZERO, false)
	_gauge[t] = Build.box(self, Vector3(0.46, 1.0, 0.13), gp + Vector3(0, 0.6, 0), tc, Vector3.ZERO, false)
	_gauge[t].scale = Vector3(1, 0.01, 1)
	var s := side(t)
	Build.banner(self, "%s POOL" % TEAM_NAMES[t], c + Vector3(s * 2.9, 0, 0), tc, 90.0 if t == 0 else -90.0)


# ------------------------------------------------------------------ the match (server)

func server_start() -> void:
	if Net.short_rounds:
		round_time = minf(round_time, 12.0)
	if Net.lab in ["bucket_deliver", "bucket_spill", "bucket_rules"]:
		round_time = 999.0
	if Net.lab == "smoke":
		_spawn_bots()
	_balance()
	_next_round()


## Filler bots (like Driveway Hockey): at least 2 v 2 and even teams. A human who joins takes a bot's place.
func _balance() -> void:
	if not preload("res://scripts/bots.gd").on():
		return   # BOTS OFF (the yard's BOTS box, scripts/bots.gd): no filler
	if Net.lab in ["bucket_deliver", "bucket_spill", "bucket_rules"]:
		return
	var per_team := 4 if Net.lab == "bucket_bots" else 2
	for _k in 12:
		var a := [team_ids(0).size(), team_ids(1).size()]
		var big := 0 if a[0] > a[1] else 1
		var small := 1 - big
		if a[0] == a[1] and a[0] >= per_team:
			return
		if a[big] > a[small] and a[big] > per_team:
			var bot := _filler_on(big)
			if bot != 0:
				_remove_bot(bot)
				continue
		if a[0] + a[1] >= MAX_PLAYERS:
			return
		_add_bot(small if a[small] < a[big] else 0)


func _filler_on(t: int) -> int:
	for pid in my_bots:
		if teams.get(pid, -1) == t and game.players_by_peer.has(pid):
			return pid
	return 0


func _add_bot(t: int) -> int:
	var pid := 940
	while game.players_by_peer.has(pid) or my_bots.has(pid):
		pid += 1
	var k := pid - 940
	teams[pid] = t
	var d := spawn_data(pid)
	d.merge({"peer": pid, "name": "Bot " + BOT_NAMES[k % BOT_NAMES.size()], "color": Color.from_hsv(fmod(k * 0.17 + 0.1, 1.0), 0.55, 0.9)})
	var p = game.spawn("player", round_spawn(pid, 0) + Vector3.UP, d)
	my_bots.append(pid)
	game.inputs[pid] = {"b": 1}   # bots are "ready" on the how-to-play card
	_log("bot %s joins %s" % [p.pname, TEAM_NAMES[t]])
	return pid


func _remove_bot(pid: int) -> void:
	var b = game.players_by_peer.get(pid)
	my_bots.erase(pid)
	teams.erase(pid)
	game.inputs.erase(pid)
	_bstate.erase(pid)
	if b != null and is_instance_valid(b):
		_log("bot %s leaves" % b.pname)
		game.despawn(b.eid)


func spawn_data(pid: int) -> Dictionary:
	if not teams.has(pid) and not my_bots.has(pid) and Net.is_peer(pid):
		for b in my_bots:
			if game.players_by_peer.has(b):
				teams[pid] = teams[b]
				break
	return team_spawn_data(pid)


func on_player_spawned(p) -> void:
	if my_bots.has(p.peer_id) or round_n == 0:
		return
	_balance()
	if in_round(p.peer_id):
		respawn(p, round_spawn(p.peer_id, 0) + Vector3.UP * 0.5)


## A human who joins mid-round sits it out (round machine) behind the back fence, away from the buckets.
func bench_spot(_p):
	return Vector3(0.0, 1.0, -HZ - 1.5)


## Team identity (scripts/ui/team_banner.gd): the camera starts turned toward your own pool (the one you fill).
func home_dir(team: int, from: Vector3) -> Vector3:
	return pool_c(team) - from


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


## Lined up between your pool and the spigot: rows of 4 (8 a side fit in two rows, clear of the pool).
func round_spawn(pid: int, _i: int) -> Vector3:
	var t := team_of(pid)
	var mates := team_ids(t)
	mates.sort()
	var k := maxi(mates.find(pid), 0)
	var row := k / 4
	var col := k % 4
	return Vector3(side(t) * (4.6 + (row % 2) * 1.6), 1.0, (col - 1.5) * 2.0 + (1.0 if row >= 2 else 0.0))


func setup_round(_n: int) -> void:
	pool = [0.0, 0.0]
	_wob = [0.0, 0.0]
	_pool_q = [0, 0]
	var biggest := maxi(team_ids(0).size(), team_ids(1).size())
	cap = POOL_CAP_BASE + POOL_CAP_PER * maxi(biggest, 1)
	for b in buckets:
		if is_instance_valid(b):
			game.despawn(b.eid)
	buckets.clear()
	for d in [lvl, holder, thrower, fly_t, _pv, _rel_t, _rel_by, _idle, _fx_acc, _fx_t]:
		d.clear()
	var n := clampi(players().size() + 2, 4, 12)
	if Net.lab in ["bucket_deliver", "bucket_spill"]:
		n = 2
	for i in n:
		var b = game.spawn("prop", _bucket_home(i, n), {"name": B_NAME, "parts": [
			{"shape": "cyl", "radius": B_R, "height": B_H, "color": Color(0.7, 0.72, 0.76)}],
			"mass": 1.5, "fragility": 0.0, "friction": 0.8, "adamp": 1.0, "model": "survival/bucket"})
		b.inertia = Vector3.ONE * b.mass * 0.35
		buckets.append(b)
		lvl[b.eid] = 0.0
	if _n == 1 and _shot_run():
		# The vote picture: show pools part full and some sloshing buckets.
		pool = [cap * 0.62, cap * 0.38]
		for i in buckets.size():
			lvl[buckets[i].eid] = [10.0, 6.0, 0.0, 8.0][i % 4]


## Buckets start in a ring round the spigot (offset so none sits right under a tap).
func _shot_run() -> bool:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--screenshot"):
			return true
	return false


static func _bucket_home(i: int, n: int) -> Vector3:
	var a := TAU * (i + 0.5) / n
	return Vector3(cos(a) * 2.5, B_H * 0.5 + 0.05, sin(a) * 2.5)


func server_tick(dt: float) -> void:
	_bt += dt
	if fmod(_bt, 0.5) < dt:
		_balance()
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab == "bucket_bots":
		game.inputs[1] = bot_input(1, _bt)
	if phase == "play" and Net.lab in ["bucket_deliver", "bucket_spill", "bucket_rules"]:
		_lab_tick(dt)   # sets the host's input for this tick
	super.server_tick(dt)
	_sync_t += dt
	if _sync_t >= 0.1:
		_sync_t = 0.0
		_broadcast_state()
	if phase == "done" and Net.lab == "bucket_bots" and not _lab_done:
		_lab_done = true
		var w := match_winners()
		lab_m = {"rounds": round_n, "team_wins": team_wins, "litres": [roundi(total[0]), roundi(total[1])],
			"poured": roundi(_sum(poured)), "spilled": roundi(_sum(spilled)), "steals": roundi(_sum(stolen)),
			"sloshed": roundi(_sum(sloshed)), "splashes": roundi(_sum(splashed)), "players": players().size(),
			"winner": TEAM_NAMES[team_of(w[0])] if not w.is_empty() else "none"}
		if w.is_empty() or total[0] + total[1] < 60.0:
			lab_m["result"] = "FAIL: no winner or too little water delivered"
		else:
			lab_m["result"] = "ok"
		lab_report()


func round_tick(dt: float) -> void:
	_wob[0] = maxf(_wob[0] - dt, 0.0)
	_wob[1] = maxf(_wob[1] - dt, 0.0)
	# Who holds which bucket (and steals: the newest grabber from the other team wins).
	var hands := {}
	_held_last.clear()
	for p in players():
		var g = p.grab_target
		if g != null and is_instance_valid(g) and lvl.has(g.eid):
			if not hands.has(g.eid):
				hands[g.eid] = []
			hands[g.eid].append(p)
			_held_last[p.peer_id] = g
	for p in players():
		_player_tick(p, dt)
	for b in buckets:
		if is_instance_valid(b):
			_bucket_tick(b, hands.get(b.eid, []), dt)
	for t in 2:
		if pool[t] >= cap:
			pool[t] = cap
			game.announce("%s'S POOL IS FULL!" % TEAM_NAMES[t], true)
			end_round(team_ids(t))
			return


func _player_tick(p, dt: float) -> void:
	var pid: int = p.peer_id
	var inp: Dictionary = game.inputs.get(pid, {})
	var b: int = inp.get("b", 0)
	var pressed := b & ~int(_prev_b.get(pid, 0))
	_prev_b[pid] = b
	_slosh_cd[pid] = maxf(float(_slosh_cd.get(pid, 0.0)) - dt, 0.0)
	var g = p.grab_target
	var carrying: bool = g != null and is_instance_valid(g) and lvl.has(g.eid)
	if carrying and p.benched:
		p._release()   # sitting this round out: no water runs
		return
	# Sprinting with a bucket: the player script won't, so the mode pushes (and the bucket sloshes).
	if carrying and (b & 16) and p.knocked <= 0.0:
		var m: Vector2 = inp.get("m", Vector2.ZERO)
		if m.length() > 0.2:
			var mv := Vector3(m.x, 0, m.y).limit_length(1.0)
			p.apply_central_force(mv * (SPRINT_V - 5.5 * 0.7) * 14.0 * p.mass)   # player.gd: SPEED 5.5, x0.7 carrying, ACCEL 14
	# {slap} the enemy pool with empty hands: slosh their water out.
	if not carrying and (pressed & 4) and p.knocked <= 0.0 and _slosh_cd[pid] <= 0.0:
		var et := 1 - team_of(pid)
		var c := pool_c(et)
		var to := Vector3(c.x - p.global_position.x, 0, c.z - p.global_position.z)
		if to.length() < POOL_R + 1.1 and (to.length() < POOL_R or p.aim_flat.dot(to.normalized()) > 0.2):
			_slosh_cd[pid] = SLOSH_CD
			var out := minf(SLOSH_L, pool[et])
			pool[et] -= out
			_wob[et] = 0.8
			sloshed[pid] = sloshed.get(pid, 0.0) + out
			var rim := c - to.normalized() * (POOL_R - 0.2) if to.length() > 0.1 else c
			game.fx("splash", rim + Vector3(0, 0.4, 0), 0.8)
			_log("%s sloshes %.1f L out of %s" % [p.pname, out, TEAM_NAMES[et]])


func _bucket_tick(b, hands: Array, dt: float) -> void:
	var e: int = b.eid
	var pos: Vector3 = b.global_position
	var v: Vector3 = b.linear_velocity
	var dv: float = (v - _pv.get(e, v)).length()
	_pv[e] = v
	var was: int = holder.get(e, 0)
	var now := 0
	if not hands.is_empty():
		now = hands[0].peer_id
		if hands.size() > 1:
			# Two teams on one bucket: whoever grabbed it last (not the old holder's team) yanks it away.
			var old_t := team_of(was) if was != 0 else -1
			var thief = null
			for q in hands:
				if team_of(q.peer_id) != old_t:
					thief = q
			if thief != null and old_t >= 0 and _bt - float(_steal_t.get(e, -99.0)) < STEAL_LOCK:
				# Just stolen: the new holder keeps it a moment (no steal ping-pong).
				for q in hands:
					if team_of(q.peer_id) != old_t:
						q._release()
						q.grab_lock = true
				now = was
				thief = null
			elif thief != null and old_t >= 0:
				_steal_t[e] = _bt
				for q in hands:
					if q != thief and team_of(q.peer_id) == old_t:
						q._release()
						q.grab_lock = true
				now = thief.peer_id
				stolen[now] = stolen.get(now, 0) + 1
				_spill(b, lvl[e] * STEAL_SPILL, was)
				game.fx("poof", pos, 0.5)
				_log("%s steals a bucket from %s" % [pname_of(now), pname_of(was)])
			elif thief != null:
				now = thief.peer_id
	holder[e] = now
	for q in hands:
		q.grab_local = HANDLE   # carried by the handle: hangs level at the hold point, low enough for the taps
	# Thrown? Let go of on purpose (not knocked out of your hands), and moving fast.
	if now == 0 and was != 0:
		_rel_t.erase(e)
		var wp = game.players_by_peer.get(was)
		if wp != null and is_instance_valid(wp) and wp.knocked <= 0.0:
			_rel_t[e] = 0.0
			_rel_by[e] = was
	if now != 0:
		thrower.erase(e)
		fly_t.erase(e)
		_rel_t.erase(e)
	elif _rel_t.has(e):
		_rel_t[e] += dt
		if _rel_t[e] > 0.25:
			_rel_t.erase(e)
		elif not thrower.has(e) and v.length() > THROWN_V and _pool_at(pos) != teams.get(int(_rel_by.get(e, was)), -1):
			# (Let go fast over your own pool: that's a pour, not a throw. Review 3.29 S3.)
			thrower[e] = int(_rel_by.get(e, was))
			fly_t[e] = 0.0
			_rel_t.erase(e)
			_log("%s throws a bucket (%.1f L)" % [pname_of(thrower[e]), lvl[e]])
	# Flying: splash when it hits something or slows down.
	if thrower.has(e):
		fly_t[e] += dt
		if (fly_t[e] > 0.12 and (dv > 3.5 or v.length() < 1.5)) or fly_t[e] > 3.0:
			_splash(b, thrower[e])
			thrower.erase(e)
			fly_t.erase(e)
		return
	var L: float = lvl[e]
	# Mass follows the water (a full bucket throws shorter).
	var want_m := 1.5 + 0.35 * L
	if absf(b.mass - want_m) > 0.4:
		b.mass = want_m
		b.inertia = Vector3.ONE * want_m * 0.35   # what player.gd's carry torque assumes (else a held bucket wobbles)
	var pt := _pool_at(pos)
	var up: Vector3 = b.global_basis.y
	if L > 0.0:
		var who: int = now if now != 0 else int(b.get_meta("last_toucher", 0))
		if pt >= 0:
			_pour(b, minf(L, POUR_RATE * dt), pt, who)
		elif up.y < TIP_UP:
			_spill(b, TIP_RATE * dt, who)
		else:
			var loss := 0.0
			if now != 0:
				var p = game.players_by_peer.get(now)
				if p != null and is_instance_valid(p):
					var hv := Vector2(p.linear_velocity.x, p.linear_velocity.z).length()
					loss += maxf(hv - WALK_FREE, 0.0) * WALK_SPILL * dt
					if int(game.inputs.get(now, {}).get("b", 0)) & 16 and hv > 1.0:
						loss += SPRINT_SPILL * dt
			if dv > JOLT_DV and (now == was):
				loss += (dv - JOLT_DV) * JOLT_K
			if loss > 0.0:
				_spill(b, loss, who)
	# Fill under a tap: the nearest upright bucket under each tap.
	if lvl[e] < BUCKET_L and up.y > 0.75 and pos.y < NOZ_Y - 0.1:
		for k in 4:
			var s := noz(k)
			var d := _flat(pos, s)
			if d < NOZ_FILL_R and _nearest_under(k) == b:
				lvl[e] = minf(BUCKET_L, lvl[e] + FILL_RATE * dt)
				# Sounds: the tap squeaks on as a bucket arrives, then it glugs while it fills.
				var ft: float = float(_fill_snd.get(e, -1.0))
				if ft < 0.0 or _bt - ft > 0.5:
					game.sfx("spigot", s, 0.8)
					_fill_glug[e] = _bt
				elif _bt - float(_fill_glug.get(e, 0.0)) > 0.8:
					_fill_glug[e] = _bt
					game.sfx("glug", s, 0.5, 0.8 + lvl[e] / BUCKET_L * 0.5)
				_fill_snd[e] = _bt
				break
	# Lost or abandoned buckets go back to the spigot.
	var gone: bool = absf(pos.x) > HX + 1.5 or absf(pos.z) > HZ + 1.5 or pos.y < -2.0
	if now == 0 and lvl[e] < 0.5 and _flat(pos, Vector3.ZERO) > 4.0:
		_idle[e] = float(_idle.get(e, 0.0)) + dt
	else:
		_idle[e] = 0.0
	if gone or _idle[e] > IDLE_RESET:
		_home(b)


func _nearest_under(k: int):
	var s := noz(k)
	var best = null
	var bd := NOZ_FILL_R
	for b in buckets:
		if is_instance_valid(b) and b.global_basis.y.y > 0.75 and b.global_position.y < NOZ_Y - 0.1:
			var d := _flat(b.global_position, s)
			if d < bd:
				bd = d
				best = b
	return best


func _home(b) -> void:
	var i := buckets.find(b)
	reset_prop(b, _bucket_home(maxi(i, 0), buckets.size()) + Vector3.UP * 0.3)
	lvl[b.eid] = 0.0
	_idle[b.eid] = 0.0
	thrower.erase(b.eid)
	game.fx("poof", b.global_position, 0.5)


## Which pool (flat) a point is over, or -1.
func _pool_at(pos: Vector3) -> int:
	for t in 2:
		if _flat(pos, pool_c(t)) < POOL_R - 0.12 and pos.y < 2.4:
			return t
	return -1


var _fill_snd := {}       # bucket eid -> last time it filled (spigot / glug sounds)
var _fill_glug := {}
var _pool_q := [0, 0]     # quarters of each pool already chimed


func _pour(b, n: float, t: int, who: int) -> void:
	var e: int = b.eid
	n = minf(n, lvl[e])
	if n <= 0.0:
		return
	lvl[e] -= n
	pool[t] += n
	total[t] += n
	# The pool level: a chime (rising) at every quarter full.
	var q := int(pool[t] / maxf(cap, 1.0) * 4.0)
	if q > int(_pool_q[t]) and q >= 1:
		game.sfx("ding", b.global_position, 0.9, 0.8 + q * 0.12)
	_pool_q[t] = maxi(int(_pool_q[t]), q)
	if who != 0 and teams.get(who, -1) == t:
		poured[who] = poured.get(who, 0.0) + n
	_fx_acc[e] = float(_fx_acc.get(e, 0.0)) + n
	if _fx_acc[e] > 2.5:
		_fx_acc[e] = 0.0
		game.fx("splash", b.global_position + Vector3(0, -0.2, 0), 0.5)


## Water out of a bucket: into the pool it's over, else on the lawn.
func _spill(b, n: float, who: int) -> void:
	var e: int = b.eid
	n = minf(n, lvl[e])
	if n <= 0.0:
		return
	var t := _pool_at(b.global_position)
	if t >= 0:
		_pour(b, n, t, who)
		return
	lvl[e] -= n
	if who != 0:
		spilled[who] = spilled.get(who, 0.0) + n
	_fx_acc[e] = float(_fx_acc.get(e, 0.0)) + n
	var now := _bt
	if _fx_acc[e] > 1.0 and now - float(_fx_t.get(e, -9.0)) > 0.3:
		_fx_acc[e] = 0.0
		_fx_t[e] = now
		game.fx("splash", b.global_position, clampf(n, 0.35, 1.0))


## A thrown bucket lands: all of it goes, enemies nearby fall over.
func _splash(b, by: int) -> void:
	var e: int = b.eid
	var L: float = lvl[e]
	var pos: Vector3 = b.global_position
	if L <= 0.05:
		return
	var t := _pool_at(pos)
	lvl[e] = 0.0
	if t >= 0:
		pool[t] += L * SPLASH_KEEP
		total[t] += L * SPLASH_KEEP
		if teams.get(by, -1) == t:
			poured[by] = poured.get(by, 0.0) + L * SPLASH_KEEP
		_wob[t] = 0.6
	else:
		spilled[by] = spilled.get(by, 0.0) + L
	game.fx("splash", pos + Vector3.UP * 0.2, 1.0 + L * 0.08)
	var hit := 0
	if L >= SPLASH_MIN:
		for p in players():
			if team_of(p.peer_id) == team_of(by):
				continue
			var d: Vector3 = p.global_position - pos
			if Vector2(d.x, d.z).length() < SPLASH_R and absf(d.y) < 2.0:
				var away := Vector3(d.x, 0, d.z).normalized() if Vector2(d.x, d.z).length() > 0.05 else Vector3(1, 0, 0)
				p.apply_central_impulse((away * 4.0 + Vector3.UP * 2.0) * p.mass)
				p.knock(1.2)
				hit += 1
	splashed[by] = splashed.get(by, 0) + 1
	_log("%s's bucket splashes %.1f L (%s), knocks %d" % [pname_of(by), L, TEAM_NAMES[t] + " pool" if t >= 0 else "lawn", hit])
	if Net.lab == "bucket_spill":
		_lab["splash_hits"] = int(_lab.get("splash_hits", 0)) + hit


## Slapping a carrier knocks the bucket loose and spills some.
## Who held which bucket last tick: the slap knocks the victim (which drops the bucket) BEFORE this
## hook runs, so b.grab_target is already empty here.
var _held_last := {}


func on_slap(a, b) -> void:
	if phase != "play" or b == null or not is_instance_valid(b) or not b.has_meta("is_player"):
		return
	var g = b.grab_target
	if g == null or not is_instance_valid(g):
		g = _held_last.get(b.peer_id)
	if g != null and is_instance_valid(g) and lvl.has(g.eid):
		_spill(g, lvl[g.eid] * HIT_SPILL, b.peer_id)
		_log("%s slaps %s's bucket" % [a.pname, b.pname])


func on_prop_fell(prop) -> void:
	if prop != null and is_instance_valid(prop) and lvl.has(prop.eid):
		_home(prop)


func timeout_winners() -> Array:
	if absf(pool[0] - pool[1]) < 0.5:
		return []
	return team_ids(0 if pool[0] > pool[1] else 1)


# ------------------------------------------------------------------ sync + client side

func _broadcast_state() -> void:
	var bl := {}
	for b in buckets:
		if is_instance_valid(b):
			bl[b.eid] = snappedf(float(lvl.get(b.eid, 0.0)), 0.1)
	_fx_all("_c_state", [{"p": [snappedf(pool[0], 0.1), snappedf(pool[1], 0.1)], "cap": cap, "b": bl, "w": _wob.duplicate()}])


func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and multiplayer.get_peers().has(pid):
			callv("rpc_id", [pid, method] + args)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d


func _process(_dt: float) -> void:
	if game == null or Net.dedicated or _cl.is_empty():
		return
	var pl: Array = _cl.get("p", [0.0, 0.0])
	var c: float = maxf(float(_cl.get("cap", 120.0)), 1.0)
	var w: Array = _cl.get("w", [0.0, 0.0])
	var tm := Time.get_ticks_msec() * 0.001
	for t in 2:
		var node = _pool_water[t]
		if node == null or not is_instance_valid(node):
			continue
		var h := clampf(float(pl[t]) / c, 0.0, 1.0) * (RIM_H - 0.08) + 0.02
		node.scale = Vector3(1, h / 0.99, 1)
		node.position.y = 0.04 + h * 0.5
		var gg = _gauge[t]
		if gg != null and is_instance_valid(gg):
			var gh := maxf(clampf(float(pl[t]) / c, 0.0, 1.0) * GAUGE_H, 0.01)
			gg.scale = Vector3(1, gh, 1)
			gg.position.y = 0.08 + gh * 0.5
		var wb := float(w[t])
		node.rotation_degrees = Vector3(sin(tm * 17.0) * wb * 7.0, 0, cos(tm * 13.0) * wb * 7.0)
	# A water disc inside every bucket, at its level.
	var bl: Dictionary = _cl.get("b", {})
	for e in _discs.keys():
		if not bl.has(e) or not is_instance_valid(_discs[e]):
			if is_instance_valid(_discs[e]):
				_discs[e].queue_free()
			_discs.erase(e)
	for e in bl:
		var ent = game.entities.get(e)
		if ent == null or not is_instance_valid(ent):
			continue
		var mi = _discs.get(e)
		if mi == null:
			mi = MeshInstance3D.new()
			var cm := CylinderMesh.new()
			cm.top_radius = B_R * 0.84
			cm.bottom_radius = B_R * 0.78
			cm.height = 0.02
			mi.mesh = cm
			mi.material_override = Build.water_mat(WATER)
			ent.add_child(mi)
			_discs[e] = mi
		var f := clampf(float(bl[e]) / BUCKET_L, 0.0, 1.0)
		mi.visible = f > 0.02
		mi.position = Vector3(0, -B_H * 0.5 + 0.05 + f * (B_H - 0.1), 0)


func _bucket_level(e: int) -> float:
	return float(_cl.get("b", {}).get(e, 0.0))


func hud() -> Dictionary:
	var h := super.hud()
	h["bars"] = [
		{"text": "RED %d L" % roundi(pool[0]), "v": clampf(pool[0] / cap, 0.0, 1.0), "c": TEAM_COLORS[0]},
		{"text": "BLUE %d L" % roundi(pool[1]), "v": clampf(pool[1] / cap, 0.0, 1.0), "c": TEAM_COLORS[1]},
	]
	return h


func round_lines() -> Array:
	return []   # the two pool bars say it (owner: only what you need now)


func prompt_for(p) -> String:
	var t := int(p.team)
	if t < 0 or t > 1:
		return ""
	var held = game.entities.get(p.net_flags >> 8) if (p.net_flags & 1) else null
	if held != null and is_instance_valid(held) and str(held.get("pname")) == B_NAME:
		var L := _bucket_level(held.eid)
		var amt := "bucket %d/%d L" % [roundi(L), roundi(BUCKET_L)]
		if _flat(p.global_position, pool_c(t)) < POOL_R + 1.6:
			return "pour    %s" % amt
		if _flat(p.global_position, pool_c(1 - t)) < POOL_R + 1.6:
			return "WRONG POOL    %s" % amt
		if L < BUCKET_L - 0.5 and _flat(p.global_position, Vector3.ZERO) < 2.2:
			return "fill at a tap    %s" % amt
		if L < 1.0:
			return "EMPTY"
		return "{sprint} run (spills)    {slap} SPLASH    %s" % amt
	if _flat(p.global_position, pool_c(1 - t)) < POOL_R + 1.1:
		return "{slap} slosh"
	return ""


func extra_results() -> Array:
	var lines: Array = ["Water poured this match: RED %d L, BLUE %d L" % [roundi(total[0]), roundi(total[1])]]
	award(lines, _rounded(poured), "Bucket Brigadier: %s (%d L poured)")
	award(lines, _rounded(stolen), "Pickpocket: %s (%d buckets stolen)")
	award(lines, _rounded(sloshed), "Pool Shark: %s (%d L sloshed out)")
	award(lines, _rounded(spilled), "Leaky Bucket: %s (%d L on the lawn)", "shame")
	return lines


func _rounded(d: Dictionary) -> Dictionary:
	var out := {}
	for k in d:
		if roundi(float(d[k])) > 0:
			out[k] = roundi(float(d[k]))
	return out


static var _log_on := OS.has_environment("BUCKET_LOG")


func _log(msg: String) -> void:
	if _log_on:
		print("[bucket %.1f] %s" % [_bt, msg])


func _sum(d: Dictionary) -> float:
	var n := 0.0
	for k in d:
		n += float(d[k])
	return n


# ------------------------------------------------------------------ bots

## Fetch a bucket, fill it at the nearest tap, walk it home and pour. Now and then one goes raiding:
## slaps carriers, steals buckets and sloshes the enemy pool. Rarely, a full bucket gets thrown at someone.
func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or phase != "play":
		return {"b": 1}
	var tm := team_of(pid)
	var pos: Vector3 = p.global_position
	var own := pool_c(tm)
	var foe := pool_c(1 - tm)
	if not _bstate.has(pid):
		_bstate[pid] = {"raid_at": t + randf_range(8.0, 22.0), "raid_end": 0.0}
	var st: Dictionary = _bstate[pid]
	if t > st.raid_at:
		st.raid_end = t + randf_range(5.0, 8.0)
		st.raid_at = t + randf_range(16.0, 30.0)
		_log("bot %s goes raiding" % p.pname)
	var g = p.grab_target
	var held = g if g != null and is_instance_valid(g) and lvl.has(g.eid) else null
	var b := 0
	var tgt := pos
	var aim := Vector3(-side(tm), 0, 0)
	if held != null:
		b |= 2
		var L: float = lvl[held.eid]
		var at_pool := _flat(held.global_position, own) < POOL_R - 0.12
		if L >= BUCKET_L - 0.4 or (L >= 3.0 and _flat(pos, Vector3.ZERO) > 3.5):
			st["go"] = true
		elif L < 0.3:
			st["go"] = false
		if at_pool and L > 0.3:
			tgt = pos
			aim = Vector3(own.x - pos.x, 0, own.z - pos.z).normalized()
		elif st.get("go", false):
			var d := Vector3(-own.x, 0, -own.z).normalized()
			tgt = own + d * (POOL_R + 0.45)
			aim = (own - pos) * Vector3(1, 0, 1)
			aim = aim.normalized() if aim.length() > 0.1 else -d
			# Now and then, throw it at an enemy carrier in range instead.
			for q in team_players(1 - tm):
				var qg = q.grab_target
				if qg != null and is_instance_valid(qg) and lvl.has(qg.eid):
					var to: Vector3 = q.global_position - pos
					if to.length() > 3.5 and to.length() < 6.5 and randf() < 0.004:
						aim = Vector3(to.x, 0, to.z).normalized()
						b |= 4
						break
		else:
			var k := _best_tap(pos)
			var s := noz(k)
			var d := s.normalized()
			tgt = s + d * 0.9
			aim = -d
	elif t < st.raid_end:
		# Raid: slap a carrier nearby, else slosh the enemy pool.
		var victim = null
		var vd := 3.5
		for q in team_players(1 - tm):
			var qg = q.grab_target
			if qg != null and is_instance_valid(qg) and lvl.has(qg.eid) and q.global_position.distance_to(pos) < vd:
				victim = q
				vd = q.global_position.distance_to(pos)
		if victim != null:
			tgt = victim.global_position
			aim = (tgt - pos) * Vector3(1, 0, 1)
			aim = aim.normalized() if aim.length() > 0.1 else aim
			if vd < 1.3 and fmod(t + pid * 0.31, 0.5) < 0.04:
				b |= 4
		else:
			var d := (pos - foe) * Vector3(1, 0, 1)
			d = d.normalized() if d.length() > 0.1 else Vector3(-side(1 - tm), 0, 0)
			tgt = foe + d * (POOL_R + 0.55)
			aim = -d
			if _flat(pos, tgt) < 0.7 and fmod(t + pid * 0.23, 1.1) < 0.04:
				b |= 4
		if _flat(pos, tgt) > 4.0:
			b |= 16
	else:
		# Fetch the nearest bucket nobody on my team holds (an enemy's counts: steal it).
		var best = null
		var bd := 1e9
		for bk in buckets:
			if not is_instance_valid(bk):
				continue
			var hp: int = holder.get(bk.eid, 0)
			if hp != 0 and team_of(hp) == tm:
				continue
			if _pool_at(bk.global_position) == tm and lvl[bk.eid] > 0.3:
				continue   # it's pouring into our pool: leave it
			var d := _flat(bk.global_position, pos) + (2.5 if hp != 0 else 0.0)
			if d < bd:
				bd = d
				best = bk
		if best != null:
			tgt = best.global_position
			var to := (tgt - pos) * Vector3(1, 0, 1)
			aim = to.normalized() if to.length() > 0.1 else aim
			if to.length() < 1.0:
				b |= 2
			elif to.length() > 4.0:
				b |= 16
	var mv := Vector3(tgt.x - pos.x, 0, tgt.z - pos.z)
	var m := Vector2(mv.x, mv.z).limit_length(1.0) if mv.length() > 0.2 else Vector2.ZERO
	if held != null and mv.length() < 1.2:
		m *= 0.5
	return {"m": m, "a": aim, "b": b}


## The tap with the fewest buckets near it, nearest first.
func _best_tap(pos: Vector3) -> int:
	var best := 0
	var bs := 1e9
	for k in 4:
		var s := noz(k)
		var busy := 0
		for q in players():
			if _flat(q.global_position, s) < 1.1 and q.global_position.distance_to(pos) > 0.3:
				busy += 1
		var sc := _flat(pos, s) + busy * 3.0
		if sc < bs:
			bs = sc
			best = k
	return best


# ------------------------------------------------------------------ labs

func _lab_tick(dt: float) -> void:
	if _lab_done:
		return
	var host = game.players_by_peer.get(1)
	if host == null or buckets.is_empty():
		return
	if _lab.is_empty():
		_lab = {"step": 0, "t": 0.0}
		lab_m = {}
	_lab.t += dt
	if Net.lab == "bucket_deliver":
		_lab_deliver(host)
	elif Net.lab == "bucket_rules":
		_lab_rules(host)
	else:
		_lab_spill(host)


func _hold(host, b, aim: Vector3, m := Vector2.ZERO, extra := 0) -> void:
	game.inputs[1] = {"m": m, "a": aim, "b": 2 | extra}
	if host.grab_target != b:
		if host.grab_target != null:
			host._release()
		host._grab(b)


## bucket_deliver: the host holds a bucket under a tap until it's full, walks it to the team's pool and
## holds it over the water. The bucket must fill, arrive mostly full, and the pool must rise by what poured.
func _lab_deliver(host) -> void:
	var tm := team_of(1)
	var b = buckets[0]
	var own := pool_c(tm)
	var k := 1 if tm == 0 else 0   # a tap on our side (noz 1 is at x<0)
	var s := noz(k)
	var d := s.normalized()
	match int(_lab.step):
		0:
			if _lab.t < 0.05:
				respawn(host, s + d * 0.9 + Vector3.UP * 1.0)
				reset_prop(b, s + Vector3(0, 1.2, 0))
			_hold(host, b, -d)
			if lvl[b.eid] >= BUCKET_L - 0.01 or _lab.t > 5.0:
				lab_m["filled_L"] = snappedf(lvl[b.eid], 0.1)
				lab_m["fill_s"] = snappedf(_lab.t, 0.1)
				_lab.step = 1
				_lab.t = 0.0
		1:
			var to := Vector3(-own.x, 0, -own.z).normalized()
			var dest := own + to * (POOL_R + 0.45)
			var mv := Vector3(dest.x - host.global_position.x, 0, dest.z - host.global_position.z)
			var aim: Vector3 = (own - host.global_position) * Vector3(1, 0, 1)
			if not _lab.has("arrived") and _pool_at(b.global_position) == tm:
				_lab["arrived"] = lvl[b.eid]
				_lab["pool0"] = pool[tm]
			_hold(host, b, aim.normalized(), Vector2(mv.x, mv.z).limit_length(1.0) if mv.length() > 0.25 else Vector2.ZERO)
			if (_lab.has("arrived") and lvl[b.eid] < 0.05) or _lab.t > 8.0:
				var arrived: float = _lab.get("arrived", -1.0)
				lab_m["arrived_L"] = snappedf(arrived, 0.1)
				lab_m["walk_spilt_L"] = snappedf(lab_m.filled_L - arrived, 0.1)
				lab_m["pool_L"] = snappedf(pool[tm], 0.1)
				lab_m["poured_credit"] = snappedf(float(poured.get(1, 0.0)), 0.1)
				lab_m["seconds"] = snappedf(_lab.t, 0.1)
				if lab_m.filled_L < BUCKET_L - 0.1:
					lab_m["result"] = "FAIL: the bucket didn't fill under the tap"
				elif arrived < 6.0:
					lab_m["result"] = "FAIL: arrived with only %.1f L" % arrived
				elif pool[tm] < arrived * 0.95 + float(_lab.get("pool0", 0.0)) - 0.01 or pool[1 - tm] > 0.0:
					lab_m["result"] = "FAIL: the pool didn't rise by what was poured"
				else:
					lab_m["result"] = "ok"
				_lab_done = true
				lab_report()


## bucket_spill: (0) a full bucket on its side empties; (1) walking 6 m with a full bucket spills a little;
## (2) sprinting the same 6 m spills more and is faster; (3) slapping a carrier spills some; (4) a thrown full
## bucket splashes all of it and knocks over an enemy standing where it lands.
func _lab_spill(host) -> void:
	var tm := team_of(1)
	var b = buckets[0]
	var step := int(_lab.step)
	var start := Vector3(-4.0, 1.0, 5.0)
	if not _lab.has("foe"):
		_lab["foe"] = _add_bot(1 - tm)
	var foe = game.players_by_peer.get(int(_lab.foe))
	game.inputs[int(_lab.foe)] = {"m": Vector2.ZERO, "a": Vector3(-1, 0, 0), "b": 0}
	match step:
		0:
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 0}
			if _lab.t < 0.05:
				respawn(host, Vector3(-6, 1, -5))
				if foe != null:
					respawn(foe, Vector3(6, 1, -5))
				b.global_transform = Transform3D(Basis(Vector3(1, 0, 0), PI * 0.5), Vector3(0, B_R + 0.05, 5.0))
				b.linear_velocity = Vector3.ZERO
				b.angular_velocity = Vector3.ZERO
				lvl[b.eid] = BUCKET_L
			if _lab.t > 1.5:
				lab_m["tipped_left_L"] = snappedf(lvl[b.eid], 0.1)
				if lvl[b.eid] > 2.0:
					lab_m["result"] = "FAIL: a bucket on its side kept its water"
				_lab.step = 1
				_lab.t = 0.0
		1, 2:
			var sprint := step == 2
			if _lab.t < 0.05:
				respawn(host, start)
				reset_prop(b, start + Vector3(0.9, 0.3, 0))
				_lab.erase("go")
			_hold(host, b, Vector3(1, 0, 0), Vector2.ZERO if _lab.t < 0.5 else Vector2(1, 0), 16 if sprint and _lab.t >= 0.5 else 0)
			if _lab.t < 0.5:
				lvl[b.eid] = BUCKET_L
			elif not _lab.has("go"):
				_lab["go"] = _lab.t
			if _lab.has("go") and host.global_position.x - start.x >= 6.0:
				var key := "sprint" if sprint else "walk"
				lab_m[key + "_spilt_L"] = snappedf(BUCKET_L - lvl[b.eid], 0.1)
				lab_m[key + "_s"] = snappedf(_lab.t - float(_lab.go), 0.01)
				if not sprint and BUCKET_L - lvl[b.eid] > 3.0:
					lab_m["result"] = "FAIL: walking spilled too much"
				if sprint and (lab_m.sprint_spilt_L <= lab_m.walk_spilt_L + 0.3 or lab_m.sprint_spilt_L > lab_m.walk_spilt_L + 3.0 or lab_m.sprint_s >= lab_m.walk_s):
					lab_m["result"] = "FAIL: sprinting should be faster and spill more"
				_lab.step = step + 1
				_lab.t = 0.0
			elif _lab.t > 6.0:
				lab_m["result"] = "FAIL: carry step %d never got 6 m" % step
				_lab.step = step + 1
				_lab.t = 0.0
		3:
			# The enemy carries a full bucket; the host slaps them.
			if _lab.t < 0.05:
				host._release()
				respawn(host, Vector3(0, 1, 5))
				if foe != null:
					respawn(foe, Vector3(0.9, 1, 5))
					reset_prop(b, Vector3(1.8, 1.3, 5))
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 4 if absf(_lab.t - 0.7) < 0.01 else 0}
			if foe != null:
				game.inputs[foe.peer_id] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 2}
				if _lab.t < 0.6:
					if foe.grab_target != b:
						foe._grab(b)
					lvl[b.eid] = BUCKET_L
			if _lab.t > 1.6:
				lab_m["slapped_left_L"] = snappedf(lvl[b.eid], 0.1)
				if lvl[b.eid] > BUCKET_L * (1.0 - HIT_SPILL) + 0.3:
					lab_m["result"] = "FAIL: slapping a carrier didn't spill"
				_lab.step = 4
				_lab.t = 0.0
		4:
			# The host throws a full bucket at the enemy standing 6 m away.
			if _lab.t < 0.05:
				if foe != null:
					foe._release()
					respawn(foe, Vector3(2.4, 1, -3))
				respawn(host, Vector3(-4.0, 1, -3))
				reset_prop(b, Vector3(-3.1, 1.3, -3))
				_lab["splash_hits"] = 0
				_lab.erase("thrown")
			if _lab.t < 0.8:
				_hold(host, b, Vector3(1, 0, 0))
				lvl[b.eid] = BUCKET_L
			elif not _lab.has("thrown"):
				_lab["thrown"] = true
				game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 2 | 4}
			else:
				game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 0}
			if foe != null and foe.knocked > 0.0 and not _lab.has("foe_knocked"):
				_lab["foe_knocked"] = true
			if _lab.t > 3.2:
				lab_m["thrown_left_L"] = snappedf(lvl[b.eid], 0.1)
				lab_m["splash_knocked"] = int(_lab.get("splash_hits", 0))
				lab_m["splashes"] = int(splashed.get(1, 0))
				if lvl[b.eid] > 0.05 or int(splashed.get(1, 0)) < 1:
					lab_m["result"] = "FAIL: a thrown bucket didn't splash"
				elif int(_lab.get("splash_hits", 0)) < 1:
					lab_m["result"] = "FAIL: the splash didn't knock the enemy over"
				if not lab_m.has("result"):
					lab_m["result"] = "ok"
				_lab_done = true
				lab_report()


## bucket_rules (review 3.29): (0) a {slap} at the enemy pool sloshes SLOSH_L out, and not again inside
## SLOSH_CD; (1) a stolen bucket can't be grabbed straight back (STEAL_LOCK); (2) a bucket let go fast over
## your own pool pours into it (no throw, no splash); (3) the card's round time is ROUND_T.
func _lab_rules(host) -> void:
	var tm := team_of(1)
	var et := 1 - tm
	var b = buckets[0]
	if not _lab.has("foe"):
		_lab["foe"] = _add_bot(et)
	var foe = game.players_by_peer.get(int(_lab.foe))
	game.inputs[int(_lab.foe)] = {"m": Vector2.ZERO, "a": Vector3(-1, 0, 0), "b": 0}
	game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 0}
	var step := int(_lab.step)
	match step:
		0:
			var c := pool_c(et)
			var at := c - Vector3(side(et), 0, 0) * (POOL_R + 0.5)
			var aim := Vector3(side(et), 0, 0)
			if _lab.t < 0.05:
				respawn(host, at + Vector3.UP)
				if foe != null:
					respawn(foe, Vector3(0, 1, 6))
				pool[et] = 20.0
			var press := _once("p1", 0.5) or _once("p2", 1.0) or _once("p3", 0.6 + SLOSH_CD)
			game.inputs[1] = {"m": Vector2.ZERO, "a": aim, "b": 4 if press else 0}
			if _once("s1", 1.3):
				lab_m["slosh_after_2_presses_L"] = snappedf(20.0 - pool[et], 0.01)
			if _lab.t > 0.6 + SLOSH_CD + 0.3:
				lab_m["slosh_after_cd_L"] = snappedf(20.0 - pool[et], 0.01)
				if absf(float(lab_m.slosh_after_2_presses_L) - SLOSH_L) > 0.01 or absf(float(lab_m.slosh_after_cd_L) - 2.0 * SLOSH_L) > 0.01:
					lab_m["result"] = "FAIL: slosh amount / cooldown"
				_lab.step = 1
				_lab.t = 0.0
		1:
			if _lab.t < 0.05:
				respawn(host, Vector3(-1.0, 1, -5))
				if foe != null:
					respawn(foe, Vector3(0.0, 1, -5))
				reset_prop(b, Vector3(-0.5, 1.2, -5))
				lvl[b.eid] = 4.0
			if _once("g1", 0.3) and foe != null:
				foe._grab(b)
			if _once("g2", 0.6):
				host._grab(b)   # the steal
			if _once("g3", 0.9) and foe != null:
				foe._grab(b)   # straight back: locked
			# (No {grab} input: a mode-given grab stays in hand, and a fresh press would let go.)
			if _once("c1", 0.8):
				lab_m["steal_holder_is_host"] = int(holder.get(b.eid, 0)) == 1
			if _once("c2", 1.2):
				lab_m["steal_back_refused"] = int(holder.get(b.eid, 0)) == 1
				lab_m["steals"] = int(stolen.get(1, 0)) + int(stolen.get(int(_lab.foe), 0))
				if not lab_m.steal_holder_is_host or not lab_m.steal_back_refused or lab_m.steals != 1:
					lab_m["result"] = "FAIL: steal lock"
			if _lab.t > 2.1:
				host._release()
				if foe != null:
					foe._release()
				_lab.step = 2
				_lab.t = 0.0
		2:
			var own := pool_c(tm)
			if _lab.t < 0.05:
				respawn(host, own - Vector3(side(tm), 0, 0) * (POOL_R + 0.4) + Vector3.UP)
				if foe != null:
					respawn(foe, Vector3(0, 1, 6))
				pool[tm] = 0.0
				splashed.erase(1)
				reset_prop(b, own + Vector3(0, 1.3, 0))
				lvl[b.eid] = BUCKET_L
			if _lab.t > 0.1 and _lab.t < 0.2:
				lvl[b.eid] = BUCKET_L
				_hold(host, b, Vector3(side(tm), 0, 0))
			elif _once("flick", 0.2):
				pool[tm] = 0.0
				lvl[b.eid] = BUCKET_L
				b.global_position = own + Vector3(0, 1.0, 0)
				host._release()
				b.linear_velocity = Vector3(0, 6.0, 0)   # a hard flick upward, right over the pool
			if _lab.t > 2.5:
				lab_m["own_pool_release_splashes"] = int(splashed.get(1, 0))
				lab_m["own_pool_got_L"] = snappedf(pool[tm], 0.1)
				if int(splashed.get(1, 0)) > 0 or pool[tm] < BUCKET_L * 0.9:
					lab_m["result"] = "FAIL: a release over your own pool should pour"
				var how: Array = META.card.how
				lab_m["card_round_time"] = str(how[3]).contains("%d s" % int(ROUND_T))
				if not lab_m.card_round_time:
					lab_m["result"] = "FAIL: card round time"
				if not lab_m.has("result"):
					lab_m["result"] = "ok"
				_lab_done = true
				lab_report()


## (labs) true on the first tick at or after `at` s into the step
func _once(key: String, at: float) -> bool:
	var k := "once_%d_%s" % [int(_lab.step), key]
	if _lab.t >= at and not _lab.has(k):
		_lab[k] = true
		return true
	return false
