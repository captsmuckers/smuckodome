extends RefCounted
## The pre-game MAP VOTE (owner, 2026-12-03: "for paintball & cul-de-sac we need an option to pick the map").
## Server side; scripts/pregame.gd owns one. Generic: any mode with several levels can join by
##   1. listing them in choices() below ({"id", "name", "pic", "lo", "hi"}: a picture path and the head
##      count it suits),
##   2. building game.replay_level in its build_static() when that is one of its level ids (paintball,
##      kart and hot tub already do: it's the practice round's "same level again" hook),
##   3. returning the built id from level_key().
## Today: Backyard Paintball (5 maps) and Cul-de-sac Cup (its CUPS: 3 cups of 4 tracks; a single track is a
## host DEFAULT MAP only, default_choices()). Each card also names its animated preview: "clip" = [mode, [levels]]
## (scripts/ui/level_clip.gd plays them; a cup's card plays its four tracks in turn).
## Flow: the mode loads its usual pick (the host's DEFAULT map if set, else its own rotation); the pre-game
## shows a row of map cards. {move_left}/{move_right} (A/D, arrows, left stick) move your vote along the
## maps that suit the head count plus RANDOM; the host's {sprint} (Shift / LB) LOCKS the host's map for
## everyone (press again to unlock). When the pre-game ends, the most votes win (a tie keeps the loaded map,
## else the earlier card; no votes = the loaded map). RANDOM rolls among the maps that suit. If the winner
## isn't the loaded map, the mode reloads on it (same teams) and the match (or practice) starts at once.
## Host DEFAULT map: the vote menu's details card (host only), saved in the host's settings.cfg [host]
## map_<mode> ("" = the mode's own rotation).

const Maps = preload("res://scripts/modes/paintball/maps.gd")
const KartRace = preload("res://scripts/modes/kart_race.gd")
const CFG := "user://settings.cfg"
const RANDOM := "random"
const MODES := ["paintball", "kart"]   # the modes _base() knows (keep in step)

var votes := {}        # peer -> map id or RANDOM
var lock := ""         # the host's lock ("" = the vote decides)
var choices: Array = []   # this pre-game's cards (choices(mode, players))
var rolled := ""       # what RANDOM rolled (labs read it)


## The modes with a map vote, and their maps. `players` greys out the maps that don't suit the head count.
static func choices_for(mode_id: String, players: int) -> Array:
	var out: Array = []
	for c in _base(mode_id):
		var d: Dictionary = c.duplicate()
		d["ok"] = players <= 0 or (players >= int(d.lo) and players <= int(d.hi))
		out.append(d)
	if not out.is_empty() and not out.any(func(c): return c.ok):
		for c in out:
			c.ok = true   # nothing suits (the mode's own pick takes any map then): every map is open
	return out


static var _base_cache := {}


## A mode's cards without the head-count check (made once).
static func _base(mode_id: String) -> Array:
	if _base_cache.has(mode_id):
		return _base_cache[mode_id]
	var out: Array = []
	match mode_id:
		"paintball":
			for id in Maps.ORDER:
				var r: Array = Maps.range_of(id)
				out.append({"id": id, "name": str(Maps.make(id).name), "pic": "res://ui/levels/paintball_%s.png" % id,
					"lo": r[0], "hi": r[1], "clip": ["paintball", [id]]})
		"kart":   # Cul-de-sac Cup: its cups (any head count: the grid takes 16)
			for c in KartRace.CUPS:
				out.append({"id": c.id, "name": str(c.name), "pic": "res://ui/levels/kart_%s.png" % c.id, "lo": 1, "hi": 16,
					"clip": ["kart", c.tracks.duplicate()], "tracks": c.tracks.map(func(t): return KartRace._title_of(t))})
	_base_cache[mode_id] = out
	return out


## The host's DEFAULT MAP choices: the vote's cards plus levels only a host can pick (kart: one single track).
static func default_choices(mode_id: String) -> Array:
	var out: Array = choices_for(mode_id, 0)
	if mode_id == "kart":
		for id in KartRace.TRACK_IDS:
			out.append({"id": id, "name": KartRace._title_of(id), "pic": "res://ui/levels/kart_%s.png" % id, "lo": 1, "hi": 16,
				"ok": true, "single": true, "clip": ["kart", [id]]})
	return out


## Is `id` a DEFAULT MAP that suits `players` (0 = any)?
static func default_ok(mode_id: String, id: String, players := 0) -> bool:
	for c in default_choices(mode_id):
		if c.id == id:
			return players <= 0 or (players >= int(c.lo) and players <= int(c.hi)) or not choices_for(mode_id, players).any(func(x): return x.ok)
	return false


static func has_maps(mode_id: String) -> bool:
	return not choices_for(mode_id, 0).is_empty()


## The host's DEFAULT map for a mode ("" = the mode's own rotation). Read from settings.cfg once, then
## kept in memory (the lobby HUD sends them every tick); labs never touch settings.cfg.
static var _defaults = null


static func default_for(mode_id: String) -> String:
	if _defaults == null:
		_defaults = {}
		if not _lab():
			var cfg := ConfigFile.new()
			cfg.load(CFG)
			for m in MODES:
				_defaults[m] = str(cfg.get_value("host", "map_" + m, ""))
	return str(_defaults.get(mode_id, ""))


static func set_default(mode_id: String, id: String) -> void:
	default_for(mode_id)
	_defaults[mode_id] = id
	if _lab():
		return
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	cfg.set_value("host", "map_" + mode_id, id)
	cfg.save(CFG)


static func _lab() -> bool:
	return Net.lab != ""


## Every host default (the HUD's "map_def": the vote menu paints the host's buttons from it).
static func defaults() -> Dictionary:
	var d := {}
	for m in MODES:
		var v := default_for(m)
		if v != "":
			d[m] = v
	return d


var mode := ""
var n_fit := 0         # the head count the cards were greyed for


func begin(mode_id: String, players: int) -> void:
	votes.clear()
	lock = ""
	rolled = ""
	mode = mode_id
	n_fit = players
	choices = choices_for(mode_id, players)


## The head count changed (someone joined or left during the pre-game): grey the cards again and drop
## votes (and the host's lock) for maps that no longer suit.
func refit(players: int) -> void:
	if not active() or players == n_fit:
		return
	n_fit = players
	choices = choices_for(mode, players)
	for pid in votes.keys():
		if not _ok(str(votes[pid])):
			votes.erase(pid)
	if lock != "" and not _ok(lock):
		lock = ""


func active() -> bool:
	return not choices.is_empty()


func _ok(id: String) -> bool:
	if id == RANDOM:
		return true
	for c in choices:
		if c.id == id:
			return bool(c.ok)
	return false


## The cards you can step through: the maps that suit, then RANDOM.
func steps() -> Array:
	var s: Array = []
	for c in choices:
		if c.ok:
			s.append(c.id)
	s.append(RANDOM)
	return s


## A player's request: "map:<id>" (vote), "map_step:+1" / "map_step:-1" (move along), "map_lock" (host).
func ask(pid: int, what: String, host: bool, current: String) -> void:
	if not active():
		return
	if what.begins_with("map:"):
		var id := what.substr(4)
		if _ok(id):
			votes[pid] = id
	elif what.begins_with("map_step:"):
		var s := steps()
		var from := str(votes.get(pid, current))
		var i := s.find(from)
		var d := int(what.substr(9))
		if i < 0:
			i = 0 if d > 0 else s.size() - 1
		else:
			i = posmod(i + d, s.size())
		votes[pid] = s[i]
	elif what == "map_lock" and host:
		lock = "" if lock != "" else str(votes.get(pid, current))


func tally(voters: Array) -> Dictionary:
	var n := {}
	for pid in votes:
		if voters.has(pid):
			n[votes[pid]] = int(n.get(votes[pid], 0)) + 1
	return n


## What the vote says right now (RANDOM not rolled yet).
func leader(voters: Array, current: String) -> String:
	if lock != "":
		return lock
	var n := tally(voters)
	if n.is_empty():
		return current
	var best := -1
	for k in n:
		best = maxi(best, int(n[k]))
	if int(n.get(current, 0)) == best:
		return current
	for s in steps():
		if int(n.get(s, 0)) == best:
			return s
	return current


## The pre-game is over: the map to play (RANDOM rolled among the maps that suit).
func winner(voters: Array, current: String) -> String:
	var w := leader(voters, current)
	if w == RANDOM:
		var pool := steps()
		pool.erase(RANDOM)
		w = str(pool.pick_random()) if not pool.is_empty() else current
		rolled = w
	return w


## The HUD's "maps" entry (clients draw the row: scripts/ui/pregame_hud.gd).
func hud(voters: Array, current: String) -> Dictionary:
	var mine := {}
	for pid in votes:
		if voters.has(pid):
			mine[pid] = votes[pid]
	return {"c": choices, "v": mine, "lock": lock, "cur": current, "lead": leader(voters, current), "n": tally(voters)}
