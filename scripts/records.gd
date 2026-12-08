extends RefCounted
## Per-game records, kept on the server (like the wallets): personal bests, the server's all-time top
## entries and the last match's MVP, for every mode. The pre-match screen's MORE button shows them.
##
## API (server side; static, so `const Records = preload("res://scripts/records.gd")`):
##   Records.summary(mode_id: String, peer_id: int, level := "") -> Dictionary
##     {"mode": mode_id, "level": level,
##      "personal": [{"id", "label", "value", "note", "rank"}...]   this player's bests ("value" display-ready,
##                    "note" e.g. the kart track, "rank" = their place on this server, 0 = not ranked);
##                    empty for a spectator / bot / a player who never finished this game here
##      "server":   [{"id", "label", "rows": [{"rank", "name", "value", "note", "you"}...]}...]
##                    the top TOP entries per stat (one per player, their best), "you" = it's this peer
##      "last_mvp": {"label": "MVP" | "TOP PLAYER", "name", "value", "when": unix time, "ago": "2 h ago"}
##                    or {} (nobody has finished this game here yet)}
##     Lists are in display order (the mode's own stats first, then WINS, MVP, PLAYED). A stat a mode reports
##     per level (kart: best race time per track) is only listed when `level` is that level (kart: the track
##     id, as the pre-match TRACK row has it); with level "" those are left out.
##   Clients: Net.request_records(mode_id, level := "") asks the server; the answer lands in
##     Net.records[mode_id] and fires Net.records_received(mode_id, summary). The host gets it at once.
##
## Recording (no mode has to do anything):
##   game.gd finish_match() -> Records.record_match(game, mode, card) with the results card data
##   (scripts/results.gd): every person on the card (not bots) gets PLAYED +1, WINS +1 if they won, MVP +1
##   if they were MVP; the mode's records_stats() (mode.gd, optional) gives the real bests. A mode without
##   one gets "Best score" from the card's value column when it has a unit (PTS, $, FLOOR...).
##   A mode can also post stats mid-match with Records.record_stats(game, mode) (kart: each cup race).
##   Practice never records (finish_match doesn't run in practice).
##
## records_stats() -> {stat_id: {"label": "Fastest lap", "fmt": "time" | "int", "low": true (lower is
##   better), "prefix": "", "suffix": " kills", "names": {8: "THE ROOF"} (a value shown as a word),
##   "level": "" (a per-level stat), "by": {peer: value}, "notes": {peer: "ALLEY"} (optional)}}
##
## Identity: the wallet key (scripts/wallet.gd key_of: a hash of the player's own random token), so a
## reconnect or a rename keeps your records, and a typed name can't take them. Players with no wallet
## (server-made bots, --bot test clients) are never recorded.
##
## Storage: one JSON file per game in user://records/<mode>.json (user://records_lab_<port>/ in labs),
## written to a temp file and swapped in (a crash mid-save can't lose the old file; a load falls back to
## the temp file if the swap was cut short). Kept in memory after the first read.
##   {"v": 1, "defs": {stat: def without "by"/"notes"}, "players": {key: {"name", "s": {stat: {"v", "note", "t"}}}},
##    "last_mvp": {...}}

const Wallet = preload("res://scripts/wallet.gd")

const TOP := 5
## The generic stats every game gets (counters).
const GENERIC := {
	"wins": {"label": "Wins", "fmt": "int", "add": true, "order": 100},
	"mvps": {"label": "Times MVP", "fmt": "int", "add": true, "order": 101},
	"played": {"label": "Matches played", "fmt": "int", "add": true, "order": 102},
}
const SKIP_MODES := ["lobby", "lab"]

static var _cache := {}   # mode id -> its data (as in the file)
static var lab_keys := {}  # (labs) peer -> key for fake players with no wallet
static var _match_keys := {}  # peer -> [wallet key, name], everyone seen in this game's matches: a player who
							  # leaves before the results still gets them (match_start, Net's disconnect)
static var _match_mode := ""


static func dir() -> String:
	return "user://records%s/" % Wallet.lab_tag()


## Mode ids become file names: only [a-z0-9_].
static func clean_id(mode_id: String) -> String:
	var out := ""
	for c in mode_id.to_lower():
		if (c >= "a" and c <= "z") or (c >= "0" and c <= "9") or c == "_":
			out += c
	return out.substr(0, 48)


static func _path(mode_id: String) -> String:
	return dir() + mode_id + ".json"


static func _empty() -> Dictionary:
	return {"v": 1, "defs": {}, "players": {}, "last_mvp": {}}


static func data(mode_id: String) -> Dictionary:
	mode_id = clean_id(mode_id)
	if _cache.has(mode_id):
		return _cache[mode_id]
	var d = null
	for p in [_path(mode_id), _path(mode_id) + ".tmp"]:
		var f := FileAccess.open(p, FileAccess.READ)
		if f == null:
			continue
		d = JSON.parse_string(f.get_as_text())
		if d is Dictionary:
			break
	var out := _empty()
	if d is Dictionary:
		for k in ["defs", "players", "last_mvp"]:
			if d.get(k) is Dictionary:
				out[k] = d[k]
	else:   # a file is there but can't be read: keep it aside (.bad) so the next save can't write over it
		for p in [_path(mode_id), _path(mode_id) + ".tmp"]:
			if FileAccess.file_exists(p):
				DirAccess.rename_absolute(p, p + ".bad")
				push_warning("Records: %s can't be read; kept as %s.bad" % [p, p])
	_cache[mode_id] = out
	return out


static func save(mode_id: String) -> void:
	mode_id = clean_id(mode_id)
	if not _cache.has(mode_id) or mode_id == "":
		return
	DirAccess.make_dir_recursive_absolute(dir())
	var path := _path(mode_id)
	var f := FileAccess.open(path + ".tmp", FileAccess.WRITE)
	if f == null:
		return
	f.store_string(JSON.stringify(_cache[mode_id], " "))
	f.close()
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	DirAccess.rename_absolute(path + ".tmp", path)


## Forget what's in memory (labs: the next read comes from disk, as after a restart).
static func forget() -> void:
	_cache.clear()


## (labs) Delete this lab's records.
static func wipe() -> void:
	_cache.clear()
	var d := DirAccess.open(dir())
	if d == null:
		return
	for fn in d.get_files():
		d.remove(fn)


## The wallet key of a person in this match, or "" (no wallet: a bot or a test client).
static func key_of(pid: int) -> String:
	if Net.is_bot(pid):
		return ""
	if lab_keys.has(pid):
		return str(lab_keys[pid])
	var live := str(Net._wallets.get(pid, {}).get("key", ""))
	if live != "":
		return live
	return str(_match_keys.get(pid, ["", ""])[0])   # (left during the match: the key they had)


## A mode loaded (game.gd server_load_mode): remember everyone's wallet key for this game (a new game forgets
## the last one's), so a player who leaves before the results is still recorded.
static func match_start(mode_id: String) -> void:
	if mode_id != _match_mode:
		_match_keys.clear()
		_match_mode = mode_id
	for pid in Net.players:
		remember(pid)


## Keep this player's key (Net calls it when they leave, before their wallet is dropped).
static func remember(pid: int) -> void:
	var k := ""
	if lab_keys.has(pid):
		k = str(lab_keys[pid])
	elif not Net.is_bot(pid):
		k = str(Net._wallets.get(pid, {}).get("key", ""))
	if k != "":
		_match_keys[pid] = [k, str(Net.players.get(pid, {}).get("name", ""))]


static func _name_of(pid: int) -> String:
	if Net.players.has(pid):
		return str(Net.players[pid].get("name", ""))
	return str(_match_keys.get(pid, ["", ""])[1])


# ------------------------------------------------------------------ recording (server)

## The match is over (game.gd finish_match, after Results.build): the generic counters, the mode's stats,
## the MVP. `card` is the results card data.
static func record_match(game, mode, card: Dictionary) -> void:
	var mid := clean_id(str(game.mode_id))
	if mid == "" or mid in SKIP_MODES or mode == null:
		return
	var d := data(mid)
	for k in GENERIC:
		d.defs[k] = GENERIC[k]
	var rows: Array = card.get("rows", [])
	var unit := str(card.get("unit", ""))
	var stats: Dictionary = mode.records_stats() if mode.has_method("records_stats") else {}
	if stats.is_empty() and unit != "":
		# The generic best: the card's value column (PTS, $, FLOOR...), higher is better.
		var by := {}
		for r in rows:
			if float(r.val) >= 0.0:
				by[int(r.pid)] = float(r.val)
		stats = {"score": {"label": "Best score" if unit == "PTS" else "Best (%s)" % unit,
			"fmt": "int", "prefix": "$" if unit == "$" else "", "suffix": "" if unit in ["PTS", "$"] else " " + unit, "by": by}}
	var mvps: Array = []
	var done := {}   # (a player who left and came back has two rows with one key: count them once)
	for r in rows:
		var pid := int(r.pid)
		if bool(r.get("bot", false)):
			continue
		var key := key_of(pid)
		if key == "" or done.has(key):
			continue
		done[key] = true
		var e := _player(d, key, str(r.name))
		_add(e, "played", 1)
		if bool(r.win):
			_add(e, "wins", 1)
		if bool(r.mvp):
			_add(e, "mvps", 1)
	_apply(d, stats)
	# The last MVP: the MVP row(s); with no MVP (one person, the rest bots) the best-placed person.
	for r in rows:
		if bool(r.mvp) and not bool(r.get("bot", false)):
			mvps.append(r)
	var label := "MVP"
	if mvps.is_empty():
		for r in rows:
			if not bool(r.get("bot", false)):
				mvps.append(r)
				label = "TOP PLAYER"
				break
	if not mvps.is_empty():
		var names: Array = mvps.map(func(r): return str(r.name))
		var r0: Dictionary = mvps[0]
		var val := ""
		if mvps.size() == 1:
			for sid in stats:   # the mode's first stat they have ("FLOOR 5", "12 outs")...
				var by: Dictionary = stats[sid].get("by", {})
				if by.has(int(r0.pid)) and str(stats[sid].get("level", "")) == "" and (float(by[int(r0.pid)]) > 0.0 or bool(stats[sid].get("low", false))):
					val = fmt(stats[sid], float(by[int(r0.pid)]))
					break
		if val == "" and float(r0.val) >= 0.0 and unit != "" and mvps.size() == 1:
			val ="%s %s" % [_num(float(r0.val)), unit] if unit != "$" else "$%s" % _num(float(r0.val))
		d.last_mvp = {"label": label, "name": " / ".join(PackedStringArray(names)), "value": val,
			"when": int(Time.get_unix_time_from_system())}
	save(mid)


## Post the mode's records_stats() now (mid-match: kart cup races 1-3). No PLAYED / WINS / MVP.
static func record_stats(game, mode) -> void:
	var mid := clean_id(str(game.mode_id))
	if mid == "" or mid in SKIP_MODES or mode == null or not mode.has_method("records_stats") or bool(mode.practicing):
		return
	var d := data(mid)
	_apply(d, mode.records_stats())
	save(mid)


static func _player(d: Dictionary, key: String, nm: String) -> Dictionary:
	if not d.players.has(key):
		d.players[key] = {"name": nm, "s": {}}
	var e: Dictionary = d.players[key]
	if nm != "":
		e.name = nm
	if not (e.get("s") is Dictionary):
		e.s = {}
	return e


static func _add(e: Dictionary, stat: String, n: int) -> void:
	var cur: Dictionary = e.s.get(stat, {"v": 0, "note": "", "t": 0})
	e.s[stat] = {"v": int(cur.get("v", 0)) + n, "note": "", "t": int(Time.get_unix_time_from_system())}


static func _apply(d: Dictionary, stats: Dictionary) -> void:
	var order := 0
	for sid in stats:
		var s: Dictionary = stats[sid]
		var lvl := str(s.get("level", ""))
		var id := str(sid) + ("@" + lvl if lvl != "" else "")
		var def := {}
		for k in s:
			if k != "by" and k != "notes":
				def[k] = s[k]
		def["order"] = int(s.get("order", order))
		order += 1
		d.defs[id] = def
		var by: Dictionary = s.get("by", {})
		var notes: Dictionary = s.get("notes", {})
		for pid in by:
			var key := key_of(int(pid))
			if key == "":
				continue
			var e := _player(d, key, _name_of(int(pid)))
			if bool(def.get("add", false)):
				_add(e, id, int(by[pid]))
				continue
			var v := float(by[pid])
			var cur = e.s.get(id)
			var low := bool(def.get("low", false))
			if (v <= 0.0 and not low) or is_nan(v) or is_inf(v):
				continue   # (0 outs is no record; a time of INF never happened)
			if cur is Dictionary and (float(cur.v) <= v if low else float(cur.v) >= v):
				continue
			e.s[id] = {"v": v, "note": str(notes.get(pid, "")), "t": int(Time.get_unix_time_from_system())}


# ------------------------------------------------------------------ the summary (server)

static func summary(mode_id: String, peer_id: int, level := "") -> Dictionary:
	var mid := clean_id(mode_id)
	var out := {"mode": mid, "level": level, "personal": [], "server": [], "last_mvp": {}}
	if mid == "":
		return out
	var d := data(mid)
	var me := key_of(peer_id)
	var ids: Array = []
	for id in d.defs:
		var lvl := str(d.defs[id].get("level", ""))
		if lvl == "" or lvl == level:
			ids.append(id)
	ids.sort_custom(func(a, b): return int(d.defs[a].get("order", 50)) < int(d.defs[b].get("order", 50)) if int(d.defs[a].get("order", 50)) != int(d.defs[b].get("order", 50)) else str(a) < str(b))
	for id in ids:
		var def: Dictionary = d.defs[id]
		var table := _table(d, id)
		if table.is_empty():
			continue
		var rows: Array = []
		for i in mini(TOP, table.size()):
			var t: Dictionary = table[i]
			rows.append({"rank": int(t.rank), "name": str(t.name), "value": fmt(def, float(t.v)), "note": str(t.note), "you": t.key == me})
		out.server.append({"id": id, "label": str(def.get("label", id)), "rows": rows})
		if me != "":
			for i in table.size():
				if table[i].key == me:
					out.personal.append({"id": id, "label": str(def.get("label", id)), "value": fmt(def, float(table[i].v)),
						"note": str(table[i].note), "rank": int(table[i].rank)})
					break
	if not d.last_mvp.is_empty():
		var m: Dictionary = d.last_mvp.duplicate()
		m["when"] = int(m.get("when", 0))
		m["ago"] = ago(int(Time.get_unix_time_from_system()) - int(m.when))
		out.last_mvp = m
	return out


## Everyone's value for one stat, best first: [{"key", "name", "v", "note", "t", "rank"}]. Equal values share a
## rank ("1, 1, 3") and are listed by who got there first. Counters at 0 are left out.
static func _table(d: Dictionary, id: String) -> Array:
	var def: Dictionary = d.defs.get(id, {})
	var low := bool(def.get("low", false))
	var add := bool(def.get("add", false))
	var t: Array = []
	for key in d.players:
		var s = d.players[key].get("s", {}).get(id)
		if not (s is Dictionary):
			continue
		if add and float(s.get("v", 0)) <= 0.0:
			continue
		t.append({"key": key, "name": str(d.players[key].get("name", "?")), "v": float(s.get("v", 0)),
			"note": str(s.get("note", "")), "t": int(s.get("t", 0))})
	t.sort_custom(func(a, b):
		if a.v != b.v:
			return a.v < b.v if low else a.v > b.v
		if a.t != b.t:
			return a.t < b.t   # equal: who got there first
		return a.key < b.key)
	for i in t.size():
		t[i]["rank"] = i + 1 if i == 0 or t[i].v != t[i - 1].v else int(t[i - 1].rank)
	return t


## A value as text: "1:23.4" / "41.2 s" (time), "FLOOR 5" / "THE ROOF" (names), "12 kills".
static func fmt(def: Dictionary, v: float) -> String:
	var names: Dictionary = def.get("names", {})
	for k in names:
		if int(k) == int(v) and absf(v - roundf(v)) < 0.001:
			return str(names[k])
	var s := ""
	if str(def.get("fmt", "int")) == "time":
		if v >= 60.0:
			var m := int(v / 60.0)
			s = "%d:%04.1f" % [m, v - m * 60.0]
		else:
			s = "%.1f s" % v
	else:
		s = _num(v)
	return str(def.get("prefix", "")) + s + str(def.get("suffix", ""))


static func _num(v: float) -> String:
	return str(int(roundf(v))) if absf(v - roundf(v)) < 0.05 else "%.1f" % v


static func ago(secs: int) -> String:
	if secs < 60:
		return "just now"
	if secs < 3600:
		return "%d min ago" % (secs / 60)
	if secs < 86400:
		return "%d h ago" % (secs / 3600)
	return "%d d ago" % (secs / 86400)
