extends "res://scripts/lobby/casino/table.gd"
## The CASHIER: a booth window on the north wall between the prize cage and the karaoke stage. Buy casino
## chips with Smuckbucks, or cash chips back out (the owner's call on 2026-11-28; docs/designs/casino.md,
## currency). Cashing out is worse than buying (a round trip loses half) and only touches chips above the
## free daily top-up (CASHOUT_FLOOR), so the free stack can never print Smuckbucks. Bots can't use it.
##
## Walk up to the counter and use its machine buttons (casino/buttons.gd; no step-up, no picker): BUY $10 /
## $25 / $50 / $100 and CASH OUT $5 / $10 / $25 / $50 pick an amount (your pick shows on the counter's LED),
## CONFIRM does it. Amounts you can't afford (or are over today's limit) aren't lit. Several people can use the
## counter at once (each pick is per player). Results and refusals flash on the LED ("+250 CHIPS", "DAILY
## LIMIT"), and "+250 chips" rises out of the window; nothing is written on your screen. All of it is read on
## the server: it checks the amount, the range, the balance, the floor and the day's cap, then
## Wallet.buy_chips / cash_out_chips change both balances in one step, and the wallet is saved and re-signed.

# ------------------------------------------------------------------ the tunables
const RATE := 10                       # buying: chips per Smuckbuck
const DAILY_CAP := 500                 # buying: Smuckbucks per player per server day (the top-up's 06:00 day)
const AMOUNTS := [10, 25, 50, 100]     # buying: Smuckbucks per purchase
const CASHOUT_RATE := 20               # cashing out: chips per Smuckbuck
const CASHOUT_DAILY_CAP := 100         # cashing out: Smuckbucks per player per server day
const CASHOUT_FLOOR := 1000            # cashing out: only chips above this (the free daily top-up) can go
const CASHOUT_AMOUNTS := [5, 10, 25, 50]   # cashing out: Smuckbucks per exchange
const BUY_GAP := 0.3                   # seconds between two exchanges, at least (also guards the RPC)
# ------------------------------------------------------------------

const Wallet = preload("res://scripts/wallet.gd")

var sel := {}          # server: pid -> the amount they picked (an index into options())
var st := {"bought": 0, "coins": 0, "chips": 0, "cashed": 0, "cashed_coins": 0, "cashed_chips": 0, "refused": {}}
var _last := {}        # pid -> game time of their last exchange
var _logged := {}
var _clock := 0.0
var kp                 # the counter's LED (a keypad widget used for its display only)

# client
var my_sel := -1          # my pick (mirrored from the server)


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


## Standing at the counter (the walk-up zone in front of its buttons).
static func at_window(pos: Vector3) -> bool:
	var d := pos - spot()
	return absf(d.x) < 0.9 and d.z > -0.2 and d.z < 0.8 and d.y < 2.0


## The counter's button panel: a slanted desk on the front of the counter, facing the room (+Z).
const PANEL_W := 1.8
const PANEL_D := 0.36
const TILT := 30.0


static func panel_c() -> Vector3:
	return L.at(L.CASHIER + Vector3(0, 1.04, 0.74))


static func desk_n() -> Vector3:
	return Vector3(0, cos(deg_to_rad(TILT)), sin(deg_to_rad(TILT)))


static func desk_d() -> Vector3:   # along the desk, toward the player
	return Vector3(0, -sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)))


## A point on the panel: u toward the player, x across (facing the counter, +X is your right).
static func on_desk(u: float, x: float) -> Vector3:
	return panel_c() + desk_d() * u + Vector3(x, 0, 0)


## Button ids: "buy10" .. "buy100", "out5" .. "out50", "confirm".
static func bid_of(o: Array) -> String:
	return "%s%d" % [o[0], int(o[1])]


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
	Build.collider(self, Vector3(1.9, 0.9, 0.42), c + Vector3(0, 0.45, 0.72))   # (under the button panel)
	_panel()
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


## The buttons: BUY amounts on the far row, CASH OUT on the near row, the LED and a big CONFIRM on the right.
const COL_X := [-0.58, -0.38, -0.18, 0.02]


func _panel() -> void:
	var n := desk_n()
	var d := desk_d()
	var across := Vector3(1, 0, 0)
	for k in AMOUNTS.size():
		var a: int = AMOUNTS[k]
		btn.add(self, "buy%d" % a, self, Buttons.face(on_desk(-0.075, COL_X[k]), n, -d), {"glyph": "$%d" % a,
			"label": "BUY %s CHIPS ($%d)" % [Chips.fmt(chips_for("buy", a)), a], "color": Color(0.4, 0.88, 0.4), "size": Vector3(0.175, 0.045, 0.12), "glyph_h": 0.05})
	for k in CASHOUT_AMOUNTS.size():
		var a: int = CASHOUT_AMOUNTS[k]
		btn.add(self, "out%d" % a, self, Buttons.face(on_desk(0.075, COL_X[k]), n, -d), {"glyph": "$%d" % a,
			"label": "CASH OUT %s CHIPS ($%d)" % [Chips.fmt(chips_for("out", a)), a], "color": Color(0.35, 0.65, 1.0), "size": Vector3(0.175, 0.045, 0.12), "glyph_h": 0.05})
	btn.add(self, "confirm", self, Buttons.face(on_desk(0.0, 0.68), n, -d), {"glyph": "OK", "label": "CONFIRM BUTTON",
		"color": Color(1.0, 0.75, 0.15), "size": Vector3(0.26, 0.06, 0.26), "glyph_h": 0.09})
	kp = Keypad.new(btn, self, "led.", 0, 0, 0)
	kp.build_led(self, on_desk(0.0, 0.32) + n * 0.001, -d, n, 0.38, 0.26)
	if Net.dedicated:
		return
	kp.lim.text = ""
	_draw_led()
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(PANEL_W, 0.05, PANEL_D)
	top.mesh = bm
	top.material_override = Build.mat(L.PANEL.lightened(0.1))
	top.transform = Buttons.face(panel_c() - n * 0.025, n, -d)
	add_child(top)
	Build.box(self, Vector3(PANEL_W - 0.04, 0.88, 0.36), panel_c() + Vector3(0, -0.6, -0.02), L.PANEL.darkened(0.1), Vector3.ZERO, false)
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	for row in [["BUY", -0.075, Color(0.6, 1, 0.6)], ["CASH\nOUT", 0.075, Color(0.6, 0.85, 1)]]:
		var l := Label3D.new()
		l.text = row[0]
		l.font_size = 40
		l.pixel_size = 0.03 / 40.0
		l.modulate = row[2]
		l.outline_size = 6
		l.outline_modulate = Color(0.08, 0.05, 0.03)
		l.double_sided = false
		l.transform = Buttons.face(on_desk(float(row[1]), -0.78) + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
		add_child(l)


# ------------------------------------------------------------------ server

func tick(dt: float) -> void:
	_clock += dt
	for pid in sel.keys():   # walked away: the pick is forgotten
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p) or p.global_position.distance_to(panel_c()) > Buttons.REACH + 0.6:
			sel.erase(pid)
			to_peer(pid, "_c_sel", [-1])


func on_button(pid: int, bid: String) -> void:
	var opts := options()
	if bid == "confirm":
		if not sel.has(pid):
			kp.flash(pid, "PICK AN AMOUNT", Color(1, 0.85, 0.3))
			return
		var o: Array = opts[int(sel[pid])]
		var err := exchange(pid, str(o[0]), int(o[1]))
		if err == "":
			sel.erase(pid)
			to_peer(pid, "_c_sel", [-1])
		return
	for k in opts.size():
		if bid_of(opts[k]) == bid:
			sel[pid] = k
			to_peer(pid, "_c_sel", [k])


func button_enabled(pid: int, bid: String) -> bool:
	return bid != "confirm" or sel.has(pid)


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
			# (2026-12-03, poker anti-dumping: free chips won at the poker table raise the floor; casino/chips.gd)
			err = Wallet.cash_out_chips(w, coins, day, CASHOUT_RATE, CASHOUT_DAILY_CAP, CASHOUT_FLOOR + Chips.gift_of(w, casino.held_total(pid)))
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
				kp.flash(pid, "+%s CHIPS" % Chips.fmt(n), Color(0.5, 1.0, 0.45), 3.0)
			else:
				st.cashed += 1
				st.cashed_coins += coins
				st.cashed_chips += n
				Net.log_line("cashier: %s cashed %d chips out for %d Smuckbucks (%d/%d today)" % [mode.pname_of(pid), n, coins, int(w.chips_cashed), CASHOUT_DAILY_CAP])
				bcast("_c_pop", ["+%d Smuckbucks" % coins, Color(0.5, 1.0, 0.55)])
				kp.flash(pid, "+$%d" % coins, Color(0.5, 1.0, 0.45), 3.0)
			sfx("cash", spot() + Vector3(0, 1.3, -0.4), 1.0, 1.1)
			sfx("clink", spot() + Vector3(0, 1.1, -0.2), 0.8, 1.0)
			return ""
	_refuse(pid, err, kind, coins)
	# (refusals you can hit from the counter flash on its LED; junk from a client stays silent)
	if err == "coins":
		kp.flash(pid, "NOT ENOUGH $")
	elif err == "chips":
		var g := Chips.gift_of(casino.wallet(pid), casino.held_total(pid))
		kp.flash(pid, ("ONLY ABOVE %s" % Chips.fmt(CASHOUT_FLOOR)) if g <= 0 else ("FREE CHIPS: %s" % Chips.fmt(g)))
	elif err == "cap":
		var w2: Dictionary = casino.wallet(pid)
		var left := left_today(w2, day) if kind == "buy" else cashout_left_today(w2, day)
		kp.flash(pid, "DAILY LIMIT: $%d LEFT" % left)
	elif err == "wallet":
		kp.flash(pid, "REAL WALLETS ONLY")
	return err


func _check(pid: int, kind: String, coins: int) -> String:
	if not Net._wallets.has(pid) or Net.is_bot(pid):
		return "wallet"
	if not ((kind == "buy" and AMOUNTS.has(coins)) or (kind == "out" and CASHOUT_AMOUNTS.has(coins))):
		return "amount"
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return "wallet"
	if p.global_position.distance_to(panel_c()) > Buttons.REACH + 0.3:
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
	return {"cash_left": left_today(w, day), "cash_out_left": cashout_left_today(w, day), "gift": Chips.gift_of(w, casino.held_total(pid))}


func on_join(_pid: int) -> void:
	pass


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_sel(k: int) -> void:
	my_sel = k
	_draw_led()


## The LED: my pick ("BUY $25 / 250 CHIPS"), or "PICK AN AMOUNT".
func _draw_led() -> void:
	if kp == null or kp.led == null:
		return
	var opts := options()
	if my_sel < 0 or my_sel >= opts.size():
		kp.status = "PICK AN AMOUNT"
		kp.status_col = Color(0.75, 0.75, 0.6)
	else:
		var o: Array = opts[my_sel]
		var n := chips_for(str(o[0]), int(o[1]))
		kp.status = ("BUY $%d\n+%s CHIPS" % [int(o[1]), Chips.fmt(n)]) if o[0] == "buy" else ("CASH OUT $%d\n-%s CHIPS" % [int(o[1]), Chips.fmt(n)])
		kp.status_col = Color(0.5, 1.0, 0.5) if o[0] == "buy" else Color(0.55, 0.8, 1.0)
	kp.redraw(btn._my_chips())


## Client: lit = I could do it now (enough Smuckbucks / chips above the floor, inside today's limits).
func button_lit(bid: String) -> bool:
	if bid == "confirm":
		return my_sel >= 0
	var have := int(Net.my_wallet.get("coins", 0))
	var chips := maxi(0, int(casino.me.get("chips", 0)))
	for o in options():
		if bid_of(o) == bid:
			var c := int(o[1])
			if o[0] == "buy":
				return c <= have and c <= int(casino.me.get("cash_left", DAILY_CAP))
			return chips_for("out", c) <= cashable(chips - int(casino.me.get("gift", 0))) and c <= int(casino.me.get("cash_out_left", CASHOUT_DAILY_CAP))
	return true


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


## The camera: after your first press at the counter, it's at your eyes in front of it (the buttons, the LED,
## the window and the rates sign; you aim at the buttons). Walking away gives the orbit camera back.
func focus_xf(_p):
	if not btn.engaged(id):
		return null
	var c := L.at(L.CASHIER)
	return {"xf": Transform3D(Basis(), c + Vector3(0.15, 1.95, 2.05)).looking_at(c + Vector3(0, 1.2, 0.6), Vector3.UP), "key": "counter"}


## (No card, no prompt line: the counter's LED and its lit buttons say it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
