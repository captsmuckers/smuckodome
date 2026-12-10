extends RefCounted
## Golden cases (area deadline_helpers; "deadline" is the office floor plan / grid): the pure static rules of
## games/deadline/game.gd (C#: port/core/Modes/Deadline/DeadlineRules.cs, tests: port/tests/Modes/Deadline/DeadlineRulesTests.cs).
##   consts:   WEAPONS, PERK_INFO, ROUND_RAMP, the spawn / slot / price / trap / drop numbers, ROLLS, COPY_NAMES, DROPS,
##             CALLOUTS, PERK_LETTER, ST_NAMES, _WKEYS, GUN_SFX.
##   rounds:   count_for, cap_for, spawn_delay, hp_for, clock_text, is_drill, speed_roll.
##   guns:     mag_of, res_of, _fill, _full, _nslots, _can_reload, _dry, _owns, _wcode, _full_mag, _gun_score, _wname,
##             _perk_price, _perk_bits / _perk_list, _box_state over random weapons and players.
##   rays:     _ray_sphere, _ray_cyl, _in_rect, _yaw_n, _face_off, _wobble (with a seeded RandomNumberGenerator).
##   pack:     _pack_players / _unpack_players over random player rows.
## Built from the real source with tools/port_export/_cut.gd (game.gd does not compile under --script); the crowd's
## speed constants come from games/deadline/crowd.gd the same way.

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/deadline/game.gd"
const SRC := "games/deadline/game.gd"

const CONSTS := ["SPAWN_DELAY", "SPAWN_MIN", "CAP", "WEAPONS", "GUN_SFX", "ROLLS", "COPY_REFILL", "SLOTS", "BOX_PRICE",
	"COPIER_PRICE", "TRAP_PRICE", "TRAP_ON", "TRAP_COOL", "COPY_NAMES", "DROPS", "DROP_CHANCE", "DROPS_PER_ROUND",
	"SURPLUS_PRICE", "CALLOUTS", "PERK_INFO", "MAX_PERKS", "PERK_LETTER", "ST_NAMES", "ROUND_RAMP", "_WKEYS"]
const FUNCS := ["mag_of", "res_of", "_fill", "_full", "_nslots", "count_for", "cap_for", "spawn_delay", "hp_for",
	"clock_text", "is_drill", "speed_roll", "_cancel_reload", "_can_reload", "_ray_sphere", "_ray_cyl", "_wobble", "_in_rect",
	"_yaw_n", "_face_off", "_perk_price", "_wcode", "_wname", "_pack_players", "_unpack_players", "_perk_bits", "_perk_list",
	"_box_state", "_full_mag", "_gun_score", "_dry", "_owns"]

var S = null


func _build() -> bool:
	var c = Cut.new()
	var body := c.cut(PATH, {"consts": CONSTS, "funcs": FUNCS})
	var crowd := c.cut("res://games/deadline/crowd.gd", {"consts": ["WALK", "JOG", "SPRINT"]})
	var crowd_class := "class Crowd:\n\t" + crowd.replace("\n", "\n\t")
	S = c.build("deadline_helpers", ["extends RefCounted", crowd_class, body])
	return S != null


static func _vv(v) -> Array:
	return Cut.v3(v)


func run(w) -> void:
	if not _build():
		return
	var m = S.new()
	var out := {}
	for c in CONSTS:
		out[c.to_lower()] = m.get(c)
	out["crowd"] = [m.Crowd.WALK, m.Crowd.JOG, m.Crowd.SPRINT]
	# CALLOUTS has int keys: JSON object keys are strings, so as pairs
	var co: Array = []
	for k in m.CALLOUTS:
		co.append([k, m.CALLOUTS[k]])
	out["callouts"] = co
	w.write_case("consts", SRC, [{"id": "consts", "in": {}, "out": out}])

	var g := RandomNumberGenerator.new()
	g.seed = 10550
	var items: Array = []
	for r in range(0, 31):
		for n in [0, 1, 2, 3, 4, 6, 8, 9, 12]:
			items.append({"id": "r=%d n=%d" % [r, n], "in": {"r": r, "n": n}, "out": {"count": m.count_for(r, n), "cap": m.cap_for(n),
				"delay": m.spawn_delay(r), "hp": m.hp_for(r), "clock": m.clock_text(r), "drill": m.is_drill(r)}})
	for k in 300:
		var r := g.randi_range(0, 30)
		var x := g.randf()
		items.append({"id": "speed#%d" % k, "in": {"r": r, "x": x, "kind": "speed"}, "out": {"speed": m.speed_roll(r, x)}})
	w.write_case("rounds", SRC, items)

	items = []
	var names: Array = m.WEAPONS.keys() + ["NOT A GUN"]
	var perks: Array = m.PERK_INFO.keys()
	for k in 400:
		var wn: String = names[g.randi_range(0, names.size() - 1)]
		var wd := {"w": wn, "ammo": g.randi_range(0, 160)}
		if g.randf() < 0.8:
			wd["res"] = g.randi_range(0, 500)
		if g.randf() < 0.5:
			wd["up"] = g.randf() < 0.5
		if k % 7 == 0:
			wd["ammo"] = 0
			wd["res"] = 0
		var pk: Array = []
		for p in perks:
			if g.randf() < 0.3:
				pk.append(p)
		var slots: Array = []
		for j in g.randi_range(0, 3):
			slots.append({"w": names[g.randi_range(0, names.size() - 1)]})
		var s := {"perks": pk, "slots": slots, "rl": g.randf_range(0, 2)}
		var probe: String = names[g.randi_range(0, names.size() - 1)]
		var filled := wd.duplicate()
		m._fill(filled)
		var s2 := s.duplicate()
		m._cancel_reload(s2)
		var code: int = m._wcode(wd)
		var bits: int = m._perk_bits(pk)
		var box := {"spot": g.randi_range(0, 5), "state": ["idle", "spin", "offer", "moving"][g.randi_range(0, 3)], "item": wn,
			"owner": g.randi_range(0, 40), "t": g.randf_range(0.0, 14.0)}
		items.append({"id": "gun#%d" % k, "in": {"w": wd, "perks": pk, "slots": slots.map(func(x): return x.w), "probe": probe,
			"solo": k % 2 == 0, "box": box},
			"out": {"mag": m.mag_of(wd), "res": m.res_of(wd), "fill": [filled.ammo, filled.res], "full": m._full(wd),
				"nslots": m._nslots(s), "can_reload": m._can_reload(wd), "dry": m._dry(wd), "owns": m._owns(s, probe),
				"code": code, "full_mag": m._full_mag(code), "full_mag_neg": m._full_mag(-1), "score": m._gun_score(wd),
				"name": m._wname(wd), "price": m._perk_price(perks[k % perks.size()], k % 2 == 0), "bits": bits,
				"list": m._perk_list(bits), "list_arr": m._perk_list(pk), "box_state": m._box_state(box), "rl": s2.rl}})
	w.write_case("guns", SRC, items)

	items = []
	for k in 400:
		var o := Vector3(g.randf_range(-5, 5), g.randf_range(0, 3), g.randf_range(-5, 5))
		var a := Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1)).normalized()
		if k % 30 == 0:
			a = Vector3(g.randf_range(-1, 1), 0.0, g.randf_range(-1, 1)).normalized()
		if k % 30 == 1:
			a = Vector3(0, -1, 0)
		var c := Vector3(g.randf_range(-5, 5), g.randf_range(0, 3), g.randf_range(-5, 5))
		var r := g.randf_range(0.1, 2.0)
		var c2 := Vector2(g.randf_range(-5, 5), g.randf_range(-5, 5))
		var y0 := g.randf_range(-0.5, 1.0)
		var y1 := y0 + g.randf_range(0.1, 2.0)
		var lo := Vector2(g.randf_range(-3, 0), g.randf_range(-3, 0))
		var hi := lo + Vector2(g.randf_range(0, 4), g.randf_range(0, 4))
		var yaw := g.randf_range(-360, 360)
		var spread := g.randf_range(-0.05, 0.3) if k % 10 != 0 else 0.0
		var seed_w := 1000 + k
		var rng := RandomNumberGenerator.new()
		rng.seed = seed_w
		var wob: Vector3 = m._wobble(a, spread, rng)
		items.append({"id": "ray#%d" % k, "in": {"o": _vv(o), "a": _vv(a), "c": _vv(c), "r": r, "c2": Cut.v2(c2), "y0": y0, "y1": y1,
			"lo": Cut.v2(lo), "hi": Cut.v2(hi), "yaw": yaw, "spread": spread, "seed": seed_w},
			"out": {"sphere": m._ray_sphere(o, a, c, r), "cyl": m._ray_cyl(o, a, c2, r, y0, y1), "rect": m._in_rect(c2, lo, hi),
				"yaw_n": _vv(m._yaw_n(yaw)), "face": Cut.v2(m._face_off(yaw)), "wobble": _vv(wob), "state": rng.state}})
	w.write_case("rays", SRC, items)

	items = []
	for k in 120:
		var ps := {}
		var rows: Array = []
		for j in g.randi_range(0, 6):
			var pid := g.randi_range(1, 2000000)
			var a: Array = [g.randi_range(0, 99999), g.randi_range(0, 15), g.randi_range(0, 15), g.randi_range(0, 4), g.randi_range(-5, 70),
				g.randi_range(0, 127), g.randi_range(-1, 119), g.randi_range(-1, 1100), g.randi_range(-5, 110), g.randi_range(-1, 119),
				g.randi_range(-1, 119), g.randi_range(-1, 2100), g.randi_range(0, 1)]
			if g.randf() < 0.7:
				a.append(g.randi_range(-2, 9))
			ps[pid] = a
			rows.append([pid, a])
		var packed: PackedInt32Array = m._pack_players(ps)
		var back: Dictionary = m._unpack_players(packed)
		var bl: Array = []
		for pid in back:
			bl.append([pid, Array(back[pid])])
		items.append({"id": "pack#%d" % k, "in": {"rows": rows}, "out": {"packed": Array(packed), "back": bl}})
	w.write_case("pack", SRC, items)
