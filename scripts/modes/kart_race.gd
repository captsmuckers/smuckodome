extends "res://scripts/modes/mode.gd"
## CUL-DE-SAC CUP: a 3-lap kart race round the neighbourhood, on one of three tracks (picked at random each race,
## never the same one twice in a row): MAPLE COURT (the cul-de-sac loop), PINECONE PARK (the hillside) and
## BACK ALLEY 500 (backyards and alleys). Tracks live in scripts/modes/kart/.
## Drive: W/S or RT/LT gas/brake, A/D or stick steer. Hold Shift/LB or Space/A while turning = drift; the longer
## you hold it, the bigger the boost when you let go (blue, orange, pink sparks). RMB/RB (or E/X) uses your item.
## Yard-sale boxes hand out items; the further back you are, the better they get. Grass is slow.
## Fewer than 4 humans? The neighbours join in (CPU karts). Fall in the water = back to the last checkpoint.
## The best-placed human who finishes wins (alone with the CPUs: only 1st place overall). A human crossing the
## line starts the 30 s for everyone else. The match clock running out ends the race: the furthest-along
## human takes it (the race's overtime). Up to 16 karts: four columns on the grid from 9.

const Fx = preload("res://scripts/fx.gd")
const Records = preload("res://scripts/records.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)
const Audio = preload("res://scripts/audio.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const KD = preload("res://scripts/modes/kart/kart_drive.gd")   # the arcade handling (server + own-kart prediction)
const LAPS := 3
const BASE_SPEED := 13.5
const CPU_FILL := 4          # CPU neighbours fill the grid up to this many karts
const FINISH_WINDOW := 30.0  # seconds the rest get once a human crosses the line
const KART_MODELS := ["car/kart-oodi", "car/kart-ooli", "car/kart-oopi"]   # (the old toy karts: --kart-compare shots only)
## The go-kart (owner 2026-12-05: the toy kart looked squished): "Kart" by scaranto, CC0 (models/CREDITS.txt).
## Drawn at its own proportions, KART_LEN long, over the unchanged physics box (kart_drive.gd fit_body);
## its body panels take the racer's colour (KART_TINT: the model's material names).
const KART_MODEL := "car/gokart"
const KART_LEN := 1.95
const KART_YAW := 90.0
const KART_TINT := ["Material.001", "Material.016"]
const CPU_NAMES := ["Gary Next Door", "Mrs. Henderson", "Coach Dave", "Little Timmy", "Grandpa Lou", "The Paperboy",
	"Barb (HOA)", "Pool Guy Steve", "Dentist Ron", "Twins (both)", "Mail Carrier Jo"]
const TRACKS := {"court": preload("res://scripts/modes/kart/court.gd"), "park": preload("res://scripts/modes/kart/park.gd"),
	"alley": preload("res://scripts/modes/kart/alley.gd"), "beach": preload("res://scripts/modes/kart/beach.gd"),
	"jungle": preload("res://scripts/modes/kart/jungle.gd"), "factory": preload("res://scripts/modes/kart/factory.gd"),
	"harbour": preload("res://scripts/modes/kart/harbour.gd"), "snow": preload("res://scripts/modes/kart/snow.gd"),
	"neon": preload("res://scripts/modes/kart/neon.gd"), "haunted": preload("res://scripts/modes/kart/haunted.gd"),
	"volcano": preload("res://scripts/modes/kart/volcano.gd"), "space": preload("res://scripts/modes/kart/space.gd")}
## CUPS (Mario Kart style): four tracks in order, points per finishing place, standings between races, a podium
## and the pay at the end. Easiest first. The pre-game map vote picks a cup (scripts/map_vote.gd); a single
## track is still there as the host's DEFAULT MAP (or --track=). Cup state lives on the server between the
## races (static `cup`: each race is its own load of this mode, like the practice round's reload).
const CUPS := [
	{"id": "cup_picnic", "name": "PICNIC CUP", "tracks": ["court", "beach", "jungle", "factory"]},
	{"id": "cup_thunder", "name": "THUNDER CUP", "tracks": ["park", "harbour", "snow", "neon"]},
	{"id": "cup_inferno", "name": "INFERNO CUP", "tracks": ["alley", "haunted", "volcano", "space"]},
]
const CUP_POINTS := [15, 12, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1]   # 1st..12th (13th-16th: 0)
const STANDINGS_T := 10.0   # seconds of standings between races
## Every track, in cup order (CUPS above).
const TRACK_IDS := ["court", "beach", "jungle", "factory", "park", "harbour", "snow", "neon", "alley", "haunted", "volcano", "space"]
## Item names as shown to players
const ITEM_NAMES := {"pie": "FLYING PIE", "sprinkler": "LAWN SPRINKLER", "gnome": "GARDEN GNOME", "coupon": "COUPON",
	"blower": "LEAF BLOWER", "jet": "BLOWER JETPACK", "cart": "RUNAWAY CART", "lemonade": "LEMONADE SPILL",
	"floatie": "POOL FLOATIE", "horn": "AIR HORN", "hoa": "HOA LETTER", "decoy": "FAKE YARD SALE"}
const ITEM_HOW := {"pie": "throw ahead", "sprinkler": "drop a trap", "gnome": "drop a roadblock",
	"coupon": "speed boost", "blower": "blast karts ahead", "jet": "rocket boost", "cart": "bowl it ahead",
	"lemonade": "slippery puddle behind", "floatie": "blocks one hit", "horn": "blast everyone near you",
	"hoa": "fine everyone ahead", "decoy": "drop a fake item box"}
## Drift: charge (seconds) for boost levels 1-3, and how long each boost lasts
const SPARK_COLORS := [Color(0.85, 0.85, 0.8), Color(0.35, 0.65, 1.0), Color(1.0, 0.55, 0.12), Color(1.0, 0.3, 0.85)]

static var last_track := ""
## Server: the cup in progress ({} = a single race): {"id", "race" (0-based), "pts": {pid: points},
## "names": {pid: name}, "cpu": {pid: bool}, "places": {pid: [place per race]}, "play": {pid: seconds}}
static var cup := {}
static var last_cup := ""
var quiet_go := false        # (prematch.gd: no GO! from the pre-match on races 2-4; the grid does its own)
var _stand_t := 0.0
static var last_box_seed := 0   # (a practice round's real race on the same track keeps its box rows)
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")

var T = null                # the track (scripts/modes/kart/track.gd)
var track_id := ""
var box_seed := 0            # the item-box rows (scripts/modes/kart/track.gd apply_rows; 0 = classic). Rides on _c_track.
var laps := LAPS
var racers: Array = []      # Dictionaries, see _new_racer
var by_pid := {}
var state := "intro"        # intro -> grid -> race -> done
var race_t := 0.0
var _grid_t := 0.0
var _first_fin_t := -1.0     # the first HUMAN across the line (starts FINISH_WINDOW); track labs: anyone
var _any_fin := false
var timed_out := false
var winner_pid := 0          # the human who took the cup (0 = nobody: the CPUs did)
var _fin_order: Array = []
var boxes: Array = []       # [prop, home Vector3, respawn timer]
var traps: Array = []       # sprinklers: [prop, owner pid, life]
var gnomes: Array = []      # [prop, owner pid]
var pies: Array = []        # [prop, owner pid]
var carts: Array = []       # runaway carts: [prop, owner pid, age, hits, already-hit pids]
var slicks: Array = []      # lemonade: [prop, owner pid, life, uses]
var decoys: Array = []      # fake boxes: [prop, owner pid, life, home]
var _me_t := 0.0
var _cpu_n := 0
var _clock := 0.0
# client side: what the server last told us about our own kart; engine/skid sound players per kart
var _me := {}
var _eng := {}
var _eng_streams: Array = []
var _skid_streams: Array = []


func _init() -> void:
	title = "CUL-DE-SAC CUP"
	blurb = "3 laps round the neighbourhood. Drift for boosts, grab yard-sale items."
	kill_y = -12.0
	time_left = 330.0
	cam_dist = 7.0
	cam_pitch = -14.0
	cam_offset = Vector3(0, 6, 9)
	cam_focus = Vector3(0, 0, 8)


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2), read with setting(id) on the server. CUP / TRACK is
## the map vote (scripts/map_vote.gd: each cup and each single track); YARD SALES is the shared LEVEL row (the box
## rows' seed, LevelSeed.pick); CPU NEIGHBOURS is the shared BOTS row.
static func settings() -> Array:
	return [
		{"use": "map", "label": "CUP / TRACK"},
		{"id": "laps", "label": "LAPS", "default": LAPS, "applies": "level", "choices": [[2, "2 LAPS"], [3, "3 LAPS"], [5, "5 LAPS"]],
			"help": "Laps per race. The race clock grows with them."},
		{"use": "bots", "label": "CPU NEIGHBOURS", "help": "CPU karts fill the grid."},
		{"use": "level", "label": "YARD SALES", "help": "GENERATED: new item box rows every race. CLASSIC: the hand-placed ones."},
		{"id": "cpu_fill", "label": "CPU GRID", "default": CPU_FILL, "applies": "level", "choices": [[4, "FILL TO 4"], [8, "FILL TO 8"]],
			"advanced": true, "help": "How many karts the CPU neighbours fill the grid up to."},
		{"id": "items", "label": "ITEMS", "type": "toggle", "default": true, "applies": "level", "advanced": true,
			"help": "OFF: no yard sale boxes, just driving."},
	]


# ------------------------------------------------------------------ the track (server picks, every peer builds)

func _pick_track() -> String:
	for a in OS.get_cmdline_user_args():
		var s := str(a)
		if s.begins_with("--track=") and TRACKS.has(s.substr(8)):
			return s.substr(8)
	match Net.lab:
		"kart", "kart_solo", "kart_drift", "kart_items", "kart_court", "kart_grid16", "kart_rules":
			return "court"
		"kart_park", "kart_jump":
			return "park"
		"kart_alley":
			return "alley"
	if Net.lab.begins_with("kart_track_") and TRACKS.has(Net.lab.substr(11)):   # one race per track (track_lab())
		return Net.lab.substr(11)
	if Net.lab.begins_with("hitbox_fit_"):   # the collider fit labs, one per track (scripts/hitbox_audit.gd)
		return Net.lab.get_slice("_", Net.lab.get_slice_count("_") - 1)
	var pool: Array = TRACK_IDS.filter(func(t): return t != last_track)
	return pool[randi() % pool.size()]


func build_static() -> void:
	if not game.is_server:
		return   # clients build when the server tells them which track (_c_track)
	var t := _resolve_level(str(game.replay_level))
	# Box rows: --kart-seed=N / --level-seed=N, 0 in labs, else random; the same again when the same track reloads
	var bs := LevelSeed.pick(game, "kart")
	if game.replay_level == t and t == last_track and LevelSeed.forced("kart") < 0 and LevelSeed.setting_seed(game) < 0 and Net.lab == "":
		bs = last_box_seed
	last_track = t
	last_box_seed = bs
	_set_track(t, _grid_cols(), bs)
	for pid in Net.audience():   # (spectators too)
		if pid != 1:
			rpc_id(pid, "_c_track", t, T.grid_cols, box_seed)


## What this load races: a single track (a track id, --track=, every lab), a cup's first race (a cup id,
## --cup=, the default when nothing is asked for) or the next race of the cup in progress ("<cup>@<race>").
## Sets `cup` and returns the track.
func _resolve_level(want: String) -> String:
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--cup=") and cup_of(str(a).substr(6)) != {} and want == "":
			want = str(a).substr(6)
	if TRACKS.has(want):
		cup = {}
		return want
	if want.contains("@"):
		var cid := want.get_slice("@", 0)
		var k := int(want.get_slice("@", 1))
		if not cup.is_empty() and cup.id == cid and k > 0 and k < 4:
			cup.race = k
			quiet_go = true
			return cup_of(cid).tracks[k]
		want = cid   # (a stale key: start that cup over)
	if want == "" and Net.lab == "kart_cup":
		want = CUPS[0].id
	if want == "" and ((Net.lab != "" and not Net.lab.begins_with("prematch")) or _arg_track() != ""):
		cup = {}
		return _pick_track()
	var c := cup_of(want)
	if c.is_empty():
		var pool: Array = CUPS.filter(func(x): return x.id != last_cup)
		c = pool[randi() % pool.size()]
	cup = {"id": c.id, "race": 0, "pts": {}, "names": {}, "cpu": {}, "places": {}, "play": {}}
	last_cup = c.id
	return c.tracks[0]


func _arg_track() -> String:
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--track="):
			return str(a).substr(8)
	return ""


static func cup_of(id: String) -> Dictionary:
	for c in CUPS:
		if c.id == id:
			return c
	return {}


## The cup in progress' name and race ("" = a single race), for the HUD title and the client's standings.
func cup_label() -> String:
	if cup.is_empty():
		return ""
	return "%s %d/4" % [cup_of(cup.id).name, int(cup.race) + 1]


## Four grid columns from 9 karts (review 3.8 S2: slots 8+ started 21 m back): humans + the CPU fill.
func _grid_cols() -> int:
	var n := maxi(Net.players.size(), _cpu_fill())
	return 4 if n > 8 else 2


func _cpu_fill() -> int:
	match Net.lab:
		"kart":
			return 8
		"kart_grid16":
			return 16
		"kart_court", "kart_park", "kart_alley":
			return 6
		"kart_drift":
			return 0
		"kart_items":
			return 3
		"kart_jump":
			return 2
		"kart_rules":
			return 4
		"kart_feel":
			return 2
		"kart_net":
			return 0
		"kart_cup":
			return 6
	if track_lab():
		return 6
	return int(setting("cpu_fill")) if preload("res://scripts/bots.gd").on() else 0   # BOTS OFF (the yard's BOTS box): no CPU karts


## A one-lap race on one track with 6 karts, everyone on autopilot (half take the shortcuts): kart_court,
## kart_park, kart_alley and kart_track_<id> (every other track).
static func track_lab() -> bool:
	return Net.lab in ["kart_court", "kart_park", "kart_alley"] or (Net.lab.begins_with("kart_track_") and TRACKS.has(Net.lab.substr(11)))


func _set_track(t: String, cols := 2, bs := 0) -> void:
	track_id = t
	box_seed = bs
	T = TRACKS[t].new()
	T.grid_cols = cols
	T.setup(self)
	T.apply_rows(bs)   # (before build: the YARD SALE signs stand by the rows)
	T.build()
	call_deferred("_apply_look", T.look)   # (after game.gd Lighting.for_mode, which runs right after build_static)
	wall_in_level()   # hard walls round the whole course (playtest: nobody leaves the map)


# ------------------------------------------------------------------ the track's sky and light
# Each track can bring its own sky (a night city, a volcano's red dusk...): track.gd `look`. Applied to the
# shared WorldEnvironment / sun after the track is built, put back when the mode goes (_exit_tree), so the next
# mode's Lighting.for_mode starts from the game's normal look.
var _look_saved := {}


func _apply_look(lk: Dictionary) -> void:
	if lk.is_empty() or DisplayServer.get_name() == "headless" or not is_inside_tree():
		return
	for we in get_tree().get_nodes_in_group("look_env"):
		var env: Environment = (we as WorldEnvironment).environment
		if env == null:
			continue
		var sm := env.sky.sky_material as ShaderMaterial if env.sky else null
		var saved := {"env": env, "ambient": env.ambient_light_energy, "fog": env.fog_light_color, "fog_begin": env.fog_depth_begin,
			"fog_end": env.fog_depth_end, "exposure": env.tonemap_exposure, "sm": sm, "sky": {}}
		if sm:
			for k in ["top_color", "horizon_color", "haze_color", "ground_color", "cloud_cover", "energy", "cloud_lit", "cloud_shade"]:
				saved.sky[k] = sm.get_shader_parameter(k)
			var keys := {"top": "top_color", "horizon": "horizon_color", "haze": "haze_color", "ground": "ground_color",
				"clouds": "cloud_cover", "sky_energy": "energy", "cloud_lit": "cloud_lit", "cloud_shade": "cloud_shade"}
			for k in keys:
				if lk.has(k):
					sm.set_shader_parameter(keys[k], lk[k])
		env.ambient_light_energy = float(lk.get("ambient", env.ambient_light_energy))
		env.fog_light_color = lk.get("fog", env.fog_light_color)
		if not OS.get_cmdline_user_args().has("--clear-air"):   # (overview pictures keep the haze pushed back)
			env.fog_depth_begin = float(lk.get("fog_begin", env.fog_depth_begin))
			env.fog_depth_end = float(lk.get("fog_end", env.fog_depth_end))
		env.tonemap_exposure = float(lk.get("exposure", env.tonemap_exposure))
		_look_saved["env"] = saved
	for l in get_tree().get_nodes_in_group("main_sun"):
		var sun := l as DirectionalLight3D
		_look_saved["sun"] = {"sun": sun, "energy": sun.light_energy, "color": sun.light_color, "rot": sun.rotation_degrees,
			"base": sun.get_meta("base_energy", sun.light_energy)}
		if lk.has("sun"):
			sun.light_energy = float(lk.sun)
			sun.set_meta("base_energy", float(lk.sun))
		sun.light_color = lk.get("sun_color", sun.light_color)
		sun.rotation_degrees = lk.get("sun_rot", sun.rotation_degrees)


func _exit_tree() -> void:
	var e: Dictionary = _look_saved.get("env", {})
	if not e.is_empty() and is_instance_valid(e.env):
		var env: Environment = e.env
		env.ambient_light_energy = e.ambient
		env.fog_light_color = e.fog
		env.fog_depth_begin = e.fog_begin
		env.fog_depth_end = e.fog_end
		env.tonemap_exposure = e.exposure
		if e.sm != null:
			for k in e.sky:
				(e.sm as ShaderMaterial).set_shader_parameter(k, e.sky[k])
	var s: Dictionary = _look_saved.get("sun", {})
	if not s.is_empty() and is_instance_valid(s.sun):
		s.sun.light_energy = s.energy
		s.sun.light_color = s.color
		s.sun.rotation_degrees = s.rot
		s.sun.set_meta("base_energy", s.base)
	_look_saved.clear()


func level_key() -> String:
	if not cup.is_empty():
		return cup.id if int(cup.race) == 0 else "%s@%d" % [cup.id, int(cup.race)]
	return track_id


## The pre-game fly-over: one lap of the track's waypoints (scripts/flyover.gd).
func flyover_path() -> Array:
	if T == null or T.wp.is_empty():
		return []
	var pts: Array = []
	for p in T.wp:
		pts.append(T.g3(p))
	pts.append(T.g3(T.wp[0]))
	return pts


@rpc("authority", "call_remote", "reliable")
func _c_track(t: String, cols := 2, bs := 0) -> void:
	if T == null and TRACKS.has(t):
		_set_track(t, cols, bs)


func seg(p: Vector2, a: Vector2, b: Vector2) -> Array:
	return T.seg(p, a, b)


func w3(p: Vector2, y := 0.0) -> Vector3:
	return Vector3(p.x, y, p.y)


# ------------------------------------------------------------------ sound and sparks (server -> everyone)

## A 3D one-shot heard by everyone (the server's own window too).
func snd(ev: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	if not Net.dedicated:
		Audio.at(ev, pos, size, pitch)
	for pid in Net.audience():   # (spectators too)
		if pid != 1:
			rpc_id(pid, "_c_snd", ev, pos, size, pitch)


@rpc("authority", "call_remote", "unreliable")
func _c_snd(ev: String, pos: Vector3, size: float, pitch: float) -> void:
	Audio.at(ev, pos, size, pitch)


## A 2D one-shot for one racer (lap chime, FINAL LAP).
var snd_log := {}   # (labs) event -> times sent by snd_to / the finish
func snd_to(pid: int, ev: String, vol := 1.0) -> void:
	if Net.lab != "":
		snd_log[ev] = int(snd_log.get(ev, 0)) + 1
	if pid == Net.my_id():
		if not Net.dedicated:
			Audio.ui(ev, vol)
	elif multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_snd2", ev, vol)


## A 2D one-shot (countdown beeps).
func snd2(ev: String, vol := 1.0) -> void:
	if not Net.dedicated:
		Audio.ui(ev, vol)
	for pid in Net.audience():   # (spectators too)
		if pid != 1:
			rpc_id(pid, "_c_snd2", ev, vol)


@rpc("authority", "call_remote", "unreliable")
func _c_snd2(ev: String, vol: float) -> void:
	Audio.ui(ev, vol)


## Drift sparks / boost flames: visual only (no sound), coloured by drift level (-1 = boost flame).
## With `right` set, one burst at each rear wheel (pos +- right).
func sparks(pos: Vector3, lvl: int, size := 1.0, right := Vector3.ZERO) -> void:
	if not Net.dedicated:
		_c_sparks(pos, lvl, size, right)
	for pid in Net.audience():   # (spectators too)
		if pid != 1:
			rpc_id(pid, "_c_sparks", pos, lvl, size, right)


@rpc("authority", "call_remote", "unreliable")
func _c_sparks(pos: Vector3, lvl: int, size: float, right: Vector3) -> void:
	if right != Vector3.ZERO:
		_spark_burst(pos + right, lvl, size)
		_spark_burst(pos - right, lvl, size)
	else:
		_spark_burst(pos, lvl, size)


func _spark_burst(pos: Vector3, lvl: int, size: float) -> void:
	var o := {"one_shot": true, "burst": 0.95, "amount": 10, "life": 0.35, "vel": [2.0, 4.5], "spread": 55.0,
		"grav": Vector3(0, -6.0, 0), "scale": [0.12, 0.22], "sphere": 0.15, "blend": "add"}
	if lvl < 0:
		o.merge({"amount": 16, "life": 0.4, "vel": [3.0, 6.0], "spread": 25.0, "dir": Vector3(0, 0.3, 1.0), "grav": Vector3(0, 1.5, 0),
			"scale": [0.35, 0.7], "tex": "flame", "blend": "mix",
			"colors": [[0.0, Color(1, 0.95, 0.6, 1)], [0.4, Color(1, 0.5, 0.1, 1)], [1.0, Color(0.6, 0.1, 0.02, 0)]]}, true)
	else:
		var c: Color = SPARK_COLORS[clampi(lvl, 0, 3)]
		o["colors"] = [[0.0, Color(1, 1, 1, 1)], [0.3, c], [1.0, Color(c.r, c.g, c.b, 0)]]
		if lvl == 0:
			o.merge({"amount": 5, "vel": [0.5, 1.5], "grav": Vector3(0, 0.5, 0), "scale": [0.25, 0.45], "blend": "mix"}, true)
	var p: GPUParticles3D = Fx.emitter(o)
	add_child(p)
	p.global_position = pos
	p.scale = Vector3.ONE * size
	p.emitting = true
	p.finished.connect(p.queue_free)


## Client side, every frame: each kart's engine (pitch follows its speed) and tyre squeal (when it drifts or
## slides), drift smoke and sparks, boost flames, grass dust (all from the kart's snapshot flags), and for your
## own kart the speed lines.
func _process(dt: float) -> void:
	if Net.lab == "kart_net":
		_net_lab().pace()
	elif Net.lab == "kart_net_client" and game != null:
		_net_lab().client_frame(dt)
	if Net.dedicated or game == null:
		return
	_kart_fx(dt)
	if Audio.i == null:
		return
	if _eng_streams.is_empty():
		_eng_streams = Audio.load_event("kart_engine")
		_skid_streams = Audio.load_event("kart_skid")
		for s in _eng_streams + _skid_streams:
			if s is AudioStreamOggVorbis:
				(s as AudioStreamOggVorbis).loop = true
		if _eng_streams.is_empty():
			_eng_streams = [null]
	if _eng_streams[0] == null:
		return
	var mine = _my_kart()
	var revving := false
	if mine != null and str(_me.get("state", "")) == "grid" and get_window().has_focus():
		revving = Input.is_action_pressed("move_up") or Input.is_action_pressed("grab")
	var seen := {}
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("is_vehicle") or str(e.get("kind")) != "kart":
			continue
		var k: int = e.get_instance_id()
		seen[k] = true
		var s = _eng.get(k)
		if s == null:
			s = {"e": _loop_player(e, _eng_streams[0], -10.0), "s": _loop_player(e, _skid_streams[0] if not _skid_streams.is_empty() else null, -60.0),
				"p": e.global_position, "v": 0.0, "slip": 0.0, "rev": 0.0}
			_eng[k] = s
		var pos: Vector3 = Interp.drawn_pos(e)   # per frame: the tick position would stall every other frame on fast screens
		var vel: Vector3 = (pos - (s.p as Vector3)) / maxf(dt, 0.001)
		s.p = pos
		if vel.length() > 45.0:
			vel = Vector3.ZERO   # teleported (respawn)
		var hv := Vector3(vel.x, 0, vel.z)
		var fwd: Vector3 = -e.global_basis.z
		fwd.y = 0.0
		fwd = fwd.normalized()
		var right := Vector3(-fwd.z, 0, fwd.x)
		var a := 1.0 - exp(-8.0 * dt)
		var prev_v: float = s.v
		s.v = lerpf(s.v, hv.length(), a)
		s.slip = lerpf(s.slip, absf(hv.dot(right)) if absf(vel.y) < 3.0 else 0.0, a)
		var fl := int(e.net_flags)
		var f := clampf(s.v / BASE_SPEED, 0.0, 1.8)
		var rev := clampf((s.v - prev_v) / maxf(dt, 0.001) * 0.04, 0.0, 0.25)   # a little extra when accelerating
		s.rev = lerpf(float(s.rev), 1.0 if (revving and e == mine) else 0.0, 1.0 - exp(-6.0 * dt))
		if s.e != null:
			s.e.pitch_scale = 0.72 + f * 1.0 + rev + float(s.rev) * 0.7 + (0.18 if fl & 32 else 0.0)
			s.e.volume_db = -13.0 + 8.0 * clampf(f + float(s.rev) * 0.6, 0.0, 1.0)
		if s.s != null:
			var drifting := ((fl >> 1) & 7) != 0 and not (fl & 64)
			var sq := clampf((s.slip - 2.2) / 3.5, 0.0, 1.0) * clampf(s.v / 6.0, 0.0, 1.0)
			if drifting:
				sq = maxf(sq, 0.75)
			s.s.volume_db = linear_to_db(maxf(sq * 0.9, 0.001))
			s.s.pitch_scale = 0.9 + sq * 0.25 + (0.1 * ((fl >> 1) & 7) if drifting else 0.0)
	for k in _eng.keys():
		if not seen.has(k):
			_eng.erase(k)


func _my_kart():
	if game == null:
		return null
	if game.is_server:
		var r = by_pid.get(Net.my_id())
		return r.kart if r != null and is_instance_valid(r.kart) else null
	return _own if _own != null and is_instance_valid(_own) else null


const SPARK_TIER := [Color(1.0, 0.85, 0.5), Color(0.3, 0.6, 1.0), Color(1.0, 0.5, 0.1), Color(0.85, 0.3, 1.0)]
var _fx := {}          # kart instance id -> its emitters
var _lines: ColorRect = null
var _lines_amt := 0.0


func _kart_fx(dt: float) -> void:
	var seen := {}
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("is_vehicle") or str(e.get("kind")) != "kart":
			continue
		var k: int = e.get_instance_id()
		seen[k] = true
		var x = _fx.get(k)
		if x == null:
			x = _make_fx(e)
			_fx[k] = x
		var fl := int(e.net_flags)
		var dl := (fl >> 1) & 7          # 0 none, 1 drifting, 2-4 tiers
		var air := (fl & 64) != 0
		var drifting := dl > 0 and not air
		for p in x.smoke:
			p.emitting = drifting
		var tier := dl - 1
		for p in x.spark:
			p.emitting = drifting and tier >= 1
		if drifting and tier >= 1 and int(x.tier) != tier:
			x.tier = tier
			var col: Color = SPARK_TIER[tier]
			for p in x.spark:
				(p.process_material as ParticleProcessMaterial).color_ramp = Fx.ramp([[0.0, Color(1, 1, 1, 1)], [0.25, col], [1.0, Color(col.r, col.g, col.b, 0)]])
		x.flame.emitting = (fl & 32) != 0
		var spd: float = _eng[k].v if _eng.has(k) else 5.0
		x.dust.emitting = (fl & 256) != 0 and not air and spd > 3.0
	for k in _fx.keys():
		if not seen.has(k):
			_fx.erase(k)
	_speed_lines(dt)


func _make_fx(e: Node3D) -> Dictionary:
	var x := {"smoke": [], "spark": [], "tier": -1}
	for side: float in [-1.0, 1.0]:
		var sm: GPUParticles3D = Fx.emitter({"amount": 6, "life": 0.45, "vel": [0.4, 1.0], "dir": Vector3(0, 0.6, 1), "spread": 35.0,
			"grav": Vector3(0, 0.6, 0), "scale": [0.15, 0.3], "damp": 1.0, "sphere": 0.06,
			"colors": [[0.0, Color(0.85, 0.85, 0.85, 0.22)], [1.0, Color(0.8, 0.8, 0.8, 0.0)]]})
		sm.position = Vector3(side * 0.55, -0.3, 0.75)
		sm.emitting = false
		e.add_child(sm)
		x.smoke.append(sm)
		var sp: GPUParticles3D = Fx.emitter({"amount": 40, "life": 0.28, "vel": [3.0, 6.0], "dir": Vector3(side * 0.5, 0.6, 1), "spread": 45.0,
			"grav": Vector3(0, -9.0, 0), "scale": [0.1, 0.2], "sphere": 0.06, "blend": "add",
			"colors": [[0.0, Color(1, 1, 1, 1)], [1.0, Color(0.3, 0.6, 1.0, 0)]]})
		sp.position = Vector3(side * 0.55, -0.32, 0.72)
		sp.emitting = false
		e.add_child(sp)
		x.spark.append(sp)
	var fl: GPUParticles3D = Fx.emitter({"amount": 22, "life": 0.25, "vel": [3.0, 5.0], "dir": Vector3(0, 0.15, 1), "spread": 12.0,
		"grav": Vector3.ZERO, "scale": [0.3, 0.55], "tex": "flame", "blend": "add", "local": true,
		"colors": [[0.0, Color(1, 0.95, 0.7, 1)], [0.35, Color(1, 0.55, 0.15, 1)], [1.0, Color(0.7, 0.1, 0.02, 0)]]})
	fl.position = Vector3(0, -0.05, 0.95)
	fl.emitting = false
	e.add_child(fl)
	x["flame"] = fl
	var du: GPUParticles3D = Fx.emitter({"amount": 12, "life": 0.7, "vel": [0.3, 1.0], "dir": Vector3(0, 1, 0.5), "spread": 50.0,
		"grav": Vector3(0, -1.0, 0), "scale": [0.2, 0.4], "box": Vector3(0.6, 0.05, 0.2),
		"colors": [[0.0, Color(0.45, 0.4, 0.25, 0.35)], [1.0, Color(0.45, 0.4, 0.28, 0.0)]]})
	du.position = Vector3(0, -0.35, 0.8)
	du.emitting = false
	e.add_child(du)
	x["dust"] = du
	return x


const LINES_SHADER := """
shader_type canvas_item;
uniform float amount = 0.0;
uniform float t = 0.0;
float hash(float n) { return fract(sin(n * 12.9898) * 43758.5453); }
void fragment() {
	vec2 res = 1.0 / SCREEN_PIXEL_SIZE;
	vec2 p = (UV - vec2(0.5, 0.45)) * vec2(res.x / res.y, 1.0);
	float r = length(p);
	float ang = atan(p.y, p.x) / 6.2831853 + 0.5;
	float seg = floor(ang * 140.0);
	float h = hash(seg);
	float on = step(0.55, h);
	float w = abs(fract(ang * 140.0) - 0.5);
	float thin = 1.0 - smoothstep(0.08, 0.32, w);
	float run = fract(h * 13.0 - t * (1.2 + h * 1.5) + r * 0.8);
	float dash = smoothstep(0.0, 0.25, run) * (1.0 - smoothstep(0.45, 0.8, run));
	float edge = smoothstep(0.28, 0.75, r);
	COLOR = vec4(1.0, 1.0, 1.0, on * thin * dash * edge * amount * 0.38);
}
"""


## Speed lines round the edge of your screen: boosting (strong), drafting or flat out past top speed (faint).
func _speed_lines(dt: float) -> void:
	var mine = _my_kart()
	var want := 0.0
	if mine != null:
		var fl := int(mine.net_flags)
		if fl & 32:
			want = 1.0
		elif fl & 128:
			want = 0.5
	_lines_amt = lerpf(_lines_amt, want, 1.0 - exp(-(8.0 if want > _lines_amt else 3.0) * dt))
	if _lines == null:
		if _lines_amt < 0.01:
			return
		var cl := CanvasLayer.new()
		cl.layer = -1
		add_child(cl)
		_lines = ColorRect.new()
		_lines.set_anchors_preset(Control.PRESET_FULL_RECT)
		_lines.mouse_filter = Control.MOUSE_FILTER_IGNORE
		var sh := Shader.new()
		sh.code = LINES_SHADER
		var mat := ShaderMaterial.new()
		mat.shader = sh
		_lines.material = mat
		cl.add_child(_lines)
	_lines.visible = _lines_amt > 0.01
	var m := _lines.material as ShaderMaterial
	m.set_shader_parameter("amount", _lines_amt)
	m.set_shader_parameter("t", _clock_f)
	_clock_f += dt


var _clock_f := 0.0
var _cam := {"p": Vector3.ZERO, "v": Vector3.ZERO, "fov": 0.0, "head": 0.0, "yr": 0.0}


## The chase camera for your kart (camera_rig.gd asks): swings in behind fast, leads into turns, shows a bit
## of the drift angle, widens with speed and kicks out on a boost. Looking round with the mouse/stick wins
## for a moment, as everywhere.
func chase_cam(rig, v, dt: float) -> bool:
	var xf: Transform3D = Interp.drawn(v)
	var pos := xf.origin
	var vel := (pos - (_cam.p as Vector3)) / maxf(dt, 0.001)
	_cam.p = pos
	if vel.length() > 60.0:
		vel = Vector3.ZERO
	_cam.v = (_cam.v as Vector3).lerp(vel, 1.0 - exp(-10.0 * dt))
	var hv := Vector3(_cam.v.x, 0, _cam.v.z)
	var fwd := -xf.basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var head := atan2(-fwd.x, -fwd.z)
	var yr := angle_difference(float(_cam.head), head) / maxf(dt, 0.001)
	_cam.head = head
	_cam.yr = lerpf(float(_cam.yr), clampf(yr, -4.0, 4.0), 1.0 - exp(-6.0 * dt))
	var want := head
	var spd := hv.length()
	if spd > 3.0 and hv.normalized().dot(fwd) > 0.3:
		want = head + angle_difference(head, atan2(-hv.x, -hv.z)) * 0.4   # between the nose and where you're going
	want += clampf(float(_cam.yr) * 0.14, -0.3, 0.3)                     # look into the turn
	if rig._t - rig._last_look > 0.9:
		rig.yaw = lerp_angle(rig.yaw, want, 1.0 - exp(-7.0 * dt))
	var boost := (int(v.net_flags) & 32) != 0
	var tgt := clampf(spd / BASE_SPEED, 0.0, 1.4) * 5.0 + (12.0 if boost else 0.0)
	_cam.fov = lerpf(float(_cam.fov), tgt, 1.0 - exp(-(7.0 if tgt > float(_cam.fov) else 2.5) * dt))
	rig.extra_fov = _cam.fov
	return true


func _loop_player(parent: Node3D, stream, vol: float):
	if stream == null:
		return null
	var p := AudioStreamPlayer3D.new()
	p.stream = stream
	p.bus = "SFX"
	p.unit_size = 7.0
	p.max_distance = 60.0
	p.volume_db = vol
	parent.add_child(p)
	p.play(randf() * 0.9)
	return p


# ------------------------------------------------------------------ server: setup

func spawn_point(_pid: int, idx: int) -> Vector3:
	return T.grid_pos(idx % T.grid_slots()) + Vector3(0, 1.0, 0)


func server_start() -> void:
	if Net.lab == "kart_procgen":
		_lab_procgen()   # (reports and quits)
	laps = int(setting("laps"))
	if time_left > 0.0 and laps != LAPS and not Net.short_rounds:   # (the race clock grows with the laps)
		time_left *= float(laps) / LAPS
	if track_lab() or Net.lab == "kart_cup":
		laps = 1
	if not cup.is_empty() and int(cup.race) == 3:   # the last race: the cup's play time so far (match_pay)
		for k in cup.play:
			play_time[int(k)] = float(cup.play[k])
	for p in (T.box_spots() if bool(setting("items")) else []):
		var bx = game.spawn("prop", p, {"size": Vector3(0.9, 0.9, 0.9), "nocol": true, "frozen": true, "nograb": true,
			"fragility": 0.0, "color": Color(0.75, 0.58, 0.36), "model": "survival/box", "name": ""})
		boxes.append([bx, p, 0.0])
	T.server_props()


func _new_racer(p, cpu: bool) -> Dictionary:
	var idx := racers.size()
	var g: Vector3 = T.grid_pos(idx)
	var vd := {"kind": "kart", "color": p.color, "no_exit": true, "model": KART_MODEL, "model_len": KART_LEN, "model_yaw": KART_YAW, "tint": KART_TINT}
	if OS.get_cmdline_user_args().has("--kart-compare") and idx % 2 == 1:   # (screenshots: the old toy kart beside the new one)
		vd = {"kind": "kart", "color": p.color, "no_exit": true, "model": KART_MODELS[idx % KART_MODELS.size()]}
	var v = game.spawn("vehicle", Transform3D(Basis(), g), vd)
	v.locked = state != "race"
	KD.fit_body(v)
	for o in racers:
		if is_instance_valid(o.kart):
			v.add_collision_exception_with(o.kart)   # kart-on-kart bumps are ours (_bumps): soft, never a pile-up
	if p.vehicle != null and is_instance_valid(p.vehicle):
		p.vehicle.remove(p, false)
	p.global_transform = Transform3D(Basis(), g + Vector3.UP * 1.0)
	v.enter(p)
	var r := {"pid": p.peer_id, "name": p.pname, "cpu": cpu, "p": p, "kart": v, "laps": 0, "next_cp": 1, "last_cp": 0,
		"s": 0.0, "prog": 0.0, "fin": false, "fin_t": 0.0, "lap_t0": race_t, "best_lap": -1.0, "item": "", "roll_t": 0.0,
		"drift": false, "drift_dir": 0.0, "charge": 0.0, "drift_lvl": 0, "drift_fx": 0.0, "spin_t": 0.0, "jet_t": 0.0,
		"stuck_t": 0.0, "stuck_prog": 0.0, "respawns": 0, "pies_hit": 0, "spun": 0, "drifts": 0, "items": 0,
		"last_raw": Vector2.ZERO, "last_w": Vector2(99, 99), "surface": "road", "sc": -1, "rank": idx,
		"lane": randf_range(-2.8, 2.8), "skill": _cpu_pace(p.peer_id), "route_i": 0, "route": [], "narrow": [],
		"sc_take": [], "bot_t": randf_range(1.0, 3.0), "prev_b": 0, "max_v": 0.0, "shield_t": 0.0, "ring": null,
		"slick_t": 0.0, "fined_t": 0.0, "bdrift": 0.0, "shortcuts": 0, "lap_times": [],
		"c": KD.new_state(BASE_SPEED), "inp": {}, "kin_q": [], "kin_seq": 0, "kin_last": [Vector2.ZERO, 0], "kin_t": -9.0,
		"gas_t": -1.0, "draft": 0.0, "pad_cd": 0.0, "bot_gas": randf_range(0.3, 1.0) if cpu and randf() < 0.5 and not Net.lab in ["kart_jump", "kart_items", "kart_drift"] else 0.0}
	_reroll(r)
	racers.append(r)
	by_pid[p.peer_id] = r
	return r


func on_player_spawned(p) -> void:
	if p.peer_id != 1 and Net.players.has(p.peer_id):
		rpc_id(p.peer_id, "_c_track", track_id, T.grid_cols, box_seed)   # late joiners
	_new_racer(p, false)


## A spectator joined mid-race (scripts/spectator.gd): it needs the track too.
func on_spectator_joined(pid: int) -> void:
	rpc_id(pid, "_c_track", track_id, T.grid_cols, box_seed)


func _add_cpus(total: int) -> void:
	var humans := racers.size()
	for k in maxi(0, total - humans):
		var pid := 900 + _cpu_n
		var nm: String = CPU_NAMES[_cpu_n % CPU_NAMES.size()]
		_cpu_n += 1
		var p = game.spawn("player", T.grid_pos(racers.size()) + Vector3.UP * 1.5, {"peer": pid, "name": nm,
			"color": Color.from_hsv(randf(), 0.6, 0.9)})
		_new_racer(p, true)


# ------------------------------------------------------------------ server: loop

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	if state == "intro":
		state = "grid"
		_grid_t = 3.5
		_add_cpus(_cpu_fill())
		_cup_grid()
	_drop_gone()
	_lab_tick(dt)
	T.tick(dt)
	_box_tick(dt)
	if state == "grid":
		var before := ceili(_grid_t)
		_grid_t -= dt
		if ceili(_grid_t) != before and _grid_t > 0.0 and before <= 3:
			game.announce("%d" % ceili(_grid_t), true)
			snd2("kart_beep", 0.8)
		for r in racers:
			_hold_controls(r)
			_grid_gas(r)
		if _grid_t <= 0.0:
			state = "race"
			race_t = 0.0
			for r in racers:
				r.kart.locked = false
				r.lap_t0 = 0.0
			_start_boosts()
			game.announce("GO!", true)
			snd2("kart_go", 0.9)
	elif state == "race":
		race_t += dt
		_bumps()
		for r in racers:
			_racer_tick(r, dt)
		_shot_tick(dt)
		_rank()
		_items_tick(dt)
		# Once someone finishes, the rest get 30 seconds.
		if _first_fin_t >= 0.0 and race_t - _first_fin_t > (60.0 if Net.lab.begins_with("kart") and Net.lab != "kart_solo" else FINISH_WINDOW):
			state = "done"
		var humans_left := false
		for r in racers:
			if (not r.cpu or Net.lab in ["kart", "kart_cup"] or track_lab()) and not r.fin:
				humans_left = true   # (the track labs wait for the CPUs too)
		if not humans_left and _first_fin_t >= 0.0:
			state = "done"
		# The match clock ran out mid-race: the race ends here, the furthest-along human wins (results_text).
		if time_left == 0.0 and state == "race":
			timed_out = true
			state = "done"
			game.announce("TIME", true)
	if _clock > 3.0 and _clock - dt <= 3.0 and not cup.is_empty() and OS.get_cmdline_user_args().has("--standings-shot"):
		_standings_shot()   # (screenshots: a made-up race 2 result on the board)
	if state == "done" and not cup.is_empty() and not practicing:
		_cup_race_over()
	elif state == "standings":
		_stand_t -= dt
		if _stand_t <= 0.0:
			_next_race()
	_me_t -= dt
	if _me_t <= 0.0:
		_me_t = 0.2
		_send_me()


func is_over() -> bool:
	if state == "standings" or state == "next":
		return false
	return state == "done" or time_left == 0.0


# ------------------------------------------------------------------ cups (server)

## A cup race just ended: points by finishing place, the standings for everyone; the last race ends the match
## (results_text has the podium, match_pay the pay for the whole cup's play time).
func _cup_race_over() -> void:
	if cup.has("scored_%d" % int(cup.race)):
		return
	cup["scored_%d" % int(cup.race)] = true
	_rank()
	if int(cup.race) < 3 and not practicing:
		Records.record_stats(game, self)   # (the last race's go in with the match: game.gd finish_match)
	var order := racers.duplicate()
	order.sort_custom(func(x, y): return x.rank < y.rank)
	var gained := {}
	for r in order:
		var k := str(r.pid)
		var pts: int = CUP_POINTS[r.rank] if r.rank < CUP_POINTS.size() else 0
		gained[k] = pts
		cup.pts[k] = int(cup.pts.get(k, 0)) + pts
		cup.names[k] = r.name
		cup.cpu[k] = r.cpu
		if not cup.places.has(k):
			cup.places[k] = []
		while (cup.places[k] as Array).size() < int(cup.race):
			cup.places[k].append(0)   # (joined late: no place in the races before)
		cup.places[k].append(r.rank + 1)
	for pid in play_time:
		cup.play[str(pid)] = float(cup.play.get(str(pid), 0.0)) + float(play_time[pid])
	lab_m["cup_races"] = int(cup.race) + 1
	Net.log_line("Cup %s race %d/4 (%s): %s" % [cup.id, int(cup.race) + 1, track_id, str(gained)])
	if int(cup.race) >= 3:
		return   # (state stays "done": the match ends here)
	state = "standings"
	_stand_t = STANDINGS_T if Net.lab == "" else 3.0
	var d := standings(gained)
	_c_standings(d)
	for pid in Net.audience():
		if pid != 1:
			rpc_id(pid, "_c_standings", d)


## --standings-shot (with --cup=<id>, --screenshot): the board after a made-up race 2.
func _standings_shot() -> void:
	cup.race = 1
	var gained := {}
	for i in racers.size():
		var k := str(racers[i].pid)
		gained[k] = CUP_POINTS[(i + 2) % racers.size()]
		cup.pts[k] = int(gained[k]) + CUP_POINTS[i]
		cup.names[k] = racers[i].name
		cup.cpu[k] = racers[i].cpu
		cup.places[k] = [i + 1, (i + 2) % racers.size() + 1]
	_c_standings(standings(gained))


## The standings board's data: the cup, the race just run, the next track, and a row per racer by points.
func standings(gained: Dictionary) -> Dictionary:
	var rows: Array = []
	for k in cup.pts:
		rows.append({"pid": int(k), "name": str(cup.names.get(k, "?")), "cpu": bool(cup.cpu.get(k, false)),
			"pts": int(cup.pts[k]), "got": int(gained.get(k, 0)), "places": cup.places.get(k, [])})
	rows.sort_custom(func(a, b): return a.pts > b.pts if a.pts != b.pts else _last_place(a) < _last_place(b))
	var c := cup_of(cup.id)
	var nxt: String = c.tracks[int(cup.race) + 1] if int(cup.race) < 3 else ""
	return {"cup": c.name, "race": int(cup.race) + 1, "track": T.title if T != null else "", "next": nxt,
		"next_title": _title_of(nxt), "rows": rows, "final": int(cup.race) >= 3}


static func _last_place(row: Dictionary) -> int:
	var pl: Array = row.places
	return int(pl.back()) if not pl.is_empty() else 99


static func _title_of(t: String) -> String:
	if not TRACKS.has(t):
		return ""
	var tr = TRACKS[t].new()
	tr.define()
	return str(tr.title)


## The standings have been up long enough: load the cup's next race (the same reload a practice round uses;
## prematch.gd's `switching` starts it straight away, no second pre-match screen).
func _next_race() -> void:
	state = "next"
	game.replay_level = "%s@%d" % [cup.id, int(cup.race) + 1]
	if game.prematch.wanted(game.mode_id):
		game.prematch.switching = true
		game.prematch.carry = 0
	Net.log_line("Cup %s: next race %s" % [cup.id, game.replay_level])
	game.request_mode(game.mode_id)


## Every screen: the standings board (scripts/modes/kart/standings_ui.gd) until the next race loads.
@rpc("authority", "call_remote", "reliable")
func _c_standings(d: Dictionary) -> void:
	last_standings = d
	if Net.dedicated or DisplayServer.get_name() == "headless":
		return
	var b = preload("res://scripts/modes/kart/standings_ui.gd").new()
	add_child(b)
	b.show_board(d, Net.my_id() if multiplayer.has_multiplayer_peer() else 1)


var last_standings := {}   # (labs, the pre-match screen to come)


## Races 2-4: the grid in reverse order of the standings (the leader starts at the back).
func _cup_grid() -> void:
	if cup.is_empty() or int(cup.race) == 0:
		return
	var order := racers.duplicate()
	order.sort_custom(func(a, b): return int(cup.pts.get(str(a.pid), 0)) < int(cup.pts.get(str(b.pid), 0)))
	for i in order.size():
		var g: Vector3 = T.grid_pos(i)
		_place(order[i], Vector2(g.x, g.z))
		order[i].kart.global_transform = Transform3D(Basis(), T.g3(Vector2(g.x, g.z), 0.9))
		order[i].rank = i


func _drop_gone() -> void:
	for r in racers.duplicate():
		if not is_instance_valid(r.p):
			racers.erase(r)
			by_pid.erase(r.pid)
			if is_instance_valid(r.kart):
				game.despawn(r.kart.eid)
			if r.ring != null and is_instance_valid(r.ring):
				game.despawn(r.ring.eid)


## Every tick, before the kart's own physics runs: no built-in jump-boost or ram in this mode (we own them).
func _hold_controls(r: Dictionary) -> void:
	var v = r.kart
	if not is_instance_valid(v):
		return
	v.boost_cd = 99.0
	v.action_cd = 99.0


func _racer_tick(r: Dictionary, dt: float) -> void:
	var v = r.kart
	var p = r.p
	if not is_instance_valid(v):
		return
	_hold_controls(r)
	# Back in the seat if something knocked them out
	if p.vehicle != v:
		if p.vehicle != null and is_instance_valid(p.vehicle):
			p.vehicle.remove(p, false)
		v.eject_all(false)
		v.enter(p)
	var pos := Vector2(v.global_position.x, v.global_position.z)
	r.max_v = maxf(r.max_v, v.linear_velocity.length())
	# Surface: road, shortcut or grass
	var rd: float = T.road_dist(pos)[0]
	var sd: Array = T.shortcut_dist(pos)
	if rd < T.W * 0.5 + 0.6 or r.has("lab_road"):
		r.surface = "road"
	elif sd[1] >= 0 and sd[0] < T.shortcuts[sd[1]].w * 0.5 + 0.4:
		if r.surface != "shortcut" or r.sc != sd[1]:
			var sc: Dictionary = T.shortcuts[sd[1]]
			if pos.distance_to(sc.pts[0]) < 10.0 or pos.distance_to(sc.pts[1]) < 8.0:
				r.shortcuts += 1
				lab_m["sc_" + str(sc.name)] = lab_m.get("sc_" + str(sc.name), 0) + 1
		r.surface = "shortcut"
		r.sc = sd[1]
	elif not T.no_grass(pos):
		r.surface = "grass"
	# Fell in the water / off the world
	if v.global_position.y < T.fall_y:
		_respawn(r, true)
		return
	_progress(r, pos)
	r.shield_t = maxf(0.0, r.shield_t - dt)
	if r.ring != null and is_instance_valid(r.ring):
		if r.shield_t <= 0.0:
			game.despawn(r.ring.eid)
			r.ring = null
		else:
			r.ring.global_transform = Transform3D(Basis(Vector3.UP, _clock * 2.0), v.global_position + Vector3.UP * 0.05)
	var c: Dictionary = r.c
	if r.fin:
		c.spin_t = 0.0
		c.top = BASE_SPEED * 0.8
		c.base_top = c.top
		c.grip_k = 1.0
		c.steer_k = 1.0
		if _ai(r):
			_bot_drive(r, dt)
		else:
			_human_drive(r, dt, false)
		return
	# Speed: rubber band (back of the pack is a bit quicker), surface, HOA fines, spin-outs, the jetpack
	var n := racers.size()
	var f := float(r.rank) / float(maxi(1, n - 1)) if n > 1 else 0.5
	var spd := BASE_SPEED * (1.0 + 0.06 * f)
	if _ai(r):   # (a bot in a person's seat races at a CPU's pace too: on a person's speed it won every cup)
		spd = BASE_SPEED * r.skill * _cpu_band(r)
	r.fined_t = maxf(0.0, r.fined_t - dt)
	if r.fined_t > 0.0:
		spd *= 0.7
	c.base_top = spd   # (boosts go over this, grass doesn't slow a boost)
	c.accel_k = 1.0
	if r.jet_t <= 0.0:
		if r.surface == "grass":
			spd *= T.offroad
			c.accel_k = 0.55   # sink into the lawn rather than hit a wall of glue
		elif r.surface == "shortcut":
			spd *= float(T.shortcuts[r.sc].speed)
	c.top = spd
	c.grip_k = 1.0 if r.slick_t <= 0.0 else 0.08
	c.steer_k = 1.0 if r.slick_t <= 0.0 else 0.35
	r.jet_t = maxf(0.0, r.jet_t - dt)
	if r.jet_t > 0.0:
		c.boost_t = maxf(float(c.boost_t), 0.15)
		c.boost_pow = COUPON_POW
		_jet_bowl(r)
		r.drift_fx -= dt
		if r.drift_fx <= 0.0:
			r.drift_fx = 0.1
			sparks(v.global_position + v.global_basis.z * 1.1 + Vector3.UP * 0.3, -1, 1.2)
	r.slick_t = maxf(0.0, r.slick_t - dt)
	if r.spin_t > 0.0:
		r.spin_t -= dt
		c.drift = false
		c.charge = 0.0
	c.spin_t = maxf(r.spin_t, 0.0)   # (the mode's spin-out clock is the one that counts)
	T.on_kart(r, pos)
	_pads(r, pos, dt)
	_draft(r, dt)
	if _ai(r):
		_bot_drive(r, dt)
	else:
		_human_drive(r, dt)
	# Stuck (wedged on a hedge, upside down in a flowerbed...): back to the road
	if r.prog > r.stuck_prog + 2.0:
		r.stuck_prog = r.prog
		r.stuck_t = 0.0
	else:
		r.stuck_t += dt
	if r.stuck_t > (5.0 if r.cpu else 7.0):
		lab_m["unstuck"] = lab_m.get("unstuck", 0) + 1
		if Net.lab != "":
			print("STUCK %s %s %s y=%.1f" % [r.name, r.surface, pos.snapped(Vector2.ONE), v.global_position.y])
		_respawn(r, false)


func kart_grounded(v) -> bool:
	var r = _racer_of(v)
	return r != null and bool(r.c.gnd)


## CPU rubber band: ahead of every human = ease off; behind every human = push.
func _cpu_band(r: Dictionary) -> float:
	var best_h := -1e9
	var worst_h := 1e9
	for o in racers:
		if not _ai(o):   # (people only: a bot in a seat is rubber-banded like a CPU)
			best_h = maxf(best_h, o.prog)
			worst_h = minf(worst_h, o.prog)
	if best_h < -1e8:
		return 1.0
	if r.prog > best_h + 25.0:
		return 0.9
	if r.prog < worst_h - 25.0:
		return 1.08
	return 1.0


func _progress(r: Dictionary, pos: Vector2) -> void:
	var wp: Array = T.wp
	var cum: Array = T.cum
	var n := wp.size()
	var a: int = T.cps[r.last_cp]
	var b: int = T.cps[r.next_cp]
	# Arc length inside the window between the last and next checkpoint
	var bd := 1e9
	var bs: float = cum[a]
	var i := a
	var guard := 0
	while i != b and guard < n:
		var res := seg(pos, wp[i], wp[(i + 1) % n])
		if res[0] < bd:
			bd = res[0]
			bs = cum[i] + (cum[i + 1] - cum[i]) * res[1]
		i = (i + 1) % n
		guard += 1
	r.s = bs
	r.prog = r.laps * T.lap_len + bs
	# Passed the next checkpoint gate? (within range, and past its line)
	var c: Vector2 = wp[b]
	var gate_r: float = T.W * 0.5 + 6.0
	if pos.distance_to(c) < gate_r and (pos - c).dot(T.dir_at(b)) > 0.0:
		r.last_cp = r.next_cp
		r.next_cp = (r.next_cp + 1) % T.cps.size()
		if r.last_cp == 0:
			_lap_done(r)


func _lap_done(r: Dictionary) -> void:
	r.laps += 1
	var lt: float = race_t - r.lap_t0
	r.lap_t0 = race_t
	r.lap_times.append(snappedf(lt, 0.1))
	if r.best_lap < 0.0 or lt < r.best_lap:
		r.best_lap = lt
	if r.fin:
		return
	if not r.cpu and r.laps < laps:   # a chime for the lap; the fanfare when the last one starts
		snd_to(int(r.pid), "kart_final" if r.laps == laps - 1 else "kart_lap", 0.9)
	if r.laps >= laps:
		if Net.lab != "":
			snd_log["kart_finish"] = int(snd_log.get("kart_finish", 0)) + 1
		snd("kart_finish", r.kart.global_position if is_instance_valid(r.kart) else Vector3.ZERO, 1.5)
		r.fin = true
		r.fin_t = race_t
		r.item = ""
		_fin_order.append(r)
		_clear_effects(r)
		var tl: bool = Net.lab in ["kart", "kart_grid16", "kart_cup"] or track_lab()
		if r.cpu:
			# A CPU first across the line doesn't start the clock or "win" (review 3.8 S3)
			if not _any_fin:
				game.announce("%s CROSSES FIRST" % r.name, true)
			if tl and _first_fin_t < 0.0:
				_first_fin_t = race_t
		elif _fin_order.filter(func(x): return not x.cpu).size() == 1:   # the first human home
			if _first_fin_t < 0.0:
				_first_fin_t = race_t
			var solo: bool = _humans().size() == 1
			if r.rank == 0 or not solo:
				game.announce("%s WINS!" % r.name, true)
			else:
				game.announce("%s: %s" % [r.name, _ord(_fin_order.size())], true)
		_any_fin = true


func _humans() -> Array:
	return racers.filter(func(x): return not x.cpu)


## Finished: out of the race's way (review 3.8 S6): no spin, no shield, no slip, no fine.
func _clear_effects(r: Dictionary) -> void:
	r.spin_t = 0.0
	r.slick_t = 0.0
	r.fined_t = 0.0
	r.jet_t = 0.0


func _rank() -> void:
	var order := racers.duplicate()
	order.sort_custom(func(x, y):
		if x.fin != y.fin:
			return x.fin
		if x.fin:
			return x.fin_t < y.fin_t
		return x.prog > y.prog)
	for i in order.size():
		order[i].rank = i


func _respawn(r: Dictionary, fell: bool) -> void:
	var v = r.kart
	var pos := Vector2(v.global_position.x, v.global_position.z)
	var at: Vector2
	var face: Vector2
	var wp: Array = T.wp
	var sc_i: int = r.sc if r.surface == "shortcut" else -1
	if sc_i >= 0 and int(T.shortcuts[sc_i].respawn) >= 0:
		var pts: Array = T.shortcuts[sc_i].pts
		var k: int = T.shortcuts[sc_i].respawn
		at = pts[k]
		face = ((pts[k + 1] as Vector2) - at).normalized()
	else:
		# the last waypoint behind us on the main road
		var i: int = T.cps[r.last_cp]
		var n := wp.size()
		var guard := 0
		while guard < n:
			var j := (i + 1) % n
			if j == T.cps[r.next_cp] or T.cum[j] > r.s or (j == 0):
				break
			i = j
			guard += 1
		at = wp[i]
		face = ((wp[(i + 1) % n] as Vector2) - at).normalized()
		if T.is_water(at):
			at -= face * 8.0
	var lat: Vector2 = Vector2(-face.y, face.x) * ((r.rank % 3) - 1) * minf(2.5, T.W * 0.25)
	var dest: Vector3 = T.g3(at + lat, 0.9)
	reset_prop(v, dest)
	v.global_transform = Transform3D(Basis(Vector3.UP, T.yaw_of(face)), dest)
	r.spin_t = 0.0
	r.surface = "road"
	v.locked = false
	r.drift = false
	r.charge = 0.0
	r.c.merge({"drift": false, "charge": 0.0, "lvl": 0, "boost_t": 0.0, "spin_t": 0.0, "steer": 0.0, "wob": 0.0}, true)
	r.stuck_t = 0.0
	r.stuck_prog = r.prog
	r.respawns += 1
	r.route_i = -1   # bots: find our place on the route again
	if not r.route.is_empty():
		var rt: Array = r.route
		var k := _nearest_seg(rt, at + lat)
		if seg(at + lat, rt[k], rt[(k + 1) % rt.size()])[0] > T.W * 0.75:
			_reroll(r, true)   # put back on the main road: forget the shortcut for the rest of this lap
	lab_m["respawns"] = lab_m.get("respawns", 0) + 1
	if fell:
		lab_m["fell"] = lab_m.get("fell", 0) + 1
		game.fx("splash", Vector3(pos.x, T.fall_y + 0.5, pos.y), 1.5)
	if r.p.vehicle != v:
		v.enter(r.p)


# ------------------------------------------------------------------ driving

const DRIFT_BTN := 1 | 16   # Space/A or Shift/LB
const ITEM_BTN := 4 | 8     # RMB/RB or E/X
const COUPON_POW := 1.45   # the coupon (the "mushroom"), the jetpack
const PAD_BOOST := 1.0      # seconds of boost from a boost pad...
const PAD_POW := 1.38       # ...at this times top speed
const DRAFT_T := 1.6        # seconds tucked in behind someone for a slipstream boost
const ROCKET := [0.15, 1.15]  # a rocket start: gas pressed with this much countdown left (as the 1 shows) and held
const FLOOD := 2.2          # pressed earlier than this: the engine floods (a slow start)


## A human's controls this tick -> r.inp for the kart (kart_drive.gd). Clients that predict their own kart
## send every tick's input numbered (_s_kin); we play them back one per tick so the server drives exactly
## what the client drove. Anyone else (the host, old clients) goes through game.inputs.
func _human_drive(r: Dictionary, _dt: float, items := true) -> void:
	if r.has("lab_auto"):
		return
	var raw := Vector2.ZERO
	var b := 0
	if _clock - float(r.kin_t) < 0.5:
		var q: Array = r.kin_q
		if not q.is_empty():
			var e: Array = q.pop_front()
			while q.size() > 3:   # fell behind (a burst after a stall): skip ahead, keeping any button presses
				var nx: Array = q.pop_front()
				nx[2] = int(nx[2]) | int(e[2])
				e = nx
			r.kin_last = [e[1], e[2]]
			r.kin_seq = e[0]
		raw = r.kin_last[0]
		b = r.kin_last[1]
	else:
		var inp: Dictionary = game.inputs.get(r.pid, {})
		b = inp.get("b", 0)
		raw = inp.get("r", Vector2.ZERO)
	var pressed: int = b & ~int(r.prev_b)
	r.prev_b = b
	if items and (pressed & ITEM_BTN):
		_use_item(r)
	r.inp = _ctl_from(raw, b, pressed)
	if r.has("lab_hold_h"):
		r.inp = {}


## Stick + buttons -> kart controls. W/S or stick: gas / brake + reverse; RT (or LMB) gas, LT brake.
static func _ctl_from(raw: Vector2, b: int, pressed: int) -> Dictionary:
	# The move vector comes in clamped to a circle: W+D reads as (0.71, -0.71), which would steer at 71 % with
	# 71 % gas. Stretch the circle back out to the square, so gas + full lock is both, on keys and on a pad.
	var mx := maxf(absf(raw.x), absf(raw.y))
	if mx > 0.01:
		raw = (raw * (raw.length() / mx)).clamp(-Vector2.ONE, Vector2.ONE)
	var sx := signf(raw.x) * pow(absf(raw.x), 1.2)   # a touch of stick curve: fine corrections are easier on a pad
	var thr := -raw.y
	if b & 2:
		thr = maxf(thr, 1.0)
	if b & 32:
		thr = minf(thr, -1.0)
	return {"steer": sx, "thr": thr, "drift": (b & DRIFT_BTN) != 0, "drift_p": (pressed & DRIFT_BTN) != 0}


func _racer_of(v):
	for r in racers:
		if r.kart == v:
			return r
	return null


## vehicle.gd hands us every kart's physics tick: the server drives all of them, a client only its own
## (predicted; everyone else's kart stays a puppet that follows the snapshots).
func vehicle_step(v, dt: float) -> bool:
	if not game.is_server:
		if v == _own:
			_predict_step(v, dt)
			return true
		return false
	var rr = _racer_of(v)
	if rr == null:
		return false
	var r: Dictionary = rr
	var c: Dictionary = r.c
	c.locked = v.locked or state != "race"
	if not r.cpu and r.pid != 1 and Net.players.has(r.pid) and _clock - float(r.kin_t) < 0.5:
		_send_ack(r, v)   # (where the input we played last tick left the kart)
	KD.step(v, c, r.inp, dt, [v.get_rid()])
	r["kin_done"] = r.kin_seq
	r.inp["drift_p"] = false   # (a press counts once)
	r.drift = c.drift
	r.charge = c.charge
	r.drift_lvl = c.lvl
	_kart_events(r, v, c)
	if v.driver != null and is_instance_valid(v.driver):
		v.driver.global_transform = v.global_transform * Transform3D(Basis(), v.seat)
	v.net_flags = _flags(c, v.driver != null, float(r.draft) > 0.35)
	return true


## Kart flags in the snapshots (every client draws sparks, smoke and flames from them; vehicle.gd: bit 0 =
## has a driver): bits 1-3 drift (1 + tier), 16 drifting right, 32 boosting, 64 airborne, 128 drafting, 256 grass.
static func _flags(c: Dictionary, driven: bool, drafting: bool) -> int:
	var f := 1 if driven else 0
	if c.drift:
		f |= (1 + int(c.lvl)) << 1
		if float(c.dir) > 0.0:
			f |= 16
	if float(c.boost_t) > 0.0:
		f |= 32
	if not c.gnd:
		f |= 64
	if drafting:
		f |= 128
	if float(c.top) < float(c.base_top) * 0.9:
		f |= 256
	return f


## What the handling reported this tick: sounds (the driving client already played its own), counters.
func _kart_events(r: Dictionary, v, c: Dictionary) -> void:
	var own: int = r.pid if (not r.cpu and _clock - float(r.kin_t) < 0.5) else 0
	for e in c.events:
		match str(e[0]):
			"tier":
				snd_x("kart_charge", v.global_position, 0.6, 0.9 + int(e[1]) * 0.2, own)
			"boost":
				r.drifts += 1
				lab_m["drift_boosts"] = lab_m.get("drift_boosts", 0) + 1
				lab_m["drift_level"] = maxi(int(lab_m.get("drift_level", 0)), int(e[1]))
				lab_m["boost_lvl%d" % int(e[1])] = lab_m.get("boost_lvl%d" % int(e[1]), 0) + 1
				snd_x("kart_boost", v.global_position, 0.8 + int(e[1]) * 0.2, 1.0, own)
			"drift":
				lab_m["drift_starts"] = lab_m.get("drift_starts", 0) + 1
			"drift_end":
				lab_m["drift_fizzles"] = lab_m.get("drift_fizzles", 0) + 1
			"hop":
				lab_m["hops"] = lab_m.get("hops", 0) + 1
			"wall":
				lab_m["wall_hits"] = lab_m.get("wall_hits", 0) + 1
				snd_x("impact_light", v.global_position, 0.5 + float(e[1]) * 0.6, 1.1, own)
			"land":
				if float(e[1]) > 0.35:
					snd_x("impact_light", v.global_position, 0.4 + float(e[1]) * 0.4, 0.8, own)
	(c.events as Array).clear()


## A 3D one-shot for everyone but `skip` (the driver whose own client already played it, predicted).
func snd_x(ev: String, pos: Vector3, size := 1.0, pitch := 1.0, skip := 0) -> void:
	if not Net.dedicated:
		Audio.at(ev, pos, size, pitch)
	for pid in Net.audience():
		if pid != 1 and pid != skip:
			rpc_id(pid, "_c_snd", ev, pos, size, pitch)


## A boost from anything (drift, pad, slipstream, coupon, rocket start): longest wins, strongest wins.
func _give_boost(r: Dictionary, t: float, pw: float) -> void:
	var c: Dictionary = r.c
	c.boost_pow = maxf(pw, float(c.boost_pow)) if float(c.boost_t) > 0.0 else pw
	c.boost_t = maxf(float(c.boost_t), t)


func _boost(r: Dictionary, t: float, size := 1.0, pw := KD.BOOST_POW) -> void:
	var v = r.kart
	_give_boost(r, t, pw)
	snd("kart_boost", v.global_position, size, 1.0)


## Boost pads on the road (track.gd pads): drive over one for a shove.
func _pads(r: Dictionary, pos: Vector2, dt: float) -> void:
	r.pad_cd = maxf(0.0, float(r.pad_cd) - dt)
	if float(r.pad_cd) > 0.0 or not T.on_pad(pos, r.kart.global_position.y):
		return
	r.pad_cd = 0.6
	_give_boost(r, PAD_BOOST, PAD_POW)
	lab_m["pads"] = lab_m.get("pads", 0) + 1
	var own: int = r.pid if (not r.cpu and _clock - float(r.kin_t) < 0.5) else 0
	snd_x("kart_boost", r.kart.global_position, 1.1, 1.15, own)


## Slipstream: tucked in close behind another kart at speed charges a draft; hold it DRAFT_T for a boost.
func _draft(r: Dictionary, dt: float) -> void:
	var v = r.kart
	var c: Dictionary = r.c
	var fw: Vector3 = -v.global_basis.z
	fw.y = 0.0
	fw = fw.normalized()
	var rt := Vector3(-fw.z, 0, fw.x)
	var behind := false
	if v.linear_velocity.dot(fw) > float(c.base_top) * 0.7 and c.gnd:
		for o in racers:
			if o == r or not is_instance_valid(o.kart):
				continue
			var d: Vector3 = o.kart.global_position - v.global_position
			d.y = 0.0
			var along := d.dot(fw)
			if along > 3.0 and along < 12.0 and absf(d.dot(rt)) < 1.3 + along * 0.05 and (-o.kart.global_basis.z).dot(fw) > 0.8:
				behind = true
				break
	r.draft = float(r.draft) + dt if behind else maxf(0.0, float(r.draft) - dt * 2.0)
	if float(r.draft) >= DRAFT_T:
		r.draft = 0.0
		_give_boost(r, 0.9, 1.25)
		lab_m["drafts"] = lab_m.get("drafts", 0) + 1
		snd("kart_boost", v.global_position, 0.7, 1.3)


## Soft kart-to-kart bumps (karts don't collide in the physics engine: no pile-ups, no flips): overlapping
## karts are pushed apart and share the closing speed, so a side bump nudges you over instead of stopping you.
## A boosting kart (or the jetpack) is the heavier one.
var _bump_cd := {}
func _bumps() -> void:
	var n := racers.size()
	for i in n:
		var a: Dictionary = racers[i]
		if not is_instance_valid(a.kart):
			continue
		for j in range(i + 1, n):
			var b: Dictionary = racers[j]
			if not is_instance_valid(b.kart):
				continue
			var d: Vector3 = b.kart.global_position - a.kart.global_position
			if absf(d.y) > 1.2:
				continue
			d.y = 0.0
			var dist := d.length()
			if dist > 1.75 or dist < 0.01:
				continue
			var nrm := d / dist
			var va: Vector3 = a.kart.linear_velocity
			var vb: Vector3 = b.kart.linear_velocity
			var closing := (va - vb).dot(nrm)
			var imp := maxf(closing, 0.0) * 0.68 + (1.75 - dist) * 5.0
			if closing > 0.8:
				imp = maxf(imp, 2.0)
			var ha := 0.35 if (float(a.c.boost_t) > 0.0 or a.jet_t > 0.0) else 1.0
			var hb := 0.35 if (float(b.c.boost_t) > 0.0 or b.jet_t > 0.0) else 1.0
			var wa := hb / (ha + hb) * 2.0 * 0.5
			var wb := ha / (ha + hb) * 2.0 * 0.5
			a.kart.linear_velocity = va - nrm * imp * wa
			b.kart.linear_velocity = vb + nrm * imp * wb
			var key := "%d-%d" % [a.pid, b.pid]
			if closing > 2.0 and _clock - float(_bump_cd.get(key, -9.0)) > 0.4:
				_bump_cd[key] = _clock
				lab_m["bumps"] = lab_m.get("bumps", 0) + 1
				snd("impact_light", a.kart.global_position + d * 0.5, 0.6 + minf(closing / 10.0, 0.6), 0.9)


## On the grid: when did you floor it? (a rocket start / a flooded engine at GO)
func _grid_gas(r: Dictionary) -> void:
	var thr := 0.0
	if r.cpu:
		thr = 1.0 if _grid_t < float(r.get("bot_gas", -1.0)) else 0.0
	elif _clock - float(r.kin_t) < 0.5:
		var q: Array = r.kin_q
		if not q.is_empty():
			var e: Array = q.back()
			r.kin_last = [e[1], e[2]]
			r.kin_seq = e[0]
			q.clear()
		thr = _ctl_from(r.kin_last[0], r.kin_last[1], 0).thr
	else:
		var inp: Dictionary = game.inputs.get(r.pid, {})
		thr = _ctl_from(inp.get("r", Vector2.ZERO), int(inp.get("b", 0)), 0).thr
	if Net.lab == "kart_feel" and r.has("lab_gas"):
		thr = 1.0 if _grid_t <= float(r.lab_gas) else 0.0
	if thr > 0.5:
		if float(r.gas_t) < 0.0:
			r.gas_t = _grid_t
	else:
		r.gas_t = -1.0


func _start_boosts() -> void:
	for r in racers:
		var t0: float = r.gas_t
		if t0 > ROCKET[0] and t0 <= ROCKET[1]:
			_boost(r, 1.1, 1.0, 1.35)
			r["rocket"] = true
			lab_m["rockets"] = lab_m.get("rockets", 0) + 1
		elif t0 > FLOOD:
			r.c.bog_t = 0.8
			game.fx("poof", r.kart.global_position + r.kart.global_basis.z * 1.0, 0.6)
			lab_m["floods"] = lab_m.get("floods", 0) + 1
		r.gas_t = -1.0


# ------------------------------------------------------------------ own-kart prediction (clients)
# The server owns every kart, but waiting a round trip to see your own kart turn feels like driving through
# syrup. So a driver's client drives its OWN kart locally with the same handling code (kart_drive.gd) and
# its own input the moment it's pressed, numbers every tick's input and sends it (_s_kin). The server
# plays those inputs back one per tick and answers with where the kart really is after each one (_c_ack).
# The client compares that with where it had the kart after the same input (its history) and eases out
# the difference (a bump, a pie, a boost pad it missed); a big jump (respawn) is a snap.

var _own = null       # my kart (no longer a puppet: a local physics body, world colliders only)
var _pc := {}         # its handling state
var _seq := 0
var _hist := {}       # seq -> [position, rotation, velocity] after that input
var _ack: PackedFloat32Array = PackedFloat32Array()
var _ack_new := false
var _pprev_b := 0
var _pstat := {"n": 0, "sum": 0.0, "max": 0.0, "snaps": 0}
var _cam_v := Vector3.ZERO
const ACK_LEN := 21
var _drafting := false


func _predict_on(v) -> void:
	_own = v
	v.puppet = false
	v.freeze = false
	v.collision_layer = 0
	v.collision_mask = 1
	KD.fit_body(v)
	v.linear_velocity = Vector3.ZERO
	v.angular_velocity = Vector3.ZERO
	_pc = KD.new_state(BASE_SPEED)
	_pc.locked = true
	_hist.clear()
	_seq = 0
	_ack_new = false


## The client's own input this tick (same rules as game.gd's: focus, menus, the fly-over).
func _local_kin() -> Array:
	var raw := Vector2.ZERO
	var b := 0
	var hud = game.hud
	if get_window().has_focus() and not (hud != null and hud.blocking()) and not (hud != null and hud.last_hud.has("prematch")):
		raw = Input.get_vector("move_left", "move_right", "move_up", "move_down")
		if Input.is_action_pressed("jump"):
			b |= 1
		if Input.is_action_pressed("grab"):
			b |= 2
		if Input.is_action_pressed("slap"):
			b |= 4
		if Input.is_action_pressed("use"):
			b |= 8
		if Input.is_action_pressed("sprint"):
			b |= 16
		if Input.is_action_pressed("brake"):
			b |= 32
	return [raw, b]


func _predict_step(v, dt: float) -> void:
	if _seq > 0:
		_hist[_seq] = [v.global_position, v.global_basis.get_rotation_quaternion(), v.linear_velocity]
		_hist.erase(_seq - 90)
	if _ack_new:
		_ack_new = false
		_reconcile(v)
	var k := _local_kin()
	_seq += 1
	rpc_id(1, "_s_kin", _seq, k[0], k[1])
	var b: int = k[1]
	var pressed := b & ~_pprev_b
	_pprev_b = b
	var inp := _ctl_from(k[0], b, pressed)
	# boost pads: the server gives the boost too; doing it here as well means no wait for it
	if T != null and float(_pc.get("pad_cd", 0.0)) <= 0.0 and not _pc.locked and T.on_pad(Vector2(v.global_position.x, v.global_position.z), v.global_position.y):
		_pc.boost_pow = PAD_POW
		_pc.boost_t = maxf(float(_pc.boost_t), PAD_BOOST)
		_pc["pad_cd"] = 0.6
		Audio.at("kart_boost", v.global_position, 1.1, 1.15)
	_pc["pad_cd"] = maxf(0.0, float(_pc.get("pad_cd", 0.0)) - dt)
	KD.step(v, _pc, inp, dt, [v.get_rid()])
	for e in _pc.events:
		match str(e[0]):
			"tier":
				Audio.at("kart_charge", v.global_position, 0.6, 0.9 + int(e[1]) * 0.2)
			"boost":
				Audio.at("kart_boost", v.global_position, 0.8 + int(e[1]) * 0.2, 1.0)
			"wall":
				Audio.at("impact_light", v.global_position, 0.5 + float(e[1]) * 0.6, 1.1)
			"land":
				if float(e[1]) > 0.35:
					Audio.at("impact_light", v.global_position, 0.4 + float(e[1]) * 0.4, 0.8)
	(_pc.events as Array).clear()
	v.net_flags = _flags(_pc, true, _drafting)
	# my driver sits in my (predicted) kart, not where the snapshots last had them
	var me = game.players_by_peer.get(Net.my_id())
	if me != null and is_instance_valid(me):
		var xf: Transform3D = v.global_transform * Transform3D(Basis(), v.seat)
		me.global_transform = xf
		me._tgt_pos = xf.origin
		me._tgt_rot = xf.basis.get_rotation_quaternion()


@rpc("any_peer", "call_remote", "unreliable_ordered")
func _s_kin(seq: int, raw: Vector2, b: int) -> void:
	if not multiplayer.is_server():
		return
	var r = by_pid.get(multiplayer.get_remote_sender_id())
	if r == null or r.cpu or seq <= int(r.get("kin_rx", 0)):
		return
	r["kin_rx"] = seq
	(r.kin_q as Array).append([seq, raw.limit_length(1.0), b])
	if (r.kin_q as Array).size() > 8:
		(r.kin_q as Array).pop_front()
	r.kin_t = _clock


func _send_ack(r: Dictionary, v) -> void:
	var c: Dictionary = r.c
	var q: Quaternion = v.global_basis.get_rotation_quaternion()
	var p: Vector3 = v.global_position
	var lv: Vector3 = v.linear_velocity
	var a := PackedFloat32Array([float(r.get("kin_done", 0)), p.x, p.y, p.z, q.x, q.y, q.z, q.w, lv.x, lv.y, lv.z,
		c.boost_t, c.boost_pow, r.spin_t, c.top, c.base_top, c.accel_k, c.grip_k, c.steer_k, 1.0 if c.locked else 0.0,
		1.0 if float(r.draft) > 0.35 else 0.0])
	rpc_id(r.pid, "_c_ack", a)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_ack(a: PackedFloat32Array) -> void:
	if a.size() < ACK_LEN:
		return
	_ack = a
	_ack_new = true


static func _yaw_of(q: Quaternion) -> float:
	var f := -(Basis(q).z)
	return atan2(-f.x, -f.z)


func _reconcile(v) -> void:
	var a := _ack
	_pc.top = a[14]
	_pc.base_top = a[15]
	_pc.accel_k = a[16]
	_pc.grip_k = a[17]
	_pc.steer_k = a[18]
	_pc.locked = a[19] > 0.5
	_drafting = a[20] > 0.5
	if a[11] > float(_pc.boost_t) + 0.15:   # a boost we didn't see coming (item, slipstream, rocket start)
		_pc.boost_t = a[11]
		_pc.boost_pow = a[12]
	if a[13] > 0.0 and float(_pc.spin_t) <= 0.0:
		_pc.spin_t = a[13]
	var s := int(a[0])
	var h = _hist.get(s)
	if h == null:
		return
	for k in _hist.keys():
		if k < s:
			_hist.erase(k)
	var sp := Vector3(a[1], a[2], a[3])
	var sq := Quaternion(a[4], a[5], a[6], a[7]).normalized()
	var sv := Vector3(a[8], a[9], a[10])
	var ep: Vector3 = sp - (h[0] as Vector3)
	var evl: Vector3 = sv - (h[2] as Vector3)
	var ey := angle_difference(_yaw_of(h[1]), _yaw_of(sq))
	var e := ep.length()
	_pstat.n += 1
	_pstat.sum += e
	_pstat.max = maxf(float(_pstat.max), e)
	if e > 4.0:   # respawned, or something big: go there
		v.global_transform = Transform3D(Basis(sq), sp)
		v.linear_velocity = sv
		v.reset_physics_interpolation()
		_hist.clear()
		if _seq > 60:   # (one on joining, while the kart is still settling in, doesn't count)
			_pstat.snaps += 1
		return
	var k := 0.25 if e < 1.0 else 0.6
	var cp := ep * k
	var cv := evl * k
	var cy := ey * k
	var rot := Basis(Vector3.UP, cy)
	v.global_transform = Transform3D(rot * v.global_basis, v.global_position + cp)
	v.linear_velocity += cv
	for kk in _hist.keys():
		if kk > s:
			var hh: Array = _hist[kk]
			hh[0] = (hh[0] as Vector3) + cp
			hh[1] = Quaternion(Vector3.UP, cy) * (hh[1] as Quaternion)
			hh[2] = (hh[2] as Vector3) + cv


## Labs (net_lab.gd): how far the server's view of my kart was from my prediction of it.
func lab_pred_stats() -> Dictionary:
	return {"pred_err": snappedf(float(_pstat.sum) / maxf(1.0, float(_pstat.n)), 0.001), "pred_max": snappedf(float(_pstat.max), 0.01),
		"snaps": int(_pstat.snaps), "acks": int(_pstat.n)}


func own_kart():
	return _own


# ------------------------------------------------------------------ CPU neighbours
## Driven by the CPU brain: the neighbours, and --bot clients / server bots in a person's seat (they used to
## send random inputs: docs/designs/bots.md).
func _ai(r: Dictionary) -> bool:
	return r.cpu or Net.is_bot(int(r.pid))


## Skill (scripts/bot_brain.gd) shows in live races; labs keep the tuned CPUs unless --kart-bot-skill.
func _bot_vary() -> bool:
	return Net.lab == "" or "--kart-bot-skill" in OS.get_cmdline_user_args()


func _bot_sk(r: Dictionary) -> float:
	if not r.has("_sk"):
		r["_sk"] = BotBrain.skill(int(r.pid)) if _bot_vary() else 0.75
	return float(r._sk)


## A CPU's top-speed share: 0.89 (sloppy) .. 0.97 (sharp) in live races, the old 0.9-0.97 spread in labs.
func _cpu_pace(pid: int) -> float:
	if not _bot_vary():
		return randf_range(0.9, 0.97)
	return lerpf(0.89, 0.965, BotBrain.skill(pid)) + randf_range(-0.005, 0.005)


## Decide again (each lap) which shortcuts to take, and build the route.
func _reroll(r: Dictionary, main_only := false) -> void:
	var take: Array = []
	for k in T.shortcuts.size():
		var pr: float = T.shortcuts[k].bot
		if r.has("lab_sc"):
			pr = 1.0 if r.lab_sc and pr > 0.0 else 0.0
		if main_only:
			pr = 0.0
		elif not r.has("lab_sc") and _bot_vary():
			pr = minf(1.0, pr * lerpf(0.4, 1.4, _bot_sk(r)))   # sharp drivers know the shortcuts
		take.append(randf() < pr)
	r.sc_take = take
	var out: Array = []
	var narrow: Array = []
	var i := 0
	var n: int = T.wp.size()
	while i < n:
		out.append(T.wp[i])
		narrow.append(false)
		var took := false
		for k in T.shortcuts.size():
			var sc: Dictionary = T.shortcuts[k]
			if take[k] and int(sc.from) == i:
				for q in sc.pts:
					out.append(q)
					narrow.append(true)
				i = int(sc.to)
				took = true
				break
		if not took:
			i += 1
	r.route = out
	r.narrow = narrow


## Follow the route with a look-ahead point (cuts corners without clipping them), steer round obstacles,
## drift-boost out of tight corners, use items now and then.
func _bot_drive(r: Dictionary, dt: float) -> void:
	var v = r.kart
	var pos := Vector2(v.global_position.x, v.global_position.z)
	var route: Array = r.route
	var n := route.size()
	var i: int = r.route_i
	if i < 0 or seg(pos, route[i % n], route[(i + 1) % n])[0] > 16.0:
		i = _nearest_seg(route, pos)
	for k in 4:
		var a: Vector2 = route[i]
		var b: Vector2 = route[(i + 1) % n]
		if seg(pos, a, b)[1] >= 0.999 or pos.distance_to(b) < 2.5:
			i = (i + 1) % n
			if i == 0:
				_reroll(r)
				route = r.route
				n = route.size()
		else:
			break
	r.route_i = i
	var spd: float = v.linear_velocity.length()
	var look := clampf(4.0 + spd * 0.45, 5.0, T.W * 0.85 + 2.0)
	var a0: Vector2 = route[i]
	var b0: Vector2 = route[(i + 1) % n]
	var cur: Vector2 = a0.lerp(b0, seg(pos, a0, b0)[1])
	var rem := look
	var j := i
	var guard := 0
	while rem > 0.0 and guard < n:
		var nb: Vector2 = route[(j + 1) % n]
		var d := cur.distance_to(nb)
		if d >= rem:
			cur += (nb - cur).normalized() * rem
			break
		rem -= d
		cur = nb
		j = (j + 1) % n
		guard += 1
	var sdir: Vector2 = (b0 - a0).normalized()
	var aim := cur
	if not r.narrow[i] and not r.narrow[(i + 1) % n]:
		aim += Vector2(-sdir.y, sdir.x) * r.lane * clampf((T.W - 6.0) / 10.0, 0.0, 0.4)
	var fw := Vector2(-v.global_basis.z.x, -v.global_basis.z.z).normalized()
	var rt := Vector2(-fw.y, fw.x)
	var obs: Array = T.obstacles()
	for g in gnomes:
		if is_instance_valid(g[0]):
			obs.append([Vector2(g[0].global_position.x, g[0].global_position.z), 0.6])
	for ob in obs:
		var rel: Vector2 = (ob[0] as Vector2) - pos
		var along := rel.dot(fw)
		var lat := rel.dot(rt)
		if along > 0.0 and along < 16.0 and absf(lat) < float(ob[1]) + 1.6:
			aim += rt * (-signf(lat) if absf(lat) > 0.2 else 1.0) * (float(ob[1]) + 2.2)
	var to := aim - pos
	var b := 0
	var c: Dictionary = r.c
	if r.has("lab_ctl") or r.has("lab_hold"):
		var lc: Array = r.get("lab_ctl", [0.0, 0.0])
		r.inp = {"steer": lc[0], "thr": lc[1]}
		return
	r.bot_t -= dt
	if (r.item != "" and r.bot_t <= 0.0) or (r.item != "" and _bot_item_now(r)):
		b = 4
		r.bot_t = randf_range(1.5, 4.0) * (lerpf(0.6, 2.2, _bot_sk(r)) if _bot_vary() else 1.0)   # (sloppy: fire it off; sharp: wait for a shot)
	if r.has("lab_mv"):
		to = r.lab_mv
	# Steer for the aim point (positive angle = it's to our right): a P term on the heading error, damped by
	# how fast we're already turning, so they track the line without weaving.
	var err := fw.angle_to(to.normalized()) if to.length() > 0.1 else 0.0
	var turning := -float(c.yaw_w)   # (+ = turning right)
	var steer := clampf(err * 2.6 - turning * 0.18, -1.0, 1.0)
	if _bot_vary():
		steer = clampf(steer + sin(_clock * 1.7 + float(r.pid)) * (1.0 - _bot_sk(r)) * 0.14, -1.0, 1.0)   # a less tidy line
	var thr := 1.0
	if absf(err) > 1.1 and spd > 7.0:
		thr = 0.3   # way off line (knocked sideways): lift and turn
	# Drifts: hop into any corner that turns hard over the next stretch, hold it round, let go on the exit
	# for the mini-turbo.
	var ahead := _route_turn(route, i, pos, 0.0, clampf(8.0 + spd, 14.0, 26.0))   # the corner coming up
	var near := _route_turn(route, i, pos, 0.0, 12.0)                              # still turning here?
	var narrow: bool = r.narrow[i] or r.narrow[(i + 1) % n]
	var drift_btn := false
	var hop := false
	var can_hop: bool = not narrow and spd > 9.5 and c.gnd and r.spin_t <= 0.0 and not r.has("lab_mv")
	if c.drift:
		var dir: float = c.dir
		var into := err * dir   # (+ = the line is further into the turn than we are)
		var keep := (near * dir > 0.1 or ahead * dir > 0.4 or into > 0.12 or int(c.lvl) == 0) and into > -0.6 and float(c.charge) < 3.2
		if int(c.lvl) >= 1 and near * dir < 0.1 and into < 0.1:
			keep = false   # corner's done: cash it in
		if int(c.lvl) >= 2 and into < -0.25:
			keep = false   # (running wide of the line with an orange charge: take it now)
		if keep:
			drift_btn = true
			steer = dir * clampf(into * 4.0 + 0.15, -1.0, 1.0)
	elif can_hop and absf(ahead) > 0.8 and err * signf(ahead) > 0.08 and float(r.get("bot_hop_cd", 0.0)) <= 0.0 \
			and _bot_vary() and randf() > 0.25 + 0.75 * _bot_sk(r):
		r["bot_hop_cd"] = 1.5   # (a sloppy driver just takes the corner, no drift)
	elif can_hop and absf(ahead) > 0.8 and err * signf(ahead) > 0.08 and float(r.get("bot_hop_cd", 0.0)) <= 0.0:
		hop = true
		drift_btn = true
		steer = signf(ahead)
		r["bot_hop_cd"] = 1.0
	r["bot_hop_cd"] = maxf(0.0, float(r.get("bot_hop_cd", 0.0)) - dt)
	if r.spin_t > 0.0 or T.bot_hold(pos) or (r.has("lab_mv") and (r.lab_mv as Vector2) == Vector2.ZERO):
		var fwd_v: float = v.linear_velocity.dot(-v.global_basis.z)
		thr = -1.0 if fwd_v > 1.0 and r.spin_t <= 0.0 else 0.0   # (brake to a stop; never reverse)
		steer = 0.0
		drift_btn = false
		hop = false
	r.inp = {"steer": steer, "thr": thr, "drift": drift_btn, "drift_p": hop}
	var pressed: int = b & ~int(r.prev_b)
	r.prev_b = b
	if pressed & ITEM_BTN and not r.fin:
		_use_item(r)


## How much the route turns (radians, + = right) between `from` and `to` metres ahead of pos.
func _route_turn(route: Array, i: int, pos: Vector2, from: float, to: float) -> float:
	var da: Vector2 = _route_dir(route, i, pos, from)
	var db: Vector2 = _route_dir(route, i, pos, to)
	return da.angle_to(db)


func _route_dir(route: Array, i: int, pos: Vector2, dist: float) -> Vector2:
	var n := route.size()
	var a0: Vector2 = route[i]
	var b0: Vector2 = route[(i + 1) % n]
	var cur: Vector2 = a0.lerp(b0, seg(pos, a0, b0)[1])
	var rem := dist
	var j := i
	for guard in n:
		var nb: Vector2 = route[(j + 1) % n]
		var d := cur.distance_to(nb)
		if d >= rem:
			break
		rem -= d
		cur = nb
		j = (j + 1) % n
	return ((route[(j + 1) % n] as Vector2) - (route[j] as Vector2)).normalized()


func _nearest_seg(route: Array, pos: Vector2) -> int:
	var bd := 1e9
	var bi := 0
	for k in route.size():
		var d: float = seg(pos, route[k], route[(k + 1) % route.size()])[0]
		if d < bd:
			bd = d
			bi = k
	return bi


## Throw at someone who's actually in front; drop traps when someone's on your tail.
func _bot_item_now(r: Dictionary) -> bool:
	var v = r.kart
	var fw: Vector3 = -v.global_basis.z
	for o in racers:
		if o == r or not is_instance_valid(o.kart):
			continue
		var d: Vector3 = o.kart.global_position - v.global_position
		d.y = 0.0
		match r.item:
			"pie", "cart", "blower":
				if d.length() < 22.0 and d.normalized().dot(fw) > 0.85:
					return true
			"sprinkler", "gnome", "lemonade", "decoy":
				if d.length() < 14.0 and d.normalized().dot(fw) < -0.7:
					return true
			"horn":
				if d.length() < 6.0:
					return true
	return r.item in ["floatie", "hoa"]


# ------------------------------------------------------------------ items

func _box_tick(dt: float) -> void:
	var spin := Basis(Vector3.UP, _clock * 2.0) * Basis(Vector3.RIGHT, 0.4)
	for bx in boxes:
		var prop = bx[0]
		if not is_instance_valid(prop):
			continue
		if bx[2] > 0.0:
			bx[2] -= dt
			if bx[2] <= 0.0:
				prop.global_transform = Transform3D(spin, bx[1])
			continue
		prop.global_transform = Transform3D(spin, (bx[1] as Vector3) + Vector3.UP * sin(_clock * 3.0) * 0.15)
		if state != "race":
			continue
		for r in racers:
			if r.fin or not is_instance_valid(r.kart):
				continue
			var d: Vector3 = r.kart.global_position - bx[1]
			if Vector2(d.x, d.z).length() < 1.9 and absf(d.y) < 2.2:
				bx[2] = 2.5
				prop.global_transform = Transform3D(Basis(), (bx[1] as Vector3) + Vector3.DOWN * 8.0)
				game.fx("poof", bx[1], 0.8)
				if r.item == "" and r.roll_t <= 0.0:
					r.roll_t = 0.9   # rummaging through the yard sale...
					lab_m["items_got"] = lab_m.get("items_got", 0) + 1
				break
	for r in racers:
		if r.roll_t > 0.0:
			r.roll_t -= dt
			if r.roll_t <= 0.0 and not r.fin:
				r.item = _roll_item(r)
				if is_instance_valid(r.kart):
					snd("kart_item", r.kart.global_position, 0.8)


## Rubber banding: leaders get defensive junk, the back of the pack gets the good stuff.
func _roll_item(r: Dictionary) -> String:
	var n := racers.size()
	var f := float(r.rank) / float(maxi(1, n - 1)) if n > 1 else 0.5
	var table: Dictionary
	if f < 0.34:
		table = {"sprinkler": 3, "gnome": 2, "lemonade": 2, "decoy": 2, "pie": 2, "floatie": 2, "coupon": 1, "horn": 1}
	elif f < 0.67:
		table = {"pie": 3, "cart": 2, "coupon": 3, "blower": 2, "horn": 2, "lemonade": 1, "sprinkler": 1, "floatie": 1}
	else:
		table = {"coupon": 2, "cart": 2, "blower": 2, "jet": 3, "hoa": 2, "horn": 1, "pie": 1}
	var total := 0
	for k in table:
		total += table[k]
	var roll := randi() % total
	for k in table:
		roll -= table[k]
		if roll < 0:
			return k
	return "coupon"


## The ground under a kart-relative spot (for things dropped behind you).
func _drop_pos(at: Vector3, off: Vector3, lift: float) -> Vector3:
	var p := at + off
	return Vector3(p.x, T.ground_h(Vector2(p.x, p.z)) + lift, p.z)


func _use_item(r: Dictionary) -> void:
	if r.item == "" or r.fin or state != "race":
		return
	var v = r.kart
	var it: String = r.item
	r.item = ""
	r.items += 1
	lab_m["items_used"] = lab_m.get("items_used", 0) + 1
	lab_m["used_" + it] = lab_m.get("used_" + it, 0) + 1
	var fwd: Vector3 = -v.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var at: Vector3 = v.global_position
	var yaw := atan2(-fwd.x, -fwd.z)
	match it:
		"pie":
			var vel: Vector3 = fwd * (maxf(v.linear_velocity.dot(fwd), 0.0) + 22.0) + Vector3.UP * 0.8
			var pie = game.spawn("prop", at + fwd * 2.0 + Vector3.UP * 0.25, {"shape": "cyl", "radius": 0.3, "height": 0.12,
				"color": Color(0.85, 0.65, 0.35), "mass": 1.5, "fragility": 0.0, "splat": true, "gravity": 0.25, "life": 3.0,
				"vel": vel, "model": "food/pie", "name": "", "nograb": true})
			pie.set_meta("last_toucher", r.pid)
			pies.append([pie, r.pid])
			game.fx("poof", at + fwd * 1.5, 0.4)
		"sprinkler":
			var sp = game.spawn("prop", _drop_pos(at, -fwd * 2.4, 0.15), {"frozen": true, "nograb": true, "fragility": 0.0, "name": "", "parts": [
				{"shape": "cyl", "radius": 0.35, "height": 0.25, "color": Color(0.2, 0.6, 0.25), "nocol": true},
				{"size": Vector3(1.6, 0.08, 0.12), "offset": Vector3(0, 0.2, 0), "color": Color(0.9, 0.85, 0.2), "nocol": true},
			]})
			traps.append([sp, r.pid, 25.0])
		"gnome":
			var g = game.spawn("prop", at - fwd * 2.6 + Vector3.UP * 0.6, {"mass": 45.0, "fragility": 0.0, "name": "", "bounce": 0.2,
				"life": 30.0, "parts": [
				{"shape": "cyl", "radius": 0.35, "height": 0.7, "color": Color(0.2, 0.35, 0.8)},
				{"shape": "sphere", "radius": 0.28, "offset": Vector3(0, 0.55, 0), "color": Color(1.0, 0.82, 0.7)},
				{"shape": "cyl", "radius": 0.22, "height": 0.35, "offset": Vector3(0, 0.88, 0), "color": Color(0.9, 0.15, 0.15)},
				{"shape": "cyl", "radius": 0.1, "height": 0.25, "offset": Vector3(0, 1.15, 0), "color": Color(0.9, 0.15, 0.15), "nocol": true},
				{"size": Vector3(0.36, 0.25, 0.12), "offset": Vector3(0, 0.38, -0.3), "color": WHITE, "nocol": true},
			]})
			g.set_meta("last_toucher", r.pid)
			gnomes.append([g, r.pid])
		"coupon":
			_boost(r, 1.6, 1.4, COUPON_POW)
		"blower":
			game.fx("steam", at + fwd * 3.0 + Vector3.UP * 0.5, 1.2)
			game.fx("steam", at + fwd * 7.0 + Vector3.UP * 0.5, 1.8)
			snd("kart_boost", at + fwd * 2.0, 1.3, 0.7)
			var hit := 0
			for o in racers:
				if o == r or not is_instance_valid(o.kart):
					continue
				var d: Vector3 = o.kart.global_position - at
				d.y = 0.0
				if d.length() < 18.0 and d.normalized().dot(fwd) > 0.7:
					if _spin(o, 0.9, r, "leaf-blowered"):
						o.kart.apply_central_impulse((fwd * 5.0 + d.normalized() * 3.0 + Vector3.UP * 3.0) * o.kart.mass)
					hit += 1
			for e in game.entities.values():
				if is_instance_valid(e) and e is RigidBody3D and not e.has_meta("is_vehicle") and not e.has_meta("is_player") and not e.freeze:
					var d2: Vector3 = e.global_position - at
					if d2.length() < 14.0 and d2.normalized().dot(fwd) > 0.6:
						e.apply_central_impulse((fwd * 8.0 + Vector3.UP * 4.0) * e.mass)
		"jet":
			r.jet_t = 3.0
			snd("fire", at, 1.4)
		"cart":
			var spd := maxf(v.linear_velocity.dot(fwd), 0.0) + 14.0
			var c = game.spawn("prop", Transform3D(Basis(Vector3.UP, yaw), at + fwd * 2.4 + Vector3.UP * 0.3), {"mass": 30.0,
				"fragility": 0.0, "bounce": 0.75, "friction": 0.05, "life": 6.0, "vel": fwd * spd, "nograb": true, "name": "",
				"lock_tilt": true, "parts": [
				{"size": Vector3(0.8, 0.55, 1.1), "offset": Vector3(0, 0.3, 0), "color": Color(0.75, 0.78, 0.8)},
				{"size": Vector3(0.8, 0.06, 0.06), "offset": Vector3(0, 0.75, 0.6), "color": Color(0.9, 0.2, 0.2), "nocol": true},
				{"shape": "sphere", "radius": 0.1, "offset": Vector3(-0.32, -0.05, -0.45), "color": BLACK, "nocol": true},
				{"shape": "sphere", "radius": 0.1, "offset": Vector3(0.32, -0.05, -0.45), "color": BLACK, "nocol": true},
				{"shape": "sphere", "radius": 0.1, "offset": Vector3(-0.32, -0.05, 0.45), "color": BLACK, "nocol": true},
				{"shape": "sphere", "radius": 0.1, "offset": Vector3(0.32, -0.05, 0.45), "color": BLACK, "nocol": true},
			]})
			carts.append([c, r.pid, 0.0, 0, {}, maxf(spd, 22.0)])
		"lemonade":
			var pd = game.spawn("prop", _drop_pos(at, -fwd * 2.8, 0.04), {"frozen": true, "nograb": true, "fragility": 0.0, "name": "",
				"parts": [{"shape": "cyl", "radius": 2.0, "height": 0.03, "color": Color(1.0, 0.92, 0.35, 0.8), "nocol": true},
				{"shape": "cyl", "radius": 0.25, "height": 0.5, "offset": Vector3(0.6, 0.25, 0.4), "color": Color(0.95, 0.95, 0.6), "nocol": true}]})
			slicks.append([pd, r.pid, 20.0, 3])
			snd("splash", at - fwd * 2.0, 0.6, 1.3)
		"floatie":
			r.shield_t = 12.0
			if r.ring != null and is_instance_valid(r.ring):
				game.despawn(r.ring.eid)
			r.ring = game.spawn("prop", Transform3D(Basis(), at), {"frozen": true, "nograb": true, "fragility": 0.0, "name": "",
				"parts": [{"shape": "cyl", "radius": 1.25, "height": 0.35, "color": Color(1.0, 0.45, 0.7, 0.55), "nocol": true},
				{"shape": "cyl", "radius": 0.95, "height": 0.4, "color": Color(1.0, 1.0, 1.0, 0.25), "nocol": true}]})
			snd("kart_pop", at, 0.7, 1.4)
		"horn":
			snd("kart_horn", at, 2.0)
			game.fx("poof", at + Vector3.UP * 0.6, 3.5)
			var blown := 0
			for o in racers:
				if o == r or not is_instance_valid(o.kart):
					continue
				var d: Vector3 = o.kart.global_position - at
				d.y = 0.0
				if d.length() < 8.0:
					if _spin(o, 0.8, r, "air-horned"):
						o.kart.apply_central_impulse((d.normalized() * 6.0 + Vector3.UP * 3.0) * o.kart.mass)
					blown += 1
			# ...and it clears the junk round you
			for lst in [traps, gnomes, slicks, decoys, pies, carts]:
				for t in lst.duplicate():
					if is_instance_valid(t[0]) and (t[0] as Node3D).global_position.distance_to(at) < 8.0:
						game.fx("poof", t[0].global_position, 0.6)
						game.despawn(t[0].eid)
						lst.erase(t)
			lab_m["horn_hits"] = lab_m.get("horn_hits", 0) + blown
		"hoa":
			var fined := 0
			for o in racers:
				if o == r or o.fin or o.rank >= r.rank or not is_instance_valid(o.kart):
					continue
				if _shield_pop(o):
					continue
				o.fined_t = 3.0
				fined += 1
				game.fx("poof", o.kart.global_position + Vector3.UP * 1.5, 0.8)
				snd("kart_hit", o.kart.global_position, 0.8, 0.8)
			lab_m["hoa_fined"] = lab_m.get("hoa_fined", 0) + fined   # (a fine isn't a hit: not Menace, review 3.8 S5)
		"decoy":
			var home := _drop_pos(at, -fwd * 3.0, 1.1)
			var dc = game.spawn("prop", home, {"size": Vector3(0.9, 0.9, 0.9), "nocol": true, "frozen": true, "nograb": true,
				"fragility": 0.0, "color": Color(0.8, 0.5, 0.4), "model": "survival/box", "name": ""})
			decoys.append([dc, r.pid, 30.0, home])


func _items_tick(dt: float) -> void:
	# Pies home in a little on the nearest kart ahead
	for pr in pies.duplicate():
		var pie = pr[0]
		if not is_instance_valid(pie) or pie.dead:
			pies.erase(pr)
			continue
		var vel: Vector3 = pie.linear_velocity
		var hv := Vector3(vel.x, 0, vel.z)
		if hv.length() < 1.0:
			continue
		var best = null
		var bd := 40.0
		for o in racers:
			if o.pid == pr[1] or o.fin or not is_instance_valid(o.kart):
				continue
			var d: Vector3 = o.kart.global_position - pie.global_position
			var dl := d.length()
			if dl < bd and Vector3(d.x, 0, d.z).normalized().dot(hv.normalized()) > 0.8:
				bd = dl
				best = o.kart
		if best != null:
			var want: Vector3 = (best.global_position + Vector3.UP * 0.1 - pie.global_position).normalized() * hv.length()
			pie.linear_velocity = Vector3(lerpf(vel.x, want.x, 0.12), lerpf(vel.y, want.y, 0.08), lerpf(vel.z, want.z, 0.12))
	# Sprinklers: spin, spray, soak whoever drives over them
	for t in traps.duplicate():
		var sp = t[0]
		t[2] -= dt
		if not is_instance_valid(sp) or t[2] <= 0.0:
			if is_instance_valid(sp):
				game.despawn(sp.eid)
			traps.erase(t)
			continue
		var home: Vector3 = sp.global_position
		sp.global_transform = Transform3D(Basis(Vector3.UP, _clock * 6.0), home)
		if fmod(_clock + t[2], 0.6) < dt:
			game.fx("splash", home + Vector3.UP * 0.4, 0.5)
		for o in racers:
			if o.fin or not is_instance_valid(o.kart) or (o.pid == t[1] and t[2] > 24.0):
				continue
			var d: Vector3 = o.kart.global_position - home
			if Vector2(d.x, d.z).length() < 1.7 and absf(d.y) < 1.5:
				game.fx("splash", home + Vector3.UP * 0.8, 1.6)
				_spin(o, 1.2, by_pid.get(t[1]), "soaked by a sprinkler")
				game.despawn(sp.eid)
				traps.erase(t)
				break
	# Gnomes: hit one (at speed) and you spin; the gnome goes flying
	for g in gnomes.duplicate():
		var gn = g[0]
		if not is_instance_valid(gn) or gn.dead:
			gnomes.erase(g)
			continue
		for o in racers:
			if o.fin or not is_instance_valid(o.kart) or o.spin_t > 0.0:
				continue
			var d: Vector3 = o.kart.global_position - gn.global_position
			if d.length() < 1.5 and o.kart.linear_velocity.length() > 4.0:
				gn.apply_central_impulse((o.kart.linear_velocity.normalized() * 6.0 + Vector3.UP * 8.0) * gn.mass)
				_spin(o, 1.0, by_pid.get(g[1]), "gnomed")
				game.fx("poof", gn.global_position, 0.8)
				gnomes.erase(g)
				break
	# Runaway carts: keep rolling (bouncing off walls), bowl through up to 3 karts
	for c in carts.duplicate():
		var cp = c[0]
		if not is_instance_valid(cp) or cp.dead:
			carts.erase(c)
			continue
		c[2] += dt
		var lv: Vector3 = cp.linear_velocity
		var hv := Vector3(lv.x, 0, lv.z)
		if hv.length() < 3.0 and c[2] > 0.4:
			game.fx("poof", cp.global_position, 0.7)
			game.despawn(cp.eid)
			carts.erase(c)
			continue
		cp.linear_velocity = hv.normalized() * c[5] + Vector3(0, lv.y, 0)
		for o in racers:
			if o.fin or not is_instance_valid(o.kart) or (c[4] as Dictionary).has(o.pid) or (o.pid == c[1] and c[2] < 1.0):
				continue
			if o.kart.global_position.distance_to(cp.global_position) < 1.7:
				c[4][o.pid] = true
				if _spin(o, 1.0, by_pid.get(c[1]), "run over by a shopping cart"):
					o.kart.apply_central_impulse((hv.normalized() * 3.0 + Vector3.UP * 4.0) * o.kart.mass)
				c[3] += 1
				lab_m["cart_hits"] = lab_m.get("cart_hits", 0) + 1
				snd("impact_heavy", cp.global_position, 1.0)
		if c[3] >= 3:
			game.despawn(cp.eid)
			carts.erase(c)
	# Lemonade: whoever drives through slides (no spin, but no grip either)
	for s in slicks.duplicate():
		s[2] -= dt
		if not is_instance_valid(s[0]) or s[2] <= 0.0 or s[3] <= 0:
			if is_instance_valid(s[0]):
				game.despawn(s[0].eid)
			slicks.erase(s)
			continue
		var home: Vector3 = s[0].global_position
		for o in racers:
			if o.fin or not is_instance_valid(o.kart) or o.slick_t > 0.0 or o.spin_t > 0.0 or (o.pid == s[1] and s[2] > 19.0):
				continue
			var d: Vector3 = o.kart.global_position - home
			if Vector2(d.x, d.z).length() < 2.1 and absf(d.y) < 1.5:
				if _shield_pop(o):
					continue
				o.slick_t = 1.4
				o.c.drift = false
				o.c.charge = 0.0
				o.c.lvl = 0
				o.c["wob"] = 4.0 if randf() < 0.5 else -4.0   # a fishtail (kart_drive.gd)
				s[3] -= 1
				lab_m["slips"] = lab_m.get("slips", 0) + 1   # (a slip: not a spin-out, not a hit for the awards: review 3.8 S5)
				snd("splash", o.kart.global_position, 0.7, 1.4)
	# Fake yard sales: they look just like the real thing (almost)
	var spin := Basis(Vector3.UP, -_clock * 2.0) * Basis(Vector3.RIGHT, 0.4)
	for dc in decoys.duplicate():
		dc[2] -= dt
		if not is_instance_valid(dc[0]) or dc[2] <= 0.0:
			if is_instance_valid(dc[0]):
				game.despawn(dc[0].eid)
			decoys.erase(dc)
			continue
		dc[0].global_transform = Transform3D(spin, (dc[3] as Vector3) + Vector3.UP * sin(_clock * 3.0 + 1.0) * 0.15)
		for o in racers:
			if o.fin or not is_instance_valid(o.kart) or (o.pid == dc[1] and dc[2] > 29.0):
				continue
			var d: Vector3 = o.kart.global_position - (dc[3] as Vector3)
			if Vector2(d.x, d.z).length() < 1.7 and absf(d.y) < 2.2:
				game.fx("poof", dc[3], 1.2)
				_spin(o, 1.1, by_pid.get(dc[1]), "fooled by a fake yard sale")
				lab_m["decoy_hits"] = lab_m.get("decoy_hits", 0) + 1
				game.despawn(dc[0].eid)
				decoys.erase(dc)
				break


## The jetpack bowls over anyone it touches.
func _jet_bowl(r: Dictionary) -> void:
	for o in racers:
		if o == r or o.spin_t > 0.0 or not is_instance_valid(o.kart):
			continue
		if o.kart.global_position.distance_to(r.kart.global_position) < 2.3:
			if _spin(o, 1.0, r, "bowled over"):
				o.kart.apply_central_impulse((r.kart.linear_velocity.normalized() * 4.0 + Vector3.UP * 4.0) * o.kart.mass)


## A pool floatie takes the hit instead (and pops). True if it did.
func _shield_pop(o: Dictionary) -> bool:
	if o.shield_t <= 0.0:
		return false
	o.shield_t = 0.0
	if o.ring != null and is_instance_valid(o.ring):
		game.despawn(o.ring.eid)
	o.ring = null
	if is_instance_valid(o.kart):
		game.fx("poof", o.kart.global_position + Vector3.UP * 0.4, 1.4)
		snd("kart_pop", o.kart.global_position, 1.2)
	lab_m["shield_pops"] = lab_m.get("shield_pops", 0) + 1
	return true


## Spin someone out. False if they were already spinning or their floatie took it.
func _spin(o: Dictionary, t: float, by, how: String) -> bool:
	if o.spin_t > 0.0 or o.fin:
		return false   # (finished karts are out of it: review 3.8 S6)
	if _shield_pop(o):
		return false
	o.spin_t = t
	o.spun += 1
	o.kart.linear_velocity *= 0.5
	o.c.boost_t = 0.0
	o.jet_t = 0.0
	lab_m["spinouts"] = lab_m.get("spinouts", 0) + 1
	snd("kart_spin", o.kart.global_position, 1.0)
	snd("kart_hit", o.kart.global_position, 1.0)
	if by != null and by is Dictionary and by.pid != o.pid:
		by.pies_hit += 1
	return true


func on_splat(prop, body) -> void:
	var owner: int = prop.get_meta("last_toucher", 0)
	if body.has_meta("is_vehicle"):
		for o in racers:
			if o.kart == body and o.pid != owner:
				game.fx("splat", body.global_position + Vector3.UP * 0.8, 1.4)
				if _spin(o, 1.1, by_pid.get(owner), "pied"):
					lab_m["pie_hits"] = lab_m.get("pie_hits", 0) + 1


func on_prop_fell(prop) -> void:
	for bx in boxes:
		if bx[0] == prop:
			return
	super.on_prop_fell(prop)


func on_player_fell(p) -> void:
	var r = by_pid.get(p.peer_id)
	if r != null:
		_respawn(r, true)
	else:
		respawn(p, T.grid_pos(0) + Vector3.UP)


# ------------------------------------------------------------------ HUD, prompts, results

func _ord(n: int) -> String:
	var suf := "th"
	if n % 100 < 11 or n % 100 > 13:
		suf = ["th", "st", "nd", "rd", "th", "th", "th", "th", "th", "th"][n % 10]
	return "%d%s" % [n, suf]


func _clock_str(t: float) -> String:
	return "%d:%04.1f" % [int(t) / 60, fmod(t, 60.0)]


## HUD: the clock and GET READY. Your place and lap are on your own chip row (drive_prompt_for); the full
## standings are on the results screen (owner: "it just needs a timer").
func hud() -> Dictionary:
	var center := ""
	if state == "grid":
		center = "GET READY" if _grid_t > 3.0 else ""
	var tt: String = title if T == null else "%s: %s" % [title, T.title]
	if cup_label() != "" and T != null:
		tt = "%s · %s" % [cup_label(), T.title]
	return {"title": tt, "timer": time_left if state != "standings" else -1.0, "lines": [], "center": center}


## Each player's own kart status (position, lap, item, drift) for the prompt line.
func _send_me() -> void:
	for r in racers:
		if r.cpu:
			continue
		var d := {"pos": r.rank + 1, "n": racers.size(), "lap": mini(r.laps + 1, laps), "laps": laps, "item": r.item,
			"roll": r.roll_t > 0.0, "fin": r.fin, "drift": int(r.c.lvl) if r.c.drift else -1, "state": state, "k": r.kart.eid if is_instance_valid(r.kart) else -1,
			"jet": r.jet_t > 0.0, "spin": r.spin_t > 0.0, "shield": r.shield_t > 0.0, "fined": r.fined_t > 0.0,
			"slick": r.slick_t > 0.0}
		if r.pid == 1 or r.pid == Net.my_id():
			_c_me(d)
		elif Net.players.has(r.pid):
			rpc_id(r.pid, "_c_me", d)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_me(d: Dictionary) -> void:
	_me = d
	if game != null and not game.is_server:
		if _own != null and not is_instance_valid(_own):
			_own = null
		var k := int(d.get("k", -1))
		if k >= 0 and (_own == null or _own.eid != k):
			var v = game.entities.get(k)
			if v != null and is_instance_valid(v):
				_predict_on(v)


func drive_prompt_for(_p) -> String:
	if _me.is_empty():
		return ""
	var head := "%s/%d    LAP %d/%d" % [_ord(int(_me.pos)), int(_me.n), int(_me.lap), int(_me.get("laps", LAPS))]
	if int(_me.lap) == int(_me.get("laps", LAPS)) and int(_me.get("laps", LAPS)) > 1 and _me.state == "race":
		head = "%s/%d    FINAL LAP" % [_ord(int(_me.pos)), int(_me.n)]
	if _me.fin:
		return "%s    FINISHED" % _ord(int(_me.pos))
	if _me.state == "grid":
		return "{drive}    {sprint} drift"
	var parts: Array = [head]
	var it: String = _me.item
	if _me.get("roll", false):
		parts.append("? ? ?")
	elif it != "":
		parts.append("{slap} %s" % ITEM_NAMES.get(it, it))
	if _me.get("shield", false):
		parts.append("FLOATIE ON")
	var dl: int = _me.drift
	if dl >= 0:
		parts.append(["DRIFT", "DRIFT: BLUE", "DRIFT: ORANGE", "DRIFT: PURPLE!"][dl])
	elif _me.spin:
		parts.append("WHOA")
	elif _me.get("slick", false):
		parts.append("NO GRIP")
	elif _me.get("fined", false):
		parts.append("FINED")
	else:
		parts.append("{sprint} drift")
	return "    ".join(PackedStringArray(parts))


## Records (scripts/records.gd): the fastest lap (any track, the track as its note) and the best race time on
## this track (a per-level stat: the pre-match screen asks with the track id). Each cup race posts its own
## (_cup_race_over); the last one, or a single race, goes in at the end of the match.
func records_stats() -> Dictionary:
	var lap := {}
	var race := {}
	var notes := {}
	var tt: String = str(T.title) if T != null else track_id
	for r in racers:
		if r.cpu:
			continue
		if float(r.best_lap) > 0.0:
			lap[r.pid] = snappedf(float(r.best_lap), 0.1)
			notes[r.pid] = tt
		if r.fin:
			race[r.pid] = snappedf(float(r.fin_t), 0.1)
	return {"lap": {"label": "Fastest lap", "fmt": "time", "low": true, "by": lap, "notes": notes},
		"race": {"label": "Best race time", "fmt": "time", "low": true, "level": track_id, "by": race}}


func results_text() -> String:
	if not cup.is_empty() and int(cup.race) >= 3 and not practicing:
		return _cup_results_text()
	return _race_results_text()


## The end of a cup: the final standings (points, the place in each race), the cup to the best human on points
## (alone with the CPUs: only 1st overall), podium fame, then this last race's own awards.
func _cup_results_text() -> String:
	_cup_race_over()   # (the last race's points, if the clock or the finish window ended it)
	var d := standings({})
	var c := cup_of(cup.id)
	var lines: Array = ["%s: FINAL STANDINGS" % c.name, " · ".join(PackedStringArray(c.tracks.map(func(t): return _title_of(t)))), ""]
	var rows: Array = d.rows
	for i in rows.size():
		var r: Dictionary = rows[i]
		var pl := PackedStringArray((r.places as Array).map(func(x): return str(x) if int(x) > 0 else "-"))
		lines.append("%s  %s%s   %d pts   (%s)" % [_ord(i + 1), r.name, " (CPU)" if r.cpu else "", int(r.pts), " / ".join(pl)])
	lines.append("")
	var humans: Array = rows.filter(func(r): return not r.cpu and Net.players.has(int(r.pid)))
	var w = humans[0] if not humans.is_empty() else null
	if w != null and humans.size() == 1 and rows[0] != w:
		w = null   # alone with the CPUs: only 1st on points wins
	if w != null:
		lines.append("%s WINS THE %s" % [w.name, c.name])
		winner_pid = int(w.pid)
		note(int(w.pid), "Won the " + str(c.name).capitalize(), "win")
		for k in range(1, mini(3, humans.size())):
			if rows.find(humans[k]) < 3:
				note(int(humans[k].pid), "Cup podium", "fame")
	elif not humans.is_empty():
		lines.append("%s: %s on points. The neighbours took the cup." % [humans[0].name, _ord(rows.find(humans[0]) + 1)])
		if rows.find(humans[0]) < 3:
			note(int(humans[0].pid), "Cup podium", "fame")
	lines.append("")
	lines.append(_race_results_text(false))
	if Net.lab == "kart_cup":
		lab_m["cup"] = cup.id
		lab_m["standings"] = rows.map(func(r): return [r.name, r.pts, r.places])
		var total := 0
		for r in rows:
			total += int(r.pts)
		var n := rows.size()
		var want := 0
		for i in n:
			want += CUP_POINTS[i] if i < CUP_POINTS.size() else 0
		lab_m["points_total"] = total
		lab_m["host_play_s"] = float(play_time.get(1, 0.0))
		lab_m["host_pay"] = Net.Wallet.length_pay(float(play_time.get(1, 0.0)))
		lab_m["ok"] = int(lab_m.get("cup_races", 0)) == 4 and total == want * 4 and rows.all(func(r): return (r.places as Array).size() == 4) \
			and float(play_time.get(1, 0.0)) > 120.0 and winner_pid in [0, 1]
		lab_report()
	return "\n".join(PackedStringArray(lines))


func _race_results_text(full := true) -> String:
	_rank()
	var lines: Array = ["CUL-DE-SAC CUP: %s" % (T.title if T != null else ""), LevelSeed.label(box_seed, "Yard sales", "Classic yard sales"), ""]
	if not full:
		lines = ["LAST RACE: %s" % (T.title if T != null else "")]
	var order := racers.duplicate()
	order.sort_custom(func(x, y): return x.rank < y.rank)
	for r in order:
		var t: String = _clock_str(r.fin_t) if r.fin else "DNF (lap %d)" % mini(r.laps + 1, laps)
		var bl: String = ("   best lap %.1fs" % r.best_lap) if r.best_lap > 0.0 else ""
		lines.append("%s  %s%s   %s%s" % [_ord(r.rank + 1), r.name, " (CPU)" if r.cpu else "", t, bl])
	lines.append("")
	# The win goes to the best-placed human who finished
	var humans: Array = []
	for r in order:
		if not r.cpu:
			humans.append(r)
	var solo := humans.size() == 1
	var w = null
	if not humans.is_empty() and (humans[0].fin or timed_out):
		w = humans[0]   # finished first among humans, or furthest along when the clock ran out
	if w != null and solo and w.rank != 0:
		w = null        # alone with the CPUs: only 1st place overall wins (review 3.8 S1)
	if not full:
		w = null   # (the cup's winner is on points, above)
	if w != null:
		if timed_out and not w.fin:
			lines.append("%s WINS THE CUP (furthest along at the bell)" % w.name)
		else:
			lines.append("%s WINS THE CUP" % w.name)
		winner_pid = w.pid
		note(w.pid, "Won the Cul-de-sac Cup", "win")
		for k in range(1, mini(3, humans.size())):
			if humans[k].fin:
				note(humans[k].pid, "Podium", "fame")
	elif not full:
		pass
	elif not humans.is_empty() and humans[0].fin:
		lines.append("%s: %s. The neighbours took the cup." % [humans[0].name, _ord(humans[0].rank + 1)])
		if humans[0].rank < 3:
			note(humans[0].pid, "Podium", "fame")
	elif not humans.is_empty():
		lines.append("No human finished. The neighbours are insufferable now.")
	lines.append("")
	var fastest := {}
	var drifts := {}
	var hits := {}
	var spun := {}
	var swims := {}
	var cuts := {}
	for r in humans:
		if r.best_lap > 0.0:
			fastest[r.pid] = 1000.0 - r.best_lap
		if r.drifts > 0:
			drifts[r.pid] = r.drifts
		if r.pies_hit > 0:
			hits[r.pid] = r.pies_hit
		if r.spun > 0:
			spun[r.pid] = r.spun
		if r.respawns > 0:
			swims[r.pid] = r.respawns
		if r.shortcuts > 1:
			cuts[r.pid] = r.shortcuts
	var fp := top_of(fastest)   # (the best human: 0 when only CPUs set a lap)
	if fp != 0:
		lines.append("Fastest lap: %s (%.1fs)" % [by_pid[fp].name, 1000.0 - fastest[fp]])
		note(fp, "Fastest lap")
	_award_named(lines, drifts, "Drift royalty: %s (%d drift boosts)", "fame")
	_award_named(lines, hits, "Menace to the neighbourhood: %s (%d karts hit)", "fame")
	_award_named(lines, cuts, "Knows a shortcut: %s (%d shortcuts taken)", "fame")
	_award_named(lines, spun, "Gnome magnet: %s (spun out %d times)", "shame")
	_award_named(lines, swims, "Took the scenic route: %s (%d trips back to a checkpoint)", "shame")
	if Net.lab.begins_with("kart") and Net.lab != "kart_rules" and full:
		_lab_finish(order)
	return "\n".join(PackedStringArray(lines))


func _award_named(lines: Array, d: Dictionary, fmt: String, kind: String) -> void:
	if d.is_empty():
		return
	var b := top_of(d)   # (the best human)
	if b == 0:
		return
	lines.append(fmt % [by_pid[b].name, d[b]])
	note(b, fmt.get_slice(":", 0).strip_edges(), kind)


# ------------------------------------------------------------------ screenshots
# --kart-shot=drift|boost: the host's kart drives itself (CPU autopilot) and, a few seconds into the race,
# holds a purple-spark drift (drift) or keeps boosting (boost), so a --screenshot catches the sparks, the
# flames, the speed lines and the chase camera's lead and FOV kick.

var _shot := "?"


func _shot_tick(_dt: float) -> void:
	if _shot == "?":
		_shot = ""
		for a in OS.get_cmdline_user_args():
			if str(a).begins_with("--kart-shot="):
				_shot = str(a).substr(12)
	if _shot == "":
		return
	var me = by_pid.get(1)
	if me == null:
		return
	me["lab_auto"] = true
	_bot_drive(me, 1.0 / 60.0)
	if race_t < 2.5:
		return
	var c: Dictionary = me.c
	match _shot:
		"drift_side":
			# a known spot (the grid straight) and a camera beside it: --cam=7,3,46,7,0.4,30
			if not me.has("shot_tp"):
				me["shot_tp"] = true
				var at: Vector3 = T.g3(Vector2(0, 30), 0.45)
				me.kart.global_transform = Transform3D(Basis(), at)
				me.kart.linear_velocity = Vector3(0, 0, -12)
			if not c.drift:
				c.drift = true
				c.dir = 1.0
			c.charge = maxf(float(c.charge), 2.7)
			c.lvl = KD.drift_level(float(c.charge))
			me.inp = {"steer": 0.3, "thr": 1.0, "drift": true}
		"drift":
			if not c.drift:
				c.drift = true
				c.dir = 1.0
			c.charge = maxf(float(c.charge), 2.7)
			c.lvl = KD.drift_level(float(c.charge))
			me.inp["drift"] = true
			me.inp["steer"] = float(c.dir) * 0.3
		"boost":
			_give_boost(me, 0.5, PAD_POW)


# ------------------------------------------------------------------ headless labs
# kart (8 karts, full race), kart_solo (1 human + 3 CPUs), kart_drift (drift charge and boost),
# kart_court / kart_park / kart_alley (6 karts, 1 lap; half of them take every shortcut),
# kart_jump (the duck pond jump with and without a boost), kart_items (every item on a parked target).

var _klab_t := 0.0
var _ilab := {}
var _feel = null   # scripts/modes/kart/feel_lab.gd (kart_feel)
var _netlab = null  # scripts/modes/kart/net_lab.gd (kart_net, kart_net_client)


func _net_lab():
	if _netlab == null:
		_netlab = load("res://scripts/modes/kart/net_lab.gd").new(self)
	return _netlab


@rpc("any_peer", "call_remote", "reliable")
func _s_lab_net(d: Dictionary) -> void:
	if not multiplayer.is_server() or Net.lab != "kart_net":
		return
	d["ok"] = int(d.get("lat_ms", 9999)) < 100 and int(d.get("snaps", 0)) == 0 and float(d.get("speed", 0.0)) > 8.0
	_net_lab().finish(d)


func _lab_tick(dt: float) -> void:
	if not Net.lab.begins_with("kart"):
		return
	_klab_t += dt
	var me = by_pid.get(1)
	if me == null:
		return
	if not me.has("lab_auto") and not Net.lab in ["kart_drift", "kart_feel", "kart_net"]:
		me["lab_auto"] = true   # the host's kart is on CPU autopilot (_bot_drive): _human_drive leaves its controls alone
	if track_lab() and not me.has("lab_sc"):
		for k in racers.size():
			racers[k]["lab_sc"] = k % 2 == 1
			_reroll(racers[k])
	match Net.lab:
		"kart_drift":
			_lab_drift(me)
			return
		"kart_jump":
			_lab_jump(dt)
			return
		"kart_items":
			_lab_items(dt)
			return
		"kart_grid16":
			_lab_grid(dt)
			return
		"kart_rules":
			_lab_rules(dt)
			return
		"kart_net":
			_net_lab().host_tick()
			return
		"kart_feel":
			if _feel == null:
				_feel = load("res://scripts/modes/kart/feel_lab.gd").new(self)
			me["lab_gas"] = 0.7   # floor it with 0.7 s of the countdown left: a rocket start
			var res = _feel.tick(dt)
			if res != null:
				lab_m.merge(res, true)
				lab_m["rocket"] = me.has("rocket")
				lab_m["ok"] = _feel.passed(lab_m)
				lab_report()
			if _klab_t > 200.0:
				print("LAB kart_feel timeout %s" % JSON.stringify(_feel.out))
				lab_report()
			return
	# The host races on CPU autopilot like everyone else.
	if state == "race" and not me.fin:
		_bot_drive(me, dt)
	if _klab_t > 300.0:
		print("LAB %s timeout" % Net.lab)
		state = "done"


## 16 karts (review 3.8 S2): four grid columns, every slot on the road, none overlapping, all within 22 m
## of the line; after GO everyone gets away (nobody back to a checkpoint in the first 6 s).
func _lab_grid(_dt: float) -> void:
	if state == "grid" and not lab_m.has("slots"):
		var pts: Array = []
		var off_road := 0
		var max_back := 0.0
		for i in racers.size():
			var g: Vector3 = T.grid_pos(i)
			pts.append(g)
			if T.road_dist(Vector2(g.x, g.z))[0] > T.W * 0.5 - 0.6:
				off_road += 1
			max_back = maxf(max_back, g.z)
		var min_gap := 99.0
		for a in pts.size():
			for b in range(a + 1, pts.size()):
				min_gap = minf(min_gap, (pts[a] as Vector3).distance_to(pts[b]))
		lab_m["slots"] = pts.size()
		lab_m["cols"] = T.grid_cols
		lab_m["off_road"] = off_road
		lab_m["min_gap"] = snappedf(min_gap, 0.01)
		lab_m["max_back"] = snappedf(max_back, 0.1)
	if state == "race":
		var me = by_pid.get(1)
		if me != null and not me.fin:
			_bot_drive(me, 1.0 / 60.0)
		if race_t > 6.0:
			lab_m["respawns_6s"] = int(lab_m.get("respawns", 0))
			var moved := 0
			for r in racers:
				if r.prog > 20.0:
					moved += 1
			lab_m["got_away"] = moved
			lab_m["ok"] = int(lab_m["slots"]) == 16 and int(lab_m["cols"]) == 4 and int(lab_m["off_road"]) == 0 and float(lab_m["min_gap"]) > 2.2 \
				and float(lab_m["max_back"]) < 22.0 and int(lab_m["respawns_6s"]) == 0 and moved >= 14
			lab_report()


## The race rules (review 3.8 S1, S3, S5, S6) on the live mode, then the clock running out (overtime):
## a CPU crossing first doesn't start the 30 s; a lone human 2nd doesn't win; finished karts can't be spun;
## a lemonade slip isn't a spin-out or a hit; an HOA fine isn't a hit; time out = the furthest human wins.
func _lab_rules(_dt: float) -> void:
	if state != "race" or lab_m.has("ok"):
		return
	var me = by_pid.get(1)
	var cpu = null
	var other = null
	for r in racers:
		if r.cpu and cpu == null:
			cpu = r
		elif r.cpu and other == null:
			other = r
	if me == null or cpu == null or other == null or race_t < 1.0:
		return
	# sounds: your lap chime, the FINAL LAP fanfare, the finish line (a CPU crossing below)
	me.laps = 0
	_lap_done(me)
	_lap_done(me)
	me.laps = 0
	# S3: a CPU finishes first
	cpu.laps = laps - 1
	_lap_done(cpu)
	lab_m["sounds"] = snd_log.duplicate()
	lab_m["cpu_first_starts_window"] = _first_fin_t >= 0.0
	# S6: the finished CPU can't be spun
	lab_m["finished_spun"] = _spin(cpu, 1.0, me, "test")
	# S5: a lemonade slip and an HOA fine don't count as hits or spins
	var hits0: int = me.pies_hit
	var spun0: int = other.spun
	var lemon = game.spawn("prop", other.kart.global_position + Vector3.UP * 0.05, {"frozen": true, "nograb": true, "fragility": 0.0, "name": "",
		"parts": [{"shape": "cyl", "radius": 2.0, "height": 0.03, "color": Color(1, 0.9, 0.3), "nocol": true}]})
	slicks.append([lemon, me.pid, 18.0, 3])
	_items_tick(1.0 / 60.0)
	lab_m["slipped"] = other.slick_t > 0.0
	me.item = "hoa"
	me.rank = racers.size() - 1
	_use_item(me)
	lab_m["hoa_fined"] = int(lab_m.get("hoa_fined", 0))
	lab_m["hits_from_slip_and_fine"] = me.pies_hit - hits0
	lab_m["spun_from_slip"] = other.spun - spun0
	var card := JSON.stringify(load("res://scripts/intros.gd").card("kart"))
	lab_m["card_numbers"] = (("%d laps" % LAPS) in card or "{laps}" in card) and ("%d s" % int(FINISH_WINDOW)) in card
	# S1 + overtime: the clock runs out with the lone human behind a CPU -> no human win; then ahead -> wins
	time_left = 0.0
	timed_out = true
	state = "done"
	var txt := results_text()
	lab_m["solo_behind_wins"] = winner_pid != 0
	for r in racers:
		if r != me:
			r.fin = false
	me.prog = 1e6   # furthest along now
	winner_pid = 0
	awarded.clear()
	results_text()
	lab_m["solo_ahead_wins"] = winner_pid == 1
	lab_m["ok"] = not bool(lab_m["cpu_first_starts_window"]) and not bool(lab_m["finished_spun"]) and bool(lab_m["slipped"]) \
		and int(lab_m["hits_from_slip_and_fine"]) == 0 and int(lab_m["spun_from_slip"]) == 0 and not bool(lab_m["solo_behind_wins"]) \
		and bool(lab_m["solo_ahead_wins"]) and txt != "" and int(lab_m["hoa_fined"]) >= 1 and bool(lab_m["card_numbers"]) \
		and (laps < 3 or int(lab_m.sounds.get("kart_lap", 0)) == 1) and int(lab_m.sounds.get("kart_final", 0)) == 1 \
		and int(lab_m.sounds.get("kart_finish", 0)) == 1
	lab_report()


## Drift test: gas up Elm St, drift right, let go, measure the boost.
func _lab_drift(me: Dictionary) -> void:
	var v = me.kart
	var t := _klab_t - 3.6   # after the countdown
	var steer := 0.0
	var b := 0
	if t > 2.0 and t < 3.9:
		steer = 1.0 if t < 3.2 else 0.5
		b = 16
	elif t >= 3.9 and t < 4.9:
		steer = -0.6
	game.inputs[1] = {"m": Vector2.ZERO, "r": Vector2(steer, -1.0), "a": Vector3(0, 0, -1), "b": b}
	var spd: float = v.linear_velocity.length()
	if t > 1.5 and t < 2.0:
		lab_m["speed_before"] = spd
	if t > 2.4 and t < 3.9:
		lab_m["drifting"] = me.c.drift
		lab_m["charge"] = me.c.charge
	if t > 3.9 and t < 4.9:
		lab_m["speed_after"] = maxf(lab_m.get("speed_after", 0.0), spd)
	if t > 5.5:
		lab_m["prog"] = me.prog
		lab_m["ok"] = lab_m.get("drift_level", 0) >= 2 and lab_m.get("speed_after", 0.0) > lab_m.get("speed_before", 99.0) + 4.0
		lab_report()


## Pond jump: the host goes over the ramp with a boost, a CPU without one. The boosted kart should land on
## the far bank; the other one should get wet.
func _lab_jump(dt: float) -> void:
	if state != "race":
		return
	var jump := -1
	for k in T.shortcuts.size():
		if T.shortcuts[k].name == "jump":
			jump = k
	var sc: Dictionary = T.shortcuts[jump]
	var start: Vector2 = T.wp[sc.from] - (T.wp[sc.from] - T.wp[sc.from - 1]).normalized() * 18.0
	if not _ilab.has("go"):
		_ilab["go"] = true
		for k in 2:
			var r: Dictionary = racers[k]
			var f: Vector2 = ((sc.pts[0] as Vector2) - start).normalized()
			var at := start + Vector2(-f.y, f.x) * (k * 2.0 - 1.0) * 1.5 - f * (k * 8.0)   # one behind the other: no bumping
			reset_prop(r.kart, T.g3(at, 0.9))
			r.kart.global_transform = Transform3D(Basis(Vector3.UP, T.yaw_of(f)), T.g3(at, 0.9))
			r.route = [start] + sc.pts + [T.wp[sc.to], T.wp[sc.to + 1]]
			r.narrow = []
			for q in r.route.size():
				r.narrow.append(true)
			r.route_i = 0
			r["lab_t"] = 0.0
		lab_m["boosted_fell"] = 0
		lab_m["plain_fell"] = 0
	var top: Vector2 = sc.pts[1]
	for k in 2:
		var r: Dictionary = racers[k]
		if r.get("lab_done", false):
			continue
		r.lab_t += dt
		var pos := Vector2(r.kart.global_position.x, r.kart.global_position.z)
		# override the bot's own shortcut decisions: stay on the jump line
		_bot_drive(r, dt)
		r.route_i = clampi(r.route_i, 0, r.route.size() - 2)
		if k == 0 and pos.distance_to(top) < 14.0 and not r.has("boosted"):
			r["boosted"] = true
			_give_boost(r, 1.6, COUPON_POW)
		if r.respawns > 0:
			lab_m["boosted_fell" if k == 0 else "plain_fell"] = 1
			r["lab_done"] = true
		elif (pos - top).dot(JUMP_DIR_LAB) > 22.0 and r.kart.global_position.y > T.fall_y + 0.3:
			lab_m["boosted_land" if k == 0 else "plain_land"] = snappedf((pos - top).dot(JUMP_DIR_LAB), 0.1)
			r["lab_done"] = true
		elif r.lab_t > 12.0:
			lab_m["timeout_%d" % k] = snappedf(pos.distance_to(top), 0.1)
			r["lab_done"] = true
	if racers[0].get("lab_done", false) and racers[1].get("lab_done", false):
		lab_m["ok"] = lab_m.boosted_fell == 0 and lab_m.has("boosted_land") and lab_m.plain_fell == 1
		lab_report()


const JUMP_DIR_LAB := Vector2(-0.22, 0.975)


## Items: park a target kart, hand the host each item in turn, check it does its thing.
const ITEM_TESTS := [["pie", "ahead"], ["cart", "ahead"], ["blower", "ahead"], ["horn", "beside"], ["hoa", "ahead"],
	["sprinkler", "behind"], ["gnome", "behind"], ["lemonade", "behind"], ["decoy", "behind"], ["floatie", "shield"],
	["coupon", "self"], ["jet", "self"]]


func _lab_items(dt: float) -> void:
	if state != "race":
		return
	var me: Dictionary = by_pid[1]
	var tgt: Dictionary = racers[1]
	var spare: Dictionary = racers[2]
	if not _ilab.has("i"):
		_ilab = {"i": -1, "t": 99.0, "res": {}}
	_ilab.t += dt
	spare["lab_mv"] = Vector2.ZERO
	spare.kart.global_transform = Transform3D(Basis(), Vector3(30, 0.9, -40))   # out of the way
	if _ilab.t > 3.0:
		# score the last test
		if _ilab.i >= 0:
			var it: String = ITEM_TESTS[_ilab.i][0]
			var ok := false
			match it:
				"coupon", "jet":
					ok = _ilab.get("max_v", 0.0) > BASE_SPEED * 1.3
				"floatie":
					ok = lab_m.get("shield_pops", 0) > int(_ilab.get("pops0", 0))
				"hoa":
					ok = lab_m.get("hoa_fined", 0) > int(_ilab.get("fined0", 0))
				"lemonade":
					ok = lab_m.get("slips", 0) > int(_ilab.get("slips0", 0))
				_:
					ok = tgt.spun > int(_ilab.get("spun0", 0))
			_ilab.res[it] = ok
		_ilab.i += 1
		_ilab.t = 0.0
		_ilab.max_v = 0.0
		if _ilab.i >= ITEM_TESTS.size():
			lab_m["items"] = _ilab.res
			var all_ok := true
			for k in _ilab.res:
				all_ok = all_ok and _ilab.res[k]
			lab_m["ok"] = all_ok
			lab_report()
			return
		# set up the next one: clear the junk from the last test, host parked on Elm St facing north, target placed
		for lst in [traps, gnomes, slicks, decoys, pies, carts]:
			for t in lst:
				if is_instance_valid(t[0]):
					game.despawn(t[0].eid)
			lst.clear()
		# (and loose junk a kart knocked into the lane: a trash can there eats the next pie)
		for e in game.entities.values():
			if is_instance_valid(e) and not e.has_meta("is_vehicle") and not e.has_meta("is_player") and not boxes.any(func(bx): return bx[0] == e):
				var ep: Vector3 = e.global_position
				if absf(ep.x) < 4.0 and ep.z > -30.0 and ep.z < 12.0:
					game.despawn(e.eid)
		var kind: String = ITEM_TESTS[_ilab.i][1]
		_place(me, Vector2(0, -10))
		match kind:
			"ahead":
				_place(tgt, Vector2(0, -24))
			"beside":
				_place(tgt, Vector2(3, -12))
			"behind":
				_place(tgt, Vector2(0, 8))
			"shield":
				_place(tgt, Vector2(0, -24))
			"self":
				_place(tgt, Vector2(30, -40))
		for k in [me, tgt]:
			k.spin_t = 0.0
			k.slick_t = 0.0
			k.fined_t = 0.0
			k.jet_t = 0.0
			k.kart.locked = false
		# (2026-12-05: two karts grab an item box off the start line, and a CPU kart's autopilot uses what it
		# rolled: the target's own pie / horn / HOA letter / floatie went off mid-test now and then, and the
		# floatie or gnome test failed ~1 run in 5. Nobody holds anything the test didn't hand out.)
		for k in [me, tgt, spare]:
			k.item = ""
			k.roll_t = 0.0
			k.shield_t = 0.0
		tgt.rank = 0
		me.rank = 1
		_ilab["spun0"] = tgt.spun
		_ilab["pops0"] = lab_m.get("shield_pops", 0)
		_ilab["fined0"] = lab_m.get("hoa_fined", 0)
		_ilab["slips0"] = lab_m.get("slips", 0)
		_ilab["used"] = false
		if kind == "shield":
			tgt.item = "floatie"
			_use_item(tgt)
	var it: String = ITEM_TESTS[_ilab.i][0]
	var kind: String = ITEM_TESTS[_ilab.i][1]
	# drive: the host sits still unless it's a speed item; behind-targets drive north over the trap
	me["lab_mv"] = Vector2(0, -1) if kind == "self" else Vector2.ZERO
	tgt["lab_mv"] = Vector2(0, -1) if kind == "behind" else Vector2.ZERO
	spare.stuck_t = 0.0
	_bot_drive(me, dt)
	if not _ilab.used and _ilab.t > 0.3:
		_ilab.used = true
		me.item = "pie" if kind == "shield" else it
		me.rank = 1
		tgt.rank = 0
		_use_item(me)
	_ilab.max_v = maxf(_ilab.max_v, me.kart.linear_velocity.length())


func _place(r: Dictionary, at: Vector2) -> void:
	reset_prop(r.kart, T.g3(at, 0.9))
	r.kart.global_transform = Transform3D(Basis(), T.g3(at, 0.9))
	r.kart.linear_velocity = Vector3.ZERO
	r.stuck_t = 0.0


func _lab_finish(order: Array) -> void:
	var fin := 0
	var times: Array = []
	var best := 1e9
	for r in order:
		if r.fin:
			fin += 1
			times.append(snappedf(r.fin_t, 0.1))
		if r.best_lap > 0.0:
			best = minf(best, r.best_lap)
	lab_m["track"] = track_id
	lab_m["racers"] = order.size()
	lab_m["finished"] = fin
	lab_m["times"] = times
	lab_m["best_lap"] = best
	lab_m["lap_len"] = T.lap_len
	lab_m["race_t"] = race_t
	if track_lab():
		var sc_t: Array = []
		var main_t: Array = []
		for r in racers:
			if r.lap_times.is_empty():
				continue
			(sc_t if r.lab_sc else main_t).append(r.lap_times[0])
		lab_m["lap_shortcuts"] = sc_t
		lab_m["lap_main"] = main_t
		lab_m["ok"] = fin == order.size() and int(lab_m.get("unstuck", 0)) <= 4
	var host = by_pid.get(1)
	if host != null:
		lab_m["host_place"] = host.rank + 1
		lab_m["host_max_v"] = host.max_v
	lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Racers: kart and all back on the road at the last checkpoint (the same reset as falling off,
## minus nothing: it counts as a respawn). Not racing: the start grid.
func unstuck_point(p) -> Vector3:
	var r = by_pid.get(p.peer_id)
	if r != null and r.kart != null and is_instance_valid(r.kart):
		return r.kart.global_position   # (the real spot is worked out by _respawn)
	return T.grid_pos(0) + Vector3.UP


func unstuck_allowed(p) -> String:
	var r = by_pid.get(p.peer_id)
	if r == null:
		return ""
	if state != "race":
		return "Wait for the green light." if state != "done" else ""
	if r.fin:
		return "You've finished: enjoy the view!"
	if r.spin_t > 0.0:
		return "Wait until you stop spinning."
	return ""


func unstuck(p, at: Vector3) -> void:
	var r = by_pid.get(p.peer_id)
	if r != null and r.kart != null and is_instance_valid(r.kart) and state == "race":
		_respawn(r, false)
		if p.vehicle != r.kart:
			r.kart.enter(p)
	else:
		respawn(p, at)


func debug_summary(p) -> String:
	var r = by_pid.get(p.peer_id)
	if r == null:
		return "state %s, not racing" % state
	return "state %s, lap %d, next cp %d, last cp %d, progress %.1f, surface %s, respawns %d" % [state, int(r.laps), int(r.next_cp), int(r.last_cp), float(r.prog), str(r.surface), int(r.respawns)]


# ------------------------------------------------------------------ lab kart_procgen: the seeded box rows
## 200 box seeds x the three tracks through track.gd gen_rows() + check_rows(), each twice (determinism). Nothing
## is built. Fails on non-determinism, an accepted layout failing the validator, seed 0 not being the classic
## rows, or fallbacks over 10 %.
func _lab_procgen() -> void:
	var n_seeds := 200
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--seeds="):
			n_seeds = int(str(a).substr(8))
	var t0 := Time.get_ticks_usec()
	var out := {}
	var fails: Array = []
	for id in TRACK_IDS:
		var tr = TRACKS[id].new()
		tr.setup(self)
		var classic: Array = tr.box_rows.duplicate(true)
		tr.apply_rows(0)
		if tr.box_rows != classic or not tr.curb_flip.is_empty():
			fails.append("%s: seed 0 isn't the classic rows" % id)
		var falls := 0
		var rerolls := 0
		var nondet := 0
		var bad := 0
		var seen := {}
		var used := {}
		var pats := {}
		var flips := 0
		var why := {}
		var classic_why: String = tr.check_rows(classic.map(func(r): return r + ["full", 0]), [])
		if OS.get_cmdline_user_args().has("--show"):   # (finding a seed to look at)
			for s in range(1, 11):
				print("SHOW %s seed %d: %s" % [id, s, str(tr.gen_rows(s).rows)])
		for s in range(1, n_seeds + 1):
			var g1: Dictionary = tr.gen_rows(s)
			var g2: Dictionary = tr.gen_rows(s)
			rerolls += int(g1.tries) - 1
			if bool(g1.fallback):
				falls += 1
				why[str(g1.why)] = int(why.get(str(g1.why), 0)) + 1
				continue
			var h := Seeded.layout_hash([g1.rows, g1.flip])
			if h != Seeded.layout_hash([g2.rows, g2.flip]):
				nondet += 1
			seen[h] = true
			if tr.check_rows(g1.rows, g1.flip) != "":
				bad += 1
			for row in g1.rows:
				var key := "%d-%d" % [row[0], row[1]]
				used[key] = int(used.get(key, 0)) + 1
				pats[row[3]] = int(pats.get(row[3], 0)) + 1
			for f in g1.flip:
				flips += 1 if f else 0
		out[id] = {"fallbacks": falls, "fallback_why": why, "rerolls": rerolls, "nondeterministic": nondet, "failed_validator": bad,
			"distinct": seen.size(), "rows_used": used, "patterns": pats, "cans_flipped_share": float(flips) / maxf((n_seeds - falls) * tr.curb_props.size(), 1.0),
			"candidates": tr.row_cands.size(), "classic_rows_vs_validator": classic_why if classic_why != "" else "pass"}
		var arrows: String = tr.check_pad_arrows()   # (owner 2026-12-05: the boost chevrons pointed backwards)
		out[id]["pads"] = tr.pads.size()
		out[id]["pad_arrows"] = arrows if arrows != "" else "pass"
		if arrows != "":
			fails.append("%s: %s" % [id, arrows])
		if tr.pads.is_empty():
			fails.append("%s: no boost pads" % id)
		for sc in tr.shortcuts:   # (a checkpoint a shortcut skips can never be passed: the lap stops counting)
			for ci in tr.cps:
				if int(ci) > int(sc.from) and int(ci) < int(sc.to):
					fails.append("%s: checkpoint %d is inside shortcut %s" % [id, ci, sc.name])
		if nondet > 0:
			fails.append("%s: %d layouts differ between two runs" % [id, nondet])
		if bad > 0:
			fails.append("%s: %d accepted layouts fail the validator" % [id, bad])
		if falls > n_seeds / 10:
			fails.append("%s: %d of %d seeds fell back to classic" % [id, falls, n_seeds])
	lab_m = {"seeds": n_seeds, "tracks": out, "ms_per_seed": (Time.get_ticks_usec() - t0) / 1000.0 / n_seeds}
	if not fails.is_empty():
		lab_m["FAIL"] = "; ".join(PackedStringArray(fails))
	lab_report()
