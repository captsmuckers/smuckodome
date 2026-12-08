extends "res://scripts/lobby/part.gd"
## Machine buttons: chunky 3D buttons that are real parts of a machine (2026-11-29, the owner: "I want the
## casino machines/games to have interactive buttons... we should be interacting with the machines
## themselves", not walking onto floor mats). One node per mode/part (the casino's is casino.btn), with the
## same name on every peer so its RPCs line up. Any table (or a later mode) uses it like this:
##
##   btn.add(handler, "spin", machine_root, Buttons.face(pos, normal, text_up), {"label": "SPIN BUTTON",
##       "glyph": "SPIN", "color": Color.GREEN, "size": Vector3(0.2, 0.05, 0.14)})
##   handler.id                         the table id (tid); button ids (bid) are the handler's own strings
##   handler.on_button(pid, bid)        server: a press that passed every check
##   handler.button_enabled(pid, bid)   server: may this player press it now? (optional, default yes)
##   handler.button_lit(bid)            client: draw it lit (legal for me now)? (optional, default yes)
##   btn.press(pid, tid, bid)           server: THE way a press is checked (clients' RPCs come here)
##   btn.use(pid, tid, bid)             server: enter that machine if needed, then press (bots and labs)
##   btn.engaged(tid)                   client: I'm in this table (entered it) and still in reach
##   Keypad (casino/keypad.gd)          the bet keypad widget built from these buttons
##
## - Each button: a cap (box or round) on a dark bezel, an optional glyph on its face, and a small collider on
##   physics layer 23 (LAYER) that only button picking looks at: nothing collides with it, it never blocks
##   anyone's movement, the camera's spring arm or a throw.
## - ENTER TO PLAY (2026-11-29, the owner: "Looking at a game the only prompt should be 'Play' or something to
##   enter the game, and only then should I be able to look closer at the buttons"). Every table is made of
##   places: a console / machine / station, from the button ids ("s2.hit" = place "s2" at blackjack, "m1.spin" =
##   slot machine "m1"; a table without prefixes is one place ""). Outside a game, the crosshair picks a place's
##   PLAY ZONE (an invisible box round its buttons, plus whatever the table adds in play_zone(place)) and the
##   only label is "[LMB] Play  ROULETTE"; a click asks the server to enter (s_enter): it puts you at that place,
##   or the nearest free one of the same table in reach (a place with a prefix holds one player), else refuses
##   ("taken"). Only then do that place's buttons hover and press; a press anywhere else is refused ("outside").
##   Leaving: {jump}, walking away (client and server both check), UNSTUCK / a teleport (casino.let_go).
## - Hover (client, every frame): the ray from the current camera through the crosshair (the screen centre),
##   against LAYER, a hit no further than REACH from your body and not hidden behind a wall. The hovered
##   button gets a glowing outline, and a label under the crosshair says "<NAME>" and "[LMB] press" (the key
##   for the device you're using). The server is told what you aim at, so that {use} goes to the button and
##   nothing else in the room (a stool, a door) reacts to it.
## - Press: {use} on the hovered button -> a reliable RPC (table id, button id) -> press() on the server: the
##   button exists, the player is within REACH of it with a clear line of sight from their head, the table says
##   it's enabled, and the player is under RATE presses a second. Then everyone sees it dip in with a click, and
##   the table's on_button(pid, bid) runs.

const AudioX = preload("res://scripts/audio.gd")
const LAYER := 1 << 22         # physics layer 23: button picking only
const REACH := 3.0             # metres from your body to the button
const RATE := 8                # presses a second, most (per player)
const EYE := 0.65              # line of sight starts this far above the body centre (the head)
const ZONE_LAYER := 1 << 21    # physics layer 22: the PLAY zones (picking only, outside a game)
const ENTER_REACH := REACH + 0.5   # server: you can enter a place this close to one of its buttons
const ZONE_REACH := 5.0        # client: a PLAY zone can be picked this far from your body (then the place's buttons decide)
const AWAY := REACH + 1.6      # client: further than this from your place's buttons = you walked away
const AWAY_SERVER := REACH + 2.6   # server: the same, with slack (the client usually says so first)
static var _PLACE_RE := RegEx.create_from_string("^[a-z][0-9]+$")

var handlers := {}             # tid -> handler (a table)
var all := {}                  # "tid|bid" -> {"tid", "bid", "root", "size", "label", "lit", "cap", "mesh", "hl", "on", "off"}
var keypads := {}              # "tid|prefix" -> Keypad
var stats := {"pressed": 0, "refused": {}}
var chips_fn := Callable()     # client: my chips (keypad LEDs go red past them)
var _rate := {}                # server: pid -> [second, count]
var _clock := 0.0
var _hover_of := {}            # server: pid -> key of the button (or play zone) they aim at
var _logged := {}
var places := {}               # "tid|place" -> [button keys] (every peer; built in add())
var inside := {}               # server: pid -> {"tid", "place"}: the machine each player entered
var _away_t := 0.0
var zones := {}                # "tid|place" -> {"body", "pos"} (every peer: the PLAY boxes, built once in the tree)
var _zones_built := false

# client
var hover := ""                # the key I aim at ("" = none; "@tid|place" = a PLAY zone, outside a game)
var at := {}                   # the machine I'm in (the server said so): {"tid", "place", "t"} ({} = none)
var last_press := {}           # my place's button the camera frames: {"tid", "bid", "t"} (set on enter, then each press)
var last_nope := {}            # (labs) the last refusal the server sent me
var on_out := Callable()       # client: the casino lets go of the camera when I'm taken out / walk away
var _asked := 0
var last_by := {}              # every peer: pid -> {tid: bid} of their last press there (where a win pops up)
var _sent_hover := ""
var _predicted := {}           # key -> ticks of a press I animated before the server echoed it
var _lit_t := 0.0
var _hl_on: StandardMaterial3D
var _hl_off: StandardMaterial3D
var _ui: Control = null
var _ui_name: Label = null
var _ui_hint: Label = null
var _ui_row: HBoxContainer = null


## Only clients that have the casino built (casino_area.gd).
func _peer_ok(pid: int) -> bool:
	var a = mode.get("casino_area") if mode != null else null
	return a == null or a.peer_ok(pid)


func _spec_ok(pid: int) -> bool:
	var a = mode.get("casino_area") if mode != null else null
	return a != null and a.loaded.has(pid)


## A pose for a button (or a label) on a face: +Y out of the face along `normal`, text reading up along
## `text_up` (on the face), +X to the text's right.
static func face(pos: Vector3, normal: Vector3, text_up: Vector3) -> Transform3D:
	var y := normal.normalized()
	var z := -(text_up - y * text_up.dot(y)).normalized()
	return Transform3D(Basis(y.cross(z), y, z), pos)


## Add a button. xf: its pose in parent's space (see face()); the cap stands on +Y and dips along -Y.
## opts: label (the hover name; default "<GLYPH> BUTTON"), glyph (text on the face), color, size (Vector3:
## x across, y how far it stands out, z along the text), round (a disc cap), visual (false: just the picker
## and the outline, for a part the table draws itself, like the slot lever's ball), sphere (with visual false:
## a ball-shaped picker of radius size.x / 2), glyph_h (text height in m), ink (text colour).
func add(h, bid: String, parent: Node3D, xf: Transform3D, opts := {}) -> Dictionary:
	var tid := str(h.id)
	handlers[tid] = h
	var size: Vector3 = opts.get("size", Vector3(0.09, 0.035, 0.09))
	var glyph := str(opts.get("glyph", ""))
	var root := Node3D.new()
	root.name = "Btn_" + bid.replace(".", "_").replace("/", "_")
	root.transform = xf
	parent.add_child(root)
	var key := tid + "|" + bid
	var pk := tid + "|" + place_of(bid)
	if not places.has(pk):
		places[pk] = []
	places[pk].append(key)
	var e := {"tid": tid, "bid": bid, "root": root, "size": size, "lit": true, "cap": null, "mesh": null, "hl": null,
		"label": str(opts.get("label", (glyph if glyph != "" else bid) + " BUTTON")).to_upper(), "sphere": bool(opts.get("sphere", false))}
	all[key] = e
	var body := StaticBody3D.new()
	body.collision_layer = LAYER
	body.collision_mask = 0
	var cs := CollisionShape3D.new()
	if e.sphere:
		var ss := SphereShape3D.new()
		ss.radius = size.x * 0.5 + 0.02
		cs.shape = ss
	else:
		var sh := BoxShape3D.new()
		sh.size = size + Vector3(0.014, 0.03, 0.014)
		cs.shape = sh
		body.position = Vector3(0, size.y * 0.5, 0)
	body.add_child(cs)
	body.set_meta("btn", key)
	root.add_child(body)
	if Net.dedicated:
		return e
	if _hl_on == null:
		_hl_on = _hull_mat(Color(1.0, 0.95, 0.35), 4.0)
		_hl_off = _hull_mat(Color(0.65, 0.65, 0.65), 0.6)
	var col: Color = opts.get("color", Color(0.95, 0.92, 0.84))
	var hl := MeshInstance3D.new()
	hl.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	hl.visible = false
	e.hl = hl
	if not bool(opts.get("visual", true)):
		var hs := SphereMesh.new()
		hs.radius = size.x * 0.5 + 0.025
		hs.height = hs.radius * 2.0
		hl.mesh = hs
		hl.material_override = _hl_on
		root.add_child(hl)
		return e
	var rnd := bool(opts.get("round", false))
	# the bezel (a dark ring round the cap), then the cap that moves
	var bz := MeshInstance3D.new()
	bz.mesh = _shape(rnd, Vector3(size.x + 0.024, 0.016, size.z + 0.024))
	bz.material_override = _flat(Color(0.12, 0.09, 0.1))
	bz.position = Vector3(0, 0.004, 0)
	root.add_child(bz)
	var cap := Node3D.new()
	root.add_child(cap)
	e.cap = cap
	var mi := MeshInstance3D.new()
	mi.mesh = _shape(rnd, size)
	mi.position = Vector3(0, size.y * 0.5 + 0.006, 0)
	cap.add_child(mi)
	e.mesh = mi
	var top := MeshInstance3D.new()   # a lighter top slab: reads as a rounded, toy-like cap
	top.mesh = _shape(rnd, Vector3(size.x * 0.84, 0.008, size.z * 0.84))
	top.position = Vector3(0, size.y + 0.007, 0)
	cap.add_child(top)
	e.on = [_lit_mat(col), _lit_mat(col.lightened(0.3))]
	e.hot = _lit_mat(col.lightened(0.45), 0.9)   # (the top while you aim at it: it lights up)
	e.off = [_flat(col.darkened(0.55).lerp(Color(0.3, 0.3, 0.3), 0.5)), _flat(col.darkened(0.45).lerp(Color(0.35, 0.35, 0.35), 0.5))]
	e.top = top
	mi.material_override = e.on[0]
	top.material_override = e.on[1]
	hl.mesh = _shape(rnd, size + Vector3(0.036, 0.024, 0.036))
	hl.position = mi.position
	hl.material_override = _hl_on
	cap.add_child(hl)
	if glyph != "":
		var gh := float(opts.get("glyph_h", minf(size.z * 0.5, 0.05)))
		var ink: Color = opts.get("ink", Color(0.12, 0.08, 0.06) if col.get_luminance() > 0.55 else Color(1, 1, 0.96))
		var l := Label3D.new()
		l.text = glyph
		l.font_size = 64
		l.pixel_size = gh / 64.0
		l.modulate = ink
		l.outline_size = 0 if ink.get_luminance() < 0.5 else 12   # (light text gets a dark rim, so it reads on a bright cap)
		l.outline_modulate = col.darkened(0.6)
		l.double_sided = false
		l.width = 2000
		l.basis = Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
		l.position = Vector3(0, size.y + 0.0125, 0)
		cap.add_child(l)
		e.glyph = l
	return e


static func _shape(rnd: bool, s: Vector3) -> Mesh:
	if rnd:
		var c := CylinderMesh.new()
		c.top_radius = s.x * 0.5
		c.bottom_radius = s.x * 0.5
		c.height = s.y
		c.radial_segments = 24
		c.rings = 1
		return c
	var b := BoxMesh.new()
	b.size = s
	return b


static func _flat(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.roughness = 0.7
	return m


static func _lit_mat(c: Color, glow := 0.3) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.roughness = 0.45
	m.emission_enabled = true
	m.emission = c
	m.emission_energy_multiplier = glow
	return m


## The outline: a slightly bigger shell drawn inside-out, so only its rim shows round the cap.
static func _hull_mat(c: Color, energy: float) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.cull_mode = BaseMaterial3D.CULL_FRONT
	m.albedo_color = c
	m.emission_enabled = true
	m.emission = c
	m.emission_energy_multiplier = energy
	return m


## Where a button is (world space, the middle of its cap).
func pos_of(key: String) -> Vector3:
	var e: Dictionary = all.get(key, {})
	if e.is_empty() or not is_instance_valid(e.root) or not (e.root as Node3D).is_inside_tree():
		return Vector3.INF
	var r: Node3D = e.root
	return r.global_transform * (Vector3.ZERO if e.sphere else Vector3(0, (e.size as Vector3).y * 0.5, 0))


## Buttons within reach of a body position (bots pick from these). Keys.
func near(pos: Vector3, reach := REACH) -> Array:
	var out: Array = []
	for k in all:
		if pos_of(k).distance_to(pos) <= reach:
			out.append(k)
	return out


## The button the camera ray from `o` along `dir` points at: {"key", "pos"}, or {} (nothing, a button out of
## reach of the body at `body`, or one hidden behind something solid). `ex`: bodies the wall check ignores
## (players). Clients call it every frame; labs call it with a camera pose.
## mask LAYER | ZONE_LAYER: outside a game, a PLAY zone (key "@tid|place") or a button (its key).
## skip: zone / button colliders the ray passes through (a zone that does nothing for you now); the hit's "rid".
static func pick(space: PhysicsDirectSpaceState3D, o: Vector3, dir: Vector3, body: Vector3, ex: Array = [], reach := REACH, mask := LAYER, skip: Array[RID] = []) -> Dictionary:
	dir = dir.normalized()
	var q := PhysicsRayQueryParameters3D.create(o, o + dir * (o.distance_to(body) + reach + 0.5))
	q.collision_mask = mask
	q.exclude = skip
	var hit := space.intersect_ray(q)
	if hit.is_empty() or hit.collider == null or not ((hit.collider as Object).has_meta("btn") or (hit.collider as Object).has_meta("zone")):
		return {}
	var at: Vector3 = hit.position
	if at.distance_to(body) > reach:
		return {}
	var wall := solid_hit(space, o, at, ex)
	if not wall.is_empty() and (wall.position as Vector3).distance_to(at) > 0.12:
		return {}
	var c := hit.collider as Object
	return {"key": str(c.get_meta("btn")) if c.has_meta("btn") else "@" + str(c.get_meta("zone")), "pos": at, "rid": hit.rid}


## The first solid thing on the line from `o` to `at` ({} = clear). Only the room counts: players, mugs,
## dice and other loose bodies are looked through (2026-12-03, fair play: a mug set on someone's console, or
## someone standing at their elbow, mustn't stop their presses).
static func solid_hit(space: PhysicsDirectSpaceState3D, o: Vector3, at: Vector3, ex: Array = []) -> Dictionary:
	var w := PhysicsRayQueryParameters3D.create(o, at)
	w.collision_mask = 1
	w.exclude = ex.duplicate()
	for k in 8:
		var hit := space.intersect_ray(w)
		if hit.is_empty() or not (hit.collider is RigidBody3D):
			return hit
		var xs: Array = w.exclude
		xs.append(hit.rid)
		w.exclude = xs
	return {}


## The place a button id belongs to: "s2.hit" -> "s2", "m1.k5" -> "m1"; "spin", "k5", "led." -> "" (the table).
static func place_of(bid: String) -> String:
	var dot := bid.find(".")
	if dot < 2:
		return ""
	var pre := bid.substr(0, dot)
	return pre if _PLACE_RE.search(pre) != null else ""


## The PLAY zones: per place, an invisible box round its buttons (in the frame of its first button, so a
## tilted console gets a tilted box), plus the table's own boxes (play_zone(place) -> [[Transform3D, size]],
## world space: a slot cabinet, the Big Spin's wheel). Layer ZONE_LAYER; nothing collides with them.
func _build_zones() -> void:
	if _zones_built:
		return
	for pk in places:
		var r0: Node3D = all[places[pk][0]].root
		if not r0.is_inside_tree() or not is_inside_tree():
			return   # (not yet: try again next frame)
	_zones_built = true
	for pk in places:
		var keys: Array = places[pk]
		var tid := str(pk).get_slice("|", 0)
		var place := str(pk).get_slice("|", 1)
		var fr := Transform3D((all[keys[0]].root as Node3D).global_basis.orthonormalized(), pos_of(keys[0]))
		var lo := Vector3.INF
		var hi := -Vector3.INF
		for k in keys:
			var lp: Vector3 = fr.affine_inverse() * pos_of(k)
			var hs: Vector3 = (all[k].size as Vector3) * 0.5
			lo = lo.min(lp - hs)
			hi = hi.max(lp + hs)
		lo -= Vector3(0.07, 0.06, 0.07)
		hi += Vector3(0.07, 0.1, 0.07)
		var body := StaticBody3D.new()
		body.name = "Zone_" + str(pk).replace("|", "_").replace(".", "_")
		body.collision_layer = ZONE_LAYER
		body.collision_mask = 0
		body.set_meta("zone", pk)
		add_child(body)
		body.global_transform = Transform3D()
		var boxes: Array = [[fr * Transform3D(Basis(), (lo + hi) * 0.5), hi - lo]]
		var h = handlers.get(tid)
		if h != null and h.has_method("play_zone"):
			boxes.append_array(h.play_zone(place))
		for b in boxes:
			var cs := CollisionShape3D.new()
			var sh := BoxShape3D.new()
			sh.size = (b[1] as Vector3).abs().max(Vector3.ONE * 0.05)
			cs.shape = sh
			body.add_child(cs)
			cs.global_transform = b[0]
		zones[pk] = {"body": body, "pos": fr * ((lo + hi) * 0.5)}


## How far a body position is from a place's nearest button (INF: no such place).
func place_dist(pk: String, pos: Vector3) -> float:
	var d := INF
	for k in places.get(pk, []):
		d = minf(d, pos.distance_to(pos_of(k)))
	return d


# ------------------------------------------------------------------ server

func tick(dt: float) -> void:
	_clock += dt
	_tick_inside(dt)


## The one way to press a button (client RPCs, bots, labs). "" = pressed; otherwise why not:
## unknown / player / rate / range / sight / disabled. A refused press changes nothing.
func press(pid: int, tid: String, bid: String) -> String:
	var err := _check(pid, tid, bid)
	if err != "":
		return _refuse(pid, tid, bid, err)
	stats.pressed += 1
	bcast("_c_press", [tid, bid, pid])
	handlers[tid].on_button(pid, bid)
	return ""


func _check(pid: int, tid: String, bid: String) -> String:
	var key := tid + "|" + bid
	if not all.has(key) or not handlers.has(tid):
		return "unknown"
	var sec := int(_clock)
	var rt: Array = _rate.get(pid, [-1, 0])
	if int(rt[0]) != sec:
		rt = [sec, 0]
	rt[1] = int(rt[1]) + 1
	_rate[pid] = rt
	if int(rt[1]) > RATE:
		return "rate"
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return "player"
	var e: Dictionary = inside.get(pid, {})
	if str(e.get("tid", "")) != tid or str(e.get("place", "")) != place_of(bid):
		return "outside"   # (you press only the machine you entered)
	var at := pos_of(key)
	if not at.is_finite() or p.global_position.distance_to(at) > REACH:
		return "range"
	if not sight(p, at):
		return "sight"
	var h = handlers[tid]
	if h.has_method("button_enabled") and not h.button_enabled(pid, bid):
		return "disabled"
	return ""


# ------------------------------------------------------------------ entering a machine (server)

## Enter a table at a place ("?" = the nearest free one in reach). A place with a prefix ("s2") holds one
## player; if the one asked for is taken (or out of reach), the nearest free place of the same table in reach
## is used instead, unless strict. "" = in; otherwise why not: unknown / player / range / taken. near_bid: the
## button the camera frames first (else the place's button nearest to you).
func enter(pid: int, tid: String, place := "?", strict := false, near_bid := "") -> String:
	if not handlers.has(tid):
		return _refuse(pid, tid, "", "unknown")
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return _refuse(pid, tid, "", "player")
	var pos: Vector3 = p.global_position
	var cands: Array = []
	for pk in places:
		if str(pk).get_slice("|", 0) == tid:
			cands.append(str(pk).get_slice("|", 1))
	if place != "?" and not cands.has(place):
		return _refuse(pid, tid, "", "unknown")
	var want := place
	if place == "?" or (not strict and (not _free(pid, tid, place) or place_dist(tid + "|" + place, pos) > ENTER_REACH)):
		want = ""
		var bd := INF
		var any_near := false
		for c in cands:
			var d := place_dist(tid + "|" + c, pos)
			if d > ENTER_REACH:
				continue
			any_near = true
			if c == place:
				d -= 0.5   # (the one you aimed at wins a near tie)
			if d < bd and _free(pid, tid, c):
				bd = d
				want = c
		if want == "":
			return _refuse(pid, tid, "", "taken" if any_near else "range")
	if place_dist(tid + "|" + want, pos) > ENTER_REACH:
		return _refuse(pid, tid, "", "range")
	if not _free(pid, tid, want):
		return _refuse(pid, tid, "", "taken")
	var rep := near_bid if all.has(tid + "|" + near_bid) and place_of(near_bid) == want else ""
	if rep == "":
		var bd2 := INF
		for k in places[tid + "|" + want]:
			var d2 := pos.distance_to(pos_of(k))
			if d2 < bd2:
				bd2 = d2
				rep = str(all[k].bid)
	inside[pid] = {"tid": tid, "place": want}
	stats["entered"] = int(stats.get("entered", 0)) + 1
	to_peer(pid, "_c_enter", [tid, want, rep])
	return ""


func _free(pid: int, tid: String, place: String) -> bool:
	# (2026-12-03, fair play: a place that's someone else's, their slot machine, their blackjack place, their
	# Rec Room machine mid-round, stays theirs while they step back: nobody squats on it; table.owner_of())
	var h = handlers.get(tid)
	if h != null and h.has_method("owner_of"):
		var o := int(h.owner_of(place))
		if o != 0 and o != pid and game.players_by_peer.has(o):
			return false
	if place == "" or (h != null and h.has_method("shared_place") and h.shared_place(place)):
		return true   # (a one-place table: the Big Spin's stand, the bar, the Peg Drop's stand: the table decides)
	for o in inside:
		if o != pid and str(inside[o].tid) == tid and str(inside[o].place) == place:
			return false
	return true


func _refuse(pid: int, tid: String, bid: String, err: String) -> String:
	stats.refused[err] = int(stats.refused.get(err, 0)) + 1
	var lk := "%d/%s" % [pid, err]
	if not _logged.has(lk):
		_logged[lk] = true
		Net.log_line("buttons: refused %s|%s from %s (%s)" % [tid, bid, mode.pname_of(pid) if mode != null else str(pid), err])
	to_peer(pid, "_c_nope", [tid, bid, err])
	return err


## Server: this player is out of whatever machine they were in (LEAVE, walking away, UNSTUCK, gone).
func drop(pid: int, tell := true) -> void:
	if inside.has(pid):
		inside.erase(pid)
		if tell:
			to_peer(pid, "_c_out", [])


## The machine a player is in: {"tid", "place"} or {}.
func in_of(pid: int) -> Dictionary:
	return inside.get(pid, {})


## Bots and labs: enter the machine this button is on (that exact place) if you aren't in it, then press.
func use(pid: int, tid: String, bid: String) -> String:
	var e: Dictionary = inside.get(pid, {})
	if str(e.get("tid", "")) != tid or str(e.get("place", "")) != place_of(bid):
		if not all.has(tid + "|" + bid):
			return _refuse(pid, tid, bid, "unknown")
		var err := enter(pid, tid, place_of(bid), true, bid)
		if err != "":
			return err
	return press(pid, tid, bid)


## Walking away (and players who left the game): out of the machine (checked 4 times a second).
func _tick_inside(dt: float) -> void:
	_away_t -= dt
	if _away_t > 0.0 or inside.is_empty():
		return
	_away_t = 0.25
	for pid in inside.keys():
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			inside.erase(pid)
			continue
		if place_dist(str(inside[pid].tid) + "|" + str(inside[pid].place), p.global_position) > AWAY_SERVER:
			drop(pid)


@rpc("any_peer", "call_remote", "reliable")
func s_enter(tid: String, place: String) -> void:
	if multiplayer.is_server():
		enter(multiplayer.get_remote_sender_id(), tid, place)


@rpc("any_peer", "call_remote", "reliable")
func s_leave() -> void:
	if multiplayer.is_server():
		drop(multiplayer.get_remote_sender_id(), false)


## A clear line from the player's head to a point (other players and the presser don't block it).
func sight(p, at: Vector3) -> bool:
	var eye: Vector3 = p.global_position + Vector3.UP * EYE
	var hit := solid_hit(get_world_3d().direct_space_state, eye, at)
	return hit.is_empty() or (hit.position as Vector3).distance_to(at) < 0.3


## Is this player aiming at a button in reach right now? (Their {use} belongs to the button then.)
func hovering(pid: int) -> bool:
	var k := str(_hover_of.get(pid, ""))
	if k == "":
		return false
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return false
	if k.begins_with("@"):
		return place_dist(k.substr(1), p.global_position) <= ENTER_REACH + 0.6
	return p.global_position.distance_to(pos_of(k)) <= REACH + 0.6


@rpc("any_peer", "call_remote", "reliable")
func s_press(tid: String, bid: String) -> void:
	if multiplayer.is_server():
		press(multiplayer.get_remote_sender_id(), tid, bid)


@rpc("any_peer", "call_remote", "reliable")
func s_hover(key: String) -> void:
	if multiplayer.is_server():
		_set_hover(multiplayer.get_remote_sender_id(), key)


func _set_hover(pid: int, key: String) -> void:
	if key == "" or not (all.has(key) or (key.begins_with("@") and places.has(key.substr(1)))):
		_hover_of.erase(pid)
	else:
		_hover_of[pid] = key


## A keypad's pending bet for one player, mirrored to them (keypad.gd).
func mirror(pid: int, kp) -> void:
	to_peer(pid, "_c_pend", [kp.key(), int(kp.value(pid))])


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_press(tid: String, bid: String, pid: int) -> void:
	var key := tid + "|" + bid
	if not last_by.has(pid):
		last_by[pid] = {}
	last_by[pid][tid] = bid
	if multiplayer.has_multiplayer_peer() and pid == Net.my_id():
		last_press = {"tid": tid, "bid": bid, "t": Time.get_ticks_msec()}
		if Time.get_ticks_msec() - int(_predicted.get(key, -10000)) < 600:
			return   # (I already animated it)
	anim(key)


@rpc("authority", "call_remote", "reliable")
func _c_nope(tid: String, bid: String, why: String) -> void:
	last_nope = {"tid": tid, "bid": bid, "why": why, "t": Time.get_ticks_msec()}
	if Net.dedicated:
		return
	var w := pos_of(tid + "|" + bid)
	if not w.is_finite():
		var me = _me()
		w = me.global_position if me != null else Vector3.INF
	if w.is_finite():
		AudioX.at("clunk", w, 0.35, 1.6)


## The server put me in a machine: its camera takes over (the tables' focus_xf read engaged() / last_press).
@rpc("authority", "call_remote", "reliable")
func _c_enter(tid: String, place: String, bid: String) -> void:
	var now := Time.get_ticks_msec()
	at = {"tid": tid, "place": place, "t": now}
	last_press = {"tid": tid, "bid": bid, "t": now}
	var w := pos_of(tid + "|" + bid)
	if w.is_finite() and not Net.dedicated:
		AudioX.at("click", w, 0.4, 0.8)


## The server took me out (walked away, UNSTUCK).
@rpc("authority", "call_remote", "reliable")
func _c_out() -> void:
	var was := not at.is_empty()
	if was and on_out.is_valid():
		on_out.call()
	at = {}
	last_press = {}


@rpc("authority", "call_remote", "reliable")
func _c_pend(kkey: String, v: int) -> void:
	var kp = keypads.get(kkey)
	if kp != null:
		kp.shown = v
		kp.redraw(_my_chips())


@rpc("authority", "call_remote", "reliable")
func _c_flash(kkey: String, text: String, col: Color, secs: float) -> void:
	var kp = keypads.get(kkey)
	if kp != null:
		kp._flash_now(text, col, secs)
		kp.redraw(_my_chips())


## The press: the cap dips in and springs back, with a click.
func anim(key: String) -> void:
	var e: Dictionary = all.get(key, {})
	if e.is_empty() or Net.dedicated:
		return
	var at := pos_of(key)
	if at.is_finite():
		AudioX.at("click", at, 0.55, randf_range(0.95, 1.1))
	if e.cap == null:
		return
	var cap: Node3D = e.cap
	var tw0 = cap.get_meta("tw") if cap.has_meta("tw") else null
	if tw0 != null and (tw0 as Tween).is_valid():
		(tw0 as Tween).kill()
	var d := (e.size as Vector3).y * 0.7
	var tw := cap.create_tween()
	tw.tween_property(cap, "position:y", -d, 0.05)
	tw.tween_property(cap, "position:y", 0.0, 0.16).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	cap.set_meta("tw", tw)


## I'm in this table (entered it: the server said so) and still within reach of my place's button.
func engaged(tid: String, slack := 0.8) -> bool:
	if str(at.get("tid", "")) != tid or str(last_press.get("tid", "")) != tid:
		return false
	var me = _me()
	if me == null:
		return false
	var at := pos_of(tid + "|" + str(last_press.bid))
	return at.is_finite() and me.global_position.distance_to(at) <= REACH + slack


## Client: let go of the machine I'm at (LEAVE, a teleport, walking away): its camera hands back the orbit
## camera, and the server hears I'm out.
func release() -> void:
	var was := not at.is_empty()
	last_press = {}
	at = {}
	if was and game != null and Net.my_id() != 0:   # (not after a disconnect: nobody to tell)
		if Net.am_server():
			drop(Net.my_id(), false)
		else:
			rpc_id(1, "s_leave")


## Client: ask to enter the place behind this PLAY zone key ("@tid|place").
func ask_enter(zkey: String) -> void:
	var pk := zkey.substr(1)
	var tid := pk.get_slice("|", 0)
	var place := pk.get_slice("|", 1)
	if Net.am_server():
		enter(Net.my_id(), tid, place)
	else:
		rpc_id(1, "s_enter", tid, place)


func _me():
	if game == null or not multiplayer.has_multiplayer_peer():
		return null
	var p = game.players_by_peer.get(Net.my_id())
	return p if p != null and is_instance_valid(p) else null


func _my_chips() -> int:
	return int(chips_fn.call()) if chips_fn.is_valid() else 0


func _process(dt: float) -> void:
	if game == null or all.is_empty():
		return
	_build_zones()
	if Net.dedicated or Net.my_id() == 0:   # (0: dropped, this frame until main.gd quits / reloads)
		return
	if not at.is_empty():
		var me = _me()
		if me == null or place_dist(str(at.tid) + "|" + str(at.place), me.global_position) > AWAY:
			if on_out.is_valid():
				on_out.call()   # (walked away: the casino lets go of the camera, which calls release())
			release()
	_lit_t -= dt
	if _lit_t <= 0.0:
		_lit_t = 0.1
		_refresh()
	var k := _pick_now()
	if k != hover:
		_show_hl(hover, false)
		hover = k
		_show_hl(hover, true)
	if hover != _sent_hover:
		_sent_hover = hover
		if Net.am_server():
			_set_hover(Net.my_id(), hover)
		else:
			rpc_id(1, "s_hover", hover)
	_ui_tick()
	# (2026-11-29, the owner: "I'd rather use the left mouse button to click on the buttons than E": {grab}
	# presses, {use} still does; the server masks your grab while you aim at a button, casino.gd tick)
	# (2026-12-03, the owner: "I wasn't able to drink anything I bought at the bar". The rail's camera looks at
	# the drink buttons, so with a mug in your hands the crosshair sat on one and {use} bought another drink
	# instead of a sip. Holding something, {use} is the thing's (a sip, a scratch); {grab} still clicks.)
	var use_ok := not holding_now()
	var clicked := Input.is_action_just_pressed("grab") or (use_ok and Input.is_action_just_pressed("use"))
	if hover.begins_with("@"):
		if clicked and get_window().has_focus() and Time.get_ticks_msec() - _asked > 400:
			_asked = Time.get_ticks_msec()
			ask_enter(hover)   # PLAY: the server puts me in (or says no: a clunk)
	elif hover != "" and clicked and get_window().has_focus():
		var e: Dictionary = all[hover]
		if e.lit:
			_predicted[hover] = Time.get_ticks_msec()
			anim(hover)
			if Net.am_server():
				press(Net.my_id(), e.tid, e.bid)
			else:
				rpc_id(1, "s_press", e.tid, e.bid)
		else:
			AudioX.at("clunk", pos_of(hover), 0.3, 1.5)


## Client: I have something in my hands (the server's grab flag on my body).
func holding_now() -> bool:
	var me = _me()
	return me != null and (int(me.net_flags) & 1) != 0


func _pick_now() -> String:
	var me = _me()
	var h = game.hud
	if me == null or h == null or not h.visible or h.blocking() or Net.spectating:
		return ""
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return ""
	var ex: Array = []
	for p in game.players_by_peer.values():
		if is_instance_valid(p):
			ex.append(p.get_rid())
	if at.is_empty():
		# outside a game: only the PLAY zones (a button hit counts as its place's zone)
		# (a zone can be bigger than the console, the Big Spin's wheel: what counts is how near you are to the
		# place's buttons, as the server checks)
		# (2026-12-05, the owner: seated, the crosshair still said "[LMB] Sit" over the seat you're in. A table
		# can say a zone does nothing for me now, zone_useful(place): no prompt, no outline, no click, and the
		# ray goes on through it to what's behind: the bar's rail past your own stool.)
		var skip: Array[RID] = []
		for _i in 3:
			var r0 := pick(get_world_3d().direct_space_state, cam.global_position, -cam.global_basis.z, me.global_position, ex, ZONE_REACH, LAYER | ZONE_LAYER, skip)
			var k0 := str(r0.get("key", ""))
			if k0 != "" and not k0.begins_with("@"):
				k0 = "@" + str(all[k0].tid) + "|" + place_of(str(all[k0].bid))
			if k0 == "" or place_dist(k0.substr(1), me.global_position) > ENTER_REACH - 0.2:
				return ""
			var hz = handlers.get(k0.substr(1).get_slice("|", 0))
			if hz != null and hz.has_method("zone_useful") and not hz.zone_useful(k0.substr(1).get_slice("|", 1)):
				skip.append(r0.rid)
				continue
			return k0
		return ""
	# in a game: only my place's buttons
	var r := pick(get_world_3d().direct_space_state, cam.global_position, -cam.global_basis.z, me.global_position, ex)
	var k := str(r.get("key", ""))
	if k != "" and (str(all[k].tid) != str(at.tid) or place_of(str(all[k].bid)) != str(at.place)):
		return ""
	return k


func _show_hl(key: String, on: bool) -> void:
	var e: Dictionary = all.get(key, {})
	if e.is_empty() or e.hl == null:
		return
	(e.hl as MeshInstance3D).visible = on
	(e.hl as MeshInstance3D).material_override = _hl_on if e.lit else _hl_off
	if e.get("top") != null:
		(e.top as MeshInstance3D).material_override = e.hot if on and e.lit else (e.on[1] if e.lit else e.off[1])


## Lit or not (each table says, for this client), and the keypad LEDs.
func _refresh() -> void:
	for k in all:
		var e: Dictionary = all[k]
		var h = handlers.get(e.tid)
		var lit: bool = h == null or not h.has_method("button_lit") or h.button_lit(e.bid)
		if lit != e.lit:
			e.lit = lit
			if e.mesh != null:
				(e.mesh as MeshInstance3D).material_override = e.on[0] if lit else e.off[0]
				(e.top as MeshInstance3D).material_override = (e.hot if k == hover else e.on[1]) if lit else e.off[1]
			if k == hover:
				_show_hl(k, true)
	var c := _my_chips()
	for kp in keypads.values():
		kp.redraw(c)


var play_shown := ""           # (labs) the PLAY label on screen ("" = none)


## The label under the crosshair: outside a game "[LMB] Play   ROULETTE"; in one "SPIN BUTTON" / "[LMB] press".
func _ui_tick() -> void:
	var h = game.hud
	if h == null:
		return
	if _ui == null:
		var cc := CenterContainer.new()
		cc.name = "ButtonLabel"
		cc.anchor_left = 0.0
		cc.anchor_right = 1.0
		cc.anchor_top = 0.5
		cc.anchor_bottom = 0.5
		cc.offset_top = 30
		cc.offset_bottom = 94
		cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
		h.add_child(cc)
		var v := VBoxContainer.new()
		v.alignment = BoxContainer.ALIGNMENT_CENTER
		v.add_theme_constant_override("separation", 0)
		v.mouse_filter = Control.MOUSE_FILTER_IGNORE
		cc.add_child(v)
		_ui_name = _lbl(v, 22, Color(1, 0.93, 0.45))
		_ui_hint = _lbl(v, 16, Color(1, 1, 1, 0.92))
		var rc := CenterContainer.new()
		rc.mouse_filter = Control.MOUSE_FILTER_IGNORE
		v.add_child(rc)
		_ui_row = HBoxContainer.new()
		_ui_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_ui_row.add_theme_constant_override("separation", 12)
		rc.add_child(_ui_row)
		_ui = cc
	if hover.begins_with("@"):
		# outside a game: ONE prompt, the PLAY chip and the game's name
		_ui.visible = true
		var hd0 = handlers.get(hover.substr(1).get_slice("|", 0))
		var nm := str(hd0.play_name()) if hd0 != null and hd0.has_method("play_name") else ""
		_ui_name.visible = false
		_ui_hint.visible = false
		var txt: String = h.fill_prompt("{grab} Play" + ("  " + nm if nm != "" else ""))   # (one key chip: "[LMB] Play  ROULETTE")
		if hd0 != null and hd0.has_method("play_label"):   # (a table that isn't a game says what the click does: "[LMB] Sit")
			txt = h.fill_prompt(str(hd0.play_label(hover.substr(1).get_slice("|", 1))))
		if txt != play_shown:
			play_shown = txt
			h.fill_chips(_ui_row, txt, 20)
		(_ui_row.get_parent() as Control).visible = txt != ""   # ("" = no prompt: the bar rail, a click still works)
		return
	play_shown = ""
	(_ui_row.get_parent() as Control).visible = false
	_ui_name.visible = true
	_ui_hint.visible = true
	var e: Dictionary = all.get(hover, {})
	_ui.visible = not e.is_empty()
	if e.is_empty():
		return
	var hd = handlers.get(e.tid)
	var name := str(e.label)
	if hd != null and hd.has_method("button_label"):
		var o := str(hd.button_label(e.bid))
		if o != "":
			name = o.to_upper()
	_ui_name.text = name
	_ui_name.add_theme_color_override("font_color", Color(1, 0.93, 0.45) if e.lit else Color(0.75, 0.75, 0.75))
	_ui_hint.text = ("[%s] press" % h.cap_of("grab")) if e.lit else "not now"


func _lbl(parent: Node, size: int, col: Color) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", col)
	l.add_theme_constant_override("outline_size", 6)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and _ui != null and is_instance_valid(_ui):
		_ui.queue_free()   # (it lives on the HUD, which outlives the lobby)
