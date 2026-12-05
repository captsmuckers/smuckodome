extends "res://scripts/lobby/casino/table.gd"
## THE LOUNGE: every seat in the casino you can sit in, and the jukebox (2026-12-04, the owner: "i see these chairs
## in the casino back room but i cant sit"; and the floor the long bar freed, docs/designs/casino.md 4).
##   - EARL'S bar stools: five along the drink rail, three at the counter's north return.
##   - THE SNUG, north of the bar: a leather booth (two high-backed benches facing over a table), four places.
##   - The jukebox corner, south of the bar: three club chairs round a low table, and the JUKEBOX on the east wall.
##   - THE BACK ROOM: two pairs of club chairs, one by the Snail Derby, one by the craps pit.
## Sitting is the casino's own seat (casino.gd sit / stand, like the pinball's lockdown bar): aim at a seat and
## LEFT-CLICK ("[LMB] Sit", the seat is a machine-button PLAY zone), {jump} stands you up in front of it. Seated you
## play the sit pose (everyone sees it), you can still order from the rail, pick up a drink and sip it, and puff a
## cigar. It isn't a gambling seat, so it isn't guarded (fair.gd OPEN_TABLES): a slap knocks you off your stool,
## like any bar. The jukebox: LEFT-CLICK it and the casino's music moves on to another song for everyone inside.

const Decor = preload("res://scripts/lobby/casino/decor.gd")
const SIT_UP := 0.32          # the body's origin above the seat top while sitting (the sit pose's hips: tuned in screenshots)
const SIT_BACK := 0.04        # and this far back on the seat
const STAND_OUT := 0.95       # standing up puts you this far in front of the seat
const SEAT_H := {"stool": 0.8, "club": 0.45, "booth": 0.48}
const JUKE := Vector3(14.62, 0, 9.85)   # the jukebox (casino coordinates), against the east wall, facing west
const JUKE_GAP := 6.0         # seconds between songs changed at the jukebox (anyone's)

static var _seats: Array = []

var st := {"sat": 0, "stood": 0, "songs": 0, "refused": 0}
var _juke_cd := 0.0
var _sync_t := 0.0
var _sent := {}

# client
var sitters := {}             # pid -> seat index (as the server sent it)
var _posed := {}              # pid -> true: I set that player's sit pose
var songs_heard := 0          # (labs) jukebox skips this client played


func _init() -> void:
	id = "lounge"
	steps = []


static func _look(from: Vector3, to: Vector3) -> float:
	var d := to - from
	return rad_to_deg(atan2(-d.x, -d.z))


## Every seat: {"kind", "at" (casino floor point under its middle), "yaw" (the way its sitter faces, degrees,
## 0 = north / -z), "h" (the seat's top), "out" (where standing up puts you, from "at": off the stool away from the
## counter, out of the booth's open end, beside a club chair at a table, else in front of the chair)}.
static func seats() -> Array:
	if not _seats.is_empty():
		return _seats
	var out: Array = []
	for z in [-0.7, 0.6, 1.9, 3.2, 4.5]:   # EARL'S: along the drink rail, facing the counter (east)
		out.append(["stool", Vector3(10.35, 0, z), -90.0, Vector3(-0.75, 0, 0)])
	for x in [11.8, 12.75, 13.7]:          # at the counter's north return, facing it (south)
		out.append(["stool", Vector3(x, 0, L.BAR_Z0 - 0.55), 180.0, Vector3(0, 0, -0.75)])
	for x in [13.05, 14.25]:               # THE SNUG: the booth's north bench (facing south) and south bench
		out.append(["booth", Vector3(x, 0, SNUG_N), 180.0, Vector3(11.85 - x, 0, 0)])
		out.append(["booth", Vector3(x, 0, SNUG_S), 0.0, Vector3(11.85 - x, 0, 0)])
	out.append(["club", Vector3(12.9, 0, 8.8), 180.0, Vector3(-1.0, 0, -0.1)])   # the jukebox corner, round its table
	out.append(["club", Vector3(12.9, 0, 10.95), 0.0, Vector3(-1.0, 0, 0.1)])
	out.append(["club", Vector3(11.8, 0, 9.85), -90.0, Vector3(0, 0, -1.05)])
	var race := Vector3(-7.5, 0, 26.2)     # THE BACK ROOM: by the derby track, watching the race...
	for o in [Vector3(-3.7, 0, 28.7), Vector3(-5.1, 0, 29.45)]:
		out.append(["club", o, _look(o, race), Vector3.INF])
	var pit := Vector3(-9.0, 0, 17.2)      # ...and by the craps pit
	for o in [Vector3(-14.1, 0, 13.25), Vector3(-14.15, 0, 14.6)]:
		out.append(["club", o, _look(o, pit), Vector3.INF])
	for e in out:
		var y := deg_to_rad(float(e[2]))
		var o: Vector3 = e[3] if (e[3] as Vector3).is_finite() else Vector3(-sin(y), 0, -cos(y)) * STAND_OUT
		_seats.append({"kind": e[0], "at": e[1], "yaw": e[2], "h": float(SEAT_H[e[0]]), "out": o})
	return _seats


const SNUG_N := -6.25         # the booth benches (z), the table between them
const SNUG_S := -3.75
const SNUG_X := 13.65         # the benches' middle (they run from x 12.3 to the east wall)


static func facing_of(i: int) -> Vector3:
	var y := deg_to_rad(float(seats()[i].yaw))
	return Vector3(-sin(y), 0, -cos(y))


## Where a sitter's body is held (world space).
static func seat_xf(i: int) -> Transform3D:
	var s: Dictionary = seats()[i]
	var b := Basis(Vector3.UP, deg_to_rad(float(s.yaw)))
	return Transform3D(b, L.at(s.at) + Vector3.UP * (float(s.h) + SIT_UP) - facing_of(i) * SIT_BACK)


## Where you stand up (world space, a body position).
static func stand_spot(i: int) -> Vector3:
	return L.at(seats()[i].at) + (seats()[i].out as Vector3) + Vector3.UP * 1.0


static func seat_count() -> int:
	return seats().size()


# ------------------------------------------------------------------ building (every peer)

func build() -> void:
	var all := seats()
	for i in all.size():
		var s: Dictionary = all[i]
		var top := L.at(s.at) + Vector3.UP * float(s.h)
		btn.add(self, "c%d.sit" % i, self, Transform3D(Basis(Vector3.UP, deg_to_rad(float(s.yaw))), top - Vector3.UP * 0.06),
			{"visual": false, "size": Vector3(0.42, 0.1, 0.42), "label": "SIT"})
		var yaw := float(s.yaw)
		match str(s.kind):
			"club":
				Build.collider(self, Vector3(0.9, 0.45, 0.8), L.at(s.at) + Vector3(0, 0.225, 0), yaw)
				Decor.club_chair(self, L.at(s.at), yaw)
			"stool":
				Decor.stool(self, L.at(s.at))
	# the booth: two benches and the table between them (solid), against the east wall
	var blen := L.HALF.x - 12.3
	for b in [[SNUG_N, 180.0], [SNUG_S, 0.0]]:
		var bz: float = b[0]
		var back := bz + (-0.33 if b[1] == 180.0 else 0.33)   # (a bench's back is behind its sitter)
		Build.collider(self, Vector3(blen, 0.48, 0.56), L.at(Vector3(SNUG_X, 0.24, bz)))
		Build.collider(self, Vector3(blen, 1.3, 0.12), L.at(Vector3(SNUG_X, 0.65, back)))
		Decor.booth(self, L.at(Vector3(SNUG_X, 0, bz)), b[1], blen)
	var tz := (SNUG_N + SNUG_S) * 0.5
	Build.collider(self, Vector3(blen - 0.3, 0.76, 0.8), L.at(Vector3(SNUG_X + 0.1, 0.38, tz)))
	Decor.table(self, L.at(Vector3(SNUG_X + 0.1, 0, tz)), 0.76, 0.4, blen - 0.3)
	Build.collider(self, Vector3(0.7, 0.5, 0.7), L.at(Vector3(12.9, 0.25, 9.85)))
	Decor.table(self, L.at(Vector3(12.9, 0, 9.85)), 0.5, 0.38)
	_jukebox()
	if Net.dedicated:
		return
	_snug_dressing(tz)
	# standing ashtrays by the Back Room's chairs (it's a cigar lounge too)
	for a in [Vector3(-4.6, 0, 28.5), Vector3(-13.4, 0, 13.9)]:
		Decor.cyl(self, 0.05, 0.05, 0.82, L.at(a) + Vector3(0, 0.41, 0), Decor.brass())
		Decor.cyl(self, 0.17, 0.12, 0.06, L.at(a) + Vector3(0, 0.84, 0), Decor.iron())
		Decor.cyl(self, 0.14, 0.18, 0.03, L.at(a) + Vector3(0, 0.015, 0), Decor.iron())
	Decor.lights(self)


## The snug's dressing: a low lamp over the table, a framed picture over the booth, a candle in a red glass.
func _snug_dressing(tz: float) -> void:
	var c := L.C
	Decor.pendant(self, c + Vector3(SNUG_X + 0.15, 0, tz), 1.95, 0.24)
	Decor.box(self, Vector3(0.04, 0.9, 1.4), c + Vector3(L.HALF.x - 0.03, 2.05, tz), Decor.brass())
	Decor.box(self, Vector3(0.04, 0.8, 1.3), c + Vector3(L.HALF.x - 0.05, 2.05, tz), Decor.mat(Color(0.12, 0.16, 0.14), 0.7))
	for k in 3:   # (an old racing print: three horses... well, snails)
		Decor.cyl(self, 0.09, 0.09, 0.02, c + Vector3(L.HALF.x - 0.07, 1.9 + k * 0.03, tz - 0.4 + k * 0.4), Decor.mat([Color(0.8, 0.3, 0.25), Color(0.3, 0.5, 0.8), Color(0.85, 0.7, 0.3)][k], 0.6), Vector3(0, 0, 90))
	Decor.cyl(self, 0.04, 0.035, 0.08, c + Vector3(SNUG_X - 0.3, 0.8, tz), Decor.mat(Color(0.7, 0.1, 0.08, 0.7), 0.1, 0.0, 0.9))
	Decor.ball(self, 0.015, c + Vector3(SNUG_X - 0.3, 0.86, tz), L.glow_mat(Color(1, 0.7, 0.3), 3.0))
	var sn := L.neon(self, "THE SNUG", c + Vector3(L.HALF.x - 0.05, 2.75, tz), 44, Color(1.0, 0.5, 0.45), -90.0)
	sn.pixel_size = 0.008


## The jukebox: a rounded cabinet with bubbling neon tubes, records behind the glass, a grille, and one big NEXT
## button (also its PLAY zone: one click changes the song).
func _jukebox() -> void:
	var o := L.at(JUKE)
	Build.collider(self, Vector3(0.62, 1.75, 1.0), o + Vector3(0, 0.875, 0))
	var front := o + Vector3(-0.32, 0, 0)
	btn.add(self, "j0.next", self, Buttons.face(front + Vector3(-0.01, 0.9, 0), Vector3(-1, 0, 0), Vector3.UP),
		{"glyph": "NEXT", "label": "NEXT SONG", "color": Color(1.0, 0.35, 0.5), "size": Vector3(0.17, 0.05, 0.17), "round": true, "glyph_h": 0.045})
	if Net.dedicated:
		return
	var wd := Decor.wood()
	Decor.box(self, Vector3(0.6, 1.25, 0.98), o + Vector3(0, 0.625, 0), wd)
	Decor.cyl(self, 0.49, 0.49, 0.6, o + Vector3(0, 1.25, 0), wd, Vector3(0, 0, 90), 28)
	Decor.box(self, Vector3(0.64, 0.08, 1.02), o + Vector3(0, 0.04, 0), Decor.brass())
	# the glass dome with records behind it
	Decor.box(self, Vector3(0.02, 0.42, 0.62), front + Vector3(-0.005, 1.3, 0), Decor.mat(Color(0.1, 0.08, 0.12), 0.1))
	for k in 5:
		Decor.cyl(self, 0.1, 0.1, 0.008, front + Vector3(0.03, 1.22 + (k % 2) * 0.12, -0.24 + k * 0.12), Decor.mat(Color(0.04, 0.04, 0.05), 0.2), Vector3(0, 0, 90))
	Decor.box(self, Vector3(0.025, 0.42, 0.62), front + Vector3(-0.012, 1.3, 0), Decor.mat(Color(0.8, 0.9, 1.0, 0.18), 0.04))
	# neon tubes up both sides and over the arch, a grille under the button
	var cols := [Color(1.0, 0.45, 0.2), Color(0.3, 0.8, 1.0), Color(1.0, 0.3, 0.6)]
	for sz in [-0.44, 0.44]:
		L.glow(self, Vector3(0.05, 1.05, 0.05), front + Vector3(-0.01, 0.62, sz), cols[0] if sz < 0 else cols[1], 2.6)
	for k in 9:
		var a := PI * float(k) / 8.0
		L.glow(self, Vector3(0.05, 0.09, 0.09), front + Vector3(-0.01, 1.25 + sin(a) * 0.47, cos(a) * 0.44), cols[2], 2.6)
	Decor.box(self, Vector3(0.02, 0.5, 0.66), front + Vector3(-0.005, 0.5, 0), Decor.iron())
	for k in 7:
		Decor.box(self, Vector3(0.015, 0.46, 0.012), front + Vector3(-0.02, 0.5, -0.27 + k * 0.09), Decor.brass())
	var t := L.neon(self, "JUKEBOX", front + Vector3(-0.03, 1.6, 0), 40, Color(1.0, 0.85, 0.4), -90.0)
	t.pixel_size = 0.0045


## Its PLAY zones: a seat's whole chair or stool; the jukebox's whole cabinet.
func play_zone(place: String) -> Array:
	if place == "j0":
		return [[Transform3D(Basis(), L.at(JUKE) + Vector3(0, 0.9, 0)), Vector3(0.66, 1.8, 1.04)]]
	if not place.begins_with("c"):
		return []
	var i := int(place.substr(1))
	if i < 0 or i >= seat_count():
		return []
	var s: Dictionary = seats()[i]
	var b := Basis(Vector3.UP, deg_to_rad(float(s.yaw)))
	var sz := Vector3(0.5, float(s.h) + 0.15, 0.5) if str(s.kind) == "stool" else Vector3(0.8, 0.95, 0.75)
	return [[Transform3D(b, L.at(s.at) + Vector3.UP * sz.y * 0.5), sz]]


## Client: what the crosshair says over a seat / the jukebox ("[LMB] Sit").
func play_label(place: String) -> String:
	return "{grab} Next song  JUKEBOX" if place == "j0" else "{grab} Sit"


func play_name() -> String:
	return "THE LOUNGE"


## Client: no "[LMB] Sit" over the seat I'm sitting in (another seat still moves me over; the jukebox always works).
func zone_useful(place: String) -> bool:
	var s: Array = casino.me.get("seat", []) if casino != null else []
	return not (place.begins_with("c") and s.size() == 2 and str(s[0]) == id and int(s[1]) == int(place.substr(1)))


# ------------------------------------------------------------------ server

## A seat is its sitter's: nobody else steps into it (buttons.gd _free).
func owner_of(place: String) -> int:
	if not place.begins_with("c"):
		return 0
	var i := int(place.substr(1))
	var p = casino.seated_in(id, i)
	return int(p.peer_id) if p != null else 0


func tick(dt: float) -> void:
	_juke_cd = maxf(0.0, _juke_cd - dt)
	# a click on a seat (or the jukebox) enters its place: sit down there (play the song), and that's the click done
	for pid in btn.inside.keys():
		var e: Dictionary = btn.inside[pid]
		if str(e.tid) != id:
			continue
		btn.drop(pid)
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			continue
		var place := str(e.place)
		if place == "j0":
			next_song(pid)
		elif place.begins_with("c"):
			sit_down(p, int(place.substr(1)))
	# {jump} stands you up (in a machine from your seat, the bar's rail or the humidor: the first {jump} leaves that)
	for pid in casino.seats.keys():
		if str(casino.seats[pid].tid) == id and (casino.pressed_of(pid) & 1):
			if not btn.in_of(pid).is_empty():
				btn.drop(pid)
				continue
			var p = game.players_by_peer.get(pid)
			if p != null and is_instance_valid(p):
				casino.stand(p)
	_sync(dt)


## Server: sit p in seat i. "" = seated; else why not (seat, seated, busy, taken).
func sit_down(p, i: int) -> String:
	if i < 0 or i >= seat_count():
		return "seat"
	if casino.seats.has(p.peer_id):
		if str(casino.seats[p.peer_id].tid) != id or casino.seated_in(id, i) != null:
			return "seated"
		casino.stand(p, true)   # (from one lounge seat to another: just move over)
	if p.vehicle != null or p.knocked > 0.0:
		st.refused += 1
		return "busy"
	if not casino.sit(p, id, i, seat_xf(i)):
		st.refused += 1
		return "taken"
	st.sat += 1
	_sync_t = 1.0   # (everyone sees the pose now)
	return ""


func on_button(pid: int, bid: String) -> void:
	if bid == "j0.next":
		next_song(pid)


## Server: the jukebox moves the music on (everyone inside hears the change). "" = done, "wait" = too soon.
func next_song(pid: int) -> String:
	if _juke_cd > 0.0:
		st.refused += 1
		return "wait"
	_juke_cd = JUKE_GAP
	st.songs += 1
	sfx("click", L.at(JUKE) + Vector3(-0.3, 1.0, 0), 0.6, 0.7)
	bcast("_c_juke", [pid])
	return ""


func on_stand(_pid: int, _idx: int) -> void:
	st.stood += 1
	_sync_t = 1.0


func _sync(dt: float) -> void:
	_sync_t += dt
	if _sync_t < 0.2:
		return
	_sync_t = 0.0
	var now := {}
	for pid in casino.seats:
		if str(casino.seats[pid].tid) == id:
			now[pid] = int(casino.seats[pid].idx)
	if now != _sent:
		_sent = now
		bcast("_c_sit", [now])


func on_join(pid: int) -> void:
	to_peer(pid, "_c_sit", [_sent])


@rpc("authority", "call_remote", "reliable")
func _c_sit(now: Dictionary) -> void:
	sitters = now


@rpc("authority", "call_remote", "reliable")
func _c_juke(_by: int) -> void:
	var me = game.players_by_peer.get(Net.my_id() if multiplayer.has_multiplayer_peer() else 1)
	if me == null or not is_instance_valid(me) or not L.inside(me.global_position):
		return
	songs_heard += 1
	AudioS.skip_track()


# ------------------------------------------------------------------ client

## Everyone seated in a lounge seat plays the sit pose (player.gd's anim_override, on this peer's copy).
func _process(_dt: float) -> void:
	if Net.dedicated or game == null:
		return
	for pid in _posed.keys():
		var p = game.players_by_peer.get(pid)
		if not sitters.has(pid) or p == null or not is_instance_valid(p):
			if p != null and is_instance_valid(p) and str(p.get_meta("anim_override", "")) == "sit":
				p.remove_meta("anim_override")
			_posed.erase(pid)
	for pid in sitters:
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p) and not p.has_meta("anim_override"):
			p.set_meta("anim_override", "sit")
			_posed[pid] = true


## Seated: the key chips (a drink in your hands still sips). (In a machine from your seat, the machine's own key
## chips show: "{jump} leave" gets you out of it, the next {jump} stands you up.)
func seat_prompt(_p) -> String:
	if not btn.at.is_empty():
		return "-"
	match int(casino.me.get("mug", 0)):
		1:
			return "{use} sip   {jump} stand up"
		2:
			return "{use} scratch   {jump} stand up"
	return "{jump} stand up"
