extends "res://scripts/modes/round_mode.gd"
## DRIVEWAY HOCKEY: a SmuckoDome mini-game (Teams, best of 3). Brief: jobs/driveway_hockey.md.
##
## RED vs BLUE on a driveway between two houses. The puck is a big can of soup. {slap} near the can
## shoots it where your camera looks (the same press passes to a teammate); holding {grab} near it
## stick-handles it in front of you. Each house's garage is a goal: RED defends the RED garage (west,
## -x) and shoots at the BLUE garage (east, +x). First team to 3 goals wins the round (~70 s; a tie on
## the clock goes to NEXT GOAL WINS overtime, then a draw).
## Twists: a wobbly recycling-bin goalie patrols each garage mouth, two oil slicks (mirrored, new spot
## every round) make you slide, and Gary from next door backs his car across the middle every ~15 s.
## Bots fill the teams so there are always at least 2 v 2 and the teams are even.
##
## Tuning knobs: the constants block (SHOT_*, ASSIST_*, DRIB_*, BIN_*, CAR_*, OIL_*, WIN_GOALS,
## round_time). HOCKEY_LOG=1 prints a trace (shots, goals, can resets, bots joining/leaving).
## Labs: hockey_rules (players not grabbable, assist range, face-off freeze, team plan, card numbers),
## hockey_shot (a slap sends the can along the aim, fast; stick-handling keeps it), hockey_goal (goals and own
## goals score for the right team; 3 goals end the round), hockey_bots (4 v 4 bots play a full match).
## Unfinished / not verified: sounds are stock (slap/impact/jingle/kart horn); the car is a box body
## with the Kenney sedan drawn over it (client side), and its look was only checked in screenshots.

const META := {
	"id": "driveway_hockey",
	"name": "DRIVEWAY HOCKEY",
	"type": "Teams",
	"music": "sporty",   # scripts/music.gd
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Shoot the soup can into the other team's coloured garage.",
		"how": [
			"{slap} near the can: shoot where you look (aim at a teammate to pass).",
			"Hold {grab} by the can: keep it at your feet. {sprint} to get there first.",
			"Dodge the bin goalie, the oil and Gary's car.",
			"First to 3 goals takes the round; tied at the clock, next goal wins. Best of 3.",
		],
		"tip": "Gary never looks before he backs out. Stand in his lane and blame Gary.",
		"score": "First to 3 goals takes the round; tied at 70 s, the next goal wins. {rounds}.",
		"controls": [["{move}", "Move"], ["{slap}", "Shoot / pass where you look"], ["{grab}", "Hold: keep the can at your feet"], ["{sprint}", "Sprint"], ["{jump}", "Jump"]],
		"team": "Teams",
	},
	"settings": [
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,17,15,0,0,0.5",
	"labs": ["hockey_shot", "hockey_goal", "hockey_bots", "hockey_rules", "driveway_hockey_settings"],
}

# ------------------------------------------------------------------ tuning
const WIN_GOALS := 3
const ROUND_T := 70.0
const OT_T := 20.0            # tied when the clock runs out: this much "next goal wins"
const GOAL_PAUSE := 2.0       # s of celebration before the face-off (the clock stops)
const SHOT_R := 1.9           # can within this (flat m) of you: {slap} shoots it...
const SHOT_BACK_R := 1.0      # ...or within this even if it's behind you
const SHOT_V := 17.0          # m/s of a shot
const SHOT_LIFT := 0.6        # m/s up (a little hop so it doesn't snag)
const SHOT_CD := 0.35
const ASSIST_GOAL := 1.4      # a shot that would cross the goal line this far outside the post gets pulled in
const ASSIST_RANGE := 9.0     # ...but only from this close to that goal line (review 3.26 S5: was any range)
const ASSIST_PASS_DEG := 12.0 # a shot within this of a teammate goes right to them
const FACEOFF_FREEZE := 1.0   # s everyone stands still after the face-off respawn (no head start)
const MAX_PLAYERS := 16       # filler bots never take the driveway past this
const PASS_V := 13.0
const DRIB_R := 1.6           # hold {grab} with the can this close: it sticks in front of you
const DRIB_K := 45.0
const DRIB_D := 7.0
const BIN_Z := 1.7            # bin goalie patrols +-this across the garage mouth
const BIN_W := 1.25           # rad/s of its patrol
const BIN_X := 1.3            # in front of the goal line
const CAR_V := 7.0            # m/s
const CAR_EVERY := Vector2(13.0, 18.0)
const CAR_FIRST := 14.0
const CAR_WARN := 2.5
const OIL_R := 1.4
const CAN_IDLE_T := 7.0       # a can nobody is near for this long goes back to the middle

# ------------------------------------------------------------------ the driveway
const HX := 13.0              # goal lines at x = +-HX
const HZ := 7.5               # side fences at z = +-HZ
const GW := 5.0               # garage mouth width
const GH := 2.4               # garage mouth height
const GD := 2.4               # garage depth
const LANE_W := 3.8           # Gary's lane: gap in both side fences at x = 0
const CAR_PARK := HZ + 6.0    # Gary parks at z = +CAR_PARK (his drive) or -CAR_PARK (the street)
const CAR_BODY := Vector3(1.9, 0.75, 4.2)
const CAN_R := 0.36
const CAN_H := 0.5
const CAN_NAME := "SOUP CAN"
const BOT_NAMES := ["Chet", "Deb", "Lou", "Kit", "Moe", "Ida", "Sal", "Viv", "Ray", "Fay", "Hal"]
const Audio = preload("res://scripts/audio.gd")

var goals := [0, 0]
var puck = null
var bins: Array = [null, null]
var car = null
var oils: Array = []
var my_bots: Array = []
var _clock := 0.0
var _bt := 0.0
var _pause := 0.0
var _freeze_t := 0.0          # face-off freeze left
var _ot := false
var _prev_b := {}
var _shot_cd := {}
var _last_touch := 0
var _shot_v := Vector3.ZERO
var _idle_t := 0.0
var _bin_down := [0.0, 0.0]
var _oob := {}
# Gary: "park_n" (in his drive), "park_s" (in the street), "warn", "go"
var _car_state := "park_n"
var _car_t := CAR_FIRST
var _car_dir := -1.0
var _car_hit_cd := {}
var crossings := 0
# Stats for the results screen.
var goals_by := {}
var own_goals := {}
var shots := {}
var car_hits := {}
var total_goals := [0, 0]
# Labs.
var _lab := {}
var _lab_done := false
# Client: Gary's car gets a sedan model drawn over its boxes.
var _car_vis = null
var _puck_eid := -1


func _init() -> void:
	super._init()
	round_time = ROUND_T
	cam_dist = 9.5
	cam_pitch = -30.0
	spawn_center = Vector3(0, 1.0, 0)


## West garage (-x) is RED's, east (+x) is BLUE's.
static func side(t: int) -> float:
	return -1.0 if t == 0 else 1.0


func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return Net.players[pid].name
	var p = game.players_by_peer.get(pid) if game != null else null
	return str(p.pname) if p != null and is_instance_valid(p) else "someone"


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	wall_in(Vector3(-40, -3, -40), Vector3(40, 0, 40))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(80, 1, 80), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(HX + 10.0, HZ + 17.0), 21)
	# The driveway: one concrete slab through both garages, team-tinted halves, lines.
	Build.box(self, Vector3((HX + GD + 1.0) * 2.0, 0.04, HZ * 2.0), Vector3(0, 0.02, 0), Color(0.72, 0.72, 0.7))
	for t in 2:
		var s := side(t)
		var tc: Color = TEAM_COLORS[t]
		Build.box(self, Vector3(HX, 0.01, HZ * 2.0 - 0.1), Vector3(s * HX * 0.5, 0.045, 0), tc.lerp(Color(0.72, 0.72, 0.7), 0.5), Vector3.ZERO, false)
		Build.cyl(self, 2.7, 0.01, Vector3(s * HX, 0.05, 0), tc.lerp(Color.WHITE, 0.25), Vector3.ZERO, false)   # goal crease
		Build.box(self, Vector3(0.12, 0.01, HZ * 2.0 - 0.1), Vector3(s * HX, 0.052, 0), Color(0.95, 0.95, 0.95), Vector3.ZERO, false)   # goal line
		_garage(t, s, tc)
	Build.box(self, Vector3(0.18, 0.01, HZ * 2.0 - 0.1), Vector3(0, 0.05, 0), Color(0.95, 0.95, 0.95), Vector3.ZERO, false)
	Build.cyl(self, 2.0, 0.01, Vector3(0, 0.051, 0), Color(0.95, 0.95, 0.95), Vector3.ZERO, false)
	Build.cyl(self, 1.8, 0.01, Vector3(0, 0.053, 0), Color(0.86, 0.83, 0.55), Vector3.ZERO, false)
	# (No painted words or arrows on the rink: owner, 2026-11-29. The tinted halves, the coloured garages and
	# the start-of-match camera turn say which way you attack.)
	# Side fences with Gary's lane through the middle (an invisible thicker wall behind keeps the can in).
	var seg := HX - LANE_W * 0.5
	for sz in [-1.0, 1.0]:
		for sx in [-1.0, 1.0]:
			var cx: float = sx * (LANE_W * 0.5 + seg * 0.5)
			Build.fence_wall(self, Vector3(seg, 1.2, 0.2), Vector3(cx, 0.6, sz * (HZ + 0.1)))
			Build.collider(self, Vector3(seg, 3.0, 1.0), Vector3(cx, 1.5, sz * (HZ + 0.7)))
	# Yellow lane stripes across the driveway.
	for sx in [-1.0, 1.0]:
		for k in 8:
			Build.box(self, Vector3(0.14, 0.01, 1.0), Vector3(sx * LANE_W * 0.5, 0.055, -HZ + 1.0 + k * 1.85), Color(0.98, 0.82, 0.15), Vector3.ZERO, false)
	# Gary's drive (+z) and the street (-z).
	Build.box(self, Vector3(LANE_W + 0.6, 0.03, CAR_PARK + 3.0 - HZ), Vector3(0, 0.015, (HZ + CAR_PARK + 3.0) * 0.5), Color(0.62, 0.62, 0.6), Vector3.ZERO, false)
	Build.box(self, Vector3(70, 0.03, 9.0), Vector3(0, 0.015, -HZ - 5.5), ASPHALT, Vector3.ZERO, false)
	for k in 12:
		Build.box(self, Vector3(2.0, 0.01, 0.15), Vector3(-33 + k * 6.0, 0.035, -HZ - 5.5), Color(0.95, 0.85, 0.3), Vector3.ZERO, false)
	Build.box(self, Vector3(9.0, 4.2, 6.0), Vector3(0, 2.1, CAR_PARK + 6.0), Color(0.82, 0.78, 0.68))   # Gary's house
	Build.box(self, Vector3(9.6, 0.4, 6.6), Vector3(0, 4.4, CAR_PARK + 6.0), Color(0.45, 0.3, 0.25))
	Build.box(self, Vector3(3.4, 2.4, 0.1), Vector3(0, 1.2, CAR_PARK + 2.97), Color(0.9, 0.9, 0.88), Vector3.ZERO, false)
	Build.board(self, "GARY'S DRIVE", Vector3(LANE_W * 0.5 + 1.6, 0, HZ + 1.8), 0.0, 40)
	Build.board(self, "LOOK BOTH WAYS", Vector3(-LANE_W * 0.5 - 1.8, 0, -HZ - 0.9), 0.0, 34)
	Build.model(self, "suburban/tree-large", Vector3(-6.0, 0, HZ + 4.5), Vector3(0, 6.0, 0))
	Build.model(self, "suburban/tree-small", Vector3(7.0, 0, HZ + 3.5), Vector3(0, 4.0, 0))
	Build.model(self, "car/cone", Vector3(-HX + 0.6, 0, HZ - 0.6), Vector3(0, 0.6, 0))
	Build.model(self, "car/cone", Vector3(HX - 0.6, 0, -HZ + 0.6), Vector3(0, 0.6, 0))


## A house end with its garage: the open garage is the goal.
func _garage(t: int, s: float, tc: Color) -> void:
	var front := HX + 0.25
	var depth := 8.0
	var top := 5.0
	var wallc: Color = tc.lerp(Color(0.95, 0.92, 0.85), 0.55)
	var x0 := HX + 0.5                       # back of the front wall
	var xb := HX + 0.5 + GD                  # garage back wall face
	var zs := GW * 0.5 + 0.5
	var half_side := (HZ + 0.6 - GW * 0.5) * 0.5
	# Front wall either side of the mouth, and the lintel above it.
	for sz in [-1.0, 1.0]:
		Build.box(self, Vector3(0.5, top, half_side * 2.0), Vector3(s * front, top * 0.5, sz * (GW * 0.5 + half_side)), wallc)
	Build.box(self, Vector3(0.5, top - GH, GW), Vector3(s * front, GH + (top - GH) * 0.5, 0), wallc)
	# The house block around the garage cavity.
	for sz in [-1.0, 1.0]:
		Build.box(self, Vector3(depth - 0.5, top, HZ + 0.6 - zs + 0.01), Vector3(s * (x0 + (depth - 0.5) * 0.5), top * 0.5, sz * (zs + (HZ + 0.6 - zs) * 0.5)), WALL)
		Build.box(self, Vector3(GD, GH + 0.6, 0.5), Vector3(s * (x0 + GD * 0.5), (GH + 0.6) * 0.5, sz * (GW * 0.5 + 0.25)), tc.lerp(Color.WHITE, 0.15))   # garage side walls
	Build.box(self, Vector3(depth - 0.5, top - GH, GW + 1.0), Vector3(s * (x0 + (depth - 0.5) * 0.5), GH + (top - GH) * 0.5, 0), WALL)
	Build.box(self, Vector3(HX + depth - xb, GH, GW + 1.0), Vector3(s * (xb + (HX + depth - xb) * 0.5), GH * 0.5, 0), WALL)
	Build.box(self, Vector3(0.1, GH, GW), Vector3(s * (xb - 0.05), GH * 0.5, 0), tc)   # bright back wall: "shoot in here"
	# Roof: two slopes, ridge along z.
	for k in [-1.0, 1.0]:
		var cx: float = s * (HX + depth * 0.5) + k * depth * 0.25
		Build.box(self, Vector3(depth * 0.56, 0.3, HZ * 2.0 + 1.6), Vector3(cx, top + 0.95, 0), tc.darkened(0.35), Vector3(0, 0, -k * 25.0), false)
	# The door, rolled up under the lintel, plus white trim.
	Build.box(self, Vector3(0.12, 0.35, GW - 0.1), Vector3(s * (HX + 0.56), GH - 0.18, 0), tc.lightened(0.2), Vector3.ZERO, false)
	for sz in [-1.0, 1.0]:
		Build.box(self, Vector3(0.1, GH, 0.18), Vector3(s * (HX - 0.03), GH * 0.5, sz * (GW * 0.5 + 0.09)), Color(0.97, 0.97, 0.97), Vector3.ZERO, false)
	Build.box(self, Vector3(0.1, 0.18, GW + 0.36), Vector3(s * (HX - 0.03), GH + 0.09, 0), Color(0.97, 0.97, 0.97), Vector3.ZERO, false)


# ------------------------------------------------------------------ the match (server)

func server_start() -> void:
	if Net.short_rounds:
		round_time = minf(round_time, 12.0)
	if Net.lab in ["hockey_shot", "hockey_goal", "hockey_rules"]:
		round_time = 999.0
	if Net.lab == "smoke":
		_spawn_bots()
	_balance()
	_next_round()


## Filler bots: at least 2 v 2, and even teams. Runs at the start and twice a second: a human who joins
## takes a filler bot's place (spawn_data puts them on that bot's team, then the bot leaves), and a human
## who leaves is replaced by a bot.
func _balance() -> void:
	if not preload("res://scripts/bots.gd").on():
		return   # BOTS OFF (the yard's BOTS box, scripts/bots.gd): no filler
	if Net.lab in ["hockey_shot", "hockey_goal", "hockey_rules"]:
		return
	var per_team := 4 if Net.lab == "hockey_bots" else 2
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


func _add_bot(t: int) -> void:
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


func _remove_bot(pid: int) -> void:
	var b = game.players_by_peer.get(pid)
	my_bots.erase(pid)
	teams.erase(pid)
	game.inputs.erase(pid)
	if b != null and is_instance_valid(b):
		_log("bot %s leaves" % b.pname)
		game.despawn(b.eid)


## A human who joins while filler bots play takes a bot's team (the bot then leaves).
func spawn_data(pid: int) -> Dictionary:
	if not teams.has(pid) and not my_bots.has(pid) and Net.is_peer(pid) and team_plan.has(pid):
		teams[pid] = int(team_plan[pid])   # the server's human-only plan (scripts/teams.gd): humans first
	elif not teams.has(pid) and not my_bots.has(pid) and Net.is_peer(pid):
		# A joining human goes to the side with fewer HUMANS (tie: the side with more filler bots, so
		# _balance drops one of those). Taking the first bot's side used to stack every human on one team.
		var humans := [0, 0]
		var bots := [0, 0]
		for k in teams:
			if not game.players_by_peer.has(k):
				continue
			if my_bots.has(k):
				bots[teams[k]] += 1
			else:
				humans[teams[k]] += 1
		var t := 0 if humans[0] < humans[1] else (1 if humans[1] < humans[0] else (0 if bots[0] >= bots[1] else 1))
		teams[pid] = t
	return team_spawn_data(pid)


func on_player_spawned(p) -> void:
	if my_bots.has(p.peer_id) or round_n == 0:
		return
	_balance()
	if in_round(p.peer_id):
		respawn(p, round_spawn(p.peer_id, 0) + Vector3.UP * 0.5)


## A human who joins mid-round sits it out (round machine) on the grass behind the side fence.
func bench_spot(_p):
	return Vector3(-6.0, 1.0, HZ + 2.5)


## Team identity (scripts/ui/team_banner.gd): the camera starts turned toward the garage you ATTACK (owner, 2026-11-29:
## "the start-of-match camera turn + YOU ARE RED banner say which way you attack").
func home_dir(team: int, from: Vector3) -> Vector3:
	return Vector3(-side(team) * HX, 0, 0) - from


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func round_spawn(pid: int, _i: int) -> Vector3:
	var t := team_of(pid)
	var mates := team_ids(t)
	mates.sort()
	var k := maxi(mates.find(pid), 0)
	var row := k / 3
	var col := k % 3
	return Vector3(side(t) * (3.2 + row * 2.6), 1.0, (col - 1) * 3.0 + (0.8 if row % 2 == 1 else 0.0))


func setup_round(_n: int) -> void:
	goals = [0, 0]
	_ot = false
	_pause = 0.0
	_freeze_t = 0.0
	_clock = 0.0
	_car_hit_cd.clear()   # cooldowns are stamped on _clock, which restarts every round
	_idle_t = 0.0
	_last_touch = 0
	_shot_v = Vector3.ZERO
	_oob.clear()
	if puck != null and is_instance_valid(puck):
		game.despawn(puck.eid)
	puck = game.spawn("prop", Vector3(0, CAN_H * 0.5 + 0.1, 0), {"name": CAN_NAME, "parts": [
		{"shape": "cyl", "radius": CAN_R, "height": CAN_H, "color": Color(0.96, 0.75, 0.12)},
		{"shape": "cyl", "radius": CAN_R + 0.01, "height": CAN_H * 0.45, "color": Color(0.97, 0.95, 0.88), "nocol": true},
		{"shape": "cyl", "radius": CAN_R * 0.85, "height": 0.02, "offset": Vector3(0, CAN_H * 0.5 + 0.005, 0), "color": Color(0.7, 0.7, 0.72), "nocol": true}],
		"mass": 1.2, "fragility": 0.0, "nograb": true, "lock_tilt": true, "friction": 0.12, "bounce": 0.55, "damp": 0.35, "adamp": 1.5})
	puck.continuous_cd = true
	for t in 2:
		if bins[t] != null and is_instance_valid(bins[t]):
			game.despawn(bins[t].eid)
		bins[t] = game.spawn("prop", _bin_home(t) + Vector3.UP * 0.6, {"name": "", "parts": [
			{"shape": "cyl", "radius": 0.42, "height": 1.05, "color": Color(0.2, 0.55, 0.3)},
			{"shape": "cyl", "radius": 0.47, "height": 0.1, "offset": Vector3(0, 0.56, 0), "color": TEAM_COLORS[t]},
			{"shape": "box", "size": Vector3(0.5, 0.3, 0.02), "offset": Vector3(0, 0.1, 0.425), "color": Color(0.95, 0.95, 0.95), "nocol": true},
			{"shape": "box", "size": Vector3(0.5, 0.3, 0.02), "offset": Vector3(0, 0.1, -0.425), "color": Color(0.95, 0.95, 0.95), "nocol": true}],
			"mass": 18.0, "fragility": 0.0, "nograb": true, "friction": 0.4, "bounce": 0.3, "adamp": 0.5})
	_bin_down = [0.0, 0.0]
	for o in oils:
		if is_instance_valid(o):
			game.despawn(o.eid)
	oils.clear()
	if not Net.lab in ["hockey_shot", "hockey_goal", "hockey_rules"]:
		var c := Vector3(randf_range(4.0, 8.5), 0.0, randf_range(-4.5, 4.5))
		for k in [-1.0, 1.0]:   # mirrored through the middle: fair for both teams
			var o = game.spawn("prop", Vector3(c.x * k, 0.055, c.z * k), {"name": "", "parts": [
				{"shape": "cyl", "radius": OIL_R, "height": 0.03, "color": Color(0.07, 0.06, 0.09)},
				{"shape": "cyl", "radius": OIL_R * 0.55, "height": 0.01, "offset": Vector3(0.4, 0.016, 0.3), "color": Color(0.25, 0.2, 0.35), "nocol": true}],
				"frozen": true, "nograb": true, "friction": 0.02, "fragility": 0.0})
			o.set_meta("slippery", true)
			oils.append(o)
	if car == null or not is_instance_valid(car):
		car = game.spawn("kinematic", Transform3D(Basis(), Vector3(0, 0, CAR_PARK)), {"parts": [
			{"size": CAR_BODY, "offset": Vector3(0, 0.65, 0), "color": Color(0.85, 0.85, 0.8)},
			{"size": Vector3(1.7, 0.6, 2.2), "offset": Vector3(0, 1.3, -0.2), "color": Color(0.4, 0.55, 0.65)}]})
	_car_state = "park_n" if _car_dir < 0.0 else "park_s"
	car.global_position = Vector3(0, 0, CAR_PARK if _car_state == "park_n" else -CAR_PARK)
	_car_t = CAR_FIRST
	if Net.lab in ["hockey_shot", "hockey_goal", "hockey_rules"]:
		_car_t = 99999.0


func _bin_home(t: int) -> Vector3:
	return Vector3(side(t) * (HX - BIN_X), 0.0, 0.0)


func server_tick(dt: float) -> void:
	_bt += dt
	if fmod(_bt, 0.5) < dt:
		_balance()
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab == "hockey_bots":
		game.inputs[1] = bot_input(1, _bt)
	if Net.lab == "hockey_rules":
		for pid in my_bots:
			game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}   # a dummy to grab at
	if phase in ["play", "post"] and puck != null and is_instance_valid(puck):
		_lab_tick_hockey(dt)   # before the round tick: it sets the host's input for this tick
	super.server_tick(dt)
	if phase == "countdown" and puck != null and is_instance_valid(puck):
		reset_prop(puck, Vector3(0, CAN_H * 0.5 + 0.1, 0))   # nobody gets a head start
	if phase == "play" and _freeze_t > 0.0:
		for p in players():
			p.frozen = true   # (after super: the machine's _bench_tick clears it every tick)
	if phase == "done" and Net.lab == "hockey_bots" and not _lab_done:
		_lab_done = true
		var w := match_winners()
		lab_m = {"rounds": round_n, "team_wins": team_wins, "goals": total_goals, "shots": _sum(shots),
			"crossings": crossings, "players": players().size(), "winner": TEAM_NAMES[team_of(w[0])] if not w.is_empty() else "none"}
		# A drawn match (a 0-0 round can split the series 1-1) is a legit outcome; what must hold is that
		# the bots play: all rounds ran and goals went in.
		if round_n < 3 and w.is_empty() or total_goals[0] + total_goals[1] < 3:
			lab_m["result"] = "FAIL: match didn't finish or too few goals"
		lab_report()


func round_tick(dt: float) -> void:
	_clock += dt
	if puck == null or not is_instance_valid(puck):
		return
	if _shot_v != Vector3.ZERO:
		puck.linear_velocity = _shot_v
		puck.angular_velocity = Vector3(0, 12.0, 0)
		_shot_v = Vector3.ZERO
	if _pause > 0.0:
		round_left += dt   # the clock stops while everyone celebrates
		_pause -= dt
		if _pause <= 0.0:
			_faceoff()
	elif _freeze_t > 0.0:
		_freeze_t -= dt   # face-off: everyone holds still, the clock runs
	else:
		for p in players():
			_player_tick(p, dt)
		_check_goal()
		_check_can(dt)
	_bins_tick(dt)
	_car_tick(dt)
	if phase == "play" and round_left <= dt * 1.5 and not _ot and goals[0] == goals[1]:
		_ot = true
		round_left += OT_T
		game.announce("TIED! NEXT GOAL WINS", true)


func timeout_winners() -> Array:
	if goals[0] == goals[1]:
		return []
	return team_ids(0 if goals[0] > goals[1] else 1)


func _player_tick(p, dt: float) -> void:
	var pid: int = p.peer_id
	var b: int = game.inputs.get(pid, {}).get("b", 0)
	var pressed := b & ~int(_prev_b.get(pid, 0))
	_prev_b[pid] = b
	_shot_cd[pid] = maxf(float(_shot_cd.get(pid, 0.0)) - dt, 0.0)
	# Out of the driveway (through Gary's lane) for a while: back to your half.
	var pos: Vector3 = p.global_position
	if p.benched:
		return   # sitting this round out on the sideline (bench_spot)
	if absf(pos.z) > HZ + 1.0 or absf(pos.x) > HX + GD + 1.0 or pos.y < -2.0:
		_oob[pid] = float(_oob.get(pid, 0.0)) + dt
		if _oob[pid] > 3.0:
			_oob[pid] = 0.0
			respawn(p, round_spawn(pid, 0) + Vector3.UP * 0.5)
	else:
		_oob[pid] = 0.0
	if p.vehicle != null or p.knocked > 0.0 or p.eliminated or p.frozen:
		return
	var to: Vector3 = puck.global_position - pos
	var flat := Vector3(to.x, 0, to.z)
	var d := flat.length()
	if (pressed & 4) and p.grab_target == null and _shot_cd[pid] <= 0.0 and absf(to.y) < 1.5:
		if d < SHOT_BACK_R or (d < SHOT_R and p.aim_flat.dot(flat / maxf(d, 0.01)) > -0.1):
			_shoot(p)
			return
	# Stick-handling: hold {grab} next to the can and it stays in front of you.
	if (b & 2) and p.grab_target == null and d < DRIB_R and absf(to.y) < 1.2:
		var dir: Vector3 = p.facing if p.facing.length() > 0.1 else p.aim_flat
		var tgt: Vector3 = pos + dir * 0.85
		var err := Vector3(tgt.x - puck.global_position.x, 0, tgt.z - puck.global_position.z)
		var rv: Vector3 = puck.linear_velocity - p.linear_velocity
		puck.apply_central_force((err * DRIB_K - Vector3(rv.x, 0, rv.z) * DRIB_D) * puck.mass)
		_touch(pid)


func _touch(pid: int) -> void:
	_last_touch = pid
	_idle_t = 0.0
	puck.set_meta("last_toucher", pid)


func _shoot(p) -> void:
	var pid: int = p.peer_id
	_shot_cd[pid] = SHOT_CD
	var dir: Vector3 = p.aim_flat
	var speed := SHOT_V
	var pp: Vector3 = puck.global_position
	var mate = _pass_target(p, dir)
	if mate != null:
		var md: Vector3 = mate.global_position + mate.linear_velocity * 0.25 - pp
		dir = Vector3(md.x, 0, md.z).normalized()
		speed = PASS_V
	else:
		dir = _goal_assist(team_of(pid), pp, dir)
	# Applied at the start of the next tick, so the engine's own slap shove (same press) doesn't add to it.
	_shot_v = dir * speed + Vector3.UP * SHOT_LIFT
	puck.linear_velocity = _shot_v
	p.facing = dir
	_touch(pid)
	shots[pid] = shots.get(pid, 0) + 1
	_log("shot %s (%s) from %s dir %s" % [pname_of(pid), TEAM_NAMES[team_of(pid)], pp, dir])
	game.fx("slap", pp, 1.2)
	if Net.lab == "hockey_shot":
		_lab["shot_dir"] = dir


## A teammate within ASSIST_PASS_DEG of the aim (and 3-16 m away) gets the can passed to them.
func _pass_target(p, dir: Vector3):
	var best = null
	var best_a := deg_to_rad(ASSIST_PASS_DEG)
	for q in team_players(team_of(p.peer_id)):
		if q == p:
			continue
		var to: Vector3 = q.global_position - p.global_position
		to.y = 0.0
		if to.length() < 3.0 or to.length() > 16.0:
			continue
		var a := dir.angle_to(to.normalized())
		if a < best_a:
			best_a = a
			best = q
	return best


## A shot at the enemy garage that would just miss wide (within ASSIST_GOAL m of a post) is pulled
## inside the post. Shots that are way off stay way off.
func _goal_assist(t: int, from: Vector3, dir: Vector3) -> Vector3:
	var gx := -side(t) * HX
	if dir.x * (gx - from.x) <= 0.01:
		return dir   # not shooting toward their end
	if absf(gx - from.x) > ASSIST_RANGE:
		return dir   # a long shot gets no help
	var k := (gx - from.x) / dir.x
	var z := from.z + dir.z * k
	var post := GW * 0.5 - CAN_R - 0.15
	if absf(z) <= post or absf(z) > GW * 0.5 + ASSIST_GOAL:
		return dir
	var tgt := Vector3(gx, from.y, clampf(z, -post, post))
	var nd := tgt - from
	return Vector3(nd.x, 0, nd.z).normalized()


func _check_goal() -> void:
	var pp: Vector3 = puck.global_position
	if absf(pp.z) > GW * 0.5 or pp.y > GH:
		return
	for t in 2:
		# The can went into team t's garage: the other team scores.
		if pp.x * side(t) > HX + CAN_R:
			_goal(1 - t)
			return


func _goal(t: int) -> void:
	goals[t] += 1
	total_goals[t] += 1
	var who := _last_touch
	var txt := "GOAL! %s %d - %d" % [TEAM_NAMES[t], goals[0], goals[1]]
	if who != 0 and game.players_by_peer.has(who):
		if team_of(who) == t:
			goals_by[who] = goals_by.get(who, 0) + 1
			txt = "GOAL for %s! (%s)   %d - %d" % [TEAM_NAMES[t], pname_of(who), goals[0], goals[1]]
		else:
			own_goals[who] = own_goals.get(who, 0) + 1
			txt = "OWN GOAL by %s! %s scores   %d - %d" % [pname_of(who), TEAM_NAMES[t], goals[0], goals[1]]
	game.announce(txt, true)
	_log(txt)
	game.fx("jingle", puck.global_position, 1.5)
	game.fx("poof", puck.global_position, 1.0)
	if Net.lab == "hockey_goal":
		_lab["last_goal"] = t
	if goals[t] >= WIN_GOALS or _ot:
		end_round(team_ids(t))
		return
	_pause = GOAL_PAUSE


## After a goal: can in the middle, everyone back on their own half.
func _faceoff() -> void:
	reset_prop(puck, Vector3(0, CAN_H * 0.5 + 0.1, 0))
	_last_touch = 0
	_idle_t = 0.0
	if Net.lab in ["hockey_shot", "hockey_goal"]:
		return
	for p in players():
		if p.vehicle == null:
			respawn(p, round_spawn(p.peer_id, 0) + Vector3.UP * 0.5)
	_freeze_t = FACEOFF_FREEZE
	game.announce("FACE-OFF!")


## Players can't be grabbed here (review 3.26 N1): holding {grab} to stick-handle used to grab whoever
## stood by the can. Let go at once; stick-handling needs empty hands anyway.
func on_grab(p, what) -> void:
	if what != null and is_instance_valid(what) and what.has_meta("is_player"):
		p._release(false, false)
		what.grab_immune = 0.5   # (and don't re-pick them every tick while {grab} is held)
		if Net.lab == "hockey_rules":
			lab_m["player_grabs_dropped"] = int(lab_m.get("player_grabs_dropped", 0)) + 1


## The can left the driveway, or sat alone in a corner: back to the middle.
func _check_can(dt: float) -> void:
	var pp: Vector3 = puck.global_position
	var out := absf(pp.z) > HZ + 0.6 or absf(pp.x) > HX + GD + 0.8 or pp.y < -1.0 or pp.y > 9.0
	var alone := true
	for p in players():
		if p.global_position.distance_to(pp) < 4.0:
			alone = false
			break
	_idle_t = _idle_t + dt if alone and puck.linear_velocity.length() < 0.5 else 0.0
	if out or _idle_t > CAN_IDLE_T:
		_log("can reset (%s) at %s v %s" % ["out" if out else "idle", pp, puck.linear_velocity])
		reset_prop(puck, Vector3(0, CAN_H * 0.5 + 0.6, 0))
		_idle_t = 0.0
		if out:
			game.announce("OUT!")
		game.fx("poof", Vector3(0, 0.5, 0), 0.6)


# ------------------------------------------------------------------ the bin goalies

func _bins_tick(dt: float) -> void:
	for t in 2:
		var bn = bins[t]
		if bn == null or not is_instance_valid(bn):
			continue
		var home := _bin_home(t)
		# Half watching the can, half daydreaming: it drifts toward the can's side of the mouth.
		var watch: float = puck.global_position.z * 0.6 if puck != null and is_instance_valid(puck) else 0.0
		var tgt := home + Vector3(0, 0, clampf(watch + sin(_clock * BIN_W + t * 1.9) * BIN_Z * 0.6, -BIN_Z, BIN_Z))
		if _lab.get("bins_off", false):
			tgt = home + Vector3(side(t) * -3.0, 0, 5.5)
		var pos: Vector3 = bn.global_position
		var up: Vector3 = bn.global_basis.y
		if up.y < 0.45:
			_bin_down[t] += dt
			if _bin_down[t] > 2.5:
				_bin_down[t] = 0.0
				reset_prop(bn, tgt + Vector3.UP * 0.6)
			continue
		_bin_down[t] = 0.0
		var err := Vector3(tgt.x - pos.x, 0, tgt.z - pos.z)
		var v: Vector3 = bn.linear_velocity
		bn.apply_central_force((err.limit_length(1.5) * 60.0 - Vector3(v.x, 0, v.z) * 9.0) * bn.mass)
		# The wobble: it leans side to side as it waddles, and rights itself (loosely).
		var lean := Vector3(sin(_clock * 6.0 + t) * 0.22, 1.0, cos(_clock * 4.3 + t * 2.0) * 0.12).normalized()
		var av: Vector3 = bn.angular_velocity
		bn.apply_torque((up.cross(lean) * 40.0 - av * 4.0) * bn.mass * 0.15)


# ------------------------------------------------------------------ Gary backs out

func _car_tick(dt: float) -> void:
	if car == null or not is_instance_valid(car):
		return
	_car_t -= dt
	match _car_state:
		"park_n", "park_s":
			if _car_t <= CAR_WARN:
				_car_state = "warn"
				_car_dir = -1.0 if car.global_position.z > 0.0 else 1.0
				game.announce("BEEP BEEP!" if _car_dir < 0.0 else "HONK!", true)
				game.fx("kart_beepback" if _car_dir < 0.0 else "kart_horn", car.global_position, 1.5)
		"warn":
			if _car_t <= 0.0:
				_car_state = "go"
				crossings += 1
		"go":
			var z: float = car.global_position.z + _car_dir * CAR_V * dt
			car.global_position = Vector3(0, 0, z)
			_car_hits()
			if absf(z) >= CAR_PARK and signf(z) == _car_dir:
				car.global_position = Vector3(0, 0, _car_dir * CAR_PARK)
				_car_state = "park_s" if _car_dir < 0.0 else "park_n"
				_car_t = randf_range(CAR_EVERY.x, CAR_EVERY.y)


func _car_hits() -> void:
	var cp: Vector3 = car.global_position
	for p in players():
		var d: Vector3 = p.global_position - cp
		if absf(d.x) > CAR_BODY.x * 0.5 + 0.45 or absf(d.z) > CAR_BODY.z * 0.5 + 0.45 or d.y > 2.0:
			continue
		var pid: int = p.peer_id
		if _clock < float(_car_hit_cd.get(pid, -1.0)):
			continue
		_car_hit_cd[pid] = _clock + 1.5
		var sx := signf(d.x) if absf(d.x) > 0.05 else (1.0 if pid % 2 == 0 else -1.0)
		p.linear_velocity = Vector3(sx * 7.0, 5.0, _car_dir * 6.0)
		p.knock(1.4)
		car_hits[pid] = car_hits.get(pid, 0) + 1
		game.fx("impact", p.global_position, 1.0)
		game.announce("Gary backed into %s" % pname_of(pid) if _car_dir < 0.0 else "Gary ran over %s" % pname_of(pid))


# ------------------------------------------------------------------ HUD, prompts, results

## The goal score goes first, and the base "RED 0  BLUE 0" line says it counts rounds.
func hud() -> Dictionary:
	var h := super.hud()
	var lines: Array = h.get("lines", [])
	if lines.size() >= 3:
		lines[1] = lines[2]   # GOALS (from round_lines) right under ROUND
		lines[2] = "Rounds: RED %d  BLUE %d" % team_wins
	return h


func round_lines() -> Array:
	# Only what you need now: the goal score (and NEXT GOAL in overtime). Gary honks and beeps for himself.
	var out: Array = ["RED %d  -  %d BLUE" % [goals[0], goals[1]]]
	if _ot:
		out.append("NEXT GOAL WINS")
	return out


func prompt_for(p) -> String:
	if int(p.team) < 0:
		return ""
	var pk = game.entities.get(_puck_eid)
	if pk == null or not is_instance_valid(pk) or str(pk.get("pname")) != CAN_NAME:
		pk = null
		for e in game.entities.values():
			if is_instance_valid(e) and str(e.get("pname")) == CAN_NAME:
				pk = e
				_puck_eid = e.eid
				break
	if pk == null:
		return ""
	var d: Vector3 = pk.global_position - p.global_position
	if Vector2(d.x, d.z).length() < SHOT_R:
		return "{slap} SHOOT    {grab} keep (hold)"
	return ""


## Client side: draw Gary's sedan over the car's boxes.
func _process(_dt: float) -> void:
	if Net.dedicated or game == null:
		return
	if _car_vis != null and is_instance_valid(_car_vis):
		return
	for e in game.entities.values():
		if not is_instance_valid(e) or e.get("_meshes") == null:
			continue
		var ms: Array = e._meshes
		if ms.is_empty() or not (ms[0].mesh is BoxMesh) or not (ms[0].mesh as BoxMesh).size.is_equal_approx(CAR_BODY):
			continue
		var m := Build.model(e, "car/sedan", Vector3.ZERO, Vector3(0, 0, CAR_BODY.z + 0.2), 0.0)
		if m != null:
			for mi in ms:
				mi.visible = false
			_car_vis = m
		else:
			_car_vis = e
		break


func extra_results() -> Array:
	var lines: Array = ["Goals this match: RED %d, BLUE %d" % total_goals]
	award(lines, goals_by, "Sniper: %s (%d goals)")
	award(lines, own_goals, "Wrong Garage: %s (%d own goals)", "shame")
	award(lines, car_hits, "Gary's Speed Bump: %s (hit %d times)", "shame")
	return lines


static var _log_on := OS.has_environment("HOCKEY_LOG")


## HOCKEY_LOG=1 in the environment prints a trace (shots, goals, bot balancing).
func _log(msg: String) -> void:
	if _log_on:
		print("[hockey %.1f] %s" % [_bt, msg])


func _sum(d: Dictionary) -> int:
	var n := 0
	for k in d:
		n += int(d[k])
	return n


# ------------------------------------------------------------------ bots

func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or puck == null or not is_instance_valid(puck):
		return {"b": 1}
	var tm := team_of(pid)
	var pos: Vector3 = p.global_position
	var pp: Vector3 = puck.global_position
	var goal := Vector3(-side(tm) * HX, 0, sin(t * 0.7 + pid) * 1.4)
	var own := Vector3(side(tm) * HX, 0, 0)
	# Roles by distance to the can: the closest 1 (2 on big teams) chase it; the team member nearest
	# their own garage keeps goal (3+ a side); everyone else waits up the field for a pass.
	var mates := team_players(tm)
	var closer := 0
	var my_d := pos.distance_to(pp)
	var deeper := 0
	for q in mates:
		if q == p:
			continue
		if q.global_position.distance_to(pp) < my_d:
			closer += 1
		if q.global_position.distance_to(own) < pos.distance_to(own):
			deeper += 1
	var chasers := 1 if mates.size() <= 3 else 2
	var tgt: Vector3
	var aim_dir := Vector3(goal.x - pp.x, 0, goal.z - pp.z).normalized()
	var b := 0
	if closer < chasers:
		# Get round behind the can (goal side away), then shoot.
		tgt = pp - aim_dir * 0.8
		var to_can := Vector3(pp.x - pos.x, 0, pp.z - pos.z)
		if to_can.length() < SHOT_R - 0.2:
			tgt = pp
			if fmod(t + pid * 0.37, 0.5) < 0.04:
				b |= 4
		elif to_can.length() > 4.0:
			b |= 16
	elif deeper == 0 and mates.size() >= 3:
		tgt = own + Vector3(-side(tm) * 2.2, 0, clampf(pp.z * 0.4, -1.8, 1.8))
	else:
		var lane := float(pid % 3 - 1) * 4.0
		tgt = Vector3(clampf(pp.x - side(tm) * 4.0, -HX + 3.0, HX - 3.0), 0, lane)
	# Dodge Gary.
	if _car_state == "go" and car != null and absf(pos.x) < LANE_W and absf(pos.z - car.global_position.z) < 6.0:
		tgt = Vector3(signf(pos.x + 0.01) * (LANE_W + 1.5), 0, pos.z)
	var to := Vector3(tgt.x - pos.x, 0, tgt.z - pos.z)
	var m := Vector2(to.x, to.z).limit_length(1.0) if to.length() > 0.25 else Vector2.ZERO
	return {"m": m, "a": aim_dir, "b": b}


# ------------------------------------------------------------------ labs

func _lab_tick_hockey(dt: float) -> void:
	if _lab_done or not Net.lab in ["hockey_shot", "hockey_goal", "hockey_rules"]:
		return
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	if _lab.is_empty():
		_lab = {"step": 0, "t": 0.0, "bins_off": Net.lab == "hockey_goal"}
		lab_m = {}
	_lab.t += dt
	if Net.lab == "hockey_shot":
		_lab_shot(host)
	elif Net.lab == "hockey_rules":
		_lab_rules(host)
	else:
		_lab_goal(host)


const LAB_AIMS := [Vector3(1, 0, 0), Vector3(0, 0, 1), Vector3(-0.7071, 0, -0.7071), Vector3(0.5, 0, -0.866)]


## hockey_shot: for each aim, the host stands still with the can in front and taps {slap}. The can must
## fly along the aim (within 10 degrees) and fast. Then a can 2.5 m BEHIND the host must not move, and
## holding {grab} while walking must keep the can at the host's feet (stick-handling).
func _lab_shot(host) -> void:
	var i: int = _lab.step
	if i < LAB_AIMS.size():
		var aim: Vector3 = LAB_AIMS[i]
		var start := Vector3(0, 1.0, 0) - aim * 3.0
		if _lab.t < 0.05:
			respawn(host, start)
			reset_prop(puck, start + aim * 1.0 + Vector3(0, CAN_H * 0.5 - 0.95, 0))
			_lab.erase("p0")
		game.inputs[1] = {"m": Vector2.ZERO, "a": aim, "b": 0}
		if _lab.t > 0.6 and not _lab.has("p0"):
			_lab["p0"] = puck.global_position
			game.inputs[1] = {"m": Vector2.ZERO, "a": aim, "b": 4}
		if _lab.has("p0") and _lab.t > 0.85:
			var dv: Vector3 = puck.global_position - _lab.p0
			var flat := Vector3(dv.x, 0, dv.z)
			var ang := rad_to_deg(flat.angle_to(aim)) if flat.length() > 0.01 else 180.0
			lab_m["aim%d_deg" % i] = snappedf(ang, 0.1)
			lab_m["aim%d_m" % i] = snappedf(flat.length(), 0.01)
			if ang > 10.0 or flat.length() < 2.5:
				lab_m["result"] = "FAIL: aim %d went %.1f deg off, %.2f m" % [i, ang, flat.length()]
			_lab.step = i + 1
			_lab.t = 0.0
	elif i == LAB_AIMS.size():
		if _lab.t < 0.05:
			respawn(host, Vector3(0, 1.0, 0))
			reset_prop(puck, Vector3(-2.5, CAN_H * 0.5 + 0.05, 0))
		game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 4 if absf(_lab.t - 0.6) < 0.01 else 0}
		if _lab.t > 1.0:
			var moved: float = Vector2(puck.global_position.x + 2.5, puck.global_position.z).length()
			lab_m["behind_moved_m"] = snappedf(moved, 0.01)
			if moved > 0.3:
				lab_m["result"] = "FAIL: a can behind you got shot"
			_lab.step = i + 1
			_lab.t = 0.0
	else:
		# Stick-handling: hold {grab} and walk; the can should come along at your feet.
		if _lab.t < 0.05:
			respawn(host, Vector3(-6.0, 1.0, -2.0))
			reset_prop(puck, Vector3(-5.1, CAN_H * 0.5 + 0.05, -2.0))
		game.inputs[1] = {"m": Vector2(1, 0) if _lab.t > 0.3 else Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 2}
		if _lab.t > 2.3:
			var gap: float = Vector2(puck.global_position.x - host.global_position.x, puck.global_position.z - host.global_position.z).length()
			lab_m["dribble_carried_m"] = snappedf(puck.global_position.x + 5.1, 0.01)
			lab_m["dribble_gap_m"] = snappedf(gap, 0.01)
			if gap > DRIB_R or puck.global_position.x + 5.1 < 3.0:
				lab_m["result"] = "FAIL: the can didn't stay with the stick-handler"
			if not lab_m.has("result"):
				lab_m["result"] = "ok"
			_lab_done = true
			lab_report()


## hockey_goal: (1) a RED player's shot into the BLUE garage scores for RED; (2) a RED player knocking it
## into the RED garage is an own goal for BLUE; (3) a real slap from close range into BLUE's garage
## scores for RED; (4) at 2-1, one more RED goal (3) ends the round for RED.
func _lab_goal(host) -> void:
	var i: int = _lab.step
	game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 0}
	if _pause > 0.0:
		return
	if _lab.t < 0.05:
		_lab.erase("last_goal")
		for t in 2:
			reset_prop(bins[t], _bin_home(t) + Vector3(side(t) * -3.0, 0.6, 5.5))
		match i:
			0:
				respawn(host, Vector3(0, 1.0, 5.0))
				reset_prop(puck, Vector3(HX - 3.0, CAN_H * 0.5 + 0.05, 0.5))
				puck.linear_velocity = Vector3(12, 0, 0)
				_last_touch = 1
			1:
				reset_prop(puck, Vector3(-HX + 3.0, CAN_H * 0.5 + 0.05, -0.8))
				puck.linear_velocity = Vector3(-12, 0, 0)
				_last_touch = 1
			2, 3:
				respawn(host, Vector3(HX - 6.0, 1.0, 0.3))
				reset_prop(puck, Vector3(HX - 5.0, CAN_H * 0.5 + 0.05, 0.3))
				_last_touch = 0
	if i >= 2 and absf(_lab.t - 0.6) < 0.01:
		game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(0.995, 0, 0.1).normalized(), "b": 4}
	if _lab.has("last_goal") or _lab.t > 3.0:
		lab_m["step%d" % i] = "%s %d-%d" % [TEAM_NAMES[_lab.last_goal] if _lab.has("last_goal") else "none", goals[0], goals[1]]
		var want: Array = [[1, 0], [1, 1], [2, 1], [3, 1]][i]
		if goals[0] != want[0] or goals[1] != want[1]:
			lab_m["result"] = "FAIL: step %d score %d-%d, wanted %d-%d" % [i, goals[0], goals[1], want[0], want[1]]
		if i == 1:
			lab_m["own_goals_by_host"] = own_goals.get(1, 0)
			if own_goals.get(1, 0) != 1:
				lab_m["result"] = "FAIL: own goal not counted"
		if i == 3:
			lab_m["round_over"] = phase == "post"
			lab_m["team_wins"] = team_wins
			if phase != "post" or team_wins[0] != 1:
				lab_m["result"] = "FAIL: 3 goals didn't end the round for RED"
			lab_m["sniper_goals"] = goals_by.get(1, 0)
			if not lab_m.has("result"):
				lab_m["result"] = "ok"
			_lab_done = true
			lab_report()
			return
		_lab.step = i + 1
		_lab.t = 0.0


## hockey_rules (review 3.26): (0) holding {grab} into a player never holds them; (1) the goal assist pulls a
## near-wide shot in from 6 m but not from 12 m (ASSIST_RANGE); (2) after a goal, the face-off freezes
## everyone for FACEOFF_FREEZE s and then lets go; (3) a human's team comes from the server's human-only
## plan; (4) the card's goal count is WIN_GOALS.
func _lab_rules(host) -> void:
	var i: int = _lab.step
	game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 0}
	match i:
		0:
			if _lab.t < 0.05:
				if my_bots.is_empty():
					_add_bot(1)
				respawn(host, Vector3(-4.0, 1.0, 0))
				var bot = game.players_by_peer.get(my_bots[0])
				respawn(bot, Vector3(-3.1, 1.0, 0))
				reset_prop(puck, Vector3(0, CAN_H * 0.5 + 0.05, 6.0))
			elif _lab.t > 0.3 and _lab.t < 1.0:
				game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, -0.3, 0).normalized(), "b": 2}
				if host.grab_target != null and is_instance_valid(host.grab_target) and host.grab_target.has_meta("is_player"):
					lab_m["held_a_player"] = true
			elif _lab.t >= 1.0:
				if lab_m.get("held_a_player", false):
					lab_m["result"] = "FAIL: a player was held"
				_lab.step = 1
				_lab.t = 0.0
		1:
			var gx := HX
			var wide := Vector3(gx, 0.3, GW * 0.5 + 0.7)
			var near_from := Vector3(gx - 6.0, 0.3, 0.0)
			var far_from := Vector3(gx - 12.0, 0.3, 0.0)
			var nd: Vector3 = (wide - near_from).normalized()
			var fd: Vector3 = (wide - far_from).normalized()
			lab_m["assist_near_pulled"] = not _goal_assist(0, near_from, nd).is_equal_approx(nd)
			lab_m["assist_far_pulled"] = not _goal_assist(0, far_from, fd).is_equal_approx(fd)
			if not lab_m.assist_near_pulled or lab_m.assist_far_pulled:
				lab_m["result"] = "FAIL: goal assist range"
			_lab.step = 2
			_lab.t = 0.0
		2:
			if _lab.t < 0.05:
				_last_touch = 0
				_goal(0)
				_lab["fo"] = -1.0
			if _pause <= 0.0 and _lab.fo < 0.0:
				_lab.fo = _lab.t
				_lab["p0"] = host.global_position
				lab_m["frozen_at_faceoff"] = host.frozen
			if _lab.fo >= 0.0:
				game.inputs[1] = {"m": Vector2(1, 0), "a": Vector3(1, 0, 0), "b": 16}
				var since: float = _lab.t - _lab.fo
				var moved: float = Vector2(host.global_position.x - _lab.p0.x, host.global_position.z - _lab.p0.z).length()
				if since > FACEOFF_FREEZE - 0.2 and not _lab.has("moved_frozen"):
					_lab["moved_frozen"] = moved
					lab_m["moved_while_frozen_m"] = snappedf(moved, 0.01)
				if since > FACEOFF_FREEZE + 1.0:
					lab_m["moved_after_m"] = snappedf(moved, 0.01)
					if not lab_m.frozen_at_faceoff or float(_lab.moved_frozen) > 0.3 or moved < 1.5:
						lab_m["result"] = "FAIL: face-off freeze"
					_lab.step = 3
					_lab.t = 0.0
		3:
			team_plan[777] = 1
			lab_m["plan_team"] = int(spawn_data(777).get("team", -1))
			teams.erase(777)
			team_plan.erase(777)
			if lab_m.plan_team != 1:
				lab_m["result"] = "FAIL: the team plan wasn't used"
			var how: Array = META.card.how
			lab_m["card_goals"] = str(how[how.size() - 1]).contains("%d goals" % WIN_GOALS)
			if not lab_m.card_goals:
				lab_m["result"] = "FAIL: the card's goal count isn't WIN_GOALS"
			if not lab_m.has("result"):
				lab_m["result"] = "ok"
			_lab_done = true
			lab_report()
