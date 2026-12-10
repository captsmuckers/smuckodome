extends RefCounted
## Golden cases: scripts/procgen/level_seed.gd (pick, setting_seed, resolve, forced, context, level_key, from_key,
## label) and scripts/modes/round_mode.gd level_seed_for. C#: port/core/Procgen/LevelSeed.cs (card P4-S-FW-05a),
## tests: port/tests/Procgen/LevelSeedTests.cs.
##
## level_seed.gd has no class_name, and round_mode.gd does not compile under --script, so (like artillery_match.gd)
## one composite script is built from the REAL source text: level_seed_for as a method of the composite and
## level_seed.gd as an inner `class LevelSeed`. The engine parts are swapped for shims:
##   OS.has_environment / OS.get_environment -> _x_env (a Dictionary), OS.get_cmdline_user_args() -> _x_args,
##   the /root/Net node -> _x_net ({"lab": ...} or null), Net.lab -> _x_lab,
##   Seeded.random_seed() (the one unseeded draw) -> _x_random_seed(): a fixed value per call, and the calls are
##   counted, so the C# side hands Pick a fake random source and checks it was asked exactly as often.
## The `game` is a FakeGame (is_server, prematch.store {mode_id, has_row}, mode_id, mode.setting, replay_level).

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://scripts/procgen/level_seed.gd"
const RM_PATH := "res://scripts/modes/round_mode.gd"
const SRC := "scripts/procgen/level_seed.gd"
const RM_SRC := "scripts/modes/round_mode.gd:411-418 level_seed_for (+ scripts/procgen/level_seed.gd)"

## The composite's own members: level_seed_for runs on a mode (self.setting, self.game, Net.lab).
const SHIMS := """
var game = null
var _x_lab := ""
var _x_level = null


func setting(key: String):
	return _x_level if key == "level" else null
"""

## Added at the top of the inner class LevelSeed (indented with it).
const LS_SHIMS := """static var _x_env := {}
static var _x_args := PackedStringArray()
static var _x_net = null
static var _x_rand_calls := 0


static func _x_random_seed() -> int:
	_x_rand_calls += 1
	return 900000 + _x_rand_calls
"""

## A fixed fake random seed for the n-th call (1-based): the C# test's fake source returns the same.
const RAND_BASE := 900000


class FakeStore:
	var mode_id := ""
	var rows: Array = []

	func has_row(r: String) -> bool:
		return r in rows


class FakePrematch:
	var store = null


class FakeMode:
	var level = null

	func setting(key: String):
		return level if key == "level" else null


class FakeGame:
	var is_server := true
	var prematch = null
	var mode = null
	var mode_id := ""
	var replay_level := ""


var Comp: GDScript
var LS   # the inner class LevelSeed of Comp


func _build() -> bool:
	var c = Cut.new()
	var ls_src: String = c.cut(PATH, {"consts": ["CLASSIC", "UNKNOWN", "RPC"],
		"funcs": ["pick", "setting_seed", "resolve", "forced", "context", "level_key", "from_key", "label"],
		"swaps": {
			"pick": [["Seeded.random_seed()", "_x_random_seed()"]],
			"context": [["OS.has_environment(k)", "_x_env.has(k)"], ["OS.get_environment(k)", "str(_x_env[k])"],
				["Engine.get_main_loop().root.get_node_or_null(\"/root/Net\") if Engine.get_main_loop() is SceneTree else null", "_x_net"],
				["OS.get_cmdline_user_args()", "_x_args"]],
		}})
	ls_src = "class LevelSeed:\n\t" + (LS_SHIMS + "\n\n" + ls_src).replace("\n", "\n\t")
	var rm_src: String = c.cut(RM_PATH, {"funcs": ["level_seed_for"], "swaps": {"level_seed_for": [
		["preload(\"res://scripts/procgen/level_seed.gd\")", "LevelSeed"],
		["Net.lab", "_x_lab"],
		["preload(\"res://scripts/procgen/seeded.gd\").random_seed()", "LevelSeed._x_random_seed()"],
	]}})
	Comp = c.build("level_seed", ["extends RefCounted", SHIMS, rm_src, ls_src])
	if Comp == null:
		return false
	LS = Comp.LevelSeed
	return LS != null


# ---- input pools ----------------------------------------------------------------------------------------------

const PREFIXES := ["fil", "gn", "ph", "art", "deadline", "Fil", "bump"]
const NOUNS := ["Tower", "Islands", "House", "Map", "Shift", "Floor plan", "ARENA", "Ünïcode"]
const CLASSICS := ["", "", "", "Test range", "Grandma's house", "classic"]
const LABS := ["", "", "lava_procgen", "lava_seed_net", "gn_seed_net", "deadline_box_start", "ph_hide", "art_range",
	"lava"]
const ARGS := ["--level-seed=12", "--level-seed=abc", "--level-seed=", "--level-seed=-3", "--level-seed=+21",
	"--fil-seed=55", "--fil-seed=3.5", "--fil-seed=007", "--gn-seed=-4", "--gn-seed=640", "--ph-seed=+8",
	"--ph-seed=1e3", "--art-seed=31337", "--deadline-seed=999999", "--bump-seed=2", "--Fil-seed=9", "--lab=lava",
	"--join=127.0.0.1", "--level-seed=77", "--fil-seed=x9", "---seed=5", "--no-patch"]
const ENV_KEYS := ["LEVEL_SEED", "FIL_SEED", "GN_SEED", "PH_SEED", "ART_SEED", "DEADLINE_SEED", "BUMP_SEED", "HOME",
	"Fil_SEED"]
const ENV_VALS := ["7", "x", "", "-2", "+11", "0", "123456", "4.5", " 5", "08"]


static func _replays(prefix: String) -> Array:
	return ["", prefix + ":0", prefix + ":482913", prefix + ":-5", prefix + ":abc", prefix + ":12x3", prefix + ":",
		prefix + ":+42", prefix + ":007", prefix + ":1.9", prefix + ":1-2", prefix, "fil:31", "gn:77", "other:5",
		prefix.to_upper() + ":4"]


static func _pick(g: RandomNumberGenerator, a: Array):
	return a[g.randi_range(0, a.size() - 1)]


static func _args(g: RandomNumberGenerator) -> Array:
	var out: Array = []
	for k in g.randi_range(0, 4):
		out.append(_pick(g, ARGS))
	return out


static func _env(g: RandomNumberGenerator) -> Dictionary:
	var out := {}
	for k in g.randi_range(0, 3):
		out[_pick(g, ENV_KEYS)] = _pick(g, ENV_VALS)
	return out


static func _opts(g: RandomNumberGenerator) -> Dictionary:
	var o := {}
	if g.randf() < 0.4:
		var sl: Array = []
		for k in g.randi_range(0, 3):
			sl.append(_pick(g, LABS))
		o["seeded_labs"] = sl
	if g.randf() < 0.35:
		o["classic_labs"] = _pick(g, ["", "lava", "gn_", "zzz", "deadline"])
	return o


## Lab name or null (no /root/Net node).
static func _lab(g: RandomNumberGenerator):
	return null if g.randf() < 0.1 else _pick(g, LABS)


static func _level(g: RandomNumberGenerator):
	return _pick(g, [null, null, -1, -1, 0, 5, 482913, -7])


## A fake game (or null) and its plain-JSON description.
static func _game(g: RandomNumberGenerator, prefix: String, level) -> Array:
	if g.randf() < 0.12:
		return [null, null]
	var fg := FakeGame.new()
	fg.is_server = g.randf() < 0.8
	fg.mode_id = _pick(g, ["fil", "gn", "ph"])
	fg.replay_level = _pick(g, _replays(prefix))
	var j := {"is_server": fg.is_server, "mode_id": fg.mode_id, "replay": fg.replay_level, "prematch": null, "mode": null}
	if g.randf() < 0.8:
		var st := FakeStore.new()
		st.mode_id = fg.mode_id if g.randf() < 0.8 else "other"
		if g.randf() < 0.75:
			st.rows.append("level")
		if g.randf() < 0.5:
			st.rows.append("rounds")
		var pm := FakePrematch.new()
		pm.store = st
		fg.prematch = pm
		j["prematch"] = {"store_mode_id": st.mode_id, "rows": st.rows.duplicate()}
	if g.randf() < 0.9:
		var md := FakeMode.new()
		md.level = level
		fg.mode = md
		j["mode"] = {"level": level}
	return [fg, j]


func _set_process(args: Array, env: Dictionary, lab) -> void:
	LS._x_args = PackedStringArray(args)
	LS._x_env = env
	LS._x_net = null if lab == null else {"lab": lab}
	LS._x_rand_calls = 0


## Context dicts hold a PackedStringArray of args: plain JSON for the golden file.
static func _ctx_json(ctx: Dictionary) -> Dictionary:
	return {"replay": ctx["replay"], "lab": ctx["lab"], "args": Array(ctx["args"]), "env": ctx["env"]}


# ---- cases ----------------------------------------------------------------------------------------------------

func run(w) -> void:
	if not _build():
		return
	_label(w)
	_keys(w)
	_forced(w)
	_resolve(w)
	_context(w)
	_setting_seed(w)
	_pick_case(w)
	_seed_for(w)


func _label(w) -> void:
	var items: Array = []
	var seeds := [-5, -1, 0, 1, 7, 482913, 999999, 1000000, 9223372036854775807]
	for s in seeds:
		for n in NOUNS:
			for c in CLASSICS.slice(2):
				items.append({"id": "%d/%s/%s" % [s, n, c], "in": {"s": s, "noun": n, "classic": c},
					"out": LS.label(s, n, c)})
	# the default `classic` argument
	for s in [-1, 0, 12]:
		items.append({"id": "%d/Tower/default" % s, "in": {"s": s, "noun": "Tower", "classic": null}, "out": LS.label(s, "Tower")})
	w.write_case("label", SRC + ":138-141 label", items)


func _keys(w) -> void:
	var items: Array = []
	for p in PREFIXES:
		for s in [-3, -1, 0, 1, 482913, 999999]:
			items.append({"id": "key %s/%d" % [p, s], "in": {"op": "level_key", "prefix": p, "s": s}, "out": LS.level_key(p, s)})
		for k in _replays(p) + ["fil:9", "fil", "", ":5", "%s:%s" % [p, "99999999"], p + "::3"]:
			items.append({"id": "from %s/%s" % [p, k], "in": {"op": "from_key", "prefix": p, "key": k}, "out": LS.from_key(p, k)})
	w.write_case("keys", SRC + ":122-129 level_key, from_key", items)


func _forced(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 50501
	var items: Array = []
	for n in 300:
		var p: String = _pick(g, PREFIXES)
		var ctx := {"args": _args(g), "env": _env(g)}
		items.append({"id": "f%d" % n, "in": {"prefix": p, "args": ctx["args"], "env": ctx["env"]}, "out": LS.forced(p, ctx)})
	w.write_case("forced", SRC + ":84-101 forced", items)


func _resolve(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 50502
	var items: Array = []
	for n in 400:
		var p: String = _pick(g, PREFIXES)
		var ctx := {"replay": _pick(g, _replays(p)) if g.randf() < 0.6 else "", "lab": _pick(g, LABS),
			"args": _args(g) if g.randf() < 0.5 else [], "env": _env(g) if g.randf() < 0.4 else {}}
		var opts := _opts(g)
		items.append({"id": "r%d" % n, "in": {"prefix": p, "ctx": ctx, "opts": opts}, "out": LS.resolve(p, ctx, opts)})
	w.write_case("resolve", SRC + ":70-81 resolve", items)


func _context(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 50503
	var items: Array = []
	for n in 120:
		var p: String = _pick(g, PREFIXES)
		var args := _args(g)
		var env := _env(g)
		var lab = _lab(g)
		var replay = null if g.randf() < 0.3 else _pick(g, _replays(p))
		var fg = null
		if replay != null:
			fg = FakeGame.new()
			fg.replay_level = replay
		_set_process(args, env, lab)
		var ctx: Dictionary = LS.context(fg, p)
		items.append({"id": "c%d" % n, "in": {"prefix": p, "args": args, "env": env, "lab": lab, "game_replay": replay},
			"out": _ctx_json(ctx)})
	w.write_case("context", SRC + ":106-117 context (OS env / args / Net.lab shimmed)", items)


func _setting_seed(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 50504
	var items: Array = []
	for n in 200:
		var gg := _game(g, "fil", _level(g))
		items.append({"id": "s%d" % n, "in": {"game": gg[1]}, "out": LS.setting_seed(gg[0])})
	w.write_case("setting_seed", SRC + ":57-66 setting_seed", items)


func _pick_case(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 50505
	var items: Array = []
	for n in 400:
		var p: String = _pick(g, PREFIXES)
		var gg := _game(g, p, _level(g))
		var args := _args(g) if g.randf() < 0.4 else []
		var env := _env(g) if g.randf() < 0.3 else {}
		var lab = _lab(g)
		var opts := _opts(g)
		_set_process(args, env, lab)
		var s: int = LS.pick(gg[0], p, opts)
		items.append({"id": "p%d" % n, "in": {"prefix": p, "game": gg[1], "args": args, "env": env, "lab": lab, "opts": opts},
			"out": {"seed": s, "random_calls": LS._x_rand_calls}})
	w.write_case("pick", SRC + ":45-50 pick (random_seed faked: %d + call number)" % RAND_BASE, items)


func _seed_for(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 50506
	var items: Array = []
	for n in 400:
		var p: String = _pick(g, PREFIXES)
		var level = _level(g)
		var gg := _game(g, p, level)
		# the practice -> real round case (replay "<prefix>:0") is the interesting one: make it common
		if gg[0] != null and g.randf() < 0.35:
			gg[0].replay_level = p + ":0"
			gg[1]["replay"] = p + ":0"
		var args := _args(g) if g.randf() < 0.35 else []
		var env := _env(g) if g.randf() < 0.25 else {}
		var lab: String = "" if g.randf() < 0.6 else _pick(g, LABS)
		var opts := _opts(g)
		_set_process(args, env, lab)
		var m = Comp.new()
		m.game = gg[0]
		m._x_lab = lab
		m._x_level = level
		var s: int = m.level_seed_for(p, opts)
		items.append({"id": "q%d" % n, "in": {"prefix": p, "level": level, "game": gg[1], "args": args, "env": env,
			"lab": lab, "opts": opts}, "out": {"seed": s, "random_calls": LS._x_rand_calls}})
	w.write_case("seed_for", RM_SRC, items)
