extends "res://scripts/modes/mode.gd"
## BACKYARD BLACKJACK: real blackjack against Grandma, with play chips, and physical comedy on top.
## Made with the mini-game kit (docs/MINIGAMES.md).
##
## Not best of 3: this extends mode.gd directly. One match = HANDS hands (or TIME_LIMIT seconds,
## then the current hand finishes). Everyone starts with START_CHIPS; the biggest stack (minus
## any loans from Grandma) wins. Chips are play money only and never carry over.
##
## How it runs (server): bet -> deal -> (insurance) -> play -> dealer -> pay, all hands at the table
## play AT THE SAME TIME (your result only depends on your cards and the dealer's, so nobody waits
## for anyone). The card rules live in rules.gd (pure functions, unit-tested by --lab=bj_rules).
##
## Seats are office chairs (vehicles) the mode holds in place (vehicle_step). While seated, the
## usual buttons are the card buttons: {grab} hit, {slap} stand, {jump} double, {sprint} split.
## {use} gets you up to make trouble:
##   - slap someone's chair: they tumble out, and their decision clock keeps ticking
##   - slap Grandma: she fumbles the shoe and burns the top card
##   - Grandma naps during play: stand behind her to peek at her hole card (only you see it),
##     but if she wakes up while you're back there, she fines you
##   - the hot seat: one trailing player per hand gets winnings paid twice
##   - between hands: the sprinklers come on (everyone out of their chairs), or the cat knocks
##     over the shoe (fresh shuffle); after a winning hand: double-or-nothing coin flip
##
## The dealer's hole card never leaves the server until it's turned over: _public_state() puts -1
## in its place, and the only other way to see it is the peek, sent to the peeker alone
## (--lab=bj_holecard checks every state that goes out).

const Rules = preload("res://games/blackjack/rules.gd")
const Models = preload("res://scripts/models.gd")
const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")

const META := {
	"id": "blackjack",
	"name": "BACKYARD BLACKJACK",
	"type": "Free-for-all",
	"quick": false,
	"players": [2, 12],
	"author": "Claude",
	"format": "Not best of 3: one match of 12 hands (about 8-10 minutes). Biggest chip stack wins.",
	"card": {
		"goal": "Blackjack against Grandma. Play chips only. Biggest stack after 12 hands wins.",
		"how": [
			"Sit in your chair. Betting: {grab} more, {slap} less, {jump} lock it in.",
			"Your hand: {grab} HIT, {slap} STAND, {jump} DOUBLE, {sprint} SPLIT. Blackjack pays 3 to 2.",
			"{use} gets you up: slap a friend's chair to dump them, slap Grandma to burn a card.",
			"When Grandma dozes off, sneak behind her to peek at her hidden card.",
		],
		"tip": "Your clock keeps ticking while you're on the lawn. So does theirs.",
		"team": "Free-for-all",
	},
	"shot_cam": "-6.5,7.5,8.5,-6.5,0.6,0",
	"labs": ["bj_rules", "bj_holecard", "bj_hijinks", "bj_npcs"],
}

# ------------------------------------------------------------------ tuning
const START_CHIPS := 500
const MIN_BET := 10
const BET_STEPS := [10, 20, 30, 50, 75, 100, 150, 200, 300, 500]   # one more step = ALL IN
const LOAN := 100            # can't cover the minimum bet: Grandma lends you this (subtracted at the end)
const HANDS := 12
const TIME_LIMIT := 600.0    # after this, the hand being played is the last one
const BET_T := 12.0
const INSURE_T := 5.0
const DECIDE_T := 10.0       # per decision; runs out = stand
const PLAY_MAX := 60.0
const DEALER_STEP := 0.75
const PAY_T := 3.0
const FLIP_T := 4.5          # double-or-nothing window after a winning hand
const BUMP_CD := 5.0         # per player, slapping Grandma
const DUMP_IMMUNE := 6.0     # after being dumped out of your chair
const PEEK_T := 0.7          # seconds behind a napping Grandma to see her card
const MIN_SEATS := 4         # fewer players than this: the neighbours sit in

# ------------------------------------------------------------------ table geometry (every peer)
const TABLE_X := [-6.5, 6.5]
const TABLE_R := 2.6
const SEAT_R := 3.4
const TOP_Y := 0.9
const SEAT_ANG := [-66.0, -44.0, -22.0, 0.0, 22.0, 44.0, 66.0]
const SEAT_ORDER := [3, 2, 4, 1, 5, 0, 6]   # fill from the middle out
const DEALERS := ["GRANDMA", "GRANDPA"]
const DEALER_LOOKS := ["characters/character-female-f", "characters/character-male-f"]
const CARD_W := 0.46
const CARD_H := 0.625
const NPCS := [
	{"name": "Aunt Linda", "style": "book", "look": "characters/character-female-b"},
	{"name": "Cousin Dale", "style": "wild", "look": "characters/character-male-a"},
	{"name": "Uncle Ray", "style": "scared", "look": "characters/character-male-d"},
	{"name": "Mrs. Kowalski", "style": "book", "look": "characters/character-female-e"},
]


static func center(t: int) -> Vector3:
	return Vector3(TABLE_X[t], 0, 0)


static func seat_dir(i: int) -> Vector3:
	var a := deg_to_rad(SEAT_ANG[i])
	return Vector3(sin(a), 0, cos(a))


static func seat_pos(t: int, i: int) -> Vector3:
	return center(t) + seat_dir(i) * SEAT_R


static func dealer_pos(t: int) -> Vector3:
	return center(t) + Vector3(0, 0, -(TABLE_R + 0.45))


## The strip of lawn behind the dealer where you can read her cards over her shoulder.
static func sneak_zone(t: int) -> AABB:
	return AABB(center(t) + Vector3(-1.5, -1.0, -(TABLE_R + 2.4)), Vector3(3.0, 4.0, 1.5))


static func shoe_pos(t: int) -> Vector3:
	return center(t) + Vector3(1.35, TOP_Y + 0.12, -1.45)


## Where card k of hand h (of n) at seat i lies, as a transform (flat on the felt, top toward the dealer).
static func card_xf(t: int, i: int, h: int, n: int, k: int) -> Transform3D:
	var d := seat_dir(i)
	var tan := Vector3(d.z, 0, -d.x)
	var anchor := center(t) + d * 1.9 + tan * ((h - (n - 1) * 0.5) * 0.6)
	var pos := anchor + tan * (0.14 * k) - d * (0.16 * k) + Vector3(0, TOP_Y + 0.03 + 0.002 * k, 0)
	return Transform3D(_flat_basis(-d), pos)


static func dealer_card_xf(t: int, k: int, n: int) -> Transform3D:
	var pos := center(t) + Vector3((k - (n - 1) * 0.5) * 0.5, TOP_Y + 0.03 + 0.002 * k, -1.3)
	return Transform3D(_flat_basis(Vector3(0, 0, -1)), pos)


static func burn_xf(t: int) -> Transform3D:
	return Transform3D(_flat_basis(Vector3(0, 0, -1)).rotated(Vector3.UP, 0.4), center(t) + Vector3(-1.35, TOP_Y + 0.05, -1.45))


static func _flat_dist(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


static func _flat_basis(up: Vector3) -> Basis:
	return Basis(up.cross(Vector3.UP), up, Vector3.UP)


static func chip_pos(t: int, i: int) -> Vector3:
	return center(t) + seat_dir(i) * 2.5 + Vector3(0, TOP_Y + 0.02, 0)


# ------------------------------------------------------------------ server state
var phase := "bet"          # bet, deal, insure, play, dealer, pay, done
var phase_t := 0.0
var hand_n := 0
var hands_total := HANDS
var elapsed := 0.0
var seats: Array = []       # see _new_seat()
var tables: Array = []      # see _new_table()
var two_tables := false
var rng := RandomNumberGenerator.new()
var _prev_b := {}           # pid -> buttons last tick
var _bump_cd := {}          # pid -> s
var _peek_t := {}           # pid -> s behind a napping dealer
var _state_t := 0.0
var _dirty := true
var _results := ""
var _last_chaos := 0
var _decide_t := DECIDE_T
var _bet_t := BET_T
# stats for awards
var st_best_hand := {}      # pid -> biggest single-hand win
var st_dumps := {}          # pid -> chairs dumped
var st_burns := {}          # pid -> cards burned
var st_caught := {}         # pid -> times caught peeking
var st_peeks := {}          # pid -> successful peeks
var st_flips := {}          # pid -> flips won
var st_loans := {}          # pid -> loans
var st_bjs := {}            # pid -> blackjacks
# labs
var _bots: Array = []
var _bot_t := 0.0
var _lab := {}
var _peek_log: Array = []   # [pid, table] for every peek sent


func _init() -> void:
	title = META.name
	cam_dist = 6.5
	cam_pitch = -40.0
	spawn_center = Vector3(TABLE_X[0], 1.0, 5.5)
	kill_y = -10.0
	allow_place = true


# ------------------------------------------------------------------ the yard (every peer)

func build_static() -> void:
	wall_in(Vector3(-17, -3, -13), Vector3(17, 0, 13))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(34, 1, 26), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(17, 13), 11)
	Build.fence_wall(self, Vector3(34, 1.2, 0.2), Vector3(0, 0.6, -13))
	Build.fence_wall(self, Vector3(34, 1.2, 0.2), Vector3(0, 0.6, 13))
	Build.fence_wall(self, Vector3(0.2, 1.2, 26), Vector3(-17, 0.6, 0))
	Build.fence_wall(self, Vector3(0.2, 1.2, 26), Vector3(17, 0.6, 0))
	# Patio under the tables
	Build.box(self, Vector3(30, 0.06, 12), Vector3(0, 0.03, 0.5), Color(0.72, 0.66, 0.58), Vector3.ZERO, false)
	for t in 2:
		var c := center(t)
		# Felt on a wooden rim, on a fat pedestal: one solid cylinder for physics.
		Build.cyl(self, TABLE_R, TOP_Y, c + Vector3(0, TOP_Y * 0.5, 0), WOOD.darkened(0.2))
		Build.cyl(self, TABLE_R - 0.12, 0.03, c + Vector3(0, TOP_Y + 0.005, 0), Color(0.1, 0.45, 0.22), Vector3.ZERO, false)
		# Shoe and discard tray
		Build.box(self, Vector3(0.32, 0.22, 0.55), shoe_pos(t) - Vector3(0, 0.02, 0), Color(0.15, 0.12, 0.1), Vector3.ZERO, false)
		Build.box(self, Vector3(0.45, 0.04, 0.6), center(t) + Vector3(-1.35, TOP_Y + 0.02, -1.45), Color(0.2, 0.16, 0.12), Vector3.ZERO, false)
		var rules_l := Build.label(self, "BLACKJACK PAYS 3 TO 2\nDEALER STANDS ON 17", c + Vector3(0, TOP_Y + 0.02, -0.25), 30, Color(1, 0.95, 0.75, 0.8), false)
		rules_l.rotation_degrees = Vector3(-90, 0, 0)
		# The dealer, and a little stool to bump into
		var dp := dealer_pos(t)
		var g := Build.model(self, DEALER_LOOKS[t], dp, Vector3(0, 1.55, 0), 0.0)
		if g != null:
			g.name = "Dealer%d" % t
			Models.play(g, "idle")
		Build.collider(self, Vector3(0.6, 1.6, 0.5), dp + Vector3(0, 0.8, 0))
		var dl := Build.label(self, DEALERS[t], dp + Vector3(0, 2.25, 0), 56, Color(1, 0.85, 0.9))
		dl.name = "DealerLabel%d" % t
		dl.no_depth_test = true
		# String lights and lanterns
		for k in 5:
			Build.model(self, "survival/lantern", c + Vector3(-2.4 + k * 1.2, 0, -TABLE_R - 2.8), Vector3(0, 0.6, 0))
	Build.label(self, "BACKYARD BLACKJACK", Vector3(0, 2.6, -11.5), 110, Color(1, 0.85, 0.3))
	Build.model(self, "furniture/loungeChair", Vector3(-1.2, 0, 7), Vector3(0, 0, 1.6), 180.0)
	Build.model(self, "furniture/loungeChair", Vector3(1.2, 0, 7), Vector3(0, 0, 1.6), 180.0)
	_build_client()


# ------------------------------------------------------------------ server: setup

func server_start() -> void:
	rng.randomize()
	if Net.lab == "bj_rules":
		var r: Dictionary = Rules.self_test()
		var line := {"passed": r.pass, "broken": r.fail}
		print("LAB bj_rules %s%s" % ["FAIL " if not r.fail.is_empty() else "", JSON.stringify(line)])
		game.get_tree().quit()
		return
	if Net.lab != "":
		rng.seed = 1234
	if Net.short_rounds:
		hands_total = 3
	match Net.lab:
		"smoke":
			hands_total = 4
		"bj_holecard":
			hands_total = 10
		"bj_hijinks":
			hands_total = 8
		"bj_npcs":
			hands_total = 3
	for t in 2:
		tables.append(_new_table(t))
	var humans := Net.players.size()
	if Net.lab == "smoke" or Net.lab == "bj_holecard":
		humans += 3
	elif Net.lab == "bj_hijinks":
		humans += 2
	var npc_n := 0
	if Net.lab == "" or Net.lab == "bj_npcs":
		npc_n = maxi(0, MIN_SEATS - humans)
	two_tables = humans + npc_n > 7
	tables[0].on = true
	tables[1].on = two_tables
	for k in npc_n:
		var s := _new_seat(0, NPCS[k].name)
		s.npc = k
		_place_seat(s)
	if Net.lab in ["smoke", "bj_holecard", "bj_hijinks"]:
		_spawn_bots(3 if Net.lab != "bj_hijinks" else 2)
	if Net.lab == "bj_hijinks":
		_decide_t = 30.0
	_enter("bet")


func _new_table(t: int) -> Dictionary:
	return {"t": t, "on": false, "shoe": Rules.new_shoe(rng), "cards": [], "revealed": false, "dbj": false,
		"burn": -1, "nap": 0, "nap_left": 0.0, "nap_in": 3.0, "bump_cd": 0.0, "draw_t": 0.0, "done": false}


func _new_seat(pid: int, pname: String) -> Dictionary:
	return {"pid": pid, "name": pname, "npc": -1, "t": 0, "i": 0, "chips": START_CHIPS, "loan": 0,
		"step": 1, "bet": BET_STEPS[1], "locked": false, "in": false, "hands": [], "cur": 0, "dt": 0.0,
		"ins": 0, "io": false, "hot": false, "net": 0, "fo": false, "fl": "", "chair": 0, "npc_prop": 0,
		"imm": 0.0, "peeked": false, "note": ""}


## Put a seat at the emptiest open table, in its middle-most free slot, and spawn its chair.
func _place_seat(s: Dictionary) -> void:
	var counts := [0, 0]
	var used := [{}, {}]
	for o in seats:
		counts[o.t] += 1
		used[o.t][o.i] = true
	var t := 0
	if counts[0] >= 7 or (two_tables and counts[1] < counts[0]):
		t = 1
	if counts[t] >= 7:
		return   # 14 seats is the most two tables hold; extra people just heckle
	if t == 1 and not tables[1].on:
		tables[1].on = true
		two_tables = true
	s.t = t
	for i in SEAT_ORDER:
		if not used[t].has(i):
			s.i = i
			break
	seats.append(s)
	var pos := seat_pos(s.t, s.i)
	var face := Basis.looking_at((center(s.t) - pos).normalized(), Vector3.UP)
	if s.npc >= 0:
		var npc: Dictionary = NPCS[s.npc]
		var e = game.spawn("prop", Transform3D(face, pos + Vector3(0, 0.3, 0)), {"name": "", "frozen": true, "nograb": true, "fragility": 0.0,
			"parts": [{"size": Vector3(0.6, 0.6, 0.6), "color": Color(0.15, 0.15, 0.18)}],
			"model": "furniture/chairDesk", "model_yaw": 180.0,
			"extra": [{"name": npc.look, "pos": Vector3(0, 0.0, 0.05), "h": 1.35, "yaw": 180.0, "anim": "sit"}]})
		s.npc_prop = e.eid
	_dirty = true


func _seat_of(pid: int) -> Dictionary:
	for s in seats:
		if s.pid == pid:
			return s
	return {}


func _chair_for(s: Dictionary, p) -> void:
	var pos := seat_pos(s.t, s.i) + Vector3(0, 0.45, 0)
	var face := Basis.looking_at((center(s.t) - seat_pos(s.t, s.i)).normalized(), Vector3.UP)
	var v = game.spawn("vehicle", Transform3D(face, pos), {"kind": "chair", "color": p.color})
	v.set_meta("bj_home", Transform3D(face, pos))
	v.set_meta("bj_pid", s.pid)
	s.chair = v.eid
	v.enter(p)


func on_player_spawned(p) -> void:
	if tables.is_empty():
		return
	var s := _seat_of(p.peer_id)
	if s.is_empty():
		s = _new_seat(p.peer_id, p.pname)
		_place_seat(s)
		if not seats.has(s):
			return
	var chair = game.entities.get(s.chair)
	if chair == null or not is_instance_valid(chair):
		_chair_for(s, p)
	else:
		chair.enter(p)
	_dirty = true


func spawn_point(pid: int, idx: int) -> Vector3:
	var s := _seat_of(pid)
	if not s.is_empty():
		return seat_pos(s.t, s.i) + seat_dir(s.i) * 1.2 + Vector3.UP
	return spawn_center + Vector3((idx % 4) * 1.3 - 1.95, 0, (idx / 4) * 1.3)


func on_player_fell(p) -> void:
	respawn(p, spawn_point(p.peer_id, 0) + Vector3.UP * 0.5)


func _spawn_bots(n: int) -> void:
	for k in n:
		var pid := 900 + k
		var p = game.spawn("player", spawn_center + Vector3(k * 1.5, 1, 1), {"peer": pid, "name": "Bot%d" % k, "color": Color.from_hsv(k * 0.27, 0.6, 0.9)})
		_bots.append(pid)
		on_player_spawned(p)


func _pname(pid: int) -> String:
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p):
		return p.pname
	return pname_of(pid)


func _player(s: Dictionary):
	if s.pid == 0:
		return null
	var p = game.players_by_peer.get(s.pid)
	return p if p != null and is_instance_valid(p) else null


## In their own chair (NPCs always are).
func _seated(s: Dictionary) -> bool:
	if s.npc >= 0:
		return true
	var p = _player(s)
	return p != null and p.vehicle != null and is_instance_valid(p.vehicle) and p.vehicle.eid == s.chair


# ------------------------------------------------------------------ chairs: held in place, slap to dump

## Called by every vehicle on the server each physics step (vehicle.gd). Our chairs don't drive:
## they stay at the table, and a slap from someone standing next to one dumps whoever's in it.
func vehicle_step(v, _dt: float) -> bool:
	if not v.has_meta("bj_home"):
		return false
	var home: Transform3D = v.get_meta("bj_home")
	v.global_transform = home
	v.linear_velocity = Vector3.ZERO
	v.angular_velocity = Vector3.ZERO
	v.action_cd = 9.0   # no lunging across the lawn in an office chair
	var owner_pid: int = v.get_meta("bj_pid")
	var d = v.driver
	if d != null and is_instance_valid(d):
		if d.peer_id != owner_pid:
			v.remove(d, true)
			game.announce("That's %s's seat, %s!" % [_pname(owner_pid), d.pname])
			v.remove_meta("last_toucher")
		else:
			d.global_transform = home * Transform3D(Basis(), v.seat)
			var by: int = v.get_meta("last_toucher", 0)
			if by != 0 and by != owner_pid:
				v.remove_meta("last_toucher")
				var s := _seat_of(owner_pid)
				if not s.is_empty() and s.imm <= 0.0:
					s.imm = DUMP_IMMUNE
					v.remove(d, true)
					d.knock(1.0)
					st_dumps[by] = st_dumps.get(by, 0) + 1
					game.fx("slap", home.origin + Vector3.UP, 0.8)
					var busy := phase == "play" and _has_live_hand(s)
					game.announce("%s dumped %s out of their chair!%s" % [_pname(by), d.pname, "  (their clock is ticking)" if busy else ""])
	elif v.has_meta("last_toucher"):
		v.remove_meta("last_toucher")
	v.net_flags = 1 if v.driver != null else 0
	return true


# ------------------------------------------------------------------ the hand machine

func _enter(ph: String) -> void:
	phase = ph
	_dirty = true
	match ph:
		"bet":
			hand_n += 1
			for t in tables:
				t.cards = []
				t.revealed = false
				t.dbj = false
				t.burn = -1
				t.nap = 0
				t.done = false
				if Rules.needs_shuffle(t.shoe):
					t.shoe = Rules.new_shoe(rng)
					if t.on:
						game.announce("%s shuffles a fresh shoe" % DEALERS[t.t].capitalize())
			for s in seats:
				s.locked = false
				s.in = false
				s.hands = []
				s.cur = 0
				s.ins = 0
				s.io = false
				s.hot = false
				s.net = 0
				s.fo = false
				s.fl = ""
				s.peeked = false
				s.note = ""
				if s.chips < MIN_BET:
					s.chips += LOAN
					s.loan += LOAN
					st_loans[s.pid] = st_loans.get(s.pid, 0) + 1
					game.announce("Grandma spots %s %d chips. She'll remember." % [s.name, LOAN])
				_fix_bet(s)
				if s.npc >= 0:
					_npc_bet(s)
			_chaos()
			phase_t = _bet_t
		"deal":
			_deal()
			phase_t = 1.2
		"insure":
			phase_t = INSURE_T
		"play":
			for s in seats:
				s.dt = _decide_t
			for t in tables:
				t.nap_in = rng.randf_range(2.0, 4.5)
			phase_t = PLAY_MAX
		"dealer":
			for t in tables:
				if t.nap > 0:
					_wake(t)
				t.revealed = true
				t.draw_t = DEALER_STEP
				t.done = not t.on or t.cards.is_empty() or t.dbj or not _table_needs_dealer(t.t)
			phase_t = 30.0
		"pay":
			_settle()
			var any_flip := false
			for s in seats:
				any_flip = any_flip or s.fo
			phase_t = FLIP_T if any_flip else PAY_T
		"done":
			phase_t = 0.0
			if Net.lab == "bj_hijinks":
				print("LAB bj_hijinks FAIL: the match ended at step %d" % _lab.get("step", 0))
				game.get_tree().quit()


func server_tick(dt: float) -> void:
	if phase == "done" or tables.is_empty():
		return
	elapsed += dt
	_drive_bots(dt)
	var pressed := {}
	for pid in game.inputs:
		var b: int = int(game.inputs[pid].get("b", 0))
		pressed[pid] = b & ~int(_prev_b.get(pid, 0))
		_prev_b[pid] = b
	for pid in _bump_cd.keys():
		_bump_cd[pid] = maxf(0.0, _bump_cd[pid] - dt)
	for s in seats:
		s.imm = maxf(0.0, s.imm - dt)
	_hijinks(dt, pressed)
	phase_t -= dt
	match phase:
		"bet":
			_bet_tick(pressed)
		"deal":
			if phase_t <= 0.0:
				_after_deal()
		"insure":
			for s in seats:
				if s.io and s.ins == 0 and _seated(s) and s.npc < 0 and (int(pressed.get(s.pid, 0)) & 1):
					_buy_insurance(s)
			if phase_t <= 0.0:
				_peek_for_blackjack()
		"play":
			_play_tick(dt, pressed)
		"dealer":
			_dealer_tick(dt)
		"pay":
			for s in seats:
				if s.fo and s.npc < 0 and _seated(s) and (int(pressed.get(s.pid, 0)) & 1):
					_flip(s)
			if phase_t <= 0.0:
				if hand_n >= hands_total or elapsed >= TIME_LIMIT:
					_enter("done")
				else:
					_enter("bet")
	_lab_tick(dt)
	_state_t -= dt
	if _dirty or _state_t <= 0.0:
		_send_state()


func is_over() -> bool:
	return phase == "done"


# ---------------- betting

func _fix_bet(s: Dictionary) -> void:
	s.step = clampi(s.step, 0, BET_STEPS.size())
	var want: int = s.chips if s.step >= BET_STEPS.size() else BET_STEPS[s.step]
	s.bet = clampi(want, mini(MIN_BET, s.chips), s.chips)


func _bet_tick(pressed: Dictionary) -> void:
	var all_locked := true
	var anyone := false
	for s in seats:
		if s.npc >= 0:
			continue
		var p = _player(s)
		if p == null:
			continue
		if not _seated(s):
			continue
		anyone = true
		var b: int = int(pressed.get(s.pid, 0))
		if not s.locked:
			if b & 2:
				s.step += 1
				_fix_bet(s)
				_dirty = true
			elif b & 4:
				s.step -= 1
				_fix_bet(s)
				_dirty = true
			elif b & 1:
				s.locked = true
				_dirty = true
		elif b & (1 | 4):
			s.locked = false   # changed your mind
			_dirty = true
		all_locked = all_locked and s.locked
	if phase_t <= 0.0 or (anyone and all_locked and phase_t < _bet_t - 1.0):
		_enter("deal")


func _npc_bet(s: Dictionary) -> void:
	match NPCS[s.npc].style:
		"wild":
			s.step = rng.randi_range(3, 7) if rng.randf() < 0.85 else BET_STEPS.size()
		"scared":
			s.step = 0
		_:
			s.step = rng.randi_range(1, 3)
	_fix_bet(s)
	s.locked = true


# ---------------- dealing

func _draw(t: Dictionary) -> int:
	if t.shoe.is_empty():
		t.shoe = Rules.new_shoe(rng)
		game.announce("%s grabs a fresh shoe" % DEALERS[t.t].capitalize())
	return t.shoe.pop_back()


func _deal() -> void:
	var playing: Array = []
	for s in seats:
		if s.chips >= 1 and s.bet >= 1 and s.bet <= s.chips and _seated(s):
			s.in = true
			s.chips -= s.bet
			s.hands = [{"c": [], "b": s.bet, "split": false, "aces": false, "done": false, "dbl": false, "r": ""}]
			playing.append(s)
	# Hot seat: one of the trailing players gets their winnings paid twice this hand.
	if playing.size() >= 2:
		var by_net := playing.duplicate()
		by_net.sort_custom(func(a, b): return a.chips - a.loan < b.chips - b.loan)
		var pick: Dictionary = by_net[rng.randi_range(0, maxi(0, by_net.size() / 2 - 1))]
		pick.hot = true
		game.announce("HOT SEAT: %s's winnings pay double this hand!" % pick.name)
	for t in tables:
		if not t.on:
			continue
		var here: Array = []
		for s in playing:
			if s.t == t.t:
				here.append(s)
		if here.is_empty():
			continue
		for round_k in 2:
			for s in here:
				s.hands[0].c.append(_draw(t))
			t.cards.append(_draw(t))   # the second one is the hole card: hidden in _public_state()
	if playing.is_empty():
		game.announce("Nobody's betting. Grandma knits.")


func _after_deal() -> void:
	var insure := false
	for t in tables:
		if t.cards.size() == 2 and Rules.rank(t.cards[0]) == 0:
			insure = true
			for s in seats:
				if s.in and s.t == t.t:
					s.io = s.chips >= Rules.insurance_cost(s.bet) and Rules.insurance_cost(s.bet) > 0
					if s.io and s.npc >= 0 and NPCS[s.npc].style == "scared":
						_buy_insurance(s)
	if insure:
		game.announce("Ace up! Insurance, anyone?")
		_enter("insure")
	else:
		_peek_for_blackjack()


func _buy_insurance(s: Dictionary) -> void:
	var cost := Rules.insurance_cost(s.bet)
	if cost <= 0 or s.chips < cost:
		return
	s.chips -= cost
	s.ins = cost
	s.io = false
	_dirty = true


func _peek_for_blackjack() -> void:
	for s in seats:
		s.io = false
	for t in tables:
		if t.cards.size() == 2 and Rules.dealer_peeks(t.cards[0]) and Rules.is_blackjack(t.cards):
			t.dbj = true
			t.revealed = true
			game.announce("%s has BLACKJACK" % DEALERS[t.t].capitalize(), true)
			for s in seats:
				if s.in and s.t == t.t:
					for h in s.hands:
						h.done = true
	# Naturals stand automatically.
	for s in seats:
		for h in s.hands:
			if Rules.is_blackjack(h.c, h.split):
				h.done = true
				st_bjs[s.pid] = st_bjs.get(s.pid, 0) + 1
		_advance(s)
	_enter("play")
	if _all_done():
		_enter("dealer")


# ---------------- playing

func _has_live_hand(s: Dictionary) -> bool:
	return s.in and s.cur < s.hands.size()


func _all_done() -> bool:
	for s in seats:
		if _has_live_hand(s):
			return false
	return true


## Move the seat's pointer to its next unfinished hand.
func _advance(s: Dictionary) -> void:
	while s.cur < s.hands.size() and s.hands[s.cur].done:
		s.cur += 1
	s.dt = _decide_t
	_dirty = true


func _play_tick(dt: float, pressed: Dictionary) -> void:
	_nap_tick(dt)
	for s in seats:
		if not _has_live_hand(s):
			continue
		s.dt -= dt
		var act := ""
		if s.npc >= 0:
			if s.dt < _decide_t - 0.9:   # NPCs think for a moment
				act = _npc_choice(s)
		elif _seated(s):
			var b: int = int(pressed.get(s.pid, 0))
			if b & 2:
				act = "H"
			elif b & 4:
				act = "S"
			elif b & 1:
				act = "D"
			elif b & 16:
				act = "P"
		if act == "" and s.dt <= 0.0:
			act = "S"
			s.note = "too slow: auto-stand"
			game.announce("%s ran out of time (stands)" % s.name)
		if act != "":
			_act(s, act)
	if _all_done() or phase_t <= 0.0:
		for s in seats:
			if _has_live_hand(s):
				for h in s.hands:
					h.done = true
				_advance(s)
		_enter("dealer")


func can_act(s: Dictionary, act: String) -> bool:
	if not _has_live_hand(s):
		return false
	var h: Dictionary = s.hands[s.cur]
	match act:
		"H", "S":
			return true
		"D":
			return Rules.can_double(h.c, h.aces) and s.chips >= h.b
		"P":
			return Rules.can_split(h.c, s.hands.size(), h.aces) and s.chips >= h.b
	return false


func _act(s: Dictionary, act: String) -> void:
	if not can_act(s, act):
		return
	var t: Dictionary = tables[s.t]
	var h: Dictionary = s.hands[s.cur]
	match act:
		"H":
			h.c.append(_draw(t))
			if Rules.points(h.c) >= 21:
				h.done = true
		"S":
			h.done = true
		"D":
			s.chips -= h.b
			h.b *= 2
			h.dbl = true
			h.c.append(_draw(t))
			h.done = true
		"P":
			s.chips -= h.b
			var aces: bool = Rules.rank(h.c[0]) == 0
			var second: Dictionary = {"c": [h.c[1]], "b": h.b, "split": true, "aces": aces, "done": false, "dbl": false, "r": ""}
			h.c = [h.c[0]]
			h.split = true
			h.aces = aces
			s.hands.insert(s.cur + 1, second)
			h.c.append(_draw(t))
			second.c.append(_draw(t))
			for x in [h, second]:
				if aces or Rules.points(x.c) >= 21:
					x.done = true   # split aces get one card each
	_advance(s)


func _npc_choice(s: Dictionary) -> String:
	var h: Dictionary = s.hands[s.cur]
	var up: int = tables[s.t].cards[0]
	var style: String = NPCS[s.npc].style if s.npc >= 0 else "book"
	var a := Rules.basic(h.c, up, can_act(s, "D"), can_act(s, "P"))
	if a == "D" and not can_act(s, "D"):
		a = "H"
	var pts := Rules.points(h.c)
	match style:
		"scared":
			if pts >= 12:
				a = "S"
			elif a == "D" or a == "P":
				a = "H"
		"wild":
			if pts < 17 and a == "S" and rng.randf() < 0.6:
				a = "H"
			if pts in [9, 10, 11] and can_act(s, "D"):
				a = "D"
	return a


# ---------------- the dealer

func _table_needs_dealer(t: int) -> bool:
	for s in seats:
		if s.in and s.t == t:
			for h in s.hands:
				if not Rules.is_bust(h.c) and not Rules.is_blackjack(h.c, h.split):
					return true
	return false


func _dealer_tick(dt: float) -> void:
	var all_done := true
	for t in tables:
		if t.done:
			continue
		t.draw_t -= dt
		if t.draw_t <= 0.0:
			t.draw_t = DEALER_STEP
			if Rules.dealer_hits(t.cards):
				t.cards.append(_draw(t))
				_dirty = true
			else:
				t.done = true
		all_done = all_done and t.done
	if all_done and phase_t < 30.0 - DEALER_STEP:
		_enter("pay")


func _settle() -> void:
	for s in seats:
		if not s.in:
			continue
		var t: Dictionary = tables[s.t]
		var back := 0
		var staked := 0
		for h in s.hands:
			var r := Rules.payout(h.c, h.split, h.b, t.cards, s.hot)
			staked += h.b
			back += r
			h.r = "WIN +%d" % (r - h.b) if r > h.b else ("PUSH" if r == h.b else "LOSE -%d" % h.b)
			if Rules.is_blackjack(h.c, h.split) and r > h.b:
				h.r = "BLACKJACK +%d" % (r - h.b)
		if s.ins > 0:
			staked += s.ins
			back += Rules.insurance_payout(s.ins, t.cards)
		s.chips += back
		s.net = back - staked
		if s.net > int(st_best_hand.get(s.pid, 0)):
			st_best_hand[s.pid] = s.net
		s.fo = s.net > 0 and s.chips >= s.net
		if s.fo and s.npc >= 0:
			var style: String = NPCS[s.npc].style
			if style == "wild" or (style == "book" and rng.randf() < 0.25):
				_flip(s)
	_dirty = true


## Double or nothing on this hand's winnings.
func _flip(s: Dictionary) -> void:
	if not s.fo:
		return
	s.fo = false
	if rng.randf() < 0.5:
		s.chips += s.net
		s.fl = "HEADS! +%d" % s.net
		st_flips[s.pid] = st_flips.get(s.pid, 0) + 1
		game.announce("%s flips double-or-nothing... HEADS! (+%d)" % [s.name, s.net])
	else:
		s.chips -= s.net
		s.fl = "TAILS. -%d" % s.net
		game.announce("%s flips double-or-nothing... tails. (-%d)" % [s.name, s.net])
	s.net = 0 if s.fl.begins_with("T") else s.net * 2
	_dirty = true


# ------------------------------------------------------------------ hijinks

func _hijinks(dt: float, pressed: Dictionary) -> void:
	for t in tables:
		t.bump_cd = maxf(0.0, t.bump_cd - dt)
	for p in players():
		var pid: int = p.peer_id
		if p.vehicle != null:
			_peek_t.erase(pid)
			continue
		for t in tables:
			if not t.on:
				continue
			# Slap Grandma: she fumbles the shoe and burns the top card.
			if (int(pressed.get(pid, 0)) & 4) and _flat_dist(p.global_position, dealer_pos(t.t)) < 1.9 \
					and phase in ["insure", "play", "dealer"] and _bump_cd.get(pid, 0.0) <= 0.0 and t.bump_cd <= 0.0:
				_bump_dealer(t, pid)
			# Peek over a napping dealer's shoulder.
			if t.nap > 0 and sneak_zone(t.t).has_point(p.global_position) and not t.revealed:
				_peek_t[pid] = _peek_t.get(pid, 0.0) + dt
				var s := _seat_of(pid)
				if _peek_t[pid] >= PEEK_T and not s.is_empty() and not s.peeked and t.cards.size() >= 2:
					s.peeked = true
					st_peeks[pid] = st_peeks.get(pid, 0) + 1
					_send_peek(pid, t.t, t.cards[1])


func _bump_dealer(t: Dictionary, pid: int) -> void:
	_bump_cd[pid] = BUMP_CD
	t.bump_cd = 1.5
	if t.nap > 0:
		game.announce("%s woke %s up!" % [_pname(pid), DEALERS[t.t].capitalize()])
		_wake(t)
	var c := _draw(t)
	t.burn = c
	st_burns[pid] = st_burns.get(pid, 0) + 1
	game.fx("poof", shoe_pos(t.t), 0.7)
	game.announce("%s bumped %s: the %s goes on the burn pile" % [_pname(pid), DEALERS[t.t].capitalize(), Rules.name_of(c)])
	_dirty = true


func _nap_tick(dt: float) -> void:
	for t in tables:
		if not t.on or t.revealed or t.cards.is_empty():
			continue
		if t.nap == 0:
			t.nap_in -= dt
			if t.nap_in <= 0.0:
				t.nap = 1
				t.nap_left = rng.randf_range(5.0, 7.5)
				game.announce("%s is dozing off... (sneak behind her to peek)" % DEALERS[t.t].capitalize())
				_dirty = true
		else:
			t.nap_left -= dt
			var st := 2 if t.nap_left < 1.4 else 1   # 2: snorting, about to wake
			if st != t.nap:
				t.nap = st
				_dirty = true
			if t.nap_left <= 0.0:
				_wake(t)


## The dealer wakes up: anyone behind her gets caught and fined.
func _wake(t: Dictionary) -> void:
	t.nap = 0
	t.nap_in = rng.randf_range(5.0, 9.0)
	_dirty = true
	for p in players():
		if p.vehicle == null and sneak_zone(t.t).has_point(p.global_position):
			var s := _seat_of(p.peer_id)
			var fine := 0
			if not s.is_empty():
				fine = mini(s.chips, maxi(MIN_BET, (s.chips / 10) / 10 * 10))
				s.chips -= fine
			st_caught[p.peer_id] = st_caught.get(p.peer_id, 0) + 1
			p.apply_central_impulse(Vector3(0, 3.0, -5.0) * p.mass)
			p.knock(1.2)
			game.fx("poof", p.global_position + Vector3.UP, 0.8)
			game.announce("%s CAUGHT %s peeking! -%d chips" % [DEALERS[t.t].capitalize(), p.pname, fine], true)


func _chaos() -> void:
	if hand_n < 3 or hand_n - _last_chaos < 3 or Net.lab in ["smoke", "bj_holecard"] or rng.randf() > 0.4:
		return
	_last_chaos = hand_n
	if rng.randf() < 0.65:
		game.announce("SPRINKLERS! Everybody up! Get back in your chair to bet ({use})", true)
		for s in seats:
			var p = _player(s)
			if p != null and _seated(s):
				p.vehicle.remove(p, true)
			if s.npc < 0:
				game.fx("splash", seat_pos(s.t, s.i) + Vector3.UP, 1.2)
	else:
		for t in tables:
			if t.on:
				t.shoe = Rules.new_shoe(rng)
				game.fx("poof", shoe_pos(t.t), 1.0)
		game.announce("The cat knocked the shoe off the table! Fresh shuffle.", true)


# ------------------------------------------------------------------ network: what clients see

## Everything a client may know. The hole card shows as -1 until the dealer turns it over.
func _public_state() -> Dictionary:
	var tb: Array = []
	for t in tables:
		var d: Array = t.cards.duplicate()
		if d.size() >= 2 and not t.revealed:
			d[1] = -1
		tb.append({"on": t.on, "d": d, "dd": Rules.describe(d) if not d.is_empty() else "", "nap": t.nap,
			"burn": t.burn, "left": t.shoe.size(), "bj": t.dbj})
	var ss: Array = []
	for s in seats:
		var hs: Array = []
		for h in s.hands:
			hs.append({"c": h.c.duplicate(), "b": h.b, "d": Rules.describe(h.c, h.split), "r": h.r, "x": h.done, "dbl": h.dbl})
		var acts := ""
		for a in ["H", "S", "D", "P"]:
			if phase == "play" and can_act(s, a):
				acts += a
		ss.append({"p": s.pid, "n": s.name, "t": s.t, "i": s.i, "c": s.chips, "l": s.loan, "b": s.bet, "lk": s.locked,
			"in": s.in, "h": hs, "cur": s.cur, "dt": snappedf(s.dt, 0.1), "hot": s.hot, "ins": s.ins, "io": s.io,
			"net": s.net, "fo": s.fo, "fl": s.fl, "npc": s.npc >= 0, "seat": s.chair, "acts": acts, "note": s.note,
			"min": MIN_BET, "allin": s.step >= BET_STEPS.size()})
	return {"ph": phase, "pt": snappedf(maxf(phase_t, 0.0), 0.1), "hand": hand_n, "hands": hands_total, "tb": tb, "s": ss}


func _send_state() -> void:
	_dirty = false
	_state_t = 0.5
	var st := _public_state()
	if Net.lab == "bj_holecard":
		_lab_check_state(st)
	if Net.lab == "bj_npcs":
		for s in seats:
			if s.npc >= 0 and s.hands.size() > 0 and s.hands[0].c.size() >= 2:
				_lab["npc_moved"] = true
	if not Net.dedicated:
		_c_table(st)
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_table", st)


func _send_peek(pid: int, t: int, card: int) -> void:
	_peek_log.append([pid, t])
	game.announce("%s is reading %s's cards over her shoulder..." % [_pname(pid), DEALERS[t].capitalize()])
	if pid == 1 and not Net.dedicated:
		_c_peek(t, card)
	elif pid != 1 and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_peek", t, card)


func hud() -> Dictionary:
	var lines: Array = ["HAND %d of %d" % [maxi(hand_n, 1), hands_total]]
	var order := seats.duplicate()
	order.sort_custom(func(a, b): return a.chips - a.loan > b.chips - b.loan)
	for k in mini(order.size(), 8):
		var s: Dictionary = order[k]
		lines.append("%d. %s  $%d%s" % [k + 1, s.name, s.chips - s.loan, "  (neighbour)" if s.npc >= 0 else ""])
	var c := ""
	match phase:
		"bet":
			c = "PLACE YOUR BETS  %d" % ceili(phase_t)
	var left := maxf(0.0, TIME_LIMIT - elapsed)
	return {"title": title, "timer": left, "lines": lines, "center": c}


# ------------------------------------------------------------------ results

func results_text() -> String:
	if _results != "":
		return _results
	var lines: Array = []
	var net := {}
	var people := {}
	for s in seats:
		if s.npc < 0:
			net[s.pid] = s.chips - s.loan
			people[s.pid] = s
	var best: int = -(1 << 30)
	for pid in net:
		best = maxi(best, int(net[pid]))
	var winners: Array = []
	for pid in net:
		if net[pid] == best:
			winners.append(pid)
	var wn: Array = []
	for pid in winners:
		wn.append(people[pid].name)
	if winners.is_empty():
		lines.append("Nobody played. Grandma wins by default.")
	else:
		lines.append("WINNER: %s  with $%d" % [", ".join(PackedStringArray(wn)), best])
	note_all(winners, "Blackjack winner")
	var order := seats.duplicate()
	order.sort_custom(func(a, b): return a.chips - a.loan > b.chips - b.loan)
	lines.append("")
	for k in order.size():
		var s: Dictionary = order[k]
		lines.append("%d. %s  $%d%s%s" % [k + 1, s.name, s.chips - s.loan, "  (incl. $%d loan)" % s.loan if s.loan > 0 else "",
			"  (neighbour, can't win)" if s.npc >= 0 else ""])
	var aw: Array = []
	award(aw, st_best_hand, "High Roller: %s (+%d in one hand)")
	award(aw, st_bjs, "Natural: %s (%d blackjacks)")
	award(aw, st_dumps, "Chair Yanker: %s (%d dumps)")
	award(aw, st_burns, "Butterfingers' Accomplice: %s (%d burned cards)")
	award(aw, st_peeks, "Peeping Tom: %s (%d peeks)")
	award(aw, st_flips, "Coin Whisperer: %s (%d flips won)")
	award(aw, st_caught, "Caught Red-Handed: %s (%d times)", "shame")
	award(aw, st_loans, "Grandma's Debtor: %s (%d loans)", "shame")
	if not aw.is_empty():
		lines.append("")
		lines.append_array(aw)
	_results = "\n".join(PackedStringArray(lines))
	return _results


# ------------------------------------------------------------------ client: cards, labels, panel

var _cl := {}               # last state from the server
var _cl_peek := {}          # table -> card I peeked at
var _cards := {}            # key -> {"n": MeshInstance3D, "to": Transform3D, "from": Transform3D, "k": 0..1, "delay": s, "id": card}
var _mats := {}
var _quad: QuadMesh = null
static var _tex: Texture2D = null
var _seat_labels := {}      # seat chair/npc key -> Label3D
var _hand_labels := {}
var _chips := {}
var _dealer_lbl: Array = []
var _dealer_node: Array = []
var _panel: Control = null
var _p_title: Label
var _p_dealer: HBoxContainer
var _p_dealer_l: Label
var _p_hands: VBoxContainer
var _p_info: Label
var _p_peek: HBoxContainer
var _cl_t := 0.0


static func atlas() -> Texture2D:
	if _tex != null:
		return _tex
	var path := "res://games/blackjack/cards.png"
	if ResourceLoader.exists(path):
		_tex = load(path)
	else:   # a content update that arrived without its import: read the raw PNG
		var img := Image.new()
		var buf := FileAccess.get_file_as_bytes(path)
		if buf.size() > 0 and img.load_png_from_buffer(buf) == OK:
			img.generate_mipmaps()
			_tex = ImageTexture.create_from_image(img)
	return _tex


static func card_region(c: int) -> Rect2:
	var col := 0 if c < 0 else c % 13
	var row := 4 if c < 0 else c / 13
	return Rect2(col * 140, row * 190, 140, 190)


func _card_mat(c: int) -> StandardMaterial3D:
	var k := c if c >= 0 else -1
	if not _mats.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_texture = atlas()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
		m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
		var r := card_region(c)
		m.uv1_scale = Vector3(1.0 / 13.0, 1.0 / 5.0, 1.0)
		m.uv1_offset = Vector3(r.position.x / 1820.0, r.position.y / 950.0, 0.0)
		_mats[k] = m
	return _mats[k]


func _build_client() -> void:
	if Net.dedicated:
		return
	_quad = QuadMesh.new()
	_quad.size = Vector2(CARD_W, CARD_H)
	for t in 2:
		_dealer_lbl.append(get_node_or_null("DealerLabel%d" % t))
		_dealer_node.append(get_node_or_null("Dealer%d" % t))
	_build_panel()


func _build_panel() -> void:
	var layer := CanvasLayer.new()
	layer.layer = 2
	add_child(layer)
	_panel = PanelContainer.new()
	_panel.theme = UI.make()
	var sb := UI.box(Color(UI.CREAM, 0.94), 16, 3, 5)
	sb.content_margin_left = 14
	sb.content_margin_right = 14
	sb.content_margin_top = 8
	sb.content_margin_bottom = 8
	_panel.add_theme_stylebox_override("panel", sb)
	_panel.anchor_left = 0.5
	_panel.anchor_right = 0.5
	_panel.anchor_top = 1.0
	_panel.anchor_bottom = 1.0
	_panel.grow_horizontal = Control.GROW_DIRECTION_BOTH
	_panel.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_panel.offset_bottom = -74
	_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_panel.visible = false
	layer.add_child(_panel)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 4)
	_panel.add_child(v)
	_p_title = _plabel(22, UI.INK)
	_p_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(_p_title)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 26)
	v.add_child(row)
	var dv := VBoxContainer.new()
	row.add_child(dv)
	_p_dealer_l = _plabel(17, UI.MUTED)
	dv.add_child(_p_dealer_l)
	_p_dealer = HBoxContainer.new()
	_p_dealer.add_theme_constant_override("separation", -18)
	dv.add_child(_p_dealer)
	_p_peek = HBoxContainer.new()
	_p_peek.add_theme_constant_override("separation", 6)
	dv.add_child(_p_peek)
	_p_hands = VBoxContainer.new()
	_p_hands.add_theme_constant_override("separation", 2)
	row.add_child(_p_hands)
	_p_info = _plabel(18, UI.INK)
	_p_info.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	v.add_child(_p_info)


func _plabel(size: int, c: Color) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", c)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return l


func _card_rect(c: int, h := 66.0) -> TextureRect:
	var tr := TextureRect.new()
	var at := AtlasTexture.new()
	at.atlas = atlas()
	at.region = card_region(c)
	tr.texture = at
	tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT
	tr.custom_minimum_size = Vector2(h * 140.0 / 190.0, h)
	tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return tr


@rpc("authority", "call_remote", "reliable")
func _c_table(st: Dictionary) -> void:
	var was: String = _cl.get("ph", "")
	_cl = st
	_cl_t = 0.0
	if st.ph == "bet" and was != "bet":
		_cl_peek.clear()
	if Net.dedicated or _quad == null:
		return
	_sync_cards()
	_sync_labels()
	_sync_panel()


@rpc("authority", "call_remote", "reliable")
func _c_peek(t: int, card: int) -> void:
	_cl_peek[t] = card
	_lab_peek_seen = card
	if game != null and game.hud != null:
		game.hud.announce("You peeked: %s has the %s under there" % [DEALERS[t].capitalize(), Rules.name_of(card)])
	if _panel != null:
		_sync_panel()


func _my_seat() -> Dictionary:
	var me := multiplayer.get_unique_id()
	for s in _cl.get("s", []):
		if s.p == me:
			return s
	return {}


func _sync_cards() -> void:
	var want := {}   # key -> [xf, card]
	var tb: Array = _cl.get("tb", [])
	for t in tb.size():
		var d: Array = tb[t].d
		for k in d.size():
			want["t%d_d%d" % [t, k]] = [dealer_card_xf(t, k, d.size()), d[k]]
		if int(tb[t].burn) >= 0:
			want["t%d_burn" % t] = [burn_xf(t), int(tb[t].burn)]
	for s in _cl.get("s", []):
		var hs: Array = s.h
		for h in hs.size():
			var cs: Array = hs[h].c
			for k in cs.size():
				var xf := card_xf(s.t, s.i, h, hs.size(), k)
				if hs[h].dbl and k == 2:
					xf.basis = xf.basis.rotated(Vector3.UP, PI * 0.5)   # a doubled card lies sideways
				want["s%d_%d_h%d_k%d" % [s.t, s.i, h, k]] = [xf, int(cs[k])]
	for key in _cards.keys():
		if not want.has(key):
			_cards[key].n.queue_free()
			_cards.erase(key)
	var delay := 0.0
	for key in want:
		var w: Array = want[key]
		if _cards.has(key):
			var e: Dictionary = _cards[key]
			if e.id != w[1]:
				e.id = w[1]
				e.n.material_override = _card_mat(w[1])
			if not e.to.is_equal_approx(w[0]):
				e.from = e.n.global_transform
				e.to = w[0]
				e.k = 0.0
				e.delay = 0.0
			continue
		var n := MeshInstance3D.new()
		n.mesh = _quad
		n.material_override = _card_mat(w[1])
		n.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(n)
		var t_i: int = int(str(key).substr(1, 1)) if str(key).begins_with("t") or str(key).begins_with("s") else 0
		var from := Transform3D(_flat_basis(Vector3(0, 0, -1)), shoe_pos(t_i) + Vector3(0, 0.1, 0))
		n.global_transform = from
		n.visible = false
		_cards[key] = {"n": n, "to": w[0], "from": from, "k": 0.0, "delay": delay, "id": w[1]}
		delay += 0.09
	if delay > 0.0:
		Audio.ui("click", 0.5)


func _sync_labels() -> void:
	var tb: Array = _cl.get("tb", [])
	for t in tb.size():
		var l: Label3D = _dealer_lbl[t] if t < _dealer_lbl.size() else null
		var info: Dictionary = tb[t]
		if l != null:
			if not info.on:
				l.text = "%s\n(table closed)" % DEALERS[t]
			elif int(info.nap) == 1:
				l.text = "%s\nzzz... zzz..." % DEALERS[t]
			elif int(info.nap) == 2:
				l.text = "%s\n*SNORT* z.." % DEALERS[t]
			else:
				l.text = "%s\n%s" % [DEALERS[t], info.dd]
		var g = _dealer_node[t] if t < _dealer_node.size() else null
		if g != null:
			Models.play(g, "crouch" if int(info.nap) > 0 else ("interact-right" if _cl.ph in ["deal", "dealer"] else "idle"))
	var seen := {}
	for s in _cl.get("s", []):
		var key := "%d_%d" % [s.t, s.i]
		seen[key] = true
		if not _seat_labels.has(key):
			var nl := Build.label(self, "", seat_pos(s.t, s.i) + seat_dir(s.i) * 0.35 + Vector3(0, 2.75, 0), 22, Color(1, 1, 0.9))
			nl.no_depth_test = true
			_seat_labels[key] = nl
			var hl := Build.label(self, "", center(s.t) + seat_dir(s.i) * 1.5 + Vector3(0, TOP_Y + 0.25, 0), 22, Color(1, 1, 0.6))
			_hand_labels[key] = hl
			var chip := MeshInstance3D.new()
			var cm := CylinderMesh.new()
			cm.top_radius = 0.1
			cm.bottom_radius = 0.1
			cm.height = 1.0
			chip.mesh = cm
			chip.material_override = Build.mat(Color(0.85, 0.15, 0.15))
			add_child(chip)
			_chips[key] = chip
		var txt := ("%s\n$%d" % [s.n, s.c]) if s.npc else "$%d" % s.c
		if _cl.ph == "bet" and not s.in:
			txt += "  bet %s%s" % [("ALL IN " if s.allin else "") + str(s.b), " LOCKED" if s.lk else ""]
		if s.hot:
			txt += "\nHOT SEAT x2"
		if s.fl != "":
			txt += "\n" + s.fl
		elif s.fo:
			txt += "\nflip for +%d?" % s.net
		(_seat_labels[key] as Label3D).text = txt
		(_seat_labels[key] as Label3D).modulate = Color(1, 0.6, 0.3) if s.hot else Color(1, 1, 0.9)
		var parts: Array = []
		for h in s.h:
			parts.append(str(h.r) if str(h.r) != "" else str(h.d))
		(_hand_labels[key] as Label3D).text = "   ".join(PackedStringArray(parts))
		var staked := 0
		for h in s.h:
			staked += int(h.b)
		if staked == 0 and _cl.ph == "bet" and s.lk:
			staked = int(s.b)
		var chip: MeshInstance3D = _chips[key]
		var hgt := clampf(0.012 * ceilf(staked / 10.0), 0.0, 0.5)
		chip.visible = staked > 0
		chip.scale = Vector3(1, maxf(hgt, 0.01), 1)
		chip.position = chip_pos(s.t, s.i) + Vector3(0, hgt * 0.5, 0)
	for key in _seat_labels.keys():
		if not seen.has(key):
			_seat_labels[key].queue_free()
			_hand_labels[key].queue_free()
			_chips[key].queue_free()
			_seat_labels.erase(key)
			_hand_labels.erase(key)
			_chips.erase(key)


func _sync_panel() -> void:
	var s := _my_seat()
	_panel.visible = not s.is_empty() and game != null and game.hud != null and game.hud.visible
	if not _panel.visible:
		return
	var hud = game.hud
	var tb: Dictionary = _cl.tb[s.t]
	var ph: String = _cl.ph
	var pt: float = maxf(0.0, float(_cl.pt) - _cl_t)
	match ph:
		"bet":
			_p_title.text = "PLACE YOUR BETS  %d" % ceili(pt)
		"deal":
			_p_title.text = "DEALING..."
		"insure":
			_p_title.text = "INSURANCE?  %d" % ceili(pt)
		"play":
			_p_title.text = "YOUR MOVE  %d" % ceili(maxf(0.0, float(s.dt) - _cl_t)) if s.acts != "" else "WAITING FOR THE TABLE"
		"dealer":
			_p_title.text = "%s PLAYS" % DEALERS[s.t]
		"pay":
			_p_title.text = "RESULTS" if not s.fo else "DOUBLE OR NOTHING?  %d" % ceili(pt)
		"done":
			_p_title.text = "THAT'S THE GAME"
	# Dealer cards
	for c in _p_dealer.get_children():
		c.queue_free()
	for c in tb.d:
		_p_dealer.add_child(_card_rect(int(c)))
	_p_dealer_l.text = "%s  %s" % [DEALERS[s.t], tb.dd]
	for c in _p_peek.get_children():
		c.queue_free()
	if _cl_peek.has(s.t) and not (tb.d.size() >= 2 and int(tb.d[1]) >= 0):
		var pl := _plabel(15, UI.RED)
		pl.text = "you peeked:"
		_p_peek.add_child(pl)
		_p_peek.add_child(_card_rect(int(_cl_peek[s.t]), 34.0))
	# My hands
	for c in _p_hands.get_children():
		c.queue_free()
	var hs: Array = s.h
	for k in hs.size():
		var h: Dictionary = hs[k]
		var hb := HBoxContainer.new()
		hb.add_theme_constant_override("separation", 4)
		var cards := HBoxContainer.new()
		cards.add_theme_constant_override("separation", -18)
		for c in h.c:
			cards.add_child(_card_rect(int(c), 66.0 if hs.size() <= 2 else 44.0))
		hb.add_child(cards)
		var l := _plabel(18, UI.INK if not (ph == "play" and k == int(s.cur)) else UI.RED)
		l.text = "  %s\n  bet %d%s" % [h.r if str(h.r) != "" else h.d, h.b, "  <" if ph == "play" and k == int(s.cur) and s.acts != "" else ""]
		hb.add_child(l)
		_p_hands.add_child(hb)
	if hs.is_empty():
		var l := _plabel(18, UI.MUTED)
		l.text = "  bet: %s%d  (min %d)" % ["ALL IN " if s.allin else "", s.b, s.min] if ph == "bet" else "  sitting this hand out"
		_p_hands.add_child(l)
	# Info + hints
	var info := "$%d chips%s" % [s.c, "   loan %d" % s.l if int(s.l) > 0 else ""]
	if s.hot:
		info += "   HOT SEAT: wins pay x2"
	if s.ins > 0:
		info += "   insured %d" % s.ins
	if str(s.note) != "":
		info += "   (%s)" % s.note
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	var seated: bool = me != null and (int(me.net_flags) & 16) != 0
	if not seated and (ph == "bet" or s.acts != ""):
		info += "\nGet back in your chair! ({use})"
	_p_info.text = hud._fill(info)


func _process(dt: float) -> void:
	if Net.dedicated or _quad == null:
		return
	_cl_t += dt
	for key in _cards:
		var e: Dictionary = _cards[key]
		if e.k >= 1.0:
			continue
		if e.delay > 0.0:
			e.delay -= dt
			continue
		e.n.visible = true
		e.k = minf(1.0, e.k + dt * 3.5)
		var a := ease(e.k, 0.4)
		var xf: Transform3D = e.from.interpolate_with(e.to, a)
		xf.origin.y += sin(e.k * PI) * 0.25
		e.n.global_transform = xf
	if _panel != null and _panel.visible:
		var my := _my_seat()
		if not my.is_empty() and fmod(_cl_t, 0.25) < dt:
			_sync_panel()


## Seated: the card buttons (player.gd shows this instead of the driving controls).
func drive_prompt_for(_p) -> String:
	var s := _my_seat()
	if s.is_empty():
		return ""
	match str(_cl.get("ph", "")):
		"bet":
			if s.lk:
				return "Locked in ({jump} to change)    {use} Get up"
			return "{grab} Bet more    {slap} Bet less    {jump} Lock it in    {use} Get up"
		"insure":
			return "{jump} Buy insurance (%d)" % (int(s.b) / 2) if s.io else "{use} Get up"
		"play":
			var acts: String = s.acts
			if acts == "":
				return "{use} Get up and make trouble"
			var parts: Array = ["{grab} HIT", "{slap} STAND"]
			if "D" in acts:
				parts.append("{jump} DOUBLE")
			if "P" in acts:
				parts.append("{sprint} SPLIT")
			return "    ".join(PackedStringArray(parts))
		"pay":
			if s.fo:
				return "{jump} DOUBLE OR NOTHING on your +%d" % int(s.net)
	return "{use} Get up and make trouble"


## Standing: what you could do here.
func prompt_for(p) -> String:
	if _cl.is_empty():
		return ""
	var tb: Array = _cl.get("tb", [])
	for t in tb.size():
		if not tb[t].on:
			continue
		if int(tb[t].nap) > 0 and sneak_zone(t).has_point(p.global_position):
			return "Shh... reading %s's cards" % DEALERS[t].capitalize()
		if _flat_dist(p.global_position, dealer_pos(t)) < 1.9 and _cl.ph in ["insure", "play", "dealer"]:
			return "{slap} Bump %s (she burns a card)" % DEALERS[t].capitalize() if int(tb[t].nap) == 0 else "%s is asleep: sneak behind her to peek" % DEALERS[t].capitalize()
	var me := multiplayer.get_unique_id()
	for s in _cl.get("s", []):
		if s.npc or s.p == me:
			continue
		if _flat_dist(p.global_position, seat_pos(s.t, s.i)) < 1.4:
			return "{slap} Dump %s out of their chair" % s.n
	var mine := _my_seat()
	if not mine.is_empty() and (str(_cl.ph) == "bet" or str(mine.acts) != ""):
		return "Your seat is waiting: {use} next to your chair"
	return ""


# ------------------------------------------------------------------ test bots and labs

## Bots (labs only) play through the same buttons as people: basic strategy, back to their
## chair when they're out of it.
func _drive_bots(dt: float) -> void:
	if _bots.is_empty():
		return
	_bot_t += dt
	var ids: Array = _bots.duplicate()
	if not _lab.get("host_scripted", false):
		ids.append(1)
	elif _lab.has("in"):
		game.inputs[1] = _lab["in"]   # (the host's own window input lands first every frame: put ours back)
	for pid in ids:
		game.inputs[pid] = _bot_input(pid)


func _bot_input(pid: int) -> Dictionary:
	var s := _seat_of(pid)
	var p = game.players_by_peer.get(pid)
	if s.is_empty() or p == null or not is_instance_valid(p):
		return {}
	var prev: int = int(_prev_b.get(pid, 0))
	if not _seated(s):
		var chair = game.entities.get(s.chair)
		if chair == null:
			return {}
		var to: Vector3 = chair.global_position - p.global_position
		to.y = 0
		var m := Vector2(to.x, to.z).limit_length(1.0)
		var b := 0
		if to.length() < 1.3 and prev == 0:
			b = 8
		return {"m": m, "a": Vector3(m.x, 0, m.y), "b": b}
	if prev != 0:
		return {"m": Vector2.ZERO, "b": 0}   # let go so the next press counts
	var want := 0
	match phase:
		"bet":
			if not s.locked and fmod(_bot_t + pid * 0.37, 0.5) < 0.1:
				var goal := 2 + (pid % 3)
				want = 2 if s.step < goal else (4 if s.step > goal else 1)
		"insure":
			pass
		"play":
			if _has_live_hand(s) and s.dt < _decide_t - 0.3:
				var a := _npc_choice(s)
				want = {"H": 2, "S": 4, "D": 1, "P": 16}[a]
		"pay":
			if s.fo and pid % 2 == 0:
				want = 1
	return {"m": Vector2.ZERO, "b": want}


func _lab_tick(dt: float) -> void:
	match Net.lab:
		"smoke", "bj_holecard", "bj_npcs":
			if phase == "done" or elapsed > 900.0:
				_lab_finish()
		"bj_hijinks":
			_lab_hijinks(dt)
			if elapsed > 120.0:
				print("LAB bj_hijinks FAIL: stuck at step %d (phase %s, hand %d)" % [_lab.get("step", 0), phase, hand_n])
				game.get_tree().quit()


func _lab_finish() -> void:
	var played := 0
	for s in seats:
		played += 1 if s.chips != START_CHIPS or s.loan > 0 else 0
	var res := results_text()
	var winners := 0
	for a in awarded:
		if a[2] == "win":
			winners += 1
	var m := {"hands": hand_n, "t": snappedf(elapsed, 0.1), "winners": winners, "results_chars": res.length(), "stacks_moved": played}
	var bad := ""
	if phase != "done":
		bad = "the match never ended"
	elif winners == 0:
		bad = "no winner"
	if Net.lab == "bj_holecard":
		m.merge({"states": _lab.get("states", 0), "hidden_checks": _lab.get("hidden", 0), "reveals": _lab.get("reveals", 0), "leaks": _lab.get("leaks", 0)})
		if int(_lab.get("leaks", 0)) > 0 or int(_lab.get("hidden", 0)) == 0 or int(_lab.get("reveals", 0)) == 0:
			bad = "hole card leaked or never checked"
	if Net.lab == "bj_npcs":
		var npcs := 0
		for s in seats:
			npcs += 1 if s.npc >= 0 else 0
		m.merge({"npcs": npcs, "npc_stacks_moved": _lab.get("npc_moved", false), "winner_is_host": awarded.any(func(a): return a[2] == "win" and a[0] == 1)})
		if npcs != MIN_SEATS - 1 or not m.winner_is_host or not m.npc_stacks_moved:
			bad = "neighbours didn't fill in, or one of them won"
	print("LAB %s %s%s" % [Net.lab, ("FAIL: %s " % bad) if bad != "" else "", JSON.stringify(m)])
	_bots.clear()
	game.get_tree().quit()


## Every state that goes out: before the reveal, the dealer's second card must be -1 and her
## shown total must be the upcard's alone.
func _lab_check_state(st: Dictionary) -> void:
	_lab["states"] = int(_lab.get("states", 0)) + 1
	for t in tables.size():
		var real: Dictionary = tables[t]
		var pub: Dictionary = st.tb[t]
		if real.cards.size() < 2:
			continue
		if not real.revealed:
			_lab["hidden"] = int(_lab.get("hidden", 0)) + 1
			var d: Array = pub.d
			if d.size() != 2 or int(d[1]) != -1 or str(pub.dd) != Rules.describe([real.cards[0]]):
				_lab["leaks"] = int(_lab.get("leaks", 0)) + 1
		else:
			_lab["reveals"] = int(_lab.get("reveals", 0)) + 1


## --lab=bj_hijinks: the host gets up during a hand and goes through every trick:
## dumps a bot out of its chair, bumps Grandma (a card burns), peeks while she naps (only the
## host gets the card), gets caught when she wakes (fined), and sits back down.
func _lab_hijinks(dt: float) -> void:
	var L := _lab
	L["host_scripted"] = (L.get("step", 0) > 0 and L.get("step", 0) < 9) or (L.get("step", 0) == 0 and phase == "play")
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var step: int = L.get("step", 0)
	L["t"] = float(L.get("t", 0.0)) + dt
	var tb: Dictionary = tables[0]
	var press := func(b: int, aim: Vector3) -> void:
		# alternate press / release so every press is a fresh one
		L["in"] = {"m": Vector2.ZERO, "a": aim, "b": b if int(L.get("tick", 0)) % 2 == 0 else 0}
		game.inputs[1] = L["in"]
		L["tick"] = int(L.get("tick", 0)) + 1
	var go := func(n: int) -> void:
		print("hijinks step %d -> %d  phase=%s hand=%d t=%.1f" % [L.get("step", 0), n, phase, hand_n, elapsed])
		L["step"] = n
		L["t"] = 0.0
	match step:
		0:
			if phase == "play" and _has_live_hand(_seat_of(1)):
				tb.nap_in = 99.0
				if host.vehicle != null:
					host.vehicle.remove(host, false)
				go.call(1)
		1:   # stand next to Bot0's chair and slap it
			var s0 := _seat_of(900)
			var chair = game.entities.get(s0.chair)
			var spot: Vector3 = chair.global_position + seat_dir(s0.i) * 0.9
			respawn(host, Vector3(spot.x, 1.0, spot.z))
			host.facing = -seat_dir(s0.i)
			press.call(4, -seat_dir(s0.i))
			if int(st_dumps.get(1, 0)) > 0:
				L["dumped"] = true
				go.call(2)
			elif L.t > 3.0:
				go.call(2)
		2:   # slap Grandma
			var dp := dealer_pos(0)
			respawn(host, dp + Vector3(1.0, 1.0, 0.0))
			var aim: Vector3 = dp - host.global_position
			aim.y = 0
			press.call(4, aim.normalized())
			if int(st_burns.get(1, 0)) > 0:
				L["burned"] = Rules.name_of(tb.burn)
				go.call(3)
			elif L.t > 3.0:
				go.call(3)
		3:   # she naps: stand behind her
			L["in"] = {"m": Vector2.ZERO, "b": 0}
			if L.t < dt * 1.5:
				tb.nap = 1
				tb.nap_left = 3.0
				L["chips_before"] = _seat_of(1).chips
			var z := sneak_zone(0)
			respawn(host, z.get_center() + Vector3(0, -0.5, 0))
			if _peek_log.size() > 0:
				L["peek_to"] = _peek_log.map(func(e): return e[0])
				L["peek_card_ok"] = _lab_peek_seen == tb.cards[1]
			if tb.nap == 0:   # she woke up with us standing there
				L["caught"] = int(st_caught.get(1, 0)) > 0
				L["fined"] = _seat_of(1).chips < int(L.get("chips_before", 0))
				go.call(4)
			elif L.t > 6.0:
				go.call(4)
		4:   # back to the chair
			var s1 := _seat_of(1)
			var chair = game.entities.get(s1.chair)
			if L.t < 2.0:
				respawn(host, chair.global_position + seat_dir(s1.i) * 0.9 + Vector3.UP * 0.3)
				L["in"] = {"m": Vector2.ZERO, "b": 0}
			else:
				press.call(8, -seat_dir(s1.i))
			if _seated(s1):
				L["sat_back"] = true
				go.call(9)
			elif L.t > 5.0:
				go.call(9)
		9:
			L["hole_hidden_during"] = int(_lab.get("leaks", 0)) == 0
			var m := {}
			for k in ["dumped", "burned", "peek_to", "peek_card_ok", "caught", "fined", "sat_back"]:
				m[k] = L.get(k, false)
			var ok: bool = m.dumped and str(m.burned) != "" and m.burned is String and m.peek_to is Array and m.peek_to == [1] \
				and m.peek_card_ok and m.caught and m.fined and m.sat_back
			print("LAB bj_hijinks %s%s" % ["" if ok else "FAIL ", JSON.stringify(m)])
			_bots.clear()
			game.get_tree().quit()
			L["step"] = 10


var _lab_peek_seen := -2



# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Beside your own chair (spawn_point). Seated: you can't be stuck, and moving would break the seat.
func unstuck_allowed(p) -> String:
	if p.vehicle != null:
		return "You're in your chair: press Use to stand up first."
	return ""
