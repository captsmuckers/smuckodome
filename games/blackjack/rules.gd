extends RefCounted
## Backyard Blackjack: the card rules, as pure functions (no nodes, no network), so they can be
## unit-tested (--lab=bj_rules) and nothing on the table can bend them.
##
## House rules: 6-deck shoe, reshuffle at 75% penetration, dealer STANDS on soft 17 (S17),
## dealer peeks for blackjack under an ace or a ten, blackjack pays 3:2 (rounded down),
## double on any first two cards (also after a split), split equal-value pairs up to 4 hands,
## split aces get one card each and can't be re-split, 21 after a split is not a blackjack,
## insurance (half the bet) pays 2:1. No surrender.
##
## A card is an int 0..51: suit * 13 + rank, rank 0 = ace ... 9 = ten, 10 J, 11 Q, 12 K.
## Suits: 0 spades, 1 hearts, 2 diamonds, 3 clubs (the row order of cards.png). -1 = face down.

const DECKS := 6
const RESHUFFLE_AT := 0.25    # reshuffle before a hand when less than this much of the shoe is left
const MAX_HANDS := 4          # splits: up to 4 hands per seat
const RANKS := ["A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K"]
const SUITS := ["S", "H", "D", "C"]


static func rank(c: int) -> int:
	return c % 13


## Blackjack value of one card: ace 1 (counted as 11 by total() when it fits), faces 10.
static func value(c: int) -> int:
	var r := rank(c)
	return 1 if r == 0 else mini(r + 1, 10)


static func name_of(c: int) -> String:
	if c < 0:
		return "??"
	return RANKS[rank(c)] + SUITS[c / 13]


## [total, soft]: the best total; soft = an ace is being counted as 11.
static func total(cards: Array) -> Array:
	var t := 0
	var aces := 0
	for c in cards:
		if c < 0:
			continue
		t += value(c)
		if rank(c) == 0:
			aces += 1
	if aces > 0 and t + 10 <= 21:
		return [t + 10, true]
	return [t, false]


static func points(cards: Array) -> int:
	return total(cards)[0]


static func is_bust(cards: Array) -> bool:
	return points(cards) > 21


## A natural: two cards, 21, and not a hand made by splitting.
static func is_blackjack(cards: Array, from_split := false) -> bool:
	return not from_split and cards.size() == 2 and points(cards) == 21


## "17", "soft 17", "BUST 24", "BLACKJACK"
static func describe(cards: Array, from_split := false) -> String:
	var tt := total(cards)
	if is_blackjack(cards, from_split):
		return "BLACKJACK"
	if tt[0] > 21:
		return "BUST %d" % tt[0]
	return ("soft %d" if tt[1] and tt[0] < 21 else "%d") % tt[0]


## Dealer stands on all 17s (including soft 17).
static func dealer_hits(cards: Array) -> bool:
	return points(cards) < 17


## The dealer peeks under an ace or a ten-value upcard.
static func dealer_peeks(up: int) -> bool:
	return value(up) == 1 or value(up) == 10


static func can_split(cards: Array, n_hands: int, split_aces := false) -> bool:
	return cards.size() == 2 and value(cards[0]) == value(cards[1]) and n_hands < MAX_HANDS and not split_aces


static func can_double(cards: Array, split_aces := false) -> bool:
	return cards.size() == 2 and not split_aces


## A fresh shuffled shoe. rng: a RandomNumberGenerator (seeded in tests).
static func new_shoe(rng: RandomNumberGenerator, decks := DECKS) -> Array:
	var shoe: Array = []
	for d in decks:
		for c in 52:
			shoe.append(c)
	for i in range(shoe.size() - 1, 0, -1):   # Fisher-Yates
		var j := rng.randi_range(0, i)
		var tmp = shoe[i]
		shoe[i] = shoe[j]
		shoe[j] = tmp
	return shoe


static func needs_shuffle(shoe: Array, decks := DECKS) -> bool:
	return shoe.size() < int(52 * decks * RESHUFFLE_AT)


## What a hand gets back at the end (the bet was already taken from the stack).
## bet: the total on this hand (doubled hands: the doubled amount). hot: the hot seat pays the profit twice.
## Returns chips to hand back: 0 = lost, bet = push, more = won.
static func payout(cards: Array, from_split: bool, bet: int, dealer: Array, hot := false) -> int:
	var mine := points(cards)
	var bj := is_blackjack(cards, from_split)
	var dbj := is_blackjack(dealer)
	var profit := 0
	if mine > 21:
		return 0                     # a bust loses, even if the dealer busts too
	if dbj:
		return bet if bj else 0      # dealer blackjack: only a blackjack pushes
	if bj:
		profit = bet * 3 / 2         # 3:2, rounded down
	else:
		var d := points(dealer)
		if d > 21 or mine > d:
			profit = bet
		elif mine == d:
			return bet
		else:
			return 0
	return bet + profit * (2 if hot else 1)


## Insurance: half the bet (rounded down) that the dealer has blackjack; pays 2:1.
static func insurance_cost(bet: int) -> int:
	return bet / 2


static func insurance_payout(cost: int, dealer: Array) -> int:
	return cost * 3 if is_blackjack(dealer) else 0


## Basic strategy for multi-deck S17, double after split allowed. Returns "H", "S", "D" or "P".
## (D means double if you can, otherwise hit; except soft 18, which stands if it can't double.)
static func basic(cards: Array, up: int, can_dbl: bool, can_spl: bool) -> String:
	var d := value(up)
	if d == 1:
		d = 11
	if can_spl:
		var v := value(cards[0])
		match v:
			1, 8:
				return "P"
			10:
				pass
			9:
				if d in [2, 3, 4, 5, 6, 8, 9]:
					return "P"
			7:
				if d <= 7:
					return "P"
			6:
				if d <= 6:
					return "P"
			5:
				pass   # treat as hard 10
			4:
				if d in [5, 6]:
					return "P"
			2, 3:
				if d <= 7:
					return "P"
	var tt := total(cards)
	var t: int = tt[0]
	if tt[1] and t < 21:
		match t:
			13, 14:
				return "D" if can_dbl and d in [5, 6] else "H"
			15, 16:
				return "D" if can_dbl and d in [4, 5, 6] else "H"
			17:
				return "D" if can_dbl and d in [3, 4, 5, 6] else "H"
			18:
				if d in [3, 4, 5, 6]:
					return "D" if can_dbl else "S"
				return "H" if d in [9, 10, 11] else "S"
			_:
				return "S"
	if t <= 8:
		return "H"
	if t == 9:
		return "D" if can_dbl and d in [3, 4, 5, 6] else "H"
	if t == 10:
		return "D" if can_dbl and d <= 9 else "H"
	if t == 11:
		return "D" if can_dbl else "H"
	if t == 12:
		return "S" if d in [4, 5, 6] else "H"
	if t <= 16:
		return "S" if d <= 6 else "H"
	return "S"


## The unit tests behind --lab=bj_rules. Returns {"pass": n, "fail": [messages]}.
static func self_test() -> Dictionary:
	var ok := [0]
	var bad: Array = []
	var check := func(cond: bool, what: String) -> void:
		if cond:
			ok[0] += 1
		else:
			bad.append(what)
	# Cards: A=0, 2..9 = 1..8, 10 = 9, J Q K = 10 11 12 (spades). Hearts +13.
	var A := 0
	var K := 12
	var Q := 11
	var T := 9
	var c := func(n: int) -> int: return n - 1   # pip card n (2..9) as spades
	check.call(total([A, c.call(6)]) == [17, true], "A6 is soft 17")
	check.call(total([A, c.call(6), c.call(5)]) == [12, false], "A65 is hard 12")
	check.call(total([A, A]) == [12, true], "AA is soft 12")
	check.call(total([A, A, T]) == [12, false], "AAT is hard 12")
	check.call(total([A, A, A, A, c.call(7)]) == [21, true], "AAAA7 is soft 21")
	check.call(total([K, Q, c.call(2)]) == [22, false], "KQ2 busts")
	check.call(is_bust([K, Q, c.call(2)]), "KQ2 is bust")
	check.call(is_blackjack([A, K]), "AK is blackjack")
	check.call(not is_blackjack([A, K], true), "AK after a split is not blackjack")
	check.call(not is_blackjack([c.call(7), c.call(7), c.call(7)]), "777 is not blackjack")
	check.call(describe([A, c.call(6)]) == "soft 17", "describe soft 17")
	check.call(describe([A, K]) == "BLACKJACK", "describe blackjack")
	check.call(describe([K, Q, c.call(5)]) == "BUST 25", "describe bust")
	check.call(total([A, -1]) == [11, true], "face-down card is not counted")
	# Dealer: hits 16, stands on hard and soft 17
	check.call(dealer_hits([K, c.call(6)]), "dealer hits 16")
	check.call(not dealer_hits([K, c.call(7)]), "dealer stands on hard 17")
	check.call(not dealer_hits([A, c.call(6)]), "dealer stands on soft 17 (S17)")
	check.call(dealer_hits([A, c.call(5)]), "dealer hits soft 16")
	check.call(dealer_hits([A, A, c.call(2), c.call(2)]), "dealer hits AA22 (soft 16)")
	check.call(dealer_peeks(A) and dealer_peeks(Q) and dealer_peeks(T) and not dealer_peeks(c.call(9)), "dealer peeks under A and tens only")
	# Splits and doubles
	check.call(can_split([c.call(8), c.call(8) + 13], 1), "88 can split")
	check.call(can_split([K, T], 1), "K10 can split (equal value)")
	check.call(not can_split([c.call(8), c.call(9)], 1), "89 can't split")
	check.call(not can_split([c.call(8), c.call(8)], MAX_HANDS), "no more than 4 hands")
	check.call(not can_split([A, A], 2, true), "split aces don't re-split")
	check.call(not can_split([c.call(8), c.call(8), c.call(2)], 1), "three cards can't split")
	check.call(can_double([c.call(5), c.call(6)]), "double on 2 cards")
	check.call(not can_double([c.call(5), c.call(3), c.call(3)]), "no double on 3 cards")
	check.call(not can_double([A, c.call(9)], true), "no double on split aces")
	# Payouts (bet 20)
	check.call(payout([A, K], false, 20, [K, c.call(9)]) == 50, "blackjack pays 3:2 (20 -> 50)")
	check.call(payout([A, K], false, 25, [K, c.call(9)]) == 62, "blackjack 3:2 rounds down (25 -> 62)")
	check.call(payout([A, K], true, 20, [K, c.call(9)]) == 40, "21 after a split pays 1:1")
	check.call(payout([A, K], false, 20, [A, Q]) == 20, "blackjack vs dealer blackjack pushes")
	check.call(payout([K, c.call(9), c.call(2)], false, 20, [A, Q]) == 0, "21 loses to dealer blackjack")
	check.call(payout([K, c.call(8)], false, 20, [K, c.call(7)]) == 40, "18 beats 17")
	check.call(payout([K, c.call(7)], false, 20, [K, c.call(7)]) == 20, "17 pushes 17")
	check.call(payout([K, c.call(6)], false, 20, [K, c.call(7)]) == 0, "16 loses to 17")
	check.call(payout([K, c.call(6)], false, 20, [K, c.call(6), K]) == 40, "dealer bust pays")
	check.call(payout([K, c.call(6), K], false, 20, [K, c.call(6), K]) == 0, "player bust loses even if dealer busts")
	check.call(payout([c.call(5), c.call(6), K], false, 40, [K, c.call(7)]) == 80, "doubled 21 pays double bet")
	check.call(payout([K, c.call(8)], false, 20, [K, c.call(7)], true) == 60, "hot seat pays the profit twice")
	check.call(payout([A, K], false, 20, [K, c.call(9)], true) == 80, "hot seat blackjack: 20 + 2*30")
	check.call(payout([K, c.call(6)], false, 20, [K, c.call(7)], true) == 0, "hot seat loses normally")
	check.call(insurance_cost(25) == 12 and insurance_payout(10, [A, K]) == 30 and insurance_payout(10, [A, c.call(9)]) == 0, "insurance 2:1")
	# Shoe
	var rng := RandomNumberGenerator.new()
	rng.seed = 7
	var shoe := new_shoe(rng)
	var counts := {}
	for x in shoe:
		counts[x] = counts.get(x, 0) + 1
	check.call(shoe.size() == 312 and counts.size() == 52 and counts.values().min() == 6 and counts.values().max() == 6, "6-deck shoe has 6 of every card")
	check.call(not needs_shuffle(shoe) and needs_shuffle(shoe.slice(0, 70)), "reshuffle below 25%")
	# Basic strategy spot checks
	check.call(basic([T, c.call(6)], c.call(7), true, false) == "H", "16 v 7 hits")
	check.call(basic([T, c.call(6)], c.call(6), true, false) == "S", "16 v 6 stands")
	check.call(basic([c.call(5), c.call(6)], T, true, false) == "D", "11 v 10 doubles")
	check.call(basic([c.call(8), c.call(8)], T, true, true) == "P", "88 splits")
	check.call(basic([A, A], c.call(6), true, true) == "P", "AA splits")
	check.call(basic([T, K], c.call(6), true, true) == "S", "tens stand")
	check.call(basic([A, c.call(7)], c.call(9), true, false) == "H", "soft 18 v 9 hits")
	check.call(basic([A, c.call(7)], c.call(4), false, false) == "S", "soft 18 v 4 stands when it can't double")
	check.call(basic([c.call(2), c.call(2) + 13], c.call(4), true, true) == "P", "22 v 4 splits")
	return {"pass": ok[0], "fail": bad}
