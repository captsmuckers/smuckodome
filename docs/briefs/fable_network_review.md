# Design review request: networking and performance in SmuckoDome

You're reviewing the networking and server-performance design of a multiplayer physics party game. You have no
access to the project files, so everything you need is in this document: how the game is built, how it's hosted,
the real networking code, measured numbers, and known pain points. Please think it through carefully and answer
the questions in section 9, in the output format in section 10. The developer, another AI working on the
codebase, will act on your answer directly, so be concrete. Give numbers, budgets, behaviours and pseudo-code, and
name the function each change touches.

You reviewed this game's grab/carry/place/throw system before. That review is summarised in section 7; this one
is the networking layer under it.

---

## 1. The game in one paragraph

SmuckoDome is a friend-group physics party game ("friendslop": Gang Beasts, Human: Fall Flat, Mario Party
minigames). 2-12 friends join a lobby yard, vote on one of ~30 mini-games (mostly best-of-3 rounds of 45-90 s),
play, earn cosmetic currency, and vote again. Everything is physics: carrying couches, throwing junk, hot-tub
races, karts, catapults, hide-and-seek, prop hunt. The lobby is a sandbox with go-karts, balloons, basketball and
bowling, and a casino with a drinking bar is being built. Proximity voice chat just landed.

## 2. How it's built and hosted

- **Engine:** Godot 4.7.2 (GDScript only, no C++/GDExtension), Jolt physics at **60 physics ticks/s** on
  the server. Levels are built in code on every peer (`build_static()` runs on server and clients, so static
  geometry exists everywhere).
- **Transport:** Godot's `ENetMultiplayerPeer` (ENet over UDP) with Godot's high-level RPCs (`@rpc`). There
  is no compression set on the ENet host, Godot's default.
  - Channel 1, `unreliable_ordered`: input, snapshots and HUD.
  - Channel 2, `unreliable_ordered`: voice.
  - The default channel, `reliable`: spawns, despawns, announcements, mode loads and many mode events.
- **Authority:** fully server-authoritative. The server simulates every rigid body, including players. Clients
  send input and render "puppets" (kinematic, no collision) that smooth toward the latest snapshot. There is no
  client-side prediction of anything, including the local player.
- **Hosting:**
  - A **room manager** ("directory") runs on the developer's **home Windows PC**, an always-on gaming PC on a
    home internet connection with unknown upload speed. It spawns each lobby ("room") as its own **headless
    Godot server process** on its own UDP port (9961-9979).
  - Friends connect over the **internet**, typical ping 30-120 ms, some on Wi-Fi.
  - The developer often plays on the same PC or LAN at ~0 ms, so they don't feel what friends feel.
  - Rooms send a heartbeat to the manager every 2 s.
  - Content updates (a ~70 MB `.pck`) are downloaded from GitHub releases; not relevant here.
- **Players:** up to 12 per room plus up to 4 spectators. Bots exist for tests.
- **Entities:** players, props (rigid bodies: furniture, balls, junk), vehicles (karts, hot tubs), and
  "kinematic" moving scenery. Each has an int id. Measured networked-entity counts per mode with 1 player
  (add ~1 per extra player):

| Mode | Entities | Notes |
|---|---|---|
| Lobby (with toy yard) | 52 | karts, balls, pins, toys; casino interior coming |
| Moving Day | 41 | heavy furniture carried by groups |
| Neighbor Siege | 59 | fort pieces, catapult ammo |
| Lunch Wars | 43 | |
| Team Line Tower Wars | 33 | creeps are NOT entities (mode-synced), towers are mode state |
| Cul-de-sac Cup (karts) | 41 | fast vehicles |
| Backyard Paintball | 32 | |
| Elevator of Doom | 35 | |
| Just a Lamp (prop hunt) | 112 | most props are still, until they aren't |
| Fire Wars | 18 | |

- Several modes also send their own state by RPC at 5-15 Hz (e.g. prop hunt disguises at 10 Hz, a boss
  state at ~15 Hz, poker/blackjack table state on change, Line Tower Wars creeps). In total there are about 110
  `@rpc` functions in the codebase: about 41 unreliable and 69 reliable.

## 3. Measured or derived numbers

- **Snapshot entity record:** 36 bytes (id int32, position 3 x float32, rotation quaternion 4 x float32,
  flags int32), sent in chunks of **32 entities per packet** to stay under ~1392 bytes.
- **Snapshot rate:** 30 Hz (`SNAP_INTERVAL = 1/30`). Unchanged entities are skipped, with a full refresh every
  30 snapshots (1 s).
- **HUD:** a dictionary per client every 0.2 s (5 Hz), unreliable: title, timer, lines, centre text. Mode HUD
  lines vary.
- **Input:** client → server every physics frame (60 Hz), unreliable_ordered, carrying `m` (Vector2 move),
  `r` (Vector2 raw stick), `a` (Vector3 camera aim) and `b` (int button bits). The server keeps only the latest
  per peer.
- **Voice:** 16 kHz mono IMA ADPCM, 40 ms frames of 323 bytes, so 8.1 KB/s payload and about **8.7 KB/s on the
  wire per speaker per listener** (measured). The server relays each frame only to listeners within 28 m
  (proximity) or teammates (team mode), and spectators hear everyone flat. Silence sends nothing.
- **A rough worst case the developer worries about:** prop hunt or the lobby with 12 players, ~120 entities,
  lots moving after a brawl. That is 4 snapshot packets x 30 Hz x ~1.2 KB, about 140 KB/s per client, x 12 clients,
  so ~1.7 MB/s (13 Mbit/s) of server upload, **plus** voice: 3 people talking to 11 listeners is about 290 KB/s more.
  Home upload may be 10-40 Mbit/s, shared with the developer's own gaming.
- The server's per-tick CPU cost is unmeasured. GDScript runs every player's `_server_step` at 60 Hz, plus
  mode ticks, plus Jolt.

## 4. Known pain points

1. **Everything you do appears late.** At 80 ms ping the local player sees results after ping + up to 33 ms of
   snapshot wait + ~55 ms of exponential smoothing, about 170-200 ms. Your own character is a puppet too.
   (Your grab review found this to be the biggest feel problem, and Phase A of that plan, input edges, a
   fake-lag tool, crosshair and bug fixes, is being built now.)
2. **Stutter under jitter.** There is no interpolation time buffer, just `1 - exp(-18*dt)` toward the newest
   snapshot.
3. **Packet loss and ordering.** Input is unreliable and latest-only, so taps can be lost; Phase A adds press
   counters. Snapshots on unreliable_ordered drop late packets, but ENet's ordered-unreliable also drops any
   packet older than the newest on that channel, and input, snapshots and HUD **share channel 1**.
4. **Reliable traffic bursts.** Mode loads spawn 30-110 entities, each a reliable `_c_spawn` RPC with a
   Transform3D and a Dictionary of data. Late joiners get the whole `spawn_log` replayed. Many mode events are
   reliable too. Nobody has checked whether this causes head-of-line stalls or spikes.
5. **Godot RPC overhead.** Each RPC carries a method/path id; Variant encoding of Dictionaries and Arrays is
   verbose. The HUD dictionary is sent as a whole every 0.2 s.
6. **Bandwidth unknowns:** the home upload, Windows' UDP behaviour, and the effect of the developer gaming on
   the same PC.
7. **Physics cost at 60 Hz** with 12 self-righting rigid-body players plus ~100 props in GDScript, on the
   developer's PC, while the developer may also be running the game client on the same machine.
8. **No measurement tools:** no per-message byte counters, no tick-time profiler, no ping/jitter display, no
   fake-lag yet (Phase A adds `--fake-lag`).

## 5. The real code (Godot 4 GDScript, verbatim excerpts)

### 5.1 `scripts/game.gd`: constants, spawn/despawn, the server tick, input, snapshots, HUD

```gdscript
const SNAP_INTERVAL := 1.0 / 30.0
const HUD_INTERVAL := 0.2
const RESULTS_TIME := 10.0

var world: Node3D
var mode: Node3D = null
var mode_id := ""
var entities := {}         # entity id -> node
var spawn_log := {}        # server: entity id -> [kind, xform, data], replayed to late joiners
var players_by_peer := {}  # peer id -> player node
var inputs := {}           # server: peer id -> {"m": Vector2, "b": int}
var next_id := 1
var is_server := false
var bot := false
var hud: CanvasLayer = null
var cam: Camera3D = null

var _snap_t := 0.0
var _hud_t := 0.0
var _state := "play"
var _results_t := 0.0
var _pending_mode := ""
var _bot_t := 0.0
var _bot_m := Vector2.ZERO
var _bot_b := 0
var _dbg_t := 0.0
# ...
func spawn(kind: String, where, data := {}) -> Node3D:
	var xf: Transform3D = where if where is Transform3D else Transform3D(Basis(), where)
	var id := next_id
	next_id += 1
	spawn_log[id] = [kind, xf, data]
	var n := _make(id, kind, xf, data)
	_bcast("_c_spawn", [id, kind, xf, data])
	return n


@rpc("authority", "call_remote", "reliable")
func _c_spawn(id: int, kind: String, xf: Transform3D, data: Dictionary) -> void:
	if mode:
		_make(id, kind, xf, data)


func _make(id: int, kind: String, xf: Transform3D, data: Dictionary) -> Node3D:
	var n: Node3D = KINDS[kind].new()
	n.name = "E%d" % id
	n.eid = id
	n.game = self
	n.puppet = not is_server
	n.setup(data)
	n.transform = xf   # place it before it enters the physics space, or it starts at the origin for a step
	mode.add_child(n)
	n.global_transform = xf
	entities[id] = n
	if kind == "player":
		players_by_peer[data["peer"]] = n
	if n.puppet:
		n.make_puppet()
	return n


func despawn(id: int) -> void:
	if not entities.has(id):
		return
	var n = entities[id]
	if n.has_meta("is_vehicle"):
		n.eject_all(false)
	elif n.has_meta("is_player") and n.vehicle != null and is_instance_valid(n.vehicle):
		n.vehicle.forget(n)
	spawn_log.erase(id)
	_c_despawn(id)
	_bcast("_c_despawn", [id])


@rpc("authority", "call_remote", "reliable")
func _c_despawn(id: int) -> void:
	var n = entities.get(id)
	entities.erase(id)
	if n == null:
		return
	for pid in players_by_peer.keys():
		if players_by_peer[pid] == n:
			players_by_peer.erase(pid)
	n.queue_free()


# ...
func _physics_process(dt: float) -> void:
	if is_server and _pending_mode != "":
		var m := _pending_mode
		_pending_mode = ""
		server_load_mode(m)
		return
	_send_local_input(dt)
	if not is_server or mode == null:
		return
	if _state != "results" and mode_id != "lobby":
		_endvote_tick(dt)
		_lab_end(dt)
	if _state == "intro":
		_intro_tick(dt)
		_check_falls()
	elif _state == "play":
		Spectator.drive_net_bots(self, dt)   # --bot clients play with the mode's bot_input()
		mode.server_tick(dt)
		_check_tape(dt)
		_check_falls()
		if mode_id != "lobby" and mode.is_over():
			_state = "results"
			_results_t = RESULTS_TIME
			var txt: String = mode.results_text()
			Net.record_round(mode.awarded)
			txt += "\n\n" + Net.standings_line()
			Net.log_line("Round over:\n" + txt)
			show_results(txt)
	elif _state == "results":
		_check_falls()
		_results_t -= dt
		if _results_t <= 0:
			request_mode("lobby")
	_snap_t += dt
	if _snap_t >= SNAP_INTERVAL:
		_snap_t = 0.0
		_send_snapshot()
	_hud_t += dt
	if _hud_t >= HUD_INTERVAL:
		_hud_t = 0.0
		var h: Dictionary = mode.hud()
		if _state == "intro":
			h["intro"] = {"id": mode_id, "t": ceili(_intro_t), "ready": _ready_set.size(), "total": players_by_peer.size()}
			h["timer"] = -1.0
		if _state == "results":
			h["timer"] = -1.0
			h["center"] = ""
		if _endvote_t > 0.0 and _state != "results":
			var n := _endvote_voters()
			h["lines"] = (h.get("lines", []) as Array) + ["END THE MATCH?  %d/%d agree (need %d)  ·  %d s  ·  press Vote (V / Y) to agree" % [_endvote_yes(), n, n / 2 + 1, ceili(_endvote_t)]]
			h["endvote"] = true
		if hud:
			hud.set_hud(h)
		_bcast("_c_hud", [h])


# ------------------------------------------------------------------ ending a match early
## The host can end the match from the pause menu. Anyone else starts (or joins) a vote: it passes
## when more than half of the players agree within 30 s. Ending early goes back to the lobby with
## no results paid out.
# ...
func _send_local_input(dt: float) -> void:
	if Net.dedicated or (Net.spectating and not is_server):
		return
	var m := Vector2.ZERO
	var r := Vector2.ZERO
	var aim := Vector3(0, 0, -1)
	var b := 0
	if bot:
		_bot_t -= dt
		if _bot_t <= 0:
			_bot_t = randf_range(0.5, 1.5)
			_bot_m = Vector2(randf_range(-1, 1), randf_range(-1, 1)).limit_length(1.0)
			_bot_b = (1 if randf() < 0.2 else 0) | (2 if randf() < 0.5 else 0) | (4 if randf() < 0.3 else 0)
		m = _bot_m
		r = _bot_m
		aim = Vector3(_bot_m.x, 0, _bot_m.y)
		b = _bot_b
	elif get_window().has_focus() and not (hud and hud.blocking()):
		r = Input.get_vector("move_left", "move_right", "move_up", "move_down")
		m = rig.to_world(r) if rig != null else r
		if rig != null:
			aim = rig.aim()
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
		if Input.is_action_pressed("rotate"):
			b |= 64
	elif rig != null:
		aim = rig.aim()
	if is_server:
		inputs[1] = {"m": m, "r": r, "a": aim, "b": b}
	else:
		rpc_id(1, "_s_input", m, r, aim, b)


@rpc("any_peer", "call_remote", "unreliable_ordered", 1)
func _s_input(m: Vector2, r: Vector2, aim: Vector3, b: int) -> void:
	var pid := multiplayer.get_remote_sender_id()
	if Net.players.has(pid) and not Spectator.bot_driven(self, pid):
		inputs[pid] = {"m": m.limit_length(1.0), "r": r.limit_length(1.0), "a": aim.normalized(), "b": b}


## 30 times a second: positions of everything that moved, in chunks that fit one network packet
## (an unreliable packet bigger than the MTU gets fragmented, and losing any fragment loses all of it).
## Things that didn't move are skipped, with a full refresh every second so late joiners and lost
## packets catch up.
const SNAP_CHUNK := 32          # entities per packet: 32 * 36 bytes + overhead < 1392
const SNAP_FULL_EVERY := 30     # snapshots between full refreshes
var _snap_last := {}            # id -> [origin, quat, flags] last sent
var _snap_n := 0


func _send_snapshot() -> void:
	_snap_n += 1
	var full := _snap_n % SNAP_FULL_EVERY == 0
	var ids := PackedInt32Array()
	var f := PackedFloat32Array()
	var fl := PackedInt32Array()
	for id in entities:
		var n = entities[id]
		if not n.net_sync:
			continue
		var t: Transform3D = n.global_transform
		var q := t.basis.get_rotation_quaternion()
		if not full:
			var last = _snap_last.get(id)
			if last != null and int(last[2]) == int(n.net_flags) and (last[0] as Vector3).distance_squared_to(t.origin) < 0.000004 \
					and absf((last[1] as Quaternion).dot(q)) > 0.99999:
				continue
		_snap_last[id] = [t.origin, q, n.net_flags]
		ids.append(id)
		fl.append(n.net_flags)
		f.append_array([t.origin.x, t.origin.y, t.origin.z, q.x, q.y, q.z, q.w])
		if ids.size() >= SNAP_CHUNK:
			_bcast("_c_snap", [ids, f, fl])
			ids = PackedInt32Array()
			f = PackedFloat32Array()
			fl = PackedInt32Array()
	if ids.size() > 0:
		_bcast("_c_snap", [ids, f, fl])
	if full:
		for id in _snap_last.keys():
			if not entities.has(id):
				_snap_last.erase(id)


@rpc("authority", "call_remote", "unreliable_ordered", 1)
func _c_snap(ids: PackedInt32Array, f: PackedFloat32Array, fl: PackedInt32Array) -> void:
	for i in ids.size():
		var n = entities.get(ids[i])
		if n:
			var o := i * 7
			n.net_apply(Vector3(f[o], f[o + 1], f[o + 2]), Quaternion(f[o + 3], f[o + 4], f[o + 5], f[o + 6]).normalized(), fl[i])


# ...
func _bcast(method: String, args: Array) -> void:
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):   # (skip anyone not actually connected)
			callv("rpc_id", [pid, method] + args)


func announce(text: String, big := false) -> void:
	if hud:
		hud.announce(text, big)
	_bcast("_c_announce", [text, big])


@rpc("authority", "call_remote", "reliable")
func _c_announce(text: String, big: bool) -> void:
	if hud:
		hud.announce(text, big)


## Lobby scoreboard: a Label3D named "Board" in the lobby, updated on every peer.
func set_board(text: String) -> void:
	_c_board(text)
	_bcast("_c_board", [text])


@rpc("authority", "call_remote", "reliable")
func _c_board(text: String) -> void:
	if mode and mode.has_node("Board"):
		(mode.get_node("Board") as Label3D).text = text


func show_results(text: String) -> void:
	if hud:
		hud.show_results(text)
	_bcast("_c_results", [text])


@rpc("authority", "call_remote", "reliable")
func _c_results(text: String) -> void:
	if hud:
		hud.show_results(text)


@rpc("authority", "call_remote", "unreliable_ordered", 1)
func _c_hud(h: Dictionary) -> void:
	if hud:
		hud.set_hud(h)
```

### 5.2 `scripts/net.gd`: host / join (ENet setup)

```gdscript
const DEFAULT_PORT := 9960
const MAX_PLAYERS := 12
func host(port: int, as_dedicated: bool) -> Error:
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_server(port, MAX_PLAYERS + MAX_SPECTATORS)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = peer
	_port = port
	dedicated = as_dedicated
	if not dedicated:
		_add_player(1, local_name)
	return OK


## Resolve names ourselves (IPv4 first): ENet's own lookup asks for IPv4-or-IPv6 and reports
## a failed lookup as "Can't create", which is what broke joining by DNS name.
static func resolve(address: String) -> String:
	address = address.strip_edges()
	if address.is_valid_ip_address():
		return address
	var ip := IP.resolve_hostname(address, IP.TYPE_IPV4)
	if ip == "":
		ip = IP.resolve_hostname(address, IP.TYPE_ANY)
	return ip


func join(address: String, port: int) -> Error:
	var ip := resolve(address)
	if ip == "":
		return ERR_CANT_RESOLVE
	var peer := ENetMultiplayerPeer.new()
	var err := peer.create_client(ip, port)
	if err != OK:
		return err
	multiplayer.multiplayer_peer = peer
	return OK


```

### 5.3 `scripts/entities/prop.gd`: how a client puppet follows snapshots

```gdscript
		add_child(_hose_line)


func make_puppet() -> void:
	freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	freeze = true
	collision_layer = 0
	collision_mask = 0
	_tgt_pos = global_position
	_tgt_rot = global_basis.get_rotation_quaternion()


func net_apply(p: Vector3, q: Quaternion, fl: int) -> void:
	_tgt_pos = p
	_tgt_rot = q
	net_flags = fl


func _physics_process(dt: float) -> void:
	_sound_tick(dt, 3.5, mass)
	if _walker:
		Models.play(_model, "walk" if Vector2(_snd_v.x, _snd_v.z).length() > 0.4 else "idle")
	if puppet:
		var a := 1.0 - exp(-18.0 * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))
		_update_visual()
		return
	if dead:
		return
	var dv := (linear_velocity - last_v).length()
```

### 5.4 `scripts/voice.gd`: server relay (who hears whom) and the client send

```gdscript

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
```

## 6. What we can and can't change

- **Can:**
  - Anything in GDScript: custom binary packing with `PackedByteArray` / `StreamPeerBuffer`, quantisation,
    delta compression, priority/relevancy per client, different rates per entity, separate ENet channels,
    ENet's built-in compression (`ENetConnection.compress`: range coder, zlib, zstd, fastlz).
  - Time-stamped snapshots and interpolation buffers.
  - Client-side visual leads and extrapolation for your own player and held object.
  - Debug overlays and counters.
  - Moving some sim to clients for purely cosmetic things.
- **Hard to change:** server authority over physics (Jolt on every client won't stay in sync; the friends
  want consistency), and GDScript only (no C++ modules, to keep Windows exports simple).
- **Hosting:** stays on the developer's home PC for now. Suggestions for settings (Windows QoS, process
  priority, router) or a cheap VPS later are welcome if you give clear trade-offs.

## 7. Context: your earlier grab/carry review (summary)

Phase A, being built now:
- a fake-lag tool;
- loss-proof button edges with client-timed tap and wind-up;
- a crosshair, with the camera origin sent in input;
- bug fixes (teleport-carry, co-carry rip, place through fences, catch fixes, grab-during-windup);
- red ghosts never drop the object;
- holder/held collision exceptions.

Phase B (next):
- query-only collision layer on client puppets;
- client-side pick, ghost and arc;
- optimistic place with server validation;
- local yaw, 60 Hz and extrapolation for your own player and held object;
- local hand attach.

Phase C:
- carry spring retune;
- throw rework with knocks from thrown objects;
- an interpolation buffer for remote entities only (render at server_time − 66 ms, max 0.1 s extrapolation);
- teaching.

Phase D: a unified snap module.

Please make your network plan consistent with that, or say where it should change.

## 8. Upcoming load

- **Casino:** an interior with slots, a roulette ball, craps dice, pachinko and a peg drop, about 20-40 more
  entities in the lobby.
- **Boss fight:** a giant NPC with 15 Hz state, many thrown food props.
- **Zombie survival** (designed, not built): waves of enemies, possibly 30-60 at once.
- **Furniture-mech fights:** mechs baked into one rigid body each, with parts breaking off.

## 9. Questions

1. **Diagnosis.** Read the code and numbers. What will actually hurt at 12 players over home internet? Rank by
   what friends will notice: stutter, lag, rubber-banding, disconnects, server slowdown.
2. **Bandwidth budget.** Give a concrete per-client and per-server budget, and what each kind of traffic
   (snapshots, HUD, mode RPCs, voice, reliable events) should cost. How should a worst case like prop hunt or the
   lobby with 12 players and 120 entities fit?
3. **Snapshot design.** Quantisation (position and rotation formats), delta compression against the
   last-acked snapshot vs the current "skip unchanged plus refresh every 1 s", per-client relevancy and priority
   (distance, held-by-you, visible), per-entity rates (sleeping props, distant props), packet sizes and channel
   layout, and whether to use ENet compression. Concrete record layouts in bytes, please.
4. **Timing and smoothing.** Snapshot timestamps, interpolation buffer size, extrapolation limits, clock
   sync, and jitter handling. Reconcile this with the grab plan's local-player/held-object exceptions.
5. **Reliable traffic.** Spawn bursts on mode load and late join, reliable mode events, head-of-line
   blocking, and what should be unreliable, batched or rate-limited.
6. **Input path.** Rate, redundancy (send the last N inputs?), and which channel. Should input get its own
   channel away from snapshots?
7. **Voice.** Is 8.7 KB/s per speaker per listener okay? Relay strategy, jitter buffer, packet loss, and
   priority versus snapshots when bandwidth is tight.
8. **Server CPU.** What to measure, likely hot spots (GDScript per-player step at 60 Hz, Jolt with ~100
   bodies, broad queries), and cheap wins (sleeping, lower tick for some systems, fewer queries).
9. **Hosting on a home Windows PC.** Settings that matter (process priority, power plan, Windows UDP buffer
   sizes, NIC offloads, router QoS or upload caps, running the game client on the same PC), what upload speed
   is needed for 12 players, and when a VPS becomes worth it.
10. **Tools.** The minimum debug overlay and counters to build first (ping, jitter, loss, bytes/s per message
    type, server tick ms, snapshot age), and test scenarios (fake lag, bots).
11. **Upcoming features.** How should zombies (30-60 enemies), the casino and mech fights be networked so
    they fit the budget?

## 10. Output format (please follow it)

1. A 10-line executive summary.
2. **Measure first:** the exact counters and overlay to add, and the test scenarios, so the developer can
   confirm your diagnosis before changing anything.
3. A **prioritised change list**, most impact per effort first. For each item give the problem, the change,
   exact numbers, byte layouts or thresholds, the functions above it touches, pseudo-code where helpful, effort
   (S/M/L), how to test it, and how it fits the grab plan phases (A-D).
4. A **bandwidth and CPU budget table** for 2, 6 and 12 players in the worst modes, before and after your
   changes.
5. **Hosting recommendations** for the home Windows PC, plus when and what VPS to consider.
6. **Risks**, and what a real-internet playtest with friends must confirm.
