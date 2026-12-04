extends RefCounted
## BUILDER RACES for Line Tower Wars and Team Line Tower Wars (WC3 LTW: every player picks a builder at the
## start, a whole tower set of its own). Race 0 is each mode's original backyard set (kept in the mode
## files); races 1-4 live here, written once in solo units (scripts/modes/line_tower_wars.gd's format) and
## converted for Team (team_tower()). Every race fills the same five ROLES (slot 0 cheap maze wall, 1 anti-air,
## 2 splash / main damage, 3 slow / control, 4 the race's special) so bots can maze and upgrade with any of
## them; what the towers do, their damage types, specials and level-4 branches differ.
##
## Specials (both modes' tower code reads these keys; an Array value is per level 1-3):
##   splash r     hits everything near the target (Team: [r, share])
##   slow / pulse pulse = hits every walking pest in range each tick (the kiddie pool); slow = how much
##   chill        slows the pest it hits          chain n   the hit jumps on to n pests
##   back n       bounces pests n tiles back up the path (multi = every pest in range)
##   dot dps      poison / burn: keeps hurting for DOT_T s after the hit (doesn't stack; the strongest wins)
##   stun s       stops the pest for s seconds (heavy pests half, bosses shrug it off)
##   amp f        the pest takes f more damage from everything for AMP_T s (paint, shredded armour)
##   aura f       no attack: gadgets in range hit f harder (workbench)   haste f  ...and shoot f faster
##   gold n       pays n gold every income payout (a WC3 economy tower)

const DOT_T := 3.0
const AMP_T := 3.0
const STUN_IMMUNE := 1.5          # after a stun the pest can't be stunned again for this long
const N := 5                      # races
const SLOTS := 5                  # gadgets per race (Team's backyard set has 4)
const RANDOM := 5                 # the pick card's RANDOM choice
const PICK_T := 20.0              # seconds to pick (a pick ends early once every human has locked in)

## Damage type vs armour, shared by both modes (water / impact / fire / zap were already there; toxic is new).
const MULT := {
	"water": {"plain": 1.0, "ceramic": 0.8, "fur": 1.0, "metal": 1.4},
	"impact": {"plain": 1.0, "ceramic": 1.5, "fur": 0.8, "metal": 0.7},
	"fire": {"plain": 1.2, "ceramic": 0.7, "fur": 1.6, "metal": 0.6},
	"zap": {"plain": 1.0, "ceramic": 0.6, "fur": 1.3, "metal": 1.6},
	"toxic": {"plain": 1.25, "ceramic": 0.5, "fur": 1.3, "metal": 0.9},
}

const RACES := [
	{"id": "backyard", "name": "BACKYARD", "col": Color(0.35, 0.72, 0.4), "tag": "The all-rounder",
		"lines": ["Water, impact and fire", "Slows and bounces pests back", "Launchers hit drones from afar"]},
	{"id": "garden", "name": "GREEN THUMB", "col": Color(0.55, 0.8, 0.25), "tag": "Poison and money",
		"lines": ["Toxic damage that keeps hurting", "Sunflowers pay gold every payout", "Thorns crack gnomes"]},
	{"id": "garage", "name": "GARAGE", "col": Color(0.95, 0.6, 0.15), "tag": "Zaps and tools",
		"lines": ["Chain zaps fry metal and fur", "Paint makes pests take more damage", "Workbench: nearby gadgets hit harder"]},
	{"id": "kitchen", "name": "KITCHEN", "col": Color(0.95, 0.35, 0.3), "tag": "Burns and bonks",
		"lines": ["Fire and burns roast fur", "The frying pan stuns", "The freezer slows hardest"]},
	{"id": "pool", "name": "POOL PARTY", "col": Color(0.3, 0.7, 1.0), "tag": "Range and push",
		"lines": ["Long-range water: shorts metal", "Wave machines push pests back", "Lifeguard: nearby gadgets shoot faster"]},
]

## Races 1-4 (index r - 1): five gadgets each, solo units. cost[i] = price of level i + 1.
const TOWERS := [
	# GREEN THUMB
	[
		{"name": "THORN HEDGE", "tip": "cheap thorny maze wall, cracks gnomes", "cost": [15, 20, 40], "dmg": [7.0, 16.0, 36.0], "cd": [0.75, 0.75, 0.75], "rng": [3.0, 3.3, 3.6], "dt": "impact", "air": false},
		{"name": "BEE HIVE", "tip": "poison stings, hits DRONES", "cost": [35, 60, 110], "dmg": [13.0, 28.0, 62.0], "cd": [0.9, 0.9, 0.85], "rng": [5.2, 5.8, 6.4], "dt": "toxic", "air": true, "dot": [6.0, 13.0, 28.0]},
		{"name": "COMPOST HEAP", "tip": "a stinky cloud: splash poison", "cost": [45, 80, 140], "dmg": [8.0, 17.0, 38.0], "cd": [1.5, 1.5, 1.4], "rng": [3.4, 3.7, 4.0], "dt": "toxic", "air": false, "splash": 1.8, "dot": [5.0, 11.0, 24.0]},
		{"name": "TANGLE VINES", "tip": "tangles every pest nearby (slow)", "cost": [30, 50, 90], "dmg": [3.0, 7.0, 14.0], "cd": [0.25, 0.25, 0.25], "rng": [2.6, 3.0, 3.4], "dt": "impact", "air": false, "pulse": true, "slow": [0.32, 0.45, 0.55]},
		{"name": "SUNFLOWER", "tip": "pays gold every payout, spits seeds (air too)", "cost": [50, 70, 110], "dmg": [8.0, 16.0, 32.0], "cd": [1.0, 1.0, 1.0], "rng": [4.0, 4.4, 4.8], "dt": "impact", "air": true, "gold": [3, 6, 10]},
	],
	# GARAGE
	[
		{"name": "NAIL GUN", "tip": "cheap rapid maze filler", "cost": [15, 20, 40], "dmg": [4.0, 9.0, 20.0], "cd": [0.35, 0.35, 0.35], "rng": [3.0, 3.3, 3.6], "dt": "impact", "air": false},
		{"name": "JUMPER CABLES", "tip": "zaps jump between pests, hits DRONES", "cost": [35, 60, 110], "dmg": [17.0, 38.0, 84.0], "cd": [1.2, 1.2, 1.1], "rng": [5.0, 5.5, 6.0], "dt": "zap", "air": true, "chain": [2, 3, 3]},
		{"name": "PAINT SPRAYER", "tip": "splash paint: pests take more damage", "cost": [45, 80, 140], "dmg": [8.0, 18.0, 40.0], "cd": [1.2, 1.2, 1.1], "rng": [3.6, 3.9, 4.2], "dt": "water", "air": false, "splash": 1.5, "amp": [0.15, 0.2, 0.25]},
		{"name": "OIL SLICK", "tip": "everything nearby slips (slow)", "cost": [30, 50, 90], "dmg": [2.0, 5.0, 10.0], "cd": [0.25, 0.25, 0.25], "rng": [2.6, 3.0, 3.4], "dt": "fire", "air": false, "pulse": true, "slow": [0.36, 0.5, 0.6]},
		{"name": "WORKBENCH", "tip": "no attack: gadgets nearby hit harder", "cost": [60, 90, 140], "dmg": [0.0, 0.0, 0.0], "cd": [1.0, 1.0, 1.0], "rng": [2.8, 3.2, 3.6], "dt": "impact", "air": false, "aura": [0.15, 0.22, 0.3]},
	],
	# KITCHEN
	[
		{"name": "TOASTER", "tip": "cheap maze filler that pops hot toast", "cost": [15, 20, 40], "dmg": [11.0, 24.0, 52.0], "cd": [0.8, 0.8, 0.8], "rng": [3.0, 3.3, 3.6], "dt": "fire", "air": false},
		{"name": "POPCORN POPPER", "tip": "popping splash, hits DRONES", "cost": [35, 60, 110], "dmg": [13.0, 28.0, 60.0], "cd": [0.8, 0.8, 0.75], "rng": [5.2, 5.8, 6.4], "dt": "impact", "air": true, "splash": 1.0},
		{"name": "HOT SAUCE", "tip": "splash that keeps burning", "cost": [45, 80, 140], "dmg": [12.0, 26.0, 56.0], "cd": [1.3, 1.3, 1.25], "rng": [3.6, 3.9, 4.2], "dt": "fire", "air": false, "splash": 1.4, "dot": [7.0, 15.0, 32.0]},
		{"name": "FREEZER", "tip": "freezes every pest nearby (strong slow)", "cost": [30, 50, 90], "dmg": [2.0, 5.0, 10.0], "cd": [0.25, 0.25, 0.25], "rng": [2.4, 2.8, 3.2], "dt": "water", "air": false, "pulse": true, "slow": [0.4, 0.54, 0.64]},
		{"name": "FRYING PAN", "tip": "a big bonk that STUNS", "cost": [45, 75, 120], "dmg": [22.0, 48.0, 100.0], "cd": [2.4, 2.1, 1.8], "rng": [2.6, 2.9, 3.2], "dt": "impact", "air": false, "stun": [0.8, 1.0, 1.2]},
	],
	# POOL PARTY
	[
		{"name": "SQUIRT GUN", "tip": "the cheapest maze wall", "cost": [10, 18, 36], "dmg": [5.0, 12.0, 28.0], "cd": [0.6, 0.6, 0.6], "rng": [3.2, 3.5, 3.8], "dt": "water", "air": false},
		{"name": "SUPER SOAKER", "tip": "very long range, hits DRONES", "cost": [35, 60, 110], "dmg": [30.0, 68.0, 148.0], "cd": [1.5, 1.5, 1.4], "rng": [7.0, 7.8, 8.6], "dt": "water", "air": true},
		{"name": "CANNONBALL", "tip": "off the diving board: a huge splash", "cost": [45, 80, 140], "dmg": [20.0, 44.0, 96.0], "cd": [1.8, 1.8, 1.7], "rng": [3.4, 3.7, 4.0], "dt": "impact", "air": false, "splash": 1.7},
		{"name": "WAVE MACHINE", "tip": "pushes every pest in range back", "cost": [40, 70, 120], "dmg": [6.0, 14.0, 28.0], "cd": [5.0, 4.2, 3.5], "rng": [2.4, 2.7, 3.0], "dt": "water", "air": false, "back": [1, 2, 2], "multi": true},
		{"name": "LIFEGUARD CHAIR", "tip": "no attack: gadgets nearby shoot faster", "cost": [60, 90, 140], "dmg": [0.0, 0.0, 0.0], "cd": [1.0, 1.0, 1.0], "rng": [2.8, 3.2, 3.6], "dt": "water", "air": false, "haste": [0.1, 0.15, 0.2]},
	],
]

## Level-4 branches (two per gadget, behind its RESEARCH). Keys override the gadget's level-3 stats
## (back 0 / pulse false turn a base special off).
const BRANCH := [
	[
		[{"name": "ROSE BUSH", "cost": 120, "dmg": 70.0, "cd": 0.75, "rng": 3.8, "dot": 30.0, "tip": "thorns that keep bleeding"},
		 {"name": "CACTUS", "cost": 120, "dmg": 115.0, "cd": 0.8, "rng": 3.8, "tip": "one big prick at a time"}],
		[{"name": "KILLER BEES", "cost": 200, "dmg": 70.0, "cd": 0.45, "rng": 6.8, "dot": 40.0, "tip": "a swarm: rapid poison, air + ground"},
		 {"name": "HONEY POT", "cost": 200, "dmg": 95.0, "cd": 0.9, "rng": 6.8, "dot": 20.0, "chill": 0.45, "tip": "sticky honey slows what it hits, air too"}],
		[{"name": "MUSHROOM RING", "cost": 240, "dmg": 60.0, "cd": 1.4, "rng": 4.4, "splash": 2.6, "dot": 40.0, "tip": "a huge ring of poison"},
		 {"name": "ROT PILE", "cost": 240, "dmg": 40.0, "cd": 1.2, "rng": 4.2, "splash": 1.8, "dot": 95.0, "tip": "rot: big poison over time"}],
		[{"name": "KUDZU", "cost": 160, "dmg": 18.0, "rng": 4.0, "slow": 0.72, "tip": "smothers everything nearby (big slow)"},
		 {"name": "POISON IVY", "cost": 160, "dmg": 20.0, "rng": 3.6, "slow": 0.45, "dot": 30.0, "dt": "toxic", "tip": "slows and poisons everything nearby"}],
		[{"name": "SUNFLOWER FIELD", "cost": 180, "dmg": 30.0, "gold": 14, "tip": "a whole field: lots of gold"},
		 {"name": "GIANT SUNFLOWER", "cost": 180, "dmg": 110.0, "cd": 0.9, "rng": 6.0, "gold": 8, "tip": "gold and a mean seed spit, air too"}],
	],
	[
		[{"name": "RIVET GUN", "cost": 120, "dmg": 120.0, "cd": 0.9, "rng": 3.8, "tip": "heavy rivets, one at a time"},
		 {"name": "STAPLE GATLING", "cost": 120, "dmg": 22.0, "cd": 0.18, "rng": 3.6, "tip": "a storm of staples"}],
		[{"name": "CAR BATTERY", "cost": 200, "dmg": 110.0, "cd": 1.1, "rng": 6.4, "chain": 5, "tip": "zaps jump to 5 pests, air too"},
		 {"name": "TESLA COIL", "cost": 200, "dmg": 190.0, "cd": 1.3, "rng": 5.6, "chain": 0, "splash": 1.4, "tip": "a big crackling splash, air too"}],
		[{"name": "SPRAY BOOTH", "cost": 240, "dmg": 80.0, "cd": 1.1, "rng": 4.4, "splash": 2.4, "amp": 0.3, "tip": "paints everything: +30% damage taken"},
		 {"name": "SANDBLASTER", "cost": 240, "dmg": 160.0, "cd": 1.1, "rng": 4.4, "splash": 1.5, "amp": 0.2, "dt": "impact", "tip": "strips armour off a crowd"}],
		[{"name": "GREASE FIRE", "cost": 160, "dmg": 40.0, "rng": 3.6, "slow": 0.45, "tip": "slows and burns everything nearby"},
		 {"name": "TAR PIT", "cost": 160, "dmg": 12.0, "rng": 4.0, "slow": 0.75, "tip": "everything nearby sticks (big slow)"}],
		[{"name": "TOOL WALL", "cost": 200, "rng": 4.4, "aura": 0.42, "tip": "every gadget nearby hits much harder"},
		 {"name": "POWER STRIP", "cost": 200, "rng": 4.0, "aura": 0.28, "haste": 0.18, "tip": "gadgets nearby hit harder and faster"}],
	],
	[
		[{"name": "TOASTER OVEN", "cost": 120, "dmg": 100.0, "cd": 0.8, "rng": 3.8, "splash": 0.9, "tip": "hot trays: small splash"},
		 {"name": "WAFFLE IRON", "cost": 120, "dmg": 60.0, "cd": 0.8, "rng": 3.8, "dot": 35.0, "tip": "burns that keep on cooking"}],
		[{"name": "KETTLE CORN", "cost": 200, "dmg": 90.0, "cd": 0.7, "rng": 6.8, "splash": 1.8, "tip": "a sweet big splash, air + ground"},
		 {"name": "COTTON CANDY", "cost": 200, "dmg": 80.0, "cd": 0.8, "rng": 6.8, "dt": "water", "chill": 0.45, "tip": "sticky fluff slows what it hits, air too"}],
		[{"name": "GHOST PEPPER", "cost": 240, "dmg": 60.0, "cd": 1.3, "rng": 4.4, "dot": 110.0, "tip": "a burn that won't quit"},
		 {"name": "FLAMBE", "cost": 240, "dmg": 140.0, "cd": 1.3, "rng": 4.4, "splash": 2.4, "dot": 30.0, "tip": "a whoosh of fire: huge splash"}],
		[{"name": "DEEP FREEZE", "cost": 160, "dmg": 14.0, "rng": 3.4, "slow": 0.78, "tip": "nearly freezes everything nearby"},
		 {"name": "ICE MAKER", "cost": 160, "dmg": 42.0, "rng": 3.6, "slow": 0.5, "tip": "slows and pelts everything nearby"}],
		[{"name": "CAST IRON", "cost": 200, "dmg": 210.0, "cd": 1.8, "rng": 3.4, "stun": 1.8, "tip": "a huge bonk: long stun"},
		 {"name": "WOK", "cost": 200, "dmg": 90.0, "cd": 2.0, "rng": 3.4, "stun": 1.0, "splash": 1.6, "tip": "a sweeping bonk: stuns a crowd"}],
	],
	[
		[{"name": "WATER BLASTER", "cost": 110, "dmg": 92.0, "cd": 0.6, "rng": 4.2, "tip": "a hard steady stream"},
		 {"name": "SPRAY PARK", "cost": 110, "dmg": 32.0, "cd": 0.5, "rng": 4.0, "splash": 1.2, "tip": "sprays a crowd"}],
		[{"name": "HYDRO CANNON", "cost": 200, "dmg": 300.0, "cd": 1.6, "rng": 9.4, "tip": "huge range, huge blast, air too"},
		 {"name": "BALLOON MORTAR", "cost": 200, "dmg": 150.0, "cd": 1.4, "rng": 8.6, "splash": 1.5, "tip": "lobbed balloons: splash, air too"}],
		[{"name": "BELLY FLOP", "cost": 240, "dmg": 200.0, "cd": 1.8, "rng": 4.2, "splash": 2.8, "tip": "a gigantic splash"},
		 {"name": "DEPTH CHARGE", "cost": 240, "dmg": 120.0, "cd": 1.5, "rng": 4.2, "splash": 2.0, "stun": 0.6, "tip": "a splash that stuns"}],
		[{"name": "TSUNAMI", "cost": 200, "dmg": 40.0, "cd": 3.0, "rng": 3.2, "back": 4, "tip": "pushes every pest in range far back"},
		 {"name": "LAZY RIVER", "cost": 200, "dmg": 18.0, "cd": 0.25, "rng": 3.6, "back": 0, "multi": false, "pulse": true, "slow": 0.7, "tip": "everything nearby drifts (big slow)"}],
		[{"name": "HEAD LIFEGUARD", "cost": 200, "rng": 4.4, "haste": 0.35, "tip": "gadgets nearby shoot much faster"},
		 {"name": "SNACK BAR", "cost": 200, "rng": 3.6, "haste": 0.2, "gold": 6, "tip": "faster gadgets nearby, and gold"}],
	],
]

const RESEARCH := [[120, 180, 200, 150, 220], [120, 180, 200, 150, 200], [120, 180, 200, 150, 180], [120, 180, 200, 150, 200]]


## A race-1..4 gadget in Team units: the Team's pests carry about twice the HP per gold and its towers about
## 1.7x the damage per gold, with scalar ranges / rates (Team's TOWERS format: rate, rng, blurb; splash
## [radius, share]).
static func team_tower(t: Dictionary) -> Dictionary:
	var out := {"name": t.name, "blurb": t.tip, "air": t.air, "dt": t.dt}
	var c: Array = []
	for v in t.cost:
		c.append(maxi(10, int(round(float(v) * 0.85 / 5.0)) * 5))
	out.cost = c
	var d: Array = []
	for v in t.dmg:
		d.append(snappedf(float(v) * 1.7, 0.1))
	out.dmg = d
	out.rate = t.cd
	out.rng = snappedf(float(t.rng[1]) * 1.05, 0.05)
	for key in t:
		if key in ["name", "tip", "air", "dt", "cost", "dmg", "cd", "rng"]:
			continue
		out[key] = _team_val(key, t[key])
	return out


static func team_branch(b: Dictionary) -> Dictionary:
	var out := {}
	for key in b:
		match key:
			"tip":
				out.blurb = b.tip
			"cost":
				out.cost = maxi(10, int(round(float(b.cost) * 0.85 / 5.0)) * 5)
			"dmg":
				out.dmg = snappedf(float(b.dmg) * 1.7, 0.1)
			"cd":
				out.rate = b.cd
			"rng":
				out.rng = snappedf(float(b.rng) * 1.05, 0.05)
			_:
				out[key] = _team_val(key, b[key])
	return out


static func _team_val(key: String, v):
	match key:
		"dot":
			if v is Array:
				return (v as Array).map(func(x): return float(x) * 1.7)
			return float(v) * 1.7
		"splash":
			return [float(v) * 1.05, 0.6] if float(v) > 0.0 else [0.0, 0.0]
	return v


## Tooltip lines for the race specials (both modes' tower tips add these).
static func special_lines(S: Dictionary) -> Array:
	var out: Array = []
	if float(S.get("dot", 0.0)) > 0.0:
		out.append("%s: %d damage a second for %d s" % ["Burns" if str(S.dt) == "fire" else "Poisons", int(S.dot), int(DOT_T)])
	if float(S.get("stun", 0.0)) > 0.0:
		out.append("Stuns %.1f s (heavy pests half, bosses never)" % float(S.stun))
	if float(S.get("amp", 0.0)) > 0.0:
		out.append("Painted pests take +%d%% damage for %d s" % [int(float(S.amp) * 100), int(AMP_T)])
	if float(S.get("aura", 0.0)) > 0.0:
		out.append("Aura: gadgets in range hit +%d%% harder" % int(float(S.aura) * 100))
	if float(S.get("haste", 0.0)) > 0.0:
		out.append("Aura: gadgets in range shoot +%d%% faster" % int(float(S.haste) * 100))
	if int(S.get("gold", 0)) > 0:
		out.append("+$%d every income payout" % int(S.gold))
	return out


## Does this gadget shoot at all (auras and pure economy don't)?
static func shoots(S: Dictionary) -> bool:
	return float(S.get("dmg", 0.0)) > 0.0


# ------------------------------------------------------------------ looks (both modes)
## Parts in Build.add_parts' format, standing on the ground (y = 0), about one 1.2 m tile. Solo scales them
## per level; Team adds its collider, team plate and pips.

static func _b(s: Vector3, o: Vector3, c: Color, rot := Vector3.ZERO) -> Dictionary:
	return {"size": s, "offset": o, "color": c, "rot": rot, "nocol": true}


static func _c(r: float, h: float, o: Vector3, c: Color, rot := Vector3.ZERO) -> Dictionary:
	return {"shape": "cyl", "radius": r, "height": h, "offset": o, "color": c, "rot": rot, "nocol": true}


static func _s(r: float, o: Vector3, c: Color) -> Dictionary:
	return {"shape": "sphere", "radius": r, "offset": o, "color": c, "nocol": true}


const LEAF := Color(0.22, 0.55, 0.22)
const DIRT := Color(0.42, 0.3, 0.2)
const STEEL := Color(0.62, 0.64, 0.68)
const DARK := Color(0.16, 0.16, 0.18)
const CHROME := Color(0.85, 0.86, 0.9)
const WHITE := Color(0.94, 0.94, 0.92)


## Race r (1-4), slot s (0-4): the gadget's model.
static func parts(r: int, s: int) -> Array:
	match [r, s]:
		[1, 0]:   # thorn hedge: a dark hedge block with thorns
			return [_b(Vector3(1.05, 0.55, 1.05), Vector3(0, 0.3, 0), Color(0.17, 0.4, 0.17)),
				_s(0.08, Vector3(0.3, 0.62, 0.2), Color(0.85, 0.2, 0.3)), _s(0.08, Vector3(-0.25, 0.62, -0.3), Color(0.85, 0.2, 0.3)),
				_b(Vector3(0.05, 0.18, 0.05), Vector3(0.5, 0.45, 0.0), Color(0.75, 0.7, 0.45), Vector3(0, 0, -50)),
				_b(Vector3(0.05, 0.18, 0.05), Vector3(-0.5, 0.45, 0.2), Color(0.75, 0.7, 0.45), Vector3(0, 0, 50))]
		[1, 1]:   # bee hive: a striped dome on a post
			return [_c(0.06, 0.55, Vector3(0, 0.28, 0), DIRT),
				_c(0.36, 0.22, Vector3(0, 0.62, 0), Color(0.95, 0.75, 0.2)), _c(0.33, 0.2, Vector3(0, 0.82, 0), Color(0.85, 0.6, 0.15)),
				_c(0.26, 0.18, Vector3(0, 1.0, 0), Color(0.95, 0.75, 0.2)), _s(0.1, Vector3(0, 0.62, -0.34), DARK),
				_s(0.06, Vector3(0.35, 1.1, 0.1), Color(1.0, 0.85, 0.1)), _s(0.06, Vector3(-0.3, 1.2, -0.1), Color(1.0, 0.85, 0.1))]
		[1, 2]:   # compost heap: a brown mound in a slatted bin, green stink
			return [_b(Vector3(1.0, 0.45, 0.08), Vector3(0, 0.23, 0.46), Color(0.55, 0.4, 0.25)), _b(Vector3(1.0, 0.45, 0.08), Vector3(0, 0.23, -0.46), Color(0.55, 0.4, 0.25)),
				_b(Vector3(0.08, 0.45, 1.0), Vector3(0.46, 0.23, 0), Color(0.55, 0.4, 0.25)), _b(Vector3(0.08, 0.45, 1.0), Vector3(-0.46, 0.23, 0), Color(0.55, 0.4, 0.25)),
				_s(0.42, Vector3(0, 0.42, 0), Color(0.35, 0.25, 0.15)), _s(0.2, Vector3(0.1, 0.95, 0), Color(0.55, 0.85, 0.3, 1.0))]
		[1, 3]:   # tangle vines: a low green tangle with curls
			return [_c(0.55, 0.12, Vector3(0, 0.06, 0), Color(0.2, 0.45, 0.18)),
				_c(0.06, 0.6, Vector3(0.25, 0.3, 0.2), LEAF, Vector3(25, 0, 15)), _c(0.06, 0.6, Vector3(-0.25, 0.3, -0.1), LEAF, Vector3(-20, 0, -25)),
				_c(0.06, 0.55, Vector3(0.0, 0.3, -0.3), LEAF, Vector3(30, 0, 0)),
				_s(0.12, Vector3(0.35, 0.58, 0.3), Color(0.3, 0.7, 0.25)), _s(0.12, Vector3(-0.35, 0.55, -0.2), Color(0.3, 0.7, 0.25))]
		[1, 4]:   # sunflower: a tall stalk, a yellow face with a brown middle
			return [_c(0.25, 0.25, Vector3(0, 0.13, 0), Color(0.75, 0.4, 0.25)), _c(0.05, 1.0, Vector3(0, 0.75, 0), LEAF),
				_b(Vector3(0.25, 0.04, 0.12), Vector3(0.14, 0.7, 0), LEAF, Vector3(0, 0, 25)),
				_c(0.34, 0.06, Vector3(0, 1.3, -0.05), Color(1.0, 0.82, 0.1), Vector3(70, 0, 0)), _c(0.16, 0.08, Vector3(0, 1.3, -0.09), Color(0.4, 0.25, 0.1), Vector3(70, 0, 0))]
		[2, 0]:   # nail gun: a red tool box with a nail gun on it
			return [_b(Vector3(1.0, 0.45, 0.8), Vector3(0, 0.23, 0), Color(0.8, 0.15, 0.12)), _b(Vector3(1.0, 0.05, 0.8), Vector3(0, 0.47, 0), STEEL),
				_b(Vector3(0.18, 0.2, 0.5), Vector3(0, 0.62, -0.05), Color(0.95, 0.6, 0.1)), _b(Vector3(0.12, 0.28, 0.12), Vector3(0, 0.55, 0.2), DARK),
				_c(0.04, 0.2, Vector3(0, 0.62, -0.38), STEEL, Vector3(90, 0, 0))]
		[2, 1]:   # jumper cables: a car battery with red / black clamps up on posts
			return [_b(Vector3(0.7, 0.5, 0.5), Vector3(0, 0.25, 0), Color(0.15, 0.15, 0.17)), _b(Vector3(0.7, 0.06, 0.5), Vector3(0, 0.53, 0), Color(0.95, 0.6, 0.15)),
				_c(0.04, 0.6, Vector3(0.2, 0.85, 0), Color(0.85, 0.15, 0.1)), _c(0.04, 0.6, Vector3(-0.2, 0.85, 0), DARK),
				_b(Vector3(0.14, 0.12, 0.2), Vector3(0.2, 1.2, 0), Color(0.9, 0.2, 0.15)), _b(Vector3(0.14, 0.12, 0.2), Vector3(-0.2, 1.2, 0), Color(0.25, 0.25, 0.27)),
				_s(0.07, Vector3(0, 1.3, 0), Color(0.6, 0.85, 1.0))]
		[2, 2]:   # paint sprayer: a paint can with a spray gun, splats
			return [_c(0.3, 0.55, Vector3(0, 0.28, 0), Color(0.85, 0.85, 0.9)), _c(0.31, 0.12, Vector3(0, 0.36, 0), Color(0.3, 0.55, 1.0)),
				_b(Vector3(0.12, 0.3, 0.12), Vector3(0, 0.7, 0), DARK), _b(Vector3(0.12, 0.1, 0.45), Vector3(0, 0.85, -0.15), Color(0.95, 0.6, 0.1)),
				_c(0.35, 0.02, Vector3(0.25, 0.01, 0.3), Color(1.0, 0.3, 0.6)), _c(0.25, 0.02, Vector3(-0.3, 0.01, -0.25), Color(0.3, 0.9, 0.4))]
		[2, 3]:   # oil slick: a black puddle and a tipped oil drum
			return [_c(0.56, 0.03, Vector3(0, 0.02, 0), Color(0.08, 0.08, 0.1)), _c(0.25, 0.6, Vector3(0.2, 0.25, 0.1), Color(0.2, 0.35, 0.6), Vector3(0, 0, 80)),
				_c(0.26, 0.04, Vector3(0.2, 0.25, 0.1), Color(0.75, 0.75, 0.8), Vector3(0, 0, 80)), _s(0.1, Vector3(-0.3, 0.06, -0.2), Color(0.2, 0.15, 0.3))]
		[2, 4]:   # workbench: a wooden bench with a vise and tools hanging
			return [_b(Vector3(1.0, 0.08, 0.6), Vector3(0, 0.6, 0), Color(0.7, 0.5, 0.3)),
				_b(Vector3(0.08, 0.6, 0.08), Vector3(0.42, 0.3, 0.24), Color(0.5, 0.35, 0.2)), _b(Vector3(0.08, 0.6, 0.08), Vector3(-0.42, 0.3, 0.24), Color(0.5, 0.35, 0.2)),
				_b(Vector3(0.08, 0.6, 0.08), Vector3(0.42, 0.3, -0.24), Color(0.5, 0.35, 0.2)), _b(Vector3(0.08, 0.6, 0.08), Vector3(-0.42, 0.3, -0.24), Color(0.5, 0.35, 0.2)),
				_b(Vector3(0.2, 0.18, 0.18), Vector3(0.3, 0.73, 0.1), STEEL), _b(Vector3(1.0, 0.6, 0.05), Vector3(0, 0.95, -0.3), Color(0.55, 0.45, 0.35)),
				_b(Vector3(0.06, 0.3, 0.04), Vector3(-0.25, 1.0, -0.26), Color(0.9, 0.2, 0.15)), _b(Vector3(0.06, 0.3, 0.04), Vector3(0.0, 1.0, -0.26), Color(0.95, 0.75, 0.15))]
		[3, 0]:   # toaster: a chrome box with two slices poking up
			return [_b(Vector3(0.7, 0.5, 0.45), Vector3(0, 0.25, 0), CHROME), _b(Vector3(0.72, 0.08, 0.47), Vector3(0, 0.04, 0), DARK),
				_b(Vector3(0.22, 0.25, 0.06), Vector3(0.14, 0.58, 0), Color(0.85, 0.6, 0.3)), _b(Vector3(0.22, 0.25, 0.06), Vector3(-0.14, 0.58, 0), Color(0.85, 0.6, 0.3)),
				_b(Vector3(0.06, 0.12, 0.04), Vector3(0.38, 0.3, 0), DARK)]
		[3, 1]:   # popcorn popper: a red cart with a glass box of popcorn
			return [_b(Vector3(0.6, 0.45, 0.6), Vector3(0, 0.23, 0), Color(0.85, 0.15, 0.12)), _b(Vector3(0.56, 0.5, 0.56), Vector3(0, 0.72, 0), Color(0.85, 0.92, 1.0, 1.0)),
				_s(0.18, Vector3(0.05, 0.6, 0.05), Color(1.0, 0.95, 0.7)), _s(0.12, Vector3(-0.12, 0.72, -0.1), Color(1.0, 0.95, 0.7)),
				_b(Vector3(0.66, 0.1, 0.66), Vector3(0, 1.02, 0), Color(0.85, 0.15, 0.12)), _c(0.08, 0.15, Vector3(0, 1.13, 0), Color(1.0, 0.85, 0.2))]
		[3, 2]:   # hot sauce: a tall red bottle with a green cap
			return [_c(0.24, 0.7, Vector3(0, 0.35, 0), Color(0.85, 0.12, 0.1)), _c(0.1, 0.3, Vector3(0, 0.85, 0), Color(0.85, 0.12, 0.1)),
				_c(0.11, 0.12, Vector3(0, 1.05, 0), Color(0.2, 0.6, 0.25)), _b(Vector3(0.3, 0.25, 0.02), Vector3(0, 0.38, -0.24), WHITE),
				_s(0.06, Vector3(0, 0.38, -0.26), Color(1.0, 0.5, 0.1))]
		[3, 3]:   # freezer: a white chest freezer with frost on top
			return [_b(Vector3(1.0, 0.6, 0.7), Vector3(0, 0.3, 0), WHITE), _b(Vector3(1.02, 0.06, 0.72), Vector3(0, 0.62, 0), Color(0.8, 0.85, 0.9)),
				_b(Vector3(0.3, 0.05, 0.05), Vector3(0, 0.5, -0.37), STEEL), _s(0.12, Vector3(0.25, 0.68, 0.1), Color(0.75, 0.92, 1.0)),
				_s(0.09, Vector3(-0.3, 0.67, -0.1), Color(0.75, 0.92, 1.0))]
		[3, 4]:   # frying pan: a big black pan on a stand, handle up
			return [_c(0.08, 0.5, Vector3(0, 0.25, 0), DARK), _c(0.42, 0.08, Vector3(0, 0.55, 0), Color(0.12, 0.12, 0.13), Vector3(-25, 0, 0)),
				_c(0.36, 0.02, Vector3(0, 0.6, 0.02), Color(0.3, 0.3, 0.32), Vector3(-25, 0, 0)),
				_b(Vector3(0.08, 0.06, 0.55), Vector3(0, 0.75, 0.6), Color(0.45, 0.3, 0.2), Vector3(-25, 0, 0))]
		[4, 0]:   # squirt gun: a little orange water pistol on a float
			return [_c(0.45, 0.14, Vector3(0, 0.07, 0), Color(0.3, 0.75, 1.0)), _b(Vector3(0.16, 0.22, 0.4), Vector3(0, 0.3, 0), Color(1.0, 0.55, 0.1)),
				_b(Vector3(0.12, 0.3, 0.12), Vector3(0, 0.18, 0.18), Color(0.2, 0.65, 0.3)), _c(0.05, 0.15, Vector3(0, 0.32, -0.27), Color(1.0, 0.85, 0.2), Vector3(90, 0, 0))]
		[4, 1]:   # super soaker: a big green blaster with a tank, up on a tripod
			return [_c(0.04, 0.8, Vector3(0.2, 0.4, 0), STEEL, Vector3(0, 0, 15)), _c(0.04, 0.8, Vector3(-0.2, 0.4, 0), STEEL, Vector3(0, 0, -15)),
				_b(Vector3(0.22, 0.22, 0.85), Vector3(0, 0.88, -0.05), Color(0.25, 0.75, 0.3)), _c(0.16, 0.35, Vector3(0, 1.1, 0.15), Color(1.0, 0.85, 0.2)),
				_c(0.06, 0.25, Vector3(0, 0.88, -0.55), Color(1.0, 0.45, 0.1), Vector3(90, 0, 0))]
		[4, 2]:   # cannonball: a diving board on a blue block
			return [_b(Vector3(0.6, 0.5, 0.6), Vector3(0, 0.25, 0.2), Color(0.3, 0.55, 0.95)), _b(Vector3(0.3, 0.05, 1.0), Vector3(0, 0.55, -0.15), WHITE, Vector3(-6, 0, 0)),
				_b(Vector3(0.06, 0.3, 0.06), Vector3(0.18, 0.7, 0.4), CHROME), _b(Vector3(0.06, 0.3, 0.06), Vector3(-0.18, 0.7, 0.4), CHROME),
				_s(0.15, Vector3(0, 0.75, -0.5), Color(0.15, 0.15, 0.2))]
		[4, 3]:   # wave machine: a blue box with a curling white wave
			return [_b(Vector3(0.9, 0.35, 0.6), Vector3(0, 0.18, 0), Color(0.15, 0.45, 0.85)), _c(0.3, 0.8, Vector3(0, 0.55, 0), Color(0.4, 0.75, 1.0), Vector3(0, 0, 90)),
				_c(0.2, 0.82, Vector3(0, 0.62, -0.08), WHITE, Vector3(0, 0, 90)), _b(Vector3(0.2, 0.15, 0.1), Vector3(0.3, 0.3, 0.32), Color(1.0, 0.85, 0.2))]
		[4, 4]:   # lifeguard chair: a tall white chair with a red cross and a whistle
			return [_b(Vector3(0.07, 1.2, 0.07), Vector3(0.3, 0.6, 0.25), WHITE), _b(Vector3(0.07, 1.2, 0.07), Vector3(-0.3, 0.6, 0.25), WHITE),
				_b(Vector3(0.07, 1.2, 0.07), Vector3(0.3, 0.6, -0.25), WHITE), _b(Vector3(0.07, 1.2, 0.07), Vector3(-0.3, 0.6, -0.25), WHITE),
				_b(Vector3(0.7, 0.08, 0.6), Vector3(0, 1.2, 0), WHITE), _b(Vector3(0.7, 0.45, 0.06), Vector3(0, 1.45, 0.28), Color(0.9, 0.2, 0.15)),
				_b(Vector3(0.2, 0.06, 0.02), Vector3(0, 1.48, 0.25), WHITE), _b(Vector3(0.06, 0.2, 0.02), Vector3(0, 1.48, 0.25), WHITE),
				_c(0.25, 0.08, Vector3(0, 0.3, 0), Color(1.0, 0.85, 0.2), Vector3(90, 0, 0))]
	return [_b(Vector3(0.8, 0.8, 0.8), Vector3(0, 0.4, 0), Color.MAGENTA)]


## What a level-4 branch adds on top (so a maze reads at a glance), same frame as parts().
static func branch_parts(r: int, s: int, b: int) -> Array:
	match [r, s, b]:
		[1, 0, 0]:
			return [_s(0.14, Vector3(0.2, 0.7, 0.1), Color(0.95, 0.15, 0.3)), _s(0.14, Vector3(-0.2, 0.72, -0.15), Color(0.95, 0.15, 0.3)), _s(0.12, Vector3(0, 0.75, 0.3), Color(1.0, 0.5, 0.65))]
		[1, 0, 1]:
			return [_c(0.16, 0.7, Vector3(0, 0.9, 0), Color(0.3, 0.6, 0.3)), _c(0.08, 0.3, Vector3(0.22, 0.95, 0), Color(0.3, 0.6, 0.3), Vector3(0, 0, -60))]
		[1, 1, 0]:
			return [_s(0.08, Vector3(0.4, 1.3, 0.2), DARK), _s(0.08, Vector3(-0.4, 1.35, 0.0), DARK), _s(0.08, Vector3(0.1, 1.45, -0.3), DARK), _s(0.08, Vector3(-0.1, 1.5, 0.3), Color(1, 0.85, 0.1))]
		[1, 1, 1]:
			return [_c(0.2, 0.25, Vector3(0, 1.2, 0), Color(0.95, 0.65, 0.1)), _c(0.22, 0.04, Vector3(0, 1.33, 0), Color(0.7, 0.4, 0.15))]
		[1, 2, 0]:
			return [_c(0.1, 0.25, Vector3(0.38, 0.6, 0.38), WHITE), _s(0.16, Vector3(0.38, 0.75, 0.38), Color(0.85, 0.15, 0.1)),
				_c(0.1, 0.25, Vector3(-0.38, 0.6, -0.38), WHITE), _s(0.16, Vector3(-0.38, 0.75, -0.38), Color(0.85, 0.15, 0.1))]
		[1, 2, 1]:
			return [_s(0.3, Vector3(0, 1.0, 0), Color(0.45, 0.7, 0.2)), _s(0.12, Vector3(0.15, 1.3, 0), Color(0.6, 0.8, 0.3))]
		[1, 3, 0]:
			return [_s(0.3, Vector3(0.2, 0.5, 0.1), Color(0.15, 0.5, 0.15)), _s(0.28, Vector3(-0.25, 0.48, -0.15), Color(0.2, 0.55, 0.2))]
		[1, 3, 1]:
			return [_b(Vector3(0.22, 0.05, 0.16), Vector3(0.2, 0.62, 0.2), Color(0.2, 0.75, 0.2), Vector3(0, 30, 20)), _b(Vector3(0.22, 0.05, 0.16), Vector3(-0.2, 0.6, -0.15), Color(0.6, 0.15, 0.15), Vector3(0, -30, -20)), _b(Vector3(0.22, 0.05, 0.16), Vector3(0.0, 0.66, -0.3), Color(0.2, 0.75, 0.2))]
		[1, 4, 0]:
			return [_c(0.04, 0.7, Vector3(0.4, 0.45, 0.3), LEAF), _c(0.18, 0.05, Vector3(0.4, 0.82, 0.3), Color(1.0, 0.82, 0.1), Vector3(70, 0, 0)),
				_c(0.04, 0.7, Vector3(-0.4, 0.45, 0.3), LEAF), _c(0.18, 0.05, Vector3(-0.4, 0.82, 0.3), Color(1.0, 0.82, 0.1), Vector3(70, 0, 0))]
		[1, 4, 1]:
			return [_c(0.5, 0.06, Vector3(0, 1.32, -0.03), Color(1.0, 0.7, 0.05), Vector3(70, 0, 0))]
		[2, 0, 0]:
			return [_c(0.08, 0.35, Vector3(0, 0.75, -0.3), STEEL, Vector3(90, 0, 0)), _b(Vector3(0.28, 0.22, 0.25), Vector3(0, 0.78, 0.05), Color(0.9, 0.75, 0.15))]
		[2, 0, 1]:
			return [_c(0.14, 0.4, Vector3(0, 0.75, -0.2), DARK, Vector3(90, 0, 0)), _c(0.05, 0.42, Vector3(0.07, 0.75, -0.2), STEEL, Vector3(90, 0, 0)), _c(0.05, 0.42, Vector3(-0.07, 0.75, -0.2), STEEL, Vector3(90, 0, 0))]
		[2, 1, 0]:
			return [_b(Vector3(0.8, 0.3, 0.55), Vector3(0, 0.15, 0), Color(0.15, 0.3, 0.6)), _s(0.1, Vector3(0, 1.4, 0), Color(0.5, 0.8, 1.0))]
		[2, 1, 1]:
			return [_c(0.12, 0.7, Vector3(0, 1.35, 0), Color(0.75, 0.5, 0.25)), _s(0.2, Vector3(0, 1.8, 0), Color(0.6, 0.85, 1.0)), _c(0.25, 0.05, Vector3(0, 1.5, 0), CHROME)]
		[2, 2, 0]:
			return [_b(Vector3(1.0, 0.9, 0.06), Vector3(0, 0.45, 0.48), Color(0.95, 0.95, 0.95, 1.0)), _b(Vector3(0.3, 0.3, 0.05), Vector3(0.2, 0.55, 0.5), Color(1.0, 0.3, 0.6))]
		[2, 2, 1]:
			return [_c(0.15, 0.5, Vector3(0.35, 0.3, 0.3), Color(0.85, 0.75, 0.55)), _b(Vector3(0.1, 0.1, 0.5), Vector3(0, 0.95, -0.3), STEEL)]
		[2, 3, 0]:
			return [_s(0.16, Vector3(-0.2, 0.2, 0), Color(1.0, 0.5, 0.1)), _s(0.12, Vector3(-0.35, 0.28, 0.15), Color(1.0, 0.8, 0.2)), _s(0.1, Vector3(-0.1, 0.3, -0.25), Color(1.0, 0.4, 0.1))]
		[2, 3, 1]:
			return [_c(0.6, 0.08, Vector3(0, 0.05, 0), Color(0.05, 0.05, 0.05)), _s(0.12, Vector3(-0.2, 0.1, 0.25), Color(0.1, 0.1, 0.1))]
		[2, 4, 0]:
			return [_b(Vector3(1.0, 0.9, 0.06), Vector3(0, 1.2, -0.35), Color(0.35, 0.55, 0.35)), _b(Vector3(0.08, 0.35, 0.04), Vector3(0.3, 1.25, -0.3), STEEL), _b(Vector3(0.25, 0.08, 0.04), Vector3(-0.3, 1.35, -0.3), Color(0.9, 0.2, 0.15))]
		[2, 4, 1]:
			return [_b(Vector3(0.6, 0.1, 0.16), Vector3(0, 0.7, 0.15), Color(0.95, 0.95, 0.9)), _s(0.05, Vector3(0.22, 0.77, 0.15), Color(1.0, 0.2, 0.2)), _c(0.03, 0.6, Vector3(-0.3, 0.4, 0.25), DARK)]
		[3, 0, 0]:
			return [_b(Vector3(0.85, 0.35, 0.55), Vector3(0, 0.75, 0), DARK), _b(Vector3(0.5, 0.2, 0.04), Vector3(0, 0.75, -0.28), Color(1.0, 0.55, 0.15))]
		[3, 0, 1]:
			return [_b(Vector3(0.6, 0.06, 0.45), Vector3(0, 0.78, 0), Color(0.95, 0.75, 0.35)), _b(Vector3(0.6, 0.06, 0.45), Vector3(0, 0.84, 0), Color(0.85, 0.6, 0.25))]
		[3, 1, 0]:
			return [_s(0.2, Vector3(0, 1.25, 0), Color(0.95, 0.75, 0.35)), _s(0.12, Vector3(0.18, 1.2, 0.1), Color(1.0, 0.9, 0.6))]
		[3, 1, 1]:
			return [_c(0.03, 0.4, Vector3(0, 1.3, 0), WHITE), _s(0.25, Vector3(0, 1.55, 0), Color(1.0, 0.6, 0.8))]
		[3, 2, 0]:
			return [_b(Vector3(0.15, 0.4, 0.1), Vector3(0, 1.25, 0), Color(0.9, 0.9, 0.9)), _s(0.14, Vector3(0, 1.45, 0), WHITE), _s(0.04, Vector3(0.05, 1.48, -0.13), DARK)]
		[3, 2, 1]:
			return [_s(0.2, Vector3(0, 1.3, 0), Color(1.0, 0.5, 0.1)), _s(0.13, Vector3(0, 1.5, 0), Color(1.0, 0.85, 0.2))]
		[3, 3, 0]:
			return [_s(0.18, Vector3(0.2, 0.75, 0.15), Color(0.7, 0.9, 1.0)), _s(0.15, Vector3(-0.25, 0.73, -0.1), Color(0.7, 0.9, 1.0)), _s(0.12, Vector3(0.0, 0.8, -0.2), WHITE)]
		[3, 3, 1]:
			return [_b(Vector3(0.18, 0.18, 0.18), Vector3(0.2, 0.75, 0.1), Color(0.75, 0.92, 1.0), Vector3(20, 30, 0)), _b(Vector3(0.18, 0.18, 0.18), Vector3(-0.15, 0.75, -0.15), Color(0.75, 0.92, 1.0), Vector3(-20, 10, 15))]
		[3, 4, 0]:
			return [_c(0.5, 0.1, Vector3(0, 0.6, 0), Color(0.08, 0.08, 0.08), Vector3(-25, 0, 0))]
		[3, 4, 1]:
			return [_s(0.4, Vector3(0, 0.75, 0), Color(0.2, 0.2, 0.22)), _b(Vector3(0.08, 0.06, 0.5), Vector3(0.45, 0.85, 0), Color(0.45, 0.3, 0.2), Vector3(0, 90, 0))]
		[4, 0, 0]:
			return [_c(0.16, 0.35, Vector3(0, 0.55, 0.05), Color(0.3, 0.5, 1.0)), _c(0.07, 0.3, Vector3(0, 0.4, -0.4), Color(0.2, 0.2, 0.25), Vector3(90, 0, 0))]
		[4, 0, 1]:
			return [_c(0.04, 0.6, Vector3(0.3, 0.3, 0.3), Color(1.0, 0.85, 0.2)), _s(0.12, Vector3(0.3, 0.65, 0.3), Color(0.4, 0.8, 1.0)), _c(0.04, 0.6, Vector3(-0.3, 0.3, -0.3), Color(1.0, 0.3, 0.5)), _s(0.12, Vector3(-0.3, 0.65, -0.3), Color(0.4, 0.8, 1.0))]
		[4, 1, 0]:
			return [_c(0.13, 0.7, Vector3(0, 1.0, -0.3), Color(0.2, 0.3, 0.75), Vector3(90, 0, 0)), _c(0.2, 0.4, Vector3(0, 1.3, 0.2), Color(0.3, 0.55, 1.0))]
		[4, 1, 1]:
			return [_s(0.2, Vector3(0, 1.3, 0), Color(1.0, 0.3, 0.5)), _s(0.16, Vector3(0.25, 1.2, 0.1), Color(0.3, 0.85, 0.4))]
		[4, 2, 0]:
			return [_b(Vector3(0.35, 0.05, 1.2), Vector3(0, 0.95, -0.2), Color(0.95, 0.85, 0.2), Vector3(-6, 0, 0)), _b(Vector3(0.06, 0.4, 0.06), Vector3(0, 0.75, 0.3), CHROME)]
		[4, 2, 1]:
			return [_s(0.25, Vector3(0, 0.85, -0.5), DARK), _c(0.04, 0.25, Vector3(0, 1.1, -0.5), Color(1.0, 0.5, 0.1))]
		[4, 3, 0]:
			return [_c(0.38, 0.9, Vector3(0, 0.95, 0), Color(0.25, 0.6, 1.0), Vector3(0, 0, 90)), _c(0.25, 0.92, Vector3(0, 1.05, -0.1), WHITE, Vector3(0, 0, 90))]
		[4, 3, 1]:
			return [_c(0.5, 0.06, Vector3(0, 0.4, 0), Color(0.4, 0.8, 1.0)), _c(0.18, 0.08, Vector3(0.25, 0.45, 0.2), Color(1.0, 0.45, 0.6))]
		[4, 4, 0]:
			return [_c(0.35, 0.05, Vector3(0, 1.75, 0), Color(0.9, 0.2, 0.15)), _c(0.04, 0.35, Vector3(0, 1.55, 0), WHITE)]
		[4, 4, 1]:
			return [_b(Vector3(0.8, 0.5, 0.5), Vector3(0, 0.25, -0.4), Color(1.0, 0.85, 0.3)), _b(Vector3(0.85, 0.08, 0.55), Vector3(0, 0.55, -0.4), Color(0.9, 0.2, 0.15))]
	return []


## Shot / stream colour by damage type (both modes).
static func dt_color(dt: String) -> Color:
	match dt:
		"fire":
			return Color(1.0, 0.45, 0.1)
		"impact":
			return Color(0.85, 0.95, 0.3)
		"zap":
			return Color(0.6, 0.75, 1.0)
		"toxic":
			return Color(0.55, 0.9, 0.2)
	return Color(0.4, 0.75, 1.0)
