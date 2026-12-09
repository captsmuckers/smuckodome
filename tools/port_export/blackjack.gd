extends RefCounted
## Golden cases: games/blackjack/rules.gd (C#: port/core/Blackjack/BlackjackRules.cs, tests: port/tests/Blackjack).
## The worked example in port/HARNESS.md.

const Rules = preload("res://games/blackjack/rules.gd")
const SRC := "games/blackjack/rules.gd"


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 2112   # picks the random hands below; the hands themselves are written into "in"
	var items: Array

	# One card: rank, value, name_of (-1 = face down).
	items = []
	for c in range(-1, 52):
		items.append({"id": "card %d" % c, "in": {"c": c},
			"out": {"rank": Rules.rank(c) if c >= 0 else -1, "value": Rules.value(c) if c >= 0 else 0,
				"name": Rules.name_of(c), "peeks": Rules.dealer_peeks(c) if c >= 0 else false}})
	w.write_case("cards", SRC, items)

	# Hands: every 2-card rank pair (spades + hearts), plus 400 random 1-6 card hands and some with a face-down card.
	var hands: Array = []
	for a in 13:
		for b in 13:
			hands.append([a, b + 13])
	for k in 400:
		var h: Array = []
		for m in g.randi_range(1, 6):
			h.append(g.randi_range(0, 51))
		hands.append(h)
	hands.append_array([[0, -1], [-1, 12], [9, -1, 0], [], [0, 0, 0, 0, 6]])
	items = []
	for h in hands:
		var tt: Array = Rules.total(h)
		var split_rows: Array = []
		for n in [1, 3, 4]:
			split_rows.append([Rules.can_split(h, n, false), Rules.can_split(h, n, true)])
		items.append({"id": _name(h), "in": {"cards": h},
			"out": {"total": tt, "points": Rules.points(h), "bust": Rules.is_bust(h),
				"blackjack": Rules.is_blackjack(h), "blackjack_split": Rules.is_blackjack(h, true),
				"describe": Rules.describe(h), "describe_split": Rules.describe(h, true),
				"dealer_hits": Rules.dealer_hits(h), "can_split_1_3_4": split_rows,
				"can_double": [Rules.can_double(h, false), Rules.can_double(h, true)]}})
	w.write_case("hands", SRC, items)

	# Payouts: random player hand vs random dealer hand, bets, splits, hot seat; insurance on the same hands.
	items = []
	for k in 1500:
		var mine: Array = _deal(g, g.randi_range(2, 5))
		var dealer: Array = _deal(g, g.randi_range(2, 5))
		var bet := g.randi_range(1, 500)
		var from_split := g.randf() < 0.25
		var hot := g.randf() < 0.2
		items.append({"id": "pay#%d %s v %s" % [k, _name(mine), _name(dealer)],
			"in": {"cards": mine, "from_split": from_split, "bet": bet, "dealer": dealer, "hot": hot},
			"out": {"payout": Rules.payout(mine, from_split, bet, dealer, hot),
				"insurance_cost": Rules.insurance_cost(bet),
				"insurance_payout": Rules.insurance_payout(Rules.insurance_cost(bet), dealer)}})
	# The hand-picked cases from rules.gd self_test (A=0, T=9, K=12, pip n = n-1).
	for row in [[[0, 12], false, 20, [12, 8], false], [[0, 12], false, 25, [12, 8], false], [[0, 12], true, 20, [12, 8], false],
			[[0, 12], false, 20, [0, 11], false], [[12, 8, 1], false, 20, [0, 11], false], [[12, 7], false, 20, [12, 6], false],
			[[12, 6], false, 20, [12, 6], false], [[12, 5], false, 20, [12, 6], false], [[12, 5], false, 20, [12, 5, 12], false],
			[[12, 5, 12], false, 20, [12, 5, 12], false], [[4, 5, 12], false, 40, [12, 6], false], [[12, 7], false, 20, [12, 6], true],
			[[0, 12], false, 20, [12, 8], true], [[12, 5], false, 20, [12, 6], true], [[0, 12], false, 0, [12, 8], false]]:
		items.append({"id": "self_test %s v %s" % [_name(row[0]), _name(row[3])],
			"in": {"cards": row[0], "from_split": row[1], "bet": row[2], "dealer": row[3], "hot": row[4]},
			"out": {"payout": Rules.payout(row[0], row[1], row[2], row[3], row[4]),
				"insurance_cost": Rules.insurance_cost(row[2]),
				"insurance_payout": Rules.insurance_payout(Rules.insurance_cost(row[2]), row[3])}})
	w.write_case("payout", SRC, items)

	# Basic strategy: every 2-card rank pair x every upcard x can double x can split (when legal), plus random
	# 3-4 card hands (no split).
	items = []
	for a in 13:
		for b in range(a, 13):
			var h := [a, b + 13]
			var spl_opts := [false, true] if Rules.value(a) == Rules.value(b) else [false]
			var row: Array = []
			for up in 13:
				for dbl in [true, false]:
					for spl in spl_opts:
						row.append(Rules.basic(h, up, dbl, spl))
			items.append({"id": "basic %s" % _name(h), "in": {"cards": h, "order": "up 0..12, then can_double [true,false], then can_split [false(,true)]",
				"split_options": spl_opts}, "out": {"moves": row}})
	for k in 200:
		var h: Array = _deal(g, g.randi_range(3, 4))
		var up := g.randi_range(0, 51)
		var dbl := g.randf() < 0.3
		items.append({"id": "basic#%d %s v %s" % [k, _name(h), Rules.name_of(up)],
			"in": {"cards": h, "up": up, "can_double": dbl}, "out": {"move": Rules.basic(h, up, dbl, false)}})
	w.write_case("basic", SRC, items)

	# Shoes: new_shoe(rng seeded with s, decks) in full, and needs_shuffle at a few sizes.
	items = []
	for s in [1, 7, 42, 99, 2024, 123456, 999999, -3, 8675309, 31337]:
		for decks in [1, 2, 6, 8]:
			var rng := RandomNumberGenerator.new()
			rng.seed = s
			var shoe: Array = Rules.new_shoe(rng, decks)
			var needs: Array = []
			for left in [0, 12, 13, 77, 78, 103, 104, 200]:
				needs.append(Rules.needs_shuffle(shoe.slice(0, mini(left, shoe.size())), decks))
			items.append({"id": "shoe seed=%d decks=%d" % [s, decks], "in": {"seed": s, "decks": decks,
				"needs_shuffle_sizes": [0, 12, 13, 77, 78, 103, 104, 200]},
				"out": {"shoe": shoe, "needs_shuffle": needs, "state": rng.state}})
	w.write_case("shoe", SRC, items)


func _deal(g: RandomNumberGenerator, n: int) -> Array:
	var h: Array = []
	for m in n:
		h.append(g.randi_range(0, 51))
	return h


static func _name(h: Array) -> String:
	var parts := PackedStringArray()
	for c in h:
		parts.append(Rules.name_of(c))
	return "[" + " ".join(parts) + "]"
