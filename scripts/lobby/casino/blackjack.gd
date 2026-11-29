extends "res://scripts/lobby/casino/table.gd"
## Grandma's drop-in BLACKJACK table (casino.md 3.8), dealt with the match game's pure rules
## (games/blackjack/rules.gd: 6-deck shoe, dealer stands on all 17s, blackjack 3:2, dealer peeks).
## {use} at a chair sits you down. Betting: {grab} more, {slap} less, {jump} lock it in. Your hand:
## {grab} HIT, {slap} STAND, {jump} DOUBLE. Hands run continuously: the deal comes 20 s after the first
## locked bet, or as soon as everyone seated has locked. No hand count, no clock, no loans (that's the
## pity stack), no hot seat or double-or-nothing: it plays fair over time. (No splits at this table: a
## pair just plays as a hand.) The hole card never leaves the server until Grandma turns it over.

const Rules = preload("res://games/blackjack/rules.gd")
const Card = preload("res://scripts/cards.gd")
const SEATS := 5
const BETS := [10, 25, 50, 100, 250]
const BET_TIME := 20.0
const TURN := 20.0
const DEAL_GAP := 0.7
const SHOW := 4.0

var phase := "bets"
var timer := -1.0
var shoe: Array = []
var dealer: Array = []
var hands := {}                # seat -> {"pid", "cards", "bet", "done", "dbl", "t"}
var step := {}                 # seat -> bet index
var _rng := RandomNumberGenerator.new()
var _dirty := true
var _refresh := 0.0
var leaks := 0                 # labs: states sent with the hole card before it was turned over
var sent_states := 0
var st := {"hands": 0, "blackjacks": 0, "dealer_bj": 0, "busts": 0}

# client: real cards on the felt, animated from the same compact state (nothing extra is sent)
const TOP := 0.92              # felt height
const SPOT_R := 1.0            # a seat's card spot, from the table centre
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
	steps = BETS
	limit = 500


static func seat_pos(i: int) -> Vector3:
	var a := deg_to_rad(30.0 + i * 30.0)
	return L.at(L.BJ + Vector3(cos(a), 0, sin(a)) * (L.BJ_R + 0.55))


## Where seat i's cards lie (on the felt, between the chair and the middle of the table).
static func spot(i: int) -> Vector3:
	var a := deg_to_rad(30.0 + i * 30.0)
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
		return L.at(L.BJ + Vector3(0, TOP + 0.32, -0.95))
	var o := spot(i)
	return o + ((o - L.at(L.BJ)) * Vector3(1, 0, 1)).normalized() * 0.34 + Vector3(0, 0.06, 0)   # over the betting circle


static func seat_xf(i: int) -> Transform3D:
	var p := seat_pos(i)
	var to := (L.at(L.BJ) - p) * Vector3(1, 0, 1)
	return Transform3D(Basis.looking_at(to.normalized(), Vector3.UP), p + Vector3(0, 0.9, 0))


func seat_near(pos: Vector3) -> int:
	for i in SEATS:
		if ((pos - seat_pos(i)) * Vector3(1, 0, 1)).length() < 0.75 and pos.y - L.C.y < 2.0:
			return i
	return -1


func build() -> void:
	L.visual(self, "blackjack_table", Transform3D(Basis(), L.at(L.BJ)), _look)
	Build.collider(self, Vector3(L.BJ_R * 2.0, 0.9, L.BJ_R * 1.2), L.at(L.BJ + Vector3(0, 0.45, -0.1)))
	if not Net.dedicated:
		_board = Build.label(self, "", L.at(L.BJ + Vector3(0, 2.3, -0.9)), 26, Color(1, 0.95, 0.8))
		_board.pixel_size = 0.004
		for i in SEATS + 1:
			var l := Build.label(self, "", total_pos(i), 30, Color.WHITE)
			l.pixel_size = 0.0035
			l.outline_size = 10
			_totals.append(l)
	key_hint("BLACKJACK: {use} at a chair to sit", L.at(L.BJ + Vector3(0, 1.9, L.BJ_R + 1.2)), 6.0)


## Placeholder table (Layout.MODELS["blackjack_table"]): origin = table centre on the floor; the dealer
## stands at -Z, the 5 chairs on the +Z arc (seat_pos).
func _look(root: Node3D) -> void:
	Build.cyl(root, L.BJ_R, 0.08, Vector3(0, 0.88, 0), L.FELT, Vector3.ZERO, false)
	Build.cyl(root, L.BJ_R + 0.08, 0.06, Vector3(0, 0.84, 0), Color(0.4, 0.22, 0.12), Vector3.ZERO, false)
	Build.box(root, Vector3(L.BJ_R * 1.6, 0.8, 0.5), Vector3(0, 0.4, -0.2), Color(0.32, 0.2, 0.12), Vector3.ZERO, false)
	for i in SEATS:
		var p := seat_pos(i) - L.at(L.BJ)
		Build.cyl(root, 0.24, 0.08, p + Vector3(0, 0.55, 0), Color(0.6, 0.1, 0.15), Vector3.ZERO, false)
		Build.cyl(root, 0.04, 0.55, p + Vector3(0, 0.27, 0), L.BRASS, Vector3.ZERO, false)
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
	var s: Array = casino.seat_of(p)
	return not s.is_empty() and s[0] == id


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
	var p = game.players_by_peer.get(pid)
	var s: Array = casino.seat_of(p)
	return int(s[1]) if not s.is_empty() and s[0] == id else -1


func _check_all_locked() -> void:
	for i in SEATS:
		if casino.seated_in(id, i) != null and not hands.has(i):
			return
	if not hands.is_empty():
		timer = 0.01


func tick(dt: float) -> void:
	# Sit down
	for p in inside_players():
		if (pressed(p.peer_id) & 8) and casino.seat_of(p).is_empty() and p.grab_target == null:
			var i := seat_near(p.global_position)
			if i >= 0 and casino.seated_in(id, i) == null:
				casino.sit(p, id, i, seat_xf(i))
				_dirty = true
	# Seated buttons
	for i in SEATS:
		var p = casino.seated_in(id, i)
		if p == null:
			continue
		var pid: int = p.peer_id
		var pr := pressed(pid)
		if phase == "bets" and not hands.has(i):
			var k := int(step.get(i, 1))
			if pr & 2:
				step[i] = mini(k + 1, BETS.size() - 1)
				_dirty = true
			if pr & 4:
				step[i] = maxi(k - 1, 0)
				_dirty = true
			if pr & 1:
				var err: String = casino.try_bet(pid, id, "bet", BETS[int(step.get(i, 1))])
				if err == "balance":
					note(pid, "Not enough chips for that bet", false)
					casino.pity_check(pid)
		elif phase == "play" and hands.has(i) and int(hands[i].pid) == pid and not hands[i].done:
			var h: Dictionary = hands[i]
			if pr & 2:
				h.cards.append(_card())
				h.t = TURN
				if Rules.points(h.cards) >= 21:
					h.done = true
					if Rules.is_bust(h.cards):
						st.busts += 1
				_dirty = true
			elif pr & 4:
				h.done = true
				_dirty = true
			elif (pr & 1) and Rules.can_double(h.cards):
				var err: String = casino.try_bet(pid, id, "double", int(h.bet))
				if err == "balance":
					note(pid, "Not enough chips to double", false)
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
	if Rules.needs_shuffle(shoe):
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
		casino.settle(id, int(h.pid), int(h.bet), pay, true)
		if pay > int(h.bet):
			note(int(h.pid), "%s beats Grandma: +%d chips" % [Rules.describe(h.cards), pay], false)
	_dirty = true


func on_stand(pid: int, idx: int) -> void:
	if hands.has(idx) and int(hands[idx].pid) == pid and phase == "play":
		hands[idx].done = true   # walked away: stands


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
		var p = casino.seated_in(id, i)
		var h: Dictionary = hands.get(i, {})
		seats.append([p.pname if p != null else "", h.get("cards", []), int(h.get("bet", 0)), BETS[int(step.get(i, 1))], bool(h.get("done", false))])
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
	if _board == null:
		return
	_sync_cards()
	_board.text = "GRANDMA'S BLACKJACK\n" + _status_line()


func _status_line() -> String:
	match str(cs.get("ph", "bets")):
		"play":
			return "Hit or stand"
		"dealer":
			return "Grandma plays her hand"
		"show":
			return "Paying out"
	return ("Bets lock in %d s" % int(cs.t)) if int(cs.get("t", 0)) > 0 else "Sit down and bet"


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
			txt = "bet %d?" % int(row[3])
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


## Seated here, the camera frames the table from behind your chair: your cards up close, Grandma's across
## the felt. Standing up (or the lobby ending) gives the orbit camera back. Screenshots (--cam) keep theirs.
func focus_xf(_p):
	var s: Array = casino.me.get("seat", [])
	if s.size() < 2 or str(s[0]) != id:
		return null
	var c := L.at(L.BJ)
	var out := ((spot(int(s[1])) - c) * Vector3(1, 0, 1)).normalized()
	return Transform3D(Basis(), c + out * 2.75 + Vector3(0, 2.25, 0)).looking_at(c + out * 0.2 + Vector3(0, TOP, 0), Vector3.UP)


func seat_prompt(_p) -> String:
	var s: Array = casino.me.get("seat", [])
	var i: int = int(s[1]) if s.size() > 1 else 0
	var ph := str(cs.get("ph", "bets"))
	var row: Array = cs.get("seats", [])[i] if i < (cs.get("seats", []) as Array).size() else ["", [], 0, 25, false]
	if ph == "bets" and int(row[2]) == 0:
		return "{grab} bet more    {slap} bet less    {jump} lock in %d    {use} stand up" % int(row[3])
	if ph == "play" and not (row[1] as Array).is_empty() and not bool(row[4]):
		return "You: %s    {grab} HIT    {slap} STAND    {jump} DOUBLE    {use} stand up" % Rules.describe(row[1])
	return "Grandma's dealing...    {use} stand up"


func panel(p) -> Dictionary:
	var s: Array = casino.me.get("seat", [])
	var seated := s.size() > 1 and str(s[0]) == id
	if not seated and (seat_near(p.global_position) < 0 or held_by(p) != null):
		return {}
	var card := {"title": "GRANDMA'S BLACKJACK", "how": "Beat Grandma's hand without going over 21. Blackjack pays 3:2; she stands on 17.",
		"bet": "Table bets 10 to 250"}
	if seated:
		var i: int = int(s[1])
		var rows: Array = cs.get("seats", [])
		var row: Array = rows[i] if i < rows.size() else ["", [], 0, 25, false]
		card.bet = "Your bet %d" % int(row[3]) + ("" if int(row[2]) == 0 else " (locked in)")
		card.keys = seat_prompt(p)
	else:
		card.keys = "{use} sit down"
	return card


func prompt(p) -> String:
	if seat_near(p.global_position) >= 0 and held_by(p) == null:
		return "{use} sit at Grandma's blackjack table"
	return ""
