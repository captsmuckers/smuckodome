extends Node
## ./lab.sh records (paintball): the records store (scripts/records.gd) end to end on the server.
##   Two fake people with wallet keys + the host play a paintball match that ends through game.finish_match:
##   personal bests (paintball's records_stats: outs, hits), WINS / MVP / PLAYED, the server tables, the last
##   MVP; the file is read back from disk (a restart), and from the temp file when a swap was cut short; Ann
##   reconnects with a new peer id and the same key and keeps her bests; a late joiner gets an empty personal
##   list; a worse value never replaces a best, a better one does; Net.request_records reaches the host.
##   Dee leaves before the results: her best still counts (the key remembered when she left); an unreadable file
##   is kept as .bad, not written over; a request for a made-up mode id gets nothing, and a second request in
##   the same second waits its turn.

const Records = preload("res://scripts/records.gd")

var game
var _t := 0.0
var _phase := 0
var _m := {}
var _ok := true


func _check(key: String, got, want) -> void:
	var good: bool = got == want
	_m[key] = got if good else "%s (want %s)" % [str(got), str(want)]
	_ok = _ok and good


func _fake(pid: int, nm: String, key: String) -> void:
	Net.players[pid] = {"name": nm, "color": Color.ORANGE, "seq": pid, "look": "", "outfit": {}}
	Records.lab_keys[pid] = key   # (not a wallet: the server would send it to a peer that isn't there)


func _process(dt: float) -> void:
	if game == null or game.mode == null:
		return
	_t += dt
	if _phase == 0 and _t > 1.2:
		_phase = 1
		Records.wipe()
		_fake(901, "Ann", "lab_key_ann")
		_fake(902, "Bob", "lab_key_bob")
		for pid in [901, 902]:
			game.spawn_player(pid)
		_fake(903, "Dee", "lab_key_dee")   # Dee leaves before the results (Net's disconnect: Records.remember)
		Records.remember(903)
		Net.players.erase(903)
		Records.lab_keys.erase(903)
		var m = game.mode
		m.outs_by = {901: 5, 902: 2, 1: 3, 903: 1}
		m.tags = {901: 9, 902: 12}
		m.play_time = {1: 200.0, 901: 210.0, 902: 220.0}
	elif _phase == 1 and _t > 2.0:
		_phase = 2
		game.finish_match()
	elif _phase == 2 and _t > 3.0:
		_phase = 3
		_verify()


func _row(list: Array, id: String) -> Dictionary:
	for e in list:
		if str(e.id) == id:
			return e
	return {}


func _verify() -> void:
	var s := Records.summary("paintball", 901)
	var outs := _row(s.personal, "outs")
	_check("ann_outs", str(outs.get("value", "")), "5 outs")
	_check("ann_outs_rank", int(outs.get("rank", 0)), 1)
	_check("ann_played", str(_row(s.personal, "played").get("value", "")), "1")
	_check("ann_hits_rank", int(_row(s.personal, "hits").get("rank", 0)), 2)
	var top: Dictionary = _row(s.server, "outs")
	_check("top_outs", (top.get("rows", []) as Array).map(func(r): return [r.name, r.value, r.you]),
		[["Ann", "5 outs", true], ["Lab", "3 outs", false], ["Bob", "2 outs", false], ["Dee", "1 outs", false]])
	_check("mvp_set", str(s.last_mvp.get("name", "")) != "" and str(s.last_mvp.get("ago", "")) == "just now", true)
	_check("order", s.personal.map(func(e): return e.id).slice(0, 2), ["outs", "hits"])
	var played := 0
	for e in _row(s.server, "played").get("rows", []):
		played += int(e.value)
	_check("played_all", played, 3)
	# the host on the wire path (the host's request answers at once)
	Net.records.erase("paintball")
	Net.request_records("paintball")
	_check("host_request", Net.records.has("paintball") and str(_row(Net.records.paintball.personal, "outs").get("value", "")) == "3 outs", true)
	# a restart: read back from disk
	Records.forget()
	_check("after_restart", Records.summary("paintball", 901) == s, true)
	# a save cut short between removing the old file and renaming the new one: the temp file is read
	var path := Records.dir() + "paintball.json"
	DirAccess.rename_absolute(path, path + ".tmp")
	Records.forget()
	_check("from_tmp", Records.summary("paintball", 901) == s, true)
	Records.save("paintball")
	_check("saved_again", FileAccess.file_exists(path) and not FileAccess.file_exists(path + ".tmp"), true)
	# Ann reconnects (new peer id, same wallet key); a late joiner has no records yet
	Net.players.erase(901)
	Records.lab_keys.erase(901)
	_fake(911, "Ann", "lab_key_ann")
	_fake(912, "Cy", "lab_key_cy")
	var s2 := Records.summary("paintball", 911)
	_check("reconnect_same", s2.personal == s.personal and not s2.personal.is_empty(), true)
	_check("late_empty", Records.summary("paintball", 912).personal, [])
	# no wallet (a bot): nothing personal
	_check("bot_empty", Records.summary("paintball", 950).personal, [])
	# a worse value never replaces a best; a better one does
	var m = game.mode
	m.outs_by = {911: 3, 902: 7}
	m.tags = {}
	Records.record_stats(game, m)
	var s3 := Records.summary("paintball", 911)
	_check("worse_kept", str(_row(s3.personal, "outs").get("value", "")), "5 outs")
	_check("ann_now_2nd", int(_row(s3.personal, "outs").get("rank", 0)), 2)
	_check("bob_better", str(_row(Records.summary("paintball", 902).personal, "outs").get("value", "")), "7 outs")
	# formatting
	_check("fmt_time", [Records.fmt({"fmt": "time"}, 41.23), Records.fmt({"fmt": "time"}, 83.4)], ["41.2 s", "1:23.4"])
	_check("fmt_names", Records.fmt({"fmt": "int", "prefix": "FLOOR ", "names": {"8": "THE ROOF"}}, 8.0), "THE ROOF")
	_check("clean_id", Records.clean_id("../../etc/x"), "etcx")
	# an unreadable file: kept aside as .bad, the next save doesn't write over it
	var kp := Records.dir() + "kart.json"
	DirAccess.remove_absolute(kp + ".bad")
	var f := FileAccess.open(kp, FileAccess.WRITE)
	f.store_string("{not json")
	f.close()
	Records.forget()
	Records.data("kart")
	Records.save("kart")
	var bad := FileAccess.get_file_as_string(kp + ".bad")
	_check("bad_kept", bad == "{not json" and FileAccess.file_exists(kp), true)
	# requests: a made-up mode id gets nothing (no cache entry); one answer per peer per second
	Records.forget()
	Net._records_asked.erase(912)
	Net._records_late.erase(912)
	Net.records_ask_from(912, "no_such_game", "")
	_check("bogus_ignored", not Net._records_asked.has(912) and not Records._cache.has("no_such_game"), true)
	Net.records_ask_from(912, "paintball", "")
	var first := Net._records_asked.has(912) and not Net._records_late.has(912)
	Net.records_ask_from(912, "paintball", "")
	_check("rate_limited", first and Net._records_late.has(912), true)
	for pid in [902, 911, 912]:
		Net.players.erase(pid)
		Records.lab_keys.erase(pid)
	_m["ok"] = _ok
	print("LAB %s %s" % [Net.lab, JSON.stringify(_m)])
	game.get_tree().quit()
