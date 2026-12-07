extends RefCounted
## ARTILLERY (working title): one bot's turn (design section 11). Server only; it drives the same controls a person
## sends (game.gd ctl: walk dir, buttons, aim point), plus the exact power for a charged shot.
## - Think: simulate candidate shots with the real integrator (sim.gd) against the grid, wind included: launched
##   and thrown weapons coarse first (8 degree, 20% power steps, half-rate steps), guns by line of fire, the
##   airstrike over enemy spots. Each landing is scored (damage to enemies, a kill bonus, minus damage to its own
##   squad). Then the best 3 coarse shots are refined at the server's own step rate (the exact prediction).
##   The search is spread over ticks (BUDGET_US a tick) and a whole bot turn is capped near TURN_CAP s.
## - Skill (scripts/bot_brain.gd, 0.35..1): aim noise in angle and power, and how long it "thinks".
## - Walk: no decent shot from here -> walk a bit towards the nearest enemy and think again (once).
## - Retreat: after firing, walk away from the target (never off a ledge towards the sea).
## Bots only use what a player sees: positions, HP, the wind (the windsock).

const Sim = preload("res://games/artillery/sim.gd")
const Weapons = preload("res://games/artillery/weapons.gd")
const BotBrain = preload("res://scripts/bot_brain.gd")

const BUDGET_US := 4000
const COARSE := 1.0 / 30.0
const THINK_CAP := 4.0       # decide with whatever the search has by then
const TURN_CAP := 6.0        # aim + charge included: nobody wants to watch a bot think

var mode
var u
var skill := 0.7
var st := "think"
var t := 0.0
var _cands: Array = []
var _ci := 0
var best := {"score": -INF}
var pred := Vector2.INF          # where the chosen shot should land (labs)
var _walked := false
var _walk_t := 0.0
var _walk_dir := 0
var _hold := 0.0
var _press := false
var _aim_pt := Vector2.ZERO
var _power := 1.0
var _think_min := 1.0
var _retreat := 0
var _alive: Array = []
var _total := 0.0
var _coarse: Array = []          # [score, cand] of launched/thrown coarse results
var _refining := false
var best_fine := {"score": -INF}


func _init(m, unit) -> void:
	mode = m
	u = unit
	var pid: int = m.squads[unit.squad].pid
	skill = float(m.lab_cfg.get("skill", BotBrain.skill(pid)))
	_think_min = float(m.lab_cfg.get("think", lerpf(1.2, 0.5, skill)))
	_make_cands()


func _usable(wi: int) -> bool:
	return int(mode.squads[u.squad].locker.get(wi, -1)) != 0


func _make_cands() -> void:
	_cands.clear()
	_ci = 0
	_coarse.clear()
	_refining = false
	best = {"score": -INF}
	best_fine = {"score": -INF}
	_alive = mode.units.filter(func(x): return x.alive)
	var only: String = str(mode.lab_cfg.get("weapon", ""))
	for wi in Weapons.LIST.size():
		var w: Dictionary = Weapons.LIST[wi]
		if not _usable(wi) or (only != "" and w.id != only):
			continue
		match str(w.kind):
			"launched":
				for side in [-1, 1]:
					for a in range(-24, 89, 8):
						for pk in 5:
							_cands.append([wi, side, float(a), 0.2 + pk * 0.2, -1, COARSE])
			"thrown":
				for side in [-1, 1]:
					for a in range(-8, 81, 8):
						for pk in 5:
							_cands.append([wi, side, float(a), 0.2 + pk * 0.2, 3, COARSE])
			"hitscan", "strike":
				for e in _alive:
					if e.squad != u.squad:
						_cands.append([wi, e.id])


func tick(dt: float) -> Dictionary:
	t += dt
	_total += dt
	var out := {"dir": 0, "b": 0, "aim": _aim_pt}
	match st:
		"think":
			_search()
			if _ci >= _cands.size() and not _refining:
				_start_refine()
			if (_ci >= _cands.size() and t >= _think_min) or _total > THINK_CAP:
				_decide()
		"walk":
			_walk_t -= dt
			out.dir = _walk_dir if _safe_ahead(_walk_dir) else 0
			if _walk_t <= 0.0 or out.dir == 0:
				_walked = true
				_make_cands()
				st = "think"
				t = _think_min
		"aim":
			if t >= _aim_wait:
				st = "fire"
				_hold = 0.0
		"fire":
			var w: Dictionary = Weapons.get_w(mode.weapon)
			if str(w.kind) in ["launched", "thrown"]:
				_hold += dt
				if _hold < maxf(_power * mode.CHARGE_T - dt, dt):
					out.b = 2
				out["pw"] = _power
			else:
				if not _press:
					out.b = 2
					_press = true
				elif mode.fired and mode.shots_left > 0:
					# a second barrel: re-aim at the same target after a moment
					_hold += dt
					if _hold > 0.6:
						_press = false
						_hold = 0.0
						_retarget()
			if mode.tphase == "retreat":
				st = "retreat"
				_retreat = -1 if best.get("tx", u.x) > u.x else 1
		"retreat":
			out.dir = _retreat if _safe_ahead(_retreat) else 0
	out.aim = _aim_pt
	return out


func _search() -> void:
	var t0 := Time.get_ticks_usec()
	var o: Vector2 = mode.muzzle(u)
	while _ci < _cands.size() and Time.get_ticks_usec() - t0 < BUDGET_US:
		var c: Array = _cands[_ci]
		_ci += 1
		var wi: int = c[0]
		var w: Dictionary = Weapons.LIST[wi]
		match str(w.kind):
			"launched", "thrown":
				var dir := Vector2(cos(deg_to_rad(c[2])) * c[1], sin(deg_to_rad(c[2])))
				var fine: bool = float(c[5]) < COARSE
				var r := _sim(o, dir, float(c[3]), w, int(c[4]), float(c[5]))
				if not r.is_empty():
					var d := {"wi": wi, "dir": dir, "p": float(c[3]), "fuse": int(c[4]), "at": r.p, "tx": r.p.x, "score": r.score}
					if fine:
						if float(r.score) > float(best_fine.score):
							best_fine = d
					else:
						_coarse.append([float(r.score), c])
			"hitscan":
				var e = mode.unit(c[1])
				if e == null or not e.alive:
					continue
				var to: Vector2 = e.center() - o
				if to.length() > float(w.range):
					continue
				var tr := Sim.trace(mode.terrain, o, to.normalized(), float(w.range), _alive, u.id)
				if int(tr.unit) == e.id:
					var dmg := float(w.dmg) * float(w.get("shots", 1))
					var s := dmg + (25.0 if e.hp <= dmg else 0.0) + (8.0 if e.y - mode.sea < 3.0 else 0.0)
					_offer(s, {"wi": wi, "dir": to.normalized(), "p": 1.0, "fuse": 3, "at": e.center(), "tx": e.x, "target": e.id})
			"strike":
				var e = mode.unit(c[1])
				if e == null or not e.alive:
					continue
				var s := 0.0
				var n := int(w.bombs)
				for k in n:
					var bx: float = e.x + (k - (n - 1) * 0.5) * float(w.spacing)
					for v in _alive:
						var dd := absf(v.x - bx)
						if dd < float(w.radius) + 0.5:
							var dmg := float(w.dmg) * (1.0 - dd / (float(w.radius) + 0.5)) * 0.7
							s += -dmg * 1.6 if v.squad == u.squad else dmg
				_offer(s * 0.75, {"wi": wi, "dir": Vector2.UP, "p": 1.0, "fuse": 3, "at": Vector2(e.x, e.y), "tx": e.x,
					"strike": Vector2(e.x, e.y + 2.0)})


## Simulate one shot and score its landing ({} = useless: sea, off the map, muzzle in the dirt).
func _sim(o: Vector2, dir: Vector2, power: float, w: Dictionary, fz: int, step: float) -> Dictionary:
	var start := o + dir * 0.6
	if mode.terrain.solid(start.x, start.y):
		return {}
	var hits: Array = _alive if w.kind == "launched" else []
	var r: Dictionary = Sim.predict(mode.terrain, start.x, start.y, dir * float(w.speed) * power, mode.wind, float(w.get("wind", 0.0)),
		float(w.get("bounce", 0.0)), float(fz) if w.kind == "thrown" else -1.0, mode.sea, hits, u.id, 7.0, step)
	if not (r.how in ["hit", "fuse"]):
		return {}
	return {"score": _score(r.p, w), "p": r.p}


func _score(p: Vector2, w: Dictionary) -> float:
	var s := 0.0
	for v in _alive:
		var hit: Array = Sim.blast_on(v, p, float(w.radius), int(w.dmg), float(w.knock))
		var d := float(hit[0])
		if d <= 0.0:
			continue
		if v.squad == u.squad:
			s -= d * 1.6
		else:
			s += d
			if v.hp <= d:
				s += 25.0
			elif v.y - mode.sea < 3.0:
				s += 8.0
	return s


func _offer(score: float, d: Dictionary) -> void:
	if score > float(best.score):
		d["score"] = score
		best = d


## Around the best 3 coarse shots, at the server's own step rate: these give the exact prediction (pred).
func _start_refine() -> void:
	_refining = true
	_coarse.sort_custom(func(x, y): return x[0] > y[0])
	for e in _coarse.slice(0, 3):
		if float(e[0]) <= 0.0:
			continue
		var c: Array = e[1]
		for da in [-4.0, -2.0, 0.0, 2.0, 4.0]:
			for dp in [-0.1, -0.05, 0.0, 0.05, 0.1]:
				_cands.append([c[0], c[1], float(c[2]) + da, clampf(float(c[3]) + dp, 0.05, 1.0), c[4], Sim.DT])


func _decide() -> void:
	if float(best_fine.score) > float(best.score) or (not best.has("wi") and best_fine.has("wi")):
		best = best_fine
	if float(best.score) < 12.0 and not _walked and _total < 1.5:
		var near = null
		var nd := INF
		for v in _alive:
			if v.squad != u.squad and absf(v.x - u.x) < nd:
				nd = absf(v.x - u.x)
				near = v
		_walk_dir = 0 if near == null else (1 if near.x > u.x else -1)
		if _walk_dir != 0 and _safe_ahead(_walk_dir):
			st = "walk"
			_walk_t = randf_range(0.8, 1.4)
			return
		_walked = true
	if float(best.score) <= 0.0:
		mode.pick(Weapons.index_of("skip"), 3)
		_aim_pt = mode.muzzle(u) + Vector2(u.facing * 4.0, 1.0)
		st = "fire"
		return
	mode.pick(int(best.wi), int(best.fuse))
	if best.has("at") and str(Weapons.LIST[int(best.wi)].kind) in ["launched", "thrown"]:
		pred = best.at
	var dir: Vector2 = best.dir
	_power = float(best.p)
	# skill noise (a sharp bot barely misses, a sloppy one overshoots)
	var e := 1.0 - skill
	if e > 0.0:
		dir = dir.rotated(deg_to_rad(randfn(0.0, e * 6.0)))
		_power = clampf(_power + randfn(0.0, e * 0.07), 0.05, 1.0)
	var o: Vector2 = mode.muzzle(u)
	_aim_pt = best.get("strike", o + dir * 5.0)
	st = "aim"
	t = 0.0
	_aim_wait = clampf(TURN_CAP - _total - _power * mode.CHARGE_T, 0.1, 0.5)


var _aim_wait := 0.5


func _retarget() -> void:
	var e = mode.unit(int(best.get("target", 0)))
	if e != null and e.alive:
		var o: Vector2 = mode.muzzle(u)
		_aim_pt = o + (e.center() - o).normalized() * 5.0


## Is it safe to walk one more step this way (ground ahead, not dropping towards the sea)?
func _safe_ahead(dir: int) -> bool:
	if dir == 0:
		return false
	var x: float = u.x + dir * 1.2
	var sy := Sim.surface_below(mode.terrain, x, u.y + 0.6, 4.0)
	return not is_nan(sy) and sy > mode.sea + 1.5
