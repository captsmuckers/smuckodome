extends "res://scripts/lobby/casino/table.gd"
## The CASHIER: a booth window on the north wall between the prize cage and the karaoke stage. Buy casino
## chips with Smuckbucks, or cash chips back out (the owner's call on 2026-11-28; docs/designs/casino.md,
## currency). Cashing out is worse than buying (a round trip loses half) and only touches chips above the
## free daily top-up (CASHOUT_FLOOR), so the free stack can never print Smuckbucks. Bots can't use it.
##
## Walk up: the prompt shows your Smuckbucks and chips. {use} steps up to the window (a casino seat, like a
## slot stool, so {grab} and {slap} belong to the window). The picker is the menu board on the counter:
## {grab} moves the highlight through BUY and CASH OUT amounts, {slap} asks "sure?", {slap} again within
## CONFIRM_TIME does it. {use} steps away. All of it is read on the server: it checks the amount, the
## range, the balance, the floor and the day's cap, then Wallet.buy_chips / cash_out_chips change both
## balances in one step, and the wallet is saved and re-signed.

# ------------------------------------------------------------------ the tunables
const RATE := 10                       # buying: chips per Smuckbuck
const DAILY_CAP := 500                 # buying: Smuckbucks per player per server day (the top-up's 06:00 day)
const AMOUNTS := [10, 25, 50, 100]     # buying: Smuckbucks per purchase
const CASHOUT_RATE := 20               # cashing out: chips per Smuckbuck
const CASHOUT_DAILY_CAP := 100         # cashing out: Smuckbucks per player per server day
const CASHOUT_FLOOR := 1000            # cashing out: only chips above this (the free daily top-up) can go
const CASHOUT_AMOUNTS := [5, 10, 25, 50]   # cashing out: Smuckbucks per exchange
const CONFIRM_TIME := 4.0              # seconds the "sure?" stays up
const BUY_GAP := 0.3                   # seconds between two exchanges, at least (also guards the RPC)
# ------------------------------------------------------------------

const Wallet = preload("res://scripts/wallet.gd")

var win := {"pid": 0, "sel": 0, "arm": 0.0}   # server: who's at the window and what's highlighted
var st := {"bought": 0, "coins": 0, "chips": 0, "cashed": 0, "cashed_coins": 0, "cashed_chips": 0, "refused": {}}
var _last := {}        # pid -> game time of their last exchange
var _logged := {}
var _clock := 0.0
var _sent_arm := false

# client
var _boards: Array = []   # [BUY column, CASH OUT column] on the counter front
var _shown := {"sel": -1, "arm": false, "busy": false}


func _init() -> void:
	id = "cashier"
	steps = [0]


## The picker rows: [kind ("buy" / "out"), Smuckbucks].
static func options() -> Array:
	var out: Array = []
	for a in AMOUNTS:
		out.append(["buy", a])
	for a in CASHOUT_AMOUNTS:
		out.append(["out", a])
	return out


static func spot() -> Vector3:
	return L.at(L.CASHIER + Vector3(0, 0, 1.15))


## Standing at the window (the walk-up zone in front of the counter).
static func at_window(pos: Vector3) -> bool:
	var d := pos - spot()
	return absf(d.x) < 0.9 and d.z > -0.55 and d.z < 0.8 and d.y < 2.0


static func window_xf() -> Transform3D:
	return Transform3D(Basis.looking_at(Vector3(0, 0, -1), Vector3.UP), spot() + Vector3(0, 1.0, 0))


static func chips_for(kind: String, coins: int) -> int:
	return coins * (RATE if kind == "buy" else CASHOUT_RATE)


static func _today() -> String:
	return Chips.day_id(Time.get_unix_time_from_system())


## Smuckbucks this wallet can still spend on chips today.
static func left_today(w: Dictionary, day: String) -> int:
	var spent := int(w.get("chips_bought", 0)) if str(w.get("chips_bought_day", "")) == day else 0
	return maxi(0, DAILY_CAP - spent)


## Smuckbucks this wallet can still cash out today.
static func cashout_left_today(w: Dictionary, day: String) -> int:
	var done := int(w.get("chips_cashed", 0)) if str(w.get("chips_cashed_day", "")) == day else 0
	return maxi(0, CASHOUT_DAILY_CAP - done)


## Chips above the floor (the ones that can be cashed out).
static func cashable(chips: int) -> int:
	return maxi(0, chips - CASHOUT_FLOOR)


func build() -> void:
	var c := L.at(L.CASHIER)
	# The booth: a counter, two posts and a header against the wall, a lit window with brass bars.
	Build.collider(self, Vector3(1.9, 2.6, 1.0), c + Vector3(0, 1.3, 0))
	Build.box(self, Vector3(1.9, 1.05, 1.0), c + Vector3(0, 0.525, 0), L.PANEL, Vector3.ZERO, false)
	Build.box(self, Vector3(2.0, 0.06, 1.1), c + Vector3(0, 1.08, 0.03), L.COUNTER, Vector3.ZERO, false)
	Build.box(self, Vector3(1.96, 0.05, 0.06), c + Vector3(0, 1.0, 0.56), L.BRASS, Vector3.ZERO, false)
	for sx in [-1.0, 1.0]:
		Build.box(self, Vector3(0.2, 1.6, 1.0), c + Vector3(sx * 0.85, 1.9, 0), L.PANEL, Vector3.ZERO, false)
	Build.box(self, Vector3(1.9, 0.5, 1.0), c + Vector3(0, 2.45, 0), Color(0.12, 0.08, 0.1), Vector3.ZERO, false)
	if not Net.dedicated:
		L.glow(self, Vector3(1.5, 1.1, 0.04), c + Vector3(0, 1.65, -0.45), Color(0.95, 0.8, 0.45), 0.6)
		for i in 7:
			if i == 3:
				continue   # the gap you pass the money through
			Build.box(self, Vector3(0.025, 1.05, 0.025), c + Vector3(-0.6 + i * 0.2, 1.62, 0.46), L.BRASS, Vector3.ZERO, false)
		Build.box(self, Vector3(1.5, 0.04, 0.04), c + Vector3(0, 2.15, 0.46), L.BRASS, Vector3.ZERO, false)
		L.npc(self, "character-female-a", c + Vector3(0, 0.5, -0.15), 0.0, "idle", 1.5)
		var n := L.neon(self, "CASHIER", c + Vector3(0, 2.45, 0.52), 64, Color(0.4, 1.0, 0.55))
		n.pixel_size = 0.006
		var r := Build.label(self, "BUY  1 SMUCKBUCK = %d CHIPS  (%d a day)\nCASH OUT  %d CHIPS = 1  (above %s, %d a day)" % [RATE, DAILY_CAP, CASHOUT_RATE, Chips.fmt(CASHOUT_FLOOR), CASHOUT_DAILY_CAP], c + Vector3(0, 2.92, 0.05), 20, Color(1, 0.95, 0.7), false)
		r.pixel_size = 0.0045
		r.outline_size = 6
		# The picker: the menu board on the counter front (the highlight follows whoever is at the window).
		for k in 2:
			var b := Build.label(self, "", c + Vector3(-0.45 + k * 0.9, 0.55, 0.52), 24, Color(1, 0.95, 0.75), false)
			b.pixel_size = 0.0036
			b.outline_size = 6
			b.double_sided = false
			_boards.append(b)
		_draw_board(-1, false)
	key_hint("{use} at the CASHIER: buy chips, or cash out winnings", L.at(L.CASHIER + Vector3(0, 3.35, 0.6)), 6.0)


# ------------------------------------------------------------------ server

func tick(dt: float) -> void:
	_clock += dt
	win.arm = maxf(0.0, float(win.arm) - dt)
	var who = casino.seated_in(id, 0)
	if who == null:
		if int(win.pid) != 0:
			_reset()
		for p in inside_players():
			var pid: int = p.peer_id
			if not (pressed(pid) & 8) or p.grab_target != null or not casino.seat_of(p).is_empty() or not at_window(p.global_position):
				continue
			if Net.is_bot(pid) or not Net._wallets.has(pid):
				_refuse(pid, "bot", "", 0)
				note(pid, "The cashier only deals with real wallets (bots and watchers can't)", false)
				continue
			if casino.sit(p, id, 0, window_xf()):
				win = {"pid": pid, "sel": 0, "arm": 0.0}
				_menu()
			break
		return
	var pid: int = who.peer_id
	var pr := pressed(pid)
	var opts := options()
	if pr & 2:
		win.sel = (int(win.sel) + 1) % opts.size()
		win.arm = 0.0
		_menu()
	elif pr & 4:
		if float(win.arm) > 0.0:
			win.arm = 0.0
			var o: Array = opts[int(win.sel)]
			exchange(pid, str(o[0]), int(o[1]))
		else:
			win.arm = CONFIRM_TIME
			sfx("click", spot() + Vector3(0, 1.2, -0.4), 0.6, 1.2)
		_menu()
	elif float(win.arm) <= 0.0 and _sent_arm:
		_menu()   # the "sure?" timed out


func _reset() -> void:
	win = {"pid": 0, "sel": 0, "arm": 0.0}
	_menu()


func on_stand(_pid: int, _idx: int) -> void:
	_reset()


func _menu() -> void:
	var busy := int(win.pid) != 0
	_sent_arm = float(win.arm) > 0.0
	bcast("_c_menu", [int(win.sel) if busy else -1, float(win.arm) > 0.0])


func try_buy(pid: int, coins: int) -> String:
	return exchange(pid, "buy", coins)


func try_cash_out(pid: int, coins: int) -> String:
	return exchange(pid, "out", coins)


## Server: the one way in. Every exchange (the window's buttons, or the cashier_buy / cashier_cash_out RPCs)
## comes here. kind "buy" = Smuckbucks -> chips, "out" = chips -> Smuckbucks; coins = the Smuckbucks side.
## "" = done; otherwise why not (dropped, logged once per player and reason).
func exchange(pid: int, kind: String, coins: int) -> String:
	var err := _check(pid, kind, coins)
	var day := _today()
	if err == "":
		var w: Dictionary = casino.wallet(pid)
		if kind == "buy":
			err = Wallet.buy_chips(w, coins, day, RATE, DAILY_CAP)
		else:
			err = Wallet.cash_out_chips(w, coins, day, CASHOUT_RATE, CASHOUT_DAILY_CAP, CASHOUT_FLOOR)
		if err == "":
			_last[pid] = _clock
			var n := chips_for(kind, coins)
			casino._touch(pid, true)   # saves the wallet file, re-signs the backup, sends it to the player
			if kind == "buy":
				st.bought += 1
				st.coins += coins
				st.chips += n
				Net.log_line("cashier: %s bought %d chips for %d Smuckbucks (%d/%d today)" % [mode.pname_of(pid), n, coins, int(w.chips_bought), DAILY_CAP])
				bcast("_c_pop", ["+%s chips" % Chips.fmt(n), Color(1.0, 0.85, 0.3)])
				note(pid, "+%s chips  (-%d Smuckbucks)" % [Chips.fmt(n), coins], true)
			else:
				st.cashed += 1
				st.cashed_coins += coins
				st.cashed_chips += n
				Net.log_line("cashier: %s cashed %d chips out for %d Smuckbucks (%d/%d today)" % [mode.pname_of(pid), n, coins, int(w.chips_cashed), CASHOUT_DAILY_CAP])
				bcast("_c_pop", ["+%d Smuckbucks" % coins, Color(0.5, 1.0, 0.55)])
				note(pid, "+%d Smuckbucks  (-%s chips)" % [coins, Chips.fmt(n)], true)
			sfx("cash", spot() + Vector3(0, 1.3, -0.4), 1.0, 1.1)
			sfx("clink", spot() + Vector3(0, 1.1, -0.2), 0.8, 1.0)
			return ""
	_refuse(pid, err, kind, coins)
	# (refusals you can hit from the window get a word; junk from a client stays silent)
	if err == "coins":
		note(pid, "Not enough Smuckbucks for that one", false)
	elif err == "chips":
		note(pid, "Only chips above %s can be cashed out (you can cash %s)" % [Chips.fmt(CASHOUT_FLOOR), Chips.fmt(cashable(casino.chips_of(pid)))], false)
	elif err == "cap":
		var w2: Dictionary = casino.wallet(pid)
		var left := left_today(w2, day) if kind == "buy" else cashout_left_today(w2, day)
		note(pid, "Daily limit: %d more Smuckbucks %s today (resets at 6 AM)" % [left, "in" if kind == "buy" else "out"], false)
	return err


func _check(pid: int, kind: String, coins: int) -> String:
	if not Net._wallets.has(pid) or Net.is_bot(pid):
		return "wallet"
	if not ((kind == "buy" and AMOUNTS.has(coins)) or (kind == "out" and CASHOUT_AMOUNTS.has(coins))):
		return "amount"
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return "wallet"
	if casino.seat_of(p) != [id, 0] and not at_window(p.global_position):
		return "range"
	if _last.has(pid) and _clock - float(_last[pid]) < BUY_GAP:
		return "rate"
	return ""


func _refuse(pid: int, err: String, kind: String, coins: int) -> void:
	st.refused[err] = int(st.refused.get(err, 0)) + 1
	var lk := "%d/%s" % [pid, err]
	if not _logged.has(lk):
		_logged[lk] = true
		Net.log_line("cashier: refused an exchange from %s (%s: %s %d Smuckbucks)" % [mode.pname_of(pid), err, kind, coins])


## Client -> server: exchanges from a menu (the window itself is read from your buttons on the server).
@rpc("any_peer", "call_remote", "reliable")
func cashier_buy(coins: int) -> void:
	if multiplayer.is_server():
		exchange(multiplayer.get_remote_sender_id(), "buy", coins)


@rpc("any_peer", "call_remote", "reliable")
func cashier_cash_out(coins: int) -> void:
	if multiplayer.is_server():
		exchange(multiplayer.get_remote_sender_id(), "out", coins)


func my_state(p) -> Dictionary:
	var pid: int = p.peer_id
	if not Net._wallets.has(pid) or Net.is_bot(pid):
		return {}
	var w: Dictionary = Net._wallets[pid].w
	var day := _today()
	return {"cash_left": left_today(w, day), "cash_out_left": cashout_left_today(w, day)}


func on_join(pid: int) -> void:
	to_peer(pid, "_c_menu", [int(win.sel) if int(win.pid) != 0 else -1, float(win.arm) > 0.0])


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_menu(sel: int, arm: bool) -> void:
	_shown = {"sel": sel, "arm": arm, "busy": sel >= 0}
	_draw_board(sel, arm)


func _draw_board(sel: int, arm: bool) -> void:
	if _boards.size() < 2:
		return
	var opts := options()
	var cols: Array = [["BUY CHIPS"], ["CASH OUT"]]   # ($ = Smuckbucks, as on the HUD)
	for i in opts.size():
		var o: Array = opts[i]
		var n := int(o[1])
		var row := ("$%d -> %s chips" % [n, Chips.fmt(chips_for("buy", n))]) if o[0] == "buy" else ("%s chips -> $%d" % [Chips.fmt(chips_for("out", n)), n])
		if i == sel:
			row = ("SURE? " if arm else "> ") + row + ("" if arm else " <")
		cols[0 if o[0] == "buy" else 1].append(row)
	for k in 2:
		var l: Label3D = _boards[k]
		l.text = "\n".join(PackedStringArray(cols[k]))
		l.modulate = Color(1, 1, 1) if sel >= 0 else Color(0.8, 0.75, 0.65)


## Everyone: "+500 chips" (or "+25 Smuckbucks") rises out of the window and fades.
@rpc("authority", "call_remote", "reliable")
func _c_pop(text: String, col: Color) -> void:
	if Net.dedicated:
		return
	var l := Build.label(self, text, spot() + Vector3(0, 1.7, -0.2), 64, col)
	l.outline_size = 10
	l.pixel_size = 0.008
	var tw := l.create_tween()
	tw.set_parallel(true)
	tw.tween_property(l, "position:y", l.position.y + 1.2, 1.6).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	tw.tween_property(l, "scale", Vector3.ONE * 1.4, 0.25).set_ease(Tween.EASE_OUT)
	tw.tween_property(l, "modulate:a", 0.0, 0.6).set_delay(1.0)
	tw.chain().tween_callback(l.queue_free)
	AudioS.at("jingle", spot() + Vector3(0, 1.2, 0), 0.6, 1.3)


## The camera: at the window it frames the booth, the rates sign and the menu board on the counter front.
func focus_xf(_p):
	var s: Array = casino.me.get("seat", [])
	if s.is_empty() or str(s[0]) != id:
		return null
	var c := L.at(L.CASHIER)
	return Transform3D(Basis(), c + Vector3(0.9, 1.9, 3.0)).looking_at(c + Vector3(0, 1.25, 0.4), Vector3.UP)


func seat_prompt(_p) -> String:
	var opts := options()
	var o: Array = opts[clampi(int(_shown.sel), 0, opts.size() - 1)]
	var coins := int(o[1])
	var have := int(Net.my_wallet.get("coins", 0))
	var chips := maxi(0, int(casino.me.get("chips", 0)))
	var head := "CASHIER   You: %d Smuckbucks, %s chips" % [have, Chips.fmt(chips)]
	var act := ""
	if o[0] == "buy":
		var left := int(casino.me.get("cash_left", DAILY_CAP))
		head += "   (buy %d more today)" % left
		if coins > left:
			act = "Over today's buying limit (%d left)" % left
		elif coins > have:
			act = "Not enough Smuckbucks for %d" % coins
		elif _shown.arm:
			act = "SURE? {slap} again: pay %d Smuckbucks for %s chips" % [coins, Chips.fmt(chips_for("buy", coins))]
		else:
			act = "{slap} buy %s chips for %d Smuckbucks" % [Chips.fmt(chips_for("buy", coins)), coins]
	else:
		var left := int(casino.me.get("cash_out_left", CASHOUT_DAILY_CAP))
		var n := chips_for("out", coins)
		head += "   (cashable now: %s chips, %d Smuckbucks left today)" % [Chips.fmt(cashable(chips)), left]
		if coins > left:
			act = "Over today's cash-out limit (%d left)" % left
		elif n > cashable(chips):
			act = "Only chips above %s cash out" % Chips.fmt(CASHOUT_FLOOR)
		elif _shown.arm:
			act = "SURE? {slap} again: trade %s chips for %d Smuckbucks" % [Chips.fmt(n), coins]
		else:
			act = "{slap} cash out %s chips for %d Smuckbucks" % [Chips.fmt(n), coins]
	return "%s\n%s    {grab} change amount    {use} step away" % [head, act]


func panel(p) -> Dictionary:
	var s: Array = casino.me.get("seat", [])
	var seated := not s.is_empty() and str(s[0]) == id
	if not seated and (held_by(p) != null or not at_window(p.global_position)):
		return {}
	var card := {"title": "CASHIER", "how": "Smuckbucks to chips at 1:%d (%d a day); chips above %s cash back at %d:1 (%d a day)." % [RATE, DAILY_CAP, Chips.fmt(CASHOUT_FLOOR), CASHOUT_RATE, CASHOUT_DAILY_CAP],
		"bet": "You: %d Smuckbucks, %s chips" % [int(Net.my_wallet.get("coins", 0)), Chips.fmt(maxi(0, int(casino.me.get("chips", 0))))]}
	if seated:
		var lines := seat_prompt(p).split("\n")
		card.keys = lines[lines.size() - 1]
	elif _shown.busy:
		card.keys = "Someone's at the window"
	else:
		card.keys = "{use} step up to the window"
	return card


func prompt(p) -> String:
	if not casino.me.get("seat", []).is_empty() or held_by(p) != null or not at_window(p.global_position):
		return ""
	if _shown.busy:
		return "Someone's at the cashier window"
	return "CASHIER: %d Smuckbucks, %s chips   {use} buy chips or cash out" % [int(Net.my_wallet.get("coins", 0)), Chips.fmt(maxi(0, int(casino.me.get("chips", 0))))]
