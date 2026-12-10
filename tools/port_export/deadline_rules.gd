extends RefCounted
## Golden cases: the pure and small stateful rules of games/deadline/game.gd (C#: port/core/Deadline/
## DeadlineRules.Basics.cs, DeadlineRules.Box.cs, DeadlineHits.cs; tests: port/tests/Deadline/DeadlineBasicsTests.cs,
## DeadlineHitsTests.cs). Card P4-DL-02 (for P4-DL-05 and P4-DL-06).
##   statics: count_for, cap_for, spawn_delay, hp_for, clock_text, is_drill, speed_roll, in_cab, mag_of, res_of,
##            _full, _can_reload, _full_mag, _nslots (game.gd:455-491, 657-683, 813, 923, 1049-1061, 1418, 6834).
##   players: a seeded squad (pl, bodies, peers / bots, stage) then _pstate (fresh), _cur_weapon, _held, _swap,
##            _cancel_reload, _shift_n, _has_people, _has_up_people, _is_bot, _standing_positions, unstuck_allowed,
##            is_over (game.gd:451-461, 580-582, 626-650, 1093-1102, 1324-1334, 1374-1390, 9250-9256).
##   picks:   global randf/randi seeded per item: _pick_kind, _pick_speed, _pick_entry (game.gd:1001-1090), _roll
##            (2446-2460) with skip lists; out ends with the next randi() so the draw count is checked too.
##   box:     box_price, _box_pos, _box_at, _box_spots, _sale_open (2463-2492) on seeded box / sale / surplus states.
##   rays:    _ray_sphere, _ray_cyl, _head_pos, _ray_zombie, _ceil_clip (1995-2063, 2167-2202), random rays.
##   wobble:  _wobble with a seeded RandomNumberGenerator and with the global one (2068-2077).
##   seen:    _zhist_push / _seen sessions (2079-2122): 80 ticks of 1/60 s from _now = 0; every tick each coworker
##            moves x += 0.05, z -= 0.03 (after that tick's _now step), at step 40 the first one is erased (if more
##            than one), at step 50 "added" (id 99) arrives, then _zhist_push; ops = [step, id, lag] lookups after it.
##   hits:    _headshot (camera / no camera / CEO) and _hit with scripted crowd.damage results: the log
##            (damage calls), money, earn and _marks_out after each (2340-2364, 2910-2917, 4228-4232).
## The rules call crowd.damage / game.* through the shims of _deadline_game.gd; their calls are in "log".

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "SPAWN_DELAY", "SPAWN_MIN", "CAP", "HIT_PAY", "BOT_HEAD", "WEAPONS", "ROLLS",
	"SLOTS", "BOX_PRICE", "SURPLUS_PRICE", "ROUND_RAMP", "NADE_START", "HEAD_R", "ZHIST_T", "MARK_RANK", "_WKEYS",
	"PERK_INFO", "DOWN_DMG", "DOWN_RES"]
const VARS := ["pl", "stage", "stage_t", "round_no", "queue", "box", "sale", "surplus_t", "fire_drill", "_entries",
	"room_open", "_now", "_zhist", "pink_t", "double_t", "_marks_out", "hit_marks", "grid"]
const FUNCS := ["_pstate", "_weapon", "mag_of", "res_of", "_fill", "_full", "_nslots", "is_over", "_is_bot",
	"_has_up_people", "_has_people", "_shift_n", "count_for", "cap_for", "spawn_delay", "hp_for", "in_cab", "clock_text",
	"_pick_kind", "is_drill", "speed_roll", "_pick_speed", "_pick_entry", "_standing_positions", "_on_floor", "_swap",
	"_cancel_reload", "_cur_weapon", "_held", "_can_reload", "_full_mag", "unstuck_allowed",
	"_roll", "box_price", "_box_pos", "_box_at", "_box_spots", "_sale_open",
	"_head_pos", "_ray_sphere", "_ray_cyl", "_ray_zombie", "_wobble", "_zhist_push", "_seen", "_ceil_clip",
	"_headshot", "_hit", "_earn", "_mark", "_bot_vary"]
const PERKS := ["BULWARK BITTERS", "TRIGGER TONIC", "LAZARUS PILLS", "SHOCKWAVE SCHNAPPS", "PACKHORSE PORTER",
	"QUICKDRAW RYE", "ADRENAL SHOT"]


var scr: GDScript
var W: Array = []   # weapon names in WEAPONS order


func _new():
	var m = scr.new()
	m.grid = m.Grid.new()
	return m


func _weapon_j(w: Dictionary) -> Dictionary:
	return {"w": w.w, "ammo": w.ammo, "res": w.get("res", 0), "up": w.get("up", false)}


func _rand_weapon(m, g: RandomNumberGenerator) -> Dictionary:
	var w: Dictionary = m._weapon(W[g.randi_range(0, W.size() - 1)], g.randf() < 0.3)
	if g.randf() < 0.5:
		w.ammo = g.randi_range(0, maxi(0, int(w.ammo)))
	if g.randf() < 0.3:
		w.res = g.randi_range(0, maxi(0, int(w.res)))
	return w


func run(w) -> void:
	var gg = G.new()
	scr = gg.build("deadline_rules", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS})
	if scr == null:
		return
	W = scr.get_script_constant_map()["WEAPONS"].keys()
	var g := RandomNumberGenerator.new()
	g.seed = 1313013
	_statics(w, g)
	_players(w, g)
	_picks(w, g)
	_box(w, g)
	_rays(w, g)
	_wobble(w, g)
	_seen(w, g)
	_hits(w, g)


func _statics(w, g: RandomNumberGenerator) -> void:
	var m = _new()
	var items: Array = []
	for r in range(0, 41):
		var counts: Array = []
		for n in range(0, 13):
			counts.append(scr.count_for(r, n))
		items.append({"id": "round %d" % r, "in": {"r": r}, "out": {"count_for": counts, "spawn_delay": scr.spawn_delay(r),
			"hp_for": scr.hp_for(r), "clock_text": scr.clock_text(r), "is_drill": scr.is_drill(r), "cap_for": scr.cap_for(r % 21)}})
	for r in [-5, -1, 47, 60, 61, 100]:
		items.append({"id": "round %d" % r, "in": {"r": r}, "out": {"count_for": [scr.count_for(r, 1), scr.count_for(r, 4)],
			"spawn_delay": scr.spawn_delay(r), "hp_for": scr.hp_for(r), "clock_text": scr.clock_text(r), "is_drill": scr.is_drill(r), "cap_for": scr.cap_for(-1)}})
	for k in 300:
		var r := g.randi_range(0, 30)
		var x: float = [0.0, 0.5, 0.999, 1.0][k] if k < 4 else g.randf()
		items.append({"id": "speed#%d" % k, "in": {"r": r, "x": x}, "out": {"speed": scr.speed_roll(r, x)}})
	for k in 200:
		var p := Vector3(snappedf(g.randf_range(-3.0, 3.0), 0.01), snappedf(g.randf_range(-1.0, 4.0), 0.01), snappedf(g.randf_range(16.0, 22.0), 0.01))
		items.append({"id": "cab#%d" % k, "in": {"pos": G.v3(p)}, "out": {"in_cab": scr.in_cab(p)}})
	for k in 300:
		var wp := _rand_weapon(m, g)
		if k % 10 == 3:
			wp.erase("res")
		if k % 10 == 4:
			wp.erase("up")
		var s := {"perks": []}
		if g.randf() < 0.4:
			s.perks = ["PACKHORSE PORTER"] if g.randf() < 0.5 else ["TRIGGER TONIC", "PACKHORSE PORTER"]
		var wj := {"w": wp.w, "ammo": wp.ammo}
		if wp.has("res"):
			wj["res"] = wp.res
		if wp.has("up"):
			wj["up"] = wp.up
		items.append({"id": "weapon#%d" % k, "in": {"w": wj, "perks": s.perks},
			"out": {"mag_of": scr.mag_of(wp), "res_of": scr.res_of(wp), "full": scr._full(wp), "can_reload": scr._can_reload(wp),
				"nslots": scr._nslots(s)}})
	for code in range(-1, 20) + range(100, 120):
		items.append({"id": "code %d" % code, "in": {"code": code}, "out": {"full_mag": scr._full_mag(code)}})
	w.write_case("statics", SRC, items)


## A seeded squad on a fresh composite: players with states, slots, perks, bodies, peers and bots.
func _squad(m, g: RandomNumberGenerator) -> Array:
	var setup: Array = []
	m.stage = ["break", "wave", "elevator", "wait", "over"][g.randi_range(0, 4)]
	m.Net.lab = ["", "deadline_export", "smoke", "deadline_shift"][g.randi_range(0, 3)]
	for k in g.randi_range(1, 6):
		var pid: int = [1, 2, 3, 940, 941, 7][k - 1] if g.randf() < 0.8 else g.randi_range(2, 999)
		if m.pl.has(pid):
			continue
		var body := g.randf() < 0.85
		if body:
			G.add_player(m, pid, Vector3(snappedf(g.randf_range(-40.0, 40.0), 0.1), [0.0, 1.0, 5.5][g.randi_range(0, 2)], snappedf(g.randf_range(-31.0, 17.0), 0.1)))
		var peer := g.randf() < 0.6
		var bot := g.randf() < 0.3
		if peer:
			m.Net.peers.append(pid)
		if bot:
			m.Net.bots.append(pid)
		var s: Dictionary = m._pstate(pid)
		s.st = g.randi_range(0, 4)
		s.slots = []
		for j in g.randi_range(0, 3):
			s.slots.append(_rand_weapon(m, g))
		s.cur = g.randi_range(-1, 3)
		if g.randf() < 0.4:
			s.perks = [PERKS[g.randi_range(0, 6)]]
		if int(s.st) == 1 and g.randf() < 0.7:
			s.loaner = m._weapon("P9 PISTOL")
		var row := {"pid": pid, "body": body, "peer": peer, "bot": bot, "st": s.st, "cur": s.cur, "perks": s.perks,
			"slots": (s.slots as Array).map(_weapon_j), "loaner": _weapon_j(s.loaner) if s.has("loaner") else null}
		if body:
			row["pos"] = G.v3(m.game.players_by_peer[pid].global_position)
		setup.append(row)
	return setup


func _players(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 120:
		var m = _new()
		var setup := _squad(m, g)
		var fresh: Dictionary = m._pstate(12345)
		var fj := {}
		for key in fresh:
			fj[str(key)] = fresh[key] if not key in ["slots"] else (fresh[key] as Array).map(_weapon_j)
		m.pl.erase(12345)
		var per: Array = []
		for row in setup:
			var s: Dictionary = m.pl[row.pid]
			var o := {"pid": row.pid, "is_bot": m._is_bot(row.pid)}
			o["held"] = _weapon_j(m._held(s))
			o["cur_weapon"] = _weapon_j(m._cur_weapon(s))
			o["cur"] = s.cur
			o["nslots"] = scr._nslots(s)
			var fp = m.game.players_by_peer.get(row.pid)
			o["unstuck"] = m.unstuck_allowed(fp) if fp != null else m.unstuck_allowed({"peer_id": row.pid})
			m._swap(fp, s)
			o["after_swap"] = {"cur": s.cur, "cd": s.cd, "rl": s.rl, "swaps": s.swaps, "held": _weapon_j(m._held(s))}
			per.append(o)
		var st: Array = []
		for v in m._standing_positions():
			st.append(G.v2(v))
		items.append({"id": "squad#%d" % k, "in": {"stage": m.stage, "lab": m.Net.lab, "players": setup},
			"out": {"fresh": fj, "per": per, "shift_n": m._shift_n(), "has_people": m._has_people(), "has_up_people": m._has_up_people(),
				"standing": st, "is_over": m.is_over()}})
	w.write_case("players", SRC, items)


func _picks(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	var Crowd = scr.get_script_constant_map()["Crowd"]
	for k in 150:
		var m = _new()
		m.Net.lab = "deadline_export"
		var setup := _squad(m, g)
		m.round_no = g.randi_range(0, 20)
		m.fire_drill = g.randf() < 0.15
		var zs: Array = []
		for j in g.randi_range(0, 5):
			var kk: int = g.randi_range(0, 5) if g.randf() < 0.5 else 3
			m.crowd.z[j + 1] = {"k": kk}
			zs.append(kk)
		# entries: the real _build_entries shape (window / vent / stairs), a seeded set of open rooms
		var floor_s = scr.get_script_constant_map()["Floor"]
		for wi in floor_s.WINDOWS.size():
			var geo: Array = floor_s.window_geo(wi)
			m._entries.append({"kind": "window", "w": wi, "room": floor_s.WINDOWS[wi][0], "pos": geo[0] - (geo[1] as Vector2) * 0.8})
		for v in floor_s.VENTS:
			m._entries.append({"kind": "vent", "room": v[0], "pos": Vector2(v[1], v[2])})
		m._entries.append({"kind": "stairs", "room": floor_s.STAIRS[0], "pos": Vector2(floor_s.STAIRS[1], floor_s.STAIRS[2])})
		m.room_open.resize(floor_s.ROOMS.size())
		var opened: Array = []
		for r in floor_s.ROOMS.size():
			m.room_open[r] = r == floor_s.FARM or (k % 7 != 0 and g.randf() < 0.4)
			opened.append(m.room_open[r])
		var skip: Array = []
		for j in g.randi_range(0, 3) if k % 9 != 4 else 0:
			skip.append(scr.get_script_constant_map()["ROLLS"][g.randi_range(0, 17)][0])
		if k == 4:
			skip = W.duplicate()   # every roll skipped: ROLLS[0]
		var sd := 70000 + k
		seed(sd)
		var kinds: Array = []
		for j in 4:
			kinds.append(m._pick_kind())
		var speeds: Array = []
		for j in 3:
			speeds.append(m._pick_speed(0))
		var entries: Array = []
		for j in 4:
			var e: Dictionary = m._pick_entry()
			entries.append(-1 if e.is_empty() else m._entries.find(e))
		var rolls: Array = []
		for j in 5:
			rolls.append(m._roll(skip))
		items.append({"id": "picks#%d" % k, "in": {"seed": sd, "round": m.round_no, "fire_drill": m.fire_drill, "zeds": zs,
			"open": opened, "skip": skip, "stage": m.stage, "players": setup},
			"out": {"kinds": kinds, "speeds": speeds, "entries": entries, "rolls": rolls, "after": randi()}})
	w.write_case("picks", SRC, items)


func _box(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 80:
		var m = _new()
		var states := ["idle", "spin", "offer", "moving", "gone"]
		m.box = {"spot": g.randi_range(0, 7), "state": states[g.randi_range(0, 4)], "t": 0.0, "owner": 0, "item": "", "uses": 0, "limit": 8}
		m.surplus_t = 0.0 if g.randf() < 0.5 else snappedf(g.randf_range(0.0, 30.0), 0.1)
		var pre: Array = []
		if g.randf() < 0.3:
			var sp: int = g.randi_range(0, 7)
			m.sale[sp] = {"spot": sp, "state": "idle", "t": 0.0, "owner": 0, "item": "", "uses": 0, "limit": 99, "paid": 0}
			pre.append(sp)
		var before := {"price": m.box_price(), "spots": m._box_spots(), "pos": G.v2(m._box_pos()), "pos3": G.v2(m._box_pos(3)),
			"at": range(8).map(func(i): return (m._box_at(i) as Dictionary).get("spot", -1))}
		var opened := g.randf() < 0.5
		if opened:
			m._sale_open()
		var sale: Array = []
		for i in m.sale:
			sale.append([i, m.sale[i].spot, m.sale[i].limit])
		items.append({"id": "box#%d" % k, "in": {"box": {"spot": m.box.spot, "state": m.box.state}, "surplus_t": m.surplus_t, "sale": pre, "open": opened},
			"out": {"before": before, "sale": sale, "spots": m._box_spots(),
				"at": range(8).map(func(i): return (m._box_at(i) as Dictionary).get("spot", -1))}})
	w.write_case("box", SRC, items)


func _zed(g: RandomNumberGenerator, id: int) -> Dictionary:
	var d := {"id": id, "k": g.randi_range(0, 5), "x": snappedf(g.randf_range(-10.0, 10.0), 0.01), "y": [0.0, 0.0, 0.4, 5.0][g.randi_range(0, 3)],
		"z": snappedf(g.randf_range(-10.0, 10.0), 0.01), "r": [0.42, 0.55, 0.45, 0.5, 0.4, 1.1][g.randi_range(0, 5)]}
	if g.randf() < 0.7:
		d["yaw"] = snappedf(g.randf_range(-PI, PI), 0.001)
	if g.randf() < 0.25:
		d["legs"] = g.randf() < 0.3
	return d


func _ray(g: RandomNumberGenerator) -> Array:
	var o := Vector3(snappedf(g.randf_range(-12.0, 12.0), 0.01), snappedf(g.randf_range(0.0, 3.0), 0.01), snappedf(g.randf_range(-12.0, 12.0), 0.01))
	var a := Vector3(g.randf_range(-1.0, 1.0), g.randf_range(-0.4, 0.4), g.randf_range(-1.0, 1.0)).normalized()
	return [o, a]


func _rays(w, g: RandomNumberGenerator) -> void:
	var m = _new()
	var items: Array = []
	for k in 400:
		var ra := _ray(g)
		var o: Vector3 = ra[0]
		var a: Vector3 = ra[1]
		var c := o + a * g.randf_range(-2.0, 15.0) + Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1))
		var r := g.randf_range(0.1, 1.5)
		var c2 := Vector2(c.x, c.z)
		var y0 := g.randf_range(-1.0, 2.0)
		var y1 := y0 + g.randf_range(0.2, 2.0)
		if k % 20 == 0:
			a = Vector3(0, -1, 0) if k % 40 == 0 else Vector3(1, 0, 0)
		items.append({"id": "ray#%d" % k, "in": {"o": G.v3(o), "a": G.v3(a), "c": G.v3(c), "r": r, "y0": y0, "y1": y1},
			"out": {"sphere": scr._ray_sphere(o, a, c, r), "cyl": scr._ray_cyl(o, a, c2, r, y0, y1)}})
	for k in 300:
		var d := _zed(g, k)
		var ra := _ray(g)
		var o: Vector3 = ra[0]
		var a: Vector3 = ra[1]
		if k % 2 == 0:   # aim at the head or the body most of the time
			var tgt: Vector3 = m._head_pos(d) if k % 4 == 0 else Vector3(d.x, float(d.y) + 0.8, d.z)
			a = (tgt + Vector3(g.randf_range(-0.3, 0.3), g.randf_range(-0.3, 0.3), g.randf_range(-0.3, 0.3)) - o).normalized()
		items.append({"id": "zed#%d" % k, "in": {"zed": d, "o": G.v3(o), "a": G.v3(a)},
			"out": {"head": G.v3(m._head_pos(d)), "hit": m._ray_zombie(o, a, d)}})
	for k in 300:
		var o := Vector3(snappedf(g.randf_range(-45.0, 45.0), 0.01), snappedf(g.randf_range(0.5, 8.0), 0.01), snappedf(g.randf_range(-35.0, 20.0), 0.01))
		var a := Vector3(g.randf_range(-1.0, 1.0), g.randf_range(-0.6, 0.6), g.randf_range(-1.0, 1.0)).normalized()
		if k % 25 == 0:
			a = Vector3(a.x, 0.0, a.z).normalized()
		if k % 25 == 1:
			a = Vector3(0.0, a.y, a.z).normalized()
		var t0 := g.randf_range(0.0, 2.0)
		var t1 := t0 + g.randf_range(0.5, 40.0)
		items.append({"id": "clip#%d" % k, "in": {"o": G.v3(o), "a": G.v3(a), "t0": t0, "t1": t1}, "out": {"t": scr._ceil_clip(o, a, t0, t1)}})
	w.write_case("rays", SRC, items)


func _wobble(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 200:
		var a := Vector3(g.randf_range(-1.0, 1.0), g.randf_range(-1.0, 1.0), g.randf_range(-1.0, 1.0)).normalized()
		if k % 30 == 0:
			a = Vector3.UP
		var spread: float = [0.0, 0.018, 0.05, 0.2, -0.1][k % 5]
		var sd := 40000 + k
		var rng := RandomNumberGenerator.new()
		rng.seed = sd
		var out_r: Vector3 = scr._wobble(a, spread, rng)
		seed(sd)
		var out_g: Vector3 = scr._wobble(a, spread)
		items.append({"id": "wobble#%d" % k, "in": {"a": G.v3(a), "spread": spread, "seed": sd},
			"out": {"rng": G.v3(out_r), "rng_state": rng.state, "global": G.v3(out_g), "after": randi()}})
	w.write_case("wobble", SRC, items)


func _seen(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 12:
		var m = _new()
		var start: Array = []
		for j in g.randi_range(1, 5):
			m.crowd.z[j + 1] = _zed(g, j + 1)
			start.append(m.crowd.z[j + 1].duplicate())
		var added := {}
		var ops: Array = []
		var outs: Array = []
		for step in 80:
			m._now += 1.0 / 60.0
			for id in m.crowd.z:
				var d: Dictionary = m.crowd.z[id]
				d.x = float(d.x) + 0.05
				d.z = float(d.z) - 0.03
			if step == 40 and m.crowd.z.size() > 1:
				m.crowd.z.erase(m.crowd.z.keys()[0])
			if step == 50:
				m.crowd.z[99] = _zed(g, 99)
				added = m.crowd.z[99].duplicate()
			m._zhist_push()
			if step % 7 == 3:
				var lag: float = [0.0, 0.05, 0.1, 0.3, 0.45, 2.0][g.randi_range(0, 5)]
				var id: int = m.crowd.z.keys()[g.randi_range(0, m.crowd.z.size() - 1)]
				var c: Dictionary = m._seen(m.crowd.z[id], lag)
				ops.append([step, id, lag])
				outs.append([c.x, c.y, c.z, c.get("yaw", null), c.k])
		var hist: Array = []
		for h in m._zhist:
			hist.append([h[0], (h[1] as Dictionary).size()])
		items.append({"id": "seen#%d" % k, "in": {"start": start, "added": added, "ops": ops}, "out": {"seen": outs, "hist": hist}})
	w.write_case("seen", SRC, items)


func _hits(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 200:
		var m = _new()
		m.Net.lab = "" if k % 3 == 0 else "deadline_export"
		var pid: int = [1, 2, 940][k % 3]
		var p = G.add_player(m, pid, Vector3(0, 1, 0))
		if k % 3 != 2:
			m.Net.peers.append(pid)
		if k % 5 == 1:
			m.Net.bots.append(pid)
		m._pstate(pid)
		var d := _zed(g, 7)
		if k % 11 == 0:
			d.k = 5
		m.crowd.z[7] = d
		p.has_cam = k % 2 == 0
		p.cam_o = Vector3(snappedf(g.randf_range(-6.0, 6.0), 0.01), snappedf(g.randf_range(0.5, 3.0), 0.01), snappedf(g.randf_range(-6.0, 6.0), 0.01))
		var head: Vector3 = m._head_pos(d)
		p.aim = (head + Vector3(g.randf_range(-0.4, 0.4), g.randf_range(-0.4, 0.4), g.randf_range(-0.4, 0.4)) - p.cam_o)
		if k % 13 == 0:
			p.aim = -p.aim
		var sd := 90000 + k
		seed(sd)
		var hs: bool = m._headshot(p, d)
		var after_hs := randi()
		m.pink_t = 1.0 if k % 7 == 0 else 0.0
		m.double_t = 1.0 if k % 6 == 0 else 0.0
		var results: Array = []
		for j in 3:
			results.append(g.randi_range(0, 2))
		m.crowd.results = results.duplicate()
		var hows := ["gun", "head", "melee"]
		var calls: Array = []
		for j in 3:
			m._hit(pid if j != 2 or k % 4 != 0 else 0, 7, snappedf(g.randf_range(1.0, 300.0), 0.1), Vector2(0.5, -0.5), hows[j], 0.25 * j)
			calls.append({"money": m.pl[pid]["$"], "earn": m.pl[pid].earn, "marks": m._marks_out.duplicate()})
		var mk := {}
		for key in m._marks_out:
			mk[str(key)] = m._marks_out[key]
		items.append({"id": "hit#%d" % k, "in": {"pid": pid, "lab": m.Net.lab, "peer": m.Net.peers.has(pid), "bot": m.Net.bots.has(pid),
			"zed": d, "has_cam": p.has_cam, "cam_o": G.v3(p.cam_o), "aim": G.v3(p.aim), "seed": sd, "pink_t": m.pink_t,
			"double_t": m.double_t, "results": results},
			"out": {"headshot": hs, "after": after_hs, "log": m.log, "money": m.pl[pid]["$"], "earn": m.pl[pid].earn, "marks": mk}})
	w.write_case("hits", SRC, items)
