extends RefCounted
## P4-LW-01, area lunch_world (cards P4-LW-12 Club, 13 Combat, 14 Toys (targeting), 15 Economy, 16 Towers, 17 Zones,
## 18 Kids, 19 Aim): the server's world rules in scripts/modes/lunch_wars.gd. Like lunch_rules.gd, ONE flat script is
## cut from the REAL source text (tools/port_export/_cut.gd), with the real lunch_heroes.gd / lunch_items.gd behind
## `heroes`. The engine side (ILunchEngine in C#) is a fake game whose entities are plain Objects (freed on despawn,
## so is_instance_valid behaves) and that records every call that changes something:
##   - net relays become records: sfx, team_cue, cue_to, coin_fx, shot_fx, zone_fx, line_fx, hit_fx, the feed and
##     callout broadcasts, announce, respawn, reset_prop, on_cast (LW-39);
##   - spawns of visual things become typed records (spawn_piece / spawn_lunch / spawn_tower / spawn_toy /
##     spawn_fort): their parts are Unity's (LW-29). Their logic (HP, lanes, supply...) is cut as written;
##   - entity changes: state, loosen (freeze off), impulses, forces, knocks, releases.
## Not here: _toys_tick (the toys' steering: LW-30), pets and camps (LW-21 / 22; the sessions have none), pings (LW-20).
## Cases: club, combat, toys, economy, towers, zones, kids, aim: scripted sessions on the real map (server_start
## builds clubhouses, lunches, towers), a snapshot of the whole world after every op.

const Cut = preload("res://tools/port_export/_cut.gd")
const LW := "res://scripts/modes/lunch_wars.gd"
const SRC := "scripts/modes/lunch_wars.gd"
const DIR := "user://port_export_lunch_world"

const CONSTS := ["MATCH_TIME", "PICK_TIME", "FIRST_WAVE", "WAVE_EVERY", "FORTIFY_UNTIL", "SCALE_FROM", "TICK", "ALLOWANCE",
	"START_MONEY", "RANDOM_BONUS", "SEND_CAP", "SEND_RATE", "BOSS_CD", "SUPPLY_MAX", "PIECE_HP", "LUNCH_BACK", "LUNCH_BACK_LATE",
	"BOUNTY_R", "XP_R", "LAST_HIT", "SENT_BOUNTY", "ASSIST_T", "ASSIST_R", "PASSIVE_XP", "BUYBACK_CD", "RECALL_T", "FOUNTAIN",
	"FOUNTAIN_R", "TOY_KID_MUL", "NAP_BASE", "NAP_LV", "NAP_TEAM", "NAP_LATE", "HOME", "CLUB", "TABLE", "NAP_TENT", "ALLEY_Z", "POOL",
	"POOL_R", "SANDBOX", "LANES", "CHEST", "TOWERS", "TOWER_HP", "XP_BIG_TEAM", "TOWER_PER_KID", "TOWER_RANGE", "TOWER_KIDS_YARD",
	"UNITS", "WAVE_ROBOT", "WAVE_LOBBER", "WAVE_TANK", "WAVE_MEGA", "MEGA_RALLY", "MEGA_RALLY_R", "MEGA_WAVE", "RUSH_DMG",
	"RUSH_TAKEN", "RUSH_SPD", "GUARD_R", "TURRET", "SENDS", "BOSS_LOOKS", "MULT", "HP_TEXT", "BOT_NAMES", "TOWER_CHARGE", "MULTI_T"]
const VARS := ["team_size", "slots", "pieces", "piece_of", "lunch", "lunch_state", "lunch_drop_t", "lunch_carriers", "toys", "supply",
	"towers", "kid_hp", "kid_hurt", "heroes", "nap_until", "team_kos", "chest_q", "boss_at", "boss_n", "gates", "zones", "wrecks",
	"_later", "_clock", "_tick_t", "_wave_at", "_waves", "_winner", "_win_text", "_bot_seq", "_cs", "_recess", "_gates_open",
	"_first_blood", "steal_tries", "thief_pid", "returns", "repairs", "toy_kills", "drops", "spent", "sent_n", "walls_torn",
	"rush_until", "towers_down", "toys_made", "toys_broken", "first_tower_t", "first_broken_t", "first_steal_t", "_bots_on",
	"_autopilot", "_econ", "_quiet", "hit_flags", "_snd_t", "_multi", "callouts"]
const FUNCS := ["_f", "_at", "_near2", "_side", "_in_yard", "_wall_layout", "_lane_pts", "_chest_out", "spawn_point", "server_start",
	"_new_slot", "spawn_data", "_take_bot_slot", "on_player_spawned", "_slot_of", "pname_of", "_spawn_bot_body", "_slots_tick",
	"hero_of_pid", "_pick_hero", "_close_gate", "_send_why", "_send", "pay",
	# 12 club
	"_build_clubhouse", "_spawn_piece", "_pieces_up", "_hp_state", "walls_open", "lane_broken", "_damage_piece", "_repair_tick",
	"_spawn_lunch", "_lunch_home", "carry_mul", "carrying_lunch", "_lunch_tick",
	# 13 combat
	"_kill_toy", "_share_bounty", "_share_xp", "_armor_of", "bldg_open", "tower_open", "_mega_near", "_radius_of", "_attack", "_deal",
	"hit_toy", "heal_toys", "hit_buildings", "hit_building", "_hurt_toy",
	# 14 toys
	"_spawn_toy", "_toy_scale", "_pick_target", "_valid_target", "stun_toy", "_nearest_kid",
	# 15 economy
	"_waves_tick", "earn", "income", "_allowance_tick", "act", "buyback_cost", "_buyback", "net_worth", "feed", "_snd_ok",
	# 16 towers
	"_build_tower", "_damage_tower", "_towers_tick", "_tower_range", "_tower_target", "_tower_ok", "_tower_shoot",
	# 17 zones
	"turret", "golem", "rally", "fort", "float_kid", "add_zone", "_zones_tick", "later", "_later_tick",
	# 18 kids
	"max_hp", "in_tent", "napping", "can_see", "hit_kid", "_hurt_kid", "_aggro", "_ko", "_kids_tick", "on_slap", "callout",
	# 19 aim
	"enemies_in", "target_at_aim", "first_in_line", "toys_near", "_toys_near", "walkie_target", "channel_done"]
const SWAPS := {
	"server_start": [["preload(\"res://scripts/bots.gd\").on()", "game.bots_on()"], ["var humans := Net.players.size()", "var humans: int = Net.players.size()"],
		["\t_camps_setup()\n", ""], ["\t_lab_setup()", "\tpass"]],
	"pname_of": [["super.pname_of(pid)", "game.base_pname(pid)"]],
	"_spawn_piece": [["var e = game.spawn(\"prop\", pc.pos, {", "var e = game.spawn_piece(t, i, pc.pos, pc.size, pc.door, {"]],
	"_spawn_lunch": [["lunch[t] = game.spawn(\"prop\", _at(t, HOME, 1.1), {", "lunch[t] = game.spawn_lunch(t, _at(t, HOME, 1.1), {"]],
	"_build_tower": [["var e = game.spawn(\"prop\", _at(t, TOWERS[i][0], h * 0.5), {", "var e = game.spawn_tower(t, i, kind, _at(t, TOWERS[i][0], h * 0.5), {"]],
	"_spawn_toy": [["var parts := _toy_parts(t, look, u)", "var parts := []"], ["parts.append_array(_mega_parts(t, u))", "pass"],
		["parts.append_array(_sugar_parts(u))", "pass"], ["parts.append_array(_ribbon_parts(u, owner))", "pass"],
		["TOY_MODELS.has(u.name)", "false"], ["var e = game.spawn(\"prop\", Vector3(pos.x, y, pos.z), d)", "var e = game.spawn_toy(t, look, u, Vector3(pos.x, y, pos.z), extra, owner)"]],
	"fort": [["var e = game.spawn(\"prop\", at + Vector3.UP * 0.9, {", "var e = game.spawn_fort(t, at + Vector3.UP * 0.9, {"],
		["e.global_basis = Basis(Vector3.UP, -a + PI * 0.5)", "game.rec([\"fort_yaw\", e.eid, -a + PI * 0.5])"]],
	"hit_buildings": [["var bm := (LunchHeroes.BOT_BLDG", "var bm: float = (LunchHeroes.BOT_BLDG"]],
	"act": [["var why := LunchItems.buy(", "var why: String = LunchItems.buy("]],
	"_lunch_tick": [["OS.has_environment(\"LW_DEBUG\")", "false"]],
	"_lunch_home": [["OS.has_environment(\"LW_DEBUG\")", "false"]],
	"feed": [["\tif ui != null:\n\t\tui.feed(kind, an, ah, bn, bh, team)\n", ""]],
	"callout": [["\tif ui != null:\n\t\tui.callout.callv(args)\n", ""]],
}

const SHIMS := """extends RefCounted
const WHITE := Color(0.95, 0.95, 0.95)
const BLACK := Color(0.08, 0.08, 0.08)
const WALL := Color(0.93, 0.88, 0.78)
const WOOD := Color(0.55, 0.38, 0.22)
const TEAM_NAMES := ["RED", "BLUE"]
const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]
var LunchHeroes = null
var LunchItems = null
var Net = null
var game = null
var teams := {}
var ui = null

func net_is_bot(pid: int) -> bool:
	return Net.is_bot(pid)

func players() -> Array:
	var out: Array = []
	for p in game.players_by_peer.values():
		if is_instance_valid(p):
			out.append(p)
	return out

# ---- the engine side: recorded
func sfx(event: String, at: Vector3, size := 1.0, pitch := 1.0, team := -1, by_pid := 0) -> void:
	game.rec(["sfx", event, game.v(at), size, pitch, team, by_pid])

func team_cue(t: int, event: String, vol := 0.8) -> void:
	game.rec(["team_cue", t, event, vol])

func cue_to(pid: int, event: String, vol := 0.8) -> void:
	game.rec(["cue_to", pid, event, vol])

func coin_fx(pid: int, at: Vector3, amount: int, last_hit := false) -> void:
	game.rec(["coin", pid, game.v(at), amount, last_hit])

func shot_fx(from: Vector3, to: Vector3, dur: float, kind: String) -> void:
	game.rec(["shot_fx", game.v(from), game.v(to), dur, kind])

func zone_fx(pos: Vector3, r: float, dur: float, kind: String) -> void:
	game.rec(["zone_fx", game.v(pos), r, dur, kind])

func line_fx(from: Vector3, to: Vector3, width: float, dur: float, kind: String) -> void:
	game.rec(["line_fx", game.v(from), game.v(to), width, dur, kind])

func hit_fx(kind: int, id: int, at: Vector3, amount: int, flags: int, by_pid: int, victim: int) -> void:
	game.rec(["hit_fx", kind, id, game.v(at), amount, flags, by_pid, victim])

func _bcast_mode(method: String, args: Array) -> void:
	game.rec([method.trim_prefix("_c_")] + args)

func respawn(p, where = null) -> void:
	p.global_position = where
	p.linear_velocity = Vector3.ZERO
	game.rec(["respawn", p.peer_id, game.v(where)])

func reset_prop(prop, pos: Vector3) -> void:
	prop.global_position = pos
	prop.linear_velocity = Vector3.ZERO
	game.rec(["reset_prop", prop.eid, game.v(pos)])

func on_cast(pid: int, slot: int) -> void:
	game.rec(["on_cast", pid, slot])

func wrecks_near(_pos: Vector3, _r: float) -> int:
	return 0

const TOY_MODELS := {}

# ---- LW_DEBUG prints only (switched off): never called
func _kids_up(_t: int) -> int:
	return 0

func _edge(_t: int, _r: float) -> float:
	return 0.0

func _hp_frac(_pid: int) -> float:
	return 0.0

func _kids_near(_t: int, _pos: Vector3, _r: float) -> int:
	return 0

# ---- pets and camps (LW-21 / 22): the sessions have none
func _pet_gone(_d: Dictionary) -> void:
	game.rec(["pet_gone"])

func _camp_aggro(_ci: int, _by: int) -> void:
	game.rec(["camp_aggro"])
"""


class FakeNet:
	extends RefCounted
	var players := {}
	var bots := {}
	var lab := ""
	var me := 1
	func is_bot(pid: int) -> bool:
		return bots.has(pid)
	func my_id() -> int:
		return me


## A kid's body (player.gd): Object, freed when despawned.
class Kid:
	extends Object
	var g = null
	var peer_id := 0
	var eid := 0
	var team := -1
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var mass := 60.0
	var knocked := 0.0
	var grab_target = null
	var facing := Vector3(0, 0, -1)
	var slap_anim := 0.0
	var mods := {}
	var button_mask := -1
	func apply_central_impulse(i: Vector3) -> void:
		linear_velocity += i / mass
		g.rec(["impulse", ["b", peer_id], g.v(i)])
	func apply_central_force(f: Vector3) -> void:
		g.rec(["force", ["b", peer_id], g.v(f)])
	func knock(secs: float) -> void:
		knocked = maxf(knocked, secs)
		g.rec(["knock", ["b", peer_id], secs])
	func _release() -> void:
		grab_target = null
		g.rec(["release", peer_id])


## Any other entity: a toy, tower, wall piece, lunch box, fort panel, gate. Object, freed when despawned.
class Ent:
	extends Object
	var g = null
	var eid := 0
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var mass := 20.0
	var net_sync := true
	var global_basis := Basis()
	var angular_velocity := Vector3.ZERO:
		set(v):
			angular_velocity = v
			if g != null:
				g.rec(["spin", eid, v.y])
	var state := 0:
		set(v):
			state = v
			if g != null:
				g.rec(["state", eid, v])
	var freeze := true:
		set(v):
			freeze = v
			if g != null and not v:
				g.rec(["loosen", eid])
	func apply_central_impulse(i: Vector3) -> void:
		linear_velocity += i / mass
		g.rec(["impulse", ["e", eid], g.v(i)])
	func apply_central_force(f: Vector3) -> void:
		g.rec(["force", ["e", eid], g.v(f)])


class Game:
	extends RefCounted
	var log: Array = []
	var players_by_peer := {}
	var entities := {}
	var inputs := {}
	var next_eid := 100
	var bots := true
	var net = null
	var pending: Array = []
	func rec(e: Array) -> void:
		log.append(e)
	func v(x: Vector3) -> Array:
		return [x.x, x.y, x.z]
	func bots_on() -> bool:
		return bots
	func base_pname(pid: int) -> String:
		if net.players.has(pid):
			return net.players[pid].name
		var b = players_by_peer.get(pid)
		return str(b.pname) if b != null and is_instance_valid(b) and str(b.pname) != "" else "someone"
	func fx(kind: String, pos: Vector3, size := 1.0) -> void:
		rec(["fx", kind, v(pos), size])
	func announce(text: String, big := false) -> void:
		rec(["announce", text, big])
	func _ent(pos: Vector3, mass: float):
		next_eid += 1
		var e := Ent.new()
		e.eid = next_eid
		e.global_position = pos
		e.mass = mass
		entities[e.eid] = e
		e.g = self
		return e
	func spawn(kind: String, pos: Vector3, data: Dictionary):
		if kind == "player":
			next_eid += 1
			var k := Kid.new()
			k.g = self
			k.peer_id = int(data.peer)
			k.eid = next_eid
			k.team = int(data.team)
			k.pname = str(data.name)
			k.global_position = pos
			k.set_meta("is_player", true)
			players_by_peer[k.peer_id] = k
			rec(["spawn_kid", k.peer_id, v(pos), str(data.name), int(data.team), next_eid])
			return k
		var e = _ent(pos, float(data.get("mass", 20.0)))
		rec(["spawn", kind, v(pos), str(data.get("name", "")), e.eid])
		return e
	func spawn_piece(t: int, i: int, pos: Vector3, size: Vector3, door: bool, _d: Dictionary):
		var e = _ent(pos, 15.0)
		rec(["spawn_piece", t, i, v(pos), v(size), door, e.eid])
		return e
	func spawn_lunch(t: int, pos: Vector3, _d: Dictionary):
		var e = _ent(pos, 20.0)
		rec(["spawn_lunch", t, v(pos), e.eid])
		return e
	func spawn_tower(t: int, i: int, kind: String, pos: Vector3, _d: Dictionary):
		var e = _ent(pos, 80.0)
		rec(["spawn_tower", t, i, kind, v(pos), e.eid])
		return e
	func spawn_toy(t: int, look: int, u: Dictionary, pos: Vector3, extra: Dictionary, owner: int):
		var e = _ent(pos, float(u.mass))
		var ex := {}
		for k in extra:
			ex[k] = extra[k]
		rec(["spawn_toy", t, look, str(u.name), v(pos), ex, owner, e.eid])
		return e
	func spawn_camp(ci: int, u: Dictionary, pos: Vector3):
		var e = _ent(pos, float(u.mass))
		rec(["spawn_camp", ci, str(u.name), v(pos), e.eid])
		return e
	func spawn_fort(t: int, pos: Vector3, _d: Dictionary):
		var e = _ent(pos, 40.0)
		rec(["spawn_fort", t, v(pos), e.eid])
		return e
	## Like game.gd: gone from the tables at once, the node freed at the end of the frame (here: of the op).
	func despawn(eid: int) -> void:
		var known := entities.has(eid)
		for pid in players_by_peer:
			known = known or players_by_peer[pid].eid == eid
		if not known:
			return
		rec(["despawn", eid])
		if entities.has(eid):
			pending.append(entities[eid])
			entities.erase(eid)
			return
		for pid in players_by_peer.keys():
			if players_by_peer[pid].eid == eid:
				pending.append(players_by_peer[pid])
				players_by_peer.erase(pid)
	func flush() -> void:
		for x in pending:
			if is_instance_valid(x):
				x.free()
		pending.clear()
	func free_all() -> void:
		flush()
		for e in entities.values():
			e.free()
		entities.clear()
		for k in players_by_peer.values():
			k.free()
		players_by_peer.clear()


var scr: GDScript = null
var heroes_scr = null
var items_scr = null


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
	items_scr = load(DIR.path_join("lunch_items.gd"))
	var cut = Cut.new()
	var pieces: Array = [SHIMS, cut.cut(LW, {"consts": CONSTS, "vars": VARS, "funcs": FUNCS, "swaps": SWAPS})]
	scr = cut.build("lunch_world", pieces)
	if scr == null or heroes_scr == null:
		w.failed = true
		return
	for c in CASES:
		w.write_case(c, SRC, call("_case_" + c))
	scr = null
	heroes_scr = null
	items_scr = null


const CASES := ["club", "combat", "toys", "economy", "towers", "zones", "kids", "aim"]


# ------------------------------------------------------------------ the world

func _world(seed_v: int, size: int, people: Array):
	var o = scr.new()
	var net := FakeNet.new()
	var g := Game.new()
	g.net = net
	o.Net = net
	o.game = g
	o.LunchHeroes = heroes_scr
	o.LunchItems = items_scr
	seed(seed_v)
	for p in people:
		net.players[int(p)] = {"name": "P%d" % int(p)}
	o.team_size = size
	o.server_start()
	for p in people:
		o.spawn_data(int(p))
		_body(o, int(p))
	o._slots_tick()
	g.flush()
	return o


func _body(o, pid: int) -> void:
	var g = o.game
	g.next_eid += 1
	var k := Kid.new()
	k.g = g
	k.peer_id = pid
	k.eid = g.next_eid
	k.team = int(o.teams.get(pid, -1))
	k.pname = "P%d" % pid
	k.global_position = o.spawn_point(pid, 0)
	k.set_meta("is_player", true)
	g.players_by_peer[pid] = k
	g.inputs[pid] = {"b": 0}
	o.on_player_spawned(k)


func _free(o) -> void:
	o._later.clear()
	o.game.free_all()
	o.toys.clear()
	if o.heroes != null:
		o.heroes.k.clear()
		o.heroes.m = null
	o.heroes = null
	o.game.net = null


static func _jv(x):
	if typeof(x) == TYPE_OBJECT:
		return _ref(x)
	if x is Vector3:
		return [x.x, x.y, x.z]
	if x is Vector2:
		return [x.x, x.y]
	if x is Color:
		return [x.r, x.g, x.b, x.a]
	if x is Array:
		return x.map(func(y): return _jv(y))
	if x is Dictionary:
		var o := {}
		for k in x:
			o[str(k)] = _jv(x[k])
		return o
	return x


static func _ref(b) -> Array:
	if b == null or not is_instance_valid(b):
		return []
	if b.has_meta("is_player"):
		return ["b", b.peer_id]
	return ["e", b.eid]


func _snap(o) -> Dictionary:
	var kids := {}
	for pid in o.heroes.k:
		var d: Dictionary = o.heroes.k[pid]
		kids[str(pid)] = {"hero": d.hero, "lv": d.lv, "xp": d.xp, "en": d.en, "kills": d.kills, "deaths": d.deaths, "assists": d.assists,
			"streak": d.streak, "hitby": _jv(d.hitby), "chan": _jv(d.chan), "float_t": d.float_t, "bb_t": d.bb_t, "slow": d.slow, "slow_t": d.slow_t,
			"haste": d.haste, "haste_t": d.haste_t, "items": _jv(d.items), "hots": _jv(d.hots), "ranks": d.ranks.duplicate(), "ready": d.ready.duplicate()}
	var toys := {}
	for id in o.toys:
		var d: Dictionary = o.toys[id]
		var t := {}
		for k in d:
			if k == "u":
				t["u"] = str(d.u.name)
			elif k == "b":
				t["b"] = _ref(d.b)
			else:
				t[k] = _jv(d[k])
		if is_instance_valid(d.b):
			t["stun"] = d.b.get_meta("stun", -1.0)
			t["glued"] = d.b.get_meta("glued", -1.0)
			t["pos"] = _jv(d.b.global_position)
			t["vel"] = _jv(d.b.linear_velocity)
		toys[str(id)] = t
	var tw: Array = []
	for t in 2:
		var row: Array = []
		for x in o.towers[t]:
			row.append(_jv(x) if x != null else null)
		tw.append(row)
	var bodies := {}
	for pid in o.game.players_by_peer:
		var b = o.game.players_by_peer[pid]
		bodies[str(pid)] = {"pos": _jv(b.global_position), "vel": _jv(b.linear_velocity), "knocked": b.knocked, "grab": _ref(b.grab_target)}
	var sl: Array = []
	for t in 2:
		var row: Array = []
		for s in o.slots[t]:
			row.append([s.pid, s.wallet, s.inc, s.send_t])
		sl.append(row)
	var zs: Array = []
	for z in o.zones:
		zs.append(_jv(z))
	var wr: Array = []
	for x in o.wrecks:
		wr.append({"pos": _jv(x.pos), "u": str(x.u.name), "look": x.look, "t": x.t})
	var s := {"kids": kids, "kid_hp": _jv(o.kid_hp), "kid_hurt": _jv(o.kid_hurt), "nap_until": _jv(o.nap_until), "slots": sl, "toys": toys,
		"towers": tw, "pieces": _jv(o.pieces), "piece_of": _jv(o.piece_of), "lunch": [_ref(o.lunch[0]), _ref(o.lunch[1])],
		"lunch_state": o.lunch_state.duplicate(), "lunch_drop_t": o.lunch_drop_t.duplicate(), "carriers": _jv(o.lunch_carriers),
		"supply": o.supply.duplicate(), "zones": zs, "wrecks": wr, "laters": o._later.size(), "chest_q": _jv(o.chest_q),
		"counts": {"team_kos": o.team_kos.duplicate(), "walls_torn": o.walls_torn.duplicate(), "towers_down": o.towers_down.duplicate(),
			"toys_made": o.toys_made.duplicate(), "toys_broken": o.toys_broken.duplicate(), "steal_tries": o.steal_tries.duplicate(),
			"returns": _jv(o.returns), "repairs": _jv(o.repairs), "toy_kills": _jv(o.toy_kills), "drops": _jv(o.drops), "spent": _jv(o.spent)},
		"marks": [o.first_tower_t, o.first_broken_t, o.first_steal_t, o._winner, o._win_text, o.thief_pid, o._first_blood, o._wave_at,
			o._waves, o._tick_t], "callouts": _jv(o.callouts), "multi": _jv(o._multi), "bodies": bodies, "log": o.game.log.duplicate(true),
		"flags": o.hit_flags}
	o.game.log.clear()
	return s


func _p(o, pid):
	return o.game.players_by_peer.get(int(pid))


## A body by ref: ["b", pid] (a kid) or ["e", eid] (an entity), or a tower ["tw", t, i], a piece ["pc", t, i],
## a toy by order ["toy", n] (the n-th live toy), a lunch ["lunch", t].
func _by(o, r):
	if r == null:
		return null
	match str(r[0]):
		"b":
			return _p(o, r[1])
		"e":
			return o.game.entities.get(int(r[1]))
		"tw":
			var tw = o.towers[int(r[1])][int(r[2])]
			return o.game.entities.get(tw.eid) if tw != null else null
		"pc":
			return o.game.entities.get(o.pieces[int(r[1])][int(r[2])].eid)
		"toy":
			var id := _toy_id(o, int(r[1]))
			return o.toys[id].b if id >= 0 else null
		"lunch":
			return o.lunch[int(r[1])]
	return null


func _toy_id(o, n: int) -> int:
	var ids: Array = o.toys.keys()
	if n < 0:
		n += ids.size()
	return int(ids[n]) if n >= 0 and n < ids.size() else -1


static func _v3(a) -> Vector3:
	return Vector3(a[0], a[1], a[2])


## One op; returns its result (or null).
func _op(o, op: Array):
	var g = o.game
	match str(op[0]):
		# ---- set-up
		"clock":
			o._clock = float(op[1])
		"hero":
			o._pick_hero(int(o.teams.get(int(op[1]), 0)), int(op[1]), int(op[2]))
		"xp":
			o.heroes.give_xp(int(op[1]), float(op[2]))
		"learn":
			for i in 5:
				o.heroes.bot_learn(int(op[1]))
		"move":
			var b = _by(o, op[1])
			b.global_position = _v3(op[2])
		"vel":
			_by(o, op[1]).linear_velocity = _v3(op[2])
		"knocked":
			_p(o, op[1]).knocked = float(op[2])
		"grab":   # pid, ref or null
			_p(o, op[1]).grab_target = _by(o, op[2])
		"grabbers":
			_by(o, op[1]).set_meta("grabbers", int(op[2]))
		"hp":
			o.kid_hp[int(op[1])] = float(op[2])
		"nap":
			o.nap_until[int(op[1])] = float(op[2])
		"recess":
			o._recess = bool(op[1])
		"econ":
			o._econ = float(op[1])
		"gates_open":
			o._gates_open = true
		"wallet":
			o._slot_of(int(op[1])).wallet = float(op[2])
		"buy":
			return items_scr.buy(o.heroes, int(op[1]), o._slot_of(int(op[1])), str(op[2]))
		"rush":
			o.rush_until[int(op[1])] = float(op[2])
		"kill_tower":   # t, i: gone (its lane can break)
			var tw = o.towers[int(op[1])][int(op[2])]
			if tw != null:
				g.despawn(tw.eid)
				o.towers[int(op[1])][int(op[2])] = null
		"kid_set":   # pid, key, value: a hero-state field
			o.heroes.kid(int(op[1]))[str(op[2])] = op[3]
		"sneak":
			o.heroes.kid(int(op[1])).sneak_t = float(op[2])
		"input":
			g.inputs[int(op[1])] = {"b": 0, "a": _v3(op[2])}
		# ---- spawns
		"toy":   # t, look, tier (0 = WAVE_ROBOT, -1 lobber, -2 tank, -3 mega, -4 turret, else UNITS[look][tier-1]), pos, owner, lane, extra
			var u: Dictionary
			match int(op[3]):
				0:
					u = o.WAVE_ROBOT
				-1:
					u = o.WAVE_LOBBER
				-2:
					u = o.WAVE_TANK
				-3:
					u = o.WAVE_MEGA
				-4:
					u = o.TURRET
				_:
					u = o.UNITS[int(op[2])][int(op[3]) - 1]
			var ex: Dictionary = (op[7] as Dictionary).duplicate() if op.size() > 7 else {}
			return o._spawn_toy(int(op[1]), int(op[2]), u, _v3(op[4]), int(op[5]), int(op[6]), ex)
		# ---- 12 club
		"damage_piece":
			o._damage_piece(int(op[1]), int(op[2]), float(op[3]), int(op[4]), int(op[5]))
		"repair_tick":
			o._repair_tick()
		"lunch_tick":
			o._clock += float(op[1])
			o._lunch_tick(float(op[1]))
		"lunch_home":
			o._lunch_home(int(op[1]))
		"carry":
			var p = _p(o, op[1])
			return [o.carrying_lunch(p), o.carry_mul(p)]
		"walls":
			return [o.walls_open(0), o.walls_open(1), o.lane_broken(0, 0), o.lane_broken(0, 1), o.lane_broken(1, 0), o.lane_broken(1, 1), o._pieces_up(0), o._pieces_up(1)]
		"hp_state":
			return o._hp_state(float(op[1]), float(op[2]))
		# ---- 13 combat
		"attack":   # toy n, target ref, mul
			var id := _toy_id(o, int(op[1]))
			o._attack(id, o.toys[id], _by(o, op[2]), float(op[3]))
		"deal":
			o._deal(_by(o, op[1]), float(op[2]), int(op[3]), int(op[4]), _v3(op[5]), {} if op.size() < 7 else op[6])
		"hit_toy":
			o.hit_toy(_toy_id(o, int(op[1])), float(op[2]), int(op[3]), int(op[4]), _v3(op[5]), bool(op[6]))
		"hurt_toy":
			return o._hurt_toy(_toy_id(o, int(op[1])), float(op[2]), int(op[3]), int(op[4]))
		"kill_toy":
			o._kill_toy(_toy_id(o, int(op[1])), int(op[2]), int(op[3]), bool(op[4]))
		"heal_toys":
			o.heal_toys(int(op[1]), _v3(op[2]), float(op[3]), float(op[4]))
		"hit_buildings":
			return o.hit_buildings(int(op[1]), _v3(op[2]), _v3(op[3]), float(op[4]), float(op[5]), float(op[6]), int(op[7]), int(op[8]))
		"hit_building":
			o.hit_building(_by(o, op[1]), float(op[2]), int(op[3]), int(op[4]))
		"share_xp":
			o._share_xp(int(op[1]), _v3(op[2]), float(op[3]), float(op[4]))
		"open":
			var b = _by(o, op[1])
			return [o.bldg_open(b), o._armor_of(b), o._radius_of(b)]
		"tower_open":
			return [o.tower_open(int(op[1]), 0), o.tower_open(int(op[1]), 1), o.tower_open(int(op[1]), 2), o.tower_open(int(op[1]), 3), o.tower_open(int(op[1]), 4)]
		"mega_near":
			return o._mega_near(int(op[1]), _v3(op[2]))
		# ---- 14 toys
		"pick_target":   # toy n
			var id := _toy_id(o, int(op[1]))
			var d: Dictionary = o.toys[id]
			return _ref(o._pick_target(d, d.b.global_position))
		"valid":
			var id2 := _toy_id(o, int(op[1]))
			return o._valid_target(o.toys[id2], _by(o, op[2]))
		"toy_set":   # toy n, key, value
			var d2: Dictionary = o.toys[_toy_id(o, int(op[1]))]
			d2[str(op[2])] = _by(o, op[3]) if op[3] is Array else op[3]
		"stun":
			o.stun_toy(_toy_id(o, int(op[1])), float(op[2]))
		"nearest_kid":
			return _ref(o._nearest_kid(int(op[1]), _v3(op[2]), float(op[3]), int(op[4])))
		# ---- 15 economy
		"waves":
			o._clock = float(op[1])
			o._waves_tick()
		"send":
			return o._send(int(op[1]), int(op[2]), int(op[3]), int(op[4]))
		"allowance":
			o._allowance_tick(float(op[1]))
		"act":
			return o.act(int(op[1]), int(op[2]), int(op[3]))
		"buyback_cost":
			return o.buyback_cost(int(op[1]))
		"net_worth":
			return o.net_worth(o._slot_of(int(op[1])))
		"earn":
			o.earn(o._slot_of(int(op[1])), float(op[2]), _v3(op[3]) if op[3] != null else Vector3.INF, bool(op[4]))
		# ---- 16 towers
		"towers_tick":
			o._clock += float(op[1])
			o._towers_tick(float(op[1]))
		"damage_tower":
			o._damage_tower(_by(o, op[1]), float(op[2]), int(op[3]), int(op[4]))
		"tower_set":   # t, i, key, value (refs resolve)
			o.towers[int(op[1])][int(op[2])][str(op[3])] = _by(o, op[4]) if op[4] is Array else op[4]
		# ---- 17 zones
		"turret":
			o.turret(int(op[1]), _v3(op[2]), float(op[3]), int(op[4]), int(op[5]))
		"golem":
			o.golem(int(op[1]), _v3(op[2]), float(op[3]), float(op[4]), int(op[5]))
		"rally":
			o.rally(int(op[1]), _v3(op[2]), float(op[3]), float(op[4]), float(op[5]))
		"fort":
			o.fort(int(op[1]), _v3(op[2]), float(op[3]), int(op[4]))
		"float":
			o.float_kid(_p(o, op[1]), float(op[2]), int(op[3]), int(op[4]))
		"zone":
			var z: Dictionary = (op[1] as Dictionary).duplicate()
			z.pos = _v3(z.pos)
			o.add_zone(z)
		"zones_tick":
			o._clock += float(op[1])
			o._zones_tick(float(op[1]))
		"later_tick":
			o._clock += float(op[1])
			o._later_tick()
		# ---- 18 kids
		"hit_kid":
			o.hit_kid(_p(o, op[1]), float(op[2]), int(op[3]), int(op[4]))
		"hurt_kid":
			o.hit_flags = int(op[5])
			o._hurt_kid(_p(o, op[1]), float(op[2]), int(op[3]), int(op[4]), false)
			o.hit_flags = 0
		"kids_tick":
			o._clock += float(op[1])
			o._kids_tick(float(op[1]))
		"slap":
			o.on_slap(_p(o, op[1]), _p(o, op[2]))
		"see":
			return [o.can_see(int(op[1]), _p(o, op[2])), o.in_tent(_p(o, op[2])), o.napping(int(op[2]))]
		# ---- 19 aim
		"enemies_in":
			return o.enemies_in(int(op[1]), _v3(op[2]), _v3(op[3]), float(op[4]), float(op[5])).map(func(b): return _ref(b))
		"target_at_aim":
			return _ref(o.target_at_aim(int(op[1]), _v3(op[2]), _v3(op[3]), float(op[4]), float(op[5])))
		"first_in_line":
			return _ref(o.first_in_line(int(op[1]), _v3(op[2]), _v3(op[3]), float(op[4]), float(op[5]), bool(op[6])))
		"toys_near":
			return o.toys_near(int(op[1]), _v3(op[2]), float(op[3]))
		"walkie_target":
			return _jv(o.walkie_target(int(op[1]), _p(o, op[2])))
		"channel_done":
			var c := {"kind": str(op[2])}
			if op.size() > 3:
				c["to"] = _v3(op[3])
			o.channel_done(_p(o, op[1]), c)
		"cast":   # the heroes in the world (their m.* calls are the real ones now)
			return o.heroes.cast(_p(o, op[1]), int(op[2]), Vector3.INF if op[3] == null else _v3(op[3]), _p(o, op[4]) if op[4] != null else null)
	return null


func _session(name: String, seed_v: int, size: int, people: Array, ops: Array) -> Dictionary:
	var o = _world(seed_v, size, people)
	var steps: Array = [_snap(o)]
	for op in ops:
		var res = _jv(_op(o, op))
		o.game.flush()
		var s := _snap(o)
		s["res"] = res
		steps.append(s)
	_free(o)
	return {"id": name, "in": {"seed": seed_v, "size": size, "people": people, "ops": ops}, "out": steps}


# ------------------------------------------------------------------ sessions (3v3: RED -1 -2 1, BLUE -4 -5 2; RED on -x)

const PEOPLE := [1, 2]


func _case_club() -> Array:
	var ops: Array = [["walls"], ["damage_piece", 1, 0, 100.0, 0, 1], ["kill_tower", 1, 0], ["walls"], ["kill_tower", 1, 1], ["walls"],
		["damage_piece", 1, 0, 200.0, 0, 1], ["clock", 0.1], ["damage_piece", 1, 0, 150.0, 0, 1], ["clock", 0.5], ["damage_piece", 1, 0, 100.0, 0, 1],
		["damage_piece", 1, 0, 400.0, 0, 1], ["damage_piece", 1, 1, 600.0, 0, -1], ["recess", true], ["damage_piece", 1, 2, 340.0, 0, 1], ["damage_piece", 1, 3, 100.0, 0, 1], ["recess", false],
		["damage_piece", 1, 0, 50.0, 0, 1], ["walls"], ["hp_state", 500.0, 500.0], ["hp_state", 499.6, 500.0], ["hp_state", 260.0, 500.0], ["hp_state", 10.0, 500.0],
		# repairs: contested, then a gap of its own, then into another gap (the pieces swap places)
		["grab", 2, ["pc", 1, 0]], ["move", ["pc", 1, 0], [42.0, 1.1, -3.5]], ["move", ["b", 1], [42.0, 0.9, 2.0]], ["repair_tick"], ["move", ["b", 1], [42.0, 0.9, 3.5]],
		["repair_tick"], ["move", ["b", 1], [0.0, 0.9, 0.0]], ["repair_tick"],
		["damage_piece", 1, 2, 600.0, 0, 1], ["grab", 2, ["pc", 1, 1]], ["move", ["pc", 1, 1], [42.2, 1.1, 1.6]], ["repair_tick"], ["grab", 2, null], ["repair_tick"],
		# the lunch: a steal, a drop, the timer home; a steal sent home by its own team; a dropped one picked up; a drift home
		["carry", 1], ["grab", 1, ["lunch", 1]], ["carry", 1], ["vel", ["b", 1], [2.0, 0.0, 1.0]], ["lunch_tick", 0.1], ["lunch_tick", 0.1], ["grab", 1, null], ["lunch_tick", 0.1],
		["lunch_tick", 5.0], ["lunch_tick", 5.5], ["grab", 1, ["lunch", 1]], ["grab", -1, ["lunch", 1]], ["lunch_tick", 0.1], ["grab", 2, ["lunch", 1]],
		["lunch_tick", 0.1], ["grab", 1, null], ["grab", -1, null], ["grab", 2, null], ["grab", 1, ["lunch", 1]], ["lunch_tick", 0.1], ["grab", 1, null],
		["lunch_tick", 0.1], ["move", ["b", 2], [45.5, 0.9, 0.5]], ["lunch_tick", 0.1], ["move", ["lunch", 0], [-43.0, 1.1, 0.5]], ["lunch_tick", 0.1],
		["recess", true], ["grab", -2, ["lunch", 1]], ["carry", -2], ["lunch_tick", 0.1], ["move", ["lunch", 1], [-39.5, 1.0, 5.0]], ["lunch_tick", 0.1]]
	return [_session("club", 51, 3, PEOPLE, ops)]


func _case_combat() -> Array:
	var ops: Array = [["hero", 1, 0], ["hero", 2, 2], ["hero", -1, 5], ["hero", -4, 1], ["xp", 1, 600.0], ["xp", 2, 600.0],
		["move", ["b", 1], [0.0, 0.9, 0.0]], ["move", ["b", -1], [1.0, 0.9, 1.5]], ["move", ["b", 2], [3.0, 0.9, 0.0]], ["move", ["b", -4], [9.0, 0.9, 2.0]],
		["toy", 0, 2, 0, [0.5, 0, 0.5], 0, 0], ["toy", 1, 0, -1, [2.0, 0, 0.0], 0, 0], ["toy", 1, 1, 3, [2.5, 0, 1.0], 0, 0],
		["toy", 0, 2, 4, [-1.0, 0, -1.0], 1, 0], ["toy", 1, 2, 2, [4.0, 0, -1.0], 2, 0, {"sent": true}], ["toy", 1, 3, 2, [1.5, 0, -1.5], 0, 0],
		["toy", 0, 1, 4, [0.0, 0, 2.0], 0, 0], ["toy", 1, 3, 4, [6.0, 0, 0.0], 0, 0], ["toy", 0, 0, -3, [-0.5, 0, 0.0], 0, 0], ["toy", 1, 0, 0, [2.2, 0, 0.4], 0, 1, {"sugar": true}],
		["hurt_toy", 9, 10.0, 0, 1], ["deal", ["toy", 2], 5.0, 0, 1, [0.0, 0.9, 0.0], {"glue": true}], ["open", ["toy", 0]], ["open", ["b", 1]], ["open", ["tw", 1, 0]], ["open", ["tw", 1, 1]], ["open", ["pc", 1, 0]], ["tower_open", 1],
		["mega_near", 0, [0.0, 0, 0.0]], ["mega_near", 1, [0.0, 0, 0.0]],
		["attack", 0, ["toy", 1], 1.0], ["attack", 0, ["b", 2], 1.2], ["attack", 1, ["b", 1], 1.0], ["attack", 2, ["toy", 0], 1.0], ["attack", 9, ["b", -1], 1.0],
		["attack", 3, ["toy", 1], 1.0], ["attack", 5, ["b", 1], 1.0], ["attack", 6, ["b", 2], 1.0], ["attack", 7, ["b", 1], 1.0],
		["wallet", 2, 2000.0], ["buy", 2, "backpack"], ["attack", 0, ["b", 2], 1.0], ["attack", 4, ["b", -1], 1.0], ["attack", 0, ["tw", 1, 0], 1.0], ["attack", 0, ["pc", 1, 0], 1.0],
		["deal", ["toy", 1], 30.0, 0, 1, [0.0, 0.9, 0.0], {"glue": true}], ["deal", ["b", -4], 20.0, 0, 0, [0.0, 0.9, 0.0]],
		["hit_toy", 1, 25.0, 0, 1, [0.0, 0.9, 0.0], true], ["hit_toy", 2, 25.0, 0, 1, [0.0, 0.9, 0.0], false], ["hurt_toy", 1, 10.0, 1, 2],
		["heal_toys", 1, [2.0, 0, 0.0], 3.0, 15.0], ["heal_toys", 1, [2.0, 0, 0.0], 3.0, 500.0],
		["hurt_toy", 1, 500.0, 0, 1], ["hurt_toy", 3, 500.0, 1, -4], ["kill_toy", 0, 1, 0, false], ["hurt_toy", 2, 9999.0, 0, 0],
		["move", ["b", 1], [14.0, 0.9, 4.2]], ["move", ["b", -1], [15.0, 0.9, 3.0]], ["hit_buildings", 0, [14.0, 0, 4.2], [1.0, 0, 0.0], 4.0, 35.0, 120.0, 1, 1],
		["hit_buildings", 0, [14.0, 0, 4.2], [-1.0, 0, 0.0], 4.0, 35.0, 120.0, 1, 1], ["hit_buildings", 0, [14.0, 0, 4.2], [-1.0, 0, 0.0], 4.0, 180.0, 120.0, 3, -1],
		["kill_tower", 1, 0], ["kill_tower", 1, 1], ["hit_buildings", 0, [41.0, 0, 0.0], [1.0, 0, 0.0], 3.0, 180.0, 100.0, 99, -1],
		["hit_buildings", 0, [41.0, 0, 0.0], [1.0, 0, 0.3], 3.0, 50.0, 100.0, 2, 1], ["hit_building", ["pc", 1, 4], 80.0, 0, 1], ["hit_building", ["tw", 1, 4], 80.0, 0, 1],
		["hit_buildings", 0, [41.0, 0, 0.0], [1.0, 0, 0.0], 1.7, 180.0, 50.0, 99, 1],
		["share_xp", 0, [0.0, 0, 0.0], 30.0, 100.0], ["clock", 400.0], ["toy", 1, 0, 0, [2.0, 0, 0.0], 0, 0],
		["toy", 0, 0, -3, [30.0, 0, 30.0], 0, 0], ["kill_toy", -1, 1, 0, true], ["toy", 1, 0, -2, [30.0, 0, 32.0], 0, 0], ["kill_toy", -1, 0, 0, true]]
	return [_session("combat", 52, 3, PEOPLE, ops)]


func _case_toys() -> Array:
	var ops: Array = [["hero", 1, 0], ["hero", 2, 3], ["hero", -1, 2], ["hero", -4, 1],
		["move", ["b", 1], [10.0, 0.9, 6.0]], ["move", ["b", -1], [30.0, 0.9, 6.0]], ["move", ["b", 2], [12.0, 0.9, 7.0]], ["move", ["b", -4], [11.0, 0.9, 3.0]],
		["toy", 0, 2, 0, [10.0, 0, 5.0], 0, 0], ["toy", 1, 0, -1, [14.0, 0, 5.0], 0, 0], ["toy", 1, 3, 1, [12.0, 0, 6.0], 0, 0], ["toy", 1, 3, 3, [11.0, 0, 4.0], 0, 0],
		["toy", 0, 0, -4, [13.0, 0, 6.0], 1, -1, {"until": 30.0, "dmg": 20.0, "force": true}], ["toy", 0, 0, -1, [8.0, 0, 6.0], 0, 0],
		["pick_target", 0], ["pick_target", 1], ["pick_target", 2], ["pick_target", 3], ["pick_target", 4], ["pick_target", 5],
		["valid", 0, ["toy", 1]], ["valid", 0, ["b", 2]], ["valid", 0, ["b", 1]], ["valid", 0, ["tw", 1, 0]], ["valid", 0, ["tw", 1, 1]], ["valid", 0, ["pc", 1, 0]],
		["toy_set", 0, "force", ["b", -4]], ["toy_set", 0, "force_t", 5.0], ["pick_target", 0], ["clock", 6.0], ["pick_target", 0],
		["toy_set", 0, "force", ["b", 2]], ["toy_set", 0, "force_t", 50.0], ["pick_target", 0], ["knocked", 2, 1.0], ["pick_target", 0], ["knocked", 2, 0.0],
		["toy_set", 0, "wp", 9], ["pick_target", 0], ["toy_set", 0, "wp", 0], ["stun", 0, 2.0], ["stun", 99, 2.0],
		["move", ["toy", 1], [40.0, 0, 40.0]], ["move", ["toy", 2], [40.0, 0, 40.0]], ["move", ["toy", 3], [40.0, 0, 40.0]], ["move", ["toy", 4], [40.0, 0, 40.0]],
		["pick_target", 0], ["move", ["toy", 0], [17.0, 0, 4.0]], ["pick_target", 0], ["kill_tower", 1, 0], ["kill_tower", 1, 1], ["move", ["toy", 0], [40.0, 0, 1.0]],
		["pick_target", 0], ["toy_set", 0, "wp", 9], ["move", ["toy", 0], [30.0, 0, 1.0]], ["pick_target", 0], ["toy_set", 0, "wp", 0],
		["move", ["toy", 0], [10.0, 0, 6.0]], ["move", ["b", 2], [11.0, 0.9, 6.5]], ["pick_target", 0], ["sneak", 2, 50.0],
		["move", ["b", 1], [30.0, 0.9, 20.0]], ["move", ["b", -1], [30.0, 0.9, 22.0]], ["pick_target", 0], ["see", 0, 2], ["move", ["b", 1], [11.5, 0.9, 6.5]],
		["see", 0, 2], ["pick_target", 0], ["sneak", 2, 0.0],
		# the lunch: a carrier pulls the toys of its own team's lunch; the mirror rule (our kid carries theirs)
		["grab", 2, ["lunch", 0]], ["lunch_tick", 0.1], ["pick_target", 0], ["grab", 2, null], ["lunch_tick", 0.1], ["lunch_home", 0],
		["grab", 1, ["lunch", 1]], ["lunch_tick", 0.1], ["move", ["b", 1], [12.0, 0.9, 7.0]], ["move", ["b", 2], [14.0, 0.9, 7.5]], ["pick_target", 0],
		["nearest_kid", 1, [12.0, 0, 7.0], 6.0, 0], ["nearest_kid", 1, [12.0, 0, 7.0], 1.0, 0],
		["grab", 1, null], ["lunch_tick", 0.1], ["lunch_home", 1],
		# boundaries: a melee toy's toy reach (5), kid reach (4.5), a smash toy's building reach (9), the door bias, the lane pick
		["toy", 0, 2, 0, [0.0, 0, 30.0], 0, 0], ["toy", 1, 2, 0, [4.6, 0, 30.0], 0, 0], ["pick_target", -2],
		["toy", 0, 2, 0, [0.0, 0, 40.0], 0, 0], ["move", ["b", -5], [4.3, 0.9, 40.0]], ["pick_target", -1],
		["toy", 0, 0, -2, [7.5, 0, -17.75], 0, 1], ["pick_target", -1],
		["toy", 0, 2, 0, [40.5, 0, 1.6], 0, 0], ["pick_target", -1],
		["toy", 0, 2, 0, [0.0, 0, -9.75], 0, -1], ["toy", 1, 2, 0, [0.0, 0, -10.5], 0, -1],
		# the mirror rule's guard radius (6): our carrier, their kid 4.5 m from it, our toy 6 m off
		["move", ["b", 1], [0.0, 0.9, 50.0]], ["move", ["b", 2], [4.5, 0.9, 50.0]], ["grab", 1, ["lunch", 1]], ["lunch_tick", 0.1],
		["toy", 0, 2, 0, [-6.0, 0, 50.0], 0, 0], ["pick_target", -1]]
	return [_session("toys", 53, 3, PEOPLE, ops)]


func _case_economy() -> Array:
	var ops: Array = [["hero", 1, 0], ["hero", 2, 1], ["hero", -1, 3], ["xp", 1, 3000.0], ["learn", 1], ["waves", 59.0], ["waves", 60.0], ["waves", 60.0],
		["clock", 61.0], ["send", 0, 0, 0, 1], ["send", 0, 1, 1, 1], ["wallet", 1, 900.0], ["clock", 70.0], ["send", 0, 0, 1, 1], ["waves", 90.0],
		["kill_tower", 1, 0], ["kill_tower", 1, 1], ["rush", 0, 200.0], ["recess", true], ["waves", 120.0], ["kill_tower", 1, 2], ["kill_tower", 1, 3],
		["recess", false], ["waves", 150.0], ["clock", 400.0], ["waves", 400.0],
		["allowance", 4.0], ["allowance", 6.5], ["gates_open"], ["econ", 1.5], ["allowance", 10.0],
		["earn", 1, 20.0, [1.0, 0, 1.0], true], ["earn", 1, 0.5, [1.0, 0, 1.0], false], ["earn", -1, 20.0, [1.0, 0, 1.0], false], ["earn", 1, 0.0, null, false], ["earn", 2, 5.0, null, false],
		["net_worth", 1], ["buyback_cost", 1], ["buyback_cost", 2], ["buyback_cost", 99],
		["act", 9, 0, 0], ["act", 1, 1, 2], ["act", 1, 1, 9], ["act", 1, 4, 7], ["move", ["b", 1], [-40.0, 0.9, 10.0]], ["act", 1, 4, 7], ["act", 1, 4, 99],
		["act", 1, 4, 6], ["act", 1, 2, 1], ["act", 1, 2, 2], ["act", 1, 2, 2], ["act", 1, 5, 4], ["act", 1, 5, 1], ["move", ["b", 1], [0.0, 0.9, 0.0]], ["act", 1, 5, 0], ["act", 1, 0, 0],
		["act", 1, 3, 0], ["knocked", 1, 1.0], ["act", 1, 3, 0], ["knocked", 1, 0.0], ["nap", 1, 500.0], ["act", 1, 3, 0], ["wallet", 1, 5000.0],
		["act", 1, 3, 0], ["nap", 1, 999.0], ["act", 1, 3, 0], ["net_worth", 1]]
	return [_session("economy", 54, 3, PEOPLE, ops)]


func _case_towers() -> Array:
	var ops: Array = [["hero", 1, 0], ["hero", 2, 2], ["hero", -4, 1],
		["toy", 1, 0, 0, [-17.0, 0, 5.0], 0, 0], ["toy", 1, 3, 1, [-18.0, 0, 3.5], 0, 0], ["toy", 1, 0, -3, [-15.0, 0, 4.0], 0, 0],
		["move", ["b", 2], [-19.0, 0.9, 6.0]], ["towers_tick", 0.5], ["towers_tick", 0.6], ["towers_tick", 1.0], ["towers_tick", 0.75], ["towers_tick", 0.3],
		["kill_toy", 0, 0, 0, false], ["kill_toy", 0, 0, 0, false], ["kill_toy", 0, 0, 0, false], ["towers_tick", 1.0], ["towers_tick", 1.0], ["towers_tick", 1.0],
		["towers_tick", 0.75], ["towers_tick", 0.3], ["move", ["b", 2], [-29.0, 0.9, 5.0]], ["toy", 1, 1, 2, [-28.0, 0, 5.5], 0, 0], ["toy", 1, 1, 1, [-27.5, 0, 4.0], 0, 0],
		["toy", 1, 1, 1, [-29.5, 0, 3.0], 0, 0], ["kill_tower", 0, 0], ["towers_tick", 1.0], ["towers_tick", 1.0],
		["move", ["b", 2], [-48.0, 0.9, 6.0]], ["move", ["b", -4], [-47.0, 0.9, -6.0]], ["kill_tower", 0, 1], ["kill_tower", 0, 2], ["kill_tower", 0, 3],
		["towers_tick", 1.0], ["towers_tick", 1.0], ["tower_set", 0, 4, "force", ["b", -4]], ["tower_set", 0, 4, "force_t", 999.0], ["towers_tick", 1.0],
		["clock", 150.0], ["damage_tower", ["tw", 1, 0], 300.0, 0, 1], ["damage_tower", ["tw", 1, 0], 300.0, 1, 1], ["damage_tower", ["tw", 1, 1], 300.0, 0, 1],
		["toy", 0, 0, 0, [15.5, 0, 4.0], 0, 0], ["damage_tower", ["tw", 1, 0], 300.0, 0, 1], ["clock", 200.0], ["damage_tower", ["tw", 1, 0], 300.0, 0, 1],
		["recess", true], ["damage_tower", ["tw", 1, 0], 300.0, 0, -1], ["recess", false], ["clock", 200.4], ["damage_tower", ["tw", 1, 0], 2000.0, 0, 1],
		["walls"], ["damage_tower", ["tw", 1, 1], 3000.0, 0, 1], ["walls"],
		["move", ["b", -4], [40.0, 0.9, 40.0]], ["knocked", 2, 0.0], ["nap", 2, 0.0], ["move", ["b", 2], [-33.8, 0.9, 0.0]], ["towers_tick", 1.0], ["towers_tick", 1.0]]
	return [_session("towers", 55, 3, PEOPLE, ops)]


func _case_zones() -> Array:
	var ops: Array = [["hero", 1, 5], ["hero", 2, 6], ["hero", -4, 0], ["move", ["b", 1], [0.0, 0.9, 0.0]], ["move", ["b", 2], [1.0, 0.9, 0.5]],
		["move", ["b", -1], [-1.0, 0.9, 0.3]], ["move", ["b", -4], [8.0, 0.9, -2.0]],
		["turret", 0, [1.0, 0, 1.0], 30.0, 1, 2], ["turret", 0, [2.0, 0, 1.0], 30.0, 1, 2], ["turret", 0, [3.0, 0, 1.0], 30.0, 1, 2],
		["golem", 0, [0.0, 0, -14.0], 700.0, 40.0, 1], ["golem", 1, [5.0, 0, 5.0], 900.0, 40.0, 2],
		["toy", 0, 1, 1, [0.5, 0, -0.5], 0, 0], ["toy", 1, 3, 1, [1.5, 0, 0.0], 0, 0], ["toy", 1, 0, 1, [1.0, 0, 1.2], 0, 0],
		["rally", 0, [0.0, 0, 0.0], 3.0, 0.3, 5.0], ["fort", 0, [6.0, 0, -2.0], 3.0, 1], ["later_tick", 2.0], ["later_tick", 1.5],
		["float", 2, 1.5, 0, 1], ["float", -1, 1.5, 0, 1], ["knocked", -4, 1.0], ["nap", -4, 99.0], ["float", -4, 1.5, 0, 1], ["nap", -4, 0.0],
		["zone", {"pos": [1.0, 0, 0.5], "r": 3.0, "t": 0, "until": 10.0, "dps": 30.0, "by": 1, "slow": 0.6, "kind": "marbles"}],
		["zone", {"pos": [1.0, 0, 0.5], "r": 3.0, "t": 0, "until": 9.0, "dps": 40.0, "by": 1, "kind": "volcano", "toss": true}],
		["zone", {"pos": [0.0, 0, 0.0], "r": 4.0, "t": 1, "until": 8.0, "dps": 20.0, "by": 2, "slow": 0.65, "kind": "suds", "ally_haste": 0.15}],
		["zone", {"pos": [1.5, 0, 0.0], "r": 2.5, "t": 0, "until": 8.0, "dps": 15.0, "by": 1, "slow": 0.45, "kind": "glue", "ground": true}],
		["zones_tick", 0.1], ["zones_tick", 0.25], ["zones_tick", 0.3], ["zones_tick", 0.5], ["zones_tick", 3.0], ["zones_tick", 2.0], ["zones_tick", 3.0]]
	return [_session("zones", 56, 3, PEOPLE, ops)]


func _case_kids() -> Array:
	var ops: Array = [["hero", 1, 0], ["hero", 2, 2], ["hero", -1, 1], ["hero", -2, 3], ["hero", -4, 4], ["hero", -5, 5], ["xp", 2, 900.0],
		["move", ["b", 1], [-17.0, 0.9, 5.0]], ["move", ["b", 2], [-15.0, 0.9, 4.0]], ["move", ["b", -1], [-16.0, 0.9, 6.0]], ["move", ["b", -4], [-14.0, 0.9, 5.0]],
		["move", ["b", -2], [-30.0, 0.9, 2.0]], ["move", ["b", -5], [20.0, 0.9, 0.0]], ["toy", 0, 0, 0, [-14.5, 0, 4.0], 0, 0],
		["clock", 30.0], ["hit_kid", 1, 50.0, 1, 2], ["hit_kid", 1, 50.0, 0, -1], ["hurt_kid", 1, 40.0, 1, 0, 16], ["slap", 2, 1], ["slap", 1, -1],
		["hit_kid", 1, 60.0, 1, -4], ["kid_set", 1, "timeout_t", 40.0], ["hit_kid", 1, 60.0, 1, 2], ["kid_set", 1, "nonap_t", 40.0], ["hit_kid", 1, 900.0, 1, 2],
		["kid_set", 1, "nonap_t", 0.0], ["kid_set", 1, "timeout_t", 0.0], ["nap", 1, 0.0], ["knocked", 1, 0.0], ["kid_set", 1, "streak", 4],
		["move", ["b", 1], [-17.0, 0.9, 5.0]], ["hit_kid", 1, 900.0, 1, -4], ["clock", 32.0],
		["hit_kid", -1, 900.0, 1, 2], ["hit_kid", -4, 200.0, 0, 1], ["hit_kid", -4, 200.0, 0, -1], ["clock", 33.0], ["hit_kid", -4, 900.0, 1, -5],
		["clock", 40.0], ["hit_kid", -2, 900.0, 1, -1], ["hurt_kid", -2, 900.0, 1, 0, 0], ["hit_kid", 2, 900.0, 0, 1], ["kid_set", 1, "streak", 2],
		["see", 0, 1], ["see", 1, 1], ["kids_tick", 0.5], ["move", ["b", 1], [-49.0, 0.9, 11.0]], ["hp", 1, 50.0], ["kid_set", 1, "en", 5.0], ["kids_tick", 0.5],
		["clock", 600.0], ["kids_tick", 0.1], ["move", ["b", 2], [1.0, 0.9, 1.0]], ["vel", ["b", 2], [3.0, 0.0, 1.0]], ["kids_tick", 0.1],
		["recess", true], ["clock", 700.0], ["hit_kid", 2, 9999.0, 0, 1], ["clock", 720.0], ["nap", 2, 0.0], ["kid_set", 2, "streak", 3],
		["hit_kid", 2, 9999.0, 0, -2]]
	return [_session("kids", 57, 3, PEOPLE, ops)]


func _case_aim() -> Array:
	var ops: Array = [["hero", 1, 0], ["hero", 2, 2], ["hero", -1, 4], ["hero", -4, 1], ["xp", 1, 3000.0], ["learn", 1], ["xp", -1, 3000.0], ["learn", -1],
		["move", ["b", 1], [14.0, 0.9, 4.0]], ["move", ["b", 2], [15.5, 0.9, 4.5]], ["move", ["b", -4], [13.0, 0.9, 1.0]], ["move", ["b", -5], [14.0, 3.9, 6.0]],
		["move", ["b", -1], [12.0, 0.9, 4.0]], ["toy", 1, 0, 0, [15.0, 0, 3.5], 0, 0], ["toy", 1, 3, 3, [14.5, 0, 6.0], 0, 0], ["toy", 0, 0, 0, [13.0, 0, 4.0], 0, 0],
		["enemies_in", 0, [14.0, 0.9, 4.0], [1.0, 0, 0.0], 3.0, 180.0], ["enemies_in", 0, [14.0, 0.9, 4.0], [1.0, 0, 0.0], 3.0, 30.0],
		["enemies_in", 0, [14.0, 0.9, 4.0], [0.0, 0, 1.0], 3.0, 50.0], ["enemies_in", 1, [14.0, 0.9, 4.0], [-1.0, 0, 0.0], 2.0, 180.0],
		["target_at_aim", 0, [14.0, 0.9, 4.0], [1.0, 0, 0.0], 1.8, 50.0], ["target_at_aim", 0, [14.0, 0.9, 4.0], [1.0, 0, 0.0], 3.0, 18.0],
		["target_at_aim", 0, [14.0, 0.9, 4.0], [0.6, 0, 0.8], 3.0, 50.0], ["target_at_aim", 1, [14.0, 0.9, 4.0], [-1.0, 0, 0.0], 1.0, 50.0],
		["first_in_line", 0, [12.0, 0.9, 4.0], [1.0, 0, 0.0], 6.0, 0.7, true], ["first_in_line", 0, [12.0, 0.9, 4.0], [1.0, 0, 0.0], 6.0, 0.7, false],
		["toys_near", 1, [14.0, 0, 4.0], 3.0], ["toys_near", 0, [14.0, 0, 4.0], 3.0],
		["input", 1, [1.0, 0, 0.0]], ["walkie_target", 0, 1], ["input", 1, [-1.0, 0, 0.0]], ["walkie_target", 0, 1], ["walkie_target", 1, 2],
		["channel_done", 1, "walkie", [-28.5, 0, 4.6]], ["channel_done", 2, "recall"],
		["sneak", 2, 99.0], ["enemies_in", 0, [10.0, 0.9, 4.0], [1.0, 0, 0.0], 6.0, 180.0], ["sneak", 2, 0.0], ["nap", -4, 99.0], ["knocked", -4, 2.0],
		["enemies_in", 0, [14.0, 0.9, 4.0], [1.0, 0, 0.0], 3.0, 180.0], ["nap", -4, 0.0], ["knocked", -4, 0.0],
		# the heroes in the world: casts whose m.* calls are the real ones now
		["move", ["b", 1], [14.0, 0.9, 4.0]], ["move", ["b", 2], [16.0, 0.9, 4.5]], ["input", 1, [1.0, -0.1, 0.0]], ["cast", 1, 0, null, null],
		["cast", 1, 2, null, null], ["cast", 1, 3, [16.0, 0, 4.0], null], ["input", -1, [1.0, -0.1, 0.0]], ["cast", -1, 0, null, null], ["cast", -1, 1, [15.0, 0, 4.0], null],
		["cast", -1, 2, null, null], ["cast", -1, 3, [16.0, 0, 4.5], null], ["zones_tick", 0.5], ["zones_tick", 0.6], ["later_tick", 1.2],
		["toy", 1, 0, 0, [0.0, 0, 60.0], 0, 0], ["move", ["toy", -1], [1.0, 3.6, 60.0]], ["enemies_in", 0, [0.0, 0.9, 60.0], [1.0, 0, 0.0], 3.0, 180.0],
		["move", ["toy", -1], [40.0, 0.0, 40.0]], ["nap", -5, 0.0], ["knocked", -5, 0.0], ["nap", -4, 0.0], ["knocked", -4, 0.0],
		["move", ["b", -5], [3.4, 0.9, 60.0]], ["enemies_in", 0, [0.0, 0.9, 60.0], [1.0, 0, 0.0], 3.0, 180.0],
		["move", ["b", -5], [1.6, 0.9, 60.0]], ["move", ["b", -4], [0.985, 0.9, 60.174]], ["target_at_aim", 0, [0.0, 0.9, 60.0], [1.0, 0, 0.0], 3.0, 50.0],
		["move", ["b", -4], [40.0, 0.9, 50.0]], ["move", ["b", -5], [3.0, 0.9, 61.3]], ["first_in_line", 0, [0.0, 0.9, 60.0], [1.0, 0, 0.0], 6.0, 0.7, false]]
	return [_session("aim", 58, 3, PEOPLE, ops)]
