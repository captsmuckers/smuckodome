extends RefCounted
## Golden cases: Team Line Tower Wars race pick, slots, match end and step, and the bots' plans (P4-TW-19, 20, 21).
## C#: port/core/TowerWars/TltwRules.*.cs; tests: port/tests/TowerWars/Tltw*Tests.cs. Uses the tltw_rules exporter's cut
## script and match helpers (tools/port_export/tltw_rules.gd), so the state forms are the same (TltwData in C#), plus
## each slot's extra keys (_slot_more) and the match's (_more).
##   pick:    sessions of _srv_pick / _bot_race / _pick_tick / _race_shown (global random).
##   slots:   sessions of spawn_data (people joining; full teams open a new pair of yards), _slots_tick (people leaving:
##            bots take over; bots without a body are logged), _take_bot_slot.
##   end:     _tiebreak / _final_winner / _humans queries.
##   step:    sessions of the server step (_server_tick without labs, screenshots, network, sound, bot bodies).
##   bhelp:   _plan, towers_in, _defence_vs, _walk_next.
##   bplan:   _bot_plan on seeded bot brains (global random).

const TR = preload("res://tools/port_export/tltw_rules.gd")
const SRC := "scripts/modes/team_line_tower_wars.gd"

var tr = null
var S = null


func run(w) -> void:
	tr = TR.new()
	if not tr._build():
		return
	S = tr.S
	var g := RandomNumberGenerator.new()
	g.seed = 2727
	_sessions(w, g, "pick", 12, ["pick", "pick", "bot_race", "tick", "tick", "shown"], true)
	_sessions(w, g, "slots", 14, ["join", "join", "leave", "slots_tick", "take"], false)
	_end(w, g)
	_sessions(w, g, "step", 10, ["step"], false)
	_helpers(w, g)
	_sessions(w, g, "bplan", 24, ["bplan"], false)
	_net(w, g)


static func _v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


static func _brain_out(br: Dictionary) -> Array:
	if not br.has("think"):
		return []
	var a: Dictionary = br.get("act", {})
	var ao: Array = [] if a.is_empty() else [a.L, a.ci, a.k, float(a.get("t", 0.0)), bool(a.get("up", false)), int(a.get("b", -1))]
	return [float(br.think), ao, _v3(br.goal), int(br.pb), float(br.stuck), br.fav.duplicate() if br.has("fav") else null]


static func _slot_more(s) -> Array:
	if s == null:
		return []
	return [float(s.get("pick_at", -1.0)), float(s.get("spent_b", 0.0)), _brain_out(s.get("brain", {})), bool(s.get("body", false)), int(s.get("kit", 0))]


func _more(o) -> Dictionary:
	var sm: Array = []
	for s in o.slots:
		sm.append(_slot_more(s))
	var cp: Array = []
	for L in o.closed_props.size():
		cp.append(o.closed_props[L].duplicate())
	return {"slots2": sm, "teams": tr._pairs(o.teams), "bot_seq": o._bot_seq, "bots_on": o._bots_on, "winner": o._winner,
		"time_left": o.time_left, "banner": o._banner, "banner_t": o._banner_t, "peak": o.peak_creeps, "closed": cp, "pick_t": o._pick_t,
		"bodies": o.bodies.duplicate(), "gold_x": o.gold_x, "players": o.Net.players.keys(), "bots": o.Net.bots.keys(), "autopilot": o._autopilot}


func _setup(g: RandomNumberGenerator, o, n: int, case: String) -> Array:
	var open: Array = tr._setup(g, o, n)
	o.teams = {}
	o._bot_seq = 20
	o._bots_on = g.randf() < 0.9
	o._winner = -1
	o.time_left = [-1.0, -1.0, 5.0][g.randi_range(0, 2)]
	o._banner = ""
	o._banner_t = 0.0
	o.peak_creeps = 0
	o.closed_props = []
	o.bodies = []
	o.gold_x = [1.0, 2.0][g.randi_range(0, 1)]
	o.Net.players = {}
	o.Net.bots = {}
	o._autopilot = false
	o._pick_t = g.randf_range(0.0, 20.0)
	for L in 2 * S.MAX_LANES:
		o.closed_props.append([] if o.slots[L] != null else [900 + 2 * L, 901 + 2 * L])
	for L in open:
		var s: Dictionary = o.slots[L]
		o.teams[s.pid] = L / S.MAX_LANES
		if not s.bot:
			o.Net.players[s.pid] = true
		s.plan = o._plan()
		s.spent_b = [0.0, g.randf_range(0.0, 900.0)][g.randi_range(0, 1)]
		s.body = s.bot
		if case == "pick":
			s.race = -1 if g.randf() < 0.75 else g.randi_range(0, 4)
			if s.bot and g.randf() < 0.3:
				s.pick_at = g.randf_range(1.0, 4.0)
			if not s.bot and g.randf() < 0.2:
				o.Net.bots[s.pid] = true
		if case == "bplan" or g.randf() < 0.3:
			s.brain = {"think": g.randf_range(-0.5, 2.0), "act": {}, "goal": Vector3(g.randf_range(-60.0, 60.0), 0, g.randf_range(-14.0, 14.0)),
				"pb": g.randi_range(0, 5), "leak_t": [-99.0, o._clock - g.randf_range(0.0, 30.0)][g.randi_range(0, 1)], "stuck": g.randf_range(0.0, 1.5)}
			if g.randf() < 0.3:
				var fav: Array = []
				for k in S.TOWERS.size():
					fav.append(g.randi_range(0, 1))
				s.brain.fav = fav
			if g.randf() < 0.2:
				s.brain.act = {"type": "build", "L": L, "ci": g.randi_range(0, S.N - 1), "k": 0, "t": 0.5}
	if case == "step":
		o._quiet = n % 5 == 3
	return open


func _input(o, open: Array) -> Dictionary:
	var d: Dictionary = tr._dump(o, open)
	d.merge(_more(o))
	d["quiet"] = o._quiet
	return d


func _sessions(w, g: RandomNumberGenerator, case: String, count: int, menu: Array, picking: bool) -> void:
	var o = S.new()
	var items: Array = []
	for n in count:
		var open: Array = _setup(g, o, n, case)
		if open.is_empty():
			continue
		o._picking = picking and n % 7 != 3
		var seed_v := g.randi()
		seed(seed_v)
		var inp := _input(o, open)
		inp["seed"] = seed_v
		var ops: Array = []
		var steps: Array = []
		var next_pid := 50
		for step in (40 if case == "step" else 16):
			var what: String = menu[g.randi_range(0, menu.size() - 1)]
			var L: int = open[g.randi_range(0, open.size() - 1)]
			var si: int = open[g.randi_range(0, open.size() - 1)]
			var s = o.slots[si]
			var op: Array
			var res = null
			match what:
				"pick":
					var pid: int = (s.pid if s != null else 999) if g.randf() < 0.9 else 999
					var r := g.randi_range(-1, 6)
					op = ["pick", pid, r]
					res = o._srv_pick(pid, r)
				"bot_race":
					var t := g.randi_range(-1, 1)
					op = ["bot_race", t]
					res = o._bot_race(t)
				"tick":
					var dt: float = [0.5, 1.0, 3.0, 9.0][g.randi_range(0, 3)]
					op = ["pick_tick", dt]
					if o._picking:
						o._pick_tick(dt)
				"shown":
					op = ["shown", si]
					res = o._race_shown(s) if s != null else null
				"join":
					var pid := next_pid
					next_pid += 1
					op = ["join", pid]
					o.Net.players[pid] = true
					o.names[pid] = "P%d" % pid
					var sd: Dictionary = o.spawn_data(pid)
					res = sd.team
				"leave":
					var humans: Array = o.Net.players.keys()
					if humans.is_empty():
						op = ["slots_tick"]
						o._slots_tick()
					else:
						var pid: int = humans[g.randi_range(0, humans.size() - 1)]
						op = ["leave", pid]
						o.Net.players.erase(pid)
				"slots_tick":
					op = ["slots_tick"]
					o._slots_tick()
				"take":
					var pid := next_pid
					next_pid += 1
					var t := g.randi_range(0, 1)
					op = ["take", t, pid]
					o.Net.players[pid] = true
					o.names[pid] = "P%d" % pid
					var got = o._take_bot_slot(t, pid)
					res = -1 if got == null else int(got.L)
				"step":
					var dt: float = [0.1, 0.25, 0.5][g.randi_range(0, 2)]
					op = ["step", dt]
					o._step(dt)
				"bsend":
					if s == null or not s.has("brain") or not s.brain.has("think"):
						op = ["clock", 0.0]
					else:
						op = ["bsend", si]
						res = o._bot_plan_send(s, s.brain)
				"bbuild", "bplan":
					if s == null or not s.has("brain") or not s.brain.has("think"):
						op = ["clock", 0.0]
					else:
						op = [what, si]
						if what == "bbuild":
							o._bot_plan_build(s, s.brain)
						else:
							o._bot_plan(s, s.brain)
						if g.randf() < 0.5:
							s.brain.act = {}   # (a bot that acted: free to plan again)
							op.append(true)
			ops.append(op)
			var out: Dictionary = tr._dump(o, open)
			out.merge(_more(o))
			out["res"] = res
			steps.append(out)
			tr._clear(o)
			o.bodies = []
		inp["ops"] = ops
		items.append({"id": "%s %d" % [case, n], "in": inp, "out": {"steps": steps}})
	w.write_case(case, SRC, items)


func _end(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 80:
		var open: Array = _setup(g, o, n, "end")
		if open.is_empty():
			continue
		for t in 2:
			o.tlives[t] = [0, 5, g.randi_range(0, 40)][g.randi_range(0, 2)]
			o.team_kills[t] = [10, g.randi_range(0, 40)][g.randi_range(0, 1)]
		if n % 3 == 0:
			for L in open:
				o.slots[L].inc = 20
		o._winner = [-1, -1, 0, 1, 2][g.randi_range(0, 4)]
		o.kills = {}
		for pid in [-3, 0, 5, 11, 12]:
			if g.randf() < 0.6:
				o.kills[pid] = g.randi_range(0, 30)
		var inp := _input(o, open)
		inp["kills"] = tr._pairs(o.kills)
		items.append({"id": "end %d" % n, "in": inp, "out": {"tiebreak": o._tiebreak(), "final": o._final_winner(), "humans": tr._pairs(o._humans(o.kills))}})
	w.write_case("end", SRC, items)


func _helpers(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 40:
		var open: Array = _setup(g, o, n, "bhelp")
		if open.is_empty():
			continue
		var ins: Array = []
		var outs: Array = []
		for j in 10:
			var L: int = open[g.randi_range(0, open.size() - 1)]
			var pos := Vector3(o._lane_x(L) + g.randf_range(-6.0, 6.0), 1.0, g.randf_range(-15.0, 13.0)) if g.randf() < 0.85 else Vector3(g.randf_range(-80, 80), 1.0, g.randf_range(-20, 20))
			var goal := g.randi_range(0, S.N - 1)
			ins.append([L, _v3(pos), goal])
			var dv: Dictionary = o._defence_vs(L)
			outs.append({"towers_in": o.towers_in(L), "defence": tr._pairs(dv), "walk": _v3(o._walk_next(L, pos, goal))})
		var inp := _input(o, open)
		inp["q"] = ins
		items.append({"id": "bhelp %d" % n, "in": inp, "out": {"plan": o._plan(), "q": outs}})
	w.write_case("bhelp", SRC, items)


## The network forms (P4-TW-22): _client_state, the text part of _send_state, _peer_state for a few peers, _c_state's
## unpacking of that (with the text part), and _send_creeps' chunks. int-keyed dictionaries are written as [key, value]
## pairs, packed arrays as plain arrays.
static func _cs_json(cs: Dictionary) -> Dictionary:
	var me: Array = []
	for pid in cs.me:
		var r: Array = cs.me[pid]
		me.append([pid, [r[0], r[1], r[2], r[3], Array(r[4]), Array(r[5]), Array(r[6]), Array(r[7]), r[8]]])
	var lanes: Array = []
	for L in cs.get("lanes", {}):
		lanes.append([L, cs.lanes[L]])
	var out := {}
	for k in cs:
		if k in ["me", "lanes"]:
			continue
		var v = cs[k]
		out[k] = Array(v) if (v is PackedInt32Array or v is PackedByteArray) else v
	out["me"] = me
	if cs.has("lanes"):
		out["lanes"] = lanes
	return out


static func _text_json(t: Dictionary) -> Dictionary:
	return {"names": TR._pairs(t.names), "logs": TR._pairs(t.logs), "feed": t.feed}


func _net(w, g: RandomNumberGenerator) -> void:
	var o = S.new()
	var items: Array = []
	for n in 50:
		var open: Array = _setup(g, o, n, "net")
		if open.is_empty():
			continue
		o._picking = n % 5 == 2
		o._party = n % 3 == 1
		o._pace = [1.0, 1.0, 2.0][n % 3]
		for L in open:
			o.slots[L].kit = g.randi_range(0, 2)
			if g.randf() < 0.3:
				o.slots[L].race = -1
			for j in g.randi_range(0, 3):
				o.lane_log[L].append("log %d" % j)
		for j in g.randi_range(0, 4):
			o.feed.append([g.randi_range(0, 1), "feed %d" % j])
		if n % 5 == 4:
			for j in g.randi_range(100, 260):
				o._spawn_creep(open[0], g.randi_range(0, 14), 0, 0, 1.0)
		o._shots = PackedInt32Array()
		for j in g.randi_range(0, 30):
			o._shots.append(g.randi_range(0, 99999))
		var inp := _input(o, open)
		inp["shots_in"] = Array(o._shots)
		var cs: Dictionary = o._client_state()
		var text: Dictionary = o._text_part(cs)
		var peers: Array = []
		var pids: Array = cs.me.keys() + [999]
		for pid in pids:
			var pk: Dictionary = o._peer_state(cs, pid)
			var un: Dictionary = o._unpack_state(pk.duplicate(true), text)
			peers.append({"pid": pid, "peer": _cs_json(pk), "unpack": _cs_json(un)})
		var chunks: Array = []
		for ch in o._creep_chunks():
			chunks.append(Array(ch))
		items.append({"id": "net %d" % n, "in": inp, "out": {"cs": _cs_json(cs), "text": _text_json(text), "peers": peers, "chunks": chunks,
			"after": tr._dump(o, open)}})
	w.write_case("net", SRC, items)
