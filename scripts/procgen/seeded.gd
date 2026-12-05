extends RefCounted
## Seeded randomness for procedural layouts (any mode). The host picks one number, every peer builds the same
## level from it. Rules for deterministic generation:
##   - every random draw comes from a Seeded made from (seed, salts...), never from randf()/randi()/shuffle();
##   - one stream per independent part (Seeded.new(seed, ["floor", k, attempt])): rerolling one part, or adding
##     a draw to it, never shifts the others;
##   - iterate Arrays, not Dictionaries, when the order decides anything (Dictionary order is insertion order,
##     which is stable, but it is easy to fill one from a network message in a different order);
##   - compare peers with layout_hash() (md5 of a canonical string; floats rounded to 1 mm).
## First user: Floor Is Lava (games/floor_is_lava/procgen.gd). Reach checks: scripts/procgen/reach.gd.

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
