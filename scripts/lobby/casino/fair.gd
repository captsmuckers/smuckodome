extends Node
## FAIR PLAY (2026-12-03, the owner: "Nothing in the casino should be open to be messed with by others. I want
## them to actually be able to gamble fairly here. We'll find a way to add hijinks on the side like the bar or
## something."). Owned by the casino (casino.fair); docs/designs/casino.md "Fair play".
##
## Server:
##   GUARD   everyone playing a game (entered a place: buttons.gd `inside`, except Earl's drink rail, which is
##           the bar's hijinks) is out of everyone else's hands: player.gd meta "touch_only" = their own id, so
##           nobody can slap, shove, grab or carry them (someone already carrying them drops them), and
##           collision exceptions with every other player and loose casino prop near them, so nobody can
##           push them off their machine, body-block them, throw a person or a mug into them, or knock them
##           with a ragdoll. They walk away (or press {jump}) and they're touchable again.
##   DICE    the craps dice are touch_only -1 (nobody) and pass through every player and every other prop:
##           only Dale's throw, the felt and the padded wall decide a roll.
## Client:
##   VEIL    while a machine's camera is yours, anybody (and any loose prop) standing between your camera and
##           your console is hidden from it, on your screen only: nobody can stand in your face.

const L = preload("res://scripts/lobby/casino/layout.gd")
const OPEN_TABLES := ["bar", "lounge"]   # entering (sitting in) these doesn't guard you (Earl's rail, the bar stools and
                                         # the lounge chairs: the hijinks corner; nobody's gambling there)
const NEAR := 4.5                # exceptions with bodies this close to a protected one (checked 10 times a second)
const VEIL_CONE := 0.62          # tan of the veil cone's half angle (about 32 degrees)...
const VEIL_R0 := 0.45            # ...plus this much round the camera itself
const VEIL_PAST := 1.0           # ...out to this far past my console (a slot's reels, a mug on the cabinet)
const WATCH_FAR := 8.0           # ...or this far in a table's watch view

var casino
var game
var mode
var guarded := {}                # server: pid -> true (touch_only set by us)
var _rec := {}                   # server: protected body -> {other body: true} (exceptions we made)
var _t := 0.0
var stats := {"released": 0, "exceptions": 0}

# client
var _veiled := {}                # body -> [[VisualInstance3D, its layers]]
var _veil_t := 0.0
var veiled_n := 0                # (labs) bodies hidden from my machine camera right now


# ------------------------------------------------------------------ server

func tick(dt: float) -> void:
	var now := {}
	for pid in casino.btn.inside:
		if not OPEN_TABLES.has(str(casino.btn.inside[pid].tid)):
			now[pid] = true
	for pid in casino.seats:
		if not OPEN_TABLES.has(str(casino.seats[pid].tid)):
			now[pid] = true
	for pid in guarded.keys():
		if not now.has(pid):
			_unguard(pid)
	for pid in now:
		_guard(int(pid))
	_t -= dt
	if _t <= 0.0:
		_t = 0.1
		_exceptions()


func is_guarded(pid: int) -> bool:
	return guarded.has(pid)


func _guard(pid: int) -> void:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		guarded.erase(pid)
		return
	guarded[pid] = true
	if int(p.get_meta("touch_only", 0)) != pid:
		p.set_meta("touch_only", pid)
	for q in mode.players():
		if q != p and q.grab_target == p:
			q._release()   # (carrying them in: they're out of your hands)
			stats.released += 1


func _unguard(pid: int) -> void:
	guarded.erase(pid)
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p):
		if p.has_meta("touch_only") and int(p.get_meta("touch_only")) == pid:
			p.remove_meta("touch_only")
		_drop_exceptions(p)


## The bodies we keep apart: guarded players and the dice.
func _protected() -> Array:
	var out: Array = []
	for pid in guarded:
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			out.append(p)
	var cr = casino.tables.get("craps")
	if cr != null:
		for e in cr._dice():
			if int(e.get_meta("touch_only", 0)) != -1:
				e.set_meta("touch_only", -1)
			out.append(e)
	return out


## Everything loose in the casino that could hit them: players and the casino's props (mugs, scratchers, dice).
func _loose() -> Array:
	var out: Array = []
	for p in mode.players():
		if L.inside(p.global_position):
			out.append(p)
	for e in game.entities.values():
		if is_instance_valid(e) and e is RigidBody3D and not e.has_meta("is_player") and str(e.get_meta("zone", "")) == "casino":
			out.append(e)
	return out


func _exceptions() -> void:
	var prot := _protected()
	var loose := _loose()
	var keep := {}
	for a in prot:
		keep[a] = true
		var r: Dictionary = _rec.get(a, {})
		for b in loose:
			if b == a or (_toy(a) == "die" and _toy(b) == "die") or (b as Node3D).global_position.distance_to(a.global_position) > NEAR:
				continue
			# (once per pair: Jolt keeps a list, so player.gd's own exception with a thing you hold and ours are two
			# entries, and each side removes only its own)
			if not r.has(b) and not (_rec.has(b) and (_rec[b] as Dictionary).has(a)):
				a.add_collision_exception_with(b)
				b.add_collision_exception_with(a)
				r[b] = true
				stats.exceptions += 1
		_rec[a] = r
	for a in _rec.keys():
		if not keep.has(a):
			if is_instance_valid(a):
				_drop_exceptions(a)
			else:
				_rec.erase(a)


func _drop_exceptions(a) -> void:
	var r: Dictionary = _rec.get(a, {})
	_rec.erase(a)
	for b in r:
		if not is_instance_valid(b) or not is_instance_valid(a):
			continue
		if _rec.has(b):
			(_rec[b] as Dictionary)[a] = true   # (still protected itself: the pair is its now)
			continue
		a.remove_collision_exception_with(b)   # (only our entry: player.gd's own, for a thing held, stays)
		b.remove_collision_exception_with(a)


static func _toy(e) -> String:
	var d = e.get("data")
	return str(d.get("toy", "")) if d is Dictionary else ""


## Labs: do these two bodies collide right now?
static func apart(a, b) -> bool:
	return a.get_collision_exceptions().has(b)


func teardown() -> void:
	for pid in guarded.keys():
		_unguard(pid)
	for a in _rec.keys():
		if is_instance_valid(a):
			_drop_exceptions(a)
	_rec.clear()


# ------------------------------------------------------------------ client: the veil

func _process(dt: float) -> void:
	if Net.dedicated or game == null or casino == null:
		return
	_veil_t -= dt
	if _veil_t > 0.0:
		return
	_veil_t = 0.1
	veil_tick()


func veil_tick() -> void:
	var want := {}
	var rig = game.rig
	var cam: Camera3D = rig.close_cam if rig != null else null
	var far := view_far()
	if far > 0.0 and cam != null:
		var me_id := multiplayer.get_unique_id() if multiplayer.has_multiplayer_peer() else 1
		var o := cam.global_position
		var fw := -cam.global_basis.z
		var me = game.players_by_peer.get(me_id)
		var held = me.get("grab_target") if me != null and is_instance_valid(me) else null
		for b in _candidates():
			if b == me or b == held:
				continue
			var d: Vector3 = (b as Node3D).global_position - o
			var t := d.dot(fw)
			if t < -0.3 or t > far:
				continue
			if (d - fw * t).length() <= VEIL_R0 + maxf(t, 0.0) * VEIL_CONE:
				want[b] = true
	for b in _veiled.keys():
		if not want.has(b) or not is_instance_valid(b):
			_unveil(b)
	for b in want:
		_veil(b)
	veiled_n = _veiled.size()


## How deep the veil reaches from my camera (0 = no veil): at my eyes over a console, to just past the console
## (players across a poker or blackjack table stay in sight: they're the game); a table's watch view (the
## roulette wheel spinning, the race, the Peg Drop board, the dice) WATCH_FAR.
func view_far() -> float:
	if not casino._cam_owned or casino._hide_how <= 0:
		return 0.0
	if casino._hide_how < 2:
		return WATCH_FAR
	var at: Dictionary = casino.btn.at
	if at.is_empty() or game.rig == null:
		return 0.0
	var c := Vector3.ZERO
	var n := 0
	for k in casino.btn.places.get(str(at.tid) + "|" + str(at.place), []):
		var p: Vector3 = casino.btn.pos_of(k)
		if p.is_finite():
			c += p
			n += 1
	if n == 0:
		return 0.0
	return (game.rig.close_cam as Camera3D).global_position.distance_to(c / n) + VEIL_PAST


func _candidates() -> Array:
	var out: Array = []
	for p in game.players_by_peer.values():
		if is_instance_valid(p):
			out.append(p)
	for e in game.entities.values():
		if is_instance_valid(e) and e is Node3D and not e.has_meta("is_player") and L.inside((e as Node3D).global_position) and _toy(e) != "die":
			out.append(e)
	return out


func _veil(b) -> void:
	var lst: Array = _veiled.get(b, [])
	for v in (b as Node).find_children("*", "VisualInstance3D", true, false):
		if (v as VisualInstance3D).layers != casino.SELF_LAYER:
			lst.append([v, (v as VisualInstance3D).layers])
			(v as VisualInstance3D).layers = casino.SELF_LAYER
	_veiled[b] = lst


func _unveil(b) -> void:
	for h in _veiled.get(b, []):
		if is_instance_valid(h[0]):
			(h[0] as VisualInstance3D).layers = int(h[1])
	_veiled.erase(b)


func unveil_all() -> void:
	for b in _veiled.keys():
		_unveil(b)
	veiled_n = 0


func _exit_tree() -> void:
	unveil_all()
