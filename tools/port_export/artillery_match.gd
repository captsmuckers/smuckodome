extends RefCounted
## Golden cases: the server-side match of games/artillery (game.gd turn machine + bot.gd). C#: port/core/Artillery/
## Match*.cs + Bot.cs, tests: port/tests/Artillery/Match*Tests.cs, BotTests.cs, MatchLabTests.cs.
##   opt:       opt() / units_per_squad() over lab_cfg and the META defaults.
##   start:     _start_match (+ _place_hazards, _roster) for maps, seeds, rosters and settings: squads, units, props.
##   sessions:  scripted human turns (no bots): every tick of round_tick (_step_world, _control, _fire, _explode,
##              _end_turn, _next_turn, _on_rotation) with a per-turn plan; the events (_emit), lab events and a state
##              digest every 30 ticks.
##   bot_think: one bot's first decision (bot.gd): best shot, prediction, aim point, power, candidates searched.
##   bot_matches: all-bot matches (the art_ffa labs' set-up): the events, lab events and digests.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script). The bot's
## search budget is wall-clock in Godot (Time.get_ticks_usec): here a fake clock that advances 250 us per read
## (C#: Match.Host.TicksUsec), so the search splits over ticks deterministically. BotBrain.skill is a shim
## (host.BotSkill). Global randf/randfn (the bot's walk time and aim noise) are seeded per item.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/artillery/game.gd"
const BOT_PATH := "res://games/artillery/bot.gd"
const SRC := "games/artillery/game.gd"

const CONSTS := ["META", "Terrain", "Sim", "Weapons", "Names", "Seeded", "START_T", "AIM_MARGIN", "SETTLE_MIN",
	"SETTLE_MAX", "CHARGE_T", "FLIP_WINDOW", "WIND_MAX", "SD_DAMAGE", "SQUAD_COLORS"]
const VARS := ["level_seed", "terrain", "units", "squads", "shots", "props", "wind", "sea", "rotation_n", "sudden",
	"sd_rate", "turn_n", "phase_t", "tphase", "active", "active_sq", "weapon", "fuse", "shots_left", "fired", "charge",
	"aim", "aim_pt", "ctl", "_prev_b", "_jump_wait", "_settle_t", "_rot_had", "_shot_id", "_ev_n", "_snap_t", "_bot",
	"_rng", "_sd_start_sea", "_alive_at_settle", "_alive_turn_start", "stats", "view", "lab", "lab_cfg", "_started",
	"_idle", "_turn_input", "_fixed", "watching", "shot_mode"]
const FUNCS := ["opt", "units_per_squad", "_start_match", "_place_hazards", "_props_tick", "_roster", "_is_ai", "_wake",
	"unit", "squad_alive", "alive_squads", "round_tick", "_to_retreat", "_to_settle", "_step_world", "_drown", "_hurt",
	"_control", "muzzle", "_fire", "_explode", "_end_turn", "_next_turn", "_on_rotation", "pick", "_emit",
	"_take_ctl", "_take_pick", "fix_list", "_send_state", "extra_results", "results_rank", "results_unit", "debug_summary"]
## mode.gd / round_mode.gd pieces extra_results needs (award lines and their bookkeeping).
const MODE_VARS := ["awarded", "award_detail"]
const MODE_FUNCS := ["award", "top_of", "note"]

const BOT_CONSTS := ["Sim", "Weapons", "BUDGET_US", "COARSE", "THINK_CAP", "TURN_CAP"]
const BOT_VARS := ["mode", "u", "skill", "st", "t", "_cands", "_ci", "best", "pred", "_walked", "_walk_t", "_walk_dir",
	"_hold", "_press", "_aim_pt", "_power", "_think_min", "_retreat", "_alive", "_total", "_coarse", "_refining",
	"best_fine", "_aim_wait"]
const BOT_FUNCS := ["_init", "_usable", "_make_cands", "tick", "_search", "_sim", "_score", "_offer", "_start_refine",
	"_decide", "_retarget", "_safe_ahead"]

const SHIMS := """
class FakeNet:
	var players := {}
	var lab := ""
	var _x_log: Array = []
	func log_line(s: String) -> void:
		_x_log.append(["log", s])


class FakePrematch:
	var away := {}


class FakeBody:
	var look := ""


class FakeGame:
	var players_by_peer := {}
	var prematch := FakePrematch.new()
	var _x_log: Array = []
	func announce(text: String, big := false) -> void:
		_x_log.append(["say", text, big])


class FakeLab:
	var _x_log: Array = []
	func tick(_dt: float) -> void:
		pass
	func on_started() -> void:
		_x_log.append(["started"])
	func drives(_u) -> bool:
		return false
	func on_event(kind: String, d: Dictionary) -> void:
		var o := {}
		for k in d:
			o[k] = _x_val(d[k])
		_x_log.append([kind, o])
	static func _x_val(v):
		if v is Vector2:
			return [v.x, v.y]
		if v is Array:
			var a: Array = []
			for x in v:
				a.append(_x_val(x))
			return a
		return v


var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var Bot = null
var _x_every: Array = []
var _x_bots := {}
var _x_ev: Array = []
var _x_end: Array = []
var _x_clock := 0


func everyone() -> Array:
	return _x_every.duplicate()


func pname_of(pid: int) -> String:
	return "P%d" % pid


func is_bot_id(pid: int) -> bool:
	return _x_bots.has(pid)


func is_away(pid: int) -> bool:
	return game.prematch.away.has(pid)


func end_round(ids: Array) -> void:
	_x_end.append(ids.duplicate())


func rpc_id(_a = null, _b = null, _c = null, _d = null, _e = null) -> void:
	pass


func _audience() -> Array:
	return []


func _send_state() -> void:
	pass


func clock_usec() -> int:
	_x_clock += 250
	return _x_clock


## The C# port hashes chunks with FNV-1a 32 (port/core/Artillery/Terrain.Grid.cs ChunkHash/FullHash), not Godot's
## hash(): the goldens carry the FNV values (a peer-consistency check only).
static func _x_fnv(b: PackedByteArray) -> int:
	var h := 2166136261
	for x in b:
		h = ((h ^ x) * 16777619) & 0xFFFFFFFF
	return h


func _x_fix(ev: Array) -> Array:
	var e := ev.duplicate()
	if str(e[0]) == "h":
		var hs: Array = []
		for cid in terrain.chunks_x() * terrain.chunks_y():
			var h := _x_fnv(terrain.chunk_bytes(cid))
			hs.append(h - 4294967296 if h >= 2147483648 else h)
		e[3] = hs
	return e


func _x_full_hash() -> int:
	return _x_fnv(terrain.d) ^ (_x_fnv(terrain.m) * 31)


func bot_skill(pid: int) -> float:
	return 0.35 + 0.65 * float((pid * 37) % 100) / 99.0
"""

var Comp: GDScript = null
var BotComp: GDScript = null


func _build() -> bool:
	var c = Cut.new()
	var bot_src: String = c.cut(BOT_PATH, {"consts": BOT_CONSTS, "vars": BOT_VARS, "funcs": BOT_FUNCS, "swaps": {
		"_init": [["BotBrain.skill(pid)", "m.bot_skill(pid)"]],
		"_search": [["Time.get_ticks_usec()", "int(mode.clock_usec())"]],
	}})
	BotComp = c.build("artillery_match", ["extends RefCounted", bot_src])
	if BotComp == null:
		return false
	var src: String = c.cut(PATH, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": {
		"_emit": [["_ev_n += 1", "_ev_n += 1\n\t_x_ev.append(_x_fix(ev))"]],
		# the packed state is returned instead of sent (view.on_state + _c_st rpc)
		"_send_state": [["func _send_state() -> void:", "func _send_state():"],
			["\tif view != null:\n\t\tview.on_state(a, st)\n\tfor pid in _audience():\n\t\trpc_id(pid, \"_c_st\", a, st)", "\treturn [a, st]"]],
	}, "rename": {"_send_state": "_x_send_state"}})
	var mode_src: String = c.cut("res://scripts/modes/mode.gd", {"vars": MODE_VARS, "funcs": MODE_FUNCS})
	var rm_src: String = c.cut("res://scripts/modes/round_mode.gd", {"vars": ["_last_winners"]})
	# LevelSeed (scripts/procgen/level_seed.gd has no class_name): its real label() as an inner class
	var ls_src: String = c.cut("res://scripts/procgen/level_seed.gd", {"consts": ["CLASSIC"], "funcs": ["label"]})
	ls_src = "class LevelSeed:\n\t" + ls_src.replace("\n", "\n\t")
	Comp = c.build("artillery_match", ["extends RefCounted", SHIMS, src, mode_src, rm_src, ls_src])
	return Comp != null


static func v2(v: Vector2) -> Array:
	return [v.x, v.y]


static func col(c: Color) -> Array:
	return [c.r, c.g, c.b, c.a]


## A plain-JSON copy of an emitted event / any loose value (Vector2 -> [x, y], PackedInt32Array -> Array).
static func jv(v):
	if v is float and not is_finite(v):
		return null
	if v is Vector2:
		return [v.x, v.y]
	if v is Array or v is PackedInt32Array or v is PackedFloat32Array:
		var a: Array = []
		for x in v:
			a.append(jv(x))
		return a
	if v is Dictionary:
		var o := {}
		for k in v:
			o[str(k)] = jv(v[k])
		return o
	return v


## A new match object: lab_cfg, the people (pid -> bot?), the level made like build_static does.
func make(cfg: Dictionary, pids: Array, bots: Array, lab_name: String, with_lab: bool):
	var m = Comp.new()
	m.Bot = BotComp
	m.lab_cfg = cfg.duplicate(true)
	m.Net.lab = lab_name
	for pid in pids:
		m._x_every.append(pid)
		if pid in bots:
			m._x_bots[pid] = true
		else:
			var b = FakeBodyRef.new()
			m.game.players_by_peer[pid] = b
		m.Net.players[pid] = {"name": "P%d" % pid, "look": "look%d" % pid}
	if with_lab:
		m.lab = m.FakeLab.new()
	m.level_seed = int(cfg.get("seed", 0))
	m.terrain = m.Terrain.new()
	m.terrain.generate(str(m.opt("map")), m.level_seed, int(cfg.get("squads", clampi(pids.size(), 2, 6))))
	m.sea = m.Terrain.SEA0
	return m


class FakeBodyRef:
	var look := "body"


static func state(m, full := false) -> Dictionary:
	var us: Array = []
	for u in m.units:
		us.append([u.id, u.x, u.y, u.vx, u.vy, u.hp, u.alive, u.ground, u.facing, u.jet, u.fuel, u.walking, u.drowned, u.dmg_turn, u.rest_t, u.flew])
	var ss: Array = []
	for s in m.shots:
		ss.append([s.id, s.w, s.x, s.y, s.vx, s.vy, s.fuse, s.age, s.resting])
	var ps: Array = []
	for p in m.props:
		ps.append([p.id, p.kind, p.x, p.y, p.vy, p.alive, p.fuse])
	var sqs: Array = []
	for sq in m.squads:
		var lk: Array = []
		for k in sq.locker:
			lk.append(sq.locker[k])
		sqs.append([sq.next, sq.out, lk])
	var st := {}
	for k in m.stats:
		st[str(k)] = [m.stats[k].dmg, m.stats[k].kills, m.stats[k].self, m.stats[k].drowned]
	return {"tp": m.tphase, "pt": m.phase_t, "act": m.active, "asq": m.active_sq, "wp": m.weapon, "fz": m.fuse,
		"sl": m.shots_left, "fd": m.fired, "ch": m.charge, "wind": m.wind, "sea": m.sea, "rot": m.rotation_n,
		"sd": m.sudden, "sdr": m.sd_rate, "tn": m.turn_n, "aim": v2(m.aim), "ap": v2(m.aim_pt), "st": m._settle_t,
		"jw": m._jump_wait, "seq": m.terrain.seq, "hash": m._x_full_hash() if full else 0, "units": us, "shots": ss,
		"props": ps, "squads": sqs, "stats": st}


func run(w) -> void:
	if not _build():
		return
	_opt(w)
	_start(w)
	_sessions(w)
	_bot_think(w)
	_bot_matches(w)
	_net_ctl(w)
	_net_pick(w)
	_net_fix(w)
	_net_state(w)


# ------------------------------------------------------------------ opt / units_per_squad

func _opt(w) -> void:
	var items: Array = []
	var cfgs := [{}, {"units": 2}, {"units": 9}, {"units": -1}, {"turn_time": 15, "map": "test"}, {"hazards": "lots", "wind": "off"}]
	for cfg in cfgs:
		var m = Comp.new()
		m.lab_cfg = cfg.duplicate()
		var opts := {}
		for id in ["map", "turn_time", "units", "hp", "sd_rotations", "retreat", "hazards", "wind"]:
			opts[id] = m.opt(id)
		var ups: Array = []
		for n in [1, 2, 3, 4, 5, 6, 7]:
			ups.append(m.units_per_squad(n))
		items.append({"id": "opt %s" % JSON.stringify(cfg), "in": {"cfg": cfg}, "out": {"opt": opts, "units_per_squad": ups}})
	w.write_case("opt", SRC, items)


# ------------------------------------------------------------------ _start_match

func _start(w) -> void:
	var items: Array = []
	var cases: Array = [
		[{"map": "test", "seed": 0}, [1, 2], [2]],
		[{"map": "island", "seed": 7}, [1, 5, 9], [5, 9]],
		[{"map": "island", "seed": 42, "hazards": "lots"}, [3, 1, 2, 4], [2, 4]],
		[{"map": "island", "seed": 123456, "hazards": "off", "units": 2, "hp": 150}, [1, 2, 3, 4, 5, 6], [2, 3, 4, 5, 6]],
		[{"map": "island", "seed": 99, "first": 1}, [10, 20, 30, 40, 50, 60, 70, 80], [20, 30, 40, 50, 60, 70, 80]],
		[{"map": "island", "seed": 5, "order": [4, 2, 3]}, [2, 3, 4], [3]],
		[{"map": "island", "seed": 31337, "spawns": [[10.0, 20.0, 30.0], [60.0, 70.0, 80.0]], "units": 3}, [1, 2], []],
		[{"map": "island", "seed": 2024}, [], []],
		[{"map": "island", "seed": 77, "hazards": "lots", "squads": 6}, [1, 2, 3, 4, 5], [1, 2, 3, 4, 5]],
		[{"map": "island", "seed": 31337, "first": 0, "think": 60.0}, [1, 2, 3], [2, 3]],
	]
	for i in cases.size():
		var c: Array = cases[i]
		var m = make(c[0], c[1], c[2], "art_x" if i % 2 == 0 else "", true)
		if i == 9:
			m.shot_mode = "crater"
		if not c[1].is_empty():
			m.Net.players[c[1][0]]["squad"] = {"name": "Saved Crew", "units": ["Alpha", "", "Charlie"]}
		m._start_match()
		var sqs: Array = []
		for sq in m.squads:
			var lk: Array = []
			for k in sq.locker:
				lk.append([k, sq.locker[k]])
			sqs.append({"pid": sq.pid, "name": sq.name, "color": col(sq.color), "units": sq.units.duplicate(),
				"next": sq.next, "locker": lk, "out": sq.out, "look": sq.look})
		var us: Array = []
		for u in m.units:
			us.append({"id": u.id, "squad": u.squad, "slot": u.slot, "name": u.name, "x": u.x, "y": u.y, "hp": u.hp, "facing": u.facing})
		var ps: Array = []
		for p in m.props:
			ps.append([p.id, p.kind, p.x, p.y])
		items.append({"id": "start#%d" % i, "in": {"cfg": c[0], "pids": c[1], "bots": c[2], "lab": "art_x" if i % 2 == 0 else "", "shot_mode": m.shot_mode},
			"out": {"watching": m.watching.duplicate(), "squads": sqs, "units": us, "props": ps, "roster": jv(_roster_plain(m)),
				"active_sq": m.active_sq, "tphase": m.tphase, "settle_t": m._settle_t, "rng_next": m._rng.randi(),
				"seq": m.terrain.seq, "hash": m._x_full_hash(), "events": jv(m._x_ev), "say": m.game._x_log.duplicate(),
				"log": m.Net._x_log.duplicate(), "lab": m.lab._x_log.duplicate(), "end": m._x_end.duplicate(), "started": m._started}})
	w.write_case("start", SRC, items)


static func _roster_plain(m) -> Array:
	var out: Array = []
	for r in m._roster():
		out.append({"pid": r.pid, "name": r.name, "color": col(r.color), "look": r.look, "units": r.units})
	return out


# ------------------------------------------------------------------ scripted human sessions

## A turn plan: [weapon id, fuse, aim dx, aim dy, hold ticks, walk dir, walk ticks, jump ticks (ticks from the aim
## start where jump is pressed, -1 none), second jump tick].
func _plans(g: RandomNumberGenerator, n: int) -> Array:
	var out: Array = []
	var wids := ["rocket", "grenade", "shotgun", "airstrike", "jetpack", "plate", "skip", "rocket", "grenade"]
	for k in n:
		var wid: String = wids[g.randi_range(0, wids.size() - 1)]
		var j1 := g.randi_range(-1, 40) if g.randf() < 0.4 else -1
		out.append([wid, g.randi_range(0, 6), snappedf(g.randf_range(-12.0, 12.0), 0.25), snappedf(g.randf_range(-3.0, 9.0), 0.25),
			g.randi_range(1, 100), g.randi_range(-1, 1), g.randi_range(0, 90), j1, (j1 + g.randi_range(2, 20)) if j1 >= 0 and g.randf() < 0.5 else -1])
	return out


## The scripted driver: the active squad's owner (a human) follows plan[turn_n % size], relative to the aim start.
static func drive(m, plans: Array, aim_k: Dictionary) -> void:
	if m.tphase != "aim" and m.tphase != "retreat":
		aim_k.clear()
		return
	var sq: Dictionary = m.squads[m.active_sq]
	var u = m.unit(m.active)
	if u == null:
		return
	var pl: Array = plans[m.turn_n % plans.size()]
	var k := int(aim_k.get("k", 0))
	aim_k["k"] = k + 1
	if k == 0 and m.tphase == "aim":
		m.pick(m.Weapons.index_of(str(pl[0])), int(pl[1]))
	var b := 0
	var dir := 0
	var walk := int(pl[6])
	var hold_from := walk + 2
	if k < walk:
		dir = int(pl[5])
	if k == int(pl[7]) or k == int(pl[8]):
		b |= 1
	if k >= hold_from and k < hold_from + int(pl[4]):
		b |= 2
	if m.tphase == "retreat":
		dir = -int(pl[5]) if int(pl[5]) != 0 else 1
		b = 0
	var ap := Vector2(u.x + float(pl[2]), u.y + float(pl[3]))
	if dir != 0 or b & 15 != 0:
		m._turn_input = true
	m.ctl[sq.pid] = {"dir": dir, "b": b, "aim": ap}


func _sessions(w) -> void:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 99173
	var cases: Array = [
		[{"map": "test", "seed": 0, "first": 0, "wind": "off"}, [1, 2], 2400],
		[{"map": "island", "seed": 7, "turn_time": 15, "retreat": 2}, [1, 2, 3], 4000],
		[{"map": "island", "seed": 42, "hazards": "lots", "sd_rotations": 3, "turn_time": 15, "retreat": 2, "hp": 50}, [1, 2], 9000],
		[{"map": "island", "seed": 123, "wind": "strong", "units": 2, "turn_time": 15}, [1, 2, 3, 4], 5000],
		[{"map": "island", "seed": 900, "hazards": "lots", "sd_rotations": 3, "hp": 50, "turn_time": 15, "retreat": 2, "units": 2}, [1, 2, 3], 12000],
		[{"map": "test", "seed": 3, "wind_fixed": 4.5, "units": 2, "turn_time": 15}, [5, 6], 3000],
	]
	for i in cases.size():
		var c: Array = cases[i]
		var plans := _plans(g, 7)
		seed(500 + i)
		var m = make(c[0], c[1], [], "", true)
		var aim_k := {}
		var digests: Array = []
		var dt := 1.0 / 60.0
		var ticks := 0
		for t in int(c[2]):
			drive(m, plans, aim_k)
			m.round_tick(dt)
			ticks += 1
			if t % 90 == 0:
				digests.append(state(m))
			if m.tphase == "over":
				break
		items.append({"id": "session#%d" % i, "in": {"cfg": c[0], "pids": c[1], "ticks": c[2], "plans": plans},
			"out": {"ticks": ticks, "events": jv(m._x_ev), "lab": jv(m.lab._x_log), "say": m.game._x_log.duplicate(),
				"log": m.Net._x_log.duplicate(), "end": m._x_end.duplicate(), "final": state(m, true), "digests": digests}})
	w.write_case("sessions", SRC, items)


# ------------------------------------------------------------------ bot.gd: one decision

static func bot_view(b) -> Dictionary:
	var best := {}
	for k in b.best:
		best[k] = jv(b.best[k])
	return {"st": b.st, "skill": b.skill, "think_min": b._think_min, "cands": b._cands.size(), "ci": b._ci,
		"coarse": b._coarse.size(), "refining": b._refining, "best": best, "pred": [b.pred.x, b.pred.y] if b.pred.is_finite() else null,
		"aim_pt": v2(b._aim_pt), "power": b._power, "walk_dir": b._walk_dir, "walk_t": b._walk_t, "walked": b._walked,
		"aim_wait": b._aim_wait, "total": b._total}


func _bot_think(w) -> void:
	var items: Array = []
	var cases: Array = [
		[{"map": "test", "seed": 0, "first": 0, "wind_fixed": 0.0}, 101],
		[{"map": "test", "seed": 0, "first": 1, "wind_fixed": 3.0, "skill": 1.0}, 102],
		[{"map": "island", "seed": 31337, "first": 0, "weapon": "rocket", "skill": 1.0, "think": 0.4, "wind_fixed": 7.5}, 103],
		[{"map": "island", "seed": 31337, "first": 0, "weapon": "grenade", "skill": 0.6}, 104],
		[{"map": "island", "seed": 7, "first": 0, "weapon": "shotgun"}, 105],
		[{"map": "island", "seed": 7, "first": 1, "weapon": "airstrike", "skill": 0.9}, 106],
		[{"map": "island", "seed": 42, "first": 0}, 107],
		[{"map": "island", "seed": 42, "first": 2, "skill": 0.35}, 108],
		[{"map": "island", "seed": 555, "first": 1, "units": 2}, 109],
		[{"map": "island", "seed": 8080, "first": 0, "hazards": "lots"}, 110],
		[{"map": "island", "seed": 31337, "first": 0, "weapon": "jetpack"}, 111],
		[{"map": "island", "seed": 2, "first": 0, "units": 1, "skill": 0.8}, 112],
	]
	for i in cases.size():
		var c: Array = cases[i]
		seed(int(c[1]))
		var pids := [1, 2, 3] if i % 3 == 1 else [1, 2]
		var m = make(c[0], pids, pids, "art_x", false)
		var dt := 1.0 / 60.0
		var trace: Array = []
		var ticks := 0
		var dec := {}
		for t in 1200:
			m.round_tick(dt)
			ticks += 1
			if m._bot != null:
				var b = m._bot
				if trace.size() < 400:
					var cc: Dictionary = m.ctl.get(m.squads[m.active_sq].pid, {})
					trace.append([ticks, b.st, b._ci, int(cc.get("dir", 0)), int(cc.get("b", 0)), v2(cc.get("aim", Vector2.ZERO))])
				if dec.is_empty() and b.st != "think" and b.st != "walk":
					dec = bot_view(b)
			if m.tphase == "settle" and not dec.is_empty():
				break
		items.append({"id": "bot_think#%d" % i, "in": {"cfg": c[0], "pids": pids, "seed": c[1]},
			"out": {"ticks": ticks, "decision": dec, "trace": trace, "events": jv(m._x_ev), "final": state(m, true)}})
	w.write_case("bot_think", "games/artillery/bot.gd", items)


# ------------------------------------------------------------------ whole bot matches

func _bot_matches(w) -> void:
	var items: Array = []
	var cases: Array = [
		[{"map": "island", "seed": 4242, "sd_rotations": 3, "turn_time": 15, "retreat": 2}, [1, 2], 41, 40000],
		[{"map": "island", "seed": 1717, "sd_rotations": 3, "turn_time": 15, "retreat": 2, "hazards": "lots"}, [1, 2, 3, 4], 42, 40000],
		[{"map": "test", "seed": 0, "sd_rotations": 3, "units": 2}, [1, 2, 3], 43, 40000],
	]
	for i in cases.size():
		var c: Array = cases[i]
		seed(int(c[2]))
		var m = make(c[0], c[1], c[1], "art_x", true)
		var dt := 1.0 / 60.0
		var digests: Array = []
		var ticks := 0
		for t in int(c[3]):
			m.round_tick(dt)
			ticks += 1
			if t % 120 == 0:
				digests.append(state(m))
			if m.tphase == "over":
				break
		items.append({"id": "bot_match#%d" % i, "in": {"cfg": c[0], "pids": c[1], "seed": c[2], "ticks": c[3]},
			"out": {"ticks": ticks, "events": jv(m._x_ev), "lab": jv(m.lab._x_log), "end": m._x_end.duplicate(),
				"final": state(m, true), "digests": digests, "clock": m._x_clock}})
	w.write_case("bot_matches", SRC, items)


# ------------------------------------------------------------------ P4-ART-04: requests, packed state, results

## Ticks a fresh match (nobody driving) until the first aim phase (or a tick cap).
static func to_aim(m, cap := 600) -> void:
	var dt := 1.0 / 60.0
	for t in cap:
		m.round_tick(dt)
		if m.tphase == "aim":
			return


## An aim point from the inputs: [x, y], with "nan" / "inf" / "-inf" strings for the non-finite ones.
static func ap_of(a: Array) -> Vector2:
	var out := Vector2.ZERO
	for k in 2:
		var x = a[k]
		var f := 0.0
		if x is String:
			f = NAN if x == "nan" else (INF if x == "inf" else -INF)
		else:
			f = float(x)
		out[k] = f
	return out


static func ctl_of(m, pid: int):
	if not m.ctl.has(pid):
		return null
	var c: Dictionary = m.ctl[pid]
	return [int(c.get("dir", 0)), int(c.get("b", 0)), jv(c.get("aim", null))]


## _take_ctl from the active owner and others: rejected senders, NaN/INF aims, clamping, waking idle/AWAY owners, AI.
func _net_ctl(w) -> void:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 40401
	var cases: Array = [
		[{"map": "test", "seed": 0, "first": 0}, [1, 2], [], ""],
		[{"map": "island", "seed": 7, "first": 1}, [1, 2, 3], [3], ""],
		[{"map": "island", "seed": 42, "first": 2, "units": 2}, [1, 2, 3], [3], ""],
		[{"map": "island", "seed": 123, "first": 0, "humans": [1]}, [1, 2], [], "art_x"],
		[{"map": "island", "seed": 123, "first": 1, "humans": [1]}, [1, 2], [], "art_x"],
		[{"map": "test", "seed": 3, "first": 1}, [4, 9], [], ""],
	]
	for i in cases.size():
		var c: Array = cases[i]
		seed(800 + i)
		var m = make(c[0], c[1], c[2], c[3], true)
		to_aim(m)
		var owner: int = m.squads[m.active_sq].pid
		var ops: Array = []
		var outs: Array = []
		for k in 60:
			var r := g.randf()
			var op: Array
			if r < 0.08:
				op = ["idle", owner]
			elif r < 0.14:
				op = ["away", owner]
			else:
				var pid: int = owner if g.randf() < 0.75 else ([0, 77] + c[1])[g.randi_range(0, c[1].size() + 1)]
				var ap: Array = [snappedf(g.randf_range(-40.0, m.terrain.width_m() + 40.0), 0.125), snappedf(g.randf_range(-40.0, 110.0), 0.125)]
				var q := g.randf()
				if q < 0.05:
					ap[0] = "nan"
				elif q < 0.1:
					ap[1] = "inf"
				elif q < 0.13:
					ap[0] = "-inf"
				var dir := g.randi_range(-3, 3) if g.randf() < 0.3 else g.randi_range(-1, 1)
				var b := g.randi_range(0, 255) if g.randf() < 0.3 else g.randi_range(0, 3) * (1 if g.randf() < 0.6 else 0)
				op = ["ctl", pid, dir, b, ap]
			ops.append(op)
			match str(op[0]):
				"idle":
					m._idle[op[1]] = true
				"away":
					m.game.prematch.away[op[1]] = true
				"ctl":
					m._take_ctl(op[1], op[2], op[3], ap_of(op[4]))
			var keys: Array = []
			for p in m.ctl:
				keys.append(p)
			outs.append([ctl_of(m, owner), m._turn_input, m._idle.keys(), m.game.prematch.away.keys(), keys])
		items.append({"id": "ctl#%d" % i, "in": {"cfg": c[0], "pids": c[1], "bots": c[2], "lab": c[3], "ops": ops},
			"out": {"owner": owner, "tphase": m.tphase, "after": outs, "log": m.Net._x_log.duplicate()}})
	w.write_case("net_ctl", SRC, items)


## _take_pick / pick: who may pick, when (phase, fired, charging), the locker (empty slots), clamped fuses.
func _net_pick(w) -> void:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 40402
	var cases: Array = [
		[{"map": "test", "seed": 0, "first": 0}, [1, 2], [], ""],
		[{"map": "island", "seed": 7, "first": 1}, [1, 2, 3], [3], ""],
		[{"map": "island", "seed": 42, "first": 2}, [1, 2, 3], [3], ""],
		[{"map": "island", "seed": 5, "first": 0, "humans": [2]}, [1, 2], [], "art_x"],
	]
	var phases := ["aim", "aim", "aim", "start", "retreat", "settle"]
	for i in cases.size():
		var c: Array = cases[i]
		seed(900 + i)
		var m = make(c[0], c[1], c[2], c[3], true)
		to_aim(m)
		var owner: int = m.squads[m.active_sq].pid
		var ops: Array = []
		var outs: Array = []
		for k in 80:
			var r := g.randf()
			var op: Array
			if r < 0.07:
				op = ["phase", phases[g.randi_range(0, phases.size() - 1)]]
			elif r < 0.12:
				op = ["fired", g.randf() < 0.4]
			elif r < 0.17:
				op = ["charge", -1.0 if g.randf() < 0.5 else 0.5]
			elif r < 0.25:
				op = ["locker", g.randi_range(0, m.Weapons.LIST.size() - 1), [0, 0, 1, 2, -1][g.randi_range(0, 4)]]
			elif r < 0.3:
				op = ["pick_direct", g.randi_range(-2, m.Weapons.LIST.size() + 1), g.randi_range(-2, 8)]
			else:
				var pid: int = owner if g.randf() < 0.8 else ([0, 77] + c[1])[g.randi_range(0, c[1].size() + 1)]
				op = ["pick", pid, g.randi_range(-2, m.Weapons.LIST.size() + 1), g.randi_range(-2, 8)]
			ops.append(op)
			match str(op[0]):
				"phase":
					m.tphase = op[1]
				"fired":
					m.fired = op[1]
				"charge":
					m.charge = op[1]
				"locker":
					m.squads[m.active_sq].locker[op[1]] = op[2]
				"pick_direct":
					m.pick(op[1], op[2])
				"pick":
					m._take_pick(op[1], op[2], op[3])
			outs.append([m.weapon, m.fuse, m._turn_input])
		items.append({"id": "pick#%d" % i, "in": {"cfg": c[0], "pids": c[1], "bots": c[2], "lab": c[3], "ops": ops},
			"out": {"owner": owner, "after": outs, "log": m.Net._x_log.duplicate()}})
	w.write_case("net_pick", SRC, items)


## fix_list: valid ids only, each once, at most the chunk count, one request per peer per turn.
func _net_fix(w) -> void:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 40403
	var cases: Array = [
		[{"map": "test", "seed": 0}, [1, 2]],
		[{"map": "island", "seed": 4242}, [1, 2, 3]],
	]
	for i in cases.size():
		var c: Array = cases[i]
		var m = make(c[0], c[1], [], "", false)
		var n: int = m.terrain.chunks_x() * m.terrain.chunks_y()
		var ops: Array = []
		var outs: Array = []
		for k in 60:
			var op: Array
			if g.randf() < 0.2:
				op = ["turn", g.randi_range(0, 4)]
				m.turn_n = op[1]
				outs.append(null)
			else:
				var cids: Array = []
				var cnt := g.randi_range(0, n + 8) if g.randf() < 0.3 else g.randi_range(0, 5)
				for q in cnt:
					cids.append(g.randi_range(-3, n + 3) if g.randf() < 0.3 else g.randi_range(0, n - 1))
				op = ["fix", c[1][g.randi_range(0, c[1].size() - 1)], cids]
				outs.append(jv(m.fix_list(op[1], PackedInt32Array(cids))))
			ops.append(op)
		items.append({"id": "fix#%d" % i, "in": {"cfg": c[0], "pids": c[1], "ops": ops}, "out": {"chunks": n, "after": outs}})
	w.write_case("net_fix", SRC, items)


static func results_of(m) -> Dictionary:
	m.awarded = []
	m.award_detail = {}
	var lines: Array = m.extra_results()
	return {"extra": lines, "awarded": m.awarded.duplicate(true), "detail": m.award_detail.duplicate(),
		"rank": jv(m.results_rank()), "unit": m.results_unit(), "summary": m.debug_summary(null)}


## Scripted human sessions (like `sessions`): the packed state (_send_state's a + st) every 60 ticks, then the results.
func _net_state(w) -> void:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 40404
	var cases: Array = [
		[{"map": "test", "seed": 0, "first": 0, "wind": "off"}, [1, 2], 2400],
		[{"map": "island", "seed": 42, "hazards": "lots", "sd_rotations": 3, "turn_time": 15, "retreat": 2, "hp": 50}, [1, 2], 9000],
		[{"map": "island", "seed": 900, "hazards": "lots", "sd_rotations": 2, "hp": 40, "turn_time": 15, "retreat": 2, "units": 2}, [1, 2, 3], 12000],
		[{"map": "island", "seed": 123, "wind": "strong", "units": 2, "turn_time": 15}, [1, 2, 3, 4], 3000],
	]
	for i in cases.size():
		var c: Array = cases[i]
		var plans := _plans(g, 7)
		seed(1000 + i)
		var m = make(c[0], c[1], [], "", true)
		var aim_k := {}
		var states: Array = []
		var dt := 1.0 / 60.0
		var ticks := 0
		for t in int(c[2]):
			drive(m, plans, aim_k)
			m.round_tick(dt)
			ticks += 1
			if t % 60 == 0:
				var p: Array = m._x_send_state()
				states.append([ticks, jv(p[0]), jv(p[1])])
			if m.tphase == "over":
				break
		var pz: Array = m._x_send_state()
		states.append([ticks, jv(pz[0]), jv(pz[1])])
		m._last_winners = m._x_end[-1].duplicate() if not m._x_end.is_empty() else []
		var res := [results_of(m)]
		m._x_bots[res[0].awarded[0][0] if not res[0].awarded.is_empty() else c[1][0]] = true   # a bot never takes a title
		res.append(results_of(m))
		m.level_seed = -1
		m._last_winners = [c[1][-1], 999]
		res.append(results_of(m))
		items.append({"id": "state#%d" % i, "in": {"cfg": c[0], "pids": c[1], "ticks": c[2], "plans": plans},
			"out": {"ticks": ticks, "states": states, "end": m._x_end.duplicate(), "results": res}})
	w.write_case("net_state", SRC, items)
