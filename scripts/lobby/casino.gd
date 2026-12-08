extends "res://scripts/lobby/part.gd"
## SMUCKO'S: the basement casino under Grandma's house (docs/designs/casino.md). Its own area since 2026-12-05:
## the yard's CasinoArea (scripts/lobby/casino_area.gd) owns the cellar doors and builds this node (the room far
## away at Layout.C, its own voice room and lighting) only while somebody is down there, on the server and on
## those players' clients; it frees it again a while after the last one left. Freed with the lobby when a match
## loads too: open bets are refunded first (teardown()), and everyone's buzz is gone.
##
## Money: casino chips, a second balance in the server wallet (casino/chips.gd). Every bet goes through
## try_bet(): checked, then taken from your balance into the table's escrow at the moment you bet; the table
## pays back through settle(). Teardown refunds every escrow. Wallet files are written after every
## resolution, debounced to once per 5 s per player for the busy tables.
##
## Each game is a child node (casino/*.gd, base casino/table.gd) with the same name on every peer.

const L = preload("res://scripts/lobby/casino/layout.gd")
const Chips = preload("res://scripts/lobby/casino/chips.gd")
const Vision = preload("res://scripts/lobby/casino/vision.gd")
const UI = preload("res://scripts/ui/theme.gd")
const ButtonsScript = preload("res://scripts/lobby/casino/buttons.gd")
const Keypad = preload("res://scripts/lobby/casino/keypad.gd")
const WinFx = preload("res://scripts/lobby/casino/win_fx.gd")
const Help = preload("res://scripts/lobby/casino/help.gd")
const FairScript = preload("res://scripts/lobby/casino/fair.gd")
const Store = preload("res://scripts/lobby/casino/store.gd")
const TABLES := [
	["Bar", "res://scripts/lobby/casino/bar.gd"],
	["Slots", "res://scripts/lobby/casino/slots.gd"],
	["Roulette", "res://scripts/lobby/casino/roulette.gd"],
	["Cage", "res://scripts/lobby/casino/cage.gd"],
	["Cashier", "res://scripts/lobby/casino/cashier.gd"],
	["Craps", "res://scripts/lobby/casino/craps.gd"],
	["Spin", "res://scripts/lobby/casino/wheel.gd"],
	["Derby", "res://scripts/lobby/casino/derby.gd"],
	["Pachinko", "res://scripts/lobby/casino/pachinko.gd"],
	["PegDrop", "res://scripts/lobby/casino/pegdrop.gd"],
	["Blackjack", "res://scripts/lobby/casino/blackjack.gd"],
	["Poker", "res://scripts/lobby/casino/poker.gd"],
	["Stage", "res://scripts/lobby/casino/stage.gd"],
	# THE REC ROOM (the annex through the archway: casino/wing.gd)
	["HiLo", "res://scripts/lobby/casino/hilo.gd"],
	["Balloon", "res://scripts/lobby/casino/balloon.gd"],
	["Keno", "res://scripts/lobby/casino/keno.gd"],
	["Climb", "res://scripts/lobby/casino/climb.gd"],
	["Cross", "res://scripts/lobby/casino/cross.gd"],
	["Pinball", "res://scripts/lobby/casino/pinball.gd"],   # COSMIC COOKOUT (Rec Room, north wall)
	# THE HUMIDOR at Earl's bar: cigars (cosmetic; 2026-12-03)
	["Cigars", "res://scripts/lobby/casino/cigars.gd"],
	# THE LOUNGE: every seat you can sit in (bar stools, the snug, club chairs) and the jukebox (2026-12-04)
	["Lounge", "res://scripts/lobby/casino/lounge.gd"],
]
const SAVE_EVERY := 5.0
const BET_RATE := 8           # bet RPCs a second, most
const CALLOUT_GAP := 10.0
const HOT_TIME := 30.0         # a callout stays on the High Rollers board this long
const BOUNCE_TIME := 60.0     # 86'd: the cellar doors won't open for you

var tables := {}              # table id -> node
var fair                       # fair play (casino/fair.gd): nobody touches a player at a game, the dice, or their view
var btn                        # the machine buttons (casino/buttons.gd): slots, the Big Spin, blackjack, the cashier
var bar                        # the Bar (buzz lives there)
var escrow := {}               # table id -> {pid: chips held}
var free_held := {}            # table id -> {pid: how many of those chips are free gifts} (poker stacks; casino/chips.gd)
var night := {}                # the night's High Rollers rows (casino/chips.gd)
var stats := {"bets": 0, "rejected": {}, "refunded": 0, "saves": 0, "topups": 0, "pity": 0, "entered": 0, "left": 0}
var area                       # the yard's CasinoArea (scripts/lobby/casino_area.gd): who has this node, the doors
## pid -> seconds left 86'd (casino/store.gd: it outlives this node; CasinoArea counts it down)
var banned: Dictionary:
	get: return Store.banned
var _lab_w := {}               # lab-only chip accounts (dummy players have no wallet)
var _dirty := {}               # pid -> true: wallet needs saving
var _save_t := 0.0
var _rate := {}                # pid -> [second, count]
var _logged := {}
var _prev_b := {}
var _pressed := {}
var _held := {}
var _callout_t := 0.0
var hot := ""                  # the latest callout (on the High Rollers board for HOT_TIME; kept in casino/store.gd)
var _hot_t := 0.0
var _results := {}             # server: "tid|pid" -> [tid, pid, stake, pay, first msec] (settle() batches; _flush_results)
var last_result := {}          # client: my latest result {"tid", "stake", "pay", "t"} (labs; the wallet widget)
var results_seen := 0          # client (labs): results played here
var _last_call := false
var _board_t := 0.0
var _board_sent := ""
var _sync_t := 0.0
var _sent := {}
var _night_t := 0.0

var count_bytes := false      # labs: tally what goes out (casino_load)
var sent_bytes := 0
var by_method := {}

# client
var me := {}                   # my own casino state from the server: chips, in, seat, buzz...
var _board: Label3D = null
var _env_on := false
var _env: Environment = null
var _chase_t := 0.0
var vision = null


## Build profile ([part, ms, nodes] per part; scripts/perf_probe.gd reports it).
var build_prof: Array = []


## Build it all now (the server, a host, labs). A client builds it over several frames behind the fade instead
## (casino_area.gd _build_some, perf 2026-12-07: one 268 ms build froze the PC's frame on the way down).
func build() -> void:
	var steps := build_steps()
	while not steps.is_empty():
		run_step(steps.pop_front())


## Run one build part, noting what it cost (build_prof).
func run_step(st: Array) -> void:
	var t0 := Time.get_ticks_usec()
	var n0 := get_tree().get_node_count() if is_inside_tree() else 0
	(st[1] as Callable).call()
	build_prof.append([str(st[0]), snappedf((Time.get_ticks_usec() - t0) / 1000.0, 0.01),
		(get_tree().get_node_count() if is_inside_tree() else 0) - n0])


## The build as [name, step] parts, in order: the room's parts, then every table on its own.
func build_steps() -> Array:
	build_prof.clear()
	var out: Array = []
	for st in L.build_steps(self):
		out.append(["layout." + str(st[0]), st[1]])
	out.append(["board+buttons+fair", _build_core])
	out.append(["cards", _warm_cards])
	for t in TABLES:
		out.append([t[0], _build_table.bind(t, out)])
	out.append(["vision", _build_vision])
	out.append(["occluders", _occluders])
	out.append(["batch", _batch_steps.bind(out)])
	return out


## Then the static parts are folded into MultiMeshes (casino/batch.gd), in several steps of their own.
const Batch = preload("res://scripts/lobby/casino/batch.gd")
var batcher = null


func _batch_steps(out: Array) -> void:
	var st: Array = Batch.steps_for(self)
	if not st.is_empty():
		batcher = get_meta("batch")
	out.append_array(st)


func _build_core() -> void:
	if not Net.dedicated:
		_board = Build.label(self, "HIGH ROLLERS", L.at(L.HIGH_ROLLERS + Vector3(0, 1.9, 0.1)), 30, Color(0.95, 1.0, 0.85), false)
		_board.outline_size = 0
		_board.pixel_size = 0.0075
		_board.double_sided = false
		_lights()   # warm pools of light over the tables (no shadows)
	# (the way in and out: CasinoArea's buttons on the cellar doors and on the door at the top of the stairs)
	btn = ButtonsScript.new()
	btn.name = "Buttons"
	btn.mode = mode
	btn.game = game
	btn.chips_fn = func() -> int: return maxi(0, int(me.get("chips", 0)))
	btn.on_out = leave_machine
	add_child(btn)
	fair = FairScript.new()
	fair.name = "Fair"
	fair.casino = self
	fair.mode = mode
	fair.game = game
	add_child(fair)


## Occluders in the main room's south wall (client, perf 2026-12-07): from the main room the Rec Room and the Back
## Room (~2,800 meshes and labels) are behind it but were drawn anyway, and from either annex the whole main room
## was. Box occluders a little inside the wall's pieces (the archway, the doorway and the stairs stay open), on
## while you're down here (_occlusion).
## OFF (2026-12-07): on the owner's PC (Arch Godot linking system embree 4.4.1, Zen 5) the occlusion raycaster
## crashed the client (SIGSEGV in rtcIntersect16) in 5 of 8 runs, and it gained nothing measurable. --casino-occlusion turns it on.
static func occlusion_enabled() -> bool:
	return "--casino-occlusion" in OS.get_cmdline_user_args()


func _occluders() -> void:
	if Net.dedicated or not occlusion_enabled():
		return
	var z := L.HALF.y + 0.2
	var h := L.CEIL_H
	var pieces := [[-L.HALF.x, L.BDOOR_X0, 0.0, h], [L.BDOOR_X1, -L.RAMP_X - 0.2, 0.0, h], [L.RAMP_X + 0.2, L.ARCH_X0, 0.0, h],
		[L.ARCH_X1, L.HALF.x, 0.0, h], [L.BDOOR_X0, L.BDOOR_X1, L.BDOOR_H + 0.3, h], [L.ARCH_X0, L.ARCH_X1, L.ARCH_H + 0.3, h]]
	for pc in pieces:
		var x0: float = float(pc[0]) + 0.1
		var x1: float = float(pc[1]) - 0.1
		var y0: float = float(pc[2]) + 0.1
		var y1: float = float(pc[3]) - 0.1
		if x1 - x0 < 0.3 or y1 - y0 < 0.3:
			continue
		var o := OccluderInstance3D.new()
		var b := BoxOccluder3D.new()
		b.size = Vector3(x1 - x0, y1 - y0, 0.2)
		o.occluder = b
		o.position = L.at(Vector3((x0 + x1) * 0.5, (y0 + y1) * 0.5, z))
		add_child(o)


var _occl_vp: Viewport = null   # the viewport we switched occlusion culling on for (null = off)


func _occlusion(on: bool) -> void:
	if on and not occlusion_enabled():
		on = false
	if on == (_occl_vp != null):
		return
	if on:
		if not is_inside_tree():
			return
		_occl_vp = get_viewport()
		_occl_vp.use_occlusion_culling = true
	else:
		if is_instance_valid(_occl_vp):
			_occl_vp.use_occlusion_culling = false
		_occl_vp = null


## The playing cards' faces (scripts/cards.gd: cut from the atlas once per process) in a step of their own:
## made inside whichever table dealt first, they were most of HiLo's 30 ms on the owner's PC (reading the atlas
## texture back off the GPU).
func _warm_cards() -> void:
	if Net.dedicated:
		return
	var Card = load("res://scripts/cards.gd")
	for st in [-1, 0, 1, 2, 3]:
		Card.material(st)


func _build_table(t: Array, out: Array) -> void:
	var n: Node3D = load(t[1]).new()
	n.name = t[0]
	n.casino = self
	n.mode = mode
	n.game = game
	n.btn = btn
	add_child(n)
	if n.has_method("build_parts"):   # (in parts: the first now, the rest as the next steps)
		var parts: Array = n.build_parts()
		for i in range(parts.size() - 1, 0, -1):
			out.push_front(["%s.%d" % [t[0], i], parts[i]])
		(parts[0] as Callable).call()
	else:
		n.build()
	tables[n.id] = n
	if t[0] == "Bar":
		bar = n


func _build_vision() -> void:
	bar = get_node_or_null("Bar")
	if not Net.dedicated:
		vision = Vision.new()
		vision.name = "Vision"
		vision.casino = self
		add_child(vision)


func _lights() -> void:
	if DisplayServer.get_name() == "headless":
		return
	for d in [[Vector3(-12.5, 2.6, 0), Color(1, 0.8, 0.6), 4.0, 9.0], [Vector3(0, 3.2, -1.0), Color(1, 0.85, 0.6), 5.0, 11.0],
			[Vector3(10.8, 2.6, 4.0), Color(1, 0.7, 0.4), 4.0, 10.0], [L.PIT + Vector3(0, 2.6, 0), Color(1, 0.9, 0.7), 4.0, 7.0],
			[Vector3(-7.4, 2.6, 7), Color(1, 0.85, 0.65), 4.0, 7.0], [Vector3(-1, 3.0, -10), Color(0.7, 0.75, 1.0), 4.0, 7.0],
			[Vector3(12, 4.0, -9), Color(1, 0.8, 0.9), 4.0, 8.0], [Vector3(-12.2, 3.2, 8.9), Color(1, 0.85, 0.7), 4.0, 7.0], [Vector3(-9, 2.6, -9.5), Color(1, 0.9, 0.6), 3.0, 6.0]]:
		var o := OmniLight3D.new()
		o.position = L.at(d[0])
		o.light_color = d[1]
		o.light_energy = d[2]
		o.omni_range = d[3]
		o.shadow_enabled = false
		add_child(o)


func server_start() -> void:
	night = Store.night if not Store.night.is_empty() else _load_night()
	Store.night = night
	_check_night()
	if Store.hot != "" and Store.hot_until > Time.get_unix_time_from_system():
		hot = Store.hot   # (a callout from before the casino closed: still on the board for the rest of its time)
		_hot_t = Store.hot_until - Time.get_unix_time_from_system()
	for t in tables.values():
		t.server_start()


# ------------------------------------------------------------------ wallets (server)

## The wallet chips live in (a real one, or a lab-only account in labs). {} = can't play (bots, spectators).
func wallet(pid: int) -> Dictionary:
	if Net._wallets.has(pid) and not Net.is_bot(pid):
		var w: Dictionary = Net._wallets[pid].w
		Chips.ensure(w)
		_left[pid] = Net._wallets[pid]   # (kept: if they disconnect with chips on a table, the refund still lands)
		_keys[pid] = str(Net._wallets[pid].key)
		return w
	if _left.has(pid) and not Net.is_bot(pid):
		# Gone, but their leaver refund hasn't run yet (it runs twice a second): a result or a refund in that gap
		# lands in the same wallet the refund saves (2026-12-03: it used to be dropped, escrow and all).
		return _left[pid].w
	if (Net.lab.begins_with("casino") or Net.lab == "drunk" or SMOKE) and not _keys.has(pid):   # (a real wallet that left stays gone)
		if not _lab_w.has(pid):
			_lab_w[pid] = {"chips": 0, "chips_day": "", "pity_t": 0, "earned": 10}
		return _lab_w[pid]
	return {}


func chips_of(pid: int) -> int:
	var w := wallet(pid)
	return int(w.get("chips", 0))


func _key_of(pid: int) -> String:
	return str(Net._wallets[pid].key) if Net._wallets.has(pid) else "lab%d" % pid


## Chips in (a payout, a top-up) or out (a drink). Never below zero. Marks the wallet for saving.
func add_chips(pid: int, n: int, save_now := false) -> bool:
	var w := wallet(pid)
	if w.is_empty() or int(w.chips) + n < 0:
		return false
	w.chips = int(w.chips) + n
	_touch(pid, save_now)
	return true


## Chips owed to someone who may have gone (a poker all-in that ran out after they walked off or dropped, a
## result or refund after their leaver refund ran): their wallet while they're here (or back under a new peer
## id), else straight into their wallet file. false = nowhere to put them (a bot, a lab dummy).
## free: how many of them are free gifts (poker: casino/chips.gd).
func credit(pid: int, n: int, free := 0) -> bool:
	if n <= 0:
		return true
	if not wallet(pid).is_empty():
		return _chips_back(pid, n, free)
	var key := str(_keys.get(pid, ""))
	if key == "":
		return false
	for q in Net._wallets:
		if str(Net._wallets[q].key) == key and not Net.is_bot(q):
			return _chips_back(int(q), n, free)
	var w := Net.Wallet.load_wallet(key)
	_put_in(w, n, free)
	Chips.norm(w)
	Net.Wallet.save_wallet(key, w)
	stats.refunded += n
	Net.log_line("casino: %d chips owed to %s (gone) went into their wallet file" % [n, str(w.get("name", pid))])
	return true


## Chips into a wallet dictionary, `free` of them free gifts (casino/chips.gd: only poker stacks carry any).
static func _put_in(w: Dictionary, n: int, free: int) -> void:
	if free > 0:
		Chips.receive(w, n, free)
	else:
		w["chips"] = int(w.get("chips", 0)) + n


func _chips_back(pid: int, n: int, free: int) -> bool:
	if free <= 0:
		return add_chips(pid, n, true)
	_put_in(wallet(pid), n, free)
	_touch(pid, true)
	return true


## Buying something from the house (drinks, scratchers, prizes): counts as spent, not lost.
func spend(pid: int, n: int) -> bool:
	return add_chips(pid, -n, true)


func _touch(pid: int, save_now: bool) -> void:
	_dirty[pid] = true
	var w := wallet(pid)
	Chips.norm(w, held_total(pid))   # (losses eat free gift chips first)
	var r := night_row(pid)
	if not r.is_empty():
		r.stack = Chips.board_stack(w)
	if save_now:
		_flush(pid)


var _left := {}                # pid -> their wallet entry {key, w}, while they're here
## pid -> wallet key, kept after they've gone (credit(): chips owed to a leaver; casino/store.gd outlives this node)
var _keys: Dictionary:
	get: return Store.keys


## Someone left with chips on a table: give it all back into their wallet file right away.
func _refund_leavers() -> void:
	for pid in _left.keys():
		if Net._wallets.has(pid):
			continue
		var e: Dictionary = _left[pid]
		_left.erase(pid)
		var back := 0
		var free := 0
		for tid in escrow:
			if not escrow[tid].has(pid):
				continue
			var t = tables.get(tid)
			if t != null and not t.on_gone(int(pid)):
				continue   # (riding on an outcome already: the table settles it; settle() -> credit() -> their file)
			back += int(escrow[tid].get(pid, 0))
			escrow[tid].erase(pid)
			free += _take_free(tid, pid, int(1e9))
		if back > 0 or _dirty.has(pid):
			_put_in(e.w, back, mini(free, back))
			Chips.norm(e.w)
			Net.Wallet.save_wallet(e.key, e.w)
			stats.refunded += back
			Net.log_line("casino: %s left with %d chips on the tables: refunded" % [str(e.w.get("name", pid)), back])
		_dirty.erase(pid)


func _flush(pid: int) -> void:
	if not Net._wallets.has(pid) and _left.has(pid):
		return   # (gone: _refund_leavers saves their wallet, still dirty)
	_dirty.erase(pid)
	if Net._wallets.has(pid):
		var e: Dictionary = Net._wallets[pid]
		Net.Wallet.save_wallet(e.key, e.w)
		Net._send_wallet(pid, 0, "")
		stats.saves += 1


func _flush_all() -> void:
	for pid in _dirty.keys():
		_flush(pid)
	_save_night()


func night_row(pid: int) -> Dictionary:
	if wallet(pid).is_empty() or (not Net._wallets.has(pid) and Net.lab == ""):
		return {}   # (smoke-test bots' lab chips never reach the real board)
	return Chips.row(night, _key_of(pid), mode.pname_of(pid))


## The chips a bet needs, checked and moved into escrow. "" = taken; otherwise why not (the caller can
## ignore it: rejected bets are dropped silently and logged once).
func try_bet(pid: int, tid: String, kind: String, amount: int) -> String:
	var err := _check_bet(pid, tid, kind, amount)
	if err != "":
		stats.rejected[err] = int(stats.rejected.get(err, 0)) + 1
		var lk := "%d/%s" % [pid, err]
		if not _logged.has(lk):
			_logged[lk] = true
			Net.log_line("casino: dropped a bet from %s (%s: %s %s %d)" % [mode.pname_of(pid), err, tid, kind, amount])
		return err
	var w := wallet(pid)
	w.chips = int(w.chips) - amount
	if not escrow.has(tid):
		escrow[tid] = {}
	escrow[tid][pid] = int(escrow[tid].get(pid, 0)) + amount
	stats.bets += 1
	var r := night_row(pid)
	r.played = true
	r.stack = Chips.board_stack(w)
	_dirty[pid] = true
	tables[tid].on_bet(pid, kind, amount)
	return ""


func _check_bet(pid: int, tid: String, kind: String, amount: int) -> String:
	var sec := int(_clock)   # (game time: labs run faster than real time)
	var rt: Array = _rate.get(pid, [-1, 0])
	if int(rt[0]) != sec:
		rt = [sec, 0]
	rt[1] = int(rt[1]) + 1
	_rate[pid] = rt
	if int(rt[1]) > BET_RATE:
		return "rate"
	if not tables.has(tid):
		return "table"
	var t = tables[tid]
	var p = game.players_by_peer.get(pid)
	var w := wallet(pid)
	if w.is_empty() or p == null or not is_instance_valid(p):
		return "wallet"
	if not t.betting_open():
		return "closed"
	if not t.in_range(p):
		return "range"
	if not t.legal(kind):
		return "kind"
	if amount <= 0 or (not t.steps.has(amount) if not t.steps.is_empty() else (amount < t.bet_min or amount > t.bet_max)):
		return "amount"
	if amount > int(w.chips):
		return "balance"
	if held_on(tid, pid) + amount > t.limit:
		return "limit"
	return ""


## Chips this player has riding on every table together (poker stacks too).
func held_total(pid: int) -> int:
	var n := 0
	var key := str(_keys.get(pid, ""))
	for tid in escrow:
		n += int(escrow[tid].get(pid, 0))
		if key == "":
			continue
		for k in escrow[tid]:   # (and bets still riding from before a reconnect: their old peer id, same wallet)
			if int(k) != pid and not Net._wallets.has(k) and str(_keys.get(k, "")) == key:
				n += int(escrow[tid][k])
	return n


## Chips this player has riding on a table.
func held_on(tid: String, pid: int) -> int:
	return int(escrow.get(tid, {}).get(pid, 0))


## A bet resolved: `stake` comes out of escrow, `pay` (0 = lost, stake = push, more = a win) goes to the player.
func settle(tid: String, pid: int, stake: int, pay: int, save_now := true) -> void:
	var e: Dictionary = escrow.get(tid, {})
	var had := int(e.get(pid, 0))
	# Escrow short of the stake = that part was already given back (a leaver refund that ran first, the same tick
	# they dropped): the result pays only the rest, so nobody gets their stake twice (2026-12-03 bug pass).
	pay = maxi(0, pay - maxi(0, stake - had))
	stake = mini(stake, had)
	if had - stake <= 0:
		e.erase(pid)
	else:
		e[pid] = had - stake
	var free := _take_free(tid, pid, pay)   # (a poker stack's free gift chips stay free: casino/chips.gd)
	var w := wallet(pid)
	if w.is_empty():
		credit(pid, pay, free)   # (gone and already refunded: a win still reaches their wallet file)
		return
	_put_in(w, pay, free)
	var rk := tid + "|" + str(pid)
	var rr: Array = _results.get(rk, [tid, pid, 0, 0, Time.get_ticks_msec()])
	rr[2] = int(rr[2]) + stake
	rr[3] = int(rr[3]) + pay
	_results[rk] = rr
	var r := night_row(pid)
	if r.is_empty():
		pass   # (a bot's lab chips, or someone who has just gone)
	elif pay < stake:
		r.lost = int(r.lost) + (stake - pay)
	elif pay > stake:
		r.won = int(r.won) + (pay - stake)
		r.best = maxi(int(r.best), pay - stake)
	_touch(pid, save_now)


## Every bet settled this tick (or, at a table with `fx_batch` seconds, over that long: pachinko's balls),
## one result per player per table, to everyone (the effects: casino/win_fx.gd). Tables with own_fx (none
## yet) skip it; a table's quiet_push skips pushes (the poker cash-out is chips back, not a push).
func _flush_results() -> void:
	if _results.is_empty():
		return
	var now := Time.get_ticks_msec()
	for k in _results.keys():
		var r: Array = _results[k]
		var t = tables.get(r[0])
		var wait := float(t.get("fx_batch")) if t != null and t.get("fx_batch") != null else 0.0
		if now - int(r[4]) < int(wait * 1000.0):
			continue
		_results.erase(k)
		if t != null and (t.get("own_fx") == true or (t.get("quiet_push") == true and int(r[2]) == int(r[3]))):
			continue
		if int(r[2]) <= 0 and int(r[3]) <= 0:
			continue
		bcast("_c_result", [str(r[0]), int(r[1]), int(r[2]), int(r[3])])


@rpc("authority", "call_remote", "reliable")
func _c_result(tid: String, pid: int, stake: int, pay: int) -> void:
	var mine := multiplayer.has_multiplayer_peer() and pid == Net.my_id()
	if mine:
		last_result = {"tid": tid, "stake": stake, "pay": pay, "t": Time.get_ticks_msec()}
		if game != null and game.hud != null and game.hud.get("wallet") != null:
			game.hud.wallet.result(pay - stake, WinFx.big(stake, pay - stake))
	if Net.dedicated:
		return
	results_seen += 1
	var at := fx_pos(tid, pid)
	WinFx.play(self, at, stake, pay, mine)
	if mine and pay > stake:
		# (and in front of my camera when the table's spot isn't in view: back at the roulette console after
		# the spin camera, behind a machine's glass... you always see your own win)
		var cam := get_viewport().get_camera_3d()
		if cam != null:
			var fw := -cam.global_basis.z
			var to := at - cam.global_position
			if to.length() > 9.0 or to.normalized().dot(fw) < 0.85:
				WinFx.play(self, cam.global_position + fw * 1.6 - cam.global_basis.y * 0.1, stake, pay, false, false)


## Where a result pops up: the table's own spot (fx_pos(pid): roulette's wheel...), else just above the
## button that player pressed last there, else over their head.
func fx_pos(tid: String, pid: int) -> Vector3:
	var t = tables.get(tid)
	if t != null and t.has_method("fx_pos"):
		var at = t.fx_pos(pid)
		if at is Vector3 and (at as Vector3).is_finite():
			return at
	var bid := str(btn.last_by.get(pid, {}).get(tid, ""))
	if bid != "":
		var b: Vector3 = btn.pos_of(tid + "|" + bid)
		if b.is_finite():
			return b + Vector3.UP * 0.55
	var p = game.players_by_peer.get(pid) if game != null else null
	if p != null and is_instance_valid(p):
		return p.global_position + Vector3.UP * 1.9
	return L.at(L.ARRIVE + Vector3.UP * 2.0)


## Up to `most` of the free gift chips this player has on a table, taken off its record (gone once their
## escrow there is). Only poker stacks carry free chips (poker.gd keeps free_held in step with its stacks).
func _take_free(tid: String, pid: int, most: int) -> int:
	var fh: Dictionary = free_held.get(tid, {})
	if not fh.has(pid):
		return 0
	var f := mini(int(fh[pid]), maxi(0, most))
	fh[pid] = int(fh[pid]) - f
	if int(fh[pid]) <= 0 or not escrow.get(tid, {}).has(pid):
		fh.erase(pid)
	return f


## Give back everything a table holds (teardown, a crashed or emptied table). pid -1 = everyone.
func refund(tid: String, pid := -1) -> void:
	var e: Dictionary = escrow.get(tid, {})
	for k in e.keys():
		if pid != -1 and int(k) != pid:
			continue
		var w := wallet(int(k))
		var back := int(e[k])
		e.erase(k)
		var free := _take_free(tid, int(k), back)
		if not w.is_empty():
			_put_in(w, back, free)
			stats.refunded += back
			_touch(int(k), false)
		else:
			credit(int(k), back, free)   # (gone: straight into their wallet file, never dropped)


## Client -> server: a bet from a menu (labs; most bets come from walking + {use}, read on the server).
@rpc("any_peer", "call_remote", "reliable")
func casino_bet(tid: String, kind: String, amount: int) -> void:
	if multiplayer.is_server():
		try_bet(multiplayer.get_remote_sender_id(), tid, kind, amount)


func _exit_tree() -> void:
	_cam_release()   # (never leave anyone in a casino camera)
	_occlusion(false)
	if not Net.am_server() or game == null:
		return
	teardown()


## The lobby is going away (a match is loading): every open bet goes back to its owner first.
func teardown() -> void:
	_refund_leavers()
	for t in tables.values():
		if t.has_method("cash_up"):
			t.cash_up()   # (a Rec Room round at x5 pays its x5, not just the stake back)
	for tid in escrow.keys():
		refund(tid)
	for t in tables.values():
		if t.has_method("teardown"):
			t.teardown()
	for p in mode.players():
		if p.button_mask == ~2:
			p.button_mask = -1   # (the grab mask from aiming at a button)
	btn.inside.clear()
	fair.teardown()
	_flush_all()
	# Every prop the casino spawned (craps dice, bar mugs and scratchers: spawn_prop tags them) goes with it. Since
	# SMUCKO'S closes mid-lobby (casino_area.gd), they outlived it: asleep ones hung in the air where the floor
	# was, and the next build's craps table spawned two more dice (v0.25.2 review).
	for id in game.entities.keys():
		var e = game.entities.get(id)
		if e != null and is_instance_valid(e) and not e.has_meta("is_player") and str(e.get_meta("zone", "")) == "casino":
			game.despawn(id)


func on_slap(a, b) -> void:
	if b.has_meta("is_player") and seats.has(b.peer_id):
		stand(b, true)   # slapped off your stool
		b.apply_central_impulse((a.facing * 4.0 + Vector3.UP * 2.0) * b.mass)
		b.knock(1.0)
	for t in tables.values():
		t.on_slap(a, b)


func voice_fx(pid: int) -> String:
	return bar.voice_fx(pid) if bar != null else ""


# ------------------------------------------------------------------ the night's board + payout

func _night_path() -> String:
	return "user://casino_night%s.json" % Net.Wallet.lab_tag()   # (labs: one per port, see Wallet.lab_tag)


func _load_night() -> Dictionary:
	var f := FileAccess.open(_night_path(), FileAccess.READ)
	var d = JSON.parse_string(f.get_as_text()) if f != null else null
	if d is Dictionary and d.has("night"):
		return d
	return {"night": Chips.day_id(Time.get_unix_time_from_system()), "rows": {}}


func _save_night() -> void:
	var f := FileAccess.open(_night_path(), FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(night))


## At the 06:00 reset: pay the finished night (straight into wallet files, online or not), once.
func _check_night(day := "") -> Array:
	if day == "":
		day = Chips.day_id(Time.get_unix_time_from_system())
	if str(night.get("night", "")) == day:
		return []
	var paid := Chips.night_payout(night)
	for row in paid:
		pay_smuckbucks(str(row[0]), int(row[1]), str(row[2]))
	night = {"night": day, "rows": {}}
	_save_night()
	return paid


## The casino's only Smuckbucks link: the nightly High Rollers prizes (never takes any away).
func pay_smuckbucks(key: String, n: int, why: String) -> void:
	if n <= 0:
		return
	for pid in Net._wallets:
		var e: Dictionary = Net._wallets[pid]
		if str(e.key) == key:
			e.w.coins = int(e.w.coins) + n
			e.w.earned = int(e.w.get("earned", 0)) + n
			Net.Wallet.save_wallet(e.key, e.w)
			Net._send_wallet(pid, n, "")
			Net.log_line("High Rollers: %s +%d Smuckbucks (%s)" % [Net.players.get(pid, {}).get("name", "?"), n, why])
			return
	if key.begins_with("lab"):
		return
	var w := Net.Wallet.load_wallet(key)
	w.coins = int(w.coins) + n
	w.earned = int(w.get("earned", 0)) + n
	Net.Wallet.save_wallet(key, w)
	Net.log_line("High Rollers: %s +%d Smuckbucks (%s, offline)" % [w.get("name", key), n, why])


# ------------------------------------------------------------------ the loop (server)

func pressed_of(pid: int) -> int:
	return int(_pressed.get(pid, 0))


func buttons_of(pid: int) -> int:
	return int(_held.get(pid, 0))


func is_inside(p) -> bool:
	return p != null and is_instance_valid(p) and L.inside(p.global_position)


func inside_players() -> Array:
	var out: Array = []
	for p in mode.players():
		if L.inside(p.global_position):
			out.append(p)
	return out


## (2026-12-03: on the High Rollers board for HOT_TIME seconds, no longer a line on everyone's screen.)
func callout(text: String) -> void:
	if _callout_t > 0.0:
		return
	_callout_t = CALLOUT_GAP
	hot = text
	_hot_t = HOT_TIME
	Store.hot = text
	Store.hot_until = Time.get_unix_time_from_system() + HOT_TIME
	_board_t = 0.0


# ------------------------------------------------------------------ pop-ups (no screen text)
## The owner (2026-11-29): "I don't like reading a random text line on my screen". Everything the casino has to
## tell you (the daily stack, Grandma's pity chips, LAST CALL, CHEERS, you're cut off...) pops up in the room
## instead: one to three words over a machine, the bar or a head, rising and fading (casino/win_fx.gd word()).
## pid -1 = everyone (the casino is far from the yard, so only people down here see it).
const POP_GOLD := Color(1.0, 0.86, 0.25)
const POP_PINK := Color(1.0, 0.55, 0.8)
const POP_RED := Color(1.0, 0.42, 0.35)
const POP_GREY := Color(0.85, 0.88, 0.95)
var pops_sent: Array = []      # (labs) [pid, text] of every pop the server sent


func pop(pid: int, at: Vector3, text: String, col := POP_GOLD, size := 1.0) -> void:
	if pops_sent.size() < 200:
		pops_sent.append([pid, text])
	if pid == -1:
		bcast("_c_pop", [at, text, col, size])
	else:
		to_peer(pid, "_c_pop", [at, text, col, size])


## Over this player's head (their own pop-ups: the daily stack, TIPSY...).
func pop_head(pid: int, text: String, col := POP_GOLD, size := 1.0, everyone := false) -> void:
	var p = game.players_by_peer.get(pid) if game != null else null
	if p == null or not is_instance_valid(p):
		return
	pop(-1 if everyone else pid, p.global_position + Vector3.UP * 2.1, text, col, size)


@rpc("authority", "call_remote", "reliable")
func _c_pop(at: Vector3, text: String, col: Color, size: float) -> void:
	if Net.dedicated:
		return
	WinFx.word(self, at, text, col, size)


## A result that wasn't a table bet (a scratcher): the same win / lose effect as a settled bet.
func result_fx(tid: String, pid: int, stake: int, pay: int) -> void:
	var rk := tid + "|" + str(pid)
	var rr: Array = _results.get(rk, [tid, pid, 0, 0, Time.get_ticks_msec()])
	rr[2] = int(rr[2]) + stake
	rr[3] = int(rr[3]) + pay
	_results[rk] = rr


## --casino-smoke (server, network tests): --bot clients are taken into the casino, get a lab-only
## chip account, and are moved round the tables every few seconds pressing use now and then (and the
## machine buttons in reach, by id through the server path: keypads, SPIN, PLAY / HIT / STAND...), so
## tools/casino_smoke.sh exercises every table's client RPCs over real ENet.
static var SMOKE: bool = OS.get_cmdline_user_args().has("--casino-smoke")
var _smoke_t := 0.0
const SMOKE_SPOTS := [Vector3(-12.6, 1, -3.0), Vector3(-12.6, 1, -0.75), Vector3(-0.75, 1, 2.4), Vector3(2.25, 1, 2.4), Vector3(10.5, 1, -2.4),
	Vector3(10.5, 1, 0.4), Vector3(10.5, 1, 7.2), Vector3(10.13, 1, 9.0), L.PIT + Vector3(-1.4, 1, -2.72), L.PIT + Vector3(1.4, 1, -2.72), L.PIT + Vector3(-3.9, 1, 0),
	Vector3(-11.0, 1, 8.9), Vector3(-11.0, 1, 8.2), Vector3(L.PEG.x, 1, -8.8), Vector3(-10.3, 1, -8.85), Vector3(-12.8, 1, -8.6), Vector3(-8.0, 1, 4.6), Vector3(-5.1, 1, -10.35),
	Vector3(-10.46, 1, 4.2), Vector3(-12.0, 1, 0.9),   # (poker places 0 and 4)
	Vector3(4.55, 1, 15.8), Vector3(4.55, 1, 21.2), Vector3(13.05, 1, 15.8), Vector3(13.05, 1, 21.2), Vector3(6.27, 1, 24.82), Vector3(7.86, 1, 23.83),
	Vector3(9.74, 1, 23.83), Vector3(11.33, 1, 24.82),   # (these 8: the Rec Room's machines and Balloon Pop stations)
	Vector3(-5.4, 1, 23.6), Vector3(-9.8, 1, 23.6), Vector3(10.13, 1, 6.0)]   # (the Back Room's derby consoles 1 and 3; the humidor)


func _smoke_tick(dt: float) -> void:
	_smoke_t -= dt
	var move := _smoke_t <= 0.0
	if move:
		_smoke_t = 4.0
		var tb := {}
		for t in tables.values():
			if t.get("st") != null:
				tb[t.id] = t.st
		Net.log_line("casino smoke: %s %s" % [JSON.stringify(stats), JSON.stringify(tb)])
	var k := 0
	for p in mode.players():
		var pid: int = p.peer_id
		if not Net.is_bot(pid):
			continue
		if area != null and not area.zones.has(pid) and str(Net.players.get(pid, {}).get("name", "")).begins_with("Late"):
			continue   # (tools/perf_mode.sh --perf-enter: comes down when it asks, casino_area.gd s_smoke_in)
		k += 1
		if move and not seats.has(pid):
			mode.respawn(p, L.at(SMOKE_SPOTS[(k * 3 + int(Time.get_ticks_msec() / 4000)) % SMOKE_SPOTS.size()]))
		if randf() < 0.04:
			var inp: Dictionary = game.inputs.get(pid, {}).duplicate()
			inp["b"] = int(inp.get("b", 0)) | 8
			game.inputs[pid] = inp
		if randf() < 0.06:
			var near: Array = btn.near(p.global_position)
			var acts := near.filter(func(k): return not Keypad._IDS.has(str(btn.all[k].bid).get_slice(".", 1 if str(btn.all[k].bid).contains(".") else 0)))
			if not acts.is_empty() and randf() < 0.6:
				near = acts   # (mostly the action buttons: SPIN, PLAY, HIT, segments...)
			if not near.is_empty():
				var e: Dictionary = btn.all[near[randi() % near.size()]]
				var r: String = btn.use(pid, e.tid, e.bid)   # (enters that machine first, like a player clicking PLAY)
				stats["bot_presses"] = int(stats.get("bot_presses", 0)) + (1 if r == "" else 0)
		var w := wallet(pid)
		if int(w.get("chips", 0)) < 200:
			w["chips"] = 1000


var _clock := 0.0


func tick(dt: float) -> void:
	_clock += dt
	btn.tick(dt)
	if SMOKE:
		_smoke_tick(dt)
	_callout_t = maxf(0.0, _callout_t - dt)
	if _hot_t > 0.0:
		_hot_t -= dt
		if _hot_t <= 0.0:
			hot = ""
			_board_t = 0.0
	for p in mode.players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		_pressed[pid] = b & ~int(_prev_b.get(pid, 0))
		var aim: bool = btn.hovering(pid)
		if aim and p.grab_target == null:
			_pressed[pid] = int(_pressed[pid]) & ~8   # ({use} on a machine button is the button's, not a stool's or a door's)
			# (with something in your hands {use} is the thing's: a sip of the mug you hold, even with the
			# crosshair on the drink rail; buttons.gd holding_now(). The owner couldn't drink, 2026-12-03)
		# ({grab} presses buttons too (2026-11-29): while you aim at one your body doesn't grab, so a click
		# never picks up the drink or the chair next to it, or drops the mug you're holding)
		var want := ~2 if aim else -1
		if p.button_mask != want and (p.button_mask == -1 or p.button_mask == ~2):
			p.button_mask = want
		_held[pid] = b
		_prev_b[pid] = b
	_tick_seats()
	fair.tick(dt)
	if Engine.get_physics_frames() % 30 == 0:
		_refund_leavers()
	_tick_zones()
	for t in tables.values():
		t.tick(dt)
	_tick_last_call()
	_flush_results()
	_save_t += dt
	if _save_t >= SAVE_EVERY:
		_save_t = 0.0
		_flush_all()
	_night_t += dt
	if _night_t > 30.0:
		_night_t = 0.0
		_check_night()
	_tick_board(dt)
	_sync(dt)


## Every player and everything the casino spawns carries a "zone" meta ("casino" / "yard"), so a later
## network change can send casino entities at full rate only to the players inside (review change 13).
func _tick_zones() -> void:
	for p in mode.players():
		var z := "casino" if L.inside(p.global_position) else "yard"
		if str(p.get_meta("zone", "")) != z:
			p.set_meta("zone", z)


## Spawn a casino prop (tagged with its zone).
func spawn_prop(at, data: Dictionary):
	data["zone"] = "casino"
	var e = game.spawn("prop", at, data)
	e.set_meta("zone", "casino")
	return e


## Down the cellar stairs (CasinoArea.go_in, which fades the screen): appear at the foot of the stairs, daily
## top-up / pity stack.
func enter(p) -> void:
	var pid: int = p.peer_id
	stats.entered += 1
	if p.grab_target != null:
		p._release()
	mode.respawn(p, L.at(L.ARRIVE))
	p.facing = Vector3(0, 0, -1)
	welcome(pid)


func welcome(pid: int) -> void:
	var w := wallet(pid)
	if w.is_empty():
		return   # (bots and watchers don't get chips: their wallet card stays hidden)
	var add := Chips.top_up(w, Chips.day_id(Time.get_unix_time_from_system()), held_total(pid))
	if add > 0:
		stats.topups += 1
		_touch(pid, true)
		# (Earl's daily stack: the wallet card counts it up and pops "+1,000" by CHIPS. No word over your head
		# too: seen from the foot of the stairs it sat right on the SMUCKO'S / KARAOKE neon, two texts layered
		# for a second or two; the owner, 2026-12-03: "get rid of it")
		sfx("slot_coins", L.at(L.ARRIVE), 0.7, 1.0)
		return
	if int(w.get("earned", 0)) <= 0 and int(w.chips) <= 0 and str(w.get("chips_day", "")) == "":
		pop_head(pid, "PLAY A MATCH FIRST", POP_GREY)   # (then Earl gives you 1,000 chips a day: the Tab card says so)
	pity_check(pid)


## Bust out: Grandma's pity stack (at most once every 10 minutes).
func pity_check(pid: int) -> void:
	var w := wallet(pid)
	if w.is_empty():
		return
	if held_total(pid) > 0:
		return   # (not bust with chips on a table: a whole stack parked at the poker table got 100 free chips every 10 min)
	var add := Chips.pity(w, int(Time.get_unix_time_from_system()))
	if add > 0:
		stats.pity += 1
		_touch(pid, true)
		pop_head(pid, "GRANDMA", POP_PINK, 1.1)   # ("Don't tell your mother." The +100 pops on the wallet card)


## Up the stairs into the yard (CasinoArea.go_out fades the screen and moves the player's zone).
func leave(p) -> void:
	stats.left += 1
	if p.grab_target != null:
		p._release()
	mode.respawn(p, L.OUTSIDE)
	p.facing = Vector3(0, 0, 1)


## Uncle Rick: out into the yard, and the cellar doors stay shut for you for a minute.
func throw_out(p, why: String) -> void:
	var pid: int = p.peer_id
	banned[pid] = BOUNCE_TIME
	area.go_out(p)
	area.send_ban(pid)
	p.apply_central_impulse(Vector3(0, 4.0, 5.0) * p.mass)
	p.knock(1.5)
	pop_head(pid, "86'd!", POP_RED, 1.4, true)   # (everyone sees it; the why goes to the server log)
	Net.log_line("casino: Uncle Rick threw %s out (%s)" % [p.pname, why])
	sfx("oof", L.OUTSIDE, 1.2, 0.8)


func _tick_last_call() -> void:
	var on: bool = float(mode.get("countdown")) >= 0.0
	if on and not _last_call:
		sfx("announce_big", L.at(Vector3(L.BAR_X, 2.0, 3.0)), 1.4, 0.8)
		pop(-1, L.at(Vector3(L.BAR_X, 3.0, 3.0)), "LAST CALL!", POP_RED, 1.6)   # (open bets get refunded: teardown)
		for p in inside_players():
			pop_head(p.peer_id, "LAST CALL!", POP_RED, 1.2)
	_last_call = on


# ------------------------------------------------------------------ casino seats (stools, chairs)
## Sitting costs no entity: the player's own body is frozen at the seat (the network review's budget:
## the casino adds only a handful of synced entities). While seated: {use} stands you up; grabbing and
## slapping are switched off so every button is the table's (tables read the raw input). A slap from
## someone else knocks you off your seat.

var seats := {}                # pid -> {"tid", "idx", "xf"}


func sit(p, tid: String, idx: int, xf: Transform3D) -> bool:
	if p.vehicle != null or seated_in(tid, idx) != null or seats.has(p.peer_id):
		return false
	if p.grab_target != null:
		p._release()
	seats[p.peer_id] = {"tid": tid, "idx": idx, "xf": xf}
	p.freeze = true
	_hold(p, xf)
	return true


func stand(p, knocked := false) -> void:
	var s: Dictionary = seats.get(p.peer_id, {})
	seats.erase(p.peer_id)
	p.freeze = false
	if s.is_empty():
		return
	var xf: Transform3D = s.xf
	if not knocked:
		var t = tables.get(s.tid)
		if t != null and t.has_method("stand_spot"):
			mode.respawn(p, t.stand_spot(int(s.idx)))   # (a chair: up in front of it, not back through it)
		else:
			mode.respawn(p, xf.origin + xf.basis.z * 0.7 + Vector3.UP * 0.1)
	if tables.has(s.tid) and tables[s.tid].has_method("on_stand"):
		tables[s.tid].on_stand(p.peer_id, int(s.idx))


func _hold(p, xf: Transform3D, lock := true) -> void:
	p.global_transform = xf
	p.linear_velocity = Vector3.ZERO
	p.angular_velocity = Vector3.ZERO
	p.facing = -xf.basis.z
	if not lock:
		return   # (a lounge seat: your hands are your own, a drink, a slap)
	p.grab_lock = true                    # no grabbing while seated (the grab button is the table's)
	p.slap_cd = maxf(p.slap_cd, 0.1)      # nor slapping (the slap button is the table's)


## Who's in seat idx of table tid (server), or null.
func seated_in(tid: String, idx: int):
	for pid in seats:
		if str(seats[pid].tid) == tid and int(seats[pid].idx) == idx:
			var p = game.players_by_peer.get(pid)
			return p if p != null and is_instance_valid(p) else null
	return null


## [table id, seat index] of the seat this player is in, or [].
func seat_of(p) -> Array:
	var s: Dictionary = seats.get(p.peer_id, {}) if p != null else {}
	return [] if s.is_empty() else [s.tid, s.idx]


func _tick_seats() -> void:
	for pid in seats.keys():
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			seats.erase(pid)
			continue
		var lounge := str(seats[pid].tid) == "lounge"   # (a chair, a stool: {jump} stands you up, {use} still sips)
		if not lounge and pressed_of(pid) & 8:
			_pressed[pid] = pressed_of(pid) & ~8   # (the table doesn't see this use)
			stand(p)
			continue
		_hold(p, seats[pid].xf, not lounge)


# ------------------------------------------------------------------ client state

func _tick_board(dt: float) -> void:
	_board_t -= dt
	if _board_t > 0.0:
		return
	_board_t = 3.0
	var txt := Chips.board_text(night)
	if hot != "":
		txt = "JUST NOW\n%s\n\n%s" % [hot, txt]
	if txt != _board_sent:
		_board_sent = txt
		bcast("_c_board", [txt])


@rpc("authority", "call_remote", "reliable")
func _c_board(txt: String) -> void:
	if _board != null:
		_board.text = txt


## Joiners get the board and every table's state (tables do their own on_join).
func on_join(pid: int) -> void:
	if _board_sent != "":
		to_peer(pid, "_c_board", [_board_sent])
	for t in tables.values():
		if t.has_method("on_join"):
			t.on_join(pid)


func _sync(dt: float) -> void:
	_sync_t += dt
	if _sync_t < 0.12:
		return
	_sync_t = 0.0
	var peers := multiplayer.get_peers()
	for p in mode.players():
		var pid: int = p.peer_id
		if pid != Net.my_id() and peers.has(pid) and not _peer_ok(pid):
			continue   # (a client without the casino built: up in the yard, or still building it)
		if not _sent.has(pid) and pid != Net.my_id():
			on_join(pid)
		var w := wallet(pid)
		var held := {}
		for tid in escrow:
			if int(escrow[tid].get(pid, 0)) > 0:
				held[tid] = int(escrow[tid][pid])
		var d := {"chips": int(w.get("chips", -1)) if not w.is_empty() else -1, "in": is_inside(p), "seat": seat_of(p),
			"ban": ceili(float(banned.get(pid, 0.0))), "held": held}
		for t in tables.values():
			if t.has_method("my_state"):
				d.merge(t.my_state(p), true)
		if _sent.get(pid, {}) != d:
			_sent[pid] = d
			if count_bytes:
				sent_bytes += (var_to_bytes([d]).size() + 12) / maxi(1, mode.players().size())
			to_peer(pid, "_c_me", [d])
	if area != null:
		for pid in area.loaded:   # spectators watching someone down here: every table's state once (no own state)
			if not Net.players.has(pid) and not _sent.has(pid) and peers.has(pid):
				_sent[pid] = {}
				on_join(pid)


@rpc("authority", "call_remote", "reliable")
func _c_me(d: Dictionary) -> void:
	me = d


## Only the clients that have the casino built get its RPCs (casino_area.gd; part.gd bcast / to_peer).
func _peer_ok(pid: int) -> bool:
	return area == null or area.peer_ok(pid)


## Spectators who built the casino to watch someone in it get the tables too (v0.25.2 review: an empty casino).
func _spec_ok(pid: int) -> bool:
	return area != null and area.loaded.has(pid)


## Server: this client dropped the casino (went up) or is about to build it again: its next _sync sends it
## everything afresh (on_join: every table; _c_me: its own state).
func forget_peer(pid: int) -> void:
	_sent.erase(pid)


## Server: chips held on every table right now (CasinoArea frees an empty casino only when this is 0, or late).
func held_all() -> int:
	var n := 0
	for tid in escrow:
		for pid in escrow[tid]:
			n += int(escrow[tid][pid])
	return n


# ------------------------------------------------------------------ prompts (client)

func prompt(p) -> String:
	var pos: Vector3 = p.global_position
	if not L.inside(pos):
		return ""
	var sp := seat_prompt(p)
	if sp != "":
		return sp
	if tables.has("bar") and int(me.get("mug", 0)) in [1, 2]:
		return "=" + tables.bar.prompt(p)   # (a mug in your hands: {use} sips it, even aiming at the rail)
	if btn != null and str(btn.hover) != "":
		return "="   # aiming at a machine button: its own crosshair label says "[E] Interact"; no "[LMB] grab <mug>"
	var out: Array = []
	var eq := false
	for t in tables.values():
		var s: String = t.prompt(p)
		if s.begins_with("="):
			eq = true
			s = s.substr(1)
		if s != "":
			out.append(s)
	var txt := "    ".join(PackedStringArray(out))
	return "=" + txt if eq else txt


## While seated: the table's prompt replaces the default one.
func seat_prompt(p) -> String:
	var s: Array = me.get("seat", [])
	if s.is_empty() or not tables.has(s[0]):
		return ""
	var txt: String = tables[s[0]].seat_prompt(p)
	if txt == "-":
		return "="   # (nothing: a machine entered from the seat shows its own key chips)
	return "=" + (txt if txt != "" else "{use} stand up")


# ------------------------------------------------------------------ client: HUD, lighting, marquee

func _process(dt: float) -> void:
	if Net.dedicated or game == null:
		return
	_chase_t += dt
	var fan := get_node_or_null("Fan") as Node3D
	if fan != null:
		fan.rotation.y += dt * 1.6
	var ball := get_node_or_null("DiscoBall") as Node3D
	if ball != null:
		ball.rotation.y += dt * 0.8
	var inside := _viewer_inside()
	preload("res://scripts/audio.gd").music("casino" if inside else "lobby")   # yard / cellar music (scripts/music.gd)
	if game.hud != null and game.hud.get("title_override") != null:
		game.hud.title_override = "SMUCKO'S" if inside else ""   # (not LOBBY down here; 2026-11-29)
	_set_env(inside)
	_occlusion(inside and is_visible_in_tree())
	_hud_tick(inside)
	_cam_tick()
	_card_t -= dt
	if _card_t <= 0.0:
		_card_t = 0.1   # (the card's text at 10 Hz; the camera above every frame)
		_card_tick(inside)
	_throttle(dt)


## Client (perf 2026-12-07: the tables' _process was ~2 ms a frame on the owner's PC, every table every frame):
## a table more than NEAR_M from the camera, that I'm not playing, runs its _process every FAR_EVERY frames with
## the time added up (its animations stay where they should be, just updated less often). Not on a host (the
## tables there are the server's too), and not Blackjack / Poker, which switch their own processing on and off.
const NEAR_M := 9.0
const FAR_EVERY := 4
const SELF_PROCESSING := ["Blackjack", "Poker"]
var throttle_on := true
var _far := {}                 # table node -> time since its last _process
var _centers := {}             # table node -> where it is (the middle of its buttons)
var _thr_k := 0


func _throttle(dt: float) -> void:
	if game.is_server or not throttle_on:
		return
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	if _centers.is_empty():
		_find_centers()
	var eye := cam.global_position
	var mine := str(btn.at.get("tid", "")) if btn != null else ""
	var seat: Array = me.get("seat", [])
	_thr_k += 1
	for t in _centers:
		if not is_instance_valid(t):
			continue
		var near: bool = eye.distance_to(_centers[t]) < NEAR_M or str(t.id) == mine or (not seat.is_empty() and str(seat[0]) == str(t.id))
		if near:
			if _far.has(t):
				var left: float = _far[t] + dt
				_far.erase(t)
				t.set_process(true)
				t._process(left - dt)   # (catch up; this frame's own _process gets dt)
			continue
		if not _far.has(t):
			_far[t] = 0.0
			t.set_process(false)
		_far[t] += dt
		if (_thr_k + t.get_index()) % FAR_EVERY == 0:
			var acc: float = _far[t]
			_far[t] = 0.0
			t._process(acc)


func _find_centers() -> void:
	var sum := {}
	for k in btn.all:
		var e: Dictionary = btn.all[k]
		var p: Vector3 = btn.pos_of(k)
		if p.is_finite():
			var s: Array = sum.get(str(e.tid), [Vector3.ZERO, 0])
			sum[str(e.tid)] = [s[0] + p, s[1] + 1]
	for t in tables.values():
		if str(t.name) in SELF_PROCESSING or not t.has_method("_process") or not t.is_processing() or not sum.has(str(t.id)):
			continue
		_centers[t] = sum[str(t.id)][0] / float(sum[str(t.id)][1])


# ------------------------------------------------------------------ the game card (client)
## 2026-11-28 playtest: "Overall UI change for how the casino games work would help". At any casino game
## the prompt line becomes one card, the same at every table (each table's panel(p)): the game's name and
## your bet on top, how to play in one line, then what the buttons do right now. It replaces the HUD's
## prompt line while it shows (the Team LTW prompt pill does the same).
var _card: Control = null
var _card_box: PanelContainer = null
var _card_title: Label = null
var _card_bet: Label = null
var _card_how: Label = null
var _card_keys: Label = null
var _hid_prompt := false
var _card_t := 0.0
var card_now := {}             # (labs) the card on screen, with "tid"


func active_card() -> Dictionary:
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or not L.inside(p.global_position):
		return {}
	var s: Array = me.get("seat", [])
	var order: Array = tables.values()
	if not s.is_empty() and tables.has(s[0]):
		order.erase(tables[s[0]])
		order.push_front(tables[s[0]])
	for t in order:
		var c: Dictionary = t.panel(p)
		if not c.is_empty():
			c["tid"] = t.id
			return c
	return {}


func _card_tick(inside: bool) -> void:
	var h = game.hud
	if h == null:
		return
	var c := {}
	if inside and h.visible and not h.blocking() and not OS.get_cmdline_user_args().has("--no-hud"):
		c = active_card()
	card_now = c
	if c.is_empty():
		if _card != null:
			_card.visible = false
		_prompt_alpha(1.0)
		return
	_ensure_card()
	_card_title.text = str(c.get("title", ""))
	_card_bet.text = h._fill(str(c.get("bet", "")))
	_card_bet.visible = _card_bet.text != ""
	_card_how.text = h._fill(str(c.get("how", "")))
	_card_how.visible = _card_how.text != ""
	_card_keys.text = h._fill(str(c.get("keys", "")))
	_card_keys.visible = _card_keys.text != ""
	_card_keys.add_theme_color_override("font_color", Color(1, 0.62, 0.35) if c.get("hot", false) else Color(1, 0.96, 0.75))
	_card.visible = true
	_prompt_alpha(0.0)


func _prompt_alpha(a: float) -> void:
	if game == null or not is_instance_valid(game):
		return
	var h = game.hud
	if h == null or not is_instance_valid(h) or h.get("_prompt") == null:
		return
	if a < 1.0 or _hid_prompt:
		(h._prompt as Control).modulate.a = a
		_hid_prompt = a < 1.0


func _lbl(parent: Node, size: int, col: Color, bold := false) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", col)
	l.add_theme_constant_override("outline_size", 5)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.85))
	if bold:
		l.add_theme_font_override("font", UI.bold())
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _ensure_card() -> void:
	if _card != null:
		return
	var cc := CenterContainer.new()
	cc.name = "CasinoCard"
	cc.anchor_left = 0.0
	cc.anchor_right = 1.0
	cc.anchor_top = 1.0
	cc.anchor_bottom = 1.0
	cc.offset_top = -160
	cc.offset_bottom = -36
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	game.hud.add_child(cc)
	_card = cc
	_card_box = PanelContainer.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.1, 0.05, 0.09, 0.86)
	sb.set_corner_radius_all(12)
	sb.set_border_width_all(2)
	sb.border_color = Color(1, 0.8, 0.35, 0.9)
	sb.content_margin_left = 18
	sb.content_margin_right = 18
	sb.content_margin_top = 7
	sb.content_margin_bottom = 8
	sb.anti_aliasing = true
	_card_box.add_theme_stylebox_override("panel", sb)
	_card_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cc.add_child(_card_box)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 1)
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_card_box.add_child(v)
	var top := HBoxContainer.new()
	top.add_theme_constant_override("separation", 18)
	top.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_child(top)
	_card_title = _lbl(top, 19, Color(1, 0.8, 0.35), true)
	var gap := Control.new()
	gap.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	gap.mouse_filter = Control.MOUSE_FILTER_IGNORE
	top.add_child(gap)
	_card_bet = _lbl(top, 16, Color(0.75, 1.0, 0.8), true)
	_card_how = _lbl(v, 14, Color(1, 1, 1, 0.82))
	_card_keys = _lbl(v, 19, Color(1, 0.96, 0.75), true)


# ------------------------------------------------------------------ the game camera (client)
## While you're at a game, the camera frames it: every table can answer focus_xf(p) (your own player)
## with a camera transform, or null. A machine you work with buttons answers {"xf": vantage} instead: the
## camera moves to that vantage, turns once to face the machine, and from then on you look round (and aim
## the crosshair at its buttons) yourself; walking out of reach gives the orbit camera back. The first table that wants the camera gets it; when none does, the
## orbit camera comes back. Pulled fresh every frame, so leaving a game (or a table resetting) can never
## leave you stuck in a fixed camera. --cam screenshots keep their own camera.
var _cam_owned := false
var cam_by := ""               # (labs) which table has the camera, "" = the orbit camera
var _focusers: Array = []      # the tables that have a focus_xf
var _cam_key := ""
const SELF_LAYER := 1 << 19    # render layer 20: my own body, while a machine's camera stands where my head is
var _hid: Array = []           # [[VisualInstance3D, its layers]]
var _body_hidden := false


## At a machine the camera stands at your eyes (like leaning over the console), so your own body is hidden
## from it (on your screen only; everyone else still sees you). Your own floating labels (the CHAMPION / LOSER
## title over your head, the name tag) are hidden from every machine camera, the watch views too (2026-11-29,
## the owner: the CHAMPION title floated in the middle of the Peg Drop's view).
## how: 0 = nothing hidden, 1 = my labels, 2 = my labels and my body.
var _hide_how := 0


func _hide_me(on: bool, labels := true) -> void:
	var how := 2 if on else (1 if labels else 0)
	if how == _hide_how or game == null or not is_instance_valid(game) or game.rig == null:
		return
	_unhide()
	_hide_how = how
	_body_hidden = how == 2
	if how > 0:
		_rehide()
		(game.rig.close_cam as Camera3D).cull_mask &= ~SELF_LAYER
		if game.rig.cam != null:
			(game.rig.cam as Camera3D).cull_mask &= ~SELF_LAYER   # (the orbit camera too: my labels anywhere in here)


func _unhide() -> void:
	for h in _hid:
		if is_instance_valid(h[0]):
			(h[0] as VisualInstance3D).layers = int(h[1])
	_hid.clear()
	_hide_how = 0
	_body_hidden = false
	if game != null and is_instance_valid(game) and game.rig != null:
		(game.rig.close_cam as Camera3D).cull_mask |= SELF_LAYER
		if game.rig.cam != null:
			(game.rig.cam as Camera3D).cull_mask |= SELF_LAYER


func _rehide() -> void:
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or _hide_how == 0:
		return
	for v in p.find_children("*", "VisualInstance3D", true, false):
		if _hide_how == 1 and not v is Label3D:
			continue
		if (v as VisualInstance3D).layers != SELF_LAYER:
			_hid.append([v, (v as VisualInstance3D).layers])
			(v as VisualInstance3D).layers = SELF_LAYER


func focus_now() -> Array:
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var p = game.players_by_peer.get(pid) if game != null else null
	if p == null or not is_instance_valid(p) or not L.inside(p.global_position) and me.get("seat", []).is_empty():
		return []
	if _focusers.is_empty():
		for t in tables.values():
			if t.has_method("focus_xf"):
				_focusers.append(t)
	for t in _focusers:
		if _left_at.has(t.id):
			if str(btn.at.get("tid", "")) == t.id and int(btn.at.get("t", 0)) >= int(_left_at[t.id]):
				_left_at.erase(t.id)   # (entered again: that table's camera is wanted again)
			else:
				continue
		var xf = t.focus_xf(p)
		if xf is Dictionary and xf.get("fixed", false):
			return [t.id, xf.xf, false, "", true]   # (a fixed camera at your head: the pinball's playfield view; your body hidden)
		if xf is Dictionary:
			return [t.id, xf.xf, true, str(xf.get("key", ""))]
		if xf != null:
			return [t.id, xf, false]
	return []


## LEAVE (2026-11-29, the owner: "i don't see a way to exit the game once i interacted with it and my camera
## changed"; and after UNSTUCK "the camera would lock back to roulette if i walked back near the station"):
## {jump} at a machine lets go of it, and a jump in position (UNSTUCK, a respawn, the stairs) lets go of every
## machine; walking away does too (buttons.gd). Leaving takes you out of the machine on the server as well
## (buttons.gd release / drop), so you're back to "[LMB] Play". A table you left keeps its camera to itself
## (its spin / race / dice views too) until you enter it again.
var _left_at := {}             # tid -> msec I left it
var _last_pos := Vector3.INF
var _leave_ui: PanelContainer = null
var _leave_line := ""


func leave_machine() -> void:
	if cam_by != "":
		_left_at[cam_by] = Time.get_ticks_msec()
	for lt in [str(btn.last_press.get("tid", "")), str(btn.at.get("tid", ""))]:
		if lt != "":
			_left_at[lt] = Time.get_ticks_msec()
	btn.release()
	_cam_release()


## Server: this player was moved (UNSTUCK): out of their machine, and their client lets go of every machine.
func let_go(pid: int) -> void:
	btn.drop(pid, false)
	to_peer(pid, "_c_let_go", [])


@rpc("authority", "call_remote", "reliable")
func _c_let_go() -> void:
	leave_machine()


func _leave_tick() -> void:
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p):
		var at: Vector3 = p.global_position
		if _last_pos.is_finite() and at.distance_to(_last_pos) > 1.5:
			leave_machine()   # (teleported: UNSTUCK, a respawn)
		_last_pos = at
	var h = game.hud
	var playing: bool = _cam_owned or not btn.at.is_empty()
	if playing and h != null and not h.blocking() and get_window().has_focus() and Input.is_action_just_pressed("jump") and me.get("seat", []).is_empty():
		leave_machine()
	# the LEAVE chip, bottom centre, while you're in a machine
	var on: bool = playing and h != null and h.visible and not h.blocking() and not OS.get_cmdline_user_args().has("--no-hud")
	if on and _leave_ui == null:
		var cc := CenterContainer.new()
		cc.name = "CasinoLeave"
		cc.anchor_left = 0.0
		cc.anchor_right = 1.0
		cc.anchor_top = 1.0
		cc.anchor_bottom = 1.0
		cc.offset_top = -48
		cc.offset_bottom = -12
		cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
		h.add_child(cc)
		_leave_ui = PanelContainer.new()
		_leave_ui.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_leave_ui.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.72), 12, 0, 0), 12, 5))
		cc.add_child(_leave_ui)
		var row := HBoxContainer.new()
		row.mouse_filter = Control.MOUSE_FILTER_IGNORE
		row.add_theme_constant_override("separation", 16)
		_leave_ui.add_child(row)
		h.fill_chips(row, h.fill_prompt("{grab} press   {jump} leave"), 17)
		_leave_line = ""
	if _leave_ui != null:
		# (a machine with keys of its own shows those instead (table.chips_line()); "-" = none: the pinball's
		# flipper keys are its seat prompt)
		var tb = tables.get(str(btn.at.get("tid", "")))
		var line: String = tb.chips_line() if tb != null and tb.has_method("chips_line") else ""
		if line == "":
			line = "{grab} press   {jump} leave"
		if line != _leave_line and h != null and line != "-":
			_leave_line = line
			h.fill_chips(_leave_ui.get_child(0), h.fill_prompt(line), 17)
		var cc: Control = _leave_ui.get_parent()
		cc.visible = on and line != "-"
		# (above the game card when a table shows one, else above the HUD's bottom hint line)
		var up := 200.0 if _card != null and _card.visible else 84.0
		cc.offset_top = -up
		cc.offset_bottom = -up + 36.0


func _cam_tick() -> void:
	var rig = game.rig
	if rig == null:
		return
	_leave_tick()
	var f := focus_now() if (game.get("_shot_cam") as Array).size() != 6 else []
	if not f.is_empty():
		var xf: Transform3D = f[1]
		var ck := str(f[0]) + "/" + (str(f[3]) if f.size() > 3 else "")
		if bool(f[2]) and (not rig.override_look or _cam_key != ck):
			# (a machine's vantage: turn once to face the machine, then the view is yours)
			var fw := -xf.basis.z
			rig.yaw = atan2(-fw.x, -fw.z)
			rig.pitch = clampf(rad_to_deg(asin(clampf(fw.y, -1.0, 1.0))), rig.PITCH_MIN, rig.PITCH_MAX)
		_cam_key = ck
		_hide_me(bool(f[2]) or (f.size() > 4 and bool(f[4])), true)
		if _hide_how > 0 and Engine.get_process_frames() % 20 == 0:
			_rehide()   # (a prize put on at the counter re-dresses you: hide the new pieces too)
		rig.override_look = bool(f[2])
		rig.override_xf = xf
		_cam_owned = true
		cam_by = str(f[0])
	else:
		if _cam_owned:
			_cam_release()
		# (2026-12-04, the owner: your own CHAMPION / LOSER title "covers signs" in the normal view too: anywhere in
		# the casino your own floating labels are off your own screen; everyone else still sees them)
		_hide_me(false, me_in_casino())
		if _hide_how > 0 and Engine.get_process_frames() % 20 == 0:
			_rehide()   # (a new title, a buzz mark: hide it too)


## Client: my own player is down here (in the casino, or seated at one of its seats).
func me_in_casino() -> bool:
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var p = game.players_by_peer.get(pid) if game != null else null
	if p == null or not is_instance_valid(p):
		return false
	return L.inside(p.global_position) or not me.get("seat", []).is_empty()


func _cam_release() -> void:
	if _cam_owned and game != null and is_instance_valid(game) and game.rig != null:
		game.rig.override_xf = null
		game.rig.override_look = false
	_hide_me(false, false)
	if fair != null:
		fair.unveil_all()
	_cam_owned = false
	cam_by = ""
	_cam_key = ""


## (2026-11-29, the owner: "I don't like all the remaining floating text": the tables' floating key hints
## "<TABLE>: aim at a button, {grab} to press it" are gone. Aiming at a machine says "[LMB] Play" under the
## crosshair (buttons.gd); the rules are on the {scores} card, casino/help.gd.)
var _btn_pos := {}             # tid -> [button positions] (static: the buttons never move)


## How far a position is from a table's nearest button (the stage, without buttons: from its edge).
func _table_dist(tid: String, pos: Vector3) -> float:
	if tid == "stage":
		var d := (pos - L.at(L.STAGE)) * Vector3(1, 0, 1)
		return maxf(0.0, maxf(absf(d.x) - L.STAGE_SIZE.x * 0.5, absf(d.z) - L.STAGE_SIZE.z * 0.5))
	if not _btn_pos.has(tid):
		var pts: Array = []
		for k in btn.all:
			if str(btn.all[k].tid) == tid:
				var bp: Vector3 = btn.pos_of(k)
				if bp != Vector3.INF:
					pts.append(bp)
		if pts.is_empty():
			return 1e9
		_btn_pos[tid] = pts
	var d := 1e9
	for bp in _btn_pos[tid]:
		d = minf(d, pos.distance_to(bp))
	return d


## The how-to-play card while you're in SMUCKO'S (the lobby's tab_card(); casino/help.gd): the table you're at
## (its camera, your seat, or the nearest one within 4.5 m), else the casino. {} outside.
func tab_card() -> Dictionary:
	if game == null or not _viewer_inside():
		return {}
	return Help.card(table_here())


func table_here() -> String:
	if cam_by != "":
		return cam_by
	if not btn.at.is_empty():
		return str(btn.at.tid)
	var s: Array = me.get("seat", [])
	if not s.is_empty():
		return str(s[0])
	var pos := _viewer_pos()
	if pos == Vector3.INF:
		return ""
	var best := ""
	var bd := 4.5
	for tid in tables:
		var d := _table_dist(str(tid), pos)
		if d < bd:
			bd = d
			best = str(tid)
	return best


## Where the camera's player is (you, or whoever a spectator follows); INF = nobody.
func _viewer_pos() -> Vector3:
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	if game.rig != null and int(game.rig.watch_peer) != 0:
		pid = int(game.rig.watch_peer)
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p):
		return p.global_position
	return game.cam.global_position if game.cam != null else Vector3.INF


## Is the camera's player (you, or whoever a spectator follows) in the casino?
func _viewer_inside() -> bool:
	var pid := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	if game.rig != null and int(game.rig.watch_peer) != 0:
		pid = int(game.rig.watch_peer)
	var p = game.players_by_peer.get(pid)
	if game.rig != null and game.rig.override_xf != null and (game.get("_shot_cam") as Array).size() == 6:   # --cam= screenshots
		return L.inside((game.rig.override_xf as Transform3D).origin)
	if p != null and is_instance_valid(p):
		return L.inside(p.global_position)
	return game.cam != null and L.inside(game.cam.global_position)


## Inside: a darker, warmer camera environment and a dimmed sun on this machine only.
func _set_env(on: bool) -> void:
	if on == _env_on or game.cam == null:
		return
	_env_on = on
	if on and _env == null:
		var base: Environment = null
		for we in get_tree().get_nodes_in_group("look_env"):
			base = (we as WorldEnvironment).environment
		_env = base.duplicate() if base != null else Environment.new()
		_env.background_mode = Environment.BG_COLOR
		_env.background_color = Color(0.05, 0.03, 0.05)
		_env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
		_env.ambient_light_color = Color(0.55, 0.42, 0.4)
		_env.ambient_light_energy = 0.55
		_env.fog_enabled = false
		_env.tonemap_exposure = 1.05
		_env.glow_enabled = true
		_env.glow_intensity = 1.1
		_env.glow_bloom = 0.15
		_env.glow_hdr_threshold = 1.0
		_env.adjustment_enabled = true
		_env.adjustment_saturation = 1.12
		_env.adjustment_contrast = 1.05
	for c in [game.cam, game.rig.close_cam if game.rig != null else null]:
		if c != null:
			(c as Camera3D).environment = _env if on else null
	for l in get_tree().get_nodes_in_group("main_sun"):
		var sun := l as DirectionalLight3D
		var base_e := float(sun.get_meta("base_energy", 1.6))
		sun.light_energy = base_e * 0.3 if on else base_e
		# (2026-12-05: and off altogether down here. The room is a closed box under a ceiling, so the sun never
		# reached the floor anyway, but its four shadow cascades drew the whole casino again every frame: most of
		# the room's ~7k draw calls. Lab: areaprobe_casino)
		sun.visible = not on


func _hud_tick(inside: bool) -> void:
	if game.hud == null or game.hud.get("wallet") == null:
		return
	# (2026-11-29: the wallet card, scripts/ui/wallet_hud.gd, instead of two lines of text)
	var wl = game.hud.wallet
	wl.casino = inside
	wl.chips = int(me.get("chips", -1))
	wl.buzz = -1
	if inside and bar != null:
		var b: float = bar.my_buzz()
		var fl: int = bar.my_flags()
		if b > 0.5 or fl != 0:
			var lv: int = 4 if fl & 1 else bar.level_for(b)
			wl.buzz = lv
			wl.buzz_name = str(bar.LEVELS[lv][0])
			wl.hic = fl & 2 != 0 and lv > 0


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and not Net.dedicated:
		client_leave()
	elif what == NOTIFICATION_VISIBILITY_CHANGED and not is_visible_in_tree():
		_occlusion(false)   # (a client walking back up hides it at once; a host's is hidden while they're in the yard)


## Client: put back everything the casino changed outside itself (its HUD bits live on the HUD, which outlives
## it; the sun, the camera, the title, the wallet card, the drunk screen). When it's freed, and at once when you go
## up the stairs (casino_area.gd keeps the node a moment longer for RPCs on the way, hidden and stopped).
func client_leave() -> void:
	_occlusion(false)
	for n in [_card, _leave_ui.get_parent() if _leave_ui != null else null]:
		if n != null and is_instance_valid(n):
			n.queue_free()
	_card = null
	_leave_ui = null
	_prompt_alpha(1.0)
	_cam_release()
	_unhide()
	if vision != null and is_instance_valid(vision) and vision.is_inside_tree():
		vision.get_parent().remove_child(vision)   # (its _exit_tree takes the drunk screen off)
		vision.queue_free()
	vision = null
	if game != null and is_instance_valid(game) and game.hud != null and is_instance_valid(game.hud):
		game.hud.title_override = ""
		if game.hud.get("wallet") != null:
			game.hud.wallet.casino = false
	if _env_on and game != null and is_instance_valid(game) and game.cam != null:
		_env_on = false
		game.cam.environment = null
		if game.rig != null:
			game.rig.close_cam.environment = null
		for l in game.get_tree().get_nodes_in_group("main_sun"):
			(l as DirectionalLight3D).light_energy = float(l.get_meta("base_energy", 1.6))
			(l as DirectionalLight3D).visible = true
