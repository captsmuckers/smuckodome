extends RefCounted
## Character looks players can pick (Kenney Animated Characters: one rig, a skin texture each; built by
## tools/build_characters.py). "" = picked from the player's name. The ids are the old Mini Characters
## file names, kept so saved picks, props and modes that name a look keep working.

const LIST := [
	["character-male-a", "Gary"], ["character-female-a", "Linda"], ["character-male-b", "Todd"],
	["character-female-b", "Barb"], ["character-male-c", "Big Ron"], ["character-female-c", "Denise"],
	["character-male-d", "Kevin"], ["character-female-d", "Tiffany"], ["character-male-e", "Dwayne"],
	["character-female-e", "Brenda"], ["character-male-f", "Uncle Rick"], ["character-female-f", "Aunt Pam"],
]

## Body build per look (x width, y height, z depth), so the neighbours aren't all the same shape.
## Visual only: physics is the same capsule for everyone.
const BUILD := {
	"character-male-c": Vector3(1.14, 1.02, 1.12),     # Big Ron
	"character-male-f": Vector3(1.08, 1.0, 1.08),      # Uncle Rick
	"character-female-f": Vector3(1.06, 0.97, 1.06),   # Aunt Pam
	"character-female-d": Vector3(0.95, 0.98, 0.95),   # Tiffany
	"character-male-d": Vector3(0.96, 1.0, 0.96),      # Kevin
	"character-male-e": Vector3(1.04, 1.03, 1.0),      # Dwayne
}


static func valid(look: String) -> bool:
	for l in LIST:
		if l[0] == look:
			return true
	return false


static func index_of(look: String) -> int:
	for i in LIST.size():
		if LIST[i][0] == look:
			return i
	return -1


static func nice(look: String) -> String:
	var i := index_of(look)
	return LIST[i][1] if i >= 0 else "Surprise me"


static func build_of(look: String) -> Vector3:
	return BUILD.get(look, Vector3.ONE)


## What a player actually wears: their pick, or one chosen from their name.
static func resolve(look: String, pname: String) -> String:
	if valid(look):
		return look
	return LIST[absi(hash(pname)) % LIST.size()][0]
