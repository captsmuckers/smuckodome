extends "res://scripts/modes/mode.gd"
## BACKYARD POKER: Texas Hold'em at a card table on the patio, dealt by Grandma.
##
## Not best of 3 (so this extends mode.gd, not round_mode.gd): one match of about 11 minutes.
## Everyone starts with the same play-chip stack (no real money, no Smuckbucks in or out). Blinds rise
## every 90 s; when the clock runs out the hand being played finishes and the chip leader wins
## (or the last player with chips). Bots fill the table to 6 seats; up to 12 people get their own seat.
##
## The poker is real and strict (games/poker/cards.gd: ranking, kickers, side pots, odd chips,
## short all-ins that don't reopen the betting). The hijinks sit on top and never touch the maths:
##  - Seated: hold {grab} (push toward a neighbour) to lean over and PEEK at one of their cards;
##    hold {sprint} to swap your worst card with one up your sleeve (the next card of the deck).
##    Grandma, the pit boss, sweeps the table with her reading-light glare: get caught and she
##    slaps you and fines you (the peek fine goes to your victim, the sleeve fine into the pot).
##  - Standing ({use} gets up; Grandma drags you back when it's your turn): slap someone's chair to
##    knock over their chip stack. The chips fly into the yard as real props: carry them to YOUR
##    chair to keep them. Busted? That's how you buy back in.
##  - Table chaos between hands: SPRINKLERS (everyone's first card is soaked see-through for a
##    hand), WIND GUST (the big stacks blow over), and Biscuit the dog steals the pot mid-hand
##    (grab him for a finder's fee). All-ins run out slowly, cards up, with odds on every hand.
##  - {slap} while seated: trash talk.
##
## Privacy: the server never sends anyone another player's hole cards until they are shown at a
## showdown (or soaked by the sprinkler, or peeked at by that player). --lab=poker_noleak checks it
## with a real second client.
##
## Labs: poker_eval (hand ranking + side pot unit tests), poker_cheats (hijinks keep the chips and
## the deck consistent), poker_noleak (a spy client never sees hole cards it shouldn't),
## poker_match (a full-length bot match lasts 10-15 minutes and ends with a winner).

const META := {
	"id": "poker",
	"name": "BACKYARD POKER",
	"type": "Free-for-all",
	"quick": false,
	"players": [1, 12],
	"author": "Claude",
	"format": "One ~11 minute match, not best of 3: most chips when the clock runs out wins.",
	"card": {
		"goal": "Texas Hold'em on the patio. Win everyone's chips, or have the most when the clock runs out.",
		"how": [
			"Your turn: move left/right picks FOLD / CHECK / RAISE / ALL IN, up/down sets the raise, {jump} confirms.",
			"Waiting: hold {grab} to peek at a neighbour, hold {sprint} to swap a card up your sleeve. Don't let Grandma see.",
			"{use} stand up. Slap a chair to spill their chips into the yard, carry chips to YOUR chair to keep them.",
		],
		"tip": "Grandma's reading light means she's watching. Cheat when it's pointed at your cousin.",
		"team": "Free-for-all",
	},
	"shot_cam": "6.5,6.5,7.5,0,0.6,0",
	"labs": ["poker_eval", "poker_cheats", "poker_noleak", "poker_match"],
}

const Cards = preload("res://games/poker/cards.gd")
const TableUI = preload("res://games/poker/table_ui.gd")
const Audio = preload("res://scripts/audio.gd")

# ------------------------------------------------------------------ the patio
const TABLE_R := 2.3
const TY := 0.88            # felt height
const RING := 3.05          # chairs
const GRANDMA_A := -PI * 0.5
const CARD_SIZE := Vector2(0.22, 0.30)
const BOARD_SIZE := Vector2(0.26, 0.355)
const COOLER := Vector3(6.5, 0, 3.5)

# ------------------------------------------------------------------ the rules
const START_CHIPS := 1000
const BLINDS := [[10, 20], [15, 30], [25, 50], [40, 80], [60, 120], [100, 200], [150, 300], [250, 500], [400, 800], [600, 1200], [1000, 2000]]
const MIN_SEATS := 6
const MAX_SEATS := 12
const BOT_BASE := 900
const GRANDMA_PID := 990
const PEEK_TIME := 1.5
const SWAP_TIME := 1.2
const GM_CONE := deg_to_rad(15.0)
const GM_TURN := 2.4        # rad/s
const BOT_NAMES := ["Uncle Sal", "Cousin Dee", "Mr. Henderson", "Big Linda", "Old Man Jenkins", "Aunt Rosa",
	"Neighbor Ned", "Coach Barb", "Skeeter", "Mitzi", "Doug", "Lil' Pete"]
const TRASH := [
	"I'm not bluffing. I'm 'strategically optimistic'.",
	"Grandma taught me this one.",
	"Nice cards. Shame about your face.",
	"I can smell fear. Or that's the grill.",
	"Fold now and I'll let you keep your dignity.",
	"Those chips look heavy. Let me help.",
	"I've been counting cards. I got to nine.",
	"You call that a raise? My lawn mower raises more.",
	"Read 'em and weep. Or just weep.",
	"This is my lucky lawn chair.",
	"I'd go all in, but I like watching you sweat.",
	"Is that a tell or do you need the bathroom?",
]

var turn_time := 18.0
var think := Vector2(0.9, 2.4)
var between_t := 3.0
var deal_t := 1.1
var show_t := 5.5
var runout_t := 2.4
var level_time := 90.0
var match_time := 660.0

# ------------------------------------------------------------------ server state
var seats: Array = []        # one Dictionary per seat (see _new_seat)
var grandma = null
var gm_chair = null
var hand_no := 0
var dealer := -1
var deck: Array = []
var board: Array = []
var stage := "between"       # between, bet, deal, runout, show, done
var stage_t := 0.0
var cur_bet := 0
var min_raise := 0
var actor := -1
var act_t := 0.0
var tid := 0                 # turn id (the client answers each turn once)
var level := 0
var sb := 10
var bb := 20
var clock := 0.0
var last_hand := false
var wet := false
var wet_next := false
var dead := 0                # cheat fines waiting in the pot
var house_in := 0            # chips the house added (finder's fees)
var lost := 0                # chips gone (a chip prop fell out of the world)
var start_total := 0
var result_text := ""
var ended := false
var loose := {}              # chip prop eid -> chips
var dog = null
var dog_target := Vector3.ZERO
var dog_t := 0.0
var dog_next := false
var event_cd := 2
var _gm_phi := PI * 0.5      # Grandma's gaze direction (angle in the xz plane)
var _gm_target := 0
var _gm_t := 1.0
var _gm_caught_t := 0.0
var _gm_hold := false        # labs: Grandma's gaze is placed by the lab
var _prev := {}              # pid -> buttons
var _send_t := 0.0
var _dirty := true
var _cans: Array = []
var _order: Array = []       # seats from the dealer's left this hand
var _hist := {}              # hand_no -> {"cards": {seat: [[c,c],...]}, "shown": {seat: true}, "wet": bool}
var _bot_seq := 0
# awards
var biggest := {}
var caught := {}
var sneaky := {}
var scavenged := {}
var dog_saves := {}
var hands_won := {}
var final_chips := {}

# ------------------------------------------------------------------ client state
var _cs := {}                # the latest table state the server sent me
var _ui = null
var _vis: Node3D = null
var _vn := 0
var _sv: Array = []          # per seat visuals
var _comm: Array = []
var _pot_mm: MultiMeshInstance3D = null
var _pot_l: Label3D = null
var _btn: Node3D = null
var _ring: MeshInstance3D = null
var _ring_l: Label3D = null
var _cone: Node3D = null
var _cone_mat: StandardMaterial3D = null
var _mats := {}
var _tex: Texture2D = null
var _chip_mesh: CylinderMesh = null
var _anim_t := 0.0
var _spy := {"hole": {}, "seen": [], "packets": 0, "pk": 0}


func _init() -> void:
	title = META.name
	cam_dist = 5.5
	cam_pitch = -30.0
	spawn_center = Vector3(0, 1.2, 5.0)
	allow_place = true


# ================================================================== geometry (everyone)

static func seat_angle(i: int, n: int) -> float:
	return GRANDMA_A + TAU * float(i + 1) / float(n + 1)


static func dir_of(a: float) -> Vector3:
	return Vector3(cos(a), 0, sin(a))


## Yaw that makes -Z point from angle a toward the middle of the table.
static func face_yaw(a: float) -> float:
	var d := -dir_of(a)
	return atan2(-d.x, -d.z)


static func right_of(a: float) -> Vector3:
	return (-dir_of(a)).cross(Vector3.UP)


static func chair_pos(i: int, n: int) -> Vector3:
	return dir_of(seat_angle(i, n)) * RING


# ================================================================== the level (everyone)

func build_static() -> void:
	wall_in(Vector3(-20, -3, -20), Vector3(20, 0, 20))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(40, 1, 40), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(12, 12), 7, "nwe")
	Build.fence_wall(self, Vector3(24, 1.2, 0.2), Vector3(0, 0.6, -12))
	Build.fence_wall(self, Vector3(0.2, 1.2, 24), Vector3(-12, 0.6, 0))
	Build.fence_wall(self, Vector3(0.2, 1.2, 24), Vector3(12, 0.6, 0))
	Build.fence_wall(self, Vector3(24, 1.2, 0.2), Vector3(0, 0.6, 12))
	# the house's back wall and patio
	Build.box(self, Vector3(16, 4.5, 0.4), Vector3(0, 2.25, -8.5), Color(0.86, 0.78, 0.66))
	Build.box(self, Vector3(1.4, 2.3, 0.1), Vector3(0, 1.15, -8.27), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(2.0, 1.2, 0.1), Vector3(-4, 2.0, -8.27), Color(0.6, 0.8, 0.95), Vector3.ZERO, false)
	Build.box(self, Vector3(2.0, 1.2, 0.1), Vector3(4, 2.0, -8.27), Color(0.6, 0.8, 0.95), Vector3.ZERO, false)
	Build.box(self, Vector3(14, 0.06, 13), Vector3(0, 0.03, -1.5), Color(0.72, 0.7, 0.66), Vector3.ZERO, false)
	# the card table: wooden rim, green felt, one fat leg
	Build.cyl(self, 0.35, 0.8, Vector3(0, 0.4, 0), DARK_WOOD)
	Build.cyl(self, TABLE_R, 0.1, Vector3(0, TY - 0.06, 0), WOOD)
	Build.cyl(self, TABLE_R - 0.16, 0.03, Vector3(0, TY - 0.01, 0), Color(0.12, 0.45, 0.24), Vector3.ZERO, false)
	Build.label(self, "BACKYARD POKER\nhouse rules: Grandma's", Vector3(0, 3.9, -8.2), 70, Color(1, 0.9, 0.5), false)
	# string lights on four poles
	var poles := [Vector3(-5.5, 0, -5.5), Vector3(5.5, 0, -5.5), Vector3(5.5, 0, 5.0), Vector3(-5.5, 0, 5.0)]
	for i in poles.size():
		var p: Vector3 = poles[i]
		Build.cyl(self, 0.07, 3.2, p + Vector3(0, 1.6, 0), DARK_WOOD)
		var q: Vector3 = poles[(i + 1) % poles.size()]
		for k in 9:
			var t := (k + 0.5) / 9.0
			var at := p.lerp(q, t) + Vector3(0, 3.0 - sin(t * PI) * 0.45, 0)
			var bulb := Build.cyl(self, 0.06, 0.12, at, [Color(1, 0.4, 0.3), Color(1, 0.85, 0.3), Color(0.4, 0.8, 1), Color(0.6, 1, 0.5)][(i + k) % 4], Vector3.ZERO, false)
			if not Net.dedicated and k % 3 == 1:
				var l := OmniLight3D.new()
				l.light_color = Color(1, 0.85, 0.6)
				l.light_energy = 0.6
				l.omni_range = 4.0
				bulb.add_child(l)
		Build.model(self, "holiday/lights-colored", p.lerp(q, 0.5) + Vector3(0, 2.7, 0), Vector3(p.distance_to(q) * 0.5, 0.4, 0.3), rad_to_deg(atan2(-(q - p).z, (q - p).x)))
	# the cooler and the grill
	Build.box(self, Vector3(1.0, 0.6, 0.6), COOLER + Vector3(0, 0.3, 0), Color(0.2, 0.45, 0.85))
	Build.box(self, Vector3(1.04, 0.12, 0.64), COOLER + Vector3(0, 0.64, 0), Color(0.95, 0.95, 0.95))
	Build.cyl(self, 0.45, 0.5, Vector3(-6.5, 0.95, 2.5), BLACK)
	Build.cyl(self, 0.05, 0.7, Vector3(-6.5, 0.35, 2.5), Color(0.3, 0.3, 0.3))
	Build.model(self, "furniture/loungeChair", Vector3(-7, 0, -3), Vector3(1.0, 0.8, 1.8), 70)
	Build.model(self, "furniture/pottedPlant", Vector3(-6.5, 0, -7.5), Vector3(0.7, 1.2, 0.7))
	Build.model(self, "furniture/pottedPlant", Vector3(6.5, 0, -7.5), Vector3(0.7, 1.2, 0.7))
	Build.model(self, "nature/tree_oak", Vector3(8.5, 0, -2), Vector3(4, 6, 4))
	if not Net.dedicated:
		_tex = Cards.atlas()
		_ui = TableUI.new(self)
		add_child(_ui)


func spawn_point(_pid: int, idx: int) -> Vector3:
	return Vector3(-3.0 + (idx % 6) * 1.2, 1.2, 5.0 + (idx / 6) * 1.2)


# ================================================================== server: setup

func _lab_speed() -> bool:
	return Net.lab != "" and Net.lab != "poker_match"


func _auto(s: Dictionary) -> bool:
	return bool(s.bot) or Net.lab != ""


func server_start() -> void:
	if _lab_speed():
		turn_time = 3.0
		think = Vector2(0.02, 0.08)
		between_t = 0.3
		deal_t = 0.15
		show_t = 0.4
		runout_t = 0.3
		level_time = 12.0
		match_time = 160.0
		if Net.lab == "poker_noleak":
			think = Vector2(0.15, 0.3)
			between_t = 1.0
			show_t = 1.0
			match_time = 9999.0
	elif Net.short_rounds:
		level_time = 30.0
		match_time = 180.0
	if Net.lab == "poker_eval":
		_lab_eval()
		return
	var humans: Array = Net.players.keys()
	humans.sort()
	var n := clampi(maxi(MIN_SEATS, humans.size()), 2, MAX_SEATS)
	var spots: Array = []
	for k in humans.size():
		spots.append(int(round(float(k) * n / maxf(humans.size(), 1.0))) % n)
	for i in n:
		var s := _new_seat()
		var h := spots.find(i)
		if h >= 0 and h < humans.size():
			s.pid = humans[h]
			s.name = Net.players[humans[h]].name
		else:
			_make_bot(s)
		seats.append(s)
	for i in n:
		var a := seat_angle(i, n)
		var chair = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, face_yaw(a)), chair_pos(i, n) + Vector3(0, 0.45, 0)),
			{"kind": "chair", "no_drive": true, "no_exit": true, "model": "furniture/chair", "color": Color(0.55, 0.35, 0.2)})
		_freeze_chair(chair, i)
		seats[i].chair = chair
		seats[i].chips = START_CHIPS
		if seats[i].bot:
			_spawn_bot_body(i)
	gm_chair = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, face_yaw(GRANDMA_A)), dir_of(GRANDMA_A) * RING + Vector3(0, 0.45, 0)),
		{"kind": "chair", "no_drive": true, "no_exit": true, "model": "furniture/chair", "color": Color(0.6, 0.3, 0.5)})
	_freeze_chair(gm_chair, -1)
	grandma = game.spawn("player", gm_chair.global_position + Vector3.UP, {"peer": GRANDMA_PID, "name": "Grandma (pit boss)",
		"color": Color(0.85, 0.6, 0.9), "look": "character-female-f"})
	gm_chair.driver = grandma
	grandma.seat_in(gm_chair)
	start_total = START_CHIPS * n
	_stock_cans()
	stage = "between"
	stage_t = 2.0
	if Net.lab == "poker_noleak":
		_spawn_spy()


func _new_seat() -> Dictionary:
	return {"pid": 0, "bot": false, "name": "", "chips": 0, "chair": null, "cards": [], "live": false, "fold": false,
		"allin": false, "bet": 0, "tot": 0, "acted": false, "lock": false, "last": "", "peek_t": 0.0, "peek_to": -1,
		"swap_t": 0.0, "swapped": false, "tt": "", "tt_t": 0.0, "tt_cd": 0.0, "wob": 0, "jolt": 0.0, "lean": 0.0,
		"lean_dir": Vector3.ZERO, "think": 0.0, "peeks": {}, "shown": false, "eq": -1.0, "slap_cd": 0.0,
		"pers": {"aggr": randf_range(0.2, 0.8), "bluff": randf_range(0.03, 0.12), "loose": randf_range(-0.04, 0.06)},
		"bot_peek": 0.0, "cheat_cd": 0.0, "note": "", "nid": 0, "timeouts": 0}


func _make_bot(s: Dictionary) -> void:
	_bot_seq += 1
	s.bot = true
	s.pid = BOT_BASE + _bot_seq
	s.name = BOT_NAMES[(_bot_seq - 1) % BOT_NAMES.size()]


func _freeze_chair(chair, si: int) -> void:
	chair.freeze = true
	chair.set("action_cd", 1e9)   # a seated Slap is trash talk, not a chair boost
	chair.set_meta("poker_seat", si)


func _spawn_bot_body(si: int) -> void:
	var s: Dictionary = seats[si]
	var p = game.spawn("player", s.chair.global_position + Vector3.UP, {"peer": s.pid, "name": s.name,
		"color": Color.from_hsv(fmod(si * 0.31, 1.0), 0.55, 0.9), "look": ""})
	_sit(si, p)


func _stock_cans() -> void:
	var live: Array = []
	for e in _cans:
		if is_instance_valid(e):
			live.append(e)
	_cans = live
	while _cans.size() < 5:
		var k := _cans.size()
		_cans.append(game.spawn("prop", COOLER + Vector3(-0.4 + k * 0.2, 0.85, 0), {"name": "Soda", "parts": [
			{"shape": "cyl", "radius": 0.06, "height": 0.2, "color": [Color(0.9, 0.2, 0.2), Color(0.2, 0.5, 0.9), Color(0.3, 0.8, 0.3)][k % 3]}],
			"mass": 0.4, "fragility": 0.0, "model": "food/soda-can"}))


func _body(si: int):
	var s: Dictionary = seats[si]
	var p = game.players_by_peer.get(s.pid)
	return p if p != null and is_instance_valid(p) else null


func _seated(si: int) -> bool:
	var p = _body(si)
	return p != null and p.vehicle == seats[si].chair


func _sit(si: int, p = null) -> void:
	if p == null:
		p = _body(si)
	if p == null:
		return
	var chair = seats[si].chair
	if p.vehicle == chair:
		return
	if p.vehicle != null and is_instance_valid(p.vehicle):
		p.vehicle.remove(p, false)
	chair.driver = p
	p.seat_in(chair)
	_dirty = true


func _stand(si: int) -> void:
	var p = _body(si)
	if p == null or p.vehicle != seats[si].chair:
		return
	seats[si].chair.remove(p, false)
	var a := seat_angle(si, seats.size())
	p.global_transform = Transform3D(Basis(), dir_of(a) * (RING + 1.0) + Vector3.UP * 1.0)
	p.linear_velocity = Vector3.ZERO
	seats[si].peek_t = 0.0
	seats[si].swap_t = 0.0
	_dirty = true


## A person joined (or the host spawned): their seat, a bot's seat, or the rail.
func on_player_spawned(p) -> void:
	if p.peer_id == GRANDMA_PID or p.peer_id >= BOT_BASE and p.peer_id < BOT_BASE + 200:
		return
	for i in seats.size():
		if seats[i].pid == p.peer_id:
			_sit(i, p)
			return
	for i in seats.size():
		var s: Dictionary = seats[i]
		if s.bot:
			var old = _body(i)
			var was: String = s.name
			s.bot = false
			s.pid = p.peer_id
			s.name = p.pname
			if old != null:
				s.chair.driver = null
				game.despawn(old.eid)
			_sit(i, p)
			game.announce("%s takes over %s's seat (and chips)" % [p.pname, was])
			return
	game.announce("%s joins the rail: the table is full. Heckle away!" % p.pname)


func on_player_fell(p) -> void:
	respawn(p, Vector3(randf_range(-2, 2), 1.5, 5.5))


## Someone left: a bot keeps their seat warm (and their chips).
func _check_leavers() -> void:
	for i in seats.size():
		var s: Dictionary = seats[i]
		if s.bot or Net.players.has(s.pid):
			continue
		if s.pid == 0:
			continue
		var nm: String = s.name
		_bot_seq += 1
		s.bot = true
		s.pid = BOT_BASE + 100 + _bot_seq
		s.name = nm + " (bot)"
		_spawn_bot_body(i)
		_dirty = true


func pname_of(pid: int) -> String:
	if pid == GRANDMA_PID:
		return "Grandma"
	for s in seats:
		if s.pid == pid:
			return s.name
	return super.pname_of(pid)


# ================================================================== server: the loop

func server_tick(dt: float) -> void:
	if ended or seats.is_empty():
		return
	clock += dt
	if not last_hand and clock >= match_time:
		last_hand = true
		game.announce("TIME! This is the LAST HAND.", true)
	_lab_tick(dt)
	_grandma_tick(dt)
	_seat_inputs(dt)
	_check_leavers()
	_loose_tick()
	_dog_tick(dt)
	_bots_tick(dt)
	stage_t -= dt
	match stage:
		"between":
			if stage_t <= 0.0:
				_start_hand()
		"bet":
			act_t -= dt
			if act_t <= 0.0:
				_timeout()
		"deal":
			if stage_t <= 0.0:
				_deal_street()
		"runout":
			if stage_t <= 0.0:
				_runout_step()
		"show":
			if stage_t <= 0.0:
				_end_hand()
	_send_t -= dt
	if _send_t <= 0.0 or (_dirty and _send_t < 0.2):
		_send_t = 0.3
		_dirty = false
		_broadcast()


func is_over() -> bool:
	return ended


func _live(i: int) -> bool:
	var s: Dictionary = seats[i]
	return s.live and not s.fold


func _can_act(i: int) -> bool:
	var s: Dictionary = seats[i]
	return s.live and not s.fold and not s.allin


func _count(f: Callable) -> int:
	var n := 0
	for i in seats.size():
		if f.call(i):
			n += 1
	return n


func _next_where(from: int, f: Callable) -> int:
	var n := seats.size()
	for k in range(1, n + 1):
		var j := (from + k) % n
		if f.call(j):
			return j
	return -1


func _pot_total() -> int:
	var t := dead
	for s in seats:
		t += int(s.tot)
	return t


func chip_total() -> int:
	var t := _pot_total()
	for s in seats:
		t += int(s.chips)
	for e in loose:
		t += int(loose[e])
	return t


func conserved() -> bool:
	return chip_total() + lost == start_total + house_in


func _start_hand() -> void:
	for s in seats:
		s.cards = []
		s.live = false
		s.shown = false
		s.eq = -1.0
		s.bet = 0
		s.tot = 0
		s.last = ""
	board = []
	if Net.lab == "poker_noleak":   # (this lab needs a long game: busted bots rebuy)
		for s in seats:
			if int(s.chips) <= 0:
				s.chips = START_CHIPS
				house_in += START_CHIPS
	var alive := _count(func(i): return int(seats[i].chips) > 0)
	if alive < 2 or last_hand:
		_finish()
		return
	hand_no += 1
	var lv := mini(int(clock / level_time), BLINDS.size() - 1)
	if lv != level:
		level = lv
		game.announce("BLINDS UP: %d / %d" % BLINDS[level], true)
	sb = BLINDS[level][0]
	bb = BLINDS[level][1]
	wet = wet_next
	wet_next = false
	dead = 0
	deck = Cards.new_deck()
	for s in seats:
		s.live = int(s.chips) > 0
		s.fold = false
		s.allin = false
		s.acted = false
		s.lock = false
		s.peeks = {}
		s.swapped = false
		s.peek_t = 0.0
		s.swap_t = 0.0
	dealer = _next_where(dealer, func(i): return seats[i].live)
	_order.clear()
	for k in range(1, seats.size() + 1):
		var j := (dealer + k) % seats.size()
		if seats[j].live:
			_order.append(j)
	for r in 2:
		for j in _order:
			seats[j].cards.append(deck.pop_back())
	var h := {"cards": {}, "shown": {}, "wet": wet}
	for j in _order:
		h.cards[j] = [seats[j].cards.duplicate()]
	_hist[hand_no] = h
	var heads_up := _order.size() == 2
	var sb_i := dealer if heads_up else _next_where(dealer, func(i): return seats[i].live)
	var bb_i := _next_where(sb_i, func(i): return seats[i].live)
	_post(sb_i, sb, "SB")
	_post(bb_i, bb, "BB")
	cur_bet = bb
	min_raise = bb
	dog_next = false
	event_cd -= 1
	if event_cd <= 0 and hand_no >= 2 and randf() < _event_odds() and dog == null:
		dog_next = true
		event_cd = 3
	if wet:
		game.announce("The cards are SOAKED: everyone's first card shows through!", true)
	game.fx("poof", Vector3(0, TY + 0.3, 0), 0.4)
	stage = "bet"
	_advance(bb_i)


func _event_odds() -> float:
	return 1.0 if Net.lab == "poker_cheats" else 0.22


func _post(i: int, amt: int, tag: String) -> void:
	var s: Dictionary = seats[i]
	var a := mini(amt, int(s.chips))
	s.chips -= a
	s.bet += a
	s.tot += a
	s.last = "%s %d" % [tag, a]
	if int(s.chips) == 0:
		s.allin = true
		s.last = "ALL IN %d" % a


## After seat `last_i` acted (or the blinds went in): next player, next street, or the hand is over.
func _advance(last_i: int) -> void:
	_dirty = true
	if _count(_live) == 1:
		_win_uncontested(_next_where(-1, _live))
		return
	if _round_done():
		_end_street()
		return
	var nx := _next_where(last_i, func(i): return _can_act(i) and (not seats[i].acted or int(seats[i].bet) < cur_bet))
	if nx < 0:
		_end_street()
		return
	_set_actor(nx)


func _round_done() -> bool:
	var who: Array = []
	for i in seats.size():
		if _can_act(i):
			who.append(i)
	if who.is_empty():
		return true
	if who.size() == 1:
		var s: Dictionary = seats[who[0]]
		var others_max := 0
		for i in seats.size():
			if i != who[0] and _live(i):
				others_max = maxi(others_max, int(seats[i].bet))
		if int(s.bet) >= others_max and (s.acted or int(s.bet) >= cur_bet):
			return true
	for i in who:
		if not seats[i].acted or int(seats[i].bet) < cur_bet:
			return false
	return true


func _set_actor(i: int) -> void:
	actor = i
	tid += 1
	var s: Dictionary = seats[i]
	act_t = turn_time
	s.think = randf_range(think.x, think.y)
	if not s.bot and not _seated(i) and _body(i) != null:
		_sit(i)
		game.announce("Grandma drags %s back to the table. Your turn, dear." % s.name)
	_dirty = true


func options_for(i: int) -> Dictionary:
	var s: Dictionary = seats[i]
	var to_call := mini(cur_bet - int(s.bet), int(s.chips))
	var max_to := int(s.bet) + int(s.chips)
	var can_raise: bool = not s.lock and max_to > cur_bet
	var min_to := mini(cur_bet + min_raise, max_to)
	return {"call": to_call, "min": min_to, "max": max_to, "raise": can_raise, "cb": cur_bet, "stack": int(s.chips), "mine": int(s.bet)}


## A betting action from seat i. kind: fold, check, call, raise (to `to`, this street's total), allin.
## Returns false if it isn't allowed (and nothing happens).
func act(i: int, kind: String, to := 0) -> bool:
	if stage != "bet" or i != actor or i < 0:
		return false
	var s: Dictionary = seats[i]
	var to_call := cur_bet - int(s.bet)
	match kind:
		"fold":
			s.fold = true
			s.last = "FOLD"
		"check":
			if to_call > 0:
				return false
			s.last = "CHECK"
		"call":
			if to_call <= 0:
				s.last = "CHECK"
			else:
				_put(i, mini(to_call, int(s.chips)))
				s.last = "ALL IN %d" % int(s.bet) if s.allin else "CALL %d" % int(s.bet)
		"raise", "allin":
			var max_to := int(s.bet) + int(s.chips)
			var target := max_to if kind == "allin" else clampi(to, cur_bet + min_raise, max_to)
			if target <= cur_bet or s.lock:
				return act(i, "call")   # (after a short all-in you may only call or fold)
			var was := cur_bet
			_put(i, target - int(s.bet))
			var raise_by := target - was
			if raise_by >= min_raise:
				min_raise = raise_by
				for j in seats.size():
					if j != i and _can_act(j):
						seats[j].acted = false
						seats[j].lock = false
			else:
				for j in seats.size():   # a short all-in: callers must answer, but can't re-raise
					if j != i and _can_act(j) and seats[j].acted:
						seats[j].acted = false
						seats[j].lock = true
			cur_bet = target
			if s.allin:
				s.last = "ALL IN %d" % target
			else:
				s.last = ("BET %d" if was == 0 else "RAISE %d") % target
		_:
			return false
	s.acted = true
	s.lock = false
	if not s.bot:
		s.timeouts = 0
	actor = -1
	Audio.at("click", Vector3.ZERO)
	_advance(i)
	return true


func _put(i: int, a: int) -> void:
	var s: Dictionary = seats[i]
	a = clampi(a, 0, int(s.chips))
	s.chips -= a
	s.bet += a
	s.tot += a
	if int(s.chips) == 0:
		s.allin = true
	game.fx("poof", _bet_spot(i), 0.15)


func _timeout() -> void:
	if actor < 0:
		return
	var s: Dictionary = seats[actor]
	s.timeouts += 1
	var i := actor
	if cur_bet - int(s.bet) <= 0:
		act(i, "check")
	else:
		act(i, "fold")
	game.announce("%s took too long (%s)" % [s.name, seats[i].last.to_lower()])


func _end_street() -> void:
	actor = -1
	for s in seats:
		s.bet = 0
		s.acted = false
		s.lock = false
		if not (s.fold or s.allin):
			s.last = ""
	cur_bet = 0
	min_raise = bb
	if board.size() >= 5:
		_showdown()
		return
	if _count(_can_act) <= 1:
		stage = "runout"
		stage_t = runout_t
		for i in seats.size():
			if _live(i):
				seats[i].shown = true
				_hist[hand_no].shown[i] = true
		_update_equity()
		game.announce("ALL IN! Cards up!", true)
		_dirty = true
		return
	stage = "deal"
	stage_t = deal_t


func _deal_one_street() -> void:
	deck.pop_back()   # burn
	var n := 3 if board.is_empty() else 1
	for k in n:
		board.append(deck.pop_back())
	var names := {3: "THE FLOP", 4: "THE TURN", 5: "THE RIVER"}
	var cl: Array = []
	for c in board.slice(board.size() - n):
		cl.append(Cards.short(c))
	game.announce("%s: %s" % [names[board.size()], "  ".join(PackedStringArray(cl))], stage == "runout")
	game.fx("poof", Vector3(0, TY + 0.2, 0), 0.3)
	if board.size() == 3 and dog_next and dog == null:
		_dog_start()


func _deal_street() -> void:
	_deal_one_street()
	stage = "bet"
	_dirty = true
	var first := _next_where(dealer, _can_act)
	if first < 0 or _round_done():
		_end_street()
		return
	_set_actor(first)


func _runout_step() -> void:
	if board.size() >= 5:
		_showdown()
		return
	_deal_one_street()
	_update_equity()
	stage_t = runout_t * (1.4 if board.size() == 5 else 1.0)
	_dirty = true


func _update_equity() -> void:
	var idx: Array = []
	var hands: Array = []
	for i in seats.size():
		if _live(i):
			idx.append(i)
			hands.append(seats[i].cards)
	var eq := Cards.equity_known(hands, board, 300)
	for k in idx.size():
		seats[idx[k]].eq = eq[k]


func _showdown() -> void:
	actor = -1
	var scores := {}
	var folded := {}
	var contrib := {}
	for i in seats.size():
		var s: Dictionary = seats[i]
		if int(s.tot) > 0:
			contrib[i] = int(s.tot)
		if s.live and s.fold:
			folded[i] = true
		if _live(i):
			scores[i] = Cards.eval(s.cards + board)
			s.shown = true
			_hist[hand_no].shown[i] = true
	var pots := Cards.build_pots(contrib, folded)
	if dead > 0:
		if pots.is_empty():
			pots.append({"amount": 0, "eligible": scores.keys()})
		pots[0].amount += dead
		dead = 0
	var won := Cards.distribute(pots, scores, _order)
	var parts: Array = []
	var top := 0
	for i in won:
		seats[i].chips += int(won[i])
		top = maxi(top, int(won[i]))
	for s in seats:
		s.tot = 0
		s.eq = -1.0
	var ids := won.keys()
	ids.sort_custom(func(a, b): return int(won[a]) > int(won[b]))
	for i in ids:
		var s: Dictionary = seats[i]
		var net := int(won[i])
		if _live(i):
			s.last = "WINS %d" % net
			parts.append("%s wins %d with %s" % [s.name, net, Cards.describe(int(scores[i]))])
			_stat(hands_won, s.pid, 1)
			if int(biggest.get(s.pid, 0)) < net:
				biggest[s.pid] = net
		else:
			s.last = "BACK %d" % net
	result_text = "   ".join(PackedStringArray(parts))
	if not parts.is_empty():
		game.announce(result_text if result_text.length() < 90 else parts[0], result_text.length() <= 40)
	Audio.at("jingle", Vector3.ZERO)
	stage = "show"
	stage_t = show_t + 1.5
	_dirty = true


func _win_uncontested(i: int) -> void:
	actor = -1
	var t := _pot_total()
	var s: Dictionary = seats[i]
	s.chips += t
	for x in seats:
		x.tot = 0
		x.bet = 0
	dead = 0
	s.last = "WINS %d" % t
	result_text = "%s wins %d (everyone folded)" % [s.name, t]
	_stat(hands_won, s.pid, 1)
	if int(biggest.get(s.pid, 0)) < t:
		biggest[s.pid] = t
	game.announce(result_text)
	stage = "show"
	stage_t = show_t
	_dirty = true


func _end_hand() -> void:
	if dog != null:
		_dog_end("Biscuit brings the pot back. It's a bit slobbery.")
	stage = "between"
	stage_t = between_t
	for s in seats:
		s.fold = false
		s.allin = false
		s.peeks = {}
	actor = -1
	if not conserved():
		push_warning("poker: chips not conserved (%d + %d lost vs %d + %d)" % [chip_total(), lost, start_total, house_in])
	_table_chaos()
	_dirty = true


func _stat(d: Dictionary, pid: int, n: int) -> void:
	d[pid] = int(d.get(pid, 0)) + n


func _finish() -> void:
	stage = "done"
	ended = true
	actor = -1
	for i in seats.size():
		final_chips[seats[i].pid] = int(seats[i].chips)
	_dirty = true
	_broadcast()
	if Net.lab == "smoke":
		var sm := {"hands": hand_no, "winners": match_winners().size(), "t": snappedf(clock, 0.1),
			"results_chars": results_text().length(), "conserved": conserved()}
		print("LAB smoke %s%s" % ["" if conserved() and hand_no >= 3 else "FAIL ", JSON.stringify(sm)])
		game.get_tree().quit()
	if Net.lab == "poker_match":
		var m := {"hands": hand_no, "minutes": snappedf(clock / 60.0, 0.1), "winners": match_winners().size(), "conserved": conserved(), "level": level}
		var ok: bool = m.minutes >= 3.0 and m.minutes <= 15.5 and m.winners >= 1 and m.conserved
		print("LAB poker_match %s%s" % ["" if ok else "FAIL ", JSON.stringify(m)])
		game.get_tree().quit()


func match_winners() -> Array:
	var best := 0
	for s in seats:
		best = maxi(best, int(s.chips))
	var out: Array = []
	if best <= 0:
		return out
	for s in seats:
		if int(s.chips) == best:
			out.append(s.pid)
	return out


func results_text() -> String:
	var w := match_winners()
	var lines: Array = []
	var names: Array = []
	for pid in w:
		names.append(pname_of(pid))
	var alive := _count(func(i): return int(seats[i].chips) > 0)
	if w.is_empty():
		lines.append("Nobody won. Grandma keeps the chips.")
	else:
		lines.append("WINNER: %s with %d chips%s" % [", ".join(PackedStringArray(names)), int(final_chips.get(w[0], 0)),
			"  (last one standing)" if alive == 1 else ""])
	note_all(w, "Backyard Poker winner")
	lines.append("")
	var order: Array = range(seats.size())
	order.sort_custom(func(a, b): return int(seats[a].chips) > int(seats[b].chips))
	for k in order.size():
		var s: Dictionary = seats[order[k]]
		lines.append("%d. %s  %d" % [k + 1, s.name, int(s.chips)])
	lines.append("")
	award(lines, biggest, "Biggest pot: %s (%d chips)")
	award(lines, sneaky, "Sleight of hand: %s (%d clean cheats)")
	award(lines, scavenged, "Lawn scavenger: %s (%d chips off the grass)")
	award(lines, dog_saves, "Dog whisperer: %s (%d pot rescues)")
	award(lines, caught, "Grandma's naughty list: %s (caught %d times)", "shame")
	return "\n".join(PackedStringArray(lines))


func hud() -> Dictionary:
	var lines: Array = []
	if seats.is_empty():
		return {"title": title, "timer": -1.0, "lines": lines}
	lines.append("Hand %d   ·   Blinds %d / %d" % [hand_no, sb, bb])
	if last_hand:
		lines.append("LAST HAND!")
	else:
		var nxt := (level + 1) * level_time - clock
		if level < BLINDS.size() - 1:
			lines.append("Blinds up in %d:%02d  (%d / %d)" % [int(nxt) / 60, int(nxt) % 60, BLINDS[level + 1][0], BLINDS[level + 1][1]])
	lines.append("Pot %d" % _pot_total())
	var order: Array = range(seats.size())
	order.sort_custom(func(a, b): return int(seats[a].chips) + int(seats[a].tot) > int(seats[b].chips) + int(seats[b].tot))
	var top: Array = []
	for k in mini(4, order.size()):
		var s: Dictionary = seats[order[k]]
		top.append("%s %d" % [s.name, int(s.chips) + int(s.tot)])
	lines.append("Chips: " + "  ·  ".join(PackedStringArray(top)))
	if result_text != "" and stage in ["show", "between"]:
		lines.append(result_text)
	return {"title": title, "timer": -1.0 if last_hand else maxf(0.0, match_time - clock), "lines": lines, "center": ""}


# ================================================================== bots

func _bots_tick(dt: float) -> void:
	for i in seats.size():
		var s: Dictionary = seats[i]
		if not s.bot:
			continue
		s.tt_cd = maxf(0.0, float(s.tt_cd) - dt)
		# a little hijinks: lean over for a peek now and then, trash talk after big moments
		if stage == "bet" and actor != i and _live(i) and float(s.bot_peek) <= 0.0 and randf() < dt * 0.006 and Net.lab != "poker_cheats":
			s.bot_peek = PEEK_TIME + 0.2
	if stage != "bet" or actor < 0:
		return
	var a: Dictionary = seats[actor]
	if not _auto(a):
		return
	a.think = float(a.think) - dt
	if float(a.think) > 0.0:
		return
	var d := bot_decide(actor)
	var who := actor
	act(who, d[0], d[1])
	if d[0] in ["raise", "allin"] and randf() < 0.25:
		_trash(who)


## Hand strength (simulated equity) + pot odds + a personality with some bluffing.
func bot_decide(i: int) -> Array:
	var s: Dictionary = seats[i]
	var o := options_for(i)
	var to_call: int = o["call"]
	var pot := _pot_total()
	var n_opp := clampi(_count(_live) - 1, 1, 4)
	var e := Cards.equity(s.cards, board, n_opp, 110)
	var fair := 1.0 / (n_opp + 1)
	var strength := e / fair
	var pers: Dictionary = s.pers
	var odds := float(to_call) / float(pot + to_call) if to_call > 0 else 0.0
	var r := randf()
	var stack := int(s.chips)
	var short := stack <= bb * 8
	if short and strength > 1.25 and o["raise"]:
		return ["allin", 0]
	if to_call == 0:
		if o["raise"] and (strength > 1.7 - float(pers.aggr) * 0.4 or r < float(pers.bluff)):
			return ["raise", int(o["cb"]) + maxi(bb, int(pot * randf_range(0.45, 0.9)))]
		return ["check", 0]
	if o["raise"] and strength > 2.1 - float(pers.aggr) * 0.4 and r < 0.75:
		return ["raise", int(o["cb"]) + maxi(min_raise, int(pot * randf_range(0.6, 1.0)))]
	if e + float(pers.loose) > odds + 0.03 or (to_call <= bb and strength > 0.85):
		return ["call", 0]
	if o["raise"] and r < float(pers.bluff) * 0.5 and to_call < stack / 5:
		return ["raise", int(o["cb"]) + maxi(min_raise, int(pot * 0.8))]
	return ["fold", 0]


# ================================================================== seats: cheats, standing, trash talk

func _seat_inputs(dt: float) -> void:
	for i in seats.size():
		var s: Dictionary = seats[i]
		s.jolt = maxf(0.0, float(s.jolt) - dt)
		s.tt_t = maxf(0.0, float(s.tt_t) - dt)
		s.slap_cd = maxf(0.0, float(s.slap_cd) - dt)
		s.cheat_cd = maxf(0.0, float(s.cheat_cd) - dt)
		var b := 0
		var m := Vector2.ZERO
		var pressed := 0
		if s.bot:
			s.bot_peek = maxf(0.0, float(s.bot_peek) - dt)
			if float(s.bot_peek) > 0.0:
				b = 2
		elif not _auto(s):
			var inp: Dictionary = game.inputs.get(s.pid, {})
			b = int(inp.get("b", 0))
			m = inp.get("m", Vector2.ZERO)
			pressed = b & ~int(_prev.get(s.pid, 0))
			_prev[s.pid] = b
		elif Net.lab == "poker_cheats":
			b = int(s.get("lab_b", 0))
			m = s.get("lab_m", Vector2.ZERO)
		var my_turn := stage == "bet" and actor == i
		var p = _body(i)
		var seated: bool = p != null and p.vehicle == s.chair
		var want_peek := false
		var want_swap := false
		if seated:
			if (pressed & 8) and not my_turn:
				_stand(i)
				continue
			if pressed & 4:
				_trash(i)
			want_peek = (b & 2) != 0 and not my_turn
			want_swap = (b & 16) != 0 and not my_turn
		elif p != null and (pressed & 8):
			var d: Vector3 = p.global_position - s.chair.global_position
			if Vector2(d.x, d.z).length() < 2.2:
				_sit(i, p)
		_cheat_tick(i, want_peek, want_swap, m, dt)
		var target := 1.0 if float(s.peek_t) > 0.0 else 0.0
		s.lean = move_toward(float(s.lean), target, dt * 4.0)


func _hand_on() -> bool:
	return stage in ["bet", "deal", "runout"]


func _peekable(j: int) -> bool:
	return j >= 0 and _live(j) and (seats[j].cards as Array).size() == 2


func _peek_target(i: int, m: Vector2) -> int:
	var n := seats.size()
	var cands: Array = []
	for dir in [1, -1]:
		for k in range(1, n):
			var j := posmod(i + dir * k, n)
			if j == i:
				break
			if _peekable(j):
				if not cands.has(j):
					cands.append(j)
				break
	if cands.is_empty():
		return -1
	if m.length() > 0.3 and cands.size() > 1:
		var mv := Vector3(m.x, 0, m.y).normalized()
		var me := chair_pos(i, n)
		cands.sort_custom(func(a, b): return (chair_pos(a, n) - me).normalized().dot(mv) > (chair_pos(b, n) - me).normalized().dot(mv))
	return cands[0]


func _cheat_tick(i: int, want_peek: bool, want_swap: bool, m: Vector2, dt: float) -> void:
	var s: Dictionary = seats[i]
	if float(s.cheat_cd) > 0.0:   # just got slapped: let go and try again later
		want_peek = false
		want_swap = false
	if want_peek and _hand_on():
		if float(s.peek_t) <= 0.0 or not _peekable(int(s.peek_to)):
			s.peek_to = _peek_target(i, m)
			s.peek_t = 0.0
		if s.peek_to >= 0:
			var n := seats.size()
			s.lean_dir = (chair_pos(int(s.peek_to), n) - chair_pos(i, n)).normalized()
			s.peek_t = float(s.peek_t) + dt
			if float(s.peek_t) >= PEEK_TIME:
				_peek_success(i, int(s.peek_to))
	else:
		s.peek_t = 0.0
		s.peek_to = -1
	if want_swap and _hand_on() and _live(i) and not s.swapped and (s.cards as Array).size() == 2:
		s.swap_t = float(s.swap_t) + dt
		if float(s.swap_t) >= SWAP_TIME:
			_swap_success(i)
	else:
		s.swap_t = 0.0


func _peek_success(i: int, j: int) -> void:
	var s: Dictionary = seats[i]
	var v: Dictionary = seats[j]
	s.peek_t = 0.0
	var seen: Array = s.peeks.get(j, [])
	var left: Array = []
	for c in v.cards:
		if not seen.has(c):
			left.append(c)
	if left.is_empty():
		_note(i, "You've already seen both of %s's cards." % v.name)
		return
	var c: int = left[randi() % left.size()]
	seen.append(c)
	s.peeks[j] = seen
	_stat(sneaky, s.pid, 1)
	game.announce("%s peeked at %s's cards!" % [s.name, v.name])
	_note(i, "%s has the %s" % [v.name, Cards.long(c)])
	_dirty = true


func _swap_success(i: int) -> void:
	var s: Dictionary = seats[i]
	s.swap_t = 0.0
	s.swapped = true
	var cards: Array = s.cards
	var k := 0 if Cards.rank(cards[0]) <= Cards.rank(cards[1]) else 1
	var old: int = cards[k]
	cards[k] = deck.pop_back()   # the sleeve card is simply the next card nobody has seen
	_hist[hand_no].cards[i].append(cards.duplicate())
	_stat(sneaky, s.pid, 1)
	_note(i, "Sleeve swap! Your %s is now the %s" % [Cards.long(old), Cards.long(cards[k])])
	Audio.at("grab", s.chair.global_position)
	_dirty = true


func _note(i: int, text: String) -> void:
	seats[i].note = text
	seats[i].nid = int(seats[i].nid) + 1
	_dirty = true


func _trash(i: int) -> void:
	var s: Dictionary = seats[i]
	if float(s.tt_cd) > 0.0:
		return
	s.tt = TRASH[randi() % TRASH.size()]
	s.tt_t = 3.2
	s.tt_cd = 3.5
	_dirty = true


## Grandma sweeps the table with her glare: mostly at whoever's betting, sometimes random, and she
## gets suspicious of leaners. Anyone cheating in her glare is caught.
func _grandma_tick(dt: float) -> void:
	_gm_caught_t = maxf(0.0, _gm_caught_t - dt)
	var n := seats.size()
	if not _gm_hold:
		_gm_t -= dt
		var cheats: Array = []
		for i in n:
			if float(seats[i].peek_t) > 0.25 or float(seats[i].swap_t) > 0.25:
				cheats.append(i)
		if _gm_t <= 0.0 or (not cheats.is_empty() and randf() < dt * 0.3):
			var r := randf()
			if not cheats.is_empty() and r < 0.4:
				_gm_target = cheats[randi() % cheats.size()]
			elif actor >= 0 and r < 0.75:
				_gm_target = actor
			else:
				_gm_target = randi() % n
			_gm_t = randf_range(1.3, 3.2)
		var want := _gm_angle_to(chair_pos(_gm_target, n))
		var diff := wrapf(want - _gm_phi, -PI, PI)
		_gm_phi += clampf(diff, -GM_TURN * dt, GM_TURN * dt)
	for i in n:
		var s: Dictionary = seats[i]
		if (float(s.peek_t) > 0.0 or float(s.swap_t) > 0.0) and watching(chair_pos(i, n)):
			_caught(i, "peek" if float(s.peek_t) > 0.0 else "swap")


func _gm_pos() -> Vector3:
	return dir_of(GRANDMA_A) * RING


func _gm_angle_to(p: Vector3) -> float:
	var d := p - _gm_pos()
	return atan2(d.z, d.x)


func watching(p: Vector3) -> bool:
	return absf(wrapf(_gm_angle_to(p) - _gm_phi, -PI, PI)) < GM_CONE


func _fine(i: int, amt: int) -> int:
	var s: Dictionary = seats[i]
	var f := mini(amt, int(s.chips))
	s.chips -= f
	_broke_check(i)
	return f


## A stack knocked to 0 outside betting (a fine, a slapped-over pile) is ALL IN for what it already
## put in. Before this the table offered "check", rejected it, and the timeout folded them out of a
## pot they'd paid into.
func _broke_check(i: int) -> void:
	var s: Dictionary = seats[i]
	if int(s.chips) > 0 or s.allin or not s.live or s.fold or not stage in ["bet", "deal"]:
		return
	s.allin = true
	s.last = "ALL IN %d" % int(s.bet)
	_dirty = true
	if actor == i:
		_advance(i)


func _caught(i: int, what: String) -> void:
	var s: Dictionary = seats[i]
	s.jolt = 0.7
	s.wob = int(s.wob) + 1
	_stat(caught, s.pid, 1)
	_gm_caught_t = 1.5
	game.fx("slap", chair_pos(i, seats.size()) + Vector3.UP * 1.4, 1.0)
	if what == "peek":
		var j := int(s.peek_to)
		var f := _fine(i, bb * 2)
		if j >= 0:
			seats[j].chips += f
		game.announce("*SLAP!* Grandma caught %s peeking at %s's cards! (%d chips to %s)" % [s.name, seats[j].name if j >= 0 else "someone", f, seats[j].name if j >= 0 else "them"])
	else:
		var f := _fine(i, bb * 3)
		dead += f
		game.announce("*SLAP!* Grandma caught %s with a card up the sleeve! (%d chips into the pot)" % [s.name, f])
	s.peek_t = 0.0
	s.swap_t = 0.0
	s.peek_to = -1
	s.cheat_cd = 2.5
	if s.bot:
		s.bot_peek = 0.0
	_dirty = true


## Chairs only get slapped by people standing next to them: spill that seat's chips into the yard.
func _poll_chair_slaps() -> void:
	for i in seats.size():
		var c = seats[i].chair
		var by := int(c.get_meta("last_toucher", 0))
		if by != 0:
			c.set_meta("last_toucher", 0)
			chair_slapped(i, by)
	if gm_chair != null and int(gm_chair.get_meta("last_toucher", 0)) != 0:
		var by := int(gm_chair.get_meta("last_toucher", 0))
		gm_chair.set_meta("last_toucher", 0)
		var p = game.players_by_peer.get(by)
		if p != null and is_instance_valid(p) and p.vehicle == null:
			_whack(p)
			game.announce("%s slapped Grandma's chair. Grandma slapped back." % pname_of(by))


func _whack(p) -> void:
	var away: Vector3 = p.global_position
	away.y = 0.0
	away = away.normalized() if away.length() > 0.1 else Vector3.BACK
	p.knock(1.6)
	p.apply_central_impulse((away * 6.0 + Vector3.UP * 4.0) * p.mass)
	game.fx("slap", p.global_position + Vector3.UP, 1.0)


func chair_slapped(i: int, by: int) -> void:
	var s: Dictionary = seats[i]
	if s.pid == by or float(s.slap_cd) > 0.0:
		return
	var p = game.players_by_peer.get(by)
	if p == null or not is_instance_valid(p):
		return
	s.slap_cd = 3.0
	s.wob = int(s.wob) + 1
	_dirty = true
	if watching(p.global_position) or watching(s.chair.global_position):
		var f := 0
		for j in seats.size():
			if seats[j].pid == by:
				f = _fine(j, bb * 2)
		s.chips += f
		_stat(caught, by, 1)
		_gm_caught_t = 1.5
		_whack(p)
		game.announce("*SLAP!* Grandma saw %s knock %s's chips! (%d chips to %s)" % [pname_of(by), s.name, f, s.name])
		return
	var amt := clampi(int(int(s.chips) * 0.06), mini(int(s.chips), bb), bb * 4)
	if amt <= 0:
		return
	var away := dir_of(seat_angle(i, seats.size()))
	spill(i, amt, (away + (p.global_basis.z * -0.3)).normalized())
	game.announce("%s knocked over %s's chips!" % [pname_of(by), s.name])


## Take `amt` chips off seat i's stack and throw them as props in direction `dir`.
func spill(i: int, amt: int, dir: Vector3) -> void:
	var s: Dictionary = seats[i]
	amt = mini(amt, int(s.chips))
	if amt <= 0:
		return
	s.chips -= amt
	s.wob = int(s.wob) + 1
	_broke_check(i)
	var parts := clampi(amt / maxi(bb, 1), 1, 3)
	var left := amt
	for k in parts:
		var a := left if k == parts - 1 else amt / parts
		left -= a
		var from := _stack_spot(i) + Vector3.UP * 0.25
		var v := (dir * randf_range(4.0, 6.0) + Vector3.UP * randf_range(3.0, 4.5) + Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)))
		var e = game.spawn("prop", from, {"name": "%d chips" % a, "parts": [
			{"shape": "cyl", "radius": 0.11, "height": 0.09, "color": [Color(0.9, 0.2, 0.2), Color(0.2, 0.4, 0.95), Color(0.15, 0.6, 0.25)][k % 3]},
			{"shape": "cyl", "radius": 0.112, "height": 0.02, "offset": Vector3(0, 0.035, 0), "color": WHITE, "nocol": true}],
			"mass": 0.8, "fragility": 0.0, "vel": v, "bounce": 0.3})
		loose[e.eid] = a
	Audio.at("impact_light", from_seat(i))
	_dirty = true


func from_seat(i: int) -> Vector3:
	return chair_pos(i, seats.size())


## Loose chips dropped at a chair (or on the felt in front of it) belong to that seat now.
func _loose_tick() -> void:
	_poll_chair_slaps()
	for eid in loose.keys():
		var e = game.entities.get(eid)
		if e == null or not is_instance_valid(e):
			lost += int(loose[eid])
			loose.erase(eid)
			continue
		if int(e.get_meta("grabbers", 0)) > 0 or e.linear_velocity.length() > 2.0:
			continue
		var pos: Vector3 = e.global_position
		for i in seats.size():
			var s: Dictionary = seats[i]
			var dc: Vector3 = pos - s.chair.global_position
			var ds: Vector3 = pos - _stack_spot(i)
			if Vector2(dc.x, dc.z).length() < 1.0 or (Vector2(ds.x, ds.z).length() < 0.6 and pos.y > TY - 0.2):
				var a := int(loose[eid])
				s.chips += a
				s.wob = int(s.wob) + 1
				loose.erase(eid)
				var by := int(e.get_meta("last_toucher", 0))
				if by == s.pid:
					_stat(scavenged, by, a)
				game.despawn(eid)
				game.announce("%s banks %d loose chips" % [s.name, a])
				_dirty = true
				break


func on_prop_fell(prop) -> void:
	if loose.has(prop.eid):
		# chips that fell out of the world go back to the table's poorest seat
		var a := int(loose[prop.eid])
		loose.erase(prop.eid)
		var poor := 0
		for i in seats.size():
			if int(seats[i].chips) < int(seats[poor].chips):
				poor = i
		seats[poor].chips += a
	if prop == dog:
		dog = null
	game.despawn(prop.eid)
	_stock_cans()


func on_slap(a, b) -> void:
	if b == grandma:
		_whack(a)


# ================================================================== table chaos

func _table_chaos() -> void:
	if hand_no < 1 or ended:
		return
	if Net.lab == "poker_noleak" and _nl_start_hand >= 0 and hand_no == _nl_start_hand + 2:
		_sprinkler()
		return
	if Net.lab in ["poker_cheats", "poker_noleak"] or randf() > 0.3 or event_cd > 1:
		return
	event_cd = 3
	if randf() < 0.55:
		_sprinkler()
	else:
		_gust()


func _sprinkler() -> void:
	wet_next = true
	for k in 6:
		var a := TAU * k / 6.0
		game.fx("splash", Vector3(cos(a) * 2.0, TY + 0.5, sin(a) * 2.0), 1.2)
	game.announce("SPRINKLERS! Next hand the cards are soaked see-through.", true)


func _gust() -> void:
	var order: Array = range(seats.size())
	order.sort_custom(func(a, b): return int(seats[a].chips) > int(seats[b].chips))
	var wind := dir_of(randf() * TAU)
	for k in mini(3, order.size()):
		var i: int = order[k]
		var amt := clampi(int(int(seats[i].chips) * 0.05), 0, bb * 4)
		if amt > 0:
			spill(i, amt, (wind + dir_of(seat_angle(i, seats.size())) * 0.5).normalized())
	for c in _cans:
		if is_instance_valid(c):
			c.apply_central_impulse((wind * 4.0 + Vector3.UP * 2.0) * c.mass)
	game.fx("steam", Vector3(0, TY + 0.5, 0), 2.0)
	game.announce("WIND GUST! The big stacks blew over: grab those chips!", true)


func _dog_start() -> void:
	dog = game.spawn("prop", Vector3(0, TY + 0.5, -0.6), {"name": "Biscuit", "parts": [
		{"size": Vector3(0.32, 0.32, 0.75), "color": Color(0.75, 0.5, 0.25)},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 0.22, -0.45), "color": Color(0.8, 0.55, 0.3)},
		{"size": Vector3(0.12, 0.2, 0.06), "offset": Vector3(-0.13, 0.38, -0.42), "color": Color(0.45, 0.28, 0.15), "nocol": true},
		{"size": Vector3(0.12, 0.2, 0.06), "offset": Vector3(0.13, 0.38, -0.42), "color": Color(0.45, 0.28, 0.15), "nocol": true},
		{"shape": "cyl", "radius": 0.14, "height": 0.12, "offset": Vector3(0, 0.12, -0.72), "color": Color(0.9, 0.2, 0.2), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(-0.1, -0.24, -0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(0.1, -0.24, -0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(-0.1, -0.24, 0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
		{"size": Vector3(0.08, 0.25, 0.08), "offset": Vector3(0.1, -0.24, 0.28), "color": Color(0.7, 0.45, 0.22), "nocol": true},
	], "mass": 14.0, "fragility": 0.0, "lock_tilt": true, "damp": 0.5, "label_h": 0.7, "status": ["BISCUIT STOLE THE POT!\ngrab him!"],
		"vel": Vector3(0, 3, 4)})
	dog.set_meta("last_toucher", 0)
	dog_t = 0.0
	game.announce("BISCUIT STOLE THE POT! Grab him for a finder's fee!", true)
	_dirty = true


func _dog_tick(dt: float) -> void:
	if dog == null:
		return
	if not is_instance_valid(dog):
		dog = null
		return
	if int(dog.get_meta("grabbers", 0)) > 0:
		var by := int(dog.get_meta("last_toucher", 0))
		var fee := bb * 2
		for i in seats.size():
			if seats[i].pid == by:
				seats[i].chips += fee
				house_in += fee
				_stat(dog_saves, by, 1)
		_dog_end("%s caught Biscuit and saved the pot! (+%d finder's fee)" % [pname_of(by), fee])
		return
	dog_t -= dt
	if dog_t <= 0.0 or dog.global_position.distance_to(dog_target) < 1.2:
		var a := randf() * TAU
		dog_target = Vector3(cos(a), 0, sin(a)) * randf_range(4.5, 9.0)
		dog_t = randf_range(1.5, 3.0)
	var to: Vector3 = dog_target - dog.global_position
	to.y = 0.0
	var hv := Vector3(dog.linear_velocity.x, 0, dog.linear_velocity.z)
	if to.length() > 0.2:
		dog.apply_central_force((to.normalized() * 6.0 - hv) * 8.0 * dog.mass)
		var want := atan2(-to.x, -to.z)
		dog.angular_velocity.y = clampf(wrapf(want - dog.global_rotation.y, -PI, PI) * 8.0, -10.0, 10.0)
	if dog.global_position.y < 0.5 and randf() < dt * 1.5:
		dog.apply_central_impulse(Vector3.UP * 2.5 * dog.mass)


func _dog_end(msg: String) -> void:
	if dog != null and is_instance_valid(dog):
		game.fx("poof", dog.global_position, 0.8)
		game.despawn(dog.eid)
	dog = null
	game.announce(msg)
	_dirty = true


# ================================================================== seated bodies (vehicle hook)

func vehicle_step(v, _dt: float) -> bool:
	if not v.has_meta("poker_seat"):
		return false
	var p = v.driver
	if p == null or not is_instance_valid(p) or p.vehicle != v:
		return true
	var xf: Transform3D = v.global_transform * Transform3D(Basis(), v.seat)
	var si: int = v.get_meta("poker_seat")
	if si < 0:
		var d := dir_of(_gm_phi)
		xf.basis = Basis(Vector3.UP, atan2(-d.x, -d.z))
		if _gm_caught_t > 0.0:
			xf.origin += Vector3(sin(clock * 40.0), 0, 0) * 0.05
	elif si < seats.size():
		var s: Dictionary = seats[si]
		var lean := float(s.lean)
		if lean > 0.0:
			var ld: Vector3 = s.lean_dir
			xf.origin += ld * 0.38 * lean + Vector3.DOWN * 0.08 * lean
			var axis := ld.cross(Vector3.UP).normalized()
			if axis.length() > 0.1:
				xf.basis = Basis(axis, -0.4 * lean) * xf.basis
		if float(s.jolt) > 0.0:
			xf.origin += Vector3(sin(clock * 50.0), absf(sin(clock * 31.0)), cos(clock * 43.0)) * 0.08 * float(s.jolt)
	p.global_transform = xf
	p.linear_velocity = Vector3.ZERO
	return true


# ================================================================== network: what each player sees

func _stack_spot(i: int) -> Vector3:
	var a := seat_angle(i, seats.size() if not seats.is_empty() else _vn)
	return dir_of(a) * 1.98 + right_of(a) * 0.42 + Vector3(0, TY, 0)


func _bet_spot(i: int) -> Vector3:
	var a := seat_angle(i, seats.size() if not seats.is_empty() else _vn)
	return dir_of(a) * 1.32 + Vector3(0, TY, 0)


## The public table, the same for everybody. Hole cards appear only once they are shown at a
## showdown (or the soaked first card in a sprinkler hand).
func _public() -> Dictionary:
	var ss: Array = []
	for i in seats.size():
		var s: Dictionary = seats[i]
		var flags := (1 if s.live else 0) | (2 if s.fold else 0) | (4 if s.allin else 0) | (8 if s.bot else 0)
		flags |= (16 if not _seated(i) else 0) | (64 if float(s.peek_t) > 0.0 else 0)
		var shown: Array = (s.cards as Array).duplicate() if s.shown and _live(i) else []
		var pub := -1
		if wet and s.live and not s.fold and (s.cards as Array).size() == 2 and shown.is_empty():
			pub = s.cards[0]
		ss.append([s.name, int(s.chips), int(s.bet), int(s.tot), flags, s.last, (s.cards as Array).size() if s.live else 0,
			shown, pub, s.tt if float(s.tt_t) > 0.0 else "", int(s.wob), s.pid, snappedf(float(s.eq), 0.01)])
	return {"n": seats.size(), "st": stage, "hn": hand_no, "sb": sb, "bb": bb, "pot": _pot_total(), "cb": cur_bet,
		"brd": board.duplicate(), "dl": dealer, "act": actor, "at": act_t, "tt": turn_time, "tid": tid, "gz": _gm_phi,
		"gc": _gm_caught_t > 0.0, "s": ss, "dog": dog != null, "wet": wet}


func _private(pub: Dictionary, pid: int) -> Dictionary:
	var d := pub.duplicate()
	var me := -1
	for i in seats.size():
		if seats[i].pid == pid:
			me = i
	d["me"] = me
	if me < 0:
		return d
	var s: Dictionary = seats[me]
	d["hole"] = (s.cards as Array).duplicate() if s.live else []
	var pk := {}
	for j in s.peeks:
		pk[j] = (s.peeks[j] as Array).duplicate()
	d["pk"] = pk
	d["pt"] = float(s.peek_t) / PEEK_TIME
	d["ptn"] = seats[int(s.peek_to)].name if int(s.peek_to) >= 0 else ""
	d["sw"] = float(s.swap_t) / SWAP_TIME
	d["seated"] = _seated(me)
	d["note"] = s.note
	d["nid"] = s.nid
	if actor == me and stage == "bet":
		d["opt"] = options_for(me)
	return d


func _broadcast() -> void:
	var pub := _public()
	var peers := multiplayer.get_peers()
	for pid in Net.audience():   # (spectators too)
		var d := _private(pub, pid)
		if pid == 1 and not Net.dedicated:
			_c_state(d)
		elif pid != 1 and peers.has(pid):
			rpc_id(pid, "_c_state", d)


@rpc("authority", "call_remote", "reliable")
func _c_state(d: Dictionary) -> void:
	_cs = d
	if Net.lab == "poker_spy":
		_spy_record(d)


## Client -> server: my betting choice.
func send_act(kind: String, amount: int) -> void:
	if multiplayer.is_server():
		_act_from(multiplayer.get_unique_id(), kind, amount)
	else:
		rpc_id(1, "_s_act", kind, amount)


@rpc("any_peer", "call_remote", "reliable")
func _s_act(kind: String, amount: int) -> void:
	if multiplayer.is_server():
		_act_from(multiplayer.get_remote_sender_id(), kind, amount)


func _act_from(pid: int, kind: String, amount: int) -> void:
	for i in seats.size():
		if seats[i].pid == pid and not seats[i].bot:
			act(i, kind, amount)
			return


# ================================================================== client: prompts

func _my_seat() -> int:
	return int(_cs.get("me", -1))


func prompt_for(p) -> String:
	if _cs.is_empty():
		return ""
	var n := int(_cs.get("n", 0))
	var me := _my_seat()
	var ss: Array = _cs.get("s", [])
	var best := -1
	var bd := 1.7
	for i in n:
		var d: Vector3 = p.global_position - chair_pos(i, n)
		var l := Vector2(d.x, d.z).length()
		if l < bd:
			bd = l
			best = i
	if best >= 0 and best == me:
		if str(_cs.get("st", "")) == "bet" and int(_cs.get("act", -1)) == me:
			return "=It's your turn! {use} Sit down"
		return "={use} Sit back down"
	if best >= 0 and best < ss.size():
		return "{slap} the chair: knock over %s's chips" % ss[best][0]
	if me >= 0 and me < ss.size() and int(ss[me][1]) <= 0:
		return "Busted: carry spilled chips to your chair"
	return ""


func drive_prompt_for(p) -> String:
	if _cs.is_empty() or p.peer_id != multiplayer.get_unique_id():
		return ""
	var me := _my_seat()
	if me >= 0 and str(_cs.get("st", "")) == "bet" and int(_cs.get("act", -1)) == me:
		return " "   # the betting panel shows its own key line
	return "hold {grab}: peek (push toward a neighbour)    hold {sprint}: sleeve swap    {slap}: trash talk    {use}: stand up"


# ================================================================== client: the table in 3D

func _process(dt: float) -> void:
	if Net.dedicated or _cs.is_empty():
		return
	_anim_t += dt
	var n := int(_cs.get("n", 0))
	if n <= 0:
		return
	if _vis == null or _vn != n:
		_build_vis(n)
	_update_vis(dt)
	_seat_cam()


var _cam_owned := false


## Seated: frame the table from behind and above your chair (your own body out of the way), so
## you see your cards, the board and everybody else. Standing up gives the orbit camera back.
func _seat_cam() -> void:
	var rig = game.rig if game != null else null
	if rig == null or (game.get("_shot_cam") as Array).size() == 6:
		return
	var me := _my_seat()
	var p = game.players_by_peer.get(multiplayer.get_unique_id())
	var seated: bool = me >= 0 and p != null and is_instance_valid(p) and (int(p.net_flags) & 16) != 0 \
		and Vector2(p.global_position.x, p.global_position.z).length() > RING - 0.8
	if seated:
		var a := seat_angle(me, _vn)
		var d := dir_of(a)
		var eye := d * (RING + 1.15) + Vector3(0, 3.05, 0)
		rig.override_xf = Transform3D(Basis(), eye).looking_at(d * 0.35 + Vector3(0, TY, 0), Vector3.UP)
		_cam_owned = true
	elif _cam_owned:
		rig.override_xf = null
		_cam_owned = false


func _exit_tree() -> void:
	if _cam_owned and game != null and game.rig != null:
		game.rig.override_xf = null


func _card_mat(face: int) -> StandardMaterial3D:
	if _mats.has(face):
		return _mats[face]
	var m := StandardMaterial3D.new()
	m.albedo_texture = _tex
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.roughness = 0.7
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	var col := 13 if face < 0 else face / 4
	var row := 0 if face < 0 else face % 4
	m.uv1_scale = Vector3(1.0 / 14.0, 0.25, 1.0)
	m.uv1_offset = Vector3(col / 14.0, row * 0.25, 0.0)
	if _tex == null:
		m.albedo_color = Color(0.8, 0.2, 0.2) if face < 0 else Color.WHITE
	_mats[face] = m
	return m


func _make_card(parent: Node3D, pos: Vector3, yaw: float, size: Vector2) -> MeshInstance3D:
	var pivot := Node3D.new()
	pivot.position = pos
	pivot.rotation.y = yaw
	parent.add_child(pivot)
	var mi := MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = size
	mi.mesh = q
	mi.rotation.x = -PI * 0.5
	mi.material_override = _card_mat(-1)
	mi.visible = false
	mi.set_meta("face", -2)
	pivot.add_child(mi)
	return mi


## face: -2 hidden, -1 face down, 0..51 face up. Changes flip over.
func _set_card(mi: MeshInstance3D, face: int) -> void:
	var cur := int(mi.get_meta("face", -2))
	if cur == face and not mi.has_meta("flip"):
		return
	if mi.has_meta("flip") and int(mi.get_meta("want", -3)) == face:
		return
	if face == -2:
		mi.visible = false
		mi.set_meta("face", -2)
		mi.remove_meta("flip")
		return
	if cur == -2:
		mi.visible = true
		mi.material_override = _card_mat(face)
		mi.set_meta("face", face)
		mi.scale = Vector3(1, 1, 1)
		mi.position.y = 0.25   # drops onto the felt
		mi.set_meta("drop", 1.0)
		return
	mi.set_meta("flip", 1.0)
	mi.set_meta("want", face)


func _anim_card(mi: MeshInstance3D, dt: float) -> void:
	if mi.has_meta("drop"):
		var t := float(mi.get_meta("drop")) - dt * 4.0
		mi.position.y = maxf(t, 0.0) * 0.25
		if t <= 0.0:
			mi.remove_meta("drop")
		else:
			mi.set_meta("drop", t)
	if mi.has_meta("flip"):
		var t := float(mi.get_meta("flip")) - dt * 3.0
		if t <= 0.5 and int(mi.get_meta("face")) != int(mi.get_meta("want")):
			mi.material_override = _card_mat(int(mi.get_meta("want")))
			mi.set_meta("face", int(mi.get_meta("want")))
		mi.scale.x = maxf(absf(t * 2.0 - 1.0), 0.05)
		mi.position.y = sin(clampf(t, 0.0, 1.0) * PI) * 0.12
		if t <= 0.0:
			mi.remove_meta("flip")
			mi.scale.x = 1.0
			mi.position.y = 0.0
		else:
			mi.set_meta("flip", t)


func _chips_mm(parent: Node3D, pos: Vector3) -> MultiMeshInstance3D:
	if _chip_mesh == null:
		_chip_mesh = CylinderMesh.new()
		_chip_mesh.top_radius = 0.055
		_chip_mesh.bottom_radius = 0.055
		_chip_mesh.height = 0.018
		_chip_mesh.radial_segments = 14
		_chip_mesh.rings = 1
		var m := StandardMaterial3D.new()
		m.vertex_color_use_as_albedo = true
		m.roughness = 0.5
		_chip_mesh.material = m
	var mmi := MultiMeshInstance3D.new()
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.mesh = _chip_mesh
	mm.instance_count = 0
	mmi.multimesh = mm
	mmi.position = pos
	parent.add_child(mmi)
	mmi.set_meta("n", -1)
	return mmi


const CHIP_COLS := [Color(0.9, 0.15, 0.15), Color(0.95, 0.95, 0.95), Color(0.15, 0.35, 0.9), Color(0.1, 0.55, 0.2), Color(0.12, 0.12, 0.12)]


func _set_chips(mmi: MultiMeshInstance3D, chips: int, per: float, cap: int, messy := false) -> void:
	var n := clampi(ceili(chips / per), 0, cap) if chips > 0 else 0
	if int(mmi.get_meta("n", -1)) == n:
		return
	mmi.set_meta("n", n)
	var mm := mmi.multimesh
	mm.instance_count = n
	var col_h := 12
	for k in n:
		var col := k / col_h
		var h := k % col_h
		var off := Vector3((col % 3) * 0.12 - 0.12, h * 0.019 + 0.01, (col / 3) * 0.12)
		if messy:
			var r := float((k * 7919) % 100) / 100.0
			off = Vector3(cos(k * 2.4) * 0.05 * (k % 5), (k / 6) * 0.019 + 0.01, sin(k * 2.4) * 0.05 * (k % 5)) + Vector3(r * 0.04, 0, -r * 0.03)
		mm.set_instance_transform(k, Transform3D(Basis(), off))
		mm.set_instance_color(k, CHIP_COLS[(k / 4 + col) % CHIP_COLS.size()])


func _build_vis(n: int) -> void:
	if _vis != null:
		_vis.queue_free()
	_vis = Node3D.new()
	_vis.name = "PokerVis"
	add_child(_vis)
	_vn = n
	_sv.clear()
	for i in n:
		var a := seat_angle(i, n)
		var d := dir_of(a)
		var r := right_of(a)
		var yaw := face_yaw(a)
		var v := {}
		v.cards = [_make_card(_vis, d * 1.68 - r * 0.13 + Vector3(0, TY + 0.005, 0), yaw, CARD_SIZE),
			_make_card(_vis, d * 1.68 + r * 0.13 + Vector3(0, TY + 0.006, 0), yaw, CARD_SIZE)]
		var sn := Node3D.new()
		sn.position = d * 1.98 + r * 0.42 + Vector3(0, TY, 0)
		_vis.add_child(sn)
		v.stack_node = sn
		v.stack = _chips_mm(sn, Vector3.ZERO)
		v.bet = _chips_mm(_vis, d * 1.32 + Vector3(0, TY, 0))
		v.chips_l = Build.label(_vis, "", sn.position + Vector3(0, 0.42, 0), 26, Color(1, 0.95, 0.75))
		v.act_l = Build.label(_vis, "", d * 1.32 + Vector3(0, TY + 0.4, 0), 30, Color(0.7, 1, 0.7))
		v.eq_l = Build.label(_vis, "", d * 1.68 + Vector3(0, TY + 0.55, 0), 44, Color(1, 1, 0.4))
		v.tt_l = Build.label(_vis, "", chair_pos(i, n) + Vector3(0, 2.7, 0), 30, Color(1, 1, 1))
		_small(v.chips_l, 0.0008)
		_small(v.act_l, 0.0009)
		_small(v.eq_l, 0.0011)
		_small(v.tt_l, 0.0009)
		v.tt_l.no_depth_test = true
		v.wob = 0
		v.wob_t = 0.0
		_sv.append(v)
	_comm.clear()
	for k in 5:
		_comm.append(_make_card(_vis, Vector3(-0.6 + k * 0.3, TY + 0.005, 0.08), 0.0, BOARD_SIZE))
	_pot_mm = _chips_mm(_vis, Vector3(0, TY, -0.62))
	_pot_l = Build.label(_vis, "", Vector3(0, TY + 0.55, -0.62), 34, Color(1, 0.9, 0.4))
	# Table text at a constant, modest on-screen size: the seated camera is close to the felt,
	# and world-sized labels piled up over the betting panel.
	for l in [_pot_l]:
		_small(l, 0.0011)
	_btn = Node3D.new()
	_vis.add_child(_btn)
	var bm := MeshInstance3D.new()
	var bc := CylinderMesh.new()
	bc.top_radius = 0.09
	bc.bottom_radius = 0.09
	bc.height = 0.025
	bm.mesh = bc
	bm.material_override = Build.mat(Color(0.97, 0.97, 0.97))
	_btn.add_child(bm)
	var bl := Build.label(_btn, "D", Vector3(0, 0.08, 0), 30, Color(0.1, 0.1, 0.1))
	bl.outline_size = 0
	_ring = MeshInstance3D.new()
	var tor := TorusMesh.new()
	tor.inner_radius = 0.55
	tor.outer_radius = 0.68
	_ring.mesh = tor
	var rm := StandardMaterial3D.new()
	rm.albedo_color = Color(1, 0.85, 0.2)
	rm.emission_enabled = true
	rm.emission = Color(1, 0.8, 0.2)
	rm.emission_energy_multiplier = 1.5
	_ring.material_override = rm
	_vis.add_child(_ring)
	_ring_l = Build.label(_vis, "", Vector3.ZERO, 40, Color(1, 0.9, 0.3))
	_ring_l.no_depth_test = true
	# Grandma's glare: a see-through cone from her eyes
	_cone = Node3D.new()
	_vis.add_child(_cone)
	var cm := MeshInstance3D.new()
	var cy := CylinderMesh.new()
	cy.top_radius = 0.85
	cy.bottom_radius = 0.03
	cy.height = 4.0
	cm.mesh = cy
	cm.rotation.x = -PI * 0.5
	cm.position = Vector3(0, 0, -2.0)
	_cone_mat = StandardMaterial3D.new()
	_cone_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_cone_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_cone_mat.albedo_color = Color(1, 0.95, 0.5, 0.13)
	_cone_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	cm.material_override = _cone_mat
	_cone.add_child(cm)


func _update_vis(dt: float) -> void:
	var n := _vn
	var ss: Array = _cs.get("s", [])
	var me := _my_seat()
	var hole: Array = _cs.get("hole", [])
	var pk: Dictionary = _cs.get("pk", {})
	var st := str(_cs.get("st", ""))
	for i in mini(n, ss.size()):
		var row: Array = ss[i]
		var v: Dictionary = _sv[i]
		var flags := int(row[4])
		var ncards := int(row[6])
		var shown: Array = row[7]
		var pub := int(row[8])
		for k in 2:
			var face := -2
			if ncards > k and (flags & 2) == 0:
				face = -1
				if i == me and hole.size() > k:
					face = int(hole[k])
				elif shown.size() > k:
					face = int(shown[k])
				elif k == 0 and pub >= 0:
					face = pub
				elif pk.has(i) and pk[i].size() > 0:
					var pc: Array = pk[i]
					if k < pc.size():
						face = int(pc[k])
			_set_card(v.cards[k], face)
			_anim_card(v.cards[k], dt)
		_set_chips(v.stack, int(row[1]), 40.0, 36)
		_set_chips(v.bet, int(row[2]) if st == "bet" or st == "deal" else 0, 20.0, 12)
		var chips_txt := "%d" % int(row[1])
		if int(row[1]) <= 0 and int(row[3]) <= 0:
			chips_txt = "BUSTED"
		v.chips_l.text = chips_txt
		var last := str(row[5])
		v.act_l.text = last
		v.act_l.modulate = Color(1, 0.5, 0.5) if last == "FOLD" else (Color(1, 0.6, 0.2) if last.begins_with("ALL") or last.begins_with("RAISE") or last.begins_with("BET") else (Color(1, 0.95, 0.4) if last.begins_with("WINS") else Color(0.75, 1, 0.75)))
		var eq := float(row[12])
		v.eq_l.text = "%d%%" % int(round(eq * 100.0)) if eq >= 0.0 else ""
		v.tt_l.text = "\"%s\"" % str(row[9]) if str(row[9]) != "" else ""
		if int(row[10]) != int(v.wob):
			v.wob = int(row[10])
			v.wob_t = 1.2
		v.wob_t = maxf(0.0, float(v.wob_t) - dt)
		var sn: Node3D = v.stack_node
		sn.rotation = Vector3(sin(_anim_t * 23.0) * 0.18 * v.wob_t, 0, cos(_anim_t * 19.0) * 0.18 * v.wob_t)
	var brd: Array = _cs.get("brd", [])
	for k in 5:
		_set_card(_comm[k], int(brd[k]) if k < brd.size() else -2)
		_anim_card(_comm[k], dt)
	var pot := int(_cs.get("pot", 0))
	var bets := 0
	for row in ss:
		bets += int(row[2])
	var dogged := bool(_cs.get("dog", false))
	_set_chips(_pot_mm, 0 if dogged else pot - (bets if st == "bet" or st == "deal" else 0), 40.0, 60, true)
	_pot_l.text = ("POT %d" % pot if not dogged else "POT: ask Biscuit") if pot > 0 else ""
	var dl := int(_cs.get("dl", -1))
	_btn.visible = dl >= 0 and dl < n
	if _btn.visible:
		var a := seat_angle(dl, n)
		_btn.position = dir_of(a) * 1.5 - right_of(a) * 0.45 + Vector3(0, TY + 0.012, 0)
	var act := int(_cs.get("act", -1))
	_ring.visible = st == "bet" and act >= 0 and act < n
	_ring_l.visible = _ring.visible
	if _ring.visible:
		var cp := chair_pos(act, n)
		_ring.position = cp + Vector3(0, 0.06, 0)
		var pulse := 1.0 + sin(_anim_t * 6.0) * 0.08
		_ring.scale = Vector3(pulse, 1, pulse)
		_ring_l.position = cp + Vector3(0, 3.1, 0)
		_ring_l.visible = act != me   # (your own turn is on your screen, above your cards)
		_ring_l.text = "THINKING...  %d" % ceili(float(_cs.get("at", 0.0)))
	var phi := float(_cs.get("gz", 0.0))
	var head := dir_of(GRANDMA_A) * RING + Vector3(0, 1.75, 0)
	_cone.global_transform = Transform3D(Basis(), head).looking_at(head + Vector3(cos(phi), -0.28, sin(phi)), Vector3.UP)
	_cone_mat.albedo_color = Color(1, 0.2, 0.15, 0.3) if bool(_cs.get("gc", false)) else Color(1, 0.95, 0.5, 0.13)


# ================================================================== labs

func _lab_tick(dt: float) -> void:
	match Net.lab:
		"poker_cheats":
			_lab_cheats(dt)
		"poker_noleak":
			_lab_noleak(dt)


## --lab=poker_eval: hand ranking and side pot unit tests.
func _lab_eval() -> void:
	var fails: Array = []
	var n := 0
	var P := func(s: String) -> Array: return Cards.parse_list(s)
	var E := func(s: String) -> int: return Cards.eval(Cards.parse_list(s))
	# one hand of every category, in order
	var ladder := ["2c 7d 9h Js Kc 3d 4h", "2c 2d 9h Js Kc 3d 4h", "2c 2d 9h 9s Kc 3d 4h", "2c 2d 2h Js Kc 3d 4h",
		"5c 6d 7h 8s 9c 2d 2h", "2h 7h 9h Jh Kh 3d 4c", "2c 2d 2h Js Jc 3d 4h", "2c 2d 2h 2s Kc 3d 4h", "5h 6h 7h 8h 9h 2d 2c"]
	for k in ladder.size():
		n += 1
		var sc: int = E.call(ladder[k])
		if Cards.category(sc) != k:
			fails.append("category %d: got %s for %s" % [k, Cards.describe(sc), ladder[k]])
		if k > 0:
			n += 1
			if not sc > int(E.call(ladder[k - 1])):
				fails.append("%s should beat %s" % [Cards.CATS[k], Cards.CATS[k - 1]])
	# [better, worse] pairs: kickers, wheels, tie-breaks
	var beats := [
		["As Ks Qs Js Ts 2c 3d", "9s Ks Qs Js Ts 2c 3d"],      # royal > king-high straight flush
		["6h 2h 3h 4h 5h Kc Kd", "Ah 2h 3h 4h 5h Kc Kd"],      # 6-high SF > steel wheel
		["Ah 2h 3h 4h 5h Kc Kd", "Ac Ad As Kh Ks 2c 3d"],      # steel wheel > full house
		["9c 9d 9h 9s Ac 2d 3h", "9c 9d 9h 9s Kc Qd Jh"],      # quads, ace kicker
		["Tc Td Th 2s 2c 9d 9h", "Tc Td Th 2s 2c 8d 3h"],      # full house uses the better pair (9s over 2s)
		["Kc Kd Kh 2s 2c 3d 4h", "Qc Qd Qh As Ac 3d 4h"],      # trips rank decides the full house
		["Ah 9h 7h 5h 3h Kc Kd", "Ah 9h 7h 5h 2h Kc Kd"],      # flush 5th card
		["Ah Kh 7h 5h 3h 2h Kd", "Ah Qh 7h 5h 3h 2h Kd"],      # flush 2nd card (6 hearts, best 5)
		["2c 3d 4h 5s 6c Kd Kh", "Ac 2d 3h 4s 5c Kd Kh"],      # 6-high straight > wheel
		["Tc Jd Qh Ks Ac 2d 2h", "9c Tc Jd Qh Ks 2d 2h"],      # broadway > king-high straight
		["7c 7d 7h Ac 2s 3d 9h", "7c 7d 7h Kc Qs 3d 9h"],      # trips kicker
		["Kc Kd 4h 4s Ac 2d 3h", "Kc Kd 4h 4s Qc Jd 3h"],      # two pair kicker
		["Kc Kd 4h 4s 2c 2d Qh", "Kc Kd 4h 4s 2c 2d Jh"],      # three pairs: best two + kicker
		["Kc Kd 5h 5s 2c 3d 4h", "Kc Kd 4h 4s Ac Qd Jh"],      # second pair decides
		["Ac Ad Kh Qs 9c 3d 2h", "Ac Ad Kh Qs 8c 3d 2h"],      # pair, third kicker
		["Ac Kd Qh 9s 7c 3d 2h", "Ac Kd Qh 9s 6c 5d 3h"],      # high card, 5th card
		["Ac Ad 2h 3s 4c 9d Th", "Kc Kd Ah Qs 8c 6d 2h"],      # aces > kings regardless of kickers
	]
	for pr in beats:
		n += 1
		var a: int = E.call(pr[0])
		var b: int = E.call(pr[1])
		if not a > b:
			fails.append("%s (%s) should beat %s (%s)" % [pr[0], Cards.describe(a), pr[1], Cards.describe(b)])
	# not straights: no wrap-around
	n += 1
	if Cards.category(E.call("Qc Kd Ah 2s 3c 8d 9h")) == 4:
		fails.append("Q-K-A-2-3 counted as a straight")
	# ties: the board plays, suits never break ties
	var ties := [["2c 3d As Ks Qs Js Ts", "4h 5h As Ks Qs Js Ts"], ["Ac Kd 9h 9s 5c 5d 2h", "Ah Ks 9c 9d 5h 5s 3c"],
		["Ac Ad Kc Kd Qh 2s 3s", "Ah As Kh Ks Qd 2c 3c"]]
	for pr in ties:
		n += 1
		if E.call(pr[0]) != E.call(pr[1]):
			fails.append("should tie: %s vs %s" % pr)
	# describe
	n += 1
	if Cards.describe(E.call("Tc Td Th 2s 2c 9d 9h")) != "Full house, Tens full of Nines":
		fails.append("describe full house: %s" % Cards.describe(E.call("Tc Td Th 2s 2c 9d 9h")))
	n += 1
	if Cards.describe(E.call("As Ks Qs Js Ts 2c 3d")) != "Royal flush":
		fails.append("describe royal")
	# the fast ranker agrees with a naive one on thousands of random hands
	var agree := 0
	for k in 3000:
		var d := Cards.new_deck()
		var h: Array = d.slice(0, 5 + k % 3)
		if Cards.eval(h) == Cards.eval_brute(h):
			agree += 1
		else:
			fails.append("eval != brute for %s" % str(h.map(func(c): return Cards.short(c))))
			break
	n += 1
	# side pots: A all-in 100, B all-in 250, C calls 400, D folded after putting in 50
	var pots := Cards.build_pots({0: 100, 1: 250, 2: 400, 3: 50}, {3: true})
	n += 1
	var want := [{"amount": 350, "eligible": [0, 1, 2]}, {"amount": 300, "eligible": [1, 2]}, {"amount": 150, "eligible": [2]}]
	if str(pots) != str(want):
		fails.append("side pots: %s" % str(pots))
	var won := Cards.distribute(pots, {0: 900, 1: 500, 2: 100}, [0, 1, 2, 3])
	n += 1
	if str(won) != str({0: 350, 1: 300, 2: 150}):
		fails.append("side pot payout (short stack best): %s" % str(won))
	won = Cards.distribute(pots, {0: 100, 1: 900, 2: 100}, [0, 1, 2, 3])
	n += 1
	if int(won.get(1, 0)) != 650 or int(won.get(2, 0)) != 150:
		fails.append("side pot payout (middle best): %s" % str(won))
	# split pot with an odd chip: first winner left of the dealer gets it
	won = Cards.distribute([{"amount": 101, "eligible": [0, 1, 2]}], {0: 5, 1: 9, 2: 9}, [2, 0, 1])
	n += 1
	if int(won.get(2, 0)) != 51 or int(won.get(1, 0)) != 50 or won.has(0):
		fails.append("odd chip split: %s" % str(won))
	# uncalled raise comes back: A bets 500, B calls 200 all-in
	pots = Cards.build_pots({0: 500, 1: 200}, {})
	won = Cards.distribute(pots, {0: 1, 1: 9}, [0, 1])
	n += 1
	if int(won.get(1, 0)) != 400 or int(won.get(0, 0)) != 300:
		fails.append("uncalled bet: %s" % str(won))
	# a folded big contribution stays in the pot for the live players
	pots = Cards.build_pots({0: 300, 1: 900, 2: 300}, {1: true})
	won = Cards.distribute(pots, {0: 7, 2: 3}, [0, 1, 2])
	n += 1
	if int(won.get(0, 0)) != 1500:
		fails.append("folded overbet: %s pots %s" % [str(won), str(pots)])
	# equity sanity
	var e_aa := Cards.equity(P.call("Ac Ad"), [], 1, 400)
	n += 1
	if e_aa < 0.75 or e_aa > 0.92:
		fails.append("AA vs 1 equity %.2f" % e_aa)
	var ek := Cards.equity_known([P.call("Ac Ad"), P.call("Kc Kd")], P.call("2h 7s 9c 3d"))
	n += 1
	if absf(float(ek[0]) - 1.0 + float(ek[1])) > 0.001 or float(ek[1]) < 0.04 or float(ek[1]) > 0.06:
		fails.append("AA vs KK on the turn: %s" % str(ek))
	# the card art loads whether or not Godot imported it (content updates ship the raw PNG)
	var tex := Cards.atlas()
	n += 1
	if tex == null or tex.get_width() != 14 * 140 or tex.get_height() != 4 * 190:
		fails.append("card atlas didn't load")
	var raw := Image.new()
	n += 1
	if raw.load_png_from_buffer(FileAccess.get_file_as_bytes(Cards.ATLAS)) != OK or raw.get_width() != 14 * 140:
		fails.append("raw card PNG can't be read")
	var m := {"tests": n, "broken": fails.size(), "random_agree": agree, "atlas": "imported" if ResourceLoader.exists(Cards.ATLAS) else "raw png"}
	if not fails.is_empty():
		m["first"] = fails[0]
	print("LAB poker_eval %s%s" % ["FAIL " if not fails.is_empty() else "", JSON.stringify(m)])
	game.get_tree().quit()


## --lab=poker_cheats: peeking, the sleeve, getting caught, spilled chips, banking and the dog all keep
## the chips conserved and the deck honest.
var _lc_step := 0
var _lc_t := 0.0
var _lc := {}


func _lab_all_cards_unique() -> bool:
	var seen := {}
	for c in deck + board:
		if seen.has(c):
			return false
		seen[c] = true
	for s in seats:
		for c in s.cards:
			if seen.has(c):
				return false
			seen[c] = true
	return true


func _lab_cheats(dt: float) -> void:
	_lc_t += dt
	if _lc_t > 120.0:
		print("LAB poker_cheats FAIL %s" % JSON.stringify({"stuck_at": _lc_step, "m": _lc}))
		game.get_tree().quit()
		return
	var host := -1
	for i in seats.size():
		if seats[i].pid == 1:
			host = i
	if host < 0:
		return
	var hs: Dictionary = seats[host]
	var n := seats.size()
	match _lc_step:
		0:   # wait for a hand where the host is dealt in and someone else is too, before the flop
			if stage == "bet" and _live(host) and board.is_empty() and actor != host:
				think = Vector2(30, 30)   # bots freeze while we test
				for s in seats:
					s.think = 30.0
				act_t = 999.0
				_gm_hold = true
				_gm_phi = GRANDMA_A   # looking at the house wall, away from every chair
				hs.lab_b = 2
				_lc_step = 1
				_lc_t = 0.0
		1:   # peeking, unseen: after PEEK_TIME we know one of the neighbour's cards
			if _lc_t > PEEK_TIME + 0.3:
				hs.lab_b = 0
				var ok := false
				for j in hs.peeks:
					for c in hs.peeks[j]:
						ok = (seats[j].cards as Array).has(c)
				_lc["peek_ok"] = ok and not hs.peeks.is_empty()
				_lc["peek_sent_only_to_peeker"] = _private(_public(), seats[(host + 1) % n].pid).get("pk", {}).is_empty() if seats[(host + 1) % n].pid != 1 else true
				hs.lab_b = 16
				_lc["before_swap"] = (hs.cards as Array).duplicate()
				_lc_step = 2
				_lc_t = 0.0
		2:   # sleeve swap, unseen
			if _lc_t > SWAP_TIME + 0.3:
				hs.lab_b = 0
				_lc["swap_ok"] = hs.swapped and str(hs.cards) != str(_lc.before_swap)
				_lc["unique_after_swap"] = _lab_all_cards_unique()
				_lc["hist_has_swap"] = (_hist[hand_no].cards[host] as Array).size() == 2
				_lc.erase("before_swap")
				# now Grandma looks right at us while we peek again
				_gm_phi = _gm_angle_to(chair_pos(host, n))
				_lc["chips_before_caught"] = int(hs.chips)
				_lc["caught_before"] = int(caught.get(1, 0))
				hs.lab_b = 2
				_lc_step = 3
				_lc_t = 0.0
		3:
			if _lc_t > 0.3:
				hs.lab_b = 0
				_lc["caught_ok"] = int(caught.get(1, 0)) > int(_lc.caught_before) and int(hs.chips) < int(_lc.chips_before_caught)
				_lc["conserved_after_caught"] = conserved()
				_lc.erase("chips_before_caught")
				_lc.erase("caught_before")
				# Grandma looks away; a standing bot... the host slaps a neighbour's chair
				_gm_phi = GRANDMA_A
				var victim := (host + n / 2) % n
				_lc["victim"] = victim
				_lc["victim_before"] = int(seats[victim].chips)
				_stand(host)
				chair_slapped(victim, 1)
				_lc["spilled"] = int(seats[victim].chips) < int(_lc.victim_before)
				_lc["loose_props"] = loose.size()
				_lc["conserved_after_spill"] = conserved()
				_lc_step = 4
				_lc_t = 0.0
		4:   # carry the loose chips to the host's chair: banked
			if _lc_t > 1.0:
				var before := int(hs.chips)
				var amt := 0
				for eid in loose.keys():
					var e = game.entities.get(eid)
					amt += int(loose[eid])
					e.set_meta("last_toucher", 1)
					reset_prop(e, hs.chair.global_position + Vector3(0.6, 0.4, 0.0))
				_lc["bank_amount"] = amt
				_lc["host_before_bank"] = before
				_lc_step = 5
				_lc_t = 0.0
		5:
			if _lc_t > 1.2:
				_lc["banked_ok"] = loose.is_empty() and int(hs.chips) == int(_lc.host_before_bank) + int(_lc.bank_amount)
				_lc["scavenged"] = int(scavenged.get(1, 0))
				_lc.erase("host_before_bank")
				_lc["conserved_after_bank"] = conserved()
				_sit(host)
				_dog_start()
				_lc_step = 6
				_lc_t = 0.0
		6:   # grab the dog
			if _lc_t > 0.8 and dog != null:
				_lc["chips_before_dog"] = int(hs.chips)
				dog.set_meta("last_toucher", 1)
				dog.set_meta("grabbers", 1)
				_lc_step = 7
				_lc_t = 0.0
		7:
			if _lc_t > 0.3:
				_lc["dog_ok"] = dog == null and int(hs.chips) == int(_lc.chips_before_dog) + bb * 2
				_lc.erase("chips_before_dog")
				_lc["conserved_after_dog"] = conserved()
				_gm_hold = false
				think = Vector2(0.02, 0.08)
				for s in seats:
					s.think = 0.05
				if actor >= 0:
					act_t = 2.0
				_lc_step = 8
				_lc_t = 0.0
		8:   # play the hand out: the swapped hand is still ranked and paid correctly
			if stage == "between" or stage == "done":
				_lc["conserved_end"] = conserved()
				_lc["unique_end"] = _lab_all_cards_unique()
				var ok := true
				for k in _lc:
					if _lc[k] is bool and not _lc[k]:
						ok = false
				print("LAB poker_cheats %s%s" % ["" if ok else "FAIL ", JSON.stringify(_lc)])
				game.get_tree().quit()


# ------------------------------------------------------------------ --lab=poker_noleak: a real second client

var _nl_t := 0.0
var _nl_asked := false
var _nl_start_hand := -1


func _spawn_spy() -> void:
	var port := 7899
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--port="):
			port = int(a.substr(7))
	var args := ["--headless", "--path", ProjectSettings.globalize_path("res://"), "--", "--join=127.0.0.1", "--port=%d" % port,
		"--name=Spy", "--lab=poker_spy"]
	var pid := OS.create_process(OS.get_executable_path(), args)
	_lc["spy_process"] = pid


func _spy_pid() -> int:
	for pid in Net.players:
		if pid != 1:
			return pid
	return 0


func _lab_noleak(dt: float) -> void:
	_nl_t += dt
	var spy := _spy_pid()
	if spy != 0 and _nl_start_hand < 0:
		_nl_start_hand = hand_no
	if _nl_t > 900.0 or (spy == 0 and _nl_t > 120.0):
		print("LAB poker_noleak FAIL %s" % JSON.stringify({"spy_joined": spy != 0, "t": _nl_t}))
		game.get_tree().quit()
		return
	if spy != 0 and not _nl_asked and hand_no >= _nl_start_hand + 10 and stage == "between":
		_nl_asked = true
		rpc_id(spy, "_c_spy_ask")


@rpc("authority", "call_remote", "reliable")
func _c_spy_ask() -> void:
	rpc_id(1, "_s_spy_report", _spy)


func _spy_record(d: Dictionary) -> void:
	_spy.packets += 1
	var hn := int(d.get("hn", 0))
	var me := int(d.get("me", -1))
	if (d.get("hole", []) as Array).size() > 0:
		_spy.hole[hn] = [me, d.hole.duplicate()]
	if not (d.get("pk", {}) as Dictionary).is_empty():
		_spy.pk += 1
	var ss: Array = d.get("s", [])
	for j in ss.size():
		if j == me:
			continue
		var row: Array = ss[j]
		if (row[7] as Array).size() > 0 or int(row[8]) >= 0:
			_spy.seen.append([hn, j, (row[7] as Array).duplicate(), int(row[8]), str(d.get("st", ""))])


@rpc("any_peer", "call_remote", "reliable")
func _s_spy_report(rep: Dictionary) -> void:
	var bad: Array = []
	var hands := 0
	for hn in rep.hole:
		var e: Array = rep.hole[hn]
		var seat := int(e[0])
		var h: Dictionary = _hist.get(int(hn), {})
		if h.is_empty() or not h.cards.has(seat):
			bad.append("hole cards for hand %s seat %d that the server never dealt" % [hn, seat])
			continue
		var ok := false
		for cs in h.cards[seat]:
			if str(cs) == str(e[1]):
				ok = true
		if not ok:
			bad.append("hand %s: got %s, dealt %s" % [hn, str(e[1]), str(h.cards[seat])])
		hands += 1
	var shows := 0
	var wets := 0
	for x in rep.seen:
		var hn := int(x[0])
		var j := int(x[1])
		var h: Dictionary = _hist.get(hn, {})
		var dealt: Array = h.get("cards", {}).get(j, [[]])
		var shown: Array = x[2]
		if shown.size() > 0:
			shows += 1
			if not h.get("shown", {}).has(j) or not (x[4] in ["runout", "show", "between", "done"]):
				bad.append("saw seat %d's cards in hand %d during %s without a showdown" % [j, hn, x[4]])
			elif str(shown) != str(dealt[-1]):
				bad.append("shown cards don't match for seat %d hand %d" % [j, hn])
		if int(x[3]) >= 0:
			wets += 1
			var firsts: Array = dealt.map(func(cs): return int(cs[0]) if (cs as Array).size() > 0 else -9)
			if not bool(h.get("wet", false)) or not firsts.has(int(x[3])):
				bad.append("saw a soaked card of seat %d in hand %d that wasn't soaked" % [j, hn])
	if int(rep.pk) > 0:
		bad.append("the spy got peek results without peeking")
	var m := {"hands_checked": hands, "showdown_views": shows, "soaked_views": wets, "packets": int(rep.packets), "problems": bad.size()}
	if not bad.is_empty():
		m["first"] = bad[0]
	var ok := bad.is_empty() and hands >= 5 and int(rep.packets) > 20
	print("LAB poker_noleak %s%s" % ["" if ok else "FAIL ", JSON.stringify(m)])
	game.get_tree().quit()



## Constant on-screen size for table labels (see the note where the pot label is made).
static func _small(l: Label3D, px: float) -> void:
	if l == null:
		return
	l.fixed_size = true
	l.pixel_size = px
	l.outline_size = 10


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## The rail (spawn_point). Seated in your chair: nothing to unstick (chips in hand are dropped).
func unstuck_allowed(p) -> String:
	if p.vehicle != null:
		return "You're in your chair: press Use to stand up first."
	return ""
