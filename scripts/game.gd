extends Node
## The match. Lives at /root/Main/Game on every peer.
## Server: simulates all physics, runs the mode, sends snapshots + HUD.
## Clients: send inputs, show puppets that follow snapshots.

const HudScript = preload("res://scripts/ui/hud.gd")
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")
const Intros = preload("res://scripts/intros.gd")
const CameraRig = preload("res://scripts/camera_rig.gd")
const Lighting = preload("res://scripts/lighting.gd")
const ChatScript = preload("res://scripts/chat.gd")
const VoiceScript = preload("res://scripts/voice.gd")
const BugsScript = preload("res://scripts/bugs.gd")
const Spectator = preload("res://scripts/spectator.gd")
const Bots = preload("res://scripts/bots.gd")
const Build = preload("res://scripts/build.gd")
var rig = null
const KINDS := {
	"player": preload("res://scripts/entities/player.gd"),
	"prop": preload("res://scripts/entities/prop.gd"),
	"kinematic": preload("res://scripts/entities/kinematic.gd"),
	"vehicle": preload("res://scripts/entities/vehicle.gd"),
}
const Registry = preload("res://scripts/registry.gd")
const Teams = preload("res://scripts/teams.gd")
const Results = preload("res://scripts/results.gd")   # the end-of-match results card data
const Records = preload("res://scripts/records.gd")   # per-game records (the pre-match screen's MORE)
const MODES := {
	"lobby": preload("res://scripts/modes/lobby.gd"),
	"moving": preload("res://scripts/modes/moving_day.gd"),
	"elevator": preload("res://scripts/modes/elevator.gd"),
	"bombs": preload("res://scripts/modes/bomb_squad.gd"),
	"derby": preload("res://scripts/modes/cart_derby.gd"),
	"hottub": preload("res://scripts/modes/hot_tub_rally.gd"),
	"bridge": preload("res://scripts/modes/tape_bridge.gd"),
	"fire": preload("res://scripts/modes/firefighters.gd"),
	"tug": preload("res://scripts/modes/tug_of_war.gd"),
	"siege": preload("res://scripts/modes/neighbor_siege.gd"),
	"lunch": preload("res://scripts/modes/lunch_wars.gd"),
	"kart": preload("res://scripts/modes/kart_race.gd"),
	"paintball": preload("res://scripts/modes/paintball.gd"),
	"tltw": preload("res://scripts/modes/team_line_tower_wars.gd"),
	"ltw": preload("res://scripts/modes/line_tower_wars.gd"),
	"lab": preload("res://scripts/modes/lab.gd"),
}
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


func _ready() -> void:
	is_server = multiplayer.is_server()
	if Net.dedicated:
		get_tree().physics_interpolation = false   # nothing is drawn: skip the per-frame interpolation work
	else:
		var ig := InterpGuard.new()
		ig.game = self
		add_child(ig)
	world = Node3D.new()
	world.name = "World"
	add_child(world)
	if not Net.dedicated:
		_setup_view()
	if is_server:
		Net.look_changed.connect(_on_look_changed)
		Net.player_joined.connect(_on_player_joined)
		Net.player_left.connect(_on_player_left)
		Net.spectator_joined.connect(_on_spectator_joined)
		var first := Net.start_mode if has_mode(Net.start_mode) else "lobby"
		if Net.lab.begins_with("bots_"):
			Net.short_rounds = true   # (scripts/bots_lab.gd: start, bots move, the match ends: short clocks, no pre-game)
		server_load_mode(first)
		if Net.lab == "walls" or Net.lab.begins_with("walls_"):   # wall audit (scripts/wall_audit.gd): works in every mode
			var wa: Node = load("res://scripts/wall_audit.gd").new()
			wa.set("game", self)
			add_child(wa)
		if Net.lab.begins_with("hitbox_") or "--show-hitboxes" in OS.get_cmdline_user_args():   # collider vs mesh audit (scripts/hitbox_audit.gd), or its overlay for screenshots
			var ha: Node = load("res://scripts/hitbox_audit.gd").new()
			ha.set("show", not Net.lab.begins_with("hitbox_"))
			ha.set("game", self)
			add_child(ha)
		if Net.lab.begins_with("payout") or Net.lab.begins_with("team_id_"):   # scripts/payout_lab.gd
			var pl: Node = load("res://scripts/payout_lab.gd").new()
			pl.set("game", self)
			add_child(pl)
		if Net.lab == "records":   # the records store (scripts/records_lab.gd)
			var rcl: Node = load("res://scripts/records_lab.gd").new()
			rcl.set("game", self)
			add_child(rcl)
		if Net.lab.begins_with("results_card") or Array(OS.get_cmdline_user_args()).any(func(a): return str(a).begins_with("--results-shot=")):
			var rl: Node = load("res://scripts/results_lab.gd").new()   # the results card lab / screenshots
			rl.set("game", self)
			add_child(rl)
	if Net.lab.begins_with("bots_"):   # BOTS ON / OFF in every mode (scripts/bots_lab.gd)
		var bl: Node = load("res://scripts/bots_lab.gd").new()
		bl.set("game", self)
		add_child(bl)
	if Net.lab.ends_with("_settings") and load("res://scripts/mode_settings_lab.gd").handles(Net.lab):   # <mode>_settings: a pre-match setting changes the game
		var msl: Node = load("res://scripts/mode_settings_lab.gd").new()
		msl.set("game", self)
		add_child(msl)
	if Net.lab.begins_with("feel_"):   # the platformer feel in every mode (scripts/feel_lab.gd)
		var fl: Node = load("res://scripts/feel_lab.gd").new()
		fl.set("game", self)
		add_child(fl)
	if Net.lab.begins_with("profile_"):   # movement / camera profiles (scripts/feel/profile_lab.gd)
		var pfl: Node = load("res://scripts/feel/profile_lab.gd").new()
		pfl.name = "ProfileLab"
		pfl.set("game", self)
		add_child(pfl)
	if Net.lab in ["smooth_motion", "smooth_client"]:   # 120 fps render vs 60 Hz physics (scripts/smooth_lab.gd)
		var sl: Node = load("res://scripts/smooth_lab.gd").new()
		sl.name = "SmoothLab"
		sl.set("game", self)
		add_child(sl)
	if Net.lab.begins_with("mirror_looks"):   # the mirror's Body / Hats buttons, host + a --join client (scripts/mirror_lab.gd)
		var ml: Node = load("res://scripts/mirror_lab.gd").new()
		ml.name = "MirrorLab"
		ml.set("game", self)
		add_child(ml)
	# Text + voice chat (scripts/chat.gd, scripts/voice.gd): on every peer, the server relays.
	for s in [["Chat", ChatScript], ["Voice", VoiceScript], ["Bugs", BugsScript]]:   # Bugs: bug reports + unstuck (scripts/bugs.gd)
		var n: Node = s[1].new()
		n.name = s[0]
		n.game = self
		add_child(n)


func _setup_view() -> void:
	# Sky, sun, ambient, fog, AO and colour grade: scripts/lighting.gd (quality from Settings > Video).
	Lighting.setup(self)
	rig = CameraRig.new()
	rig.game = self
	add_child(rig)
	cam = rig.cam
	hud = HudScript.new()
	add_child(hud)
	if (Net.spectating and not is_server) or Net.lab.begins_with("spectate"):
		add_child(Spectator.new())   # follow / free-fly camera + overlay (scripts/spectator.gd)


# ------------------------------------------------------------------ modes

## Built-in modes (MODES) plus add-on games from games/<id>/ (scripts/registry.gd).
func has_mode(id: String) -> bool:
	return MODES.has(id) or Registry.has(id)


func mode_script(id: String) -> GDScript:
	return MODES[id] if MODES.has(id) else Registry.script_of(id)


func request_mode(id: String) -> void:
	_pending_mode = id


func server_load_mode(id: String) -> void:
	_state = "play"
	# Practice in and out, a practice restart, a level setting's switch: the same teams (scripts/prematch.gd).
	var keep_plan = mode.team_plan.duplicate() if mode != null and prematch.keeps_plan() and id == mode_id else null
	prematch.before_load(id)   # the pre-match settings: open them, then the level rows (DEFAULT MAP, BOTS)
	Records.match_start(id)   # (everyone's wallet key now: a player who leaves before the results keeps them)
	if mode != null and mode_id != "lobby" and keep_plan == null:
		Teams.remember_teams(mode.teams, Net.players)   # so the next team game mixes people up
	_bcast("_c_load_mode", [id])
	_c_load_mode(id)
	if Net.short_rounds and mode.time_left > 0:
		mode.time_left = 15.0
	# Fresh teams that avoid recent teammates (scripts/teams.gd): mode.team_of() uses the plan, and
	# spawning in plan order (RED, BLUE, RED...) makes modes' own "smaller team" rules agree with it.
	var order: Array = Net.players.keys()
	replay_level = ""   # (read by the mode's build_static: the practice round's level again)
	if id != "lobby":
		mode.team_plan = keep_plan if keep_plan != null else Teams.plan_peers(Net.players)
		order = Teams.spawn_order(mode.team_plan)
		for pid in Net.players:   # (a kept plan misses people who joined during the pre-game / practice)
			if not order.has(pid):
				order.append(pid)
	mode.server_start()
	for pid in order:
		spawn_player(pid)
	Bots.fill(self)   # BOTS ON (the yard's BOTS box): filler for games without their own (scripts/bots.gd)
	Net.log_line("Mode: %s" % mode.title)
	# The pre-match screen first (scripts/prematch.gd): settings, ready-up, practice.
	if prematch.wanted(id):
		prematch.begin()


@rpc("authority", "call_remote", "reliable")
func _c_load_mode(id: String) -> void:
	if mode:
		mode.free()
	entities.clear()
	players_by_peer.clear()
	if is_server:
		spawn_log.clear()
	mode_id = id
	_prematch_import()
	mode = mode_script(id).new()
	mode.name = "Mode_" + id   # (per mode: a stale unreliable RPC from the last mode can't land on this one's methods)
	mode.game = self
	world.add_child(mode)
	mode.build_static()
	Lighting.for_mode(get_tree(), id, mode)
	if rig != null:
		rig.reset_for(mode)
	Audio.music(Audio.Music.set_for(id, mode))   # scripts/music.gd
	if hud:
		hud.show_results("")
	if cam:
		cam.global_position = mode.cam_focus + mode.cam_offset


# ------------------------------------------------------------------ entities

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
	n.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_ON   # drawn between ticks (main.gd)
	n.transform = xf   # place it before it enters the physics space, or it starts at the origin for a step
	mode.add_child(n)
	n.global_transform = xf
	n.reset_physics_interpolation()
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


func spawn_player(pid: int) -> void:
	if not Net.players.has(pid) or players_by_peer.has(pid):
		return
	var info: Dictionary = Net.players[pid]
	var idx := Net.players.keys().find(pid)
	var d := {"peer": pid, "name": info.name, "color": info.color, "look": info.get("look", ""), "outfit": info.get("outfit", {})}
	d.merge(mode.spawn_data(pid), true)
	var p := spawn("player", mode.spawn_point(pid, idx), d)
	mode.on_player_spawned(p)


## A new look in the lobby: swap the player's body where they stand (other modes: next spawn).
func _on_look_changed(pid: int) -> void:
	if not is_server or mode_id != "lobby" or not players_by_peer.has(pid):
		return
	var old = players_by_peer[pid]
	var xf: Transform3D = Transform3D(Basis(Vector3.UP, old.global_rotation.y), old.global_position + Vector3.UP * 0.1)
	despawn(old.eid)
	var info: Dictionary = Net.players[pid]
	var d := {"peer": pid, "name": info.name, "color": info.color, "look": info.get("look", ""), "outfit": info.get("outfit", {})}
	d.merge(mode.spawn_data(pid), true)
	var p := spawn("player", xf, d)
	mode.on_player_spawned(p)
	fx("poof", xf.origin + Vector3.UP, 0.8)


func _on_player_joined(pid: int) -> void:
	if pid == 1:
		return
	rpc_id(pid, "_c_load_mode", mode_id)
	for id in spawn_log:
		var s: Array = spawn_log[id]
		rpc_id(pid, "_c_spawn", id, s[0], s[1], s[2])
	spawn_player(pid)
	announce("%s joined" % Net.players[pid].name)


## A watcher: the same catch-up a late joiner gets, but no body (scripts/spectator.gd).
func _on_spectator_joined(pid: int) -> void:
	Spectator.server_welcome(self, pid)


func _on_player_left(pid: int) -> void:
	if players_by_peer.has(pid):
		var p = players_by_peer[pid]
		p.knock(0.0)
		despawn(p.eid)
	inputs.erase(pid)
	if mode != null and _state != "results":
		mode.on_player_left(pid)


# ------------------------------------------------------------------ loop

func _physics_process(dt: float) -> void:
	if not _jumps.is_empty():
		_apply_jumps()
	if not _ramps.is_empty():
		_apply_ramps(dt)
	if is_server and _pending_mode != "":
		var m := _pending_mode
		_pending_mode = ""
		server_load_mode(m)
		return
	_send_local_input(dt)
	if not is_server or mode == null:
		return
	mode.wb_pre(dt, _state == "play")   # world buttons: a click aimed at one is the button's (scripts/world_buttons.gd)
	if _state != "results" and mode_id != "lobby":
		_endvote_tick(dt)
		_lab_end(dt)
	prematch.lab_tick(dt)
	if _state == "intro":
		prematch.tick(dt)
		_check_falls()
	elif _state == "play":
		Spectator.drive_net_bots(self, dt)   # --bot clients play with the mode's bot_input()
		Bots.drive(self, dt)   # filler bots (scripts/bots.gd)
		mode.server_tick(dt)
		mode.wb_post()
		mode.count_play_time(dt)   # match-length pay (mode.gd match_pay)
		_check_tape(dt)
		_check_falls()
		if prematch.practice_tick(dt):
			pass   # practice: it never ends on the mode's win (no results, no pay); prematch.gd ends it
		elif mode_id != "lobby" and mode.is_over():
			finish_match()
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
			h["prematch"] = prematch.hud()
			h["title"] = mode.title   # (the game's name: some modes put a status line in their title)
			h["timer"] = -1.0
			h["lines"] = []
			h["center"] = ""
			h.erase("bars")
		elif prematch.practicing:
			h["practice"] = prematch.practice_hud()   # (the badge, the end-practice vote, BACK IN 3..1)
		h["practice_ok"] = prematch.allowed
		if mode_id == "lobby":
			h["map_def"] = Prematch.MapVote.defaults()   # (the vote menu's host DEFAULT MAP buttons)
		if _state == "results":
			h["timer"] = -1.0
			h["center"] = ""
		if _endvote_t > 0.0 and _state != "results":
			var n := _endvote_voters()
			h["lines"] = (h.get("lines", []) as Array) + ["BACK TO THE YARD?  %d/%d agree (need %d)  ·  %d s  ·  %s to agree" % [_endvote_yes(), n, n / 2 + 1, ceili(_endvote_t), _endvote_how()]]
			h["endvote"] = true
		if hud:
			hud.set_hud(h)
		_bcast("_c_hud", [h])


## The match is over: awards, pay, the party ledger, then the results card (scripts/results.gd) on every
## screen. (Its own function so the results_card lab can end a match on cue.)
func finish_match() -> void:
	_state = "results"
	_results_t = RESULTS_TIME
	var txt: String = mode.results_text()
	var pay: Array = mode.match_pay()   # length pay + MVP ("pay:N" rows) and the MVP lines
	if not pay.is_empty():
		txt += "\n\n" + "\n".join(PackedStringArray(pay))
	Net.record_round(mode.awarded)
	Net.log_line("Round over:\n" + txt + "\n\n" + Net.standings_line())
	var card := Results.build(self, mode, txt, Net.last_pay, RESULTS_TIME)
	Records.record_match(self, mode, card)   # personal bests, server records, the last MVP (scripts/records.gd)
	show_card(card)


# ------------------------------------------------------------------ ending a match early
## "Back to the yard" (pause menu): the host ends the match for everyone. Anyone else starts (or joins)
## a vote: it passes when more than half of the players agree within 30 s. Ending early goes back to the
## yard (the lobby mode) with no results paid out.
const ENDVOTE_TIME := 30.0
var _endvote := {}       # peer -> true (agreed)
var _endvote_t := -1.0   # seconds left in the vote (-1 = no vote)


## Client -> server: "end it" (host) or "I want to end it / I agree" (everyone else).
@rpc("any_peer", "call_remote", "reliable")
func ask_end_match() -> void:
	if is_server:
		end_request(multiplayer.get_remote_sender_id())


## Called by the local player's pause menu / Vote button.
func request_end_local() -> void:
	if is_server:
		end_request(Net.my_id())
	else:
		rpc_id(1, "ask_end_match")


func end_request(pid: int) -> void:
	if not is_server or mode_id == "lobby" or _state == "results" or not Net.players.has(pid):
		return
	# (In practice too: "Back to the pre-match" is prematch "back"; this is only ever "back to the yard".)
	if Net.is_host(pid):
		_end_early("%s (the host) called everyone back to the yard" % Net.players[pid].name, true)
		return
	if _endvote_t < 0.0:
		_endvote.clear()
		_endvote_t = ENDVOTE_TIME
		announce("%s wants to go BACK TO THE YARD: %s to agree. %d s" % [Net.players[pid].name, _endvote_how(), int(ENDVOTE_TIME)], true)
	_endvote[pid] = true
	_endvote_check()


## How to agree: Vote (V / Y) in a match; in practice V / Y is READY, so the pause menu's button.
func _endvote_how() -> String:
	return "Esc > Back to the yard" if prematch.practicing else "press Vote (V / Y)"


func _endvote_voters() -> int:
	return Net.players.size()


func _endvote_yes() -> int:
	var n := 0
	for pid in _endvote:
		if Net.players.has(pid):
			n += 1
	return n


func _endvote_check() -> void:
	var n := _endvote_voters()
	if n > 0 and _endvote_yes() * 2 > n:
		_end_early("The vote passed (%d of %d)" % [_endvote_yes(), n])


func _endvote_tick(dt: float) -> void:
	if _endvote_t < 0.0:
		return
	_endvote_t -= dt
	_endvote_check()   # someone may have left
	if _endvote_t <= 0.0 and _state != "results":
		_endvote_t = -1.0
		_endvote.clear()
		announce("Not enough votes to go back to the yard. Playing on!")


func _end_early(why: String, by_host := false) -> void:
	var yes := _endvote_yes()
	_endvote_t = -1.0
	_endvote.clear()
	var was_practice: bool = prematch.practicing
	if was_practice:   # back to the yard from practice: practice is over, no real match
		prematch.abort_practice()
	_state = "results"
	_results_t = 5.0
	Net.log_line(("Practice ended early: " if was_practice else "Match ended early: ") + why)
	if Net.lab in ["endmatch", "endvote"]:
		print("LAB %s %s" % [Net.lab, JSON.stringify({"ended": true, "why": why, "mode": mode_id})])
		get_tree().quit()
	var card := Results.early(self, mode, by_host, yes, _endvote_voters(), _results_t)
	if was_practice:
		card["head"] = "PRACTICE ENDED"
	show_card(card)


## --lab=endmatch: the host ends the match. --lab=endvote: three non-host players; 1 of 4 and 2 of 4 don't pass, 3 of 4 does.
var _lab_end_t := 0.0
func _lab_end(dt: float) -> void:
	if not Net.lab in ["endmatch", "endvote"]:
		return
	_lab_end_t += dt
	if Net.lab == "endmatch" and _lab_end_t > 1.0 and _lab_end_t - dt <= 1.0:
		end_request(1)
	if Net.lab == "endvote":
		if _lab_end_t - dt <= 0.5 and _lab_end_t > 0.5:
			for k in 3:
				Net.players[901 + k] = {"name": "Voter%d" % k, "color": Color.GRAY, "seq": 100 + k}
			Net.host_id = 999   # nobody here is the host: everything goes through the vote
		for step in [[1.0, 1], [1.5, 901], [2.0, 902]]:
			if _lab_end_t - dt <= step[0] and _lab_end_t > step[0]:
				end_request(step[1])
				if step[1] != 902 and _state == "results":
					print("LAB endvote FAIL: passed with too few votes")
					get_tree().quit()


## The pre-match screen before a match (scripts/prematch.gd): settings, ready-up, practice, host start.
const Prematch = preload("res://scripts/prematch.gd")
var prematch = Prematch.new(self)
var replay_level := ""   # server, while a mode loads: the level key to build again (after a practice round)
var _shot_cam: Array = (func():
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--cam="):
			return Array(a.substr(6).split_floats(","))
	return []).call()
var _intro_t:   # (the pre-match clock; wall_audit.gd holds it up)
	get:
		return prematch.t
	set(v):
		prematch.t = v
		prematch.open_t = 0.0   # (holding it holds the hard cap too)


## Once per session, the host's own machine sends its old settings.cfg [host] default maps: the server
## imports them for modes it remembers nothing for (scripts/prematch_settings.gd import_old; ignored unless
## the sender is the host).
var _import_sent := false
func _prematch_import() -> void:
	if _import_sent or Net.dedicated or (Net.lab != "" and Net.lab != "prematch_settings_remember"):
		return
	_import_sent = true
	var old: Dictionary = Prematch.PrematchSettings.old_host_values()
	if not old.is_empty():
		pregame_local.call_deferred("import:" + JSON.stringify(old))


## Client -> server: a pre-match request (scripts/prematch.gd ask(): ready, practice, settings...).
@rpc("any_peer", "call_remote", "reliable")
func pregame_ask(what: String) -> void:
	if is_server:
		prematch.ask(multiplayer.get_remote_sender_id(), what)


## Called by the local HUD (the pre-match screen's buttons, {vote}, the pause menu, the vote menu).
func pregame_local(what: String) -> void:
	if is_server:
		prematch.ask(Net.my_id(), what)
	else:
		rpc_id(1, "pregame_ask", what)


func _check_falls() -> void:
	for pid in players_by_peer.keys():
		var p = players_by_peer[pid]
		if is_instance_valid(p) and p.global_position.y < mode.kill_y:
			mode.on_player_fell(p)
	for id in entities.keys():
		var n = entities[id]
		if is_instance_valid(n) and not n.has_meta("is_player") and n.global_position.y < mode.kill_y - 10.0:
			mode.on_prop_fell(n)


## Inputs sent to the server: m = move direction in the world (camera-relative already),
## r = the raw stick (vehicles steer with it), a = where the camera aims, b = buttons
## (1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake, 64 rotate, 128 reload, 256 crouch), o = where the camera is (aim rays
## run along the camera ray), pc / gd / td = press counters and client-timed press lengths
## (scripts/press_track.gd), so a lost packet can't hide a tap or stretch it into a hold.
const PressTrack = preload("res://scripts/press_track.gd")
var _press := PressTrack.new()
var _host_lag = null   # --fake-lag on the host: own input goes through a round-trip delay queue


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
		if Input.is_action_pressed("reload"):
			b |= 128
		if Input.is_action_pressed("crouch"):
			b |= 256
		if mode != null and mode.has_method("local_input_bits"):
			b = mode.local_input_bits(b)   # (a mode may remap controller buttons, e.g. Lunch Wars' R on pad B)
		if hud != null and hud.last_hud.has("prematch"):
			m = Vector2.ZERO   # the pre-match screen is up: you stand still
			r = Vector2.ZERO
	elif rig != null:
		aim = rig.aim()
	_press.step(b)
	var o := Vector3.INF   # no camera (bots): the server falls back to the chest
	if rig != null and not bot and rig.cam != null and rig.cam.is_inside_tree():
		o = rig.cam.global_position
	if is_server:
		var d := {"m": m, "r": r, "a": aim, "b": b, "pc": _press.packed_pc(), "gd": _press.gd, "td": _press.td}
		if o != Vector3.INF:
			d["o"] = o
		if Net.fake_lag != null:
			if _host_lag == null:
				_host_lag = Net.FakeLag.Line.new(Net.fake_lag, 2)
				Net.log_line("Fake lag on (host: your input is delayed by the round trip): %s" % Net.fake_lag.label())
			var now := Time.get_ticks_usec() * 0.000001
			_host_lag.push(d, now)
			d = _host_lag.pop(now)
			if d == null:
				return
		inputs[1] = d
	else:
		rpc_id(1, "_s_input_ex", m, r, aim, b, o, _press.packed_pc(), _press.packed_d())


## Old clients (no press counters, no camera origin) still work: the server falls back.
@rpc("any_peer", "call_remote", "unreliable_ordered", 1)
func _s_input(m: Vector2, r: Vector2, aim: Vector3, b: int) -> void:
	var pid := multiplayer.get_remote_sender_id()
	if Net.players.has(pid) and not Spectator.bot_driven(self, pid):
		inputs[pid] = {"m": m.limit_length(1.0), "r": r.limit_length(1.0), "a": aim.normalized(), "b": b}


@rpc("any_peer", "call_remote", "unreliable_ordered", 1)
func _s_input_ex(m: Vector2, r: Vector2, aim: Vector3, b: int, o: Vector3, pc: int, d: int) -> void:
	var pid := multiplayer.get_remote_sender_id()
	if Net.players.has(pid) and not Spectator.bot_driven(self, pid):
		var inp := {"m": m.limit_length(1.0), "r": r.limit_length(1.0), "a": aim.normalized(), "b": b,
			"pc": pc & 0xFFFFF, "gd": d & 255, "td": (d >> 8) & 255}
		if o.is_finite():
			inp["o"] = o   # player.gd only trusts it near the body
		inputs[pid] = inp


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
	# Interest areas (mode.gd net_zones; the yard and SMUCKO'S): one packet stream per area, each sent only to the
	# peers in it (and to peers with no area: spectators). Off: one stream to everyone, as always.
	var zoned: bool = mode != null and mode.net_zones
	var buckets := {}   # zone -> [ids, f, fl]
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
		var z: String = str(mode.net_zone(n)) if zoned else ""
		var b: Array = buckets.get(z, [PackedInt32Array(), PackedFloat32Array(), PackedInt32Array()])
		var bi: PackedInt32Array = b[0]   # (packed arrays are values: append to a local, then put it back)
		var bf: PackedFloat32Array = b[1]
		var bl: PackedInt32Array = b[2]
		bi.append(id)
		bl.append(n.net_flags)
		bf.append_array([t.origin.x, t.origin.y, t.origin.z, q.x, q.y, q.z, q.w])
		if bi.size() >= SNAP_CHUNK:
			_snap_out(z, [bi, bf, bl])
			buckets[z] = [PackedInt32Array(), PackedFloat32Array(), PackedInt32Array()]
		else:
			buckets[z] = [bi, bf, bl]
	for z in buckets:
		if (buckets[z][0] as PackedInt32Array).size() > 0:
			_snap_out(z, buckets[z])
	if full:
		for id in _snap_last.keys():
			if not entities.has(id):
				_snap_last.erase(id)


## One snapshot packet to the peers in zone z ("" = everyone).
func _snap_out(z: String, b: Array) -> void:
	if z == "":
		_bcast("_c_snap", b)
		return
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			var pz: String = str(mode.peer_zone(pid))
			if pz == "" or pz == z:
				rpc_id(pid, "_c_snap", b[0], b[1], b[2])


## Someone changed area (mode.gd net_zones): resend every body in the next snapshot, so the people in the
## new area get the ones that stood still while they weren't receiving them.
func snap_refresh() -> void:
	_snap_last.clear()


const SNAP_JUMP := 8.0   # metres between a puppet and its snapshot that count as a teleport (a kart lags ~3)


@rpc("authority", "call_remote", "unreliable_ordered", 1)
func _c_snap(ids: PackedInt32Array, f: PackedFloat32Array, fl: PackedInt32Array) -> void:
	for i in ids.size():
		var n = entities.get(ids[i])
		if n:
			var o := i * 7
			var p := Vector3(f[o], f[o + 1], f[o + 2])
			var q := Quaternion(f[o + 3], f[o + 4], f[o + 5], f[o + 6]).normalized()
			if n.global_position.distance_squared_to(p) > SNAP_JUMP * SNAP_JUMP:
				_jumps[ids[i]] = true   # a teleport (respawn, round reset, unstuck): jump there, don't slide
				_ramps.erase(ids[i])
				n.net_apply(p, q, fl[i])
			else:
				var fp: Vector3 = n._tgt_pos
				var fq: Quaternion = n._tgt_rot
				n.net_apply(p, q, fl[i])
				n._tgt_pos = fp
				n._tgt_rot = fq
				_ramps[ids[i]] = [fp, fq, p, q, 0.0]


## Puppets whose snapshot jumped (_c_snap): put them there at the start of the next physics tick (game.gd
## ticks before its entities). It has to be in a tick: a body moved from the RPC (frame time) gets its old
## transform back from the physics server.
var _jumps := {}
var _ramps := {}
func _apply_ramps(dt: float) -> void:
	for id in _ramps.keys():
		var n = entities.get(id)
		var r: Array = _ramps[id]
		r[4] = minf(1.0, r[4] + dt / SNAP_INTERVAL)
		if n == null or not is_instance_valid(n):
			_ramps.erase(id)
			continue
		n._tgt_pos = (r[0] as Vector3).lerp(r[2], r[4])
		n._tgt_rot = (r[1] as Quaternion).slerp(r[3], r[4])
		if r[4] >= 1.0:
			_ramps.erase(id)


func _apply_jumps() -> void:
	for id in _jumps:
		var n = entities.get(id)
		if n != null and is_instance_valid(n) and n.get("puppet") == true:
			n.global_transform = Transform3D(Basis(n._tgt_rot), n._tgt_pos)
			n.reset_physics_interpolation()
	_jumps.clear()


func _debug_status(dt: float) -> void:
	_dbg_t += dt
	if _dbg_t < 4.0 or mode == null:
		return
	_dbg_t = 0.0
	var ps: Array = []
	for pid in players_by_peer:
		var p = players_by_peer[pid]
		if is_instance_valid(p):
			ps.append("%s@(%.1f,%.1f,%.1f)" % [p.pname, p.global_position.x, p.global_position.y, p.global_position.z])
	Net.log_line("[%s] mode=%s entities=%d players: %s" % ["server" if is_server else "client", mode_id, entities.size(), " ".join(PackedStringArray(ps))])


func _process(dt: float) -> void:
	if Net.debug:
		_debug_status(dt)
	if rig == null or mode == null:
		return
	_interp_guard(dt)
	if _shot_cam.size() == 6:   # --cam=x,y,z,tx,ty,tz (screenshots)
		rig.override_xf = Transform3D(Basis(), Vector3(_shot_cam[0], _shot_cam[1], _shot_cam[2])).looking_at(Vector3(_shot_cam[3], _shot_cam[4], _shot_cam[5]), Vector3.UP)
		rig.cam.global_transform = rig.override_xf


## Physics interpolation draws each body between its last two physics ticks (main.gd, _make). A body that
## was teleported (respawn, round reset, unstuck, any bare `global_position =` in a mode) would be drawn
## part-way across the map for a frame. Modes don't have to remember reset_physics_interpolation(): any
## body that moved further since the last check than anything moves gets reset here. Checked at the END
## of every physics tick (InterpGuard, after every script's _physics_process: catches server_tick and
## lab teleports in the same tick, which a reset must be) and again every frame (moves made from RPCs or
## physics signals: from the next frame on). Puppets that jump are snapped in _c_snap.
var _interp_last := {}   # eid -> position at the last check


class InterpGuard extends Node:
	var game
	func _ready() -> void:
		process_physics_priority = 100000   # after every other _physics_process this tick
	func _physics_process(dt: float) -> void:
		game._interp_guard(dt)


func _interp_guard(dt: float) -> void:
	if not get_tree().physics_interpolation:
		return
	var lim := 1.5 + 80.0 * dt   # metres: 80 m/s is faster than anything in the game; 1.5 for hitches
	lim *= lim
	if _interp_last.size() > entities.size() + 64:
		_interp_last.clear()
	for id in entities:
		var n = entities[id]
		if not is_instance_valid(n):
			continue
		var p: Vector3 = n.global_position
		var last = _interp_last.get(id)
		if last != null and (last as Vector3).distance_squared_to(p) > lim:
			n.reset_physics_interpolation()
		_interp_last[id] = p


# ------------------------------------------------------------------ events from entities (server)

func on_prop_damaged(prop, lost: float) -> void:
	if mode == null:
		return
	var who: int = prop.get_meta("last_toucher", 0)
	if prop.value > 0:
		mode.on_prop_damaged(prop, prop.value * lost, who)
		if prop.health <= 0.0:
			var culprit: String = mode.pname_of(who) if who != 0 else "Physics"
			announce("%s broke the %s! (-$%d)" % [culprit, prop.pname, prop.value])


func on_prop_jolt(prop, dv: float) -> void:
	if mode:
		mode.on_prop_jolt(prop, dv)


func on_slap(a, b) -> void:
	if mode:
		mode.on_slap(a, b)


func vehicles() -> Array:
	var out: Array = []
	for n in entities.values():
		if is_instance_valid(n) and n.has_meta("is_vehicle"):
			out.append(n)
	return out


## Duct tape: weld two bodies together with a joint (server only).
## Modes can make tape flexible (mode.tape_flex_deg) and breakable (mode.tape_snap):
## a joint bent past its flex for too long snaps.
func tape(a, b, by := 0) -> void:
	if a == b or not is_instance_valid(a) or not is_instance_valid(b):
		return
	var j := Generic6DOFJoint3D.new()
	mode.add_child(j)
	j.global_position = (a.global_position + b.global_position) * 0.5
	j.node_a = j.get_path_to(a)
	j.node_b = j.get_path_to(b)
	var flex := deg_to_rad(mode.tape_flex_deg)
	if flex > 0.0:
		# Flexible tape: bends a few degrees each way, so long taped chains sag and wobble.
		for ax in ["x", "y", "z"]:
			j.call("set_param_" + ax, Generic6DOFJoint3D.PARAM_ANGULAR_LOWER_LIMIT, -flex)
			j.call("set_param_" + ax, Generic6DOFJoint3D.PARAM_ANGULAR_UPPER_LIMIT, flex)
	j.set_meta("tape", [a.eid, b.eid])
	j.set_meta("pivot", _attach_point(a, b.global_position))
	j.set_meta("rest", a.global_basis.get_rotation_quaternion().inverse() * b.global_basis.get_rotation_quaternion())
	j.set_meta("by", by)
	j.set_meta("strain", 0.0)
	a.set_meta("taped", int(a.get_meta("taped", 0)) + 1)
	b.set_meta("taped", int(b.get_meta("taped", 0)) + 1)
	fx("tape", j.global_position, 1.0)
	mode.on_tape(a, b, by)


func tape_joints() -> Array:
	var out: Array = []
	if mode == null:
		return out
	for j in mode.get_children():
		if j is Generic6DOFJoint3D and j.has_meta("tape") and not j.is_queued_for_deletion():
			out.append(j)
	return out


func taped_together(a, b) -> bool:
	for j in tape_joints():
		var ids: Array = j.get_meta("tape")
		if a.eid in ids and b.eid in ids:
			return true
	return false


## Every body taped to `a`, directly or through others (not `a` itself).
func taped_group(a) -> Array:
	var seen := {a.eid: true}
	var todo: Array = [a.eid]
	var out: Array = []
	var joints := tape_joints()
	while not todo.is_empty():
		var id = todo.pop_back()
		for j in joints:
			var ids: Array = j.get_meta("tape")
			if not id in ids:
				continue
			for o in ids:
				if seen.has(o):
					continue
				seen[o] = true
				todo.append(o)
				var n = entities.get(o)
				if n != null and is_instance_valid(n):
					out.append(n)
	return out


func _drop_joint(j) -> void:
	for id in j.get_meta("tape"):
		var n = entities.get(id)
		if n != null and is_instance_valid(n):
			n.set_meta("taped", maxi(0, int(n.get_meta("taped", 1)) - 1))
	j.queue_free()


## Remove every tape joint touching this body. by = who ripped it (0 = it snapped or got cleaned up).
func untape(a, by := 0) -> void:
	var n := 0
	for j in tape_joints():
		if a.eid in j.get_meta("tape"):
			_drop_joint(j)
			n += 1
	a.set_meta("taped", 0)
	if n > 0:
		fx("poof", a.global_position, 0.5)
		if by != 0:
			mode.on_untape(a, by)


## Where a taped body is held: the point on it nearest the thing it's taped to.
func _attach_point(a, toward: Vector3) -> Vector3:
	var size = a.data.get("size") if a.get("data") != null else null
	if size == null:
		return a.global_position.lerp(toward, 0.5)
	var h: Vector3 = size * 0.5
	var l: Vector3 = a.to_local(toward)
	return a.to_global(Vector3(clampf(l.x, -h.x, h.x), clampf(l.y, -h.y, h.y), clampf(l.z, -h.z, h.z)))


## Tape strength (mode.tape_snap_load > 0): something taped at only ONE point is a cantilever.
## If the weight on it (its own, plus people and heavy stuff standing on it) times the distance
## from the tape is more than the tape can take, it snaps. Tape both ends and it holds.
func _check_tape(dt: float) -> void:
	if mode.tape_snap_load <= 0.0:
		return
	var count := {}
	var joints := tape_joints()
	for j in joints:
		for id in j.get_meta("tape"):
			count[id] = int(count.get(id, 0)) + 1
	var space := world.get_world_3d().direct_space_state
	for j in joints:
		var ids: Array = j.get_meta("tape")
		var a = entities.get(ids[0])
		var b = entities.get(ids[1])
		if a == null or b == null or not is_instance_valid(a) or not is_instance_valid(b):
			_drop_joint(j)
			continue
		if a.freeze or int(count.get(a.eid, 0)) >= 2:
			j.set_meta("strain", 0.0)
			continue
		var pivot: Vector3 = j.get_meta("pivot")
		var hp := Vector2(pivot.x, pivot.z)
		var moment: float = a.mass * 9.8 * hp.distance_to(Vector2(a.global_position.x, a.global_position.z))
		for n in entities.values():
			if not is_instance_valid(n) or not (n is RigidBody3D) or n == a or n.freeze or n.mass < 10.0:
				continue
			if n.global_position.distance_to(a.global_position) > 5.0:
				continue
			var q := PhysicsRayQueryParameters3D.create(n.global_position, n.global_position + Vector3.DOWN * 1.3)
			q.exclude = [n.get_rid()]
			var hit := space.intersect_ray(q)
			if not hit.is_empty() and hit["collider"] == a:
				moment += n.mass * 9.8 * hp.distance_to(Vector2(n.global_position.x, n.global_position.z))
		j.set_meta("load", moment)
		var strain: float = j.get_meta("strain")
		strain = strain + dt if moment > mode.tape_snap_load else maxf(0.0, strain - dt)
		j.set_meta("strain", strain)
		if strain > mode.tape_snap_time:
			fx("poof", j.global_position, 0.8)
			announce("*RRRIP* The tape snapped! (tape both ends)")
			_drop_joint(j)
			mode.on_tape_snap(a, b)


func on_splat(prop, body) -> void:
	if mode:
		mode.on_splat(prop, body)


func fx(kind: String, pos: Vector3, size := 1.0) -> void:
	if not Net.dedicated and mode:
		Fx.spawn(mode, kind, pos, size)
		Audio.at(kind, pos, size)
	_bcast("_c_fx", [kind, pos, size])


@rpc("authority", "call_remote", "unreliable")
func _c_fx(kind: String, pos: Vector3, size: float) -> void:
	if mode:
		Fx.spawn(mode, kind, pos, size)
		Audio.at(kind, pos, size)


## Sound only (no visual), on every peer: Audio.at(event, pos, size, pitch). to_pid > 0: only that player
## hears it, as a 2D interface sound (their own leak alarm, their payout).
func sfx(event: String, pos: Vector3, size := 1.0, pitch := 1.0, to_pid := 0) -> void:
	if to_pid > 0:
		if to_pid == 1 or to_pid == Net.my_id():
			if not Net.dedicated:
				Audio.ui(event, size)
		elif multiplayer.get_peers().has(to_pid):
			rpc_id(to_pid, "_c_sfx", event, pos, size, pitch, true)
		return
	if not Net.dedicated:
		Audio.at(event, pos, size, pitch)
	_bcast("_c_sfx", [event, pos, size, pitch, false])


@rpc("authority", "call_remote", "unreliable")
func _c_sfx(event: String, pos: Vector3, size: float, pitch: float, ui: bool) -> void:
	if ui:
		Audio.ui(event, size)
	else:
		Audio.at(event, pos, size, pitch)


# ------------------------------------------------------------------ messaging

## Send an RPC to every registered client (never to peers still connecting).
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
		var l := mode.get_node("Board") as Label3D
		l.text = text
		# As big as fits the 6.5 x 6 m board (the lobby's; it was a fixed 30: tiny when empty, spilling off
		# the board with a full party).
		l.font_size = Build.fit_font(text, Vector2(5.9, 5.4), l.pixel_size, 18, 64)


func show_results(text: String) -> void:
	if hud:
		hud.show_results(text)
	_bcast("_c_results", [text])


@rpc("authority", "call_remote", "reliable")
func _c_results(text: String) -> void:
	if hud:
		hud.show_results(text)


## The results card (scripts/results.gd data, drawn by scripts/ui/results_card.gd).
func show_card(d: Dictionary) -> void:
	last_card = d
	if hud:
		hud.show_card(d)
	_bcast("_c_card", [d])


var last_card := {}   # (server) the last results card sent: the results_card lab checks it


@rpc("authority", "call_remote", "reliable")
func _c_card(d: Dictionary) -> void:
	if hud:
		hud.show_card(d)


@rpc("authority", "call_remote", "unreliable_ordered", 1)
func _c_hud(h: Dictionary) -> void:
	if hud:
		hud.set_hud(h)
