extends "res://scripts/lobby/casino/table.gd"
## THE BACK TABLE: drop-in no-limit Texas Hold'em for casino chips (casino.md 3.9, M5), in the free floor
## south of the slots (Layout.FREE_LO / FREE_HI). Player against player: chips move between the people at
## the table, the house takes no rake. The hand maths is the match game's (games/poker/cards.gd: ranking,
## side pots, split pots), and the betting rules are ported from games/poker/game.gd (min raise = the last
## raise, a short all-in doesn't reopen the betting, heads-up the dealer posts the small blind).
##
## An oval table with six places, each with a button console on the rail (casino/buttons.gd; the owner,
## 2026-11-29: "a table that seats up to 6... playing is interactive with buttons", no floor mats, no text
## line on the screen): a keypad (the buy-in, and raise amounts) with MIN / HALF / POT / MAX presets, an LED,
## FOLD / CHECK / CALL / RAISE / ALL IN lit only when they're legal for you, BUY IN and CASH OUT.
##   - Your first press at a console takes that place (one at a time). BUY IN puts the keypad's amount
##     (200 to 2,000) on the table as your stack; you're dealt in from the next hand.
##   - Hands start by themselves when 2+ players have chips at the table. Blinds 10 / 20, they never rise.
##     20 s to act (the LED counts down, a ring glows at your place); time out = check, or fold. Two time
##     outs in a row and you sit out (dealt out) until you press something at your console.
##   - Walking away (out of reach of your console) folds a live hand and cashes your stack back into your
##     chips; so does CASH OUT.
##   - The pot is chip stacks in the middle with its number; the dealer button moves round; the community
##     cards lie in the middle (turned to face you, on your screen); your hole cards are face up at your
##     place and face down for everyone else until the showdown, when they flip, the winning hand's name
##     goes up over the pot ("FULL HOUSE") and the chips slide to the winner.
## Money: your stack is held in the casino's escrow for this table (escrow == stack, always), so a crash,
## a disconnect or the lobby closing gives you your stack back; chips in the pot belong to the hand.
## Chip dumping (2026-12-03, fair play): free chips stay free here. A buy-in takes your cashable chips first,
## then your free ones (Chips.take_free); the stack remembers how many are free ("free"), every chip into the
## pot carries its owner's share ("ftot"), a pot pays out at the pot's share, and whatever you stand up with
## brings its free part home as chips_gift (casino.free_held follows the stacks, like the escrow). So friends
## losing their free daily 1,000s to one player on purpose give that player chips the cashier won't take.
## Bots never sit here (casino bots don't gamble friends' chips: they have no wallet), so a lone human sees
## WAITING FOR PLAYERS. Labs use lab-only players.
## Network: one compact public state on change (no hole cards in it until they're shown), and each
## player's own hole cards to them only. The turn clock is counted down on the clients.

const Cards = preload("res://games/poker/cards.gd")   # the match game's hand ranking and pots
const Card = preload("res://scripts/cards.gd")
const SEATS := 6
const SB := 10
const BB := 20
const BUY_MIN := 200
const BUY_MAX := 2000
const BUY_START := 1000
const RAKE := 0                # no rake: poker is player against player
const TURN := 20.0
const DEAL_GAP := 0.9
const RUNOUT_GAP := 1.4
const SHOW := 5.5
const SHOW_FOLD := 2.5
const BETWEEN := 2.5
const SIT_OUT_AFTER := 2       # time outs in a row

# where (casino coordinates): the free floor south of the slots, x -15..-9.5 / z 0..6.6
const PK := Vector3(-12.0, 0, 3.2)
const A := 0.85                # the felt's half width (x)...
const B := 1.45                # ...and half length (z)
const TOP := 0.92              # felt height
const ANGS := [30.0, 90.0, 150.0, 210.0, 270.0, 330.0]   # the places round the oval (0 = east)
const TILT := 32.0
const HOLE_SC := 0.9           # card scales
const BOARD_SC := 0.92
# state flags (per place)
const F_SEAT := 1
const F_LIVE := 2
const F_FOLD := 4
const F_ALLIN := 8
const F_OUT := 16
const F_NEW := 32
const F_SHOWN := 64

var quiet_push := true       # results: cashing out your stack is not a push (casino.gd _flush_results)
var occ: Array = []            # server: per place {} or {"pid", "name", "stack", "buy", "out", "to", "new"}
var hs: Array = []             # server: per place, this hand: {"pid", "live", "fold", "allin", "acted", "lock", "bet", "tot", "cards", "last", "shown"}
var claims := {}               # server: place -> pid (whose console it is)
var kps: Array = []            # every peer: each place's keypad
var stage := "wait"            # wait / between / bet / deal / runout / show
var stage_t := 0.0
var dealer := -1
var actor := -1
var act_t := 0.0
var cur_bet := 0
var min_raise := BB
var board: Array = []
var deck: Array = []
var hand_no := 0
var order: Array = []          # this hand's places from the dealer's left (who gets an odd chip)
var result := {}               # the last showdown: {"name", "desc", "won": [[place, chips]...]}
var hold_show := false         # (screenshots: the showdown stays up)
var rig := {}                  # labs / screenshots: the next hand's cards {"holes": {place: [c, c]}, "board": [5 cards]}
var audit = null               # labs: every message this table sends, [target (-1 = everyone), method, args]
var st := {"hands": 0, "showdowns": 0, "side_pots": 0, "timeouts": 0, "buyins": 0, "cashouts": 0}
var _rng := RandomNumberGenerator.new()
var _dirty := true
var _refresh := 0.0

# client
var cs := {}                   # the public state
var my_hole := {}              # {"h": hand, "i": place, "c": [cards]} (my own, from the server)
var _t_at := 0                 # when the turn clock in cs was received (msec)
var _cards := {}               # "b<k>" / "h<i>_<k>" -> Card
var _synced := false
var _view := -1                # the place the board is turned to (mine, or -1 = the open floor's side)
var _rings: Array = []
var _btn_disc: Node3D = null   # the dealer button
var _pot_pile: Node3D = null
var _pot_lbl: Label3D = null
var _plaque: Label3D = null
var _plaque2: Label3D = null
var _bets: Array = []          # per place: [pile Node3D, Label3D]
var _push: Array = []          # piles sliding to the winners
var _led_t := 0.0
var _pushed_hand := -1


func _init() -> void:
	id = "poker"
	steps = []
	bet_min = BUY_MIN
	bet_max = BUY_MAX
	limit = BUY_MAX
	for i in SEATS:
		occ.append({})
		hs.append(_blank())


static func _blank() -> Dictionary:
	return {"pid": 0, "live": false, "fold": false, "allin": false, "acted": false, "lock": false, "bet": 0, "tot": 0, "cards": [], "last": "", "shown": false, "ftot": 0}


# ------------------------------------------------------------------ geometry (casino coordinates unless said)

static func _th(i: int) -> float:
	return deg_to_rad(float(ANGS[i]))


## Out of the oval at place i (the felt edge's normal).
static func out_of(i: int) -> Vector3:
	var t := _th(i)
	return Vector3(cos(t) / A, 0, sin(t) / B).normalized()


## A point at place i, `d` metres out from the felt's edge (negative: in toward the middle). Table-relative.
static func rim(i: int, d: float) -> Vector3:
	var t := _th(i)
	return Vector3(A * cos(t), 0, B * sin(t)) + out_of(i) * d


## Where you stand to play place i (world, on the floor).
static func seat_pos(i: int) -> Vector3:
	return L.at(PK + rim(i, 0.95))


func seat_near(pos: Vector3) -> int:
	for i in SEATS:
		if ((pos - seat_pos(i)) * Vector3(1, 0, 1)).length() < 0.6 and pos.y - L.C.y < 2.0:
			return i
	return -1


## Place i's console: a slanted desk on the rail (see blackjack.gd con_frame).
static func con_frame(i: int) -> Dictionary:
	var out := out_of(i)
	var t := deg_to_rad(TILT)
	return {"c": L.at(PK + rim(i, 0.3)) + Vector3(0, 1.0, 0), "n": out * sin(t) + Vector3.UP * cos(t),
		"d": out * cos(t) - Vector3.UP * sin(t), "right": Vector3(out.z, 0, -out.x), "out": out}


static func on_con(f: Dictionary, u: float, z: float) -> Vector3:
	return (f.c as Vector3) + (f.d as Vector3) * u - (f.right as Vector3) * z


## Hole card k (0 / 1) at place i: flat, its top toward the middle, readable from the place (world).
static func hole_xf(i: int, k: int) -> Transform3D:
	var o := L.at(PK + rim(i, -0.3)) + Vector3(0, TOP + 0.006 + 0.003 * k, 0)
	var b := Basis.looking_at(-out_of(i), Vector3.UP)
	return Transform3D(b.scaled_local(Vector3.ONE * HOLE_SC), o + b.x * ((k - 0.5) * 0.13))


## The board, turned to face place `v` (-1: the open floor, east). Card k of 5 (world).
static func board_xf(k: int, v: int) -> Transform3D:
	var f := -out_of(v) if v >= 0 else Vector3(-1, 0, 0)
	var b := Basis.looking_at(f, Vector3.UP)
	return Transform3D(b.scaled_local(Vector3.ONE * BOARD_SC), L.at(PK) + Vector3(0, TOP + 0.006, 0) + f * -0.1 + b.x * ((k - 2) * 0.235))


## The pot's chips: past the board from the viewer (world).
static func pot_pos(v: int) -> Vector3:
	var f := -out_of(v) if v >= 0 else Vector3(-1, 0, 0)
	return L.at(PK) + f * 0.3 + Vector3(0, TOP, 0)


## Place i's chips in front of it this street (world).
static func bet_pos(i: int) -> Vector3:
	var o := out_of(i)
	return L.at(PK + rim(i, -0.62)) + Vector3(o.z, 0, -o.x) * 0.16 + Vector3(0, TOP, 0)


## The dealer button at place i (world).
static func button_pos(i: int) -> Vector3:
	var o := out_of(i)
	return L.at(PK + rim(i, -0.52)) - Vector3(o.z, 0, -o.x) * 0.24 + Vector3(0, TOP + 0.012, 0)


# ------------------------------------------------------------------ building (every peer)

## Place i's console. From the left: the keypad, the presets, then the LED + BUY IN (far row),
## FOLD / CHECK / CALL (middle), RAISE / ALL IN / CASH OUT (near row).
const ACTS := [
	["buyin", "BUY IN", Color(0.3, 0.85, 0.35), -0.14, -0.285, 0.1],
	["fold", "FOLD", Color(0.92, 0.22, 0.2), -0.015, -0.04, 0.095],
	["check", "CHECK", Color(0.3, 0.6, 1.0), -0.015, -0.16, 0.095],
	["call", "CALL", Color(0.35, 0.85, 0.3), -0.015, -0.28, 0.095],
	["raise", "RAISE", Color(1.0, 0.6, 0.12), 0.08, -0.04, 0.095],
	["allin", "ALL IN", Color(0.62, 0.42, 1.0), 0.08, -0.16, 0.095],
	["cashout", "CASH\nOUT", Color(0.75, 0.75, 0.7), 0.08, -0.28, 0.095]]
const PRESETS := [["xmin", "MIN", "MIN RAISE"], ["xhalf", "HALF", "HALF POT"], ["xpot", "POT", "POT RAISE"], ["xmax", "MAX", "MAX"]]


func _console(i: int) -> void:
	var f := con_frame(i)
	var n: Vector3 = f.n
	var d: Vector3 = f.d
	var right: Vector3 = f.right
	var out: Vector3 = f.out
	var yaw := rad_to_deg(atan2(-out.z, out.x))
	Build.collider(self, Vector3(0.34, 0.85, 0.34), (f.c as Vector3) + out * 0.05 - Vector3(0, 0.6, 0), yaw)
	var kp := Keypad.new(btn, self, "s%d." % i, BUY_MIN, BUY_MAX, BUY_START)
	kps.append(kp)
	kp.build_keys(self, on_con(f, -0.1, 0.36), right, d, n, 0.06, 0.068)
	for k in PRESETS.size():
		btn.add(self, "s%d.%s" % [i, PRESETS[k][0]], self, Buttons.face(on_con(f, -0.1 + k * 0.068, 0.12), n, -d), {"glyph": PRESETS[k][1],
			"label": PRESETS[k][2], "color": Keypad.PRESET_COL, "size": Vector3(0.075, 0.022, 0.055), "glyph_h": 0.021})
	kp.build_led(self, on_con(f, -0.14, -0.085) + n * 0.001, -d, n, 0.25, 0.12)
	for a in ACTS:
		btn.add(self, "s%d.%s" % [i, a[0]], self, Buttons.face(on_con(f, float(a[3]), float(a[4])), n, -d), {"glyph": a[1],
			"label": "%s BUTTON" % str(a[1]).replace("\n", " "), "color": a[2], "size": Vector3(float(a[5]), 0.04, 0.07), "glyph_h": 0.022 if str(a[1]).length() > 5 else 0.028})
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.83, 0.04, 0.42)
	top.mesh = bm
	top.material_override = Build.mat(Color(0.16, 0.1, 0.07))
	top.transform = Buttons.face((f.c as Vector3) - n * 0.02 - d * 0.02, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(0.85, 0.03, 0.025)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(on_con(f, 0.19, 0.0) - n * 0.01, n, -d)
	add_child(trim)
	var post := Build.box(self, Vector3(0.12, 0.9, 0.12), (f.c as Vector3) - Vector3(0, 0.55, 0), Color(0.3, 0.18, 0.1), Vector3.ZERO, false)
	post.rotation.y = deg_to_rad(yaw)


func build() -> void:
	L.visual(self, "poker_table", Transform3D(Basis(), L.at(PK)), _look)
	Build.collider(self, Vector3(A * 1.6, 0.9, B * 1.6), L.at(PK + Vector3(0, 0.45, 0)))
	Build.collider(self, Vector3(A * 1.95, 0.9, B * 1.1), L.at(PK + Vector3(0, 0.45, 0)))
	for i in SEATS:
		_console(i)
	if not Net.dedicated:
		for i in SEATS:
			var r := MeshInstance3D.new()
			var tm := TorusMesh.new()
			tm.inner_radius = 0.2
			tm.outer_radius = 0.235
			tm.rings = 32
			r.mesh = tm
			r.material_override = L.glow_mat(Color(1.0, 0.85, 0.25), 3.0)
			r.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			r.scale = Vector3(1.0, 0.25, 1.0)
			r.position = L.at(PK + rim(i, -0.3)) + Vector3(0, TOP + 0.004, 0)
			r.visible = false
			add_child(r)
			_rings.append(r)
			var bl := Build.label(self, "", bet_pos(i) + Vector3(0, 0.16, 0), 26, Color(1, 0.95, 0.75))
			bl.pixel_size = 0.0032
			bl.outline_size = 8
			var bp := Node3D.new()
			bp.position = bet_pos(i)
			add_child(bp)
			_bets.append([bp, bl, -1])
		_btn_disc = _dealer_button()
		_pot_pile = Node3D.new()
		add_child(_pot_pile)
		_pot_lbl = Build.label(self, "", L.at(PK) + Vector3(0, TOP + 0.3, 0), 30, Color(1, 0.92, 0.55))
		_pot_lbl.pixel_size = 0.0036
		_pot_lbl.outline_size = 10
		_plaque = Build.label(self, "", L.at(PK) + Vector3(0, TOP + 0.85, 0), 64, Color(1, 0.85, 0.25))
		_plaque.pixel_size = 0.0042
		_plaque.outline_size = 14
		_plaque.outline_modulate = Color(0.25, 0.05, 0.05)
		_plaque2 = Build.label(self, "", L.at(PK) + Vector3(0, TOP + 0.62, 0), 34, Color(1, 1, 0.92))
		_plaque2.pixel_size = 0.0036
		_plaque2.outline_size = 10
		# the name and the stakes in neon on the wall (2026-11-29: no rules plaques on the felt; the rules are on the {scores} card)
		L.neon(self, "POKER", L.at(Vector3(-14.82, 2.45, PK.z)), 80, Color(0.35, 1.0, 0.5), 90.0)
		L.neon(self, "NO-LIMIT HOLD'EM  ·  %d / %d" % [SB, BB], L.at(Vector3(-14.82, 1.95, PK.z)), 34, Color(1.0, 0.85, 0.4), 90.0)
		if DisplayServer.get_name() != "headless":
			var lamp := OmniLight3D.new()
			lamp.position = L.at(PK + Vector3(0, 2.4, 0))
			lamp.light_color = Color(1, 0.88, 0.7)
			lamp.light_energy = 1.6
			lamp.omni_range = 3.6
			lamp.shadow_enabled = false
			add_child(lamp)
		set_process(true)


## Placeholder table (Layout.MODELS["poker_table"] would replace it): an oval of felt on a padded rail,
## origin = the table centre on the floor.
func _look(root: Node3D) -> void:
	var felt := Build.cyl(root, 1.0, 0.06, Vector3(0, TOP - 0.03, 0), L.FELT.darkened(0.1), Vector3.ZERO, false)
	felt.scale = Vector3(A, 1, B)
	var wood := Build.cyl(root, 1.0, 0.08, Vector3(0, TOP - 0.07, 0), Color(0.4, 0.22, 0.12), Vector3.ZERO, false)
	wood.scale = Vector3(A + 0.2, 1, B + 0.2)
	if not Net.dedicated:
		var rail := MeshInstance3D.new()   # the padded rail round the felt
		var tm := TorusMesh.new()
		tm.inner_radius = 1.0
		tm.outer_radius = 1.16
		tm.rings = 48
		tm.ring_segments = 12
		rail.mesh = tm
		rail.material_override = Build.mat(Color(0.2, 0.08, 0.07))
		rail.scale = Vector3((A + 0.1) / 1.08, 0.5, (B + 0.1) / 1.08)
		rail.position = Vector3(0, TOP + 0.01, 0)
		root.add_child(rail)
	var base := Build.cyl(root, 1.0, TOP - 0.12, Vector3(0, (TOP - 0.12) * 0.5, 0), Color(0.25, 0.15, 0.09), Vector3.ZERO, false)
	base.scale = Vector3(A * 0.55, 1, B * 0.6)
	var line := Build.cyl(root, 1.0, 0.004, Vector3(0, TOP + 0.001, 0), L.BRASS, Vector3.ZERO, false)   # the betting line
	line.scale = Vector3(A - 0.42, 1, B - 0.42)
	var inner := Build.cyl(root, 1.0, 0.004, Vector3(0, TOP + 0.002, 0), L.FELT.darkened(0.1), Vector3.ZERO, false)
	inner.scale = Vector3(A - 0.44, 1, B - 0.44)


func _dealer_button() -> Node3D:
	var n := Node3D.new()
	add_child(n)
	var d := Build.cyl(n, 0.065, 0.022, Vector3.ZERO, Color(0.97, 0.96, 0.9), Vector3.ZERO, false)
	d.name = "Disc"
	var l := Label3D.new()
	l.text = "D"
	l.font_size = 64
	l.pixel_size = 0.075 / 64.0
	l.modulate = Color(0.1, 0.08, 0.06)
	l.outline_size = 0
	l.double_sided = false
	l.basis = Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	l.position = Vector3(0, 0.0125, 0)
	n.add_child(l)
	n.visible = false
	return n


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


# ------------------------------------------------------------------ server: money

func betting_open() -> bool:
	return true


func in_range(p) -> bool:
	var i := _claim_of(p.peer_id)
	return i >= 0 and p.global_position.distance_to(con_frame(i).c) <= Buttons.REACH + 0.5


func legal(kind: String) -> bool:
	return kind == "buyin"


## A buy-in passed casino.try_bet: the chips are in this table's escrow; the place is yours with that stack.
func on_bet(pid: int, _kind: String, amount: int) -> void:
	var i := _claim_of(pid)
	if i < 0 or not occ[i].is_empty():
		casino.refund(id, pid)   # (can't happen: BUY IN checks first)
		return
	var w: Dictionary = casino.wallet(pid)
	var free := Chips.take_free(w, amount, casino.held_total(pid) - amount) if not w.is_empty() else 0
	occ[i] = {"pid": pid, "name": mode.pname_of(pid), "stack": amount, "buy": amount, "out": false, "to": 0, "new": _in_hand(), "free": free}
	st.buyins += 1
	_esc(i)
	if stage == "wait":
		_maybe_start()
	_dirty = true


## Escrow == stack (what a crash, a disconnect or the lobby closing gives back).
func _esc(i: int) -> void:
	var o: Dictionary = occ[i]
	if o.is_empty():
		return
	if not casino.escrow.has(id):
		casino.escrow[id] = {}
	var e: Dictionary = casino.escrow[id]
	if not casino.free_held.has(id):
		casino.free_held[id] = {}
	var fh: Dictionary = casino.free_held[id]
	o["free"] = clampi(int(o.get("free", 0)), 0, maxi(0, int(o.stack)))
	if int(o.stack) > 0:
		e[int(o.pid)] = int(o.stack)
		if int(o.free) > 0:
			fh[int(o.pid)] = int(o.free)
		else:
			fh.erase(int(o.pid))
	else:
		e.erase(int(o.pid))
		fh.erase(int(o.pid))


## Stand up from place i with your stack (CASH OUT, walking away, busting). A live hand is folded first.
func _leave(i: int) -> void:
	var o: Dictionary = occ[i]
	if o.is_empty():
		return
	var pid := int(o.pid)
	var h: Dictionary = hs[i]
	var was_actor := actor == i
	occ[i] = {}
	if not casino.wallet(pid).is_empty():
		var had: int = casino.held_on(id, pid)   # (== the stack; 0 if a disconnect already refunded it)
		casino.settle(id, pid, had, had, true)
	# (else they're gone: the casino refunds a leaver's escrow, the stack, into their wallet file)
	var net := int(o.stack) - int(o.buy)
	var r: Dictionary = casino.night_row(pid)
	if not r.is_empty() and net != 0:
		if net > 0:
			r.won = int(r.won) + net
			r.best = maxi(int(r.best), net)
		else:
			r.lost = int(r.lost) - net
	st.cashouts += 1
	if int(o.stack) > 0:
		kps[i].flash(pid, "CASHED OUT %s" % Chips.fmt(int(o.stack)), Color(0.5, 1, 0.45), 2.5)
	_dirty = true
	if bool(h.live) and not bool(h.fold) and bool(h.allin) and _in_hand():
		# All in: there's nothing left to decide, so walking off (or dropping) doesn't throw the hand away
		# (2026-12-03: it folded, and the all-in was lost). The hand plays out; _pay credits what it wins to them.
		h["away"] = true
	elif bool(h.live) and not bool(h.fold) and _in_hand():
		h.fold = true
		h.last = "FOLD"
		if was_actor:
			actor = -1
			_advance(i)
		elif _count(_live) == 1:
			_win_uncontested(_next_where(-1, _live))
		elif stage == "bet" and actor < 0:
			_advance(i)


func _in_hand() -> bool:
	return stage in ["bet", "deal", "runout"]


# ------------------------------------------------------------------ server: places and buttons

func _claim_of(pid: int) -> int:
	for i in claims:
		if int(claims[i]) == pid:
			return int(i)
	return -1


func seat_of_pid(pid: int) -> int:
	for i in SEATS:
		if not occ[i].is_empty() and int(occ[i].pid) == pid:
			return i
	return -1


## Who plays place i (server), or null.
func player_at(i: int):
	var p = game.players_by_peer.get(int(claims.get(i, 0)))
	return p if p != null and is_instance_valid(p) else null


static func _split(bid: String) -> Array:
	var dot := bid.find(".")
	if not bid.begins_with("s") or dot < 2 or not bid.substr(1, dot - 1).is_valid_int():
		return [-1, ""]
	return [int(bid.substr(1, dot - 1)), bid.substr(dot + 1)]


## {"call", "min", "max", "raise"} for place i (to_call, the smallest / biggest raise-to, may raise?).
func options_for(i: int) -> Dictionary:
	var h: Dictionary = hs[i]
	var stack := int(occ[i].get("stack", 0))
	var to_call := mini(cur_bet - int(h.bet), stack)
	var max_to := int(h.bet) + stack
	return {"call": to_call, "min": mini(cur_bet + min_raise, max_to), "max": max_to, "raise": not bool(h.lock) and max_to > cur_bet}


func owner_of(place: String) -> int:
	var i: int = _split(place + ".x")[0]
	if i < 0 or i >= SEATS:
		return 0
	return int(occ[i].pid) if not occ[i].is_empty() else int(claims.get(i, 0))


func button_enabled(pid: int, bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0 or i >= SEATS:
		return false
	var o: Dictionary = occ[i]
	if not o.is_empty() and int(o.pid) != pid:
		return false   # (someone's place)
	var mine := seat_of_pid(pid)
	if mine >= 0 and mine != i:
		return false   # (you're sitting at another place: a stray press here mustn't cash you out there)
	if o.is_empty() and int(claims.get(i, pid)) != pid:
		return false   # (someone's standing there to buy in)
	var turn: bool = not o.is_empty() and stage == "bet" and actor == i
	match str(sp[1]):
		"buyin":
			return o.is_empty() and seat_of_pid(pid) < 0
		"cashout":
			return not o.is_empty()
		"fold", "allin":
			return turn
		"check":
			return turn and int(options_for(i).call) <= 0
		"call":
			return turn and int(options_for(i).call) > 0
		"raise":
			return turn and bool(options_for(i).raise)
		"xhalf", "xpot":
			return turn
	return true


func on_button(pid: int, bid: String) -> void:
	var sp := _split(bid)
	var i: int = sp[0]
	var k := str(sp[1])
	var kp = kps[i]
	_claim(i, pid)
	var o: Dictionary = occ[i]
	if not o.is_empty():
		o.to = 0   # (you're here: the time outs in a row start again)
	if not o.is_empty() and bool(o.out):
		o.out = false   # (back from sitting out: dealt in next hand)
		_dirty = true
		if stage == "wait":
			_maybe_start()
	if kp.handles(bid):
		if o.is_empty():
			kp.mn = BUY_MIN
			kp.mx = BUY_MAX
			kp.on_key(pid, bid, chips(pid))
		else:
			var op := options_for(i)
			kp.mn = int(op.min)
			kp.mx = maxi(1, int(op.max))
			kp.on_key(pid, bid, int(op.max))
		return
	match k:
		"xmin", "xhalf", "xpot", "xmax":
			_preset(i, pid, k)
		"buyin":
			var v: int = kp.value(pid)
			if v < BUY_MIN or v > BUY_MAX:
				kp.flash(pid, "BUY IN %d-%s" % [BUY_MIN, Chips.fmt(BUY_MAX)])
				return
			var err: String = casino.try_bet(pid, id, "buyin", v)
			if err == "balance":
				kp.flash(pid, "NOT ENOUGH CHIPS")
				casino.pity_check(pid)
			elif err != "":
				kp.flash(pid, "NOT NOW")
			kp.used(pid)
		"cashout":
			_leave(i)
		"fold", "check", "call", "allin":
			act(i, k)
		"raise":
			var op := options_for(i)
			var v: int = kp.value(pid)
			if v < int(op.min) and v < int(op.max):
				kp.flash(pid, "MIN RAISE %s" % Chips.fmt(int(op.min)))
				return
			act(i, "raise", v)
			kp.used(pid)


## MIN / HALF / POT / MAX: a raise-to (in a hand) or a buy-in (standing at a free place).
func _preset(i: int, pid: int, k: String) -> void:
	var kp = kps[i]
	var v := 0
	if occ[i].is_empty():
		v = BUY_MIN if k == "xmin" else (BUY_MAX / 2 if k in ["xhalf", "xpot"] else clampi(chips(pid), BUY_MIN, BUY_MAX))
	else:
		var op := options_for(i)
		var pot := _pot_total() + int(op.call)   # (the pot once you've called)
		match k:
			"xmin": v = int(op.min)
			"xhalf": v = cur_bet + pot / 2
			"xpot": v = cur_bet + pot
			"xmax": v = int(op.max)
		v = clampi(v, int(op.min), maxi(int(op.min), int(op.max)))
	kp.pend[pid] = v
	kp.typing.erase(pid)
	btn.mirror(pid, kp)


## Place i is this player's console now (their first press there); one at a time.
func _claim(i: int, pid: int) -> void:
	if int(claims.get(i, 0)) == pid:
		return
	var old := _claim_of(pid)
	if old >= 0:
		_unclaim(old)
	claims[i] = pid
	_dirty = true


## Walked away (or gone): the console is free; a seat there cashes out.
func _unclaim(i: int) -> void:
	claims.erase(i)
	if not occ[i].is_empty():
		_leave(i)
	_dirty = true


# ------------------------------------------------------------------ server: the hand (ported from games/poker/game.gd)

func _eligible(i: int) -> bool:
	var o: Dictionary = occ[i]
	return not o.is_empty() and int(o.stack) > 0 and not bool(o.out)


func _live(i: int) -> bool:
	return bool(hs[i].live) and not bool(hs[i].fold)


func _can_act(i: int) -> bool:
	return _live(i) and not bool(hs[i].allin)


func _count(f: Callable) -> int:
	var n := 0
	for i in SEATS:
		if f.call(i):
			n += 1
	return n


func _next_where(from: int, f: Callable) -> int:
	for k in range(1, SEATS + 1):
		var j := posmod(from + k, SEATS)
		if f.call(j):
			return j
	return -1


func _pot_total() -> int:
	var t := 0
	for h in hs:
		t += int(h.tot)
	return t


## Every chip at this table: stacks + the pot (labs: chips are conserved).
func table_chips() -> int:
	var t := _pot_total()
	for o in occ:
		t += int(o.get("stack", 0))
	return t


func _maybe_start() -> void:
	if _count(_eligible) >= 2:
		stage = "between"
		stage_t = BETWEEN
	else:
		stage = "wait"
	_dirty = true


func _start_hand() -> void:
	for i in SEATS:
		hs[i] = _blank()
	board = []
	result = {}
	if _count(_eligible) < 2:
		stage = "wait"
		_dirty = true
		return
	hand_no += 1
	st.hands += 1
	deck = []
	for c in 52:
		deck.append(c)
	for k in range(51, 0, -1):   # (the casino's own seeded RNG)
		var j := _rng.randi_range(0, k)
		var tmp = deck[k]
		deck[k] = deck[j]
		deck[j] = tmp
	for i in SEATS:
		if _eligible(i):
			hs[i].live = true
			hs[i].pid = int(occ[i].pid)
			occ[i].new = false
	dealer = _next_where(dealer, func(i): return bool(hs[i].live))
	order.clear()
	for k in range(1, SEATS + 1):
		var j := (dealer + k) % SEATS
		if hs[j].live:
			order.append(j)
	for r in 2:
		for j in order:
			hs[j].cards.append(deck.pop_back())
	if not rig.is_empty():
		_rig_deck()
	for j in order:
		to_peer(int(hs[j].pid), "_c_hole", [hand_no, j, hs[j].cards.duplicate()])
	var heads_up := order.size() == 2
	var sb_i := dealer if heads_up else _next_where(dealer, func(i): return bool(hs[i].live))
	var bb_i := _next_where(sb_i, func(i): return bool(hs[i].live))
	_post(sb_i, SB, "SB")
	_post(bb_i, BB, "BB")
	cur_bet = BB
	min_raise = BB
	stage = "bet"
	sfx("clink", L.at(PK + Vector3(0, 1, 0)), 0.8, 1.1)
	_advance(bb_i)


## (labs, screenshots) The rigged hole cards replace the dealt ones, and the deck is stacked so the deal
## (burn, flop, burn, turn, burn, river) comes out as rig.board. Used once.
func _rig_deck() -> void:
	var used: Array = (rig.get("board", []) as Array).duplicate()
	for j in rig.get("holes", {}):
		used += rig.holes[j]
		if hs[int(j)].live:
			hs[int(j)].cards = (rig.holes[j] as Array).duplicate()
	for j in order:
		used += hs[j].cards
	deck = []
	for c in 52:
		if not used.has(c):
			deck.append(c)
	var bd: Array = rig.get("board", [])
	if bd.size() == 5:
		deck += [bd[4], deck.pop_front(), bd[3], deck.pop_front(), bd[2], bd[1], bd[0], deck.pop_front()]
	rig = {}


func _put(i: int, a: int) -> void:
	var h: Dictionary = hs[i]
	var o: Dictionary = occ[i]
	a = clampi(a, 0, int(o.stack))
	var fr := int(o.get("free", 0))
	var fm := 0 if int(o.stack) <= 0 else mini(fr, roundi(float(a) * fr / float(o.stack)))   # (its share of free chips)
	o["free"] = fr - fm
	h["ftot"] = int(h.get("ftot", 0)) + fm
	o.stack = int(o.stack) - a
	h.bet = int(h.bet) + a
	h.tot = int(h.tot) + a
	if int(o.stack) == 0:
		h.allin = true
	_esc(i)


func _post(i: int, amt: int, tag: String) -> void:
	_put(i, amt)
	hs[i].last = "ALL IN" if bool(hs[i].allin) else tag


func _advance(last_i: int) -> void:
	_dirty = true
	if _count(_live) == 1:
		_win_uncontested(_next_where(-1, _live))
		return
	if _round_done():
		_end_street()
		return
	var nx := _next_where(last_i, func(i): return _can_act(i) and (not bool(hs[i].acted) or int(hs[i].bet) < cur_bet))
	if nx < 0:
		_end_street()
		return
	_set_actor(nx)


func _round_done() -> bool:
	var who: Array = []
	for i in SEATS:
		if _can_act(i):
			who.append(i)
	if who.is_empty():
		return true
	if who.size() == 1:
		var h: Dictionary = hs[who[0]]
		var others_max := 0
		for i in SEATS:
			if i != who[0] and _live(i):
				others_max = maxi(others_max, int(hs[i].bet))
		if int(h.bet) >= others_max and (bool(h.acted) or int(h.bet) >= cur_bet):
			return true
	for i in who:
		if not bool(hs[i].acted) or int(hs[i].bet) < cur_bet:
			return false
	return true


func _set_actor(i: int) -> void:
	actor = i
	act_t = TURN
	var pid := int(hs[i].pid)
	var kp = kps[i]
	kp.pend[pid] = int(options_for(i).min)   # (RAISE without typing = the smallest raise)
	kp.typing.erase(pid)
	btn.mirror(pid, kp)
	_dirty = true


## A betting action from place i: fold, check, call, raise (to `to`, this street's total), allin.
## false = not allowed (nothing happens).
func act(i: int, kind: String, to := 0) -> bool:
	if stage != "bet" or i != actor or i < 0:
		return false
	var h: Dictionary = hs[i]
	var to_call := cur_bet - int(h.bet)
	match kind:
		"fold":
			h.fold = true
			h.last = "FOLD"
		"check":
			if to_call > 0:
				return false
			h.last = "CHECK"
		"call":
			if to_call <= 0:
				return false
			_put(i, to_call)
			h.last = "ALL IN" if bool(h.allin) else "CALL"
		"raise", "allin":
			var max_to := int(h.bet) + int(occ[i].stack)
			var target := max_to if kind == "allin" else clampi(to, cur_bet + min_raise, max_to)
			if target <= cur_bet or bool(h.lock):
				if kind == "raise":
					return false
				if to_call <= 0:
					return false
				return act(i, "call")   # (all in for less than a call, or after a short all-in)
			var was := cur_bet
			_put(i, target - int(h.bet))
			var raise_by := target - was
			if raise_by >= min_raise:
				min_raise = raise_by
				for j in SEATS:
					if j != i and _can_act(j):
						hs[j].acted = false
						hs[j].lock = false
			else:
				for j in SEATS:   # a short all-in: the others must answer it, but can't re-raise
					if j != i and _can_act(j) and bool(hs[j].acted):
						hs[j].acted = false
						hs[j].lock = true
			cur_bet = target
			h.last = "ALL IN" if bool(h.allin) else ("BET" if was == 0 else "RAISE")
		_:
			return false
	h.acted = true
	h.lock = false
	actor = -1
	sfx("clink" if kind in ["call", "raise", "allin"] else "click", L.at(PK + rim(i, -0.6)) + Vector3(0, 1, 0), 0.6, 1.0)
	_advance(i)
	return true


func _timeout() -> void:
	if actor < 0:
		return
	var i := actor
	st.timeouts += 1
	if not occ[i].is_empty():
		occ[i].to = int(occ[i].to) + 1
		if int(occ[i].to) >= SIT_OUT_AFTER:
			occ[i].out = true
	if cur_bet - int(hs[i].bet) <= 0:
		act(i, "check")
	else:
		act(i, "fold")


func _end_street() -> void:
	actor = -1
	for h in hs:
		h.bet = 0
		h.acted = false
		h.lock = false
		if not (bool(h.fold) or bool(h.allin)):
			h.last = ""
	cur_bet = 0
	min_raise = BB
	_dirty = true
	if board.size() >= 5:
		_showdown()
		return
	if _count(_can_act) <= 1:
		stage = "runout"   # all in: the cards go up, the board runs out
		stage_t = RUNOUT_GAP
		for i in SEATS:
			if _live(i):
				hs[i].shown = true
		return
	stage = "deal"
	stage_t = DEAL_GAP


func _deal_one_street() -> void:
	deck.pop_back()   # burn
	for k in (3 if board.is_empty() else 1):
		board.append(deck.pop_back())
	sfx("tick", L.at(PK + Vector3(0, 1, 0)), 0.7, 1.2)


func _deal_street() -> void:
	_deal_one_street()
	stage = "bet"
	_dirty = true
	var first := _next_where(dealer, _can_act)
	if first < 0 or _round_done():
		_end_street()
		return
	_set_actor(first)


func _showdown() -> void:
	actor = -1
	var scores := {}
	var folded := {}
	var contrib := {}
	for i in SEATS:
		var h: Dictionary = hs[i]
		if int(h.tot) > 0:
			contrib[i] = int(h.tot)
		if bool(h.live) and bool(h.fold):
			folded[i] = true
		if _live(i):
			scores[i] = Cards.eval(h.cards + board)
			h.shown = true
	var pots := Cards.build_pots(contrib, folded)
	if pots.size() > 1:
		st.side_pots += pots.size() - 1
	var won := Cards.distribute(pots, scores, order)
	_pay(won)
	var top := -1
	for i in won:
		if scores.has(i) and (top < 0 or int(won[i]) > int(won[top])):
			top = int(i)
	if top >= 0:
		var desc := Cards.describe(int(scores[top]))
		result.name = "ROYAL FLUSH" if desc.begins_with("Royal") else str(Cards.CATS[Cards.category(int(scores[top]))]).to_upper()
		result.desc = desc
	st.showdowns += 1
	stage = "show"
	stage_t = SHOW
	sfx("cash", L.at(PK + Vector3(0, 1, 0)), 0.9, 1.0)


func _win_uncontested(i: int) -> void:
	actor = -1
	_pay({i: _pot_total()})
	stage = "show"
	stage_t = SHOW_FOLD
	_dirty = true


## The pot goes to the winners (place -> chips); RAKE (none) would come off here.
func _pay(won: Dictionary) -> void:
	result = {"won": []}
	var pot := 0
	var pot_free := 0
	for h in hs:
		pot += int(h.tot)
		pot_free += int(h.get("ftot", 0))
	for i in won:
		var o: Dictionary = occ[int(i)]
		var hp := int(hs[int(i)].pid)
		var wf := 0 if pot <= 0 else mini(pot_free, roundi(float(won[i]) * pot_free / float(pot)))   # (the pot's share of free chips)
		pot_free -= wf
		pot -= int(won[i])
		if o.is_empty() or int(o.pid) != hp:
			# (an all-in player who walked off or dropped: the place may even be someone else's now)
			casino.credit(hp, int(won[i]), wf)
			st["away_paid"] = int(st.get("away_paid", 0)) + int(won[i])
			hs[int(i)].last = "WIN"
			result.won.append([int(i), int(won[i]) - int(hs[int(i)].tot)])
			continue
		o.stack = int(o.stack) + int(won[i])
		o["free"] = int(o.get("free", 0)) + wf
		hs[int(i)].last = "WIN"
		result.won.append([int(i), int(won[i]) - int(hs[int(i)].tot)])
		_esc(int(i))
	for h in hs:
		h.tot = 0
		h.bet = 0
		h.ftot = 0
	_dirty = true


func _end_hand() -> void:
	for i in SEATS:
		hs[i] = _blank()
		if not occ[i].is_empty() and int(occ[i].stack) <= 0:
			var pid := int(occ[i].pid)
			_leave(i)   # busted: the place is free (BUY IN again)
			kps[i].flash(pid, "BUSTED", Color(1, 0.4, 0.35), 3.0)
	board = []
	actor = -1
	result = {}
	_maybe_start()


func tick(dt: float) -> void:
	for i in claims.keys():
		var p = player_at(int(i))
		if p == null or not casino.is_inside(p) or p.global_position.distance_to(con_frame(int(i)).c) > Buttons.REACH + 0.5:
			_unclaim(int(i))
	for i in SEATS:   # (a seat whose player is gone without a claim: a lab moving pieces round)
		if not occ[i].is_empty() and int(claims.get(i, 0)) != int(occ[i].pid):
			_leave(i)
	stage_t -= dt
	match stage:
		"between":
			if stage_t <= 0.0:
				_start_hand()
		"bet":
			act_t -= dt
			if act_t <= 0.0:
				_timeout()
		"deal":
			if stage_t <= 0.0:
				_deal_street()
		"runout":
			if stage_t <= 0.0:
				if board.size() >= 5:
					_showdown()
				else:
					_deal_one_street()
					stage_t = RUNOUT_GAP
					_dirty = true
		"show":
			if stage_t <= 0.0 and not hold_show:
				_end_hand()
	_refresh -= dt
	if _dirty or _refresh <= 0.0:
		_dirty = false
		_refresh = 10.0   # (a slow refresh; joiners get on_join)
		_send()


func teardown() -> void:
	# (casino.teardown refunded the escrow first: everyone's stack.) The pot of an unfinished hand goes back
	# to whoever put it in.
	for h in hs:
		if int(h.tot) > 0 and int(h.pid) != 0:
			casino.credit(int(h.pid), int(h.tot), int(h.get("ftot", 0)))   # (credit: even if they've gone)
		h.tot = 0
		h.ftot = 0
	for i in SEATS:
		occ[i] = {}


# ------------------------------------------------------------------ server: what goes out

## The public state: no hole card in it until it's shown.
func _state() -> Dictionary:
	var rows: Array = []
	for i in SEATS:
		var o: Dictionary = occ[i]
		var h: Dictionary = hs[i]
		var fl := 0
		if not o.is_empty():
			fl |= F_SEAT
			if bool(o.out):
				fl |= F_OUT
			if bool(o.new):
				fl |= F_NEW
		if bool(h.live):
			fl |= F_LIVE
		if bool(h.fold):
			fl |= F_FOLD
		if bool(h.allin):
			fl |= F_ALLIN
		var cards: Array = []
		if bool(h.live) and not bool(h.fold):
			if bool(h.shown):
				fl |= F_SHOWN
				cards = (h.cards as Array).duplicate()
			else:
				cards = [-1, -1]
		rows.append([int(o.get("pid", 0)), str(o.get("name", "")), int(o.get("stack", 0)), int(h.bet), fl, str(h.last), cards, int(claims.get(i, 0))])
	var s := {"h": hand_no, "ph": stage, "d": dealer, "a": actor, "b": board.duplicate(), "pot": _pot_total(), "s": rows}
	if stage == "bet" and actor >= 0:
		var op := options_for(actor)
		s["o"] = [int(op.call), int(op.min), int(op.max), bool(op.raise)]
		s["t"] = snappedf(maxf(act_t, 0.0), 0.1)
	if not result.is_empty():
		s["r"] = result.duplicate(true)
	return s


## The state on the wire: packed arrays instead of a dictionary of rows (a third of the bytes).
##   [hand, phase, dealer, actor, pot, board (bytes), per place [pid, stack, bet, flags, last, claim] (ints),
##    per place 2 hole cards (bytes: 254 face down, 255 none), names, options (ints), clock, result]
const PHASES := ["wait", "between", "bet", "deal", "runout", "show"]
const LASTS := ["", "SB", "BB", "FOLD", "CHECK", "CALL", "BET", "RAISE", "ALL IN", "WIN"]


static func pack(s: Dictionary) -> Array:
	var nums := PackedInt32Array()
	var cards := PackedByteArray()
	var names := PackedStringArray()
	for row in s.s:
		nums.append_array([int(row[0]), int(row[2]), int(row[3]), int(row[4]), maxi(0, LASTS.find(str(row[5]))), int(row[7])])
		var c: Array = row[6]
		for k in 2:
			cards.append(255 if c.is_empty() else (254 if int(c[k]) < 0 else int(c[k])))
		names.append(str(row[1]))
	var o := PackedInt32Array()
	if s.has("o"):
		o = PackedInt32Array([int(s.o[0]), int(s.o[1]), int(s.o[2]), 1 if bool(s.o[3]) else 0])
	var r: Array = []
	if s.has("r"):
		var won := PackedInt32Array()
		for w in s.r.get("won", []):
			won.append_array([int(w[0]), int(w[1])])
		r = [str(s.r.get("name", "")), won]
	return [int(s.h), PHASES.find(str(s.ph)), int(s.d), int(s.a), int(s.pot), PackedByteArray(s.b), nums, cards, names, o, float(s.get("t", 0.0)), r]


static func unpack(a: Array) -> Dictionary:
	var rows: Array = []
	var nums: PackedInt32Array = a[6]
	var cards: PackedByteArray = a[7]
	var names: PackedStringArray = a[8]
	for i in names.size():
		var c: Array = []
		if cards[i * 2] != 255:
			for k in 2:
				c.append(-1 if cards[i * 2 + k] == 254 else int(cards[i * 2 + k]))
		rows.append([nums[i * 6], names[i], nums[i * 6 + 1], nums[i * 6 + 2], nums[i * 6 + 3], LASTS[nums[i * 6 + 4]], c, nums[i * 6 + 5]])
	var s := {"h": int(a[0]), "ph": PHASES[int(a[1])], "d": int(a[2]), "a": int(a[3]), "pot": int(a[4]), "b": Array(a[5] as PackedByteArray), "s": rows}
	var o: PackedInt32Array = a[9]
	if o.size() == 4:
		s["o"] = [o[0], o[1], o[2], o[3] != 0]
		s["t"] = float(a[10])
	var r: Array = a[11]
	if not r.is_empty():
		var won: Array = []
		var wp: PackedInt32Array = r[1]
		for k in range(0, wp.size(), 2):
			won.append([wp[k], wp[k + 1]])
		s["r"] = {"name": r[0], "won": won}
	return s


func _send() -> void:
	bcast("_c_state", [pack(_state())])


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [pack(_state())])
	var i := seat_of_pid(pid)
	if i >= 0 and bool(hs[i].live) and int(hs[i].pid) == pid:
		to_peer(pid, "_c_hole", [hand_no, i, (hs[i].cards as Array).duplicate()])


func bcast(method: String, args: Array) -> void:
	if audit != null:
		audit.append([-1, method, args.duplicate(true)])
	super(method, args)


func to_peer(pid: int, method: String, args: Array) -> void:
	if audit != null:
		audit.append([pid, method, args.duplicate(true)])
	super(pid, method, args)


# ------------------------------------------------------------------ client

## The match game's card ints (rank * 4 + suit, deuce low, clubs diamonds hearts spades) -> scripts/cards.gd's
## (suit * 13 + rank, ace = 0, spades hearts diamonds clubs).
static func face_of(c: int) -> int:
	if c < 0:
		return -1
	return (3 - c % 4) * 13 + (c / 4 + 1) % 13


@rpc("authority", "call_remote", "reliable")
func _c_hole(h: int, i: int, cards: Array) -> void:
	my_hole = {"h": h, "i": i, "c": cards}
	if not cs.is_empty() and int(cs.get("h", -1)) == h:
		_sync_cards()


@rpc("authority", "call_remote", "reliable")
func _c_state(pk: Array) -> void:
	cs = unpack(pk)
	_t_at = Time.get_ticks_msec()
	if _btn_disc == null:
		return
	_sync_cards()
	_sync_chips()
	_leds()


func _me_id() -> int:
	return multiplayer.get_unique_id() if multiplayer.has_multiplayer_peer() else 1


func _row(i: int) -> Array:
	var rows: Array = cs.get("s", [])
	return rows[i] if i < rows.size() else [0, "", 0, 0, 0, "", [], 0]


## My place: where I'm sitting, or the console I'm standing at. -1 = none.
func my_place() -> int:
	var me := _me_id()
	for i in SEATS:
		if int(_row(i)[0]) == me:
			return i
	for i in SEATS:
		if int(_row(i)[7]) == me:
			return i
	return -1


## The seconds left on the turn clock (counted down here from the last state).
func turn_left() -> float:
	return maxf(0.0, float(cs.get("t", 0.0)) - (Time.get_ticks_msec() - _t_at) / 1000.0)


## The cards a row shows on my screen: mine face up (from my own message), others as the state says.
func _cards_of(i: int) -> Array:
	var row := _row(i)
	var cards: Array = row[6]
	if cards.is_empty():
		return []
	if int(row[0]) == _me_id() and int(my_hole.get("h", -1)) == int(cs.get("h", -2)) and int(my_hole.get("i", -1)) == i and cards[0] == -1:
		return my_hole.c
	return cards


## Make the felt match the state: new cards slide out from the dealer button, cards that leave the state
## (a fold, the end of the hand) are swept into the middle, shown cards flip. The board turns to face my
## place. The first state (a join mid-hand) is laid out without animation.
func _sync_cards() -> void:
	var v := my_place()
	_view = v
	var want := {}
	var b: Array = cs.get("b", [])
	for k in b.size():
		want["b%d" % k] = [board_xf(k, v), face_of(int(b[k]))]
	for i in SEATS:
		var cards := _cards_of(i)
		for k in cards.size():
			want["h%d_%d" % [i, k]] = [hole_xf(i, k), face_of(int(cards[k]))]
	var mid := Transform3D(Basis.looking_at(Vector3(0, 0, -1), Vector3.UP).scaled_local(Vector3.ONE * 0.9), L.at(PK) + Vector3(0, TOP + 0.01, 0))
	var j := 0
	for key in _cards.keys():
		if not want.has(key):
			var old = _cards[key]
			_cards.erase(key)
			if is_instance_valid(old):
				old.sweep(mid, 0.03 * j)
				j += 1
	var src := Transform3D(mid.basis, button_pos(maxi(0, int(cs.get("d", 0)))) + Vector3(0, 0.02, 0))
	var fresh: Array = []
	var d := int(cs.get("d", 0))
	for key in want:
		var w: Array = want[key]
		var c = _cards.get(key)
		if c != null and is_instance_valid(c):
			c.slide(w[0])
			if int(w[1]) != int(c.face):
				c.flip(int(w[1]), Card.SLIDE if c.busy() else 0.0)
		else:
			# (the deal order: round by round from the dealer's left, then the board left to right)
			var ks := str(key)
			var o := 1000 + int(ks.substr(1)) if ks[0] == "b" else int(ks.get_slice("_", 1)) * 10 + posmod(int(ks.substr(1).get_slice("_", 0)) - d - 1, SEATS)
			fresh.append([o, ks])
	fresh.sort()
	var wait := 0.0
	for f in fresh:
		var key: String = f[1]
		var w: Array = want[key]
		var c := Card.new()
		add_child(c)
		_cards[key] = c
		if not _synced:
			c.place(w[0], int(w[1]))
		else:
			c.deal(src, w[0], int(w[1]), wait)
			wait += 0.12
	if _synced and not fresh.is_empty():
		AudioS.at("tick", L.at(PK + Vector3(0, 1, 0)), 0.5, 1.3)
	_synced = true


# ---- chips on the felt (client): a pile is a few stacks of chips by colour

const CHIP_COLS := [[500, Color(0.55, 0.25, 0.75)], [100, Color(0.12, 0.12, 0.13)], [25, Color(0.15, 0.55, 0.25)], [5, Color(0.85, 0.15, 0.15)], [1, Color(0.95, 0.95, 0.92)]]
var _chip_mesh: CylinderMesh = null
var _chip_mats := {}


func _pile(parent: Node3D, amount: int) -> void:
	for c in parent.get_children():
		c.queue_free()
	if amount <= 0:
		return
	if _chip_mesh == null:
		_chip_mesh = CylinderMesh.new()
		_chip_mesh.top_radius = 0.026
		_chip_mesh.bottom_radius = 0.026
		_chip_mesh.height = 0.008
		_chip_mesh.radial_segments = 16
		_chip_mesh.rings = 1
	var left := amount
	var col := 0
	for d in CHIP_COLS:
		var n := mini(left / int(d[0]), 14)
		if n <= 0:
			continue
		left -= n * int(d[0])
		if not _chip_mats.has(d[0]):
			var m := StandardMaterial3D.new()
			m.albedo_color = d[1]
			m.roughness = 0.5
			_chip_mats[d[0]] = m
		var cx := Vector3((col % 3) * 0.058 - 0.058, 0, (col / 3) * 0.058)
		for k in n:
			var mi := MeshInstance3D.new()
			mi.mesh = _chip_mesh
			mi.material_override = _chip_mats[d[0]]
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			mi.position = cx + Vector3(0, 0.004 + k * 0.0085, 0)
			parent.add_child(mi)
		col += 1


## The pot in the middle, each place's bet, the dealer button; at a showdown the pot slides to the winners.
func _sync_chips() -> void:
	var ph := str(cs.get("ph", "wait"))
	var v := _view
	var bets := 0
	for i in SEATS:
		var row := _row(i)
		var bet := int(row[3])
		bets += bet
		var e: Array = _bets[i]
		if int(e[2]) != bet:
			e[2] = bet
			_pile(e[0], bet)
		(e[1] as Label3D).text = Chips.fmt(bet) if bet > 0 else ""
		_rings[i].visible = int(cs.get("a", -1)) == i and ph == "bet"
	var pot := int(cs.get("pot", 0))
	var middle := pot - bets
	_pot_pile.position = pot_pos(v)
	_pot_lbl.position = pot_pos(v) + Vector3(0, 0.22, 0)
	var r: Dictionary = cs.get("r", {})
	if ph == "show" and not r.is_empty():
		if _pushed_hand != int(cs.get("h", 0)):
			_pushed_hand = int(cs.get("h", 0))
			_push_to(r.get("won", []))
		_pot_lbl.text = ""
	else:
		if int(_pot_pile.get_meta("n", -1)) != middle:
			_pot_pile.set_meta("n", middle)
			_pile(_pot_pile, middle)
		_pot_lbl.text = ("POT %s" % Chips.fmt(pot)) if pot > 0 else ""
	var d := int(cs.get("d", -1))
	_btn_disc.visible = d >= 0
	if d >= 0:
		var to := button_pos(d)
		if _btn_disc.position.distance_to(to) > 0.01:
			if _btn_disc.position == Vector3.ZERO:
				_btn_disc.position = to
			else:
				var tw := _btn_disc.create_tween()
				tw.tween_property(_btn_disc, "position", to, 0.6).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)
	# the winning hand over the pot
	if ph == "show" and not r.is_empty():
		var names: Array = []
		var amt := 0
		for w in r.get("won", []):
			names.append(str(_row(int(w[0]))[1]))
			amt = maxi(amt, int(w[1]))
		_plaque.text = str(r.get("name", ""))
		_plaque2.text = ("%s  +%s" % [" & ".join(PackedStringArray(names)), Chips.fmt(amt)]) if not names.is_empty() else ""
	else:
		_plaque.text = ""
		_plaque2.text = ""


## The pot's chips slide to each winner's place.
func _push_to(won: Array) -> void:
	for c in _pot_pile.get_children():
		c.queue_free()
	_pot_pile.set_meta("n", -1)
	var total := 0
	for w in won:
		total += maxi(0, int(w[1]))
	for w in won:
		var i := int(w[0])
		var p := Node3D.new()
		add_child(p)
		p.position = pot_pos(_view)
		var amount := int(cs.get("pot", 0))
		if amount <= 0:
			amount = maxi(int(w[1]), 1) * 2
		_pile(p, amount / maxi(1, won.size()))
		var tw := p.create_tween()
		tw.tween_interval(0.9)
		tw.tween_property(p, "position", L.at(PK + rim(i, 0.05)) + Vector3(0, TOP + 0.02, 0), 0.8).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)
		tw.tween_interval(1.2)
		tw.tween_callback(p.queue_free)
	AudioS.at("slot_coins", L.at(PK + Vector3(0, 1, 0)), 0.6, 1.1)


func _process(dt: float) -> void:
	if Net.dedicated:
		set_process(false)
		return
	_led_t -= dt
	if _led_t <= 0.0:
		_led_t = 0.1
		_leds()
		if my_place() != _view and not cs.is_empty():
			_sync_cards()
			_sync_chips()
	var a := int(cs.get("a", -1))
	if a >= 0 and a < _rings.size() and (_rings[a] as Node3D).visible:
		var left := turn_left()
		var pulse := 0.5 + 0.5 * sin(Time.get_ticks_msec() / (90.0 if left < 6.0 else 220.0))
		var ring: MeshInstance3D = _rings[a]
		ring.material_override = L.glow_mat(Color(1.0, 0.3, 0.2) if left < 6.0 else Color(1.0, 0.85, 0.25), 1.5 + 2.5 * pulse)


## Each place's LED, on this client. Mine: BUY IN 1,000 / WAITING FOR PLAYERS / YOUR TURN 14 · CALL 40 /
## FOLDED / SITTING OUT / WIN +300, with my stack. Someone else's: their name, stack and whose turn.
func _leds() -> void:
	var me := _me_id()
	var ph := str(cs.get("ph", "wait"))
	var a := int(cs.get("a", -1))
	var o: Array = cs.get("o", [0, 0, 0, false])
	var won := {}
	for w in (cs.get("r", {}) as Dictionary).get("won", []):
		won[int(w[0])] = int(w[1])
	for i in mini(SEATS, kps.size()):
		var kp = kps[i]
		var row := _row(i)
		var who := int(row[0])
		var fl := int(row[4])
		var stack := Chips.fmt(int(row[2]))
		var txt := ""
		var col := Color(1, 0.85, 0.3)
		if who != 0 and who != me:
			txt = "%s\n%s" % [str(row[1]).to_upper().substr(0, 10), stack]
			col = Color(1, 0.6, 0.3)
			if a == i and ph == "bet":
				txt = "%s\nTHINKING %d" % [str(row[1]).to_upper().substr(0, 10), ceili(turn_left())]
				col = Color(1, 0.85, 0.3)
			elif fl & F_OUT:
				txt += " · AWAY"
		elif who == 0:
			var cl := int(row[7])
			if cl != 0 and cl != me:
				txt = "TAKEN"
				col = Color(0.6, 0.6, 0.6)
			elif cl == me:
				var v: int = kp.shown if kp.shown >= 0 else kp.dflt
				var ok: bool = v >= BUY_MIN and v <= BUY_MAX and v <= btn._my_chips()
				txt = "BUY IN\n%s" % Chips.fmt(v) if ok else ("NOT ENOUGH CHIPS\n%s" % Chips.fmt(v) if v >= BUY_MIN and v <= BUY_MAX else "BUY IN %d-%s\n%s" % [BUY_MIN, Chips.fmt(BUY_MAX), Chips.fmt(v)])
				col = Color(0.45, 1.0, 0.5) if ok else Color(1, 0.35, 0.3)
			else:
				txt = "OPEN SEAT"
				col = Color(0.45, 1.0, 0.5)
		else:
			if ph == "show" and won.has(i):
				txt = "WIN +%s\n%s" % [Chips.fmt(int(won[i])), stack]
				col = Color(0.5, 1, 0.45)
			elif fl & F_OUT:
				txt = "SITTING OUT\n%s" % stack
				col = Color(0.7, 0.7, 0.7)
			elif ph == "wait":
				txt = "WAITING FOR\nPLAYERS"
				col = Color(0.7, 0.85, 1.0)
			elif fl & F_NEW or not (fl & F_LIVE):
				txt = "NEXT HAND\n%s" % stack
				col = Color(0.7, 0.85, 1.0)
			elif fl & F_FOLD:
				txt = "FOLDED\n%s" % stack
				col = Color(0.7, 0.7, 0.7)
			elif a == i and ph == "bet":
				var tl := ceili(turn_left())
				var v: int = kp.shown if kp.shown >= 0 else int(o[1])
				txt = "YOUR TURN %d\n%s\n%s" % [tl, ("CALL %s" % Chips.fmt(int(o[0]))) if int(o[0]) > 0 else "CHECK?", ("RAISE TO %s" % Chips.fmt(v)) if bool(o[3]) else "STACK " + stack]
				col = Color(1, 0.35, 0.3) if tl <= 5 else Color(1, 0.9, 0.3)
			elif fl & F_ALLIN:
				txt = "ALL IN"
				col = Color(0.75, 0.55, 1.0)
			else:
				var whose := str(_row(a)[1]).to_upper().substr(0, 10) if a >= 0 else ""
				txt = "STACK %s\n%s" % [stack, ("%s'S TURN" % whose) if whose != "" else ""]
				col = Color(0.45, 1.0, 0.5)
		kp.status = txt
		kp.status_col = col
		if kp.lim != null and kp.led != null:
			# (the LED's whole face is the status: BUY IN 1,000, STACK 980 / YOUR TURN...)
			if not kp.led.has_meta("p0"):
				kp.led.set_meta("p0", kp.led.position)
			var p0: Vector3 = kp.led.get_meta("p0")
			kp.lim.visible = false   # (2026-12-03: its two-line status says the buy-in range itself; the caption overlapped it)
			kp.led.position = p0 + kp.led.transform.basis.y.normalized() * 0.011
		kp.redraw(btn._my_chips())


## Client: lit = legal for me at that place now.
func button_lit(bid: String) -> bool:
	var sp := _split(bid)
	var i: int = sp[0]
	if i < 0 or i >= SEATS:
		return false
	var me := _me_id()
	var row := _row(i)
	var who := int(row[0])
	var cl := int(row[7])
	if who != 0 and who != me:
		return false
	if who == 0 and cl != 0 and cl != me:
		return false
	var seated := who == me
	var turn: bool = seated and str(cs.get("ph", "")) == "bet" and int(cs.get("a", -1)) == i
	var o: Array = cs.get("o", [0, 0, 0, false])
	match str(sp[1]):
		"buyin":
			return not seated and my_seat() < 0
		"cashout":
			return seated
		"fold", "allin", "xhalf", "xpot":
			return turn
		"check":
			return turn and int(o[0]) <= 0
		"call":
			return turn and int(o[0]) > 0
		"raise":
			return turn and bool(o[3])
	return true


## The place I'm sitting at (client), or -1.
func my_seat() -> int:
	var me := _me_id()
	for i in SEATS:
		if int(_row(i)[0]) == me:
			return i
	return -1


func button_label(bid: String) -> String:
	if str(_split(bid)[1]) == "raise" and int(cs.get("o", [0, 0, 0, false])[0]) <= 0 and str(cs.get("ph", "")) == "bet":
		var pre := 0
		for i in SEATS:
			pre = maxi(pre, int(_row(i)[3]))
		if pre == 0:
			return "BET BUTTON"
	return ""


## At your place (after your first press at its console, while you're in reach) the camera is at your eyes
## over the console: your cards, the board and the pot across the felt, the buttons under you.
func focus_xf(_p):
	if not btn.engaged(id):
		return null
	var i: int = _split(str(btn.last_press.bid))[0]
	if i < 0 or i >= SEATS:
		return null
	var eye := L.at(PK + rim(i, 1.5)) + Vector3(0, 2.15, 0)   # (2026-12-03: back a little and looking lower, so RAISE /
	return {"xf": Transform3D(Basis(), eye).looking_at(L.at(PK + rim(i, -0.5)) + Vector3(0, TOP, 0), Vector3.UP), "key": i}   # ALL IN clear the key chips)


func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
