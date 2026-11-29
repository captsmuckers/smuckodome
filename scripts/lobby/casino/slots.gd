extends "res://scripts/lobby/casino/table.gd"
## ONE-ARMED BANDITS: 8 toy slot machines on the west wall (casino.md 3.1).
## {use} in front of one sits you on its stool. Seated: {grab} changes the bet (10/25/50/100), {slap}
## yanks the lever, {use} stands up. The server decides the reels (its own RNG) and sends one event per
## pull: {machine, symbols, bet}; every client spins its reels and stops them on that result (reels
## are never synced entities). Paytable below: about 93.6% from the table + the 3% that feeds the
## progressive jackpot = ~96.6% back over time (--lab=casino_odds checks it).
## Kicking: {slap} next to someone else's machine while its reels spin re-rolls one reel that hasn't
## stopped yet (same odds: neutral on average, great for arguments). The jackpot (3 golden toilets)
## pays 80% straight away and sprays the other 20% across the floor as chips anyone can walk over
## to bank (server-side positions, drawn by clients; no entities).

const SYMS := ["GNOME", "FLAMINGO", "PIE", "DENTURES", "HORSESHOE", "BISCUIT", "TOILET"]
const WEIGHTS := [7, 6, 5, 4, 3, 4, 1]
const THREE := {"GNOME": 7, "FLAMINGO": 8, "PIE": 12, "DENTURES": 20, "HORSESHOE": 30, "BISCUIT": 50}
const TWO_BISCUITS := 5
const ONE_BISCUIT := 1
const BETS := [10, 25, 50, 100]
const JACKPOT_SEED := 5000
const JACKPOT_CUT := 0.03
const SPRAY := 0.2
const SPRAY_N := 16
const STOPS := [1.0, 1.5, 2.0]   # seconds after the pull each reel stops
const COLS := {"GNOME": Color(0.9, 0.3, 0.3), "FLAMINGO": Color(1.0, 0.45, 0.7), "PIE": Color(0.85, 0.6, 0.3),
	"DENTURES": Color(0.9, 0.9, 0.95), "HORSESHOE": Color(0.6, 0.65, 0.75), "BISCUIT": Color(0.75, 0.5, 0.3), "TOILET": Color(1.0, 0.82, 0.2)}

var machines: Array = []     # server: {"pid", "step", "spin": bool, "t", "syms", "bet", "bump"}
var jackpot := JACKPOT_SEED
var spray: Array = []        # server: [[x, z, chips], ...] chips on the floor
var _rng := RandomNumberGenerator.new()
var _jp_sent := -1
var _spray_dirty := false
var st := {"spins": 0, "bumps": 0, "jackpots": 0, "banked": 0}

# client
var _reels: Array = []       # per machine: 3 Label3Ds
var _anim: Array = []        # per machine: {"t", "syms"} or {}
var _bets_l: Array = []
var _jp_l: Label3D = null
var _spray_mm: MultiMeshInstance3D = null
var _spray_c: Array = []
var _bump_l: Array = []


func _init() -> void:
	id = "slots"
	steps = BETS
	limit = 100


func build() -> void:
	for i in L.SLOT_N:
		machines.append({"pid": 0, "step": 1, "spin": false, "t": 0.0, "syms": [], "bet": 0, "bump": 0})
		_anim.append({})
		if Net.dedicated:
			continue
		var p := L.slot_pos(i)
		var rl: Array = []
		for r in 3:
			var l := Build.label(self, SYMS[(i + r * 2) % 7], p + Vector3(0.36, 1.5, -0.28 + r * 0.28), 24, Color.WHITE, false)
			l.rotation_degrees.y = 90
			l.pixel_size = 0.0036
			l.outline_size = 0
			l.modulate = COLS[SYMS[(i + r * 2) % 7]].darkened(0.3)
			l.double_sided = false
			rl.append(l)
		_reels.append(rl)
		var bl := Build.label(self, "BET 25", p + Vector3(0.42, 1.08, 0), 22, Color(1, 0.95, 0.6), false)
		bl.rotation_degrees.y = 90
		bl.pixel_size = 0.004
		bl.outline_size = 4
		_bets_l.append(bl)
		var bu := Build.label(self, "", p + Vector3(0.6, 2.35, 0), 26, Color(1, 0.5, 0.4))
		bu.pixel_size = 0.005
		_bump_l.append(bu)
	if not Net.dedicated:
		_jp_l = L.neon(self, "JACKPOT 5,000", L.at(Vector3(-L.HALF.x + 0.2, 2.55, 0)), 44, Color(1, 0.85, 0.2), 90.0)
		_spray_mm = MultiMeshInstance3D.new()
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		var cm := CylinderMesh.new()
		cm.top_radius = 0.09
		cm.bottom_radius = 0.09
		cm.height = 0.025
		mm.mesh = cm
		mm.instance_count = SPRAY_N
		mm.visible_instance_count = 0
		_spray_mm.multimesh = mm
		_spray_mm.material_override = L.glow_mat(Color(1, 0.8, 0.25), 0.6)
		add_child(_spray_mm)
	key_hint("{use} sit at a machine", L.at(Vector3(L.SLOT_X + 2.4, 1.8, 0)), 6.0)


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


static func stool_xf(i: int) -> Transform3D:
	return Transform3D(Basis.looking_at(Vector3(-1, 0, 0), Vector3.UP), L.stool_pos(i) + Vector3(0.2, 0.9, 0))


func near_machine(pos: Vector3) -> int:
	for i in L.SLOT_N:
		var d := pos - L.stool_pos(i)
		if absf(d.x) < 0.9 and absf(d.z) < L.SLOT_GAP * 0.5 and d.y < 2.0:
			return i
	return -1


# ------------------------------------------------------------------ the maths (pure; the odds lab uses it)

static func roll(rng: RandomNumberGenerator) -> String:
	var r := rng.randi() % 30
	for k in SYMS.size():
		r -= WEIGHTS[k]
		if r < 0:
			return SYMS[k]
	return SYMS[0]


## Multiplier for a line (0 = lost; 3 toilets = -1: the jackpot).
static func pays(s: Array) -> int:
	if s[0] == s[1] and s[1] == s[2]:
		return -1 if s[0] == "TOILET" else int(THREE[s[0]])
	var b := s.count("BISCUIT")
	return TWO_BISCUITS if b == 2 else (ONE_BISCUIT if b == 1 else 0)


# ------------------------------------------------------------------ betting

func betting_open() -> bool:
	return true


func in_range(p) -> bool:
	var s: Array = casino.seat_of(p)
	return not s.is_empty() and s[0] == id and not machines[int(s[1])].spin


func legal(kind: String) -> bool:
	return kind == "pull"


func on_bet(pid: int, _kind: String, amount: int) -> void:
	var p = game.players_by_peer.get(pid)
	var i := int(casino.seat_of(p)[1])
	var m: Dictionary = machines[i]
	jackpot += int(ceil(amount * JACKPOT_CUT))
	m.spin = true
	m.t = 0.0
	m.bet = amount
	m.pid = pid
	m.bump = 0
	m.syms = [roll(_rng), roll(_rng), roll(_rng)]
	st.spins += 1
	bcast("_c_spin", [i, m.syms, amount, ""])
	sfx("clunk", L.slot_pos(i) + Vector3(0, 1.5, -0.6), 0.9, 1.0)
	sfx("reels", L.slot_pos(i) + Vector3(0, 1.5, 0), 0.7, 1.0)


func tick(dt: float) -> void:
	for i in machines.size():
		var m: Dictionary = machines[i]
		var who = casino.seated_in(id, i)
		if who != null:
			var pid: int = who.peer_id
			var pr := pressed(pid)
			if pr & 2:
				m.step = (int(m.step) + 1) % BETS.size()
				bcast("_c_bet", [i, BETS[m.step]])
			if (pr & 4) and not m.spin:
				var miss: bool = casino.bar != null and casino.bar.level_of(pid) >= 3 and randf() < 0.25
				if miss:   # drunk: misses the lever and slaps the stool next door
					note(pid, "You missed the lever.", false)
				else:
					var err: String = casino.try_bet(pid, id, "pull", BETS[m.step])
					if err == "balance":
						note(pid, "Not enough chips (%d bet)" % BETS[m.step], false)
						casino.pity_check(pid)
		if m.spin:
			m.t = float(m.t) + dt
			if m.t >= STOPS[2]:
				_resolve(i)
	_tick_sit()
	_tick_kicks()
	_tick_spray()


func _tick_sit() -> void:
	for p in inside_players():
		if not (pressed(p.peer_id) & 8) or p.grab_target != null or not casino.seat_of(p).is_empty():
			continue
		var i := near_machine(p.global_position)
		if i >= 0 and casino.seated_in(id, i) == null:
			casino.sit(p, id, i, stool_xf(i))
			bcast("_c_bet", [i, BETS[machines[i].step]])


## Someone slaps next to a machine that's spinning (not their own): one reel that hasn't stopped re-rolls.
func _tick_kicks() -> void:
	for p in inside_players():
		var pid: int = p.peer_id
		if not (pressed(pid) & 4) or not casino.seat_of(p).is_empty() or p.grab_target != null:
			continue
		var i := near_machine(p.global_position)
		if i < 0:
			continue
		var m: Dictionary = machines[i]
		if not m.spin or int(m.pid) == pid:
			continue
		var free: Array = []
		for r in 3:
			if float(m.t) < STOPS[r] - 0.1:
				free.append(r)
		if free.is_empty():
			continue
		var r: int = free[_rng.randi() % free.size()]
		m.syms[r] = roll(_rng)
		m.bump = pid
		st.bumps += 1
		bcast("_c_bump", [i, r, m.syms[r], p.pname])
		sfx("clunk", L.slot_pos(i) + Vector3(0, 1.2, 0), 1.2, 0.7)


func _resolve(i: int) -> void:
	var m: Dictionary = machines[i]
	m.spin = false
	var pid := int(m.pid)
	var bet := int(m.bet)
	var mult := pays(m.syms)
	var p = game.players_by_peer.get(pid)
	var nm: String = p.pname if p != null and is_instance_valid(p) else mode.pname_of(pid)
	if mult == -1:
		st.jackpots += 1
		var pot := jackpot
		jackpot = JACKPOT_SEED
		var direct := int(pot * (1.0 - SPRAY))
		casino.settle(id, pid, bet, direct, true)
		_spray_out(i, pot - direct)
		sfx("cash", L.slot_pos(i) + Vector3(0, 2, 0), 1.6, 1.0)
		game.announce("JACKPOT! %s hit three golden toilets: %s chips (and the rest is on the floor!)" % [nm, Chips.fmt(pot)], true)
		return
	casino.settle(id, pid, bet, bet * mult, false)
	if mult >= 2:
		sfx("cash", L.slot_pos(i) + Vector3(0, 2, 0), 1.0, 1.0)
	if mult >= 20:
		callout("%s won %s chips on the slots (%dx)!" % [nm, Chips.fmt(bet * mult), mult])
	if mult > 1:
		note(pid, "%s  +%s chips" % [" ".join(PackedStringArray(m.syms)), Chips.fmt(bet * mult)], false)
	if casino.chips_of(pid) < BETS[0]:
		casino.pity_check(pid)


func _spray_out(i: int, chips: int) -> void:
	var each := maxi(1, chips / SPRAY_N)
	var left := chips
	var o := L.slot_pos(i) - L.C
	for k in SPRAY_N:
		var v := each if k < SPRAY_N - 1 else left
		left -= v
		var a := _rng.randf_range(-1.2, 1.2)
		var d := _rng.randf_range(1.5, 6.0)
		spray.append([o.x + 1.0 + cos(a) * d, clampf(o.z + sin(a) * d, -L.HALF.y + 0.5, L.HALF.y - 0.5), v])
	_spray_dirty = true


## Walk over a sprayed chip to bank it (anyone).
func _tick_spray() -> void:
	if spray.is_empty() and not _spray_dirty:
		return
	for p in inside_players():
		var d: Vector3 = p.global_position - L.C
		for k in range(spray.size() - 1, -1, -1):
			var c: Array = spray[k]
			if Vector2(d.x - float(c[0]), d.z - float(c[1])).length() < 0.8 and d.y < 1.6:
				if casino.add_chips(p.peer_id, int(c[2]), false):
					st.banked += int(c[2])
				spray.remove_at(k)
				_spray_dirty = true
				sfx("tick", p.global_position, 0.6, 1.4)
	if _spray_dirty:
		_spray_dirty = false
		bcast("_c_spray", [spray.duplicate(true)])
	if jackpot != _jp_sent and Engine.get_physics_frames() % 30 == 0:
		_jp_sent = jackpot
		bcast("_c_jp", [jackpot])


func teardown() -> void:
	# Sprayed chips nobody picked up go to whoever hit the jackpot... no: the floor is the house's. They
	# were paid out of the jackpot pot, not anyone's bet, so nothing is owed.
	spray.clear()


func on_join(pid: int) -> void:
	to_peer(pid, "_c_jp", [jackpot])
	to_peer(pid, "_c_spray", [spray.duplicate(true)])
	for i in machines.size():
		to_peer(pid, "_c_bet", [i, BETS[machines[i].step]])


func on_stand(_pid: int, _idx: int) -> void:
	pass


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_spin(i: int, syms: Array, bet: int, _by: String) -> void:
	if i >= _anim.size():
		return
	_anim[i] = {"t": 0.0, "syms": syms.duplicate()}
	if i < _bets_l.size():
		_bets_l[i].text = "BET %d" % bet


@rpc("authority", "call_remote", "reliable")
func _c_bump(i: int, r: int, sym: String, who: String) -> void:
	if i < _anim.size() and not _anim[i].is_empty():
		_anim[i].syms[r] = sym
	if i < _bump_l.size():
		_bump_l[i].text = "BUMPED BY %s" % who.to_upper()
		_bump_l[i].set_meta("t", 3.0)


@rpc("authority", "call_remote", "reliable")
func _c_bet(i: int, bet: int) -> void:
	if i < _bets_l.size():
		_bets_l[i].text = "BET %d" % bet


@rpc("authority", "call_remote", "reliable")
func _c_jp(n: int) -> void:
	if _jp_l != null:
		_jp_l.text = "JACKPOT %s" % Chips.fmt(n)


@rpc("authority", "call_remote", "reliable")
func _c_spray(lst: Array) -> void:
	_spray_c = lst


func _process(dt: float) -> void:
	if Net.dedicated:
		return
	for i in _anim.size():
		var a: Dictionary = _anim[i]
		if a.is_empty() or i >= _reels.size():
			continue
		a.t = float(a.t) + dt
		for r in 3:
			var l: Label3D = _reels[i][r]
			var s: String = a.syms[r]
			if a.t < STOPS[r]:
				s = SYMS[int(a.t * 14.0 + r * 3 + i) % SYMS.size()]
				l.position.y = L.slot_pos(i).y + 1.5 + sin(a.t * 40.0 + r) * 0.03
			else:
				l.position.y = L.slot_pos(i).y + 1.5
			if l.text != s:
				l.text = s
				l.modulate = COLS[s].darkened(0.3) if a.t < STOPS[r] else COLS[s]
		if a.t >= STOPS[2] + 0.2:
			_anim[i] = {}
	for l in _bump_l:
		var t := float(l.get_meta("t", 0.0))
		if t > 0.0:
			t -= dt
			l.set_meta("t", t)
			if t <= 0.0:
				l.text = ""
	if _spray_mm != null:
		var mm := _spray_mm.multimesh
		mm.visible_instance_count = mini(_spray_c.size(), SPRAY_N)
		for k in mm.visible_instance_count:
			var c: Array = _spray_c[k]
			mm.set_instance_transform(k, Transform3D(Basis(Vector3.UP, k * 0.7), L.at(Vector3(float(c[0]), 0.03 + 0.02 * sin(Time.get_ticks_msec() * 0.005 + k), float(c[1])))))


func seat_prompt(_p) -> String:
	return "{slap} pull the lever    {grab} change the bet    {use} stand up"


func prompt(p) -> String:
	if not casino.me.get("seat", []).is_empty():
		return ""
	if near_machine(p.global_position) >= 0 and held_by(p) == null:
		return "{use} sit at the slot machine"
	return ""
