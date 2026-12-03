extends RefCounted
## Round-machine labs (lab.sh round_* and knock_immune). They run inside a real round game (lab.sh mode_of
## picks one per format) with the game's round_tick switched off (round_mode.lab_quiet): the lab calls
## end_round itself and checks what the machine does. Prints "LAB <name> {...}" with "ok" and any "FAIL".
##   round_tie     FFA 1-1-0 after 3 rounds: a sudden-death round for the two tied (60% clock, others benched);
##                 its clock runs out on a tie: the one closest to the centre wins (overtime_pick)
##   round_share   FFA: nobody wins the sudden-death round either: the tied players share the match
##   round_teams   Teams 1-1: a sudden-death round with everyone instead of a draw
##   round_leave   1 vs All: a leaver is purged from round_wins/points/winners and recompute_target runs
##   round_points  1 vs All: 2 ITs from 8, IT win = 2 + helper 1, crowd win = 1, session-wide IT turns
##   round_freeze  countdown_freeze: no moving or slapping until GO, then both work
##   round_join    a mid-round joiner is benched (eliminated, not in everyone(), slaps don't knock) until the
##                 next round; a joiner during the countdown plays
##   knock_immune  player.gd KNOCK_IMMUNE: no stun-lock from repeated slaps

signal ticked

var rm
var m := {}
var fails: Array = []
var inp := {}        # peer -> input this lab holds every tick
var _done := false


func _init(mode) -> void:
	rm = mode


## Called by round_mode._next_round before round 1 (the host is in; the game's own bots too).
func start() -> void:
	rm.lab_quiet = true
	rm.round_time = 20.0
	match Net.lab:
		"round_points":
			rm.it_turns.clear()
			rm.it_turns["Lab"] = 5   # the host has been IT a lot this session: never picked here
			_bots(7)
		"round_teams":
			pass   # the game's filler bots make it 2 v 2
		_:
			_bots(3)
	_run()


func tick(_dt: float) -> void:
	for pid in inp:
		rm.game.inputs[pid] = inp[pid]
	ticked.emit()


func _bots(n: int) -> void:
	for k in n:
		_spawn(900 + k)


func _spawn(pid: int):
	var d: Dictionary = rm.spawn_data(pid)
	d.merge({"peer": pid, "name": "Bot%d" % (pid - 900), "color": Color.from_hsv(fmod(pid * 0.27, 1.0), 0.6, 0.9)})
	var p = rm.game.spawn("player", rm.spawn_point(pid, rm.players().size()) + Vector3.UP, d)
	rm.on_player_spawned(p)
	return p


func _p(pid: int):
	return rm.game.players_by_peer.get(pid)


func _check(what: String, ok: bool, got = null) -> void:
	m[what] = ok if got == null else got
	if not ok:
		fails.append("%s (got %s)" % [what, str(got)])


func _wait(secs: float) -> void:
	var t := 0.0
	while t < secs:
		await ticked
		t += 1.0 / 60.0


func _until(cond: Callable, max_s := 40.0) -> bool:
	var t := 0.0
	while not cond.call():
		if t > max_s:
			return false
		await ticked
		t += 1.0 / 60.0
	return true


func _until_phase(ph: String) -> bool:
	return await _until(func(): return rm.phase == ph)


## Wait for the next "play", end that round with these winners.
func _play_round(winners: Array) -> void:
	await _until_phase("play")
	rm.end_round(winners)



func _sorted(a: Array) -> Array:
	var b := a.duplicate()
	b.sort()
	return b


func _finish() -> void:
	if _done:
		return
	_done = true
	m["ok"] = fails.is_empty()
	if not fails.is_empty():
		m["FAIL"] = fails
	rm.lab_m = m
	rm.lab_report()


func _run() -> void:
	await ticked
	match Net.lab:
		"round_tie", "round_share":
			await _tie()
		"round_teams":
			await _teams()
		"round_leave":
			await _leave()
		"round_points":
			await _points()
		"round_freeze":
			await _freeze()
		"round_join":
			await _join()
		"knock_immune":
			await _knock()
	_finish()


# ------------------------------------------------------------------ scenarios

func _tie() -> void:
	await _play_round([1])
	await _play_round([900])
	await _play_round([])
	var ok := await _until(func(): return rm.phase == "countdown" and rm.sudden_death)
	_check("sudden_death_round", ok, rm.round_n)
	_check("round_n_4", rm.round_n == 4, rm.round_n)
	_check("only_tied_play", _sorted(rm.everyone()) == [1, 900], _sorted(rm.everyone()))
	_check("others_benched", _p(901).eliminated and _p(901).benched and _p(902).benched, [_p(901).eliminated, _p(902).benched])
	_check("sd_clock_60pc", absf(rm.round_left - rm.round_time * rm.SUDDEN_DEATH_TIME) < 0.1, rm.round_left)
	await _until_phase("play")
	if Net.lab == "round_share":
		rm.end_round([])
		await _until(func(): return rm.phase == "done")
		_check("tied_share", _sorted(rm.match_winners()) == [1, 900], rm.match_winners())
		_check("smoke_rule_ok", rm.match_winners().size() in [1, 2], rm.match_winners().size())
		return
	# Let the clock run out on a 2-way tie: the one nearer the middle takes it.
	rm._lab_tw = [1, 900]
	await _until(func(): return rm.round_left < 0.3)
	var c: Vector3 = rm.overtime_center()
	rm.respawn(_p(900), Vector3(c.x, _p(900).global_position.y, c.z))
	rm.respawn(_p(1), Vector3(c.x + 6.0, _p(1).global_position.y, c.z))
	await _until_phase("post")
	_check("timeout_tiebreak_centre", rm._last_winners == [900], rm._last_winners)
	await _until(func(): return rm.phase == "done")
	_check("match_winner", rm.match_winners() == [900], rm.match_winners())


func _teams() -> void:
	var t0: Array = rm.team_ids(0)
	var t1: Array = rm.team_ids(1)
	_check("two_teams", not t0.is_empty() and not t1.is_empty(), [t0.size(), t1.size()])
	await _play_round(t0)
	await _play_round(t1)
	await _play_round([])
	var ok := await _until(func(): return rm.phase == "countdown" and rm.sudden_death or rm.phase == "done")
	_check("sudden_death_not_draw", ok and rm.sudden_death and rm.phase != "done", rm.phase)
	_check("everyone_plays", rm.everyone().size() == t0.size() + t1.size(), rm.everyone().size())
	_check("sd_clock_60pc", absf(rm.round_left - rm.round_time * rm.SUDDEN_DEATH_TIME) < 0.1, rm.round_left)
	await _play_round(rm.team_ids(1))
	await _until(func(): return rm.phase == "done")
	_check("team_wins", rm.team_wins == [1, 2], rm.team_wins)
	_check("blue_wins", _sorted(rm.match_winners()) == _sorted(rm.team_ids(1)), rm.match_winners())


func _leave() -> void:
	await _until_phase("play")
	var crowd: Array = rm.crowd_ids()
	var leaver := 0
	for pid in crowd:
		if pid >= 900:
			leaver = pid
	rm.end_round(crowd)
	await _until_phase("play")
	var t_before = rm.get("target")
	rm.add_points(leaver, 3.0)
	if t_before != null:
		rm.set("target", 999)   # a sentinel: recompute_target must replace it (a flat formula may keep the old value)
	rm.game._on_player_left(leaver)
	await ticked
	_check("purged_round_points", not rm.round_points.has(leaver), rm.round_points)
	_check("purged_round_wins", not rm.round_wins.has(leaver), rm.round_wins)
	if t_before != null:
		var t_after := int(rm.get("target"))
		_check("target_recomputed", t_after != 999 and t_after <= int(t_before), [t_before, t_after])
	rm.end_round(crowd)   # a stale list with the leaver in it
	_check("winners_connected", not rm._last_winners.has(leaver), rm._last_winners)
	await _until(func(): return rm.phase == "done", 60.0)
	_check("match_winners_connected", not rm.match_winners().has(leaver) and not rm.match_winners().is_empty(), rm.match_winners())


func _points() -> void:
	# Round 1 is picked before the host has spawned (as in a real game): a warm-up.
	await _until_phase("play")
	var its0: Array = rm.it_ids().duplicate()
	rm.end_round([])
	await _until_phase("play")
	var its1: Array = rm.it_ids().duplicate()
	_check("two_its_from_8", its1.size() == 2 and rm.everyone().size() == 8, [its1.size(), rm.everyone().size()])
	_check("host_skipped", not its1.has(1), its1)
	var helper := 0
	for pid in rm.crowd_ids():
		if pid != 1:
			helper = pid
			break
	rm.credit_helper(helper)
	rm.end_round(its1)          # the IT wins: 2 each, the helper 1
	await _until_phase("play")
	var its2: Array = rm.it_ids().duplicate()
	var crowd2: Array = rm.crowd_ids()
	var fresh := its2.size() == 2 and not its2.has(1)
	for pid in its2:
		fresh = fresh and not its1.has(pid) and not its0.has(pid)
	_check("its_rotate_by_session_turns", fresh, [its0, its1, its2])
	rm.end_round(crowd2)        # the crowd wins: 1 each
	await _until(func(): return rm.phase == "done")
	var want := {}
	for pid in its1:
		want[pid] = want.get(pid, 0) + 2
	want[helper] = want.get(helper, 0) + 1
	for pid in crowd2:
		want[pid] = want.get(pid, 0) + 1
	var got := {}
	for pid in rm.round_wins:
		got[pid] = rm.round_wins[pid]
	_check("points", got == want, [got, want])
	var turns := 0
	var max_bot := 0
	for k in rm.it_turns:
		if k != "Lab":
			turns += int(rm.it_turns[k])
			max_bot = maxi(max_bot, int(rm.it_turns[k]))
	_check("session_turns", int(rm.it_turns.get("Lab", 0)) == 5 and max_bot == 1 and turns == its0.size() + 4, rm.it_turns)
	# 7 players: one IT.
	rm.game._on_player_left(906)
	rm._pick_its()
	_check("one_it_from_7", rm.everyone().size() == 7 and rm.it_ids().size() == 1, [rm.everyone().size(), rm.it_ids().size()])


func _freeze() -> void:
	await _until_phase("countdown")
	await ticked
	var me = _p(1)
	var at: Vector3 = me.global_position
	var slapped := false
	var k := 0
	_check("frozen_in_countdown", me.frozen and _p(900).frozen, me.frozen)
	while rm.phase == "countdown":
		k += 1
		inp[1] = {"m": Vector2(1, 0), "b": 4 if k % 2 == 0 else 0}
		slapped = slapped or me.slap_cd > 0.0
		await ticked
	var moved := Vector2(me.global_position.x - at.x, me.global_position.z - at.z).length()
	_check("no_move_in_countdown", moved < 0.3, snappedf(moved, 0.01))
	_check("no_slap_in_countdown", not slapped, slapped)
	at = me.global_position
	for i in 60:
		k += 1
		inp[1] = {"m": Vector2(1, 0), "b": 4 if k % 2 == 0 else 0}
		slapped = slapped or me.slap_cd > 0.0
		await ticked
	moved = Vector2(me.global_position.x - at.x, me.global_position.z - at.z).length()
	_check("moves_after_go", moved > 1.0, snappedf(moved, 0.01))
	_check("slaps_after_go", slapped, slapped)
	_check("unfrozen_after_go", not me.frozen and not _p(900).frozen, me.frozen)


func _join() -> void:
	await _until_phase("play")
	await _wait(0.5)
	rm._lab_joiners[950] = true   # joins like a person would (bots a game spawns itself just play)
	var j = _spawn(950)
	await ticked
	await ticked
	_check("joiner_benched", j.benched and j.eliminated, [j.benched, j.eliminated])
	_check("joiner_not_counted", not rm.everyone().has(950) and not rm.alive_ids().has(950), rm.everyone())
	# A benched slap doesn't knock a player.
	var me = _p(1)
	rm.respawn(me, Vector3(0, 30, 0))
	rm.respawn(j, Vector3(0, 30, 0.9))
	await ticked
	j.facing = Vector3(0, 0, -1)
	j.aim_flat = j.facing
	j._slap()
	_check("benched_slap_no_knock", me.knocked <= 0.0, me.knocked)
	rm.respawn(me, rm.spawn_point(1, 0) + Vector3.UP)
	rm.respawn(j, rm.spawn_point(950, 1) + Vector3.UP)
	rm.end_round([950, 900])
	_check("joiner_cant_win", rm._last_winners == [900], rm._last_winners)
	await _until_phase("countdown")
	await ticked
	_check("joiner_plays_next_round", not j.benched and not j.eliminated and rm.everyone().has(950), [j.benched, j.eliminated])
	rm._lab_joiners[951] = true
	var c = _spawn(951)
	await ticked
	_check("countdown_joiner_plays", rm.everyone().has(951) and not c.benched, rm.everyone())
	await _until_phase("play")
	await ticked
	_check("countdown_joiner_still_in", rm.everyone().has(951) and not c.benched, c.benched)


func _knock() -> void:
	await _until_phase("play")
	var a = _p(1)
	var b = _p(900)
	var spot := Vector3(0, 30, 0)
	var place := func():
		rm.respawn(a, spot)
		rm.respawn(b, spot + Vector3(0, 0, -0.9))
		a.facing = Vector3(0, 0, -1)
		a.aim_flat = a.facing
	# A platform high above the level so nothing else is in the way.
	var floor_body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(8, 0.5, 8)
	cs.shape = bs
	floor_body.add_child(cs)
	rm.add_child(floor_body)
	floor_body.global_position = spot + Vector3(0, -1.2, 0)
	place.call()
	await _wait(0.3)
	place.call()
	await ticked
	a._slap()
	_check("first_slap_knocks", b.knocked > 0.7, snappedf(b.knocked, 0.01))
	await _wait(0.4)
	a.slap_cd = 0.0
	place.call()
	await ticked
	a._slap()
	_check("no_extend_while_down", b.knocked < 0.5, snappedf(b.knocked, 0.01))
	await _until(func(): return b.knocked <= 0.0, 3.0)
	await ticked
	_check("immune_after", b.slap_immune > 0.9, snappedf(b.slap_immune, 0.01))
	a.slap_cd = 0.0
	place.call()
	await ticked
	a._slap()
	await ticked
	_check("immune_no_knock", b.knocked <= 0.0, snappedf(b.knocked, 0.01))
	_check("immune_still_shoved", Vector2(b.linear_velocity.x, b.linear_velocity.z).length() > 2.0, snappedf(b.linear_velocity.length(), 0.01))
	await _wait(1.1)
	a.slap_cd = 0.0
	place.call()
	await ticked
	a._slap()
	_check("knocks_again_after_1s", b.knocked > 0.7, snappedf(b.knocked, 0.01))
