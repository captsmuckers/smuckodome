extends "res://scripts/lobby/casino/table.gd"
## ONE-ARMED BANDITS: 4 cookout slot machines on the west wall (casino.md 3.1; the owner cut the bank from 8
## to 4 on 2026-11-29: the freed wall south of them is for new tables).
## You play the machine itself (machine buttons, casino/buttons.gd; no floor mat): a slanted console in front
## of the reels with a bet keypad (casino/keypad.gd: 10 to 100), a big green SPIN button and the lever on the
## right (pressing the lever spins too). Your first press takes a free machine (the camera moves to frame it,
## you still aim with the crosshair); walking away frees it. Nothing holds you in place.
## No words on your screen: the bet, "Invalid", "NOT ENOUGH CHIPS" and your win are on the console's LED, the
## wins pop up over the machine.
## Symbols are pictures (Kenney food models + a golden toilet on coloured strips), never words.
## Lights: a ring of bulbs that chases slowly when idle, fast while spinning and flashes on a win; the
## beacon on top spins a beam round the room on a big win. Sounds: audio/slot_* (tools/gen_slot_sounds.sh).
## Three reels of real strips (20 stops each, below); one payline (the middle row). The server picks a
## stop per reel (its own RNG) and sends ONE small event per spin: _c_spin(machine, stops packed in an int,
## bet). Every client spins its reels and lands them on those stops, left to right; the client works out
## the win itself from the same pure functions (pays, near_miss), so a spin costs ~30 bytes.
## Pacing: the reels stop at 0.7 / 1.1 / 1.5 s. When reels 1+2 show a pair worth 10x or more, reel 3
## crawls and stops at 2.3 s instead (the tease). The server settles at the same moment.
## Maths (--lab=casino_slots checks it): 90.6% from the paytable (exact) + the jackpot (3% cut + seed top-ups,
## ~4% over a mix of bets) ~= 94.6% back, and a win on 31% of spins (mostly a hot dog: 2x).
## The progressive jackpot (3 golden toilets) pays bet/100 of the pot (bet 100 wins all of it): 80% straight
## to you, 20% sprayed across the floor as chips YOU walk over to bank (2026-12-03, fair play: anyone could
## grab them; what you don't pick up is credited to you when the lobby closes).
## Nobody touches anyone else's bet: slapping someone else's machine (or its player) does nothing
## (owner, 2026-11-28; since 2026-12-03 a player at a machine can't be slapped at all: casino/fair.gd).

const Models = preload("res://scripts/models.gd")
const Store = preload("res://scripts/lobby/casino/store.gd")

const HOTDOG := 0
const DONUT := 1
const PIE := 2
const BURGER := 3
const CAKE := 4
const TOILET := 5
const SYMS := ["HOT DOG", "DONUT", "PIE", "BURGER", "CAKE", "TOILET"]
const MODEL := ["food/hot-dog", "food/donut-sprinkles", "food/pie", "food/burger", "food/cake-birthday", "furniture/toilet"]
## How each model is turned to read from the front: [yaw (front to +X), tilt toward the viewer, size]
const POSE := [[0.0, -35.0, 0.24], [90.0, -70.0, 0.2], [90.0, -60.0, 0.21], [90.0, -20.0, 0.19], [90.0, -20.0, 0.2], [90.0, -8.0, 0.2]]
const TILE := [Color(1.0, 0.55, 0.5), Color(1.0, 0.72, 0.88), Color(1.0, 0.8, 0.5), Color(0.62, 0.88, 0.55), Color(0.78, 0.66, 1.0), Color(1.0, 0.88, 0.4)]
## The reel strips (symbol ids). Reels 1 and 2: 2 hot dogs, 5 donuts, 6 pies, 2 burgers, 4 cakes, 1 toilet.
## Reel 3: 2 hot dogs, 8 donuts, 2 pies, 6 burgers, 1 cake, 1 toilet (so cake/toilet pairs tease often).
const STRIPS := [
	[2, 1, 4, 2, 0, 1, 2, 4, 5, 4, 1, 2, 3, 1, 2, 4, 0, 2, 1, 3],
	[4, 5, 4, 1, 2, 3, 1, 2, 4, 0, 2, 1, 3, 2, 1, 4, 2, 0, 1, 2],
	[1, 3, 1, 0, 3, 1, 2, 3, 1, 4, 5, 1, 3, 1, 0, 3, 1, 2, 3, 1]]
const N := 20
const THREE := [10, 5, 8, 15, 30, -1]   # 3 of a kind on the line (x bet; -1 = the jackpot)
const DOGS := [0, 2, 4]                  # 1 or 2 hot dogs anywhere on the line
const TEASE := [HOTDOG, BURGER, CAKE, TOILET]   # a pair of these on reels 1+2 slows reel 3 down
const BETS := [10, 25, 50, 100]          # (the odds lab's bet mix; the keypad takes any bet from MIN to MAX)
const MIN_BET := 10
const MAX_BET := 100                     # a jackpot pays bet / MAX_BET of the pot
const START_BET := 25
const JACKPOT_SEED := 5000
const JACKPOT_CUT := 0.03
const SPRAY := 0.2
const SPRAY_N := 16
const STOP := [0.7, 1.1, 1.5]   # seconds after the pull each reel lands
const TEASE_STOP := 2.3
# Reel look (client): a big shallow drum of radius R (only its front shows), a symbol every STEP degrees,
# 3 rows in the window.
const R := 0.6
const STEP := 20.0
const DRUM := Vector3(-0.28, 1.32, 0.0)  # drum centre (machine space: faces +X, origin on the floor)
const REEL_Z := [-0.32, 0.0, 0.32]
const SPEED := 15.0             # symbols a second at full spin
const CRAWL := 4.0              # ... during the tease
const CRAWL_T := 0.9
const COLS := [Color(1.0, 0.45, 0.55), Color(0.45, 0.75, 1.0), Color(1.0, 0.8, 0.3), Color(0.55, 0.9, 0.5),
	Color(0.85, 0.55, 1.0), Color(1.0, 0.6, 0.3), Color(0.4, 0.9, 0.85), Color(1.0, 0.5, 0.85)]

static var DEMO: Array = _demo()
static func _demo() -> Array:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--slot-demo="):
			return Array(a.substr(12).split(",")).map(func(v): return int(v))
	return []

var machines: Array = []     # server: {"pid", "spin", "t", "stops", "syms", "bet", "bump", "spinner"}
var kps: Array = []          # every peer: each machine's keypad (the pending bets live in it on the server)
var roots: Array = []        # every peer: each machine's root node (faces +X; its buttons hang off it)
var jackpot := JACKPOT_SEED
var spray: Array = []        # server: [[x, z, chips, owner pid], ...] chips on the floor (the jackpot winner's)
var _rng := RandomNumberGenerator.new()
var _jp_sent := -1
var _spray_dirty := false
var st := {"spins": 0, "bumps": 0, "jackpots": 0, "banked": 0, "paid": 0, "bet": 0}

# client
var _mc: Array = []          # per machine: its nodes and state (see _build_machine)
var _jp_l: Label3D = null
var _jp_n := JACKPOT_SEED
var _spray_mm: MultiMeshInstance3D = null
var _spray_c: Array = []
var _owner: Array = []       # client: who has each machine (peer id, 0 = free)
var _tile_m: Array = []
var _bulb_on: StandardMaterial3D
var _bulb_off: StandardMaterial3D
var _line_on: StandardMaterial3D
var _line_off: StandardMaterial3D
var _chase := 0.0


func _init() -> void:
	id = "slots"
	steps = []
	bet_min = MIN_BET
	bet_max = MAX_BET
	limit = MAX_BET


func build() -> void:
	for st in build_parts():
		(st as Callable).call()


## The build in parts (casino.gd runs a table's parts as separate build steps when it has this: a client
## builds the casino a few ms a frame, and the four machines were ~30-60 ms in one go).
func build_parts() -> Array:
	var out: Array = [_build_base]
	if not Net.dedicated:
		for i in L.SLOT_N:
			out.append(func(): _mc.append(_build_machine(i)))
		out.append(_build_rest)
	return out


func _build_base() -> void:
	for i in L.SLOT_N:
		machines.append({"pid": 0, "spin": false, "t": 0.0, "stops": [0, 0, 0], "syms": [], "bet": 0, "bump": 0, "spinner": 0})
		_owner.append(0)
		var root := Node3D.new()
		root.name = "Slot%d" % i
		root.position = L.slot_pos(i)
		add_child(root)
		roots.append(root)
		_console(i, root)
	if Net.dedicated:
		return
	for c in TILE:
		var tm := StandardMaterial3D.new()   # backlit reel strip: unshaded
		tm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		tm.albedo_color = c
		_tile_m.append(tm)
	_bulb_on = L.glow_mat(Color(1.0, 0.9, 0.55), 3.0)
	_bulb_off = Build.mat(Color(0.3, 0.2, 0.14))
	_line_on = L.glow_mat(Color(1.0, 0.25, 0.2), 3.5)
	_line_off = L.glow_mat(Color(0.8, 0.15, 0.12), 0.8)


func _build_rest() -> void:
	_jp_l = L.neon(self, "JACKPOT 5,000", L.at(Vector3(-L.HALF.x + 0.2, 2.5, L.SLOT_MID)), 44, Color(1, 0.85, 0.2), 90.0)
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


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))
	if Store.jackpot >= JACKPOT_SEED:
		jackpot = Store.jackpot   # (the pot outlives SMUCKO'S closing: it's the players' chips)


## Which machine this position is standing in front of (-1 = none): where you play it from.
func near_machine(pos: Vector3) -> int:
	for i in L.SLOT_N:
		var d := pos - L.slot_pos(i)
		if d.x > 0.85 and d.x < 2.4 and absf(d.z) < L.SLOT_GAP * 0.5 and d.y < 2.0:
			return i
	return -1


# ------------------------------------------------------------------ the console (every peer: its buttons are pickable on the server)
## A slanted desk in front of the reels (machine space: the machine faces +X): the keypad on the left, the
## LED, the presets, the big green SPIN on the right; the lever's ball is a button too.
const DESK := Vector3(0.64, 0.9, 0.0)     # the desk top's centre
const TILT := 35.0                        # degrees, toward the player
const DESK_DEPTH := 0.48
const LEVER := Vector3(0.2, 1.05, -0.74)   # the lever's pivot (out past the cabinet's side, so you can see its ball from the console)


static func desk_n() -> Vector3:
	return Vector3(sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)), 0)


static func desk_d() -> Vector3:   # along the desk, toward the player
	return Vector3(cos(deg_to_rad(TILT)), -sin(deg_to_rad(TILT)), 0)


## A point on the desk top: u along it toward the player (0 = the middle), z across (+Z = the player's left).
static func on_desk(u: float, z: float) -> Vector3:
	return DESK + desk_d() * u + Vector3(0, 0, z)


func _console(i: int, root: Node3D) -> void:
	var n := desk_n()
	var d := desk_d()
	var across := Vector3(0, 0, -1)   # (the player's right)
	Build.collider(self, Vector3(0.42, 0.72, 1.1), L.slot_pos(i) + Vector3(0.61, 0.36, 0))
	var kp := Keypad.new(btn, self, "m%d." % i, MIN_BET, MAX_BET, START_BET)
	kps.append(kp)
	kp.build_keys(root, on_desk(-0.138, 0.5) + n * 0.002, across, d, n, 0.08, 0.092)
	kp.build_led(root, on_desk(-0.07, 0.18) + n * 0.001, -d, n, 0.17, 0.2)
	kp.build_presets(root, on_desk(-0.138, 0.02), across, d, n, 0.08, 0.092)
	btn.add(self, "m%d.spin" % i, root, Buttons.face(on_desk(0.0, -0.29), n, -d), {"glyph": "SPIN", "label": "SPIN BUTTON",
		"color": Color(0.35, 0.9, 0.25), "size": Vector3(0.3, 0.06, 0.26), "glyph_h": 0.09})
	btn.add(self, "m%d.lever" % i, root, Transform3D(Basis(), LEVER + Vector3(0, 0.62, 0)), {"label": "LEVER", "visual": false, "sphere": true,
		"size": Vector3(0.17, 0.17, 0.17)})
	if Net.dedicated:
		return
	var col: Color = COLS[i]
	var top := MeshInstance3D.new()   # the desk
	var bm := BoxMesh.new()
	bm.size = Vector3(1.12, 0.05, DESK_DEPTH)
	top.mesh = bm
	top.material_override = Build.mat(col.darkened(0.5))
	top.transform = Buttons.face(DESK - n * 0.025, n, -d)
	root.add_child(top)
	var trim := MeshInstance3D.new()   # a brass edge along the near side
	var tm := BoxMesh.new()
	tm.size = Vector3(1.14, 0.04, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_desk(DESK_DEPTH * 0.5, 0.0) - n * 0.012, n, -d)
	root.add_child(trim)
	Build.box(root, Vector3(0.4, 0.78, 1.1), Vector3(0.6, 0.39, 0), col.darkened(0.35), Vector3.ZERO, false)
	Build.box(root, Vector3(0.15, 0.18, 1.1), Vector3(0.47, 0.82, 0), col.darkened(0.35), Vector3.ZERO, false)   # (under the desk's high side)


# ------------------------------------------------------------------ the maths (pure; labs and clients use it)

static func sym(r: int, stop: int) -> int:
	return int(STRIPS[r][posmod(stop, N)])


static func names_of(stops: Array) -> Array:
	return [SYMS[sym(0, stops[0])], SYMS[sym(1, stops[1])], SYMS[sym(2, stops[2])]]


static func roll_stops(rng: RandomNumberGenerator) -> Array:
	return [rng.randi() % N, rng.randi() % N, rng.randi() % N]


static func pack(stops: Array) -> int:
	return int(stops[0]) | (int(stops[1]) << 5) | (int(stops[2]) << 10)


static func unpack(code: int) -> Array:
	return [code & 31, (code >> 5) & 31, (code >> 10) & 31]


## Multiplier for a line of symbol names (0 = lost; 3 toilets = -1: the jackpot).
static func pays(s: Array) -> int:
	if s[0] == s[1] and s[1] == s[2]:
		return int(THREE[SYMS.find(s[0])])
	return int(DOGS[s.count(SYMS[HOTDOG])])


## When reel r lands (seconds after the pull), for this line of names.
static func stop_at(r: int, s: Array) -> float:
	if r < 2:
		return STOP[r]
	return TEASE_STOP if teases(s) else STOP[2]


static func teases(s: Array) -> bool:
	return s[0] == s[1] and TEASE.has(SYMS.find(s[0]))


## A near-miss: two of a symbol worth 10x+ on the line, and the third sits right above or below the line on
## the reel that missed. The symbol id, or -1.
static func near_miss(stops: Array) -> int:
	var line := [sym(0, stops[0]), sym(1, stops[1]), sym(2, stops[2])]
	for s in TEASE:
		if line.count(s) != 2 or s == HOTDOG:
			continue
		var r := 0 if line[0] != s else (1 if line[1] != s else 2)   # the reel that missed
		if sym(r, int(stops[r]) + 1) == s or sym(r, int(stops[r]) - 1) == s:
			return s
	return -1


## Exact return of the paytable (every one of the 8,000 stop combinations): {rtp, hit, jackpot (odds)}.
static func exact() -> Dictionary:
	var paid := 0
	var hits := 0
	var jps := 0
	for a in N:
		for b in N:
			for c in N:
				var k := pays(names_of([a, b, c]))
				if k < 0:
					jps += 1
				elif k > 0:
					paid += k
					hits += 1
	var n := float(N * N * N)
	return {"rtp": paid / n, "hit": hits / n, "jackpot_1_in": int(n / maxi(jps, 1))}


## The odds lab: n spins at a mix of bets through the same roll/pay code, with the progressive pot.
## Returns {rtp (table + jackpot), base, hit, near, tease, jackpots, ok}.
func lab_rtp(n: int, seed_v := 777) -> Dictionary:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_v
	var pot := JACKPOT_SEED
	var bet_sum := 0
	var base := 0
	var jp_paid := 0
	var hits := 0
	var near := 0
	var tease := 0
	var jps := 0
	var top := {}
	for k in n:
		var bet: int = BETS[k % BETS.size()]
		bet_sum += bet
		pot += int(ceil(bet * JACKPOT_CUT))
		var stops := roll_stops(rng)
		var s := names_of(stops)
		var m := pays(s)
		if teases(s):
			tease += 1
		if m < 0:
			var pay := pot * bet / BETS[-1]
			jp_paid += pay
			pot = maxi(JACKPOT_SEED, pot - pay)
			jps += 1
			hits += 1
		elif m > 0:
			base += bet * m
			hits += 1
			top[m] = int(top.get(m, 0)) + 1
		elif near_miss(stops) >= 0:
			near += 1
	var rtp := float(base + jp_paid) / bet_sum
	var hit := float(hits) / n
	var ex := exact()
	var ok: bool = rtp > 0.93 and rtp < 0.985 and hit > 0.27 and hit < 0.36 and absf(float(base) / bet_sum - float(ex.rtp)) < 0.01 \
		and float(ex.rtp) + JACKPOT_CUT < 0.98 and float(ex.rtp) > 0.9
	return {"rtp": snappedf(rtp, 0.001), "base": snappedf(float(base) / bet_sum, 0.001), "exact": snappedf(float(ex.rtp), 0.0001),
		"exact_hit": snappedf(float(ex.hit), 0.001), "jackpot_rtp": snappedf(float(jp_paid) / bet_sum, 0.001), "hit": snappedf(hit, 0.001),
		"near_miss": snappedf(float(near) / n, 0.001), "tease": snappedf(float(tease) / n, 0.001), "jackpots": jps,
		"jackpot_1_in": ex.jackpot_1_in, "wins_by_mult": top, "ok": ok}


# ------------------------------------------------------------------ betting

func betting_open() -> bool:
	return true


## The pot, kept in casino/store.gd too: SMUCKO'S closes when it's empty (casino_area.gd) and the pot is the
## players' 3% cuts, so the next build starts from it (server_start), not from JACKPOT_SEED.
func set_jackpot(v: int) -> void:
	jackpot = v
	Store.jackpot = v


func _mine(pid: int) -> int:
	for i in machines.size():
		if int(machines[i].pid) == pid:
			return i
	return -1


func in_range(p) -> bool:
	var i := _mine(p.peer_id)
	return i >= 0 and not machines[i].spin and p.global_position.distance_to(_desk_at(i)) <= Buttons.REACH + 0.3


func _desk_at(i: int) -> Vector3:
	return L.slot_pos(i) + DESK


func legal(kind: String) -> bool:
	return kind == "pull"


func on_bet(pid: int, _kind: String, amount: int) -> void:
	var i := _mine(pid)
	var m: Dictionary = machines[i]
	set_jackpot(jackpot + int(ceil(amount * JACKPOT_CUT)))
	m.spin = true
	m.t = 0.0
	m.bet = amount
	m.bump = 0
	m.spinner = pid
	m.stops = roll_stops(_rng)
	if not DEMO.is_empty():   # screenshots: --slot-demo=a,b,c lands the next spin on those stops
		m.stops = DEMO.duplicate()
		DEMO.clear()
	m.syms = names_of(m.stops)
	st.spins += 1
	st.bet += amount
	bcast("_c_spin", [i, pack(m.stops), amount])


## Machine i is yours (your first press on a free machine takes it; one machine at a time).
func _claim(i: int, pid: int) -> void:
	var m: Dictionary = machines[i]
	if int(m.pid) == pid:
		return
	var old := _mine(pid)
	if old >= 0:
		_release(old)
	m.pid = pid
	bcast("_c_owner", [i, pid])


## The machine is free again.
func _release(i: int, quiet := false) -> void:
	machines[i].pid = 0
	if not quiet:
		bcast("_c_owner", [i, 0])


## Machine buttons: "m<i>.<key>" (keypad), "m<i>.spin", "m<i>.lever".
static func _split(bid: String) -> Array:
	var dot := bid.find(".")
	if not bid.begins_with("m") or dot < 2 or not bid.substr(1, dot - 1).is_valid_int():
		return [-1, ""]
	return [int(bid.substr(1, dot - 1)), bid.substr(dot + 1)]


func owner_of(place: String) -> int:
	var i: int = _split(place + ".x")[0]
	return int(machines[i].pid) if i >= 0 and i < machines.size() else 0


func button_enabled(pid: int, bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0 or i >= machines.size():
		return false
	var m: Dictionary = machines[i]
	if int(m.pid) != 0 and int(m.pid) != pid:
		return false   # someone else's machine: hands off
	return not (sp[1] in ["spin", "lever"] and m.spin)


func on_button(pid: int, bid: String) -> void:
	var sp := _split(bid)
	var i: int = sp[0]
	var m: Dictionary = machines[i]
	var kp = kps[i]
	_claim(i, pid)
	if kp.handles(bid):
		kp.on_key(pid, bid, chips(pid))
		return
	if m.spin:
		return
	if not kp.ok(pid, chips(pid)):
		if kp.value(pid) > chips(pid) and kp.value(pid) >= MIN_BET:
			kp.flash(pid, "NOT ENOUGH CHIPS")
			casino.pity_check(pid)
		else:
			kp.flash(pid, "BET %d-%d" % [MIN_BET, MAX_BET])
		return
	var miss: bool = casino.bar != null and casino.bar.level_of(pid) >= 3 and randf() < 0.25
	if miss:   # drunk: misses the button
		bcast("_c_fumble", [i])
		return
	var err: String = casino.try_bet(pid, id, "pull", kp.value(pid))
	kp.used(pid)
	if err == "balance":
		kp.flash(pid, "NOT ENOUGH CHIPS")
		casino.pity_check(pid)


func tick(dt: float) -> void:
	for i in machines.size():
		var m: Dictionary = machines[i]
		if m.spin:
			m.t = float(m.t) + dt
			if m.t >= stop_at(2, m.syms):
				_resolve(i)
		if int(m.pid) != 0:   # walked away (or gone): the machine is free
			var p = game.players_by_peer.get(int(m.pid))
			if p == null or not is_instance_valid(p) or not casino.is_inside(p) or p.global_position.distance_to(_desk_at(i)) > Buttons.REACH + 0.5:
				_release(i)
	_tick_spray()


func _resolve(i: int) -> void:
	var m: Dictionary = machines[i]
	m.spin = false
	var pid := int(m.spinner)
	var bet := int(m.bet)
	var mult := pays(m.syms)
	var p = game.players_by_peer.get(pid)
	var nm: String = p.pname if p != null and is_instance_valid(p) else mode.pname_of(pid)
	if mult == -1:
		st.jackpots += 1
		var pay := jackpot * bet / MAX_BET
		set_jackpot(maxi(JACKPOT_SEED, jackpot - pay))
		var direct := int(pay * (1.0 - SPRAY))
		casino.settle(id, pid, bet, direct, true)
		st.paid += pay
		_spray_out(i, pay - direct, pid)
		casino.pop(-1, L.slot_pos(i) + Vector3.UP * 2.6, "JACKPOT!", casino.POP_GOLD, 2.0)   # (the win effect has the number; some of it is on the floor)
		casino._callout_t = 0.0
		callout("%s hit the JACKPOT: %s" % [nm, Chips.fmt(pay)])
		_jp_sent = -1
		return
	casino.settle(id, pid, bet, bet * mult, false)
	st.paid += bet * mult
	if mult >= 15:
		callout("%s won %s chips on the slots (%dx)!" % [nm, Chips.fmt(bet * mult), mult])
	if casino.chips_of(pid) < MIN_BET:
		casino.pity_check(pid)


func _spray_out(i: int, chips: int, pid: int) -> void:
	var each := maxi(1, chips / SPRAY_N)
	var left := chips
	var o := L.slot_pos(i) - L.C
	for k in SPRAY_N:
		var v := each if k < SPRAY_N - 1 else left
		left -= v
		var a := _rng.randf_range(-1.2, 1.2)
		var d := _rng.randf_range(1.5, 6.0)
		spray.append([o.x + 1.0 + cos(a) * d, clampf(o.z + sin(a) * d, -L.HALF.y + 0.5, L.HALF.y - 0.5), v, pid])
	_spray_dirty = true


## Walk over a sprayed chip to bank it (the winner only: nobody else walks off with their jackpot).
func _tick_spray() -> void:
	if not spray.is_empty() or _spray_dirty:
		for p in inside_players():
			var d: Vector3 = p.global_position - L.C
			for k in range(spray.size() - 1, -1, -1):
				var c: Array = spray[k]
				if c.size() > 3 and int(c[3]) != p.peer_id:
					continue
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


## Gone: reels already spinning stop where they were rolled and pay as usual.
func on_gone(pid: int) -> bool:
	for m in machines:
		if m.spin and int(m.spinner) == pid:
			return false
	return true


func teardown() -> void:
	# Sprayed chips the winner didn't pick up are still theirs (fair play, 2026-12-03).
	for c in spray:
		if c.size() > 3 and int(c[3]) != 0:
			casino.credit(int(c[3]), int(c[2]))
	spray.clear()
	for i in machines.size():
		if int(machines[i].pid) != 0:
			_release(i, true)   # (the lobby is going: nobody to tell)


## (A slap used to knock you off your machine, then re-roll a reel of someone's spin: gone. Since 2026-12-03 a
## player at a machine can't even be slapped: casino/fair.gd.)
func on_slap(_a, _b) -> void:
	pass


func on_join(pid: int) -> void:
	to_peer(pid, "_c_jp", [jackpot])
	to_peer(pid, "_c_spray", [spray.duplicate(true)])
	for i in machines.size():
		if int(machines[i].pid) != 0:
			to_peer(pid, "_c_owner", [i, int(machines[i].pid)])


# ------------------------------------------------------------------ client: the machine

## One machine (faces +X, origin on the floor at the cabinet's centre). Swappable for a bought model via
## layout.gd MODELS["slot_machine"]; the reels, lever and lights are built on top either way.
func _build_machine(i: int) -> Dictionary:
	var col: Color = COLS[i]
	var root: Node3D = roots[i]
	L.visual(root, "slot_machine", Transform3D(), _cabinet.bind(col))
	var mc := {"root": root, "reels": [], "pos": [0.0, 0.0, 0.0], "anim": {}, "bet": START_BET, "fx": {}}
	# Reels: a cream drum each, with 4 symbol slots that ride round it (only 3 show in the window)
	for r in 3:
		var drum := Node3D.new()
		drum.position = DRUM + Vector3(0, 0, REEL_Z[r])
		root.add_child(drum)
		Build.box(root, Vector3(0.02, 0.62, 0.3), Vector3(DRUM.x + R - 0.05, DRUM.y, REEL_Z[r]), Color(0.2, 0.15, 0.18), Vector3.ZERO, false)
		var slots: Array = []
		for k in 4:
			var sl := Node3D.new()
			drum.add_child(sl)
			var tile := MeshInstance3D.new()
			var bm := BoxMesh.new()
			bm.size = Vector3(0.012, 0.198, 0.29)
			tile.mesh = bm
			tile.position = Vector3(-0.012, 0, 0)
			sl.add_child(tile)
			var syms: Array = []
			for s in SYMS.size():
				syms.append(_symbol(sl, s))
			slots.append({"node": sl, "tile": tile, "syms": syms, "shown": -1})
		mc.reels.append({"drum": drum, "slots": slots})
		mc.pos[r] = float((i * 7 + r * 3) % N)
		_draw_reel(mc, r, mc.pos[r])
	# The window frame (the drums sit behind it), the payline, the bulbs
	var fx := 0.4
	Build.box(root, Vector3(0.06, 0.1, 1.12), Vector3(fx, 1.67, 0), col.darkened(0.45), Vector3.ZERO, false)
	Build.box(root, Vector3(0.06, 0.16, 1.12), Vector3(fx, 0.94, 0), col.darkened(0.45), Vector3.ZERO, false)
	for z in [-0.515, 0.515]:
		Build.box(root, Vector3(0.06, 0.62, 0.09), Vector3(fx, 1.32, z), col.darkened(0.45), Vector3.ZERO, false)
	for z in [-0.16, 0.16]:
		Build.box(root, Vector3(0.05, 0.62, 0.022), Vector3(fx - 0.01, 1.32, z), Color(0.15, 0.1, 0.12), Vector3.ZERO, false)
	var line := L.glow(root, Vector3(0.012, 0.014, 0.96), Vector3(fx - 0.02, 1.32, 0), Color(1, 0.2, 0.15), 1.0)
	line.material_override = _line_off
	for z in [-0.5, 0.5]:   # payline arrows
		var ar := L.glow(root, Vector3(0.03, 0.07, 0.04), Vector3(fx + 0.02, 1.32, z), Color(1, 0.2, 0.15), 1.0)
		ar.rotation_degrees.x = 45.0
		ar.material_override = _line_off
	mc["line"] = line
	# A ring of bulbs right round the reels and the paytable, in order, so a chase runs round it
	var bulbs: Array = []
	var corners := [Vector2(-0.575, 1.0), Vector2(-0.575, 2.37), Vector2(0.575, 2.37), Vector2(0.575, 1.0)]
	for e in 4:
		var a: Vector2 = corners[e]
		var b2: Vector2 = corners[(e + 1) % 4]
		var n := int(round(a.distance_to(b2) / 0.115))
		for k in n:
			var q := a.lerp(b2, float(k) / n)
			var b := L.glow(root, Vector3(0.03, 0.038, 0.038), Vector3(fx + 0.04, q.y, q.x), Color.WHITE, 1.0)
			b.material_override = _bulb_off
			bulbs.append(b)
	mc["bulbs"] = bulbs
	# Motion blur: a streaky strip over each reel while it spins fast
	var blurs: Array = []
	for r in 3:
		var bq := MeshInstance3D.new()
		var qm := QuadMesh.new()
		qm.size = Vector2(0.29, 0.6)
		bq.mesh = qm
		var bmat := StandardMaterial3D.new()
		bmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		bmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		bmat.albedo_texture = _blur_tex()
		bmat.albedo_color = Color(1, 1, 1, 0)
		bmat.uv1_scale = Vector3(1, 1.5, 1)
		bq.material_override = bmat
		bq.rotation_degrees.y = 90
		bq.position = Vector3(fx + 0.02, 1.32, REEL_Z[r])
		bq.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		bq.visible = false
		root.add_child(bq)
		blurs.append(bq)
	mc["blurs"] = blurs
	# The WIN read-out on the frame over the reels (the bet is on the console's LED)
	mc["win_l"] = _led(root, "", Vector3(fx + 0.04, 1.67, 0), Color(0.5, 1, 0.5))
	# The lever on the right (its ball is a machine button: _console)
	var lever := Node3D.new()
	lever.position = LEVER
	root.add_child(lever)
	Build.cyl(root, 0.07, 0.2, LEVER + Vector3(0, 0, 0.1), Color(0.75, 0.75, 0.8), Vector3(90, 0, 0), false)
	Build.cyl(lever, 0.028, 0.6, Vector3(0, 0.3, 0), Color(0.82, 0.82, 0.86), Vector3.ZERO, false)
	var ball := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.085
	sm.height = 0.17
	ball.mesh = sm
	ball.material_override = Build.mat(Color(0.9, 0.12, 0.12))
	ball.position = Vector3(0, 0.62, 0)
	lever.add_child(ball)
	mc["lever"] = lever
	# The paytable (top glass), in chips at the current bet
	mc["pay"] = _paytable(root)
	_fill_paytable(mc)
	# The beacon on top: a dome with a reflector inside that spins (and throws light round the room) on a big win
	Build.cyl(root, 0.13, 0.06, Vector3(0, 2.43, 0), Color(0.75, 0.75, 0.8), Vector3.ZERO, false)
	var top := MeshInstance3D.new()
	var ts := SphereMesh.new()
	ts.radius = 0.12
	ts.height = 0.24
	top.mesh = ts
	top.material_override = L.glow_mat(col.lightened(0.3), 1.0)
	top.position = Vector3(0, 2.5, 0)
	root.add_child(top)
	mc["top"] = top
	mc["top_on"] = L.glow_mat(Color(1, 0.55, 0.15), 4.0)
	mc["top_off"] = top.material_override
	var spin := Node3D.new()
	spin.position = Vector3(0, 2.5, 0)
	root.add_child(spin)
	var paddle := L.glow(spin, Vector3(0.02, 0.16, 0.2), Vector3(-0.05, 0, 0), Color(1, 1, 0.8), 6.0)
	paddle.visible = false
	var beam := SpotLight3D.new()
	beam.light_color = Color(1, 0.6, 0.2)
	beam.light_energy = 6.0
	beam.spot_range = 9.0
	beam.spot_angle = 18.0
	beam.rotation_degrees.y = 90   # shines along +X, then the node spins it round
	beam.visible = false
	spin.add_child(beam)
	mc["beacon"] = spin
	mc["beam"] = beam
	mc["paddle"] = paddle
	# A warm glow that washes over the player on a win
	var glow := OmniLight3D.new()
	glow.light_color = Color(1, 0.8, 0.4)
	glow.omni_range = 3.0
	glow.light_energy = 0.0
	glow.position = Vector3(0.9, 1.6, 0)
	glow.visible = false
	root.add_child(glow)
	mc["glow"] = glow
	# Pop-up text over the machine (wins, SO CLOSE, BUMPED)
	var pop := Build.label(root, "", Vector3(0.65, 2.0, 0), 72, Color(1, 0.9, 0.3))
	pop.pixel_size = 0.0034
	pop.outline_size = 18
	pop.outline_modulate = Color(0.25, 0.08, 0.0)
	pop.no_depth_test = true
	pop.render_priority = 5
	mc["pop"] = pop
	return mc


## The cabinet from simple shapes (the placeholder L.visual uses when no model is set).
static func _cabinet(root: Node3D, col: Color) -> void:
	Build.box(root, Vector3(0.8, 0.88, 1.12), Vector3(0, 0.44, 0), col.darkened(0.25), Vector3.ZERO, false)
	Build.box(root, Vector3(0.9, 0.62, 0.08), Vector3(-0.05, 1.32, -0.56), col, Vector3.ZERO, false)
	Build.box(root, Vector3(0.9, 0.62, 0.08), Vector3(-0.05, 1.32, 0.56), col, Vector3.ZERO, false)
	Build.box(root, Vector3(0.12, 0.62, 1.12), Vector3(-0.44, 1.32, 0), Color(0.12, 0.08, 0.1), Vector3.ZERO, false)
	Build.box(root, Vector3(0.9, 0.7, 1.2), Vector3(-0.05, 2.0, 0), col, Vector3.ZERO, false)
	Build.box(root, Vector3(0.02, 0.6, 1.06), Vector3(0.405, 2.0, 0), Color(0.1, 0.06, 0.12), Vector3.ZERO, false)
	Build.box(root, Vector3(0.92, 0.08, 1.24), Vector3(-0.05, 2.36, 0), col.darkened(0.35), Vector3.ZERO, false)
	Build.box(root, Vector3(0.02, 0.16, 1.0), Vector3(0.425, 0.6, 0), Color(0.1, 0.06, 0.12), Vector3.ZERO, false)


## One symbol model on a reel slot, turned to read from the front (hidden until shown).
func _symbol(parent: Node3D, s: int) -> Node3D:
	var pose: Array = POSE[s]
	var tilt := Node3D.new()
	tilt.position = Vector3(0.05, 0, 0)
	tilt.rotation_degrees.z = float(pose[1])
	parent.add_child(tilt)
	var yaw := Node3D.new()
	yaw.rotation_degrees.y = float(pose[0])
	tilt.add_child(yaw)
	var size := Models.size_of(MODEL[s])
	var fit := float(pose[2])
	var h := 0.0
	if size.x > 0.0:
		h = size.y * fit / maxf(size.x, maxf(size.y, size.z))
	var m := Models.place(yaw, MODEL[s], Vector3(0, -h * 0.5, 0), Vector3.ONE * fit)
	if s == TOILET and m != null:
		var gold := StandardMaterial3D.new()
		gold.albedo_color = Color(1.0, 0.78, 0.2)
		gold.metallic = 0.6
		gold.roughness = 0.3
		gold.emission_enabled = true
		gold.emission = Color(1.0, 0.7, 0.15)
		gold.emission_energy_multiplier = 0.35
		for mi in m.find_children("*", "MeshInstance3D", true, false):
			(mi as MeshInstance3D).material_override = gold
	tilt.visible = false
	return tilt


func _led(root: Node3D, text: String, pos: Vector3, c: Color) -> Label3D:
	var l := Build.label(root, text, pos, 40, c, false)
	l.rotation_degrees.y = 90
	l.pixel_size = 0.0025
	l.outline_size = 0
	l.double_sided = false
	l.font_size = 40
	return l


const PAY_ROWS := [[TOILET, "3 GOLDEN TOILETS"], [CAKE, "3 CAKES"], [BURGER, "3 BURGERS"], [HOTDOG, "3 HOT DOGS"],
	[PIE, "3 PIES"], [DONUT, "3 DONUTS"], [HOTDOG, "ANY 2 HOT DOGS"], [HOTDOG, "ANY HOT DOG"]]


func _paytable(root: Node3D) -> Array:
	var out: Array = []
	var x := 0.42
	var head := Build.label(root, "PAYS", Vector3(x, 2.25, 0), 30, Color(1, 0.95, 0.7), false)
	head.rotation_degrees.y = 90
	head.pixel_size = 0.0022
	head.outline_size = 0
	head.double_sided = false
	out.append(head)
	for k in PAY_ROWS.size():
		var y := 2.17 - k * 0.058
		var s: int = PAY_ROWS[k][0]
		var c: Color = TILE[s].lightened(0.15)
		var name_l := Build.label(root, PAY_ROWS[k][1], Vector3(x, y, 0.46), 26, c, false)
		name_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT
		var pay_l := Build.label(root, "", Vector3(x, y, -0.46), 26, Color(1, 1, 0.85) if k > 0 else Color(1, 0.85, 0.25), false)
		pay_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		for l in [name_l, pay_l]:
			l.rotation_degrees.y = 90
			l.pixel_size = 0.0022
			l.outline_size = 0
			l.double_sided = false
		out.append(pay_l)
	return out


func _fill_paytable(mc: Dictionary) -> void:
	var bet := int(mc.bet)
	var ls: Array = mc.pay
	(ls[0] as Label3D).text = "PAYS  (bet %d)" % bet
	for k in PAY_ROWS.size():
		var x := int(THREE[PAY_ROWS[k][0]]) if k < 6 else int(DOGS[8 - k])
		(ls[k + 1] as Label3D).text = Chips.fmt(_jp_n * bet / MAX_BET) if x < 0 else Chips.fmt(bet * x)


## Put reel r at strip position p (symbol j sits STEP*(j - p) degrees above the payline).
func _draw_reel(mc: Dictionary, r: int, p: float) -> void:
	var base := floori(p)
	var slots: Array = mc.reels[r].slots
	for k in 4:
		var j := base - 1 + k
		var th := deg_to_rad((j - p) * STEP)
		var sl: Dictionary = slots[k]
		var n: Node3D = sl.node
		n.position = Vector3(R * cos(th), R * sin(th), 0)
		n.rotation.z = th
		n.visible = absf(j - p) < 1.6   # (beyond that it's behind the frame)
		var s := sym(r, j)
		if int(sl.shown) != s:
			if int(sl.shown) >= 0:
				(sl.syms[sl.shown] as Node3D).visible = false
			(sl.syms[s] as Node3D).visible = true
			(sl.tile as MeshInstance3D).material_override = _tile_m[s]
			sl.shown = s


## Motion blur on a fast reel: a streaky strip over the window and the symbols stretched along the spin.
func _blur(mc: Dictionary, r: int, p: float, speed: float) -> void:
	var k := clampf((speed - 5.0) / 7.0, 0.0, 1.0)
	var bq: MeshInstance3D = mc.blurs[r]
	bq.visible = k > 0.01
	var bm := bq.material_override as StandardMaterial3D
	bm.albedo_color.a = 0.8 * k
	bm.uv1_offset.y = -p / 6.0
	bm.uv1_scale = Vector3(1, 0.5, 1)
	for sl in mc.reels[r].slots:
		(sl.node as Node3D).scale = Vector3(1, 1.0 + 0.7 * k, 1)


static var _blur_t: ImageTexture = null
## Vertical streaks in the reel-strip colours (6 bands, tiles vertically). Made once, in memory.
static func _blur_tex() -> Texture2D:
	if _blur_t != null:
		return _blur_t
	var img := Image.create(16, 192, false, Image.FORMAT_RGBA8)
	for y in 192:
		var f := y / 32.0
		var c: Color = (TILE[int(f) % 6] as Color).lerp(TILE[(int(f) + 1) % 6], smoothstep(0.35, 1.0, fposmod(f, 1.0)))
		for x in 16:
			var v := 0.78 + 0.22 * sin(x * 1.9 + sin(y * 0.11) * 2.0)
			img.set_pixel(x, y, Color(c.r * v, c.g * v, c.b * v, 0.92))
	_blur_t = ImageTexture.create_from_image(img)
	return _blur_t


## Distance (in symbols) reel r still travels with `s` seconds to go before it lands.
static func _rem(r: int, s: float, tease: bool) -> float:
	if r == 2 and tease:
		return CRAWL * s if s <= CRAWL_T else CRAWL * CRAWL_T + SPEED * (s - CRAWL_T)
	return SPEED * s


## Where reel r is t seconds into the spin (continuous from where it stood, landing on its stop with a bounce).
static func reel_p(a: Dictionary, r: int, t: float) -> float:
	var T := stop_at(r, a.names)
	var fin := float(a.stops[r])
	if t >= T:
		var u := t - T
		return fin + (0.0 if u > 0.6 else 0.22 * exp(-9.0 * u) * sin(u * 20.0))
	var old: float = a.old[r]
	var tz := teases(a.names)
	var whole := _rem(r, T, tz)
	var d := fposmod(fin - old - whole, float(N))
	var p := old + whole + d - _rem(r, T - t, tz)
	if t < 0.3:
		p -= d * pow(1.0 - t / 0.3, 2.0)
	return p


@rpc("authority", "call_remote", "reliable")
func _c_spin(i: int, code: int, bet: int) -> void:
	if i >= _mc.size():
		return
	var mc: Dictionary = _mc[i]
	var stops := unpack(code)
	var old: Array = []
	for r in 3:
		old.append(fposmod(float(mc.pos[r]), float(N)))
	mc.anim = {"t": 0.0, "stops": stops, "names": names_of(stops), "old": old, "done": [false, false, false], "bet": bet,
		"tick": -1, "over": false}
	mc.bet = bet
	_fill_paytable(mc)
	_end_fx(mc)
	(mc.win_l as Label3D).text = ""
	var at: Vector3 = (mc.root as Node3D).global_position
	AudioS.at("slot_lever", at + Vector3(0.4, 1.3, -0.6), 0.9, 1.0)
	AudioS.at("slot_spin", at + Vector3(0.4, 1.3, 0), 0.8, 1.0)
	var lv: Node3D = mc.lever
	var tw := lv.create_tween()
	tw.tween_property(lv, "rotation_degrees:z", -95.0, 0.12).set_ease(Tween.EASE_OUT)
	tw.tween_property(lv, "rotation_degrees:z", 0.0, 0.45).set_trans(Tween.TRANS_ELASTIC).set_ease(Tween.EASE_OUT)


@rpc("authority", "call_remote", "reliable")
func _c_bump(i: int, r: int, stop: int, who: String) -> void:
	if i >= _mc.size():
		return
	var mc: Dictionary = _mc[i]
	var a: Dictionary = mc.anim
	if not a.is_empty() and not bool(a.over):
		a.stops[r] = stop
		a.names = names_of(a.stops)
	_pop(mc, "BUMPED BY %s!" % who.to_upper(), Color(1, 0.55, 0.4), 0.7, 1.6)
	var root: Node3D = mc.root
	var base := L.slot_pos(i)
	var tw := root.create_tween()
	tw.tween_property(root, "position", base + Vector3(0, 0, 0.06), 0.05)
	tw.tween_property(root, "position", base + Vector3(0, 0, -0.05), 0.07)
	tw.tween_property(root, "position", base, 0.08)
	AudioS.at("clunk", root.global_position + Vector3(0.4, 1.2, 0), 1.2, 0.7)


@rpc("authority", "call_remote", "reliable")
func _c_fumble(i: int) -> void:
	if i < _mc.size():
		_pop(_mc[i], "MISSED!", Color(0.8, 0.8, 0.8), 0.6, 1.0)


@rpc("authority", "call_remote", "reliable")
func _c_owner(i: int, pid: int) -> void:
	if i < _owner.size():
		_owner[i] = pid
		var kp = kps[i]
		kp.status = "IN USE" if pid != 0 and pid != Net.my_id() else ""
		kp.status_col = Color(1, 0.6, 0.3)
		kp.redraw(btn._my_chips())


@rpc("authority", "call_remote", "reliable")
func _c_jp(n: int) -> void:
	_jp_n = n
	if _jp_l != null:
		_jp_l.text = "JACKPOT %s" % Chips.fmt(n)
	for mc in _mc:
		_fill_paytable(mc)


@rpc("authority", "call_remote", "reliable")
func _c_spray(lst: Array) -> void:
	_spray_c = lst


func _process(dt: float) -> void:
	if Net.dedicated or _mc.is_empty():
		return
	_chase += dt
	for i in _mc.size():
		var mc: Dictionary = _mc[i]
		var a: Dictionary = mc.anim
		var fxd: Dictionary = mc.fx
		var want := int(kps[i].shown)   # (the paytable follows the bet I'm typing, between spins)
		if a.is_empty() and want >= MIN_BET and want != int(mc.bet) and int(_owner[i]) in [0, Net.my_id()]:
			mc.bet = want
			_fill_paytable(mc)
		if not a.is_empty():
			_animate(mc, a, dt)
		_lights(mc, a, fxd, dt, i)
		if not fxd.is_empty():
			fxd.t = float(fxd.t) - dt
			var k := int(fxd.lvl)
			for r in fxd.win:   # the winning symbols bounce
				var sl: Node3D = mc.reels[r].slots[1].node
				sl.scale = Vector3.ONE * (1.0 + 0.18 * absf(sin(_chase * (9.0 + k * 2.0))))
			if float(fxd.t) <= 0.0:
				_end_fx(mc)
	if _spray_mm != null:
		var mm := _spray_mm.multimesh
		mm.visible_instance_count = mini(_spray_c.size(), SPRAY_N)
		for k in mm.visible_instance_count:
			var c: Array = _spray_c[k]
			mm.set_instance_transform(k, Transform3D(Basis(Vector3.UP, k * 0.7), L.at(Vector3(float(c[0]), 0.03 + 0.02 * sin(Time.get_ticks_msec() * 0.005 + k), float(c[1])))))


func _animate(mc: Dictionary, a: Dictionary, dt: float) -> void:
	a.t = float(a.t) + dt
	var t: float = a.t
	var at: Vector3 = (mc.root as Node3D).global_position
	for r in 3:
		var p := reel_p(a, r, t)
		var speed := absf(p - float(mc.pos[r])) / maxf(dt, 0.001)
		mc.pos[r] = p
		_draw_reel(mc, r, p)
		_blur(mc, r, p, speed)
		var T := stop_at(r, a.names)
		if t >= T and not a.done[r]:
			a.done[r] = true
			AudioS.at("slot_stop", at + Vector3(0.4, 1.3, REEL_Z[r]), 0.8, 1.0 + 0.08 * r)
			if r == 1 and teases(a.names):
				_pop(mc, "COME ON...", Color(1, 0.9, 0.5), 0.5, 1.2)
		elif r == 2 and t < T and teases(a.names) and T - t < CRAWL_T:
			var f := floori(p)
			if f != int(a.tick):   # the tease: a tick per symbol, rising
				a.tick = f
				AudioS.at("tick", at + Vector3(0.4, 1.3, REEL_Z[r]), 0.8, 1.0 + (1.0 - (T - t) / CRAWL_T) * 0.6)
	if not bool(a.over) and a.done[2]:
		a.over = true
		_result(mc, a)
	if t > stop_at(2, a.names) + 0.7:
		mc.anim = {}


## The reels have landed: show what happened.
func _result(mc: Dictionary, a: Dictionary) -> void:
	var s: Array = a.names
	var m := pays(s)
	var bet := int(a.bet)
	var at: Vector3 = (mc.root as Node3D).global_position
	if m == 0:
		var nm := near_miss(a.stops)
		if nm >= 0:
			_pop(mc, "SO CLOSE!", Color(1, 0.6, 0.3), 0.8, 1.4)
			AudioS.at("trombone", at + Vector3(0.4, 1.6, 0), 0.7 if nm >= CAKE else 0.4, 1.0)
		return
	var win: Array = []
	for r in 3:
		if m < 0 or (s[0] == s[1] and s[1] == s[2]) or s[r] == SYMS[HOTDOG]:
			win.append(r)
	var amount := bet * m if m > 0 else _jp_n * bet / MAX_BET
	var lvl := 3 if m < 0 else (2 if m >= 15 else (1 if m >= 5 else 0))
	mc.fx = {"t": [1.4, 2.2, 3.5, 6.0][lvl], "lvl": lvl, "win": win}
	(mc.win_l as Label3D).text = "WIN %s" % Chips.fmt(amount)
	var mi := _mc.find(mc)
	if mi >= 0 and multiplayer.has_multiplayer_peer() and int(_owner[mi]) == Net.my_id():
		kps[mi]._flash_now("WIN %s" % Chips.fmt(amount), Color(0.5, 1.0, 0.45), 2.5)
		kps[mi].redraw(btn._my_chips())
	var txt := Chips.fmt(amount)   # (what it paid: "WIN 125"; the floating number is what you gained, "+100")
	match lvl:
		0:
			_pop(mc, txt, Color(1, 0.95, 0.5), 0.65, 1.3)
			AudioS.at("slot_win", at + Vector3(0.4, 1.6, 0), 0.9, 1.0)
		1:
			_pop(mc, "WIN!  " + txt, Color(1, 0.9, 0.3), 0.85, 2.0)
			AudioS.at("slot_win", at + Vector3(0.4, 1.6, 0), 1.0, 1.0)
			AudioS.at("slot_coins", at + Vector3(0.5, 0.9, 0), 0.9, 1.0)
			AudioS.at("jingle", at + Vector3(0.4, 1.8, 0), 0.7, 1.0)
		2:
			_pop(mc, "BIG WIN!\n" + txt, Color(1, 0.85, 0.2), 1.1, 3.2)
			AudioS.at("slot_bigwin", at + Vector3(0.4, 2.0, 0), 1.3, 1.0)
			AudioS.at("bell", at + Vector3(0.4, 2.4, 0), 1.0, 1.0)
			AudioS.at("slot_coins", at + Vector3(0.5, 0.9, 0), 1.2, 1.0)
		3:
			_pop(mc, "JACKPOT!!!\n" + txt, Color(1, 0.8, 0.1), 1.4, 5.5)
			AudioS.at("slot_bigwin", at + Vector3(0.4, 2.0, 0), 1.8, 0.9)
			AudioS.at("bell", at + Vector3(0.4, 2.4, 0), 1.6, 1.0)
			AudioS.at("announce_big", at + Vector3(0.4, 2.0, 0), 1.4, 1.0)
			AudioS.at("slot_coins", at + Vector3(0.5, 0.9, 0), 1.6, 0.9)
	_coins(mc, [0.15, 0.4, 1.0, 1.0][lvl], lvl)


## Pop a line of text over the machine: it springs up, floats, fades.
func _pop(mc: Dictionary, text: String, c: Color, size: float, life: float) -> void:
	var l: Label3D = mc.pop
	if l.has_meta("tw"):
		var old: Tween = l.get_meta("tw")
		if old != null and old.is_valid():
			old.kill()
	l.text = text
	l.modulate = c
	l.outline_modulate = Color(c.r * 0.25, c.g * 0.12, 0.0, 1.0)
	# Over the machine for onlookers; on my own machine its camera (focus_xf) cuts off everything above ~1.9 m,
	# so the pop comes up over the top row of the reels instead (2026-12-03: WIN 125 was off the top of the screen).
	var mi := _mc.find(mc)
	var mine: bool = mi >= 0 and multiplayer.has_multiplayer_peer() and int(_owner[mi]) == Net.my_id() and btn.engaged(id)
	var y0 := 1.5 if mine else 2.0
	l.position = Vector3(0.7 if mine else 0.65, y0, 0)
	if mine:
		size *= 0.42   # (a metre from the camera)
	l.scale = Vector3.ONE * 0.2 * size
	var tw := l.create_tween()
	tw.tween_property(l, "scale", Vector3.ONE * size * 1.2, 0.16).set_ease(Tween.EASE_OUT)
	tw.tween_property(l, "scale", Vector3.ONE * size, 0.12)
	tw.parallel().tween_property(l, "position:y", y0 + 0.22, life).set_ease(Tween.EASE_OUT)
	tw.tween_property(l, "modulate:a", 0.0, 0.35)
	l.set_meta("tw", tw)


## A burst of gold coins out of the machine toward the player (lvl 2+: a fountain that keeps going).
func _coins(mc: Dictionary, ratio: float, lvl: int) -> void:
	var p: GPUParticles3D = mc.get("coins")
	if p == null:
		p = Fx.emitter({"amount": 70, "life": 1.3, "vel": [2.2, 4.2], "dir": Vector3(0.7, 1.0, 0).normalized(), "spread": 28.0,
			"grav": Vector3(0, -9.8, 0), "scale": [0.8, 1.2], "one_shot": true, "burst": 0.85, "box": Vector3(0.05, 0.05, 0.35)})
		var coin := CylinderMesh.new()
		coin.top_radius = 0.045
		coin.bottom_radius = 0.045
		coin.height = 0.012
		coin.radial_segments = 10
		coin.rings = 1
		coin.material = L.glow_mat(Color(1.0, 0.78, 0.2), 1.3)
		p.draw_pass_1 = coin
		p.position = Vector3(0.45, 0.95, 0)
		(mc.root as Node3D).add_child(p)
		mc["coins"] = p
	p.amount_ratio = ratio
	p.one_shot = lvl < 2
	p.restart()
	p.emitting = true
	if lvl >= 2:
		get_tree().create_timer(2.0 if lvl == 2 else 4.5).timeout.connect(_stop_coins.bind(p))


func _stop_coins(p: GPUParticles3D) -> void:
	if is_instance_valid(p):
		p.emitting = false


func _end_fx(mc: Dictionary) -> void:
	var fxd: Dictionary = mc.fx
	if fxd.is_empty():
		return
	for r in fxd.win:
		(mc.reels[r].slots[1].node as Node3D).scale = Vector3.ONE
	mc.fx = {}
	var p: GPUParticles3D = mc.get("coins")
	if p != null and not p.one_shot:
		p.emitting = false


## The lights. Bulbs: a lazy chase round the ring when idle, a fast one while the reels spin, the whole ring
## flashing on a win (alternate bulbs; faster the bigger the win). The payline and the beacon dome light up on a
## win; on a big win the beacon's reflector spins and sweeps a beam round the room, and a warm glow pulses.
func _lights(mc: Dictionary, a: Dictionary, fxd: Dictionary, dt: float, i: int) -> void:
	var lvl := int(fxd.get("lvl", -1))
	var mode_k := 2 if lvl >= 0 else (1 if not a.is_empty() else 0)
	var rate: float = [2.5, 14.0, 6.0 + 3.0 * lvl][mode_k]
	var step := int(_chase * rate)
	var key := "%d/%d" % [mode_k, step]
	if str(mc.get("lk", "")) != key:
		mc["lk"] = key
		var bulbs: Array = mc.bulbs
		var n := bulbs.size()
		for k in n:
			var on := false
			match mode_k:
				0: on = (k + n - (step + i * 5) % n) % 6 < 2      # two lit, four dark, running round
				1: on = (k + n - step % n) % 3 == 0
				2: on = (step + k) % 2 == 0
			(bulbs[k] as MeshInstance3D).material_override = _bulb_on if on else _bulb_off
		var flash := mode_k == 2 and step % 2 == 0
		(mc.line as MeshInstance3D).material_override = _line_on if flash or lvl == 0 else _line_off
		(mc.top as MeshInstance3D).material_override = mc.top_on if mode_k == 2 and (lvl >= 2 or flash) else mc.top_off
	var big := lvl >= 2
	var beam: SpotLight3D = mc.beam
	if beam.visible != big:
		beam.visible = big
		(mc.paddle as Node3D).visible = big
	if big:
		(mc.beacon as Node3D).rotation.y += dt * 9.0
	var glow: OmniLight3D = mc.glow
	glow.visible = lvl >= 1
	if glow.visible:
		glow.light_energy = (0.5 + 0.6 * lvl) * (0.55 + 0.45 * sin(_chase * 14.0))


## While you play a machine (your last press was on it and you're still in reach), the camera moves to your
## eyes, a step back from the console (your own body is hidden from it: casino.gd _hide_me), framing the reels
## and the console; you still look round and aim with the crosshair.
## Walking away (or the lobby ending) gives the orbit camera back (casino.gd _cam_tick pulls this every frame).
## Where a result's number pops up (casino.gd _c_result): over that player's machine, where the room sees it. The
## seated camera looks down at the console, so for the player it's out of view and casino.gd plays the copy in front
## of their camera (2026-12-03: it used to come up just over the SPIN button: half in view, cut off at the top).
func fx_pos(pid: int) -> Vector3:
	var i := _owner.find(pid)
	if i < 0 and machines.size() == L.SLOT_N:
		for k in machines.size():
			if int(machines[k].get("spinner", 0)) == pid:
				i = k
	if i < 0:
		return Vector3.INF
	return L.slot_pos(i) + Vector3(0.4, 2.35, 0.0)


func focus_xf(_p):
	if not btn.engaged(id):
		return null
	var i: int = _split(str(btn.last_press.bid))[0]
	if i < 0 or i >= L.SLOT_N:
		return null
	var o := L.slot_pos(i)
	return {"xf": Transform3D(Basis(), o + Vector3(1.75, 1.78, 0.0)).looking_at(o + Vector3(0.5, 1.12, 0.0), Vector3.UP), "key": i}


## Client: lit = I can press it (not someone else's machine, SPIN not while the reels turn).
func button_lit(bid: String) -> bool:
	var i: int = _split(bid)[0]
	if i < 0 or i >= _owner.size():
		return false
	var own := int(_owner[i])
	if own != 0 and own != Net.my_id():
		return false
	if bid.ends_with(".spin") or bid.ends_with(".lever"):
		return i >= _mc.size() or (_mc[i].anim as Dictionary).is_empty()
	return true


# ------------------------------------------------------------------ prompts (client)
## (No card and no prompt line at the machines: the console's LED and the hover label say it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
