extends RefCounted
## PRE-MATCH SETTINGS: every mode's settings as data, the shared rows, validation, the server's remembered
## values and the command line (docs/designs/prematch_screen.md section 4). Static helpers; the per-screen
## state (values, votes, locks) lives in scripts/prematch.gd, which the server owns (game.prematch).
##
## A mode declares its rows once:
##   built-ins:  static func settings() -> Array   on the mode script
##   add-ons:    META "settings": [...]             (same shape)
## Each row:
##   {"id": "rounds", "label": "ROUNDS", "type": "choice",          # choice | toggle | int | map | seed | team_mode
##    "choices": [[1, "ONE ROUND"], [3, "BEST OF 3"], [5, "BEST OF 5"]],   # choice / team_mode: [value, label]
##    "min": 0, "max": 0, "step": 0,                                 # int only
##    "default": 3, "help": "How many round wins take the match.",
##    "applies": "match",       # match: read at match start | level: the level (re)builds when it differs
##    "remember": true,         # kept per server per mode in user://prematch.cfg (4.4)
##    "votable": false,         # everyone votes, the host can lock (MAP is true)
##    "advanced": false,        # folded under MORE OPTIONS
##    "cosmetic": false,        # true: a host change doesn't drop everyone's READY (1.3)
##    "show_if": {"team_mode": "teams"},   # only shown / used when another row has this value
##    "fits": "fits_rounds"}    # a static func(value, players) -> "" | "NEEDS 6+" on the mode script (or a Callable)
## A shared row is one line: {"use": "bots"} (any key next to "use" overrides the shared row's own).
## A mode with no settings() gets the defaults: MAP (modes with a map vote, scripts/map_vote.gd) and BOTS.
##
## Server values are filled in this order (later wins): schema default -> remembered (prematch.cfg) ->
## command line (--set=id=value, plus the old flags as aliases: --pb-map, --track, --cup, --deadline-perks,
## --fil-seed, --level-seed, --team-size). Labs (Net.lab != "") skip the remembered values, except the
## prematch_settings_remember lab, which uses a per-port file.
## Modes read a value with mode.setting(id) (scripts/modes/mode.gd): the settled value on the server, the
## schema default anywhere else (send a value a client needs, like a seed).

const MapVote = preload("res://scripts/map_vote.gd")
const Registry = preload("res://scripts/registry.gd")
const Wallet = preload("res://scripts/wallet.gd")
const OLD_CFG := "user://settings.cfg"   # the host's old [host] map_<mode> values (imported once, 4.4)

## The shared rows (4.1).
const SHARED := {
	"map": {"id": "map", "label": "MAP", "type": "map", "default": "rotation", "applies": "level", "remember": true,
		"votable": true, "help": "Everyone votes. The host can lock it."},
	"level": {"id": "level", "label": "LEVEL", "type": "seed", "default": -1, "applies": "level", "remember": true,
		"help": "GENERATED builds a new level, CLASSIC the hand-built one."},
	"bots": {"id": "bots", "label": "BOTS", "type": "choice", "default": "yard", "applies": "level", "remember": true,
		"choices": [["yard", "FOLLOW YARD"], ["on", "ON"], ["off", "OFF"]], "help": "Fill empty places with bots."},
	"rounds": {"id": "rounds", "label": "ROUNDS", "type": "choice", "default": 3, "applies": "match", "remember": true,
		"choices": [[1, "ONE ROUND"], [3, "BEST OF 3"], [5, "BEST OF 5"]], "help": "How many round wins take the match."},
	"teams": {"id": "teams", "label": "TEAMS", "type": "team_mode", "default": "auto", "applies": "level", "remember": true,
		"choices": [["auto", "AUTO BALANCE"], ["shuffle", "SHUFFLE"], ["host", "HOST PICKS"]], "help": "How the teams are made."},
	"it": {"id": "it", "label": "IT", "type": "choice", "default": "fair", "applies": "match", "remember": true,
		"choices": [["fair", "FAIR TURNS"], ["random", "RANDOM"], ["volunteers", "VOLUNTEERS"]], "help": "Who is IT each round."},
}
const ROW_DEFAULTS := {"type": "choice", "applies": "match", "remember": true, "votable": false, "advanced": false,
	"cosmetic": false, "help": "", "min": 0, "max": 0, "step": 1}
## Old flags -> [row id, how to read the value].
const ALIASES := [["--pb-map=", "map"], ["--track=", "map"], ["--cup=", "map"], ["--deadline-perks=", "perks"],
	["--fil-seed=", "level"], ["--level-seed=", "level"], ["--team-size=", "team_size"]]
const NO_SCREEN := ["lobby", "lab"]

static var _schemas := {}         # mode id -> Array of rows (expanded)
static var lab_schema := {}       # mode id -> raw rows: a lab's own schema (prematch_settings_* labs)


# ------------------------------------------------------------------ the schema

## A mode's rows, expanded (shared rows filled in, defaults on every key). `scr`: the mode script, if the
## caller has it (game.mode_script(id)); else it's looked up.
static func schema(mode_id: String, scr = null) -> Array:
	if _schemas.has(mode_id):
		return _schemas[mode_id]
	var raw: Array = []
	if lab_schema.has(mode_id):
		raw = lab_schema[mode_id]
	elif not NO_SCREEN.has(mode_id):
		if scr == null:
			scr = _script_of(mode_id)
		var m := Registry.meta(mode_id)
		if m.has("settings") and m.settings is Array:
			raw = m.settings
		elif scr != null and scr is Script and _has_static(scr, "settings"):
			raw = scr.settings()
		else:
			raw = default_rows(mode_id)
	var out: Array = []
	for r in raw:
		if not r is Dictionary:
			continue
		var row: Dictionary = ROW_DEFAULTS.duplicate()
		if r.has("use") and SHARED.has(str(r.use)):
			row.merge(SHARED[str(r.use)], true)
		row.merge(r, true)
		row.erase("use")
		if not row.has("id") or str(row.id) == "":
			continue
		if not row.has("label"):
			row["label"] = str(row.id).to_upper()
		if not row.has("default"):
			row["default"] = _first_choice(row)
		out.append(row)
	_schemas[mode_id] = out
	return out


## The rows a mode gets before its own port (Batch 3): MAP where there's a map vote, and BOTS.
static func default_rows(mode_id: String) -> Array:
	var out: Array = []
	if MapVote.has_maps(mode_id):
		out.append({"use": "map"})
	out.append({"use": "bots"})
	return out


static func clear_cache() -> void:
	_schemas.clear()


static func _has_static(scr: Script, fn: String) -> bool:
	for m in scr.get_script_method_list():
		if str(m.name) == fn:
			return true
	return false


static func _script_of(mode_id: String):
	var ml = Engine.get_main_loop()
	var g = ml.root.get_node_or_null("Main/Game") if ml is SceneTree else null
	if g != null and g.has_method("mode_script") and g.has_mode(mode_id):
		return g.mode_script(mode_id)
	if Registry.has(mode_id):
		return Registry.script_of(mode_id)
	return null


static func row(mode_id: String, id: String) -> Dictionary:
	for r in schema(mode_id):
		if str(r.id) == id:
			return r
	return {}


static func defaults(mode_id: String) -> Dictionary:
	var d := {}
	for r in schema(mode_id):
		d[str(r.id)] = r.default
	return d


static func _first_choice(r: Dictionary):
	var cs: Array = r.get("choices", [])
	if not cs.is_empty():
		return cs[0][0]
	match str(r.get("type", "")):
		"toggle":
			return false
		"int":
			return int(r.get("min", 0))
		"seed":
			return -1
		"map":
			return "rotation"
	return ""


# ------------------------------------------------------------------ choices, labels, validation

## The values a row can take, in order: [[value, label, why_not], ...] (why_not "" = it fits `players`).
## A seed row lists GENERATED and CLASSIC (a typed seed number is any int 1..999999).
static func choices(mode_id: String, r: Dictionary, players := 0) -> Array:
	var out: Array = []
	match str(r.type):
		"map":
			out.append(["rotation", "ROTATION", ""])
			for c in MapVote.default_choices(mode_id):
				var ok: bool = players <= 0 or (players >= int(c.lo) and players <= int(c.hi))
				if not ok and not MapVote.choices_for(mode_id, players).any(func(x): return x.ok):
					ok = true
				out.append([str(c.id), str(c.name), "" if ok else "FITS %d-%d" % [int(c.lo), int(c.hi)]])
			out.append([MapVote.RANDOM, "RANDOM", ""])
		"toggle":
			out = [[false, "OFF", ""], [true, "ON", ""]]
		"int":
			var lo := int(r.get("min", 0))
			var hi := int(r.get("max", 0))
			var st := maxi(int(r.get("step", 1)), 1)
			var v := lo
			while v <= hi and out.size() < 200:
				out.append([v, str(v), ""])
				v += st
		"seed":
			out = [[-1, "GENERATED", ""], [0, "CLASSIC", ""]]
		_:
			for c in r.get("choices", []):
				out.append([c[0], str(c[1]), ""])
	if r.has("fits") and players > 0:
		for c in out:
			if c[2] == "":
				c[2] = fit_reason(mode_id, r, c[0], players)
	return out


## "" when `value` suits `players` people, else a short reason ("NEEDS 6+").
static func fit_reason(mode_id: String, r: Dictionary, value, players: int) -> String:
	if str(r.type) == "map":
		if str(value) in ["rotation", MapVote.RANDOM]:
			return ""
		for c in choices(mode_id, r, players):
			if str(c[0]) == str(value):
				return str(c[2])
		return "UNKNOWN"
	var f = r.get("fits")
	if f == null or players <= 0:
		return ""
	if f is Callable:
		return str((f as Callable).call(value, players))
	var scr = _script_of(mode_id)
	if scr != null and scr is Script and _has_static(scr, str(f)):
		return str(scr.call(str(f), value, players))
	return ""


## A row's label for a value ("BEST OF 3", "SEED 41207", "FOLLOW YARD").
static func label_of(mode_id: String, r: Dictionary, value) -> String:
	if str(r.type) == "seed":
		var s := int(value)
		return "GENERATED" if s < 0 else ("CLASSIC" if s == 0 else "SEED %d" % s)
	for c in choices(mode_id, r):
		if _same(c[0], value):
			return str(c[1])
	return str(value).to_upper()


static func _same(a, b) -> bool:
	if a is String or b is String:
		return str(a) == str(b)
	if (a is int or a is float) and (b is int or b is float):
		return is_equal_approx(float(a), float(b))
	return a == b


## A value from text (the command line, a client's request): typed for the row, or null if it isn't one.
static func parse(mode_id: String, r: Dictionary, text: String):
	text = text.strip_edges()
	match str(r.type):
		"toggle":
			if text.to_lower() in ["1", "true", "on", "yes"]:
				return true
			if text.to_lower() in ["0", "false", "off", "no"]:
				return false
			return null
		"int":
			if not text.is_valid_int():
				return null
			var v := int(text)
			if v < int(r.min) or v > int(r.max) or (v - int(r.min)) % maxi(int(r.step), 1) != 0:
				return null
			return v
		"seed":
			match text.to_lower():
				"generated", "random", "-1":
					return -1
				"classic", "0":
					return 0
			if text.is_valid_int() and int(text) > 0 and int(text) <= 999999:
				return int(text)
			return null
	for c in choices(mode_id, r):
		if str(c[0]) == text or str(c[1]).to_lower() == text.to_lower():
			return c[0]
	return null


## Is this row shown (and used) with these values? (show_if)
static func shown(r: Dictionary, values: Dictionary) -> bool:
	var si = r.get("show_if")
	if not si is Dictionary:
		return true
	for k in si:
		if not _same(values.get(k), si[k]):
			return false
	return true


## Why a change is refused ("" = fine): an unknown row, a value that isn't one of the row's, a hidden row,
## or one that doesn't suit the head count. (Who may change it is prematch.gd's check.)
static func check(mode_id: String, id: String, value, players: int, values: Dictionary) -> String:
	var r := row(mode_id, id)
	if r.is_empty():
		return "unknown row"
	if value == null:
		return "bad value"
	if not shown(r, values):
		return "hidden"
	if str(r.type) == "seed":
		return "" if int(value) >= -1 and int(value) <= 999999 else "bad value"
	var known := false
	for c in choices(mode_id, r):
		if _same(c[0], value):
			known = true
	if not known:
		return "bad value"
	var why := fit_reason(mode_id, r, value, players)
	return ("doesn't fit: " + why) if why != "" else ""


# ------------------------------------------------------------------ the command line

## --set=id=value (any row) and the old flags as aliases. Unknown rows and bad values are dropped (logged).
static func cmdline(mode_id: String, args = null) -> Dictionary:
	if args == null:
		args = OS.get_cmdline_user_args()
	var out := {}
	for a in args:
		var s := str(a)
		var id := ""
		var txt := ""
		if s.begins_with("--set="):
			var kv := s.substr(6)
			if not "=" in kv:
				continue
			id = kv.get_slice("=", 0)
			txt = kv.substr(id.length() + 1)
		else:
			for al in ALIASES:
				if s.begins_with(al[0]):
					id = al[1]
					txt = s.substr(str(al[0]).length())
		if id == "":
			continue
		var r := row(mode_id, id)
		if r.is_empty():
			continue
		var v = parse(mode_id, r, txt)
		if v == null:
			Net.log_line("Pre-match: --set %s=%s isn't a %s value (ignored)" % [id, txt, mode_id])
			continue
		out[id] = v
	return out


## The values a screen opens with: default -> remembered -> command line.
static func resolve(mode_id: String, players := 0) -> Dictionary:
	var v := defaults(mode_id)
	if use_remembered():
		var mem := remembered(mode_id)
		for k in mem:
			var r := row(mode_id, k)
			if r.is_empty() or not bool(r.remember):
				continue
			var x = parse(mode_id, r, str(mem[k]))
			if x != null:
				v[k] = x
	if v.has("map") and map_default(mode_id) != "":   # (labs: the host DEFAULT MAP lives in memory)
		v["map"] = map_default(mode_id)
	v.merge(cmdline(mode_id), true)
	return v


# ------------------------------------------------------------------ remembered per server, per mode (4.4)

static var _cfg = null


static func use_remembered() -> bool:
	return Net.lab == "" or Net.lab == "prematch_settings_remember"


static func cfg_path() -> String:
	return "user://prematch%s.cfg" % Wallet.lab_tag()


static func _load() -> ConfigFile:
	if _cfg == null:
		_cfg = ConfigFile.new()
		_cfg.load(cfg_path())
	return _cfg


## Forget what's in memory (the remember lab: "a server restart").
static func reload_cfg() -> void:
	_cfg = null


static func remembered(mode_id: String) -> Dictionary:
	var c := _load()
	var out := {}
	if c.has_section(mode_id):
		for k in c.get_section_keys(mode_id):
			out[k] = c.get_value(mode_id, k)
	return out


## Store a row's value (as text). A seed is never kept (a one-off: GENERATED is stored instead).
static func remember(mode_id: String, id: String, value) -> void:
	if not use_remembered():
		return
	var r := row(mode_id, id)
	if r.is_empty() or not bool(r.remember):
		return
	if str(r.type) == "seed" and int(value) > 0:
		value = -1
	var c := _load()
	c.set_value(mode_id, id, str(value))
	c.save(cfg_path())


## RESET: the mode's remembered values go.
static func forget(mode_id: String) -> void:
	if not use_remembered():
		return
	var c := _load()
	if c.has_section(mode_id):
		c.erase_section(mode_id)
	c.save(cfg_path())


## The MAP row's remembered default ("" = the rotation): the vote menu's host DEFAULT MAP reads this
## (map_vote.gd default_for / set_default forward here).
static func map_default(mode_id: String) -> String:
	if not use_remembered():
		return str(_lab_defaults.get(mode_id, ""))
	var v := str(remembered(mode_id).get("map", ""))
	return "" if v == "rotation" else v


static var _lab_defaults := {}   # (labs without a file: the host DEFAULT MAP in memory only)


static func set_map_default(mode_id: String, id: String) -> void:
	if not use_remembered():
		_lab_defaults[mode_id] = id
		return
	var c := _load()
	c.set_value(mode_id, "map", id if id != "" else "rotation")
	c.save(cfg_path())


## The one-time import (4.4): the host's old settings.cfg [host] map_<mode> values, for modes the server
## has nothing for yet. `old`: {mode id: map id}. Returns the modes imported.
static func import_old(old: Dictionary) -> Array:
	var done: Array = []
	var c := _load()
	if bool(c.get_value("_import", "done", false)):
		return done
	for m in old:
		var v := str(old[m])
		if v == "" or not MapVote.has_maps(str(m)) or not MapVote.default_ok(str(m), v):
			continue
		if remembered(str(m)).has("map"):
			continue
		c.set_value(str(m), "map", v)
		done.append(str(m))
	c.set_value("_import", "done", true)
	if use_remembered():
		c.save(cfg_path())
	return done


## The host's side of the import: what its old settings.cfg says (read on the host's own machine).
static func old_host_values() -> Dictionary:
	var c := ConfigFile.new()
	c.load(OLD_CFG)
	var out := {}
	for m in MapVote.MODES:
		var v := str(c.get_value("host", "map_" + m, ""))
		if v != "":
			out[m] = v
	return out
