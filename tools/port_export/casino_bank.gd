extends RefCounted
## Golden cases: the casino's bank, the money side of scripts/lobby/casino.gd (P4-CAS-06). C#: port/core/Casino/
## CasinoBank*.cs; tests: port/tests/Casino/Bank*Tests.cs.
## Seeded sessions over a fake server: people online (Net._wallets: pid -> {key, w}), bots, wallet files (a dictionary
## standing in for user://wallets), tables (fake: steps, range, limit, legal kinds, on_bet / on_gone), the night's
## board. After every op the whole bank (_dump): wallets online / left, keys, files, saves and wallet sends, escrow,
## free_held, dirty, the night rows, stats, rate, results, table bets, pity pops.
##   query:  wallet / chips_of / held_total / held_on / night_row, people dropping and rejoining.
##   chips:  add_chips / credit / spend (+ _touch / _flush / _chips_back / _put_in).
##   bet:    try_bet (+ _check_bet), the clock (bet rate).
##   settle: try_bet, settle / refund / _take_free.
##   leave:  try_bet, settle, people dropping (_refund_leavers), rejoining, pity_check.
## casino.gd extends part.gd (engine, Net autoload), so the real functions are cut out with _cut.gd. Labs' lab-only
## wallets are left out (Net.lab is "" here; SMOKE false). Time.get_ticks_msec() in settle's result batching is 0, and
## pity_check's unix time is the session's `now_unix`.

const Cut = preload("res://tools/port_export/_cut.gd")
const CAS := "res://scripts/lobby/casino.gd"
const SRC := "scripts/lobby/casino.gd"

const SHIMS := """
const Chips = preload("res://scripts/lobby/casino/chips.gd")
const SMOKE := false
class FakeWalletFiles:
	var files := {}
	var saved: Array = []
	func load_wallet(key: String) -> Dictionary:
		var w: Dictionary = files.get(key, {"chips": 0, "chips_day": "", "pity_t": 0, "chips_gift": 0, "earned": 0, "name": ""}).duplicate()
		Chips.ensure(w)
		return w
	func save_wallet(key: String, w: Dictionary) -> void:
		files[key] = w.duplicate()
		saved.append(key)
class FakeNet:
	var lab := ""
	var _wallets := {}
	var bots := {}
	var sent: Array = []
	var Wallet: FakeWalletFiles = FakeWalletFiles.new()
	func is_bot(pid: int) -> bool:
		return bots.has(pid)
	func log_line(_t: String) -> void:
		pass
	func _send_wallet(pid: int, _a, _b) -> void:
		sent.append(pid)
class FakeMode:
	var names := {}
	func pname_of(pid: int) -> String:
		return str(names.get(pid, "someone"))
class FakeGame:
	var players_by_peer := {}
class FakeTable:
	var steps: Array = []
	var bet_min := 1
	var bet_max := 100
	var limit := 1000
	var open := true
	var reach: Array = []
	var kinds: Array = []
	var gone_ok := true
	var bets: Array = []
	func betting_open() -> bool:
		return open
	func in_range(p) -> bool:
		return reach.has(p.peer_id)
	func legal(kind: String) -> bool:
		return kinds.has(kind)
	func on_bet(pid: int, kind: String, amount: int) -> void:
		bets.append([pid, kind, amount])
	func on_gone(_pid: int) -> bool:
		return gone_ok
class FakePlayer:
	var peer_id := 0
var Net: FakeNet = FakeNet.new()
var mode: FakeMode = FakeMode.new()
var game: FakeGame = FakeGame.new()
var tables := {}
var escrow := {}
var free_held := {}
var night := {}
var stats := {"bets": 0, "rejected": {}, "refunded": 0, "saves": 0, "topups": 0, "pity": 0, "entered": 0, "left": 0}
var _lab_w := {}
var _dirty := {}
var _rate := {}
var _logged := {}
var _results := {}
var _clock := 0.0
var _left := {}
var _keys := {}
var now_unix := 0
var pops: Array = []
func pop_head(pid: int, _text: String, _col = null, _size := 1.0, _everyone := false) -> void:
	pops.append(pid)
"""

var S = null


func _build() -> bool:
	var c = Cut.new()
	S = c.build("casino_bank", ["extends RefCounted", SHIMS, c.cut(CAS, {"consts": ["BET_RATE"],
		"funcs": ["wallet", "chips_of", "_key_of", "add_chips", "credit", "_put_in", "_chips_back", "spend", "_touch",
			"_refund_leavers", "_flush", "night_row", "try_bet", "_check_bet", "held_total", "held_on", "settle", "_take_free",
			"refund", "pity_check"],
		"swaps": {"settle": [["Time.get_ticks_msec()", "0"]], "pity_check": [["int(Time.get_unix_time_from_system())", "now_unix"],
			["POP_PINK, ", ""]]}})])
	return S != null


func run(w) -> void:
	if not _build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 9393
	_sessions(w, g, "query", 30, ["wallet", "wallet", "held_total", "held_total", "held_on", "night_row", "night_row", "drop", "rejoin", "chips_of"])
	_sessions(w, g, "chips", 30, ["add", "add", "credit", "credit", "spend", "drop", "rejoin", "wallet"])
	_sessions(w, g, "bet", 30, ["bet", "bet", "bet", "bet", "bet", "burst", "clock", "drop", "tick"])
	_sessions(w, g, "settle", 30, ["bet", "bet", "settle", "settle", "refund", "take_free", "drop"])
	_sessions(w, g, "leave", 30, ["bet", "settle", "drop", "drop", "leavers", "leavers", "rejoin", "pity", "pity", "now"])


const NAMES := ["Ann", "Bob", "Zoë", "", "Cy", "日本", "Earl", "Dot"]
const TIDS := ["roulette", "poker", "slots", "bar"]


static func _w(g: RandomNumberGenerator, name: String) -> Dictionary:
	var chips: int = [0, 5, 60, 1000, 1400, 3000][g.randi_range(0, 5)]
	return {"chips": chips, "chips_day": "", "pity_t": [0, 1000, 99500][g.randi_range(0, 2)], "chips_gift": [0, 0, g.randi_range(0, 900)][g.randi_range(0, 2)],
		"earned": g.randi_range(0, 30), "name": name}


func _setup(g: RandomNumberGenerator, o, n: int) -> void:
	o.Net._wallets = {}
	o.Net.bots = {}
	o.Net.sent = []
	o.Net.Wallet.files = {}
	o.Net.Wallet.saved = []
	o.mode.names = {}
	o.game.players_by_peer = {}
	o.tables = {}
	o.escrow = {}
	o.free_held = {}
	o.night = {"night": "2026-12-10", "rows": {}}
	o.stats = {"bets": 0, "rejected": {}, "refunded": 0, "saves": 0, "topups": 0, "pity": 0, "entered": 0, "left": 0}
	o._dirty = {}
	o._rate = {}
	o._logged = {}
	o._results = {}
	o._clock = g.randf_range(0.0, 100.0)
	o._left = {}
	o._keys = {}
	o.now_unix = 100000 + g.randi_range(0, 2000)
	o.pops = []
	for i in 6:
		var pid := 10 + i
		var key := "k%d" % i
		if g.randf() < 0.75:
			o.Net._wallets[pid] = {"key": key, "w": _w(g, NAMES[i])}
			o.mode.names[pid] = NAMES[i]
			if g.randf() < 0.9:
				var p := FakePlayerRef.new()
				p.peer_id = pid
				o.game.players_by_peer[pid] = p
		elif g.randf() < 0.5:
			o._keys[pid] = key   # (gone earlier; their file is there)
		if g.randf() < 0.7:
			o.Net.Wallet.files[key] = _w(g, NAMES[i])
		if g.randf() < 0.3:
			o.night.rows[key] = {"name": NAMES[i], "stack": g.randi_range(0, 3000), "lost": g.randi_range(0, 500), "won": g.randi_range(0, 500),
				"best": g.randi_range(0, 300), "drinks": g.randi_range(0, 4), "played": g.randf() < 0.5}
	for pid in [-1, -2]:   # bots: in Net but never a wallet
		o.Net.bots[pid] = true
		o.Net._wallets[pid] = {"key": "bot%d" % -pid, "w": _w(g, "Bot")}
		var p := FakePlayerRef.new()
		p.peer_id = pid
		o.game.players_by_peer[pid] = p
	for tid in TIDS:
		var t = S.FakeTable.new()
		t.steps = [] if tid == "poker" or g.randf() < 0.5 else [5, 25, 100]
		t.bet_min = [1, 200, 5][g.randi_range(0, 2)]
		t.bet_max = [100, 2000, 500][g.randi_range(0, 2)]
		t.limit = [1000, 2000, 300][g.randi_range(0, 2)]
		t.open = g.randf() < 0.85
		t.kinds = ["bet", "buyin"] if g.randf() < 0.8 else ["red"]
		t.gone_ok = g.randf() < 0.7
		for pid in o.game.players_by_peer:
			if g.randf() < 0.85:
				t.reach.append(pid)
		o.tables[tid] = t
	# chips already on tables
	for pid in o.Net._wallets:
		if pid < 0:
			continue
		for tid in TIDS:
			if g.randf() < 0.25:
				if not o.escrow.has(tid):
					o.escrow[tid] = {}
				o.escrow[tid][pid] = g.randi_range(1, 400)
				if tid == "poker" and g.randf() < 0.5:
					if not o.free_held.has(tid):
						o.free_held[tid] = {}
					o.free_held[tid][pid] = g.randi_range(1, int(o.escrow[tid][pid]))


class FakePlayerRef:
	var peer_id := 0


static func _wj(w: Dictionary) -> Array:
	return [int(w.get("chips", 0)), str(w.get("chips_day", "")), int(w.get("pity_t", 0)), int(w.get("chips_gift", 0)), int(w.get("earned", 0)),
		str(w.get("name", ""))]


static func _pairs(d: Dictionary) -> Array:
	var out: Array = []
	for k in d:
		out.append([k, d[k]])
	return out


func _dump(o) -> Dictionary:
	var online: Array = []
	for pid in o.Net._wallets:
		online.append([pid, o.Net._wallets[pid].key, _wj(o.Net._wallets[pid].w)])
	var left: Array = []
	for pid in o._left:
		left.append([pid, o._left[pid].key, _wj(o._left[pid].w)])
	var files: Array = []
	for key in o.Net.Wallet.files:
		files.append([key, _wj(o.Net.Wallet.files[key])])
	var esc: Array = []
	for tid in o.escrow:
		esc.append([tid, _pairs(o.escrow[tid])])
	var fh: Array = []
	for tid in o.free_held:
		fh.append([tid, _pairs(o.free_held[tid])])
	var rows: Array = []
	for key in o.night.get("rows", {}):
		var r: Dictionary = o.night.rows[key]
		rows.append([key, r.name, r.stack, r.lost, r.won, r.best, r.drinks, r.played])
	var rate: Array = []
	for pid in o._rate:
		rate.append([pid, o._rate[pid][0], o._rate[pid][1]])
	var res: Array = []
	for k in o._results:
		var r: Array = o._results[k]
		res.append([k, r[0], r[1], r[2], r[3]])
	var bets: Array = []
	for tid in o.tables:
		for b in o.tables[tid].bets:
			bets.append([tid, b[0], b[1], b[2]])
		o.tables[tid].bets = []
	var d := {"online": online, "left": left, "keys": _pairs(o._keys), "files": files, "saved": o.Net.Wallet.saved.duplicate(),
		"sent": o.Net.sent.duplicate(), "escrow": esc, "free_held": fh, "dirty": o._dirty.keys(), "rows": rows,
		"stats": [o.stats.bets, _pairs(o.stats.rejected), o.stats.refunded, o.stats.saves, o.stats.pity], "logged": o._logged.keys(),
		"rate": rate, "results": res, "bets": bets, "pops": o.pops.duplicate()}
	o.Net.Wallet.saved = []
	o.Net.sent = []
	o.pops = []
	return d


## The input form: the dump plus the fixed parts (bots, names, players, tables, clock, time).
func _input(o) -> Dictionary:
	var d := _dump(o)
	var tabs: Array = []
	for tid in o.tables:
		var t = o.tables[tid]
		tabs.append([tid, t.steps.duplicate(), t.bet_min, t.bet_max, t.limit, t.open, t.reach.duplicate(), t.kinds.duplicate(), t.gone_ok])
	d["bots"] = o.Net.bots.keys()
	d["names"] = _pairs(o.mode.names)
	d["players"] = o.game.players_by_peer.keys()
	d["tables"] = tabs
	d["clock"] = o._clock
	d["now"] = o.now_unix
	return d


func _sessions(w, g: RandomNumberGenerator, case: String, count: int, menu: Array) -> void:
	var o = S.new()
	var items: Array = []
	for n in count:
		_setup(g, o, n)
		var inp := _input(o)
		var ops: Array = []
		var steps: Array = []
		var next_pid := 30
		for step in 24:
			var what: String = menu[g.randi_range(0, menu.size() - 1)]
			var pids: Array = [10, 11, 12, 13, 14, 15, -1, 99] + o.Net._wallets.keys()
			var pid: int = pids[g.randi_range(0, pids.size() - 1)]
			var live: Array = o.Net._wallets.keys().filter(func(p): return p > 0)
			if not live.is_empty() and g.randf() < 0.75:
				pid = live[g.randi_range(0, live.size() - 1)]
			var tid: String = TIDS[g.randi_range(0, TIDS.size() - 1)] if g.randf() < 0.95 else "nope"
			var op: Array
			var res = null
			match what:
				"wallet":
					op = ["wallet", pid]
					var wd: Dictionary = o.wallet(pid)
					res = [] if wd.is_empty() else _wj(wd)
				"chips_of":
					op = ["chips_of", pid]
					res = o.chips_of(pid)
				"held_total":
					op = ["held_total", pid]
					res = o.held_total(pid)
				"held_on":
					op = ["held_on", tid, pid]
					res = o.held_on(tid, pid)
				"night_row":
					op = ["night_row", pid]
					var r: Dictionary = o.night_row(pid)
					res = [] if r.is_empty() else [r.name, r.stack, r.lost, r.won, r.best, r.drinks, r.played]
				"drop":
					var on: Array = o.Net._wallets.keys().filter(func(p): return p > 0)
					if on.is_empty():
						op = ["clock", 0.0]
					else:
						var dp: int = on[g.randi_range(0, on.size() - 1)]
						op = ["drop", dp]
						o.Net._wallets.erase(dp)
						o.game.players_by_peer.erase(dp)
				"rejoin":
					var key := "k%d" % g.randi_range(0, 5)
					var np := next_pid
					next_pid += 1
					op = ["rejoin", np, key]
					o.Net._wallets[np] = {"key": key, "w": o.Net.Wallet.load_wallet(key)}
					var p := FakePlayerRef.new()
					p.peer_id = np
					o.game.players_by_peer[np] = p
				"add":
					var amt: int = [g.randi_range(-200, -1), g.randi_range(1, 300), -5000][g.randi_range(0, 2)]
					var save := g.randf() < 0.5
					op = ["add", pid, amt, save]
					res = o.add_chips(pid, amt, save)
				"credit":
					var amt: int = [0, g.randi_range(1, 500)][g.randi_range(0, 1)]
					var free: int = [0, g.randi_range(0, amt)][g.randi_range(0, 1)]
					if g.randf() < 0.4:
						pid = [10, 11, 12, 13, 14, 15][g.randi_range(0, 5)]
					op = ["credit", pid, amt, free]
					res = o.credit(pid, amt, free)
				"spend":
					var amt := g.randi_range(1, 400)
					op = ["spend", pid, amt]
					res = o.spend(pid, amt)
				"bet", "burst":
					var kind: String = ["bet", "buyin", "red"][g.randi_range(0, 2)]
					var amt: int = [5, 25, 100, g.randi_range(1, 2500), 0, -3][g.randi_range(0, 5)]
					if o.tables.has(tid) and g.randf() < 0.7:
						var t = o.tables[tid]
						kind = t.kinds[0]
						amt = t.steps[g.randi_range(0, t.steps.size() - 1)] if not t.steps.is_empty() else g.randi_range(t.bet_min, mini(t.bet_max, t.bet_min + 300))
					if what == "burst":
						op = ["burst", pid, tid, kind, amt]
						res = []
						for k in 10:
							res.append(o.try_bet(pid, tid, kind, amt))
					else:
						op = ["bet", pid, tid, kind, amt]
						res = o.try_bet(pid, tid, kind, amt)
				"clock":
					var dt: float = [0.0, 0.3, 1.0][g.randi_range(0, 2)]
					op = ["clock", dt]
					o._clock += dt
				"tick":
					op = ["clock", 1.0]
					o._clock += 1.0
				"settle":
					var held: Array = []
					for t in o.escrow:
						for p in o.escrow[t]:
							held.append([t, p])
					if not held.is_empty() and g.randf() < 0.85:
						var e: Array = held[g.randi_range(0, held.size() - 1)]
						tid = e[0]
						pid = e[1]
					var stake: int = [int(o.escrow.get(tid, {}).get(pid, 0)), g.randi_range(1, 300)][g.randi_range(0, 1)]
					var pay: int = [0, stake, stake * 2, g.randi_range(0, 900)][g.randi_range(0, 3)]
					var save := g.randf() < 0.5
					op = ["settle", tid, pid, stake, pay, save]
					o.settle(tid, pid, stake, pay, save)
				"refund":
					var who: int = [-1, pid][g.randi_range(0, 1)]
					op = ["refund", tid, who]
					o.refund(tid, who)
				"take_free":
					var most: int = [0, g.randi_range(1, 300), 1000000000][g.randi_range(0, 2)]
					op = ["take_free", tid, pid, most]
					res = o._take_free(tid, pid, most)
				"leavers":
					op = ["leavers"]
					o._refund_leavers()
				"pity":
					op = ["pity", pid]
					o.pity_check(pid)
				_:
					var dt: int = [10, 300, 700][g.randi_range(0, 2)]
					op = ["now", dt]
					o.now_unix += dt
			ops.append(op)
			var out := _dump(o)
			out["res"] = res
			steps.append(out)
		inp["ops"] = ops
		items.append({"id": "%s %d" % [case, n], "in": inp, "out": {"steps": steps}})
	w.write_case(case, SRC, items)
