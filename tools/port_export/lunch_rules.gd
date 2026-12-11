extends RefCounted
## P4-LW-01, area lunch_rules (cards P4-LW-09 LunchRules.Consts, 10 .Pick, 11 .Buttons): the rule parts of
## scripts/modes/lunch_wars.gd. lunch_wars.gd extends mode.gd and names Net / game / buttons, so (like kart_rules,
## tools/port_export/_cut.gd) ONE flat script is built from the REAL source text: the constants, vars and functions
## below are cut out of lunch_wars.gd, every line as written, plus shims for the engine side (ILunchEngine in C#):
## a fake game that records spawn / despawn / fx / input erases, a fake Net (players, bots, lab, my_id), buttons
## that record flashes, and the REAL lunch_heroes.gd behind `heroes` (a copy reading m.net_is_bot, as in
## lunch_heroes.gd's exporter). server_start keeps its slot / gate part: the clubhouse, lunch, towers, camps and lab
## set-up belong to later cards and are cut to `pass` here.
##   consts:  every constant of lunch_wars.gd 23-158, the geometry (_f, _at, _near2, _side, _in_yard, _wall_layout,
##            _lane_pts, _chest_out, _locker_pos, spawn_point) over a grid of inputs, settings().
##   pick:    scripted sessions: server_start (team sizes, bots on / off), people joining (spawn_data: taking over
##            bots, new slots, helpers), on_player_spawned, leaving (_slots_tick: back to bots, bodies), the pick
##            timer (_pick_tick: bots' role order, random picks), _can_pick / _random_hero / _bot_hero, pname_of,
##            _open_gates. A snapshot after every op.
##   buttons: on_button / button_enabled / button_refused (pick, random, send, shop) with _send_why / _send / pay
##            (pulled forward from LW-15: the buttons need them), button_lit and led_text over client states, _mmss.

const Cut = preload("res://tools/port_export/_cut.gd")
const LW := "res://scripts/modes/lunch_wars.gd"
const SRC := "scripts/modes/lunch_wars.gd"
const DIR := "user://port_export_lunch_rules"

const CONSTS := ["MATCH_TIME", "PICK_TIME", "FIRST_WAVE", "WAVE_EVERY", "RECESS_LEFT", "FORTIFY_UNTIL", "SCALE_FROM", "TICK",
	"ALLOWANCE", "START_MONEY", "RANDOM_BONUS", "SEND_CAP", "SEND_RATE", "BOSS_CD", "SUPPLY_MAX", "PIECE_HP", "LUNCH_BACK",
	"LUNCH_BACK_LATE", "BOUNTY_R", "XP_R", "LAST_HIT", "SENT_BOUNTY", "ASSIST_T", "ASSIST_R", "PASSIVE_XP", "BUYBACK_CD",
	"RECALL_T", "FOUNTAIN", "FOUNTAIN_R", "TOY_KID_MUL", "NAP_BASE", "NAP_LV", "NAP_TEAM", "NAP_LATE", "HOME", "CLUB", "TABLE",
	"NAP_TENT", "ROAD_Z", "ALLEY_Z", "POOL", "POOL_R", "SANDBOX", "LANES", "CHEST", "CHEST_W", "TOWERS", "TOWER_HP",
	"XP_BIG_TEAM", "TOWER_PER_KID", "TOWER_RANGE", "TOWER_KIDS_YARD", "LOCKER_X", "LOCKER_Z0", "LOCKER_DZ", "SHOP",
	"TREE_COLORS", "UNITS", "WAVE_ROBOT", "WAVE_LOBBER", "WAVE_TANK", "WAVE_MEGA", "MEGA_RALLY", "MEGA_RALLY_R", "MEGA_WAVE",
	"RUSH_T", "RUSH_DMG", "RUSH_TAKEN", "RUSH_SPD", "GUARD_R", "TURRET", "SENDS", "BOSS_LOOKS", "MULT", "HP_TEXT", "BOT_NAMES",
	"SAD_ADJ", "SAD_FOOD", "SAD_DETAIL"]
const VARS := ["team_size", "slots", "kid_hp", "heroes", "chest_q", "boss_at", "boss_n", "gates", "_clock", "_bot_seq", "_cs",
	"_gates_open", "spent", "sent_n", "_bots_on", "_autopilot"]
const FUNCS := ["_f", "_at", "_near2", "_side", "_in_yard", "_wall_layout", "_lane_pts", "_chest_out", "_locker_pos", "spawn_point",
	"settings", "server_start", "_new_slot", "spawn_data", "_take_bot_slot", "on_player_spawned", "_slot_of", "_slot_team",
	"pname_of", "_spawn_bot_body", "_slots_tick", "hero_of_pid", "_team_heroes", "_can_pick", "_pick_hero", "_random_hero",
	"_bot_hero", "_pick_tick", "_close_gate", "_open_gates", "on_button", "button_enabled", "button_refused", "button_lit",
	"_cl_hero", "_cl_team", "led_text", "_mmss", "_send_why", "_send", "pay", "max_hp"]
const SWAPS := {
	"server_start": [["\t\t_build_clubhouse(t)\n", "\t\tpass\n"], ["\t\t_spawn_lunch(t)\n", ""], ["\t\tfor i in TOWERS.size():\n\t\t\t_build_tower(t, i)\n", ""],
		["\t_camps_setup()\n", ""], ["\t_lab_setup()", "\tpass"], ["preload(\"res://scripts/bots.gd\").on()", "game.bots_on()"],
		["var humans := Net.players.size()", "var humans: int = Net.players.size()"]],
	"pname_of": [["super.pname_of(pid)", "game.base_pname(pid)"]],
	"_bot_hero": [["OS.has_environment(\"LW_FULL\")", "Net.lw_full"], ["var hi := LunchHeroes.hero_idx(id)", "var hi: int = LunchHeroes.hero_idx(id)"]],
	"button_lit": [["var me := Net.my_id()", "var me: int = Net.my_id()"]],
	"on_button": [["rpc_id(pid, \"_c_shop\")", "game.rec([\"c_shop_rpc\", pid])"], ["_c_shop()", "game.rec([\"c_shop_local\", pid])"]],
}

const SHIMS := """extends RefCounted
const WHITE := Color(0.95, 0.95, 0.95)
const BLACK := Color(0.08, 0.08, 0.08)
const TEAM_NAMES := ["RED", "BLUE"]
const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
var LunchHeroes = null
var Net = null
var game = null
var buttons = null
var teams := {}

func net_is_bot(pid: int) -> bool:
	return Net.is_bot(pid)
"""


class FakeNet:
	extends RefCounted
	var players := {}     # pid -> {"name"}
	var bots := {}
	var lab := ""
	var lw_full := false
	var me := 1
	func is_bot(pid: int) -> bool:
		return bots.has(pid)
	func my_id() -> int:
		return me


class FakeBody:
	extends RefCounted
	var peer_id := 0
	var eid := 0
	var team := -1
	var pname := ""
	var global_position := Vector3.ZERO


class FakeEnt:
	extends RefCounted
	var eid := 0
	var global_position := Vector3.ZERO


class FakeGame:
	extends RefCounted
	var log: Array = []
	var players_by_peer := {}
	var entities := {}
	var inputs := {}
	var next_eid := 100
	var bots := true
	func rec(e: Array) -> void:
		log.append(e)
	func bots_on() -> bool:
		return bots
	func base_pname(pid: int) -> String:
		return "someone"   # (replaced per world: Net names, then body names)
	func fx(kind: String, pos: Vector3, size := 1.0) -> void:
		rec(["fx", kind, [pos.x, pos.y, pos.z], size])
	func despawn(eid: int) -> void:
		rec(["despawn", eid])
		entities.erase(eid)
		for pid in players_by_peer.keys():
			if players_by_peer[pid].eid == eid:
				players_by_peer.erase(pid)
	func spawn(kind: String, pos: Vector3, data: Dictionary):
		next_eid += 1
		rec(["spawn", kind, [pos.x, pos.y, pos.z], _jd(data), next_eid])
		if kind == "player":
			var b := FakeBody.new()
			b.peer_id = int(data.peer)
			b.eid = next_eid
			b.team = int(data.team)
			b.pname = str(data.name)
			b.global_position = pos
			players_by_peer[b.peer_id] = b
			return b
		var e := FakeEnt.new()
		e.eid = next_eid
		e.global_position = pos
		entities[e.eid] = e
		return e
	static func _jd(x):
		if x is Color:
			return [x.r, x.g, x.b, x.a]
		if x is Vector3:
			return [x.x, x.y, x.z]
		if x is Vector2:
			return [x.x, x.y]
		if x is Dictionary:
			var o := {}
			for k in x:
				o[str(k)] = _jd(x[k])
			return o
		if x is Array:
			return x.map(func(y): return _jd(y))
		return x


class FakeButtons:
	extends RefCounted
	var g = null
	func flash(pid: int, mode: String, bid: String, text: String) -> void:
		g.rec(["flash", pid, mode, bid, text])


## A world whose game.base_pname answers like mode.gd pname_of: Net's name, else the body's, else "someone".
class Game2:
	extends FakeGame
	var net = null
	func base_pname(pid: int) -> String:
		if net.players.has(pid):
			return net.players[pid].name
		var b = players_by_peer.get(pid)
		return str(b.pname) if b != null and str(b.pname) != "" else "someone"


var scr: GDScript = null
var heroes_scr = null


func run(w) -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	var isrc := FileAccess.get_file_as_string("res://scripts/modes/lunch_items.gd")
	var hsrc := FileAccess.get_file_as_string("res://scripts/modes/lunch_heroes.gd")
	var f := FileAccess.open(DIR.path_join("lunch_items.gd"), FileAccess.WRITE)
	f.store_string(isrc)
	f.close()
	f = FileAccess.open(DIR.path_join("lunch_heroes.gd"), FileAccess.WRITE)
	f.store_string(hsrc.replace("Net.is_bot(", "m.net_is_bot(").replace("res://scripts/modes/lunch_items.gd", DIR.path_join("lunch_items.gd")))
	f.close()
	heroes_scr = load(DIR.path_join("lunch_heroes.gd"))
	var cut = Cut.new()
	var pieces: Array = [SHIMS, cut.cut(LW, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": SWAPS})]
	scr = cut.build("lunch_rules", pieces)
	if scr == null or heroes_scr == null:
		w.failed = true
		return
	w.write_case("consts", SRC, _consts())
	w.write_case("pick", SRC, _picks())
	w.write_case("buttons", SRC, _buttons())
	scr = null
	heroes_scr = null


static func _jv(x):
	return FakeGame._jd(x)


func _world(seed_v: int):
	var o = scr.new()
	var net := FakeNet.new()
	var g := Game2.new()
	g.net = net
	var b := FakeButtons.new()
	b.g = g
	o.Net = net
	o.game = g
	o.buttons = b
	o.LunchHeroes = heroes_scr
	seed(seed_v)
	return o


# ------------------------------------------------------------------ consts

func _consts() -> Array:
	var o = _world(1)
	var tabs := {}
	for c in CONSTS:
		tabs[c] = _jv(o.get(c) if o.get(c) != null else scr.get_script_constant_map()[c])
	var items: Array = [{"id": "tables", "in": {}, "out": tabs}]
	var geo: Array = []
	var pts := [Vector2(0, 0), Vector2(16.0, 4.2), Vector2(-28.5, 4.6), Vector2(45.0, -3.0), Vector2(30.61, 0.0), Vector2(-30.6, 2.0), Vector2(0.001, -16.25)]
	for t in 2:
		for v in pts:
			var p3 := Vector3(v.x, 0.4, v.y)
			geo.append({"t": t, "v": _jv(v), "f": o._f(t), "at": _jv(o._at(t, v)), "at_y": _jv(o._at(t, v, 1.2)), "side": o._side(p3),
				"yard": o._in_yard(p3, t), "near2": [o._near2(p3, Vector3(1, 5, 1), 1.5), o._near2(p3, Vector3(16, 0, 4), 0.5)]})
	var lanes: Array = []
	for t in 2:
		for lane in 2:
			for off in [-1.5, 0.0, 2.0]:
				lanes.append({"t": t, "lane": lane, "off": off, "pts": _jv(o._lane_pts(t, lane, off))})
	var misc := {"wall_layout": _jv(o._wall_layout()), "chest_out": [], "locker": []}
	for t in 2:
		for lane in 2:
			misc.chest_out.append(_jv(o._chest_out(t, lane)))
		for i in 8:
			misc.locker.append(_jv(o._locker_pos(t, i)))
	o.teams = {1: 0, 2: 1, -1: 1}
	var spawns: Array = []
	for pid in [1, 2, -1, 7, 8]:
		for idx in [0, 1, 2, 4, 5, 8, 9, 11]:
			spawns.append([pid, idx, _jv(o.spawn_point(pid, idx))])
	misc["spawn_point"] = spawns
	misc["settings"] = _jv(o.settings())
	var mm: Array = []
	for s in [0, 5, 59, 60, 61, 600, 1199, 3599, 3600, 7322]:
		mm.append([s, o._mmss(s)])
	misc["mmss"] = mm
	items.append({"id": "geometry", "in": {}, "out": {"points": geo, "lanes": lanes, "misc": misc}})
	_free(o)
	return items


func _free(o) -> void:
	if o.heroes != null:
		o.heroes.k.clear()
		o.heroes.m = null
	o.heroes = null
	o.buttons.g = null
	o.game.net = null


# ------------------------------------------------------------------ sessions

func _snap(o) -> Dictionary:
	var sl: Array = []
	for t in 2:
		var row: Array = []
		for s in o.slots[t]:
			row.append(_jv(s))
		sl.append(row)
	var tm := {}
	for pid in o.teams:
		tm[str(pid)] = o.teams[pid]
	var hp := {}
	for pid in o.kid_hp:
		hp[str(pid)] = o.kid_hp[pid]
	var ks := {}
	if o.heroes != null:
		for pid in o.heroes.k:
			var d: Dictionary = o.heroes.k[pid]
			ks[str(pid)] = {"hero": d.hero, "lv": d.lv, "ranks": d.ranks.duplicate(), "en": d.en}
	var bodies := {}
	for pid in o.game.players_by_peer:
		var b = o.game.players_by_peer[pid]
		bodies[str(pid)] = {"eid": b.eid, "team": b.team, "pname": b.pname}
	var s := {"slots": sl, "teams": tm, "kid_hp": hp, "kids": ks, "bodies": bodies, "gates": o.gates.duplicate(), "gates_open": o._gates_open,
		"team_size": o.team_size, "bot_seq": o._bot_seq, "bots_on": o._bots_on, "log": o.game.log.duplicate(true), "inputs": o.game.inputs.keys(),
		"chest_q": _jv(o.chest_q), "boss_at": _jv(o.boss_at), "boss_n": _jv(o.boss_n), "spent": _jv(o.spent), "sent_n": _jv(o.sent_n)}
	o.game.log.clear()
	return s


## One op. Returns the op's own result (or null).
func _op(o, op: Array):
	match str(op[0]):
		"net":   # pid, name: a person connects
			o.Net.players[int(op[1])] = {"name": str(op[2])}
		"leave":   # a person goes: off Net, their body despawned
			o.Net.players.erase(int(op[1]))
			var b = o.game.players_by_peer.get(int(op[1]))
			if b != null:
				o.game.despawn(b.eid)
		"bot_client":
			o.Net.bots[int(op[1])] = true
		"bots":
			o.game.bots = bool(op[1])
		"lab":
			o.Net.lab = str(op[1])
			o.Net.lw_full = bool(op[2])
		"auto":
			o._autopilot = bool(op[1])
		"size":
			o.team_size = int(op[1])
		"start":
			o.server_start()
		"spawn_data":
			return o.spawn_data(int(op[1]))
		"body":   # the game spawns a person's body (spawn_data's team), then tells the mode
			var b := FakeBody.new()
			b.peer_id = int(op[1])
			o.game.next_eid += 1
			b.eid = o.game.next_eid
			b.team = int(o.teams.get(b.peer_id, -1))
			b.pname = str(o.Net.players[b.peer_id].name) if o.Net.players.has(b.peer_id) else ""
			o.game.players_by_peer[b.peer_id] = b
			o.game.inputs[b.peer_id] = {"b": 0}
			o.on_player_spawned(b)
		"input":
			o.game.inputs[int(op[1])] = {"b": 0}
		"slots_tick":
			o._slots_tick()
		"clock":
			o._clock = float(op[1])
		"pick_tick":
			o._pick_tick()
		"pick":
			o._pick_hero(int(op[1]), int(op[2]), int(op[3]), float(op[4]))
		"can_pick":
			return [o._can_pick(0, int(op[1])), o._can_pick(1, int(op[1]))]
		"random":
			return o._random_hero(int(op[1]))
		"bot_hero":
			return o._bot_hero(int(op[1]))
		"team_heroes":
			return [o._team_heroes(0), o._team_heroes(1)]
		"pname":
			return o.pname_of(int(op[1]))
		"slot_of":
			var s = o._slot_of(int(op[1]))
			return [_jv(s), o._slot_team(s) if s != null else -1]
		"hero_of":
			return o.hero_of_pid(int(op[1]))
		"open_gates":
			o._open_gates()
		"xp":
			o.heroes.give_xp(int(op[1]), float(op[2]))
		"wallet":   # pid, wallet
			o._slot_of(int(op[1])).wallet = float(op[2])
		"press":   # pid, bid: the button pressed (refused when not enabled, like buttons.gd)
			var en: bool = o.button_enabled(int(op[1]), str(op[2]))
			if en:
				o.on_button(int(op[1]), str(op[2]))
			else:
				o.button_refused(int(op[1]), str(op[2]), "disabled")
			return en
		"enabled":
			return o.button_enabled(int(op[1]), str(op[2]))
		"refused":
			o.button_refused(int(op[1]), str(op[2]), str(op[3]))
		"send_why":
			return o._send_why(int(op[1]), int(op[2]), int(op[3]), int(op[4]))
		"me":
			o.Net.me = int(op[1])
		"cs":   # the client state (only the keys button_lit / led_text read)
			o._cs = _cs_of(op[1])
		"lit":
			return o.button_lit(str(op[1]))
		"led":
			return _jv(o.led_text(str(op[1])))
		"team_body":   # a body's team as the client sees it
			var b = o.game.players_by_peer.get(int(op[1]))
			if b != null:
				b.team = int(op[2])
	return null


## A client state from its JSON form (kids' keys back to ints).
static func _cs_of(j):
	if j == null:
		return {}
	var o: Dictionary = (j as Dictionary).duplicate(true)
	if o.has("kids"):
		var k := {}
		for pid in o.kids:
			k[int(pid)] = o.kids[pid]
		o.kids = k
	return o


func _session(name: String, seed_v: int, ops: Array) -> Dictionary:
	var o = _world(seed_v)
	var steps: Array = []
	for op in ops:
		var res = _op(o, op)
		var s := _snap(o)
		s["res"] = _jv(res)
		steps.append(s)
	_free(o)
	return {"id": name, "in": {"seed": seed_v, "ops": ops}, "out": steps}


func _picks() -> Array:
	var out: Array = []
	# 1. a host alone (3v3 of bots), a second person, both pick by button, bots pick on their timers, the bell
	out.append(_session("host and bots", 31, [["net", 1, "Host"], ["start"], ["spawn_data", 1], ["body", 1], ["slots_tick"], ["net", 2, "Ana"],
		["spawn_data", 2], ["body", 2], ["slot_of", 2], ["pname", -1], ["pname", 2], ["pname", 9], ["team_heroes"], ["clock", 0.5], ["pick_tick"],
		["clock", 6.0], ["pick_tick"], ["can_pick", 0], ["random", 0], ["bot_hero", 1], ["clock", 15.0], ["pick_tick"], ["team_heroes"],
		["clock", 45.0], ["pick_tick"], ["team_heroes"], ["hero_of", 1], ["open_gates"]]))
	# 2. a lab (picks at 0.3 s), LW_FULL random picks, autopilot host, a --bot client
	out.append(_session("lab full", 32, [["lab", "lunch_bots", true], ["auto", true], ["net", 1, "Host"], ["net", 3, "BotClient"], ["bot_client", 3],
		["size", 2], ["start"], ["spawn_data", 1], ["body", 1], ["spawn_data", 3], ["body", 3], ["slots_tick"], ["clock", 0.4], ["pick_tick"],
		["team_heroes"], ["random", 0], ["random", 1], ["bot_hero", 0], ["xp", 3, 500.0]]))
	# 3. bots off: only people get slots; a full house of 12; a 13th becomes a helper; people leave and bots take over
	var ops3: Array = [["bots", false]]
	for i in 3:
		ops3.append(["net", 10 + i, "P%d" % i])
	ops3 += [["start"]]
	for i in 3:
		ops3 += [["spawn_data", 10 + i], ["body", 10 + i]]
	ops3 += [["slots_tick"], ["bots", true]]
	for i in 3:
		ops3 += [["net", 20 + i, "Q%d" % i], ["spawn_data", 20 + i], ["body", 20 + i]]
	for i in 7:
		ops3 += [["net", 30 + i, "R%d" % i], ["spawn_data", 30 + i]]
	ops3 += [["clock", 10.0], ["pick", 0, 10, 2, 0.0], ["pick", 0, 10, 3, 0.0], ["leave", 10], ["slots_tick"], ["slot_of", 10], ["leave", 21],
		["slots_tick"], ["pname", -1], ["pname", -2], ["slots_tick"], ["pick_tick"], ["team_heroes"]]
	out.append(_session("bots off, full house, leavers", 33, ops3))
	# 4. a person joins mid-pick and takes over a bot that already picked (hero, wallet, kid state kept)
	out.append(_session("take over a picked bot", 34, [["net", 1, "Host"], ["size", 4], ["start"], ["spawn_data", 1], ["body", 1], ["slots_tick"],
		["clock", 20.0], ["pick_tick"], ["wallet", -3, 333.0], ["xp", -3, 300.0], ["net", 5, "Late"], ["spawn_data", 5], ["body", 5], ["slot_of", 5],
		["hero_of", 5], ["pname", 5], ["team_heroes"]]))
	return out


func _buttons() -> Array:
	var out: Array = []
	var ops: Array = [["net", 1, "Host"], ["net", 2, "Ana"], ["start"], ["spawn_data", 1], ["body", 1], ["spawn_data", 2], ["body", 2], ["slots_tick"],
		["clock", 1.0], ["enabled", 1, "pick.0.0"], ["enabled", 1, "random.0"], ["enabled", 2, "send.1.0.0"], ["send_why", 1, 0, 0, 1],
		["press", 1, "send.0.0.0"], ["press", 1, "pick.0.2"], ["press", 1, "pick.0.3"], ["press", 2, "random.1"], ["slot_of", 2], ["press", 2, "pick.1.2"], ["press", 1, "random.0"],
		["press", 2, "shop.1"], ["press", 1, "shop.0"], ["me", 2], ["press", 2, "shop.1"], ["me", 1]]
	for i in 7:
		ops += [["send_why", 0, 0, i, 1], ["send_why", 0, 1, i, 1], ["send_why", 1, 0, i, 2], ["send_why", 0, 0, i, 2]]
	ops += [["clock", 50.0], ["send_why", 0, 0, 0, 1], ["press", 1, "send.0.0.0"], ["press", 1, "send.0.0.0"], ["clock", 53.5], ["press", 1, "send.0.1.1"],
		["wallet", 1, 1000.0], ["clock", 730.0], ["press", 1, "send.0.0.6"], ["clock", 740.0], ["press", 1, "send.0.0.6"], ["clock", 830.0],
		["press", 1, "send.0.0.6"], ["press", 1, "send.0.1.4"], ["press", 1, "send.0.0.5"], ["press", 1, "send.0.0.3"], ["wallet", 1, 10.0],
		["clock", 900.0], ["press", 1, "send.0.0.2"], ["press", 1, "pick.0.4"], ["press", 1, "random.0"], ["press", 2, "send.0.0.0"],
		["refused", 1, "send.0.0.0", "far"], ["clock", 2.0], ["press", 1, "pick.0.5"]]
	# the client: lit and LED texts over client states
	var cs1 := {"pick": true, "clk": 10.0, "kids": {"1": {"h": -1}, "2": {"h": 2}}, "me": {"w": 120}, "boss": [[700.0, 0.0], [0.0, 900.0]],
		"broken": [[false, true], [false, false]], "q": [[0, 3], [2, 0]], "wave": 30.0}
	var cs2 := {"pick": false, "clk": 750.0, "kids": {"1": {"h": 0}, "2": {"h": 2}}, "me": {"w": 450}, "boss": [[800.0, 0.0], [0.0, 900.0]],
		"broken": [[true, false], [false, true]], "q": [[1, 0], [0, 5]], "wave": 761.5}
	var bids := ["pick.0.0", "pick.0.2", "pick.1.2", "random.0", "send.0.0.0", "send.0.0.3", "send.0.0.6", "send.0.1.6", "send.1.1.6", "shop.0"]
	var lids := ["send.0.0.0", "send.0.0.2", "send.0.0.6", "send.0.1.6", "chest.0.0", "chest.0.1", "chest.1.0", "chest.1.1", "pick.0.0", "pick.0.2",
		"pick.1.2", "pick.1.7", "shop.0"]
	ops += [["lit", "pick.0.0"], ["led", "pick.0.0"], ["cs", null], ["lit", "pick.0.0"], ["led", "pick.0.0"]]
	for cs in [cs1, cs2]:
		ops.append(["cs", cs])
		for b in bids:
			ops.append(["lit", b])
		for l in lids:
			ops.append(["led", l])
		ops += [["team_body", 2, 0]]
		for l in ["pick.0.2", "pick.1.2"]:
			ops.append(["led", l])
		ops += [["lit", "pick.0.2"], ["team_body", 2, 1]]
	out.append(_session("buttons", 41, ops))
	return out
