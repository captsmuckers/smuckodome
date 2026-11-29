extends Node
## Spectator view (child of Game on a client that joined with --spectate / "Watch only" / Watch bots).
## A spectator is a connected peer with NO body. The server keeps it in Net.spectators, never in Net.players,
## so modes, teams, rounds, IT rotation, votes, the end-match vote and payouts never see it; broadcasts go to
## Net.audience() (players + spectators).
##   Follow (orbit) camera: mouse orbits / wheel zooms as usual. Left/Right or Q/E (pad: LB/RB) cycle players,
##   1-9 / 0 jump to a player. F (pad: X) toggles the free-fly camera:
##   WASD / left stick move, mouse / right stick look, Space / Ctrl up / down, Shift fast.
## Also: the server-side helpers for spectators and for --bot clients, and the --lab=spectate* scenarios.

const Controls = preload("res://scripts/controls.gd")
const Watch = preload("res://scripts/watch.gd")
const FREE_SPEED := 9.0

var game
var want := 0          # the player you picked (kept through mode changes if they come back)
var target := 0        # who the camera follows right now (0 = nobody: the mode's overview)
var free := false
var free_cam: Camera3D
var _yaw := 0.0
var _pitch := 0.0
var _label: Label
var _layer: CanvasLayer
var _free_at := -1.0


func _ready() -> void:
	name = "Spectator"
	game = get_parent()
	free_cam = Camera3D.new()
	free_cam.fov = 62
	add_child(free_cam)
	_layer = CanvasLayer.new()
	_layer.layer = 5
	add_child(_layer)
	_label = Label.new()
	_label.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT   # top right: the bottom belongs to prompts
	_label.vertical_alignment = VERTICAL_ALIGNMENT_TOP
	_label.offset_right = -18
	_label.offset_top = 12
	_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_label.add_theme_font_size_override("font_size", 16)
	_label.add_theme_constant_override("outline_size", 8)
	_label.add_theme_color_override("font_outline_color", Color.BLACK)
	_label.add_theme_color_override("font_color", Color(0.75, 0.95, 1.0))
	_layer.add_child(_label)
	if OS.get_cmdline_user_args().has("--no-hud"):
		_layer.visible = false
	_free_at = 2.5 if OS.get_cmdline_user_args().has("--free-cam") else -1.0   # once the follow cam has settled


func _exit_tree() -> void:
	Watch.stop()   # Watch bots: leaving / quitting takes the local server and bots with it
	if not Net.lab.begins_with("spectate"):
		Net.spectating = false


func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST:
		Watch.stop()


## Everyone with a body, in a stable order (peer ids; CPU racers and lab bots too).
func targets() -> Array:
	var ids: Array = []
	if game == null:
		return ids
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if is_instance_valid(p) and not p.is_queued_for_deletion():
			ids.append(pid)
	ids.sort()
	return ids


func cycle(d: int) -> void:
	var ids := targets()
	if ids.is_empty():
		return
	var i := ids.find(target)
	want = ids[posmod(i + d, ids.size())] if i >= 0 else ids[0 if d >= 0 else ids.size() - 1]
	set_free(false)
	_retarget()


func jump_to(i: int) -> void:
	var ids := targets()
	if i >= 0 and i < ids.size():
		want = ids[i]
		set_free(false)
		_retarget()


func _retarget() -> void:
	var ids := targets()
	target = want if ids.has(want) else (ids[0] if not ids.is_empty() else 0)
	if game != null and game.rig != null:
		game.rig.watch_peer = target if target != 0 else -1   # -1: no body to follow, the rig shows the overview


func set_free(on: bool) -> void:
	if game == null or game.rig == null or on == free:
		return
	free = on
	if on:
		var cur := get_viewport().get_camera_3d()
		var xf: Transform3D = cur.global_transform if cur != null else game.rig.cam.global_transform
		free_cam.global_transform = xf
		var fwd := -xf.basis.z
		_yaw = atan2(-fwd.x, -fwd.z)
		_pitch = asin(clampf(fwd.y, -1.0, 1.0))
		free_cam.current = true
	else:
		game.rig.cam.current = true


## One step of free flight. dir: x right, y up, z back (camera space, y is world up).
func free_move(dir: Vector3, fast: bool, dt: float) -> void:
	var b := Basis(Vector3.UP, _yaw) * Basis(Vector3.RIGHT, _pitch)
	var v: Vector3 = b * Vector3(dir.x, 0, dir.z) + Vector3.UP * dir.y
	free_cam.global_position += v.limit_length(1.0) * FREE_SPEED * (3.0 if fast else 1.0) * dt
	free_cam.global_basis = b


func _blocked() -> bool:
	return game == null or (game.hud != null and game.hud.blocking()) or not get_window().has_focus()


func _input(e: InputEvent) -> void:
	# Spectators don't vote: the vote menu would look like it works and do nothing.
	if Net.spectating and e.is_action_pressed("vote") and game != null and game.mode_id == "lobby" and game.hud != null and not game.hud.blocking():
		game.hud.announce("Spectators can't vote: the players pick the next game")
		get_viewport().set_input_as_handled()


func _unhandled_input(e: InputEvent) -> void:
	if game == null or (game.hud != null and game.hud.blocking()):
		return
	if e is InputEventKey and e.pressed and not e.echo:
		var k: int = e.physical_keycode
		if k == KEY_F:
			set_free(not free)
		elif k == KEY_E or (k == KEY_RIGHT and not free):
			cycle(1)
		elif k == KEY_Q or (k == KEY_LEFT and not free):
			cycle(-1)
		elif k >= KEY_1 and k <= KEY_9:
			jump_to(k - KEY_1)
		elif k == KEY_0:
			jump_to(9)
	elif e is InputEventJoypadButton and e.pressed:
		if e.button_index == JOY_BUTTON_RIGHT_SHOULDER:
			cycle(1)
		elif e.button_index == JOY_BUTTON_LEFT_SHOULDER:
			cycle(-1)
		elif e.button_index == JOY_BUTTON_X:
			set_free(not free)
	elif free and e is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var sens: float = game.rig.sens if game.rig != null else 0.25
		var rel: Vector2 = e.relative.limit_length(120.0)
		_yaw -= deg_to_rad(rel.x * sens)
		_pitch = clampf(_pitch - deg_to_rad(rel.y * sens), deg_to_rad(-89), deg_to_rad(89))


func _process(dt: float) -> void:
	if game == null or game.mode == null:
		return
	_retarget()
	if _free_at > 0.0:
		_free_at -= dt
		if _free_at <= 0.0:
			set_free(true)
	if free:
		if not _blocked():
			var look := Input.get_vector("look_left", "look_right", "look_up", "look_down")
			_yaw -= deg_to_rad(look.x * 120.0 * dt)
			_pitch = clampf(_pitch - deg_to_rad(look.y * 80.0 * dt), deg_to_rad(-89), deg_to_rad(89))
			var mv := Input.get_vector("move_left", "move_right", "move_up", "move_down")
			var up := (1.0 if Input.is_physical_key_pressed(KEY_SPACE) or Input.is_action_pressed("jump") else 0.0) \
				- (1.0 if Input.is_physical_key_pressed(KEY_CTRL) or Input.is_action_pressed("brake") else 0.0)
			free_move(Vector3(mv.x, up, mv.y), Input.is_physical_key_pressed(KEY_SHIFT) or Input.is_action_pressed("sprint"), dt)
		else:
			free_move(Vector3.ZERO, false, dt)
	_label.text = overlay_text()


func overlay_text() -> String:
	var pad := Controls.using_pad   # word the hints for the device in use
	if free:
		return "SPECTATING  ·  FREE CAMERA\n" + ("left stick move  ·  right stick look  ·  X / LB / RB: follow a player" if pad else
			"WASD move  ·  mouse look  ·  Space / Ctrl up, down\nShift fast  ·  F or Q / E: follow a player")
	var ids := targets()
	if target == 0 or ids.is_empty():
		return "SPECTATING  ·  waiting for players...\n" + ("X: free camera   ·   Start: menu" if pad else "F: free camera   ·   Esc: menu")
	var p = game.players_by_peer.get(target)
	var who: String = str(p.pname) if p != null and is_instance_valid(p) else "?"
	return "SPECTATING  ·  watching %s  (%d / %d)\n" % [who, ids.find(target) + 1, ids.size()] + (
		"LB / RB: next player  ·  X: free camera  ·  right stick orbits" if pad else
		"← → or Q / E: next player  ·  1-9: jump to\nF: free camera  ·  mouse orbits, wheel zooms")


# ------------------------------------------------------------------ server side

## A spectator connected: send it what a late joiner gets (the mode, everything spawned), but no body.
static func server_welcome(g, pid: int) -> void:
	if not g.multiplayer.get_peers().has(pid) or g.mode == null:
		return   # (lab: a pretend spectator)
	g.rpc_id(pid, "_c_load_mode", g.mode_id)
	for id in g.spawn_log:
		var s: Array = g.spawn_log[id]
		g.rpc_id(pid, "_c_spawn", id, s[0], s[1], s[2])
	if g.mode.has_method("on_spectator_joined"):
		g.mode.on_spectator_joined(pid)   # modes that send late joiners extra state (kart: the track)
	g.announce("%s is watching" % str(Net.spectators.get(pid, {}).get("name", "Someone")))


static var _bot_t := 0.0
static var _bot_mode := 0


## --bot clients: when the mode has a bot_input() (every round-based add-on game), the server plays them
## with it, like the in-process lab bots, instead of using their random key mashing.
static func drive_net_bots(g, dt: float) -> void:
	if g.mode == null or not g.mode.has_method("bot_input"):
		return
	if _bot_mode != g.mode.get_instance_id():
		_bot_mode = g.mode.get_instance_id()
		_bot_t = 0.0
	_bot_t += dt
	for pid in Net.players:
		if Net.is_bot(pid) and g.players_by_peer.has(pid):
			var i = g.mode.bot_input(pid, _bot_t)
			g.inputs[pid] = i if i is Dictionary else {}


## Modes whose own AI plays a --bot client's slot (lunch / ltw / tltw: `or Net.is_bot(pid)` in their _bots_tick).
const SELF_DRIVEN := ["lunch", "ltw", "tltw"]


static func bot_driven(g, pid: int) -> bool:
	return Net.is_bot(pid) and g.mode != null and g._state == "play" and (g.mode.has_method("bot_input") or g.mode_id in SELF_DRIVEN)


# ------------------------------------------------------------------ --lab=spectate* (run on the host)
## spectate (lobby): a spectator gets no body and doesn't count for votes / end-match votes / roster.
## spectate_teams (tug): teams and player lists ignore the spectator.
## spectate_rounds (hose_down, 1 vs All): IT rotation and round players ignore the spectator.
## spectate_cycle (lab): Left/Right cycling, number keys, free-fly camera.
const SPEC := 951
var _lab_t := 0.0
var _lab_step := 0
var _lab_m := {}


func _physics_process(dt: float) -> void:
	if not Net.lab.begins_with("spectate") or not game.is_server or game.mode == null:
		return
	_lab_t += dt
	if _lab_step == 0 and _lab_t > 0.5 and game.players_by_peer.has(1):
		_lab_step = 1
		for k in 3:
			var pid := 901 + k
			if Net.lab == "spectate_rounds":   # bodies only, like round_mode's lab bots (add-ons RPC every Net.players peer)
				var d: Dictionary = game.mode.spawn_data(pid)
				d.merge({"peer": pid, "name": "Bot%d" % k, "color": Color.GRAY})
				game.mode.on_player_spawned(game.spawn("player", game.mode.spawn_point(pid, k + 1) + Vector3.UP, d))
				continue
			Net.players[pid] = {"name": "Bot%d" % k, "color": Color.GRAY, "seq": 100 + k}
			game.spawn_player(pid)
		Net.add_spectator(SPEC, "Watcher")
		game.spawn_player(SPEC)   # must do nothing
	elif _lab_step == 1 and _lab_t > (6.0 if Net.lab == "spectate_rounds" else 1.5):
		_lab_step = 2
		_lab_check()


func _lab_check() -> void:
	var m := _lab_m
	var ok := true
	m["body"] = game.players_by_peer.has(SPEC)
	m["in_players"] = Net.players.has(SPEC)
	m["in_audience"] = Net.audience().has(SPEC)
	m["bodies"] = game.players_by_peer.size()
	m["mode_players"] = game.mode.players().size()
	m["endvote_voters"] = game._endvote_voters()
	var voters := 1 if Net.lab == "spectate_rounds" else 4
	ok = ok and not m.body and not m.in_players and m.in_audience and m.bodies == 4 and m.mode_players == 4 and m.endvote_voters == voters
	match Net.lab:
		"spectate":
			game.mode.cast(SPEC, "tug")
			for pid in [1, 901, 902, 903]:
				game.mode.cast(pid, "tug")
			game.mode._tally(0.01)
			m["votes"] = game.mode.votes.size()
			m["voted"] = game.mode.voted
			m["total"] = game.mode.total
			m["closing"] = game.mode.countdown >= 0.0
			ok = ok and not game.mode.votes.has(SPEC) and m.voted == 4 and m.total == 4 and m.closing
		"spectate_teams":
			var t0: int = game.mode.team_players(0).size()
			var t1: int = game.mode.team_players(1).size()
			m["teams"] = [t0, t1]
			m["spec_team"] = game.mode.teams.has(SPEC)
			ok = ok and t0 + t1 == 4 and absi(t0 - t1) <= 1 and not m.spec_team
		"spectate_rounds":
			m["phase"] = game.mode.phase
			m["round"] = game.mode.round_n
			m["its"] = game.mode.it_ids()
			m["everyone"] = game.mode.everyone().size()
			ok = ok and not (m.its as Array).has(SPEC) and (m.its as Array).size() >= 1 and m.everyone == 4 and m.round >= 1
		"spectate_cycle":
			var seen: Array = []
			want = 0
			_retarget()
			seen.append(target)
			for k in 4:
				cycle(1)
				seen.append(game.rig.watch_peer)
			cycle(-1)
			var back: int = game.rig.watch_peer
			jump_to(2)
			var jumped: int = game.rig.watch_peer
			m["seen"] = seen
			m["back"] = back
			m["jump3"] = jumped
			ok = ok and seen == [1, 901, 902, 903, 1] and back == 903 and jumped == 902
			set_free(true)
			var p0: Vector3 = free_cam.global_position
			for k in 60:
				free_move(Vector3(0, 0, -1), false, 1.0 / 60.0)
			var fwd := free_cam.global_position.distance_to(p0)
			for k in 30:
				free_move(Vector3(0, 1, 0), true, 1.0 / 60.0)
			m["free_current"] = free_cam.current
			m["free_moved"] = snappedf(fwd, 0.01)
			m["free_up"] = snappedf(free_cam.global_position.y - p0.y, 0.01)
			set_free(false)
			m["follow_current"] = game.rig.cam.current
			ok = ok and m.free_current and absf(fwd - FREE_SPEED) < 0.2 and m.free_up > 10.0 and m.follow_current
			m["overlay"] = overlay_text().get_slice("\n", 0)
	m["ok"] = ok
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	get_tree().quit()
