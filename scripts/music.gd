extends RefCounted
## Which music plays where (pure logic, works headless; scripts/audio.gd plays it).
## Tracks live in audio/music/; the manifest audio/music.txt gives each one its set(s) and its credit
## (Settings > Credits reads it too). Adding a track = drop the .ogg in + one manifest line (docs/HANDOFF.md).
## A set is a place or a game:
##   menu     the main menu (and the login)          lobby    the backyard
##   casino   SMUCKO'S, the cellar; scripts/lobby/casino.gd switches when you go down / up
##   results  one short sting on the results screen (not looped)
##   <mode id> a game's own music: a manifest line with the game's id in its sets (the owner's picks,
##            2026-11-29: e.g. "siege,tug" for Trouble with Tribals)
##   shared sets for games with no line of their own: racing, party (the default; "round" is its old name),
##            tense (long war games), sporty (teams), sneaky (hide / sneak)
## set_for(): a mode's own `var music := "..."`, else its id if the manifest has tracks for it, else the
## BUILTIN table, else META "music" (games/<id>/game.gd), else META "long" -> tense, else by type (TYPE_SET).

const Registry = preload("res://scripts/registry.gd")

## The shared sets (a mode id is a set too, see valid_set()).
const SETS := ["menu", "lobby", "casino", "lounge", "party", "racing", "tense", "sporty", "sneaky", "results"]
const DIR := "res://audio/music"
const MANIFEST := "res://audio/music.txt"
const ALIAS := {"round": "party"}    # old names callers may still use
## Built-in modes with no manifest line of their own (kept here so their busy files don't need a line each).
const BUILTIN := {"lobby": "lobby", "lab": "party", "hottub": "racing", "kart": "racing", "derby": "racing", "bombs": "tense"}
const TYPE_SET := {"Teams": "sporty", "Free-for-all": "party", "Co-op": "party", "1 vs All": "party", "Crews": "party"}
## Playlists: a track shorter than this is a loop (Kenney's), so it repeats until about LOOP_PLAY s have passed.
const LOOP_LEN := 45.0
const LOOP_PLAY := 80.0
## Sets whose (single, looping) track starts at a random point each time it is asked for again, so a
## restart doesn't replay the same intro (Lawn Chairs: the radio comes back on at every stop).
const RANDOM_START := ["lawn_chairs"]
## Quiet between two tracks, per set (s); sets not listed crossfade straight into the next track.
const GAP := {"lobby": 4.0, "casino": 2.5, "menu": 0.0}
const FADE := 2.0


## The set for a mode: its own `music` var, its own manifest tracks, the built-in table, its META "music",
## then by type / length.
static func set_for(id: String, mode: Object = null) -> String:
	if mode != null:
		var own = mode.get("music")
		if own is String and own != "":
			return canon(own)
	if not tracks(id).is_empty():
		return id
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


## A set name the manifest may use: a shared set or a game id (built-in ids: pass scripts/game.gd MODES keys).
static func valid_set(s: String, builtin_ids: Array = []) -> bool:
	return SETS.has(s) or builtin_ids.has(s) or Registry.has(s)


static var _rows: Array = []


## The manifest: [{file, sets: Array, title, author, url, licence, licence_url}] (cached).
static func manifest() -> Array:
	if not _rows.is_empty():
		return _rows
	if not FileAccess.file_exists(MANIFEST):
		return _rows
	for l in FileAccess.get_file_as_string(MANIFEST).split("\n"):
		var line := l.strip_edges()
		if line == "" or line.begins_with("#"):
			continue
		var f := line.split("|")
		if f.size() < 7:
			push_warning("audio/music.txt: needs 7 fields: " + line)
			continue
		var sets: Array = []
		for s in f[1].split(","):
			if s.strip_edges() != "":
				sets.append(canon(s.strip_edges()))
		_rows.append({"file": f[0].strip_edges(), "sets": sets, "title": f[2].strip_edges(),
			"author": f[3].strip_edges(), "url": f[4].strip_edges(), "licence": f[5].strip_edges(),
			"licence_url": f[6].strip_edges()})
	return _rows


## res:// paths of a set's tracks.
static func tracks(s: String) -> Array:
	s = canon(s)
	var out: Array = []
	for r in manifest():
		if (r.sets as Array).has(s):
			out.append(DIR.path_join(str(r.file)))
	return out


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
