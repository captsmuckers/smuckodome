extends RefCounted
## Golden cases: scripts/intros.gd (C#: port/core/Modes/Intros.cs, tests: port/tests/Modes/IntrosTests.cs).
## card(id) for every built-in id, every add-on id and unknown ids. The add-on's META.card is an input (the C# side
## is handed META cards by the caller); "out" is the card Dictionary intros.gd returned and has_card.

const Intros = preload("res://scripts/intros.gd")
const Registry = preload("res://scripts/registry.gd")
const Game = preload("res://scripts/game.gd")
const SRC := "scripts/intros.gd"


func run(w) -> void:
	var items: Array = []
	var ids: Array = Intros.CARDS.keys()
	for id in Game.MODES.keys():
		if not ids.has(id):
			ids.append(id)
	for id in Registry.ids():
		if not ids.has(id):
			ids.append(id)
	ids += ["", "unknown_game", "LOBBY"]
	for id in ids:
		var m: Dictionary = Registry.meta(id)
		var meta_card = m.get("card", null)
		items.append({"id": "card(%s)" % id, "in": {"id": id, "meta_card": meta_card},
			"out": {"card": Intros.card(id), "has_card": Intros.has_card(id)}})
	# A META card for an id that also has a built-in card: the built-in wins.
	items.append({"id": "card(lobby) with META", "in": {"id": "lobby", "meta_card": {"goal": "x", "how": ["y"], "tip": "", "team": ""}},
		"out": {"card": Intros.card("lobby"), "has_card": Intros.has_card("lobby")}})
	w.write_case("cards", SRC, items)
