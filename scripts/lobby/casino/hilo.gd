extends "res://scripts/lobby/casino/wing_machine.gd"
## HI-LO (casino.md 3.11), in the Rec Room on the west wall: a tall card cabinet with one BIG playing card in
## its window. Type a bet, press DEAL: a card turns up. Press HIGHER or LOWER (each button is labelled with
## what you'd hold if you're right and your chance, e.g. "HIGHER x1.34 71%"): the next card flips up. Right:
## your multiplier grows, keep going or CASH OUT. Wrong: the stake is gone. The same rank again is a push
## ("SAME!": nothing changes, the new card is the one to beat). Ace low, king high.
##
## The maths: every card is drawn from a full fresh deck (52 cards, so every rank is 1 in 13). On a card of
## rank r (A=1..K=13) HIGHER wins on 13-r ranks and LOWER on r-1; ties push, so a guess is a fair bet at
## factor 12/(13-r) (HIGHER) or 12/(r-1) (LOWER). The house takes its edge once, on the first right guess:
## your multiplier after k right guesses = 0.95 x the product of the k factors. A fair game with one 5% cut
## means every way of playing returns 95% (minus the rounding down to whole chips); --lab=casino_hilo measures
## it over 200k simulated rounds of random play. Multipliers cap at x500 (cashed out for you).
## A can't-lose guess (HIGHER on an ace, LOWER on a king) just turns the next card: nothing changes.

const Card = preload("res://scripts/cards.gd")
const EDGE := 0.95
const CAP := 500.0
const CARD_S := 2.0           # the big card's scale (0.44 x 0.62 m)

var force: Array = []         # labs: the next cards drawn (ints 0..51), in order


func _init() -> void:
	super()
	id = "hilo"
	title = "HI-LO"
	spot = L.HILO
	yaw = 0.0
	tint = Color(0.9, 0.1, 0.2)


static func rank(c: int) -> int:
	return c % 13 + 1


static func factor(r: int, hi: bool) -> float:
	var n := (13 - r) if hi else (r - 1)
	return 12.0 / n if n > 0 else 0.0


## Chance the next card beats this one (ties push: not counted as a win), 0..1.
static func chance(r: int, hi: bool) -> float:
	return float((13 - r) if hi else (r - 1)) / 13.0


## The multiplier you'd hold after a right guess from `prod` (the product so far, 1 before the first).
static func next_mult(prod: float, r: int, hi: bool) -> float:
	return EDGE * prod * factor(r, hi)


func _draw_card() -> int:
	if not force.is_empty():
		return int(force.pop_front())
	return _rng.randi_range(0, 51)


# ------------------------------------------------------------------ server

func begin(_pid: int) -> void:
	var c := _draw_card()
	rnd.card = c
	rnd.prod = 1.0
	rnd.hist = [c]
	rnd.last = "deal"


func can(_pid: int, bid: String) -> bool:
	match bid:
		"play":
			return rnd.is_empty()
		"hi", "lo":
			return not rnd.is_empty() and factor(rank(int(rnd.card)), bid == "hi") >= 1.0
		"cash":
			return not rnd.is_empty() and int(rnd.step) > 0
	return false


func act(pid: int, bid: String) -> void:
	match bid:
		"play":
			play(pid)
		"hi", "lo":
			guess(bid == "hi")
		"cash":
			cash_out()


## A guess: the next card flips up.
func guess(hi: bool) -> void:
	if rnd.is_empty():
		return
	var r := rank(int(rnd.card))
	if factor(r, hi) < 1.0:
		return
	var c := _draw_card()
	var r2 := rank(c)
	rnd.card = c
	(rnd.hist as Array).append(c)
	if (rnd.hist as Array).size() > 7:
		(rnd.hist as Array).pop_front()
	if r2 == r or factor(r, hi) == 1.0:   # (a tie, or a can't-lose guess: a new card, nothing changes)
		rnd.last = "same" if r2 == r else "next"
		_dirty = true
		return
	if (r2 > r) == hi:
		rnd.prod = float(rnd.prod) * factor(r, hi)
		rnd.mult = EDGE * float(rnd.prod)
		rnd.step = int(rnd.step) + 1
		rnd.last = "right"
		_dirty = true
		if float(rnd.mult) >= CAP:
			rnd.mult = CAP
			cash_out("cap")
		return
	rnd.last = "wrong"
	bcast("_c_st", [state()])   # (the losing card shows before the round ends)
	bust()


func view() -> Dictionary:
	if rnd.is_empty():
		return {}
	return {"card": int(rnd.card), "prod": float(rnd.prod), "hist": (rnd.hist as Array).duplicate(), "last": str(rnd.last)}


## Labs: n random rounds (mostly the likelier guess, cash out at a random step 1..5), the server's own maths.
static func lab_rtp(n: int, seed_v := 31) -> Dictionary:
	var r := RandomNumberGenerator.new()
	r.seed = seed_v
	var bet := 0
	var paid := 0
	var wins := 0
	for i in n:
		var b := 10 + 5 * r.randi_range(0, 18)
		bet += b
		var prod := 1.0
		var steps := 0
		var target := r.randi_range(1, 5)
		var c := r.randi_range(0, 51)
		var alive := true
		while alive and steps < target:
			var rk := rank(c)
			var hi := rk < 7 if rk != 7 else r.randf() < 0.5
			if r.randf() < 0.03 and factor(rk, not hi) > 1.0:
				hi = not hi   # (now and then the long shot: rarely, they make the sum noisy)
			var c2 := r.randi_range(0, 51)
			var r2 := rank(c2)
			c = c2
			if r2 == rk or factor(rk, hi) == 1.0:
				continue
			if (r2 > rk) == hi:
				prod *= factor(rk, hi)
				steps += 1
				if EDGE * prod >= CAP:
					prod = CAP / EDGE
					break
			else:
				alive = false
		if alive:
			paid += pay_of(b, EDGE * prod)
			wins += 1
	return {"rounds": n, "rtp": float(paid) / bet, "cashed": float(wins) / n}


# ------------------------------------------------------------------ the look (every peer builds the buttons)

var _big: Node3D = null        # the big card (Card)
var _hist_n: Array = []        # the small cards along the bottom
var _shown := -2
var _hi_l: Label3D = null
var _lo_l: Label3D = null


## The card window: the big card stands up in it, facing the player.
static func card_xf(pos: Vector3, s: float) -> Transform3D:
	return Transform3D(Basis(Vector3(0, 0, -1), Vector3(1, 0, 0), Vector3(0, -1, 0)).scaled(Vector3.ONE * s), pos)


const BIG_AT := Vector3(0.44, 1.58, 0.0)
const HI_AT := Vector3(0.43, 1.6, 0.45)     # HIGHER / LOWER: big buttons on the face, either side of the card
const LO_AT := Vector3(0.43, 1.6, -0.45)


func build_game() -> void:
	desk_btn("play", 0.0, -0.02, {"glyph": "DEAL", "label": "DEAL BUTTON", "color": Color(0.35, 0.9, 0.3), "size": Vector3(0.34, 0.055, 0.22), "glyph_h": 0.085})
	desk_btn("cash", 0.0, -0.42, {"glyph": "CASH OUT", "label": "CASH OUT", "color": Color(1.0, 0.75, 0.15), "size": Vector3(0.36, 0.055, 0.22), "glyph_h": 0.065})
	btn.add(self, "hi", root, Buttons.face(HI_AT, Vector3(1, 0, 0), Vector3(0, 1, 0)), {"glyph": "HIGHER", "label": "HIGHER", "color": Color(0.3, 0.6, 1.0),
		"size": Vector3(0.38, 0.06, 0.3), "glyph_h": 0.05})
	btn.add(self, "lo", root, Buttons.face(LO_AT, Vector3(1, 0, 0), Vector3(0, 1, 0)), {"glyph": "LOWER", "label": "LOWER", "color": Color(0.95, 0.35, 0.55),
		"size": Vector3(0.38, 0.06, 0.3), "glyph_h": 0.05})
	Build.collider(self, Vector3(0.8, 2.6, 1.5), w(Vector3(0, 1.3, 0)), yaw)
	if Net.dedicated:
		return
	var body := tint
	# the cabinet: a tall box with a deep red frame round a green felt card window, a marquee on top
	Build.box(root, Vector3(0.8, 2.4, 1.5), Vector3(0, 1.2, 0), body.darkened(0.2), Vector3.ZERO, false)
	Build.box(root, Vector3(0.04, 0.96, 1.36), Vector3(0.41, 1.5, 0), Color(0.04, 0.3, 0.32), Vector3.ZERO, false)
	for y in [1.0, 2.0]:
		Build.box(root, Vector3(0.08, 0.06, 1.42), Vector3(0.42, y, 0), L.BRASS, Vector3.ZERO, false)
	for z in [-0.71, 0.71]:
		Build.box(root, Vector3(0.08, 1.04, 0.06), Vector3(0.42, 1.5, z), L.BRASS, Vector3.ZERO, false)
	Build.box(root, Vector3(0.9, 0.5, 1.6), Vector3(0.02, 2.63, 0), Color(0.15, 0.08, 0.12), Vector3.ZERO, false)
	L.neon(root, "HI-LO", Vector3(0.48, 2.64, 0), 64, Color(1.0, 0.85, 0.3), 90.0)
	for i in 10:   # bulbs round the marquee
		L.glow(root, Vector3(0.05, 0.07, 0.07), Vector3(0.48, 2.43 if i % 2 == 0 else 2.84, -0.72 + i * 0.16), Color(1, 0.8, 0.4), 2.6)
	build_led(Vector3(0.43, 2.17, 0), 1.3, 0.24)
	for at in [HI_AT, LO_AT]:   # arrows over HIGHER and under LOWER
		var up: bool = at == HI_AT
		var a: Label3D = _side_label(at + Vector3(0.01, 0.23 if up else -0.23, 0), Color(0.55, 0.8, 1.0) if up else Color(1.0, 0.6, 0.75))
		a.text = "▲" if up else "▼"
	_big = Card.new()
	_big.name = "BigCard"
	root.add_child(_big)
	_big.place(card_xf(BIG_AT, CARD_S), -1)
	for i in 6:
		var sc := Card.new()
		root.add_child(sc)
		sc.place(card_xf(Vector3(0.43, 1.13, -0.55 + i * 0.22), 0.55), -1)
		sc.visible = false
		_hist_n.append(sc)


func _side_label(at: Vector3, col: Color) -> Label3D:
	var l := Label3D.new()
	l.font_size = 48
	l.pixel_size = 0.0022
	l.outline_size = 8
	l.outline_modulate = Color(0.02, 0.1, 0.06)
	l.modulate = col
	l.double_sided = false
	l.rotation_degrees.y = 90
	l.position = at
	root.add_child(l)
	return l


func _odds(hi: bool) -> String:
	if not cs.get("on", false) or not cs.has("card"):
		return ""
	var r := rank(int(cs.card))
	if factor(r, hi) <= 0.0:
		return "-"
	if factor(r, hi) == 1.0:
		return "%s 100%%" % mult_s(float(cs.get("mult", 1.0))).replace("x", "×")
	return "%s %d%%" % [mult_s(next_mult(float(cs.get("prod", 1.0)), r, hi)).replace("x", "×"), int(round(chance(r, hi) * 100.0))]


## The hover label: "HIGHER ×1.34 · 71%".
func button_label(bid: String) -> String:
	if bid == "hi" or bid == "lo":
		var o := _odds(bid == "hi")
		return ("HIGHER" if bid == "hi" else "LOWER") + ("" if o == "" or o == "-" else " " + o.replace(" ", " · "))
	return ""


func lit(bid: String) -> bool:
	var on: bool = cs.get("on", false)
	match bid:
		"play":
			return not on
		"hi", "lo":
			return on and cs.has("card") and factor(rank(int(cs.card)), bid == "hi") >= 1.0
		"cash":
			return on and int(cs.get("step", 0)) > 0
	return false


func draw() -> void:
	if _big == null:
		return
	var on: bool = cs.get("on", false)
	var c := int(cs.get("card", -1))
	var last := str(cs.get("last", ""))
	if c != _shown and c >= 0:
		var fresh := _shown < -1 or last == "deal"
		_shown = c
		_big.deal(card_xf(BIG_AT + Vector3(0.25, 0.9, -0.2), CARD_S * 0.6), card_xf(BIG_AT, CARD_S), -1)
		_big.flip(c, Card.SLIDE)
		AudioS.at("clink", w(BIG_AT), 0.6, 1.2)
		if not fresh:
			get_tree().create_timer(Card.SLIDE + Card.FLIP * 0.5).timeout.connect(_flip_fx.bind(last))
	var hist: Array = cs.get("hist", [])
	var past := hist.slice(0, maxi(0, hist.size() - 1))
	for i in _hist_n.size():
		var k := past.size() - 1 - i
		var sc: Node3D = _hist_n[i]
		sc.visible = k >= 0
		if k >= 0 and int(sc.face) != int(past[k]):
			sc.place(card_xf(Vector3(0.43, 1.13, -0.55 + i * 0.22), 0.55), int(past[k]))
	var hi := _odds(true)
	var lo := _odds(false)
	for k in [["hi", hi, "HIGHER"], ["lo", lo, "LOWER"]]:
		var e: Dictionary = btn.all.get(id + "|" + str(k[0]), {})
		if e.get("glyph") != null:
			(e.glyph as Label3D).text = str(k[2]) + ("\n" + str(k[1]) if str(k[1]) != "" and str(k[1]) != "-" else "")
	if on:
		var m := float(cs.get("mult", 1.0))
		led_text("BET %s   %s\nCASH OUT %s" % [Chips.fmt(int(cs.bet)), mult_s(m).replace("x", "×"), Chips.fmt(pay_of(int(cs.bet), m)) if int(cs.get("step", 0)) > 0 else "-"],
			Color(0.45, 1.0, 0.55))
	else:
		led_idle("HIGHER OR LOWER?\nTYPE A BET, DEAL", Color(1.0, 0.85, 0.35))


func _flip_fx(last: String) -> void:
	var at := w(BIG_AT)
	match last:
		"right":
			pop("RIGHT!  " + mult_s(float(cs.get("mult", 1.0))).replace("x", "×"), Color(0.5, 1.0, 0.5), 0.8, 1.3)
			AudioS.at("jingle", at, 0.7, 1.2)
		"same":
			pop("SAME!  no change", Color(0.85, 0.9, 1.0), 0.7, 1.3)
			AudioS.at("tick", at, 0.8, 0.9)


func ended(why: String, pay: int, mult: float) -> void:
	if _big == null:
		return
	var delay := Card.SLIDE + Card.FLIP if why == "bust" else 0.0
	_hold = Time.get_ticks_msec() + int((delay + 3.5) * 1000.0)
	get_tree().create_timer(delay).timeout.connect(_end_show.bind(why, pay, mult))
	_shown = -2


func _end_show(why: String, pay: int, mult: float) -> void:
	show_end(why, pay, mult, "WRONG!")
	if pay > 0:
		led_hold("WIN %s\n%s" % [Chips.fmt(pay), mult_s(mult).replace("x", "×")], Color(1.0, 0.9, 0.3))
	else:
		led_hold("BUSTED\nTHE HOUSE THANKS YOU", Color(1.0, 0.4, 0.35))


func cam_from() -> Vector3:
	return Vector3(2.8, 1.98, 0.0)   # (2026-12-03: back a little, so the LED clears the HUD title and the keypad the key chips)


func cam_to() -> Vector3:
	return Vector3(0.4, 1.5, 0.0)
