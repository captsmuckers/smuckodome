extends "res://scripts/modes/mode.gd"
## Teams. BACKYARD PAINTBALL: Red vs Blue, best of 3 rounds, a cartoony third-person shooter.
## Your marker is always out (mode-side, no prop to hold): over-the-shoulder camera, a crosshair that
## blooms when you move or fire and turns red over an enemy. LMB / RT fires where the crosshair points,
## RMB / LT aims down sights (zoom, slower, tighter), R / X reloads, C / Ctrl / B crouches (tighter
## spread), crouch while sprinting slides, jump mid-slide dives. 100 paint "health", a few hits and you're
## out: up on the neighbours' deck you lob water balloons (they heal teammates and knock enemies flat).
## Paint health comes back after a few quiet seconds; the kiddie pool and sprinklers wash it off faster.
## Ammo: a magazine + reserve per weapon; refill reserve at your base bucket or a paint jug.
## Weapons (scripts/modes/paintball/guns.gd): MARKER (start), SLUGGER and SPLATTER from pickups / drops.
## Shots are hitscan, resolved on the server against where targets were when you saw them (rewind by
## your round trip, capped), drawn as fast paint tracers that splat on whatever they hit.
## Every round brings a PROBLEM (sprinklers, the dog, the leaf blower, the robo-mower, a storm, supply
## drops), and halfway through a second one joins in. Maps: scripts/modes/paintball/maps.gd.
## Client HUD: scripts/modes/paintball/pb_ui.gd. Bots: pb_bots.gd. Labs + screenshot poses: pb_lab.gd.

const Aim = preload("res://scripts/aim.gd")
const Guns = preload("res://scripts/modes/paintball/guns.gd")
const Maps = preload("res://scripts/modes/paintball/maps.gd")
const PbUI = preload("res://scripts/modes/paintball/pb_ui.gd")
const PbBots = preload("res://scripts/modes/paintball/pb_bots.gd")
const Bots = preload("res://scripts/bots.gd")
const PbLab = preload("res://scripts/modes/paintball/pb_lab.gd")
const Fx = preload("res://scripts/fx.gd")
const AudioS = preload("res://scripts/audio.gd")
## Sounds (docs/designs/sound_audit.md, pass 3): one fire sound per gun (index = the weapon number on the wire),
## heard by everyone else positionally from the tracer packet (once per shot, not per pellet) and by the shooter
## from the predicted shot. Private 2D cues: pnt_hit / pnt_head / pnt_confirm to the shooter (_c_hm, sent to
## them only), pnt_out to the one eliminated (_c_feed). Reloads: your own from your state (pnt_reload /
## pnt_reload_done), other players' at their body (from the 10 Hz state). Lab: paintball_sfx / paintball_sfx_net.
const FIRE_SFX := ["pnt_marker", "pnt_slugger", "pnt_splatter"]
const PlayerScript = preload("res://scripts/entities/player.gd")
const PbGrip = preload("res://scripts/modes/paintball/pb_grip.gd")
const Controls = preload("res://scripts/controls.gd")
const Rig = preload("res://scripts/camera_rig.gd")
const WF = preload("res://scripts/feel/weapon_feel.gd")         # shooter handling tables (recoil, classes, stages)
const Recoil = preload("res://scripts/feel/recoil.gd")
const Hitmarker = preload("res://scripts/feel/hitmarker.gd")
const LocalShot = preload("res://scripts/feel/local_shot.gd")

# The lobby's paint-marker toys (scripts/lobby/toys.gd) still use the old arcing blob aim below.
const SHOT_SPEED := 30.0
const SHOT_G := 6.0
const ELEV_BIAS := 22.0
const ASSIST_DEG := 9.0
const ASSIST_RANGE := 30.0

const ROUND_TIME := 90.0
const PAUSE_TIME := 4.0
const OUT_TO_DECK := 2.2
const REGEN_DELAY := 4.5        # seconds without a hit before paint health comes back...
const REGEN_RATE := 14.0        # ...at this many HP per second
const POOL_HEAL := 25.0         # HP per second in the kiddie pool
const WASH_HEAL := 30.0         # a sprinkler soak / a friendly water balloon
const ADS_SPEED: float = preload("res://scripts/feel/profiles.gd").MOVE.shooter.ads   # walk speed x while aiming down sights
const CROUCH_SPEED := 0.5
const SLIDE_TIME := 0.65
const SLIDE_CD := 0.9
const DIVE_CD := 1.4
const JUG_RESPAWN := 15.0
const WEAPON_RESPAWN := 20.0
const BIG_HEAD_TIME := 15.0
const BUTTONS_MINE := 2 | 4 | 8 | 32 | 64 | 128 | 256   # buttons this mode uses itself while your marker is out
const PROBLEMS := ["sprinklers", "dog", "blower", "mower", "storm", "supply"]
const PROBLEM_NAMES := {"sprinklers": "SPRINKLERS", "dog": "BISCUIT", "blower": "LEAF BLOWER", "mower": "ROBO-MOWER",
	"storm": "THUNDERSTORM", "supply": "SUPPLY DROPS"}
const CRATE_NAMES := {"slugger": "SLUGGER", "splatter": "SPLATTER", "bighead": "BIG HEAD", "jug": "PAINT"}
const CRATE_COLORS := {"slugger": Color(1.0, 0.8, 0.15), "splatter": Color(1.0, 0.35, 0.75), "bighead": Color(0.55, 0.95, 0.4), "jug": Color(0.9, 0.95, 1.0)}
## Biscuit plays fair: he leaves a player he robbed alone for a while, gives up long chases, and
## 4 paint hits or slaps send him inside for the rest of the round. He steals your RESERVE paint.
const TRAMP_V := 10.5           # m/s up off a trampoline (~5.6 m: the maps' cages are 40 m tall, see pb_map.cage)
# THUNDERSTORM (playtest 2026-11-29: "a yellow circle kept appearing under my feet ... 6 or 7 times in a row")
const BOLT_EVERY := [3.5, 5.5]  # seconds between strikes
const BOLT_AIMED := 0.35        # chance a strike is aimed near someone (else anywhere on the lawn)
const BOLT_WARN := 2.4          # seconds the ring shows before it strikes
const BOLT_R := 2.6             # ring radius (the strike reaches 2.8 m)
const BOLT_PLAYER_CD := 15.0    # a player is struck (or aimed at) at most once in this many seconds
const BOLT_SHOVE := 4.5         # a shove, never a knock-down
# Overtime: the clock ran out with both teams standing. Everyone's paint health drips away (no regen, no
# washing) until a team is wiped; after OT_MAX the team that dealt more damage this round takes it.
const OT_DRIP := 6.0            # HP per second
const OT_MAX := 20.0
const BALLOON_CD := 4.0         # hecklers: seconds after a throw before they can pick up another balloon
const BALLOON_REFILL := 3.0     # one balloon back on each deck's pile every this many seconds (pile of 5)
const BUCKET_RATE := 40.0       # reserve paint per second while you hold LMB on your base's paint bucket
const DOG_HITS := 4
const DOG_IMMUNE := 20.0
const DOG_CHASE_MAX := 6.0

# ------------------------------------------------------------------ map
var map = null                # scripts/modes/paintball/pb_map.gd
var map_id := ""
static var last_map := ""
var tab_board := true         # hud.gd: Tab shows our scoreboard, not the how-to-play card

# ------------------------------------------------------------------ server state
var points := [0, 0]
var round_n := 0
var round_t := 0.0
var _pause := 0.5
var _winner := -1
var _round_winner := -1
var contested := false
## pid -> {hp, w, mag, res, rl (reload seconds left, 0 = none), cd, bloom, bt (last shot clock), hurt
## (last hit clock), crouch, ads, slide (secs), slide_cd, dive_cd, sprint, regen}
var pl := {}
var out := {}
var _out_t := {}
var _prev_b := {}
var _hist := {}               # pid -> lag-comp history (guns.gd hist_push)
var _rng := RandomNumberGenerator.new()
var _roll: Array = []         # the shot being fired: [pid, its number (s.fired)] (seeds its spread, WF.shot_rng)
var dev_log: Array = []       # (labs) [pid, shot number, pellet, WF.dev_of offset] of the seeded shots
var _tr := PackedByteArray()  # this tick's tracers, sent once per tick
var _lab_rtt := {}            # labs: pid -> fake round trip (ms)
var lag_comp := true          # labs: off to show the miss
var problem_order: Array = []
var active: Array = []
var _hedges: Array = []
var _balloons: Array = []
var _pickups: Array = []      # [{kind: "jug" | weapon id, pos, ent, t (respawn timer)}]
var _sync_t := 0.0
var _board_dirty := true
var _clock := 0.0
# problem state
var _sprk_on := false
var _sprk_t := 0.0
var _sprk_phase := 0.0
var _soak := {}
var dog = null
var _dog_t := 0.0
var _dog_carry = null
var _dog_victim := 0
var _dog_target := Vector3.ZERO
var dog_hits := 0
var _dog_immune := {}
var _dog_chase := 0
var _dog_chase_t := 0.0
var dog_catchers := {}
var wind := Vector3.ZERO
var _wind_t := 6.0
var _wind_dir := 1.0
var _wind_warn := false
var mower = null
var _mow_lane := 0
var _mow_dir := 1.0
var _bolt_t := 4.0
var _bolts: Array = []
var _bolt_last := 0           # the player the last aimed strike went for
var _bolt_hit := {}           # pid -> clock of the last strike aimed at / landing on them
var bolt_log: Array = []      # labs: [clock, aimed pid (0 = random), [pids in reach]]
var _bounce := {}             # pid -> [bounce clock, until]: a trampoline bounce in the air (no knock-down)
var tramp_bounces := 0
var overtime := false
var _ot_t := 0.0
var _round_dmg := [0.0, 0.0]  # damage each team dealt this round (the overtime tie-break)
var _bal_cd := {}             # heckler pid -> clock they can pick up a balloon again
var _bal_held := {}           # heckler pid -> the balloon they hold
var _bal_t := [0.0, 0.0]      # per deck: time to the next balloon on the pile
var _fill_bots: Array = []    # bots that fill an empty team (a solo player gets a match)
var bucket_fills := 0         # labs: ticks someone refilled at a bucket
var _crate_t := 3.0
var _crates: Array = []
var head_t := [0.0, 0.0]
# stats / awards
var tags := {}                # peer -> hits landed on enemies
var outs_by := {}             # peer -> eliminations
var deaths := {}              # peer -> times eliminated
var dmg_by := {}              # peer -> damage dealt
var heads := {}               # peer -> headshots
var painted := {}             # peer -> hits taken
var ff := {}
var balloon_hits := {}
var dog_victims := {}
var survived := {}
var dives := {}
var shots_fired := 0
var hits_landed := 0
var reloads := 0
var big_heads := 0
var big_head_hits := 0
var balloon_splats := 0

# ------------------------------------------------------------------ client state (every peer)
var _st := {}                 # pid -> {hp, mag, res, w, fl, rl}
var _cl_wind := Vector3.ZERO
var _cl_rain := false
var _cl_sprk := -1.0
var _cl_heads := [false, false]
var board := {}               # pid -> [outs, deaths, hits, dmg, heads, team]
var feed: Array = []          # [clock, killer pid, victim pid, weapon idx, head, killer team, victim team]
var _head_s := {}
var _flying: Array = []       # tracers in flight
var _splats: Array = []
var _paint := {}
var _guns := {}               # eid -> [gun node, weapon id, pb_grip.gd modifier or null]
var _jets: Array = []
var _rain: CPUParticles3D = null
var _leaves: CPUParticles3D = null
var ui = null                 # pb_ui.gd (clients)
# own-player prediction (client): fire timing, recoil, the magazine the HUD shows
var pred_mag := -1
var _pred_cd := 0.0
var _pred_bloom := 0.0
var _pred_bt := -10.0
var _last_local_shot := -10.0
var _rec := 0.0
var _was_reloading := false
var _was_out := false
var _cl_rl := {}              # pid -> reloading in the last state (other players' reload sounds)
var lab_heard := {}           # paintball_sfx_net (server): the --join client's sound tally
var _lab_rep_t := 0.0
var _cl_t := 0.0
var pose := ""                # --pb-pose=... screenshots (pb_lab.gd)
var pose_b := 0               # buttons a pose holds down
var bot_mem := {}             # pid -> pb_bots.gd memory


func _init() -> void:
	title = "BACKYARD PAINTBALL"
	blurb = "LMB fire, RMB aim, R reload. 100 paint health.\nBest of 3. Every round, something goes wrong."
	move_profile = "shooter"   # crisp starts / stops, faces the aim, strafe / backpedal speeds (scripts/feel/profiles.gd)
	cam_dist = 4.4
	cam_pitch = -12.0
	kill_y = -8.0
	_rng.randomize()
	for arg in OS.get_cmdline_user_args():
		if str(arg).begins_with("--pb-pose="):
			pose = str(arg).substr(10)


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


func spawn_point(pid: int, idx: int) -> Vector3:
	return map.spawn_point(team_of(pid), idx) if map != null else Vector3(0, 1.5, 0)


## Team identity (scripts/ui/team_banner.gd): you start at your base; the camera turns toward the enemy's.
func home_dir(team: int, from: Vector3) -> Vector3:
	if map == null or team < 0 or team > 1:
		return Vector3.ZERO
	return (map.bases[1 - team] as Vector3) - from


func _deck_point(side: float) -> Vector3:
	return map.deck_point(side)


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server. MAP is the
## map vote (scripts/map_vote.gd).
static func settings() -> Array:
	return [
		{"use": "map"},
		{"use": "rounds"},
		{"id": "round_time", "label": "ROUND TIME", "default": 0, "choices": [[0, "MAP'S OWN"], [60, "1:00"], [90, "1:30"], [120, "2:00"]],
			"help": "Each round's clock. MAP'S OWN: bigger maps run longer (80-120 s)."},
		{"use": "bots"},
	]


## Round wins that take the match (pre-match ROUNDS: best of 1 / 3 / 5).
func wins_needed() -> int:
	return (int(setting("rounds")) + 1) / 2


# ------------------------------------------------------------------ the map (server picks, every peer builds)

func build_static() -> void:
	if not game.is_server:
		return   # clients build when the server says which map (_c_map)
	# (game.replay_level: after a practice round the same map; the pre-game map vote's winner; the host's default map)
	var id: String = game.replay_level if Maps.MAPS.has(game.replay_level) else Maps.pick(Net.players.size())
	if id == game.replay_level and (Maps.played.is_empty() or Maps.played.back() != id):
		Maps._played(id)
	last_map = id
	_set_map(id)
	for pid in Net.audience():
		if pid != 1 and multiplayer.get_peers().has(pid):   # (not labs' stand-ins)
			rpc_id(pid, "_c_map", id)


func level_key() -> String:
	return map_id


func _set_map(id: String) -> void:
	map_id = id
	map = Maps.make(id)
	Net.log_line("Paintball map: %s" % id)   # (scripts/map_vote_lab.gd reads it from each client's log)
	kill_y = map.kill_y
	map.build(self)
	_build_buckets()
	if Net.lab.begins_with("paintball_gunfeel") and not has_node("PbFeelLab"):   # (the gun-feel lab: on both peers, its RPCs line up)
		var fl: Node = load("res://scripts/modes/paintball/pb_feel_lab.gd").new()
		fl.name = "PbFeelLab"
		fl.m = self
		add_child(fl)
	if not Net.dedicated:
		_build_client_fx()
		ui = PbUI.new()
		ui.m = self
		add_child(ui)


## Labs: the host's scripted input goes in before the world buttons read it (the host's own screen writes
## its idle input in between physics ticks; pb_lab.gd keeps the last scripted one).
func wb_pre(dt: float, playing: bool) -> void:
	if Net.lab.begins_with("paintball") and lab_m.has("_inp"):
		game.inputs[1] = (lab_m["_inp"] as Dictionary).duplicate()
	super.wb_pre(dt, playing)


## The base PAINT BUCKETS (no refill zone: pads are out, the owner 2026-11-29): aim at your team's bucket
## and hold LMB to dunk your marker, BUCKET_RATE reserve paint a second (scripts/world_buttons.gd: while you
## aim at it the click doesn't fire). An LED on its side shows your own reserve.
func _build_buckets() -> void:
	for t in 2:
		if t >= map.buckets.size():
			continue
		var bk: Vector3 = map.buckets[t]
		var to_base: Vector3 = map.bases[t] - bk
		to_base.y = 0.0
		var n := to_base.normalized() if to_base.length() > 0.1 else Vector3(1 if t == 0 else -1, 0, 0)
		buttons.add(self, "bucket%d" % t, self, WorldButtons.face(bk + Vector3(0, 0.66, 0), Vector3.UP, n),
			{"label": "PAINT BUCKET", "team": t, "hold": true, "round": true, "size": Vector3(0.52, 0.05, 0.52),
			"color": TEAM_COLORS[t].lightened(0.15), "led": "bucket%d" % t})
		buttons.led(self, "bucket%d" % t, self, WorldButtons.face(bk + n * 0.37 + Vector3(0, 0.38, 0), n, Vector3.UP),
			{"size": Vector2(0.42, 0.14), "text": ""})


func on_button(_pid: int, _bid: String) -> void:
	pass   # (the hold does the work: on_hold)


func button_enabled(pid: int, bid: String) -> bool:
	if not bid.begins_with("bucket") or out.get(pid, false) or not pl.has(pid):
		return false
	var s: Dictionary = pl[pid]
	return int(s.res) < int(Guns.w(s.w).reserve)


func button_refused(pid: int, bid: String, why: String) -> void:
	if why == "disabled" and pl.has(pid) and not out.get(pid, false):
		buttons.flash(pid, "m", bid, "FULL", 1.0, Color(0.5, 1.0, 0.5))


func on_hold(pid: int, bid: String, dt: float) -> void:
	if not bid.begins_with("bucket") or out.get(pid, false) or not pl.has(pid):
		return
	var s: Dictionary = pl[pid]
	var wd := Guns.w(s.w)
	if int(s.res) >= int(wd.reserve):
		return
	s.rf = float(s.rf) + BUCKET_RATE * dt
	if s.rf >= 1.0:
		var add := int(s.rf)
		s.rf = float(s.rf) - add
		s.res = mini(int(wd.reserve), int(s.res) + add)
	bucket_fills += 1


## Client: the bucket LED shows MY reserve paint (green when full), on my own team's bucket only.
func led_text(lid: String):
	if not lid.begins_with("bucket"):
		return null
	var me = _me()
	var st: Dictionary = _st.get(Net.my_id(), {})
	if me == null or st.is_empty() or str(me.team) != lid.substr(6) or (int(st.fl) & 1):
		return ["", Color.WHITE]
	var wd := Guns.w(Guns.IDS[int(st.w)])
	var full: bool = int(st.res) >= int(wd.reserve)
	return ["%d/%d" % [int(st.res), int(wd.reserve)], Color(0.5, 1.0, 0.5) if full else Color(1.0, 0.72, 0.25)]


@rpc("authority", "call_remote", "reliable")
func _c_map(id: String) -> void:
	if map == null:
		_set_map(id)


func on_spectator_joined(pid: int) -> void:
	rpc_id(pid, "_c_map", map_id)


# ------------------------------------------------------------------ rounds (server)

func server_start() -> void:
	problem_order = PROBLEMS.duplicate()
	problem_order.shuffle()
	if Net.lab.begins_with("paintball"):
		problem_order = PROBLEMS.duplicate()   # lab runs every problem in a fixed order
		if Net.lab == "paintball_bighead":
			problem_order = ["supply", "sprinklers", "dog", "storm"]
		if Net.lab == "paintball_dog":
			problem_order = ["dog", "dog", "dog", "dog"]
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--pb-problems="):   # testing: force the rotation, e.g. --pb-problems=mower,storm
			problem_order = Array(arg.substr(14).split(","))
	problem_order = problem_order.filter(func(pr): return map.supports(pr))
	if problem_order.is_empty():
		problem_order = ["supply"]
	_respawn_hedges()
	map.props(self)
	for pos in map.jugs:
		_pickups.append({"kind": "jug", "pos": pos, "ent": null, "t": 0.0})
	for wp in map.weapons:
		_pickups.append({"kind": str(wp[1]), "pos": wp[0], "ent": null, "t": 0.0})


func _respawn_hedges() -> void:
	if _hedges.is_empty():
		_hedges.resize(map.hedges.size())
	for i in map.hedges.size():
		var h = _hedges[i]
		if h != null and is_instance_valid(h):
			continue
		var c: Vector3 = map.hedges[i][0]
		var sz: Vector3 = map.hedges[i][1]
		var top := Vector3(sz.x + 0.1, 0.25, sz.z + 0.1)
		_hedges[i] = game.spawn("prop", c + Vector3(0, sz.y * 0.5, 0), {"parts": [
			{"size": sz, "color": Color(0.16, 0.4, 0.17)},
			{"size": top, "offset": Vector3(0, sz.y * 0.5 - 0.05, 0), "color": Color(0.24, 0.52, 0.22), "nocol": true},
			{"size": Vector3(sz.x * 0.6, 0.2, sz.z + 0.12), "offset": Vector3(sz.x * 0.1, -0.1, 0), "color": Color(0.2, 0.47, 0.2), "nocol": true},
		], "frozen": true, "nograb": true, "fragility": 0.0, "mass": 200.0})


## A fresh loadout: full paint health, the starting marker, full paint.
func _fresh(pid: int) -> Dictionary:
	var d := Guns.w("marker")
	var s := {"hp": float(Guns.HP), "w": "marker", "mag": int(d.mag), "res": int(d.reserve), "rl": 0.0, "cd": 0.0, "bloom": 0.0,
		"bt": -10.0, "hurt": -10.0, "crouch": false, "ads": false, "slide": 0.0, "slide_cd": 0.0, "dive_cd": 0.0, "sprint": false,
		"regen": false, "rf": 0.0,
		"fired": int((pl.get(pid, {}) as Dictionary).get("fired", 0))}   # (the shot count goes on: the client's never resets)
	pl[pid] = s
	return s


func _ps(pid: int) -> Dictionary:
	return pl[pid] if pl.has(pid) else _fresh(pid)


func _start_round() -> void:
	round_n += 1
	round_t = 0.0
	_round_winner = -1
	_stop_problems()
	active = [problem_order[(round_n - 1) % problem_order.size()]]
	out.clear()
	overtime = false
	_ot_t = 0.0
	_round_dmg = [0.0, 0.0]
	head_t = [0.0, 0.0]
	_out_t.clear()
	_soak.clear()
	_respawn_hedges()
	_send_all("_c_clear", [])
	_fill_teams()
	var n := [0, 0]
	for p in players():
		var t := team_of(p.peer_id)
		p.team = t
		n[t] += 1
		p.eliminated = false
		_fresh(p.peer_id)
		respawn(p, spawn_point(p.peer_id, n[t] - 1))
		p.facing = Vector3(1 if t == 0 else -1, 0, 0)
		_hist.erase(p.peer_id)
	contested = n[0] > 0 and n[1] > 0
	_board_dirty = true
	game.announce(("%s\nROUND 1" % map.name) if round_n == 1 else "ROUND %d" % round_n, true)


## Everyone on one team (a solo player, or the rest left): bots fill the empty team, as many as the other
## team has people (up to 3), so the match is a match and not a draw (review 3.9 S2). Gone again as soon
## as both teams have people. Labs bring their own teams.
func _fill_teams() -> void:
	if (Net.lab != "" and Net.lab != "paintball_fill" and not Bots.lab_fill()) or pose != "":
		return   # (labs bring their own teams; paintball_fill tests this)
	if not Bots.on():
		return   # BOTS OFF (the yard's BOTS box, scripts/bots.gd)
	var humans := [0, 0]
	for p in players():
		if not _fill_bots.has(p):
			humans[team_of(p.peer_id)] += 1
	var need := [0, 0]
	for t in 2:
		if humans[t] == 0 and humans[1 - t] > 0:
			need[t] = clampi(humans[1 - t], 1, 3)
	for b in _fill_bots.duplicate():
		if not is_instance_valid(b):
			_fill_bots.erase(b)
			continue
		if need[b.team] > 0:
			need[b.team] -= 1
			continue
		_fill_bots.erase(b)   # not needed any more
		teams.erase(b.peer_id)
		pl.erase(b.peer_id)
		bot_mem.erase(b.peer_id)
		game.inputs.erase(b.peer_id)
		game.despawn(b.eid)
	for t in 2:
		for k in need[t]:
			var pid := 950
			while game.players_by_peer.has(pid) or teams.has(pid):
				pid += 1
			teams[pid] = t
			var nm: String = ["Gary Next Door", "Mrs. Henderson", "Coach Dave", "Little Timmy"][(pid - 950) % 4]
			var b = game.spawn("player", spawn_point(pid, k), {"peer": pid, "name": nm, "color": Color.from_hsv(randf(), 0.5, 0.9), "team": t, "hat": TEAM_COLORS[t]})
			_fresh(pid)
			_fill_bots.append(b)
			Net.log_line("Paintball: a bot fills %s (%s)" % [TEAM_NAMES[t], nm])


func _end_round(t: int, why: String) -> void:
	_round_winner = t
	overtime = false
	_pause = PAUSE_TIME
	_stop_problems()
	for p in players():
		if not out.get(p.peer_id, false):
			survived[p.peer_id] = survived.get(p.peer_id, 0) + 1
	if t >= 0:
		points[t] += 1
	var need := wins_needed()
	if points[0] >= need or points[1] >= need:
		_winner = 0 if points[0] > points[1] else 1
	elif round_n >= need * 2 + 1:   # (draws: best of 3 stops after 5 rounds, as before)
		_winner = 2 if points[0] == points[1] else (0 if points[0] > points[1] else 1)
	Net.log_line("Paintball round %d: %s (%s)" % [round_n, TEAM_NAMES[t] if t >= 0 else "draw", why])
	_board_dirty = true
	if Net.lab.begins_with("paintball"):
		lab_m["rounds"] = lab_m.get("rounds", []) + [t]


func alive_of(t: int) -> int:
	var n := 0
	for p in team_players(t):
		if not out.get(p.peer_id, false):
			n += 1
	return n


## The map's round length (bigger maps run longer); labs: short rounds, a bit longer on bigger maps.
func round_time() -> float:
	var rt: float = map.round_time if map != null else ROUND_TIME
	if int(setting("round_time")) > 0:   # (pre-match ROUND TIME; MAP'S OWN = 0)
		return float(setting("round_time"))
	if Net.lab.begins_with("paintball_map_"):
		return rt * 0.5
	return rt if not Net.lab.begins_with("paintball") else 35.0


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	PbLab.tick(self, dt)
	for b in _fill_bots:
		if is_instance_valid(b):
			game.inputs[b.peer_id] = PbBots.think(self, b, dt)
	_record_history()
	_tick_balloons(dt)
	_tick_pickups(dt)
	_tick_players(dt)
	_tick_tramps()   # (always: between rounds and in the mechanic labs too)
	_flush_tracers()
	_sync_t -= dt
	if _sync_t <= 0.0:
		_sync_t = 0.1
		_sync()
	if _pause > 0.0:
		_pause -= dt
		if _pause <= 0.0 and _winner < 0:
			_start_round()
		return
	if _winner >= 0:
		return
	round_t += dt
	for t in 2:
		if head_t[t] > 0.0:
			head_t[t] = maxf(0.0, head_t[t] - dt)
	var rt := round_time()
	if PbLab.quiet():
		return   # mechanic labs: no problems, no round end (pb_lab.gd)
	var first_at := 8.0 if not Net.lab.begins_with("paintball") else 2.0
	var second_at := 45.0 if not Net.lab.begins_with("paintball") else 10.0
	if round_t - dt < first_at and round_t >= first_at:
		_begin_problem(active[0])
	if round_t - dt < second_at and round_t >= second_at and problem_order.size() > 1:
		var nxt: String = problem_order[(round_n + 2) % problem_order.size()]
		if nxt == active[0]:
			nxt = problem_order[(round_n + 3) % problem_order.size()]
		if nxt != active[0]:
			active.append(nxt)
			_begin_problem(nxt)
	for pr in active:
		if round_t >= first_at and (pr == active[0] or round_t >= second_at):
			_tick_problem(pr, dt)
	if contested:
		var a0 := alive_of(0)
		var a1 := alive_of(1)
		if a0 == 0 and a1 == 0:
			# Both wiped on the same tick (the overtime drip, a trade): more damage dealt this round takes it.
			var dw := -1 if absf(_round_dmg[0] - _round_dmg[1]) < 1.0 else (0 if _round_dmg[0] > _round_dmg[1] else 1)
			_end_round(dw, "everyone got painted")
		elif a0 == 0:
			_end_round(1, "RED wiped out")
		elif a1 == 0:
			_end_round(0, "BLUE wiped out")
		elif round_t >= rt and not overtime:
			overtime = true   # both teams still standing: OVERTIME (review 3.9 S6: no win for hiding at base)
			_ot_t = 0.0
			game.announce("OVERTIME", true)
			Net.log_line("Paintball round %d: overtime" % round_n)
		elif overtime:
			_ot_t += dt
			for p in players():
				if not out.get(p.peer_id, false):
					var ps: Dictionary = _ps(p.peer_id)
					ps.hp = float(ps.hp) - OT_DRIP * dt
					ps.hurt = _clock   # (no regen in overtime)
					if float(ps.hp) <= 0.0:
						_eliminate(p, 0, false)
			if _ot_t >= OT_MAX:
				# Still both standing: the team that dealt more damage this round, then more paint health left.
				var h := [0.0, 0.0]
				for p in players():
					if not out.get(p.peer_id, false):
						h[p.team] += float(_ps(p.peer_id).hp)
				var w := 0 if _round_dmg[0] > _round_dmg[1] else 1
				if absf(_round_dmg[0] - _round_dmg[1]) < 1.0:
					w = -1 if absf(h[0] - h[1]) < 1.0 else (0 if h[0] > h[1] else 1)
				_end_round(w, "overtime: more damage dealt")
	elif not team_players(0).is_empty() and not team_players(1).is_empty():
		round_n -= 1   # people joined a round that had nobody to fight: start it properly
		_start_round()
	elif round_t >= rt:
		_end_round(-1, "nobody to fight")
		_winner = 2   # nobody on the other team: one practice round is enough


func _record_history() -> void:
	for p in players():
		var h: Array = _hist.get(p.peer_id, [])
		var s: Dictionary = _ps(p.peer_id)
		Guns.hist_push(h, _clock, p.global_position, p.global_basis.y, bool(s.crouch) or float(s.slide) > 0.0)
		_hist[p.peer_id] = h


# ------------------------------------------------------------------ players: movement, ammo, health

func _tick_players(dt: float) -> void:
	if _wbtn != null:
		_wbtn.filter(game.inputs)   # (bot and lab inputs written this tick: a click on the bucket is the bucket's)
	for p in players():
		var pid: int = p.peer_id
		var s: Dictionary = _ps(pid)
		var inp: Dictionary = game.inputs.get(pid, {})
		var b: int = int(inp.get("b", 0))
		var pressed: int = b & ~int(_prev_b.get(pid, 0))
		var released: int = int(_prev_b.get(pid, 0)) & ~b
		_prev_b[pid] = b
		if (released & 2) and not out.get(pid, false):
			_tell_count(p, s, 0)   # (the trigger came up: the shooter's client checks its shot count)
		if out.get(pid, false):
			p.face_aim = false   # (button_mask: _tick_balloons, the throw cooldown)
			if p.mods.has("speed") or p.mods.has("grip"):
				p.mods = {}
			if _out_t.has(pid):
				_out_t[pid] -= dt
				if _out_t[pid] <= 0.0:
					_out_t.erase(pid)
					respawn(p, _deck_point(-1.0 if p.global_position.z < 0 else 1.0))
			continue
		p.button_mask = ~BUTTONS_MINE
		p.face_aim = p.knocked <= 0.0
		var wd := Guns.w(s.w)
		s.cd = maxf(-dt, float(s.cd) - dt)   # (may dip below 0 by a tick: the fire rate doesn't round down to ticks)
		s.slide_cd = maxf(0.0, float(s.slide_cd) - dt)
		s.dive_cd = maxf(0.0, float(s.dive_cd) - dt)
		var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
		var mv: Vector2 = inp.get("m", Vector2.ZERO)
		s.ads = (b & (4 | 64)) != 0 and p.knocked <= 0.0
		# (game feel 2026-12-07, weapon_feel.gd: the sights blend in over the class's ads_in, out over ads_out; the
		# input buffer keeps an early trigger / reload press for BUFFER_T; firing ends a sprint, and the first
		# shot after one waits for the marker to come up: the class's "raise")
		s.ads_k = WF.ads_step(float(s.get("ads_k", 0.0)), s.ads, WF.PAINTBALL, s.w, dt)
		var buf: Dictionary = s.get_or_add("buf", {})
		if pressed & 2:
			WF.buf_press(buf, "fire", _clock)
		if pressed & 128:
			WF.buf_press(buf, "reload", _clock)
		if b & 2:
			s.nosprint = _clock + 0.35
		var crouch_held := (b & 256) != 0
		var was_run: bool = bool(s.get("run", false))
		s.sprint = (b & 16) != 0 and mv.length() > 0.3 and not s.ads and not crouch_held and _clock >= float(s.get("nosprint", -9.0))
		if was_run and not s.sprint:
			s.raise = maxf(float(s.get("raise", 0.0)), float(WF.cls(WF.PAINTBALL, s.w).raise))
		elif s.sprint and not was_run and float(s.rl) > 0.0:
			s.rl = 0.0   # (a run cancels what's left of a reload: paint already in stays in)
		s.run = s.sprint
		s.raise = maxf(0.0, float(s.get("raise", 0.0)) - dt)
		# Slide: crouch while sprinting. Jump mid-slide: a dive (the old ragdoll dodge).
		if float(s.slide) > 0.0:
			s.slide = maxf(0.0, float(s.slide) - dt)
			if (pressed & 1) and float(s.dive_cd) <= 0.0:
				var d3: Vector3 = hv.normalized() if hv.length() > 1.0 else p.aim_flat
				p.apply_central_impulse((d3 * 6.0 + Vector3.UP * 3.0) * p.mass)
				p.angular_velocity += d3.cross(Vector3.DOWN) * 4.0
				p.knock(0.55)
				s.slide = 0.0
				s.dive_cd = DIVE_CD
				dives[pid] = dives.get(pid, 0) + 1
		elif (pressed & 256) and (b & 16) and hv.length() > 5.5 and float(s.slide_cd) <= 0.0 and p.knocked <= 0.0:
			s.slide = SLIDE_TIME
			s.slide_cd = SLIDE_CD
			p.apply_central_impulse(hv.normalized() * 3.5 * p.mass)
			dives[pid] = dives.get(pid, 0) + 1
		s.crouch = crouch_held or float(s.slide) > 0.0
		# Speed: aiming / crouching slow you down; firing or aiming cancels the sprint.
		var k := 1.0
		var fired_recently: bool = _clock - float(s.bt) < 0.3 or _clock < float(s.get("nosprint", -9.0))
		if float(s.slide) > 0.0:
			if float(p.mods.get("grip", 1.0)) != 0.1:
				p.mods = {"speed": 0.2, "grip": 0.1}
		else:
			if s.ads:
				k *= ADS_SPEED
			if crouch_held:
				k *= CROUCH_SPEED
			if (b & 16) and (s.ads or crouch_held or fired_recently):
				k /= float(p.prof().sprint)
				s.sprint = false
			if absf(k - 1.0) < 0.001:
				if p.mods.has("speed") or p.mods.has("grip"):
					p.mods = {}
			elif float(p.mods.get("speed", 1.0)) != k or p.mods.has("grip"):
				p.mods = {"speed": k}
		# Reload: R, or on its own when the magazine runs dry. Staged (weapon_feel.gd STAGES): the paint counts
		# when the hopper goes back on (the "in" share of the time); a run or a new weapon cancels the rest.
		if float(s.rl) > 0.0:
			s.rl = float(s.rl) - dt
			if not bool(s.get("rl_in_done", true)) and float(wd.reload) - float(s.rl) >= float(s.get("rl_in", 0.0)):
				s.rl_in_done = true
				var need: int = int(wd.mag) - int(s.mag)
				var take: int = mini(need, int(s.res))
				s.mag = int(s.mag) + take
				s.res = int(s.res) - take
			if s.rl <= 0.0:
				s.rl = 0.0
		elif int(s.res) > 0 and int(s.mag) < int(wd.mag) and (WF.buf_want(buf, "reload", _clock) or int(s.mag) == 0):
			WF.buf_take(buf, "reload")
			s.rl = float(wd.reload)
			s.rl_in = float(WF.reload_plan(WF.PAINTBALL, s.w, float(wd.reload))["in"])
			s.rl_in_done = false
			reloads += 1
		# Fire: hold LMB / RT (a tap a moment early is buffered).
		var fresh: bool = WF.buf_want(buf, "fire", _clock)
		if ((b & 2) or fresh) and float(s.cd) <= 0.0 and float(s.get("raise", 0.0)) <= 0.0:
			if float(s.rl) <= 0.0 and p.knocked <= 0.0 and p.vehicle == null and int(s.mag) > 0:
				WF.buf_take(buf, "fire")
				_fire(p, s, wd)
			elif fresh:
				WF.buf_take(buf, "fire")
				_tell_count(p, s, 2 if float(s.rl) > 0.0 else (1 if p.knocked > 0.0 else 4))
		# Bloom decays once you let off.
		if _clock - float(s.bt) > Guns.BLOOM_HOLD:
			s.bloom = maxf(0.0, float(s.bloom) - Guns.BLOOM_DECAY * dt)
		# Paint health comes back after a quiet moment.
		s.regen = false
		if float(s.hp) < Guns.HP and _clock - float(s.hurt) > REGEN_DELAY:
			s.hp = minf(float(Guns.HP), float(s.hp) + REGEN_RATE * dt)
			s.regen = true
		# (Reserve paint: hold LMB on your base's paint bucket, on_hold below; a paint jug.)
		# Kiddie pool: washes paint off (heals)
		if map.pool != Vector3.INF:
			var in_pool: bool = Vector2(p.global_position.x - map.pool.x, p.global_position.z - map.pool.z).length() < map.pool_r - 0.2 and p.global_position.y < 1.6
			if in_pool and float(s.hp) < Guns.HP:
				_heal(p, POOL_HEAL * dt, false)


## Trampolines (BOING). A bounce never knocks you down (playtest 2026-11-29: the sudden velocity change and
## the hard landing both tripped player.gd's "hit hard = knocked" check): while a bounce is in the air, and a
## moment after it lands, we keep the player's last_v in step with its velocity, so that check sees no jolt.
## (The mode ticks before the player bodies: game.gd is their ancestor.)
func _tick_tramps() -> void:
	for e in game.entities.values():
		if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
			continue
		for tp in map.tramps:
			var d := Vector2(e.global_position.x - tp.x, e.global_position.z - tp.z).length()
			var feet: float = e.global_position.y - (0.85 if e.has_meta("is_player") else 0.3)
			if d < map.tramp_r and feet > map.tramp_top - 0.15 and feet < map.tramp_top + 0.35 and e.linear_velocity.y < 1.0:
				e.linear_velocity.y = TRAMP_V
				if e.has_meta("is_player"):
					e.last_v = e.linear_velocity
					_bounce[e.peer_id] = [_clock, _clock + 0.4]
					tramp_bounces += 1
					game.fx("poof", e.global_position + Vector3.DOWN * 0.8, 0.4)
	_tick_bounce()


func _tick_bounce() -> void:
	for pid in _bounce.keys():
		var p = game.players_by_peer.get(pid)
		var bt: Array = _bounce[pid]
		if p == null or not is_instance_valid(p) or _clock > float(bt[0]) + 6.0:
			_bounce.erase(pid)
			continue
		p.last_v = p.linear_velocity
		if absf(p.linear_velocity.y) > 0.6:
			bt[1] = maxf(float(bt[1]), _clock + 0.35)   # still in the air: keep it going
		elif _clock > float(bt[1]):
			_bounce.erase(pid)   # landed a moment ago: done


func _heal(p, amount: float, fx := true) -> void:
	var s: Dictionary = _ps(p.peer_id)
	if float(s.hp) >= Guns.HP or overtime:
		return
	s.hp = minf(float(Guns.HP), float(s.hp) + amount)
	if fx:
		_send_all("_c_wash", [p.eid])
		game.fx("splash", p.global_position + Vector3.UP * 0.3, 0.6)


# ------------------------------------------------------------------ shooting (server, hitscan + lag compensation)

func _muzzle(p) -> Vector3:
	var f: Vector3 = p.aim_flat
	return p.global_position + Vector3.UP * 0.35 + f * 0.45 + f.cross(Vector3.UP) * 0.28


func rtt_ms(pid: int) -> float:
	if _lab_rtt.has(pid):
		return float(_lab_rtt[pid])
	if pid == 1 or not Net.players.has(pid):
		return 0.0
	var mp = multiplayer.multiplayer_peer
	if mp is ENetMultiplayerPeer:
		var pp: ENetPacketPeer = mp.get_peer(pid)
		if pp != null:
			return float(pp.get_statistic(ENetPacketPeer.PEER_ROUND_TRIP_TIME))
	return 0.0


func _player_rids() -> Array:
	var r: Array = []
	for q in players():
		r.append(q.get_rid())
	return r


## One trigger pull: damage per body (pellets add up), then one hit marker for the shooter.
func _fire(p, s: Dictionary, wd: Dictionary) -> void:
	var pid: int = p.peer_id
	s.cd = float(s.cd) + float(wd.cd)
	s.mag = int(s.mag) - 1
	s.fired = int(s.get("fired", 0)) + 1
	var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
	var spread_deg := Guns.spread(s.w, float(s.get("ads_k", 1.0 if s.ads else 0.0)), bool(s.crouch), hv.length(), absf(p.linear_velocity.y) > 2.5, bool(s.sprint), float(s.bloom))
	s.bloom = minf(float(wd.bloom_max), float(s.bloom) + float(wd.bloom))
	s.bt = _clock
	shots_fired += 1
	_roll = [pid, int(s.fired)]
	var res := shoot(p, spread_deg, wd, _clock - (Guns.rewind_for(rtt_ms(pid)) if lag_comp else 0.0))
	_roll = []
	p.apply_central_impulse(-p.aim_flat * float(wd.push) * 4.0)
	var total := 0.0
	var kill := false
	var head := false
	var at := Vector3.ZERO
	for q in res.keys():
		var r: Dictionary = res[q]
		if not is_instance_valid(q) or out.get(q.peer_id, false):
			continue
		if q.team == p.team:
			q.apply_central_impulse(r.dir * 30.0)
			ff[pid] = ff.get(pid, 0) + 1
			continue
		var dmg: float = r.dmg
		total += dmg
		head = head or r.head
		at = r.p
		_damage(q, p, dmg, r.dir, r.head, wd)
		kill = kill or out.get(q.peer_id, false)
	if total > 0.0:
		_hit_mark(pid, int(round(total)), head, kill, at)


## What paint hits along a -> b: layer 1 only (the world: walls, props, and models' exact colliders from
## model_hull.gd, which match what you see: scripts/hitbox_audit.gd checks every map). Players are tested
## separately (capsules, Guns.capsule_hit; `exclude` = their bodies). Player-only walls (layer 2: the arena
## cage, deck barriers, the smooth hulls round cars), world-button picks (layer 23) and Area3D triggers
## don't stop paint. The hitbox lab (pb_lab.gd paintball_hitbox_culdesac) fires through this.
const PAINT_MASK := 1


static func paint_ray(space: PhysicsDirectSpaceState3D, a: Vector3, b: Vector3, exclude: Array) -> Dictionary:
	var q := PhysicsRayQueryParameters3D.create(a, b)
	q.exclude = exclude
	q.collision_mask = PAINT_MASK
	return space.intersect_ray(q)


## Resolve the pellets of one shot, with the other bodies where they were at server time `t_at`.
## Every pellet goes down the camera ray (with spread) to what the crosshair points at, then from the
## marker to that point; the nearest body on the way takes the paint. Returns {victim: {dmg, head, p,
## dir}} and queues a tracer per pellet. Public for the labs.
func shoot(p, spread_deg: float, wd: Dictionary, t_at: float) -> Dictionary:
	var space := get_world_3d().direct_space_state
	var rids := _player_rids()
	# This tick's camera and aim (player.gd copies them from the input after us)
	var inp: Dictionary = game.inputs.get(p.peer_id, {})
	var cam: Vector3 = p.global_position + Vector3.UP * 0.55
	if inp.get("o") is Vector3 and (inp["o"] as Vector3).is_finite() and (inp["o"] as Vector3).distance_to(p.global_position) <= PlayerScript.CAM_ORIGIN_MAX:
		cam = inp["o"]
	var aim: Vector3 = inp["a"] if inp.get("a") is Vector3 and (inp["a"] as Vector3).length() > 0.1 else p.aim
	aim = aim.normalized() if aim.length() > 0.1 else p.aim_flat
	var af := Vector3(aim.x, 0, aim.z)
	var muzzle: Vector3 = p.global_position + Vector3.UP * 0.35
	if af.length() > 0.05:
		af = af.normalized()
		muzzle += af * 0.45 + af.cross(Vector3.UP) * 0.28
	var bodies: Array = []
	for q in players():
		if q == p or out.get(q.peer_id, false):
			continue
		var smp := Guns.hist_at(_hist.get(q.peer_id, []), t_at)
		if smp.is_empty():
			smp = [q.global_position, q.global_basis.y, false]
		bodies.append([q, smp[0], smp[1], smp[2], q.team >= 0 and q.team < 2 and head_t[q.team] > 0.0])
	var out_res := {}
	var rng_range: float = wd.range
	var wname := _wname(p)
	var seeded := not _roll.is_empty() and int(_roll[0]) == int(p.peer_id)
	for k in int(wd.pellets):
		# (the shot's own seeded roll: the shooter's client draws its ball down the same line, _pb_shoot)
		var d := Guns.cone(aim, spread_deg, WF.shot_rng(int(_roll[0]), int(_roll[1]), k) if seeded else _rng)
		if Net.lab != "" and seeded:
			dev_log.append([int(p.peer_id), int(_roll[1]), k, WF.dev_of(aim, d)])
			if dev_log.size() > 256:
				dev_log.pop_front()
		if wind != Vector3.ZERO:
			d = (d + wind * 0.004).normalized()   # the leaf blower makes paint drift
		# 1) the camera ray: what's under the crosshair (skip anything between the camera and you)
		var skip := maxf(0.0, (p.global_position - cam).dot(d) - 0.6)
		var c0 := cam + d * skip
		var c1 := cam + d * rng_range
		var wh := paint_ray(space, c0, c1, rids)
		var target: Vector3 = wh["position"] if not wh.is_empty() else c1
		var best_t := 1.0 if wh.is_empty() else c0.distance_to(target) / c0.distance_to(c1)
		var on_body := false
		for bd in bodies:
			var h := Guns.capsule_hit(c0, c1, bd[1], bd[2], bd[3], bd[4])
			if not h.is_empty() and float(h.t) < best_t:
				best_t = h.t
				target = h.p
				on_body = true
		# 2) from the marker to that point: cover right in front of you still blocks it
		var dir := (target - muzzle).normalized()
		var end := target + dir * 0.3
		var wh2 := paint_ray(space, muzzle, end, rids)
		var hit_pos: Vector3 = wh2["position"] if not wh2.is_empty() else target
		var normal: Vector3 = wh2["normal"] if not wh2.is_empty() else (wh.get("normal", Vector3.ZERO) if not wh.is_empty() else Vector3.ZERO)
		var seg_end: Vector3 = hit_pos if not wh2.is_empty() else end
		var victim = null
		var vt := 2.0
		var vhead := false
		var vp := Vector3.ZERO
		for bd in bodies:
			var h := Guns.capsule_hit(muzzle, seg_end, bd[1], bd[2], bd[3], bd[4])
			if not h.is_empty() and float(h.t) < vt:
				vt = h.t
				victim = bd[0]
				vhead = h.head
				vp = h.p
		var coll = null
		if victim != null:
			hit_pos = vp
			normal = -dir
		elif not wh2.is_empty():
			coll = wh2["collider"]
		elif not wh.is_empty() and not on_body:
			coll = wh["collider"]
		var eid := 0
		if victim != null:
			eid = victim.eid
			var dmg := Guns.damage(wname, muzzle.distance_to(hit_pos), vhead)
			var r: Dictionary = out_res.get(victim, {"dmg": 0.0, "head": false, "p": hit_pos, "dir": dir})
			r.dmg = float(r.dmg) + dmg
			r.head = bool(r.head) or vhead
			out_res[victim] = r
			if vhead and victim.team >= 0 and victim.team < 2 and head_t[victim.team] > 0.0:
				big_head_hits += 1
		elif coll != null:
			if coll is RigidBody3D and coll.get("eid") != null:
				if coll == dog and is_instance_valid(dog):
					_dog_hit(p.peer_id, "paint")
				elif not coll.freeze:
					coll.apply_impulse(dir * float(wd.push) * 1.5, hit_pos - coll.global_position)
				if is_instance_valid(coll) and not coll.has_meta("is_player"):
					eid = coll.eid
		var local := Vector3.ZERO
		if eid != 0:
			var ent = game.entities.get(eid)
			if ent != null and is_instance_valid(ent):
				local = ent.to_local(hit_pos)
			else:
				eid = 0
		if Net.lab != "" and lab_m.get("_ends") is Array:
			(lab_m["_ends"] as Array).append(hit_pos)
		_queue_tracer(muzzle, hit_pos, normal, p.team, Guns.IDS.find(wname), p.eid, eid, local, victim != null and vhead, wh.is_empty() and wh2.is_empty() and victim == null)
	return out_res


func _wname(p) -> String:
	return str(_ps(p.peer_id).w)


func _damage(q, by, dmg: float, dir: Vector3, head: bool, wd: Dictionary) -> void:
	var qs: Dictionary = _ps(q.peer_id)
	var bpid: int = by.peer_id if by != null else 0
	qs.hp = float(qs.hp) - dmg
	qs.hurt = _clock
	painted[q.peer_id] = painted.get(q.peer_id, 0) + 1
	tags[bpid] = tags.get(bpid, 0) + 1
	dmg_by[bpid] = float(dmg_by.get(bpid, 0.0)) + dmg
	if by != null and teams.has(bpid) and by.team != q.team:
		_round_dmg[teams[bpid]] += dmg
	if head:
		heads[bpid] = heads.get(bpid, 0) + 1
	hits_landed += 1
	var push := Vector3(dir.x, 0, dir.z).normalized()
	if by != null:
		_hurt_note(q.peer_id, by.global_position, int(round(dmg)))
	if float(qs.hp) <= 0.0:
		_eliminate(q, bpid, head)
	else:
		q.apply_central_impulse((push * float(wd.push) + Vector3.UP * 0.3) * q.mass * 0.25)
	_board_dirty = true


func _eliminate(q, by: int, head: bool) -> void:
	var pid: int = q.peer_id
	var qs: Dictionary = _ps(pid)
	qs.hp = 0.0
	qs.rl = 0.0
	out[pid] = true
	q.eliminated = true
	_out_t[pid] = OUT_TO_DECK
	var push := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
	var bp = game.players_by_peer.get(by)
	if bp != null and is_instance_valid(bp):
		push = Vector3(q.global_position.x - bp.global_position.x, 0, q.global_position.z - bp.global_position.z).normalized()
	q.apply_central_impulse((push * 6.0 + Vector3.UP * 5.0) * q.mass)
	q.angular_velocity += Vector3(randf_range(-6, 6), 0, randf_range(-6, 6))
	q.knock(2.0)
	q.mods = {}
	q.button_mask = -1
	q.face_aim = false
	if by != 0:
		outs_by[by] = outs_by.get(by, 0) + 1
	deaths[pid] = deaths.get(pid, 0) + 1
	var bw := Guns.IDS.find(str(_ps(by).w)) if by != 0 and pl.has(by) else 0
	_send_all("_c_feed", [by, pid, bw, head, teams.get(by, -1), teams.get(pid, -1)])
	net_bytes += 30
	_board_dirty = true


# ------------------------------------------------------------------ events to clients (compact)

## A tracer: 25 bytes (+6 when it hit an entity). from/to as half floats, normal as 3 bytes, flags (team,
## head, sky, on an entity, weapon), shooter eid, hit entity eid, and where on that entity.
func _queue_tracer(from: Vector3, to: Vector3, n: Vector3, team: int, widx: int, shooter_eid: int, hit_eid: int, local: Vector3, head: bool, sky: bool) -> void:
	var o := _tr.size()
	_tr.resize(o + (31 if hit_eid != 0 else 25))
	for i in 3:
		_tr.encode_half(o + i * 2, from[i])
		_tr.encode_half(o + 6 + i * 2, to[i])
		_tr.encode_s8(o + 12 + i, int(clampf(n[i], -1.0, 1.0) * 127.0))
	var fl := (1 if team == 1 else 0) | (2 if head else 0) | (4 if sky else 0) | (8 if hit_eid != 0 else 0) | (maxi(0, widx) << 4)
	_tr.encode_u8(o + 15, fl)
	_tr.encode_u32(o + 16, shooter_eid)
	_tr.encode_u32(o + 20, hit_eid)
	_tr.encode_u8(o + 24, 0)
	if hit_eid != 0:
		for i in 3:
			_tr.encode_half(o + 25 + i * 2, local[i])


func _flush_tracers() -> void:
	if _tr.is_empty():
		return
	var b := _tr
	_tr = PackedByteArray()
	_net_count(b.size())
	_send_all("_c_tr", [b])


## Tell a person's client how many shots it really got (why: 0 the trigger came up, 1 knocked, 2 reloading,
## 4 empty): it cuts a shot it drew that never happened (scripts/feel/local_shot.gd). Not bots.
var refusals := 0   # (labs)
func _tell_count(p, s: Dictionary, why: int) -> void:
	var pid: int = p.peer_id
	if not p.has_cam or (Net.is_bot(pid) if Net.is_peer(pid) else true):
		return
	if why != 0:
		if _clock - float(s.get("ref_t", -9.0)) < 0.15:
			return
		s.ref_t = _clock
		refusals += 1
	_send_to(pid, "_c_refuse", [why, int(s.mag), int(s.get("fired", 0)), int(s.res)])


func _hit_mark(pid: int, dmg: int, head: bool, kill: bool, at: Vector3) -> void:
	_send_to(pid, "_c_hm", [dmg, (1 if head else 0) | (2 if kill else 0), at])


func _hurt_note(pid: int, from: Vector3, dmg: int) -> void:
	_send_to(pid, "_c_hurt", [from, dmg])


## Server -> clients, 10 times a second: 10 bytes per player (+ 9 for the yard).
func _sync() -> void:
	var ps := players()
	var b := PackedByteArray()
	b.resize(9 + ps.size() * 11)
	var gf := (1 if map.ground != null and map.ground.get_meta("slippery", false) else 0) | (2 if _sprk_on else 0) | (4 if head_t[0] > 0.0 else 0) | (8 if head_t[1] > 0.0 else 0)
	b.encode_u8(0, gf)
	b.encode_half(1, wind.x)
	b.encode_half(3, wind.z)
	b.encode_half(5, _sprk_phase)
	b.encode_u16(7, ps.size())
	var o := 9
	for p in ps:
		var pid: int = p.peer_id
		var s: Dictionary = _ps(pid)
		var wd := Guns.w(s.w)
		b.encode_u32(o, pid)
		b.encode_u8(o + 4, clampi(int(ceil(float(s.hp))), 0, 255))
		b.encode_u8(o + 5, clampi(int(s.mag), 0, 255))
		b.encode_u8(o + 6, clampi(int(s.res), 0, 255))
		var fl := (1 if out.get(pid, false) else 0) | (2 if float(s.rl) > 0.0 else 0) | (4 if s.crouch else 0) | (8 if s.ads else 0) \
			| (16 if float(s.slide) > 0.0 else 0) | (32 if s.regen else 0)
		b.encode_u8(o + 7, fl)
		b.encode_u8(o + 8, maxi(0, Guns.IDS.find(str(s.w))))
		b.encode_u8(o + 9, clampi(int(255.0 * (1.0 - float(s.rl) / float(wd.reload))) if float(s.rl) > 0.0 else 0, 0, 255))
		b.encode_s8(o + 10, clampi(int(round(clampf(p.aim.y, -1.0, 1.0) * 127.0)), -127, 127))   # aim pitch (the marker's angle)
		o += 11
	_net_count(b.size())
	_send_all("_c_state", [b])
	if _board_dirty:
		_board_dirty = false
		var bb := PackedByteArray()
		bb.resize(ps.size() * 12)
		var k := 0
		for p in ps:
			var pid: int = p.peer_id
			bb.encode_u32(k, pid)
			bb.encode_u8(k + 4, mini(255, int(outs_by.get(pid, 0))))
			bb.encode_u8(k + 5, mini(255, int(deaths.get(pid, 0))))
			bb.encode_u16(k + 6, mini(65535, int(tags.get(pid, 0))))
			bb.encode_u16(k + 8, mini(65535, int(dmg_by.get(pid, 0.0))))
			bb.encode_u8(k + 10, mini(255, int(heads.get(pid, 0))))
			bb.encode_u8(k + 11, teams.get(pid, 0))
			k += 12
		_net_count(bb.size())
		_send_all("_c_board", [bb])


var net_bytes := 0            # labs: bytes of this mode's messages, per client (paintball_net)
func _net_count(payload: int) -> void:
	net_bytes += payload + 16   # + the RPC header and the PackedByteArray's Variant wrapper


## RPC to every connected client (and run it here when we draw).
func _send_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


func _send_to(pid: int, method: String, args: Array) -> void:
	if pid == Net.my_id() and not Net.dedicated:
		callv(method, args)
	elif Net.players.has(pid) and multiplayer.get_peers().has(pid):
		callv("rpc_id", [pid, method] + args)


# ------------------------------------------------------------------ pickups: paint jugs, weapons

func _tick_pickups(dt: float) -> void:
	for pk in _pickups:
		var e = pk.ent
		if e == null or not is_instance_valid(e):
			pk.t = float(pk.t) - dt
			if pk.t <= 0.0:
				pk.ent = _spawn_pickup(pk.kind, pk.pos)
			continue
		for p in players():
			if out.get(p.peer_id, false):
				continue
			if p.global_position.distance_to(e.global_position) < 1.4:
				if _take(p, pk.kind):
					game.despawn(e.eid)
					pk.ent = null
					pk.t = JUG_RESPAWN if pk.kind == "jug" else WEAPON_RESPAWN
					break
	# Loose jugs (Biscuit dropped one)
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("loose"):
			continue
		for p in players():
			if not out.get(p.peer_id, false) and p.global_position.distance_to(e.global_position) < 1.4 and _take(p, "jug"):
				game.despawn(e.eid)
				break


func _spawn_pickup(kind: String, pos: Vector3, frozen := true):
	var parts: Array
	if kind == "jug":
		parts = [{"shape": "cyl", "radius": 0.22, "height": 0.45, "color": Color(0.95, 0.97, 1.0), "nocol": frozen},
			{"shape": "cyl", "radius": 0.1, "height": 0.12, "offset": Vector3(0, 0.28, 0), "color": Color(1.0, 0.55, 0.2), "nocol": true},
			{"size": Vector3(0.3, 0.16, 0.05), "offset": Vector3(0, 0.02, 0.21), "color": Color(0.95, 0.3, 0.55), "nocol": true}]
	else:
		parts = gun_parts(kind, CRATE_COLORS.get(kind, Color.WHITE), true)
		parts[0] = parts[0].duplicate()
		parts[0]["nocol"] = true
	var d := {"parts": parts, "nograb": true, "fragility": 0.0, "label_h": 0.9, "status": [CRATE_NAMES.get(kind, "PAINT")]}
	if frozen:
		d["frozen"] = true
	else:
		d["mass"] = 2.0
		d["vel"] = Vector3(randf_range(-2, 2), 4, randf_range(-2, 2))
	var e = game.spawn("prop", pos + Vector3(0, 0.75 if frozen else 0.6, 0), d)
	e.set_meta("pickup", kind)
	return e


## Walk over a pickup: a jug refills your reserve; a weapon swaps yours (full paint).
func _take(p, kind: String) -> bool:
	var s: Dictionary = _ps(p.peer_id)
	if kind == "jug":
		var wd := Guns.w(s.w)
		if int(s.res) >= int(wd.reserve):
			return false
		s.res = int(wd.reserve)
		game.fx("splash", p.global_position, 0.6)
		return true
	if not Guns.WEAPONS.has(kind):
		return false
	var nd := Guns.w(kind)
	if s.w == kind and int(s.res) >= int(nd.reserve):
		return false
	s.w = kind
	s.mag = int(nd.mag)
	s.res = int(nd.reserve)
	s.rl = 0.0
	s.bloom = 0.0
	game.fx("poof", p.global_position, 0.6)
	return true


# ------------------------------------------------------------------ hecklers: water balloons

## Hecklers' water balloons: a pile of 5 on each deck, one back every BALLOON_REFILL seconds; after a throw a
## heckler waits BALLOON_CD seconds before picking up the next (review 3.9 S1: unlimited instant balloons
## dominated at 8+ players).
func _tick_balloons(dt: float) -> void:
	var live: Array = []
	for b in _balloons:
		if is_instance_valid(b) and not b.dead:
			live.append(b)
	_balloons = live
	var per_deck := {-1.0: 0, 1.0: 0}
	for b in _balloons:
		if b.has_meta("on_pile"):
			per_deck[-1.0 if b.global_position.z < 0 else 1.0] += 1
	for k in 2:
		var s := -1.0 if k == 0 else 1.0
		_bal_t[k] = maxf(0.0, float(_bal_t[k]) - dt)
		if per_deck[s] < 5 and (_bal_t[k] <= 0.0 or round_n == 0):
			_bal_t[k] = BALLOON_REFILL
			var x := randf_range(-map.deck_x - 1.0, map.deck_x + 1.0)
			var c: Color = [Color(0.4, 0.7, 1.0), Color(1.0, 0.5, 0.8), Color(1.0, 0.85, 0.3)][randi() % 3]
			var bal = game.spawn("prop", Vector3(x, map.deck_y - 0.5, s * (map.deck_z + 1.2)), {"shape": "sphere", "radius": 0.22, "color": c,
				"mass": 1.0, "fragility": 0.0, "splat": true, "bounce": 0.0})
			bal.set_meta("balloon", true)
			bal.set_meta("on_pile", true)
			_balloons.append(bal)
	# Who holds one, who just threw one
	for p in players():
		var pid: int = p.peer_id
		if not out.get(pid, false):
			continue
		var held = p.grab_target if is_instance_valid(p.grab_target) and p.grab_target.has_meta("balloon") else null
		var had = _bal_held.get(pid)
		if held != null:
			if held.has_meta("on_pile"):
				held.remove_meta("on_pile")
			_bal_held[pid] = held
		elif had != null:
			_bal_held.erase(pid)
			_bal_cd[pid] = _clock + BALLOON_CD   # let go of it (a throw): wait before the next
		# On cooldown: no picking up (the grab button does nothing up there for a moment)
		p.button_mask = (~2) if held == null and _clock < float(_bal_cd.get(pid, 0.0)) else -1


func on_splat(prop, _body) -> void:
	if not prop.has_meta("balloon"):
		return
	var who: int = prop.get_meta("last_toucher", 0)
	if who == 0 or not teams.has(who):
		return   # nobody threw it (it rolled off the deck): no splash, no award (review 3.9 S4)
	var t: int = teams.get(who, -1)
	balloon_splats += 1
	game.fx("splash", prop.global_position, 1.4)
	for p in players():
		if out.get(p.peer_id, false) or p.global_position.distance_to(prop.global_position) > 2.4:
			continue
		if p.team == t:
			_heal(p, WASH_HEAL)
		else:
			p.apply_central_impulse((Vector3.UP * 3.0 + (p.global_position - prop.global_position).normalized() * 3.0) * p.mass)
			p.knock(1.2)
			balloon_hits[who] = balloon_hits.get(who, 0) + 1


# ------------------------------------------------------------------ problems

func _begin_problem(pr: String) -> void:
	game.announce(PROBLEM_NAMES[pr] + "!", true)
	match pr:
		"sprinklers":
			_sprk_on = true
			_sprk_t = 10.0
		"dog":
			_spawn_dog()
		"blower":
			_wind_t = 2.0
			_wind_warn = false
		"mower":
			_spawn_mower()
		"storm":
			if map.ground:
				map.ground.set_meta("slippery", true)
				map.ground.physics_material_override.friction = 0.15
			_bolt_t = 3.0
		"supply":
			_crate_t = 1.0
	Net.log_line("Paintball problem: " + pr)
	if Net.lab.begins_with("paintball"):
		lab_m["problems"] = lab_m.get("problems", []) + [pr]


func _stop_problems() -> void:
	_sprk_on = false
	wind = Vector3.ZERO
	_wind_warn = false
	if map.ground:
		map.ground.set_meta("slippery", false)
		map.ground.physics_material_override.friction = 1.0
	for e in [dog, mower, _dog_carry]:
		if e != null and is_instance_valid(e):
			game.despawn(e.eid)
	dog = null
	mower = null
	_dog_carry = null
	_dog_victim = 0
	for b in _bolts:
		if is_instance_valid(b[0]):
			game.despawn(b[0].eid)
	_bolts.clear()
	for c in _crates:
		if is_instance_valid(c):
			game.despawn(c.eid)
	_crates.clear()
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("loose"):
			game.despawn(e.eid)
	active = []


func _tick_problem(pr: String, dt: float) -> void:
	match pr:
		"sprinklers":
			_tick_sprinklers(dt)
		"dog":
			_tick_dog(dt)
		"blower":
			_tick_blower(dt)
		"mower":
			_tick_mower(dt)
		"storm":
			_tick_storm(dt)
		"supply":
			_tick_supply(dt)


## Four rotating sprinklers: on for 10 s, off for 6. The jets shove people over and wash paint off (heal).
func _tick_sprinklers(dt: float) -> void:
	_sprk_t -= dt
	if _sprk_t <= 0.0:
		_sprk_on = not _sprk_on
		_sprk_t = 10.0 if _sprk_on else 6.0
	if not _sprk_on:
		return
	_sprk_phase = fmod(_sprk_phase + dt * 1.3, TAU)
	for i in map.sprinklers.size():
		var s: Vector3 = map.sprinklers[i]
		var a := jet_angle(i, _sprk_phase)
		var dir := Vector3(cos(a), 0, sin(a))
		for e in game.entities.values():
			if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
				continue
			var to: Vector3 = e.global_position - s
			to.y = 0.0
			var d := to.length()
			if d > map.jet_len or d < 0.2 or dir.angle_to(to / d) > 0.22:
				continue
			if e.has_meta("is_player"):
				if out.get(e.peer_id, false):
					continue
				e.apply_central_force(dir * 2400.0)
				var sk: float = _soak.get(e.peer_id, 0.0) + dt
				_soak[e.peer_id] = sk
				if sk > 0.5:
					_soak[e.peer_id] = 0.0
					e.knock(0.9)
					e.apply_central_impulse(Vector3.UP * 2.5 * e.mass)
					_heal(e, WASH_HEAL)
			else:
				e.apply_central_force(dir * minf(e.mass, 25.0) * 25.0)


static func jet_angle(i: int, phase: float) -> float:
	return phase * (1.0 if i % 2 == 0 else -1.0) + i * PI * 0.5


func _spawn_dog() -> void:
	if dog != null and is_instance_valid(dog):
		return   # (one Biscuit: a problem started twice never orphans a dog, review 3.9 S3)
	dog = game.spawn("prop", map.dog_start, {"name": "Biscuit", "parts": [
		{"size": Vector3(0.32, 0.32, 0.75), "color": Color(0.75, 0.5, 0.25)},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 0.22, -0.45), "color": Color(0.8, 0.55, 0.3)},
		{"size": Vector3(0.12, 0.2, 0.06), "offset": Vector3(-0.13, 0.38, -0.42), "color": Color(0.45, 0.28, 0.15), "nocol": true},
		{"size": Vector3(0.12, 0.2, 0.06), "offset": Vector3(0.13, 0.38, -0.42), "color": Color(0.45, 0.28, 0.15), "nocol": true},
		{"shape": "sphere", "radius": 0.06, "offset": Vector3(0, 0.22, -0.66), "color": BLACK, "nocol": true},
		{"size": Vector3(0.06, 0.06, 0.35), "offset": Vector3(0, 0.22, 0.48), "rot": Vector3(-35, 0, 0), "color": Color(0.75, 0.5, 0.25), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(-0.1, -0.24, -0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(0.1, -0.24, -0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(-0.1, -0.24, 0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(0.1, -0.24, 0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
	], "mass": 14.0, "fragility": 0.0, "lock_tilt": true, "damp": 0.5, "label_h": 0.7, "status": ["BISCUIT", "PAINT THIEF"]})
	_dog_t = 2.0
	_dog_victim = 0
	dog.set_meta("assist_target", true)
	dog_hits = 0
	_dog_immune.clear()
	_dog_chase = 0


## Biscuit runs at whoever still has reserve paint, steals it (your RESERVE, not the magazine), and does
## zoomies with the jug in his mouth. Paint him or slap him: he drops it as a jug anyone can grab.
func _tick_dog(dt: float) -> void:
	if dog == null or not is_instance_valid(dog):
		return
	_dog_t -= dt
	var target := Vector3.ZERO
	var speed := 7.0
	var hx: float = map.half.x - 4.0
	var hz: float = map.half.y - 3.0
	if _dog_victim != 0:
		if int(dog.get_meta("grabbers", 0)) > 0:
			_dog_drop()
			return
		if _dog_t <= 0.0 or dog.global_position.distance_to(_dog_target) < 1.5:
			_dog_target = Vector3(randf_range(-hx, hx), 0, randf_range(-hz, hz))
			_dog_t = 2.5
		target = _dog_target
		speed = 6.0
		if _dog_carry != null and is_instance_valid(_dog_carry):
			_dog_carry.global_transform = Transform3D(dog.global_basis, dog.global_position + dog.global_basis * Vector3(0.0, 0.2, -0.75))
	else:
		var best = null
		var bd := 1e9
		for p in players():
			if out.get(p.peer_id, false) or int(_ps(p.peer_id).res) <= 0:
				continue
			if float(_dog_immune.get(p.peer_id, -1.0)) > _clock:
				continue
			var d: float = p.global_position.distance_to(dog.global_position) + 8.0 * float(dog_victims.get(p.peer_id, 0))
			if d < bd:
				bd = d
				best = p
		if best != null and _dog_t <= 0.0:
			if best.peer_id != _dog_chase:
				_dog_chase = best.peer_id
				_dog_chase_t = 0.0
			_dog_chase_t += dt
			if _dog_chase_t > DOG_CHASE_MAX:
				_dog_immune[_dog_chase] = _clock + 8.0
				_dog_chase = 0
				best = null
		if best != null:
			bd = best.global_position.distance_to(dog.global_position)
		if best == null or _dog_t > 0.0:
			target = dog.global_position + Vector3(sin(_clock), 0, cos(_clock * 0.7)) * 2.0
			speed = 3.0
		else:
			target = best.global_position
			if bd < 1.1:
				_dog_steal(best)
	var to: Vector3 = target - dog.global_position
	to.y = 0.0
	var hv := Vector3(dog.linear_velocity.x, 0, dog.linear_velocity.z)
	if to.length() > 0.2:
		dog.apply_central_force((to.normalized() * speed - hv) * 8.0 * dog.mass)
		var want := atan2(-to.x, -to.z)
		dog.angular_velocity.y = clampf(wrapf(want - dog.global_rotation.y, -PI, PI) * 8.0, -10.0, 10.0)
	if dog.global_position.y < 0.5 and randf() < dt * 1.5:
		dog.apply_central_impulse(Vector3.UP * 2.5 * dog.mass)


var _steal_times := {}
func _dog_steal(p) -> void:
	if Net.lab == "paintball_dog":
		var ts: Array = _steal_times.get(p.peer_id, [])
		if not ts.is_empty():
			lab_m["min_gap_same_player"] = minf(float(lab_m.get("min_gap_same_player", 999.0)), _clock - float(ts[-1]))
		ts.append(_clock)
		_steal_times[p.peer_id] = ts
	var s: Dictionary = _ps(p.peer_id)
	s.res = 0
	_dog_victim = p.peer_id
	dog_victims[p.peer_id] = dog_victims.get(p.peer_id, 0) + 1
	dog.state = 1
	_dog_t = 0.0
	_dog_carry = game.spawn("prop", dog.global_position, {"parts": [{"shape": "cyl", "radius": 0.16, "height": 0.32, "color": Color(0.95, 0.97, 1.0), "nocol": true},
		{"shape": "cyl", "radius": 0.07, "height": 0.1, "offset": Vector3(0, 0.2, 0), "color": TEAM_COLORS[p.team], "nocol": true}], "frozen": true, "nograb": true, "fragility": 0.0})
	game.fx("poof", p.global_position, 0.6)


## A paint hit or slap: he drops what he has (a jug anyone can grab), and enough of them send him inside.
func _dog_hit(by: int, _why: String) -> void:
	if dog == null or not is_instance_valid(dog):
		return
	_dog_drop()
	dog_hits += 1
	lab_m["dog_hits_total"] = int(lab_m.get("dog_hits_total", 0)) + 1
	if dog_hits >= DOG_HITS:
		if by != 0:
			dog_catchers[by] = dog_catchers.get(by, 0) + 1
		game.fx("poof", dog.global_position, 1.0)
		if _dog_carry != null and is_instance_valid(_dog_carry):
			game.despawn(_dog_carry.eid)
		_dog_carry = null
		game.despawn(dog.eid)
		dog = null


func _dog_drop() -> void:
	if _dog_victim == 0 or dog == null or not is_instance_valid(dog):
		return
	if _dog_carry != null and is_instance_valid(_dog_carry):
		game.despawn(_dog_carry.eid)
	_dog_carry = null
	var j = _spawn_pickup("jug", dog.global_position, false)
	j.set_meta("loose", true)
	dog.state = 0
	_dog_immune[_dog_victim] = _clock + DOG_IMMUNE
	_dog_victim = 0
	_dog_chase = 0
	_dog_t = 5.0


## A paintball marker body (also the lobby's paint-marker toy).
static func _marker_parts(c: Color, nocol: bool) -> Array:
	return gun_parts("marker", c, nocol)


static func gun_parts(kind: String, c: Color, nocol: bool) -> Array:
	match kind:
		"slugger":
			return [
				{"size": Vector3(0.14, 0.16, 0.85), "color": Color(0.2, 0.18, 0.16), "nocol": nocol},
				{"shape": "cyl", "radius": 0.06, "height": 0.4, "offset": Vector3(0, 0.02, -0.55), "rot": Vector3(90, 0, 0), "color": Color(0.1, 0.1, 0.1), "nocol": true},
				{"shape": "sphere", "radius": 0.1, "offset": Vector3(0, 0.15, 0.1), "color": c, "nocol": true},
				{"size": Vector3(0.06, 0.08, 0.2), "offset": Vector3(0, 0.12, -0.15), "color": Color(0.15, 0.15, 0.15), "nocol": true},
				{"size": Vector3(0.08, 0.2, 0.08), "offset": Vector3(0, -0.15, 0.15), "color": Color(0.2, 0.2, 0.2), "nocol": true},
			]
		"splatter":
			return [
				{"size": Vector3(0.22, 0.18, 0.55), "color": Color(0.18, 0.2, 0.25), "nocol": nocol},
				{"shape": "cyl", "radius": 0.11, "height": 0.2, "offset": Vector3(0, 0.0, -0.36), "rot": Vector3(90, 0, 0), "color": Color(0.1, 0.1, 0.1), "nocol": true},
				{"shape": "sphere", "radius": 0.15, "offset": Vector3(0, 0.18, 0.05), "color": c, "nocol": true},
				{"size": Vector3(0.08, 0.2, 0.08), "offset": Vector3(0, -0.15, 0.12), "color": Color(0.2, 0.2, 0.2), "nocol": true},
			]
	return [
		{"size": Vector3(0.12, 0.16, 0.6), "color": Color(0.15, 0.15, 0.17), "nocol": nocol},
		{"shape": "sphere", "radius": 0.13, "offset": Vector3(0, 0.17, 0.05), "color": c, "nocol": true},
		{"size": Vector3(0.08, 0.2, 0.08), "offset": Vector3(0, -0.15, 0.12), "color": Color(0.2, 0.2, 0.2), "nocol": true},
	]


## Gary revs up (warning), then a 4 s gust blows across the yard. Hide behind something. Paint drifts.
func _tick_blower(dt: float) -> void:
	_wind_t -= dt
	if _wind_t <= 0.0:
		if wind != Vector3.ZERO:
			wind = Vector3.ZERO
			_wind_t = 7.0
			_wind_warn = false
		elif not _wind_warn:
			_wind_warn = true
			_wind_dir = -_wind_dir
			_wind_t = 2.5
			_send_all("_c_rev", [_wind_dir])
		else:
			wind = Vector3(0, 0, 14.0 * _wind_dir)
			_wind_t = 4.0
	if wind == Vector3.ZERO:
		return
	var space := get_world_3d().direct_space_state
	var wd := wind.normalized()
	for e in game.entities.values():
		if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
			continue
		var is_pl: bool = e.has_meta("is_player")
		if is_pl and out.get(e.peer_id, false):
			continue
		var rq := PhysicsRayQueryParameters3D.create(e.global_position, e.global_position - wd * 5.0)
		rq.exclude = [e.get_rid()]
		var hit := space.intersect_ray(rq)
		if not hit.is_empty() and (not (hit["collider"] is RigidBody3D) or hit["collider"].freeze or hit["collider"].mass > 25.0):
			continue
		if is_pl:
			e.apply_central_force(wd * (2200.0 if e.knocked <= 0.0 else 900.0))
			if randf() < dt * 0.35 and e.knocked <= 0.0:
				e.knock(0.8)
		else:
			e.apply_central_force(wd * minf(e.mass, 30.0) * 14.0)


func _spawn_mower() -> void:
	_mow_lane = 0
	_mow_dir = 1.0
	mower = game.spawn("prop", Vector3(-map.half.x - 1, 0.45, -1.5), {"name": "ROBO-MOWER", "parts": [
		{"size": Vector3(1.3, 0.55, 1.0), "color": Color(0.9, 0.35, 0.1)},
		{"size": Vector3(0.4, 0.15, 0.4), "offset": Vector3(0, 0.35, 0), "color": Color(0.2, 0.9, 0.3), "nocol": true},
	], "model": "car/tractor", "model_yaw": -90.0, "frozen": true, "nograb": true, "fragility": 0.0, "mass": 200.0,
		"label_h": 1.1, "status": ["ROBO-MOWER"]})
	mower.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC


## Drives lanes across the yard, eating hedges and launching anyone in its way.
func _tick_mower(dt: float) -> void:
	if mower == null or not is_instance_valid(mower):
		return
	var lanes: Array = map.mower_lanes
	var z: float = lanes[_mow_lane % lanes.size()]
	var p: Vector3 = mower.global_position
	p.x += _mow_dir * 4.0 * dt
	p.z = move_toward(p.z, z, 3.0 * dt)
	if absf(p.x) > map.half.x + 1.0:
		_mow_dir = -_mow_dir
		_mow_lane += 1
		p.x = signf(p.x) * (map.half.x + 0.99)
	mower.global_transform = Transform3D(Basis(Vector3.UP, -PI * 0.5 * _mow_dir), Vector3(p.x, 0.45, p.z))
	for i in _hedges.size():
		var h = _hedges[i]
		if h == null or not is_instance_valid(h):
			continue
		var c: Vector3 = map.hedges[i][0]
		var sz: Vector3 = map.hedges[i][1]
		if absf(p.x - c.x) < sz.x * 0.5 + 0.7 and absf(p.z - c.z) < sz.z * 0.5 + 0.6:
			game.fx("poof", h.global_position, 1.5)
			game.despawn(h.eid)
			_hedges[i] = null
	for e in players():
		if out.get(e.peer_id, false):
			continue
		var d: Vector3 = e.global_position - p
		d.y = 0.0
		if d.length() < 1.2 and e.knocked <= 0.0:
			e.apply_central_impulse((d.normalized() * 5.0 + Vector3(_mow_dir * 3.0, 6.0, 0)) * e.mass)
			e.knock(1.4)


## Slippery grass, and lightning: a glowing ring appears, 1.6 s later, BOOM.
func _tick_storm(dt: float) -> void:
	_bolt_t -= dt
	if _bolt_t <= 0.0:
		_bolt_t = randf_range(BOLT_EVERY[0], BOLT_EVERY[1])
		var spot = _bolt_spot()
		if spot != null:
			var at: Vector3 = spot[0]
			var ring = game.spawn("prop", at, {"shape": "cyl", "radius": BOLT_R, "height": 0.04, "color": Color(1, 0.95, 0.3, 0.45), "nocol": true,
				"frozen": true, "nograb": true, "fragility": 0.0})
			var li := -1
			if Net.lab != "":
				bolt_log.append([snappedf(_clock, 0.01), spot[1]])
				li = bolt_log.size() - 1
			_bolts.append([ring, at, BOLT_WARN, li])
	var keep: Array = []
	for b in _bolts:
		b[2] -= dt
		if b[2] > 0.0:
			keep.append(b)
			continue
		if is_instance_valid(b[0]):
			game.despawn(b[0].eid)
		var at: Vector3 = b[1]
		game.fx("boom", at + Vector3.UP * 0.5, 0.7)
		var struck: Array = []
		for e in game.entities.values():
			if not is_instance_valid(e) or not (e is RigidBody3D) or e.freeze:
				continue
			var d: Vector3 = e.global_position - at
			if d.length() < BOLT_R + 0.2:
				var flat := Vector3(d.x, 0, d.z).normalized() if Vector2(d.x, d.z).length() > 0.05 else Vector3(1, 0, 0)
				if e.has_meta("is_player"):
					if out.get(e.peer_id, false):
						continue
					# A shove out of the ring, never a knock-down (it took people's controls away)
					_bolt_hit[e.peer_id] = _clock
					struck.append(e.peer_id)
					e.apply_central_impulse((flat * BOLT_SHOVE + Vector3.UP * 1.5) * e.mass)
					e.last_v = e.linear_velocity
					continue
				e.apply_central_impulse((flat * 4.0 + Vector3.UP * 7.0) * minf(e.mass, 60.0))
		if int(b[3]) >= 0:
			bolt_log[int(b[3])].append(struck)
	_bolts = keep


## Where the next strike goes: [spot, the pid it's aimed at or 0], or null = skip this one. Aimed strikes (BOLT_AIMED) go near a live player who
## wasn't the last one aimed at and hasn't been struck or aimed at in BOLT_PLAYER_CD seconds; every strike
## (aimed or not) keeps BOLT_R + 1 m away from anyone still in that cooldown.
func _bolt_spot():
	var ps: Array = players().filter(func(q): return not out.get(q.peer_id, false))
	var cooling := func(q) -> bool: return _clock - float(_bolt_hit.get(q.peer_id, -99.0)) < BOLT_PLAYER_CD
	var clear := func(pos: Vector3) -> bool:
		for q in ps:
			if cooling.call(q) and Vector2(q.global_position.x - pos.x, q.global_position.z - pos.z).length() < BOLT_R + 1.0:
				return false
		return true
	var aimed := 0
	var at = null
	if randf() < BOLT_AIMED:
		var cands: Array = ps.filter(func(q): return q.peer_id != _bolt_last and not cooling.call(q))
		if not cands.is_empty():
			var q = cands[randi() % cands.size()]
			var pos: Vector3 = q.global_position + Vector3(randf_range(-1.5, 1.5), 0, randf_range(-1.5, 1.5))
			if clear.call(pos):
				at = pos
				aimed = q.peer_id
	if at == null:
		for i in 10:
			var pos := Vector3(randf_range(-map.half.x * 0.7, map.half.x * 0.7), 0, randf_range(-map.half.y * 0.7, map.half.y * 0.7))
			if clear.call(pos):
				at = pos
				break
	if at == null:
		return null
	at.y = 0.05
	if aimed != 0:
		_bolt_last = aimed
		_bolt_hit[aimed] = _clock
	return [at, aimed]


## Crates parachute into the middle. Touch one: a SLUGGER, a SPLATTER, a paint refill, or BIG HEAD
## (the other team's heads swell up for 15 s: easy headshots).
func _tick_supply(dt: float) -> void:
	_crate_t -= dt
	var live: Array = []
	for c in _crates:
		if is_instance_valid(c):
			live.append(c)
	_crates = live
	if _crate_t <= 0.0 and _crates.size() < 2:
		_crate_t = randf_range(7.0, 10.0)
		var kinds := ["slugger", "splatter", "bighead", "jug"]
		var kind: String = kinds[randi() % kinds.size()]
		if Net.lab.begins_with("paintball") and big_heads == 0:
			kind = "bighead"   # make sure the lab sees one
		var cb: Rect2 = map.crate_box
		var at := Vector3(randf_range(cb.position.x, cb.end.x), 12.0, randf_range(cb.position.y, cb.end.y))
		var c = game.spawn("prop", at, {"size": Vector3(0.8, 0.8, 0.8), "color": CRATE_COLORS[kind],
			"mass": 8.0, "fragility": 0.0, "nograb": true, "damp": 2.5, "label_h": 1.0,
			"status": [CRATE_NAMES[kind]]})
		c.set_meta("crate", kind)
		_crates.append(c)
	for c in _crates:
		for p in players():
			if out.get(p.peer_id, false):
				continue
			if p.global_position.distance_to(c.global_position) < 1.3:
				var kind: String = c.get_meta("crate")
				game.fx("poof", c.global_position, 1.0)
				if kind == "bighead":
					var t: int = 1 - p.team
					head_t[t] = BIG_HEAD_TIME
					big_heads += 1
					if Net.lab != "":
						lab_m["big_head_at"] = snappedf(round_t, 0.1)
					game.announce("BIG HEADS!", true)
				else:
					_take(p, kind)
				game.despawn(c.eid)
				break


# ------------------------------------------------------------------ events

func on_player_spawned(p) -> void:
	var pid: int = p.peer_id
	if pid != 1 and Net.players.has(pid) and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_map", map_id)   # late joiners (not labs' stand-ins)
	_fresh(pid)
	if not _fill_bots.is_empty() and not teams.has(pid) and not team_plan.has(pid) and is_instance_valid(_fill_bots[0]):
		teams[pid] = int(_fill_bots[0].team)   # a newcomer takes a bot's team (the bot leaves at the next round)
	p.team = team_of(pid)
	_board_dirty = true
	if _pause <= 0.0 and round_t > 5.0 and contested:
		# Joined mid-round: heckle until the next one.
		out[pid] = true
		p.eliminated = true
		respawn(p, _deck_point(1.0))


func on_player_fell(p) -> void:
	if out.get(p.peer_id, false):
		respawn(p, _deck_point(1.0))
	else:
		respawn(p, spawn_point(p.peer_id, randi() % 6))


func on_prop_fell(prop) -> void:
	if prop.has_meta("pickup"):
		reset_prop(prop, Vector3(0, 1.5, 0))
		return
	if prop == dog:
		reset_prop(prop, map.dog_start + Vector3.UP * 0.4)
		return
	super.on_prop_fell(prop)


func on_slap(a, b) -> void:
	if b == dog and dog != null and is_instance_valid(dog):
		_dog_hit(a.peer_id if a != null and a.has_meta("is_player") else 0, "a slap")


func is_over() -> bool:
	return _winner >= 0 and _pause <= 1.0


## --bot clients (the network smoke test): the same shooter brain as the lab bots.
func bot_input(pid: int, _t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	return PbBots.think(self, p, 1.0 / 60.0)


## The prompt: one small chip at most. Everything else is in the HUD widgets (pb_ui.gd).
func prompt_for(p) -> String:
	var st: Dictionary = _st.get(p.peer_id, {})
	if st.is_empty():
		return "="
	if int(st.fl) & 1:
		return "={grab} balloon    {slap} throw"
	var wd := Guns.w(Guns.IDS[int(st.w)])
	var mag: int = pred_mag if pred_mag >= 0 and p.peer_id == Net.my_id() else int(st.mag)
	if int(st.fl) & 2:
		return "="
	if mag <= 0 and int(st.res) <= 0:
		return "=NO PAINT"
	if mag < int(wd.mag) * 0.35 and int(st.res) > 0:
		return "={reload} reload"
	if _cl_t < 14.0:
		# (aim is {slap} or {rotate}: on a controller that's LT, the shooter's aim trigger, next to RT fire)
		return "={grab} fire    %s aim    {crouch} crouch" % ("{rotate}" if Controls.using_pad else "{slap}")
	return "="


## The server's HUD dictionary: just numbers; pb_ui.gd draws the score bar.
## pb = [red pts, blue pts, round, seconds left (-1 between rounds; overtime: its seconds left), match winner,
##       round winner, pause seconds, red alive, blue alive, red players, blue players, overtime (0/1)];
## pbp = active problems.
func hud() -> Dictionary:
	var pbp := PackedByteArray()
	for pr in active:
		pbp.append(PROBLEMS.find(pr))
	var secs := ceili(maxf(0.0, round_time() - round_t)) if _pause <= 0.0 and round_n > 0 else -1
	if overtime and _pause <= 0.0:
		secs = ceili(maxf(0.0, OT_MAX - _ot_t))
	var h := {"pb": PackedInt32Array([points[0], points[1], round_n, secs,
			_winner, _round_winner, ceili(_pause) if _pause > 0.0 else 0, alive_of(0), alive_of(1), team_players(0).size(), team_players(1).size(),
			1 if overtime and _pause <= 0.0 else 0]),
		"pbp": pbp}
	if _pause > 0.0 and round_n > 0:
		if _winner >= 0:
			h["center"] = ("%s WINS" % TEAM_NAMES[_winner]) if _winner < 2 else "DRAW"
		else:
			h["center"] = "%s\n%d" % ["%s TAKES ROUND %d" % [TEAM_NAMES[_round_winner], round_n] if _round_winner >= 0 else "DRAW", ceili(_pause)]
	return h


## Records (scripts/records.gd): the most eliminations and the most hits in one match.
func records_stats() -> Dictionary:
	return {"outs": {"label": "Most outs in a match", "fmt": "int", "suffix": " outs", "by": outs_by},
		"hits": {"label": "Most hits in a match", "fmt": "int", "suffix": " hits", "by": tags}}


func results_text() -> String:
	var lines: Array = ["BACKYARD PAINTBALL", ""]
	if _winner == 0 or _winner == 1:
		var names: Array = []
		for pid in team_ids(_winner):
			names.append(_nm(pid))
		lines.append("%s WINS %d-%d" % [TEAM_NAMES[_winner], points[_winner], points[1 - _winner]])
		lines.append(", ".join(PackedStringArray(names)))
		note_all(team_ids(_winner), "Won paintball")
	else:
		lines.append("A DRAW. Everyone is purple now.")
	lines.append("")
	award(lines, outs_by, "Eliminator: %s (%d outs)")
	award(lines, tags, "Sharpshooter: %s (%d hits)")
	award(lines, heads, "Headhunter: %s (%d headshots)")
	award(lines, balloon_hits, "Heckler of the year: %s (%d balloon hits)")
	award(lines, dives, "Action hero: %s (%d slides and dives)")
	award(lines, survived, "Untouchable: %s (survived %d rounds)")
	award(lines, painted, "Human canvas: %s (painted %d times)", "shame")
	award(lines, ff, "Friendly fire: %s (%d teammates painted)", "shame")
	award(lines, dog_victims, "Robbed by a dog: %s (%d times)", "shame")
	award(lines, dog_catchers, "Dog catcher: %s (sent Biscuit inside %d times)")
	return "\n".join(PackedStringArray(lines))


func _nm(pid: int) -> String:
	var p = game.players_by_peer.get(pid) if game != null else null
	if p != null and is_instance_valid(p):
		return p.pname
	return pname_of(pid)


# ------------------------------------------------------------------ client: messages

@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(b: PackedByteArray) -> void:
	if b.size() < 9:
		return
	var gf := b.decode_u8(0)
	_cl_wind = Vector3(b.decode_half(1), 0, b.decode_half(3))
	_cl_sprk = b.decode_half(5) if gf & 2 else -1.0
	_cl_heads = [(gf & 4) != 0, (gf & 8) != 0]
	var rain := (gf & 1) != 0
	var n := b.decode_u16(7)
	var st := {}
	var o := 9
	for i in n:
		if o + 11 > b.size():
			break
		var pid := b.decode_u32(o)
		st[pid] = {"hp": b.decode_u8(o + 4), "mag": b.decode_u8(o + 5), "res": b.decode_u8(o + 6), "fl": b.decode_u8(o + 7),
			"w": mini(b.decode_u8(o + 8), Guns.IDS.size() - 1), "rl": b.decode_u8(o + 9) / 255.0, "ay": b.decode_s8(o + 10) / 127.0}
		o += 11
	_st = st
	if multiplayer.has_multiplayer_peer():
		_on_my_state(st.get(Net.my_id()))
		_others_reload(st)
	if _rain and _cl_rain != rain:
		_rain.emitting = rain
		for l in get_tree().get_nodes_in_group("sun"):
			l.light_energy = float(l.get_meta("base_energy", 1.1)) * (0.4 if rain else 1.0)
	_cl_rain = rain
	if _leaves:
		_leaves.emitting = _cl_wind.length() > 0.1
		if _cl_wind.length() > 0.1:
			_leaves.direction = _cl_wind.normalized()
			_leaves.gravity = _cl_wind * 1.5 + Vector3.DOWN * 1.0


## Own state arrived: reconcile the predicted magazine, reload sounds, elimination.
func _on_my_state(mine) -> void:
	if mine == null:
		return
	var now := Time.get_ticks_msec() * 0.001
	var real: int = mine.mag
	var rl: bool = (int(mine.fl) & 2) != 0
	# (the predicted magazine, _pb_local: the server's count wins unless my own shots / reload are newer)
	var t: float = float(_g.get("t", 0.0))
	var local_rl: bool = float(_g.get("rl", 0.0)) > 0.0 or t - float(_g.get("rl_end", -9.0)) < 0.5
	var quiet: bool = now - _last_local_shot > 0.45 and not local_rl
	_g.srv_rl = rl
	if pred_mag < 0 or quiet or (real < pred_mag and not local_rl):
		pred_mag = real
		_g.res = int(mine.res)
	else:
		# more paint than my balls still on their way can explain: a refill mid-burst (a pickup), take it now
		var fly := _pb_in_flight()
		if real > pred_mag + fly:
			pred_mag = real - fly
			_g.res = int(mine.res)
	if not rl and float(_g.get("rl", 0.0)) > 0.0 and t > float(_g.get("rl_seen_by", 0.0)) and not bool(_g.get("rl_in_done", false)):
		_g.rl = 0.0   # (a reload of mine the server never started)
	var me = _me()
	var mine_rl: bool = now - float((_g.get("anim", [0, -9.0]) as Array)[1]) < 2.5 + _gf_rtt()   # (my own reload played its sounds already)
	if rl and not _was_reloading and me != null and not mine_rl:
		AudioS.at("pnt_reload", me.global_position, 0.8)
	elif not rl and _was_reloading and me != null and not (int(mine.fl) & 1) and not mine_rl:
		AudioS.at("pnt_reload_done", me.global_position, 0.8)
	_was_reloading = rl
	var is_out: bool = (int(mine.fl) & 1) != 0
	if is_out and not _was_out and ui != null:
		ui.on_out()
	_was_out = is_out


## Other players reloading: the hopper rattle at their body, quieter than your own.
func _others_reload(st: Dictionary) -> void:
	var mine := Net.my_id()
	for pid in st:
		if pid == mine:
			continue
		var rl: bool = (int(st[pid].fl) & 2) != 0
		var was: bool = _cl_rl.get(pid, false)
		_cl_rl[pid] = rl
		if rl == was or game == null:
			continue
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p) or (int(st[pid].fl) & 1):
			continue
		AudioS.at("pnt_reload" if rl else "pnt_reload_done", p.global_position, 0.55)


## paintball_sfx_net: the --join client's sound tally (labs only; ignored otherwise).
@rpc("any_peer", "call_remote", "reliable")
func _lab_heard(d: Dictionary) -> void:
	if Net.lab == "paintball_sfx_net" and multiplayer.is_server():
		lab_heard = d


@rpc("authority", "call_remote", "reliable")
func _c_board(b: PackedByteArray) -> void:
	var d := {}
	var o := 0
	while o + 12 <= b.size():
		d[b.decode_u32(o)] = [b.decode_u8(o + 4), b.decode_u8(o + 5), b.decode_u16(o + 6), b.decode_u16(o + 8), b.decode_u8(o + 10), b.decode_u8(o + 11)]
		o += 12
	board = d


@rpc("authority", "call_remote", "reliable")
func _c_feed(killer: int, victim: int, widx: int, head: bool, kt: int, vt: int) -> void:
	feed.append([_cl_t, killer, victim, widx, head, kt, vt])
	if feed.size() > 6:
		feed.pop_front()
	# Everyone: a wet splat at the one going out. Only them: the "you're out" sting (2D).
	var vp = game.players_by_peer.get(victim) if game != null else null
	if vp != null and is_instance_valid(vp):
		AudioS.at("splat", vp.global_position, 1.2, 0.8)
	if multiplayer.has_multiplayer_peer() and victim == Net.my_id():
		AudioS.ui("pnt_out", 1.0)


## The server's word on my hit: confirms the marker my own ray predicted on the frame of the shot
## (scripts/feel/hitmarker.gd), or shows one; the damage number floats up from where it landed (pb_ui).
## (Sent to the shooter only: the marker sounds are 2D, the others never hear them.)
@rpc("authority", "call_remote", "reliable")
func _c_hm(dmg: int, flags: int, at: Vector3) -> void:
	if ui != null:
		ui.hit_marker(dmg, (flags & 1) != 0, (flags & 2) != 0, at)
	_gf_ready()
	var kill := (flags & 2) != 0
	var head := (flags & 1) != 0
	if _ghm != null:
		_ghm.confirm(Hitmarker.HEAD_KILL if kill and head else (Hitmarker.KILL if kill else (Hitmarker.HEAD if head else Hitmarker.HIT)))


## Hit: the paint splat on the ring round the crosshair points at the shooter (pb_ui: paintball's damage arc),
## the view is nudged away from the hit.
@rpc("authority", "call_remote", "reliable")
func _c_hurt(from: Vector3, dmg: int) -> void:
	if ui != null:
		ui.hurt(from, dmg)
	var me = _me()
	if me != null:
		AudioS.at("splat", me.global_position, 0.8, 0.9)
		_gf_ready()
		if _grc != null and game != null and game.rig != null:
			_grc.nudge(game.rig, me.global_position, from)
		if _ghm != null:
			_ghm.stats.hurt = int(_ghm.stats.hurt) + 1


@rpc("authority", "call_remote", "reliable")
func _c_rev(dir: float) -> void:
	if ui != null:
		ui.blower_warn(dir)


@rpc("authority", "call_remote", "unreliable")
func _c_tr(b: PackedByteArray) -> void:
	if map == null:
		return
	var o := 0
	var my_eid := -1
	var me = _me()
	if me != null:
		my_eid = me.eid
	var heard := {}   # shooter eid -> played (a SPLATTER shot is 8 tracers: one sound)
	while o + 25 <= b.size():
		var from := Vector3(b.decode_half(o), b.decode_half(o + 2), b.decode_half(o + 4))
		var to := Vector3(b.decode_half(o + 6), b.decode_half(o + 8), b.decode_half(o + 10))
		var n := Vector3(b.decode_s8(o + 12), b.decode_s8(o + 13), b.decode_s8(o + 14)) / 127.0
		var fl := b.decode_u8(o + 15)
		var shooter := b.decode_u32(o + 16)
		var hit := b.decode_u32(o + 20)
		var local := Vector3.INF
		o += 25
		if fl & 8:
			if o + 6 > b.size():
				break
			local = Vector3(b.decode_half(o), b.decode_half(o + 2), b.decode_half(o + 4))
			o += 6
		var team := 1 if fl & 1 else 0
		var widx := mini((fl >> 4) & 3, Guns.IDS.size() - 1)
		if shooter == my_eid and my_eid >= 0:
			# my own ball: I drew it on the press (_pb_shoot). The server's copy flies unseen and only splats
			# where the paint really landed; a shot I never drew (I didn't predict it) shows its ball now, late
			# (no sound: a late bang would read as a second shot).
			var drew: bool = Time.get_ticks_msec() * 0.001 - _last_local_shot < _gf_rtt() + 0.35
			_start_tracer(from, to, n, team, widx, hit, local, (fl & 4) != 0, 2 if drew else 0)
			if not drew:
				set_meta("own_echo_balls", int(get_meta("own_echo_balls", 0)) + 1)   # (labs)
				if not heard.has(shooter):
					heard[shooter] = true
					gf_late += 1
			continue
		_start_tracer(from, to, n, team, widx, hit, local, (fl & 4) != 0)
		if shooter != my_eid and not heard.has(shooter):
			heard[shooter] = true
			AudioS.at(FIRE_SFX[widx], from, 0.85)


@rpc("authority", "call_remote", "reliable")
func _c_wash(eid: int) -> void:
	var list: Array = _paint.get(eid, [])
	var n := maxi(1, int(ceil(list.size() / 2.0)))
	for i in mini(n, list.size()):
		var b = list.pop_front()
		if is_instance_valid(b):
			b.queue_free()
	_paint[eid] = list


@rpc("authority", "call_remote", "reliable")
func _c_clear() -> void:
	for eid in _paint:
		for b in _paint[eid]:
			if is_instance_valid(b):
				b.queue_free()
	_paint.clear()
	pred_mag = -1


# ------------------------------------------------------------------ client visuals

static var _pmats := {}


static func Audio_at(ev: String, pos: Vector3, size: float, pitch: float) -> void:
	AudioS.at(ev, pos, size, pitch)


static func _paint_mat(c: Color) -> StandardMaterial3D:
	var k := c.to_html()
	if not _pmats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = c
		m.roughness = 0.3
		m.emission_enabled = true
		m.emission = c * 0.25
		_pmats[k] = m
	return _pmats[k]


static var _streak_mats := {}
static func _streak_mat(c: Color) -> StandardMaterial3D:
	var k := c.to_html()
	if not _streak_mats.has(k):
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.albedo_color = Color(c.lightened(0.3), 0.8)
		_streak_mats[k] = m
	return _streak_mats[k]


## look: 0 a normal ball; 1 my own predicted ball (drawn, no splat: the server's copy splats); 2 the server's copy
## of my own ball (not drawn, splats where it lands). A headless client draws nothing but still times them.
func _start_tracer(from: Vector3, to: Vector3, n: Vector3, team: int, widx: int, hit_eid: int, local: Vector3, sky: bool, look := 0) -> void:
	var col: Color = TEAM_COLORS[team]
	var wd := Guns.w(Guns.IDS[widx])
	var dist := from.distance_to(to)
	var ball := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.13 if widx != 1 else 0.19
	sm.height = sm.radius * 2.0
	sm.radial_segments = 8
	sm.rings = 4
	ball.mesh = sm
	ball.material_override = _paint_mat(col)
	ball.top_level = true
	add_child(ball)
	ball.global_position = from
	var streak := MeshInstance3D.new()
	var bm := BoxMesh.new()
	var th := 0.09 if widx != 1 else 0.13
	bm.size = Vector3(th, th, 1.0)
	streak.mesh = bm
	streak.material_override = _streak_mat(col)
	streak.top_level = true
	add_child(streak)
	streak.visible = false
	if look == 2:
		ball.visible = false
		streak.set_meta("hidden", true)
	_flying.append([ball, streak, from, to, 0.0, maxf(0.03, dist / float(wd.speed)), n, col, hit_eid, local, sky, dist * 0.008, look])


func _land(f: Array) -> void:
	if f.size() > 12 and int(f[12]) == 1:
		return   # (my own predicted ball: the server's copy does the splat)
	var to: Vector3 = f[3]
	var n: Vector3 = f[6]
	var col: Color = f[7]
	var hit_eid: int = f[8]
	var local: Vector3 = f[9]
	if f[10]:
		return   # into the sky
	var ent = game.entities.get(hit_eid) if hit_eid != 0 else null
	if ent != null and is_instance_valid(ent) and local != Vector3.INF:
		var blob := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.15
		sm.height = 0.18
		blob.mesh = sm
		blob.material_override = _paint_mat(col)
		ent.add_child(blob)
		blob.position = local
		var list: Array = _paint.get(hit_eid, [])
		list.append(blob)
		if list.size() > 14:
			var old = list.pop_front()
			if is_instance_valid(old):
				old.queue_free()
		_paint[hit_eid] = list
	else:
		_splat_at(to, n, col, randf_range(0.22, 0.4))
	Fx.spawn(self, "splat", to, 0.3)
	var fxm = get_child(get_child_count() - 1)
	if fxm is MeshInstance3D and fxm.material_override is StandardMaterial3D:
		(fxm.material_override as StandardMaterial3D).albedo_color = Color(col, 0.9)
	AudioS.at("splat", to, 0.35, 1.5)


## A paint splat decal on a wall or the ground. They stay (the oldest go after 450).
func _splat_at(pos: Vector3, normal: Vector3, col: Color, r: float) -> void:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = 0.02
	cm.radial_segments = 10
	mi.mesh = cm
	mi.material_override = _paint_mat(col)
	add_child(mi)
	var n := normal.normalized() if normal.length() > 0.1 else Vector3.UP
	var x := n.cross(Vector3.FORWARD if absf(n.z) < 0.9 else Vector3.RIGHT).normalized()
	mi.global_transform = Transform3D(Basis(x, n, x.cross(n)).rotated(n, randf() * TAU), pos + n * 0.015)
	mi.scale = Vector3(randf_range(0.8, 1.3), 1, randf_range(0.8, 1.3))
	_splats.append(mi)
	if _splats.size() > 450:
		var old = _splats.pop_front()
		if is_instance_valid(old):
			old.queue_free()


func _build_client_fx() -> void:
	var sm := SphereMesh.new()
	sm.radius = 0.14
	sm.height = 0.28
	sm.radial_segments = 8
	sm.rings = 4
	var wm := Build.mat(Color(0.55, 0.8, 1.0, 0.65))
	for i in map.sprinklers.size():
		var arr: Array = []
		for k in 12:
			var mi := MeshInstance3D.new()
			mi.mesh = sm
			mi.material_override = wm
			mi.visible = false
			add_child(mi)
			arr.append(mi)
		_jets.append(arr)
	_rain = CPUParticles3D.new()
	_rain.amount = 500
	_rain.lifetime = 0.8
	_rain.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	_rain.emission_box_extents = Vector3(map.half.x + 5, 0.5, map.half.y + 5)
	_rain.direction = Vector3.DOWN
	_rain.spread = 3.0
	_rain.gravity = Vector3(0, -30, 0)
	_rain.initial_velocity_min = 10.0
	_rain.initial_velocity_max = 14.0
	var rm := BoxMesh.new()
	rm.size = Vector3(0.02, 0.5, 0.02)
	rm.material = Build.mat(Color(0.7, 0.8, 1.0, 0.5))
	_rain.mesh = rm
	_rain.position = Vector3(0, 14, 0)
	_rain.emitting = false
	add_child(_rain)
	_leaves = CPUParticles3D.new()
	_leaves.amount = 160
	_leaves.lifetime = 2.0
	_leaves.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	_leaves.emission_box_extents = Vector3(map.half.x + 1, 1.5, map.half.y + 1)
	_leaves.spread = 25.0
	_leaves.initial_velocity_min = 10.0
	_leaves.initial_velocity_max = 16.0
	_leaves.angular_velocity_min = -300
	_leaves.angular_velocity_max = 300
	var lm := BoxMesh.new()
	lm.size = Vector3(0.18, 0.02, 0.12)
	lm.material = Build.mat(Color(0.85, 0.55, 0.15))
	_leaves.mesh = lm
	_leaves.position = Vector3(0, 1.5, 0)
	_leaves.emitting = false
	add_child(_leaves)


func _me():
	if game == null or not multiplayer.has_multiplayer_peer():
		return null
	var p = game.players_by_peer.get(Net.my_id())
	return p if p != null and is_instance_valid(p) else null


## The buttons this client holds right now (as game.gd sends them), plus a screenshot pose's.
func local_buttons() -> int:
	var b := pose_b
	if game == null or (game.hud != null and game.hud.blocking()) or not get_window().has_focus():
		return b
	for pair in [["grab", 2], ["slap", 4], ["rotate", 64], ["sprint", 16], ["reload", 128], ["crouch", 256], ["jump", 1]]:
		if InputMap.has_action(pair[0]) and Input.is_action_pressed(pair[0]):
			b |= pair[1]
	return b


func _process(dt: float) -> void:
	if Net.dedicated or game == null or map == null:
		return
	_cl_t += dt
	if Net.lab == "paintball_sfx_client" and multiplayer.has_multiplayer_peer() and not multiplayer.is_server():
		_lab_rep_t -= dt
		if _lab_rep_t <= 0.0:
			_lab_rep_t = 0.5
			rpc_id(1, "_lab_heard", AudioS.tally.duplicate())
	# Tracers in flight
	var keep: Array = []
	for f in _flying:
		f[4] = float(f[4]) + dt
		var k: float = clampf(float(f[4]) / float(f[5]), 0.0, 1.0)
		var from: Vector3 = f[2]
		var to: Vector3 = f[3]
		var pos := from.lerp(to, k) + Vector3.DOWN * sin(k * PI) * float(f[11])
		var ball = f[0]     # (untyped: a refused shot of mine is cut, local_shot.gd frees its nodes)
		var streak = f[1]
		if is_instance_valid(ball):
			ball.global_position = pos
		if is_instance_valid(streak):
			var tail := from.lerp(to, maxf(0.0, k - 0.3))
			var L := tail.distance_to(pos)
			streak.visible = L > 0.2 and not streak.has_meta("hidden")
			if streak.visible:
				var dirv := (pos - tail).normalized()
				streak.global_transform = Transform3D(Basis.looking_at(dirv, Vector3.UP if absf(dirv.y) < 0.95 else Vector3.RIGHT), (pos + tail) * 0.5)
				streak.scale = Vector3(1, 1, L)
		if k >= 1.0:
			if is_instance_valid(ball):
				ball.queue_free()
			if is_instance_valid(streak):
				streak.queue_free()
			_land(f)
		else:
			keep.append(f)
	_flying = keep
	# Sprinkler jets
	for i in _jets.size():
		var on := _cl_sprk >= 0.0
		var a := jet_angle(i, _cl_sprk) if on else 0.0
		var dir := Vector3(cos(a), 0, sin(a))
		var s: Vector3 = map.sprinklers[i]
		for k in _jets[i].size():
			var mi: MeshInstance3D = _jets[i][k]
			mi.visible = on
			if on:
				var f: float = (k + 1) / 12.0
				mi.global_position = s + dir * map.jet_len * f + Vector3.UP * (0.3 + sin(f * PI) * 1.4)
				mi.scale = Vector3.ONE * (0.6 + f)
	# Everyone's marker, crouch pose and big head
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var st: Dictionary = _st.get(pid, {})
		var wid: String = Guns.IDS[int(st.get("w", 0))]
		var is_out: bool = (int(st.get("fl", 0)) & 1) != 0
		var g = _guns.get(p.eid)
		if g == null or not is_instance_valid(g[0]) or g[1] != wid:
			if g != null and is_instance_valid(g[0]):
				g[0].queue_free()
			var nd := Node3D.new()
			nd.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF   # posed every frame (pb_grip.gd): rides the drawn body
			p.add_child(nd)
			Build.add_parts(nd, gun_parts(wid, TEAM_COLORS[maxi(0, p.team) % 2], true), true)
			nd.position = Vector3(0.36, 0.28, -0.32)
			var grip = g[2] if g != null and g.size() > 2 and is_instance_valid(g[2]) else null
			if grip == null:
				grip = _make_grip(p)
			if grip != null:
				grip.gun = nd
				grip.kind = wid
			g = [nd, wid, grip]
			_guns[p.eid] = g
		var shown: bool = not st.is_empty() and not is_out and not (int(p.net_flags) & 1)
		var knocked: bool = (int(p.net_flags) & 2) != 0
		g[0].visible = shown and (not knocked or g[2] == null)   # (knocked flat: the marker is out of your hands)
		var crouch: bool = (int(st.get("fl", 0)) & 4) != 0 and not is_out and not knocked
		if g[2] != null and is_instance_valid(g[2]):
			# The two-handed hold (pb_grip.gd): on while the marker is out and you're on your feet.
			g[2].active = shown and not knocked
			var want := asin(clampf(float(st.get("ay", 0.0)), -1.0, 1.0))
			if pid == Net.my_id() and game.rig != null and game.rig.cam != null:
				want = asin(clampf(-game.rig.cam.global_basis.z.y, -1.0, 1.0))   # my own: the camera, no lag
			g[2].pitch = lerpf(float(g[2].pitch), want, clampf(dt * 14.0, 0.0, 1.0))
		if crouch:
			var anim := "crouch-walk" if float(p.get("_speed")) > 0.6 else "crouch"
			if str(p.get_meta("anim_override", "")) != anim:
				p.set_meta("anim_override", anim)
			g[0].position = Vector3(0.36, -0.05, -0.32)
		elif p.has_meta("anim_override"):
			p.remove_meta("anim_override")
			g[0].position = Vector3(0.36, 0.28, -0.32)
		_scale_head(p, 2.6 if p.team >= 0 and p.team < 2 and _cl_heads[p.team] else 1.0, dt)
	_local_shooter(dt)


## The two-handed marker hold for a character (pb_grip.gd under its skeleton); null for the old capsule body.
func _make_grip(p):
	var ch = p.get("_char")
	if ch == null or not is_instance_valid(ch):
		return null
	var sks: Array = (ch as Node).find_children("*", "Skeleton3D", true, false)
	if sks.is_empty():
		return null
	var grip := PbGrip.new()
	grip.name = "PbGrip"
	grip.body = p
	(sks[0] as Skeleton3D).add_child(grip)
	return grip


## Own player, every frame: the shoulder camera, the aim-down-sights zoom on the class's curve (the rig
## doesn't ease it again), recoil recovery and the hit nudge, controller aim slowdown over an enemy.
## The shots themselves are predicted on the physics frame of the press: local_input_bits / _pb_local.
func _local_shooter(dt: float) -> void:
	var rig = game.rig
	if rig == null:
		return
	var me = _me()
	var st: Dictionary = _st.get(Net.my_id(), {}) if multiplayer.has_multiplayer_peer() else {}
	var alive: bool = me != null and not st.is_empty() and not (int(st.fl) & 1) and not Net.spectating
	_gf_ready()
	if _ghm != null:
		_ghm.set_shown(alive and ui != null and ui._layer.visible)
	if not alive:
		rig.shoulder = Vector2.ZERO
		rig.zoom = 0.0
		return
	var b := local_buttons()
	var wd := Guns.w(Guns.IDS[int(st.w)])
	rig.shoulder = Vector2(0.62, 0.12)
	rig.zoom_fov = float(wd.zoom)
	if pose_b != 0 or not _g.has("ads"):   # (screenshot poses: no input frames, the button is the zoom)
		_g.ads = 1.0 if (b & (4 | 64)) != 0 and not (int(me.net_flags) & 2) else 0.0
	rig.zoom_now(float(_g.ads))   # (the class's aim-down-sights curve, weapon_feel.gd: the rig doesn't ease it again)
	if _grc != null:
		_grc.tick(rig, dt, Time.get_ticks_msec() * 0.001)
	if Controls.using_pad and ui != null:
		Recoil.aim_slowdown(rig, dt, ui._over_enemy)
	if _ghm != null and rig.cam != null:
		_ghm.view_cam = rig.cam
		_ghm.view_me = me.global_position


## Spread the crosshair shows for me now (the server's formula, from what this client knows: the same
## aim-down-sights blend, bloom from my own predicted shots).
func my_spread() -> float:
	var me = _me()
	var st: Dictionary = _st.get(Net.my_id(), {}) if multiplayer.has_multiplayer_peer() else {}
	if me == null or st.is_empty():
		return 2.0
	var b := local_buttons()
	var v = me.get("_snd_v")
	var vel: Vector3 = v if v is Vector3 else Vector3.ZERO
	if not me.puppet:
		vel = me.linear_velocity
	var hs := Vector2(vel.x, vel.z).length()
	var ads := (b & (4 | 64)) != 0
	var crouch := (b & 256) != 0 or (int(st.fl) & 16) != 0
	var sprint := (b & 16) != 0 and hs > 4.0 and not ads and not crouch
	return Guns.spread(Guns.IDS[int(st.w)], float(_g.get("ads", 1.0 if ads else 0.0)), crouch, hs, absf(vel.y) > 2.5, sprint, float(_g.get("bloom", 0.0)))


# ------------------------------------------------------------------ the marker in my hands (game feel, client)

## Client: tier-1 local feedback (docs/designs/game_feel_guide.md). On the physics frame my trigger press is
## read (local_input_bits: the frame that input goes out), this client paints its own shot: the hopper
## pop, a paint puff at the muzzle, the ball flying from the muzzle to what the crosshair is on (my own
## spread cone), the recoil kick (weapon_feel.gd patterns), the crosshair's jump and a predicted hit marker
## if my ray meets an enemy I draw. It runs the server's timers (cooldown, magazine, staged reload, the
## class's raise after a sprint, aim-down-sights blend, the input buffer) so it fires when the server will.
## The server still decides hits and paint. My own balls come back from it invisible (they only splat where
## they really land: _c_tr), and _c_refuse cuts a shot I drew that it never fired.
var _g := {}                  # predicted marker state
var _grc = null               # recoil.gd
var _ghm: Control = null      # hitmarker.gd
var _gls: Node = null         # local_shot.gd
var gf_echo := 0              # (labs) my own balls drawn twice
var gf_late := 0              # (labs) my own balls the server fired that I hadn't drawn (shown late)
var gf_dev: Array = []        # (labs) [shot number, pellet, WF.dev_of offset] of my own predicted balls
var gf_refused := 0           # (labs)
var gf_press := {}            # (labs) the press being timed: {"us", "f"}
var gf_delays: Array = []     # (labs) [usec from the press to the shot's puff + sound, physics frames]


func _gf_ready() -> void:
	if _ghm != null or Net.dedicated:
		return
	_grc = Recoil.new()
	_gls = LocalShot.new()
	_gls.name = "GunFeelShots"
	add_child(_gls)
	_ghm = Hitmarker.attach(self, 2)
	_ghm.sound_cb = _gf_sound


## The marker sounds: the hit tick (also the predicted one), the headshot ding, the elimination confirm.
func _gf_sound(kind: int) -> void:
	match kind:
		Hitmarker.HEAD:
			AudioS.ui("pnt_head", 0.9)
		Hitmarker.KILL, Hitmarker.HEAD_KILL:
			AudioS.ui("pnt_confirm", 1.0)
		_:
			AudioS.ui("pnt_hit", 0.8)


func local_input_bits(b: int) -> int:
	_pb_local(b | pose_b)
	return b


func _gf_rtt() -> float:
	var mp = multiplayer.multiplayer_peer
	if multiplayer.is_server() or not (mp is ENetMultiplayerPeer):
		return 0.0
	var pp: ENetPacketPeer = (mp as ENetMultiplayerPeer).get_peer(1)
	return pp.get_statistic(ENetPacketPeer.PEER_ROUND_TRIP_TIME) * 0.001 if pp != null else 0.0


func _pb_local(b: int) -> void:
	if Net.dedicated or Net.spectating or game == null or map == null or not multiplayer.has_multiplayer_peer():
		return
	var me = _me()
	var st: Dictionary = _st.get(Net.my_id(), {})
	if me == null or st.is_empty() or (int(st.fl) & 1):
		_g.erase("ads")
		return
	_gf_ready()
	var g := _g
	var dt := 1.0 / float(Engine.physics_ticks_per_second)
	g.t = float(g.get("t", 0.0)) + dt
	var t: float = g.t
	var prev := int(g.get("prev", 0))
	var pressed := b & ~prev
	if (prev & 2) and not (b & 2):
		var rels: Array = g.get_or_add("rels", [])
		rels.append(Time.get_ticks_usec())
		if rels.size() > 8:
			rels.pop_front()
	g.prev = b
	var wid: String = Guns.IDS[int(st.w)]
	if wid != str(g.get("w", "")):   # (a new weapon: its magazine, from the state)
		g.w = wid
		pred_mag = int(st.mag)
		g.res = int(st.res)
		g.rl = 0.0
	var wd := Guns.w(wid)
	if pred_mag < 0:
		pred_mag = int(st.mag)
		g.res = int(st.res)
	var knocked := (int(me.net_flags) & 2) != 0
	var buf: Dictionary = g.get_or_add("buf", {})
	if pressed & 2:
		WF.buf_press(buf, "fire", t)
		if not gf_press.is_empty() and int(gf_press.get("f", -1)) < 0:
			gf_press.f = Engine.get_physics_frames()
	if pressed & 128:
		WF.buf_press(buf, "reload", t)
	g.cd = maxf(-dt, float(g.get("cd", 0.0)) - dt)
	var ads_on := (b & (4 | 64)) != 0 and not knocked
	g.ads = WF.ads_step(float(g.get("ads", 0.0)), ads_on, WF.PAINTBALL, wid, dt)
	if t - float(g.get("bt", -9.0)) > Guns.BLOOM_HOLD:
		g.bloom = maxf(0.0, float(g.get("bloom", 0.0)) - Guns.BLOOM_DECAY * dt)
	# the run, as the server's
	if b & 2:
		g.nosprint = t + 0.35
	var mv := Input.get_vector("move_left", "move_right", "move_up", "move_down")
	var run: bool = (b & 16) != 0 and mv.length() > 0.3 and not ads_on and not (b & 256) and t >= float(g.get("nosprint", -9.0))
	if bool(g.get("run", false)) and not run:
		g.raise = maxf(float(g.get("raise", 0.0)), float(WF.cls(WF.PAINTBALL, wid).raise))
	elif run and not bool(g.get("run", false)) and float(g.get("rl", 0.0)) > 0.0:
		g.rl = 0.0
	g.run = run
	g.raise = maxf(0.0, float(g.get("raise", 0.0)) - dt)
	# the reload (staged: the paint counts when the hopper goes back on)
	if float(g.get("rl", 0.0)) > 0.0:
		g.rl = float(g.rl) - dt
		if not bool(g.get("rl_in_done", true)) and float(wd.reload) - float(g.rl) >= float(g.rl_in):
			g.rl_in_done = true
			var take := mini(int(wd.mag) - pred_mag, int(g.get("res", 0)))
			pred_mag += maxi(0, take)
			g.res = int(g.get("res", 0)) - maxi(0, take)
			_gls.end()
			_gls.sound("pnt_reload_done", 0.8)
		if float(g.rl) <= 0.0:
			g.rl = 0.0
			g.rl_end = t
	elif int(g.get("res", 0)) > 0 and pred_mag < int(wd.mag) and (WF.buf_want(buf, "reload", t) or pred_mag == 0):
		WF.buf_take(buf, "reload")
		g.rl = float(wd.reload)
		g.rl_in = float(WF.reload_plan(WF.PAINTBALL, wid, float(wd.reload))["in"])
		g.rl_in_done = false
		g.rl_seen_by = t + 0.5 + _gf_rtt()
		g.anim = ["reload", Time.get_ticks_msec() * 0.001]
		_gls.end()
		_gls.sound("pnt_reload", 0.8)
	# the trigger
	var fresh := WF.buf_want(buf, "fire", t)
	if not ((b & 2) or fresh) or float(g.cd) > 0.0 or float(g.raise) > 0.0:
		return
	var reloading: bool = float(g.get("rl", 0.0)) > 0.0 or (bool(g.get("srv_rl", false)) and t - float(g.get("rl_end", -9.0)) > 0.6)
	if reloading or knocked:
		WF.buf_take(buf, "fire")
		return
	if pred_mag > 0:
		WF.buf_take(buf, "fire")
		g.cd = float(g.cd) + float(wd.cd)
		pred_mag -= 1
		var fl: Array = g.get_or_add("fly", [])
		fl.append(Time.get_ticks_msec())
		if fl.size() > 24:
			fl.pop_front()
		_pb_shoot(me, st, wid, wd, t)
	elif int(g.get("res", 0)) <= 0:
		WF.buf_take(buf, "fire")
		g.cd = 0.4
		_gls.end()
		_gls.sound("pnt_empty", 0.7)


## Balls of mine on their way to the server (fired within the last round trip): a state can't show them yet.
func _pb_in_flight() -> int:
	var lim := Time.get_ticks_msec() - int((_gf_rtt() + 0.05) * 1000.0)
	var n := 0
	for ms in _g.get("fly", []):
		if int(ms) > lim:
			n += 1
	return n


## One shot of mine, right now: the same two rays as the server's shoot() (camera ray through my cone to
## what the crosshair is on, then muzzle to there), against what I draw.
func _pb_shoot(me, st: Dictionary, wid: String, wd: Dictionary, t: float) -> void:
	var g := _g
	var rig = game.rig
	if rig == null or rig.cam == null:
		return
	var sn: int = _gls.begin()
	var cam: Vector3 = rig.cam.global_position
	var aim: Vector3 = rig.aim()
	var vel: Vector3 = me.get("_snd_v") if me.get("_snd_v") is Vector3 else Vector3.ZERO
	var hs := Vector2(vel.x, vel.z).length()
	var crouch := (int(g.prev) & 256) != 0 or (int(st.fl) & 16) != 0
	var spread_deg := Guns.spread(wid, float(g.ads), crouch, hs, absf(vel.y) > 2.5, bool(g.get("run", false)), float(g.get("bloom", 0.0)))
	var muzzle := _pb_muzzle(me, aim)
	var space := get_world_3d().direct_space_state
	var rids: Array = []
	for q in game.players_by_peer.values():
		if is_instance_valid(q):
			rids.append(q.get_rid())
	var hit := false
	var widx := Guns.IDS.find(wid)
	for k in int(wd.pellets):
		var d := Guns.cone(aim, spread_deg, WF.shot_rng(Net.my_id(), sn, k))   # (the server rolls the same: shoot())
		if Net.lab != "":
			gf_dev.append([sn, k, WF.dev_of(aim, d)])
			if gf_dev.size() > 128:
				gf_dev.pop_front()
		if _cl_wind != Vector3.ZERO:
			d = (d + _cl_wind * 0.004).normalized()
		var skip := maxf(0.0, (me.global_position - cam).dot(d) - 0.6)
		var c0 := cam + d * skip
		var c1 := cam + d * float(wd.range)
		var wh := paint_ray(space, c0, c1, rids)
		var target: Vector3 = wh["position"] if not wh.is_empty() else c1
		var best_t := 1.0 if wh.is_empty() else c0.distance_to(target) / c0.distance_to(c1)
		var on := false
		for q in game.players_by_peer.values():
			if not is_instance_valid(q) or q == me or q.team == me.team or q.team < 0:
				continue
			var qs: Dictionary = _st.get(q.peer_id, {})
			if qs.is_empty() or (int(qs.fl) & 1):
				continue
			var h := Guns.capsule_hit(c0, c1, q.global_position, q.global_basis.y, (int(qs.fl) & 4) != 0, q.team < 2 and _cl_heads[q.team])
			if not h.is_empty() and float(h.t) < best_t:
				best_t = h.t
				target = h.p
				on = true
		hit = hit or on
		var n: Vector3 = wh.get("normal", Vector3.UP) if not wh.is_empty() else Vector3.UP
		_start_tracer(muzzle, target, n, clampi(me.team, 0, 1), widx, 0, Vector3.INF, wh.is_empty() and not on, 1)
		var fl: Array = _flying[-1]
		_gls.track(fl[0], "tracer", float(fl[5]))
		_gls.track(fl[1], "streak", float(fl[5]))
	if not _headless():
		Fx.spawn(self, "poof", muzzle, 0.12)   # (the paint puff at the muzzle)
	_gls.track(null, "flash", 0.1)
	_gls.sound(FIRE_SFX[clampi(widx, 0, 2)], 0.95)
	_gls.end()
	if not gf_press.is_empty() and not gf_press.has("done"):
		gf_press.done = true
		gf_delays.append([Time.get_ticks_usec() - int(gf_press.us), Engine.get_physics_frames() - int(gf_press.get("f", Engine.get_physics_frames()))])
	if hit:
		_ghm.predict(Hitmarker.window_for(_gf_rtt()))
	_ghm.pulse()
	_grc.shot(rig, WF.PAINTBALL, wid, Time.get_ticks_msec() * 0.001, lerpf(1.0, WF.ADS_RECOIL, float(g.ads)))
	g.bloom = minf(float(wd.bloom_max), float(g.get("bloom", 0.0)) + float(wd.bloom))
	g.bt = t
	_last_local_shot = Time.get_ticks_msec() * 0.001
	if ui != null:
		ui.on_shot()


func _headless() -> bool:
	return DisplayServer.get_name() == "headless"


func _pb_muzzle(me, aim: Vector3) -> Vector3:
	var g = _guns.get(me.eid)
	if g != null and is_instance_valid(g[0]) and (g[0] as Node3D).is_visible_in_tree():
		var gn: Node3D = g[0]
		return gn.global_position - gn.global_basis.z.normalized() * 0.5
	var f := Vector3(aim.x, 0, aim.z).normalized()
	return me.global_position + Vector3.UP * 0.35 + f * 0.45 + f.cross(Vector3.UP) * 0.28


@rpc("authority", "call_remote", "reliable")
func _c_refuse(why: int, mag: int, fired: int, res := -1) -> void:
	_gf_ready()
	if _gls == null:
		return
	var cut := 0
	if why == 0:
		# (the release it answers is at least a few frames old; a fresher one it can't have seen yet. 0.3 x the
		# round trip: ENet's estimate runs high on a busy machine, and a too-strict cut-off would miss the release)
		var lim := Time.get_ticks_usec() - int(maxf(0.012, _gf_rtt() * 0.3) * 1e6)
		var at := 0
		for r in _g.get("rels", []):
			if int(r) <= lim:
				at = int(r)
		if at > 0:
			cut = _gls.refuse_at(fired, at)
	else:
		gf_refused += 1
		cut = _gls.refuse(fired, 0.0)
		pred_mag = mag
		if res >= 0:
			_g.res = res
		if why == 2:
			_g.srv_rl = true
	if cut > 0 and _ghm != null:
		_ghm.cancel_pending()


## BIG HEAD: scale the character's head bone (the Kenney rigs have one). Eases in and out.
func _scale_head(p, want: float, dt: float) -> void:
	var cur: float = _head_s.get(p.eid, 1.0)
	if is_equal_approx(cur, want) and is_equal_approx(want, 1.0):
		return
	cur = move_toward(cur, want, dt * 4.0)
	_head_s[p.eid] = cur
	var sk = p.get_meta("pb_skel") if p.has_meta("pb_skel") else null
	if sk == null or not is_instance_valid(sk):
		var found: Array = p.find_children("*", "Skeleton3D", true, false)
		if found.is_empty():
			return
		sk = found[0]
		p.set_meta("pb_skel", sk)
		p.set_meta("pb_head", sk.find_bone("head"))
	var bi: int = p.get_meta("pb_head", -1)
	if bi >= 0:
		sk.set_bone_pose_scale(bi, Vector3.ONE * cur)


func _exit_tree() -> void:
	if ui != null and is_instance_valid(ui):
		ui.restore()
	if game != null and game.rig != null:
		game.rig.shoulder = Vector2.ZERO
		game.rig.zoom = 0.0


# ------------------------------------------------------------------ the lobby's paint-marker toys (scripts/lobby/toys.gd)

## The old arcing-blob aim, kept for the lobby toys: yaw from the camera, elevation from the camera pitch,
## snapped onto an enemy in front of you; with `target` (the crosshair point) the shot arcs to it.
static func aim_shot(origin: Vector3, aim: Vector3, my_team: int, cands: Array, space: PhysicsDirectSpaceState3D, exclude: Array, target = null, speed := SHOT_SPEED, g := SHOT_G) -> Array:
	var flat := Vector3(aim.x, 0, aim.z)
	if flat.length() < 0.05:
		flat = Vector3(0, 0, -1)
	flat = flat.normalized()
	var pitch := asin(clampf(aim.y, -1.0, 1.0))
	var elev := clampf(pitch + deg_to_rad(ELEV_BIAS), deg_to_rad(-14.0), deg_to_rad(40.0))
	var aimed := Vector3.ZERO
	if target is Vector3:
		aimed = Aim.launch_dir(origin, target, speed, g, 0.0, false, flat)
		elev = asin(clampf(aimed.y, -1.0, 1.0))
	var best = null
	var ba := deg_to_rad(ASSIST_DEG)
	for c in cands:
		if not is_instance_valid(c):
			continue
		if not c.has_meta("assist_target") and (c.team == my_team or c.team < 0 or (int(c.net_flags) & 8)):
			continue
		var to: Vector3 = c.global_position + Vector3.UP * 0.2 - origin
		var tf := Vector3(to.x, 0, to.z)
		var d := tf.length()
		if d < 0.5 or d > ASSIST_RANGE:
			continue
		var ang := flat.angle_to(tf / d)
		if ang >= ba or elev > deg_to_rad(18.0):
			continue
		var rq := PhysicsRayQueryParameters3D.create(origin, origin + to)
		rq.exclude = exclude + [c.get_rid()]
		rq.collision_mask = 1
		var hit := space.intersect_ray(rq)
		if not hit.is_empty() and not (hit["collider"] is RigidBody3D and not hit["collider"].freeze):
			continue
		ba = ang
		best = c
	if best != null:
		var to: Vector3 = best.global_position + Vector3.UP * 0.2 - origin
		var tf := Vector3(to.x, 0, to.z)
		var dx := tf.length()
		var v2 := SHOT_SPEED * SHOT_SPEED
		var disc := v2 * v2 - SHOT_G * (SHOT_G * dx * dx + 2.0 * to.y * v2)
		var a := atan2(to.y, dx)
		if disc > 0.0:
			a = atan((v2 - sqrt(disc)) / (SHOT_G * dx))
		var f: Vector3 = tf / dx
		return [(f * cos(a) + Vector3.UP * sin(a)).normalized(), best]
	if target is Vector3:
		return [aimed, null]
	return [(flat * cos(elev) + Vector3.UP * sin(elev)).normalized(), null]


static func _seg_seg_dist(p1: Vector3, q1: Vector3, p2: Vector3, q2: Vector3) -> float:
	var pts := Geometry3D.get_closest_points_between_segments(p1, q1, p2, q2)
	return (pts[0] as Vector3).distance_to(pts[1])


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your base (spawn). Out this round: the deck. Not a free retreat to the paint bucket in a firefight.
func unstuck_point(p) -> Vector3:
	if out.get(p.peer_id, false) or _out_t.has(p.peer_id):
		return _deck_point(1.0)
	return super(p)


func unstuck_allowed(p) -> String:
	if out.get(p.peer_id, false):
		return ""
	for o in players():
		if o != p and o.team != p.team and not out.get(o.peer_id, false) and o.global_position.distance_to(p.global_position) < 10.0:
			return "Enemies nearby: no free trips back to base."
	return ""
