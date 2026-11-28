extends RefCounted
## Character looks players can pick (Kenney Mini Characters). "" = picked from the player's name.

const LIST := [
	["character-male-a", "Gary"], ["character-female-a", "Linda"], ["character-male-b", "Todd"],
	["character-female-b", "Barb"], ["character-male-c", "Big Ron"], ["character-female-c", "Denise"],
	["character-male-d", "Kevin"], ["character-female-d", "Tiffany"], ["character-male-e", "Dwayne"],
	["character-female-e", "Brenda"], ["character-male-f", "Uncle Rick"], ["character-female-f", "Aunt Pam"],
]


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


## What a player actually wears: their pick, or one chosen from their name.
static func resolve(look: String, pname: String) -> String:
	if valid(look):
		return look
	return LIST[absi(hash(pname)) % LIST.size()][0]
