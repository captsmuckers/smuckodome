extends RefCounted
## SENTAI vs KAIJU's labs (./lab.sh sentai_<x>, META.labs) and screenshot setups (--lab=sentai_shot_<x>).
## One object per peer while Net.lab is a sentai_ scenario; game.gd calls in at its hooks. m = the mode's lab_m
## (printed by lab_report as the LAB line).
##
##   sentai_city     the small kaiju flattens buildings; the city target ends the match for the kaiju
##   sentai_foot     the heroes beat the human-size kaiju on foot (punch chains, launchers, specials, poses)
##   sentai_hits     hit-stop, impact frames, launchers, juggles, specials, title cards, flings all fire (host screen)
##   sentai_grow     the grow meter fills on its own: KYODAIKA, the body parked inside the giant
##   sentai_combine  out-of-sync presses must not combine; in sync they do (not forced)
##   sentai_robot    legs walk, opposite legs trip, wound-up arm punches land
##   sentai_mech     the drawn fist goes FORWARD on a punch (it went backwards before v3), a parry, the EMBLEM
##                   BUSTER, the robot's weight (it speeds up over ~half a second)
##   sentai_final    phase 2 -> 3: the giant falls (it doesn't kneel), rises as the FINAL FORM, its breath beam fires
##   sentai_super    SUPER GATTAI: GOLD's cannon docks when the final form is out (and not before)
##   sentai_finish   the FINAL ATTACK only after SUPER GATTAI; the squad wins; the boom waits for the voice line
##   sentai_scale    12 players: 2 kaiju, 2 squads, 2 robots
##   sentai_match    one whole bot match: phases 1 -> 2 -> 3 in order, ends on a win condition
##   sentai_net      a real --join client sees and hears all three phases
##   sentai_voices   every colour's voice lines (calls, specials, kiai, yatta, nani) and every shared line
##   sentai_procgen  the procedural city's generator + validator on 200 seeds, nothing built (procgen.gd)
##   sentai_seed_net a --join client and a late joiner build the same generated city as the host
##   sentai_face     the drawn kaiju faces where it walks (2026-12-06: the human-size one walked backwards), for a
##                   kaiju driven like a person (a stick, the camera looking elsewhere) and for the bot kaiju, on
##                   the street and as a giant

const Audio = preload("res://scripts/audio.gd")
const Procgen = preload("res://games/sentai/procgen.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")

var g          # the mode (game.gd)
var m: Dictionary
var t := 0.0
var done := false
var net_wait := false
var phases: Array = []   # (match) [kaiju pid, phase, at]
var _rs := {}


func _init(mode) -> void:
	g = mode
	m = mode.lab_m


# ================================================================== hooks from game.gd

func note(key: String, at: float) -> void:
	if not m.has(key):
		m[key] = snappedf(at, 0.1)


func count(key: String) -> void:
	m[key] = int(m.get(key, 0)) + 1


func caption(text: String) -> void:
	var caps: Array = m.get("_caps", [])
	caps.append(text)
	m["_caps"] = caps


func vo(colour: String, line: String, ev: String) -> void:
	if Net.lab == "sentai_voices":
		var d: Dictionary = m.get("_vo", {})
		d["%s/%s" % [colour, line]] = ev
		m["_vo"] = d


func _kp() -> int:
	return g.K.keys()[0] if not g.K.is_empty() else 0


func setup() -> void:
	match Net.lab:
		"sentai_net":
			for pid in g.K:
				g.K[pid].grow = 0.85
		"sentai_combine", "sentai_robot", "sentai_final", "sentai_super", "sentai_finish", "sentai_scale", \
				"sentai_shot_giant", "sentai_shot_final", "sentai_shot_super", "sentai_shot_finish", "sentai_shot_sync", "sentai_shot_mech", \
				"sentai_mech":
			for pid in g.K:
				g.K[pid].grow = 1.0
		"sentai_shot_results":   # (screenshot: the city falls right away, then the results card)
			for i in g.city.size():
				if g._flat / g.city_total < g.CITY_TARGET - 0.02:
					g._flatten(i, 0)


## Bot inputs a lab replaces (null = the normal bot).
func bot_override(pid: int):
	var kaiju: bool = g.K.has(pid)
	match Net.lab:
		"sentai_shot_moves":   # (screenshots) everyone stands still; the host does the move asked for
			if pid == 1 and g.HR.has(1):
				return _move_input()
			return {}
		"sentai_shot_mech", "sentai_mech":   # (the robot's own lab / screenshots) once it's built, the lab drives it
			if int(g.SQ[0].st) == 2 and kaiju:
				return {"m": Vector2.ZERO, "a": g._pl(pid).aim_flat, "b": 0}
			if int(g.SQ[0].st) == 2 and g._pilot_sq(pid) >= 0:
				return _mech_input(pid)
		"sentai_city":
			if not kaiju:
				# (the city's own test: the kaiju alone with it, wrecking and winning. Since the hero bots walk
				# round the blocks (game.gd _route, 2026-12-05) they reach it: it flattened 2-7 buildings in 25 s,
				# not 12, and now and then they beat it before the last building fell.)
				return {}
		"sentai_foot":
			if kaiju:
				return {}   # (a kaiju that stands there and takes it)
		"sentai_seed_net":
			return {}   # (nothing happens: the city stands while the clients join)
		"sentai_shot_kaiju":   # (screenshot) the host's kaiju walks a slow circle, the camera looking on from the side
			if not kaiju:
				return {}
			# --shot-move=side: across the picture (+X); else toward the camera (+Z). The aim (camera) stays put.
			var side := OS.get_cmdline_user_args().has("--shot-move=side")
			return {"m": Vector2(0.35, 0.0) if side else Vector2(0.0, 0.35), "a": Vector3(0, 0, -1), "b": 0}
		"sentai_face":
			if not kaiju:
				return {}   # (the heroes stand by: nothing flings or launches the kaiju)
			if pid == _face_human():
				# like a person: a stick that sweeps round, the camera (aim) looking off to one side the whole time
				var a: float = g._now * 0.45
				return {"m": Vector2(cos(a), sin(a)), "r": Vector2(cos(a), sin(a)), "a": Vector3(1, 0, 0.3).normalized(), "b": 0}
		"sentai_hits", "sentai_shot_hit", "sentai_shot_card":
			if kaiju:   # it stands in the plaza and lashes out at whoever is close
				var p = g._pl(pid)
				var h = g._nearest_small_hero(p.global_position)
				var aim: Vector3 = p.aim_flat
				if h != null:
					var d: Vector3 = h.global_position - p.global_position
					aim = Vector3(d.x, 0, d.z).normalized() if Vector2(d.x, d.z).length() > 0.1 else aim
				var b := (4 if g._pulse(g._now, 1.3, 0.0) else 0) | (8 if g._pulse(g._now, 3.6, 0.5) else 0)
				return {"m": Vector2.ZERO, "a": aim, "b": b}
		"sentai_grow":
			if not kaiju and g.HR.has(pid):
				var s: Dictionary = g.SQ[int(g.HR[pid].sq)]
				if int(s.st) == 0 and int(s.open) == 0:
					return {}   # (the grow meter alone)
		"sentai_final", "sentai_super", "sentai_shot_final":
			if kaiju and int(g.K[pid].form) >= 2 and int(g.K[pid].st) == 2:
				return {"m": Vector2.ZERO, "a": g._pl(pid).aim_flat, "b": 8 if g._pulse(g._now, 1.0, 0.0) else 0}
	return null


func out_of_sync(s: Dictionary) -> bool:
	return Net.lab in ["sentai_combine", "sentai_shot_sync"] and float(s.open_t) < 6.0


func on_end(winners: Array) -> void:
	m["winner"] = "kaiju" if not winners.is_empty() and g.is_it(winners[0]) else "squad"
	m["ended_at"] = snappedf(g._now, 1.0)
	m["city"] = snappedf(g._flat / maxf(g.city_total, 1.0), 0.01)
	if not g.K.is_empty():
		m["mood"] = snappedf(float(g.K[_kp()].mood), 0.01)


# ================================================================== server, every tick in play

func tick(dt: float) -> void:
	t += dt
	var kp := _kp()
	for pid in g.K:   # (every lab) the phases each kaiju went through, in order
		var ph: int = g.kphase(g.K[pid])
		var last := -1
		for e in phases:
			if int(e[0]) == pid:
				last = int(e[1])
		if ph != last:
			phases.append([pid, ph, snappedf(g._now, 1.0), roundi(100.0 * g._flat / maxf(g.city_total, 1.0))])
		if int(g.K[pid].st) in [0, 2] and not m.has("hp%d" % ph):
			m["hp%d" % ph] = roundi(float(g.K[pid].hpmax))   # (the kaiju's HP in each phase: the balance sweeps)
	if done:
		return
	match Net.lab:
		"sentai_shot_finish", "sentai_shot_super", "sentai_shot_final":   # (screenshots: fast-forward to the phase)
			if int(g.SQ[0].st) == 2 and kp != 0 and int(g.K[kp].st) == 2:
				if int(g.K[kp].form) == 1:
					g.K[kp].hp = 0.0
				elif Net.lab == "sentai_shot_finish" and bool(g.SQ[0].sup):
					g.K[kp].hp = 0.0
		"sentai_shot_giant":
			pass
		"sentai_shot_mech":
			_mech_tick()
		"sentai_mech":
			_mech_lab()
		"sentai_shot_card":
			if g.HR.has(1) and fmod(g._now, 1.4) < dt and g._now > 1.0:
				g._pose(1)
				g._special(1)
		"sentai_city":
			_city()
		"sentai_foot":
			_foot()
		"sentai_hits":
			_hits()
		"sentai_grow":
			_grow()
		"sentai_combine":
			_combine()
		"sentai_robot":
			if int(g.SQ[0].st) == 2:
				_robot(dt)
			if t > 60.0:
				finish(false, "robot never ready")
		"sentai_final":
			_final()
		"sentai_super":
			_super()
		"sentai_finish":
			_finish()
		"sentai_voices":
			_voices()
		"sentai_face":
			_face_server()
		"sentai_scale":
			m["kaiju"] = g.K.size()
			m["squads"] = g.SQ.size()
			var robots := 0
			for s in g.SQ:
				if int(s.st) == 2:
					robots += 1
			m["robots_max"] = maxi(int(m.get("robots_max", 0)), robots)
			if int(m.robots_max) >= 2 or t > 90.0:
				finish(g.K.size() == 2 and g.SQ.size() == 2 and int(m.robots_max) >= 2, "expected 2 kaiju, 2 squads, 2 robots")
		"sentai_net":
			# (net) shortcuts so the real-time client sees all three phases in ~2 minutes: smaller giants, no city win
			for pid in g.K:
				var k: Dictionary = g.K[pid]
				if int(k.st) == 2 and not k.has("_lab_cut"):
					k["_lab_cut"] = true
					k.hp = minf(float(k.hp), 110.0)
					k.hpmax = k.hp
				if int(k.st) == 5:
					k.erase("_lab_cut")


## (match, every lab) after the round machine's tick.
func server_after(_dt: float) -> void:
	if Net.lab == "sentai_match" and g.phase == "done" and not done:
		_match_done()


# ================================================================== the labs

func _city() -> void:
	var kp := _kp()
	m["flat"] = g._flat_list.size()
	m["share"] = snappedf(g._flat / maxf(g.city_total, 1.0), 0.01)
	if t > 25.0 and not m.has("forced"):
		m["forced"] = true
		m["flat_by_kaiju_25s"] = g._flat_list.size()
		m["share_by_kaiju_25s"] = snappedf(g._flat / maxf(g.city_total, 1.0), 0.001)   # (procgen sweeps: the city share, not the count)
		for i in g.city.size():   # the rest of the city "falls" at once: the kaiju must win
			if g.city[i].up and g._flat / g.city_total < g.CITY_TARGET - 0.01:
				g._flatten(i, kp)
	if g.phase == "play" and g._ending > 0.0:
		m["kaiju_won"] = g._end_ids == g.it_ids()
		var body_ok := true
		for i in g._flat_list:
			if (g.city[i].body as StaticBody3D).collision_layer != 0:
				body_ok = false
		m["colliders_off"] = body_ok
		finish(int(m.flat_by_kaiju_25s) >= 3 and bool(m.kaiju_won) and body_ok, "kaiju flattened <3 buildings in 25 s, or no kaiju win")
	elif t > 60.0:
		finish(false, "no end")


func _foot() -> void:
	var kp := _kp()
	if kp != 0:
		m["kaiju_hp"] = snappedf(float(g.K[kp].hp), 0.1)
		if int(g.K[kp].st) == 1:
			m["grew_by_hp"] = bool(g.K[kp].by_hp)
			m["poses"] = g.poses.values().reduce(func(a, b): return a + b, 0)
			finish(bool(g.K[kp].by_hp) and int(m.poses) >= 2 and int(m.get("launches", 0)) >= 1 and int(m.get("specials", 0)) >= 1,
				"kaiju didn't fall to the heroes, or no poses / launchers / specials")
	if t > 120.0:   # (game time: the heroes win in 55-65 s; the grow meter fills by itself at 100 s. 2026-12-05: the ~1 in 4 failures
		# were never CPU load: bots stuck on a building, then a kaiju knocked into a block they could not walk into)
		finish(false, "heroes never beat the kaiju in 120 s")


func _hits() -> void:
	var kp := _kp()
	if kp != 0:
		g.K[kp].hp = maxf(float(g.K[kp].hp), 30.0)   # (it stays small for the whole test)
		g.K[kp].grow = 0.0
	if t > 20.0 and int(m.get("fx_spark", 0)) == 0 and not m.has("forced_fling") and kp != 0:
		# (v3: the squad now keeps it stunned and rolls out of its sweeps, so some runs had no fling at all in 30 s;
		# the fling's effects are still checked: the kaiju flings the nearest hero once)
		var h = g._nearest_small_hero(g._pl(kp).global_position)
		if h != null:
			m["forced_fling"] = true
			g.HR[h.peer_id].inv = 0.0
			g.HR[h.peer_id].roll_t = 0.0
			g._fling(h, h.global_position - g._pl(kp).global_position, 10.0, kp, 0.8)
	if t < 30.0:
		return
	var v = g.view
	m["hitstops"] = v.n_hitstop if v != null else -1
	m["impact_frames"] = v.n_impact if v != null else -1
	m["cards"] = v.n_cards if v != null else -1
	var need := {"fx_hit": 25, "fx_launch": 1, "juggles": 1, "specials": 2, "fx_card": 2, "fx_spark": 1}
	var bad: Array = []
	for key in need:
		if int(m.get(key, 0)) < int(need[key]):
			bad.append("%s %d < %d" % [key, int(m.get(key, 0)), int(need[key])])
	if v != null and (v.n_hitstop < 10 or v.n_impact < 1 or v.n_cards < 1):
		bad.append("host screen: hit-stops %d, impact frames %d, cards %d" % [v.n_hitstop, v.n_impact, v.n_cards])
	if not bad.is_empty():
		m["bad"] = bad
	finish(bad.is_empty(), "hit-stop / launcher / special events missing (see bad)")


func _grow() -> void:
	var kp := _kp()
	if kp == 0:
		return
	m["grow"] = snappedf(float(g.K[kp].grow), 0.01)
	if int(g.K[kp].st) == 2 and not m.has("giant_at"):
		m["giant_at"] = snappedf(g._now, 0.1)
		var body = g._pl(kp)
		m["parked"] = body != null and body.freeze and body.global_position.y > g.GIANT_Y - 0.5
		finish(g._now < g.GROW_TIME + g.GROW_ANIM + 1.0 and bool(m.parked) and int(g.K[kp].form) == 1, "too slow, not form 1, or the body isn't parked in the giant")
	if t > 130.0:
		finish(false, "never grew")


func _combine() -> void:
	var s: Dictionary = g.SQ[0]
	if not m.has("combined_at") and int(s.st) == 0 and int(s.open) == 1:
		m["open_at"] = m.get("open_at", snappedf(g._now, 0.1))
	if m.has("combined_at") and int(s.st) == 2:
		var parked := true
		for slot in s.slots:
			var p = g._pl(int(s.slots[slot]))
			if p != null and not p.freeze:
				parked = false
		m["pilots_parked"] = parked
		var early: bool = float(m.combined_at) - float(m.get("open_at", 0.0)) < 3.0
		var caps: Array = m.get("_caps", [])
		finish(parked and not early and not bool(m.combined_forced) and caps.has("GATTAI!!"), "combined during the out-of-sync phase, forced, or pilots not parked")
	if t > 60.0:
		finish(false, "never combined")


## Leg control: both legs push the same way (it walks), then opposite ways (it trips); arms wind up and punch.
func _robot(dt: float) -> void:
	var s: Dictionary = g.SQ[0]
	if _rs.is_empty():
		_rs = {"t": 0.0, "p0": s.pos}
	_rs.t = float(_rs.t) + dt
	var rt: float = _rs.t
	var kp := _kp()
	g.K[kp].hp = maxf(float(g.K[kp].hp), 20.0)   # (keep it standing for the whole test)
	var ll: int = g._pilot_of(s, "leg_l")
	var lr: int = g._pilot_of(s, "leg_r")
	var c: Vector3 = -(_rs.p0 as Vector3)
	var away := Vector2(c.x, c.z).normalized() if Vector2(c.x, c.z).length() > 3.0 else Vector2(1, 0)
	if rt < 3.0:
		for q in [ll, lr]:
			if q != 0:
				g.game.inputs[q] = {"m": away, "b": 0}
	elif rt < 3.1:
		m["walked_m"] = snappedf(((s.pos as Vector3) - (_rs.p0 as Vector3)).length(), 0.1)
	elif rt < 6.0:
		if ll != 0:
			g.game.inputs[ll] = {"m": away, "b": 0}
		if lr != 0:
			g.game.inputs[lr] = {"m": -away, "b": 0}
		m["tripped"] = int(g.trips.size() > 0 or float(s.stag) > 0.0) | int(m.get("tripped", 0))
	elif rt < 16.0:
		g.K[kp].pos = (s.pos as Vector3) + Vector3(-sin(float(s.yaw)), 0, -cos(float(s.yaw))) * 6.0
	else:
		finish(float(m.get("walked_m", 0.0)) > 6.0 and int(m.get("tripped", 0)) == 1 and int(m.get("arm_hits", 0)) >= 3,
			"legs didn't walk, didn't trip, or arms didn't land")


## Phase 2 -> 3: knocked out in phase 2 it FALLS (no kneeling, no finisher), rises as the final form with its own
## HP, parked higher, and its breath beam fires and lands.
func _final() -> void:
	var kp := _kp()
	if kp == 0:
		return
	var k: Dictionary = g.K[kp]
	if int(g.SQ[0].st) == 2 and int(k.st) == 2 and int(k.form) == 1 and not m.has("_knocked"):
		m["_knocked"] = true
		k.hp = 0.0
	if int(k.st) == 3 and int(k.form) == 1:
		m["knelt_in_phase2"] = true
	if int(k.st) == 5:
		m["rising"] = true
	if int(k.form) == 2 and int(k.st) == 2:
		m["final_hp"] = snappedf(float(k.hp), 1.0)
		var body = g._pl(kp)
		m["parked_high"] = body != null and body.global_position.y > g.FINAL_Y - 0.5
		var v = g.view
		if v != null and v.kmodels.has(kp):
			m["model_final"] = int(v.kmodels[kp].lf) == 2
		if int(m.get("sweeps", 0)) >= 1 or t > 70.0:
			var caps: Array = m.get("_caps", [])
			finish(bool(m.get("rising", false)) and not m.has("knelt_in_phase2") and caps.has("FINAL FORM!!") and bool(m.parked_high)
				and int(m.get("sweeps", 0)) >= 1 and bool(m.get("model_final", true)), "no fall-and-rise, knelt in phase 2, no final model, or no breath beam")
	if t > 80.0:
		finish(false, "never reached the final form")


func _super() -> void:
	var kp := _kp()
	if kp == 0:
		return
	var k: Dictionary = g.K[kp]
	var s: Dictionary = g.SQ[0]
	if int(s.st) == 2 and int(k.st) == 2 and int(k.form) == 1:
		if bool(s.sup) or float(s.sup_t) > 0.0:
			m["super_too_early"] = true
		if g._now - float(m.get("combined_at", 0.0)) > 4.0 and not m.has("_knocked"):
			m["_knocked"] = true
			k.hp = 0.0
	if int(k.form) == 2 and not m.has("final_at"):
		m["final_at"] = snappedf(g._now, 0.1)
	if m.has("super_at"):
		var v = g.view
		var shown := true
		if v != null and v.robots.has(0):
			shown = ((v.robots[0].node as Node3D).get_node("Body/Torso/Super") as Node3D).visible
		m["super_drawn"] = shown
		var caps: Array = m.get("_caps", [])
		m["robot_hp"] = snappedf(float(s.hp), 1.0)
		finish(not m.has("super_too_early") and caps.has("SUPER GATTAI!!") and float(s.hp) >= g.ROBOT_HP - 0.1 and shown
			and int(g.snd_n.get("st_vo_super_gattai", 0)) > 0 and int(g.snd_n.get("st_vo_super_kansei", 0)) > 0,
			"docked too early, no caption / voice, or the cannon isn't drawn")
	if t > 80.0:
		finish(false, "no SUPER GATTAI")


func _finish() -> void:
	var kp := _kp()
	if kp == 0:
		return
	var k: Dictionary = g.K[kp]
	var s: Dictionary = g.SQ[0]
	if int(s.st) == 2 and int(k.st) == 2 and not bool(s.sup) and int(k.form) == 1 and not m.has("_k1"):
		m["_k1"] = true
		k.hp = 0.0
	if int(s.st) == 2 and int(k.st) == 2 and bool(s.sup) and int(k.form) == 2 and not m.has("_k2"):
		m["_k2"] = true
		k.hp = 3.0
	if m.has("finisher_at") and not m.has("super_at"):
		m["finisher_before_super"] = true
	if g._ending > 0.0 and not m.has("squad_won"):
		m["squad_won"] = g._end_ids == g.crowd_ids()
		m["boom_after"] = snappedf(g._now - float(m.get("finisher_at", 0.0)), 0.1)
	if m.has("squad_won"):
		var v = g.view
		var caps: Array = m.get("_caps", [])
		finish(bool(m.squad_won) and m.has("finisher_at") and not m.has("finisher_before_super") and caps.has("FINAL ATTACK!!")
			and float(m.boom_after) >= g.FINISH_ANIM - 0.1 and int(g.snd_n.get("st_vo_final", 0)) > 0 and (v == null or v.n_impact > 0),
			"no finisher, finisher before SUPER GATTAI, no squad win, or the boom came before the voice line")
	if t > 120.0:
		finish(false, "no finish")


# ------------------------------------------------------------------ voices

## The casting, written out (not derived from VOICE): each colour's voice, the same slot in both squads.
const LAB_CAST := {"RED": "red", "BLUE": "blue", "YELLOW": "yellow", "GREEN": "green", "PINK": "pink", "GOLD": "gold",
	"BLACK": "red", "WHITE": "blue", "ORANGE": "yellow", "PURPLE": "green", "SILVER": "pink"}
## Voice lines that aren't a hero's own, and the placeholders that must be gone.
const LAB_VO_SHARED := ["st_vo_title", "st_vo_henshin", "st_vo_team", "st_vo_gattai_q", "st_vo_gattai", "st_vo_kansei",
	"st_vo_final", "st_vo_jikai", "st_vo_kyodaika", "st_vo_laugh", "st_vo_kaiju_nani", "st_vo_rainbow", "st_vo_full_burst",
	"st_vo_super_gattai", "st_vo_super_kansei", "st_vo_final_form", "st_vo_kaiju_beam"]
const LAB_VO_GONE := ["st_pose_vo"]
const LINES := ["call", "sp", "kiai", "yatta", "nani"]


func _voices() -> void:
	if not m.has("_posed") and g._now > 0.5:
		m["_posed"] = true
		for pid in g.HR.keys():
			if g._pl(pid) != null:
				g._pose(pid)
				for line in ["sp", "kiai", "yatta", "nani"]:
					g._hero_vo(pid, line)
	elif m.has("_posed") and g._now > 4.0:
		_voices_check()


## Every hero's call / special / kiai / yatta / nani went out as their own colour's voice event, was played on this
## screen, and the event has clips; every shared line and kaiju summon has clips; the placeholders are gone.
func _voices_check() -> void:
	var bad: Array = []
	var vod: Dictionary = m.get("_vo", {})
	var colours := {}
	for pid in g.HR:
		var c: String = g.COLOR_NAMES[int(g.HR[pid].sq) % 2][int(g.HR[pid].ci)]
		colours[c] = true
		var want := {"call": "st_vo_call_" + c.to_lower(), "sp": "st_vo_sp_" + c.to_lower()}
		for line in ["kiai", "yatta", "nani"]:
			want[line] = "st_vo_%s_%s" % [LAB_CAST[c], line]
		for line in want:
			var got := str(vod.get("%s/%s" % [c, line], ""))
			if got != want[line]:
				bad.append("%s %s: sent %s, want %s" % [c, line, got, want[line]])
			elif int(g.snd_n.get(got, 0)) == 0:
				bad.append("%s not played" % got)
	if colours.size() != LAB_CAST.size():
		bad.append("colours covered: %s" % ",".join(colours.keys()))
	var need: Array = LAB_VO_SHARED.duplicate()
	for kd in g.KAIJU:
		need.append("st_vo_summon_" + str(kd[0]).to_lower())
	for c in LAB_CAST:
		need.append("st_vo_call_" + str(c).to_lower())
		need.append("st_vo_sp_" + str(c).to_lower())
		for line in ["kiai", "yatta", "nani"]:
			need.append("st_vo_%s_%s" % [LAB_CAST[c], line])
	var clips := 0
	for ev in need:
		var n: int = Audio.load_event(ev).size()
		clips += n
		if n == 0:
			bad.append("no clips: " + ev)
	for ev in LAB_VO_GONE:
		if not Audio.load_event(ev).is_empty():
			bad.append("placeholder still there: " + ev)
	for ev in ["st_vo_title", "st_vo_henshin"]:
		if int(g.snd_n.get(ev, 0)) == 0:
			bad.append(ev + " not played")
	var summons := 0
	for kp in g.K:
		summons += int(g.snd_n.get("st_vo_summon_" + str(g.KAIJU[int(g.K[kp].nm)][0]).to_lower(), 0))
	if summons < g.K.size():
		bad.append("kaiju summons heard %d of %d" % [summons, g.K.size()])
	m["heroes"] = g.HR.size()
	m["kaiju"] = g.K.size()
	m["colours"] = colours.size()
	m["events"] = need.size()
	m["clips"] = clips
	if not bad.is_empty():
		m["bad"] = bad.slice(0, 8)
	finish(bad.is_empty(), "a colour's voice line is wrong, unheard or missing (see bad)")


# ------------------------------------------------------------------ the whole match

## Sounds that must have played on a screen during a full bot match (sentai_match, the host's own view) and on
## a real --join client's (sentai_net): every phase. "x*" = any event starting with x.
const SND_MATCH := ["st_vo_title", "st_vo_henshin", "st_vo_summon_*", "st_telop", "st_punch", "st_vo_call_*", "st_pose_boom",
	"st_kaiju_step", "st_swipe", "st_roar", "st_collapse", "st_grow", "st_vo_kyodaika", "st_vo_gattai", "st_limb_fly", "st_limb_lock",
	"st_gattai_hit", "st_vo_kansei", "st_robot_step", "st_robot_punch", "st_vo_sp_*"]
const SND_PHASE3 := ["st_vo_final_form", "st_vo_super_gattai", "st_vo_super_kansei"]
const SND_NET := ["st_vo_title", "st_vo_henshin", "st_vo_summon_*", "st_telop", "st_vo_call_*", "st_pose_boom", "st_kaiju_step", "st_roar",
	"st_collapse", "st_grow", "st_vo_kyodaika", "st_vo_gattai", "st_limb_lock", "st_gattai_hit", "st_vo_kansei", "st_robot_step",
	"st_vo_final_form", "st_vo_super_gattai", "st_vo_super_kansei"]
const CAPS_NET := ["FIGHT!!", "KYODAIKA!!", "GATTAI!!", "FINAL FORM!!", "SUPER GATTAI!!"]


static func snd_missing(want: Array, got: Dictionary) -> Array:
	return want.filter(func(e): return not got.keys().any(func(q): return (str(q) == e or (e.ends_with("*") and str(q).begins_with(e.trim_suffix("*")))) and int(got[q]) > 0))


func _snd_short(d: Dictionary) -> Dictionary:
	var out := {}
	for e in d:
		out[str(e).trim_prefix("st_")] = d[e]
	return out


func _phase_list() -> Array:
	var out: Array = []
	for e in phases:
		out.append("%d@%ds/%d%%" % [int(e[1]), int(e[2]), int(e[3])])
	return out


func _match_done() -> void:
	m["players"] = g.game.players_by_peer.size()
	m["phases"] = _phase_list()
	var order_ok := true
	var top := 0
	var last := {}
	for e in phases:
		if int(e[1]) < int(last.get(int(e[0]), 0)):
			order_ok = false
		last[int(e[0])] = int(e[1])
		top = maxi(top, int(e[1]))
	m["phase_order_ok"] = order_ok
	m["top_phase"] = top
	for k in m.keys():
		if str(k).begins_with("fx_") or k in ["arm_hits", "doubles", "collateral"]:
			m.erase(k)
	var want := SND_MATCH.duplicate()
	if top >= 3:
		want.append_array(SND_PHASE3)
	var missing := snd_missing(want, g.snd_n)
	m["snd_n"] = g.snd_n.size()
	if not missing.is_empty():
		m["snd_missing"] = missing
	finish(order_ok and top >= 2 and m.has("winner") and int(m.players) == g.lab_fill() and missing.is_empty(),
		"expected phases in order reaching at least the giant battle, a winner, 6 players, and every key sound")


func finish(ok: bool, why: String) -> void:
	if done:
		return
	done = true
	if not ok:
		m["FAIL"] = why
	if Net.lab != "sentai_match":
		m["phases"] = _phase_list()
	g.lab_report()


# ================================================================== net lab (a real --join client)

var _kid := 0
var _net_t := 0.0
var _pace_us := 0
var _pace_n := 0
var _nc_sent := false
var _nc_t := 0.0


## Every frame on every peer (host: paces the net lab; client: watches).
func process(dt: float) -> void:
	if Net.lab == "sentai_net" and g.game != null and g.game.is_server:
		_net_host(dt)
	elif Net.lab == "sentai_seed_net" and g.game != null and g.game.is_server:
		_seed_host(dt)
	elif Net.lab == "sentai_seed_client":
		_seed_client()
	elif Net.lab == "sentai_net_client":
		_net_client(dt)
	elif Net.lab.begins_with("sentai_shot") and g.view != null:
		_shot_fx()
	elif Net.lab == "sentai_face" and g.view != null:
		_face_view(dt)


func _net_host(_dt: float) -> void:
	if done:
		return
	_pace()
	_net_t += g.get_process_delta_time()
	if _kid == 0 and Net._port != 0 and _net_t > 1.0:
		var args := PackedStringArray(["--headless"])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Viewer", "--lab=sentai_net_client"])
		_kid = OS.create_process(OS.get_executable_path(), args)
	if _net_t > 215.0 and not done:
		net_finish({"FAIL": "timeout"})


## --fixed-fps runs frames flat out: hold each to its 60 Hz slot so a --join client sees a real-time match.
func _pace() -> void:
	if _pace_us == 0:
		_pace_us = Time.get_ticks_usec()
	_pace_n += 1
	var due := _pace_us + _pace_n * 1000000 / 60
	var now := Time.get_ticks_usec()
	if due > now:
		OS.delay_usec(due - now)
	elif now - due > 200000:
		_pace_us = now
		_pace_n = 0


func net_finish(d: Dictionary) -> void:
	if _kid > 0:
		OS.kill(_kid)
		_kid = 0
	m.merge(d, true)
	m["phases"] = _phase_list()
	done = true
	g.lab_report()


## (server) the client's report: what it saw and heard.
func net_report(client: int, d: Dictionary) -> void:
	d["client_is_peer"] = Net.is_peer(client)
	d["client_role"] = "kaiju" if g.K.has(client) else ("hero" if g.HR.has(client) else "none")
	var heard: Dictionary = d.get("snd", {})
	var missing := snd_missing(SND_NET, heard)
	if not missing.is_empty():
		d["snd_missing"] = missing
	d["snd"] = heard.size()
	var caps: Array = d.get("cap_list", [])
	var no_caps := CAPS_NET.filter(func(c): return not caps.has(c))
	if not no_caps.is_empty():
		d["caps_missing"] = no_caps
	d.erase("cap_list")
	var seen: Array = d.get("phases_seen", [])
	var ok: bool = int(d.get("states", 0)) > 100 and bool(d.get("saw_robot", false)) and bool(d.get("saw_super", false)) \
		and seen == [1, 2, 3] and int(d.get("fx_hit", 0)) > 0 and int(d.get("flat_max", 0)) > 0 and bool(d.get("client_is_peer", false)) \
		and missing.is_empty() and no_caps.is_empty()
	if not ok:
		d["FAIL"] = "the client didn't see (or hear) all three phases"
	net_finish(d)


func _net_client(dt: float) -> void:
	_nc_t += dt
	var lc: Dictionary = g.lab_c
	var seen: Array = lc.get("phases_seen", [])
	for k in g._cl.get("k", []):
		var ph := int(k[16])
		if seen.is_empty() or int(seen[-1]) != ph:
			if not seen.has(ph):
				seen.append(ph)
	lc["phases_seen"] = seen
	for s in g._cl.get("s", []):
		if int(s[0]) in [2, 3]:
			lc["saw_robot"] = true
		if int(s[12]) == 2:
			lc["saw_super"] = true
	if g.view != null:
		lc["hitstops"] = g.view.n_hitstop
	var end: bool = str(g._cl.get("ph", "")) == "post" or _nc_t > 200.0
	if end and not _nc_sent and g.multiplayer.has_multiplayer_peer():
		_nc_sent = true
		lc["ended_in"] = snappedf(_nc_t, 0.1)
		lc["snd"] = _snd_short(g.snd_n)
		var full := {}
		for e in g.snd_n:
			full[e] = g.snd_n[e]
		lc["snd"] = full
		g.rpc_id(1, "_s_net_report", lc)


# ------------------------------------------------------------------ screenshots

var _sfx_t := 0.0


## (screenshots) keep the spectacle on screen at the moment the picture is taken.
func _shot_fx() -> void:
	var v = g.view
	_sfx_t += g.get_process_delta_time()
	if Net.lab == "sentai_shot_finish" and not v.ui.frozen:   # hold the FINAL ATTACK at the moment asked for
		var at := 0.6 if OS.get_cmdline_user_args().has("--shot-at=cut") else 3.0
		if not v.ui._final.is_empty() and float(v.ui._final.age) >= at:
			v.ui.frozen = true
			v.frozen = true
	if v.frozen and int(g.SQ[0].st) == 3:
		g.SQ[0].t = 99.0   # (and the server holds the boom: the match mustn't end under the picture)
	if Net.lab == "sentai_shot_hit" and _sfx_t > 0.2:
		_sfx_t = 0.0
		var kp := _kp()
		var kb = g._pl(kp) if kp != 0 else null
		if kb != null:
			var cam: Camera3D = g.get_viewport().get_camera_3d()
			if cam != null:
				v.ui.impact(cam.unproject_position(kb.global_position + Vector3.UP), Color(1.0, 0.3, 0.2), 1.8)
			v.hitstop = 0.15
	if Net.lab in ["sentai_shot_moves", "sentai_shot_mech"]:
		_shot_hold(v)


# ------------------------------------------------------------------ the v3 moves: screenshots and the mech lab
# sentai_shot_moves --shot-move=jab|kick|launcher|charge|heavy|blast|dive|roll|special: the host (a hero) does the
#   move next to a kaiju that stands still; the picture freezes mid-swing (the models, the animation, the bodies).
# sentai_shot_mech --shot-move=wind|punch|double|block|bust|walk: DAI-YARDOH does it against the giant.
# sentai_mech: the robot's lab: the fist goes FORWARD when it punches, guard, a parry, the EMBLEM BUSTER, the weight.

const MOVE_T0 := 2.5   # (seconds of play) the host's move starts
## move -> [[from, to, buttons, stick], ...] (seconds after MOVE_T0), and when the picture freezes
const MOVES := {
	"jab": [[[0.0, 0.05, 4]], 0.2],
	"kick": [[[0.0, 0.05, 4], [0.35, 0.4, 4], [0.7, 0.75, 4]], 0.92],
	"launcher": [[[0.0, 0.05, 4], [0.35, 0.4, 4], [0.7, 0.75, 4], [1.05, 1.1, 4]], 1.27],
	"charge": [[[0.0, 3.0, 4]], 0.9],
	"heavy": [[[0.0, 0.95, 4]], 1.2],
	"blast": [[[0.0, 0.3, 2]], 0.15],
	"dive": [[[0.0, 0.1, 1], [0.34, 0.38, 4]], 0.5],
	"roll": [[[0.0, 0.05, 256, Vector2(1, 0)]], 0.15],
	"special": [[[0.0, 0.05, 8], [0.8, 0.85, 4]], 1.0],
}
const SHOT_APEX := {"jab": 0.4, "kick": 0.45, "launcher": 0.5, "charge": 0.5, "heavy": 0.5, "blast": 0.5, "dive": 0.45,
	"roll": 0.5, "special": 0.45}   # (how far into its animation the host's move is held for the picture)
const MECH := {   # slot -> [[from, to, buttons, stick]] after the robot has been whole for a moment; freeze time
	"wind": [{"arm_r": [[0.0, 0.05, 4]]}, 0.3],
	"punch": [{"arm_r": [[0.0, 0.05, 4]]}, 0.62],
	"double": [{"arm_r": [[0.0, 0.05, 4]], "arm_l": [[0.12, 0.17, 4]]}, 0.72],
	"block": [{"arm_r": [[0.0, 3.0, 2]], "arm_l": [[0.0, 3.0, 2]]}, 0.5],
	"bust": [{"head": [[0.0, 0.05, 8]]}, 1.55],
	"walk": [{"leg_l": [[0.0, 3.0, 0, Vector2(0, -1)]], "leg_r": [[0.0, 3.0, 0, Vector2(0, -1)]]}, 1.5],
}
var _mech_t0 := -1.0
var _held := false
var _pause_in := -1
var _mech := {}


static func _arg(key: String, dflt: String) -> String:
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--%s=" % key):
			return str(a).split("=", true, 1)[1]
	return dflt


static func _script_at(steps: Array, t: float) -> Array:
	var b := 0
	var mv := Vector2.ZERO
	for e in steps:
		if t >= float(e[0]) and t < float(e[1]):
			b |= int(e[2])
			if e.size() > 3:
				mv = e[3]
	return [b, mv]


## The host hero's scripted input (sentai_shot_moves): stand 2.2 m from the kaiju, then the move.
func _move_input() -> Dictionary:
	var kp := _kp()
	var me = g._pl(1)
	var kb = g._pl(kp) if kp != 0 else null
	if me == null or kb == null:
		return {}
	var t: float = g._now - MOVE_T0
	if t < -0.3:   # (in place: 2.2 m in front of it, facing it)
		me.global_position = Vector3(kb.global_position.x, me.global_position.y, kb.global_position.z + 2.2)
		me.linear_velocity = Vector3.ZERO
		g.K[kp].hp = maxf(float(g.K[kp].hp), 300.0)
		g.K[kp].grow = 0.0
	var mv: Array = MOVES.get(_arg("shot-move", "jab"), MOVES.jab)
	var s := _script_at(mv[0], t)
	var rig = g.game.get("rig")
	if rig != null:   # (a windowed host's own input overwrites the aim each frame: point its camera aim at the kaiju)
		rig.yaw = 0.0
		rig.pitch = 0.0
		rig.rotation = Vector3.ZERO
	if int(s[0]) & 1 and me._air_t <= 0.0:   # (and the jump: the body's own jump may not see the button)
		me.linear_velocity = Vector3(0, 6.5, -1.5)
		me.last_v = me.linear_velocity
	var aim: Vector3 = Vector3(0, 0, -1) if int(s[0]) != 2 else (kb.global_position + Vector3.UP * 0.3 - me.global_position - Vector3.UP * 0.5).normalized()
	var m: Vector2 = s[1]
	return {"m": m, "r": m, "a": aim, "b": int(s[0])}


## (mech labs) once the robot has stood whole for 2.5 s the lab takes over: the kaiju is put 7.6 m in front of it.
func _mech_tick() -> void:
	var s: Dictionary = g.SQ[0]
	var kp := _kp()
	if int(s.st) != 2 or kp == 0 or int(g.K[kp].st) != 2:
		return
	if _mech_t0 < 0.0:
		_mech_t0 = g._now + 2.5
	var fwd := Vector3(-sin(float(s.yaw)), 0, -cos(float(s.yaw)))
	if not _held:
		g.K[kp].pos = (s.pos as Vector3) + fwd * 7.6
		g.K[kp].yaw = float(s.yaw) + PI
		g.K[kp].hp = maxf(float(g.K[kp].hp), 200.0)
		g.K[kp].cd = [0.5, 9.0, 9.0]
	if Net.lab == "sentai_shot_mech" and _arg("shot-move", "punch") == "bust" and g._now < _mech_t0:
		s.gauge = 1.0


func _mech_input(pid: int) -> Dictionary:
	var s: Dictionary = g.SQ[0]
	var slot := ""
	for sl in s.slots:
		if int(s.slots[sl]) == pid:
			slot = sl
	var aim: Vector3 = g._pl(pid).aim_flat
	if _mech_t0 < 0.0 or g._now < _mech_t0:
		return {"m": Vector2.ZERO, "a": aim, "b": 0}
	var t: float = g._now - _mech_t0
	var plan: Dictionary
	if Net.lab == "sentai_mech":
		plan = {"arm_r": [[0.0, 0.05, 4]], "arm_l": [[2.3, 2.8, 2]], "head": [[4.0, 4.05, 8]],
			"leg_l": [[7.0, 9.0, 0, Vector2(0, -1)]], "leg_r": [[7.0, 9.0, 0, Vector2(0, -1)]]}
	else:
		plan = (MECH.get(_arg("shot-move", "punch"), MECH.punch) as Array)[0]
	var st := _script_at(plan.get(slot, []), t)
	var mv: Vector2 = st[1]
	if mv.length() > 0.1:   # (a stick "forward" = the robot's own forward)
		var f := Vector2(-sin(float(s.yaw)), -cos(float(s.yaw)))
		mv = f * -mv.y
	return {"m": mv, "r": mv, "a": aim, "b": int(st[0])}


## sentai_mech: checks, every tick after the robot is up.
func _mech_lab() -> void:
	_mech_tick()
	if t > 90.0:
		finish(false, "the robot never came up")
		return
	if _mech_t0 < 0.0 or g._now < _mech_t0:
		return
	var tt: float = g._now - _mech_t0
	var s: Dictionary = g.SQ[0]
	var kp := _kp()
	var v = g.view
	var fwd := Vector3(-sin(float(s.yaw) + float(s.yoff)), 0, -cos(float(s.yaw) + float(s.yoff)))
	var fist_fwd := func() -> float:   # how far in front of the shoulder the right fist is (the drawn model)
		var r: Node3D = v.robots[0].node
		var fist: Vector3 = (r.get_node("Body/Torso/ArmR/Fore") as Node3D).to_global(Vector3(0, -2.1, 0))
		var sh: Vector3 = (r.get_node("Body/Torso/ArmR") as Node3D).global_position
		return snappedf((fist - sh).dot(-r.global_basis.z), 0.01)
	if v != null and not v.robots.is_empty():
		if not _mech.has("fist_rest") and tt < 0.02:
			_mech["fist_rest"] = fist_fwd.call()
		if not _mech.has("fist_wind") and tt >= 0.3:
			_mech["fist_wind"] = fist_fwd.call()
		if not _mech.has("fist_punch") and tt >= g.ARM_LAND + 0.2:
			_mech["fist_punch"] = fist_fwd.call()
	if tt >= 2.0 and tt < 2.05 and not _mech.has("claw_sent"):   # a claw comes; the left arm guards 0.25 s before it lands
		_mech["claw_sent"] = true
		g._wind(kp, 1, g.CLAW_WIND, "claw")
		_mech["claw_from"] = snappedf(g._now, 0.01)
	if tt >= 4.0 and not _mech.has("hp_before_bust"):
		_mech["hp_before_bust"] = float(g.K[kp].hp)
	if tt >= 3.9 and tt < 4.0:
		s.gauge = 1.0
	if tt >= 6.5 and not _mech.has("bust_dmg"):
		_mech["bust_dmg"] = snappedf(float(_mech.hp_before_bust) - float(g.K[kp].hp), 0.1)
	if tt >= 7.25 and not _mech.has("v_early"):
		_mech["v_early"] = snappedf((s.vel as Vector2).length(), 0.01)
	if tt >= 8.6 and not _mech.has("v_late"):
		_mech["v_late"] = snappedf((s.vel as Vector2).length(), 0.01)
	if tt >= 9.0:
		m.merge(_mech, true)
		m.erase("claw_sent")
		m["robot_hp"] = snappedf(float(s.hp), 0.1)
		var ok: bool = float(_mech.get("fist_punch", 0.0)) > 3.0 and float(_mech.get("fist_punch", 0.0)) > float(_mech.get("fist_rest", 9.0)) + 1.0 \
			and float(_mech.get("fist_wind", 9.0)) < float(_mech.get("fist_rest", 0.0)) and int(m.get("arm_hits", 0)) >= 1 \
			and int(m.get("parries", 0)) >= 1 and int(m.get("busts", 0)) >= 1 and float(_mech.get("bust_dmg", 0.0)) >= 20.0 \
			and float(_mech.get("v_early", 9.0)) < 2.2 and float(_mech.get("v_late", 0.0)) > 3.0
		finish(ok, "the punch didn't go forward (fist_*), or no hit / parry / EMBLEM BUSTER, or no weight (v_early / v_late)")


## (screenshots) the moment: freeze the picture (models, animations, bodies) and frame it from the side.
func _shot_hold(v) -> void:
	if _pause_in > 0:
		_pause_in -= 1
		if _pause_in == 0:
			g.get_tree().paused = true   # (every tween too: beams and flashes hold; the screenshot timer still runs)
	var rig = g.game.get("rig")
	var freeze_at := -1.0
	var mid := Vector3.ZERO
	var cam := Vector3.ZERO
	if Net.lab == "sentai_shot_moves":
		var me = g._pl(1)
		var kb = g._pl(_kp())
		if me == null or kb == null:
			return
		if not _held:   # (framed on the hero, the kaiju 2.2 m beyond it: a side view)
			_mech["cam"] = me.global_position + Vector3(3.8, 0.5, -1.1)
			_mech["look"] = me.global_position + Vector3(0, -0.05, -1.1)
		cam = _mech.cam
		mid = _mech.look
		freeze_at = MOVE_T0 + float((MOVES.get(_arg("shot-move", "jab"), MOVES.jab) as Array)[1])
	else:
		if v.robots.is_empty() or _mech_t0 < 0.0:
			return
		var s: Dictionary = g.SQ[0]
		var f := Vector3(-sin(float(s.yaw)), 0, -cos(float(s.yaw)))
		var rt := Vector3(-f.z, 0, f.x)
		if not _mech.has("cam"):
			_mech["cam"] = (s.pos as Vector3) + rt * 21.0 + f * 4.5 + Vector3.UP * 15.0   # (above the roofs)
			_mech["look"] = (s.pos as Vector3) + f * 4.5 + Vector3.UP * 7.0
		cam = _mech.cam
		mid = _mech.look
		freeze_at = _mech_t0 + float((MECH.get(_arg("shot-move", "punch"), MECH.punch) as Array)[1])
	if rig != null:
		rig.override_xf = Transform3D(Basis(), cam).looking_at(mid, Vector3.UP)
		rig.override_look = false
	var swung := Net.lab == "sentai_shot_moves" and _arg("shot-move", "") == "heavy" and int(g.HR.get(1, {}).get("mv", 0)) == 6
	if not _held and (g._now >= freeze_at or swung):   # (the heavy: held on the very tick it swings, before its boom covers it)
		_held = true
		v.frozen = true
		v.ui.frozen = true
		v.ui._caps = []
		v.ui._cap_next = []
		v.ui._card = {}
		v.ui._impacts = []
		v.ui._flash = [Color.WHITE, 0.0]
		v.ui.queue_redraw()
		for p in g.players():
			var ap = p.get("_anim")
			if ap is AnimationPlayer:
				var a: AnimationPlayer = ap
				var want := str(p.get_meta("anim_override", ""))
				if p.peer_id == 1 and g.HR.has(1) and g.MV_ANIM.has(int(g.HR[1].mv)):
					want = str(g.MV_ANIM[int(g.HR[1].mv)][0])   # (the server's move this tick: the screen may be a state behind)
				if p.peer_id == 1 and want != "" and a.has_animation(want):   # (the host's swing at its apex)
					a.play(want, 0.0)
					a.seek(a.current_animation_length * float(SHOT_APEX.get(_arg("shot-move", "jab"), 0.45)), true)
				a.pause()
			if not p.freeze:
				g._park(p, true)
		_pause_in = 1   # (a few frames on: the helmet's anchor catches up with the held pose first)
		var me1 = g._pl(1)
		print("SHOT held at %.2f move=%s anim=%s" % [g._now, g.HR.get(1, {}).get("mv", -1), me1.get_meta("anim_override", "") if me1 else ""])


# ================================================================== procedural city (procgen.gd)

const CLASSIC_REF := "c1f8541bdb67ba22c34951c34aa17133"   # md5 of var_to_str([[p, s], ...]) of the pre-procgen city (85 buildings)


## sentai_procgen: the generator + validator on SENTAI_SWEEP_N seeds (default 200), nothing built. Reports the
## first-try pass rate, mean attempts, rerolls by reason, classic fallbacks, variety (distinct layouts, edges,
## block types), the value spread against the classic city, determinism (each seed generated twice: the same
## hash), and that seed 0 is the old city exactly. Fails on non-determinism, a classic mismatch, a layout that
## fails its own validator, or more than 2% fallbacks.
func procgen_sweep() -> void:
	var env := OS.get_environment("SENTAI_SWEEP_N")
	var n := int(env) if env.is_valid_int() else 200
	var f: Array = []
	var C := Procgen.classic()
	var dump: Array = []
	for e in C.bld:
		dump.append([e.at, e.s])
	if var_to_str(dump).md5_text() != CLASSIC_REF or C.bld.size() != 85:
		f.append("seed 0 is not the classic city")
	m["classic_value"] = snappedf(float(C.total), 0.1)
	m["classic_near"] = snappedf(float(C.near), 0.1)
	m["classic_rules"] = ",".join(PackedStringArray(Procgen.check(C)))   # (info: the classic city breaks some of the generated rules)
	var t0 := Time.get_ticks_msec()
	var first := 0
	var atts := 0
	var fb := 0
	var why := {}
	var hashes := {}
	var rots := [0, 0, 0, 0]
	var types := {}
	var tmin := INF
	var tmax := 0.0
	var nmax := 0.0
	var trim_min := INF
	var trim_max := 0.0
	var nb_min := 999
	var nb_max := 0
	var hp_min := INF
	var hp_max := 0.0
	var nondet: Array = []
	var bad: Array = []
	var slow := 0
	for i in n:
		var s := 1000 + i * 7919
		var t1 := Time.get_ticks_msec()
		var L := Procgen.generate(s)
		slow = maxi(slow, Time.get_ticks_msec() - t1)
		if Procgen.generate(s).hash != L.hash:
			nondet.append(s)
		for w in L.fails:
			why[w] = int(why.get(w, 0)) + int(L.fails[w])
		atts += int(L.attempt) + 1
		if bool(L.fallback):
			fb += 1
			continue
		if int(L.attempt) == 0:
			first += 1
		if i < 20 and not Procgen.check(L).is_empty():
			bad.append(s)
		hashes[L.hash] = true
		rots[int(L.rot)] += 1
		for b in L.blocks:
			types[b.t] = int(types.get(b.t, 0)) + 1
		var r := float(L.total) / float(C.total)
		tmin = minf(tmin, r)
		tmax = maxf(tmax, r)
		nmax = maxf(nmax, float(L.near) / float(C.near))
		trim_min = minf(trim_min, float(L.trim))
		trim_max = maxf(trim_max, float(L.trim))
		nb_min = mini(nb_min, L.bld.size())
		nb_max = maxi(nb_max, L.bld.size())
		var hr := float(L.hits) / float(C.hits)
		hp_min = minf(hp_min, hr)
		hp_max = maxf(hp_max, hr)
	var secs := float(Time.get_ticks_msec() - t0) / 1000.0
	var ok_n := n - fb
	m["seeds"] = n
	m["sweep_s"] = snappedf(secs, 0.1)
	m["per_seed_ms"] = int(secs * 1000.0 / maxf(n, 1) / 2.0)   # (each seed was generated twice)
	m["slowest_ms"] = slow
	m["first_try_pct"] = snappedf(100.0 * first / maxf(n, 1), 0.1)
	m["mean_attempts"] = snappedf(float(atts) / maxf(n, 1), 0.01)
	m["rerolls"] = why
	m["fallbacks"] = fb
	m["distinct"] = hashes.size()
	m["edges"] = rots
	m["block_types"] = types
	m["buildings"] = [nb_min, nb_max]
	m["value_vs_classic"] = [snappedf(tmin, 0.001), snappedf(tmax, 0.001)]
	m["near_vs_classic_max"] = snappedf(nmax, 0.001)
	m["trim"] = [snappedf(trim_min, 0.001), snappedf(trim_max, 0.001)]
	m["hits_vs_classic"] = [snappedf(hp_min, 0.01), snappedf(hp_max, 0.01)]   # (the city's hit points: blows to flatten it)
	m["classic_hits"] = int(C.hits)
	if not nondet.is_empty():
		f.append("not deterministic: seeds %s" % str(nondet))
	if not bad.is_empty():
		f.append("layouts that fail their own check: %s" % str(bad))
	if fb > n * 0.02:
		f.append("%d of %d seeds fell back to the classic city" % [fb, n])
	if hashes.size() < ok_n:
		f.append("only %d distinct layouts of %d" % [hashes.size(), ok_n])
	if not f.is_empty():
		m["FAIL"] = "; ".join(PackedStringArray(f))
	done = true
	g.lab_report()


## sentai_seed_net: the host builds a generated city (a random seed), a headless --join client joins
## (--lab=sentai_seed_client), then a second one joins late (the match running). Each reports the seed, the
## layout hash and the hash of the colliders it built. Pass: both clients agree with the host.
var _sn := {"t": 0.0, "kids": [], "logs": [], "rep": {}, "late_at": -1.0}


func _seed_host(dt: float) -> void:
	if done:
		return
	_pace()
	_sn.t = float(_sn.t) + dt
	var kids: Array = _sn.kids
	var rep: Dictionary = _sn.rep
	if Net._port != 0 and (kids.size() == 0 and float(_sn.t) > 1.0 or kids.size() == 1 and rep.size() >= 1 and float(_sn.t) > 8.0):
		var i := kids.size()
		var path := ProjectSettings.globalize_path("user://lab_sentaiseed%d%s.log" % [i, Net.Wallet.lab_tag()])
		DirAccess.remove_absolute(path)
		(_sn.logs as Array).append(path)
		var args := PackedStringArray(["--headless", "--log-file", path])
		if OS.has_feature("editor"):
			args.append_array(["--path", ProjectSettings.globalize_path("res://")])
		args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Seed%d" % i, "--lab=sentai_seed_client"])
		kids.append(OS.create_process(OS.get_executable_path(), args))
		if i == 1:
			_sn.late_at = g._now
			_sn["late_phase"] = str(g.phase)
	if rep.size() >= 2 or float(_sn.t) > 180.0:
		for kid in kids:
			if int(kid) > 0:
				OS.kill(int(kid))
		var f: Array = []
		if rep.size() < 2:
			f.append("only %d of 2 clients reported" % rep.size())
		for pid in rep:
			var r: Array = rep[pid]
			if int(r[0]) != g.level_seed:
				f.append("client %d got seed %d, not %d" % [pid, int(r[0]), g.level_seed])
			if str(r[1]) != g.layout_hash:
				f.append("client %d generated another layout" % pid)
			if str(r[2]) != g.built_hash:
				f.append("client %d built other colliders" % pid)
		for lp in _sn.logs:
			var fa := FileAccess.open(str(lp), FileAccess.READ)
			if fa != null and fa.get_as_text().count("SCRIPT ERROR") > 0:
				f.append("client script errors (%s)" % str(lp).get_file())
		if g.level_seed <= 0:
			f.append("the host built the classic city, not a generated one")
		m["city"] = g.level_seed
		m["layout"] = g.layout_hash.substr(0, 8)
		m["built"] = g.built_hash.substr(0, 8)
		m["clients"] = rep.size()
		m["late_join_at_s"] = snappedf(float(_sn.late_at), 0.1)
		m["phase_at_late_join"] = str(_sn.get("late_phase", ""))
		var k := 0
		for pid in rep:
			k += 1
			m["client_%d" % k] = "%d %s %s" % [int(rep[pid][0]), str(rep[pid][1]).substr(0, 8), str(rep[pid][2]).substr(0, 8)]
		if not f.is_empty():
			m["FAIL"] = "; ".join(PackedStringArray(f))
		done = true
		g.lab_report()


func seed_rep(pid: int, r: Array) -> void:
	(_sn.rep as Dictionary)[pid] = r


var _seed_sent := false


## (client, --lab=sentai_seed_client) once the city is built, tell the server what it is.
func _seed_client() -> void:
	if _seed_sent or g.level_seed < 0 or not g.multiplayer.has_multiplayer_peer() or g.multiplayer.is_server():
		return
	_seed_sent = true
	g.rpc_id(1, "_lab_seed_rep", g.level_seed, g.layout_hash, g.built_hash)


# ================================================================== sentai_face: the drawn kaiju faces where it walks

var _face := {}   # "human_1" / "bot_1" / "human_2" / "bot_2" (who, phase) -> [samples, facing ahead, sum of dots]
var _face_last := {}


## The kaiju driven like a person (the lowest pid; the other one plays its bot).
func _face_human() -> int:
	var ks: Array = g.K.keys()
	ks.sort()
	return ks[0] if not ks.is_empty() else 0


## (server) 25 s on the street, then both grow; 25 s as giants, then the verdict.
func _face_server() -> void:
	if g.K.size() < 2:
		if t > 10.0:
			finish(false, "expected 2 kaiju")
		return
	if t > 25.0 and not m.has("grown"):
		m["grown"] = true
		for pid in g.K:
			g.K[pid].grow = 1.0
	if t > 55.0:
		var ok := true
		for key in ["human_1", "bot_1", "human_2", "bot_2"]:
			var e: Array = _face.get(key, [0, 0, 0.0])
			var share := float(e[1]) / maxf(float(e[0]), 1.0)
			m[key] = "%d/%d ahead, mean dot %.2f" % [int(e[1]), int(e[0]), float(e[2]) / maxf(float(e[0]), 1.0)]
			if int(e[0]) < 30 or share < 0.85:
				ok = false
		finish(ok, "a kaiju's drawn model didn't face where it walks (or too few samples)")


## (host's screen) the drawn model's forward (-Z: the snout) against where the kaiju is going.
func _face_view(dt: float) -> void:
	if done or dt <= 0.0:
		return
	for pid in g.K:
		var km: Dictionary = g.view.kmodels.get(pid, {})
		var p = g._pl(pid)
		if km.is_empty() or p == null:
			continue
		var k: Dictionary = g.K[pid]
		var st := int(k.st)
		if st != 0 and st != 2:
			_face_last.erase(pid)
			continue
		var at: Vector3 = p.global_position if st == 0 else (k.pos as Vector3)
		var last = _face_last.get(pid)
		_face_last[pid] = at
		if last == null:
			continue
		var v: Vector3 = (at - (last as Vector3)) / dt
		v.y = 0.0
		if v.length() < (2.0 if st == 0 else 1.5) or int(k.wind) != 0:
			continue   # (standing, bumping a wall, or mid-attack: the facing is free then)
		var f: Vector3 = -(km.node as Node3D).global_basis.z
		f.y = 0.0
		if f.length() < 0.1:
			continue
		var d := f.normalized().dot(v.normalized())
		var key := "%s_%d" % ["human" if pid == _face_human() else "bot", 1 if st == 0 else 2]
		var e: Array = _face.get(key, [0, 0, 0.0])
		e[0] = int(e[0]) + 1
		if d > 0.5:
			e[1] = int(e[1]) + 1
		e[2] = float(e[2]) + d
		_face[key] = e
