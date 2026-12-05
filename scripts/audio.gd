extends Node
## Sound for SmuckoDome. Lives at /root/Main/Audio on players' machines (never on headless servers).
## Sounds are plain OGG files in res://audio/<event>/ (any number of variants; one is picked at random
## with a little pitch wobble). They're loaded from raw bytes at runtime, so new sounds ship inside
## content.pck updates without a new .exe.
##
##   Audio.at("boom", pos, 1.5)     3D one-shot (size scales volume)
##   Audio.ui("click")              2D one-shot (interface)
##   Audio.impact(pos, dv, mass)    physics bump, picks soft/hard and volume from how hard it hit
##   Audio.music("racing")          music set (scripts/music.gd: which set where); "" stops it at once
##
## Buses: SFX, UI, Music; volumes live in user://settings.cfg [audio].

const ROOT := "res://audio"
const POOL_3D := 24
const POOL_2D := 8
const CFG := "user://settings.cfg"
const Music = preload("res://scripts/music.gd")
const GAPS := {"fire": 0.35, "steam": 0.35, "splash": 0.15, "tape": 0.1, "poof": 0.08, "jump": 0.1,
	"dl_groan": 0.3, "dl_shuffle": 0.12, "dl_zdeath": 0.05, "dl_spawn": 0.15, "lw_wall_hit": 0.07, "lw_wall_crack": 0.1,
	"lw_toy_pop": 0.05, "lw_flight": 0.08, "lw_toy_shot": 0.05, "cs_card_deal": 0.05, "cs_chips": 0.06,
	"ltw_water": 0.07, "ltw_impact": 0.07, "ltw_fire": 0.1, "ltw_zap": 0.08, "ltw_toxic": 0.09, "ltw_hit": 0.06,
	"ltw_splash": 0.12, "ltw_chain": 0.12, "ltw_stun": 0.15, "ltw_chill": 0.1, "ltw_boing": 0.15, "ltw_pop": 0.05,
	"ltw_gold": 0.06, "ltw_leak": 0.8, "ltw_flamingo": 0.25, "molotov": 0.08,
	"pnt_reload": 0.1, "pnt_hit": 0.04, "fil_land": 0.06, "fil_climb": 0.07, "fil_mantle": 0.08, "fil_sizzle": 0.1}
## Voice caps: at most this many copies of one event sound at once (big fights and busy Tower Wars yards stay
## readable, not a wall of noise); events not listed get VOICES. GROUP_CAP caps every event starting with the
## prefix together. A 3D sound further than the players' max_distance from the camera is skipped, so far-off
## fights don't steal voices from the one you're in.
const VOICES := 5
const CAPS := {"dl_groan": 3, "dl_shuffle": 2, "dl_zdeath": 3, "dl_smg": 4, "lw_toy_shot": 3, "lw_toy_pop": 3, "lw_flight": 3,
	"lw_wall_hit": 3, "lw_tower_charge": 2, "lw_ult": 2, "cs_roulette": 1,
	"ltw_water": 3, "ltw_impact": 3, "ltw_fire": 2, "ltw_zap": 2, "ltw_toxic": 2, "ltw_hit": 2,
	"ltw_splash": 2, "ltw_chain": 2, "ltw_stun": 2, "ltw_chill": 2, "ltw_boing": 2, "ltw_pop": 3, "molotov": 3, "whoosh": 3,
	"veh_crash_cart": 3, "veh_crash_metal": 3,
	"pnt_marker": 4, "pnt_slugger": 3, "pnt_splatter": 3, "pnt_reload": 2, "pnt_reload_done": 2,
	"fil_land": 3, "fil_climb": 3, "fil_mantle": 2, "fil_sizzle": 2, "fil_hatch": 3, "fil_surge": 1, "fil_roof": 2}
const GROUP_CAP := {"ltw_": 9, "veh_": 6, "st_vo_": 3, "pnt_": 8, "fil_": 7}   # (st_vo_: SENTAI's heroes shouting from where they stand)
## Voices (prefixes) keep their pitch: a little wobble, not the 8% that makes a person sound like someone else.
const STEADY := ["st_vo_"]

static var i: Node = null   # the instance (null on headless / before Main is ready)
static var requested := ""  # the last music set asked for (kept on headless too, for labs)
static var tally := {}      # labs: event -> how many times it was asked for (counted on headless too)
static var tallying := false

var _bank := {}        # event -> Array[AudioStream] (lazy)
var _p3: Array = []
var _p2: Array = []
var _n3 := 0
var _ev3: Array = []   # the event each 3D player last played (voice caps)
var _n2 := 0
var _mp: Array = []         # two music players, crossfaded
var _mcur := 0              # the one playing now
var _mtw: Array = [null, null]
var _music_name := ""       # the set playing ("" = none)
var _mfrom := 0.0           # where the current track started (s; Music.RANDOM_START sets)
var _mtracks: Array = []
var _morder: Array = []
var _mlast := -1
var _mlast_by := {}         # set -> its last track
var _mleft := 0.0           # s until this track fades out (INF: loop forever)
var _mgap := -1.0           # >= 0: quiet before the next track
var _mrng := RandomNumberGenerator.new()
var _last := {}        # event -> time last played (rate limit)
var _test_muted := false
var volumes := {"Master": 0.7, "SFX": 0.7, "UI": 0.55, "Music": 0.35}


func _ready() -> void:
	tallying = Array(OS.get_cmdline_user_args()).any(func(x): return str(x).begins_with("--lab"))
	if OS.get_cmdline_user_args().has("--lab=music_pick"):
		var lab: Node = load("res://scripts/music_lab.gd").new()   # (runs headless too)
		lab.name = "MusicLab"
		add_child(lab)
	if DisplayServer.get_name() == "headless":
		return
	i = self
	process_mode = Node.PROCESS_MODE_ALWAYS
	for bus in ["SFX", "UI", "Music"]:
		if AudioServer.get_bus_index(bus) < 0:
			AudioServer.add_bus()
			var idx := AudioServer.bus_count - 1
			AudioServer.set_bus_name(idx, bus)
			AudioServer.set_bus_send(idx, "Master")
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	for bus in volumes:
		volumes[bus] = float(cfg.get_value("audio", bus, volumes[bus]))
		_apply(bus)
	# Test and screenshot runs (opened by tools, not people) stay silent.
	var args := Array(OS.get_cmdline_user_args())
	if args.has("--mute") or args.has("--bot") or args.any(func(x): return str(x).begins_with("--screenshot") or str(x).begins_with("--menu-test") or str(x).begins_with("--lab")):
		AudioServer.set_bus_mute(0, true)
		_test_muted = true
	for n in POOL_3D:
		var p := AudioStreamPlayer3D.new()
		p.bus = "SFX"
		p.unit_size = 6.0
		p.max_distance = 70.0
		p.attenuation_model = AudioStreamPlayer3D.ATTENUATION_INVERSE_DISTANCE
		add_child(p)
		_p3.append(p)
		_ev3.append("")
	for n in POOL_2D:
		var p := AudioStreamPlayer.new()
		p.bus = "UI"
		add_child(p)
		_p2.append(p)
	make_music_players()


## (also used by the music_pick lab on a headless copy)
func make_music_players() -> void:
	for n in 2:
		var mp := AudioStreamPlayer.new()
		mp.bus = "Music"
		add_child(mp)
		_mp.append(mp)
	_mrng.randomize()


func _exit_tree() -> void:
	if i == self:
		i = null
	if tallying and OS.has_environment("LAB_SFX"):   # (LAB_SFX=1 ./lab.sh x: which sounds a lab asked for)
		print("LAB_SFX %s" % JSON.stringify(tally))


# ------------------------------------------------------------------ static API (safe to call anywhere)

static func at(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	if tallying:
		tally[event] = int(tally.get(event, 0)) + 1
	if i != null:
		i._play3(event, pos, size, pitch)


static func ui(event: String, vol := 1.0) -> void:
	if tallying:
		tally[event] = int(tally.get(event, 0)) + 1
	if i != null:
		i._play2(event, vol)


## Is pos within d metres of the camera? (busy per-shot sounds skip far yards before using a voice;
## true on headless so labs still count them)
static func near(pos: Vector3, d: float) -> bool:
	if i == null:
		return true
	var cam := i.get_viewport().get_camera_3d()
	return cam == null or cam.global_position.distance_squared_to(pos) < d * d


## A looping 3D player on parent for an event's first sound (engines, hoses, fuses); null without audio.
## The caller sets volume_db / pitch_scale each frame and frees it with the parent.
static func loop_player(parent: Node, event: String, vol_db := -80.0) -> AudioStreamPlayer3D:
	if i == null:
		return null
	var s: Array = i._streams(event)
	if s.is_empty():
		return null
	var st: AudioStream = s[0]
	if st is AudioStreamOggVorbis:
		(st as AudioStreamOggVorbis).loop = true
	var p := AudioStreamPlayer3D.new()
	p.stream = st
	p.bus = "SFX"
	p.unit_size = 6.0
	p.max_distance = 55.0
	p.volume_db = vol_db
	parent.add_child(p)
	p.play(randf() * maxf(0.0, st.get_length() - 0.05))
	return p


static func impact(pos: Vector3, dv: float, mass := 10.0) -> void:
	if i == null or dv < 3.0:
		return
	var heavy := mass >= 25.0
	var event := "impact_heavy" if heavy and dv > 5.0 else ("impact_light" if mass < 6.0 else "impact")
	var size := clampf((dv - 3.0) / 9.0, 0.15, 1.3) * clampf(0.6 + mass / 40.0, 0.6, 1.4)
	var pitch := clampf(1.25 - mass / 120.0, 0.7, 1.3)
	i._play3(event, pos, size, pitch, 0.06)


static func music(name: String) -> void:
	requested = Music.canon(name)
	if i != null:
		i._play_music(requested)


static func set_volume(bus: String, v: float) -> void:
	if i == null:
		return
	i.volumes[bus] = clampf(v, 0.0, 1.0)
	i._apply(bus)
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	cfg.set_value("audio", bus, i.volumes[bus])
	cfg.save(CFG)


static func get_volume(bus: String) -> float:
	return i.volumes.get(bus, 0.0) if i != null else 0.0


# ------------------------------------------------------------------ internals

func _apply(bus: String) -> void:
	if bus == "Master" and AudioServer.is_bus_mute(0) and _test_muted:
		return
	var idx := AudioServer.get_bus_index(bus)
	if idx >= 0:
		var v: float = volumes[bus]
		AudioServer.set_bus_mute(idx, v <= 0.001)
		AudioServer.set_bus_volume_db(idx, linear_to_db(maxf(v, 0.001)))


func _streams(event: String) -> Array:
	if _bank.has(event):
		return _bank[event]
	_bank[event] = load_event(event)
	return _bank[event]


## Sounds for one event. In an exported game the folder lists "x.ogg.import" (built in, imported)
## and/or "x.ogg" (raw, e.g. added later by a content update), so try both ways.
static func load_event(event: String) -> Array:
	var out: Array = []
	var dir := ROOT.path_join(event)
	var d := DirAccess.open(dir)
	if d == null:
		return out
	var names := {}
	for f in d.get_files():
		var n := f.trim_suffix(".import").trim_suffix(".remap")
		if n.ends_with(".ogg"):
			names[n] = true
	for n in names:
		var s := load_file(dir.path_join(n))
		if s != null:
			out.append(s)
	return out


## One .ogg: imported (built in) or raw (added later by a content update).
static func load_file(path: String) -> AudioStream:
	var s: AudioStream = null
	if ResourceLoader.exists(path):
		s = load(path) as AudioStream
	if s == null and FileAccess.file_exists(path):
		s = AudioStreamOggVorbis.load_from_buffer(FileAccess.get_file_as_bytes(path))
	return s


## A music set's tracks (audio/music.txt), loaded once.
func music_streams(set_name: String) -> Array:
	var key := "music:" + set_name
	if not _bank.has(key):
		var out: Array = []
		for path in Music.tracks(set_name):
			var s := load_file(path)
			if s != null:
				out.append(s)
		_bank[key] = out
	return _bank[key]


func _ok_rate(event: String, gap: float) -> bool:
	var now := Time.get_ticks_msec() / 1000.0
	if now - float(_last.get(event, -10.0)) < gap:
		return false
	_last[event] = now
	return true


## Under its voice cap (and its group's)? Counts the 3D players still playing that event.
func _voice_ok(event: String) -> bool:
	var cap := int(CAPS.get(event, VOICES))
	var pre := ""
	for g in GROUP_CAP:
		if event.begins_with(g):
			pre = g
	if cap <= 0 and pre == "":
		return true
	var same := 0
	var grp := 0
	for k in _p3.size():
		if not (_p3[k] as AudioStreamPlayer3D).playing:
			continue
		var e: String = _ev3[k]
		if e == event:
			same += 1
		if pre != "" and e.begins_with(pre):
			grp += 1
	return (cap <= 0 or same < cap) and (pre == "" or grp < int(GROUP_CAP[pre]))


func _play3(event: String, pos: Vector3, size: float, pitch: float, gap := 0.03) -> void:
	var s: Array = _streams(event)
	if s.is_empty() or _too_far(pos) or not _voice_ok(event) or not _ok_rate(event, maxf(gap, GAPS.get(event, 0.0))):
		return
	# Take a free player if there is one (busy events must not cut off a sound still ringing).
	var k := _n3
	for j in _p3.size():
		var c := (_n3 + j) % _p3.size()
		if not (_p3[c] as AudioStreamPlayer3D).playing:
			k = c
			break
	var p: AudioStreamPlayer3D = _p3[k]
	_ev3[k] = event
	_n3 = (k + 1) % _p3.size()
	p.stream = s[randi() % s.size()]
	p.global_position = pos
	p.volume_db = linear_to_db(clampf(size, 0.05, 2.0)) - 2.0
	var wob := 0.08
	for pre in STEADY:
		if event.begins_with(pre):
			wob = 0.015
	p.pitch_scale = pitch * randf_range(1.0 - wob, 1.0 + wob)
	p.play()


func _too_far(pos: Vector3) -> bool:
	var cam := get_viewport().get_camera_3d() if is_inside_tree() else null
	return cam != null and cam.global_position.distance_to(pos) > 72.0


func _play2(event: String, vol: float) -> void:
	var s: Array = _streams(event)
	if s.is_empty() or not _ok_rate(event, maxf(0.04, GAPS.get(event, 0.0))):
		return
	var p: AudioStreamPlayer = _p2[_n2]
	_n2 = (_n2 + 1) % _p2.size()
	p.stream = s[randi() % s.size()]
	p.volume_db = linear_to_db(clampf(vol, 0.05, 2.0))
	p.pitch_scale = randf_range(0.97, 1.03)
	p.play()


func _play_music(name: String) -> void:
	if name == _music_name:   # (the casino asks every frame; music_step moves the playlist on)
		return
	if _music_name != "":
		_mlast_by[_music_name] = _mlast
	_music_name = name
	_mgap = -1.0
	_mlast = int(_mlast_by.get(name, -1))   # back from the casino: not the same yard track again
	_morder.clear()
	_mtracks = music_streams(name) if name != "" else []
	if _mtracks.is_empty():
		for k in 2:
			_fade(k, -80.0, 0.0)   # "" stops at once (Lawn Chairs: the music stopping is the game)
		return
	_next_track(0.6 if name == "results" else Music.FADE)


func _next_track(fade: float) -> void:
	if _morder.is_empty():
		_morder = Music.shuffle(_mtracks.size(), _mlast, _mrng)
	var idx: int = _morder.pop_front()
	_mlast = idx
	var st: AudioStream = _mtracks[idx]
	var one_shot := _music_name == "results"
	var length := st.get_length()
	if st is AudioStreamOggVorbis:
		(st as AudioStreamOggVorbis).loop = not one_shot and (_mtracks.size() == 1 or length < Music.LOOP_LEN)
	if one_shot:
		_mleft = INF
	elif _mtracks.size() == 1:
		_mleft = INF
	else:
		_mleft = Music.play_time(length)
	_fade(_mcur, -80.0, fade)
	_mcur = 1 - _mcur
	var p: AudioStreamPlayer = _mp[_mcur]
	p.stream = st
	p.volume_db = -30.0 if fade > 0.0 else 0.0
	_mfrom = _mrng.randf_range(0.0, length - 15.0) if Music.RANDOM_START.has(_music_name) and length > 30.0 else 0.0
	p.play(_mfrom)
	_fade(_mcur, 0.0, fade)


## Move the music set that's playing on to its next track now (the casino's jukebox).
static func skip_track() -> void:
	if i != null and i._music_name != "" and not i._mtracks.is_empty() and not i._mp.is_empty():
		i._next_track(1.2)


## Fade one music player to db over t s (stops it when it reaches silence).
func _fade(k: int, db: float, t: float) -> void:
	if _mtw[k] != null:
		(_mtw[k] as Tween).kill()
		_mtw[k] = null
	var p: AudioStreamPlayer = _mp[k]
	if t <= 0.0:
		p.volume_db = db
		if db <= -79.0:
			p.stop()
		return
	if not p.playing:
		return
	var tw := create_tween()
	tw.tween_property(p, "volume_db", db, t).set_trans(Tween.TRANS_SINE)
	if db <= -79.0:
		tw.tween_callback(p.stop)
	_mtw[k] = tw


func _process(dt: float) -> void:
	music_step(dt)


func music_step(dt: float) -> void:
	if _music_name == "" or _mtracks.is_empty() or _mp.is_empty():
		return
	if _mgap >= 0.0:
		_mgap -= dt
		if _mgap < 0.0:
			_next_track(Music.FADE)
		return
	if _mleft == INF:
		return
	_mleft -= dt
	var gap: float = Music.GAP.get(_music_name, 0.0)
	if _mleft <= Music.FADE or not _mp[_mcur].playing:
		if gap > 0.0:
			_fade(_mcur, -80.0, Music.FADE)
			_mgap = gap + Music.FADE
		else:
			_next_track(Music.FADE)
