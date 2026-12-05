extends "res://scripts/modes/round_mode.gd"
## TEIEN SENTAI YARDRANGER vs KAIJU: a SmuckoDome mini-game (1 vs All). Design: docs/designs/sentai_kaiju.md.
##
## One round is one TV episode: a rubber-suit kaiju (the IT) attacks a cardboard model city, the squad fights
## it on foot (punches, combos, poses that set off coloured explosions), it grows giant (KYODAIKA), the squad
## presses {use} together to combine (GATTAI) into DAI-YARDOH, each hero driving one limb, and the robot
## fights the giant until it kneels and the squad lands the FINAL ATTACK together. The kaiju wins by
## flattening enough of the city (anyone's collateral counts).
##
## Wire format: giants and the robot are not entities. The players' own bodies are parked (frozen kinematic)
## inside them, so their snapshots carry the position and each pilot's camera follows its own body. The rest
## is one small state dict at 15 Hz (_c_st), reliable one-offs for captions/effects/sounds (_c_cap, _c_fx, _c_snd),
## and the full list of flattened buildings whenever it changes (_c_flat_all). The city is built in build_static.
##
## Sound (audio/st_*, made by games/sentai/gen_sfx.py): one-off actions go out as reliable _c_snd messages from
## the server (_snd / _snd_ui) so every client hears them; anything a client already draws from the state
## (footsteps, limbs locking on, the saber, the beat, buildings falling) is timed on the client (_play).
## Voices (audio/st_vo_*, made by games/sentai/gen_voices.py with VOICEVOX; credits in audio/CREDITS.txt): each
## hero colour slot has its own voice in both squads (VOICE), the squad's big calls are RED's, then the kaiju's and
## the narrator's lines. Timed ones go through _snd_later.

const META := {
	"id": "sentai",
	"name": "SENTAI vs KAIJU",
	"type": "1 vs All",
	"quick": false,
	"music": "sporty",
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Kaiju: flatten the cardboard city. Squad: knock the kaiju down, combine into DAI-YARDOH and land the FINAL ATTACK together.",
		"how": [
			"Squad on foot: {slap} punch (3 fast = COMBO), {use} POSE (explosion + power-up). Kaiju: {slap} swipe, {use} tail stomp.",
			"It grows giant: every hero presses {use} on the beat, TOGETHER, to GATTAI. Each of you drives one limb.",
			"Legs: {move} (both legs must agree). Arms: {slap} punch, {grab} block. Head / cannon: {slap} fire where you aim.",
			"Giant kaiju: {slap} claw, {use} sneeze beam, {jump} body slam. Down on its knees? Everyone {use} together: FINAL ATTACK!",
		],
		"tip": "Every building DAI-YARDOH steps on counts for the kaiju. Legs, please talk to each other.",
		"team": "1 vs All",
	},
	"shot_cam": "26,22,34,0,2,0",
	"labs": ["sentai_city", "sentai_foot", "sentai_grow", "sentai_combine", "sentai_robot", "sentai_finish", "sentai_scale", "sentai_net", "sentai_voices"],
}

const Look = preload("res://games/sentai/look.gd")
const SentaiUI = preload("res://games/sentai/ui.gd")
const Interp = preload("res://scripts/interp.gd")
const Audio = preload("res://scripts/audio.gd")
const MusicLib = preload("res://scripts/music.gd")

# ------------------------------------------------------------------ tuning
const EPISODE_T := 120.0
const CITY_TARGET := 0.55        # share of the city's value flattened = kaiju win
const GROW_TIME := 45.0          # the grow meter fills on its own in this long ...
const GROW_PER_CITY := 1.6       # ... plus this much per share of the city flattened
const GROW_ANIM := 3.0
const GIANT_Y := 6.0             # a parked body sits this high inside its giant (the camera follows it)
const GIANT_SCALE := 5.0
const SMALL_HP := [60.0, 16.0]   # base + per hero in the squad
const GIANT_HP := [120.0, 40.0]
const PUNCH := 5.0
const COMBO_BONUS := 8.0
const COMBO_T := 1.2
const POSE_CD := 4.0
const POSE_FREEZE := 0.7
const POSE_BUFF := 4.0
const TEAM_POSE_DMG := 10.0
const SWIPE_CD := 0.6
const STOMP_CD := 3.0
const BEAT := 1.5                # the sync ring's period
const SYNC_WIN := 1.0            # everyone's press within this (s) = in sync ...
const SYNC_WIN_LATE := 2.0       # ... this after SYNC_LOOSEN s of trying
const SYNC_LOOSEN := 12.0
const SYNC_FORCE := 20.0         # the producer gives up: combine anyway
const ASSEMBLE_T := 3.0
const COMBINE_CD := 10.0         # after the robot falls apart
const ROBOT_HP := 100.0
const ROBOT_SPEED := 3.4
const ROBOT_TURN := 1.4
const TRIP_T := 0.6
const TRIP_STAGGER := 1.5
const ARM_CD := 0.55
const ARM_REACH := 8.5
const ARM_DMG := 6.0
const DOUBLE_T := 0.45
const DOUBLE_DMG := 10.0
const BEAM_CD := 2.2
const BEAM_DMG := 5.0
const CANNON_CD := 1.4
const CANNON_DMG := 3.0
const GIANT_SPEED := 3.6
const CLAW_CD := 1.0
const CLAW_DMG := 7.0
const SNEEZE_CD := 8.0
const SNEEZE_DMG := 13.0
const SLAM_CD := 5.0
const SLAM_DMG := 6.0
const DOWN_T := 8.0
const FINISH_MAJORITY_AT := 4.0  # seconds into the down window: a majority of the pilots is enough
const FINISH_ANIM := 2.6
const FILL_TO := 6               # filler bots make up a full episode (1 kaiju + 5 heroes)
const FILLER_NAMES := ["Suit Actor", "Boom Mic", "Key Grip", "Stunt Double", "Extra #2", "Gaffer", "Script Girl", "Pyro Guy", "Cue Cards", "Craft Services", "Clapper", "Wire Guy"]

const SLOTS := ["head", "arm_r", "arm_l", "leg_r", "leg_l", "cannon"]
const SLOT_NAMES := {"head": "HEAD", "arm_r": "RIGHT ARM", "arm_l": "LEFT ARM", "leg_r": "RIGHT LEG", "leg_l": "LEFT LEG", "cannon": "CANNON"}
const PAL := [
	[Color(0.92, 0.12, 0.1), Color(0.12, 0.35, 0.95), Color(1.0, 0.82, 0.08), Color(0.1, 0.72, 0.25), Color(1.0, 0.45, 0.75), Color(0.95, 0.75, 0.25)],
	[Color(0.12, 0.12, 0.14), Color(0.95, 0.95, 0.97), Color(1.0, 0.5, 0.1), Color(0.55, 0.2, 0.85), Color(0.7, 0.72, 0.78), Color(0.95, 0.75, 0.25)],
]
const COLOR_NAMES := [["RED", "BLUE", "YELLOW", "GREEN", "PINK", "GOLD"], ["BLACK", "WHITE", "ORANGE", "PURPLE", "SILVER", "GOLD"]]
## Each colour slot's voice, the same in both squads (BLACK speaks like RED): st_vo_<voice>_kiai / _yatta / _nani.
## red 青山龍星 熱血 (also every big squad call), blue 白上虎太郎, yellow 九州そら, green 冥鳴ひまり, pink 四国めたん,
## gold 青山龍星 不機嫌. Roll calls are per colour: st_vo_call_<colour name>. Kaiju 玄野武宏, narrator 麒ヶ島宗麟.
const VOICE := ["red", "blue", "yellow", "green", "pink", "gold"]
const ROLL_CALL_P := 0.35        # a pose shouts the hero's roll call (else a kiai); always on their first pose
const KAIJU := [   # name, skin, belly, spikes
	["MOWGARON", Color(0.3, 0.55, 0.22), Color(0.75, 0.8, 0.45), Color(0.9, 0.85, 0.3)],
	["BINBORAGON", Color(0.35, 0.38, 0.45), Color(0.6, 0.62, 0.6), Color(0.2, 0.6, 0.3)],
	["SPRINKLOID", Color(0.2, 0.45, 0.65), Color(0.6, 0.85, 0.95), Color(0.95, 0.95, 1.0)],
	["GNOMEGUL", Color(0.75, 0.25, 0.2), Color(0.95, 0.8, 0.6), Color(0.25, 0.4, 0.85)],
	["HOSEDRA", Color(0.2, 0.6, 0.35), Color(0.9, 0.9, 0.5), Color(0.95, 0.5, 0.1)],
	["GRILLGANTUA", Color(0.25, 0.22, 0.2), Color(0.85, 0.45, 0.2), Color(0.95, 0.25, 0.1)],
]

# ------------------------------------------------------------------ the level
const FLOOR_HALF := 40.0
const CITY_HALF := 30.0
const BLOCK := 12.0
const KAIJU_SPAWN := Vector3(0, 1, -34)
const PLAZA := Vector3(0, 1, 0)

var city: Array = []   # [{p, s, v, hp, up, node, body, rubble}] (every peer, from build_static)
var city_total := 0.0

# ------------------------------------------------------------------ server state
var K := {}            # kaiju pid -> state (see _new_kaiju)
var SQ: Array = []     # squads (see _new_squad)
var HR := {}           # hero pid -> {sq, ci, pose_cd, buff, pose_t, hits, cd}
var _prev := {}        # pid -> last buttons
var _now := 0.0        # seconds into this episode's play
var _flat := 0.0       # city value flattened
var _flat_list: Array = []
var _send_t := 0.0
var _fill: Array = []  # filler bot pids
var _lab_host_bot := false
var _ending := -1.0    # > 0: the round ends when it runs out (the explosion plays first)
var _end_ids: Array = []
var kaiju_names := {}  # pid -> name index this episode
var _ep := 0

# stats (awards)
var dealt := {}
var poses := {}
var collateral := {}
var smashed := {}
var trips := {}
var finishers := {}
var combos := {}

# ------------------------------------------------------------------ client state
var _cl := {}
var _ui = null
var _ui_layer: CanvasLayer = null
var _kmodels := {}     # pid -> {node, scl, grow_t, st, swipe_n, sw_t, breath_n, br_t, last, walk}
var _robots := {}      # squad index -> {node, pos, yaw, pc, punch, t}
var _hidden := {}      # pid -> true (body hidden this frame)
var _suited := {}      # pid -> [colour html, helmet, belt, saved materials]
var _cl_t := 0.0
var _cam_big := false
var _theme_on := false
var _theme_player: AudioStreamPlayer = null
var _cl_flat := {}     # building index -> true (shown flattened)
var lab_c := {}        # (net lab, client side) what the client saw
var snd_n := {}        # event -> times this peer played it (labs count these: Audio is silent there)
var _beat_i := -1      # the sync ring's last beat (a tick each beat while my squad's window is open)
var _beat_rt := 0.0
var _beat_last_rt := -1.0
var _lit_n := 0        # lit pips in my squad's window (a chime per new one)


func _init() -> void:
	round_time = EPISODE_T
	cam_dist = 9.0
	cam_pitch = -25.0
	spawn_center = PLAZA
	countdown_freeze = true


func pname_of(pid: int) -> String:
	var p = game.players_by_peer.get(pid) if game != null else null
	if p != null and is_instance_valid(p) and not Net.players.has(pid):
		return str(p.pname)
	return super(pid)


# ================================================================== the level (every peer)

func build_static() -> void:
	# The TV studio stage and the city's base board.
	Build.box(self, Vector3(FLOOR_HALF * 2 + 20, 1, FLOOR_HALF * 2 + 20), Vector3(0, -0.5, 0), Color(0.18, 0.18, 0.2))
	Build.box(self, Vector3(CITY_HALF * 2 + 6, 0.06, CITY_HALF * 2 + 6), Vector3(0, 0.03, 0), Color(0.42, 0.42, 0.45), Vector3.ZERO, false)
	# Sidewalk squares under each block (painted card).
	var rng := RandomNumberGenerator.new()
	rng.seed = 7041
	var tints := [Color(0.78, 0.62, 0.42), Color(0.7, 0.55, 0.38), Color(0.82, 0.78, 0.7), Color(0.72, 0.74, 0.78), Color(0.85, 0.7, 0.55), Color(0.6, 0.66, 0.72)]
	for bx in range(-2, 3):
		for bz in range(-2, 3):
			var c := Vector3(bx * BLOCK, 0, bz * BLOCK)
			Build.box(self, Vector3(BLOCK - 3.2, 0.12, BLOCK - 3.2), c + Vector3(0, 0.06, 0), Color(0.62, 0.62, 0.6), Vector3.ZERO, false)
			if bx == 0 and bz == 0:
				_plaza(c)
				continue
			if (bx == -1 and bz == 1) or (bx == 2 and bz == -1):
				_park_block(c)
				continue
			if (bx == 1 and bz == -1):
				_tower(c, 10.5, Color(0.75, 0.75, 0.8), rng)   # SMUCKO TOWER
				continue
			for lx in [-1, 1]:
				for lz in [-1, 1]:
					var fp := Vector3(rng.randf_range(2.6, 3.8), 0, rng.randf_range(2.6, 3.8))
					var h := rng.randf_range(2.0, 7.0) * (1.25 if absi(bx) + absi(bz) <= 2 else 1.0)
					var at := c + Vector3(lx * 2.2, 0, lz * 2.2)
					_building(at, Vector3(fp.x, h, fp.z), tints[rng.randi() % tints.size()])
	_backdrop()
	wall_in(Vector3(-FLOOR_HALF, -1, -FLOOR_HALF), Vector3(FLOOR_HALF, 30, FLOOR_HALF))


func _building(at: Vector3, s: Vector3, tint: Color) -> void:
	var i := city.size()
	var body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = s
	cs.shape = sh
	body.add_child(cs)
	body.position = at + Vector3(0, s.y * 0.5, 0)
	add_child(body)
	var node: Node3D = null
	var rubble: Node3D = null
	if not Net.dedicated:
		node = Node3D.new()
		node.position = at
		add_child(node)
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = s
		mi.mesh = bm
		mi.position.y = s.y * 0.5
		mi.material_override = Look.building_mat(tint)
		Build.ink(mi, maxf(s.x, s.z), s * 0.5)
		node.add_child(mi)
		Look.part(node, Look.boxm(Vector3(s.x + 0.2, 0.18, s.z + 0.2)), Vector3(0, s.y + 0.09, 0), tint.darkened(0.25))
		if s.y > 5.0:   # a water tank / antenna on the tall ones
			Look.part(node, Look.cylm(0.35, 0.35, 0.7), Vector3(s.x * 0.2, s.y + 0.5, 0), Color(0.55, 0.4, 0.3))
		rubble = Node3D.new()
		rubble.position = at
		rubble.visible = false
		add_child(rubble)
		Look.part(rubble, Look.boxm(Vector3(s.x * 1.15, 0.28, s.z * 1.1)), Vector3(0, 0.14, 0), tint.darkened(0.15), Vector3.ONE, Vector3(0, 12, 3))
		Look.part(rubble, Look.boxm(Vector3(s.x * 0.7, 0.2, s.z * 0.5)), Vector3(0.3, 0.38, -0.2), tint, Vector3.ONE, Vector3(8, -20, -6))
		Look.part(rubble, Look.boxm(Vector3(0.6, 0.5, 0.4)), Vector3(-s.x * 0.3, 0.3, s.z * 0.3), tint.darkened(0.3), Vector3.ONE, Vector3(20, 30, 10))
	var v := s.y * (s.x * s.z) / 10.0
	city.append({"p": at, "s": s, "v": v, "hp": 1 + int(s.y / 3.0), "up": true, "node": node, "body": body, "rubble": rubble})
	city_total += v


func _tower(c: Vector3, h: float, tint: Color, _rng: RandomNumberGenerator) -> void:
	_building(c, Vector3(6.0, h, 6.0), tint)
	if not Net.dedicated:
		Build.paint(self, "SMUCKO TOWER", c + Vector3(0, 0.15, 3.9), 64, Color(1, 1, 1))


func _plaza(c: Vector3) -> void:
	if Net.dedicated:
		return
	Look.part(self, Look.cylm(2.2, 2.4, 0.3), c + Vector3(0, 0.2, 0), Color(0.75, 0.75, 0.72))
	Look.part(self, Look.cylm(1.8, 1.8, 0.05), c + Vector3(0, 0.37, 0), Color(0.35, 0.65, 0.9))
	Build.paint(self, "YARDRANGER HQ", c + Vector3(0, 0.15, 4.0), 56, Color(1, 0.9, 0.3))


func _park_block(c: Vector3) -> void:
	if Net.dedicated:
		return
	Look.part(self, Look.boxm(Vector3(BLOCK - 3.6, 0.14, BLOCK - 3.6)), c + Vector3(0, 0.13, 0), Color(0.35, 0.65, 0.3))
	for k in 5:
		var at := c + Vector3(sin(k * 2.4) * 3.0, 0, cos(k * 1.7) * 3.0)
		Look.part(self, Look.cylm(0.12, 0.15, 1.0), at + Vector3(0, 0.6, 0), Color(0.45, 0.3, 0.2))
		Look.part(self, Look.sph(0.8), at + Vector3(0, 1.5, 0), Color(0.25, 0.55, 0.25))


## The painted backdrop behind the set: sky, mountains, a sun. Cardboard, of course.
func _backdrop() -> void:
	if Net.dedicated:
		return
	var z := -FLOOR_HALF - 6.0
	Look.part(self, Look.boxm(Vector3(130, 40, 0.4)), Vector3(0, 18, z), Color(0.55, 0.78, 0.95))
	for k in 7:
		var w := 22.0 + (k % 3) * 6.0
		Look.part(self, Look.boxm(Vector3(w, w, 0.3)), Vector3(-54 + k * 18, 2.0, z + 0.5), Color(0.35, 0.45, 0.55).lightened(0.05 * (k % 3)), Vector3.ONE, Vector3(0, 0, 45))
	for side in [-1, 1]:   # the side flats: more painted sky and hills, so no camera sees past the set
		Look.part(self, Look.boxm(Vector3(0.4, 40, 110)), Vector3(side * (FLOOR_HALF + 7), 18, 4), Color(0.6, 0.8, 0.95))
		for k in 5:
			var w := 18.0 + (k % 2) * 7.0
			Look.part(self, Look.boxm(Vector3(0.3, w, w)), Vector3(side * (FLOOR_HALF + 6.5), 1.0, -40 + k * 20), Color(0.38, 0.5, 0.42).lightened(0.06 * (k % 2)), Vector3.ONE, Vector3(45, 0, 0))
	Look.part(self, Look.cylm(5, 5, 0.3), Vector3(26, 24, z + 0.6), Color(1.0, 0.6, 0.25), Vector3.ONE, Vector3(90, 0, 0), 0.6)
	for side in [-1, 1]:   # studio light rigs
		Look.part(self, Look.boxm(Vector3(0.4, 14, 0.4)), Vector3(side * (FLOOR_HALF + 2), 7, -FLOOR_HALF + 4), Color(0.15, 0.15, 0.15))
		Look.part(self, Look.boxm(Vector3(1.6, 1.0, 1.0)), Vector3(side * (FLOOR_HALF + 2), 14.2, -FLOOR_HALF + 4), Color(0.2, 0.2, 0.2))


## Footprint distance from a point to building i (0 inside).
func _bdist(i: int, at: Vector3) -> float:
	var b: Dictionary = city[i]
	var p: Vector3 = b.p
	var s: Vector3 = b.s
	var dx := maxf(0.0, absf(at.x - p.x) - s.x * 0.5)
	var dz := maxf(0.0, absf(at.z - p.z) - s.z * 0.5)
	return Vector2(dx, dz).length()


## Shows building i standing or flattened (every peer).
func _show_building(i: int, up: bool, anim := true) -> void:
	var b: Dictionary = city[i]
	b.up = up
	(b.body as StaticBody3D).collision_layer = 1 if up else 0
	(b.body as StaticBody3D).collision_mask = 1 if up else 0
	if b.node == null:
		return
	var node: Node3D = b.node
	var rub: Node3D = b.rubble
	if up:
		node.visible = true
		node.scale = Vector3.ONE
		rub.visible = false
		return
	rub.visible = true
	if anim and node.visible and is_inside_tree():
		var tw := node.create_tween()
		tw.tween_property(node, "scale", Vector3(1.15, 0.05, 1.15), 0.35).set_ease(Tween.EASE_IN)
		tw.tween_callback(func(): node.visible = false)
		var hgt := float((b.s as Vector3).y)
		_play("st_collapse", (b.p as Vector3) + Vector3.UP * 0.5, clampf(0.8 + hgt * 0.12, 0.8, 1.7), clampf(1.2 - hgt * 0.05, 0.85, 1.2))
		var fx := preload("res://scripts/fx.gd")
		fx.spawn(self, "poof", (b.p as Vector3) + Vector3.UP * 0.8, 1.6 + float((b.s as Vector3).y) * 0.2)
	else:
		node.visible = false


# ================================================================== round machine hooks (server)

func server_start() -> void:
	if Net.lab in ["sentai_scale"]:
		_lab_host_bot = true
		_fill_to(12)
	elif Net.lab == "sentai_voices":
		_lab_host_bot = true
		_fill_to(14)   # 2 kaiju + two full squads of 6: every colour slot in both squads
	elif Net.lab in ["sentai_match", "sentai_net"]:
		_lab_host_bot = true
		_fill_to(FILL_TO)
		if Net.lab == "sentai_net":
			_net_wait = true
			return   # the first episode starts when the --join client is in (server_tick)
	elif Net.lab.begins_with("sentai_"):
		_lab_host_bot = true
		_fill_to(6)
	elif Net.lab == "":
		_fill_to(FILL_TO)
	super.server_start()


var _net_wait := false


func server_tick(dt: float) -> void:
	if _net_wait:
		for pid in Net.players:
			if pid != 1 and game.players_by_peer.has(pid):
				_net_wait = false
				for q in [1, pid]:
					it_turns[_it_key(q)] = 9   # (the bots take the kaiju: the client plays a hero)
				super.server_start()
		return
	_later_tick(dt)
	super.server_tick(dt)
	if phase == "countdown":
		_assign_late()
	if Net.lab == "sentai_match" and phase == "done" and not _lab_done:
		var eps: Array = lab_m.get("episodes", [])
		var full := eps.filter(func(e): return e.grew and e.robot).size()
		lab_m["players"] = game.players_by_peer.size()
		lab_m["results_chars"] = results_text().length()
		for k in lab_m.keys():
			if str(k).begins_with("fx_") or k == "captions" or k == "collateral" or k == "arm_hits" or k == "doubles":
				lab_m.erase(k)
		# the host's own screen (a bot hero) heard every phase of the episode
		var missing := _snd_missing(SND_MATCH, snd_n)
		lab_m["snd"] = _snd_short()
		if not missing.is_empty():
			lab_m["snd_missing"] = missing
		_lab_finish(eps.size() == 3 and full >= 2 and int(lab_m.players) == FILL_TO and missing.is_empty(),
			"expected 3 episodes, 2+ with a giant and a robot, 6 players, and every key sound")


## Filler bots (TV crew) so a small lobby still gets a full episode. Not network peers.
func _fill_to(n: int) -> void:
	var have: int = game.players_by_peer.size()
	for pid in Net.players:
		if not game.players_by_peer.has(pid):
			have += 1   # (a person whose body isn't spawned yet: the host at server_start)
	while have > n and not _fill.is_empty():
		var pid: int = _fill.pop_back()
		var b = game.players_by_peer.get(pid)
		game.inputs.erase(pid)
		if b != null and is_instance_valid(b):
			game.despawn(b.eid)
		have -= 1
	while have < n:
		var pid := 940
		while game.players_by_peer.has(pid) or _fill.has(pid):
			pid += 1
		var k := pid - 940
		game.spawn("player", PLAZA + Vector3(k * 1.5 - 4.0, 0.5, 6.0), {"peer": pid, "name": FILLER_NAMES[k % FILLER_NAMES.size()],
			"color": Color.from_hsv(fmod(k * 0.23 + 0.05, 1.0), 0.5, 0.85)})
		_fill.append(pid)
		have += 1


func _next_round() -> void:
	if game != null and game.is_server and Net.lab == "" and round_n > 0:
		_fill_to(FILL_TO)   # people joined: crew goes home (people left: crew steps in)
	super._next_round()


## Kaiju start at the edge of the set ("from the bay"); the squad at HQ in the middle.
func round_spawn(pid: int, i: int) -> Vector3:
	if is_it(pid):
		var k := it_ids().find(pid)
		if Net.lab.begins_with("sentai_shot"):
			return Vector3(0, 1, -7.5)   # (screenshots: the fight starts right by HQ)
		return KAIJU_SPAWN + Vector3((k - (it_ids().size() - 1) * 0.5) * 14.0, 0, 0)
	var a := TAU * i / 12.0
	return PLAZA + Vector3(cos(a) * 3.2, 0, 3.0 + sin(a) * 2.0)


func setup_round(_n: int) -> void:
	_release_all()
	K.clear()
	SQ.clear()
	HR.clear()
	_prev.clear()
	_now = 0.0
	_ending = -1.0
	_end_ids = []
	_ep += 1
	_flat = 0.0
	_flat_list.clear()
	for i in city.size():
		city[i].hp = 1 + int(float((city[i].s as Vector3).y) / 3.0)
		_show_building(i, true, false)
	_fx_all("_c_flat_all", [[]])
	if round_n == 1 and not sudden_death:
		_snd_ui("st_vo_title", 0.9)   # the narrator over the countdown: "TEIEN SENTAI... YARDRANGER!!"
	var its := it_ids()
	var heroes: Array = crowd_ids()
	heroes.sort()
	var nsq := maxi(1, its.size())
	for k in nsq:
		SQ.append(_new_squad())
	for i in heroes.size():
		var k := i % nsq
		SQ[k].ids.append(heroes[i])
	for k in nsq:
		var ids: Array = SQ[k].ids
		for j in ids.size():
			HR[ids[j]] = {"sq": k, "ci": mini(j, 5), "pose_cd": 0.0, "buff": 0.0, "pose_t": 0.0, "hits": [], "cd": 0.0}
	for j in its.size():
		var n: int = SQ[mini(j, nsq - 1)].ids.size()
		var ni := (_ep * 2 + j) % KAIJU.size()
		K[its[j]] = {"st": 0, "t": 0.0, "hp": SMALL_HP[0] + SMALL_HP[1] * n, "hpmax": SMALL_HP[0] + SMALL_HP[1] * n,
			"ghp": GIANT_HP[0] + GIANT_HP[1] * n, "grow": 0.0, "pos": Vector3.ZERO, "yaw": 0.0, "cd": [0.0, 0.0, 0.0],
			"sq": mini(j, nsq - 1), "nm": ni, "sw": 0, "br": 0, "sl": 0, "by_hp": false, "fin": 0}
	if Net.lab != "":
		_lab_setup()


## Someone in the round with no role (their body spawned after setup_round: the host at the very start, a
## joiner during the countdown) joins the smallest squad with the next free colour.
func _assign_late() -> void:
	if SQ.is_empty():
		return
	for pid in everyone():
		if K.has(pid) or HR.has(pid) or is_it(pid):
			continue
		var k := 0
		for j in SQ.size():
			if SQ[j].ids.size() < SQ[k].ids.size():
				k = j
		var used := {}
		for q in SQ[k].ids:
			if HR.has(q):
				used[int(HR[q].ci)] = true
		var ci := 0
		while used.has(ci) and ci < 5:
			ci += 1
		SQ[k].ids.append(pid)
		HR[pid] = {"sq": k, "ci": ci, "pose_cd": 0.0, "buff": 0.0, "pose_t": 0.0, "hits": [], "cd": 0.0}


func _new_squad() -> Dictionary:
	return {"ids": [], "st": 0, "t": 0.0, "hp": ROBOT_HP, "pos": Vector3.ZERO, "yaw": 0.0, "yoff": 0.0, "lean": 0.0,
		"slots": {}, "pc": {}, "block": {}, "cd": {}, "press": {}, "open": 0, "open_t": 0.0, "ccd": 0.0,
		"trip": 0.0, "stag": 0.0, "last_arm": {"arm_l": -9.0, "arm_r": -9.0}, "walk": 0.0, "down_t": 0.0, "forced": false}


func end_round(winners: Array) -> void:
	if phase != "play":
		return
	_release_all()
	if Net.lab != "":
		var eps: Array = lab_m.get("episodes", [])
		var grew := false
		for pid in K:
			grew = grew or int(K[pid].st) > 0
		var robot := false
		for sq in SQ:
			robot = robot or int(sq.st) > 0 or float(sq.ccd) > 0.0
		eps.append({"win": "kaiju" if not winners.is_empty() and is_it(winners[0]) else "squad", "t": snappedf(_now, 1.0), "grew": grew,
			"robot": robot or lab_m.has("combined_at"), "fin": lab_m.has("finisher_at"), "city": snappedf(_flat / maxf(city_total, 1.0), 0.01)})
		lab_m["episodes"] = eps
		lab_m.erase("combined_at")
		lab_m.erase("finisher_at")
	super.end_round(winners)
	_send_state()   # (clients see the episode is over: ph "post")
	if phase == "post" and not _match_decided():
		# "NEXT TIME, ON YARDRANGER... STAY TUNED!" over the break, after the result's sting (4.4 s: done
		# before the next episode's HENSHIN at +6 s)
		_snd_later(1.2, "st_vo_jikai", null, 0.9)


func _exit_tree() -> void:
	if game != null and game.is_server:
		_release_all()
	_client_cleanup()


func on_player_left(pid: int) -> void:
	super.on_player_left(pid)
	_fill.erase(pid)
	K.erase(pid)
	HR.erase(pid)
	for s in SQ:
		s.ids.erase(pid)
		for slot in s.slots.keys():
			if int(s.slots[slot]) == pid:
				s.slots[slot] = 0


## Everyone back to a normal body (round end, mode end).
func _release_all() -> void:
	if game == null:
		return
	for p in players():
		if p.freeze:
			_park(p, false)
			if p.is_inside_tree() and p.global_position.y > 3.0:
				p.global_position.y = 1.2


func _park(p, on: bool) -> void:
	if on:
		p.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
		p.freeze = true
		p.linear_velocity = Vector3.ZERO
	else:
		p.freeze = false
		p.linear_velocity = Vector3.ZERO
		p.last_v = Vector3.ZERO


## Bodies inside a giant or the robot, and posing heroes, can't walk, jump or slap on their own.
func _bench_tick() -> void:
	super._bench_tick()
	if phase != "play":
		return
	for pid in K:
		var p = _pl(pid)
		if p != null and int(K[pid].st) != 0:
			p.frozen = true
	for pid in HR:
		var p = _pl(pid)
		if p != null and (float(HR[pid].pose_t) > 0.0 or _pilot_sq(pid) >= 0):
			p.frozen = true


func _pl(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


func _pilot_sq(pid: int) -> int:
	if not HR.has(pid):
		return -1
	var k: int = HR[pid].sq
	if k < SQ.size() and int(SQ[k].st) in [1, 2, 3]:
		return k
	return -1


# ================================================================== the episode (server)

func round_tick(dt: float) -> void:
	if _now == 0.0:
		_cap("HENSHIN!!", "SQUAD, SUIT UP!", Color(1.0, 0.85, 0.2), "st_vo_henshin")
		var j := 0
		for kp in K:   # the villain sends this week's monster: "IDEYO, MOWGARON!"
			_snd_later(1.2 + 2.2 * j, "st_vo_summon_" + str(KAIJU[int(K[kp].nm)][0]).to_lower(), null, 0.9)
			j += 1
	_now += dt
	_assign_late()
	for pid in _fill:
		if game.players_by_peer.has(pid):
			game.inputs[pid] = bot_input(pid, _now)
	if _lab_host_bot and game.players_by_peer.has(1) and not Net.lab in ["smoke"]:
		game.inputs[1] = bot_input(1, _now)
	if Net.lab != "":
		_lab_tick(dt)
	var pressed := {}
	for pid in everyone():
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		pressed[pid] = b & ~int(_prev.get(pid, 0))
		_prev[pid] = b
	for pid in K.keys():
		_kaiju_tick(pid, dt, int(pressed.get(pid, 0)))
	for pid in HR.keys():
		_hero_tick(pid, dt, int(pressed.get(pid, 0)))
	for k in SQ.size():
		_squad_tick(k, dt, pressed)
	_check_end(dt)
	_send_t -= dt
	if _send_t <= 0.0:
		_send_t = 1.0 / 15.0
		_send_state()


func _check_end(dt: float) -> void:
	if _ending > 0.0:
		_ending -= dt
		if _ending <= 0.0:
			end_round(_end_ids)
		return
	if city_total > 0.0 and _flat / city_total >= CITY_TARGET:
		_cap("THE CITY HAS FALLEN!", "KAIJU WINS THIS EPISODE", Color(0.9, 0.3, 0.9), "st_defeat")
		_snd_later(0.5, "st_vo_laugh", null, 0.9)
		_end_in(1.5, it_ids())
		return
	var alive := 0
	for pid in K:
		if _pl(pid) != null and int(K[pid].st) != 4:
			alive += 1
	if alive == 0:
		_end_in(2.5 if not K.is_empty() else 0.1, crowd_ids())


func _end_in(t: float, ids: Array) -> void:
	_ending = t
	_end_ids = ids.duplicate()


# ------------------------------------------------------------------ kaiju

func _kaiju_tick(pid: int, dt: float, pr: int) -> void:
	var k: Dictionary = K[pid]
	var p = _pl(pid)
	if p == null:
		return
	var cd: Array = k.cd
	for i in 3:
		cd[i] = maxf(0.0, float(cd[i]) - dt)
	var inp: Dictionary = game.inputs.get(pid, {})
	match int(k.st):
		0:
			k.grow = minf(1.0, float(k.grow) + dt / GROW_TIME)
			if pr & 4 and float(cd[0]) <= 0.0:
				cd[0] = SWIPE_CD
				k.sw = int(k.sw) + 1
				var f: Vector3 = p.aim_flat
				_snd("st_swipe", p.global_position + f * 0.8 + Vector3.UP, 1.0)
				if int(k.sw) % 3 == 1:
					_snd("st_roar", p.global_position + Vector3.UP * 1.5, 0.8, randf_range(1.3, 1.5))   # (a small rubber-suit roar)
				for i in city.size():
					if city[i].up and _bdist(i, p.global_position) < 2.4 and _front(p.global_position, f, city[i].p, 0.1):
						_hit_building(i, 1, pid)
				for h in _small_heroes():
					var hp = _pl(h)
					if hp.global_position.distance_to(p.global_position) < 2.8 and _front(p.global_position, f, hp.global_position, 0.2):
						_knock(hp, (hp.global_position - p.global_position), 7.0, 1.0)
			if pr & 8 and float(cd[1]) <= 0.0:
				cd[1] = STOMP_CD
				k.sl = int(k.sl) + 1
				_fx("boom", p.global_position + Vector3(0, -0.6, 0), p.global_position, Color(1.0, 0.6, 0.2), 1.2)
				_snd("st_tail_stomp", p.global_position, 1.3)
				for i in city.size():
					if city[i].up and _bdist(i, p.global_position) < 3.2:
						_hit_building(i, 1, pid)
				for h in _small_heroes():
					var hp = _pl(h)
					if hp.global_position.distance_to(p.global_position) < 3.5:
						_knock(hp, (hp.global_position - p.global_position), 9.0, 1.4)
			if float(k.hp) <= 0.0:
				k.grow = 1.0
				k.by_hp = true
				_snd("st_ko", p.global_position + Vector3.UP * 1.5, 1.3)
			if float(k.grow) >= 1.0:
				_start_grow(pid)
		1:
			k.t = float(k.t) - dt
			p.global_position = (k.pos as Vector3) + Vector3.UP * lerpf(1.0, GIANT_Y, 1.0 - float(k.t) / GROW_ANIM)
			if float(k.t) <= 0.0:
				k.st = 2
				k.hp = k.ghp
				_snd("st_roar", (k.pos as Vector3) + Vector3.UP * 10.0, 2.0, 0.9)   # it has arrived
		2:
			var m: Vector2 = inp.get("m", Vector2.ZERO)
			m = m.limit_length(1.0)
			var pos: Vector3 = k.pos
			if m.length() > 0.15:
				pos += Vector3(m.x, 0, m.y) * GIANT_SPEED * dt
				k.yaw = rotate_toward(float(k.yaw), atan2(-m.x, -m.y), 2.5 * dt)
				pos = _clamp_city(pos, 2.0)
				for i in city.size():
					if city[i].up and _bdist(i, pos) < 2.0:
						_flatten(i, pid)
				for h in _small_heroes():
					var hp = _pl(h)
					var d: Vector3 = hp.global_position - pos
					if Vector2(d.x, d.z).length() < 2.6:
						_knock(hp, d, 8.0, 1.2)
			else:
				var a: Vector3 = inp.get("a", Vector3.ZERO)
				if Vector2(a.x, a.z).length() > 0.3:
					k.yaw = rotate_toward(float(k.yaw), atan2(-a.x, -a.z), 1.5 * dt)
			k.pos = pos
			var fwd := Vector3(-sin(float(k.yaw)), 0, -cos(float(k.yaw)))
			if pr & 4 and float(cd[0]) <= 0.0:
				cd[0] = CLAW_CD
				k.sw = int(k.sw) + 1
				_snd("st_claw", pos + fwd * 5.0 + Vector3.UP * 6.0, 2.0)
				if int(k.sw) % 3 == 1:
					_snd("st_roar", pos + Vector3.UP * 10.0, 1.8, randf_range(0.85, 1.1))
				_area(pid, pos, fwd, 7.0, 70.0, CLAW_DMG, 7.0, 2, 2)
			if pr & 8 and float(cd[1]) <= 0.0:
				cd[1] = SNEEZE_CD
				k.br = int(k.br) + 1
				_fx("beam", pos + Vector3.UP * 10.5 + fwd * 2.0, pos + fwd * 18.0 + Vector3.UP * 1.0, Color(0.6, 1.0, 0.5), 1.6)
				_snd("st_sneeze", pos + Vector3.UP * 10.0 + fwd * 3.0, 2.0)
				_area(pid, pos, fwd, 18.0, 20.0, SNEEZE_DMG, 0.0, 4, 1)
			if pr & 1 and float(cd[2]) <= 0.0:
				cd[2] = SLAM_CD
				k.sl = int(k.sl) + 1
				_fx("boom", pos + Vector3.UP * 0.5, pos, Color(1.0, 0.55, 0.15), 4.0)
				_snd("st_slam", pos + Vector3.UP * 1.0, 2.0)
				_area(pid, pos, fwd, 7.0, 180.0, SLAM_DMG, 10.0, 4, 1)
			p.global_position = pos + Vector3.UP * GIANT_Y
			if float(k.hp) <= 0.0:
				k.st = 3
				k.t = DOWN_T
				_cap("NOW! FINAL ATTACK!", "IT'S ON ITS KNEES: EVERYONE PRESS TOGETHER", Color(1.0, 0.85, 0.2), "st_alarm")
				_snd("st_roar", pos + Vector3.UP * 8.0, 1.6, 1.6)   # (a dizzy whimper)
				_snd_later(1.0, "st_vo_kaiju_nani", null, 0.85)   # "NANI?!"
		3:
			k.t = float(k.t) - dt
			p.global_position = (k.pos as Vector3) + Vector3.UP * GIANT_Y
			if float(k.t) <= 0.0 and int(k.fin) == 0:
				k.st = 2
				k.hp = float(k.ghp) * 0.3
				_cap("IT'S BACK UP!", "", Color(0.9, 0.3, 0.9))
				_snd("st_roar", (k.pos as Vector3) + Vector3.UP * 10.0, 2.0, 0.8)
		4:
			p.global_position = (k.pos as Vector3) + Vector3.UP * GIANT_Y


func _start_grow(pid: int) -> void:
	var k: Dictionary = K[pid]
	var p = _pl(pid)
	k.st = 1
	k.t = GROW_ANIM
	k.pos = _clamp_city(Vector3(p.global_position.x, 0, p.global_position.z), 3.0)
	k.yaw = atan2(-p.aim_flat.x, -p.aim_flat.z)
	_park(p, true)
	_cap("KYODAIKA!!", "%s IS GROWING!" % KAIJU[int(k.nm)][0], Color(0.9, 0.3, 0.9), "st_vo_kyodaika")
	_fx("boom", (k.pos as Vector3) + Vector3.UP, k.pos, Color(0.8, 0.3, 1.0), 3.0)
	_snd("st_grow", (k.pos as Vector3) + Vector3.UP * 3.0, 2.0)
	var seen := _present(SQ[int(k.sq)].ids) if int(k.sq) < SQ.size() else []
	if not seen.is_empty():
		_hero_vo(seen[randi() % seen.size()], "nani", 1.4)   # a hero looks up: "NANI?!"
	for h in _small_heroes():
		var hp = _pl(h)
		var d: Vector3 = hp.global_position - (k.pos as Vector3)
		if Vector2(d.x, d.z).length() < 7.0:
			_knock(hp, d, 10.0, 1.0)


## A giant's attack: everything in a cone (half-angle deg) out to r. Robots take dmg; buildings fall;
## small heroes within knock_r get thrown.
func _area(pid: int, pos: Vector3, fwd: Vector3, r: float, half: float, dmg: float, knock_r: float, most := 3, bdmg := 2) -> void:
	var c := cos(deg_to_rad(half))
	var hit: Array = []   # [distance, index]: only the `most` nearest buildings take `bdmg` (lab sentai_match tunes these)
	for i in city.size():
		if not city[i].up:
			continue
		var to: Vector3 = (city[i].p as Vector3) - pos
		var d := Vector2(to.x, to.z).length()
		if _bdist(i, pos) < r and (half >= 180.0 or d < 1.0 or Vector2(to.x, to.z).normalized().dot(Vector2(fwd.x, fwd.z)) > c):
			hit.append([d, i])
	hit.sort_custom(func(a, b): return a[0] < b[0])
	for e in hit.slice(0, most):
		_hit_building(int(e[1]), bdmg, pid)
	for k in SQ.size():
		var s: Dictionary = SQ[k]
		if int(s.st) != 2:
			continue
		var to: Vector3 = (s.pos as Vector3) - pos
		var d := Vector2(to.x, to.z).length()
		if d < r + 1.5 and (half >= 180.0 or d < 1.0 or Vector2(to.x, to.z).normalized().dot(Vector2(fwd.x, fwd.z)) > c):
			_robot_hit(k, dmg, to.normalized(), pid)
	if knock_r > 0.0:
		for h in _small_heroes():
			var hp = _pl(h)
			var to: Vector3 = hp.global_position - pos
			if Vector2(to.x, to.z).length() < knock_r:
				_knock(hp, to, 10.0, 1.3)


func _clamp_city(p: Vector3, margin: float) -> Vector3:
	var lim := FLOOR_HALF - margin
	return Vector3(clampf(p.x, -lim, lim), p.y, clampf(p.z, -lim, lim))


func _front(from: Vector3, f: Vector3, at: Vector3, min_dot: float) -> bool:
	var d := Vector2(at.x - from.x, at.z - from.z)
	if d.length() < 0.6:
		return true
	return d.normalized().dot(Vector2(f.x, f.z).normalized()) > min_dot


func _knock(p, dir: Vector3, speed: float, t: float) -> void:
	if p == null or p.freeze:
		return
	var d := Vector3(dir.x, 0, dir.z)
	d = d.normalized() if d.length() > 0.05 else Vector3(1, 0, 0)
	if HR.has(p.peer_id) and _now - float(HR[p.peer_id].get("hit_t", -9.0)) > 0.8:   # (a giant wading through knocks every tick)
		HR[p.peer_id]["hit_t"] = _now
		_snd("st_hero_hit", p.global_position + Vector3.UP, 1.0, randf_range(0.9, 1.15))
	p.knock(t)
	p.linear_velocity = d * speed + Vector3.UP * speed * 0.45


func _small_heroes() -> Array:
	var out: Array = []
	for pid in HR:
		if _pilot_sq(pid) < 0 and _pl(pid) != null:
			out.append(pid)
	return out


func _hit_building(i: int, dmg: int, by: int) -> void:
	city[i].hp = int(city[i].hp) - dmg
	if int(city[i].hp) <= 0:
		_flatten(i, by)
	else:
		_fx("poof", (city[i].p as Vector3) + Vector3.UP * 1.0, Vector3.ZERO, Color.WHITE, 0.8)
		_snd("st_bhit", (city[i].p as Vector3) + Vector3.UP * 1.0, 1.0)


func _flatten(i: int, by: int) -> void:
	if not city[i].up:
		return
	_show_building(i, false, true)
	_flat += float(city[i].v)
	_flat_list.append(i)
	if K.has(by):
		bump(smashed, by)
		var k: Dictionary = K[by]
		if int(k.st) == 0:
			k.grow = minf(1.0, float(k.grow) + float(city[i].v) / city_total * GROW_PER_CITY)
	elif by != 0:
		bump(collateral, by)
	_fx_all("_c_flat_all", [_flat_list.duplicate()])


func _damage_kaiju(pid: int, dmg: float, by: int) -> void:
	if not K.has(pid):
		return
	var k: Dictionary = K[pid]
	if not int(k.st) in [0, 2]:
		return
	k.hp = maxf(0.0, float(k.hp) - dmg)
	if by != 0:
		bump(dealt, by, dmg)


# ------------------------------------------------------------------ heroes on foot

func _hero_tick(pid: int, dt: float, pr: int) -> void:
	var h: Dictionary = HR[pid]
	h.pose_cd = maxf(0.0, float(h.pose_cd) - dt)
	h.buff = maxf(0.0, float(h.buff) - dt)
	h.pose_t = maxf(0.0, float(h.pose_t) - dt)
	h.cd = maxf(0.0, float(h.cd) - dt)
	if _pilot_sq(pid) >= 0:
		return
	var p = _pl(pid)
	if p == null:
		return
	var s: Dictionary = SQ[int(h.sq)]
	if pr & 8:
		if int(s.open) == 1:
			s.press[pid] = _now
		elif float(h.pose_cd) <= 0.0:
			_pose(pid)
	if pr & 4 and float(h.cd) <= 0.0:
		h.cd = 0.35
		var f: Vector3 = p.aim_flat
		var landed := false
		for kp in K:
			var k: Dictionary = K[kp]
			var kb = _pl(kp)
			if kb == null:
				continue
			if int(k.st) == 0:
				if kb.global_position.distance_to(p.global_position) < 2.3 and _front(p.global_position, f, kb.global_position, 0.25):
					var dmg := PUNCH * (1.5 if float(h.buff) > 0.0 else 1.0)
					var hits: Array = h.hits
					hits.append(_now)
					while not hits.is_empty() and _now - float(hits[0]) > COMBO_T:
						hits.pop_front()
					landed = true
					if hits.size() >= 3:
						hits.clear()
						dmg += COMBO_BONUS
						bump(combos, pid)
						kb.knock(0.5)
						_fx("pop", kb.global_position + Vector3.UP * 2.0, Vector3.ZERO, _hero_color(pid), 1.0, "COMBO!")
						_snd("st_combo", kb.global_position + Vector3.UP, 1.4)
					else:   # the 3-hit combo escalates: each hit a little higher
						_snd("st_punch", kb.global_position + Vector3.UP, 1.0, 1.0 + 0.14 * (hits.size() - 1))
					_damage_kaiju(kp, dmg, pid)
					_fx("boom", kb.global_position + Vector3.UP * 0.6, Vector3.ZERO, Color(1, 0.95, 0.6), 0.35)
			elif int(k.st) == 2:
				var d: Vector3 = (k.pos as Vector3) - p.global_position
				if Vector2(d.x, d.z).length() < 4.5:   # punching a giant's toe
					_damage_kaiju(kp, 1.0, pid)
					landed = true
					_snd("st_punch", p.global_position + f * 0.6 + Vector3.UP * 0.5, 0.6, 1.35)
		if not landed:
			_snd("st_whiff", p.global_position + Vector3.UP, 0.8, randf_range(0.95, 1.1))


## A pose: the hero freezes in a heroic stance and a coloured explosion goes off behind them, for no reason.
func _pose(pid: int) -> void:
	var h: Dictionary = HR[pid]
	var p = _pl(pid)
	h.pose_cd = POSE_CD
	h.pose_t = POSE_FREEZE
	h.buff = POSE_BUFF
	h["posed_at"] = _now
	bump(poses, pid)
	var f: Vector3 = p.aim_flat
	var col := _hero_color(pid)
	_fx("boom", p.global_position - f * 1.8 + Vector3.UP * 0.9, Vector3.ZERO, col, 1.4)
	_fx("pop", p.global_position + Vector3.UP * 1.6, Vector3.ZERO, col, 0.6, COLOR_NAMES[int(h.sq) % 2][int(h.ci)] + "!")
	# the hero's roll call ("AKARANGER!") on their first pose and now and then, else a kiai, in their colour's voice
	_hero_vo(pid, "call" if not h.has("called") or randf() < ROLL_CALL_P else "kiai")
	h["called"] = true
	_snd("st_pose_boom", p.global_position - f * 1.8 + Vector3.UP * 0.9, 1.4, randf_range(0.92, 1.08))
	# Team pose: three or more of the squad posing within a second = a rainbow wall of explosions.
	var s: Dictionary = SQ[int(h.sq)]
	var n := 0
	for q in s.ids:
		if HR.has(q) and absf(float(HR[q].get("posed_at", -9.0)) - _now) < 1.0:
			n += 1
	if n >= 3 and _now - float(s.get("team_pose", -9.0)) > 3.0:
		s["team_pose"] = _now
		_cap("YARDRANGER!!", "TEAM POSE", Color(1.0, 0.85, 0.2), "st_vo_team")
		_snd("st_team_pose", p.global_position + Vector3.UP * 1.5, 2.0)
		for q in s.ids:
			var qp = _pl(q)
			if qp != null:
				_fx("boom", qp.global_position - qp.aim_flat * 2.5 + Vector3.UP * 1.5, Vector3.ZERO, _hero_color(q), 2.2)
		for kp in K:
			var kb = _pl(kp)
			if kb != null and int(K[kp].st) == 0 and kb.global_position.distance_to(p.global_position) < 12.0:
				_damage_kaiju(kp, TEAM_POSE_DMG, pid)
				kb.knock(1.0)


func _hero_color(pid: int) -> Color:
	if not HR.has(pid):
		return Color.WHITE
	return PAL[int(HR[pid].sq) % 2][int(HR[pid].ci)]


# ------------------------------------------------------------------ the squad: combine, robot, finisher

func _target_of(k: int) -> int:
	var best := 0
	var bd := INF
	for pid in K:
		var st: int = K[pid].st
		if not st in [2, 3] or _pl(pid) == null:
			continue
		var d: float = ((K[pid].pos as Vector3) - (SQ[k].pos as Vector3)).length() - (50.0 if int(K[pid].sq) == k else 0.0)
		if d < bd:
			bd = d
			best = pid
	return best


func _present(ids: Array) -> Array:
	return ids.filter(func(q): return _pl(q) != null)


func _sync_ok(s: Dictionary, ids: Array, win: float) -> bool:
	if ids.is_empty():
		return true
	var lo := INF
	var hi := -INF
	for q in ids:
		if not s.press.has(q):
			return false
		var t: float = s.press[q]
		lo = minf(lo, t)
		hi = maxf(hi, t)
	return hi - lo <= win and _now - lo <= win + 0.05


func _squad_tick(k: int, dt: float, pressed: Dictionary) -> void:
	var s: Dictionary = SQ[k]
	s.ccd = maxf(0.0, float(s.ccd) - dt)
	var ids := _present(s.ids)
	match int(s.st):
		0:
			var giant := false
			for pid in K:
				if int(K[pid].st) in [2, 3] and _pl(pid) != null:
					giant = true
			if giant and float(s.ccd) <= 0.0 and not ids.is_empty():
				if int(s.open) != 1:
					s.open = 1
					s.open_t = 0.0
					s.press = {}
					_cap("GATTAI!?", "SQUAD: PRESS TOGETHER ON THE BEAT", Color(0.3, 0.8, 1.0), "st_vo_gattai_q")
				s.open_t = float(s.open_t) + dt
				var win := SYNC_WIN if float(s.open_t) < SYNC_LOOSEN else SYNC_WIN_LATE
				if _sync_ok(s, ids, win) or float(s.open_t) >= SYNC_FORCE:
					s.forced = float(s.open_t) >= SYNC_FORCE
					_combine(k, ids)
			else:
				s.open = 0
		1:
			s.t = float(s.t) - dt
			_park_pilots(k)
			if float(s.t) <= 0.0:
				s.st = 2
				_snd_ui("st_vo_kansei", 0.9)   # "DAI-YARDOH, KANSEI!" with the fanfare
		2:
			_robot_tick(k, dt, pressed)
			_park_pilots(k)
		3:
			s.t = float(s.t) - dt
			var ft: int = s.get("fin_target", 0)
			if K.has(ft):   # the charge: DAI-YARDOH runs at it, saber up
				var to: Vector3 = (K[ft].pos as Vector3) - (s.pos as Vector3)
				to.y = 0.0
				s.yaw = atan2(-to.x, -to.z)
				s.yoff = 0.0
				if to.length() > 6.5:
					s.pos = (s.pos as Vector3) + to.normalized() * minf(to.length() - 6.5, 14.0 * dt)
					s.walk = 1.0
			_park_pilots(k)
			if float(s.t) <= 0.0:
				var tp: int = s.get("fin_target", 0)
				if K.has(tp):
					K[tp].st = 4
					_fx("boom", (K[tp].pos as Vector3) + Vector3.UP * 6.0, Vector3.ZERO, Color(1.0, 0.4, 0.1), 9.0)
					_snd("st_final_boom", (K[tp].pos as Vector3) + Vector3.UP * 6.0, 2.0)
					_snd_ui("st_victory", 0.9)
					var cheer := _present(s.ids)
					cheer.shuffle()
					for i in mini(3, cheer.size()):   # "YATTA!" from the cockpit, a few voices at once
						_hero_vo(cheer[i], "yatta", 0.5 + 0.15 * i)
					for c in 5:
						_fx("boom", (K[tp].pos as Vector3) + Vector3(sin(c * 1.3) * 5.0, 3.0 + c * 1.5, cos(c * 1.3) * 5.0), Vector3.ZERO, PAL[0][c], 4.0)
				s.st = 2
				s.open = 0


func _combine(k: int, ids: Array) -> void:
	var s: Dictionary = SQ[k]
	var c := Vector3.ZERO
	for q in ids:
		c += _pl(q).global_position
	c /= float(ids.size())
	c.y = 0.0
	s.pos = _clamp_city(c, 6.0)
	var tp := _target_of(k)
	s.yaw = 0.0
	if tp != 0:
		var d: Vector3 = (K[tp].pos as Vector3) - (s.pos as Vector3)
		s.yaw = atan2(-d.x, -d.z)
	s.st = 1
	s.t = ASSEMBLE_T
	s.hp = ROBOT_HP
	s.open = 0
	s.press = {}
	s.slots = {}
	s.pc = {}
	s.cd = {}
	s.block = {}
	s.stag = 0.0
	s.trip = 0.0
	s.yoff = 0.0
	for slot in SLOTS:
		s.slots[slot] = 0
		s.pc[slot] = 0
		s.cd[slot] = 0.0
	for q in ids:
		var ci: int = HR[q].ci
		s.slots[SLOTS[ci]] = q
		_park(_pl(q), true)
	if bool(s.forced):
		_cap("GATTAI!!", "(CLOSE ENOUGH) DAI-YARDOH ASSEMBLES!", Color(0.3, 0.8, 1.0), "st_vo_gattai")
	else:
		_cap("GATTAI!!", "DAI-YARDOH, GO!", Color(0.3, 0.8, 1.0), "st_vo_gattai")
	if Net.lab != "":
		lab_m["combined_at"] = snappedf(_now, 0.1)
		lab_m["combined_forced"] = bool(s.forced)


func _park_pilots(k: int) -> void:
	var s: Dictionary = SQ[k]
	for slot in s.slots:
		var p = _pl(int(s.slots[slot]))
		if p != null:
			if not p.freeze:
				_park(p, true)
			p.global_position = (s.pos as Vector3) + Vector3.UP * GIANT_Y


## A slot is a person or bot (their input) or empty (autopilot).
func _pilot_of(s: Dictionary, slot: String) -> int:
	var q: int = int(s.slots.get(slot, 0))
	return q if q != 0 and _pl(q) != null else 0


func _robot_tick(k: int, dt: float, pressed: Dictionary) -> void:
	var s: Dictionary = SQ[k]
	var tp := _target_of(k)
	var pos: Vector3 = s.pos
	var to := Vector3.ZERO
	var dist := INF
	if tp != 0:
		to = (K[tp].pos as Vector3) - pos
		to.y = 0.0
		dist = to.length()
	for slot in SLOTS:
		s.cd[slot] = maxf(0.0, float(s.cd[slot]) - dt)
	s.stag = maxf(0.0, float(s.stag) - dt)
	# ---- legs: the robot goes where the two legs agree
	var legs := []
	for slot in ["leg_l", "leg_r"]:
		var q := _pilot_of(s, slot)
		var v := Vector2.ZERO
		if q != 0:
			v = (game.inputs.get(q, {}).get("m", Vector2.ZERO) as Vector2).limit_length(1.0)
		elif tp != 0 and dist > 7.0:
			v = Vector2(to.x, to.z).normalized() * 0.7
		legs.append(v)
	var vl: Vector2 = legs[0]
	var vr: Vector2 = legs[1]
	if vl.length() > 0.5 and vr.length() > 0.5 and vl.dot(vr) < -0.2:
		s.trip = float(s.trip) + dt
	else:
		s.trip = maxf(0.0, float(s.trip) - dt)
	if float(s.trip) > TRIP_T and float(s.stag) <= 0.0:
		s.trip = 0.0
		s.stag = TRIP_STAGGER
		_robot_hit(k, 4.0, Vector3.ZERO, 0)
		for leg in ["leg_l", "leg_r"]:
			if _pilot_of(s, leg) != 0:
				bump(trips, _pilot_of(s, leg))
		_fx("pop", pos + Vector3.UP * 12.0, Vector3.ZERO, Color(1, 0.5, 0.2), 3.0, "TRIP!")
		_snd("st_trip", pos + Vector3.UP * 6.0, 2.0)
		for i in city.size():
			if city[i].up and _bdist(i, pos) < 4.0:
				_flatten(i, _pilot_of(s, "leg_l") if _pilot_of(s, "leg_l") != 0 else _pilot_of(s, "leg_r"))
	var vel := (vl + vr) * 0.5 * ROBOT_SPEED
	if float(s.stag) > 0.0 or int(s.st) != 2:
		vel = Vector2.ZERO
	s.walk = clampf(vel.length() / ROBOT_SPEED, 0.0, 1.0)
	pos += Vector3(vel.x, 0, vel.y) * dt
	pos = _clamp_city(pos, 4.0)
	s.pos = pos
	s.lean = lerpf(float(s.lean), clampf((vl.length() - vr.length()) * 0.25 + float(s.yoff) * 0.6 + (0.3 if float(s.stag) > 0.0 else 0.0), -0.45, 0.45), 1.0 - exp(-4.0 * dt))
	if vel.length() > 0.4:
		var who := _pilot_of(s, "leg_l") if _pilot_of(s, "leg_l") != 0 else _pilot_of(s, "leg_r")
		for i in city.size():
			if city[i].up and _bdist(i, pos) < 2.6:
				if Net.lab != "":
					lab_m["collateral"] = int(lab_m.get("collateral", 0)) + 1
				_flatten(i, who if who != 0 else -1)
		for h in _small_heroes():
			var hp = _pl(h)
			var d: Vector3 = hp.global_position - pos
			if Vector2(d.x, d.z).length() < 2.6:
				_knock(hp, d, 6.0, 0.8)
	# ---- facing: turn toward the kaiju, plus the arms' recoil
	var want := float(s.yaw)
	if tp != 0 and dist > 0.5:
		want = atan2(-to.x, -to.z)
	elif vel.length() > 0.3:
		want = atan2(-vel.x, -vel.y)
	s.yaw = rotate_toward(float(s.yaw), want, ROBOT_TURN * dt)
	s.yoff = float(s.yoff) * exp(-3.0 * dt)
	var face := float(s.yaw) + float(s.yoff)
	var fwd := Vector3(-sin(face), 0, -cos(face))
	var in_front := tp != 0 and dist < ARM_REACH and (dist < 1.0 or Vector2(to.x, to.z).normalized().dot(Vector2(fwd.x, fwd.z)) > cos(deg_to_rad(65.0)))
	# ---- arms
	for slot in ["arm_l", "arm_r"]:
		var q := _pilot_of(s, slot)
		var go := false
		if q != 0:
			go = int(pressed.get(q, 0)) & 4 != 0
			s.block[slot] = int(game.inputs.get(q, {}).get("b", 0)) & 2 != 0
		else:
			s.block[slot] = false
			go = in_front and fmod(_now + (0.0 if slot == "arm_l" else 0.7), 1.4) < dt * 1.01
		if go and float(s.cd[slot]) <= 0.0 and int(s.st) == 2 and float(s.stag) <= 0.0:
			s.cd[slot] = ARM_CD
			s.pc[slot] = int(s.pc[slot]) + 1
			s.yoff = float(s.yoff) + (0.16 if slot == "arm_r" else -0.16)
			var other := "arm_l" if slot == "arm_r" else "arm_r"
			if not in_front:
				_snd("st_robot_swing", pos + fwd * 3.0 + Vector3.UP * 8.0, 1.5)
			if in_front:
				var dmg := ARM_DMG * (1.0 if q != 0 else 0.6)
				if _now - float(s.last_arm[other]) < DOUBLE_T:
					dmg += DOUBLE_DMG
					_fx("pop", (K[tp].pos as Vector3) + Vector3.UP * 11.0, Vector3.ZERO, Color(0.3, 0.8, 1.0), 3.0, "DOUBLE PUNCH!")
					_snd("st_double_punch", pos + fwd * 6.0 + Vector3.UP * 8.0, 2.0)
				else:
					_snd("st_robot_punch", pos + fwd * 6.0 + Vector3.UP * 8.0, 1.8, randf_range(0.92, 1.08))
					if Net.lab != "":
						lab_m["doubles"] = int(lab_m.get("doubles", 0)) + 1
				_damage_kaiju(tp, dmg, q)
				_fx("boom", pos + fwd * 6.0 + Vector3.UP * 8.0, Vector3.ZERO, Color(1, 0.95, 0.6), 1.6)
				if Net.lab != "":
					lab_m["arm_hits"] = int(lab_m.get("arm_hits", 0)) + 1
			s.last_arm[slot] = _now
	# ---- head beam, shoulder cannon, leg stomps
	for slot in ["head", "cannon"]:
		var q := _pilot_of(s, slot)
		var cdv := BEAM_CD if slot == "head" else CANNON_CD
		var dmg := BEAM_DMG if slot == "head" else CANNON_DMG
		var from := pos + Vector3.UP * (10.3 if slot == "head" else 9.8) + (Vector3(-fwd.z, 0, fwd.x) * 1.6 if slot == "cannon" else Vector3.ZERO)
		var fire := false
		var aim := fwd
		if q != 0:
			fire = int(pressed.get(q, 0)) & 4 != 0
			var a: Vector3 = game.inputs.get(q, {}).get("a", fwd)
			aim = a.normalized() if a.length() > 0.1 else fwd
		elif tp != 0:
			fire = fmod(_now + (0.0 if slot == "head" else 1.1), cdv * 1.8) < dt * 1.01
			aim = ((K[tp].pos as Vector3) + Vector3.UP * 6.0 - from).normalized()
			dmg *= 0.6
		if fire and float(s.cd[slot]) <= 0.0 and int(s.st) == 2:
			s.cd[slot] = cdv
			s.pc[slot] = int(s.pc[slot]) + 1
			var end := from + aim * 40.0
			if tp != 0:
				var chest: Vector3 = (K[tp].pos as Vector3) + Vector3.UP * 6.0
				if aim.angle_to(chest - from) < deg_to_rad(18.0) and from.distance_to(chest) < 45.0:
					end = chest
					_damage_kaiju(tp, dmg, q)
					_fx("boom", chest, Vector3.ZERO, Color(0.4, 0.9, 1.0) if slot == "head" else Color(1, 0.75, 0.3), 1.2)
					_snd("st_hit_boom", chest, 1.6)
			_fx("beam", from, end, Color(0.4, 0.9, 1.0) if slot == "head" else Color(1, 0.75, 0.3), 0.5 if slot == "head" else 0.35)
			_snd("st_visor_beam" if slot == "head" else "st_cannon", from, 1.7)
	for slot in ["leg_l", "leg_r"]:
		var q := _pilot_of(s, slot)
		if q != 0 and int(pressed.get(q, 0)) & 4 and float(s.cd[slot]) <= 0.0 and int(s.st) == 2:
			s.cd[slot] = 2.0
			s.pc[slot] = int(s.pc[slot]) + 1
			_fx("boom", pos + Vector3.UP * 0.4, Vector3.ZERO, Color(0.9, 0.8, 0.6), 2.0)
			_snd("st_robot_stomp", pos + Vector3.UP * 0.5, 1.8)
			if tp != 0 and dist < 6.5:
				_damage_kaiju(tp, 4.0, q)
	# ---- the finisher: the kaiju is down, everyone presses together
	if tp != 0 and int(K[tp].st) == 3:
		if int(s.open) != 2:
			s.open = 2
			s.press = {}
			s.down_t = 0.0
		s.down_t = float(s.down_t) + dt
		var pilots: Array = []
		for slot in SLOTS:
			var q := _pilot_of(s, slot)
			if q != 0:
				pilots.append(q)
				if int(pressed.get(q, 0)) & 8:
					s.press[q] = _now
		var ok := _sync_ok(s, pilots, SYNC_WIN)
		if not ok and float(s.down_t) >= FINISH_MAJORITY_AT and pilots.size() >= 2:
			var inwin := pilots.filter(func(q): return s.press.has(q) and _now - float(s.press[q]) <= SYNC_WIN)
			ok = inwin.size() * 2 > pilots.size()
		if ok:
			s.st = 3
			s.t = FINISH_ANIM
			s.open = 0
			s["fin_target"] = tp
			K[tp].fin = 1
			K[tp].t = FINISH_ANIM + 1.0
			for q in pilots:
				bump(finishers, q)
			_cap("FINAL ATTACK!!", "HEDGE-CLIPPER SABER!", Color(1.0, 0.85, 0.2), "st_vo_final")
			_snd("st_final_charge", pos + Vector3.UP * 10.0, 2.0)
			if Net.lab != "":
				lab_m["finisher_at"] = snappedf(_now, 0.1)
	elif int(s.open) == 2:
		s.open = 0


func _robot_hit(k: int, dmg: float, from_dir: Vector3, by: int) -> void:
	var s: Dictionary = SQ[k]
	if int(s.st) != 2:
		return
	var face := float(s.yaw) + float(s.yoff)
	var fwd := Vector3(-sin(face), 0, -cos(face))
	if from_dir.length() > 0.1 and fwd.dot(-from_dir) > 0.3:
		var blocks := int(bool(s.block.get("arm_l", false))) + int(bool(s.block.get("arm_r", false)))
		dmg *= 1.0 - 0.35 * blocks
	s.hp = float(s.hp) - dmg
	if by != 0:
		bump(dealt, by, dmg)
	if float(s.hp) <= 0.0:
		s.hp = 0.0
		s.st = 0
		s.ccd = COMBINE_CD
		s.open = 0
		_cap("DAI-YARDOH IS DOWN!", "THE SQUAD FALLS OUT", Color(0.95, 0.35, 0.25))
		_fx("boom", (s.pos as Vector3) + Vector3.UP * 6.0, Vector3.ZERO, Color(1.0, 0.5, 0.1), 5.0)
		_snd("st_robot_down", (s.pos as Vector3) + Vector3.UP * 6.0, 2.0)
		_snd_later(0.8, "st_vo_laugh", null, 0.9)   # the kaiju gloats
		var i := 0
		for slot in s.slots:
			var p = _pl(int(s.slots[slot]))
			if p != null:
				_park(p, false)
				var a := TAU * i / 6.0
				p.global_position = (s.pos as Vector3) + Vector3(cos(a) * 4.0, 1.0, sin(a) * 4.0)
				_knock(p, Vector3(cos(a), 0, sin(a)), 6.0, 1.5)
				i += 1
		if Net.lab != "":
			lab_m["robot_broke"] = int(lab_m.get("robot_broke", 0)) + 1


# ================================================================== sync (server -> clients)

func _send_state() -> void:
	var ks: Array = []
	for pid in K:
		var k: Dictionary = K[pid]
		var mx := float(k.hpmax) if int(k.st) == 0 else float(k.ghp)
		ks.append([pid, int(k.st), snappedf(float(k.hp) / maxf(mx, 1.0), 0.01), snappedf(float(k.grow), 0.01), snappedf(float(k.yaw), 0.01),
			int(k.sw), int(k.br), KAIJU[int(k.nm)][0], int(k.sl), snappedf(float(k.t), 0.05), int(k.nm)])
	var ss: Array = []
	for k in SQ.size():
		var s: Dictionary = SQ[k]
		var slots: Array = []
		var pcs: Array = []
		var blk: Array = []
		for slot in SLOTS:
			slots.append(int(s.slots.get(slot, 0)))
			pcs.append(int(s.pc.get(slot, 0)))
			blk.append(bool(s.block.get(slot, false)))
		var pips: Array = []
		if int(s.open) != 0:
			var who: Array = _present(s.ids) if int(s.open) == 1 else slots.filter(func(q): return q != 0 and _pl(q) != null)
			var win := SYNC_WIN if int(s.open) == 2 or float(s.open_t) < SYNC_LOOSEN else SYNC_WIN_LATE
			for q in who:
				pips.append([q, _hero_color(q).to_html(), s.press.has(q) and _now - float(s.press[q]) <= win])
		var face := float(s.yaw) + float(s.yoff)
		ss.append([int(s.st), snappedf(float(s.hp) / ROBOT_HP, 0.01), (s.pos as Vector3).snappedf(0.01), snappedf(face, 0.01), snappedf(float(s.lean), 0.01),
			slots, pcs, blk, int(s.open), pips, snappedf(float(s.t), 0.05), snappedf(float(s.walk), 0.05)])
	var hs := {}
	for pid in HR:
		hs[pid] = [int(HR[pid].sq), int(HR[pid].ci)]
	var d := {"k": ks, "s": ss, "h": hs, "ct": snappedf(_flat / maxf(city_total, 1.0), 0.005), "tg": CITY_TARGET,
		"rt": snappedf(_now, 0.01), "bt": BEAT, "ph": phase}
	_fx_all("_c_st", [d])


func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


## A telop (caption) on every screen, with a sting; vo = a shouted word over it ("" = the sting alone).
func _cap(text: String, sub: String, c: Color, vo := "") -> void:
	if Net.lab != "":
		var caps: Array = lab_m.get("captions", [])
		caps.append(text)
		lab_m["captions"] = caps
	_fx_all("_c_cap", [text, sub, c, vo])


## A one-off sound at a spot, on every client (reliable: a punch you landed must make its noise).
func _snd(ev: String, at: Vector3, size := 1.0, pitch := 1.0) -> void:
	_fx_all("_c_snd", [ev, at, size, pitch, false])


## A one-off interface sound (stingers) on every client.
func _snd_ui(ev: String, vol := 1.0) -> void:
	_fx_all("_c_snd", [ev, Vector3.ZERO, vol, 1.0, true])


var _later: Array = []   # [seconds left, event, where (null = interface), size, pitch] (server)

## A one-off sound t seconds from now (a voice line after the sting it answers). at = null: an interface sound.
func _snd_later(t: float, ev: String, at, size := 1.0, pitch := 1.0) -> void:
	if t <= 0.0:
		if at == null:
			_snd_ui(ev, size)
		else:
			_snd(ev, at, size, pitch)
		return
	_later.append([t, ev, at, size, pitch])


func _later_tick(dt: float) -> void:
	var due: Array = []
	for e in _later:
		e[0] = float(e[0]) - dt
		if float(e[0]) <= 0.0:
			due.append(e)
	for e in due:
		_later.erase(e)
		_snd_later(0.0, e[1], e[2], e[3], e[4])


## A hero's own line in their colour's voice (VOICE), from where they stand: "call" (their roll call), "kiai",
## "yatta", "nani". The second squad's voices sit a touch lower, so RED and BLACK don't sound like twins.
func _hero_vo(pid: int, line: String, delay := 0.0) -> void:
	var p = _pl(pid)
	if p == null or not HR.has(pid):
		return
	var sq := int(HR[pid].sq) % 2
	var ci := int(HR[pid].ci)
	var ev := "st_vo_call_" + str(COLOR_NAMES[sq][ci]).to_lower() if line == "call" else "st_vo_%s_%s" % [VOICE[ci], line]
	if Net.lab == "sentai_voices":
		var vo: Dictionary = lab_m.get("vo", {})
		var k := "%s/%s" % [COLOR_NAMES[sq][ci], line]
		vo[k] = ev
		lab_m["vo"] = vo
	_snd_later(delay, ev, p.global_position + Vector3.UP * 1.4, 1.0, 0.96 if sq == 1 and ci != 5 else 1.0)


func _fx(kind: String, a: Vector3, b: Vector3, c: Color, size := 1.0, word := "") -> void:
	if Net.lab != "":
		lab_m["fx_" + kind] = int(lab_m.get("fx_" + kind, 0)) + 1
	_fx_all("_c_fx", [kind, a, b, c, size, word])


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_st(d: Dictionary) -> void:
	_cl = d
	if Net.lab == "sentai_net_client":
		lab_c["states"] = int(lab_c.get("states", 0)) + 1


@rpc("authority", "call_remote", "reliable")
func _c_cap(text: String, sub: String, c: Color, vo: String) -> void:
	if Net.lab == "sentai_net_client":
		lab_c["caps"] = int(lab_c.get("caps", 0)) + 1
	if Net.dedicated or game == null:
		return
	_ensure_ui()
	_ui.caption(text, sub, c)
	if vo in ["st_defeat", "st_alarm"]:
		_play(vo, null)   # (a sting of its own)
		return
	_play("st_telop", null, 0.7 if vo != "" else 0.9)
	if vo != "":
		_play(vo, null, 0.9)


@rpc("authority", "call_remote", "reliable")
func _c_snd(ev: String, at: Vector3, size: float, pitch: float, ui: bool) -> void:
	if Net.dedicated or game == null or not is_inside_tree():
		return
	_play(ev, null if ui else at, size, pitch)


## Plays one sound on this peer (at = null: interface) and counts it (labs check the counts; Audio is muted
## or absent there).
func _play(ev: String, at, size := 1.0, pitch := 1.0) -> void:
	snd_n[ev] = int(snd_n.get(ev, 0)) + 1
	if at == null:
		Audio.ui(ev, size)
	else:
		Audio.at(ev, at, size, pitch)


@rpc("authority", "call_remote", "reliable")
func _c_fx(kind: String, a: Vector3, b: Vector3, c: Color, size: float, word: String) -> void:
	if Net.dedicated or game == null or not is_inside_tree():
		return
	match kind:   # (their sounds come separately: _snd)
		"boom":
			Look.boom(self, a, c, size)
		"poof":
			preload("res://scripts/fx.gd").spawn(self, "poof", a, size)
		"beam":
			Look.beam(self, a, b, c, size)
		"pop":
			Look.pop_word(self, a, word, c, size)


@rpc("authority", "call_remote", "reliable")
func _c_flat_all(list: Array) -> void:
	if Net.lab == "sentai_net_client":
		lab_c["flat_max"] = maxi(int(lab_c.get("flat_max", 0)), list.size())
	var want := {}
	for i in list:
		want[int(i)] = true
	if game != null and game.is_server:
		_cl_flat = want
		return
	for i in city.size():
		var f := want.has(i)
		if f != _cl_flat.has(i):
			_show_building(i, not f, true)
	_cl_flat = want


# ================================================================== client: drawing the episode

func _ensure_ui() -> void:
	if _ui != null:
		return
	_ui_layer = CanvasLayer.new()
	_ui_layer.layer = 5
	add_child(_ui_layer)
	_ui = SentaiUI.new()
	if OS.get_cmdline_user_args().has("--no-hud"):
		_ui.visible = false   # (the vote-card picture)
	if Net.lab.begins_with("sentai_shot"):
		_ui.cap_t = 7.0
	_ui_layer.add_child(_ui)


func _process(dt: float) -> void:
	if Net.lab == "sentai_net" and game != null and game.is_server:
		_net_host_tick()
	if Net.lab == "sentai_net_client":
		_net_client_tick(dt)
	if Net.dedicated or game == null or _cl.is_empty():
		return
	_cl_t += dt
	_ensure_ui()
	var me := Net.my_id()
	_ui.feed(_cl, me)
	_sync_sounds(dt, me)
	var hide := {}
	var play: bool = str(_cl.get("ph", "")) in ["play", "countdown"]
	# ---- kaiju
	var seen := {}
	for k in _cl.get("k", []):
		var pid: int = int(k[0])
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p) or not play:
			continue
		seen[pid] = true
		hide[pid] = true
		var km: Dictionary = _kmodels.get(pid, {})
		if km.is_empty() or int(km.nm) != int(k[10]):
			if not km.is_empty():
				(km.node as Node3D).queue_free()
			var kd: Array = KAIJU[int(k[10])]
			var node := Look.kaiju(kd[1], kd[2], kd[3])
			add_child(node)
			km = {"node": node, "nm": int(k[10]), "st": -1, "sw": int(k[5]), "br": int(k[6]), "sw_t": 9.0, "br_t": 9.0, "last": Vector3.ZERO, "walk": 0.0, "g_t": 0.0}
			_kmodels[pid] = km
		var node: Node3D = km.node
		var st: int = int(k[1])
		if st != int(km.st):
			if st == 1:
				km.g_t = 0.0
			if st == 4:
				Look.boom(self, node.global_position + Vector3.UP * 6.0, Color(1, 0.5, 0.1), 6.0)
			km.st = st
		if int(k[5]) != int(km.sw):
			km.sw = int(k[5])
			km.sw_t = 0.0
		if int(k[6]) != int(km.br):
			km.br = int(k[6])
			km.br_t = 0.0
		km.sw_t = float(km.sw_t) + dt
		km.br_t = float(km.br_t) + dt
		km.g_t = float(km.g_t) + dt
		var dp: Vector3 = Interp.drawn_pos(p)
		var at := Vector3(dp.x, 0.0, dp.z)
		var scl := 1.0
		var yaw := float(k[4])
		if st == 0:
			at = dp - Vector3(0, 0.85, 0)
			var vis = p.get("_visual")
			if vis is Node3D:
				var f: Vector3 = -(vis as Node3D).global_basis.z
				yaw = atan2(-f.x, -f.z) + PI
		elif st == 1:
			scl = lerpf(1.0, GIANT_SCALE, smoothstep(0.0, GROW_ANIM, float(km.g_t)))
		else:
			scl = GIANT_SCALE
		var moved := Vector2(at.x - (km.last as Vector3).x, at.z - (km.last as Vector3).z).length() / maxf(dt, 0.001)
		km.last = at
		km.walk = lerpf(float(km.walk), clampf(moved / (5.0 if st == 0 else GIANT_SPEED), 0.0, 1.0), 1.0 - exp(-8.0 * dt))
		node.visible = st != 4
		node.global_position = at
		node.rotation = Vector3(0, lerp_angle(node.rotation.y, yaw, 1.0 - exp(-12.0 * dt)), 0)
		node.scale = Vector3.ONE * scl
		if st in [0, 2] and float(km.walk) > 0.3:
			var stp := int(floor(_cl_t * 7.0 / PI))   # (Look.pose_kaiju's stride: sin(t * 7))
			if stp != int(km.get("stp", -1)):
				_play("st_kaiju_step", at, 0.55 if st == 0 else 2.0, 1.3 if st == 0 else 0.85)
			km["stp"] = stp
		var swipe := clampf(1.0 - absf(float(km.sw_t) - 0.2) / 0.25, 0.0, 1.0)
		var breath := clampf(1.0 - absf(float(km.br_t) - 0.6) / 0.6, 0.0, 1.0)
		Look.pose_kaiju(node, float(km.walk), _cl_t, swipe, breath, 1.0 if st == 3 else 0.0)
	for pid in _kmodels.keys():
		if not seen.has(pid):
			(_kmodels[pid].node as Node3D).queue_free()
			_kmodels.erase(pid)
	# ---- robots
	var ss: Array = _cl.get("s", [])
	var hs: Dictionary = _cl.get("h", {})
	for i in ss.size():
		var s: Array = ss[i]
		var st: int = int(s[0])
		var r: Dictionary = _robots.get(i, {})
		if st in [1, 2, 3] and play:
			if r.is_empty():
				var cols := {}
				var slots: Array = s[5]
				for j in SLOTS.size():
					cols[SLOTS[j]] = PAL[i % 2][j]
				var node := Look.robot(cols)
				add_child(node)
				r = {"node": node, "pos": s[2], "yaw": float(s[3]), "pc": (s[6] as Array).duplicate(), "pt": {}, "fin": 0.0, "as": 0.0 if st == 1 else ASSEMBLE_T,
					"fl": 0 if st == 1 else 6, "lk": 0 if st == 1 else 6, "fan": st != 1, "stp": -1, "fs": 0}
				_robots[i] = r
				Look.boom(self, (s[2] as Vector3) + Vector3.UP * 6.0, Color(0.3, 0.8, 1.0), 4.0)
			var node: Node3D = r.node
			r.pos = (r.pos as Vector3).lerp(s[2], 1.0 - exp(-10.0 * dt))
			r.yaw = lerp_angle(float(r.yaw), float(s[3]), 1.0 - exp(-10.0 * dt))
			node.global_position = r.pos
			node.rotation = Vector3(0, float(r.yaw), 0)
			var pc: Array = s[6]
			var punch := {}
			for j in SLOTS.size():
				var slot: String = SLOTS[j]
				if int(pc[j]) != int((r.pc as Array)[j]):
					(r.pc as Array)[j] = int(pc[j])
					r.pt[slot] = 0.0
				r.pt[slot] = float(r.pt.get(slot, 9.0)) + dt
				punch[slot] = clampf(float(r.pt[slot]) / 0.35, 0.0, 1.0) if float(r.pt[slot]) < 0.35 else 0.0
			var blk: Array = s[7]
			var block := {"arm_r": 1.0 if bool(blk[1]) else 0.0, "arm_l": 1.0 if bool(blk[2]) else 0.0}
			r.as = float(r.as) + dt
			var assemble := clampf(float(r.as) / ASSEMBLE_T, 0.0, 1.0)
			r.fin = float(r.fin) + dt if st == 3 else 0.0
			_robot_sounds(r, st, float(r.as) / ASSEMBLE_T, float(s[11]))
			Look.pose_robot(node, float(s[11]), _cl_t, punch, block, float(s[4]), clampf(float(r.fin) / FINISH_ANIM, 0.0, 1.0) if st == 3 else 0.0, assemble)
			for q in s[5]:
				if int(q) != 0:
					hide[int(q)] = true
		elif not r.is_empty():
			(r.node as Node3D).queue_free()
			_robots.erase(i)
	for i in _robots.keys():
		if i >= ss.size():
			(_robots[i].node as Node3D).queue_free()
			_robots.erase(i)
	# ---- bodies: hide the ones inside a costume / giant / robot, suit up the heroes
	for p in players():
		var pid: int = p.peer_id
		var vis = p.get("_visual")
		var h: bool = hide.has(pid)
		if vis is Node3D:
			(vis as Node3D).visible = not h
		var lab = p.get("_label")
		if lab is Label3D:
			(lab as Label3D).transparency = 1.0 if h else 0.0
		var hd = hs.get(pid, hs.get(str(pid), null))
		if hd != null and play:
			_suit(p, PAL[int(hd[0]) % 2][int(hd[1])])
		else:
			_unsuit(p)
	_hidden = hide
	# ---- camera: pull out while you're a giant or inside the robot
	var big := hide.has(me) and not _small_kaiju(me)
	if big != _cam_big and game.get("rig") != null:
		_cam_big = big
		game.rig.dist_max = 40.0 if big else 16.0
		game.rig.dist = 24.0 if big else cam_dist
	if Net.lab == "sentai_net_client" and big:
		lab_c["cam_big"] = true
		lab_c["cam_dist"] = game.rig.dist if game.get("rig") != null else 0.0
	# ---- the theme song plays while a robot is out
	var robot_out := false
	for s in ss:
		if int(s[0]) in [1, 2, 3]:
			robot_out = true
	if robot_out != _theme_on and play:
		_theme(robot_out)
	elif not play and _theme_on:
		_theme(false)


## DAI-YARDOH's sounds that follow its drawing: each limb whooshes in and CLUNKs on (Look.limb_*_at), the combine
## fanfare once it's whole, a servo footstep per stride, the saber's shing and slash during the FINAL ATTACK.
func _robot_sounds(r: Dictionary, st: int, asm: float, walk: float) -> void:
	var at: Vector3 = (r.pos as Vector3) + Vector3.UP * 7.0
	while int(r.fl) < 6 and asm >= Look.limb_fly_at(int(r.fl)):
		_play("st_limb_fly", at + Vector3.UP * 4.0, 1.4, 0.9 + 0.08 * int(r.fl))
		r.fl = int(r.fl) + 1
	while int(r.lk) < 6 and asm >= Look.limb_lock_at(int(r.lk)):
		_play("st_limb_lock", at, 1.8, [0.8, 0.85, 0.95, 1.0, 1.15, 1.25][int(r.lk)])
		r.lk = int(r.lk) + 1
	if not bool(r.fan) and asm >= 1.05:
		r.fan = true
		_play("st_gattai_hit", at, 2.0)
	if st in [2, 3] and walk > 0.25:
		var stp := int(floor(_cl_t * 3.2 / PI))   # (Look.pose_robot's stride: sin(t * 3.2))
		if stp != int(r.stp):
			_play("st_robot_step", r.pos as Vector3, 2.0, randf_range(0.9, 1.05))
		r.stp = stp
	if st == 3:
		var f := float(r.fin)
		if int(r.fs) == 0 and f > 0.05:
			r.fs = 1
			_play("st_saber_shing", at + Vector3.UP * 3.0, 2.0)
		elif int(r.fs) == 1 and f >= FINISH_ANIM * 0.5:   # (the slash comes down at 0.55-0.8 of the finish)
			r.fs = 2
			_play("st_slash", at, 2.0)
	else:
		r.fs = 0


## The sync window's beat (a tick per beat) and a chime for each pip that lights, for my squad only.
func _sync_sounds(dt: float, me: int) -> void:
	var hs: Dictionary = _cl.get("h", {})
	var hd = hs.get(me, hs.get(str(me), null))
	var ss: Array = _cl.get("s", [])
	if hd == null or int(hd[0]) >= ss.size() or int(ss[int(hd[0])][8]) == 0:
		_beat_i = -1
		_lit_n = 0
		return
	var s: Array = ss[int(hd[0])]
	var rt := float(_cl.get("rt", 0.0))
	if rt != _beat_last_rt:
		_beat_last_rt = rt
		_beat_rt = rt
	else:
		_beat_rt += dt
	var bt := maxf(0.2, float(_cl.get("bt", BEAT)))
	var bi := int(floor(_beat_rt / bt))
	if _beat_i >= 0 and bi != _beat_i:
		_play("st_beat", null, 0.8)
	_beat_i = bi
	var lit := 0
	for pip in s[9]:
		if bool(pip[2]):
			lit += 1
	if lit > _lit_n:
		_play("st_sync", null, 0.8)
	_lit_n = lit


func _small_kaiju(pid: int) -> bool:
	for k in _cl.get("k", []):
		if int(k[0]) == pid:
			return int(k[1]) == 0
	return false


func _suit(p, c: Color) -> void:
	var pid: int = p.peer_id
	var cur: Array = _suited.get(pid, [])
	var key := c.to_html()
	if not cur.is_empty() and str(cur[0]) == key and is_instance_valid(cur[1]) and is_same(cur[4], p.get("_char")):
		return   # (a rebuilt body, e.g. a new outfit from the server, gets suited again)
	_unsuit(p)
	var vis = p.get("_visual")
	var ch = p.get("_char")
	if not (vis is Node3D):
		return
	var saved := []
	if ch is Node:
		var m := Look.mat(c)
		for mi in (ch as Node).find_children("*", "MeshInstance3D", true, false):
			saved.append([mi, (mi as MeshInstance3D).material_override])
			(mi as MeshInstance3D).material_override = m
	var hel := Look.helmet(c)
	(vis as Node3D).add_child(hel)
	hel.position = Vector3(0, 0.63, 0)
	var belt := Look.belt()
	(vis as Node3D).add_child(belt)
	belt.position = Vector3(0, -0.08, 0)
	_suited[pid] = [key, hel, belt, saved, ch]


func _unsuit(p) -> void:
	var pid: int = p.peer_id if p != null else 0
	if not _suited.has(pid):
		return
	var cur: Array = _suited[pid]
	_suited.erase(pid)
	for n in [cur[1], cur[2]]:
		if is_instance_valid(n):
			(n as Node).queue_free()
	for e in cur[3]:
		if is_instance_valid(e[0]):
			(e[0] as MeshInstance3D).material_override = e[1]


func _client_cleanup() -> void:
	if game == null:
		return
	for p in players():
		var vis = p.get("_visual")
		if vis is Node3D:
			(vis as Node3D).visible = true
		var lab = p.get("_label")
		if lab is Label3D:
			(lab as Label3D).transparency = 0.0
		_unsuit(p)
	if _cam_big and game.get("rig") != null:
		game.rig.dist_max = 16.0
		game.rig.dist = 7.5
	if _theme_on:
		_theme(false)


func _theme(on: bool) -> void:
	_theme_on = on
	if Audio.i == null:
		return
	if on:
		if _theme_player == null:
			_theme_player = AudioStreamPlayer.new()
			_theme_player.bus = "Music" if AudioServer.get_bus_index("Music") >= 0 else "Master"
			var bytes := FileAccess.get_file_as_bytes("res://games/sentai/theme.ogg")
			if not bytes.is_empty():
				var st := AudioStreamOggVorbis.load_from_buffer(bytes)
				st.loop = true
				_theme_player.stream = st
			add_child(_theme_player)
		Audio.music("")
		if _theme_player.stream != null:
			_theme_player.play()
	else:
		if _theme_player != null:
			_theme_player.stop()
		if is_inside_tree():
			Audio.music(MusicLib.set_for("sentai", self))


## Key chips for what you can do right now.
func prompt_for(player) -> String:
	if _cl.is_empty():
		return ""
	var me: int = player.peer_id
	for k in _cl.get("k", []):
		if int(k[0]) == me:
			match int(k[1]):
				0:
					return "{slap} swipe · {use} tail stomp"
				2:
					return "{slap} claw · {use} sneeze · {jump} body slam"
			return ""
	var hs: Dictionary = _cl.get("h", {})
	var hd = hs.get(me, hs.get(str(me), null))
	if hd == null:
		return ""
	var ss: Array = _cl.get("s", [])
	if int(hd[0]) >= ss.size():
		return ""
	var s: Array = ss[int(hd[0])]
	if int(s[8]) == 1:
		return "{use} GATTAI! together"
	if int(s[8]) == 2:
		return "{use} FINAL ATTACK! together"
	if int(s[0]) in [1, 2, 3]:
		var slots: Array = s[5]
		var j := slots.find(me)
		match SLOTS[j] if j >= 0 else "":
			"leg_l", "leg_r":
				return "%s: {move} walk (agree!) · {slap} stomp" % SLOT_NAMES[SLOTS[j]]
			"arm_l", "arm_r":
				return "%s: {slap} punch · {grab} block" % SLOT_NAMES[SLOTS[j]]
			"head":
				return "HEAD: {slap} visor beam"
			"cannon":
				return "CANNON: {slap} fire"
		return ""
	return "{slap} punch · {use} pose"


# ================================================================== bots (server)

func _pulse(t: float, period: float, off: float) -> bool:
	return fmod(t + off, period) < 0.1


## Pseudo-random jitter for a bot's sync press on beat n (the same for the whole beat).
func _jit(pid: int, n: int, span: float) -> float:
	var h := absi(hash(Vector2i(pid, n))) % 1000
	return span * float(h) / 1000.0


func bot_input(pid: int, t: float) -> Dictionary:
	var p = _pl(pid)
	if p == null or phase != "play":
		return {}
	t = _now
	var off := float(pid % 7) * 0.31
	var b := 0
	var m := Vector2.ZERO
	var aim: Vector3 = p.aim_flat
	if K.has(pid):
		var k: Dictionary = K[pid]
		if Net.lab == "sentai_foot":
			return {}   # (the lab measures the heroes: a kaiju that stands there and takes it)
		if int(k.st) == 0:
			var tgt := _nearest_building(p.global_position)
			var hero = _nearest_small_hero(p.global_position)
			var goal := Vector3.ZERO
			if hero != null and hero.global_position.distance_to(p.global_position) < 2.6:
				goal = hero.global_position
				b |= 4 if _pulse(t, 0.7, off) else 0
			elif tgt >= 0:
				goal = city[tgt].p
				if _bdist(tgt, p.global_position) < 1.8:
					b |= 4 if _pulse(t, 0.7, off) else 0
			var near := 0
			for h in _small_heroes():
				if _pl(h).global_position.distance_to(p.global_position) < 3.2:
					near += 1
			if near >= 2:
				b |= 8 if _pulse(t, 1.0, off) else 0
			var d: Vector3 = goal - p.global_position
			m = Vector2(d.x, d.z).limit_length(1.0) if Vector2(d.x, d.z).length() > 1.2 else Vector2.ZERO
			aim = Vector3(d.x, 0, d.z).normalized() if Vector2(d.x, d.z).length() > 0.1 else aim
		elif int(k.st) == 2:
			var pos: Vector3 = k.pos
			var robot := -1
			var rd := INF
			for i in SQ.size():
				if int(SQ[i].st) == 2:
					var dd := ((SQ[i].pos as Vector3) - pos).length()
					if dd < rd:
						rd = dd
						robot = i
			var goal := pos
			if robot >= 0 and rd < 16.0:
				goal = SQ[robot].pos
				var to := goal - pos
				m = Vector2(to.x, to.z).normalized() if rd > 6.0 else Vector2.ZERO
				aim = to.normalized()
				b |= 4 if _pulse(t, 1.2, off) and rd < 9.0 else 0
				b |= 8 if _pulse(t, 2.0, off) and rd < 15.0 else 0
				b |= 1 if _pulse(t, 2.5, off + 0.5) and rd < 7.5 else 0
			else:
				var tgt := _nearest_building(pos)
				if tgt >= 0:
					var to: Vector3 = (city[tgt].p as Vector3) - pos
					m = Vector2(to.x, to.z).limit_length(1.0)
					aim = to.normalized()
					b |= 8 if _pulse(t, 3.0, off) and to.length() < 14.0 else 0
					b |= 4 if _pulse(t, 1.2, off) and to.length() < 7.0 else 0
		return {"m": m, "r": m, "a": aim, "b": b}
	if HR.has(pid):
		var h: Dictionary = HR[pid]
		var s: Dictionary = SQ[int(h.sq)]
		if Net.lab == "sentai_grow" and int(s.st) == 0 and int(s.open) == 0:
			return {}   # (the lab measures the grow meter alone)
		var sync_press := func() -> int:
			var n := int(t / BEAT)
			var j := _jit(pid, n, 1.25)
			var ph := fmod(t, BEAT)
			return 8 if ph >= j and ph < j + 0.12 else 0
		if _pilot_sq(pid) >= 0:
			var tp := _target_of(int(h.sq))
			var slot: String = ""
			for sl in s.slots:
				if int(s.slots[sl]) == pid:
					slot = sl
			if tp == 0:
				return {"m": Vector2.ZERO, "b": 0}
			var to: Vector3 = (K[tp].pos as Vector3) - (s.pos as Vector3)
			var dist := Vector2(to.x, to.z).length()
			if int(K[tp].st) == 3:
				return {"m": Vector2.ZERO, "b": sync_press.call()}
			match slot:
				"leg_l", "leg_r":
					m = Vector2(to.x, to.z).normalized() * 0.9 if dist > 6.0 else Vector2.ZERO
				"arm_l", "arm_r":
					var per := 1.3
					var o := 0.0 if slot == "arm_r" else (0.65 if int(t / 5.2) % 3 != 0 else 0.05)
					b |= 4 if _pulse(t, per, o) and dist < ARM_REACH else 0
					b |= 2 if fmod(t + off, 6.0) > 5.0 else 0
				"head", "cannon":
					aim = ((K[tp].pos as Vector3) + Vector3.UP * 6.0 - ((s.pos as Vector3) + Vector3.UP * 10.0)).normalized()
					b |= 4 if _pulse(t, 2.4 if slot == "head" else 1.6, off) else 0
			return {"m": m, "r": m, "a": aim, "b": b}
		if int(s.open) == 1:
			if Net.lab in ["sentai_combine", "sentai_shot_sync"] and float(s.open_t) < 6.0:
				# (lab) out of sync: everyone presses on their own 3 s cycle, spread out
				var ph := fmod(t + float(int(h.ci)) * 0.7, 3.0)
				return {"m": Vector2.ZERO, "a": aim, "b": 8 if ph < 0.1 else 0}
			return {"m": Vector2.ZERO, "a": aim, "b": sync_press.call()}
		if Net.lab == "sentai_net" and not h.has("posed_at") and float(h.pose_cd) <= 0.0 and t > 4.0:
			return {"m": Vector2.ZERO, "a": aim, "b": 8}   # (lab) pose once so the client hears st_pose_boom
		var kp := 0
		var kd := INF
		for q in K:
			var kb = _pl(q)
			if kb != null and int(K[q].st) == 0:
				var dd: float = kb.global_position.distance_to(p.global_position)
				if dd < kd:
					kd = dd
					kp = q
		if kp != 0:
			var d: Vector3 = _pl(kp).global_position - p.global_position
			m = _steer(p.global_position, Vector2(d.x, d.z).limit_length(1.0)) if kd > 1.6 else Vector2.ZERO
			aim = Vector3(d.x, 0, d.z).normalized()
			if kd < 2.2:
				b |= 4 if _pulse(t, 0.38, off) else 0
			if kd < 6.0 and float(h.pose_cd) <= 0.0 and fmod(t + off * 3.0, 3.5) < 0.1:
				b |= 8
		else:
			for q in K:
				if int(K[q].st) in [1, 2, 3]:
					var d: Vector3 = (K[q].pos as Vector3) - p.global_position
					var want := d.normalized() * (d.length() - 9.0)
					m = _steer(p.global_position, Vector2(want.x, want.z).limit_length(1.0)) if absf(d.length() - 9.0) > 1.5 else Vector2.ZERO
		return {"m": m, "r": m, "a": aim, "b": b}
	return {}


## Bots walk the streets: a building right ahead turns the move toward whichever side is clear.
func _steer(from: Vector3, m: Vector2) -> Vector2:
	if m.length() < 0.1:
		return m
	var d := m.normalized()
	for ang in [0.0, 0.8, -0.8, 1.5, -1.5, 2.3, -2.3]:
		var r := d.rotated(ang)
		var probe := from + Vector3(r.x, 0, r.y) * 1.4
		var clear := true
		for i in city.size():
			if city[i].up and _bdist(i, probe) < 0.55:
				clear = false
				break
		if clear:
			return r * m.length()
	return m


func _nearest_building(at: Vector3) -> int:
	var best := -1
	var bd := INF
	for i in city.size():
		if city[i].up:
			var d := _bdist(i, at)
			if d < bd:
				bd = d
				best = i
	return best


func _nearest_small_hero(at: Vector3):
	var best = null
	var bd := INF
	for h in _small_heroes():
		var hp = _pl(h)
		var d: float = hp.global_position.distance_to(at)
		if d < bd:
			bd = d
			best = hp
	return best


# ================================================================== results

func extra_results() -> Array:
	var lines: Array = []
	award(lines, dealt, "Hero of the Episode: %s (%d damage)", "fame")
	award(lines, smashed, "Kaiju of the Week: %s (%d buildings)", "fame")
	award(lines, poses, "Most Explosive Poser: %s (%d poses)", "fame")
	award(lines, combos, "Combo Master: %s (%d combos)", "fame")
	award(lines, collateral, "Collateral Damage: %s (%d buildings stepped on)", "shame")
	award(lines, trips, "Two Left Feet: %s (%d trips)", "shame")
	return lines


func round_lines() -> Array:
	return []


func unstuck_allowed(p) -> String:
	if p.freeze:
		return "you're inside something big"
	return ""


# ================================================================== labs (lab.sh sentai_*)

var _slab_t := 0.0
var _lab_done := false


func _lab_setup() -> void:
	match Net.lab:
		"sentai_shot_results":   # (screenshot: one quick episode is the whole match, then the results card)
			round_n = ROUNDS
			for i in city.size():
				if _flat / city_total < CITY_TARGET - 0.02:
					_flatten(i, 0)
		"sentai_net":
			for pid in K:
				K[pid].grow = 0.85
		"sentai_combine", "sentai_robot", "sentai_finish", "sentai_shot_sync", "sentai_shot_giant", "sentai_shot_combine", "sentai_shot_robot", "sentai_shot_finish":
			for pid in K:
				K[pid].grow = 1.0


func _lab_tick(dt: float) -> void:
	_slab_t += dt
	if _lab_done or round_n != 1:
		return
	var kp: int = K.keys()[0] if not K.is_empty() else 0
	match Net.lab:
		"sentai_shot_finish":   # (screenshot: straight to the knees, then the saber)
			if int(SQ[0].st) == 2 and kp != 0 and int(K[kp].st) == 2:
				K[kp].hp = 0.0
		"sentai_shot_giant":
			SQ[0].ccd = 99.0   # (screenshot: the giant over the city, the squad still on foot)
		"sentai_city":
			lab_m["flat"] = _flat_list.size()
			lab_m["share"] = snappedf(_flat / maxf(city_total, 1.0), 0.01)
			if _slab_t > 25.0 and not lab_m.has("forced"):
				lab_m["forced"] = true
				lab_m["flat_by_kaiju_25s"] = _flat_list.size()
				# the rest of the city "falls" at once: the kaiju must win the episode
				for i in city.size():
					if city[i].up and _flat / city_total < CITY_TARGET - 0.01:
						_flatten(i, kp)
			if phase == "play" and _ending > 0.0:
				lab_m["kaiju_won"] = _end_ids == it_ids()
				var body_ok := true
				for i in _flat_list:
					if (city[i].body as StaticBody3D).collision_layer != 0:
						body_ok = false
				lab_m["colliders_off"] = body_ok
				_lab_finish(int(lab_m.flat_by_kaiju_25s) >= 3 and bool(lab_m.kaiju_won) and body_ok, "kaiju flattened <3 buildings in 25 s, or no kaiju win")
			elif _slab_t > 60.0:
				_lab_finish(false, "no end")
		"sentai_foot":
			if kp != 0:
				lab_m["kaiju_hp"] = snappedf(float(K[kp].hp), 0.1)
				if int(K[kp].st) == 1 and not lab_m.has("grew_at"):
					lab_m["grew_at"] = snappedf(_now, 0.1)
					lab_m["grew_by_hp"] = bool(K[kp].by_hp)
					lab_m["poses"] = poses.values().reduce(func(a, b): return a + b, 0)
					lab_m["combos"] = combos.values().reduce(func(a, b): return a + b, 0)
					_lab_finish(bool(K[kp].by_hp) and int(lab_m.poses) >= 2 and int(lab_m.get("fx_boom", 0)) >= 3, "kaiju didn't fall to the heroes, or too few poses/explosions")
			if _slab_t > 60.0:
				_lab_finish(false, "heroes never beat the kaiju in 60 s")
		"sentai_grow":
			if kp != 0:
				lab_m["grow"] = snappedf(float(K[kp].grow), 0.01)
				if int(K[kp].st) == 2 and not lab_m.has("giant_at"):
					lab_m["giant_at"] = snappedf(_now, 0.1)
					var body = _pl(kp)
					lab_m["parked"] = body != null and body.freeze and body.global_position.y > GIANT_Y - 0.5
					_lab_finish(_now < GROW_TIME + GROW_ANIM + 1.0 and bool(lab_m.parked), "too slow or the body isn't parked in the giant")
			if _slab_t > 70.0:
				_lab_finish(false, "never grew")
		"sentai_combine":
			if not lab_m.has("combined_at") and int(SQ[0].st) == 0 and int(SQ[0].open) == 1:
				lab_m["open_at"] = lab_m.get("open_at", snappedf(_now, 0.1))
			if lab_m.has("combined_at") and int(SQ[0].st) == 2:
				var parked := true
				for slot in SQ[0].slots:
					var p = _pl(int(SQ[0].slots[slot]))
					if p != null and not p.freeze:
						parked = false
				lab_m["pilots_parked"] = parked
				var early: bool = float(lab_m.combined_at) - float(lab_m.get("open_at", 0.0)) < 3.0
				_lab_finish(parked and not early and not bool(lab_m.combined_forced), "combined during the out-of-sync phase, forced, or pilots not parked")
			if _slab_t > 60.0:
				_lab_finish(false, "never combined")
		"sentai_robot":
			if int(SQ[0].st) == 2:
				_lab_robot(dt)
			if _slab_t > 60.0:
				_lab_finish(false, "robot never ready")
		"sentai_finish":
			if int(SQ[0].st) == 2 and kp != 0 and int(K[kp].st) == 2 and not lab_m.has("low"):
				lab_m["low"] = true
				K[kp].hp = 3.0
			if _ending > 0.0:
				lab_m["squad_won"] = _end_ids == crowd_ids()
				_lab_finish(bool(lab_m.squad_won) and lab_m.has("finisher_at"), "no finisher or no squad win")
			if _slab_t > 80.0:
				_lab_finish(false, "no finish")
		"sentai_voices":
			if not lab_m.has("_posed") and _now > 0.5:
				lab_m["_posed"] = true
				for pid in HR.keys():
					if _pl(pid) != null:
						_pose(pid)
						for line in ["kiai", "yatta", "nani"]:
							_hero_vo(pid, line)
			elif lab_m.has("_posed") and _now > 4.0:
				_lab_voices_check()
		"sentai_scale":
			lab_m["kaiju"] = K.size()
			lab_m["squads"] = SQ.size()
			var robots := 0
			for s in SQ:
				if int(s.st) == 2:
					robots += 1
			lab_m["robots_max"] = maxi(int(lab_m.get("robots_max", 0)), robots)
			if int(lab_m.robots_max) >= 2 or _slab_t > 90.0:
				_lab_finish(K.size() == 2 and SQ.size() == 2 and int(lab_m.robots_max) >= 2, "expected 2 kaiju, 2 squads, 2 robots")


var _lab_rs := {}


## Leg control: both legs push the same way (it walks), then opposite ways (it trips); arms punch.
func _lab_robot(dt: float) -> void:
	var s: Dictionary = SQ[0]
	if _lab_rs.is_empty():
		_lab_rs = {"t": 0.0, "p0": s.pos}
	_lab_rs.t = float(_lab_rs.t) + dt
	var t: float = _lab_rs.t
	var kp: int = K.keys()[0]
	K[kp].hp = maxf(float(K[kp].hp), 20.0)   # (keep it standing for the whole test)
	var ll := _pilot_of(s, "leg_l")
	var lr := _pilot_of(s, "leg_r")
	var c: Vector3 = -(_lab_rs.p0 as Vector3)
	var away := Vector2(c.x, c.z).normalized() if Vector2(c.x, c.z).length() > 3.0 else Vector2(1, 0)
	if t < 3.0:
		for q in [ll, lr]:
			if q != 0:
				game.inputs[q] = {"m": away, "b": 0}
	elif t < 3.1:
		lab_m["walked_m"] = snappedf(((s.pos as Vector3) - (_lab_rs.p0 as Vector3)).length(), 0.1)
	elif t < 6.0:
		if ll != 0:
			game.inputs[ll] = {"m": away, "b": 0}
		if lr != 0:
			game.inputs[lr] = {"m": -away, "b": 0}
		lab_m["tripped"] = int(trips.size() > 0 or float(s.stag) > 0.0) | int(lab_m.get("tripped", 0))
	elif t < 14.0:
		# walk into the kaiju, punch with both arms (the bots' arm rhythm makes doubles)
		K[K.keys()[0]].pos = (s.pos as Vector3) + Vector3(-sin(float(s.yaw)), 0, -cos(float(s.yaw))) * 6.0
	else:
		_lab_finish(float(lab_m.get("walked_m", 0.0)) > 6.0 and int(lab_m.get("tripped", 0)) == 1 and int(lab_m.get("arm_hits", 0)) >= 3,
			"legs didn't walk, didn't trip, or arms didn't land")


## The casting, written out (not derived from VOICE): each colour's voice, the same slot in both squads.
const LAB_CAST := {"RED": "red", "BLUE": "blue", "YELLOW": "yellow", "GREEN": "green", "PINK": "pink", "GOLD": "gold",
	"BLACK": "red", "WHITE": "blue", "ORANGE": "yellow", "PURPLE": "green", "SILVER": "pink"}
## Voice lines that aren't a hero's own, and the placeholders that must be gone.
const LAB_VO_SHARED := ["st_vo_title", "st_vo_henshin", "st_vo_team", "st_vo_gattai_q", "st_vo_gattai", "st_vo_kansei",
	"st_vo_final", "st_vo_jikai", "st_vo_kyodaika", "st_vo_laugh", "st_vo_kaiju_nani"]
const LAB_VO_GONE := ["st_pose_vo"]


## sentai_voices: every hero's pose / kiai / yatta / nani went out as their own colour's voice event, was played
## on this screen, and the event has clips; every shared line and kaiju summon has clips; the placeholders are gone.
func _lab_voices_check() -> void:
	var bad: Array = []
	var vo: Dictionary = lab_m.get("vo", {})
	var colours := {}
	for pid in HR:
		var c: String = COLOR_NAMES[int(HR[pid].sq) % 2][int(HR[pid].ci)]
		colours[c] = true
		var want := {"call": "st_vo_call_" + c.to_lower()}
		for line in ["kiai", "yatta", "nani"]:
			want[line] = "st_vo_%s_%s" % [LAB_CAST[c], line]
		for line in want:
			var got := str(vo.get("%s/%s" % [c, line], ""))
			if got != want[line]:
				bad.append("%s %s: sent %s, want %s" % [c, line, got, want[line]])
			elif int(snd_n.get(got, 0)) == 0:
				bad.append("%s not played" % got)
	if colours.size() != LAB_CAST.size():
		bad.append("colours covered: %s" % ",".join(colours.keys()))
	var need: Array = LAB_VO_SHARED.duplicate()
	for kd in KAIJU:
		need.append("st_vo_summon_" + str(kd[0]).to_lower())
	for c in LAB_CAST:
		need.append("st_vo_call_" + str(c).to_lower())
		for line in ["kiai", "yatta", "nani"]:
			need.append("st_vo_%s_%s" % [LAB_CAST[c], line])
	var clips := 0
	for ev in need:
		var n := Audio.load_event(ev).size()
		clips += n
		if n == 0:
			bad.append("no clips: " + ev)
	for ev in LAB_VO_GONE:
		if not Audio.load_event(ev).is_empty():
			bad.append("placeholder still there: " + ev)
	for ev in ["st_vo_title", "st_vo_henshin"]:
		if int(snd_n.get(ev, 0)) == 0:
			bad.append(ev + " not played")
	var summons := 0
	for kp in K:
		summons += int(snd_n.get("st_vo_summon_" + str(KAIJU[int(K[kp].nm)][0]).to_lower(), 0))
	if summons < K.size():
		bad.append("kaiju summons heard %d of %d" % [summons, K.size()])
	lab_m.erase("vo")
	lab_m["heroes"] = HR.size()
	lab_m["kaiju"] = K.size()
	lab_m["colours"] = colours.size()
	lab_m["events"] = need.size()
	lab_m["clips"] = clips
	if not bad.is_empty():
		lab_m["bad"] = bad.slice(0, 8)
	_lab_finish(bad.is_empty(), "a colour's voice line is wrong, unheard or missing (see bad)")


func _lab_finish(ok: bool, why: String) -> void:
	if _lab_done:
		return
	_lab_done = true
	if not ok:
		lab_m["FAIL"] = why
	if lab_m.get("captions", []).size() > 12:
		lab_m.erase("captions")
	lab_report()


# ------------------------------------------------------------------ net lab (a real --join client)

var _net_kid := 0
var _net_t := 0.0

## Sounds that must have played on a screen during a full bot match (sentai_match, the host's own view) and on
## a real --join client's (sentai_net): every phase of an episode. "x*" = any event starting with x.
const SND_MATCH := ["st_vo_title", "st_vo_henshin", "st_vo_summon_*", "st_telop", "st_punch", "st_vo_call_*", "st_pose_boom",
	"st_kaiju_step", "st_swipe", "st_roar", "st_collapse", "st_grow", "st_vo_kyodaika", "st_vo_gattai", "st_limb_fly", "st_limb_lock",
	"st_gattai_hit", "st_vo_kansei", "st_robot_step", "st_robot_punch", "st_vo_jikai"]
const SND_NET := ["st_vo_title", "st_vo_henshin", "st_vo_summon_*", "st_telop", "st_vo_call_*", "st_pose_boom", "st_kaiju_step", "st_roar",
	"st_collapse", "st_grow", "st_vo_kyodaika", "st_vo_gattai", "st_limb_lock", "st_gattai_hit", "st_vo_kansei", "st_robot_step"]


func _snd_missing(want: Array, got: Dictionary) -> Array:
	return want.filter(func(e): return not got.keys().any(func(g): return (str(g) == e or (e.ends_with("*") and str(g).begins_with(e.trim_suffix("*")))) and int(got[g]) > 0))


## snd_n without the "st_" prefixes (shorter lab lines).
func _snd_short() -> Dictionary:
	var out := {}
	for e in snd_n:
		out[str(e).trim_prefix("st_")] = snd_n[e]
	return out


var _pace_us := 0
var _pace_n := 0


func _net_host_tick() -> void:
	if _lab_done:
		return
	# --fixed-fps runs frames flat out: hold each to its 60 Hz slot so the client sees a real-time episode.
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
	_net_t += get_process_delta_time()
	if _net_kid == 0 and Net._port != 0 and _net_t > 1.0:
		var args := PackedStringArray(["--headless"])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Viewer", "--lab=sentai_net_client"])
		_net_kid = OS.create_process(OS.get_executable_path(), args)
	if _net_t > 200.0 and not _lab_done:
		_net_finish({"FAIL": "timeout"})


func _net_finish(d: Dictionary) -> void:
	if _net_kid > 0:
		OS.kill(_net_kid)
		_net_kid = 0
	_lab_done = true
	lab_m.merge(d, true)
	lab_m.erase("captions")
	lab_report()


@rpc("any_peer", "call_remote", "reliable")
func _s_net_report(d: Dictionary) -> void:
	if not multiplayer.is_server() or Net.lab != "sentai_net":
		return
	var client: int = multiplayer.get_remote_sender_id()
	d["client_is_peer"] = Net.is_peer(client)
	d["client_role"] = "kaiju" if K.has(client) else ("hero" if HR.has(client) else "none")
	var heard: Dictionary = d.get("snd", {})
	var missing := _snd_missing(SND_NET, heard)
	if not missing.is_empty():
		d["snd_missing"] = missing
	var short := {}
	for e in heard:
		short[str(e).trim_prefix("st_")] = heard[e]
	d["snd"] = short
	var ok: bool = int(d.get("states", 0)) > 100 and int(d.get("caps", 0)) >= 3 and bool(d.get("saw_robot", false)) and bool(d.get("saw_giant", false)) \
		and int(d.get("flat_max", 0)) > 0 and bool(d.get("client_is_peer", false)) and missing.is_empty()
	if not ok:
		d["FAIL"] = "the client didn't see (or hear) the whole episode"
	_net_finish(d)


var _nc_sent := false
var _nc_t := 0.0


func _net_client_tick(dt: float) -> void:
	_nc_t += dt
	for k in _cl.get("k", []):
		if int(k[1]) >= 2:
			lab_c["saw_giant"] = true
	for s in _cl.get("s", []):
		if int(s[0]) in [2, 3]:
			lab_c["saw_robot"] = true
	if not _robots.is_empty():
		lab_c["robot_drawn"] = true
	if not _kmodels.is_empty():
		lab_c["kaiju_drawn"] = true
	var done: bool = str(_cl.get("ph", "")) == "post" or _nc_t > 170.0
	if done and not _nc_sent and multiplayer.has_multiplayer_peer():
		_nc_sent = true
		lab_c["ended_in"] = snappedf(_nc_t, 0.1)
		lab_c["snd"] = snd_n
		rpc_id(1, "_s_net_report", lab_c)
