extends RefCounted
## Golden cases: scripts/prematch_settings.gd (C#: port/core/Settings/Settings.cs SettingsSchema,
## tests: port/tests/Settings/SettingsSchemaTests.cs) and the shared fixtures the settings tests build their fake
## hooks from (port/tests/Settings/SettingsFixture.cs).
##
## A "scenario" = one mode id + the raw rows its schema starts from. Real modes: the rows Godot would find (META
## "settings", the built-in script's settings(), or null = default_rows). Lab scenarios: rows set through
## S.lab_schema (as the prematch_settings_* labs do); their "fits" are Callables here and fit NAMES in the fixture
## (the C# fake hooks implement the same two rules by name: see FITS below).

const S = preload("res://scripts/prematch_settings.gd")
const MapVote = preload("res://scripts/map_vote.gd")
const Registry = preload("res://scripts/registry.gd")
const SRC := "scripts/prematch_settings.gd"

const BUILTIN := {
	"elevator": "res://scripts/modes/elevator.gd", "bridge": "res://scripts/modes/tape_bridge.gd",
	"fire": "res://scripts/modes/firefighters.gd", "tug": "res://scripts/modes/tug_of_war.gd",
	"siege": "res://scripts/modes/neighbor_siege.gd", "lunch": "res://scripts/modes/lunch_wars.gd",
	"kart": "res://scripts/modes/kart_race.gd", "paintball": "res://scripts/modes/paintball.gd",
	"tltw": "res://scripts/modes/team_line_tower_wars.gd", "ltw": "res://scripts/modes/line_tower_wars.gd",
}
const PLAYERS := [0, 1, 2, 3, 4, 5, 6, 8, 10, 11, 12, 13, 16, 17]
const MAP_MODES := ["paintball", "kart", "tug", "nosuch"]

## The fits rules (C#: the fake hooks in SettingsFixture.cs implement exactly these by name).
static func fits_big(v, n) -> String:
	return "NEEDS 6+" if str(v) == "big" and n < 6 else ""


static func fits_team(v, n) -> String:
	return ("NEEDS %d+" % (2 * int(v))) if n < 2 * int(v) else ""


## Lab scenarios: [scenario name, mode id, rows]. "fits" holds a name; _lab_rows() swaps in the Callable.
static func lab_scenarios() -> Array:
	return [
		["lab:paintball", "paintball", [{"use": "map"}, {"use": "bots"}, {"use": "rounds"},
			{"id": "floors", "label": "FLOORS", "type": "int", "min": 6, "max": 14, "step": 4, "default": 10},
			{"id": "kind", "label": "TYPE", "type": "choice", "choices": [["ffa", "FREE-FOR-ALL"], ["teams", "TEAMS"]], "default": "ffa"},
			{"id": "team_size", "label": "TEAM SIZE", "type": "choice", "choices": [[2, "2v2"], [3, "3v3"]], "default": 2, "show_if": {"kind": "teams"},
				"fits": "fits_team"},
			{"id": "big", "label": "BIG", "type": "choice", "choices": [["small", "SMALL"], ["big", "BIG"]], "default": "small",
				"fits": "fits_big"},
			{"use": "level"}]],
		["lab:kart", "kart", [{"use": "map", "label": "CUP / TRACK", "votable": false}, {"use": "teams"}, {"use": "it", "advanced": true},
			{"id": "laps", "type": "int", "min": 1, "max": 9, "step": 0},
			{"id": "items", "type": "toggle", "cosmetic": true, "remember": false},
			{"id": "seed2", "type": "seed", "label": "SEED"},
			{"id": "", "label": "NO ID"},
			{"label": "MISSING ID"},
			{"id": "mode", "type": "choice", "choices": [], "help": "empty choices"},
			{"id": "speed", "choices": [[1, "SLOW"], [2, "FAST"], [3, "FASTER"]], "fits": "fits_team", "votable": true, "applies": "level"},
			{"use": "nosuch", "id": "plain"},
			{"id": "big", "choices": [["small", "SMALL"], ["big", "BIG"]], "fits": "fits_big", "votable": true, "show_if": {"items": true}}]],
		["lab:tug", "tug", [{"use": "map"}, {"id": "n", "type": "int", "min": -3, "max": 600, "step": 1, "default": 0},
			{"id": "who", "choices": [["a", "ALPHA"], ["b", "BETA"]], "show_if": {"n": 3, "mode": "x"}}]],
	]


func _norm_row(r: Dictionary, fitnames: Dictionary) -> Dictionary:
	var f = r.get("fits")
	var fname := ""
	if f is Callable:
		fname = str(fitnames.get(str(r.id), ""))
	elif f != null:
		fname = str(f)
	return {"id": str(r.id), "label": str(r.label), "type": str(r.get("type", "choice")), "choices": r.get("choices", []),
		"min": int(r.get("min", 0)), "max": int(r.get("max", 0)), "step": int(r.get("step", 1)), "default": r.get("default"),
		"help": str(r.get("help", "")), "applies": str(r.get("applies", "match")), "remember": bool(r.get("remember", true)),
		"votable": bool(r.get("votable", false)), "advanced": bool(r.get("advanced", false)), "cosmetic": bool(r.get("cosmetic", false)),
		"show_if": r.get("show_if", {}) if r.get("show_if") is Dictionary else {}, "fits": fname}


static func norm_card(c: Dictionary) -> Dictionary:
	return {"id": str(c.id), "name": str(c.name), "pic": str(c.pic), "lo": int(c.lo), "hi": int(c.hi), "ok": bool(c.get("ok", false)),
		"single": bool(c.get("single", false)), "clip": c.clip, "tracks": c.get("tracks", [])}


static func norm_cards(cs: Array) -> Array:
	var out: Array = []
	for c in cs:
		out.append(norm_card(c))
	return out


## Every scenario: [name, mode id, raw rows (fixture form, fits as names) or null, raw rows (Godot form)].
static func scenarios() -> Array:
	var out: Array = []
	var ids: Array = BUILTIN.keys()
	for id in Registry.ids():
		ids.append(id)
	ids.append("nosuch")
	ids.append("lobby")
	ids.append("lab")
	for id in ids:
		var raw = null
		if id in S.NO_SCREEN:
			raw = []
		else:
			var m := Registry.meta(id)
			if m.has("settings") and m.settings is Array:
				raw = m.settings
			elif BUILTIN.has(id):
				var scr = load(BUILTIN[id])
				for f in scr.get_script_method_list():
					if str(f.name) == "settings":
						raw = scr.settings()
		out.append([id, id, raw, raw])
	for ls in lab_scenarios():
		var godot_rows: Array = []
		for r in ls[2]:
			var d: Dictionary = r.duplicate(true)
			if d.has("fits"):
				d["fits"] = Callable(fits_big) if d.fits == "fits_big" else Callable(fits_team)
			godot_rows.append(d)
		out.append([ls[0], ls[1], ls[2], godot_rows])
	return out


static func fitnames_of(sc: Array) -> Dictionary:
	var fn := {}
	if sc[2] is Array:
		for r in sc[2]:
			if r is Dictionary and r.has("fits") and r.has("id"):
				fn[str(r.id)] = str(r.fits)
	return fn


## Make Godot see scenario `sc` (only lab scenarios use lab_schema; real modes pass their script).
static func enter(sc: Array) -> void:
	S.lab_schema.clear()
	S.clear_cache()
	if str(sc[0]).begins_with("lab:"):
		S.lab_schema[sc[1]] = sc[3]


static func rows_of(sc: Array) -> Array:
	enter(sc)
	var scr = load(BUILTIN[sc[1]]) if BUILTIN.has(sc[1]) and not str(sc[0]).begins_with("lab:") else null
	return S.schema(sc[1], scr)


## Values worth trying on a row: its choice values plus strangers of the same kind (bool rows get no ints: GDScript
## `true == 1` is a runtime error in _same, so that pair never happens in the game either).
static func values_for(mode: String, r: Dictionary) -> Array:
	var out: Array = []
	for c in S.choices(mode, r):
		out.append(c[0])
	match str(r.type):
		"toggle":
			out.append_array(["on", "x"])
		"seed":
			out.append_array([-2, 1, 41207, 999999, 1000000])
		"int":
			out.append_array([int(r.min) - 1, int(r.max) + 1, int(r.min) + 1, "x"])
		"map":
			out.append_array(["nope", "court", "cup_thunder", "mall"])
		_:
			var has_bool := false
			for c in S.choices(mode, r):
				if c[0] is bool:
					has_bool = true
			if not has_bool:
				out.append_array(["nope", 7, 3.0, ""])
	return out


func run(w) -> void:
	var items: Array
	var scs := scenarios()
	var saved_lab: String = Net.lab
	Net.lab = "x"   # (lab: no remembered values unless a case sets them; nothing is written)

	# ---- fixtures
	items = []
	for sc in scs:
		items.append({"id": sc[0], "in": {"scenario": sc[0], "mode": sc[1]}, "out": {"raw": sc[2]}})
	w.write_case("scenarios", SRC, items)

	items = []
	for m in MAP_MODES:
		var cf := {}
		for n in PLAYERS:
			cf[str(n)] = norm_cards(MapVote.choices_for(m, n))
		items.append({"id": m, "in": {"mode": m}, "out": {"has_maps": MapVote.has_maps(m),
			"default_choices": norm_cards(MapVote.default_choices(m)), "choices_for": cf}})
	w.write_case("maps", "scripts/map_vote.gd", items)

	# ---- schema: the expanded rows (every key filled), first_choice, defaults (with key order), row lookups
	items = []
	for sc in scs:
		var rows := rows_of(sc)
		var fn := fitnames_of(sc)
		var nr: Array = []
		var firsts: Array = []
		for r in rows:
			nr.append(_norm_row(r, fn))
			firsts.append(S._first_choice(r))
		var d := S.defaults(sc[1])
		var found: Array = []
		for id in ["map", "bots", "rounds", "level", "nope", "", "big", "laps"]:
			found.append(not S.row(sc[1], id).is_empty())
		var dr: Array = []
		for r in S.default_rows(sc[1]):
			dr.append(r)
		items.append({"id": sc[0], "in": {"scenario": sc[0]}, "out": {"rows": nr, "first_choice": firsts, "default_keys": d.keys(),
			"defaults": d, "has": found, "default_rows": dr}})
	w.write_case("schema", SRC, items)

	# ---- choices(r, players) and label_of
	items = []
	var lab_items: Array = []
	var fit_items: Array = []
	for sc in scs:
		var rows := rows_of(sc)
		for r in rows:
			var per := {}
			for n in PLAYERS:
				per[str(n)] = S.choices(sc[1], r, n)
			items.append({"id": "%s/%s" % [sc[0], r.id], "in": {"scenario": sc[0], "row": str(r.id)}, "out": per})
			var vals := values_for(sc[1], r)
			var labels: Array = []
			for v in vals:
				labels.append(S.label_of(sc[1], r, v))
			lab_items.append({"id": "%s/%s" % [sc[0], r.id], "in": {"scenario": sc[0], "row": str(r.id), "values": vals}, "out": labels})
			var fits: Array = []
			for v in vals:
				var byn: Array = []
				for n in PLAYERS:
					byn.append(S.fit_reason(sc[1], r, v, n))
				fits.append(byn)
			fit_items.append({"id": "%s/%s" % [sc[0], r.id], "in": {"scenario": sc[0], "row": str(r.id), "values": vals, "players": PLAYERS},
				"out": fits})
	w.write_case("choices", SRC, items)
	w.write_case("label_of", SRC, lab_items)
	w.write_case("fit_reason", SRC, fit_items)

	# ---- _same
	items = []
	var sv := [3, 3.0, "3", 3.0000000001, 3.1, 4, "x", "", null, true, false, -1, 0, 0.0, "true", "3.0", "<null>", 1, 1.0]
	for a in sv:
		for b in sv:
			if (a is bool and (b is int or b is float)) or (b is bool and (a is int or a is float)):
				continue   # a runtime error in GDScript: never compared in the game
			items.append({"id": "same(%s,%s)" % [JSON.stringify(a), JSON.stringify(b)], "in": {"a": a, "b": b}, "out": S._same(a, b)})
	w.write_case("same", SRC, items)

	# ---- parse(text)
	items = []
	var texts := ["", " 3 ", "3", "5", "1", "best of 3", "BEST OF 5", "one round", "on", "ON", "yes", "No", "off", "0", "-1", "true",
		"FALSE", "generated", "Classic", "random", "RANDOM", "41207", "999999", "1000000", "-5", "abc", "yard", "FOLLOW YARD", "rotation",
		"backyard", "cup_picnic", "court", "THE MALL", "6", "10", "14", "8", "7", "teams", "2", "3v3", "ffa", "small", "BIG", " big ",
		"auto", "HOST PICKS", "fair", "50", "90 S", "3.0", "+3", "0x10", "600", "-3", "2"]
	for sc in scs:
		var rows := rows_of(sc)
		for r in rows:
			var got: Array = []
			for t in texts:
				got.append(S.parse(sc[1], r, t))
			items.append({"id": "%s/%s" % [sc[0], r.id], "in": {"scenario": sc[0], "row": str(r.id), "texts": texts}, "out": got})
	w.write_case("parse", SRC, items)

	# ---- shown(r, values)
	items = []
	var vsets := [{}, {"kind": "teams"}, {"kind": "ffa"}, {"kind": "teams", "team_size": 3}, {"items": true}, {"items": false},
		{"items": "true"}, {"n": 3}, {"n": 3.0, "mode": "x"}, {"n": "3", "mode": "x"}, {"n": 3, "mode": "y"}]
	for sc in scs:
		if not str(sc[0]).begins_with("lab:"):
			continue
		for r in rows_of(sc):
			var got: Array = []
			for vs in vsets:
				got.append(S.shown(r, vs))
			items.append({"id": "%s/%s" % [sc[0], r.id], "in": {"scenario": sc[0], "row": str(r.id), "value_sets": vsets}, "out": got})
	w.write_case("shown", SRC, items)

	# ---- check(id, value, players, values)
	items = []
	for sc in scs:
		var rows := rows_of(sc)
		var d := S.defaults(sc[1])
		var other := d.duplicate()
		other["kind"] = "teams"
		other["items"] = true
		other["n"] = 3
		other["mode"] = "x"
		var ids: Array = []
		for r in rows:
			ids.append(str(r.id))
		ids.append("nope")
		for id in ids:
			var r := S.row(sc[1], id)
			var vals: Array = values_for(sc[1], r) if not r.is_empty() else ["x", 3]
			vals.append(null)
			var got: Array = []
			for v in vals:
				for n in [0, 3, 8]:
					for vs in [d, other]:
						got.append(S.check(sc[1], id, v, n, vs))
			items.append({"id": "%s/%s" % [sc[0], id], "in": {"scenario": sc[0], "row": id, "values": vals, "players": [0, 3, 8],
				"value_sets": [d, other]}, "out": got})
	w.write_case("check", SRC, items)

	# ---- cmdline(args)
	items = []
	var argsets := [[], ["--set=rounds=5"], ["--set=rounds=4"], ["--set=rounds"], ["--set=bots=OFF", "--set=rounds=one round"],
		["--pb-map=mall"], ["--track=court"], ["--cup=cup_inferno"], ["--fil-seed=41207"], ["--level-seed=classic"],
		["--level-seed=0", "--fil-seed=12"], ["--team-size=3", "--set=kind=teams"], ["--deadline-perks=on"], ["--set=nope=1"],
		["--set=map=random", "--set=map=backyard"], ["--set=floors=10", "--set=floors=11"], ["--set=laps=4", "--set=items=yes"],
		["--set=seed2=-1", "--set=big=big", "--set=speed=2"], ["--port=7810", "--set=a=b=c", "--set==3", "--setx=1"],
		["--set=n= 42 ", "--set=who=beta"], ["--set=round_time=90", "--set=floors=14", "--set=laps=5", "--set=match_time=1800"],
		["--set=it=random", "--set=teams=host"]]
	for sc in scs:
		enter(sc)
		rows_of(sc)
		for k in argsets.size():
			items.append({"id": "%s #%d" % [sc[0], k], "in": {"scenario": sc[0], "args": argsets[k]},
				"out": _keyed(S.cmdline(sc[1], argsets[k]))})
	w.write_case("cmdline", SRC, items)

	# ---- resolve + the remembered values (lab name decides use_remembered; memory = prematch.cfg sections)
	items = []
	var mems := [{}, {"rounds": "5", "bots": "off", "map": "mall"}, {"rounds": "4", "map": "rotation", "nope": "1"},
		{"level": "41207", "laps": "5", "items": "false", "map": "cup_thunder"}, {"floors": "14", "kind": "teams", "team_size": "3", "big": "big"},
		{"items": "true", "seed2": "12", "speed": "3", "map": "court"}, {"n": "600", "who": "b", "map": ""}]
	var labs := ["", "x", "prematch_settings_remember"]
	var labdefs := [{}, {"paintball": "park", "kart": "cup_inferno", "tug": "zzz"}]
	for sc in scs:
		if not (str(sc[0]).begins_with("lab:") or sc[0] in ["paintball", "kart", "tug", "artillery", "critter_court", "nosuch", "lobby"]):
			continue
		rows_of(sc)
		for mi in mems.size():
			for lab in labs:
				for ld in labdefs:
					var c := ConfigFile.new()
					for k in mems[mi]:
						c.set_value(sc[1], k, mems[mi][k])
					S._cfg = c
					S._lab_defaults = ld.duplicate()
					Net.lab = lab
					var v := S.resolve(sc[1])
					items.append({"id": "%s mem%d lab=%s labdef=%d" % [sc[0], mi, lab, ld.size()],
						"in": {"scenario": sc[0], "memory": mems[mi], "lab": lab, "lab_defaults": ld},
						"out": {"values": _keyed(v), "map_default": S.map_default(sc[1]), "use_remembered": S.use_remembered()}})
	Net.lab = "x"
	w.write_case("resolve", SRC, items)

	# ---- remember / forget / set_map_default sequences (lab "x": memory untouched, lab defaults; remember lab: the
	# cfg in memory; its save() writes user://prematch_lab.cfg, removed below)
	items = []
	var opsets := [
		[["remember", "rounds", 5], ["remember", "bots", "off"], ["remember", "nope", 1], ["set_map_default", "mall"], ["remember", "map", "park"]],
		[["remember", "level", 41207], ["remember", "level", 0], ["remember", "level", -1], ["forget"], ["remember", "laps", 2]],
		[["set_map_default", ""], ["set_map_default", "cup_picnic"], ["remember", "items", false], ["remember", "items", true], ["forget"], ["set_map_default", "court"]],
		[["remember", "floors", 14], ["remember", "kind", "teams"], ["remember", "team_size", 3], ["remember", "big", "big"], ["remember", "level", 77]],
		[["remember", "seed2", 5], ["remember", "speed", 3], ["remember", "plain", "x"], ["remember", "mode", ""], ["set_map_default", "rotation"]],
	]
	for sc in scs:
		if not (sc[1] in ["paintball", "kart", "tug"]):
			continue
		rows_of(sc)
		for lab in ["x", "prematch_settings_remember"]:
			for k in opsets.size():
				S._cfg = ConfigFile.new()
				S._cfg.set_value(sc[1], "rounds", "3")
				S._cfg.set_value("other", "rounds", "1")
				S._lab_defaults = {}
				Net.lab = lab
				var after: Array = []
				for op in opsets[k]:
					match op[0]:
						"remember":
							S.remember(sc[1], op[1], op[2])
						"forget":
							S.forget(sc[1])
						"set_map_default":
							S.set_map_default(sc[1], op[1])
					var mem := S.remembered(sc[1])
					after.append({"memory": _keyed(mem), "other": _keyed(S.remembered("other")), "map_default": S.map_default(sc[1])})
				items.append({"id": "%s lab=%s ops#%d" % [sc[0], lab, k], "in": {"scenario": sc[0], "lab": lab,
					"memory": {"rounds": "3"}, "other": {"rounds": "1"}, "ops": opsets[k]}, "out": after})
	Net.lab = "x"
	S._cfg = null
	DirAccess.remove_absolute(ProjectSettings.globalize_path("user://prematch_lab.cfg"))
	w.write_case("memory", SRC, items)

	S.lab_schema.clear()
	S.clear_cache()
	Net.lab = saved_lab


## A Dictionary as {"keys": [...in order...], "values": {...}} (golden files sort keys; this keeps the order).
static func _keyed(d: Dictionary) -> Dictionary:
	return {"keys": d.keys(), "values": d.duplicate(true)}
