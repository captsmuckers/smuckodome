extends Node
## BOTS ON / OFF labs (scripts/bots.gd; ./lab.sh bots_<mode>, bots_off_<mode>). The host plays alone (peer 1,
## idle), with short clocks (Net.short_rounds, no pre-game).
##   bots_<mode>:     bots appear (bodies that aren't people), they move (one of them > 1.5 m), and the
##                    match ends (the results card) within the time limit. Long games (LONG_OK: lanes / MOBA
##                    with no short clock) only need the first two.
##   bots_off_<mode>: no bot body ever appears in 25 s.
##   bots_box (lobby): the yard's BOTS box through the real world-button path: the host presses OFF (the
##                    setting, the LED and the vote's player range follow), a guest's ON is refused, the host's
##                    ON turns it back on.
## Prints LAB <name> {...}; "FAIL" lists what went wrong.

const Bots = preload("res://scripts/bots.gd")
const LONG_OK := ["ltw", "tltw", "lunch", "kart"]   # (no 15 s clock: a race / a tower war / a MOBA)
const END_BY := 225.0   # (lab.sh gives most labs 240 s; bots_deadline and the long ones 300)

var game
var m := {}
var _t := 0.0
var _off := false
var _start := {}        # pid -> where it was at 4 s
var _moved := 0.0
var _most := 0
var _done := false


func _ready() -> void:
	_off = Net.lab.begins_with("bots_off")
	m["setting"] = Bots.setting
	m["mode"] = game.mode_id if game != null else ""
	# (Net.short_rounds cut every clock to 15 s; the long games' first phase - hero / race pick - is longer)
	if game != null and LONG_OK.has(game.mode_id) and float(game.mode.get("time_left")) > 0.0:
		game.mode.time_left = 600.0


func _bots_now() -> Array:
	var out: Array = []
	for pid in game.players_by_peer:
		var b = game.players_by_peer[pid]
		if b != null and is_instance_valid(b) and not Net.players.has(pid):
			out.append(pid)
	return out


func _physics_process(dt: float) -> void:
	if _done or game == null or game.mode == null:
		return
	_t += dt
	if Net.lab == "bots_box":
		_box()
		return
	var st := str(game.get("_state"))
	if game.mode_id == "lobby":
		m["ended_s"] = snappedf(_t, 0.1)
		_finish()   # (the match ended and the lobby loaded before we looked)
		return
	var bots := _bots_now()
	_most = maxi(_most, bots.size())
	if _off:
		if _t > 25.0:
			_finish()
		return
	if _t > 4.0:
		for pid in bots:
			if not _start.has(pid):   # (a bot that came later: a paintball round's filler, a bot yard's body)
				_start[pid] = (game.players_by_peer[pid] as Node3D).global_position
		for pid in _start:
			var b = game.players_by_peer.get(pid)
			if b != null and is_instance_valid(b):
				_moved = maxf(_moved, Vector2(b.global_position.x - _start[pid].x, b.global_position.z - _start[pid].z).length())
	if st == "results":
		m["ended_s"] = snappedf(_t, 0.1)
		_finish()
	elif _t > END_BY or (LONG_OK.has(game.mode_id) and ((_t > 60.0 and _moved >= 3.0) or _t > 150.0)):
		_finish()


func _finish() -> void:
	if _done:
		return
	_done = true
	var fails: Array = []
	m["bots_max"] = _most
	if _off:
		if _most > 0:
			fails.append("bots appeared with BOTS OFF (%d)" % _most)
	else:
		m["moved_m"] = snappedf(_moved, 0.01)
		m["fillers"] = Bots.fillers().size()
		if _most == 0:
			fails.append("no bots")
		if _moved < 1.5:
			fails.append("bots didn't move (%.2f m)" % _moved)
		if not m.has("ended_s") and not LONG_OK.has(str(m.mode)):
			fails.append("the match didn't end in %d s" % int(END_BY))
	if not fails.is_empty():
		m["FAIL"] = "; ".join(PackedStringArray(fails))
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	get_tree().quit()


var _box_step := 0
const GUEST := 901


func _box() -> void:
	var lob = game.mode
	if not game.players_by_peer.has(1) or _t < 1.0:
		return
	var B = lob.buttons
	var at: Vector3 = lob.bots_board.SPOT + Vector3(0.6, 0.9, 1.4)
	match _box_step:
		0:
			Net.players[GUEST] = {"name": "Guest", "color": Color.GRAY, "seq": 999}
			game.spawn_player(GUEST)
			lob.respawn(game.players_by_peer[1], at)
			_box_step = 1
		1:
			if _t < 2.0:
				return
			lob.respawn(game.players_by_peer[GUEST], at + Vector3(0.6, 0, 0))
			m["start_on"] = Bots.on()
			m["host_off"] = B.press(1, "bots", "off")
			m["after_off"] = Bots.setting
			m["led_off"] = str(B._srv_led.get("bots|state", ["?"])[0])
			m["solo_tug_fits_off"] = lob.fits("tug", 1)
			_box_step = 2
		2:
			if _t < 3.0:
				return
			m["guest_on"] = B.press(GUEST, "bots", "on")
			m["after_guest"] = Bots.setting
			_box_step = 3
		3:
			if _t < 4.0:
				return
			m["host_on"] = B.press(1, "bots", "on")
			m["after_on"] = Bots.setting
			m["led_on"] = str(B._srv_led.get("bots|state", ["?"])[0])
			m["solo_tug_fits_on"] = lob.fits("tug", 1)
			# the API the pre-match screen will use (Net.bots_mode / set_bots_mode_by, Bots.set_match_override)
			m["api_guest"] = Net.set_bots_mode_by(GUEST, "off")
			m["api_mode"] = Net.bots_mode
			Bots.set_match_override("off")
			m["override_off"] = Bots.on()
			Bots.set_match_override("")
			m["override_cleared"] = Bots.on()
			var ok: bool = m.start_on and m.host_off == "" and m.after_off == "off" and m.led_off == "BOTS OFF" \
				and not m.solo_tug_fits_off and m.guest_on != "" and m.after_guest == "off" and m.host_on == "" \
				and m.after_on == "on" and m.led_on == "BOTS ON" and m.solo_tug_fits_on and m.api_guest == "host" \
				and m.api_mode == "on" and not m.override_off and m.override_cleared
			if not ok:
				m["FAIL"] = "the BOTS box"
			Net.players.erase(GUEST)
			_done = true
			print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
			get_tree().quit()
