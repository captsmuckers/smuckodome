extends RefCounted
## ARTILLERY (working title): the small 2D physics (design 5.1 / 5.3). Units and projectiles read the density grid
## (terrain.gd) directly: no Jolt bodies, no colliders to rebuild after a blast. Fixed steps, plain floats, so the
## server, the clients' projectile previews and the bots' shot search all run the same integrator.
## A unit's position is its feet (x, y); its body is ~0.5 m wide and BODY_H tall.

const G := -12.0               # gravity (m/s^2)
const WALK := 1.9              # walking speed (m/s)
const STEP_UP := 0.55          # walks up steps / slopes this high
const JUMP := Vector2(3.4, 5.2)       # forward jump (x along facing)
const FLIP := Vector2(-1.4, 7.6)      # backflip (x against facing)
const BODY_H := 1.2
const CENTER_Y := 0.6          # a unit's centre above its feet (blasts measure from here)
const HIT_R := 0.55            # a launched shot hits a unit within this of its centre
const FALL_SAFE := 10.5        # landing faster than this (m/s) hurts
const FALL_DMG := 5.0          # HP per m/s over FALL_SAFE
const FALL_MAX := 45
const MAX_V := 32.0
const JET_UP := 21.0           # jump pack thrust (m/s^2) holding {jump}
const JET_SIDE := 9.0
const JET_MAX := 7.0
const DT := 1.0 / 60.0


class Unit:
	var id := 0
	var squad := 0
	var slot := 0              # index in its squad
	var name := ""
	var x := 0.0
	var y := 0.0
	var vx := 0.0
	var vy := 0.0
	var ground := true
	var facing := 1
	var hp := 100
	var alive := true
	var walking := false
	var jet := false
	var fuel := 0.0
	var flew := false          # knocked by a blast this flight (bounces on landing)
	var rest_t := 0.0          # seconds standing still on the ground
	var dmg_turn := 0          # damage taken this turn (shown as it settles)
	var drowned := false

	func center() -> Vector2:
		return Vector2(x, y + CENTER_Y)

	func at_rest() -> bool:
		return not alive or (ground and not walking and not jet)


class Shot:
	var id := 0
	var w := 0                 # weapon index (weapons.gd)
	var owner := 0             # unit id
	var x := 0.0
	var y := 0.0
	var vx := 0.0
	var vy := 0.0
	var fuse := -1.0           # seconds left; < 0 = explodes on contact
	var bounce := 0.0          # 0 = no bounce (explodes on contact)
	var wind_k := 1.0
	var age := 0.0
	var hits_units := true
	var resting := false
	var radius := 2.5


# ------------------------------------------------------------------ units

static func fits(t, x: float, y: float) -> bool:
	for yy in [0.45, 0.85, 1.2]:
		for xx in [-0.2, 0.0, 0.2]:
			if t.solid(x + xx, y + yy):
				return false
	return true


static func supported(t, x: float, y: float) -> bool:
	return t.solid(x, y - 0.08) or t.solid(x - 0.17, y - 0.08) or t.solid(x + 0.17, y - 0.08)


## The surface under (x, from_y): scans down at most `drop` m. NAN = nothing there (or we start inside rock).
static func surface_below(t, x: float, from_y: float, drop: float) -> float:
	if t.solid(x, from_y):
		return NAN
	var y := from_y
	var lo := from_y - drop
	while y > lo:
		var ny := y - 0.125
		if t.solid(x, ny):
			var a := ny
			var b := y
			for k in 5:
				var mid := (a + b) * 0.5
				if t.solid(x, mid):
					a = mid
				else:
					b = mid
			return b
		y = ny
	return NAN


## One fixed step of a unit. dir: -1 / 0 / 1 walk; thrust: the jump pack's stick (when u.jet).
## Returns the fall damage taken on landing this step (0 = none).
static func step_unit(t, u: Unit, dir: int, thrust: Vector2, dt: float) -> int:
	if not u.alive:
		return 0
	u.walking = false
	if u.jet:
		u.ground = false
	if u.ground:
		if not supported(t, u.x, u.y):
			u.ground = false
			u.vx = 0.0
			u.vy = 0.0
		elif dir != 0:
			u.facing = dir
			_walk(t, u, dir, dt)
	if u.ground:
		u.rest_t += dt
		return 0
	u.rest_t = 0.0
	return _fly(t, u, thrust, dt)


static func _walk(t, u: Unit, dir: int, dt: float) -> void:
	var nx := u.x + dir * WALK * dt
	var top := u.y + STEP_UP
	var sy := surface_below(t, nx, top, STEP_UP + 0.7)
	if is_nan(sy):
		if t.solid(nx, top):
			return   # a wall
		if fits(t, nx, u.y):   # a drop: walk off the edge
			u.x = nx
			u.ground = false
			u.vx = dir * WALK * 0.9
			u.vy = 0.0
			u.walking = true
		return
	if fits(t, nx, sy):
		u.x = nx
		u.y = sy
		u.walking = true


static func jump(u: Unit, flip: bool) -> void:
	if not u.ground or not u.alive:
		return
	var v := FLIP if flip else JUMP
	u.vx = v.x * u.facing
	u.vy = v.y
	u.ground = false
	u.flew = false
	u.y += 0.05


## Knock a unit (a blast): it flies and bounces.
static func knock(u: Unit, v: Vector2) -> void:
	if not u.alive:
		return
	u.vx += v.x
	u.vy += v.y
	u.ground = false
	u.flew = true
	u.y += 0.05


static func _fly(t, u: Unit, thrust: Vector2, dt: float) -> int:
	var ax := 0.0
	var ay := G
	if u.jet and u.fuel > 0.0:
		ax = thrust.x * JET_SIDE
		ay += maxf(thrust.y, 0.0) * JET_UP
		u.fuel = maxf(0.0, u.fuel - dt)
		if u.fuel <= 0.0:
			u.jet = false
	u.vx += ax * dt
	u.vy += ay * dt
	if u.jet:
		u.vx = clampf(u.vx, -JET_MAX, JET_MAX)
		u.vy = clampf(u.vy, -JET_MAX * 1.6, JET_MAX)
	var sp := Vector2(u.vx, u.vy).length()
	if sp > MAX_V:
		u.vx *= MAX_V / sp
		u.vy *= MAX_V / sp
	var n := maxi(1, int(ceil(Vector2(u.vx, u.vy).length() * dt / 0.1)))
	var sdt := dt / n
	var dmg := 0
	for k in n:
		var stuck := not fits(t, u.x, u.y)   # (wedged against a steep slope: a move that frees it is allowed)
		# vertical
		var ny := u.y + u.vy * sdt
		if u.vy < 0.0 and (t.solid(u.x, ny) or not fits(t, u.x, ny)):
			var impact := -u.vy
			var sy := surface_below(t, u.x, u.y + 0.45, 1.2)
			if not is_nan(sy):
				u.y = sy
			if u.jet and u.fuel > 0.0:   # (a jump pack touching down: it hovers on, no landing yet)
				u.vy = 0.0
				u.vx *= 0.8
				return dmg
			if u.flew and impact > 5.0 and absf(u.vx) + impact > 7.0:
				u.vy = impact * 0.3
				u.vx *= 0.55
				u.y += 0.03
			else:
				if impact > FALL_SAFE and not u.jet:
					dmg += mini(FALL_MAX, int(round((impact - FALL_SAFE) * FALL_DMG)))
				u.vx = 0.0
				u.vy = 0.0
				u.ground = true
				u.flew = false
				u.jet = false
				return dmg
		elif u.vy > 0.0 and not fits(t, u.x, ny) and not (stuck and not t.solid(u.x, ny + 1.25)):
			u.vy = 0.0
		else:
			u.y = ny
		# horizontal
		var nx := u.x + u.vx * sdt
		if not fits(t, nx, u.y):
			# a small lip: hop onto it when moving slowly (walking off a ledge into a bump)
			if absf(u.vx) < 4.0 and fits(t, nx, u.y + 0.3) and not u.flew:
				u.x = nx
				u.y += 0.3
			else:
				u.vx = -u.vx * 0.35
		else:
			u.x = nx
	return dmg


# ------------------------------------------------------------------ projectiles

## One fixed step. Returns "" (still flying), "hit" (explode at s.x, s.y), "fuse" (explode), "sea" (sank),
## "out" (left the world). units: alive Unit list (launched shots hit them).
static func step_shot(t, s: Shot, wind: float, sea: float, units: Array, dt: float) -> String:
	s.age += dt
	if s.fuse >= 0.0:
		s.fuse -= dt
		if s.fuse <= 0.0:
			return "fuse"
	if s.resting:
		if t.solid(s.x, s.y - 0.12):
			return ""
		s.resting = false
	s.vx += wind * s.wind_k * dt
	s.vy += G * dt
	var ln := Vector2(s.vx, s.vy).length() * dt
	var n := maxi(1, int(ceil(ln / 0.12)))
	var sdt := dt / n
	for k in n:
		var nx := s.x + s.vx * sdt
		var ny := s.y + s.vy * sdt
		if t.solid(nx, ny):
			if s.bounce <= 0.0:
				s.x = nx
				s.y = ny
				return "hit"
			var nrm: Vector2 = t.normal(nx, ny)
			var v := Vector2(s.vx, s.vy)
			var vn := v.dot(nrm)
			if vn < 0.0:
				var vt := v - nrm * vn
				v = vt * 0.75 - nrm * vn * s.bounce
			if v.length() < 1.2:
				v = Vector2.ZERO
				s.resting = true
			s.vx = v.x
			s.vy = v.y
			return ""
		if s.hits_units and s.age > 0.08:
			for u in units:
				if u.alive and Vector2(nx - u.x, ny - u.y - CENTER_Y).length() < HIT_R and (u.id != s.owner or s.age > 0.6):
					s.x = nx
					s.y = ny
					return "hit"
		s.x = nx
		s.y = ny
	if s.y < sea:
		return "sea"
	if s.x < -60.0 or s.x > t.width_m() + 60.0 or s.y > 400.0:
		return "out"
	return ""


## Where a shot from (x, y) with velocity v lands (bots, labs): {"p": Vector2, "t": seconds, "how": "hit"/...}.
## units = [] ignores bodies (aiming past them); max_t caps a lob.
static func predict(t, x: float, y: float, v: Vector2, wind: float, wind_k: float, bounce: float, fuse: float,
		sea: float, units: Array = [], owner := 0, max_t := 8.0, step := DT) -> Dictionary:
	var s := Shot.new()
	s.x = x
	s.y = y
	s.vx = v.x
	s.vy = v.y
	s.wind_k = wind_k
	s.bounce = bounce
	s.fuse = fuse
	s.owner = owner
	s.hits_units = not units.is_empty()
	var tt := 0.0
	while tt < max_t:
		var r := step_shot(t, s, wind, sea, units, step)
		tt += step
		if r != "":
			return {"p": Vector2(s.x, s.y), "t": tt, "how": r}
	return {"p": Vector2(s.x, s.y), "t": tt, "how": "time"}


## A straight shot (hitscan): the first unit or terrain along the ray. {"p", "unit" (id or 0)}.
static func trace(t, from: Vector2, dir: Vector2, length: float, units: Array, owner: int) -> Dictionary:
	var p := from
	var stepv := dir.normalized() * 0.1
	var n := int(length / 0.1)
	for k in n:
		p += stepv
		for u in units:
			if u.alive and u.id != owner and Vector2(p.x - u.x, p.y - u.y - CENTER_Y).length() < HIT_R:
				return {"p": p, "unit": u.id}
		if t.solid(p.x, p.y):
			return {"p": p, "unit": 0}
	return {"p": p, "unit": 0, "miss": true}


## Damage and knockback a blast at c (radius r, max dmg at the centre) does to a unit: [dmg, Vector2 knock].
static func blast_on(u: Unit, c: Vector2, r: float, dmg: int, knock_v: float) -> Array:
	var uc := u.center()
	var dist := uc.distance_to(c)
	var reach := r + 0.45
	if dist >= reach:
		return [0, Vector2.ZERO]
	var f := clampf(1.0 - maxf(dist - 0.35, 0.0) / reach, 0.0, 1.0)
	var dir := (uc - c)
	dir = dir.normalized() if dir.length() > 0.05 else Vector2.UP
	dir = (dir + Vector2(0, 0.6)).normalized()
	return [int(round(dmg * (0.35 + 0.65 * f))), dir * knock_v * (0.4 + 0.6 * f)]
