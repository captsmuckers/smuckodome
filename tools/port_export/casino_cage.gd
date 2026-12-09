extends RefCounted
## Golden cases: scripts/lobby/casino/cage.gd (the prize counter) -> port/core/Casino/CageRules.cs,
## tests port/tests/Casino/CageRulesTests.cs.
##   catalog: the real Cosmetics.ITEMS rows the cage reads (id, currency, price, model) -> Cage.model_names() and
##            the prize list build() makes (chips items, cheapest first: cage.gd:51-53, copied here because
##            build() needs the scene tree).
##   prizes:  seeded synthetic catalogs (at most 12 items, so Godot's sort matches the stable C# sort) through the
##            same two steps.

const Cage = preload("res://scripts/lobby/casino/cage.gd")
const Cosmetics = preload("res://scripts/cosmetics.gd")
const SRC := "scripts/lobby/casino/cage.gd"


func run(w) -> void:
	var rows: Array = []
	for k in Cosmetics.ITEMS:
		var it: Dictionary = Cosmetics.ITEMS[k]
		rows.append({"id": k, "currency": Cosmetics.currency(k), "price": Cosmetics.price(k),
			"model": str(it.get("model", k))})
	w.write_case("catalog", SRC, [{"id": "Cosmetics.ITEMS", "in": {"items": rows},
		"out": {"model_names": Cage.model_names(), "prizes": _prizes_real()}}])

	var g := RandomNumberGenerator.new()
	g.seed = 208
	var items: Array = []
	for k in 200:
		var n := g.randi_range(0, 12)
		var cat: Array = []
		var used := {}
		for i in n:
			var id := "item%d" % g.randi_range(0, 40)
			if used.has(id):
				continue
			used[id] = true
			var cur: String = ["chips", "coins", "chips"][g.randi_range(0, 2)]
			var price := g.randi_range(0, 6) * 5000 if k % 2 == 0 else g.randi_range(0, 300000)
			var model: String = id if g.randf() < 0.3 else ["ballcap", "furniture/toilet", "sunglasses", "kit/a/b"][g.randi_range(0, 3)]
			cat.append({"id": id, "currency": cur, "price": price, "model": model})
		items.append({"id": "cat#%d" % k, "in": {"items": cat}, "out": {"model_names": _model_names(cat), "prizes": _prizes(cat)}})
	w.write_case("prizes", SRC, items)


## cage.gd:51-53 on the real catalog.
func _prizes_real() -> Array:
	var prizes: Array = []
	for k in Cosmetics.ITEMS:
		if Cosmetics.currency(k) == "chips":
			prizes.append(k)
	prizes.sort_custom(func(a, b): return Cosmetics.price(a) < Cosmetics.price(b))
	return prizes


## cage.gd:51-53 on a synthetic catalog (rows in place of Cosmetics.ITEMS).
func _prizes(cat: Array) -> Array:
	var price := {}
	var prizes: Array = []
	for r in cat:
		price[r.id] = int(r.price)
		if str(r.currency) == "chips":
			prizes.append(r.id)
	prizes.sort_custom(func(a, b): return price[a] < price[b])
	return prizes


## cage.gd:40-46 on a synthetic catalog.
func _model_names(cat: Array) -> Array:
	var out: Array = []
	for r in cat:
		if str(r.currency) == "chips":
			var mdl := str(r.model)
			out.append(mdl if "/" in mdl else "wear/" + mdl)
	return out
