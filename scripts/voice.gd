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

const DEFAULTS := {"mode": "proximity", "input": "ptt", "threshold": -42.0, "device": "Default",
	"mic_vol": 1.0, "voice_vol": 0.8, "chat_on": true, "muted": []}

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


func _ready() -> void:
	i = self
	var args := Array(OS.get_cmdline_user_args())
	test_tone = args.has("--voice-test-tone")
	for a in args:
		if str(a).begins_with("--voice-mode="):
			test_mode = maxi(0, MODES.find(str(a).substr(13)))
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


func _gate(frame: PackedFloat32Array) -> bool:
	if test_tone:
		return true
	if _typing() or get_viewport().gui_get_focus_owner() is LineEdit or not get_window().has_focus():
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
		elif sb.global_position.distance_to(lb.global_position) <= RANGE + 2.0:
			out.append([to, POS])
	return out


func relay(from: int, mode: int, data: PackedByteArray) -> void:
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
	if not _outs.has(from):
		_outs[from] = {}
	if not _outs[from].has(flag):
		_outs[from][flag] = Out.new(self, flag == POS)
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
	var g := pow(clampf(1.0 - (d - NEAR) / (RANGE - NEAR), 0.0, 1.0), 1.6)
	o.player.volume_db = linear_to_db(maxf(g, 0.0001))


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
