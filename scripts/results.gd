extends RefCounted
## The end-of-match results card's data (server side). game.gd builds it when a match ends, right after
## match_pay() and Net.record_round() (so the Smuckbucks are the ones the wallets were really paid), and
## sends it to everyone; the HUD draws it (scripts/ui/results_card.gd). Everything here is plain data
## (RPC-safe): no sentences, just names, ranks, chips and numbers. The mode's old results text rides
## along as "details" (hold Tab on the card).
##
## {"kind": "match" | "early", "mode", "title", "fmt" (Free-for-all, Teams, 1 vs All, Co-op, Crews),
##  "layout": "ffa" | "teams", "head" (WINNER, RED WINS, DRAW, NAILED IT!...), "sub" (a short chip or ""),
##  "teams": [{"t", "name", "color", "score", "won"}] (team layout), "unit" (ROUNDS, PTS, $ or ""),
##  "rows": [row...] best first, "details": the results text, "time": seconds the card stays up}
## row: {"pid", "name", "color", "look", "outfit", "team", "tcol", "bot", "rank", "win", "mvp", "mvp_pay",
##  "val" (results_rank, -1 = none), "awards": [[title, "fame"|"shame", detail]], "pts" (party points this
##  match), "total" (party points all session), "pay" (Smuckbucks paid, -1 = no wallet)}

const Looks = preload("res://scripts/looks.gd")
const Registry = preload("res://scripts/registry.gd")


static func format_of(game, mode) -> String:
	var f := str(mode.results_format) if mode != null else ""
	if f != "":
		return f
	var lobby_s = load("res://scripts/modes/lobby.gd")
	if lobby_s != null:
		f = str(lobby_s.type_of(game.mode_id))
	if f == "" and Registry.has(game.mode_id):
		f = str(Registry.meta(game.mode_id).get("type", ""))
	if f == "":
		var ts := {}
		for pid in mode.teams:
			ts[int(mode.teams[pid])] = true
		f = "Teams" if ts.has(0) and ts.has(1) else "Free-for-all"
	return f


## Everyone the card lists: connected players (they were all paid) and bodies that played (lab bots).
static func _ids(game, mode) -> Array:
	var out: Array = []
	for pid in Net.players:
		out.append(int(pid))
	for pid in mode.play_time:
		if not out.has(int(pid)) and game.players_by_peer.has(pid):
			out.append(int(pid))
	for a in mode.awarded:
		var pid := int(a[0])
		if not out.has(pid) and game.players_by_peer.has(pid):
			out.append(pid)
	return out


static func build(game, mode, details: String, pay: Dictionary, seconds: float) -> Dictionary:
	var fmt := format_of(game, mode)
	var rank_d: Dictionary = mode.results_rank()
	var rows: Array = []
	for pid in _ids(game, mode):
		var body = game.players_by_peer.get(pid)
		if body != null and not is_instance_valid(body):
			body = null
		var np: Dictionary = Net.players.get(pid, {})
		var nm: String = str(body.pname) if body != null and str(body.pname) != "" else str(np.get("name", mode.pname_of(pid)))
		var t := int(mode.teams.get(pid, -1))
		var tcol: Color = Color.WHITE
		if t >= 0:
			tcol = mode.TEAM_COLORS[t] if t < mode.TEAM_COLORS.size() else Color.WHITE
			if body != null and body.hat.a > 0.0 and int(body.team) == t:
				tcol = Color(body.hat, 1.0)
		var row := {"pid": pid, "name": nm, "color": np.get("color", body.color if body != null else Color.GRAY),
			"look": Looks.resolve(str(body.look) if body != null else str(np.get("look", "")), nm),
			"outfit": (body.outfit if body != null else np.get("outfit", {})).duplicate(),
			"team": t, "tcol": tcol, "bot": mode.is_bot_id(pid), "win": false, "mvp": false, "mvp_pay": 0,
			"val": float(rank_d[pid]) if rank_d.has(pid) else -1.0, "awards": [], "pts": 0,
			"total": int(Net.ledger.get(nm, {}).get("pts", 0)) if Net.players.has(pid) else 0,
			"pay": int(pay[pid]) if pay.has(pid) else -1, "secs": int(mode.play_time.get(pid, 0.0))}
		for a in mode.awarded:
			if int(a[0]) != pid:
				continue
			var kind := str(a[2])
			if kind == "win":
				row.win = true
				row.pts += int(Net.POINTS.win)
			elif kind == "fame" or kind == "shame":
				row.pts += int(Net.POINTS.get(kind, 0))
				row.awards.append([str(a[1]), kind, str(mode.award_detail.get("%d|%s" % [pid, str(a[1])], ""))])
			elif kind.begins_with("pay:") and str(a[1]) == "MVP":
				row.mvp = true
				row.mvp_pay = int(kind.substr(4))
		rows.append(row)
	rows.sort_custom(_better)
	# Ranks: equal (win, value, points) share a place ("1, 1, 3").
	for i in rows.size():
		rows[i]["rank"] = i + 1 if i == 0 or _better(rows[i - 1], rows[i]) else int(rows[i - 1].rank)
	var d := {"kind": "match", "mode": game.mode_id, "title": str(mode.title), "fmt": fmt, "layout": "ffa",
		"head": "", "sub": "", "teams": [], "unit": str(mode.results_unit()), "rows": rows, "details": details,
		"time": seconds}
	var winners := rows.filter(func(r): return r.win)
	var has_t := [false, false]
	for r in rows:
		if int(r.team) == 0 or int(r.team) == 1:
			has_t[int(r.team)] = true
	if fmt == "Teams" and has_t[0] and has_t[1]:
		d.layout = "teams"
		var won := {}
		for r in winners:
			if int(r.team) >= 0:
				won[int(r.team)] = true
		var sc: Array = mode.team_score()
		if sc.size() < 2:
			sc = _score_from(details)
		for t in 2:
			var col: Color = mode.TEAM_COLORS[t]
			for r in rows:
				if int(r.team) == t:
					col = r.tcol
					break
			d.teams.append({"t": t, "name": str(mode.team_name(t)), "color": col,
				"score": int(sc[t]) if sc.size() >= 2 else -1, "won": won.size() == 1 and won.has(t)})
		d.head = ("%s WINS" % mode.team_name(won.keys()[0])) if won.size() == 1 else "DRAW"
		if sc.size() >= 2:
			d.sub = "%d - %d" % [int(sc[0]), int(sc[1])]
	elif fmt == "Co-op":
		d.head = "NAILED IT!" if not winners.is_empty() else "GAME OVER"
		d.sub = _short_line(details, str(mode.title))
	else:
		d.head = "NO WINNER" if winners.is_empty() else ("WINNER" if winners.size() == 1 else "WINNERS")
	return d


## The card for a match ended by the host or a vote: no ranks, no pay.
static func early(game, mode, by_host: bool, yes: int, of: int, seconds: float) -> Dictionary:
	return {"kind": "early", "mode": game.mode_id, "title": str(mode.title) if mode != null else "",
		"fmt": format_of(game, mode) if mode != null else "", "layout": "ffa", "head": "MATCH ENDED EARLY",
		"sub": "HOST CALLED IT" if by_host else "VOTE %d / %d" % [yes, of], "teams": [], "unit": "", "rows": [],
		"details": "", "time": seconds}


## Best first: winners, then the mode's value, party points this match, the MVP, time in play, then name.
static func _better(a: Dictionary, b: Dictionary) -> bool:
	if a.win != b.win:
		return a.win
	if not is_equal_approx(float(a.val), float(b.val)):
		return float(a.val) > float(b.val)
	if int(a.pts) != int(b.pts):
		return int(a.pts) > int(b.pts)
	if a.mvp != b.mvp:
		return a.mvp
	return false


## "RED WINS 3-1" / "DRAW  2 - 2" in the first lines of a mode's results text -> [3, 1] (team modes
## without a team_score() hook).
static func _score_from(txt: String) -> Array:
	var re := RegEx.create_from_string("(\\d+)\\s*-\\s*(\\d+)")
	var lines := txt.split("\n", false)
	for i in mini(3, lines.size()):
		var m := re.search(lines[i])
		if m != null:
			var a := int(m.get_string(1))
			var b := int(m.get_string(2))
			if lines[i].to_upper().begins_with("BLUE"):
				return [b, a]   # "BLUE WINS 3-1": the winner's score first
			if lines[i].to_upper().begins_with("RED") or lines[i].to_upper().contains("DRAW"):
				return [a, b]
	return []


## Co-op: the mode's own headline ("EVERYONE GOT LAID OFF") as a chip, if it's short enough to be one.
static func _short_line(txt: String, title: String) -> String:
	for l in txt.split("\n", false):
		var s := l.strip_edges()
		if s == "" or s.to_upper() == title.to_upper():
			continue
		if s.contains("MVP") or s.contains("Smuckbucks"):
			return ""   # (match_pay's lines: the mode itself said nothing)
		return s.to_upper() if s.length() <= 34 else ""
	return ""
