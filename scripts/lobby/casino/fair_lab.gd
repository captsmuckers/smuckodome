extends RefCounted
## Headless labs for casino fair play (2026-12-03, the owner: "Nothing in the casino should be open to be messed
## with by others"; casino/fair.gd, docs/designs/casino.md "Fair play"). Run from casino_lab.gd like fix_lab.gd:
##   casino_fair_touch   bots slap, grab, shove, throw a mug and throw a person at a player spinning a slot
##                       machine: they don't move, aren't knocked, stay in their machine and keep it, the reels
##                       land where the server rolled them and pay that; a crate on their console doesn't stop
##                       their presses; a scratcher can't be picked up or scratched by anyone but its buyer;
##                       nobody but a jackpot winner banks its sprayed chips.
##                       Stepping out of the machine makes them slappable again (the control).
##   casino_fair_dice    the craps dice: touch_only nobody, pass through players and props, a slap next to a die
##                       in flight doesn't change its speed, a grab never picks one
##   casino_fair_places  nobody steps into someone else's place while they step back (slots, blackjack), nor
##                       beside someone at a one-player Rec Room machine
##   casino_fair_shared  the Big Spin's SPIN needs your chips riding and waits for everyone riding (or 8 s of last
##                       bets); roulette's SPIN NOW only hurries once everyone riding pressed it; craps: Dale rolls
##                       for a shooter who sits on the dice with a point on
##   casino_fair_poker   chip dumping: two friends' free 1,000s lost to one player at poker can't be cashed out;
##                       chips won from bought chips can; free chips staked at a house game win cashable chips
##   casino_fair_view    a player standing in front of your machine camera is hidden from it (your screen only),
##                       one behind you isn't, and leaving shows them again
## A step list runs in order: [name, Callable(lab) -> bool (true = done), wait seconds after].

const L = preload("res://scripts/lobby/casino/layout.gd")
const Chips = preload("res://scripts/lobby/casino/chips.gd")
const Slots = preload("res://scripts/lobby/casino/slots.gd")
const Wallet = preload("res://scripts/wallet.gd")
const LABS := ["casino_fair_touch", "casino_fair_dice", "casino_fair_places", "casino_fair_shared", "casino_fair_poker", "casino_fair_view"]
const SLOT := 2                # the slot machine the touch lab plays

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
		"casino_fair_touch":
			return _touch()
		"casino_fair_dice":
			return _dice()
		"casino_fair_places":
			return _places()
		"casino_fair_shared":
			return _shared()
		"casino_fair_poker":
			return _poker()
		"casino_fair_view":
			return _view()
	return []


static func _report_step(check: Callable) -> Array:
	return ["report", func(lab) -> bool:
		lab._report(check.call(lab.m))
		return true]


## A lab-only player (no wallet: lab chips) standing at `at`.
static func _bot(lab, pid: int, at: Vector3, chips := 1000):
	if not lab.game.players_by_peer.has(pid):
		lab.game.spawn("player", at, {"peer": pid, "name": "Bot%d" % pid, "color": Color.GRAY})
	else:
		lab.mode.respawn(lab.game.players_by_peer[pid], at)
	lab.casino.wallet(pid).chips = chips
	return lab.game.players_by_peer[pid]


static func _use(lab, pid: int, tid: String, bid: String) -> String:
	lab.casino.btn._rate.clear()
	lab.casino._rate.clear()
	return lab.casino.btn.use(pid, tid, bid)


## Slap from `p` toward `at`, now.
static func _slap_at(p, at: Vector3) -> void:
	var d: Vector3 = (at - p.global_position) * Vector3(1, 0, 1)
	p.aim_flat = d.normalized()
	p.facing = p.aim_flat
	p.slap_cd = 0.0
	p._slap()


# ------------------------------------------------------------------ casino_fair_touch

static func _front() -> Vector3:
	return L.slot_pos(SLOT) + Vector3(1.6, 1.0, 0)


static func _touch() -> Array:
	return [
		["step up", func(lab) -> bool:
			lab.casino.wallet(1).chips = 1000
			lab.mode.respawn(lab.me, _front())
			return true, 0.5],
		["spin", func(lab) -> bool:
			var r: Array = []
			for b in ["kC", "k2", "k5", "spin"]:   # 25 a spin
				r.append(_use(lab, 1, "slots", "m%d.%s" % [SLOT, b]))
			lab.m["spin_presses"] = r
			var mc: Dictionary = lab.casino.tables.slots.machines[SLOT]
			s["stops"] = (mc.stops as Array).duplicate()
			s["home"] = lab.me.global_position
			s["moved"] = 0.0
			s["knocked"] = 0.0
			var out := Vector3(1, 0, 0)   # (the slots face +X: away from the machine)
			var right := Vector3(0, 0, 1)
			s["bots"] = {
				"slap": _bot(lab, 951, lab.me.global_position + out * 0.85),
				"grab": _bot(lab, 952, lab.me.global_position + out * 0.8 + right * 0.4),
				"shove": _bot(lab, 953, lab.me.global_position + out * 1.4 - right * 0.3),
				"fly": _bot(lab, 954, lab.me.global_position + out * 3.5 + Vector3.UP * 0.6)}
			return true, 0.3],
		["guarded", func(lab) -> bool:
			var me = lab.me
			lab.m["touch_only"] = int(me.get_meta("touch_only", 0))
			lab.m["guarded"] = lab.casino.fair.is_guarded(1)
			var b: Dictionary = s.bots
			lab.m["apart_from_bot"] = lab.casino.fair.apart(me, b.slap)
			return true],
		["slap + grab", func(lab) -> bool:
			var b: Dictionary = s.bots
			var v0: Vector3 = lab.me.linear_velocity
			_slap_at(b.slap, lab.me.global_position)
			lab.m["slap_dv"] = snappedf((lab.me.linear_velocity - v0).length(), 0.01)
			lab.m["slap_knocked"] = lab.me.knocked
			b.grab.scripted = true
			lab.m["grab_picks_me"] = b.grab._grab_candidate() == lab.me
			b.grab.scripted = false
			b.grab.aim = (lab.me.global_position - b.grab.global_position).normalized()
			b.grab.aim_flat = (b.grab.aim * Vector3(1, 0, 1)).normalized()
			lab.m["grab_picks_me_aimed"] = b.grab._grab_candidate() == lab.me
			return true],
		["shove + throw a mug + throw a person", func(lab) -> bool:
			var b: Dictionary = s.bots
			var me = lab.me
			var to: Vector3 = (me.global_position - b.shove.global_position) * Vector3(1, 0, 1)
			if not s.has("mug"):
				s["mug"] = lab.casino.spawn_prop(me.global_position + Vector3(4.0, 0.4, 0), {"name": "lab mug", "size": Vector3(0.3, 0.3, 0.3), "mass": 4.0})
				b.fly.knock(2.0)
			s.mug.linear_velocity = (me.global_position - (s.mug as Node3D).global_position).normalized() * 12.0 if since(lab) < 0.05 else s.mug.linear_velocity
			b.shove.linear_velocity = to.normalized() * 7.0   # (walking into them hard, every tick)
			if since(lab) < 0.05:
				b.fly.linear_velocity = (me.global_position - b.fly.global_position).normalized() * 11.0   # (a thrown ragdoll)
			s.moved = maxf(float(s.moved), ((me.global_position - (s.home as Vector3)) * Vector3(1, 0, 1)).length())
			s.knocked = maxf(float(s.knocked), me.knocked)
			return since(lab) > 1.2],
		["still there", func(lab) -> bool:
			var mc: Dictionary = lab.casino.tables.slots.machines[SLOT]
			lab.m["moved"] = snappedf(float(s.moved), 0.01)
			lab.m["knocked"] = float(s.knocked)
			lab.m["still_in"] = str(lab.casino.btn.in_of(1).get("tid", "")) == "slots"
			lab.m["still_mine"] = int(mc.pid) == 1
			lab.m["stops_same"] = mc.stops == s.stops
			return true],
		["the spin pays what it rolled", func(lab) -> bool:
			var mc: Dictionary = lab.casino.tables.slots.machines[SLOT]
			if mc.spin:
				return false
			lab.m["paid"] = lab.casino.chips_of(1)
			lab.m["paid_right"] = Slots.pays(Slots.names_of(s.stops)) < 0 or lab.casino.chips_of(1) == 1000 - 25 + 25 * Slots.pays(Slots.names_of(s.stops))   # (-1: the jackpot)
			return true],
		["a crate on my console", func(lab) -> bool:
			var key := "slots|m%d.kC" % SLOT
			var bp: Vector3 = lab.casino.btn.pos_of(key)
			var eye: Vector3 = lab.me.global_position + Vector3.UP * lab.casino.btn.EYE
			var crate = lab.casino.spawn_prop(eye.lerp(bp, 0.5), {"name": "lab crate", "size": Vector3(0.25, 0.25, 0.25), "mass": 5.0, "frozen": true})
			lab.m["crate_press"] = (func() -> String:
				lab.casino.btn._rate.clear()
				return lab.casino.btn.press(1, "slots", "m%d.kC" % SLOT)).call()
			lab.game.despawn(crate.eid)
			return true],
		["scratcher", func(lab) -> bool:
			var B = lab.casino.bar
			var thief = s.bots.grab
			B._spawn_card(1, thief.global_position + Vector3(0, -0.2, 0), 1.0, thief.global_position.z - L.C.z)
			var card = null
			for id in B.cards:
				if int(B.cards[id].by) == 1:
					card = lab.casino.alive(id)
			lab.m["card_touch_only"] = int(card.get_meta("touch_only", 0)) if card != null else 0
			card.linear_velocity = Vector3.ZERO
			card.global_position = thief.global_position + Vector3(0, -0.4, 0) + thief.aim_flat * 0.5
			thief.scripted = true
			lab.m["thief_picks_card"] = thief._grab_candidate() == card
			thief.scripted = false
			var c0: int = lab.casino.chips_of(952)
			for k in 3:
				B._scratch(thief, card)
			lab.m["thief_scratched"] = int(B.cards[card.eid].shown)
			lab.m["thief_chips"] = lab.casino.chips_of(952) - c0
			return true],
		["a jackpot's spray is the winner's", func(lab) -> bool:
			var S = lab.casino.tables.slots
			S.spray.clear()
			s.bots.shove.global_position = L.at(Vector3(8, 1.0, 9))   # (the winner, across the room)
			S._spray_out(SLOT, 160, 953)
			var thief = s.bots.grab
			var c0: int = lab.casino.chips_of(952)
			for c in S.spray.duplicate():   # the bot walks over every sprayed chip
				thief.global_position = L.at(Vector3(float(c[0]), 0.9, float(c[1])))
				S._tick_spray()
			lab.m["spray_left"] = S.spray.size()
			lab.m["spray_thief"] = lab.casino.chips_of(952) - c0
			var m0: int = lab.casino.chips_of(953)
			S.teardown()   # (the lobby closes: what's left is credited to the winner)
			lab.m["spray_credited"] = lab.casino.chips_of(953) - m0
			return true],
		["step out (control)", func(lab) -> bool:
			lab.m["rec_before"] = (lab.casino.fair._rec.get(lab.me, {}) as Dictionary).size()
			lab.casino.btn.drop(1)
			return true, 0.2],
		["slappable again", func(lab) -> bool:
			lab.m["touch_only_after"] = int(lab.me.get_meta("touch_only", 0))
			lab.m["apart_after"] = lab.casino.fair.apart(lab.me, s.bots.slap)
			lab.m["rec_after"] = lab.casino.fair._rec.has(lab.me)
			lab.m["exc_after"] = lab.me.get_collision_exceptions().size()
			lab.mode.respawn(s.bots.slap, lab.me.global_position + Vector3(0.3, 0, 0.85))   # (from the side: not into the cabinet)
			s["home2"] = lab.me.global_position
			_slap_at(s.bots.slap, lab.me.global_position)
			lab.m["control_knocked"] = lab.me.knocked > 0.0
			return true, 0.3],
		["knocked back", func(lab) -> bool:
			lab.m["control_moved"] = snappedf(((lab.me.global_position - (s.home2 as Vector3)) * Vector3(1, 0, 1)).length(), 0.01)
			return true],
		_report_step(func(m) -> bool:
			return m.spin_presses == ["", "", "", ""] and m.touch_only == 1 and m.guarded and m.apart_from_bot \
				and float(m.slap_knocked) == 0.0 and not m.grab_picks_me and not m.grab_picks_me_aimed \
				and float(m.moved) < 0.12 and float(m.knocked) == 0.0 and m.still_in and m.still_mine and m.stops_same and m.paid_right \
				and m.crate_press == "" and m.card_touch_only == 1 and not m.thief_picks_card and m.thief_scratched == 0 and m.thief_chips == 0 \
				and m.spray_left == Slots.SPRAY_N and m.spray_thief == 0 and m.spray_credited == 160 \
				and m.touch_only_after == 0 and not m.apart_after and float(m.control_moved) > 0.3 and m.control_knocked),
	]


# ------------------------------------------------------------------ casino_fair_dice

static func _dice() -> Array:
	return [
		["dice in", func(lab) -> bool:
			var C = lab.casino.tables.craps
			return C._dice().size() == 2, 0.3],
		["throw", func(lab) -> bool:
			var C = lab.casino.tables.craps
			lab.mode.respawn(lab.me, C.con_spot(0) + Vector3(0, 1.0, 0))
			C.throw_dice(1)
			return true, 0.12],
		["meddle in flight", func(lab) -> bool:
			var C = lab.casino.tables.craps
			var ds: Array = C._dice()
			var d0 = ds[0]
			lab.m["dice_touch_only"] = [int(ds[0].get_meta("touch_only", 0)), int(ds[1].get_meta("touch_only", 0))]
			var bot = _bot(lab, 961, d0.global_position - (d0.linear_velocity * Vector3(1, 0, 1)).normalized() * 0.7 + Vector3(0, 0.2, 0))
			var mug = lab.casino.spawn_prop(d0.global_position + Vector3(0, 0.8, 0), {"name": "lab mug", "size": Vector3(0.3, 0.3, 0.3), "mass": 4.0})
			s["bot"] = bot
			s["mug"] = mug
			var v0: Vector3 = d0.linear_velocity
			_slap_at(bot, d0.global_position)
			lab.m["slap_dv"] = snappedf((d0.linear_velocity - v0).length(), 0.01)
			bot.scripted = true
			lab.m["grab_picks_die"] = ds.has(bot._grab_candidate())
			bot.scripted = false
			return true, 0.15],
		["apart", func(lab) -> bool:
			var C = lab.casino.tables.craps
			var ds: Array = C._dice()
			lab.m["apart_bot"] = lab.casino.fair.apart(ds[0], s.bot) and lab.casino.fair.apart(ds[1], s.bot)
			lab.m["apart_mug"] = lab.casino.fair.apart(ds[0], s.mug)
			lab.m["apart_me"] = lab.casino.fair.apart(ds[0], lab.me)
			lab.m["dice_together"] = lab.casino.fair.apart(ds[0], ds[1])
			return true],
		_report_step(func(m) -> bool:
			return m.dice_touch_only == [-1, -1] and float(m.slap_dv) < 0.05 and not m.grab_picks_die and m.apart_bot and m.apart_mug \
				and m.apart_me and not m.dice_together),
	]


# ------------------------------------------------------------------ casino_fair_places

static func _places() -> Array:
	return [
		["my slot machine", func(lab) -> bool:
			lab.casino.wallet(1).chips = 1000
			lab.mode.respawn(lab.me, L.slot_pos(1) + Vector3(1.6, 1.0, 0))
			return true, 0.4],
		["step back, a bot tries it", func(lab) -> bool:
			lab.m["mine"] = _use(lab, 1, "slots", "m1.kC")
			lab.casino.btn.drop(1)   # ({jump}: out of the machine, still standing at it; it's still mine)
			_bot(lab, 962, L.slot_pos(1) + Vector3(1.6, 1.0, 0.5))
			lab.m["bot_strict"] = lab.casino.btn.enter(962, "slots", "m1", true)
			lab.m["bot_near"] = lab.casino.btn.enter(962, "slots", "m1")
			lab.m["bot_got"] = str(lab.casino.btn.in_of(962).get("place", ""))
			lab.m["bot_press"] = (func() -> String:
				lab.casino.btn._rate.clear()
				return lab.casino.btn.press(962, "slots", "m1.kC")).call()
			lab.casino.btn.drop(962)
			lab.m["me_back"] = lab.casino.btn.enter(1, "slots", "m1", true)
			lab.casino.btn.drop(1)
			return true],
		["blackjack place", func(lab) -> bool:
			var BJ = lab.casino.tables.blackjack
			lab.mode.respawn(lab.me, BJ.seat_pos(3) + Vector3(0, 1.0, 0))
			_bot(lab, 963, BJ.seat_pos(3) + Vector3(0, 1.0, 0) + Vector3(0.3, 0, 0.3))
			return true, 0.4],
		["bot tries my blackjack place", func(lab) -> bool:
			lab.m["bj_mine"] = _use(lab, 1, "blackjack", "s3.kC")
			lab.casino.btn.drop(1)
			lab.m["bj_bot_strict"] = lab.casino.btn.enter(963, "blackjack", "s3", true)
			lab.casino.btn.drop(963)
			return true],
		["a Rec Room machine", func(lab) -> bool:
			var H = lab.casino.tables.hilo
			lab.mode.respawn(lab.me, H.stand_pos())
			_bot(lab, 964, H.stand_pos() + Vector3(0, 0, 0.5))
			return true, 0.4],
		["bot tries to step in beside me", func(lab) -> bool:
			lab.m["hilo_me"] = lab.casino.btn.enter(1, "hilo", "", true)
			lab.m["hilo_bot"] = lab.casino.btn.enter(964, "hilo", "", true)
			lab.m["hilo_bot_press"] = (func() -> String:
				lab.casino.btn._rate.clear()
				return lab.casino.btn.use(964, "hilo", "kC")).call()
			lab.casino.btn.drop(1)
			lab.m["hilo_bot_after"] = lab.casino.btn.enter(964, "hilo", "", true)   # (I stepped off without playing: it's free)
			return true],
		_report_step(func(m) -> bool:
			return m.mine == "" and m.bot_strict == "taken" and m.bot_got != "m1" and m.bot_press != "" and m.me_back == "" \
				and m.bj_mine == "" and m.bj_bot_strict == "taken" and m.hilo_me == "" and m.hilo_bot == "taken" \
				and m.hilo_bot_press != "" and m.hilo_bot_after == ""),
	]


# ------------------------------------------------------------------ casino_fair_shared

static func _shared() -> Array:
	return [
		["the Big Spin", func(lab) -> bool:
			var W = lab.casino.tables.spin
			lab.casino.wallet(1).chips = 1000
			lab.mode.respawn(lab.me, W.stand_pos() + Vector3(0.9, 0.1, 0))
			_bot(lab, 971, W.stand_pos() + Vector3(0.9, 0.1, 0.5))
			_bot(lab, 972, W.stand_pos() + Vector3(0.9, 0.1, -0.5))
			return true, 0.4],
		["SPIN with nothing riding / with someone else riding", func(lab) -> bool:
			var W = lab.casino.tables.spin
			lab.m["bystander_spin"] = _use(lab, 972, "spin", "spin")
			for b in ["kC", "k2", "k5", "seg0"]:
				_use(lab, 1, "spin", b)
			for b in ["kC", "k5", "k0", "seg1"]:
				_use(lab, 971, "spin", b)
			lab.m["me_spin"] = _use(lab, 1, "spin", "spin")
			lab.m["after_me"] = W.phase
			lab.m["last_call"] = W.call_t > 0.0
			lab.m["other_bets_late"] = _use(lab, 971, "spin", "seg2")   # (last bets: still open)
			lab.m["other_spin"] = _use(lab, 971, "spin", "spin")
			lab.m["after_all"] = W.phase
			return true],
		["the wheel comes round", func(lab) -> bool:
			var W = lab.casino.tables.spin
			return W.phase == "bets", 0.2],
		["last bets run out", func(lab) -> bool:
			var W = lab.casino.tables.spin
			if not s.has("lc"):
				s["lc"] = true
				for b in ["kC", "k2", "k5", "seg0"]:
					_use(lab, 1, "spin", b)
				_use(lab, 971, "spin", "seg1")
				_use(lab, 1, "spin", "spin")
				lab.m["lc_waiting"] = W.phase == "bets" and W.call_t > 0.0
				W.call_t = 0.05
				return false
			if since(lab) < 0.3:
				return false
			lab.m["lc_spun"] = W.phase == "spin"
			return true],
		["roulette", func(lab) -> bool:
			var R = lab.casino.tables.roulette
			R.phase = "bets"
			R.timer = -1.0
			lab.mode.respawn(lab.me, R.con_spot(0) + Vector3(0, 1.0, 0))
			_bot(lab, 971, R.con_spot(1) + Vector3(0, 1.0, 0))
			return true, 0.4],
		["SPIN NOW alone doesn't hurry the other bettor", func(lab) -> bool:
			var R = lab.casino.tables.roulette
			for b in ["c0.kC", "c0.k2", "c0.k5", "c0.red"]:
				_use(lab, 1, "roulette", b)
			for b in ["c1.kC", "c1.k2", "c1.k5", "c1.black"]:
				_use(lab, 971, "roulette", b)
			var t0: float = R.timer
			lab.m["r_me_now"] = _use(lab, 1, "roulette", "c0.spin")
			lab.m["r_timer_kept"] = R.timer > R.HURRY + 1.0 and absf(R.timer - t0) < 0.5
			lab.m["r_other_now"] = _use(lab, 971, "roulette", "c1.spin")
			lab.m["r_hurried"] = absf(R.timer - R.HURRY) < 0.05
			return true],
		["craps: the shooter sits on the dice", func(lab) -> bool:
			var C = lab.casino.tables.craps
			if not s.has("cr"):
				s["cr"] = true
				C.roll = null
				C._home_t = -1.0
				C.point = 6
				C.shooter = 1
				C.idle_t = C.SHOOTER_IDLE - 0.3
				lab.mode.respawn(lab.me, C.con_spot(0) + Vector3(0, 1.0, 0))
				s["dale0"] = int(C.st.get("dale_rolled", 0))
				return false
			if since(lab) < 0.6:
				return false
			lab.m["dale_rolled"] = int(C.st.get("dale_rolled", 0)) - int(s.dale0)
			return true],
		_report_step(func(m) -> bool:
			return m.bystander_spin == "disabled" and m.me_spin == "" and m.after_me == "bets" and m.last_call and m.other_bets_late == "" \
				and m.other_spin == "" and m.after_all == "spin" and m.lc_waiting and m.lc_spun \
				and m.r_me_now == "" and m.r_timer_kept and m.r_other_now == "" and m.r_hurried and m.dale_rolled == 1),
	]


# ------------------------------------------------------------------ casino_fair_poker

## Sit `pid` at poker place i with `amount` chips (the buy-in's money path without walking up: try_bet's
## escrow, then on_bet).
static func _sit(lab, i: int, pid: int, amount: int) -> void:
	var P = lab.casino.tables.poker
	var w: Dictionary = lab.casino.wallet(pid)
	w.chips = int(w.chips) - amount
	if not lab.casino.escrow.has("poker"):
		lab.casino.escrow["poker"] = {}
	lab.casino.escrow.poker[pid] = int(lab.casino.escrow.poker.get(pid, 0)) + amount
	P.claims[i] = pid
	P.on_bet(pid, "buyin", amount)


## A hand where `loser` (place b) shoves everything and `winner` (place a) calls and wins.
static func _hand(lab, a: int, b: int) -> void:
	var P = lab.casino.tables.poker
	for i in [a, b]:
		P.hs[i] = P._blank()
		P.hs[i].live = true
		P.hs[i].pid = int(P.occ[i].pid)
	var all_in := int(P.occ[b].stack)
	P._put(b, all_in)
	P._put(a, mini(all_in, int(P.occ[a].stack)))
	P._pay({a: P._pot_total()})


static func _leave_all(lab) -> void:
	var P = lab.casino.tables.poker
	for i in P.SEATS:
		if not P.occ[i].is_empty():
			P._leave(i)
		P.claims.erase(i)


static func _cash(w: Dictionary) -> String:
	var c := w.duplicate(true)
	return Wallet.cash_out_chips(c, 5, "2099-01-01", 20, 100, 1000 + Chips.gift_of(c))


static func _poker() -> Array:
	return [
		["dumping: two friends lose their free 1,000s to D", func(lab) -> bool:
			var P = lab.casino.tables.poker
			P.stage = "wait"
			var c = lab.casino
			for pid in [981, 982, 983]:
				c.wallet(pid).chips = 1000   # (the daily stack)
				c.wallet(pid)["chips_gift"] = 0
			_sit(lab, 0, 981, 1000)
			_sit(lab, 1, 982, 1000)
			_sit(lab, 2, 983, 1000)
			lab.m["free_in"] = [int(P.occ[0].free), int(P.occ[1].free), int(P.occ[2].free)]
			_hand(lab, 0, 1)
			_hand(lab, 0, 2)
			lab.m["d_stack"] = [int(P.occ[0].stack), int(P.occ[0].free)]
			lab.m["table_free"] = c.free_held.get("poker", {}).get(981, 0)
			_leave_all(lab)
			var w: Dictionary = c.wallet(981)
			lab.m["d_wallet"] = [int(w.chips), Chips.gift_of(w), Chips.cashable(w)]
			lab.m["d_cash_out"] = _cash(w)
			lab.m["d_board"] = Chips.board_stack(w)
			return true],
		["the free chips play: a house win is cashable", func(lab) -> bool:
			var c = lab.casino
			var w: Dictionary = c.wallet(981)
			var before := Chips.cashable(w)
			if not c.escrow.has("roulette"):
				c.escrow["roulette"] = {}
			w.chips = int(w.chips) - 1000
			c.escrow.roulette[981] = 1000
			c.settle("roulette", 981, 1000, 2000)   # (1,000 of his free chips on red: it comes in)
			lab.m["after_house_win"] = [int(w.chips), Chips.gift_of(w), Chips.cashable(w) - before]
			w.chips = int(w.chips) - 3000
			c.escrow.roulette[981] = 3000
			c.settle("roulette", 981, 3000, 0)   # (and the rest goes: losses eat the gift first)
			lab.m["after_house_loss"] = [int(w.chips), Chips.gift_of(w), Chips.cashable(w)]
			return true],
		["bought chips won are cashable", func(lab) -> bool:
			var c = lab.casino
			# B bought 1,000 chips with Smuckbucks (2,000 = 1,000 free + 1,000 bought); W has his free 1,000
			c.wallet(984).chips = 2000
			c.wallet(984)["chips_gift"] = 0
			c.wallet(985).chips = 1000
			c.wallet(985)["chips_gift"] = 0
			_sit(lab, 3, 984, 1000)
			_sit(lab, 4, 985, 1000)
			var P = lab.casino.tables.poker
			lab.m["bought_free_in"] = [int(P.occ[3].free), int(P.occ[4].free)]
			_hand(lab, 4, 3)
			_leave_all(lab)
			var w: Dictionary = c.wallet(985)
			lab.m["w_wallet"] = [int(w.chips), Chips.gift_of(w), Chips.cashable(w)]
			var b: Dictionary = c.wallet(984)
			lab.m["b_wallet"] = [int(b.chips), Chips.gift_of(b), Chips.cashable(b)]
			return true],
		["a dumper who drops: the refund keeps them free", func(lab) -> bool:
			var c = lab.casino
			for pid in [986, 987]:
				c.wallet(pid).chips = 1000
				c.wallet(pid)["chips_gift"] = 0
			_sit(lab, 0, 986, 1000)
			_sit(lab, 1, 987, 1000)
			_hand(lab, 0, 1)
			c.refund("poker", 986)   # (the lobby closing / a crash: the escrow goes back)
			var w: Dictionary = c.wallet(986)
			lab.m["refund_wallet"] = [int(w.chips), Chips.gift_of(w), Chips.cashable(w)]
			lab.casino.tables.poker.occ[0] = {}
			lab.casino.tables.poker.occ[1] = {}
			_leave_all(lab)
			return true],
		["a signed copy keeps the gift", func(lab) -> bool:
			var w: Dictionary = Wallet._from({"coins": 10, "chips": 3000, "chips_gift": 1234, "rev": 1})
			var cp := Wallet.signed_copy("labfair", w)
			lab.m["signed_gift"] = int(Wallet.check_copy(cp, "labfair").get("chips_gift", -1))
			return true],
		_report_step(func(m) -> bool:
			return m.free_in == [1000, 1000, 1000] and m.d_stack == [3000, 3000] and int(m.table_free) == 3000 \
				and m.d_wallet == [3000, 2000, 0] and m.d_cash_out == "chips" and m.d_board == 1000 \
				and m.after_house_win == [4000, 2000, 1000] and m.after_house_loss == [1000, 0, 0] \
				and m.bought_free_in == [0, 1000] and m.w_wallet == [2000, 0, 1000] and m.b_wallet == [1000, 0, 0] \
				and m.refund_wallet == [2000, 1000, 0] and m.signed_gift == 1234),
	]


# ------------------------------------------------------------------ casino_fair_view

static func _view() -> Array:
	return [
		["my slot machine", func(lab) -> bool:
			lab.mode.respawn(lab.me, L.slot_pos(SLOT) + Vector3(1.6, 1.0, 0))
			return true, 0.4],
		["in", func(lab) -> bool:
			lab.m["enter"] = lab.casino.btn.enter(1, "slots", "m%d" % SLOT, true)
			return true, 0.6],
		["a bot in my face, one behind me", func(lab) -> bool:
			var rig = lab.game.rig
			lab.m["cam_owned"] = lab.casino._cam_owned
			var cam: Camera3D = rig.close_cam
			var o := cam.global_position
			var fw := -cam.global_basis.z
			var face = _bot(lab, 991, o + fw * 0.55 + Vector3.DOWN * 0.6)
			face.freeze = true   # (hold it there: it's standing in the way on purpose)
			var back = _bot(lab, 992, o - fw * 1.6 + Vector3.DOWN * 0.6)
			back.freeze = true
			s["face"] = face
			s["back"] = back
			return true, 0.4],
		["hidden from my camera", func(lab) -> bool:
			var lay := lab.casino.SELF_LAYER as int
			lab.m["face_veiled"] = _all_on(s.face, lay)
			lab.m["back_veiled"] = _any_on(s.back, lay)
			lab.m["veiled_n"] = lab.casino.fair.veiled_n
			lab.casino.leave_machine()
			return true, 0.4],
		["shown again", func(lab) -> bool:
			lab.m["face_after"] = _any_on(s.face, lab.casino.SELF_LAYER)
			lab.m["veiled_after"] = lab.casino.fair.veiled_n
			return true],
		_report_step(func(m) -> bool:
			return m.enter == "" and m.cam_owned and m.face_veiled and not m.back_veiled and int(m.veiled_n) >= 1 \
				and not m.face_after and int(m.veiled_after) == 0),
	]


static func _vis(b) -> Array:
	return (b as Node).find_children("*", "VisualInstance3D", true, false)


static func _all_on(b, lay: int) -> bool:
	var vs := _vis(b)
	if vs.is_empty():
		return false
	for v in vs:
		if (v as VisualInstance3D).layers != lay:
			return false
	return true


static func _any_on(b, lay: int) -> bool:
	for v in _vis(b):
		if (v as VisualInstance3D).layers == lay:
			return true
	return false
