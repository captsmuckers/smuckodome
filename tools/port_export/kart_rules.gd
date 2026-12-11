extends RefCounted
## P4-KART-01, area kart_rules (cards P4-KART-06 KartRace, 07 KartCup + KartItems, 09 KartResults): the rule parts of
## scripts/modes/kart_race.gd. kart_race.gd extends mode.gd and names Net / game / Audio, so (as rounds.gd and the
## mode exporters do, tools/port_export/_cut.gd) ONE flat script is built from the REAL source text: the constants
## and functions below are cut out of kart_race.gd (and top_of / note / is_bot_id from mode.gd, label from
## level_seed.gd), every line as written, plus shims for the engine side: a fake Net / game that record the log
## lines and announcements, sound calls recorded instead of played, karts as plain objects (position, velocity,
## basis, mass), and the REAL tracks from _kart_load.gd.
##   tables:  _ctl_from over a grid of sticks and buttons, _flags over handling states, _ord 0..130, _clock_str.
##   roll:    _roll_item for every place in 2..16-kart races, the global random seeded per item.
##   race:    scripted races on court / beach / park (karts pushed along the lap at their own speeds, every tick
##            _progress + _rank): the snapshot of every racer and the race after every tick, the announcements,
##            sounds and log lines; a CPU across first, the first human, a solo human, a timed-out race.
##   effects: _give_boost, _pads, _draft, _bumps, _spin / _shield_pop, _grid_gas / _start_boosts, _cpu_band, step by
##            step on fake karts.
##   cup:     a 4-race cup (_cup_race_over, standings, _cup_results_text, _race_results_text, results_text), the
##            HUD, drive_prompt_for over many kart states, records_stats.

const L = preload("res://tools/port_export/_kart_load.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const KR := "res://scripts/modes/kart_race.gd"
const SRC := "scripts/modes/kart_race.gd"

const CONSTS := ["LAPS", "BASE_SPEED", "FINISH_WINDOW", "CUPS", "CUP_POINTS", "STANDINGS_T", "TRACK_IDS", "ITEM_NAMES",
	"ITEM_HOW", "DRIFT_BTN", "PAD_BOOST", "PAD_POW", "DRAFT_T", "ROCKET", "FLOOD"]
const FUNCS := ["cup_of", "cup_label", "_cup_race_over", "standings", "_last_place", "_title_of", "_ai", "_boost",
	"_cpu_band", "_progress", "_lap_done", "_humans", "_clear_effects", "_rank", "_ctl_from", "_flags", "_give_boost",
	"_pads", "_draft", "_bumps", "_grid_gas", "_start_boosts", "_roll_item", "_shield_pop", "_spin", "_ord",
	"_clock_str", "hud", "drive_prompt_for", "records_stats", "results_text", "_cup_results_text",
	"_race_results_text", "_award_named", "seg"]

const SHIMS := """extends RefCounted
const KD = preload("res://scripts/modes/kart/kart_drive.gd")

class LevelSeed:
	const CLASSIC := 0
%LABEL%

class FakeNet:
	var lab := ""
	var players := {}
	var bots := {}
	var dedicated := true
	var lines: Array = []
	var Wallet = null
	func is_bot(pid: int) -> bool:
		return bots.has(pid)
	func log_line(s: String) -> void:
		lines.append(s)
	func audience() -> Array:
		return players.keys()
	func my_id() -> int:
		return 1

class FakeGame:
	var announces: Array = []
	var fx_log: Array = []
	var players_by_peer := {}
	var inputs := {}
	func announce(t: String, big := false) -> void:
		announces.append([t, big])
	func fx(kind: String, _pos: Vector3, size := 1.0) -> void:
		fx_log.append([kind, size])
	func despawn(_eid: int) -> void:
		pass

class FakeRecords:
	func record_stats(_g, _m) -> void:
		pass

var Records = FakeRecords.new()
static var TRACKS := {}
static var cup := {}
static var last_cup := ""
var Net = FakeNet.new()
var game = FakeGame.new()
var T = null
var title := "CUL-DE-SAC CUP"
var practicing := false
var play_time := {}
var time_left := 330.0
var lab_m := {}
var snd_log := {}
var sounds: Array = []
var laps := 3
var racers: Array = []
var by_pid := {}
var state := "race"
var race_t := 0.0
var _grid_t := 0.0
var _first_fin_t := -1.0
var _any_fin := false
var timed_out := false
var winner_pid := 0
var _fin_order: Array = []
var track_id := ""
var box_seed := 0
var _me := {}
var _clock := 0.0
var _stand_t := 0.0
var last_standings := {}
var _bump_cd := {}
var awarded: Array = []

func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]

func snd(ev: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	sounds.append(["all", ev, _v(pos), size, pitch])

func snd_to(pid: int, ev: String, vol := 1.0) -> void:
	sounds.append(["to", pid, ev, vol])

func snd_x(ev: String, pos: Vector3, size := 1.0, pitch := 1.0, skip := 0) -> void:
	sounds.append(["x", ev, _v(pos), size, pitch, skip])

func snd2(ev: String, vol := 1.0) -> void:
	sounds.append(["2", ev, vol])

func rpc_id(_pid, _f, _a = null, _b = null, _c = null) -> void:
	pass

func lab_report() -> void:
	pass

# kart_race.gd _c_standings: the board is UI (a scene); its data line is the rule part
func _c_standings(d: Dictionary) -> void:
	last_standings = d

# kart_race.gd _lab_finish (lab report only; never called with Net.lab "")
func _lab_finish(_order: Array) -> void:
	pass

# kart_race.gd track_lab(): false outside the kart labs (Net.lab is "" here)
func track_lab() -> bool:
	return false
"""


class FakeKart:
	extends RefCounted
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var global_basis := Basis()
	var mass := 150.0
	var eid := 0
	func apply_central_impulse(i: Vector3) -> void:
		linear_velocity += i / mass


var m = null
var ld = null


func run(w) -> void:
	ld = L.new()
	if not ld.prepare():
		printerr("kart_rules: " + ld.err)
		w.failed = true
		return
	var cut = Cut.new()
	var label := Cut.func_src(FileAccess.get_file_as_string("res://scripts/procgen/level_seed.gd"), "label")
	if label == "":
		printerr("kart_rules: level_seed.gd label() not found")
		w.failed = true
		return
	var pieces: Array = [SHIMS.replace("%LABEL%", "\t" + label.replace("\n", "\n\t"))]
	pieces.append(cut.cut(KR, {"consts": CONSTS, "funcs": FUNCS}))
	pieces.append(cut.cut("res://scripts/modes/mode.gd", {"funcs": ["top_of", "note", "is_bot_id"]}))
	var scr: GDScript = cut.build("kart_rules", pieces)
	if scr == null:
		w.failed = true
		return
	var tr := {}
	for id in L.IDS:
		tr[id] = load(L.DIR.path_join(id + ".gd"))
	scr.set("TRACKS", tr)
	w.write_case("tables", SRC, _tables(scr))
	w.write_case("roll", SRC, _roll(scr))
	w.write_case("race", SRC, _races(scr))
	w.write_case("effects", SRC, _effects(scr))
	w.write_case("cup", SRC, _cups(scr))


# ------------------------------------------------------------------ the fake race

func _fresh(scr, track: String):
	var o = scr.new()
	o.T = ld.track(track)
	o.track_id = track
	scr.set("cup", {})
	return o


## A racer as kart_race.gd _new_racer makes it (the random bits fixed: lane, skill, bot_t, bot_gas).
func _racer(o, pid: int, nm: String, cpu: bool, idx: int) -> Dictionary:
	var k := FakeKart.new()
	k.eid = 100 + idx
	var g: Vector3 = o.T.grid_pos(idx)
	k.global_position = g
	var r := {"pid": pid, "name": nm, "cpu": cpu, "p": null, "kart": k, "laps": 0, "next_cp": 1, "last_cp": 0,
		"s": 0.0, "prog": 0.0, "fin": false, "fin_t": 0.0, "lap_t0": o.race_t, "best_lap": -1.0, "item": "", "roll_t": 0.0,
		"drift": false, "drift_dir": 0.0, "charge": 0.0, "drift_lvl": 0, "drift_fx": 0.0, "spin_t": 0.0, "jet_t": 0.0,
		"stuck_t": 0.0, "stuck_prog": 0.0, "respawns": 0, "pies_hit": 0, "spun": 0, "drifts": 0, "items": 0,
		"last_raw": Vector2.ZERO, "last_w": Vector2(99, 99), "surface": "road", "sc": -1, "rank": idx,
		"lane": 0.0, "skill": 0.93, "route_i": 0, "route": [], "narrow": [], "sc_take": [], "bot_t": 2.0, "prev_b": 0,
		"max_v": 0.0, "shield_t": 0.0, "ring": null, "slick_t": 0.0, "fined_t": 0.0, "bdrift": 0.0, "shortcuts": 0,
		"lap_times": [], "c": o.KD.new_state(o.BASE_SPEED), "inp": {}, "kin_q": [], "kin_seq": 0,
		"kin_last": [Vector2.ZERO, 0], "kin_t": -9.0, "gas_t": -1.0, "draft": 0.0, "pad_cd": 0.0, "bot_gas": 0.0}
	o.racers.append(r)
	o.by_pid[pid] = r
	if not cpu:
		o.Net.players[pid] = {"name": nm}
	return r


static func snap_r(r: Dictionary) -> Dictionary:
	var c: Dictionary = r.c
	return {"pid": r.pid, "laps": r.laps, "next_cp": r.next_cp, "last_cp": r.last_cp, "s": r.s, "prog": r.prog,
		"fin": r.fin, "fin_t": r.fin_t, "lap_t0": r.lap_t0, "best_lap": r.best_lap, "lap_times": r.lap_times.duplicate(), "rank": r.rank,
		"item": r.item, "spin_t": r.spin_t, "shield_t": r.shield_t, "jet_t": r.jet_t, "slick_t": r.slick_t,
		"fined_t": r.fined_t, "spun": r.spun, "pies_hit": r.pies_hit, "draft": r.draft, "pad_cd": r.pad_cd, "gas_t": r.gas_t,
		"boost_t": c.boost_t, "boost_pow": c.boost_pow, "bog_t": c.bog_t, "rocket": r.get("rocket", false),
		"vel": L.v3(r.kart.linear_velocity)}


## A racer's lap state (the race steps).
static func snap_lap(r: Dictionary) -> Dictionary:
	return {"pid": r.pid, "laps": r.laps, "next_cp": r.next_cp, "last_cp": r.last_cp, "s": r.s, "prog": r.prog,
		"fin": r.fin, "fin_t": r.fin_t, "best_lap": r.best_lap, "lap_times": r.lap_times.duplicate(), "rank": r.rank}


## The race's state and everything it said since the last snapshot (lap: the racers' lap state only).
func _snap(o, lap := false) -> Dictionary:
	var rs: Array = []
	for r in o.racers:
		rs.append(snap_lap(r) if lap else snap_r(r))
	var d := {"racers": rs, "first_fin_t": o._first_fin_t, "any_fin": o._any_fin, "fin_order": o._fin_order.map(func(x): return x.pid),
		"ann": o.game.announces.duplicate(), "snd": o.sounds.duplicate(), "log": o.Net.lines.duplicate(),
		"lab_m": o.lab_m.duplicate(), "snd_log": o.snd_log.duplicate(), "fx": o.game.fx_log.duplicate()}
	o.game.announces.clear()
	o.sounds.clear()
	o.Net.lines.clear()
	o.game.fx_log.clear()
	return d


## The point s metres along the lap (any lap), on the centre line, `lat` m to the right.
func _at_s(t, s: float, lat: float) -> Vector2:
	var n: int = t.wp.size()
	var ss := fposmod(s, t.lap_len)
	var i := 0
	while i < n - 1 and float(t.cum[i + 1]) <= ss:
		i += 1
	var a: Vector2 = t.wp[i]
	var b: Vector2 = t.wp[(i + 1) % n]
	var f := (ss - float(t.cum[i])) / maxf(float(t.cum[i + 1]) - float(t.cum[i]), 0.001)
	var d := (b - a).normalized()
	return a.lerp(b, f) + Vector2(-d.y, d.x) * lat


func _races(scr) -> Array:
	var out: Array = []
	# [track, laps, racers [pid, name, cpu, speed m/s, lane], dt, ticks, solo, extra]
	var specs := [
		["court", 2, [[1, "Ann", false, 17.0, 0.0], [901, "Gary Next Door", true, 18.5, 1.5], [902, "Mrs. Henderson", true, 16.0, -1.5], [2, "Bob", false, 15.5, 0.8]], 0.25, 330, ""],
		["beach", 1, [[1, "Ann", false, 19.0, 0.0], [901, "Coach Dave", true, 17.0, 2.0], [902, "Little Timmy", true, 16.5, -2.0]], 0.2, 230, ""],
		["park", 1, [[1, "Solo", false, 15.0, 1.0], [901, "Grandpa Lou", true, 17.5, -1.0], [902, "The Paperboy", true, 14.0, 0.0]], 0.25, 220, ""],
		["court", 2, [[1, "Ann", false, 14.0, 0.0], [2, "Bob", false, 13.0, 1.0], [901, "Gary Next Door", true, 12.0, -1.0]], 0.5, 90, "timeout"],
	]
	for k in specs.size():
		var sp: Array = specs[k]
		var o = _fresh(scr, sp[0])
		o.laps = sp[1]
		var speeds := {}
		var lanes := {}
		for i in sp[2].size():
			var rr: Array = sp[2][i]
			_racer(o, rr[0], rr[1], rr[2], i)
			speeds[rr[0]] = rr[3]
			lanes[rr[0]] = rr[4]
		var steps: Array = []
		var dt: float = sp[3]
		for tick in sp[4]:
			o.race_t += dt
			o._clock += dt
			for r in o.racers:
				if r.fin:
					continue
				# start 6 m behind the line (the grid), then along the lap
				var s: float = -6.0 + float(speeds[r.pid]) * float(o.race_t)
				var pos := _at_s(o.T, s, float(lanes[r.pid]))
				r.kart.global_position = Vector3(pos.x, 0.5, pos.y)
				o._progress(r, pos)
			o._rank()
			steps.append(_snap(o, true))
		if sp[5] == "timeout":
			o.timed_out = true
		o.awarded = []
		var res: String = o._race_results_text()
		out.append({"id": "race %d %s" % [k, sp[0]], "in": {"track": sp[0], "laps": sp[1], "racers": sp[2], "dt": dt,
			"ticks": sp[4], "timeout": sp[5] == "timeout"}, "out": {"steps": steps, "results": res, "awarded": o.awarded,
			"winner": o.winner_pid, "hud": o.hud(), "records": _rec(o.records_stats())}})
	return out


static func _rec(d: Dictionary) -> Dictionary:
	var o := {}
	for k in d:
		var e: Dictionary = d[k].duplicate()
		var by := {}
		for p in e.by:
			by[str(p)] = e.by[p]
		e["by"] = by
		if e.has("notes"):
			var nt := {}
			for p in e.notes:
				nt[str(p)] = e.notes[p]
			e["notes"] = nt
		o[k] = e
	return o


# ------------------------------------------------------------------ tables

func _tables(scr) -> Array:
	var o = _fresh(scr, "court")
	var items: Array = []
	var ctl: Array = []
	for x in [-1.0, -0.7071, -0.5, -0.2, 0.0, 0.004, 0.3, 0.7071, 1.0]:
		for y in [-1.0, -0.7071, -0.4, 0.0, 0.2, 0.7071, 1.0]:
			for b in [0, 1, 2, 16, 32, 34, 17]:
				for pr in [0, 1, 16]:
					var raw := Vector2(x, y)
					ctl.append({"raw": L.v2(raw), "b": b, "pressed": pr, "out": o._ctl_from(raw, b, pr)})
	items.append({"id": "ctl_from", "in": {}, "out": ctl})
	var flags: Array = []
	for drift in [false, true]:
		for lvl in [0, 1, 2, 3]:
			for dir in [-1.0, 1.0]:
				for bt in [0.0, 0.4]:
					for gnd in [false, true]:
						for top in [13.5, 11.0]:
							var c: Dictionary = o.KD.new_state(13.5)
							c.drift = drift
							c.lvl = lvl
							c.dir = dir
							c.boost_t = bt
							c.gnd = gnd
							c.top = top
							for driven in [false, true]:
								for dr in [false, true]:
									flags.append({"in": [drift, lvl, dir, bt, gnd, top, driven, dr], "out": o._flags(c, driven, dr)})
	items.append({"id": "flags", "in": {}, "out": flags})
	var ords: Array = []
	for n in 131:
		ords.append(o._ord(n))
	items.append({"id": "ord", "in": {}, "out": ords})
	var clocks: Array = []
	for t in [0.0, 0.04, 0.05, 9.96, 59.94, 59.96, 60.0, 61.25, 125.55, 599.99, 3600.5]:
		clocks.append([t, o._clock_str(t)])
	items.append({"id": "clock_str", "in": {}, "out": clocks})
	return items


func _roll(scr) -> Array:
	var items: Array = []
	for n in [1, 2, 3, 4, 6, 8, 12, 16]:
		for rank in n:
			var o = _fresh(scr, "court")
			for i in n:
				_racer(o, 900 + i, "R%d" % i, true, i)
			var r: Dictionary = o.racers[rank]
			r.rank = rank
			var got: Array = []
			seed(7000 + n * 100 + rank)
			for k in 40:
				got.append(o._roll_item(r))
			items.append({"id": "n=%d rank=%d" % [n, rank], "in": {"n": n, "rank": rank, "seed": 7000 + n * 100 + rank, "draws": 40}, "out": got})
	return items


# ------------------------------------------------------------------ effects

func _effects(scr) -> Array:
	var items: Array = []
	# 1. boosts: longest wins, strongest wins (only while one is running)
	var o = _fresh(scr, "court")
	var r: Dictionary = _racer(o, 1, "Ann", false, 0)
	var steps: Array = []
	for g in [[1.0, 1.38], [0.5, 1.25], [2.0, 1.1], [0.0, 2.0]]:
		o._give_boost(r, g[0], g[1])
		steps.append(snap_r(r))
	r.c.boost_t = 0.0
	o._give_boost(r, 0.3, 1.05)
	steps.append(snap_r(r))
	items.append({"id": "give_boost", "in": {"ops": [[1.0, 1.38], [0.5, 1.25], [2.0, 1.1], [0.0, 2.0], ["reset"], [0.3, 1.05]]}, "out": steps})
	# 2. pads: the cooldown, on / off the pad, the height
	for track in ["court", "beach", "park"]:
		o = _fresh(scr, track)
		r = _racer(o, 1, "Ann", false, 0)
		var ops: Array = []
		var pd: Array = o.T.pads[0]
		var c: Vector2 = pd[0]
		var d: Vector2 = pd[1]
		var ys: float = o.T.ground_h(c)
		for st in [[c - d * 4.0, 0.0], [c, 0.42], [c + d * 0.5, 0.42], [c + d * 1.0, 0.42], [c, 3.0], [c, 0.42], [c + d * 1.4, 0.42]]:
			ops.append([L.v2(st[0]), ys + float(st[1])])
		steps = []
		var k := 0
		for op in ops:
			var p := Vector2(op[0][0], op[0][1])
			r.kart.global_position = Vector3(p.x, op[1], p.y)
			o._pads(r, p, 0.25 if k != 5 else 0.7)
			steps.append({"r": snap_r(r), "ev": _snap(o)})
			k += 1
		items.append({"id": "pads " + track, "in": {"track": track, "ops": ops, "dts": [0.25, 0.25, 0.25, 0.25, 0.25, 0.7, 0.25]}, "out": steps})
	# 3. draft: tucked in behind another kart at speed, then not
	o = _fresh(scr, "court")
	var a: Dictionary = _racer(o, 1, "Ann", false, 0)
	var b: Dictionary = _racer(o, 901, "Gary Next Door", true, 1)
	var dops: Array = []
	for i in 30:
		var gap: float = 6.0 if i < 22 else 20.0
		var lat: float = 0.3 if i % 5 != 4 else 0.9
		var spd: float = 12.0 if i != 10 else 8.0
		var yaw: float = 0.0 if i != 15 else 0.9
		dops.append([gap, lat, spd, yaw])
	steps = []
	for op in dops:
		a.kart.global_position = Vector3(0, 0.5, 0)
		a.kart.global_basis = Basis()
		a.kart.linear_velocity = Vector3(0, 0, -float(op[2]))
		a.c.gnd = true
		b.kart.global_position = Vector3(float(op[1]), 0.5, -float(op[0]))
		b.kart.global_basis = Basis(Vector3.UP, float(op[3]))
		o._draft(a, 0.1)
		steps.append({"r": snap_r(a), "ev": _snap(o)})
	items.append({"id": "draft", "in": {"ops": dops, "dt": 0.1}, "out": steps})
	# 4. bumps: overlapping karts pushed apart, a boosting one heavier, the bump sound's cooldown
	o = _fresh(scr, "court")
	var bops: Array = [
		[[0, 0.5, 0], [1.2, 0.5, 0], [3, 0, 0], [-1, 0, 0], 0.0, 0.0, 0.0],
		[[0, 0.5, 0], [0.4, 0.5, 1.0], [0, 0, -5], [0, 0, 2], 0.5, 0.0, 0.1],
		[[0, 0.5, 0], [1.0, 0.5, 0], [6, 0, 0], [0, 0, 0], 0.0, 0.0, 0.2],
		[[0, 0.5, 0], [1.0, 0.5, 0], [6, 0, 0], [0, 0, 0], 0.0, 0.3, 0.7],
		[[0, 0.5, 0], [1.0, 2.0, 0], [6, 0, 0], [0, 0, 0], 0.0, 0.0, 0.8],
		[[0, 0.5, 0], [3.0, 0.5, 0], [6, 0, 0], [0, 0, 0], 0.0, 0.0, 0.9],
		[[5, 0.5, 5], [5.5, 0.5, 5.9], [1, 0, 2], [-2, 0, 0.5], 0.0, 0.0, 1.0],
	]
	a = _racer(o, 1, "Ann", false, 0)
	b = _racer(o, 2, "Bob", false, 1)
	steps = []
	for op in bops:
		a.kart.global_position = Vector3(op[0][0], op[0][1], op[0][2])
		b.kart.global_position = Vector3(op[1][0], op[1][1], op[1][2])
		a.kart.linear_velocity = Vector3(op[2][0], op[2][1], op[2][2])
		b.kart.linear_velocity = Vector3(op[3][0], op[3][1], op[3][2])
		a.c.boost_t = op[4]
		b.jet_t = op[5]
		o._clock = op[6]
		o._bumps()
		steps.append({"a": L.v3(a.kart.linear_velocity), "b": L.v3(b.kart.linear_velocity), "ev": _snap(o)})
	items.append({"id": "bumps", "in": {"ops": bops}, "out": steps})
	# 5. spin / shield: a floatie takes it, finished karts are out of it, a second spin doesn't stack
	o = _fresh(scr, "court")
	a = _racer(o, 1, "Ann", false, 0)
	b = _racer(o, 901, "Gary Next Door", true, 1)
	a.kart.linear_velocity = Vector3(0, 0, -12)
	a.c.boost_t = 0.6
	a.jet_t = 1.0
	steps = []
	var sops: Array = [["spin", 1, 901, 1.1], ["spin", 1, 901, 1.1], ["clear", 1], ["shield", 1, 2.0], ["spin", 1, 901, 1.1],
		["spin", 1, 1, 0.8], ["fin", 901], ["spin", 901, 1, 1.0], ["spin", 1, 0, 0.5]]
	for op in sops:
		var res = null
		match op[0]:
			"spin":
				var by = o.by_pid.get(op[2])
				res = o._spin(o.by_pid[op[1]], op[3], by, "test")
			"clear":
				o.by_pid[op[1]].spin_t = 0.0
			"shield":
				o.by_pid[op[1]].shield_t = op[2]
			"fin":
				o.by_pid[op[1]].fin = true
		steps.append({"res": res, "a": snap_r(a), "b": snap_r(b), "ev": _snap(o)})
	items.append({"id": "spin", "in": {"ops": sops}, "out": steps})
	# 6. the grid: CPUs floor it at their bot_gas, a human's last input; rocket starts and floods at GO
	o = _fresh(scr, "court")
	var gops := [[1, false, 0.0], [901, true, 0.9], [902, true, 2.6], [903, true, 0.05], [2, false, 0.0]]
	for gi in gops.size():
		var rr: Dictionary = _racer(o, gops[gi][0], "R%d" % gi, gops[gi][1], gi)
		rr.bot_gas = gops[gi][2]
	o.by_pid[1].kin_t = 0.0
	o.by_pid[1].kin_last = [Vector2(0, -1), 0]
	o.by_pid[2].kin_t = 0.0
	o.by_pid[2].kin_last = [Vector2.ZERO, 2]
	steps = []
	o._grid_t = 4.0
	o._clock = 0.1
	var human_gas := {1: 3.0, 2: 0.8}   # (when each human presses: the input they hold from then)
	while o._grid_t > 0.0:
		o._grid_t -= 0.1
		for rr in o.racers:
			if not rr.cpu:
				rr.kin_last = [Vector2(0, -1) if o._grid_t <= float(human_gas[rr.pid]) else Vector2.ZERO, 0]
			o._grid_gas(rr)
		steps.append(o.racers.map(func(x): return x.gas_t))
	o._start_boosts()
	var after: Array = []
	for rr in o.racers:
		after.append(snap_r(rr))
	items.append({"id": "grid", "in": {"racers": gops, "human_gas": [[1, 3.0], [2, 0.8]], "grid_t": 4.0, "dt": 0.1}, "out": {"gas": steps, "after": after, "ev": _snap(o)}})
	# 7. CPU rubber band
	o = _fresh(scr, "court")
	var progs := [[1, false, 100.0], [2, false, 60.0], [901, true, 130.0], [902, true, 40.0], [903, true, 80.0], [904, true, 20.0]]
	for gi in progs.size():
		var rr: Dictionary = _racer(o, progs[gi][0], "R%d" % gi, progs[gi][1], gi)
		rr.prog = progs[gi][2]
	o.Net.bots[2] = true
	var band: Array = []
	for rr in o.racers:
		band.append(o._cpu_band(rr))
	o.Net.bots.clear()
	for rr in o.racers:
		band.append(o._cpu_band(rr))
	items.append({"id": "cpu_band", "in": {"racers": progs, "bot_pids": [2]}, "out": band})
	return items


# ------------------------------------------------------------------ cups, results, HUD, prompt

func _cups(scr) -> Array:
	var items: Array = []
	var cupd: Dictionary = scr.CUPS[1]
	var o = _fresh(scr, cupd.tracks[0])
	var who := [[1, "Ann", false], [2, "Bob", false], [901, "Gary Next Door", true], [902, "Coach Dave", true], [903, "Barb (HOA)", true]]
	var places := [[2, 0, 1, 4, 3], [0, 3, 1, 2, 4], [1, 2, 0, 3, 4], [3, 0, 4, 1, 2]]
	scr.set("cup", {"id": cupd.id, "race": 0, "pts": {}, "names": {}, "cpu": {}, "places": {}, "play": {}})
	var races: Array = []
	for k in 4:
		o = _fresh_keep_cup(scr, cupd.tracks[k])
		var c: Dictionary = scr.get("cup")
		c.race = k
		for i in who.size():
			var rr: Dictionary = _racer(o, who[i][0], who[i][1], who[i][2], i)
			var pl: int = places[k][i]
			rr.fin = true
			rr.fin_t = 60.0 + pl * 3.5
			rr.best_lap = 19.5 + pl * 1.1 + i * 0.05
			rr.laps = 3
			rr.drifts = (i * 3 + k) % 5
			rr.pies_hit = (i + k) % 3
			rr.spun = (i * 2 + k) % 4
			rr.respawns = i % 2
			rr.shortcuts = (i + k) % 4
		o.play_time = {1: 120.0 + k, 2: 118.0 + k}
		o.state = "done"
		o.awarded = []
		o._cup_race_over()
		var c2: Dictionary = scr.get("cup")
		var st: Dictionary = o.standings({}) if k < 3 else {}
		var res := ""
		if k == 3:
			res = o.results_text()
		races.append({"cup": _jd(c2), "state": o.state, "stand_t": o._stand_t, "last_standings": _jd(o.last_standings),
			"standings": _jd(st), "label": o.cup_label(), "results": res, "awarded": o.awarded, "winner": o.winner_pid,
			"hud": o.hud(), "ev": _snap(o)})
	items.append({"id": "cup " + cupd.id, "in": {"cup": cupd.id, "who": who, "places": places}, "out": races})
	# a cup the CPUs win (one human, not first on points)
	scr.set("cup", {"id": "cup_picnic", "race": 3, "pts": {"901": 40, "1": 30, "902": 12}, "names": {"901": "Gary Next Door", "1": "Solo", "902": "Coach Dave"},
		"cpu": {"901": true, "1": false, "902": true}, "places": {"901": [1, 1, 2], "1": [2, 3, 1], "902": [3, 2, 3]}, "play": {}})
	o = _fresh_keep_cup(scr, "factory")
	for i in 3:
		var rr: Dictionary = _racer(o, [901, 1, 902][i], ["Gary Next Door", "Solo", "Coach Dave"][i], i != 1, i)
		rr.fin = true
		rr.fin_t = 70.0 + i
		rr.best_lap = 22.0 + i
	o.awarded = []
	var res2: String = o.results_text()
	items.append({"id": "cup cpu wins", "in": {}, "out": {"results": res2, "awarded": o.awarded, "winner": o.winner_pid, "cup": _jd(scr.get("cup"))}})
	# the prompt line over many kart states
	o = _fresh(scr, "court")
	var prompts: Array = []
	for st in ["race", "grid"]:
		for pos in [1, 2, 3, 11, 12, 13, 21, 22]:
			for lap in [1, 3]:
				for it in ["", "pie", "jet", "hoa"]:
					for extra in ["", "roll", "shield", "drift0", "drift3", "spin", "slick", "fined", "fin"]:
						var me := {"pos": pos, "n": 8, "lap": lap, "laps": 3, "item": it, "roll": extra == "roll", "fin": extra == "fin",
							"drift": (0 if extra == "drift0" else (3 if extra == "drift3" else -1)), "state": st, "jet": false,
							"spin": extra == "spin", "shield": extra == "shield", "fined": extra == "fined", "slick": extra == "slick"}
						o._me = me
						prompts.append([me, o.drive_prompt_for(null)])
	o._me = {}
	prompts.append([{}, o.drive_prompt_for(null)])
	items.append({"id": "prompts", "in": {}, "out": prompts})
	# the HUD: grid / race, a cup label
	var huds: Array = []
	for cupx in [{}, {"id": "cup_inferno", "race": 2}]:
		scr.set("cup", cupx)
		o = _fresh_keep_cup(scr, "alley")
		for st in ["grid", "race", "standings"]:
			for gt in [5.0, 2.0]:
				o.state = st
				o._grid_t = gt
				o.time_left = 123.5
				huds.append([st, gt, cupx.get("id", ""), o.hud()])
	scr.set("cup", {})
	items.append({"id": "hud", "in": {}, "out": huds})
	return items


func _fresh_keep_cup(scr, track: String):
	var o = scr.new()
	o.T = ld.track(track)
	o.track_id = track
	return o


## A Dictionary with int keys turned to strings (JSON), recursively.
static func _jd(v):
	if v is Dictionary:
		var o := {}
		for k in v:
			o[str(k)] = _jd(v[k])
		return o
	if v is Array:
		return v.map(func(x): return _jd(x))
	return v
