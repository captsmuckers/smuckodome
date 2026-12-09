extends RefCounted
## Golden cases: scripts/prematch_store.gd (C#: port/core/Settings/Settings.cs SettingsStore, tests:
## port/tests/Settings/SettingsStoreTests.cs). Request scripts against real schemas (settings.gd scenarios) and a real
## map vote. Net.players stays empty (C#: SettingsStore.AllPlayers empty). Lab "x" = nothing remembered; lab
## "prematch_settings_remember" = the cfg in memory (its save() writes user://prematch_lab.cfg, removed at the end).

const S = preload("res://scripts/prematch_settings.gd")
const Store = preload("res://scripts/prematch_store.gd")
const MapVote = preload("res://scripts/map_vote.gd")
const Settings = preload("res://tools/port_export/settings.gd")
const SRC := "scripts/prematch_store.gd"
const SCEN := ["paintball", "kart", "artillery", "tug", "lab:paintball", "lab:kart", "critter_court"]
const PLAYERS := [0, 1, 2, 3, 4, 5, 6, 8, 10, 11, 12, 13, 16, 17]


static func _keyed(d: Dictionary) -> Dictionary:
	return {"keys": d.keys(), "values": d.duplicate(true)}


static func _nested(d: Dictionary) -> Dictionary:
	var vals := {}
	for k in d:
		vals[str(k)] = _keyed(d[k])
	return {"keys": d.keys(), "values": vals}


func run(w) -> void:
	var scs := {}
	for sc in Settings.scenarios():
		scs[sc[0]] = sc
	var saved_lab: String = Net.lab
	var g := RandomNumberGenerator.new()
	g.seed = 4242
	var items: Array = []
	for k in 84:
		var name: String = SCEN[k % SCEN.size()]
		var sc: Array = scs[name]
		var mode: String = sc[1]
		var rows := Settings.rows_of(sc)
		var lab: String = "x" if k % 3 != 2 else "prematch_settings_remember"
		Net.lab = lab
		S._cfg = ConfigFile.new()
		var mem := {}
		if k % 4 == 1:
			mem = {"rounds": "5", "bots": "off", "map": ["mall", "cup_thunder", "rotation", "random"][g.randi_range(0, 3)], "big": "big", "speed": "3"}
		for key in mem:
			S._cfg.set_value(mode, key, mem[key])
		S._lab_defaults = {}
		var mv = MapVote.new()
		var st = Store.new(mv)
		var ops: Array = []
		var out: Array = []
		var players: int = PLAYERS[g.randi_range(0, PLAYERS.size() - 1)]
		# what a request can say: row ids, values and labels from the schema, and strangers
		var ids: Array = ["nope", ""]
		var vals: Array = ["", "nope", "step+1", "step-1", "random", "rotation", "7", "41207", "on", "off"]
		for r in rows:
			ids.append(str(r.id))
			for c in S.choices(mode, r):
				vals.append(str(c[0]))
				vals.append(str(c[1]))
		ops.append(["mv_begin", players])
		ops.append(["open", players])
		for j in 22:
			var humans: Array = []
			for pid in range(1, 7):
				if g.randf() < 0.7:
					humans.append(pid)
			var cur: String = ["", "backyard", "mall", "cup_picnic", "court", "rotation"][g.randi_range(0, 5)]
			var pid := g.randi_range(1, 6)
			var editor := g.randf() < 0.6
			var n: int = players if g.randf() < 0.7 else PLAYERS[g.randi_range(0, PLAYERS.size() - 1)]
			match g.randi_range(0, 13):
				0, 1, 2, 3, 4:
					ops.append(["ask", pid, "set:%s:%s" % [_pick_id(g, ids), vals[g.randi_range(0, vals.size() - 1)]], editor, n, cur])
				5:
					ops.append(["ask", pid, ["lock:map", "lock:" + str(_pick_id(g, ids)), "lock:speed", "lock:big"][g.randi_range(0, 3)], editor, n, cur])
				6:
					ops.append(["ask", pid, "default:%s:%s" % [_pick_id(g, ids), vals[g.randi_range(0, vals.size() - 1)]], editor, n, cur])
				7:
					ops.append(["ask", pid, ["reset", "default:map:", "default:map", "set:map", "bogus:map:x", "set"][g.randi_range(0, 5)], editor, n, cur])
				8:
					ops.append(["refit", PLAYERS[g.randi_range(0, PLAYERS.size() - 1)]])
				9:
					ops.append(["tick", [0.25, 0.5, 1.0, 0.1, 2.0][g.randi_range(0, 4)]])
				10:
					var id: String = _pick_id(g, ids)
					ops.append(["value", id, humans if g.randf() < 0.8 else [], cur])
				11:
					ops.append(["settled", humans if g.randf() < 0.8 else [], cur])
				12:
					if g.randf() < 0.5:
						var ld := {}
						for r in rows:
							if str(r.applies) == "level" and str(r.type) != "map":
								ld[str(r.id)] = r.default if g.randf() < 0.6 or S.choices(mode, r).is_empty() else S.choices(mode, r)[S.choices(mode, r).size() - 1][0]
						ops.append(["loaded", ld])
					else:
						ops.append(["level_changed", humans])
				13:
					ops.append(["hud", humans, cur])
		for op in ops:
			var r = null
			match op[0]:
				"mv_begin":
					mv.begin(mode, op[1])
				"open":
					st.open(mode, op[1])
				"ask":
					r = st.ask(op[1], op[2], op[3], op[4], op[5])
				"refit":
					r = st.refit(op[1])
				"tick":
					st.tick(op[1])
				"value":
					r = st.value(op[1], op[2], op[3])
				"settled":
					r = _keyed(st.settled(op[1], op[2]))
				"loaded":
					st.loaded = op[1].duplicate()
				"level_changed":
					r = st.level_changed(op[1])
				"hud":
					var h: Dictionary = st.hud(op[1], op[2])
					r = {"mode": h.mode, "v": _keyed(h.v), "s": _keyed(h.s), "votes": _nested(h.votes), "lock": _keyed(h.lock),
						"flash": _keyed(h.flash), "np": h.np}
			out.append({"r": r, "s": _state(st, mv, mode)})
		items.append({"id": "store#%d %s lab=%s" % [k, name, lab], "in": {"scenario": name, "lab": lab, "memory": mem, "ops": ops},
			"out": out})
	Net.lab = "x"
	S._cfg = null
	S.lab_schema.clear()
	S.clear_cache()
	DirAccess.remove_absolute(ProjectSettings.globalize_path("user://prematch_lab.cfg"))
	Net.lab = saved_lab
	w.write_case("store", SRC, items)


static func _state(st, mv, mode: String) -> Dictionary:
	var fl := {}
	for id in st.flash:
		fl[id] = [float(st.flash[id][0]), str(st.flash[id][1])]
	return {"values": _keyed(st.values), "votes": _nested(st.votes), "locks": _keyed(st.locks), "flash": _keyed(fl), "n_fit": st.n_fit,
		"map_votes": _keyed(mv.votes), "map_lock": mv.lock, "memory": _keyed(S.remembered(mode)), "map_default": S.map_default(mode)}


static func _pick_id(g: RandomNumberGenerator, ids: Array) -> String:
	if g.randf() < 0.85 and ids.size() > 2:
		return str(ids[g.randi_range(2, ids.size() - 1)])
	return str(ids[g.randi_range(0, 1)])
