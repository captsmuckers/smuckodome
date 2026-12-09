extends RefCounted
## Golden cases: scripts/modes/paintball/maps.gd (C#: port/core/Paintball/Maps.cs, tests:
## port/tests/Paintball/PaintballMapsTests.cs). Card L1-36 (57a). The --pb-map= command-line path cannot be set
## here (OS args): the C# tests check it by hand. Net.lab is set per item and restored.

const Maps = preload("res://scripts/modes/paintball/maps.gd")
const SRC := "scripts/modes/paintball/maps.gd"

const IDS := ["backyard", "culdesac", "park", "site", "mall", "", "nope", "Backyard", "mall "]
const LABS := ["", "", "", "", "paintball", "paintball_map_mall", "paintball_map_park_6v6", "walls_paintball_site",
	"unstuck_paintball_culdesac_8v8", "paintball_tramp_backyard", "hitbox_paintball_mall", "paintball_hitbox_park",
	"walls_paintball", "unstuck_all", "paintball_map_nope", "kart_race", "paintball_map_", "bots_paintball"]


func run(w) -> void:
	var saved_lab: String = Net.lab
	var saved_played: Array = Maps.played.duplicate()
	var g := RandomNumberGenerator.new()
	g.seed = 7171
	var items: Array

	items = []
	for id in IDS:
		var mt: int = Maps.make(id).max_team
		items.append({"id": "map %s" % id, "in": {"id": id},
			"out": {"range": Maps.range_of(id), "size": Maps.size_of(id), "max_team": mt}})
	w.write_case("info", SRC, items)

	# pick(players) sequences: one starting history, then several picks (each appends to played, max 20).
	items = []
	for k in 200:
		var hist: Array = []
		var hn := g.randi_range(0, 25) if k >= 10 else k * 2
		for j in hn:
			hist.append(Maps.ORDER[g.randi_range(0, 4)])
		var lab: String = LABS[k % LABS.size()] if k % 3 == 0 else ""
		Net.lab = lab
		Maps.played = hist.duplicate()
		var calls: Array = []
		var got: Array = []
		for j in g.randi_range(1, 8):
			var n: int = [0, 1, 2, 5, 6, 10, 11, 12, 13, 16, 17, 30][g.randi_range(0, 11)]
			calls.append(n)
			got.append(Maps.pick(n))
		items.append({"id": "pick#%d lab=%s" % [k, lab], "in": {"lab": lab, "played": hist, "players": calls},
			"out": {"picks": got, "played": Maps.played.duplicate()}})
	w.write_case("pick", SRC, items)

	Net.lab = saved_lab
	Maps.played = saved_played
