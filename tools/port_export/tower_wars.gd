extends RefCounted
## Golden cases: scripts/modes/ltw_races.gd (C#: port/core/TowerWars/Races.cs + RaceParts.cs,
## tests: port/tests/TowerWars/RacesTests.cs + RacePartsTests.cs).
## Dictionaries are written as JSON objects (keys sorted by the writer); where order matters it is written as
## [key, value] pairs.

const Races = preload("res://scripts/modes/ltw_races.gd")
const SRC := "scripts/modes/ltw_races.gd"

const TOWER_SPECIALS := ["dot", "splash", "pulse", "slow", "gold", "chain", "amp", "aura", "haste", "stun", "back", "multi"]
const BRANCH_KEYS := ["tip", "cost", "dmg", "cd", "rng", "dot", "splash", "chill", "slow", "amp", "aura", "haste", "stun",
	"gold", "chain", "back", "multi", "pulse", "dt"]
const DTS := ["water", "impact", "fire", "zap", "toxic"]


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 1111
	var items: Array

	# The constant tables.
	var mult: Array = []
	for dt in Races.MULT:
		var row: Array = []
		for a in Races.MULT[dt]:
			row.append([a, Races.MULT[dt][a]])
		mult.append([dt, row])
	var races: Array = []
	for r in Races.RACES:
		races.append({"id": r.id, "name": r.name, "col": _col(r.col), "tag": r.tag, "lines": r.lines})
	items = [{"id": "tables", "in": {}, "out": {"DOT_T": Races.DOT_T, "AMP_T": Races.AMP_T, "STUN_IMMUNE": Races.STUN_IMMUNE,
		"N": Races.N, "SLOTS": Races.SLOTS, "RANDOM": Races.RANDOM, "PICK_T": Races.PICK_T, "mult": mult, "races": races,
		"research": Races.RESEARCH}}]
	w.write_case("tables", SRC, items)

	items = []
	for r in Races.TOWERS.size():
		for s in Races.TOWERS[r].size():
			items.append({"id": "TOWERS[%d][%d] %s" % [r, s, Races.TOWERS[r][s].name], "in": {"r": r, "s": s}, "out": Races.TOWERS[r][s]})
	w.write_case("towers", SRC, items)

	items = []
	for r in Races.BRANCH.size():
		for s in Races.BRANCH[r].size():
			for b in Races.BRANCH[r][s].size():
				items.append({"id": "BRANCH[%d][%d][%d] %s" % [r, s, b, Races.BRANCH[r][s][b].name], "in": {"r": r, "s": s, "b": b},
					"out": Races.BRANCH[r][s][b]})
	w.write_case("branch", SRC, items)

	# team_tower: every table gadget, then generated ones (every special, costs that hit round()'s .5 case).
	items = []
	for r in Races.TOWERS.size():
		for s in Races.TOWERS[r].size():
			var t: Dictionary = Races.TOWERS[r][s]
			items.append({"id": "team_tower %s" % t.name, "in": t, "out": Races.team_tower(t)})
	for k in 250:
		var t := _gen_tower(g, k)
		items.append({"id": "team_tower gen#%d" % k, "in": t, "out": Races.team_tower(t)})
	w.write_case("team_tower", SRC, items)

	items = []
	for r in Races.BRANCH.size():
		for s in Races.BRANCH[r].size():
			for b in Races.BRANCH[r][s]:
				items.append({"id": "team_branch %s" % b.name, "in": b, "out": Races.team_branch(b)})
	for k in 250:
		var b := _gen_branch(g, k)
		items.append({"id": "team_branch gen#%d" % k, "in": b, "out": Races.team_branch(b)})
	w.write_case("team_branch", SRC, items)

	# special_lines / shoots on level stats: every gadget level, every branch over its level 3, then generated.
	items = []
	var stats: Array = []
	for r in Races.TOWERS.size():
		for s in Races.TOWERS[r].size():
			for lv in 3:
				stats.append(_level(Races.TOWERS[r][s], lv))
			for b in Races.BRANCH[r][s]:
				var S := _level(Races.TOWERS[r][s], 2)
				for key in b:
					S[key] = b[key]
				stats.append(S)
	stats.append({"dt": "water"})
	stats.append({"dt": "fire", "dot": 0.5, "dmg": 0.0})
	stats.append({"dt": "fire", "dot": 7.9, "dmg": -1.0})
	stats.append({"dt": "toxic", "dot": 30.0, "stun": 0.05, "amp": 0.29, "aura": 0.57, "haste": 0.07, "gold": 1, "dmg": 0.001})
	stats.append({"dt": "zap", "stun": 1.25, "amp": 0.0, "aura": -0.5, "haste": 1.0, "gold": -3})
	stats.append({"dt": "impact", "stun": 0.25, "amp": 1.15, "gold": 100})
	for k in 200:
		var S := {"dt": DTS[g.randi_range(0, 4)]}
		for key in ["dmg", "dot", "stun", "amp", "aura", "haste"]:
			if g.randf() < 0.5:
				S[key] = [0.0, snappedf(g.randf_range(0.0, 2.0), 0.01), g.randf_range(-1.0, 120.0), snappedf(g.randf_range(0.0, 1.0), 0.05)][g.randi_range(0, 3)]
		if g.randf() < 0.4:
			S["gold"] = g.randi_range(-2, 20)
		stats.append(S)
	for k in stats.size():
		var S: Dictionary = stats[k]
		var full := {"dt": S.get("dt", ""), "dmg": float(S.get("dmg", 0.0)), "dot": float(S.get("dot", 0.0)),
			"stun": float(S.get("stun", 0.0)), "amp": float(S.get("amp", 0.0)), "aura": float(S.get("aura", 0.0)),
			"haste": float(S.get("haste", 0.0)), "gold": int(S.get("gold", 0))}
		items.append({"id": "stats#%d" % k, "in": full, "out": {"special_lines": Races.special_lines(S), "shoots": Races.shoots(S)}})
	w.write_case("special_lines", SRC, items)

	# Looks (card 11b): parts / branch_parts for every race, slot, branch, plus out-of-range ones; dt_color.
	items = []
	for r in range(-1, 6):
		for s in range(-1, 6):
			items.append({"id": "parts(%d,%d)" % [r, s], "in": {"r": r, "s": s}, "out": _parts(Races.parts(r, s))})
	w.write_case("parts", SRC, items)
	items = []
	for r in range(0, 6):
		for s in range(-1, 6):
			for b in range(-1, 3):
				items.append({"id": "branch_parts(%d,%d,%d)" % [r, s, b], "in": {"r": r, "s": s, "b": b},
					"out": _parts(Races.branch_parts(r, s, b))})
	w.write_case("branch_parts", SRC, items)
	items = []
	for dt in ["fire", "impact", "zap", "toxic", "water", "", "Fire", "plain", "metal"]:
		items.append({"id": "dt_color(%s)" % dt, "in": {"dt": dt}, "out": _col(Races.dt_color(dt))})
	items.append({"id": "palette", "in": {}, "out": {"LEAF": _col(Races.LEAF), "DIRT": _col(Races.DIRT), "STEEL": _col(Races.STEEL),
		"DARK": _col(Races.DARK), "CHROME": _col(Races.CHROME), "WHITE": _col(Races.WHITE)}})
	w.write_case("dt_color", SRC, items)


func _col(c: Color) -> Array:
	return [c.r, c.g, c.b, c.a]


func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _parts(arr: Array) -> Array:
	var out: Array = []
	for p in arr:
		var d := {}
		for key in p:
			var v = p[key]
			if v is Vector3:
				d[key] = _v(v)
			elif v is Color:
				d[key] = _col(v)
			else:
				d[key] = v
		out.append(d)
	return out


## Level lv (0-2) of a solo gadget as the mode's stat dict: arrays picked at lv, scalars as they are.
func _level(t: Dictionary, lv: int) -> Dictionary:
	var S := {}
	for key in t:
		S[key] = t[key][lv] if t[key] is Array else t[key]
	return S


func _f3(g: RandomNumberGenerator, lo: float, hi: float, step: float) -> Array:
	return [snappedf(g.randf_range(lo, hi), step), snappedf(g.randf_range(lo, hi), step), snappedf(g.randf_range(lo, hi), step)]


func _gen_tower(g: RandomNumberGenerator, k: int) -> Dictionary:
	var cost: Array = []
	for i in 3:
		# 50 / 150 / 250 make v * 0.85 / 5 land on .5 (round half away from zero); small ones hit the 10 floor
		cost.append([g.randi_range(1, 400), 50, 150, 250, 350, g.randi_range(0, 12), 5 * g.randi_range(1, 60)][g.randi_range(0, 6)])
	var t := {"name": "GEN %d" % k, "tip": "generated gadget %d" % k, "cost": cost,
		"dmg": [g.randf_range(0.0, 300.0), snappedf(g.randf_range(0.0, 300.0), 0.5), [0.0, 1.0, 33.3][k % 3]],
		"cd": _f3(g, 0.1, 5.0, 0.05), "rng": [g.randf_range(1.0, 9.0), [g.randf_range(1.0, 9.0), 3.3, 4.75, 2.85][k % 4], g.randf_range(1.0, 9.0)],
		"dt": DTS[g.randi_range(0, 4)], "air": g.randf() < 0.5}
	for key in TOWER_SPECIALS:
		if g.randf() >= 0.35:
			continue
		match key:
			"splash":
				t[key] = [0.0, g.randf_range(0.0, 3.0), 1.5, -0.5][g.randi_range(0, 3)]
			"pulse", "multi":
				t[key] = g.randf() < 0.5
			"gold", "chain", "back":
				t[key] = [g.randi_range(0, 10), g.randi_range(0, 10), g.randi_range(0, 10)]
			_:
				t[key] = [g.randf_range(0.0, 50.0), g.randf_range(0.0, 1.0), snappedf(g.randf_range(0.0, 40.0), 0.5)]
	return t


func _gen_branch(g: RandomNumberGenerator, k: int) -> Dictionary:
	var b := {"name": "GEN BRANCH %d" % k}
	for key in BRANCH_KEYS:
		if g.randf() >= 0.4:
			continue
		match key:
			"tip":
				b[key] = "generated branch %d" % k
			"cost":
				b[key] = [g.randi_range(0, 400), 50, 150, 250, g.randi_range(0, 12)][g.randi_range(0, 4)]
			"gold", "chain", "back":
				b[key] = g.randi_range(0, 10)
			"multi", "pulse":
				b[key] = g.randf() < 0.5
			"dt":
				b[key] = DTS[g.randi_range(0, 4)]
			"splash":
				b[key] = [0.0, g.randf_range(0.0, 3.0), 2.4, -1.0][g.randi_range(0, 3)]
			"rng":
				b[key] = [g.randf_range(1.0, 9.0), 4.75, 2.85, 3.3][g.randi_range(0, 3)]
			_:
				b[key] = [g.randf_range(0.0, 300.0), snappedf(g.randf_range(0.0, 2.0), 0.05), 0.0][g.randi_range(0, 2)]
	return b
