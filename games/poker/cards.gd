extends RefCounted
## Texas Hold'em maths for Backyard Poker: cards, hand ranking, side pots, bot equity.
## Pure functions, unit-tested by --lab=poker_eval. Cheats and table chaos never touch this file:
## whatever cards end up in a hand, the hand is ranked by these rules.
##
## A card is an int 0..51: rank = c / 4 (0 = deuce .. 12 = ace), suit = c % 4 (clubs, diamonds,
## hearts, spades). That is also its cell in cards.png (column = rank, row = suit; column 13 = backs).

const RANK_CH := "23456789TJQKA"
const RANK_NAME := ["2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A"]
const RANK_WORD := ["Deuce", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Jack", "Queen", "King", "Ace"]
const RANK_PLURAL := ["Deuces", "Threes", "Fours", "Fives", "Sixes", "Sevens", "Eights", "Nines", "Tens", "Jacks", "Queens", "Kings", "Aces"]
const SUIT_CH := "cdhs"
const SUIT_NAME := ["clubs", "diamonds", "hearts", "spades"]
const CATS := ["High card", "Pair", "Two pair", "Three of a kind", "Straight", "Flush", "Full house", "Four of a kind", "Straight flush"]


const ATLAS := "res://games/poker/cards.png"
static var _atlas: Texture2D = null


## The card atlas. Content updates ship the raw .png without Godot's import, so if the imported
## texture isn't there (or won't load) read the PNG ourselves.
static func atlas() -> Texture2D:
	if _atlas != null:
		return _atlas
	if ResourceLoader.exists(ATLAS):
		_atlas = load(ATLAS) as Texture2D
	if _atlas == null:
		var buf := FileAccess.get_file_as_bytes(ATLAS)
		var img := Image.new()
		if buf.size() > 0 and img.load_png_from_buffer(buf) == OK:
			img.generate_mipmaps()
			_atlas = ImageTexture.create_from_image(img)
	return _atlas


static func rank(c: int) -> int:
	return c / 4


static func suit(c: int) -> int:
	return c % 4


## "Kc", "Td", "2s" -> card (-1 if it isn't one). Tests and debugging.
static func parse(s: String) -> int:
	if s.length() != 2:
		return -1
	var r := RANK_CH.find(s[0].to_upper())
	var su := SUIT_CH.find(s[1].to_lower())
	return -1 if r < 0 or su < 0 else r * 4 + su


static func parse_list(s: String) -> Array:
	var out: Array = []
	for w in s.split(" ", false):
		out.append(parse(w))
	return out


## "K of spades" style short text: "K♠" would need a font with suit glyphs, so: "Ks".
static func short(c: int) -> String:
	return RANK_NAME[rank(c)] + SUIT_CH[suit(c)]


static func long(c: int) -> String:
	return "%s of %s" % [RANK_WORD[rank(c)], SUIT_NAME[suit(c)]]


static func new_deck() -> Array:
	var d: Array = []
	for c in 52:
		d.append(c)
	d.shuffle()
	return d


# ------------------------------------------------------------------ hand ranking

## Score of the best 5-card poker hand among 5 to 7 cards. Higher is better; equal = split.
## Encoding: category (0 high card .. 8 straight flush) then up to five tie-break ranks, 4 bits each.
static func eval(cards: Array) -> int:
	var cnt := PackedInt32Array()
	cnt.resize(13)
	var smask := [0, 0, 0, 0]
	var scount := [0, 0, 0, 0]
	var mask := 0
	for c in cards:
		var r: int = c / 4
		var s: int = c % 4
		cnt[r] += 1
		smask[s] |= 1 << r
		scount[s] += 1
		mask |= 1 << r
	var flush_s := -1
	for s in 4:
		if scount[s] >= 5:
			flush_s = s
			var sf := straight_top(smask[s])
			if sf >= 0:
				return _score(8, [sf])
	var quads: Array = []
	var trips: Array = []
	var pairs: Array = []
	var singles: Array = []
	for r in range(12, -1, -1):
		match cnt[r]:
			4: quads.append(r)
			3: trips.append(r)
			2: pairs.append(r)
			1: singles.append(r)
	if not quads.is_empty():
		var q: int = quads[0]
		for r in range(12, -1, -1):
			if r != q and cnt[r] > 0:
				return _score(7, [q, r])
		return _score(7, [q])
	if trips.size() >= 2 or (trips.size() == 1 and not pairs.is_empty()):
		var t: int = trips[0]
		var p := -1
		if trips.size() >= 2:
			p = trips[1]
		if not pairs.is_empty():
			p = maxi(p, pairs[0])
		return _score(6, [t, p])
	if flush_s >= 0:
		return _score(5, top_ranks(smask[flush_s], 5))
	var st := straight_top(mask)
	if st >= 0:
		return _score(4, [st])
	if trips.size() == 1:
		return _score(3, [trips[0]] + singles.slice(0, 2))
	if pairs.size() >= 2:
		var rest: Array = singles.duplicate()
		if pairs.size() >= 3:
			rest.append(pairs[2])
		rest.sort()
		rest.reverse()
		return _score(2, [pairs[0], pairs[1]] + rest.slice(0, 1))
	if pairs.size() == 1:
		return _score(1, [pairs[0]] + singles.slice(0, 3))
	return _score(0, singles.slice(0, 5))


## Top rank of the highest 5-in-a-row in a rank bit mask (the wheel A-2-3-4-5 counts, top = the 5), or -1.
static func straight_top(m: int) -> int:
	var mm := (m << 1) | (1 if m & (1 << 12) else 0)   # bit 0 = ace played low
	for top in range(13, 3, -1):
		if (mm >> (top - 4)) & 0x1F == 0x1F:
			return top - 1
	return -1


static func top_ranks(m: int, n: int) -> Array:
	var out: Array = []
	for r in range(12, -1, -1):
		if m & (1 << r):
			out.append(r)
			if out.size() == n:
				break
	return out


static func _score(cat: int, ks: Array) -> int:
	var v := cat
	for i in 5:
		v = v * 16 + ((int(ks[i]) + 1) if i < ks.size() else 0)
	return v


static func category(score: int) -> int:
	return score >> 20


static func _kick(score: int, i: int) -> int:
	return ((score >> (16 - 4 * i)) & 15) - 1


## "Full house, Sevens full of Kings", "Pair of Aces", "Royal flush"...
static func describe(score: int) -> String:
	var k0 := _kick(score, 0)
	var k1 := _kick(score, 1)
	match category(score):
		8: return "Royal flush" if k0 == 12 else "Straight flush, %s high" % RANK_WORD[k0]
		7: return "Four %s" % RANK_PLURAL[k0]
		6: return "Full house, %s full of %s" % [RANK_PLURAL[k0], RANK_PLURAL[k1]]
		5: return "Flush, %s high" % RANK_WORD[k0]
		4: return "Straight, %s high" % RANK_WORD[k0]
		3: return "Three %s" % RANK_PLURAL[k0]
		2: return "Two pair, %s and %s" % [RANK_PLURAL[k0], RANK_PLURAL[k1]]
		1: return "Pair of %s" % RANK_PLURAL[k0]
	return "%s high" % RANK_WORD[k0]


## A second, deliberately naive ranker (every 5-card subset, group-and-sort) that the lab
## compares against eval() on thousands of random hands.
static func eval_brute(cards: Array) -> int:
	var best := -1
	var n := cards.size()
	for a in n:
		for b in range(a + 1, n):
			for c in range(b + 1, n):
				for d in range(c + 1, n):
					for e in range(d + 1, n):
						best = maxi(best, _eval5([cards[a], cards[b], cards[c], cards[d], cards[e]]))
	return best


static func _eval5(h: Array) -> int:
	var ranks: Array = []
	var flush := true
	for c in h:
		ranks.append(c / 4)
		if c % 4 != h[0] % 4:
			flush = false
	ranks.sort()
	ranks.reverse()
	var uniq := true
	for i in 4:
		if ranks[i] == ranks[i + 1]:
			uniq = false
	var st := -1
	if uniq:
		if ranks[0] - ranks[4] == 4:
			st = ranks[0]
		elif ranks == [12, 3, 2, 1, 0]:
			st = 3
	if st >= 0:
		return _score(8 if flush else 4, [st])
	if flush:
		return _score(5, ranks)
	var groups := {}
	for r in ranks:
		groups[r] = groups.get(r, 0) + 1
	var g: Array = []
	for r in groups:
		g.append([groups[r], r])
	g.sort_custom(func(x, y): return x[0] > y[0] or (x[0] == y[0] and x[1] > y[1]))
	var ks: Array = []
	for x in g:
		ks.append(x[1])
	var shape: Array = []
	for x in g:
		shape.append(x[0])
	var cat := 0
	if shape == [4, 1]:
		cat = 7
	elif shape == [3, 2]:
		cat = 6
	elif shape[0] == 3:
		cat = 3
	elif shape == [2, 2, 1]:
		cat = 2
	elif shape[0] == 2:
		cat = 1
	return _score(cat, ks)


# ------------------------------------------------------------------ pots

## Main pot + side pots from what everyone put in this hand.
## contrib: seat -> chips put in; folded: seat -> true. Returns [{"amount": int, "eligible": [seats]}].
## A level only folded players reached (an uncalled raise) is returned to its owner because they are
## the only one eligible; a level nobody live reached joins the pot below it.
static func build_pots(contrib: Dictionary, folded: Dictionary) -> Array:
	var levels: Array = []
	for k in contrib:
		var v: int = contrib[k]
		if v > 0 and not levels.has(v):
			levels.append(v)
	levels.sort()
	var pots: Array = []
	var prev := 0
	for lv in levels:
		var amt := 0
		var elig: Array = []
		for k in contrib:
			var v: int = contrib[k]
			amt += clampi(v - prev, 0, lv - prev)
			if v >= lv and not folded.has(k):
				elig.append(k)
		elig.sort()
		if amt > 0:
			if elig.is_empty():
				if pots.is_empty():
					pots.append({"amount": amt, "eligible": []})
				else:
					pots[-1].amount += amt
			elif not pots.is_empty() and pots[-1].eligible == elig:
				pots[-1].amount += amt
			else:
				pots.append({"amount": amt, "eligible": elig})
		prev = lv
	return pots


## Who gets what. scores: seat -> hand score (live hands only). order: seats from the dealer's
## left, which decides who gets the odd chip of a split pot. Returns seat -> chips won.
static func distribute(pots: Array, scores: Dictionary, order: Array) -> Dictionary:
	var won := {}
	for pot in pots:
		var elig: Array = []
		for k in pot.eligible:
			if scores.has(k):
				elig.append(k)
		if elig.is_empty():
			elig = pot.eligible.duplicate()   # (can't happen in a real hand: give it back)
		if elig.is_empty():
			continue
		var best := -1
		for k in elig:
			best = maxi(best, int(scores.get(k, 0)))
		var winners: Array = []
		for k in elig:
			if int(scores.get(k, 0)) == best:
				winners.append(k)
		winners.sort_custom(func(a, b): return order.find(a) < order.find(b))
		var share: int = pot.amount / winners.size()
		var rem: int = pot.amount % winners.size()
		for i in winners.size():
			var k = winners[i]
			won[k] = int(won.get(k, 0)) + share + (1 if i < rem else 0)
	return won


# ------------------------------------------------------------------ bots

## Chance to win (ties count half) against n_opp random hands, by simulation.
static func equity(hole: Array, board: Array, n_opp: int, sims := 160) -> float:
	var known := {}
	for c in hole + board:
		known[c] = true
	var rest: Array = []
	for c in 52:
		if not known.has(c):
			rest.append(c)
	var need := 5 - board.size()
	var score := 0.0
	for i in sims:
		# partial shuffle: draw what we need from the front
		var take := need + n_opp * 2
		for j in take:
			var r := j + randi() % (rest.size() - j)
			var tmp = rest[j]
			rest[j] = rest[r]
			rest[r] = tmp
		var b: Array = board + rest.slice(0, need)
		var mine := eval(hole + b)
		var best_opp := -1
		for o in n_opp:
			best_opp = maxi(best_opp, eval([rest[need + o * 2], rest[need + o * 2 + 1]] + b))
		if mine > best_opp:
			score += 1.0
		elif mine == best_opp:
			score += 0.5
	return score / sims


## All-in with the cards face up: each hand's share of the pot (ties split), exact when one or two
## board cards are left, simulated before that. hands: [[c, c], ...]. Returns [float, ...].
static func equity_known(hands: Array, board: Array, sims := 300) -> Array:
	var known := {}
	for h in hands:
		for c in h:
			known[c] = true
	for c in board:
		known[c] = true
	var rest: Array = []
	for c in 52:
		if not known.has(c):
			rest.append(c)
	var need := 5 - board.size()
	var share: Array = []
	share.resize(hands.size())
	share.fill(0.0)
	var runs: Array = []
	if need == 0:
		runs.append([])
	elif need == 1:
		for a in rest:
			runs.append([a])
	elif need == 2:
		for i in rest.size():
			for j in range(i + 1, rest.size()):
				runs.append([rest[i], rest[j]])
	else:
		for k in sims:
			var r := rest.duplicate()
			var pick: Array = []
			for j in need:
				var x := randi() % r.size()
				pick.append(r[x])
				r.remove_at(x)
			runs.append(pick)
	for run in runs:
		var b: Array = board + run
		var best := -1
		var sc: Array = []
		for h in hands:
			var v := eval(h + b)
			sc.append(v)
			best = maxi(best, v)
		var n := 0
		for v in sc:
			if v == best:
				n += 1
		for i in hands.size():
			if sc[i] == best:
				share[i] += 1.0 / n
	for i in share.size():
		share[i] = share[i] / maxf(runs.size(), 1.0)
	return share
