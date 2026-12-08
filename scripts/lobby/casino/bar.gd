extends "res://scripts/lobby/casino/table.gd"
## EARL'S: the bar on the east side (an L counter since the 2026-12-04 redesign: casino/decor.gd builds it, its
## stools are casino/lounge.gd seats), and the Buzz meter (docs/designs/casino.md section 4).
##
## Ordering is the DRINK RAIL (machine buttons, casino/buttons.gd; 2026-11-29, the owner: no floor spots, no
## screen text): a slanted ledge along the counter front with a button per drink (its name over it, its price
## on it; water and coffee too), the BELL (a round of SUDS for everyone at the counter) and three LEDs that
## show your own buzz and tab (what you've spent at the bar). Press a drink, or just SHOUT at Grandpa Earl
## (your voice level over SHOUT while at the counter: the drink nearest you) to jump the queue. Earl slides
## the mug down the slick counter to you (sometimes it flies off the end). Pick it up ({grab}), {use} = a
## sip (3 sips a mug). Refusals (cut off, no chips, Grandma's punch) flash on the LEDs. Cartoon drinks, with one real one by the owner's request (2026-11-28 playtest: "add a
## Pacifico beer"): PACIFICO, a light lager in a clear bottle with a yellow label.
## Stronger since that playtest ("make the drinks stronger"): about 1.5x the buzz a drink, it wears off a
## third slower, and water / coffee sober you up faster to match.
##
## Buzz (server, per player, 0..100): sober / TIPSY 20 / BUZZED 45 / WASTED 70 / LEGLESS 90 (you pass out
## for 8 s, wake at 60, Earl cuts you off for 60 s). It wears off by itself (1 per 4 s); water and coffee
## speed that up. Movement comes from player.mods (sway, input lag, grip, upright, turn, aim jitter), your
## voice from Voice effects tipsy/drunk/wasted (lobby.voice_fx), your screen from casino/vision.gd
## (client only, capped, Settings > Video > Screen effects). Buzzed and up: 20% of grabs grab the air;
## wasted: the slap is a haymaker (1.5x knockback) that whiffs 35% of the time and drops you.
## Uncle Rick throws out anyone who knocks 3 different people over in 20 s.
## Buzz never leaves the lobby: a match load frees all of it. The one leftover: players who were
## WASTED or worse get 20 s of hiccups (a sound and a hop, nothing else) in the next match.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const DRINKS := [
	{"id": "suds", "name": "SUDS", "price": 10, "buzz": 18, "col": Color(1.0, 0.78, 0.25), "foam": true},
	{"id": "pacifico", "name": "PACIFICO", "price": 10, "buzz": 26, "col": Color(1.0, 0.86, 0.42), "bottle": true},
	{"id": "bubbly", "name": "BUBBLY", "price": 15, "buzz": 22, "col": Color(1.0, 0.95, 0.6), "giggle": true},
	{"id": "swamp", "name": "SWAMP JUICE", "price": 20, "buzz": -1, "col": Color(0.35, 1.0, 0.3)},
	{"id": "hot", "name": "HOT SAUCE SHOT", "price": 25, "buzz": 30, "col": Color(1.0, 0.25, 0.1), "fire": true},
	{"id": "moon", "name": "MOON MILK", "price": 30, "buzz": 22, "col": Color(0.85, 0.9, 1.0), "float": true},
	{"id": "grandma", "name": "THE GRANDMA", "price": 50, "buzz": 50, "col": Color(0.85, 0.4, 0.6), "teapot": true},
	{"id": "water", "name": "WATER", "price": 0, "buzz": 0, "sober": 20.0, "over": 10.0, "col": Color(0.7, 0.85, 1.0), "cure": true},
	{"id": "coffee", "name": "COFFEE", "price": 5, "buzz": 0, "sober": 40.0, "over": 15.0, "col": Color(0.4, 0.25, 0.12), "jitters": true},
	{"id": "pickle", "name": "PICKLE JUICE", "price": 5, "buzz": 0, "col": Color(0.7, 0.85, 0.3), "cure": true},
	{"id": "scratch", "name": "SCRATCHER", "price": 10, "card": true},
]
const LEVELS := [["SOBER", 0], ["TIPSY", 20], ["BUZZED", 45], ["WASTED", 70], ["LEGLESS", 90]]
## player.mods per level (caps: sway <= 0.35, lag <= 0.2 s).
## (Stronger since the 2026-11-28 playtest, still inside player.gd's caps: sway 0.35, lag 0.2 s.)
const MODS := [{}, {"sway": 0.14}, {"sway": 0.26, "lag": 0.12, "grip": 0.7, "turn": 0.6},
	{"sway": 0.35, "lag": 0.20, "grip": 0.55, "upright": 0.5, "turn": 0.45, "jitter": 10.0},
	{"sway": 0.35, "lag": 0.20, "grip": 0.55, "upright": 0.5, "turn": 0.45, "jitter": 10.0}]
const DECAY := 1.0 / 4.0       # buzz per second, by itself (Wasted to sober in about 5 minutes)
const SCRATCH := 10            # DRINKS index of the scratcher
const SIPS := 3
const NAP := 8.0
const WAKE_AT := 60.0
const CUT_OFF := 60.0
const SHOUT := 0.15            # voice level that gets Earl's attention
const SERVE_GAP := 0.9
const SLIDE_SPEED := 3.4
const MAX_MUGS := 4            # bar props (mugs + scratchers) alive at once: the casino stays a handful of entities
const TRIP_RATE := 0.15        # wasted + sprinting: chance per second to trip
const GRAB_MISS := 0.2
const WHIFF := 0.35
const HAYMAKER := 0.5          # extra knockback on top of a normal slap (1.5x)
const TOAST_R := 3.0
const TOAST_WINDOW := 2.0
const TOAST_CHIPS := 10
const EARL_Z := 2.0
const SCRATCH_SYMS := ["GNOME", "PIE", "FLAMINGO", "HORSESHOE", "BISCUIT", "TOILET"]
## Scratcher paytable: 3 of a symbol pays this many times the card (about 90% back over time).
const SCRATCH_PAY := {"GNOME": 2, "PIE": 3, "FLAMINGO": 5, "HORSESHOE": 10, "BISCUIT": 20, "TOILET": 50}

var buzz := {}                 # pid -> 0..100
var _lvl := {}                 # pid -> level last applied
var _sober := {}               # pid -> [[rate per s, seconds left], ...]
var asleep := {}               # pid -> seconds of nap left
var cut := {}                  # pid -> seconds cut off
var jitters := {}              # pid -> seconds of coffee jitters
var floaty := {}               # pid -> seconds of moon-milk jumps
var foam := {}                 # pid -> seconds of foam moustache
var fire := {}                 # pid -> seconds until the hot sauce comes back up
var giggle := {}               # pid -> seconds of bubbly hiccups
var nohic := {}                # pid -> seconds without hiccups (water / pickle)
var _hic_t := {}
var hiccups := {}              # pid -> hiccups so far (labs)
var cheats := {}               # pid -> true: caught cheating today (no Grandma's punch)
var _queue: Array = []         # [pid, drink index]
var _serve_t := 0.0
var _shout_cd := {}
var mugs := {}                 # eid -> {"d": drink index, "sips", "b": buzz per sip, "by", "idle", "slide": target z or null, "wild"}
var cards := {}                # eid -> {"syms": [3], "shown": n, "by"}
var _was_grabbing := {}
var _sips: Array = []          # [pid, time, pos] for toasts
var _toast_cd := {}
var _knocks := {}              # pid -> [[time, victim pid], ...] (Uncle Rick)
var _rng := RandomNumberGenerator.new()
var _now := 0.0
var _sync_t := 0.0
var _sent := {}
var st := {"served": 0, "sips": 0, "passed_out": 0, "toasts": 0, "trips": 0, "whiffs": 0, "air_grabs": 0, "haymakers": 0, "bounced": 0, "shouts": 0, "flew": 0}

# client
var tab := {}                  # pid -> chips spent at the bar (drinks, scratchers, rounds)
var leds: Array = []           # every peer: the rail's LEDs (display-only keypads: each shows its viewer's own buzz and tab)

var shown := {}                # pid -> [buzz byte, flags] (flags 1 asleep, 2 hiccups, 4 foam)
var _tags := {}                # pid -> Label3D over their head
var _snore_t := 0.0
var _card_l := {}              # eid -> Label3D (scratcher panels)


func _init() -> void:
	id = "bar"
	steps = [0]


# ------------------------------------------------------------------ the drink rail (a ledge along the counter front, facing west)
## What sits along the rail, north to south: LEDs, the drinks (DRINKS indices), the bell.
## (2026-12-04, the shorter counter: 14 items 0.46 m apart instead of 15 at 0.78, two LEDs instead of three)
const RAIL := ["led", 0, 1, 2, 3, 4, 5, "led", 6, 7, 8, 9, 10, "bell"]
const RAIL_Z0 := -0.95         # casino coordinates: the first item
const RAIL_GAP := 0.46
const RAIL_TILT := 35.0
const RAIL_D := 0.3


static func rail_z(k: int) -> float:
	return RAIL_Z0 + k * RAIL_GAP


## THE CORNER: a short second rail on the counter's north return, for its stools (the main rail is round the
## corner, out of their sight): an LED and the four everyday drinks. Buttons "r<drink>", along x, facing north.
const RAIL2 := ["led", 0, 1, 7, 8]
const RAIL2_X0 := 11.75


static func rail2_c(k: int) -> Vector3:
	return L.at(Vector3(RAIL2_X0 + k * 0.5, L.BAR_H - 0.16, L.BAR_Z0 - 0.24))


static func rail2_n() -> Vector3:
	return Vector3(0, cos(deg_to_rad(RAIL_TILT)), -sin(deg_to_rad(RAIL_TILT)))


static func rail2_d() -> Vector3:   # across the ledge, toward the player (north)
	return Vector3(0, -sin(deg_to_rad(RAIL_TILT)), -cos(deg_to_rad(RAIL_TILT)))


## The rail item k's centre (world space).
static func rail_c(k: int) -> Vector3:
	return L.at(Vector3(L.BAR_X - L.BAR_D * 0.5 - 0.24, L.BAR_H - 0.16, rail_z(k)))


static func rail_n() -> Vector3:
	return Vector3(-sin(deg_to_rad(RAIL_TILT)), cos(deg_to_rad(RAIL_TILT)), 0)


static func rail_d() -> Vector3:   # across the ledge, toward the player (west)
	return Vector3(-cos(deg_to_rad(RAIL_TILT)), -sin(deg_to_rad(RAIL_TILT)), 0)


## Where drink i's button is on the rail (its RAIL index).
static func rail_of(i: int) -> int:
	return RAIL.find(i)


## Where you stand to press drink i (in front of its button).
static func drink_spot(i: int) -> Vector3:
	return L.at(Vector3(L.PATRON_X, 0, rail_z(rail_of(i))))


static func bell_spot() -> Vector3:
	return L.at(Vector3(L.PATRON_X, 0, rail_z(RAIL.find("bell"))))


## The drink whose button is nearest along the counter (shouting at Earl orders that one).
static func drink_near(pos: Vector3) -> int:
	var best := 0
	var bd := 1e9
	for i in DRINKS.size():
		var dz := absf(pos.z - L.C.z - rail_z(rail_of(i)))
		if dz < bd:
			bd = dz
			best = i
	return best


func build() -> void:
	var n := rail_n()
	var d := rail_d()
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	var zc := (rail_z(0) + rail_z(RAIL.size() - 1)) * 0.5
	var ln := rail_z(RAIL.size() - 1) - rail_z(0) + RAIL_GAP
	for k in RAIL.size():
		var it = RAIL[k]
		var c := rail_c(k)
		if str(it) == "led":
			var lk := Keypad.new(btn, self, "led%d." % k, 0, 0, 0)
			lk.build_led(self, c + n * 0.004, -d, n, 0.42, 0.2)
			if lk.lim != null:
				lk.lim_text("YOUR BUZZ AND TAB")
			leds.append(lk)
		elif str(it) == "bell":
			btn.add(self, "bell", self, Buttons.face(c, n, -d), {"glyph": "BELL", "label": "RING THE BELL: A ROUND FOR THE BAR",
				"color": L.BRASS, "size": Vector3(0.17, 0.05, 0.17), "glyph_h": 0.045, "round": true})
			if not Net.dedicated:
				var t := _rail_label("A ROUND\nFOR THE BAR", c + d * 0.0 + Vector3(0, 0, 0.27) + n * 0.003, 0.028, Color(1, 0.85, 0.4), lb)
				t.pixel_size = 0.028 / 40.0
		else:
			var dr: Dictionary = DRINKS[int(it)]
			var col: Color = dr.get("col", Color(0.95, 0.85, 0.3))
			btn.add(self, "d%d" % int(it), self, Buttons.face(c + d * 0.045, n, -d), {"glyph": "FREE" if int(dr.price) == 0 else str(dr.price),
				"label": "%s (%s)" % [dr.name, "FREE" if int(dr.price) == 0 else "%d CHIPS" % int(dr.price)], "color": col,
				"size": Vector3(0.28, 0.05, 0.12), "glyph_h": 0.06})
			if not Net.dedicated:
				_rail_label(str(dr.name), c - d * 0.095 + n * 0.003, 0.04, col.lightened(0.35), lb)
	_corner_rail()
	# the ledge itself (and a collider under it: nobody walks into the rail)
	Build.collider(self, Vector3(0.36, 0.86, ln), L.at(Vector3(L.BAR_X - L.BAR_D * 0.5 - 0.18, 0.43, zc)))
	if not Net.dedicated:
		var top := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(ln, 0.04, RAIL_D)
		top.mesh = bm
		top.rotation = Vector3.ZERO
		top.material_override = Build.mat(L.PANEL.darkened(0.2))
		top.transform = Buttons.face(L.at(Vector3(L.BAR_X - L.BAR_D * 0.5 - 0.24, L.BAR_H - 0.16, zc)) - n * 0.02, n, -d)
		add_child(top)
		var trim := MeshInstance3D.new()
		var tm := BoxMesh.new()
		tm.size = Vector3(ln, 0.03, 0.03)
		trim.mesh = tm
		trim.material_override = Build.mat(L.BRASS)
		trim.transform = Buttons.face(L.at(Vector3(L.BAR_X - L.BAR_D * 0.5 - 0.24, L.BAR_H - 0.16, zc)) + d * (RAIL_D * 0.5) - n * 0.01, n, -d)
		add_child(trim)


## The corner rail on the north return (the same parts as the main rail, turned to face north).
func _corner_rail() -> void:
	var n := rail2_n()
	var d := rail2_d()
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	for k in RAIL2.size():
		var it = RAIL2[k]
		var c := rail2_c(k)
		if str(it) == "led":
			var lk := Keypad.new(btn, self, "led2.", 0, 0, 0)
			lk.build_led(self, c + n * 0.004, -d, n, 0.42, 0.2)
			if lk.lim != null:
				lk.lim_text("YOUR BUZZ AND TAB")
			leds.append(lk)
			continue
		var dr: Dictionary = DRINKS[int(it)]
		var col: Color = dr.get("col", Color(0.95, 0.85, 0.3))
		btn.add(self, "k0.r%d" % int(it), self, Buttons.face(c + d * 0.045, n, -d), {"glyph": "FREE" if int(dr.price) == 0 else str(dr.price),
			"label": "%s (%s)" % [dr.name, "FREE" if int(dr.price) == 0 else "%d CHIPS" % int(dr.price)], "color": col,
			"size": Vector3(0.28, 0.05, 0.12), "glyph_h": 0.06})
		if not Net.dedicated:
			var l := _rail_label(str(dr.name), c - d * 0.095 + n * 0.003, 0.04, col.lightened(0.35), lb)
			l.transform = Buttons.face(c - d * 0.095 + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
	var ln := RAIL2.size() * 0.5
	var xc := RAIL2_X0 + (RAIL2.size() - 1) * 0.25
	Build.collider(self, Vector3(ln, 0.86, 0.36), L.at(Vector3(xc, 0.43, L.BAR_Z0 - 0.18)))
	if Net.dedicated:
		return
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(ln, 0.04, RAIL_D)
	top.mesh = bm
	top.material_override = Build.mat(L.PANEL.darkened(0.2))
	top.transform = Buttons.face(L.at(Vector3(xc, L.BAR_H - 0.16, L.BAR_Z0 - 0.24)) - n * 0.02, n, -d)
	add_child(top)
	var trim := MeshInstance3D.new()
	var tm := BoxMesh.new()
	tm.size = Vector3(ln, 0.03, 0.03)
	trim.mesh = tm
	trim.material_override = Build.mat(L.BRASS)
	trim.transform = Buttons.face(L.at(Vector3(xc, L.BAR_H - 0.16, L.BAR_Z0 - 0.24)) + d * (RAIL_D * 0.5) - n * 0.01, n, -d)
	add_child(trim)


func _rail_label(text: String, at: Vector3, h: float, col: Color, lb: Basis) -> Label3D:
	var l := Label3D.new()
	l.text = text
	l.font_size = 40
	l.pixel_size = h / 40.0
	l.modulate = col
	l.outline_size = 8
	l.outline_modulate = Color(0.08, 0.04, 0.02)
	l.double_sided = false
	l.width = 2000
	l.transform = Buttons.face(at, rail_n(), -rail_d()) * Transform3D(lb, Vector3.ZERO)
	add_child(l)
	return l


const ORDER_W := 0.95


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


# ------------------------------------------------------------------ buzz helpers

func buzz_of(pid: int) -> float:
	return float(buzz.get(pid, 0.0))


static func level_for(b: float) -> int:
	var l := 0
	for i in LEVELS.size():
		if b >= float(LEVELS[i][1]):
			l = i
	return l


func level_of(pid: int) -> int:
	return 4 if asleep.has(pid) else level_for(buzz_of(pid))


func add_buzz(pid: int, n: float) -> void:
	if asleep.has(pid):
		return
	buzz[pid] = clampf(buzz_of(pid) + n, 0.0, 100.0)


func voice_fx(pid: int) -> String:
	if asleep.has(pid):
		return ""   # snoring instead (clients play it)
	if jitters.has(pid):
		return "panic"
	return ["", "tipsy", "drunk", "wasted", "wasted"][level_of(pid)]


## At the counter: along its front (the drink rail, the west stools) or at its north return (those stools).
static func at_counter(pos: Vector3) -> bool:
	var d := pos - L.C
	if d.y >= 2.5:
		return false
	var front := d.x > L.BAR_X - 2.3 and d.x < L.BAR_X and d.z > L.BAR_Z0 - 0.5 and d.z < L.BAR_Z1 + 0.5
	var ret := d.x > L.BAR_X - 1.0 and d.x < L.RET_X1 and d.z > L.BAR_Z0 - 1.6 and d.z < L.BAR_Z0
	return front or ret


# ------------------------------------------------------------------ ordering

## Server: Earl takes an order (shout = to the front of the queue). Returns "" or why not.
func order(pid: int, i: int, shout := false) -> String:
	if i < 0 or i >= DRINKS.size():
		return "?"
	var d: Dictionary = DRINKS[i]
	var boozy := float(d.get("buzz", 0)) != 0.0
	if boozy and cut.has(pid):
		flash(pid, "CUT OFF %d s\nWATER'S FREE" % ceili(cut[pid]))
		return "cut"
	if d.id == "grandma" and cheats.has(pid):
		flash(pid, "NO PUNCH\nFOR CHEATS")
		return "cheat"
	for q in _queue:
		if int(q[0]) == pid:
			return "queued"
	if int(d.price) > 0 and not casino.spend(pid, int(d.price)):
		flash(pid, "NOT ENOUGH CHIPS")
		return "chips"
	tab[pid] = int(tab.get(pid, 0)) + int(d.price)
	var r: Dictionary = night_row_of(pid)
	if not r.is_empty() and boozy:
		r.drinks = int(r.drinks) + 1
	if shout:
		_queue.push_front([pid, i])
		st.shouts += 1
		sfx("announce", L.at(Vector3(L.EARL_X, 1.6, EARL_Z)), 0.8, 0.8)
		flash(pid, "WHAT? OH,\nA %s" % d.name, Color(1, 0.85, 0.4))
	else:
		_queue.append([pid, i])
	return ""


## A message on this player's rail LEDs (every one of them: whichever they're looking at).
func flash(pid: int, text: String, col := Color(1, 0.4, 0.35), secs := 2.5) -> void:
	for lk in leds:
		lk.flash(pid, text, col, secs)


## Machine buttons: "d<i>" (order DRINKS[i]), "bell" (a round for the counter).
func on_button(pid: int, bid: String) -> void:
	if bid == "bell":
		buy_round(pid)
	elif drink_of(bid) >= 0:
		var i := drink_of(bid)
		if order(pid, i) == "":
			flash(pid, "POURING\n%s" % DRINKS[i].name, Color(0.5, 1, 0.45), 2.0)


## Client: a boozy drink isn't lit while Earl has cut me off.
func button_lit(bid: String) -> bool:
	if drink_of(bid) >= 0 and int(casino.me.get("cut", 0)) > 0:
		return float(DRINKS[drink_of(bid)].get("buzz", 0)) == 0.0
	return true


## The drink a rail button orders: "d<i>" on the main rail, "k0.r<i>" on the corner rail; -1 = not a drink.
static func drink_of(bid: String) -> int:
	if bid.begins_with("k0.r"):
		return int(bid.substr(4))
	if bid.begins_with("d"):
		return int(bid.substr(1))
	return -1


## The corner rail is a place of its own ("k0": its own PLAY zone, so the main rail's zone doesn't grow round the
## L and cover the counter top where the mugs stop), but anyone may be in it at once, like the main rail.
func shared_place(place: String) -> bool:
	return place == "k0"


## Client: no prompt over the rail (2026-12-05, the owner: the bar works without the "[LMB] Order  EARL'S" hint).
## Aiming at the rail and left-clicking still orders (from a stool too); only the label is gone.
func play_label(_place: String) -> String:
	return ""


func night_row_of(pid: int) -> Dictionary:
	return casino.night_row(pid)


## The bell: a round of SUDS for everyone at the counter (10 chips each, paid by the ringer).
func buy_round(pid: int) -> String:
	var at: Array = []
	for p in inside_players():
		if at_counter(p.global_position):
			at.append(p.peer_id)
	if at.is_empty():
		return "nobody"
	if not casino.spend(pid, 10 * at.size()):
		flash(pid, "A ROUND IS %d" % (10 * at.size()))
		return "chips"
	tab[pid] = int(tab.get(pid, 0)) + 10 * at.size()
	sfx("bell", L.at(Vector3(L.BAR_X, L.BAR_H + 0.2, L.BELL_Z)), 1.0, 1.0)
	casino.pop(-1, L.at(Vector3(L.BAR_X, L.BAR_H + 1.4, L.BELL_Z)), "ROUND ON %s!" % mode.pname_of(pid).to_upper(), casino.POP_GOLD, 1.2)
	for q in at:
		if not cut.has(q):
			_queue.append([q, 0])
	return ""


func _serve() -> void:
	if _queue.is_empty():
		return
	var q: Array = _queue.pop_front()
	var pid := int(q[0])
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return
	var d: Dictionary = DRINKS[int(q[1])]
	var tz := clampf(p.global_position.z - L.C.z, L.BAR_Z0 + 0.3, L.BAR_Z1 - 0.3)
	var wild := _rng.randf() < 0.08 and q.size() < 3   # Earl is having a day (never twice for one order)
	var from := L.at(Vector3(L.BAR_X - 0.1, L.BAR_H + 0.16, EARL_Z))
	var dir := signf(tz - EARL_Z)
	if dir == 0.0:
		dir = 1.0
	if absf(tz - EARL_Z) < 0.6:
		from.z = L.C.z + tz - dir * 0.6
	var pd: Vector3 = p.global_position - L.C
	if pd.z < L.BAR_Z0 and pd.x > L.BAR_X - 0.2:
		# (at the counter's north return: Earl sets it on the return's far edge and slides it across to you)
		tz = L.BAR_Z0 + 0.2
		dir = -1.0
		from = L.at(Vector3(clampf(pd.x, L.BAR_X + L.BAR_D * 0.5 + 0.25, L.RET_X1 - 0.25), L.BAR_H + 0.16, L.BAR_Z0 + 0.62))
	st.served += 1
	if d.get("card", false):
		_spawn_card(pid, from + Vector3(0, 0.02, 0), dir, tz)
		return
	var e = casino.spawn_prop(from, _mug_data(d))
	var b := float(d.buzz)
	if b < 0.0:
		b = _rng.randf_range(5.0, 30.0)   # swamp juice: Earl's mystery recipe
	mugs[e.eid] = {"d": int(q[1]), "sips": SIPS, "b": b / SIPS, "by": pid, "idle": 0.0, "slide": tz, "wild": wild, "dir": dir}
	e.state = 0
	e.set_meta("last_toucher", pid)
	e.linear_velocity = Vector3(0, 0, dir * (SLIDE_SPEED * (2.2 if wild else 1.0)))
	sfx("tick", from, 0.8, 0.7)
	_trim_mugs()


func _mug_data(d: Dictionary) -> Dictionary:
	var col: Color = d.col
	var parts: Array
	if d.get("teapot", false):
		parts = [{"shape": "sphere", "radius": 0.13, "color": Color(0.95, 0.95, 0.98)},
			{"shape": "cyl", "radius": 0.025, "height": 0.14, "offset": Vector3(0.13, 0.03, 0), "rot": Vector3(0, 0, -50), "color": Color(0.95, 0.95, 0.98), "nocol": true},
			{"shape": "sphere", "radius": 0.04, "offset": Vector3(0, 0.13, 0), "color": col, "nocol": true}]
	elif d.get("bottle", false):   # PACIFICO: a clear lager bottle with a yellow label and a gold cap
		parts = [{"shape": "cyl", "radius": 0.045, "height": 0.2, "color": Color(0.98, 0.9, 0.55, 0.85)},
			{"shape": "cyl", "radius": 0.047, "height": 0.08, "offset": Vector3(0, -0.01, 0), "color": Color(1.0, 0.82, 0.08), "nocol": true},
			{"shape": "cyl", "radius": 0.048, "height": 0.012, "offset": Vector3(0, 0.03, 0), "color": Color(0.85, 0.15, 0.12), "nocol": true},
			{"shape": "cyl", "radius": 0.018, "height": 0.09, "offset": Vector3(0, 0.145, 0), "color": Color(0.98, 0.9, 0.55, 0.85), "nocol": true},
			{"shape": "cyl", "radius": 0.021, "height": 0.015, "offset": Vector3(0, 0.195, 0), "color": Color(0.85, 0.7, 0.2), "nocol": true}]
	elif d.id == "hot":
		parts = [{"shape": "cyl", "radius": 0.05, "height": 0.1, "color": Color(0.9, 0.9, 0.95, 0.7)},
			{"shape": "cyl", "radius": 0.042, "height": 0.07, "offset": Vector3(0, -0.005, 0), "color": col, "nocol": true}]
	elif d.id == "bubbly":
		parts = [{"shape": "cyl", "radius": 0.045, "height": 0.26, "color": col},
			{"shape": "cyl", "radius": 0.06, "height": 0.02, "offset": Vector3(0, -0.13, 0), "color": Color(0.9, 0.9, 0.95), "nocol": true}]
	else:
		parts = [{"shape": "cyl", "radius": 0.085, "height": 0.2, "color": col},
			{"shape": "cyl", "radius": 0.09, "height": 0.05, "offset": Vector3(0, 0.11, 0), "color": Color(1, 1, 0.95) if d.get("foam", false) else col.lightened(0.3), "nocol": true},
			{"size": Vector3(0.04, 0.12, 0.03), "offset": Vector3(0.11, 0.0, 0), "color": Color(0.85, 0.85, 0.9), "nocol": true}]
	return {"toy": "drink", "name": str(d.name), "parts": parts, "mass": 0.6, "friction": 0.12, "bounce": 0.1,
		"fragility": 0.0, "damp": 0.05, "adamp": 1.0, "status": ["FULL", "2 SIPS LEFT", "1 SIP LEFT", "empty"], "status_near": 6.0, "label_h": 0.3}


func _spawn_card(pid: int, from: Vector3, dir: float, tz: float) -> void:
	var e = casino.spawn_prop(from, {"toy": "scratch", "name": "SCRATCHER", "size": Vector3(0.22, 0.02, 0.32),
		"color": Color(0.95, 0.85, 0.3), "mass": 0.2, "friction": 0.15, "fragility": 0.0, "damp": 0.1})
	var syms: Array = []
	if _rng.randf() < _win_chance():
		var s: String = _pick_win()
		syms = [s, s, s]
	else:
		while true:
			syms = [SCRATCH_SYMS[_rng.randi() % 6], SCRATCH_SYMS[_rng.randi() % 6], SCRATCH_SYMS[_rng.randi() % 6]]
			if not (syms[0] == syms[1] and syms[1] == syms[2]):
				break
	cards[e.eid] = {"syms": syms, "shown": 0, "by": pid, "idle": 0.0, "price": int(DRINKS[SCRATCH].price)}
	e.set_meta("touch_only", pid)   # (fair play, 2026-12-03: only its buyer picks it up and scratches it; litter once scratched)
	mugs[e.eid] = {"d": SCRATCH, "sips": 0, "b": 0.0, "by": pid, "idle": 0.0, "slide": tz, "wild": false, "dir": dir, "card": true}
	e.linear_velocity = Vector3(0, 0, dir * SLIDE_SPEED)
	bcast("_c_card", [e.eid, "? ? ?"])


## Scratchers: P(any win) and which symbol, tuned to about a 90% return (casino_odds checks it).
const SCRATCH_WEIGHTS := {"GNOME": 18.0, "PIE": 7.0, "FLAMINGO": 3.0, "HORSESHOE": 1.2, "BISCUIT": 0.45, "TOILET": 0.15}
static func scratch_rtp() -> float:
	var tot := 0.0
	var ev := 0.0
	for k in SCRATCH_WEIGHTS:
		tot += SCRATCH_WEIGHTS[k]
	for k in SCRATCH_WEIGHTS:
		ev += SCRATCH_WEIGHTS[k] / tot * SCRATCH_PAY[k]
	return ev   # expected pay per win


func _win_chance() -> float:
	return 0.90 / scratch_rtp()


func _pick_win() -> String:
	var tot := 0.0
	for k in SCRATCH_WEIGHTS:
		tot += SCRATCH_WEIGHTS[k]
	var r := _rng.randf() * tot
	for k in SCRATCH_WEIGHTS:
		r -= SCRATCH_WEIGHTS[k]
		if r <= 0.0:
			return k
	return "GNOME"


## One scratcher's payout in chips (server; also the odds lab): plays a whole card.
func scratch_sim() -> int:
	if _rng.randf() < _win_chance():
		return int(DRINKS[SCRATCH].price) * int(SCRATCH_PAY[_pick_win()])
	return 0


func _trim_mugs() -> void:
	var live := 0
	for id in mugs.keys():
		if casino.alive(id) == null:
			mugs.erase(id)
			cards.erase(id)
		else:
			live += 1
	while live > MAX_MUGS:
		var worst := -1
		var wi := -1.0
		for id in mugs:
			var s: float = float(mugs[id].idle) + (100.0 if int(mugs[id].sips) == 0 else 0.0)
			if s > wi and not held(casino.alive(id)):
				wi = s
				worst = id
		if worst < 0:
			break
		_drop_mug(worst)
		live -= 1


func _drop_mug(id: int) -> void:
	var e = casino.alive(id)
	if e != null:
		game.fx("poof", e.global_position, 0.3)
		game.despawn(id)
	mugs.erase(id)
	cards.erase(id)


# ------------------------------------------------------------------ the loop

func tick(dt: float) -> void:
	_now += dt
	_serve_t -= dt
	if _serve_t <= 0.0 and not _queue.is_empty():
		_serve_t = SERVE_GAP
		_serve()
	for p in mode.players():
		_tick_player(p, dt)
	_tick_mugs(dt)
	for d in [cut, jitters, floaty, foam, giggle, nohic, _shout_cd, _toast_cd]:
		for k in d.keys():
			d[k] -= dt
			if d[k] <= 0.0:
				d.erase(k)
				if d == floaty:
					var p = game.players_by_peer.get(k)
					if p != null and is_instance_valid(p):
						p.gravity_scale = 1.0
	for k in fire.keys():
		fire[k] -= dt
		if fire[k] <= 0.0:
			fire.erase(k)
			_breathe_fire(k)
	_sync(dt)


func _tick_player(p, dt: float) -> void:
	var pid: int = p.peer_id
	var pr: int = pressed(pid)
	var inside: bool = L.inside(p.global_position)
	# Order / ring the bell / sip / scratch
	if inside and (pr & 8) and p.vehicle == null and p.knocked <= 0.0:
		var h = p.grab_target
		if h != null and is_instance_valid(h) and mugs.has(h.eid):
			if cards.has(h.eid):
				_scratch(p, h)
			else:
				sip(p, h)
	# Just shout
	if inside and at_counter(p.global_position) and not _shout_cd.has(pid) and mode.voice_level(pid) > SHOUT:
		_shout_cd[pid] = 4.0
		order(pid, drink_near(p.global_position), true)
	# Buzz
	var b := buzz_of(pid)
	if b > 0.0 or _sober.has(pid):
		b -= DECAY * dt
		var lst: Array = _sober.get(pid, [])
		for s in lst:
			b -= float(s[0]) * dt
			s[1] = float(s[1]) - dt
		lst = lst.filter(func(s): return float(s[1]) > 0.0)
		if lst.is_empty():
			_sober.erase(pid)
		else:
			_sober[pid] = lst
		buzz[pid] = clampf(b, 0.0, 100.0)
	if asleep.has(pid):
		asleep[pid] -= dt
		p.knocked = maxf(p.knocked, 0.3)
		if asleep[pid] <= 0.0:
			asleep.erase(pid)
			buzz[pid] = WAKE_AT
			cut[pid] = CUT_OFF
			casino.pop_head(pid, "CUT OFF", casino.POP_RED)   # (Earl: "You're done, pal.")
	elif buzz_of(pid) >= float(LEVELS[4][1]):
		_pass_out(p)
	var lv := level_of(pid)
	if lv != int(_lvl.get(pid, 0)):
		if lv > int(_lvl.get(pid, 0)) and lv < 4:
			casino.pop_head(pid, str(LEVELS[lv][0]), casino.POP_PINK)
		_lvl[pid] = lv
	var want: Dictionary = MODS[lv].duplicate()
	if jitters.has(pid):
		want["turn"] = float(want.get("turn", 1.0)) * 1.25
	if p.mods != want:
		p.mods = want
	# Hiccups
	if (lv >= 1 or giggle.has(pid)) and not nohic.has(pid) and not asleep.has(pid):
		_hic_t[pid] = float(_hic_t.get(pid, _rng.randf_range(6.0, 20.0))) - dt
		if _hic_t[pid] <= 0.0:
			_hic_t[pid] = _rng.randf_range(3.0, 8.0) if giggle.has(pid) else _rng.randf_range(6.0, 20.0)
			hiccup(p)
	# Drunk hands (pre-empted before the player's own step this tick: game ticks the mode first)
	var empty: bool = p.grab_target == null and p.vehicle == null and p.knocked <= 0.0
	if lv >= 2 and empty and (pr & 2) and _rng.randf() < GRAB_MISS:
		p.grab_lock = true   # this press grabs the air
		st.air_grabs += 1
		game.fx("poof", p.global_position + p.facing * 0.7 + Vector3.UP * 0.4, 0.25)
	if lv >= 3 and empty and (pr & 4) and p.slap_cd <= 0.0 and _rng.randf() < WHIFF:
		p.slap_cd = 0.6   # the swing misses everything...
		st.whiffs += 1
		p.knock(1.2)      # ...and you spin round and fall over
		p.angular_velocity = Vector3(0, 9.0, 0)
		p.apply_central_impulse(Vector3.UP * 2.0 * p.mass)
		sfx("oof", p.global_position, 1.0, 1.2)
	# Wasted + sprinting: you might trip
	if lv == 3 and (buttons(pid) & 16) and Vector2(p.linear_velocity.x, p.linear_velocity.z).length() > 3.0 and p.knocked <= 0.0 \
			and _rng.randf() < TRIP_RATE * dt:
		st.trips += 1
		p.knock(1.2)
		p.apply_central_impulse((p.facing * 2.0 + Vector3.UP * 1.5) * p.mass)
		sfx("oof", p.global_position, 0.8, 1.0)


func _pass_out(p) -> void:
	var pid: int = p.peer_id
	asleep[pid] = NAP
	buzz[pid] = 100.0
	st.passed_out += 1
	_sober.erase(pid)
	if p.grab_target != null:
		p._release()
	p.knock(NAP)
	casino.pop_head(pid, "Z z z", Color(0.7, 0.8, 1.0), 1.4, true)   # (everyone sees who passed out)
	if casino.tables.has("craps") and casino.tables.craps.has_method("in_pit") and casino.tables.craps.in_pit(p.global_position):
		casino.throw_out(p, "napping on the craps table")
		st.bounced += 1


## A sip from the mug in your hands.
func sip(p, e) -> void:
	var pid: int = p.peer_id
	var mg: Dictionary = mugs[e.eid]
	if int(mg.sips) <= 0:
		casino.pop(pid, e.global_position + Vector3.UP * 0.5, "EMPTY", casino.POP_GREY, 0.8)   # (throw it at someone)
		return
	var d: Dictionary = DRINKS[int(mg.d)]
	if float(d.get("buzz", 0)) != 0.0 and cut.has(pid):
		casino.pop(pid, e.global_position + Vector3.UP * 0.5, "CUT OFF", casino.POP_RED, 0.8)   # (Earl: "You're done, pal.")
		return
	mg.sips = int(mg.sips) - 1
	e.state = SIPS - int(mg.sips)
	st.sips += 1
	add_buzz(pid, float(mg.b))
	if d.has("sober"):
		var lst: Array = _sober.get(pid, [])
		lst.append([float(d.sober) / float(d.over), float(d.over) / SIPS])
		_sober[pid] = lst
	if d.get("cure", false):
		nohic[pid] = 90.0
		giggle.erase(pid)
		_hic_t.erase(pid)
	if d.get("jitters", false):
		jitters[pid] = 15.0
	if d.get("float", false):
		floaty[pid] = 15.0
		p.gravity_scale = 0.45
	if d.get("foam", false):
		foam[pid] = 20.0
	if d.get("giggle", false):
		giggle[pid] = 40.0
	if d.get("fire", false) and not fire.has(pid):
		fire[pid] = 5.0
	if d.id == "pickle":
		casino.pop_head(pid, "NO HICCUPS", Color(0.7, 0.85, 0.3))   # (pickle juice. Disgusting.)
	sfx("gulp", p.global_position + Vector3.UP * 1.4, 0.9, _rng.randf_range(0.9, 1.15))
	_toast(p, mg)


func _breathe_fire(pid: int) -> void:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return
	var at: Vector3 = p.global_position + Vector3.UP * 1.3 + p.facing * 0.6
	game.fx("fire", at, 0.6)
	for q in mode.players():
		if q != p and q.global_position.distance_to(at) < 1.6:
			q.apply_central_impulse((p.facing * 4.0 + Vector3.UP * 1.5) * q.mass)


func hiccup(p) -> void:
	var pid: int = p.peer_id
	hiccups[pid] = int(hiccups.get(pid, 0)) + 1
	if p.vehicle == null and p.knocked <= 0.0:
		p.apply_central_impulse(Vector3.UP * 2.2 * p.mass)
	game.fx("hiccup", p.global_position + Vector3.UP * 1.9, 0.25)


func _scratch(p, e) -> void:
	var c: Dictionary = cards[e.eid]
	if int(c.shown) >= 3:
		return   # (already scratched: litter it)
	if int(c.by) != p.peer_id:
		return   # (fair play: somebody else's ticket)
	c.shown = int(c.shown) + 1
	if int(c.shown) >= 3 and e.has_meta("touch_only"):
		e.remove_meta("touch_only")
	var syms: Array = c.syms
	var txt := ""
	for i in 3:
		txt += (str(syms[i]) if i < int(c.shown) else "?") + ("  " if i < 2 else "")
	sfx("puff", e.global_position, 0.6, 1.6)
	if int(c.shown) == 3:
		if syms[0] == syms[1] and syms[1] == syms[2]:
			var win := int(c.price) * int(SCRATCH_PAY[syms[0]])
			txt += "\nWIN %d!" % win
			casino.add_chips(p.peer_id, win, true)
			var r: Dictionary = casino.night_row(p.peer_id)
			if not r.is_empty():
				r.won = int(r.won) + win
				r.best = maxi(int(r.best), win)
			casino.result_fx("bar", p.peer_id, int(c.price), win)   # (the win effect over the card, like any table)
			sfx("cash", e.global_position, 1.0, 1.0)
			if int(SCRATCH_PAY[syms[0]]) >= 20:
				callout("%s won %d on a scratcher!" % [p.pname, win])
		else:
			txt += "\nno luck"
			var r: Dictionary = casino.night_row(p.peer_id)
			if not r.is_empty():
				r.lost = int(r.lost) + int(c.price)
			casino.result_fx("bar", p.peer_id, int(c.price), 0)
	bcast("_c_card", [e.eid, txt])


## CHEERS: 3 or more people within 3 m sip within 2 s of each other. The house pays 10 chips each
## (once a minute each), once per drink and never more than that drink cost: three people sipping free
## WATER used to make 10 chips a minute each, a Smuckbucks farm through the cashier (2026-12-03 bug pass).
func _toast(p, mg: Dictionary) -> void:
	_sips = _sips.filter(func(s): return _now - float(s[1]) < TOAST_WINDOW)
	_sips.append([p.peer_id, _now, p.global_position, mg])
	var group: Array = []
	for s in _sips:
		if (s[2] as Vector3).distance_to(p.global_position) < TOAST_R and not group.has(s[0]):
			group.append(s[0])
	if group.size() < 3:
		return
	st.toasts += 1
	sfx("clink", p.global_position + Vector3.UP * 1.5, 1.2, 1.0)
	game.fx("poof", p.global_position + Vector3.UP * 2.0, 0.8)
	var paid := {}
	for s in _sips:
		var pid := int(s[0])
		var m: Dictionary = s[3]
		var n := mini(TOAST_CHIPS, int(DRINKS[int(m.d)].price))
		if not group.has(pid) or paid.has(pid) or _toast_cd.has(pid) or m.get("toasted", false):
			continue
		paid[pid] = true
		m["toasted"] = true
		if n > 0:
			_toast_cd[pid] = 60.0
			casino.add_chips(pid, n, true)
			casino.pop_head(pid, "CHEERS +%d" % n, casino.POP_GOLD, 1.0, true)
		else:
			casino.pop_head(pid, "CHEERS", casino.POP_GOLD, 1.0, true)
	_sips.clear()


func _tick_mugs(dt: float) -> void:
	for id in mugs.keys():
		var e = casino.alive(id)
		if e == null:
			mugs.erase(id)
			cards.erase(id)
			continue
		var mg: Dictionary = mugs[id]
		if held(e):
			mg.slide = null
			mg.idle = 0.0
			continue
		mg.idle = float(mg.idle) + dt
		if mg.slide != null:
			var z: float = e.global_position.z - L.C.z
			var past: bool = (z - float(mg.slide)) * float(mg.dir) > -0.25
			if mg.wild:
				if absf(z) > 30.0 or e.global_position.y < L.BAR_H - 0.3:
					mg.slide = null
					st.flew += 1
					if not cards.has(id) and int(mg.sips) == SIPS:   # (it's paid for: Earl pours another, free, and slides it gently)
						_queue.push_front([int(mg.by), int(mg.d), "calm"])
			elif past:
				e.linear_velocity *= 0.25
				mg.slide = null
			else:
				e.linear_velocity.z = float(mg.dir) * SLIDE_SPEED   # keep sliding (the slick top barely slows it)
		var limit := 8.0 if int(mg.sips) == 0 or (cards.has(id) and int(cards[id].shown) >= 3) else 40.0
		if float(mg.idle) > limit or e.global_position.y < L.C.y - 5.0:
			_drop_mug(id)


# ------------------------------------------------------------------ slaps: haymakers + Uncle Rick

func on_slap(a, b) -> void:
	if not b.has_meta("is_player") or not L.inside(a.global_position):
		return
	var pid: int = a.peer_id
	if level_of(pid) >= 3:
		st.haymakers += 1
		b.apply_central_impulse((a.facing * 6.0 + Vector3.UP * 2.5) * b.mass * HAYMAKER)
		b.knock(1.2)
		a.slap_cd = 0.9   # a haymaker takes a while to wind up again
	var lst: Array = _knocks.get(pid, [])
	lst = lst.filter(func(k): return _now - float(k[0]) < 20.0)
	lst.append([_now, b.peer_id])
	_knocks[pid] = lst
	var who := {}
	for k in lst:
		who[k[1]] = true
	if who.size() >= 3:
		_knocks.erase(pid)
		st.bounced += 1
		casino.throw_out(a, "knocking everybody over")


# ------------------------------------------------------------------ the next match (hiccups only)

func teardown() -> void:
	var ids: Array = []
	for pid in buzz:
		if level_of(pid) >= 3:
			ids.append(pid)
	# Only the bodies the bar changed (a drink's mods, moon milk's low gravity): since 2026-12-05 this also runs
	# mid-lobby when SMUCKO'S closes, and it used to reset everyone in the yard (v0.25.2 review).
	for p in mode.players():
		var pid: int = p.peer_id
		if buzz.has(pid) or _lvl.has(pid):
			p.mods = {}
		if floaty.has(pid):
			p.gravity_scale = 1.0
	buzz.clear()
	_lvl.clear()
	floaty.clear()
	# The hangover is for the next match: not when the casino just closes with the yard still up (casino_area.gd
	# _free sets mode.casino to null first), and only one (closes used to stack them)
	var closing: bool = mode != null and is_instance_valid(mode) and mode.get("casino") == null
	if not ids.is_empty() and game != null and not closing:
		var old = game.get_node_or_null("CasinoHangover")
		if old != null and not old.is_queued_for_deletion():
			for pid in ids:
				if not old.ids.has(pid):
					old.ids.append(pid)
			return
		var h := Hangover.new()
		h.name = "CasinoHangover"
		h.game = game
		h.ids = ids
		game.add_child(h)


## Lives on the game (not the lobby) for the first 20 s of the next match: those who were WASTED hiccup
## (a sound, a tiny hop, a puff). No control effect, nothing else carries over.
class Hangover extends Node:
	var game
	var ids: Array = []
	var t := 0.0
	var _next := {}
	var count := {}
	var _mode = null
	func _physics_process(dt: float) -> void:
		if game == null or game.mode == null or game.mode_id == "lobby" and t == 0.0 and _mode == null:
			return
		if _mode == null:
			_mode = game.mode
		if game.mode != _mode:
			queue_free()
			return
		t += dt
		for pid in ids:
			var p = game.players_by_peer.get(pid)
			if p == null or not is_instance_valid(p):
				continue
			_next[pid] = float(_next.get(pid, 1.0 + randf() * 2.0)) - dt
			if _next[pid] <= 0.0:
				_next[pid] = randf_range(3.0, 6.0)
				count[pid] = int(count.get(pid, 0)) + 1
				if p.vehicle == null and p.knocked <= 0.0:
					p.apply_central_impulse(Vector3.UP * 2.0 * p.mass)
				game.fx("hiccup", p.global_position + Vector3.UP * 1.9, 0.25)
		if Net.lab == "drunk" and t > 20.5:
			var me = game.players_by_peer.get(1)
			var mods_clean: bool = me != null and me.get("mods") != null and (me.mods as Dictionary).is_empty()
			var other := 0
			for pid in game.players_by_peer:
				if not ids.has(pid):
					other += int(count.get(pid, 0))
			var ok: bool = int(count.get(1, 0)) >= 2 and other == 0 and mods_clean and game.mode_id != "lobby" and not ids.has(902)
			print("LAB drunk_hangover %s" % JSON.stringify({"ok": ok, "mode": game.mode_id, "host_hics": int(count.get(1, 0)), "others": other, "mods_clean": mods_clean, "ids": ids}))
			game.get_tree().quit()
		if t > 20.0 and Net.lab != "drunk":
			queue_free()


# ------------------------------------------------------------------ client state

func my_state(p) -> Dictionary:
	var pid: int = p.peer_id
	var d := {"buzz": int(roundf(buzz_of(pid))), "lv": level_of(pid), "tab": int(tab.get(pid, 0))}
	if cut.has(pid):
		d["cut"] = ceili(cut[pid])
	var h = p.grab_target
	if h != null and is_instance_valid(h) and mugs.has(h.eid):
		d["mug"] = 2 if cards.has(h.eid) else (1 if int(mugs[h.eid].sips) > 0 else 3)   # (the key chip: sip / scratch)
	return d


func _sync(dt: float) -> void:
	_sync_t += dt
	if _sync_t < 0.2:
		return
	_sync_t = 0.0
	var all := {}
	for p in mode.players():
		var pid: int = p.peer_id
		var b := int(roundf(buzz_of(pid)))
		var fl := (1 if asleep.has(pid) else 0) | (2 if level_of(pid) >= 1 or giggle.has(pid) else 0) | (4 if foam.has(pid) else 0)
		if b > 0 or fl != 0:
			all[pid] = [b, fl]
	if all != _sent:
		_sent = all
		bcast("_c_buzz", [all])


func on_join(pid: int) -> void:
	to_peer(pid, "_c_buzz", [_sent])
	for id in cards:
		var c: Dictionary = cards[id]
		var txt := ""
		for i in 3:
			txt += (str(c.syms[i]) if i < int(c.shown) else "?") + ("  " if i < 2 else "")
		to_peer(pid, "_c_card", [id, txt])


@rpc("authority", "call_remote", "reliable")
func _c_buzz(all: Dictionary) -> void:
	shown = all


@rpc("authority", "call_remote", "reliable")
func _c_card(eid: int, txt: String) -> void:
	if Net.dedicated:
		return
	var e = game.entities.get(eid)
	if e == null or not is_instance_valid(e):
		return
	var l: Label3D = _card_l.get(eid)
	if l == null or not is_instance_valid(l):
		l = Build.label(e, "", Vector3(0, 0.25, 0), 26, Color(1, 0.95, 0.6))
		l.pixel_size = 0.004
		l.outline_size = 8
		Build.fade_near(l, 8.0)
		_card_l[eid] = l
	l.text = txt


## Client: what my own buzz is (0..100) as the server last sent it.
func my_buzz() -> float:
	var me := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var s = shown.get(me)
	return float(s[0]) if s != null else 0.0


func my_flags() -> int:
	var me := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var s = shown.get(me)
	return int(s[1]) if s != null else 0


## Client: little marks over drunk heads (others see you stumble), snoring, foam moustaches.
func _process(dt: float) -> void:
	if Net.dedicated or game == null:
		return
	_draw_leds()
	_snore_t -= dt
	var snore := _snore_t <= 0.0
	if snore:
		_snore_t = 1.6
	for pid in _tags.keys():
		if not shown.has(pid) or not is_instance_valid(_tags[pid]):
			if is_instance_valid(_tags[pid]):
				_tags[pid].queue_free()
			_tags.erase(pid)
	for pid in shown:
		var p = game.players_by_peer.get(int(pid))
		if p == null or not is_instance_valid(p):
			continue
		var b := float(shown[pid][0])
		var fl := int(shown[pid][1])
		var lv := 4 if fl & 1 else level_for(b)
		var tag: Label3D = _tags.get(pid)
		if tag == null or not is_instance_valid(tag):
			tag = Build.label(p, "", Vector3(0, 1.55, 0), 40, Color(1, 0.6, 0.7))
			Interp.off(tag)   # bobs every frame
			tag.pixel_size = 0.006
			tag.outline_size = 8
			_tags[pid] = tag
		var txt: String = ["", "~", "~ ~", "@ @", "Z z z"][lv]
		if fl & 4:
			txt = ("foam  " + txt).strip_edges()
		tag.text = txt
		tag.modulate = [Color(1, 1, 1), Color(1, 0.7, 0.75), Color(1, 0.55, 0.6), Color(1, 0.4, 0.9), Color(0.7, 0.8, 1.0)][lv]
		tag.position.y = 1.55 + 0.05 * sin(Time.get_ticks_msec() * 0.004 + int(pid))
		if lv == 4 and snore:
			AudioS.at("snore", p.global_position + Vector3.UP * 0.6, 0.8)


## The rail's LEDs (each shows its viewer's own): BUZZED 52 / TAB 45, or CUT OFF.
func _draw_leds() -> void:
	if leds.is_empty():
		return
	var me_d: Dictionary = casino.me
	var b := my_buzz()
	var lv := level_for(b)
	var txt := "%s %d\nTAB %s" % [LEVELS[lv][0], int(roundf(b)), Chips.fmt(int(me_d.get("tab", 0)))]
	var col: Color = [Color(0.45, 1, 0.5), Color(1, 0.85, 0.3), Color(1, 0.6, 0.3), Color(1, 0.4, 0.5), Color(0.6, 0.7, 1)][lv]
	if int(me_d.get("cut", 0)) > 0:
		txt = "CUT OFF %d\nTAB %s" % [int(me_d.cut), Chips.fmt(int(me_d.get("tab", 0)))]
		col = Color(1, 0.4, 0.35)
	for lk in leds:
		lk.status = txt
		lk.status_col = col
		lk.redraw(0)


## The camera: after your first press at the rail it's at your eyes over the button you pressed (the counter,
## Earl and the rail's LEDs; you aim at the buttons). Walking away gives the orbit camera back.
func focus_xf(_p):
	if not btn.engaged(id):
		return null
	var at: Vector3 = btn.pos_of(id + "|" + str(btn.last_press.bid))
	if not at.is_finite():
		return null
	if str(btn.last_press.bid).begins_with("k0."):   # (the corner rail: from the north, over its buttons)
		var c2 := Vector3(at.x, L.C.y + L.BAR_H - 0.16, at.z)
		return {"xf": Transform3D(Basis(), c2 + Vector3(0.0, 0.95, -1.3)).looking_at(c2 + Vector3(0.0, 0.25, 0.8), Vector3.UP), "key": "r"}
	var k := clampi(int(roundf((at.z - L.C.z - RAIL_Z0) / RAIL_GAP)), 0, RAIL.size() - 1)
	var c := rail_c(k)
	return {"xf": Transform3D(Basis(), c + Vector3(-1.3, 0.95, 0.0)).looking_at(c + Vector3(0.8, 0.25, 0.0), Vector3.UP), "key": k}


## (No card, no prompt line: the rail, its LEDs and the mugs' own labels say it all. Holding a drink, {use}
## sips (the one key chip, "{use} sip"): the mug shows FULL / 2 SIPS LEFT / 1 SIP LEFT.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	match int(casino.me.get("mug", 0)):   # (holding a drink: one key chip, so nobody has to guess how to drink it)
		1:
			return "{use} sip"
		2:
			return "{use} scratch"
	return ""
