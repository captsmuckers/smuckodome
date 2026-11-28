extends Node
## The microphone: an AudioStreamMicrophone playing into a muted "Mic" bus with an AudioEffectCapture
## (muted, so you never hear yourself). read() hands back 16 kHz mono samples.
## Needs audio/driver/enable_input=true (project.godot). Never made on headless servers or bots.

const VoiceCodec = preload("res://scripts/voice_codec.gd")
const BUS := "Mic"

var level := 0.0          # RMS of the last read (0..1), for meters / open mic
var _cap: AudioEffectCapture
var _player: AudioStreamPlayer
var _rs = null
var _gain := 1.0


static func bus_index() -> int:
	var idx := AudioServer.get_bus_index(BUS)
	if idx < 0:
		AudioServer.add_bus()
		idx = AudioServer.bus_count - 1
		AudioServer.set_bus_name(idx, BUS)
		AudioServer.set_bus_mute(idx, true)
		AudioServer.set_bus_send(idx, "Master")
		var cap := AudioEffectCapture.new()
		cap.buffer_length = 0.5
		AudioServer.add_bus_effect(idx, cap)
	return idx


func _ready() -> void:
	# project.godot turns this on, but an older .exe started before the content pack had it; the
	# microphone playback checks the setting when it starts, so set it here too.
	if not bool(ProjectSettings.get_setting("audio/driver/enable_input", false)):
		ProjectSettings.set_setting("audio/driver/enable_input", true)
	var idx := bus_index()
	_cap = AudioServer.get_bus_effect(idx, 0) as AudioEffectCapture
	_rs = VoiceCodec.Resampler.new(AudioServer.get_mix_rate())
	_player = AudioStreamPlayer.new()
	_player.stream = AudioStreamMicrophone.new()
	_player.bus = BUS
	add_child(_player)


func set_device(dev: String) -> void:
	if dev == "" or not dev in AudioServer.get_input_device_list():
		dev = "Default"
	if AudioServer.input_device != dev:
		AudioServer.input_device = dev


func set_gain(g: float) -> void:
	_gain = g


func start() -> void:
	if not _player.playing:
		_cap.clear_buffer()
		_player.play()


func stop() -> void:
	if _player.playing:
		_player.stop()
	level = 0.0


func running() -> bool:
	return _player.playing


## Append everything captured since last time (16 kHz mono) to `out`.
func read(out: PackedFloat32Array) -> void:
	if _cap == null or not _player.playing:
		return
	var n := _cap.get_frames_available()
	if n <= 0:
		return
	var before := out.size()
	_rs.push(_cap.get_buffer(n), _gain, out)
	if out.size() > before:
		level = VoiceCodec.rms(out.slice(before))
