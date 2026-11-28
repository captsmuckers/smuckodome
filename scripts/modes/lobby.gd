extends "res://scripts/modes/mode.gd"
## Backyard hangout: run around, mess around, and vote for the next game in the vote menu (V / Y).

## Games you can vote for: [mode id, name, type]. Descriptions come from scripts/intros.gd,
## pictures from res://ui/levels/<id>.png.
const GAMES := [
	["moving", "MOVING DAY", "Teams"], ["elevator", "ELEVATOR OF DOOM", "Co-op"],
	["fire", "FIRE WARS", "Teams"], ["bridge", "DUCT TAPE BRIDGE", "Teams"], ["hottub", "HOT TUB RALLY", "Teams"],
	["tug", "TUG OF WAR", "Teams"], ["siege", "NEIGHBOR SIEGE", "Teams"],
	["kart", "CUL-DE-SAC CUP", "Free-for-all"], ["paintball", "BACKYARD PAINTBALL", "Teams"],
	["lunch", "LUNCH WARS", "Teams"],
	["ltw", "LINE TOWER WARS", "Free-for-all"],
	["tltw", "TEAM LINE TOWER WARS", "Teams"],
]
## Short best-of-3 games (see FUTURE_GAMES.md) get a QUICK tag and their own filter in the vote menu.
const QUICK := []
## Vote menu filters: "all", "quick", or a game type. A random vote can be limited to one: "random:Teams".
const FILTERS := [["all", "All"], ["quick", "Quick"], ["Teams", "Teams"], ["Free-for-all", "Free-for-all"],
	["Co-op", "Co-op"], ["Crews", "Crews"], ["1 vs All", "1 vs All"]]
const VOTE_TIME := 5.0
## Voting closes this long after the first vote, even if not everyone has voted.
const VOTE_WINDOW := 30.0
const Registry = preload("res://scripts/registry.gd")
## The game that was just played: a random pick skips it (survives the lobby being rebuilt).
static var last_played := ""
const COMING_SOON := "HOUSE RULES\n\nV (pad: Y)  vote for a game\nE (X)  hop in / mirror\nLeft click (RT)  grab\nRight click (RB)  slap, throw\nSpace (A)  jump\nTab (Back)  how to play\n\nWork together.\nBlame each other."

var countdown := -1.0
var voted := 0
var total := 0
var _leader := -1


func _init() -> void:
	cam_dist = 8.0
	cam_pitch = -20.0
	title = "LOBBY"
	spawn_center = Vector3(0, 1.3, 4)
	cam_offset = Vector3(0, 11, 11)


func build_static() -> void:
	Build.box(self, Vector3(40, 1, 40), Vector3(0, -0.5, 0), GRASS)
	# Street-level ground beyond the fence, so the neighbors' houses stand on something
	Build.box(self, Vector3(120, 0.2, 120), Vector3(0, -0.12, 0), GRASS.darkened(0.12), Vector3.ZERO, false)
	# Picket fence (models) with invisible walls
	for s in [-1, 1]:
		Build.collider(self, Vector3(40, 1.2, 0.3), Vector3(0, 0.6, 20 * s))
		Build.collider(self, Vector3(0.3, 1.2, 40), Vector3(20 * s, 0.6, 0))
	var c := [Vector3(-20, 0, -20), Vector3(20, 0, -20), Vector3(20, 0, 20), Vector3(-20, 0, 20)]
	for k in 4:
		Build.fence_line(self, c[k], c[(k + 1) % 4])
	if Net.dedicated or not Build.Models.exists("suburban/fence"):
		for s in [-1, 1]:   # no models: the old white walls
			Build.box(self, Vector3(40, 1.0, 0.2), Vector3(0, 0.5, 20 * s), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
			Build.box(self, Vector3(0.2, 1.0, 40), Vector3(20 * s, 0.5, 0), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
	Build.label(self, "SMUCKODOME", Vector3(0, 10.5, -17), 160, Color(1, 0.95, 0.6))
	Build.label(self, "Smuck Happens.", Vector3(0, 9.3, -17), 64, Color(1, 0.75, 0.45))
	# (the vote hint lives on the HUD; no floating sign for it)
	# The house behind the yard (model) or the old facade
	if Build.model(self, "suburban/building-type-b", Vector3(0, 0, -27), Vector3(20, 0, 0), 0.0) == null:
		Build.box(self, Vector3(16, 6, 1), Vector3(0, 3, -18.5), WALL)
		Build.box(self, Vector3(17, 0.6, 3), Vector3(0, 6.3, -18), Color(0.55, 0.2, 0.2))
		Build.box(self, Vector3(1.6, 2.6, 0.2), Vector3(0, 1.3, -17.9), DARK_WOOD)
	# Neighbors
	var nb := [["suburban/building-type-e", Vector3(-30, 0, -8), 90.0], ["suburban/building-type-k", Vector3(-30, 0, 10), 90.0],
		["suburban/building-type-n", Vector3(30, 0, -8), -90.0], ["suburban/building-type-s", Vector3(30, 0, 10), -90.0],
		["suburban/building-type-g", Vector3(-24, 0, -30), 0.0], ["suburban/building-type-t", Vector3(24, 0, -30), 0.0]]
	for h in nb:
		Build.model(self, h[0], h[1], Vector3(14, 0, 0), h[2])
	# Trees with solid trunks, planters, a stepping-stone path to the pads
	for t in [Vector3(-17, 0, -17), Vector3(17, 0, -17), Vector3(17.5, 0, 16), Vector3(-17.5, 0, 4), Vector3(16, 0, 3)]:
		if Build.model(self, "suburban/tree-large", t, Vector3(0, 7.5, 0), randf() * 360.0) != null:
			Build.collider(self, Vector3(0.7, 3, 0.7), t + Vector3(0, 1.5, 0))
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
	# Coming-soon board
	Build.box(self, Vector3(0.3, 5.5, 4.5), Vector3(14, 2.75, 2), DARK_WOOD)
	var l := Build.label(self, COMING_SOON, Vector3(13.8, 2.9, 2), 34, Color(1, 1, 0.85), false)
	l.rotation_degrees.y = -90
	# Hall of Fame board (text comes from the server's party ledger)
	Build.box(self, Vector3(6.5, 6.0, 0.3), Vector3(-13.5, 3.0, -15.0), DARK_WOOD)
	var board := Build.label(self, "HALL OF FAME", Vector3(-13.5, 3.2, -14.8), 30, Color(1, 0.95, 0.75), false)
	board.name = "Board"
	# Grill and a sad kiddie pool for vibes
	Build.cyl(self, 0.5, 0.9, Vector3(-12, 0.45, 6), BLACK)
	Build.cyl(self, 1.8, 0.35, Vector3(-11, 0.17, -1), Color(0.3, 0.7, 1.0))


func server_start() -> void:
	# Joyride corner: try out the vehicles while waiting.
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-14, 0.7, 12)), {"kind": "cart"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-12, 0.7, 12)), {"kind": "chair"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-9.5, 0.7, 12)), {"kind": "mower"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-6.5, 0.8, 13)), {"kind": "tub"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-2.5, 0.9, 13.5)), {"kind": "hottub"})
	for i in 5:
		furniture("Trash Can", {"shape": "cyl", "radius": 0.35, "height": 0.9, "color": Color(0.4, 0.45, 0.4), "mass": 6.0, "fragility": 0.0, "model": "furniture/trashcan"}, Vector3(-6 + i * 0.9, 0.5, 10))
	game.spawn("prop", Vector3(3, 1, 2), {"shape": "sphere", "radius": 0.45, "color": Color(1, 0.3, 0.3), "mass": 1.0, "bounce": 0.8, "fragility": 0.0})
	game.spawn("prop", Vector3(-3, 1, 2), {"shape": "sphere", "radius": 0.45, "color": Color(0.3, 0.5, 1), "mass": 1.0, "bounce": 0.8, "fragility": 0.0})
	for i in 6:
		game.spawn("prop", Vector3(8 + (i % 3) * 0.6, 0.3 + (i / 3) * 0.55, -2), {"size": Vector3(0.5, 0.5, 0.5), "color": Color(0.7, 0.55, 0.35), "mass": 5.0, "fragility": 0.0, "model": "furniture/cardboardBoxClosed"})
	for i in 3:
		game.spawn("prop", Vector3(-8 + i * 1.5, 0.4, 12), {"parts": [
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
	# --lab=vote_random: a random Teams vote must load a Teams game other than the last one played.
	if Net.lab == "vote_random" and not votes.has(1) and game.players_by_peer.has(1):
		last_played = "tug"
		cast(1, "random")
		if votes.get(1, "") != "random":
			print("LAB vote_random FAIL: a plain random vote was refused")
		cast(1, "random:Teams")
	_tally(dt)
	if Net.lab == "fitting" and not _fitted:
		_fitting()
	if Net.lab == "shop" and game.players_by_peer.has(1):
		_shop_lab(dt)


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
			Net.record_round([[1, "Winner", "win"], [1, "Most damage", "shame"]])
		5:
			_shop_m["after_round"] = int(e.w.coins)
			var back := Net.Wallet.load_wallet(e.key)
			_shop_m["reloaded"] = int(back.coins)
			_shop_m["reloaded_owned"] = ",".join(PackedStringArray(back.owned))
			var ok: bool = _shop_m.after_buy == 90 and _shop_m.wearing == "ballcap" and _shop_m.client_coins == 90 \
				and _shop_m.after_refused == 90 and _shop_m.after_takeoff == "" and _shop_m.rewear == "ballcap" \
				and _shop_m.after_round == 150 and _shop_m.reloaded == 150 and _shop_m.reloaded_owned == "ballcap"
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
			c["data"] = str(c.data).replace('"coins":150', '"coins":9999')
			copies[W.server_id()] = c
			DirAccess.remove_absolute(W.dir() + e.key + ".json")
			Net._wallets.erase(1)
			Net._wallet_open(1, W.local_token(), copies)
			var t: Dictionary = Net._wallets[1].w
			_shop_m["tampered_coins"] = int(t.coins)
			_shop_m["tampered_owned"] = ",".join(PackedStringArray(t.owned))
			_shop_m["ok"] = _shop_m.ok_basic and _shop_m.restored_coins == 150 and _shop_m.restored_owned == "ballcap" \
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
	var ok := id.begins_with("random") and not pool(filter_of(id)).is_empty()
	for g in all_games():
		if g[0] == id:
			ok = true
	if ok and Net.players.has(pid):
		votes[pid] = id
		game.announce("%s votes %s" % [pname_of(pid), _name_of(id)])


func _name_of(id: String) -> String:
	for g in all_games():
		if g[0] == id:
			return g[1]
	return random_name(id)


## Built-in games (GAMES) and add-on games from games/<id>/ (scripts/registry.gd), as [id, NAME, type].
static func all_games() -> Array:
	return GAMES + Registry.game_rows()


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


## Mode ids that match a filter ("all"/"" = everything, "quick", or a type).
static func pool(filter: String) -> Array:
	var out: Array = []
	for g in all_games():
		if filter == "" or filter == "all" or (filter == "quick" and is_quick(g[0])) or g[2] == filter:
			out.append(g[0])
	return out


## A random game from a filter, never the one you just played (unless it's the only one).
static func random_pick(filter: String) -> String:
	var ids := pool(filter)
	if ids.size() > 1:
		ids.erase(last_played)
	return ids[randi() % ids.size()] if not ids.is_empty() else str(GAMES[0][0])


## Client -> server: the host's "Start now" (votes so far decide; no votes = a random game).
@rpc("any_peer", "call_remote", "reliable")
func start_now() -> void:
	if multiplayer.is_server():
		start_now_by(multiplayer.get_remote_sender_id())


func start_now_by(pid: int) -> void:
	if pid == 0:
		pid = 1
	if not Net.is_host(pid) or _forced:
		return
	_forced = true
	game.announce("%s is starting the next game" % pname_of(pid))


var window := -1.0     # seconds until voting closes (-1 = nobody has voted yet)
var _forced := false   # the host pressed Start now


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
			_leader_id = _winner()
		countdown -= dt
		if countdown <= 0:
			countdown = -1.0
			var pick := _leader_id
			var how := {"voted": voted, "total": total, "forced": _forced, "window_left": snappedf(window, 0.1)}
			votes.clear()
			_forced = false
			window = -1.0
			last_played = pick
			if Net.lab.begins_with("vote"):
				print("LAB %s %s" % [Net.lab, JSON.stringify({"picked": pick, "random": _leader_random, "type": type_of(pick)}.merged(how))])
				var tree := get_tree()
				tree.create_timer(4.0).timeout.connect(tree.quit)   # give the picked mode time to load
			game.request_mode(pick)
	else:
		countdown = -1.0
		_leader_id = ""
		_leader_random = false


static func type_of(id: String) -> String:
	for g in all_games():
		if g[0] == id:
			return g[2]
	return ""


## Most votes wins; ties are settled at random. "Random" is an option like any other: if it wins,
## a random game from its filter is picked (and the countdown says so).
func _winner() -> String:
	var counts := {}
	for pid in votes:
		var id: String = votes[pid]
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
		win = random_pick(filter_of(win))
	return win


var _leader_id := ""
var _leader_random := false


## The prompt your own client shows while standing in the mirror booth.
func in_wardrobe(p) -> bool:
	var d: Vector3 = p.global_position - WARDROBE
	return absf(d.x) < 2.6 and absf(d.z) < 1.6 and d.y < 2.5


func prompt_for(p) -> String:
	return "{use} Change your look" if in_wardrobe(p) else ""


func is_over() -> bool:
	return false


func hud() -> Dictionary:
	var center := ""
	if countdown >= 0 and _leader_id != "":
		center = ("Random pick: %s in %d" if _leader_random else "%s in %d") % [_name_of(_leader_id), ceili(countdown)]
	var by_game := {}
	for pid in votes:
		var id: String = votes[pid]
		if not by_game.has(id):
			by_game[id] = []
		by_game[id].append(pname_of(pid))
	return {
		"title": "LOBBY",
		"timer": -1.0,
		"lines": ["Press V (controller: Y) to vote for the next game",
			"%d / %d voted%s" % [voted, total, ("   ·   closes in %d s" % ceili(window)) if window > 0.0 and countdown < 0 else ""],
			("Host: %s (can press Start now in the vote menu)" % Net.host_name()) if Net.host_name() != "" and total > 1 else ""],
		"center": center,
		"votes": by_game,
	}
