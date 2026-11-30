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


# ------------------------------------------------------------------ team identity (every team game)
## "Teams unclear" came up three times in playtests. Every body with a team (spawn data "team" >= 0, which
## mode.team_spawn_data() and the team modes already send) is tinted in the team colour on every screen,
## and a team-coloured outline goes round it, so your chosen look stays recognisable under the tint. The
## start-of-match YOU ARE RED banner and the camera turn are scripts/ui/team_banner.gd (hook: mode.home_dir).

const TINT := 0.38           # how much of the team colour lies over the body and clothes (0 = none)
const OUTLINE := 0.035       # metres the outline shell grows out of the body
const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]   # (= mode.gd TEAM_COLORS)

static var _mats := {}       # colour -> the shared overlay material (one per team colour)


## The colour for team t: the hat colour a mode sent (its own team colour), else RED / BLUE.
static func color_of(t: int, hat := Color(0, 0, 0, 0)) -> Color:
	if hat.a > 0.0:
		return Color(hat, 1.0)
	return TEAM_COLORS[t] if t >= 0 and t < TEAM_COLORS.size() else Color.WHITE


## The overlay material for colour c: a see-through team-colour pass over the body (lit, so the shading and
## the look's own colours show through) with an unshaded outline shell as its next pass.
static func overlay(c: Color) -> Material:
	var key := c.to_html()
	if _mats.has(key):
		return _mats[key]
	var tint := StandardMaterial3D.new()
	tint.albedo_color = Color(c, TINT)
	tint.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	tint.roughness = 0.9
	tint.render_priority = 1
	var line := StandardMaterial3D.new()
	line.albedo_color = c
	line.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	line.cull_mode = BaseMaterial3D.CULL_FRONT
	line.grow = true
	line.grow_amount = OUTLINE
	tint.next_pass = line
	_mats[key] = tint
	return tint


## Tint every mesh under `root` (the character and what it wears) in colour c.
static func dress(root: Node, c: Color) -> int:
	var n := 0
	var mat := overlay(c)
	for mi in root.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).material_overlay = mat
		n += 1
	if root is MeshInstance3D:
		(root as MeshInstance3D).material_overlay = mat
		n += 1
	return n
