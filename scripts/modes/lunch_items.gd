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
	"bat": {"name": "FOAM BAT", "fee": 70, "parts": ["candy", "candy"], "stats": {"dmg": 22.0, "toys": 0.4, "cleave": 0.35}, "c": Color(1.0, 0.55, 0.3)},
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
	# Round 5 (build choices, League / Dota): crits, anti-heal, a stasis active, thorns.
	"penny": {"name": "LUCKY PENNY", "fee": 75, "parts": ["sneakers", "sneakers"], "stats": {"crit": 0.3, "aspd": 0.15, "spd": 0.05}, "c": Color(0.95, 0.7, 0.3)},
	"sour": {"name": "SOUR WARHEADS", "fee": 60, "parts": ["candy", "juice"], "stats": {"dmg": 15.0, "sour": 1.0}, "c": Color(0.7, 0.95, 0.3)},
	"timeout": {"name": "TIME-OUT CARD", "fee": 90, "parts": ["helmet", "stopwatch"], "stats": {"hp": 100.0, "cdr": 0.1},
		"active": {"name": "TIME OUT", "cd": 75.0, "tip": "1.5 s frozen in place: nothing can hurt you, you can't act."}, "c": Color(0.95, 0.85, 0.35)},
	"backpack": {"name": "SPIKY BACKPACK", "fee": 70, "parts": ["helmet", "juice"], "stats": {"hp": 150.0, "thorns": 0.25}, "c": Color(0.55, 0.45, 0.85)},
	"bandaids": {"name": "BAND-AIDS", "fee": 25, "parts": [], "stats": {}, "stack": 3,
		"active": {"name": "BAND-AID", "cd": 2.0, "tip": "Heal 100 over 6 s; a hit from a kid stops it."}, "c": Color(1.0, 0.8, 0.65)},
}
## The shop panel's order: parts, then finished items, then the consumable.
const ORDER := ["candy", "helmet", "juice", "sneakers", "drink", "stopwatch", "bandaids", "bat", "noodle", "squirt", "pads", "skates", "walkie",
	"firstaid", "glass", "penny", "sour", "timeout", "backpack"]
## The shop panel's rows (lunch_ui.gd): parts + the consumable, then the finished items 6 a row.
const SHOP_ROWS := [7, 6, 6]
const STAT_NAMES := {"dmg": "+%d DMG", "hp": "+%d HP", "hpreg": "+%s HP/s", "spd": "+%d%% SPEED", "en": "+%d ENERGY", "enreg": "+%s EN/s",
	"cdr": "-%d%% COOLDOWNS", "toys": "+%d%% VS TOYS", "reach": "+%s m REACH", "range": "+%d m RANGE", "armor": "-%d%% DAMAGE TAKEN", "apow": "+%d%% ABILITIES", "aspd": "+%d%% ATTACK SPEED",
	"crit": "%d%% CRIT (x1.75)", "cleave": "%d%% SPLASH (MELEE)", "sour": "HITS: -50%% HEALS 3 s", "thorns": "%d%% HITS BACK"}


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
		if s == "sour":
			out.append(f)
		elif s in ["spd", "cdr", "toys", "armor", "apow", "aspd", "crit", "cleave", "thorns"]:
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
static func use(h, p, slot: int, walkie_to = null) -> String:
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
	if p.knocked > 0.0 or h.m.carrying_lunch(p) or h.timed_out(pid):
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
		"timeout":
			d.timeout_t = m._clock + 1.5   # (lunch_heroes.gd TIMEOUT_T)
			d.wind_t = 0.0
			d.chan = {}
			p.linear_velocity = Vector3.ZERO
			m.zone_fx(pos + Vector3.UP * 0.2, 0.9, 1.5, "timeout")
			m.game.fx("tape", pos + Vector3.UP, 1.2)
		"pads":
			d.brace_t = m._clock + 3.0
			m.game.fx("tape", pos + Vector3.UP, 1.2)
		"skates":
			p.apply_central_impulse((fa * 11.0 + Vector3.UP * 1.5) * p.mass)
			m.game.fx("poof", pos, 0.8)
		"walkie":
			var to = walkie_to if walkie_to != null else m.walkie_target(t, p)   # (bots pass the spot they picked)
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


## Bot builds (Dota / League style): BAND-AIDS to lane with, SNEAKERS first (boots), upgraded into the build's
## first item, then the role's core, and six finished items at the end (no parts left in a slot). Against a fed
## enemy (see bot_step's `fed`) GOALIE PADS move up to the third buy (or replace the last item).
const BOT_BUILDS := {
	"kev": ["skates", "pads", "walkie", "backpack", "bat", "firstaid"],   # tank: boots, armour, join fights, hit back
	"bri": ["walkie", "firstaid", "pads", "glass", "skates", "squirt"],   # healer: be where the fight is, heal more
	"sadie": ["skates", "noodle", "penny", "bat", "glass", "pads"],       # ranged carry: range, crits, then damage
	"pip": ["skates", "bat", "sour", "glass", "noodle", "pads"],          # melee assassin: speed, burst, no heals for the target
	"finn": ["walkie", "glass", "timeout", "squirt", "firstaid", "skates"],  # area caster: ability damage, a way out of a dive
	"bea": ["skates", "bat", "walkie", "pads", "glass", "firstaid"],      # pusher: damage vs buildings
	"bo": ["walkie", "firstaid", "glass", "pads", "skates", "squirt"],    # support: utility first
	"wes": ["skates", "pads", "glass", "walkie", "firstaid", "bat"],      # summoner: survive, cooldowns for the pets
}
const BOT_BANDAIDS_UNTIL := 3    # keep a BAND-AIDS stack until this many finished items


## The finished items this bot is building, in order (the defensive pick moved up against a fed enemy).
static func bot_plan(hero_id: String, fed := false) -> Array:
	var plan: Array = BOT_BUILDS.get(hero_id, BOT_BUILDS.kev).duplicate()
	if fed:
		var i := plan.find("pads")
		if i < 0:
			plan[plan.size() - 1] = "pads"
			i = plan.size() - 1
		if i > 2:
			plan.remove_at(i)
			plan.insert(2, "pads")
	return plan


static func _finished_owned(d: Dictionary, plan: Array) -> int:
	var n := 0
	for k in plan:
		if has(d, k) >= 0:
			n += 1
	return n


## The next finished item on the plan this bot doesn't have, or "" (build done).
static func bot_next(d: Dictionary, hero_id: String, fed := false) -> String:
	for k in bot_plan(hero_id, fed):
		if has(d, k) < 0:
			return k
	return ""


## The bot's next shop step: ["buy", key], ["sell", slot] or [] (nothing to do / can't afford it yet).
## Parts of the next item while there are slots for them; when slots run short it buys the finished item
## outright (the price covers the missing parts) and sells what isn't on the plan (BAND-AIDS late, stray parts).
static func bot_step(d: Dictionary, hero_id: String, wallet: float, fed := false) -> Array:
	var plan := bot_plan(hero_id, fed)
	var nfin := _finished_owned(d, plan)
	var bj := has(d, "bandaids")
	if nfin < BOT_BANDAIDS_UNTIL and (bj < 0 or int(d.items[bj].n) <= 1) and count(d) < SLOTS:
		return ["buy", "bandaids"] if wallet >= float(ITEMS.bandaids.fee) else []
	var target := bot_next(d, hero_id, fed)
	if target == "":
		return []
	# Parts of the target still missing (a recipe may need the same part twice).
	var missing: Array = []
	var want := {}
	for pk in ITEMS[target].parts:
		want[pk] = int(want.get(pk, 0)) + 1
		var have := 0
		for sl in d.items:
			if not (sl as Dictionary).is_empty() and sl.k == pk:
				have += 1
		if have < int(want[pk]):
			missing.append(pk)
	var free := SLOTS - count(d)
	if missing.size() > 0 and free >= missing.size():
		# The cheapest missing part (SNEAKERS first: boots early).
		var best: String = missing[0]
		for pk in missing:
			if best != "sneakers" and (pk == "sneakers" or total(pk) < total(best)):
				best = pk
		return ["buy", best] if wallet >= float(total(best)) else []
	var pr: Array = price(d, target)
	if wallet < float(pr[0]):
		return []
	# Room for the finished item? (its owned parts free their slots)
	if count(d) - (pr[1] as Array).size() < SLOTS:
		return ["buy", target]
	# No room: sell something that isn't on the plan and isn't a part of the target (BAND-AIDS first).
	var junk := -1
	for i in SLOTS:
		var sl: Dictionary = d.items[i]
		if sl.is_empty() or plan.has(sl.k) or ITEMS[target].parts.has(sl.k):
			continue
		if junk < 0 or sl.k == "bandaids":
			junk = i
	return ["sell", junk] if junk >= 0 else []
