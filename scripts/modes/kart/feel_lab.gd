extends RefCounted
## Handling lab (./lab.sh kart_feel): the host's kart on a flat test field built off to the side of the track
## (lab only), driven by scripted stick/button input through the normal human path. It measures what the
## driving feels like, in numbers:
##   accel_t90 / accel_t95   seconds from a standstill to 90 / 95 % of top speed (full gas)
##   top                     top speed on the road (m/s)
##   turn_r_top / turn_r_half   turn radius at full speed / half speed, full lock, no drift (m)
##   turn_resp               seconds from full lock to 63 % of the steady yaw rate (server, no network)
##   tier_t                  seconds of drifting (stick held into the drift) to each mini-turbo tier
##   boost_gain / boost_len  peak speed over top and how long it stays over top, per tier
##   wall30 / wall60         fraction of speed kept 0.5 s after hitting a wall at 30 / 60 degrees
##   curb_tilt / curb_vy     worst tilt (deg) and vertical speed (m/s) driving over a row of curbs at speed
##   land_bounce / land_kept   bounces after a ramp jump, speed kept 0.3 s after landing
##   bump_tilt               worst tilt when a second kart rams the host side-on
##   flips                   ticks spent tilted past 70 degrees anywhere (should be 0)
##   rocket                  gas floored with 0.7 s of the countdown left gave a rocket start
## Pass (passed()): the arcade targets in DESIGN.md (Cul-de-sac Cup, Handling).

const Build = preload("res://scripts/build.gd")
const F := Vector3(1500, 0, 0)    # the field's centre (floor top at y = 0)
const WALL_X := 1560.0            # a long wall along z at this x (faces -X)

var m
var me: Dictionary
var other = null                  # a second kart (bump test)
var t := 0.0                      # time in the current phase
var phase := -1
var out := {}
var tmp := {}
var max_tilt := 0.0
var flips := 0
var built := false

const PHASES := ["accel", "turn_top", "turn_half", "drift1", "drift2", "drift3", "wall30", "wall60", "curb", "ramp", "bump", "done"]


func _init(mode) -> void:
	m = mode


func build_field() -> void:
	if built:
		return
	built = true
	Build.box(m, Vector3(400, 1, 400), F + Vector3(0, -0.5, 0), Color(0.3, 0.3, 0.32))
	Build.box(m, Vector3(1, 3, 300), Vector3(WALL_X, 1.5, 0), Color(0.8, 0.8, 0.8))
	# a row of curbs (15 cm) across lane x = 1440, z = -40..-50
	for k in 6:
		Build.box(m, Vector3(8, 0.15, 0.35), Vector3(1440, 0.075, -40.0 - k * 2.2), Color(0.9, 0.9, 0.9))
	# a ramp (lane x = 1420): 6 m long, 1.4 m rise, up toward -Z
	Build.ramp(m, 5.0, 6.0, 1.4, Vector3(1420, 0.6, -40), 0.0, Color(0.7, 0.6, 0.4))
	Build.box(m, Vector3(5, 1.3, 0.6), Vector3(1420, 0.65, -43.0), Color(0.5, 0.4, 0.3))


func _place(r: Dictionary, pos: Vector3, yaw: float, speed := 0.0) -> void:
	var v = r.kart
	m.reset_prop(v, pos)
	var b := Basis(Vector3.UP, yaw)
	v.global_transform = Transform3D(b, pos)
	v.linear_velocity = -b.z * speed
	v.angular_velocity = Vector3.ZERO
	r.drift = false
	r.charge = 0.0
	r.drift_lvl = 0
	v.boost_t = 0.0
	if r.has("c"):
		r.c.merge({"boost_t": 0.0, "drift": false, "charge": 0.0, "lvl": 0, "steer": 0.0, "wall_t": 0.0, "spin_t": 0.0, "wob": 0.0}, true)


func _ctl(steer: float, gas: float, drift := false) -> void:
	m.game.inputs[1] = {"m": Vector2.ZERO, "r": Vector2(steer, -gas), "a": Vector3(0, 0, -1), "b": 16 if drift else 0}


func _next() -> void:
	phase += 1
	t = 0.0
	tmp = {}


func _yaw_rate(v) -> float:
	return v.angular_velocity.y


func _hspeed(v) -> float:
	return Vector2(v.linear_velocity.x, v.linear_velocity.z).length()


## Called every server tick while racing. Returns the result dict when finished, else null.
func tick(dt: float):
	if m.state != "race":
		return null
	me = m.by_pid.get(1)
	if me == null:
		return null
	me["lab_road"] = true
	me.stuck_t = 0.0
	if other == null:
		for r in m.racers:
			if r.cpu:
				other = r
				r["lab_road"] = true
				r["lab_hold"] = true
	if other != null:
		other.stuck_t = 0.0
	build_field()
	var v = me.kart
	var tilt := rad_to_deg(v.global_basis.y.angle_to(Vector3.UP))
	if phase >= 0:
		max_tilt = maxf(max_tilt, tilt)
		if tilt > 70.0:
			flips += 1
	t += dt
	if phase < 0:
		_next()
		_place(me, F + Vector3(-100, 0.6, 150), 0.0)
		if other != null:
			_place(other, F + Vector3(-150, 0.6, 150), 0.0)
		return null
	var name: String = PHASES[phase]
	var spd := _hspeed(v)
	match name:
		"accel":
			_ctl(0.0, 1.0 if t > 0.25 else 0.0)
			if t > 0.25:   # (settled on the floor first)
				var t0: float = tmp.get("t0", t - dt)
				tmp["t0"] = t0
				var s: Array = tmp.get("s", [])
				s.append([t - t0, spd])
				tmp["s"] = s
			if t > 6.0:
				var s: Array = tmp.s
				var top := 0.0
				for e in s:
					top = maxf(top, e[1])
				out["top"] = snappedf(top, 0.01)
				for e in s:
					if not out.has("accel_t90") and e[1] >= top * 0.9:
						out["accel_t90"] = snappedf(e[0], 0.01)
					if not out.has("accel_t95") and e[1] >= top * 0.95:
						out["accel_t95"] = snappedf(e[0], 0.01)
				_next()
		"turn_top", "turn_half":
			var gas := 1.0 if name == "turn_top" else 0.5
			if t < 0.05:
				_place(me, F + Vector3(-60, 0.6, 60), 0.0, float(out.get("top", 10.0)) * (1.0 if gas > 0.9 else 0.5))
			if t < 2.0:
				_ctl(0.0, gas)
				tmp["v0"] = spd
			else:
				_ctl(1.0, gas)
				var tt := t - 2.0
				var w := absf(_yaw_rate(v))
				var ws: Array = tmp.get("w", [])
				ws.append([tt, w, spd])
				tmp["w"] = ws
				if tt > 3.0:
					var n := 0
					var wsum := 0.0
					var vsum := 0.0
					for e in ws:
						if e[0] > 2.0:
							wsum += e[1]
							vsum += e[2]
							n += 1
					var wss := wsum / maxf(n, 1)
					var vss := vsum / maxf(n, 1)
					out["turn_r_" + name.substr(5)] = snappedf(vss / maxf(wss, 0.01), 0.1)
					out["turn_v_" + name.substr(5)] = snappedf(vss, 0.1)
					if name == "turn_top":
						for e in ws:
							if e[1] >= 0.63 * wss:
								out["turn_resp"] = snappedf(e[0], 0.017)
								break
					_next()
		"drift1", "drift2", "drift3":
			var k := int(name.substr(5))
			if t < 0.05:
				_place(me, F + Vector3(-150 + k * 30, 0.6, 140), 0.0, float(out.get("top", 10.0)))
			var hold: float = [0.0, 0.9, 1.7, 2.8][k]
			if out.has("tier_t") and (out.tier_t as Array).size() >= 3:
				var tt: Array = out.tier_t
				hold = float(tt[k - 1]) + 0.25
			if t < 1.0:
				_ctl(0.0, 1.0)
			elif t < 1.0 + hold:
				_ctl(1.0, 1.0, true)
				var lv := int(me.get("drift_lvl", 0))
				var tiers: Array = tmp.get("tiers", [])
				if lv > tiers.size():
					tiers.append(snappedf(t - 1.0, 0.02))
				tmp["tiers"] = tiers
				tmp["lvl"] = lv
			else:
				_ctl(0.0, 1.0)
				var after: float = t - 1.0 - hold
				tmp["peak"] = maxf(float(tmp.get("peak", 0.0)), spd)
				var top: float = out.get("top", 10.0)
				if spd > top * 1.03:
					tmp["over"] = float(tmp.get("over", 0.0)) + dt
				if after > 3.0:
					if k == 3:
						out["tier_t"] = tmp.get("tiers", [])
					var bl: Array = out.get("boost_len", [])
					var bg: Array = out.get("boost_gain", [])
					var lvl: Array = out.get("tier_hit", [])
					bl.append(snappedf(float(tmp.get("over", 0.0)), 0.02))
					bg.append(snappedf(float(tmp.peak) - top, 0.1))
					lvl.append(int(tmp.get("lvl", 0)))
					out["boost_len"] = bl
					out["boost_gain"] = bg
					out["tier_hit"] = lvl
					_next()
		"wall30", "wall60":
			var ang := deg_to_rad(30.0 if name == "wall30" else 60.0)
			var top: float = out.get("top", 10.0)
			if t < 0.05:
				# heading: mostly -Z, turned toward +X by `ang` (0 = along the wall)
				var hd := Vector3(sin(ang), 0, -cos(ang))
				var back := hd * top * 1.0
				var start := Vector3(WALL_X - 1.5, 0.6, -60 if name == "wall30" else 60) - back
				_place(me, start, atan2(-hd.x, -hd.z), top)
			_ctl(0.0, 1.0)
			var hit: bool = v.global_position.x > WALL_X - 2.2
			if t > 0.1 and t < 0.3:
				tmp["v0"] = spd
			elif hit and not tmp.has("hit_t"):
				tmp["hit_t"] = t
			if tmp.has("hit_t") and not tmp.has("done"):
				tmp["vmin"] = minf(float(tmp.get("vmin", 99.0)), spd)
			if tmp.has("hit_t") and t - float(tmp.hit_t) >= 0.5 and not tmp.has("done"):
				tmp["done"] = true
				out[name] = snappedf(spd / maxf(float(tmp.v0), 0.1), 0.01)
				out[name + "_min"] = snappedf(float(tmp.vmin) / maxf(float(tmp.v0), 0.1), 0.01)
				out[name + "_stopped"] = float(tmp.vmin) < 2.0
			if t > 4.0:
				if not out.has(name):
					out[name] = -1.0
				_next()
		"curb":
			var top: float = out.get("top", 10.0)
			if t < 0.05:
				_place(me, Vector3(1440, 0.6, -20), 0.0, top)
				tmp["vy"] = 0.0
				tmp["tilt"] = 0.0
			_ctl(0.0, 1.0)
			if v.global_position.z < -36.0 and v.global_position.z > -56.0:
				tmp["vy"] = maxf(float(tmp.vy), absf(v.linear_velocity.y))
				tmp["tilt"] = maxf(float(tmp.tilt), tilt)
				tmp["vmin"] = minf(float(tmp.get("vmin", 99.0)), spd)
			if t > 3.0:
				out["curb_vy"] = snappedf(float(tmp.vy), 0.01)
				out["curb_tilt"] = snappedf(float(tmp.tilt), 0.1)
				out["curb_kept"] = snappedf(float(tmp.get("vmin", 0.0)) / top, 0.01)
				_next()
		"ramp":
			var top: float = out.get("top", 10.0)
			if t < 0.05:
				_place(me, Vector3(1420, 0.6, -20), 0.0, top)
				tmp["air"] = false
			_ctl(0.0, 1.0)
			var gnd: bool = m.kart_grounded(v)
			if not gnd and v.global_position.z < -40.0:
				tmp["air"] = true
				tmp["air_t"] = float(tmp.get("air_t", 0.0)) + dt
				tmp["v_air"] = spd
			if tmp.air and gnd and not tmp.has("land_t"):
				tmp["land_t"] = t
			if tmp.has("land_t"):
				var lt := t - float(tmp.land_t)
				# bounces: going up again after touching down
				if v.linear_velocity.y > 1.0 and not tmp.get("up", false):
					tmp["up"] = true
					tmp["bounces"] = int(tmp.get("bounces", 0)) + 1
				elif v.linear_velocity.y < 0.0:
					tmp["up"] = false
				tmp["ltilt"] = maxf(float(tmp.get("ltilt", 0.0)), tilt)
				if lt >= 0.3 and not tmp.has("kept"):
					tmp["kept"] = spd / maxf(float(tmp.get("v_air", top)), 0.1)
			if t > 4.0:
				out["air_t"] = snappedf(float(tmp.get("air_t", 0.0)), 0.02)
				out["land_bounce"] = int(tmp.get("bounces", 0))
				out["land_kept"] = snappedf(float(tmp.get("kept", -1.0)), 0.01)
				out["land_tilt"] = snappedf(float(tmp.get("ltilt", 0.0)), 0.1)
				_next()
		"bump":
			var top: float = out.get("top", 10.0)
			if other == null:
				_next()
				return null
			if t < 0.05:
				_place(me, F + Vector3(-80, 0.6, 0), 0.0, top * 0.8)
				_place(other, F + Vector3(-86, 0.6, -1), -deg_to_rad(40.0), top)
				tmp["tilt"] = 0.0
			_ctl(0.0, 1.0)
			other["lab_ctl"] = [0.0, 1.0]
			if t > 0.2:
				tmp["tilt"] = maxf(float(tmp.tilt), tilt)
				tmp["tilt_o"] = maxf(float(tmp.get("tilt_o", 0.0)), rad_to_deg(other.kart.global_basis.y.angle_to(Vector3.UP)))
				var d: float = other.kart.global_position.distance_to(v.global_position)
				tmp["dmin"] = minf(float(tmp.get("dmin", 99.0)), d)
			if t > 2.5:
				out["bump_tilt"] = snappedf(maxf(float(tmp.tilt), float(tmp.get("tilt_o", 0.0))), 0.1)
				out["bump_dmin"] = snappedf(float(tmp.get("dmin", 99.0)), 0.01)
				out["bump_kept"] = snappedf(spd / (top * 0.8), 0.01)
				other.erase("lab_ctl")
				_next()
		"done":
			out["max_tilt"] = snappedf(max_tilt, 0.1)
			out["flips"] = flips
			return out
	return null


func passed(o: Dictionary) -> bool:
	var tiers: Array = o.get("tier_hit", [])
	var gains: Array = o.get("boost_gain", [0, 0, 0])
	var lens: Array = o.get("boost_len", [0, 0, 0])
	var checks := {
		"accel": float(o.get("accel_t90", 0)) > 0.9 and float(o.get("accel_t90", 9)) < 2.0,
		"turn": float(o.get("turn_r_top", 0)) > 7.0 and float(o.get("turn_r_top", 99)) < 13.0 and float(o.get("turn_resp", 9)) <= 0.15,
		"tiers": tiers == [1, 2, 3] and float(gains[0]) > 2.5 and float(lens[2]) > float(lens[0]),
		"walls": float(o.get("wall30_min", 0)) > 0.8 and float(o.get("wall60_min", 0)) > 0.4 and not o.get("wall60_stopped", true),
		"curbs": float(o.get("curb_kept", 0)) > 0.9 and float(o.get("curb_vy", 9)) < 1.5,
		"landing": int(o.get("land_bounce", 9)) == 0 and float(o.get("land_kept", 0)) > 0.9,
		"upright": int(o.get("flips", 9)) == 0 and float(o.get("bump_tilt", 99)) < 20.0,
		"rocket": bool(o.get("rocket", false)),
	}
	var bad: Array = []
	for k in checks:
		if not checks[k]:
			bad.append(k)
	o["failed"] = bad
	return bad.is_empty()
