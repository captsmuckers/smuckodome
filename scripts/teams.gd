extends RefCounted
## Team building that mixes people up from game to game.
## Teams used to come from the join order (everyone spawned in the same order, and the first free
## spot alternated RED / BLUE), so the same people ended up together every game. Now, when a mode
## loads, the server plans two balanced teams that avoid pairs who were teammates in the last few
## team games (the last game counts most), and spawns players in an order that makes every mode's
## "join the smaller team" rule land on that plan. Modes that ask mode.team_of() get it directly.
## History is kept by name (reconnects keep it) for this server's lifetime.

const KEEP := 5
const WEIGHTS := [16.0, 4.0, 2.0, 1.0, 0.5]   # teammates last game (counts most), the game before, ...
const TRIES := 300

static var history: Array = []     # newest first: {pair key: true} of who were teammates


static func pair_key(a: String, b: String) -> String:
	return a + "\n" + b if a < b else b + "\n" + a


## How much this split repeats recent teams (0 = nobody plays with a recent teammate).
static func penalty(groups: Array) -> float:
	var p := 0.0
	for g in groups:
		for i in g.size():
			for j in range(i + 1, g.size()):
				var k := pair_key(str(g[i]), str(g[j]))
				for h in mini(history.size(), WEIGHTS.size()):
					if history[h].has(k):
						p += WEIGHTS[h]
	return p


## Split names into n balanced teams ([[names of team 0], [team 1], ...]); team 0 is the bigger one
## when it doesn't divide evenly. Tries random splits and keeps the one that repeats the least.
static func plan(names: Array, n := 2) -> Array:
	var best: Array = []
	var best_p := INF
	var tries := TRIES if names.size() > n else 1
	for t in tries:
		var s := names.duplicate()
		s.shuffle()
		var groups: Array = []
		for k in n:
			groups.append([])
		for i in s.size():
			groups[i % n].append(s[i])
		var p := penalty(groups)
		if p < best_p:
			best_p = p
			best = groups
			if p == 0.0:
				break
	return best


## Remember who played together (newest first).
static func remember(groups: Array) -> void:
	var d := {}
	for g in groups:
		for i in g.size():
			for j in range(i + 1, g.size()):
				d[pair_key(str(g[i]), str(g[j]))] = true
	if d.is_empty():
		return
	history.push_front(d)
	if history.size() > KEEP:
		history.resize(KEEP)


## Server: a mode's teams ({peer: team}) as name groups, then remember them. Peers not in the
## roster (bots a mode made up) are left out.
static func remember_teams(teams: Dictionary, roster: Dictionary) -> void:
	var groups := {}
	for pid in teams:
		if roster.has(pid):
			var t := int(teams[pid])
			if not groups.has(t):
				groups[t] = []
			groups[t].append(str(roster[pid].name))
	if groups.size() >= 2:
		remember(groups.values())


## Server: {peer: team} for everyone in the roster.
static func plan_peers(roster: Dictionary) -> Dictionary:
	var by_name := {}
	for pid in roster:
		by_name[str(roster[pid].name)] = pid
	var out := {}
	var groups := plan(by_name.keys())
	for t in groups.size():
		for nm in groups[t]:
			out[by_name[nm]] = t
	return out


## The spawn order that makes "join the smaller team (ties: team 0)" reproduce the plan:
## team 0, team 1, team 0, team 1...
static func spawn_order(team_plan: Dictionary) -> Array:
	var by_t := [[], []]
	for pid in team_plan:
		by_t[clampi(int(team_plan[pid]), 0, 1)].append(pid)
	var out: Array = []
	for i in maxi(by_t[0].size(), by_t[1].size()):
		for t in 2:
			if i < by_t[t].size():
				out.append(by_t[t][i])
	return out
