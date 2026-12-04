extends "res://scripts/lobby/casino/table.gd"
## Grandma's drop-in BLACKJACK table (casino.md 3.8), dealt with the match game's pure rules
## (games/blackjack/rules.gd: 6-deck shoe, dealer stands on all 17s, blackjack 3:2, dealer peeks).
## Six places round the table, each with its own button console on the rail (casino/buttons.gd; the owner,
## 2026-11-29: "a table that seats up to 6... playing is interactive with buttons", no floor mat, no text
## line on the screen): a bet keypad (10 to 250) with its LED, and PLAY / HIT / STAND / DOUBLE, lit only
## when they're legal for that place. Your first press at a console takes that place (one at a time); walking
## away gives it up (a hand in play stands). PLAY puts the keypad's bet on the felt. Hands run continuously:
## the deal comes 20 s after the first bet, or as soon as everyone at a console has bet. The LED says what's
## up (your bet, YOUR TURN, WIN +50 / PUSH / LOSE); floating totals sit by each hand; the rules are on a
## plaque on the felt. No hand count, no clock, no loans (that's the pity stack), no splits (a pair just plays
## as a hand). The hole card never leaves the server until Grandma turns it over.

const Rules = preload("res://games/blackjack/rules.gd")
const Card = preload("res://scripts/cards.gd")
const SEATS := 6
const MIN_BET := 10
const MAX_BET := 250
const START_BET := 25
const SHUFFLE_AT := 0.5         # Grandma reshuffles at half a shoe (the match game's 25% left let a card counter
                                # with a 10-250 spread beat the ~0.9% edge: 2026-12-03 odds audit)
const BET_TIME := 20.0
const TURN := 20.0
const DEAL_GAP := 0.7
const SHOW := 4.0

var phase := "bets"
var timer := -1.0
var shoe: Array = []
var dealer: Array = []
var hands := {}                # seat -> {"pid", "cards", "bet", "done", "dbl", "t"}
var claims := {}               # server: seat -> pid (who's playing that place)
var kps: Array = []            # every peer: each place's keypad
var _rng := RandomNumberGenerator.new()
var _dirty := true
var _refresh := 0.0
var leaks := 0                 # labs: states sent with the hole card before it was turned over
var sent_states := 0
var st := {"hands": 0, "blackjacks": 0, "dealer_bj": 0, "busts": 0}

# client: real cards on the felt, animated from the same compact state (nothing extra is sent)
const TOP := 0.92              # felt height
const SPOT_R := 1.05           # a seat's card spot, from the table centre
const CON_R := 1.74            # the button consoles on the rail
const ANG0 := 25.0             # the places round the +Z arc: ANG0 + i * ANG_STEP degrees
const ANG_STEP := 26.0
const TILT := 32.0
const STEP := 0.115           # card spacing in a player's hand (the left half of each card shows)
const STEP_D := 0.17           # ...and in Grandma's
const DEAL_EVERY := 0.2        # the opening deal, one card at a time
const SHOE := Vector3(0.85, 0, -0.95)      # (table-relative) Grandma's shoe...
const DISCARD := Vector3(-0.85, 0, -0.95)  # ...and her discard rack
var cs := {}
var _board: Label3D = null     # a small status line (the hands themselves are on the felt)
var _cards := {}               # "s<seat>_<k>" / "d<k>" -> Card
var _totals: Array = []        # a floating Label3D per seat, then Grandma's
var _synced := false
var _label_t := -1.0           # the labels update once the cards they describe have landed


func _init() -> void:
	id = "blackjack"
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = MAX_BET * 2   # (a doubled bet)


static func _ang(i: int) -> float:
	return deg_to_rad(ANG0 + i * ANG_STEP)


## Where you stand to play place i (on the floor).
static func seat_pos(i: int) -> Vector3:
	var a := _ang(i)
	return L.at(L.BJ + Vector3(cos(a), 0, sin(a)) * (L.BJ_R + 0.85))


## Where seat i's cards lie (on the felt, between the chair and the middle of the table).
static func spot(i: int) -> Vector3:
	var a := _ang(i)
	return L.at(L.BJ + Vector3(cos(a), 0, sin(a)) * SPOT_R) + Vector3(0, TOP, 0)


## Card k of n in hand i (i = SEATS: Grandma's): flat, top toward Grandma, readable from the chair.
static func card_xf(i: int, k: int, n: int) -> Transform3D:
	var o: Vector3
	var b: Basis
	var w := STEP
	if i >= SEATS:
		o = L.at(L.BJ + Vector3(0, TOP, -0.68))
		b = Basis.looking_at(Vector3(0, 0, -1), Vector3.UP)
		w = STEP_D
	else:
		o = spot(i)
		b = Basis.looking_at(((L.at(L.BJ) - o) * Vector3(1, 0, 1)).normalized(), Vector3.UP)
	return Transform3D(b, o + b.x * ((k - (n - 1) * 0.5) * w) + Vector3(0, 0.002 + 0.003 * k, 0))


static func shoe_xf() -> Transform3D:
	return Transform3D(Basis.looking_at(Vector3(0, 0, -1), Vector3.UP).rotated(Vector3.UP, deg_to_rad(-20)), L.at(L.BJ + SHOE) + Vector3(0, TOP + 0.15, 0))


static func discard_xf(k: int) -> Transform3D:
	return Transform3D(Basis.looking_at(Vector3(0, 0, -1), Vector3.UP).rotated(Vector3.UP, deg_to_rad(20)), L.at(L.BJ + DISCARD) + Vector3(0, TOP + 0.09 + 0.002 * k, 0))


## The floating total by hand i (i = SEATS: Grandma's).
static func total_pos(i: int) -> Vector3:
	if i >= SEATS:
		return L.at(L.BJ + Vector3(0, TOP + 0.004, -0.3))   # on the felt in front of Grandma's cards
	var o := spot(i)
	return Vector3(0, L.C.y + TOP + 0.004, 0) + (o + ((o - L.at(L.BJ)) * Vector3(1, 0, 1)).normalized() * 0.52) * Vector3(1, 0, 1)   # on the felt, between the circle and the rail


## Place i's console: a slanted desk on the rail. Its frame: out (from the table), n (out of the desk top),
## d (along the desk, toward the player), right (the player's right).
static func con_frame(i: int) -> Dictionary:
	var a := _ang(i)
	var out := Vector3(cos(a), 0, sin(a))
	var t := deg_to_rad(TILT)
	return {"c": L.at(L.BJ) + out * CON_R + Vector3(0, 1.0, 0), "n": out * sin(t) + Vector3.UP * cos(t),
		"d": out * cos(t) - Vector3.UP * sin(t), "right": Vector3(sin(a), 0, -cos(a)), "out": out}


## A point on place i's console: u along it toward the player, z to the player's left.
static func on_con(f: Dictionary, u: float, z: float) -> Vector3:
	return (f.c as Vector3) + (f.d as Vector3) * u - (f.right as Vector3) * z


func seat_near(pos: Vector3) -> int:
	for i in SEATS:
		if ((pos - seat_pos(i)) * Vector3(1, 0, 1)).length() < 0.6 and pos.y - L.C.y < 2.0:
			return i
	return -1


## Place i's buttons (every peer). Left to right: the keypad, the presets, then the LED over PLAY / HIT
## (far row) and STAND / DOUBLE (near row).
const ACTS := [["play", "PLAY", Color(0.35, 0.85, 0.3), -0.08, 0.02], ["hit", "HIT", Color(0.95, 0.25, 0.2), -0.215, 0.02],
	["stand", "STAND", Color(1.0, 0.72, 0.12), -0.08, 0.11], ["double", "DOUBLE", Color(0.6, 0.45, 1.0), -0.215, 0.11]]


func _console(i: int) -> void:
	var f := con_frame(i)
	var n: Vector3 = f.n
	var d: Vector3 = f.d
	var right: Vector3 = f.right
	Build.collider(self, Vector3(0.34, 0.85, 0.34), (f.c as Vector3) + (f.out as Vector3) * 0.05 - Vector3(0, 0.6, 0), rad_to_deg(-_ang(i)))
	var kp := Keypad.new(btn, self, "s%d." % i, MIN_BET, MAX_BET, START_BET)
	kps.append(kp)
	kp.build_keys(self, on_con(f, -0.1, 0.32), right, d, n, 0.06, 0.068)
	kp.build_presets(self, on_con(f, -0.1, 0.085), right, d, n, 0.055, 0.068)
	kp.build_led(self, on_con(f, -0.11, -0.15) + n * 0.001, -d, n, 0.25, 0.085)
	for a in ACTS:
		btn.add(self, "s%d.%s" % [i, a[0]], self, Buttons.face(on_con(f, float(a[4]), float(a[3])), n, -d), {"glyph": a[1],
			"label": "%s BUTTON" % a[1], "color": a[2], "size": Vector3(0.12, 0.045, 0.075), "glyph_h": 0.03 if str(a[1]).length() > 4 else 0.04})
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.7, 0.04, 0.33)
	top.mesh = bm
	top.material_override = Build.mat(Color(0.2, 0.12, 0.08))
	top.transform = Buttons.face((f.c as Vector3) - n * 0.02, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(0.72, 0.03, 0.025)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_con(f, 0.165, 0.0) - n * 0.01, n, -d)
	add_child(trim)
	var post := Build.box(self, Vector3(0.12, 0.9, 0.12), (f.c as Vector3) - Vector3(0, 0.55, 0), Color(0.3, 0.18, 0.1), Vector3.ZERO, false)
	post.rotation.y = -_ang(i)


func build() -> void:
	L.visual(self, "blackjack_table", Transform3D(Basis(), L.at(L.BJ)), _look)
	Build.collider(self, Vector3(L.BJ_R * 2.0, 0.9, L.BJ_R * 1.2), L.at(L.BJ + Vector3(0, 0.45, -0.1)))
	for i in SEATS:
		_console(i)
	if not Net.dedicated:
		# each hand's total lies on the felt by its cards, read from that place (2026-11-29: no floating text,
		# no rules plaque: the rules are on the {scores} card)
		for i in SEATS + 1:
			var l := Build.label(self, "", total_pos(i), 30, Color.WHITE, false)
			l.pixel_size = 0.0028
			l.outline_size = 8
			l.double_sided = false
			var o := (total_pos(i) - L.at(L.BJ)) * Vector3(1, 0, 1)
			var out := o.normalized() if i < SEATS else Vector3(0, 0, 1)
			# lying flat, the text's bottom toward the player at that place (Grandma's: toward the room)
			l.basis = Basis((-out).cross(Vector3.UP), -out, Vector3.UP)
			_totals.append(l)


## Placeholder table (Layout.MODELS["blackjack_table"]): origin = table centre on the floor; the dealer
## stands at -Z, the 6 places on the +Z arc (seat_pos; their consoles are built by _console).
func _look(root: Node3D) -> void:
	Build.cyl(root, L.BJ_R, 0.08, Vector3(0, 0.88, 0), L.FELT, Vector3.ZERO, false)
	Build.cyl(root, L.BJ_R + 0.08, 0.06, Vector3(0, 0.84, 0), Color(0.4, 0.22, 0.12), Vector3.ZERO, false)
	Build.box(root, Vector3(L.BJ_R * 1.6, 0.8, 0.5), Vector3(0, 0.4, -0.2), Color(0.32, 0.2, 0.12), Vector3.ZERO, false)
	for i in SEATS:
		# the betting circle in front of each chair (the cards land just inside it)
		var c := spot(i) - L.at(L.BJ)
		var out := (c * Vector3(1, 0, 1)).normalized()
		Build.cyl(root, 0.15, 0.004, c + out * 0.34 + Vector3(0, 0.001, 0), L.BRASS, Vector3.ZERO, false)
		Build.cyl(root, 0.135, 0.004, c + out * 0.34 + Vector3(0, 0.002, 0), L.FELT.lightened(0.15), Vector3.ZERO, false)
	# Grandma's shoe (the cards come out of it) and her discard rack (they're swept into it)
	Build.box(root, Vector3(0.2, 0.13, 0.3), SHOE + Vector3(0, TOP + 0.065, 0), Color(0.45, 0.08, 0.1), Vector3(0, -20, 0), false)
	Build.box(root, Vector3(0.15, 0.02, 0.21), SHOE + Vector3(0, TOP + 0.135, 0), Color(0.75, 0.15, 0.15), Vector3(0, -20, 0), false)
	Build.box(root, Vector3(0.22, 0.08, 0.3), DISCARD + Vector3(0, TOP + 0.04, 0), Color(0.3, 0.18, 0.1), Vector3(0, 20, 0), false)


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))
	shoe = Rules.new_shoe(_rng)


func _card() -> int:
	if shoe.is_empty():
		shoe = Rules.new_shoe(_rng)
	return shoe.pop_back()


# ------------------------------------------------------------------ betting

func betting_open() -> bool:
	return phase == "bets" or phase == "play"


func in_range(p) -> bool:
	var i := _seat_of(p.peer_id)
	return i >= 0 and p.global_position.distance_to(con_frame(i).c) <= Buttons.REACH + 0.5


func legal(kind: String) -> bool:
	return (kind == "bet" and phase == "bets") or (kind == "double" and phase == "play")


func on_bet(pid: int, kind: String, amount: int) -> void:
	var s := _seat_of(pid)
	if kind == "bet":
		hands[s] = {"pid": pid, "cards": [], "bet": amount, "done": false, "dbl": false, "t": TURN}
		if timer < 0.0:
			timer = BET_TIME
		_check_all_locked()
	else:
		var h: Dictionary = hands[s]
		h.bet = int(h.bet) + amount
		h.dbl = true
		h.cards.append(_card())
		h.done = true
		if Rules.is_bust(h.cards):
			st.busts += 1
	_dirty = true


func _seat_of(pid: int) -> int:
	for i in claims:
		if int(claims[i]) == pid:
			return int(i)
	return -1


## Who plays place i (server), or null.
func player_at(i: int):
	var p = game.players_by_peer.get(int(claims.get(i, 0)))
	return p if p != null and is_instance_valid(p) else null


func _check_all_locked() -> void:
	for i in SEATS:
		if claims.has(i) and not hands.has(i):
			return
	if not hands.is_empty():
		timer = 0.01


## Machine buttons: "s<i>.<key>" (place i's keypad), "s<i>.play" / "hit" / "stand" / "double".
static func _split(bid: String) -> Array:
	var dot := bid.find(".")
	if not bid.begins_with("s") or dot < 2 or not bid.substr(1, dot - 1).is_valid_int():
		return [-1, ""]
	return [int(bid.substr(1, dot - 1)), bid.substr(dot + 1)]


func owner_of(place: String) -> int:
	var i: int = _split(place + ".x")[0]
	if i < 0 or i >= SEATS:
		return 0
	var h: Dictionary = hands.get(i, {})
	return int(claims.get(i, h.get("pid", 0)))


func button_enabled(pid: int, bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0 or i >= SEATS or int(claims.get(i, pid)) != pid:
		return false   # (someone else's place)
	var h: Dictionary = hands.get(i, {})
	match str(sp[1]):
		"play":
			return phase == "bets" and h.is_empty()
		"hit", "stand":
			return phase == "play" and not h.is_empty() and int(h.pid) == pid and not h.done
		"double":
			return phase == "play" and not h.is_empty() and int(h.pid) == pid and not h.done and Rules.can_double(h.cards)
	return true


func on_button(pid: int, bid: String) -> void:
	var sp := _split(bid)
	var i: int = sp[0]
	var kp = kps[i]
	_claim(i, pid)
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	match str(sp[1]):
		"play":
			if not kp.ok(pid, chips(pid)):
				kp.flash(pid, "NOT ENOUGH CHIPS" if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET else "BET %d-%d" % [MIN_BET, MAX_BET])
				if kp.value(pid) > chips(pid):
					casino.pity_check(pid)
				return
			if casino.try_bet(pid, id, "bet", kp.value(pid)) == "balance":
				kp.flash(pid, "NOT ENOUGH CHIPS")
				casino.pity_check(pid)
			kp.used(pid)
		"hit":
			var h: Dictionary = hands[i]
			h.cards.append(_card())
			h.t = TURN
			if Rules.points(h.cards) >= 21:
				h.done = true
				if Rules.is_bust(h.cards):
					st.busts += 1
			_dirty = true
		"stand":
			hands[i].done = true
			_dirty = true
		"double":
			if casino.try_bet(pid, id, "double", int(hands[i].bet)) != "":
				kp.flash(pid, "NOT ENOUGH CHIPS")


## Place i is this player's (their first press there); one place at a time.
func _claim(i: int, pid: int) -> void:
	if int(claims.get(i, 0)) == pid:
		return
	var old := _seat_of(pid)
	if old >= 0:
		_unclaim(old)
	claims[i] = pid
	_dirty = true


## Walked away (or gone): the place is free again; a hand in play stands.
func _unclaim(i: int) -> void:
	var pid := int(claims.get(i, 0))
	claims.erase(i)
	if hands.has(i) and int(hands[i].pid) == pid and phase == "play":
		hands[i].done = true
	_dirty = true


func tick(dt: float) -> void:
	for i in claims.keys():
		var p = player_at(int(i))
		if p == null or not casino.is_inside(p) or p.global_position.distance_to(con_frame(int(i)).c) > Buttons.REACH + 0.5:
			_unclaim(int(i))
	match phase:
		"bets":
			if timer >= 0.0:
				timer -= dt
				if timer <= 0.0:
					_deal()
		"play":
			var all_done := true
			for i in hands:
				var h: Dictionary = hands[i]
				if not h.done:
					h.t = float(h.t) - dt
					if float(h.t) <= 0.0:
						h.done = true   # the clock ran out: stand
						_dirty = true
					else:
						all_done = false
			if all_done:
				phase = "dealer"
				timer = DEAL_GAP
				_dirty = true
		"dealer":
			timer -= dt
			if timer <= 0.0:
				timer = DEAL_GAP
				if Rules.dealer_hits(dealer) and _anyone_live():
					dealer.append(_card())
					_dirty = true
				else:
					_pay()
		"show":
			timer -= dt
			if timer <= 0.0:
				phase = "bets"
				timer = -1.0
				hands.clear()
				dealer.clear()
				_dirty = true
	_refresh -= dt
	if _dirty or _refresh <= 0.0:
		_dirty = false
		_refresh = 3.0   # (a slow refresh; joiners get on_join)
		_send()


func _anyone_live() -> bool:
	for i in hands:
		if not Rules.is_bust(hands[i].cards):
			return true
	return false


func _deal() -> void:
	if shoe.size() < 52 * Rules.DECKS * SHUFFLE_AT:
		shoe = Rules.new_shoe(_rng)
	phase = "play"
	dealer = [_card(), _card()]
	for i in hands:
		var h: Dictionary = hands[i]
		h.cards = [_card(), _card()]
		h.t = TURN
		st.hands += 1
		if Rules.is_blackjack(h.cards):
			h.done = true
			st.blackjacks += 1
	sfx("tick", L.at(L.BJ + Vector3(0, 1, 0)), 0.8, 1.0)
	if Rules.dealer_peeks(dealer[0]) and Rules.is_blackjack(dealer):
		st.dealer_bj += 1
		for i in hands:
			hands[i].done = true
		phase = "dealer"
		timer = DEAL_GAP
	_dirty = true


func _pay() -> void:
	phase = "show"
	timer = SHOW
	for i in hands:
		var h: Dictionary = hands[i]
		var pay := Rules.payout(h.cards, false, int(h.bet), dealer)
		casino.settle(id, int(h.pid), int(h.bet), pay, true)   # (the LED at the place shows WIN / PUSH / LOSE)
	_dirty = true


## Gone: a bet before the deal comes back; dealt cards play out (the hand stands) and settle as usual.
func on_gone(pid: int) -> bool:
	if phase != "bets":
		return false
	for i in hands.keys():
		if int(hands[i].pid) == pid:
			hands.erase(i)
	_dirty = true
	_check_all_locked()   # (everyone left has bet: deal)
	return true


func teardown() -> void:
	hands.clear()


## What goes out: the hole card stays -1 until the dealer's turn.
func _state() -> Dictionary:
	var show_hole := phase == "dealer" or phase == "show"
	var d: Array = []
	for k in dealer.size():
		d.append(dealer[k] if k == 0 or show_hole else -1)
	var seats: Array = []
	for i in SEATS:
		var p = player_at(i)
		var h: Dictionary = hands.get(i, {})
		seats.append([p.pname if p != null else "", h.get("cards", []), int(h.get("bet", 0)), int(claims.get(i, 0)), bool(h.get("done", false))])
	return {"ph": phase, "t": ceili(maxf(timer, 0.0)), "dealer": d, "seats": seats}


func _send() -> void:
	var s := _state()
	sent_states += 1
	if not (phase == "dealer" or phase == "show") and (s.dealer as Array).size() > 1 and int(s.dealer[1]) != -1:
		leaks += 1
	bcast("_c_state", [s])


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [_state()])


@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	cs = s
	if _totals.is_empty():
		return
	_sync_cards()


func _status_line() -> String:
	match str(cs.get("ph", "bets")):
		"play":
			return "Hit or stand"
		"dealer":
			return "Grandma plays her hand"
		"show":
			return "Paying out"
	return ("Bets lock in %d s" % int(cs.t)) if int(cs.get("t", 0)) > 0 else "Type a bet, press PLAY"


## Every card the state says is on the table: key -> [hand, k, n, face] (hand SEATS = Grandma's).
func _wanted() -> Dictionary:
	var want := {}
	var d: Array = cs.get("dealer", [])
	for k in d.size():
		want["d%d" % k] = [SEATS, k, d.size(), int(d[k])]
	var rows: Array = cs.get("seats", [])
	for i in rows.size():
		var cards: Array = rows[i][1]
		for k in cards.size():
			want["s%d_%d" % [i, k]] = [i, k, cards.size(), int(cards[k])]
	return want


## Make the felt match the state. New cards slide out of the shoe (the opening deal one at a time, round
## the table from Grandma's left and then to her, the hole card face down), a hole card that's now known
## turns over, a growing hand re-centres, and cards that left the state are swept into the discard rack.
## The first state a client gets (joining mid-hand) is laid out without animation.
func _sync_cards() -> void:
	var want := _wanted()
	var gone: Array = []
	for key in _cards.keys():
		if not want.has(key):
			gone.append(key)
	gone.sort()
	for j in gone.size():
		var old = _cards[gone[j]]
		_cards.erase(gone[j])
		if is_instance_valid(old):
			old.dim(false)
			old.sweep(discard_xf(j % 8), 0.04 * j)
	var fresh: Array = []
	for key in want:
		var w: Array = want[key]
		var c = _cards.get(key)
		if c != null and is_instance_valid(c):
			c.slide(card_xf(w[0], w[1], w[2]))
			if int(w[3]) >= 0 and int(w[3]) != c.face:
				c.flip(int(w[3]), Card.SLIDE if c.busy() else 0.0)
		else:
			fresh.append([int(w[1]), int(w[0]), key])
	fresh.sort()   # by round, then seat (Grandma's card last in each round)
	var wait := 0.0
	for f in fresh:
		var w: Array = want[f[2]]
		var c := Card.new()
		add_child(c)
		_cards[f[2]] = c
		var xf := card_xf(w[0], w[1], w[2])
		var face: int = w[3]
		if not _synced:
			c.place(xf, face)
		elif int(w[0]) == SEATS and int(w[1]) == 1 and fresh.size() > 1:
			c.deal(shoe_xf(), xf, -1, wait)   # the hole card goes down face down, even when she turns it at once
			if face >= 0:
				c.flip(face, wait + Card.SLIDE + 0.5)
				wait += 0.5
			wait += DEAL_EVERY
		else:
			c.deal(shoe_xf(), xf, face, wait)
			wait += DEAL_EVERY
	if _synced and not fresh.is_empty():
		AudioS.at("tick", L.at(L.BJ + Vector3(0, 1, 0)), 0.5, 1.3)
	_synced = true
	_label_t = wait + (Card.SLIDE if not fresh.is_empty() else 0.0)
	set_process(true)


func _process(dt: float) -> void:
	if Net.dedicated:
		set_process(false)
		return
	if _label_t >= 0.0:
		_label_t -= dt
		if _label_t < 0.0:
			_label_hands()


## The small floating totals ("14", "soft 17", "BUST 24", "BLACKJACK!", then WIN / PUSH / LOSE at the
## pay-out), and busted hands fade on the felt.
func _label_hands() -> void:
	if _totals.is_empty():
		return
	var ph := str(cs.get("ph", "bets"))
	var d: Array = cs.get("dealer", [])
	var rows: Array = cs.get("seats", [])
	for i in SEATS:
		var l: Label3D = _totals[i]
		var row: Array = rows[i] if i < rows.size() else ["", [], 0, 25, false]
		var cards: Array = row[1]
		var bet := int(row[2])
		var txt := ""
		var col := Color(1, 1, 1)
		if not cards.is_empty():
			txt = Rules.describe(cards)
			if Rules.is_bust(cards):
				col = Color(1, 0.35, 0.3)
			elif Rules.is_blackjack(cards):
				txt = "BLACKJACK!"
				col = Color(1, 0.85, 0.25)
			if ph == "show" and not d.is_empty() and not d.has(-1):
				var pay := Rules.payout(cards, false, bet, d)
				txt += "  WIN" if pay > bet else ("  PUSH" if pay == bet else "  LOSE")
				if pay > bet:
					col = Color(0.5, 1, 0.5)
		elif bet > 0:
			txt = "%d chips" % bet
			col = Color(1, 0.9, 0.6)
		elif str(row[0]) != "" and ph == "bets":
			txt = str(row[0])   # (someone's at this place, no bet yet)
			col = Color(0.8, 0.8, 0.8)
		l.text = txt
		l.modulate = col
		for k in cards.size():
			var c = _cards.get("s%d_%d" % [i, k])
			if c != null and is_instance_valid(c):
				c.dim(Rules.is_bust(cards))
	var dl: Label3D = _totals[SEATS]
	if d.is_empty():
		dl.text = ""
	elif d.has(-1):
		dl.text = "Grandma: %s + ?" % Rules.describe([d[0]])
		dl.modulate = Color(1, 0.95, 0.8)
	else:
		dl.text = "Grandma: %s" % ("BLACKJACK!" if Rules.is_blackjack(d) else Rules.describe(d))
		dl.modulate = Color(1, 0.35, 0.3) if Rules.is_bust(d) else Color(1, 0.95, 0.8)
	_leds()


func _me_id() -> int:
	return Net.my_id() if multiplayer.has_multiplayer_peer() else 1


func _row(i: int) -> Array:
	var rows: Array = cs.get("seats", [])
	return rows[i] if i < rows.size() else ["", [], 0, 0, false]


## Each place's LED (on this client): your bet while you type it, then what matters at that place: BET IN 25,
## YOUR TURN, your total, WIN +50 / PUSH / LOSE; someone else's name at their place; NEXT HAND at a free one
## mid-hand.
func _leds() -> void:
	var ph := str(cs.get("ph", "bets"))
	var d: Array = cs.get("dealer", [])
	for i in mini(SEATS, kps.size()):
		var kp = kps[i]
		var row := _row(i)
		var who := int(row[3])
		var cards: Array = row[1]
		var bet := int(row[2])
		var txt := ""
		var col := Color(1, 0.85, 0.3)
		if who != 0 and who != _me_id():
			txt = str(row[0]).to_upper().substr(0, 10)
			col = Color(1, 0.6, 0.3)
		elif cards.is_empty():
			if bet > 0:
				txt = "BET IN %s" % Chips.fmt(bet)
			elif ph != "bets":
				txt = "NEXT HAND"
				col = Color(0.6, 0.6, 0.6)
		elif ph == "play" and not bool(row[4]):
			txt = "YOUR TURN %d" % Rules.points(cards) if who == _me_id() else Rules.describe(cards)
		elif ph == "show" and not d.is_empty() and not d.has(-1):
			var pay := Rules.payout(cards, false, bet, d)
			txt = "WIN +%s" % Chips.fmt(pay - bet) if pay > bet else ("PUSH" if pay == bet else "LOSE")
			col = Color(0.5, 1, 0.45) if pay > bet else (Color(1, 0.9, 0.5) if pay == bet else Color(1, 0.4, 0.35))
		else:
			txt = "BUST" if Rules.is_bust(cards) else Rules.describe(cards).to_upper()
		kp.status = txt
		kp.status_col = col
		kp.redraw(btn._my_chips())


## Client: lit = legal for me at that place now.
func button_lit(bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0 or i >= SEATS:
		return false
	var row := _row(i)
	var who := int(row[3])
	if who != 0 and who != _me_id():
		return false
	var ph := str(cs.get("ph", "bets"))
	var cards: Array = row[1]
	match str(sp[1]):
		"play":
			return ph == "bets" and int(row[2]) == 0
		"hit", "stand":
			return ph == "play" and who == _me_id() and not cards.is_empty() and not bool(row[4])
		"double":
			return ph == "play" and who == _me_id() and not cards.is_empty() and not bool(row[4]) and Rules.can_double(cards)
	return true


## At your place (after your first press at its console, while you're still in reach) the camera is at your
## eyes over the console: your cards and Grandma's across the felt, the buttons under you (you aim at them).
## Walking away (or the lobby ending) gives the orbit camera back. Screenshots (--cam) keep theirs.
func focus_xf(_p):
	if not btn.engaged(id):
		return null
	var i: int = _split(str(btn.last_press.bid))[0]
	if i < 0 or i >= SEATS:
		return null
	var c := L.at(L.BJ)
	var out := Vector3(cos(_ang(i)), 0, sin(_ang(i)))
	return {"xf": Transform3D(Basis(), c + out * 2.75 + Vector3(0, 2.0, 0)).looking_at(c + out * 1.0 + Vector3(0, TOP, 0), Vector3.UP), "key": i}


## (No card, no prompt line: the console's LED and the totals on the felt say it all; rules on the card.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
