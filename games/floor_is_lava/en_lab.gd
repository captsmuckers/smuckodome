extends RefCounted
## Critter labs (enemies.gd). Each prints "LAB <name> {...}" ("FAIL" on a problem).
##   lava_en_plan:  plan() is deterministic per seed, ~35% / ~70% of floors 2+ for SOME / LOTS (LOTS has every
##     SOME critter), never the garage, always a kind of that room; then a real headless --join client works
##     out the same plans (a digest over 60 seeds, and this tower's) and sees, from the server's packets, the
##     critters the server spawned when every floor opened.
##   lava_en_net:   a critter is out before a real --join client (--fake-lag=60,10,0) joins (the late joiner draws it
##     from the packets); the client stands on its floor, the critter notices it, winds up and knocks it away (the
##     client's own drawn body moves); then the critter holds still and the client's copy must sit where the
##     server's is.
##   lava_en_off:   the CRITTERS row (default SOME); set OFF, every floor opening spawns nothing and nothing is
##     sent; LOTS on the same tower spawns some.
##   lava_en_clean: critters on three floors; the round ends: all gone, the clients told (an empty packet); the mode
##     reloads (prematch switching, as a level setting does): the old node is freed, the new one is empty.
##   lava_climb_en: the lava_climb match (7 bots, the classic tower) with LOTS of critters: the bots still climb
##     (lava_climb's own checks), critters turned up, and the critters' numbers go in its LAB line.
##   lava_en_spots: a generated tower (random or --level-seed): every room's kinds at their scaled size spawn on
##     the open floor they can walk to, clear of furniture, the ways up and the hatches; no critter collider.
##   lava_en_shot_<kind>[_atk] (not gated, screenshots; run with --level-seed=N for the decorated rooms): that
##     critter in its room at eye level, idle (or winding up), the camera on it.

const Enemies = preload("res://games/floor_is_lava/enemies.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const S = preload("res://scripts/prematch_settings.gd")
const META_KEY := "_fil_en_clean"

var m          # the Floor Is Lava mode
var t := 0.0
var _done := false
var _s := {}
var fails: Array = []
var res := {}


func _init(mode) -> void:
	m = mode


static func wants(lab: String) -> bool:
	return lab.begins_with("lava_en_") or lab == "lava_climb_en"


static func is_client(lab: String) -> bool:
	return lab == "lava_en_client"


## The ENEMIES level a round uses: the setting in play and outside FIL's labs; LOTS in the critter labs; OFF in
## the other lava_* labs (they measure routes, pace, feel: a critter would only add noise).
static func level_for(lab: String, v) -> String:
	var s := str(v) if v != null else "some"
	if lab == "" or not lab.begins_with("lava_") or lab == "lava_en_off":
		return s
	if wants(lab):
		return "lots"
	return "off"


## Round tick (play phase). true = the lab took the tick (no lava, no touching).
func tick(dt: float) -> bool:
	t += dt
	if Net.lab != "lava_climb_en":
		m.round_left = 999.0   # (game time runs ~10x wall time here: the waits are on the wall clock)
	if OS.has_environment("FEN_DEBUG") and Engine.get_physics_frames() % 60 == 0:
		for e in m.enemies.en.values():
			var tp = m.game.players_by_peer.get(int(e.tgt))
			print("FEN %s k%d st%d pos%s tgt%d %s" % [e.kind, int(e.k), int(e.st), str((e.pos as Vector3).snapped(Vector3.ONE * 0.01)), int(e.tgt), str(tp.global_position.snapped(Vector3.ONE * 0.01)) if tp != null else ""])
		for p in m.players():
			print("FENP %d pos%s toast%s elim%s lay%d" % [p.peer_id, str(p.global_position.snapped(Vector3.ONE * 0.01)), m.toast.has(p.peer_id), p.eliminated, p.collision_layer])
	match Net.lab:
		"lava_en_plan":
			_plan_tick()
		"lava_en_net":
			_net_tick()
		"lava_en_off":
			_off_tick()
		"lava_en_clean":
			_clean_tick()
		"lava_en_spots":
			_spots_tick()
		"lava_climb_en":
			return false
		_:
			if Net.lab.begins_with("lava_en_shot_"):
				_shot_tick()
	return true


func _finish() -> void:
	if _done:
		return
	_done = true
	res["ok"] = fails.is_empty()
	if not fails.is_empty():
		res["FAIL"] = "; ".join(PackedStringArray(fails))
	m.lab_m = res
	m.lab_report()


func _check(what: String, ok: bool, got = null) -> void:
	res[what] = ok if got == null else got
	if not ok:
		fails.append("%s (got %s)" % [what, str(got)])


func _hold_host() -> void:
	m.lava_y = -20.0
	if m.game.players_by_peer.has(1):
		m._lab_safe[1] = true
		var host = m.game.players_by_peer[1]
		if host.global_position.distance_to(m.BENCH) > 6.0:
			m._to_bench(host)


## A floor spot on floor k (ground on the floor, clear of the routes), near `near`.
func _floor_spot(k: int, near: Vector3, r: float) -> Vector3:
	var en = m.enemies
	en._prep()
	# (the open floor a critter can reach: enemies.gd floor_cells(), not inside or under furniture)
	var cells: Array = (en.floor_cells(k, en.R) as Array).filter(func(c): return absf(c.x - near.x) <= r and absf(c.z - near.z) <= r)
	cells.shuffle()
	for c in cells.slice(0, 60):
		var g: float = c.y
		if not en._near_route(k, c):
			# room round it (nothing within 1 m at knee height)
			var clear := true
			for a in 8:
				var dir := Vector3(cos(a * TAU / 8.0), 0, sin(a * TAU / 8.0))
				if not en._ray(c + Vector3.UP * 0.4, c + Vector3.UP * 0.4 + dir * 1.2).is_empty():
					clear = false
					break
			if clear:
				return Vector3(c.x, g, c.z)
	return Vector3.INF


# ------------------------------------------------------------------ the --join client (shared)

func _start_client() -> void:
	var path := ProjectSettings.globalize_path("user://lab_fen%s.log" % Net.Wallet.lab_tag())
	DirAccess.remove_absolute(path)
	_s["log"] = path
	var args := PackedStringArray(["--headless", "--fixed-fps", "60", "--log-file", path])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Critter", "--lab=lava_en_client", "--fake-lag=60,10,0"])
	_s["kid"] = OS.create_process(OS.get_executable_path(), args)
	_s["t0_ms"] = Time.get_ticks_msec()


func _stop_client() -> void:
	if int(_s.get("kid", 0)) > 0:
		OS.kill(int(_s.kid))
		_s.kid = 0
	var fa := FileAccess.open(str(_s.get("log", "")), FileAccess.READ)
	if fa != null and fa.get_as_text().count("SCRIPT ERROR") > 0:
		fails.append("client script errors")


func _client_pid() -> int:
	for pid in m.game.players_by_peer:
		if int(pid) != 1 and not m.my_bots.has(int(pid)):
			return int(pid)
	return 0


## A mid-round joiner is made a lurker (on_player_spawned): this one plays.
func _unlurk(p) -> void:
	var pid: int = p.peer_id
	if m.toast.has(pid):
		m.toast.erase(pid)
		m._unlurk(p)
	p.eliminated = false
	p.parkour = true


func _ms() -> int:
	return Time.get_ticks_msec() - int(_s.get("t0_ms", Time.get_ticks_msec()))


## Client side (--lab=lava_en_client): 5x a second, what it sees (from the packets) and where it draws itself.
var _ct := 0.0


func client(dt: float) -> void:
	_ct += dt
	if _ct < 0.2 or m.game == null or not multiplayer_ok():
		return
	_ct = 0.0
	var me = m.game.players_by_peer.get(Net.my_id())
	var d := {"ms": Time.get_ticks_msec(), "seed": m.tower_seed, "seen": m.enemies.seen.duplicate(true)}
	if me != null:
		d["me"] = preload("res://scripts/interp.gd").drawn_pos(me)
	if m.tower_seed >= 0:
		d["plan_lots"] = Enemies.plan(m.tower_seed, m.order, "lots", m.NF)
		d["digest"] = digest()
	m.enemies.rpc_id(1, "_lab_rep", d)


func multiplayer_ok() -> bool:
	return m.multiplayer.has_multiplayer_peer() and not m.multiplayer.is_server() and m.multiplayer.get_unique_id() > 1


## Plans for seeds 1..60 (rooms shuffled per seed) at every level, hashed.
static func digest() -> String:
	var all: Array = []
	for s in range(1, 61):
		var order: Array = Seeded.new(s, ["en_lab_order"]).shuffled([0, 1, 2, 3, 4, 5, 6])
		for lvl in ["off", "some", "lots"]:
			all.append(Enemies.plan(s, order, lvl, 7))
	return Seeded.layout_hash(all)


# ------------------------------------------------------------------ lava_en_plan

func _plan_tick() -> void:
	_hold_host()
	if not _s.has("static"):
		_s["static"] = true
		_plan_static()
		m.enemies.reset("lots")
		for f in m.NF - 1:
			m._open(f)   # (every floor's critter turns up)
		m._pause = 0.0
		_start_client()
		return
	var rep: Dictionary = m.enemies.lab_rep
	var ok_seen := false
	if not rep.is_empty() and rep.has("plan_lots"):
		var want := {}
		for k in (rep.plan_lots as Array).size():
			if str(rep.plan_lots[k]) != "":
				want[k] = str(rep.plan_lots[k])
		var got := {}
		for id in rep.seen:
			got[int(rep.seen[id][1])] = str(rep.seen[id][0])
		ok_seen = want == got
		_s["want"] = want
		_s["got"] = got
	if ok_seen or _ms() > 60000:
		_stop_client()
		var server_plan: Array = m.enemies.plan_kinds
		_check("client_digest_same", not rep.is_empty() and str(rep.get("digest", "")) == digest(), str(rep.get("digest", "-")).substr(0, 8))
		_check("client_plan_same_as_server", not rep.is_empty() and rep.get("plan_lots", []) == server_plan, str(rep.get("plan_lots", "-")))
		var spawned := {}
		for s in m.enemies.spawned:
			spawned[int(s[0])] = str(s[1])
		var want_s := {}
		for k in server_plan.size():
			if str(server_plan[k]) != "":
				want_s[k] = str(server_plan[k])
		_check("server_spawned_its_plan", spawned == want_s, str(spawned))
		_check("client_sees_the_plan", ok_seen, "%s vs %s" % [str(_s.get("got", {})), str(_s.get("want", {}))])
		res["tower"] = m.tower_seed
		res["wall_s"] = snappedf(_ms() / 1000.0, 0.1)
		_finish()


## lava_en_spots (a generated tower: random, or --level-seed=N): on every floor 2..7, for every kind its room
## can have, 12 spawn spots (enemies.gd _spawn_spot) at the critter's scaled size. Each must be on the open floor
## the critter can walk to (floor_cells(): the slab itself, joined to where people come up), with its body box
## clear of furniture, and clear of the ways up and the hatches; a flier's in clear air. The critter has no
## collider (it can never block a way up). The LAB line has each floor's room scale and each kind's size.
func _spots_tick() -> void:
	if t < 1.0:
		m.lava_y = -20.0
		return   # (the colliders settle into the physics space first)
	_hold_host()
	if _done:
		return
	var en = m.enemies
	en.reset("lots")
	en._prep()
	var n := 0
	var bad: Array = []
	var sizes := {}
	var scales: Array = []
	var cells_n: Array = []
	for k in range(1, m.NF):
		var B: float = k * m.FH
		var sc := Enemies.room_scale_at(m, k)
		scales.append(sc)
		cells_n.append((en.floor_cells(k, en.R) as Array).size())
		for kind in Enemies.THEME_KINDS[int(m.order[k])]:
			var sz := Enemies.sized(kind, sc)
			var g: float = sz[1]
			var box: Vector3 = sz[0]
			sizes[kind] = [snappedf(maxf(box.x, maxf(box.y, box.z)), 0.01), snappedf(g, 0.01)]
			var fly: bool = Enemies.KINDS[kind].fly
			var cells: Array = en.floor_cells(k, en.R * g)
			if cells.size() < 20:
				bad.append("F%d %s: only %d open floor cells" % [k + 1, kind, cells.size()])
			for i in 12:
				var p: Vector3 = en._spawn_spot(k, fly, g)
				n += 1
				var why := ""
				if fly:
					var pq := PhysicsPointQueryParameters3D.new()
					pq.position = p
					if p.y < B + 0.5 or p.y > B + m.CLEAR - 0.2:
						why = "a flier out of the room's air"
					elif not en._space.intersect_point(pq, 1).is_empty():
						why = "a flier inside something"
				elif absf(p.y - B) > 0.12:
					why = "not on the floor"
				elif not cells.has(p):
					why = "not on the floor it can walk to"
				elif en._near_route(k, p, en.R * g):
					why = "by a way up or a hatch"
				if why != "":
					bad.append("F%d %s %s at %s" % [k + 1, kind, why, str(p.snapped(Vector3.ONE * 0.01))])
	# spawned for real (every floor opening): no collider anywhere under the critters' node
	for f in m.NF - 1:
		m._open(f)
	m._pause = 0.0
	var solid: Array = en.find_children("*", "CollisionObject3D", true, false)
	_check("spawn spots on the reachable floor, clear of the ways up", bad.is_empty(), bad.slice(0, 6))
	_check("critters have no collider", solid.is_empty(), solid.size())
	_check("critters turned up", en.spawned.size() >= 2, en.spawned.size())
	res["spots"] = n
	res["room_scale"] = scales
	res["open_cells"] = cells_n
	res["sizes_m_g"] = sizes
	res["tower"] = m.tower_seed
	_finish()


func _plan_static() -> void:
	var n := {"off": 0, "some": 0, "lots": 0}
	var floors := 0
	var kinds := {}
	var bad: Array = []
	for s in range(1, 401):
		var order: Array = Seeded.new(s, ["en_lab_order"]).shuffled([0, 1, 2, 3, 4, 5, 6])
		var pl := {}
		for lvl in ["off", "some", "lots"]:
			var a := Enemies.plan(s, order, lvl, 7)
			if a != Enemies.plan(s, order, lvl, 7):
				bad.append("seed %d %s not deterministic" % [s, lvl])
			pl[lvl] = a
			for k in a.size():
				if str(a[k]) == "":
					continue
				n[lvl] += 1
				kinds[a[k]] = true
				if k == 0:
					bad.append("seed %d: a critter in the garage-level floor" % s)
				elif not (Enemies.THEME_KINDS[int(order[k])] as Array).has(a[k]):
					bad.append("seed %d floor %d: %s in room %d" % [s, k, a[k], int(order[k])])
		for k in 7:
			if str(pl.some[k]) != "" and pl.lots[k] != pl.some[k]:
				bad.append("seed %d floor %d: SOME has %s, LOTS %s" % [s, k, pl.some[k], pl.lots[k]])
		floors += 6
	var some_r := float(n.some) / floors
	var lots_r := float(n.lots) / floors
	_check("off_none", n.off == 0, n.off)
	_check("some_rate", some_r > 0.29 and some_r < 0.41, snappedf(some_r, 0.001))
	_check("lots_rate", lots_r > 0.63 and lots_r < 0.77, snappedf(lots_r, 0.001))
	_check("every_kind_turns_up", kinds.size() == Enemies.KIND_IDS.size(), kinds.size())
	_check("plans_consistent", bad.is_empty(), bad.slice(0, 3))


# ------------------------------------------------------------------ lava_en_net

func _net_tick() -> void:
	_hold_host()
	var en = m.enemies
	if not _s.has("ph"):
		_s["ph"] = 0
		en.reset("lots")
		# the critter is out before anyone joins (a late joiner must draw it)
		var at := _floor_spot(1, Vector3(-6, 0, 0), 5.0)
		if at == Vector3.INF:
			at = Vector3(-6, m.FH, 0)
		_s["cat"] = at
		_s["id"] = en.spawn("rat", 1, at)
		en.hold = true
		_start_client()
		return
	var pid := _client_pid()
	var p = m.game.players_by_peer.get(pid) if pid > 0 else null
	var rep: Dictionary = en.lab_rep
	var e: Dictionary = en.en.get(int(_s.id), {})
	match int(_s.ph):
		0:   # waiting for the client; park it on the critter's floor 4.5 m away, standing still
			if p != null:
				_unlurk(p)
				var at: Vector3 = _s.cat
				var spot := _floor_spot(1, at + Vector3(4.5, 0, 0), 1.5)
				if spot == Vector3.INF:
					spot = at + Vector3(4.5, 0, 0)
				m.respawn(p, spot + Vector3.UP * 0.95)
				_s["spot"] = spot + Vector3.UP * 0.95
				_s.ph = 1
				_s["ph_ms"] = _ms()
		1:   # the late joiner draws it (from the packets) before it moves
			if p != null:
				_unlurk(p)
			var seen_it := false
			if not rep.is_empty():
				for id in rep.seen:
					if str(rep.seen[id][0]) == "rat":
						seen_it = true
			if seen_it and _ms() - int(_s.ph_ms) > 1500:
				res["late_join_seen_s"] = snappedf((_ms() - int(_s.ph_ms)) / 1000.0, 0.1)
				_s["me0"] = rep.get("me", Vector3.INF)
				en.hold = false
				_s.ph = 2
				_s["ph_ms"] = _ms()
			elif _ms() - int(_s.ph_ms) > 30000:
				fails.append("the client never saw the critter")
				_s.ph = 9
		2:   # it notices, winds up, knocks the client away
			if p != null:
				_unlurk(p)
				p.eliminated = false
			var hit := false
			for h in en.hit_log:
				if int(h[0]) == pid:
					hit = true
			if hit:
				res["hit_after_s"] = snappedf((_ms() - int(_s.ph_ms)) / 1000.0, 0.1)
				res["server_vel_after_hit"] = snappedf((p.linear_velocity as Vector3).length(), 0.1) if p != null else -1.0
				_s.ph = 3
				_s["ph_ms"] = _ms()
				_s["far"] = 0.0
			elif _ms() - int(_s.ph_ms) > 40000:
				fails.append("the critter never hit the client (state %s)" % str(e.get("st", "-")))
				_s.ph = 9
		3:   # the client's own body flies off (its drawn position)
			var me0: Vector3 = _s.get("me0", Vector3.INF)
			if not rep.is_empty() and rep.has("me") and me0 != Vector3.INF:
				_s.far = maxf(float(_s.far), (rep.me as Vector3).distance_to(me0))
			if _ms() - int(_s.ph_ms) > 2500:
				res["client_knocked_m"] = snappedf(float(_s.far), 0.01)
				if float(_s.far) < 1.0:
					fails.append("the client's body moved only %.2f m after the hit" % float(_s.far))
				en.hold = true
				_s.ph = 4
				_s["ph_ms"] = _ms()
		4:   # held still: the client's copy sits where the server's is
			if _ms() - int(_s.ph_ms) > 1500:
				var sp: Vector3 = e.get("pos", Vector3.INF)
				var cp := Vector3.INF
				if not rep.is_empty():
					for id in rep.seen:
						if int(id) == int(_s.id):
							cp = rep.seen[id][2]
				res["client_off_m"] = snappedf(cp.distance_to(sp), 0.01) if cp != Vector3.INF and sp != Vector3.INF else -1.0
				if cp == Vector3.INF or cp.distance_to(sp) > 0.05:
					fails.append("the client has the critter at %s, the server at %s" % [str(cp), str(sp)])
				res["packets"] = en.packets
				_s.ph = 9
		9:
			_stop_client()
			res["wall_s"] = snappedf(_ms() / 1000.0, 0.1)
			_finish()


# ------------------------------------------------------------------ lava_en_off

func _off_tick() -> void:
	_hold_host()
	if _s.has("done") or t < 0.3:
		return
	if not _s.has("ph"):
		_s["ph"] = 1
		var r := S.row("floor_is_lava", "enemies")
		_check("row_default_some", str(r.get("default", "")) == "some", r.get("default"))
		_check("row_three_choices", (r.get("choices", []) as Array).size() == 3, (r.get("choices", []) as Array).size())
		_check("setting_default_some", str(m.setting("enemies")) == "some", m.setting("enemies"))
		m.game.prematch.store.values["enemies"] = "off"
		_check("setting_off", str(m.setting("enemies")) == "off", m.setting("enemies"))
		m.enemies.reset(level_for(Net.lab, m.setting("enemies")))
		_s["p0"] = m.enemies.packets
		for f in m.NF - 1:
			m._open(f)
		m._pause = 0.0
		_s["t1"] = t
		return
	if int(_s.ph) == 1 and t > float(_s.t1) + 2.0:
		var pl: Array = m.enemies.plan_kinds
		_check("off_plan_empty", pl.filter(func(x): return str(x) != "").is_empty(), pl)
		_check("off_none_spawned", m.enemies.spawned.is_empty() and m.enemies.alive() == 0, m.enemies.spawned.size())
		_check("off_nothing_sent", m.enemies.packets == int(_s.p0), m.enemies.packets - int(_s.p0))
		# LOTS on the same tower: some turn up
		m.game.prematch.store.values["enemies"] = "lots"
		m.enemies.reset(level_for(Net.lab, m.setting("enemies")))
		for f in m.NF - 1:
			m.enemies.floor_opened(f)
		_check("lots_spawns", m.enemies.alive() > 0, m.enemies.alive())
		res["lots_plan"] = m.enemies.plan_kinds
		m.game.prematch.store.values["enemies"] = "some"
		_s["done"] = true
		_finish()


# ------------------------------------------------------------------ lava_en_clean

func _clean_tick() -> void:
	_hold_host()
	if m.game.has_meta(META_KEY):
		_after_reload()
		return
	if t < 0.3 or _s.has("ph"):
		return
	_s["ph"] = 1
	var en = m.enemies
	en.reset("lots")
	for k in [1, 2, 3]:
		var kinds: Array = Enemies.THEME_KINDS[int(m.order[k])]
		en.spawn(str(kinds[0]), k)
	en.lab_post = Callable(self, "_clean_post")
	_s["t1"] = t


## (enemies.tick, every phase) the round ends with them out; then the mode reloads.
func _clean_post(_dt: float) -> void:
	var en = m.enemies
	if int(_s.get("ph", 0)) == 1 and t > float(_s.t1) + 1.0:
		_check("three_out", en.alive() == 3, en.alive())
		_check("host_draws_three", en.seen.size() == 3, en.seen.size())
		_s.ph = 2
		m.end_round([])
		_s["post_n"] = 0
	elif int(_s.get("ph", 0)) == 2 and int(_s.post_n) < 20:
		_s.post_n = int(_s.post_n) + 1   # (ticks, not wall time: the post phase is short in game time)
	elif int(_s.get("ph", 0)) == 2:
		_check("round_end_all_gone", en.alive() == 0, en.alive())
		_check("round_end_clients_told", en.seen.is_empty(), en.seen.size())
		_s.ph = 3
		m.game.set_meta(META_KEY, {"old": en.get_instance_id(), "m": res.duplicate(), "f": fails.duplicate()})
		en.lab_post = Callable()
		m.game.prematch.switching = true
		m.game.request_mode("floor_is_lava")


func _after_reload() -> void:
	if t < 0.5 or _done:
		return
	var d: Dictionary = m.game.get_meta(META_KEY)
	m.game.remove_meta(META_KEY)
	m.game.prematch.switching = false
	res.merge(d.get("m", {}))
	fails.append_array(d.get("f", []))
	var old = instance_from_id(int(d.old))
	_check("old_node_freed", old == null or not is_instance_valid(old), str(old))
	_check("new_mode_empty", m.enemies.alive() == 0 and m.enemies.seen.is_empty(), m.enemies.alive())
	var n := 0
	for c in m.get_children():
		if str(c.name).begins_with("Enemies"):
			n += 1
	_check("one_enemies_node", n == 1, n)
	_finish()


# ------------------------------------------------------------------ lava_climb_en (is_over hook)

func climb_report(lm: Dictionary, f: Array) -> void:
	var en = m.enemies
	lm["critters"] = en.spawned.size()
	lm["critter_kinds"] = en.spawned.map(func(s): return "%s@%d" % [str(s[1]), int(s[0]) + 1])
	lm["critter_hits"] = en.hits
	lm["critters_gone"] = en.gone.size()
	if en.spawned.size() < 2:
		f.append("only %d critters turned up with LOTS" % en.spawned.size())


# ------------------------------------------------------------------ lava_en_shot_<kind>[_atk]

func _shot_tick() -> void:
	var name := Net.lab.substr("lava_en_shot_".length())
	var atk := name.ends_with("_atk")
	if atk:
		name = name.substr(0, name.length() - 4)
	var en = m.enemies
	if not _s.has("k") and t < 1.0:
		m.lava_y = -20.0
		return   # (the colliders settle into the physics space first: the rays below need them)
	if not _s.has("k"):
		# the room this kind lives in, wherever it is in this tower
		var k := -1
		for kk in range(1, m.NF):
			if (Enemies.THEME_KINDS[int(m.order[kk])] as Array).has(name):
				k = kk
				break
		if k < 0:
			for kk in m.NF:
				if (Enemies.THEME_KINDS[int(m.order[kk])] as Array).has(name):
					k = kk
					break
		k = maxi(k, 0)
		_s["k"] = k
		en.reset("lots")
		var B: float = k * m.FH
		var fly: bool = Enemies.KINDS[name].fly
		var boxes := _dress_boxes(B)
		var at := Vector3(0, B, 1.0)
		for tries in 40:
			var c := _floor_spot(k, Vector3(randf_range(-7, 7), 0, randf_range(-3.5, 3.5)), 2.0)
			if c == Vector3.INF:
				continue
			var body := c + Vector3.UP * (1.5 if fly else 0.3)
			var free := true
			for bb in boxes:
				if (bb as AABB).grow(0.7).has_point(body):
					free = false
					break
			if free:
				at = c
				break
		if fly:
			at.y = B + 1.5 * maxf(1.0, Enemies.sized(name, Enemies.room_scale_at(m, k))[1] * 0.8)
		_s["at"] = at
		_s["id"] = en.spawn(name, k, at)
		en.hold = true
		var e: Dictionary = en.en[int(_s.id)]
		e.st = Enemies.S_TELL if atk else Enemies.S_WANDER
		# the camera: 3.2 m off at eye height (1.6 m over the floor), looking at it, from the room's middle side
		var gk: float = e.g
		var look := at + Vector3.UP * (0.0 if fly else 0.3 * gk)
		var eye := _shot_eye(at, look, B, sqrt(gk))
		e.yaw = atan2(eye.x - at.x, eye.z - at.z) + (0.5 if not atk else 0.0)
		m.game._shot_cam = [eye.x, eye.y, eye.z, look.x, look.y, look.z]
		for f in k:
			m.lk[f] = 1
		m._apply_lids()
		m._send_state()
	m.lava_y = int(_s.k) * m.FH - 2.0
	if m.game.players_by_peer.has(1):
		m._lab_safe[1] = true
		var host = m.game.players_by_peer[1]
		if host.global_position.distance_to(m.BENCH) > 6.0:
			m._to_bench(host)


## Where the screenshot camera stands: 3.2 m from the critter at eye height (1.6 m over the floor), in the open,
## with a clear view of it; the side toward the room's middle first.
func _shot_eye(at: Vector3, look: Vector3, B: float, dk := 1.0) -> Vector3:
	var en = m.enemies
	en._prep()
	var mid := Vector3(-at.x, 0, -at.z).normalized() if Vector2(at.x, at.z).length() > 0.5 else Vector3(0, 0, 1)
	var best := at + mid * 3.2 * dk
	best.y = B + 1.6
	var best_s := -INF
	# (the rooms' dressing is drawn only, no colliders: its boxes block the view too)
	var boxes := _dress_boxes(B)
	for i in 24:
		var dir := mid.rotated(Vector3.UP, i * TAU / 24.0)
		for dist in [3.2 * dk, 2.6 * dk, 3.8 * dk]:
			var eye := at + dir * float(dist)
			eye.y = B + 1.6
			if absf(eye.x) > m.HX - 0.4 or absf(eye.z) > m.HZ - 0.4:
				continue
			if not en._ray(eye, look).is_empty() or not en._ray(look, eye).is_empty():
				continue
			var hidden := false
			for bb in boxes:
				if (bb as AABB).has_point(eye) or ((bb as AABB).intersects_segment(eye, look) and not (bb as AABB).has_point(look)):
					hidden = true
					break
			if hidden:
				continue
			var q := PhysicsPointQueryParameters3D.new()
			q.position = eye
			if not en._space.intersect_point(q, 1).is_empty():
				continue
			var room := 0.0
			for a in 8:
				var d8 := Vector3(cos(a * TAU / 8.0), 0, sin(a * TAU / 8.0))
				room += 1.0 if en._ray(eye, eye + d8 * 0.6).is_empty() else 0.0
			var sc := room - i * 0.02 - absf(float(dist) - 3.2 * dk)
			if sc > best_s:
				best_s = sc
				best = eye
	return best


func _dress_boxes(B: float) -> Array:
	var boxes: Array = []
	var k := int(floor((B + 0.5) / m.FH))
	if k < m._fl.size():
		for mi in (m._fl[k] as Node).find_children("*", "MeshInstance3D", true, false):
			var bb: AABB = (mi as MeshInstance3D).global_transform * (mi as MeshInstance3D).get_aabb()
			if bb.size.x < 8.0 and bb.size.z < 8.0 and bb.size.y < 7.0 and bb.end.y > B + 0.2:
				boxes.append(bb.grow(0.15))
	return boxes
