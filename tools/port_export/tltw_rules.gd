extends RefCounted
## Golden cases: Team Line Tower Wars server rules (P4-TW-04, 15-18). C#: port/core/TowerWars/TltwTables.cs (data),
## TltwTypes.cs, TltwRules.*.cs; tests: port/tests/TowerWars/Tltw*Tests.cs.
##   rows:     every TOWERS[k] / BRANCH[k] row, RESEARCH_COST[k] and every CREEPS row (checks the C# data tables).
##   tables:   _ts(k, lvl), _spent_at, kind_for, race_of_kind, slot_of, race_slots, role_kind, vis_of, _lv.
##   Sessions on seeded matches (the full state is _dump: slots, grids, towers, pests, queues, team counters,
##   the logs): work (_build_problem / _start_work / _work_tick), build (_build / _upgrade / _work_tick),
##   research (_research / _research_tick / _sell + build / upgrade), pests (_spawn_creep / _queue / _hurt /
##   _on_hit / _remove_creep), walk (_creeps_tick / _leak), bounce (_auras / _bounce), towers (_towers_tick),
##   send (_send / _stock_tick / _hp_mul_at / clock steps), hoa (_income_tick / _waves_tick / _hoa / hoa_price).
## team_line_tower_wars.gd extends mode.gd, so the real functions are cut out with _cut.gd. Shims: the tower
## props (_spawn_tower_prop logs and returns a counter; game.despawn logs), _tell, game.announce (logged),
## game.fx / sfx (nothing), pname_of's player half (a name table).

const Cut = preload("res://tools/port_export/_cut.gd")
const TLTW := "res://scripts/modes/team_line_tower_wars.gd"
const SRC := "scripts/modes/team_line_tower_wars.gd"

const SHIMS := """
const Races = preload("res://scripts/modes/ltw_races.gd")
const TEAM_NAMES := ["RED", "BLUE"]
class FakeNet:
	var lab := ""
	var me_id := 1
	func my_id() -> int:
		return me_id
	var players := {}
	var bots := {}
	func is_bot(pid: int) -> bool:
		return bots.has(pid)
class FakeGame:
	var said: Array = []
	var props: Array = []
	func fx(_a, _b, _c := 0.0) -> void:
		pass
	func sfx(_a, _b, _c := 1.0, _d := 1.0, _e := 0) -> void:
		pass
	func announce(t: String, _big := false) -> void:
		said.append(t)
	func despawn(eid) -> void:
		props.append(["despawn", eid])
	var players_by_peer := {}
	var inputs := {}
class FakeCam:
	var sc := 10.0
	var off := Vector2(640, 360)
	var behind_z := 99.0
	func is_position_behind(p: Vector3) -> bool:
		return p.z > behind_z
	func unproject_position(p: Vector3) -> Vector2:
		return Vector2(p.x * sc, p.z * sc) + off
var fake_cam: FakeCam = FakeCam.new()
var Net: FakeNet = FakeNet.new()
var game: FakeGame = FakeGame.new()
var team_size := 3
var slots: Array = []
var grid: Array = []
var dist: Array = []
var towers := {}
var creeps := {}
var lane_q: Array = []
var lane_qt: Array = []
var lane_n: Array = []
var lane_log: Array = []
var tlives := [0, 0]
var stolen := [0, 0]
var max_lives := [0, 0]
var pressure := [0, 0]
var flamingos_bought := [0, 0]
var hoa_fund: Array = [[0, 0, 0], [0, 0, 0]]
var feed: Array = []
var _next_id := 1
var _clock := 0.0
var _inc_t := 12.0
var _wave_t := 60.0
var _wave_n := 0
var _party := false
var _shots := PackedInt32Array()
var _dead := PackedInt32Array()
var _leak_note := [0.0, 0.0]
var _leak_acc := [0, 0]
var _pace := 1.0
var _quiet := false
var _build_now := false
var _picking := false
var race_kills := {}
var _cv := {}
var kills := {}
var built := {}
var sent_gold := {}
var chipped := {}
var leaks_in := {}
var team_kills := [0, 0]
var team_leaks := [0, 0]
var _aura := {}
var _aura_dirty := true
var _lab_x := {}
var names := {}
var tells: Array = []
var next_eid := 1
var teams := {}
var _bot_seq := 0
var _bots_on := true
var _autopilot := false
var _winner := -1
var time_left := -1.0
var _banner := ""
var _banner_t := 0.0
var peak_creeps := 0
var closed_props: Array = []
var _pick_t := 0.0
var title := "TEAM LINE TOWER WARS"
var gold_x := 1.0
var bodies: Array = []
const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
class FakeMe:
	var team := 0
	var peer_id := 0
	var global_position := Vector3.ZERO
var _page := 0
var _tpage := 0
var me_body = null
func _me():
	return me_body
var _cs := {}
var _occ := {}
var _sel := -1
var _many: Array = []
var _tier := 0
var _tier_seen := {0: true}
var _cur_view := -1
var pad_on := false
class FakeUi:
	var placing := -1
var _ui = FakeUi.new()
var work_lefts := {}
func work_left(key: int) -> float:
	return float(work_lefts.get(key, 0.0))
class LtwHud:
	const CREAM := Color("fff6e0")
	const GOLD := Color("ffd23f")
	const GREEN := Color("7ee081")
	const RED := Color("ff6b6b")
	const MUTED := Color("a99fc0")
	const A_BUILD := 16
	const A_UPGRADE := 32
	const A_SELL := 33
	const A_SEND := 48
	const A_HOA := 64
	const A_DESELECT := 34
	const A_ALL := 36
	const A_PAGE := 80
func start_gold_x() -> float:
	return gold_x
func _forced_race(_L: int, dflt: int) -> int:
	return dflt
func _bots_pick_races() -> bool:
	return false
func _tell(pid: int, text: String) -> void:
	tells.append([pid, text])
func _cell_pos(L: int, ci: int, y := 0.0) -> Vector3:
	var w := _cell_xz(L, ci)
	return Vector3(w.x, y, w.y)
func _spawn_tower_prop(L: int, ci: int, k: int, lvl: int, owner: int, busy := 0) -> int:
	var eid := next_eid
	next_eid += 1
	game.props.append(["spawn", eid, L, ci, k, lvl, owner, busy])
	return eid
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	var src := FileAccess.get_file_as_string(TLTW)
	var statics: Array = [c.need(Cut.decl(src, "static var", "TOWERS"), "static var TOWERS"),
		c.need(Cut.decl(src, "static var", "BRANCH"), "static var BRANCH"),
		c.need(Cut.decl(src, "static var", "RESEARCH_COST"), "static var RESEARCH_COST"),
		c.need(Cut.decl(src, "static var", "TOWER_COL"), "static var TOWER_COL")]
	S = c.build("tltw_rules", ["extends RefCounted", SHIMS, "\n".join(statics), c.cut(TLTW, {
		"consts": ["COLS", "ROWS", "N", "CELL", "STREET", "PITCH", "GRID_TOP", "GRID_BOT", "MAX_LANES", "TOWERS0", "BRANCH0",
			"RESEARCH0", "TOWER_COL0", "TOWER_ROLE0", "CREEPS", "TIER_N", "MULT", "RESEARCH_T", "BUILD_T", "UP_T", "SELL_BACK",
			"LANE_CAP", "SPAWN_GAP", "PARTY_AT", "OVERTIME_AT", "INCOME_T", "WAVE_T", "WAVE_T_PARTY", "PRESSURE_COST",
			"PRESSURE_BONUS", "FLAMINGO_COST", "FLAMINGO_ADD", "FLAMINGO_MAX", "PARTY_COST", "PARTY_AT_UNLOCK", "CHIP", "GIFT",
			"LATE_GOLD", "START_GOLD", "LIVES_PER_YARD", "PATIO_Z", "BOT_NAMES", "TIERS", "BASE_INCOME", "PAD_X", "STATE_MAX", "CREEP_COL", "HOA_COL", "TIER_NAMES", "A_RESEARCH",
			"A_BRANCH_B", "MANY_MAX", "WALK_Z"],
		"funcs": ["vis_of", "_ts", "_race_table", "kind_for", "race_of_kind", "slot_of", "race_slots", "role_kind", "_spent_at", "_lv",
			"_f", "_lane_x", "_cell_xz", "_ci_at", "_flow", "_entry_open", "_build_problem", "_start_work", "_finish_work",
			"_work_tick", "is_busy", "_build", "_upgrade", "_res_init", "_research", "_research_tick", "_sell", "_queue",
			"_spawn_creep", "_next_wp", "_creeps_tick", "_leak", "_tw_pid", "_remove_creep", "_hurt", "_on_hit", "_auras",
			"_towers_tick", "_bounce", "_unlock_at", "_send", "_stock_init", "_stock_tick", "_hp_mul", "_hp_mul_at",
			"_income_tick", "_waves_tick", "_hoa", "hoa_price", "_chip", "_slot_of", "pname_of", "_lane_at", "_clock_left", "_send_from_client", "_view", "_owner_name", "_bot_race",
			"_srv_pick", "_pick_tick", "_end_pick", "_race_shown", "_new_bot_slot", "_open_lane", "spawn_data", "_take_bot_slot",
			"_slots_tick", "_pad_pos", "_plan", "towers_in", "_defence_vs", "_walk_next", "_bot_plan", "_tiebreak", "_final_winner", "_humans", "_client_state", "_peer_state", "tower_tip", "pest_tip", "_owner_l", "_tower_tip",
			"_armor_line", "_dmg_line", "_mmss", "_my_race", "_card_kind", "_my_res", "_card_build", "_card_research", "_card_tower",
			"_card_group", "_tier_tabs", "_card_sends", "_card_hoa", "_busy", "_cap1", "_mine", "_client_can_build", "_key_at", "ghost_problem", "_ui_pick_box", "_map_data", "_ui_map_hover"],
		"swaps": {"_ui_pick_box": [["var cam := get_viewport().get_camera_3d()", "var cam = fake_cam"]],
			"_mine": [["if _cs.is_empty() or not multiplayer.has_multiplayer_peer():", "if _cs.is_empty():"]],
			"pname_of": [["return super.pname_of(pid)", "return str(names.get(pid, \"someone\"))"]],
			"_end_pick": [["\tprint(", "\tpass  # print("]],
			"_card_sends": [["LtwHud.Controls.using_pad", "pad_on"]],
			"_take_bot_slot": [["(Net.lab != \"\" or OS.get_cmdline_user_args().has(\"--tltw-demo\"))", "Net.lab != \"\""],
				["\t\t\tif _clock <= 0.0:\n\t\t\t\tfor a in OS.get_cmdline_user_args():\n\t\t\t\t\tif a.begins_with(\"--tltw-race=\"):   # (screenshots: the host's race)\n\t\t\t\t\t\ts.race = clampi(int(a.substr(12)), 0, Races.N - 1)\n", ""]],
			"_slots_tick": [["\t\t\tvar t: int = s.L / MAX_LANES\n\t\t\tvar pos := Vector3(_lane_x(s.L) + randf_range(-3, 3), 1.2, PATIO_Z + 1.4)\n\t\t\tgame.spawn(\"player\", pos, {\"peer\": s.pid, \"name\": \"Bot \" + str(s.name), \"color\": Color.from_hsv(randf(), 0.5, 0.9),\n\t\t\t\t\"look\": \"\", \"outfit\": {}, \"team\": t, \"hat\": TEAM_COLORS[t]})\n", "\t\t\tbodies.append(s.pid)\n"]]}}), _variants(c, src)])
	return S != null


## Variants of _bot_plan for the split cards (P4-TW-21b / c): the head + team buys + send part (returns true where the
## real one returns, false where it would go on to build), and the build / upgrade / research part alone. And the server
## step: _server_tick without the labs, screenshots, network and sound parts, with the bots' bodies left out.
func _variants(c, src: String) -> String:
	var f: String = c.need(Cut.func_src(src, "_bot_plan"), "_bot_plan")
	var cut_at := "\t# Build the next maze piece (or upgrade)."
	var buys_at := "\t# Team buys when rich."
	var head_end := f.find(buys_at)
	var tail_at := f.find(cut_at)
	if head_end < 0 or tail_at < 0:
		c.err += "_bot_plan changed shape; "
		return ""
	var send := f.substr(0, tail_at).replace("func _bot_plan(s: Dictionary, br: Dictionary) -> void:", "func _bot_plan_send(s: Dictionary, br: Dictionary) -> bool:")
	send = send.replace("\t\treturn\n", "\t\treturn true\n").replace("\t\t\treturn\n", "\t\t\treturn true\n")
	send = send.replace("return true true", "return true")
	send = send.rstrip("\n") + "\n\treturn false\n"
	var build := f.substr(0, head_end) + f.substr(tail_at)
	build = build.replace("func _bot_plan(s: Dictionary, br: Dictionary) -> void:", "func _bot_plan_build(s: Dictionary, br: Dictionary) -> void:")
	build = build.replace("\tif not br.act.is_empty():\n\t\treturn\n", "")
	var st: String = c.need(Cut.func_src(src, "_server_tick"), "_server_tick")
	for pair in [["\tif Net.lab.begins_with(\"tltw\"):\n\t\t_lab_tick(dt)\n", ""],
			["\tif _shot_at.size() == 2 and _clock > 2.0:   # --tltw-at=dx,z (screenshots): put the host there once\n\t\tvar hp = game.players_by_peer.get(1)\n\t\tvar hs = _slot_of(1)\n\t\tif hp != null and hs != null:\n\t\t\trespawn(hp, Vector3(_lane_x(hs.L) + _shot_at[0], 1.0, _shot_at[1]))\n\t\t_shot_at = []\n", ""],
			["\t\t_cs_t -= dt\n\t\tif _cs_t <= 0.0:\n\t\t\t_cs_t = 0.25\n\t\t\t_cs = _client_state()\n\t\t\tif not Net.dedicated:\n\t\t\t\t_state_sounds()\n\t\t\t_send_state()\n", ""],
			["\t\t_bots_tick(dt)\n", ""], ["\t_interact_tick(dt)\n", ""],
			["\t_snap_t -= dt\n\tif _snap_t <= 0.0:\n\t\t_snap_t = SNAP_T\n\t\t_send_creeps()\n\t_net_clk += dt\n\t_cs_t -= dt\n\tif _cs_t <= 0.0:\n\t\t_cs_t = 0.25\n\t\t_cs = _client_state()\n\t\tif not Net.dedicated:\n\t\t\t_state_sounds()\n\t\t_send_state()", ""]]:
		st = c.swap(st, pair[0], pair[1], "_server_tick")
	st = st.replace("func _server_tick(dt: float) -> void:", "func _step(dt: float) -> void:")
	var sc: String = c.need(Cut.func_src(src, "_send_creeps"), "_send_creeps")
	var cut2 := sc.find("\tvar peers := multiplayer.get_peers()")
	if cut2 < 0:
		c.err += "_send_creeps changed shape; "
		return ""
	sc = sc.substr(0, cut2).replace("func _send_creeps() -> void:", "func _creep_chunks() -> Array:") + "\treturn chunks\n"
	var cst: String = c.need(Cut.func_src(src, "_c_state"), "_c_state")
	cst = c.swap(cst, "func _c_state(d: Dictionary) -> void:", "func _unpack_state(d: Dictionary, text: Dictionary) -> Dictionary:", "_c_state")
	cst = c.swap(cst, "_text.get(", "text.get(", "_c_state")
	cst = c.swap(cst, "\t_cs = d\n\tif not Net.dedicated:\n\t\t_state_sounds()", "\treturn d", "_c_state")
	var ss: String = c.need(Cut.func_src(src, "_send_state"), "_send_state")
	var cut3 := ss.find("\tvar th := hash(text)")
	if cut3 < 0:
		c.err += "_send_state changed shape; "
		return ""
	ss = ss.substr(0, cut3).replace("func _send_state() -> void:", "func _text_part(cs: Dictionary) -> Dictionary:").replace("_cs.", "cs.") + "\treturn text\n"
	return send + "\n\n\n" + build + "\n\n\n" + st + "\n\n\n" + sc + "\n\n\n" + cst + "\n\n\n" + ss


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 8282
	_rows(w)
	_tables(w, g)
	_sessions(w, g, "work", 16, ["problem", "problem", "start", "work", "work"])
	_sessions(w, g, "build", 16, ["build", "build", "up", "up", "work"])
	_sessions(w, g, "research", 16, ["build", "up", "research", "research", "rtick", "sell", "sell", "work"])
	_sessions(w, g, "pests", 16, ["spawn", "spawn", "queue", "hurt", "hurt", "hit", "hit", "remove"])
	_sessions(w, g, "walk", 14, ["walk", "walk", "walk", "walk", "leak"])
	_sessions(w, g, "bounce", 16, ["auras", "bounce", "bounce", "bounce"])
	_sessions(w, g, "towers", 16, ["towers"])
	_sessions(w, g, "send", 16, ["send", "send", "send", "stock", "clock", "hp"])
	_sessions(w, g, "hoa", 16, ["income", "waves", "waves", "hoa", "hoa", "hoa", "price", "clock"])


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


static func _json(v):
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Array:
		return (v as Array).map(func(x): return _json(x))
	if v is Dictionary:
		var o := {}
		for k in v:
			o[k] = _json(v[k])
		return o
	return v


func _rows(w) -> void:
	var items: Array = []
	for k in S.TOWERS.size():
		items.append({"id": "tower %d" % k, "in": {"k": k}, "out": {"row": _json(S.TOWERS[k]), "branch": _json(S.BRANCH[k]),
			"research": S.RESEARCH_COST[k]}})
	for k in S.CREEPS.size():
		items.append({"id": "creep %d" % k, "in": {"creep": k}, "out": _json(S.CREEPS[k])})
	w.write_case("rows", SRC, items)


func _tables(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for k in S.TOWERS.size():
		var ts: Array = []
		var sp: Array = []
		for lvl in range(1, 6):
			ts.append(_json(o._ts(k, lvl)))
			sp.append(o._spent_at(k, lvl))
		items.append({"id": "ts %d" % k, "in": {"op": "ts", "k": k}, "out": {"ts": ts, "spent": sp, "race": S.race_of_kind(k),
			"slot": S.slot_of(k)}})
	for r in range(-1, 5):
		var kf: Array = []
		for s in 5:
			kf.append(S.kind_for(r, s))
		var rk: Array = []
		for role in 5:
			rk.append(S.role_kind(r, role))
		items.append({"id": "race %d" % r, "in": {"op": "race", "r": r}, "out": {"kind_for": kf, "role_kind": rk, "slots": S.race_slots(r)}})
	for k in S.CREEPS.size():
		items.append({"id": "vis %d" % k, "in": {"op": "vis", "k": k}, "out": S.vis_of(k)})
	for n in 40:
		var v = [g.randf_range(0.0, 9.0), [g.randf_range(0.0, 9.0), g.randf_range(0.0, 9.0), g.randf_range(0.0, 9.0)],
			g.randi_range(0, 9), [1, 2, 3]][n % 4]
		var lv: Array = []
		for lvl in range(1, 6):
			lv.append(o._lv(v, lvl))
		items.append({"id": "lv %d" % n, "in": {"op": "lv", "v": v}, "out": lv})
	w.write_case("tables", SRC, items)


# ------------------------------------------------------------------ the match state

const NAMES := ["Barb", "Doug", "Zoë", "", "Gary", "日本", "Hank", "Pam"]


func _fresh(o) -> void:
	o.slots = []
	o.grid = []
	o.dist = []
	o.lane_q = []
	o.lane_qt = []
	o.lane_n = []
	o.lane_log = []
	for L in 2 * S.MAX_LANES:
		o.slots.append(null)
		var gb := PackedByteArray()
		gb.resize(S.N)
		o.grid.append(gb)
		o.dist.append(o._flow(gb))
		o.lane_q.append([])
		o.lane_qt.append(0.0)
		o.lane_n.append(0)
		o.lane_log.append([])
	o.towers = {}
	o.creeps = {}
	o.tlives = [0, 0]
	o.stolen = [0, 0]
	o.max_lives = [0, 0]
	o.pressure = [0, 0]
	o.flamingos_bought = [0, 0]
	o.hoa_fund = [[0, 0, 0], [0, 0, 0]]
	o.feed = []
	o._next_id = 1
	o._shots = PackedInt32Array()
	o._dead = PackedInt32Array()
	o._leak_note = [0.0, 0.0]
	o._leak_acc = [0, 0]
	o.race_kills = {}
	o.kills = {}
	o.built = {}
	o.sent_gold = {}
	o.chipped = {}
	o.leaks_in = {}
	o.team_kills = [0, 0]
	o.team_leaks = [0, 0]
	o._aura = {}
	o._aura_dirty = true
	o.names = {}
	o.tells = []
	o.next_eid = 1
	o.game.said = []
	o.game.props = []


## A seeded match: team_size yards a side (some closed), towers, pests on the lawns, queues.
func _setup(g: RandomNumberGenerator, o, n: int) -> Array:
	_fresh(o)
	var ts := g.randi_range(1, 4)
	o.team_size = ts
	o._clock = [30.0, 200.0, 500.0, 900.0, 1300.0, 1700.0][n % 6] + g.randf_range(0.0, 60.0)
	o._pace = 1.0 if n % 5 != 3 else 2.0
	o._build_now = n % 7 == 4
	o._picking = n % 11 == 6
	o._party = n % 4 == 1
	o._inc_t = [12.0, 0.2, 5.0][g.randi_range(0, 2)]
	o._wave_t = [45.0, 0.3, 10.0][g.randi_range(0, 2)]
	o._wave_n = [0, 6, 14, 15, 20, 27][g.randi_range(0, 5)]
	var open: Array = []
	for t in 2:
		o.tlives[t] = g.randi_range(1, 60)
		o.max_lives[t] = o.tlives[t] + g.randi_range(0, 20)
		o.pressure[t] = g.randi_range(0, 3)
		o.flamingos_bought[t] = g.randi_range(0, 3)
		for k in 3:
			o.hoa_fund[t][k] = [0, g.randi_range(0, 300)][g.randi_range(0, 1)]
		o._leak_note[t] = o._clock - [10.0, 1.0][g.randi_range(0, 1)]
		for i in ts:
			var L: int = t * S.MAX_LANES + i
			if g.randf() < 0.15:
				continue
			var bot := g.randf() < 0.5
			var pid: int = -(L + 1) if bot else 10 + L
			var s := {"pid": pid, "bot": bot, "name": NAMES[(L + n) % NAMES.size()], "L": L,
				"gold": [0.0, 30.0, 120.0, 600.0, 5000.0][g.randi_range(0, 4)], "inc": g.randi_range(10, 60), "race": g.randi_range(0, 4),
				"rnd": false, "brain": {}}
			if g.randf() < 0.6:
				o._res_init(s)
				for k in S.TOWERS.size():
					if S.race_of_kind(k) == int(s.race):
						s.res[k] = [0, 1, 2, 2][g.randi_range(0, 3)]
						s.res_t[k] = g.randf_range(0.1, 20.0) if int(s.res[k]) == 1 else 0.0
			if g.randf() < 0.6:
				o._stock_init(s)
				for k in S.CREEPS.size():
					s.stock[k] = g.randi_range(0, int(S.CREEPS[k].stock))
					s.st_t[k] = [0.0, g.randf_range(0.0, 10.0)][g.randi_range(0, 1)]
			if not bot:
				o.names[pid] = "P" + str(L)
			o.slots[L] = s
			open.append(L)
	# towers: random cells that keep the path open
	for L in open:
		var s: Dictionary = o.slots[L]
		var cnt := g.randi_range(0, 22)
		for j in cnt:
			var ci := g.randi_range(0, S.N - 1)
			if o.grid[L][ci] != 0:
				continue
			var d2: PackedInt32Array = o._flow(o.grid[L], ci)
			if not o._entry_open(d2):
				continue
			var race: int = int(s.race) if g.randf() < 0.8 else g.randi_range(0, 4)
			var k: int = S.kind_for(race, g.randi_range(0, S.race_slots(race) - 1))
			var lvl := g.randi_range(1, 5)
			var os: int = L if g.randf() < 0.8 else open[g.randi_range(0, open.size() - 1)]
			o.grid[L][ci] = k + 1
			var tw := {"L": L, "ci": ci, "k": k, "lvl": lvl, "os": os, "cd": g.randf_range(-0.3, 1.2), "spent": S.TOWERS[k].cost[0] * mini(lvl, 3),
				"eid": 500 + L * S.N + ci, "pos": o._cell_xz(L, ci), "bt": 0.0, "busy": 0, "to": lvl, "pay": 0}
			if g.randf() < 0.15:
				tw.bt = g.randf_range(0.05, 3.0)
				tw.busy = 1 if lvl == 1 else 2
				tw.to = lvl if lvl == 1 else mini(lvl + 1, 5)
				tw.pay = g.randi_range(10, 200)
				if g.randf() < 0.5:
					tw.ps = open[g.randi_range(0, open.size() - 1)]
			o.towers[L * S.N + ci] = tw
		o.dist[L] = o._flow(o.grid[L])
	# pests: spawned for real, then a few walking steps (global random: seeded)
	seed(g.randi())
	for L in open:
		for j in g.randi_range(0, 7):
			o._spawn_creep(L, g.randi_range(0, S.CREEPS.size() - 1), g.randi_range(0, 2), [0, -3, 11][g.randi_range(0, 2)],
				g.randf_range(0.5, 2.0))
		for q in (g.randi_range(0, 5) if g.randf() < 0.5 else 0):
			o.lane_q[L].append([g.randi_range(0, 4), g.randi_range(0, 2), 0, 1.0])
		o.lane_qt[L] = [0.0, 0.3][g.randi_range(0, 1)]
	for step in g.randi_range(0, 12):
		o._creeps_tick(0.4)
	for id in o.creeps:
		var cr: Dictionary = o.creeps[id]
		if g.randf() < 0.3:
			cr.slow_t = g.randf_range(0.1, 1.5)
			cr.slow_f = g.randf_range(0.1, 0.6)
		if g.randf() < 0.2:
			cr.dot = g.randf_range(1.0, 30.0)
			cr.dot_t = g.randf_range(0.1, 3.0)
			cr.dot_by = [0, -3, 11][g.randi_range(0, 2)]
		if g.randf() < 0.2:
			cr.amp = g.randf_range(0.05, 0.5)
			cr.amp_t = g.randf_range(-0.5, 3.0)
		if g.randf() < 0.1:
			cr.stun_t = 0.7
		if g.randf() < 0.1 and not cr.air:
			cr.b = {"t": g.randf_range(0.0, 0.5), "fx": cr.x - 1.0, "fz": cr.z - 1.0}
	o.game.said = []
	o.game.props = []
	o.tells = []
	o._shots = PackedInt32Array()
	o._dead = PackedInt32Array()
	return open


static func _slot_out(s) -> Array:
	if s == null:
		return []
	return [s.pid, s.bot, s.name, s.L, float(s.gold), s.inc, int(s.get("race", 0)), s.rnd, s.res.duplicate() if s.has("res") else null,
		s.res_t.duplicate() if s.has("res") else null, s.stock.duplicate() if s.has("stock") else null,
		s.st_t.duplicate() if s.has("stock") else null, float(s.brain.get("leak_t", -1.0))]


static func _tower_out(key: int, tw: Dictionary) -> Array:
	return [key, tw.L, tw.ci, tw.k, tw.lvl, tw.os, float(tw.cd), tw.spent, tw.eid, float(tw.bt), tw.busy, tw.to, tw.pay, int(tw.get("ps", -1))]


static func _creep_out(cr: Dictionary) -> Array:
	var b = cr.b
	return [cr.id, cr.k, cr.st, cr.L, cr.x, cr.z, cr.y, cr.hp, cr.mx, cr.spd, cr.air, cr.boss, cr.armor, cr.wc, cr.exit, [cr.dir.x, cr.dir.y],
		cr.slow_t, cr.slow_f, [] if b == null else [b.t, b.fx, b.fz], cr.from, cr.prog, cr.wx, cr.wz, cr.dot, cr.dot_t, cr.dot_by, cr.amp,
		cr.amp_t, cr.stun_t, cr.stun_imm]


## The whole state (also the input form).
func _dump(o, open: Array) -> Dictionary:
	var slots: Array = []
	for s in o.slots:
		slots.append(_slot_out(s))
	var lanes: Array = []
	for L in open:
		var cells: Array = []
		for ci in S.N:
			if o.grid[L][ci] != 0:
				cells.append([ci, o.grid[L][ci]])
		var q: Array = []
		for e in o.lane_q[L]:
			q.append([e[0], e[1], e[2], float(e[3])])
		lanes.append({"L": L, "cells": cells, "dist": _dsum(o.dist[L]), "q": q, "qt": o.lane_qt[L], "n": o.lane_n[L],
			"log": o.lane_log[L].duplicate()})
	var tws: Array = []
	for key in o.towers:
		tws.append(_tower_out(key, o.towers[key]))
	var crs: Array = []
	for id in o.creeps:
		crs.append(_creep_out(o.creeps[id]))
	var aura: Array = []
	for key in o._aura:
		aura.append([key, o._aura[key].x, o._aura[key].y])
	var rk: Array = _pairs(o.race_kills)
	var feed: Array = []
	for f in o.feed:
		feed.append([f[0], f[1]])
	return {"team_size": o.team_size, "clock": o._clock, "pace": o._pace, "build_now": o._build_now, "picking": o._picking, "party": o._party,
		"inc_t": o._inc_t, "wave_t": o._wave_t, "wave_n": o._wave_n, "next_id": o._next_id, "slots": slots, "lanes": lanes,
		"towers": tws, "creeps": crs, "team": [o.tlives.duplicate(), o.stolen.duplicate(), o.max_lives.duplicate(), o.pressure.duplicate(),
		o.flamingos_bought.duplicate(), o.hoa_fund.duplicate(true), o.team_kills.duplicate(), o.team_leaks.duplicate(),
		o._leak_note.duplicate(), o._leak_acc.duplicate()], "feed": feed, "kills": _pairs(o.kills), "built": _pairs(o.built),
		"sent_gold": _pairs(o.sent_gold), "chipped": _pairs(o.chipped), "leaks_in": _pairs(o.leaks_in), "race_kills": rk,
		"aura": aura, "aura_dirty": o._aura_dirty, "names": _pairs(o.names), "next_eid": o.next_eid,
		"shots": Array(o._shots), "dead": Array(o._dead), "said": o.game.said.duplicate(), "props": o.game.props.duplicate(true),
		"tells": o.tells.duplicate(true)}


## A grid's flow field, short: [sum of the steps, cells with no way (-1)].
static func _dsum(d: PackedInt32Array) -> Array:
	var sm := 0
	var neg := 0
	for v in d:
		if v < 0:
			neg += 1
		else:
			sm += v
	return [sm, neg]


## Clear the logs after a step.
static func _clear(o) -> void:
	o.game.said = []
	o.game.props = []
	o.tells = []
	o._shots = PackedInt32Array()
	o._dead = PackedInt32Array()


func _sessions(w, g: RandomNumberGenerator, case: String, count: int, menu: Array) -> void:
	var o = S.new()
	var items: Array = []
	for n in count:
		var open: Array = _setup(g, o, n)
		if open.is_empty():
			continue
		var seed_v := g.randi()
		seed(seed_v)
		var inp := _dump(o, open)
		inp["seed"] = seed_v
		var ops: Array = []
		var steps: Array = []
		for step in 16:
			var what: String = menu[g.randi_range(0, menu.size() - 1)]
			var L: int = open[g.randi_range(0, open.size() - 1)]
			var si: int = open[g.randi_range(0, open.size() - 1)]
			var s: Dictionary = o.slots[si]
			var keys: Array = o.towers.keys()
			var key: int = keys[g.randi_range(0, keys.size() - 1)] if not keys.is_empty() and g.randf() < 0.85 else L * S.N + g.randi_range(0, S.N - 1)
			var ids: Array = o.creeps.keys()
			var id: int = ids[g.randi_range(0, ids.size() - 1)] if not ids.is_empty() else -1
			var op: Array
			var res = null
			match what:
				"problem":
					var ci := g.randi_range(0, S.N - 1)
					var PL: int = L if g.randf() < 0.9 else (L + 3) % 16
					op = ["problem", PL, ci]
					res = o._build_problem(PL, ci)
				"start":
					if not o.towers.has(key):
						op = ["work", 0.1]
						o._work_tick(0.1)
					else:
						var tw: Dictionary = o.towers[key]
						var to: int = mini(int(tw.lvl) + 1, 5)
						var t: float = [0.0, 1.5, 3.0][g.randi_range(0, 2)]
						var pay := g.randi_range(0, 150)
						op = ["start", key, t, to, pay, si]
						o._start_work(tw, t, to, pay, si)
				"work":
					var dt: float = [0.05, 0.5, 1.0, 2.5][g.randi_range(0, 3)]
					op = ["work", dt]
					o._work_tick(dt)
				"build":
					var ci := g.randi_range(0, S.N - 1)
					var k: int = S.kind_for(int(s.race), g.randi_range(0, S.race_slots(int(s.race)) - 1)) if g.randf() < 0.85 else g.randi_range(-1, S.TOWERS.size())
					var BL: int = L if g.randf() < 0.9 else (L + 8) % 16
					op = ["build", si, BL, ci, k]
					res = o._build(s, BL, ci, k)
				"up":
					var b := g.randi_range(-1, 2)
					op = ["upgrade", si, key, b]
					res = o._upgrade(s, key, b)
				"research":
					var k: int = S.kind_for(int(s.race), g.randi_range(0, S.race_slots(int(s.race)) - 1)) if g.randf() < 0.85 else g.randi_range(-1, S.TOWERS.size())
					op = ["research", si, k]
					res = o._research(s, k)
				"rtick":
					var dt: float = [0.5, 5.0, 12.0][g.randi_range(0, 2)]
					op = ["research_tick", dt]
					o._research_tick(dt)
				"sell":
					op = ["sell", si, key]
					o._sell(s, key)
				"spawn":
					var k := g.randi_range(0, S.CREEPS.size() - 1)
					var st := g.randi_range(0, 2)
					var from: int = [0, -3, 11][g.randi_range(0, 2)]
					var hpm := g.randf_range(0.5, 2.0)
					op = ["spawn", L, k, st, from, hpm]
					o._spawn_creep(L, k, st, from, hpm)
				"queue":
					var k := g.randi_range(0, S.CREEPS.size() - 1)
					op = ["queue", L, k, 1, 11, 1.5]
					o._queue(L, k, 1, 11, 1.5)
				"hurt":
					if id < 0:
						op = ["clock", 0.0]
					else:
						var dmg: float = [g.randf_range(0.0, 60.0), g.randf_range(60.0, 3000.0)][g.randi_range(0, 1)]
						var by: int = [0, -3, 11, int(s.pid)][g.randi_range(0, 3)]
						var dt: String = ["", "water", "fire", "impact", "zap", "toxic"][g.randi_range(0, 5)]
						op = ["hurt", id, dmg, by, dt]
						o._hurt(o.creeps[id], dmg, by, dt)
				"hit":
					if id < 0:
						op = ["clock", 0.0]
					else:
						var k: int = g.randi_range(0, S.TOWERS.size() - 1)
						var u: Dictionary = o._ts(k, g.randi_range(1, 5))
						for kk in ["chill", "dot", "amp", "stun"]:
							if g.randf() < 0.35:
								u[kk] = [0.0, g.randf_range(0.1, 5.0)][g.randi_range(0, 1)]
						var mul: float = [1.0, g.randf_range(1.0, 2.0)][g.randi_range(0, 1)]
						var who: int = [0, -3, 11][g.randi_range(0, 2)]
						op = ["hit", id, k, _json(u), mul, who]
						o._on_hit(o.creeps[id], u, mul, who)
				"remove":
					if id < 0:
						op = ["clock", 0.0]
					else:
						var leak := g.randf() < 0.5
						op = ["remove", id, leak]
						o._remove_creep(o.creeps[id], leak)
				"walk":
					var dt: float = [0.1, 0.25, 0.5, 1.0][g.randi_range(0, 3)]
					op = ["walk", dt]
					o._creeps_tick(dt)
				"leak":
					if id < 0:
						op = ["clock", 0.0]
					else:
						op = ["leak", id]
						o._leak(o.creeps[id])
				"auras":
					op = ["auras"]
					o._auras()
				"bounce":
					if id < 0:
						op = ["clock", 0.0]
					else:
						var back := g.randi_range(1, 7)
						op = ["bounce", id, back]
						o._bounce(o.creeps[id], back)
				"towers":
					var dt: float = [0.05, 0.1, 0.25, 0.5][g.randi_range(0, 3)]
					op = ["towers", dt]
					o._towers_tick(dt)
				"send":
					var k: int = g.randi_range(0, S.CREEPS.size() - 1)
					var SL: int = si if g.randf() < 0.9 else L
					op = ["send", si, SL, k]
					res = o._send(s, SL, k)
				"stock":
					var dt: float = [0.5, 1.0, 4.0, 30.0][g.randi_range(0, 3)]
					op = ["stock", dt]
					o._stock_tick(dt)
				"hp":
					var t := g.randf_range(0.0, 3000.0)
					op = ["hp", t]
					res = [o._hp_mul_at(t), o._hp_mul()]
				"income":
					var dt: float = [0.5, 3.0, 13.0][g.randi_range(0, 2)]
					op = ["income", dt]
					o._income_tick(dt)
				"waves":
					var dt: float = [0.5, 11.0, 50.0][g.randi_range(0, 2)]
					op = ["waves", dt]
					o._waves_tick(dt)
				"hoa":
					var t: int = int(s.L) / S.MAX_LANES if g.randf() < 0.85 else 1 - int(s.L) / S.MAX_LANES
					var k := g.randi_range(0, 3)
					op = ["hoa", si, t, k]
					res = o._hoa(s, t, k)
				"price":
					var base: int = [120, 140, 180, 220, 360, 7][g.randi_range(0, 5)]
					var tsz := g.randi_range(0, 8)
					op = ["price", base, tsz]
					res = S.hoa_price(base, tsz)
				_:
					var dt := g.randf_range(10.0, 300.0)
					op = ["clock", dt]
					o._clock += dt
			ops.append(op)
			var out := _dump(o, open)
			out["res"] = res
			steps.append(out)
			_clear(o)
		inp["ops"] = ops
		items.append({"id": "%s %d" % [case, n], "in": inp, "out": {"steps": steps}})
	w.write_case(case, SRC, items)
