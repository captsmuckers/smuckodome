extends RefCounted
## Lunch Wars combat, phase 1 (server side; see docs/designs/lunch_wars_combat.md).
##   - Every kid has ENERGY (100, regenerates) and two abilities on cooldowns besides the slap:
##       Q (rotate, when your hands are free): your toy box's SIGNATURE move;
##       E (use) anywhere that isn't a pad: BELLY FLOP, a ground slam everyone has.
##     Shift + Q / Shift + E spends a skill point to rank that ability up (3 ranks each).
##   - LEVELS 1-5 from XP: toys broken near you, kids you knock out, walls your team tears down.
##     Each level: +12 max HP, +8% slap damage and a skill point. Bots level too.
##   - The SNACK SHACK in each yard: 9 items, 6 slots, paid from your wallet. On its pad Q picks, E buys,
##     Shift+E sells (half back).
##   - Nap (respawn) time grows with level: 5 s + 1.5 s per level above 1 (+3 s in sudden recess).
## The mode calls tick() every server frame and the on_* hooks; it asks bonus_hp / slap_mul / nap_time.

const MAX_LV := 5
const XP_LV := [0, 120, 320, 600, 960]         # XP needed for level 1..5
const HP_PER_LV := 12.0
const DMG_PER_LV := 0.08
const ENERGY := 100.0
const REGEN := 5.0                             # energy per second
const Q_COST := 40.0
const E_COST := 30.0
const SLOTS := 6
const SELL_BACK := 0.5

## Signature moves, by toy box tree. cd / power per rank (1-3).
const SIG := [
	{"name": "SHOULDER BASH", "key": "bash", "cd": [12.0, 10.0, 8.0], "pow": [25.0, 35.0, 45.0],
		"desc": "Dash forward: the first enemy kid gets knocked down, toys in the way get smashed, and so does a wall."},
	{"name": "GROUP HUG", "key": "hug", "cd": [16.0, 14.0, 12.0], "pow": [30.0, 45.0, 60.0],
		"desc": "Heal every teammate and your team's toys around you (4.5 m)."},
	{"name": "SODA GEYSER", "key": "geyser", "cd": [12.0, 10.5, 9.0], "pow": [15.0, 22.0, 30.0],
		"desc": "A fizzy cone (4.5 m) blasts toys and kids away and shorts robots for 2 s."},
	{"name": "GLUE PUDDLE", "key": "glue", "cd": [16.0, 14.0, 12.0], "pow": [6.0, 9.0, 12.0],
		"desc": "A glue puddle 4 m ahead: enemies in it crawl and take damage for 5 s."},
]
const FLOP := {"name": "BELLY FLOP", "cd": [9.0, 8.0, 7.0], "toy": [20.0, 30.0, 40.0], "kid": [10.0, 15.0, 20.0], "r": 2.8,
	"desc": "Slam the ground: toys and kids around you (2.8 m) get hurt and knocked back; walls and towers too."}
const FLOP_BLDG := 0.6      # belly flop vs walls / towers: x its toy damage
const BASH_BLDG := 1.0      # shoulder bash vs the first wall / tower ahead: x its power
const BOT_BLDG := 0.75      # bots' abilities do less to buildings (bots stay weaker than people)

## The SNACK SHACK. cat: 0 weapons (change your slap), 1 gear (you), 2 extras.
const ITEMS := [
	{"key": "noodle", "name": "POOL NOODLE", "cost": 60, "cat": 0, "stat": "+0.7 m slap reach", "c": Color(0.3, 0.85, 0.95)},
	{"key": "bat", "name": "FOAM BAT", "cost": 90, "cat": 0, "stat": "+50% slap damage to toys and walls", "c": Color(1.0, 0.55, 0.3)},
	{"key": "squirt", "name": "SQUIRT GUN", "cost": 120, "cat": 0, "stat": "slaps also squirt an enemy up to 7 m ahead", "c": Color(0.35, 0.6, 1.0)},
	{"key": "gloves", "name": "GLUE GLOVES", "cost": 80, "cat": 0, "stat": "slapped toys and kids are glued for 2 s", "c": Color(0.95, 0.95, 0.6)},
	{"key": "helmet", "name": "BIKE HELMET", "cost": 70, "cat": 1, "stat": "+40 max HP", "c": Color(0.95, 0.35, 0.35)},
	{"key": "juice", "name": "JUICE BOX", "cost": 50, "cat": 1, "stat": "heal 3 HP/s anywhere", "c": Color(1.0, 0.75, 0.3)},
	{"key": "socks", "name": "LUCKY SOCKS", "cost": 50, "cat": 1, "stat": "naps 35% shorter", "c": Color(0.75, 0.5, 1.0)},
	{"key": "drink", "name": "ENERGY DRINK", "cost": 60, "cat": 2, "stat": "+40 max energy, +50% energy regen", "c": Color(0.5, 1.0, 0.4)},
	{"key": "piggy", "name": "PIGGY BANK", "cost": 100, "cat": 2, "stat": "+$2 allowance every 10 s", "c": Color(1.0, 0.6, 0.75)},
]
const CATS := ["WEAPONS", "GEAR", "EXTRAS"]
## What a bot buys, in order, by its toy box tree.
const BOT_BUYS := [["bat", "helmet", "juice", "socks"], ["noodle", "juice", "helmet", "socks"],
	["squirt", "drink", "helmet", "juice"], ["gloves", "noodle", "helmet", "juice"]]

var m          # the mode
var k := {}    # pid -> kid combat state
var puddles: Array = []    # [{pos, t, until, dps, by}]
var stats := {"q": 0, "e": 0, "buys": 0}   # (labs)


func _init(mode) -> void:
	m = mode


func kid(pid: int) -> Dictionary:
	if not k.has(pid):
		k[pid] = {"lv": 1, "xp": 0.0, "en": ENERGY, "cdq": 0.0, "cde": 0.0, "rq": 1, "re": 1, "pts": 0, "items": [], "sel": 0, "pb": 0}
	return k[pid]


func has_item(pid: int, key: String) -> bool:
	return k.has(pid) and (k[pid].items as Array).has(key)


static func item_idx(key: String) -> int:
	for i in ITEMS.size():
		if ITEMS[i].key == key:
			return i
	return -1


func max_energy(pid: int) -> float:
	return ENERGY + (40.0 if has_item(pid, "drink") else 0.0)


func tree_of(pid: int) -> int:
	var s = m._slot_of(pid)
	return maxi(0, int(s.tree)) if s != null else 0


# ------------------------------------------------------------------ hooks the mode asks

func bonus_hp(pid: int) -> float:
	if not k.has(pid):
		return 0.0
	return HP_PER_LV * (int(k[pid].lv) - 1) * (0.5 if pid < 0 else 1.0) + (40.0 if has_item(pid, "helmet") else 0.0)


## Slap damage multiplier against a kind of target ("toy", "bldg", "kid").
func slap_mul(pid: int, what: String) -> float:
	var mul := 1.0 + DMG_PER_LV * (int(kid(pid).lv) - 1)
	if what != "kid" and has_item(pid, "bat"):
		mul *= 1.5
	return mul


func slap_reach(pid: int) -> float:
	return 0.7 if has_item(pid, "noodle") else 0.0


func nap_time(pid: int, base: float) -> float:
	var t := base + 1.5 * (int(kid(pid).lv) - 1)
	if has_item(pid, "socks"):
		t *= 0.65
	return t


func allowance_bonus(pid: int) -> float:
	return 2.0 if has_item(pid, "piggy") else 0.0


# ------------------------------------------------------------------ XP

func give_xp(pid: int, amount: float) -> void:
	var d := kid(pid)
	if int(d.lv) >= MAX_LV:
		return
	d.xp = float(d.xp) + amount
	while int(d.lv) < MAX_LV and float(d.xp) >= XP_LV[int(d.lv)]:
		d.lv = int(d.lv) + 1
		d.pts = int(d.pts) + 1
		var p = m.game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			m.kid_hp[pid] = minf(m._max_hp(pid), float(m.kid_hp.get(pid, 0.0)) + HP_PER_LV)
			m.game.fx("tape", p.global_position + Vector3.UP, 1.4)
		if pid > 0:
			m.game.announce("%s reached LEVEL %d" % [m.pname_of(pid), d.lv])


## XP to every kid of team t within r of pos (the one who did it gets `own` extra).
func share_xp(t: int, pos: Vector3, r: float, amount: float, by := 0, own := 0.0) -> void:
	for p in m.players():
		if m.teams.get(p.peer_id, -1) == t and p.global_position.distance_to(pos) < r:
			give_xp(p.peer_id, amount)
	if by != 0 and own > 0.0:
		give_xp(by, own)


func on_toy_killed(by_team: int, pos: Vector3, d: Dictionary, by_pid: int) -> void:
	if by_team < 0 or by_team > 1:
		return
	var xp := 4.0 * float(d.tier) * (4.0 if d.u.get("boss", false) else 1.0)
	share_xp(by_team, pos, 10.0, xp, by_pid, 4.0)


func on_kid_ko(victim: int, by_team: int, by_pid: int, pos: Vector3) -> void:
	var lv := int(kid(victim).lv)
	share_xp(by_team, pos, 10.0, 15.0 + 5.0 * lv, by_pid, 25.0)


func on_wall(by_team: int, pos: Vector3) -> void:
	share_xp(by_team, pos, 14.0, 25.0)


# ------------------------------------------------------------------ per frame

func tick(dt: float) -> void:
	for p in m.players():
		var pid: int = p.peer_id
		var t: int = m.teams.get(pid, -1)
		if t < 0:
			continue
		var d := kid(pid)
		d.en = minf(max_energy(pid), float(d.en) + REGEN * (1.5 if has_item(pid, "drink") else 1.0) * dt)
		d.cdq = maxf(0.0, float(d.cdq) - dt)
		d.cde = maxf(0.0, float(d.cde) - dt)
		if has_item(pid, "juice") and p.knocked <= 0.0:
			m.kid_hp[pid] = minf(m._max_hp(pid), float(m.kid_hp.get(pid, 0.0)) + 3.0 * dt)
		var b: int = int(m.game.inputs.get(pid, {}).get("b", 0))
		var pressed: int = b & ~int(d.pb)
		d.pb = b
		if pressed == 0 or p.knocked > 0.0 or p.grab_target != null:
			continue
		var shop: bool = m.on_shop(p, t)
		if pressed & 64:
			if b & 16:
				rank_up(pid, "q")
			elif shop:
				d.sel = (int(d.sel) + 1) % ITEMS.size()
			else:
				cast_q(p)
		if pressed & 8:
			if shop:
				if b & 16:
					sell(pid, ITEMS[int(d.sel)].key)
				else:
					buy(pid, ITEMS[int(d.sel)].key)
			elif m.pad_at(p, t).is_empty():
				if b & 16:
					rank_up(pid, "e")
				else:
					cast_e(p)
	_puddles_tick(dt)


func rank_up(pid: int, which: String) -> bool:
	var d := kid(pid)
	var key := "rq" if which == "q" else "re"
	if int(d.pts) <= 0 or int(d[key]) >= 3:
		return false
	d.pts = int(d.pts) - 1
	d[key] = int(d[key]) + 1
	return true


# ------------------------------------------------------------------ abilities

func cast_q(p) -> bool:
	var pid: int = p.peer_id
	var d := kid(pid)
	if float(d.cdq) > 0.0 or float(d.en) < Q_COST:
		return false
	var tree := tree_of(pid)
	var sg: Dictionary = SIG[tree]
	var r: int = int(d.rq) - 1
	d.cdq = float(sg.cd[r])
	stats.q += 1
	d.en = float(d.en) - Q_COST
	var t: int = m.teams.get(pid, 0)
	var pw: float = float(sg.pow[r]) * (1.0 + DMG_PER_LV * (int(d.lv) - 1))
	var pos: Vector3 = p.global_position
	var fwd: Vector3 = Vector3(p.facing.x, 0, p.facing.z).normalized()
	match tree:
		0:   # SHOULDER BASH: dash, then everything in a 3.5 m strip ahead
			p.apply_central_impulse((fwd * 9.0 + Vector3.UP * 1.0) * p.mass)
			var hit_kid := false
			for e in _enemies_in_cone(t, pos, fwd, 4.0, 40.0):
				if e.has_meta("is_player"):
					if hit_kid:
						continue
					hit_kid = true
					m._deal(e, pw, t, pid, pos, {})
					e.knock(1.0)
				else:
					m._deal(e, pw * 1.2, t, pid, pos, {})
			m.hit_buildings(t, pos, fwd, 4.0, 40.0, pw * BASH_BLDG * (BOT_BLDG if pid < 0 else 1.0), 1)
			m.game.fx("poof", pos + fwd * 1.5, 1.2)
		1:   # GROUP HUG
			for q in m.players():
				if m.teams.get(q.peer_id, -1) == t and q.global_position.distance_to(pos) < 4.5:
					m.kid_hp[q.peer_id] = minf(m._max_hp(q.peer_id), float(m.kid_hp.get(q.peer_id, 0.0)) + pw)
			for id in m.toys:
				var o: Dictionary = m.toys[id]
				if o.t == t and is_instance_valid(o.b) and o.b.global_position.distance_to(pos) < 4.5:
					o.hp = minf(o.max, o.hp + pw)
					o.b.state = m._hp_state(o.hp, o.max)
			m.game.fx("tape", pos + Vector3.UP, 2.2)
		2:   # SODA GEYSER
			for e in _enemies_in_cone(t, pos, fwd, 4.5, 70.0):
				var push: Vector3 = e.global_position - pos
				push.y = 0.0
				var mass: float = minf(e.mass, 30.0) if not e.has_meta("is_player") else e.mass
				e.apply_central_impulse((push.normalized() * 6.0 + Vector3.UP * 2.5) * mass)
				m._deal(e, pw, t, pid, pos, {})
				if not e.has_meta("is_player") and m.toys.has(e.eid) and m.toys[e.eid].u.arm == "elec":
					e.set_meta("glued", m._clock + 2.0)
			m.game.fx("splash", pos + fwd * 2.0 + Vector3.UP * 0.6, 1.8)
		3:   # GLUE PUDDLE
			var at := pos + fwd * 4.0
			puddles.append({"pos": Vector3(at.x, 0, at.z), "t": t, "until": m._clock + 5.0, "dps": pw, "by": pid})
			m.game.fx("splat", at, 2.0)
	return true


func cast_e(p) -> bool:
	var pid: int = p.peer_id
	var d := kid(pid)
	if float(d.cde) > 0.0 or float(d.en) < E_COST:
		return false
	var r: int = int(d.re) - 1
	d.cde = float(FLOP.cd[r])
	stats.e += 1
	d.en = float(d.en) - E_COST
	var t: int = m.teams.get(pid, 0)
	var pos: Vector3 = p.global_position
	var lvm := 1.0 + DMG_PER_LV * (int(d.lv) - 1)
	for e in _enemies_in_cone(t, pos, Vector3.FORWARD, float(FLOP.r), 180.0):
		var push: Vector3 = e.global_position - pos
		push.y = 0.0
		if e.has_meta("is_player"):
			e.apply_central_impulse((push.normalized() * 3.0 + Vector3.UP * 2.0) * e.mass)
			m._deal(e, float(FLOP.kid[r]) * lvm, t, pid, pos, {})
			e.knock(0.4)
		else:
			e.apply_central_impulse((push.normalized() * 3.0 + Vector3.UP * 1.5) * minf(e.mass, 30.0))
			m._deal(e, float(FLOP.toy[r]) * lvm, t, pid, pos, {})
	m.hit_buildings(t, pos, Vector3.FORWARD, float(FLOP.r), 180.0, float(FLOP.toy[r]) * lvm * FLOP_BLDG * (BOT_BLDG if pid < 0 else 1.0), 99)
	p.apply_central_impulse(Vector3.UP * 3.0 * p.mass)
	m.game.fx("boom", pos, 1.0)
	return true


## Enemy kids (awake, not in their tent) and enemy toys within r of pos, inside a cone of half-angle deg.
func _enemies_in_cone(t: int, pos: Vector3, fwd: Vector3, r: float, deg: float) -> Array:
	var out: Array = []
	var cosv := cos(deg_to_rad(deg))
	for id in m.toys.keys():
		var o: Dictionary = m.toys[id]
		if o.t == t or not is_instance_valid(o.b):
			continue
		var to: Vector3 = o.b.global_position - pos
		if absf(to.y) > 2.5:
			continue
		to.y = 0.0
		if to.length() < r and (deg >= 180.0 or to.length() < 0.6 or fwd.dot(to.normalized()) >= cosv):
			out.append(o.b)
	for q in m.players():
		if m.teams.get(q.peer_id, -1) != 1 - t or q.knocked > 0.0:
			continue
		var to2: Vector3 = q.global_position - pos
		to2.y = 0.0
		if to2.length() < r and (deg >= 180.0 or to2.length() < 0.6 or fwd.dot(to2.normalized()) >= cosv):
			out.append(q)
	return out


func _puddles_tick(dt: float) -> void:
	for i in range(puddles.size() - 1, -1, -1):
		var pd: Dictionary = puddles[i]
		if m._clock > float(pd.until):
			puddles.remove_at(i)
			continue
		var pos: Vector3 = pd.pos
		var t: int = pd.t
		for id in m.toys.keys():
			var o: Dictionary = m.toys.get(id, {})
			if o.is_empty() or o.t == t or not is_instance_valid(o.b) or not m._near2(o.b.global_position, pos, 2.5):
				continue
			if o.u.has("fly"):
				continue
			o.b.set_meta("glued", m._clock + 0.3)
			m._hurt_toy(id, float(pd.dps) * dt, t, int(pd.by))
		for q in m.players():
			if m.teams.get(q.peer_id, -1) == 1 - t and m._near2(q.global_position, pos, 2.5):
				var hv := Vector3(q.linear_velocity.x, 0, q.linear_velocity.z)
				q.apply_central_force(-hv * 7.0 * q.mass)
				m._hurt_kid(q, float(pd.dps) * 0.5 * dt, t, int(pd.by))


## The slap landed on these (called by the mode): weapon side effects.
func on_slap_hit(pid: int, target) -> void:
	if has_item(pid, "gloves") and is_instance_valid(target):
		target.set_meta("glued", m._clock + 2.0)


## Squirt gun: every slap also squirts the nearest enemy up to 7 m ahead.
func on_slap(p) -> void:
	var pid: int = p.peer_id
	if not has_item(pid, "squirt"):
		return
	var t: int = m.teams.get(pid, 0)
	var best = null
	var bd := 7.0
	var fwd: Vector3 = Vector3(p.facing.x, 0, p.facing.z).normalized()
	for e in _enemies_in_cone(t, p.global_position, fwd, 7.0, 30.0):
		var dd: float = e.global_position.distance_to(p.global_position)
		if dd < bd:
			bd = dd
			best = e
	if best != null:
		m.game.fx("splash", best.global_position + Vector3.UP * 0.5, 0.5)
		var arm: String = "kid" if best.has_meta("is_player") else (m.toys[best.eid].u.arm if m.toys.has(best.eid) else "bldg")
		m._deal(best, 10.0 * float(m.MULT.squirt[arm]), t, pid, p.global_position, {})


# ------------------------------------------------------------------ the shop

## "" = bought, else why not.
func buy(pid: int, key: String) -> String:
	var s = m._slot_of(pid)
	var i := item_idx(key)
	if i < 0:
		return "no such item"
	var d := kid(pid)
	if s == null:
		return "no wallet"
	if (d.items as Array).has(key):
		return "you have it"
	if (d.items as Array).size() >= SLOTS:
		return "slots full"
	var cost: float = ITEMS[i].cost
	if s.wallet < cost:
		return "not enough money"
	m._pay(s, cost)
	(d.items as Array).append(key)
	stats.buys += 1
	if key == "helmet":
		m.kid_hp[pid] = float(m.kid_hp.get(pid, 0.0)) + 40.0
	var p = m.game.players_by_peer.get(pid)
	if p != null:
		m.game.fx("tape", p.global_position + Vector3.UP, 1.0)
	if pid > 0:
		m.game.announce("%s bought a %s" % [m.pname_of(pid), ITEMS[i].name])
	return ""


func sell(pid: int, key: String) -> bool:
	var s = m._slot_of(pid)
	var d := kid(pid)
	if s == null or not (d.items as Array).has(key):
		return false
	(d.items as Array).erase(key)
	s.wallet += ITEMS[item_idx(key)].cost * SELL_BACK
	m.kid_hp[pid] = minf(float(m.kid_hp.get(pid, 0.0)), m._max_hp(pid))
	return true


# ------------------------------------------------------------------ bots

## Buttons a bot presses this frame for its abilities (OR'd into its input). Sometimes slow to react.
func bot_buttons(p, s: Dictionary, br: Dictionary, dt: float) -> int:
	var pid: int = p.peer_id
	var d := kid(pid)
	var b := 0
	# Skill points: alternate, signature first.
	if int(d.pts) > 0:
		rank_up(pid, "q" if int(d.rq) <= int(d.re) else "e")
	br.ab_t = float(br.get("ab_t", randf_range(0.5, 2.0))) - dt
	if br.ab_t > 0.0 or p.knocked > 0.0 or p.grab_target != null:
		return 0
	br.ab_t = randf_range(0.4, 1.0) if s.bot else 0.3
	var t: int = m.teams.get(pid, 0)
	var pos: Vector3 = p.global_position
	var near := _enemies_in_cone(t, pos, Vector3.FORWARD, float(FLOP.r), 180.0)
	var fwd: Vector3 = Vector3(p.facing.x, 0, p.facing.z).normalized()
	# At an enemy wall (the mode's push plan set br.wall): flop it, and bash it with a BLOCKS box.
	var wall: Vector3 = br.get("wall", Vector3.INF)
	if wall != Vector3.INF and br.get("do", "") == "push":
		var wd := Vector2(wall.x - pos.x, wall.z - pos.z).length()
		if float(d.cde) <= 0.0 and float(d.en) >= E_COST and wd < float(FLOP.r) - 0.6:
			cast_e(p)
			return 0
		if tree_of(pid) == 0 and float(d.cdq) <= 0.0 and float(d.en) >= Q_COST and wd < 3.5 and wd > 0.8:
			var to := Vector3(wall.x - pos.x, 0, wall.z - pos.z).normalized()
			if fwd.dot(to) > 0.8:
				cast_q(p)
				return 0
	if float(d.cde) <= 0.0 and float(d.en) >= E_COST and near.size() >= 3 and m.pad_at(p, t).is_empty() and not m.on_shop(p, t):
		cast_e(p)
		return 0
	if float(d.cdq) > 0.0 or float(d.en) < Q_COST:
		return 0
	match tree_of(pid):
		0:
			var ahead := _enemies_in_cone(t, pos, fwd, 4.0, 35.0)
			for e in ahead:
				if e.has_meta("is_player"):
					cast_q(p)
					return 0
			if ahead.size() >= 3:
				cast_q(p)
		1:
			var hurt := 0
			for q in m.players():
				if m.teams.get(q.peer_id, -1) == t and q.global_position.distance_to(pos) < 4.5 and float(m.kid_hp.get(q.peer_id, 0.0)) < m._max_hp(q.peer_id) * 0.6:
					hurt += 1
			for id in m.toys:
				var o: Dictionary = m.toys[id]
				if o.t == t and is_instance_valid(o.b) and o.hp < o.max * 0.6 and o.b.global_position.distance_to(pos) < 4.5:
					hurt += 1
			if hurt >= 3:
				cast_q(p)
		2:
			if _enemies_in_cone(t, pos, fwd, 4.5, 70.0).size() >= 3:
				cast_q(p)
		3:
			if _enemies_in_cone(t, pos + fwd * 4.0, fwd, 2.5, 180.0).size() >= 3:
				cast_q(p)
	return b


## Next item a bot wants, or "" (it also keeps money for its next factory tier).
func bot_wants(s: Dictionary) -> String:
	var d := kid(s.pid)
	if (d.items as Array).size() >= 4:
		return ""
	var save: float = (m.UP_COST[s.tier] - s.funded) * 0.4 if s.tier < 4 else 0.0
	for key in BOT_BUYS[maxi(0, int(s.tree))]:
		if not (d.items as Array).has(key):
			return key if s.wallet >= ITEMS[item_idx(key)].cost + save else ""
	return ""


# ------------------------------------------------------------------ client state

## Per kid, 9 + n bytes: level, xp % to next, energy, max energy, Q cd, E cd (whole s), Q rank | E rank << 4,
## points, shop selection, then item indexes.
func pack(pid: int) -> PackedByteArray:
	var d := kid(pid)
	var lv := int(d.lv)
	var xp_pct := 100
	if lv < MAX_LV:
		xp_pct = clampi(int(100.0 * (float(d.xp) - XP_LV[lv - 1]) / (XP_LV[lv] - XP_LV[lv - 1])), 0, 100)
	var out := PackedByteArray([lv, xp_pct, clampi(int(d.en), 0, 255), int(max_energy(pid)), ceili(float(d.cdq)), ceili(float(d.cde)),
		int(d.rq) | (int(d.re) << 4), int(d.pts), int(d.sel)])
	for key in d.items:
		out.append(item_idx(key))
	return out


## Labs: [casts of Q, casts of E, items bought, average level, highest level].
func summary() -> Array:
	var sum := 0
	var hi := 1
	for pid in k:
		sum += int(k[pid].lv)
		hi = maxi(hi, int(k[pid].lv))
	return [stats.q, stats.e, stats.buys, snappedf(float(sum) / maxi(1, k.size()), 0.1), hi]
