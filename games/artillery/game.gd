extends "res://scripts/modes/round_mode.gd"
## ARTILLERY (working title): turn-based artillery, free-for-all for 2-6 squads. Design (approved):
## docs/designs/artillery_workshop.md. This is the setting-independent CORE (2026-12-07): no theme words in code,
## weapon names live in weapons.gd only, squad/unit names in names.gd (stub: defaults only, no naming UI yet).
##
## Files:
##   game.gd          this: META, settings, the turn machine (server), networking, results
##   terrain.gd       the destructible density grid, crater stamps, chunk hashes, the level generators
##   terrain_mesh.gd  marching squares -> extruded 3D chunk meshes (client)
##   sim.gd           the small 2D physics for units and projectiles (server, client previews, bots)
##   weapons.gd       the arsenal as one data table
##   names.gd         squad + unit names (stub)
##   bot.gd           bots: shot search against the grid with wind, skill noise, a little walking
##   view.gd          everything you see and press (client): camera, units, shots, windsock, timer, picker
##   labs.gd          headless tests (META.labs)
##
## How a match runs (server): one round, no clock. Squads take turns in a fixed cycle; each turn one unit of the
## squad moves, aims and fires (phases start -> aim -> retreat -> settle). A rotation = every living squad had a
## turn. After `sd_rotations` rotations the sea rises every turn and reaches the top of the map within 4 more
## rotations, so every match ends. Last squad with a unit alive wins; squads wiped out in the same settle share it.
##
## Networking: the server owns everything. Clients get the level as (map, seed, squads) and generate the same
## grid; craters come as ordered reliable events (`_c_ev`), units and the shots in flight as 30 Hz snapshots
## (`_c_st`) that clients only interpolate: no client-side replay or prediction, so float differences between
## machines can never make a bouncing grenade snap (design review 2026-12-07). After each turn the server
## sends a hash per terrain chunk; a client that differs asks for those chunks (`_s_fix` -> `_c_chunks`).
## Late joiners get the whole grid compressed (`_c_grid`). Player bodies are parked out of sight (PARK).

const META := {
	"id": "artillery",
	"name": "ARTILLERY (working title)",
	"type": "Free-for-all",
	"quick": false,
	"long": true,
	"music": "tense",
	"players": [2, 6],
	"author": "Claude",
	"card": {
		"goal": "Turn-based artillery. Blow up every other squad: the last squad standing wins.",
		"how": [
			"Your turn: {move} walks, {jump} jumps (twice quickly: a backflip). Aim with the mouse.",
			"Hold {grab} to charge, let go to fire. {slap} opens your weapons case (and a grenade's fuse).",
			"Wind bends rockets: watch the windsock. Water kills, and the sea rises after a few rounds.",
		],
		"tip": "A grenade rolling back downhill is still your grenade, and still your fault.",
		"team": "Free-for-all",
		"score": "Last squad with a unit standing wins. Water kills; sudden death {sd_rotations}: the sea rises.",
		"controls": [["{move}", "Walk"], ["{jump}", "Jump (twice quickly: backflip)"], ["[Mouse]", "Aim"],
			["{grab}", "Hold to charge, let go to fire"], ["{slap}", "Weapons case / grenade fuse"]],
	},
	"labs": ["art_terrain", "art_human", "art_weapons", "art_sudden", "art_net", "art_ffa_2", "art_ffa_4", "art_ffa_6", "art_guard", "art_practice", "art_empty", "artillery_settings"],
	# Match settings, in the pre-match screen's schema (docs/designs/prematch_screen.md 4.1). Read with opt(id):
	# the framework's mode.setting(id) once it exists, else `--set=id=value`, else the default here.
	"settings": [
		{"id": "map", "label": "MAP", "type": "choice", "default": "island", "votable": true,
			"choices": [["island", "ISLANDS (GENERATED)"], ["test", "TEST RANGE"]], "applies": "level"},
		{"id": "turn_time", "label": "TURN TIME", "type": "choice", "default": 30,
			"choices": [[15, "15 S"], [30, "30 S"], [45, "45 S"], [60, "60 S"]]},
		{"id": "units", "label": "SQUAD SIZE", "type": "choice", "default": 0, "advanced": true,
			"choices": [[0, "AUTO"], [2, "2"], [3, "3"], [4, "4"]], "help": "AUTO: 4 each for 2-3 squads, 3 for 4-6."},
		{"id": "hp", "label": "HEALTH", "type": "choice", "default": 100, "advanced": true, "choices": [[50, "50"], [100, "100"], [150, "150"], [200, "200"]]},
		{"id": "sd_rotations", "label": "SUDDEN DEATH", "type": "choice", "default": 6, "advanced": true,
			"choices": [[3, "AFTER 3 ROUNDS"], [6, "AFTER 6 ROUNDS"], [10, "AFTER 10 ROUNDS"]]},
		{"id": "retreat", "label": "RETREAT TIME", "type": "choice", "default": 3, "advanced": true, "choices": [[2, "2 S"], [3, "3 S"], [5, "5 S"]]},
		{"id": "hazards", "label": "MINES & DRUMS", "type": "choice", "default": "normal", "advanced": true,
			"choices": [["off", "NONE"], ["normal", "NORMAL"], ["lots", "LOTS"]]},
		{"id": "wind", "label": "WIND", "type": "choice", "default": "normal", "advanced": true,
			"choices": [["off", "NONE"], ["normal", "NORMAL"], ["strong", "STRONG"]]},
		{"use": "bots", "help": "Bot squads fill the match up to 4."},
	],
}

const Terrain = preload("res://games/artillery/terrain.gd")
const Sim = preload("res://games/artillery/sim.gd")
const Weapons = preload("res://games/artillery/weapons.gd")
const Names = preload("res://games/artillery/names.gd")
const View = preload("res://games/artillery/view.gd")
const Bot = preload("res://games/artillery/bot.gd")
const Labs = preload("res://games/artillery/labs.gd")
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")
const Audio = preload("res://scripts/audio.gd")

const SEED_PREFIX := "artillery"
const SEEDED_LABS := ["art_ffa_4", "art_ffa_6", "art_net"]
const PARK := Vector3(0, -300, 40)      # player bodies wait here (out of sight; the units play)
const START_T := 1.5
const AIM_MARGIN := 20.0                # a client's aim point is clamped to the map plus this
const SETTLE_MIN := 0.6
const SETTLE_MAX := 10.0
const CHARGE_T := 1.4                   # seconds of holding {grab} for full power
const FLIP_WINDOW := 0.25               # a second {jump} this soon = backflip
const WIND_MAX := {"off": 0.0, "normal": 5.0, "strong": 9.0}
const SD_DAMAGE := 5                    # sudden death: every unit loses this at the start of each rotation
const SQUAD_COLORS := [Color(0.95, 0.3, 0.25), Color(0.3, 0.55, 1.0), Color(0.35, 0.85, 0.35), Color(1.0, 0.8, 0.2),
	Color(0.8, 0.4, 0.95), Color(0.25, 0.9, 0.9)]

var cursor_mode := true                 # the mouse is free (camera_rig / hud): you aim with it
var level_seed := -1
var terrain = null                      # Terrain (server: the truth; host view shares it)
var units: Array = []                   # Sim.Unit
var squads: Array = []                  # [{pid, name, color, look, units: [uid], next, locker, out, ai}]
var shots: Array = []                   # Sim.Shot in flight (server)
var props: Array = []                   # map hazards: [{"id", "kind": "mine"/"drum", "x", "y", "vy", "alive", "fuse"}]
var wind := 0.0
var sea := Terrain.SEA0
var rotation_n := 0                     # rotations completed
var sudden := false
var sd_rate := 0.0                      # metres the sea rises per turn in sudden death
var turn_n := 0
var phase_t := 0.0                      # seconds left in the turn phase
var tphase := "wait"                    # wait, start, aim, retreat, settle, over
var active := -1                        # unit id
var active_sq := -1                     # squad index
var weapon := 0                         # weapon index picked this turn
var fuse := 3
var shots_left := 0                     # hitscan shots left this turn
var fired := false
var charge := -1.0                      # seconds charged (-1 = not charging)
var aim := Vector2(1, 0)                # aim direction of the active unit
var aim_pt := Vector2.ZERO              # the aim point (strikes)
var ctl := {}                           # pid -> {"dir", "b", "aim": Vector2, ("pw": bot power)}
var _prev_b := {}
var _jump_wait := -1.0
var _settle_t := 0.0
var _rot_had := {}                      # squad index -> true: had a turn this rotation
var _shot_id := 0
var _ev_n := 0
var _snap_t := 0
var _bot = null                         # Bot brain for the current AI turn
var _rng := RandomNumberGenerator.new()
var _sd_start_sea := 0.0
var _alive_at_settle: Array = []
var _alive_turn_start: Array = []
var stats := {}                         # squad index -> {"dmg": n, "kills": n, "self": n, "drowned": n}
var view = null                         # View (non-dedicated peers)
var lab = null                          # Labs (server, --lab=art_*)
var lab_cfg := {}                       # labs override settings / squad counts here
var _started := false
var _idle := {}                         # pid -> true: their last turn passed with nothing pressed: the bot plays
										# their turns until they press anything (and while they're AWAY)
var _turn_input := false                # the active squad's owner pressed something this turn
var _fixed := {}                        # pid -> turn_n of their last chunk repair request (one per turn)
var watching: Array = []                # people beyond the 6th squad: they watch on the shared follow-cam
var shot_mode := ""                     # --art-shot=map|crater|flight|timer: screenshot staging (never in play)


func _init() -> void:
	super()
	round_time = 36000.0   # no clock: the rising sea ends every match
	tie_round = false
	quiet_go = true
	countdown_freeze = false
	kill_y = -1000.0
	cam_dist = 60.0
	spawn_center = PARK


# ------------------------------------------------------------------ settings (one place: META.settings)

## A match setting: the framework's value when it has one (mode.setting, the pre-match screen), else
## --set=id=value on the command line, else lab_cfg (labs), else the META default.
func opt(id: String):
	if lab_cfg.has(id):
		return lab_cfg[id]
	if has_method("setting"):
		var v = call("setting", id)
		if v != null:
			return v
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--set=%s=" % id):
			var s := str(a).substr(("--set=%s=" % id).length())
			return int(s) if s.is_valid_int() else s
	for row in META.settings:
		if row.id == id:
			return row.default
	return null


func units_per_squad(n: int) -> int:
	var u := int(opt("units"))
	if u > 0:
		return clampi(u, 1, 6)
	return 4 if n <= 3 else 3


# ------------------------------------------------------------------ the level (every peer)

func build_static() -> void:
	# The players' bodies wait in a closed box far below, frozen and spread out (they don't play: the units do).
	# (hard walls + floor: the wall audit, lab walls_artillery, checks nobody can be flung out of it)
	wall_in(PARK - Vector3(20, 0, 20), PARK + Vector3(20, 0, 20), 45.0, true, true)
	Build.collider(self, Vector3(42, 1, 42), PARK + Vector3(0, 45.5, 0))
	if not Net.dedicated:
		view = View.new(self)
		view.name = "View"
		add_child(view)
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--art-shot="):
			shot_mode = str(a).get_slice("=", 1)
	if game == null or game.is_server:
		match shot_mode:
			"crater":
				lab_cfg.merge({"first": 0, "think": 60.0, "map": "island", "seed": 31337})
			"flight":
				lab_cfg.merge({"first": 0, "think": 0.4, "wind_fixed": 7.5, "weapon": "rocket", "skill": 1.0, "map": "island", "seed": 31337})
			"timer":
				lab_cfg.merge({"first": 0, "map": "island", "seed": 31337})
			"map":
				lab_cfg.merge({"think": 60.0, "map": "island", "seed": 31337})
		if Net.lab.begins_with("art_") and not Net.lab.ends_with("_client"):
			lab = Labs.new(self)
			lab.configure()
		level_seed = LevelSeed.pick(game, SEED_PREFIX, {"seeded_labs": SEEDED_LABS})
		if lab_cfg.has("seed"):
			level_seed = int(lab_cfg.seed)
		terrain = Terrain.new()
		terrain.generate(str(opt("map")), level_seed, _expected_squads())
		sea = Terrain.SEA0
		if view != null:
			view.set_terrain(terrain, true)


## How many squads the level is sized for: the people here, plus the yard's filler bots, 2..6.
func _expected_squads() -> int:
	if lab_cfg.has("squads"):
		return int(lab_cfg.squads)
	var n := Net.players.size()
	if Net.lab == "smoke":
		n = 4
	elif preload("res://scripts/bots.gd").fill_ok():
		n = maxi(n, preload("res://scripts/bots.gd").FILL_TO)
	return clampi(n, 2, 6)


func level_key() -> String:
	return LevelSeed.level_key(SEED_PREFIX, level_seed)


func tab_card() -> Dictionary:
	if level_seed < 0:
		return {}
	var c: Dictionary = (META.card as Dictionary).duplicate(true)
	c["id"] = "artillery:%d" % level_seed
	c["title"] = str(META.name)
	c["team"] = "%s  ·  %s" % [str(META.card.team), LevelSeed.label(level_seed, "Islands", "Test range")]
	return c


func round_spawn(_pid: int, i: int) -> Vector3:
	return PARK + Vector3((i % 4) * 8.0 - 12.0, 0.5, ((i / 4) % 4) * 8.0 - 12.0)


## Parked bodies stay frozen (no walking into each other, no grab prompts): the round machine unfreezes
## everyone after its countdown, so freeze them again after it.
func _bench_tick() -> void:
	super()
	for p in players():
		p.frozen = true


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


func unstuck_point(p) -> Vector3:
	return round_spawn(p.peer_id, 0)


func prompt_for(_p) -> String:
	return ""


func hud() -> Dictionary:
	return {"title": title, "timer": -1.0, "lines": [], "center": ""}


func round_banner() -> String:
	return str(META.name)


func _match_decided() -> bool:
	return true


# ------------------------------------------------------------------ joining

func on_player_spawned(p) -> void:
	_welcome(p.peer_id)


func on_spectator_joined(pid: int) -> void:
	_welcome(pid)


## Server: catch a peer up (the level, the roster).
func _welcome(pid: int) -> void:
	if pid == 1 or terrain == null or not multiplayer.has_multiplayer_peer() or not multiplayer.get_peers().has(pid):
		return
	if terrain.seq == 0:
		rpc_id(pid, "_c_level", {"map": terrain.map_id, "seed": terrain.seed_n, "squads": terrain.squads})
	else:
		rpc_id(pid, "_c_grid", terrain.pack())
	if _started:
		rpc_id(pid, "_c_roster", _roster())


func server_start() -> void:
	super()
	if lab != null:
		lab.start()
	for pid in _audience():
		rpc_id(pid, "_c_level", {"map": terrain.map_id, "seed": terrain.seed_n, "squads": terrain.squads})


## Practice (scripts/prematch.gd): the decided match starts over: a fresh island (the same seed), no squads,
## units, hazards or shots, the sea back down; the next round_tick makes the squads again.
func practice_reset() -> void:
	var sq_n: int = terrain.squads if terrain != null else _expected_squads()
	terrain = Terrain.new()
	terrain.generate(str(opt("map")), level_seed, sq_n)
	squads.clear()
	units.clear()
	shots.clear()
	props.clear()
	stats.clear()
	sea = Terrain.SEA0
	rotation_n = 0
	sudden = false
	sd_rate = 0.0
	_sd_start_sea = 0.0
	turn_n = 0
	tphase = "wait"
	active = -1
	active_sq = -1
	weapon = 0
	fuse = 3
	shots_left = 0
	fired = false
	charge = -1.0
	ctl.clear()
	_prev_b.clear()
	_jump_wait = -1.0
	_settle_t = 0.0
	_rot_had.clear()
	_bot = null
	_alive_at_settle = []
	_alive_turn_start = []
	_fixed.clear()
	watching = []
	_started = false
	if view != null:
		view.reset_match()
		view.set_terrain(terrain, true)
	for pid in _audience():
		rpc_id(pid, "_c_reset", terrain.pack())
	if lab != null:
		lab.on_event("practice_reset", {})


func _audience() -> Array:
	var out: Array = []
	if not multiplayer.has_multiplayer_peer():
		return out
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if int(pid) != 1 and peers.has(int(pid)):
			out.append(int(pid))
	return out


# ------------------------------------------------------------------ the match (server)

func setup_round(_n: int) -> void:
	pass


func bot_input(_pid: int, _t: float) -> Dictionary:
	return {}   # (bodies are parked; squads are driven by bot.gd)


## Squads are made when play starts (filler bots and lab bots have spawned by then).
func _start_match() -> void:
	_started = true
	_rng.seed = hash(level_seed) ^ 0x5eed
	var ids: Array = everyone()
	ids.sort()
	if lab_cfg.has("order"):
		ids = lab_cfg.order
	if ids.is_empty():   # nobody here (everyone dropped during the pre-match screen): no match to play
		tphase = "over"
		Net.log_line("Artillery: nobody to play, the match ends")
		end_round([])
		if lab != null:
			lab.on_event("over", {"squads": []})
		return
	var n := clampi(ids.size(), 1, 6)
	watching = ids.slice(n)   # (2-6 squads: a 7th+ person, via the host's pick or a join, watches)
	if not watching.is_empty():
		game.announce("SQUADS FULL (6): %s WATCH%s" % [", ".join(PackedStringArray(watching.map(func(p): return pname_of(int(p))))),
			"ES" if watching.size() == 1 else ""], true)
	var per := units_per_squad(maxi(n, 2))
	var hp := int(opt("hp"))
	var spots: Array = terrain.spawns(level_seed, maxi(n, 2), per)
	var uid := 1
	for k in n:
		var pid: int = ids[k]
		var body = game.players_by_peer.get(pid)
		var pname := pname_of(pid)
		var bot := _is_ai(pid)
		var nm := Names.squad_for(Net.players.get(pid, {}), pname, per, bot and not Net.players.has(pid), k)
		var sq := {"pid": pid, "name": nm.name, "color": SQUAD_COLORS[k % SQUAD_COLORS.size()], "units": [], "next": 0,
			"locker": Weapons.locker(), "out": false,
			"look": str(body.look) if body != null and is_instance_valid(body) else str(Net.players.get(pid, {}).get("look", ""))}
		for s in per:
			var u := Sim.Unit.new()
			u.id = uid
			uid += 1
			u.squad = k
			u.slot = s
			u.name = str(nm.units[s])
			var at: Vector2 = spots[k][s]
			if lab_cfg.has("spawns"):   # (labs: x only, standing on the top surface there)
				var lx := float(lab_cfg.spawns[k][s])
				at = Vector2(lx, terrain.top_at(lx))
			u.x = at.x
			u.y = at.y
			u.hp = hp
			u.facing = 1 if at.x < terrain.width_m() * 0.5 else -1
			units.append(u)
			sq.units.append(u.id)
		squads.append(sq)
		stats[k] = {"dmg": 0, "kills": 0, "self": 0, "drowned": 0}
	for pid in _audience():
		rpc_id(pid, "_c_roster", _roster())
	if view != null:
		view.set_roster(_roster())
	active_sq = (int(lab_cfg.first) if lab_cfg.has("first") else _rng.randi() % squads.size()) - 1
	tphase = "settle"
	_settle_t = SETTLE_MAX
	if lab != null:
		lab.on_started()
	_place_hazards()
	if shot_mode == "crater":   # (screenshot staging: a few real blasts next to the first unit)
		var u0 = units[0]
		for dx in [-5.0, 4.0, 9.0]:
			var x: float = u0.x + dx
			_explode(Vector2(x, terrain.top_at(x) - 0.4), Weapons.by_id("rocket"), 0, 0)


## Mines and fuel drums, dense (design review: hazards and knockback carry the laughs). Seeded by the level.
func _place_hazards() -> void:
	var how := str(opt("hazards"))
	if how == "off":
		return
	var k := 2.0 if how == "lots" else 1.0
	var want := {"mine": int((4 + squads.size()) * k), "drum": int((2 + squads.size() / 2) * k)}
	var rng := Seeded.new(level_seed, ["art_hazards", squads.size(), how])
	var spots: Array = rng.shuffled(terrain.stand_spots())
	var id := 1
	for kind in ["mine", "drum"]:
		var n := 0
		for sp in spots:
			if n >= int(want[kind]):
				break
			var ok := true
			for u in units:
				if Vector2(u.x, u.y).distance_to(sp) < 3.5:
					ok = false
			for p in props:
				if Vector2(p.x, p.y).distance_to(sp) < 2.5:
					ok = false
			if ok:
				props.append({"id": id, "kind": kind, "x": sp.x, "y": sp.y, "vy": 0.0, "alive": true, "fuse": -1.0})
				id += 1
				n += 1


func _props_tick(dt: float) -> void:
	for p in props:
		if not p.alive:
			continue
		if not terrain.solid(p.x, p.y - 0.08):   # the ground went: it drops
			p.vy = float(p.vy) + Sim.G * dt
			var ny: float = p.y + float(p.vy) * dt
			if terrain.solid(p.x, ny):
				var sy := Sim.surface_below(terrain, p.x, p.y + 0.3, 1.0)
				p.y = sy if not is_nan(sy) else ny
				p.vy = 0.0
			else:
				p.y = ny
		if p.y < sea:
			p.alive = false
			_emit(["q", p.id, 1])
			continue
		var hz: Dictionary = Weapons.HAZARDS[p.kind]
		if p.kind == "mine" and float(p.fuse) < 0.0 and tphase != "start":
			for u in units:
				if u.alive and Vector2(u.x - p.x, u.y - p.y).length() < float(hz.trigger):
					p.fuse = float(hz.fuse)
					_emit(["m", p.id])
					break
		if float(p.fuse) >= 0.0:
			p.fuse = float(p.fuse) - dt
			if float(p.fuse) <= 0.0:
				p.alive = false
				_emit(["q", p.id, 0])
				_explode(Vector2(p.x, p.y + 0.3), hz, 0, 0)


func _roster() -> Array:
	var out: Array = []
	for k in squads.size():
		var sq: Dictionary = squads[k]
		var us: Array = []
		for id in sq.units:
			var u = unit(id)
			us.append([u.id, u.name])
		out.append({"pid": sq.pid, "name": sq.name, "color": sq.color, "look": sq.look, "units": us})
	return out


## AI-driven squads: bots (--bot clients, filler bodies), players who left, everyone in the labs, and a person
## who is AWAY (pre-match) or let their last turn pass without pressing anything (until they press something).
func _is_ai(pid: int) -> bool:
	if shot_mode != "" and not (shot_mode == "timer" and pid == 1):
		return true
	if Net.lab == "smoke" or (Net.lab.begins_with("art_") and not lab_cfg.get("humans", []).has(pid)):
		return true
	return is_bot_id(pid) or not game.players_by_peer.has(pid) or _idle.has(pid) or is_away(pid)


## The active squad's owner pressed something: they're here (not idle, not AWAY any more).
func _wake(pid: int) -> void:
	_turn_input = true
	if _idle.erase(pid):
		Net.log_line("Artillery: %s is back (their squad was on autopilot)" % pname_of(pid))
	if is_away(pid):
		game.prematch.away.erase(pid)


func unit(id: int):
	for u in units:
		if u.id == id:
			return u
	return null


func squad_alive(k: int) -> bool:
	for id in squads[k].units:
		var u = unit(id)
		if u != null and u.alive:
			return true
	return false


func alive_squads() -> Array:
	var out: Array = []
	for k in squads.size():
		if squad_alive(k):
			out.append(k)
	return out


func round_tick(dt: float) -> void:
	if not _started:
		_start_match()
	if lab != null:
		lab.tick(dt)
	if tphase == "over":
		return
	_step_world(dt)
	match tphase:
		"start":
			phase_t -= dt
			if phase_t <= 0.0:
				tphase = "aim"
				phase_t = float(opt("turn_time"))
		"aim", "retreat":
			phase_t -= dt
			_control(dt)
			var u = unit(active)
			if u == null or not u.alive or u.hp <= 0:
				_to_settle()
			elif phase_t <= 0.0:
				if tphase == "aim" and charge >= 0.0:
					_fire()   # (time ran out mid-charge: it goes off at that power)
				elif tphase == "retreat" or not fired:
					_to_settle()
				else:
					_to_retreat()
		"settle":
			_settle_t -= dt
			var rest := shots.is_empty()
			for u in units:
				if not u.at_rest():
					rest = false
			for p in props:
				if p.alive and (float(p.fuse) >= 0.0 or float(p.vy) != 0.0):
					rest = false
			if (rest and _settle_t < SETTLE_MAX - SETTLE_MIN) or _settle_t <= 0.0:
				_end_turn()
	_snap_t += 1
	if _snap_t >= 2:   # 30 Hz
		_snap_t = 0
		_send_state()


func _to_retreat() -> void:
	tphase = "retreat"
	phase_t = float(opt("retreat"))
	charge = -1.0


func _to_settle() -> void:
	if tphase in ["aim", "retreat"] and active_sq >= 0 and active_sq < squads.size():
		var opid := int(squads[active_sq].pid)
		if phase_t <= 0.0 and not _turn_input and not _is_ai(opid):   # (the turn clock ran out)
			_idle[opid] = true   # a whole turn with nothing pressed: the bot plays their turns until they press
			Net.log_line("Artillery: %s pressed nothing this turn: their squad is on autopilot" % pname_of(opid))
	tphase = "settle"
	_settle_t = SETTLE_MAX
	charge = -1.0
	_bot = null
	var u = unit(active)
	if u != null:
		u.jet = false
	_alive_at_settle = alive_squads()


## Physics for everything that moves (every tick, whatever the phase).
func _step_world(dt: float) -> void:
	var u_act = unit(active) if tphase in ["aim", "retreat"] else null
	for u in units:
		if not u.alive:
			continue
		var dir := 0
		var thrust := Vector2.ZERO
		if u == u_act and charge < 0.0:
			var c: Dictionary = ctl.get(squads[u.squad].pid, {})
			dir = int(c.get("dir", 0))
			thrust = Vector2(dir, 1.0 if int(c.get("b", 0)) & 1 else 0.0)
		var fall := Sim.step_unit(terrain, u, dir, thrust, dt)
		if fall > 0:
			_hurt(u, fall, -1)
			_emit(["f", u.id, fall])
		if u.y < sea:
			_drown(u)
	_props_tick(dt)
	var alive: Array = units.filter(func(x): return x.alive)
	for s in shots.duplicate():
		if shot_mode == "flight" and s.age > 0.75:
			continue   # (screenshot staging: hold the shot mid-air)
		var r := Sim.step_shot(terrain, s, wind, sea, alive, dt)
		if r == "hit" or r == "fuse":
			shots.erase(s)
			_explode(Vector2(s.x, s.y), Weapons.get_w(s.w), s.owner, s.id)
		elif r == "sea" or r == "out":
			shots.erase(s)
			_emit(["s", s.id, s.x, s.y])


func _drown(u) -> void:
	if lab_cfg.get("no_drown", false):   # (art_net: the match must outlast the clients' checks)
		u.x = clampf(u.x, 4.0, terrain.width_m() - 4.0)
		u.y = terrain.top_at(u.x)
		u.vx = 0.0
		u.vy = 0.0
		u.ground = true
		return
	u.alive = false
	u.drowned = true
	u.hp = 0
	stats[u.squad].drowned += 1
	_emit(["d", u.id, 1])
	if lab != null:
		lab.on_event("drown", {"u": u.id})


func _hurt(u, n: int, by_squad: int) -> void:
	if n <= 0 or not u.alive:
		return
	u.hp = maxi(0, u.hp - n)
	u.dmg_turn += n
	if by_squad >= 0:
		if by_squad == u.squad:
			stats[by_squad].self += n
		else:
			stats[by_squad].dmg += n


# ------------------------------------------------------------------ the active unit's controls (server)

func _control(dt: float) -> void:
	var u = unit(active)
	var sq: Dictionary = squads[active_sq]
	if lab != null and lab.drives(u):
		ctl[sq.pid] = lab.drive(u, dt)
	elif _is_ai(int(sq.pid)):
		if _bot == null and tphase == "aim" and not fired:
			_bot = Bot.new(self, u)
		if _bot != null:
			ctl[sq.pid] = _bot.tick(dt)
	var c: Dictionary = ctl.get(sq.pid, {})
	var b := int(c.get("b", 0))
	var pb := int(_prev_b.get(sq.pid, 0))
	_prev_b[sq.pid] = b
	var pressed := b & ~pb
	var ap: Vector2 = c.get("aim", Vector2(u.x + u.facing * 4.0, u.y + 1.0))
	aim_pt = ap
	var o := muzzle(u)
	var ad := ap - o
	if ad.length() > 0.2:
		aim = ad.normalized()
		if not u.walking and absf(aim.x) > 0.05:
			u.facing = 1 if aim.x > 0.0 else -1
	# jump: a second press soon after the first is a backflip
	if pressed & 1 and not u.jet:
		if _jump_wait >= 0.0:
			Sim.jump(u, true)
			_jump_wait = -1.0
		elif u.ground:
			_jump_wait = FLIP_WINDOW
	if _jump_wait >= 0.0:
		_jump_wait -= dt
		if _jump_wait < 0.0:
			Sim.jump(u, false)
	if tphase != "aim" or fired and shots_left <= 0:
		return
	var w := Weapons.get_w(weapon)
	match str(w.kind):
		"launched", "thrown":
			if b & 2 and charge < 0.0 and u.ground and pressed & 2:
				charge = 0.0
			if charge >= 0.0:
				charge += dt
				if not (b & 2) or charge >= CHARGE_T:
					_fire(float(c["pw"]) if c.has("pw") else -1.0)
		_:
			if pressed & 2:
				_fire()


## Where shots leave a unit.
func muzzle(u) -> Vector2:
	return Vector2(u.x, u.y + 0.85)


func _fire(pw := -1.0) -> void:
	var u = unit(active)
	var sq: Dictionary = squads[active_sq]
	var w := Weapons.get_w(weapon)
	var ammo := int(sq.locker.get(weapon, -1))
	if ammo == 0:
		charge = -1.0
		return
	var power := pw if pw >= 0.0 else clampf(charge / CHARGE_T, 0.05, 1.0)
	charge = -1.0
	var o := muzzle(u)
	var ends_turn := true
	match str(w.kind):
		"launched", "thrown":
			var s := Sim.Shot.new()
			_shot_id += 1
			s.id = _shot_id
			s.w = weapon
			s.owner = u.id
			var start := o + aim * 0.6
			s.x = start.x
			s.y = start.y
			var v := aim * float(w.speed) * power
			s.vx = v.x
			s.vy = v.y
			s.wind_k = float(w.get("wind", 0.0))
			s.bounce = float(w.get("bounce", 0.0))
			s.fuse = float(fuse) if w.kind == "thrown" else -1.0
			s.hits_units = w.kind == "launched"
			s.radius = float(w.radius)
			shots.append(s)
			_emit(["l", s.id, weapon, s.x, s.y, s.vx, s.vy, s.fuse, wind, u.id])
			if lab != null:
				lab.on_event("launch", {"id": s.id, "w": w.id, "p": Vector2(s.x, s.y), "v": v, "power": power, "fuse": s.fuse})
			if terrain.solid(s.x, s.y):   # muzzle in the dirt
				shots.erase(s)
				_explode(Vector2(s.x, s.y), w, u.id, s.id)
		"hitscan":
			if shots_left <= 0:
				shots_left = int(w.get("shots", 1))
			shots_left -= 1
			var alive: Array = units.filter(func(x): return x.alive)
			var hit := Sim.trace(terrain, o, aim, float(w.range), alive, u.id)
			_emit(["g", u.id, o.x, o.y, hit.p.x, hit.p.y])
			if hit.unit != 0:
				var tu = unit(hit.unit)
				_hurt(tu, int(w.dmg), u.squad)
				Sim.knock(tu, aim * float(w.knock) + Vector2(0, 2.0))
			if not hit.has("miss"):
				_explode(hit.p, w, u.id, 0, 1.0 if hit.unit == 0 else 0.5, hit.unit == 0)
			if lab != null:
				lab.on_event("hitscan", {"unit": hit.unit, "p": hit.p, "left": shots_left})
			ends_turn = shots_left <= 0
		"strike":
			var n := int(w.bombs)
			var ids: Array = []
			var dirx := 1.0 if aim_pt.x >= u.x else -1.0
			for k in n:
				var s := Sim.Shot.new()
				_shot_id += 1
				s.id = _shot_id
				s.w = weapon
				s.owner = u.id
				s.x = aim_pt.x + (k - (n - 1) * 0.5) * float(w.spacing) - dirx * 6.0
				s.y = terrain.height_m() + 6.0 + k * 0.6
				s.vx = dirx * 4.0
				s.vy = -8.0
				s.wind_k = float(w.wind)
				s.radius = float(w.radius)
				shots.append(s)
				ids.append(s.id)
				_emit(["l", s.id, weapon, s.x, s.y, s.vx, s.vy, -1.0, wind, u.id])
			if lab != null:
				lab.on_event("strike", {"x": aim_pt.x, "n": n, "ids": ids})
		"jetpack":
			u.jet = true
			u.fuel = float(w.fuel)
			u.ground = false
			u.vy = 2.0
			ends_turn = false
			if lab != null:
				lab.on_event("jet", {"u": u.id})
		"plate":
			var c := aim_pt
			if c.distance_to(o) > float(w.reach):
				c = o + (c - o).normalized() * float(w.reach)
			var hw := float(w.len) * 0.5
			var hh := float(w.thick) * 0.5
			for v in units:
				if v.alive and absf(v.x - c.x) < hw + 0.3 and v.y - 0.2 < c.y + hh and v.y + 1.3 > c.y - hh:
					return   # (not through a body: nothing used)
			var qa := [Terrain.q(c.x), Terrain.q(c.y), Terrain.q(hw), Terrain.q(hh)]
			terrain.plate_q(qa[0], qa[1], qa[2], qa[3])
			terrain.seq += 1
			_emit(["p", terrain.seq, qa[0], qa[1], qa[2], qa[3]])
			ends_turn = false
			if lab != null:
				lab.on_event("plate", {"p": c})
		"skip":
			_to_settle()
			return
	if ammo > 0:
		sq.locker[weapon] = ammo - 1
	if not (str(w.kind) in ["jetpack", "plate"]):
		fired = true
	if ends_turn:
		_to_retreat()


## A blast: the crater (an ordered event every peer stamps), then damage and knockback (hurt = false: a gun's
## direct hit already dealt its damage).
func _explode(c: Vector2, w: Dictionary, owner_uid: int, sid: int, crater := 1.0, hurt := true) -> void:
	var r := float(w.radius)
	var qx := Terrain.q(c.x)
	var qy := Terrain.q(c.y)
	var qr := Terrain.q(r * crater)
	terrain.crater_q(qx, qy, qr)
	terrain.seq += 1
	_emit(["c", terrain.seq, qx, qy, qr, sid])
	var by := -1
	var ou = unit(owner_uid)
	if ou != null:
		by = ou.squad
	for u in units:
		if not u.alive or not hurt:
			continue
		var hit := Sim.blast_on(u, c, r, int(w.dmg), float(w.knock))
		if int(hit[0]) > 0:
			_hurt(u, int(hit[0]), by)
			Sim.knock(u, hit[1])
	for p in props:   # chain reactions: drums and mines in the blast go off a moment later
		if p.alive and float(p.fuse) < 0.0 and Vector2(p.x, p.y + 0.3).distance_to(c) < r + 0.6:
			p.fuse = float(Weapons.HAZARDS[p.kind].fuse) * (0.2 if p.kind == "mine" else 1.0)
	if lab != null:
		lab.on_event("boom", {"p": c, "w": w.id, "sid": sid})


func _end_turn() -> void:
	# the dead drop (HP 0 after the settle), then: over, or the next turn
	for u in units:
		if u.alive and u.hp <= 0:
			u.alive = false
			_emit(["d", u.id, 0])
		u.dmg_turn = 0
	for k in squads.size():
		if not squads[k].out and not squad_alive(k):
			squads[k].out = true
	if turn_n > 0:
		_emit(["h", turn_n, terrain.seq, terrain.all_hashes()])
		if lab != null:
			lab.on_event("turn_end", {"n": turn_n})
	var left := alive_squads()
	if left.size() <= 1 and _started:
		var win_sq: Array = left if left.size() == 1 else (_alive_at_settle if not _alive_at_settle.is_empty() else _alive_turn_start)
		var ids: Array = []
		for k in win_sq:
			ids.append(squads[k].pid)
		tphase = "over"
		_emit(["o", win_sq])
		if lab != null:
			lab.on_event("over", {"squads": win_sq})
		end_round(ids)
		return
	_next_turn()


func _next_turn() -> void:
	# the next squad in the cycle; a rotation ends when every living squad has had a turn
	var n := squads.size()
	var k := active_sq
	for i in n:
		k = (k + 1) % n
		if squad_alive(k):
			break
	if _rot_had.has(k):
		_rot_had.clear()
		rotation_n += 1
		_on_rotation()
		if tphase == "over":
			return
	_rot_had[k] = true
	active_sq = k
	var sq: Dictionary = squads[k]
	var ids: Array = sq.units
	var u = null
	for i in ids.size():
		var cand = unit(ids[(int(sq.next) + i) % ids.size()])
		if cand.alive:
			u = cand
			sq.next = (int(sq.next) + i + 1) % ids.size()
			break
	active = u.id
	_alive_turn_start = alive_squads()
	turn_n += 1
	tphase = "start"
	phase_t = START_T
	fired = false
	_turn_input = false
	shots_left = 0
	charge = -1.0
	_jump_wait = -1.0
	_bot = null
	weapon = 0
	fuse = 3
	ctl.erase(sq.pid)
	_prev_b.erase(sq.pid)
	var wm: float = WIND_MAX.get(str(opt("wind")), 5.0)
	wind = snappedf(_rng.randf_range(-wm, wm), 0.1)
	if lab_cfg.has("wind_fixed"):
		wind = float(lab_cfg.wind_fixed)
	if sudden:
		sea += sd_rate
		_emit(["w", sea])
		for uu in units:
			if uu.alive and uu.y < sea:
				_drown(uu)
	if lab != null:
		lab.on_event("turn", {"n": turn_n, "u": active, "sq": active_sq, "rot": rotation_n})


func _on_rotation() -> void:
	var sdr := int(opt("sd_rotations"))
	if not sudden and rotation_n >= sdr:
		sudden = true
		var alive := alive_squads().size()
		var top: float = terrain.top_y() + 2.0
		sd_rate = maxf(0.4, (top - sea) / float(4 * maxi(alive, 1)))
		_sd_start_sea = sea
		if lab != null:
			lab.on_event("sudden", {"rot": rotation_n, "rate": sd_rate, "top": top})
	if sudden:
		for u in units:
			if u.alive:
				u.hp = maxi(1, u.hp - SD_DAMAGE)


# ------------------------------------------------------------------ client -> server

@rpc("any_peer", "call_remote", "unreliable_ordered")
func _s_ctl(dir: int, b: int, ap: Vector2) -> void:
	_take_ctl(multiplayer.get_remote_sender_id(), dir, b, ap)


## The host's own view calls this directly.
func _take_ctl(pid: int, dir: int, b: int, ap: Vector2) -> void:
	if not ap.is_finite() or active_sq < 0 or active_sq >= squads.size() or int(squads[active_sq].pid) != pid:
		return   # (a NaN / INF aim point would make a shot that never ends)
	if dir != 0 or b & 15 != 0:
		_wake(pid)
	if _is_ai(pid):
		return
	# the aim point stays near the map (strikes and plates use it directly)
	ap = Vector2(clampf(ap.x, -AIM_MARGIN, terrain.width_m() + AIM_MARGIN), clampf(ap.y, -AIM_MARGIN, terrain.height_m() + AIM_MARGIN))
	ctl[pid] = {"dir": clampi(dir, -1, 1), "b": b & 15, "aim": ap}


@rpc("any_peer", "call_remote", "reliable")
func _s_pick(w: int, fz: int) -> void:
	_take_pick(multiplayer.get_remote_sender_id(), w, fz)


func _take_pick(pid: int, w: int, fz: int) -> void:
	if active_sq < 0 or active_sq >= squads.size() or int(squads[active_sq].pid) != pid:
		return
	_wake(pid)
	if _is_ai(pid) or tphase != "aim" or fired or charge >= 0.0:
		return
	pick(w, fz)


## Pick the active unit's weapon (bots call this too).
func pick(w: int, fz: int) -> void:
	if w >= 0 and w < Weapons.LIST.size() and int(squads[active_sq].locker.get(w, -1)) != 0:
		weapon = w
	fuse = clampi(fz, 1, 5)


@rpc("any_peer", "call_remote", "reliable")
func _s_fix(cids: PackedInt32Array) -> void:
	var pid := multiplayer.get_remote_sender_id()
	var ok := fix_list(pid, cids)
	if ok.is_empty():
		return
	var data: Array = []
	for cid in ok:
		data.append(terrain.chunk_bytes(cid))
	rpc_id(pid, "_c_chunks", ok, data, terrain.seq)


## The chunks a repair request may get: valid ids, each once, at most the chunk count; one request per peer
## per turn (a client asks once, after the turn's hashes).
func fix_list(pid: int, cids: PackedInt32Array) -> PackedInt32Array:
	var out := PackedInt32Array()
	if terrain == null or int(_fixed.get(pid, -1)) == turn_n:
		return out
	_fixed[pid] = turn_n
	var n: int = terrain.chunks_x() * terrain.chunks_y()
	var seen := {}
	for cid in cids:
		if out.size() >= n:
			break
		if cid >= 0 and cid < n and not seen.has(cid):
			seen[cid] = true
			out.append(cid)
	return out


@rpc("any_peer", "call_remote", "reliable")
func _s_lab(rep: Dictionary) -> void:
	if lab != null:
		lab.client_report(multiplayer.get_remote_sender_id(), rep)


# ------------------------------------------------------------------ server -> clients

## An ordered event for every screen (and this one's view).
func _emit(ev: Array) -> void:
	_ev_n += 1
	if view != null:
		view.on_ev(ev, true)
	for pid in _audience():
		rpc_id(pid, "_c_ev", ev)


func _send_state() -> void:
	var a := PackedFloat32Array()
	for u in units:
		var fl := (1 if u.alive else 0) | (2 if u.ground else 0) | (4 if u.facing > 0 else 0) | (8 if u.walking else 0) | (16 if u.jet else 0) | (32 if u.drowned else 0)
		a.append_array([u.id, u.x, u.y, u.hp, fl])
	var sq: Dictionary = squads[active_sq] if active_sq >= 0 and active_sq < squads.size() else {}
	var lk: Array = []
	if not sq.is_empty():
		for i in Weapons.LIST.size():
			lk.append(int(sq.locker.get(i, -1)))
	var sp := PackedFloat32Array()
	for s in shots:
		sp.append_array([s.id, s.x, s.y])
	var pr := PackedFloat32Array()
	for p in props:
		if p.alive:
			pr.append_array([p.id, 0 if p.kind == "mine" else 1, p.x, p.y, 1 if float(p.fuse) >= 0.0 else 0])
	var st := {"sp": sp, "pr": pr, "ph": tphase, "tl": phase_t, "au": active if tphase in ["start", "aim", "retreat"] else -1, "aim": aim, "ap": aim_pt,
		"pw": clampf(charge / CHARGE_T, 0.0, 1.0) if charge >= 0.0 else -1.0, "wp": weapon, "fz": fuse, "wind": wind, "sea": sea,
		"rot": rotation_n, "sdr": int(opt("sd_rotations")), "sd": sudden, "sh": shots_left, "lk": lk, "fd": fired,
		"pid": int(sq.get("pid", 0)), "tn": turn_n}
	if view != null:
		view.on_state(a, st)
	for pid in _audience():
		rpc_id(pid, "_c_st", a, st)


@rpc("authority", "call_remote", "reliable")
func _c_level(d: Dictionary) -> void:
	if view != null:
		view.on_level(d)


@rpc("authority", "call_remote", "reliable")
func _c_grid(p: Dictionary) -> void:
	if view != null:
		view.on_grid(p)


@rpc("authority", "call_remote", "reliable")
func _c_reset(p: Dictionary) -> void:   # practice starts over: a fresh island, no units, props or shots
	if view != null:
		view.reset_match()
		view.on_grid(p)


@rpc("authority", "call_remote", "reliable")
func _c_roster(r: Array) -> void:
	if view != null:
		view.set_roster(r)


@rpc("authority", "call_remote", "reliable")
func _c_ev(ev: Array) -> void:
	if view != null:
		view.on_ev(ev, false)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_st(a: PackedFloat32Array, st: Dictionary) -> void:
	if view != null:
		view.on_state(a, st)


@rpc("authority", "call_remote", "reliable")
func _c_chunks(cids: PackedInt32Array, data: Array, seq: int) -> void:
	if view != null:
		view.on_chunks(cids, data, seq)


# ------------------------------------------------------------------ results

func extra_results() -> Array:
	var lines: Array = []
	var win: Array = []
	for k in squads.size():
		if squads[k].pid in _last_winners:
			win.append("%s (%s)" % [squads[k].name, pname_of(squads[k].pid)])
	if not win.is_empty():
		lines.append("Last squad standing: " + ", ".join(PackedStringArray(win)))
	lines.append("%d turns, %d rounds%s" % [turn_n, rotation_n, ", the sea came up" if sudden else ""])
	var dmg := {}
	var selfd := {}
	var drown := {}
	for k in stats:
		var pid: int = squads[k].pid
		if int(stats[k].dmg) > 0:
			dmg[pid] = int(stats[k].dmg)
		if int(stats[k].self) > 0:
			selfd[pid] = int(stats[k].self)
		if int(stats[k].drowned) > 0:
			drown[pid] = int(stats[k].drowned)
	award(lines, dmg, "Demolition: %s (%d damage)")
	award(lines, selfd, "Friendly Fire: %s (%d to own squad)", "shame")
	award(lines, drown, "Swimming Lessons: %s (%d drowned)", "shame")
	lines.append(LevelSeed.label(level_seed, "Islands", "Test range"))
	return lines


func results_rank() -> Dictionary:
	var d := {}
	for k in squads.size():
		var hp := 0
		for id in squads[k].units:
			var u = unit(id)
			if u != null and u.alive:
				hp += u.hp
		d[squads[k].pid] = hp
	return d


func results_unit() -> String:
	return "HP"


func debug_summary(_p) -> String:
	return "turn %d (%s), rotation %d, sea %.1f, squads %d alive" % [turn_n, tphase, rotation_n, sea, alive_squads().size()]
