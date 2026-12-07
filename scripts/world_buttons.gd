extends Node3D
## World buttons: chunky buttons that are parts of objects, for every mode (2026-11-29, the owner: "Pads are a
## terrible design across the board. Replace this everywhere."). Aim the crosshair at one within reach and
## press LEFT CLICK ({grab}; {use} works too). The casino keeps its own gambling buttons
## (scripts/lobby/casino/buttons.gd, keypads and chips); this is the general one, with nothing about money in it.
##
## mode.gd owns one node per mode ("WorldButtons", the same path on every peer, so the RPCs line up), made the
## first time a mode reads `buttons`, and ticks it. Add buttons in build_static() (every peer):
##
##   buttons.add(self, "shop.melon", parent, WorldButtons.face(pos, normal, text_up),
##       {"label": "WATERMELON", "glyph": "$10", "color": Color.GREEN, "team": 0, "led": "shop.melon"})
##   buttons.led(self, "shop.melon", parent, WorldButtons.face(pos2, normal, text_up), {"size": Vector2(0.5, 0.16)})
##
## Handler (usually the mode itself; any object with these methods, all optional but on_button):
##   on_button(pid, bid)              server: a press that passed every check
##   button_enabled(pid, bid) -> bool server: may this player press it now? (default yes)
##   button_refused(pid, bid, why)    server: a press was refused (why: team / disabled / cooldown / range ...)
##   on_hold(pid, bid, dt)            server: every tick while the player keeps {grab}/{use} down on it
##                                    (the press started on the button, still aimed at, in reach)
##   button_lit(bid) -> bool          client: draw it lit (legal for me now)? (default yes)
##   button_label(bid) -> String      client: the hover name now ("" = the one from add())
##   button_chip(bid, lit) -> String  client: the key chip under the name now, in prompt form ("{use} buy $500",
##                                    "hold {use} rebuild +$10", "NO POWER"); "" = the default "[LMB] press"
##   led_text(lid)                    client: an LED's text now: a String, [String, Color], or null for the
##                                    server's text (set_led)
##   (mode) button_actions() -> Array client: the actions that press a button now (default ["grab", "use"];
##                                    Deadline on a pad: ["use"], its RT fires)
##   id                               (optional) the handler's id (tid); default "m". Button ids (bid) are
##                                    the handler's own strings.
##
## Server: press(pid, tid, bid) -> "" or why not: THE way in (clients' RPCs, bots, labs). set_led(tid, lid,
## text, col) (synced, on change), flash(pid, tid, lid, text, secs, col) (one player). aim_at(pid, key) (bots
## and labs: what a client's hover would say), near(pos), spot_for(key), hovering(pid).
##
## - A button: a cap (box or round) on a dark bezel, an optional glyph on its face, and a pick-only collider
##   on physics layer 23 (LAYER, the casino's too: nothing collides with it, it never blocks a body, the camera
##   arm or a throw). It follows its parent (a moving body works).
## - Hover (client, every frame): the ray from the camera through the crosshair against LAYER, no further
##   than REACH from your body and not behind a wall. The hovered button gets a glowing outline, and under the
##   crosshair its NAME and a "[LMB] press" key chip. The server is told what you aim at (one reliable RPC
##   when it changes).
## - Input masking (core): a {grab}/{use} press that starts while you aim at a button in reach belongs to the
##   button until you let go: the server takes those bits (and their press counters) out of game.inputs before
##   player.gd and the mode read them (filter(), from game.gd), so a click never grabs, throws or fires.
##   A button already held when you aim at a button stays yours (carrying keeps carrying).
## - Press: {grab}/{use} on the hovered button -> a reliable RPC -> press(): it exists, the player is within
##   REACH with a clear line of sight from the head, team, the per-button cooldown, enabled, RATE a second.
##   Then everyone sees it dip in with a click (one broadcast), and on_button runs. Your own click animates at
##   once (prediction); a refusal clunks.

const AudioX = preload("res://scripts/audio.gd")
const LAYER := 1 << 22         # physics layer 23: button picking only (same layer as the casino's)
const REACH := 3.0             # metres from your body to the button
const RATE := 8                # presses a second, most (per player)
const EYE := 0.65              # line of sight starts this far above the body centre (the head)
const MASK := 2 | 8            # {grab} and {use}
const PC_NIB := [0, 2]         # their press counters in input "pc" (player.gd PRESS_BITS: grab 0, use 2)
const LED_INK := Color(1.0, 0.72, 0.25)

var game
var mode
var handlers := {}             # tid -> handler
var all := {}                  # "tid|bid" -> button entry
var leds := {}                 # "tid|lid" -> LED entry
var stats := {"pressed": 0, "refused": {}, "masked": 0, "held": 0}
var _rate := {}                # server: pid -> [second, count]
var _clock := 0.0
var _hover_of := {}            # server: pid -> key they aim at
var _in := {}                  # server: pid -> input filter state
var _cd := {}                  # server: key -> clock when its cooldown ends
var _srv_led := {}             # server (and mirrored on clients): "tid|lid" -> [text, colour]
var _logged := {}

# client
var hover := ""
var _sent_hover := ""
var _predicted := {}
var _lit_t := 0.0
var _hello := false
var _now := 0.0               # client clock (game time: flashes, prediction)
var _hl_on: StandardMaterial3D
var _hl_off: StandardMaterial3D
var _ui: Control = null
var _ui_name: Label = null
var _ui_row: HBoxContainer = null
var _ui_last := ""


func _init(m = null) -> void:
	name = "WorldButtons"
	mode = m
	if m != null:
		game = m.game


## A pose for a button (or an LED) on a face: +Y out of the face along `normal`, text reading up along
## `text_up` (on the face), +X to the text's right.
static func face(pos: Vector3, normal: Vector3, text_up: Vector3) -> Transform3D:
	var y := normal.normalized()
	var z := -(text_up - y * text_up.dot(y)).normalized()
	return Transform3D(Basis(y.cross(z), y, z), pos)


static func tid_of(h) -> String:
	var v = h.get("id") if h != null else null
	return "m" if v == null or str(v) == "" else str(v)


## Add a button. xf: its pose in parent's space (see face()); the cap stands on +Y and dips along -Y.
## opts: label (the hover name), glyph (text on the cap), color, size (Vector3: x across, y how far it stands
## out, z along the text; default a 0.26 m outdoor cap), round, glyph_h, ink, visual (false: only the picker
## and the outline, for a part you draw yourself), sphere (with visual false: a ball picker of radius
## size.x / 2), team (only that team may press it; others see it dark), cooldown (seconds after any press
## before anyone can press it again), led (an LED id: refusals flash on it), hold (true: on_hold runs).
func add(h, bid: String, parent: Node3D, xf: Transform3D, opts := {}) -> Dictionary:
	var tid := tid_of(h)
	handlers[tid] = h
	var size: Vector3 = opts.get("size", Vector3(0.26, 0.08, 0.26))
	var glyph := str(opts.get("glyph", ""))
	var root := Node3D.new()
	root.name = "WBtn_" + bid.replace(".", "_").replace("/", "_").replace("|", "_")
	root.transform = xf
	parent.add_child(root)
	var key := tid + "|" + bid
	var e := {"tid": tid, "bid": bid, "root": root, "size": size, "lit": true, "cap": null, "mesh": null, "hl": null, "top": null,
		"label": str(opts.get("label", (glyph if glyph != "" else bid) + " BUTTON")).to_upper(), "sphere": bool(opts.get("sphere", false)),
		"team": int(opts.get("team", -1)), "cooldown": float(opts.get("cooldown", 0.0)), "led": str(opts.get("led", "")),
		"hold": bool(opts.get("hold", false))}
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
		sh.size = size + Vector3(0.03, 0.04, 0.03)
		cs.shape = sh
		body.position = Vector3(0, size.y * 0.5, 0)
	body.add_child(cs)
	body.set_meta("wbtn", key)
	body.set_meta("wface", not e.sphere)   # (a ball picker works from any side)
	root.add_child(body)
	if Net.dedicated:
		return e
	if _hl_on == null:
		_hl_on = _hull_mat(Color(1.0, 0.95, 0.35), 4.0)
		_hl_off = _hull_mat(Color(0.65, 0.65, 0.65), 0.6)
	var col: Color = opts.get("color", Color(0.95, 0.3, 0.22))
	var hl := MeshInstance3D.new()
	hl.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	hl.visible = false
	e.hl = hl
	if not bool(opts.get("visual", true)):
		var hs := SphereMesh.new()
		hs.radius = size.x * 0.5 + 0.03
		hs.height = hs.radius * 2.0
		hl.mesh = hs
		hl.material_override = _hl_on
		root.add_child(hl)
		return e
	var rnd := bool(opts.get("round", false))
	var rim := maxf(0.024, size.x * 0.12)
	var bz := MeshInstance3D.new()
	bz.mesh = _shape(rnd, Vector3(size.x + rim, 0.02, size.z + rim))
	bz.material_override = _flat(Color(0.12, 0.09, 0.1))
	bz.position = Vector3(0, 0.006, 0)
	root.add_child(bz)
	var cap := Node3D.new()
	root.add_child(cap)
	e.cap = cap
	var mi := MeshInstance3D.new()
	mi.mesh = _shape(rnd, size)
	mi.position = Vector3(0, size.y * 0.5 + 0.008, 0)
	cap.add_child(mi)
	e.mesh = mi
	var top := MeshInstance3D.new()   # a lighter top slab: reads as a rounded, toy-like cap
	top.mesh = _shape(rnd, Vector3(size.x * 0.84, 0.01, size.z * 0.84))
	top.position = Vector3(0, size.y + 0.009, 0)
	cap.add_child(top)
	e.on = [_lit_mat(col), _lit_mat(col.lightened(0.3))]
	e.hot = _lit_mat(col.lightened(0.45), 0.9)
	e.off = [_flat(col.darkened(0.55).lerp(Color(0.3, 0.3, 0.3), 0.5)), _flat(col.darkened(0.45).lerp(Color(0.35, 0.35, 0.35), 0.5))]
	e.top = top
	mi.material_override = e.on[0]
	top.material_override = e.on[1]
	hl.mesh = _shape(rnd, size + Vector3(0.05, 0.03, 0.05))
	hl.position = mi.position
	hl.material_override = _hl_on
	cap.add_child(hl)
	if glyph != "":
		var gh := float(opts.get("glyph_h", minf(size.z * 0.36, 0.1)))
		var ink: Color = opts.get("ink", Color(0.12, 0.08, 0.06) if col.get_luminance() > 0.55 else Color(1, 1, 0.96))
		var l := Label3D.new()
		l.text = glyph
		l.font_size = 64
		l.pixel_size = gh / 64.0
		l.modulate = ink
		l.outline_size = 0 if ink.get_luminance() < 0.5 else 12
		l.outline_modulate = col.darkened(0.6)
		l.double_sided = false
		l.width = 2000
		l.basis = Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
		l.position = Vector3(0, size.y + 0.016, 0)
		cap.add_child(l)
		e.glyph = l
	return e


## An LED: a dark panel on an object with a short glowing text (a price, a cooldown, a name). xf as add().
## Text per client: handler.led_text(lid) if it returns a String/[String, Color], else the server's set_led().
## opts: size (Vector2 m), text (the start text), color, text_h (m), bezel (false: no panel, just the text).
func led(h, lid: String, parent: Node3D, xf: Transform3D, opts := {}) -> Label3D:
	var tid := tid_of(h)
	handlers[tid] = h
	var key := tid + "|" + lid
	var e := {"tid": tid, "lid": lid, "label": null, "text": "", "col": opts.get("color", LED_INK), "flash": "", "flash_col": LED_INK, "flash_until": 0}
	leds[key] = e
	if Net.dedicated:
		return null
	var sz: Vector2 = opts.get("size", Vector2(0.5, 0.16))
	var root := Node3D.new()
	root.name = "WLed_" + lid.replace(".", "_").replace("/", "_").replace("|", "_")
	root.transform = xf
	parent.add_child(root)
	if bool(opts.get("bezel", true)):
		var p := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(sz.x, 0.03, sz.y)
		p.mesh = bm
		p.material_override = _flat(Color(0.06, 0.06, 0.07))
		p.position = Vector3(0, 0.015, 0)
		root.add_child(p)
		var fr := MeshInstance3D.new()
		var fm := BoxMesh.new()
		fm.size = Vector3(sz.x + 0.04, 0.02, sz.y + 0.04)
		fr.mesh = fm
		fr.material_override = _flat(Color(0.18, 0.17, 0.16))
		fr.position = Vector3(0, 0.008, 0)
		root.add_child(fr)
	var l := Label3D.new()
	l.font_size = 64
	l.pixel_size = float(opts.get("text_h", sz.y * 0.62)) / 64.0
	l.modulate = e.col
	l.outline_size = 8
	l.outline_modulate = Color(0.02, 0.02, 0.02)
	l.double_sided = false
	l.width = 2000
	l.basis = Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	l.position = Vector3(0, 0.033, 0)
	l.text = str(opts.get("text", ""))
	e.text = l.text
	root.add_child(l)
	e.label = l
	return l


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


## Where a body stands to press a button: `back` metres out from its face (flat), at ground_y + 0.95 (a body
## centre). Bots walk here; labs respawn here.
func spot_for(key: String, back := 1.3, ground_y := 0.0) -> Vector3:
	var at := pos_of(key)
	if not at.is_finite():
		return Vector3.INF
	var n: Vector3 = (all[key].root as Node3D).global_basis.y
	n.y = 0.0
	n = n.normalized() if n.length() > 0.05 else Vector3.FORWARD
	var p := at + n * back
	return Vector3(p.x, ground_y + 0.95, p.z)


## The button the camera ray from `o` along `dir` points at: {"key", "pos"}, or {} (nothing, one out of
## reach of the body at `body`, or one hidden behind something solid). `ex`: bodies the wall check ignores.
static func pick(space: PhysicsDirectSpaceState3D, o: Vector3, dir: Vector3, body: Vector3, ex: Array = [], reach := REACH) -> Dictionary:
	dir = dir.normalized()
	var q := PhysicsRayQueryParameters3D.create(o, o + dir * (o.distance_to(body) + reach + 0.5))
	q.collision_mask = LAYER
	var hit := space.intersect_ray(q)
	if hit.is_empty() or hit.collider == null or not (hit.collider as Object).has_meta("wbtn"):
		return {}
	var at: Vector3 = hit.position
	if at.distance_to(body) > reach:
		return {}
	var col := hit.collider as Node3D
	if bool(col.get_meta("wface", true)) and (o - at).dot((col.get_parent() as Node3D).global_basis.y) < -0.05:
		return {}   # (buttons are one-sided: you can't press one from behind its board)
	var w := PhysicsRayQueryParameters3D.create(o, at)
	w.collision_mask = 1
	w.exclude = ex
	var wall := space.intersect_ray(w)
	if not wall.is_empty() and (wall.position as Vector3).distance_to(at) > 0.16:
		return {}
	return {"key": str((hit.collider as Object).get_meta("wbtn")), "pos": at}


# ------------------------------------------------------------------ server

## Every server tick, from mode.gd (before the mode's own tick): the clock, hold-to-use, late LED sync.
func tick(dt: float) -> void:
	_clock += dt
	for pid in _hover_of.keys():
		var k: String = _hover_of[pid]
		var e: Dictionary = all.get(k, {})
		if e.is_empty():
			continue
		var st: Dictionary = _in.get(pid, {})
		if int(st.get("own", 0)) == 0 or int(st.get("raw", 0)) & MASK == 0:
			continue
		var h = handlers.get(e.tid)
		if h == null or not e.hold or not h.has_method("on_hold"):
			continue
		if _check(pid, e.tid, e.bid, false) != "":
			continue
		stats.held += 1
		h.on_hold(pid, e.bid, dt)


## The input mask (game.gd calls it through mode.gd before and after the mode's tick; each input dict is
## filtered once). See the header.
func filter(inputs: Dictionary) -> void:
	for pid in inputs:
		var inp = inputs[pid]
		if not (inp is Dictionary) or inp.has("_wb"):
			continue
		inp["_wb"] = true
		var raw := int(inp.get("b", 0))
		var st: Dictionary = _in.get(pid, {})
		if st.is_empty():
			st = {"prev": raw, "own": 0, "raw": raw, "off": [0, 0], "last": [-1, -1]}
			_in[pid] = st
		var hov := hovering(pid)
		var edges := raw & ~int(st.prev)
		st.prev = raw
		st.raw = raw
		var own := int(st.own)
		if hov:
			own |= edges & MASK
		own &= raw
		st.own = own
		if own != 0:
			inp["b"] = raw & ~own
			stats.masked += 1
		if inp.has("pc"):
			var pc := int(inp["pc"])
			for i in PC_NIB.size():
				var sh: int = PC_NIB[i] * 4
				var real := (pc >> sh) & 15
				var out := real
				if int(st.last[i]) < 0:
					st.last[i] = real
					st.off[i] = 0
				if hov:
					out = int(st.last[i])
					st.off[i] = (real - out) & 15
				else:
					out = (real - int(st.off[i])) & 15
				st.last[i] = out
				pc = (pc & ~(15 << sh)) | (out << sh)
			inp["pc"] = pc


## The one way to press a button (client RPCs, bots, labs). "" = pressed; otherwise why not:
## unknown / rate / player / range / sight / team / cooldown / disabled. A refused press changes nothing.
func press(pid: int, tid: String, bid: String) -> String:
	var err := _check(pid, tid, bid, true)
	var key := tid + "|" + bid
	if err != "":
		stats.refused[err] = int(stats.refused.get(err, 0)) + 1
		var lk := "%d/%s" % [pid, err]
		if not _logged.has(lk):
			_logged[lk] = true
			Net.log_line("world buttons: refused %s from %s (%s)" % [key, mode.pname_of(pid) if mode != null else str(pid), err])
		to_peer(pid, "_c_nope", [key, err])
		var h = handlers.get(tid)
		if h != null and h.has_method("button_refused") and err in ["team", "disabled", "cooldown"]:
			h.button_refused(pid, bid, err)
		return err
	stats.pressed += 1
	var e: Dictionary = all[key]
	if e.cooldown > 0.0:
		_cd[key] = _clock + float(e.cooldown)
	bcast("_c_press", [key, pid])
	handlers[tid].on_button(pid, bid)
	return ""


## Press by key ("tid|bid"), for bots and labs.
func press_key(pid: int, key: String) -> String:
	var e: Dictionary = all.get(key, {})
	if e.is_empty():
		return "unknown"
	return press(pid, e.tid, e.bid)


func _check(pid: int, tid: String, bid: String, counted: bool) -> String:
	var key := tid + "|" + bid
	if not all.has(key) or not handlers.has(tid):
		return "unknown"
	if counted:
		var sec := int(_clock)
		var rt: Array = _rate.get(pid, [-1, 0])
		if int(rt[0]) != sec:
			rt = [sec, 0]
		rt[1] = int(rt[1]) + 1
		_rate[pid] = rt
		if int(rt[1]) > RATE:
			return "rate"
	var p = game.players_by_peer.get(pid) if game != null else null
	if p == null or not is_instance_valid(p):
		return "player"
	var tb := take_box(pid, key)
	if tb.size != Vector3.ZERO:
		# a take from a pick volume round a machine (from any side): reach to the volume, sight into it
		if p.global_position.distance_to(_closest(tb, p.global_position)) > REACH:
			return "range"
		if not sight_box(p, tb):
			return "sight"
	else:
		var at := pos_of(key)
		if not at.is_finite() or p.global_position.distance_to(at) > REACH:
			return "range"
		if not sight(p, at, key):
			return "sight"
	var e: Dictionary = all[key]
	if int(e.team) >= 0 and mode != null and mode.team_of(pid) != int(e.team):
		return "team"
	if counted and _clock < float(_cd.get(key, -1.0)):
		return "cooldown"
	var h = handlers[tid]
	if h.has_method("button_enabled") and not h.button_enabled(pid, bid):
		return "disabled"
	return ""


## A clear line from the player's head to a button, from in front of its face (other players don't block it).
func sight(p, at: Vector3, key := "") -> bool:
	var eye: Vector3 = p.global_position + Vector3.UP * EYE
	var e: Dictionary = all.get(key, {})
	if not e.is_empty() and not e.sphere and (eye - at).dot((e.root as Node3D).global_basis.y) < -0.05:
		return false
	var q := PhysicsRayQueryParameters3D.create(eye, at)
	q.collision_mask = 1
	var ex: Array = []
	for o in game.players_by_peer.values():
		if is_instance_valid(o):
			ex.append(o.get_rid())
	q.exclude = ex
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	return hit.is_empty() or (hit.position as Vector3).distance_to(at) < 0.2


## A take volume (a handler's take_box(pid, bid) -> AABB, size zero = none): a pick-only volume round a whole
## machine that is that button too while something waits there for this player (Deadline's BLACK BUDGET gun,
## THE AUGMENTOR's tray). The client lights it from any side (wface false), so the server tests reach and sight
## to the volume instead of the button's face: no facing test, and a ray that ends inside the volume (the
## machine's own body) counts as seen. (v0.25.2 review: side and back takes were refused as "sight".)
func take_box(pid: int, key: String) -> AABB:
	var e: Dictionary = all.get(key, {})
	if e.is_empty():
		return AABB()
	var h = handlers.get(e.tid)
	if h == null or not h.has_method("take_box"):
		return AABB()
	return h.take_box(pid, e.bid)


static func _closest(b: AABB, q: Vector3) -> Vector3:
	return Vector3(clampf(q.x, b.position.x, b.end.x), clampf(q.y, b.position.y, b.end.y), clampf(q.z, b.position.z, b.end.z))


## A clear line from the player's head into a take volume: to its nearest point or to its middle, where a
## hit inside the volume (grown a little) is the machine itself.
func sight_box(p, b: AABB) -> bool:
	var eye: Vector3 = p.global_position + Vector3.UP * EYE
	var ex: Array = []
	for o in game.players_by_peer.values():
		if is_instance_valid(o):
			ex.append(o.get_rid())
	var space := get_world_3d().direct_space_state
	var grown := b.grow(0.25)
	for at in [_closest(b, eye), b.get_center()]:
		var q := PhysicsRayQueryParameters3D.create(eye, at)
		q.collision_mask = 1
		q.exclude = ex
		var hit := space.intersect_ray(q)
		if hit.is_empty() or (hit.position as Vector3).distance_to(at) < 0.3 or grown.has_point(hit.position):
			return true
	return false


## Is this player aiming at a button in reach right now? (A {grab}/{use} press is the button's then.)
func hovering(pid: int) -> bool:
	var k := str(_hover_of.get(pid, ""))
	if k == "" or game == null:
		return false
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return false
	var tb := take_box(pid, k)
	if tb.size != Vector3.ZERO:
		return p.global_position.distance_to(_closest(tb, p.global_position)) <= REACH + 0.6
	return p.global_position.distance_to(pos_of(k)) <= REACH + 0.6


func hover_of(pid: int) -> String:
	return str(_hover_of.get(pid, ""))


## Server: say what a player aims at, as their client would (bots, labs). "" = nothing.
func aim_at(pid: int, key: String) -> void:
	_set_hover(pid, key)


## Server: an LED's text for everyone (sent only when it changes; late joiners get it when they arrive).
func set_led(tid: String, lid: String, text: String, col := LED_INK) -> void:
	var key := tid + "|" + lid
	var v: Array = _srv_led.get(key, [])
	if not v.is_empty() and v[0] == text and v[1] == col:
		return
	_srv_led[key] = [text, col]
	bcast("_c_led", [key, text, col])


## Server: flash a short text on an LED for one player (NEED $20, RED ONLY...).
func flash(pid: int, tid: String, lid: String, text: String, secs := 1.4, col := Color(1, 0.3, 0.25)) -> void:
	to_peer(pid, "_c_flash", [tid + "|" + lid, text, secs, col])


@rpc("any_peer", "call_remote", "reliable")
func s_press(tid: String, bid: String) -> void:
	if multiplayer.is_server():
		var pid := multiplayer.get_remote_sender_id()
		_set_hover(pid, tid + "|" + bid)   # (the press says what you aim at, even if the hover lagged)
		press(pid, tid, bid)


@rpc("any_peer", "call_remote", "reliable")
func s_hover(key: String) -> void:
	if multiplayer.is_server():
		_set_hover(multiplayer.get_remote_sender_id(), key)


@rpc("any_peer", "call_remote", "reliable")
func s_hello() -> void:
	if multiplayer.is_server() and not _srv_led.is_empty():
		rpc_id(multiplayer.get_remote_sender_id(), "_c_leds", _srv_led)


func _set_hover(pid: int, key: String) -> void:
	if key == "" or not all.has(key):
		_hover_of.erase(pid)
	else:
		_hover_of[pid] = key


## Run a client method here (if this peer draws) and on every connected client.
func bcast(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	if not multiplayer.has_multiplayer_peer():
		return
	var peers := multiplayer.get_peers()
	for pid in Net.players.keys():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


## Run a client method for one player only (the host player runs it directly).
func to_peer(pid: int, method: String, args: Array) -> void:
	if not multiplayer.has_multiplayer_peer() or pid == Net.my_id():
		if not Net.dedicated:
			callv(method, args)
	elif multiplayer.get_peers().has(pid):
		callv("rpc_id", [pid, method] + args)


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_press(key: String, pid: int) -> void:
	if multiplayer.has_multiplayer_peer() and pid == Net.my_id():
		if _now - float(_predicted.get(key, -100.0)) < 0.6:
			return   # (I already animated it)
	anim(key)


@rpc("authority", "call_remote", "reliable")
func _c_nope(key: String, _why: String) -> void:
	var at := pos_of(key)
	if at.is_finite():
		AudioX.at("clunk", at, 0.35, 1.6)


@rpc("authority", "call_remote", "reliable")
func _c_led(key: String, text: String, col: Color) -> void:
	_srv_led[key] = [text, col]


@rpc("authority", "call_remote", "reliable")
func _c_leds(d: Dictionary) -> void:
	for k in d:
		_srv_led[k] = d[k]


@rpc("authority", "call_remote", "reliable")
func _c_flash(key: String, text: String, secs: float, col: Color) -> void:
	var e: Dictionary = leds.get(key, {})
	if e.is_empty():
		return
	e.flash = text
	e.flash_col = col
	e.flash_until = _now + secs
	_led_draw(key)


## The press: the cap dips in and springs back, with a click.
func anim(key: String) -> void:
	var e: Dictionary = all.get(key, {})
	if e.is_empty() or Net.dedicated:
		return
	var at := pos_of(key)
	if at.is_finite():
		AudioX.at("click", at, 0.6, randf_range(0.9, 1.05))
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


func _me():
	if game == null or not multiplayer.has_multiplayer_peer():
		return null
	var p = game.players_by_peer.get(Net.my_id())
	return p if p != null and is_instance_valid(p) else null


func _my_team() -> int:
	var me = _me()
	return int(me.team) if me != null and me.get("team") != null else -1


func _process(dt: float) -> void:
	_now += dt
	if Net.dedicated or game == null or (all.is_empty() and leds.is_empty()) or Net.my_id() == 0:
		return
	if not _hello and not multiplayer.is_server() and _me() != null:
		_hello = true
		rpc_id(1, "s_hello")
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
		if multiplayer.is_server():
			_set_hover(Net.my_id(), hover)
		else:
			rpc_id(1, "s_hover", hover)
	_ui_tick()
	var acts := _press_actions()
	if hover != "" and (Input.is_action_just_pressed(acts[0]) or (acts.size() > 1 and Input.is_action_just_pressed(acts[1]))) and get_window().has_focus():
		var e: Dictionary = all[hover]
		if e.lit:
			_predicted[hover] = _now
			anim(hover)
			if multiplayer.is_server():
				press(Net.my_id(), e.tid, e.bid)
			else:
				rpc_id(1, "s_press", e.tid, e.bid)
		else:
			AudioX.at("clunk", pos_of(hover), 0.3, 1.5)


## {grab} and {use} press a button, unless the mode narrows it (Deadline on a pad: only X, its RT fires).
func _press_actions() -> Array:
	if mode != null and is_instance_valid(mode) and mode.has_method("button_actions"):
		var a: Array = mode.button_actions()
		if not a.is_empty():
			return a
	return ["grab", "use"]


func _pick_now() -> String:
	if all.is_empty():
		return ""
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
	var r := pick(get_world_3d().direct_space_state, cam.global_position, -cam.global_basis.z, me.global_position, ex)
	return str(r.get("key", ""))


func _show_hl(key: String, on: bool) -> void:
	var e: Dictionary = all.get(key, {})
	if e.is_empty() or e.hl == null:
		return
	(e.hl as MeshInstance3D).visible = on
	(e.hl as MeshInstance3D).material_override = _hl_on if e.lit else _hl_off
	if e.top != null:
		(e.top as MeshInstance3D).material_override = e.hot if on and e.lit else (e.on[1] if e.lit else e.off[1])


func _lit_for(e: Dictionary) -> bool:
	if int(e.team) >= 0 and _my_team() != int(e.team):
		return false
	var h = handlers.get(e.tid)
	return h == null or not h.has_method("button_lit") or h.button_lit(e.bid)


## Lit or not (team, then the handler, for this client) and the LEDs, 10 times a second.
func _refresh() -> void:
	for k in all:
		var e: Dictionary = all[k]
		var lit := _lit_for(e)
		if lit != e.lit:
			e.lit = lit
			if e.mesh != null:
				(e.mesh as MeshInstance3D).material_override = e.on[0] if lit else e.off[0]
				(e.top as MeshInstance3D).material_override = (e.hot if k == hover else e.on[1]) if lit else e.off[1]
			if k == hover:
				_show_hl(k, true)
	for k in leds:
		_led_draw(k)


func _led_draw(key: String) -> void:
	var e: Dictionary = leds.get(key, {})
	if e.is_empty() or e.label == null:
		return
	var text := ""
	var col: Color = e.col
	if _now < float(e.flash_until):
		text = str(e.flash)
		col = e.flash_col
	else:
		var v = null
		var h = handlers.get(e.tid)
		if h != null and h.has_method("led_text"):
			v = h.led_text(e.lid)
		if v == null:
			var s: Array = _srv_led.get(key, [])
			if not s.is_empty():
				v = [s[0], s[1]]
			else:
				v = [e.text, e.col]   # (nothing from the server yet: the LED's start text)
		if v is Array and (v as Array).size() >= 2:
			text = str(v[0])
			col = v[1]
		elif v != null:
			text = str(v)
	var l: Label3D = e.label
	if l.text != text:
		l.text = text
	if l.modulate != col:
		l.modulate = col


## Under the crosshair: the button's NAME and a "[LMB] press" key chip (no sentences).
func _ui_tick() -> void:
	var h = game.hud
	if h == null:
		return
	if _ui == null:
		var cc := CenterContainer.new()
		cc.name = "WorldButtonLabel"
		cc.anchor_left = 0.0
		cc.anchor_right = 1.0
		cc.anchor_top = 0.5
		cc.anchor_bottom = 0.5
		cc.offset_top = 30
		cc.offset_bottom = 100
		cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
		h.add_child(cc)
		var v := VBoxContainer.new()
		v.alignment = BoxContainer.ALIGNMENT_CENTER
		v.add_theme_constant_override("separation", 2)
		v.mouse_filter = Control.MOUSE_FILTER_IGNORE
		cc.add_child(v)
		_ui_name = Label.new()
		_ui_name.add_theme_font_size_override("font_size", 22)
		_ui_name.add_theme_constant_override("outline_size", 6)
		_ui_name.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
		_ui_name.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_ui_name.mouse_filter = Control.MOUSE_FILTER_IGNORE
		v.add_child(_ui_name)
		var rc := CenterContainer.new()
		rc.mouse_filter = Control.MOUSE_FILTER_IGNORE
		v.add_child(rc)
		_ui_row = HBoxContainer.new()
		_ui_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
		rc.add_child(_ui_row)
		_ui = cc
	var e: Dictionary = all.get(hover, {})
	_ui.visible = not e.is_empty()
	if e.is_empty():
		return
	var hd = handlers.get(e.tid)
	var nm := str(e.label)
	if hd != null and hd.has_method("button_label"):
		var o := str(hd.button_label(e.bid))
		if o != "":
			nm = o.to_upper()
	_ui_name.text = nm
	_ui_name.add_theme_color_override("font_color", Color(1, 0.93, 0.45) if e.lit else Color(0.75, 0.75, 0.75))
	var chip := "[%s] press" % h.cap_of(str(_press_actions()[0]))
	var t := int(e.team)
	if not e.lit:
		chip = ("%s ONLY" % ["RED", "BLUE"][t]) if t >= 0 and t < 2 and _my_team() != t else "not now"
	if hd != null and hd.has_method("button_chip") and not (t >= 0 and t < 2 and _my_team() != t):
		var c := str(hd.button_chip(e.bid, e.lit))   # (the handler says what a press does and costs)
		if c != "":
			chip = h.fill_prompt(c)
	if chip != _ui_last:
		_ui_last = chip
		h.fill_chips(_ui_row, chip, 17)


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and _ui != null and is_instance_valid(_ui):
		_ui.queue_free()   # (it lives on the HUD, which outlives the mode)
