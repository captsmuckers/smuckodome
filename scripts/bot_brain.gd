extends RefCounted
## Shared helpers for the modes' bots (mode.bot_input(pid, t), server side). See docs/designs/bots.md.
## - skill(pid): 0.35..1.0, fixed per bot for the match: how well it aims, times and decides. A match of bots
##   mixes sharp and sloppy ones, so it isn't uniform.
## - mem(mode, pid): a per-bot Dictionary that lives as long as the mode (a new match starts clean).
## - steer(mode, p, to, ...): a move stick toward `to` that notices when the bot isn't getting anywhere:
##   it sidesteps and hops first, and after STUCK_TP seconds uses the mode's UNSTUCK (unstuck_point /
##   unstuck), the same thing a person gets from the pause menu.
## - press(m, bit, want): turn "I want this button" into presses (edges) for modes that act on a press.
## Bots read only what a player could see: the modes' bot code is reviewed for that (no hidden roles, no
## positions behind walls they couldn't know).

const STUCK_CHECK := 1.2   # seconds between progress checks
const STUCK_MOVE := 0.35   # metres a walking bot must make per check
const STUCK_TP := 9.0      # stuck this long (not getting closer at all): UNSTUCK


## How good this bot is, 0.35 (sloppy) .. 1.0 (sharp). Stable for a peer id within one run of the game
## (a new server run deals new skills, so lab bots with fixed ids don't always put the sloppy ones on the
## same team); `Net.players[pid].skill` (if anything sets it) wins.
static var _salt := -1


static func skill(pid: int) -> float:
	var pl: Dictionary = Net.players.get(pid, {})
	if pl.has("skill"):
		return clampf(float(pl.skill), 0.0, 1.0)
	if _salt < 0:
		_salt = randi() % 100000
	var h := absi(hash(str(pid) + str(pl.get("name", "")) + str(_salt)))
	return 0.35 + 0.65 * float(h % 1000) / 999.0


## Reaction delay in seconds (sharp bots ~0.2 s, sloppy ones ~0.7 s).
static func reaction(pid: int) -> float:
	return lerpf(0.75, 0.18, skill(pid))


## Aim error in metres at the target (sloppy bots miss by up to `worst`).
static func aim_error(pid: int, worst := 2.0) -> Vector3:
	var e := (1.0 - skill(pid)) * worst
	return Vector3(randf_range(-e, e), 0.0, randf_range(-e, e))


## Per-bot memory for this mode instance (cleared with the mode).
static func mem(mode: Node, pid: int) -> Dictionary:
	if not mode.has_meta("bot_mem"):
		mode.set_meta("bot_mem", {})
	var all: Dictionary = mode.get_meta("bot_mem")
	if not all.has(pid):
		all[pid] = {"_sk": skill(pid)}
	all[pid]["_seen"] = clock()
	return all[pid]


## The bodies in `bodies` that bots drive right now (they asked for mem() in the last second), in order.
## Roles (a skirmisher, a raider, the gunner) are handed out among these, so people never get one and labs
## (whose stand-ins count as people for titles) still get them.
static func driven(mode: Node, bodies: Array) -> Array:
	var all: Dictionary = mode.get_meta("bot_mem", {})
	var now := clock()
	return bodies.filter(func(b): return is_instance_valid(b) and all.has(b.peer_id) and now - float(all[b.peer_id].get("_seen", -9.0)) < 1.0)


## A move stick (camera-relative world x/z) toward `to`. `arrive` = the stick eases off inside that radius.
## Stuck handling: no progress for a few checks -> sidestep + jump; STUCK_TP seconds -> the mode's unstuck.
## Returns {"m": Vector2, "b": jump bit (1) or 0}.
static func steer(mode: Node, p, to: Vector3, arrive := 0.6, speed := 1.0) -> Dictionary:
	var m := mem(mode, p.peer_id)
	var now := clock()
	var pos: Vector3 = p.global_position
	var d := Vector3(to.x - pos.x, 0.0, to.z - pos.z)
	var dist := d.length()
	var out := {"m": Vector2.ZERO, "b": 0}
	if dist < arrive:
		m["_st_t"] = now
		m["_st_p"] = pos
		m["_st_n"] = 0
		m["_st_since"] = now
		return out
	var dir := d / dist
	# progress checks
	if not m.has("_st_t"):
		m["_st_t"] = now
		m["_st_p"] = pos
		m["_st_n"] = 0
		m["_st_since"] = now
	if now - float(m._st_t) > STUCK_CHECK:
		var moved := Vector2(pos.x - m._st_p.x, pos.z - m._st_p.z).length()
		if moved < STUCK_MOVE and not p.frozen and p.knocked <= 0.0:
			m["_st_n"] = int(m._st_n) + 1
			m["_st_side"] = 1.0 if randf() < 0.5 else -1.0
			m["_st_dodge"] = now + 0.7
		else:
			m["_st_n"] = 0
			m["_st_since"] = now
		m["_st_t"] = now
		m["_st_p"] = pos
	if int(m._st_n) > 0 and now - float(m._st_since) > STUCK_TP:
		unstuck(mode, p)
		m["_st_n"] = 0
		m["_st_since"] = now
		return out
	if int(m._st_n) > 0 and now < float(m.get("_st_dodge", 0.0)):
		var side := Vector3(-dir.z, 0, dir.x) * float(m.get("_st_side", 1.0))
		dir = (side * 0.9 + dir * 0.3).normalized()
		out["b"] = 1 if int(m._st_n) >= 2 and fmod(now, 0.6) < 0.1 else 0
	var s := speed * clampf(dist / maxf(arrive * 2.0, 0.01), 0.4, 1.0)
	out["m"] = Vector2(dir.x, dir.z) * s
	return out


## Game time in seconds (physics frames: labs run with --fixed-fps faster than the wall clock).
static func clock() -> float:
	return float(Engine.get_physics_frames()) / float(Engine.physics_ticks_per_second)


## Use the mode's UNSTUCK on a bot (if the mode allows it right now).
static func unstuck(mode: Node, p) -> bool:
	if not is_instance_valid(p) or str(mode.unstuck_allowed(p)) != "":
		return false
	if p.grab_target != null and p.has_method("_release"):
		p._release()
	p.knocked = 0.0
	mode.unstuck(p, mode.unstuck_point(p))
	return true


## Press a button bit on a rising edge only: `want` held = one press, then released for a tick.
static func press(m: Dictionary, bit: int, want: bool) -> int:
	var key := "_pr%d" % bit
	if not want:
		m[key] = false
		return 0
	if bool(m.get(key, false)):
		m[key] = false
		return 0
	m[key] = true
	return bit


## The nearest of `bodies` to pos (null if none).
static func nearest(pos: Vector3, bodies: Array):
	var best = null
	var bd := 1e9
	for b in bodies:
		if b == null or not is_instance_valid(b):
			continue
		var dd: float = pos.distance_to(b.global_position)
		if dd < bd:
			bd = dd
			best = b
	return best


## Flat direction from a to b (y = 0), or Vector3.ZERO.
static func flat_dir(a: Vector3, b: Vector3) -> Vector3:
	var d := Vector3(b.x - a.x, 0.0, b.z - a.z)
	return d.normalized() if d.length() > 0.01 else Vector3.ZERO
