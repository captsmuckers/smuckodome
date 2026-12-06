extends "res://scripts/modes/mode.gd"
## Backyard hangout: run around, mess around, and vote for the next game in the vote menu (V / Y).

## Games you can vote for: [mode id, name, type]. Descriptions come from scripts/intros.gd,
## pictures from res://ui/levels/<id>.png.
const GAMES := [
	["moving", "MOVING DAY", "Teams"], ["elevator", "ELEVATOR OF DOOM", "Free-for-all"],
	["fire", "FIRE WARS", "Teams"], ["bridge", "DUCT TAPE BRIDGE", "Teams"], ["hottub", "HOT TUB RALLY", "Teams"],
	["tug", "TUG OF WAR", "Teams"], ["siege", "NEIGHBOR SIEGE", "Teams"],
	["kart", "CUL-DE-SAC CUP", "Free-for-all"], ["paintball", "BACKYARD PAINTBALL", "Teams"],
	["lunch", "LUNCH WARS", "Teams"],
	# (2026-11-29, the owner: both Tower Wars stay, as ONE vote entry; the voters pick free-for-all or
	# teams on its card: "towers:ltw" / "towers:tltw". --mode=ltw / tltw still run them directly.)
	["towers", "TOWER WARS", "Free-for-all / Teams"],
]
## TOWER WARS' two types: [vote id, mode id, label].
const TOWER_TYPES := [["towers:ltw", "ltw", "FREE-FOR-ALL"], ["towers:tltw", "tltw", "TEAMS"]]
## How long a game runs (vote tags; plain Random skips LONG). Add-on games: META "length", else "quick" -> QUICK,
## else MEDIUM. 2026-11-29 (games review: "label length in the vote menu and exclude Long from plain Random").
const LENGTH := {"lunch": "LONG", "towers": "LONG", "ltw": "LONG", "tltw": "LONG",
	"moving": "MEDIUM", "elevator": "MEDIUM", "fire": "MEDIUM", "bridge": "MEDIUM", "hottub": "MEDIUM", "tug": "MEDIUM",
	"siege": "MEDIUM", "kart": "MEDIUM", "paintball": "MEDIUM"}
## Player ranges for the built-in games ([min, max]); add-on games use META "players". The vote menu greys a
## game out of range (the host can still pick it, for testing). 1-vs-All games need 3 (games review).
const PLAYERS := {"lunch": [1, 12], "towers": [1, 16], "ltw": [1, 16], "tltw": [2, 16], "paintball": [1, 16], "kart": [1, 16],
	"moving": [2, 16], "elevator": [2, 16], "fire": [2, 16], "bridge": [2, 16], "tug": [2, 16], "siege": [2, 16]}
const DEFAULT_PLAYERS := [2, 12]
## Short best-of-3 games (see FUTURE_GAMES.md) get a QUICK tag and their own filter in the vote menu.
const QUICK := []
## Vote menu filters: "all", "quick", or a game type. A random vote can be limited to one: "random:Teams".
const FILTERS := [["all", "All"], ["quick", "Quick"], ["Teams", "Teams"], ["Free-for-all", "Free-for-all"],
	["Co-op", "Co-op"], ["Crews", "Crews"], ["1 vs All", "1 vs All"]]
const VOTE_TIME := 5.0
## Voting closes this long after the first vote, even if not everyone has voted.
const VOTE_WINDOW := 20.0   # (30 -> 20, games review 2026-11-29)
const Registry = preload("res://scripts/registry.gd")
const Teams = preload("res://scripts/teams.gd")
const Bots = preload("res://scripts/bots.gd")
const BotsBoard = preload("res://scripts/lobby/bots_board.gd")
const VoteMenu = preload("res://scripts/ui/vote_menu.gd")
## The game that was just played: a random pick skips it (survives the lobby being rebuilt).
static var last_played := ""
## The toy yard (scripts/lobby/): layout, garage + toy rack, courts, throw games. Child nodes with the
## same names on every peer (their RPCs line up); all freed with the lobby when a match loads.
const Yard = preload("res://scripts/lobby/yard.gd")
const PARTS := [["Toys", preload("res://scripts/lobby/toys.gd")], ["Courts", preload("res://scripts/lobby/courts.gd")],
	["Throws", preload("res://scripts/lobby/throws.gd")], ["YardLab", preload("res://scripts/lobby/yard_lab.gd")],
	["CasinoArea", preload("res://scripts/lobby/casino_area.gd")], ["CasinoLab", preload("res://scripts/lobby/casino_lab.gd")],
	["Titles", preload("res://scripts/lobby/titles.gd")], ["BotsBoard", BotsBoard]]
var toys
var courts
var throws
var yard_lab
var casino = null   # SMUCKO'S, the basement casino (scripts/lobby/casino.gd): null while nobody is down there
var casino_area     # the cellar doors, and when the casino exists (scripts/lobby/casino_area.gd)
var casino_lab
var titles   # champion crown + dunce cap (scripts/lobby/titles.gd)
var bots_board   # the BOTS box: bots on / off for every game (scripts/lobby/bots_board.gd, scripts/bots.gd)

var countdown := -1.0
var voted := 0
var total := 0
var _leader := -1


func _init() -> void:
	cam_dist = 8.0
	cam_pitch = -20.0
	title = "THE YARD"
	spawn_center = Vector3(0, 1.3, 4)
	cam_offset = Vector3(0, 11, 11)
	net_zones = true   # (snapshots by area: the yard's bodies to the yard, the casino's to the casino: net_zone)


func build_static() -> void:
	var c := Yard.CENTER
	var sz := Yard.SIZE
	Build.box(self, Vector3(sz.x, 1, sz.z), c + Vector3(0, -0.5, 0), GRASS)
	# Street-level ground beyond the fence, so the neighbors' houses stand on something
	Build.box(self, Vector3(150, 0.2, 150), c + Vector3(0, -0.12, 0), GRASS.darkened(0.12), Vector3.ZERO, false)
	# Picket fence (models) with invisible walls
	for s in [-1, 1]:
		Build.collider(self, Vector3(sz.x, 1.2, 0.3), c + Vector3(0, 0.6, sz.z * 0.5 * s))
		Build.collider(self, Vector3(0.3, 1.2, sz.z), c + Vector3(sz.x * 0.5 * s, 0.6, 0))
	var k4 := [Vector3(Yard.X0, 0, Yard.Z0), Vector3(Yard.X1, 0, Yard.Z0), Vector3(Yard.X1, 0, Yard.Z1), Vector3(Yard.X0, 0, Yard.Z1)]
	for k in 4:
		Build.fence_line(self, k4[k], k4[(k + 1) % 4])
	if Net.dedicated or not Build.Models.exists("suburban/fence"):
		for s in [-1, 1]:   # no models: the old white walls
			Build.box(self, Vector3(sz.x, 1.0, 0.2), c + Vector3(0, 0.5, sz.z * 0.5 * s), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
			Build.box(self, Vector3(0.2, 1.0, sz.z), c + Vector3(sz.x * 0.5 * s, 0.5, 0), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
	# The name is lettered on the house front (it used to float in the sky over the yard, a billboard
	# that sat right under the HUD's LOBBY title from the spawn camera).
	for l in [Build.label(self, "SMUCKODOME", Vector3(0, 8.0, -20.55), 150, Color(1, 0.95, 0.6), false),
			Build.label(self, "Smuck Happens.", Vector3(0, 6.95, -20.55), 64, Color(1, 0.75, 0.45), false)]:
		l.double_sided = false
	# (the vote hint lives on the HUD; no floating sign for it)
	# The house behind the yard (model) or the old facade
	if Build.model(self, "suburban/building-type-b", Vector3(0, 0, -27), Vector3(20, 0, 0), 0.0) == null:
		Build.box(self, Vector3(16, 6, 1), Vector3(0, 3, -18.5), WALL)
		Build.box(self, Vector3(17, 0.6, 3), Vector3(0, 6.3, -18), Color(0.55, 0.2, 0.2))
		Build.box(self, Vector3(1.6, 2.6, 0.2), Vector3(0, 1.3, -17.9), DARK_WOOD)
	# Neighbors
	var nb := [["suburban/building-type-e", Vector3(-42, 0, -6), 90.0], ["suburban/building-type-k", Vector3(-42, 0, 16), 90.0],
		["suburban/building-type-n", Vector3(42, 0, -6), -90.0], ["suburban/building-type-s", Vector3(42, 0, 16), -90.0],
		["suburban/building-type-g", Vector3(-26, 0, -30), 0.0], ["suburban/building-type-t", Vector3(26, 0, -30), 0.0]]
	for h in nb:
		Build.model(self, h[0], h[1], Vector3(14, 0, 0), h[2])
	# Trees with solid trunks, planters, a stepping-stone path to the pads
	for t in [Vector3(-13, 0, -18.5), Vector3(13, 0, -18.5), Vector3(15, 0, 25.5), Vector3(19.5, 0, 12.5), Vector3(-1.5, 0, 25.5)]:
		# (2026-12-05: the trunk follows the model's, built on every peer, the dedicated server too: it used to
		# be a 0.7 m box made only where the model was drawn, so prod had no trees. Yaw from the spot, not
		# randf(), so every peer's trunk is the same. Lab: hitbox_trees_lobby)
		var ty := fmod(absf(t.x * 37.0 + t.z * 91.0), 360.0)
		Build.model(self, "suburban/tree-large", t, Vector3(0, 7.5, 0), ty)
		preload("res://scripts/model_hull.gd").trunk(self, "suburban/tree-large", t, Vector3(0, 7.5, 0), ty, 0.7, 3.0).set_meta("tree", true)
	for p in [Vector3(-6, 0, -19), Vector3(6, 0, -19)]:
		Build.model(self, "suburban/planter", p, Vector3(2.6, 0, 0))
	for i in 4:
		Build.model(self, "suburban/path-stones-long" if i % 2 == 0 else "suburban/path-stones-messy",
			Vector3(0, 0.01, 3.0 - i * 2.2), Vector3(0, 0, 2.2), 0.0 if i % 2 == 0 else 180.0)
	# Wardrobe: stand on the pad, press Use to change your look
	Build.box(self, Vector3(5.2, 0.08, 3.2), WARDROBE + Vector3(0, 0.04, 0), Color(0.65, 0.4, 0.85))
	Build.board(self, "MIRROR", WARDROBE + Vector3(0, 0, -2.1), 0.0, 40, Build.SIGN_INK, Build.SIGN_FACE, 2.7)
	Build.hint(self, "press Use to change your look", WARDROBE + Vector3(0, 1.9, 0.4), 26, Color(0.95, 0.85, 1.0), 7.0)
	Build.model(self, "furniture/coatRackStanding", WARDROBE + Vector3(-2.3, 0, -1.3), Vector3(0, 2.0, 0))
	for mx in [-1.0, 1.0]:
		Build.model(self, "furniture/bathroomMirror", WARDROBE + Vector3(mx, 0.6, -1.55), Vector3(0, 1.8, 0))
	# Hall of Fame board (text comes from the server's party ledger)
	Build.box(self, Vector3(6.5, 6.0, 0.3), Vector3(-13.5, 3.0, -15.0), DARK_WOOD)
	var board := Build.label(self, "HALL OF FAME", Vector3(-13.5, 3.2, -14.8), 30, Color(1, 0.95, 0.75), false)
	board.name = "Board"
	# Grill and a sad kiddie pool for vibes (the pool washes paint off)
	Build.cyl(self, 0.5, 0.9, Vector3(-12, 0.45, 6), BLACK)
	Build.cyl(self, 1.8, 0.35, Vector3(-11, 0.17, -1), Color(0.3, 0.7, 1.0))
	# The toy yard
	Yard.build(self)
	for pt in PARTS:
		var n: Node3D = pt[1].new()
		n.name = pt[0]
		n.mode = self
		n.game = game
		add_child(n)
		n.build()
	toys = get_node("Toys")
	courts = get_node("Courts")
	throws = get_node("Throws")
	yard_lab = get_node("YardLab")
	casino_area = get_node("CasinoArea")
	casino_lab = get_node("CasinoLab")
	titles = get_node("Titles")
	bots_board = get_node("BotsBoard")
	_hard_walls()
	preload("res://scripts/lobby/perf_area_lab.gd").attach(game)   # (--lab=areaprobe_yard: what a yard client costs)


## Hard walls (playtest 2026-11-28): a 45 m player-only wall along the whole fence line, so balloons
## (they top out at 8 m) and launches can't carry anyone over the fence or off the map, and the same round
## SMUCKO'S down in the cellar (its walls are open-topped). Balls and junk still fly over (Mode.wall_in).
func _hard_walls() -> void:
	wall_in(Vector3(Yard.X0, -2.0, Yard.Z0), Vector3(Yard.X1, 0, Yard.Z1))
	const CL = preload("res://scripts/lobby/casino/layout.gd")
	var cb: AABB = CL.wall_box()   # (the main room and the Rec Room behind it)
	wall_in(cb.position, cb.end)


func server_start() -> void:
	# Garage vehicles, rack toys, balls, pins, beanbags and cans live in scripts/lobby/.
	for n in [toys, courts, throws, yard_lab, casino_area, casino_lab, bots_board]:
		n.server_start()
	for i in 3:
		furniture("Trash Can", {"shape": "cyl", "radius": 0.35, "height": 0.9, "color": Color(0.4, 0.45, 0.4), "mass": 6.0, "fragility": 0.0, "model": "furniture/trashcan"}, Vector3(-4 + i * 0.9, 0.5, 12))
	game.spawn("prop", Vector3(3, 1, 2), {"shape": "sphere", "radius": 0.45, "color": Color(1, 0.3, 0.3), "mass": 1.0, "bounce": 0.8, "fragility": 0.0})
	game.spawn("prop", Vector3(-3, 1, 2), {"shape": "sphere", "radius": 0.45, "color": Color(0.3, 0.5, 1), "mass": 1.0, "bounce": 0.8, "fragility": 0.0})
	for i in 6:
		game.spawn("prop", Vector3(16 + (i % 3) * 0.6, 0.3 + (i / 3) * 0.55, 4), {"size": Vector3(0.5, 0.5, 0.5), "color": Color(0.7, 0.55, 0.35), "mass": 5.0, "fragility": 0.0, "model": "furniture/cardboardBoxClosed"})
	for i in 3:
		game.spawn("prop", Vector3(-8 + i * 1.5, 0.4, 15), {"parts": [
			{"shape": "cyl", "radius": 0.18, "height": 0.5, "color": Color(0.2, 0.4, 0.9)},
			{"shape": "sphere", "radius": 0.16, "offset": Vector3(0, 0.35, 0), "color": Color(1, 0.85, 0.7)},
			{"shape": "cyl", "radius": 0.02, "height": 0.35, "offset": Vector3(0, 0.6, 0), "color": Color(0.9, 0.1, 0.1), "nocol": true},
		], "mass": 3.0, "fragility": 0.0})


var _board_t := 0.0
const WARDROBE := Vector3(-5.5, 0, 3.5)
var _booth_test_done := false
const Looks = preload("res://scripts/looks.gd")
var _prev_b := {}


func server_tick(dt: float) -> void:
	if not _booth_test_done and OS.get_cmdline_user_args().has("--in-booth"):   # screenshots
		var me = game.players_by_peer.get(1)
		if me != null:
			_booth_test_done = true
			respawn(me, WARDROBE + Vector3(0, 1.0, 0.3))
			me.facing = Vector3(0, 0, -1)
	_board_t -= dt
	if _board_t <= 0.0:
		_board_t = 2.0   # resend now and then so late joiners see it
		game.set_board(Net.board_text())
	# Headless test (--lab=vote): the host votes for the last game and expects it to load.
	if Net.lab == "vote" and not votes.has(1) and game.players_by_peer.has(1):
		cast(1, GAMES[GAMES.size() - 1][0])   # (built-in on purpose: always there)
	# --lab=vote_window: a second player never votes; voting still closes after VOTE_WINDOW.
	# --lab=vote_start: nobody votes; the host presses Start now and a random game loads.
	if Net.lab in ["vote_window", "vote_start"] and not game.players_by_peer.has(901) and game.players_by_peer.has(1):
		game.spawn("player", spawn_center + Vector3(2, 0.5, 0), {"peer": 901, "name": "AFK", "color": Color.GRAY})
	if Net.lab == "vote_window" and not votes.has(1) and game.players_by_peer.has(901):
		cast(1, "tug")
	if Net.lab == "vote_start" and game.players_by_peer.has(901) and not _forced:
		start_now_by(1)
	# --lab=vote_hoststart: the host has BRIDGE selected, the AFK guest voted TUG (a tie that used to roll
	# at random), and the host's own vote never arrived: Start must load BRIDGE (vote_<x> prints "picked").
	if Net.lab == "vote_hoststart" and not game.players_by_peer.has(901) and game.players_by_peer.has(1):
		game.spawn("player", spawn_center + Vector3(2, 0.5, 0), {"peer": 901, "name": "AFK", "color": Color.GRAY})
	if Net.lab == "vote_hoststart" and game.players_by_peer.has(901) and not _forced and countdown < 0:
		if not Net.players.has(901):
			var e: Dictionary = Net.players.get(1, {}).duplicate()
			e["name"] = "AFK"
			Net.players[901] = e
		cast(901, "tug")
		start_now_by(1, "bridge")
	# --lab=vote_override (owner 2026-12-04): the host alone votes TUG (1/1 voted: the countdown starts at once),
	# then selects BRIDGE and presses Start now during the countdown: BRIDGE must load, not TUG.
	if Net.lab == "vote_override" and not votes.has(1) and not _forced and game.players_by_peer.has(1):
		cast(1, "tug")
	if Net.lab == "vote_override" and votes.has(1) and not _forced and countdown >= 0.0 and countdown < VOTE_TIME - 0.5:
		start_now_by(1, "bridge")
	# --lab=vote_random: a random Teams vote must load a Teams game other than the last one played.
	if Net.lab == "vote_random" and not votes.has(1) and game.players_by_peer.has(1):
		last_played = "tug"
		cast(1, "random")
		if votes.get(1, "") != "random":
			print("LAB vote_random FAIL: a plain random vote was refused")
		cast(1, "random:Teams")
	_tally(dt)
	for n in [yard_lab, casino_lab, toys, courts, throws, casino_area, "casino", titles, bots_board]:   # (labs first: they set the host's input for this tick)
		var x = casino if n is String else n   # (the casino: only while somebody is down there; CasinoArea builds / frees it first)
		if x != null:
			x.tick(dt)
	if Net.lab == "crown":
		_crown_lab(dt)
	if Net.lab == "team_mix":
		_team_mix_lab()
	if Net.lab == "vote_towers" and game.players_by_peer.has(1) and not _crown_m.has("towers_lab"):
		_vote_towers_lab()
	if Net.lab in ["vote_order", "vote_show"] and game.players_by_peer.has(1) and not _crown_m.has("vote_lab"):
		_vote_order_lab()
	if Net.lab == "crown_show" and not _crown_m.has("shown") and game.players_by_peer.has(1):
		_crown_show()
	if Net.lab == "fitting" and not _fitted:
		_fitting()
	if Net.lab == "shop" and game.players_by_peer.has(1):
		_shop_lab(dt)


## --lab=crown: the champion crown and the dunce cap follow the party ledger.
var _crown_t := 0.0
var _crown_step := 0
var _crown_m := {}
## --lab=team_mix: 8 players, 10 team games in a row (scripts/teams.gd). Back-to-back teams are never
## identical and repeat few teammate pairs (the best a 4 v 4 split can do is 4 of 12); the old
## join-order teams repeated all 12. Also: the spawn order makes "join the smaller team" land on the plan.
func _team_mix_lab() -> void:
	Teams.history.clear()
	var names := ["Ann", "Bob", "Cat", "Dan", "Eve", "Fay", "Gus", "Hal"]
	var games: Array = []
	for g in 10:
		var groups: Array = Teams.plan(names)
		Teams.remember(groups)
		games.append(groups)
	var pairs := func(groups: Array) -> Dictionary:
		var d := {}
		for gr in groups:
			for i in gr.size():
				for j in range(i + 1, gr.size()):
					d[Teams.pair_key(gr[i], gr[j])] = true
		return d
	var same := 0
	var repeats: Array = []
	var sizes_ok := true
	for g in games.size():
		sizes_ok = sizes_ok and games[g][0].size() == 4 and games[g][1].size() == 4
		if g == 0:
			continue
		var a: Dictionary = pairs.call(games[g - 1])
		var b: Dictionary = pairs.call(games[g])
		var r := 0
		for k in b:
			if a.has(k):
				r += 1
		repeats.append(r)
		if r == 12:
			same += 1
	var total := 0
	for r in repeats:
		total += r
	var avg := float(total) / repeats.size()
	# How often each pair played together over the 10 games (fair mixing: nobody stuck together).
	var together := {}
	for gm in games:
		for k in pairs.call(gm):
			together[k] = int(together.get(k, 0)) + 1
	var most := 0
	for k in together:
		most = maxi(most, together[k])
	# Spawn order: the greedy "smaller team, ties RED" rule every mode uses reproduces the plan.
	var roster := {}
	for i in 7:
		roster[10 + i] = {"name": names[i]}
	var plan: Dictionary = Teams.plan_peers(roster)
	var greedy := {}
	for pid in Teams.spawn_order(plan):
		var n := [0, 0]
		for k in greedy:
			n[greedy[k]] += 1
		greedy[pid] = 0 if n[0] <= n[1] else 1
	var m := {"repeats": repeats, "avg_repeat": snappedf(avg, 0.01), "identical_back_to_back": same, "most_together_of_10": most,
		"sizes_ok": sizes_ok, "greedy_matches_plan": greedy == plan,
		"first": games[0], "second": games[1]}
	m["ok"] = same == 0 and avg <= 5.0 and repeats.max() <= 6 and most <= 6 and sizes_ok and greedy == plan
	print("LAB team_mix %s" % JSON.stringify(m))
	game.get_tree().quit()
	Net.lab = ""


## --lab=vote_order: the vote menu's VOTED row (scripts/ui/vote_menu.gd) with made-up votes: games with
## votes move up there, most votes first, your own vote is marked, voters' names show on the card, and
## --lab=vote_towers (2026-11-29 games review, vote menu): one TOWER WARS entry whose voters pick the type;
## player ranges (a non-host can't pick a game out of range, the host can); plain Random never lands on a
## LONG game; Poker / Blackjack are out of the list; the length and range tags.
func _vote_towers_lab() -> void:
	_crown_m["towers_lab"] = true
	var m := {}
	for k in 3:
		Net.players[901 + k] = {"name": "V%d" % k, "color": Net.PALETTE[(k + 1) % Net.PALETTE.size()], "seq": 100 + k}
		game.spawn_player(901 + k)
	var ids: Array = []
	for g in all_games():
		ids.append(str(g[0]))
	m["one_entry"] = ids.has("towers") and not ids.has("ltw") and not ids.has("tltw")
	m["cards_out"] = not ids.has("poker") and not ids.has("blackjack")
	cast(1, "towers:ltw")
	cast(901, "towers:ltw")
	cast(902, "towers:tltw")
	cast(903, "kart")
	m["winner"] = _winner()   # towers 3 votes > kart 1; ltw 2 > tltw 1
	var h := hud()
	m["tally_entry"] = h.votes.has("towers") and not h.votes.has("towers:ltw")
	votes.clear()
	cast(901, "towers:tltw")
	cast(902, "towers:ltw")
	m["tie_4p"] = mode_for("towers")   # a tie with 4 players: teams
	votes.clear()
	# ranges: a 1-vs-All game needing 3 with 2 players
	var r3 := ""
	for g in all_games():
		if int(players_of(str(g[0]))[0]) >= 3:
			r3 = str(g[0])
			break
	m["needs3_game"] = r3
	var was := Bots.setting
	Bots.set_on(false)
	m["range_note_2p"] = range_note(r3, 2) if r3 != "" else ""
	m["solo_fits_tug_off"] = fits("tug", 1)
	Bots.set_on(true)   # BOTS ON: bots fill the minimum, the maximum still counts people
	m["range_note_1p_bots"] = range_note(r3, 1) if r3 != "" else ""
	m["solo_fits_tug_on"] = fits("tug", 1)
	m["range_note_17_bots"] = range_note("kart", 17)
	Bots.setting = was
	m["range_note_17"] = range_note("kart", 17)
	m["paintball_16"] = fits("paintball", 16)
	var hat := pool("all", 4, true)
	m["random_no_long"] = not hat.has("lunch") and not hat.has("towers") and hat.has("kart")
	m["list_has_long"] = pool("all").has("lunch") and pool("all").has("towers")
	m["len_tags"] = [length_of("lunch"), length_of("towers:ltw"), length_of("kart")]
	var ok: bool = m.one_entry and m.cards_out and m.winner == "ltw" and m.tally_entry and m.tie_4p == "tltw" \
		and m.range_note_17 == "MAX 16" and m.paintball_16 and m.random_no_long and m.list_has_long \
		and m.len_tags == ["LONG", "LONG", "MEDIUM"] and (r3 == "" or m.range_note_2p == "NEEDS 3+") \
		and not m.solo_fits_tug_off and m.solo_fits_tug_on and m.range_note_1p_bots == "" and m.range_note_17_bots == "MAX 16"
	m["ok"] = ok
	print("LAB vote_towers %s" % JSON.stringify(m))
	get_tree().quit()


## a game whose votes go away goes back to its place in the grid. --lab=vote_show: the same votes, left
## open for a screenshot.
func _vote_order_lab() -> void:
	_crown_m["vote_lab"] = true
	var vm = game.hud._vote
	var m := {}
	var names := ["Ann", "Bob", "Cat", "Dan", "Eve"]
	for k in names.size():
		Net.players[901 + k] = {"name": names[k], "color": Net.PALETTE[(k + 1) % Net.PALETTE.size()], "seq": 100 + k}
	var me := str(Net.players[1].name)
	if Net.lab == "vote_show":   # real votes from real (dummy) players; the menu stays open
		Net.players[906] = {"name": "Fay", "color": Net.PALETTE[7], "seq": 106}   # hasn't voted: no countdown yet
		game.spawn_player(906)
		for k in names.size():
			game.spawn_player(901 + k)
		for v in [[1, "kart"], [901, "kart"], [902, "elevator"], [903, "elevator"], [904, "elevator"], [905, "random:Teams"]]:
			cast(v[0], v[1])
		vm.my_vote = "kart"
		if not OS.get_cmdline_user_args().has("--closed"):   # --closed: the HUD tally instead
			vm.open()
		for a in OS.get_cmdline_user_args():   # --vote-card=<id>: that card in the details panel
			if str(a).begins_with("--vote-card="):
				vm._select.call_deferred(str(a).substr(12))
		return
	var first := {"kart": [me, "Ann"], "elevator": ["Bob", "Cat", "Dan"], "random:Teams": ["Eve"]}
	vm.open()
	vm.show_votes(first, "4 / 6 voted")
	var ids := func(g) -> Array:
		var out: Array = []
		for b in g.get_children():
			for id in vm.cards:
				if vm.cards[id].button == b:
					out.append(id)
		return out
	m["voted_row"] = ids.call(vm._voted_grid)
	m["kart_in_grid"] = ids.call(vm._grid).has("kart")
	m["mine"] = vm.my_vote
	m["mine_tag"] = vm.cards["kart"].mine.visible and not vm.cards["elevator"].mine.visible
	m["elevator_count"] = vm.cards["elevator"].count.text
	var chips: Array = []
	for c in vm.cards["elevator"].voters.get_children():
		if not c.is_queued_for_deletion():
			chips.append(c.text)
	m["elevator_voters"] = chips
	m["tally"] = VoteMenu.tally_text(first)
	var ok: bool = m.voted_row == ["elevator", "kart", "random:Teams"] and not m.kart_in_grid and m.mine == "kart" \
		and m.mine_tag and m.elevator_count == "3" and chips == ["Bob", "Cat", "Dan"] and m.tally.begins_with("Elevator of Doom 3 · ")
	# Kart overtakes, the elevator voters leave: kart first, the elevator goes home in the grid.
	vm.show_votes({"kart": [me, "Ann", "Bob", "Cat"], "random:Teams": ["Eve"]}, "")
	m["voted_row_2"] = ids.call(vm._voted_grid)
	var grid: Array = ids.call(vm._grid)
	var home := -1
	var all := all_games()
	for i in all.size():
		if all[i][0] == "elevator":
			home = i
	m["elevator_home"] = [grid.find("elevator"), home]
	ok = ok and m.voted_row_2 == ["kart", "random:Teams"] and grid.find("elevator") == home and vm.cards["elevator"].button.visible
	# Nobody votes: the VOTED row hides, every game is back in order.
	vm.show_votes({}, "")
	grid = ids.call(vm._grid)
	var order_ok := true
	for i in all.size():
		order_ok = order_ok and grid[i] == all[i][0]
	m["back_in_order"] = order_ok
	m["voted_hidden"] = not vm._voted_box.visible
	ok = ok and order_ok and m.voted_hidden
	# Search + filter
	vm._set_filter("Teams")
	vm._search.text = "tug"
	vm._search.text_changed.emit("tug")
	var vis: Array = []
	for b in vm._grid.get_children():
		if b.visible:
			for id in vm.cards:
				if vm.cards[id].button == b:
					vis.append(id)
	m["search_tug"] = vis
	ok = ok and vis == ["tug"]
	m["ok"] = ok
	print("LAB vote_order %s" % JSON.stringify(m))
	game.get_tree().quit()


## Labs: a finished round for the party ledger only (nobody's real Smuckbucks get paid).
static func _ledger_only(awarded: Array) -> void:
	var w: Dictionary = Net._wallets
	Net._wallets = {}
	Net.record_round(awarded)
	Net._wallets = w


## Screenshots (--lab=crown_show): Ann is the champion, Bob is last, the host is in between.
func _crown_show() -> void:
	_crown_m["shown"] = true
	for k in 2:
		var pid := 901 + k
		Net.players[pid] = {"name": ["Ann", "Bob"][k], "color": [Color(1, 0.8, 0.3), Color(0.5, 0.7, 1)][k], "seq": 100 + k,
			"look": ["character-female-b", "character-male-e"][k], "outfit": {}}
		game.spawn_player(pid)
		var p = game.players_by_peer[pid]
		p.global_position = Vector3(-0.9 + k * 1.8, 1.0, 5.0)
		p.facing = Vector3(0, 0, 1)
	_ledger_only([[901, "Winner", "win"], [901, "MVP", "win"], [1, "Most helpful", "fame"]])


func _crown_lab(dt: float) -> void:
	if not game.players_by_peer.has(1):
		return
	_crown_t += dt
	if _crown_t < 0.8:
		return
	_crown_t = 0.0
	var C = preload("res://scripts/cosmetics.gd")
	var worn := func(pid: int) -> String:
		var p = game.players_by_peer.get(pid)
		return str(p.get_meta("earned", "")) if p != null else "?"
	var title := func(pid: int) -> String:
		var p = game.players_by_peer.get(pid)
		var t = p.get_meta("earned_title") if p != null and p.has_meta("earned_title") else null
		return t.text if t != null and is_instance_valid(t) else ""
	var ok := true
	match _crown_step:
		0:
			for k in 2:
				var pid := 901 + k
				Net.players[pid] = {"name": ["Ann", "Bob"][k], "color": Color.GRAY, "seq": 100 + k, "look": "", "outfit": {}}
				game.spawn_player(pid)
		1:   # nothing played yet: nobody
			_crown_m["start"] = [titles.champ, titles.loser]
			ok = titles.champ == 0 and titles.loser == 0 and worn.call(1) == ""
			_ledger_only([[1, "Winner", "win"], [901, "Most helpful", "fame"]])   # Lab 3, Ann 1, Bob 0
		2:
			_crown_m["round1"] = [titles.champ, titles.loser, worn.call(1), worn.call(902), title.call(1), title.call(902), worn.call(901)]
			ok = titles.champ == 1 and titles.loser == 902 and worn.call(1) == "crown" and worn.call(902) == "dunce" \
				and title.call(1) == "CHAMPION" and title.call(902) == "LOSER" and worn.call(901) == ""
			_ledger_only([[902, "Winner", "win"], [902, "MVP", "win"]])   # Bob 6, Lab 3, Ann 1
		3:
			_crown_m["round2"] = [titles.champ, titles.loser, worn.call(1), worn.call(902), worn.call(901)]
			ok = titles.champ == 902 and titles.loser == 901 and worn.call(902) == "crown" and worn.call(901) == "dunce" and worn.call(1) == ""
			# Bob puts on a hat (his body is rebuilt): the crown comes straight back, his hat hides.
			Net.players[902].outfit = {"head": "ballcap"}
			game._on_look_changed(902)
		4:
			var p = game.players_by_peer.get(902)
			var cap_hidden := true
			if p != null and p.get("_char") != null:
				for n in p._char.find_children("wear_att_head", "BoneAttachment3D", true, false):
					cap_hidden = cap_hidden and not n.visible
			_crown_m["rebuilt"] = [worn.call(902), cap_hidden, p != null and p.get("_char") != null]
			ok = worn.call(902) == "crown" and cap_hidden and not C.valid("crown") and not C.valid("dunce")
			Net.players.erase(902)   # the champion leaves: Lab takes the crown
			game._on_player_left(902)
		5:
			_crown_m["left"] = [titles.champ, titles.loser]
			ok = titles.champ == 1 and titles.loser == 901
	if not ok:
		_crown_m["fail"] = _crown_m.get("fail", []) + [_crown_step]
	if _crown_step == 5:
		_crown_m["ok"] = not _crown_m.has("fail")
		print("LAB crown %s" % JSON.stringify(_crown_m))
		game.get_tree().quit()
	_crown_step += 1


## --lab=shop: the host buys, gets refused, takes off, re-wears, earns, and the wallet survives a reload.
var _shop_t := 0.0
var _shop_step := 0
var _shop_m := {}
func _shop_lab(dt: float) -> void:
	_shop_t += dt
	if _shop_t < 0.5:
		return
	_shop_t = 0.0
	var e: Dictionary = Net._wallets.get(1, {})
	if e.is_empty():
		print("LAB shop FAIL: the host has no wallet")
		game.get_tree().quit()
		return
	var me = game.players_by_peer.get(1)
	match _shop_step:
		0:
			e.w.coins = 150
			e.w.owned = []
			e.w.outfit = {}
			Net.shop_do(1, "buy", "ballcap", "")
		1:
			_shop_m["after_buy"] = int(e.w.coins)
			_shop_m["wearing"] = str(me.outfit.get("head", ""))
			_shop_m["client_coins"] = int(Net.my_wallet.get("coins", -1))
			Net.shop_do(1, "buy", "jetpack", "")
		2:
			_shop_m["after_refused"] = int(e.w.coins)
			Net.shop_do(1, "wear", "", "head")
		3:
			_shop_m["after_takeoff"] = str(me.outfit.get("head", ""))
			Net.shop_do(1, "wear", "tophat", "head")
			Net.shop_do(1, "wear", "ballcap", "head")
		4:
			_shop_m["rewear"] = str(me.outfit.get("head", ""))
			Net.record_round([[1, "Winner", "win"], [1, "Most damage", "shame"]])   # 90 + 40 win + 10 shame = 140
		5:
			_shop_m["after_round"] = int(e.w.coins)
			var back := Net.Wallet.load_wallet(e.key)
			_shop_m["reloaded"] = int(back.coins)
			_shop_m["reloaded_owned"] = ",".join(PackedStringArray(back.owned))
			var ok: bool = _shop_m.after_buy == 90 and _shop_m.wearing == "ballcap" and _shop_m.client_coins == 90 \
				and _shop_m.after_refused == 90 and _shop_m.after_takeoff == "" and _shop_m.rewear == "ballcap" \
				and _shop_m.after_round == 140 and _shop_m.reloaded == 140 and _shop_m.reloaded_owned == "ballcap"
			_shop_m["ok_basic"] = ok
		6:
			# The server loses the wallet: the player's signed copy brings it back.
			var W = Net.Wallet
			DirAccess.remove_absolute(W.dir() + e.key + ".json")
			Net._wallets.erase(1)
			Net._wallet_open(1, W.local_token(), W.my_copies())
			var r: Dictionary = Net._wallets[1].w
			_shop_m["restored_coins"] = int(r.coins)
			_shop_m["restored_owned"] = ",".join(PackedStringArray(r.owned))
			# A copy someone edited (coins bumped) is refused: they get a fresh wallet instead.
			var copies: Dictionary = W.my_copies()
			var c: Dictionary = copies[W.server_id()].duplicate()
			c["data"] = str(c.data).replace('"coins":140', '"coins":9999')
			copies[W.server_id()] = c
			DirAccess.remove_absolute(W.dir() + e.key + ".json")
			Net._wallets.erase(1)
			Net._wallet_open(1, W.local_token(), copies)
			var t: Dictionary = Net._wallets[1].w
			_shop_m["tampered_coins"] = int(t.coins)
			_shop_m["tampered_owned"] = ",".join(PackedStringArray(t.owned))
			_shop_m["ok"] = _shop_m.ok_basic and _shop_m.restored_coins == 140 and _shop_m.restored_owned == "ballcap" \
				and _shop_m.tampered_coins == W.START_COINS and _shop_m.tampered_owned == ""
			print("LAB shop %s" % JSON.stringify(_shop_m))
			game.get_tree().quit()
	_shop_step += 1


## Screenshot test for wearables (--lab=fitting --fit=head|face|back): a row of dummies, one item each.
var _fitted := false
func _fitting() -> void:
	_fitted = true
	const Cosmetics = preload("res://scripts/cosmetics.gd")
	var slot := "head"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--fit="):
			slot = a.get_slice("=", 1)
	var ids: Array = Cosmetics.in_slot(slot)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--fit-ids="):
			ids = Array(a.get_slice("=", 1).split(","))
			slot = Cosmetics.slot_of(ids[0])
	for i in ids.size():
		var pos := Vector3(-6.0 + (i % 6) * 2.2, 1.0, -1.0 - (i / 6) * 3.0)
		var yaw := PI if slot != "back" else -PI * 0.3
		Cosmetics.test_yaw = 0.0
		for arg in OS.get_cmdline_user_args():
			if arg.begins_with("--fit-yaws="):   # one item, several rotations side by side
				var ys: Array = Array(arg.get_slice("=", 1).split(","))
				Cosmetics.test_yaw = float(ys[i % ys.size()])
			if arg == "--fit-back":
				yaw = 0.0   # look at their backs
		var p = game.spawn("player", Transform3D(Basis(Vector3.UP, yaw), pos), {"peer": 950 + i, "name": str(ids[i]), "color": Color.GRAY,
			"look": Looks.LIST[i % Looks.LIST.size()][0], "outfit": {Cosmetics.slot_of(ids[i]): ids[i]}})
		p.facing = -p.global_basis.z
		p.freeze = true
		for arg in OS.get_cmdline_user_args():
			if arg.begins_with("--fit-anim="):
				p.set_meta("anim_override", arg.get_slice("=", 1))


# ------------------------------------------------------------------ voting (menu: scripts/ui/vote_menu.gd)

var votes := {}      # peer -> mode id ("random" = surprise me)


## Client -> server: "I vote for this game". (The host calls cast() directly.)
@rpc("any_peer", "call_remote", "reliable")
func cast_vote(id: String) -> void:
	if multiplayer.is_server():
		cast(multiplayer.get_remote_sender_id(), id)


func cast(pid: int, id: String) -> void:
	if id == "towers":
		id = default_tower_vote()
	var ok := id.begins_with("random") and not pool(filter_of(id)).is_empty()
	for g in all_games():
		if g[0] == id:
			ok = true
	for t in TOWER_TYPES:
		if t[0] == id:
			ok = true
	if ok and not id.begins_with("random") and not fits(entry_of(id), players().size()) and not Net.is_host(pid):
		ok = false   # out of its player range: only the host may pick it (testing)
	if ok and Net.players.has(pid):
		votes[pid] = id
		game.announce("%s votes %s" % [pname_of(pid), _name_of(id)])
	elif Net.players.has(pid):
		Net.log_line("Vote from %s refused: %s" % [pname_of(pid), id])


func _name_of(id: String) -> String:
	for t in TOWER_TYPES:
		if t[0] == id or t[1] == id:
			return "TOWER WARS (%s)" % t[2]
	for g in all_games():
		if g[0] == id:
			return g[1]
	return random_name(id)


## Built-in games (GAMES) and add-on games from games/<id>/ (scripts/registry.gd), as [id, NAME, type].
## Parked games: out of the vote list for now (code, labs and --mode=ID still work). Owner's call 2026-11-28.
## Poker and Blackjack moved to the casino (owner, games review): out of the vote list too.
## Ready or Not out too (owner, 2026-11-29: "we already have a prop hunt game which is better": Just a Lamp).
const PARKED := ["hottub", "hose_down", "poker", "blackjack", "ready_or_not", "duck_duck_goose", "moving"]   # duck_duck_goose: owner 2026-12-03, "made no sense"; parked until a rework; moving: owner 2026-12-05, "just not a good core idea"


static func all_games() -> Array:
	return (GAMES + Registry.game_rows()).filter(func(g): return not PARKED.has(str(g[0])))


## "random" -> "all", "random:Teams" -> "Teams".
static func filter_of(random_id: String) -> String:
	return random_id.get_slice(":", 1) if random_id.contains(":") else "all"


## "RANDOM", "RANDOM TEAMS GAME", "RANDOM QUICK GAME"...
static func random_name(id: String) -> String:
	var f := filter_of(id)
	if f == "" or f == "all":
		return "RANDOM GAME"
	return "RANDOM %s GAME" % f.to_upper()


static func is_quick(id: String) -> bool:
	return QUICK.has(id) or Registry.is_quick(id)


## "QUICK", "MEDIUM" or "LONG".
static func length_of(id: String) -> String:
	id = entry_of(id)
	if LENGTH.has(id):
		return LENGTH[id]
	var m := Registry.meta(id)
	if m.has("length"):
		return str(m.length).to_upper()
	return "QUICK" if is_quick(id) else "MEDIUM"


## [min, max] players for a game (vote entry id).
static func players_of(id: String) -> Array:
	id = entry_of(id)
	if PLAYERS.has(id):
		return PLAYERS[id]
	var m := Registry.meta(id)
	var r = m.get("players", DEFAULT_PLAYERS)
	return r if r is Array and r.size() == 2 else DEFAULT_PLAYERS


## n people. BOTS ON (the yard's BOTS box, scripts/bots.gd): bots fill a game's minimum, so only the
## maximum counts (a solo player can vote for 2+ / 3+ games).
static func fits(id: String, n: int) -> bool:
	var r := players_of(id)
	return Bots.vote_ok(n, int(r[0]), int(r[1]), Bots.on())


## Why a game can't be picked with n players ("" = it can): "NEEDS 3+" / "MAX 12".
static func range_note(id: String, n: int) -> String:
	var r := players_of(id)
	if n < int(r[0]) and not Bots.on():
		return "NEEDS %d+" % int(r[0])
	if n > int(r[1]):
		return "MAX %d" % int(r[1])
	return ""


## A vote id's vote-list entry ("towers:ltw" -> "towers").
static func entry_of(id: String) -> String:
	return "towers" if id.begins_with("towers:") else id


## TOWER WARS without a type picked: teams from 4 players, else free-for-all.
func default_tower_vote() -> String:
	return "towers:tltw" if players().size() >= 4 else "towers:ltw"


## The mode a winning vote entry plays: TOWER WARS -> the type most of its voters picked (a tie: teams
## from 4 players, else free-for-all).
func mode_for(entry: String) -> String:
	if entry != "towers":
		return entry
	var n := {"ltw": 0, "tltw": 0}
	for pid in votes:
		for t in TOWER_TYPES:
			if votes[pid] == t[0]:
				n[t[1]] += 1
	if n.ltw == n.tltw:
		return default_tower_vote().get_slice(":", 1)
	return "ltw" if n.ltw > n.tltw else "tltw"


## Mode ids that match a filter ("all"/"" = everything, "quick", or a type).
## for_random: what a Random vote can land on: plain Random ("all") skips LONG games, and any Random skips
## games outside their player range (n >= 0). Without it: the vote menu's list for a filter chip.
static func pool(filter: String, n := -1, for_random := false) -> Array:
	var out: Array = []
	for g in all_games():
		if n >= 0 and not fits(str(g[0]), n):
			continue
		if filter == "" or filter == "all":
			if not for_random or length_of(g[0]) != "LONG":
				out.append(g[0])
		elif (filter == "quick" and is_quick(g[0])) or g[2] == filter or (g[0] == "towers" and filter in ["Teams", "Free-for-all"]):
			out.append(g[0])
	return out


## A random game from a filter, never the one you just played (unless it's the only one).
static func random_pick(filter: String, n := -1) -> String:
	var ids := pool(filter, n, true)
	if ids.is_empty():
		ids = pool(filter, -1, true)
	if ids.is_empty():
		ids = pool(filter)
	if ids.size() > 1:
		ids.erase(last_played)
	return ids[randi() % ids.size()] if not ids.is_empty() else str(GAMES[0][0])


## Client -> server: the host's "Start now" (votes so far decide; no votes = a random game).
@rpc("any_peer", "call_remote", "reliable")
func start_now(pick := "") -> void:
	if multiplayer.is_server():
		start_now_by(multiplayer.get_remote_sender_id(), pick)


func start_now_by(pid: int, pick := "") -> void:
	if pid == 0:
		pid = 1
	if not Net.is_host(pid):
		return
	if _forced and (pick == "" or (votes.has(pid) and entry_of(votes[pid]) == pick)):
		return
	if pick != "":
		cast(pid, pick)   # the tile the host has selected (their vote may not have reached us, or was refused)
	_forced = true
	_forced_by = pid
	if countdown >= 0.0 and votes.has(pid):
		# the countdown was already running (everyone had voted): the host's pick replaces the locked-in winner
		_leader_id = _host_pick()
		countdown = minf(countdown, VOTE_TIME)
	game.announce("%s is starting the next game" % pname_of(pid))


var window := -1.0     # seconds until voting closes (-1 = nobody has voted yet)
var _forced := false   # the host pressed Start now
var _forced_by := 0    # ...this host: their own pick starts (2026-12-03: a tie with another vote, or a lost vote,
                       # used to start a random game: Lawn Chairs / Moving Day instead of the one selected)


func _tally(dt: float) -> void:
	for pid in votes.keys():
		if not game.players_by_peer.has(pid):
			votes.erase(pid)
	total = players().size()
	voted = votes.size()
	if votes.is_empty():
		window = -1.0
	elif window < 0.0:
		window = VOTE_WINDOW
		if voted < total:
			game.announce("Voting closes in %d s" % int(VOTE_WINDOW))
	else:
		window = maxf(window - dt, 0.0)
	var closing := total > 0 and (voted >= total or window == 0.0 or _forced)
	if closing:
		if countdown < 0:
			countdown = VOTE_TIME
			_leader_id = _host_pick() if _forced and votes.has(_forced_by) else _winner()
		countdown -= dt
		if countdown <= 0:
			countdown = -1.0
			var pick := _leader_id
			var how := {"voted": voted, "total": total, "forced": _forced, "window_left": snappedf(window, 0.1)}
			votes.clear()
			_forced = false
			_forced_by = 0
			window = -1.0
			last_played = "towers" if pick in ["ltw", "tltw"] else pick
			if Net.lab.begins_with("vote"):
				var res := {"picked": pick, "random": _leader_random, "type": type_of(pick)}.merged(how)
				if Net.lab in ["vote_override", "vote_hoststart"] and pick != "bridge":
					res["FAIL"] = "Start now loaded %s, not the host's selected BRIDGE" % pick
				print("LAB %s %s" % [Net.lab, JSON.stringify(res)])
				var tree := get_tree()
				tree.create_timer(4.0).timeout.connect(tree.quit)   # give the picked mode time to load
			game.request_mode(pick)
	else:
		countdown = -1.0
		_leader_id = ""
		_leader_random = false


static func type_of(id: String) -> String:
	if id == "ltw":
		return "Free-for-all"
	if id == "tltw":
		return "Teams"
	for g in all_games():
		if g[0] == id:
			return g[2]
	return ""


## Most votes wins; ties are settled at random. "Random" is an option like any other: if it wins,
## a random game from its filter is picked (and the countdown says so).
func _winner() -> String:
	var counts := {}
	for pid in votes:
		var id: String = entry_of(votes[pid])
		counts[id] = counts.get(id, 0) + 1
	if counts.is_empty():
		counts["random"] = 1   # the host started it before anyone voted
	var best := 0
	var tied: Array = []
	for id in counts:
		if counts[id] > best:
			best = counts[id]
			tied = [id]
		elif counts[id] == best:
			tied.append(id)
	var win: String = tied[randi() % tied.size()] if not tied.is_empty() else str(GAMES[0][0])
	_leader_random = win.begins_with("random")
	if _leader_random:
		win = random_pick(filter_of(win), players().size())
	return mode_for(win)


var _leader_id := ""
var _leader_random := false


## The host pressed Start: their own vote is the game (random picks still roll).
func _host_pick() -> String:
	var win: String = entry_of(votes[_forced_by])
	_leader_random = win.begins_with("random")
	if _leader_random:
		win = random_pick(filter_of(win), players().size())
	return mode_for(win)


## The prompt your own client shows while standing in the mirror booth.
func in_wardrobe(p) -> bool:
	var d: Vector3 = p.global_position - WARDROBE
	return absf(d.x) < 2.6 and absf(d.z) < 1.6 and d.y < 2.5


## Client: the prompt line for your own player. A toy part can start with "=" (it replaces the default
## carry prompt, e.g. a held paint marker can't be thrown).
func prompt_for(p) -> String:
	var out: Array = []
	var eq := false
	if in_wardrobe(p):
		out.append("{use} change look")
	for n in [toys, courts, throws, casino]:
		if n == null:
			continue
		var s: String = n.prompt(p)
		if s.begins_with("="):
			eq = true
			s = s.substr(1)
		if s != "":
			out.append(s)
	var txt := "    ".join(PackedStringArray(out))
	return "=" + txt if eq else txt


# ------------------------------------------------------------------ toy hooks (see scripts/lobby/)

func on_tool(p, t, dt: float) -> void:
	toys.on_tool(p, t, dt)


func on_slap(a, b) -> void:
	toys.on_slap(a, b)
	if casino != null:
		casino.on_slap(a, b)


## Drunk voices from the casino bar (tipsy / drunk / wasted), else the default.
func voice_fx(pid: int) -> String:
	var f: String = casino.voice_fx(pid) if casino != null else ""
	return f if f != "" else super(pid)


func on_splat(prop, body) -> void:
	toys.on_splat(prop, body)



func is_over() -> bool:
	return false


func hud() -> Dictionary:
	var center := ""
	if countdown >= 0 and _leader_id != "":
		center = ("Random pick: %s in %d" if _leader_random else "%s in %d") % [_name_of(_leader_id), ceili(countdown)]
	var by_game := {}
	for pid in votes:
		var id: String = entry_of(votes[pid])   # (TOWER WARS' two types share its card)
		if not by_game.has(id):
			by_game[id] = []
		by_game[id].append(pname_of(pid))
	return {
		"title": "THE YARD",
		"timer": -1.0,
		# (2026-11-29: one chip row in the corner instead of three lines of text; the HUD adds a HOST tag
		# for the host, who can press Start in the vote menu)
		"chips": "{vote} vote   %d/%d voted%s" % [voted, total, ("   closes in %d s" % ceili(window)) if window > 0.0 and countdown < 0 else ""],
		"host_tag": Net.host_name() != "" and total > 1,
		"lines": [VoteMenu.tally_text(by_game)],   # "Elevator of Doom 3 · Cul-de-Sac Cup 2"
		"voted": "%d / %d voted%s" % [voted, total, ("   ·   closes in %d s" % ceili(window)) if window > 0.0 and countdown < 0 else ""],
		"center": center,
		"votes": by_game,
	}


## Client: the how-to-play card (hud.gd _show_mode_card): in SMUCKO'S, the casino's (and the table you're at);
## {} = the lobby's own card.
func tab_card() -> Dictionary:
	return casino.tab_card() if casino != null and is_instance_valid(casino) else {}


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
const CasinoL = preload("res://scripts/lobby/casino/layout.gd")


## The casino's area for snapshots (game.gd): "casino" / "yard" for a body, by CasinoArea's zones.
func net_zone(n) -> String:
	return casino_area.zone_of_entity(n) if casino_area != null else ""


## A peer's area ("" = a spectator: everything).
func peer_zone(pid: int) -> String:
	return casino_area.zone_of_peer(pid) if casino_area != null else ""


## Inside SMUCKO'S: back to the foot of the cellar stairs (no free exit for the 86'd). In the yard: the
## nearest yard spot that has floor and room.
func unstuck_point(p) -> Vector3:
	if CasinoL.inside(p.global_position):
		return safe_spot(p, [CasinoL.at(CasinoL.ARRIVE), CasinoL.at(CasinoL.ARRIVE + Vector3(1.5, 0, 0)), CasinoL.at(CasinoL.ARRIVE + Vector3(-1.5, 0, 0))])
	var cands: Array = []
	for i in 8:
		cands.append(spawn_point(p.peer_id, i))
	cands += [CasinoL.OUTSIDE, Vector3(20, 1.0, 3), Vector3(-8, 1.0, 12), Vector3(0, 1.0, 16)]
	var here: Vector3 = p.global_position
	cands.sort_custom(func(a, b): return a.distance_to(here) < b.distance_to(here))
	return safe_spot(p, cands)


## A casino seat pins your body every tick: stand up first.
func unstuck(p, at: Vector3) -> void:
	if casino != null and casino.seats.has(p.peer_id):
		casino.stand(p, true)
	respawn(p, at)
	if casino != null:
		casino.let_go(p.peer_id)   # (the machine you were at lets go of your camera: the stairs are next to roulette)


func debug_summary(p) -> String:
	if casino == null:
		return "casino closed votes=%d countdown=%.1f" % [votes.size(), countdown]
	return "casino in=%s seat=%s votes=%d countdown=%.1f" % [str(casino.is_inside(p)), str(casino.seat_of(p)), votes.size(), countdown]
