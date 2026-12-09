extends RefCounted
## Golden cases: games/poker/cards.gd (C#: port/core/Poker/Cards.cs + CardsPots.cs, tests: port/tests/Poker/).
## Card L1-15a (CardsEvalTests): names, parse, eval, eval_brute, describe, straight_top, top_ranks, category.
## Card L1-15b (CardsPotsTests): build_pots, distribute, and the GLOBAL-random parts new_deck / equity /
## equity_known: each seeds the global generator with seed(n) first (n in "in") and records one randi() after.

const Cards = preload("res://games/poker/cards.gd")
const SRC := "games/poker/cards.gd"


func _hand(g: RandomNumberGenerator, n: int) -> Array:
	var deck: Array = []
	for c in 52:
		deck.append(c)
	var out: Array = []
	for i in n:
		out.append(deck.pop_at(g.randi_range(0, deck.size() - 1)))
	return out


func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1515
	var items: Array

	# ---------------------------------------------------------------- L1-15a
	items = []
	for c in 52:
		items.append({"id": "card %d" % c, "in": {"c": c},
			"out": {"rank": Cards.rank(c), "suit": Cards.suit(c), "short": Cards.short(c), "long": Cards.long(c)}})
	w.write_case("names", SRC, items)

	items = []
	var strs := ["", "K", "Kc", "kc", "KC", "Td", "td", "10c", "2s", "As", "Ah", "Qd", "Jh", "9c", "1c", "Kx", "Xc", "cK",
		"Ac ", " A", "Ää", "日c", "🎲c", "Ks Kh"]
	for r in "23456789TJQKA":
		for s in "cdhsCDHS":
			strs.append(r + s)
	for s in strs:
		items.append({"id": "parse(%s)" % s, "in": {"s": s}, "out": Cards.parse(s)})
	for s in ["", "Ac Kd", "  As  Ks ", "Xx Ah", "2c 3c 4c 5c 6c", "ac kd qh", "10c Jd", "Ac\tKd"]:
		items.append({"id": "parse_list(%s)" % s, "in": {"list": s}, "out": Cards.parse_list(s)})
	w.write_case("parse", SRC, items)

	# eval / eval_brute / describe / category on crafted and random hands of 5 to 7 cards.
	var hands: Array = []
	for s in ["As Ks Qs Js Ts", "Ah 2h 3h 4h 5h", "Ac 2d 3h 4s 5c", "Tc Jd Qh Ks Ac", "9s Ts Js Qs Ks As 2s",
		"2c 2d 2h 2s Kc", "2c 2d 2h 2s Kc Kd Ks", "3c 3d 3h 5s 5c 5d 9h", "3c 3d 3h 5s 5c 9d 9h", "Ac Kc 2c 7c 9c 3d 3h",
		"Ac Ad Kc Kd Qc Qd 2s", "Ac Ad Kc Kd Qc 2d 3s", "Ac Ad 7c 8d 9h 2s 4s", "Ac Kd 9h 7s 5c 3d 2h", "2c 3d 4h 5s 7c 8d 9h",
		"5c 6c 7c 8c 9c Tc Jc", "Ac 2c 3c 4c 5c 6d 7d", "Ah Kh Qh Jh 9h 8h 7h", "6c 6d 6h 6s 7c 7d 7h", "Ac 2d 3h 4s 6c 7d 8h"]:
		hands.append(Cards.parse_list(s))
	for k in 1500:
		hands.append(_hand(g, g.randi_range(5, 7)))
	items = []
	for k in hands.size():
		var h: Array = hands[k]
		var sc := Cards.eval(h)
		var mask := 0
		for c in h:
			mask |= 1 << Cards.rank(c)
		var item := {"id": "eval#%d %s" % [k, " ".join(PackedStringArray(h.map(func(c): return Cards.short(c))))],
			"in": {"cards": h, "mask": mask},
			"out": {"eval": sc, "category": Cards.category(sc), "describe": Cards.describe(sc),
				"straight_top": Cards.straight_top(mask), "top_ranks3": Cards.top_ranks(mask, 3), "top_ranks5": Cards.top_ranks(mask, 5)}}
		if k < 400:
			item.out["eval_brute"] = Cards.eval_brute(h)
		items.append(item)
	w.write_case("eval", SRC, items)

	# straight_top / top_ranks over every 13-bit rank mask (8192 values, short lines).
	items = []
	for m in 8192:
		if m % 3 != 0 and m > 64:
			continue
		items.append({"id": "mask %d" % m, "in": {"m": m}, "out": [Cards.straight_top(m), Cards.top_ranks(m, 5), Cards.top_ranks(m, 2)]})
	w.write_case("masks", SRC, items)

	# ---------------------------------------------------------------- L1-15b
	# build_pots + distribute: contrib {seat: chips}, folded {seat: true}, scores {seat: score}, order [seats].
	items = []
	for k in 600:
		var n := g.randi_range(0, 8) if k > 3 else k
		var contrib := {}
		var folded := {}
		var levels := [0, 10, 20, 50, 100, 100, 250, 1000]
		for i in n:
			var seat := g.randi_range(0, 9)
			contrib[seat] = levels[g.randi_range(0, levels.size() - 1)] if g.randf() < 0.6 else g.randi_range(0, 2000)
			if g.randf() < 0.3:
				folded[seat] = true
		var scores := {}
		for seat in contrib:
			if not folded.has(seat) and g.randf() < 0.95:
				scores[seat] = Cards.eval(_hand(g, 7)) if g.randf() < 0.7 else [100, 200, 200, 300][g.randi_range(0, 3)]
		var order: Array = []
		for s in 10:
			order.append(s)
		var rot := g.randi_range(0, 9)
		order = order.slice(rot) + order.slice(0, rot)
		if g.randf() < 0.1:
			order.remove_at(g.randi_range(0, order.size() - 1))
		var pots := Cards.build_pots(contrib, folded)
		var won := Cards.distribute(pots, scores, order)
		items.append({"id": "pots#%d" % k, "in": {"contrib": _pairs(contrib), "folded": folded.keys(), "scores": _pairs(scores), "order": order},
			"out": {"pots": pots, "won": _pairs(won)}})
	# distribute on hand-made pots (empty eligible, eligible nobody scored)
	var hand_pots := [
		[[{"amount": 30, "eligible": []}], {}, [0, 1, 2]],
		[[{"amount": 31, "eligible": [1, 2]}], {}, [2, 1]],
		[[{"amount": 100, "eligible": [0, 1, 2]}, {"amount": 7, "eligible": [1, 2]}], {0: 5, 1: 5, 2: 5}, [2, 0, 1]],
		[[{"amount": 101, "eligible": [3, 4, 5]}], {3: 9, 5: 9}, [5, 4, 3]],
		[[{"amount": 5, "eligible": [7]}], {1: 100}, [0, 1, 2, 3, 4, 5, 6, 7]],
	]
	for k in hand_pots.size():
		var hp: Array = hand_pots[k]
		items.append({"id": "distribute#%d" % k, "in": {"pots": hp[0], "scores": _pairs(hp[1]), "order": hp[2]},
			"out": {"won": _pairs(Cards.distribute(hp[0], hp[1], hp[2]))}})
	w.write_case("pots", SRC, items)

	# new_deck (Array.shuffle, global)
	items = []
	for s in [0, 1, 2, 42, -1, 123456789, 9223372036854775807]:
		seed(s)
		var d := Cards.new_deck()
		items.append({"id": "new_deck seed=%d" % s, "in": {"seed": s}, "out": {"deck": d, "next_randi": randi()}})
	for k in 40:
		var s := g.randi_range(0, 999999)
		seed(s)
		var d := Cards.new_deck()
		items.append({"id": "new_deck seed=%d" % s, "in": {"seed": s}, "out": {"deck": d, "next_randi": randi()}})
	w.write_case("new_deck", SRC, items)

	# equity (global randi() %): hole + board 0..5 cards, 1..5 opponents, a few sims counts.
	items = []
	for k in 120:
		var nb: int = [0, 3, 4, 5][g.randi_range(0, 3)]
		var cards := _hand(g, 2 + nb)
		var hole := cards.slice(0, 2)
		var board := cards.slice(2)
		var n_opp := g.randi_range(1, 5)
		var sims: int = [1, 10, 40, 160][g.randi_range(0, 3)]
		var s := g.randi_range(0, 999999)
		seed(s)
		var eq := Cards.equity(hole, board, n_opp, sims)
		items.append({"id": "equity#%d" % k, "in": {"hole": hole, "board": board, "n_opp": n_opp, "sims": sims, "seed": s},
			"out": {"equity": eq, "next_randi": randi()}})
	w.write_case("equity", SRC, items)

	# equity_known: 2..4 face-up hands, board 0..5 (exact for 3, 4, 5 board cards; simulated before that).
	items = []
	for k in 90:
		var nh := g.randi_range(2, 4)
		var nb: int = [0, 1, 3, 3, 4, 4, 5][g.randi_range(0, 6)]
		var cards := _hand(g, nh * 2 + nb)
		var hs: Array = []
		for i in nh:
			hs.append(cards.slice(i * 2, i * 2 + 2))
		var board := cards.slice(nh * 2)
		var sims: int = [1, 20, 300][g.randi_range(0, 2)]
		var s := g.randi_range(0, 999999)
		seed(s)
		var eq := Cards.equity_known(hs, board, sims)
		items.append({"id": "equity_known#%d" % k, "in": {"hands": hs, "board": board, "sims": sims, "seed": s},
			"out": {"share": eq, "next_randi": randi()}})
	w.write_case("equity_known", SRC, items)
