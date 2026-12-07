extends RefCounted
## Which seed a procedural level is built from, and how every peer gets it. Design notes: docs/designs/procgen.md.
## First user: Floor Is Lava (games/floor_is_lava/game.gd, prefix "fil").
##
## Seed rules: seed 0 = the classic hand-built level, 1..999999 = generated, -1 = not known yet (a client waiting).
##
## Resolution order (pick() on the server; resolve() is the same without the random fallback, for labs):
##   1. game.replay_level "<prefix>:N": the practice round / a replay rebuilds the same level (level_key());
##   2. --level-seed=N on the command line, else env LEVEL_SEED=N (any procgen mode: sweeps, bug repros);
##   3. --<prefix>-seed=N, else env <PREFIX>_SEED=N (that mode only: --fil-seed=N / FIL_SEED=N);
##   4. inside a lab (--lab=...): 0, the classic level, unless that lab opts in (opts "seeded_labs"; opts
##      "classic_labs" narrows rule 4 to labs whose name starts with that prefix, "" = every lab);
##   5. else Seeded.random_seed() (1..999999). Host only: clients never pick, they wait for the server's.
##
## Handshake checklist for a build_static-built level (copy it, FIL does exactly this):
##   [ ] `var level_seed := -1` on the mode. build_static(): on the server (game == null or game.is_server)
##       build at once from LevelSeed.pick(game, PREFIX, opts) and LevelSeed.send_all(self, level_seed);
##       on a client build nothing seed-dependent yet.
##   [ ] the RPC lives on the MODE NODE (same node path on every peer; a helper object can't take RPCs):
##         @rpc("authority", "call_remote", "reliable")
##         func _c_seed(s: int) -> void: _build_level(s)
##       _build_level(s) returns at once when level_seed >= 0 (a second copy must be harmless).
##   [ ] late joiners: on_player_spawned(p) -> LevelSeed.send(self, p.peer_id, level_seed);
##       on_spectator_joined(pid) -> LevelSeed.send(self, pid, level_seed). (Bots / the host are skipped.)
##   [ ] func level_key() -> String: return LevelSeed.level_key(PREFIX, level_seed)  (pregame.gd stores it
##       in game.replay_level, so practice -> real round and a restart rebuild the same level: rule 1).
##   [ ] seed 0 keeps the classic level: labs written for it keep passing, and it is the sweep's baseline.
##   [ ] show the seed ONLY on the Tab card chip (tab_card(): "team" = "... · " + LevelSeed.label(...)) and in
##       the results details (a line in results()); never as text on the screen.
##   [ ] a lab that hosts + spawns a --join client and compares Seeded.layout_hash() of what each built
##       (FIL: lava_seed_net), and a validator lab over many seeds (FIL: lava_procgen; tools/seed_sweep.py).

const Seeded = preload("res://scripts/procgen/seeded.gd")

const CLASSIC := 0
const UNKNOWN := -1
const RPC := "_c_seed"


## The seed to build (server only): rules 1-5 above. `game` may be null (a headless test); opts:
##   "seeded_labs": Array of lab names that get a random / forced seed instead of the classic level;
##   "classic_labs": String prefix: only labs starting with it default to 0 ("" = every lab, the default).
static func pick(game, prefix: String, opts := {}) -> int:
	var ps := setting_seed(game)
	if ps >= 0:
		return ps
	var s := resolve(prefix, context(game, prefix), opts)
	return s if s >= 0 else Seeded.random_seed()


## Rule 0 (pick() only): the pre-match LEVEL row (scripts/prematch_settings.gd, a mode's {"use": "level"}):
## CLASSIC (0) or a typed SEED wins over everything else; GENERATED (-1, the default) leaves the rules below
## to decide (the practice round's level again, flags, labs, a random one). -1 when the mode has no LEVEL row.
static func setting_seed(game) -> int:
	if game == null or not bool(game.get("is_server")) or game.get("prematch") == null or game.mode == null:
		return UNKNOWN
	var st = game.prematch.store
	if st.mode_id != game.mode_id or not st.has_row("level"):
		return UNKNOWN
	var v = game.mode.setting("level")
	return int(v) if v != null and int(v) >= 0 else UNKNOWN


## Rules 1-4 on an explicit context (see context()); -1 = none of them decided (rule 5: a random seed).
static func resolve(prefix: String, ctx: Dictionary, opts := {}) -> int:
	var rl := str(ctx.get("replay", ""))
	if rl.begins_with(prefix + ":"):
		return maxi(int(rl.substr(prefix.length() + 1)), 0)
	var f := forced(prefix, ctx)
	if f >= 0:
		return f
	var lab := str(ctx.get("lab", ""))
	if lab != "" and lab.begins_with(str(opts.get("classic_labs", ""))) and not lab in (opts.get("seeded_labs", []) as Array):
		return CLASSIC
	return UNKNOWN


## Rules 2-3 only: a seed given on the command line or in the environment; -1 if none.
static func forced(prefix: String, ctx: Dictionary = {}) -> int:
	if ctx.is_empty():
		ctx = context(null, prefix)
	var args: Array = Array(ctx.get("args", []))
	var env: Dictionary = ctx.get("env", {})
	for key in ["--level-seed=", "env:LEVEL_SEED", "--%s-seed=" % prefix, "env:%s_SEED" % prefix.to_upper()]:
		var v := ""
		if key.begins_with("env:"):
			v = str(env.get(key.substr(4), ""))
		else:
			for a in args:
				if str(a).begins_with(key):
					v = str(a).substr(key.length())
					break
		if v.is_valid_int():
			return maxi(int(v), 0)
	return UNKNOWN


## What resolve() looks at, from this process: {"replay": game.replay_level, "lab": Net.lab, "args": the user
## command line args, "env": {"LEVEL_SEED", "<PREFIX>_SEED"} when set}. Labs hand resolve() their own.
static func context(game, prefix: String) -> Dictionary:
	var env := {}
	for k in ["LEVEL_SEED", prefix.to_upper() + "_SEED"]:
		if OS.has_environment(k):
			env[k] = OS.get_environment(k)
	var lab := ""
	var n = Engine.get_main_loop().root.get_node_or_null("/root/Net") if Engine.get_main_loop() is SceneTree else null
	if n != null:
		lab = str(n.get("lab"))
	return {"replay": str(game.replay_level) if game != null else "", "lab": lab, "args": OS.get_cmdline_user_args(), "env": env}


## "<prefix>:<seed>" for mode.level_key() (game.replay_level); "" while the seed isn't known.
static func level_key(prefix: String, s: int) -> String:
	return "%s:%d" % [prefix, s] if s >= 0 else ""


## The seed in a level key ("fil:482913" -> 482913); -1 if the key is another prefix's.
static func from_key(prefix: String, key: String) -> int:
	return maxi(int(key.substr(prefix.length() + 1)), 0) if key.begins_with(prefix + ":") else UNKNOWN


## Server: send the seed to one peer (`_c_seed` on the mode node). Skips the host, bots and labs' stand-ins
## (anything that isn't a connected peer). Safe to call twice: the client ignores a second copy.
static func send(mode: Node, pid: int, s: int, method := RPC) -> void:
	if pid != 1 and s >= 0 and mode.multiplayer.has_multiplayer_peer() and mode.multiplayer.get_peers().has(pid):
		mode.rpc_id(pid, method, s)


## Server: send the seed to everyone watching (players and spectators: Net.audience()).
static func send_all(mode: Node, s: int, method := RPC) -> void:
	var n = mode.get_node_or_null("/root/Net")
	var to: Array = n.audience() if n != null and n.has_method("audience") else Array(mode.multiplayer.get_peers())
	for pid in to:
		send(mode, int(pid), s, method)


## For the Tab card chip / results details: "Tower 482913", "Classic tower", "" while unknown.
static func label(s: int, noun: String, classic := "") -> String:
	if s < 0:
		return ""
	return (classic if classic != "" else "Classic " + noun.to_lower()) if s == CLASSIC else "%s %d" % [noun, s]
