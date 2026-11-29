extends RefCounted
## Backyard Paintball maps. Add a map: write scripts/modes/paintball/maps/<id>.gd (extends pb_map.gd, see
## the field list there), then list it here. The server picks one per match (--pb-map=<id> forces it) and
## tells every client, which builds the same map (paintball.gd _c_map).

const MAPS := {
	"backyard": preload("res://scripts/modes/paintball/maps/backyard.gd"),
}
const ORDER := ["backyard"]   # rotation order


static func make(id: String):
	return (MAPS[id] if MAPS.has(id) else MAPS[ORDER[0]]).new()


## The next map: --pb-map=<id> if given, else the next one after `last` in ORDER.
static func pick(last: String) -> String:
	for a in OS.get_cmdline_user_args():
		var s := str(a)
		if s.begins_with("--pb-map=") and MAPS.has(s.substr(9)):
			return s.substr(9)
	var i := ORDER.find(last)
	return ORDER[(i + 1) % ORDER.size()]
