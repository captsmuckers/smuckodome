extends RefCounted
## Golden cases: scripts/cosmetics.gd catalogue functions (C#: port/core/Players/Cosmetics.cs,
## tests: port/tests/Players/CosmeticsTests.cs). Model placement (dress/undress/mount) is engine code: not here.

const C = preload("res://scripts/cosmetics.gd")
const SRC := "scripts/cosmetics.gd"


static func _v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 4417
	var items: Array

	# The table, one item per id in ITEMS order (plus the defaults dress() reads with .get()).
	items = []
	var k := 0
	for id in C.ITEMS:
		var it: Dictionary = C.ITEMS[id]
		var tint = null
		if it.has("tint"):
			var c: Color = it.tint
			tint = [c.r, c.g, c.b, c.a]
		items.append({"id": id, "in": {"id": id, "index": k},
			"out": {"name": str(it.name), "slot": str(it.slot), "price": int(it.price), "w": float(it.w),
				"at": _v3(it.get("at", Vector3.ZERO)), "yaw": float(it.get("yaw", 0.0)), "tilt": float(it.get("tilt", 0.0)),
				"currency": str(it.get("currency", "coins")), "model": str(it.get("model", id)), "tint": tint}})
		k += 1
	w.write_case("items", SRC, items)

	# Constants: ITEMS order, SLOTS, SLOT_NAMES.
	items = [{"id": "constants", "in": {},
		"out": {"order": C.ITEMS.keys(), "slots": C.SLOTS, "slot_names": C.SLOT_NAMES,
			"slot_names_order": C.SLOT_NAMES.keys()}}]
	w.write_case("constants", SRC, items)

	# valid / slot_of / price / currency on every id and on junk.
	items = []
	var ids: Array = C.ITEMS.keys()
	ids.append_array(["", "nope", "Ballcap", "ballcap ", " ballcap", "BALLCAP", "head", "coins", "chips", "ears_e",
		"tail_c", "gold", "furniture/toilet", "wear/ballcap", "0", "golden_toilet\n"])
	for id in ids:
		items.append({"id": "lookup %s" % JSON.stringify(id), "in": {"id": id},
			"out": {"valid": C.valid(id), "slot_of": C.slot_of(id), "price": C.price(id), "currency": C.currency(id)}})
	w.write_case("lookups", SRC, items)

	# in_slot (cheapest first, ties by id).
	items = []
	for slot in ["head", "face", "back", "", "hats", "Head"]:
		items.append({"id": "in_slot %s" % slot, "in": {"slot": slot}, "out": C.in_slot(slot)})
	w.write_case("in_slot", SRC, items)

	# clean(outfit): random dictionaries (right ids, ids in the wrong slot, junk, numbers, extra keys) and non-dicts.
	items = []
	var keys := ["head", "face", "back", "hat", "Head", "", "tail"]
	var vals: Array = ids.duplicate()
	vals.append_array([3, 3.0, true, false, null, ["ballcap"], {"head": "ballcap"}])
	for n in 400:
		var d := {}
		for m in g.randi_range(0, 5):
			d[keys[g.randi_range(0, keys.size() - 1)]] = vals[g.randi_range(0, vals.size() - 1)]
		items.append({"id": "clean#%d" % n, "in": {"outfit": d}, "out": C.clean(d)})
	for odd in [null, [], ["ballcap"], "ballcap", 5, 2.5, true, {}]:
		items.append({"id": "clean %s" % JSON.stringify(odd), "in": {"outfit": odd}, "out": C.clean(odd)})
	w.write_case("clean", SRC, items)
