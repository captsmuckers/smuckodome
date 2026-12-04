extends RefCounted
## Backyard Paintball maps. Add a map: write scripts/modes/paintball/maps/<id>.gd (extends pb_map.gd, see
## the field list there), then list it here. The server picks one per match (--pb-map=<id> forces it) and
## tells every client, which builds the same map (paintball.gd _c_map).
##
## How a match gets its map: the host's DEFAULT map if set, else the least recently played map that suits the
## head count (small maps want at most 10 players, large ones at least 6, and no map takes more than 2 x its
## max_team: 13-16 players play PINECONE PARK or the MALL; with nothing fitting, any map). Then the pre-game's
## MAP VOTE (scripts/map_vote.gd) can switch it (range_of() greys the cards). The map name is on the round-1
## announcement and the score bar.

const MAPS := {
	"backyard": preload("res://scripts/modes/paintball/maps/backyard.gd"),
	"culdesac": preload("res://scripts/modes/paintball/maps/culdesac.gd"),
	"park": preload("res://scripts/modes/paintball/maps/park.gd"),
	"site": preload("res://scripts/modes/paintball/maps/site.gd"),
	"mall": preload("res://scripts/modes/paintball/maps/mall.gd"),
}
const ORDER := ["backyard", "culdesac", "park", "site", "mall"]   # rotation order (ties go to the earlier one)
const SIZE_FITS := {"small": [0, 10], "medium": [0, 99], "large": [6, 99]}

static var played: Array = []   # map ids, most recent last (this server session)


static func make(id: String):
	return (MAPS[id] if MAPS.has(id) else MAPS[ORDER[0]]).new()


## The head count a map suits: [lo, hi] (the rotation's rule below; the pre-game map vote greys out the rest).
static func range_of(id: String) -> Array:
	var fits: Array = SIZE_FITS.get(size_of(id), [0, 99])
	return [maxi(1, int(fits[0])), mini(int(fits[1]), 2 * int(make(id).max_team))]


static func size_of(id: String) -> String:
	return str(make(id).size) if MAPS.has(id) else "medium"


## The next map: --pb-map=<id> if given; a lab's own map (paintball_map_<id>, walls_paintball_<id>,
## unstuck_paintball_<id>; the other paintball labs keep THE BACKYARD); else the least recently played
## map that fits `players` people.
static func pick(players := 0) -> String:
	for a in OS.get_cmdline_user_args():
		var s := str(a)
		if s.begins_with("--pb-map=") and MAPS.has(s.substr(9)):
			return _played(s.substr(9))
	var lab := Net.lab
	for pre in ["paintball_map_", "walls_paintball_", "unstuck_paintball_", "paintball_tramp_", "hitbox_paintball_", "paintball_hitbox_"]:
		if lab.begins_with(pre):
			var id := lab.substr(pre.length()).trim_suffix("_6v6").trim_suffix("_8v8")
			if MAPS.has(id):
				return _played(id)
	if lab.begins_with("paintball") or lab == "walls_paintball" or lab == "unstuck_all":
		return _played("backyard")
	var best := ""
	var best_age := -1
	for pass_n in 2:
		for id in ORDER:
			var fits: Array = SIZE_FITS.get(size_of(id), [0, 99])
			if pass_n == 0 and players > 0 and (players < int(fits[0]) or players > int(fits[1]) or players > 2 * int(make(id).max_team)):
				continue   # (and only maps with a spawn slot for everyone: 13-16 players get the 8-a-side maps)
			var i := played.rfind(id)
			var age := 1000 if i < 0 else played.size() - i   # never played = oldest
			if age > best_age:
				best_age = age
				best = id
		if best != "":
			break
	return _played(best)


static func _played(id: String) -> String:
	played.append(id)
	if played.size() > 20:
		played.pop_front()
	return id
