extends RefCounted
## The pre-match SETTINGS for the loaded mode, on the server (docs/designs/prematch_screen.md 4.3). The
## pre-match owns one (scripts/prematch.gd `store`); the schema, validation, the remembered values and the
## command line are scripts/prematch_settings.gd.
##
## Requests (game.pregame_ask, the existing RPC path) from the pre-match:
##   "set:<id>:<value>"      the host / acting host changes a row; on a votable row (MAP) it is the sender's VOTE
##   "lock:<id>"             host: lock a votable row on the host's own pick (again: unlock)
##   "default:<id>:<value>"  host: a votable row's base value (MAP: the DEFAULT MAP, remembered)
##   "reset"                 host: back to the schema defaults, and forget the remembered values
## Rejected requests are dropped (and logged): the client's panel snaps back on the next HUD.
## The MAP row's votes ride on the existing map vote (scripts/map_vote.gd: cards, head-count fit, RANDOM, the
## host's lock); its base value is the remembered DEFAULT MAP, applied when the mode loads.
## Level rows (applies "level": MAP, BOTS, LEVEL, TEAMS...) are applied when the mode loads (apply_level);
## if one differs when the match or practice starts, the mode reloads on it once (prematch.gd _go).

const S = preload("res://scripts/prematch_settings.gd")
const MapVote = preload("res://scripts/map_vote.gd")
const Bots = preload("res://scripts/bots.gd")
const FLASH := 1.0         # a row the host changed flashes this long on every screen

var mode_id := ""
var values := {}           # row id -> value (votable rows: the base value)
var votes := {}            # row id -> {peer: value} (votable rows other than MAP)
var locks := {}            # row id -> the locked value (votable rows other than MAP)
var flash := {}            # row id -> [seconds left, why ("" or "CHANGED: NEEDS 6+")]
var loaded := {}           # the level rows' values the loaded level was built with
var maps = null            # the map vote (prematch.gd's MapVote): MAP row votes and lock
var n_fit := 0             # the head count the values were checked for
var log: Array = []        # labs: [request, result]


func _init(map_vote = null) -> void:
	maps = map_vote


## A fresh screen for a mode (not a reload of the same one): default -> remembered -> command line.
func open(id: String, players: int) -> void:
	mode_id = id
	values = S.resolve(id, players)
	votes.clear()
	locks.clear()
	flash.clear()
	n_fit = players
	_fit_all(players, false)
	Net.log_line("Pre-match settings (%s): %s" % [id, JSON.stringify(values)])


func rows() -> Array:
	return S.schema(mode_id)


func has_row(id: String) -> bool:
	return not S.row(mode_id, id).is_empty()


## The value the game uses: a votable row's vote winner (MAP: the map vote's leader), else the value.
func value(id: String, humans: Array = [], cur_map := ""):
	var r := S.row(mode_id, id)
	if r.is_empty():
		return null
	if not S.shown(r, values):
		return r.default
	if str(r.type) == "map":
		if maps != null and maps.active():
			return maps.leader(humans if not humans.is_empty() else Net.players.keys(), cur_map)
		return values.get(id, r.default)
	if bool(r.votable):
		if locks.has(id):
			return locks[id]
		var n := {}
		for pid in votes.get(id, {}):
			if humans.is_empty() or humans.has(pid):
				var k = votes[id][pid]
				n[k] = int(n.get(k, 0)) + 1
		var best = values.get(id, r.default)
		var top := int(n.get(best, 0))
		for k in n:
			if int(n[k]) > top:
				top = int(n[k])
				best = k
		return best
	return values.get(id, r.default)


## Every row's value the game would use now (labs, the HUD's summary, mode.setting()).
func settled(humans: Array = [], cur_map := "") -> Dictionary:
	var d := {}
	for r in rows():
		d[str(r.id)] = value(str(r.id), humans, cur_map)
	return d


## A request. `editor`: the sender may change settings (the host or the acting host). Returns "" when nothing
## changed, "ok" for a vote / a change that doesn't touch the game, "game" for a change that drops READY, or
## "reject: <why>".
func ask(pid: int, what: String, editor: bool, players: int, cur_map := "") -> String:
	var res := _ask(pid, what, editor, players, cur_map)
	if res.begins_with("reject"):
		Net.log_line("Pre-match: %s from %s refused (%s)" % [what, Net.players.get(pid, {}).get("name", pid), res.substr(8)])
	log.append([pid, what, res])
	if log.size() > 50:
		log.pop_front()
	return res


func _ask(pid: int, what: String, editor: bool, players: int, cur_map: String) -> String:
	if what == "reset":
		if not editor:
			return "reject: not the host"
		values = S.defaults(mode_id)
		S.forget(mode_id)
		votes.clear()
		locks.clear()
		if maps != null:
			maps.lock = ""
		for r in rows():
			flash[str(r.id)] = [FLASH, ""]
		_fit_all(players, false)
		Net.log_line("Pre-match settings reset (%s)" % mode_id)
		return "game"
	var parts := what.split(":", true, 2)
	var verb := parts[0]
	var id := parts[1] if parts.size() > 1 else ""
	var r := S.row(mode_id, id)
	if r.is_empty():
		return "reject: unknown row"
	if not S.shown(r, values):
		return "reject: hidden"
	match verb:
		"set":
			if parts.size() < 3:
				return "reject: bad value"
			var v = S.parse(mode_id, r, parts[2])
			if bool(r.votable):
				return _vote(pid, r, v, parts[2], players, cur_map)
			if not editor:
				return "reject: not the host"
			var why := S.check(mode_id, id, v, players, values)
			if why != "":
				return "reject: " + why
			if S._same(values.get(id), v):
				return ""
			values[id] = v
			S.remember(mode_id, id, v)
			flash[id] = [FLASH, ""]
			Net.log_line("Pre-match: %s = %s" % [r.label, S.label_of(mode_id, r, v)])
			return "ok" if bool(r.cosmetic) else "game"
		"lock":
			if not editor:
				return "reject: not the host"
			if not bool(r.votable):
				return "reject: not votable"
			if str(r.type) == "map":
				if maps == null or not maps.active():
					return "reject: no map vote"
				maps.ask(pid, "map_lock", true, cur_map)
			elif locks.has(id):
				locks.erase(id)
			else:
				locks[id] = votes.get(id, {}).get(pid, values.get(id, r.default))
			flash[id] = [FLASH, ""]
			return "game"
		"default":
			if not editor:
				return "reject: not the host"
			var v = S.parse(mode_id, r, parts[2]) if parts.size() > 2 else null
			if str(r.type) == "map" and parts.size() > 2 and parts[2] == "":
				v = "rotation"
			var why := S.check(mode_id, id, v, 0, values)
			if why != "":
				return "reject: " + why
			values[id] = v
			if str(r.type) == "map":
				S.set_map_default(mode_id, "" if str(v) == "rotation" else str(v))
			else:
				S.remember(mode_id, id, v)
			return "ok"
	return "reject: unknown request"


## A vote on a votable row (MAP: the map vote's own rules, RANDOM included).
func _vote(pid: int, r: Dictionary, v, txt: String, players: int, cur_map := "") -> String:
	var id := str(r.id)
	if str(r.type) == "map":
		if maps == null or not maps.active():
			return "reject: no map vote"
		if txt.begins_with("step"):   # "set:map:step+1" / "step-1": move along the cards
			maps.ask(pid, "map_step:%d" % (1 if txt.ends_with("+1") else -1), false, cur_map)
			return "ok"
		if not maps._ok(txt):
			return "reject: doesn't fit"
		maps.votes[pid] = txt
		return "ok"
	var why := S.check(mode_id, id, v, players, values)
	if why != "":
		return "reject: " + why
	if not votes.has(id):
		votes[id] = {}
	votes[id][pid] = v
	return "ok"


## The head count changed: a value that no longer suits falls back to the default (flash "CHANGED: ...").
## Returns true if anything changed.
func refit(players: int) -> bool:
	if players == n_fit:
		return false
	n_fit = players
	return _fit_all(players, true)


func _fit_all(players: int, tell: bool) -> bool:
	var any := false
	for r in rows():
		var id := str(r.id)
		if bool(r.votable):
			for pid in votes.get(id, {}).keys():
				if S.fit_reason(mode_id, r, votes[id][pid], players) != "":
					votes[id].erase(pid)
		var why := S.fit_reason(mode_id, r, values.get(id, r.default), players)
		if why != "" and players > 0:
			values[id] = r.default if S.fit_reason(mode_id, r, r.default, players) == "" else _first_fit(r, players)
			if tell:
				flash[id] = [FLASH * 3.0, "CHANGED: " + why]
				Net.log_line("Pre-match: %s changed to %s (%s)" % [r.label, S.label_of(mode_id, r, values[id]), why])
			any = true
	return any


func _first_fit(r: Dictionary, players: int):
	for c in S.choices(mode_id, r, players):
		if str(c[2]) == "":
			return c[0]
	return r.default


func tick(dt: float) -> void:
	for id in flash.keys():
		flash[id][0] = float(flash[id][0]) - dt
		if float(flash[id][0]) <= 0.0:
			flash.erase(id)


## Server, before the mode loads (game.server_load_mode via prematch.before_load): put the level rows in
## place. MAP: the base value loads (unless a level is already asked for: a replay, the vote's winner);
## BOTS: the per-match override (scripts/bots.gd).
func apply_level(game, players: int) -> void:
	if has_row("map") and game.replay_level == "":
		var m := str(values.get("map", "rotation"))
		if m == MapVote.RANDOM:
			var pool: Array = MapVote.choices_for(mode_id, players).filter(func(c): return c.ok).map(func(c): return str(c.id))
			m = str(pool.pick_random()) if not pool.is_empty() else ""
		if m != "" and m != "rotation" and MapVote.default_ok(mode_id, m, players):
			game.replay_level = m
	loaded.clear()
	if has_row("bots"):
		var b := str(value("bots"))
		Bots.set_match_override("" if b == "yard" else b)
		loaded["bots"] = b
	for r in rows():
		if str(r.applies) == "level" and not loaded.has(str(r.id)) and str(r.type) != "map":
			loaded[str(r.id)] = value(str(r.id))


## A level row (not MAP: prematch.gd handles the map vote's winner) differs from what the level was built
## with: the mode has to reload when the match starts.
func level_changed(humans: Array) -> String:
	for id in loaded:
		if not S._same(loaded[id], value(id, humans)):
			return id
	return ""


## The HUD's "set" entry: everything a client needs to draw the SETTINGS rows (the schema is in its scripts).
func hud(humans: Array, cur_map: String) -> Dictionary:
	var f := {}
	for id in flash:
		f[id] = str(flash[id][1])
	var vv := {}
	for id in votes:
		vv[id] = votes[id].duplicate()
	return {"mode": mode_id, "v": values.duplicate(), "s": settled(humans, cur_map), "votes": vv, "lock": locks.duplicate(),
		"flash": f, "np": n_fit}
