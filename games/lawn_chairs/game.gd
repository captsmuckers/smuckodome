extends "res://scripts/modes/round_mode.gd"
## LAWN CHAIRS: musical chairs at a backyard cookout, with physics (best of 3). Design: jobs/lawn_chairs.md.
##
## Builder's notes (2026-11-28)
## - What to tune: the CAPS constants below. The labs measure the important ones:
##   lc_tug (GRIP_N / UNSEAT_DIST / TUG_MIN / slaps), lc_round12 (MUSIC_* round length), lc_small (POINTS_TO_WIN).
## - The grip scales with the player's strength(), so the solo-test double strength keeps the same balance.
## - Chair origin sits under the backrest (parts shifted 0.2 m back). From the front you grab the sitter,
##   from behind you grab the chair (and yank it). Without that the grab candidate was a coin toss.
## - Sitters can slap back while someone holds them (player.gd blocks slaps while knocked; the mode calls
##   _slap() for seated players). A chair grabbed by someone else turns off its sitter's own walking force,
##   so yanking the chair works.
## - Biscuit drags chairs walking backwards, facing the chair.
## - Engine asks that would help (jobs/lawn_chairs.md section 9): 1 sit pose (biggest visual win),
##   3 "can't be thrown" meta (replaces the throw guard). The grab code is being redesigned by the
##   grab-overhaul session: re-run lc_tug after that lands.
## Phase 2 (2026-11-29, review 3.15):
## - Points mode only at 2 players (first to POINTS_TO_WIN = 2); 3+ is a real elimination.
## - No rescue: a seat emptied by a drag-off stays empty and its sitter is out (the dragger can take it).
##   Chairs counted when the music stops: a chair LOST during the stop (over the fence) spares the standing
##   player who sat longest. Nobody seated at the bell: if everyone sat at some point (all dragged off) or
##   nobody sat, the stop replays; otherwise the ones who never sat are out. All dragged off twice in a row:
##   no third replay, the longest sitters keep the chairs (ends 1v1 tug loops on the last chair).
## - SIT_WINDOW 3.0 -> 3.15 s (the lag allowance). recompute_target folds/lobs chairs when someone leaves.
## - Overtime (the buzzer with 2+ level on seats): LAST CALL, one chair, short music, no fakes, no dog.
## - HUD: no lines but the 2-player score; calls are short (OUT: names, CHAIR LOST!, HANDS OFF!).
## - Labs: lc_three (3 players eliminate), lc_check (no rescue / lost chair), lc_overtime, lc_big (16).

const META := {
	"id": "lawn_chairs",
	"name": "LAWN CHAIRS",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "When the music stops, sit in a chair. No seat, you're out. Last one sitting wins the round.",
		"how": [
			"Keep moving while the radio plays. When it cuts out, press {use} by a chair.",
			"Hold {grab} on a sitter to drag them off (their seat stays empty), or yank the chair. {slap} back; {jump} stands up.",
			"Biscuit the dog steals chairs: {grab} him. Out? Heckle: {grab}, {slap}, throw chairs over the fence.",
			"Best of 3. Two players: first to %d seats. At the buzzer: one chair left, a last scramble." % POINTS_TO_WIN,
		],
		"tip": "The radio doesn't always mean it. Neither does Biscuit.",
		"score": "Last one sitting takes the round. {rounds}. No seat: out. Sit on a fake-out: launched.",
		"controls": [["{move}", "Keep moving"], ["{use}", "Sit (when the music stops)"], ["{grab}", "Drag a sitter / a chair / Biscuit"], ["{slap}", "Slap (back)"], ["{jump}", "Stand up"]],
		"team": "Free-for-all",
	},
	"settings": [
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,15,14,0,0,0",
	"labs": ["lc_sit", "lc_tug", "lc_twists", "lc_small", "lc_round12", "lc_three", "lc_check", "lc_overtime", "lc_big", "lawn_chairs_settings"],
}

const Audio = preload("res://scripts/audio.gd")

# ------------------------------------------------------------------ tuning
const YARD := 9.0                       # half size of the fenced yard
const MUSIC_FIRST := Vector2(6.0, 9.0)  # music before the first stop of a round (s, random in range)
const MUSIC_NEXT := Vector2(4.0, 7.0)
const MUSIC_R3 := Vector2(3.0, 6.0)     # round 3 "Last Call"
const MUSIC_AFTER_FAKE := Vector2(2.0, 4.0)
const HUSH := 0.7                       # silence before SIT! (sitting now is a gamble)
const FAKE_LEN := Vector2(0.9, 1.4)
const SIT_WINDOW := 3.15                # 3 s + the most one-way lag we allow for (review 3.15 N1)
const REVEAL := 1.5
const OT_REVEAL := 0.8                   # LAST CALL: quicker stops, so three fit in round_mode's 20 s overtime
const OT_MUSIC := Vector2(0.8, 1.5)
const SIT_R := 1.4                      # how close to a seat {use} works
const K_SEAT := 60.0
const D_SEAT := 12.0
const GRIP_N := 370.0                   # keep below a grab's 420 N
const UNSEAT_DIST := 0.75
const HECKLER_PULL := 0.5             # a heckler pulls a sitter with half strength (a mob of them can't empty every seat)
const TUG_MIN := 0.8                    # hold a sitter this long before a throw counts
const SLAPS_TO_UNSEAT := 3
const SLAP_WINDOW := 2.5
const FAKE_P := [0.15, 0.30, 0.40]      # per round
const FAKE_MAX := 2
const DOG_SPEED := 6.5
const DOG_DRAG_SPEED := 3.2
const DOG_DELAY := Vector2(1.0, 2.0)
const REFILL_MAX := 2                   # chairs thrown back at the end of a stop
const LOB_LATE := 1.5                   # during the music Mrs. Okafor throws lost chairs back, except in its last LOB_LATE s
const POINTS_TO_WIN := 2                # 2-player points mode (review 3.15 S1: 3 players is a real elimination)
const SMALL_BELOW := 3                  # fewer players than this = points mode
const PLAYER_STRENGTH := 420.0          # player.gd STRENGTH

const DOGHOUSE := Vector3(-7, 0, -7)
const DOG_HOME := Vector3(-7, 0, -6.1)  # in front of the doghouse door
const SEAT_LOCAL := Vector3(0, 0.9, -0.24)   # sitter's body centre, chair-local (front is -Z)
const CHAIR := {"name": "Chair", "model": "furniture/chair", "model_yaw": 180.0, "mass": 8.0, "fragility": 0.0,
	"friction": 0.9, "label_h": 1.4, "parts": [
	{"shape": "box", "size": Vector3(0.56, 0.46, 0.56), "offset": Vector3(0, 0.23, -0.2), "color": Color.WHITE},
	{"shape": "box", "size": Vector3(0.56, 0.50, 0.08), "offset": Vector3(0, 0.71, 0.06), "color": Color.WHITE}]}
const DOG := {"name": "Biscuit", "mass": 14.0, "lock_tilt": true, "fragility": 0.0, "friction": 0.4, "label_h": 0.9, "parts": [
	{"shape": "box", "size": Vector3(0.34, 0.3, 0.7), "offset": Vector3(0, 0.3, 0), "color": Color(0.62, 0.42, 0.22)},
	{"shape": "sphere", "radius": 0.17, "offset": Vector3(0, 0.52, -0.42), "color": Color(0.62, 0.42, 0.22)},
	{"shape": "box", "size": Vector3(0.06, 0.06, 0.3), "offset": Vector3(0, 0.45, 0.42), "color": Color(0.4, 0.27, 0.14), "nocol": true}]}

# ------------------------------------------------------------------ server state
var radio = null
var chairs: Array = []
var alive: Array = []          # peers still in (chair-points mode: everyone)
var small_mode := false        # 2 players: chair points, nobody goes out
var _chairs_at_stop := 0       # chairs in the yard when the music stopped (review 3.15 S5)
var _ot_rounds := 0
var _ended_in_ot := false
var _ot_len := 0.0
var seat_of := {}              # peer -> chair
var sitter_of := {}            # chair eid -> peer
var stage := "pre"             # pre, music, hush, fake, sit, reveal, done (lab: held)
var stage_t := 0.0
var stop_i := 0                # real stops checked this round
var fakes := 0
var next_fake := false
var cfg_round := 1             # which round's settings (fakes, music, dog)
var pending_win = null         # winners, decided at the check, finished after the reveal
var reveal_text := ""
var prev_b := {}
var held_since := {}           # seated peer -> when someone started holding them
var holder_of := {}            # seated peer -> who holds them
var slap_log := {}             # seated peer -> slap times
var last_slapper := {}         # peer -> [slapper, time]
var _calm := {}                # chair eid -> ticks to damp (a slapped sitter's chair)
var _sep: Array = []           # [player, chair]: collision exceptions to drop once apart
var _now := 0.0
var _hands_off_said := false
var _first_out_done := false
var _music_id := 0
var outs_log: Array = []
var sit_time := {}             # peer -> seconds seated this stop (tiebreak when nobody's seated at the check)
var _nobody := 0               # stops in a row where nobody sat at all
var _drag_replays := 0         # stops in a row replayed because every sitter got dragged off
var _spared := 0               # labs: players spared by a chair lost during the stop
var _lobs := 0                 # chairs Mrs. Okafor threw back this stop
var _lob_cd := 0.0
var dog = null
var dog_state := ""
var dog_chair = null
var dog_t := -1.0
var dog_life := 0.0
var dog_plan: Array = []
var dog_runs := 0
# match-long, for the awards
var seated_total := {}
var steals := {}
var fence_throws := {}
var heckle_steals := {}
var jumped_gun := {}
var first_out := {}
var dog_grabs := {}
# client
var _notes: Label3D = null
var _radio_cl = null
var _shown_radio := -1


func _init() -> void:
	title = META.name   # (round_mode's _init can't see META yet: the title came out as "MODE")
	round_time = 95.0   # safety cap only: rounds end by elimination or points
	cam_dist = 13.0
	cam_pitch = -48.0
	spawn_center = Vector3(0, 1, 5)


## Runs on every computer: the backyard patio (deterministic).
func build_static() -> void:
	wall_in(Vector3(-15, -3, -15), Vector3(15, 0, 15))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(30, 1, 30), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(YARD, YARD), 11)
	Build.fence_wall(self, Vector3(YARD * 2, 1.2, 0.2), Vector3(0, 0.6, -YARD))
	Build.fence_wall(self, Vector3(YARD * 2, 1.2, 0.2), Vector3(0, 0.6, YARD))
	Build.fence_wall(self, Vector3(0.2, 1.2, YARD * 2), Vector3(-YARD, 0.6, 0))
	Build.fence_wall(self, Vector3(0.2, 1.2, YARD * 2), Vector3(YARD, 0.6, 0))
	Build.box(self, Vector3(12, 0.04, 12), Vector3.ZERO, Color(0.6, 0.55, 0.5), Vector3.ZERO, false)   # looks only: no lip for the dog to snag on
	# centre table (the radio sits on it)
	Build.model(self, "furniture/tableRound", Vector3.ZERO, Vector3(1.2, 0.75, 1.2))
	Build.collider(self, Vector3(1.0, 0.75, 1.0), Vector3(0, 0.375, 0))
	_notes = Build.label(self, "♪ ♫ ♪", Vector3(0, 1.6, 0), 72, Color(1, 0.9, 0.35))
	_notes.name = "Notes"
	_notes.visible = false
	# grill
	Build.cyl(self, 0.35, 0.9, Vector3(4.5, 0.45, -4.5), Color(0.2, 0.2, 0.22))
	Build.cyl(self, 0.4, 0.14, Vector3(4.5, 0.96, -4.5), Color(0.1, 0.1, 0.1))
	# lanterns on the patio corners
	for sx in [-1.0, 1.0]:
		for sz in [-1.0, 1.0]:
			Build.model(self, "holiday/lantern", Vector3(sx * 5.5, 0, sz * 5.5), Vector3(0.4, 1.6, 0.4))
			Build.collider(self, Vector3(0.3, 1.6, 0.3), Vector3(sx * 5.5, 0.8, sz * 5.5))
	for x in [-6.0, 0.0, 6.0]:
		Build.model(self, "holiday/lights-colored", Vector3(x, 1.15, -YARD + 0.15), Vector3(5.5, 0, 0))
	# the sofa that is NOT a chair
	Build.model(self, "furniture/loungeSofa", Vector3(-7, 0, 3), Vector3(2.0, 0, 0), 90.0)
	Build.collider(self, Vector3(0.9, 0.8, 2.0), Vector3(-7, 0.4, 3))
	Build.hint(self, "NOT A CHAIR", Vector3(-7, 1.4, 3), 30, Color(1, 0.85, 0.6))
	# Biscuit's doghouse (door faces the yard, +Z)
	Build.box(self, Vector3(1.0, 0.8, 1.0), DOGHOUSE + Vector3(0, 0.4, 0), WOOD)
	Build.box(self, Vector3(1.2, 0.08, 0.72), DOGHOUSE + Vector3(0, 0.98, -0.26), DARK_WOOD, Vector3(-35, 0, 0))
	Build.box(self, Vector3(1.2, 0.08, 0.72), DOGHOUSE + Vector3(0, 0.98, 0.26), DARK_WOOD, Vector3(35, 0, 0))
	Build.box(self, Vector3(0.42, 0.5, 0.02), DOGHOUSE + Vector3(0, 0.27, 0.51), BLACK, Vector3.ZERO, false)
	var plate := Build.label(self, "BISCUIT", DOGHOUSE + Vector3(0, 0.66, 0.515), 22, Color(1, 0.92, 0.75), false)   # name over the door
	plate.pixel_size = 0.006
	plate.outline_size = 0
	plate.shaded = true
	plate.double_sided = false
	for sx in [-1.0, 1.0]:
		Build.model(self, "furniture/pottedPlant", Vector3(sx * 5.8, 0, 0), Vector3(0, 1.0, 0))
	Build.board(self, "LAWN CHAIRS", Vector3(0, 0, -9.2), 0.0, 72, Build.SIGN_INK, Build.SIGN_FACE, 1.7)


# ------------------------------------------------------------------ layout helpers

static func out_per_stop(n: int) -> int:
	return 1 if n <= 5 else ceili(n / 3.0)


func _wanted_for(n: int, small: bool) -> int:
	if small:
		return maxi(1, n - 1)
	return maxi(0, n - out_per_stop(n))


func _wanted() -> int:
	return _wanted_for(everyone().size() if small_mode else alive.size(), small_mode)


## Everyone who will play this round: spawned players plus humans not spawned yet (round 1).
func _roster() -> Array:
	var ids := everyone()
	for pid in Net.players.keys():
		if not ids.has(pid):
			ids.append(pid)
	return ids


static func ring_radius(c: int) -> float:
	return 2.2 + maxf(0.0, c - 4) * 0.2


func _ring_offset() -> float:
	return round_n * 0.9


func round_spawn(_pid: int, i: int) -> Vector3:
	var n := _roster().size()
	var c := maxi(1, _wanted_for(n, n < SMALL_BELOW))
	var a := TAU * i / maxf(n, 1.0) + _ring_offset() + PI / c
	return Vector3(cos(a), 0, sin(a)) * (ring_radius(c) + 2.2) + Vector3.UP


func _spawn_ring(c: int) -> void:
	for ch in chairs:
		if is_instance_valid(ch):
			game.despawn(ch.eid)
	chairs.clear()
	var r := ring_radius(c)
	for i in c:
		var a := TAU * i / c + _ring_offset()
		_spawn_chair(Vector3(cos(a) * r, 0.1, sin(a) * r), atan2(-cos(a), -sin(a)))


func _spawn_chair(pos: Vector3, yaw: float, vel := Vector3.ZERO) -> Node3D:
	var d: Dictionary = CHAIR.duplicate(true)
	if vel != Vector3.ZERO:
		d["vel"] = vel
	var c = game.spawn("prop", Transform3D(Basis(Vector3.UP, yaw), pos), d)
	chairs.append(c)
	return c


func _seat_pt(c) -> Vector3:
	return c.to_global(SEAT_LOCAL)


static func _flat(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


static func _upright(c) -> bool:
	return c.global_basis.y.dot(Vector3.UP) > 0.75


static func _outside(p: Vector3) -> bool:
	return absf(p.x) > YARD + 0.3 or absf(p.z) > YARD + 0.3 or p.y < -3.0


func _set_radio(st: int) -> void:
	if radio != null and is_instance_valid(radio):
		radio.state = st


# ------------------------------------------------------------------ the round machine

func setup_round(n: int) -> void:
	cfg_round = 3 if Net.lab == "lc_round12" else n
	for pid in seat_of.keys():
		_unseat(pid)
	_drop_all_exceptions()
	_dog_gone()
	if radio == null or not is_instance_valid(radio):
		radio = game.spawn("prop", Vector3(0, 0.875, 0), {"name": "Radio", "model": "furniture/radio", "frozen": true,
			"nograb": true, "fragility": 0.0, "parts": [{"shape": "box", "size": Vector3(0.4, 0.25, 0.2), "color": Color(0.7, 0.2, 0.15)}]})
	_set_radio(0)
	for pid in everyone():
		var pl = game.players_by_peer.get(pid)
		if pl != null:
			pl.eliminated = false
	stage = "pre"
	stop_i = 0
	fakes = 0
	next_fake = false
	pending_win = null
	reveal_text = ""
	outs_log = []
	_first_out_done = false
	_nobody = 0
	_drag_replays = 0
	held_since.clear()
	holder_of.clear()
	slap_log.clear()
	var ids := _roster()
	small_mode = ids.size() < SMALL_BELOW
	_spawn_ring(_wanted_for(ids.size(), small_mode) if not _shot else 6)   # the vote picture shows a full ring
	dog_plan = []
	dog_runs = 0
	dog_t = -1.0
	if cfg_round >= 2:
		dog_plan = [randi_range(1, 2)]
	if Net.lab.begins_with("lc_") and n == 1:
		_lab_setup()
	if Net.lab in ["lc_small", "lc_round12", "lc_three", "lc_overtime", "lc_big"] and n > 1:
		lab_m["result"] = "FAIL: round 1 hit the %d s safety cap" % int(round_time)
		lab_report()


## First tick after the countdown: who's playing (round 1 humans spawn after setup_round).
func _begin_round() -> void:
	if _shot:
		return   # screenshot run: keep the picture's ring
	alive = everyone()
	small_mode = alive.size() < SMALL_BELOW
	for pid in alive:
		var pl = game.players_by_peer.get(pid)
		if pl != null:
			pl.eliminated = false
	var w := _wanted()
	_prune_chairs()
	if chairs.size() != w:
		_spawn_ring(w)
	if _lab_hold:
		stage = "lab"
	else:
		_start_music()


func round_tick(dt: float) -> void:
	_now += dt
	for pid in _li:
		game.inputs[pid] = _li[pid]   # labs: the host's own (empty) input was just written; ours wins
	if round_left <= dt * 1.5:
		_set_radio(0)
	if stage == "pre":
		_begin_round()
	if stage == "done":
		return
	_prune()
	if stage == "done":
		return
	_inputs_tick()
	_seat_tick()
	_hecklers_tick()
	_bounds_tick()
	_dog_tick(dt)
	_sep_tick()
	if not _lab_hold:
		_stage_tick(dt)
	if Net.lab.begins_with("lc_") and stage != "done":
		_lab(dt)


func _stage_tick(dt: float) -> void:
	stage_t -= dt
	match stage:
		"music":
			if dog_t > 0.0:
				dog_t -= dt
				if dog_t <= 0.0:
					dog_t = -1.0
					_dog_start()
			# Hecklers emptied the yard? Mrs. Okafor throws chairs back during the music too.
			_lob_cd -= dt
			# (Chairs thrown out in the last LOB_LATE seconds of the music stay gone for this stop.)
			if stage_t > LOB_LATE and _lob_cd <= 0.0 and chairs.size() < _wanted():
				_lob_cd = 1.2
				_lob_chair()
			if stage_t <= 0.0:
				_hands_off_said = false
				_set_radio(2)
				_upright_all()   # chairs knocked over while wandering pop back up when the music cuts
				_chairs_at_stop = _live_chairs()
				if next_fake:
					stage = "fake"
					stage_t = randf_range(FAKE_LEN.x, FAKE_LEN.y)
				else:
					stage = "hush"
					stage_t = HUSH
		"hush":
			_count_sits(dt)
			if stage_t <= 0.0:
				stage = "sit"
				stage_t = SIT_WINDOW
				_set_radio(3)
				game.announce("SIT!", true)
		"fake":
			if stage_t <= 0.0:
				fakes += 1
				game.announce("PSYCH!", true)
				for pid in seat_of.keys():
					_unseat(pid)
				_start_music(true)
		"sit":
			_count_sits(dt)
			if stage_t <= 0.0:
				_check()
		"reveal":
			if stage_t <= 0.0:
				_reveal_end()


func _start_music(after_fake := false) -> void:
	stage = "music"
	_music_id += 1
	var r: Vector2 = MUSIC_AFTER_FAKE if after_fake else (MUSIC_R3 if cfg_round >= 3 else (MUSIC_FIRST if stop_i == 0 else MUSIC_NEXT))
	stage_t = randf_range(r.x, r.y)
	_set_radio(1)
	_upright_all()
	if after_fake:
		next_fake = false
		return
	sit_time.clear()
	if overtime:
		stage_t = randf_range(OT_MUSIC.x, OT_MUSIC.y)   # LAST CALL again: short music, no fakes, no dog
		next_fake = false
		return
	next_fake = stop_i >= 1 and fakes < FAKE_MAX and randf() < float(FAKE_P[clampi(cfg_round - 1, 0, 2)])
	if dog == null and chairs.size() >= 2 and dog_t < 0.0:
		var second: bool = cfg_round >= 3 and dog_runs == 1 and not dog_plan.is_empty() and stop_i == int(dog_plan[0]) + 1 and alive.size() >= 6
		if (dog_runs == 0 and dog_plan.has(stop_i)) or second:
			dog_t = randf_range(DOG_DELAY.x, DOG_DELAY.y)


func _count_sits(dt: float) -> void:
	for pid in seat_of:
		sit_time[pid] = sit_time.get(pid, 0.0) + dt


func _check() -> void:
	var seated: Array = []
	var standing: Array = []
	for pid in alive:
		if seat_of.has(pid):
			seated.append(pid)
		else:
			standing.append(pid)
	var all_dragged := not small_mode and seated.is_empty() and not sit_time.is_empty() and sit_time.size() >= alive.size()
	if all_dragged and _drag_replays >= 1:
		# Everyone sat and got dragged off twice in a row (two players fighting over the last chair): no more
		# replays, the longest sitters keep the chairs that were there and the rest are out.
		var by: Array = alive.duplicate()
		by.sort_custom(func(x, y): return float(sit_time.get(x, 0.0)) > float(sit_time.get(y, 0.0)))
		seated = by.slice(0, clampi(_chairs_at_stop, 1, maxi(1, by.size() - 1)))
		standing = alive.filter(func(pid): return not seated.has(pid))
		all_dragged = false
	_drag_replays = _drag_replays + 1 if all_dragged else 0
	if small_mode:
		if seated.is_empty() and not sit_time.is_empty():
			seated = [_longest_sitter()]
		_score(seated)
		reveal_text = ("+1: " + _names(seated)) if not seated.is_empty() else "NOBODY SAT!"
		if seated.is_empty():
			_nobody += 1
		var w: Array = []
		for pid in round_points:
			if round_points[pid] >= POINTS_TO_WIN and game.players_by_peer.has(pid):
				w.append(pid)
		if not w.is_empty():
			pending_win = w
	elif seated.is_empty() and (sit_time.is_empty() or sit_time.size() >= alive.size()):
		# Nobody in a chair at the bell, and nobody sat at all (or everyone sat and got dragged off): again.
		reveal_text = "NOBODY SAT!"
		_nobody += 1
	elif seated.is_empty():
		# Every sitter got dragged off: the ones who never sat at all this stop are out.
		var never: Array = alive.filter(func(pid): return not sit_time.has(pid))
		for pid in never:
			_knock_out(pid)
		outs_log.append(never.size())
		reveal_text = "OUT: " + _names(never)
		game.announce(reveal_text, true)
		if alive.size() <= 1:
			pending_win = alive.duplicate()
	else:
		# No rescue (review 3.15 S4): a seat emptied by a drag-off stays empty and its sitter is out. Only chairs
		# LOST since the music stopped (over the fence, buried) spare someone (S5): the standing players who sat
		# longest this stop, one per lost chair, never more than the plan's outs.
		var plan_out := maxi(0, alive.size() - _chairs_at_stop)
		var lost := maxi(0, _chairs_at_stop - _live_chairs())
		var spare := mini(lost, standing.size() - plan_out)
		if spare > 0:
			var by: Array = standing.duplicate()
			by.sort_custom(func(x, y): return float(sit_time.get(x, 0.0)) > float(sit_time.get(y, 0.0)))
			var saved: Array = by.slice(0, spare)
			seated.append_array(saved)
			standing = alive.filter(func(pid): return not seated.has(pid))
			_spared += saved.size()
		_score(seated)
		for pid in standing:
			_knock_out(pid)
		outs_log.append(standing.size())
		reveal_text = ("OUT: " + _names(standing)) if not standing.is_empty() else "SAFE!"
		if not standing.is_empty():
			game.announce(reveal_text, true)
		if alive.size() <= 1:
			pending_win = alive.duplicate()
	stop_i += 1
	_lobs = 0
	stage = "reveal"
	stage_t = OT_REVEAL if overtime else REVEAL
	_set_radio(0)


## Chairs still in the yard.
func _live_chairs() -> int:
	_prune_chairs()
	return chairs.size()



## Names for the calls: test bots aren't in Net.players, so fall back to the body's name.
func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return Net.players[pid].name
	var p = game.players_by_peer.get(pid) if game else null
	if p != null and is_instance_valid(p) and str(p.pname) != "":
		return p.pname
	return "someone"


func _longest_sitter() -> int:
	var best := 0
	var bt := -1.0
	for pid in sit_time:
		if sit_time[pid] > bt and game.players_by_peer.has(pid):
			bt = sit_time[pid]
			best = pid
	return best


func _score(seated: Array) -> void:
	for pid in seated:
		add_points(pid, 1)
		seated_total[pid] = seated_total.get(pid, 0) + 1


func _knock_out(pid: int) -> void:
	alive.erase(pid)
	var p = game.players_by_peer.get(pid)
	if p != null:
		p.eliminated = true
	if not _first_out_done:
		_first_out_done = true
		first_out[pid] = first_out.get(pid, 0) + 1


func _reveal_end() -> void:
	for pid in seat_of.keys():
		_unseat(pid, 0, true)
	if pending_win != null:
		_finish(pending_win)
		return
	_manage_chairs()
	_start_music()


func _finish(ids: Array) -> void:
	_set_radio(0)
	for pid in seat_of.keys():
		_unseat(pid)
	stage = "done"
	if Net.lab in ["lc_small", "lc_round12", "lc_three", "lc_overtime", "lc_big"]:
		_lab_round_over(ids)
	end_round(ids)


## The buzzer with 2+ level on seats: LAST CALL. Everyone else is out, every chair but one is folded, the
## music plays a moment and stops: whoever's in the last chair at the bell takes it. (Nobody sat: it goes
## again, and the machine's 20 s cap picks whoever's nearest the chair.)
func overtime_begin(tied: Array) -> bool:
	_ot_rounds += 1
	for pid in seat_of.keys():
		_unseat(pid)
	for pid in alive.duplicate():
		if not tied.has(pid):
			_knock_out(pid)
	alive = tied.duplicate()
	small_mode = false
	pending_win = null
	_dog_gone()
	_prune_chairs()
	var keep = null
	for c in chairs:
		if keep == null or _flat(c.global_position, Vector3.ZERO) < _flat(keep.global_position, Vector3.ZERO):
			keep = c
	for c in chairs.duplicate():
		if c != keep:
			chairs.erase(c)
			game.despawn(c.eid)
	if keep == null:
		_spawn_chair(Vector3(ring_radius(1), 0.1, 0), PI * 0.5)
	_upright_all()
	stage = "music"
	stage_t = randf_range(OT_MUSIC.x, OT_MUSIC.y)
	next_fake = false
	_set_radio(1)
	return true


func overtime_center() -> Vector3:
	_prune_chairs()
	return chairs[0].global_position if not chairs.is_empty() else Vector3.ZERO


## Someone left mid-round: resize the chairs to the players still in (during the music; a stop already
## called plays out with what's there).
func recompute_target() -> void:
	_prune()
	if stage == "music" and pending_win == null and not overtime:
		_manage_chairs()


func end_round(winners: Array) -> void:
	if phase == "play":
		_ended_in_ot = overtime
		_ot_len = overtime_t if overtime else 0.0
		# Overtime knock-outs can let round_mode end the round (one tied player left) before _finish runs:
		# the labs still need their report.
		if stage != "done" and Net.lab in ["lc_small", "lc_round12", "lc_three", "lc_overtime", "lc_big"]:
			stage = "done"
			_lab_round_over(winners)
	super.end_round(winners)


func timeout_winners() -> Array:
	var pool: Array = []
	for pid in alive:
		if game.players_by_peer.has(pid):
			pool.append(pid)
	var best := 0.0
	for pid in pool:
		best = maxf(best, round_points.get(pid, 0.0))
	if best <= 0.0:
		return pool
	return pool.filter(func(pid): return round_points.get(pid, 0.0) == best)


func _round_result_text() -> String:
	if _last_winners.size() == 1 and not small_mode:
		return "%s WINS THE LAST SEAT" % pname_of(_last_winners[0])
	return super._round_result_text()


# ------------------------------------------------------------------ chairs

func _prune_chairs() -> void:
	chairs = chairs.filter(func(c): return is_instance_valid(c))


func _manage_chairs() -> void:
	_prune_chairs()
	var w := _wanted()
	if chairs.size() > w:
		var free: Array = chairs.filter(func(c): return not sitter_of.has(c.eid))
		free.sort_custom(func(a, b): return _flat(a.global_position, Vector3.ZERO) > _flat(b.global_position, Vector3.ZERO))
		var n := mini(chairs.size() - w, free.size())
		for i in n:
			game.fx("poof", free[i].global_position + Vector3.UP * 0.4, 0.6)
			chairs.erase(free[i])
			game.despawn(free[i].eid)

	elif chairs.size() < w:
		var n := mini(REFILL_MAX if _nobody == 0 else w, w - chairs.size())   # a stop with no chairs at all: refill fully
		_nobody = 0
		for i in n:
			_lob_chair()
		_lobs += n


## Mrs. Okafor next door lobs a chair over the fence toward the patio.
func _lob_chair() -> void:
	var t := randf_range(-6.0, 6.0)
	var e := YARD - 0.7
	var starts := [Vector3(t, 2.6, -e), Vector3(-e, 2.6, t), Vector3(e, 2.6, t), Vector3(t, 2.6, e)]
	var p: Vector3 = starts[randi() % starts.size()]
	var land := Vector3(randf_range(-2.8, 2.8), 0, randf_range(-2.8, 2.8))
	var fl := Vector3(land.x - p.x, 0, land.z - p.z)
	_spawn_chair(p, randf() * TAU, fl / 1.1 + Vector3.UP * 3.0)
	game.fx("poof", p, 0.6)


func _upright_all() -> void:
	for c in chairs:
		if not is_instance_valid(c) or _upright(c) or sitter_of.has(c.eid) or int(c.get_meta("grabbers", 0)) > 0:
			continue
		var f: Vector3 = -c.global_basis.z
		f.y = 0.0
		if f.length() < 0.2:
			f = c.global_basis.y
			f.y = 0.0
		var yaw := atan2(-f.x, -f.z) if f.length() > 0.01 else 0.0
		var pos: Vector3 = c.global_position
		c.global_transform = Transform3D(Basis(Vector3.UP, yaw), Vector3(pos.x, 0.1, pos.z))
		c.linear_velocity = Vector3.ZERO
		c.angular_velocity = Vector3.ZERO
		c.last_v = Vector3.ZERO
		game.fx("poof", Vector3(pos.x, 0.5, pos.z), 0.4)


# ------------------------------------------------------------------ sitting

func _prune() -> void:
	_prune_chairs()
	for pid in alive.duplicate():
		if not game.players_by_peer.has(pid):
			alive.erase(pid)
	for pid in seat_of.keys():
		if not game.players_by_peer.has(pid) or not is_instance_valid(seat_of[pid]):
			_unseat(pid)
	if not small_mode and not _lab_hold and stage != "pre" and pending_win == null and alive.size() <= 1:
		_finish(alive.duplicate())


func _inputs_tick() -> void:
	var tries: Array = []
	for p in players():
		var pid: int = p.peer_id
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		var pr: int = b & ~int(prev_b.get(pid, 0))
		prev_b[pid] = b
		if seat_of.has(pid):
			if pr & 1:
				_unseat(pid)   # {jump} stands up
			elif (pr & 4) and p.knocked > 0.0 and p.slap_cd <= 0.0:
				p._slap()      # slap back at whoever holds you (player.gd blocks slaps while held)
		elif (pr & 8) and (stage == "hush" or stage == "fake" or stage == "sit"):
			tries.append(pid)
	if not tries.is_empty():
		_try_sits(tries)


func _free_chair_near(pos: Vector3, r: float):
	var best = null
	var bd := r
	for c in chairs:
		if not is_instance_valid(c) or sitter_of.has(c.eid) or not _upright(c):
			continue
		var d := _flat(pos, _seat_pt(c))
		if d < bd:
			bd = d
			best = c
	return best


func _try_sits(pids: Array) -> void:
	var tries: Array = []
	for pid in pids:
		var p = game.players_by_peer.get(pid)
		if p == null or seat_of.has(pid) or not alive.has(pid) or p.knocked > 0.0 or p.grab_target != null:
			continue
		var c = _free_chair_near(p.global_position, SIT_R)
		if c != null:
			tries.append([_flat(p.global_position, _seat_pt(c)), p, c])
	tries.sort_custom(func(a, b): return a[0] < b[0])
	for t in tries:
		var p = t[1]
		var c = t[2]
		if sitter_of.has(c.eid):
			continue
		if stage == "fake":
			_jump_gun(p)
		else:
			_seat(p, c)


func _seat(p, c) -> void:
	if dog_chair == c and dog_state == "drag":
		_dog_flee()
	for s in _sep.duplicate():
		if s[0] == p and s[1] == c:
			_sep.erase(s)
	var pid: int = p.peer_id
	p.global_position = _seat_pt(c)
	p.linear_velocity = c.linear_velocity
	p.angular_velocity = Vector3.ZERO
	p.add_collision_exception_with(c)
	c.add_collision_exception_with(p)
	c.state = 1
	seat_of[pid] = c
	sitter_of[c.eid] = pid
	slap_log.erase(pid)
	held_since.erase(pid)
	holder_of.erase(pid)
	game.fx("poof", p.global_position, 0.3)


func _unseat(pid: int, credit := 0, hop := false) -> void:
	var c = seat_of.get(pid)
	seat_of.erase(pid)
	held_since.erase(pid)
	holder_of.erase(pid)
	slap_log.erase(pid)
	var p = game.players_by_peer.get(pid)
	if c != null and is_instance_valid(c):
		sitter_of.erase(c.eid)
		c.state = 0
		if p != null:
			_sep.append([p, c])   # drop the collision exception once they're apart
			if hop:
				var f: Vector3 = -c.global_basis.z
				f.y = 0.0
				p.apply_central_impulse((Vector3.UP * 3.0 + f.normalized() * 2.0) * p.mass)
	if credit != 0 and credit != pid:
		steals[credit] = steals.get(credit, 0) + 1
		var q = game.players_by_peer.get(credit)
		if q != null and q.eliminated:
			heckle_steals[credit] = heckle_steals.get(credit, 0) + 1


func _sep_tick() -> void:
	for s in _sep.duplicate():
		var p = s[0]
		var c = s[1]
		if not is_instance_valid(p) or not is_instance_valid(c):
			_sep.erase(s)
			continue
		if seat_of.get(p.peer_id) == c:
			continue
		if _flat(p.global_position, _seat_pt(c)) > 0.9 or p.global_position.y - c.global_position.y > 1.6:
			p.remove_collision_exception_with(c)
			c.remove_collision_exception_with(p)
			_sep.erase(s)


func _drop_all_exceptions() -> void:
	for s in _sep:
		if is_instance_valid(s[0]) and is_instance_valid(s[1]):
			s[0].remove_collision_exception_with(s[1])
			s[1].remove_collision_exception_with(s[0])
	_sep.clear()


func _culprit(pid: int, c) -> int:
	if holder_of.has(pid):
		return holder_of[pid]
	for q in players():
		if q.grab_target == c:
			return q.peer_id
	var ls = last_slapper.get(pid)
	if ls != null and _now - float(ls[1]) < 1.0:
		return int(ls[0])
	return 0


## Holding on: a spring pulls each sitter to their seat (player only), limited to GRIP_N.
func _seat_tick() -> void:
	for pid in seat_of.keys():
		var p = game.players_by_peer.get(pid)
		var c = seat_of[pid]
		if p == null or not is_instance_valid(c):
			_unseat(pid)
			continue
		# Throw guard: grab-then-throw at once doesn't skip the tug.
		if p.knocked >= 1.2:
			var hs: float = held_since.get(pid, -1.0)
			if hs < 0.0 or _now - hs < TUG_MIN:
				p.linear_velocity = c.linear_velocity
				p.knocked = 0.0
				game.announce("%s holds on!" % pname_of(pid))
				if Net.lab == "lc_tug":
					lab_m["_guard"] = int(lab_m.get("_guard", 0)) + 1
			else:
				_unseat(pid, int(holder_of.get(pid, 0)))
				continue
		if c.global_basis.y.dot(Vector3.UP) < 0.6:
			_unseat(pid, _culprit(pid, c))
			continue
		var tgt: Vector3 = _seat_pt(c)
		if p.global_position.distance_to(tgt) > UNSEAT_DIST:
			_unseat(pid, _culprit(pid, c))
			continue
		if _calm.has(c.eid):
			c.linear_velocity *= 0.2
			c.angular_velocity *= 0.2
			_calm[c.eid] -= 1
			if _calm[c.eid] <= 0:
				_calm.erase(c.eid)
		# Someone else is yanking the chair: your own feet stop helping you follow it.
		if int(c.get_meta("grabbers", 0)) > 0:
			p.knocked = maxf(p.knocked, 0.1)
		var grip: float = GRIP_N * p.strength() / PLAYER_STRENGTH
		for q in players():
			if q.eliminated and q.grab_target == p:
				grip += q.strength() * HECKLER_PULL   # hecklers only pull at part strength on a sitter
		var f: Vector3 = (tgt - p.global_position) * K_SEAT * p.mass - (p.linear_velocity - c.linear_velocity) * D_SEAT * p.mass
		p.apply_central_force(f.limit_length(grip))
		var fw: Vector3 = -c.global_basis.z
		fw.y = 0.0
		if fw.length() > 0.1:
			p.facing = fw.normalized()
	# who is holding which sitter (for the throw guard and credit)
	var holders := {}
	for q in players():
		var t = q.grab_target
		if t != null and is_instance_valid(t) and t.has_meta("is_player") and not holders.has(t.peer_id):
			holders[t.peer_id] = q.peer_id
	for pid in seat_of.keys():
		if holders.has(pid):
			if not held_since.has(pid):
				held_since[pid] = _now
			holder_of[pid] = holders[pid]
		else:
			held_since.erase(pid)
			holder_of.erase(pid)


## One slap only wobbles a sitter; three fast ones knock them off.
func on_slap(a, b) -> void:
	var pid: int = b.peer_id
	last_slapper[pid] = [a.peer_id, _now]
	if not seat_of.has(pid):
		return
	var c = seat_of[pid]
	var hits: Array = slap_log.get(pid, [])
	hits = hits.filter(func(t): return _now - float(t) < SLAP_WINDOW)
	hits.append(_now)
	slap_log[pid] = hits
	if hits.size() >= SLAPS_TO_UNSEAT:
		_unseat(pid, a.peer_id)
		return
	b.linear_velocity = c.linear_velocity + (b.linear_velocity - c.linear_velocity) * 0.2
	b.knocked = 0.0
	c.linear_velocity *= 0.2
	c.angular_velocity *= 0.2
	_calm[c.eid] = 2
	game.fx("poof", b.global_position, 0.3)


func _jump_gun(p) -> void:
	var r := Vector2.from_angle(randf() * TAU) * 2.0
	p.apply_central_impulse((Vector3.UP * 5.0 + Vector3(r.x, 0, r.y)) * p.mass)
	p.knock(1.0)
	game.fx("poof", p.global_position, 0.5)
	game.announce("%s: TOO SOON!" % pname_of(p.peer_id).to_upper())
	jumped_gun[p.peer_id] = jumped_gun.get(p.peer_id, 0) + 1


# ------------------------------------------------------------------ hecklers, fence, joins

func _hecklers_tick() -> void:
	if stage != "hush" and stage != "fake" and stage != "sit":
		return
	for p in players():
		if p.eliminated and p.grab_target != null and chairs.has(p.grab_target):
			p.knock(0.3)
			if not _hands_off_said:
				_hands_off_said = true
				game.announce("HANDS OFF!")


func _bounds_tick() -> void:
	for c in chairs.duplicate():
		if not is_instance_valid(c) or not _outside(c.global_position):
			continue
		if sitter_of.has(c.eid):
			_unseat(sitter_of[c.eid])
		var who: int = int(c.get_meta("last_toucher", 0))
		if who != 0 and game.players_by_peer.has(who):
			fence_throws[who] = fence_throws.get(who, 0) + 1
		game.announce("CHAIR LOST!")
		chairs.erase(c)
		game.despawn(c.eid)
	for p in players():
		if _outside(p.global_position):
			_back_in(p)


func _back_in(p) -> void:
	if seat_of.has(p.peer_id):
		_unseat(p.peer_id)
	var c := maxi(chairs.size(), 1)
	var a := randf() * TAU
	respawn(p, Vector3(cos(a), 0, sin(a)) * (ring_radius(c) + 3.0) + Vector3.UP * 1.5)


func on_player_fell(p) -> void:
	_back_in(p)


func on_player_spawned(p) -> void:
	if phase == "play" and stage != "pre" and stage != "done":
		p.eliminated = true   # joined mid-round: heckle until the next round (the machine benches them too)


# ------------------------------------------------------------------ Biscuit

func _dog_start() -> void:
	if dog != null or chairs.size() < 1:
		return
	dog = game.spawn("prop", Transform3D(Basis(), DOG_HOME + Vector3(0, 0.05, 0.3)), DOG.duplicate(true))
	dog.set_meta("last_toucher", 0)
	dog_state = "run"
	dog_chair = null
	dog_life = 0.0
	dog_runs += 1


func _dog_gone() -> void:
	if dog != null and is_instance_valid(dog):
		game.despawn(dog.eid)
	dog = null
	dog_state = ""
	dog_chair = null


func _dog_flee() -> void:
	if dog == null or not is_instance_valid(dog):
		return
	dog_state = "flee"
	dog_chair = null
	dog_life = minf(dog_life, 30.0)
	game.fx("poof", dog.global_position + Vector3.UP * 0.4, 0.4)
	if not Net.dedicated:
		Audio.at("oof", dog.global_position, 0.6, 1.8)


func _dog_steer(want: Vector3, face: Vector3) -> void:
	var hv := Vector3(dog.linear_velocity.x, 0, dog.linear_velocity.z)
	dog.apply_central_force((want - hv) * 6.0 * dog.mass)
	face.y = 0.0
	var fwd: Vector3 = -dog.global_basis.z
	fwd.y = 0.0
	if face.length() > 0.05 and fwd.length() > 0.05:
		var err := fwd.normalized().signed_angle_to(face.normalized(), Vector3.UP)
		dog.angular_velocity = Vector3(0, clampf(err * 10.0, -12.0, 12.0), 0)


func _dog_tick(dt: float) -> void:
	if dog == null:
		return
	if not is_instance_valid(dog):
		dog = null
		return
	dog_life += dt
	var pos: Vector3 = dog.global_position
	if _outside(pos):
		game.announce("Biscuit went to visit the neighbours")
		_dog_gone()
		return
	var grabbed := int(dog.get_meta("grabbers", 0)) > 0
	var touched := grabbed or int(dog.get_meta("last_toucher", 0)) != 0
	var home := Vector3(DOG_HOME.x - pos.x, 0, DOG_HOME.z - pos.z)
	match dog_state:
		"run":
			if touched:
				_dog_flee()
				return
			if dog_chair == null or not is_instance_valid(dog_chair) or sitter_of.has(dog_chair.eid) or not _upright(dog_chair):
				dog_chair = _free_chair_near(pos, 99.0)
			if dog_chair == null or dog_life > 8.0:
				_dog_flee()
				return
			var to: Vector3 = dog_chair.global_position - pos
			to.y = 0.0
			_dog_steer(to.normalized() * DOG_SPEED, to)
			if to.length() < 0.9:
				dog_state = "drag"
				game.announce("Biscuit stole a chair!", true)
		"drag":
			if touched:
				if grabbed:
					var who: int = int(dog.get_meta("last_toucher", 0))
					if who != 0:
						dog_grabs[who] = dog_grabs.get(who, 0) + 1
				_dog_flee()
				return
			if dog_chair == null or not is_instance_valid(dog_chair) or sitter_of.has(dog_chair.eid):
				_dog_flee()
				return
			var to_c: Vector3 = dog_chair.global_position - pos
			to_c.y = 0.0
			var fwd := to_c.normalized() if to_c.length() > 0.05 else Vector3.FORWARD
			var mouth := pos + fwd * 0.55 + Vector3.UP * 0.35
			var cp: Vector3 = dog_chair.global_position + Vector3.UP * 0.3
			if mouth.distance_to(cp) > 1.2:
				_dog_flee()
				return
			var want := mouth + fwd * 0.35 + Vector3.DOWN * 0.05
			var f: Vector3 = (want - cp) * 40.0 * dog_chair.mass - (dog_chair.linear_velocity - dog.linear_velocity) * 6.0 * dog_chair.mass
			f = f.limit_length(250.0)
			dog_chair.apply_central_force(f)
			dog.apply_central_force(-f * 0.5)
			_dog_steer(home.normalized() * DOG_DRAG_SPEED, to_c)   # walks home backwards, tugging
			if home.length() < 1.0 or dog_life > 20.0:
				game.announce("Biscuit buried a chair!")
				game.fx("poof", dog_chair.global_position + Vector3.UP * 0.4, 0.8)
				if Net.lab == "lc_twists":
					lab_m["_buried"] = true
				chairs.erase(dog_chair)
				game.despawn(dog_chair.eid)
				_dog_gone()
		"flee":
			_dog_steer(home.normalized() * DOG_SPEED, home)
			if (home.length() < 1.0 and not grabbed) or dog_life > 30.0:
				_dog_gone()


# ------------------------------------------------------------------ client: radio, prompts

func _process(_dt: float) -> void:
	if Net.dedicated or game == null:
		return
	if _radio_cl == null or not is_instance_valid(_radio_cl):
		_radio_cl = null
		for e in game.entities.values():
			if is_instance_valid(e) and not e.has_meta("is_player") and e.get("pname") == "Radio":
				_radio_cl = e
				break
		if _radio_cl == null:
			return
	var st: int = int(_radio_cl.net_flags) >> 8
	if st == _shown_radio:
		return
	var was := _shown_radio
	_shown_radio = st
	if st == 1:
		Audio.music("")
		Audio.music("lawn_chairs")   # its own track (audio/music.txt), from a random point every stop
	elif was != -1:
		Audio.music("")
		if was == 1:
			Audio.ui("click")
	if _notes != null:
		_notes.visible = st == 1


func prompt_for(player) -> String:
	if int(player.net_flags) & 8:
		return "OUT    {grab} grab    {slap} slap / throw"
	var pos: Vector3 = player.global_position
	var near_free = null
	var near_occ = null
	var dog_near := false
	for e in game.entities.values():
		if not is_instance_valid(e) or e.has_meta("is_player"):
			continue
		var nm = e.get("pname")
		if nm == "Biscuit" and e.global_position.distance_to(pos) < 2.0:
			dog_near = true
		if nm != "Chair":
			continue
		var sp: Vector3 = e.to_global(SEAT_LOCAL)
		var occ := (int(e.net_flags) >> 8) == 1
		if occ and pos.distance_to(sp) < 0.5:
			return "={slap} slap    {jump} stand up"
		if _flat(pos, sp) < SIT_R:
			if occ:
				near_occ = e
			elif _upright(e):
				near_free = e
	if int(player.net_flags) & 1:
		return ""
	if near_free != null:
		match _shown_radio:
			1:
				return ""
			2:
				return "{use} sit?"
			3:
				return "{use} SIT!"
	if near_occ != null and (_shown_radio == 2 or _shown_radio == 3):
		return "hold {grab} drag"
	if dog_near:
		return "{grab} BISCUIT"
	return ""


# ------------------------------------------------------------------ HUD, results

## Only what you need now: the score in the 2-player points mode. The radio, the chairs and the SIT!/OUT
## calls in the middle of the screen say the rest.
func round_lines() -> Array:
	if not small_mode or phase != "play" or stage == "pre":
		return []
	var parts: Array = []
	for pid in everyone():
		var p = game.players_by_peer.get(pid)
		parts.append("%s %d" % [str(p.pname) if p != null else pname_of(pid), int(round_points.get(pid, 0))])
	return ["  ·  ".join(PackedStringArray(parts)) + "  (to %d)" % POINTS_TO_WIN]


func hud() -> Dictionary:
	var h := super.hud()
	h["timer"] = -1.0   # the clock is only a safety cap; the stops are the clock
	if phase == "play":
		if stage == "sit":
			h["center"] = "SIT!  %.1f" % maxf(stage_t, 0.0)
		elif stage == "reveal":
			h["center"] = reveal_text
	return h


func extra_results() -> Array:
	var lines: Array = []
	award(lines, seated_total, "Musical Genius: %s (%d stops seated)", "fame")
	award(lines, steals, "Chair Thief: %s (%d steals)", "fame")
	award(lines, fence_throws, "Over the Fence: %s (%d chairs)", "fame")
	award(lines, heckle_steals, "Heckler of the Year: %s (%d people ruined)", "fame")
	award(lines, dog_grabs, "Biscuit's Rival: %s (%d dog grabs)", "fame")
	award(lines, jumped_gun, "Jumped the Gun: %s (%d fake-outs)", "shame")
	award(lines, first_out, "First One Out: %s (%d rounds)", "shame")
	return lines


# ------------------------------------------------------------------ bots

var _bm := {}   # bot memory


## Bots stroll around the chairs in an evenly spaced, slowly turning ring (a herd would plough the chairs).
func _ring_walk(pid: int, pos: Vector3) -> Vector3:
	var ids := everyone()
	ids.sort()
	var slot := TAU * ids.find(pid) / maxf(ids.size(), 1.0) + _now * 0.45
	var r := ring_radius(maxi(chairs.size(), 1)) + 1.5
	var want := Vector3(cos(slot), 0, sin(slot)) * r
	var th := atan2(pos.z, pos.x)
	if Vector2(pos.x, pos.z).length() > r - 0.8 and absf(angle_difference(th, slot)) > 0.5:
		var step := th + clampf(angle_difference(th, slot), -0.6, 0.6)   # go around, not through the chairs
		want = Vector3(cos(step), 0, sin(step)) * r
	return want


func _nearest_sitter(p):
	var best = null
	var bd := 1e9
	for pid in seat_of:
		if pid == p.peer_id:
			continue
		var q = game.players_by_peer.get(pid)
		if q == null:
			continue
		var d: float = q.global_position.distance_to(p.global_position)
		if d < bd:
			bd = d
			best = q
	return best


## Grab the nearest sitter and walk away from their chair. Returns [target, buttons, aim].
func _bot_tug(p, mem: Dictionary, t: float) -> Array:
	var pos: Vector3 = p.global_position
	if t < float(mem.get("cool", 0.0)):
		return [pos, 0, Vector3.ZERO]
	var gt = p.grab_target
	if gt != null and is_instance_valid(gt) and not gt.has_meta("is_player") and not (chairs.has(gt) and sitter_of.has(gt.eid)):
		mem["cool"] = t + 0.3   # grabbed an empty chair or junk by mistake: let go
		return [pos, 0, Vector3.ZERO]
	if gt != null and is_instance_valid(gt) and gt.has_meta("is_player") and not seat_of.has(gt.peer_id) and alive.has(p.peer_id):
		mem.erase("grab_t")
		mem["cool"] = t + 0.1   # dragged them off: let go and take the seat (it stays empty otherwise)
		return [pos, 0, Vector3.ZERO]
	if gt != null and is_instance_valid(gt):
		if not mem.has("grab_t"):
			mem["grab_t"] = t
		if t - float(mem["grab_t"]) > 2.5:
			mem.erase("grab_t")
			mem["cool"] = t + 0.5
			return [pos, 0, Vector3.ZERO]
		var anchor: Vector3 = gt.global_position
		if gt.has_meta("is_player") and seat_of.has(gt.peer_id):
			anchor = seat_of[gt.peer_id].global_position
		var away := Vector3(pos.x - anchor.x, 0, pos.z - anchor.z)
		return [pos + away.normalized() * 2.0, 2, gt.global_position - pos]
	mem.erase("grab_t")
	var s = _nearest_sitter(p)
	if s == null:
		return [_ring_walk(p.peer_id, pos), 0, Vector3.ZERO]
	var to: Vector3 = s.global_position - pos
	return [s.global_position, 2 if _flat(pos, s.global_position) < 1.6 else 0, to]


var _assign := {}
var _assign_frame := -1


## Spread the bots over the free chairs (closest pairs first), so they don't all pile onto one.
func _bot_chair(pid: int):
	var fr := Engine.get_physics_frames()
	if fr != _assign_frame:
		_assign_frame = fr
		_assign.clear()
		var pairs: Array = []
		for pp in players():
			if not alive.has(pp.peer_id) or seat_of.has(pp.peer_id):
				continue
			for c in chairs:
				if is_instance_valid(c) and not sitter_of.has(c.eid) and _upright(c):
					pairs.append([_flat(pp.global_position, _seat_pt(c)), pp.peer_id, c])
		pairs.sort_custom(func(a, b): return a[0] < b[0])
		var used := {}
		for pr in pairs:
			if not _assign.has(pr[1]) and not used.has(pr[2]):
				_assign[pr[1]] = pr[2]
				used[pr[2]] = true
	var c = _assign.get(pid)
	return c if c != null and is_instance_valid(c) else null


const BotBrain = preload("res://scripts/bot_brain.gd")   # per-bot skill (docs/designs/bots.md)


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null:
		return {}
	var mem: Dictionary = _bm.get(pid, {})
	_bm[pid] = mem
	var pos: Vector3 = p.global_position
	var use_bit := 8 if fmod(t * 5.0 + pid, 1.0) < 0.5 else 0
	var slap_bit := 4 if fmod(t * 3.0 + pid * 0.37, 1.0) < 0.5 else 0
	var target := pos
	var b := 0
	var aim := Vector3.ZERO
	var aim_up := 0.0
	var stop_stage := stage == "hush" or stage == "fake" or stage == "sit"
	if seat_of.has(pid):
		var h = game.players_by_peer.get(holder_of.get(pid, 0))
		if h != null:
			aim = h.global_position - pos
			b |= slap_bit
	elif stage == "pre" or stage == "reveal" or stage == "done" or stage == "lab":
		target = _ring_walk(pid, pos)
	elif alive.has(pid):
		# per stop: a sloppy bot may bite on a fake / jump the hush; and SIT is heard after a reaction time
		if int(mem.get("stop_id", -1)) != _music_id:
			mem["stop_id"] = _music_id
			mem["bites"] = Net.lab == "" and randf() < (1.0 - BotBrain.skill(pid)) * 0.35
			mem.erase("sit_t")
		if stage == "sit" and not mem.has("sit_t"):
			mem["sit_t"] = t + (BotBrain.reaction(pid) if Net.lab == "" else 0.0)
		var impulsive: bool = pid == 900 or pid == 910 or bool(mem.get("bites", false))
		var heard: bool = stage == "sit" and t >= float(mem.get("sit_t", 0.0))
		if stage == "music" or (not heard and not impulsive):
			target = _ring_walk(pid, pos)
		else:
			var c = _bot_chair(pid)
			if c != null and p.grab_target == null:
				target = _seat_pt(c)
				aim = target - pos
				if _flat(pos, target) < 1.2:
					b |= use_bit
			else:
				var r := _bot_tug(p, mem, t)
				target = r[0]
				b |= int(r[1])
				aim = r[2]
	elif stop_stage:
		var r := _bot_tug(p, mem, t)
		target = r[0]
		b |= int(r[1])
		aim = r[2]
	else:
		# heckler during the music: sometimes carry a chair to the fence and throw it over
		if int(mem.get("mid", -1)) != _music_id:
			mem["mid"] = _music_id
			mem["throw"] = randf() < 0.3
		target = _ring_walk(pid, pos)
		if mem.get("throw", false):
			var gt = p.grab_target
			if gt != null and chairs.has(gt):
				var fence := Vector3(signf(pos.x) * YARD, 0, pos.z) if absf(pos.x) > absf(pos.z) else Vector3(pos.x, 0, signf(pos.z) * YARD)
				target = fence
				aim = fence - pos
				b |= 2
				if _flat(pos, fence) < 1.8:
					# a well judged wind-up (a tap only tosses it 3 m now): land it past the fence
					p.throw_at(fence + (fence - Vector3(pos.x, 0, pos.z)).normalized() * 3.0)
					mem["throw"] = false
			else:
				var c = _free_chair_near(pos, 99.0)
				if c != null:
					target = c.global_position
					aim = target - pos
					if _flat(pos, target) < 1.4:
						b |= 2
	var to := Vector3(target.x - pos.x, 0, target.z - pos.z)
	var m := Vector2(to.x, to.z)
	m = Vector2.ZERO if m.length() < 0.3 else m.limit_length(1.0)
	var af := Vector3(aim.x, 0, aim.z)
	if af.length() < 0.05:
		af = Vector3(m.x, 0, m.y)
	if af.length() < 0.05:
		af = Vector3(0, 0, -1)
	var a := af.normalized() + Vector3.UP * aim_up
	return {"m": m, "r": m, "a": a.normalized(), "b": b}


# ------------------------------------------------------------------ labs (tools/check_game.sh)

var _lab_hold := false
var _shot: bool = Array(OS.get_cmdline_user_args()).any(func(a): return str(a).begins_with("--screenshot"))
var _lab_bots: Array = []
var _li := {}        # lab inputs: peer -> input
var _ls := 0         # lab step
var _lt := 0.0       # time in step
var _l := {}         # lab scratch
var _lab_chair = null


func _lab_setup() -> void:
	var n := {"lc_sit": 1, "lc_tug": 3, "lc_twists": 3, "lc_small": 1, "lc_round12": 11, "lc_three": 2, "lc_check": 2,
		"lc_overtime": 3, "lc_big": 15}.get(Net.lab, 0) as int
	for k in n:
		var pid := 910 + k
		game.spawn("player", Vector3(-4 + k * 0.9, 1.0, 6.5), {"peer": pid, "name": "Bot%d" % k, "color": Color.from_hsv(k * 0.09, 0.6, 0.9)})
		_lab_bots.append(pid)
	_lab_hold = Net.lab in ["lc_sit", "lc_tug", "lc_twists", "lc_check"]
	if Net.lab == "lc_overtime":
		round_time = 5.0   # the buzzer before the first stop: four players level on 0


func _lab_force(st: String) -> void:
	stage = st
	stage_t = 999.0
	_set_radio({"music": 1, "hush": 2, "fake": 2, "sit": 3}.get(st, 0))


func _lab_p(k: int):
	return game.players_by_peer.get(910 + k)


func _go(p, target: Vector3, b: int, aim := Vector3.ZERO, stop := 0.3) -> Dictionary:
	var to := Vector3(target.x - p.global_position.x, 0, target.z - p.global_position.z)
	var m := Vector2(to.x, to.z)
	m = Vector2.ZERO if m.length() < stop else m.limit_length(1.0)
	var a := aim if aim != Vector3.ZERO else Vector3(to.x, 0, to.z)
	if a.length() < 0.05:
		a = Vector3(0, 0, -1)
	return {"m": m, "r": m, "a": a.normalized(), "b": b}


func _next(reset_inputs := true) -> void:
	_ls += 1
	_lt = 0.0
	if reset_inputs:
		for pid in _li:
			_li[pid] = {}


func _lab_chair_at(pos: Vector3, yaw: float):
	_spawn_ring(0)
	return _spawn_chair(pos, yaw)


func _reseat(p, c, pos: Vector3, yaw: float) -> void:
	if seat_of.has(p.peer_id):
		_unseat(p.peer_id)
	_drop_all_exceptions()
	c.global_transform = Transform3D(Basis(Vector3.UP, yaw), pos)
	c.linear_velocity = Vector3.ZERO
	c.angular_velocity = Vector3.ZERO
	p.knocked = 0.0
	_seat(p, c)


func _lab(dt: float) -> void:
	_lt += dt
	match Net.lab:
		"lc_sit":
			_lab_sit()
		"lc_tug":
			_lab_tug()
		"lc_twists":
			_lab_twists()
		"lc_check":
			_lab_check()
		"lc_small", "lc_round12", "lc_three", "lc_overtime", "lc_big":
			for p in players():
				_li[p.peer_id] = bot_input(p.peer_id, _now)
			lab_m["max_chairs"] = maxi(int(lab_m.get("max_chairs", 0)), chairs.size())
			if _now > 200.0:
				lab_m["result"] = "FAIL: the round never ended"
				lab_report()
	for pid in _li:
		game.inputs[pid] = _li[pid]


func _park_host() -> void:
	var h = game.players_by_peer.get(1)
	if h != null:
		respawn(h, Vector3(7, 1.2, 7))
	_li[1] = {}


## lc_sit: Use during the music doesn't sit; Use during SIT! does, quickly.
func _lab_sit() -> void:
	var a = _lab_p(0)
	match _ls:
		0:
			_park_host()
			_lab_chair = _lab_chair_at(Vector3(0, 0.1, 3), PI)   # front faces +Z
			_spawn_chair(Vector3(-3, 0.1, 0), 0.0)
			_spawn_chair(Vector3(3, 0.1, 0), 0.0)
			respawn(a, Vector3(0, 1.2, 4.6))
			_lab_force("music")
			_next()
		1:
			_li[a.peer_id] = _go(a, _seat_pt(_lab_chair), 8 if fmod(_lt * 5.0, 1.0) < 0.5 else 0)
			if _lt > 1.5:
				lab_m["refused_in_music"] = not seat_of.has(a.peer_id)
				respawn(a, Vector3(0, 1.2, 5.5))
				_next()
		2:
			if _lt > 0.5:
				_lab_force("sit")
				_l["t0"] = _now
				_next()
		3:
			_li[a.peer_id] = _go(a, _seat_pt(_lab_chair), 8 if fmod(_lt * 5.0, 1.0) < 0.5 else 0)
			if seat_of.has(a.peer_id) or _lt > 4.0:
				lab_m["seated"] = seat_of.has(a.peer_id)
				lab_m["t_to_sit"] = _now - float(_l["t0"])
				var ok: bool = lab_m["refused_in_music"] and lab_m["seated"] and lab_m["t_to_sit"] < 2.5
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()


## lc_tug: one grab, two grabs, one slap, three slaps, a quick throw, a late throw.
func _lab_tug() -> void:
	var a = _lab_p(0)
	var b = _lab_p(1)
	var c = _lab_p(2)
	var cpos := Vector3(0, 0.1, 3)
	var spot := Vector3(0, 1.2, 4.4)
	var toward := Vector3(0, 0, -1)
	var away := Vector3(0, 0, 8)
	match _ls:
		0:
			_park_host()
			_lab_force("sit")
			_lab_chair = _lab_chair_at(cpos, PI)
			respawn(b, spot)
			respawn(c, Vector3(5, 1.2, 6))
			_next()
		1:
			if _lt > 0.4:
				_reseat(a, _lab_chair, cpos, PI)
				_next()
		2:   # one grabber hauls the sitter away
			if b.grab_target == a and not _l.has("g1"):
				_l["g1"] = _now
			_li[b.peer_id] = _go(b, away if _l.has("g1") else b.global_position, 2, toward)
			if not seat_of.has(a.peer_id) or _lt > 5.0:
				lab_m["one_grab_s"] = (_now - float(_l.get("g1", _now))) if not seat_of.has(a.peer_id) else 9.0
				respawn(b, spot + Vector3(-0.45, 0, 0))
				respawn(c, spot + Vector3(0.45, 0, 0))
				_next()
		3:
			if _lt > 0.4:
				_reseat(a, _lab_chair, cpos, PI)
				_next()
		4:   # two grabbers
			var both: bool = b.grab_target == a and c.grab_target == a
			if both and not _l.has("g2"):
				_l["g2"] = _now
			for q in [b, c]:
				_li[q.peer_id] = _go(q, away if _l.has("g2") else q.global_position, 2, a.global_position - q.global_position)
			if not seat_of.has(a.peer_id) or _lt > 5.0:
				lab_m["two_grab_s"] = (_now - float(_l.get("g2", _now))) if not seat_of.has(a.peer_id) else 9.0
				respawn(b, Vector3(0, 1.2, 4.0))
				respawn(c, Vector3(5, 1.2, 6))
				_next()
		5:
			if _lt > 0.5:
				_reseat(a, _lab_chair, cpos, PI)
				_next()
		6:   # one slap
			_li[b.peer_id] = _go(b, b.global_position, 4 if _lt > 0.1 and _lt < 0.15 else 0, toward)
			if _lt > 0.9:
				lab_m["slap1_seated"] = seat_of.has(a.peer_id)
				_next()
		7:
			if _lt > 0.3:
				respawn(b, Vector3(0, 1.2, 4.0))
				_reseat(a, _lab_chair, cpos, PI)
				_next()
		8:   # three fast slaps
			var k := int(_lt / 0.5)
			var on := k < 3 and fmod(_lt, 0.5) > 0.1 and fmod(_lt, 0.5) < 0.15
			_li[b.peer_id] = _go(b, b.global_position, 4 if on else 0, toward)
			if _lt > 1.9:
				lab_m["slap3_seated"] = seat_of.has(a.peer_id)
				respawn(b, spot)
				_next()
		9:
			if _lt > 0.5:
				_reseat(a, _lab_chair, cpos, PI)
				_next()
		10:  # grab and throw at once
			if b.grab_target == a and not _l.has("g3"):
				_l["g3"] = _now
			var thr: bool = _l.has("g3") and _now - float(_l["g3"]) > 0.15 and _now - float(_l["g3"]) < 0.2
			_li[b.peer_id] = _go(b, b.global_position, 2 | (4 if thr else 0), toward)
			if _l.has("g3") and _now - float(_l["g3"]) > 0.9:
				lab_m["quick_throw_blocked"] = seat_of.has(a.peer_id) and int(lab_m.get("_guard", 0)) > 0
				respawn(b, spot)
				_next()
			elif _lt > 4.0:
				lab_m["quick_throw_blocked"] = false
				_next()
		11:
			if _lt > 0.5:
				_reseat(a, _lab_chair, cpos, PI)
				_next()
		12:  # hold a full second, then throw
			if b.grab_target == a and not _l.has("g4"):
				_l["g4"] = _now
			var since := _now - float(_l.get("g4", _now))
			if _l.has("g4") and since > 1.0 and not _l.has("thrown"):
				_l["thrown"] = true
				lab_m["late_seated_before_throw"] = seat_of.has(a.peer_id)
			var thr2: bool = _l.has("g4") and since > 1.0 and since < 1.05
			_li[b.peer_id] = _go(b, b.global_position, 2 | (4 if thr2 else 0), toward)
			if (_l.has("g4") and since > 1.8) or _lt > 5.0:
				lab_m["late_throw_unseats"] = not seat_of.has(a.peer_id)
				var o: float = lab_m.get("one_grab_s", 9.0)
				var ok: bool = o >= 0.6 and o <= 2.0 and lab_m.get("two_grab_s", 9.0) < o * 0.6 and lab_m.get("slap1_seated", false) \
					and not lab_m.get("slap3_seated", true) and lab_m.get("quick_throw_blocked", false) and lab_m["late_throw_unseats"]
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()


## lc_twists: fence throw, refill, a fake stop, two dog runs.
func _lab_twists() -> void:
	var h = _lab_p(0)
	var g = _lab_p(1)
	var imp = _lab_p(2)
	match _ls:
		0:
			_park_host()
			_lab_force("music")
			_lab_chair = _lab_chair_at(Vector3(7.4, 0.1, 0), PI * 0.5)
			respawn(h, Vector3(6.3, 1.2, 0))
			respawn(g, Vector3(-3, 1.2, 6))
			respawn(imp, Vector3(3, 1.2, 6))
			_next()
		1:   # (a) carry the chair to the fence and throw it over
			var held: bool = h.grab_target == _lab_chair
			if held and not _l.has("held"):
				_l["held"] = _now
			# like a real player: hold {slap} about half a second to wind up, then let go
			var since: float = _now - float(_l["held"]) if _l.has("held") else 0.0
			var thr: bool = since > 0.4 and since < 0.75
			var aim := Vector3(1, 0.2, 0) if _l.has("held") else Vector3(1, 0, 0)
			_li[h.peer_id] = _go(h, h.global_position, 2 | (4 if thr else 0), aim)
			if not is_instance_valid(_lab_chair) or _lt > 4.0:
				lab_m["fence_despawned"] = not is_instance_valid(_lab_chair) and int(fence_throws.get(h.peer_id, 0)) > 0
				_next()
		2:   # (b) reveal with one chair too few: Mrs. Okafor refills
			alive = everyone()
			_spawn_ring(_wanted())
			var w := _wanted()
			var gone = chairs.pop_back()
			game.despawn(gone.eid)
			_manage_chairs()
			lab_m["_w"] = w
			_next()
		3:
			if _lt > 2.5:
				_prune_chairs()
				var inside := true
				for ch in chairs:
					inside = inside and not _outside(ch.global_position)
				lab_m["refilled"] = chairs.size() == int(lab_m["_w"]) and inside
				_upright_all()
				_next()
		4:   # (c) a fake stop with an impulsive bot
			var ch = _free_chair_near(Vector3.ZERO, 99.0)
			_l["fc"] = ch
			respawn(imp, _seat_pt(ch) + ch.global_basis.z * -0.9 + Vector3.UP * 0.3)
			_lab_force("fake")
			_next()
		5:
			_li[imp.peer_id] = _go(imp, _seat_pt(_l["fc"]), 8 if fmod(_lt * 5.0, 1.0) < 0.5 else 0)
			if _lt > 0.6:
				lab_m["gun_jumped"] = int(jumped_gun.get(imp.peer_id, 0)) > 0 and not seat_of.has(imp.peer_id)
				_li[imp.peer_id] = {}
				_lab_hold = false
				stage_t = 0.2
				_next(false)
		6:
			if stage == "music" or _lt > 2.0:
				lab_m["music_resumed"] = stage == "music" and radio.state == 1
				_lab_hold = true
				_lab_force("music")
				respawn(imp, Vector3(3, 1.2, 7))
				_next()
		7:   # (d) Biscuit with nobody near
			alive = everyone()
			_spawn_ring(_wanted())
			lab_m.erase("_buried")
			_dog_start()
			_l["d0"] = _now
			_next()
		8:
			if lab_m.get("_buried", false) or _lt > 15.0:
				lab_m["dog_took_chair"] = lab_m.get("_buried", false)
				lab_m["dog_s"] = _now - float(_l["d0"])
				_next()
		9:
			_dog_gone()
			if true:
				_spawn_ring(_wanted())
				_dog_start()
				_next()
		10:  # (e) grab Biscuit while he drags a chair
			if dog_state == "drag" and not _l.has("grab_on"):
				_l["grab_on"] = true
				var fwd: Vector3 = (dog_chair.global_position - dog.global_position)
				fwd.y = 0.0
				fwd = fwd.normalized()
				respawn(g, dog.global_position - fwd * 1.0 + Vector3.UP * 0.9)
				_l["gfwd"] = fwd
			if _l.has("grab_on") and is_instance_valid(dog):
				_li[g.peer_id] = _go(g, dog.global_position, 2, dog.global_position - g.global_position, 0.6)
			if (_l.has("grab_on") and (dog_state == "flee" or dog == null)) or _lt > 10.0:
				lab_m["dog_dropped"] = _l.has("grab_on") and dog_state != "drag" and int(dog_grabs.get(g.peer_id, 0)) > 0
				var ok := true
				for k in ["fence_despawned", "refilled", "gun_jumped", "music_resumed", "dog_took_chair", "dog_dropped"]:
					ok = ok and lab_m.get(k, false)
				ok = ok and float(lab_m.get("dog_s", 99.0)) < 12.0
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()


## lc_check: the stop's verdict, set up by hand. A: a sitter dragged off leaves the seat empty and is out
## (no rescue). B: a chair thrown out after the music stopped spares the standing player who sat longest.
func _lab_check() -> void:
	if _ls != 0 or _lt < 0.5:
		return
	_ls = 1
	var a = _lab_p(0)
	var b = _lab_p(1)
	var ids: Array = [1, a.peer_id, b.peer_id]
	var r := {}
	for scen in ["A", "B"]:
		for pid in ids:
			game.players_by_peer[pid].eliminated = false
		alive = ids.duplicate()
		small_mode = false
		pending_win = null
		outs_log = []
		_spawn_ring(2)
		_chairs_at_stop = 2
		_seat(a, chairs[0])
		sit_time = {1: 0.2, a.peer_id: 2.0, b.peer_id: 1.5}
		if scen == "A":
			_seat(b, chairs[1])
			_unseat(b.peer_id, 1)   # dragged off by the host
		else:
			var gone = chairs[1]
			chairs.erase(gone)
			game.despawn(gone.eid)   # over the fence
		stage = "sit"
		_check()
		r[scen] = {"alive": alive.size(), "a_in": alive.has(a.peer_id), "b_in": alive.has(b.peer_id), "host_in": alive.has(1)}
		for pid in seat_of.keys():
			_unseat(pid)
	lab_m = r
	var ok: bool = r.A.alive == 1 and r.A.a_in and not r.A.b_in and not r.A.host_in \
		and r.B.alive == 2 and r.B.a_in and r.B.b_in and not r.B.host_in
	lab_m["result"] = "ok" if ok else "FAIL"
	lab_report()


func _lab_round_over(ids: Array) -> void:
	var best := 0.0
	for pid in round_points:
		best = maxf(best, round_points[pid])
	lab_m["small_mode"] = small_mode
	lab_m["stops"] = stop_i
	lab_m["round_s"] = _now
	lab_m["winners"] = ids.size()
	lab_m["winner_points"] = best
	lab_m["outs_per_stop"] = outs_log
	lab_m["fakes"] = fakes
	lab_m["dog_runs"] = dog_runs
	var ok: bool
	lab_m["players"] = players().size()
	lab_m["overtimes"] = _ot_rounds
	if Net.lab == "lc_small":
		ok = small_mode and int(best) == POINTS_TO_WIN and _now >= 10.0 and _now <= 70.0
	elif Net.lab == "lc_three":
		ok = not small_mode and ids.size() == 1 and outs_log.size() >= 2 and stop_i >= 2
	elif Net.lab == "lc_overtime":
		ok = overtime and ids.size() == 1 and _ot_rounds == 1 and overtime_t < OVERTIME_MAX - 0.5
		lab_m["overtime_s"] = snappedf(overtime_t, 0.1)
	elif Net.lab == "lc_big":
		ok = ids.size() == 1 and _now <= round_time and stop_i >= 2 and int(lab_m.get("max_chairs", 99)) <= 10
	else:
		# stops >= 2 (was 3): with no seat rescue (phase 2) drag-offs add outs, so 12 can finish in two stops.
		ok = ids.size() == 1 and _now <= round_time and stop_i >= 2 and int(lab_m.get("max_chairs", 99)) <= 8
	lab_m["result"] = "ok" if ok else "FAIL"
	lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Outside the ring (where falling puts you), not during the scramble for chairs or while seated / held.
func unstuck_point(p) -> Vector3:
	var c := maxi(chairs.size(), 1)
	var a := atan2(p.global_position.z, p.global_position.x)
	var cands: Array = []
	for k in 6:
		var b := a + k * TAU / 6.0
		cands.append(Vector3(cos(b), 0, sin(b)) * (ring_radius(c) + 3.0) + Vector3.UP * 1.5)
	return safe_spot(p, cands)


func unstuck_allowed(p) -> String:
	if seat_of.has(p.peer_id):
		return "You're in a chair: you're not stuck!"
	if holder_of.values().has(p.peer_id) or holder_of.has(p.peer_id):
		return "Someone's got hold of you!"
	if stage in ["hush", "sit", "reveal"]:
		return "Not while everyone's going for a chair!"
	return ""
