extends RefCounted
## P4-LW-01, area lunch_heroes (cards P4-LW-02..08: LunchHeroData, LunchHeroes.Stats / .Tick / .Cast / .Attack,
## LunchItems.Shop, LunchHeroes.Bots). Runs the REAL scripts/modes/lunch_heroes.gd and lunch_items.gd (a copy where
## `Net.is_bot(` reads the fake mode's bot list: the only autoload they name) against a fake mode that RECORDS every
## call the heroes make on it (ILunchHost on the C# side) and answers with simple, fixed rules the C# test host copies
## exactly (enemies_in = enemy bodies within r in roster order; first_in_line = the nearest enemy ahead within the
## strip; target_at_aim = the nearest enemy within range...). Bodies are plain objects (position, velocity, mass,
## facing, knocked, an impulse / knock log). The global random (crits, bot_cast's shuffle) is seeded per item.
##   data:   HEROES, XP_TOTAL, the constants, hero_idx / playable_idx / ab_of / rank_cap over every hero, slot, level.
##   stats / tick / attack / cast / bots / shop (one per card):  scenarios: a list of ops (set_hero, give_xp, rank, learn_all, tick with inputs, attack / release, cast,
##           run_later, mitigate / heal / slow / haste / shield / heal_over, bot_cast, bot_items, buy / sell / use,
##           channel...) and after every op a snapshot: every kid's state, kid_hp, the bodies, the calls made, stats.

const SRC := "scripts/modes/lunch_heroes.gd"
const DIR := "user://port_export_lunch"


class FakeBody:
	extends RefCounted
	var m = null
	var peer_id := 0
	var eid := 0
	var is_player := false
	var toy := false
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var mass := 60.0
	var facing := Vector3(0, 0, -1)
	var knocked := 0.0
	var grab_target = null
	var slap_anim := 0.0
	var mods := {}
	var button_mask := -1
	func apply_central_impulse(i: Vector3) -> void:
		linear_velocity += i / mass
		m.rec(["impulse", m.ref(self), m.v(i)])
	func knock(secs: float) -> void:
		knocked = maxf(knocked, secs)
		m.rec(["knock", m.ref(self), secs])


class FakeGame:
	extends RefCounted
	var m = null
	var inputs := {}
	var players_by_peer := {}
	func fx(kind: String, pos: Vector3, size := 1.0) -> void:
		m.rec(["fx", kind, m.v(pos), size])


## The mode, as the heroes and items see it. Every call is recorded; answers follow simple fixed rules.
class FakeMode:
	extends RefCounted
	var _clock := 0.0
	var kid_hp := {}
	var teams := {}
	var toys := {}        # eid -> {"t", "b", "u": {"arm"}, "force", "force_t", "re"}
	var nap_until := {}
	var naps := {}
	var carriers := {}
	var bots := {}
	var hit_flags := 0
	var _autopilot := false
	var game = FakeGame.new()
	var bodies: Array = []   # players in roster order, then toys
	var log: Array = []
	var laters: Array = []
	var wrecks := 0
	var bldgs := {}       # eid -> team (buildings: only target_at_aim returns them)
	var walkie_to = null
	var heroes = null
	func _init() -> void:
		game.m = self
	func rec(e: Array) -> void:
		log.append(e)
	func v(x: Vector3) -> Array:
		return [x.x, x.y, x.z]
	func ref(b) -> Array:
		if b == null:
			return []
		return ["b", b.peer_id] if b.is_player else ["t", b.eid]
	func net_is_bot(pid: int) -> bool:
		return bots.has(pid)
	func players() -> Array:
		return bodies.filter(func(b): return b.is_player)
	func team_of_body(b) -> int:
		if b.is_player:
			return int(teams.get(b.peer_id, -1))
		return int(toys[b.eid].t) if toys.has(b.eid) else int(bldgs[b.eid])
	func napping(pid: int) -> bool:
		return naps.has(pid)
	func carrying_lunch(p) -> bool:
		return carriers.has(p.peer_id)
	func carry_mul(_p) -> float:
		return 0.63
	func can_see(_t: int, _q) -> bool:
		return true
	func in_tent(_q) -> bool:
		return false
	func _near2(a: Vector3, b: Vector3, r: float) -> bool:
		return Vector2(a.x - b.x, a.z - b.z).length_squared() < r * r
	## Enemy bodies (kids not napping, then toys) within r of pos (the angle is the real mode's: not here).
	func enemies_in(t: int, pos: Vector3, dir: Vector3, r: float, deg: float) -> Array:
		rec(["enemies_in", t, v(pos), v(dir), r, deg])
		var out: Array = []
		for b in bodies:
			if bldgs.has(b.eid) and not b.is_player:
				continue
			if team_of_body(b) == 1 - t and not (b.is_player and napping(b.peer_id)) and _near2(b.global_position, pos, r):
				out.append(b)
		return out
	## The nearest enemy ahead (0 < along < r, |side| < w); kids only unless toys.
	func first_in_line(t: int, pos: Vector3, dir: Vector3, r: float, w: float, with_toys: bool):
		rec(["first_in_line", t, v(pos), v(dir), r, w, with_toys])
		var best = null
		var ba := r
		for b in bodies:
			if team_of_body(b) != 1 - t or (not b.is_player and not with_toys) or (not b.is_player and bldgs.has(b.eid)):
				continue
			var rel: Vector3 = b.global_position - pos
			rel.y = 0.0
			var along := rel.dot(dir)
			var side := absf(rel.dot(Vector3(-dir.z, 0, dir.x)))
			if along > 0.0 and along < ba and side < w:
				ba = along
				best = b
		return best
	## The nearest enemy within rng.
	func target_at_aim(t: int, pos: Vector3, fa: Vector3, rng: float, deg: float):
		rec(["target_at_aim", t, v(pos), v(fa), rng, deg])
		var best = null
		var bd := rng
		for b in bodies:
			if team_of_body(b) != 1 - t:
				continue
			var d := Vector2(b.global_position.x - pos.x, b.global_position.z - pos.z).length()
			if d <= bd:
				bd = d
				best = b
		return best
	func hit_kid(e, dmg: float, t: int, by: int) -> void:
		rec(["hit_kid", ref(e), dmg, t, by, hit_flags])
		kid_hp[e.peer_id] = maxf(0.0, float(kid_hp.get(e.peer_id, 0.0)) - dmg)
	func hit_toy(eid: int, dmg: float, t: int, by: int, from: Vector3, kb: bool) -> void:
		rec(["hit_toy", eid, dmg, t, by, v(from), kb, hit_flags])
	func hit_building(tgt, dmg: float, t: int, by: int) -> void:
		rec(["hit_building", ref(tgt), dmg, t, by, hit_flags])
	func hit_buildings(t: int, pos: Vector3, dir: Vector3, r: float, deg: float, dmg: float, most: int, by: int) -> void:
		rec(["hit_buildings", t, v(pos), v(dir), r, deg, dmg, most, by, hit_flags])
	func later(secs: float, fn: Callable) -> void:
		rec(["later", secs, hit_flags])
		laters.append([_clock + secs, fn, hit_flags])
	func run_laters(upto: float) -> void:
		var keep: Array = []
		var due: Array = []
		for l in laters:
			if float(l[0]) <= upto:
				due.append(l)
			else:
				keep.append(l)
		laters = keep
		for l in due:
			hit_flags = int(l[2])
			(l[1] as Callable).call()
			hit_flags = 0
	func shot_fx(a: Vector3, b: Vector3, dur: float, kind: String) -> void:
		rec(["shot_fx", v(a), v(b), dur, kind])
	func zone_fx(pos: Vector3, r: float, secs: float, kind: String) -> void:
		rec(["zone_fx", v(pos), r, secs, kind])
	func line_fx(a: Vector3, b: Vector3, w: float, secs: float, kind: String) -> void:
		rec(["line_fx", v(a), v(b), w, secs, kind])
	func sfx(ev: String, pos: Vector3, size: float, pitch: float, t: int, pid: int) -> void:
		rec(["sfx", ev, v(pos), size, pitch, t, pid])
	func stun_toy(eid: int, secs: float) -> void:
		rec(["stun_toy", eid, secs])
	func float_kid(q, secs: float, t: int, pid: int) -> void:
		rec(["float_kid", ref(q), secs, t, pid])
	func fort(t: int, spot: Vector3, secs: float, pid: int) -> void:
		rec(["fort", t, v(spot), secs, pid])
	func turret(t: int, spot: Vector3, dmg: float, pid: int, most: int) -> void:
		rec(["turret", t, v(spot), dmg, pid, most])
	func rally(t: int, pos: Vector3, r: float, add: float, secs: float) -> void:
		rec(["rally", t, v(pos), r, add, secs])
	func golem(t: int, pos: Vector3, hp: float, secs: float, pid: int) -> void:
		rec(["golem", t, v(pos), hp, secs, pid])
	func add_zone(z: Dictionary) -> void:
		var o := {}
		for k in z:
			o[k] = v(z[k]) if z[k] is Vector3 else z[k]
		rec(["add_zone", o])
	func heal_toys(t: int, pos: Vector3, r: float, amt: float) -> void:
		rec(["heal_toys", t, v(pos), r, amt])
	func toys_near(t: int, pos: Vector3, r: float) -> int:
		var n := 0
		for b in bodies:
			if not b.is_player and toys.has(b.eid) and int(toys[b.eid].t) == t and _near2(b.global_position, pos, r):
				n += 1
		rec(["toys_near", t, v(pos), r, n])
		return n
	func wrecks_near(pos: Vector3, r: float) -> int:
		rec(["wrecks_near", v(pos), r, wrecks])
		return wrecks
	func respawn(p, at: Vector3) -> void:
		p.global_position = at
		rec(["respawn", ref(p), v(at)])
	func pet_heel(pid: int) -> void:
		rec(["pet_heel", pid])
	func pet_fetch(pid: int, tg, spot: Vector3, dmg: float) -> String:
		rec(["pet_fetch", pid, ref(tg), v(spot), dmg])
		return ""
	func pet_treat(pid: int, heal: float, bite: float) -> String:
		rec(["pet_treat", pid, heal, bite])
		return ""
	func pet_raise(pid: int, n: int, pos: Vector3) -> String:
		rec(["pet_raise", pid, n, v(pos)])
		return ""
	func pet_ult(pid: int, secs: float, dogs: int, tg) -> String:
		rec(["pet_ult", pid, secs, dogs, ref(tg)])
		return ""
	func pet_card(pid: int) -> Array:
		rec(["pet_card", pid])
		return [40, 0]
	func on_cast(pid: int, slot: int) -> void:
		rec(["on_cast", pid, slot])
	func channel_done(p, c: Dictionary) -> void:
		rec(["channel_done", ref(p), str(c.kind)])
	func pay(s: Dictionary, cost: float) -> void:
		s.wallet = float(s.wallet) - cost
		rec(["pay", cost])
	func walkie_target(t: int, p):
		rec(["walkie_target", t, ref(p)])
		return walkie_to


var heroes_scr = null
var items_scr = null


func run(w) -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	var isrc := FileAccess.get_file_as_string("res://scripts/modes/lunch_items.gd")
	var hsrc := FileAccess.get_file_as_string("res://scripts/modes/lunch_heroes.gd")
	if not "Net.is_bot(" in hsrc or "Net." in hsrc.replace("Net.is_bot(", "") or "Net." in isrc:
		printerr("lunch_heroes: lunch_heroes.gd / lunch_items.gd name Net beyond Net.is_bot: extend the exporter")
		w.failed = true
		return
	var f := FileAccess.open(DIR.path_join("lunch_items.gd"), FileAccess.WRITE)
	f.store_string(isrc)
	f.close()
	f = FileAccess.open(DIR.path_join("lunch_heroes.gd"), FileAccess.WRITE)
	f.store_string(hsrc.replace("Net.is_bot(", "m.net_is_bot(").replace("res://scripts/modes/lunch_items.gd", DIR.path_join("lunch_items.gd")))
	f.close()
	heroes_scr = load(DIR.path_join("lunch_heroes.gd"))
	items_scr = load(DIR.path_join("lunch_items.gd"))
	if heroes_scr == null or items_scr == null:
		printerr("lunch_heroes: the copies did not compile")
		w.failed = true
		return
	w.write_case("data", SRC, _data())
	var sc := _scenarios()
	for case_name in ["stats", "tick", "attack", "cast", "bots", "shop"]:
		w.write_case(case_name, SRC, sc.filter(func(x): return x.case == case_name).map(func(x): return x.item))
	heroes_scr = null
	items_scr = null


func _data() -> Array:
	var H = heroes_scr
	var items: Array = []
	var heroes: Array = []
	for h in H.HEROES:
		var o := {}
		for k in h:
			if h[k] is Color:
				o[k] = [h[k].r, h[k].g, h[k].b, h[k].a]
			else:
				o[k] = h[k]
		heroes.append(o)
	items.append({"id": "tables", "in": {}, "out": {"HEROES": heroes, "XP_TOTAL": H.XP_TOTAL, "SLOTS": H.SLOTS, "PLAYABLE": H.PLAYABLE,
		"ROLE_ORDER": H.ROLE_ORDER, "ATTACK_SFX": H.ATTACK_SFX, "MAX_LV": H.MAX_LV, "ENERGY": H.ENERGY, "ENERGY_LV": H.ENERGY_LV,
		"REGEN_HP": H.REGEN_HP, "BOT_DMG": H.BOT_DMG, "BOT_BLDG": H.BOT_BLDG, "ABIL_BLDG": H.ABIL_BLDG, "SLAP_BLDG": H.SLAP_BLDG,
		"WIND_MELEE": H.WIND_MELEE, "WIND_RANGED": H.WIND_RANGED, "LUNGE": H.LUNGE, "CRIT_MUL": H.CRIT_MUL, "TAUNT_T": H.TAUNT_T,
		"CARRY_SPEED": H.CARRY_SPEED, "CARRY_RECESS": H.CARRY_RECESS}})
	var ids: Array = []
	for id in ["kev", "bri", "sadie", "pip", "finn", "bea", "bo", "wes", "", "nobody", "KEV"]:
		ids.append([id, H.hero_idx(id)])
	items.append({"id": "idx", "in": {}, "out": {"hero_idx": ids, "playable_idx": H.playable_idx()}})
	var caps: Array = []
	for h in H.HEROES:
		for slot in 4:
			for lv in range(0, 17):
				caps.append([h.id, slot, lv, H.rank_cap(h, slot, lv)])
	items.append({"id": "rank_cap", "in": {}, "out": caps})
	return items


# ------------------------------------------------------------------ scenarios

func _world(spec: Array, seed_v: int):
	var mm := FakeMode.new()
	var h = heroes_scr.new(mm)
	mm.heroes = h
	for s in spec:   # [kind, id, team, x, z]
		var b := FakeBody.new()
		b.m = mm
		b.global_position = Vector3(float(s[3]), 0.9, float(s[4]))
		if s[0] == "bldg":
			b.eid = int(s[1])
			mm.bldgs[b.eid] = int(s[2])
		elif s[0] == "kid":
			b.is_player = true
			b.set_meta("is_player", true)
			b.peer_id = int(s[1])
			mm.teams[b.peer_id] = int(s[2])
			mm.game.players_by_peer[b.peer_id] = b
		else:
			b.toy = true
			b.set_meta("toy", true)
			b.eid = int(s[1])
			b.mass = 20.0
			mm.toys[b.eid] = {"t": int(s[2]), "b": b, "u": {"arm": str(s[5]) if s.size() > 5 else ""}, "force": null, "force_t": 0.0, "re": 1.0}
		mm.bodies.append(b)
	seed(seed_v)
	return [mm, h]


static func _jv(x):
	if x is Vector3:
		return [x.x, x.y, x.z]
	if x is Vector2:
		return [x.x, x.y]
	if x is Array:
		return x.map(func(y): return _jv(y))
	if x is Dictionary:
		var o := {}
		for k in x:
			o[str(k)] = _jv(x[k])
		return o
	if x is Object:
		return null
	return x


func _snap(mm, h) -> Dictionary:
	var kids := {}
	for pid in h.k:
		var d: Dictionary = h.k[pid]
		var o := {}
		for key in d:
			var val = d[key]
			if key == "wind_tgt":
				var b = instance_from_id(int(val)) if int(val) != 0 else null
				o[key] = mm.ref(b)
			elif key == "last_tgt":
				o[key] = mm.ref(val) if val != null and is_instance_valid(val) else []
			else:
				o[key] = _jv(val)
		kids[str(pid)] = o
	var bodies: Array = []
	for b in mm.bodies:
		bodies.append({"ref": mm.ref(b), "pos": mm.v(b.global_position), "vel": mm.v(b.linear_velocity), "facing": mm.v(b.facing),
			"knocked": b.knocked, "slap_anim": b.slap_anim, "mods": _jv(b.mods), "button_mask": b.button_mask})
	var hp := {}
	for pid in mm.kid_hp:
		hp[str(pid)] = mm.kid_hp[pid]
	var toys := {}
	for eid in mm.toys:
		var tt: Dictionary = mm.toys[eid]
		toys[str(eid)] = {"force": mm.ref(tt.force), "force_t": tt.force_t, "re": tt.re}
	var o := {"kids": kids, "kid_hp": hp, "bodies": bodies, "toys": toys, "log": mm.log.duplicate(true), "stats": _jv(h.stats), "flags": mm.hit_flags,
		"inputs": _jv(mm.game.inputs)}
	mm.log.clear()
	return o


## One op (see the C# replay in LunchHeroesTests). Returns the op's own result (or null).
func _op(mm, h, op: Array):
	var P = func(pid): return mm.game.players_by_peer[pid]
	match str(op[0]):
		"clock":
			mm._clock = float(op[1])
		"hero":
			h.set_hero(int(op[1]), int(op[2]))
		"xp":
			h.give_xp(int(op[1]), float(op[2]))
		"rank":
			return h.rank_up(int(op[1]), int(op[2]))
		"learn":
			h.bot_learn(int(op[1]))
		"input":   # pid, b, aim [x,y,z] or null, origin or null
			var inp := {"b": int(op[2])}
			if op[3] != null:
				inp["a"] = Vector3(op[3][0], op[3][1], op[3][2])
			if op[4] != null:
				inp["o"] = Vector3(op[4][0], op[4][1], op[4][2])
			mm.game.inputs[int(op[1])] = inp
		"tick":
			mm._clock += float(op[1])
			h.tick(float(op[1]))
			mm.run_laters(mm._clock)
		"later":
			mm._clock += float(op[1])
			mm.run_laters(mm._clock)
		"attack":
			h.attack(P.call(int(op[1])), P.call(int(op[2])) if op[2] != null else null)
		"release":
			h._release(P.call(int(op[1])))
		"cast":   # pid, slot, spot or null, target pid or null
			var spot := Vector3.INF if op[3] == null else Vector3(op[3][0], op[3][1], op[3][2])
			return h.cast(P.call(int(op[1])), int(op[2]), spot, P.call(int(op[4])) if op[4] != null else null)
		"mitigate":
			return h.mitigate(int(op[1]), float(op[2]), int(op[3]))
		"heal":
			h.heal(int(op[1]), float(op[2]))
		"hp":
			mm.kid_hp[int(op[1])] = float(op[2])
		"slow":
			h.slow(int(op[1]), float(op[2]), float(op[3]))
		"haste":
			h.haste(int(op[1]), float(op[2]), float(op[3]))
		"shield":
			h.shield(int(op[1]), float(op[2]), float(op[3]))
		"hot":
			h.heal_over(int(op[1]), float(op[2]), float(op[3]), bool(op[4]))
		"query":   # every stat the mode asks
			var pid := int(op[1])
			return {"max_hp": h.max_hp(pid), "max_energy": h.max_energy(pid), "attack_dmg": h.attack_dmg(pid), "attack_range": h.attack_range(pid),
				"ability_mul": h.ability_mul(pid), "sugar": h.sugar(pid), "cd_mul": h.cd_mul(pid), "speed": h.speed(pid), "timed_out": h.timed_out(pid),
				"taunter": mm.ref(h.taunter(pid)), "sneaking": h.sneaking(pid), "nonap": h.nonap(pid), "points": h.points(pid), "catchup": h.catchup(pid),
				"xp_pct": h.xp_pct(pid), "can_rank": [h.can_rank(pid, 0), h.can_rank(pid, 1), h.can_rank(pid, 2), h.can_rank(pid, 3)],
				"aim": mm.v(h.aim_of(P.call(pid))), "flat_aim": mm.v(h.flat_aim(P.call(pid))), "spot8": mm.v(h.ground_spot(P.call(pid), 8.0))}
		"kid_at_aim":
			return mm.ref(h.kid_at_aim(P.call(int(op[1])), int(op[2]), float(op[3]), float(op[4]), bool(op[5])))
		"buff":   # pid, key, until
			h.kid(int(op[1])).buffs[str(op[2])] = float(op[3])
		"set":   # pid, key, value: a kid field
			h.kid(int(op[1]))[str(op[2])] = op[3]
		"knocked":
			P.call(int(op[1])).knocked = float(op[2])
		"move":
			P.call(int(op[1])).global_position = Vector3(op[2][0], op[2][1], op[2][2])
		"vel":
			P.call(int(op[1])).linear_velocity = Vector3(op[2][0], op[2][1], op[2][2])
		"nap":
			mm.naps[int(op[1])] = true
		"bot_cast":
			var br := {"sieging": bool(op[3])}
			h.bot_cast(P.call(int(op[1])), (P.call(int(op[2])) if int(op[2]) > -1000 else _toy(mm, -int(op[2]) - 1000)) if op[2] != null else null, br)
		"bot_items":
			var br2 := {"do": str(op[3]), "healing": bool(op[4])}
			h.bot_items(P.call(int(op[1])), P.call(int(op[2])) if op[2] != null else null, br2)
		"buy":   # pid, wallet, key
			var s := {"wallet": float(op[2]), "pid": int(op[1])}
			var why: String = items_scr.buy(h, int(op[1]), s, str(op[3]))
			return [why, s.wallet]
		"sell":
			var s2 := {"wallet": float(op[2]), "pid": int(op[1])}
			var ok: bool = items_scr.sell(h, int(op[1]), s2, int(op[3]))
			return [ok, s2.wallet]
		"use":
			return items_scr.use(h, P.call(int(op[1])), int(op[2]), null)
		"walkie_to":
			mm.walkie_to = Vector3(op[1][0], op[1][1], op[1][2]) if op[1] != null else null
		"channel":
			h.channel(int(op[1]), str(op[2]), float(op[3]), {})
		"carry":
			mm.carriers[int(op[1])] = true
		"wrecks":
			mm.wrecks = int(op[1])
		"bot":
			mm.bots[int(op[1])] = true
	return null


func _toy(mm, eid: int):
	return mm.toys[eid].b


func _scenario(name: String, spec: Array, seed_v: int, ops: Array) -> Dictionary:
	var w = _world(spec, seed_v)
	var mm = w[0]
	var h = w[1]
	var steps: Array = []
	for op in ops:
		var res = _op(mm, h, op)
		var s := _snap(mm, h)
		s["res"] = _jv(res) if not (res is Object) else null
		steps.append(s)
	# (RefCounted cycles: break them, or every scenario leaks)
	mm.laters.clear()
	mm.game.m = null
	mm.game.players_by_peer.clear()
	for b in mm.bodies:
		b.m = null
		b.grab_target = null
	mm.bodies.clear()
	mm.toys.clear()
	mm.heroes = null
	h.k.clear()
	h.m = null
	return {"id": name, "in": {"spec": spec, "seed": seed_v, "ops": ops}, "out": steps}


## Everyone at full level with every rank (the bots' way), standing in a fight.
static func _maxed(pid: int, hi: int) -> Array:
	var o: Array = [["hero", pid, hi], ["xp", pid, 99999.0]]
	for i in 5:
		o.append(["learn", pid])
	return o


func _scenarios() -> Array:
	var out: Array = []
	var fight := [["kid", 1, 0, 0.0, 0.0], ["kid", 2, 0, 1.5, 1.0], ["kid", -1, 1, 2.0, -3.0], ["kid", 3, 1, -1.0, -5.0],
		["toy", 501, 1, 0.5, -2.0, "elec"], ["toy", 502, 1, 3.5, -2.5], ["toy", 601, 0, -1.0, 1.0]]
	# 1. levels, ranks, stats
	out.append({"case": "stats", "item": _scenario("levels", fight, 11, [["hero", 1, 0], ["hero", -1, 2], ["query", 1], ["xp", 1, 80.0], ["xp", 1, 20.0], ["query", 1],
		["rank", 1, 0], ["rank", 1, 3], ["rank", 1, 1], ["xp", 1, 600.0], ["query", 1], ["rank", 1, 0], ["rank", 1, 0], ["rank", 1, 3],
		["xp", -1, 3000.0], ["query", -1], ["hero", 2, 7], ["xp", 2, 100.0], ["query", 2], ["clock", 5.0], ["buff", 1, "sugar", 20.0],
		["query", 1], ["xp", 1, 99999.0], ["query", 1], ["learn", 1], ["query", 1]])})
	# 2. statuses: slows / hastes / shields / heals / mitigation / taunt / timeout
	out.append({"case": "stats", "item": _scenario("statuses", fight, 12, [["hero", 1, 0], ["hero", 2, 1], ["hero", -1, 2], ["hero", 3, 3], ["clock", 1.0],
		["slow", 1, 0.7, 2.0], ["slow", 1, 0.8, 5.0], ["slow", 1, 0.7, 4.0], ["slow", 1, 0.5, 1.0], ["query", 1], ["haste", 1, 0.3, 2.0],
		["haste", 1, 0.1, 5.0], ["query", 1], ["shield", 1, 50.0, 3.0], ["shield", 1, 30.0, 1.0], ["mitigate", 1, 80.0, -1],
		["set", 1, "tape_t", 10.0], ["shield", 1, 40.0, 3.0], ["mitigate", 1, 20.0, 3], ["hot", 1, 60.0, 3.0, true], ["hot", 1, 30.0, 2.0, false],
		["mitigate", 1, 10.0, 0], ["mitigate", 1, 10.0, -1], ["set", 1, "brace_t", 9.0], ["mitigate", 1, 40.0, 0], ["set", 1, "timeout_t", 1.5],
		["mitigate", 1, 40.0, 0], ["query", 1], ["clock", 2.0], ["heal", 1, 30.0], ["set", 1, "sour_t", 5.0], ["heal", 1, 30.0],
		["set", 3, "taunt_t", 4.0], ["set", 3, "taunt_by", 1], ["query", 3], ["nap", 1], ["query", 3]])})
	# 3. the per-frame tick: regen, hots, speed mods, button mask, inputs (attack, cast on release, learn with Ctrl), stuns
	var t3: Array = _maxed(1, 3) + _maxed(-1, 1) + _maxed(3, 0) + [["clock", 1.0], ["set", 1, "en", 10.0], ["input", 1, 0, [0, -0.2, -1], null],
		["tick", 0.1], ["input", 1, 4, [0, -0.2, -1], null], ["tick", 0.1], ["tick", 0.1], ["tick", 0.5], ["input", 1, 64, [0.3, -0.3, -1], [0, 1.5, 0]],
		["tick", 0.1], ["input", 1, 0, [0.3, -0.3, -1], [0, 1.5, 0]], ["tick", 0.1], ["set", 1, "en", 100.0], ["input", 1, 8, [0, -0.1, -1], null],
		["tick", 0.1], ["input", 1, 0, null, null], ["tick", 0.1], ["knocked", 1, 1.0], ["input", 1, 128, null, null], ["tick", 0.1],
		["input", 1, 0, null, null], ["knocked", 1, 0.0], ["tick", 0.1], ["input", 1, 384, null, null], ["tick", 0.1],
		["set", 3, "taunt_t", 9.0], ["set", 3, "taunt_by", 1], ["move", 3, [0.5, 0.9, -1.0]], ["input", 3, 64, [0, 0, -1], null], ["tick", 0.2],
		["tick", 1.2], ["hp", -1, 50.0], ["set", -1, "en", 10.0], ["buff", -1, "lemon", 30.0], ["tick", 1.0], ["carry", 1], ["tick", 0.1]]
	out.append({"case": "tick", "item": _scenario("tick", fight, 13, t3)})
	# 4. attacks: melee / ranged, wind-up and release, crits (items), BIG ROCK, next-hit bonus, sneak, pop, cleave, thorns, buildings
	var t4: Array = _maxed(1, 0) + _maxed(2, 2) + _maxed(-1, 3) + _maxed(3, 4) + [["clock", 1.0], ["input", 1, 0, [0.2, -0.1, -1], null],
		["attack", 1, null], ["release", 1], ["later", 0.5], ["input", 2, 0, [0.4, -0.1, -1], null]]
	for i in 6:
		t4 += [["attack", 2, null], ["release", 2], ["later", 1.0]]
	t4 += [["move", -1, [0.5, 0.9, -1.2]], ["set", 1, "next", 40.0], ["set", 1, "next_t", 99.0], ["set", 1, "next_kb", true], ["attack", 1, null], ["release", 1],
		["set", 1, "sneak_t", 99.0], ["attack", 1, null], ["release", 1], ["set", 1, "pop_t", 99.0], ["attack", 1, -1], ["release", 1],
		["buy", 1, 9999.0, "bat"], ["buy", 1, 9999.0, "glass"], ["buy", 1, 9999.0, "sour"], ["buy", -1, 9999.0, "backpack"], ["attack", 1, null], ["release", 1],
		["move", 1, [20.0, 0.9, 20.0]], ["attack", 1, null], ["release", 1], ["later", 1.0]]
	out.append({"case": "attack", "item": _scenario("attacks", fight + [["bldg", 901, 1, 20.5, 20.8]], 14, t4)})
	# 5. every hero's four casts (and the refusals), a rank each, in a fight
	for hi in 8:
		var ops: Array = _maxed(1, hi) + _maxed(2, (hi + 1) % 8) + _maxed(-1, (hi + 2) % 8) + _maxed(3, (hi + 3) % 8) + [["clock", 1.0],
			["input", 1, 0, [0.1, -0.25, -1], [0, 1.6, 0]], ["wrecks", 2]]
		for slot in 4:
			ops += [["set", 1, "en", 100.0], ["cast", 1, slot, null, null], ["later", 0.5], ["later", 1.5]]
		# again in a crowd: an enemy kid 1.8 m ahead, a teammate hurt next to you, every cooldown over
		ops += [["clock", 120.0], ["move", -1, [0.8, 0.9, -1.6]], ["move", 2, [-0.8, 0.9, 0.4]], ["hp", 2, 60.0], ["hp", 1, 100.0]]
		for slot in 4:
			ops += [["set", 1, "en", 100.0], ["cast", 1, slot, null, null], ["later", 0.5], ["later", 1.5]]
		ops += [["clock", 160.0], ["set", 1, "en", 100.0], ["cast", 1, 2, [-0.8, 0.0, 0.4], null], ["later", 0.5], ["later", 1.5]]
		ops += [["move", -1, [2.0, 0.9, -3.0]], ["move", 2, [1.5, 0.9, 1.0]]]
		ops += [["cast", 1, 0, null, null], ["clock", 200.0], ["set", 1, "en", 0.0], ["cast", 1, 1, null, null], ["set", 1, "en", 100.0],
			["knocked", 1, 1.0], ["cast", 1, 2, null, null], ["knocked", 1, 0.0], ["cast", 1, 2, [3.0, 0.0, -4.0], 3], ["later", 2.0],
			["cast", 1, 3, [30.0, 0.0, 0.0], -1], ["later", 2.0]]
		out.append({"case": "cast", "item": _scenario("casts %d" % hi, fight, 20 + hi, ops)})
	# 6. the bots: what they cast in a fight, their items
	for hi in 8:
		var ops2: Array = _maxed(-1, hi) + _maxed(1, (hi + 4) % 8) + _maxed(3, (hi + 1) % 8) + _maxed(2, (hi + 5) % 8) + [["clock", 1.0], ["bot", -1],
			["buy", -1, 9999.0, "bandaids"], ["buy", -1, 9999.0, "squirt"], ["buy", -1, 9999.0, "skates"], ["buy", -1, 9999.0, "firstaid"],
			["buy", -1, 9999.0, "pads"], ["buy", -1, 9999.0, "timeout"]]
		for j in 6:
			ops2 += [["bot_cast", -1, 1 if j % 2 == 0 else 3, j == 4], ["later", 1.0], ["clock", 1.0 + 30.0 * (j + 1)]]
		ops2 += [["set", -1, "en", 100.0], ["bot_cast", -1, null, true], ["move", 1, [1.0, 0.9, 1.5]], ["bot_cast", -1, 1, false]]
		for hp in [1.0, 0.5, 0.3, 0.2]:
			ops2 += [["set", -1, "hots", []], ["hp", -1, hp * 250.0], ["clock", 300.0 + hp * 100.0], ["bot_items", -1, 1, "fight", false]]
		ops2 += [["bot_items", -1, null, "", true], ["bot_items", -1, 1, "", true]]
		ops2 += [["clock", 600.0], ["set", -1, "en", 100.0], ["move", 1, [2.3, 0.9, -2.0]], ["bot_cast", -1, 1, false], ["later", 1.0]]
		out.append({"case": "bots", "item": _scenario("bots %d" % hi, fight, 40 + hi, ops2)})
	# 7. the shop: buy (parts, stacks, slots full, money), sell back, actives (use) and their cooldowns, walkie channels
	var t7: Array = [["hero", 1, 0], ["hero", -1, 1], ["clock", 1.0], ["buy", 1, 10.0, "bat"], ["buy", 1, 999.0, "nope"]]
	for key in ["candy", "bat", "bandaids", "bandaids", "bandaids", "bandaids", "skates", "pads", "squirt", "timeout", "walkie", "firstaid", "backpack"]:
		t7.append(["buy", 1, 2000.0, key])
	t7 += [["query", 1], ["sell", 1, 0.0, 0], ["sell", 1, 0.0, 9], ["sell", 1, 0.0, 2], ["sell", 1, 0.0, 1], ["input", 1, 0, [0, 0, -1], null]]
	for slot in 6:
		t7 += [["use", 1, slot], ["use", 1, slot]]
	t7 += [["walkie_to", [40.0, 0.0, 0.0]], ["buy", 1, 3000.0, "walkie"], ["clock", 100.0]]
	for slot in 6:
		t7.append(["use", 1, slot])
	t7 += [["tick", 1.0], ["tick", 1.0], ["tick", 1.5], ["channel", 1, "recall", 3.0], ["tick", 1.2], ["vel", 1, [3.0, 0.0, 0.0]], ["tick", 0.1],
		["vel", 1, [0.0, 0.0, 0.0]], ["channel", 1, "recall", 3.0], ["tick", 1.0], ["mitigate", 1, 5.0, 3], ["tick", 0.1]]
	out.append({"case": "shop", "item": _scenario("shop", fight, 60, t7)})
	return out
