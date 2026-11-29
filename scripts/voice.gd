extends Node
## Voice chat. Lives at /root/Main/Game/Voice on every peer (the dedicated server only relays).
##
## Sending (players' machines): mic (scripts/mic.gd) -> 16 kHz mono -> 40 ms frames -> IMA ADPCM
## (scripts/voice_codec.gd, 323 bytes) -> server on ENet channel 2 (unreliable_ordered, apart from
## the snapshots on channel 1). Push-to-talk by default; open mic gates on a level threshold.
##
## The server relays each frame only to the peers who should hear it (relay_targets):
##   Proximity (default): anyone whose character is within RANGE metres; plays from the speaker's
##                        character in 3D and fades out with distance.
##   Team:                your teammates anywhere (flat, not positional); nobody else.
##   Both:                teammates anywhere (flat) + anyone else within RANGE (3D).
##   Team/Both only mean something in team matches; otherwise they act like Proximity.
##   Fallbacks: the lobby is proximity like any mode; on the results screen everyone hears everyone
##   (flat); a peer without a character (spectating) hears everyone flat, and a speaker without a
##   character is heard flat by other spectators only.
## Receiving: decode into an AudioStreamGenerator per speaker with a small jitter buffer.
## You never get your own voice back. Per-player mute is local (by name; Esc menu).
##
## Voice effects (R.E.P.O.-style, listener side: nothing extra on the wire). Each speaker's playback
## is routed to an effect bus (EFFECTS: helium, panic, muffled, radio, ghost, zapped; made at runtime,
## all sending to the Voice bus). The server decides who sounds like what: an explicit
## mode.voice_effect(pid, name) wins, otherwise the mode's voice_fx(pid) hook (polled 5x a second;
## mode.gd: eliminated = ghost, round_mode.gd: out of the round = ghost, games override it). The
## server sends the whole small table (reliable) when it changes and to every joiner. Explicit effects
## and range boosts end with the mode. Settings > Voice "Voice effects" off = hear everyone dry.
## Server: level(pid) = recent loudness (RMS 0..1, from the frames it relays; 0 when silent) and
## range boosts (megaphones: relayed and faded over RANGE + boost). Rooms: echo_zone() adds an Area3D
## whose reverb only the 3D voice players use (ECHO_LAYER). Speaking bob: a speaker's character
## bounces a little with the loudness of what this machine decodes (client only).

const VoiceCodec = preload("res://scripts/voice_codec.gd")
const MicScript = preload("res://scripts/mic.gd")
const VoiceHud = preload("res://scripts/ui/voice_hud.gd")

const CFG := "user://settings.cfg"
const BUS := "Voice"
const RANGE := 28.0           # metres: proximity voice reach (server culls, client fades to 0 here)
const NEAR := 4.0             # full volume up to this distance
const JITTER_FRAMES := 2      # frames held before a talk spurt starts playing (80 ms)
const MAX_BUFFERED := 0.3     # seconds: drop frames beyond this much queued audio (catch up)
const MAX_FPS_IN := 40        # server: frames a second accepted from one peer (25 is normal)
const PROX := 0
const TEAM := 1
const BOTH := 2
const MODES := ["proximity", "team", "both"]
const FLAT := 0
const POS := 1
const EFFECTS := ["helium", "panic", "muffled", "radio", "ghost", "zapped", "tipsy", "drunk", "wasted"]
## The drunk buses' pitch wobbles slowly (shared bus: everyone that drunk wobbles in sync): [lo, hi].
const WOBBLE := {"drunk": [0.90, 0.98], "wasted": [0.86, 0.97]}
const ECHO_BUS := "VoiceEcho"
const ECHO_LAYER := 1 << 19   # physics layer 20: only the 3D voice players look for echo zones
const FX_POLL := 0.2

const DEFAULTS := {"mode": "proximity", "input": "ptt", "threshold": -42.0, "device": "Default",
	"mic_vol": 1.0, "voice_vol": 0.8, "chat_on": true, "muted": [], "fx_on": true}

static var i: Node = null     # the live instance (null outside a game)

var game
var transmitting := false
var talking := {}             # peer -> msec of the last frame heard from them
var stats := {"sent": 0, "sent_bytes": 0, "rx": {}, "rx_flat": 0, "rx_pos": 0, "rx_rms": 0.0, "relayed": {}}
var test_tone := false        # --voice-test-tone: send a tone instead of the mic (tests)
var test_mode := -1           # labs: override the voice mode
var mic: Node = null
var _enc = VoiceCodec.new()
var _buf := PackedFloat32Array()
var _tone_n := 0
var _tone_due := 0.0
var _open_hold := 0.0
var _tx_hold := 0.0
var _outs := {}               # peer -> {FLAT: Out, POS: Out}
var _in_count := {}           # server: peer -> [second, frames]
var _muted := {}
var fx := {}                  # client: speaker -> effect name (from the server)
var boost := {}               # client: speaker -> extra metres of range
var heard := {}               # client: speaker -> [rms, msec] of the last decoded frame (speaking bob)
var _env := {}                # client: speaker -> smoothed loudness for the bob
var _my_rms := 0.0
var _fx_set := {}             # server: explicit effects (mode.voice_effect)
var _boost_set := {}          # server: range boosts (mode.voice_range_boost)
var _fx_mode = null           # server: the mode those belong to
var _fx_sent := {}            # server: the table last sent
var _fx_t := 0.0
var _lvl := {}                # server: speaker -> [level, msec]


# ------------------------------------------------------------------ settings (user://settings.cfg [voice])

static var _cache = null


static func pref(key: String):
	if _cache == null:
		var cfg := ConfigFile.new()
		cfg.load(CFG)
		_cache = {}
		for k in DEFAULTS:
			_cache[k] = cfg.get_value("voice", k, DEFAULTS[k])
	var v = _cache.get(key, DEFAULTS[key])
	return v.duplicate() if v is Array else v


static func set_pref(key: String, v) -> void:
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	cfg.set_value("voice", key, v)
	cfg.save(CFG)
	if _cache != null:
		_cache[key] = v.duplicate() if v is Array else v
	if i != null:
		i.apply_prefs()


static func voice_bus() -> int:
	var idx := AudioServer.get_bus_index(BUS)
	if idx < 0:
		AudioServer.add_bus()
		idx = AudioServer.bus_count - 1
		AudioServer.set_bus_name(idx, BUS)
		AudioServer.set_bus_send(idx, "Master")
	return idx


static func fx_bus_name(fx_name: String) -> String:
	return BUS + "_" + fx_name


## The effect bus for `fx_name` (made on first use, sends to the Voice bus).
static func fx_bus(fx_name: String) -> int:
	var bn := fx_bus_name(fx_name)
	var idx := AudioServer.get_bus_index(bn)
	if idx >= 0:
		return idx
	voice_bus()
	AudioServer.add_bus()
	idx = AudioServer.bus_count - 1
	AudioServer.set_bus_name(idx, bn)
	AudioServer.set_bus_send(idx, BUS)
	var fxs: Array = []
	var vol := 0.0
	match fx_name:
		"helium":
			fxs.append(_pitch(1.6))
		"panic":
			fxs.append(_pitch(1.12))
			fxs.append(_chorus(2, 0.85, 0.4, 4.0, 2.5))
		"muffled":
			var lp := AudioEffectLowPassFilter.new()
			lp.cutoff_hz = 600.0
			lp.resonance = 0.6
			fxs.append(lp)
			vol = -4.0
		"radio":
			var hp := AudioEffectHighPassFilter.new()
			hp.cutoff_hz = 300.0
			var lp := AudioEffectLowPassFilter.new()
			lp.cutoff_hz = 3000.0
			var d := AudioEffectDistortion.new()
			d.mode = AudioEffectDistortion.MODE_OVERDRIVE
			d.drive = 0.35
			d.post_gain = -3.0
			fxs.append_array([hp, lp, d])
		"ghost":
			fxs.append(_chorus(2, 0.8, 0.5, 1.2, 4.0))
			var rv := AudioEffectReverb.new()
			rv.room_size = 0.85
			rv.damping = 0.35
			rv.spread = 1.0
			rv.dry = 0.65
			rv.wet = 0.5
			fxs.append(rv)
			vol = -4.0
		"zapped":
			fxs.append(_pitch(0.92))
			var ph := AudioEffectPhaser.new()
			ph.range_min_hz = 400.0
			ph.range_max_hz = 1800.0
			ph.rate_hz = 6.0
			ph.feedback = 0.8
			ph.depth = 1.0
			var d := AudioEffectDistortion.new()
			d.mode = AudioEffectDistortion.MODE_LOFI
			d.drive = 0.5
			d.post_gain = -2.0
			fxs.append_array([ph, d])
		"tipsy":   # the casino bar: a touch low, a faint chorus
			fxs.append(_pitch(0.96))
			fxs.append(_chorus(2, 0.9, 0.25, 0.8, 2.0))
		"drunk":   # mushy: wobbling pitch (_wobble), chorus, low-pass at 3 kHz
			fxs.append(_pitch(0.94))
			fxs.append(_chorus(2, 0.8, 0.45, 0.6, 3.5))
			var lp := AudioEffectLowPassFilter.new()
			lp.cutoff_hz = 3000.0
			fxs.append(lp)
		"wasted":  # drunk turned up, plus a slight slapback
			fxs.append(_pitch(0.92))
			fxs.append(_chorus(3, 0.7, 0.6, 0.5, 5.0))
			var lp := AudioEffectLowPassFilter.new()
			lp.cutoff_hz = 2600.0
			fxs.append(lp)
			var dl := AudioEffectDelay.new()
			dl.dry = 1.0
			dl.tap1_active = true
			dl.tap1_delay_ms = 90.0
			dl.tap1_level_db = -10.0
			dl.tap2_active = false
			dl.feedback_active = false
			fxs.append(dl)
			vol = -1.0
	for e in fxs:
		AudioServer.add_bus_effect(idx, e)
	AudioServer.set_bus_volume_db(idx, vol)
	return idx


static func _pitch(scale: float) -> AudioEffectPitchShift:
	var p := AudioEffectPitchShift.new()
	p.pitch_scale = scale
	return p


static func _chorus(voices: int, dry: float, wet: float, rate: float, depth: float) -> AudioEffectChorus:
	var c := AudioEffectChorus.new()
	c.voice_count = voices
	c.dry = dry
	c.wet = wet
	for k in voices:
		c.set_voice_rate_hz(k, rate * (1.0 + 0.37 * k))
		c.set_voice_depth_ms(k, depth)
	return c


## The room-echo bus (a reverb send from echo zones; only the wet part, back into the Voice bus).
static func echo_bus() -> int:
	var idx := AudioServer.get_bus_index(ECHO_BUS)
	if idx >= 0:
		return idx
	voice_bus()
	AudioServer.add_bus()
	idx = AudioServer.bus_count - 1
	AudioServer.set_bus_name(idx, ECHO_BUS)
	AudioServer.set_bus_send(idx, BUS)
	var rv := AudioEffectReverb.new()
	rv.room_size = 0.55
	rv.damping = 0.45
	rv.predelay_msec = 40.0
	rv.dry = 0.0
	rv.wet = 0.6
	AudioServer.add_bus_effect(idx, rv)
	return idx


## A room that echoes voices: an Area3D box (centre, size) with a reverb send. Call it from
## build_static() (every peer; it goes away with the mode). amount = how much of the voice goes in.
static func echo_zone(parent: Node, center: Vector3, size: Vector3, amount := 0.6) -> Area3D:
	if not Net.dedicated:
		echo_bus()
	var a := Area3D.new()
	a.name = "EchoZone"
	a.monitoring = false
	a.collision_layer = ECHO_LAYER
	a.collision_mask = 0
	a.reverb_bus_enabled = true
	a.reverb_bus_name = ECHO_BUS
	a.reverb_bus_amount = amount
	a.reverb_bus_uniformity = 0.4
	var cs := CollisionShape3D.new()
	var b := BoxShape3D.new()
	b.size = size
	cs.shape = b
	a.add_child(cs)
	a.position = center
	parent.add_child(a)
	return a


func _ready() -> void:
	i = self
	var args := Array(OS.get_cmdline_user_args())
	test_tone = args.has("--voice-test-tone")
	for a in args:
		if str(a).begins_with("--voice-mode="):
			test_mode = maxi(0, MODES.find(str(a).substr(13)))
	if multiplayer.is_server():
		Net.player_joined.connect(_send_fx)   # late joiners get the current effects
	if Net.dedicated:
		return
	voice_bus()
	apply_prefs()
	if game.hud != null and not game.bot:
		var vh := VoiceHud.new()
		vh.name = "VoiceHud"
		vh.voice = self
		game.hud.add_child(vh)


func _exit_tree() -> void:
	if i == self:
		i = null


## Never on servers, bots, headless runs or tool runs (screenshots, labs): no real mic there.
func can_capture() -> bool:
	var args := Array(OS.get_cmdline_user_args())
	if args.has("--mute") or args.any(func(x): return str(x).begins_with("--screenshot") or str(x).begins_with("--lab")):
		return false
	return not Net.dedicated and not game.bot and DisplayServer.get_name() != "headless"


func apply_prefs() -> void:
	AudioServer.set_bus_volume_db(voice_bus(), linear_to_db(maxf(float(pref("voice_vol")), 0.0001)))
	_muted.clear()
	for nm in pref("muted"):
		_muted[str(nm)] = true
	for pid in _outs:
		_route(pid)
	var want := can_capture() and str(pref("input")) != "off"
	if want and mic == null:
		mic = MicScript.new()
		mic.name = "Mic"
		add_child(mic)
	if mic != null:
		mic.set_device(str(pref("device")))
		mic.set_gain(float(pref("mic_vol")))
		if want:
			mic.start()
		else:
			mic.stop()


func voice_mode() -> int:
	if test_mode >= 0:
		return test_mode
	return maxi(0, MODES.find(str(pref("mode"))))


func is_muted(pid: int) -> bool:
	return _muted.has(str(Net.players.get(pid, {}).get("name", "")))


func is_talking(pid: int) -> bool:
	return Time.get_ticks_msec() - int(talking.get(pid, -100000)) < 300


func _typing() -> bool:
	return game.hud != null and game.hud.has_node("ChatBox") and game.hud.get_node("ChatBox").typing


# ------------------------------------------------------------------ sending

func _process(dt: float) -> void:
	if multiplayer.is_server():
		_fx_t -= dt
		if _fx_t <= 0.0:
			_fx_t = FX_POLL
			_fx_poll()
	if Net.dedicated:
		return
	if test_tone:
		_tone_due += dt * VoiceCodec.RATE
		var n := int(_tone_due)
		_tone_due -= n
		_buf.append_array(VoiceCodec.tone(_tone_n, n))
		_tone_n += n
	elif mic != null and mic.running():
		mic.read(_buf)
	else:
		_buf.clear()
	while _buf.size() >= VoiceCodec.FRAME:
		_frame(_buf.slice(0, VoiceCodec.FRAME))
		_buf = _buf.slice(VoiceCodec.FRAME)
	if _buf.size() > VoiceCodec.FRAME * 8:   # (after a hitch: don't send old audio)
		_buf.clear()
	_tx_hold = maxf(_tx_hold - dt, 0.0)
	transmitting = _tx_hold > 0.0
	var now := Time.get_ticks_msec() / 1000.0
	for pid in _outs.keys():
		if not Net.players.has(pid) and not Net.spectators.has(pid):
			for o in _outs[pid].values():
				o.player.queue_free()
			_outs.erase(pid)
			continue
		for o in _outs[pid].values():
			o.tick(now)
		_place(pid)
	_bob_tick(dt)
	_wobble()


## The drunk / wasted buses: slow irregular pitch wobble (client; only buses that exist).
func _wobble() -> void:
	var t := Time.get_ticks_msec() / 1000.0
	for f in WOBBLE:
		var idx := AudioServer.get_bus_index(fx_bus_name(f))
		if idx < 0 or AudioServer.get_bus_effect_count(idx) == 0:
			continue
		var ps := AudioServer.get_bus_effect(idx, 0) as AudioEffectPitchShift
		if ps == null:
			continue
		var n := 0.5 + 0.3 * sin(t * 0.73) + 0.2 * sin(t * 1.91 + 1.3)
		ps.pitch_scale = lerpf(float(WOBBLE[f][0]), float(WOBBLE[f][1]), clampf(n, 0.0, 1.0))


func _gate(frame: PackedFloat32Array) -> bool:
	if test_tone:
		return true
	if _typing() or get_viewport().gui_get_focus_owner() is LineEdit or get_viewport().gui_get_focus_owner() is TextEdit or not get_window().has_focus():
		return false
	match str(pref("input")):
		"ptt":
			return Input.is_action_pressed("voice_ptt")
		"open":
			var db := linear_to_db(maxf(VoiceCodec.rms(frame), 0.00001))
			if db > float(pref("threshold")):
				_open_hold = 0.4
			_open_hold -= float(VoiceCodec.FRAME) / VoiceCodec.RATE
			return _open_hold > 0.0
	return false


func _frame(frame: PackedFloat32Array) -> void:
	if not _gate(frame):
		return
	_tx_hold = 0.15
	_my_rms = VoiceCodec.rms(frame)
	var data: PackedByteArray = _enc.encode(frame)
	stats.sent += 1
	stats.sent_bytes += data.size()
	if multiplayer.is_server():
		relay(multiplayer.get_unique_id(), voice_mode(), data)
	elif multiplayer.multiplayer_peer != null and multiplayer.multiplayer_peer.get_connection_status() == MultiplayerPeer.CONNECTION_CONNECTED:
		_s_frame.rpc_id(1, voice_mode(), data)


@rpc("any_peer", "call_remote", "unreliable_ordered", 2)
func _s_frame(mode: int, data: PackedByteArray) -> void:
	if not multiplayer.is_server():
		return
	var pid := multiplayer.get_remote_sender_id()
	if not (Net.players.has(pid) or Net.spectators.has(pid)) or data.size() != VoiceCodec.BYTES:
		return
	var sec := Time.get_ticks_msec() / 1000
	var c: Array = _in_count.get(pid, [sec, 0])
	if c[0] != sec:
		c = [sec, 0]
	c[1] += 1
	_in_count[pid] = c
	if c[1] > MAX_FPS_IN:
		return
	relay(pid, clampi(mode, 0, 2), data)


# ------------------------------------------------------------------ server: who hears it

func _body(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


func _team(pid: int) -> int:
	var c = game.get_node_or_null("Chat")
	return c.team_of_peer(pid) if c != null else -1


## [[peer, FLAT/POS], ...] for a frame from `from` sent in `mode`.
func relay_targets(from: int, mode: int) -> Array:
	var out: Array = []
	var sb = _body(from)
	var st := _team(from)
	if st < 0:
		mode = PROX
	var everyone: bool = game.get("_state") == "results"
	for to in Net.audience():   # spectators (no body) hear everyone flat; see the header
		if to == from:
			continue
		if everyone:
			out.append([to, FLAT])
			continue
		var lb = _body(to)
		var mate := st >= 0 and _team(to) == st
		if mode != PROX and mate:
			out.append([to, FLAT])
			continue
		if mode == TEAM:
			continue
		if sb == null:
			if lb == null:
				out.append([to, FLAT])   # spectator to spectator
		elif lb == null:
			out.append([to, FLAT])       # spectators hear everyone
		elif sb.global_position.distance_to(lb.global_position) <= RANGE + 2.0 + float(_boost_set.get(from, 0.0)):
			out.append([to, POS])
	return out


func relay(from: int, mode: int, data: PackedByteArray) -> void:
	var l: Array = _lvl.get(from, [0.0, 0])
	var now := Time.get_ticks_msec()
	var prev: float = l[0] if now - int(l[1]) < 250 else 0.0
	_lvl[from] = [lerpf(prev, VoiceCodec.level(data), 0.6), now]
	var me := multiplayer.get_unique_id()
	var peers := multiplayer.get_peers()
	for t in relay_targets(from, mode):
		var to: int = t[0]
		stats.relayed[to] = int(stats.relayed.get(to, 0)) + 1
		if to == me:
			if not Net.dedicated:
				_c_frame(from, t[1], data)
		elif peers.has(to):
			_c_frame.rpc_id(to, from, t[1], data)


# ------------------------------------------------------------------ receiving

@rpc("authority", "call_remote", "unreliable_ordered", 2)
func _c_frame(from: int, flag: int, data: PackedByteArray) -> void:
	if Net.dedicated or from == multiplayer.get_unique_id():
		return   # never your own voice
	stats.rx[from] = int(stats.rx.get(from, 0)) + 1
	stats["rx_pos" if flag == POS else "rx_flat"] += 1
	talking[from] = Time.get_ticks_msec()
	if is_muted(from):
		return
	var pcm := VoiceCodec.decode(data)
	stats.rx_rms = VoiceCodec.rms(pcm)
	heard[from] = [stats.rx_rms, Time.get_ticks_msec()]
	if not _outs.has(from):
		_outs[from] = {}
	if not _outs[from].has(flag):
		_outs[from][flag] = Out.new(self, flag == POS)
		_route(from)
	_outs[from][flag].push(pcm, Time.get_ticks_msec() / 1000.0)
	if flag == POS:
		_place(from)


## 3D voice follows the speaker's head; the fade is by distance from your character (or the
## camera when you have none), the same distance the server culls on.
func _place(pid: int) -> void:
	var o = _outs[pid].get(POS)
	if o == null:
		return
	var sb = _body(pid)
	if sb == null:
		return
	var at: Vector3 = sb.global_position + Vector3.UP * 1.4
	(o.player as AudioStreamPlayer3D).global_position = at
	var lb = _body(multiplayer.get_unique_id())
	var from: Vector3 = lb.global_position if lb != null else (game.cam.global_position if game.cam != null else at)
	var d := from.distance_to(at)
	var r := RANGE + float(boost.get(pid, 0.0))
	var g := pow(clampf(1.0 - (d - NEAR) / (r - NEAR), 0.0, 1.0), 1.6)
	o.player.volume_db = linear_to_db(maxf(g, 0.0001))


# ------------------------------------------------------------------ effects (server: who sounds like what)

## Server. Explicit effect for a speaker until cleared or the mode ends ("" = none).
func set_effect(pid: int, fx_name: String) -> void:
	_check_mode()
	if fx_name != "" and not fx_name in EFFECTS:
		push_warning("voice: unknown effect '%s'" % fx_name)
		return
	if fx_name == "":
		_fx_set.erase(pid)
	else:
		_fx_set[pid] = fx_name
	_fx_poll()


func clear_effect(pid: int) -> void:
	set_effect(pid, "")


## Server. Extra metres of voice range (megaphones); 0 ends it.
func set_range_boost(pid: int, metres: float) -> void:
	_check_mode()
	if metres <= 0.0:
		_boost_set.erase(pid)
	else:
		_boost_set[pid] = metres
	_fx_poll()


## Server. Recent loudness of a speaker (RMS 0..1 of the frames relayed; 0 when not talking).
## Rough scale: the test tone is ~0.3, normal speech maybe 0.03-0.2 depending on the mic.
func level(pid: int) -> float:
	var l = _lvl.get(pid)
	if l == null or Time.get_ticks_msec() - int(l[1]) > 250:
		return 0.0
	return float(l[0])


func _check_mode() -> void:
	if game.mode != _fx_mode:
		_fx_mode = game.mode
		_fx_set.clear()
		_boost_set.clear()


## Server: what everyone sounds like now; sends the table when it changed.
func _fx_poll() -> void:
	if not multiplayer.is_server():
		return
	_check_mode()
	var st := {}
	var m = game.mode
	for pid in Net.players:
		var f: String = _fx_set.get(pid, "")
		if f == "" and m != null and is_instance_valid(m) and m.has_method("voice_fx"):
			f = str(m.voice_fx(pid))
			if not f in EFFECTS:
				f = ""
		var b := float(_boost_set.get(pid, 0.0))
		if f != "" or b > 0.0:
			st[pid] = [f, b]
	if st == _fx_sent:
		return
	_fx_sent = st
	for to in Net.players:
		_send_fx(to)


func _send_fx(to: int) -> void:
	if to == multiplayer.get_unique_id():
		if not Net.dedicated:
			_c_fx(_fx_sent)
	elif multiplayer.get_peers().has(to):
		_c_fx.rpc_id(to, _fx_sent)


@rpc("authority", "call_remote", "reliable")
func _c_fx(st: Dictionary) -> void:
	fx.clear()
	boost.clear()
	for pid in st:
		var e: Array = st[pid]
		if str(e[0]) != "":
			fx[int(pid)] = str(e[0])
		if float(e[1]) > 0.0:
			boost[int(pid)] = float(e[1])
	for pid in _outs:
		_route(pid)


func fx_enabled() -> bool:
	return bool(pref("fx_on"))


## Client: the bus this speaker's voice plays on.
func bus_of(pid: int) -> String:
	var f := str(fx.get(pid, ""))
	if f == "" or not fx_enabled():
		return BUS
	fx_bus(f)
	return fx_bus_name(f)


func _route(pid: int) -> void:
	var bn := bus_of(pid)
	for flag in _outs[pid]:
		var p: Node = _outs[pid][flag].player
		if p.bus != bn:
			p.bus = bn
		if p is AudioStreamPlayer3D:
			(p as AudioStreamPlayer3D).area_mask = ECHO_LAYER if fx_enabled() else 0


# ------------------------------------------------------------------ speaking bob (client only)

## Each speaker's character bounces a little with the loudness of what this machine decodes (you:
## with what you send). Moves only the model holder's height (player.gd never sets it after building).
func _bob_tick(dt: float) -> void:
	var now := Time.get_ticks_msec()
	var me := multiplayer.get_unique_id()
	var lv := {}
	for pid in heard:
		lv[pid] = float(heard[pid][0]) if now - int(heard[pid][1]) < 120 else 0.0
	if transmitting or _env.has(me):
		lv[me] = _my_rms if transmitting else 0.0
	for pid in lv:
		var e := lerpf(float(_env.get(pid, 0.0)), clampf(float(lv[pid]) * 5.0, 0.0, 1.0), 1.0 - exp(-14.0 * dt))
		var b = _body(pid)
		var n = b.get("_char") if b != null else null
		if n == null and b != null:
			n = b.get("_visual")
		if not (n is Node3D):
			_env.erase(pid)
			heard.erase(pid)
			continue
		if not n.has_meta("vbob_y"):
			n.set_meta("vbob_y", n.position.y)
		var off := e * 0.07 * (0.55 + 0.45 * sin(now * 0.022 + pid))
		if e < 0.002:
			off = 0.0
			_env.erase(pid)
			heard.erase(pid)
		else:
			_env[pid] = e
		n.position.y = float(n.get_meta("vbob_y")) + off
		if pid != me:
			stats["bob_max"] = maxf(float(stats.get("bob_max", 0.0)), off)


class Out:
	var player: Node
	var pb: AudioStreamGeneratorPlayback = null
	var hold: Array = []
	var hold_since := 0.0

	func _init(parent: Node, positional: bool) -> void:
		var gen := AudioStreamGenerator.new()
		gen.mix_rate = VoiceCodec.RATE
		gen.buffer_length = 0.5
		if positional:
			var p3 := AudioStreamPlayer3D.new()
			p3.attenuation_model = AudioStreamPlayer3D.ATTENUATION_DISABLED   # (faded by hand: Voice._place)
			p3.doppler_tracking = AudioStreamPlayer3D.DOPPLER_TRACKING_DISABLED
			player = p3
		else:
			player = AudioStreamPlayer.new()
			player.volume_db = -1.5
		player.stream = gen
		player.bus = BUS
		parent.add_child(player)
		player.play()

	func push(pcm: PackedFloat32Array, now: float) -> void:
		if pb == null:
			pb = player.get_stream_playback() as AudioStreamGeneratorPlayback
			if pb == null:
				return
		var frames := PackedVector2Array()
		frames.resize(pcm.size())
		for k in pcm.size():
			frames[k] = Vector2(pcm[k], pcm[k])
		var cap := int(VoiceCodec.RATE * 0.5)
		var buffered := cap - pb.get_frames_available()
		if not hold.is_empty() or buffered < 64:
			if hold.is_empty():
				hold_since = now     # talk spurt starts: wait for a little cushion first
			hold.append(frames)
			if hold.size() >= JITTER_FRAMES:
				flush()
			return
		if buffered > int(MAX_BUFFERED * VoiceCodec.RATE):
			return   # too far behind: skip a frame
		if pb.can_push_buffer(frames.size()):
			pb.push_buffer(frames)

	func tick(now: float) -> void:
		if not hold.is_empty() and now - hold_since > 0.12:
			flush()

	func flush() -> void:
		for f in hold:
			if pb != null and pb.can_push_buffer(f.size()):
				pb.push_buffer(f)
		hold.clear()
