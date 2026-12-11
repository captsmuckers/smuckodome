extends RefCounted
## Golden cases: the yard games' server rules (C#: port/core/Yard/YardGames.cs, YardHud.cs; tests:
## port/tests/Yard/YardGamesTests.cs, YardHudTests.cs).
##   consts   toys.gd:13-34, courts.gd:5-11, throws.gd:9-14, yard.gd:14-58 (the numbers the rules use)
##   hoop     courts.gd:93-176 tick / _tick_hoop / _on_court / _score: scripted balls, every frame's calls
##   lane     courts.gd:180-292 _pin_down / _tick_lane / _count / _reset_pins / _ball_back: scripted rolls
##   throws   throws.gd:75-205 _tick_bags / _on_board / _landed / _can_down / _cans_down / _tick_cans / _sync
##   slots    toys.gd:106-213 _tick_slots / _return / _spawn_slot: idle, abandon, flip, balloon timers
##   floats   toys.gd:216-338 _tick_floats / _attach / let_go / pop / _detach: balloon lift and gentle fall
##   gear     toys.gd:447-579 _tick_refill / _tick_wash / _blast / _blow / _tick_tramp: one call each
##   hud      lobby.gd:993-1016 hud (+ vote_menu.gd:706-831 tally_text / voted_order / nice_name / _title_of)
##   prompt   lobby.gd:941-966 in_wardrobe / prompt_for (casino null) + toys/courts/throws prompt
## The parts extend part.gd (a Node with RPCs) and the lobby extends mode.gd, so the real functions are cut out
## (tools/port_export/_cut.gd) into one script per part with fakes for the engine: entities are FakeE (position, up
## axis, velocity, meta), and every engine call (note, announce, fx, sfx, broadcasts, put, drop, spawn, despawn,
## forces) is recorded in order. A scripted director moves the bodies between frames (no physics engine): its
## per-frame body states are the "in", the calls and the rule state are the "out".

const Cut = preload("res://tools/port_export/_cut.gd")
const LOBBY := "res://scripts/modes/lobby.gd"
const YARD := "res://scripts/lobby/yard.gd"
const PART := "res://scripts/lobby/part.gd"
const COURTS := "res://scripts/lobby/courts.gd"
const THROWS := "res://scripts/lobby/throws.gd"
const TOYS := "res://scripts/lobby/toys.gd"
const DT := 1.0 / 60.0

const YARD_CONSTS := ["X0", "X1", "Z0", "Z1", "CENTER", "SIZE", "RACK", "BENCH_H", "BALLOON_POST", "TRAMP", "TRAMP_R",
	"TRAMP_TOP", "GARAGE", "GARAGE_W", "GARAGE_D", "BAY_X", "TRACK", "TRACK_SIZE", "ISLAND", "COURT", "COURT_SIZE", "HOOP",
	"RIM_R", "BACKBOARD_Z", "LANE_X", "LANE_W", "FOUL_Z", "LANE_END_Z", "BACKSTOP_Z", "PIN_Z", "PIN_GAP", "BALL_HOME",
	"THROW_LINE_Z", "HOLE_BOARD", "BOARD_SIZE", "BOARD_H", "HOLE", "HOLE_W", "CAN_PLANK", "CAN_N"]
const TOY_CONSTS := ["VEH_FLIP_T", "VEH_ABANDON", "RACK_IDLE", "BALLOON_IDLE", "BALLOON_AWAY", "RESPAWN_T", "MAX_H", "RISE",
	"MAX_BALLOONS", "FALL_V", "PAINT_MAX", "PAINT_CD", "PAINT_REFILL", "RPG_CD", "ROCKET_SPEED", "ROCKET_LIFE", "BLAST_R",
	"BLOWER_LEN", "BLOWER_DEG", "TRAMP_V", "POOL", "POOL_R"]
const COURT_CONSTS := ["BALL_R", "STREAK_RESET_Y", "BALL_IDLE", "BOWL_SETTLE", "BOWL_MAX_ROLL", "PIN_H", "PIN_R"]
const THROW_CONSTS := ["HOLE_PTS", "BOARD_PTS", "WIN_PTS", "BAG_BACK", "CAN_RESET", "CAN_IDLE"]

## The engine side every part script gets: entities, players, game, mode, Net and the recorded calls.
const SHIMS := """
class Rec:
	static var LOG: Array = []
	static func j(v):
		if v is Vector3:
			return [v.x, v.y, v.z]
		if v is Array:
			var o: Array = []
			for x in v:
				o.append(j(x))
			return o
		if v is Dictionary:
			var d := {}
			for k in v:
				d[k] = j(v[k])
			return d
		return v
	static func rot_deg(b: Basis) -> Array:
		var e := b.get_euler()
		return [snappedf(rad_to_deg(e.x), 0.001), snappedf(rad_to_deg(e.y), 0.001), snappedf(rad_to_deg(e.z), 0.001)]


class FakeE:
	var eid := 0
	var global_position := Vector3.ZERO
	var global_basis := Basis()
	var linear_velocity := Vector3.ZERO
	var angular_velocity := Vector3.ZERO
	var freeze := false:
		set(v):
			freeze = v
			Rec.LOG.append(["freeze", eid, v])
	var freeze_mode := 0
	var gravity_scale := 1.0:
		set(v):
			gravity_scale = v
			Rec.LOG.append(["gravity", eid, v])
	var linear_damp := 0.0:
		set(v):
			linear_damp = v
			Rec.LOG.append(["damp", eid, v])
	var data := {}
	var rigid := true
	var mass := 1.0
	var crew_n := 0
	# players
	var peer_id := 0
	var pname := ""
	var vehicle = null
	var grab_target = null
	var grab_lock := false
	var net_flags := 0
	var on_ground := false
	var aim_flat := Vector3.ZERO
	var global_transform: Transform3D:
		set(v):
			global_position = v.origin
			global_basis = v.basis
		get:
			return Transform3D(global_basis, global_position)
	func crew() -> Array:
		var o: Array = []
		for i in crew_n:
			o.append(i)
		return o
	func eject_all(_hard: bool) -> void:
		Rec.LOG.append(["eject", eid])
	func apply_central_force(f: Vector3) -> void:
		Rec.LOG.append(["force", eid, [f.x, f.y, f.z]])
	func apply_central_impulse(f: Vector3) -> void:
		Rec.LOG.append(["impulse", eid, [f.x, f.y, f.z]])
	func knock(t: float) -> void:
		Rec.LOG.append(["knock", eid, t])
	func _release() -> void:
		Rec.LOG.append(["release", peer_id])
		grab_target = null
	func _ground():
		return 1 if on_ground else null


class FakeGame:
	var entities := {}
	var players_by_peer := {}
	var next_eid := 100
	var inputs := {}
	func fx(n: String, pos: Vector3, size := 1.0) -> void:
		Rec.LOG.append(["fx", n, [pos.x, pos.y, pos.z], size])
	func announce(text: String, _big := false) -> void:
		Rec.LOG.append(["say", text])
	func spawn(kind: String, at, data: Dictionary):
		var e := FakeE.new()
		e.eid = next_eid
		next_eid += 1
		var xf: Transform3D = at if at is Transform3D else Transform3D(Basis(), at)
		e.global_transform = xf
		e.data = data
		entities[e.eid] = e
		Rec.LOG.append(["spawn", kind, str(data.get("toy", data.get("kind", ""))), e.eid, [xf.origin.x, xf.origin.y, xf.origin.z], Rec.rot_deg(xf.basis)])
		return e
	func despawn(id: int) -> void:
		entities.erase(id)
		Rec.LOG.append(["despawn", id])


class FakeNet:
	var players := {}
	var host := ""
	func host_name() -> String:
		return host


class FakeMode:
	var game: FakeGame
	var names := {}
	func pname_of(pid: int) -> String:
		return names.get(pid, "someone")
	func players() -> Array:
		var o: Array = []
		for p in game.players_by_peer.values():
			o.append(p)
		return o


var game: FakeGame = FakeGame.new()
var mode: FakeMode = FakeMode.new()
var Net: FakeNet = FakeNet.new()
var _now := 0.0


func note(pid: int, text: String, big := true) -> void:
	Rec.LOG.append(["note", pid, text, big])


func sfx(ev: String, pos: Vector3, size := 1.0, pitch := 1.0) -> void:
	Rec.LOG.append(["sfx", ev, [pos.x, pos.y, pos.z], size, pitch])


func bcast(method: String, args: Array) -> void:
	Rec.LOG.append(["bcast", method] + Rec.j(args))


func to_peer(pid: int, method: String, args: Array) -> void:
	Rec.LOG.append(["to", pid, method] + Rec.j(args))


func drop_all(e) -> void:
	Rec.LOG.append(["drop", e.eid])


func put(e, xf: Transform3D) -> void:
	Rec.LOG.append(["put", e.eid, [xf.origin.x, xf.origin.y, xf.origin.z], Rec.rot_deg(xf.basis)])
	_put_real(e, xf)
"""

var C = null   # courts
var T = null   # throws
var Y = null   # toys
var L = null   # lobby hud / prompt


static func _indent(s: String) -> String:
	return "\t" + s.replace("\n", "\n\t")


func _build() -> bool:
	var c = Cut.new()
	var yard := "class Yard:\n" + _indent(c.cut(YARD, {"consts": YARD_CONSTS}))
	var part := c.cut(PART, {"funcs": ["held", "toy_of", "alive", "put", "held_by"], "rename": {"put": "_put_real"}})
	var courts := c.cut(COURTS, {"consts": COURT_CONSTS, "vars": ["balls", "ball_home", "_shot", "_prev_y", "_held_by",
		"_ball_idle", "streak", "best", "makes", "swishes", "pins", "pin_spots", "bowl_ball", "bowl_state", "bowl_t",
		"bowl_roll", "bowler", "_knock_t", "bowl_log", "resets", "_board_t", "_hoop_text", "_lane_text"],
		"funcs": ["server_start", "_ball_data", "_spawn_pin", "_spawn_bowl_ball", "tick", "_tick_hoop", "_on_court", "_score",
			"_pin_down", "_tick_lane", "_count", "_reset_pins", "_ball_back", "prompt"]})
	var throws := c.cut(THROWS, {"consts": THROW_CONSTS, "vars": ["bags", "_homes", "_held_by", "_thrown", "_back", "_idle",
		"points", "holes", "on_board", "wins", "cans", "can_spots", "_can_t", "_all_down", "_last_by", "_last_t", "clears",
		"can_resets", "_sync_t", "_sent", "_me"],
		"funcs": ["server_start", "_spawn_can", "tick", "_home", "_tick_bags", "_on_board", "_landed", "_can_down", "_cans_down",
			"_tick_cans", "_reset_cans", "_sync", "prompt"]})
	var toys := c.cut(TOYS, {"consts": TOY_CONSTS, "vars": ["slots", "floats", "_fall", "_cd", "_rcd", "ammo", "_gust_t",
		"_painted", "_wash_t", "_rockets", "abandon_v", "rack_idle", "stats", "_me"],
		"funcs": ["_slot", "_spawn_slot", "_tick_slots", "_return", "balloons_of", "_tick_floats", "_attach", "let_go", "pop",
			"_detach", "_tick_refill", "_tick_wash", "_blast", "_blow", "_tick_tramp", "prompt"],
		"swaps": {"_tick_floats": [["Time.get_ticks_msec() * 0.001", "_now"]],
			"_blast": [["not (e is RigidBody3D)", "not e.rigid"]], "_blow": [["not (e is RigidBody3D)", "not e.rigid"]],
			"_tick_tramp": [["not (e is RigidBody3D)", "not e.rigid"]]}})
	var shims := SHIMS
	C = c.build("yard_games", ["extends RefCounted", shims, yard, part, courts])
	T = c.build("yard_games", ["extends RefCounted", shims, yard, part, throws])
	Y = c.build("yard_games", ["extends RefCounted", shims, yard, part, toys])
	# The lobby: hud + prompt_for and the vote names they use (vote_menu.gd's static helpers come in as plain statics).
	var lob := c.cut(LOBBY, {"consts": ["GAMES", "TOWER_TYPES", "PARKED", "WARDROBE"], "vars": ["votes", "countdown", "voted",
		"total", "window", "_leader_id", "_leader_random", "toys", "courts", "throws", "casino"],
		"funcs": ["hud", "in_wardrobe", "prompt_for", "_name_of", "all_games", "filter_of", "random_name", "entry_of"],
		"swaps": {"hud": [["VoteMenu.tally_text(", "tally_text("]]}})
	var vm := c.cut("res://scripts/ui/vote_menu.gd", {"funcs": ["tally_text", "voted_order", "nice_name", "_title_of"],
		"swaps": {"nice_name": [["Lobby.filter_of(", "filter_of("]], "_title_of": [["Lobby.all_games()", "all_games()"],
			["Lobby.random_name(", "random_name("]]}})
	var mode_src := c.cut("res://scripts/modes/mode.gd", {"funcs": ["pname_of", "players"]})
	var reg := """
class Registry:
	static var rows: Array = []
	static func game_rows() -> Array:
		return rows.duplicate(true)
"""
	var lob_shims := """
class FakeP:
	var peer_id := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var net_flags := 0
	var is_valid := true


class LNet:
	static var players := {}
	static var host := ""
	static func host_name() -> String:
		return host


class LGame:
	var players_by_peer := {}


var Net = LNet
var game: LGame = LGame.new()
"""
	L = c.build("yard_games", ["extends RefCounted", reg, lob_shims, lob, vm, mode_src])
	return C != null and T != null and Y != null and L != null


func _log() -> Array:
	var o: Array = C.Rec.LOG.duplicate(true)
	C.Rec.LOG.clear()
	return o


func run(w) -> void:
	if not _build():
		return
	w.write_case("consts", "scripts/lobby/toys.gd, courts.gd, throws.gd, yard.gd", [_consts()])
	w.write_case("hoop", "scripts/lobby/courts.gd:93-176", _hoop())
	w.write_case("lane", "scripts/lobby/courts.gd:180-292", _lane())
	w.write_case("throws", "scripts/lobby/throws.gd:75-205", _throws())
	w.write_case("slots", "scripts/lobby/toys.gd:106-213", _slots())
	w.write_case("floats", "scripts/lobby/toys.gd:216-338", _floats())
	w.write_case("gear", "scripts/lobby/toys.gd:447-579", _gear())
	w.write_case("hud", "scripts/modes/lobby.gd:993-1016, scripts/ui/vote_menu.gd:706-831", _hud())
	w.write_case("prompt", "scripts/modes/lobby.gd:941-966, toys.gd:611-628, courts.gd:300-307, throws.gd:225-231", _prompt())


func _consts() -> Dictionary:
	var out := {}
	var ym: Dictionary = C.Yard.get_script_constant_map()
	for k in YARD_CONSTS:
		var v = ym[k]
		out["yard." + k] = [v.x, v.y] if v is Vector2 else C.Rec.j(v)
	var cm: Dictionary = C.get_script_constant_map()
	for k in COURT_CONSTS:
		out["courts." + k] = cm[k]
	var tm: Dictionary = T.get_script_constant_map()
	for k in THROW_CONSTS:
		out["throws." + k] = tm[k]
	var om: Dictionary = Y.get_script_constant_map()
	for k in TOY_CONSTS:
		out["toys." + k] = C.Rec.j(om[k])
	return {"id": "consts", "in": {}, "out": out}


# ------------------------------------------------------------------ shared scripted world

## A world for one item: players with names; bodies keep their FakeE state between frames.
func _world(S, g: RandomNumberGenerator, n_players: int):
	var s = S.new()
	s.mode.game = s.game
	for i in n_players:
		var pid := i + 1
		var p = S.FakeE.new()
		p.peer_id = pid
		p.pname = ["Ann", "Bob", "Zoë", "日本", "Dee"][i]
		p.eid = 900 + pid
		p.set_meta("is_player", true)
		s.game.players_by_peer[pid] = p
		s.mode.names[pid] = p.pname
	S.Rec.LOG.clear()
	return s


static func _bstate(e) -> Array:
	var up: Vector3 = e.global_basis.y
	return [e.eid, [e.global_position.x, e.global_position.y, e.global_position.z], [up.x, up.y, up.z],
		[e.linear_velocity.x, e.linear_velocity.y, e.linear_velocity.z], int(e.get_meta("grabbers", 0)),
		int(e.get_meta("last_toucher", 0)), e.freeze]


static func _st(e, ext: bool) -> Array:
	var a := _bstate(e)
	if ext:
		a += [e.crew_n, e.has_meta("float_pid"), e.has_meta("let_go")]
	return a


## The director's changes since the last tick: a body's full state when it differs from what the tick left
## (puts, spawns and freezes are the C# side's own doing), [eid] when it is gone.
static func _delta(s, ids: Array, cache: Dictionary, ext := false) -> Array:
	var o: Array = []
	for id in ids:
		var e = s.game.entities.get(id)
		if e == null:
			if cache.has(id):
				cache.erase(id)
				o.append([id])
			continue
		var st := _st(e, ext)
		if cache.get(id) != st:
			o.append(st)
	return o


static func _settle(s, ids: Array, cache: Dictionary, ext := false) -> void:
	for id in ids:
		var e = s.game.entities.get(id)
		if e != null:
			cache[id] = _st(e, ext)


static func _bodies(s, ids: Array) -> Array:
	var o: Array = []
	for id in ids:
		var e = s.game.entities.get(id)
		if e != null:
			o.append(_bstate(e))
	return o


static func _put_ids(log: Array) -> Dictionary:
	var o := {}
	for c in log:
		if c[0] in ["put", "drop"]:
			o[c[1]] = true
	return o


static func _tilt(g: RandomNumberGenerator) -> Basis:
	return Basis(Vector3(g.randf_range(-1, 1), 0, g.randf_range(-1, 1)).normalized(), g.randf_range(0.8, 2.6))


# ------------------------------------------------------------------ hoop

func _hoop() -> Array:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 6161
	for k in 30:
		var s = _world(C, g, g.randi_range(1, 4))
		s.server_start()
		var start := _log()
		var pre_streak: Array = []
		for pid in s.mode.names:
			if g.randf() < 0.6:
				s.streak[pid] = g.randi_range(0, 4)
				pre_streak.append([pid, s.streak[pid]])
		var frames: Array = []
		var dir := {}   # eid -> {m: mode, t, by}
		var cache := {}
		_settle(s, s.balls, cache)
		for f in 600:
			# The director moves the balls (scripted: hold, shot arc, bounce, roll, rest), sometimes kills one.
			for id in s.balls:
				var e = s.game.entities.get(id)
				if e == null:
					continue
				var d: Dictionary = dir.get(id, {"m": "rest", "t": 0})
				d.t += 1
				match d.m:
					"rest":
						e.linear_velocity = Vector3.ZERO
						if g.randf() < 0.03:
							d.m = "hold"
							d.t = 0
							d.n = g.randi_range(8, 40)
							var by := g.randi_range(0, s.game.players_by_peer.size() + 1)
							e.set_meta("last_toucher", by)
							e.set_meta("grabbers", 1)
							var off := g.randf() < 0.15
							e.global_position = Vector3(Yard_COURT.x + g.randf_range(-6, 6) + (9.0 if off else 0.0), 1.3, Yard_COURT.z + g.randf_range(-2, 6))
						elif g.randf() < 0.004:
							s.game.entities.erase(id)
							continue
						elif g.randf() < 0.01:
							e.global_position = Vector3(e.global_position.x + 12.0, 0.19, e.global_position.z)   # kicked off the court
						elif g.randf() < 0.003:
							e.global_position.y = -6.0
					"hold":
						e.linear_velocity = Vector3.ZERO
						if d.t >= d.n:
							e.set_meta("grabbers", 0)
							d.m = "fly"
							d.t = 0
							var r: float = [0.0, 0.05, 0.12, 0.2, 0.3, 0.45, 0.8, 1.5][g.randi_range(0, 7)]
							var a := g.randf_range(0, TAU)
							var tgt := Yard_HOOP + Vector3(cos(a) * r, -0.02, sin(a) * r)
							var tt := g.randf_range(0.7, 1.3)
							var p0: Vector3 = e.global_position
							e.linear_velocity = Vector3((tgt.x - p0.x) / tt, (tgt.y - p0.y + 0.5 * 9.8 * tt * tt) / tt, (tgt.z - p0.z) / tt)
					"fly":
						e.linear_velocity.y -= 9.8 * DT
						e.global_position += e.linear_velocity * DT
						if e.global_position.y < 0.19:
							e.global_position.y = 0.19
							e.linear_velocity = Vector3(e.linear_velocity.x * 0.5, 0, e.linear_velocity.z * 0.5)
							d.m = "roll"
							d.t = 0
					"roll":
						e.linear_velocity *= 0.95
						e.global_position += e.linear_velocity * DT
						if e.linear_velocity.length() < 0.05:
							d.m = "rest"
				dir[id] = d
			var inp := _delta(s, s.balls, cache)
			s.tick(DT)
			var log := _log()
			for id in _put_ids(log):
				dir.erase(id)
				var e = s.game.entities.get(id)
				if e != null:
					e.set_meta("grabbers", 0)
			_settle(s, s.balls, cache)
			frames.append({"b": inp, "log": log, "st": {"streak": C.Rec.j(s.streak), "best": s.best, "makes": s.makes,
				"swishes": s.swishes, "shot": s._shot.keys(), "balls": s.balls.duplicate()}})
		items.append({"id": "hoop_%d" % k, "in": {"players": s.mode.names.keys(), "names": s.mode.names.values(), "streak": pre_streak,
			"frames": _ins(frames)}, "out": {"start": start, "frames": _outs(frames)}})
	return items


var Yard_COURT := Vector3(23, 0, -13)
var Yard_HOOP := Vector3(23, 2.9, -18.4)


static func _ins(frames: Array) -> Array:
	var o: Array = []
	for fr in frames:
		o.append(fr.b)
	return o


## Only the frames that called something, plus every 60th: {"f": frame, "log": [...], "st": {...}}.
static func _outs(frames: Array) -> Array:
	var o: Array = []
	for i in frames.size():
		if not frames[i].log.is_empty() or i % 60 == 59:
			o.append({"f": i, "log": frames[i].log, "st": frames[i].st})
	return o


# ------------------------------------------------------------------ bowling

func _lane() -> Array:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 7272
	for k in 30:
		var s = _world(C, g, g.randi_range(1, 4))
		s.server_start()
		var start := _log()
		var frames: Array = []
		var bm := {"m": "rest", "t": 0}
		var hit := false
		var cache := {}
		_settle(s, [s.bowl_ball] + s.pins, cache)
		for f in 900:
			var ball = s.game.entities.get(s.bowl_ball)
			if ball != null:
				bm.t += 1
				match bm.m:
					"rest":
						ball.linear_velocity = Vector3.ZERO
						if g.randf() < 0.02:
							bm = {"m": "hold", "t": 0, "n": g.randi_range(10, 50)}
							ball.set_meta("grabbers", 1)
							ball.set_meta("last_toucher", g.randi_range(0, s.game.players_by_peer.size()))
							ball.global_position = Vector3(28.0 + g.randf_range(-0.6, 0.6), 0.6, 20.0 - g.randf_range(-1.0, 0.5))
						elif g.randf() < 0.003:
							ball.global_position = Vector3(25.0, 0.22, 18.0)   # dropped off the approach
						elif g.randf() < 0.002:
							s.game.entities.erase(s.bowl_ball)
					"hold":
						ball.linear_velocity = Vector3.ZERO
						if bm.t >= bm.n:
							ball.set_meta("grabbers", 0)
							bm = {"m": "roll", "t": 0}
							hit = false
							var slow := g.randf() < 0.15
							ball.linear_velocity = Vector3(g.randf_range(-0.4, 0.4), 0, -(g.randf_range(0.6, 1.2) if slow else g.randf_range(3.0, 9.0)))
							ball.global_position.y = 0.28
					"roll":
						ball.global_position += ball.linear_velocity * DT
						if ball.linear_velocity.length() < 1.5:
							ball.linear_velocity *= 0.97
						if not hit and ball.global_position.z < 8.2 + 0.4:
							hit = true
							var n := g.randi_range(0, 6)
							for i in s.pins.size():
								var e = s.game.entities.get(s.pins[i])
								if e == null or e.freeze:
									continue
								if g.randi_range(0, 5) < n:
									if g.randf() < 0.5:
										e.global_basis = _tilt(g)
									else:
										e.global_position += Vector3(g.randf_range(-0.6, 0.6), 0, g.randf_range(-0.6, 0.6))
						if ball.global_position.z < 5.3:
							ball.global_position.z = 5.3
							ball.linear_velocity = Vector3.ZERO
						if g.randf() < 0.002:
							ball.set_meta("grabbers", 1)   # someone grabs it mid-roll
			# a walker knocks pins over now and then
			if g.randf() < 0.004:
				for i in s.pins.size():
					var e = s.game.entities.get(s.pins[i])
					if e != null and not e.freeze and g.randf() < 0.4:
						e.global_basis = _tilt(g)
			if g.randf() < 0.001 and s.pins.size() > 0:
				s.game.entities.erase(s.pins[g.randi_range(0, s.pins.size() - 1)])
			var inp := _delta(s, [s.bowl_ball] + s.pins, cache)
			s.tick(DT)
			var log := _log()
			if _put_ids(log).has(s.bowl_ball) or s.game.entities.get(s.bowl_ball) == null or ball != s.game.entities.get(s.bowl_ball):
				bm = {"m": "rest", "t": 0}
				var b2 = s.game.entities.get(s.bowl_ball)
				if b2 != null:
					b2.set_meta("grabbers", 0)
			_settle(s, [s.bowl_ball] + s.pins, cache)
			frames.append({"b": inp, "log": log, "st": {"state": s.bowl_state, "t": s.bowl_t, "roll": s.bowl_roll,
				"bowler": s.bowler, "knock": s._knock_t, "resets": s.resets, "bowl_log": s.bowl_log.duplicate(true),
				"pins": s.pins.duplicate(), "ball": s.bowl_ball}})
		items.append({"id": "lane_%d" % k, "in": {"players": s.mode.names.keys(), "names": s.mode.names.values(),
			"frames": _ins(frames)}, "out": {"start": start, "frames": _outs(frames)}})
	return items


# ------------------------------------------------------------------ cornhole + tin cans

func _throws() -> Array:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 8383
	for k in 20:
		var s = _world(T, g, g.randi_range(1, 4))
		s.server_start()
		var pre_pts: Array = []
		for pid in s.mode.names:
			if g.randf() < 0.7:
				s.points[pid] = g.randi_range(0, 20)
				pre_pts.append([pid, s.points[pid]])
		var start: Array = T.Rec.LOG.duplicate(true)
		T.Rec.LOG.clear()
		var frames: Array = []
		var dir := {}
		var cache := {}
		_settle(s, s.bags + s.cans, cache)
		for f in 900:
			for id in s.bags:
				var e = s.game.entities.get(id)
				if e == null:
					continue
				var d: Dictionary = dir.get(id, {"m": "rest", "t": 0})
				d.t += 1
				match d.m:
					"rest":
						e.linear_velocity = Vector3.ZERO
						if g.randf() < 0.025:
							d = {"m": "hold", "t": 0, "n": g.randi_range(6, 30)}
							e.set_meta("grabbers", 1)
							e.set_meta("last_toucher", g.randi_range(0, s.game.players_by_peer.size() + 1))
							e.global_position = Vector3(-23.5 + g.randf_range(-5, 5), 1.2, -6.0 + g.randf_range(0.3, 1.5))
						elif g.randf() < 0.002:
							e.global_position = Vector3(-10.0, 0.1, 5.0)   # carried off and dropped
						elif g.randf() < 0.001:
							e.global_position.y = -4.0
					"hold":
						e.linear_velocity = Vector3.ZERO
						if d.t >= d.n:
							e.set_meta("grabbers", 0)
							var pick := g.randi_range(0, 4)
							var tgt: Vector3
							var land_y := 0.06
							match pick:
								0:
									tgt = Vector3(-27.0 + g.randf_range(-0.15, 0.15), 0.0, -13.6 + g.randf_range(-0.15, 0.15))
									land_y = 0.05
								1, 2:
									tgt = Vector3(-27.0 + g.randf_range(-0.6, 0.6), 0.0, -13.0 + g.randf_range(-1.05, 1.05))
									land_y = 0.36
								3:
									tgt = Vector3(-20.0 + g.randf_range(-1.2, 1.2), 0.0, -13.0)
									land_y = 1.1
								_:
									tgt = Vector3(g.randf_range(-31, -16), 0.0, g.randf_range(-19, -7))
							d = {"m": "fly", "t": 0, "tgt": tgt, "y": land_y, "n": g.randi_range(40, 70), "p0": e.global_position}
					"fly":
						var a: float = minf(1.0, float(d.t) / d.n)
						var p0: Vector3 = d.p0
						var tg: Vector3 = d.tgt
						var pos := p0.lerp(Vector3(tg.x, d.y, tg.z), a)
						pos.y += sin(a * PI) * 2.0
						e.linear_velocity = (pos - e.global_position) / DT
						e.global_position = pos
						if a >= 1.0:
							e.linear_velocity = Vector3.ZERO
							d.m = "rest"
							if absf(tg.x + 20.0) < 1.6 and absf(tg.z + 13.0) < 0.5:   # through the cans
								for ci in s.cans.size():
									var c = s.game.entities.get(s.cans[ci])
									if c != null and g.randf() < 0.6:
										c.global_basis = _tilt(g)
				dir[id] = d
			if g.randf() < 0.002:
				for ci in s.cans.size():
					var c = s.game.entities.get(s.cans[ci])
					if c != null and g.randf() < 0.7:
						c.global_position += Vector3(g.randf_range(-0.5, 0.5), -0.3, 0.4)
			if g.randf() < 0.0008 and s.cans.size() > 0:
				s.game.entities.erase(s.cans[g.randi_range(0, s.cans.size() - 1)])
			var inp := _delta(s, s.bags + s.cans, cache)
			s.tick(DT)
			var log: Array = T.Rec.LOG.duplicate(true)
			T.Rec.LOG.clear()
			for id in _put_ids(log):
				dir.erase(id)
				var e = s.game.entities.get(id)
				if e != null:
					e.set_meta("grabbers", 0)
			_settle(s, s.bags + s.cans, cache)
			frames.append({"b": inp, "log": log, "st": {"points": T.Rec.j(s.points), "holes": s.holes, "on_board": s.on_board,
				"wins": s.wins, "clears": s.clears, "can_resets": s.can_resets, "all_down": s._all_down, "can_t": s._can_t,
				"last_by": s._last_by, "last_t": s._last_t, "thrown": s._thrown.keys(), "back": s._back.keys(), "cans": s.cans.duplicate()}})
		items.append({"id": "throws_%d" % k, "in": {"players": s.mode.names.keys(), "names": s.mode.names.values(), "points": pre_pts,
			"frames": _ins(frames)}, "out": {"start": start, "frames": _outs(frames)}})
	return items


# ------------------------------------------------------------------ toys: slots

## The slot list of toys.gd server_start (data trimmed to what the rules read: kind / toy).
func _make_slots(s) -> void:
	for i in 4:
		s._slot("veh", {"kind": "kart"}, Vector3([-29.0, -27.0, -25.0, -23.0][i], 0.6, 24.6), 0.0)
	s._slot("veh", {"kind": "cart"}, Vector3(-21.0, 0.7, 24.6), 0.0)
	s._slot("veh", {"kind": "tub"}, Vector3(-11.5, 0.8, 23.0), 0.0)
	var top := Vector3(8, 0, -4) + Vector3(0, 0.85 + 0.05, 0.15)
	for i in 2:
		s._slot("toy", {"toy": "paintgun"}, top + Vector3(-2.9 + i * 0.9, 0.1, 0), 0.0)
	s._slot("toy", {"toy": "rpg"}, top + Vector3(-0.8, 0.12, 0), 90.0)
	s._slot("toy", {"toy": "frisbee"}, top + Vector3(2.0, 0.04, 0), 0.0)
	for i in 2:
		s._slot("toy", {"toy": "balloon"}, Vector3(12.8, 0, -3.8) + Vector3(-0.5 + i * 1.0, 2.1, -0.25), 0.0)


func _slots() -> Array:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 9494
	for k in 12:
		var s = _world(Y, g, 2)
		if k % 3 == 1:
			s.abandon_v = 6.0   # (labs shorten these)
			s.rack_idle = 4.0
		_make_slots(s)
		for i in s.slots.size():
			s._spawn_slot(i)
		var start: Array = Y.Rec.LOG.duplicate(true)
		Y.Rec.LOG.clear()
		var frames: Array = []
		var cache := {}
		_settle(s, _slot_ids(s), cache, true)
		for f in 1200:
			for sl in s.slots:
				var e = s.game.entities.get(sl.id)
				if e == null:
					continue
				var r := g.randf()
				if r < 0.004:
					e.global_position += Vector3(g.randf_range(-6, 6), 0, g.randf_range(-6, 6))
				elif r < 0.006:
					e.global_basis = Basis(Vector3.RIGHT, PI) if g.randf() < 0.6 else Basis()
				elif r < 0.008:
					e.crew_n = 1 - e.crew_n
				elif r < 0.011:
					e.set_meta("grabbers", 1 - int(e.get_meta("grabbers", 0)))
				elif r < 0.012:
					if e.has_meta("float_pid"):
						e.remove_meta("float_pid")
					else:
						e.set_meta("float_pid", 1)
				elif r < 0.013:
					if e.has_meta("let_go"):
						e.remove_meta("let_go")
					else:
						e.set_meta("let_go", true)
				elif r < 0.0135:
					s.game.entities.erase(sl.id)
				elif r < 0.014:
					e.global_position.y = -4.0
				elif r < 0.016:
					e.global_position = sl.home.origin + Vector3(g.randf_range(-1.0, 1.0), 0, g.randf_range(-1.0, 1.0))
			var inp := _delta(s, _slot_ids(s), cache, true)
			var dt: float = DT if f % 7 != 3 else DT * 2.0
			s._tick_slots(dt)
			var log: Array = Y.Rec.LOG.duplicate(true)
			Y.Rec.LOG.clear()
			var st: Array = []
			for sl in s.slots:
				st.append([sl.id, sl.idle, sl.flip, sl.wait])
			_settle(s, _slot_ids(s), cache, true)
			frames.append({"b": [dt, inp], "log": log, "st": {"slots": st, "returns": s.stats.returns}})
		items.append({"id": "slots_%d" % k, "in": {"abandon": s.abandon_v, "rack_idle": s.rack_idle, "frames": _ins(frames)},
			"out": {"start": start, "frames": _outs(frames)}})
	return items


static func _slot_ids(s) -> Array:
	var o: Array = []
	for sl in s.slots:
		o.append(sl.id)
	return o


# ------------------------------------------------------------------ toys: balloons

func _floats() -> Array:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 1515
	for k in 12:
		var s = _world(Y, g, 3)
		_make_slots(s)
		for i in s.slots.size():
			s._spawn_slot(i)
		# four more balloons
		for i in 4:
			s._slot("toy", {"toy": "balloon"}, Vector3(12.8, 2.1, -3.8), 0.0)
			s._spawn_slot(s.slots.size() - 1)
		Y.Rec.LOG.clear()
		var balloons: Array = []
		for sl in s.slots:
			if sl.data.get("toy", "") == "balloon":
				balloons.append(sl.id)
		var frames: Array = []
		var sd := 1000 + k * 37
		seed(sd)
		for f in 400:
			var acts: Array = []
			for p in s.game.players_by_peer.values():
				# the director: a player body that moves with the force it was given last frame (no engine)
				p.global_position.y = maxf(1.0, p.global_position.y + p.linear_velocity.y * DT)
				p.on_ground = p.global_position.y <= 1.0
				if p.on_ground and p.linear_velocity.y < 0.0:
					p.linear_velocity.y = 0.0
				var r := g.randf()
				if r < 0.02:
					var free: Array = []
					for b in balloons:
						var e = s.game.entities.get(b)
						if e != null and not e.has_meta("float_pid"):
							free.append(e)
					if not free.is_empty():
						p.grab_target = free[g.randi_range(0, free.size() - 1)]
				elif r < 0.03:
					p.vehicle = null if p.vehicle != null else 1
				elif r < 0.035:
					p.linear_velocity.y = g.randf_range(-8.0, 4.0)
				elif r < 0.045 and s.balloons_of(p.peer_id) > 0:
					acts.append(["let_go", p.peer_id])
					s.let_go(p)
				elif r < 0.05 and s.balloons_of(p.peer_id) > 0:
					var by := g.randi_range(0, 3)
					acts.append(["pop", p.peer_id, by])
					s.pop(p, by)
				elif r < 0.052:
					p.global_position.y = g.randf_range(6.5, 9.0)
			if g.randf() < 0.004 and not balloons.is_empty():
				var gone: int = balloons[g.randi_range(0, balloons.size() - 1)]
				if s.game.entities.has(gone):
					acts.append(["gone", gone])
				s.game.entities.erase(gone)
			var inp: Array = []
			for p in s.game.players_by_peer.values():
				inp.append([p.peer_id, [p.global_position.x, p.global_position.y, p.global_position.z],
					[p.linear_velocity.x, p.linear_velocity.y, p.linear_velocity.z], p.vehicle != null, p.on_ground,
					p.grab_target.eid if p.grab_target != null else 0])
			var alive_b: Array = []
			for b in balloons:
				if s.game.entities.has(b):
					alive_b.append(b)
			var pre: Array = Y.Rec.LOG.duplicate(true)   # (let_go / pop calls of the director)
			Y.Rec.LOG.clear()
			s._tick_floats(DT)
			var log: Array = Y.Rec.LOG.duplicate(true)
			Y.Rec.LOG.clear()
			# apply the forces to the director's bodies (mass 1: dv = F * dt - g * dt)
			for c in log:
				if c[0] == "force":
					var p = s.game.players_by_peer.get(c[1] - 900)
					if p != null:
						p.linear_velocity.y += (c[2][1] - 9.8) * DT
			var fl: Array = []
			for pid in s.floats:
				fl.append([pid, s.floats[pid].duplicate()])
			var py: Array = []
			for p in s.game.players_by_peer.values():
				py.append([p.global_position.y, p.linear_velocity.y, p.grab_lock])
			frames.append({"b": [acts, pre, inp, alive_b], "log": log, "st": {"floats": fl, "fall": s._fall.keys(), "players": py,
				"stats": [s.stats.pops, s.stats.let_go]}})
		items.append({"id": "floats_%d" % k, "in": {"balloons": balloons, "frames": _ins(frames)}, "out": {"frames": _outs(frames), "next_randi": randi()}})
		items[items.size() - 1]["in"]["seed"] = sd
	return items


# ------------------------------------------------------------------ toys: one-call gear rules

func _gear() -> Array:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 2626
	for k in 300:
		var s = _world(Y, g, 3)
		var kind: String = ["refill", "wash", "blast", "blow", "tramp"][k % 5]
		# a few bodies around the yard spots
		var bodies: Array = []
		var centre: Vector3 = {"refill": Vector3(6, 1, -4), "wash": Vector3(-11, 0.8, -1), "blast": Vector3(0, 1, 0),
			"blow": Vector3(0, 1, 0), "tramp": Vector3(10, 1, 9)}[kind]
		for p in s.game.players_by_peer.values():
			p.global_position = centre + Vector3(g.randf_range(-4, 4), g.randf_range(-0.6, 2.5), g.randf_range(-4, 4))
			if g.randf() < 0.2:
				p.global_position = centre + Vector3(g.randf_range(-0.05, 0.05), g.randf_range(-0.2, 0.2), g.randf_range(-0.05, 0.05))
			p.linear_velocity = Vector3(0, g.randf_range(-4, 3), 0)
			p.mass = 80.0
			p.rigid = true
			s.game.entities[p.eid] = p
		for i in g.randi_range(0, 8):
			var e = s.game.spawn("prop", centre + Vector3(g.randf_range(-7, 7), g.randf_range(-0.5, 3.5), g.randf_range(-7, 7)), {"toy": ["", "rocket", "pin", "balloon"][g.randi_range(0, 3)]})
			e.mass = g.randf_range(0.2, 40.0)
			e.linear_velocity = Vector3(0, g.randf_range(-3, 3), 0)
			e.freeze = g.randf() < 0.15
			e.rigid = g.randf() < 0.9
			if g.randf() < 0.15:
				e.set_meta("is_vehicle", true)
			bodies.append(e)
		Y.Rec.LOG.clear()
		var sd := g.randi_range(0, 99999)
		seed(sd)
		var inp := {"kind": kind, "seed": sd}
		match kind:
			"refill":
				_make_slots(s)
				for i in s.slots.size():
					s._spawn_slot(i)
				for i in s.slots.size():
					if s.slots[i].data.get("toy", "") == "paintgun":
						var e = s.game.entities.get(s.slots[i].id)
						e.global_position = s.slots[i].home.origin + Vector3(g.randf_range(-3.5, 3.5), 0, g.randf_range(-1, 1))
						s.ammo[i] = [0.0, 3.5, 24.9, 25.0, 12.0][g.randi_range(0, 4)]
				Y.Rec.LOG.clear()
				var am: Array = []
				var pos: Array = []
				for i in s.ammo:
					am.append([i, s.ammo[i]])
					pos.append(C.Rec.j(s.game.entities.get(s.slots[i].id).global_position))
				inp["ammo"] = am
				inp["pos"] = pos
				var dt := g.randf_range(0.005, 0.5)
				inp["dt"] = dt
				inp["ents"] = _ents(s)
				Y.Rec.LOG.clear()
				s._tick_refill(dt)
				var out: Array = []
				for i in s.ammo:
					out.append([i, s.ammo[i]])
				items.append({"id": "gear_%d_%s" % [k, kind], "in": inp, "out": {"ammo": out, "log": Y.Rec.LOG.duplicate(true)}})
			"wash":
				var painted: Array = []
				for p in s.game.players_by_peer.values():
					if g.randf() < 0.7:
						s._painted[p.eid] = true
						painted.append(p.eid)
				s._wash_t = [0.0, 0.5, 0.99, 1.2][g.randi_range(0, 3)]
				inp["painted"] = painted
				inp["wash_t"] = s._wash_t
				var dt := g.randf_range(0.0, 0.3)
				inp["dt"] = dt
				inp["ents"] = _ents(s)
				Y.Rec.LOG.clear()
				s._tick_wash(dt)
				items.append({"id": "gear_%d_%s" % [k, kind], "in": inp, "out": {"painted": s._painted.keys(), "wash_t": s._wash_t,
					"log": Y.Rec.LOG.duplicate(true)}})
			"blast":
				for p in s.game.players_by_peer.values():
					if g.randf() < 0.4:
						s.floats[p.peer_id] = []
						for b in g.randi_range(1, 3):
							var be = s.game.spawn("prop", p.global_position + Vector3(0, 2, 0), {"toy": "balloon"})
							be.rigid = false
							s.floats[p.peer_id].append(be.eid)
				Y.Rec.LOG.clear()
				var fl: Array = []
				for pid in s.floats:
					fl.append([pid, s.floats[pid].duplicate()])
				inp["floats"] = fl
				var by := g.randi_range(0, 4)
				var at := centre + Vector3(g.randf_range(-2, 2), g.randf_range(-0.5, 1.5), g.randf_range(-2, 2))
				inp["by"] = by
				inp["at"] = C.Rec.j(at)
				inp["ents"] = _ents(s)
				Y.Rec.LOG.clear()
				s._blast(at, by)
				var av: Array = []
				for e in s.game.entities.values():
					av.append([e.eid, C.Rec.j(e.angular_velocity)])
				items.append({"id": "gear_%d_%s" % [k, kind], "in": inp, "out": {"log": Y.Rec.LOG.duplicate(true), "ang": av,
					"blasts": s.stats.blasts, "next_randi": randi()}})
			"blow":
				var p = s.game.players_by_peer[1]
				var t = s.game.spawn("prop", p.global_position + Vector3(0, 0.2, -0.5), {"toy": "blower"})
				Y.Rec.LOG.clear()
				var a := g.randf_range(0, TAU)
				p.set("aim_flat", Vector3(cos(a), 0, sin(a)))
				inp["aim"] = C.Rec.j(Vector3(cos(a), 0, sin(a)))
				inp["tool"] = C.Rec.j(t.global_position)
				inp["tool_eid"] = t.eid
				s._gust_t[1] = [0.0, 0.05, 0.2][g.randi_range(0, 2)]
				inp["gust_t"] = s._gust_t[1]
				var dt := g.randf_range(0.01, 0.1)
				inp["dt"] = dt
				inp["ents"] = _ents(s)
				Y.Rec.LOG.clear()
				s._blow(p, t, dt)
				items.append({"id": "gear_%d_%s" % [k, kind], "in": inp, "out": {"log": Y.Rec.LOG.duplicate(true), "gust_t": s._gust_t[1]}})
			"tramp":
				inp["ents"] = _ents(s)
				Y.Rec.LOG.clear()
				s._tick_tramp()
				var vs: Array = []
				for e in s.game.entities.values():
					vs.append([e.eid, C.Rec.j(e.linear_velocity)])
				items.append({"id": "gear_%d_%s" % [k, kind], "in": inp, "out": {"log": Y.Rec.LOG.duplicate(true), "vel": vs}})
	return items


static func _ents(s) -> Array:
	var ents: Array = []
	for e in s.game.entities.values():
		ents.append(_bstate(e) + [e.mass, e.rigid, e.has_meta("is_player"), e.has_meta("is_vehicle"), str(e.data.get("toy", "")), e.peer_id])
	return ents


# ------------------------------------------------------------------ the lobby's HUD rows and prompt line

func _hud() -> Array:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 3737
	L.Registry.rows = [["sprinkler_jump", "SPRINKLER JUMP", "Free-for-all"], ["prop_hunt", "JUST A LAMP", "1 vs All"],
		["deadline", "DEADLINE", "Co-op"], ["fuse_box", "FUSE BOX", "Free-for-all"]]
	var ids := ["elevator", "fire", "bridge", "tug", "siege", "kart", "paintball", "lunch", "towers:ltw", "towers:tltw",
		"sprinkler_jump", "prop_hunt", "deadline", "fuse_box", "random", "random:Teams", "random:quick", "random:Free-for-all",
		"random:1 vs All", "random:Co-op"]
	var nm := ["Ann", "Bob", "Zoë", "日本", "Dee", "eve", "Fox", "", "Gus", "Hal", "Ivy", "Jo"]
	for k in 300:
		var m = L.new()
		m.game = L.LGame.new()
		L.LNet.players = {}
		var n := g.randi_range(0, 12)
		for i in n:
			var pid := i + 1
			if g.randf() < 0.9:
				L.LNet.players[pid] = {"name": nm[i], "host": pid == 1 and g.randf() < 0.8}
			var p = L.FakeP.new()
			p.peer_id = pid
			p.pname = "Bot%d" % pid
			m.game.players_by_peer[pid] = p
		L.LNet.host = ""
		for pid in L.LNet.players:
			if L.LNet.players[pid].get("host", false):
				L.LNet.host = L.LNet.players[pid].name
		var votes: Array = []
		for pid in range(1, n + 1):
			if g.randf() < 0.6:
				var id: String = ids[g.randi_range(0, ids.size() - 1)] if g.randf() < 0.8 else ids[g.randi_range(0, 3)]
				m.votes[pid] = id
				votes.append([pid, id])
		m.voted = m.votes.size()
		m.total = n
		m.window = [-1.0, 0.0, 0.2, 7.5, 19.99, 20.0][g.randi_range(0, 5)]
		m.countdown = [-1.0, 0.0, 0.01, 2.5, 4.99, 5.0][g.randi_range(0, 5)]
		m._leader_id = "" if g.randf() < 0.2 else ids[g.randi_range(0, ids.size() - 1)]
		m._leader_random = g.randf() < 0.3
		var roster: Array = []
		for pid in L.LNet.players:
			roster.append([pid, L.LNet.players[pid].name, L.LNet.players[pid].get("host", false)])
		items.append({"id": "hud_%d" % k, "in": {"roster": roster, "bodies": m.game.players_by_peer.keys(), "votes": votes,
			"voted": m.voted, "total": m.total, "window": m.window, "countdown": m.countdown, "leader": m._leader_id,
			"leader_random": m._leader_random}, "out": m.hud()})
	return [{"id": "rows", "in": {}, "out": L.Registry.rows}] + items


func _prompt() -> Array:
	var items: Array = []
	var g := RandomNumberGenerator.new()
	g.seed = 4848
	var m = L.new()
	var cs = C.new()
	var ts = T.new()
	var ys = Y.new()
	m.toys = ys
	m.courts = cs
	m.throws = ts
	for s in [cs, ts, ys]:
		s.mode.game = s.game
	var toys := ["", "paintgun", "rpg", "blower", "frisbee", "basketball", "bowling", "beanbag", "pin", "balloon"]
	for k in 400:
		var toy: String = toys[g.randi_range(0, toys.size() - 1)]
		var held := toy != "" and g.randf() < 0.9
		var flags := 0
		for s in [cs, ts, ys]:
			s.game.entities.clear()
		if held:
			var e = C.FakeE.new()
			e.eid = 55
			e.data = {"toy": toy}
			for s in [cs, ts, ys]:
				s.game.entities[55] = e
			flags = 1 | (55 << 8)
		elif toy != "":
			flags = 55 << 8   # (the held bit is off)
		var p = L.FakeP.new()
		p.peer_id = 1
		p.net_flags = flags
		p.global_position = [Vector3(-5.5, 1.0, 3.5), Vector3(-3.0, 1.0, 4.9), Vector3(-8.1, 0.2, 2.0), Vector3(-24.0, 1.0, -8.0),
			Vector3(-23.4, 1.0, -8.0), Vector3(0, 1, 4), Vector3(-5.5, 2.6, 3.5)][g.randi_range(0, 6)] + Vector3(g.randf_range(-0.2, 0.2), 0, g.randf_range(-0.2, 0.2))
		var me_t := {}
		if g.randf() < 0.7:
			me_t["pts"] = g.randi_range(0, 20)
		ts._me = me_t
		var me_y := {}
		if g.randf() < 0.7:
			me_y["bal"] = g.randi_range(0, 3)
		if g.randf() < 0.6:
			me_y["ammo"] = [0, 1, 13, 25][g.randi_range(0, 3)]
		if g.randf() < 0.5:
			me_y["rcd"] = [0.0, 0.1, 2.4][g.randi_range(0, 2)]
		ys._me = me_y
		items.append({"id": "prompt_%d" % k, "in": {"toy": toy, "flags": flags, "pos": C.Rec.j(p.global_position), "throws_me": me_t,
			"toys_me": me_y}, "out": {"line": m.prompt_for(p), "wardrobe": m.in_wardrobe(p), "toys": ys.prompt(p),
			"courts": cs.prompt(p), "throws": ts.prompt(p)}})
	return items
