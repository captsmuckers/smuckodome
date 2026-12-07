extends RefCounted
## ARTILLERY (working title): the arsenal, as data. Every weapon the game knows is one row here, so renaming one
## for the final setting (docs/designs/artillery_workshop.md section 2) is a one-line change, and a new weapon of
## an existing kind is a new row. Code reads rows by `id` (stable, theme-free); `name` is only ever shown.
##
## kind:
##   "launched"  hold {grab} to charge, release to fire; flies with gravity and wind; explodes on contact
##   "thrown"    hold to charge, release; bounces, explodes when its fuse runs out (fuse 1-5 s, keys 1-5)
##   "hitscan"   click: a straight shot, no wind; `shots` per turn (you can walk between them)
##   "strike"    click a spot: `bombs` fall from above in a line (wind moves them a little)
##   "jetpack"   click: thrust with {move} / {jump} until the fuel runs out; doesn't end the turn
##   "plate"     click a spot near you: a plate of hard ground appears there (bridge a gap, roof a foxhole); doesn't
##               end the turn
##   "skip"      click: end your turn
## Numbers are first guesses (the design's section 7), tuned by the art_weapons / art_ffa_* labs.
## ammo: -1 = unlimited, otherwise per squad per match.

const LIST := [
	{"id": "rocket", "name": "Rocket Launcher", "kind": "launched", "ammo": -1,
		"speed": 30.0, "wind": 1.0, "dmg": 45, "radius": 2.6, "knock": 14.0, "color": Color(0.35, 0.4, 0.3)},
	{"id": "grenade", "name": "Frag Grenade", "kind": "thrown", "ammo": -1,
		"speed": 20.0, "wind": 0.0, "dmg": 50, "radius": 2.6, "knock": 14.0, "bounce": 0.45, "fuse": 3,
		"color": Color(0.25, 0.32, 0.2)},
	{"id": "shotgun", "name": "Combat Shotgun", "kind": "hitscan", "ammo": -1, "shots": 2,
		"range": 36.0, "dmg": 25, "radius": 0.9, "knock": 12.0, "color": Color(0.3, 0.22, 0.15)},
	{"id": "airstrike", "name": "Airstrike", "kind": "strike", "ammo": 1, "bombs": 5, "spacing": 1.8,
		"wind": 0.35, "dmg": 30, "radius": 2.2, "knock": 11.0, "color": Color(0.5, 0.5, 0.55)},
	{"id": "jetpack", "name": "Jump Pack", "kind": "jetpack", "ammo": 2, "fuel": 5.0, "color": Color(0.6, 0.55, 0.2)},
	{"id": "plate", "name": "Steel Plate", "kind": "plate", "ammo": 2, "len": 3.0, "thick": 0.45, "reach": 7.0,
		"color": Color(0.55, 0.58, 0.62)},
	{"id": "skip", "name": "Hold Position", "kind": "skip", "ammo": -1, "color": Color(0.5, 0.5, 0.5)},
]


## Map hazards (placed densely by the generator, game.gd): what their blasts do. Names here only.
const HAZARDS := {
	"mine": {"id": "mine", "name": "Land Mine", "dmg": 45, "radius": 2.2, "knock": 13.0, "trigger": 1.4, "fuse": 1.0},
	"drum": {"id": "drum", "name": "Fuel Drum", "dmg": 50, "radius": 3.0, "knock": 15.0, "fuse": 0.2},
}


static func index_of(id: String) -> int:
	for i in LIST.size():
		if LIST[i].id == id:
			return i
	return -1


static func get_w(i: int) -> Dictionary:
	return LIST[clampi(i, 0, LIST.size() - 1)]


static func by_id(id: String) -> Dictionary:
	var i := index_of(id)
	return LIST[i] if i >= 0 else {}


## A squad's starting locker: weapon index -> rounds left (-1 = unlimited).
static func locker() -> Dictionary:
	var d := {}
	for i in LIST.size():
		d[i] = int(LIST[i].get("ammo", -1))
	return d
