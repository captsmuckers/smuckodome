extends RefCounted
## ARTILLERY (working title): headless tests (META.labs; `LAB_PORT=78xx tools/check_game.sh artillery` runs them all,
## one: `godot --headless --path . --fixed-fps 60 -- --host --port=$LAB_PORT --mode=artillery --lab=<name>`).
##   art_terrain  generator determinism (same seed = same bytes), spawns valid over many seeds and squad counts,
##                craters applied in order on two grids (one via a late-joiner pack) give equal chunk hashes,
##                chunk transfer round-trips, marching-squares build and rebuild times, unit physics basics.
##   art_weapons  scripted turns on the test map, no aim noise, fixed wind: a rocket lands where the bot's solve
##                said; a grenade goes off on its fuse; the shotgun fires twice in one turn and then the turn ends;
##                the airstrike drops 5 bombs; the jump pack lifts the unit.
##   art_human    a person's turn through the same entry points the network uses (_take_ctl / _take_pick): walks,
##                jumps, picks the grenade with fuse 2, charges by holding, releases; it flies, goes off ~2 s later and
##                the turn moves on. Then nothing pressed: the turn clock runs out by itself.
##   art_sudden   sudden death after 1 rotation: the sea rises every turn and drowns everyone within 4 rotations.
##   art_net      host + a --join client + a late joiner: every client's chunk hashes match the host's after each
##                turn; a chunk the first client corrupts on purpose is found and healed; the late joiner (who got the
##                packed grid) matches; no script errors on the clients. (Terrain determinism + the net smoke.)
##   art_ffa_2/4/6  a full bots-only match with 2, 4, 6 squads ends with a winner.
##   art_guard    two people's squads (1, 900): a NaN / INF aim packet is dropped, a far one is clamped to the map;
##                a chunk repair list is de-duplicated and capped, and a second one the same turn gets nothing;
##                900 is AWAY: the bot plays their turn; 1 presses nothing for a whole turn: the bot plays their
##                next one, and a press during it hands it back.
##   art_practice a bots-only match in practice: when it's decided it starts over (practice_reset): a fresh grid
##                equal to the first, no squads until the next round, then squads and turns again.
##   art_empty    nobody to play at the start: the round ends at once (no squads, no stuck match).

const Terrain = preload("res://games/artillery/terrain.gd")
const TMesh = preload("res://games/artillery/terrain_mesh.gd")
const Sim = preload("res://games/artillery/sim.gd")
const Weapons = preload("res://games/artillery/weapons.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")

var mode
var m := {}                 # metrics -> LAB line
var fails: Array = []
var t := 0.0
var _t0 := 0
var _turns: Array = []
var _sea_log: Array = []
var _ev: Array = []
# art_weapons
const SEQ := ["rocket", "grenade", "shotgun", "airstrike", "jetpack", "plate"]
var _wi := -1
var _launch_t := {}
var _jet := {}
# art_net
var _kids: Array = []
var _logs: Array = []
var _reps := {}
var _hash_at := {}          # terrain seq -> full hash (host)
var _late_t := -1.0


func _init(md) -> void:
	mode = md


func lab() -> String:
	return Net.lab


## Before the level is built: settings and squad counts for this lab.
func configure() -> void:
	_t0 = Time.get_ticks_msec()
	var c: Dictionary = mode.lab_cfg
	match lab():
		"art_ffa_2":
			c["squads"] = 2
		"art_ffa_4":
			c["squads"] = 4
		"art_ffa_6":
			c["squads"] = 6
		"art_weapons":
			c.merge({"squads": 2, "map": "test", "seed": 0, "units": 2, "hp": 1000, "sd_rotations": 99, "skill": 1.0,
				"think": 0.3, "first": 0, "wind_fixed": 4.0, "hazards": "off",
				"spawns": [[17.0, 78.0], [22.0, 84.0]]})
		"art_sudden":
			c.merge({"squads": 2, "map": "test", "seed": 0, "units": 1, "hp": 1000, "sd_rotations": 1, "think": 0.2, "weapon": "skip", "hazards": "off"})
		"art_net":
			c.merge({"squads": 2, "turn_time": 15, "hp": 5000, "units": 2, "sd_rotations": 99, "no_drown": true})
		"art_terrain":
			c["squads"] = 2
		"art_human":
			c.merge({"squads": 2, "map": "test", "seed": 0, "units": 1, "first": 0, "humans": [1], "turn_time": 8,
				"hazards": "off", "hp": 1000, "sd_rotations": 99})
		"art_guard":
			c.merge({"squads": 2, "map": "test", "seed": 0, "units": 1, "first": 0, "humans": [1, 900], "turn_time": 3,
				"hazards": "off", "hp": 5000, "sd_rotations": 99, "think": 0.3})
		"art_practice":
			c.merge({"squads": 2, "map": "test", "seed": 0, "units": 1, "hp": 1000, "sd_rotations": 1, "think": 0.2,
				"weapon": "skip", "hazards": "off"})
		"art_empty":
			c.merge({"squads": 2, "order": []})


## Server start (after the round machine): extra bot bodies; art_terrain runs and quits here.
func start() -> void:
	if lab() == "art_terrain":
		_terrain_lab()
		return
	var n := int(mode.lab_cfg.get("squads", 2))
	for k in n - 1:
		var pid := 900 + k
		mode.game.spawn("player", mode.round_spawn(pid, k + 1), {"peer": pid, "name": "Bot%d" % k, "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
	if lab() == "art_practice":
		mode.practicing = true   # (as the pre-match screen's practice sets it)


func on_started() -> void:
	if lab() == "art_practice":
		_prac_started()
		return
	m["squads"] = mode.squads.size()
	m["units"] = mode.units.size()
	m["map"] = mode.terrain.map_id
	m["seed"] = mode.level_seed


func tick(dt: float) -> void:
	t += dt
	match lab():
		"art_human":
			_human_tick(dt)
		"art_guard":
			_guard_tick(dt)
			if t > 300.0:
				_fail("stuck: %s" % str(_g))
				_report()
		"art_practice":
			if t > 1800.0:
				_fail("practice didn't start over (%s)" % str(m))
				_report()
		"art_ffa_2", "art_ffa_4", "art_ffa_6":
			if t > 2400.0:
				_fail("no winner after %.0f s of play (turn %d, rotation %d)" % [t, mode.turn_n, mode.rotation_n])
				_report()
		"art_weapons":
			_jet_tick()
			if t > 400.0:
				_fail("weapon sequence stuck at %d" % _wi)
				_report()
		"art_sudden":
			if t > 900.0:
				_fail("the sea never finished it (rotation %d, sea %.1f)" % [mode.rotation_n, mode.sea])
				_report()
		"art_net":
			_net_tick(dt)


# ------------------------------------------------------------------ events from the match

func on_event(what: String, d: Dictionary) -> void:
	match what:
		"turn":
			_turns.append(d)
			_sea_log.append(snappedf(mode.sea, 0.01))
			if lab() == "art_weapons":
				_wi += 1
				mode.lab_cfg["weapon"] = SEQ[_wi] if _wi < SEQ.size() else "skip"
				if _wi >= SEQ.size():
					_weapons_report()
		"launch":
			_launch_t[int(d.id)] = {"t": t, "w": str(d.w), "fuse": float(d.fuse)}
			m["launched"] = str(d.w)
			m["power"] = snappedf(float(d.power), 0.01)
			if lab() == "art_weapons" and str(d.w) == "rocket" and mode._bot != null:
				m["rocket_pred"] = [snappedf(mode._bot.pred.x, 0.01), snappedf(mode._bot.pred.y, 0.01)]
		"boom":
			if str(d.w) in ["mine", "drum"]:
				m["hazard_booms"] = int(m.get("hazard_booms", 0)) + 1
			var sid := int(d.sid)
			if _launch_t.has(sid):
				var l: Dictionary = _launch_t[sid]
				if l.w == "rocket" and not m.has("rocket_hit"):
					m["rocket_hit"] = [snappedf((d.p as Vector2).x, 0.01), snappedf((d.p as Vector2).y, 0.01)]
				if l.w == "grenade" and not m.has("grenade_fuse_s"):
					m["grenade_fuse_s"] = snappedf(t - float(l.t), 0.01)
					m["grenade_fuse_set"] = l.fuse
				if l.w == "airstrike":
					m["airstrike_booms"] = int(m.get("airstrike_booms", 0)) + 1
		"hitscan":
			m["shotgun_shots"] = int(m.get("shotgun_shots", 0)) + 1
			if int(d.left) <= 0:
				_sg_check = true   # (checked next tick: the turn moves on right after this event)
			if int(d.unit) != 0:
				m["shotgun_hits"] = int(m.get("shotgun_hits", 0)) + 1
		"strike":
			m["airstrike_bombs"] = int(d.n)
			for id in d.ids:
				_launch_t[int(id)] = {"t": t, "w": "airstrike", "fuse": -1.0}
		"sudden":
			m["sudden_at_rotation"] = int(d.rot)
			m["sea_rate"] = snappedf(float(d.rate), 0.01)
			m["map_top"] = snappedf(float(d.top), 0.1)
		"drown":
			m["drowned"] = int(m.get("drowned", 0)) + 1
		"turn_end":
			_hash_at[mode.terrain.seq] = mode.terrain.full_hash()
		"practice_reset":
			m["resets"] = int(m.get("resets", 0)) + 1
			m["reset_clean"] = not mode._started and mode.squads.is_empty() and mode.units.is_empty() and mode.shots.is_empty() \
				and mode.props.is_empty() and mode.terrain.seq == 0 and mode.terrain.full_hash() == int(m.get("_hash0", -1)) \
				and mode.turn_n == 0 and mode.rotation_n == 0 and not mode.sudden and is_equal_approx(mode.sea, Terrain.SEA0)
		"over":
			m["winners"] = (d.squads as Array).size()
			m["turns"] = mode.turn_n
			m["rotations"] = mode.rotation_n
			m["sudden"] = mode.sudden
			m["game_s"] = snappedf(t, 0.1)
			m["wall_s"] = snappedf((Time.get_ticks_msec() - _t0) / 1000.0, 0.1)
			match lab():
				"art_empty":
					m["phase"] = str(mode.phase)
					if not (d.squads as Array).is_empty() or not mode.squads.is_empty() or str(mode.phase) != "post":
						_fail("an empty match didn't end at once (%s)" % str(m))
					_report()
				"art_practice":
					m["overs"] = int(m.get("overs", 0)) + 1
				"art_ffa_2", "art_ffa_4", "art_ffa_6":
					if int(m.winners) < 1 or int(m.winners) > 2:
						_fail("%d winners" % int(m.winners))
					_report()
				"art_sudden":
					_sudden_report()
				"art_net":
					_net_report()
				"art_weapons":
					if _wi < SEQ.size():
						_fail("the match ended before the weapon sequence (%d)" % _wi)
					_report()


# ------------------------------------------------------------------ art_weapons

## The lab drives the jump pack turn itself (bots don't fly).
func drives(u) -> bool:
	return lab() == "art_weapons" and str(mode.lab_cfg.get("weapon", "")) in ["jetpack", "plate"] and mode.tphase == "aim"


func drive(u, dt: float) -> Dictionary:
	if str(mode.lab_cfg.weapon) == "plate":
		return _drive_plate(u, dt)
	if not _jet.has("y0"):
		_jet = {"y0": u.y, "max": u.y, "t": 0.0}
		mode.pick(Weapons.index_of("jetpack"), 3)
	_jet.t = float(_jet.t) + dt
	_jet.max = maxf(float(_jet.max), u.y)
	if not m.has("jet_done"):
		m["jet_rise_m"] = snappedf(float(_jet.max) - float(_jet.y0), 0.01)
	var b := 0
	if float(_jet.t) > 0.3 and float(_jet.t) < 0.4:
		b = 2   # switch it on
	elif float(_jet.t) > 0.5 and float(_jet.t) < 2.0:
		b = 1   # thrust up
	if float(_jet.t) > 2.0 and u.ground and not m.has("jet_done"):
		m["jet_done"] = true
		mode.pick(Weapons.index_of("skip"), 3)
	if m.has("jet_done") and float(_jet.t) > 2.2:
		b = 2 if fmod(float(_jet.t), 0.2) < 0.1 else 0   # Hold Position: end the turn
	return {"dir": 0, "b": b, "aim": mode.muzzle(u) + Vector2(1, 0)}


var _sg_check := false


var _pl := {}


## The plate turn: a plate 3 m ahead and 2.5 m up, where there was air; then end the turn.
func _drive_plate(u, dt: float) -> Dictionary:
	if _pl.is_empty():
		var at: Vector2 = mode.muzzle(u) + Vector2(u.facing * 3.0, 2.5)
		_pl = {"t": 0.0, "at": at, "was": mode.terrain.solid(at.x, at.y), "seq": mode.terrain.seq}
		mode.pick(Weapons.index_of("plate"), 3)
	_pl.t = float(_pl.t) + dt
	var b := 0
	if float(_pl.t) > 0.2 and float(_pl.t) < 0.3:
		b = 2
	if float(_pl.t) > 0.6 and not m.has("plate_solid"):
		var at: Vector2 = _pl.at
		m["plate_solid"] = mode.terrain.solid(at.x, at.y) and not bool(_pl.was)
		m["plate_seq"] = mode.terrain.seq - int(_pl.seq)
		m["plate_turn_kept"] = mode.tphase == "aim"
		mode.pick(Weapons.index_of("skip"), 3)
	if m.has("plate_solid") and float(_pl.t) > 0.8:
		b = 2 if fmod(float(_pl.t), 0.2) < 0.1 else 0
	return {"dir": 0, "b": b, "aim": _pl.at}


func _jet_tick() -> void:
	if _sg_check:
		_sg_check = false
		m["shotgun_turn_ended"] = mode.tphase in ["retreat", "settle"]


func _weapons_report() -> void:
	if m.has("rocket_pred") and m.has("rocket_hit"):
		var miss := Vector2(m.rocket_pred[0], m.rocket_pred[1]).distance_to(Vector2(m.rocket_hit[0], m.rocket_hit[1]))
		m["rocket_miss_m"] = snappedf(miss, 0.01)
		if miss > 0.5:
			_fail("rocket landed %.2f m from the solve" % miss)
	else:
		_fail("no rocket solve/hit (%s / %s)" % [str(m.get("rocket_pred")), str(m.get("rocket_hit"))])
	if absf(float(m.get("grenade_fuse_s", 0.0)) - float(m.get("grenade_fuse_set", 3.0))) > 0.1:
		_fail("grenade went off after %s s, fuse %s" % [str(m.get("grenade_fuse_s")), str(m.get("grenade_fuse_set"))])
	if int(m.get("shotgun_shots", 0)) != 2 or not bool(m.get("shotgun_turn_ended", false)):
		_fail("shotgun: %d shots, turn ended %s" % [int(m.get("shotgun_shots", 0)), str(m.get("shotgun_turn_ended"))])
	if int(m.get("airstrike_booms", 0)) < 4 or int(m.get("airstrike_bombs", 0)) != 5:
		_fail("airstrike: %d bombs, %d booms" % [int(m.get("airstrike_bombs", 0)), int(m.get("airstrike_booms", 0))])
	if float(m.get("jet_rise_m", 0.0)) < 2.0:
		_fail("jump pack rose %s m" % str(m.get("jet_rise_m")))
	if not bool(m.get("plate_solid", false)) or int(m.get("plate_seq", 0)) != 1 or not bool(m.get("plate_turn_kept", false)):
		_fail("steel plate: solid %s, events %s, turn kept %s" % [str(m.get("plate_solid")), str(m.get("plate_seq")), str(m.get("plate_turn_kept"))])
	_report()


# ------------------------------------------------------------------ art_human

var _hu := {"t": 0.0, "x0": 0.0}


func _human_tick(dt: float) -> void:
	if mode.active_sq != 0:
		return
	var u = mode.unit(mode.active)
	if u == null:
		return
	var turn := int(mode.turn_n)
	if turn == 1:
		if mode.tphase != "aim":
			return
		_hu.t = float(_hu.t) + dt
		var tt: float = _hu.t
		var dir := 0
		var b := 0
		if tt < 0.05:
			_hu.x0 = u.x
		if tt < 1.0:
			dir = 1
		elif tt < 1.05:
			b = 1   # one jump
		elif tt > 2.5 and tt < 2.6:
			mode._take_pick(1, Weapons.index_of("grenade"), 2)
		elif tt > 2.8 and tt < 3.5:
			b = 2   # hold to charge, then let go
		if tt > 1.0 and not m.has("walked_m"):
			m["walked_m"] = snappedf(absf(u.x - float(_hu.x0)), 0.01)
		if tt > 1.45 and not m.has("jumped"):   # (a jump waits FLIP_WINDOW for a second press: a backflip)
			m["jumped"] = not u.ground
		mode._take_ctl(1, dir, b, mode.muzzle(u) + Vector2(4.0, 3.0))
		mode._take_ctl(900, 1, 2, Vector2.ZERO)   # (someone else's input: ignored)
	elif turn == 3 and not m.has("timeout_s"):
		if mode.tphase == "aim":
			_hu["t3"] = float(_hu.get("t3", 0.0)) + dt
		elif mode.tphase == "settle" and _hu.has("t3"):
			m["timeout_s"] = snappedf(float(_hu.t3), 0.1)
			if absf(float(m.timeout_s) - 8.0) > 0.2:
				_fail("an idle turn lasted %s s, turn time 8" % str(m.timeout_s))
			if not m.has("launched") or not m.has("grenade_fuse_s"):
				_fail("the grenade wasn't thrown (%s)" % str(m))
			if float(m.get("walked_m", 0.0)) < 1.0 or not bool(m.get("jumped", false)):
				_fail("walk %s m, jumped %s" % [str(m.get("walked_m")), str(m.get("jumped"))])
			if absf(float(m.get("grenade_fuse_s", 0.0)) - 2.0) > 0.1:
				_fail("fuse 2 picked, went off after %s s" % str(m.get("grenade_fuse_s")))
			_report()


# ------------------------------------------------------------------ art_guard

var _g := {}


func _guard_tick(dt: float) -> void:
	var turn := int(mode.turn_n)
	var u = mode.unit(mode.active)
	if u == null:
		return
	if turn == 1 and mode.tphase == "aim" and not _g.has("t1"):
		_g["t1"] = true
		mode.game.prematch.away[900] = true   # (900 wasn't READY when the match started)
		mode.ctl.erase(1)
		mode._take_ctl(1, 0, 0, Vector2(INF, 3.0))
		mode._take_ctl(1, 0, 0, Vector2(NAN, NAN))
		m["nonfinite_dropped"] = not mode.ctl.has(1)
		mode._take_ctl(1, 0, 0, Vector2(1e9, -1e9))
		var ap: Vector2 = mode.ctl.get(1, {}).get("aim", Vector2.INF)
		m["far_clamped"] = ap.is_finite() and ap.x <= mode.terrain.width_m() + mode.AIM_MARGIN + 0.01 \
			and ap.y >= -mode.AIM_MARGIN - 0.01
		var n: int = mode.terrain.chunks_x() * mode.terrain.chunks_y()
		var ask := PackedInt32Array([0, 0, 0, 1, 1, -5, n, n + 99])
		for k in n * 3:
			ask.append(k % n)
		var got: PackedInt32Array = mode.fix_list(55, ask)
		var uniq := {}
		for c in got:
			uniq[c] = true
		m["fix_n"] = got.size()
		m["fix_ok"] = got.size() == n and uniq.size() == n and got[0] == 0 and got[1] == 1
		m["fix_again"] = mode.fix_list(55, PackedInt32Array([2])).size()
		# then nothing pressed: the turn clock runs out (idle)
	elif turn == 2 and mode.tphase == "aim" and not _g.has("t2"):
		_g["t2"] = true
		m["idle_marked"] = mode._idle.has(1)
		m["away_is_ai"] = mode._is_ai(900)
	elif turn == 2 and mode.tphase == "aim" and mode._bot != null:
		m["away_bot_played"] = true
	elif turn == 3 and mode.tphase == "aim" and not _g.has("t3"):
		_g["t3"] = true
		_g["t3_t"] = t
	elif turn == 3 and mode.tphase == "aim" and _g.has("t3_t") and t - float(_g.t3_t) > 0.2 and not _g.has("woke"):
		m["idle_bot_played"] = mode._bot != null and mode._is_ai(1)
		_g["woke"] = true
		mode._take_ctl(1, 1, 0, mode.muzzle(u) + Vector2(4.0, 3.0))   # a press: back in control
		m["woke_up"] = not mode._idle.has(1) and not mode._is_ai(1)
		m["ctl_taken"] = mode.ctl.has(1) and int(mode.ctl[1].dir) == 1
		mode.game.prematch.away[900] = true
		mode.active_sq = 1   # (a press from the AWAY owner while it's their squad's turn wakes them too)
		mode._take_ctl(900, 0, 1, Vector2(10, 10))
		m["away_woke"] = not mode.is_away(900)
		mode.active_sq = 0
		for k in ["nonfinite_dropped", "far_clamped", "fix_ok", "idle_marked", "away_is_ai", "away_bot_played",
				"idle_bot_played", "woke_up", "ctl_taken", "away_woke"]:
			if not bool(m.get(k, false)):
				_fail(k)
		if int(m.get("fix_again", -1)) != 0:
			_fail("a second repair request in one turn got %s chunks" % str(m.get("fix_again")))
		_report()


# ------------------------------------------------------------------ art_practice

func _prac_started() -> void:
	m["starts"] = int(m.get("starts", 0)) + 1
	if int(m.starts) == 1:
		m["_hash0"] = mode.terrain.full_hash()
		m["squads"] = mode.squads.size()
		return
	m["squads_again"] = mode.squads.size()
	if int(m.get("overs", 0)) < 1 or int(m.get("resets", 0)) < 1 or not bool(m.get("reset_clean", false)) \
			or int(m.squads_again) != int(m.squads):
		_fail("practice restart: %s" % str(m))
	_report()


# ------------------------------------------------------------------ art_sudden

func _sudden_report() -> void:
	m["sea_by_turn"] = _sea_log
	var sdr := int(mode.lab_cfg.sd_rotations)
	if not m.has("sudden_at_rotation"):
		_fail("sudden death never started")
	for i in range(1, _sea_log.size()):
		if float(_sea_log[i]) < float(_sea_log[i - 1]):
			_fail("the sea went down")
	if int(m.get("drowned", 0)) < 1:
		_fail("nobody drowned")
	if mode.rotation_n > sdr + 5:
		_fail("took %d rotations (sudden death at %d)" % [mode.rotation_n, sdr])
	_report()


# ------------------------------------------------------------------ art_net

func _net_tick(_dt: float) -> void:
	if _kids.is_empty() and t > 0.3:
		_spawn_client(0)   # two real --join clients from the start...
		_spawn_client(1)
	if _kids.size() == 2 and mode.turn_n >= 3 and mode.terrain.seq > 0:
		_spawn_client(2)   # ...and a late joiner once there are craters (it gets the packed grid)
		_late_t = t
	var a: Dictionary = _reps.get(_kid_pid(0), {})
	var c: Dictionary = _reps.get(_kid_pid(2), {})
	var done: bool = mode.turn_n >= 8 and int(a.get("checks", 0)) >= 4 and int(c.get("checks", 0)) >= 2
	if (done and mode.tphase == "start") or t > 420.0:
		_net_report()


var _kid_pids: Array = []


func _kid_pid(i: int) -> int:
	# a client is known by the name it joined with
	for pid in Net.players:
		if str(Net.players[pid].name) == "ArtNet%d" % i:
			return int(pid)
	return -1


func _spawn_client(i: int) -> void:
	var path := ProjectSettings.globalize_path("user://lab_artnet%d%s.log" % [i, Net.Wallet.lab_tag()])
	DirAccess.remove_absolute(path)
	_logs.append(path)
	var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=ArtNet%d" % i, "--bot", "--lab=art_net_client"])
	_kids.append(OS.create_process(OS.get_executable_path(), args))


func client_report(pid: int, rep: Dictionary) -> void:
	_reps[pid] = rep


func _net_report() -> void:
	for k in _kids:
		if int(k) > 0:
			OS.kill(int(k))
	m["turns"] = mode.turn_n
	m["host_seq"] = mode.terrain.seq
	for i in 3:
		var pid := _kid_pid(i)
		var r: Dictionary = _reps.get(pid, {})
		var tag: String = ["first", "second", "late"][i]
		m[tag] = {"checks": int(r.get("checks", 0)), "mismatched": int(r.get("mismatched", 0)), "healed": int(r.get("healed", 0)),
			"seq": int(r.get("seq", -1)), "skipped": int(r.get("skipped", 0)), "gaps": int(r.get("gaps", 0)), "units": int(r.get("units", 0)), "roster": int(r.get("roster", 0))}
		if r.is_empty():
			_fail("client %d never reported" % i)
			continue
		var seq := int(r.seq)
		if _hash_at.has(seq) and int(_hash_at[seq]) != int(r.full):
			_fail("client %d grid differs from the host's at seq %d" % [i, seq])
		elif not _hash_at.has(seq) and seq == mode.terrain.seq and mode.terrain.full_hash() != int(r.full):
			_fail("client %d grid differs from the host's now" % i)
		if int(r.roster) != mode.squads.size():
			_fail("client %d sees %d squads, host %d" % [i, int(r.roster), mode.squads.size()])
		if int(r.seed) != mode.terrain.seed_n or str(r.map) != mode.terrain.map_id:
			_fail("client %d built %s/%d, host %s/%d" % [i, str(r.map), int(r.seed), mode.terrain.map_id, mode.terrain.seed_n])
		if i == 0 and (int(r.mismatched) < 1 or int(r.healed) < 1):
			_fail("the corrupted chunk wasn't found and healed (mismatched %d, healed %d)" % [int(r.mismatched), int(r.healed)])
		if i > 0 and int(r.mismatched) > 0:
			_fail("client %d had %d mismatched chunks" % [i, int(r.mismatched)])
	for lp in _logs:
		var fa := FileAccess.open(str(lp), FileAccess.READ)
		if fa != null:
			var txt := fa.get_as_text()
			if txt.count("SCRIPT ERROR") > 0:
				_fail("client script errors (%s)" % str(lp).get_file())
	_report()


# ------------------------------------------------------------------ art_terrain

func _terrain_lab() -> void:
	# 1. same seed, same bytes
	var a := Terrain.new()
	a.generate("island", 4242, 4)
	var b := Terrain.new()
	b.generate("island", 4242, 4)
	if a.full_hash() != b.full_hash():
		_fail("seed 4242 built two different grids")
	var c := Terrain.new()
	c.generate("island", 4243, 4)
	if a.full_hash() == c.full_hash():
		_fail("seeds 4242 and 4243 built the same grid")
	# 2. spawns over many seeds and sizes
	var bad := 0
	var why: Array = []
	var tried := 0
	var gen_ms := 0
	for n in [2, 4, 6]:
		for s in range(1, 13):
			var g := Terrain.new()
			var t0 := Time.get_ticks_msec()
			g.generate("island", s * 7919, n)
			gen_ms = maxi(gen_ms, Time.get_ticks_msec() - t0)
			var per := 4 if n <= 3 else 3
			var sp: Array = g.spawns(s * 7919, n, per)
			tried += 1
			var all: Array = []
			for sq in sp:
				all.append_array(sq)
			if all.size() != n * per:
				bad += 1
				why.append("%d/%d count" % [n, s])
				continue
			for p in all:
				if p.y < Terrain.SEA0 + 2.0 or not Sim.fits(g, p.x, p.y) or not Sim.supported(g, p.x, p.y):
					bad += 1
					why.append("%d/%d spot %s" % [n, s, str(p)])
					break
			var close := 0
			for i in all.size():
				for j in range(i + 1, all.size()):
					if (all[i] as Vector2).distance_to(all[j]) < 1.5:
						close += 1
			if close > 0:
				bad += 1
				why.append("%d/%d %d close pairs (%d spots)" % [n, s, close, g.stand_spots().size()])
	m["seeds_tried"] = tried
	m["bad_spawn_sets"] = bad
	if not why.is_empty():
		m["spawn_why"] = why.slice(0, 6)
	m["gen_ms_max"] = gen_ms
	if bad > 0:
		_fail("%d spawn problems over %d generated maps" % [bad, tried])
	var tm := Terrain.new()
	tm.generate("test", 0, 6)
	var tsp: Array = tm.spawns(0, 6, 3)
	m["test_map_spawns"] = tsp.size() * (tsp[0] as Array).size()
	# 3. craters in order on two grids; the second one joins half way through via pack/unpack
	var rng := Seeded.new(99, ["craters"])
	var evs: Array = []
	for k in 60:
		evs.append([Terrain.q(rng.f(5.0, a.width_m() - 5.0)), Terrain.q(rng.f(5.0, 40.0)), Terrain.q(rng.f(1.0, 4.0))])
	var x := Terrain.new()
	x.generate("island", 4242, 4)
	for k in 30:
		x.crater_q(evs[k][0], evs[k][1], evs[k][2])
		x.seq += 1
	var y := Terrain.new()
	y.unpack(x.pack())
	m["pack_bytes"] = (x.pack().d as PackedByteArray).size() + (x.pack().m as PackedByteArray).size()
	for k in range(30, 60):
		x.crater_q(evs[k][0], evs[k][1], evs[k][2])
		y.crater_q(evs[k][0], evs[k][1], evs[k][2])
	var hx := x.all_hashes()
	var hy := y.all_hashes()
	var diff := 0
	for i in hx.size():
		if hx[i] != hy[i]:
			diff += 1
	m["chunks"] = hx.size()
	m["chunk_diff_after_craters"] = diff
	if diff > 0 or x.full_hash() != y.full_hash():
		_fail("%d chunks differ after the same craters" % diff)
	if x.full_hash() == a.full_hash():
		_fail("craters changed nothing")
	# a chunk's bytes round-trip, and a corrupted chunk is detected by its hash
	var cid := 5
	var bytes: PackedByteArray = x.chunk_bytes(cid)
	var hb := x.chunk_hash(cid)
	bytes[100] = 255 - bytes[100]
	y.set_chunk_bytes(cid, bytes)
	if y.chunk_hash(cid) == hb:
		_fail("a changed chunk kept its hash")
	y.set_chunk_bytes(cid, x.chunk_bytes(cid))
	if y.chunk_hash(cid) != hb or y.full_hash() != x.full_hash():
		_fail("chunk transfer doesn't round-trip")
	# 4. meshes: every chunk, then a crater's rebuild
	var t1 := Time.get_ticks_usec()
	var tris := 0
	var worst := 0
	for k in a.chunks_x() * a.chunks_y():
		var t2 := Time.get_ticks_usec()
		var mesh: ArrayMesh = TMesh.build(a, k)
		worst = maxi(worst, Time.get_ticks_usec() - t2)
		if mesh != null:
			tris += mesh.surface_get_array_len(0) / 3
	m["mesh_all_ms"] = snappedf((Time.get_ticks_usec() - t1) / 1000.0, 0.1)
	m["mesh_chunk_worst_ms"] = snappedf(worst / 1000.0, 0.1)
	m["triangles"] = tris
	var touched: Array = a.crater_q(Terrain.q(70.0), Terrain.q(20.0), Terrain.q(3.0))
	var t3 := Time.get_ticks_usec()
	for k in touched:
		TMesh.build(a, k)
	m["crater_chunks"] = touched.size()
	m["crater_rebuild_ms"] = snappedf((Time.get_ticks_usec() - t3) / 1000.0, 0.1)
	# the worst common case (design review): a blast right on a chunk corner, so four chunks rebuild
	var corner := Vector2(2 * Terrain.CHUNK * Terrain.CELL, Terrain.CHUNK * Terrain.CELL)   # (32 m, 16 m)
	var t5 := Time.get_ticks_usec()
	var four: Array = a.crater_q(Terrain.q(corner.x), Terrain.q(corner.y), Terrain.q(3.5))
	var stamp_us := Time.get_ticks_usec() - t5
	var t4 := Time.get_ticks_usec()
	for k in four:
		TMesh.build(a, k)
	m["corner_blast_chunks"] = four.size()
	m["corner_blast_stamp_ms"] = snappedf(stamp_us / 1000.0, 0.01)
	m["corner_blast_rebuild_ms"] = snappedf((Time.get_ticks_usec() - t4) / 1000.0, 0.1)
	if four.size() != 4:
		_fail("a corner blast touched %d chunks, not 4" % four.size())
	# 5. a unit dropped from 6 m lands (and hurts a little); walking moves it
	var u := Sim.Unit.new()
	var spot := Vector2(20.0, tm.top_at(20.0))
	u.x = spot.x
	u.y = spot.y + 9.0
	u.ground = false
	var dmg := 0
	for k in 300:
		dmg += Sim.step_unit(tm, u, 0, Vector2.ZERO, Sim.DT)
	m["drop_landed"] = u.ground
	m["drop_land_err_m"] = snappedf(absf(u.y - spot.y), 0.01)
	m["drop_dmg"] = dmg
	if not u.ground or absf(u.y - spot.y) > 0.3:
		_fail("a dropped unit didn't land on its spot (ground %s, %.2f m off)" % [str(u.ground), absf(u.y - spot.y)])
	var x0 := u.x
	for k in 60:
		Sim.step_unit(tm, u, 1, Vector2.ZERO, Sim.DT)
	m["walk_1s_m"] = snappedf(absf(u.x - x0), 0.01)
	if absf(u.x - x0) < 0.5:
		_fail("a unit didn't walk")
	_report()


# ------------------------------------------------------------------ report

func _fail(why: String) -> void:
	fails.append(why)


var _done := false


func _report() -> void:
	if _done:
		return
	_done = true
	if not fails.is_empty():
		m["FAIL"] = "; ".join(PackedStringArray(fails.slice(0, 6)))
	mode.lab_m = m
	mode.lab_report()
