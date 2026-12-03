extends RefCounted
## Lunch Wars items: the SNACK SHACK (design doc section 7). 6 slots, bought only in your own yard, sold for
## half. 2-step recipes: a finished item = 2 parts + a recipe fee; buying one uses the parts you own and
## charges only what's missing. Actives go on the slot keys 1-6 (raw keys in lunch_ui.gd, a reliable RPC).
## Static functions: the hero module (lunch_heroes.gd) keeps each kid's slots in its kid dict ("items":
## 6 x {} or {"k": key, "n": stacks, "cd": clock when the active is ready}).

const SLOTS := 6
const SELL_BACK := 0.5
const BANDAID_MAX := 9

## key -> name, fee (the item's own price; a finished item's total adds its parts), parts, stats, active, colour.
## Stat keys: dmg (attack damage), hp, hpreg (HP/s), spd (speed x), en (energy), enreg, cdr (cooldowns -x),
## toys (attack damage vs toys and buildings +x), reach (melee m), range (ranged m), armor (damage taken -x),
## apow (ability damage +x), aspd (attack speed +x).
const ITEMS := {
	"candy": {"name": "CANDY BAR", "fee": 50, "parts": [], "stats": {"dmg": 8.0}, "c": Color(0.85, 0.45, 0.25)},
	"helmet": {"name": "BIKE HELMET", "fee": 60, "parts": [], "stats": {"hp": 70.0}, "c": Color(0.95, 0.35, 0.35)},
	"juice": {"name": "JUICE BOX", "fee": 45, "parts": [], "stats": {"hpreg": 2.5}, "c": Color(1.0, 0.75, 0.3)},
	"sneakers": {"name": "SNEAKERS", "fee": 50, "parts": [], "stats": {"spd": 0.08}, "c": Color(0.95, 0.95, 0.95)},
	"drink": {"name": "ENERGY DRINK", "fee": 45, "parts": [], "stats": {"en": 25.0, "enreg": 1.0}, "c": Color(0.5, 1.0, 0.4)},
	"stopwatch": {"name": "STOPWATCH", "fee": 70, "parts": [], "stats": {"cdr": 0.08}, "c": Color(0.75, 0.8, 0.9)},
	"bat": {"name": "FOAM BAT", "fee": 70, "parts": ["candy", "candy"], "stats": {"dmg": 22.0, "toys": 0.4}, "c": Color(1.0, 0.55, 0.3)},
	"noodle": {"name": "POOL NOODLE", "fee": 60, "parts": ["candy", "sneakers"], "stats": {"dmg": 12.0, "reach": 0.8, "range": 2.0, "spd": 0.08}, "c": Color(0.3, 0.85, 0.95)},
	"squirt": {"name": "SQUIRT GUN", "fee": 75, "parts": ["candy", "drink"], "stats": {"dmg": 12.0, "enreg": 1.0},
		"active": {"name": "SOAK", "cd": 20.0, "tip": "6 m cone: 60 damage, 30% slow for 2 s."}, "c": Color(0.35, 0.6, 1.0)},
	"pads": {"name": "GOALIE PADS", "fee": 90, "parts": ["helmet", "helmet"], "stats": {"hp": 180.0, "armor": 0.12},
		"active": {"name": "BRACE", "cd": 40.0, "tip": "Take 50% less damage for 3 s."}, "c": Color(0.95, 0.6, 0.2)},
	"skates": {"name": "ROLLER SKATES", "fee": 65, "parts": ["sneakers", "juice"], "stats": {"spd": 0.15, "hpreg": 2.5},
		"active": {"name": "ZOOM", "cd": 25.0, "tip": "Dash 6 m along your aim."}, "c": Color(1.0, 0.45, 0.75)},
	"walkie": {"name": "WALKIE-TALKIE", "fee": 60, "parts": ["sneakers", "drink"], "stats": {"spd": 0.08, "en": 25.0},
		"active": {"name": "COMING!", "cd": 60.0, "tip": "3 s channel, then appear next to your team's tower or toy nearest your crosshair."}, "c": Color(0.4, 0.4, 0.45)},
	"firstaid": {"name": "FIRST-AID KIT", "fee": 80, "parts": ["juice", "drink"], "stats": {"hpreg": 2.5, "enreg": 1.5},
		"active": {"name": "PATCH UP", "cd": 30.0, "tip": "Heal the teammate nearest your crosshair (else you) 150 over 5 s."}, "c": Color(0.95, 0.95, 0.95)},
	"glass": {"name": "MAGNIFYING GLASS", "fee": 90, "parts": ["stopwatch", "candy"], "stats": {"apow": 0.2, "cdr": 0.18}, "c": Color(0.6, 0.85, 1.0)},
	"bandaids": {"name": "BAND-AIDS", "fee": 25, "parts": [], "stats": {}, "stack": 3,
		"active": {"name": "BAND-AID", "cd": 2.0, "tip": "Heal 100 over 6 s; a hit from a kid stops it."}, "c": Color(1.0, 0.8, 0.65)},
}
## The shop panel's order: parts, then finished items, then the consumable.
const ORDER := ["candy", "helmet", "juice", "sneakers", "drink", "stopwatch", "bat", "noodle", "squirt", "pads", "skates", "walkie", "firstaid", "glass", "bandaids"]
const STAT_NAMES := {"dmg": "+%d DMG", "hp": "+%d HP", "hpreg": "+%s HP/s", "spd": "+%d%% SPEED", "en": "+%d ENERGY", "enreg": "+%s EN/s",
	"cdr": "-%d%% COOLDOWNS", "toys": "+%d%% VS TOYS", "reach": "+%s m REACH", "range": "+%d m RANGE", "armor": "-%d%% DAMAGE TAKEN", "apow": "+%d%% ABILITIES", "aspd": "+%d%% ATTACK SPEED"}


static func idx(key: String) -> int:
	return ORDER.find(key)


static func total(key: String) -> int:
	var it: Dictionary = ITEMS[key]
	var c := int(it.fee)
	for pk in it.parts:
		c += total(pk)
	return c


## Stat chips for tooltips: ["+22 DMG", "+40% VS TOYS", ...].
static func chips(key: String) -> Array:
	var out: Array = []
	var st: Dictionary = ITEMS[key].stats
	for s in st:
		var v: float = st[s]
		var f: String = STAT_NAMES.get(s, s)
		if s in ["spd", "cdr", "toys", "armor", "apow", "aspd"]:
			out.append(f % int(roundf(v * 100.0)))
		elif s in ["hpreg", "enreg", "reach"]:
			out.append(f % str(snappedf(v, 0.1)))
		else:
			out.append(f % int(v))
	return out


static func stat(d: Dictionary, key: String) -> float:
	var v := 0.0
	for sl in d.items:
		if not (sl as Dictionary).is_empty():
			v += float(ITEMS[sl.k].stats.get(key, 0.0))
	return v


static func count(d: Dictionary) -> int:
	var n := 0
	for sl in d.items:
		if not (sl as Dictionary).is_empty():
			n += 1
	return n


static func has(d: Dictionary, key: String) -> int:
	for i in SLOTS:
		if not (d.items[i] as Dictionary).is_empty() and d.items[i].k == key:
			return i
	return -1


## What buying `key` would cost this kid now, and the slots its owned parts free: [price, [slot indexes]].
static func price(d: Dictionary, key: String) -> Array:
	var it: Dictionary = ITEMS[key]
	if it.parts.is_empty():
		return [int(it.fee), []]
	var used: Array = []
	var cost := int(it.fee)
	for pk in it.parts:
		var found := -1
		for i in SLOTS:
			var sl: Dictionary = d.items[i]
			if not sl.is_empty() and sl.k == pk and not used.has(i):
				found = i
				break
		if found >= 0:
			used.append(found)
		else:
			cost += total(pk)
	return [cost, used]


## "" = bought, else why not. h: the hero module; wallet: the kid's slot dict (has "wallet").
static func buy(h, pid: int, s: Dictionary, key: String) -> String:
	if not ITEMS.has(key):
		return "no such item"
	var d: Dictionary = h.kid(pid)
	var it: Dictionary = ITEMS[key]
	var pr := price(d, key)
	var cost: int = pr[0]
	var used: Array = pr[1]
	if it.has("stack"):
		var j := has(d, key)
		if j >= 0:
			if int(d.items[j].n) + int(it.stack) > BANDAID_MAX:
				return "full stack"
			if float(s.wallet) < cost:
				return "not enough money"
			h.m.pay(s, cost)
			d.items[j].n = int(d.items[j].n) + int(it.stack)
			return ""
	if count(d) - used.size() >= SLOTS:
		return "slots full"
	if float(s.wallet) < cost:
		return "not enough money"
	var hp0: float = h.max_hp(pid)
	h.m.pay(s, cost)
	for i in used:
		d.items[i] = {}
	var slot := -1
	for i in SLOTS:
		if (d.items[i] as Dictionary).is_empty():
			slot = i
			break
	d.items[slot] = {"k": key, "n": int(it.get("stack", 1)), "cd": 0.0}
	# New max HP: the gain is added to your HP too (like levelling).
	h.m.kid_hp[pid] = float(h.m.kid_hp.get(pid, 0.0)) + maxf(0.0, h.max_hp(pid) - hp0)
	return ""


static func sell(h, pid: int, s: Dictionary, slot: int) -> bool:
	var d: Dictionary = h.kid(pid)
	if slot < 0 or slot >= SLOTS or (d.items[slot] as Dictionary).is_empty():
		return false
	var key: String = d.items[slot].k
	var back := floorf(total(key) * SELL_BACK)
	if ITEMS[key].has("stack"):
		back = floorf(total(key) * SELL_BACK * int(d.items[slot].n) / float(ITEMS[key].stack))
	d.items[slot] = {}
	s.wallet = float(s.wallet) + back
	h.m.kid_hp[pid] = minf(float(h.m.kid_hp.get(pid, 0.0)), h.max_hp(pid))
	return true


## Use a slot's active. "" = used, else why not.
static func use(h, p, slot: int) -> String:
	var pid: int = p.peer_id
	var d: Dictionary = h.kid(pid)
	if slot < 0 or slot >= SLOTS or (d.items[slot] as Dictionary).is_empty():
		return "empty"
	var sl: Dictionary = d.items[slot]
	var it: Dictionary = ITEMS[sl.k]
	if not it.has("active"):
		return "no active"
	if h.m._clock < float(sl.cd):
		return "cooldown"
	if p.knocked > 0.0 or h.m.carrying_lunch(p):
		return "busy"
	var m = h.m
	var t: int = m.teams.get(pid, 0)
	var pos: Vector3 = p.global_position
	var fa: Vector3 = h.flat_aim(p)
	match sl.k:
		"squirt":
			for e in m.enemies_in(t, pos, fa, 6.0, 30.0):
				if e.has_meta("is_player"):
					m.hit_kid(e, 60.0, t, pid)
					h.slow(e.peer_id, 0.7, 2.0)
				else:
					m.hit_toy(e.eid, 60.0, t, pid, pos, true)
			m.game.fx("splash", pos + fa * 2.5 + Vector3.UP * 0.6, 1.5)
		"pads":
			d.brace_t = m._clock + 3.0
			m.game.fx("tape", pos + Vector3.UP, 1.2)
		"skates":
			p.apply_central_impulse((fa * 11.0 + Vector3.UP * 1.5) * p.mass)
			m.game.fx("poof", pos, 0.8)
		"walkie":
			var to = m.walkie_target(t, p)
			if to == null:
				return "no target"
			h.channel(pid, "walkie", 3.0, {"to": to})
		"firstaid":
			var q = h.kid_at_aim(p, t, 8.0, 35.0)
			if q == null:
				q = p
			h.heal_over(q.peer_id, 150.0, 5.0)
			m.game.fx("tape", q.global_position + Vector3.UP, 1.0)
		"bandaids":
			h.heal_over(pid, 100.0, 6.0, true)
			sl.n = int(sl.n) - 1
			if int(sl.n) <= 0:
				d.items[slot] = {}
	if not (d.items[slot] as Dictionary).is_empty():
		sl.cd = m._clock + float(it.active.cd)
	return ""


static func tick(_h, _p, _d: Dictionary, _dt: float) -> void:
	pass


## A bot's next buy on its build list (parts first), or "".
const BOT_BUILDS := {
	"kev": ["pads", "skates", "bat", "bandaids"],
	"bri": ["firstaid", "walkie", "pads"],
	"sadie": ["noodle", "bat", "squirt", "skates"],
	"pip": ["bat", "skates", "glass"],
	"finn": ["glass", "squirt", "pads"],
	"bea": ["bat", "walkie", "pads"],
	"bo": ["walkie", "firstaid", "glass"],
	"wes": ["skates", "pads", "glass"],
}


## After its own build, a bot fills its slots from this list (then the rest goes on sends).
const BOT_MORE := ["pads", "skates", "glass", "bat", "firstaid", "squirt", "walkie", "noodle"]


static func bot_next(d: Dictionary, hero_id: String) -> String:
	var build: Array = BOT_BUILDS.get(hero_id, []).duplicate()
	for key in BOT_MORE:
		if not build.has(key) and build.size() < 7:
			build.append(key)
	var free := SLOTS - count(d)
	for key in build:
		if free <= 0 and has(d, key) < 0 and not ITEMS[key].has("stack"):
			# (full: only a finished item whose parts are already in the slots fits)
			var parts_owned := 0
			for pk in ITEMS[key].parts:
				if has(d, pk) >= 0:
					parts_owned += 1
			if parts_owned == 0:
				continue
		if key == "bandaids":
			var j := has(d, "bandaids")
			if j < 0 or int(d.items[j].n) <= 1:
				return key
			continue
		if has(d, key) >= 0:
			continue
		# Parts first (the cheapest missing one), then the finished item.
		for pk in ITEMS[key].parts:
			var need := 0
			for q in ITEMS[key].parts:
				if q == pk:
					need += 1
			var own := 0
			for sl in d.items:
				if not (sl as Dictionary).is_empty() and sl.k == pk:
					own += 1
			if own < need:
				return pk
		return key
	return ""
