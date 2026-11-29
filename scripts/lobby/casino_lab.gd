extends "res://scripts/lobby/part.gd"
## Headless tests for SMUCKO'S (./lab.sh casino_* drunk; they run in the lobby mode):
##   casino_wallet  daily top-up / pity / escrow / rejected bets / teardown refund / signed backup / nightly payout
##   casino_door    the cellar doors take you down and the exit brings you back up; 86'd = the doors stay shut
## (more scenarios are added per milestone: drunk, casino_odds, casino_dice, casino_load...)

const L = preload("res://scripts/lobby/casino/layout.gd")
const Chips = preload("res://scripts/lobby/casino/chips.gd")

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


func tick(dt: float) -> void:
	if not (Net.lab.begins_with("casino") or Net.lab == "drunk"):
		return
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
	elif t > 1.0:
		m["unknown"] = Net.lab
		_report(false)


func _limit() -> float:
	return 60.0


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
	_report(ok)


# ------------------------------------------------------------------ casino_door

func _casino_door() -> void:
	if at(0.3):
		mode.respawn(me, L.DOOR + Vector3(0, 1.0, 0.4))
	elif t > 0.8 and t < 0.9:
		press(8)
	elif at(1.5):
		m["went_in"] = L.inside(me.global_position)
		m["at"] = me.global_position.distance_to(L.at(L.ARRIVE)) < 1.5
		mode.respawn(me, L.at(L.EXIT) + Vector3(0, 1.0, 0))
	elif t > 2.0 and t < 2.1:
		press(8)
	elif at(2.7):
		m["came_out"] = not L.inside(me.global_position) and me.global_position.distance_to(L.OUTSIDE) < 2.5
		casino.banned[1] = 60.0
		mode.respawn(me, L.DOOR + Vector3(0, 1.0, 0.4))
	elif t > 3.0 and t < 3.1:
		press(8)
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
		_report(m.went_in and m.at and m.came_out and m.banned_stays_out and m.ramp_y > L.LANDING_Y)
