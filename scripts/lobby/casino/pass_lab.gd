extends RefCounted
## Headless labs for the casino polish and bug pass (2026-12-03, round 2; run from casino_lab.gd like fix_lab.gd):
##   casino_ride   quitting can't beat the house: a bet that's already riding (the ball away, cards dealt, the snails
##                 off, a Peg Drop ball in the air) settles as usual when its owner drops, into their wallet file;
##                 only a bet nothing has decided yet (before the spin / the deal) comes back. It used to come back
##                 every time and a win still paid, so quitting before a loss landed was a free roll.
##   casino_net    what a client sees is right: a busy roulette felt (60 stacks) still fits its unreliable state
##                 packet (the stacks go reliably, packed, only when they change; 20-odd stacks went over the MTU
##                 and the felt / YOURS went stale), and they arrive intact; a late joiner's Big Spin wheel rests
##                 on the last result (it sat on segment 0) and joins a spin under way at the right point
## Same step-list runner as fix_lab.gd: [name, Callable(lab) -> bool (true = done), wait seconds after].

const L = preload("res://scripts/lobby/casino/layout.gd")
const FixLab = preload("res://scripts/lobby/casino/fix_lab.gd")
const Rules = preload("res://games/blackjack/rules.gd")
const LABS := ["casino_ride", "casino_net"]
const RA := 941                # roulette: drops with the ball away
const RB := 942                # roulette: drops before the spin
const BC := 943                # blackjack: drops with cards dealt
const BD := 944                # blackjack: drops before the deal
const DE := 945                # snail derby: drops mid-race
const PF := 946                # peg drop: drops with a ball in the air

static var s := {}


static func handles(lab_id: String) -> bool:
	return LABS.has(lab_id)


static func run(lab) -> void:
	if s.is_empty():
		s = {"i": 0, "wait": 0.0, "steps": _plan(Net.lab), "t0": 0.0}
		lab.m["steps"] = []
	if lab.t < 0.4:
		return
	var steps: Array = s.steps
	if int(s.i) >= steps.size():
		return
	if float(s.wait) > 0.0:
		s.wait = float(s.wait) - 1.0 / 60.0
		return
	var st: Array = steps[int(s.i)]
	if float(s.t0) == 0.0:
		s.t0 = lab.t
	var done: bool = (st[1] as Callable).call(lab)
	if done:
		(lab.m.steps as Array).append(st[0])
		s.i = int(s.i) + 1
		s.wait = float(st[2]) if st.size() > 2 else 0.0
		s.t0 = 0.0
	elif lab.t - float(s.t0) > 40.0:
		lab.m["stuck"] = st[0]
		lab._report(false)


static func _plan(lab_id: String) -> Array:
	match lab_id:
		"casino_ride":
			return _ride()
		"casino_net":
			return _net()
	return []


## A real-wallet player whose wallet file holds what they have now (as the 5 s save would), so a drop with
## nothing to refund leaves the file at its post-bet balance.
static func _saved(lab, pid: int) -> void:
	var e: Dictionary = Net._wallets[pid]
	Net.Wallet.save_wallet(str(e.key), e.w)
	lab.casino._dirty.erase(pid)   # (no wallet send to a peer that isn't really there)


static func _file(key: String) -> int:
	return FixLab._file_chips(key)


# ------------------------------------------------------------------ casino_ride

static func _ride() -> Array:
	return [
		["roulette: two bettors", func(lab) -> bool:
			var R = lab.casino.tables.roulette
			if R.phase != "bets":
				return false
			FixLab._real(lab, RA, 1000, R.con_c(0) + Vector3(0, 0.2, 0.6))
			FixLab._real(lab, RB, 1000, R.con_c(1) + Vector3(0, 0.2, 0.6))
			lab.m["rou_bets"] = [lab.casino.try_bet(RA, "roulette", "red", 50), lab.casino.try_bet(RA, "roulette", "n5", 20),
				lab.casino.try_bet(RB, "roulette", "red", 50)]
			_saved(lab, RA)
			_saved(lab, RB)
			return true],
		["roulette: one drops before the spin", func(lab) -> bool:
			var R = lab.casino.tables.roulette
			s["rb_key"] = FixLab._drop(lab, RB)
			lab.casino._refund_leavers()
			lab.m["rb_refunded"] = _file(str(s.rb_key))   # 1000: nothing was riding yet
			lab.m["rb_rows"] = R.bets.filter(func(b): return int(b.pid) == RB).size()   # 0: off the felt
			return true],
		["roulette: the other drops with the ball away", func(lab) -> bool:
			var R = lab.casino.tables.roulette
			R._whistle()
			R.pocket = 3   # red, not 5: RED wins 100, the 5 loses
			s["ra_key"] = FixLab._drop(lab, RA)
			lab.casino._refund_leavers()
			lab.m["ra_riding"] = lab.casino.held_on("roulette", RA)   # 70: still on the spin
			lab.m["ra_mid"] = _file(str(s.ra_key))   # 930
			R.timer = 0.01
			return true],
		["roulette: the spin pays", func(lab) -> bool:
			var R = lab.casino.tables.roulette
			if R.phase != "show":
				return false
			lab.m["ra_file"] = _file(str(s.ra_key))   # 1000 - 70 + 100 (the bug: 1050, the 5's 20 back too)
			lab.m["rb_file"] = _file(str(s.rb_key))   # still 1000 (the bug: 1050, a refund and a win)
			lab.m["ra_left"] = lab.casino.held_on("roulette", RA)
			return true],
		["blackjack: two places", func(lab) -> bool:
			var B = lab.casino.tables.blackjack
			if B.phase != "bets" or not B.hands.is_empty():
				return false
			FixLab._real(lab, BC, 1000, B.seat_pos(4) + Vector3(0, 1.0, 0))
			FixLab._real(lab, BD, 1000, B.seat_pos(5) + Vector3(0, 1.0, 0))
			lab.casino.btn._rate.clear()
			var r: Array = [lab.casino.btn.use(BC, "blackjack", "s4.kC")]   # (BC takes the place, no bet yet: no deal)
			lab.casino.btn._rate.clear()
			r.append(lab.casino.btn.use(BD, "blackjack", "s5.play"))
			lab.m["bj_play"] = r
			_saved(lab, BD)
			return true],
		["blackjack: one drops before the deal, the other with cards out", func(lab) -> bool:
			var B = lab.casino.tables.blackjack
			lab.m["bj_phase_bd"] = B.phase   # bets
			s["bd_key"] = FixLab._drop(lab, BD)
			lab.casino._refund_leavers()
			lab.m["bd_file"] = _file(str(s.bd_key))   # 1000
			var still := false
			for i in B.hands:
				if int(B.hands[i].pid) == BD:
					still = true
			lab.m["bd_hand"] = still   # false: no hand dealt to someone who's gone
			lab.casino.btn._rate.clear()
			for b in ["s4.k5", "s4.k0", "s4.play"]:
				lab.casino.btn._rate.clear()
				(lab.m.bj_play as Array).append(lab.casino.btn.use(BC, "blackjack", b))
			s["bj_bet"] = lab.casino.held_on("blackjack", BC)
			lab.m["bj_bet"] = s.bj_bet
			_saved(lab, BC)
			B._deal()
			s["bc_key"] = FixLab._drop(lab, BC)
			lab.casino._refund_leavers()
			lab.m["bc_riding"] = lab.casino.held_on("blackjack", BC)   # the bet: the hand plays out
			lab.m["bc_mid"] = _file(str(s.bc_key))
			for i in B.hands:
				B.hands[i].t = 0.01   # (stands at once)
			return true],
		["blackjack: the hand pays", func(lab) -> bool:
			var B = lab.casino.tables.blackjack
			if B.phase != "show":
				return false
			var want := -1
			for i in B.hands:
				var h: Dictionary = B.hands[i]
				if int(h.pid) == BC:
					want = 1000 - int(h.bet) + Rules.payout(h.cards, false, int(h.bet), B.dealer)
			lab.m["bc_want"] = want
			lab.m["bc_file"] = _file(str(s.bc_key))
			lab.m["bc_left"] = lab.casino.held_on("blackjack", BC)
			return true],
		["derby: a ticket on every snail, the bell, a drop", func(lab) -> bool:
			var D = lab.casino.tables.derby
			if D.phase != "bets":
				return false
			FixLab._real(lab, DE, 1000, D.con_c() + Vector3(-0.6, 0.2, 0))
			var r: Array = []
			for i in 6:
				r.append(lab.casino.try_bet(DE, "derby", str(i), 10))
			lab.m["derby_bets"] = r
			_saved(lab, DE)
			D._start_race()
			s["de_key"] = FixLab._drop(lab, DE)
			lab.casino._refund_leavers()
			lab.m["de_riding"] = lab.casino.held_on("derby", DE)   # 60
			# back under a new peer id before the race ends: the 60 riding still counts as theirs (no pity stack,
			# no daily top-up on top of chips that are on the track); then they drop again
			Net._wallets[DE + 100] = {"key": str(s.de_key), "w": Net.Wallet.load_wallet(str(s.de_key))}
			lab.casino.wallet(DE + 100)
			lab.m["de_back_held"] = lab.casino.held_total(DE + 100)   # 60
			Net._wallets.erase(DE + 100)
			lab.casino._left.erase(DE + 100)
			D.race_t = 99.0   # (the finish: next tick)
			return true],
		["derby: the race pays", func(lab) -> bool:
			var D = lab.casino.tables.derby
			if D.phase != "show":
				return false
			lab.m["de_want"] = 1000 - 60 + 10 * (int(D.odds[D.winner]) + 1)
			lab.m["de_file"] = _file(str(s.de_key))
			return true],
		["peg drop: a ball, a drop", func(lab) -> bool:
			var P = lab.casino.tables.pegdrop
			FixLab._real(lab, PF, 1000, P.stand_spot() + Vector3(0, 1.0, 0))
			lab.m["peg_drop"] = P.drop(PF, 50)
			_saved(lab, PF)
			var f: Dictionary = P.flying.back() if not P.flying.is_empty() else {}
			s["peg_slot"] = int(f.get("slot", -1))
			s["pf_key"] = FixLab._drop(lab, PF)
			lab.casino._refund_leavers()
			lab.m["pf_riding"] = lab.casino.held_on("pegdrop", PF)   # 50: it's in the air
			return true],
		["peg drop: it lands", func(lab) -> bool:
			var P = lab.casino.tables.pegdrop
			for f in P.flying:
				if int(f.pid) == PF:
					return false
			lab.m["pf_want"] = 1000 - 50 + 50 * int(P.PAYS[int(s.peg_slot)]) if int(s.peg_slot) >= 0 else -1
			lab.m["pf_file"] = _file(str(s.pf_key))
			return true],
		["report", func(lab) -> bool:
			var m: Dictionary = lab.m
			lab._report(m.rou_bets == ["", "", ""] and m.rb_refunded == 1000 and m.rb_rows == 0 and m.ra_riding == 70
				and m.ra_mid == 930 and m.ra_file == 1030 and m.rb_file == 1000 and m.ra_left == 0
				and m.bj_play == ["", "", "", "", ""] and int(m.bj_bet) == 50 and m.bj_phase_bd == "bets" and int(m.bj_bet) > 0 and m.bd_file == 1000 and not m.bd_hand
				and m.bc_riding == m.bj_bet and m.bc_mid == 1000 - int(m.bj_bet) and m.bc_want > 0 and m.bc_file == m.bc_want and m.bc_left == 0
				and m.derby_bets == ["", "", "", "", "", ""] and m.de_riding == 60 and m.de_back_held == 60 and m.de_file == m.de_want
				and m.peg_drop == "" and m.pf_riding == 50 and m.pf_want >= 950 and m.pf_file == m.pf_want)
			return true],
	]


# ------------------------------------------------------------------ casino_net

static func _net() -> Array:
	return [
		["roulette: a busy felt", func(lab) -> bool:
			var R = lab.casino.tables.roulette
			var sqs := ["red", "black", "n7", "n18", "high"]
			R.bets.clear()
			for k in 12:
				for q in sqs:
					R.bets.append({"pid": 2000 + k, "sq": q, "amt": 100, "col": Color.WHITE})
			lab.m["rou_state_bytes"] = var_to_bytes([R._state()]).size()   # unreliable: small
			lab.m["rou_bets_bytes"] = var_to_bytes([R.packed_bets()]).size()   # reliable, but small anyway
			R._c_bets(R.packed_bets())
			var ok := (R.cs.bets as Array).size() == 60
			for i in mini(60, (R.cs.bets as Array).size()):
				var row: Array = R.cs.bets[i]
				var b: Dictionary = R.bets[i]
				ok = ok and str(row[0]) == str(b.sq) and int(row[1]) == int(b.amt) and int(row[3]) == int(b.pid)
			lab.m["rou_rows_ok"] = ok
			R._c_state(R._state())
			lab.m["rou_rows_kept"] = (R.cs.get("bets", []) as Array).size()   # 60: a state packet doesn't wipe them
			R.bets.clear()
			R._c_bets(R.packed_bets())
			lab.m["rou_rows_cleared"] = (R.cs.bets as Array).size()
			return true],
		["big spin: a late joiner's wheel", func(lab) -> bool:
			var W = lab.casino.tables.spin
			if W.phase != "bets":
				return false
			W.angle = 2.0
			W._c_t = -1.0
			W._c_a = 0.0
			W._c_state(W._state())
			lab.m["wheel_rest"] = snappedf(W._c_a, 0.001)   # 2.0
			W.spin(1)
			W.timer -= 1.5   # (1.5 s into the spin)
			W._c_t = -1.0
			W.on_join(1)
			lab.m["wheel_join_t"] = snappedf(W._c_t, 0.01)   # ~1.5
			return true],
		["report", func(lab) -> bool:
			var m: Dictionary = lab.m
			lab._report(m.rou_state_bytes < 400 and m.rou_bets_bytes < 1300 and m.rou_rows_ok and m.rou_rows_kept == 60
				and m.rou_rows_cleared == 0 and m.wheel_rest == 2.0 and absf(float(m.wheel_join_t) - 1.5) < 0.1)
			return true],
	]
