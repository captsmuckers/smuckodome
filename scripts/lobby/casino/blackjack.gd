extends "res://scripts/lobby/casino/table.gd"
## Grandma's drop-in BLACKJACK table (casino.md 3.8), dealt with the match game's pure rules
## (games/blackjack/rules.gd: 6-deck shoe, dealer stands on all 17s, blackjack 3:2, dealer peeks).
## {use} at a chair sits you down. Betting: {grab} more, {slap} less, {jump} lock it in. Your hand:
## {grab} HIT, {slap} STAND, {jump} DOUBLE. Hands run continuously: the deal comes 20 s after the first
## locked bet, or as soon as everyone seated has locked. No hand count, no clock, no loans (that's the
## pity stack), no hot seat or double-or-nothing: it plays fair over time. (No splits at this table: a
## pair just plays as a hand.) The hole card never leaves the server until Grandma turns it over.

const Rules = preload("res://games/blackjack/rules.gd")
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

# client
var cs := {}
var _board: Label3D = null


func _init() -> void:
	id = "blackjack"
	steps = BETS
	limit = 500


static func seat_pos(i: int) -> Vector3:
	var a := deg_to_rad(30.0 + i * 30.0)
	return L.at(L.BJ + Vector3(cos(a), 0, sin(a)) * (L.BJ_R + 0.55))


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
		_board = Build.label(self, "", L.at(L.BJ + Vector3(0, 2.6, -0.6)), 26, Color(1, 0.95, 0.8))
		_board.pixel_size = 0.006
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
	var lines: Array = ["GRANDMA'S BLACKJACK"]
	var d: Array = s.get("dealer", [])
	if d.is_empty():
		lines.append(("Bets lock in %d s" % int(s.t)) if int(s.get("t", 0)) > 0 else "Place your bets")
	else:
		var names: Array = []
		for c in d:
			names.append(Rules.name_of(int(c)))
		lines.append("Grandma: %s%s" % [" ".join(PackedStringArray(names)), ("  (%s)" % Rules.describe(d)) if not d.has(-1) else ""])
	for row in s.get("seats", []):
		if str(row[0]) == "":
			continue
		var cards: Array = row[1]
		if cards.is_empty():
			lines.append("%s: %s" % [row[0], ("bet %d" % int(row[2])) if int(row[2]) > 0 else "choosing %d..." % int(row[3])])
		else:
			var cn: Array = []
			for c in cards:
				cn.append(Rules.name_of(int(c)))
			lines.append("%s: %s  %s  (%d)" % [row[0], " ".join(PackedStringArray(cn)), Rules.describe(cards), int(row[2])])
	_board.text = "\n".join(PackedStringArray(lines))


func seat_prompt(_p) -> String:
	var s: Array = casino.me.get("seat", [])
	var i: int = int(s[1]) if s.size() > 1 else 0
	var ph := str(cs.get("ph", "bets"))
	var row: Array = cs.get("seats", [])[i] if i < (cs.get("seats", []) as Array).size() else ["", [], 0, 25, false]
	if ph == "bets" and int(row[2]) == 0:
		return "{grab} bet more    {slap} bet less    {jump} lock in %d    {use} stand up" % int(row[3])
	if ph == "play" and not (row[1] as Array).is_empty() and not bool(row[4]):
		return "{grab} HIT    {slap} STAND    {jump} DOUBLE    {use} stand up"
	return "Grandma's dealing...    {use} stand up"


func prompt(p) -> String:
	if seat_near(p.global_position) >= 0 and held_by(p) == null:
		return "{use} sit at Grandma's blackjack table"
	return ""
