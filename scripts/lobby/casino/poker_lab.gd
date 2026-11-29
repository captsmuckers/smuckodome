extends RefCounted
## --lab=casino_poker (run by casino_lab.gd): the drop-in poker table, played only with its buttons by the host
## and two lab-only players (dummy bodies with lab chip accounts), with rigged cards so every result is known.
##   - BUY IN from the keypad (500), alone at the table = WAITING FOR PLAYERS; an amount under the minimum is
##     refused; MIN buys in for 200; a press at someone else's place is refused.
##   - Hand 1 (3 players): blinds 10 / 20, the legal buttons lit (and only those enabled on the server), a raise
##     under the minimum refused, a raise to 60, calls, checks to the river; the showdown: three aces beat three
##     kings, "THREE OF A KIND" over the pot, the stacks right.
##   - Hand 2: a raise to 400, a short all-in for 140 (RAISE isn't lit for it) and a call: a side pot. The
##     all-in player's queens win the main pot, the jacks win the side pot.
##   - Hand 3: time outs (facing a bet: fold; free to check: check), then a player walks away mid-hand: their
##     hand is folded, their stack is back in their chips, and the last player wins the pot.
##   - Hand 4: two time outs in a row sit you out: the table waits (WAITING FOR PLAYERS), a press at your
##     console brings you back. Hand 5: CASH OUT mid-hand folds and pays your stack back.
##   - Every chip is accounted for (wallets + stacks + pot), no public message ever carried a hole card that
##     wasn't shown, each player's hole cards went to them only, the camera framed the table while playing.
##   - The bytes this table sent, per client per second.

const Lay = preload("res://scripts/lobby/casino/layout.gd")
const Cards = preload("res://games/poker/cards.gd")
const D1 := 911
const D2 := 912

var lab
var casino
var P
var m: Dictionary
var steps: Array = []
var k := 0
var tt := 0.0
var clock := 0.0
var total0 := 0
var owners := {}               # "hand/place" -> pid (who was dealt in, server side)
var _x := {}                   # scratch between steps


func _init(l) -> void:
	lab = l
	casino = l.casino
	P = casino.tables.poker
	m = l.m


func press(pid: int, bid: String) -> String:
	casino.btn._rate.erase(pid)
	return casino.btn.press(pid, "poker", bid)


func presses(pid: int, bids: Array) -> Array:
	var out: Array = []
	for b in bids:
		out.append(press(pid, b))
	return out


func wallet(pid: int) -> int:
	return casino.chips_of(pid)


func total() -> int:
	return wallet(1) + wallet(D1) + wallet(D2) + P.table_chips()


func stacks() -> Array:
	return [int(P.occ[0].get("stack", -1)), int(P.occ[2].get("stack", -1)), int(P.occ[4].get("stack", -1))]


static func cl(s: String) -> Array:
	return Cards.parse_list(s)


## The actor (a lab player or me) presses: me -> b0, D1 -> b2, D2 -> b4 (one of "call", "check"...).
func act_for(kind: String) -> String:
	var who: int = {0: 1, 2: D1, 4: D2}.get(P.actor, 0)
	if who == 0:
		return "nobody"
	return press(who, "s%d.%s" % [P.actor, kind])


func tick() -> void:
	if steps.is_empty():
		_steps()
	var dt := 1.0 / 60.0
	clock += dt
	tt += dt
	if P.stage == "bet" or P.stage == "show":
		for i in P.SEATS:
			if bool(P.hs[i].live):
				owners["%d/%d" % [P.hand_no, i]] = int(P.hs[i].pid)
	if k >= steps.size():
		return
	var s: Array = steps[k]
	if (s[1] as Callable).call():
		k += 1
		tt = 0.0
	elif tt > 40.0:
		m["stuck"] = [s[0], P.stage, P.actor, P.hand_no, stacks()]
		steps = []
		lab._report(false)


func _steps() -> void:
	steps = [
		["setup", func() -> bool:
			for e in [[1, 0], [D1, 2], [D2, 4]]:
				var at: Vector3 = P.seat_pos(e[1]) + Vector3(0, 1.0, 0)
				if e[0] == 1:
					lab.mode.respawn(lab.me, at)
				else:
					lab.game.spawn("player", at, {"peer": e[0], "name": "Lab%d" % e[1], "color": Color.GRAY})
				var w: Dictionary = casino.wallet(e[0])
				w.chips = 2000
				w.earned = 10
			P.audit = []
			casino.count_bytes = true
			return true],
		["settle", func() -> bool:
			if tt < 0.4:
				return false
			total0 = total()
			m["total_before"] = total0
			var pure := {}
			pure["faces"] = [P.face_of(Cards.parse("As")), P.face_of(Cards.parse("Kh")), P.face_of(Cards.parse("2c")), P.face_of(Cards.parse("Td"))]
			var names: Array = []
			for h in ["As Ah Ad Kc Kd 2s 3h", "9h Th Jh Qh Kh 2c 3d", "4c 4d 4h 4s 9c 2d 3h", "2c 3d 4h 5s Ac Kd Kh", "Ac Kc 9c 5c 2c 2d 2h"]:
				names.append(Cards.describe(Cards.eval(cl(h))))
			pure["names"] = names
			pure["order"] = Cards.eval(cl("As Ah Ac 2d 3h 9s Td")) > Cards.eval(cl("Ks Kh Kc 2d 3h 9s Td"))
			m["pure"] = pure
			return true],
		["buy in alone", func() -> bool:
			m["early_call"] = press(1, "s0.call")   # (nothing to call: not seated, no hand)
			m["buy_presses"] = presses(1, ["s0.kC", "s0.k5", "s0.k0", "s0.k0", "s0.buyin"])
			m["buy_alone"] = [int(P.occ[0].get("stack", 0)), casino.held_on("poker", 1), wallet(1)]
			return true],
		["waiting", func() -> bool:
			if tt < 0.3:
				return false
			m["waiting"] = [P.stage, str(P.kps[0].status), P.button_lit("s0.buyin"), P.button_lit("s0.cashout")]
			return true],
		["others buy in", func() -> bool:
			m["d1_buy"] = press(D1, "s2.buyin")   # (the keypad's 1,000)
			press(D2, "s4.kC")
			press(D2, "s4.k5")
			press(D2, "s4.k0")
			m["d2_low"] = [press(D2, "s4.buyin"), P.occ[4].is_empty()]   # 50: under the minimum
			m["d2_min"] = presses(D2, ["s4.xmin", "s4.buyin"])
			m["d2_other_place"] = [press(D2, "s2.cashout"), press(D1, "s0.cashout")]   # (someone else's place)
			m["stacks_in"] = stacks()
			P.rig = {"holes": {0: cl("As Ah"), 2: cl("Ks Kd"), 4: cl("2c 7d")}, "board": cl("Ac Kh 7h 2s 9c")}
			return true],
		["hand 1 dealt", func() -> bool:
			if P.stage != "bet" or P.hand_no != 1:
				return false
			m["h1_deal"] = [P.dealer, P.actor, int(P.hs[2].bet), int(P.hs[4].bet)]
			m["h1_enabled"] = [P.button_enabled(1, "s0.fold"), P.button_enabled(1, "s0.check"), P.button_enabled(1, "s0.call"),
				P.button_enabled(1, "s0.raise"), P.button_enabled(1, "s0.allin")]
			m["h1_not_your_turn"] = press(D1, "s2.call")
			return true],
		["hand 1 raise", func() -> bool:
			if tt < 0.1:
				return false
			m["h1_lit"] = [P.button_lit("s0.fold"), P.button_lit("s0.check"), P.button_lit("s0.call"), P.button_lit("s0.raise"), P.button_lit("s0.allin"), P.button_lit("s0.buyin")]
			m["h1_led"] = str(P.kps[0].status)
			m["h1_cam"] = [casino.cam_by, lab.game.rig.override_xf != null]
			presses(1, ["s0.k3", "s0.k0"])
			m["h1_small_raise"] = [press(1, "s0.raise"), P.actor, P.cur_bet]   # 30 < the min raise (to 40): refused, still my turn
			presses(1, ["s0.kC", "s0.k6", "s0.k0"])
			press(1, "s0.raise")
			m["h1_raised"] = [P.cur_bet, P.min_raise, P.actor]
			return true],
		["hand 1 calls and checks", func() -> bool:
			if P.stage == "show":
				return true
			if P.stage == "bet" and P.actor >= 0:
				if P.board.size() == 3 and not m.has("h1_flop"):
					m["h1_flop"] = [P.actor, P.button_enabled(D1, "s2.check"), P.button_enabled(D1, "s2.call"), P._pot_total()]
				act_for("call" if int(P.options_for(P.actor).call) > 0 else "check")
			return false],
		["hand 1 showdown", func() -> bool:
			if tt < 0.1:
				return false
			var shown: Array = []
			for row in P._state().s:
				shown.append(int(row[4]) & P.F_SHOWN != 0)
			m["h1"] = {"name": str(P.result.get("name", "")), "won": P.result.get("won", []), "stacks": stacks(), "shown": shown,
				"plaque": str(P._plaque.text) if P._plaque != null else "", "led": str(P.kps[0].status)}
			m["h1_conserved"] = total() == total0
			P.stage_t = minf(P.stage_t, 0.3)
			P.rig = {"holes": {0: cl("Js Jh"), 2: cl("3c 4d"), 4: cl("Qs Qh")}, "board": cl("Qd Jd 8c 5s 2h")}
			return true],
		["hand 2: a side pot", func() -> bool:
			if P.stage == "show" and P.hand_no == 2:
				return true
			if P.stage != "bet" or P.hand_no != 2 or P.actor < 0:
				return false
			if not m.has("h2_deal"):
				m["h2_deal"] = [P.dealer, P.actor]
			if P.board.is_empty():
				match P.actor:
					2:
						presses(D1, ["s2.kC", "s2.k4", "s2.k0", "s2.k0"])
						m["h2_raise"] = press(D1, "s2.raise")
					4:
						m["h2_short_raise_lit"] = P.button_enabled(D2, "s4.raise")
						m["h2_allin"] = press(D2, "s4.allin")
					0:
						m["h2_call"] = press(1, "s0.call")
						m["h2_pots"] = Cards.build_pots({0: int(P.hs[0].tot), 2: int(P.hs[2].tot), 4: int(P.hs[4].tot)}, {})
			else:
				act_for("check")
			return false],
		["hand 2 showdown", func() -> bool:
			m["h2"] = {"name": str(P.result.get("name", "")), "won": P.result.get("won", []), "stacks": stacks(), "side_pots": P.st.side_pots}
			m["h2_conserved"] = total() == total0
			P.stage_t = minf(P.stage_t, 0.3)
			return true],
		["hand 3: time outs", func() -> bool:
			if P.stage != "bet" or P.hand_no != 3 or P.actor < 0:
				return false
			if not m.has("h3_deal"):
				m["h3_deal"] = [P.dealer, P.actor]
			if P.board.is_empty():
				if P.actor == 4 or P.actor == 2:
					P.act_t = minf(P.act_t, 0.05)   # (the clock runs out)
				elif P.actor == 0:
					press(1, "s0.call")
				return false
			m["h3_timeouts"] = [bool(P.hs[4].fold), int(P.occ[4].to), int(P.occ[2].to), bool(P.hs[2].fold), P.st.timeouts]   # (D1 checked on time out)
			_x["d1_stack"] = int(P.occ[2].stack)
			_x["d1_wallet"] = wallet(D1)
			lab.game.players_by_peer[D1].global_position = Lay.at(Vector3(-7.0, 1.0, -3.0))   # walks away mid-hand
			return true],
		["walked away", func() -> bool:
			if tt < 0.2:
				return false
			m["walk_away"] = {"seat_free": P.occ[2].is_empty(), "folded": bool(P.hs[2].fold) or P.stage != "bet",
				"paid_back": wallet(D1) - int(_x.d1_wallet), "stack": int(_x.d1_stack), "escrow": casino.held_on("poker", D1), "stage": P.stage}
			m["h3_conserved"] = total() == total0
			P.stage_t = minf(P.stage_t, 0.3)
			return true],
		["hand 4: sitting out", func() -> bool:
			if P.hand_no == 4 and P.stage == "wait":
				return true
			if P.stage != "bet" or P.hand_no != 4 or P.actor < 0:
				if P.stage == "show":
					P.stage_t = minf(P.stage_t, 0.3)
				return false
			if P.actor == 4:
				P.act_t = minf(P.act_t, 0.05)
			else:
				act_for("call" if int(P.options_for(P.actor).call) > 0 else "check")
			return false],
		["waiting again", func() -> bool:
			if tt < 0.2:
				return false
			m["sat_out"] = {"out": bool(P.occ[4].get("out", false)), "stage": P.stage, "my_led": str(P.kps[0].status), "their_led": str(P.kps[4].status)}
			m["back_press"] = press(D2, "s4.k1")
			return true],
		["hand 5: cash out mid-hand", func() -> bool:
			if P.stage != "bet" or P.hand_no != 5:
				return false
			_x["p1_stack"] = int(P.occ[0].stack)
			_x["p1_wallet"] = wallet(1)
			m["cashout_press"] = press(1, "s0.cashout")
			m["cashout"] = {"seat_free": P.occ[0].is_empty(), "paid_back": wallet(1) - int(_x.p1_wallet), "stack": int(_x.p1_stack), "stage": P.stage}
			return true],
		["last one leaves", func() -> bool:
			if tt < 0.3:
				return false
			lab.game.players_by_peer[D2].global_position = Lay.at(Vector3(-7.0, 1.0, -1.5))
			lab.mode.respawn(lab.me, Lay.at(Vector3(-5.0, 1.0, 0.0)))
			return true],
		["final", func() -> bool:
			if tt < 0.6:
				return false
			_final()
			return true],
	]


## The audit of every message, the bytes, and the verdict.
func _final() -> void:
	var leaks := 0
	var shown_early := 0
	var hole_msgs := 0
	var holes_ok := true
	var bc := 0
	var mine := {}
	for e in P.audit:
		var n: int = var_to_bytes(e[2]).size() + 12
		if int(e[0]) == -1:
			bc += n
			_x["nb"] = int(_x.get("nb", 0)) + 1
		else:
			mine[int(e[0])] = int(mine.get(int(e[0]), 0)) + n
		if str(e[1]) == "_c_state":
			var s: Dictionary = P.unpack(e[2][0])
			for row in s.s:
				var fl := int(row[4])
				if fl & P.F_SHOWN:
					if not str(s.ph) in ["show", "runout"]:
						shown_early += 1
				else:
					for c in row[6]:
						if int(c) != -1:
							leaks += 1
		elif str(e[1]) == "_c_hole":
			hole_msgs += 1
			if int(e[0]) == -1 or int(owners.get("%d/%d" % [int(e[2][0]), int(e[2][1])], -2)) != int(e[0]):
				holes_ok = false
	var top := 0
	for pid in mine:
		top = maxi(top, int(mine[pid]))
	m["noleak"] = {"messages": P.audit.size(), "leaks": leaks, "shown_early": shown_early, "hole_msgs": hole_msgs, "holes_to_owner_only": holes_ok}
	m["bytes_per_s"] = snappedf((bc + top) / maxf(clock, 0.1), 0.1)
	m["bytes"] = {"broadcast": bc, "messages": int(_x.get("nb", 0)), "per_message": bc / maxi(1, int(_x.get("nb", 0))), "most_to_one": top, "secs": snappedf(clock, 0.1), "hands": P.hand_no}
	m["total_after"] = total()
	m["table_empty"] = [P.table_chips(), casino.held_on("poker", 1), casino.held_on("poker", D1), casino.held_on("poker", D2)]
	m["cam_released"] = lab.game.rig.override_xf == null
	m["stats"] = P.st.duplicate()
	var ok := true
	var why: Array = []
	var chk := func(c: bool, w: String) -> void:
		if not c:
			why.append(w)
	var pure: Dictionary = m.pure
	chk.call(pure.faces == [0, 25, 40, 35] and pure.order and str(pure.names[0]).begins_with("Full house") and str(pure.names[1]).begins_with("Straight flush")
		and str(pure.names[2]) == "Four Fours" and str(pure.names[3]).begins_with("Straight") and str(pure.names[4]).begins_with("Flush"), "pure")
	chk.call(m.early_call == "disabled" and m.buy_presses == ["", "", "", "", ""] and m.buy_alone == [500, 500, 1500], "buy in")
	chk.call(m.waiting == ["wait", "WAITING FOR\nPLAYERS", false, true], "waiting")
	chk.call(m.d1_buy == "" and m.d2_low[0] == "" and m.d2_low[1] and m.d2_min == ["", ""] and (m.d2_other_place as Array).count("") == 0, "others buy in")
	chk.call(m.stacks_in == [500, 1000, 200], "stacks in")
	chk.call(m.h1_deal == [0, 0, 10, 20] and m.h1_enabled == [true, false, true, true, true] and m.h1_not_your_turn == "disabled", "hand 1 deal")
	chk.call(m.h1_lit == [true, false, true, true, true, false] and str(m.h1_led).begins_with("YOUR TURN") and m.h1_cam == ["poker", true], "hand 1 lit / led / camera")
	chk.call(m.h1_small_raise == ["", 0, 20] and m.h1_raised == [60, 40, 2], "hand 1 raise")
	chk.call((m.h1_flop as Array).slice(0, 3) == [2, true, false], "hand 1 flop")
	var h1: Dictionary = m.h1
	chk.call(h1.name == "THREE OF A KIND" and (h1.won as Array).size() == 1 and int(h1.won[0][0]) == 0 and int(h1.won[0][1]) == 120 and h1.stacks == [620, 940, 140]
		and h1.shown == [true, false, true, false, true, false] and h1.plaque == "THREE OF A KIND" and str(h1.led).begins_with("WIN +120") and m.h1_conserved, "hand 1 showdown")
	var h2: Dictionary = m.h2
	chk.call(m.h2_deal == [2, 2] and m.h2_raise == "" and m.h2_short_raise_lit == false and m.h2_allin == "" and m.h2_call == "" and (m.h2_pots as Array).size() == 2
		and h2.stacks == [740, 540, 420] and int(h2.side_pots) >= 1 and m.h2_conserved, "hand 2 side pot")
	chk.call(m.h3_deal == [4, 4] and m.h3_timeouts == [true, 1, 1, false, 2], "hand 3 time outs")
	var wa: Dictionary = m.walk_away
	chk.call(wa.seat_free and wa.folded and int(wa.paid_back) == int(wa.stack) and int(wa.stack) == 520 and wa.escrow == 0 and m.h3_conserved, "walk away")
	var so: Dictionary = m.sat_out
	chk.call(so.out and so.stage == "wait" and so.my_led == "WAITING FOR\nPLAYERS" and str(so.their_led).ends_with("AWAY") and m.back_press == "", "sitting out")
	var co: Dictionary = m.cashout
	chk.call(m.cashout_press == "" and co.seat_free and int(co.paid_back) == int(co.stack) and int(co.stack) > 0, "cash out")
	var nl: Dictionary = m.noleak
	chk.call(nl.leaks == 0 and nl.shown_early == 0 and nl.holes_to_owner_only and int(nl.hole_msgs) >= 13, "no leak")
	chk.call(m.total_after == total0 and m.table_empty == [0, 0, 0, 0], "chips conserved")
	chk.call(m.cam_released, "camera released")
	m["failed"] = why
	ok = why.is_empty()
	steps = []   # (the step lambdas hold this object: break the cycle before quitting)
	lab._report(ok)


# ------------------------------------------------------------------ --poker-demo=mid|show (screenshots, casino_show)
# Me at place 0 and three lab players at places 1, 3 and 4, a rigged hand: kings full of queens for me.
#   mid:  the turn, someone bet 40, it's my turn with RAISE TO 120 typed, the crosshair on RAISE (it glows).
#   show: I raise to 120, everyone calls, checks on the river, the showdown stays up.

var _dm := {}


func demo(kind: String) -> void:
	var dt := 1.0 / 60.0
	if _dm.is_empty():
		if lab.t < 0.5:
			return
		_dm = {"t": 0.0, "acted": -1, "wait": 0.0}
		lab.mode.respawn(lab.me, P.seat_pos(0) + Vector3(0, 1.0, 0))
		var names := {921: "Dot", 922: "Rick", 923: "Earl"}
		var cols := [Color(0.9, 0.5, 0.7), Color(0.4, 0.6, 1.0), Color(0.95, 0.75, 0.3)]
		var k := 0
		for e in [[921, 1, 1000], [922, 3, 800], [923, 4, 1500]]:
			lab.game.spawn("player", P.seat_pos(e[1]) + Vector3(0, 1.0, 0), {"peer": e[0], "name": names[e[0]], "color": cols[k]})
			k += 1
			casino.wallet(e[0]).chips = 3000
			_dm["buy%d" % e[0]] = e[2]
		casino.wallet(1).chips = 2000
		P.rig = {"holes": {0: cl("Ks Kh"), 1: cl("Jc Jd"), 3: cl("7s 8s"), 4: cl("As 3d")}, "board": cl("Kd Qs 7h Qh 2c")}
		return
	_dm.t = float(_dm.t) + dt
	var t := float(_dm.t)
	if t > 0.3 and not _dm.has("bought"):
		_dm["bought"] = true
		press(1, "s0.buyin")
		for e in [[921, 1], [922, 3], [923, 4]]:
			var keys: Array = ["s%d.kC" % e[1]]
			for c in str(int(_dm["buy%d" % e[0]])):
				keys.append("s%d.k%s" % [e[1], c])
			keys.append("s%d.buyin" % e[1])
			presses(e[0], keys)
	if P.stage == "bet" and P.actor >= 0:
		if P.actor != int(_dm.acted):
			_dm.acted = P.actor
			_dm.wait = 0.45
		_dm.wait = float(_dm.wait) - dt
		var i: int = P.actor
		var pid: int = {0: 1, 1: 921, 3: 922, 4: 923}.get(i, 0)
		var to_call := int(P.options_for(i).call)
		if i == 0:
			if P.board.size() == 4 and to_call > 0:
				if not _dm.has("typed"):
					_dm["typed"] = true
					presses(1, ["s0.k1", "s0.k2", "s0.k0"])
				if kind == "mid":
					P.act_t = maxf(P.act_t, 12.0)   # (hold the moment)
				elif float(_dm.wait) < -1.0:
					press(1, "s0.raise")
			elif float(_dm.wait) <= 0.0:
				press(1, "s0.call" if to_call > 0 else "s0.check")
		elif float(_dm.wait) <= 0.0:
			if P.board.size() == 4 and i == 1 and to_call == 0:
				presses(pid, ["s1.k4", "s1.k0", "s1.raise"])
			else:
				press(pid, "s%d.%s" % [i, "call" if to_call > 0 else "check"])
	if P.stage == "show":
		P.hold_show = true
	# the crosshair: on RAISE (mid), on the pot (show)
	var cam: Camera3D = lab.get_viewport().get_camera_3d()
	if cam != null and lab.game.rig != null and P.btn.engaged("poker"):
		var at: Vector3 = P.btn.pos_of("poker|s0.raise") if kind == "mid" else Lay.at(P.PK) + Vector3(0, P.TOP + 0.25, 0)
		var f := (at - cam.global_position).normalized()
		lab.game.rig.yaw = atan2(-f.x, -f.z)
		lab.game.rig.pitch = rad_to_deg(asin(f.y))
