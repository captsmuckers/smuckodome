extends RefCounted
## Golden cases for card L2-06 / L2-07 (port/PHASE2.md 4.4): the parts of games/sprinkler_jump/game.gd that
## tools/port_export/sprinkler_jump.gd only reaches inside whole sessions (C#: port/core/Modes/SprinklerJump/
## SprinklerJumpRules.cs; tests: port/tests/Modes/SprinklerJump/SjRulesTests.cs).
##   gap:      _gap_angle() alone over random player layouts (incl. nobody: randf() * TAU from seed(s)) and the
##             clearance figure it appends to _start_clear.
##   hits:     the hit test of _hits_tick as a function of (pos, prev_ang, ang, arm layout): one body, after the grace
##             (and a few inside it). out: soaked?, by the high arm?, low arms cleared, high arms ducked.
##   bots_lab: bot_input with the labs' perfect jumpers (Net.lab "sj_jump", "sj_overtime" before / after the buzzer).
## Uses the composite script of tools/port_export/sprinkler_jump.gd (the real source, cut with _cut.gd).

const SjExport = preload("res://tools/port_export/sprinkler_jump.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const SRC := "games/sprinkler_jump/game.gd"

var X = null


func run(w) -> void:
	X = SjExport.new()
	if not X._build():
		return
	var g := RandomNumberGenerator.new()
	g.seed = 6106

	var items: Array = []
	for k in 300:
		var m = X._new_mode()
		var s := 9000 + k
		seed(s)
		var n := 0 if k % 25 == 0 else g.randi_range(1, 9)
		var bodies: Array = []
		for j in n:
			var pid := 20 + j
			var body := g.randf() < 0.9 or n == 1
			var pos: Vector3 = X._rand_pos(g)
			if k % 7 == 3 and j > 0 and j % 2 == 1:   # the same angle as the first player (ties in the sort)
				var b0: Array = bodies[0][2]
				pos = Vector3(b0[0] * 0.5, 1.0, b0[2] * 0.5)
			pos += Vector3.ZERO   # -0.0 -> 0.0: the JSON drops the sign of zero, and atan2(-0, -0) is -PI
			m._x_every.append(pid)
			if body:
				X._add_body(m, pid, pos, "")
			bodies.append([pid, body, Cut.v3(pos)])
		var at: float = m._gap_angle()
		items.append({"id": "gap#%d n=%d" % [k, n], "in": {"seed": s, "bodies": bodies},
			"out": {"at": at, "start_clear": m._start_clear.duplicate()}})
	w.write_case("gap", SRC, items)

	items = []
	var layouts := ["low", "low2", "lowhigh", "high"]
	for k in 1200:
		var m = X._new_mode()
		var arms: String = layouts[k % 4]
		m.cfg = {"arms": arms, "name": arms}
		var pos: Vector3 = X._rand_pos(g)
		if k % 3 == 0:
			pos.y = [1.0, 1.25, 1.3, 1.31, 1.05, 1.0625][g.randi_range(0, 5)]
		var prev := g.randf_range(-PI, PI)
		var dang := g.randf_range(-0.3, 0.3) if k % 11 != 0 else 0.0
		if k % 5 == 0:   # aim the sweep at the body
			var phi := atan2(-pos.z, pos.x)
			prev = wrapf(phi - g.randf_range(-0.2, 0.2) + (PI if g.randf() < 0.5 else 0.0), -PI, PI)
		var ang := prev + dang
		var travel: float = 0.0 if k % 40 == 1 else m.GRACE
		m.prev_ang = prev
		m.ang = ang
		m._travel = travel
		X._add_body(m, 7, pos, "P")
		m._x_every.append(7)
		m._hits_tick()
		var high := false
		for c in m._x_log:
			if c[0] == "imp":
				high = float(c[2][1]) < 4.0
		items.append({"id": "hit#%d %s" % [k, arms], "in": {"arms": arms, "pos": Cut.v3(pos), "prev_ang": prev, "ang": ang,
			"travel": travel}, "out": {"hit": m.out.has(7), "high": high, "cleared": int(m.cleared.get(7, 0)),
			"ducked": m._ducked, "travel": m._travel}})
	w.write_case("hits", SRC, items)

	items = []
	for k in 300:
		var lab: String = ["sj_jump", "sj_overtime", "sj_overtime", ""][k % 4]
		items.append(_bot_lab_item(g, k, lab))
	w.write_case("bots_lab", SRC, items)


func _bot_lab_item(g: RandomNumberGenerator, k: int, lab: String) -> Dictionary:
	var m = X._new_mode()
	m.Net.lab = lab
	m.cfg = m.ROUNDS_CFG[g.randi_range(0, 2)]
	m.ang = g.randf_range(-PI, PI)
	m.omega = g.randf_range(-5.0, 5.0)
	m.phase = "play"
	m.overtime = (k / 4) % 2 == 1
	var pos := Vector3(g.randf_range(-7.0, 7.0), 1.0, g.randf_range(-7.0, 7.0))
	if k % 2 == 0:   # the low arm about 0.5 s away: the jump decision
		var phi: float = m.ang + m.omega * (0.5 + g.randf_range(-0.05, 0.05))
		var r := g.randf_range(1.5, 6.5)
		pos = (Vector3(cos(phi) * r, 1.0, -sin(phi) * r) * 32.0).round() / 32.0
	X._add_body(m, 40, pos, "")
	var bodies: Array = [[40, Cut.v3(pos), 0.0, false]]
	var skill := g.randf_range(0.35, 1.0)
	m._x_skill[40] = skill
	var t := g.randf_range(0.0, 120.0)
	var d: Dictionary = m.bot_input(40, t)
	var fr = {"m": Cut.v2(d.get("m", Vector2.ZERO)), "r": Cut.v2(d.get("r", Vector2.ZERO)),
		"a": Cut.v3(d.get("a", Vector3(0, 0, -1))), "b": int(d.get("b", 0))}
	return {"id": "botlab#%d %s ot=%s" % [k, lab, m.overtime], "in": {"lab": lab, "cfg": m.cfg.name, "ang": m.ang,
		"omega": m.omega, "overtime": m.overtime, "bodies": bodies, "pid": 40, "skill": skill, "t": t}, "out": {"frame": fr}}
