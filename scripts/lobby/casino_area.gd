extends "res://scripts/lobby/part.gd"
## SMUCKO'S as its own area (2026-12-05; the owner: "make the casino its own separate area instead of just part of
## the yard. It can be offline until someone goes in there"). A PC run measured the yard at 18,450 nodes, 16,530 of
## them the casino's, built and ticking on every client while nobody was in it (55 FPS, 26 ms of _process a frame,
## a ~1.2 s freeze every time a match came back to the yard). This part is always in the yard and light: the
## cellar doors, their buttons, who is where, and when the casino (scripts/lobby/casino.gd) exists.
##
## - The way in and out: aim at the cellar doors' handle in the yard and LEFT-CLICK (a world button,
##   scripts/world_buttons.gd); a short fade, and you're at the foot of the stairs. The way out is the push bar on
##   the door at the top of the stairs, the same way. No pads, no {use} spot. 86'd: the doors' LED says so.
## - Zones (server): a player is in "casino" while their body is inside the casino's walls (or in a casino seat),
##   else in the yard. Sent to every client (_c_zones) when it changes. Snapshots go by zone (game.gd, through the
##   lobby's net_zone / peer_zone): casino bodies and props only to players down there, yard ones only to the
##   yard. Chat stays global; proximity voice already can't reach (the casino is 160 m from the yard, voice 28 m).
## - Server: builds the Casino node when the first player goes down (its scripts stay loaded, so a rebuild is
##   ~70 ms), and frees it IDLE_FREE s after the last one left, once no table holds anyone's chips (IDLE_MAX at
##   the most: casino.gd teardown() pays back whatever is still held, the same rule as when a match starts).
##   What has to outlive it is in casino/store.gd (86'd timers, the High Rollers callout and night, the derby
##   tally, leavers' wallet keys); chips are in the server wallets.
## - Client: builds its own Casino only while the player it watches (you, or whoever you spectate) is down
##   there, behind the fade, then tells the server (s_ready): from then on the casino's RPCs reach it (part.gd
##   _peer_ok) and the casino sends it every table's state (on_join). Back up: the casino goes at once (hidden,
##   still), and is freed UNLOAD_GRACE s later (RPCs already on the way land on it, not on nothing).
## - Host (a listen server: practice, labs): one Casino serves both; it's hidden while the host is in the yard.
## - Votes and matches: the vote menu is on the HUD, so it works down here. A match load frees the whole lobby;
##   casino.gd _exit_tree pays every bet back as before. After the match everyone is in the new yard, casino closed.
##
## Labs: casino_area, casino_area_net (casino_area_lab.gd); areaprobe_yard (perf_area_lab.gd). The older casino labs
## build the casino at the start (LAB_PREBUILD) and stand the host in it, as before.

const L = preload("res://scripts/lobby/casino/layout.gd")
const Store = preload("res://scripts/lobby/casino/store.gd")
const WorldButtons = preload("res://scripts/world_buttons.gd")
const AreaLab = preload("res://scripts/lobby/casino_area_lab.gd")
const CASINO_PATH := "res://scripts/lobby/casino.gd"
const IDLE_FREE := 45.0        # server: free the casino this long after the last one left...
const IDLE_MAX := 180.0        # ...once no table holds chips; at this the latest (teardown pays them back)
var idle_free := IDLE_FREE     # (labs shorten them)
var idle_max := IDLE_MAX
const UNLOAD_GRACE := 1.5      # client: a casino you left is freed this much later
const FADE_MAX := 4.0          # client: the fade never holds black longer than this
const DOOR_COL := Color(0.85, 0.65, 0.25)
const EXIT_COL := Color(0.3, 0.85, 0.4)

var id := "casino_door"        # world-button handler id
var zones := {}                # pid -> true: in the casino (server: from the bodies; clients: from _c_zones)
var loaded := {}               # server: pid -> true, their client has the casino built (s_ready)
var keep := false              # never free it (labs that stand the host in the casino from the start)
var stats := {"builds": 0, "frees": 0, "build_ms": 0.0, "in": 0, "out": 0, "refused": 0, "ready": 0}
var _empty_t := 0.0
var _told := {}                # server: peers that have the current zones
var _casino_script: GDScript = null

# client
var _fade: ColorRect = null
var _hold_t := -1.0            # > 0: the fade stays black (loading / unloading) for at most this long
var _load_in := -1             # frames until the build (so the black frame is on screen first)
var _dying = null              # a casino we left, freed at _dying_t
var _dying_t := 0.0
var _ready_t := 0.0             # > 0: seconds before s_ready goes again (resent every READY_RESEND until _ready_ok)
var _ready_ok := false          # the server took my s_ready (_c_ready_ok)
const READY_RESEND := 1.0
var _chasers: Array = []
var _arrow: Node3D = null
var _chase_t := 0.0
var _vis_t := 0.0
var _host_vis := true
var load_ms := 0.0             # (labs) how long this client's last casino build took
var loads := 0                 # (labs) builds on this client
var unloads := 0
var entry_prof := {}           # (perf probe) where the last entry's time went: preload wait, build, hide yard...


## Labs that set up their scene inside the casino from the first tick: the casino is there from the start.
static func prebuilt_lab() -> bool:
	var lb := Net.lab.trim_suffix("_client")
	if lb.begins_with("casino_area"):
		return false
	return lb.begins_with("casino") or lb in ["drunk", "music_pick"]


## The casino's table and room scripts, loaded in the background while you're in the yard and kept for the
## life of the process: the first trip down then costs only the building (a first load() of them all was ~1 s,
## on the server too, where it would stall everyone).
static var _scripts := {}      # path -> Script
var _loading: Array = []


func _preload() -> void:
	var paths: Array = ["res://scripts/lobby/casino/wing.gd", "res://scripts/lobby/casino/back_room.gd", "res://scripts/lobby/casino/decor.gd"]
	for t in _casino_script.TABLES:
		paths.append(str(t[1]))
	for p in paths:
		if _scripts.has(p):
			continue
		if ResourceLoader.has_cached(p):
			_scripts[p] = load(p)
		elif ResourceLoader.load_threaded_request(p) == OK:
			_loading.append(p)


func _preload_poll() -> void:
	for p in _loading.duplicate():
		var st := ResourceLoader.load_threaded_get_status(p)
		if st == ResourceLoader.THREAD_LOAD_LOADED:
			_scripts[p] = ResourceLoader.load_threaded_get(p)
			_loading.erase(p)
			if _model_paths.has(p):
				Models._cache[_model_paths[p]] = _scripts[p] as PackedScene   # (Models.spawn uses it from now on)
		elif st != ResourceLoader.THREAD_LOAD_IN_PROGRESS:
			_loading.erase(p)   # (failed: the casino's own load() will say why)
	if _loading.is_empty() and not _models_asked and not Net.dedicated:
		_models_asked = true
		_preload_models()
		load("res://scripts/cards.gd").prepare_async()   # (the card faces, composed on a worker thread)


## Then the models the tables place (the slot symbols, the Cage's prizes), once their scripts are here: a model's
## first load is a disk read and a mesh upload, a few ms each inside the build.
const Models = preload("res://scripts/models.gd")
static var _models_asked := false
var _model_paths := {}         # path -> model name, loading


func _preload_models() -> void:
	var names: Array = []
	var sl = _scripts.get("res://scripts/lobby/casino/slots.gd")
	var cg = _scripts.get("res://scripts/lobby/casino/cage.gd")
	if sl != null:
		names.append_array(sl.MODEL)
	if cg != null:
		names.append_array(cg.model_names())
	for nm in names:
		var p := Models.path_of(str(nm))
		if Models._cache.has(nm) or not ResourceLoader.exists(p):
			continue
		if ResourceLoader.has_cached(p):
			Models._cache[nm] = load(p)
		elif ResourceLoader.load_threaded_request(p) == OK:
			_loading.append(p)
			_model_paths[p] = str(nm)


## Before a build: whatever is still loading in the background, wait for it here.
func _preload_finish() -> void:
	for p in _loading:
		_scripts[p] = ResourceLoader.load_threaded_get(p)
		if _model_paths.has(p) and _scripts[p] is PackedScene:
			Models._cache[_model_paths[p]] = _scripts[p]
	_loading.clear()


func build() -> void:
	_casino_script = load(CASINO_PATH)   # (kept: a rebuild doesn't load the casino's scripts again)
	_preload()
	L.build_door(self)
	_buttons()
	if not Net.dedicated:
		for i in 14:
			var b := get_node_or_null("Chaser%d" % i) as Node3D
			if b != null:
				_chasers.append(b)
		_arrow = get_node_or_null("MarqueeArrow") as Node3D
	AreaLab.attach(game)   # (--lab=casino_area*: on /root, it lives through a match and back)
	if prebuilt_lab():
		keep = true
		_make()


## Where a body stands to click the doors' handle (on the yard side of them) and the push bar (on the landing).
static func door_spot() -> Vector3:
	return L.DOOR + Vector3(0, 1.0, 1.9)


static func exit_spot() -> Vector3:
	return L.at(Vector3(0, L.LANDING_Y + 1.0, L.HALF.y - 1.3))


## The handle on the cellar doors (yard) and the push bar on the door at the top of the stairs (casino).
func _buttons() -> void:
	var B = mode.buttons
	var d := L.DOOR
	var tilt := Basis(Vector3.RIGHT, deg_to_rad(-14.0))
	var n: Vector3 = tilt * Vector3.UP
	var up: Vector3 = tilt * Vector3.FORWARD
	B.add(self, "enter", self, WorldButtons.face(d + Vector3(0, 0.6, 0.25) + n * 0.05, n, up),
		{"label": "SMUCKO'S (the casino, down the stairs)", "glyph": "SMUCKO'S", "color": DOOR_COL, "size": Vector3(1.1, 0.07, 0.3), "glyph_h": 0.12, "led": "door"})
	# its LED on the front of the concrete frame (yard side): OPEN, or 86'D and how long
	B.led(self, "door", self, WorldButtons.face(d + Vector3(0, 0.18, 1.07), Vector3(0, 0, 1), Vector3.UP),
		{"size": Vector2(0.9, 0.2), "text": "OPEN", "color": EXIT_COL, "text_h": 0.13})
	var ex := L.at(Vector3(0, L.LANDING_Y + 1.05, L.HALF.y - 0.115))
	var door := Node3D.new()
	door.name = "ExitDoor"   # (stays drawn while the yard is hidden: _hide_yard)
	add_child(door)
	B.add(self, "exit", door, WorldButtons.face(ex, Vector3(0, 0, -1), Vector3.UP),
		{"label": "BACK UP TO THE YARD", "glyph": "EXIT", "color": EXIT_COL, "size": Vector3(1.0, 0.07, 0.16), "glyph_h": 0.1})


# ------------------------------------------------------------------ the Casino node (every peer)

func casino():
	var c = mode.get("casino")
	return c if c != null and is_instance_valid(c) and not c.is_queued_for_deletion() else null


## Build the Casino under the lobby (the same path on every peer: its RPCs line up).
func _make():
	if casino() != null:
		return casino()
	if _dying != null and is_instance_valid(_dying):
		_dying.free()   # (back down before the old one went: a fresh one, with the server's state)
		_dying = null
	var tp := Time.get_ticks_usec()
	_preload_finish()
	entry_prof["preload_wait_ms"] = snappedf((Time.get_ticks_usec() - tp) / 1000.0, 0.01)
	var t0 := Time.get_ticks_usec()
	var c: Node3D = _casino_script.new()
	c.name = "Casino"
	c.mode = mode
	c.game = game
	c.area = self
	mode.add_child(c)
	c.build()
	mode.casino = c
	if game.is_server:
		if _live:
			c.server_start()
		Store.builds += 1
		stats.builds += 1
		Net.log_line("casino: open (%.0f ms)" % ((Time.get_ticks_usec() - t0) / 1000.0))
	load_ms = (Time.get_ticks_usec() - t0) / 1000.0
	entry_prof["make_ms"] = snappedf(load_ms, 0.01)
	entry_prof["build_prof"] = c.build_prof.duplicate()
	loads += 1
	stats.build_ms = load_ms
	return c


## Client: build the Casino a part at a time, BUILD_BUDGET_MS of work a frame, behind the fade (perf 2026-12-07:
## the whole build in one frame was 268 ms on the owner's PC, and the next frame ~270 ms more for first-time
## draws). It's drawn as it goes (the fade is black over it), so each new part's materials are set up in its own
## frame instead of all at once. It's mode.casino (casino()) only when it's done: until then no table processes
## and the server isn't told we're ready.
const BUILD_BUDGET_MS := 6.0
var _building = null
var _steps: Array = []
var _build_t0 := 0
var _build_frames := 0
var _wait_frames := 0


func _make_async() -> void:
	if casino() != null or _building != null:
		return
	if _dying != null and is_instance_valid(_dying):
		_dying.free()
		_dying = null
	if not _loading.is_empty():   # (still loading in the background: wait for it behind the fade, don't block on it)
		_preload_poll()
		if not _loading.is_empty():
			_load_in = 0
			_hold_t = maxf(_hold_t, 0.5)
			_wait_frames += 1
			return
	entry_prof = {"preload_wait_frames": _wait_frames}
	_wait_frames = 0
	var c: Node3D = _casino_script.new()
	c.name = "Casino"
	c.mode = mode
	c.game = game
	c.area = self
	c.process_mode = Node.PROCESS_MODE_DISABLED
	mode.add_child(c)
	_building = c
	_steps = c.build_steps()
	_build_t0 = Time.get_ticks_usec()
	_build_frames = 0


func _build_some() -> void:
	if _building == null:
		return
	if not is_instance_valid(_building):
		_building = null
		_steps.clear()
		return
	var t0 := Time.get_ticks_usec()
	while not _steps.is_empty():
		_building.run_step(_steps.pop_front())
		if (Time.get_ticks_usec() - t0) / 1000.0 >= BUILD_BUDGET_MS:
			break
	_build_frames += 1
	if not _steps.is_empty():
		return
	var c = _building
	_building = null
	c.process_mode = Node.PROCESS_MODE_INHERIT
	mode.casino = c
	var work := 0.0
	for e in c.build_prof:
		work += float(e[1])
	load_ms = work
	loads += 1
	stats.build_ms = load_ms
	entry_prof["make_ms"] = snappedf(work, 0.01)
	entry_prof["build_frames"] = _build_frames
	entry_prof["build_wall_ms"] = snappedf((Time.get_ticks_usec() - _build_t0) / 1000.0, 0.1)
	entry_prof["build_prof"] = c.build_prof.duplicate()


## A half-built casino we no longer want (back up before it was done, the lobby going away).
func _drop_building() -> void:
	if _building != null and is_instance_valid(_building):
		_building.get_parent().remove_child(_building)
		_building.queue_free()
	_building = null
	_steps.clear()


# ------------------------------------------------------------------ server

var _live := false              # server: the lobby has started (a casino built from now on starts at once)


func server_start() -> void:
	_live = true
	var c = casino()
	if c != null:
		c.server_start()   # (a lab's casino, built with the yard)


func tick(dt: float) -> void:
	if not _loading.is_empty() or (not _models_asked and not Net.dedicated):
		_preload_poll()
	for pid in Store.banned.keys():
		Store.banned[pid] = float(Store.banned[pid]) - dt
		if float(Store.banned[pid]) <= 0.0:
			Store.banned.erase(pid)
	var c = casino()
	var now := {}
	for p in mode.players():
		if _in(p, c):
			now[p.peer_id] = true
	if now != zones:
		var gone: Array = []
		for pid in zones:
			if not now.has(pid):
				gone.append(pid)
		zones = now
		for pid in gone:
			_unloaded(int(pid))
		game.snap_refresh()
		_tell_all()
	if SMOKE:
		_smoke_in()
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if not _told.has(pid) and pid != 1 and peers.has(pid):
			_told[pid] = true
			to_any(pid, "_c_zones", [zones.keys()])
	for pid in _told.keys():
		if not Net.audience().has(pid):
			_told.erase(pid)
	for pid in loaded.keys():
		if Net.spectators.has(pid) and not zones.is_empty():
			continue   # (a spectator watching someone down there: until they say they've dropped it, s_unready)
		if not zones.has(pid) or not Net.players.has(pid):
			_unloaded(int(pid))
	if not zones.is_empty() and c == null:
		c = _make()
	if c == null:
		return
	var host_in := not Net.dedicated and _host_watching()
	if not zones.is_empty() or keep or host_in:
		_empty_t = 0.0
		return
	_empty_t += dt
	if _empty_t >= idle_free and (c.held_all() == 0 or _empty_t >= idle_max):
		_free()


## In the casino: inside its walls, or in one of its seats.
func _in(p, c) -> bool:
	if L.inside(p.global_position):
		return true
	return c != null and c.seats.has(p.peer_id)


## Free the casino (server): every bet paid back or settled first (casino.gd _exit_tree -> teardown).
func _free() -> void:
	var c = casino()
	if c == null:
		return
	mode.casino = null
	Store.teardowns += 1
	stats.frees += 1
	Net.log_line("casino: closed (empty %.0f s)" % _empty_t)
	_empty_t = 0.0
	loaded.clear()
	c.get_parent().remove_child(c)   # (teardown runs now, in _exit_tree)
	c.queue_free()


func _unloaded(pid: int) -> void:
	loaded.erase(pid)
	var c = casino()
	if c != null:
		c.forget_peer(pid)


func _tell_all() -> void:
	for pid in Net.audience():
		if pid != 1:
			_told[pid] = true
			to_any(pid, "_c_zones", [zones.keys()])


## Like to_peer, but spectators too (they aren't in Net.players).
func to_any(pid: int, method: String, args: Array) -> void:
	if multiplayer.get_peers().has(pid):
		callv("rpc_id", [pid, method] + args)


## Does this peer get the casino's RPCs? (part.gd _peer_ok, for every node under the Casino.)
func peer_ok(pid: int) -> bool:
	return keep or loaded.has(pid)   # (keep: the older labs, where every peer has the casino from the start)


## tools/casino_smoke.sh (--casino-smoke): every bot client goes down the stairs (casino.gd moves them round the
## tables from there).
const SMOKE_PATH := "--casino-smoke"
var SMOKE: bool = OS.get_cmdline_user_args().has(SMOKE_PATH)
func _smoke_in() -> void:
	for p in mode.players():
		if Net.is_bot(p.peer_id) and not zones.has(p.peer_id) and not str(Net.players.get(p.peer_id, {}).get("name", "")).begins_with("Late"):
			go_in(p)


## tools/perf_mode.sh --perf-enter=S: a probed --bot client named Late* stays in the yard until it asks to go
## down (smoke runs only), so its casino entry is measured apart from its join.
@rpc("any_peer", "call_remote", "reliable")
func s_smoke_in() -> void:
	if not (multiplayer.is_server() and SMOKE):
		return
	var p = game.players_by_peer.get(multiplayer.get_remote_sender_id())
	if p != null and not zones.has(p.peer_id):
		go_in(p)


## The way down (the door button; bots and labs too). "" = gone down; else why not.
func go_in(p) -> String:
	var pid: int = p.peer_id
	if Store.banned.has(pid):
		stats.refused += 1
		return "86'd"
	if p.vehicle != null or p.knocked > 0.0:
		stats.refused += 1
		return "busy"
	var c = casino() if casino() != null else _make()
	stats["in"] += 1
	to_any(pid, "_c_fade", [])
	if pid == 1 and not Net.dedicated:
		_c_fade()
	c.enter(p)
	zones[pid] = true
	game.snap_refresh()
	_tell_all()
	return ""


## The way up (the push bar; Uncle Rick).
func go_out(p) -> void:
	var c = casino()
	stats.out += 1
	to_any(p.peer_id, "_c_fade", [])
	if p.peer_id == 1 and not Net.dedicated:
		_c_fade()
	if c != null:
		if c.seats.has(p.peer_id):
			c.stand(p, true)
		c.leave(p)
	else:
		if p.grab_target != null:
			p._release()
		mode.respawn(p, L.OUTSIDE)
	p.facing = Vector3(0, 0, 1)
	zones.erase(p.peer_id)
	_unloaded(p.peer_id)
	game.snap_refresh()
	_tell_all()


## Client -> server: my casino is built; send me the tables.
@rpc("any_peer", "call_remote", "reliable")
func s_ready() -> void:
	if not multiplayer.is_server():
		return
	var pid := multiplayer.get_remote_sender_id()
	var watcher: bool = Net.spectators.has(pid) and not zones.is_empty()   # (a spectator watching someone inside)
	if not watcher and (not zones.has(pid) or not Net.players.has(pid)):
		return
	var c = casino() if casino() != null else _make()
	loaded[pid] = true
	stats.ready += 1
	c.forget_peer(pid)   # (its next _sync sends everything: on_join + my state)
	to_any(pid, "_c_ready_ok", [])


## Client -> server: a spectator's casino is gone (they watch someone in the yard now): no more table RPCs.
@rpc("any_peer", "call_remote", "reliable")
func s_unready() -> void:
	if not multiplayer.is_server():
		return
	var pid := multiplayer.get_remote_sender_id()
	if Net.spectators.has(pid):
		_unloaded(pid)


## Server -> client: s_ready landed (the client stops resending it).
@rpc("authority", "call_remote", "reliable")
func _c_ready_ok() -> void:
	_ready_ok = true


# ------------------------------------------------------------------ world buttons (server)

func button_enabled(pid: int, bid: String) -> bool:
	return bid != "enter" or not Store.banned.has(pid)


func button_refused(pid: int, bid: String, why: String) -> void:
	if bid == "enter" and why == "disabled":
		mode.buttons.flash(pid, id, "door", "86'D  %d" % ceili(float(Store.banned.get(pid, 0.0))), 1.4)


func on_button(pid: int, bid: String) -> void:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return
	if bid == "enter" and not zones.has(pid):
		var why := go_in(p)
		if why == "86'd":
			button_refused(pid, bid, "disabled")
	elif bid == "exit" and zones.has(pid):
		go_out(p)


# ------------------------------------------------------------------ the lobby's hooks

## A body's zone for snapshots: "casino" or "yard" ("" = everyone gets it).
func zone_of_entity(n) -> String:
	if n.has_meta("is_player"):
		return "casino" if zones.has(int(n.peer_id)) else "yard"
	if n.has_meta("zone"):
		return str(n.get_meta("zone"))
	var d = n.get("data")
	if d is Dictionary and str(d.get("zone", "")) == "casino":
		return "casino"
	return "yard"


## A peer's zone ("" = a spectator: everything).
func zone_of_peer(pid: int) -> String:
	if not game.players_by_peer.has(pid):
		return ""
	return "casino" if zones.has(pid) else "yard"


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_zones(ids: Array) -> void:
	if game.is_server:
		return   # (the host has the server's own)
	var z := {}
	for pid in ids:
		z[int(pid)] = true
	zones = z


@rpc("authority", "call_remote", "reliable")
func _c_fade() -> void:
	if game == null or game.hud == null:
		return
	if _fade == null or not is_instance_valid(_fade):
		_fade = ColorRect.new()
		_fade.name = "CasinoFade"
		_fade.color = Color(0, 0, 0, 1)
		_fade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		_fade.mouse_filter = Control.MOUSE_FILTER_IGNORE
		game.hud.add_child(_fade)
	_fade.modulate.a = 1.0
	_hold_t = FADE_MAX


## Whose view this client draws: mine, or the player I'm spectating.
func _viewer() -> int:
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	if game.rig != null and int(game.rig.watch_peer) != 0:
		pid = int(game.rig.watch_peer)
	return pid


func viewer_in() -> bool:
	return zones.has(_viewer())


func _host_watching() -> bool:
	return zones.has(_viewer())


func _process(dt: float) -> void:
	if (not _loading.is_empty() or not _models_asked) and game != null and not game.is_server:
		_preload_poll()
	if Net.dedicated or game == null or game.mode != mode:
		return
	_marquee(dt)
	var host: bool = game.is_server
	var want := viewer_in()
	var c = casino()
	if keep:
		pass   # (the older labs: every peer built it with the yard and keeps it, as before 2026-12-05)
	elif host:
		# (one Casino serves the server and the host's view: hidden while the host is in the yard)
		if c != null and c.visible != want:
			c.visible = want
	else:
		if want and c == null and _load_in < 0 and _building == null:
			_c_fade()
			_load_in = 2   # (two frames: the black is on screen before the build starts)
			_ready_t = 0.0
			_ready_ok = false
		elif not want and c != null:
			_leave_local(c)
		elif not want and _building != null:
			_drop_building()
		if _load_in >= 0:
			_load_in -= 1
			if _load_in < 0 and viewer_in():
				_make_async()
				_ready_t = 0.0
				_ready_ok = false
		if _building != null:
			_build_some()
			_hold_t = maxf(_hold_t, 0.5)   # (the fade stays black until it's built)
		# "my casino is built" (casino() is set once the last part is in): again every READY_RESEND s until the
		# server says it took it (one dropped or early s_ready used to leave you in a casino that never got a
		# table: v0.25.2 review). A spectator watching someone down there sends it too (they got an empty casino).
		if want and casino() != null and not _ready_ok and (zones.has(Net.my_id()) or Net.spectating):
			_ready_t -= dt
			if _ready_t <= 0.0:
				_ready_t = READY_RESEND
				rpc_id(1, "s_ready")
	if _dying != null:
		_dying_t -= dt
		if _dying_t <= 0.0:
			if is_instance_valid(_dying):
				_dying.queue_free()
			_dying = null
	if c == null and casino() == null:
		AudioS.music("lobby")   # (the casino picks its music while it's here: scripts/music.gd)
	_vis_t -= dt
	if _vis_t <= 0.0:
		_vis_t = 0.2
		var tz := Time.get_ticks_usec()
		_show_zone(want)
		entry_prof["show_zone_ms"] = maxf(float(entry_prof.get("show_zone_ms", 0.0)), snappedf((Time.get_ticks_usec() - tz) / 1000.0, 0.01))
	if want != _yard_off and (want == false or casino() != null):
		var th := Time.get_ticks_usec()
		_hide_yard(want)
		if want:
			entry_prof["hide_yard_ms"] = snappedf((Time.get_ticks_usec() - th) / 1000.0, 0.01)
	_fade_tick(dt, want)


## Back up the stairs: the casino goes from the screen and from processing now, from memory a moment later.
func _leave_local(c) -> void:
	mode.casino = null
	_ready_ok = false
	if Net.spectating and multiplayer.has_multiplayer_peer():
		rpc_id(1, "s_unready")
	c.visible = false
	c.process_mode = Node.PROCESS_MODE_DISABLED
	c.client_leave()
	_dying = c
	_dying_t = UNLOAD_GRACE
	unloads += 1
	_c_fade()


## Down in the casino the yard isn't drawn (160 m away behind the casino's walls, but in the camera's view
## toward the north: ~950 draw calls for nothing). Bodies are _show_zone's.
var _yard_off := false
var _yard_hidden: Array = []


func _hide_yard(off: bool) -> void:
	_yard_off = off
	if not off:
		for n in _yard_hidden:
			if is_instance_valid(n):
				(n as Node3D).visible = true
		_yard_hidden.clear()
		return
	var ents := {}
	for e in game.entities.values():
		ents[e] = true
	for n in mode.get_children():
		if n == casino() or ents.has(n) or not (n is Node3D):
			continue
		var list: Array = n.get_children() if n == self else [n]
		for k in list:
			if k is Node3D and (k as Node3D).visible and k.name != "ExitDoor":
				(k as Node3D).visible = false
				_yard_hidden.append(k)


## Bodies in the other place are hidden (they stop getting updates there: they'd stand still where they left).
func _show_zone(mine_in: bool) -> void:
	for p in game.players_by_peer.values():
		if is_instance_valid(p):
			var vis: bool = zones.has(int(p.peer_id)) == mine_in
			if p.visible != vis:
				p.visible = vis
	for e in game.entities.values():
		if is_instance_valid(e) and not e.has_meta("is_player") and zone_of_entity(e) == "casino":
			if e.visible != mine_in:
				e.visible = mine_in


func _fade_tick(dt: float, want: bool) -> void:
	if _fade == null or not is_instance_valid(_fade):
		return
	if _hold_t > 0.0:
		_hold_t -= dt
		var me = game.players_by_peer.get(_viewer())
		var there: bool = me != null and is_instance_valid(me) and L.inside(me.global_position) == want
		var built: bool = (casino() != null) == want or game.is_server
		if there and built and _load_in < 0:
			_hold_t = 0.0
		else:
			_fade.modulate.a = 1.0
			return
	if _fade.modulate.a > 0.0:
		_fade.modulate.a = maxf(0.0, _fade.modulate.a - dt * 2.5)


## The marquee over the cellar doors: chaser bulbs and the blinking arrow.
func _marquee(dt: float) -> void:
	_chase_t += dt
	var k := int(_chase_t * 8.0)
	for i in _chasers.size():
		(_chasers[i] as Node3D).visible = (i + k) % 3 != 0
	if _arrow != null:
		_arrow.visible = int(_chase_t * 2.0) % 2 == 0


## The doors' LED for me: OPEN, or 86'D and how long (the server's flash covers a refused click).
func led_text(lid: String):
	if lid != "door":
		return null
	var s: float = float(_my_ban)
	if s > 0.0:
		return ["86'D  %d" % ceili(s), Color(1, 0.35, 0.3)]
	return ["OPEN", EXIT_COL]


var _my_ban := 0.0


@rpc("authority", "call_remote", "reliable")
func _c_ban(secs: float) -> void:
	_my_ban = secs


func button_lit(bid: String) -> bool:
	return bid != "enter" or _my_ban <= 0.0


func _physics_process(dt: float) -> void:
	super(dt)
	if _my_ban > 0.0:
		_my_ban = maxf(0.0, _my_ban - dt)


## Server: tell a player their 86'd time (the doors' LED counts it down on their screen).
func send_ban(pid: int) -> void:
	var s := float(Store.banned.get(pid, 0.0))
	if pid == Net.my_id() and not Net.dedicated:
		_c_ban(s)
	else:
		to_any(pid, "_c_ban", [s])


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE:
		load("res://scripts/cards.gd")._wait_prepared()   # join the card-face worker: an un-waited task aborted the client on quit (PC bisect 2026-12-07)
		if _building != null and is_instance_valid(_building):
			_building.queue_free()
		if _fade != null and is_instance_valid(_fade):
			_fade.queue_free()
		if _dying != null and is_instance_valid(_dying):
			_dying.queue_free()
