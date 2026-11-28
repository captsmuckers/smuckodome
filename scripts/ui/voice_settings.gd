extends VBoxContainer
## Settings > Voice: voice chat (push to talk / open mic / off), who hears you, open-mic
## sensitivity with a live level meter, microphone, mic + voice volume, text chat on/off.
## Saved in user://settings.cfg [voice] (scripts/voice.gd pref / set_pref).

const UI = preload("res://scripts/ui/theme.gd")
const Controls = preload("res://scripts/controls.gd")
const VoicePrefs = preload("res://scripts/voice.gd")
const MicScript = preload("res://scripts/mic.gd")

var settings                 # scripts/ui/settings.gd (for its row helpers)
var _meter: ProgressBar
var _mark: ColorRect
var _own_mic: Node = null    # a mic just for the meter when you're not in a game


func _ready() -> void:
	add_theme_constant_override("separation", 10)
	var g: GridContainer = settings._grid()
	add_child(g)
	var ptt := Controls.text_for("voice_ptt")
	settings._option(g, "Voice chat", [["ptt", "Push to talk (hold %s)" % ptt], ["open", "Open mic"], ["off", "Off"]],
		str(VoicePrefs.pref("input")), func(v): VoicePrefs.set_pref("input", v))
	settings._option(g, "Who hears you", [["proximity", "People near you (3D, ~%d m)" % int(VoicePrefs.RANGE)],
		["team", "Your team only (team games)"], ["both", "Your team + people near you"]],
		str(VoicePrefs.pref("mode")), func(v): VoicePrefs.set_pref("mode", v))
	var devs: Array = []
	for d in AudioServer.get_input_device_list():
		devs.append([str(d), "System default" if d == "Default" else str(d)])
	settings._option(g, "Microphone", devs, str(VoicePrefs.pref("device")), func(v):
		VoicePrefs.set_pref("device", v)
		if _own_mic != null:
			_own_mic.set_device(v))
	_slider(g, "Mic volume", 0.0, 2.0, float(VoicePrefs.pref("mic_vol")), "mic_vol", func(v): return "%d%%" % int(round(v * 100)))
	_slider(g, "Open mic sensitivity", -70.0, -10.0, float(VoicePrefs.pref("threshold")), "threshold", func(v): return "%d dB" % int(v))
	settings._row_label(g, "Mic level")
	var mv := Control.new()
	mv.custom_minimum_size = Vector2(320, 22)
	g.add_child(mv)
	_meter = ProgressBar.new()
	_meter.show_percentage = false
	_meter.min_value = -70.0
	_meter.max_value = -10.0
	_meter.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mv.add_child(_meter)
	_mark = ColorRect.new()
	_mark.color = UI.RED
	_mark.size = Vector2(3, 22)
	mv.add_child(_mark)
	_slider(g, "Voice volume (others)", 0.0, 1.0, float(VoicePrefs.pref("voice_vol")), "voice_vol", func(v): return "%d%%" % int(round(v * 100)))
	settings._check(g, "Voice effects", bool(VoicePrefs.pref("fx_on")), func(on): VoicePrefs.set_pref("fx_on", on))
	settings._check(g, "Text chat", bool(VoicePrefs.pref("chat_on")), func(on): VoicePrefs.set_pref("chat_on", on))
	var info := Label.new()
	info.text = "Keys (Controls tab): chat %s, team chat %s, push to talk %s. Tab switches All / Team while typing. Mute someone from the pause menu (%s).\nOpen mic sends when the level passes the red mark. Voice effects: games make people sound underwater, on helium, ghostly... (off = everyone as they are)." % [
		Controls.text_for("chat").get_slice(" /", 0), Controls.text_for("chat_team"), ptt, Controls.text_for("menu")]
	info.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	info.add_theme_font_size_override("font_size", 13)
	info.add_theme_color_override("font_color", UI.MUTED)
	add_child(info)


func _slider(g: Control, label: String, lo: float, hi: float, val: float, key: String, fmt: Callable) -> void:
	settings._row_label(g, label)
	var h := HBoxContainer.new()
	h.add_theme_constant_override("separation", 12)
	g.add_child(h)
	var sl := HSlider.new()
	sl.min_value = lo
	sl.max_value = hi
	sl.step = (hi - lo) / 60.0
	sl.custom_minimum_size = Vector2(300, 30)
	sl.value = val
	var pct := Label.new()
	pct.custom_minimum_size = Vector2(60, 0)
	pct.text = fmt.call(val)
	sl.value_changed.connect(func(v):
		VoicePrefs.set_pref(key, v)
		pct.text = fmt.call(v)
		if key == "mic_vol" and _own_mic != null:
			_own_mic.set_gain(v))
	h.add_child(sl)
	h.add_child(pct)


func _mic():
	var v = VoicePrefs.i
	if v != null and v.mic != null and v.mic.running():
		return v.mic
	if DisplayServer.get_name() == "headless" or str(VoicePrefs.pref("input")) == "off":
		if _own_mic != null:
			_own_mic.queue_free()
			_own_mic = null
		return null
	if _own_mic == null and is_visible_in_tree():
		_own_mic = MicScript.new()
		add_child(_own_mic)
		_own_mic.set_device(str(VoicePrefs.pref("device")))
		_own_mic.set_gain(float(VoicePrefs.pref("mic_vol")))
		_own_mic.start()
	return _own_mic


func _process(_dt: float) -> void:
	if not is_visible_in_tree():
		if _own_mic != null:
			_own_mic.queue_free()
			_own_mic = null
		return
	var m = _mic()
	var lvl := -70.0
	if m != null:
		if m == _own_mic:
			var sink := PackedFloat32Array()
			m.read(sink)
		lvl = linear_to_db(maxf(m.level, 0.0001))
	_meter.value = lerpf(_meter.value, lvl, 0.35)
	var t := float(VoicePrefs.pref("threshold"))
	_mark.position.x = (t + 70.0) / 60.0 * _meter.size.x
