extends RefCounted
## Backyard Paintball guns: the weapon table, spread (bloom), hitscan against player capsules, and the
## position history the server rewinds for lag compensation. Static helpers, used by the server (real
## shots), the client (crosshair size and colour) and the labs.
##
## Shots are HITSCAN with a visible paint tracer: the server resolves a shot the tick it arrives, against
## where everyone was when the shooter saw them (rewind), so what is under your crosshair is what you hit.
## The tracer ball the clients draw flies fast along that path (a little arc for the look).

## Numbers are our own. dmg per ball (x head for headshots), cd = seconds between shots (hold to fire),
## mag / reserve = paint, reload seconds, hip / ads = base spread (degrees, cone half-angle), move = extra
## spread at full walking speed, bloom = added per shot (decays), range + falloff (full damage to fall0,
## down to fall_k x at fall1), recoil = camera kick (degrees), zoom = ADS FOV multiplier, push = shove per hit.
## (game feel 2026-12-07: the camera kick is now a fixed pattern per weapon, scripts/feel/weapon_feel.gd
## PAINTBALL, and bloom is a little on top: marker 0.45 -> 0.2 a ball (cap 3 -> 1.2), slugger 2.4 -> 1.0
## (cap 4 -> 2), splatter 0.8 -> 0.4 (cap 1.6 -> 0.8). "recoil" stays as the bots' / labs' reference.)
const WEAPONS := {
	"marker": {"name": "MARKER", "dmg": 20, "head": 1.6, "pellets": 1, "cd": 0.12, "mag": 20, "reserve": 60, "reload": 1.5,
		"hip": 2.0, "ads": 0.4, "move": 1.6, "bloom": 0.2, "bloom_max": 1.2, "range": 60.0, "fall0": 24.0, "fall1": 48.0,
		"fall_k": 0.7, "recoil": 0.55, "zoom": 0.7, "push": 1.6, "speed": 70.0},
	"slugger": {"name": "SLUGGER", "dmg": 55, "head": 1.65, "pellets": 1, "cd": 0.75, "mag": 5, "reserve": 15, "reload": 2.1,
		"hip": 3.2, "ads": 0.12, "move": 3.0, "bloom": 1.0, "bloom_max": 2.0, "range": 80.0, "fall0": 40.0, "fall1": 80.0,
		"fall_k": 0.8, "recoil": 3.0, "zoom": 0.5, "push": 5.0, "speed": 85.0},
	"splatter": {"name": "SPLATTER", "dmg": 13, "head": 1.25, "pellets": 8, "cd": 0.8, "mag": 6, "reserve": 18, "reload": 1.9,
		"hip": 5.5, "ads": 4.2, "move": 0.8, "bloom": 0.4, "bloom_max": 0.8, "range": 22.0, "fall0": 6.0, "fall1": 18.0,
		"fall_k": 0.3, "recoil": 2.4, "zoom": 0.85, "push": 0.9, "speed": 55.0},
}
const IDS := ["marker", "slugger", "splatter"]   # index = the weapon number on the wire

const HP := 100
const BLOOM_DECAY := 9.0        # degrees per second, once you stop firing for BLOOM_HOLD
const BLOOM_HOLD := 0.08
const CROUCH_K := 0.65          # crouched: spread x
const AIR_SPREAD := 3.0         # degrees added in the air
const SPRINT_SPREAD := 2.5      # degrees added while sprinting (you can, but don't)

# Hit capsule (body-centred; the character's feet are at -0.85).
const CAP_R := 0.42
const CAP_LO := -0.43           # axis bottom (feet + radius)
const CAP_HI := 0.43            # axis top standing (head top = +0.85)
const CAP_HI_CROUCH := 0.05     # crouched
const HEAD_Y := 0.5             # a ball that lands this high on the body (head top +0.85) is a headshot
const HEAD_Y_CROUCH := 0.12     # crouched
const BIG_HEAD_R := 0.6         # BIG HEAD: an extra head sphere, centre this high
const BIG_HEAD_Y := 1.05

# Lag compensation: rewind the targets by the shooter's round trip + the puppets' smoothing delay, capped.
const HIST_LEN := 30            # samples kept per player (0.5 s at 60 Hz)
const INTERP_DELAY := 0.05      # clients draw others ~50 ms behind the newest snapshot (player.gd puppet lerp)
const REWIND_MAX := 0.25


static func w(id: String) -> Dictionary:
	return WEAPONS.get(id, WEAPONS["marker"])


## Cone half-angle (degrees) for a shot right now.
static func spread(wid: String, ads: float, crouch: bool, speed: float, air: bool, sprint: bool, bloom: float) -> float:
	var d := w(wid)
	var s := lerpf(float(d.hip), float(d.ads), clampf(ads, 0.0, 1.0))
	s += clampf(speed / 5.5, 0.0, 1.5) * float(d.move) * lerpf(1.0, 0.45, ads)
	if crouch:
		s *= CROUCH_K
	if air:
		s += AIR_SPREAD
	if sprint:
		s += SPRINT_SPREAD
	return s + bloom


## A random direction inside the cone of half-angle `deg` round `dir` (uniform over the disc).
static func cone(dir: Vector3, deg: float, rng: RandomNumberGenerator) -> Vector3:
	dir = dir.normalized()
	if deg <= 0.001:
		return dir
	var side := dir.cross(Vector3.UP)
	if side.length() < 0.01:
		side = dir.cross(Vector3.RIGHT)
	side = side.normalized()
	var up := side.cross(dir).normalized()
	var r := tan(deg_to_rad(deg)) * sqrt(rng.randf())
	var a := rng.randf() * TAU
	return (dir + side * cos(a) * r + up * sin(a) * r).normalized()


## Damage of one ball that travelled `dist` metres.
static func damage(wid: String, dist: float, head: bool) -> float:
	var d := w(wid)
	var k := 1.0
	if dist > float(d.fall0):
		k = lerpf(1.0, float(d.fall_k), clampf((dist - float(d.fall0)) / maxf(float(d.fall1) - float(d.fall0), 0.1), 0.0, 1.0))
	return float(d.dmg) * k * (float(d.head) if head else 1.0)


## Segment a->b against a body at `pos` (axis `up`): {} on a miss, else {"t": 0..1 along a->b, "p": entry
## point, "head": bool}. big_head: the BIG HEAD sphere counts too (and always as a head).
static func capsule_hit(a: Vector3, b: Vector3, pos: Vector3, up: Vector3, crouch: bool, big_head := false) -> Dictionary:
	var hi := CAP_HI_CROUCH if crouch else CAP_HI
	var c0 := pos + up * CAP_LO
	var c1 := pos + up * hi
	var best := {}
	var seg := b - a
	var L := seg.length()
	if L < 0.001:
		return {}
	var dir := seg / L
	var pts := Geometry3D.get_closest_points_between_segments(a, b, c0, c1)
	var d := (pts[0] as Vector3).distance_to(pts[1])
	if d < CAP_R:
		var along := a.distance_to(pts[0]) - sqrt(CAP_R * CAP_R - d * d)
		along = clampf(along, 0.0, L)
		var ep := a + dir * along
		var h := (ep - pos).dot(up)
		best = {"t": along / L, "p": ep, "head": h > (HEAD_Y_CROUCH if crouch else HEAD_Y)}
	if big_head:
		var hc := pos + up * (BIG_HEAD_Y - (0.4 if crouch else 0.0))
		var hit := Geometry3D.segment_intersects_sphere(a, b, hc, BIG_HEAD_R)
		if not hit.is_empty():
			var t2 := a.distance_to(hit[0]) / L
			if best.is_empty() or t2 < float(best.t):
				best = {"t": t2, "p": hit[0], "head": true}
	return best


## The history ring: push one sample per physics tick per player.
static func hist_push(h: Array, t: float, pos: Vector3, up: Vector3, crouch: bool) -> void:
	h.append([t, pos, up, crouch])
	if h.size() > HIST_LEN:
		h.pop_front()


## Where a body was at time t: [pos, up, crouch] (newest if t is newer, oldest if older than the ring).
static func hist_at(h: Array, t: float) -> Array:
	if h.is_empty():
		return []
	if t >= float(h[-1][0]):
		return [h[-1][1], h[-1][2], h[-1][3]]
	for i in range(h.size() - 1, 0, -1):
		var a: Array = h[i - 1]
		var b: Array = h[i]
		if t >= float(a[0]):
			var k := (t - float(a[0])) / maxf(float(b[0]) - float(a[0]), 0.0001)
			return [(a[1] as Vector3).lerp(b[1], k), (a[2] as Vector3).lerp(b[2], k).normalized(), b[3] if k > 0.5 else a[3]]
	return [h[0][1], h[0][2], h[0][3]]


## Seconds to rewind for a shooter with round trip `rtt_ms` (what they saw is a round trip + the smoothing
## delay old by the time their shot reaches us).
static func rewind_for(rtt_ms: float) -> float:
	if rtt_ms <= 0.0:
		return 0.0
	return clampf(rtt_ms * 0.001 + INTERP_DELAY, 0.0, REWIND_MAX)
