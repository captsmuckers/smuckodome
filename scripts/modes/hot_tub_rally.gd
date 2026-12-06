extends "res://scripts/modes/mode.gd"
## HOT TUB RALLY: the RED tub vs the BLUE tub, side by side down a suburban hill.
## First tub over the finish line wins the run. Best of 3 runs; the driver changes every run.
## Three courses rotate between matches (scripts/modes/hot_tub_tracks.gd; --track=hill|creek|golf to pick one):
##   MAPLE HILL DRIVE (the winding street), STORM DRAIN RUN (a concrete creek: hairpins, a spillway jump,
##   a RAMP/PIPE split) and THE BACK NINE (a wide steep fairway: sand traps, the pond, golf carts).
## One job per seat:
##   DRIVER (one per tub): drives like a car ({drive}), Jump = boost, Slap = RAM (a lunge: shove the other tub).
##   CREW (everyone else): Grab (left click / RT) = PADDLE on the STROKE beat (a bar on screen). On the beat is a
##     real surge, bigger with every crewmate on the same beat. Off the beat is a feeble splash.
##     Slap shoves the nearest crewmate overboard.
## Overboard (shoved, crashed, fell off)? You climb back into your own tub by yourself after 2 s.
## Only one team has people (or the teams are uneven)? The Hendersons, a CPU family, fill the seats.
## Moving hazards: cars backing across the road, giant sprinklers, rolling bins (and per course: tyre swings,
## storm pipes gushing, golf carts, driving-range balls).

const Tracks = preload("res://scripts/modes/hot_tub_tracks.gd")
const ModelHull = preload("res://scripts/model_hull.gd")
const RUNS := 3
const WINS_NEEDED := 2
const RUN_MAX := 70.0      # nobody at the bottom by then: the tub further down wins the run
const END_GAP := 6.0       # after the winner crosses, the other tub gets this long to finish
const LANE := 2.8          # start positions: RED left, BLUE right
const REBOARD := 2.0       # seconds overboard before you climb back in
const BEAT := 1.0          # seconds per STROKE
const EARLY := 0.15        # a stroke this early still counts...
const LATE := 0.25         # ...and this late (network lag)
const STROKE := 1.1        # m/s an on-beat stroke adds
const STROKE_CREW := 0.55  # ...plus this for every crewmate already on the same beat
const STROKE_TOP := 20.0   # strokes fade out toward this speed (m/s)
const TUB_ENGINE := 6.0    # the engine alone (no crew paddling) tops out here
const TUB_DAMP := 0.1      # less drag than the preset: the crew's speed carries
const PADDLE_BASE := 0.03  # vehicle.gd's own per-stroke push for our tubs: a splash, so mashing doesn't pay
const CPU_NAMES := ["Mr. Henderson", "Mrs. Henderson", "Henderson Jr.", "Grandpa Henderson", "Cousin Dale", "Aunt Pam", "Lil Henderson"]
const Audio = preload("res://scripts/audio.gd")
## Extra drag in the slow stuff (golf): sand traps, the pond, the rough
const SAND_DAMP := 1.1
const POND_DAMP := 0.8
const ROUGH_DAMP := 0.35
## Obstacles the autopilot steers round: kind -> radius (0 = the old MAPLE HILL rule: swing 3 m the other way)
const DODGE := {"car": 0.0, "pool": 0.0, "gcart": 1.6, "sand": 2.6, "pond": 3.4}

## The course (set by _set_track from hot_tub_tracks.gd; every peer builds the same one)
static var last_track := ""
var track_id := ""
var TR := {}
var WP: Array = []
var ROAD_W := 11.0         # drivable width: two tubs side by side, plus hazards
var ROUGH := 0.0           # golf: slow rough strip beyond the fairway, each side
var OBSTACLES: Array = []  # [segment, t along it, lateral offset, kind]
## Moving hazards: [segment, t, kind, (side)]
##   crosser: a car backing out across the road and back; spinner: a giant lawn sprinkler arm;
##   roller: garbage bins (tyres in the creek) rolling down the hill at you every few seconds;
##   swing: a tyre swing across the creek; gusher: a storm pipe in the bank that blasts tubs sideways;
##   golfcart: a golf cart crossing the fairway; range: driving-range balls lobbed across.
var DYNAMIC: Array = []
var CURBS: Array = []      # MAPLE HILL: which side curbs exist per segment [left, right] (gaps = shortcuts into the void)
var _lab := ""             # Net.lab without its _hill/_creek/_golf suffix

var tubs := [null, null]   # team -> vehicle
var crew := [[], []]       # team -> peer ids, in driving order
var cpu := {}              # peer -> paddle style ("beat" | "mash" | "none") for CPU riders
var state := "intro"       # intro -> count -> run -> after -> ... -> over
var state_t := 0.0
var run_n := 0             # current run (0-based)
var run_t := 0.0
var wins := [0, 0]
var fin := [-1.0, -1.0]    # finish time per tub this run (-1 = not yet)
var run_winner := -1
var runs: Array = []       # [{"w": team, "t": [t0, t1], "drv": [name0, name1], "how": ""}]
var out_t := {}            # peer -> seconds overboard
var strokes := {}          # peer -> on-beat strokes (award)
var shoves := {}           # peer -> crewmates shoved overboard
var overboard := {}        # peer -> times thrown out (shame)
var won_drivers := {}      # peer -> runs won as driver
var movers: Array = []     # [kinematic node, kind, base Transform3D, right Vector3, phase]
var _clock := 0.0
var _hz_t := 0.0
var _stuck := [0.0, 0.0]
var _stuck_p := [0.0, 0.0]
var _beat_k := {}          # peer -> beat index of their last on-beat stroke
var _beat_crew := [{}, {}] # team -> {beat index: crew on it}
var _auto_wp := [1, 1]     # autopilot waypoint per tub
var _me_t := 0.0
var _cpu_n := 0
var _cpu_tried := {}     # CPU peer -> beat index it last decided on
var _course_len := 0.0
var _slow: Array = []     # [centre, radius, extra damp, kind]: sand traps and the pond


func _init() -> void:
	cam_dist = 9.0
	cam_pitch = -16.0
	title = "HOT TUB RALLY"
	blurb = "RED tub vs BLUE tub: first to the bottom wins the run. Best of 3.\nDriver drives. Crew: {grab} to PADDLE on the beat."
	kill_y = -25.0
	time_left = 330.0
	cam_offset = Vector3(0, 12, 11)
	_lab = Net.lab
	for id in Tracks.IDS:
		if _lab.ends_with("_" + id):
			_lab = _lab.trim_suffix("_" + id)


func _seg_frame(i: int) -> Dictionary:
	var a: Vector3 = WP[i]
	var b: Vector3 = WP[i + 1]
	var f := Vector3(b.x - a.x, 0, b.z - a.z)
	var horiz := f.length()
	f /= horiz
	return {"a": a, "b": b, "f": f, "right": Vector3(-f.z, 0, f.x), "len": horiz}


## How much to shorten segment i's curb on side sgn at the end it shares with segment j.
## (Curb side sgn sits at bx.x * sgn, and bx.x is the left of travel, so sgn +1 = left.)
func _inside_trim(i: int, j: int, sgn: float) -> float:
	if j < 0 or j >= WP.size() - 1:
		return 0.0
	var fi: Vector3 = _seg_frame(i).f
	var fj: Vector3 = _seg_frame(j).f
	var a := fi.signed_angle_to(fj, Vector3.UP) if j > i else fj.signed_angle_to(fi, Vector3.UP)
	# a > 0: the road turns left (CCW) at that corner, so the left side (sgn +1) is the inside
	if absf(a) < 0.05 or signf(a) != sgn:
		return 0.0
	return ROAD_W * 0.5 * tan(absf(a) * 0.5) + 0.6


func road_point(i: int, t: float, lat: float) -> Vector3:
	var fr := _seg_frame(i)
	return (fr.a as Vector3).lerp(fr.b, t) + (fr.right as Vector3) * lat


## A spot on the road a distance s along the course, lat metres to the right, facing downhill.
func road_xf(s: float, lat: float) -> Transform3D:
	var acc := 0.0
	for i in WP.size() - 1:
		var fr := _seg_frame(i)
		if s <= acc + fr.len or i == WP.size() - 2:
			var p := road_point(i, clampf((s - acc) / fr.len, 0.0, 1.0), lat)
			var f: Vector3 = fr.f
			return Transform3D(Basis(Vector3.UP, atan2(-f.x, -f.z)), p)
		acc += fr.len
	return Transform3D(Basis(), WP[0])


## Metres along the course (0 at the start, _course_len at the finish).
func progress(pos: Vector3) -> float:
	var best_d := 1e9
	var best_s := 0.0
	var acc := 0.0
	for i in WP.size() - 1:
		var fr := _seg_frame(i)
		var a: Vector3 = fr.a
		var rel := Vector3(pos.x - a.x, 0, pos.z - a.z)
		var t := clampf(rel.dot(fr.f) / fr.len, 0.0, 1.0)
		var p := road_point(i, t, 0.0)
		var d := Vector2(pos.x - p.x, pos.z - p.z).length()
		if d < best_d:
			best_d = d
			best_s = acc + t * fr.len
		acc += fr.len
	return best_s


# ------------------------------------------------------------------ the course (server picks, every peer builds)

func _pick_track() -> String:
	for a in OS.get_cmdline_user_args():
		var s := str(a)
		if s.begins_with("--track=") and Tracks.has(s.substr(8)):
			return s.substr(8)
	for id in Tracks.IDS:
		if Net.lab.ends_with("_" + id):
			return id
	if Net.lab.begins_with("tub") and _lab != "tub_rotate":
		return "hill"   # the original labs stay on the original course
	return Tracks.next_after(last_track)


func build_static() -> void:
	if not game.is_server:
		return   # clients build when the server tells them which course (_c_track)
	var t: String = game.replay_level if Tracks.has(game.replay_level) else _pick_track()   # (after a practice round: the same course)
	last_track = t
	_set_track(t)
	for pid in Net.players.keys():
		if pid != 1:
			rpc_id(pid, "_c_track", t)


func level_key() -> String:
	return track_id


## The pre-game fly-over: down the course, start to finish (scripts/flyover.gd).
func flyover_path() -> Array:
	return WP.duplicate()


@rpc("authority", "call_remote", "reliable")
func _c_track(t: String) -> void:
	if track_id == "" and Tracks.has(t):
		_set_track(t)


func _set_track(t: String) -> void:
	track_id = t
	TR = Tracks.get_track(t)
	WP = TR.wp
	ROAD_W = TR.w
	ROUGH = TR.get("rough", 0.0)
	OBSTACLES = TR.obstacles
	DYNAMIC = TR.dynamic
	CURBS = TR.get("curbs", [])
	_course_len = 0.0
	for i in WP.size() - 1:
		_course_len += _seg_frame(i).len
	_build_course()
	wall_in_level()   # hard walls round the whole course (playtest: nobody leaves the map)


## Full width of the surface (the fairway plus the rough on the golf course).
func full_w() -> float:
	return ROAD_W + ROUGH * 2.0


## The autopilot / reset lane for team t on segment seg (wider apart round the STORM DRAIN island).
func lane_of(t: int, seg: int) -> float:
	var l: float = TR.get("lane", 2.0)
	var sp: Array = TR.get("split", [])
	if not sp.is_empty() and seg == int(sp[0]):
		l = (ROAD_W * 0.5 + float(sp[3]) * 0.5) * 0.5 + 0.1
	return -l if t == 0 else l


## Yaw (degrees) that turns local -Z downhill along segment i (cars, ramps, signs).
func _seg_yaw(i: int) -> float:
	var f: Vector3 = _seg_frame(i).f
	return rad_to_deg(atan2(-f.x, -f.z))


## Yaw of the road slab itself (Build.ramp rises toward local -Z, so that faces uphill).
func _road_yaw(i: int) -> float:
	return _seg_yaw(i) + 180.0


## The basis of segment i's road slab: x = left of travel, y = the road's up, z = downhill along the slope.
func seg_basis(i: int) -> Basis:
	var fr := _seg_frame(i)
	var a: Vector3 = fr.a
	var b: Vector3 = fr.b
	var ang := rad_to_deg(atan2(a.y - b.y, fr.len))
	return Basis.from_euler(Vector3(deg_to_rad(ang), deg_to_rad(_road_yaw(i)), 0))


func _build_course() -> void:
	var surf: Color = TR.road
	var edge: String = TR.edge
	var fw := full_w()
	for i in WP.size() - 1:
		var fr := _seg_frame(i)
		var a: Vector3 = fr.a
		var b: Vector3 = fr.b
		var yaw := _road_yaw(i)
		var mid := (a + b) * 0.5 + Vector3.DOWN * 0.1
		Build.ramp(self, fw, fr.len, a.y - b.y, mid, yaw, surf)
		var ang := rad_to_deg(atan2(a.y - b.y, fr.len))
		var bx := seg_basis(i)
		var slope := sqrt(fr.len * fr.len + (a.y - b.y) * (a.y - b.y))
		if edge == "curb":
			# centre line
			Build.box(self, Vector3(0.15, 0.02, slope * 0.9), mid + bx.y * 0.11, Color(0.95, 0.85, 0.2), Vector3(ang, yaw, 0), false)
			for side in 2:
				if CURBS[i][side] == 0:
					continue
				# On the inside of a corner the curb would poke into the road before/after it: trim it there.
				var sgn := -1.0 if side == 0 else 1.0
				var trim := [_inside_trim(i, i - 1, sgn), _inside_trim(i, i + 1, sgn)]
				var length: float = slope - trim[0] - trim[1]
				var shift: float = (trim[0] - trim[1]) * 0.5   # bx.z points downhill
				var off := bx.x * (ROAD_W * 0.5) * sgn + bx.y * 0.3 + bx.z * shift
				Build.box(self, Vector3(0.4, 0.5, length), mid + off, Color(0.85, 0.85, 0.8), Vector3(ang, yaw, 0))
		# lawns and houses either side, far below the road so falling off hurts
		var out := fw * 0.5 + (8.5 if edge == "curb" else 10.0)
		for side in [-1.0, 1.0]:
			var hp: Vector3 = (a + b) * 0.5 + (fr.right as Vector3) * side * out
			if edge != "curb" and _near_road(hp, fw * 0.5 + 6.0):
				continue   # (the hairpins fold the course back on itself: no houses on the road)
			if edge == "rough" and (i + int(side + 1)) % 2 == 0:
				continue   # the fairway is mostly trees
			# (the model's own triangles, on every peer: the old 5 x 4 x 6 box stuck out up to 2 m past the walls and
			# roof, and convex pieces still bridged dormers and porches by up to a metre; these are only landed on)
			var hn: String = "suburban/" + Build.HOUSES[(i * 3 + int(side + 1)) % Build.HOUSES.size()]
			var hpos := Vector3(hp.x, hp.y - 6.0, hp.z)
			var hyaw: float = yaw + (90.0 if side > 0 else -90.0)
			if ModelHull.solid(self, hn, hpos, Vector3(7, 0, 0), hyaw, false, {"kind": "trimesh"}) != null:
				Build.model(self, hn, hpos, Vector3(7, 0, 0), hyaw)
			else:
				Build.box(self, Vector3(5, 4, 6), Vector3(hp.x, hp.y - 4.0, hp.z), [WALL, Color(0.8, 0.85, 0.95), Color(0.95, 0.85, 0.75)][i % 3], Vector3(0, yaw, 0))
	for i in range(1, WP.size() - 1):
		if _seg_frame(i - 1).f.angle_to(_seg_frame(i).f) > 0.1:   # (a straight run on, like the top of a spillway, needs no joint)
			Build.cyl(self, fw * 0.5, 0.2, WP[i] + Vector3.DOWN * 0.1, surf)
	Tracks.build_scene(self, track_id)
	# Start pad: a RED lane and a BLUE lane, and the course name on a gantry over the start line
	var pad_w := maxf(14.0, fw + 2.0)
	Build.box(self, Vector3(pad_w, 0.4, 10), WP[0] + Vector3(0, -0.2, 4.0), surf)
	for t in 2:
		var x := -LANE if t == 0 else LANE
		Build.box(self, Vector3(3.2, 0.03, 4.0), WP[0] + Vector3(x, 0.02, 1.5), TEAM_COLORS[t].darkened(0.2), Vector3.ZERO, false)
		Build.paint(self, TEAM_NAMES[t], WP[0] + Vector3(x, 0.03, 2.6), 100, TEAM_COLORS[t].lightened(0.45))
	_gantry(WP[0] + Vector3(0, 0, 0.3), TR.name, Color(0.2, 0.45, 0.85), pad_w - 1.0, false)
	var fin_p: Vector3 = WP[WP.size() - 1]
	var fin_w := maxf(18.0, fw + 3.0)
	Build.box(self, Vector3(fin_w, 0.4, 16), fin_p + Vector3(0, -0.2, -4), Color(0.4, 0.4, 0.42))
	Build.box(self, Vector3(fin_w, 0.05, 1.0), fin_p + Vector3(0, 0.03, 0), WHITE, Vector3.ZERO, false)
	_gantry(fin_p, "FINISH", Color(1, 0.45, 0.75), fin_w - 1.0, true)
	# The valley floor
	var lo := Vector2(1e9, 1e9)
	var hi := Vector2(-1e9, -1e9)
	for w in WP:
		lo = Vector2(minf(lo.x, w.x), minf(lo.y, w.z))
		hi = Vector2(maxf(hi.x, w.x), maxf(hi.y, w.z))
	Build.box(self, Vector3(hi.x - lo.x + 170.0, 0.2, hi.y - lo.y + 70.0), Vector3((lo.x + hi.x) * 0.5, -12, (lo.y + hi.y) * 0.5), TR.get("floor", GRASS), Vector3.ZERO, false)
	# Static obstacles
	for o in OBSTACLES:
		var pos := road_point(o[0], o[1], o[2])
		var yaw := _seg_yaw(o[0])
		match o[3]:
			"car":
				# (the car's own shape: the two boxes stood up to 0.5-1 m clear of the hood, boot and roof)
				var cn: String = "car/" + ["taxi", "suv", "van"][int(o[0]) % 3]
				if ModelHull.solid(self, cn, pos, Vector3(1.8, 1.8, 4.0), yaw, true, {"slice": 0.6, "band": 0.35}) == null:
					Build.collider(self, Vector3(1.8, 1.2, 4.0), pos + Vector3.UP * 0.6, yaw)
					Build.collider(self, Vector3(1.6, 0.6, 2.0), pos + Vector3.UP * 1.5, yaw)
				Build.model(self, cn, pos, Vector3(1.8, 1.8, 4.0), yaw, true)
			"ramp":
				Build.box(self, Vector3(4.0, 0.2, 3.0), pos + Vector3.UP * 0.35, Color(0.7, 0.45, 0.2), Vector3(14, yaw, 0))
			"pool":
				Build.cyl(self, 1.6, 0.3, pos + Vector3.UP * 0.15, Color(0.3, 0.7, 1.0))
			_:
				Tracks.build_obstacle(self, o, pos, yaw)


## A banner strung between two posts across the road (text on both faces): the start and the FINISH.
## The FINISH banner spans the posts; the start one (the course name) is only as wide as its name and sits higher,
## so the camera behind the tubs still sees the road ahead.
func _gantry(p: Vector3, text: String, c: Color, span: float, solid: bool) -> void:
	var h := 3.4 if solid else 4.8
	var fs := 110 if solid else 80
	var pw := span if solid else minf(span - 1.0, Build.text_size(text, fs, 0.008).x + 1.0)
	Build.box(self, Vector3(pw, 1.1 if solid else 0.9, 0.08), p + Vector3(0, h, 0), c, Vector3.ZERO, false)
	for back in [false, true]:
		var fl := Build.label(self, text, p + Vector3(0, h, -0.05 if back else 0.05), fs, Color(1, 1, 1), false)
		fl.pixel_size = 0.008
		fl.outline_size = 0
		fl.shaded = true
		fl.double_sided = false
		fl.rotation_degrees.y = 180.0 if back else 0.0
	Build.box(self, Vector3(0.3, h + 0.6, 0.3), p + Vector3(-span * 0.5, (h + 0.6) * 0.5, 0), WHITE)
	Build.box(self, Vector3(0.3, h + 0.6, 0.3), p + Vector3(span * 0.5, (h + 0.6) * 0.5, 0), WHITE)
	Build.box(self, Vector3(span + 1.0, 0.6 if solid else 0.25, 0.3), p + Vector3(0, h + 0.6, 0), c.lightened(0.1), Vector3.ZERO, solid)


## Is p (horizontally) within d of any stretch of road?
func _near_road(p: Vector3, d: float) -> bool:
	for i in WP.size() - 1:
		var fr := _seg_frame(i)
		var a: Vector3 = fr.a
		var rel := Vector3(p.x - a.x, 0, p.z - a.z)
		var t := clampf(rel.dot(fr.f) / fr.len, 0.0, 1.0)
		var q := road_point(i, t, 0.0)
		if Vector2(p.x - q.x, p.z - q.z).length() < d:
			return true
	return false


## Signed metres from the centre line (+ = right of travel) on the nearest stretch of road.
func lateral_of(pos: Vector3) -> float:
	var bd := 1e9
	var lat := 0.0
	for i in WP.size() - 1:
		var fr := _seg_frame(i)
		var a: Vector3 = fr.a
		var rel := Vector3(pos.x - a.x, 0, pos.z - a.z)
		var t := clampf(rel.dot(fr.f) / fr.len, 0.0, 1.0)
		var q := road_point(i, t, 0.0)
		var d := Vector2(pos.x - q.x, pos.z - q.z).length()
		if d < bd:
			bd = d
			lat = Vector3(pos.x - q.x, 0, pos.z - q.z).dot(fr.right)
	return lat


## Team colour on the tub so nobody wonders which one is theirs: a coloured skirt, a flag at the back
## (the front is where the driver sits, -Z), and the team name floating over it.
func _tub_deco(t: int) -> Array:
	var c: Color = TEAM_COLORS[t]
	return [
		{"size": Vector3(2.35, 0.3, 0.1), "offset": Vector3(0, 0.05, -1.15), "color": c, "nocol": true},
		{"size": Vector3(2.35, 0.3, 0.1), "offset": Vector3(0, 0.05, 1.15), "color": c, "nocol": true},
		{"size": Vector3(0.1, 0.3, 2.35), "offset": Vector3(-1.15, 0.05, 0), "color": c, "nocol": true},
		{"size": Vector3(0.1, 0.3, 2.35), "offset": Vector3(1.15, 0.05, 0), "color": c, "nocol": true},
		{"shape": "cyl", "radius": 0.04, "height": 2.2, "offset": Vector3(0.95, 1.1, 1.0), "color": WHITE, "nocol": true},
		{"size": Vector3(0.05, 0.6, 0.9), "offset": Vector3(0.95, 1.9, 1.45), "color": c, "nocol": true},
		# headlights: the front at a glance
		{"shape": "sphere", "radius": 0.14, "offset": Vector3(-0.6, 0.25, -1.2), "color": Color(1, 1, 0.7), "nocol": true},
		{"shape": "sphere", "radius": 0.14, "offset": Vector3(0.6, 0.25, -1.2), "color": Color(1, 1, 0.7), "nocol": true},
	]


func server_start() -> void:
	if _lab != "tub_speed":
		_spawn_hazards()
	for o in ([] if _lab == "tub_speed" else OBSTACLES):
		var pos := road_point(o[0], o[1], o[2])
		match o[3]:
			"cans":
				for k in 4:
					game.spawn("prop", pos + Vector3((k % 2) * 0.8 - 0.4, 0.6, (k / 2) * 0.8), {"shape": "cyl", "radius": 0.35, "height": 0.9,
						"color": Color(0.35, 0.45, 0.35), "mass": 6.0, "fragility": 0.0})
			"boxes":
				for k in 6:
					game.spawn("prop", pos + Vector3((k % 3) * 0.6 - 0.6, 0.35 + (k / 3) * 0.55, 0), {"size": Vector3(0.5, 0.5, 0.5),
						"color": Color(0.72, 0.56, 0.36), "mass": 4.0, "fragility": 0.0})
			"tires":
				# a stack of old tyres somebody dumped in the creek
				for k in 4:
					game.spawn("prop", pos + Vector3((k % 2) * 1.1 - 0.55, 0.25 + (k / 2) * 0.45, 0), {"shape": "cyl", "radius": 0.45, "height": 0.35,
						"color": Color(0.12, 0.12, 0.13), "mass": 7.0, "fragility": 0.0, "name": "", "model": "car/debris-tire"})
			"trolley":
				# a runaway shopping cart
				game.spawn("prop", pos + Vector3.UP * 0.6, {"parts": [
					{"size": Vector3(0.8, 0.7, 1.1), "offset": Vector3(0, 0.15, 0), "color": Color(0.75, 0.78, 0.8)},
					{"size": Vector3(0.7, 0.08, 0.08), "offset": Vector3(0, 0.6, 0.6), "color": Color(0.85, 0.2, 0.2), "nocol": true},
					{"shape": "sphere", "radius": 0.1, "offset": Vector3(-0.3, -0.35, -0.45), "color": Color(0.1, 0.1, 0.1), "nocol": true},
					{"shape": "sphere", "radius": 0.1, "offset": Vector3(0.3, -0.35, -0.45), "color": Color(0.1, 0.1, 0.1), "nocol": true},
					{"shape": "sphere", "radius": 0.1, "offset": Vector3(-0.3, -0.35, 0.45), "color": Color(0.1, 0.1, 0.1), "nocol": true},
					{"shape": "sphere", "radius": 0.1, "offset": Vector3(0.3, -0.35, 0.45), "color": Color(0.1, 0.1, 0.1), "nocol": true},
				], "mass": 14.0, "fragility": 0.0, "name": ""})
			"ducks":
				# a flotilla of rubber ducks
				for k in 5:
					game.spawn("prop", pos + Vector3((k % 3) * 0.9 - 0.9, 0.4, (k / 3) * 0.9), {"parts": [
						{"shape": "sphere", "radius": 0.32, "color": Color(1.0, 0.85, 0.15)},
						{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 0.32, -0.18), "color": Color(1.0, 0.85, 0.15), "nocol": true},
						{"size": Vector3(0.14, 0.06, 0.16), "offset": Vector3(0, 0.3, -0.42), "color": Color(1.0, 0.5, 0.1), "nocol": true},
					], "mass": 1.5, "fragility": 0.0, "name": ""})
			"balls":
				# a spilled bucket of range balls
				for k in 10:
					game.spawn("prop", pos + Vector3((k % 4) * 0.5 - 0.75, 0.3 + (k / 8) * 0.4, (k / 4 % 2) * 0.5), {"shape": "sphere", "radius": 0.2,
						"color": Color(0.97, 0.97, 0.95), "mass": 0.6, "fragility": 0.0, "name": ""})
	# Slow ground: sand traps, the pond (the rough is by distance from the centre line)
	for o in OBSTACLES:
		if o[3] in ["sand", "pond"]:
			_slow.append([road_point(o[0], o[1], o[2]), Tracks.ZONE_R[o[3]], SAND_DAMP if o[3] == "sand" else POND_DAMP, o[3]])
	for t in 2:
		var v = game.spawn("vehicle", _start_xf(t), {"kind": "hottub", "color": TEAM_COLORS[t], "deco": _tub_deco(t),
			"tag": TEAM_NAMES[t], "tag_h": 3.0})
		v.paddle_k = PADDLE_BASE
		v.top_speed = TUB_ENGINE
		v.linear_damp = TUB_DAMP
		# Up to 12 players: two more riders squeeze onto the side rims (6 per tub).
		v.seats = v.seats + [Vector3(-1.0, 1.25, 0.0), Vector3(1.0, 1.25, 0.0)]
		v.passengers.resize(v.seats.size())
		v.freeze = true
		tubs[t] = v


func _spawn_hazards() -> void:
	for dz in DYNAMIC:
		var pos := road_point(dz[0], dz[1], float(dz[3]) if dz[2] == "spinner" and dz.size() > 3 else 0.0)
		var fr := _seg_frame(dz[0])
		var right: Vector3 = fr.right
		var fwd: Vector3 = fr.f
		var yaw := atan2(-fwd.x, -fwd.z)
		match dz[2]:
			"crosser", "golfcart":
				var parts: Array = [
					{"size": Vector3(4.0, 1.0, 1.8), "color": Color(0.85, 0.55, 0.2)},
					{"size": Vector3(2.0, 0.6, 1.6), "offset": Vector3(-0.3, 0.8, 0), "color": Color(0.6, 0.8, 0.95)},
				]
				if dz[2] == "golfcart":
					parts = Tracks.GOLF_CART_PARTS
				var k = game.spawn("kinematic", Transform3D(Basis(Vector3.UP, yaw + PI * 0.5), pos + Vector3.UP * 0.7), {"parts": parts})
				movers.append([k, "crosser", Transform3D(Basis(Vector3.UP, yaw + PI * 0.5), pos + Vector3.UP * 0.7), right, randf() * TAU])
			"spinner":
				var k2 = game.spawn("kinematic", Transform3D(Basis(), pos + Vector3.UP * 0.55), {"parts": [
					{"size": Vector3(7.0, 0.25, 0.3), "color": Color(0.95, 0.85, 0.2)},   # leaves a tub-wide gap at each curb
					{"shape": "cyl", "radius": 0.35, "height": 0.6, "offset": Vector3(0, -0.2, 0), "color": Color(0.3, 0.3, 0.32)},
				]})
				movers.append([k2, "spinner", Transform3D(Basis(), pos + Vector3.UP * 0.55), right, randf() * TAU])
			"roller":
				movers.append([null, "roller", Transform3D(Basis(Vector3.UP, yaw), pos + Vector3.UP * 1.2), fwd, randf() * 3.0])
			"swing":
				# a tyre on a rope from the neighbour's oak branch, swinging across the creek
				var pivot := pos + Vector3.UP * 4.9
				var bas := Basis(Vector3.UP, yaw)
				var k3 = game.spawn("kinematic", Transform3D(bas, pivot), {"parts": [
					{"shape": "cyl", "radius": 0.6, "height": 0.4, "offset": Vector3(0, -3.9, 0), "rot": Vector3(90, 0, 0), "color": Color(0.12, 0.12, 0.13)},
					{"size": Vector3(0.07, 3.4, 0.07), "offset": Vector3(0, -1.7, 0), "color": Color(0.8, 0.7, 0.5), "nocol": true},
				]})
				movers.append([k3, "swing", Transform3D(bas, pivot), fwd, randf() * TAU])
			"gusher":
				# a storm pipe in the bank: gurgles, then blasts the tub across the channel
				var sd := float(dz[3])
				movers.append([null, "gusher", Transform3D(Basis(Vector3.UP, yaw), pos), right * sd, randf() * 3.0])
			"range":
				# the driving range next door: balls lobbed across the fairway
				var sd2 := float(dz[3])
				movers.append([null, "range", Transform3D(Basis(Vector3.UP, yaw), pos + right * sd2 * (full_w() * 0.5 + 3.0) + Vector3.UP * 2.5), right * -sd2, randf() * 2.0])


## Moving hazards, every server tick.
func _hazard_tick(dt: float) -> void:
	_hz_t += dt
	var amp := ROAD_W * 0.5 - 1.7   # how far a crosser backs out (3.8 m on the 11 m street)
	for m in movers:
		match m[1]:
			"crosser":
				# backs out across the road and pulls back in, pausing at each end
				var s := clampf(sin(_hz_t * 0.9 + m[4]) * 1.6, -1.0, 1.0)
				m[0].global_transform = Transform3D((m[2] as Transform3D).basis, (m[2] as Transform3D).origin + (m[3] as Vector3) * s * amp)
			"spinner":
				m[0].global_transform = Transform3D(Basis(Vector3.UP, _hz_t * 1.3 + m[4]), (m[2] as Transform3D).origin)
			"swing":
				var th := sin(_hz_t * 1.25 + m[4]) * 0.95
				var xf2: Transform3D = m[2]
				m[0].global_transform = Transform3D(Basis((m[3] as Vector3), th) * xf2.basis, xf2.origin)
			"gusher":
				if state != "run":
					continue
				# a 3.4 s cycle: 0.6 s of gurgling (a small splash at the pipe), then 0.9 s of blast
				var ph := fmod(_hz_t + m[4], 3.4)
				var xf3: Transform3D = m[2]
				var dir: Vector3 = -(m[3] as Vector3)   # m[3] points at the pipe's bank
				var pipe: Vector3 = xf3.origin - dir * (ROAD_W * 0.5 - 0.3) + Vector3.UP * 0.6
				if ph < 0.6:
					if fmod(ph, 0.3) < dt:
						game.fx("splash", pipe, 0.4)
				elif ph < 1.5:
					if fmod(ph, 0.15) < dt:
						game.fx("splash", pipe + dir * randf_range(0.5, ROAD_W * 0.7), 0.9)
					var fwd: Vector3 = xf3.basis * Vector3.FORWARD
					for v in tubs:
						if v == null:
							continue
						var rel: Vector3 = v.global_position - xf3.origin
						if absf(rel.dot(fwd)) < 3.2 and absf(rel.y) < 3.0 and absf(rel.dot(dir)) < ROAD_W * 0.6:
							v.apply_central_impulse(dir * 7.0 * dt * v.mass)
							lab_m["gushed"] = lab_m.get("gushed", 0) + 1
			"roller", "range":
				if state != "run":
					continue
				m[4] -= dt
				if m[4] <= 0.0:
					var xf: Transform3D = m[2]
					if m[1] == "range":
						m[4] = randf_range(1.6, 3.0)
						var across: Vector3 = m[3]
						var along: Vector3 = xf.basis * Vector3.FORWARD
						game.spawn("prop", xf.origin + along * randf_range(-4.0, 4.0), {"shape": "sphere", "radius": 0.35,
							"color": Color(0.97, 0.97, 0.95), "mass": 4.0, "fragility": 0.0, "life": 7.0, "name": "",
							"vel": across * randf_range(7.0, 11.0) + Vector3.UP * randf_range(4.0, 6.0)})
						continue
					m[4] = randf_range(3.5, 6.0)
					var lat: Vector3 = Vector3(-(m[3] as Vector3).z, 0, (m[3] as Vector3).x) * randf_range(-3.5, 3.5)
					if track_id == "creek":
						game.spawn("prop", xf.origin + lat, {"shape": "cyl", "radius": 0.5, "height": 0.4, "rot": Vector3(0, 0, 90),
							"color": Color(0.12, 0.12, 0.13), "mass": 15.0, "fragility": 0.0, "life": 12.0, "name": "",
							"model": "car/debris-tire", "vel": (m[3] as Vector3) * 6.0})
					else:
						game.spawn("prop", xf.origin + lat, {"shape": "cyl", "radius": 0.42, "height": 0.95, "rot": Vector3(0, 0, 90),
							"color": Color(0.3, 0.42, 0.32), "mass": 25.0, "fragility": 0.0, "life": 12.0, "name": "",
							"model": "furniture/trashcan", "vel": (m[3] as Vector3) * 6.0})


# ------------------------------------------------------------------ crews

## Balance teams by humans only (the Hendersons make up the numbers).
func team_of(pid: int) -> int:
	if not teams.has(pid):
		var n := [0, 0]
		for k in teams:
			if not cpu.has(k):
				n[teams[k]] += 1
		teams[pid] = 0 if n[0] <= n[1] else 1
	return teams[pid]


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	return WP[0] + Vector3((-LANE if t == 0 else LANE) + (idx % 2) * 1.2 - 0.6, 1.3, 5.5 + (idx / 2) * 1.2)


func _start_xf(t: int) -> Transform3D:
	return Transform3D(Basis(), WP[0] + Vector3(-LANE if t == 0 else LANE, 0.9, 1.5))


func on_player_spawned(p) -> void:
	if p.peer_id != 1 and Net.players.has(p.peer_id):
		rpc_id(p.peer_id, "_c_track", track_id)   # late joiners
	var t := team_of(p.peer_id)
	if not crew[t].has(p.peer_id):
		crew[t].append(p.peer_id)
		_drop_cpu(t)
	out_t[p.peer_id] = 0.0
	if state == "count":
		_board(p, t, false)
	elif state == "run":
		out_t[p.peer_id] = REBOARD   # hop straight in


func _crew_players(t: int) -> Array:
	var out: Array = []
	for pid in crew[t]:
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			out.append(p)
	return out


func _humans(t: int) -> int:
	var n := 0
	for p in _crew_players(t):
		if not cpu.has(p.peer_id):
			n += 1
	return n


func is_cpu(pid: int) -> bool:
	return cpu.has(pid)


## The Hendersons fill a crew so both tubs have the same headcount (at least a driver each).
func _fill_cpus() -> void:
	if not preload("res://scripts/bots.gd").on():
		return   # BOTS OFF (the yard's BOTS box, scripts/bots.gd)
	var want := maxi(1, maxi(_crew_players(0).size(), _crew_players(1).size()))
	for t in 2:
		while _crew_players(t).size() < want:
			_add_cpu(t, "beat")


func _add_cpu(t: int, style: String):
	var pid := 900 + _cpu_n
	var nm: String = CPU_NAMES[_cpu_n % CPU_NAMES.size()]
	_cpu_n += 1
	teams[pid] = t
	cpu[pid] = style
	var p = game.spawn("player", spawn_point(pid, crew[t].size()), {"peer": pid, "name": nm, "color": Color.from_hsv(randf(), 0.5, 0.85),
		"team": t, "hat": TEAM_COLORS[t]})
	crew[t].append(pid)
	out_t[pid] = 0.0
	return p


## A human joined team t: one of the Hendersons on that crew goes home (a paddler before the driver).
func _drop_cpu(t: int) -> void:
	var pick := -1
	for pid in crew[t]:
		if cpu.has(pid) and (pick < 0 or pid != driver_pid(t)):
			pick = pid
	if pick < 0:
		return
	var q = game.players_by_peer.get(pick)
	crew[t].erase(pick)
	cpu.erase(pick)
	teams.erase(pick)
	if q != null and is_instance_valid(q):
		if q.vehicle != null and is_instance_valid(q.vehicle):
			q.vehicle.remove(q, false)
		game.despawn(q.eid)


func driver_pid(t: int) -> int:
	var c: Array = []
	for pid in crew[t]:
		if game.players_by_peer.has(pid) and is_instance_valid(game.players_by_peer[pid]):
			c.append(pid)
	if c.is_empty():
		return -1
	# humans take the wheel first; a CPU drives only if the crew has nobody else
	var humans: Array = c.filter(func(pid): return not cpu.has(pid) or _lab == "tub_show")
	var pool: Array = humans if not humans.is_empty() else c
	return pool[run_n % pool.size()]


## Seat a rider in their own tub: the designated driver at the wheel, everyone else on a crew seat.
func _board(p, t: int, fx := true) -> bool:
	var v = tubs[t]
	if v == null or not is_instance_valid(v):
		return false
	if p.vehicle == v:
		return true
	if p.vehicle != null and is_instance_valid(p.vehicle):
		p.vehicle.remove(p, false)
	var as_driver: bool = p.peer_id == driver_pid(t)
	if as_driver and v.driver != null and is_instance_valid(v.driver):
		var q = v.driver
		v.remove(q, false)
		_seat_crew(v, q)
	p.global_transform = Transform3D(Basis(), v.global_position + Vector3.UP * 1.5)
	var ok: bool = v.enter(p) if as_driver else _seat_crew(v, p)
	if ok and fx:
		game.fx("splash", v.global_position + Vector3.UP * 0.8, 0.7)
	return ok


func _seat_crew(v, p) -> bool:
	var had: bool = v.data.has("no_drive")
	v.data["no_drive"] = true
	var ok: bool = v.enter(p)
	if not had:
		v.data.erase("no_drive")
	return ok


## Everyone back up the hill, crews aboard, tubs frozen for the countdown.
func _start_run() -> void:
	state = "count"
	state_t = 3.5
	run_t = 0.0
	fin = [-1.0, -1.0]
	run_winner = -1
	_beat_crew = [{}, {}]
	_auto_wp = [1, 1]
	_stuck = [0.0, 0.0]
	_stuck_p = [0.0, 0.0]
	for t in 2:
		var v = tubs[t]
		v.eject_all(false)
		reset_prop(v, Vector3.ZERO)
		v.global_transform = _start_xf(t)
		v.freeze = true
		var d := driver_pid(t)
		var order: Array = _crew_players(t)
		order.sort_custom(func(a, b): return a.peer_id == d and b.peer_id != d)
		for p in order:
			out_t[p.peer_id] = 0.0
			_board(p, t, false)
	var names: Array = []
	for t in 2:
		names.append("%s: %s drives" % [TEAM_NAMES[t], pname_of_any(driver_pid(t))])
	if run_n == 0:
		game.announce("%s: %s" % [TR.name, TR.blurb])
	game.announce("RUN %d of %d. %s" % [run_n + 1, RUNS, "   ".join(PackedStringArray(names))], true)


func pname_of_any(pid: int) -> String:
	var p = game.players_by_peer.get(pid)
	return p.pname if p != null and is_instance_valid(p) else "nobody"


## Riders in the wrong seat get fixed: stowaways in the other tub are thrown out, and the wheel always
## belongs to this run's driver.
func _fix_seats(t: int) -> void:
	var v = tubs[t]
	for q in v.crew():
		if teams.get(q.peer_id, -1) != t:
			v.remove(q, true)
			game.announce("No stowaways! %s got tossed out of the %s tub" % [q.pname, TEAM_NAMES[t]])
	var d := driver_pid(t)
	if v.driver != null and is_instance_valid(v.driver) and v.driver.peer_id != d:
		var q = v.driver
		v.remove(q, false)
		var dp = game.players_by_peer.get(d)
		if dp != null and is_instance_valid(dp) and dp.vehicle == v:
			v.remove(dp, false)
			v.enter(dp)
		_seat_crew(v, q)


## Overboard riders climb back into their own tub after REBOARD seconds.
func _reboard_tick(dt: float) -> void:
	for t in 2:
		_fix_seats(t)
		for p in _crew_players(t):
			var pid: int = p.peer_id
			if p.vehicle == tubs[t]:
				out_t[pid] = 0.0
				continue
			if out_t.get(pid, 0.0) == 0.0 and state == "run" and not cpu.has(pid):
				overboard[pid] = overboard.get(pid, 0) + 1
			out_t[pid] = out_t.get(pid, 0.0) + dt
			if out_t[pid] >= REBOARD:
				if _board(p, t):
					out_t[pid] = 0.0


# ------------------------------------------------------------------ stroke beat

func beat_phase() -> float:
	return fmod(_clock, BEAT)


func on_paddle(p, v, _synced: int) -> void:
	var t: int = tubs.find(v)
	if t < 0 or state != "run":
		return
	# Every stroke belongs to the nearest beat, and the first one decides it: early mashing wastes the beat.
	var k := roundi(_clock / BEAT)
	if _beat_k.get(p.peer_id, -1) == k:
		return
	_beat_k[p.peer_id] = k
	var off := _clock - k * BEAT
	if off < -EARLY or off > LATE:
		lab_m["off_beat"] = lab_m.get("off_beat", 0) + 1
		return
	var n: int = _beat_crew[t].get(k, 0)
	_beat_crew[t][k] = n + 1
	var fwd: Vector3 = -v.global_basis.z
	fwd.y = 0.0
	var fade := clampf(1.0 - v.linear_velocity.length() / STROKE_TOP, 0.15, 1.0)   # a flying tub can't go much faster
	v.apply_central_impulse(fwd.normalized() * (STROKE + STROKE_CREW * n) * fade * v.mass)
	game.fx("splash", v.global_transform * v.seat_of(p) + Vector3.DOWN * 0.2, 0.5 + n * 0.25)
	if not cpu.has(p.peer_id):
		strokes[p.peer_id] = strokes.get(p.peer_id, 0) + 1
	lab_m["on_beat"] = lab_m.get("on_beat", 0) + 1


## CPU crew paddle: "beat" strokes on the beat (mostly), "mash" every 0.36 s whatever the beat.
func _cpu_paddle(dt: float) -> void:
	if state != "run":
		return
	var since := beat_phase()
	for t in 2:
		var v = tubs[t]
		for q in v.passengers:
			if q == null or not is_instance_valid(q) or not cpu.has(q.peer_id):
				continue
			match cpu[q.peer_id]:
				"beat":
					var k := roundi(_clock / BEAT)
					if since > 0.02 and since < 0.12 and _cpu_tried.get(q.peer_id, -1) != k:
						_cpu_tried[q.peer_id] = k
						if randf() < 0.85:
							v.paddle(q)
				"mash":
					v.paddle(q)


# ------------------------------------------------------------------ driving (CPU + lab autopilot)

## Steer down the course: aim at the next waypoint, dodge parked cars / the pool, stay in our lane.
func _auto_drive(t: int, pid: int, skill := 1.0) -> void:
	var v = tubs[t]
	if v == null or v.driver == null or not is_instance_valid(v.driver) or v.driver.peer_id != pid:
		game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
		return
	var wi: int = _auto_wp[t]
	var lane := lane_of(t, clampi(wi - 1, 0, WP.size() - 2))   # keep to our side of the road
	var tgt: Vector3 = road_point(clampi(wi - 1, 0, WP.size() - 2), 1.0, lane)
	var to := Vector2(tgt.x - v.global_position.x, tgt.z - v.global_position.z)
	# (round a hairpin before turning for the next waypoint, rather than cutting across its inside)
	var near := 10.0
	if wi >= 1 and wi < WP.size() - 1 and _seg_frame(wi - 1).f.angle_to(_seg_frame(wi).f) > deg_to_rad(80.0):
		near = 6.0
	if to.length() < near and wi < WP.size() - 1:
		_auto_wp[t] = wi + 1
	var seg := clampi(_auto_wp[t] - 1, 0, WP.size() - 2)
	for o in OBSTACLES:
		if o[0] != seg or not DODGE.has(o[3]):
			continue
		var op := road_point(o[0], o[1], o[2])
		var ahead := Vector2(op.x - v.global_position.x, op.z - v.global_position.z)
		var fr := _seg_frame(seg)
		var along := ahead.dot(Vector2(fr.f.x, fr.f.z))
		var r: float = DODGE[o[3]]
		if along > -2.0 - r and along < 14.0 + r:
			var lat := -3.0 * signf(o[2]) if absf(o[2]) > 0.5 else 3.0
			if r > 0.0:
				# round the far side of it, or our own side if it sits in the middle
				lat = o[2] - signf(o[2]) * (r + 1.8) if absf(o[2]) > 0.5 else (r + 1.8) * signf(lane)
			var at: float = o[1] + 0.05
			if r > 0.0:
				# aim past its far edge, and always a good few metres ahead of us (never back uphill)
				at = maxf(o[1] + (r + 3.0) / fr.len, o[1] + (6.0 - along) / fr.len)
			var aim := road_point(seg, clampf(at, 0.0, 1.0), lat)
			to = Vector2(aim.x - v.global_position.x, aim.z - v.global_position.z)
			break
	# Car-style inputs, like a player: steer toward the aim, brake for the corner ahead if too fast.
	var fwd: Vector3 = -v.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var desired := Vector3(to.x, 0, to.y).normalized()
	var err := fwd.signed_angle_to(desired, Vector3.UP)
	var steer := clampf(err * 2.0, -1.0, 1.0)
	var spd: float = v.linear_velocity.length()
	var thr := skill
	var wn: int = _auto_wp[t]
	if wn >= 1 and wn < WP.size() - 1:
		var a: Vector3 = WP[wn - 1]
		var c: Vector3 = WP[wn]
		var e: Vector3 = WP[wn + 1]
		var turn := Vector3(c.x - a.x, 0, c.z - a.z).angle_to(Vector3(e.x - c.x, 0, e.z - c.z))
		# (the STORM DRAIN banks catch a tub that carries speed into a hairpin, like a bobsleigh)
		var vmax := lerpf(16.0, 11.0 if TR.edge == "bank" else 8.0, clampf(turn / (PI * 0.5), 0.0, 1.0))
		if Vector2(c.x - v.global_position.x, c.z - v.global_position.z).length() < 18.0 and spd > vmax:
			thr = -1.0
	if absf(err) > 0.9 and spd > (10.0 if TR.edge == "bank" else 7.0):
		thr = -1.0
	var b := 1 if thr > 0.9 and absf(err) < 0.25 and fmod(_clock + t * 1.5, 3.0) < 0.1 else 0
	# (braking flips the steering in vehicle.gd, as when reversing)
	game.inputs[pid] = {"m": Vector2(desired.x, desired.z), "r": Vector2(-steer if thr >= 0.0 else steer, -thr), "b": b}


# ------------------------------------------------------------------ the loop

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_clock += dt
	_hazard_tick(dt)
	_lab_tick(dt)
	match state:
		"intro":
			_fill_cpus()
			_start_run()
		"count":
			state_t -= dt   # (the HUD shows the big 3-2-1)
			if state_t <= 0.0:
				for t in 2:
					tubs[t].freeze = false
				state = "run"
				game.announce("GO GO GO! First tub to the bottom wins", true)
		"run":
			run_t += dt
			for t in 2:
				_tub_tick(t, dt)
			if run_winner >= 0:
				state_t -= dt
				if state_t <= 0.0 or (fin[0] >= 0.0 and fin[1] >= 0.0):
					_end_run()
			elif run_t > RUN_MAX:
				var p0 := progress(tubs[0].global_position)
				var p1 := progress(tubs[1].global_position)
				run_winner = 0 if p0 >= p1 else 1
				wins[run_winner] += 1
				_note_driver_win(run_winner)
				game.announce("TIME! %s was further down the hill: %s wins run %d" % [TEAM_NAMES[run_winner], TEAM_NAMES[run_winner], run_n + 1], true)
				_end_run()
		"after":
			state_t -= dt
			if state_t <= 0.0:
				run_n += 1
				if wins[0] >= WINS_NEEDED or wins[1] >= WINS_NEEDED or run_n >= RUNS:
					state = "over"
					state_t = 3.0
					for t in 2:
						tubs[t].eject_all(false)
				else:
					_start_run()
		"over":
			state_t -= dt
	if state in ["count", "run"]:
		_reboard_tick(dt)
	_cpu_paddle(dt)
	for t in 2:
		var d := driver_pid(t)
		if cpu.has(d) and not _lab in ["tub_crew", "tub_speed", "tub_finish"]:
			var lead := progress(tubs[t].global_position) - progress(tubs[1 - t].global_position)
			_auto_drive(t, d, 0.75 if lead > 12.0 else (0.92 if lead > 0.0 else 1.0))
	for p in players():
		if p.vehicle == null and p.global_position.y < _road_y(p.global_position) - 5.0:
			respawn(p, _rescue_point(p.global_position))
	_me_t -= dt
	if _me_t <= 0.0:
		_me_t = 0.2
		_send_me()


func _tub_tick(t: int, dt: float) -> void:
	var v = tubs[t]
	if fin[t] >= 0.0:
		return
	# Wedged on a parked car? Give it a shove back onto the road.
	var pr := progress(v.global_position)
	if pr > _stuck_p[t] + 1.5 or v.driver == null:
		_stuck_p[t] = pr
		_stuck[t] = 0.0
	_stuck[t] += dt
	if _stuck[t] > 3.0:
		# Wedged (a parked car, a sprinkler, the curb)? The neighbours lift it a few metres down the road.
		_stuck[t] = 0.0
		var s2 := minf(pr + 6.0, _course_len - 2.0)
		var xf := road_xf(s2, lane_of(t, _seg_at(s2)))
		reset_prop(v, xf.origin + Vector3.UP * 0.9)
		v.global_transform = Transform3D(xf.basis, xf.origin + Vector3.UP * 0.9)
		_stuck_p[t] = pr + 6.0
		game.announce("*heave-ho* the neighbours un-wedge the %s tub" % TEAM_NAMES[t])
		lab_m["unstuck"] = lab_m.get("unstuck", 0) + 1
		lab_m["unstuck_at"] = lab_m.get("unstuck_at", []) + ["%s@%dm" % [TEAM_NAMES[t], int(pr)]]
	# Sand traps, the pond and the rough drag the tub (golf)
	var extra := 0.0
	if ROUGH > 0.0 and absf(lateral_of(v.global_position)) > ROAD_W * 0.5:
		extra = ROUGH_DAMP
	for z in _slow:
		var zp: Vector3 = z[0]
		if Vector2(v.global_position.x - zp.x, v.global_position.z - zp.z).length() < float(z[1]) + 0.6 and absf(v.global_position.y - zp.y) < 2.0:
			extra = maxf(extra, float(z[2]))
			if v.linear_velocity.length() > 2.0 and fmod(run_t + t * 0.13, 0.25) < dt:
				game.fx("splash" if z[3] == "pond" else "poof", v.global_position + Vector3.DOWN * 0.3, 0.8)
	if extra > 0.0:
		lab_m["slowed_s"] = lab_m.get("slowed_s", 0.0) + dt
	v.linear_damp = TUB_DAMP + extra
	var fin_p: Vector3 = WP[WP.size() - 1]
	if Vector2(v.global_position.x - fin_p.x, v.global_position.z - fin_p.z).length() < 9.0 and v.global_position.z < fin_p.z + 1.0:
		_finish(t)
	elif v.global_position.y < _road_y(v.global_position) - 4.0:
		game.announce("The %s tub went over the edge!" % TEAM_NAMES[t])
		if OS.has_environment("TUB_TRACE"):
			print("RESET %s t=%.1f pos=%s vel=%s prog=%.0f drv=%s" % [TEAM_NAMES[t], run_t, v.global_position.snappedf(0.1), v.linear_velocity.snappedf(0.1), progress(v.global_position), v.driver != null])
		lab_m["resets_" + TEAM_NAMES[t]] = lab_m.get("resets_" + TEAM_NAMES[t], 0) + 1
		lab_m["reset_wp_" + TEAM_NAMES[t]] = lab_m.get("reset_wp_" + TEAM_NAMES[t], []) + [_nearest_wp(v.global_position)]
		var s3 := maxf(progress(v.global_position) - 4.0, 0.0)
		var rx := road_xf(s3, lane_of(t, _seg_at(s3)))
		reset_prop(v, rx.origin + Vector3.UP * 1.0)
		v.global_transform = Transform3D(rx.basis, rx.origin + Vector3.UP * 1.0)


func _finish(t: int) -> void:
	fin[t] = run_t
	var v = tubs[t]
	v.linear_damp = 3.0
	if run_winner < 0:
		run_winner = t
		wins[t] += 1
		_note_driver_win(t)
		state_t = END_GAP
		game.announce("%s WINS RUN %d!  (%s %d - %d %s)" % [TEAM_NAMES[t], run_n + 1, TEAM_NAMES[0], wins[0], wins[1], TEAM_NAMES[1]], true)
	else:
		game.announce("%s finishes %.1f s behind" % [TEAM_NAMES[t], fin[t] - fin[run_winner]])
	await get_tree().create_timer(1.5).timeout
	if is_instance_valid(v):
		v.linear_damp = TUB_DAMP


func _note_driver_win(t: int) -> void:
	var d := driver_pid(t)
	if d >= 0 and not cpu.has(d):
		won_drivers[d] = won_drivers.get(d, 0) + 1


func _end_run() -> void:
	runs.append({"w": run_winner, "t": fin.duplicate(), "drv": [pname_of_any(driver_pid(0)), pname_of_any(driver_pid(1))]})
	state = "after"
	state_t = 3.5
	if wins[0] < WINS_NEEDED and wins[1] < WINS_NEEDED and run_n + 1 < RUNS:
		game.announce("%s %d - %d %s. Back to the top: the driver changes" % [TEAM_NAMES[0], wins[0], wins[1], TEAM_NAMES[1]], true)


## The segment a distance s along the course.
func _seg_at(s: float) -> int:
	var acc := 0.0
	for i in WP.size() - 1:
		acc += _seg_frame(i).len
		if s <= acc:
			return i
	return WP.size() - 2


func _nearest_wp(pos: Vector3) -> int:
	var bi := 0
	var bd := 1e9
	for i in WP.size():
		var d := Vector2(pos.x - WP[i].x, pos.z - WP[i].z).length()
		if d < bd:
			bd = d
			bi = i
	return bi


func _road_y(pos: Vector3) -> float:
	# Height of the road near pos: project onto the closest segment.
	var best_y: float = WP[0].y
	var bd := 1e9
	for i in WP.size() - 1:
		var fr := _seg_frame(i)
		var a: Vector3 = fr.a
		var rel := Vector3(pos.x - a.x, 0, pos.z - a.z)
		var t := clampf(rel.dot(fr.f) / fr.len, 0.0, 1.0)
		var p := road_point(i, t, 0.0)
		var d := Vector2(pos.x - p.x, pos.z - p.z).length()
		if d < bd:
			bd = d
			best_y = p.y
	return best_y


func _rescue_point(pos: Vector3) -> Vector3:
	var i := _nearest_wp(pos)
	return WP[i] + Vector3.UP * 1.4


func is_over() -> bool:
	return time_left == 0.0 or (state == "over" and state_t <= 0.0)


## Overboard (out of the tub during a run) = muffled voice until you climb back in.
func voice_fx(pid: int) -> String:
	if state == "run" and float(out_t.get(pid, 0.0)) > 0.0:
		return "muffled"
	return super(pid)


func on_player_fell(p) -> void:
	respawn(p, _rescue_point(p.global_position))


func on_prop_fell(prop) -> void:
	if prop.has_meta("is_vehicle"):
		reset_prop(prop, _rescue_point(prop.global_position))
	else:
		super.on_prop_fell(prop)


func on_shove(a, b) -> void:
	if not cpu.has(a.peer_id):
		shoves[a.peer_id] = shoves.get(a.peer_id, 0) + 1
	game.announce("%s shoved %s overboard!" % [a.pname, b.pname])


func hud() -> Dictionary:
	var lines: Array = ["%s %d - %d %s      Run %d of %d (first to %d)" % [TEAM_NAMES[0], wins[0], wins[1], TEAM_NAMES[1],
		mini(run_n + 1, RUNS), RUNS, WINS_NEEDED]]
	for t in 2:
		var v = tubs[t]
		if v == null:
			continue
		var st := ""
		if fin[t] >= 0.0:
			st = "done %.1f s" % fin[t]
		else:
			st = "%d m left" % maxi(0, int(_course_len - progress(v.global_position)))
		lines.append("%s: %s  ·  %d aboard  ·  %s" % [TEAM_NAMES[t], pname_of_any(driver_pid(t)), v.crew().size(), st])
	if state == "run" and run_winner < 0:
		var gap := progress(tubs[0].global_position) - progress(tubs[1].global_position)
		lines.append("dead even" if absf(gap) < 2.0 else "%s leads by %d m" % [TEAM_NAMES[0 if gap > 0.0 else 1], int(absf(gap))])
	var center := ""
	if state == "count" and state_t <= 3.0:
		center = "%d" % ceili(state_t)
	return {"title": str(TR.name) if not TR.is_empty() else title, "timer": time_left, "lines": lines, "center": center}


func results_text() -> String:
	var lines: Array = ["HOT TUB RALLY: %s" % TR.get("name", ""), "", "%s %d - %d %s" % [TEAM_NAMES[0], wins[0], wins[1], TEAM_NAMES[1]]]
	var w := -1
	if wins[0] != wins[1]:
		w = 0 if wins[0] > wins[1] else 1
		lines.append("THE %s TUB WINS" % TEAM_NAMES[w])
	else:
		lines.append("A DRAW. Everybody back in the tub.")
	lines.append("")
	var fastest := -1.0
	var fast_line := ""
	for i in runs.size():
		var r: Dictionary = runs[i]
		var rw: int = r.w
		var tt: Array = r.t
		var lose := 1 - rw
		var by := ("by %.1f s" % (tt[lose] - tt[rw])) if tt[rw] >= 0.0 and tt[lose] >= 0.0 else ("(%s never made it down)" % TEAM_NAMES[lose] if tt[rw] >= 0.0 else "on time")
		lines.append("Run %d: %s %s   (%s drove)" % [i + 1, TEAM_NAMES[rw], by, r.drv[rw]])
		for t in 2:
			if tt[t] >= 0.0 and (fastest < 0.0 or tt[t] < fastest):
				fastest = tt[t]
				fast_line = "Fastest run: %.1f s, the %s tub with %s driving" % [tt[t], TEAM_NAMES[t], r.drv[t]]
	if fast_line != "":
		lines.append(fast_line)
	lines.append("")
	if w >= 0:
		var ids: Array = []
		for p in _crew_players(w):
			if not cpu.has(p.peer_id):
				ids.append(p.peer_id)
		note_all(ids, "Won the rally")
	award(lines, won_drivers, "Wheelman: %s (won %d runs at the wheel)")
	award(lines, strokes, "Stroke captain: %s (%d strokes on the beat)")
	award(lines, shoves, "Mutineer: %s (shoved %d crewmates overboard)", "shame")
	award(lines, overboard, "Man overboard: %s (thrown out %d times)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ client: job banner, prompt, stroke bar

var _me := {}


## Each player's own job (team, seat, overboard timer) and the beat phase, for the banner and prompt.
func _send_me() -> void:
	for t in 2:
		var d := driver_pid(t)
		for p in _crew_players(t):
			var pid: int = p.peer_id
			if cpu.has(pid):
				continue
			var job := "out"
			if p.vehicle == tubs[t]:
				job = "driver" if tubs[t].driver == p else "crew"
			var m := {"t": t, "job": job, "drv": pid == d, "st": state, "ph": beat_phase(), "out": maxf(0.0, REBOARD - out_t.get(pid, 0.0)),
				"tub_eid": tubs[t].eid}
			if pid == 1 or (multiplayer.has_multiplayer_peer() and pid == Net.my_id()):
				_c_me(m)
			elif Net.players.has(pid):
				rpc_id(pid, "_c_me", m)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_me(d: Dictionary) -> void:
	_me = d
	if game != null and not game.is_server:
		# keep the local stroke clock in step with the server's
		var diff := wrapf(float(d.ph) - _since, -BEAT * 0.5, BEAT * 0.5)
		if absf(diff) > 0.06:
			_since = fposmod(float(d.ph), BEAT)


func drive_prompt_for(_p) -> String:
	if _me.is_empty():
		return ""
	if _me.st == "over" or _me.st == "after":
		return "back to the top" if _me.st == "after" else ""
	if _me.job == "driver":
		return "{drive}    {jump} boost    {slap} ram"
	return "{grab} paddle on STROKE    {slap} shove"


func prompt_for(_p) -> String:
	if _me.is_empty() or not (_me.st in ["count", "run"]):
		return ""
	if _me.job == "out":
		return "=OVERBOARD    %.1f s" % float(_me.out)
	return ""


var _ui: CanvasLayer
var _banner: Label
var _bar: Control
var _target: ColorRect
var _notes: Array = []
var _fb: Label
var _fb_t := 0.0
var _since := 0.0
var _flash := 0.0


func _ready() -> void:
	if Net.dedicated:
		return
	_ui = CanvasLayer.new()
	_ui.layer = 2
	_ui.visible = not OS.get_cmdline_user_args().has("--no-hud")   # clean vote-card pictures
	add_child(_ui)
	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_CENTER_TOP)
	root.position = Vector2(0, 112)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui.add_child(root)
	_banner = Label.new()
	_banner.add_theme_font_size_override("font_size", 30)
	_banner.add_theme_constant_override("outline_size", 8)
	_banner.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.85))
	_banner.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_banner.size = Vector2(800, 40)
	_banner.position = Vector2(-400, 0)
	root.add_child(_banner)
	_bar = Control.new()
	_bar.position = Vector2(0, 46)
	_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(_bar)
	var track := ColorRect.new()
	track.color = Color(0, 0, 0, 0.35)
	track.size = Vector2(440, 8)
	track.position = Vector2(-220, 16)
	_bar.add_child(track)
	for i in 4:
		var n := ColorRect.new()
		n.color = Color(0.6, 0.9, 1.0, 0.9)
		n.size = Vector2(10, 30)
		_bar.add_child(n)
		_notes.append(n)
	_target = ColorRect.new()
	_target.size = Vector2(72, 40)
	_target.pivot_offset = Vector2(36, 20)
	_target.position = Vector2(-36, 0)
	_bar.add_child(_target)
	var lbl := Label.new()
	lbl.text = "STROKE"
	lbl.add_theme_font_size_override("font_size", 15)
	lbl.add_theme_color_override("font_color", Color(0.02, 0.1, 0.2))
	lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	lbl.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	lbl.size = Vector2(72, 40)
	_target.add_child(lbl)
	_fb = Label.new()
	_fb.add_theme_font_size_override("font_size", 26)
	_fb.add_theme_constant_override("outline_size", 6)
	_fb.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	_fb.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_fb.size = Vector2(400, 34)
	_fb.position = Vector2(-200, 44)
	_bar.add_child(_fb)
	_banner.visible = false
	_bar.visible = false


func _process(dt: float) -> void:
	if _ui == null or game == null:
		return
	var prev := _since
	if game.is_server:
		_since = beat_phase()
	else:
		_since = fmod(_since + dt, BEAT)
	if _since < prev:
		_flash = 1.0
		if not _me.is_empty() and _me.job == "crew" and _me.st == "run":
			Audio.ui("click", 0.6)
	if _me.is_empty() or _me.st == "over":
		_banner.visible = false
		_bar.visible = false
		return
	var t := int(_me.t)
	_banner.visible = true
	var job: String = _me.job
	if job == "out":
		_banner.text = "OVERBOARD! Back in the %s tub in %.1f s" % [TEAM_NAMES[t], float(_me.out)]
	else:
		_banner.text = "YOU: %s %s" % [TEAM_NAMES[t], "DRIVER" if job == "driver" else "CREW  (paddle on STROKE)"]
	_banner.add_theme_color_override("font_color", TEAM_COLORS[t].lightened(0.35))
	_bar.visible = job == "crew" and (_me.st == "run" or _me.st == "count")
	if not _bar.visible:
		return
	var ph := clampf(_since / BEAT, 0.0, 1.0)
	for i in 4:
		var n: ColorRect = _notes[i]
		var lead := float(i / 2)
		var dist := (1.0 - ph + lead) * 105.0 + 36.0
		var s := -1.0 if i % 2 == 0 else 1.0
		n.position = Vector2(s * dist - 5.0, 5)
		n.modulate.a = 1.0 if lead == 0.0 else 0.45
	_flash = maxf(0.0, _flash - dt * 4.0)
	_target.color = TEAM_COLORS[t].lightened(0.45).lerp(Color(1, 1, 1), _flash)
	_target.scale = Vector2.ONE * (1.0 + _flash * 0.35)
	if Input.is_action_just_pressed("grab") or Input.is_action_just_pressed("jump"):
		var off := _since if _since < BEAT * 0.5 else _since - BEAT
		if off >= -EARLY and off <= LATE:
			_feedback("STROKE!", Color(0.5, 1, 0.4))
		elif off < 0.0:
			_feedback("too early", Color(0.8, 0.8, 0.8))
		else:
			_feedback("too late", Color(0.8, 0.8, 0.8))
	_fb_t = maxf(0.0, _fb_t - dt)
	_fb.modulate.a = clampf(_fb_t * 2.0, 0.0, 1.0)


func _feedback(text: String, c: Color) -> void:
	_fb.text = text
	_fb.add_theme_color_override("font_color", c)
	_fb_t = 0.8


# ------------------------------------------------------------------ headless tests
## --lab=tub        the host (autopilot) drives RED alone vs a CPU Henderson driving BLUE. Both reach the bottom,
##                  a winner is called, the round runs to the end (best of 3).
## --lab=tub_crew   4 v 4, identical autopilot drivers. RED's crew paddles ON the beat, BLUE's crew mashes.
##                  RED should take the best of 3 (single runs are noisy: hazards, crashes).
## --lab=tub_reboard  host drives, a crewmate gets shoved out mid-run: back aboard within REBOARD + a bit;
##                  a stowaway in the other tub gets thrown out; a late joiner goes to BLUE (fewer humans),
##                  sends one Henderson home and is aboard within REBOARD.
## --lab=tub_speed  no hazards, same autopilot: an on-beat crew vs an idle one (TUB_RED / TUB_BLUE env pick
##                  the styles: beat, mash, none). On the beat should cover 20%+ more road in 12 s.
## --lab=tub_show   (screenshots) the host rides in a RED crew seat behind a CPU driver.
## --lab=tub_finish 4 v 4 on-beat CPU crews, both tubs on the same autopilot: every run both tubs make it to the
##                  bottom inside RUN_MAX, with few un-wedges / over-the-edge resets (no stuck spots on the course).
## --lab=tub_rotate the course rotation: six matches in a row never repeat a course back to back, and all three show up.
## Every tub lab runs on MAPLE HILL; add _hill / _creek / _golf (tub_crew_creek, tub_finish_golf...) for another
## course, or pass --track=ID.

var _lab_clock := 0.0
var _lab_shoved := false
var _lab_out_at := -1.0
var _lab_victim = null
var _lab_joiner = null
var _lab_join_at := 0.0
var _lab_odo := [0.0, 0.0]   # tub_speed: metres actually driven


func _lab_tick(dt: float) -> void:
	if not _lab.begins_with("tub") or tubs[0] == null:
		return
	_lab_clock += dt
	if state == "intro":
		match _lab:
			"tub_finish":
				for k in 3:
					_add_cpu(0, "beat")
				for k in 4:
					_add_cpu(1, "beat")
			"tub_rotate":
				# Six matches in a row through the real picker (a fresh mode each time, like the game does)
				var seq: Array = []
				var keep := last_track
				last_track = ""
				for k in 6:
					var m2 = get_script().new()
					m2._lab = "tub_rotate"
					var id: String = m2._pick_track()
					last_track = id
					seq.append(id)
					m2.free()
				last_track = keep
				var repeats := 0
				for k in range(1, seq.size()):
					if seq[k] == seq[k - 1]:
						repeats += 1
				lab_m["seq"] = seq
				lab_m["repeats"] = repeats
				lab_m["all_three"] = Tracks.IDS.all(func(id): return seq.has(id))
				lab_m["built"] = track_id
				lab_m["pass"] = repeats == 0 and lab_m.all_three and Tracks.has(track_id)
				lab_report()
				return
			"tub_crew":
				for k in 3:
					_add_cpu(0, OS.get_environment("TUB_RED") if OS.has_environment("TUB_RED") else "beat")
				for k in 4:
					_add_cpu(1, OS.get_environment("TUB_BLUE") if OS.has_environment("TUB_BLUE") else "mash")
			"tub_show":
				# (screenshots) the host rides as RED crew behind a CPU driver
				crew[0].erase(1)
				for k in 2:
					_add_cpu(0, "beat")
				crew[0].append(1)
				for k in 3:
					_add_cpu(1, "beat")
			"tub_speed":
				for k in 3:
					_add_cpu(0, OS.get_environment("TUB_RED") if OS.has_environment("TUB_RED") else "beat")
				for k in 4:
					_add_cpu(1, OS.get_environment("TUB_BLUE") if OS.has_environment("TUB_BLUE") else "none")
			"tub_reboard":
				for k in 2:
					_add_cpu(0, "none")
				_add_cpu(1, "none")
				_add_cpu(1, "none")
	var me = game.players_by_peer.get(1)
	if me != null and state in ["count", "run"] and driver_pid(0) == 1:
		_auto_drive(0, 1)
	if _lab in ["tub_crew", "tub_speed", "tub_finish"] and state != "intro":
		# BLUE's CPU driver gets the same autopilot as the host
		_auto_drive(1, driver_pid(1))
	lab_m["teams"] = [_crew_players(0).size(), _crew_players(1).size()]
	if OS.has_environment("TUB_TRACE") and state == "run" and fmod(_lab_clock, 0.5) < dt:
		for t in 2:
			var v = tubs[t]
			print("TRACE %.0f %s p=%.0f pos=%s v=%.1f wp=%d aboard=%d drv=%s inp=%s" % [run_t, TEAM_NAMES[t], progress(v.global_position), v.global_position.snappedf(0.1), v.linear_velocity.length(), _auto_wp[t], v.crew().size(), v.driver != null, game.inputs.get(driver_pid(t), {})])
	lab_m["wins"] = wins.duplicate()
	lab_m["track"] = track_id
	match _lab:
		"tub_finish":
			if state == "run" and run_winner >= 0 and (fin[0] < 0.0 or fin[1] < 0.0) and run_t < RUN_MAX:
				state_t = maxf(state_t, 0.5)   # (here the second tub gets to finish too, however far behind)
			if state == "over" or _lab_clock > 230.0:
				lab_m["runs"] = runs.map(func(r): return [snappedf(r.t[0], 0.1), snappedf(r.t[1], 0.1)])
				var made := runs.all(func(r): return r.t[0] > 0.0 and r.t[1] > 0.0)
				var resets: int = lab_m.get("resets_RED", 0) + lab_m.get("resets_BLUE", 0)
				var unstuck: int = lab_m.get("unstuck", 0)
				lab_m["length_m"] = int(_course_len)
				# (per tub per run: at most one un-wedge or one fall, on average)
				# Maple Hill has deliberate curb gaps (shortcuts into the void), so bot crews fall off now and
				# then; the walled creek/golf courses keep the strict limit.
				var per_run := 3 if track_id == "hill" else 2
				lab_m["pass"] = state == "over" and runs.size() >= 2 and made and unstuck + resets <= runs.size() * per_run
				lab_report()
		"tub", "tub_crew":
			if runs.size() > 0 and not lab_m.has("run1"):
				lab_m["run1"] = {"winner": TEAM_NAMES[runs[0].w], "t": [snappedf(runs[0].t[0], 0.1), snappedf(runs[0].t[1], 0.1)]}
			if state == "over" or _lab_clock > 230.0:
				lab_m["runs"] = runs.map(func(r): return [TEAM_NAMES[r.w], snappedf(r.t[0], 0.1), snappedf(r.t[1], 0.1)])
				lab_m["over"] = state == "over"
				lab_m["pass"] = state == "over" and runs.size() >= 2 and runs.all(func(r): return r.t[r.w] > 0.0) and (wins[0] >= WINS_NEEDED or wins[1] >= WINS_NEEDED)
				if _lab == "tub_crew":
					lab_m["on_beat_won_series"] = wins[0] > wins[1]   # info only: hazards make one series random; tub_speed measures the beat
				lab_report()
		"tub_speed":
			# Same autopilot, no hazards: how far does an on-beat crew get in 12 s vs a crew that sits still?
			if state == "run":
				for t in 2:
					var hv: Vector3 = tubs[t].linear_velocity
					_lab_odo[t] += Vector2(hv.x, hv.z).length() * dt
			if state == "run" and run_t >= 12.0:
				lab_m["odo"] = [snappedf(_lab_odo[0], 0.1), snappedf(_lab_odo[1], 0.1), snappedf(_lab_odo[0] / maxf(_lab_odo[1], 1.0), 0.01)]
				var d0 := progress(tubs[0].global_position)
				var d1 := progress(tubs[1].global_position)
				lab_m["metres"] = [snappedf(d0, 0.1), snappedf(d1, 0.1)]
				lab_m["gain"] = snappedf(d0 / maxf(d1, 1.0), 0.01)
				lab_m["pass"] = d0 > d1 * 1.15   # paddling on the beat clearly helps (bot crews hit ~85% of beats: 1.18-1.35 seen)
				lab_report()
		"tub_reboard":
			if state != "run":
				return
			var v = tubs[0]
			if not _lab_shoved and run_t > 4.0 and v.passengers.size() > 0:
				var victim = null
				for q in v.passengers:
					if q != null and is_instance_valid(q):
						victim = q
				if victim != null:
					v.shove(me)   # host shoves the nearest crewmate
					for q in _crew_players(0):
						if q.vehicle != v:
							_lab_victim = q
					_lab_shoved = true
					_lab_out_at = run_t
					lab_m["shoved_out"] = _lab_victim != null
					# and a BLUE rider jumps into the RED tub
					var blue = _crew_players(1).filter(func(p): return p.vehicle == tubs[1] and p != tubs[1].driver)
					if not blue.is_empty():
						tubs[1].remove(blue[0], false)
						_seat_crew(v, blue[0])
			if _lab_shoved and run_t > _lab_out_at + 0.2 and not lab_m.has("stowaway_out"):
				lab_m["stowaway_out"] = v.crew().filter(func(p): return teams.get(p.peer_id, -1) == 1).is_empty()
			if _lab_shoved and not lab_m.has("back_in") and _lab_victim != null and _lab_victim.vehicle == v:
				lab_m["back_in"] = snappedf(run_t - _lab_out_at, 0.1)
			if _lab_shoved and _lab_joiner == null and (lab_m.has("back_in") or run_t > _lab_out_at + 6.0):
				# a late joiner (a "human": not a CPU) lands on the team with fewer humans and takes a Henderson's seat
				lab_m["_blue_cpus_before"] = crew[1].filter(func(pid): return cpu.has(pid)).size()
				_lab_joiner = game.spawn("player", spawn_point(990, 0), {"peer": 990, "name": "Latecomer", "color": Color.GRAY})
				on_player_spawned(_lab_joiner)
				_lab_join_at = run_t
			if _lab_joiner != null and (_lab_joiner.vehicle != null or run_t > _lab_join_at + 4.0):
				lab_m["joiner_team"] = TEAM_NAMES[teams.get(990, 0)]
				lab_m["joiner_aboard"] = _lab_joiner.vehicle == tubs[1]
				lab_m["blue_cpus"] = crew[1].filter(func(pid): return cpu.has(pid)).size()
				lab_m["overboard"] = overboard.duplicate()
				lab_m["pass"] = lab_m.get("shoved_out", false) and lab_m.get("stowaway_out", false) and lab_m.has("back_in") \
					and float(lab_m.back_in) <= REBOARD + 0.5 and lab_m.joiner_aboard and lab_m.blue_cpus == lab_m._blue_cpus_before - 1
				lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Back in your team's tub (wherever it is on the course); no tub: the nearest course point.
func unstuck_point(p) -> Vector3:
	var t: int = team_of(p.peer_id)
	var v = tubs[t]
	if state == "run" and v != null and is_instance_valid(v):
		return v.global_position + Vector3.UP * 1.5
	return _rescue_point(p.global_position)


func unstuck_allowed(_p) -> String:
	return "Wait for the start." if state == "count" else ""


func unstuck(p, at: Vector3) -> void:
	respawn(p, at)
	if state == "run":
		_board(p, team_of(p.peer_id))
