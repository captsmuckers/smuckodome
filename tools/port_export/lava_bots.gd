extends "res://tools/port_export/lava_rules.gd"
## Golden cases: THE FLOOR IS LAVA bots, games/floor_is_lava/game.gd 2834-3250 (_hash01, _plan_for, _bot_sloppy, _wait_i,
## _wp_gap, bot_input, _nav_grid, _nav_dir, _nav_sight) + the lurker bot and _dry_spot_near (card P4-FIL-03; C#:
## port/core/FloorIsLava/LavaBots*.cs, tests port/tests/FloorIsLava/LavaBots*Tests.cs).
##   nav       _nav_grid of every floor of 5 towers (a row-major "0"/"1" string, NAV_W x NAV_H), _wait_i of every route,
##             _wp_gap on seeded points                                                                        (FIL-13)
##   sessions  20 scenes of 3..6 bots on the 5 towers (lava_rules.gd's composite, tower built dedicated): every 1/60 s
##             bot_input(pid, t) for each bot, fed back as game.inputs, with scripted bodies (every 0.25 s each bot is
##             put on a waypoint of its route, with its ground / feet ground / climbing (+ _climb_n) / velocity / facing /
##             jump buffer / mantle / slap cooldown) and a scripted lava (lava_y, lk) and toasts. The outputs every 4th
##             tick, the plans and the nav cache at the end. Global randf/randi: seed(2000 + i) per scene. Bot skill
##             (BotBrain.skill, a name hash in play) is given per bot ("skill"): live play's sloppy bots   (FIL-13/14)
## Built from the real source as lava_rules.gd builds its composite, with these functions added.

const BOT_FUNCS := ["_plan_for", "_bot_sloppy", "_wait_i", "_wp_gap", "bot_input", "_nav_grid", "_nav_dir", "_nav_sight"]
const BOT_CONSTS := ["NAV_CELL", "NAV_W", "NAV_H"]
const BOT_VARS := ["_nav", "_nav_c"]
const BOT_SHIMS := """
class BotBrain:
	static var skills := {}
	static func skill(pid: int) -> float:
		return float(skills.get(pid, 1.0))


class FakeClimb:
	var n := Vector3.ZERO
	var global_position := Vector3.ZERO


class FakeBotP extends FakeP:
	var facing := Vector3(0, 0, -1)
	var _jump_buf := 0.0
	var feet_ground = null
	func _feet_ground():
		return feet_ground
	func _climb_n(c) -> Vector3:
		var n: Vector3 = c.n
		if n == Vector3.ZERO:
			n = global_position - c.global_position
			n.y = 0.0
			n = n.normalized() if n.length() > 0.05 else -facing
		return n

"""


func run(w) -> void:
	extra = {"consts": BOT_CONSTS, "vars": BOT_VARS, "funcs": BOT_FUNCS, "shims": BOT_SHIMS, "who": "lava_bots"}
	if not _build():
		return
	var towers := _towers()
	_nav_case(w, towers)
	_bot_sessions(w, towers)


func _nav_case(w, towers: Array) -> void:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 4301
	for s in towers:
		var m = _mk(s)
		var grids: Array = []
		for k in 8:
			var gr: PackedByteArray = m._nav_grid(k)
			var txt := ""
			for b in gr:
				txt += "1" if b else "0"
			grids.append(txt)
		var waits: Array = []
		for k in 8:
			for r in (m.routes[k] as Array).size():
				waits.append([k, r, m._wait_i(m.routes[k][r])])
		var gaps: Array = []
		for k in 8:
			for route in m.routes[k]:
				for wp in route:
					var pos := Vector3(snappedf(g.randf_range(-12, 12), 0.01), 0.0, snappedf(g.randf_range(-7, 7), 0.01))
					gaps.append([k, j(pos), S._wp_gap(wp, pos)])
		var sights: Array = []
		for i in 40:
			var k := g.randi_range(0, 6)
			var a := Vector2(snappedf(g.randf_range(-12, 12), 0.01), snappedf(g.randf_range(-7, 7), 0.01))
			var b := Vector2(snappedf(g.randf_range(-12, 12), 0.01), snappedf(g.randf_range(-7, 7), 0.01))
			var s0 := g.randi_range(0, 3)
			sights.append([k, j(a), j(b), s0, S._nav_sight(m._nav_grid(k), a, b, s0)])
		items.append({"id": "nav s=%d" % s, "in": {"s": s}, "out": {"grids": grids, "waits": waits, "gaps": gaps, "sights": sights}})
		_dispose(m)
	w.write_case("nav", SRC, items)


func _bot_sessions(w, towers: Array) -> void:
	var items: Array = []
	for si in 20:
		var s: int = towers[si % towers.size()]
		var n: int = 3 + si % 4
		items.append(_bot_session(si, s, n))
	w.write_case("sessions", SRC, items)


func _bot_session(si: int, s: int, n: int) -> Dictionary:
	var m = _mk(s)
	var g := RandomNumberGenerator.new()
	g.seed = 9300 + si
	var bots: Array = []
	var plan := {}   # pid -> [k, r, j]
	var skills := {}
	S.BotBrain.skills.clear()
	for i in n:
		var p = S.FakeBotP.new()
		p.peer_id = i + 2
		p.pname = "B%d" % (i + 2)
		p.set_meta("is_player", true)
		m.game.players_by_peer[p.peer_id] = p
		bots.append(p.peer_id)
		var k := g.randi_range(0, 6)
		while (m.routes[k] as Array).is_empty():
			k = g.randi_range(0, 7)
		plan[p.peer_id] = [k, g.randi_range(0, (m.routes[k] as Array).size() - 1), 0]
		skills[p.peer_id] = 1.0 if i == 0 else snappedf(g.randf_range(0.35, 1.0), 0.01)
		S.BotBrain.skills[p.peer_id] = skills[p.peer_id]
		var w0: Dictionary = m.routes[k][plan[p.peer_id][1]][0]
		p.global_position = (w0.p as Vector3) + Vector3(0, 0.85, 0) + Vector3(-1.0, 0, 0.5)
	m.phase = "play"
	seed(2000 + si)
	var events: Array = []
	var outs: Array = []
	var ticks := 60 * 20
	var lava0 := snappedf(g.randf_range(-1.6, 30.0), 0.01)
	m.lava_y = lava0
	for t in range(1, ticks + 1):
		m._clock += DT
		m._bt += DT
		if t % 15 == 1:
			var ge := {"t": t}
			if g.randf() < 0.3:
				var f := g.randi_range(0, 6)
				m.lk[f] = 1 - int(m.lk[f])
				ge["lk"] = m.lk.duplicate()
			m.lava_y = lava0 + m._clock * 0.3
			ge["lava_y"] = m.lava_y
			if g.randf() < 0.04:
				var tp: int = bots[g.randi_range(0, bots.size() - 1)]
				m.toast[tp] = true
				ge["toast"] = tp
			events.append(ge)
			for pid in bots:
				var p = m.game.players_by_peer[pid]
				var pl: Array = plan[pid]
				var route: Array = m.routes[pl[0]][pl[1]]
				if g.randf() < 0.3 and int(pl[2]) + 1 < route.size():
					pl[2] = int(pl[2]) + 1
				var wp: Dictionary = route[pl[2]]
				var jit := Vector3(snappedf(g.randf_range(-0.6, 0.6), 0.01), 0.0, snappedf(g.randf_range(-0.6, 0.6), 0.01))
				p.global_position = (wp.p as Vector3) + Vector3(0, 0.85 if str(wp.a) != "climb" else 0.85 + snappedf(g.randf_range(0.0, 2.0), 0.01), 0) + jit
				p.ground = S.FakeBody.new() if g.randf() < 0.7 else null
				p.feet_ground = null if p.ground == null and g.randf() < 0.7 else (p.ground if p.ground != null else S.FakeBody.new())
				p.climbing = null
				if str(wp.a) == "climb" and g.randf() < 0.6:
					var c = S.FakeClimb.new()
					c.n = wp.n
					c.global_position = wp.c
					p.climbing = c
				p.linear_velocity = Vector3(snappedf(g.randf_range(-3, 3), 0.01), snappedf(g.randf_range(-4, 4), 0.01), snappedf(g.randf_range(-3, 3), 0.01))
				p.facing = Vector3(snappedf(g.randf_range(-1, 1), 0.01), 0, snappedf(g.randf_range(-1, 1), 0.01)).normalized()
				p._jump_buf = 0.1 if g.randf() < 0.2 else 0.0
				p._mantle = {"m": 1} if g.randf() < 0.1 else {}
				p.slap_cd = 0.6 if g.randf() < 0.3 else 0.0
				events.append({"t": t, "pid": pid, "pos": j(p.global_position), "vel": j(p.linear_velocity), "gr": p.ground != null,
					"fg": p.feet_ground != null, "climb": p.climbing != null, "cn": j(p._climb_n(p.climbing)) if p.climbing != null else null,
					"facing": j(p.facing), "jb": p._jump_buf, "mant": not p._mantle.is_empty(), "slap_cd": p.slap_cd})
		for pid in bots:
			var o: Dictionary = m.bot_input(pid, m._bt)
			m.game.inputs[pid] = o
			if t % 4 == 0:
				outs.append([t, pid, j(o)])
	var plans: Array = []
	for pid in m._bot_plan:
		plans.append([pid, j(m._bot_plan[pid])])
	var navc: Array = []
	for pid in m._nav_c:
		navc.append([pid, j(m._nav_c[pid])])
	_dispose(m)
	return {"id": "bots %d s=%d n=%d" % [si, s, n], "in": {"s": s, "n": n, "skills": _pairs(skills), "rseed": 2000 + si, "ticks": ticks,
		"lava0": lava0, "events": events}, "out": {"outs": outs, "plans": plans, "nav_c": navc}}
