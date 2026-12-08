extends RefCounted
## lava_pk_reach: what a body can really do with the platformer profile and the climbing table (the numbers the
## tower generator's scripts/procgen/reach.gd best() / designed() are set from; fable review 3, Part 2).
## The host runs binary searches, one trial at a time, on pieces built for each trial (x is the run direction):
##   gap_*      a run at a gap from a 10 m runway (top 3 m up), jumping at the edge: the widest gap (edge to edge)
##              that still ends on the far block, landed on your feet ("feet") or by catching the lip ("any"),
##              for rises -2 .. +2 m, walking and sprinting
##   stand_*    the same from a standstill 0.6 m behind the edge (a standing jump off a small perch)
##   run_*      sprinting from a standstill with 1 / 2 / 3 m of runway (how much run-up a long jump needs)
##   rope_*     a jump at a rope from the edge of a block: the furthest rope (edge to rope axis) you catch
##   lunge_*    on a rope / a climbing wall at its top: a lunge up catches the next climb how far above its top
##   side_leap  on a climbing wall: a leap along the wall catches the next panel across how wide a gap
##   top_up     at the top of a rope: the highest ledge beside it you get onto (top-out, or lunge and catch)
##   top_out_*  at the top of a rope: leaping off, the furthest block you get onto, level / 1 m lower / 1 m up
## Gate: every search finds something, and reach.gd best() is never under what was measured (the generator's
## dead-end proof). REACH_FULL=1 runs every row (walking too, every run-up): that is how reach.gd MEASURED was
## taken (copied there with the date).

const PlayerScript = preload("res://scripts/entities/player.gd")
const Reach = preload("res://scripts/procgen/reach.gd")
const Build = preload("res://scripts/build.gd")
const DT := 1.0 / 60.0
const H := 6.0            # the runway's top (high enough that a miss can't climb back from the ground)

var m
var o: Vector3            # the rig's origin (world)
var _nodes: Array = []
var _q: Array = []        # searches still to run
var _cur := {}            # the running search
var _tr := {}             # the running trial
var _res := {}
var _t := 0.0
var _n_trials := 0


func _init(mode) -> void:
	m = mode
	o = mode.RIG + Vector3(0, 0, 90)


func build() -> void:
	Build.box(m, Vector3(80, 1, 30), o + Vector3(0, -0.5, 0), Color(0.5, 0.6, 0.45))


# ------------------------------------------------------------------ pieces

func _box(size: Vector3, c: Vector3) -> void:
	_nodes.append(Build.box(m, size, o + c, Color(0.9, 0.9, 0.88)))


func _climb(size: Vector3, c: Vector3, n: Vector3) -> void:
	var sb := StaticBody3D.new()
	sb.collision_layer = PlayerScript.CLIMB_LAYER
	sb.collision_mask = 0
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = size
	cs.shape = sh
	sb.add_child(cs)
	sb.position = o + c
	sb.set_meta("climb_n", n)
	sb.set_meta("climb_top", o.y + c.y + size.y * 0.5)
	m.add_child(sb)
	_nodes.append(sb)


func _rope(x: float, z: float, y0: float, y1: float) -> void:
	_climb(Vector3(0.3, y1 - y0, 0.3), Vector3(x, (y0 + y1) * 0.5, z), Vector3.ZERO)


## A climbing wall facing -x (its face at x = fx), z from z0 to z1, y0 .. y1 (the holds' volume, as _holds).
func _wall(fx: float, z0: float, z1: float, y0: float, y1: float) -> void:
	_box(Vector3(1.0, y1 - y0 + 0.5, z1 - z0), Vector3(fx + 0.5, (y0 + y1) * 0.5, (z0 + z1) * 0.5))
	_climb(Vector3(0.45, y1 - y0, z1 - z0), Vector3(fx - 0.2, (y0 + y1) * 0.5, (z0 + z1) * 0.5), Vector3(-1, 0, 0))


func _clear() -> void:
	for n in _nodes:
		if is_instance_valid(n):
			n.free()
	_nodes.clear()


# ------------------------------------------------------------------ the searches
## Each: {"name", "lo", "hi", "make": Callable(v) -> trial}. A trial: {"setup": Callable (builds pieces),
## "start": Vector3 (local), "dur", "input": Callable(t, s, host) -> [move, buttons], "ok": Callable(s, host) -> bool,
## "bad": Callable(s, host) -> bool (optional: ends it early as a miss)}.

const FWD := Vector2(1, 0)
const J := 1
const S := 16


func _feet(h) -> float:
	return h.global_position.y - 0.85 - o.y


func _lx(h) -> float:
	return h.global_position.x - o.x


func _grounded(h) -> bool:
	return h._ground() != null or h._feet_ground() != null


## A run at a gap: runway top H ending at x = 0, the far block from x = g (top H + dy). Start `back` m behind
## the edge, at rest; stick forward (+ sprint); jump when the centre passes x = jx, held 0.6 s.
## need: "feet" (landed, no mantle) or "any" (a catch and pull-up counts).
func _gap_trial(g: float, dy: float, sprint: bool, need: String, back := 9.0, jx := -0.1) -> Dictionary:
	var top := H + dy
	return {
		"setup": func():
			_box(Vector3(10, H, 3), Vector3(-5, H * 0.5, 0))
			_box(Vector3(14, top, 3), Vector3(g + 7.0, top * 0.5, 0)),
		"start": Vector3(-back, H + 0.95, 0), "dur": 3.0 + back / 6.0,
		"input": func(t, s, h):
			if not s.has("jt") and _lx(h) > jx:
				s["jt"] = t
			var jb := J if s.has("jt") and t < float(s.jt) + 0.6 else 0
			return [FWD if t > 0.05 else Vector2.ZERO, (S if sprint else 0) | jb],
		"ok": func(s, h):
			if need == "feet" and int(h.pk_stats.mantles) > int(s.m0):
				return false
			return _grounded(h) and absf(_feet(h) - top) < 0.12 and _lx(h) > g - 0.1 and h._mantle.is_empty(),
		"bad": func(s, h): return _feet(h) < minf(H, top) - 2.0 or (int(h.pk_stats.mantles) > int(s.m0) and need == "feet"),
	}


## A jump at a rope: runway top H ending at x = 0; a rope at x = g from 0.3 m up to 9 m.
func _rope_trial(g: float, sprint: bool) -> Dictionary:
	return {
		"setup": func():
			_box(Vector3(10, H, 3), Vector3(-5, H * 0.5, 0))
			_rope(g, 0.0, 0.3, 9.0),
		"start": Vector3(-9.0, H + 0.95, 0), "dur": 4.5,
		"input": func(t, s, h):
			if not s.has("jt") and _lx(h) > -0.1:
				s["jt"] = t
			var jb := J if s.has("jt") and t < float(s.jt) + 0.6 else 0
			return [FWD if t > 0.05 else Vector2.ZERO, (S if sprint else 0) | jb],
		"ok": func(_s, h): return h.climbing != null,
		"bad": func(_s, h): return _feet(h) < H - 3.0,
	}


## Climb A to its top, then a lunge up (stick toward the climb): does it catch climb B, `d` over A's top?
func _lunge_trial(d: float, rope: bool) -> Dictionary:
	var top := 4.0
	return {
		"setup": func():
			if rope:
				_rope(0.0, 0.0, 0.3, top)
				_rope(0.0, 0.0, top + d, top + d + 4.0)
			else:
				_wall(0.0, -1.0, 1.0, 0.3, top)
				_wall(0.0, -1.0, 1.0, top + d, top + d + 4.0),
		"start": Vector3(-0.45, 0.95, 0), "dur": 4.5,
		"input": func(t, s, h):
			# up to the top, hold still there a moment, then jump with the stick toward it
			if h.climbing != null and h.global_position.y - o.y + 0.25 >= top - 0.05 and not s.has("at"):
				s["at"] = t
			var jb := J if s.has("at") and t > float(s.at) + 0.3 and t < float(s.at) + 0.45 else 0
			if jb:
				s["jt"] = t
			if rope and s.has("jt") and jb == 0:
				# in the air off a rope: a light touch toward it (a full stick carries you past it), as bots do
				var a := clampf((-0.3 - _lx(h)) * 3.0, -1.0, 1.0)
				if absf(a) < 0.32:
					a = 0.32 if a >= 0.0 else -0.32
				return [Vector2(a, 0), 0]
			return [FWD, jb],
		"ok": func(_s, h): return h.climbing != null and h.global_position.y - o.y + 0.25 > top + d + 0.2,
		"bad": func(_s, h): return _feet(h) < -0.5,
	}


## On a climbing wall (z -1 .. 1) half-way up, a leap along it (stick +z): does it catch the panel `g` across?
func _side_trial(g: float) -> Dictionary:
	return {
		"setup": func():
			_wall(0.0, -1.0, 1.0, 0.3, 7.0)
			_wall(0.0, 1.0 + g, 4.0 + g, 0.3, 7.0),
		"start": Vector3(-0.45, 0.95, 0.4), "dur": 4.0,
		"input": func(t, s, h):
			if h.climbing != null and h.global_position.y - o.y > 2.6 and not s.has("at"):
				s["at"] = t
			var mv := FWD
			if s.has("at"):
				mv = Vector2.ZERO if t < float(s.at) + 0.2 else Vector2(0, 1)
			var jb := J if s.has("at") and t > float(s.at) + 0.25 and t < float(s.at) + 0.4 else 0
			if jb:
				s["jt"] = t
			return [mv, jb],
		"ok": func(s, h): return s.has("jt") and h.climbing != null and h.global_position.z - o.z > 1.0 + g,
		"bad": func(_s, h): return _feet(h) < -0.5,
	}


## At the top of a rope (top 4 m) a block beside it, its face 0.45 m off the rope's axis, its top `u` over
## the rope's top: up the rope holding toward it, then (if you're still on the rope) a lunge with the stick
## toward the block.
func _top_up_trial(u: float) -> Dictionary:
	var top := 4.0
	return {
		"setup": func():
			_rope(0.0, 0.0, 0.3, top)
			_box(Vector3(3, top + u, 3), Vector3(0.45 + 1.5, (top + u) * 0.5, 0)),
		"start": Vector3(-0.45, 0.95, 0), "dur": 4.5,
		"input": func(t, s, h):
			if h.climbing != null and h.global_position.y - o.y + 0.25 >= top - 0.05 and not s.has("at"):
				s["at"] = t
			var jb := J if s.has("at") and t > float(s.at) + 0.3 and t < float(s.at) + 0.6 else 0
			return [FWD, jb],
		"ok": func(_s, h): return _grounded(h) and absf(_feet(h) - (top + u)) < 0.12 and h._mantle.is_empty(),
		"bad": func(s, h): return s.has("at") and _feet(h) < top - 3.0,
	}


## At the top of a rope (top 4 m) a leap off it (stick away from it, toward a block `g` beyond the rope's
## axis, its top `u` over the rope's top), stick held toward the block.
func _top_out_trial(g: float, u: float) -> Dictionary:
	var top := 4.0
	return {
		"setup": func():
			_rope(0.0, 0.0, 0.3, top)
			_box(Vector3(3, top + u, 3), Vector3(g + 1.5, (top + u) * 0.5, 0)),
		# you hang on the rope's -x side facing +x... so the block is behind the rope: start on its +x side
		# instead, facing -x, and leap back toward +x (away from the rope)
		"start": Vector3(0.45, 0.95, 0), "dur": 4.5,
		"input": func(t, s, h):
			if h.climbing != null and h.global_position.y - o.y + 0.25 >= top - 0.05 and not s.has("at"):
				s["at"] = t
			if not s.has("at"):
				return [-FWD, 0]
			var jb := J if t > float(s.at) + 0.3 and t < float(s.at) + 0.9 else 0
			return [Vector2.ZERO if t < float(s.at) + 0.25 else FWD, jb],
		"ok": func(_s, h): return _grounded(h) and absf(_feet(h) - (top + u)) < 0.12 and h._mantle.is_empty() and _lx(h) > g - 0.2,
		"bad": func(s, h): return s.has("at") and _feet(h) < minf(top, top + u) - 2.5,
	}


func _searches() -> Array:
	if not OS.has_environment("REACH_FULL"):
		return _gate_searches()
	# REACH_FULL=1: every row, walking and sprinting (how reach.gd MEASURED was taken; ~600 trials, half an hour)
	var out: Array = []
	for sp in [false, true]:
		var w := "sprint" if sp else "walk"
		# a catch counts ("any"); the take-off with the centre over the edge, or a 0.25 m coyote jump past it
		# (the report keeps the better of the two: near the limit success isn't always monotone in the gap)
		for dy in [-2.0, -1.0, 0.0, 0.5, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5]:
			for jx in [0.0, 0.25]:
				var name := "gap_%s_any_%+.1f/%+.2f" % [w, dy, jx]
				out.append({"name": name, "lo": 1.0 if dy > 0.0 else 0.3, "hi": 13.0, "make": func(g): return _gap_trial(g, dy, sp, "any", 9.0, jx)})
		# landed on your feet (no catch): only level or down (onto anything higher the catch comes first)
		for dy in [-2.0, -1.0, 0.0]:
			var name2 := "gap_%s_feet_%+.1f" % [w, dy]
			out.append({"name": name2, "lo": 0.3, "hi": 13.0, "make": func(g): return _gap_trial(g, dy, sp, "feet", 9.0, 0.0)})
		out.append({"name": "rope_%s" % w, "lo": 0.5, "hi": 12.0, "make": func(g): return _rope_trial(g, sp)})
	# a standing jump off a 1.2 m perch (from its middle, walking)
	out.append({"name": "stand_feet_+0.0", "lo": 0.3, "hi": 8.0, "make": func(g): return _gap_trial(g, 0.0, false, "feet", 0.6)})
	out.append({"name": "stand_any_+1.0", "lo": 1.0, "hi": 8.0, "make": func(g): return _gap_trial(g, 1.0, false, "any", 0.6)})
	for back in [0.3, 1.0, 2.0, 3.0]:
		out.append({"name": "run_%.1fm_feet" % back, "lo": 0.3, "hi": 9.0, "make": func(g): return _gap_trial(g, 0.0, true, "feet", back)})
	out.append({"name": "lunge_rope", "lo": 0.1, "hi": 4.0, "make": func(d): return _lunge_trial(d, true)})
	out.append({"name": "lunge_wall", "lo": 0.1, "hi": 4.0, "make": func(d): return _lunge_trial(d, false)})
	out.append({"name": "side_leap", "lo": 0.2, "hi": 6.0, "make": func(g): return _side_trial(g)})
	out.append({"name": "top_up", "lo": -0.5, "hi": 4.0, "make": func(u): return _top_up_trial(u)})
	for u in [-1.0, 0.0, 1.0]:
		out.append({"name": "top_out_%+.0f" % u, "lo": 0.5, "hi": 8.0, "make": func(g): return _top_out_trial(g, u)})
	if OS.has_environment("REACH_ONLY"):
		var only := OS.get_environment("REACH_ONLY")
		out = out.filter(func(x): return Array(only.split(",")).any(func(o): return str(x.name).begins_with(o)))
	return out


## The gate (the default; check_game runs it): the rows that set best(), each searched in a bracket round the
## value reach.gd MEASURED holds (6 halvings: ~4 cm), so a movement change that reaches further fails it.
func _gate_searches() -> Array:
	var M: Dictionary = Reach.MEASURED
	var out: Array = []
	var br := func(name: String, v: float, make: Callable) -> void:
		out.append({"name": name, "lo": v * 0.8, "hi": v * 1.2 + 0.2, "make": make, "steps": 6})
	for dy in [-2.0, 0.0, 1.5, 3.0]:
		br.call("gap_sprint_any_%+.1f" % dy, float(M.sprint_any[dy]), func(g): return _gap_trial(g, dy, true, "any", 5.0, 0.0))
	# (3.5 m up: never caught; a 1 m gap there must fail too)
	out.append({"name": "gap_sprint_any_+3.5", "lo": 1.0, "hi": 1.05, "make": func(g): return _gap_trial(g, 3.5, true, "any", 5.0, 0.0), "steps": 0})
	br.call("gap_walk_feet_+0.0", float(M.walk_feet[0.0]), func(g): return _gap_trial(g, 0.0, false, "feet", 5.0, 0.0))
	br.call("rope_sprint", float(M.rope_sprint), func(g): return _rope_trial(g, true))
	br.call("lunge_rope", float(M.lunge_rope), func(d): return _lunge_trial(d, true))
	br.call("side_leap", float(M.side_leap), func(g): return _side_trial(g))
	br.call("top_out_+0", float(M.top_out[0.0]), func(g): return _top_out_trial(g, 0.0))
	br.call("top_up", float(M.top_up), func(u): return _top_up_trial(u))
	return out


# ------------------------------------------------------------------ running them

func tick(dt: float) -> void:
	var host = m.game.players_by_peer.get(1)
	if host == null:
		return
	m._lab_safe[1] = true
	m.lava_y = -20.0
	if _q.is_empty() and _cur.is_empty():
		if _res.is_empty():
			_q = _searches()
		else:
			_report()
			return
	if _cur.is_empty():
		_cur = _q.pop_front()
		_cur["step"] = 0
		_cur["phase"] = "lo"   # first: the low end must work (else the search says -1)
		_start(host, float(_cur.lo))
		return
	if _tr.is_empty():
		return
	_t += dt
	var s: Dictionary = _tr.s
	var io: Array = (_tr.input as Callable).call(_t, s, host)
	m.game.inputs[1] = {"m": io[0], "b": io[1]}
	if OS.has_environment("REACH_TRACE") and str(_cur.name).begins_with(OS.get_environment("REACH_TRACE")):
		var p: Vector3 = host.global_position - o
		print("%s v%.2f t%.2f p(%.2f,%.2f,%.2f) vy%.2f g%s clb%s mant%s in%s" % [_cur.name, float(_tr.v), _t, p.x, p.y - 0.85, p.z, host.linear_velocity.y, _grounded(host), host.climbing != null, not host._mantle.is_empty(), str(io)])
	var ok := _t > 0.1 and bool((_tr.ok as Callable).call(s, host))
	var bad := not ok and _tr.has("bad") and bool((_tr.bad as Callable).call(s, host))
	if ok or bad or _t > float(_tr.dur):
		_n_trials += 1
		_done(host, ok)


func _start(host, v: float) -> void:
	_clear()
	var tr: Dictionary = (_cur.make as Callable).call(v)
	(tr.setup as Callable).call()
	host.parkour = true
	host._parkour_off()
	m.respawn(host, o + (tr.start as Vector3))
	host.global_basis = Basis()
	host.linear_velocity = Vector3.ZERO
	host.facing = Vector3(1, 0, 0)
	m.game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	tr["s"] = {"m0": int(host.pk_stats.mantles)}
	tr["v"] = v
	_tr = tr
	_t = 0.0


const STEPS := 8


func _done(host, ok: bool) -> void:
	var c := _cur
	if str(c.phase) == "lo":
		if not ok:
			_res[str(c.name)] = -1.0
			_cur = {}
			_tr = {}
			_clear()
			return
		c.phase = "bin"
	else:
		var mid := (float(c.lo) + float(c.hi)) * 0.5
		if ok:
			c.lo = mid
		else:
			c.hi = mid
		c.step = int(c.step) + 1
	if int(c.step) >= int(c.get("steps", STEPS)):
		_res[str(c.name)] = snappedf(float(c.lo), 0.01)
		print("REACH %s %.2f (%d trials)" % [c.name, float(c.lo), _n_trials])
		_cur = {}
		_tr = {}
		_clear()
		return
	_start(host, (float(c.lo) + float(c.hi)) * 0.5)


func _report() -> void:
	_clear()
	m.lab_m = {}
	for k in _res:
		var key := str(k).split("/")[0]   # (the best of the take-off points)
		m.lab_m[key] = maxf(float(m.lab_m.get(key, -1.0)), float(_res[k]))
	var miss: Array = []
	for k in m.lab_m:
		if float(m.lab_m[k]) < 0.0 and not str(k).ends_with("_+3.5"):
			miss.append(str(k))
	m.lab_m["trials"] = _n_trials
	var f: Array = []
	if not miss.is_empty():
		f.append("nothing found (even the easy end failed): " + ", ".join(PackedStringArray(miss)))
	# scripts/procgen/reach.gd best() proves dead ends: it must never be under what a player does today (a change to
	# the movement or the climb table that reaches further shows up here: measure again with REACH_FULL=1 and
	# update reach.gd MEASURED)
	var B := Reach.best()
	var R: Dictionary = m.lab_m
	for k in R:
		var key := str(k)
		var v := float(R[k])
		if v < 0.0 or not key.begins_with("gap_"):
			continue
		var dy := float(key.substr(key.rfind("_") + 1))
		var allowed := Reach.jump_gap(B, dy)
		if v > allowed + 0.05:
			f.append("%s %.2f m: best() allows %.2f" % [key, v, allowed])
	var lun := maxf(float(R.get("lunge_rope", 0.0)), float(R.get("lunge_wall", 0.0)))
	if lun > float(B.hop_up) + 0.05:
		f.append("a lunge catches %.2f m up: best() hop_up %.2f" % [lun, float(B.hop_up)])
	if float(R.get("side_leap", 0.0)) > float(B.hop) + 0.05:
		f.append("a side leap crosses %.2f m: best() hop %.2f" % [float(R.side_leap), float(B.hop)])
	if float(R.get("rope_sprint", 0.0)) > float(B.grab_far) + 0.05:
		f.append("a rope caught %.2f m out: best() grab_far %.2f" % [float(R.rope_sprint), float(B.grab_far)])
	if float(R.get("top_out_+0", 0.0)) > float(B.off_gap) + 0.05:
		f.append("off a rope's top %.2f m: best() off %.2f" % [float(R["top_out_+0"]), float(B.off_gap)])
	if float(R.get("top_up", 0.0)) > float(B.off_up) + 0.05:
		f.append("off a rope's top %.2f m up: best() off_up %.2f" % [float(R.top_up), float(B.off_up)])
	if not f.is_empty():
		m.lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	m.lab_report()
