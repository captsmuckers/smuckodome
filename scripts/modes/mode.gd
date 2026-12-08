extends Node3D
## Base for all modes. build_static() runs on every peer (must be deterministic);
## everything else runs on the server only.

const Build = preload("res://scripts/build.gd")
const GRASS := Color(0.36, 0.62, 0.28)
const ASPHALT := Color(0.22, 0.22, 0.24)
const WALL := Color(0.93, 0.88, 0.78)
const WALL_SEE := Color(0.93, 0.88, 0.78, 0.45)
const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const WHITE := Color(0.95, 0.95, 0.95)
const BLACK := Color(0.08, 0.08, 0.08)
# Surfaces: Build draws each colour with a painted texture picked from it (GRASS = lawn, ASPHALT = road with
# edge lines on long strips, WALL = siding, WOOD/DARK_WOOD = planks, greys = concrete, brick reds = brick).
const WATER := Color(0.3, 0.6, 1.0, 0.6)   # flat see-through water (animated), for pools and ponds

var game
var title := "MODE"
var blurb := ""
var kill_y := -12.0
var cam_offset := Vector3(0, 11, 10)
var cam_fixed := false
# Orbit camera start (camera_rig.gd): distance, pitch (degrees, negative = looking down), yaw (radians)
var cam_dist := 7.5
var cam_pitch := -22.0
var cam_yaw := 0.0
## Movement + camera profile (scripts/feel/profiles.gd): "party" (default: the body as it always was),
## "shooter" or "platformer". Set it in _init; every peer reads it (server body, client camera).
var move_profile := "party"
var cam_focus := Vector3.ZERO
var spawn_center := Vector3(0, 1.5, 0)
var time_left := -1.0
var damage_by := {}  # peer -> dollars of damage caused
var credit_by := {}  # peer -> dollars of good work
var scores := {}     # peer -> points (competitive modes)
var lives := {}      # peer -> lives left (elimination modes)
var allow_tape := false
## Carried things can be set down exactly with the ghost (tap grab). Optional hooks:
##   place_plan(p, t) -> null (use the ghost) or {} (no placing) or {"xf", "box", "ok", "why"} (your own spot;
##                     "why" = the word shown on red, e.g. "Blocked")
##   on_placed(p, t)  after someone sets a thing down;  on_catch(p, t) after someone catches a flying thing
##   on_grab(p, t)    right after p takes hold of t;  on_release(p, t, thrown) right after p lets go of t
##                    (thrown = it was a throw). No need to diff grab_target every tick.
##   on_use_held(p, t) -> bool  Use while holding; called whenever the mode has it (allow_tape or not).
##                    true = handled; false = free "place + tape" (only with allow_tape)
var allow_place := true
## The platformer feel (player.gd, every mode since 2026-12-05): list the parts this mode turns OFF:
## "jump" (air momentum, variable jump height, the snappier arc, air poses), "upright" (the pitch/roll lock),
## "shadow" (the drop shadow; the colour ring comes back). One player only: their meta "feel_off".
var feel_off: Array = []
var tape_flex_deg := 0.0     # >0: tape bends this much
var tape_snap_load := 0.0   # >0: a piece taped at one point snaps above this much leverage (N*m)...
var tape_snap_time := 0.4    # ...held for this long
var teams := {}              # peer -> 0/1 (team modes)
var practicing := false      # a practice warm-up (scripts/prematch.gd sets it): never ends on the game's own win
## Interest areas for snapshots (game.gd _send_snapshot): with net_zones on, a body goes only to the peers in
## its area: net_zone(body) vs peer_zone(pid), "" = everywhere / everything. The yard uses it for SMUCKO'S
## (scripts/lobby/casino_area.gd); every other mode sends everything to everyone.
var net_zones := false


func net_zone(_n) -> String:
	return ""


func peer_zone(_pid: int) -> String:
	return ""


const TEAM_NAMES := ["RED", "BLUE"]
const TEAM_COLORS := [Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]


func build_static() -> void:
	pass


func server_start() -> void:
	pass


func server_tick(dt: float) -> void:
	if time_left > 0.0:
		time_left = maxf(0.0, time_left - dt)


func is_over() -> bool:
	return time_left == 0.0


func results_text() -> String:
	return ""


# ------------------------------------------------------------------ the pre-match (scripts/prematch.gd)
## The practice warm-up's cap (seconds of play). Practice ends earlier when everyone is ready or the host
## starts; the game's own end (is_over) never ends it: round_mode starts over at round 1, other modes reload
## the level and practice goes on (scripts/prematch.gd).
func practice_time() -> float:
	return 300.0


## A pre-match setting's value (docs/designs/prematch_screen.md 4.1; rows: the mode's static settings() or META
## "settings", scripts/prematch_settings.gd). On the server: what the group settled on (the schema default when
## there was no screen: labs, --no-intro). On a client: the schema default (send what a client must build from).
func setting(id: String):
	if game != null and game.is_server and game.get("prematch") != null and game.prematch.store.mode_id == game.mode_id:
		return game.prematch.value(id)
	var r: Dictionary = preload("res://scripts/prematch_settings.gd").row(game.mode_id if game != null else "", id)
	return r.get("default")


## AWAY: this person wasn't READY when the match started (scripts/prematch.gd); they're back on their first
## input. Modes skip AWAY people for roles (round_mode's IT pick does).
func is_away(pid: int) -> bool:
	return game != null and game.get("prematch") != null and game.prematch.is_away(pid)


## Which level this match built (a track or map id), so the real match after a practice round builds the
## same one: a mode that picks levels reads game.replay_level in build_static and builds that one if set.
func level_key() -> String:
	return ""


## The pre-game fly-over: points to fly along (a race course, in order), or [] for the default (an orbit or
## a sweep over the hard-wall areas, play_areas). Every peer calls it after build_static.
func flyover_path() -> Array:
	return []


func hud() -> Dictionary:
	return {"title": title, "timer": time_left, "lines": []}


func spawn_point(_pid: int, idx: int) -> Vector3:
	return spawn_center + Vector3((idx % 4) * 1.3 - 1.95, 0, (idx / 4) * 1.3)


func on_player_spawned(_p) -> void:
	pass


## Server: a player left the game (their body is already gone; players() no longer has them).
## round_mode uses it to forget them in round_points, alive sets and winner lists.
func on_player_left(_pid: int) -> void:
	pass


func on_player_fell(p) -> void:
	respawn(p)


func on_prop_fell(prop) -> void:
	game.despawn(prop.eid)


func on_prop_damaged(_prop, dollars: float, who: int) -> void:
	if who != 0:
		damage_by[who] = damage_by.get(who, 0.0) + dollars


func on_prop_jolt(_prop, _dv: float) -> void:
	pass


func on_slap(_a, _b) -> void:
	pass


func on_tape(_a, _b, _by := 0) -> void:
	pass


func on_untape(_a, _by: int) -> void:
	pass


func on_tape_snap(_a, _b) -> void:
	pass


## Holding a tool (hose...) and holding Slap.
func on_tool(_p, _tool, _dt: float) -> void:
	pass


func on_shove(_a, _b) -> void:
	pass


func on_paddle(_p, _v, _synced: int) -> void:
	pass


func on_splat(_prop, _body) -> void:
	pass


## Extra spawn data for a player entity (team hats...).
func spawn_data(_pid: int) -> Dictionary:
	return {}


# ------------------------------------------------------------------ helpers

func respawn(p, where = null) -> void:
	if p.vehicle != null and is_instance_valid(p.vehicle):
		p.vehicle.remove(p, false)
	var pos: Vector3 = where if where != null else spawn_point(p.peer_id, randi() % 4) + Vector3.UP * 0.5
	p.global_transform = Transform3D(Basis(), pos)
	p.reset_physics_interpolation()   # drawn at the new place at once, not sliding there (game.gd _interp_guard)
	p.linear_velocity = Vector3.ZERO
	p.angular_velocity = Vector3.ZERO
	p.last_v = Vector3.ZERO


## Hard walls: tall invisible player-only walls (Build.barrier, layer 2: balls, pies and junk pass) on all
## four sides of the box lo..hi (lo.y = the bottom of the walls), so nobody walks, flies or gets launched off
## the map. Call from build_static (every peer). Each call adds an area to play_areas (the wall audit,
## --lab=walls, checks players stay inside one). floor = also a solid invisible floor with its top at lo.y
## over the whole box (the lawn Build.surround draws round a level is only a picture: you fell through it).
## solid = walls that stop everything (vehicles too: karts and carts don't collide with player-only walls).
var play_areas: Array = []   # AABBs


func wall_in(lo: Vector3, hi: Vector3, height := 45.0, floor := false, solid := false) -> void:
	var t := 1.0
	var c := (lo + hi) * 0.5
	var sx := hi.x - lo.x
	var sz := hi.z - lo.z
	var y := lo.y + height * 0.5
	for k in 4:
		var along_x := k < 2
		var s := -1.0 if k % 2 == 0 else 1.0
		var size := Vector3(sx + 2.0 * t, height, t) if along_x else Vector3(t, height, sz + 2.0 * t)
		var pos := Vector3(c.x, y, c.z + s * (sz * 0.5 + t * 0.5)) if along_x else Vector3(c.x + s * (sx * 0.5 + t * 0.5), y, c.z)
		if solid:
			Build.collider(self, size, pos)
		else:
			Build.barrier(self, size, pos)
	if floor:
		Build.collider(self, Vector3(sx, 1.0, sz), Vector3(c.x, lo.y - 0.5, c.z))
	play_areas.append(AABB(lo, Vector3(sx, height, sz)))


## Hard walls round the whole level as built so far (level_box()), `margin` metres out, 45 m over its top.
func wall_in_level(margin := 1.0, floor := false) -> void:
	var b := level_box().grow(margin)
	wall_in(b.position, b.end, b.size.y + 45.0, floor)


## The box round every world collider built so far (layer 1 static bodies under this mode; skips endless
## planes and > 600 m slabs). For levels built from pieces (kart tracks, hot tub runs): wall_in(level_box()).
func level_box() -> AABB:
	var box := AABB()
	var first := true
	var stack: Array = [self]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		for ch in n.get_children():
			stack.append(ch)
		if not (n is CollisionShape3D) or n.shape == null or n.disabled or n.shape is WorldBoundaryShape3D:
			continue
		var body = n.get_parent()
		if not (body is StaticBody3D) or not (body.collision_layer & 1) or not body.is_inside_tree():
			continue
		var aabb: AABB = n.global_transform * n.shape.get_debug_mesh().get_aabb()
		if aabb.size.x > 600.0 or aabb.size.z > 600.0:
			continue
		box = aabb if first else box.merge(aabb)
		first = false
	return box


func reset_prop(prop, pos: Vector3) -> void:
	prop.global_transform = Transform3D(Basis(), pos)
	prop.linear_velocity = Vector3.ZERO
	prop.angular_velocity = Vector3.ZERO
	prop.last_v = Vector3.ZERO


func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return Net.players[pid].name
	var b = game.players_by_peer.get(pid) if game != null else null   # (a filler bot: its body's name)
	return str(b.pname) if b != null and is_instance_valid(b) and str(b.pname) != "" else "someone"


func players() -> Array:
	var out: Array = []
	for p in game.players_by_peer.values():
		if is_instance_valid(p):
			out.append(p)
	return out


func in_box(pos: Vector3, lo: Vector3, hi: Vector3) -> bool:
	return pos.x >= lo.x and pos.x <= hi.x and pos.y >= lo.y and pos.y <= hi.y and pos.z >= lo.z and pos.z <= hi.z


func blame_lines() -> Array:
	var out: Array = []
	var ids := damage_by.keys()
	ids.sort_custom(func(a, b): return damage_by[a] > damage_by[b])
	for pid in ids:
		if damage_by[pid] >= 1.0:
			out.append("%s: $%d in damages" % [pname_of(pid), int(damage_by[pid])])
	return out


## The best HUMAN in d ({peer: value}), 0 if there is none: bots never take a title (is_bot_id).
## Ties: the value reached first. That's the earlier entry in d (the strict > keeps the first one): a stat
## counted with bump() moves to the end of d every time it goes up, so among equal values the earliest entry
## is the one that got there first. A stat written as d[pid] += 1 keeps first-scored order instead.
func top_of(d: Dictionary) -> int:
	var best := 0
	var bv := -1.0   # (as before: a value of -1 or less never takes a title)
	for k in d:
		if is_bot_id(int(k)):
			continue
		if float(d[k]) > bv:
			bv = float(d[k])
			best = k
	return best


## d[pid] += n, keeping d in "who got to their value first" order (top_of breaks ties with it).
func bump(d: Dictionary, pid: int, n := 1.0) -> void:
	var v = d.get(pid, 0.0) + n
	d.erase(pid)
	d[pid] = v


## Bots: --bot clients (Net.is_bot) and bodies a mode made up (filler bots, CPU racers: not in the roster).
## They're skipped for titles, MVP and match pay. Labs spawn stand-in people that aren't in the roster
## either: there, a body in the game counts as a person.
func is_bot_id(pid: int) -> bool:
	if Net.is_bot(pid):
		return true
	if Net.players.has(pid):
		return false
	return not (Net.lab != "" and game != null and game.players_by_peer.has(pid))


## Spawns a valuable prop. Furniture helper used by several modes.
func furniture(pname: String, d: Dictionary, pos: Vector3, yaw := 0.0) -> Node3D:
	d["name"] = pname
	return game.spawn("prop", Transform3D(Basis(Vector3.UP, deg_to_rad(yaw)), pos), d)


# ------------------------------------------------------------------ awards (feed the party ledger)
## Every award a round hands out: [peer, title, kind]. kind: "win" (3 pts), "fame" (1 pt), "shame" (0 pts, remembered forever).
var awarded: Array = []
var award_detail := {}   # "peer|Title" -> "12 outs": award()'s value text, shown on hover on the results card


## Appends "Title: name (value)" for the top entry of d and records it. Returns the winner's peer (0 if none).
func award(lines: Array, d: Dictionary, fmt: String, kind := "fame") -> int:
	if d.is_empty():
		return 0
	var b := top_of(d)
	if b == 0 or not game.players_by_peer.has(b) and not Net.players.has(b):
		return 0
	var v = d[b]
	if v is float:
		v = int(v)
	if fmt.count("%") <= 1:
		lines.append(fmt % pname_of(b))
	else:
		lines.append(fmt % [pname_of(b), v])
	var t := fmt.get_slice(":", 0).strip_edges()
	note(b, t, kind)
	# The results card's hover detail: what's after the name, without the brackets ("12 outs").
	var rest := fmt.get_slice(":", 1) if fmt.contains(":") else ""
	rest = rest.substr(rest.find("%s") + 2) if rest.contains("%s") else ""
	if rest.contains("%"):
		rest = rest % [v]
	award_detail["%d|%s" % [b, t]] = rest.strip_edges().trim_prefix("(").trim_suffix(")").strip_edges()
	return b


func note(pid: int, award_title: String, kind := "fame") -> void:
	awarded.append([pid, award_title, kind])


## Everyone in the round shares a co-op success (or a team win).
func note_all(pids: Array, award_title: String) -> void:
	for pid in pids:
		note(pid, award_title, "win")


# ------------------------------------------------------------------ match pay: length and MVP (wallet.gd)
## Longer matches pay more and every match names an MVP (owner, 2026-11-29). game.gd counts play_time
## and calls match_pay() when the match ends, right after results_text(). Hooks a mode can use:
##   mvp_score(pid) -> float   how much pid carried this match (default below); the best human per group
##                             (per team in team games) with a score above 0 is MVP
##   mvp_tiebreak() -> Dictionary   {peer: value} that splits equal award points (default `scores`, else
##                             `credit_by`; round_mode: points over the whole match)
##   pays_length / pays_mvp = false   the mode pays its own (a Floor Is Lava style "pay:N" time pay)
var play_time := {}       # peer -> seconds in play this match (game.gd, every play tick)
var pays_length := true
var pays_mvp := true


func count_play_time(dt: float) -> void:
	for pid in game.players_by_peer:
		play_time[pid] = play_time.get(pid, 0.0) + dt


## Default MVP score: party points from this match's awards (win 3, fame 1, shame 0), plus up to 0.5 from
## mvp_tiebreak() (your share of the top value), so the stat only splits equal award points.
func mvp_score(pid: int) -> float:
	var pts := 0.0
	for a in awarded:
		if int(a[0]) == pid:
			pts += float(Net.POINTS.get(str(a[2]), 0))
	var tb := mvp_tiebreak()
	if tb.has(pid):
		var hi := 0.0
		for k in tb:
			hi = maxf(hi, float(tb[k]))
		if hi > 0.0:
			pts += 0.5 * clampf(float(tb[pid]) / hi, 0.0, 1.0)
	return pts


func mvp_tiebreak() -> Dictionary:
	return scores if not scores.is_empty() else credit_by


## Humans who took part: in play at some point, or named in an award.
func match_humans() -> Array:
	var out: Array = []
	for pid in play_time:
		if not out.has(pid) and not is_bot_id(pid):
			out.append(pid)
	for a in awarded:
		var pid := int(a[0])
		if not out.has(pid) and not is_bot_id(pid) and game.players_by_peer.has(pid):
			out.append(pid)
	return out


## Pay rows for the match ("pay:N": coins only) and the results lines for them. Called once per match.
func match_pay() -> Array:
	var lines: Array = []
	var humans := match_humans()
	if pays_length:
		for pid in humans:
			var n: int = Net.Wallet.length_pay(play_time.get(pid, 0.0))
			if n > 0:
				note(pid, "Match length", "pay:%d" % n)
	if not pays_mvp or humans.size() < 2:
		return lines
	# Team games (humans on both teams): one MVP per team; otherwise one for the match.
	var groups := {}
	for pid in humans:
		var t: int = int(teams.get(pid, -1)) if teams.has(pid) else -1
		if not groups.has(t):
			groups[t] = []
		groups[t].append(pid)
	var team_game := groups.has(0) and groups.has(1)
	var keys := groups.keys()
	keys.sort()
	for t in keys:
		if team_game and t < 0:
			continue   # (a helper with no team)
		var sc := {}
		for pid in groups[t] if team_game else humans:
			var v := mvp_score(pid)
			if v > 0.0:
				sc[pid] = v
		var mvp := top_of(sc)
		if mvp != 0:
			var n: int = Net.Wallet.mvp_pay(play_time.get(mvp, 0.0))
			note(mvp, "MVP", "pay:%d" % n)
			var tag: String = (team_name(t) + " MVP") if team_game else "MVP"
			lines.append("%s: %s (+%d Smuckbucks)" % [tag, pname_of(mvp), n])
		if not team_game:
			break
	return lines


## Records (scripts/records.gd; the pre-match screen's MORE): optional. This match's best stats per player,
## {stat_id: {"label", "fmt": "time"|"int", "low": lower is better, "by": {peer: value}, ...}}; see the top of
## records.gd for every field. {} = the generic records only (wins, MVP, played, the card's value column).
func records_stats() -> Dictionary:
	return {}


# ------------------------------------------------------------------ results card (scripts/results.gd)
## Hooks for the end-of-match card; the defaults fit most modes:
##   results_rank() -> {peer: value}   orders players after the winners (default scores, else credit_by)
##   results_unit() -> String          a short label for that value on the card ("" = don't show it)
##   team_score() -> Array             [RED, BLUE] for the team banners ([] = no score shown)
##   results_format                    "" = the game's type from the vote list / META (labs set it)
var results_format := ""


func results_rank() -> Dictionary:
	return scores if not scores.is_empty() else credit_by


func results_unit() -> String:
	return "PTS" if not scores.is_empty() else ("$" if not credit_by.is_empty() else "")


func team_score() -> Array:
	return []


func everyone() -> Array:
	var out: Array = []
	for p in players():
		out.append(p.peer_id)
	return out


func team_ids(t: int) -> Array:
	var out: Array = []
	for pid in teams:
		if teams[pid] == t and game.players_by_peer.has(pid):
			out.append(pid)
	return out


# ------------------------------------------------------------------ competitive helpers

func add_score(pid: int, n: float) -> void:
	bump(scores, pid, n)


## Lines like "1. Alex  12" sorted high to low.
func ranking(d: Dictionary, fmt := "%d") -> Array:
	var ids := d.keys()
	ids.sort_custom(func(a, b): return d[a] > d[b])
	var out: Array = []
	for i in ids.size():
		out.append(("%d. %s  " + fmt) % [i + 1, pname_of(ids[i]), d[ids[i]]])
	return out


func alive_count() -> int:
	var n := 0
	for pid in lives:
		if lives[pid] > 0 and game.players_by_peer.has(pid):
			n += 1
	return n


func lives_text() -> String:
	var parts: Array = []
	for pid in lives:
		if game.players_by_peer.has(pid):
			parts.append("%s %s" % [pname_of(pid), "x".repeat(lives[pid]) if lives[pid] > 0 else "OUT"])
	return "   ".join(PackedStringArray(parts))


## Seat a player in a fresh vehicle at pos.
func give_vehicle(p, kind: String, pos: Vector3, yaw := 0.0):
	var v = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, yaw), pos), {"kind": kind, "color": p.color})
	v.enter(p)
	return v


# ------------------------------------------------------------------ voice (scripts/voice.gd)
## Server side; listener-side effects, nothing extra on the wire. Effects: Voice.EFFECTS
## (helium, panic, muffled, radio, ghost, zapped).

## Hook, polled by the server 5x a second: what this player sounds like right now ("" = normal).
## voice_effect() wins over it. Default: eliminated / out of lives = ghost.
func voice_fx(pid: int) -> String:
	var p = game.players_by_peer.get(pid) if game != null else null
	if p != null and is_instance_valid(p) and p.eliminated:
		return "ghost"
	return "ghost" if lives.has(pid) and int(lives[pid]) <= 0 else ""


## Make a speaker sound like `fx_name` until cleared (or this mode ends).
func voice_effect(pid: int, fx_name: String) -> void:
	var v = _voice_node()
	if v != null:
		v.set_effect(pid, fx_name)


func clear_voice_effect(pid: int) -> void:
	var v = _voice_node()
	if v != null:
		v.clear_effect(pid)


## Recent loudness of a speaker, RMS 0..1 (0 = silent; the test tone ~0.3, speech ~0.03-0.2). Bots: 0.
func voice_level(pid: int) -> float:
	var v = _voice_node()
	return v.level(pid) if v != null else 0.0


## Megaphones: this speaker is heard `metres` further (0 = normal again).
func voice_range_boost(pid: int, metres: float) -> void:
	var v = _voice_node()
	if v != null:
		v.set_range_boost(pid, metres)


## A room that echoes voices (call from build_static; a box centred at `center`).
func echo_zone(center: Vector3, size: Vector3, amount := 0.6) -> Area3D:
	return load("res://scripts/voice.gd").echo_zone(self, center, size, amount)


func _voice_node():
	return game.get_node_or_null("Voice") if game != null else null


# ------------------------------------------------------------------ teams

## The server's team plan for this game ({peer: team}, scripts/teams.gd): mixes people up from game to
## game. Set before server_start(); team_of() follows it, late joiners just balance.
var team_plan := {}


## Balanced team for a newcomer (or their existing team).
func team_of(pid: int) -> int:
	if not teams.has(pid) and team_plan.has(pid):
		teams[pid] = int(team_plan[pid])
	if not teams.has(pid):
		var n := [0, 0]
		for k in teams:
			n[teams[k]] += 1
		teams[pid] = 0 if n[0] <= n[1] else 1
	return teams[pid]


## Team identity (scripts/teams.gd, scripts/ui/team_banner.gd): at the start of a team game your screen
## shows YOU ARE <TEAM> and turns the camera this way: a world direction from `from` (your body) for team
## t. Runs on the client (build_static data only). Vector3.ZERO = don't turn (the default).
func home_dir(_team: int, _from: Vector3) -> Vector3:
	return Vector3.ZERO


## The team's name on the YOU ARE banner (default RED / BLUE).
func team_name(t: int) -> String:
	return TEAM_NAMES[t] if t >= 0 and t < TEAM_NAMES.size() else "TEAM %d" % (t + 1)


func team_spawn_data(pid: int) -> Dictionary:
	var t := team_of(pid)
	return {"team": t, "hat": TEAM_COLORS[t]}


func team_players(t: int) -> Array:
	var out: Array = []
	for p in players():
		if teams.get(p.peer_id, -1) == t:
			out.append(p)
	return out


# ------------------------------------------------------------------ hecklers

## Keep a pile of pies on a balcony so knocked-out players can throw them.
var _pie_pile: Array = []
var pie_hits := {}  # peer -> hits


func stock_pies(at: Vector3, n := 4, spread := 3.0) -> void:
	var live: Array = []
	for id in _pie_pile:
		var e = game.entities.get(id)
		if e != null and is_instance_valid(e):
			live.append(id)
	_pie_pile = live
	while _pie_pile.size() < n:
		var pie = game.spawn("prop", at + Vector3(randf_range(-spread, spread), 0.4, randf_range(-0.6, 0.6)), {"parts": [
			{"shape": "cyl", "radius": 0.28, "height": 0.1, "color": Color(0.8, 0.6, 0.3)},
			{"shape": "cyl", "radius": 0.24, "height": 0.1, "offset": Vector3(0, 0.08, 0), "color": Color(1, 0.97, 0.9), "nocol": true},
		], "mass": 1.5, "fragility": 0.0, "splat": true, "name": "", "bounce": 0.0})
		_pie_pile.append(pie.eid)


func count_pie_hit(prop, body) -> void:
	if not body.has_meta("is_player"):
		return
	var who: int = prop.get_meta("last_toucher", 0)
	if who != 0 and who != body.peer_id:
		pie_hits[who] = pie_hits.get(who, 0) + 1
		game.announce("%s got pied by %s" % [body.pname, pname_of(who)])


# ------------------------------------------------------------------ in-mode lab (headless tests)
## A mode can script the host player: lab_run([[secs, Vector2 move, buttons, label], ...]).
## Each tick lab_tick() feeds the inputs and returns the current label ("" when done).

var lab_tl: Array = []
var lab_m := {}
var _lab_i := 0
var _lab_t := 0.0


func lab_run(tl: Array) -> void:
	lab_tl = tl
	_lab_i = 0
	_lab_t = 0.0


func lab_tick(dt: float) -> String:
	if lab_tl.is_empty():
		return ""
	if _lab_i >= lab_tl.size():
		lab_report()
		return ""
	var st: Array = lab_tl[_lab_i]
	game.inputs[1] = {"m": st[1], "b": st[2]}
	_lab_t += dt
	if _lab_t >= st[0]:
		_lab_i += 1
		_lab_t = 0.0
	return st[3]


func lab_report() -> void:
	for k in lab_m.keys():
		if str(k).begins_with("_"):
			lab_m.erase(k)
		elif lab_m[k] is float:
			lab_m[k] = snappedf(lab_m[k], 0.01)
	print("LAB %s %s" % [Net.lab, JSON.stringify(lab_m)])
	lab_tl = []
	game.get_tree().quit()


# ------------------------------------------------------------------ unstuck + bug reports (scripts/bugs.gd)
## UNSTUCK (pause menu). The server calls unstuck_allowed(p), then unstuck_point(p), drops holds / clears the
## knock-out, then unstuck(p, at). Override the first two when your mode's spawn spot is wrong mid-game
## (a team side, your own yard, a track checkpoint) or when unstucking would be a cheat (carrying the
## objective, mid-turn, a countdown).

## Where to put a stuck player. Default: their spawn spot (first one with floor under it and room for a body).
func unstuck_point(p) -> Vector3:
	var idx := maxi(0, Net.players.keys().find(p.peer_id))
	var cands: Array = []
	for i in 8:
		cands.append(spawn_point(p.peer_id, (idx + i) % 12))
	return safe_spot(p, cands)


## "" = allowed, otherwise the reason shown to the player.
func unstuck_allowed(_p) -> String:
	return ""


## Do the teleport (respawn: clears velocity, leaves the vehicle). Modes with more state override it.
func unstuck(p, at: Vector3) -> void:
	respawn(p, at)


## One short line about this player's situation in this mode, for bug reports (server, keep it cheap).
func debug_summary(_p) -> String:
	return ""


## The first candidate with solid floor under it (above kill_y) and room for a body, lifted to stand on
## that floor. None fits: the first one, unchanged.
func safe_spot(p, cands: Array) -> Vector3:
	for c in cands:
		var at = standing_spot(p, c)
		if at != null:
			return at
	return cands[0] if not cands.is_empty() else spawn_center


## c moved onto the floor below it (searching from 1.5 m above, down to 8 m below), or null if there is no
## floor or a body wouldn't fit there.
func standing_spot(p, c: Vector3):
	var space := get_world_3d().direct_space_state
	var ex: Array = []
	for o in players():
		ex.append(o.get_rid())
	var q := PhysicsRayQueryParameters3D.create(c + Vector3.UP * 1.5, c + Vector3.DOWN * 8.0)
	q.exclude = ex
	q.collision_mask = 1
	var hit := space.intersect_ray(q)
	if hit.is_empty() or hit.position.y < kill_y + 1.0 or hit.normal.y < 0.6:
		return null
	var at: Vector3 = hit.position + Vector3.UP * 1.0
	var sq := PhysicsShapeQueryParameters3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.36
	cap.height = 1.6
	sq.shape = cap
	sq.transform = Transform3D(Basis(), at + Vector3.UP * 0.05)
	sq.exclude = ex
	sq.collision_mask = 1
	for h in space.intersect_shape(sq, 8):
		var col = h.get("collider")
		if col != null and not (col is RigidBody3D):
			return null   # inside a wall / static thing (loose props get pushed aside, that's fine)
	return at


# ------------------------------------------------------------------ world buttons (scripts/world_buttons.gd)
## Aim-and-click buttons on objects, for any mode (no floor pads). `buttons` makes this mode's node the first
## time it's read (read it in build_static(), which runs on every peer, so the node path matches):
##   buttons.add(self, "shop.melon", parent, WorldButtons.face(pos, normal, text_up), {"label": "WATERMELON", ...})
## and implement on_button(pid, bid) (+ the optional hooks listed in world_buttons.gd). game.gd runs
## wb_pre() before the mode's tick (the input mask, hold-to-use) and wb_post() after it.
const WorldButtons = preload("res://scripts/world_buttons.gd")
const WorldButtonsLab = preload("res://scripts/world_buttons_lab.gd")
const PadLab = preload("res://scripts/pad_lab.gd")
var _wbtn = null
var _wb_lab = null
var _pad_lab = null   # --lab=pad_* (scripts/pad_lab.gd): controller coverage + get in / out of vehicles on a pad
var buttons:
	get:
		if _wbtn == null:
			_wbtn = WorldButtons.new(self)
			add_child(_wbtn)
		return _wbtn


## Server: is this player aiming at one of this mode's world buttons (in reach)?
func button_hover(pid: int) -> bool:
	return _wbtn != null and _wbtn.hovering(pid)


func wb_pre(dt: float, playing: bool) -> void:
	if playing and Net.lab.begins_with("wbtn_"):
		if _wb_lab == null:
			_wb_lab = WorldButtonsLab.new(self)
		_wb_lab.tick(dt)
	if playing and Net.lab.begins_with("pad_"):
		if _pad_lab == null:
			_pad_lab = PadLab.new(self)
		_pad_lab.tick(dt)
	if _wbtn == null:
		return
	_wbtn.filter(game.inputs)
	if playing:
		_wbtn.tick(dt)


func wb_post() -> void:
	if _wbtn != null:
		_wbtn.filter(game.inputs)
