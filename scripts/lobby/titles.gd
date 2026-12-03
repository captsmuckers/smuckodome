extends "res://scripts/lobby/part.gd"
## Earned headwear, in the lobby only:
## - the Hall of Fame leader (most party points) wears a gold CROWN with a gold CHAMPION title;
## - last place (fewest points among those who have played a game) wears a DUNCE CAP with a big red
##   LOSER title.
## Both follow the party ledger live (Net.ledger), aren't shop items, and can't be taken off: while one
## is on, your own hat is hidden, and a new look / outfit gets it straight back.
## Server: picks the two every half second and sends them to everyone (late joiners too).
## Every drawing peer: puts the hats and titles on whoever the server named.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const Cosmetics = preload("res://scripts/cosmetics.gd")
const UI = preload("res://scripts/ui/theme.gd")
const GOLD := Color(1.0, 0.8, 0.2)
const LOSER_RED := Color(1.0, 0.18, 0.15)

var champ := 0    # peer ids (0 = nobody)
var loser := 0
var _pick_t := 0.0
var _resend_t := 0.0


## The champion and the last place among `pids` ({"champ": pid, "loser": pid}, 0 = none). Pure, so labs
## can call it. names: pid -> name; ledger: Net.ledger; played: name -> rounds played (Net.played).
## Champion: most points (> 0); ties: more wins, then whoever came first in `pids`.
## Loser: fewest points among those who have played, never the champion, and only if they're behind
## the champion; ties: more shame titles, then fewer wins, then name.
static func pick(pids: Array, names: Dictionary, ledger: Dictionary, played: Dictionary) -> Dictionary:
	var pts := func(pid): return int(ledger.get(names.get(pid, ""), {}).get("pts", 0))
	var wins := func(pid): return int(ledger.get(names.get(pid, ""), {}).get("wins", 0))
	var shame := func(pid):
		var n := 0
		var d: Dictionary = ledger.get(names.get(pid, ""), {}).get("shame", {})
		for k in d:
			n += int(d[k])
		return n
	var c := 0
	for pid in pids:
		if pts.call(pid) <= 0:
			continue
		if c == 0 or pts.call(pid) > pts.call(c) or (pts.call(pid) == pts.call(c) and wins.call(pid) > wins.call(c)):
			c = pid
	var l := 0
	if c != 0:
		for pid in pids:
			if pid == c or int(played.get(names.get(pid, ""), 0)) <= 0 or pts.call(pid) >= pts.call(c):
				continue
			if l == 0:
				l = pid
				continue
			var a: Array = [pts.call(pid), -shame.call(pid), wins.call(pid), str(names.get(pid, ""))]
			var b: Array = [pts.call(l), -shame.call(l), wins.call(l), str(names.get(l, ""))]
			if a < b:
				l = pid
	return {"champ": c, "loser": l}


# ------------------------------------------------------------------ server

func tick(dt: float) -> void:
	_pick_t -= dt
	_resend_t -= dt
	if _pick_t > 0.0:
		return
	_pick_t = 0.5
	var pids: Array = []
	var names := {}
	var ids: Array = Net.players.keys()
	ids.sort_custom(func(a, b): return int(Net.players[a].get("seq", 0)) < int(Net.players[b].get("seq", 0)))
	for pid in ids:
		if game.players_by_peer.has(pid):
			pids.append(pid)
			names[pid] = str(Net.players[pid].name)
	var r := pick(pids, names, Net.ledger, Net.played)
	if r.champ != champ or r.loser != loser or _resend_t <= 0.0:
		if r.champ != champ and r.champ != 0 and champ != 0:
			game.announce("%s takes the CROWN!" % names[r.champ])
		if r.loser != loser and r.loser != 0 and loser != 0:
			game.announce("%s gets the DUNCE CAP" % names[r.loser])
		_resend_t = 3.0   # now and then for late joiners
		if not Net.dedicated:
			_c_titles(r.champ, r.loser)
		else:
			champ = r.champ
			loser = r.loser
		var peers := multiplayer.get_peers()
		for pid in Net.audience():
			if pid != 1 and peers.has(pid):
				rpc_id(pid, "_c_titles", r.champ, r.loser)


@rpc("authority", "call_remote", "reliable")
func _c_titles(c: int, l: int) -> void:
	champ = c
	loser = l


# ------------------------------------------------------------------ every drawing peer

func kind_of(pid: int) -> String:
	if pid != 0 and pid == champ:
		return "crown"
	if pid != 0 and pid == loser:
		return "dunce"
	return ""


func _process(_dt: float) -> void:
	if Net.dedicated or game == null:
		return
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if is_instance_valid(p):
			_wear(p, kind_of(pid))


## Keep player p in the earned hat `kind` ("" = none), with its title over the name tag.
func _wear(p: Node3D, kind: String) -> void:
	var cur: String = str(p.get_meta("earned", ""))
	var holder = p.get("_char")
	if cur != kind:
		p.set_meta("earned", kind)
		for n in [_meta(p, "earned_hat"), _meta(p, "earned_title")]:
			if n != null and is_instance_valid(n):
				var host: Node = n.get_meta("att", n)
				host.queue_free()
		p.remove_meta("earned_hat")
		p.remove_meta("earned_title")
		if kind != "":
			var hat := _make_hat(kind)
			var anchor: Node3D = Cosmetics.mount(holder, "head", "earned_att") if holder != null else null
			if anchor != null:
				anchor.add_child(hat)
				hat.set_meta("att", anchor.get_parent())   # the BoneAttachment3D: freed with the hat
			else:
				p.add_child(hat)   # no rigged body (capsule people): on top of the head
				hat.position = Vector3(0, 0.82, 0)
			p.set_meta("earned_hat", hat)
			var t := Label3D.new()
			t.name = "EarnedTitle"
			t.text = "CHAMPION" if kind == "crown" else "LOSER"
			t.font = UI.bold()
			t.font_size = 56 if kind == "crown" else 84
			t.modulate = GOLD if kind == "crown" else LOSER_RED
			t.outline_size = 16
			t.outline_modulate = Color(0.25, 0.12, 0.0) if kind == "crown" else Color(0.2, 0, 0)
			t.billboard = BaseMaterial3D.BILLBOARD_ENABLED
			t.fixed_size = true
			t.pixel_size = 0.0009
			t.offset = Vector2(0, 52 if kind == "crown" else 64)   # (pixels) just above the name tag
			t.top_level = true
			Interp.off(t)   # moved every frame below
			p.add_child(t)
			p.set_meta("earned_title", t)
	var tl = _meta(p, "earned_title")
	if tl != null and is_instance_valid(tl):
		(tl as Label3D).global_position = Interp.drawn_pos(p) + Vector3.UP * 1.35
	# The shop hat comes off while an earned one is on (it would poke through), and back on after.
	if holder != null and is_instance_valid(holder):
		for n in holder.find_children("wear_att_head", "BoneAttachment3D", true, false):
			(n as Node3D).visible = kind == ""


func _make_hat(kind: String) -> Node3D:
	var root := Node3D.new()
	root.name = "EarnedHat_" + kind
	if kind == "crown":
		var gold := StandardMaterial3D.new()
		gold.albedo_color = GOLD
		gold.metallic = 0.85
		gold.roughness = 0.3
		gold.cull_mode = BaseMaterial3D.CULL_DISABLED
		gold.emission_enabled = true
		gold.emission = GOLD * 0.25
		var band := CylinderMesh.new()
		band.top_radius = 0.2
		band.bottom_radius = 0.185
		band.height = 0.13
		band.cap_top = false
		band.cap_bottom = false
		_mi(root, band, Vector3(0, 0.4, 0), gold)
		var gem := StandardMaterial3D.new()
		gem.albedo_color = Color(0.9, 0.1, 0.2)
		gem.emission_enabled = true
		gem.emission = Color(0.6, 0.05, 0.1)
		for i in 5:
			var a := TAU * i / 5.0
			var spike := CylinderMesh.new()
			spike.top_radius = 0.0
			spike.bottom_radius = 0.06
			spike.height = 0.15
			var at := Vector3(sin(a) * 0.17, 0.53, cos(a) * 0.17)
			_mi(root, spike, at, gold)
			var ball := SphereMesh.new()
			ball.radius = 0.022
			ball.height = 0.044
			_mi(root, ball, at + Vector3(0, 0.08, 0), gold)
			var g := SphereMesh.new()
			g.radius = 0.03
			g.height = 0.06
			_mi(root, g, Vector3(sin(a + TAU / 10.0) * 0.2, 0.4, cos(a + TAU / 10.0) * 0.2), gem)
	else:
		var paper := StandardMaterial3D.new()
		paper.albedo_color = Color(0.97, 0.95, 0.88)
		paper.roughness = 0.9
		var cone := CylinderMesh.new()
		cone.top_radius = 0.0
		cone.bottom_radius = 0.17
		cone.height = 0.62
		cone.radial_segments = 24
		var c := _mi(root, cone, Vector3(0, 0.6, 0), paper)
		c.rotation_degrees.x = -8.0   # a little floppy
		var d := Label3D.new()
		d.text = "D"
		d.font_size = 120
		d.pixel_size = 0.0016
		d.modulate = Color(0.12, 0.1, 0.25)
		d.outline_size = 0
		d.position = Vector3(0, -0.1, 0.118)   # on the front of the cone (front = +z here)
		d.rotation_degrees.x = -15.0
		c.add_child(d)
	return root


func _mi(parent: Node3D, mesh: Mesh, at: Vector3, mat: Material) -> MeshInstance3D:
	var m := MeshInstance3D.new()
	m.mesh = mesh
	m.material_override = mat
	m.position = at
	parent.add_child(m)
	return m


static func _meta(n: Object, key: String):
	return n.get_meta(key) if n.has_meta(key) else null
