extends RigidBody3D
## Wobbly player. The server simulates it as a self-righting rigid body;
## clients show a frozen puppet that follows snapshots.

const Build = preload("res://scripts/build.gd")
const Audio = preload("res://scripts/audio.gd")
const Models = preload("res://scripts/models.gd")
const Looks = preload("res://scripts/looks.gd")
const Cosmetics = preload("res://scripts/cosmetics.gd")
const Teams = preload("res://scripts/teams.gd")
const HandFx = preload("res://scripts/entities/hand_fx.gd")
const Aim = preload("res://scripts/aim.gd")
const Interp = preload("res://scripts/interp.gd")
const ClimbPose = preload("res://scripts/entities/climb_pose.gd")
const Profiles = preload("res://scripts/feel/profiles.gd")
const Climb = preload("res://scripts/feel/climb.gd")   # climb / mantle / step-up numbers
var look := ""
var outfit := {}   # bought wearables: {"head": id, "face": id, "back": id}
const BODY_H := 1.7   # capsule height: feet at -0.85
const SPEED := 5.5      # (SPEED, SPRINT, ACCEL, PK_AIR_STEER: the party movement profile; every profile: scripts/feel/profiles.gd)
const ACCEL := 14.0
const AIR_ACCEL := 3.0
const STRENGTH := 420.0  # max grab force (N): ~40 kg alone, heavier stuff needs friends
const JUMP := 5.2
# ======================== GRAB / CARRY / PLACE / THROW TUNING ========================
# Every feel number of the hands lives in this block (so a debug panel can expose them later).
# Phase A of docs/briefs/fable_grab_review_answer.md; see that file for why each one is what it is.
const PLAYER_GRAB_LIMIT := 3.5   # seconds you can hold a person (they shorten it by mashing jump)
const PLAYER_GRAB_IMMUNE := 2.0  # after wriggling free, nobody can grab you again for this long
const REACH := 2.0               # grab reach: from your chest to the near side of the thing
const TAP := 0.35                # a grab press shorter than this keeps the thing in your hands
const TAP_TICKS := 21            # the same, in client frames (input "gd"; 60 per second)
const HOLD_DROP := 0.4           # kept in your hands: hold grab this long to let go at your feet
const GHOST_OK_FRAMES := 3       # the ghost goes red at once, green only after this many fitting ticks
const PLACE_GRIP := 0.6          # can only set it down if your grip point is this close to your hands
const CATCH_SPEED := 2.5         # a catch: it flies at you faster than this (and moves itself)...
const CATCH_BONUS := 1.0         # ...counts from this much further than REACH...
const CATCH_TTC := 0.3           # ...and reaches you within this many seconds
const CAM_ORIGIN_MAX := 18.0     # input "o" (camera position) further than this from you is ignored (zoomed all the way out: ~17)
const NOCOLLIDE_AFTER := 0.3     # you and what you held stop ignoring each other this long after letting go
const HOLD_GAP := 0.15           # hold distance = 0.45 + half its depth + this ...
const HOLD_MIN := 0.7            # ... kept between these (m from your centre)
const HOLD_MAX := 1.6
const LIFT_NEUTRAL := -0.35      # camera aim.y that carries at the usual height (the default camera pitch)
const LIFT_GAIN := 0.9           # look up to raise what you carry, down to lower it: metres per unit aim.y
const LIFT_MIN := -0.35
const LIFT_MAX := 0.8
const CENTER_GRIP_KG := 8.0      # kept (tap) things lighter than this slide into the middle of your hands...
const CENTER_GRIP_T := 0.15      # ...over about this long
const CHARGE_T := 0.6            # throw wind-up to full power
const THROW_MIN := 3.5           # throw speed (m/s) for a tap ...
const THROW_MAX := 15.0          # ... and a full wind-up (light things; heavy ones go slower)
const THROW_TD_SLACK := 0.1      # the client-timed wind-up (input "td") may exceed the server's by this much
const PLACE_REACH := 3.0         # how far away you can set something down
const KNOCK_IMMUNE := 1.0        # after a slap knock-down ends, another slap can't knock you for this long (it still shoves)
const ROT_STEP := PI / 4.0       # rotate key turns what you carry by 45 degrees
## Carry by weight class (grab review change 7, Phase C). By the load each carrier takes (mass / carriers):
## [below kg, spring wn (rad/s, critically damped), move speed]. The weight is held up apart from the spring
## (a heavy thing no longer sags because the spring and the weight shared one force cap). The review's speeds
## (owner-approved 2026-12-03): light x1.0 and you can sprint with it, medium x0.85, heavy x0.6.
const CARRY_CLASSES := [[8.0, 24.0, 1.0], [25.0, 16.0, 0.85], [1e9, 10.0, 0.6]]
const CARRY_SPEED_OTHER := 0.7   # people, ropes and mode tools: as before
const CARRY_SPEED_OVER := 0.4    # heavier than its carriers can lift: dragged along the ground ...
const DRAG_SUPPORT := 0.8        # ... each carrier holding up this much of its strength ...
const DRAG_PULL := 0.55          # ... and pulling sideways with up to this much (|both| < strength)
# =====================================================================================
# ======================== JUMP / CLIMB TUNING (2026-12-03, Floor is Lava rework) ========================
# Every mode: coyote time, a jump buffer, and ground rays round the feet (only for "can I jump"), so a jump
# off an edge, off a small perch or just before you land isn't eaten. Also every mode: no friction while
# airborne and no walk force into static walls (_set_slick, _unwall): you no longer stick to walls in the air
# or lose a jump made against one.
const COYOTE_T := 0.12           # you can still jump this long after your feet left the ground
const JUMP_BUFFER_T := 0.13      # a jump pressed this long before you land happens when you land
const JUMP_CD := 0.22            # after a jump: no second jump (the ground ray still touches for a tick or two)
const FEET_R := 0.26             # the four extra ground rays sit this far out from the centre (capsule r 0.38)
# Parkour: opt-in per mode (set `parkour = true` on the server: Floor is Lava). Mantle onto ledges your hands
# reach, climb ladders / ropes / climbing holds (climb volumes on CLIMB_LAYER) and more air control.
# (Owner 2026-12-04: mantle and climb stay Floor is Lava only.)
const PK_AIR_ACCEL := 7.5        # (AIR_ACCEL is 3; used only while launched: own jumps and falls use _pk_air)
# Platformer feel (2026-12-04 in Floor is Lava, "smooth as a platformer"; 2026-12-05 EVERY mode, owner: "make
# the floor is lava character movement/controls changes work across the board"): momentum in the air,
# variable height, a snappier arc, the upright body and the drop shadow. Gravity is an extra force, never
# gravity_scale, so modes keep that. A mode opts out per part with `feel_off` (mode.gd): "jump" (momentum,
# variable height, arc, air poses), "upright", "shadow". Only your OWN jumps and walking off an edge get the
# arc: a launch (trampoline, explosion, balloon, a shove upward) flies on plain physics as before (_air_kind).
# Numbers and before/after: docs/designs/floor_is_lava.md "Jump feel"; labs lava_jump_feel, feel_* (scripts/feel_lab.gd).
const PK_JUMP := 7.0             # take-off speed (JUMP 5.2 before): ~1.45 m held, the same as before
const PK_JUMP_RUN := 0.3         # + up to this at full sprint speed (a running jump goes a bit higher)
const PK_JUMP_CUT := 2.0         # let go of jump while rising: upward speed is cut to this (tap = short hop)
const PK_G_UP := 1.7             # gravity x rising
const PK_G_APEX := 1.0           # gravity x near the top while jump is held (|vy| < PK_APEX_V): a short hang
const PK_APEX_V := 0.8
const PK_G_FALL := 2.4           # gravity x falling
const PK_FALL_MAX := 15.0        # fall speed cap (m/s)
const PK_AIR_STEER := 18.0       # m/s^2 toward where the stick points, up to the take-off speed (min walk speed)
const PK_AIR_DRAG := 0.8         # m/s^2: no stick in the air = you keep going, slowing only this much
const AIR_NONE := 0              # _air_kind: on the ground
const AIR_JUMP := 1              # your own jump (or a climb leap): the platformer arc
const AIR_FALL := 2              # walked off an edge: the platformer fall
const AIR_LAUNCH := 3            # something else threw you up (or a knock-down): plain physics, old air control
# Climb / mantle / step-up numbers: one table, scripts/feel/climb.gd (game_feel_guide.md step 4). The names
# below stay (scripts/procgen/reach.gd and the labs read them).
const MANTLE_UP: float = Climb.T.mantle_up          # highest ledge top your hands catch, above your centre
const MANTLE_LOW: float = Climb.T.mantle_low        # lowest ledge top that counts (below that it's a step: walk or hop)
const MANTLE_REACH: Array = Climb.T.mantle_reach    # how far in front of your centre the ledge is looked for
const MANTLE_FWD: float = Climb.T.mantle_fwd_min
const MANTLE_MAX_T: float = Climb.T.mantle_max_t    # a mantle never takes longer than this (then you're let go)
const STEP_PUSH_T: float = Climb.T.step_push_t      # on the ground: push into something waist-high this long and you climb onto it
const STEP_MAX: float = Climb.T.step_max            # ... if its top is at most this far above your feet
const CLIMB_LAYER := 1 << 23     # climb volumes: StaticBody3D on this layer only (never solid), meta "climb_n"
const CLIMB_SPEED: float = Climb.T.climb_speed      # up / down a ladder or rope (sprint: climb_sprint)
const CLIMB_SIDE: float = Climb.T.climb_side        # sideways along a ladder or climbing wall
const CLIMB_LEAP: Vector2 = Climb.T.leap            # jump off: out (m/s), up (m/s)
const CLIMB_REGRAB: float = Climb.T.regrab          # after jumping off, no grabbing a climb volume for this long
## Labs: use the real multiplayer grab strength even when playing alone.
static var party_strength := false

var game
var eid := 0
var puppet := false
var net_sync := true
var net_flags := 0

var peer_id := 0
var pname := ""
var color := Color.WHITE
var eliminated := false
var team := -1
var hat := Color(0, 0, 0, 0)

var facing := Vector3(0, 0, -1)
var aim := Vector3(0, 0, -1)          # where this player's camera points (server; from input "a")
var aim_flat := Vector3(0, 0, -1)
const SPRINT := 1.45
var knocked := 0.0
var slap_cd := 0.0
var slap_immune := 0.0           # seconds a slap can't knock this player (KNOCK_IMMUNE after a slap knock-down)
var _slap_ko := false            # the current knock-down came from a slap
## Set by a mode on the server (round_mode: the round countdown): no moving, jumping, grabbing, slapping or
## getting in; the camera and aim still turn.
var frozen := false
## Set by a mode on the server (round_mode: a mid-round joiner, or someone sitting out a sudden-death round):
## your slaps don't knock or shove players (props still fly), so you can heckle but not decide the round.
var benched := false
var slap_anim := 0.0
var grab_target = null
var grab_local := Vector3.ZERO
var grab_time := 0.0
var grab_yaw := 0.0
var grab_cand = null
var grab_lock := false  # after a throw, let go of the button before grabbing again
## How you hold it: 0 nothing, 1 just grabbed (button still down), 2 held by the button (let go = drop),
## 3 kept in your hands after a tap (tap grab again = place it).
var grab_mode := 0
var charge := -1.0      # throw wind-up in seconds while the throw button is held (-1 = not winding up)
var scripted := false   # input from a bot or lab script (no "r" stick): old hold-to-carry, instant throws
var hand := {}          # own player, client side: what the server says your hands are doing (ghost / arc)
var _hand_fx = null
var _hand_n := 0
var _body_acked := false  # server: the owner's client has this body (make_puppet -> _s_have_body)
var _hand_on := false
var vehicle = null
## Movement modifiers a mode can set on the server (the casino's drunk buzz; reusable for "dizzy",
## "slippery"...): {"sway": 0..0.35 stick wander, "lag": 0..0.2 s input delay, "grip": accel x,
## "upright": self-righting x, "turn": yaw x, "jitter": degrees of aim noise, "speed": walk speed x,
## "boost": a second walk speed x for a mode's effects (a perk, a stink cloud), kept apart from "speed" so two
## systems can each own one}. Empty = normal. Prefer a speed x to a force on a walking body: the crisp
## controller (shooter / platformer) holds your own speed to the profile, so a steady force only drifts you.
var mods := {}
## A mode can set these on the server: buttons (input "b" bits) this script ignores, so the mode can use
## them itself (paintball: grab fires, slap aims, so no grabbing or slapping while your marker is out),
## and face_aim = turn to face where the camera aims even with empty hands (a shooter stance).
var button_mask := -1
## Parkour (mantle, climbing, air control): a mode turns it on per player on the server. See the tuning block.
var parkour := false
var climbing = null              # the climb volume you're on (server), or null
var _mantle := {}                # mantling (server): {"top": Vector3, "dir": Vector3, "t": seconds}
var _air_t := 0.0                # seconds since the feet rays last touched ground
var _jump_buf := 0.0             # a jump press waiting for the ground
var _jump_cd := 0.0
var _push_t := 0.0               # seconds pushing into something on the ground (step-mantle)
var _regrab := 0.0               # climb volumes ignored for this long (just leapt off)
var _leap_from = null            # ... and the one you leapt / lunged off, for CLIMB_REGRAB (a side leap catches the next one sooner)
var _leap_from_t := 0.0
var _lunge := false              # rising from a climb lunge: no catching a climb volume till the top of it
var _pk_mv := Vector3.ZERO       # the stick this tick (parkour: mantle exits go where you hold)
var _pk_sprint := false          # sprint held (parkour: the fast climb gear, mantle exit speed)
var _catch_dir := Vector3.ZERO   # the way you last held toward (in the air: still catches for catch_grace)
var _catch_t := 0.0
var _air_slick := false          # the zero-friction material is on (airborne)
var _air_cap := 0.0              # horizontal speed when you left the ground (the air speed cap)
var _pk_rise := false            # rising from your own jump (letting go of jump cuts it short)
var _air_kind := AIR_NONE        # how you got into the air (see AIR_*)
var _jump_frame := -10           # physics frame of your last own jump (its impulse isn't a launch)
var _own_air_t := 0.0            # > 0: in the air from your own jump / drop, or just landed from one (landing isn't a hit)
var _up_own := false             # the upright lock is ours (on); a mode's own axis lock is left alone
var pk_stats := {"jumps": 0, "mantles": 0, "climbs": 0, "tops": 0, "steps": 0}   # labs (steps: knee-high step-ups)
var face_aim := false
var _crisp_dv := Vector3.ZERO   # the velocity change crisp control asked for last tick (the knock check leaves it out)
var _crisp_own := Vector3.ZERO  # crisp control: the part of your ground velocity that is your own walking...
var _crisp_nv := Vector3.ZERO   # ...the velocity it set last tick (own + outside drift)...
var _crisp_frame := -10         # ...and that tick (a gap = start over from the body's velocity)
var _mod_buf: Array = []
var _mod_t := 0.0
var prev_buttons := 0
var last_v := Vector3.ZERO
# Grab overhaul, phase A (server side unless noted)
var cam_o := Vector3.ZERO     # where this player's camera is (input "o"), when has_cam
var has_cam := false
var grab_immune := 0.0        # seconds nobody can grab this player (just wriggled free)
var fb_log: Array = []        # feedback words sent to this player's screen ("Blocked", "Lost grip"); labs read it
var fb_n := 0                 # how many feedback words were sent (all time)
var _last_pc := -1            # last press counters seen (input "pc"); -1 = none yet
var _pc_pend := [0, 0, 0, 0, 0]
var _gpress := -1.0           # kept in your hands: seconds grab has been down (-1 none, -2 = that press cancelled a throw)
var _plan := {}               # this tick's place plan while kept in your hands (human input)
var _plan_ok_run := 0         # ticks in a row the plan fitted (ghost hysteresis)
var _nocol := {}              # body -> seconds until it collides with you again (after you let go)
var _exc := {}                # bodies we added a collision exception with (body -> true)
var _held_frac := -1.0        # someone holds this player: how far through PLAYER_GRAB_LIMIT (for the MASH bar)
var _held_tick := -10
var _fb_word := ""            # client (own player): last feedback word and how long to show it
var _fb_until := 0
var _xh := {}                 # crosshair(): this tick's answer and what it was for
var _xh_key := []

var _visual: Node3D
var _arm_l: Node3D
var _arm_r: Node3D
var _eyes: Node3D
var _pupils: Array = []
var _ko: Label3D
var _label: Label3D
var _marker: MeshInstance3D = null
var _tgt_pos := Vector3.ZERO
var _tgt_rot := Quaternion.IDENTITY
var _last_pos := Vector3.ZERO
var _speed := 0.0
var _t := 0.0


func setup(d: Dictionary) -> void:
	peer_id = d["peer"]
	pname = d["name"]
	color = d["color"]
	hat = d.get("hat", Color(0, 0, 0, 0))
	team = int(d.get("team", -1))
	look = str(d.get("look", ""))
	outfit = Cosmetics.clean(d.get("outfit", {}))
	mass = 60.0
	can_sleep = false
	angular_damp = 1.0
	var pm := PhysicsMaterial.new()
	pm.friction = 0.8
	physics_material_override = pm
	var cs := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.38
	cap.height = 1.7
	cs.shape = cap
	add_child(cs)
	set_meta("is_player", true)
	collision_mask = 3  # layer 2 = player-only barriers (pies fly over them, people can't)
	_t = randf() * 10.0
	if not Net.dedicated:
		_build_visual()


func make_puppet() -> void:
	freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	freeze = true
	collision_layer = 0
	collision_mask = 0
	_tgt_pos = global_position
	_tgt_rot = global_basis.get_rotation_quaternion()
	if peer_id == Net.my_id() and multiplayer.multiplayer_peer != null \
			and multiplayer.multiplayer_peer.get_connection_status() == MultiplayerPeer.CONNECTION_CONNECTED:
		rpc_id(1, "_s_have_body")


## Client -> server: my own body exists here now. Until then the server keeps the per-tick hand state
## (_c_hand, unreliable on its own channel) to itself: it overtook the reliable spawn on a loaded join or
## mode load and each one printed "Node not found: .../E118" on the client (net smoke, 8 bots).
@rpc("any_peer", "call_remote", "reliable")
func _s_have_body() -> void:
	if multiplayer.get_remote_sender_id() == peer_id:
		_body_acked = true


func net_apply(p: Vector3, q: Quaternion, fl: int) -> void:
	_tgt_pos = p
	_tgt_rot = q
	net_flags = fl


func knock(t: float) -> void:
	knocked = maxf(knocked, t)
	_release()


# ------------------------------------------------------------------ simulation

func _physics_process(dt: float) -> void:
	_t += dt
	if puppet:
		var a := 1.0 - exp(-18.0 * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))
	else:
		_server_step(dt)
		net_flags = (1 if grab_target else 0) | (2 if knocked > 0 else 0) | (4 if slap_anim > 0 else 0) | (8 if eliminated else 0) | (16 if vehicle != null else 0) | (32 if climbing != null or (not _mantle.is_empty() and not _mantle.get("step", false)) else 0) | (64 if feel("shadow") else 0) | (128 if feel("jump") else 0)
		# High bits: what you're holding (while holding) or what you'd grab. Modes read it client-side.
		var shown = grab_target if is_instance_valid(grab_target) else grab_cand
		if shown == grab_cand and game.mode and game.mode.get("_wbtn") != null and game.mode._wbtn.hovering(peer_id):
			shown = null   # (aiming at a world button: the prop beside it isn't outlined as the thing you'd grab)
		if is_instance_valid(shown) and shown.get("eid") != null:
			net_flags |= int(shown.eid) << 8
	_animate(dt)


func _server_step(dt: float) -> void:
	var inp: Dictionary = game.inputs.get(peer_id, {})
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	var b: int = int(inp.get("b", 0)) & button_mask
	if inp.has("a"):
		aim = inp["a"]
		var af := Vector3(aim.x, 0, aim.z)
		if af.length() > 0.1:
			aim_flat = af.normalized()
	else:
		aim = facing
		aim_flat = facing
	# Where the camera is: aim rays run along the real screen-centre ray (reach is still from the chest).
	has_cam = false
	if inp.has("o"):
		var o: Vector3 = inp["o"]
		if o.is_finite() and o.distance_to(global_position) <= CAM_ORIGIN_MAX:
			cam_o = o
			has_cam = true
	var pressed := _edges(inp, b) & button_mask
	prev_buttons = b
	if frozen:
		m = Vector2.ZERO
		b = 0
		pressed = 0
	var mv := Vector3(m.x, 0, m.y)
	if not mods.is_empty():
		mv = _modded(mv, dt)
	knocked = maxf(knocked - dt, 0.0)
	slap_immune = maxf(slap_immune - dt, 0.0)
	if _slap_ko and knocked <= 0.0:
		_slap_ko = false
		slap_immune = KNOCK_IMMUNE
	slap_cd = maxf(slap_cd - dt, 0.0)
	slap_anim = maxf(slap_anim - dt, 0.0)
	grab_immune = maxf(grab_immune - dt, 0.0)
	_tick_nocol(dt)
	grab_cand = null

	if vehicle != null:
		_set_slick(false)
		if _up_own:   # (seated: the vehicle poses you)
			_up_own = false
			axis_lock_angular_x = false
			axis_lock_angular_z = false
		_air_kind = AIR_LAUNCH
		if parkour:
			_parkour_off()
		if not is_instance_valid(vehicle):
			unseat(false)
		elif pressed & 8 and not vehicle.data.get("no_exit", false):
			vehicle.remove(self, false)
		elif vehicle.driver == self:
			if pressed & 4:
				vehicle.action()
		else:
			if pressed & 4:
				vehicle.shove(self)
			if pressed & 3:
				vehicle.paddle(self)   # left click or jump
		_send_hand()
		return

	# Getting hit hard (car, piano, thrown fridge) knocks you over.
	var dvv := linear_velocity - last_v - _crisp_dv   # (crisp control's own turn last tick isn't a hit)
	_crisp_dv = Vector3.ZERO
	var rise_dv := dvv.y   # (launch check below)
	_own_air_t = maxf(_own_air_t - dt, 0.0)
	if dvv.y > 0.0 and not (game.mode != null and game.mode.get("fall_knock") == true):
		# Being stopped or thrown UPWARD isn't a hit (owner 2026-12-05: no falling over after a trampoline): a
		# landing from any height (your jump, a drop, a launch) and a launch itself (trampoline, bounce pad,
		# geyser) never knock you down. Sideways hits (a car, a thrown fridge) and things landing on you still
		# do; blasts and slaps knock you down themselves (knock()). A mode that wants fall damage sets
		# `var fall_knock := true` (none does).
		dvv.y = 0.0
	var dv := dvv.length()
	last_v = linear_velocity
	if dv > 9.0 and knocked <= 0.0:
		knock(1.0)

	var ground = _ground()
	_upright()
	if knocked <= 0.0:
		var pf := prof()
		var av := angular_velocity
		# Self-righting spring on pitch/roll only. Loose on purpose: the wobble is the game.
		apply_torque(global_basis.y.cross(Vector3.UP) * 1400.0 * float(mods.get("upright", 1.0)) - Vector3(av.x, 0, av.z) * 140.0)
		var hauling: bool = grab_target != null and is_instance_valid(grab_target) and grab_target.has_meta("haul")
		if hauling:
			# Ropes: keep facing the rope and walk backwards while you pull.
			var to: Vector3 = grab_target.to_global(grab_local) - global_position
			to.y = 0.0
			if to.length() > 0.1:
				facing = to.normalized()
		elif (face_aim or pf.turn == "aim" or (grab_target != null and is_instance_valid(grab_target))) and inp.has("a"):
			facing = aim_flat   # carrying (or a shooter profile): face where you aim, walk any direction
		elif mv.length_squared() > 0.01:
			facing = mv.normalized()
		# Yaw is driven directly so turning feels instant.
		var fwd := -global_basis.z
		fwd.y = 0.0
		if fwd.length_squared() > 0.01:
			var err := fwd.normalized().signed_angle_to(facing, Vector3.UP)
			var tm: float = pf.turn_max
			angular_velocity = Vector3(av.x, lerpf(av.y, clampf(err * float(pf.turn_gain), -tm, tm), 0.5 * float(mods.get("turn", 1.0))), av.z)
		var spd: float = float(pf.walk) * (carry_speed() if grab_target else 1.0) * float(mods.get("speed", 1.0)) * float(mods.get("boost", 1.0))
		if (b & 16) and (grab_target == null or carry_sprint()) and ground != null:
			spd *= float(pf.sprint)
		if (float(pf.strafe) < 1.0 or float(pf.back) < 1.0) and mv.length_squared() > 0.01 and inp.has("a"):
			# shooter: slower sideways and backwards to where you aim (blended by angle)
			var fa := mv.normalized().dot(aim_flat)
			spd *= lerpf(float(pf.strafe), 1.0, fa) if fa >= 0.0 else lerpf(float(pf.strafe), float(pf.back), -fa)
		var hv := Vector3(linear_velocity.x, 0, linear_velocity.z)
		# Standing on something that moves (a truck bed): move relative to it, so you ride along.
		if ground is RigidBody3D and not ground.has_meta("is_player"):
			var gb: RigidBody3D = ground
			var base: Vector3 = gb.linear_velocity + gb.angular_velocity.cross(global_position - gb.global_position)
			hv -= Vector3(base.x, 0, base.z)
		var accel: float = float(pf.accel) * float(mods.get("grip", 1.0))
		# crisp ground control (shooter / platformer profiles): exact start / stop times, instant turns. Not on
		# slippery ground or with a mode's grip mod (paintball's slide coasts on it): the spring as always.
		var crisp: bool = float(pf.t_full) > 0.0 and float(mods.get("grip", 1.0)) >= 1.0
		if ground == null:
			accel = PK_AIR_ACCEL if parkour else AIR_ACCEL   # (launched; own jumps and falls: _pk_air)
		elif ground.get_meta("slippery", false):
			accel = 0.8
			crisp = false
		# Jumping: the feet rays (edges, small perches), coyote time and the jump buffer.
		_jump_cd = maxf(_jump_cd - dt, 0.0)
		_jump_buf = maxf(_jump_buf - dt, 0.0)
		if pressed & 1:
			_jump_buf = JUMP_BUFFER_T
		_air_t = 0.0 if (ground != null or _feet_ground() != null) else _air_t + dt
		var slick: bool = (ground == null and _air_t > 0.05) or _jump_cd > 0.0 or (parkour and linear_velocity.y < -2.0)   # airborne or just jumped: no friction (see _set_slick)
		# (parkour: still slick while coming down fast: the ground ray sees the floor a tick before the feet touch,
		# and friction on that impact killed your run: no landing stun, lava_pk_feel drop_land)
		if crisp and ground != null and (mv.length_squared() > 0.01 or hv.length() > 0.3):
			slick = true   # (crisp control sets the ground speed itself: friction would only eat it; standing still keeps it)
		_set_slick(slick)
		_pk_sprint = (b & 16) != 0
		if parkour and _parkour_step(mv, hv, ground, dt):
			_air_cap = 0.0   # climbing or mantling moved you this tick
			_pk_rise = false
			_air_kind = AIR_JUMP   # (a leap off a rope flies the platformer arc, as before)
			_jump_frame = Engine.get_physics_frames()
		else:
			var push := _crisp_push(mv, hv, spd, pf, dt) if crisp and ground != null else (mv * spd - hv) * accel * mass
			# on the ground = the centre ray, or a foot ray (perched on an edge: walk off it with full grip,
			# no extra gravity pressing you onto the edge; the axis lock means you don't roll off it)
			var pk_ground: bool = (ground != null or _air_t <= 0.0) and not _pk_rise
			_air_kind_step(pk_ground, rise_dv)
			if feel("jump") and _air_kind != AIR_LAUNCH:
				var takeoff := _jump_buf > 0.0 and _jump_cd <= 0.0 and _air_t <= COYOTE_T
				if pk_ground:
					_air_cap = hv.length()
				if takeoff and pk_ground and crisp and ground != null and mv.length_squared() > 0.01:
					pass   # (crisp, stick held: the take-off tick still turns you on the ground: a jump while reversing goes the new way)
				elif not pk_ground or takeoff or (crisp and linear_velocity.y < -1.5):   # (crisp: no braking until the feet are down)
					push = _pk_air(mv, hv, spd, dt)   # (from the take-off tick on: no ground braking)
					_crisp_dv = Vector3.ZERO
					_crisp_frame = -10
				elif ground == null:
					# (on the feet rays only, e.g. running off an edge: crisp keeps your sprint, it used to brake you to
					# walk speed for the last ticks on the edge; party keeps its spring as it was)
					var run_k: float = float(pf.sprint) if crisp and (b & 16) and (grab_target == null or carry_sprint()) else 1.0
					push = _crisp_push(mv, hv, spd * run_k, pf, dt) if crisp else (mv * spd - hv) * float(pf.accel) * float(mods.get("grip", 1.0)) * mass
				# Variable height: human input always; bots and lab scripts (no "r") only in parkour (Floor is
				# Lava's bots hold jump to the top; every other mode's bots tap it and keep their full jump).
				_pk_vertical(b if (parkour or inp.has("r")) else (b | 1), pk_ground, dt)
			if mv.length_squared() > 0.01:
				push = _unwall(push)
			apply_central_force(push)
			if _jump_buf > 0.0 and _jump_cd <= 0.0 and _air_t <= COYOTE_T:
				_jump(ground == null)
	else:
		_set_slick(false)   # knocked down: friction as always
		_air_kind = AIR_LAUNCH   # (up again in the air: plain physics until you land)
		_pk_rise = false
		if parkour:
			_parkour_off()

	# Someone has hold of you: mash jump to wriggle free sooner.
	if (pressed & 1) and int(get_meta("grabbers", 0)) > 0:
		for q in game.players_by_peer.values():
			if is_instance_valid(q) and q.grab_target == self:
				q.grab_time += 0.6

	# Grab button: tap = pick it up and keep it (tap again to place it), hold = hang on while held.
	# Bots and lab scripts (no "r" in their input) keep the old hold-to-carry and instant throws.
	scripted = not inp.has("r")
	if not is_instance_valid(grab_target):
		grab_target = null
	if grab_target == null:
		grab_mode = 0
		charge = -1.0
		_gpress = -1.0
	if not (b & 2):
		grab_lock = false
	if grab_target != null and knocked > 0.0:
		_release()
	elif grab_target != null:
		if grab_mode != 3 and charge >= 0.0 and not scripted:
			pass   # winding up a throw: it stays in your hands until you throw (letting go of both at once throws)
		elif grab_mode == 1:
			if not (b & 2):
				if scripted or _hold_only(grab_target):
					_release()   # people, ropes and things too heavy for you: you hold on while the button is down
				else:
					grab_mode = 3
			elif scripted or grab_time > TAP:
				grab_mode = 2
		elif grab_mode == 2 and not (b & 2):
			if not scripted and not _hold_only(grab_target) and int(inp.get("gd", 9999)) <= TAP_TICKS:
				grab_mode = 3   # the client timed it: it was a tap (packets just made it look long here)
			else:
				_release()
		elif grab_mode == 3:
			if scripted:
				if pressed & 2:
					put_down()
			else:
				_kept_step(inp, b, pressed, dt)
	elif ((b & 2) or (pressed & 2)) and knocked <= 0.0 and not grab_lock:
		# Keep reaching while the button is held, so you can walk into things (or catch them).
		# (pressed without the bit: a whole tap fell between two packets; the counters still saw it.)
		var c = _grab_candidate()
		if c != null and ((b & 2) or not _hold_only(c)):
			_grab(c)
	if grab_target and scripted:
		_carry(dt)   # bots/labs: the old order (carry, then act), so their tuned throws and placements stay the same
	if grab_target:
		var tool: String = grab_target.get_meta("tool", "")
		if tool != "":
			if b & 4:
				game.mode.on_tool(self, grab_target, dt)
		elif scripted:
			if pressed & 4:
				_throw_legacy()
			elif (pressed & 8) and _use_allowed():
				_use_held()
		else:
			if (pressed & 4) and charge < 0.0:
				charge = 0.0
			if charge >= 0.0:
				if b & 4:
					charge += dt
				else:
					# The wind-up as the client timed it ("td"), trusted up to a little over our own count.
					var ch := charge
					if inp.has("td"):
						ch = minf(float(inp["td"]) / 60.0, charge + THROW_TD_SLACK)
					throw(clampf(ch / CHARGE_T, 0.0, 1.0))
			if grab_target and (pressed & (32 | 64)):
				grab_yaw += ROT_STEP   # rotate key (Q / LT): turn what you carry
			if grab_target and (pressed & 8) and _use_allowed():
				_use_held()
		# Carry after throwing/placing, so a thrown thing doesn't get this tick's carry force too.
		if grab_target and not scripted:
			_carry(dt)
	else:
		if knocked <= 0.0:
			grab_cand = _grab_candidate()
		if (pressed & 4) and slap_cd <= 0.0 and knocked <= 0.0:
			_slap()
		elif (pressed & 8) and knocked <= 0.0:
			_try_enter_vehicle()
	_send_hand()


## mods: the stick goes through a short delay line, then wanders sideways on smooth irregular noise
## (even while standing still), and the aim gets a little jitter (throws).
func _modded(mv: Vector3, dt: float) -> Vector3:
	_mod_t += dt
	var lag := clampf(float(mods.get("lag", 0.0)), 0.0, 0.2)
	_mod_buf.append([_mod_t, mv])
	while _mod_buf.size() > 1 and _mod_t - float(_mod_buf[1][0]) >= lag:
		_mod_buf.pop_front()
	var out: Vector3 = _mod_buf[0][1] if lag > 0.0 else mv
	var sway := clampf(float(mods.get("sway", 0.0)), 0.0, 0.35)
	if sway > 0.0:
		var n := sin(_mod_t * 0.9 + peer_id) * 0.6 + sin(_mod_t * 2.3 + peer_id * 1.7) * 0.4
		var side := Vector3(-facing.z, 0, facing.x)
		out = (out + side * n * sway + facing * sin(_mod_t * 1.37 + peer_id) * sway * 0.4).limit_length(1.0)
	var j := deg_to_rad(float(mods.get("jitter", 0.0)))
	if j > 0.0 and aim.length() > 0.5:
		aim = aim.rotated(Vector3.UP, sin(_mod_t * 5.3 + peer_id) * j)
		if Vector3(aim.x, 0, aim.z).length() > 0.1:
			aim_flat = Vector3(aim.x, 0, aim.z).normalized()
	return out


func strength() -> float:
	# Solo players get double strength so every mode is testable alone. A mode can scale it (mods "strength":
	# Moving Day's small crews).
	return STRENGTH * (2.0 if Net.players.size() <= 1 and not party_strength else 1.0) * float(mods.get("strength", 1.0))


# ------------------------------------------------------------------ grab overhaul, phase A helpers

const PRESS_BITS := [2, 4, 8, 1, 64]   # the order of the press counters in input "pc" (press_track.gd)


## Button presses this tick. With press counters ("pc") a tap can't hide between two packets or in a
## lost one: the counter still moved. Two presses in one packet: one now, the other next tick.
## Without them (bots, labs, old clients): the plain edge of "b".
func _edges(inp: Dictionary, b: int) -> int:
	var raw := b & ~prev_buttons
	if not inp.has("pc"):
		_last_pc = -1
		return raw
	var pc := int(inp["pc"])
	if _last_pc < 0:
		_last_pc = pc
		_pc_pend = [0, 0, 0, 0, 0]
		return raw
	var out := raw & (16 | 32)
	for i in PRESS_BITS.size():
		var n: int = (((pc >> (i * 4)) - (_last_pc >> (i * 4))) & 15) + int(_pc_pend[i])
		_pc_pend[i] = 0
		if n > 0:
			out |= int(PRESS_BITS[i])
			_pc_pend[i] = mini(n - 1, 2)
	_last_pc = pc
	return out


## Grab while it's kept in your hands (tap mode, human input): tap = set it down at the ghost,
## hold HOLD_DROP = let go at your feet. A red ghost never drops it: bonk + the reason.
## Grab pressed during a throw wind-up only cancels the throw.
func _kept_step(inp: Dictionary, b: int, pressed: int, dt: float) -> void:
	_update_plan()
	if pressed & 2:
		if charge >= 0.0:
			charge = -1.0
			_gpress = -2.0
		elif _gpress == -1.0:
			_gpress = 0.0
	if _gpress == -2.0:
		if not (b & 2):
			_gpress = -1.0
		return
	if _gpress < 0.0:
		return
	if b & 2:
		_gpress += dt
	var held: float = float(inp["gd"]) / 60.0 if inp.has("gd") else _gpress   # client-timed when we can
	if b & 2:
		if held >= HOLD_DROP:
			_drop_here()
		return
	_gpress = -1.0
	if held >= HOLD_DROP:
		_drop_here()
	else:
		_tap_place()


func _update_plan() -> void:
	if charge >= 0.0:
		return   # winding up a throw: the arc shows, not the ghost
	_plan = place_plan()
	_plan_ok_run = _plan_ok_run + 1 if _plan.get("ok", false) else 0


## The ghost as the holder sees it: green only after GHOST_OK_FRAMES fitting ticks in a row.
func ghost_ok() -> bool:
	return not _plan.is_empty() and _plan.get("ok", false) and _plan_ok_run >= GHOST_OK_FRAMES


func _tap_place() -> void:
	var t = grab_target
	if int(t.get_meta("grabbers", 1)) > 1 or _plan.is_empty():
		# Shared (friends keep it) or nothing to set it down with (tools, ropes, bridge planks): let go.
		_release()
		if int(t.get_meta("grabbers", 0)) == 0:
			t.linear_velocity = linear_velocity * 0.5
		grab_lock = true
		return
	if ghost_ok():
		set_down(t, _plan.xf)
		grab_lock = true
	else:
		_feedback(str(_plan.get("why", "")) if str(_plan.get("why", "")) != "" else "No room", "bonk")


func _drop_here() -> void:
	var t = grab_target
	_release()
	if is_instance_valid(t) and int(t.get_meta("grabbers", 0)) == 0:
		t.linear_velocity = linear_velocity * 0.5
	grab_lock = true


## People, ropes and anything heavier than everyone holding it can lift: hold the button to hang on
## (never kept by a tap).
func _hold_only(t) -> bool:
	if t == null or not is_instance_valid(t):
		return false
	if t.has_meta("is_player") or t.has_meta("haul"):
		return true
	return t.mass * 9.8 > _lift_cap(t)


## Total grab strength of everyone holding `t` (counting you, even before you grab it).
func _lift_cap(t) -> float:
	var cap := 0.0
	var me_in := false
	for q in game.players_by_peer.values():
		if is_instance_valid(q) and q.grab_target == t:
			cap += q.strength()
			me_in = me_in or q == self
	if not me_in:
		cap += strength()
	return cap


## Use while holding reaches the mode's on_use_held whenever it has one; free taping needs allow_tape.
func _use_allowed() -> bool:
	return game.mode.allow_tape or game.mode.has_method("on_use_held")


func _tick_nocol(dt: float) -> void:
	if _nocol.is_empty():
		return
	for t in _nocol.keys():
		if not is_instance_valid(t):
			_nocol.erase(t)
			_exc.erase(t)
			continue
		if t == grab_target:
			_nocol.erase(t)
			continue
		_nocol[t] = float(_nocol[t]) - dt
		if _nocol[t] <= 0.0:
			_nocol.erase(t)
			remove_collision_exception_with(t)
			_exc.erase(t)
			t.remove_collision_exception_with(self)


## Start of an aim ray: on the camera ray (input "o" + "a") where it passes `from` (your chest or eye),
## so it goes through the screen centre but can't pick things behind you. No camera: `from` itself.
func _aim_eye(from: Vector3) -> Vector3:
	if not has_cam or scripted:
		return from
	return cam_o + aim * maxf(0.0, (from - cam_o).dot(aim))


## Where the grip point `gp` of what you carry is pulled to. Humans: far enough out that a big thing
## doesn't push into you (its centre goes to 0.45 + half its depth + HOLD_GAP in front), higher when
## you look up. Bots and labs (scripted) and ropes: the old fixed point.
func _hold_point(t, gp: Vector3) -> Vector3:
	if scripted or t.has_meta("haul"):
		return global_position + facing * 0.9 + Vector3.UP * 0.45
	var bs := local_box(t).size
	var bb: Basis = t.global_basis.orthonormalized()
	var depth := (absf(facing.dot(bb.x)) * bs.x + absf(facing.dot(bb.y)) * bs.y + absf(facing.dot(bb.z)) * bs.z) * 0.5
	var dist := clampf(0.45 + depth + HOLD_GAP, HOLD_MIN, HOLD_MAX)
	var lift := clampf((aim.y - LIFT_NEUTRAL) * LIFT_GAIN, LIFT_MIN, LIFT_MAX)
	var centre: Vector3 = t.to_global(local_box(t).get_center())
	# Only the depth of the grip is kept (a grip on the near side stays on the near side).
	return global_position + facing * (dist + (gp - centre).dot(facing)) + Vector3.UP * (0.45 + lift)


## A word by your crosshair (and a sound): why a placement didn't happen, "Lost grip", ...
func _feedback(word: String, snd := "") -> void:
	fb_log.append(word)
	fb_n += 1
	if fb_log.size() > 64:
		fb_log.pop_front()
	if not Net.players.has(peer_id):
		return
	if peer_id == Net.my_id():
		_c_feedback(word, snd)
	else:
		rpc_id(peer_id, "_c_feedback", word, snd)


@rpc("authority", "call_remote", "reliable")
func _c_feedback(word: String, snd: String) -> void:
	_fb_word = word
	_fb_until = Time.get_ticks_msec() + 1400
	if Net.dedicated:
		return
	var at := global_position + Vector3.UP * 0.8
	if snd == "bonk":
		Audio.at("impact_light", at, 0.7, 0.55)
	elif snd == "pop":
		Audio.at("kart_pop", at, 0.6, 1.2)
	if _hand_fx != null:
		_hand_fx.flash()


func _notify_release(t, thrown: bool) -> void:
	if game != null and is_instance_valid(game.mode) and game.mode.has_method("on_release"):
		game.mode.on_release(self, t, thrown)


func _ground() -> Object:
	var q := PhysicsRayQueryParameters3D.create(global_position, global_position + Vector3.DOWN * 1.1, ~CLIMB_LAYER & 0xFFFFFFFF)
	q.exclude = [get_rid()]
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	if hit.is_empty():
		return null
	return hit["collider"]


## Jump-only ground check (the centre ray is _ground()): four rays round the feet, so standing on an edge or a
## small perch under one side of you still lets you jump.
func _feet_ground() -> Object:
	var space := get_world_3d().direct_space_state
	for o in [Vector3(FEET_R, 0, 0), Vector3(-FEET_R, 0, 0), Vector3(0, 0, FEET_R), Vector3(0, 0, -FEET_R)]:
		var a: Vector3 = global_position + o
		var q := PhysicsRayQueryParameters3D.create(a, a + Vector3.DOWN * 1.1, ~CLIMB_LAYER & 0xFFFFFFFF)
		q.exclude = [get_rid()]
		var hit := space.intersect_ray(q)
		if not hit.is_empty() and (hit["normal"] as Vector3).y > 0.6:
			return hit["collider"]
	return null


## Walking into a wall: drop the part of the walk force that pushes into it. That push did nothing but press
## you against the wall, and its friction (0.8 x up to 4600 N) killed any jump you made there and held you
## up on walls in the air (lava_moves: wall_off, mantle tests). Only static things (walls, fixtures, frozen
## bodies): pushing props and people works as before.
func _unwall(f: Vector3) -> Vector3:
	var fl := Vector3(f.x, 0, f.z)
	if fl.length_squared() < 1.0:
		return f
	var dir := fl.normalized()
	var space := get_world_3d().direct_space_state
	for h in [-0.5, 0.0, 0.5]:
		var a: Vector3 = global_position + Vector3.UP * float(h)
		var q := PhysicsRayQueryParameters3D.create(a, a + dir * 0.55, 3)
		q.exclude = [get_rid()]
		var hit := space.intersect_ray(q)
		if hit.is_empty():
			continue
		var n: Vector3 = hit["normal"]
		var c = hit["collider"]
		if absf(n.y) > 0.4 or not (c is StaticBody3D or (c is RigidBody3D and c.freeze)):
			continue
		n.y = 0.0
		n = n.normalized()
		var d := f.dot(n)
		if d < 0.0:
			f -= n * d
		return f
	return f


func _jump(coyote: bool) -> void:
	if coyote and linear_velocity.y < 0.0:
		linear_velocity.y = 0.0   # a coyote jump off an edge you're already falling from is a full jump
	var up := JUMP
	if feel("jump"):
		var pf := prof()
		var run := clampf((Vector2(linear_velocity.x, linear_velocity.z).length() - float(pf.walk)) / (float(pf.walk) * (float(pf.sprint) - 1.0)), 0.0, 1.0)
		up = PK_JUMP + PK_JUMP_RUN * run
		_pk_rise = true
	_air_kind = AIR_JUMP
	_jump_frame = Engine.get_physics_frames()
	apply_central_impulse(Vector3.UP * up * mass)
	_jump_buf = 0.0
	_jump_cd = JUMP_CD
	_air_t = COYOTE_T + 1.0
	_set_slick(true)   # from the moment you leave the ground: a wall you bump can't eat the jump
	pk_stats.jumps += 1


# ------------------------------------------------------------------ platformer feel (every mode) + parkour (opt-in)

## The platformer feel is on unless the mode lists the part in its `feel_off` ("jump", "upright", "shadow"),
## or a mode puts it in this player's meta "feel_off" (one player: Critter Court's animals fly as before).
func feel(part: String) -> bool:
	if has_meta("feel_off") and part in get_meta("feel_off"):
		return false
	if game == null or game.mode == null:
		return true
	var off = game.mode.get("feel_off")
	return off == null or not (part in off)


## How you got into the air (server): your own jump (AIR_JUMP, set by _jump), walking off an edge (AIR_FALL),
## or anything else putting you up (AIR_LAUNCH: a trampoline, an explosion, a balloon, a shove, a knock-down).
## A launch keeps plain gravity and the old air control until you land, so every mode's launchers fly as
## tuned. In the air under gravity your upward speed only ever drops, so a rise between two ticks (other than
## your own jump's impulse) is a launch.
func _air_kind_step(on_ground: bool, rise_dv: float) -> void:
	if on_ground:
		_air_kind = AIR_NONE
	elif _air_kind == AIR_NONE:
		_air_kind = AIR_LAUNCH if linear_velocity.y > 1.0 else AIR_FALL
	elif _air_kind != AIR_LAUNCH and rise_dv > 0.05 and Engine.get_physics_frames() - _jump_frame > 2:
		_air_kind = AIR_LAUNCH
	if _air_kind == AIR_LAUNCH:
		_pk_rise = false
		_own_air_t = 0.0
	elif _air_kind != AIR_NONE:
		_own_air_t = 0.25   # (kept a moment after landing: the ground ray sees the floor a tick before the feet do)


## You stand straight like a platformer hero (server): pitch and roll are locked while you're up, so runs,
## jumps, landings and wall bumps never tip you (yaw turns as always). Unlocked (you tumble as before) while
## knocked down, held by someone, holding someone (you lean into a tug: Lawn Chairs lc_tug), drunk enough to
## wobble (mods "upright" < 1), seated, eliminated or frozen.
## Getting up, the self-righting spring brings you back near upright and the lock snaps the rest. A mode's own
## lock (prop hunt's disguise locks yaw too; a lock that was on before ours) is left alone.
func _upright() -> void:
	if freeze or axis_lock_angular_y:
		_up_own = false
		return
	var lock: bool = feel("upright") and knocked <= 0.0 and vehicle == null and not eliminated \
		and float(mods.get("upright", 1.0)) >= 1.0 and int(get_meta("grabbers", 0)) == 0 \
		and not (grab_target != null and is_instance_valid(grab_target) and grab_target.has_meta("is_player"))
	if not _up_own:
		if not lock or axis_lock_angular_x:
			return   # (axis_lock_angular_x already on and not ours: the mode's)
		if global_basis.y.angle_to(Vector3.UP) > 0.5:
			return   # still getting up: the spring does the first part
		_up_own = true
	if not lock:
		_up_own = false
		axis_lock_angular_x = false
		axis_lock_angular_z = false
		return
	var tilt := global_basis.y.angle_to(Vector3.UP)
	if tilt > 0.001:
		var f := -global_basis.z
		f.y = 0.0
		if f.length_squared() < 0.0001:
			f = facing
		global_basis = Basis.looking_at(f.normalized(), Vector3.UP)
		angular_velocity = Vector3(0, angular_velocity.y, 0)
	axis_lock_angular_x = true
	axis_lock_angular_z = true


## Air movement (platformer feel, server): you keep your take-off speed. The stick steers toward its direction at up to
## PK_AIR_STEER, never past the take-off speed (at least walk speed, at most sprint speed); pulling back slows
## you; no stick = you carry on (light drag). Returns the force to apply.
func _pk_air(mv: Vector3, hv: Vector3, walk: float, dt: float) -> Vector3:   # walk: your walk speed (no sprint in the air)
	var pf := prof()
	var cap := clampf(_air_cap, walk, walk * float(pf.sprint))
	var want: Vector3
	if mv.length_squared() > 0.01:
		want = hv.move_toward(mv * cap, float(pf.air_steer) * dt)
	else:
		want = hv.move_toward(Vector3.ZERO, PK_AIR_DRAG * dt)
	return (want - hv) * mass / dt


## This mode's movement profile row (scripts/feel/profiles.gd; party unless the mode picks another).
func prof() -> Dictionary:
	return Profiles.move(game.mode if game != null else null)


## Crisp ground control (server; shooter / platformer profiles): the force that takes you this tick to the
## velocity the profile wants. Your ground velocity is two parts:
##  - your own walking: holding the stick, it turns to the stick at once (a reversal doesn't coast through
##    zero) and grows to `spd` in t_full; over it (sprint let go, aiming) or letting go of the stick, it drops
##    at walk speed per t_stop. Something that slows you (a wall, a hit from the front) eats it first.
##  - drift from outside (a blast, a shove, a body pushing you, a mode's steady force): it keeps its own
##    direction and dies away like the old spring did (pf.accel per second), so a push still pushes, a
##    standing body can be shoved, and a steady force drifts you as much as it did on the party body.
## Only speed up to the target is ever turned to the stick: on the first tick (after a jump, a knock) your
## velocity up to `spd` counts as your own, the rest is drift. The controller never makes you faster than
## the larger of the target and the speed you already have.
func _crisp_push(mv: Vector3, hv: Vector3, spd: float, pf: Dictionary, dt: float) -> Vector3:
	var stop_rate: float = float(pf.walk) / float(pf.t_stop)
	var want := mv * spd
	var tgt := want.length()
	var own: Vector3
	var frame := Engine.get_physics_frames()
	if frame - _crisp_frame == 1:
		own = _crisp_own
		var ol := own.length()
		if ol > 0.0001:
			# what the world did to the velocity we set: the part against your walking eats your own speed
			var d_along := (hv - _crisp_nv).dot(own / ol)
			if d_along < 0.0:
				own = own / ol * maxf(ol + d_along, 0.0)
	else:
		own = hv.limit_length(spd)
	var ext := hv - own
	if tgt > 0.0001:
		var s := own.length()
		own = want.normalized() * s
		own = own.move_toward(want, (spd / float(pf.t_full) if s < tgt else stop_rate) * dt)
	else:
		own = own.move_toward(Vector3.ZERO, stop_rate * dt)
	ext *= maxf(1.0 - float(pf.accel) * dt, 0.0)
	if ext.length_squared() < 0.0025:
		ext = Vector3.ZERO
	var nv := (own + ext).limit_length(maxf(tgt, hv.length()))
	_crisp_own = own
	_crisp_nv = nv
	_crisp_frame = frame
	_crisp_dv = nv - hv
	return (nv - hv) * mass / dt


## Platformer gravity and jump height (server): heavier going up, a short hang at the top while you hold jump,
## heavier still coming down, a fall speed cap; letting go of jump while rising cuts the jump short.
## Extra gravity is a force on top of the engine's (scaled by gravity_scale, so a mode's 0 stays 0).
func _pk_vertical(b: int, on_ground: bool, dt: float) -> void:
	var vy := linear_velocity.y
	if _pk_rise:
		if vy <= 0.0:
			_pk_rise = false
		elif not (b & 1):
			_pk_rise = false
			if vy > PK_JUMP_CUT:
				linear_velocity.y = PK_JUMP_CUT
				vy = PK_JUMP_CUT
	if on_ground and not _pk_rise:
		return
	var g := get_gravity().length() * gravity_scale
	if g <= 0.0:
		return
	var k := PK_G_UP
	if absf(vy) < PK_APEX_V and (b & 1):
		k = PK_G_APEX
	elif vy < 0.0:
		k = PK_G_FALL
	var nvy := maxf(vy - g * k * dt, -PK_FALL_MAX)
	# the engine adds -g*dt itself: add only the difference
	apply_central_force(Vector3.UP * ((nvy - vy) / dt + g) * mass)

static var _fit_shape: CapsuleShape3D = null
static var _climb_shape: SphereShape3D = null


## Climbing and mantling (server, parkour on). True = it moved you this tick (no walk force, no jump).
## Numbers: scripts/feel/climb.gd. Measured: lab lava_pk_feel (games/floor_is_lava/pk_lab.gd).
func _parkour_step(mv: Vector3, hv: Vector3, ground, dt: float) -> bool:
	_regrab = maxf(_regrab - dt, 0.0)
	_leap_from_t = maxf(_leap_from_t - dt, 0.0)
	_catch_t = maxf(_catch_t - dt, 0.0)
	_pk_mv = mv
	if grab_target != null or eliminated:
		_parkour_off()
		return false
	if not _mantle.is_empty():
		if _mantle_tick(dt):
			return true
	if climbing != null:
		return _climb_tick(mv)
	if _lunge and (linear_velocity.y <= 0.5 or ground != null):
		_lunge = false
	var flat := Vector3(mv.x, 0, mv.z)
	var dir: Vector3
	if flat.length() >= 0.3:
		dir = flat.normalized()
		_catch_dir = dir
		_catch_t = float(Climb.T.catch_grace)
	elif ground == null and _air_t > 0.0 and _catch_t > 0.0:
		dir = _catch_dir   # (let go of the stick a moment ago: the catch still goes that way)
	else:
		_push_t = 0.0
		return false
	if _regrab <= 0.0 and not _lunge and flat.length() >= 0.3:
		var c = _climb_find(_leap_from if _leap_from_t > 0.0 else null)
		# on the ground you push into it; in the air anything but pushing away grabs it
		if c != null and flat.dot(-_climb_n(c)) > (0.35 if ground != null else -0.1):
			climbing = c
			pk_stats.climbs += 1
			_jump_buf = 0.0   # (the jump that carried you onto it isn't a climb jump off it)
			return _climb_tick(mv)
	if ground == null and _air_t > 0.0:
		_push_t = 0.0
		if linear_velocity.y > -float(Climb.T.catch_fall_max):
			var top = _air_ledge(dir)
			if top != null:
				_start_mantle(top, dir)
				return _mantle_tick(0.0)
	elif ground != null:
		# Walking into something: under the knee you're up it at once, at speed; waist-high (to STEP_MAX) at once
		# when you run at it (a vault), else after pushing into it for STEP_PUSH_T (you might not mean to climb).
		var feet := global_position.y - 0.85
		var top = _ledge(dir, float(Climb.T.step_low) - 0.85, STEP_MAX - 0.85, MANTLE_REACH)
		if top == null:
			_push_t = 0.0
			return false
		var h: float = top.y - feet
		var run: bool = hv.dot(dir) >= float(Climb.T.step_run_v)
		_push_t = _push_t + dt if hv.length() < 1.2 else 0.0
		if (h <= float(Climb.T.step_knee) or run or _push_t >= STEP_PUSH_T) and _jump_buf <= 0.0:
			_push_t = 0.0
			_start_mantle(top, dir, h <= float(Climb.T.step_knee))
			return _mantle_tick(0.0)
	return false


## In the air (a jump or a fall): the wider catch (catch_* in climb.gd): further out, a little higher, and
## down to the chest brushing the lip. Labs (pk_lab.gd) call it to measure the window.
func _air_ledge(dir: Vector3):
	return _ledge(dir, float(Climb.T.catch_low), float(Climb.T.catch_up), Climb.T.catch_reach)


func _parkour_off() -> void:
	climbing = null
	_lunge = false
	_mantle.clear()
	_push_t = 0.0
	_set_slick(false)


## Airborne (every mode): no friction, so you slide down walls instead of sticking to them, snagging on lips,
## or losing a jump to the wall you bump at take-off (lava_moves: mantle_26, wall_off). Back on landing.
var _fric_keep := 0.8
func _set_slick(on: bool) -> void:
	if on == _air_slick or physics_material_override == null:
		return
	_air_slick = on
	if on:
		_fric_keep = physics_material_override.friction
		physics_material_override.friction = 0.0
	else:
		physics_material_override.friction = _fric_keep


## A ledge top in direction `dir` your hands reach: between lo and hi above your centre, flat, nothing in the
## way at its height and room for your body on it. Returns the spot to stand (Vector3) or null.
func _ledge(dir: Vector3, lo: float, hi: float, reach: Array):
	var space := get_world_3d().direct_space_state
	var pos := global_position
	for r in reach:
		var a: Vector3 = pos + dir * float(r)
		var q := PhysicsRayQueryParameters3D.create(a + Vector3.UP * (hi + 0.05), a + Vector3.UP * lo, 1)
		q.exclude = [get_rid()]
		var hit := space.intersect_ray(q)
		if hit.is_empty() or (hit["normal"] as Vector3).y < 0.7 or hit["collider"].has_meta("is_player"):
			continue
		var top: Vector3 = hit["position"] + dir * 0.15
		var eye := Vector3(pos.x, top.y + 0.25, pos.z)
		var los := PhysicsRayQueryParameters3D.create(eye, top + Vector3.UP * 0.25, 3)
		los.exclude = [get_rid()]
		if not space.intersect_ray(los).is_empty():
			continue   # a wall between you and it at that height
		if not _fits(top + Vector3.UP * 0.93):
			continue
		return top
	return null


func _fits(c: Vector3) -> bool:
	if _fit_shape == null:
		_fit_shape = CapsuleShape3D.new()
		_fit_shape.radius = 0.34
		_fit_shape.height = 1.6
	var q := PhysicsShapeQueryParameters3D.new()
	q.shape = _fit_shape
	q.transform = Transform3D(Basis(), c)
	q.collision_mask = 3
	q.exclude = [get_rid()]
	return get_world_3d().direct_space_state.intersect_shape(q, 1).is_empty()


## step: a knee-high step-up (no climb pose, no mantle sound: pk_stats.steps, not .mantles).
func _start_mantle(top: Vector3, dir: Vector3, step := false) -> void:
	# how long it takes scales with how far you rise: waist-high ~0.2 s, head-high ~0.4 s (climb.gd)
	var rise := top.y + 0.9 - global_position.y
	var C: Dictionary = Climb.T
	var k := clampf((rise - float(C.mantle_rise_waist)) / (float(C.mantle_rise_head) - float(C.mantle_rise_waist)), 0.0, 1.0)
	var T := lerpf(float(C.mantle_t_waist), float(C.mantle_t_head), k)
	if rise < float(C.mantle_rise_waist):
		T *= maxf(rise / float(C.mantle_rise_waist), 0.35)   # a knee-high step: a quick hop up
	var hs := Vector2(linear_velocity.x, linear_velocity.z).length()
	if _air_t > 0.0:
		hs = maxf(hs, _air_cap)   # (a jump into a wall: the speed you took off with, not what the wall left you)
	_mantle = {"top": top, "dir": dir, "t": 0.0, "T": T, "rise": maxf(rise, 0.05), "hs": hs, "step": step}
	climbing = null
	_lunge = false
	_jump_buf = 0.0
	if step:
		pk_stats.steps += 1
	else:
		pk_stats.mantles += 1
	_set_slick(true)


## Up the face, then over the lip and out at the speed you came in, the way you hold (momentum carries
## through: no mantle ends standing still while you hold a direction). False = done (or gave up after
## MANTLE_MAX_T): normal movement this tick.
func _mantle_tick(dt: float) -> bool:
	_mantle.t = float(_mantle.t) + dt
	var top: Vector3 = _mantle.top
	var dir: Vector3 = _mantle.dir
	var pos := global_position
	var want_y := top.y + 0.9
	var flat := Vector3(top.x - pos.x, 0, top.z - pos.z)
	var held := Vector3(_pk_mv.x, 0, _pk_mv.z)
	var hold := held.length() >= 0.3
	# out of the mantle: the way you hold (if it's not back off the ledge), at your run-up speed (at least a walk)
	var out_dir := held.normalized() if hold and held.normalized().dot(dir) > -0.2 else dir
	var out_v := 0.0
	if hold:
		var pf := prof()   # (the mode's profile row: party is SPEED / SPRINT)
		var walk := float(pf.walk) * (float(pf.sprint) if _pk_sprint else 1.0) * clampf(held.length(), 0.0, 1.0)
		out_v = clampf(maxf(float(_mantle.hs), walk), float(Climb.T.mantle_fwd_min), float(Climb.T.mantle_exit_max))
	var past := -flat.dot(dir)   # how far your centre is past the stand spot (top is 0.15 m in from the lip)
	var up_done := pos.y >= want_y - 0.08
	if float(_mantle.t) > MANTLE_MAX_T or (up_done and (past >= -0.12 if hold else flat.length() < 0.1)):
		_mantle.clear()
		_jump_cd = maxf(_jump_cd, 0.1)
		if hold:
			# a narrow perch (a beam, a lamp): no floor a step ahead = you stop on it instead of running off
			var ahead := global_position + out_dir * float(Climb.T.mantle_edge_look)
			var q := PhysicsRayQueryParameters3D.create(ahead, ahead + Vector3.DOWN * 1.2, 1)
			q.exclude = [get_rid()]
			if get_world_3d().direct_space_state.intersect_ray(q).is_empty():
				out_v = minf(out_v, float(Climb.T.mantle_edge_v))
			linear_velocity = out_dir * out_v
			last_v = linear_velocity
		return false
	var v: Vector3
	if not up_done:
		var vy := minf(float(_mantle.rise) / float(_mantle.T) * 1.2, float(Climb.T.mantle_up_max))
		vy = minf(vy, (want_y - pos.y) * 20.0 + 1.0)
		# over the lip already (feet near the top): carry on forward while you finish rising
		# (the rounded feet ride over a lip they're within ~0.3 m of: full speed from there, a gentle press before)
		var clear := clampf(1.0 - (top.y - 0.3 - (pos.y - 0.85)) / 0.5, 0.25, 1.0)
		var fwd := (out_v if hold else MANTLE_FWD) * clear
		v = dir * fwd + Vector3.UP * vy
	elif hold:
		v = (dir * 0.5 + out_dir * 0.5).normalized() * out_v + Vector3.UP * 0.2
	else:
		v = flat.normalized() * minf(MANTLE_FWD, flat.length() * 14.0 + 0.4) + Vector3.UP * 0.2
	linear_velocity = v
	last_v = v
	apply_central_force(-get_gravity() * mass)
	return true


## The climb volume round your chest (CLIMB_LAYER), or null. `skip`: one you just leapt off (not yet).
func _climb_find(skip = null):
	if _climb_shape == null:
		_climb_shape = SphereShape3D.new()
		_climb_shape.radius = 0.45
	var q := PhysicsShapeQueryParameters3D.new()
	q.shape = _climb_shape
	q.transform = Transform3D(Basis(), global_position + Vector3.UP * 0.25)
	q.collision_mask = CLIMB_LAYER
	var hits := get_world_3d().direct_space_state.intersect_shape(q, 4)
	if hits.is_empty():
		return null
	var first = null
	for h in hits:
		if h["collider"] == climbing:
			return climbing
		if first == null and h["collider"] != skip:
			first = h["collider"]
	return first


## Outward normal of a climb volume: its meta "climb_n" (ladders, climbing walls), or away from its axis (ropes).
func _climb_n(c) -> Vector3:
	var n: Vector3 = c.get_meta("climb_n", Vector3.ZERO)
	if n == Vector3.ZERO:
		n = global_position - c.global_position
		n.y = 0.0
		n = n.normalized() if n.length() > 0.05 else -facing
	return n


## On a ladder / rope: push toward it = up, away = down (or step off at the bottom), sideways along a
## ladder; jump = leap off (toward where you push); at the top you get off onto whatever's there.
func _climb_tick(mv: Vector3) -> bool:
	var cur = _climb_find()
	var flat := Vector3(mv.x, 0, mv.z)
	if cur == null:
		var was = climbing
		climbing = null
		if linear_velocity.y > 0.5 and was != null:
			var t: Array = _top_out(flat, Vector3.ZERO)
			if not t.is_empty():
				_start_mantle(t[0], t[1])
				return _mantle_tick(0.0)
		return false
	climbing = cur
	var n := _climb_n(cur)
	if _jump_buf > 0.0:
		# Climb jumps (game_feel_guide.md): stick toward the climb (up) = a lunge up it (you catch it again at the
		# top, or the ledge over it); sideways along a wall = a leap across a gap (the next climb catches you
		# sooner than this one); away or no stick = the wall leap out, with full air control after.
		var j_side := n.cross(Vector3.UP)
		var j_rope: bool = cur.get_meta("climb_n", Vector3.ZERO) == Vector3.ZERO
		var toward_j := flat.dot(-n) if flat.length() > 0.3 else 0.0
		var side_j := flat.dot(j_side) if flat.length() > 0.3 and not j_rope else 0.0
		_leap_from = cur
		_leap_from_t = CLIMB_REGRAB
		if toward_j > 0.5 and toward_j >= absf(side_j):
			var g := get_gravity().length() * gravity_scale
			linear_velocity = Vector3.UP * sqrt(2.0 * g * PK_G_UP * float(Climb.T.lunge_rise)) - n * 0.4
			_lunge = true
			_regrab = float(Climb.T.lunge_regrab)
			_leap_from_t = 0.0   # (the same climb catches you again at the top of the lunge)
		elif absf(side_j) > 0.5:
			var ls: Vector2 = Climb.T.leap_side
			linear_velocity = j_side * signf(side_j) * ls.x + Vector3.UP * ls.y
			_regrab = float(Climb.T.lunge_regrab)
		else:
			var out := n
			if flat.length() > 0.3 and flat.dot(-n) < 0.5:
				out = flat.normalized()
			linear_velocity = out * CLIMB_LEAP.x + Vector3.UP * CLIMB_LEAP.y
			_regrab = CLIMB_REGRAB
		last_v = linear_velocity
		climbing = null
		_jump_buf = 0.0
		_jump_cd = JUMP_CD
		_air_t = COYOTE_T + 1.0
		pk_stats.jumps += 1
		return true
	var toward := flat.dot(-n)
	var vy := 0.0
	var climb_v: float = Climb.T.climb_sprint if _pk_sprint else CLIMB_SPEED   # two gears: sprint = the fast one
	if toward > 0.3:
		vy = climb_v * clampf(toward * 1.3, 0.0, 1.0)
	elif toward < -0.3:
		if _air_t <= 0.0:
			climbing = null
			_regrab = 0.3
			return false   # at the bottom: step off
		vy = -climb_v
	var top_y: float = float(cur.get_meta("climb_top", INF))
	if vy > 0.0 and global_position.y + 0.25 >= top_y:
		var t: Array = _top_out(flat, n)
		if not t.is_empty():
			_start_mantle(t[0], t[1])
			return _mantle_tick(0.0)
		vy = 0.0   # nothing to get onto: you stay at the top
	var v := Vector3.UP * vy
	var rope: bool = cur.get_meta("climb_n", Vector3.ZERO) == Vector3.ZERO
	if not rope:
		var side_dir := n.cross(Vector3.UP)
		v += side_dir * flat.dot(side_dir) * (float(Climb.T.climb_side_sprint) if _pk_sprint else CLIMB_SIDE)
		v += -n * 0.3   # hug the ladder
	else:
		var d := Vector2(global_position.x - cur.global_position.x, global_position.z - cur.global_position.z).length()
		v += -n * clampf((d - 0.35) * 4.0, -1.0, 1.5)
	linear_velocity = v
	last_v = v
	apply_central_force(-get_gravity() * mass)
	facing = -n
	return true


## Getting off the top of a climb: the best place to stand within reach, trying where you push first, then
## straight ahead (into the ladder), then the sides and behind. [spot, direction] or [].
func _top_out(flat: Vector3, n: Vector3) -> Array:
	var dirs: Array = []
	if flat.length() > 0.3:
		dirs.append(flat.normalized())
	if n != Vector3.ZERO:
		dirs.append(-n)
		dirs.append(n.cross(Vector3.UP))
		dirs.append(-n.cross(Vector3.UP))
		dirs.append(n)
	for k in 8:
		dirs.append(Vector3(cos(k * TAU / 8.0), 0, sin(k * TAU / 8.0)))
	for d in dirs:
		var top = _ledge(d, -1.0, MANTLE_UP + 0.2, Climb.T.topout_reach)
		if top != null:
			return [top, d]
	return []


func _query(center: Vector3, r: float) -> Array:
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = r
	q.shape = s
	q.transform = Transform3D(Basis(), center)
	q.exclude = [get_rid()]
	# (not the picking-only layers 22-23: machine buttons and their PLAY zones (casino buttons.gd, world_buttons). A
	# bar rail and its stools are dozens of those, and they filled the 32 results before the mug on the counter)
	q.collision_mask = 0xFFFFFFFF & ~((1 << 21) | (1 << 22))
	var seen := {}
	var out: Array = []
	for h in get_world_3d().direct_space_state.intersect_shape(q, 32):
		var c = h["collider"]
		if c is RigidBody3D and not seen.has(c):
			seen[c] = true
			out.append(c)
	return out


static func _size_of(c) -> float:
	if c.has_meta("is_player"):
		return 0.4
	var r = c.get("radius")
	return float(r) if r != null else 0.5


## Coming at you: a catch. It has to be moving itself (sprinting at something that sits still isn't
## a catch) and closing on you.
func _flying_at_me(c) -> bool:
	var v: Vector3 = c.linear_velocity - linear_velocity
	if v.length() <= CATCH_SPEED or (c.linear_velocity as Vector3).length() <= CATCH_SPEED:
		return false
	return v.dot(global_position - c.global_position) > 0.0


## ...and about to arrive (closest approach within CATCH_TTC s): only then it counts from further away.
func _arriving(c) -> bool:
	if not _flying_at_me(c):
		return false
	var v: Vector3 = c.linear_velocity - linear_velocity
	return v.dot(global_position - c.global_position) / v.length_squared() < CATCH_TTC


## Best thing to grab: what your camera points at, within reach (about 2 m). Things flying at you
## count from a bit further, so you can catch them. Shown to the player as a marker.
func _grab_candidate():
	if scripted:
		return _grab_candidate_legacy()
	var chest := global_position + Vector3.UP * 0.3
	var eye := _aim_eye(chest)   # angles from the camera ray (screen centre), distances from the chest
	var look := aim if aim.length() > 0.1 else aim_flat
	var best = null
	var bs := 1e9
	for c in _query(chest + aim_flat * 1.0, REACH + 0.9):
		if c.get_meta("nograb", false) or (c.freeze and not c.get_meta("grab_frozen", false)) or c.get("vehicle") != null and c.vehicle != null:
			continue
		if c.has_meta("is_player") and c.grab_immune > 0.0:
			continue   # just wriggled free
		if not _may_touch(c):
			continue
		var to: Vector3 = c.global_position - chest
		var d := maxf(0.0, to.length() - _size_of(c))   # about the distance to its near side
		var flying := _flying_at_me(c)
		if d > REACH + (CATCH_BONUS if flying and _arriving(c) else 0.0):
			continue
		var flat := Vector3(to.x, 0, to.z)
		if flat.length() > 0.5 and aim_flat.angle_to(flat) > deg_to_rad(100.0):
			continue   # behind you
		var lv: Vector3 = c.global_position - eye
		var ang := 0.0 if lv.length() < 0.05 else look.angle_to(lv.normalized())
		var score := d * 0.6 + ang * 1.2 - (1.5 if flying else 0.0)
		if score < bs:
			bs = score
			best = c
	return best


## The old pick (bots and lab scripts are tuned for it): close and in front, about 1.5 m.
func _grab_candidate_legacy():
	var best = null
	var bs := 1e9
	for c in _query(global_position + aim_flat * 0.6 + Vector3.DOWN * 0.1, 1.0):
		if c.get_meta("nograb", false) or c.get("vehicle") != null and c.vehicle != null:
			continue
		if c.has_meta("is_player") and c.grab_immune > 0.0 or not _may_touch(c):
			continue
		var to: Vector3 = c.global_position - global_position
		to.y = 0.0
		var d := to.length()
		var ang := 0.0 if d < 0.05 else aim_flat.angle_to(to / d)
		var score := d + ang * 0.7
		if score < bs:
			bs = score
			best = c
	return best


func _grab(best) -> void:
	var chest := global_position + Vector3.UP * 0.3
	var gp: Vector3 = best.global_position
	var q := PhysicsRayQueryParameters3D.create(chest, best.global_position)
	q.exclude = [get_rid()]
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	if not hit.is_empty() and hit["collider"] == best:
		gp = hit["position"]
	if _flying_at_me(best):
		# Caught it: it stops dead in your hands.
		best.linear_velocity = linear_velocity
		best.angular_velocity *= 0.2
		if best.get("last_v") != null:
			best.last_v = best.linear_velocity
		game.fx("poof", gp, 0.5)
		if game.mode.has_method("on_catch"):
			game.mode.on_catch(self, best)
	grab_target = best
	grab_local = best.to_local(gp)
	grab_time = 0.0
	charge = -1.0
	# A mode can hand you something (a catch) while you aren't pressing grab: then it stays in your hands.
	grab_mode = 1 if (prev_buttons & 2) else 3
	grab_yaw = best.global_basis.get_euler().y - _yaw_of(facing)
	if best.has_meta("tool") and not best.has_meta("haul"):
		grab_yaw = 0.0  # tools point where you face (a rope you heave is a tool, but stays a rope)
	best.set_meta("grabbers", int(best.get_meta("grabbers", 0)) + 1)
	best.set_meta("last_toucher", peer_id)
	_gpress = -1.0
	_plan = {}
	_plan_ok_run = 0
	if not scripted and best is PhysicsBody3D:
		# You and what you hold stop pushing each other (until NOCOLLIDE_AFTER after you let go).
		_nocol.erase(best)
		add_collision_exception_with(best)
		_exc[best] = true
		best.add_collision_exception_with(self)
	if is_instance_valid(game.mode) and game.mode.has_method("on_grab"):
		game.mode.on_grab(self, best)


static func _yaw_of(dir: Vector3) -> float:
	return atan2(-dir.x, -dir.z)


## Let go. thrown: it was a throw (for the mode's on_release); notify = false: the caller tells the mode.
func _release(thrown := false, notify := true) -> void:
	var t = grab_target
	if is_instance_valid(t):
		t.set_meta("grabbers", maxi(0, int(t.get_meta("grabbers", 1)) - 1))
		if _exc.has(t):   # (not get_collision_exceptions(): it errors once a past exception was freed)
			_nocol[t] = NOCOLLIDE_AFTER
	grab_target = null
	grab_mode = 0
	charge = -1.0
	_gpress = -1.0
	_plan = {}
	_plan_ok_run = 0
	if notify and is_instance_valid(t):
		_notify_release(t, thrown)


func _carry(dt: float) -> void:
	grab_time += dt
	var t = grab_target
	if not scripted and grab_mode == 3 and t.mass < CENTER_GRIP_KG and not t.has_meta("is_player") and not t.has_meta("tool"):
		# Kept in your hands: a light thing slides into the middle of your grip.
		grab_local = grab_local.lerp(local_box(t).get_center(), 1.0 - exp(-dt * 3.0 / CENTER_GRIP_T))
	var gp: Vector3 = t.to_global(grab_local)
	var hold := _hold_point(t, gp)
	# A little extra slack just after grabbing: things up to 2 m away get pulled in (magnet).
	var slack := 3.2 if t.has_meta("haul") else (REACH + 1.0 if grab_time < 0.6 else 2.4)
	var gap := hold - gp
	if _classed(t) and carry_class(t).over:
		gap.y = 0.0   # dragged along the floor: only how far behind you it trails counts
	if gap.length() > slack:
		_release()
		_feedback("Lost grip", "pop")
		return
	if t.has_meta("is_player"):
		if grab_time > PLAYER_GRAB_LIMIT:
			_release()
			t.grab_immune = PLAYER_GRAB_IMMUNE   # they wriggled free: a moment's peace
			return
		t.knocked = maxf(t.knocked, 0.25)
		var fr := clampf(grab_time / PLAYER_GRAB_LIMIT, 0.0, 1.0)
		var tick := Engine.get_physics_frames()
		t._held_frac = maxf(fr, t._held_frac) if t._held_tick == tick else fr
		t._held_tick = tick
	var m: float = t.mass
	var r: Vector3 = gp - t.global_position
	var rel: Vector3 = t.linear_velocity + t.angular_velocity.cross(r) - linear_velocity
	var n := maxi(1, int(t.get_meta("grabbers", 1)))
	var f: Vector3
	if _classed(t):
		# Weight support apart from the spring: each carrier holds up its share of what all of them can
		# lift; the critically damped spring gets the rest of its strength at right angles to that
		# (|support + spring| <= strength when it pulls sideways; at least a quarter of it).
		var c := carry_class(t)
		var wn: float = c.wn
		var support := minf(m * 9.8, strength() * n) / n
		# Each of the n carriers pulls with 1/n of the spring, so together it stays one critically damped
		# spring at wn. (Every carrier pulling with all of it made n carriers a spring at wn * sqrt(n)
		# damped n times over: past 60 Hz stability from ~4 carriers on a light thing, which blew up when
		# 16 Yard Sale bots fought over one item, ys_big.)
		# The spring pulls at the grip point, where the thing moves as if it weighed less (it also turns):
		# 1 / (1/m + r^2/I). Held at the skin of a small light thing (a 1 kg water balloon: half its mass
		# there) the full light-class spring damped it past what a 60 Hz step can take: it spun at Jolt's
		# cap (47 rad/s) and shook at 10 m/s in your hands, and a throw, which adds to its speed, went
		# anywhere (tug_balloon). Soften it just enough that one step's damping stays under 1.
		var ii: Basis = t.get_inverse_inertia_tensor()
		var inv_i := maxf(ii.x.length(), maxf(ii.y.length(), ii.z.length()))
		var m_at := 1.0 / (1.0 / m + r.length_squared() * inv_i)
		var km := m * minf(1.0, m_at / (2.0 * wn * dt * m))
		var spring := ((hold - gp) * (wn * wn * km) - rel * (2.0 * wn * km)) / n
		if c.over:
			# Too heavy to lift: drag it. Take most of its weight off the floor and pull sideways only
			# (it can't be lifted onto anything); the two together stay under your strength.
			support = strength() * DRAG_SUPPORT
			spring.y = 0.0
			spring = spring.limit_length(strength() * DRAG_PULL)
		else:
			spring = spring.limit_length(maxf(sqrt(maxf(strength() * strength() - support * support, 0.0)), strength() * 0.25))
		f = spring + Vector3.UP * support
	else:
		f = (hold - gp) * (120.0 * m) - rel * (18.0 * m) + Vector3.UP * (m * 9.8 / n)
		f = f.limit_length(strength())
	t.apply_force(f, r)
	apply_central_force(-f * 0.5)
	t.set_meta("last_toucher", peer_id)
	if t.has_meta("is_player"):
		return
	# Keep the object level, and turning with you when you carry it alone.
	var q_cur: Quaternion = t.global_basis.get_rotation_quaternion()
	var yaw: float = _yaw_of(facing) + grab_yaw if (n == 1 or t.has_meta("tool") and not t.has_meta("haul")) else t.global_basis.get_euler().y
	var q_err := Quaternion(Vector3.UP, yaw) * q_cur.inverse()
	if q_err.w < 0.0:
		q_err = Quaternion(-q_err.x, -q_err.y, -q_err.z, -q_err.w)
	var err := Vector3(q_err.x, q_err.y, q_err.z) * 2.0
	# m * 0.35 stands in for its inertia; never more than ~6.7x its real inertia, so the 9/s damping stays
	# under one step's worth at 60 Hz. (A 1 kg water balloon's real inertia is ~0.01: m * 0.35 damped it
	# ~6x past stable, it spun at 40 rad/s and shook at 5 m/s in your hands, and a throw, which adds to its
	# speed, went anywhere: tug_balloon. The stiffer light-class carry made it show.)
	var lii: Basis = t.get_inverse_inertia_tensor()
	var linv := maxf(lii.x.length(), maxf(lii.y.length(), lii.z.length()))
	var inertia := minf(m * 0.35, 1.0 / (9.0 * dt * maxf(linv, 1e-6)))
	var tq: Vector3 = (err * 40.0 - t.angular_velocity * 9.0) * inertia
	t.apply_torque(tq.limit_length(strength() * 0.6 / n))


## Plain props carry by weight class; people, ropes (haul) and mode tools keep the old spring and speed.
func _classed(t) -> bool:
	return t != null and is_instance_valid(t) and not t.has_meta("is_player") and not t.has_meta("haul") and not t.has_meta("tool")


## The weight class of what you carry: {wn, speed, over} (over = heavier than its carriers can lift).
func carry_class(t) -> Dictionary:
	var n := maxi(1, int(t.get_meta("grabbers", 1)))
	var m: float = t.mass
	if m * 9.8 > strength() * n:
		return {"wn": 10.0, "speed": CARRY_SPEED_OVER, "over": true}
	var per := m / n
	for c in CARRY_CLASSES:
		if per < c[0]:
			return {"wn": c[1], "speed": c[2], "over": false}
	return {"wn": 10.0, "speed": 0.6, "over": false}


## Walking speed factor while you hold something.
func carry_speed() -> float:
	if not _classed(grab_target):
		return CARRY_SPEED_OTHER
	return float(carry_class(grab_target).speed)


## Sprint works while you carry something light (under CARRY_CLASSES[0]'s load, a plain prop).
func carry_sprint() -> bool:
	if not _classed(grab_target):
		return false
	var c := carry_class(grab_target)
	return not c.over and float(c.speed) >= float(CARRY_CLASSES[0][2])


# ------------------------------------------------------------------ throwing

## Launch velocity for a throw with wind-up c (0 = tap, 1 = full). Light things fly fastest; people fly
## well (it's a party game). With a camera (people): it arcs to the crosshair (scripts/aim.gd), the low
## arc if the wind-up reaches, else the one that comes closest. Bots / labs / old clients (no camera):
## along the aim, tipped up a bit so looking level gives a nice lob.
func throw_velocity(c: float, t = null) -> Vector3:
	if t == null:
		t = grab_target
	var m: float = t.mass if t != null else 5.0
	var k := 0.75 if t != null and t.has_meta("is_player") else clampf(sqrt(10.0 / maxf(m, 0.1)), 0.35, 1.0)
	var speed := lerpf(THROW_MIN, THROW_MAX, c) * k
	var inherit := Vector3(linear_velocity.x, 0, linear_velocity.z) * 0.5
	var cp := crosshair(t)
	if not cp.is_empty():
		var p0: Vector3 = t.global_position if t != null and is_instance_valid(t) else global_position
		# Its centre goes to the point lifted off the surface by its own half size, so it touches down
		# right under the dot instead of short of it.
		var low := 0.15
		if t != null and is_instance_valid(t):
			low = 0.85 if t.has_meta("is_player") else local_box(t).size[local_box(t).size.min_axis_index()] * 0.5
		var to: Vector3 = cp.p + cp.n * low
		return Aim.launch_dir(p0, to, speed, Aim.gravity_of(t), Aim.drag_of(t), cp.lob, aim_flat) * speed + inherit
	var pitch := clampf(asin(clampf(aim.y, -1.0, 1.0)) + 0.35, -0.35, 1.15)
	var dir := aim_flat * cos(pitch) + Vector3.UP * sin(pitch)
	return dir * speed + inherit


## Server: where this player's crosshair points ({"p", "lob", "hit"}, scripts/aim.gd cam_point), ignoring
## you and `held` (and what's taped to it). {} without a camera (bots, labs, old clients). Cached per tick.
func crosshair(held = null) -> Dictionary:
	if not has_cam or scripted or not is_inside_tree():
		return {}
	var key := [Engine.get_physics_frames(), aim, cam_o, held.get_instance_id() if held != null and is_instance_valid(held) else 0]
	if _xh_key == key:
		return _xh
	var ex := [get_rid()]
	if held != null and is_instance_valid(held):
		ex.append(held.get_rid())
		for o in game.taped_group(held):
			ex.append(o.get_rid())
	_xh = Aim.cam_point(get_world_3d().direct_space_state, get_tree(), cam_o, aim, ex)
	_xh_key = key
	return _xh


## Where a throw from `p0` at `v0` comes down (what the arc preview shows).
func throw_landing(p0: Vector3, v0: Vector3, t = null) -> Vector3:
	var space := get_world_3d().direct_space_state
	var ex := [get_rid()]
	if t != null and is_instance_valid(t):
		ex.append(t.get_rid())
		for o in game.taped_group(t):   # things taped to it fly with it (a stacked tower): not obstacles
			ex.append(o.get_rid())
	# Follow its lowest point, so the ring marks where it actually touches down.
	var low := 0.15
	if t != null and is_instance_valid(t) and not t.has_meta("is_player"):
		var bs := local_box(t).size
		low = minf(bs.x, minf(bs.y, bs.z)) * 0.5
	elif t != null:
		low = 0.85
	var p := p0 + Vector3.DOWN * low
	var v := v0
	var drag: float = 1.0 - (0.1 + (t.linear_damp if t != null and is_instance_valid(t) else 0.0)) * 0.05   # project + body damping
	for i in 60:
		var nv := (v + Vector3.DOWN * 9.8 * 0.05) * drag
		var np := p + (v + nv) * 0.5 * 0.05
		var q := PhysicsRayQueryParameters3D.create(p, np)
		q.exclude = ex
		q.collision_mask = 1
		var hit := space.intersect_ray(q)
		if not hit.is_empty():
			return hit["position"]
		p = np
		v = nv
	return p


## Throw what you hold. c = wind-up 0..1.
func throw(c: float) -> void:
	var t = grab_target
	var v := throw_velocity(c, t)
	_release(true, false)
	grab_lock = true
	t.linear_velocity = v
	t.angular_velocity *= 0.3
	if t.get("last_v") != null and not t.has_meta("is_player"):
		t.last_v = v   # the throw itself isn't a bump
	if t.has_meta("is_player"):
		t.knock(1.5)
	slap_anim = 0.25
	_notify_release(t, true)


## The old instant throw (bots and lab scripts aim for this one).
func _throw_legacy() -> void:
	var t = grab_target
	_release(true, false)
	grab_lock = true
	var m := minf(t.mass, 35.0)
	var up := 3.5 + clampf(aim.y, -0.3, 0.8) * 8.0
	t.apply_central_impulse((aim_flat * 7.0 + Vector3.UP * up) * m)
	if t.has_meta("is_player"):
		t.knock(1.5)
	slap_anim = 0.25
	_notify_release(t, true)


## Bots: throw what you hold so it lands on `to` (as a perfectly judged wind-up would).
func throw_at(to: Vector3) -> void:
	var t = grab_target
	if t == null:
		return
	var flat := Vector3(to.x - global_position.x, 0, to.z - global_position.z)
	if flat.length() > 0.05:
		aim_flat = flat.normalized()
	var best_c := 1.0
	var aim_at_best := aim
	var best_e := 1e9
	for pi in 6:
		for ci in 11:
			var ap := minf(pi * 0.15, deg_to_rad(40.0))   # aims a camera can make (camera_rig.gd PITCH_MAX)
			aim = (aim_flat * cos(ap) + Vector3.UP * sin(ap)).normalized()
			var c := ci / 10.0
			var land := throw_landing(t.global_position, throw_velocity(c, t), t)
			var e := land.distance_to(to)
			if e < best_e:
				best_e = e
				best_c = c
				aim_at_best = aim
	aim = aim_at_best
	throw(best_c)



# ------------------------------------------------------------------ placing

## Collision box of a body in its own frame (cached).
static func local_box(t) -> AABB:
	if t.has_meta("_lbox"):
		return t.get_meta("_lbox")
	var bb := AABB()
	var first := true
	for c in t.get_children():
		if not (c is CollisionShape3D) or c.shape == null:
			continue
		var s: Shape3D = c.shape
		var b := AABB(Vector3.ONE * -0.25, Vector3.ONE * 0.5)
		if s is BoxShape3D:
			b = AABB(-s.size * 0.5, s.size)
		elif s is SphereShape3D:
			b = AABB(Vector3.ONE * -s.radius, Vector3.ONE * s.radius * 2.0)
		elif s is CylinderShape3D:
			b = AABB(Vector3(-s.radius, -s.height * 0.5, -s.radius), Vector3(s.radius * 2.0, s.height, s.radius * 2.0))
		elif s is CapsuleShape3D:
			b = AABB(Vector3(-s.radius, -s.height * 0.5, -s.radius), Vector3(s.radius * 2.0, s.height, s.radius * 2.0))
		elif s is ConvexPolygonShape3D and s.points.size() > 0:
			b = AABB(s.points[0], Vector3.ZERO)
			for pt in s.points:
				b = b.expand(pt)
		b = c.transform * b
		bb = b if first else bb.merge(b)
		first = false
	if first:
		bb = AABB(Vector3.ONE * -0.25, Vector3.ONE * 0.5)
	t.set_meta("_lbox", bb)
	return bb


## Can this be set down with the ghost? (Not people, tools, ropes, or things taped to something.)
func can_place(t) -> bool:
	if t == null or not is_instance_valid(t) or t.has_meta("is_player") or t.has_meta("tool") or t.has_meta("haul"):
		return false
	if t.has_meta("noplace") or int(t.get_meta("taped", 0)) > 0 or not game.mode.allow_place:
		return false
	if int(t.get_meta("grabbers", 0)) > 1:
		return false   # carried together: one player's tap must not pull it out of everyone's hands
	return true


## Where the thing you carry would be set down: on the surface your camera points at (within 3 m),
## sitting upright, turned the way you carry it, stacked on whatever is there.
## {"xf": Transform3D, "box": AABB, "ok": bool, "why": String} or {} when it can't be placed at all.
## why (when not ok): "Too heavy", "Snagged" (not in your hands), "Blocked" (a wall or fence between
## you and the spot), "No room", "Too far".
func place_plan(t = null) -> Dictionary:
	if t == null:
		t = grab_target
	if not can_place(t):
		return {}
	if game.mode.has_method("place_plan"):
		var mp = game.mode.place_plan(self, t)
		if mp != null:
			return mp
	var box := local_box(t)
	var basis := Basis(Vector3.UP, _yaw_of(facing) + grab_yaw)
	var space := get_world_3d().direct_space_state
	var ex := [get_rid(), t.get_rid()]
	var eye := _aim_eye(global_position + Vector3.UP * 0.5)   # the camera ray (screen centre), when known
	var look := aim if aim.length() > 0.1 else (aim_flat + Vector3.DOWN * 0.5).normalized()
	var rq := PhysicsRayQueryParameters3D.create(eye, eye + look * (PLACE_REACH + 1.5))
	rq.exclude = ex
	rq.collision_mask = 1
	var hit := space.intersect_ray(rq)
	var p: Vector3 = hit["position"] if not hit.is_empty() else eye + look * 2.0
	var feet := global_position.y - 0.85
	var half := Vector2(box.size.x, box.size.z).length() * 0.5
	var flat := Vector3(p.x - global_position.x, 0, p.z - global_position.z)
	var dir := flat.normalized() if flat.length() > 0.05 else aim_flat
	var d := flat.length()
	if not hit.is_empty() and (hit["normal"] as Vector3).y < 0.5:
		d -= half + 0.05   # looking at a wall: set it down in front of the wall
	d = clampf(d, 0.45 + half, PLACE_REACH)
	var xz := global_position + dir * d
	var top := maxf(p.y, feet) if d < PLACE_REACH else feet + 0.3
	var shape := BoxShape3D.new()
	shape.size = (box.size - Vector3.ONE * 0.04).max(Vector3.ONE * 0.05)
	var sq := PhysicsShapeQueryParameters3D.new()
	sq.shape = shape
	sq.exclude = ex
	sq.collision_mask = 1
	var off := basis * box.get_center()
	var ok := false
	var why := "No room"
	var rest := Vector3.ZERO
	for lift: float in [box.size.y * 0.5 + 0.8, box.size.y * 0.5 + 0.06]:
		var start := Vector3(xz.x, top + lift, xz.z)
		var motion: Vector3 = Vector3.DOWN * (lift + 2.5)
		sq.transform = Transform3D(basis, start)
		sq.motion = motion
		var r := space.cast_motion(sq)
		if r.size() < 2 or r[0] <= 0.0 and r[1] <= 0.0:
			continue   # starts inside something: try lower
		if r[0] >= 1.0:
			why = "Too far"
			break      # nothing under it within reach (a ledge, the canal)
		rest = start + motion * r[0]
		ok = true
		break
	var bottom := rest.y - box.size.y * 0.5
	if ok and (bottom - feet > 2.3 or bottom - feet < -2.0):
		ok = false
		why = "Too far"
	var chest := global_position + Vector3.UP * 0.3
	if ok:
		# Line of sight from your chest: no setting things down through a fence or a wall.
		var lq := PhysicsRayQueryParameters3D.create(chest, rest)
		lq.exclude = ex
		lq.collision_mask = 1
		var lh := space.intersect_ray(lq)
		if not lh.is_empty() and lh["collider"] is StaticBody3D:
			ok = false
			why = "Blocked"
	if not ok:
		rest = Vector3(xz.x, maxf(top, feet) + box.size.y * 0.5, xz.z)
	if t == grab_target:
		# Setting it down is a teleport: only for things you really have in your hands.
		if t.mass * 9.8 > _lift_cap(t):
			ok = false
			why = "Too heavy"
		else:
			var gp: Vector3 = t.to_global(grab_local)
			if gp.distance_to(_hold_point(t, gp)) > PLACE_GRIP:
				ok = false
				why = "Snagged"
	return {"xf": Transform3D(basis, rest - off + Vector3.UP * 0.02), "box": box, "ok": ok, "why": "" if ok else why}


## Tap grab while you have something in your hands: set it down where the ghost is (or just let go).
func put_down() -> void:
	var t = grab_target
	var pl := place_plan(t)
	if pl.get("ok", false):
		set_down(t, pl.xf)
	else:
		_release()
		t.linear_velocity = linear_velocity * 0.5
	grab_lock = true


## Put a body exactly at `xf`, still. Everyone holding it lets go.
func set_down(t, xf: Transform3D) -> void:
	for q in game.players_by_peer.values():
		if is_instance_valid(q) and q.grab_target == t:
			q._release()
			q.grab_lock = true
	t.global_transform = xf
	t.linear_velocity = Vector3.ZERO
	t.angular_velocity = Vector3.ZERO
	if t.get("last_v") != null:
		t.last_v = Vector3.ZERO
	t.set_meta("last_toucher", peer_id)
	game.fx("poof", xf.origin, 0.35)
	if game.mode.has_method("on_placed"):
		game.mode.on_placed(self, t)


## Use while holding: a mode can take it over (Duct Tape Bridge snaps planks). Otherwise: set it
## down at the ghost and tape it to what it lands on/against ("place + tape"); with no ghost, tape
## it where it is.
func _use_held() -> void:
	var t = grab_target
	if game.mode.has_method("on_use_held") and game.mode.on_use_held(self, t):
		return
	if not game.mode.allow_tape or not is_instance_valid(t) or t != grab_target:
		return
	if t.has_meta("is_player"):
		return
	if not scripted:
		var pl := place_plan(t)
		if pl.get("ok", false):
			set_down(t, pl.xf)
			grab_lock = true
			_tape(t, false)
			return
	_tape(t, true)


## A mode can put a body out of other players' reach: meta "touch_only" = the one peer id that may grab or
## slap it (the casino, 2026-12-03: a player playing a machine is touch_only themselves, the craps dice -1, a
## scratcher its buyer: nobody messes with anyone else's game).
func _may_touch(c) -> bool:
	return not c.has_meta("touch_only") or int(c.get_meta("touch_only")) == peer_id


func _slap() -> void:
	facing = aim_flat   # slap where you're looking
	slap_cd = 0.4
	slap_anim = 0.25
	for c in _query(global_position + facing * 0.8, 0.75):
		if not _may_touch(c):
			continue
		if c.has_meta("is_player"):
			if c.vehicle != null or benched:
				continue
			c.apply_central_impulse((facing * 6.0 + Vector3.UP * 2.5) * c.mass)
			# KNOCK_IMMUNE: down from a slap, or just up from one = shoved, not knocked (no stun-lock).
			if not c._slap_ko and c.slap_immune <= 0.0:
				c.knock(0.8)
				c._slap_ko = true
			game.on_slap(self, c)
		else:
			c.apply_central_impulse((facing * 5.0 + Vector3.UP * 2.0) * minf(c.mass, 25.0))
			c.set_meta("last_toucher", peer_id)


## Duct tape: weld `t` to whatever it is touching.
## Nothing new to tape it to? Then rip off the tape that's already on it (if `rip`).
func _tape(t, rip: bool) -> void:
	if t.has_meta("is_player"):
		return
	var rad: float = t.get("radius") if t.get("radius") != null else 0.6
	var best = null
	var bd := 1e9
	for c in _query(t.global_position, rad + 0.3):
		if c == t or c.has_meta("is_player") or game.taped_together(t, c):
			continue
		var d: float = c.global_position.distance_to(t.global_position)
		if d < bd:
			bd = d
			best = c
	if best == null:
		if rip and int(t.get_meta("taped", 0)) > 0:
			game.untape(t, peer_id)
		elif rip:
			game.announce("Nothing to tape it to!")
		return
	game.tape(t, best, peer_id)


# ------------------------------------------------------------------ hands: ghost + throw arc (own screen)

## Tell the holder's screen what their hands are doing: where a tap would place it (ghost),
## or where a throw would land (arc). Server -> that player, ~20 times a second.
func _send_hand() -> void:
	if not Net.players.has(peer_id):
		return
	_hand_n += 1
	var holding: bool = grab_target != null and is_instance_valid(grab_target)
	# Someone holds you: your screen shows MASH and how long until you wriggle free.
	var mash := _held_frac if _held_tick >= Engine.get_physics_frames() - 1 else -1.0
	var on: bool = holding or mash >= 0.0
	if not on and not _hand_on:
		return
	if on and _hand_n % 3 != 0:
		return
	_hand_on = on
	var h := {"gm": grab_mode if holding else 0}
	if mash >= 0.0:
		h["mash"] = mash
	if holding and _hold_only(grab_target):
		h["ho"] = true   # hold-to-hang-on only (prompt: no "tap to keep it")
	if holding and grab_target.get_meta("tool", "") == "":
		if charge >= 0.0:
			var c := clampf(charge / CHARGE_T, 0.0, 1.0) if charge >= 0.0 else 0.0
			var p0: Vector3 = grab_target.global_position
			var v0 := throw_velocity(c)
			h["arc"] = [p0, v0, throw_landing(p0, v0, grab_target), c]
		elif grab_mode == 3:
			# Humans: the plan this tick's grab used (with the ghost hysteresis); bots: plan now.
			var pl := place_plan() if scripted else _plan
			if not pl.is_empty():
				var ok: bool = pl.ok if scripted else ghost_ok()
				var why: String = str(pl.get("why", ""))
				if not ok and why == "":
					why = "No room"
				h["ghost"] = [pl.xf, pl.box, ok, "" if ok else why]
	if peer_id == Net.my_id():
		_c_hand(h)
	elif _body_acked:
		rpc_id(peer_id, "_c_hand", h)


@rpc("authority", "call_remote", "unreliable_ordered", 2)
func _c_hand(h: Dictionary) -> void:
	hand = h
	if Net.dedicated:
		return
	if _hand_fx == null:
		_hand_fx = HandFx.new()
		add_child(_hand_fx)
	_hand_fx.show_hand(h)


func _try_enter_vehicle() -> void:
	var best = null
	var bd := 2.6
	for v in game.vehicles():
		if v.driver != null or v.data.get("no_drive", false):
			continue
		var d: float = v.global_position.distance_to(global_position)
		if d < bd:
			bd = d
			best = v
	if best:
		best.enter(self)
		return
	# Driver seat taken? Hop in as crew.
	bd = 2.6
	for v in game.vehicles():
		var d: float = v.global_position.distance_to(global_position)
		if d < bd and v.free_seat() >= 0:
			bd = d
			best = v
	if best:
		best.enter(self)


func seat_in(v) -> void:
	_release()
	vehicle = v
	freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	freeze = true
	collision_layer = 0
	collision_mask = 0


func unseat(fling: bool) -> void:
	var v = vehicle
	vehicle = null
	freeze = false
	collision_layer = 1
	collision_mask = 3
	if is_instance_valid(v):
		global_transform = Transform3D(Basis(), v.exit_point(self) if v.has_method("exit_point") else v.global_position + Vector3.UP * 1.5)
		linear_velocity = v.linear_velocity * 0.8
		if fling:
			linear_velocity += Vector3.UP * 7.0 + v.linear_velocity.normalized() * 3.0
			knock(1.5)
	angular_velocity = Vector3.ZERO
	last_v = linear_velocity


# ------------------------------------------------------------------ visuals

var _char: Node3D = null
var _ring: MeshInstance3D = null   # the colour ring under the feet (shown only where a mode turns the shadow off)
var _shadow: MeshInstance3D = null
static var _shadow_mat: StandardMaterial3D = null
var _anim: AnimationPlayer = null
var _cur_anim := ""
var _climb_pose = null   # climbing / mantling limbs (climb_pose.gd), on the character's skeleton


## Kenney character (picked from the player's name, so friends keep their look), a ring in the
## player's colour under the feet, and the team hat. Falls back to the capsule people if the
## models aren't there.
func _build_model() -> bool:
	var pick: String = Looks.resolve(look, pname)
	var holder := Models.place(self, "characters/" + pick, Vector3(0, -BODY_H * 0.5, 0), Vector3(0, BODY_H, 0), 180.0)
	if holder == null:
		return false
	_visual = Node3D.new()
	add_child(_visual)
	holder.reparent(_visual, false)
	holder.scale = Looks.build_of(pick)   # stockier / slighter builds (visual only; the capsule is the same)
	_char = holder
	Cosmetics.dress(holder, outfit)
	if team >= 0:
		Teams.dress(holder, Teams.color_of(team, hat))   # team games: tint + outline (scripts/teams.gd)
	var aps := holder.find_children("*", "AnimationPlayer", true, false)
	if not aps.is_empty():
		_anim = aps[0]
		for n in ["idle", "walk", "sprint", "holding-both", "holding-walk", "sit", "drive", "fall", "crouch", "crouch-walk"]:
			if _anim.has_animation(n):
				_anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	var sks := holder.find_children("*", "Skeleton3D", true, false)
	if not sks.is_empty():
		_climb_pose = ClimbPose.new()
		_climb_pose.body = self
		sks[0].add_child(_climb_pose)
	var ring := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.42
	cm.bottom_radius = 0.42
	cm.height = 0.02
	ring.mesh = cm
	var rm := StandardMaterial3D.new()
	rm.albedo_color = Color(color, 0.85)
	rm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	ring.material_override = rm
	ring.position = Vector3(0, -BODY_H * 0.5 + 0.03, 0)
	_visual.add_child(ring)
	_ring = ring
	if hat.a > 0.0:
		_mesh(_visual, _sphere(0.2), Vector3(0, BODY_H * 0.5 + 0.02, 0), hat).scale = Vector3(1, 0.55, 1)
		_mesh(_visual, CylinderMesh.new(), Vector3(0, BODY_H * 0.5 - 0.04, 0), hat).scale = Vector3(0.5, 0.03, 0.5)
	_make_tag()
	return true


## Re-dress this body on this screen only (the mirror's try-on). The real outfit comes from the server.
func redress(o: Dictionary) -> void:
	if _char == null:
		return
	Cosmetics.undress(_char)
	Cosmetics.dress(_char, Cosmetics.clean(o))
	if team >= 0:
		Teams.dress(_char, Teams.color_of(team, hat))


func _play(n: String, speed := 1.0) -> void:
	if _anim == null or not _anim.has_animation(n):
		return
	_anim.speed_scale = speed
	if n != _cur_anim:
		_cur_anim = n
		_anim.play(n, 0.15)


func _build_visual() -> void:
	if _build_model():
		return
	_visual = Node3D.new()
	add_child(_visual)
	_mesh(_visual, _capsule(0.38, 1.15), Vector3(0, -0.27, 0), color)
	_mesh(_visual, _sphere(0.3), Vector3(0, 0.52, 0), color.lightened(0.3))
	_eyes = Node3D.new()
	_visual.add_child(_eyes)
	for sx in [-0.12, 0.12]:
		_mesh(_eyes, _sphere(0.1), Vector3(sx, 0.6, -0.24), Color.WHITE)
		_pupils.append(_mesh(_eyes, _sphere(0.05), Vector3(sx, 0.6, -0.33), Color.BLACK))
	_ko = Label3D.new()
	_ko.text = "x  x"
	_ko.font_size = 56
	_ko.pixel_size = 0.006
	_ko.modulate = Color.BLACK
	_ko.outline_size = 0
	_ko.position = Vector3(0, 0.6, -0.31)
	_ko.rotation_degrees.y = 180
	_ko.visible = false
	_visual.add_child(_ko)
	_arm_l = _arm(-0.46)
	_arm_r = _arm(0.46)
	if team >= 0:
		Teams.dress(_visual, Teams.color_of(team, hat))
	if hat.a > 0.0:
		_mesh(_visual, _sphere(0.22), Vector3(0, 0.82, 0), hat).scale = Vector3(1, 0.6, 1)
		_mesh(_visual, CylinderMesh.new(), Vector3(0, 0.75, 0), hat).scale = Vector3(0.55, 0.03, 0.55)
	_make_tag()


func _arm(x: float) -> Node3D:
	var pivot := Node3D.new()
	pivot.position = Vector3(x, 0.12, 0)
	_visual.add_child(pivot)
	_mesh(pivot, _capsule(0.1, 0.7), Vector3(0, -0.3, 0), color)
	_mesh(pivot, _sphere(0.13), Vector3(0, -0.65, 0), color.lightened(0.3))
	return pivot


func _mesh(parent: Node3D, mesh: Mesh, pos: Vector3, c: Color) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.position = pos
	mi.material_override = Build.mat(c)
	parent.add_child(mi)
	return mi


static func _sphere(r: float) -> SphereMesh:
	var m := SphereMesh.new()
	m.radius = r
	m.height = r * 2.0
	m.radial_segments = 16
	m.rings = 8
	return m


static func _capsule(r: float, h: float) -> CapsuleMesh:
	var m := CapsuleMesh.new()
	m.radius = r
	m.height = h
	m.radial_segments = 16
	m.rings = 4
	return m


var _snd_flags := 0


func _animate(dt: float) -> void:
	if _visual == null:
		return
	# Sounds from state changes (same on host and clients: net_flags is what gets synced).
	var dvel := _sound_tick(dt, 7.0, 60.0)
	var rise := net_flags & ~_snd_flags & 0xFF
	_snd_flags = net_flags & 0xFF
	if Audio.i != null:
		var at := global_position + Vector3.UP * 0.6
		if rise & 4:
			Audio.at("slap", at, 0.9)
		if rise & 1:
			Audio.at("grab", at, 0.6)
		if rise & 2:
			Audio.at("oof", at, 1.0)
		if dvel.y > 3.5 and _snd_v.y > 3.0 and not (net_flags & 16):
			Audio.at("jump", global_position, 0.55)
	var spd := (global_position - _last_pos).length() / maxf(dt, 0.0001)
	_last_pos = global_position
	_speed = lerpf(_speed, minf(spd, 12.0), 0.15)
	var grabbing := (net_flags & 1) != 0
	var ko := (net_flags & 2) != 0
	var slapping := (net_flags & 4) != 0
	var out := (net_flags & 8) != 0
	var seated := (net_flags & 16) != 0
	if seated:
		_speed = 0.0
	_vstill = _vstill + dt if absf(_snd_v.y) < 0.3 else 0.0
	_shadow_tick()
	if _climb_pose != null:
		_climb_pose.want = (net_flags & 32) != 0 and not ko and not seated and not has_meta("anim_override")
		_climb_pose.tick()
	if _char != null:
		_animate_model(grabbing, ko, slapping, seated, out)
		return
	var swing := sin(_t * 11.0) * clampf(_speed / 5.0, 0.0, 1.0) * 0.9
	var tl := swing
	var tr := -swing
	var zl := 0.0
	var zr := 0.0
	if ko:
		tl = sin(_t * 23.0) * 1.5
		tr = cos(_t * 19.0) * 1.5
		zl = -0.8
		zr = 0.8
	elif grabbing or seated:
		tl = PI * 0.5
		tr = PI * 0.5
	if slapping:
		tr = PI * 0.55
		zr = -1.2
	_arm_l.rotation.x = lerpf(_arm_l.rotation.x, tl, 0.3)
	_arm_r.rotation.x = lerpf(_arm_r.rotation.x, tr, 0.4)
	_arm_l.rotation.z = lerpf(_arm_l.rotation.z, zl, 0.3)
	_arm_r.rotation.z = lerpf(_arm_r.rotation.z, zr, 0.4)
	_eyes.visible = not ko
	_ko.visible = ko
	for i in _pupils.size():
		var p: MeshInstance3D = _pupils[i]
		var j := clampf(_speed / 6.0, 0.0, 1.0) * 0.03
		p.position = Vector3((-0.12 if i == 0 else 0.12) + sin(_t * 17.0 + i) * j, 0.6 + cos(_t * 13.0 + i * 2.0) * j, -0.33)
	_update_tag(out)
	_update_marker()


## Every player (net_flags 64, unless the mode's feel_off has "shadow"): no colour ring riding along with the
## feet (owner: "a weird red circle before the feet"), but a platformer drop shadow: a soft dark blob straight
## below you on whatever is there, smaller and fainter the higher you are, so you see where you'll land.
## Top-level node placed by the drawn (interpolated) body position. Hidden with the body (prop hunt's
## disguise, a critter or a robot suit hide _visual) and while seated. Depth-tested like any mesh: a floor
## between it and the camera hides it, and the ray stops at the first floor under you.
## Platformer poses (net_flags 128): "jump" while off the ground (rising or a normal fall), "fall" only when dropping fast (a long
## drop), "" on the ground. Ground = a short ray under the drawn body (works on clients: the level is static).
## Clients' rays only see the static level (props and other bodies are collision-less puppets there), so
## standing on a crate or a truck bed reads as "no ground": not moving up or down for STILL_T counts as standing
## (a jump's top, even with the hang, passes |vy| < 0.3 in ~0.06 s).
const STILL_T := 0.15
var _vstill := 0.0
func _air_pose(vy: float) -> String:
	var at: Vector3 = Interp.drawn_pos(self)
	var q := PhysicsRayQueryParameters3D.create(at, at + Vector3.DOWN * 1.05, 1 | 2)
	q.exclude = [get_rid()]
	var air := get_world_3d().direct_space_state.intersect_ray(q).is_empty()
	if (not air or _vstill > STILL_T) and vy < 2.0:
		return ""   # (not moving up or down for a bit: standing on something the ray can't see, see STILL_T)
	if vy < -10.0:
		return "fall"
	return "jump"


func _shadow_tick() -> void:
	var pk := (net_flags & 64) != 0 and not Net.dedicated
	if _ring != null:
		_ring.visible = not pk
	if pk and ((net_flags & 16) != 0 or not _visual.is_visible_in_tree()):
		pk = false   # seated, or the body is hidden: no shadow (and no ring)
		if _ring != null:
			_ring.visible = false
	if not pk:
		if _shadow != null:
			_shadow.visible = false
		return
	if _shadow == null:
		_shadow = MeshInstance3D.new()
		var qm := QuadMesh.new()
		qm.size = Vector2(1, 1)
		qm.orientation = PlaneMesh.FACE_Y
		_shadow.mesh = qm
		if _shadow_mat == null:
			# a soft round blob drawn once: nearly opaque black to ~45 % of the radius, fading out to the edge
			# (alpha blending in the lit, tone-mapped scene shows a 0.6 alpha black as only a faint tint)
			var img := Image.create(64, 64, false, Image.FORMAT_RGBA8)
			for yy in 64:
				for xx in 64:
					var r := Vector2(xx - 31.5, yy - 31.5).length() / 32.0
					var al := 0.95 * (1.0 - smoothstep(0.45, 1.0, r))
					img.set_pixel(xx, yy, Color(0, 0, 0, al))
			var gt := ImageTexture.create_from_image(img)
			_shadow_mat = StandardMaterial3D.new()
			_shadow_mat.albedo_texture = gt
			_shadow_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			_shadow_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			_shadow_mat.render_priority = -1
		_shadow.material_override = _shadow_mat
		_shadow.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_shadow.top_level = true
		Interp.off(_shadow)
		add_child(_shadow)
	var at: Vector3 = Interp.drawn_pos(self)
	var q := PhysicsRayQueryParameters3D.create(at, at + Vector3.DOWN * 30.0, 1 | 2)
	q.exclude = [get_rid()]
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	if hit.is_empty():
		_shadow.visible = false
		return
	var h: float = maxf(at.y - 0.85 - (hit["position"] as Vector3).y, 0.0)
	if h > 0.25 and _vstill > STILL_T:
		_shadow.visible = false   # standing on something the ray can't see (a prop, on a client): no shadow under it
		return
	var k := clampf(1.0 - h / 9.0, 0.25, 1.0)
	var n: Vector3 = hit["normal"]
	var x := n.cross(Vector3.FORWARD)
	if x.length_squared() < 0.01:
		x = n.cross(Vector3.RIGHT)
	x = x.normalized()
	var sz := 0.95 * lerpf(0.55, 1.0, k)
	_shadow.global_transform = Transform3D(Basis(x, n, x.cross(n)).scaled(Vector3(sz, 1, sz)), (hit["position"] as Vector3) + n * 0.03)
	_shadow.transparency = 1.0 - k
	_shadow.visible = true


func _animate_model(grabbing: bool, ko: bool, slapping: bool, seated: bool, out: bool) -> void:
	if has_meta("anim_override"):   # screenshot tests (lobby --lab=fitting --fit-anim=...)
		_play(str(get_meta("anim_override")))
		return
	var vy := _snd_v.y
	var air := _air_pose(vy) if net_flags & 128 else ""
	if ko:
		_play("die")
	elif seated:
		_play("drive" if _anim != null and _anim.has_animation("drive") else "sit")
	elif slapping:
		_play("attack-melee-right", 1.6)
	elif net_flags & 32:
		# climbing or mantling (parkour): climb_pose.gd poses the limbs over this (arms-forward base: its IK
		# turns each bone the short way from here)
		_play("holding-both")
	elif net_flags & 128 and air != "":
		_play(air)   # platformer feel: one jump pose for the whole hop; "fall" only on a long drop
	elif vy > 1.8 and not (net_flags & 128):
		_play("jump")
	elif vy < -3.0 and not (net_flags & 128):
		_play("fall")
	elif grabbing:
		# arms out front; legs walk only when moving (old rig: one "holding-both" for both)
		var hw := _anim != null and _anim.has_animation("holding-walk")
		if hw and _speed > 0.5:
			_play("holding-walk", clampf(_speed / 2.5, 0.6, 1.6))
		else:
			_play("holding-both", 1.0 if hw else clampf(_speed / 3.0, 0.4, 1.4))
	elif _speed > 3.8:
		_play("sprint", clampf(_speed / 5.5, 0.7, 1.4))
	elif _speed > 0.5:
		_play("walk", clampf(_speed / 2.5, 0.6, 1.6))
	else:
		_play("idle")
	_char.visible = true
	if out:
		_char.scale = Looks.build_of(Looks.resolve(look, pname)) * 0.97  # (benched players are shown on the balcony; nothing else needed)
	_update_tag(out)
	_update_marker()


## What you can do right now, as a prompt at the bottom of the screen (your own player only).
func _update_prompt() -> void:
	var hud = game.hud
	if hud == null or hud.blocking():
		return   # a menu (e.g. the mirror picker) owns the prompt line
	var wb = game.mode.get("_wbtn") if game.mode else null
	if wb != null and wb.hover != "":
		hud.set_prompt("")   # aiming at a world button: its name and key chip under the crosshair say it all
		return
	var k := func(a: String) -> String: return "[%s]" % hud.cap_of(a)
	var parts: Array = []
	var seated := (net_flags & 16) != 0
	if seated:
		var v = _seated_vehicle()
		var driving: bool = v != null and global_position.distance_to(v.global_transform * v.seat) < 0.5
		if driving:
			parts = [hud.drive_chips(), "%s boost" % k.call("jump"), "%s ram" % k.call("slap"), "%s out" % k.call("use")]
		else:
			parts = ["%s paddle" % k.call("grab"), "%s shove" % k.call("slap"), "%s out" % k.call("use")]
		if game.mode and game.mode.has_method("drive_prompt_for"):
			var dp: String = game.mode.drive_prompt_for(self)   # a mode can own the driving prompt (kart race)
			if dp != "":
				parts = [hud.fill_prompt(dp)]
	elif hand.has("mash") and not (net_flags & 1):
		parts = ["%s MASH!" % k.call("jump")]   # someone is holding you (bar: crosshair.gd)
	elif net_flags & 1:
		var gm := int(hand.get("gm", 3))
		var g: Array = hand.get("ghost", [])
		if not hand.get("arc", []).is_empty():
			parts = ["%s let go: throw" % k.call("slap"), "%s cancel" % k.call("grab")]
		elif gm == 2 or gm == 1:
			parts = ["%s throw" % k.call("slap"), "%s let go: drop" % k.call("grab")]
			if not hand.get("ho", false):
				parts.append("%s tap: keep" % k.call("grab"))
		else:
			var place := "let go"
			if not g.is_empty():
				place = "place" if g[2] else (str(g[3]) if g.size() > 3 and str(g[3]) != "" else "no room")
			parts = ["%s %s" % [k.call("grab"), place]]
			parts.append("%s throw" % k.call("slap"))
			if not g.is_empty():
				parts.append("%s turn" % k.call("rotate"))
			if game.mode and game.mode.allow_tape and not game.mode.has_method("on_use_held"):
				parts.append("%s %s" % [k.call("use"), "place + tape" if not g.is_empty() and g[2] else "tape"])
	else:
		var cid := net_flags >> 8
		var c = game.entities.get(cid) if cid > 0 else null
		if c != null and is_instance_valid(c):
			var nm: String = str(c.get("pname")) if c.get("pname") else ""
			parts.append("%s grab%s" % [k.call("grab"), (" " + nm) if nm != "" else ""])
		var near_v = _near_vehicle()
		if near_v != null:
			parts.append("%s hop in" % k.call("use"))
	if not seated and game.mode and game.mode.has_method("prompt_for"):
		var extra: String = game.mode.prompt_for(self)
		if extra.begins_with("="):
			parts.clear()   # "=..." from the mode replaces the default prompt (e.g. a held rope can't be thrown)
			extra = extra.substr(1)
		if extra != "":
			parts.push_front(hud.fill_prompt(extra))   # {grab} {slap} {use} {jump} ... become key caps
	hud.set_prompt("    ".join(PackedStringArray(parts)))


func _seated_vehicle():
	var best = null
	var bd := 3.0
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("is_vehicle"):
			var d: float = e.global_position.distance_to(global_position)
			if d < bd:
				bd = d
				best = e
	return best


func _near_vehicle():
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("is_vehicle") and e.global_position.distance_to(global_position) < 2.6:
			return e
	return null


# ------------------------------------------------------------------ name tag + grab marker (client)
const TAG_NEAR := 11.0     # other players' names show within this many metres of you...
const TAG_FADE := 3.0      # ...fading out over the last few metres. Teammates always show.


## Name tags: small, constant on-screen size, no outline clutter.
func _make_tag() -> void:
	_label = Build.label(self, pname, Vector3.ZERO, 40, color.lightened(0.5))
	_label.top_level = true
	_label.fixed_size = true        # same size on screen at any distance (like a real game's name tag)
	_label.pixel_size = 0.0009
	_label.outline_size = 12
	_label.outline_modulate = Color(0, 0, 0, 0.55)


## Your own tag is hidden; teammates' always show (through walls); everyone else only up close.
func _update_tag(out: bool) -> void:
	var t := pname + (" (out)" if out else "")
	if _label.text != t:
		_label.text = t
	_label.global_position = global_position + Vector3.UP * 1.35
	var me_id := Net.my_id()
	if peer_id == me_id:
		_label.visible = false
		return
	var me = game.players_by_peer.get(me_id) if game != null else null
	var mate: bool = me != null and is_instance_valid(me) and team >= 0 and me.team == team
	var a := 1.0
	if not mate:
		var from := Vector3.INF
		if me != null and is_instance_valid(me):
			from = me.global_position
		else:   # spectating / no body: measure from the camera instead
			var cam := get_viewport().get_camera_3d()
			if cam != null:
				from = cam.global_position
		var d := global_position.distance_to(from) if from != Vector3.INF else 0.0
		a = clampf((TAG_NEAR - d) / TAG_FADE, 0.0, 1.0)
	_label.visible = a > 0.01
	_label.no_depth_test = mate
	_tag_a = a * (0.6 if out else 1.0)
	_label.modulate.a = _tag_a * _tag_fade
	_label.outline_modulate.a = a * 0.55 * _tag_fade
	if game != null and Engine.get_process_frames() != _declutter_frame:
		_declutter_frame = Engine.get_process_frames()
		_declutter(game, get_viewport())


# Name tag declutter (2026-12-05 PC run: with 12 players standing together tags overprinted, "Bot10" + "Bot11"
# read "BBott1i0"). Once a frame, nearest tag first: a tag that overlaps one already placed on screen steps up a
# line (up to TAG_STACK lines), and past that it fades out. Smoothed so a tag doesn't jump.
const TAG_STACK := 2
static var _declutter_frame := -1
var _tag_a := 1.0
var _tag_fade := 1.0
var _tag_lift := 0.0


static func _declutter(g, vp: Viewport) -> void:
	var cam: Camera3D = vp.get_camera_3d() if vp != null else null
	if cam == null:
		return
	var vh := vp.get_visible_rect().size.y
	var k := vh / (2.0 * tan(deg_to_rad(cam.fov) * 0.5))   # screen px per metre at 1 m (fixed_size tags)
	var tags: Array = []
	for p in g.players_by_peer.values():
		if not is_instance_valid(p) or p._label == null or not p._label.visible:
			continue
		var lp: Vector3 = p._label.global_position
		if cam.is_position_behind(lp):
			continue
		tags.append([cam.global_position.distance_squared_to(lp), p])
	tags.sort_custom(func(a, b): return a[0] < b[0])
	var placed: Array = []   # Rect2s on screen
	var dt: float = g.get_process_delta_time()
	for e in tags:
		var p = e[1]
		var l: Label3D = p._label
		var px := l.pixel_size * k
		var w := l.font.get_string_size(l.text, HORIZONTAL_ALIGNMENT_LEFT, -1, l.font_size).x * px if l.font != null else \
			ThemeDB.fallback_font.get_string_size(l.text, HORIZONTAL_ALIGNMENT_LEFT, -1, l.font_size).x * px
		var h := l.font_size * 1.1 * px
		var c := cam.unproject_position(l.global_position)
		var lift := 0
		var fade := 1.0
		while true:
			var r := Rect2(c.x - w * 0.5, c.y - h * 0.5 - lift * h, w, h)
			var hit := false
			for q in placed:
				if r.intersects(q):
					hit = true
					break
			if not hit:
				placed.append(r)
				break
			if lift >= TAG_STACK:
				fade = 0.0
				break
			lift += 1
		var s := clampf(dt * 10.0, 0.0, 1.0)
		p._tag_lift = lerpf(p._tag_lift, float(lift), s)
		p._tag_fade = lerpf(p._tag_fade, fade, s)
		l.offset.y = p._tag_lift * l.font_size * 1.1
		l.modulate.a = p._tag_a * p._tag_fade
		l.outline_modulate.a = minf(l.outline_modulate.a, 0.55 * p._tag_fade)


## Only your own player shows what you're about to grab: a small bobbing arrow over it (the bottom
## prompt already says "{grab} Grab X", so no text here).
func _update_marker() -> void:
	if peer_id != Net.my_id():
		return
	_update_prompt()
	if _marker == null:
		_marker = MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.13
		cm.bottom_radius = 0.0
		cm.height = 0.22
		cm.radial_segments = 4
		_marker.mesh = cm
		var mm := StandardMaterial3D.new()
		mm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mm.albedo_color = Color(1, 0.9, 0.2)
		mm.no_depth_test = true
		mm.render_priority = 1
		_marker.material_override = mm
		_marker.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_marker.top_level = true
		add_child(_marker)
	var cid := net_flags >> 8
	var c = game.entities.get(cid) if cid > 0 else null
	_marker.visible = c != null and is_instance_valid(c) and (net_flags & 1) == 0
	if _marker.visible:
		var bob := sin(Time.get_ticks_msec() * 0.006) * 0.06
		_marker.global_position = c.global_position + Vector3.UP * (0.4 + _size_of(c) + bob)
		_marker.rotation.y = Time.get_ticks_msec() * 0.002


# ------------------------------------------------------------------ sound (client-side, from motion)
var _snd_pos := Vector3.INF
var _snd_v := Vector3.ZERO
var _snd_cd := 0.0


## Hears its own bumps: a sudden slowdown is a hit. Works for real bodies and network puppets alike.
func _sound_tick(dt: float, min_dv: float, body_mass: float) -> Vector3:
	if Audio.i == null:
		return Vector3.ZERO
	var p := global_position
	if _snd_pos == Vector3.INF:
		_snd_pos = p
		return Vector3.ZERO
	var step := p - _snd_pos
	_snd_pos = p
	if step.length() > 3.0:   # teleported (respawn), not a hit
		_snd_v = Vector3.ZERO
		return Vector3.ZERO
	var v := step / maxf(dt, 0.0001)
	var prev := _snd_v
	_snd_v = v
	_snd_cd -= dt
	var dv := (v - prev).length()
	if v.length() < prev.length() - 2.0 and dv > min_dv and _snd_cd <= 0.0:
		_snd_cd = 0.15
		Audio.impact(p, dv, body_mass)
	return v - prev
