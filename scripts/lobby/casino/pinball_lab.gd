extends RefCounted
## Headless labs for COSMIC COOKOUT (casino/pinball.gd, casino/pinball_sim.gd), run from casino_lab.gd:
##   casino_pinball      flipper     a ball dropped onto either flipper and flipped leaves up the table (all along it)
##                       tunnel      balls at the speed cap onto a rising flipper never end up on its far side
##                       plunger     a soft pull lands in the flashing lane: SKILL SHOT; a full pull leaves the lane
##                       features    bot games until every feature has scored (bumpers, slings, drops, lanes, BBQ,
##                                   orbit, ramp, saucer, kickback, missions, multiball, jackpot, extra ball, skill shot)
##                       multiball   2 locks = 3 balls on the table, the ramp pays a JACKPOT
##                       tilt        3 quick nudges = TILT: flippers dead, no bonus
##                       drain_save  a drain inside ball save comes back (same ball); after it, the next ball
##                       rtp         the paytable's return over bot games (average player 85-97%), stronger / weaker bots
##                       controls    keyboard and pad inputs (through the action map) -> flipper / plunger / nudge bits
##                       round       a whole game through the server path: PLAY 25 (chips into escrow, seated, the
##                                   camera on the playfield), a bot plays, game over pays the paytable, high score
##                       fair        someone else can't take the machine, press its buttons or feed it inputs;
##                                   the player is guarded
##                       leave       {jump} mid-game ends it and pays the score so far; the escrow is empty
##   casino_pinball_net  two real clients over ENet (child processes): one plays (predicted, 100 ms of extra lag each
##                       way), one watches. The player's prediction, the watcher's view and the server agree on the
##                       final score; the server barely had to step on without the player's inputs.

const L = preload("res://scripts/lobby/casino/layout.gd")
const Sim = preload("res://scripts/lobby/casino/pinball_sim.gd")
const PB = preload("res://scripts/lobby/casino/pinball.gd")
const LABS := ["casino_pinball", "casino_pinball_net"]
const OTHER := 931

static var s := {}


static func handles(lab_id: String) -> bool:
	return LABS.has(lab_id)


static func run(lab) -> void:
	if s.is_empty():
		var plan := _plan(Net.lab)
		for a in OS.get_cmdline_user_args():
			if a.begins_with("--pin-only="):   # (dev: run only these steps, then the report)
				var keep := a.substr(11).split(",")
				plan = plan.filter(func(st): return keep.has(st[0]) or st[0] == "report")
		s = {"i": 0, "wait": 0.0, "steps": plan, "t0": 0.0}
		lab.m["steps"] = []
	if lab.t < 0.4:
		return
	var steps: Array = s.steps
	if int(s.i) >= steps.size():
		return
	if float(s.wait) > 0.0:
		s.wait = float(s.wait) - 1.0 / 60.0
		return
	var st: Array = steps[int(s.i)]
	if float(s.t0) == 0.0:
		s.t0 = lab.t
	var done: bool = (st[1] as Callable).call(lab)
	if done:
		(lab.m.steps as Array).append(st[0])
		s.i = int(s.i) + 1
		s.wait = float(st[2]) if st.size() > 2 else 0.0
		s.t0 = 0.0
	elif lab.t - float(s.t0) > 400.0:
		lab.m["stuck"] = st[0]
		lab._report(false)


static func since(lab) -> float:
	return lab.t - float(s.t0)


static func _plan(lab_id: String) -> Array:
	match lab_id:
		"casino_pinball":
			return [_flipper(), _tunnel(), _plunger(), _features(), _multiball(), _tilt(), _drain_save(), _rtp(), _controls(),
				_round_start(), _round_wait(), _fair(), _leave(), _report()]
		"casino_pinball_net":
			return _net()
	return []


static func _pb(lab):
	return lab.casino.tables.pinball


static func _fresh() -> Object:
	var sm = Sim.new()
	sm.new_game(77)
	sm.serve_t = -1.0
	sm.save_armed = 0.0
	return sm


# ------------------------------------------------------------------ physics

static func _flipper() -> Array:
	return ["flipper", func(lab) -> bool:
		var hits := 0
		var n := 0
		var weak: Array = []
		for side in 2:
			for k in 9:
				var sm = _fresh()
				var off := 0.012 + k * 0.007
				var p: Vector2 = Sim.PIVOTS[side]
				var x := p.x + off * (1.0 if side == 0 else -1.0)
				sm._put_ball(x, p.y + 0.06, 0.0, -1.2)
				var best := -9.0
				for t in 60:
					# flip once the ball is about to touch
					var flip: bool = t >= 1 and sm.by[0] < p.y + 0.045 - off * 0.1 or t > 30
					sm.step((1 << side) if flip else 0)
					if sm.bst[0] == 1:
						best = maxf(best, sm.vy[0])
				n += 1
				if best > 1.0:
					hits += 1
				else:
					weak.append([side, snappedf(off, 0.001), snappedf(best, 0.01)])
		lab.m["flip_hits"] = "%d/%d" % [hits, n]
		lab.m["flip_weak"] = weak
		lab.m["flip_ok"] = hits >= n - 2
		return true]


static func _tunnel() -> Array:
	return ["tunnel", func(lab) -> bool:
		var through := 0
		var tries := 0
		for side in 2:
			for k in 24:
				for when in [0, 1, 2, 3, 4]:
					var sm = _fresh()
					var p: Vector2 = Sim.PIVOTS[side]
					var sg := 1.0 if side == 0 else -1.0
					var off := 0.01 + k * 0.0028
					sm._put_ball(p.x + off * sg, 0.3, 0.0, -Sim.VMAX)
					tries += 1
					var prev_side := 0.0
					for t in 30:
						sm.step((1 << side) if t >= when else 0)
						if sm.bst[0] != 1:
							break
						# the ball's side of the flipper's centre line, where it's over the flipper
						var tip: Vector2 = Sim.flip_tip(side, sm.fa[side])
						var d := tip - p
						var r := Vector2(sm.bx[0], sm.by[0]) - p
						var along := r.dot(d) / d.length_squared()
						var cr := d.x * r.y - d.y * r.x
						var side_now := signf(cr) * sg
						# (a crossing counts only from one tick over the flipper to the next under it: a ball that
						# went round the tip and came back underneath didn't go through)
						var over := along > 0.1 and along < 0.9
						if over and prev_side > 0.0 and side_now < 0.0:
							through += 1
							break
						prev_side = side_now if over else 0.0
		lab.m["tunnel"] = "%d/%d" % [through, tries]
		lab.m["tunnel_ok"] = through == 0
		return true]


static func _plunger() -> Array:
	return ["plunger", func(lab) -> bool:
		# the soft pull that reaches the right lane, found by trying each pull length
		var got := -1
		for pull in range(4, 40):
			var sm = Sim.new()
			sm.new_game(5)
			for t in 70:
				sm.step(0)
			sm.skill_lane = 2
			for t in pull:
				sm.step(4)
			var skill := false
			for t in 240:
				sm.step(0)
				for e in sm.ev:
					if int(e[0]) == Sim.E_SKILL:
						skill = true
				sm.ev.clear()
			if skill:
				got = pull
				break
		lab.m["skill_pull"] = got
		var full = Sim.new()
		full.new_game(5)
		for t in 70:
			full.step(0)
		for t in 60:
			full.step(4)
		var out := false
		for t in 90:
			full.step(0)
			if full.by[0] > 0.85:
				out = true
		lab.m["full_pull_out"] = out
		lab.m["plunger_ok"] = got > 0 and out
		return true]


# ------------------------------------------------------------------ rules

const FEATS := ["bumps", "slings", "drops", "bbq", "orbits", "ramps", "saucer", "kickbacks", "missions", "multiball", "jackpots", "extra", "skill"]


static func _features() -> Array:
	return ["features", func(lab) -> bool:
		var seen := {}
		var lanes := 0
		var games := 0
		while games < 200:
			var sm = Sim.new()
			var bot = Sim.Bot.new(0.92, 500 + games)
			sm.new_game(900 + games * 7)
			var n := 0
			while sm.phase != Sim.P_OVER and n < 60 * 60 * 15:
				sm.step(bot.bits(sm))
				for e in sm.ev:
					if int(e[0]) == Sim.E_LANE:
						lanes += 1
				sm.ev.clear()
				n += 1
			for k in sm.stats:
				seen[k] = int(seen.get(k, 0)) + int(sm.stats[k])
			games += 1
			var all := true
			for f in FEATS:
				if int(seen.get(f, 0)) <= 0:
					all = false
			if all and games >= 20:
				break
		seen["lanes"] = lanes
		lab.m["feature_games"] = games
		lab.m["features"] = seen
		var missing: Array = []
		for f in FEATS:
			if int(seen.get(f, 0)) <= 0:
				missing.append(f)
		lab.m["features_missing"] = missing
		lab.m["features_ok"] = missing.is_empty()
		return true]


static func _multiball() -> Array:
	return ["multiball", func(lab) -> bool:
		var sm = _fresh()
		sm.lock_lit = true
		sm.locked = 1
		sm._put_ball(Sim.SAUCER.x, Sim.SAUCER.y + 0.004, 0.0, -0.2)
		var most := 0
		for t in 60 * 5:
			sm.step(0)
			var on := 0
			for i in Sim.MAX_BALLS:
				if sm.bst[i] != 0:
					on += 1
			most = maxi(most, on)
		lab.m["mb_balls"] = most
		lab.m["mb_on"] = sm.multiball or most >= 3
		# a ramp shot in multiball: JACKPOT
		var j = _fresh()
		j.multiball = true
		j._put_ball(0.395, 0.6, 0.0, 2.2)
		j._put_ball(0.1, 0.9, 0.0, 0.0)
		var before: int = j.score
		var jack := false
		for t in 120:
			j.step(0)
			for e in j.ev:
				if int(e[0]) == Sim.E_JACKPOT:
					jack = true
			j.ev.clear()
		lab.m["jackpot"] = jack
		lab.m["jackpot_points"] = j.score - before
		lab.m["multiball_ok"] = most >= 3 and jack and j.score - before >= 100000
		return true]


static func _tilt() -> Array:
	return ["tilt", func(lab) -> bool:
		var sm = _fresh()
		sm._put_ball(0.2, 0.7, 0.0, 0.0)
		sm.bonus = 5000
		for k in 4:
			sm.step(8)
			for t in 20:
				sm.step(0)
		lab.m["tilted"] = sm.tilted
		# flippers don't answer once tilted
		for t in 10:
			sm.step(3)
		lab.m["tilt_flippers"] = snappedf(sm.fa[0], 0.01)
		var dead: bool = sm.fa[0] <= Sim.FL_REST + 0.001 and sm.fa[1] <= Sim.FL_REST + 0.001
		# the ball drains with no bonus
		var sc: int = sm.score
		for i in Sim.MAX_BALLS:
			sm.bst[i] = 0
		for t in 200:
			sm.step(0)
		lab.m["tilt_bonus"] = sm.score - sc
		lab.m["tilt_ok"] = bool(lab.m.tilted) and dead and sm.score == sc and sm.ball_n == 2 and not sm.tilted
		return true]


static func _drain_save() -> Array:
	return ["drain_save", func(lab) -> bool:
		var sm = Sim.new()
		sm.new_game(9)
		for t in 70:
			sm.step(0)
		for t in 40:
			sm.step(4)
		for t in 60:
			sm.step(0)
		var saved_t: float = sm.save_t
		# drain it now (inside ball save)
		for i in Sim.MAX_BALLS:
			if sm.bst[i] == 1:
				sm.by[i] = -0.05
		var saves := 0
		for t in 120:
			sm.step(0)
			for e in sm.ev:
				if int(e[0]) == Sim.E_SAVE:
					saves += 1
			sm.ev.clear()
		var live_after: int = sm.balls_live()
		var ball_after: int = sm.ball_n
		# and again after the save ran out
		sm.save_t = 0.0
		for i in Sim.MAX_BALLS:
			if sm.bst[i] == 1:
				sm.by[i] = -0.05
				sm.save_t = 0.0
		for t in 400:
			sm.step(0)
		lab.m["save_was"] = snappedf(saved_t, 0.1)
		lab.m["saves"] = saves
		lab.m["save_ball"] = ball_after
		lab.m["next_ball"] = sm.ball_n
		lab.m["drain_save_ok"] = saved_t > 5.0 and saves == 1 and live_after >= 1 and ball_after == 1 and sm.ball_n == 2
		return true]


## The paytable's return: bot players at three skill levels.
static func rtp_of(skill: float, games: int, seed0: int) -> Dictionary:
	var paid := 0
	var tot := 0
	var secs := 0.0
	var scores: Array = []
	for g in games:
		var sm = Sim.new()
		var bot = Sim.Bot.new(skill, seed0 + g)
		sm.new_game(seed0 * 31 + g * 7919)
		var n := 0
		while sm.phase != Sim.P_OVER and n < 60 * 60 * 20:
			sm.step(bot.bits(sm))
			sm.ev.clear()
			n += 1
		secs += n / 60.0
		paid += PB.payout(10, sm.score)
		tot += 10
		scores.append(sm.score)
	scores.sort()
	return {"rtp": snappedf(float(paid) / tot, 0.001), "games": games, "median": scores[games / 2], "secs": snappedf(secs / games, 0.1)}


static func _rtp() -> Array:
	return ["rtp", func(lab) -> bool:
		var avg := rtp_of(0.6, 400, 11)
		var weak := rtp_of(0.3, 120, 12)
		var strong := rtp_of(0.9, 120, 13)
		lab.m["rtp_avg"] = avg
		lab.m["rtp_weak"] = weak
		lab.m["rtp_strong"] = strong
		lab.m["rtp_ok"] = float(avg.rtp) >= 0.8 and float(avg.rtp) <= 1.0 and float(weak.rtp) < float(avg.rtp) and float(strong.rtp) < 2.0
		return true]


static func _controls() -> Array:
	return ["controls", func(lab) -> bool:
		var P = _pb(lab)
		var out := {}
		for c in [["kb_left", "move_left", 1], ["kb_right", "move_right", 2], ["shift_lb", "sprint", 1], ["rmb_rb", "slap", 2], ["lt", "brake", 1],
				["plunger", "move_down", 4], ["pad_b", "crouch", 4], ["nudge", "move_up", 8]]:
			Input.action_press(c[1])
			out[c[0]] = P.bits_from_input() == int(c[2])
			Input.action_release(c[1])
		# a real pad: LB and RB press the flippers, the left stick down pulls the plunger (device -1 bindings)
		for c in [["pad_lb", JOY_BUTTON_LEFT_SHOULDER, 1], ["pad_rb", JOY_BUTTON_RIGHT_SHOULDER, 2], ["pad_b_btn", JOY_BUTTON_B, 4]]:
			var e := InputEventJoypadButton.new()
			e.device = 0
			e.button_index = c[1]
			e.pressed = true
			Input.parse_input_event(e)
			Input.flush_buffered_events()
			out[c[0]] = P.bits_from_input() == int(c[2])
			e.pressed = false
			Input.parse_input_event(e)
			Input.flush_buffered_events()
		for c in [["pad_rt", JOY_AXIS_TRIGGER_RIGHT, 1.0, 2], ["pad_lt", JOY_AXIS_TRIGGER_LEFT, 1.0, 1], ["pad_stick_down", JOY_AXIS_LEFT_Y, 1.0, 4]]:
			var m := InputEventJoypadMotion.new()
			m.device = 0
			m.axis = c[1]
			m.axis_value = c[2]
			Input.parse_input_event(m)
			Input.flush_buffered_events()
			out[c[0]] = P.bits_from_input() == int(c[3])
			m.axis_value = 0.0
			Input.parse_input_event(m)
			Input.flush_buffered_events()
		lab.m["controls"] = out
		var ok := true
		for k in out:
			ok = ok and bool(out[k])
		lab.m["controls_ok"] = ok
		return true]


# ------------------------------------------------------------------ the machine (server path)

static func _set_chips(lab, pid: int, n: int) -> void:
	var w: Dictionary = lab.casino.wallet(pid)
	w.chips = n
	w.earned = 10


static func _round_start() -> Array:
	return ["round_start", func(lab) -> bool:
		var P = _pb(lab)
		_set_chips(lab, 1, 1000)
		lab.mode.respawn(lab.me, P.stand_pos())
		P.lab_bot = Sim.Bot.new(0.8, 3)
		lab.casino.btn._rate.clear()
		lab.m["play"] = lab.casino.btn.use(1, "pinball", "g25")
		lab.m["chips_in"] = lab.casino.chips_of(1)
		lab.m["escrow"] = lab.casino.held_on("pinball", 1)
		lab.m["seated"] = lab.casino.seats.has(1)
		s["hs_before"] = P.hs.duplicate(true)
		return true, 1.0]


static func _round_wait() -> Array:
	return ["round_wait", func(lab) -> bool:
		var P = _pb(lab)
		if since(lab) < 0.1:
			lab.m["cam_in_game"] = lab.casino.cam_by
			lab.m["cam_fixed"] = not lab.game.rig.override_look if lab.game.rig != null else true
		if P.playing:
			# (keep the game moving: the lab runs flat out, so most ticks are fine)
			return false
		var score: int = P.sim.score
		lab.m["score"] = score
		lab.m["paid_expect"] = PB.payout(25, score)
		lab.m["chips_out"] = lab.casino.chips_of(1)
		lab.m["escrow_after"] = lab.casino.held_on("pinball", 1)
		lab.m["still_seated"] = lab.casino.seats.has(1)
		lab.m["hs_top"] = P.hs[0] if not P.hs.is_empty() else []
		lab.m["round_ok"] = lab.m.play == "" and int(lab.m.chips_in) == 975 and int(lab.m.escrow) == 25 and bool(lab.m.seated) \
			and int(lab.m.chips_out) == 975 + int(lab.m.paid_expect) and int(lab.m.escrow_after) == 0 and str(lab.m.cam_in_game) == "pinball"
		P.lab_bot = null
		return true]


static func _fair() -> Array:
	return ["fair", func(lab) -> bool:
		var P = _pb(lab)
		# player 1 starts another game; a dummy walks up and tries everything
		_set_chips(lab, 1, 1000)
		lab.casino.btn._rate.clear()
		var r1: String = lab.casino.btn.use(1, "pinball", "g10")
		if not lab.game.players_by_peer.has(OTHER):
			lab.game.spawn("player", P.w(Vector3(0.6, 1.0, 0.9)), {"peer": OTHER, "name": "Pushy", "color": Color.GRAY})
		else:
			lab.mode.respawn(lab.game.players_by_peer[OTHER], P.w(Vector3(0.6, 1.0, 0.9)))
		_set_chips(lab, OTHER, 1000)
		lab.casino.btn._rate.clear()
		var r2: String = lab.casino.btn.use(OTHER, "pinball", "g25")
		var g: int = P.gid
		var before: int = P.ins.size()
		P._s_in(OTHER, g, P.sim.tick + 5, PackedByteArray([3, 3, 3, 3]))   # (inputs from someone else: dropped)
		lab.m["fair_play"] = r1
		lab.m["fair_other"] = r2
		lab.m["fair_inputs"] = P.ins.size() - before
		lab.m["fair_guarded"] = lab.casino.fair.is_guarded(1)
		lab.m["fair_other_chips"] = lab.casino.chips_of(OTHER)
		lab.m["fair_ok"] = r1 == "" and r2 != "" and P.ins.size() == before and lab.casino.fair.is_guarded(1) and lab.casino.chips_of(OTHER) == 1000
		return true, 1.0]


static func _leave() -> Array:
	return ["leave", func(lab) -> bool:
		var P = _pb(lab)
		var sc: int = P.sim.score
		var chips: int = lab.casino.chips_of(1)
		# {jump} at the machine
		lab.casino._pressed[1] = 1
		P.tick(1.0 / 60.0)
		lab.m["leave_playing"] = P.playing
		lab.m["leave_seated"] = lab.casino.seats.has(1)
		lab.m["leave_paid"] = lab.casino.chips_of(1) - chips
		lab.m["leave_expect"] = PB.payout(10, P.sim.score)
		lab.m["leave_escrow"] = lab.casino.held_on("pinball", 1)
		lab.m["leave_ok"] = not P.playing and not lab.casino.seats.has(1) and lab.casino.chips_of(1) - chips == PB.payout(10, sc) \
			and lab.casino.held_on("pinball", 1) == 0 and P.player == 0
		return true]


static func _report() -> Array:
	return ["report", func(lab) -> bool:
		var ok := true
		for k in ["flip_ok", "tunnel_ok", "plunger_ok", "features_ok", "multiball_ok", "tilt_ok", "drain_save_ok", "rtp_ok", "controls_ok", "round_ok", "fair_ok", "leave_ok"]:
			if not bool(lab.m.get(k, false)):
				ok = false
		lab._report(ok)
		return true]


# ------------------------------------------------------------------ casino_pinball_net (two child processes)

static func _net() -> Array:
	return [
		["spawn", func(lab) -> bool:
			s["kids"] = []
			for nm in [["Flipper", "casino_pinball_client"], ["Watcher", "casino_pinball_watch"]]:
				var args := PackedStringArray(["--headless", "--fixed-fps", "60"])
				if OS.has_feature("editor") or true:
					args.append_array(["--path", ProjectSettings.globalize_path("res://")])
				args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=%s" % nm[0], "--lab=%s" % nm[1], "--no-intro"])
				var pid := OS.create_process(OS.get_executable_path(), args)
				if pid > 0:
					(s.kids as Array).append(pid)
			lab.m["kids"] = (s.kids as Array).size()
			return true],
		["joined", func(lab) -> bool:
			var who := {}
			for pid in Net.players:
				var nm := str(Net.players[pid].get("name", ""))
				if nm in ["Flipper", "Watcher"] and lab.game.players_by_peer.has(pid):
					who[nm] = pid
			if who.size() < 2:
				return false
			s["fl"] = int(who.Flipper)
			s["wa"] = int(who.Watcher)
			return true, 2.0],
		["start", func(lab) -> bool:
			var P = _pb(lab)
			var fl := int(s.fl)
			var wa := int(s.wa)
			lab.mode.respawn(lab.game.players_by_peer[fl], P.stand_pos())
			lab.mode.respawn(lab.game.players_by_peer[wa], P.w(Vector3(1.2, 1.0, 1.2)))
			lab.mode.respawn(lab.me, L.at(Vector3(8.8, 1.0, 22.0)))
			_set_chips(lab, fl, 1000)
			lab.casino.btn._rate.clear()
			lab.m["net_play"] = lab.casino.btn.use(fl, "pinball", "g25")
			s["t_start"] = Time.get_ticks_msec()
			return true],
		["play", func(lab) -> bool:
			var P = _pb(lab)
			PB.pace()
			if P.playing and since(lab) < 150.0 and not (since(lab) > 20.0 and P.sim.score == 0):
				return false
			lab.m["net_server_score"] = P.sim.score
			lab.m["net_server_ticks"] = P.sim.tick
			lab.m["net_forced"] = P.st.forced
			lab.m["net_late"] = P.st.late
			lab.m["net_syncs"] = P.st.syncs
			lab.m["net_secs"] = snappedf((Time.get_ticks_msec() - int(s.t_start)) / 1000.0, 0.1)
			return true, 1.5],
		["reports", func(lab) -> bool:
			var P = _pb(lab)
			PB.pace()
			if P.lab_reports.size() < 2 and since(lab) < 15.0:
				return false
			lab.m["net_reports"] = P.lab_reports
			var fl: Dictionary = P.lab_reports.get("Flipper", {})
			var wa: Dictionary = P.lab_reports.get("Watcher", {})
			var sc := int(lab.m.net_server_score)
			lab.m["net_ok"] = str(lab.m.net_play) == "" and sc > 0 and int(fl.get("pred", -1)) == sc and int(wa.get("seen", -1)) == sc \
				and int(wa.get("views", 0)) > 100 and int(lab.m.net_forced) < int(lab.m.net_server_ticks) / 20 and int(fl.get("bits", 0)) > 0
			for k in s.kids:
				OS.kill(int(k))   # (only our own children)
			lab._report(bool(lab.m.net_ok))
			return true],
	]
