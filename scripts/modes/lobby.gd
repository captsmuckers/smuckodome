extends "res://scripts/modes/mode.gd"
## Backyard hangout. Stand on a pad to vote; when everyone is on a pad the vote starts.

const PADS := [
	["moving", "MOVING\nDAY", Color(0.9, 0.5, 0.2)],
	["elevator", "ELEVATOR\nOF DOOM", Color(0.85, 0.2, 0.2)],
	["bombs", "BOMB\nSQUAD", Color(1.0, 0.45, 0.1)],
	["fire", "RAGDOLL\nFIREFIGHTERS", Color(0.95, 0.3, 0.1)],
	["bridge", "DUCT TAPE\nBRIDGE", Color(0.7, 0.7, 0.75)],
	["hottub", "HOT TUB\nRALLY", Color(0.3, 0.75, 0.9)],
	["tug", "TUG OF\nWAR (teams)", Color(0.6, 0.4, 0.9)],
	["derby", "CART DERBY\n(free-for-all)", Color(0.3, 0.6, 0.95)],
	["siege", "NEIGHBOR\nSIEGE (teams)", Color(0.4, 0.75, 0.3)],
]
const PER_ROW := 5
const PAD_Z := -7.0
const ROW_GAP := 5.5
const PAD_HALF := 1.7
const COMING_SOON := "HOUSE RULES\n\nCo-op modes:\nwork together,\nblame each other.\n\nTeam modes:\nhats show sides.\n\nTry the vehicles!\nQ / Y"

var countdown := -1.0
var voted := 0
var total := 0
var _leader := -1


func _init() -> void:
	title = "LOBBY"
	spawn_center = Vector3(0, 1.3, 4)
	cam_offset = Vector3(0, 11, 11)


func _pad_x(i: int) -> float:
	return ((i % PER_ROW) - (PER_ROW - 1) * 0.5) * 6.0


func _pad_z(i: int) -> float:
	return PAD_Z - (i / PER_ROW) * ROW_GAP


func build_static() -> void:
	Build.box(self, Vector3(40, 1, 40), Vector3(0, -0.5, 0), GRASS)
	# Street-level ground beyond the fence, so the neighbors' houses stand on something
	Build.box(self, Vector3(120, 0.2, 120), Vector3(0, -0.12, 0), GRASS.darkened(0.12), Vector3.ZERO, false)
	# Picket fence (models) with invisible walls
	for s in [-1, 1]:
		Build.collider(self, Vector3(40, 1.2, 0.3), Vector3(0, 0.6, 20 * s))
		Build.collider(self, Vector3(0.3, 1.2, 40), Vector3(20 * s, 0.6, 0))
	var c := [Vector3(-20, 0, -20), Vector3(20, 0, -20), Vector3(20, 0, 20), Vector3(-20, 0, 20)]
	for k in 4:
		Build.fence_line(self, c[k], c[(k + 1) % 4])
	if Net.dedicated or not Build.Models.exists("suburban/fence"):
		for s in [-1, 1]:   # no models: the old white walls
			Build.box(self, Vector3(40, 1.0, 0.2), Vector3(0, 0.5, 20 * s), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
			Build.box(self, Vector3(0.2, 1.0, 40), Vector3(20 * s, 0.5, 0), Color(0.95, 0.95, 0.9), Vector3.ZERO, false)
	for i in PADS.size():
		var x := _pad_x(i)
		var z := _pad_z(i)
		Build.box(self, Vector3(PAD_HALF * 2, 0.1, PAD_HALF * 2), Vector3(x, 0.05, z), PADS[i][2])
		Build.label(self, PADS[i][1], Vector3(x, 1.6, z), 40, PADS[i][2].lightened(0.4))
	Build.label(self, "SMUCKODOME", Vector3(0, 10.5, -17), 160, Color(1, 0.95, 0.6))
	Build.label(self, "Smuck Happens.", Vector3(0, 9.3, -17), 64, Color(1, 0.75, 0.45))
	Build.label(self, "Stand on a pad to vote for the next game", Vector3(0, 0.4, -2.5), 40, Color(1, 1, 1, 0.9), false).rotation_degrees.x = -90
	# The house behind the yard (model) or the old facade
	if Build.model(self, "suburban/building-type-b", Vector3(0, 0, -27), Vector3(20, 0, 0), 0.0) == null:
		Build.box(self, Vector3(16, 6, 1), Vector3(0, 3, -18.5), WALL)
		Build.box(self, Vector3(17, 0.6, 3), Vector3(0, 6.3, -18), Color(0.55, 0.2, 0.2))
		Build.box(self, Vector3(1.6, 2.6, 0.2), Vector3(0, 1.3, -17.9), DARK_WOOD)
	# Neighbors
	var nb := [["suburban/building-type-e", Vector3(-30, 0, -8), 90.0], ["suburban/building-type-k", Vector3(-30, 0, 10), 90.0],
		["suburban/building-type-n", Vector3(30, 0, -8), -90.0], ["suburban/building-type-s", Vector3(30, 0, 10), -90.0],
		["suburban/building-type-g", Vector3(-24, 0, -30), 0.0], ["suburban/building-type-t", Vector3(24, 0, -30), 0.0]]
	for h in nb:
		Build.model(self, h[0], h[1], Vector3(14, 0, 0), h[2])
	# Trees with solid trunks, planters, a stepping-stone path to the pads
	for t in [Vector3(-17, 0, -17), Vector3(17, 0, -17), Vector3(17.5, 0, 16), Vector3(-17.5, 0, 4), Vector3(16, 0, 3)]:
		if Build.model(self, "suburban/tree-large", t, Vector3(0, 7.5, 0), randf() * 360.0) != null:
			Build.collider(self, Vector3(0.7, 3, 0.7), t + Vector3(0, 1.5, 0))
	for p in [Vector3(-6, 0, -19), Vector3(6, 0, -19)]:
		Build.model(self, "suburban/planter", p, Vector3(2.6, 0, 0))
	for i in 4:
		Build.model(self, "suburban/path-stones-long" if i % 2 == 0 else "suburban/path-stones-messy",
			Vector3(0, 0.01, 3.0 - i * 2.2), Vector3(0, 0, 2.2), 0.0 if i % 2 == 0 else 180.0)
	# Wardrobe: stand on the pad, press Use to change your look
	Build.box(self, Vector3(3.2, 0.08, 3.2), WARDROBE + Vector3(0, 0.04, 0), Color(0.65, 0.4, 0.85))
	Build.label(self, "WARDROBE\nstand here + Use (Q / Y)\nto change your look", WARDROBE + Vector3(0, 2.6, -1.0), 34, Color(0.95, 0.85, 1.0))
	Build.model(self, "furniture/coatRackStanding", WARDROBE + Vector3(-1.2, 0, -1.3), Vector3(0, 2.0, 0))
	Build.model(self, "furniture/bathroomMirror", WARDROBE + Vector3(0.6, 0.9, -1.55), Vector3(0, 1.2, 0))
	# Coming-soon board
	Build.box(self, Vector3(0.3, 5.5, 4.5), Vector3(14, 2.75, 2), DARK_WOOD)
	var l := Build.label(self, COMING_SOON, Vector3(13.8, 2.9, 2), 34, Color(1, 1, 0.85), false)
	l.rotation_degrees.y = -90
	# Hall of Fame board (text comes from the server's party ledger)
	Build.box(self, Vector3(6.5, 6.0, 0.3), Vector3(-13.5, 3.0, -15.0), DARK_WOOD)
	var board := Build.label(self, "HALL OF FAME", Vector3(-13.5, 3.2, -14.8), 30, Color(1, 0.95, 0.75), false)
	board.name = "Board"
	# Grill and a sad kiddie pool for vibes
	Build.cyl(self, 0.5, 0.9, Vector3(-12, 0.45, 6), BLACK)
	Build.cyl(self, 1.8, 0.35, Vector3(-11, 0.17, -1), Color(0.3, 0.7, 1.0))


func server_start() -> void:
	# Joyride corner: try out the vehicles while waiting.
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-14, 0.7, 12)), {"kind": "cart"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-12, 0.7, 12)), {"kind": "chair"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-9.5, 0.7, 12)), {"kind": "mower"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-6.5, 0.8, 13)), {"kind": "tub"})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI), Vector3(-2.5, 0.9, 13.5)), {"kind": "hottub"})
	for i in 5:
		furniture("Trash Can", {"shape": "cyl", "radius": 0.35, "height": 0.9, "color": Color(0.4, 0.45, 0.4), "mass": 6.0, "fragility": 0.0, "model": "furniture/trashcan"}, Vector3(-6 + i * 0.9, 0.5, 10))
	game.spawn("prop", Vector3(3, 1, 2), {"shape": "sphere", "radius": 0.45, "color": Color(1, 0.3, 0.3), "mass": 1.0, "bounce": 0.8, "fragility": 0.0})
	game.spawn("prop", Vector3(-3, 1, 2), {"shape": "sphere", "radius": 0.45, "color": Color(0.3, 0.5, 1), "mass": 1.0, "bounce": 0.8, "fragility": 0.0})
	for i in 6:
		game.spawn("prop", Vector3(8 + (i % 3) * 0.6, 0.3 + (i / 3) * 0.55, -2), {"size": Vector3(0.5, 0.5, 0.5), "color": Color(0.7, 0.55, 0.35), "mass": 5.0, "fragility": 0.0, "model": "furniture/cardboardBoxClosed"})
	for i in 3:
		game.spawn("prop", Vector3(-8 + i * 1.5, 0.4, 12), {"parts": [
			{"shape": "cyl", "radius": 0.18, "height": 0.5, "color": Color(0.2, 0.4, 0.9)},
			{"shape": "sphere", "radius": 0.16, "offset": Vector3(0, 0.35, 0), "color": Color(1, 0.85, 0.7)},
			{"shape": "cyl", "radius": 0.02, "height": 0.35, "offset": Vector3(0, 0.6, 0), "color": Color(0.9, 0.1, 0.1), "nocol": true},
		], "mass": 3.0, "fragility": 0.0})


var _board_t := 0.0
const WARDROBE := Vector3(15.5, 0, 13.5)
const Looks = preload("res://scripts/looks.gd")
var _prev_b := {}


func server_tick(dt: float) -> void:
	_lab_wardrobe(dt)
	_wardrobe()
	_board_t -= dt
	if _board_t <= 0.0:
		_board_t = 2.0   # resend now and then so late joiners see it
		game.set_board(Net.board_text())
	# Headless test (--lab=vote): stand the host on the last pad (second row) and expect that mode to load.
	if Net.lab == "vote":
		var me = game.players_by_peer.get(1)
		if me != null and me.global_position.distance_to(Vector3(_pad_x(PADS.size() - 1), 1.0, _pad_z(PADS.size() - 1))) > 1.0:
			respawn(me, Vector3(_pad_x(PADS.size() - 1), 1.0, _pad_z(PADS.size() - 1)))
	var counts := []
	counts.resize(PADS.size())
	counts.fill(0)
	voted = 0
	total = 0
	for p in players():
		total += 1
		for i in PADS.size():
			var pos: Vector3 = p.global_position
			if absf(pos.x - _pad_x(i)) < PAD_HALF and absf(pos.z - _pad_z(i)) < PAD_HALF and pos.y < 3.0:
				counts[i] += 1
				voted += 1
				break
	if total > 0 and voted == total:
		if countdown < 0:
			countdown = 5.0
		countdown -= dt
		var best := 0
		for i in PADS.size():
			if counts[i] > counts[best]:
				best = i
		_leader = best
		if countdown <= 0:
			countdown = -1.0
			game.request_mode(PADS[best][0])
	else:
		countdown = -1.0
		_leader = -1


var _wr_t := 0.0
var _lab_seen: Array = []


## --lab=wardrobe: host walks into the wardrobe and presses Use twice.
func _lab_wardrobe(dt: float) -> void:
	if Net.lab != "wardrobe":
		return
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	_wr_t += dt
	if _wr_t < 0.3:
		respawn(me, WARDROBE + Vector3(0, 1.0, 0))
	var press := (_wr_t > 1.0 and _wr_t < 1.05) or (_wr_t > 2.0 and _wr_t < 2.05)
	game.inputs[1] = {"m": Vector2.ZERO, "b": 8 if press else 0}
	var look := str(Net.players[1].get("look", ""))
	if _lab_seen.is_empty() or _lab_seen[-1] != look:
		_lab_seen.append(look)
	if _wr_t > 3.0:
		print("LAB wardrobe ", JSON.stringify({"looks": _lab_seen, "entity_look": me.look, "player_ok": is_instance_valid(me)}))
		get_tree().quit()


func _wardrobe() -> void:
	for p in players():
		var b: int = game.inputs.get(p.peer_id, {}).get("b", 0)
		var pressed: int = b & ~int(_prev_b.get(p.peer_id, 0))
		_prev_b[p.peer_id] = b
		if not (pressed & 8) or p.vehicle != null or p.grab_target != null:
			continue
		var d: Vector3 = p.global_position - WARDROBE
		if absf(d.x) < 1.6 and absf(d.z) < 1.6 and d.y < 2.5 and Net.players.has(p.peer_id):
			var cur := Looks.resolve(str(Net.players[p.peer_id].get("look", "")), p.pname)
			var nxt: String = Looks.LIST[(Looks.index_of(cur) + 1) % Looks.LIST.size()][0]
			Net.change_look(p.peer_id, nxt)
			game.announce("%s is now %s" % [p.pname, Looks.nice(nxt)])


func is_over() -> bool:
	return false


func hud() -> Dictionary:
	var center := ""
	if countdown >= 0 and _leader >= 0:
		center = "%s in %d" % [PADS[_leader][1].replace("\n", " "), ceili(countdown)]
	return {
		"title": "LOBBY",
		"timer": -1.0,
		"lines": ["Stand on a pad to vote", "%d / %d voted" % [voted, total]],
		"center": center,
	}
