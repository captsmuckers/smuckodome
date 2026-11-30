extends Node
## ./lab.sh music_pick (in the lobby): the music picks (scripts/music.gd).
##   every mode (built-in and add-on) resolves to a known set whose folder has tracks; every music file
##   has a credits row in audio/CREDITS.txt and every row a file (Settings > Credits reads it);
##   a shuffled playlist never plays a track twice in a row (also across reshuffles) and plays them all;
##   the lobby asks for the yard music, going down to SMUCKO'S asks for the casino set, back up the yard;
##   Audio's static calls are safe with no audio device (headless).

const Music = preload("res://scripts/music.gd")
const Audio = preload("res://scripts/audio.gd")
const Registry = preload("res://scripts/registry.gd")
const Credits = preload("res://scripts/ui/credits.gd")
const L = preload("res://scripts/lobby/casino/layout.gd")

var t := 0.0
var _prev := 0.0
var m := {}
var fails: Array = []


func _process(dt: float) -> void:
	var game = get_node_or_null("/root/Main/Game")
	if game == null or game.mode == null or game.mode_id != "lobby":
		return
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	_prev = t
	t += dt
	if at(0.5):
		_static_checks(game)
		m["start"] = Audio.requested
		if Audio.requested != "lobby":
			fails.append("lobby start asked for %s" % Audio.requested)
		game.mode.respawn(me, L.at(L.ARRIVE))
	elif at(1.2):
		m["in_casino"] = Audio.requested
		if Audio.requested != "casino":
			fails.append("inside the casino asked for %s" % Audio.requested)
		game.mode.respawn(me, L.OUTSIDE)
	elif at(1.9):
		m["back_up"] = Audio.requested
		if Audio.requested != "lobby":
			fails.append("back in the yard asked for %s" % Audio.requested)
		Audio.music("racing")   # no device: must be a no-op
		Audio.music("")
		Audio.music("round")    # (old name, Lawn Chairs)
		m["alias"] = Audio.requested
		if Audio.requested != "party":
			fails.append("round is not party")
		_player_checks()
		m["fails"] = fails
		m["ok"] = fails.is_empty() and m.has("tracks") and m.has("played")
		print("LAB music_pick %s" % JSON.stringify(m))
		get_tree().quit()


func at(sec: float) -> bool:
	return _prev < sec and t >= sec


func _static_checks(game) -> void:
	# 1. every mode -> a set with tracks
	var ids: Array = game.MODES.keys() + Registry.ids()
	var used := {}
	for id in ids:
		var own := ""
		var sc = game.mode_script(id)
		if sc != null:
			for pr in sc.get_script_property_list():
				if pr.name == "music":
					own = str(sc.get_property_default_value("music"))
		var s: String = Music.canon(own) if own != "" else Music.set_for(id)
		used[id] = s
		if not Music.SETS.has(s):
			fails.append("%s: unknown set %s" % [id, s])
		elif Audio.load_event(Music.folder(s)).is_empty():
			fails.append("%s: set %s has no tracks" % [id, s])
	m["modes"] = used.size()
	var per := {}
	for id in used:
		per[used[id]] = per.get(used[id], 0) + 1
	m["per_set"] = per
	# 2. tracks <-> credits
	var rows := {}
	for r in Credits.music_rows():
		rows[str(r.file)] = r
		if str(r.title) == "" or str(r.author) == "" or not str(r.url).begins_with("http") or not str(r.licence_url).begins_with("http"):
			fails.append("credits row incomplete: %s" % r.file)
	var files := 0
	var counts := {}
	for s in Music.SETS:
		var dir := Music.folder(s)
		var d := DirAccess.open("res://audio/" + dir)
		if d == null:
			fails.append("no folder for set %s" % s)
			continue
		var names := {}
		for f in d.get_files():
			var n := f.trim_suffix(".import").trim_suffix(".remap")
			if n.ends_with(".ogg"):
				names[n] = true
		counts[s] = names.size()
		var need := 1 if s in ["menu", "results"] else 3
		if names.size() < need:
			fails.append("set %s has %d tracks (< %d)" % [s, names.size(), need])
		if Audio.load_event(dir).size() != names.size():
			fails.append("set %s: %d files but %d load" % [s, names.size(), Audio.load_event(dir).size()])
		for n in names:
			files += 1
			if not rows.has(dir + "/" + n):
				fails.append("no credits row for %s/%s" % [dir, n])
	for f in rows:
		if not FileAccess.file_exists("res://audio/" + str(f)) and not FileAccess.file_exists("res://audio/" + str(f) + ".import"):
			fails.append("credits row without a file: %s" % f)
	m["tracks"] = files
	m["per_set_tracks"] = counts
	# 3. shuffle: never the same twice in a row, all played
	var rng := RandomNumberGenerator.new()
	rng.seed = 7
	for n in [1, 2, 3, 5, 9]:
		var last := -1
		var seen := {}
		var order: Array = []
		for k in 400:
			if order.is_empty():
				order = Music.shuffle(n, last, rng)
			var idx: int = order.pop_front()
			if n > 1 and idx == last:
				fails.append("shuffle(%d) repeated %d" % [n, idx])
				break
			seen[idx] = true
			last = idx
		if seen.size() != n:
			fails.append("shuffle(%d) played %d of them" % [n, seen.size()])
	# 4. loops repeat to about LOOP_PLAY, songs play once
	if absf(Music.play_time(12.0) - 84.0) > 0.01 or Music.play_time(150.0) != 150.0:
		fails.append("play_time %.1f %.1f" % [Music.play_time(12.0), Music.play_time(150.0)])


## The playlist player itself on a headless copy of Audio (no device; stepped by hand, 0.25 s a step).
func _player_checks() -> void:
	var a: Node = Audio.new()
	add_child(a)
	a.set_process(false)
	a.make_music_players()
	a._play_music("lobby")
	var seq: Array = [a._mlast]
	var quiet := 0.0
	for k in 4000:   # 1000 s
		a.music_step(0.25)
		if a._mgap >= 0.0:
			quiet += 0.25
		if a._mlast != seq[-1]:
			seq.append(a._mlast)
	m["played"] = seq.size()
	m["quiet_s"] = quiet
	for k in range(1, seq.size()):
		if seq[k] == seq[k - 1]:
			fails.append("lobby played %d twice in a row" % seq[k])
	if seq.size() < 6:
		fails.append("lobby only played %d tracks in 1000 s" % seq.size())
	if quiet < 4.0 * (seq.size() - 1):
		fails.append("no quiet gaps between lobby tracks (%.1f s)" % quiet)
	# crossfade to the casino: the old player fades, the new one plays; "" stops both at once
	var yard_last: int = a._mlast
	a._play_music("casino")
	m["casino_playing"] = a._mp[a._mcur].playing and a._music_name == "casino"
	if not m.casino_playing:
		fails.append("casino set did not start")
	a._play_music("casino")   # asked again every frame: no restart
	a.music_step(0.25)
	a._play_music("lobby")    # back up the stairs: a different yard track than the one before
	if a._mlast == yard_last:
		fails.append("back from the casino replayed yard track %d" % yard_last)
	a._play_music("results")
	if a._mleft != INF:
		fails.append("results sting would repeat")
	a._play_music("")
	if a._mp[0].playing or a._mp[1].playing:
		fails.append("music(\"\") did not stop at once")
	a.queue_free()
