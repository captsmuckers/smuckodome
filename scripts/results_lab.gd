extends Node
## The results card (scripts/results.gd -> scripts/ui/results_card.gd): labs and staged screenshots.
##   ./lab.sh results_card          (lobby) 8 players FFA: a known award set, then the real end of match
##                                  (game.finish_match: match_pay, the wallets, the party ledger). The card's
##                                  names, places, MVP and Smuckbucks must match what the server paid
##                                  (Net.last_pay, Wallet.earnings, the host's real wallet); the HUD widget
##                                  shows the same rows; the "+N Smuckbucks" toast stays off the card; a viewer
##                                  who didn't play sees WATCHING
##   results_card_teams             6 v 6: the team layout, BLUE WINS, the score, one MVP per team
##   results_card_16                16 players: everyone on the card, and it fits a 1280x720 screen
##   results_card_coop              Co-op: NAILED IT!, everyone who made it shares the win
##   results_card_rounds            (lawn_chairs) a best-of-3: places by rounds won, ROUNDS pips
##   results_card_early             the host ends the match: MATCH ENDED EARLY, no rows, no pay
## Screenshots: --results-shot=ffa|teams|16|coop|rounds|early (any mode; with --screenshot / --shot-delay)
## stages the same thing on screen and leaves it up (fake players get the pay they would have earned).

const Wallet = preload("res://scripts/wallet.gd")

var game
var variant := ""
var shot := false
var _t := 0.0
var _phase := 0
var _m := {}
var _ok := true
var _coins_before := -1
var _fakes: Array = []

const NAMES := ["Ann", "Bob", "Cat", "Dee", "Eli", "Fay", "Gus", "Hal", "Ivy", "Jo", "Kip", "Lou", "Max", "Nan", "Oz", "Pip"]


func _check(key: String, got, want) -> void:
	var good: bool = got == want
	_m[key] = got if good else "%s (want %s)" % [str(got), str(want)]
	_ok = _ok and good


func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--results-shot="):
			variant = str(a).substr(15)
			shot = true
	if not shot:
		variant = Net.lab.trim_prefix("results_card").trim_prefix("_")
		if variant == "":
			variant = "ffa"


func _process(dt: float) -> void:
	if game == null or game.mode == null:
		return
	_t += dt
	if _phase == 0 and _t > 1.2:
		_phase = 1
		_stage()
	elif _phase == 1 and _t > 2.0:
		_phase = 2
		_end()
	elif _phase == 2 and _t > 3.6 and not shot:
		_phase = 3
		_verify()


func _count() -> int:
	match variant:
		"teams": return 12
		"16": return 16
		"coop", "rounds": return 6
		"early": return 4
	return 8


## Fake players (Net.players + a body each), the teams, and a known award set with known play times.
func _stage() -> void:
	var m = game.mode
	var n := _count()
	for k in n - 1:
		var pid := 901 + k
		Net.players[pid] = {"name": NAMES[k], "color": Color.from_hsv(fmod(k * 0.13, 1.0), 0.6, 0.9), "seq": 200 + k,
			"look": "", "outfit": {}}
		_fakes.append(pid)
	if variant == "teams":
		m.teams = {1: 0}
		for i in _fakes.size():
			m.teams[_fakes[i]] = 1 if i % 2 == 0 else 0
		m.results_format = "Teams"
	elif variant == "coop":
		m.results_format = "Co-op"
	elif variant != "rounds":
		m.results_format = "Free-for-all"
	for pid in _fakes:
		if m.teams.has(pid):
			m.team_plan[pid] = m.teams[pid]
		game.spawn_player(pid)
	for pid in m.teams:
		var p = game.players_by_peer.get(pid)
		if p != null and p.team != int(m.teams[pid]):
			p.team = int(m.teams[pid])   # (the host spawned before the teams: label it for the card)
			p.hat = m.TEAM_COLORS[p.team]
	if variant == "early":
		return
	var all: Array = [1] + _fakes
	m.awarded = []
	m.award_detail = {}
	m.play_time = {}
	for i in all.size():
		m.play_time[all[i]] = 200.0 + i * 15.0
	var lines: Array = []
	match variant:
		"teams":
			m.note_all(m.team_ids(1), "Paintball win")   # BLUE wins
			m.scores = {}
			for i in all.size():
				m.scores[all[i]] = 10 + (i * 7) % 13
			m.award(lines, {901: 9, 903: 4}, "Eliminator: %s (%d outs)")
			m.award(lines, {1: 5}, "Sharpshooter: %s (%d hits)")
			m.award(lines, {902: 6}, "Friendly fire: %s (%d teammates)", "shame")
			_m["want_head"] = "BLUE WINS"
		"coop":
			m.note_all([1, 901, 902, 903], "Clocked out")
			m.award(lines, {902: 31}, "Employee of the month: %s (%d kills)")
			m.award(lines, {904: 3}, "Fired: %s (down %d times)", "shame")
			_m["want_head"] = "NAILED IT!"
		"rounds":
			m.round_wins = {902: 2, 1: 1, 903: 0}
			m.award(lines, {904: 12}, "Soaked: %s (%d hits)", "shame")
			_m["want_head"] = "WINNER"
		_:
			# FFA: Bob wins, the host is 2nd on points, Cat has two fames and a shame
			m.note(902, "Test winner", "win")
			m.scores = {}
			for i in all.size():
				m.scores[all[i]] = 40 - i * 3
			m.scores[902] = 99
			m.award(lines, {903: 7}, "Menace: %s (%d shoves)")
			m.award(lines, {903: 4, 1: 2}, "Hoarder: %s (%d items)")
			m.award(lines, {903: 3}, "Butterfingers: %s (%d drops)", "shame")
			m.award(lines, {1: 11}, "Sprinter: %s (%d m)")
			m.award(lines, {905: 2}, "Couch potato: %s (%d naps)", "shame")
			_m["want_head"] = "WINNER"
	m.set_meta("lab_lines", lines)


func _end() -> void:
	var e: Dictionary = Net._wallets.get(1, {})
	_coins_before = int(e.w.coins) if not e.is_empty() else -1
	if variant == "early":
		game.end_request(1)
	else:
		game.finish_match()
	if shot:
		# fake players have no wallet: show what they would have been paid
		var d: Dictionary = game.last_card.duplicate(true)
		for r in d.get("rows", []):
			if int(r.pay) < 0:
				r.pay = Wallet.earnings(int(r.pid), game.mode.awarded)
		d["time"] = 600.0
		game._results_t = 600.0   # (stay up for the screenshot)
		game.show_card(d)


func _verify() -> void:
	var d: Dictionary = game.last_card
	var rows: Array = d.get("rows", [])
	var hud = game.hud
	var card = hud.results_card if hud != null else null
	_check("card_on", hud != null and hud.card_on(), true)
	_check("kind", str(d.get("kind", "")), "early" if variant == "early" else "match")
	if variant == "early":
		_check("rows", rows.size(), 0)
		_check("head", str(d.head), "MATCH ENDED EARLY")
		_check("sub", str(d.sub), "HOST CALLED IT")
		_check("no_pay", Net.last_pay.is_empty() or int(Net._wallets.get(1, {}).get("w", {}).get("coins", -1)) == _coins_before, true)
		_done()
		return
	_check("head", str(d.head), _m.get("want_head", ""))
	_m.erase("want_head")
	# everyone is on it, once, by name
	var names := {}
	for r in rows:
		names[str(r.name)] = int(names.get(str(r.name), 0)) + 1
	var want_names := {}
	for pid in Net.players:
		want_names[str(Net.players[pid].name)] = 1
	_check("names", names, want_names)
	# places: best first, no gaps out of order
	var ranks := []
	for r in rows:
		ranks.append(int(r.rank))
	var sorted := ranks.duplicate()
	sorted.sort()
	_check("ranks_sorted", ranks, sorted)
	_check("rank1_first", ranks[0] if not ranks.is_empty() else -1, 1)
	# pay: every row = what the server paid (Net.last_pay) = Wallet.earnings(); the host's real wallet moved by it
	var bad: Array = []
	var me_row := {}
	for r in rows:
		var pid := int(r.pid)
		var want := int(Net.last_pay[pid]) if Net.last_pay.has(pid) else -1
		if int(r.pay) != want:
			bad.append("%s %d != %d" % [r.name, int(r.pay), want])
		if want >= 0 and want != Wallet.earnings(pid, game.mode.awarded):
			bad.append("%s earnings %d" % [r.name, Wallet.earnings(pid, game.mode.awarded)])
		if pid == 1:
			me_row = r
	_check("pay_match", bad, [])
	var e: Dictionary = Net._wallets.get(1, {})
	_check("host_wallet_delta", int(e.w.coins) - _coins_before if not e.is_empty() else -1, int(me_row.get("pay", -2)))
	# MVPs: exactly the "MVP" pay rows the server wrote
	var mvps := []
	for a in game.mode.awarded:
		if str(a[1]) == "MVP" and str(a[2]).begins_with("pay:"):
			mvps.append(int(a[0]))
	mvps.sort()
	var shown_mvp := []
	for r in rows:
		if bool(r.mvp):
			shown_mvp.append(int(r.pid))
	shown_mvp.sort()
	_check("mvp", shown_mvp, mvps)
	_check("mvp_count", mvps.size(), 2 if variant == "teams" else 1)
	# awards: every fame/shame the mode handed out is a chip on its owner's card, with its detail
	var chips := 0
	var want_chips := 0
	for a in game.mode.awarded:
		if str(a[2]) in ["fame", "shame"]:
			want_chips += 1
	var detail_ok := true
	for r in rows:
		chips += (r.awards as Array).size()
		for a in r.awards:
			if str(a[2]) == "":
				detail_ok = false
	_check("chips", chips, want_chips)
	_check("chip_details", detail_ok, true)
	# the widget shows what the server sent
	if card != null:
		var widget := []
		for r in card.shown_rows:
			widget.append([str(r.name), int(r.rank), int(r.pay)])
		var data := []
		for r in rows:
			data.append([str(r.name), int(r.rank), int(r.pay)])
		_check("widget_rows", widget, data)
		_check("widget_my_pay", int(card.my_pay), int(me_row.get("pay", -2)))
		# at 1280x720 (the game's base size; 1920x1080 is the same layout x1.5) it may shrink, but not below 0.75
		var ms: Vector2 = card._box.get_combined_minimum_size()
		var s720 := minf(1.0, minf(1248.0 / ms.x, 696.0 / ms.y))
		_m["scale_720"] = snappedf(s720, 0.01)
		_check("fits_720", s720 >= 0.75, true)
	# the toast didn't draw over the card
	_check("no_toast", hud._ann.text.contains("Smuckbucks") and hud._ann.visible, false)
	match variant:
		"ffa", "16":
			_check("winner", str(rows[0].name), "Bob")
			_check("winner_win", bool(rows[0].win), true)
			_check("second_is_host", int(rows[1].pid), 1)
			var cat := rows.filter(func(r): return str(r.name) == "Cat")
			_check("cat_chips", (cat[0].awards as Array).size() if not cat.is_empty() else -1, 3)
			_check("cat_detail", str(cat[0].awards[0][2]) if not cat.is_empty() else "", "7 shoves")
		"teams":
			_check("layout", str(d.layout), "teams")
			var tw := []
			for tm in d.teams:
				tw.append(bool(tm.won))
			_check("team_won", tw, [false, true])
			_check("blue_first", int(rows[0].team), 1)
		"coop":
			_check("winners", rows.filter(func(r): return bool(r.win)).size(), 4)
		"rounds":
			_check("unit", str(d.unit), "ROUNDS")
			_check("winner", str(rows[0].name), "Bob")
			_check("second_is_host", int(rows[1].pid), 1)
	# a viewer who didn't play (a spectator): WATCHING, no pay of their own
	if card != null:
		card.show_data(d, 777)
		_check("watching", int(card.my_pay), -1)
	_done()


func _done() -> void:
	for pid in _fakes:
		Net.players.erase(pid)
	_m["ok"] = _ok
	print("LAB %s %s" % [Net.lab, JSON.stringify(_m)])
	game.get_tree().quit()
