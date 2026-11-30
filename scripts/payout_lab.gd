extends Node
## Labs for the shared payout and team-identity systems (./lab.sh payout team_id_siege ...).
##   payout          (lobby) fame 20 / shame 10; a "pay:N" row pays N and stays out of the party ledger;
##                   top_of skips bots and breaks ties by who reached the value first (bump); the length
##                   pay and MVP bonus formulas; match_pay() names one MVP in a free-for-all and one per team,
##                   never a bot; the host's real wallet gets exactly the earnings() sum
##   payout_show     (screenshots, not in lab.sh) a results screen with awards and MVP lines
##   team_id_<mode>  (that mode) the host's body is tinted + outlined in its team colour, the YOU ARE banner
##                   shows the right team, and the camera turned to mode.home_dir (tug: no turn, the default)

const Wallet = preload("res://scripts/wallet.gd")
const Teams = preload("res://scripts/teams.gd")
const ModeBase = preload("res://scripts/modes/mode.gd")

var game
var _t := 0.0
var _m := {}
var _ok := true
var _done := false


func _check(key: String, got, want) -> void:
	var good: bool = got == want
	_m[key] = got if good else "%s (want %s)" % [str(got), str(want)]
	_ok = _ok and good


func _process(dt: float) -> void:
	if _done or game == null or game.mode == null:
		return
	_t += dt
	if Net.lab == "payout" and _t > 1.0:
		_done = true
		_payout()
	elif Net.lab == "payout_show" and _t > 1.0:
		_done = true
		_show()
	elif Net.lab.begins_with("team_id_") and _t > 4.0:
		_done = true
		_team_id()


## A bare mode with three made-up people (Ann, Bob, Cat), a --bot client (Robo) and a mode bot (950).
func _fake_mode():
	for k in 4:
		Net.players[901 + k] = {"name": ["Ann", "Bob", "Cat", "Robo"][k], "color": Color.GRAY, "seq": 100 + k}
	Net.players[904]["bot"] = true
	var m = ModeBase.new()
	m.game = game
	return m


func _payout() -> void:
	_check("fame", int(Wallet.PER_AWARD.fame), 20)
	_check("shame", int(Wallet.PER_AWARD.shame), 10)
	_check("earn", Wallet.earnings(7, [[7, "A", "fame"], [7, "B", "shame"], [7, "Time pay", "pay:25"], [8, "C", "win"], [7, "D", "win"]]), 10 + 20 + 10 + 25 + 30)
	_check("earn_bad_pay", Wallet.earnings(7, [[7, "X", "pay:-40"], [7, "Y", "pay:abc"]]), 10)
	var lp := []
	for s in [0.0, 179.0, 180.0, 300.0, 780.0, 1200.0, 3600.0]:
		lp.append(Wallet.length_pay(s))
	_check("length_pay", lp, [0, 0, 5, 15, 55, 90, 100])
	_check("mvp_pay", [Wallet.mvp_pay(60.0), Wallet.mvp_pay(200.0), Wallet.mvp_pay(1200.0)], [10, 12, 55])
	var m = _fake_mode()
	# top_of: the bot (904) and the mode bot (950) score more but don't count; 901 and 903 tie on 5: 901 is first.
	_check("top_bots", m.top_of({950: 99, 904: 9, 901: 5, 903: 5}), 901)
	_check("top_only_bots", m.top_of({950: 3, 904: 9}), 0)
	_check("is_bot", [m.is_bot_id(904), m.is_bot_id(950), m.is_bot_id(901)], [true, true, false])
	# Reached first: 903 got to 2 before 901 did.
	var d := {}
	m.bump(d, 901)
	m.bump(d, 903, 2.0)
	m.bump(d, 901)
	_check("top_reached_first", m.top_of(d), 903)
	var lines: Array = []
	_check("award_skips_bot", m.award(lines, {904: 12, 902: 4}, "Menace: %s (%d)", "fame"), 902)
	# Free-for-all MVP: Ann won (3 pts) and Bob has a fame (1); the bot has the most but is skipped.
	m.awarded = [[901, "Winner", "win"], [902, "Menace", "fame"], [904, "Winner", "win"], [904, "Hero", "fame"]]
	m.play_time = {901: 200.0, 902: 200.0, 903: 90.0, 904: 200.0}
	var out: Array = m.match_pay()
	var rows := _rows(m.awarded, "pay:")
	_check("ffa_rows", rows, ["901 Match length pay:5", "902 Match length pay:5", "901 MVP pay:12"])
	_check("ffa_lines", out, ["MVP: Ann (+12 Smuckbucks)"])
	# Teams: one MVP per team. RED = Ann, BLUE = Bob + Cat (Cat has the fame); 20 minutes in play.
	var mt = _fake_mode()
	mt.teams = {901: 0, 902: 1, 903: 1, 904: 0}
	mt.awarded = [[902, "Team win", "win"], [903, "Team win", "win"], [903, "Builder", "fame"], [901, "Sniper", "fame"], [904, "Ace", "fame"]]
	mt.play_time = {901: 1200.0, 902: 1200.0, 903: 1200.0, 904: 1200.0}
	var outt: Array = mt.match_pay()
	_check("team_lines", outt, ["RED MVP: Ann (+55 Smuckbucks)", "BLUE MVP: Cat (+55 Smuckbucks)"])
	_check("team_earn_cat", Wallet.earnings(903, mt.awarded), 10 + 30 + 20 + 90 + 55)
	# A mode that pays its own way (Floor Is Lava's time pay) turns both off.
	var mo = _fake_mode()
	mo.pays_length = false
	mo.pays_mvp = false
	mo.awarded = [[901, "Winner", "win"]]
	mo.play_time = {901: 900.0, 902: 900.0}
	_check("opt_out", mo.match_pay(), [])
	_check("opt_out_rows", mo.awarded.size(), 1)
	# One human alone: length pay yes, no MVP.
	var m1 = _fake_mode()
	m1.awarded = [[901, "Winner", "win"]]
	m1.play_time = {901: 600.0, 904: 600.0}
	_check("solo_lines", m1.match_pay(), [])
	_check("solo_rows", _rows(m1.awarded, "pay:"), ["901 Match length pay:40"])
	# The real thing: the host's wallet and the party ledger.
	var e: Dictionary = Net._wallets.get(1, {})
	if e.is_empty():
		_check("host_wallet", false, true)
	else:
		var before := int(e.w.coins)
		Net.record_round([[1, "Fame", "fame"], [1, "Shame", "shame"], [1, "Match length", "pay:7"], [902, "MVP", "pay:12"]])
		_check("host_paid", int(e.w.coins) - before, 10 + 20 + 10 + 7)
		var me: Dictionary = Net.ledger.get(Net.players[1].name, {})
		_check("ledger_pts", int(me.get("pts", -1)), 1)
		_check("ledger_no_pay_title", me.get("titles", {}).has("Match length"), false)
		_check("ledger_pay_only_absent", Net.ledger.has("Bob"), false)
	_check("no_banner_in_lobby", game.hud.team_banner.shown if game.hud != null else 0, 0)
	for x in [m, mt, mo, m1]:
		x.free()
	for k in 4:
		Net.players.erase(901 + k)
	_m["ok"] = _ok
	print("LAB payout %s" % JSON.stringify(_m))
	game.get_tree().quit()


func _rows(awarded: Array, prefix: String) -> Array:
	var out: Array = []
	for a in awarded:
		if str(a[2]).begins_with(prefix):
			out.append("%d %s %s" % [int(a[0]), str(a[1]), str(a[2])])
	return out


## Screenshots: a results screen with awards, the MVP lines and the party points.
func _show() -> void:
	var mt = _fake_mode()
	mt.teams = {901: 0, 902: 1, 903: 1, 1: 0}
	mt.awarded = [[902, "Team win", "win"], [903, "Team win", "win"], [903, "Bucket hero", "fame"], [901, "Slosher", "fame"], [1, "Spilled it all", "shame"]]
	mt.play_time = {901: 300.0, 902: 300.0, 903: 300.0, 1: 300.0}
	var lines := ["BLUE WINS  2 - 1", "", "Bucket hero: Cat (42 L carried)", "Slosher: Ann (9 sloshes)", "Spilled it all: %s (31 L)" % Net.players[1].name]
	lines.append_array(mt.match_pay())
	var txt := "\n".join(PackedStringArray(lines))
	Net.record_round(mt.awarded)
	game.show_results(txt + "\n\n" + Net.standings_line())
	mt.free()


func _team_id() -> void:
	var me = game.players_by_peer.get(1)
	if me == null:
		print("LAB %s FAIL: no host body" % Net.lab)
		game.get_tree().quit()
		return
	var t := int(me.team)
	_check("team", t >= 0, true)
	var c := Teams.color_of(t, me.hat)
	var mat := Teams.overlay(c)
	var tinted := 0
	var meshes := 0
	for mi in me.find_children("*", "MeshInstance3D", true, false):
		meshes += 1
		if (mi as MeshInstance3D).material_overlay == mat:
			tinted += 1
	_m["meshes"] = meshes
	_check("tinted", tinted > 0, true)
	_check("outline", mat.next_pass != null and (mat.next_pass as StandardMaterial3D).grow, true)
	var b = game.hud.team_banner
	_check("banner_shown", b.shown, 1)
	_check("banner_team", b.team, t)
	_check("banner_text", b._big.text, str(game.mode.team_name(t)))
	var d: Vector3 = game.mode.home_dir(t, me.global_position)
	d.y = 0.0
	if Net.lab == "team_id_tug":
		_check("turned", typeof(b.turned_yaw) == TYPE_NIL, true)
	else:
		_check("turn_wanted", d.length() > 0.1, true)
		_check("turned", b.turned_yaw != null, true)
		var want := atan2(-d.x, -d.z)
		_m["yaw"] = snappedf(game.rig.yaw, 0.01)
		_check("yaw_close", absf(angle_difference(game.rig.yaw, want)) < 0.2, true)
	_m["ok"] = _ok
	print("LAB %s %s" % [Net.lab, JSON.stringify(_m)])
	game.get_tree().quit()
