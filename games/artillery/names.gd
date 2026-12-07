extends RefCounted
## ARTILLERY (working title): squad and unit names. STUB for now (docs/designs/artillery_workshop.md 4.4): the
## naming UI (the muster board, the SQUAD page) comes later. What's here is the data structure it will fill and
## the defaults everyone gets until then:
##   squad = {"name": "Team Smucko", "units": ["Dutch", "Padre", "Two-Fingers", "The Accountant"]}
## A player's saved names will arrive in Net.players[pid]["squad"] (same shape); the server cleans them with
## clean() (length limits, printable characters; no swear filter, owner decision). Defaults are seeded by the
## player's name, so they stay the same from match to match until changed. Lists are placeholders (no setting
## is picked yet): keep theme words out of code, they live only in these arrays.

const SQUAD_MAX := 24
const UNIT_MAX := 12
const SQUAD_FMT := ["Team %s", "%s's Squad", "%s Company", "The %s Irregulars"]
const UNIT_NAMES := ["Dutch", "Padre", "Doc", "Sarge", "Ace", "Moose", "Tiny", "Buzz", "Lefty", "Hawk", "Duke",
	"Rookie", "Jinx", "Bones", "Spud", "Gator", "Mitts", "Boomer", "Sparks", "Chief", "Nails", "Ziggy", "Wiggs",
	"Smitty", "Red", "Patch", "Lucky", "Biscuit", "Scooter", "Major"]
const BOT_SQUADS := ["Hired Guns", "Spare Parts", "Last Minute", "Plan B", "Overtime", "The Temps"]


## Default names for a player: stable for the same player name.
static func defaults(pname: String, units: int, bot := false, k := 0) -> Dictionary:
	var h := absi(_h(pname))
	var squad: String = (BOT_SQUADS[(h + k) % BOT_SQUADS.size()]) if bot else (SQUAD_FMT[h % SQUAD_FMT.size()] % pname)
	var used := {}
	var out: Array = []
	var i := 0
	while out.size() < units and i < 200:
		var n: String = UNIT_NAMES[(h / 7 + i * 7 + k * 3) % UNIT_NAMES.size()]
		i += 1
		if used.has(n):
			continue
		used[n] = true
		out.append(n)
	return {"name": clean(squad, SQUAD_MAX), "units": out}


## A squad for this player: their saved names if they sent any (Net.players[pid].squad), else defaults.
static func squad_for(player: Dictionary, pname: String, units: int, bot: bool, k: int) -> Dictionary:
	var d := defaults(pname, units, bot, k)
	var saved = player.get("squad")
	if saved is Dictionary:
		var sn := clean(str(saved.get("name", "")), SQUAD_MAX)
		if sn != "":
			d["name"] = sn
		var su: Array = saved.get("units", []) if saved.get("units") is Array else []
		for i in mini(su.size(), units):
			var un := clean(str(su[i]), UNIT_MAX)
			if un != "":
				d.units[i] = un
	return d


## Printable characters only, spaces trimmed, cut to `limit`.
static func clean(s: String, limit: int) -> String:
	var out := ""
	for i in s.length():
		var c := s.unicode_at(i)
		if c >= 32 and c != 127 and c < 0x2000:
			out += String.chr(c)
	return out.strip_edges().substr(0, limit).strip_edges()


static func _h(s: String) -> int:
	var h := 7
	for i in s.length():
		h = (h * 31 + s.unicode_at(i)) & 0x7FFFFFFF
	return h
