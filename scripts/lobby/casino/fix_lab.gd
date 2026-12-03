extends RefCounted
## Headless labs for the 2026-12-03 casino bug pass (run from casino_lab.gd, like wing_lab.gd):
##   casino_fair   the odds can't be beaten: no Snail Derby card returns over 95% (rounding and the 2..8 clamp
##                 posted cards worth up to 107%), slapping snails never changes the winner (a long-shot bet plus
##                 slapping every leader back was about +4,000 chips a race), CHEERS pays once per drink and never
##                 more than it cost (three people sipping free WATER made 10 chips a minute each), blackjack
##                 reshuffles at half a shoe, no pity stack while your chips sit on a table (a stack parked at the
##                 poker table got 100 free chips every 10 minutes), and the daily top-up counts bets riding
##   casino_gone   chips of someone who leaves or drops are never lost or paid twice: a Rec Room round cashes out
##                 its multiplier on a disconnect (it gave back only the stake), so does BALLOON POP, a result that lands after the
##                 leaver refund pays only what's still owed, a refund in the gap before it lands in their file,
##                 and an all-in poker player who walks off still gets the pot they win
##   casino_quiet  no screen text lines in the casino (the owner: "I don't like reading a random text line on my
##                 screen"): the daily stack, Grandma's pity chips, TIPSY, SING!, CHEERS and big-win callouts pop
##                 up in the room or go on the High Rollers board; no casino script calls note() / announce()
## A step list runs in order: [name, Callable(lab) -> bool (true = done), wait seconds after].

const L = preload("res://scripts/lobby/casino/layout.gd")
const Cards = preload("res://games/poker/cards.gd")
const Derby = preload("res://scripts/lobby/casino/derby.gd")
const LABS := ["casino_fair", "casino_gone", "casino_quiet"]
const GONE := 905              # a fake real-wallet player who drops (Net._wallets entry, wallet file per lab port)
const LATE := 906
const GAP := 907
const DAN := 921               # a lab-only poker player (lab chips)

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


static func since(lab) -> float:
	return lab.t - float(s.t0)


static func _plan(lab_id: String) -> Array:
	match lab_id:
		"casino_fair":
			return _fair()
		"casino_gone":
			return _gone()
		"casino_quiet":
			return _quiet()
	return []


static func _report_step(check: Callable) -> Array:
	return ["report", func(lab) -> bool:
		lab._report(check.call(lab.m))
		return true]


## A player with a real (server) wallet that the lab can make drop: Net._wallets entry + a body.
static func _real(lab, pid: int, chips: int, at: Vector3) -> void:
	var w: Dictionary = Net.Wallet._from({"chips": chips, "earned": 10, "name": "Gone%d" % pid})
	Net._wallets[pid] = {"key": "labgone%d_%d" % [pid, int(lab.t * 1000.0)], "w": w}
	if not lab.game.players_by_peer.has(pid):
		lab.game.spawn("player", at, {"peer": pid, "name": "Gone%d" % pid, "color": Color.GRAY})
	else:
		lab.mode.respawn(lab.game.players_by_peer[pid], at)


## They drop: what the server does on a disconnect (net.gd erases the wallet, game.gd despawns the body).
static func _drop(lab, pid: int) -> String:
	var key := str(Net._wallets[pid].key)
	Net._wallets.erase(pid)
	if lab.game.players_by_peer.has(pid):
		lab.game._on_player_left(pid)
	return key


static func _file_chips(key: String) -> int:
	return int(Net.Wallet.load_wallet(key).get("chips", -1))


# ------------------------------------------------------------------ casino_fair

static func _fair() -> Array:
	return [
		["derby cards", func(lab) -> bool:
			var D = lab.casino.tables.derby
			var hi := 0.0
			var sum := 0.0
			var n := 20000
			for k in n:
				D._new_card()
				var r: float = Derby.card_rtp(D.odds)
				hi = maxf(hi, r)
				sum += r
			lab.m["derby_card_max"] = snappedf(hi, 0.0001)
			lab.m["derby_card_mean"] = snappedf(sum / n, 0.0001)
			lab.m["derby_rtp"] = D.lab_rtp(20000)
			return true],
		["derby meddling", func(lab) -> bool:
			var D = lab.casino.tables.derby
			var rng := RandomNumberGenerator.new()
			rng.seed = 4242
			var changed := 0
			var winner_slowed := 0
			var races := 300
			for r in races:
				D._new_card()
				D._start_race()
				var fin0: float = D._finish_time(D.winner)
				for k in 6:
					D.race_t = rng.randf_range(0.0, Derby.RACE + 1.0)
					var i: int = D.winner if k % 2 == 0 else rng.randi() % Derby.N
					if D._finish_time(i) > D.race_t:
						D.meddle_with(1, i)
				var first := 0
				for i in Derby.N:
					if D._finish_time(i) < D._finish_time(first):
						first = i
				if first != D.winner:
					changed += 1
				if absf(D._finish_time(D.winner) - fin0) > 0.001:
					winner_slowed += 1
			D.phase = "bets"
			D.timer = Derby.CYCLE_BETS
			D.race_t = 0.0
			lab.m["derby_races"] = races
			lab.m["derby_winner_changed"] = changed
			lab.m["derby_winner_late"] = winner_slowed
			return true],
		["toasts", func(lab) -> bool:
			var ps: Array = []
			for k in 3:
				var pid := 931 + k
				var at := L.at(Vector3(L.BAR_X - 1.2, 1.0, 3.0 + k * 0.6))
				lab.game.spawn("player", at, {"peer": pid, "name": "Toast%d" % k, "color": Color.GRAY})
				lab.casino.wallet(pid).chips = 100
				ps.append(pid)
			s["toasters"] = ps
			return true, 0.3],
		["cheers", func(lab) -> bool:
			var B = lab.casino.bar
			var ps: Array = s.toasters
			var water: int = B.DRINKS.size() - 4   # WATER
			var suds := 0
			var chips := func() -> Array: return ps.map(func(pid): return lab.casino.chips_of(pid))
			var mugs := func(d: int) -> Array: return ps.map(func(_pid): return {"d": d})
			# three waters, three times (the cooldown cleared in between: it's the price that stops it)
			var ws: Array = mugs.call(water)
			for r in 3:
				B._toast_cd.clear()
				for k in 3:
					B._toast(lab.game.players_by_peer[ps[k]], ws[k])
			lab.m["cheers_water"] = chips.call()
			# three SUDS: 10 each, once per mug
			var ss: Array = mugs.call(suds)
			for r in 3:
				B._toast_cd.clear()
				for k in 3:
					B._toast(lab.game.players_by_peer[ps[k]], ss[k])
			lab.m["cheers_suds"] = chips.call()
			lab.m["cheers_water_ok"] = B.DRINKS[water].id == "water"
			for pid in ps:
				lab.game._on_player_left(pid)
			return true],
		["no pity with a stack on a table", func(lab) -> bool:
			var c = lab.casino
			var w: Dictionary = c.wallet(1)
			w.chips = 0
			w.pity_t = 0
			if not c.escrow.has("poker"):
				c.escrow["poker"] = {}
			c.escrow.poker[1] = 2000   # (a whole stack parked at the poker table)
			c.pity_check(1)
			lab.m["pity_parked"] = int(w.chips)
			c.escrow.poker.erase(1)
			c.pity_check(1)
			lab.m["pity_bust"] = int(w.chips)
			return true],
		["no top-up on top of bets riding", func(lab) -> bool:
			var c = lab.casino
			var w: Dictionary = c.wallet(1)
			w.chips = 0
			w.chips_day = ""
			w.earned = 10
			if not c.escrow.has("roulette"):
				c.escrow["roulette"] = {}
			c.escrow.roulette[1] = 1000   # (all of it on the wheel, then up the stairs and back down before the spin)
			c.welcome(1)
			lab.m["topup_riding"] = int(w.chips)
			c.escrow.roulette[1] = 300
			w.chips_day = ""
			c.welcome(1)
			lab.m["topup_part"] = int(w.chips)   # 0 + 300 riding: topped up to 1,000 together
			c.escrow.roulette.erase(1)
			return true],
		["blackjack shoe", func(lab) -> bool:
			var BJ = lab.casino.tables.blackjack
			lab.m["bj_shuffle_at"] = BJ.SHUFFLE_AT
			return true],
		_report_step(func(m) -> bool:
			return float(m.derby_card_max) <= Derby.RTP_MAX + 0.0001 and float(m.derby_card_mean) > 0.86 and int(m.derby_winner_changed) == 0 \
				and int(m.derby_winner_late) == 0 and m.cheers_water_ok and m.cheers_water == [100, 100, 100] and m.cheers_suds == [110, 110, 110] \
				and float(m.bj_shuffle_at) >= 0.5 and m.pity_parked == 0 and m.pity_bust == 100 \
				and m.topup_riding == 0 and m.topup_part == 700),
	]


# ------------------------------------------------------------------ casino_gone

static func _gone() -> Array:
	return [
		["cross: play and step", func(lab) -> bool:
			var X = lab.casino.tables.cross
			_real(lab, GONE, 1000, X.stand_pos())
			return true, 0.4],
		["cross: drop at x1.05", func(lab) -> bool:
			var X = lab.casino.tables.cross
			var r: Array = []
			for b in ["kC", "k2", "k0", "play"]:
				lab.casino.btn._rate.clear()
				r.append(lab.casino.btn.use(GONE, "cross", b))
			X.force = [false]
			lab.casino.btn._rate.clear()
			r.append(lab.casino.btn.use(GONE, "cross", "step"))
			lab.m["cross_presses"] = r
			lab.m["cross_mult"] = snappedf(float(X.rnd.get("mult", 0.0)), 0.0001)
			lab.m["cross_held"] = lab.casino.held_on("cross", GONE)
			s["cross_key"] = _drop(lab, GONE)
			return true, 1.2],
		["cross: in the file", func(lab) -> bool:
			lab.m["cross_file"] = _file_chips(str(s.cross_key))   # 1000 - 20 + floor(20 x 1.05)
			lab.m["cross_escrow"] = lab.casino.held_on("cross", GONE)
			return true],
		["balloon: bet", func(lab) -> bool:
			var B = lab.casino.tables.balloon
			_real(lab, GONE + 10, 1000, B.stand_pos(3))
			return true, 0.4],
		["balloon: up", func(lab) -> bool:
			var B = lab.casino.tables.balloon
			if not s.has("bal_presses"):
				var r: Array = []
				for b in ["s3.kC", "s3.k4", "s3.k0", "s3.play"]:
					lab.casino.btn._rate.clear()
					r.append(lab.casino.btn.use(GONE + 10, "balloon", b))
				s["bal_presses"] = r
				B.force_pop = 50.0
				B.timer = 0.01
			if B.phase != "up" or B.mult_at(B.t_up) < 1.5:
				lab.casino._dirty.erase(GONE + 10)   # (no wallet send to a peer that isn't really there)
				return false
			lab.m["bal_presses"] = s.bal_presses
			s["bal_mult"] = B.mult_at(B.t_up)
			s["bal_key"] = _drop(lab, GONE + 10)   # drops at about x1.5: cashed out then, not just the stake back
			return true, 1.2],
		["balloon: in the file", func(lab) -> bool:
			var got := _file_chips(str(s.bal_key))
			lab.m["bal_file"] = got
			var lo := 1000 - 40 + int(floor(40 * float(s.bal_mult)))
			lab.m["bal_ok"] = got >= lo and got <= lo + 2   # (it cashes out on the next tick: a hair more)
			lab.casino.tables.balloon.force_pop = 1.01
			return true],
		["late result", func(lab) -> bool:
			_real(lab, LATE, 1000, L.at(Vector3(-2.0, 1.0, 4.4)))
			var w: Dictionary = lab.casino.wallet(LATE)   # (the casino knows their wallet now)
			w.chips = 950
			if not lab.casino.escrow.has("roulette"):
				lab.casino.escrow["roulette"] = {}
			lab.casino.escrow.roulette[LATE] = 50
			s["late_key"] = _drop(lab, LATE)
			lab.casino._refund_leavers()   # (the leaver refund runs first: 50 back, file 1000)
			lab.m["late_refunded"] = _file_chips(str(s.late_key))
			lab.casino.settle("roulette", LATE, 50, 100)   # then the spin they bet on comes in: a 1:1 win
			lab.m["late_file"] = _file_chips(str(s.late_key))   # 950 + 100: the refund + the 50 still owed
			lab.casino.settle("roulette", LATE, 50, 0)   # (a second, losing bet on the same spin: owes nothing)
			lab.m["late_file2"] = _file_chips(str(s.late_key))
			return true],
		["refund in the gap", func(lab) -> bool:
			_real(lab, GAP, 1000, L.at(Vector3(-2.0, 1.0, 5.4)))
			var w: Dictionary = lab.casino.wallet(GAP)
			w.chips = 900
			if not lab.casino.escrow.has("pegdrop"):
				lab.casino.escrow["pegdrop"] = {}
			lab.casino.escrow.pegdrop[GAP] = 100
			s["gap_key"] = _drop(lab, GAP)
			lab.casino.refund("pegdrop", GAP)   # (pegdrop.gd: a ball that lands after its owner left the server)
			lab.casino._refund_leavers()
			lab.m["gap_file"] = _file_chips(str(s.gap_key))
			return true],
		["poker: sit down", func(lab) -> bool:
			var P = lab.casino.tables.poker
			lab.mode.respawn(lab.me, P.seat_pos(0) + Vector3(0, 1.0, 0))
			lab.game.spawn("player", P.seat_pos(2) + Vector3(0, 1.0, 0), {"peer": DAN, "name": "Dan", "color": Color.GRAY})
			lab.casino.wallet(1).chips = 2000
			lab.casino.wallet(1).earned = 10
			lab.casino.wallet(DAN).chips = 2000
			return true, 0.4],
		["poker: buy in", func(lab) -> bool:
			var P = lab.casino.tables.poker
			var r: Array = []
			for e in [[1, 0], [DAN, 2]]:
				for b in ["kC", "k5", "k0", "k0", "buyin"]:
					lab.casino.btn._rate.clear()
					r.append(lab.casino.btn.use(e[0], "poker", "s%d.%s" % [e[1], b]))
			lab.m["pk_buy"] = r
			s["pk_total"] = lab.casino.chips_of(1) + lab.casino.chips_of(DAN) + P.table_chips()
			P.rig = {"holes": {0: Cards.parse_list("2c 7d"), 2: Cards.parse_list("As Ah")}, "board": Cards.parse_list("Ac Kh 9h 4s 3c")}
			return true],
		["poker: Dan all in, walks off", func(lab) -> bool:
			var P = lab.casino.tables.poker
			if P.stage != "bet" or P.actor < 0:
				return false
			var who := 1 if P.actor == 0 else DAN
			lab.casino.btn._rate.clear()
			if who == DAN and not s.has("dan_allin"):
				s["dan_allin"] = lab.casino.btn.use(DAN, "poker", "s2.allin")
				lab.mode.respawn(lab.game.players_by_peer[DAN], L.at(Vector3(-4.0, 1.0, 12.0)))   # walks off, all in
				return false
			if who == 1:
				var o: Dictionary = P.options_for(0)
				lab.casino.btn.use(1, "poker", "s0.call" if int(o.call) > 0 else "s0.check")
				if s.has("dan_allin"):
					return true
			return false],
		["poker: the hand plays out", func(lab) -> bool:
			var P = lab.casino.tables.poker
			if P.stage != "show":
				return false
			lab.m["pk_dan_allin"] = s.dan_allin
			lab.m["pk_dan_place"] = P.occ[2].is_empty()
			lab.m["pk_dan_chips"] = lab.casino.chips_of(DAN)   # 2000 - 500 + the 1,000 pot
			lab.m["pk_away_paid"] = int(P.st.get("away_paid", 0))
			lab.m["pk_conserved"] = lab.casino.chips_of(1) + lab.casino.chips_of(DAN) + P.table_chips() == int(s.pk_total)
			return true, 0.5],
		["a live round at the quit", func(lab) -> bool:   # (the lab quits with it live: casino.teardown cashes it up, no SCRIPT ERROR)
			var X = lab.casino.tables.cross
			if not s.has("quit_at"):
				s["quit_at"] = true
				lab.mode.respawn(lab.me, X.stand_pos())
				return false
			if since(lab) < 0.4:
				return false
			X.force = [false]
			for b in ["kC", "k2", "k0", "play", "step"]:
				lab.bp("cross", b)
			lab.m["quit_round_live"] = not X.rnd.is_empty()
			return true],
		_report_step(func(m) -> bool:
			return m.cross_presses == ["", "", "", "", ""] and absf(float(m.cross_mult) - 1.0555) < 0.001 and m.cross_held == 20 \
				and m.cross_file == 1001 and m.cross_escrow == 0 and m.bal_presses == ["", "", "", ""] and m.bal_ok \
				and m.late_refunded == 1000 and m.late_file == 1050 and m.late_file2 == 1050 and m.gap_file == 1000 \
				and m.pk_buy.count("") == 10 and m.pk_dan_allin == "" and m.pk_dan_place and m.pk_dan_chips == 2500 \
				and m.pk_away_paid == 1000 and m.pk_conserved and m.quit_round_live),
	]


# ------------------------------------------------------------------ casino_quiet

static func _quiet() -> Array:
	return [
		["sources", func(lab) -> bool:
			var bad: Array = []
			var files: Array = ["res://scripts/lobby/casino.gd"]
			for f in DirAccess.get_files_at("res://scripts/lobby/casino/"):
				if f.ends_with(".gd") and not f.ends_with("_lab.gd"):
					files.append("res://scripts/lobby/casino/" + f)
			var re := RegEx.create_from_string("(^|[^_a-z.])note\\(|game\\.announce\\(")
			for f in files:
				var lines := FileAccess.get_file_as_string(f).split("\n")
				for k in lines.size():
					var ln: String = lines[k].strip_edges()
					if ln.begins_with("#") or ln.begins_with("func "):
						continue
					if re.search(ln) != null:
						bad.append("%s:%d" % [f.get_file(), k + 1])
			lab.m["text_calls"] = bad
			lab.game.hud._ann.text = ""
			lab.casino.pops_sent.clear()
			return true],
		["daily stack and pity", func(lab) -> bool:
			var w: Dictionary = lab.casino.wallet(1)
			w.chips = 200
			w.chips_day = ""
			w.earned = 10
			lab.casino.welcome(1)
			lab.m["topped_up"] = int(w.chips)
			w.chips = 0
			w.pity_t = 0
			lab.casino.pity_check(1)
			lab.m["pity"] = int(w.chips)
			lab.casino.bar.add_buzz(1, 25.0)   # TIPSY
			lab.mode.respawn(lab.me, L.at(L.STAGE + Vector3(0, 1.0, 0)))   # SING!
			lab.casino._callout_t = 0.0
			lab.casino.callout("Lab won 9,999 on the slots (50x)!")
			return true, 1.0],
		["popped, not printed", func(lab) -> bool:
			var said: Array = lab.casino.pops_sent.map(func(x): return str(x[1]))
			lab.m["pops"] = said
			lab.m["ann"] = str(lab.game.hud._ann.text)
			lab.m["board"] = str(lab.casino._board.text) if lab.casino._board != null else ""
			lab.m["prompt_on_stage"] = lab.casino.prompt(lab.me)
			return true],
		_report_step(func(m) -> bool:
			var said: Array = m.pops
			return (m.text_calls as Array).is_empty() and m.ann == "" and m.topped_up == 1000 and m.pity == 100 \
				and said.has("+800 CHIPS") and said.has("+100  GRANDMA") and said.has("TIPSY") and said.has("SING!") \
				and str(m.board).begins_with("JUST NOW\nLab won 9,999") and str(m.prompt_on_stage) == ""),
	]
