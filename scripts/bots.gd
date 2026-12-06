extends RefCounted
## Bots for every game (owner 2026-12-05: "need an option to play with/without bots for all game modes, it's
## hard to playtest some of these by myself"). One server setting, BOTS ON / OFF, set by the host on the BOTS
## box in the yard (scripts/lobby/bots_board.gd: aim + LEFT CLICK), kept for the whole server session (a
## static: the lobby and every match are rebuilt, this isn't). Default ON (what the games did before).
##
## ON:  every game fills its empty places with bots, so one person can play (and test) every game.
##   - Games with their own filler (NATIVE below: CPU racers, filler squads, bot lanes / slots...) keep
##     their own rule and sizes; they only ask Bots.on().
##   - Every other game gets GENERIC filler: bodies spawned right after the people at the match start,
##     up to FILL_TO (or the game's minimum, if that's more; never over its maximum), driven every tick by
##     the game's own bot_input(pid, t) (every round-based add-on game has one; Tug, Elevator, Bridge, Fire
##     Wars and Siege since the bot AI pass, scripts/bot_brain.gd). Games with no bot AI at all (NO_AI) get
##     wandering bots that walk, jump, grab and slap at random: the match runs and ends, but they don't
##     really play.
##   - The vote counts them: a game's minimum players is met (lobby.gd fits / range_note), so a solo
##     player can vote for 2+ player games.
## OFF: no filler at all. Games whose structure needs an opponent (lanes, MOBA slots) leave the empty
##   places empty (no body, no AI), and the vote's minimums count people only.
##
## Filler bodies are not in Net.players: mode.is_bot_id() already treats them as bots (no titles, MVP or
## pay), pregame / results / votes don't count them. Peer ids FIRST_ID.. (labs use 900-960; modes' own
## fillers use 900+/940+/950+ or negative ids, all only while generic filler is off for that mode).
## Labs: bots_<mode> (a solo player with bots on starts, the bots move, the match ends) and bots_off_<mode>
## (no bot appears), scripts/bots_lab.gd.

const FILL_TO := 4
const FIRST_ID := 800
## Games with their own filler: they only check Bots.on() (and Bots.lab_fill() in their lab gate).
const NATIVE := ["kart", "paintball", "hottub", "lunch", "ltw", "tltw", "bucket_brigade", "critter_court",
	"driveway_hockey", "mow_your_stripes", "deadline", "sentai"]
## Games without any bot AI: generic filler wanders (listed so labs and the report know).
const NO_AI := ["moving", "bombs"]   # (both out of the vote list: parked / --mode only)
const NAMES := ["Bot Barb", "Bot Chet", "Bot Dot", "Bot Earl", "Bot Fran", "Bot Gus", "Bot Hank", "Bot Ida",
	"Bot Jo", "Bot Kip", "Bot Lou", "Bot Mo", "Bot Ned", "Bot Opal", "Bot Pip"]

## "on" / "off" (server; clients read the lobby HUD's "bots").
static var setting := "on"
## --bots=off on the command line (dedicated servers, screenshots) sets the start value once.
static var _cmd_done := false

static var _t := 0.0
static var _ids: Array = []        # generic filler peers in this match
static var _mode_inst := 0


## The per-match override ("" = none, "on" / "off"): the pre-match screen (docs/designs/prematch_screen.md)
## can set it for the match it's about to start; it's cleared when the lobby loads (Bots.fill).
static var match_override := ""


static func set_match_override(m: String) -> void:
	match_override = m if m in ["on", "off"] else ""


static func on() -> bool:
	if match_override != "":
		return match_override == "on"
	if not _cmd_done:
		_cmd_done = true
		for a in OS.get_cmdline_user_args():
			if str(a) == "--bots=off" or str(a) == "--no-bots":
				setting = "off"
		if Net.lab.begins_with("bots_off"):
			setting = "off"
	return setting != "off"


static func set_on(v: bool) -> void:
	on()   # (reads the command line first, so it can't overwrite this later)
	setting = "on" if v else "off"


## Labs that test the filler itself: modes' own fillers are off in most labs; these turn them back on.
static func lab_fill() -> bool:
	return Net.lab.begins_with("bots_") and not Net.lab.begins_with("bots_off")


## A mode's filler may run: a real game, or a bots_ lab, and the setting is ON.
static func fill_ok() -> bool:
	return on() and (Net.lab == "" or lab_fill())


## The vote's player count: with bots on, a game's minimum is filled by bots (the maximum still counts people).
static func vote_ok(n: int, lo: int, hi: int, bots_on: bool) -> bool:
	return (n >= lo or bots_on) and n <= hi


static func is_filler(pid: int) -> bool:
	return _ids.has(pid)


static func fillers() -> Array:
	return _ids.duplicate()


## Server, right after the people spawned at a match start (game.gd server_load_mode).
static func fill(g) -> void:
	_ids.clear()
	_t = 0.0
	_mode_inst = g.mode.get_instance_id() if g.mode != null else 0
	if g.mode_id == "lobby":
		match_override = ""   # (a match's own BOTS choice ends with it)
	if g.mode_id == "lobby" or g.mode_id == "lab" or NATIVE.has(g.mode_id) or not fill_ok():
		return
	var r: Array = load("res://scripts/modes/lobby.gd").players_of(g.mode_id)   # (load: lobby.gd preloads this file)
	var want := clampi(maxi(FILL_TO, int(r[0])), 1, int(r[1]))
	var have := 0
	for pid in g.players_by_peer:
		if Net.players.has(pid):
			have += 1
	var k := 0
	while have + k < want:
		var pid := FIRST_ID + k
		var d: Dictionary = {"peer": pid, "name": NAMES[k % NAMES.size()], "color": Color.from_hsv(fmod(0.13 + k * 0.29, 1.0), 0.55, 0.9)}
		d.merge(g.mode.spawn_data(pid), true)
		var p = g.spawn("player", g.mode.spawn_point(pid, have + k), d)
		if p == null:
			break
		g.mode.on_player_spawned(p)
		_ids.append(pid)
		k += 1
	if k > 0:
		Net.log_line("Bots: %d filler bot%s join %s (BOTS ON in the yard)" % [k, "" if k == 1 else "s", g.mode_id])


## Server, every play tick: the filler presses what the game's bot AI says.
static func drive(g, dt: float) -> void:
	if _ids.is_empty() or g.mode == null:
		return
	if g.mode.get_instance_id() != _mode_inst:
		_ids.clear()
		return
	_t += dt
	var ai: bool = g.mode.has_method("bot_input")
	for pid in _ids:
		if not g.players_by_peer.has(pid):
			continue
		var i = g.mode.bot_input(pid, _t) if ai else wander(pid, _t)
		g.inputs[pid] = i if i is Dictionary else {}


## No bot AI: walk about, now and then jump, grab or slap (round_mode's default bot_input).
static func wander(pid: int, t: float) -> Dictionary:
	var a := t * 0.7 + pid
	return {"m": Vector2(cos(a), sin(a)), "b": (1 if fmod(t + pid, 2.0) < 0.1 else 0) | (2 if fmod(t, 3.0) < 1.5 else 0) | (4 if fmod(t + pid * 0.3, 1.7) < 0.1 else 0)}
