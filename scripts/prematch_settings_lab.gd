extends RefCounted
## Labs for the pre-match SETTINGS (scripts/prematch_settings.gd, scripts/prematch_store.gd), run in Backyard
## Paintball (lab.sh prematch_settings_*). The reject and fit labs add the lab's own rows to paintball's schema
## (PrematchSettings.lab_schema: ROUNDS, an int FLOORS, a TYPE + a TEAM SIZE that only shows for teams, a BIG
## row that needs 6+) next to the real MAP and BOTS rows.
##   prematch_settings_sync: a real --join client (no --bot) readies; the host sets BOTS OFF: the server's value
##     and mode.setting("bots") change, the client stays READY (nobody is un-readied), the client's HUD shows
##     BOTS OFF and the map vote's leader; the host starts: the level reloads once for the BOTS change, the match
##     runs with bots off.
##   prematch_settings_reject: a guest can't change a host row or lock the map, unknown rows / bad values / an
##     int off its step / a hidden row / an unfit value are refused and nothing changes; votable MAP takes a
##     guest's vote; --set= and the old flags parse into rows (unknown ones dropped).
##   prematch_settings_remember: the host's change is kept in the server's prematch.cfg (per lab port here) and
##     comes back after a "restart"; a SEED is never kept; the DEFAULT MAP is the MAP row's remembered value;
##     RESET clears it; the one-time import of the host's old default maps (a guest's import is ignored, the
##     second import does nothing).
##   prematch_settings_fit: BIG (needs 6+) set with 6 people; two leave: it falls back to its default and
##     flashes "CHANGED: NEEDS 6+"; a map vote for a map that no longer suits is dropped; the choices list
##     greys BIG with its reason.

const S = preload("res://scripts/prematch_settings.gd")

var pg   # scripts/prematch.gd
var game
var clock := 0.0
var phase := 0
var log := {}
var _kids: Array = []
var _logs := {}
var _w0 := 0.0


func _init(p) -> void:
	pg = p
	game = p.game


static func lab_rows() -> Array:
	return [{"use": "map"}, {"use": "bots"}, {"use": "rounds"},
		{"id": "floors", "label": "FLOORS", "type": "int", "min": 6, "max": 14, "step": 4, "default": 10},
		{"id": "kind", "label": "TYPE", "type": "choice", "choices": [["ffa", "FREE-FOR-ALL"], ["teams", "TEAMS"]], "default": "ffa"},
		{"id": "team_size", "label": "TEAM SIZE", "type": "choice", "choices": [[2, "2v2"], [3, "3v3"]], "default": 2, "show_if": {"kind": "teams"}},
		{"id": "big", "label": "BIG", "type": "choice", "choices": [["small", "SMALL"], ["big", "BIG"]], "default": "small",
			"fits": func(v, n): return "NEEDS 6+" if str(v) == "big" and n < 6 else ""},
		{"use": "level"}]


func _stand_ins(n: int) -> void:
	for k in n:
		Net.players[901 + k] = {"name": "Stand%d" % k, "color": Color.GRAY, "seq": 100 + k}


func _lab_rows() -> void:
	S.lab_schema["paintball"] = lab_rows()
	S.clear_cache()
	pg.store.open("paintball", pg.roster().size())


func tick(dt: float) -> void:
	if phase == 99:
		return
	clock += dt
	match Net.lab:
		"prematch_settings_sync":
			_sync_lab()
		"prematch_settings_reject":
			_reject_lab()
		"prematch_settings_remember":
			_remember_lab()
		"prematch_settings_fit":
			_fit_lab()
	if clock > 150.0 and Net.lab != "prematch_settings_sync":
		finish(false)


## The pre-match ended (a switch is on its way, or the match started).
func went() -> void:
	if Net.lab == "prematch_settings_sync" and phase == 3:
		log["switching"] = pg.switching
		if not pg.switching:
			phase = 4


# ------------------------------------------------------------------ sync (a real client)
func _sync_lab() -> void:
	var wall := Time.get_ticks_msec() / 1000.0
	if phase == 0 and game._state == "intro":
		phase = 1
		_w0 = wall
		log["rows"] = pg.store.rows().map(func(r): return r.id)
		log["start"] = pg.store.values.duplicate()
		_spawn("Sync")
	if phase == 1:
		pg.t = 60.0   # (hold the screen)
		pg.open_t = 0.0
		var pid := _pid("Sync")
		if pid != 0 and pg.ready.has(pid) and wall > _w0 + 1.0:
			phase = 2
			log["_w2"] = wall
			log["client_ready"] = true
			pg.ask(1, "set:bots:off")
			pg.ask(1, "set:map:site")
			log["value"] = pg.value("bots")
			log["mode_setting"] = game.mode.setting("bots")
			log["client_ready_after"] = pg.ready.has(pid)
	if phase == 2:
		pg.t = 60.0
		pg.open_t = 0.0
		var txt := _read("Sync")
		if txt.contains("PM_SET bots=off map=site"):
			phase = 3
			log["client_saw"] = true
			pg.ask(1, "start")
		elif wall > float(log._w2) + 30.0:
			log["client_tail"] = txt.right(500)
			finish(false)
	if phase == 4 and game._state == "play" and not pg.switching:
		phase = 5
		log["_w5"] = wall
	if phase == 5 and wall > float(log._w5) + 1.0:
		var txt := _read("Sync")
		log["bots_on"] = preload("res://scripts/bots.gd").on()
		log["play_setting"] = game.mode.setting("bots")
		log["reloaded"] = pg.switched_from != ""
		log["client_errors"] = txt.count("SCRIPT ERROR")
		_kill()
		finish(log.rows.has("map") and log.rows.has("bots") and str(log.start.bots) == "yard" and log.client_ready and log.value == "off"
			and log.mode_setting == "off" and log.client_ready_after and log.client_saw and not log.bots_on
			and log.play_setting == "off" and log.reloaded and log.client_errors == 0 and pg.cur_map() == "site")
	if phase >= 1 and phase < 5 and wall > _w0 + 120.0:
		log["client_tail"] = _read("Sync").right(500)
		_kill()
		finish(false)


static var _c_last := ""


## Client side (--lab=prematch_settings_client): READY once the screen is up; print what the settings say.
static func client_tick(h: Dictionary) -> void:
	var pm: Dictionary = h.get("prematch", {})
	var st: Dictionary = pm.get("set", {}).get("s", {})
	var line := "bots=%s map=%s" % [st.get("bots", "?"), st.get("map", "?")]
	if line != _c_last:
		_c_last = line
		print("PM_SET " + line)
	var me := Net.my_id()
	if not (pm.get("ready", []) as Array).has(me) and not pm.get("set", {}).get("v", {}).get("bots", "") == "off":
		var g = Engine.get_main_loop().root.get_node_or_null("Main/Game")
		if g != null:
			g.pregame_local("ready_on")


# ------------------------------------------------------------------ reject
func _reject_lab() -> void:
	if phase == 0 and game._state == "intro":
		phase = 1
		_stand_ins(3)
		_lab_rows()
		var st = pg.store
		var r := {}
		r["guest_bots"] = _ask(901, "set:bots:off")
		r["unknown"] = _ask(1, "set:nope:1")
		r["bad_value"] = _ask(1, "set:bots:maybe")
		r["off_step"] = _ask(1, "set:floors:9")
		r["on_step"] = _ask(1, "set:floors:14")
		r["over_max"] = _ask(1, "set:floors:18")
		r["hidden"] = _ask(1, "set:team_size:3")
		r["show"] = _ask(1, "set:kind:teams")
		r["shown"] = _ask(1, "set:team_size:3")
		r["unfit"] = _ask(1, "set:big:big")
		r["guest_map_unfit"] = _ask(901, "set:map:park")
		r["guest_map"] = _ask(901, "set:map:site")
		r["guest_lock"] = _ask(901, "lock:map")
		r["host_lock"] = _ask(1, "lock:map")
		r["guest_reset"] = _ask(901, "reset")
		r["seed"] = _ask(1, "set:level:41207")
		r["seed_bad"] = _ask(1, "set:level:abc")
		log["r"] = r
		log["values"] = {"bots": st.values.bots, "floors": st.values.floors, "team_size": st.values.team_size,
			"big": st.values.big, "level": st.values.level, "kind": st.values.kind}
		log["map_vote"] = str(pg.maps.votes.get(901, ""))
		log["lock"] = pg.maps.lock
		log["cmd_pb"] = S.cmdline("paintball", ["--set=bots=off", "--pb-map=site", "--set=nope=1", "--set=bots", "--set=floors=7"])
		S.lab_schema.erase("paintball")
		S.clear_cache()
		log["cmd_kart"] = S.cmdline("kart", ["--track=beach"])
		log["cmd_cup"] = S.cmdline("kart", ["--cup=cup_inferno"])
		log["cmd_bad"] = S.cmdline("kart", ["--track=moon"])
		var ok: bool = r.guest_bots.begins_with("reject: not the host") and r.unknown == "reject: unknown row" \
			and r.bad_value == "reject: bad value" and r.off_step == "reject: bad value" and r.on_step == "game" \
			and r.over_max == "reject: bad value" and r.hidden == "reject: hidden" and r.show == "game" and r.shown == "game" \
			and r.unfit.begins_with("reject: doesn't fit") and r.guest_map_unfit.begins_with("reject") and r.guest_map == "ok" \
			and r.guest_lock.begins_with("reject: not the host") and r.host_lock == "game" and r.guest_reset.begins_with("reject") \
			and r.seed == "game" and r.seed_bad == "reject: bad value" \
			and log.values == {"bots": "yard", "floors": 14, "team_size": 3, "big": "small", "level": 41207, "kind": "teams"} \
			and log.map_vote == "site" and log.lock != "" \
			and log.cmd_pb == {"bots": "off", "map": "site"} and log.cmd_kart == {"map": "beach"} \
			and log.cmd_cup == {"map": "cup_inferno"} and log.cmd_bad == {}
		finish(ok)


func _ask(pid: int, what: String) -> String:
	return str(pg.store.ask(pid, what, pg.editor(pid), pg.roster().size(), pg.cur_map()))


# ------------------------------------------------------------------ remember
func _remember_lab() -> void:
	if phase == 0 and game._state == "intro":
		phase = 1
		_stand_ins(1)
		DirAccess.remove_absolute(ProjectSettings.globalize_path(S.cfg_path()))
		S.reload_cfg()
		S.lab_schema["paintball"] = lab_rows()
		S.clear_cache()
		pg.store.open("paintball", pg.roster().size())
		var st = pg.store
		_ask(1, "set:bots:off")
		_ask(1, "set:floors:6")
		_ask(1, "set:level:41207")
		_ask(901, "set:rounds:5")   # (a guest: refused, so not kept)
		_ask(1, "default:map:site")
		S.reload_cfg()   # a server restart
		var back := S.resolve("paintball", 2)
		log["back"] = {"bots": back.bots, "floors": back.floors, "level": back.level, "rounds": back.rounds, "map": back.map}
		log["map_default"] = S.map_default("paintball")
		log["file"] = FileAccess.file_exists(S.cfg_path())
		_ask(1, "reset")
		log["after_reset"] = {"bots": st.values.bots, "floors": st.values.floors, "map": st.values.map}
		S.reload_cfg()
		log["remembered_after_reset"] = S.remembered("paintball")
		pg.ask(901, "import:" + JSON.stringify({"paintball": "culdesac"}))   # a guest: ignored
		log["guest_import"] = S.map_default("paintball")
		pg.ask(1, "import:" + JSON.stringify({"paintball": "culdesac", "kart": "beach", "nope": "x"}))
		log["import"] = [S.map_default("paintball"), S.map_default("kart")]
		var again := S.import_old({"paintball": "site"})
		log["import_again"] = again
		log["after_import"] = S.map_default("paintball")
		S.lab_schema.erase("paintball")
		S.clear_cache()
		DirAccess.remove_absolute(ProjectSettings.globalize_path(S.cfg_path()))
		S.reload_cfg()
		finish(log.back == {"bots": "off", "floors": 6, "level": -1, "rounds": 3, "map": "site"} and log.map_default == "site"
			and log.file and log.after_reset == {"bots": "yard", "floors": 10, "map": "rotation"}
			and log.remembered_after_reset.is_empty() and log.guest_import == "" and log.import == ["culdesac", "beach"]
			and log.import_again == [] and log.after_import == "culdesac")


# ------------------------------------------------------------------ fit
func _fit_lab() -> void:
	if phase == 0 and game._state == "intro":
		phase = 1
		_stand_ins(11)   # 12 people
		_lab_rows()
		log["_t"] = clock
	elif phase == 1 and clock > log._t + 0.3:
		phase = 2
		log["big_12"] = _ask(1, "set:big:big")
		log["mall_vote"] = _ask(902, "set:map:mall")
		log["choices_12"] = S.choices("paintball", S.row("paintball", "big"), 12).map(func(c): return c[2])
		for k in range(5, 11):
			Net.players.erase(901 + k)   # 12 -> 6
		log["_t"] = clock
	elif phase == 2 and clock > log._t + 0.3:
		phase = 3
		log["big_6"] = pg.store.values.big
		for k in range(3, 5):
			Net.players.erase(901 + k)   # 6 -> 4
		Net.players.erase(904)
		log["_t"] = clock
	elif phase == 3 and clock > log._t + 0.3:
		phase = 4
		var h: Dictionary = pg.hud().set
		log["big_4"] = pg.store.values.big
		log["flash"] = h.flash.get("big", "")
		log["mall_vote_after"] = str(pg.maps.votes.get(902, ""))
		log["choices_4"] = S.choices("paintball", S.row("paintball", "big"), 4).map(func(c): return c[2])
		log["np"] = h.np
		S.lab_schema.erase("paintball")
		S.clear_cache()
		finish(log.big_12 == "game" and log.mall_vote == "ok" and log.choices_12 == ["", ""] and log.big_6 == "big"
			and log.big_4 == "small" and log.flash == "CHANGED: NEEDS 6+" and log.mall_vote_after == ""
			and log.choices_4 == ["", "NEEDS 6+"] and log.np == 4)


# ------------------------------------------------------------------ real clients
func _spawn(nm: String) -> void:
	var path := ProjectSettings.globalize_path("user://lab_prematch%s_%s.log" % [Net.Wallet.lab_tag(), nm])
	DirAccess.remove_absolute(path)
	_logs[nm] = path
	var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=" + nm, "--lab=prematch_settings_client", "--mute"])
	var pid := OS.create_process(OS.get_executable_path(), args)
	if pid > 0:
		_kids.append(pid)


func _read(nm: String) -> String:
	var f := FileAccess.open(str(_logs.get(nm, "")), FileAccess.READ)
	return f.get_as_text() if f != null else ""


func _pid(nm: String) -> int:
	for pid in Net.players:
		if str(Net.players[pid].name) == nm:
			return pid
	return 0


func _kill() -> void:
	for k in _kids:
		OS.kill(k)
	_kids.clear()


func finish(ok: bool) -> void:
	if phase == 99:
		return
	phase = 99
	_kill()
	for k in log.keys():
		if str(k).begins_with("_"):
			log.erase(k)
	log["ok"] = ok
	print("LAB %s %s %s" % [Net.lab, "PASS" if ok else "FAIL", JSON.stringify(log)])
	game.get_tree().quit()
