extends RefCounted
## Golden cases: scripts/records.gd (C#: port/core/Records/Records.cs RecordsStore, tests:
## port/tests/Records/RecordsStoreTests.cs). Card L1-27.
##
## records.gd writes to user://records<lab_tag>/: Net.lab is set to "port_export" for the run, so lab_tag() is
## "_lab" and the real user://records/ is never touched (the lab folder is wiped before every sequence).
## Time: records.gd stamps "t"/"when" with int(Time.get_unix_time_from_system()). A sequence that crosses a second
## boundary is re-run, and every stamp equal to that second is written as NOW (the C# tests' fake clock).
## Players: Net.players {pid: {"name", "bot"?}} and Net._wallets {pid: {"key"}} per sequence; a "leave" op calls
## Records.remember(pid) and removes both, as net.gd:495 does.

const Records = preload("res://scripts/records.gd")
const SRC := "scripts/records.gd"
const NOW := 1800000000
const MODES := ["kart_race", "Fire Wars!", "paintball", "lobby", "lab", "", "deadline", "x_y-Z9"]


class FakeGame:
	extends RefCounted
	var mode_id := ""


class FakeMode:
	extends RefCounted
	var stats := {}
	var practicing := false
	func records_stats() -> Dictionary:
		return stats


class FakeModeNoStats:
	extends RefCounted
	var practicing := false


func _norm(v, t: int):
	if v is Dictionary:
		var out := {}
		for k in v:
			var x = v[k]
			if k is String and (k == "t" or k == "when") and (x is int or x is float) and int(x) == t:
				out[k] = NOW if x is int else float(NOW)
			else:
				out[k] = _norm(x, t)
		return out
	if v is Array:
		var a: Array = []
		for x in v:
			a.append(_norm(x, t))
		return a
	return v


func _wipe() -> void:
	Records.wipe()
	Records._match_keys.clear()
	Records._match_mode = ""
	Records.lab_keys.clear()


func _stat(g: RandomNumberGenerator, pids: Array, k: int) -> Dictionary:
	var timey := g.randf() < 0.4
	var s := {"label": ["Fastest lap", "Most outs", "Best floor", "Kills", "Ünïcode"][k % 5],
		"fmt": "time" if timey else "int", "low": timey and g.randf() < 0.8,
		"prefix": ["", "$", "#"][g.randi_range(0, 2)] if g.randf() < 0.3 else "",
		"suffix": [" kills", " outs", "", " m"][g.randi_range(0, 3)],
		"names": {8: "THE ROOF", 0: "GROUND"} if g.randf() < 0.2 else {},
		"level": ["", "", "", "alley", "beach"][g.randi_range(0, 4)]}
	var by := {}
	var notes := {}
	for pid in pids:
		if g.randf() < 0.75:
			var v: float
			match g.randi_range(0, 5):
				0:
					v = float(g.randi_range(-2, 30))
				1:
					v = snappedf(g.randf_range(0.0, 200.0), 0.01)
				2:
					v = 0.0
				3:
					v = 8.0
				_:
					v = snappedf(g.randf_range(30.0, 130.0), 0.001)
			by[pid] = v
			if g.randf() < 0.3:
				notes[pid] = ["ALLEY", "BEACH", "", "THE ROOF"][g.randi_range(0, 3)]
	s["by"] = by
	s["notes"] = notes
	return s


func _card(g: RandomNumberGenerator, pids: Array, bots: Array) -> Dictionary:
	var rows: Array = []
	var order: Array = pids + bots
	for i in order.size():
		var pid: int = order[i]
		rows.append({"pid": pid, "name": "P%d" % pid if pid < 900 else "Bot %d" % pid,
			"val": [-1.0, float(g.randi_range(0, 40)), snappedf(g.randf_range(0.0, 99.0), 0.1)][g.randi_range(0, 2)],
			"win": g.randf() < 0.4, "mvp": g.randf() < 0.25, "bot": pid >= 900})
	if g.randf() < 0.3 and rows.size() > 1:   # a player who left and came back: a second row, another pid, same key
		var r: Dictionary = rows[0].duplicate()
		r.pid = int(r.pid) + 50
		rows.append(r)
	return {"rows": rows, "unit": ["", "PTS", "$", "FLOOR", "LAPS"][g.randi_range(0, 4)]}


func _to_json(stats: Dictionary) -> Dictionary:
	var out := {}
	for sid in stats:
		var s: Dictionary = stats[sid].duplicate()
		for k in ["by", "notes", "names"]:
			var d := {}
			for kk in s.get(k, {}):
				d[str(kk)] = s[k][kk]
			s[k] = d
		out[sid] = s
	return out


func run(w) -> void:
	var saved_lab: String = Net.lab
	var saved_players: Dictionary = Net.players.duplicate(true)
	var saved_wallets: Dictionary = Net._wallets.duplicate(true)
	Net.lab = "port_export"
	var g := RandomNumberGenerator.new()
	g.seed = 2727
	var items: Array

	# clean_id
	items = []
	for s in ["kart_race", "Fire Wars!", "", "ABC", "a b c", "é_ü", "x" .repeat(60), "Mode-2.0", "lab", "日本", "_", "9Lives"]:
		items.append({"id": "clean %s" % s, "in": {"s": s}, "out": Records.clean_id(s)})
	w.write_case("clean_id", SRC, items)

	# ago
	items = []
	for s in [-5, 0, 1, 59, 60, 61, 119, 3599, 3600, 3601, 7199, 86399, 86400, 86401, 172800, 999999999]:
		items.append({"id": "ago %d" % s, "in": {"secs": s}, "out": Records.ago(s)})
	for k in 100:
		var s := g.randi_range(0, 400000)
		items.append({"id": "ago#%d" % k, "in": {"secs": s}, "out": Records.ago(s)})
	w.write_case("ago", SRC, items)

	# fmt(def, v)
	items = []
	var vals := [0.0, 1.0, -1.0, 0.04, 0.05, 0.06, 0.949, 0.95, 1.5, 2.5, 7.999, 8.0, 8.0004, 8.002, 59.94, 59.95, 59.96, 60.0,
		61.25, 119.96, 3599.99, 12.04, 12.05, 12.25, 100.5, -0.5, -2.5, 1e6]
	var defs: Array = [{}, {"fmt": "time"}, {"fmt": "int", "prefix": "$"}, {"suffix": " kills"},
		{"fmt": "time", "prefix": "~", "suffix": "!"}, {"names": {8: "THE ROOF", 0: "GROUND", -1: "NONE"}, "suffix": " F"},
		{"names": {"8": "STR KEY"}, "fmt": "time"}]
	for di in defs.size():
		for v in vals:
			items.append({"id": "fmt d%d v=%s" % [di, v], "in": {"def": _to_json({"d": defs[di]}).d, "v": v}, "out": Records.fmt(defs[di], v)})
	for k in 200:
		var d: Dictionary = defs[k % defs.size()]
		var v := snappedf(g.randf_range(-10.0, 500.0), [0.001, 0.01, 0.1, 1.0][k % 4])
		items.append({"id": "fmt#%d" % k, "in": {"def": _to_json({"d": d}).d, "v": v}, "out": Records.fmt(d, v)})
	w.write_case("fmt", SRC, items)

	# sequences
	items = []
	var k := 0
	var tries := 0
	while k < 90:
		var gs := RandomNumberGenerator.new()
		gs.seed = 9000 + k
		var t0 := int(Time.get_unix_time_from_system())
		var it := _sequence(gs, k)
		var t1 := int(Time.get_unix_time_from_system())
		tries += 1
		if t0 != t1:
			continue   # crossed a second: run the same sequence (same seed) again
		items.append(_norm(it, t0))
		k += 1
	w.write_case("sequences", SRC, items)

	_wipe()
	Net.lab = saved_lab
	Net.players = saved_players
	Net._wallets = saved_wallets


func _sequence(g: RandomNumberGenerator, k: int) -> Dictionary:
	_wipe()
	var mode: String = MODES[k % MODES.size()] if k % 3 == 0 else ["kart_race", "paintball", "deadline"][k % 3]
	var mid := Records.clean_id(mode)
	var people: Array = []
	for i in g.randi_range(0, 6) if k != 0 else 0:
		people.append(i + 1)
	var bots: Array = [901, 902] if g.randf() < 0.4 else []
	var nowallet: Array = [7] if g.randf() < 0.3 else []
	Net.players = {}
	Net._wallets = {}
	for pid in people + nowallet:
		Net.players[pid] = {"name": "P%d" % pid}
	for pid in people:
		Net._wallets[pid] = {"key": "key%d" % (pid % 5)} if k % 11 == 7 else {"key": "key%d" % pid}   # (some share a key)
	for pid in bots:
		Net.players[pid] = {"name": "Bot %d" % pid, "bot": true}
	# a file already there (as JSON text), a broken one, or only the .tmp
	var pre := {}
	var pre_kind := g.randi_range(0, 5)
	if pre_kind >= 3 and mid != "":
		var players := {}
		for j in g.randi_range(1, 4):
			var key := "key%d" % g.randi_range(1, 8)
			players[key] = {"name": "Old %s" % key, "s": {
				"wins": {"v": g.randi_range(0, 9), "note": "", "t": 1000 + j},
				"lap": {"v": snappedf(g.randf_range(30.0, 90.0), 0.01), "note": "OLD", "t": 2000 + j}}}
		var d := {"v": 1, "defs": {"wins": Records.GENERIC.wins, "lap": {"label": "Fastest lap", "fmt": "time", "low": true, "order": 0}},
			"players": players}   # (no last_mvp: its "ago" would depend on the real clock)
		var name := mid + ".json" if pre_kind != 5 else mid + ".json.tmp"
		pre[name] = JSON.stringify(d, " ")
	# (a broken file is not exported: Godot's JSON parser prints an ERROR line; the C# tests check the .bad rename)
	var dir := Records.dir()
	DirAccess.make_dir_recursive_absolute(dir)
	for fn in pre:
		var f := FileAccess.open(dir + fn, FileAccess.WRITE)
		f.store_string(pre[fn])
		f.close()

	var ops: Array = []
	var game := FakeGame.new()
	game.mode_id = mode
	Records.match_start(mode)
	ops.append(["start"])
	var present: Array = people.duplicate()
	for j in g.randi_range(1, 4):
		var r := g.randf()
		if r < 0.2 and not present.is_empty():
			var pid: int = present[g.randi_range(0, present.size() - 1)]
			Records.remember(pid)
			Net.players.erase(pid)
			Net._wallets.erase(pid)
			present.erase(pid)
			ops.append(["leave", pid])
		elif r < 0.4:
			var fm := FakeMode.new()
			for n in g.randi_range(1, 2):
				fm.stats["s%d" % n] = _stat(g, people + bots + nowallet, n + j)
			Records.record_stats(game, fm)
			ops.append(["stats", _to_json(fm.stats)])
		else:
			var card := _card(g, people + nowallet, bots)
			var with_stats := g.randf() < 0.6
			var fm2 = FakeMode.new() if with_stats else FakeModeNoStats.new()
			if with_stats and g.randf() < 0.8:
				for n in g.randi_range(1, 3):
					fm2.stats["st%d" % n] = _stat(g, people + bots + nowallet, n)
			Records.record_match(game, fm2, card)
			var st := _to_json(fm2.stats) if with_stats else {}
			ops.append(["match", card, st, with_stats])
	var files: Array = Array(DirAccess.get_files_at(dir))
	files.sort()
	var file_json = null
	var ff := FileAccess.open(dir + mid + ".json", FileAccess.READ) if mid != "" else null
	if ff != null:
		file_json = JSON.parse_string(ff.get_as_text())
	var summaries: Array = []
	for q in [[1, ""], [2, "alley"], [3, "beach"], [901, ""]]:
		summaries.append(Records.summary(mode, q[0], q[1]))
	var players_in := {}
	for pid in people + nowallet + bots:
		players_in[str(pid)] = {"name": str(Net.players.get(pid, {"name": "P%d" % pid}).name) if pid < 900 else "Bot %d" % pid,
			"key": str(Net._wallets.get(pid, {}).get("key", "")) if pid in people else "", "bot": pid >= 900}
	# the starting keys (before anyone left)
	for pid in people:
		players_in[str(pid)]["key"] = "key%d" % (pid % 5) if k % 11 == 7 else "key%d" % pid
	return {"id": "seq#%d %s" % [k, mode], "in": {"mode": mode, "players": players_in, "files": pre, "ops": ops},
		"out": {"data": Records.data(mode) if mid != "" else {}, "file": file_json, "files": files, "summaries": summaries}}
