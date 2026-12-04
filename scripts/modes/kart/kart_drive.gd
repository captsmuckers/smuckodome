extends RefCounted
## Arcade kart handling for the Cul-de-sac Cup (mechanics modelled on the big kart racers; everything else is
## ours). The kart is still a RigidBody3D (vehicle.gd) so props, pies and items push it, but every tick this
## sets its velocity and spin outright:
##   - Raycast suspension: four probes hold the chassis RIDE_H over the ground with a critically damped
##     spring; the collider is one smooth box that floats 35 cm up, so curbs and seams slide underneath.
##   - It always lines up with the ground under it (or, in the air, the ground it will land on): no flips.
##   - Speed: fast pull to top speed (90 % in ~1.3 s), brakes, coasting, reverse; boosts push past top.
##   - Steering sets the yaw rate directly (sharp at mid speed, calmer at top: speed-sensitive), and grip
##     turns the velocity toward the nose without bleeding speed.
##   - Hop + drift with mini-turbo tiers (blue, orange, purple) and a boost on release.
##   - Walls: a glancing hit slides you along and turns your nose with the wall; only head-on hits bounce.
## The same code runs on the server (authoritative) and on a driver's own client (prediction, kart_race.gd).
## Pure function of (body, state, input): no mode globals, so both sides compute the same thing.

const RIDE_H := 0.42           # body origin over the ground (the kart model's wheels touch down here)
const PROBES := [Vector2(-0.45, -0.62), Vector2(0.45, -0.62), Vector2(-0.45, 0.62), Vector2(0.45, 0.62)]
const SPRING := 300.0          # suspension (1/s^2); damping is critical
const DAMP := 34.0
const GRAV_SCALE := 1.7        # snappy arcade gravity: short hops and jumps that come down cleanly
const ACCEL := 1.25            # accel = ACCEL * top * (1 - v / (1.25 * top)) per second: 90 % of top in ~1.3 s
const BRAKE := 24.0            # m/s^2
const COAST := 4.0
const REVERSE := 6.0           # m/s
const OVER_DECAY := 7.0        # m/s^2 back down to top after a boost (smooth, not a wall)
const GRASS_DECAY := 12.0      # rolling onto the grass: slow quickly but not dead
const BOOST_ACCEL := 45.0
const GRIP := 13.0             # 1/s: lateral slide removed (grip on); ~5 degrees of slip in a full-lock turn
const DRIFT_GRIP := 4.2        # ~25 degrees of slip angle while drifting
const KEEP := 0.92             # share of the lateral speed grip hands to forward speed (turns don't scrub)
const TURN_LOW := 2.5          # yaw rad/s at full lock, around 5 m/s...
const TURN_TOP := 1.45         # ...and at top speed (turn radius ~10 m at 14.5 m/s)
const STEER_RATE := 9.0        # stick -> steering (full lock in 0.11 s from a key)
const AIR_TURN := 1.3
const HOP_V := 2.4             # the drift hop: ~0.28 s off the ground
const DRIFT_MIN_V := 7.0
const DRIFT_TIER := [0.75, 1.6, 2.6]   # charge for blue, orange, purple (charge: 1.25/s steering into it, 0.9 neutral, 0.6 out)
const DRIFT_BOOST := [0.0, 0.55, 1.0, 1.6]   # seconds of boost per tier
const BOOST_POW := 1.3         # mini-turbo / pad / start: top speed x this while boosting
const WALL_GLANCE := 0.92      # sin(angle) below this slides along the wall (67 degrees); above = bounce


static func new_state(top: float) -> Dictionary:
	return {"steer": 0.0, "drift": false, "dir": 0.0, "charge": 0.0, "lvl": 0, "hop_t": 0.0, "hop_win": 0.0,
		"boost_t": 0.0, "boost_pow": BOOST_POW, "gnd": false, "air_t": 0.0, "spin_t": 0.0, "top": top, "base_top": top,
		"accel_k": 1.0, "grip_k": 1.0, "steer_k": 1.0, "locked": false, "events": [], "wall_cd": 0.0, "yaw_w": 0.0,
		"slip": 0.0, "bog_t": 0.0, "wob": 0.0, "wall_t": 0.0, "wall_dir": Vector3.FORWARD, "wall_n": Vector3.BACK}


## The kart's physics body for this handling: one smooth chassis box (no wheel spheres to snag on curbs),
## frictionless (the code does the grip), no bounce, arcade gravity.
static func fit_body(v: RigidBody3D) -> void:
	for ch in v.get_children():
		if ch is CollisionShape3D:
			v.remove_child(ch)
			ch.queue_free()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(1.1, 0.3, 1.8)
	cs.shape = bs
	cs.position = Vector3(0, 0.08, 0)   # bottom 0.07 under the origin: 35 cm of clearance at RIDE_H, so curbs,
	# kerbs and the trampoline's rim (anything lower) go under it and the suspension probes climb them
	v.add_child(cs)
	var pm := PhysicsMaterial.new()
	pm.friction = 0.0
	pm.bounce = 0.0
	v.physics_material_override = pm
	v.gravity_scale = GRAV_SCALE
	v.linear_damp = 0.0
	v.angular_damp = 0.0
	v.can_sleep = false
	v.continuous_cd = true


static func _ray(space: PhysicsDirectSpaceState3D, from: Vector3, to: Vector3, excl: Array) -> Dictionary:
	# Only the world (static bodies) holds a kart up: driving over a gnome or a trash can doesn't lift it.
	var ex := excl.duplicate()
	for i in 3:
		var q := PhysicsRayQueryParameters3D.create(from, to, 1, ex)
		var hit := space.intersect_ray(q)
		if hit.is_empty() or hit.collider is StaticBody3D:
			return hit
		ex.append(hit.rid)
	return {}


static func probe(v: RigidBody3D, excl: Array) -> Dictionary:
	var space := v.get_world_3d().direct_space_state
	var xf := v.global_transform
	var up := xf.basis.y
	var hits := 0
	var nsum := Vector3.ZERO
	var dsum := 0.0
	for o: Vector2 in PROBES:
		var from := xf * Vector3(o.x, 0.35, o.y)
		var hit := _ray(space, from, from - up * (0.35 + RIDE_H + 0.55), excl)
		if hit.is_empty():
			continue
		hits += 1
		nsum += hit.normal
		dsum += (from - (hit.position as Vector3)).dot(up) - 0.35
	if hits == 0:
		return {"hits": 0, "n": Vector3.UP, "d": 99.0}
	return {"hits": hits, "n": (nsum / hits).normalized(), "d": dsum / hits}


static func ev(c: Dictionary, name: String, k := 1.0) -> void:
	(c.events as Array).append([name, k])


static func drift_level(charge: float) -> int:
	var lvl := 0
	for k in DRIFT_TIER.size():
		if charge >= DRIFT_TIER[k]:
			lvl = k + 1
	return lvl


## One physics tick. inp: steer (-1 left .. 1 right), thr (-1 .. 1), drift (held), drift_p (pressed this tick).
## excl: RIDs the probes skip (other karts). Writes the body's velocity and spin; events go in c.events.
static func step(v: RigidBody3D, c: Dictionary, inp: Dictionary, dt: float, excl: Array) -> void:
	var g := float(ProjectSettings.get_setting("physics/3d/default_gravity", 9.8))
	var xf := v.global_transform
	var b := xf.basis
	var up := b.y
	var vel := v.linear_velocity
	var pr := probe(v, excl)
	c.hop_t = maxf(0.0, float(c.hop_t) - dt)
	c.hop_win = maxf(0.0, float(c.hop_win) - dt)
	c.wall_cd = maxf(0.0, float(c.wall_cd) - dt)
	c.bog_t = maxf(0.0, float(c.bog_t) - dt)
	var was_gnd: bool = c.gnd
	var reach := RIDE_H + (0.35 if was_gnd else 0.12)   # (stick over crests once down; land only when close)
	var gnd: bool = int(pr.hits) >= 2 and float(pr.d) < reach and not (float(c.hop_t) > 0.0 and vel.dot(up) > 0.0)
	var n: Vector3 = pr.n if gnd else Vector3.UP
	var steer_in := clampf(float(inp.get("steer", 0.0)), -1.0, 1.0) * float(c.steer_k)
	var thr := clampf(float(inp.get("thr", 0.0)), -1.0, 1.0)
	var drift_held: bool = inp.get("drift", false)
	var drift_p: bool = inp.get("drift_p", false)
	if c.locked:
		steer_in = 0.0
		thr = 0.0
		drift_held = false
		drift_p = false
	var spinning := float(c.spin_t) > 0.0
	if spinning:
		c.spin_t = maxf(0.0, float(c.spin_t) - dt)
		steer_in = 0.0
		thr = 0.0
		drift_held = false
		drift_p = false
	c.steer = move_toward(float(c.steer), steer_in, STEER_RATE * dt)
	var steer: float = c.steer

	# --- landing
	if gnd and not was_gnd:
		var vn0 := vel.dot(n)
		ev(c, "land", clampf(-vn0 / 8.0, 0.0, 1.0))
		if vn0 < 0.0:
			vel -= n * vn0   # land flat: no bounce, keep all the speed along the ground
		if float(c.air_t) > 0.0 and drift_held:
			c.hop_win = 0.25
	c.gnd = gnd
	c.air_t = 0.0 if gnd else float(c.air_t) + dt

	# --- frame along the ground
	var fwd := -b.z
	fwd = (fwd - n * fwd.dot(n)).normalized()
	var right := fwd.cross(n)
	var vf := vel.dot(fwd)
	var vr := vel.dot(right)
	var vn := vel.dot(n)
	var spd := absf(vf)
	var top: float = c.top
	var boosting := float(c.boost_t) > 0.0
	if boosting:
		top = maxf(top, float(c.base_top) * float(c.boost_pow))
		c.boost_t = maxf(0.0, float(c.boost_t) - dt)

	# --- hop and drift
	if not c.drift:
		if drift_p and gnd:
			vn = HOP_V
			c.hop_t = 0.3
			c.hop_win = 0.3
			ev(c, "hop")
		if drift_held and float(c.hop_win) > 0.0 and absf(steer_in) > 0.3 and spd > DRIFT_MIN_V and vf > 0.0:
			c.drift = true
			c.dir = signf(steer_in)
			c.charge = 0.0
			c.lvl = 0
			ev(c, "drift")
	elif not drift_held or spd < 5.0 or spinning or vf < 0.0:
		var lvl := drift_level(float(c.charge))
		c.drift = false
		c.charge = 0.0
		c.lvl = 0
		if lvl > 0 and not spinning:
			c.boost_t = maxf(float(c.boost_t), DRIFT_BOOST[lvl])
			c.boost_pow = BOOST_POW
			ev(c, "boost", lvl)
		else:
			ev(c, "drift_end")

	# --- yaw rate
	var w := 0.0
	var sgn := 1.0 if vf >= -0.5 else -1.0
	var sf := clampf((spd - 5.0) / maxf(float(c.base_top) - 5.0, 1.0), 0.0, 1.0)
	if spinning:
		w = 9.0
	elif c.drift:
		var into := clampf(steer * float(c.dir), -1.0, 1.0)
		w = -float(c.dir) * lerpf(0.55, 2.55, (into + 1.0) * 0.5) * clampf(spd / 7.0, 0.6, 1.0)
		if gnd:
			c.charge = float(c.charge) + dt * lerpf(0.6, 1.25, (into + 1.0) * 0.5)
			var lvl := drift_level(float(c.charge))
			if lvl > int(c.lvl):
				c.lvl = lvl
				ev(c, "tier", lvl)
	elif gnd:
		w = -steer * lerpf(TURN_LOW, TURN_TOP, sf) * clampf(spd / 3.0, 0.0, 1.0) * sgn
	else:
		w = -steer * AIR_TURN

	if absf(float(c.get("wob", 0.0))) > 0.05:   # a fishtail (lemonade)
		w += float(c.wob)
		c.wob = float(c.wob) * exp(-5.0 * dt)

	# --- speed along the nose
	if gnd:
		if boosting:
			vf = move_toward(vf, top, BOOST_ACCEL * dt) if vf < top else vf
		if thr > 0.05:
			var tgt := top * thr
			if vf < tgt:
				var a := ACCEL * top * clampf(1.0 - vf / (1.25 * top), 0.12, 1.0) * float(c.accel_k)
				if float(c.bog_t) > 0.0:
					a *= 0.35
				vf = minf(vf + a * dt, tgt)
			else:
				vf = move_toward(vf, tgt, (GRASS_DECAY if top < float(c.base_top) * 0.9 else OVER_DECAY) * dt)   # (on the grass / after a boost)
		elif thr < -0.05:
			if vf > 0.5:
				vf = move_toward(vf, 0.0, BRAKE * dt)
			else:
				vf = move_toward(vf, -REVERSE * -thr, 12.0 * dt)
		elif not boosting:
			vf = move_toward(vf, 0.0, (COAST if not spinning else 9.0) * dt)
		# grip: the sideways slide dies away, and most of it carries on as forward speed
		var k := (DRIFT_GRIP if c.drift else GRIP) * float(c.grip_k)
		var vr2 := vr * exp(-k * dt)
		var gained := (vr * vr - vr2 * vr2) * (1.0 if c.drift else KEEP)
		if vf >= 0.0:
			vf = sqrt(vf * vf + gained) if not spinning else vf
		vr = vr2
		if c.drift:
			vf = maxf(0.0, vf - 1.0 * dt)   # a drift scrubs a little
		# suspension: critically damped, gravity cancelled while it carries the kart
		if float(c.hop_t) <= 0.0 or vn <= 0.0:
			var err := RIDE_H - float(pr.d)
			var acc := clampf(SPRING * err - DAMP * vn, -30.0, 220.0)
			vn += acc * dt
		vel = fwd * vf + right * vr + n * vn
		vel += Vector3.UP * g * GRAV_SCALE * dt
	c.slip = vr

	# --- walls: glance off instead of stopping dead
	var tf := Vector3(fwd.x, 0, fwd.z).normalized()
	var wall := _wall(v, vel, dt, excl)
	if not wall.is_empty():
		var nw: Vector3 = wall.n
		var hv := Vector3(vel.x, 0, vel.z)
		var hs := hv.length()
		var into_w := -hv.dot(nw) / maxf(hs, 0.01)
		if into_w > 0.08 and hs > 1.0:
			var tang := hv - nw * hv.dot(nw)
			var td := tang.normalized() if tang.length() > 0.05 else (tf - nw * tf.dot(nw)).normalized()
			if td.dot(tf) < 0.0 and into_w >= WALL_GLANCE:
				td = -td
			var out := Vector3.ZERO
			if into_w < WALL_GLANCE:
				out = tang.normalized() * hs * (1.0 - 0.5 * into_w * into_w) + nw * 0.4
			else:   # (near head-on: bounce back off it, most of the speed gone)
				out = tang * 0.6 + nw * hs * 0.35
				c.drift = false
				c.charge = 0.0
				c.lvl = 0
			vel = Vector3(out.x, vel.y, out.z)
			c.wall_t = 0.3
			c.wall_dir = td
			c.wall_n = nw
			if float(c.wall_cd) <= 0.0:
				ev(c, "wall", clampf(into_w * hs / 12.0, 0.1, 1.0))
				c.wall_cd = 0.25
	if float(c.wall_t) > 0.0:
		# for a moment after: the nose swings round to run along the wall, and grip can't steer us back in
		c.wall_t = float(c.wall_t) - dt
		var wn: Vector3 = c.wall_n
		var ang := tf.signed_angle_to(c.wall_dir, Vector3.UP)
		if absf(ang) > 0.03 and tf.dot(wn) < 0.05 and not spinning:
			w += clampf(ang * 7.0, -5.0, 5.0)
		var iv := vel.dot(wn)
		if iv < 0.0:
			vel -= wn * iv

	# --- stay upright: line up with the ground (or the ground we're about to land on), spin about it
	var want_up := n
	if not gnd:
		var space := v.get_world_3d().direct_space_state
		var hit := _ray(space, xf.origin, xf.origin + Vector3.DOWN * 8.0, excl)
		want_up = (hit.normal as Vector3) if not hit.is_empty() and (hit.normal as Vector3).y > 0.6 else Vector3.UP
	var align := up.cross(want_up) * (16.0 if gnd else 5.0)
	c.yaw_w = w
	v.linear_velocity = vel
	v.angular_velocity = align + want_up * w


## The nearest wall the chassis will touch this tick (world statics only), or {}.
static func _wall(v: RigidBody3D, vel: Vector3, dt: float, excl: Array) -> Dictionary:
	var space := v.get_world_3d().direct_space_state
	var q := PhysicsShapeQueryParameters3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(1.2, 0.3, 1.9)
	q.shape = bs
	var xf := v.global_transform
	q.transform = Transform3D(xf.basis, xf.origin + xf.basis.y * 0.08 + Vector3(vel.x, 0, vel.z) * dt * 1.5)
	q.collision_mask = 1
	q.exclude = excl + [v.get_rid()]
	for i in 3:
		var info := space.get_rest_info(q)
		if info.is_empty():
			return {}
		var obj := instance_from_id(int(info.collider_id))
		if obj is StaticBody3D:
			var nrm: Vector3 = info.normal
			if absf(nrm.y) > 0.55:
				return {}   # floor or a ramp: the suspension's job
			return {"n": Vector3(nrm.x, 0, nrm.z).normalized()}
		q.exclude = q.exclude + [info.rid]
	return {}
