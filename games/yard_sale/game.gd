extends "res://scripts/modes/round_mode.gd"
## YARD SALE: the whole street is clearing out the garage at once. Price-tagged junk sits on the tables;
## grab it and drop it on YOUR coloured picnic blanket to bank it. Most value on your blanket when the
## clock runs out wins the round (best of 3). Design: jobs/yard_sale.md.
##
## Builder's notes (2026-11-28)
## - Banked value is live: it is whatever (value x health) is lying on your blanket right now. So anything
##   you bank can be taken back off it: raid a blanket whose owner isn't standing on it (standing on your
##   own blanket guards it: nobody can grab from it, but they can still slap things off it).
## - {grab} an item someone is carrying = snatch: the newest grabber keeps it, the old holder lets go and
##   has to let go of the button before grabbing again; the item can't be re-snatched for SNATCH_CD s.
##   {slap} on a carrier knocks them and they drop it (engine behaviour).
## - Carrying slows you by weight: an extra drag on the carrier, k = (mass - 4) * DRAG_PER_KG (max DRAG_MAX),
##   on top of the engine's "holding something" 0.7. Measured (ys_bank): TV = 40 % of empty walking speed.
## - Twists, timed as fractions of the round: Bargain Barb (an NPC shopper who buys things off the tables),
##   HALF PRICE! on one kind of item everywhere (blankets included), the Golden Flamingo on the pedestal,
##   and a rain shower: anything left on the tables or the lawn when it stops is soggy (x SOAK).
##   Repricing respawns the prop with the new value (clients only learn a prop's value at spawn); anyone
##   holding it is handed the new one.
## - What to tune: KINDS (values, masses), RESTOCK_*, DRAG_*, the EV_* timings, SOAK, BARB_*.
##   Labs: ys_bank (banking scores the value + carry weight slows you), ys_steal (guarded blanket can't be
##   grabbed, raiding moves the value, snatching from hands), ys_match (8 bots, a full match has a winner).
## - Late joiners get a blanket in the biggest gap on the ring. Dropped things stop on a blanket (it damps
##   anything slower than SETTLE_V); the blanket has no collider so nobody trips on its edge.
## - Ties on rounds won (three different round winners) go to the most value banked over the match.
## - Unfinished / ideas: no level.png yet (no screenshot taken: headless only). The rain is only splashes (no rain
##   particles or darker sky); Barb has no "haggling" with players (she could pay players for items).

const META := {
	"id": "yard_sale",
	"name": "YARD SALE",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Have the most valuable junk on your own blanket when the clock runs out.",
		"how": [
			"{grab} anything with a price tag and drop it on your coloured blanket. Heavy stuff is slow to carry.",
			"{grab} it out of someone's hands, {slap} carriers, raid blankets nobody is standing on.",
			"Watch for HALF PRICE, Bargain Barb buying off the tables, and the rain (soggy junk is worth less).",
			"Best of 3, %d s rounds. Level at the buzzer: overtime, the next sale on a blanket wins it." % ROUND_T,
		],
		"tip": "It's not stealing. It's a very aggressive negotiation.",
		"score": "Most valuable junk on your blanket at 60 s takes the round. {rounds}. Rain makes junk soggy.",
		"controls": [["{move}", "Move"], ["{grab}", "Pick up / snatch junk"], ["{slap}", "Slap a carrier / throw"], ["{jump}", "Jump"]],
		"team": "Free-for-all",
	},
	"settings": [
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,15,15,0,0,1",
	"labs": ["ys_bank", "ys_steal", "ys_match", "ys_check", "ys_overtime", "ys_big", "yard_sale_settings"],
}

const ROUND_T := 60.0
const HALF := 12.5            # fence square half size
const RING_R := 9.0           # blankets sit on this ring
const RING_IN := 5.9          # ...and late joiners on this inner one when the outer ring is full (review 3.16 S4)
const BL_GAP := 3.0           # centre to centre, the least between two blankets
const BL_R := 1.3             # blanket radius
const GUARD_R := 1.5          # owner this close to the blanket centre guards it
const TABLE_SIZE := Vector3(2.4, 0.8, 0.9)
const TABLES := [Vector3(-2.6, 0, -1.8), Vector3(2.6, 0, -1.8), Vector3(-2.6, 0, 1.8), Vector3(2.6, 0, 1.8)]
const SLOT_X := [-0.8, 0.0, 0.8]
const PEDESTAL := Vector3(0, 0, 0)
const PED_H := 0.7
const CORNER := Vector3(HALF - 1.3, 0, HALF - 1.3)   # Barb's gate
const SNATCH_CD := 1.0
const SETTLE_V := 4.2         # things slower than this stop on a blanket (slaps send them off faster)
const DRAG_PER_KG := 0.6
const DRAG_MAX := 13.0
const RESTOCK_EVERY := 5.0
const EV_BARB := 0.15         # fractions of the round
const EV_HALF := [0.3, 0.5]
const EV_FLAMINGO := 0.55
const EV_RAIN := [0.64, 0.72]
const RAIN_WARN := 3.0
const RAIN_LEN := 7.0
const SOAK := 0.6
const BARB_SPEED := 1.9
const BARB_BUY_T := 0.8
const BARB_REST := 4.5
const GOLD := Color(1.0, 0.78, 0.2)
const BOT_NAMES := ["Haggler", "Bargain", "Coupon", "Thrifty", "Clutter", "Junky", "Penny", "Dibs", "Lowball", "Garage", "Mothball",
	"Knickknack", "Doodad", "Trinket", "Rummage"]

## kind -> [name, value, mass, fragility, weight in the restock draw]
const KINDS := {
	"radio": ["Radio", 15, 3.0, 0.6, 3],
	"plant": ["Potted plant", 10, 3.0, 1.0, 2],
	"gnome": ["Gnome", 20, 8.0, 0.0, 3],
	"lamp": ["Lamp", 30, 6.0, 0.8, 3],
	"guitar": ["Guitar", 40, 5.0, 0.6, 2],
	"speaker": ["Speaker", 35, 10.0, 0.5, 2],
	"tv": ["TV", 90, 18.0, 0.5, 2],   # (review 3.16 S3: was 60, 1.5x the guitar for far more effort)
	"balloon": ["Helium balloon", 5, 0.5, 0.0, 1],   # holding it gives you a helium voice
	"flamingo": ["Golden Flamingo", 120, 14.0, 0.0, 0],
}

var items: Array = []         # item props in play (server)
var blankets := {}            # pid -> Vector3 centre (this round)
var _blanket_props: Array = []
var stash := {}               # pid -> $ on their blanket right now
var _clock := 0.0
var _restock_t := 0.0
var _ev := {}                 # event times this round (seconds)
var _ev_done := {}
var half_kind := ""
var rain_t := -1.0            # >0 while raining (seconds left)
var _rain_warn := -1.0
var _rain_fx := 0.0
var barb = null
var _barb_tgt = null
var _barb_buy := 0.0
var _barb_rest := 0.0
var _barb_state := "away"
var _barb_last := Vector3.ZERO
var _barb_moved := 0.0
var _barb_skip := false
# whole-match stats (awards)
var stolen := {}              # pid -> $ banked that came off someone else's blanket
var snatches := {}            # pid -> things snatched out of hands
var best_haul := {}           # pid -> best end-of-round stash
var broken := {}              # pid -> $ broken
var barb_bought := 0
var _halved := 0
var _soaked := 0
var _rains := 0
var match_banked := {}        # pid -> $ banked at the end of every round, added up (breaks ties on rounds won)
var _bot := {}                # pid -> bot memory
var my_bots: Array = []
var _bt := 0.0
var _lab_phase := 0
var _ys_t := 0.0
var _lab_obj = null
var _round_winners: Array = []
var _banked_total := 0
var _blanket_of := {}         # pid -> its blanket prop
var _ot_rounds := 0
var _ended_in_ot := false
var _ot_len := 0.0


func _init() -> void:
	round_time = ROUND_T
	cam_dist = 11.0
	cam_pitch = -38.0
	spawn_center = Vector3(0, 1.0, 5.0)
	kill_y = -6.0


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	wall_in(Vector3(-HALF - 4, -3, -HALF - 4), Vector3(HALF + 4, 0, HALF + 4))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(HALF * 2 + 8, 1, HALF * 2 + 8), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(HALF + 1.0, HALF + 1.0), 11, "nwe")
	for s in [-1.0, 1.0]:
		Build.fence_wall(self, Vector3(HALF * 2, 1.2, 0.2), Vector3(0, 0.6, s * HALF))
		Build.fence_wall(self, Vector3(0.2, 1.2, HALF * 2), Vector3(s * HALF, 0.6, 0))
	var use_model := not Net.dedicated and Build.Models.exists("furniture/table")
	for tp: Vector3 in TABLES:
		if use_model:
			Build.model(self, "furniture/table", tp, TABLE_SIZE, 0.0, true)
			Build.collider(self, TABLE_SIZE, tp + Vector3(0, TABLE_SIZE.y * 0.5, 0))
		else:
			Build.box(self, TABLE_SIZE, tp + Vector3(0, TABLE_SIZE.y * 0.5, 0), Color(0.92, 0.9, 0.84))
	# The pedestal for the Golden Flamingo.
	Build.cyl(self, 0.45, PED_H, PEDESTAL + Vector3(0, PED_H * 0.5, 0), Color(0.92, 0.92, 0.95))
	Build.cyl(self, 0.55, 0.08, PEDESTAL + Vector3(0, 0.04, 0), Color(0.75, 0.2, 0.2), Vector3.ZERO, false)
	Build.board(self, "YARD SALE", Vector3(0, 0, -HALF + 0.7), 0.0, 60)
	Build.board(self, "EVERYTHING MUST GO", Vector3(-6.5, 0, -HALF + 0.7), 0.0, 32)
	Build.board(self, "NO REFUNDS", Vector3(6.5, 0, -HALF + 0.7), 0.0, 32)
	Build.model(self, "survival/signpost", CORNER + Vector3(0.6, 0, 0.6), Vector3(0, 1.4, 0), 225.0)
	for k in 6:
		var a := TAU * k / 6.0 + 0.4
		Build.model(self, "furniture/cardboardBoxOpen", Vector3(cos(a), 0, sin(a)) * (HALF - 0.8), Vector3(0.7, 0, 0), rad_to_deg(a))


# ------------------------------------------------------------------ rounds (server)

func round_spawn(_pid: int, i: int) -> Vector3:
	return _ring_pos(i, maxi(everyone().size(), 1)) * 0.85 + Vector3.UP


func _ring_pos(i: int, n: int) -> Vector3:
	var a := TAU * i / maxf(n, 2.0) + PI * 0.5
	return Vector3(cos(a), 0, sin(a)) * RING_R


func setup_round(n: int) -> void:
	if Net.lab == "ys_match" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(7)
	elif Net.lab == "ys_steal" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(1)
	elif Net.lab == "ys_check" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(14)
	elif Net.lab == "ys_overtime" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(2)
		round_time = 3.0   # the buzzer before anyone has banked a thing: level on $0
	elif Net.lab == "ys_big" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(15)   # 16 players: the lobby cap
	for it in items:
		if is_instance_valid(it):
			game.despawn(it.eid)
	items.clear()
	for bp in _blanket_props:
		if is_instance_valid(bp):
			game.despawn(bp.eid)
	_blanket_props.clear()
	_blanket_of.clear()
	if barb != null and is_instance_valid(barb):
		game.despawn(barb.eid)
	barb = null
	_barb_state = "away"
	_barb_tgt = null
	blankets.clear()
	stash.clear()
	_bot.clear()
	half_kind = ""
	rain_t = -1.0
	_rain_warn = -1.0
	_clock = 0.0
	_restock_t = RESTOCK_EVERY
	_ev_done.clear()
	var rt := round_time
	_ev = {"barb": rt * EV_BARB, "half": rt * randf_range(EV_HALF[0], EV_HALF[1]),
		"flamingo": rt * EV_FLAMINGO, "rain": rt * randf_range(EV_RAIN[0], EV_RAIN[1])}
	# Blankets: one per player on a ring, in the player's colour. Start next to yours.
	var ps: Array = []
	for pid in everyone():
		var pl = game.players_by_peer.get(pid)
		if pl != null and is_instance_valid(pl):
			ps.append(pl)
	for i in ps.size():
		_give_blanket(ps[i], _ring_pos(i, ps.size()))
	if _is_unit_lab():
		round_time = 999.0
		return
	_restock(99)


func _give_blanket(p, c: Vector3) -> void:
	blankets[p.peer_id] = c
	stash[p.peer_id] = 0
	round_points[p.peer_id] = 0.0
	var col: Color = p.color
	if _blanket_of.has(p.peer_id) and is_instance_valid(_blanket_of[p.peer_id]):
		game.despawn(_blanket_of[p.peer_id].eid)
	_blanket_props.append(game.spawn("prop", c + Vector3(0, 0.012, 0), {"name": "",
		"parts": [{"shape": "cyl", "radius": BL_R, "height": 0.02, "color": col, "nocol": true}],
		"frozen": true, "nograb": true, "fragility": 0.0, "status": ["%s's blanket" % _nm(p.peer_id)],
		"status_near": 22.0, "label_h": 0.0}))
	_blanket_of[p.peer_id] = _blanket_props[-1]
	respawn(p, c - c.normalized() * 1.8 + Vector3.UP)


## Someone joined during the countdown (a mid-round joiner is benched: no blanket until the next round):
## the free spot furthest from the others.
func on_player_spawned(p) -> void:
	if round_n <= 0 or blankets.has(p.peer_id) or phase == "play":
		return
	_give_blanket(p, free_blanket_spot())


## The spot on the blanket ring furthest from every blanket; once that's under BL_GAP (a full ring), the
## inner ring between the ring and the tables too (review 3.16 S4: late blankets overlapped).
func free_blanket_spot() -> Vector3:
	var best := Vector3.ZERO
	var bd := -1.0
	for ring in [RING_R, RING_IN]:
		for i in 32:
			var a := TAU * i / 32.0 + PI * 0.5
			var c := Vector3(cos(a), 0, sin(a)) * float(ring)
			var d := 1e9
			for o in blankets.values():
				d = minf(d, c.distance_to(o))
			if d > bd + 0.01:
				bd = d
				best = c
		if bd >= BL_GAP:
			break
	return best


## Someone left: their blanket goes (what's on it is anyone's) and the restock follows the head count.
func recompute_target() -> void:
	for pid in blankets.keys():
		if game.players_by_peer.has(pid) and in_round(pid):
			continue
		blankets.erase(pid)
		stash.erase(pid)
		var bp = _blanket_of.get(pid)
		_blanket_of.erase(pid)
		if bp != null and is_instance_valid(bp):
			_blanket_props.erase(bp)
			game.despawn(bp.eid)
		for it in items:
			if is_instance_valid(it) and int(it.get_meta("bank", 0)) == pid:
				it.set_meta("bank", 0)
				it.set_meta("nograb", false)


func _is_unit_lab() -> bool:
	return Net.lab in ["ys_bank", "ys_steal", "ys_check"]


func _nm(pid: int) -> String:
	if Net.players.has(pid):
		return pname_of(pid)
	var p = game.players_by_peer.get(pid)
	return str(p.pname) if p != null and is_instance_valid(p) and str(p.pname) != "" else "someone"


# ------------------------------------------------------------------ items

func _item_data(kind: String) -> Dictionary:
	var k: Array = KINDS[kind]
	var d := {"name": k[0], "value": k[1], "mass": k[2], "fragility": k[3], "kind": kind, "base": k[0], "label_h": 0.7, "adamp": 2.0}
	match kind:
		"radio":
			d.merge({"parts": [{"shape": "box", "size": Vector3(0.45, 0.28, 0.22), "color": Color(0.6, 0.3, 0.2)}], "model": "furniture/radio", "label_h": 0.5})
		"plant":
			d.merge({"parts": [{"shape": "box", "size": Vector3(0.35, 0.6, 0.35), "color": Color(0.3, 0.6, 0.3)}], "model": "furniture/pottedPlant", "label_h": 0.7})
		"lamp":
			d.merge({"parts": [{"shape": "box", "size": Vector3(0.35, 1.1, 0.35), "color": Color(0.95, 0.9, 0.7)}], "model": "furniture/lampRoundFloor", "label_h": 0.9})
		"speaker":
			d.merge({"parts": [{"shape": "box", "size": Vector3(0.4, 0.6, 0.4), "color": Color(0.15, 0.15, 0.17)}], "model": "furniture/speaker", "label_h": 0.7})
		"tv":
			d.merge({"parts": [{"shape": "box", "size": Vector3(0.75, 0.55, 0.5), "color": Color(0.35, 0.3, 0.28)}], "model": "furniture/televisionVintage", "label_h": 0.65})
		"gnome":
			d["parts"] = [
				{"shape": "cyl", "radius": 0.17, "height": 0.32, "offset": Vector3(0, -0.08, 0), "color": Color(0.2, 0.35, 0.8)},
				{"shape": "box", "size": Vector3(0.38, 0.06, 0.38), "offset": Vector3(0, -0.25, 0), "color": Color(0.35, 0.25, 0.15)},
				{"shape": "sphere", "radius": 0.13, "offset": Vector3(0, 0.14, 0), "color": Color(1.0, 0.8, 0.65)},
				{"shape": "cyl", "radius": 0.1, "height": 0.24, "offset": Vector3(0, 0.33, 0), "color": Color(0.9, 0.15, 0.12)},
				{"shape": "sphere", "radius": 0.09, "offset": Vector3(0, 0.07, -0.08), "color": Color(0.97, 0.97, 0.97), "nocol": true},
			]
			d["label_h"] = 0.65
		"guitar":
			d["parts"] = [
				{"shape": "box", "size": Vector3(0.42, 0.12, 0.5), "color": Color(0.85, 0.45, 0.15)},
				{"shape": "box", "size": Vector3(0.09, 0.06, 0.65), "offset": Vector3(0, 0, -0.57), "color": Color(0.32, 0.2, 0.12)},
				{"shape": "box", "size": Vector3(0.13, 0.06, 0.16), "offset": Vector3(0, 0, -0.96), "color": Color(0.2, 0.12, 0.08)},
				{"shape": "cyl", "radius": 0.08, "height": 0.02, "offset": Vector3(0, 0.065, 0.02), "color": Color(0.1, 0.08, 0.06), "nocol": true},
			]
			d["label_h"] = 0.45
		"balloon":
			d["parts"] = [
				{"shape": "box", "size": Vector3(0.16, 0.12, 0.16), "offset": Vector3(0, -0.4, 0), "color": Color(0.55, 0.55, 0.6)},
				{"shape": "cyl", "radius": 0.012, "height": 0.6, "offset": Vector3(0, -0.06, 0), "color": Color(0.95, 0.95, 0.95), "nocol": true},
				{"shape": "sphere", "radius": 0.26, "offset": Vector3(0, 0.44, 0), "color": Color(1.0, 0.3, 0.55)},
			]
			d["label_h"] = 0.85
		"flamingo":
			d["parts"] = [
				{"shape": "sphere", "radius": 0.28, "color": GOLD},
				{"shape": "cyl", "radius": 0.05, "height": 0.5, "offset": Vector3(0, 0.38, -0.15), "color": GOLD},
				{"shape": "sphere", "radius": 0.1, "offset": Vector3(0, 0.66, -0.2), "color": GOLD},
				{"shape": "cyl", "radius": 0.03, "height": 0.5, "offset": Vector3(0.07, -0.48, 0), "color": GOLD, "nocol": true},
				{"shape": "cyl", "radius": 0.03, "height": 0.5, "offset": Vector3(-0.07, -0.48, 0), "color": GOLD, "nocol": true},
				{"shape": "box", "size": Vector3(0.34, 0.05, 0.34), "offset": Vector3(0, -0.74, 0), "color": GOLD},
			]
			d["label_h"] = 1.0
	return d


func _half_height(d: Dictionary) -> float:
	var lo := 0.0
	for p in d.get("parts", []):
		var off: Vector3 = p.get("offset", Vector3.ZERO)
		var h := 0.0
		match p.get("shape", "box"):
			"cyl":
				h = float(p["height"]) * 0.5
			"sphere":
				h = float(p["radius"])
			_:
				h = (p["size"] as Vector3).y * 0.5
		if not p.get("nocol", false):
			lo = maxf(lo, h - off.y)
	return lo


func spawn_item(kind: String, pos_on: Vector3, yaw := 0.0) -> Node3D:
	var d := _item_data(kind)
	if kind == half_kind:
		d["value"] = int(ceil(int(d.value) * 0.5))
		d["name"] = "%s (half off)" % d.base
	var it = game.spawn("prop", Transform3D(Basis(Vector3.UP, yaw), pos_on + Vector3.UP * (_half_height(d) + 0.03)), d)
	items.append(it)
	return it


func _pick_kind() -> String:
	var total := 0
	for k in KINDS:
		total += int(KINDS[k][4])
	var r := randi() % total
	for k in KINDS:
		r -= int(KINDS[k][4])
		if r < 0:
			return k
	return "radio"


## All table slots (on-table positions).
func _slots() -> Array:
	var out: Array = []
	for tp: Vector3 in TABLES:
		for sx: float in SLOT_X:
			out.append(tp + Vector3(sx, TABLE_SIZE.y, 0))
	return out


func _slot_free(s: Vector3) -> bool:
	for it in items:
		if is_instance_valid(it) and Vector2(it.global_position.x - s.x, it.global_position.z - s.z).length() < 0.45 and it.global_position.y > s.y - 0.3:
			return false
	return true


## Fill up to `k` empty table slots with fresh junk.
func _restock(k: int) -> int:
	var free: Array = []
	for s in _slots():
		if _slot_free(s):
			free.append(s)
	free.shuffle()
	var made := 0
	for s in free:
		if made >= k:
			break
		var kind := _pick_kind()
		spawn_item(kind, s, (PI * 0.5 if kind == "guitar" else 0.0) + randf_range(-0.2, 0.2))
		made += 1
	return made


func _cleanup_items() -> void:
	var keep: Array = []
	for it in items:
		if is_instance_valid(it) and not it.dead and game.entities.has(it.eid):
			keep.append(it)
	items = keep


func worth(it) -> int:
	return int(it.value * it.health) if is_instance_valid(it) else 0


## Respawn an item with a new price (clients only learn a prop's value when it spawns).
## Anyone holding it keeps holding the new one.
func _reprice(it, value: int, suffix: String) -> Node3D:
	var holders: Array = []
	for p in players():
		if p.grab_target == it:
			holders.append(p)
			p._release()
	var d: Dictionary = it.data.duplicate(true)
	d["value"] = maxi(1, value)
	d["name"] = "%s (%s)" % [d.get("base", it.pname), suffix] if suffix != "" else str(d.get("base", it.pname))
	var xf: Transform3D = it.global_transform
	var v: Vector3 = it.linear_velocity
	var hp: float = it.health
	var meta := {}
	for m in ["bank", "raided_from"]:
		if it.has_meta(m):
			meta[m] = it.get_meta(m)
	items.erase(it)
	game.despawn(it.eid)
	var n = game.spawn("prop", xf, d)
	n.health = hp
	n.linear_velocity = v
	for m in meta:
		n.set_meta(m, meta[m])
	items.append(n)
	for p in holders:
		if is_instance_valid(p):
			p._grab(n)
	return n


## Holding the helium balloon = helium voice.
func voice_fx(pid: int) -> String:
	var p = game.players_by_peer.get(pid)
	if p != null and is_instance_valid(p):
		var g = p.grab_target
		var d = g.get("data") if g != null and is_instance_valid(g) else null
		if d is Dictionary and str(d.get("kind", "")) == "balloon":
			return "helium"
	return super(pid)


func _holders(it) -> Array:
	var out: Array = []
	for p in players():
		if p.grab_target == it:
			out.append(p)
	return out


func _blanket_at(pos: Vector3) -> int:
	if pos.y > 1.1:
		return 0
	for pid in blankets:
		var c: Vector3 = blankets[pid]
		if Vector2(pos.x - c.x, pos.z - c.z).length() < BL_R:
			return pid
	return 0


func _guarded(pid: int) -> bool:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or p.knocked > 0.0 or not blankets.has(pid):
		return false
	var c: Vector3 = blankets[pid]
	var pos: Vector3 = p.global_position
	return Vector2(pos.x - c.x, pos.z - c.z).length() < GUARD_R and pos.y < 2.2


# ------------------------------------------------------------------ the game (server)

func server_tick(dt: float) -> void:
	_bt += dt
	# Items that broke (prop.gd _shatter despawns them on its own) are freed at the end of the frame: drop
	# them before the bots look, not only in round_tick after them (ys_big: a bot read a freed item and the
	# engine crashed in _bot_pick).
	_cleanup_items()
	for pid in my_bots:
		if not _is_unit_lab():
			game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab in ["ys_match", "ys_big"]:
		game.inputs[1] = bot_input(1, _bt)
	if Net.lab == "ys_overtime":
		for pid in my_bots + [1]:
			game.inputs[pid] = bot_input(pid, _bt) if overtime else {"m": Vector2.ZERO, "b": 0}
		if phase == "post" and not lab_m.has("_done"):
			lab_m = {"_done": true, "winners": _last_winners.size(), "overtimes": _ot_rounds, "ended_in_overtime": _ended_in_ot,
				"overtime_s": snappedf(_ot_len, 0.1), "stash": stash.values()}
			if _ot_rounds < 1 or _last_winners.size() != 1:
				lab_m["FAIL"] = "a level buzzer didn't go to overtime and one winner"
			lab_report()
	super.server_tick(dt)


func round_tick(dt: float) -> void:
	_clock += dt
	_cleanup_items()
	_snatch_tick()
	_drag_tick()
	_bank_tick()
	_bounds_tick()
	if _is_unit_lab():
		_lab_tick(dt)
		return
	_events_tick(dt)
	_barb_tick(dt)
	_restock_t -= dt
	if _restock_t <= 0.0:
		_restock_t = RESTOCK_EVERY
		_restock(1 + everyone().size() / 2)
	if overtime:
		_overtime_check()


## Two hands on one item: the newest grab wins it.
func _snatch_tick() -> void:
	for it in items:
		var hs := _holders(it)
		if hs.size() < 2:
			continue
		var keep = hs[0]
		for h in hs:
			if h.grab_time < keep.grab_time:
				keep = h
		for h in hs:
			if h != keep:
				h._release()
				h.grab_lock = true   # let go of the button before grabbing again
		bump(snatches, keep.peer_id)
		it.set_meta("snatch_until", _clock + SNATCH_CD)
		game.fx("slap", it.global_position, 0.4)


## Carrying slows you down by weight.
func _drag_tick() -> void:
	for p in players():
		var t = p.grab_target
		if t == null or not is_instance_valid(t) or not items.has(t) or p.knocked > 0.0:
			continue
		var k := clampf((float(t.mass) - 4.0) * DRAG_PER_KG, 0.0, DRAG_MAX)
		var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
		p.apply_central_force(-hv * k * p.mass)


## Live banking: what's lying on your blanket is yours (until someone takes it).
func _bank_tick() -> void:
	var tot := {}
	for pid in blankets:
		tot[pid] = 0
	for it in items:
		var bank: int = it.get_meta("bank", 0)
		var hs := _holders(it)
		var on := 0
		if hs.is_empty():
			# Blankets are grippy: a dropped or tossed thing stops on them (a slap still knocks it off).
			var hv := Vector2(it.linear_velocity.x, it.linear_velocity.z)
			if hv.length() < SETTLE_V and hv.length() > 0.05 and _blanket_at(it.global_position) != 0:
				it.linear_velocity.x *= 0.85
				it.linear_velocity.z *= 0.85
			if it.linear_velocity.length() < 3.0:
				on = _blanket_at(it.global_position)
		if not hs.is_empty():
			var h: int = hs[0].peer_id
			if bank != 0 and h != bank:
				it.set_meta("raided_from", bank)
			elif bank != 0:
				it.remove_meta("raided_from")
			it.set_meta("bank", 0)
		elif on != 0:
			if bank != on:
				var from: int = it.get_meta("raided_from", 0)
				if from != 0 and from != on:
					bump(stolen, on, worth(it))
					game.announce("%s STOLE $%d" % [_nm(on).to_upper(), worth(it)])
					game.sfx("steal", it.global_position, 0.8)
				it.set_meta("bank", on)
				game.sfx("cash", it.global_position, clampf(0.5 + worth(it) / 200.0, 0.5, 1.0))   # banked: the till
				it.remove_meta("raided_from")
			tot[on] = tot.get(on, 0) + worth(it)
		elif bank != 0 and it.linear_velocity.length() >= 3.0:
			pass   # bouncing about on the blanket: keep counting it where it was
		elif bank != 0:
			it.set_meta("raided_from", bank)   # knocked off its blanket
			it.set_meta("bank", 0)
		if bank != 0 and on == 0 and hs.is_empty() and it.linear_velocity.length() >= 3.0:
			tot[bank] = tot.get(bank, 0) + worth(it)
		# Nobody can grab from a guarded blanket, or re-snatch something just snatched.
		var b2: int = it.get_meta("bank", 0)
		var locked: bool = (b2 != 0 and _guarded(b2)) or _clock < float(it.get_meta("snatch_until", -1.0))
		if locked != it.get_meta("nograb", false):
			it.set_meta("nograb", locked)
	stash = tot
	for pid in tot:
		round_points[pid] = float(tot[pid])


func _bounds_tick() -> void:
	for it in items.duplicate():
		var p: Vector3 = it.global_position
		if absf(p.x) > HALF + 0.4 or absf(p.z) > HALF + 0.4 or p.y < -3.0:
			items.erase(it)
			game.despawn(it.eid)
	for p in players():
		var q: Vector3 = p.global_position
		if absf(q.x) > HALF + 0.6 or absf(q.z) > HALF + 0.6:
			var c: Vector3 = blankets.get(p.peer_id, Vector3(0, 0, 5))
			respawn(p, c * 0.8 + Vector3.UP)


func on_player_fell(p) -> void:
	var c: Vector3 = blankets.get(p.peer_id, Vector3(0, 0, 5))
	respawn(p, c * 0.8 + Vector3.UP)


func on_prop_damaged(prop, dollars: float, who: int) -> void:
	if who != 0 and items.has(prop):
		broken[who] = broken.get(who, 0.0) + dollars


## The buzzer with 2+ level: OVERTIME. A fresh Golden Flamingo on the pedestal and a restock; the moment one of
## the tied pulls ahead on their blanket, they take it. (The machine's 20 s cap: overtime_pick.)
func overtime_begin(_tied: Array) -> bool:
	_ot_rounds += 1
	var has_f := false
	for it in items:
		if is_instance_valid(it) and str(it.data.get("kind", "")) == "flamingo":
			has_f = true
	if not has_f:
		var f := spawn_item("flamingo", PEDESTAL + Vector3(0, PED_H, 0), randf() * TAU)
		game.fx("poof", f.global_position, 1.2)
	_restock(99)
	game.announce("NEXT SALE WINS", true)
	return true


func _overtime_check() -> void:
	var best := -1
	var lead := 0
	var level := false
	for pid in _ot_tied:
		if not game.players_by_peer.has(pid):
			continue
		var v := int(stash.get(pid, 0))
		if v > best:
			best = v
			lead = pid
			level = false
		elif v == best:
			level = true
	if lead != 0 and not level:
		end_round([lead])


## The 20 s cap with the tied still level: the most banked over the whole match, then the default (nearest
## the pedestal).
func overtime_pick(tied: Array) -> Array:
	var best := -1
	var out: Array = []
	for pid in tied:
		if not game.players_by_peer.has(pid):
			continue
		var v := int(match_banked.get(pid, 0)) + int(stash.get(pid, 0))
		if v > best:
			best = v
			out = [pid]
		elif v == best:
			out.append(pid)
	return out if out.size() == 1 else super.overtime_pick(out if not out.is_empty() else tied)


func overtime_center() -> Vector3:
	return PEDESTAL


func end_round(winners: Array) -> void:
	if phase == "play":
		_ended_in_ot = overtime
		_ot_len = overtime_t if overtime else 0.0
	super.end_round(winners)


func timeout_winners() -> Array:
	for pid in stash:
		best_haul[pid] = maxi(int(best_haul.get(pid, 0)), int(stash[pid]))
		_banked_total += int(stash[pid])
		match_banked[pid] = int(match_banked.get(pid, 0)) + int(stash[pid])
	var w := super.timeout_winners()
	if w.is_empty():
		w = blankets.keys().filter(func(pid): return game.players_by_peer.has(pid) and in_round(pid))   # all on $0: everyone's level
	_round_winners.append(w.size())
	return w


# ------------------------------------------------------------------ twists

func _events_tick(dt: float) -> void:
	if _clock >= _ev.barb and not _ev_done.has("barb"):
		_ev_done["barb"] = true
		_spawn_barb()
	if _clock >= _ev.half and not _ev_done.has("half"):
		_ev_done["half"] = true
		_half_price()
	if _clock >= _ev.flamingo and not _ev_done.has("flamingo"):
		_ev_done["flamingo"] = true
		var f := spawn_item("flamingo", PEDESTAL + Vector3(0, PED_H, 0), randf() * TAU)
		game.fx("poof", f.global_position, 1.2)
		game.announce("GOLDEN FLAMINGO  $%d" % f.value, true)
	if _clock >= _ev.rain - RAIN_WARN and not _ev_done.has("warn"):
		_ev_done["warn"] = true
		_rain_warn = RAIN_WARN
		game.announce("RAIN IN %d!" % int(RAIN_WARN), true)
	if _clock >= _ev.rain and not _ev_done.has("rain"):
		_ev_done["rain"] = true
		rain_t = RAIN_LEN
		game.announce("RAIN!", true)
	if _rain_warn > 0.0:
		_rain_warn -= dt
	if rain_t > 0.0:
		rain_t -= dt
		_rain_fx -= dt
		if _rain_fx <= 0.0:
			_rain_fx = 0.2
			for k in 2:
				game.fx("splash", Vector3(randf_range(-HALF, HALF), 0.1, randf_range(-HALF, HALF)), 0.35)
		if rain_t <= 0.0:
			_soak()


## HALF PRICE: one kind of item is half off, everywhere (blankets too).
func _half_price() -> void:
	var counts := {}
	for it in items:
		var k := str(it.data.get("kind", ""))
		if k != "" and k != "flamingo":
			counts[k] = counts.get(k, 0) + 1
	if counts.is_empty():
		return
	var ks := counts.keys()
	ks.shuffle()
	half_kind = ks[0]
	var n := 0
	for it in items.duplicate():
		if str(it.data.get("kind", "")) == half_kind:
			_reprice(it, int(ceil(it.value * 0.5)), "half off")
			n += 1
	_halved += n
	game.announce("HALF PRICE: %s" % str(KINDS[half_kind][0]).to_upper(), true)


func _soak() -> void:
	var n := 0
	for it in items.duplicate():
		if _holders(it).is_empty() and int(it.get_meta("bank", 0)) == 0:
			_reprice(it, int(ceil(it.value * SOAK)), "soggy")
			n += 1
	_soaked += n
	_rains += 1
	if n > 0:
		game.announce("SOGGY x%d" % n)


# ------------------------------------------------------------------ Bargain Barb (an NPC shopper)

func _spawn_barb() -> void:
	barb = game.spawn("prop", CORNER + Vector3(0, 0.85, 0), {"name": "Bargain Barb",
		"parts": [{"shape": "cyl", "radius": 0.26, "height": 1.1, "offset": Vector3(0, 0.2, 0), "color": Color(0.8, 0.4, 0.6)},
			{"shape": "sphere", "radius": 0.26, "offset": Vector3(0, -0.54, 0), "color": Color(0.8, 0.4, 0.6)}],
		"model": "characters/character-female-c", "mass": 45.0, "fragility": 0.0, "lock_tilt": true, "ai": "shopper",
		"damp": 0.5, "status": ["Bargain Barb", "Bargain Barb: SHOPPING"], "status_near": 30.0, "label_h": 1.0})
	_barb_state = "shop"
	_barb_rest = 1.0
	game.announce("BARGAIN BARB!", true)


func _barb_tick(dt: float) -> void:
	if barb == null or not is_instance_valid(barb):
		return
	var pos: Vector3 = barb.global_position
	var goal := pos
	if rain_t > 0.0 or _rain_warn > 0.0:
		goal = CORNER   # she doesn't like getting wet
		_barb_tgt = null
	else:
		_barb_rest -= dt
		if _barb_tgt != null and (not is_instance_valid(_barb_tgt) or not items.has(_barb_tgt) or not _on_table(_barb_tgt)):
			_barb_tgt = null
			_barb_buy = 0.0
		# Stuck (a crowd, a corner): give up on that one and try another.
		if pos.distance_to(_barb_last) > 0.4:
			_barb_last = pos
			_barb_moved = _clock
		elif _barb_tgt != null and _clock - _barb_moved > 3.0 and _barb_buy <= 0.0:
			_barb_tgt = null
			_barb_moved = _clock
			_barb_rest = 0.3
			_barb_skip = true
		if _barb_tgt == null and _barb_rest <= 0.0:
			var cands: Array = []
			for it in items:
				if _on_table(it):
					cands.append(it)
			cands.sort_custom(func(a, b): return a.global_position.distance_to(pos) < b.global_position.distance_to(pos))
			if not cands.is_empty():
				_barb_tgt = cands[mini(cands.size() - 1, randi() % 3)] if _barb_skip else cands[0]
			_barb_skip = false
		if _barb_tgt != null:
			goal = _barb_tgt.global_position
	var to := goal - pos
	to.y = 0.0
	var hv := Vector3(barb.linear_velocity.x, 0, barb.linear_velocity.z)
	var want := _steer(pos, to.normalized(), goal) * BARB_SPEED if to.length() > 0.9 else Vector3.ZERO
	if not barb.has_meta("grabbers") or int(barb.get_meta("grabbers", 0)) == 0:
		barb.apply_central_force((want - hv) * 6.0 * barb.mass)
	if to.length() > 0.3:
		var yaw := atan2(to.x, to.z)
		var err := wrapf(yaw - barb.global_basis.get_euler().y, -PI, PI)
		barb.angular_velocity = Vector3(0, err * 5.0, 0)
	barb.state = 1 if _barb_tgt != null else 0
	if _barb_tgt != null and to.length() < 1.5:
		_barb_buy += dt
		if _barb_buy >= BARB_BUY_T:
			var it = _barb_tgt
			game.announce("SOLD  $%d" % worth(it))
			game.fx("jingle", it.global_position, 0.6)
			items.erase(it)
			game.despawn(it.eid)
			barb_bought += 1
			_barb_tgt = null
			_barb_buy = 0.0
			_barb_rest = BARB_REST


## Still for sale: on a table or the pedestal, nobody holding it, not on a blanket. Barb never buys the Golden
## Flamingo (review 3.16 S5).
func _on_table(it) -> bool:
	if not is_instance_valid(it) or not _holders(it).is_empty() or int(it.get_meta("bank", 0)) != 0:
		return false
	if str(it.data.get("kind", "")) == "flamingo":
		return false
	var p: Vector3 = it.global_position
	return p.y > 0.6 and absf(p.x) < 4.2 and absf(p.z) < 2.6


# ------------------------------------------------------------------ HUD, prompts, results

## One line: the top three hauls. The rain, HALF PRICE and Barb are calls in the middle of the screen; the rest
## is on the tables and the blankets.
func round_lines() -> Array:
	if phase != "play" and phase != "post":
		return []
	var ids := stash.keys()
	ids.sort_custom(func(a, b): return stash[a] > stash[b])
	var parts: Array = []
	for i in mini(ids.size(), 3):
		parts.append("%s $%d" % [_nm(ids[i]), stash[ids[i]]])
	return ["  ·  ".join(PackedStringArray(parts))] if not parts.is_empty() else []


func prompt_for(_player) -> String:
	return ""   # the grab chip shows on a price tag; the card says where it goes


## Tied on rounds won (e.g. three different round winners): the most value banked over the match wins.
func match_winners() -> Array:
	var w := super.match_winners()
	if w.size() < 2:
		return w
	var best := -1
	for pid in w:
		best = maxi(best, int(match_banked.get(pid, 0)))
	var out: Array = []
	for pid in w:
		if int(match_banked.get(pid, 0)) == best:
			out.append(pid)
	return out


func extra_results() -> Array:
	var lines: Array = []
	if super.match_winners().size() > 1 and match_winners().size() == 1:
		lines.append("Tie on rounds: %s banked the most over the match ($%d)." % [_nm(match_winners()[0]), int(match_banked.get(match_winners()[0], 0))])
	award(lines, best_haul, "Biggest haul: %s ($%d on one blanket)")
	award(lines, stolen, "Five-finger discount: %s ($%d stolen off blankets)")
	award(lines, snatches, "Snatch artist: %s (%d things out of people's hands)")
	award(lines, broken, "Butterfingers: %s ($%d of junk broken)", "shame")
	if barb_bought > 0:
		lines.append("Bargain Barb went home with %d things." % barb_bought)
	return lines


# ------------------------------------------------------------------ bots

func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return {}
	if phase != "play":
		return {"m": Vector2.ZERO, "b": 0}
	var mem: Dictionary = _bot.get(pid, {})
	if mem.is_empty():
		mem = {"tgt": null, "think": 0.0, "since": 0.0, "steal": fmod(pid * 0.618, 1.0) * 0.8 + 0.2}
		_bot[pid] = mem
	var pos: Vector3 = p.global_position
	var home: Vector3 = blankets.get(pid, Vector3(0, 0, 5))
	var held = p.grab_target
	if held != null and is_instance_valid(held):
		if not items.has(held):
			return {"m": Vector2.ZERO, "b": 0}   # grabbed a person or Barb by mistake: let go
		var to_home: Vector3 = home - held.global_position
		to_home.y = 0.0
		if to_home.length() < 0.7:
			mem.tgt = null
			mem.think = t + 0.4
			return {"m": Vector2.ZERO, "b": 0}   # over the blanket: drop it
		var d := home - pos
		d.y = 0.0
		var dir: Vector3 = d.normalized() if d.length() > 0.05 else to_home.normalized()
		var mvd := _steer(pos, dir, home)
		return {"m": Vector2(mvd.x, mvd.z), "a": mvd, "b": 2}
	# End of the round: the careful ones go home and guard their pile.
	if round_left < 7.0 and int(stash.get(pid, 0)) > 0 and float(mem.steal) < 0.5:
		var dh := home - pos
		dh.y = 0.0
		var m := Vector2(dh.x, dh.z).limit_length(1.0) if dh.length() > 0.4 else Vector2.ZERO
		return {"m": m, "b": 0}
	var tgt = mem.tgt
	if tgt != null and (not is_instance_valid(tgt) or not items.has(tgt) or tgt.get_meta("nograb", false) or int(tgt.get_meta("bank", 0)) == pid):
		tgt = null
	if tgt == null or t >= float(mem.think):
		var nt = _bot_pick(p, float(mem.steal))
		if nt != tgt:
			mem.since = t
		tgt = nt
		mem.think = t + 0.6
		if tgt != null and t - float(mem.since) > 6.0:
			mem.since = t   # stuck on one thing for too long: try something else for a bit
			tgt = items.pick_random() if not items.is_empty() else null
	mem.tgt = tgt
	if tgt == null:
		var dh := home - pos
		return {"m": Vector2(dh.x, dh.z).limit_length(1.0) * 0.5, "b": 0}
	var to: Vector3 = tgt.global_position - pos
	to.y = 0.0
	var dir := to.normalized() if to.length() > 0.05 else Vector3.FORWARD
	var b := 0
	if to.length() < 1.4:
		b = 2
	# Somebody carrying the thing I want: slap them so they drop it.
	var hs := _holders(tgt)
	if not hs.is_empty() and hs[0] != p and hs[0].global_position.distance_to(pos) < 1.2 and p.slap_cd <= 0.0 and fmod(t * 2.3 + pid, 1.0) < 0.3:
		b = 4
	var sd := _steer(pos, dir, tgt.global_position) if to.length() > 1.3 else dir
	var mv := Vector2(sd.x, sd.z)
	if to.length() < 0.6:
		mv *= 0.3
	return {"m": mv, "a": dir, "b": b}


## Walk around the tables and the pedestal instead of into them: drop the part of `dir` that pushes into
## a table you're touching, and slide along its edge towards the target.
func _steer(pos: Vector3, dir: Vector3, target: Vector3) -> Vector3:
	var boxes: Array = []
	for tp: Vector3 in TABLES:
		boxes.append([tp, Vector2(TABLE_SIZE.x * 0.5, TABLE_SIZE.z * 0.5)])
	boxes.append([PEDESTAL, Vector2(0.45, 0.45)])
	for bx in boxes:
		var c: Vector3 = bx[0]
		var h: Vector2 = bx[1]
		var q := Vector3(clampf(pos.x, c.x - h.x, c.x + h.x), 0, clampf(pos.z, c.z - h.y, c.z + h.y))
		var to_q := q - Vector3(pos.x, 0, pos.z)
		if to_q.length() > 0.75 or to_q.length() < 0.01:
			continue
		var n := to_q.normalized()
		var into := dir.dot(n)
		if into <= 0.0:
			continue
		var slide := dir - n * into
		if slide.length() < 0.35:
			var tang := Vector3(-n.z, 0, n.x)
			var tt := target - pos
			slide = tang * (1.0 if tang.dot(tt) >= 0.0 else -1.0)
		dir = slide.normalized()
	return dir


func _bot_pick(p, steal: float):
	var pos: Vector3 = p.global_position
	var best = null
	var bs := 0.0
	for it in items:
		if not is_instance_valid(it) or it.dead:
			continue   # (shattered or swapped since the last clean-up)
		if it.get_meta("nograb", false):
			continue
		var bank: int = it.get_meta("bank", 0)
		if bank == p.peer_id:
			continue
		var f := 1.0
		var hs := _holders(it)
		if not hs.is_empty():
			if hs.has(p):
				continue
			f = steal * 0.6
		elif bank != 0:
			f = steal * 0.8
		var d: float = Vector2(it.global_position.x - pos.x, it.global_position.z - pos.z).length()
		if not hs.is_empty() and d > 5.0:
			continue
		var s: float = worth(it) * f / ((d + 4.0) * (1.0 + float(it.mass) * 0.03))
		if s > bs:
			bs = s
			best = it
	return best


func _spawn_my_bots(k_n: int) -> void:
	for k in k_n:
		var pid := 940 + k
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": BOT_NAMES[k], "color": Color.from_hsv(fmod(k * 0.13 + 0.05, 1.0), 0.65, 0.95)})
		game.spawn("player", Vector3(k, 1.0, 5.0), d)
		my_bots.append(pid)


# ------------------------------------------------------------------ labs

func _lab_tick(dt: float) -> void:
	_ys_t += dt
	match Net.lab:
		"ys_bank":
			_lab_bank()
		"ys_steal":
			_lab_steal()
		"ys_check":
			_lab_check()
	if _ys_t > 60.0:
		lab_m["FAIL"] = "timeout in phase %d" % _lab_phase
		lab_report()


## ys_check: a full ring of 15 blankets, then a late joiner's spot still clears every blanket (S4); Barb won't
## buy the Golden Flamingo (S5); a leaver's blanket goes and what was on it is up for grabs (recompute_target).
func _lab_check() -> void:
	if _lab_phase != 0 or _ys_t < 0.5:
		return
	_lab_phase = 1
	var r := {"blankets": blankets.size()}
	var spot := free_blanket_spot()
	var d := 1e9
	for o in blankets.values():
		d = minf(d, spot.distance_to(o))
	r["late_spot_gap"] = snappedf(d, 0.01)
	var f := spawn_item("flamingo", PEDESTAL + Vector3(0, PED_H, 0))
	var tv := spawn_item("tv", TABLES[0] + Vector3(0, TABLE_SIZE.y, 0))
	r["barb_wants_flamingo"] = _on_table(f)
	r["barb_wants_tv"] = _on_table(tv)
	var leaver: int = my_bots[0]
	var on := spawn_item("radio", blankets[leaver])
	on.set_meta("bank", leaver)
	var body = game.players_by_peer.get(leaver)
	game.despawn(body.eid)
	on_player_left(leaver)
	r["leaver_blanket"] = blankets.has(leaver)
	r["leaver_stash"] = stash.has(leaver)
	r["left_item_free"] = int(on.get_meta("bank", 0)) == 0
	lab_m = r
	if d < BL_GAP - 0.01 or r.barb_wants_flamingo or not r.barb_wants_tv or r.leaver_blanket or r.leaver_stash or not r.left_item_free:
		lab_m["FAIL"] = "late blanket overlap / Barb buys the flamingo / a leaver's blanket stayed"
	lab_report()


func _next(ph: int) -> void:
	_lab_phase = ph
	_ys_t = 0.0


func _hspeed(p) -> float:
	return Vector2(p.linear_velocity.x, p.linear_velocity.z).length()


## Carry a TV: walking with it is slower than walking empty, and dropping it on your blanket banks its value.
func _lab_bank() -> void:
	var host = game.players_by_peer.get(1)
	if host == null:
		return
	var home: Vector3 = blankets[1]
	match _lab_phase:
		0:
			respawn(host, Vector3(-4, 1, 5))
			_next(1)
		1:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if _ys_t > 0.6:
				_next(2)
		2:   # walk empty along +X; measure the last 0.8 s
			game.inputs[1] = {"m": Vector2(1, 0), "b": 0}
			if _ys_t > 0.7:
				lab_m["_se"] = float(lab_m.get("_se", 0.0)) + _hspeed(host)
				lab_m["_sn"] = int(lab_m.get("_sn", 0)) + 1
			if _ys_t > 1.5:
				lab_m["speed_empty"] = lab_m._se / lab_m._sn
				_next(3)
		3:   # stop, put a TV in front (facing -X), grab it
			if _ys_t < 0.05 and _lab_obj == null:
				_lab_obj = spawn_item("tv", host.global_position + Vector3(-1.0, -0.85, 0))
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(-1, 0, 0), "b": 2 if _ys_t > 0.6 else 0}
			if host.grab_target == _lab_obj and _ys_t > 0.9:
				_next(4)
			elif _ys_t > 2.5:
				lab_m["FAIL"] = "couldn't pick up the TV"
				lab_report()
		4:   # walk with it along -X
			game.inputs[1] = {"m": Vector2(-1, 0), "a": Vector3(-1, 0, 0), "b": 2}
			if _ys_t > 0.7:
				lab_m["_st"] = float(lab_m.get("_st", 0.0)) + _hspeed(host)
				lab_m["_stn"] = int(lab_m.get("_stn", 0)) + 1
			if _ys_t > 1.5:
				lab_m["speed_tv"] = lab_m._st / lab_m._stn
				_next(5)
		5:   # carry it home and drop it on the blanket
			var to_home: Vector3 = home - _lab_obj.global_position
			to_home.y = 0.0
			var d: Vector3 = home - host.global_position
			d.y = 0.0
			if to_home.length() < 0.5 or host.grab_target != _lab_obj:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
				_next(6)
			else:
				var dir := _steer(host.global_position, d.normalized(), home)
				game.inputs[1] = {"m": Vector2(dir.x, dir.z), "a": dir, "b": 2}
		6:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if _ys_t > 1.5:
				var se: float = lab_m.speed_empty
				var st: float = lab_m.speed_tv
				lab_m["ratio"] = st / maxf(se, 0.01)
				lab_m["tv_worth"] = worth(_lab_obj)
				lab_m["banked"] = int(round_points.get(1, 0.0))
				if lab_m.banked != lab_m.tv_worth or lab_m.banked <= 0:
					lab_m["FAIL"] = "banking didn't score the TV's value"
				elif lab_m.ratio > 0.6:
					lab_m["FAIL"] = "the TV didn't slow the carrier down enough"
				lab_report()


## A guarded blanket can't be raided; an unguarded one can (the value moves); and things can be snatched
## out of hands.
func _lab_steal() -> void:
	var host = game.players_by_peer.get(1)
	var bot = game.players_by_peer.get(940)
	if host == null or bot == null:
		return
	var hb: Vector3 = blankets[1]
	var bb: Vector3 = blankets[940]
	match _lab_phase:
		0:
			_lab_obj = spawn_item("gnome", bb + Vector3(0.6, 0, 0))
			respawn(bot, bb + Vector3(-0.5, 1, 0))
			respawn(host, bb + Vector3(2.4, 1, 0))
			_next(1)
		1:   # bot guards; host keeps trying to grab the gnome
			game.inputs[940] = {"m": Vector2.ZERO, "b": 0}
			var on_bot: int = stash.get(940, 0)
			if _ys_t > 0.8:
				lab_m["bot_stash_before"] = on_bot
				var to: Vector3 = _lab_obj.global_position - host.global_position
				to.y = 0.0
				var dir := to.normalized()
				game.inputs[1] = {"m": Vector2(dir.x, dir.z) * (0.4 if to.length() > 1.0 else 0.0), "a": dir, "b": 2}
				if host.grab_target == _lab_obj:
					lab_m["FAIL"] = "grabbed from a guarded blanket"
					lab_report()
			else:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if _ys_t > 2.6:
				lab_m["guard_held"] = true
				_next(2)
		2:   # bot wanders off; host grabs the gnome
			var away: Vector3 = Vector3(-7, 0, -5) - bot.global_position
			game.inputs[940] = {"m": Vector2(away.x, away.z).limit_length(1.0), "b": 0}
			var to: Vector3 = _lab_obj.global_position - host.global_position
			to.y = 0.0
			var dir := to.normalized()
			var b := 2 if _ys_t > 1.2 else 0   # (let go of grab first: the button was held all along)
			game.inputs[1] = {"m": Vector2(dir.x, dir.z) * (0.4 if to.length() > 1.0 else 0.0), "a": dir, "b": b}
			if host.grab_target == _lab_obj:
				_next(3)
			elif _ys_t > 5.0:
				lab_m["FAIL"] = "couldn't grab from an unguarded blanket"
				lab_report()
		3:   # carry it home
			game.inputs[940] = {"m": Vector2.ZERO, "b": 0}
			var to_home: Vector3 = hb - _lab_obj.global_position
			to_home.y = 0.0
			var d: Vector3 = hb - host.global_position
			d.y = 0.0
			if to_home.length() < 0.5 or host.grab_target != _lab_obj:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
				_next(4)
			else:
				var dir := _steer(host.global_position, d.normalized(), hb)
				game.inputs[1] = {"m": Vector2(dir.x, dir.z), "a": dir, "b": 2}
		4:
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			if _ys_t > 1.5:
				lab_m["bot_stash_after"] = stash.get(940, 0)
				lab_m["host_stash"] = stash.get(1, 0)
				lab_m["stolen"] = stolen.get(1, 0)
				lab_m["gnome_at"] = str(_lab_obj.global_position.snapped(Vector3.ONE * 0.1)) if is_instance_valid(_lab_obj) else "gone"
				if lab_m.bot_stash_before != 20 or lab_m.bot_stash_after != 0 or lab_m.host_stash != 20 or lab_m.stolen != 20:
					lab_m["FAIL"] = "raiding didn't move the value"
					lab_report()
					return
				# Snatch: the bot holds a radio, the host grabs it from the other side.
				respawn(bot, Vector3(2.0, 1.0, 4.0))
				respawn(host, Vector3(-0.3, 1.0, 4.0))
				_lab_obj = spawn_item("radio", Vector3(1.0, 0, 4.0))
				_next(5)
		5:
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 0}
			game.inputs[940] = {"m": Vector2.ZERO, "a": Vector3(-1, 0, 0), "b": 2 if _ys_t > 0.3 else 0}
			if bot.grab_target == _lab_obj and _ys_t > 1.0:
				_next(6)
			elif _ys_t > 3.0:
				lab_m["FAIL"] = "the bot couldn't pick up the radio"
				lab_report()
		6:
			game.inputs[940] = {"m": Vector2.ZERO, "a": Vector3(-1, 0, 0), "b": 2}
			var to: Vector3 = _lab_obj.global_position - host.global_position
			to.y = 0.0
			var dir := to.normalized()
			game.inputs[1] = {"m": Vector2(dir.x, dir.z) * (0.5 if to.length() > 1.0 else 0.0), "a": dir, "b": 2}
			if _ys_t > 1.5:
				lab_m["snatched"] = host.grab_target == _lab_obj and bot.grab_target != _lab_obj
				lab_m["snatches"] = snatches.get(1, 0)
				if not lab_m.snatched:
					lab_m["FAIL"] = "snatching out of hands didn't work"
				lab_report()


func is_over() -> bool:
	var over := super.is_over()
	if over and Net.lab in ["ys_match", "ys_big"] and not lab_m.has("_done"):
		lab_m = {"_done": true, "rounds": round_n, "winners": match_winners().size(), "round_winners": _round_winners,
			"banked_total": _banked_total, "stolen": _sum(stolen), "snatches": _sum(snatches), "barb_bought": barb_bought,
			"halved": _halved, "rains": _rains, "soaked": _soaked,
			"players": players().size(), "round_wins": round_wins.values(), "match_banked": match_banked.values()}
		lab_m["overtimes"] = _ot_rounds
		if match_winners().size() != 1:
			lab_m["FAIL"] = "the match should end with one winner"
		elif _banked_total < 100:
			lab_m["FAIL"] = "bots hardly banked anything"
		elif _halved == 0 or _rains < round_n:
			lab_m["FAIL"] = "the HALF PRICE / rain twists didn't happen"
		lab_report()
	return over


func _sum(d: Dictionary) -> int:
	var s := 0
	for k in d:
		s += int(d[k])
	return s


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Next to your own blanket (where falling puts you). A carried item is dropped where you were.
func unstuck_point(p) -> Vector3:
	var c: Vector3 = blankets.get(p.peer_id, Vector3(0, 0, 5))
	return safe_spot(p, [c * 0.8 + Vector3.UP, c * 0.7 + Vector3.UP, super(p)])
