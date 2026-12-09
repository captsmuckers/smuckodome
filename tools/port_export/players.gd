extends RefCounted
## Golden cases: Core/Players (C#: port/core/Players, tests: port/tests/Players).
##   looks, looks_resolve: scripts/looks.gd valid / index_of / nice / build_of / resolve

const Looks = preload("res://scripts/looks.gd")


func run(w) -> void:
	var items: Array
	# looks.gd
	items = []
	var looks: Array = ["", "nope", "character-male-a", "character-female-f", "Character-male-a", "character-male-g",
		"character-male-c", "character-female-d", " character-male-a"]
	for l in Looks.LIST:
		looks.append(l[0])
	for look in looks:
		var b: Vector3 = Looks.build_of(look)
		items.append({"id": "look %s" % JSON.stringify(look), "in": {"look": look},
			"out": {"valid": Looks.valid(look), "index_of": Looks.index_of(look), "nice": Looks.nice(look),
				"build_of": [b.x, b.y, b.z]}})
	w.write_case("looks", "scripts/looks.gd", items)
	items = []
	var g := RandomNumberGenerator.new()
	g.seed = 5202
	var pnames: Array = ["", "Smucko", "smucko", "Player", "Bot 1", "Bot 2", "Gary", "é", "日本語", "🎲 dice", "a", "ab",
		"Uncle Rick", "  ", "x".repeat(200)]
	var chars := "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 _-éß日🎲"
	for k in 300:
		var s := ""
		for i in g.randi_range(1, 16):
			s += chars[g.randi_range(0, chars.length() - 1)]
		pnames.append(s)
	for k in pnames.size():
		var look: String = ["", "nope", Looks.LIST[k % Looks.LIST.size()][0]][k % 3] if k >= 15 else ""
		items.append({"id": "resolve#%d" % k, "in": {"look": look, "pname": pnames[k]},
			"out": Looks.resolve(look, pnames[k])})
	w.write_case("looks_resolve", "scripts/looks.gd", items)


