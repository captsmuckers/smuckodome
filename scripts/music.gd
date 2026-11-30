extends RefCounted
## Which music plays where (pure logic, works headless; scripts/audio.gd plays it).
## Sets are folders audio/music_<set>/ (credits: audio/CREDITS.txt, shown in Settings > Credits).
##   menu     the main menu
##   lobby    the backyard (a shuffled playlist with a short quiet gap between tracks)
##   casino   SMUCKO'S, the cellar (lounge / jazz); scripts/lobby/casino.gd switches when you go down / up
##   party    the default for games (silly, bouncy); folder music_round (older name, kept so updates are small)
##   racing   karts, hot tub, carts      tense   long strategy / war games
##   sporty   team sports and contests    sneaky  hide / sneak games
##   results  one short sting on the results screen (not looped)
## A mode names its set with `var music := "racing"`; an add-on game with META "music": "racing"
## (games/<id>/game.gd). Otherwise the BUILTIN table below, else by the game's type (TYPE_SET),
## and META "long": true gets the tense set.

const Registry = preload("res://scripts/registry.gd")

const SETS := ["menu", "lobby", "casino", "party", "racing", "tense", "sporty", "sneaky", "results"]
const FOLDER := {"party": "round"}   # set -> audio/music_<folder>
const ALIAS := {"round": "party"}    # old names callers may still use (games/lawn_chairs: "round")
## Built-in modes (scripts/modes/*), kept here so their (busy) files don't need a line each.
const BUILTIN := {
	"lobby": "lobby", "lab": "party",
	"moving": "party", "elevator": "party", "bridge": "party",
	"hottub": "racing", "kart": "racing", "derby": "racing",
	"tug": "sporty", "fire": "sporty",
	"siege": "tense", "lunch": "tense", "ltw": "tense", "tltw": "tense", "paintball": "tense", "bombs": "tense",
}
const TYPE_SET := {"Teams": "sporty", "Free-for-all": "party", "Co-op": "party", "1 vs All": "party", "Crews": "party"}
## Playlists: a track shorter than this is a loop (Kenney's), so it repeats until about LOOP_PLAY s have passed.
const LOOP_LEN := 45.0
const LOOP_PLAY := 80.0
## Quiet between two tracks, per set (s); sets not listed crossfade straight into the next track.
const GAP := {"lobby": 4.0, "casino": 2.5, "menu": 0.0}
const FADE := 2.0


## The set for a mode: its own `music` var, its META "music", the built-in table, then by type / length.
static func set_for(id: String, mode: Object = null) -> String:
	if mode != null:
		var own = mode.get("music")
		if own is String and own != "":
			return canon(own)
	if BUILTIN.has(id):
		return BUILTIN[id]
	var m := Registry.meta(id)
	if m.has("music") and str(m.music) != "":
		return canon(str(m.music))
	if bool(m.get("long", false)):
		return "tense"
	return TYPE_SET.get(str(m.get("type", "")), "party")


static func canon(s: String) -> String:
	return ALIAS.get(s, s)


static func folder(s: String) -> String:
	s = canon(s)
	return "music_" + str(FOLDER.get(s, s))


## The lobby music for where the viewer is (yard or cellar).
static func place(in_casino: bool) -> String:
	return "casino" if in_casino else "lobby"


## A shuffled order of n tracks that doesn't start with `last` (so no track plays twice in a row,
## also across reshuffles). Returns an Array of indices.
static func shuffle(n: int, last: int, rng: RandomNumberGenerator) -> Array:
	var order: Array = range(n)
	for k in range(n - 1, 0, -1):
		var j := rng.randi_range(0, k)
		var tmp = order[k]
		order[k] = order[j]
		order[j] = tmp
	if n > 1 and int(order[0]) == last:
		var j := rng.randi_range(1, n - 1)
		order[0] = order[j]
		order[j] = last
	return order


## How long to play a track (s): its length, or LOOP_PLAY worth of repeats for a short loop.
static func play_time(length: float) -> float:
	if length <= 0.0:
		return LOOP_PLAY
	if length < LOOP_LEN:
		return ceilf(LOOP_PLAY / length) * length
	return length
