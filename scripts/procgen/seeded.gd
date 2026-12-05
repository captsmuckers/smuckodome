extends RefCounted
## Seeded randomness for procedural layouts (any mode). The host picks one number, every peer builds the same
## level from it. Rules for deterministic generation:
##   - every random draw comes from a Seeded made from (seed, salts...), never from randf()/randi()/shuffle();
##   - one stream per independent part (Seeded.new(seed, ["floor", k, attempt])): rerolling one part, or adding
##     a draw to it, never shifts the others;
##   - iterate Arrays, not Dictionaries, when the order decides anything (Dictionary order is insertion order,
##     which is stable, but it is easy to fill one from a network message in a different order);
##   - compare peers with layout_hash() (md5 of a canonical string; floats rounded to 1 mm).
## First user: Floor Is Lava (games/floor_is_lava/procgen.gd). Reach checks: scripts/procgen/reach.gd. Walk / sight
## grids: scripts/procgen/walk.gd. Seed choice + network handshake: scripts/procgen/level_seed.gd. Symmetry
## helpers (mirror_x / mirror_z / rotate_n / ring) at the bottom. Guide: docs/designs/procgen.md.

var rng := RandomNumberGenerator.new()
var seed_used := 0


func _init(base := 0, salts: Array = []) -> void:
	seed_used = derive(base, salts)
	rng.seed = seed_used


## A 31-bit hash step (no 64-bit overflow anywhere, so it is the same on every platform).
static func mix(h: int, v: int) -> int:
	h = (h ^ (v & 0x7FFFFFFF)) & 0x7FFFFFFF
	h = ((h ^ (h >> 16)) * 0x45D9F3B) & 0x7FFFFFFF
	h = ((h ^ (h >> 16)) * 0x45D9F3B) & 0x7FFFFFFF
	return (h ^ (h >> 16)) & 0x7FFFFFFF


## seed + salts (ints, or strings: hashed by their characters) -> a stream seed.
static func derive(base: int, salts: Array) -> int:
	var h := mix(0x1234567, base & 0x7FFFFFFF)
	h = mix(h, (base >> 31) & 0x7FFFFFFF)
	for s in salts:
		if s is String:
			for i in (s as String).length():
				h = mix(h, (s as String).unicode_at(i))
		else:
			h = mix(h, int(s))
	return h


## A fresh seed a person can read out and type: 1 .. 999999. The only unseeded draw: call it once, on the host.
static func random_seed() -> int:
	var r := RandomNumberGenerator.new()
	r.randomize()
	return r.randi_range(1, 999999)


func f(a: float, b: float) -> float:
	return rng.randf_range(a, b)


func i(a: int, b: int) -> int:
	return rng.randi_range(a, b)


func chance(p: float) -> bool:
	return rng.randf() < p


## A value from a..b on a grid of `step` (pieces snap to a grid).
func on_grid(a: float, b: float, step: float) -> float:
	var n := int(floor((b - a) / step + 0.0001))
	return a + step * float(i(0, maxi(n, 0)))


func pick(arr: Array):
	return arr[i(0, arr.size() - 1)] if not arr.is_empty() else null


## Index by weight (weights >= 0; all zero = uniform).
func pick_weighted(weights: Array) -> int:
	var tot := 0.0
	for w in weights:
		tot += maxf(float(w), 0.0)
	if tot <= 0.0:
		return i(0, weights.size() - 1)
	var r := rng.randf() * tot
	for k in weights.size():
		r -= maxf(float(weights[k]), 0.0)
		if r < 0.0:
			return k
	return weights.size() - 1


## A shuffled copy (Fisher-Yates on this stream; Array.shuffle() uses the global generator).
func shuffled(arr: Array) -> Array:
	var out := arr.duplicate()
	for k in range(out.size() - 1, 0, -1):
		var j := i(0, k)
		var t = out[k]
		out[k] = out[j]
		out[j] = t
	return out


## A canonical string of nested Arrays / Dictionaries (keys sorted) / numbers / vectors / colours, floats
## rounded to 1 mm, then md5: equal on two peers iff they built the same thing.
static func layout_hash(v) -> String:
	return _canon(v).md5_text()


static func _canon(v) -> String:
	match typeof(v):
		TYPE_FLOAT:
			return str(int(round(float(v) * 1000.0)))
		TYPE_INT, TYPE_BOOL:
			return str(int(v))
		TYPE_VECTOR3:
			return "(%s,%s,%s)" % [_canon(v.x), _canon(v.y), _canon(v.z)]
		TYPE_VECTOR2:
			return "(%s,%s)" % [_canon(v.x), _canon(v.y)]
		TYPE_RECT2:
			return "[%s,%s]" % [_canon(v.position), _canon(v.size)]
		TYPE_AABB:
			return "[%s,%s]" % [_canon(v.position), _canon(v.size)]
		TYPE_COLOR:
			return "#%s,%s,%s" % [_canon(v.r), _canon(v.g), _canon(v.b)]
		TYPE_ARRAY:
			var parts: Array = []
			for x in v:
				parts.append(_canon(x))
			return "[" + ",".join(PackedStringArray(parts)) + "]"
		TYPE_DICTIONARY:
			var keys: Array = (v as Dictionary).keys()
			keys.sort_custom(func(a, b): return str(a) < str(b))
			var parts: Array = []
			for k in keys:
				parts.append(str(k) + ":" + _canon(v[k]))
			return "{" + ",".join(PackedStringArray(parts)) + "}"
	return str(v)


# ------------------------------------------------------------------ symmetry (team-fair / seat-fair layouts)
# Generate one half (or one 1/n slice) from the stream, then copy it with these: no draws, so they never shift a
# stream. They take Vector3 (world), Vector2 (x, z: the floor plan, .y is z), Rect2 (x, z floor rects), AABB, or
# an Array of those (copied element-wise). Yaws are Node3D.rotation.y (radians; facing -Z at 0).

## Mirror across the plane x = `at` (x -> 2*at - x): team A's half -> team B's half on a left / right map.
static func mirror_x(v, at := 0.0):
	match typeof(v):
		TYPE_VECTOR3:
			return Vector3(2.0 * at - v.x, v.y, v.z)
		TYPE_VECTOR2:
			return Vector2(2.0 * at - v.x, v.y)
		TYPE_RECT2:
			return Rect2(2.0 * at - v.position.x - v.size.x, v.position.y, v.size.x, v.size.y)
		TYPE_AABB:
			return AABB(Vector3(2.0 * at - v.position.x - v.size.x, v.position.y, v.position.z), v.size)
		TYPE_ARRAY:
			return (v as Array).map(func(e): return mirror_x(e, at))
	push_error("Seeded.mirror_x: unsupported %s" % type_string(typeof(v)))
	return v


## Mirror across the plane z = `at` (z -> 2*at - z): a front / back map. For a Vector2 / Rect2 that is .y.
static func mirror_z(v, at := 0.0):
	match typeof(v):
		TYPE_VECTOR3:
			return Vector3(v.x, v.y, 2.0 * at - v.z)
		TYPE_VECTOR2:
			return Vector2(v.x, 2.0 * at - v.y)
		TYPE_RECT2:
			return Rect2(v.position.x, 2.0 * at - v.position.y - v.size.y, v.size.x, v.size.y)
		TYPE_AABB:
			return AABB(Vector3(v.position.x, v.position.y, 2.0 * at - v.position.z - v.size.z), v.size)
		TYPE_ARRAY:
			return (v as Array).map(func(e): return mirror_z(e, at))
	push_error("Seeded.mirror_z: unsupported %s" % type_string(typeof(v)))
	return v


## The yaw of a thing after mirror_x (it faces the mirrored way): -yaw.
static func yaw_mirror_x(yaw: float) -> float:
	return -yaw


## The yaw of a thing after mirror_z: PI - yaw (wrapped to -PI..PI).
static func yaw_mirror_z(yaw: float) -> float:
	return wrapf(PI - yaw, -PI, PI)


## Slice k of n around the Y axis through `center` (k * TAU / n, the same turn as adding it to rotation.y):
## seat k of n round a table, team k of n in a pinwheel arena. A Rect2 / AABB comes back as the box round
## its turned corners (exact for quarter turns, n = 2 or 4).
static func rotate_n(v, k: int, n: int, center := Vector3.ZERO):
	var a := TAU * float(posmod(k, maxi(n, 1))) / float(maxi(n, 1))
	match typeof(v):
		TYPE_VECTOR3:
			return _snap_v3((v - center).rotated(Vector3.UP, a) + center)
		TYPE_VECTOR2:
			var c2 := Vector2(center.x, center.z)
			return _snap_v2((v - c2).rotated(-a) + c2)   # (x, z): +a about +Y is -a in the x-y plane
		TYPE_RECT2:
			var r := Rect2(rotate_n(v.position, k, n, center), Vector2.ZERO)
			for c in [Vector2(v.end.x, v.position.y), v.end, Vector2(v.position.x, v.end.y)]:
				r = r.expand(rotate_n(c, k, n, center))
			return r
		TYPE_AABB:
			var b := AABB(rotate_n(v.position, k, n, center), Vector3.ZERO)
			for e in range(1, 8):
				b = b.expand(rotate_n(v.get_endpoint(e), k, n, center))
			return b
		TYPE_ARRAY:
			return (v as Array).map(func(e): return rotate_n(e, k, n, center))
	push_error("Seeded.rotate_n: unsupported %s" % type_string(typeof(v)))
	return v


## The yaw of a thing after rotate_n(.., k, n): yaw + k * TAU / n (wrapped to -PI..PI).
static func yaw_rotate_n(yaw: float, k: int, n: int) -> float:
	return wrapf(yaw + TAU * float(posmod(k, maxi(n, 1))) / float(maxi(n, 1)), -PI, PI)


## All n copies of v (k = 0 .. n-1; copy 0 is v itself): one per seat / team.
static func ring(v, n: int, center := Vector3.ZERO) -> Array:
	var out: Array = []
	for k in maxi(n, 1):
		out.append(rotate_n(v, k, n, center))
	return out


# (sin / cos of quarter turns leave 1e-16 crumbs: snap to 1e-6 m so copies compare and hash equal)
static func _snap_v3(v: Vector3) -> Vector3:
	return Vector3(snappedf(v.x, 1e-6), snappedf(v.y, 1e-6), snappedf(v.z, 1e-6))


static func _snap_v2(v: Vector2) -> Vector2:
	return Vector2(snappedf(v.x, 1e-6), snappedf(v.y, 1e-6))
