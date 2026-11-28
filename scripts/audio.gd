extends Node
## Sound for SmuckoDome. Lives at /root/Main/Audio on players' machines (never on headless servers).
## Sounds are plain OGG files in res://audio/<event>/ (any number of variants; one is picked at random
## with a little pitch wobble). They're loaded from raw bytes at runtime, so new sounds ship inside
## content.pck updates without a new .exe.
##
##   Audio.at("boom", pos, 1.5)     3D one-shot (size scales volume)
##   Audio.ui("click")              2D one-shot (interface)
##   Audio.impact(pos, dv, mass)    physics bump, picks soft/hard and volume from how hard it hit
##
## Buses: SFX, UI, Music; volumes live in user://settings.cfg [audio].

const ROOT := "res://audio"
const POOL_3D := 24
const POOL_2D := 8
const CFG := "user://settings.cfg"
const GAPS := {"fire": 0.35, "steam": 0.35, "splash": 0.15, "tape": 0.1, "poof": 0.08, "jump": 0.1}

static var i: Node = null   # the instance (null on headless / before Main is ready)

var _bank := {}        # event -> Array[AudioStream] (lazy)
var _p3: Array = []
var _p2: Array = []
var _n3 := 0
var _n2 := 0
var _music: AudioStreamPlayer
var _music_name := ""
var _last := {}        # event -> time last played (rate limit)
var _test_muted := false
var volumes := {"Master": 0.7, "SFX": 0.7, "UI": 0.55, "Music": 0.35}


func _ready() -> void:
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
	for n in POOL_2D:
		var p := AudioStreamPlayer.new()
		p.bus = "UI"
		add_child(p)
		_p2.append(p)
	_music = AudioStreamPlayer.new()
	_music.bus = "Music"
	add_child(_music)


func _exit_tree() -> void:
	if i == self:
		i = null


# ------------------------------------------------------------------ static API (safe to call anywhere)

static func at(event: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	if i != null:
		i._play3(event, pos, size, pitch)


static func ui(event: String, vol := 1.0) -> void:
	if i != null:
		i._play2(event, vol)


static func impact(pos: Vector3, dv: float, mass := 10.0) -> void:
	if i == null or dv < 3.0:
		return
	var heavy := mass >= 25.0
	var event := "impact_heavy" if heavy and dv > 5.0 else ("impact_light" if mass < 6.0 else "impact")
	var size := clampf((dv - 3.0) / 9.0, 0.15, 1.3) * clampf(0.6 + mass / 40.0, 0.6, 1.4)
	var pitch := clampf(1.25 - mass / 120.0, 0.7, 1.3)
	i._play3(event, pos, size, pitch, 0.06)


static func music(name: String) -> void:
	if i != null:
		i._play_music(name)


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
		var path := dir.path_join(n)
		var s: AudioStream = null
		if ResourceLoader.exists(path):
			s = load(path) as AudioStream
		if s == null and FileAccess.file_exists(path):
			s = AudioStreamOggVorbis.load_from_buffer(FileAccess.get_file_as_bytes(path))
		if s != null:
			out.append(s)
	return out


func _ok_rate(event: String, gap: float) -> bool:
	var now := Time.get_ticks_msec() / 1000.0
	if now - float(_last.get(event, -10.0)) < gap:
		return false
	_last[event] = now
	return true


func _play3(event: String, pos: Vector3, size: float, pitch: float, gap := 0.03) -> void:
	var s: Array = _streams(event)
	if s.is_empty() or not _ok_rate(event, maxf(gap, GAPS.get(event, 0.0))):
		return
	var p: AudioStreamPlayer3D = _p3[_n3]
	_n3 = (_n3 + 1) % _p3.size()
	p.stream = s[randi() % s.size()]
	p.global_position = pos
	p.volume_db = linear_to_db(clampf(size, 0.05, 2.0)) - 2.0
	p.pitch_scale = pitch * randf_range(0.92, 1.08)
	p.play()


func _play2(event: String, vol: float) -> void:
	var s: Array = _streams(event)
	if s.is_empty() or not _ok_rate(event, 0.04):
		return
	var p: AudioStreamPlayer = _p2[_n2]
	_n2 = (_n2 + 1) % _p2.size()
	p.stream = s[randi() % s.size()]
	p.volume_db = linear_to_db(clampf(vol, 0.05, 2.0))
	p.pitch_scale = randf_range(0.97, 1.03)
	p.play()


func _play_music(name: String) -> void:
	if name == _music_name and _music.playing:
		return
	_music_name = name
	var s: Array = _streams("music_" + name) if name != "" else []
	if s.is_empty():
		_music.stop()
		return
	var st: AudioStream = s[randi() % s.size()]
	if st is AudioStreamOggVorbis:
		(st as AudioStreamOggVorbis).loop = true
	_music.stream = st
	_music.play()
