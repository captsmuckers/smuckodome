extends RefCounted
## Golden cases: scripts/voice.gd's server rules (C#: port/core/Net/VoiceRules.cs, tests: port/tests/Net/VoiceRulesTests.cs),
## run on Godot's own voice node with a stub game (bodies at given places, a Chat that knows the teams, the game
## state, a mode with a voice_fx table) and Net's players / spectators set per case:
##   relay_targets: who hears a frame (proximity / team / both; results; spectators; range + boost)
## (The effects table, _fx_poll, needs the multiplayer API and so a running tree: not golden here; VoiceRulesTests
## check it from the code.)
##   level / rms:   voice_codec.gd level(data, n) and rms(pcm) (the server's voice_level reads level()).
## Net.players / spectators / dedicated are restored at the end.

const Voice = preload("res://scripts/voice.gd")
const Codec = preload("res://scripts/voice_codec.gd")
const SRC := "scripts/voice.gd"

const CHAT_SRC := "extends Node\nvar teams := {}\nfunc team_of_peer(pid: int) -> int:\n\treturn int(teams.get(pid, -1))\n"
const GAME_SRC := "extends Node\nvar players_by_peer := {}\nvar _state := \"play\"\nvar mode = null\nvar hud = null\nvar bot := false\nvar cam = null\n"
const BODY_SRC := "extends RefCounted\nvar global_position := Vector3.ZERO\n"


static func _script(src: String) -> GDScript:
	var s := GDScript.new()
	s.source_code = src
	s.reload()
	return s


static func _v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func run(w) -> void:
	var saved_players: Dictionary = Net.players.duplicate(true)
	var saved_spect: Dictionary = Net.spectators.duplicate(true)
	var saved_ded: bool = Net.dedicated
	Net.dedicated = true   # (the voice node then makes no buses and opens no mic)
	var game: Node = Node.new()
	game.set_script(_script(GAME_SRC))
	var chat: Node = Node.new()
	chat.set_script(_script(CHAT_SRC))
	chat.name = "Chat"
	game.add_child(chat)
	var v: Node = Voice.new()   # (not in a tree: relay_targets reads only game, Net and the bodies)
	v.game = game
	var body_script := _script(BODY_SRC)
	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var bodies: Array = []

	# ---- relay_targets
	var items: Array = []
	for k in 160:
		bodies.clear()
		var n := g.randi_range(1, 7)
		var players := {}
		var spect := {}
		var pos := {}
		var teams := {}
		game.players_by_peer = {}
		for i in n:
			var pid := i + 1 if i > 0 else 1
			if i > 0:
				pid = [2, 5, 9, 100, 7, 33][i - 1]
			var is_spect := g.randf() < 0.15
			if is_spect:
				spect[pid] = {"name": "S%d" % pid}
			else:
				players[pid] = {"name": "P%d" % pid}
			if not is_spect and g.randf() < 0.85:   # a player with a body (some have none yet)
				var b = body_script.new()
				var at := Vector3(g.randf_range(-40, 40), g.randf_range(-2, 6), g.randf_range(-40, 40))
				if k % 5 == 0 and i > 0:
					at = Vector3(30.0 + g.randf_range(-0.2, 0.2), 0, 0)   # around the RANGE + 2 edge from (0,0,0)
				b.global_position = at
				bodies.append(b)
				game.players_by_peer[pid] = b
				pos[pid] = _v3(at)
			if g.randf() < 0.6:
				teams[pid] = g.randi_range(0, 1)
		if k % 5 == 0 and game.players_by_peer.has(1):
			game.players_by_peer[1].global_position = Vector3.ZERO
			pos[1] = [0.0, 0.0, 0.0]
		Net.players = players
		Net.spectators = spect
		chat.teams = teams
		game._state = "results" if k % 11 == 3 else "play"
		var from: int = (players.keys() + spect.keys())[g.randi_range(0, players.size() + spect.size() - 1)]
		var mode := g.randi_range(0, 2)
		v._boost_set = {}
		var boost := 0.0
		if k % 7 == 2:
			boost = g.randf_range(1.0, 20.0)
			v._boost_set[from] = boost
		var out: Array = v.relay_targets(from, mode)
		items.append({"in": {"players": players.keys(), "spectators": spect.keys(), "pos": pos, "teams": teams,
			"state": game._state, "from": from, "mode": mode, "boost": boost}, "out": out})
	w.write_case("relay_targets", SRC, items)

	# ---- level / rms (voice_codec.gd)
	items = []
	var enc := Codec.new()
	for k in 24:
		var pcm := Codec.tone(k * 640, 640, [0.0, 0.05, 0.3, 0.9, 1.4][k % 5])
		if k % 6 == 5:
			pcm = PackedFloat32Array()
			pcm.resize(640)
			for i in 640:
				pcm[i] = g.randf_range(-1.0, 1.0)
		var data: PackedByteArray = enc.encode(pcm)
		var bytes: Array = []
		for b in data:
			bytes.append(b)
		for n in [160, 1, 0, 640, 2000]:
			items.append({"in": {"data": bytes, "n": n}, "out": Codec.level(data, n)})
	items.append({"in": {"data": [1, 2], "n": 160}, "out": Codec.level(PackedByteArray([1, 2]), 160)})
	w.write_case("level", "scripts/voice_codec.gd", items)
	items = []
	for k in 12:
		var pcm := Codec.tone(k * 100, [640, 1, 0, 37][k % 4], [0.2, 1.0, 0.6][k % 3])
		var arr: Array = []
		for x in pcm:
			arr.append(x)
		items.append({"in": {"pcm": arr}, "out": Codec.rms(pcm)})
	w.write_case("rms", "scripts/voice_codec.gd", items)

	v.free()
	game.free()
	Net.players = saved_players
	Net.spectators = saved_spect
	Net.dedicated = saved_ded
