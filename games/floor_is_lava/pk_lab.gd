extends RefCounted
## Climbing feel labs (docs/designs/game_feel_guide.md step 4; numbers: scripts/feel/climb.gd).
##   lava_pk_feel: the host runs one move after another on a row of test pieces (z 24..62 beyond the lava_moves
##     rig) while every physics tick is traced; each test's numbers come from its trace: mantle times
##     (waist-high vault, head-high pull-up), speed in / out of a mantle, step-up delay, the catch window (reach
##     and time), climb speeds in both gears, the three climb jumps, landing control.
##   lava_pk_net: a real headless --join client (--lab=lava_pk_client, --fake-lag=60,10,0) presses forward and
##     jump through Input: it vaults a waist-high box, jumps onto a rope, climbs it (sprint: the fast gear) and
##     pulls up onto the tower top. The client logs where it draws itself; the server checks the client stopped
##     where the server's body is, and that the drawn body never snapped.
## Pieces are built on every peer by FIL's _build_moves_rig (static colliders, same on the client).

const PlayerScript = preload("res://scripts/entities/player.gd")
const Build = preload("res://scripts/build.gd")
const Interp = preload("res://scripts/interp.gd")
const ReachLab = preload("res://games/floor_is_lava/reach_lab.gd")
const DT := 1.0 / 60.0

var m        # the Floor Is Lava mode
var _reach = null   # lava_pk_reach (reach_lab.gd): the real jump / climb limits the tower generator is set from
var rig: Vector3

# lanes (local to rig: x = 0 is the face of each piece, you run +x at it)
const Z_VAULT := 26.0     # a 1.0 m box (waist-high)
const Z_KNEE := 30.0      # a 0.4 m box (under the knee)
const Z_STEP7 := 34.0     # a 0.7 m box (over the knee, under the waist)
const Z_HEAD := 38.0      # a 1.8 m ledge (head-high: a jump and a pull-up)
const Z_L26 := 42.0       # a 2.6 m ledge (the tower's usual pull-up)
const Z_DROP := 46.0      # a 3 m high platform ending at x = 0 (walk off it: the landing)
const Z_WALL := 53.0      # a 6 m wide climbing wall (face x = 1, z 50..56), 8 m high
const Z_WALL2 := 59.75    # a second one past a 2 m gap (z 58..61.5)
const NET_X := 40.0       # the net course: vault box, rope, rope tower (run -z)
const NET_TOWER := Vector3(40.0, 2.25, 27.0)   # 2 x 4.5 x 8 (z 23..31): room to stop on top after a sprint mantle
const NET_ROPE := Vector3(40.0, 2.6, 31.7)
const NET_START := Vector3(40.0, 0.95, 40.0)


func _init(mode) -> void:
	m = mode
	rig = mode.RIG


static func wants(lab: String) -> bool:
	return lab.begins_with("lava_pk")


func build() -> void:
	var W := Color(0.92, 0.92, 0.9)
	var WOOD := Color(0.55, 0.38, 0.22)
	Build.box(m, Vector3(90, 1, 44), rig + Vector3(15, -0.5, 44), Color(0.5, 0.6, 0.45))
	Build.box(m, Vector3(2, 1.0, 2), rig + Vector3(1, 0.5, Z_VAULT), WOOD)
	Build.box(m, Vector3(2, 0.4, 2), rig + Vector3(1, 0.2, Z_KNEE), WOOD)
	Build.box(m, Vector3(2, 0.7, 2), rig + Vector3(1, 0.35, Z_STEP7), WOOD)
	Build.box(m, Vector3(2, 1.8, 2), rig + Vector3(1, 0.9, Z_HEAD), W)
	Build.box(m, Vector3(2, 2.6, 3), rig + Vector3(1, 1.3, Z_L26), W)
	Build.box(m, Vector3(8, 3.0, 2), rig + Vector3(-4, 1.5, Z_DROP), WOOD)
	Build.box(m, Vector3(1, 8, 6), rig + Vector3(1.5, 4, Z_WALL), W)
	m._climb_vol(rig + Vector3(0.78, 4, Z_WALL), Vector3(0.45, 8, 6), Vector3(-1, 0, 0), 8.0)
	Build.box(m, Vector3(1, 8, 3.5), rig + Vector3(1.5, 4, Z_WALL2), W)
	m._climb_vol(rig + Vector3(0.78, 4, Z_WALL2), Vector3(0.45, 8, 3.5), Vector3(-1, 0, 0), 8.0)
	# the net course
	Build.box(m, Vector3(3, 1.0, 1), rig + Vector3(NET_X, 0.5, 36.5), WOOD)
	Build.box(m, Vector3(2, 4.5, 8), rig + NET_TOWER, W)
	m._climb_vol(rig + NET_ROPE, Vector3(0.3, 2.8, 0.3), Vector3.ZERO, 4.8)
	if Net.lab == "lava_pk_reach":
		_reach = ReachLab.new(m)
		_reach.build()


func tick(dt: float) -> void:
	if Net.lab == "lava_pk_reach":
		if _reach == null:
			_reach = ReachLab.new(m)
		_reach.tick(dt)
	elif Net.lab == "lava_pk_feel":
		_feel_tick(dt)
	elif Net.lab == "lava_pk_net":
		_net_tick(dt)


# ------------------------------------------------------------------ lava_pk_feel

var _i := -1
var _t := 0.0
var _s := {}          # the running test's state
var _tr: Array = []   # its trace: one dict per tick
var _res := {}

const FWD := Vector2(1, 0)
const BACK := Vector2(-1, 0)
const SIDE := Vector2(0, 1)
const J := 1
const S := 16


## [name, start (local), seconds, input(t, state, host) -> [move, buttons]]
func _tests() -> Array:
	var run_jump := func(at_x: float, sprint: bool, hold: float):
		return func(t, s, h):
			var x: float = h.global_position.x - rig.x
			if not s.has("jt") and x > at_x:
				s["jt"] = t
			var jb := J if s.has("jt") and t < float(s.jt) + hold else 0
			return [FWD, (S if sprint else 0) | jb]
	return [
		["vault_walk", Vector3(-5, 0.95, Z_VAULT), 2.2, func(_t, _s, _h): return [FWD, 0]],
		["vault_sprint", Vector3(-6, 0.95, Z_VAULT), 2.2, func(_t, _s, _h): return [FWD, S]],
		["knee_walk", Vector3(-5, 0.95, Z_KNEE), 2.0, func(_t, _s, _h): return [FWD, 0]],
		["step7_walk", Vector3(-5, 0.95, Z_STEP7), 2.0, func(_t, _s, _h): return [FWD, 0]],
		["step7_push", Vector3(-0.42, 0.95, Z_STEP7), 1.5, func(t, s, _h):
			if t > 0.3 and not s.has("jt"):
				s["jt"] = 0.3
			return [FWD * 0.5 if t > 0.3 else Vector2.ZERO, 0]],
		["head_stand", Vector3(-0.5, 0.95, Z_HEAD), 1.6, func(t, s, _h):
			if t > 0.3 and not s.has("jt"):
				s["jt"] = t
			return [FWD if t > 0.2 else Vector2.ZERO, J if t > 0.3 and t < 0.9 else 0]],
		["head_run", Vector3(-6, 0.95, Z_HEAD), 2.4, run_jump.call(-1.7, false, 0.5)],
		["l26_stand", Vector3(-0.5, 0.95, Z_L26), 1.8, func(t, s, _h):
			if t > 0.3 and not s.has("jt"):
				s["jt"] = t
			return [FWD if t > 0.2 else Vector2.ZERO, J if t > 0.3 and t < 0.9 else 0]],
		["l26_run", Vector3(-7, 0.95, Z_L26), 2.6, run_jump.call(-1.8, false, 0.6)],
		["l26_sprint", Vector3(-8, 0.95, Z_L26), 2.6, run_jump.call(-2.3, true, 0.6)],
		# a missed jump: taken off too far out, you reach the wall coming down with the lip at your chest
		["l26_far", Vector3(-8, 0.95, Z_L26), 2.6, run_jump.call(-3.15, false, 0.6)],
		["drop_land", Vector3(-3, 3.95, Z_DROP), 2.0, func(_t, _s, _h): return [FWD, 0]],
		["drop_turn", Vector3(-3, 3.95, Z_DROP), 2.0, func(t, s, h):
			if not s.has("air") and h._ground() == null and h.global_position.y < 3.5:
				s["air"] = t
			if s.has("air") and not s.has("touch") and h._ground() != null:
				s["touch"] = t
			return [BACK if s.has("touch") else FWD, 0]],
		["climb", Vector3(-1.2, 0.95, Z_WALL), 2.6, func(_t, _s, _h): return [FWD, 0]],
		["climb_sprint", Vector3(-1.2, 0.95, Z_WALL), 2.6, func(_t, _s, _h): return [FWD, S]],
		["side", Vector3(-1.2, 0.95, Z_WALL - 2.0), 2.4, func(t, _s, _h): return [FWD if t < 0.9 else SIDE, 0]],
		["side_sprint", Vector3(-1.2, 0.95, Z_WALL - 2.0), 2.4, func(t, _s, _h): return [FWD if t < 0.9 else SIDE, S if t >= 0.9 else 0]],
		# climb jumps: on the wall from 1.2 s, (hold still,) jump at 1.6 s
		["cj_up", Vector3(-1.2, 0.95, Z_WALL), 3.2, func(t, s, _h):
			if t >= 1.6 and not s.has("jt"):
				s["jt"] = t
			return [FWD if t < 1.0 or t >= 1.55 else Vector2.ZERO, J if t >= 1.6 and t < 1.9 else 0]],
		["cj_away", Vector3(-1.2, 0.95, Z_WALL), 3.2, func(t, s, _h):
			if t >= 1.6 and not s.has("jt"):
				s["jt"] = t
			var mv := FWD if t < 1.0 else (Vector2.ZERO if t < 1.55 else (BACK if t < 1.85 else SIDE))
			return [mv, J if t >= 1.6 and t < 1.9 else 0]],
		["cj_side", Vector3(-1.2, 0.95, 55.5), 3.2, func(t, s, _h):
			if t >= 1.6 and not s.has("jt"):
				s["jt"] = t
			var mv := FWD if t < 1.0 else (Vector2.ZERO if t < 1.55 else (SIDE if t < 1.7 else Vector2(0.45, 0.9)))
			return [mv, J if t >= 1.6 and t < 1.9 else 0]],
		# a sprint jump at the lava_moves rig's 3.4 m wall (face z = -2.5) must NOT catch (that wall is "too high")
		["no_34_sprint", Vector3(10, 0.95, 5), 2.6, func(t, s, h):
			if not s.has("jt") and h.global_position.z - rig.z < -0.6:
				s["jt"] = t
			return [Vector2(0, -1), S | (J if s.has("jt") and t < float(s.jt) + 0.6 else 0)]],
		# the net lab's course on the host (what lava_pk_net's client does): vault, jump to the rope, sprint up, pull up
		["course", NET_START, 4.5, func(t, s, h):
			var z: float = h.global_position.z - rig.z
			if not s.has("jt") and z < NET_ROPE.z + 1.5:
				s["jt"] = t
			var top: bool = h.global_position.y - 0.85 > 4.3
			if top:
				s["top"] = true
			var bb := (S if z < NET_ROPE.z + 2.3 else 0) | (J if s.has("jt") and t < float(s.jt) + 0.5 else 0)
			return [Vector2.ZERO if s.has("top") else Vector2(0, -1), 0 if s.has("top") else bb]],
		# the catch window: dropped beside the 2.6 m ledge (centre 0.55 m off the face) from 1.4 m over the lip
		["catch_fall", Vector3(-0.55, 4.0, Z_L26), 1.2, func(_t, _s, _h): return [Vector2.ZERO, 0]],
		# the grace: a standing jump at the wall, no stick (when do the hands come in reach?), then the same jump
		# holding toward the wall but letting go 0.06 s before that: still catches
		["catch_jump", Vector3(-0.55, 0.95, Z_L26), 1.2, func(t, s, _h):
			if t > 0.3 and not s.has("jt"):
				s["jt"] = t
			return [Vector2.ZERO, J if t > 0.3 and t < 0.9 else 0]],
		["catch_late", Vector3(-0.55, 0.95, Z_L26), 1.2, func(t, s, _h):
			return [FWD if t > 0.2 and t < float(s.get("rel", 0.0)) else Vector2.ZERO, J if t > 0.3 and t < 0.9 else 0]],
	]


func _host():
	return m.game.players_by_peer.get(1)


func _feel_tick(dt: float) -> void:
	var host = _host()
	if host == null:
		return
	m._lab_safe[1] = true
	m.lava_y = -20.0
	var tests := _tests()
	if OS.has_environment("PK_ONLY"):
		var only := OS.get_environment("PK_ONLY").split(",")
		tests = tests.filter(func(T): return str(T[0]) in only)
	if _i < 0 or _t > float(tests[_i][2]):
		if _i >= 0:
			_res[tests[_i][0]] = _analyse(str(tests[_i][0]), host)
		_i += 1
		_t = 0.0
		if _i >= tests.size():
			_report()
			return
		var T: Array = tests[_i]
		host.parkour = true
		host._parkour_off()
		m.respawn(host, rig + (T[1] as Vector3))
		host.global_basis = Basis()
		host.facing = Vector3(1, 0, 0)
		_tr = []
		_s = {"m0": int(host.pk_stats.mantles), "j0": int(host.pk_stats.jumps), "s0": int(host.pk_stats.get("steps", 0))}
		if str(T[0]) == "catch_fall":
			_res["catch_reach"] = _catch_sweep(host, rig + (T[1] as Vector3))
		if str(T[0]) == "catch_late":
			# let go of the stick this long before the lip came into reach in catch_fall (inside the grace)
			_s["rel"] = float(_res.get("catch_jump", {}).get("open_t", 0.5)) - 0.06
		return
	var T2: Array = tests[_i]
	var io: Array = (T2[3] as Callable).call(_t, _s, host)
	m.game.inputs[1] = {"m": io[0], "b": io[1]}
	_t += dt
	var p: Vector3 = host.global_position
	var v: Vector3 = host.linear_velocity
	var row := {"t": _t, "x": p.x - rig.x, "y": p.y, "z": p.z - rig.z, "vx": v.x, "vy": v.y, "vz": v.z,
		"hs": Vector2(v.x, v.z).length(), "g": host._ground() != null, "mant": not host._mantle.is_empty(),
		"clb": host.climbing, "kn": host.knocked, "mv": io[0]}
	if str(T2[0]).begins_with("catch"):
		row["can"] = _can_catch(host, Vector3(1, 0, 0))
	_tr.append(row)
	if OS.has_environment("LAVA_DEBUG"):
		print("%s t%.2f x%.2f y%.2f z%.2f v(%.2f,%.2f,%.2f) g%s mant%s clb%s" % [T2[0], _t, row.x, row.y, row.z, v.x, v.y, v.z, row.g, row.mant, row.clb != null])


## Would the hands catch a ledge in `dir` right now (the in-air catch)?
func _can_catch(host, dir: Vector3) -> bool:
	if host.has_method("_air_ledge"):
		return host._air_ledge(dir) != null
	return host._ledge(dir, PlayerScript.MANTLE_LOW, PlayerScript.MANTLE_UP, PlayerScript.MANTLE_REACH) != null


## The catch window's shape: the body put at (dx from the face, dy under the lip) beside the 2.6 m ledge.
func _catch_sweep(host, back: Vector3) -> Dictionary:
	var top := 2.6
	var face_x := rig.x
	var dir := Vector3(1, 0, 0)
	var at := func(dx: float, dy: float) -> bool:
		host.global_position = Vector3(face_x - dx, top - dy, rig.z + Z_L26)
		return _can_catch(host, dir)
	var fwd := 0.0
	var dx := 0.38
	while dx <= 1.6:
		if at.call(dx, 0.4):
			fwd = dx
		dx += 0.05
	var up := -9.0
	var low := 9.0
	var dy := -1.2
	while dy <= 1.6:
		if at.call(0.45, dy):
			up = maxf(up, dy)   # the lip this far over the centre (the body's centre is top - dy)
			low = minf(low, dy)
		dy += 0.05
	host.global_position = back
	return {"fwd_m": snappedf(fwd, 0.01), "over_centre_max": snappedf(up, 0.01), "over_centre_min": snappedf(low, 0.01)}


func _analyse(name: String, host) -> Dictionary:
	var r := {}
	var tr := _tr
	if tr.is_empty():
		return r
	# the first mantle: start, end, speeds round it
	var ms := -1
	var me := -1
	for k in tr.size():
		if ms < 0 and tr[k].mant:
			ms = k
		elif ms >= 0 and me < 0 and not tr[k].mant:
			me = k
			break
	r["mantles"] = int(host.pk_stats.mantles) - int(_s.m0)
	if host.pk_stats.has("steps"):
		r["steps"] = int(host.pk_stats.steps) - int(_s.get("s0", 0))
	if ms >= 0:
		var e := me if me >= 0 else tr.size() - 1
		r["mantle_s"] = snappedf((e - ms) * DT, 0.01)
		r["hs_in"] = snappedf(float(tr[maxi(ms - 1, 0)].hs), 0.01)
		var mn := 99.0
		for k in range(ms, e + 1):
			mn = minf(mn, float(tr[k].hs))
		r["hs_min_in_mantle"] = snappedf(mn, 0.01)
		r["hs_out"] = snappedf(float(tr[e].hs), 0.01)
		var a := mini(e + 15, tr.size() - 1)
		r["hs_after"] = snappedf(float(tr[a].hs), 0.01)   # 0.25 s after the mantle
		r["vx_after"] = snappedf(float(tr[a].vx), 0.01)
		r["rise"] = snappedf(float(tr[e].y) - float(tr[ms].y), 0.01)
		if _s.has("jt"):
			r["press_to_mantle_s"] = snappedf(float(tr[ms].t) - float(_s.jt), 0.01)
	# when the feet were first on top of the piece (ground under you and up there)
	var tops := {"vault": 1.0, "knee": 0.4, "step7": 0.7, "head": 1.8, "l26": 2.6}
	for key in tops:
		if name.begins_with(key):
			var h: float = tops[key]
			for row in tr:
				if row.g and float(row.y) - 0.85 > h - 0.1 and float(row.x) > -0.1:
					r["on_top_t"] = snappedf(float(row.t), 0.01)
					if _s.has("jt"):
						r["press_to_top_s"] = snappedf(float(row.t) - float(_s.jt), 0.01)
					break
			r["on_top"] = r.has("on_top_t")
			# time lost crossing x -2 .. +1.5 against the speed you came in at
			var t0 := -1.0
			var t1 := -1.0
			var v0 := 0.0
			for row in tr:
				if t0 < 0.0 and float(row.x) >= -2.0:
					t0 = float(row.t)
					v0 = float(row.hs)
				if t1 < 0.0 and float(row.x) >= 1.5:
					t1 = float(row.t)
			if t0 >= 0.0 and t1 >= 0.0 and v0 > 1.0 and not _s.has("jt"):
				r["lost_s"] = snappedf((t1 - t0) - 3.5 / v0, 0.01)
				var mn2 := 99.0
				for row in tr:
					if float(row.t) >= t0 and float(row.t) <= t1:
						mn2 = minf(mn2, float(row.hs))
				r["hs_min_crossing"] = snappedf(mn2, 0.01)
	match name:
		"step7_push":
			if ms >= 0:
				r["push_delay_s"] = snappedf(float(tr[ms].t) - 0.3, 0.01)
		"drop_land", "drop_turn":
			var air := false
			var tk := -1
			for k in tr.size():
				if not tr[k].g and float(tr[k].y) < 3.7:
					air = true
				elif air and tr[k].g:
					tk = k
					break
			if tk >= 0:
				r["hs_touch"] = snappedf(float(tr[tk].hs), 0.01)
				var mn := 99.0
				var kn := 0.0
				for k in range(tk, mini(tk + 12, tr.size())):
					mn = minf(mn, float(tr[k].hs))
					kn = maxf(kn, float(tr[k].kn))
				r["hs_min_0_2s"] = snappedf(mn, 0.01)
				r["knocked"] = kn > 0.0
				if name == "drop_turn":
					# first frame the speed answers the reversed stick (vx drops), and time to -4 m/s
					var resp := -1.0
					var back := -1.0
					for k in range(tk, tr.size()):
						if resp < 0.0 and k > tk and float(tr[k].vx) < float(tr[k - 1].vx) - 0.05:
							resp = (k - tk) * DT
						if back < 0.0 and float(tr[k].vx) < -4.0:
							back = (k - tk) * DT
					r["first_response_s"] = snappedf(resp, 0.01)
					r["to_back_4_s"] = snappedf(back, 0.01)
		"climb", "climb_sprint":
			var vs: Array = []
			for row in tr:
				if row.clb != null and float(row.y) > 2.0 and float(row.y) < 6.5:
					vs.append(float(row.vy))
			vs.sort()
			r["climb_vy"] = snappedf(float(vs[vs.size() / 2]) if not vs.is_empty() else 0.0, 0.01)
		"side", "side_sprint":
			var vs: Array = []
			for row in tr:
				if row.clb != null and float(row.t) > 1.1:
					vs.append(float(row.vz))
			vs.sort()
			r["side_vz"] = snappedf(float(vs[vs.size() / 2]) if not vs.is_empty() else 0.0, 0.01)
		"cj_up", "cj_away", "cj_side":
			var kj := -1
			for k in tr.size():
				if float(tr[k].t) >= float(_s.get("jt", 99.0)):
					kj = k
					break
			if kj >= 0:
				var y0 := float(tr[kj].y)
				var x0 := float(tr[kj].x)
				var z0 := float(tr[kj].z)
				var c0 = tr[kj].clb
				var ymax := y0
				var xmin := x0
				var regrab := -1.0
				var other := false
				var land := -1.0
				var vz_air := 0.0
				for k in range(kj + 1, tr.size()):
					var row: Dictionary = tr[k]
					if regrab < 0.0:
						ymax = maxf(ymax, float(row.y))   # (up to the catch: a climb jump's own rise)
					xmin = minf(xmin, float(row.x))
					if regrab < 0.0 and row.clb != null and k > kj + 2:
						regrab = float(row.t) - float(tr[kj].t)
						other = row.clb != c0
						r["dz_at_grab"] = snappedf(float(row.z) - z0, 0.01)
						r["dy_at_grab"] = snappedf(float(row.y) - y0, 0.01)
					if land < 0.0 and row.g and k > kj + 5:
						land = float(row.t) - float(tr[kj].t)
						r["out_at_land"] = snappedf(x0 - float(row.x), 0.01)
					if regrab < 0.0 and land < 0.0:
						vz_air = maxf(vz_air, float(row.vz))
				r["rise"] = snappedf(ymax - y0, 0.01)
				r["regrab_s"] = snappedf(regrab, 0.01)
				r["grabbed_other"] = other
				r["max_out"] = snappedf(x0 - xmin, 0.01)
				r["land_s"] = snappedf(land, 0.01)
				r["air_vz"] = snappedf(vz_air, 0.01)
		"catch_fall", "catch_jump":
			var n := 0
			var open := -1.0
			for row in tr:
				if row.get("can", false):
					n += 1
					if open < 0.0:
						open = float(row.t)
						r["vy_open"] = snappedf(float(row.vy), 0.01)
			r["window_s"] = snappedf(n * DT, 0.01)
			r["open_t"] = snappedf(open, 0.01)
		"course":
			r["top"] = _s.has("top")
			r["climbs"] = int(host.pk_stats.climbs)
		"catch_late":
			r["released_at"] = snappedf(float(_s.get("rel", 0.0)), 0.01)
			r["caught"] = r["mantles"] > 0
	return r


func _report() -> void:
	m.lab_m = _res.duplicate(true)
	var R := _res
	var f: Array = []
	var want := func(k: String, key: String, lo: float, hi: float, what: String):
		if not R.has(k):
			return
		var v := float(R[k].get(key, -99.0))
		if v < lo or v > hi:
			f.append("%s: %s %.2f (want %.2f-%.2f)" % [k, what, v, lo, hi])
	if not OS.has_environment("PK_NOCHECK") and not OS.has_environment("PK_ONLY"):
		want.call("vault_walk", "mantle_s", 0.05, 0.27, "waist-high vault takes")
		want.call("vault_sprint", "mantle_s", 0.05, 0.27, "waist-high sprint vault takes")
		want.call("vault_walk", "lost_s", -1.0, 0.15, "a walking vault costs (s)")
		want.call("vault_sprint", "lost_s", -1.0, 0.15, "a sprint vault costs (s)")
		want.call("vault_sprint", "hs_out", 6.5, 99.0, "out of a sprint vault at (m/s)")
		want.call("knee_walk", "lost_s", -1.0, 0.08, "a knee-high step costs (s)")
		want.call("knee_walk", "hs_min_crossing", 3.5, 99.0, "a knee-high step slows you to (m/s)")
		want.call("step7_push", "push_delay_s", 0.0, 0.14, "push before a waist-high climb (s)")
		want.call("head_stand", "mantle_s", 0.33, 0.47, "head-high pull-up takes")
		want.call("head_run", "mantle_s", 0.15, 0.47, "running head-high mantle takes")
		want.call("l26_stand", "mantle_s", 0.15, 0.47, "2.6 m pull-up takes")
		want.call("l26_run", "hs_after", 4.5, 99.0, "out of a running 2.6 m mantle at (m/s)")
		want.call("l26_sprint", "hs_after", 6.0, 99.0, "out of a sprinting 2.6 m mantle at (m/s)")
		want.call("head_run", "hs_after", 4.5, 99.0, "out of a running head-high mantle at (m/s)")
		for k in ["vault_walk", "vault_sprint", "head_run", "l26_run", "l26_sprint", "knee_walk", "step7_walk"]:
			if R.has(k) and not R[k].get("on_top", false):
				f.append("%s: never got on top" % k)
		if R.has("no_34_sprint") and int(R.no_34_sprint.mantles) > 0:
			f.append("a sprint jump caught the 3.4 m wall (too high)")
		if R.has("course") and not R.course.top:
			f.append("the net course (vault, rope, pull-up) doesn't get to the top on the host")
		if R.has("l26_far") and int(R.l26_far.mantles) < 1:
			f.append("a jump that reaches the 2.6 m wall coming down (lip at the chest) doesn't catch")
		if R.has("catch_late") and not R.catch_late.caught:
			f.append("letting go of the stick %.2f s before the lip came into reach lost the catch (grace)" % (float(R.catch_jump.open_t) - float(R.catch_late.released_at)))
		var cr: Dictionary = R.get("catch_reach", {})
		if float(cr.get("fwd_m", 0.0)) < 0.9:
			f.append("hands reach only %.2f m out" % float(cr.get("fwd_m", 0.0)))
		if float(cr.get("over_centre_max", 0.0)) > 1.12:
			f.append("hands reach %.2f m over the centre (a 3.4 m wall would be climbable)" % float(cr.get("over_centre_max", 0.0)))
		want.call("climb", "climb_vy", 3.2, 3.8, "climb speed (m/s)")
		want.call("climb_sprint", "climb_vy", 4.6, 5.4, "sprint-climb speed (m/s)")
		want.call("cj_up", "rise", 1.3, 1.8, "climb lunge rise (m)")
		if R.has("cj_up") and float(R.cj_up.regrab_s) < 0.0:
			f.append("a lunge up doesn't catch the climb again")
		want.call("cj_away", "max_out", 1.0, 99.0, "wall leap out (m)")
		want.call("cj_away", "air_vz", 2.0, 99.0, "air control after a wall leap (m/s sideways)")
		if R.has("cj_side") and not R.cj_side.grabbed_other:
			f.append("a side leap doesn't cross the 2 m gap to the next wall")
		want.call("drop_land", "hs_min_0_2s", 4.5, 99.0, "speed right after a 3 m drop landing (m/s)")
		want.call("drop_turn", "first_response_s", 0.0, 0.034, "first response to the stick after landing (s)")
		for k in ["drop_land", "drop_turn"]:
			if R.has(k) and R[k].get("knocked", false):
				f.append("%s: knocked down by the landing" % k)
	if not f.is_empty():
		m.lab_m["FAIL"] = "; ".join(PackedStringArray(f))
	m.lab_report()


# ------------------------------------------------------------------ lava_pk_net: a real --join client with lag

var _n := {"pid": 0, "kid": 0, "log": "", "placed": false, "top_ms": 0, "max_y": 0.0, "mantles0": 0, "climbs0": 0}


func _net_tick(_dt: float) -> void:
	if _n.has("done"):
		return
	m.lava_y = -20.0
	m.round_left = 999.0   # (the lab ends itself; a release run on a loaded PC saw the round end at 25 s)
	if m.game.players_by_peer.has(1):
		m._lab_safe[1] = true
		var host = m.game.players_by_peer[1]
		if host.global_position.distance_to(m.BENCH) > 6.0:
			m._to_bench(host)
	if int(_n.kid) == 0:
		var path := ProjectSettings.globalize_path("user://lab_lavapk%s.log" % Net.Wallet.lab_tag())
		DirAccess.remove_absolute(path)
		_n.log = path
		var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Climber", "--lab=lava_pk_client", "--fake-lag=60,10,0"])
		_n.kid = OS.create_process(OS.get_executable_path(), args)
		_n["t0_ms"] = Time.get_ticks_msec()
	var p = null
	if int(_n.pid) == 0:
		for pid in m.game.players_by_peer:
			if int(pid) != 1:
				_n.pid = int(pid)
	else:
		p = m.game.players_by_peer.get(int(_n.pid))
	var f: Array = []
	if p != null:
		m._lab_safe[int(_n.pid)] = true
		p.parkour = true
		p.eliminated = false   # (a mid-round joiner sits the round out: not this one)
		var inp: Dictionary = m.game.inputs.get(int(_n.pid), {})
		var mv: Vector2 = inp.get("m", Vector2.ZERO)
		if not _n.placed:
			# park it on the course; the client starts walking when it's there (it holds still till then)
			m.respawn(p, rig + NET_START)
			_n.placed = true
			_n.mantles0 = int(p.pk_stats.mantles)
			_n.climbs0 = int(p.pk_stats.climbs)
			_n["place_ms"] = Time.get_ticks_msec()
		elif mv.length() > 0.5 and not _n.has("dir"):
			_n["dir"] = mv
		_n.max_y = maxf(float(_n.max_y), p.global_position.y)
		if OS.has_environment("LAVA_DEBUG") and Engine.get_physics_frames() % 20 == 0:
			var q: Vector3 = p.global_position - rig
			print("pknet pos(%.2f,%.2f,%.2f) v%s in%s pk%s mant%s clb%s kn%.1f fr%s el%s toast%s lay%d" % [q.x, q.y, q.z, str(p.linear_velocity), str(inp), p.parkour, not p._mantle.is_empty(), p.climbing != null, p.knocked, p.frozen, p.eliminated, m.toast.has(int(_n.pid)), p.collision_layer])
		var feet: float = p.global_position.y - 0.85
		if feet > 4.3 and p._ground() != null and p.linear_velocity.length() < 0.3:
			if int(_n.top_ms) == 0:
				_n.top_ms = Time.get_ticks_msec()
		else:
			_n.top_ms = 0
	var now := Time.get_ticks_msec()
	var settled: bool = int(_n.top_ms) > 0 and now - int(_n.top_ms) > 2500
	if settled or now - int(_n.get("t0_ms", now)) > 100000:
		if int(_n.kid) > 0:
			OS.kill(int(_n.kid))
		var cl := ""
		var fa := FileAccess.open(str(_n.log), FileAccess.READ)
		if fa != null:
			cl = fa.get_as_text()
		var last := ""
		for line in cl.split("\n"):
			if line.begins_with("PKC "):
				last = line
		var res := {}
		if p != null:
			res["server_pos"] = [snappedf(p.global_position.x - rig.x, 0.01), snappedf(p.global_position.y, 0.01), snappedf(p.global_position.z - rig.z, 0.01)]
			res["mantles"] = int(p.pk_stats.mantles) - int(_n.mantles0)
			res["climbs"] = int(p.pk_stats.climbs) - int(_n.climbs0)
		res["dir"] = str(_n.get("dir", "-"))
		if not settled:
			f.append("the client never ended up standing on the rope tower (max y %.2f)" % float(_n.max_y))
		if last == "":
			f.append("no client position log")
		else:
			# PKC x y z max_step big_steps frames
			var a := last.split(" ")
			var cp := Vector3(float(a[1]), float(a[2]), float(a[3]))
			res["client_pos"] = [snappedf(cp.x - rig.x, 0.01), snappedf(cp.y, 0.01), snappedf(cp.z - rig.z, 0.01)]
			res["client_max_step_m"] = snappedf(float(a[4]), 0.01)
			res["client_big_steps"] = int(a[5])
			res["client_frames"] = int(a[6])
			if p != null:
				var off := cp.distance_to(p.global_position)
				res["client_off_m"] = snappedf(off, 0.01)
				if off > 0.25:
					f.append("the client draws itself %.2f m from where the server has it" % off)
			if float(a[4]) > 0.6:
				f.append("the client's own body snapped %.2f m in one frame" % float(a[4]))
		if p != null and int(res.get("climbs", 0)) < 1:
			f.append("never grabbed the rope")
		if p != null and int(res.get("mantles", 0)) < 1:
			f.append("never mantled")
		if cl.count("SCRIPT ERROR") > 0:
			f.append("client script errors")
		res["wall_s"] = snappedf((now - int(_n.get("t0_ms", now))) / 1000.0, 0.1)
		m.lab_m = res
		if not f.is_empty():
			m.lab_m["FAIL"] = "; ".join(PackedStringArray(f))
		_n["done"] = true
		m.lab_report()


## lava_pk_net: the round ended before the lab did (game.gd server_tick sees the phase leave "play"): report it
## as a FAIL with what we have, and stop the --join client (it used to be left running, knocking on the port).
func round_ended(phase: String) -> void:
	if Net.lab != "lava_pk_net" or _n.has("done"):
		return
	_n["done"] = true
	if int(_n.kid) > 0:
		OS.kill(int(_n.kid))
	m.lab_m = {"FAIL": "the round ended (phase %s) %.1f s in, before the client finished" % [phase, (Time.get_ticks_msec() - int(_n.get("t0_ms", Time.get_ticks_msec()))) / 1000.0],
		"max_y": snappedf(float(_n.max_y), 0.01), "placed": bool(_n.placed)}
	m.lab_report()


# client side (--lab=lava_pk_client): walk -z (camera yaw 0: stick up = -z) once the server has parked us on
# the course, jump at the rope, climb with sprint held, stop on the tower top. Log where we draw ourselves.
var _c := {"t": 0.0, "go": false, "jumped": false, "prev": Vector3.INF, "max_step": 0.0, "big": 0, "frames": 0, "log_t": 0.0, "stop": false, "top_t": 0.0}


func client(dt: float) -> void:
	# (no server for 5 s, or 150 s gone: quit, so a client the host left behind never lingers)
	_c["life"] = float(_c.get("life", 0.0)) + dt
	var mp: MultiplayerPeer = m.multiplayer.multiplayer_peer
	var up: bool = mp != null and mp.get_connection_status() == MultiplayerPeer.CONNECTION_CONNECTED
	_c["lost"] = 0.0 if up else float(_c.get("lost", 0.0)) + dt
	if float(_c.lost) > 5.0 or float(_c.life) > 150.0:
		m.get_tree().quit()
		return
	if m.game == null or not m.game.players_by_peer.has(Net.my_id()):
		return
	var me = m.game.players_by_peer[Net.my_id()]
	var at: Vector3 = Interp.drawn_pos(me)
	_c.t = float(_c.t) + dt
	if not _c.go:
		# parked on the course (the server moves us there): start
		if at.distance_to(rig + NET_START) < 0.6 and absf(me.linear_velocity.y) < 0.1:
			_c.go = true
			_c.prev = at
		return
	if _c.prev != Vector3.INF:
		var step: float = at.distance_to(_c.prev)
		_c.max_step = maxf(float(_c.max_step), step)
		if step > 0.4:
			_c.big = int(_c.big) + 1
	_c.prev = at
	_c.frames = int(_c.frames) + 1
	var rope_z: float = rig.z + NET_ROPE.z
	if not _c.stop:
		Input.action_press("move_up")
		if at.z < rope_z + 2.3:
			Input.action_press("sprint")
		if not _c.jumped and at.z < rope_z + 1.5:
			_c.jumped = true
			_c["jt"] = _c.t
			Input.action_press("jump")
		if _c.jumped and _c.t > float(_c.jt) + 0.5:
			Input.action_release("jump")
		if at.y - 0.85 > 4.3:
			_c.top_t = float(_c.top_t) + dt
			_c.stop = true
			if true:
				Input.action_release("move_up")
				Input.action_release("sprint")
				Input.action_release("jump")
	_c.log_t = float(_c.log_t) + dt
	if float(_c.log_t) > 0.25:
		_c.log_t = 0.0
		print("PKC %.3f %.3f %.3f %.3f %d %d" % [at.x, at.y, at.z, float(_c.max_step), int(_c.big), int(_c.frames)])
