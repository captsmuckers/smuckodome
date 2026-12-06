extends "res://scripts/lobby/part.gd"
## Headless tests for SMUCKO'S (./lab.sh casino_* drunk; they run in the lobby mode):
##   casino_wallet  daily top-up / pity / escrow / rejected bets / teardown refund / signed backup / nightly payout
##   casino_cashier the cashier window: buy / cash out, floor, caps, refusals, signed wallet round trip
##   casino_door    the cellar doors' handle takes you down and the push bar brings you back up; 86'd = refused
##   casino_slots   the slot machines: RTP / hit rate over 400k spins, then 12 real spins (see _casino_slots)
##   casino_buttons the machine buttons: hover picking, server refusals (range / sight / disabled / rate), the
##                  keypad, and a Big Spin and a blackjack hand played only with buttons
##   casino_hints   no floating text / how-to labels at the tables; no "[LMB] grab" chip while aiming at a machine
##   casino_leave   LMB presses (grab masked), LEAVE / UNSTUCK let go of the camera, results, the Tab card
##   casino_enter   enter to play: outside only "[LMB] Play", presses refused until you enter, leaving, full places
## (more scenarios are added per milestone: drunk, casino_odds, casino_dice, casino_load...)

const L = preload("res://scripts/lobby/casino/layout.gd")
const Chips = preload("res://scripts/lobby/casino/chips.gd")
const WingLab = preload("res://scripts/lobby/casino/wing_lab.gd")
const FixLab = preload("res://scripts/lobby/casino/fix_lab.gd")
const FairLab = preload("res://scripts/lobby/casino/fair_lab.gd")
const PassLab = preload("res://scripts/lobby/casino/pass_lab.gd")
const PinLab = preload("res://scripts/lobby/casino/pinball_lab.gd")
const LoungeLab = preload("res://scripts/lobby/casino/lounge_lab.gd")

var t := 0.0
var _prev := -1.0
var me = null
var m := {}
var _x = null
var _y = null
var _step := 0
var casino


## A table that does whatever the lab says (bet checks without a real game).
class LabTable extends "res://scripts/lobby/casino/table.gd":
	var open := true
	var near := true
	var got: Array = []
	func _init() -> void:
		id = "lab"
		steps = [10, 25]
		limit = 100
	func betting_open() -> bool:
		return open
	func in_range(_p) -> bool:
		return near
	func legal(kind: String) -> bool:
		return kind == "red"
	func on_bet(pid: int, kind: String, amount: int) -> void:
		got.append([pid, kind, amount])


## Labs with a real client (casino/client_lab.gd): the node exists on the host and on its child client.
const CLIENT_LABS := ["casino_drinks", "casino_cigar_net", "casino_derby_net"]
var client_lab = null


func build() -> void:
	if CLIENT_LABS.has(Net.lab.trim_suffix("_client")):
		client_lab = load("res://scripts/lobby/casino/client_lab.gd").new()
		client_lab.name = "ClientLab"
		client_lab.lab = self
		client_lab.game = game
		add_child(client_lab)


func tick(dt: float) -> void:
	if client_lab != null:
		return   # (the client lab runs itself)
	if not (Net.lab.begins_with("casino") or Net.lab == "drunk") or Net.lab.begins_with("casino_area"):
		return   # (casino_area*: scripts/lobby/casino_area_lab.gd)
	casino = mode.casino
	me = game.players_by_peer.get(1)
	if me == null:
		return
	_prev = t
	t += dt
	if t > float(_limit()):
		m["timeout"] = true
		_report(false)
		return
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	if has_method("_" + Net.lab):
		call("_" + Net.lab)
	elif WingLab.handles(Net.lab):
		WingLab.run(self)   # (the Rec Room's machines: casino/wing_lab.gd)
	elif FixLab.handles(Net.lab):
		FixLab.run(self)    # (the 2026-12-03 bug pass: casino/fix_lab.gd)
	elif FairLab.handles(Net.lab):
		FairLab.run(self)   # (fair play, 2026-12-03: casino/fair_lab.gd)
	elif PassLab.handles(Net.lab):
		PassLab.run(self)   # (the polish and bug pass, round 2: casino/pass_lab.gd)
	elif PinLab.handles(Net.lab):
		PinLab.run(self)    # (COSMIC COOKOUT, the pinball: casino/pinball_lab.gd)
	elif LoungeLab.handles(Net.lab):
		LoungeLab.run(self) # (2026-12-04: the lounge seats, the new bar, the Back Room sign, my own labels: casino/lounge_lab.gd)
	elif t > 1.0:
		m["unknown"] = Net.lab
		_report(false)


func _limit() -> float:
	if LoungeLab.handles(Net.lab):
		return 150.0
	if PinLab.handles(Net.lab):
		return 1500.0   # (game time: a whole bot game at the machine, or the net lab's real-time game)
	return 9999.0 if Net.lab in ["casino_show", "casino_bj_show"] else (1500.0 if Net.lab in ["casino_dice", "casino_load"] else (300.0 if Net.lab == "casino_pay" else 90.0))


## --lab=casino_show (not in lab.sh; never quits, for screenshots): the host stands inside the casino.
##   --buzz=N keeps your buzz at N, --at=x,z stands you there (casino coordinates), --face=x,z looks there,
##   --use-at=SEC presses {use} once at SEC (with --slot-demo=a,b,c: a slot spin that lands on those stops),
##   --grab-from=SEC holds {grab} from SEC on (a pachinko cabinet fires), --play=tid:bid stands you at that
##   button's console and presses it (in that game: its camera, its LEDs).
func _casino_show() -> void:
	var args := OS.get_cmdline_user_args()
	var bz := -1.0
	var where := Vector3(0, 1.0, 2.5)
	var face := Vector3(0, 0, -1)
	for a in args:
		if a.begins_with("--buzz="):
			bz = float(a.substr(7))
		elif a.begins_with("--at="):
			var v := a.substr(5).split(",")
			where = Vector3(float(v[0]), 1.0, float(v[1]))
		elif a.begins_with("--face="):
			var v := a.substr(7).split(",")
			face = Vector3(float(v[0]), 0, float(v[1]))
		elif a.begins_with("--wing=") and at(0.5):
			WingLab.show(self, a.substr(7))   # (a Rec Room machine set up for a mid-round screenshot)
		elif a.begins_with("--grab-from=") and t > float(a.substr(12)):
			game.inputs[1] = {"m": Vector2.ZERO, "b": int(game.inputs[1].get("b", 0)) | 2}   # hold {grab} (pachinko: fire)
		elif a.begins_with("--fx-at=") and at(float(a.get_slice("=", 1).get_slice(":", 0))):
			# a result effect for a screenshot: --fx-at=SEC:tid:stake:pay (casino.gd _c_result; the wallet counts too)
			var fx := a.get_slice("=", 1).split(":")
			casino.wallet(1).chips = int(casino.wallet(1).chips) + int(fx[3]) - int(fx[2])
			casino._c_result(fx[1], 1, int(fx[2]), int(fx[3]))
		elif a.begins_with("--tab-at=") and t > float(a.substr(9)) and not m.has("tab"):
			m["tab"] = true
			game.hud._show_mode_card(game)   # (the Tab card, as if {scores} were held)
		elif a.begins_with("--use-at=") and at(float(a.substr(9))):
			press(8)   # press {use} once (the slots demo)
		elif a.begins_with("--play=") and at(0.6):   # tid:bid: stand at that button's console (in front of its face) and press it
			var tb := a.substr(7).split(":")
			var e: Dictionary = casino.btn.all.get(tb[0] + "|" + tb[1], {})
			if not e.is_empty():
				var up: Vector3 = (e.root as Node3D).global_basis.y * Vector3(1, 0, 1)
				var b: Vector3 = casino.btn.pos_of(tb[0] + "|" + tb[1])
				mode.respawn(me, Vector3(b.x, L.C.y + 1.0, b.z) + up.normalized() * 0.55)
				m["play_face"] = -up.normalized()
		elif a.begins_with("--play=") and at(1.2):
			var tb := a.substr(7).split(":")
			m["play"] = casino.btn.use(1, tb[0], tb[1])
		elif a.begins_with("--press="):   # machine buttons, through the server path: tid:bid,tid:bid... one every 0.2 s from 1 s
			var lst := a.substr(8).split(",")
			for k in lst.size():
				if at(1.0 + k * 0.2):
					var tb := lst[k].split(":")
					m["press_" + str(k)] = casino.btn.use(1, tb[0], tb[1])
		elif a.begins_with("--door-at=") and at(float(a.substr(10)) - 0.5):   # stand at the cellar doors (a new day: the daily stack)...
			mode.respawn(me, mode.casino_area.door_spot())
			me.facing = Vector3(0, 0, -1)   # (facing the doors' handle)
			casino.wallet(1).chips_day = ""
		elif a.begins_with("--door-at=") and at(0.4):
			casino.wallet(1).chips = 300   # (a new day, 300 left from yesterday: Earl tops it up to 1,000 as you come in)
		elif a == "--cigar" and at(0.6):   # a lit cigar in your mouth (casino/cigars.gd)
			m["cigar"] = casino.tables.cigar.buy(1)
		elif a.begins_with("--race-at=") and at(float(a.substr(10))):   # the Snail Derby's bell now (the race starts)
			casino.tables.derby.timer = 0.01
		elif a.begins_with("--snaps="):   # --snaps=/abs/prefix:t1,t2,...: save the screen at each time (one run, several frames)
			var pre := a.substr(8).get_slice(":", 0)
			for ts in a.substr(8).get_slice(":", 1).split(","):
				if at(float(ts)) and not Net.dedicated:
					get_viewport().get_texture().get_image().save_png("%s_%s.png" % [pre, ts])
		elif a.begins_with("--door-at=") and at(float(a.substr(10))):
			m["door"] = mode.buttons.press(1, "casino_door", "enter")   # ...and go down (the handle): what shows on the screen as you arrive
		elif a.begins_with("--poker-demo="):   # a staged hand at the poker table (casino/poker_lab.gd demo())
			if _pkr == null:
				_pkr = load("res://scripts/lobby/casino/poker_lab.gd").new(self)
			_pkr.demo(a.substr(13))
		elif a.begins_with("--aim=") and t > 1.2 + 0.2 * _n_press(args) and game.rig != null:   # look at x,y,z (casino space): the crosshair
			var v := a.substr(6).split(",")
			var cam: Camera3D = get_viewport().get_camera_3d()
			if cam != null:
				var f := (L.at(Vector3(float(v[0]), float(v[1]), float(v[2]))) - cam.global_position).normalized()
				game.rig.yaw = atan2(-f.x, -f.z)
				game.rig.pitch = rad_to_deg(asin(f.y))
	if at(0.3):
		mode.respawn(me, L.at(where))
		var w: Dictionary = casino.wallet(1)
		w.chips = 1000
	if Array(args).any(func(x): return str(x).begins_with("--door-at=")) and t > 0.3:
		return   # (walking in by the doors: no standing spot, no facing)
	if t > 0.3 and m.has("play_face"):
		me.facing = m.play_face
	elif t > 0.3:
		me.facing = (L.at(face) - me.global_position) * Vector3(1, 0, 1)
		me.facing = me.facing.normalized() if me.facing.length() > 0.1 else Vector3(0, 0, -1)
		if bz >= 0.0 and casino.bar != null:
			casino.bar.buzz[1] = bz
			casino.bar.nohic[1] = 99.0


func _n_press(args: PackedStringArray) -> int:
	for a in args:
		if a.begins_with("--press="):
			return a.substr(8).split(",").size()
	return 0


func at(sec: float) -> bool:
	return _prev < sec and t >= sec


func _report(ok: bool) -> void:
	m["ok"] = ok
	for k in m.keys():
		if m[k] is float:
			m[k] = snappedf(m[k], 0.01)
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	Net.lab = "done"
	game.get_tree().quit()


func press(b: int) -> void:
	game.inputs[1] = {"m": Vector2.ZERO, "b": b}


# ------------------------------------------------------------------ casino_wallet

func _casino_wallet() -> void:
	if not at(0.5):
		return
	var e: Dictionary = Net._wallets.get(1, {})
	if e.is_empty():
		m["no_wallet"] = true
		_report(false)
		return
	var w: Dictionary = casino.wallet(1)
	var day := Chips.day_id(Time.get_unix_time_from_system())
	var ok := true
	# Daily top-up: only after a finished match, to 1,000, once a day, never lowering a big stack.
	w.chips = 0
	w.chips_day = ""
	w.earned = 0
	m["fresh_topup"] = Chips.top_up(w, day)
	w.earned = 10
	m["topup"] = Chips.top_up(w, day)
	m["topup_again"] = Chips.top_up(w, day)
	m["after_topup"] = int(w.chips)
	w.chips = 5000
	w.chips_day = "1999-01-01"
	m["big_topup"] = Chips.top_up(w, day)
	m["big_after"] = int(w.chips)
	ok = ok and m.fresh_topup == 0 and m.topup == 1000 and m.topup_again == 0 and m.after_topup == 1000 and m.big_topup == 0 and m.big_after == 5000
	# Pity stack: bust = 100, then not again for 10 minutes.
	var now := int(Time.get_unix_time_from_system())
	w.chips = 3
	w.pity_t = 0
	m["pity"] = Chips.pity(w, now)
	w.chips = 0
	m["pity_again"] = Chips.pity(w, now + 30)
	m["pity_later"] = Chips.pity(w, now + 601)
	w.chips = 500
	m["pity_rich"] = Chips.pity(w, now + 5000)
	ok = ok and m.pity == 100 and m.pity_again == 0 and m.pity_later == 100 and m.pity_rich == 0
	# Bets: out of the balance into escrow; everything illegal is refused.
	var lt := LabTable.new()
	lt.casino = casino
	lt.mode = mode
	lt.game = game
	casino.add_child(lt)
	casino.tables["lab"] = lt
	w.chips = 50
	var r: Array = []
	r.append(casino.try_bet(1, "lab", "red", 25))
	r.append(casino.try_bet(1, "lab", "red", 25))
	r.append(casino.try_bet(1, "lab", "red", 25))   # balance
	m["bets"] = r
	m["after_bets"] = int(w.chips)
	m["escrow"] = casino.held_on("lab", 1)
	ok = ok and r == ["", "", "balance"] and m.after_bets == 0 and m.escrow == 50
	w.chips = 500
	casino._rate.clear()
	var rej := {}
	rej["odd"] = casino.try_bet(1, "lab", "red", 30)
	rej["negative"] = casino.try_bet(1, "lab", "red", -25)
	rej["kind"] = casino.try_bet(1, "lab", "blue", 25)
	rej["table"] = casino.try_bet(1, "nope", "red", 25)
	lt.open = false
	rej["window"] = casino.try_bet(1, "lab", "red", 25)
	lt.open = true
	lt.near = false
	rej["range"] = casino.try_bet(1, "lab", "red", 25)
	lt.near = true
	casino._rate.clear()
	rej["limit"] = casino.try_bet(1, "lab", "red", 25) + casino.try_bet(1, "lab", "red", 25) + "|" + casino.try_bet(1, "lab", "red", 25)
	casino._rate.clear()
	var n_ok := 0
	var last := ""
	for i in 12:
		casino.escrow.erase("lab")
		last = casino.try_bet(1, "lab", "red", 10)
		if last == "":
			n_ok += 1
	rej["rate"] = "%d ok then %s" % [n_ok, last]
	m["rejected"] = rej
	ok = ok and rej.odd == "amount" and rej.negative == "amount" and rej.kind == "kind" and rej.table == "table" \
		and rej.window == "closed" and rej.range == "range" and rej.limit == "|limit" and n_ok == 8 and last == "rate"
	# Teardown refunds escrow, and the refund reaches the wallet file.
	casino.escrow.erase("lab")
	w.chips = 200
	casino._rate.clear()
	casino.try_bet(1, "lab", "red", 25)
	casino.try_bet(1, "lab", "red", 25)
	m["before_refund"] = int(w.chips)
	casino.teardown()
	var file := Net.Wallet.load_wallet(e.key)
	m["after_refund"] = int(w.chips)
	m["file_chips"] = int(file.chips)
	ok = ok and m.before_refund == 150 and m.after_refund == 200 and m.file_chips == 200 and casino.held_on("lab", 1) == 0
	# A settle: a 25 bet that pays 3x
	casino.try_bet(1, "lab", "red", 25)
	casino.settle("lab", 1, 25, 75)
	m["after_win"] = int(casino.wallet(1).chips)
	ok = ok and m.after_win == 250
	# The signed backup brings chips back; an edited one is ignored.
	var W = Net.Wallet
	DirAccess.remove_absolute(W.dir() + e.key + ".json")
	Net._wallets.erase(1)
	Net._wallet_open(1, W.local_token(), W.my_copies())
	m["restored_chips"] = int(Net._wallets[1].w.get("chips", -1))
	var copies: Dictionary = W.my_copies()
	var c: Dictionary = copies[W.server_id()].duplicate()
	c["data"] = str(c.data).replace('"chips":250', '"chips":999999')
	copies[W.server_id()] = c
	DirAccess.remove_absolute(W.dir() + e.key + ".json")
	Net._wallets.erase(1)
	Net._wallet_open(1, W.local_token(), copies)
	m["tampered_chips"] = int(Net._wallets[1].w.get("chips", -1))
	m["tamper_edited"] = str(c.data).contains("999999")
	ok = ok and m.restored_chips == 250 and m.tampered_chips == 0 and m.tamper_edited
	# Nightly payout: right people, right amounts, once; a solo night pays nothing.
	for k in ["zzlabA", "zzlabB", "zzlabC"]:
		DirAccess.remove_absolute(W.dir() + k + ".json")
	casino.night = {"night": "2000-01-01", "rows": {
		"zzlabA": {"name": "A", "stack": 3000, "lost": 100, "won": 0, "best": 900, "drinks": 1, "played": true},
		"zzlabB": {"name": "B", "stack": 2000, "lost": 900, "won": 0, "best": 0, "drinks": 0, "played": true},
		"zzlabC": {"name": "C", "stack": 100, "lost": 50, "won": 0, "best": 0, "drinks": 5, "played": true},
		"zzlabD": {"name": "D", "stack": 99999, "lost": 0, "won": 0, "best": 0, "drinks": 0, "played": false}}}
	var paid: Array = casino._check_night(day)
	m["paid"] = paid
	m["coins"] = [int(W.load_wallet("zzlabA").coins), int(W.load_wallet("zzlabB").coins), int(W.load_wallet("zzlabC").coins)]
	var again: Array = casino._check_night(day)
	m["paid_again"] = again.size()
	m["solo"] = Chips.night_payout({"rows": {"x": {"name": "x", "stack": 5000, "lost": 0, "drinks": 9, "played": true}}}).size()
	var total := 0
	for row in paid:
		total += int(row[1])
	m["total_paid"] = total
	var s: int = W.START_COINS
	ok = ok and m.coins == [s + 40, s + 25 + 20, s + 15 + 15] and m.paid_again == 0 and m.solo == 0 and total <= 115
	for k in ["zzlabA", "zzlabB", "zzlabC"]:
		DirAccess.remove_absolute(W.dir() + k + ".json")
	# Someone disconnects with chips on a table: they're refunded into their wallet file
	var lw: Dictionary = W._from({})
	lw.chips = 100
	Net._wallets[777] = {"key": "zzlabLeaver", "w": lw}
	casino.wallet(777)
	casino.escrow["lab"] = {777: 40}
	Net._wallets.erase(777)
	casino._refund_leavers()
	m["leaver_refund"] = int(W.load_wallet("zzlabLeaver").chips)
	DirAccess.remove_absolute(W.dir() + "zzlabLeaver.json")
	ok = ok and m.leaver_refund == 140
	_report(ok)


# ------------------------------------------------------------------ casino_cashier

## The cashier window (casino/cashier.gd): buy chips with Smuckbucks (10:1, 500 a day), cash out chips above
## the 1,000 floor (20:1, 100 a day); refusals change nothing; the wallet file and signed copy carry the
## day counters; the real counter (its BUY $10 button, then CONFIRM, pressed through the server path) buys;
## a backup restore brings it all back.
func _cw_snap(w: Dictionary) -> Array:
	return [int(w.coins), int(w.chips), int(w.get("chips_bought", 0)), str(w.get("chips_bought_day", "")), int(w.get("chips_cashed", 0)), str(w.get("chips_cashed_day", "")), int(w.rev)]


func _casino_cashier() -> void:
	var cs = casino.tables.get("cashier")
	var W = Net.Wallet
	if at(0.3):
		mode.respawn(me, cs.spot() + Vector3(0, 1.0, 0))
	elif at(0.5):
		var e: Dictionary = Net._wallets.get(1, {})
		if e.is_empty() or cs == null:
			m["no_wallet"] = true
			_report(false)
			return
		var w: Dictionary = casino.wallet(1)
		var day: String = Chips.day_id(Time.get_unix_time_from_system())
		var ok := true
		w.coins = 1000
		w.chips = 0
		w.chips_bought = 0
		w.chips_bought_day = ""
		w.chips_cashed = 0
		w.chips_cashed_day = ""
		# Buy 50 Smuckbucks: 500 chips, 50 coins gone, saved and signed.
		m["buy50"] = cs.try_buy(1, 50)
		m["after50"] = [int(w.coins), int(w.chips)]
		var file: Dictionary = W.load_wallet(e.key)
		m["file50"] = [int(file.coins), int(file.chips), int(file.chips_bought), str(file.chips_bought_day) == day]
		var back: Dictionary = W.check_copy(W.signed_copy(e.key, w), e.key)
		m["signed50"] = [int(back.get("chips_bought", -1)), str(back.get("chips_bought_day", "")) == day]
		var cp: Dictionary = W.signed_copy(e.key, w)
		cp["data"] = str(cp.data).replace('"chips_bought":50', '"chips_bought":0')
		m["tampered"] = W.check_copy(cp, e.key).is_empty() and str(cp.data).contains('"chips_bought":0')
		ok = ok and m.buy50 == "" and m.after50 == [950, 500] and m.file50 == [950, 500, 50, true] and m.signed50 == [50, true] and m.tampered
		# The daily cap: 50 + 4 x 100 = 450; another 100 is refused and changes nothing; 50 fills it to 500.
		var r: Array = []
		for i in 4:
			cs._last.clear()
			r.append(cs.try_buy(1, 100))
		cs._last.clear()
		var snap: Array = _cw_snap(w)
		var rev_file := int(W.load_wallet(e.key).rev)
		r.append(cs.try_buy(1, 100))
		m["cap_unchanged"] = _cw_snap(w) == snap and int(W.load_wallet(e.key).rev) == rev_file
		cs._last.clear()
		r.append(cs.try_buy(1, 50))
		cs._last.clear()
		r.append(cs.try_buy(1, 10))
		m["cap"] = r
		m["after_cap"] = [int(w.coins), int(w.chips), int(w.chips_bought)]
		ok = ok and r == ["", "", "", "", "cap", "", "cap"] and m.cap_unchanged and m.after_cap == [500, 5000, 500]
		# Too few coins (a new day, so the cap is fresh): refused, nothing changes; a cheaper one works.
		w.chips_bought_day = "1999-01-01"
		w.coins = 20
		cs._last.clear()
		snap = _cw_snap(w)
		m["poor"] = cs.try_buy(1, 25)
		m["poor_unchanged"] = _cw_snap(w) == snap
		cs._last.clear()
		m["poor10"] = cs.try_buy(1, 10)
		m["after_poor"] = [int(w.coins), int(w.chips), int(w.chips_bought)]
		ok = ok and m.poor == "coins" and m.poor_unchanged and m.poor10 == "" and m.after_poor == [10, 5100, 10]
		# Junk: odd amounts, unknown kinds, no wallet (bots), too fast.
		cs._last.clear()
		var junk := {"odd": cs.try_buy(1, 7), "neg": cs.try_buy(1, -50), "zero": cs.try_buy(1, 0), "kind": cs.exchange(1, "gift", 10),
			"odd_out": cs.try_cash_out(1, 7), "nowallet": cs.try_buy(4242, 10)}
		w.coins = 500
		cs._last.clear()
		junk["first"] = cs.try_buy(1, 10)
		junk["rate"] = cs.try_buy(1, 10)
		m["junk"] = junk
		ok = ok and junk.odd == "amount" and junk.neg == "amount" and junk.zero == "amount" and junk.kind == "amount" \
			and junk.odd_out == "amount" and junk.nowallet == "wallet" and junk.first == "" and junk.rate == "rate"
		# Cashing out: the free 1,000 can't go; above it goes at 20:1; the daily cap holds.
		w.coins = 100
		w.chips = 1000
		cs._last.clear()
		snap = _cw_snap(w)
		m["out_floor"] = cs.try_cash_out(1, 5)
		m["floor_unchanged"] = _cw_snap(w) == snap
		w.chips = 1100
		cs._last.clear()
		m["out5"] = cs.try_cash_out(1, 5)
		m["after_out5"] = [int(w.coins), int(w.chips)]
		cs._last.clear()
		m["out5_again"] = cs.try_cash_out(1, 5)
		ok = ok and m.out_floor == "chips" and m.floor_unchanged and m.out5 == "" and m.after_out5 == [105, 1000] and m.out5_again == "chips"
		w.chips = 5000
		var ro: Array = []
		for a in [50, 25, 10, 10]:
			cs._last.clear()
			ro.append(cs.try_cash_out(1, a))
		cs._last.clear()
		snap = _cw_snap(w)
		ro.append(cs.try_cash_out(1, 5))
		m["out_cap_unchanged"] = _cw_snap(w) == snap
		m["out_cap"] = ro
		m["after_out"] = [int(w.coins), int(w.chips), int(w.chips_cashed)]
		ok = ok and ro == ["", "", "", "", "cap"] and m.out_cap_unchanged and m.after_out == [105 + 95, 5000 - 95 * 20, 100]
		file = W.load_wallet(e.key)
		back = W.check_copy(W.signed_copy(e.key, w), e.key)
		m["out_file"] = [int(file.coins), int(file.chips), int(file.chips_cashed), str(file.chips_cashed_day) == day]
		m["out_signed"] = [int(back.get("chips_cashed", -1)), str(back.get("chips_cashed_day", "")) == day]
		ok = ok and m.out_file == [200, 3100, 100, true] and m.out_signed == [100, true]
		m["direct_ok"] = ok
		# Ready for the real window: a fresh buying day, 200 coins.
		w.chips_bought_day = ""
		w.chips_bought = 0
		w.coins = 200
		cs._last.clear()
		m["_before"] = [int(w.coins), int(w.chips)]
	elif at(0.85):
		m["confirm_first"] = bp("cashier", "confirm")   # nothing picked yet: CONFIRM isn't enabled
		m["picked"] = bp("cashier", "buy10")            # the counter's BUY $10 button
	elif at(1.1):
		var w: Dictionary = casino.wallet(1)
		m["seated"] = int(cs.sel.get(1, -1)) == 0
		m["armed_nothing_spent"] = [int(w.coins), int(w.chips)] == m._before
	elif at(1.6):
		m["confirmed"] = bp("cashier", "confirm")       # CONFIRM: buy it
	elif at(1.9):
		var w: Dictionary = casino.wallet(1)
		m["window_buy"] = [int(w.coins) - int(m._before[0]), int(w.chips) - int(m._before[1])]
		m["backup_has_it"] = str(W.my_copies().get(W.server_id(), {}).get("data", "")).contains('"chips_bought":10')
		m["armed"] = not cs.sel.has(1)   # (the pick is used up)
	elif at(2.05):
		bp("cashier", "out5")   # another pick
	elif at(2.15):
		m["moved_sel"] = int(cs.sel.get(1, -1)) == 4
		mode.respawn(me, L.at(Vector3(-8.0, 1.0, -3.0)))   # walk away
	elif at(2.5):
		m["stood"] = not cs.sel.has(1)
		# The server loses the wallet file: the signed backup brings it back, day counters and all.
		var e: Dictionary = Net._wallets[1]
		var want: Array = _cw_snap(e.w).slice(0, 6)
		DirAccess.remove_absolute(W.dir() + e.key + ".json")
		Net._wallets.erase(1)
		Net._wallet_open(1, W.local_token(), W.my_copies())
		m["restored"] = _cw_snap(Net._wallets[1].w).slice(0, 6) == want
		m.erase("_before")
		_report(m.direct_ok and m.confirm_first == "disabled" and m.picked == "" and m.confirmed == "" and m.seated and m.armed and m.armed_nothing_spent and m.window_buy == [-10, 100] and m.backup_has_it \
			and m.moved_sel and m.stood and m.restored)


# ------------------------------------------------------------------ casino_door

func _casino_door() -> void:
	# (2026-12-05: the casino is its own area: the doors are a handle you aim at and click, casino_area.gd.
	# These presses go through the world buttons' server path: reach, line of sight, enabled.)
	var B = mode.buttons
	if at(0.3):
		mode.respawn(me, mode.casino_area.door_spot())
	elif at(0.8):
		m["press_in"] = B.press(1, "casino_door", "enter")
	elif at(1.5):
		m["went_in"] = L.inside(me.global_position)
		m["at"] = me.global_position.distance_to(L.at(L.ARRIVE)) < 1.5
		mode.respawn(me, mode.casino_area.exit_spot())
	elif at(2.0):
		m["press_out"] = B.press(1, "casino_door", "exit")
	elif at(2.7):
		m["came_out"] = not L.inside(me.global_position) and me.global_position.distance_to(L.OUTSIDE) < 2.5
		casino.banned[1] = 60.0
		mode.respawn(me, mode.casino_area.door_spot())
	elif at(3.0):
		m["press_banned"] = B.press(1, "casino_door", "enter")
	elif at(3.8):
		m["banned_stays_out"] = not L.inside(me.global_position)
		casino.banned.erase(1)
		# walk up the ramp from the foot of the stairs to the landing
		mode.respawn(me, L.at(Vector3(0, 1.0, L.RAMP_Z0 - 0.6)))
		me.facing = Vector3(0, 0, 1)
	elif t > 3.9 and t < 7.0:
		game.inputs[1] = {"m": Vector2(0, 1), "b": 0}
	elif at(7.1):
		m["ramp_y"] = me.global_position.y - L.C.y
		_report(m.press_in == "" and m.went_in and m.at and m.press_out == "" and m.came_out and m.press_banned == "disabled" \
			and m.banned_stays_out and m.ramp_y > L.LANDING_Y)


# ------------------------------------------------------------------ drunk

## A drink in the host's hands (drink index i of Bar.DRINKS), served the way Earl serves it.
func _mug(i: int):
	var bar = casino.bar
	var d: Dictionary = bar.DRINKS[i]
	var e = casino.spawn_prop(me.global_position + Vector3(0, 0.3, -0.9), bar._mug_data(d))
	bar.mugs[e.eid] = {"d": i, "sips": bar.SIPS, "b": float(d.buzz) / bar.SIPS, "by": 1, "idle": 0.0, "slide": null, "wild": false, "dir": 1.0}
	me._grab(e)
	return e


func _drink_all(i: int) -> void:
	var e = _mug(i)
	for k in 3:
		casino.bar.sip(me, e)
	me._release()
	casino.bar._drop_mug(e.eid)


func _voice_now(pid: int) -> String:
	var v = game.get_node_or_null("Voice")
	if v == null:
		return "?"
	v._fx_poll()
	var e = v._fx_sent.get(pid)
	return str(e[0]) if e != null else ""


func _drunk() -> void:
	var bar = casino.bar
	if at(0.3):
		var w: Dictionary = casino.wallet(1)
		w.chips = 5000
		w.earned = 10
		mode.respawn(me, bar.drink_spot(0) + Vector3(0, 1.0, 0))
		me.facing = Vector3(1, 0, 0)
		_y = game.spawn("player", L.at(Vector3(L.PATRON_X - 2.0, 1.0, 2.0)), {"peer": 902, "name": "Dummy", "color": Color.GRAY})
	elif at(0.6):
		m["order_press"] = bp("bar", "d0")   # order a SUDS: its button on the drink rail
	elif at(0.7):
		m["chips_after_order"] = casino.chips_of(1)
	elif at(3.0):
		# Earl slid it down the counter: it stopped near the host
		var best = null
		for id in bar.mugs:
			best = casino.alive(id)
		m["served"] = bar.st.served
		m["mug_near"] = best != null and absf(best.global_position.z - me.global_position.z) < 1.5 and best.global_position.y > L.BAR_H - 0.2
		if best != null:
			me._grab(best)
			_x = best
	elif (t > 3.2 and t < 3.25) or (t > 3.4 and t < 3.45) or (t > 3.6 and t < 3.65):
		press(8)   # three sips
	elif at(3.8):
		m["buzz_one_mug"] = bar.buzz_of(1)
		m["mug_empty"] = _x != null and int(bar.mugs.get(_x.eid, {}).get("sips", -1)) == 0
		me._release()
		# Levels at the right buzz, with the right voice and mods
		var lv := []
		var vf := []
		var mods_ok := true
		for b in [10.0, 19.0, 20.0, 44.0, 45.0, 70.0, 89.0]:
			bar.buzz[1] = b
			bar._tick_player(me, 0.0)
			lv.append(bar.level_of(1))
			vf.append(_voice_now(1))
			mods_ok = mods_ok and me.mods == bar.MODS[bar.level_of(1)]
		m["levels"] = lv
		m["voices"] = vf
		m["mods_ok"] = mods_ok
		m["mods_wasted"] = me.mods
		bar.buzz[1] = 50.0
		_y.global_position = me.global_position + Vector3(-1, 0, 0)
	elif at(9.8):
		m["decay_6s"] = 50.0 - bar.buzz_of(1)   # expect 1.5
		bar.buzz[1] = 50.0
		_drink_all(7)   # water: -20 over 10 s
	elif at(19.9):
		m["water_10s"] = 50.0 - bar.buzz_of(1)   # expect 20 + 2.5
		m["water_cures"] = bar.nohic.has(1)
		bar.buzz[1] = 70.0
		_drink_all(8)   # coffee: -40 over 15 s, jitters
		m["coffee_voice"] = _voice_now(1)
	elif at(35.0):
		m["coffee_15s"] = 70.0 - bar.buzz_of(1)   # expect 40 + 3.75
		# Screen effects: Off draws nothing, Full draws
		bar.buzz[1] = 60.0
		casino.vision._set_t = 999.0
		casino.vision.setting = "full"
	elif at(37.0):
		m["full_draws"] = casino.vision.drawn
		m["full_roll"] = absf(game.rig.extra_roll) <= deg_to_rad(casino.vision.MAX_ROLL) and absf(game.rig.extra_fov) <= casino.vision.MAX_FOV \
			and casino.vision.MAX_ROLL <= 4.0 and casino.vision.MAX_FOV <= 3.0
		casino.vision.setting = "off"
	elif at(37.5):
		m["off_draws"] = casino.vision.drawn
		m["off_roll"] = game.rig.extra_roll == 0.0 and game.rig.extra_fov == 0.0
		casino.vision.setting = "full"
		# Legless: pass out for 8 s, wake at 60, cut off
		bar.buzz[1] = 88.0
		_drink_all(0)
		bar._tick_player(me, 0.0)
		m["asleep"] = bar.asleep.has(1)
	elif at(38.0):
		m["knocked"] = me.knocked
		m["asleep_voice"] = _voice_now(1)
	elif at(46.5):
		m["awake"] = not bar.asleep.has(1)
		m["wake_buzz"] = bar.buzz_of(1)
		m["cut"] = bar.cut.has(1)
		m["refused"] = bar.order(1, 0)
		m["water_ok"] = bar.order(1, 7)
		# Wasted host + tipsy dummy, then a match loads: buzz gone, only the host hiccups there
		bar.cut.clear()
		bar.buzz[1] = 75.0
		bar.buzz[902] = 25.0
		bar.nohic.clear()
		var ok: bool = m.chips_after_order == 4990 and m.served >= 1 and m.mug_near and absf(m.buzz_one_mug - 18.0) < 0.4 and m.mug_empty \
			and m.levels == [0, 0, 1, 1, 2, 3, 3] and m.voices == ["", "", "tipsy", "tipsy", "drunk", "wasted", "wasted"] and m.mods_ok \
			and absf(m.decay_6s - 1.5) < 0.3 and absf(m.water_10s - 22.5) < 0.8 and m.water_cures and m.coffee_voice == "panic" \
			and absf(m.coffee_15s - 43.75) < 1.0 and m.full_draws and m.full_roll and not m.off_draws and m.off_roll \
			and m.asleep and m.knocked > 7.0 and m.asleep_voice == "" and m.awake and absf(m.wake_buzz - 60.0) < 1.0 and m.cut \
			and m.refused == "cut" and m.water_ok == ""
		m["ok"] = ok
		for k in m.keys():
			if m[k] is float:
				m[k] = snappedf(m[k], 0.01)
		print("LAB drunk %s" % JSON.stringify(m))
		game.request_mode("tug")   # the Hangover node reports "LAB drunk_hangover" and quits


# ------------------------------------------------------------------ casino_odds (maths only, fast)

func _casino_odds() -> void:
	if not at(0.3):
		return
	var S = casino.tables.slots
	var sr: Dictionary = S.lab_rtp(200000)   # (--lab=casino_slots checks the slots in detail)
	m["slots_rtp"] = sr.rtp
	m["slots_hit"] = sr.hit
	var jps: int = sr.jackpots
	var B = casino.bar
	B._rng.seed = 777
	var sc := 0
	for i in 50000:
		sc += B.scratch_sim()
	m["scratch_rtp"] = float(sc) / (50000.0 * int(B.DRINKS[B.SCRATCH].price))
	var R = casino.tables.roulette
	R._rng.seed = 4242
	var counts := []
	counts.resize(R.N)
	counts.fill(0)
	var n := 19000
	for i in n:
		counts[R.pick_pocket()] += 1
	var chi := 0.0
	for c in counts:
		chi += pow(float(c) - n / 19.0, 2) / (n / 19.0)
	m["roulette_chi2"] = chi   # 18 degrees of freedom: < 42.3 at p = 0.001
	var ev_num := 0.0
	var ev_red := 0.0
	for p in R.N:
		ev_num += R.payout("n7", p, 1) / 19.0
		ev_red += R.payout("red", p, 1) / 19.0
	m["roulette_rtp"] = [ev_num, ev_red]
	var ok: bool = bool(sr.ok) and absf(m.scratch_rtp - 0.90) < 0.015 and chi < 42.3 \
		and absf(ev_num - 18.0 / 19.0) < 0.001 and absf(ev_red - 18.0 / 19.0) < 0.001 and jps > 0
	if casino.tables.has("spin"):
		var W = casino.tables.spin
		var got: Dictionary = W.lab_weights(200)
		m["spin_segments"] = got
		ok = ok and bool(got.get("ok", false))
		# Every pad returns a little under break-even; spins are short but can't be aimed
		var rtp := {}
		for i in W.SEGS.size():
			rtp[W.SEGS[i][0]] = snappedf(float(W.SEGS[i][2]) * W.win_of(i, 1) / W.slots(), 0.001)
			ok = ok and float(rtp[W.SEGS[i][0]]) >= 0.93 and float(rtp[W.SEGS[i][0]]) < 0.98
		m["spin_rtp"] = rtp
		var lo: float = W.SPEED_MIN
		var hi: float = W.SPEED_MAX
		m["spin_seconds"] = [snappedf(lo / W.FRICTION, 0.01), snappedf(hi / W.FRICTION, 0.01)]
		m["spin_turns"] = [snappedf(lo * lo / (2.0 * W.FRICTION) / TAU, 0.01), snappedf(hi * hi / (2.0 * W.FRICTION) / TAU, 0.01)]
		var spread: float = (hi * hi - lo * lo) / (2.0 * W.FRICTION)   # how far the random speed moves the stop
		m["spin_spread_turns"] = snappedf(spread / TAU, 0.01)
		ok = ok and lo / W.FRICTION >= 3.5 and hi / W.FRICTION <= 5.5 and spread > 1.5 * TAU
	if casino.tables.has("pachinko"):
		var P = casino.tables.pachinko
		var r: Dictionary = P.lab_rtp(20000)
		m["pachinko"] = r
		ok = ok and bool(r.get("ok", false))
	_report(ok)


# ------------------------------------------------------------------ casino_slots (the slot machines: maths + a real session)
## 400k simulated spins at a mix of bets (with the progressive pot) land in the RTP / hit-rate band, and the
## exact paytable return matches; then the host plays 12 real spins on machine 3 with its buttons (pressed by id
## through the server path: keypad 2 5 = a 25 bet, SPIN and the lever both spin, C 5 0 = 50): every spin settles
## right, lands in 1.4-2.5 s and costs one small RPC; the camera frames the machine after the first press, and
## walking away frees the machine and gives the camera back.

var _sl := {}


## A machine button press for the host, through the server path (the per-player rate limit is reset first:
## labs press faster than people; casino_buttons checks the limit itself).
func bp(tid: String, bid: String) -> String:
	casino.btn._rate.clear()
	return casino.btn.use(1, tid, bid)


func _casino_slots() -> void:
	var S = casino.tables.slots
	if at(0.3):
		m["math"] = S.lab_rtp(400000)
		casino.wallet(1).chips = 5000
		mode.respawn(me, L.stool_pos(2) + Vector3(0.15, 1.0, 0))
		casino.count_bytes = true
		_sl = {"n": 0, "next": 0.8, "start": 0.0, "chips": 0, "bet": 0, "bad": 0, "cycles": [], "state": "idle", "bets": [], "errs": []}
		return
	if t < 0.5 or _sl.is_empty():
		return
	var M: Dictionary = S.machines[2]
	match str(_sl.state):
		"pressed":
			if M.spin:
				_sl.state = "spin"
				_sl.n = int(_sl.n) + 1
				_sl.bets.append(int(M.bet))
				if casino.chips_of(1) != int(_sl.chips) - int(_sl.bet):
					_sl.bad = int(_sl.bad) + 1
			elif t - float(_sl.start) > 0.2:
				m["no_spin_at"] = _sl.n
				m["errs"] = _sl.errs
				_report(false)
		"spin":
			if not M.spin:
				_sl.state = "idle"
				_sl.cycles.append(snappedf(t - float(_sl.start), 0.01))
				var k: int = S.pays(M.syms)
				if k >= 0 and casino.chips_of(1) != int(_sl.chips) - int(_sl.bet) + int(_sl.bet) * k:
					_sl.bad = int(_sl.bad) + 1
				_sl.next = t + 0.4
		"idle":
			if int(_sl.n) == 1 and game.rig != null and not _sl.has("zoom"):
				_sl.zoom = game.rig.override_xf != null and casino.cam_by == "slots" and game.rig.override_look   # (the host draws too)
				_sl.owner = int(M.pid) == 1
			if int(_sl.n) >= 12:
				_sl.state = "walk"
				_sl.off = t
			elif t >= float(_sl.next):
				if int(_sl.n) == 0 and not _sl.has("typed"):
					_sl.typed = true
					for b in ["m2.k2", "m2.k5"]:
						_sl.errs.append(bp("slots", b))
					m["typed_25"] = S.kps[2].value(1)
				if int(_sl.n) == 4 and not _sl.has("raised"):
					_sl.raised = true
					for b in ["m2.kC", "m2.k5", "m2.k0"]:
						_sl.errs.append(bp("slots", b))
					m["typed_50"] = S.kps[2].value(1)
				_sl.chips = casino.chips_of(1)
				_sl.bet = S.kps[2].value(1)
				_sl.start = t
				_sl.state = "pressed"
				_sl.errs.append(bp("slots", "m2.lever" if int(_sl.n) % 2 == 1 else "m2.spin"))
		"walk":
			game.inputs[1] = {"m": Vector2(1, 0), "b": 0}   # walk away from the machine (east)
			if t > float(_sl.off) + 1.6:
				var cyc: Array = _sl.cycles
				var spin_b := int(casino.by_method.get("slots._c_spin", 0))
				m["spins"] = _sl.n
				m["bets"] = _sl.bets
				m["cycles_s"] = cyc
				m["settle_errors"] = _sl.bad
				m["bytes_per_spin"] = spin_b / maxi(1, int(_sl.n))
				m["zoomed"] = _sl.get("zoom", false)
				m["owned"] = _sl.get("owner", false)
				m["walk_leaves"] = int(M.pid) == 0 and not me.freeze
				m["zoom_cleared"] = game.rig == null or (game.rig.override_xf == null and not game.rig.override_look)
				m["press_errors"] = _sl.errs.filter(func(e): return e != "")
				var ok: bool = bool(m.math.ok) and int(_sl.n) == 12 and int(_sl.bad) == 0 and _sl.bets.has(50) and _sl.bets[0] == 25
				ok = ok and cyc.min() >= 1.4 and cyc.max() <= 2.5 and int(m.bytes_per_spin) < 64 and m.owned and m.typed_25 == 25 \
					and m.typed_50 == 50 and m.walk_leaves and m.zoom_cleared and (game.rig == null or m.zoomed) and m.press_errors.is_empty()
				_report(ok)


# ------------------------------------------------------------------ casino_tables (slots, roulette, prizes for real)

func _casino_tables() -> void:
	var S = casino.tables.get("slots")
	var R = casino.tables.get("roulette")
	var w: Dictionary = casino.wallet(1)
	if at(0.3):
		w.chips = 2000
		w.earned = 10
		mode.respawn(me, L.stool_pos(0) + Vector3(0.15, 1.0, 0))
		_y = game.spawn("player", L.stool_pos(1) + Vector3(0.5, 1.0, 0), {"peer": 902, "name": "Dummy", "color": Color.GRAY})
	elif at(0.62):
		m["spin_press"] = bp("slots", "m0.spin")   # its SPIN button spins (and takes the machine)
	elif at(0.7):
		m["claimed"] = int(S.machines[0].pid) == 1
	elif at(0.82):
		m["second_pull"] = bp("slots", "m0.lever")   # a second pull while it spins does nothing
	elif at(0.9):
		m["spinning"] = S.machines[0].spin
		m["after_pull"] = casino.chips_of(1)
		_y.global_position = L.stool_pos(0) + Vector3(0.6, 1.0, -0.55)
		_y.facing = Vector3(0, 0, -1)
	elif t > 1.0 and t < 1.02:
		game.inputs[902] = {"m": Vector2.ZERO, "b": 4}   # the dummy slaps the machine: nothing happens
	elif at(1.1):
		game.inputs[902] = {"m": Vector2.ZERO, "b": 0}
		m["bumped"] = S.st.bumps
		_x = S.machines[0].syms.duplicate()
	elif at(3.3):
		m["resolved"] = not S.machines[0].spin
		m["pays_right"] = casino.chips_of(1) == 1975 + 25 * S.pays(_x) if S.pays(_x) >= 0 else true
		w.chips = 2000
	elif at(3.42):
		bp("slots", "m0.lever")
	elif at(3.5):
		S.machines[0].syms = ["TOILET", "TOILET", "TOILET"]
		S.jackpot = 10000
		_y.global_position = L.at(Vector3(8, 1.0, 9))
	elif at(5.8):
		m["jackpot_direct"] = casino.chips_of(1) - (2000 - 25)
		m["spray"] = S.spray.size()
		var tot := 0
		for c in S.spray:
			tot += int(c[2])
		m["spray_total"] = tot
		m["jackpot_reset"] = S.jackpot
	elif at(6.1):
		_x = casino.chips_of(1)
		for c in S.spray.duplicate():   # walk over every sprayed chip
			me.global_position = L.at(Vector3(float(c[0]), 0.9, float(c[1])))
			S._tick_spray()
		m["banked"] = casino.chips_of(1) - (2000 - 25 + 2000)   # (some may already be banked by just sitting there)
		# Roulette: at console 1, a 25 bet (keypad 2 5) on RED, then on 5
		w.chips = 1000
		mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 0))
	elif at(6.5):
		for b in ["c1.k2", "c1.k5", "c1.red", "c1.n5"]:
			bp("roulette", b)
		m["square"] = str(R.bets[0].sq) if not R.bets.is_empty() else ""
	elif at(7.0):
		m["tokens"] = R.bets.size()
		m["after_tokens"] = casino.chips_of(1)
		mode.respawn(me, L.at(Vector3(-4, 1.0, 5.5)))
		R.timer = 0.01
	elif at(7.2):
		m["phase_spin"] = R.phase
		R.pocket = 3   # red, odd, 1-9
	elif at(15.5):
		m["phase_after"] = R.phase
		m["released"] = int(S.machines[0].pid) == 0   # walked away: the machine is free again
		m["roulette_net"] = casino.chips_of(1) - int(m.after_tokens)   # red pays 50 back, the 5 loses
		# Prize counter: trade 5,000 chips for the visor, wear it; again = take it off
		var e: Dictionary = Net._wallets[1]
		e.w.owned.erase("dealer_visor")
		e.w.outfit.erase("head")
		w.chips = 6000
		mode.respawn(me, casino.tables.cage.spot(0) + Vector3(0, 1.0, 0))
	elif at(15.8):
		m["prize_press"] = bp("cage", "p0")   # BUY under the visor
	elif at(16.0):
		var e: Dictionary = Net._wallets[1]
		m["prize_owned"] = e.w.owned.has("dealer_visor")
		m["prize_worn"] = str(e.w.outfit.get("head", ""))
		m["prize_chips"] = casino.chips_of(1)
		m["coins_untouched"] = int(e.w.coins) > 0
	elif at(16.2):
		bp("cage", "p0")   # now OFF
	elif at(16.5):
		var e: Dictionary = Net._wallets[1]
		m["prize_off"] = str(e.w.outfit.get("head", "")) == ""
		m["shop_refuses"] = Net.Wallet.buy({"coins": 999999, "owned": [], "outfit": {}}, "golden_toilet")
		var ok: bool = m.spin_press == "" and m.second_pull == "disabled" and m.claimed and m.spinning and m.after_pull == 1975 and m.bumped == 0 and m.resolved and m.pays_right \
			and m.jackpot_direct == 2000 and m.spray == S.SPRAY_N and m.spray_total == 500 and m.jackpot_reset == 7500 \
			and m.released and m.banked == 500 and m.square == "red" and m.tokens == 2 and m.after_tokens == 950 \
			and m.phase_spin == "spin" and m.phase_after != "spin" and m.roulette_net == 50 \
			and m.prize_owned and m.prize_worn == "dealer_visor" and m.prize_chips == 1000 and m.prize_off and m.shop_refuses != ""
		_report(ok)


# ------------------------------------------------------------------ casino_dice (a bot shooter, real physics)

const DICE_N := 300
var _dc := {}


func _casino_dice() -> void:
	var C = casino.tables.craps
	if at(0.3):
		Engine.time_scale = 1.0
		_dc = {"n": 0, "state": "grab", "t": 0.0, "max_resolve": 0.0, "results": {"roll": 0, "no_roll": 0, "off": 0}, "bad": 0}
		# The maths for a scripted sequence of rolls
		var seq := [[0, 7, "win"], [0, 4, ""], [4, 6, ""], [4, 4, "win"], [0, 9, ""], [9, 7, "lose"], [0, 12, "lose"], [0, 2, "lose"], [0, 11, "win"], [0, 3, "lose"]]
		var maths := true
		for s in seq:
			var r: Dictionary = C.decide(int(s[0]), int(s[1]))
			maths = maths and r.pass == s[2]
		maths = maths and C.decide(0, 12).dont == "push" and C.decide(9, 7).dont == "win" and C.decide(0, 4).point == 4
		m["maths"] = maths
		m["cocked_basis"] = C.up_face(Basis(Vector3.RIGHT, deg_to_rad(40))) == 0 and C.up_face(Basis(Vector3.RIGHT, deg_to_rad(10))) == 1 \
			and C.up_face(Basis(Vector3.RIGHT, PI)) == 6 and C.up_face(Basis(Vector3.FORWARD, PI / 2)) in [2, 5]
		var w: Dictionary = casino.wallet(1)
		w.chips = 1000
		w.earned = 10
		# Real PASS and DON'T PASS bets, from console 0's buttons
		mode.respawn(me, C.con_spot(0) + Vector3(0, 1.0, 0))
		return
	if at(0.6):
		bp("craps", "c0.kC")
		bp("craps", "c0.k2")
		bp("craps", "c0.k5")
		m["pass_bet"] = bp("craps", "c0.pass")
		m["dont_bet"] = bp("craps", "c0.dont")
		return
	if t < 1.0:
		return
	C.shooter = 0   # (the bot is the only shooter; a seven-out mid-test changes nothing)
	var ds: Array = C._dice()
	if ds.size() < 2:
		return
	_dc.t = float(_dc.t) + 1.0 / 60.0
	match str(_dc.state):
		"grab":
			if C.roll != null or C._home_t >= 0.0:
				return
			if int(_dc.n) == 5:   # a placed die never counts
				_dc["placed0"] = C.st.placed
				mode.respawn(me, L.at(Vector3(5.5, 1.0, 2.4)))   # (open floor: nothing in the way of the hand)
				_dc.state = "pre_place"
				_dc.t = 0.0
				return
			if int(_dc.n) == 9:   # a cocked die is re-rolled (no roll)
				_dc.state = "cock"
				_dc.t = 0.0
				return
			if me.global_position.distance_to(C.con_spot(0)) > 0.8:
				mode.respawn(me, C.con_spot(0) + Vector3(0, 1.0, 0))
			_dc["before"] = [C.st.rolls, C.st.no_roll, C.st.off]
			var r := bp("craps", "c0.roll")   # Dale's tray throws them at the back wall
			if r != "":
				_dc["roll_refused"] = r
			_dc.state = "fly"
			_dc.t = 0.0
		"fly":
			if C.roll == null and _dc.t > 0.05:
				var b: Array = _dc.before
				var kind := "roll" if C.st.rolls > int(b[0]) else ("off" if C.st.off > int(b[2]) else ("no_roll" if C.st.no_roll > int(b[1]) else "none"))
				if kind == "none":
					_dc.bad = int(_dc.bad) + 1
				else:
					_dc.results[kind] = int(_dc.results[kind]) + 1
				_dc.max_resolve = maxf(float(_dc.max_resolve), float(_dc.t))
				_dc.n = int(_dc.n) + 1
				_dc.state = "grab"
				C._home_t = -1.0
				C._go_home(ds)
			elif _dc.t > 8.0:
				_dc.bad = int(_dc.bad) + 1
				_dc.n = int(_dc.n) + 1
				C.roll = null
				C._go_home(ds)
				_dc.state = "grab"
		"pre_place":
			if _dc.t > 0.4:
				put(ds[0], Transform3D(Basis(), me.global_position + Vector3(0.9, 0.2, 0)))
				me._grab(ds[0])
				_dc.state = "place"
				_dc.t = 0.0
		"place":
			if _dc.t > 0.4:
				me._release()   # set down, no throw
				_dc.state = "placed"
				_dc.t = 0.0
		"placed":
			if _dc.t > 0.5:
				m["placed_never_counts"] = C.roll == null and C.st.placed > int(_dc.placed0)
				_dc.n = int(_dc.n) + 1
				C._home_t = -1.0
				C._go_home(ds)
				_dc.state = "grab"
		"cock":
			# Both dice still in the pit after a good throw, one leaning against the wall at 40 degrees
			ds[0].freeze_mode = RigidBody3D.FREEZE_MODE_STATIC
			ds[0].freeze = true
			put(ds[0], Transform3D(Basis(Vector3.RIGHT, deg_to_rad(40)), L.at(Vector3(L.PIT.x + 2.5, 0.25, L.PIT.z))))
			put(ds[1], Transform3D(Basis(), L.at(Vector3(L.PIT.x + 2.0, 0.2, L.PIT.z + 0.6))))
			var before: int = C.st.cocked
			C.roll = {"by": 1, "t": 2.0, "speed": 8.0, "rot": [20.0, 20.0], "wall": true, "still": 1.0, "shooter": true}
			C._track(ds, 1.0 / 60.0)
			m["cocked_reroll"] = C.st.cocked == before + 1 and C.roll == null
			ds[0].freeze = false
			_dc.n = int(_dc.n) + 1
			C._home_t = -1.0
			C._go_home(ds)
			_dc.state = "grab"
	if int(_dc.n) >= DICE_N:
		m["throws"] = _dc.n
		m["results"] = _dc.results
		m["unresolved"] = _dc.bad
		m["max_resolve_s"] = _dc.max_resolve
		m["totals"] = C.st.totals
		m["bets_settled"] = casino.held_on("craps", 1) == 0 or C.point != 0
		var r: Dictionary = _dc.results
		var ok: bool = m.maths and m.cocked_basis and m.pass_bet == "" and m.dont_bet == "" and int(_dc.bad) == 0 \
			and float(_dc.max_resolve) <= 6.5 and int(r.roll) > DICE_N * 0.5 and int(r.off) > 0 and m.get("placed_never_counts", false) \
			and m.get("cocked_reroll", false) and not _dc.has("roll_refused")
		m["roll_refused"] = _dc.get("roll_refused", "")
		m["wild"] = C.st.wild
		_report(ok)


# ------------------------------------------------------------------ casino_games (the Big Spin + the Snail Derby, for real)

func _casino_games() -> void:
	var W = casino.tables.spin
	var D = casino.tables.derby
	var w: Dictionary = casino.wallet(1)
	if at(0.3):
		w.chips = 1000
		w.earned = 10
		mode.respawn(me, W.stand_pos() + Vector3(1.2, 0.1, 0))   # at the stand
	elif at(0.52):
		m["spin_bet_press"] = bp("spin", "seg0")   # the keypad starts at 25: 25 on 2x
	elif at(0.7):
		m["spin_bet"] = casino.held_on("spin", 1)
	elif at(1.01):
		m["spin_press"] = bp("spin", "spin")
	elif at(1.7):
		m["spinning"] = W.phase
		m["spin_speed"] = W.spin_speed
		_x = W.result
	elif at(14.5):
		m["spin_done"] = W.phase != "spin"
		var want := 1000 - 25 + (50 if int(_x) == 0 else 0)
		m["spin_paid_right"] = casino.chips_of(1) == want
		m["spin_matches_sim"] = W.seg_at(W.angle) == int(_x)
		# Derby: bet on snail 3, start the race, slap the bar by the leader (nothing happens), the right snail gets paid
		w.chips = 1000
		D.phase = "bets"
		D.timer = 60.0
		mode.respawn(me, D.con_spot() + Vector3(0, 1.0, 0))
	elif at(14.8):
		for b in ["kC", "k2", "k5", "s2"]:   # 25 on snail 3
			bp("derby", b)
	elif at(15.0):
		m["derby_bet"] = casino.held_on("derby", 1)
		D.timer = 0.01
	elif at(15.3):
		m["racing"] = D.phase
		_y = D.winner
		# stand next to the planned winner and slap the bar
		var sp: Vector3 = D.snail_pos(int(_y), D.at_time(D.curves[int(_y)], D.race_t))
		mode.respawn(me, L.at(Vector3(L.PATRON_X, 1.0, sp.z - L.C.z)))
		m["curves_before"] = var_to_str(D.curves)
	elif t > 17.0 and t < 17.05:
		press(4)
	elif at(17.2):
		m["meddled"] = var_to_str(D.curves) != str(m.curves_before)   # (fair play: a slap on the bar touches no snail)
		m.erase("curves_before")
	elif at(45.0):
		m["derby_done"] = D.phase != "race"
		var first: int = D.winner
		var want := 1000 - 25 + (25 * (int(D.odds[first]) + 1) if first == 2 else 0)
		m["derby_paid_right"] = casino.chips_of(1) == want
		m["derby_winner"] = first
		var ok: bool = m.spin_bet_press == "" and m.spin_press == "" and m.spin_bet == 25 and m.spinning == "spin" and m.spin_speed > 4.0 and m.spin_done and m.spin_paid_right \
			and m.spin_matches_sim and m.derby_bet == 25 and m.racing == "race" and not m.meddled and m.derby_done and m.derby_paid_right
		var rt: Dictionary = D.lab_rtp(20000)
		m["derby_rtp"] = rt
		_report(ok and bool(rt.ok))


# ------------------------------------------------------------------ casino_spectacle (peg drop, pachinko, blackjack for real)

var _sp := {}


func _casino_spectacle() -> void:
	var P = casino.tables.pegdrop
	var K = casino.tables.pachinko
	var B = casino.tables.blackjack
	var w: Dictionary = casino.wallet(1)
	if at(0.3):
		w.chips = 2000
		w.earned = 10
		mode.respawn(me, P.stand_spot() + Vector3(0, 1.0, 0))
		_sp = {"st": "peg", "t": 0.0}
		return
	if t < 0.5:
		return
	_sp.t = float(_sp.t) + 1.0 / 60.0
	match str(_sp.st):
		"peg":   # drop a ball: it falls, lands, pays; you never leave the stand
			if _sp.t < 0.02:
				bp("pegdrop", "drop")
			elif _sp.t > 0.3 and not _sp.has("riding"):
				_sp["riding"] = P.flying.size() == 1
				_sp["slot"] = int(P.flying[0].slot) if P.flying.size() == 1 else -1
			elif _sp.has("riding") and P.flying.is_empty():
				var slot: int = _sp.slot
				m["peg_riding"] = _sp.riding
				m["peg_slot"] = slot
				m["peg_ride_s"] = _sp.t
				m["peg_paid_right"] = slot >= 0 and casino.chips_of(1) == 2000 - 50 + 50 * int(P.PAYS[slot])
				m["peg_out"] = P.on_pad(me.global_position) and me.knocked < 0.5
				w.chips = 1000
				mode.respawn(me, K.spot(0) + Vector3(0, 1.0, 0))
				_sp.st = "pach"
				_sp.t = 0.0
			elif _sp.t > 45.0:
				m["peg_stuck"] = true
				_report(false)
		"pach":
			if _sp.t < 0.02:
				for b in ["c0.kC", "c0.k1", "c0.k0", "c0.fire"]:   # 10 balls
					bp("pachinko", b)
			elif _sp.t > 5.6 and _sp.t < 5.65 and not m.has("pach_seated"):
				m["pach_seated"] = int(K.cabs[0].pid) == 1
				m["pach_balls"] = K.st.balls
				m["pach_chips_ok"] = casino.chips_of(1) == 1000 - K.st.balls + 5 * K.st.tulips + 15 * K.st.fever_catches
				mode.respawn(me, L.at(Vector3(-8.0, 1.0, -3.0)))   # walk away
			elif _sp.t > 6.0 and K.flying.is_empty():   # (the last balls land after you step away)
				w.chips = 1000
				mode.respawn(me, B.seat_pos(2) + Vector3(0, 1.0, 0))
				_sp.st = "bj"
				_sp.t = 0.0
		"bj":
			# (2026-12-05: this used to wait for phase "play" to call the hand dealt. A dealer blackjack (the peek
			# turns the hole card at once: straight to "dealer") or a player's natural (done at the deal: "play" lasts
			# one tick) never showed "play", so the lab bet a second hand and checked that hand's pay against two hands'
			# chips: bj_paid_right failed whenever the first hand was a blackjack. Any dealt hand counts now, and the
			# pay is checked against the chips the moment it was dealt.)
			if _sp.t > 0.3 and _sp.t < 0.35 and not m.has("bj_seated"):
				bp("blackjack", "s2.play")   # PLAY at place 2: the keypad's 25 on the felt
				m["bj_seated"] = int(B.claims.get(2, 0)) == 1
			elif _sp.t > 0.6 and not _sp.has("dealt"):
				var mine: bool = B.hands.has(2) and not (B.hands[2].cards as Array).is_empty()
				if B.phase == "bets" and not B.hands.has(2) and int(_sp.t * 60.0) % 12 == 0:
					bp("blackjack", "s2.play")   # (again if the first press didn't take: a hand was still being paid)
				if _sp.t > 20.0:
					m["bj_stuck"] = B.phase
					_report(false)
				if mine and B.phase != "bets":
					_sp["dealt"] = true
					_sp["chips0"] = casino.chips_of(1)   # (the bet is already off the stack)
					m["bj_dealt_into"] = B.phase   # "play"; "dealer" after a peeked blackjack or a natural
					m["bj_hole_hidden"] = B.phase != "play" or int(B._state().dealer[1]) == -1
					m["bj_bet"] = casino.held_on("blackjack", 1)
			elif _sp.has("dealt") and not _sp.has("stood") and _sp.t > 1.5:
				if B.phase == "play" and B.hands.has(2) and not bool(B.hands[2].done):
					bp("blackjack", "s2.stand")
				_sp["stood"] = true
				_sp["cards"] = B.hands[2].cards.duplicate() if B.hands.has(2) else []
			elif _sp.has("stood") and B.phase == "show" and not _sp.has("paid"):
				_sp["paid"] = true
				var h: Dictionary = B.hands.get(2, {})
				var cards: Array = h.get("cards", [])
				var pay: int = B.Rules.payout(cards, false, int(h.get("bet", 0)), B.dealer)
				m["bj_cards_kept"] = cards == _sp.cards   # (nothing dealt to a hand that stood)
				m["bj_paid_right"] = int(_sp.chips0) == 1000 - 25 and casino.chips_of(1) == int(_sp.chips0) + pay
				if not m.bj_paid_right:
					m["bj_why"] = {"chips": casino.chips_of(1), "chips0": _sp.chips0, "pay": pay, "cards": cards, "dealer": B.dealer, "st": B.st}
				m["bj_leaks"] = B.leaks
				m["bj_states"] = B.sent_states
				var ok: bool = m.peg_riding and float(m.peg_ride_s) > 1.5 and m.peg_paid_right and m.peg_out and m.pach_seated and m.pach_balls >= 7 \
					and m.pach_chips_ok and m.bj_seated and m.bj_hole_hidden and m.bj_bet == 25 and m.bj_paid_right and m.bj_cards_kept and m.bj_leaks == 0 and m.bj_states > 3
				_report(ok)
			elif _sp.t > 40.0:
				m["bj_stuck"] = [B.phase, B.claims, casino.stats.rejected, me.global_position - L.C]
				_report(false)


# ------------------------------------------------------------------ casino_camera (every table frames its game)
# At every table the camera is taken while you play (casino.cam_by names the table, the rig has an override)
# and given back when you leave: slots, blackjack, pachinko, the cashier window (seated / stand up),
# roulette and the Big Spin (while the wheel spins / walk away or betting reopens), the Snail Derby (the
# race / walk away), craps (dice in the air / read), the Peg Drop (riding / landed). A --cam screenshot
# camera is never overridden, and the casino leaving the tree always gives the camera back.

var _cm := {}


func _cm_go(st: String) -> void:
	_cm.st = st
	_cm.t = 0.0


func _cm_cam() -> String:
	return casino.cam_by if game.rig.override_xf != null else ("?" if casino.cam_by != "" else "")


func _casino_camera() -> void:
	var T: Dictionary = casino.tables
	var w: Dictionary = casino.wallet(1)
	if at(0.3):
		w.chips = 5000
		w.earned = 10
		_cm = {"st": "slots", "t": 0.0}
		m["cams"] = {}
		return
	if t < 0.4:
		return
	_cm.t = float(_cm.t) + 1.0 / 60.0
	var tt := float(_cm.t)
	var cams: Dictionary = m.cams
	var st := str(_cm.st)
	var rec := func(on: bool) -> void:   # (once per stage and side: a 0.02 s window can hold two frames)
		var r: Array = cams.get(st, [null, null])
		if r[0 if on else 1] == null:
			r[0 if on else 1] = _cm_cam()
		cams[st] = r
	var away := L.at(Vector3(-8.0, 1.0, -3.0))   # (the open floor between the slots and the roulette mat)
	match st:
		"slots":
			if tt < 0.02:
				mode.respawn(me, L.stool_pos(2) + Vector3(0.15, 1.0, 0))
			elif tt > 0.3 and tt < 0.32:
				bp("slots", "m2.spin")
			elif tt > 1.0 and tt < 1.02:
				rec.call(true)
			elif tt > 3.0 and tt < 3.02:
				mode.respawn(me, away)   # walking away gives the camera back
			elif tt > 3.6:
				rec.call(false)
				_cm_go("blackjack")
		"blackjack", "pachinko", "cashier":
			var at_pos: Vector3 = T.blackjack.seat_pos(1) if st == "blackjack" else (T.pachinko.spot(0) if st == "pachinko" else T.cashier.spot())
			var buttons := true   # (every machine has buttons: a press takes the camera, walking away gives it back)
			if tt < 0.02:
				mode.respawn(me, at_pos + Vector3(0, 1.0, 0))
			elif tt > 0.3 and tt < 0.32:
				if not buttons:
					press(8)   # sit
				elif st == "blackjack":
					bp("blackjack", "s1.k5")
				elif st == "pachinko":
					bp("pachinko", "c0.k5")
				else:
					bp("cashier", "buy10")
			elif tt > 0.8 and tt < 0.82:
				rec.call(true)
				if buttons:
					mode.respawn(me, away)
				else:
					press(8)   # stand up
			elif tt > 1.4:
				rec.call(false)
				_cm_go({"blackjack": "pachinko", "pachinko": "cashier", "cashier": "roulette"}[st])
		"roulette":
			var R = T.roulette
			if tt < 0.02:
				mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 0))
			elif tt > 0.3 and tt < 0.32:
				bp("roulette", "c1.red")
			elif tt > 0.5 and tt < 0.52:
				R.timer = 0.01   # the whistle
			elif tt > 1.2 and tt < 1.22:
				rec.call(true)
				mode.respawn(me, away)   # walk off while it still spins
			elif tt > 1.8:
				m["roulette_still_spinning"] = R.phase == "spin"
				rec.call(false)
				_cm_go("spin")
		"spin":
			var W = T.spin
			if tt < 0.02:
				mode.respawn(me, W.stand_pos() + Vector3(1.2, 0.1, 0))
			elif tt > 0.3 and tt < 0.32:
				bp("spin", "seg1")   # bet: the camera comes to the stand (and you still aim)
			elif tt > 0.4 and tt < 0.42:
				m["spin_cam_while_betting"] = _cm_cam()
				m["spin_cam_free"] = game.rig.override_look
			elif tt > 0.7 and tt < 0.72:
				bp("spin", "spin")
			elif tt > 1.5 and tt < 1.52:
				rec.call(true)
				m["spin_cam_watch"] = not game.rig.override_look   # (while it spins: a fixed view of the wheel)
			elif tt > 2.0 and W.phase == "bets" and not _cm.has("away"):
				_cm["away"] = true
				mode.respawn(me, away)
			elif _cm.has("away") and tt > 2.6:
				_cm.erase("away")
				rec.call(false)
				_cm_go("derby")
			elif tt > 15.0:
				m["spin_stuck"] = W.phase
				_report(false)
		"derby":
			var D = T.derby
			if tt < 0.02:
				mode.respawn(me, D.con_spot() + Vector3(0, 1.0, 0))
				D.timer = 60.0
			elif tt > 0.3 and tt < 0.32:
				bp("derby", "s0")
			elif tt > 0.4 and tt < 0.42:
				D.timer = 0.01   # they're off
			elif tt > 1.0 and tt < 1.02:
				rec.call(true)
				mode.respawn(me, away)
			elif tt > 1.6:
				rec.call(false)
				_cm_go("craps")
		"craps":
			var C = T.craps
			if tt < 0.02:
				mode.respawn(me, C.con_spot(1) + Vector3(0, 1.0, 0))
			elif tt > 0.25 and tt < 0.27:
				bp("craps", "c1.k5")   # (only a player at the consoles gets the dice camera: 2026-11-29)
			elif tt > 0.4 and tt < 0.42:
				C.roll ={"by": 1, "t": 0.0, "speed": 5.0, "rot": [0.0, 0.0], "wall": false, "still": 0.0, "shooter": true}
				C._dirty = true   # dice in the air (they're lying in the tray: Dale calls NO ROLL a moment later)
			elif tt > 0.5 and tt < 0.52:
				rec.call(true)
			elif tt > 1.4 and tt < 1.42:
				mode.respawn(me, away)
			elif tt > 1.6:
				m["craps_read"] = C.roll == null
				rec.call(false)
				_cm_go("pegdrop")
		"pegdrop":
			var P = T.pegdrop
			if tt < 0.02:
				mode.respawn(me, P.stand_spot() + Vector3(0, 1.0, 0))
			elif tt > 0.3 and tt < 0.32:
				bp("pegdrop", "drop")
			elif tt > 0.7 and tt < 0.72:
				m["peg_riding"] = P.flying.size() > 0
				rec.call(true)   # (the ball is falling)
			elif tt > 0.8 and tt < 0.82:
				mode.respawn(me, away)   # walk off: the camera lets go (casino_pegdrop: and when it lands)
			elif tt > 1.3:
				rec.call(false)
				_cm_go("shotcam")
		"shotcam":   # a --cam screenshot keeps its own camera; leaving the tree gives everything back
			if tt < 0.02:
				mode.respawn(me, T.pachinko.spot(1) + Vector3(0, 1.0, 0))
			elif tt > 0.3 and tt < 0.32:
				bp("pachinko", "c1.k5")
			elif tt > 0.6 and tt < 0.62 and not m.has("shot_before"):
				m["shot_before"] = _cm_cam()
				game._shot_cam = [0.0, 5.0, -150.0, 0.0, 0.0, -160.0]
			elif tt > 0.9 and tt < 0.92 and not m.has("shot_cam_by"):
				m["shot_cam_by"] = casino.cam_by
				game._shot_cam = []
				game.rig.override_xf = null
			elif tt > 1.2 and not m.has("shot_after"):
				m["shot_after"] = _cm_cam()
				casino._cam_release()   # (what _exit_tree does on a client first)
				m["released"] = game.rig.override_xf == null and casino.cam_by == ""
				var ok := true
				for k in ["slots", "blackjack", "pachinko", "cashier", "roulette", "spin", "derby", "craps", "pegdrop"]:
					var r: Array = cams.get(k, ["", "x"])
					r = [str(r[0]), str(r[1])]
					ok = ok and r[0] == k and r[1] == ""
				_report(ok and m.spin_cam_while_betting == "spin" and m.spin_cam_free and m.spin_cam_watch and m.roulette_still_spinning and m.craps_read
					and m.shot_before == "pachinko" and m.shot_cam_by == "" and m.shot_after == "pachinko" and m.released)


# ------------------------------------------------------------------ casino_ui (one game card at every table)
# Standing at every game (and sitting at the seated ones), the casino's game card shows that game: a
# title, a one-line how-to-play, the button line, and the bet line where there's a bet; the HUD's own
# prompt line is hidden under it, and comes back (and the card goes) when you walk away.

var _ui := {}


func _casino_ui() -> void:
	var T: Dictionary = casino.tables
	if at(0.3):
		casino.wallet(1).chips = 2000
		casino.wallet(1).earned = 10
		var bar = T.bar
		var pac := 1
		_ui = {"i": 0, "t": 0.0, "spots": [
			["", L.stool_pos(1) + Vector3(0.15, 1.0, 0)],   # (machines with buttons show no card: the machine says it all)
			["", T.pachinko.spot(2) + Vector3(0, 1.0, 0)],
			["", T.roulette.con_spot(1) + Vector3(0, 1.0, 0)],
			["", T.craps.con_spot(0) + Vector3(0, 1.0, 0)],
			["", T.spin.stand_pos() + Vector3(1.2, 0.1, 0)],
			["", T.derby.con_spot() + Vector3(0, 1.0, 0)],
			["", T.pegdrop.stand_spot() + Vector3(0, 1.0, 0)],
			["", T.blackjack.seat_pos(3) + Vector3(0, 1.0, 0)],
			["", T.cashier.spot() + Vector3(0, 1.0, 0)],
			["", bar.drink_spot(pac) + Vector3(0, 1.0, 0)],
			["", bar.bell_spot() + Vector3(0, 1.0, 0)],
			["", T.cage.spot(0) + Vector3(0, 1.0, 0)],
			["stage", L.at(L.STAGE + Vector3(0, 1.4, 0))],
			["", L.at(Vector3(-8.0, 1.0, -3.0))]]}
		m["cards"] = []
		return
	if t < 0.4:
		return
	_ui.t = float(_ui.t) + 1.0 / 60.0
	var sp: Array = _ui.spots
	var i := int(_ui.i)
	if i >= sp.size():
		var ok := true
		for r in m.cards:
			var want: String = r[0]
			ok = ok and str(r[1]) == want and (want == "" or (r[2] and r[3] and r[4] and r[5] == 0.0)) and (want != "" or (not r[2] and r[5] == 1.0))
		_report(ok)
		return
	if float(_ui.t) < 0.02:
		mode.respawn(me, sp[i][1])
	elif float(_ui.t) > 0.6:
		var c: Dictionary = casino.card_now
		var hud = game.hud
		var shown: bool = casino._card != null and casino._card.visible
		# [want, got, card visible, has how, has keys, prompt line alpha, title, keys]
		m.cards.append([sp[i][0], c.get("tid", ""), shown, str(c.get("how", "")) != "", str(c.get("keys", "")) != "",
			(hud._prompt as Control).modulate.a if hud != null else -1.0, c.get("title", ""), c.get("keys", "")])
		_ui.i = i + 1
		_ui.t = 0.0


# ------------------------------------------------------------------ casino_pacifico (Earl's new beer)
# PACIFICO is on the menu (its own order spot on the counter, priced like SUDS), stronger than SUDS but under
# the two strongest drinks; ordered the normal way it costs 10, Earl slides a bottle with a yellow label
# down the bar, and three sips give its buzz.

func _casino_pacifico() -> void:
	var bar = casino.bar
	var i := -1
	for k in bar.DRINKS.size():
		if str(bar.DRINKS[k].id) == "pacifico":
			i = k
	if at(0.3):
		var w: Dictionary = casino.wallet(1)
		w.chips = 1000
		w.earned = 10
		m["on_menu"] = i >= 0
		if i < 0:
			_report(false)
			return
		var d: Dictionary = bar.DRINKS[i]
		var suds: Dictionary = bar.DRINKS[0]
		var top := 0.0
		for e in bar.DRINKS:
			if str(e.id) != "pacifico" and float(e.get("buzz", 0)) > 0.0:
				top = maxf(top, float(e.buzz))
		m["price_like_suds"] = int(d.price) == int(suds.price)
		m["strength"] = [float(suds.buzz), float(d.buzz), top]
		m["strength_ok"] = float(d.buzz) > float(suds.buzz) and float(d.buzz) < top and float(d.buzz) >= top * 0.5
		var parts: Array = bar._mug_data(d).parts
		m["yellow_label"] = parts.any(func(pp): return (pp.color as Color).r > 0.9 and (pp.color as Color).g > 0.7 and (pp.color as Color).b < 0.2)
		m["spot"] = i if casino.btn.all.has("bar|d%d" % i) else -1   # (its own button on the drink rail)
		m["scratch_index"] = str(bar.DRINKS[bar.SCRATCH].id) == "scratch"
		mode.respawn(me, bar.drink_spot(i) + Vector3(0, 1.0, 0))
		me.facing = Vector3(1, 0, 0)
	elif at(0.6):
		m["prompt"] = str(casino.btn.all.get("bar|d%d" % i, {}).get("label", ""))
		m["order_press"] = bp("bar", "d%d" % i)   # order with its button
	elif at(0.8):
		m["chips_after"] = casino.chips_of(1)
	elif at(3.5):
		var got = null
		for id in bar.mugs:
			var e = casino.alive(id)
			if e != null and str(e.data.get("name", "")) == "PACIFICO":
				got = e
		m["served"] = got != null
		if got == null:
			_report(false)
			return
		m["near"] = absf(got.global_position.z - me.global_position.z) < 1.5
		me._grab(got)
		_x = got
	elif (t > 3.7 and t < 3.75) or (t > 3.9 and t < 3.95) or (t > 4.1 and t < 4.15):
		press(8)   # three sips
	elif at(4.4):
		m["buzz"] = bar.buzz_of(1)
		_report(m.on_menu and m.price_like_suds and m.strength_ok and m.yellow_label and m.spot == i and m.scratch_index
			and str(m.prompt).contains("PACIFICO") and m.chips_after == 990 and m.served and m.near
			and absf(float(m.buzz) - float(bar.DRINKS[i].buzz)) < 0.6)


# ------------------------------------------------------------------ casino_layout (nothing on top of anything)
# Every walk-up zone in the room (slot mats, pachinko spots, Big Spin pads + SPIN spot, the roulette mat,
# craps pads + shooter, drink spots + bell, derby coasters, the Peg Drop pad, blackjack chairs, the cashier
# window, the exit) is sampled on a 10 cm grid: no floor point may belong to two games, every zone has
# floor you can stand on (no collider in the way at chest height), and the Big Spin is well away from
# the pachinko cabinets and the Peg Drop.

func _zones_at(pos: Vector3) -> Array:
	var T: Dictionary = casino.tables
	var out: Array = []
	if T.slots.near_machine(pos) >= 0: out.append("slots")
	if T.pachinko.cab_at(pos) >= 0: out.append("pachinko")
	if T.spin.at_stand(pos): out.append("spin")
	if T.roulette.at_console(pos) >= 0: out.append("roulette")
	if T.craps.at_console(pos) >= 0: out.append("craps")
	var d := pos - L.C
	if absf(d.x - L.PATRON_X) < 0.5 and d.z > T.bar.rail_z(0) - 0.4 and d.z < T.bar.rail_z(T.bar.RAIL.size() - 1) + 0.4 and d.y < 2.0:
		out.append("bar_bell" if absf(pos.z - T.bar.bell_spot().z) < 0.39 else "bar_drink")
	if T.derby.at_console(pos): out.append("derby")
	if T.pegdrop.on_pad(pos): out.append("pegdrop")
	if T.blackjack.seat_near(pos) >= 0: out.append("blackjack")
	if T.poker.seat_near(pos) >= 0: out.append("poker")
	if T.cashier.at_window(pos): out.append("cashier")
	if L.at_exit(pos): out.append("exit")
	out += WingLab.zones(T, pos)   # (the Rec Room)
	return out


func _casino_layout() -> void:
	if not at(0.5):
		return
	var overlaps := {}
	var area := {}
	var blocked := {}
	var space: PhysicsDirectSpaceState3D = get_world_3d().direct_space_state
	var q := PhysicsPointQueryParameters3D.new()
	q.collide_with_areas = false
	q.collision_mask = 1   # (solid things: not the buttons' or the PLAY zones' picking layers)
	for ix in 300:
		for iz in 424:   # (z -12..30.4: the main room, the Rec Room and the Back Room behind it)
			var pos := L.at(Vector3(-15.0 + ix * 0.1 + 0.05, 1.0, -12.0 + iz * 0.1 + 0.05))
			var z := _zones_at(pos)
			for k in z:
				area[k] = int(area.get(k, 0)) + 1
				q.position = pos + Vector3(0, 0.3, 0)
				var hit: Array = space.intersect_point(q, 4).filter(func(h): return h.collider is StaticBody3D)
				if not hit.is_empty():
					blocked[k] = int(blocked.get(k, 0)) + 1
			if z.size() > 1:
				var key := "+".join(PackedStringArray(z))
				overlaps[key] = int(overlaps.get(key, 0)) + 1
	m["overlaps"] = overlaps
	m["area"] = area
	m["blocked"] = blocked
	var T: Dictionary = casino.tables
	var spin := L.at(L.SPIN) * Vector3(1, 0, 1)
	m["spin_to_pachinko"] = spin.distance_to(T.pachinko.cab_pos(2) * Vector3(1, 0, 1))
	m["spin_to_pegdrop"] = spin.distance_to(T.pegdrop.stand_spot() * Vector3(1, 0, 1))
	var every := ["slots", "pachinko", "spin", "roulette", "craps", "bar_bell", "bar_drink", "derby", "pegdrop", "blackjack", "cashier", "poker",
		"hilo", "keno", "climb", "cross", "balloon"]
	var all_there := true
	var clear := true
	for k in every:
		all_there = all_there and int(area.get(k, 0)) > 0
		clear = clear and int(blocked.get(k, 0)) < int(area.get(k, 0)) * 0.2   # (a stool or a rail may poke into a zone's edge)
	m["all_there"] = all_there
	m["clear"] = clear
	# Walkways (2026-11-29, the owner: "Craps needs to move, it's blocking access to the other room"): a 2 m wide
	# lane, nothing solid in it from the knees to over your head, from the foot of the stairs to the Rec Room
	# archway, along the bar, to the cashier window and up to the foot of the stairs (the exit).
	var routes := {
		"rec_room": [Vector3(0, 0, 4.2), Vector3(3.4, 0, 4.2), Vector3((L.ARCH_X0 + L.ARCH_X1) * 0.5, 0, L.HALF.y - 1.0)],
		# (2026-12-03: the Back Room. From the foot of the stairs through its doorway, down the east side, and
		# along the walkway between the craps pit and the derby consoles; and the north-east floor where the
		# craps pit used to stand is open from the roulette table to the Peg Drop and the bar's north end)
		"back_room": [Vector3(0, 0, 4.2), Vector3(-3.4, 0, 4.4), Vector3(-4.8, 0, 11.0), Vector3(-4.6, 0, 20.9), Vector3(-13.0, 0, 20.9)],
		"ne_floor": [Vector3(3.6, 0, -1.6), Vector3(8.0, 0, -6.6), Vector3(9.0, 0, -8.2)],
		"bar": [Vector3(0, 0, 4.2), Vector3(L.PATRON_X - 0.4, 0, 4.2)],
		"cashier": [Vector3(0, 0, 4.2), Vector3(-4.6, 0, 3.0), Vector3(L.CASHIER.x, 0, L.CASHIER.z + 1.9)],
		"exit": [Vector3(0, 0, 4.2), Vector3(0, 0, L.RAMP_Z0 - 0.1)]}
	var lanes := {}
	var lanes_ok := true
	for rk in routes:
		var pts: Array = routes[rk]
		var bad: Array = []
		for s in pts.size() - 1:
			var a: Vector3 = pts[s]
			var b: Vector3 = pts[s + 1]
			var along := (b - a).normalized()
			var across := Vector3(-along.z, 0, along.x)
			var n := int(a.distance_to(b) / 0.2) + 1
			for i in n + 1:
				var c := a.lerp(b, float(i) / n)
				for j in 9:
					for hy in [0.35, 0.9, 1.6]:
						q.position = L.at(c + across * (-1.0 + j * 0.25) + Vector3(0, hy, 0))
						var hit: Array = space.intersect_point(q, 4).filter(func(h): return h.collider is CollisionObject3D and not (h.collider as Object).has_meta("is_player"))
						if not hit.is_empty() and bad.size() < 6:
							var o: Object = hit[0].collider
							bad.append([snappedf(c.x, 0.1), snappedf(c.z, 0.1), str(o.get_parent().name if o is Node else o)])
		lanes[rk] = bad
		lanes_ok = lanes_ok and bad.is_empty()
	m["walkways"] = lanes
	_report(overlaps.is_empty() and all_there and clear and lanes_ok and float(m.spin_to_pachinko) > 12.0 and float(m.spin_to_pegdrop) > 12.0)


# ------------------------------------------------------------------ casino_pachinko (real steel balls)
# The ball sim is deterministic and never sticks; every knob bin can reach the tulips and the out hole
# and the sweet spot can reach START; a packed ball survives the trip; then the host plays a cabinet for
# real: balls are drawn on the board, every client sim ends where the server said, a ball pays when it
# LANDS (not when it's fired), and the chips add up once they're all down. The camera frames the cabinet
# while you play and is given back when you step away.

var _pk := {}


func _casino_pachinko() -> void:
	var K = casino.tables.pachinko
	if at(0.3):
		casino.wallet(1).chips = 1000
		var r := RandomNumberGenerator.new()
		r.seed = 31
		var per_bin: Array = []
		var max_t := 0.0
		var t0 := Time.get_ticks_usec()
		var n := 0
		for b in K.BINS:
			var c := {"out": 0, "tulip": 0, "start": 0}
			for k in 80:
				var res: Dictionary = K.sim(clampi(int((b + r.randf()) / K.BINS * 1023.0), 0, 1023), r.randi() % 256, r.randi() % 65536, false)
				c[res.pocket] += 1
				max_t = maxf(max_t, float(res.t))
				if float(res.t) >= K.MAX_T - 0.01:
					m["stuck_at"] = res.end
				n += 1
			per_bin.append(c)
		m["sim_us"] = (Time.get_ticks_usec() - t0) / n
		m["per_bin"] = per_bin
		m["max_t"] = max_t
		var a: Dictionary = K.sim(300, 100, 1234)
		var b2: Dictionary = K.sim(300, 100, 1234)
		m["deterministic"] = a.path == b2.path and a.pocket == b2.pocket
		var code: int = K.pack(2, 1, 1023, 255, 65535, 1.2)
		m["pack_ok"] = K.unpack(code) == [2, 1, 1023, 255, 65535, 1.2]
		var reach := true
		for c in per_bin:
			reach = reach and int(c.tulip) > 0 and int(c.out) > 0
		m["reach"] = reach
		m["start_reach"] = int(per_bin[6].start) + int(per_bin[7].start) + int(per_bin[5].start) > 0
		mode.respawn(me, K.spot(1) + Vector3(0, 1.0, 0))
		_pk = {"t": 0.0}
		return
	if t < 0.4:
		return
	_pk.t = float(_pk.t) + 1.0 / 60.0
	var tt := float(_pk.t)
	if tt < 0.02:
		for b in ["c1.kC", "c1.k1", "c1.k2"]:   # 12 balls a FIRE (its first press takes the cabinet)
			bp("pachinko", b)
	elif tt > 0.3 and tt < 0.32:
		m["seated"] = int(K.cabs[1].pid) == 1
		_pk["k0"] = [K.st.balls, K.st.landed]
		bp("pachinko", "c1.fire")
	elif tt > 0.32 and tt < 6.4:
		if K.st.balls > int(_pk.k0[0]) and not _pk.has("first"):
			_pk["first"] = true
			m["pay_waits"] = casino.chips_of(1) == 999 and K.flying.size() >= 1 and K.st.landed == int(_pk.k0[1])
		if tt > 3.0 and not m.has("zoomed"):
			m["zoomed"] = game.rig.override_xf != null
			var uvs_ok := true
			for bl in K._balls:
				var uv: Vector2 = K.ball_at(bl.path, float(bl.t))
				uvs_ok = uvs_ok and absf(uv.x) <= K.WALL_U and uv.y >= K.OUT_V - 0.1 and uv.y <= K.ENTRY_V + 0.2
			m["balls_on_board"] = uvs_ok and K._balls.size() > 0
	elif tt > 6.4 and tt < 6.45 and not m.has("fired"):
		m["fired"] = K.st.balls - int(_pk.k0[0])
	elif tt > 11.0 and not m.has("landed"):
		m["landed"] = K.st.landed - int(_pk.k0[1])
		m["flying_left"] = K.flying.size()
		m["chips_ok"] = casino.chips_of(1) == 1000 - K.st.balls + K.TULIP_PAY * K.st.tulips + K.FEVER_PAY * K.st.fever_catches
		m["drawn_max"] = K.drawn_max
		m["client_misfits"] = K.client_misfits
		m["server_misfits"] = K.st.misfit
		m["cache"] = [K.cache[5].tulip.size(), K.cache[5].start.size(), K.cache[5].out.size()]
		var sl: Array = K._launch_for(6, "start")
		m["start_launch_ok"] = not sl.is_empty() and K.sim(int(sl[0]), int(sl[1]), int(sl[2]), false).pocket == "start"
		mode.respawn(me, L.at(Vector3(-8.0, 1.0, -3.0)))   # walk away
	elif m.has("landed") and tt > 11.4:
		m["unzoomed"] = game.rig.override_xf == null
		m["stood"] = int(K.cabs[1].pid) == 0
		_report(m.deterministic and m.pack_ok and m.reach and m.start_reach and float(m.max_t) < K.MAX_T and m.seated and m.pay_waits
			and m.balls_on_board and int(m.fired) >= 10 and int(m.landed) == int(m.fired) and m.flying_left == 0 and m.chips_ok
			and int(m.drawn_max) >= 2 and m.client_misfits == 0 and m.server_misfits == 0 and m.start_launch_ok and m.zoomed
			and m.unzoomed and m.stood)


# ------------------------------------------------------------------ casino_pegdrop (the Peg Drop's bowling ball)
# The ball sim is deterministic and never sticks, every start bin along the top can reach every slot, and
# a packed ball survives the trip. 200k server rolls give ~94% back with the slot spread the odds say;
# 3000 full drops (roll, cached launch from a random spot, sim) all land where the server said. Then for
# real: a drop from the pad (the stake is held, the camera frames the board while the ball falls, the
# ball lands, pays stake x slot, the camera lets go), a forced 10x at {grab} bet 100 pays 1000, two
# players drop at once and both get paid, and walking off mid-drop gives the camera back.

var _pd := {}


func _casino_pegdrop() -> void:
	var P = casino.tables.pegdrop
	var w: Dictionary = casino.wallet(1)
	if at(0.3):
		var r := RandomNumberGenerator.new()
		r.seed = 77
		var per_bin: Array = []
		var max_t := 0.0
		var stuck := 0
		var t0 := Time.get_ticks_usec()
		var n := 0
		var natural := [0, 0, 0, 0, 0, 0, 0]
		for b in P.BINS:
			var c := [0, 0, 0, 0, 0, 0, 0]
			for k in 150:
				var res: Dictionary = P.sim(clampi(int((b + r.randf()) / P.BINS * 1024.0), 0, 1023), r.randi() % 256, r.randi() % 65536, false)
				c[int(res.slot)] += 1
				natural[int(res.slot)] += 1
				max_t = maxf(max_t, float(res.t))
				if float(res.t) >= P.MAX_T - 0.01:
					stuck += 1
				n += 1
			per_bin.append(c)
		m["sim_us"] = (Time.get_ticks_usec() - t0) / n
		m["per_bin"] = per_bin
		m["natural"] = natural
		m["max_t"] = max_t
		m["stuck"] = stuck
		var reach := true
		for c in per_bin:
			for k in 7:
				reach = reach and int(c[k]) > 0
		m["reach"] = reach
		var a: Dictionary = P.sim(300, 100, 1234)
		var b2: Dictionary = P.sim(300, 100, 1234)
		m["deterministic"] = a.path == b2.path and a.slot == b2.slot and a.hits == b2.hits
		m["pack_ok"] = P.unpack(P.pack(6, 3, 1023, 255, 65535, 1.5)) == [6, 3, 1023, 255, 65535, 1.5]
		m["odds"] = P.lab_rtp(200000)
		# Full drops through the server path: roll, a cached launch from a random spot, the real sim
		var land_ok := 0
		var dist := [0, 0, 0, 0, 0, 0, 0]
		var back := 0
		var ride := 0.0
		var shifted := 0
		P._rng.seed = 99
		for bb in P.BINS:   # (the server warms its launch cache a few sims a tick; the lab needs all of it now)
			var g := 0
			while not P._cache_ready(bb) and g < 20000:
				P._warm_one(bb)
				g += 1
		t0 = Time.get_ticks_usec()
		for k in 3000:
			var lu := r.randi() % 1024
			var s: int = P.roll_slot()
			var ln: Array = P._launch_for(P.bin_of(lu), s)
			if ln.is_empty():
				continue
			var res: Dictionary = P.sim(int(ln[0]), int(ln[1]), int(ln[2]), false)
			if int(res.slot) == s:
				land_ok += 1
			if P.bin_of(int(ln[0])) != P.bin_of(lu):
				shifted += 1
			dist[s] += 1
			back += int(P.PAYS[s])
			ride += float(res.t)
		m["drops_ms"] = (Time.get_ticks_usec() - t0) / 1000
		m["drops_landed_right"] = land_ok
		m["drops_dist"] = dist
		m["drops_rtp"] = snappedf(float(back) / 3000.0, 0.001)
		m["drops_shifted_bin"] = shifted
		m["avg_ride_s"] = snappedf(ride / 3000.0 + P.DROP_T, 0.01)
		w.chips = 1000
		w.earned = 10
		mode.respawn(me, P.stand_spot() + Vector3(0, 1.0, 0))
		_pd = {"st": "drop", "t": 0.0}
		return
	if t < 0.4:
		return
	_pd.t = float(_pd.t) + 1.0 / 60.0
	var tt := float(_pd.t)
	match str(_pd.st):
		"drop":   # a real drop at the default bet, in at the left (DROP AT 2)
			if tt < 0.02:
				bp("pegdrop", "at1")
				bp("pegdrop", "drop")
			elif tt > 0.2 and not _pd.has("held"):
				_pd["held"] = true
				m["held"] = casino.held_on("pegdrop", 1)
				m["chips_after_bet"] = casino.chips_of(1)
				m["flying"] = P.flying.size()
				_pd["slot"] = int(P.flying[0].slot) if P.flying.size() > 0 else -1
			elif tt > 1.0 and not m.has("cam_falling"):
				m["cam_falling"] = _cm_cam()
				var b: Dictionary = P.my_ball()
				m["ball_on_board"] = not b.is_empty() and P.ball_at(b.path, float(b.t)).y < P.ENTRY_V + 0.3
			elif m.has("cam_falling") and P.flying.is_empty() and not _pd.has("landed"):
				_pd["landed"] = tt
				var s := int(_pd.slot)
				m["slot"] = s
				m["ride_s"] = snappedf(tt, 0.01)
				m["paid_right"] = s >= 0 and casino.chips_of(1) == 1000 - P.COST + P.COST * int(P.PAYS[s])
			elif _pd.has("landed") and tt > float(_pd.landed) + 0.25:
				m["cam_after_land"] = _cm_cam() + ("/look" if game.rig.override_look else "")   # (back to the stand's vantage: you look round yourself)
				_pd.st = "force"
				_pd.t = 0.0
			elif tt > 20.0:
				m["drop_stuck"] = true
				_report(false)
		"force":   # keypad 1 0 0, a forced 10x
			if tt < 0.02:
				w.chips = 1000
				for b in ["kC", "k1", "k0", "k0"]:
					bp("pegdrop", b)
			elif tt > 0.2 and not m.has("bet_now"):
				m["bet_now"] = P.bet_for(1)
				P.force_slot = 3
				bp("pegdrop", "drop")
			elif tt > 0.4 and not _pd.has("fheld"):
				_pd["fheld"] = true
				m["force_held"] = casino.held_on("pegdrop", 1)
			elif _pd.has("fheld") and P.flying.is_empty() and not _pd.has("fdone"):
				_pd["fdone"] = true
				m["force_paid"] = casino.chips_of(1)
				_pd.st = "two"
				_pd.t = 0.0
			elif tt > 20.0:
				m["force_stuck"] = true
				_report(false)
		"two":   # two players at once, then walk off mid-drop
			if tt < 0.02:
				w.chips = 1000
				bp("pegdrop", "kC")
				bp("pegdrop", "k5")
				bp("pegdrop", "k0")
				_y = game.spawn("player", P.stand_spot() + Vector3(0.7, 1.0, 0), {"peer": 904, "name": "Aunt", "color": Color.CORNFLOWER_BLUE})
				casino.wallet(904).chips = 1000
			elif tt > 0.3 and tt < 0.32:
				bp("pegdrop", "drop")
				casino.btn._rate.clear()
				casino.btn.use(904, "pegdrop", "drop")
			elif tt > 0.5 and not _pd.has("s2"):
				var s2: Array = []
				for f in P.flying:
					s2.append([int(f.pid), int(f.slot)])
				_pd["s2"] = s2
				m["two_flying"] = s2.size()
			elif tt > 1.2 and not m.has("cam_two"):
				m["cam_two"] = _cm_cam()
				mode.respawn(me, L.at(Vector3(-8.0, 1.0, -3.0)))   # walk off
			elif tt > 1.5 and not m.has("cam_walked_off"):
				m["cam_walked_off"] = _cm_cam()
				m["still_flying"] = P.flying.size()
			elif m.has("cam_walked_off") and P.flying.is_empty():
				var want := {1: 1000, 904: 1000}
				for e in _pd.s2:
					want[int(e[0])] = 1000 - P.COST + P.COST * int(P.PAYS[int(e[1])])
				m["two_paid"] = casino.chips_of(1) == int(want[1]) and casino.chips_of(904) == int(want[904])
				m["client_misfits"] = P.client_misfits
				m["server_misfits"] = P.st.misfit
				m["max_shift_m"] = P.st.max_shift
				m["drawn_max"] = P.drawn_max
				var od: Dictionary = m.odds
				_report(m.deterministic and m.pack_ok and m.reach and int(m.stuck) == 0 and od.ok
					and int(m.drops_landed_right) == 3000 and absf(float(m.drops_rtp) - 0.94) < 0.1
					and m.held == P.COST and m.chips_after_bet == 1000 - P.COST and m.flying == 1
					and m.cam_falling == "pegdrop" and m.ball_on_board and m.paid_right and m.cam_after_land == "pegdrop/look"
					and m.bet_now == 100 and m.force_held == 100 and m.force_paid == 1000 - 100 + 100 * 10
					and m.two_flying == 2 and m.cam_two == "pegdrop" and m.cam_walked_off == "" and m.still_flying > 0 and m.two_paid
					and m.client_misfits == 0 and m.server_misfits == 0 and int(m.drawn_max) >= 2)
			elif tt > 25.0:
				m["two_stuck"] = true
				_report(false)


# ------------------------------------------------------------------ casino_cards (blackjack's cards on the felt)
# Sit at Grandma's table, bet, play a hand: the cards slide out of the shoe (still moving just after the
# deal), land on your spot and Grandma's with the right faces, her hole card face down; a hit slides out a
# third card; at the pay-out her hole card has turned over; the next betting round sweeps every card away.
# The camera frames the table while you're seated and is given back when you stand.

var _cc := {}


func _bj_cards_ok(B, i: int, cards: Array) -> bool:
	for k in cards.size():
		var c = B._cards.get(("d%d" % k) if i >= B.SEATS else ("s%d_%d" % [i, k]))
		if c == null or c.busy() or int(c.face) != int(cards[k]):
			return false
		if c.global_position.distance_to(B.card_xf(i, k, cards.size()).origin) > 0.01:
			return false
	return true


func _casino_cards() -> void:
	var B = casino.tables.blackjack
	if at(0.3):
		casino.wallet(1).chips = 1000
		mode.respawn(me, B.seat_pos(2) + Vector3(0, 1.0, 0))
		_cc = {"t": 0.0, "st": "sit"}
		return
	if t < 0.35:
		return
	_cc.t = float(_cc.t) + 1.0 / 60.0
	var cards: Dictionary = B._cards
	var h: Dictionary = B.hands.get(2, {})
	match str(_cc.st):
		"sit":
			if _cc.t > 0.3 and _cc.t < 0.35 and not m.has("seated"):
				m["presses"] = []
				for b in ["s2.k2", "s2.k5", "s2.play"]:   # type 25, PLAY
					m.presses.append(bp("blackjack", b))
				m["rej"] = casino.stats.rejected.duplicate()
				m["seated"] = int(B.claims.get(2, 0)) == 1 and casino.held_on("blackjack", 1) == 25
			elif _cc.t > 0.4 and B.phase != "bets":
				_cc.st = "hand"
				_cc.t = 0.0
				m["deal_animates"] = cards.values().filter(func(c): return c.busy()).size()
				m["skipped_play"] = B.phase != "play"   # a blackjack, or Grandma peeked one
			elif _cc.t > 20.0:
				m["no_deal"] = true
				_report(false)
		"hand":
			if _cc.t > 2.5 and not m.has("landed"):
				m["cards_on_felt"] = cards.size()
				# (a blackjack or Grandma's peek skips straight to her turn: her hole card is up and she may have drawn)
				m["landed"] = _bj_cards_ok(B, 2, h.cards) and _bj_cards_ok(B, B.SEATS, [B.dealer[0], -1] if B.phase == "play" else B.dealer)
				var hole = cards.get("d1")
				m["hole_down"] = hole != null and (m.skipped_play or int(hole.face) == -1)
				m["zoomed"] = game.rig.override_xf != null
				m["total_label"] = (B._totals[2] as Label3D).text
				if B.phase == "play" and not h.done:
					_cc["hit"] = (h.cards as Array).size() + 1
					m["hit_press"] = bp("blackjack", "s2.hit")
			elif m.has("landed") and not m.has("hit_card") and _cc.t > 3.5:
				m["hit_card"] = not _cc.has("hit") or ((h.cards as Array).size() == int(_cc.hit) and _bj_cards_ok(B, 2, h.cards))
				if B.phase == "play" and not h.done:
					bp("blackjack", "s2.stand")
			elif B.phase == "show" and not _cc.has("show"):
				_cc["show"] = _cc.t
			elif _cc.has("show") and not m.has("hole_up") and _cc.t > float(_cc.show) + 2.0:
				m["hole_up"] = _bj_cards_ok(B, B.SEATS, B.dealer) and cards.size() == B.dealer.size() + (h.cards as Array).size()
				m["dealer_label"] = (B._totals[B.SEATS] as Label3D).text
			elif m.has("hole_up") and B.phase == "bets" and not _cc.has("bets"):
				_cc["bets"] = _cc.t
			elif _cc.has("bets") and not m.has("swept") and _cc.t > float(_cc.bets) + 1.5:
				m["swept"] = cards.is_empty() and B.get_children().filter(func(n): return n.get_script() == B.Card).is_empty()
				mode.respawn(me, L.at(Vector3(-8.0, 1.0, -3.0)))   # walk away: the place and the camera are given up
				_cc["up"] = _cc.t
			elif m.has("swept") and _cc.t > float(_cc.up) + 0.5:
				m["unzoomed"] = game.rig.override_xf == null
				m["left_place"] = not B.claims.has(2)
				m["leaks"] = B.leaks
				m["card_sounds"] = B.Card.sounds   # (cards.gd: a slide per deal, a snap per flip, a shove per sweep)
				_report(m.seated and m.deal_animates >= 3 and m.landed and m.hole_down and m.zoomed and m.total_label != "" and m.hit_card
					and m.hole_up and m.dealer_label.begins_with("Grandma: ") and m.swept and m.unzoomed and m.left_place and m.leaks == 0
					and int(m.card_sounds) >= 8)   # (4+ deals, the hole card flip, 4+ sweeps)
			elif _cc.t > 60.0:
				m["stuck"] = B.phase
				_report(false)


## --lab=casino_bj_show (not in lab.sh; never quits, for screenshots): a staged hand at Grandma's table with
## all five spots dealt (a blackjack, a bust, a three-card hand...). No one is seated and nothing is paid:
## the hand never times out. --bj-hold=play stops before Grandma turns her hole card.
func _casino_bj_show() -> void:
	var B = casino.tables.blackjack
	var hold := "show"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--bj-hold="):
			hold = a.substr(10)
	if at(0.5):
		mode.respawn(me, L.at(L.BJ + Vector3(3.5, 1.0, 4.0)))
		var demo := [[12, 13], [34, 45], [24, 41], [9, 18], [29, 39]]   # K♠A♥, 9♦7♣, Q♥3♣, 10♠6♥, 4♦A♣
		var bets := [25, 50, 10, 100, 25]
		B.hands = {}
		for i in demo.size():
			B.hands[i] = {"pid": 0, "cards": demo[i], "bet": bets[i], "done": i == 0, "dbl": false, "t": 9999.0}
		B.dealer = [19, 35]   # 7♥ and (face down) 10♦
		B.phase = "play"
		B.timer = 9999.0
		B._dirty = true
	if at(2.5):
		B.hands[2].cards.append(4)    # 5♠: 18
		B.hands[3].cards.append(47)   # 9♣: bust
		B.hands[3].done = true
		B._dirty = true
	if at(3.5) and hold == "show":
		B.phase = "show"
		B.timer = 9999.0
		B._dirty = true


# ------------------------------------------------------------------ casino_buttons (the machine-button framework)
# The hover ray picks the right button from real camera poses (a machine's vantage, and an orbit camera solved
# with CameraRig.view) and nothing past reach or behind a wall; the server refuses presses from too far, with
# no line of sight, on a disabled button (someone else's machine, SPIN mid-spin) and over the rate limit; the
# keypad types, clears, presets and clamps to MIN / MAX / your chips, mirrors to the client, and an invalid
# bet doesn't spin; then a whole Big Spin and a whole blackjack hand are played with nothing but button presses.

const CameraRig = preload("res://scripts/camera_rig.gd")
var _bt := {}


func _pick(o: Vector3, dir: Vector3, body: Vector3) -> String:
	var B = casino.btn
	var ex: Array = []
	for p in game.players_by_peer.values():
		ex.append(p.get_rid())
	return str(B.pick(get_world_3d().direct_space_state, o, dir, body, ex).get("key", ""))


## Yaw / pitch for the orbit camera (CameraRig.view) following `body` so its crosshair ray passes through `at`.
func _orbit_at(body: Vector3, at: Vector3, arm: float) -> Array:
	# (the crosshair ray always passes through the rig's pivot, 0.9 m over the body when looking down)
	var f: Vector3 = (at - (body + Vector3.UP * 0.9)).normalized()
	return CameraRig.view(body, atan2(-f.x, -f.z), rad_to_deg(asin(f.y)), arm)


func _casino_buttons() -> void:
	var S = casino.tables.slots
	var Wh = casino.tables.spin
	var B = casino.tables.blackjack
	var BT = casino.btn
	var w: Dictionary = casino.wallet(1)
	var front := L.slot_pos(1) + Vector3(1.6, 1.0, 0)
	if at(0.3):
		w.chips = 1000
		w.earned = 10
		mode.respawn(me, front)
		_bt = {"st": "hover", "t": 0.0}
		return
	if t < 0.5:
		return
	_bt.t = float(_bt.t) + 1.0 / 60.0
	var tt := float(_bt.t)
	match str(_bt.st):
		"hover":
			if tt < 0.1:
				return
			var body: Vector3 = me.global_position
			var vant: Vector3 = S.focus_xf(me).xf.origin if S.focus_xf(me) is Dictionary else L.slot_pos(1) + Vector3(1.75, 1.78, 0)
			var k5: Vector3 = BT.pos_of("slots|m1.k5")
			var sp: Vector3 = BT.pos_of("slots|m1.spin")
			var hv := {}
			hv["vantage_k5"] = _pick(vant, k5 - vant, body)
			hv["vantage_spin"] = _pick(vant, sp - vant, body)
			hv["vantage_reels"] = _pick(vant, L.slot_pos(1) + Vector3(0.4, 1.32, 0) - vant, body)
			var ov: Array = _orbit_at(body, BT.pos_of("slots|m1.k9"), 4.0)
			hv["orbit_k9"] = _pick(ov[0], ov[1], body)
			hv["far_body"] = _pick(vant, k5 - vant, body + Vector3(4.5, 0, 0))   # same ray, you're 4.5 m away: out of reach
			var wall := Build.collider(casino, Vector3(0.05, 2.0, 2.0), L.slot_pos(1) + Vector3(1.3, 1.0, 0))
			wall.name = "LabWall"
			_bt["wall"] = wall
			m["hover"] = hv
			_bt.st = "wall"
			_bt.t = 0.0
		"wall":
			if tt > 0.1 and not m.has("refused"):
				var body: Vector3 = me.global_position
				var vant := L.slot_pos(1) + Vector3(1.75, 1.78, 0)
				var rf := {}
				rf["hover_behind_wall"] = _pick(vant, BT.pos_of("slots|m1.k5") - vant, body)
				rf["sight"] = bp("slots", "m1.k5")
				(_bt.wall as Node).queue_free()
				m["refused"] = rf
			elif tt > 0.25 and not _bt.has("far"):
				_bt["far"] = true
				mode.respawn(me, front + Vector3(3.5, 0, 0))
			elif tt > 0.4 and not m.refused.has("range"):
				m.refused["range"] = bp("slots", "m1.k5")
				mode.respawn(me, front)
			elif tt > 0.55 and not m.refused.has("unknown"):
				var rf: Dictionary = m.refused
				rf["unknown"] = bp("slots", "m1.nope")
				# someone else's machine: a dummy takes machine 2 first
				_y = game.spawn("player", L.slot_pos(2) + Vector3(1.6, 1.0, 0), {"peer": 904, "name": "Dummy", "color": Color.GRAY})
				casino.wallet(904).chips = 500
			elif tt > 0.7 and not m.refused.has("other"):
				var rf: Dictionary = m.refused
				BT._rate.clear()
				rf["dummy_takes"] = BT.use(904, "slots", "m2.k1")
				rf["other"] = bp("slots", "m2.spin")
				# the rate limit: 12 presses in one second, 8 go through
				BT._rate.clear()
				var got: Array = []
				for i in 12:
					got.append(BT.use(1, "slots", "m1.k1"))
				rf["rate"] = "%d ok, then %s" % [got.count(""), got[-1]]
				_bt.st = "keypad"
				_bt.t = 0.0
		"keypad":
			var kp = S.kps[1]
			var kv := {}
			var seq := func(keys: Array) -> int:
				for k in keys:
					bp("slots", "m1." + k)
				return kp.value(1)
			kv["typed_15"] = seq.call(["kC", "k1", "k5"])
			kv["fresh_after_preset"] = seq.call(["pMIN", "k3", "k0"])   # MIN, then typing starts a new number: 30
			kv["clear"] = seq.call(["kC"])
			kv["capped_000"] = seq.call(["k5", "k000"])                  # 5000 > MAX: 100
			kv["capped_digits"] = seq.call(["kC", "k9", "k9", "k9"])      # 999 > MAX: 100
			kv["min"] = seq.call(["pMIN"])
			kv["quarter"] = seq.call(["pQ"])     # 1,000 chips: a quarter of MAX (100) = 25
			kv["half"] = seq.call(["pH"])
			kv["all"] = seq.call(["pALL"])
			kv["mirrored"] = int(kp.shown) == kp.value(1)
			w.chips = 30
			kv["all_poor"] = seq.call(["pALL"])  # 30 chips: ALL = 30
			kv["quarter_poor"] = seq.call(["pQ"])   # 30 / 4 < MIN: MIN
			kv["invalid_low"] = [seq.call(["kC", "k5"]), kp.ok(1, casino.chips_of(1))]   # under MIN: invalid
			kv["led_invalid"] = kp.led == null or str(kp.led.text) == "Invalid"
			var before: int = casino.chips_of(1)
			kv["invalid_spin"] = bp("slots", "m1.spin")
			kv["no_bet_taken"] = casino.chips_of(1) == before and not S.machines[1].spin
			kv["too_rich"] = [seq.call(["kC", "k5", "k0"]), kp.ok(1, casino.chips_of(1))]   # 50 > 30 chips
			kv["pure"] = [kp.apply(0, "k7", 10, 100, 1000), kp.apply(7, "k000", 10, 100, 1000), kp.apply(55, "pH", 10, 100, 40), kp.valid(9, 10, 100, 1000), kp.valid(10, 10, 100, 1000)]
			w.chips = 1000
			m["keypad"] = kv
			mode.respawn(me, Wh.stand_pos() + Vector3(1.2, 0.1, 0))
			_bt.st = "spin"
			_bt.t = 0.0
		"spin":
			if tt > 0.3 and not _bt.has("spun"):
				_bt["spun"] = true
				var r: Array = []
				for b in ["kC", "k5", "k0", "seg1", "seg0", "spin"]:   # 50 on 4x, 50 on 2x, SPIN
					r.append(bp("spin", b))
				m["spin_presses"] = r
				m["spin_held"] = casino.held_on("spin", 1)
				m["spin_late_bet"] = bp("spin", "seg2")   # betting's closed while it spins
				_bt["c0"] = 1000 - 100
			elif _bt.has("spun") and Wh.phase == "show" and not m.has("spin_paid"):
				var res: int = Wh.result
				var want: int = int(_bt.c0) + (Wh.win_of(res, 50) if res in [0, 1] else 0)
				m["spin_result"] = Wh.SEGS[res][0]
				m["spin_paid"] = casino.chips_of(1) == want
				w.chips = 1000
				mode.respawn(me, B.seat_pos(0) + Vector3(0, 1.0, 0))
				_bt.st = "bj"
				_bt.t = 0.0
			elif tt > 12.0:
				m["spin_stuck"] = Wh.phase
				_report(false)
		"bj":
			var h: Dictionary = B.hands.get(0, {})
			if tt > 0.3 and not _bt.has("bet"):
				_bt["bet"] = true
				var r: Array = []
				for b in ["s0.kC", "s0.k2", "s0.k0", "s0.play"]:
					r.append(bp("blackjack", b))
				m["bj_presses"] = r
				m["bj_held"] = casino.held_on("blackjack", 1)
				m["bj_hit_too_early"] = bp("blackjack", "s0.hit")   # not dealt yet: HIT isn't legal
			elif _bt.has("bet") and B.phase == "play" and not h.is_empty() and not h.done and int(tt * 60.0) % 20 == 0:
				var pts: int = B.Rules.points(h.cards)
				m["bj_action"] = bp("blackjack", "s0.hit" if pts < 12 else "s0.stand")
			elif _bt.has("bet") and B.phase == "show" and not m.has("bj_paid"):
				var cards: Array = h.get("cards", [])
				var pay: int = B.Rules.payout(cards, false, int(h.get("bet", 20)), B.dealer)
				m["bj_cards"] = cards
				m["bj_bet"] = int(h.get("bet", 0))
				m["bj_paid"] = casino.chips_of(1) == 1000 - int(h.get("bet", 0)) + pay
				var hv: Dictionary = m.hover
				var rf: Dictionary = m.refused
				var kv: Dictionary = m.keypad
				var ok: bool = hv.vantage_k5 == "slots|m1.k5" and hv.vantage_spin == "slots|m1.spin" and hv.vantage_reels == "" \
					and hv.orbit_k9 == "slots|m1.k9" and hv.far_body == ""
				ok = ok and rf.hover_behind_wall == "" and rf.sight == "sight" and rf.range == "range" and rf.unknown == "unknown" \
					and rf.dummy_takes == "" and rf.other == "taken" and rf.rate == "8 ok, then rate"
				ok = ok and kv.typed_15 == 15 and kv.fresh_after_preset == 30 and kv.clear == 0 and kv.capped_000 == 100 and kv.capped_digits == 100 \
					and kv.min == 10 and kv.quarter == 25 and kv.half == 50 and kv.all == 100 and kv.mirrored and kv.all_poor == 30 \
					and kv.quarter_poor == 10 and kv.invalid_low == [5, false] and kv.invalid_spin == "" and kv.no_bet_taken and kv.led_invalid \
					and kv.too_rich == [50, false] and kv.pure == [7, 100, 20, false, true]
				ok = ok and m.spin_presses == ["", "", "", "", "", ""] and m.spin_held == 100 and m.spin_late_bet == "disabled" and m.spin_paid
				ok = ok and m.bj_presses == ["", "", "", ""] and m.bj_held == 20 and m.bj_hit_too_early == "disabled" and m.bj_bet >= 20 and m.bj_paid
				# the poker table's console, from its place's vantage: a button picks, the board in the middle doesn't
				var PK = casino.tables.poker
				var pv: Vector3 = L.at(PK.PK + PK.rim(1, 1.35)) + Vector3(0, 2.1, 0)
				var pb: Vector3 = PK.seat_pos(1) + Vector3(0, 1.0, 0)
				m["poker_hover"] = [_pick(pv, BT.pos_of("poker|s1.call") - pv, pb), _pick(pv, BT.pos_of("poker|s1.k7") - pv, pb), _pick(pv, L.at(PK.PK) + Vector3(0, PK.TOP, 0) - pv, pb)]
				ok = ok and m.poker_hover == ["poker|s1.call", "poker|s1.k7", ""]
				m["wave_a"] = ok
				m["wb"] = {}
				_bt.st = WB_STAGES[0]
				_bt.t = 0.0
			elif tt > 40.0:
				m["bj_stuck"] = [B.phase, B.claims, h]
				_report(false)
		_:   # wave B: one stage per table (_wb_<stage>(tt) -> true when done; results in m.wb[stage].ok)
			if call("_wb_" + str(_bt.st), tt):
				var k := WB_STAGES.find(str(_bt.st))
				if k + 1 < WB_STAGES.size():
					_bt.st = WB_STAGES[k + 1]
					_bt.t = 0.0
				else:
					var ok: bool = m.wave_a
					for st in WB_STAGES:
						ok = ok and bool(m.wb.get(st, {}).get("ok", false))
					m["rec_room"] = WingLab.buttons_check(self)   # (the Rec Room's machines: each one's vantage picks its buttons)
					ok = ok and bool(m.rec_room.ok)
					_report(ok)
			elif tt > 40.0:
				m["stuck_at"] = _bt.st
				_report(false)


const WB_STAGES := ["rou", "craps", "derby", "pach", "peg", "bar", "cage"]


## The vantage a table gives my camera now (its focus_xf), and the button a crosshair ray from there to
## button `key` picks (with my body where it is).
func _vantage_pick(tb, key: String) -> String:
	var f = tb.focus_xf(me)
	if not (f is Dictionary):
		return "no vantage"
	var o: Vector3 = (f.xf as Transform3D).origin
	return _pick(o, casino.btn.pos_of(key) - o, me.global_position)


## The prize counter: BUY under the visor trades 5,000 chips for it and puts it on, the same button then takes
## it off; the shades (10,000) are refused with 1,000 chips left (nothing taken).
func _wb_cage(tt: float) -> bool:
	var C = casino.tables.cage
	var r: Dictionary = m.wb.get("cage", {})
	m.wb["cage"] = r
	var e: Dictionary = Net._wallets.get(1, {})
	if tt < 0.02:
		casino.wallet(1).chips = 6000
		if not e.is_empty():
			e.w.owned.erase("dealer_visor")
			e.w.outfit.erase("head")
		mode.respawn(me, C.spot(0) + Vector3(0, 1.0, 0))
	elif tt > 0.3 and not r.has("presses"):
		var p: Array = []
		p.append(bp("cage", "p0"))
		r["owned"] = not e.is_empty() and e.w.owned.has("dealer_visor")
		r["worn"] = "" if e.is_empty() else str(e.w.outfit.get("head", ""))
		r["chips"] = casino.chips_of(1)
		r["hover_p1"] = _vantage_pick(C, "cage|p1")
		p.append(bp("cage", "p0"))
		r["off"] = "x" if e.is_empty() else str(e.w.outfit.get("head", ""))
		r["poor"] = C.trade(1, C.prizes[1])
		r["chips_after"] = casino.chips_of(1)
		r["presses"] = p
		r["ok"] = r.presses == ["", ""] and r.owned and r.worn == "dealer_visor" and r.chips == 1000 and r.off == "" and r.poor == "chips" \
			and r.chips_after == 1000 and r.hover_p1 == "cage|p1"
		return true
	return false


## Earl's: SUDS from its rail button (10 on the tab), the BELL (a round: 10 a head), then cut off: a boozy
## drink is refused (no chips taken), water still pours.
func _wb_bar(tt: float) -> bool:
	var B = casino.bar
	var r: Dictionary = m.wb.get("bar", {})
	m.wb["bar"] = r
	if tt < 0.02:
		casino.wallet(1).chips = 100
		B.tab.erase(1)
		B._queue.clear()
		B.cut.erase(1)
		mode.respawn(me, B.drink_spot(0) + Vector3(0, 1.0, 0))
		_y.global_position = L.at(Vector3(-4.0, 1.0, 4.4))
	elif tt > 0.3 and not r.has("presses"):
		var p: Array = []
		p.append(bp("bar", "d0"))
		r["hover_d1"] = _vantage_pick(B, "bar|d1")
		r["queued"] = B._queue.size()
		B._queue.clear()
		me.global_position = B.bell_spot() + Vector3(0, 1.0, 0)   # (the bell is at the far end of the rail)
		p.append(bp("bar", "bell"))
		r["round"] = B._queue.size()
		B._queue.clear()
		r["presses"] = p
		r["chips"] = casino.chips_of(1)
		r["tab"] = int(B.tab.get(1, 0))
		B.cut[1] = 30.0
		r["cut_order"] = B.order(1, 1)
		r["cut_press"] = bp("bar", "d1")
		r["chips_cut"] = casino.chips_of(1)
		r["water"] = B.order(1, 7)
		B._queue.clear()
		B.cut.erase(1)
		r["ok"] = r.presses == ["", ""] and r.hover_d1 == "bar|d1" and r.queued == 1 and r.round == 1 and r.chips == 80 and r.tab == 20 \
			and r.cut_order == "cut" and r.chips_cut == 80 and r.water == ""
		return true
	return false


## The Peg Drop: keypad 2 5, DROP AT 5 (far right), DROP: a ball goes in over the right of the board, 25 rides;
## the camera follows it; a forced 10x pays 250.
func _wb_peg(tt: float) -> bool:
	var P = casino.tables.pegdrop
	var r: Dictionary = m.wb.get("peg", {})
	m.wb["peg"] = r
	if tt < 0.02:
		casino.wallet(1).chips = 1000
		mode.respawn(me, P.stand_spot() + Vector3(0, 1.0, 0))
	elif tt > 0.3 and not r.has("presses") and casino.tables.pachinko.flying.is_empty():   # (the pachinko stage's last balls land first)
		casino.wallet(1).chips = 1000
		var p: Array = []
		for b in ["kC", "k2", "k5", "at4"]:
			p.append(bp("pegdrop", b))
		r["hover_drop"] = _vantage_pick(P, "pegdrop|drop")
		r["hover_at0"] = _vantage_pick(P, "pegdrop|at0")
		P.force_slot = 3
		p.append(bp("pegdrop", "drop"))
		r["presses"] = p
		r["held"] = casino.held_on("pegdrop", 1)
		r["pos"] = int(P.pos_of.get(1, -1))
	elif r.has("presses") and tt > 1.0 and not r.has("cam"):
		r["cam"] = _cm_cam()
		var b: Dictionary = P.my_ball()
		r["right_side"] = not b.is_empty() and (b.path as PackedVector2Array).size() > 0 and float(b.path[0].x) > P.W * 0.5
	elif r.has("cam") and P.flying.is_empty():
		r["paid"] = casino.chips_of(1) - 1000
		r["ok"] = r.presses == ["", "", "", "", ""] and r.held == 25 and r.pos == 4 and r.hover_drop == "pegdrop|drop" and r.hover_at0 == "pegdrop|at0" \
			and r.cam == "pegdrop" and r.right_side and r.paid == 225
		return true
	return false


## Pachinko: the first press takes cabinet 2 (the dummy's presses there are refused), POWER + / - move the
## knob, FIRE loads the keypad's 3 balls, holding {use} on FIRE keeps firing, 3 NUDGEs tilt it (no FIRE while
## tilted), walking away frees it.
func _wb_pach(tt: float) -> bool:
	var K = casino.tables.pachinko
	var r: Dictionary = m.wb.get("pach", {})
	m.wb["pach"] = r
	var key := "pachinko|c2.fire"
	if tt < 0.02:
		casino.wallet(1).chips = 1000
		mode.respawn(me, K.spot(2) + Vector3(0, 1.0, 0))
		_y.global_position = K.spot(2) + Vector3(0.3, 1.0, 0.8)
	elif tt > 0.3 and not r.has("presses"):
		var p0: float = K.cabs[2].power
		var p: Array = []
		for b in ["c2.kC", "c2.k3", "c2.pp", "c2.pp", "c2.pm"]:
			p.append(bp("pachinko", b))
		r["power_up"] = snappedf(float(K.cabs[2].power) - p0, 0.01)
		r["owner"] = int(K.cabs[2].pid)
		casino.btn._rate.clear()
		r["other"] = casino.btn.use(904, "pachinko", "c2.fire")
		r["hover_fire"] = _vantage_pick(K, key)
		_x = K.st.balls
		p.append(bp("pachinko", "c2.fire"))
		r["presses"] = p
	elif r.has("presses") and tt > 2.6 and not r.has("fired"):
		r["fired"] = K.st.balls - int(_x)   # 3 balls, 0.5 s apart
		_x = K.st.balls
	elif r.has("fired") and tt < 4.6:
		casino.btn._set_hover(1, key)   # hold {use} on FIRE
		game.inputs[1] = {"m": Vector2.ZERO, "b": 8}
	elif r.has("fired") and not r.has("held"):
		casino.btn._set_hover(1, "")
		r["held"] = K.st.balls - int(_x)   # ~4 balls in 2 s
		var n: Array = []
		for k in 3:
			n.append(bp("pachinko", "c2.nudge"))
		r["nudges"] = n
		r["tilt"] = float(K.cabs[2].tilt) > 0.0
		r["fire_tilted"] = bp("pachinko", "c2.fire")
		mode.respawn(me, L.at(Vector3(-8.0, 1.0, -3.0)))   # walk away
	elif r.has("held") and tt > 5.0:
		r["freed"] = int(K.cabs[2].pid) == 0
		r["ok"] = r.presses == ["", "", "", "", "", ""] and r.power_up == 0.05 and r.owner == 1 and r.other == "taken" and r.hover_fire == key \
			and r.fired == 3 and int(r.held) >= 3 and r.nudges == ["", "", ""] and r.tilt and r.fire_tilted == "disabled" and r.freed
		K.cabs[2].tilt = 0.0
		return true
	return false


## Snail Derby: 40 on snail 1 and 10 on snail 6 from the console, hover from its vantage, no bets once
## they're off, snail 1 wins and pays its odds.
func _wb_derby(tt: float) -> bool:
	var D = casino.tables.derby
	var r: Dictionary = m.wb.get("derby", {})
	m.wb["derby"] = r
	if tt < 0.02:
		casino.wallet(1).chips = 1000
		D.phase = "bets"
		D.timer = 60.0
		mode.respawn(me, D.con_spot() + Vector3(0, 1.0, 0))
	elif tt > 0.3 and not r.has("presses"):
		var p: Array = []
		for b in ["kC", "k4", "k0", "s0", "kC", "k1", "k0", "s5"]:
			p.append(bp("derby", b))
		r["presses"] = p
		r["held"] = casino.held_on("derby", 1)
		r["hover_s3"] = _vantage_pick(D, "derby|s3")
		r["hover_k5"] = _vantage_pick(D, "derby|k5")
		D.timer = 0.01
	elif r.has("presses") and D.phase == "race" and not r.has("late"):
		r["late"] = bp("derby", "s1")
		D._resolve(0)
		r["paid"] = casino.chips_of(1) - (1000 - 50)
		r["want"] = 40 * (int(D.odds[0]) + 1)
		r["ok"] = r.presses == ["", "", "", "", "", "", "", ""] and r.held == 50 and r.hover_s3 == "derby|s3" and r.hover_k5 == "derby|k5" \
			and r.late == "disabled" and r.paid == r.want
		return true
	return false


## Craps: PASS from console 0's buttons, ROLL makes me the shooter (the dice really fly: Dale's tray throws
## them); the dummy can't ROLL my dice, nor bet while a point is on; I walk away, the dice are anyone's.
func _wb_craps(tt: float) -> bool:
	var C = casino.tables.craps
	var r: Dictionary = m.wb.get("craps", {})
	m.wb["craps"] = r
	if tt < 0.02:
		casino.wallet(1).chips = 1000
		C.point = 0
		C.shooter = 0
		C.roll = null
		C._home_t = -1.0
		C._go_home(C._dice())
		mode.respawn(me, C.con_spot(0) + Vector3(0, 1.0, 0))
		_y.global_position = C.con_spot(1) + Vector3(0, 1.0, 0)
	elif tt > 0.3 and not r.has("presses"):
		var p: Array = []
		for b in ["c0.kC", "c0.k2", "c0.k5", "c0.pass"]:
			p.append(bp("craps", b))
		r["hover_roll"] = _vantage_pick(C, "craps|c0.roll")
		p.append(bp("craps", "c0.roll"))
		r["presses"] = p
		r["held"] = casino.held_on("craps", 1)
		r["shooter"] = C.shooter
		r["flying"] = C.roll != null
		casino.btn._rate.clear()
		r["other_roll_flying"] = casino.btn.use(904, "craps", "c1.roll")
	elif r.has("presses") and C.roll == null and not r.has("after") and casino.held_on("craps", 1) > 0 and C.point == 0 and int(r.get("rerolls", 0)) < 6 and C.shooter == 1:
		r["rerolls"] = int(r.get("rerolls", 0)) + 1   # (a NO ROLL / off the table: the shooter rolls again)
		bp("craps", "c0.roll")
	elif r.has("presses") and C.roll == null and not r.has("after"):
		r["after"] = [C.st.rolls, C.st.no_roll, C.st.off]
		casino.btn._rate.clear()
		r["other_roll"] = casino.btn.use(904, "craps", "c1.roll")   # my dice
		r["late_bet"] = bp("craps", "c0.pass") if C.point != 0 else "disabled"   # (a point is on: no bets; come-out decided: fine)
		r["settled_or_point"] = casino.held_on("craps", 1) == 0 or C.point != 0
		mode.respawn(me, L.at(Vector3(-4.0, 1.0, 4.4)))   # walk away
	elif r.has("after") and tt > 0.3 and not r.has("free"):
		if C.shooter == 0:
			casino.btn._rate.clear()
			r["free"] = casino.btn.use(904, "craps", "c1.roll")   # now anyone can
	elif r.has("free") and C.roll == null:
		r["ok"] = r.presses == ["", "", "", "", ""] and r.held == 25 and r.shooter == 1 and r.flying and r.hover_roll == "craps|c0.roll" \
			and r.other_roll_flying == "disabled" and r.other_roll == "disabled" and r.late_bet == "disabled" and r.settled_or_point and r.free == ""
		C.shooter = 0
		C.point = 0
		casino.refund("craps")
		return true
	return false


## Roulette: a 10 bet on 18 from console 0, SPIN NOW (only with a bet down, only once), hover from the
## console's vantage, no bets while it spins, 18 comes in and pays 180.
func _wb_rou(tt: float) -> bool:
	var R = casino.tables.roulette
	var r: Dictionary = m.wb.get("rou", {})
	m.wb["rou"] = r
	if tt < 0.02:
		casino.wallet(1).chips = 1000
		R.timer = -1.0
		R.phase = "bets"
		mode.respawn(me, R.con_spot(0) + Vector3(0, 1.0, 0))
	elif tt > 0.3 and not r.has("presses"):
		var p: Array = []
		for b in ["c0.kC", "c0.k1", "c0.k0", "c0.n18"]:
			p.append(bp("roulette", b))
		r["presses"] = p
		r["held"] = casino.held_on("roulette", 1)
		casino.btn._rate.clear()
		_y.global_position = R.con_spot(0) + Vector3(0.5, 1.0, 0.2)
		r["other_spin"] = casino.btn.use(904, "roulette", "c0.spin")   # no bet of theirs: no
		r["spin_now"] = bp("roulette", "c0.spin")
		r["timer"] = snappedf(R.timer, 0.1)
		r["spin_twice"] = bp("roulette", "c0.spin")
		r["hover_n18"] = _vantage_pick(R, "roulette|c0.n18")
		r["hover_red"] = _vantage_pick(R, "roulette|c0.red")
	elif R.phase == "spin" and not r.has("late"):
		R.pocket = 18
		r["late"] = bp("roulette", "c0.red")
	elif R.phase == "show" and r.has("late"):
		r["paid"] = casino.chips_of(1) - 1000
		r["ok"] = r.presses == ["", "", "", ""] and r.held == 10 and r.other_spin == "taken" and r.spin_now == "" and float(r.timer) <= 3.0 \
			and r.spin_twice == "disabled" and r.hover_n18 == "roulette|c0.n18" and r.hover_red == "roulette|c0.red" and r.late == "disabled" and r.paid == 170
		return true
	return false

# ------------------------------------------------------------------ casino_poker (the poker table: casino/poker_lab.gd)

var _pkr = null


func _casino_poker() -> void:
	if _pkr == null:
		_pkr = load("res://scripts/lobby/casino/poker_lab.gd").new(self)
	_pkr.tick()


# ------------------------------------------------------------------ casino_load (12 bots everywhere, 5 minutes)

const LOAD_TIME := 300.0
var _ld := {}


func _casino_load() -> void:
	if at(0.3):
		Engine.time_scale = 1.0
		casino.count_bytes = true
		_ld = {"bots": [], "t": 0.0, "ent0": game.entities.size(), "max_ent": 0, "max_casino_ent": 0, "saves0": casino.stats.saves, "peg_stuck": 0}
		mode.respawn(me, L.at(Vector3(0, 1.0, 4.4)))
		for k in 12:
			var pid := 910 + k
			var b = game.spawn("player", L.at(Vector3(-4 + k * 0.6, 1.0, 3.5)), {"peer": pid, "name": "Bot%d" % k, "color": Color.from_hsv(k / 12.0, 0.6, 0.9)})
			_ld.bots.append(pid)
			casino.wallet(pid).chips = 100000
		return
	if t < 0.5:
		return
	_ld.t = float(_ld.t) + 1.0 / 60.0
	var S = casino.tables.slots
	var K = casino.tables.pachinko
	var P = casino.tables.pegdrop
	var R = casino.tables.roulette
	for k in 12:
		var pid: int = _ld.bots[k]
		var b = game.players_by_peer.get(pid)
		if b == null:
			continue
		var bt := 0
		var phase := fmod(float(_ld.t) + k * 0.37, 2.0)
		match k:
			0, 1, 2, 3:   # slots on repeat (their SPIN / lever buttons, through the server path)
				if S.near_machine(b.global_position) != k:
					mode.respawn(b, L.stool_pos(k) + Vector3(0.15, 1.0, 0))
				if phase < 0.1 and not S.machines[k].spin:
					casino.btn._rate.erase(pid)
					casino.btn.use(pid, "slots", "m%d.%s" % [k, "spin" if k % 2 == 0 else "lever"])
			4, 5, 6:      # pachinko: ALL (40 balls) and FIRE whenever the tray runs dry
				if b.global_position.distance_to(K.spot(k - 4)) > 0.8:
					mode.respawn(b, K.spot(k - 4) + Vector3(0, 1.0, 0))
				if int(K.cabs[k - 4].get("queue", 0)) == 0 and phase < 0.1:
					casino.btn._rate.erase(pid)
					casino.btn.use(pid, "pachinko", "c%d.pALL" % (k - 4))
					casino.btn.use(pid, "pachinko", "c%d.fire" % (k - 4))
			7, 8, 9:      # the peg drop: a ball every 2 s each, from DROP AT 1 / 3 / 5
				if b.global_position.distance_to(P.stand_spot()) > 1.2:
					mode.respawn(b, P.stand_spot() + Vector3(-0.6 + (k - 7) * 0.6, 1.0, 0.1))
				if phase < 0.02:
					casino.btn._rate.erase(pid)
					casino.btn.use(pid, "pegdrop", "at%d" % ((k - 7) * 2))
					casino.btn.use(pid, "pegdrop", "drop")
			10:           # roulette: a bet button at console 2 now and then
				if R.at_console(b.global_position) != 2:
					mode.respawn(b, R.con_spot(2) + Vector3(0, 1.0, 0))
				if phase < 0.02:
					casino.btn._rate.erase(pid)
					casino.btn.use(pid, "roulette", "c2." + ["red", "black", "odd", "n%d" % randi_range(0, 18)][randi() % 4])
			11:           # the bar: drinks
				if b.global_position.distance_to(casino.bar.drink_spot(0)) > 2.0:
					mode.respawn(b, casino.bar.drink_spot(0) + Vector3(0, 1.0, 0))
				if phase < 0.02:
					casino.btn._rate.erase(pid)
					casino.btn.use(pid, "bar", "d0")
		game.inputs[pid] = {"m": Vector2.ZERO, "b": bt}
	var ce := 0
	for e in game.entities.values():
		if is_instance_valid(e) and str(e.get_meta("zone", "")) == "casino" and not e.has_meta("is_player"):
			ce += 1
	_ld.max_ent = maxi(int(_ld.max_ent), game.entities.size())
	_ld.max_casino_ent = maxi(int(_ld.max_casino_ent), ce)
	for e in game.entities.values():   # snapshot records for casino props that moved (36 B each, 30 Hz)
		if is_instance_valid(e) and str(e.get_meta("zone", "")) == "casino" and not e.has_meta("is_player") and e.linear_velocity.length() > 0.01:
			casino.sent_bytes += 18
	for f in P.flying:
		if float(f.land) - P._now > P.MAX_T + 1.0:
			_ld.peg_stuck = int(_ld.peg_stuck) + 1
	if float(_ld.t) >= LOAD_TIME:
		var players: int = mode.players().size()
		m["sim_seconds"] = LOAD_TIME
		m["players"] = players
		m["casino_entities_max"] = _ld.max_casino_ent
		m["entities_max"] = _ld.max_ent
		m["rpc_bytes_per_player_s"] = snappedf(float(casino.sent_bytes) / LOAD_TIME, 1.0)
		m["bytes_by_rpc"] = casino.by_method
		m["wallet_writes_per_s"] = snappedf(float(casino.stats.saves - int(_ld.saves0)) / LOAD_TIME, 0.01)
		m["slot_spins"] = S.st.spins
		m["pachinko_balls"] = K.st.balls
		m["peg_drops"] = P.st.drops
		m["peg_landed"] = P.st.landed
		m["peg_max_ride_s"] = P.st.max_ride
		m["peg_stuck"] = _ld.peg_stuck
		m["roulette_spins"] = R.st.spins
		m["served"] = casino.bar.st.served
		var ok: bool = int(_ld.max_casino_ent) <= 8 and float(m.rpc_bytes_per_player_s) < 8192.0 and int(_ld.peg_stuck) == 0 \
			and S.st.spins > 100 and K.st.balls > 500 and P.st.drops > 10 and float(m.wallet_writes_per_s) < 3.0
		_report(ok)


# ------------------------------------------------------------------ casino_pay (every winning bet pays)
## Real bets, placed the way players place them (the machine buttons, pressed by id), then a win, in every
## game that takes bets: the server wallet must go up by stake x payout, and what the client sees (the casino
## HUD state and the wallet copy the server sends) must follow. Roulette: I bet and walk away (the 0.9.2 bug
## was your own feet dragging your chip off the floor mat), then a second player slaps and grabs round the
## table and bets at my console: my bets must not change. The same
## player slapping my pachinko cabinet must not tilt it.
## (Slots: casino_tables checks a pull pays; the slots are being redesigned separately.)

var _pay := {}


func _pay_stage(st: String) -> void:
	_pay.st = st
	_pay.t = 0.0
	_pay.i = 0


## A game's result: server chips vs want now; the client's copies a moment later (pachinko saves on
## the casino's 5 s debounce, so its wallet copy is checked after that; its file isn't (labs used to share
## one wallets dir; it's per port now, user://wallets_lab_<port>/, see Wallet.lab_tag()).
func _pay_got(game_id: String, want: int, wait := 0.6) -> void:
	m[game_id] = {"want": want, "got": casino.chips_of(1)}
	_pay["check"] = [game_id, wait]


func _casino_pay() -> void:
	var R = casino.tables.roulette
	var W = casino.tables.spin
	var D = casino.tables.derby
	var C = casino.tables.craps
	var P = casino.tables.pegdrop
	var B = casino.tables.blackjack
	var K = casino.tables.pachinko
	var w: Dictionary = casino.wallet(1)
	if at(0.3):
		w.earned = 10
		_pay = {"st": "derby", "t": 0.0, "i": 0}
	if t < 0.4:
		return
	if _pay.has("check"):   # (the next stage waits)
		var ck: Array = _pay.check
		ck[1] = float(ck[1]) - 1.0 / 60.0
		if float(ck[1]) <= 0.0:
			_pay.erase("check")
			var r: Dictionary = m[ck[0]]
			r["hud"] = int(casino.me.get("chips", -1))
			r["wallet_copy"] = int(Net.my_wallet.get("chips", -1))
			r["file"] = int(Net.Wallet.load_wallet(Net._wallets[1].key).chips)
		return
	_pay.t = float(_pay.t) + 1.0 / 60.0
	var tt := float(_pay.t)
	match str(_pay.st):
		"derby":   # a chip on every snail; the race goes to snail 2
			if tt < 0.02 and int(_pay.i) == 0:
				w.chips = 1000
				D.timer = 60.0
			var i := int(_pay.i)
			if i < D.N:
				if tt < 0.05:
					mode.respawn(me, D.con_spot() + Vector3(0, 1.0, 0))
				elif tt > 0.3 and tt < 0.32:
					if i == 0:
						for b in ["kC", "k2", "k5"]:
							bp("derby", b)
					bp("derby", "s%d" % i)
				elif tt > 0.45:
					_pay.i = i + 1
					_pay.t = 0.03
			else:
				m["derby_held"] = casino.held_on("derby", 1)
				D._resolve(2)
				_pay_got("derby", 1000 - 25 * D.N + 25 * (int(D.odds[2]) + 1))
				_pay_stage("craps")
		"craps":   # PASS on the come-out roll (console 1's buttons), then a 7
			if tt < 0.02:
				w.chips = 1000
				C.point = 0
				mode.respawn(me, C.con_spot(1) + Vector3(0, 1.0, 0))
			elif tt > 0.4 and tt < 0.42:
				for b in ["c1.kC", "c1.k2", "c1.k5", "c1.pass"]:
					bp("craps", b)
			elif tt > 0.6:
				m["craps_held"] = casino.held_on("craps", 1)
				C._pay(C.decide(0, 7))
				_pay_got("craps", 1000 + 25)
				_pay_stage("roulette")
		"roulette":   # RED, then 5, from console 1's buttons; then I walk away and a second player bets and slaps round the table
			if tt < 0.02:
				w.chips = 1000
				mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 0))
			elif tt > 0.4 and tt < 0.42:
				for b in ["c1.kC", "c1.k2", "c1.k5", "c1.red", "c1.n5"]:
					bp("roulette", b)
				_pay["mine"] = R.bets.duplicate(true)
			elif tt > 0.6 and tt < 0.62:
				mode.respawn(me, L.at(Vector3(-4.0, 1.0, 4.4)))   # walk away: my bets stay
				_y = game.spawn("player", R.con_spot(1) + Vector3(0.3, 1.0, 0), {"peer": 903, "name": "Cousin", "color": Color.ORANGE})
				casino.wallet(903).chips = 100
			elif tt > 0.9 and tt < 2.5:
				game.inputs[903] = {"m": Vector2.ZERO, "b": 4 if int(tt * 60.0) % 2 == 0 else 2}   # slap, grab, slap, grab...
				if tt > 1.5 and tt < 1.52:
					casino.btn._rate.erase(903)
					casino.btn.use(903, "roulette", "c1.n7")   # and a chip of their own, at the console I used
			elif tt > 2.5 and int(_pay.i) == 0:
				game.inputs[903] = {"m": Vector2.ZERO, "b": 0}
				var sq: Array = []
				var moved := 0.0
				var theirs := 0
				var mine: Array = _pay.mine
				for b in R.bets:
					if int(b.pid) == 1:
						sq.append(str(b.sq))
						var was: Array = mine.filter(func(x): return str(x.sq) == str(b.sq))
						moved = maxf(moved, 0.0 if was.size() == 1 and int(was[0].amt) == int(b.amt) else 1.0)
					elif int(b.pid) == 903:
						theirs += 1
				m["roulette_squares"] = sq
				m["roulette_moved_by_other"] = snappedf(moved, 0.001)
				m["roulette_other_tokens"] = theirs
				m["roulette_walked_off"] = R.at_console(me.global_position) == -1 and casino.held_on("roulette", 1) == 50
				_pay.i = 1
				R.timer = 0.01
			elif int(_pay.i) == 1 and R.phase == "spin":
				_pay.i = 2
				R.pocket = 5   # red, odd, 1-9
			elif int(_pay.i) == 2 and R.phase == "show":
				_pay_got("roulette", 1000 - 50 + 25 * 18 + 25 * 2)
				mode.respawn(_y, L.at(Vector3(-2.0, 1.0, 4.4)))   # (out of the way)
				_pay_stage("spin")
		"spin":   # 25 on every segment (one of them has to win) from the stand's buttons, then its SPIN
			if tt < 0.02 and int(_pay.i) == 0:
				w.chips = 1000
				mode.respawn(me, W.stand_pos() + Vector3(1.2, 0.1, 0))
			var i := int(_pay.i)
			var pads: int = W.SEGS.size()
			if i < pads:
				if tt > 0.3 and tt < 0.32:
					if i == 0:
						for b in ["kC", "k2", "k5"]:
							bp("spin", b)
					bp("spin", "seg%d" % i)
				elif tt > 0.45:
					_pay.i = i + 1
					_pay.t = 0.03
			elif i == pads:
				m["spin_held"] = casino.held_on("spin", 1)
				_pay.i = i + 1
				_pay.t = 0.03
			elif i == pads + 1 and tt > 0.3:
				bp("spin", "spin")
				_pay.i = i + 1
				_pay["released"] = tt
			elif i == pads + 2 and not m.has("spin_phase"):
				m["spin_phase"] = W.phase   # (the tick after pressing)
			elif W.phase == "show":
				m["spin_s"] = tt - float(_pay.released)
				m["spin_seg"] = W.SEGS[W.result][0]
				var top := ""   # the label under the flapper on the drawn wheel (it's played back on this peer too)
				var ty := -1e9
				if W._disc != null:
					if float(W._c_t) >= 0.0:   # (where the drawn wheel comes to rest: under load physics can run ahead of frames)
						W._c_t = maxf(float(W._c_t), float(W._c_w0) / W.FRICTION)
					W._process(0.0)
					for c in W._disc.get_children():
						if not (c is Label3D):
							continue
						var up: float = ((c as Label3D).global_position - W._disc.global_position).normalized().y   # (closest to straight up)
						if up > ty:
							ty = up
							top = (c as Label3D).text
				m["spin_top_label"] = top
				m["spin_top_ok"] = top == "" or top == str(W.SEGS[W.result][0]) or top == "%dx" % int(W.SEGS[W.result][1])
				_pay_got("spin", 1000 - 25 * pads + W.win_of(W.result, 25))
				_pay_stage("pegdrop")
		"pegdrop":   # drop a ball the server sends into the 10x slot; it pays when it lands
			if tt < 0.02:
				w.chips = 1000
				mode.respawn(me, P.stand_spot() + Vector3(0, 1.0, 0))
			elif tt > 0.4 and tt < 0.42:
				P.force_slot = 3
				for b in ["kC", "k5", "k0", "drop"]:
					bp("pegdrop", b)
			elif tt > 0.7 and not m.has("peg_riding"):
				m["peg_riding"] = P.flying.size() == 1 and int(P.flying[0].slot) == 3 and casino.held_on("pegdrop", 1) == P.COST
			elif m.has("peg_riding") and P.flying.is_empty():
				_pay_got("pegdrop", 1000 - P.COST + P.COST * int(P.PAYS[3]))
				_pay_stage("blackjack")
			elif tt > 15.0:
				m["peg_stuck"] = true
				_report(false)
		"blackjack":   # sit, lock in 25, a 19 against Grandma's 17
			if tt < 0.02 and int(_pay.i) == 0:
				w.chips = 1000
				mode.respawn(me, B.seat_pos(2) + Vector3(0, 1.0, 0))
			elif tt > 0.5 and int(_pay.i) == 0 and B.phase == "bets" and not B.hands.has(2):
				if int(tt * 60.0) % 12 == 0:
					bp("blackjack", "s2.play")   # PLAY: the keypad's 25 (pressed until it takes)
			elif tt > 0.7 and int(_pay.i) == 0 and B.phase == "play":
				_pay.i = 1
				_pay.t = 0.7
				var c0: int = casino.chips_of(1)   # (the 25 is on the felt; an earlier hand may have been a real loss: Grandma peeked a blackjack)
				B.hands[2].cards = [9, 8]   # ten + nine
				B.dealer = [9, 6]           # ten + seven
				B._pay()
				_pay_got("blackjack", c0 + 50)
			elif int(_pay.i) == 1 and tt > 1.0 and tt < 1.02:
				mode.respawn(me, L.at(Vector3(-8.0, 1.0, -3.0)))   # walk away
			elif int(_pay.i) == 1 and tt > 1.2:
				_pay_stage("poker")
			elif tt > 20.0:
				m["bj_stuck"] = [B.phase, B.claims, casino.stats.rejected, me.global_position - L.C]
				_report(false)
		"poker":   # buy in for 500 against a lab player, kings beat queens heads-up, CASH OUT: 520 back
			var PK = casino.tables.poker
			if tt < 0.02 and int(_pay.i) == 0:
				w.chips = 1000
				mode.respawn(me, PK.seat_pos(0) + Vector3(0, 1.0, 0))
				game.spawn("player", PK.seat_pos(2) + Vector3(0, 1.0, 0), {"peer": 913, "name": "Cuz", "color": Color.TEAL})
				casino.wallet(913).chips = 1000
				PK.rig = {"holes": {0: PK.Cards.parse_list("Ks Kh"), 2: PK.Cards.parse_list("Qs Qh")}, "board": PK.Cards.parse_list("2c 7d 9h Jc 3s")}
				_pay.i = 1
			elif int(_pay.i) == 1 and tt > 0.3:
				for b in ["s0.kC", "s0.k5", "s0.k0", "s0.k0", "s0.buyin"]:
					bp("poker", b)
				for b in ["s2.kC", "s2.k5", "s2.k0", "s2.k0", "s2.buyin"]:
					casino.btn._rate.erase(913)
					casino.btn.use(913, "poker", b)
				m["poker_held"] = casino.held_on("poker", 1)
				_pay.i = 2
			elif int(_pay.i) == 2 and PK.stage == "bet" and PK.actor >= 0 and int(tt * 60.0) % 6 == 0:
				var pid: int = 1 if PK.actor == 0 else 913
				var kind: String = "call" if int(PK.options_for(PK.actor).call) > 0 else "check"
				casino.btn._rate.erase(pid)
				casino.btn.use(pid, "poker", "s%d.%s" % [PK.actor, kind])
			elif int(_pay.i) == 2 and PK.stage == "show":
				bp("poker", "s0.cashout")
				_pay_got("poker", 1000 + 20)
				mode.respawn(game.players_by_peer[913], L.at(Vector3(-6.0, 1.0, -1.0)))
				_pay.i = 3
			elif int(_pay.i) == 3:
				mode.respawn(me, L.at(Vector3(-8.0, 1.0, -3.0)))
				_pay_stage("pachinko")
			elif tt > 30.0:
				m["poker_stuck"] = [PK.stage, PK.actor, PK.hand_no]
				_report(false)
		"pachinko":   # fire until a ball pays
			if tt < 0.02:
				w.chips = 1000
				_pay["k0"] = [K.st.balls, K.st.tulips, K.st.fever_catches]
				mode.respawn(me, K.spot(0) + Vector3(0, 1.0, 0))
			elif tt > 0.3 and tt < 0.32:
				for b in ["c0.kC", "c0.k4", "c0.k0"]:   # 40 balls a FIRE
					bp("pachinko", b)
			elif tt > 0.4 and tt < 0.42:
				for k in 4:
					K.nudge(903, 0)   # the cousin slaps my cabinet: no tilt, nothing scattered
				m["pachinko_other_slaps"] = [float(K.cabs[0].tilt), int(K.cabs[0].scatter), (K.cabs[0].slaps as Array).size()]
			elif tt > 0.5 and int(_pay.i) == 0:
				if int(K.cabs[0].queue) == 0:
					bp("pachinko", "c0.fire")
				var k0: Array = _pay.k0
				if K.st.tulips + K.st.fever_catches > int(k0[1]) + int(k0[2]) or tt > 40.0:
					K.cabs[0].queue = 0
					_pay.i = 2   # stop firing; the balls still in the air land first
			elif int(_pay.i) == 2:
				var k0: Array = _pay.k0
				if K.flying.is_empty():
					_pay.i = 1
					var won: int = K.TULIP_PAY * (K.st.tulips - int(k0[1])) + K.FEVER_PAY * (K.st.fever_catches - int(k0[2]))
					m["pachinko_balls"] = K.st.balls - int(k0[0])
					m["pachinko_won"] = won
					_pay_got("pachinko", 1000 - int(m.pachinko_balls) + won, 5.5)
			elif int(_pay.i) == 1:
				var ok := true
				for g in ["derby", "craps", "roulette", "spin", "pegdrop", "blackjack", "poker", "pachinko"]:
					var r: Dictionary = m.get(g, {})
					var good: bool = r.has("got") and int(r.got) == int(r.want) and int(r.get("hud", -1)) == int(r.want) \
						and int(r.get("wallet_copy", -1)) == int(r.want) and (int(r.get("file", -1)) == int(r.want) or g == "pachinko")
					r["ok"] = good
					ok = ok and good
				_pay["ok"] = ok
				_pay_stage("rec_room")
		"rec_room":   # the Rec Room's machines (casino/wing_lab.gd): one winning round each, played with buttons
			if WingLab.pay_tick(self):
				var ok: bool = _pay.ok
				for g in ["hilo", "keno", "climb", "cross", "balloon"]:
					var r: Dictionary = m.get(g, {})
					var good: bool = r.has("got") and int(r.got) == int(r.want) and int(r.get("hud", -1)) == int(r.want) \
						and int(r.get("wallet_copy", -1)) == int(r.want) and int(r.get("file", -1)) == int(r.want)
					r["ok"] = good
					ok = ok and good
				ok = ok and int(m.pachinko_won) > 0 and m.derby_held == 25 * D.N and m.craps_held == 25 and int(m.get("poker_held", 0)) == 500 \
					and m.roulette_squares == ["red", "n5"] and m.roulette_walked_off and m.roulette_moved_by_other == 0.0 \
					and m.roulette_other_tokens == 1 and m.pachinko_other_slaps == [0.0, 0, 0] and m.spin_held == 25 * W.SEGS.size() \
					and m.spin_phase == "spin" and m.peg_riding and m.spin_top_ok and float(m.spin_s) >= 3.9 and float(m.spin_s) <= 5.6
				_report(ok)


# ------------------------------------------------------------------ casino_hints (no floating text + the grab chip)
# 2026-11-29, the owner: "I don't like all the remaining floating text, like the Big Spin info and Grandma's
# blackjack info." No table has a floating key hint any more, nothing in the casino says how to play (no "aim at a
# button", "TYPE A BET...", rules plaques), and the Big Spin, roulette, craps and blackjack have no floating
# (billboard) text left. Aiming at a drink button at Earl's (the bar's PLAY zone, from outside) hides the generic
# "[LMB] grab <mug>" chip; aiming at the mug brings it back.

var _hn := {}
const HOWTO_WORDS := ["aim at", "TYPE A BET, PICK", "TYPE A BET, THEN", "PRESS PLAY", "DEALER STANDS", "NO RAKE", "COME-OUT ROLL ONLY", "PRESS YOUR SNAIL", "{grab}", "(for the audience)"]
const NPC_NAMES := ["AUNT DOT", "COUSIN DALE", "GRANDMA", "UNCLE RICK"]   # (their floating name tags are gone too)


## Every Label3D under a node: [text, billboard?].
func _labels_under(n: Node) -> Array:
	var out: Array = []
	for l in n.find_children("*", "Label3D", true, false):
		out.append([str((l as Label3D).text), (l as Label3D).billboard != BaseMaterial3D.BILLBOARD_DISABLED])
	return out


## Aim the orbit camera's crosshair at a world point (as --aim does for screenshots).
func _aim(pos: Vector3) -> void:
	var cam: Camera3D = get_viewport().get_camera_3d()
	if cam == null or game.rig == null:
		return
	var f := (pos - cam.global_position).normalized()
	game.rig.yaw = atan2(-f.x, -f.z)
	game.rig.pitch = rad_to_deg(asin(f.y))


## Face and aim the host's body at a point (the server's grab pick reads input "a").
func _face_aim(pos: Vector3) -> void:
	me.facing = ((pos - me.global_position) * Vector3(1, 0, 1)).normalized()
	game.inputs[1]["a"] = (pos - (me.global_position + Vector3.UP * 0.6)).normalized()


func _casino_hints() -> void:
	var T: Dictionary = casino.tables
	var bar = T.bar
	var dk := 0   # the first drink on the rail
	if at(0.3):
		_hn = {"i": 0, "t": 0.0}
		var hints := 0
		for tid in T:
			hints += (T[tid]._hints as Array).size()
		m["table_hints"] = hints
		var howto: Array = []
		for l in _labels_under(casino):
			for w in HOWTO_WORDS:
				if str(l[0]).to_upper().contains(str(w).to_upper()):
					howto.append(l[0])
		m["howto"] = howto
		var tags: Array = []
		for l in _labels_under(casino):
			if l[1] and NPC_NAMES.has(str(l[0])):   # (floating name tags; GRANDMA on the Big Spin is a segment)
				tags.append(l[0])
		m["npc_tags"] = tags
		var floating := {}
		for tid in ["spin", "roulette", "craps", "blackjack"]:
			for l in _labels_under(T[tid]):
				if l[1]:
					floating[tid] = int(floating.get(tid, 0)) + 1
		m["floating"] = floating
		return
	if t < 0.4:
		return
	_hn.t = float(_hn.t) + 1.0 / 60.0
	var i := int(_hn.i)
	var sp: Array = []
	# the grab chip at Earl's: a mug on the counter in front of you, then aim at its drink button / at the mug
	var k := i - sp.size()
	var spot: Vector3 = bar.drink_spot(dk)
	var key := ""
	var kd := 1e9
	for b in casino.btn.all:
		if str(casino.btn.all[b].tid) == "bar":
			var d: float = casino.btn.pos_of(b).distance_to(spot + Vector3(1.0, 1.0, 0))
			if d < kd:
				kd = d
				key = b
	m["drink_key"] = key
	var zkey := "@bar|"   # (outside a game the rail is the bar's PLAY zone: one "Play" chip, no grab chip)
	if k == 0:
		if float(_hn.t) < 0.02:
			mode.respawn(me, spot + Vector3(0, 1.0, 0))
			var mp := L.at(Vector3(L.BAR_X - 0.25, L.BAR_H + 0.12, 0))
			_hn["mug"] = casino.spawn_prop(Vector3(mp.x, mp.y, spot.z), bar._mug_data(bar.DRINKS[0]))   # (right behind its button)
		_aim(casino.btn.pos_of(key))
		_face_aim(casino.btn.pos_of(key))
		if float(_hn.t) > 0.8:
			m["hover_button"] = casino.btn.hover
			m["prompt_on_button"] = str(game.hud._prompt.text) if game.hud != null else "?"
			m["cand_on_button"] = is_instance_valid(_hn.mug) and (me.net_flags >> 8) == int(_hn.mug.eid)
			_hn.i = i + 1
			_hn.t = 0.0
	elif k == 1:
		if is_instance_valid(_hn.mug):
			_aim(_hn.mug.global_position)
			_face_aim(_hn.mug.global_position)
		if float(_hn.t) > 0.8:
			m["hover_mug"] = casino.btn.hover
			m["prompt_on_mug"] = str(game.hud._prompt.text) if game.hud != null else "?"
			_hn.i = i + 1
			_hn.t = 0.0
	else:
		var ok: bool = int(m.table_hints) == 0 and (m.howto as Array).is_empty() and (m.floating as Dictionary).is_empty() and (m.npc_tags as Array).is_empty()
		m["text_ok"] = ok
		# (the mug is your grab pick in both: "cand_on_button" says the chip had something to hide)
		var chip_ok: bool = str(m.hover_button) == zkey and m.cand_on_button and not str(m.prompt_on_button).to_lower().contains("grab") \
			and str(m.prompt_on_mug).to_lower().contains("grab")
		m["chip_ok"] = chip_ok
		_report(ok and chip_ok)


# ------------------------------------------------------------------ casino_leave (2026-11-29 playtest fixes)
# The owner at roulette: buttons should take {grab}; there was no way out of a machine's camera; after UNSTUCK
# the roulette camera grabbed them again near the table; no sign of a win; the help card was the lobby's.
#   mask      aiming at a button masks your body's grab (button_mask), and it comes back after
#   leave     LEAVE gives the camera back and it stays given back at that table (even while it spins) until
#             you press one of its buttons again
#   teleport  a jump in position (UNSTUCK) lets go of the machine; coming back near doesn't re-take it
#   bystander a bet riding but not playing there: the spin doesn't take your camera
#   result    a roulette win reaches the client (_c_result), the wallet pops "+N"
#   help      the Tab card in the casino is the casino's / the table's; the title isn't LOBBY

var _lv := {}


func _casino_leave() -> void:
	var R = casino.tables.roulette
	var w: Dictionary = casino.wallet(1)
	if at(0.3):
		w.chips = 5000
		w.earned = 10
		mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 0))
	elif at(0.6):
		_lv["title_in"] = game.hud.title_override
		_lv["help_floor"] = str(casino.tab_card().get("id", ""))
		var key := "roulette|c1.red"
		casino.btn._set_hover(1, key)
	elif at(0.75):
		_lv["mask_on"] = me.button_mask == ~2
		casino.btn._set_hover(1, "")
	elif at(0.9):
		_lv["mask_off"] = me.button_mask == -1
		_lv["press1"] = bp("roulette", "c1.red")
	elif at(1.3):
		_lv["cam_after_press"] = casino.cam_by
		_lv["help_table"] = str(casino.tab_card().get("id", ""))
		casino.leave_machine()
	elif at(1.5):
		_lv["cam_after_leave"] = casino.cam_by
		R.timer = 0.01   # the whistle: it spins with my bet riding, and I'm right there
	elif at(2.4):
		_lv["spinning"] = R.phase
		_lv["cam_while_spin_left"] = casino.cam_by
	elif t > 2.4 and R.phase == "bets" and not _lv.has("resolved"):
		_lv["resolved"] = true
		_lv["results_seen"] = casino.results_seen
		_lv["last_result"] = casino.last_result.duplicate()
		# round two: press again (the camera comes back), then UNSTUCK-style teleport away and walk back
		bp("roulette", "c1.red")
		_lv["t2"] = t
	elif _lv.has("t2") and t > float(_lv.t2) + 0.4 and not _lv.has("cam_again"):
		_lv["cam_again"] = casino.cam_by
		mode.unstuck(me, L.at(L.ARRIVE))   # (the real UNSTUCK: the foot of the stairs, 3 m from the roulette rail)
	elif _lv.has("cam_again") and not _lv.has("back") and t > float(_lv.t2) + 0.8:
		_lv["back"] = true
		_lv["cam_after_teleport"] = casino.cam_by
		mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 0))
		R.timer = 0.01
	elif _lv.has("back") and not _lv.has("cam_back_spin") and R.phase == "spin":
		_lv["cam_back_spin"] = casino.cam_by
	elif _lv.has("cam_back_spin") and R.phase == "bets" and not _lv.has("done"):
		_lv["done"] = true
		_lv["pops"] = game.hud.wallet.shown_pops.duplicate()
		var lr: Dictionary = _lv.last_result
		m["leave"] = _lv
		_report(_lv.title_in == "SMUCKO'S" and _lv.help_floor != "" and _lv.help_floor.begins_with("casino") and _lv.mask_on and _lv.mask_off
			and _lv.cam_after_press == "roulette" and _lv.help_table == "casino:roulette" and _lv.cam_after_leave == ""
			and _lv.spinning == "spin" and _lv.cam_while_spin_left == "" and int(_lv.results_seen) >= 1 and str(lr.get("tid", "")) == "roulette"
			and int(lr.get("stake", 0)) > 0 and _lv.cam_again == "roulette" and _lv.cam_after_teleport == "" and _lv.cam_back_spin == ""
			and not (_lv.pops as Array).is_empty())


# ------------------------------------------------------------------ casino_enter (enter to play, 2026-11-29)
# The owner: "Looking at a game the only prompt should be 'Play' or something to enter the game, and only then
# should I be able to look closer at the buttons."
#   outside   aiming at a roulette console (at one of its buttons, even) picks its PLAY zone: the label says
#             "[<key>] Play   ROULETTE", no button is hovered or outlined, no camera; aiming at the Big Spin's wheel
#             (its play_zone) says Play too
#   refused   a press on a table you haven't entered is refused by the server ("outside")
#   enter     PLAY (the client path: ask_enter) puts you in console c1: the camera takes it, now its buttons
#             hover (name + "press") and press; a button of console c0 or of another table is still refused
#   leave     {jump}'s leave_machine, walking away and UNSTUCK each take you out (client and server), back to Play
#   full      a console another player is in: PLAY there puts you at the next free one in reach; a strict
#             enter (bots, labs) is refused ("taken")

var _en := {}


func _en_hover_at(pos: Vector3) -> void:
	_aim(pos)
	_face_aim(pos)


func _en_next() -> void:
	_en.step = int(_en.step) + 1
	_en.t = 0.0


func _casino_enter() -> void:
	var R = casino.tables.roulette
	var B = casino.tables.blackjack
	var W = casino.tables.spin
	var BT = casino.btn
	if at(0.3):
		casino.wallet(1).chips = 5000
		mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 0))
		me.facing = Vector3(0, 0, -1)
		_en = {"step": 0, "t": 0.0}
		return
	if t < 0.5 or _en.is_empty():
		return
	_en.t = float(_en.t) + 1.0 / 60.0
	var st := int(_en.step)
	var red: Vector3 = BT.pos_of("roulette|c1.red")
	match st:
		0:   # outside, aiming right at a button: only PLAY
			_en_hover_at(red)
			if float(_en.t) > 0.6:
				m["out_hover"] = BT.hover
				m["out_label"] = BT.play_shown
				m["out_name_hidden"] = BT._ui_name != null and not BT._ui_name.visible
				var lit := 0
				for k in BT.all:
					var e: Dictionary = BT.all[k]
					if e.hl != null and (e.hl as MeshInstance3D).visible:
						lit += 1
				m["out_outlines"] = lit
				m["out_cam"] = casino.cam_by
				m["out_prompt"] = casino.prompt(me)
				m["out_press"] = BT.press(1, "roulette", "c1.red")
				_en_next()
		1:   # the Big Spin's wheel is part of its PLAY zone
			if float(_en.t) < 0.02:
				mode.respawn(me, W.stand_pos() * Vector3(1, 0, 1) + Vector3(W.OUT * 1.1, L.C.y + 1.0, 0))
			_en_hover_at(L.at(L.SPIN) + Vector3(0, 0.3, 0.4))
			if float(_en.t) > 0.6:
				m["wheel_hover"] = BT.hover
				m["wheel_label"] = BT.play_shown
				mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 0))
				_en_next()
		2:   # PLAY: enter (the client path)
			_en_hover_at(red)
			if float(_en.t) > 0.5 and not _en.has("asked"):
				_en["asked"] = true
				m["enter_hover"] = BT.hover
				BT.ask_enter(BT.hover)
			if float(_en.t) > 1.2:
				m["in_at"] = BT.at.duplicate()
				m["in_server"] = BT.in_of(1).duplicate()
				m["in_cam"] = casino.cam_by
				# my own floating labels (name tag, a CHAMPION title) are off the machine camera
				var lbl: Array = me.find_children("*", "Label3D", true, false)
				m["my_labels_hidden"] = [lbl.size(), lbl.filter(func(l): return (l as Label3D).layers == casino.SELF_LAYER).size()]
				_en_next()
		3:   # inside: the buttons hover with their names, and press
			_en_hover_at(red)
			if float(_en.t) > 0.5:
				m["in_hover"] = BT.hover
				m["in_label"] = [BT._ui_name.text if BT._ui_name != null else "", BT._ui_hint.text if BT._ui_hint != null else "", BT.play_shown]
				BT._rate.clear()
				m["in_press"] = BT.press(1, "roulette", "c1.k5")
				m["other_console"] = BT.press(1, "roulette", "c0.k5")
				m["other_table"] = BT.press(1, "spin", "seg0")
				_en_next()
		4:   # {jump}: leave_machine (what the jump does)
			if float(_en.t) < 0.02:
				casino.leave_machine()
			_en_hover_at(red)
			if float(_en.t) > 0.5:
				m["jump_out"] = [BT.at.is_empty(), BT.in_of(1).is_empty(), casino.cam_by, BT.hover.begins_with("@roulette|")]
				# (my body is back on the screen; my own labels stay off it anywhere in the casino since 2026-12-04)
				m["my_labels_back"] = me.find_children("*", "VisualInstance3D", true, false).filter(func(l): return not l is Label3D and (l as VisualInstance3D).layers == casino.SELF_LAYER).size()
				BT._rate.clear()
				m["jump_press"] = BT.press(1, "roulette", "c1.k5")
				BT.ask_enter("@roulette|c1")
				_en_next()
		5:   # walk away (6 m): out again, client and server
			if float(_en.t) < 0.02:
				m["walk_in"] = str(BT.at.get("tid", ""))
				mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 6.0))
			if float(_en.t) > 1.0:
				m["walk_out"] = [BT.at.is_empty(), BT.in_of(1).is_empty(), casino.cam_by]
				mode.respawn(me, R.con_spot(1) + Vector3(0, 1.0, 0))
				_en_next()
		6:   # UNSTUCK: out
			if float(_en.t) > 0.3 and not _en.has("in3"):
				_en["in3"] = true
				BT.ask_enter("@roulette|c1")
			if float(_en.t) > 0.8 and not _en.has("stuck"):
				_en["stuck"] = true
				m["unstuck_in"] = str(BT.at.get("tid", ""))
				mode.unstuck(me, L.at(L.ARRIVE))
			if float(_en.t) > 1.4:
				m["unstuck_out"] = [BT.at.is_empty(), BT.in_of(1).is_empty(), casino.cam_by]
				_en_next()
		7:   # full: a cousin is in blackjack place 0; PLAY there gets the next free place; strict is refused
			if float(_en.t) < 0.02:
				_y = game.spawn("player", B.seat_pos(0) + Vector3(0, 1.0, 0), {"peer": 905, "name": "Cousin", "color": Color.ORANGE})
				mode.respawn(me, B.seat_pos(0) + Vector3(0.25, 1.0, 0.1))
			if float(_en.t) > 0.3 and not _en.has("cousin"):
				_en["cousin"] = true
				m["cousin_in"] = BT.enter(905, "blackjack", "s0", true)
				m["strict_taken"] = BT.use(1, "blackjack", "s0.play")
				BT.ask_enter("@blackjack|s0")
			if float(_en.t) > 1.0:
				m["full_at"] = BT.at.duplicate()
				m["full_cam"] = casino.cam_by
				_en_next()
		_:
			var ok: bool = str(m.out_hover) == "@roulette|c1" and str(m.out_label).contains("Play") and str(m.out_label).contains("ROULETTE") \
				and m.out_name_hidden and int(m.out_outlines) == 0 and str(m.out_cam) == "" and str(m.out_press) == "outside" \
				and str(m.wheel_hover) == "@spin|" and str(m.wheel_label).contains("Play") \
				and str(m.enter_hover) == "@roulette|c1" and str(m.in_at.get("tid", "")) == "roulette" and str(m.in_at.get("place", "")) == "c1" \
				and str(m.in_server.get("place", "")) == "c1" and str(m.in_cam) == "roulette" \
				and int(m.my_labels_hidden[0]) > 0 and m.my_labels_hidden[0] == m.my_labels_hidden[1] and int(m.my_labels_back) == 0 \
				and str(m.in_hover) == "roulette|c1.red" and str(m.in_label[1]).contains("press") and str(m.in_label[2]) == "" \
				and str(m.in_press) == "" and str(m.other_console) == "outside" and str(m.other_table) == "outside" \
				and m.jump_out == [true, true, "", true] and str(m.jump_press) == "outside" \
				and str(m.walk_in) == "roulette" and m.walk_out == [true, true, ""] \
				and str(m.unstuck_in) == "roulette" and m.unstuck_out == [true, true, ""] \
				and str(m.cousin_in) == "" and str(m.strict_taken) == "taken" and str(m.full_at.get("tid", "")) == "blackjack" \
				and not (str(m.full_at.get("place", "")) in ["", "s0"]) and str(m.full_cam) == "blackjack"
			_report(ok)


# ------------------------------------------------------------------ casino_cigar (the humidor: casino/cigars.gd)
# Buy one with chips (the chips go, it's lit, on your bar tab), a second is refused while it burns, OUT puts it
# out, buy one with Smuckbucks (2 of them go, saved), a broke buyer is refused; {use} with empty hands puffs,
# {use} at a machine doesn't (it's the machine's), idle puffs come by themselves; it burns out after BURN; it
# costs no entity and never touches a bet; the client draws it on the head with a trail on the smoke layer,
# and the smoke layer is off the close camera while a machine has the camera.
func _casino_cigar() -> void:
	var CG = casino.tables.cigar
	if at(0.3):
		casino.wallet(1).chips = 500
		casino.wallet(1).coins = 10
		mode.respawn(me, CG.spot() + Vector3(0, 1.0, 0))
		me.facing = Vector3(1, 0, 0)
		m["ents0"] = game.entities.size()
	elif at(0.6):
		m["buy"] = bp("cigar", "buy")
		m["chips_after"] = casino.chips_of(1)
		m["lit"] = CG.lit.has(1)
		m["tab"] = int(casino.tables.bar.tab.get(1, 0))
		m["second"] = CG.buy(1)
		m["ents"] = game.entities.size() - int(m.ents0)
	elif at(1.2):
		var v: Dictionary = CG._vis.get(1, {})
		m["drawn"] = not v.is_empty() and is_instance_valid(v.root) and (v.root as Node3D).is_inside_tree()
		m["on_head"] = m.drawn and v.anchor != null
		m["smoke_layer"] = m.drawn and (v.trail as CPUParticles3D).layers == CG.SMOKE_LAYER and (v.puff as CPUParticles3D).layers == CG.SMOKE_LAYER
		if m.drawn:
			m["mouth_h"] = snappedf((v.root as Node3D).global_position.y - me.global_position.y, 0.01)
		m["seq0"] = int(CG.lit[1].seq)
		mode.respawn(me, L.at(Vector3(-9.0, 1.0, 21.2)))   # out on the Back Room floor, empty hands, no game in front
	elif t > 1.5 and t < 1.6:
		press(8)
	elif at(1.8):
		m["puffed"] = int(CG.lit[1].seq) > int(m.seq0)
		m["seq1"] = int(CG.lit[1].seq)
		CG.lit[1].cd = 0.0
		CG.lit[1].auto = 99.0
		# at a machine: {use} is the machine's, never a puff
		mode.respawn(me, L.stool_pos(0) + Vector3(0, 1.0, 0))
	elif at(2.0):
		m["enter_slot"] = casino.btn.enter(1, "slots", "?")
	elif t > 2.2 and t < 2.3:
		press(8)
	elif at(2.5):
		m["no_puff_at_machine"] = int(CG.lit[1].seq) == int(m.seq1)
		# the smoke stays out of a machine's camera (the slot machine has the camera now)
		m["slot_cam"] = bool(casino._cam_owned)
		m["smoke_off_close_cam"] = casino._cam_owned and not bool((game.rig.close_cam as Camera3D).cull_mask & CG.SMOKE_LAYER) if game.rig != null else true
		casino.btn.drop(1)
		CG.lit[1].auto = 0.0
	elif at(2.7):
		m["idle_puff"] = int(CG.lit[1].seq) > int(m.seq1)
		m["smoke_back_on"] = bool((game.rig.close_cam as Camera3D).cull_mask & CG.SMOKE_LAYER) if game.rig != null else true
		mode.respawn(me, CG.spot() + Vector3(0, 1.0, 0))
	elif at(3.2):
		m["out"] = bp("cigar", "out")
		m["out_gone"] = not CG.lit.has(1)
		m["bucks"] = bp("cigar", "bucks")
		m["coins_after"] = int(casino.wallet(1).coins)
		CG.lit[1].left = 0.3
	elif at(3.8):
		m["burnt_out"] = not CG.lit.has(1)
		casino.wallet(1).chips = 5
		casino.wallet(1).coins = 1
		m["broke_chips"] = CG.buy(1, false)
		m["broke_bucks"] = CG.buy(1, true)
	elif at(4.3):
		m["vis_gone"] = not CG._vis.has(1)
		_report(m.buy == "" and m.chips_after == 480 and m.lit and m.tab == 20 and m.second == "one" and m.ents == 0 and m.drawn
			and m.on_head and m.smoke_layer and float(m.get("mouth_h", 0.0)) > 0.2 and m.puffed and m.enter_slot == "" and m.no_puff_at_machine
			and m.idle_puff and m.smoke_off_close_cam and m.smoke_back_on and m.out == "" and m.out_gone and m.bucks == "" and m.coins_after == 8 and m.burnt_out
			and m.broke_chips == "chips" and m.broke_bucks == "bucks" and m.vis_gone)
