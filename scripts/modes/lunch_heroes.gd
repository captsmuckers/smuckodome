extends RefCounted
## Lunch Wars heroes (the MOBA rework, docs/designs/lunch_wars_moba.md sections 5-6). Server side, plus the
## static data the HUD reads (HEROES, XP_TOTAL, rank rules).
##   - Pick a kid at the HERO LOCKERS. Each has a basic attack ({slap}, held = keeps attacking: melee in an
##     arc in front, ranged throws at whatever is nearest the crosshair), 3 abilities on Q / E / R and an
##     ultimate on F (keys: rotate, use, reload; F is a raw key sent by lunch_ui.gd).
##   - Levels 1-15 from XP. One skill point a level (Ctrl + the ability key spends it). Basics rank 1-4, the
##     ultimate 1-3 (at 6 / 11 / 15). The hero's SIGNATURE basic can't be learned before level 3.
##   - ENERGY pays for abilities; it regenerates (per hero) and grows with level.
##   - Statuses: shields, slows, hastes, heals over time, NOT NAP TIME (can't be knocked out), next-hit bonuses.
## The mode (lunch_wars.gd) calls tick(), asks max_hp / speed / mitigate, and routes casts here.

const LunchItems = preload("res://scripts/modes/lunch_items.gd")

const MAX_LV := 15
const CARRY_RECESS := 1.0  # SUDDEN RECESS (the last 4 minutes): the carrier keeps the plain holding speed (70%), to end games
const CARRY_SPEED := 0.8   # the lunch carrier: x0.8 on top of player.gd's x0.7 for holding anything = 56% ("half speed"). It was x0.5
                            # (35% in all, ~2 m/s): an 84 m carry took 40 s+ and full bot matches never ended in a steal.
## Total XP to reach level i + 1 (index 0 = level 1).
const XP_TOTAL := [0, 90, 215, 360, 530, 720, 935, 1170, 1430, 1715, 2020, 2350, 2700, 3075, 3470]
const SLOTS := ["q", "e", "r", "f"]
const BOT_DMG := 0.85
const BOT_BLDG := 0.75
const ABIL_BLDG := 0.5          # abilities vs buildings
const SLAP_BLDG := 0.6          # basic attacks vs buildings
const ENERGY := 100.0
const ENERGY_LV := 5.0
const REGEN_HP := 1.0           # everyone's base HP regen a second

## The roster. sig = the signature basic (learnable from level 3). learn = bots' levels 1-2, order = their max
## order from 3. Ability fields: name, icon (ui/lunch/<icon>.png), aim (line / spot / self / ally / enemy),
## r (range m), cd / pow per rank, en (energy), tip (the tooltip line).
const HEROES := [
	{"id": "kev", "name": "BOX KEV", "role": "TANK", "c": Color(0.85, 0.62, 0.36), "hp": 320.0, "hpl": 20.0, "dmg": 22.0, "dmgl": 1.5,
		"rng": 1.8, "acd": 0.9, "spd": 1.0, "reg": 2.5, "ranged": false, "sig": "q", "learn": ["r", "e"], "order": ["q", "r", "e"],
		"q": {"name": "BOX BASH", "icon": "bash", "aim": "line", "r": 6.0, "cd": [14.0, 12.5, 11.0, 9.5], "en": 30, "pow": [50.0, 80.0, 110.0, 140.0],
			"tip": "Dash along your aim. The first enemy kid is knocked down for 1 s; toys in the way take x1.2."},
		"e": {"name": "PACKING TAPE", "icon": "tape", "aim": "self", "r": 0.0, "cd": [16.0, 14.5, 13.0, 11.5], "en": 30, "pow": [80.0, 130.0, 180.0, 230.0],
			"tip": "A shield for 4 s. Enemy kids who hit it are slowed 20% for 1 s."},
		"r": {"name": "BELLY FLOP", "ar": 3.0, "icon": "flop", "aim": "self", "r": 3.0, "cd": [10.0, 9.0, 8.0, 7.0], "en": 25, "pow": [40.0, 70.0, 100.0, 130.0],
			"tip": "Slam the ground: damage around you (x2 to toys), knockback, 30% slow for 1.5 s."},
		"f": {"name": "FORT TIME", "ar": 2.2, "icon": "fort", "aim": "spot", "r": 8.0, "cd": [90.0, 75.0, 60.0], "en": 70, "pow": [3.0, 4.0, 5.0],
			"tip": "A cardboard fort drops on the spot: 4 panels in a ring for 3 / 4 / 5 s. Whoever is inside is boxed in."}},
	{"id": "bri", "name": "BAND-AID BRI", "role": "HEALER", "c": Color(1.0, 0.55, 0.65), "hp": 240.0, "hpl": 15.0, "dmg": 18.0, "dmgl": 1.5,
		"rng": 7.0, "acd": 1.1, "spd": 1.0, "reg": 3.5, "ranged": true, "shot": "cotton", "sig": "q", "learn": ["e", "r"], "order": ["q", "e", "r"],
		"q": {"name": "GROUP HUG", "ar": 4.5, "icon": "hug", "aim": "self", "r": 4.5, "cd": [14.0, 12.5, 11.0, 9.5], "en": 35, "pow": [60.0, 90.0, 120.0, 150.0],
			"tip": "Heal your teammates and your toys around you."},
		"e": {"name": "STICKER SHIELD", "icon": "sticker", "aim": "ally", "r": 8.0, "cd": [12.0, 11.0, 10.0, 9.0], "en": 30, "pow": [70.0, 110.0, 150.0, 190.0],
			"tip": "The teammate nearest your crosshair (else you) gets a shield for 4 s and loses slows."},
		"r": {"name": "JUICE SPLASH", "ar": 3.0, "icon": "juice", "aim": "spot", "r": 8.0, "cd": [10.0, 9.0, 8.0, 7.0], "en": 30, "pow": [40.0, 60.0, 80.0, 100.0],
			"tip": "A juice box bursts on the spot (3 m): teammates heal, enemies are slowed 25% for 2 s."},
		"f": {"name": "NOT NAP TIME", "ar": 12.0, "icon": "notnap", "aim": "self", "r": 12.0, "cd": [120.0, 105.0, 90.0], "en": 80, "pow": [200.0, 280.0, 360.0],
			"tip": "Teammates near you heal over 4-5 s, and nobody in it can be knocked out (they stay at 1 HP)."}},
	{"id": "sadie", "name": "SLINGSHOT SADIE", "role": "RANGED", "c": Color(0.55, 0.85, 0.45), "hp": 220.0, "hpl": 14.0, "dmg": 22.0, "dmgl": 2.0,
		"rng": 8.0, "acd": 0.9, "spd": 1.0, "reg": 2.5, "ranged": true, "shot": "pebble", "sig": "q", "learn": ["e", "r"], "order": ["q", "e", "r"],
		"q": {"name": "PEA VOLLEY", "icon": "peas", "aim": "line", "r": 6.0, "cd": [9.0, 8.0, 7.0, 6.0], "en": 25, "pow": [30.0, 45.0, 60.0, 75.0],
			"tip": "3 peas in a cone; each one that hits deals the damage."},
		"e": {"name": "HOPSCOTCH", "icon": "hop", "aim": "line", "r": 4.0, "cd": [12.0, 10.5, 9.0, 7.5], "en": 20, "pow": [40.0, 60.0, 80.0, 100.0],
			"tip": "Hop the way you aim; your next shot within 3 s does extra damage."},
		"r": {"name": "MARBLE SPILL", "ar": 3.0, "icon": "marbles", "aim": "spot", "r": 8.0, "cd": [16.0, 14.5, 13.0, 11.5], "en": 35, "pow": [15.0, 25.0, 35.0, 45.0],
			"tip": "Marbles on a 3 m circle for 3 s: enemies slip (slow) and take damage every second."},
		"f": {"name": "SUPER SLINGSHOT", "icon": "slingshot", "aim": "line", "r": 25.0, "cd": [70.0, 60.0, 50.0], "en": 60, "pow": [250.0, 350.0, 450.0],
			"tip": "A long line shot: big damage to the first kid it meets (toys don't stop it) and a huge knockback."}},
	{"id": "pip", "name": "PJ PIP", "role": "MELEE", "c": Color(0.55, 0.6, 1.0), "hp": 250.0, "hpl": 16.0, "dmg": 26.0, "dmgl": 2.0,
		"rng": 1.8, "acd": 0.8, "spd": 1.08, "reg": 2.5, "ranged": false, "sig": "q", "learn": ["r", "e"], "order": ["q", "r", "e"],
		"q": {"name": "PILLOW SMACK", "icon": "pillow", "aim": "self", "r": 0.0, "cd": [8.0, 7.0, 6.0, 5.0], "en": 20, "pow": [60.0, 90.0, 120.0, 150.0],
			"tip": "Your next hit within 4 s does extra damage and knocks back."},
		"e": {"name": "SNEAK", "icon": "sneak", "aim": "self", "r": 0.0, "cd": [22.0, 20.0, 18.0, 16.0], "en": 35, "pow": [3.0, 3.0, 3.0, 3.0],
			"tip": "3 s hidden from enemies further than 4 m (towers and toys ignore you), +20% speed. A hit out of it does +50%."},
		"r": {"name": "TACKLE", "icon": "tackle", "aim": "enemy", "r": 6.0, "cd": [14.0, 12.5, 11.0, 9.5], "en": 30, "pow": [50.0, 75.0, 100.0, 125.0],
			"tip": "Lunge at the enemy kid nearest your crosshair: damage and a 0.5 s stun."},
		"f": {"name": "PILLOW FIGHT", "icon": "pillowfight", "aim": "enemy", "r": 10.0, "cd": [80.0, 70.0, 60.0], "en": 70, "pow": [260.0, 360.0, 460.0],
			"tip": "Jump to an enemy kid and smack them 4 times over 1.2 s; they can't move meanwhile."}},
	{"id": "finn", "name": "FIZZY FINN", "role": "AREA", "c": Color(0.4, 0.9, 0.62), "hp": 230.0, "hpl": 14.0, "dmg": 18.0, "dmgl": 1.5,
		"rng": 1.8, "acd": 1.0, "spd": 1.0, "reg": 3.5, "ranged": false, "sig": "q", "learn": ["e", "r"], "order": ["q", "e", "r"],
		"q": {"name": "SODA GEYSER", "icon": "geyser", "aim": "line", "r": 4.5, "cd": [10.0, 9.0, 8.0, 7.0], "en": 30, "pow": [50.0, 80.0, 110.0, 140.0],
			"tip": "A fizzy cone blasts kids and toys back and shorts robots for 2 s."},
		"e": {"name": "FIZZ BOMB", "ar": 3.0, "icon": "fizzbomb", "aim": "spot", "r": 10.0, "cd": [12.0, 11.0, 10.0, 9.0], "en": 35, "pow": [70.0, 110.0, 150.0, 190.0],
			"tip": "Toss a bottle at the spot; it pops after 1 s (3 m)."},
		"r": {"name": "STATIC SOCKS", "ar": 5.0, "icon": "socks", "aim": "self", "r": 5.0, "cd": [14.0, 12.5, 11.0, 9.5], "en": 30, "pow": [40.0, 60.0, 80.0, 100.0],
			"tip": "Zap the 3 nearest enemies; robots and magnet tanks are stunned for 2 s."},
		"f": {"name": "VOLCANO PROJECT", "ar": 3.0, "icon": "volcano", "aim": "spot", "r": 10.0, "cd": [100.0, 90.0, 80.0], "en": 80, "pow": [60.0, 80.0, 100.0],
			"tip": "A vinegar volcano erupts on the spot for 5 s: damage every second (3 m) and enemies thrown up."}},
	{"id": "bea", "name": "BUILDER BEA", "role": "PUSHER", "c": Color(0.98, 0.78, 0.2), "hp": 270.0, "hpl": 17.0, "dmg": 22.0, "dmgl": 1.5,
		"rng": 1.8, "acd": 0.9, "spd": 1.0, "reg": 3.0, "ranged": false, "bldg": 1.5, "sig": "e", "learn": ["q", "r"], "order": ["e", "q", "r"],
		"q": {"name": "GLUE PUDDLE", "ar": 2.5, "icon": "glue", "aim": "line", "r": 4.0, "cd": [15.0, 13.5, 12.0, 10.5], "en": 30, "pow": [15.0, 22.0, 30.0, 38.0],
			"tip": "A glue puddle 4 m ahead for 5 s: enemies crawl and take damage every second (fliers ignore it)."},
		"e": {"name": "BLOCK TURRET", "ar": 0.7, "icon": "turret", "aim": "spot", "r": 5.0, "cd": [18.0, 16.5, 15.0, 13.5], "en": 35, "pow": [20.0, 30.0, 40.0, 50.0],
			"tip": "Build a block turret (300 HP) on the spot for 20 s: it shoots enemies (x2 vs buildings). 2 at most (3 at rank 4)."},
		"r": {"name": "RALLY", "ar": 8.0, "icon": "rally", "aim": "self", "r": 8.0, "cd": [16.0, 14.5, 13.0, 11.5], "en": 25, "pow": [30.0, 45.0, 60.0, 75.0],
			"tip": "Your toys near you get faster and hit harder (+%) for 5 s."},
		"f": {"name": "BIG BLOCK BUDDY", "icon": "golem", "aim": "self", "r": 0.0, "cd": [100.0, 90.0, 80.0], "en": 70, "pow": [700.0, 950.0, 1200.0],
			"tip": "A BRICK GOLEM on your side walks down the nearest lane for 40 / 50 / 60 s."}},
	{"id": "bo", "name": "BUBBLES BO", "role": "SUPPORT", "c": Color(0.62, 0.85, 1.0), "hp": 240.0, "hpl": 15.0, "dmg": 18.0, "dmgl": 1.5,
		"rng": 7.0, "acd": 1.1, "spd": 1.0, "reg": 3.5, "ranged": true, "shot": "bubble", "sig": "q", "learn": ["e", "r"], "order": ["q", "r", "e"],
		"q": {"name": "BUBBLE TRAP", "icon": "bubble", "aim": "line", "r": 12.0, "cd": [16.0, 14.5, 13.0, 11.5], "en": 35, "pow": [1.2, 1.5, 1.8, 2.1],
			"tip": "A slow bubble along your aim: the first enemy kid floats up, helpless, for 1.2-2.1 s."},
		"e": {"name": "BUBBLE BOOST", "icon": "boost", "aim": "ally", "r": 8.0, "cd": [14.0, 12.5, 11.0, 9.5], "en": 25, "pow": [30.0, 35.0, 40.0, 45.0],
			"tip": "The teammate nearest your crosshair (else you) runs faster (+%) for 3 s."},
		"r": {"name": "SUDS", "ar": 4.0, "icon": "suds", "aim": "spot", "r": 10.0, "cd": [15.0, 13.5, 12.0, 10.5], "en": 30, "pow": [20.0, 35.0, 50.0, 65.0],
			"tip": "Foam a 4 m circle for 3 s: enemies slide and take damage; teammates in it are 15% faster."},
		"f": {"name": "GIANT BUBBLE", "ar": 4.0, "icon": "giantbubble", "aim": "spot", "r": 12.0, "cd": [110.0, 100.0, 90.0], "en": 80, "pow": [2.5, 3.0, 3.5],
			"tip": "Every enemy within 4 m of the spot floats in one big bubble for 2.5 / 3 / 3.5 s."}},
	{"id": "wes", "name": "WOOF WES", "role": "SUMMONER", "c": Color(0.8, 0.55, 0.3), "hp": 230.0, "hpl": 14.0, "dmg": 16.0, "dmgl": 1.5,
		"rng": 7.0, "acd": 1.0, "spd": 1.0, "reg": 3.0, "ranged": true, "shot": "ball", "sig": "r", "learn": ["q", "e"], "order": ["r", "q", "e"],
		"q": {"name": "FETCH!", "icon": "fetch", "aim": "spot", "r": 12.0, "cd": [10.0, 9.0, 8.0, 7.0], "en": 20, "pow": [40.0, 65.0, 90.0, 115.0],
			"tip": "BISCUIT charges the enemy nearest your crosshair (knockdown), or guards the spot you aim at. Double-tap: HEEL."},
		"e": {"name": "GOOD BOY!", "icon": "treat", "aim": "self", "r": 8.0, "cd": [14.0, 13.0, 12.0, 11.0], "en": 25, "pow": [60.0, 90.0, 120.0, 150.0],
			"tip": "A treat for BISCUIT and your pets nearby: heal and faster bites for 4 s. While BISCUIT naps: the WHISTLE (-8 s)."},
		"r": {"name": "GOOD AS NEW", "icon": "raise", "aim": "self", "r": 8.0, "cd": [20.0, 18.0, 16.0, 14.0], "en": 40, "pow": [2.0, 3.0, 4.0, 5.0],
			"tip": "Raise broken toys nearby (either team's) on your side for 15 s. No wreckage: 2 ALLEY CATS come."},
		"f": {"name": "THE WHOLE STREET'S DOGS", "icon": "dogs", "aim": "self", "r": 14.0, "cd": [110.0, 95.0, 80.0], "en": 80, "pow": [12.0, 15.0, 18.0],
			"tip": "BISCUIT grows huge and neighbourhood dogs run in; they all pile on the enemy kid nearest your crosshair."}},
]
## Heroes you can pick (the rest are listed in the design doc and come later).
const PLAYABLE := ["kev", "bri", "sadie", "pip", "finn", "bea", "bo", "wes"]
## Bots fill their team's missing roles in this order.
const ROLE_ORDER := ["kev", "bri", "sadie", "wes", "finn", "bea", "bo", "pip"]

var m          # the mode
var k := {}    # pid -> kid state
var stats := {"casts": 0, "learned": 0, "attacks": 0}


func _init(mode) -> void:
	m = mode


static func hero_idx(id: String) -> int:
	for i in HEROES.size():
		if HEROES[i].id == id:
			return i
	return -1


static func playable_idx() -> Array:
	var out: Array = []
	for id in PLAYABLE:
		out.append(hero_idx(id))
	return out


func kid(pid: int) -> Dictionary:
	if not k.has(pid):
		k[pid] = {"hero": -1, "lv": 1, "xp": 0.0, "en": ENERGY, "ranks": [0, 0, 0, 0], "ready": [0.0, 0.0, 0.0, 0.0], "items": [{}, {}, {}, {}, {}, {}],
			"pb": 0, "atk": 0.0, "shield": 0.0, "shield_t": 0.0, "tape_t": 0.0, "slow": 1.0, "slow_t": 0.0, "haste": 0.0, "haste_t": 0.0,
			"hots": [], "nonap_t": 0.0, "next": 0.0, "next_t": 0.0, "next_kb": false, "sneak_t": 0.0, "float_t": 0.0, "brace_t": 0.0,
			"kills": 0, "deaths": 0, "assists": 0, "streak": 0, "hitby": {}, "rec_t": -1.0, "bb_t": 0.0, "chan": {}, "buffs": {}}
	return k[pid]


func hero_of(pid: int) -> Dictionary:
	var d := kid(pid)
	return HEROES[d.hero] if int(d.hero) >= 0 else HEROES[0]


static func ab_of(h: Dictionary, slot: int) -> Dictionary:
	return h[SLOTS[slot]]


## Highest rank an ability may have at level lv (rules in the design doc, section 5).
static func rank_cap(h: Dictionary, slot: int, lv: int) -> int:
	if slot == 3:
		return 3 if lv >= 15 else (2 if lv >= 11 else (1 if lv >= 6 else 0))
	var c := mini(4, ceili(lv / 2.0))
	if SLOTS[slot] == h.sig:
		c = mini(4, ceili(lv / 2.0) - 1)
	return c


func points(pid: int) -> int:
	var d := kid(pid)
	var used := 0
	for r in d.ranks:
		used += int(r)
	return int(d.lv) - used


func can_rank(pid: int, slot: int) -> bool:
	var d := kid(pid)
	if int(d.hero) < 0 or points(pid) <= 0:
		return false
	return int(d.ranks[slot]) < rank_cap(hero_of(pid), slot, int(d.lv))


func rank_up(pid: int, slot: int) -> bool:
	if not can_rank(pid, slot):
		return false
	var d := kid(pid)
	d.ranks[slot] = int(d.ranks[slot]) + 1
	stats.learned += 1
	return true


func set_hero(pid: int, hi: int) -> void:
	var d := kid(pid)
	d.hero = hi
	d.en = max_energy(pid)
	m.kid_hp[pid] = max_hp(pid)


# ------------------------------------------------------------------ stats the mode asks

func item_stat(pid: int, key: String) -> float:
	return LunchItems.stat(kid(pid), key)


func max_hp(pid: int) -> float:
	var d := kid(pid)
	var h := hero_of(pid)
	return float(h.hp) + float(h.hpl) * (int(d.lv) - 1) + item_stat(pid, "hp")


func max_energy(pid: int) -> float:
	return ENERGY + ENERGY_LV * (int(kid(pid).lv) - 1) + item_stat(pid, "en")


func attack_dmg(pid: int) -> float:
	var d := kid(pid)
	var h := hero_of(pid)
	return (float(h.dmg) + float(h.dmgl) * (int(d.lv) - 1) + item_stat(pid, "dmg")) * (BOT_DMG if pid < 0 else 1.0) * sugar(pid)


func attack_range(pid: int) -> float:
	var h := hero_of(pid)
	return float(h.rng) + item_stat(pid, "reach" if not h.ranged else "range")


func ability_mul(pid: int) -> float:
	return (1.0 + item_stat(pid, "apow")) * (BOT_DMG if pid < 0 else 1.0) * sugar(pid)


## SUGAR RUSH (the ICE CREAM TRUCK): +15% damage.
func sugar(pid: int) -> float:
	return 1.15 if m._clock < float(kid(pid).buffs.get("sugar", 0.0)) else 1.0


func cd_mul(pid: int) -> float:
	return maxf(0.5, 1.0 - item_stat(pid, "cdr"))


## Walk speed multiplier (player.gd mods.speed): hero x items x hastes x slows.
func speed(pid: int) -> float:
	var d := kid(pid)
	var now: float = m._clock
	var s := float(hero_of(pid).spd) * (1.0 + item_stat(pid, "spd"))
	var bonus := 0.0
	if now < float(d.haste_t):
		bonus += float(d.haste)
	if now < float(d.sneak_t):
		bonus += 0.2
	var sb: Dictionary = d.buffs
	if now < float(sb.get("sugar", 0.0)):
		bonus += 0.1
	s *= 1.0 + bonus
	if now < float(d.slow_t):
		s *= float(d.slow)
	return s


func slow(pid: int, mul: float, secs: float) -> void:
	var d := kid(pid)
	var now: float = m._clock
	if now < float(d.slow_t) and float(d.slow) <= mul:
		d.slow_t = maxf(float(d.slow_t), now + secs) if is_equal_approx(float(d.slow), mul) else float(d.slow_t)
		return
	d.slow = mul
	d.slow_t = now + secs


func haste(pid: int, add: float, secs: float) -> void:
	var d := kid(pid)
	d.haste = maxf(add, float(d.haste) if m._clock < float(d.haste_t) else 0.0)
	d.haste_t = maxf(float(d.haste_t), m._clock + secs)


func shield(pid: int, amt: float, secs: float) -> void:
	var d := kid(pid)
	d.shield = maxf(amt, float(d.shield) if m._clock < float(d.shield_t) else 0.0)
	d.shield_t = m._clock + secs


func heal_over(pid: int, total: float, secs: float, stop_on_hit := false) -> void:
	(kid(pid).hots as Array).append([total / secs, m._clock + secs, stop_on_hit])


func heal(pid: int, amt: float) -> void:
	if not m.kid_hp.has(pid):
		return
	m.kid_hp[pid] = minf(max_hp(pid), float(m.kid_hp[pid]) + amt)


func sneaking(pid: int) -> bool:
	return k.has(pid) and m._clock < float(k[pid].sneak_t)


## Damage a kid takes after armour, brace and shields (the mode applies the rest). by_kid: a kid did it.
func mitigate(pid: int, dmg: float, by_pid: int) -> float:
	var d := kid(pid)
	var now: float = m._clock
	dmg *= 1.0 - item_stat(pid, "armor")
	if now < float(d.brace_t):
		dmg *= 0.5
	if now < float(d.shield_t) and float(d.shield) > 0.0:
		var took := minf(float(d.shield), dmg)
		d.shield = float(d.shield) - took
		dmg -= took
		if by_pid != 0 and now < float(d.tape_t) and m.game.players_by_peer.has(by_pid):
			slow(by_pid, 0.8, 1.0)
	if by_pid != 0:
		d.hitby[by_pid] = now
		# Heals that a kid's hit stops (BAND-AIDS).
		var hs: Array = d.hots
		for i in range(hs.size() - 1, -1, -1):
			if hs[i][2]:
				hs.remove_at(i)
	return dmg


func nonap(pid: int) -> bool:
	return k.has(pid) and m._clock < float(k[pid].nonap_t)


# ------------------------------------------------------------------ XP

func give_xp(pid: int, amount: float) -> void:
	var d := kid(pid)
	if int(d.lv) >= MAX_LV or amount <= 0.0:
		return
	if catchup(pid):
		amount *= 1.2
	d.xp = float(d.xp) + amount
	while int(d.lv) < MAX_LV and float(d.xp) >= XP_TOTAL[int(d.lv)]:
		var hp0 := max_hp(pid)
		d.lv = int(d.lv) + 1
		var p = m.game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			m.kid_hp[pid] = minf(max_hp(pid), float(m.kid_hp.get(pid, 0.0)) + (max_hp(pid) - hp0))
			m.game.fx("tape", p.global_position + Vector3.UP, 1.4)
		if pid < 0 or Net.is_bot(pid) or (pid == 1 and m._autopilot):
			bot_learn(pid)


## 2+ levels under the match's highest kid: +20% XP.
func catchup(pid: int) -> bool:
	var hi := 1
	for q in k:
		hi = maxi(hi, int(k[q].lv))
	return hi - int(kid(pid).lv) >= 2


func xp_pct(pid: int) -> int:
	var d := kid(pid)
	var lv := int(d.lv)
	if lv >= MAX_LV:
		return 100
	return clampi(int(100.0 * (float(d.xp) - XP_TOTAL[lv - 1]) / float(XP_TOTAL[lv] - XP_TOTAL[lv - 1])), 0, 100)


## Bots (and --bot clients) spend at once: levels 1-2 in their learn list, then the max order; the ult first.
func bot_learn(pid: int) -> void:
	var d := kid(pid)
	if int(d.hero) < 0:
		return
	var h := hero_of(pid)
	for guard in 4:
		if points(pid) <= 0:
			return
		if rank_up(pid, 3):
			continue
		var done := false
		var order: Array = []
		for s in h.learn:
			if int(d.ranks[SLOTS.find(s)]) == 0:
				order.append(s)
		order += h.order
		for s in order:
			if rank_up(pid, SLOTS.find(s)):
				done = true
				break
		if not done:
			return


# ------------------------------------------------------------------ per frame

func tick(dt: float) -> void:
	var now: float = m._clock
	for p in m.players():
		var pid: int = p.peer_id
		var t: int = m.teams.get(pid, -1)
		if t < 0:
			continue
		var d := kid(pid)
		if int(d.hero) < 0:
			p.mods = {"speed": 1.0}
			continue
		var h := hero_of(pid)
		# Energy, HP regen, heals over time.
		var emx := max_energy(pid)
		var regen := float(h.reg) + item_stat(pid, "enreg")
		var hpreg := REGEN_HP + item_stat(pid, "hpreg")
		if now < float(d.buffs.get("lemon", 0.0)):
			regen += 3.0
			hpreg += 3.0
		d.en = minf(emx, float(d.en) + regen * dt)
		if p.knocked <= 0.0 or not m.nap_until.has(pid) or now >= float(m.nap_until[pid]):
			heal(pid, hpreg * dt)
		var hs: Array = d.hots
		for i in range(hs.size() - 1, -1, -1):
			if now >= float(hs[i][1]):
				hs.remove_at(i)
			else:
				heal(pid, float(hs[i][0]) * dt)
		p.mods = {"speed": speed(pid) * ((CARRY_SPEED if not m._recess else CARRY_RECESS) if m.carrying_lunch(p) else 1.0)}
		# Basic attacks are ours: player.gd's own slap is off while your hands are empty (it knocks kids down).
		p.button_mask = -1 if p.grab_target != null else ~4
		LunchItems.tick(self, p, d, dt)
		_chan_tick(p, d)
		var b: int = int(m.game.inputs.get(pid, {}).get("b", 0))
		var pressed: int = b & ~int(d.pb)
		var released: int = int(d.pb) & ~b
		d.pb = b
		if p.knocked > 0.0 or p.grab_target != null or now < float(d.float_t):
			d.skip = int(d.get("skip", 0)) | (b & (64 | 8 | 128))   # (a key held through a stun doesn't fire on release)
			continue
		if (b & 4) and now >= float(d.atk):
			attack(p)
		if pressed == 0 and released == 0:
			continue
		# Hold = aim (the HUD shows the range), release = cast. Ctrl + the key learns instead.
		var learn: bool = (b & 256) != 0
		for pair in [[64, 0], [8, 1], [128, 2]]:
			var bit: int = pair[0]
			if (pressed & bit) and learn:
				rank_up(pid, int(pair[1]))
				d.skip = int(d.get("skip", 0)) | bit
			elif released & bit:
				if int(d.get("skip", 0)) & bit:
					d.skip = int(d.skip) & ~bit
				else:
					cast(p, int(pair[1]))


# ------------------------------------------------------------------ aiming

## The aim of a kid: its unit vector (camera ray) and where that ray meets the ground (or `r` ahead).
func aim_of(p) -> Vector3:
	var inp: Dictionary = m.game.inputs.get(p.peer_id, {})
	var a: Vector3 = inp.get("a", p.facing)
	return a.normalized() if a.length() > 0.1 else Vector3(p.facing.x, 0, p.facing.z).normalized()


func flat_aim(p) -> Vector3:
	var a := aim_of(p)
	var f := Vector3(a.x, 0, a.z)
	return f.normalized() if f.length() > 0.05 else Vector3(p.facing.x, 0, p.facing.z).normalized()


func ground_spot(p, r: float) -> Vector3:
	var pos: Vector3 = p.global_position
	var a := aim_of(p)
	var inp: Dictionary = m.game.inputs.get(p.peer_id, {})
	var o: Vector3 = inp.get("o", pos + Vector3.UP * 0.6)
	if not o.is_finite() or o.distance_to(pos) > 12.0:
		o = pos + Vector3.UP * 0.6
	var spot := pos + flat_aim(p) * r
	if a.y < -0.03:
		var tt := (0.0 - o.y) / a.y
		spot = o + a * tt
	var off := Vector3(spot.x - pos.x, 0, spot.z - pos.z)
	if off.length() > r:
		off = off.normalized() * r
	return Vector3(pos.x + off.x, 0.0, pos.z + off.z)


## The kid of `team` nearest the crosshair: within r of p and inside `deg` of the aim (closest angle wins).
func kid_at_aim(p, team: int, r: float, deg: float, include_self := false):
	var pos: Vector3 = p.global_position
	var fa := flat_aim(p)
	var best = null
	var ba := deg
	for q in m.players():
		if m.teams.get(q.peer_id, -1) != team or m.napping(q.peer_id):
			continue
		if q == p and not include_self:
			continue
		if team != m.teams.get(p.peer_id, -1) and (not m.can_see(m.teams.get(p.peer_id, 0), q) or m.in_tent(q)):
			continue
		var to: Vector3 = q.global_position - pos
		to.y = 0.0
		if to.length() > r + 0.4:
			continue
		var ang := 0.0 if to.length() < 0.8 else rad_to_deg(fa.angle_to(to.normalized()))
		if ang < ba:
			ba = ang
			best = q
	return best


# ------------------------------------------------------------------ basic attack

func attack(p) -> void:
	var pid: int = p.peer_id
	var d := kid(pid)
	var h := hero_of(pid)
	var t: int = m.teams.get(pid, 0)
	var acd := float(h.acd) / (1.0 + item_stat(pid, "aspd"))
	d.atk = m._clock + acd
	var fa := flat_aim(p)
	p.facing = fa
	p.slap_anim = 0.25
	stats.attacks += 1
	var rng := attack_range(pid)
	var dmg := attack_dmg(pid)
	var bonus := 0.0
	var kb := false
	if m._clock < float(d.next_t):
		bonus = float(d.next)
		kb = bool(d.next_kb)
		d.next_t = 0.0
	if m._clock < float(d.sneak_t):
		dmg *= 1.5
		d.sneak_t = 0.0
	var tgt = m.target_at_aim(t, p.global_position, fa, rng, 50.0 if not h.ranged else 18.0)
	var from: Vector3 = p.global_position + Vector3.UP * 0.5
	if h.ranged:
		var to: Vector3 = (tgt.global_position + Vector3.UP * 0.3) if tgt != null else from + fa * rng
		var dur := from.distance_to(to) / 22.0
		m.shot_fx(from, to, dur, str(h.get("shot", "pebble")))
		if tgt != null:
			m.later(dur, _hit.bind(pid, t, tgt, dmg + bonus, kb, from))
	elif tgt != null:
		_hit(pid, t, tgt, dmg + bonus, kb, from)
		m.game.fx("poof", tgt.global_position + Vector3.UP * 0.4, 0.35 if bonus <= 0.0 else 0.9)


func _hit(pid: int, t: int, tgt, dmg: float, kb: bool, from: Vector3) -> void:
	if tgt == null or not is_instance_valid(tgt):
		return
	var d := kid(pid)
	d.last_tgt = tgt     # (WOOF WES's pets go for what he hits)
	d.last_t = m._clock
	if tgt.has_meta("is_player"):
		var push: Vector3 = tgt.global_position - from
		push.y = 0.0
		tgt.apply_central_impulse((push.normalized() * (5.0 if kb else 1.2) + Vector3.UP * (2.5 if kb else 0.4)) * tgt.mass)
		m.hit_kid(tgt, dmg, t, pid)
	elif m.toys.has(tgt.eid):
		m.hit_toy(tgt.eid, dmg * (1.0 + item_stat(pid, "toys")), t, pid, from, kb)
	else:
		var bm := SLAP_BLDG * (1.0 + item_stat(pid, "toys")) * float(hero_of(pid).get("bldg", 1.0)) * (BOT_BLDG / BOT_DMG if pid < 0 else 1.0)
		m.hit_building(tgt, dmg * bm, t, pid)


# ------------------------------------------------------------------ abilities

## "" = cast, else why not (labs).
func cast(p, slot: int, spot := Vector3.INF, target = null) -> String:
	var pid: int = p.peer_id
	var d := kid(pid)
	if int(d.hero) < 0:
		return "no hero"
	var rank := int(d.ranks[slot])
	if rank <= 0:
		return "not learned"
	if m._clock < float(d.ready[slot]):
		if slot == 0 and hero_of(pid).id == "wes":
			m.pet_heel(pid)   # FETCH! again on cooldown: HEEL (free)
			return ""
		return "cooldown"
	var h := hero_of(pid)
	var ab := ab_of(h, slot)
	if float(d.en) < float(ab.en):
		return "energy"
	if p.knocked > 0.0 or p.grab_target != null or m.carrying_lunch(p):
		return "busy"
	var r := rank - 1
	var pw: float = float(ab.pow[r])
	var t: int = m.teams.get(pid, 0)
	var pos: Vector3 = p.global_position
	var fa := flat_aim(p)
	if spot == Vector3.INF:
		spot = ground_spot(p, float(ab.r))
	else:
		var off := Vector3(spot.x - pos.x, 0, spot.z - pos.z)
		if off.length() > float(ab.r):
			off = off.normalized() * float(ab.r)
		spot = Vector3(pos.x + off.x, 0, pos.z + off.z)
	if target == null and ab.aim == "enemy":
		target = kid_at_aim(p, 1 - t, float(ab.r), 25.0)
		if target == null:
			return "no target"
	if target == null and ab.aim == "ally":
		target = kid_at_aim(p, t, float(ab.r), 35.0)
		if target == null:
			target = p
	var am := ability_mul(pid)
	var ok := _cast(p, pid, t, h.id, SLOTS[slot], r, pw, am, pos, fa, spot, target)
	if ok != "":
		return ok
	d.en = float(d.en) - float(ab.en)
	d.ready[slot] = m._clock + float(ab.cd[r]) * cd_mul(pid)
	d.sneak_t = 0.0 if not (h.id == "pip" and slot == 1) else d.sneak_t
	stats.casts += 1
	m.on_cast(pid, slot)
	return ""


func _cast(p, pid: int, t: int, id: String, s: String, r: int, pw: float, am: float, pos: Vector3, fa: Vector3, spot: Vector3, target) -> String:
	match id + "." + s:
		# ---------------- BOX KEV
		"kev.q":   # BOX BASH: dash, the first kid in the strip is knocked down
			p.apply_central_impulse((fa * 11.0 + Vector3.UP * 1.0) * p.mass)
			var hit_kid := false
			for e in m.enemies_in(t, pos + fa * 0.5, fa, 6.0, 25.0):
				if e.has_meta("is_player"):
					if hit_kid:
						continue
					hit_kid = true
					m.hit_kid(e, pw * am, t, pid)
					e.knock(1.0)
				else:
					m.hit_toy(e.eid, pw * am * 1.2, t, pid, pos, true)
			m.hit_buildings(t, pos, fa, 4.0, 35.0, pw * am * ABIL_BLDG, 1, pid)
			m.game.fx("poof", pos + fa * 2.0, 1.2)
		"kev.e":   # PACKING TAPE
			shield(pid, pw, 4.0)
			kid(pid).tape_t = m._clock + 4.0
			m.game.fx("tape", pos + Vector3.UP, 1.6)
		"kev.r":   # BELLY FLOP
			for e in m.enemies_in(t, pos, fa, 3.0, 180.0):
				var push: Vector3 = e.global_position - pos
				push.y = 0.0
				if e.has_meta("is_player"):
					e.apply_central_impulse((push.normalized() * 4.0 + Vector3.UP * 2.0) * e.mass)
					m.hit_kid(e, pw * am, t, pid)
					slow(e.peer_id, 0.7, 1.5)
				else:
					m.hit_toy(e.eid, pw * am * 2.0, t, pid, pos, true)
			m.hit_buildings(t, pos, fa, 3.0, 180.0, pw * am * ABIL_BLDG, 99, pid)
			p.apply_central_impulse(Vector3.UP * 3.0 * p.mass)
			m.game.fx("boom", pos, 1.1)
		"kev.f":   # FORT TIME
			m.fort(t, spot, pw, pid)
		# ---------------- BAND-AID BRI
		"bri.q":   # GROUP HUG
			for q in m.players():
				if m.teams.get(q.peer_id, -1) == t and q.global_position.distance_to(pos) < 4.5:
					heal(q.peer_id, pw)
			m.heal_toys(t, pos, 4.5, pw)
			m.game.fx("tape", pos + Vector3.UP, 2.2)
		"bri.e":   # STICKER SHIELD
			shield(target.peer_id, pw * am, 4.0)
			kid(target.peer_id).slow_t = 0.0
			m.game.fx("tape", target.global_position + Vector3.UP, 1.2)
		"bri.r":   # JUICE SPLASH
			m.shot_fx(pos + Vector3.UP, spot + Vector3.UP * 0.3, 0.35, "juice")
			var fn := func():
				m.zone_fx(spot, 3.0, 0.8, "juice")
				m.game.fx("splash", spot + Vector3.UP * 0.4, 1.4)
				for q in m.players():
					var qt: int = m.teams.get(q.peer_id, -1)
					if m._near2(q.global_position, spot, 3.0):
						if qt == t:
							heal(q.peer_id, pw * am)
						elif qt == 1 - t:
							slow(q.peer_id, 0.75, 2.0)
			m.later(0.35, fn)
		"bri.f":   # NOT NAP TIME
			for q in m.players():
				if m.teams.get(q.peer_id, -1) == t and q.global_position.distance_to(pos) < 12.0:
					var secs: float = [4.0, 4.5, 5.0][r]
					heal_over(q.peer_id, pw, secs)
					kid(q.peer_id).nonap_t = m._clock + secs
			m.zone_fx(pos, 12.0, 1.0, "heal")
			m.game.fx("tape", pos + Vector3.UP * 1.5, 3.0)
		# ---------------- SLINGSHOT SADIE
		"sadie.q":   # PEA VOLLEY: 3 peas in a cone
			for a in [-14.0, 0.0, 14.0]:
				var dir := fa.rotated(Vector3.UP, deg_to_rad(a))
				var tgt = m.first_in_line(t, pos, dir, 6.0, 0.7, true)
				var to: Vector3 = (tgt.global_position + Vector3.UP * 0.3) if tgt != null else pos + Vector3.UP * 0.5 + dir * 6.0
				var dur := pos.distance_to(to) / 24.0
				m.shot_fx(pos + Vector3.UP * 0.5, to, dur, "pea")
				if tgt != null:
					var tg = tgt
					m.later(dur, _ability_hit.bind(pid, t, tg, pw * am, pos))
		"sadie.e":   # HOPSCOTCH
			p.apply_central_impulse((fa * 8.0 + Vector3.UP * 3.0) * p.mass)
			var d := kid(pid)
			d.next = pw
			d.next_t = m._clock + 3.0
			d.next_kb = false
			m.game.fx("poof", pos, 0.8)
		"sadie.r":   # MARBLE SPILL
			m.add_zone({"pos": spot, "r": 3.0, "t": t, "until": m._clock + 3.0, "dps": pw * am, "by": pid, "slow": 0.6, "kind": "marbles"})
		"sadie.f":   # SUPER SLINGSHOT: the first kid on a long line, toys don't stop it
			var tgt = m.first_in_line(t, pos, fa, 25.0, 0.8, false)
			var to: Vector3 = (tgt.global_position + Vector3.UP * 0.3) if tgt != null else pos + Vector3.UP * 0.5 + fa * 25.0
			var dur := pos.distance_to(to) / 40.0
			m.shot_fx(pos + Vector3.UP * 0.5, to, dur, "rock")
			if tgt != null:
				var tg_id: int = tgt.get_instance_id()   # (an id, not the node: a lambda holding a freed node errors)
				var fn := func():
					var tg = instance_from_id(tg_id)
					if tg != null and is_instance_valid(tg):
						tg.apply_central_impulse((fa * 9.0 + Vector3.UP * 4.0) * tg.mass)
						tg.knock(0.6)
						m.hit_kid(tg, pw * am, t, pid)
						m.game.fx("boom", tg.global_position, 1.0)
				m.later(dur, fn)
		# ---------------- PJ PIP
		"pip.q":   # PILLOW SMACK
			var d := kid(pid)
			d.next = pw * am
			d.next_t = m._clock + 4.0
			d.next_kb = true
			d.atk = minf(float(d.atk), m._clock)
			m.game.fx("poof", pos + Vector3.UP, 0.6)
		"pip.e":   # SNEAK
			kid(pid).sneak_t = m._clock + 3.0
			m.game.fx("poof", pos, 1.0)
		"pip.r":   # TACKLE
			var to: Vector3 = target.global_position - pos
			to.y = 0.0
			p.apply_central_impulse((to.normalized() * clampf(to.length() * 2.2, 4.0, 13.0) + Vector3.UP * 1.5) * p.mass)
			var tg_id: int = target.get_instance_id()
			var fn := func():
				var tg = instance_from_id(tg_id)
				if tg != null and is_instance_valid(tg):
					m.hit_kid(tg, pw * am, t, pid)
					tg.knock(0.5)
					m.game.fx("poof", tg.global_position, 1.0)
			m.later(0.25, fn)
		"pip.f":   # PILLOW FIGHT: jump to them, 4 smacks over 1.2 s, they can't move
			var tg = target
			var land: Vector3 = tg.global_position - (tg.global_position - pos).normalized() * 0.9
			m.respawn(p, Vector3(land.x, maxf(tg.global_position.y, 1.0), land.z))
			var tg_id: int = tg.get_instance_id()
			var p_id: int = p.get_instance_id()
			var fn := func():
				var who = instance_from_id(tg_id)
				if who != null and is_instance_valid(who) and instance_from_id(p_id) != null:
					who.knock(0.35)
					m.hit_kid(who, pw * am / 4.0, t, pid)
					m.game.fx("poof", who.global_position + Vector3.UP * 0.5, 0.8)
			for i in 4:
				m.later(0.3 * i + 0.05, fn)
		# ---------------- FIZZY FINN
		"finn.q":   # SODA GEYSER
			for e in m.enemies_in(t, pos, fa, 4.5, 50.0):
				var push: Vector3 = e.global_position - pos
				push.y = 0.0
				if e.has_meta("is_player"):
					e.apply_central_impulse((push.normalized() * 6.0 + Vector3.UP * 2.5) * e.mass)
					m.hit_kid(e, pw * am, t, pid)
				else:
					m.hit_toy(e.eid, pw * am, t, pid, pos, true)
					if m.toys.has(e.eid) and m.toys[e.eid].u.arm == "elec":
						m.stun_toy(e.eid, 2.0)
			m.hit_buildings(t, pos, fa, 4.5, 50.0, pw * am * ABIL_BLDG, 3, pid)
			m.game.fx("splash", pos + fa * 2.0 + Vector3.UP * 0.6, 1.8)
		"finn.e":   # FIZZ BOMB
			m.shot_fx(pos + Vector3.UP, spot + Vector3.UP * 0.3, 0.6, "bottle")
			m.zone_fx(spot, 3.0, 1.0, "warn")
			var fn := func():
				m.game.fx("boom", spot, 1.4)
				for e in m.enemies_in(t, spot, Vector3.FORWARD, 3.0, 180.0):
					if e.has_meta("is_player"):
						m.hit_kid(e, pw * am, t, pid)
					else:
						m.hit_toy(e.eid, pw * am, t, pid, spot, true)
				m.hit_buildings(t, spot, Vector3.FORWARD, 3.0, 180.0, pw * am * ABIL_BLDG, 3, pid)
			m.later(1.0, fn)
		"finn.r":   # STATIC SOCKS: the 3 nearest enemies
			var near: Array = m.enemies_in(t, pos, fa, 5.0, 180.0)
			near.sort_custom(func(a, b): return a.global_position.distance_to(pos) < b.global_position.distance_to(pos))
			if near.is_empty():
				return "no target"
			for i in mini(3, near.size()):
				var e = near[i]
				m.shot_fx(pos + Vector3.UP * 0.8, e.global_position + Vector3.UP * 0.4, 0.08, "zap")
				if e.has_meta("is_player"):
					m.hit_kid(e, pw * am, t, pid)
				else:
					m.hit_toy(e.eid, pw * am, t, pid, pos, false)
					if m.toys.has(e.eid) and (m.toys[e.eid].u.arm == "elec"):
						m.stun_toy(e.eid, 2.0)
		"finn.f":   # VOLCANO PROJECT
			m.add_zone({"pos": spot, "r": 3.0, "t": t, "until": m._clock + 5.0, "dps": pw * am, "by": pid, "kind": "volcano", "toss": true})
		# ---------------- BUILDER BEA
		"bea.q":   # GLUE PUDDLE
			var at := pos + fa * 4.0
			m.add_zone({"pos": Vector3(at.x, 0, at.z), "r": 2.5, "t": t, "until": m._clock + 5.0, "dps": pw * am, "by": pid, "slow": 0.45, "kind": "glue", "ground": true})
		"bea.e":   # BLOCK TURRET
			var most := 3 if r >= 3 else 2
			m.turret(t, spot, pw * am, pid, most)
		"bea.r":   # RALLY
			m.rally(t, pos, 8.0, pw / 100.0, 5.0)
			m.game.fx("tape", pos + Vector3.UP * 1.2, 2.0)
		"bea.f":   # BIG BLOCK BUDDY
			m.golem(t, pos, pw, [40.0, 50.0, 60.0][r], pid)
		# ---------------- BUBBLES BO
		"bo.q":   # BUBBLE TRAP: a slow bubble, the first enemy kid floats
			var tgt = m.first_in_line(t, pos, fa, 12.0, 0.8, false)
			var to: Vector3 = (tgt.global_position + Vector3.UP * 0.5) if tgt != null else pos + Vector3.UP * 0.8 + fa * 12.0
			var dur := pos.distance_to(to) / 11.0
			m.shot_fx(pos + Vector3.UP * 0.8, to, dur, "bubble")
			if tgt != null:
				var tg = tgt
				m.later(dur, m.float_kid.bind(tg, pw, t, pid))
		"bo.e":   # BUBBLE BOOST
			haste(target.peer_id, pw / 100.0, 3.0)
			m.game.fx("splash", target.global_position + Vector3.UP, 0.8)
		"bo.r":   # SUDS
			m.add_zone({"pos": spot, "r": 4.0, "t": t, "until": m._clock + 3.0, "dps": pw * am / 3.0, "by": pid, "slow": 0.65, "kind": "suds", "ally_haste": 0.15})
		# ---------------- WOOF WES (the pets: lunch_wars.gd)
		"wes.q":   # FETCH!: the enemy nearest the crosshair (kid or toy), else guard the spot
			var tg = target if target != null else m.target_at_aim(t, pos, fa, 12.0, 20.0)
			if tg != null and not (tg.has_meta("is_player") or m.toys.has(tg.eid)):
				tg = null
			return m.pet_fetch(pid, tg, spot, pw * am)
		"wes.e":   # GOOD BOY! (or the WHISTLE)
			return m.pet_treat(pid, pw, [0.2, 0.25, 0.3, 0.35][r])
		"wes.r":   # GOOD AS NEW
			return m.pet_raise(pid, int(pw), pos)
		"wes.f":   # THE WHOLE STREET'S DOGS
			var tg2 = target if target != null else kid_at_aim(p, 1 - t, 14.0, 30.0)
			return m.pet_ult(pid, pw, [2, 3, 4][r], tg2)
		"bo.f":   # GIANT BUBBLE: every enemy kid near the spot floats
			var any := false
			for q in m.players():
				if m.teams.get(q.peer_id, -1) == 1 - t and q.knocked <= 0.0 and m._near2(q.global_position, spot, 4.0):
					m.float_kid(q, pw, t, pid)
					any = true
			m.zone_fx(spot, 4.0, 0.8, "bubble")
			if not any:
				m.game.fx("splash", spot + Vector3.UP, 1.5)
		_:
			return "not built"
	return ""


## An ability projectile landed: damage a kid or a toy.
func _ability_hit(pid: int, t: int, tgt, dmg: float, from: Vector3) -> void:
	if tgt == null or not is_instance_valid(tgt):
		return
	if tgt.has_meta("is_player"):
		m.hit_kid(tgt, dmg, t, pid)
	elif m.toys.has(tgt.eid):
		m.hit_toy(tgt.eid, dmg, t, pid, from, false)


## Channels (WALKIE-TALKIE, recall): cancelled by moving or a kid's hit.
func _chan_tick(p, d: Dictionary) -> void:
	var c: Dictionary = d.chan
	if c.is_empty():
		return
	var hv := Vector2(p.linear_velocity.x, p.linear_velocity.z).length()
	var hit_since := false
	for by in d.hitby:
		if float(d.hitby[by]) > float(c.start):
			hit_since = true
	if hv > 1.6 or hit_since or p.knocked > 0.0:
		d.chan = {}
		return
	if m._clock >= float(c.at):
		d.chan = {}
		m.channel_done(p, c)


func channel(pid: int, kind: String, secs: float, data := {}) -> void:
	var d := kid(pid)
	d.chan = data.merged({"kind": kind, "start": m._clock, "at": m._clock + secs, "secs": secs})


# ------------------------------------------------------------------ bots

## A bot's abilities this think: cast what fits the situation (a little slow and clumsy). The mode gives
## the enemy it's fighting (or null).
func bot_cast(p, foe, br: Dictionary) -> void:
	var pid: int = p.peer_id
	var d := kid(pid)
	if int(d.hero) < 0 or p.knocked > 0.0 or p.grab_target != null:
		return
	var t: int = m.teams.get(pid, 0)
	var h := hero_of(pid)
	var pos: Vector3 = p.global_position
	var foes: Array = m.enemies_in(t, pos, Vector3.FORWARD, 7.0, 180.0)
	var kids := 0
	for e in foes:
		if e.has_meta("is_player"):
			kids += 1
	var my_hp: float = float(m.kid_hp.get(pid, 1.0)) / maxf(1.0, max_hp(pid))
	var hurt_mate = null
	var worst := 0.6
	for q in m.players():
		if m.teams.get(q.peer_id, -1) == t and q.global_position.distance_to(pos) < 8.0 and q.knocked <= 0.0:
			var f: float = float(m.kid_hp.get(q.peer_id, 1.0)) / maxf(1.0, max_hp(q.peer_id))
			if f < worst:
				worst = f
				hurt_mate = q
	var fpos: Vector3 = foe.global_position if foe != null and is_instance_valid(foe) else pos
	var to := Vector3(fpos.x - pos.x, 0, fpos.z - pos.z)
	var fdist := to.length()
	var face := to.normalized() if fdist > 0.1 else flat_aim(p)
	var foe_kid: bool = foe != null and is_instance_valid(foe) and foe.has_meta("is_player")
	var order := [3, 0, 1, 2]
	order.shuffle()
	for slot in order:
		if not _ready(pid, slot):
			continue
		var ab := ab_of(h, slot)
		var want := false
		var spot := Vector3.INF
		var tg = null
		match h.id + "." + SLOTS[slot]:
			"kev.q", "finn.q", "sadie.q":
				want = foe != null and fdist < float(ab.r) - 0.5 and (foe_kid or foes.size() >= 3)
			"kev.e":
				want = kids >= 1 and my_hp < 0.8
			"kev.r":
				want = m.enemies_in(t, pos, face, 2.8, 180.0).size() >= (1 if kids >= 1 else 3)
			"kev.f", "finn.f", "bo.f":
				want = kids >= 2 or (foe_kid and fdist < float(ab.r) and float(m.kid_hp.get(foe.peer_id, 999.0)) < 160.0)
				spot = fpos
			"bri.q":
				want = hurt_mate != null and hurt_mate.global_position.distance_to(pos) < 4.5 or my_hp < 0.55
			"bri.e", "bo.e":
				tg = hurt_mate if hurt_mate != null else (p if my_hp < 0.5 and kids >= 1 else null)
				want = tg != null
			"bri.r":
				want = hurt_mate != null or (foe_kid and fdist < 8.0)
				spot = hurt_mate.global_position if hurt_mate != null else fpos
			"bri.f":
				want = hurt_mate != null and worst < 0.35 and kids >= 1
			"sadie.e":
				want = foe_kid and fdist < 9.0 and fdist > 4.0
			"sadie.r", "bo.r", "finn.e":
				want = foe != null and fdist < float(ab.r) and (foe_kid or foes.size() >= 3)
				spot = fpos
			"sadie.f", "bo.q":
				want = foe_kid and fdist < float(ab.r) - 1.0
			"pip.q":
				want = foe != null and fdist < 2.5
			"pip.e":
				want = foe_kid and fdist > 4.0 and fdist < 10.0
			"pip.r", "pip.f":
				want = foe_kid and fdist < float(ab.r) - 0.5
				tg = foe
			"finn.r":
				want = foes.size() >= 2 or foe_kid and fdist < 5.0
			"bea.q":
				want = foe != null and fdist < 5.0 and fdist > 2.0
			"bea.e":
				want = foe != null and fdist < 9.0 or bool(br.get("sieging", false))
				spot = pos + face * 3.0
			"bea.r":
				want = m.toys_near(t, pos, 8.0) >= 3 and foes.size() >= 2
			"bea.f":
				want = kids >= 1 or bool(br.get("sieging", false)) or foes.size() >= 5
			"wes.q":
				want = foe != null and fdist < 11.0
				tg = foe
			"wes.e":
				var card: Array = m.pet_card(pid)
				want = int(card[0]) == 255 or (int(card[0]) < 60 or foes.size() >= 2)
			"wes.r":
				want = m.wrecks_near(pos, 8.0) >= 2 or kids >= 1
			"wes.f":
				want = kids >= 2 or (foe_kid and fdist < 10.0 and float(m.kid_hp.get(foe.peer_id, 999.0)) < 200.0)
				tg = foe if foe_kid else null
		if not want:
			continue
		var aim := face
		if spot != Vector3.INF:
			var s2 := Vector3(spot.x - pos.x, 0, spot.z - pos.z)
			if s2.length() > 0.2:
				aim = s2.normalized()
		p.facing = aim
		var inp: Dictionary = m.game.inputs.get(pid, {})
		inp["a"] = aim
		m.game.inputs[pid] = inp
		if cast(p, slot, spot, tg) == "":
			return


## Bots use their item actives (one a check): BAND-AIDS when hurt and out of a fight, BRACE when hurt in one,
## SOAK at a kid in front, ZOOM to catch a kid or to run home hurt, PATCH UP on a hurt teammate (or itself).
func bot_items(p, foe, br: Dictionary) -> void:
	var pid: int = p.peer_id
	var d := kid(pid)
	if int(d.hero) < 0 or p.knocked > 0.0 or p.grab_target != null:
		return
	var t: int = m.teams.get(pid, 0)
	var pos: Vector3 = p.global_position
	var my_hp: float = float(m.kid_hp.get(pid, 1.0)) / maxf(1.0, max_hp(pid))
	var foe_kid: bool = foe != null and is_instance_valid(foe) and foe.has_meta("is_player")
	var fdist: float = Vector2(foe.global_position.x - pos.x, foe.global_position.z - pos.z).length() if foe_kid else 99.0
	var fighting: bool = foe_kid and fdist < 9.0
	for i in LunchItems.SLOTS:
		var sl: Dictionary = d.items[i]
		if sl.is_empty() or not LunchItems.ITEMS[sl.k].has("active") or m._clock < float(sl.cd):
			continue
		var want := false
		var aim := Vector3.INF
		match str(sl.k):
			"bandaids":
				want = my_hp < 0.55 and not fighting and (d.hots as Array).is_empty()
			"pads":
				want = fighting and my_hp < 0.5
			"squirt":
				want = foe_kid and fdist < 5.5
				aim = foe.global_position if want else aim
			"skates":
				if foe_kid and fdist > 3.0 and fdist < 9.0 and my_hp > 0.5 and str(br.get("do", "")) == "fight":
					want = true
					aim = foe.global_position
				elif bool(br.get("healing", false)) and foe_kid and fdist < 6.0:
					want = true
					aim = pos + (pos - foe.global_position)
			"firstaid":
				var q = null
				var worst := 0.5
				for k2 in m.players():
					if m.teams.get(k2.peer_id, -1) == t and k2 != p and k2.knocked <= 0.0 and k2.global_position.distance_to(pos) < 7.5:
						var f: float = float(m.kid_hp.get(k2.peer_id, 1.0)) / maxf(1.0, max_hp(k2.peer_id))
						if f < worst:
							worst = f
							q = k2
				if q != null:
					want = true
					aim = q.global_position
				elif my_hp < 0.45 and fighting:
					want = true
					aim = pos - Vector3(0, 0, 50)   # (nobody at the crosshair: PATCH UP heals itself)
		if not want:
			continue
		if aim != Vector3.INF:
			var a2 := Vector3(aim.x - pos.x, 0, aim.z - pos.z)
			if a2.length() > 0.2:
				p.facing = a2.normalized()
				var inp: Dictionary = m.game.inputs.get(pid, {})
				inp["a"] = a2.normalized()
				m.game.inputs[pid] = inp
		if LunchItems.use(self, p, i) == "":
			return


func _ready(pid: int, slot: int) -> bool:
	var d := kid(pid)
	return int(d.ranks[slot]) > 0 and m._clock >= float(d.ready[slot]) and float(d.en) >= float(ab_of(hero_of(pid), slot).en)


# ------------------------------------------------------------------ labs

func summary() -> Dictionary:
	var lvs: Array = []
	for pid in k:
		lvs.append(int(k[pid].lv))
	lvs.sort()
	return {"casts": stats.casts, "learned": stats.learned, "attacks": stats.attacks, "levels": lvs}
