extends RefCounted
## Shooter handling as data (docs/designs/game_feel_guide.md, "Shooters"): one table per mode, one row per
## weapon, plus the weight classes they share. Everything here is plain numbers so it carries over to the
## Unity port unchanged (docs/designs/unity_port_plan.md); the modes read it on the server (spread, reload
## stages, raise / swap / aim times, the input buffer) and on the client (recoil kicks, the crosshair, the
## same timers predicted so the local shot happens on the frame of the press).
##
## Units: times in seconds, recoil in degrees of camera kick per shot ([up, right]), Deadline spread in
## radians (its hitscan code works in radians), paintball spread in degrees (guns.gd works in degrees).
##
## Recoil is a fixed, learnable pattern per weapon: shot i of a burst kicks the camera by pattern[i]; past the
## end the last LOOP entries repeat. The kick lands AFTER the shot leaves (the camera moves for the next one),
## so the first shot after a pause goes exactly where the crosshair was. When the trigger has been off for
## RECOVER_DELAY the camera drifts back by what the burst kicked (never past where the burst began, so a
## player who pulled down against it isn't dragged further); after RESET_T off the pattern starts over.
## Aiming down sights scales the kick by ADS_RECOIL.
##
## Time to kill (the design numbers, guide: "write it down per mode"); scripts/feel labs print them from the
## live tables (deadline_gunfeel / paintball_gunfeel "ttk"), so this comment can be checked:
##   PAINTBALL (100 HP, regen after 4.5 s quiet; guns.gd WEAPONS):
##     MARKER   20 body / 32 head   -> 5 body hits, 4 heads (0.48 s of fire at 0.12 s)      guide: 3-5 body hits
##     SLUGGER  55 body / 91 head   -> 2 body hits, 2 heads (0.75 s)                         heavy: fewer, slower
##     SPLATTER 8 x 13 (falloff to x0.3 by 18 m) -> 1 shot point-blank, 2 at 6-10 m
##   DEADLINE (zombie HP = hp_for(round) x kind: 100, 160, 220 ... 520 at round 8, then x1.12 a round;
##     headshots x2, an upgrade x2):
##     round 1 INFECTED (100): P9 3 body / 2 heads (dmg 34, was 30 = 4 body: off the guide's 1-3), SMG 3,
##       AR-7 2, PUMP 1 close, DMR 1          guide: 1-3 hits early
##     round 3 (220): P9 7 / 4 heads, SMG 6, AR-7 3, DMR 1 -> the wall guns take over (designed: rounds 3-8)
##     round 8 (520): SMG 14, AR-7 7 / 4 heads, LMG 7, DMR 2; upgraded AR-7 4 / 2 heads
##   Damage numbers were left alone except the P9 (30 -> 34) so a round-1 body kill is 3 hits, not 4.

const BUFFER_T := 0.12          # an early press of fire / reload / swap / melee still happens this long after
const RECOVER_DELAY := 0.09     # trigger off this long: the camera starts drifting back
const RECOVER_RATE := 9.0       # per second (exponential) back toward where the burst began
const RESET_T := 0.25           # trigger off this long: the next shot is shot 0 of the pattern again
const ADS_RECOIL := 0.6         # aiming down sights: kick x
const LOOP := 4                 # past the pattern's end, its last LOOP kicks repeat

## Weight classes: raise = time from the end of a sprint to the first shot; swap = time from the swap press to
## the first shot with the new gun; ads_in / ads_out = time to fully aim down sights and back (leaving is faster).
const CLASSES := {
	"light": {"raise": 0.15, "swap": 0.30, "ads_in": 0.15, "ads_out": 0.12},
	"medium": {"raise": 0.22, "swap": 0.45, "ads_in": 0.20, "ads_out": 0.16},
	"heavy": {"raise": 0.30, "swap": 0.65, "ads_in": 0.25, "ads_out": 0.20},
}

## Reload stages (fractions of the weapon's reload time): the magazine comes out by "out", goes in at "in" (the
## ammo counts from that moment: a reload cancelled after it keeps the rounds), the rest is chambering.
## Sprinting, swapping, a melee or a throw cancels whatever stage is left.
const STAGES := {"out": 0.3, "in": 0.65}

## DEADLINE (games/deadline/game.gd WEAPONS has dmg / cd / mag / reload; this has the handling).
## spread: hip = base hip-fire cone (radians, owner 2026-12-06: ~1 degree, shots go where the crosshair is),
## move = extra at full walking speed, air = extra off the ground, bloom = added per shot (decays after
## BLOOM_HOLD at BLOOM_DECAY / s, capped at bloom_max). Aimed down sights the cone shrinks to ads (x hip).
const DL_SPREAD := {"hip": 0.018, "move": 0.014, "air": 0.03, "bloom": 0.003, "bloom_max": 0.02, "ads": 0.0}
const DL_BLOOM_HOLD := 0.1
const DL_BLOOM_DECAY := 0.08
const DEADLINE := {
	"P9 PISTOL": {"class": "light", "pattern": [[1.2, 0.1], [1.1, -0.2], [1.0, 0.3], [1.0, -0.3]]},
	"KR-45 SMG": {"class": "light", "bloom": 0.002, "pattern": [[0.45, 0.05], [0.5, 0.1], [0.5, 0.15], [0.45, 0.2], [0.4, 0.1], [0.35, -0.1], [0.35, -0.2], [0.3, 0.15]]},
	"BR-3 BURST": {"class": "medium", "pattern": [[1.8, 0.3], [1.8, -0.25], [1.7, 0.35], [1.7, -0.3]]},   # (per pull: three rounds)
	"12G PUMP": {"class": "medium", "pattern": [[3.5, 0.4], [3.5, -0.4]], "stages": {"out": 0.2, "in": 0.8}},
	"AR-7 RIFLE": {"class": "medium", "pattern": [[0.7, 0.0], [0.75, 0.1], [0.8, 0.2], [0.7, 0.3], [0.6, 0.2], [0.55, -0.1], [0.5, -0.3], [0.5, -0.2], [0.45, 0.1]]},
	"DMR-14 MARKSMAN": {"class": "medium", "pattern": [[2.6, 0.2], [2.4, -0.3]]},
	"MK-40 LMG": {"class": "heavy", "bloom": 0.004, "pattern": [[0.6, 0.0], [0.65, -0.1], [0.6, -0.2], [0.5, -0.25], [0.4, -0.1], [0.35, 0.1], [0.35, 0.2], [0.3, 0.1]], "stages": {"out": 0.3, "in": 0.75}},
	".50 HAND CANNON": {"class": "medium", "pattern": [[4.5, 0.5], [4.5, -0.6]]},
	"MINIGUN": {"class": "heavy", "bloom": 0.004, "pattern": [[0.25, 0.1], [0.25, -0.1], [0.2, 0.15], [0.2, -0.15]], "stages": {"out": 0.3, "in": 0.75}},
	"ROCKET LAUNCHER": {"class": "heavy", "pattern": [[3.0, 0.0]]},
	"THE MELTDOWN": {"class": "medium", "pattern": [[2.0, 0.3], [2.0, -0.3]]},
	"RIPSAW DISC": {"class": "medium", "pattern": []},
	"FLAMETHROWER": {"class": "medium", "pattern": []},
	"SONIC CANNON": {"class": "medium", "pattern": []},
	"CHAINSAW": {"class": "medium", "pattern": []},
	"FLARE GUN": {"class": "light", "pattern": []},
	"MACHETE": {"class": "light", "pattern": []},
	"FRAG GRENADES": {"class": "light", "pattern": []},
	"BEEPER DECOY": {"class": "light", "pattern": []},
	"DUD GRENADE": {"class": "light", "pattern": []},
}

## PAINTBALL (scripts/modes/paintball/guns.gd WEAPONS has dmg / cd / mag / spread / bloom; this has the
## handling). The random camera kick (guns.gd "recoil" x 0.8-1.2, random sideways) became these patterns,
## and guns.gd's bloom was cut to a little (marker 0.45 -> 0.2 a ball, cap 3 -> 1.2 degrees).
const PAINTBALL := {
	"marker": {"class": "light", "pattern": [[0.5, 0.05], [0.55, 0.12], [0.55, 0.18], [0.5, 0.1], [0.45, -0.05], [0.45, -0.15]]},
	"splatter": {"class": "medium", "pattern": [[2.4, 0.2], [2.4, -0.2]], "stages": {"out": 0.25, "in": 0.7}},
	"slugger": {"class": "heavy", "pattern": [[3.0, 0.3], [3.0, -0.35]]},
}


static func row(table: Dictionary, wname: String) -> Dictionary:
	return table.get(wname, {"class": "medium", "pattern": []})


static func cls(table: Dictionary, wname: String) -> Dictionary:
	return CLASSES[str(row(table, wname).get("class", "medium"))]


## The kick of shot i (0 = the first of a burst) as Vector2(up, right) degrees.
static func kick(table: Dictionary, wname: String, i: int) -> Vector2:
	var pat: Array = row(table, wname).get("pattern", [])
	if pat.is_empty():
		return Vector2.ZERO
	var k := i
	if k >= pat.size():
		var lp := mini(LOOP, pat.size())
		k = pat.size() - lp + (i - pat.size()) % lp
	return Vector2(float(pat[k][0]), float(pat[k][1]))


## A reload's plan: {"t": total seconds, "in": seconds from the start until the ammo counts}.
static func reload_plan(table: Dictionary, wname: String, total: float) -> Dictionary:
	var st: Dictionary = row(table, wname).get("stages", STAGES)
	return {"t": total, "in": total * float(st.get("in", STAGES["in"])), "out": total * float(st.get("out", STAGES["out"]))}


## One step of the aim-down-sights blend (0 hip .. 1 aimed): in over ads_in, out over ads_out.
static func ads_step(k: float, want: bool, table: Dictionary, wname: String, dt: float) -> float:
	var c := cls(table, wname)
	if want:
		return minf(1.0, k + dt / maxf(0.01, float(c.ads_in)))
	return maxf(0.0, k - dt / maxf(0.01, float(c.ads_out)))


## Deadline's hitscan cone (radians, either side of the crosshair) for a person with a camera.
## speed = horizontal m/s, air = off the ground, bloom = the sustained-fire part, ads = 0..1.
static func dl_spread(wname: String, ads: float, speed: float, air: bool, bloom: float) -> float:
	var s: float = DL_SPREAD.hip + clampf(speed / 5.5, 0.0, 1.5) * DL_SPREAD.move + (DL_SPREAD.air if air else 0.0) + bloom
	return lerpf(s, s * DL_SPREAD.ads, clampf(ads, 0.0, 1.0))


static func dl_bloom_add(wname: String) -> float:
	return float(row(DEADLINE, wname).get("bloom", DL_SPREAD.bloom))


## The input buffer: remember a press, then ask whether it is still wanted (and use it up).
static func buf_press(buf: Dictionary, action: String, now: float) -> void:
	buf[action] = now


static func buf_want(buf: Dictionary, action: String, now: float) -> bool:
	return buf.has(action) and now - float(buf[action]) <= BUFFER_T


static func buf_take(buf: Dictionary, action: String) -> void:
	buf.erase(action)


## Hip-fire spread is rolled from the shot itself (review 3, finding 1): the server and the shooter's own client
## seed the same generator from the shooter's peer id, the shot's number (the server's s.fired, the client's
## local_shot.gd n: the trigger-up / refusal counts keep the two in step) and the ray within the shot (k: a
## burst round, a pellet), so the tracer and the predicted marker show the shot the server really fired.
static func shot_rng(pid: int, n: int, k: int) -> RandomNumberGenerator:
	var r := RandomNumberGenerator.new()
	r.seed = (pid * 73856093) ^ (n * 19349663) ^ ((k + 1) * 83492791)
	return r


## (labs) How far `d` points off `aim`, in the aim's own frame (x sideways, y up; tan of the angle): comparable
## between the client and the server even when their aims differ a hair.
static func dev_of(aim: Vector3, d: Vector3) -> Vector2:
	aim = aim.normalized()
	var side := aim.cross(Vector3.UP)
	if side.length() < 0.01:
		side = Vector3.RIGHT
	side = side.normalized()
	var up := side.cross(aim).normalized()
	var f := maxf(0.001, d.dot(aim))
	return Vector2(d.dot(side), d.dot(up)) / f


## (labs) The client's own predicted rays against the server's real ones, shot number and ray matched: the same
## direction off the crosshair (its size may differ a hair: each side measures its own velocity / bloom).
static func dev_match(srv_log: Array, pid: int, cl: Array) -> Dictionary:
	var sv := {}
	for e in srv_log:
		if int(e[0]) == pid:
			sv["%d:%d" % [int(e[1]), int(e[2])]] = e[3]
	var out := {"matched": 0, "wide": 0, "bad": 0, "client": cl.size(), "server": sv.size(), "worst": 0.0}
	for e in cl:
		var key := "%d:%d" % [int(e[0]), int(e[1])]
		if not sv.has(key):
			continue
		var a: Vector2 = sv[key]
		var c: Vector2 = e[2]
		out.matched = int(out.matched) + 1
		if a.length() > 0.004:
			out.wide = int(out.wide) + 1
		var err := (a - c).length()
		out.worst = maxf(float(out.worst), snappedf(err, 0.0001))
		if err > 0.3 * maxf(a.length(), c.length()) + 0.002:
			out.bad = int(out.bad) + 1
	return out
