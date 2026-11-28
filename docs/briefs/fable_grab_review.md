# Design review request: grab, carry, place and throw in SmuckoDome

You're reviewing the core interaction system of a multiplayer physics party game. You have no access to the
project files, so everything you need is in this document: how the game works, the real code, the tuning
numbers, what players said, and an internal assessment. Please think it through carefully and answer the
questions in section 9, in the output format in section 10. The developer (another AI working on the
codebase) will act on your answer directly, so be concrete: numbers, behaviours, pseudo-code, and which
function each change touches.

---

## 1. The game in one paragraph

SmuckoDome is a friend-group physics party game ("friendslop", like Gang Beasts, Human: Fall Flat, Totally
Reliable Delivery Service, Mario Party minigames). 2-12 friends join a lobby yard, vote on one of ~29
mini-games (mostly best-of-3 rounds of 45-90 s), play it, earn a cosmetic currency, and vote again. The tone is
suburban backyard comedy: moving couches, duct-taping bridges, hot-tub races, garden-gnome catapults, hide and
seek, prop hunt. The fun is chaos, blame and physics comedy, but players must always understand what they're
doing: the friends hated unclear objectives and rough controls.

## 2. Technology and constraints

- **Engine:** Godot 4.7.2, Jolt physics, all GDScript. Levels are built in code. Art is Kenney CC0 low-poly
  models with a toon shader and ink outlines.
- **Networking:** server-authoritative over ENet. A dedicated server, on the developer's Windows PC at home,
  runs all physics. Friends connect over the internet, so 30-120 ms ping is typical.
  - **Physics:** 60 ticks/s on the server.
  - **Clients send input every physics frame:**
    - `m`: camera-relative world move vector;
    - `r`: raw stick;
    - `a`: aim, the camera's forward direction;
    - `b`: button bits. 1 jump, 2 grab (LMB / RT), 4 slap/throw (RMB / RB), 8 use (E / X), 16 sprint
      (Shift / LB), 32 brake (LT), 64 rotate (Q / LT).
  - **Snapshots:** the server sends transforms at 30 Hz, chunked at 32 entities per packet, skipping
    unchanged entities, with a full refresh every 30 snapshots.
  - **Smoothing:** clients show "puppets" that smooth toward the latest snapshot with exponential smoothing
    (`1 - exp(-18*dt)`). There is no time buffer and no client-side prediction for anything, including the
    local player. Your own character is a puppet too: you feel your full ping on movement.
- **Player body:** a self-righting rigid body, a 1.7 m capsule. Walk speed 5.5 m/s, sprint x1.45, jump
  5.2 m/s, slap knockback. Players can be grabbed and thrown too.
- **Camera:** third-person orbit camera with mouse or right stick. Aim is where the camera looks; there is
  no crosshair, just the camera centre.
- **Input devices:** keyboard+mouse or gamepad (Xbox layout). On-screen prompts switch live between the two.
- **Content:** objects (props) are rigid bodies with simple collision shapes (box, cylinder, sphere),
  masses roughly 1-120 kg. Visual models are separate meshes on top.
- **Hard constraints:**
  - It must stay server-authoritative (anti-cheat is not critical, but consistency is).
  - It must work with 12 players and ~100 dynamic props.
  - No new buttons if avoidable (we have grab, slap/throw, use, jump, sprint, rotate).

## 3. How grab / carry / place / throw work today (after one overhaul)

**Grab (LMB / RT):**
- **Target choice:** the target is chosen by `_grab_candidate`. It scores things within REACH = 2.0 m of
  the chest by distance and by angle to the camera aim. Things flying toward you count from further away,
  so you can catch them.
- **Marker:** your own screen shows a small bobbing arrow over the current candidate, and the bottom prompt
  says "[LMB] Grab <name>".
- **Strength:** STRENGTH = 420 N max grab force, about 40 kg alone. Heavier things need friends grabbing
  the same object; their strengths add.
- **Tap vs hold:**
  - **Tap** (press shorter than TAP = 0.3 s) keeps the object in your hands (grab_mode 3). Tap again to
    place it.
  - **Hold** carries it while the button is down (grab_mode 2); let go and it drops.
  - **Grabbing a player** holds them for up to 5 s; they can shorten it by mashing jump.
- **Carrying:** `_carry` is a force spring pulling the object's grab point toward a hold point in front
  of you. Stiffness 120 x mass, capped by strength. Heavy things swing and lag, and the held object
  collides with the world.
- **Rotating:** Rotate (Q / LT) turns what you carry by 45 degrees (yaw).

**Place (tap grab while holding):**
- **Planning:** `place_plan` finds the surface your camera points at, within PLACE_REACH = 3 m. It sets
  the object upright, turned to your carry yaw, and stacks it on whatever is there. It checks that the
  box fits (green or red).
- **The ghost:** the server computes this plan and sends it to the holder about 20 times a second by RPC
  (`_send_hand`). The client draws a translucent box (the collision AABB) in green or red. The ghost
  therefore lags by ping + up to 50 ms, in steps.
- **Committing:** `put_down` sets the object exactly at the ghost transform, still. If the ghost is red
  or there's no room, it just lets go (drops).

**Use while holding (E / X):**
- Modes can take this over. Duct Tape Bridge snaps planks between stakes and piers with its own
  client-side ghost; Neighbor Siege snaps fort pieces into numbered slots.
- Otherwise it is "place + tape": set the object down and weld it with a fixed joint to whatever it
  touches. Tape picks the nearest body centre, and the joint anchors halfway between the two centres.

**Throw (RMB / RB while holding):**
- **Wind-up:** hold to wind up for up to CHARGE_T = 0.6 s. Launch speed goes from THROW_MIN = 3.5 m/s
  (tap) to THROW_MAX = 15 m/s (full wind-up), slower for heavy things.
- **Direction:** along the camera aim, tipped up a bit so a level look gives a lob.
- **Preview:** while winding up, the holder sees a dotted arc preview (sent from the server like the
  ghost).
- **After throwing:** `grab_lock` means you must release grab before grabbing again.

**Catch:** grab while something is flying at you, within a slightly bigger reach.

**Slap (RMB with empty hands):** a knockback shove with a short cooldown. Used heavily for comedy.

**Where these mechanics matter:**
- **Moving Day:** carry furniture into a truck with teammates; heavy items need 2-3 people.
- **Duct Tape Bridge:** carry planks, snap and tape them across a gap.
- **Neighbor Siege:** carry fort pieces to gnome slots, load the catapult.
- **Fire Wars:** grab hoses and throw stuff over the fence.
- **Yard Sale:** grab priced junk, steal from others' hands.
- **Cookout Line:** carry burger parts.
- **Bucket Brigade:** carry sloshing buckets.
- **Just a Lamp (prop hunt):** grabbing an object tests whether it's a disguised player.
- **Lobby toys:** basketball, bowling, cornhole and tin cans are meant to teach throwing.
- **A planned furniture-mech build game:** needs precise placing; see section 6.

## 4. What the players said

From playtests with the friend group (before the overhaul, which then added tap-to-keep, the aim-based
pick, hold-to-hang-on, charged throws with an arc, and the placement ghost):

> "Grabbing and placing feel rough everywhere. It hurt Duct Tape Bridge, Neighbor Siege (placing stuff) and
> Fire Wars (kept it from being chaotic). Redesign the grab / carry / place / throw mechanics for the whole game."
> Neighbor Siege: "the catapult was hard to work, and placing stuff was tough."

The overhauled version has **not been playtested by humans yet**, only by bots and automated tests. So part of
your job is predicting what will still feel bad.

## 5. Internal assessment (written by a design pass on the current code)

### 1. What the reference games teach us

The web searches were thin, so this section is mostly from what's widely known about these games, not fresh
research. The lessons are well established.

| Game | How its building works | Borrow | Avoid |
|---|---|---|---|
| **Besiege** | Blocks attach to the *faces* of other blocks; every face is a snap point. Mirror tool, undo/redo, and a one-key "simulate" toggle that resets to the blueprint. Each powered block gets its own keybind. Joints really bend and break. | Face/socket snapping (never free-floating); **instant test then reset**; the mirror tool; parts break off under stress. | Per-part keybinds; real jointed physics on every block (glorious wobble for one player, an unsyncable mess for 12). |
| **Scrap Mechanic** | A fixed block grid; bearings and pistons are separate parts; a "connect tool" wires seats to parts. Building happens while walking around in first person. | Building **on foot, in the world**: your body is the cursor, so building and stealing use the same verbs. | The connect tool (wiring) is the second-hardest thing to explain after keybinds. |
| **Main Assembly** | Part-based bots with attachment points, plus a visual logic editor. Reviewers said the tutorial only covers the bare minimum. | Parts with obvious attach points. | Programming; deep build trees nobody gets explained. |
| **Robocraft** | Cubes on a strict 3D grid in a separate garage. The bot is **one rigid body**. Anything no longer connected to the pilot seat falls off. CPU budget caps size. | **One rigid body per mech** (it syncs and doesn't wobble apart by accident). **The connectivity rule**: knock off a leg and everything hanging from it goes too. A budget cap. | A separate garage menu (it kills party chaos). |
| **Totally Reliable Delivery Service** | Floppy ragdoll couriers. Every vehicle and contraption is a physics toy you can ruin. | Low stakes, high floppiness: the joke is that it *almost* works. | Precision tasks done with a floppy body are frustrating. Building must not need precision from the body. |
| **Gang Beasts-style brawls** | Ragdolls, grabbing, edge ring-outs, hazards that do half the work. | **Ring-out wins** (clear, fast, funny). Hazards that break stalemates. Grab an enemy and drag them to the edge. | Fights that are only HP math. |

**The big takeaway:** the good builders are all **snap-to-something**, show a **ghost of the exact result**, let
you **take it back instantly**, and let you **try it right now**. The comedy comes from the physics *after* you
press play, never from the placing itself. So placing is precise and boring on purpose, and the fight is where the
floppiness lives.

---

The user's worry is that building, grabbing and placing must be perfect. Here's where the code stands today
(master, after the grab overhaul merged).

#### What's already good
- **Tap to keep / hold to hang on** (`player.gd` `_server_step` grab modes 1-3). This is the right model for building.
- **A ghost of where it goes** (`place_plan`, drawn by `hand_fx.gd`), green/red, rotate in 45° steps with Q/LT.
- **Socket snapping exists, twice:** Duct Tape Bridge's `plan()` snaps planks between stakes, piers and taped
  junk, and its ghost is **computed on the client** from synced state (no network delay). Siege snaps fort pieces
  into numbered hut slots round a gnome.
- **Place + tape** on Use, the charged throw with an arc, catching. All useful for stealing and repairs mid-fight.

#### What's between today and "perfect" (ordered by how much it would hurt a build game)
1. **The generic ghost lags.** `place_plan` runs on the server and `_send_hand` streams it to the holder every
   3rd physics tick (20 Hz) by RPC. So the ghost trails your camera by your ping plus up to 50 ms, in steps. For
   friends on the Windows server over the internet, that's 60-150 ms of "floaty" ghost. Bridge's client-side ghost
   proves the fix.
2. **The ghost is a box.** `hand_fx.gd` draws a `BoxMesh` of the collision AABB. For a chair or a lamp, a box
   doesn't tell you which way the legs point. The ghost has to be the part's real model.
3. **Placing is "set it upright on a surface" only.** Yaw only, upright only. A mech needs parts on the *sides*
   and *underneath* of other parts, and pitched/rolled orientations (an arm sticking out sideways).
4. **Three snap systems that share no code** (the generic surface ghost, Bridge's sockets, Siege's slots), and
   three different "commit the placement" paths (`set_down`, `tape_bridge.place`, `neighbor_siege._snap`). Each
   mode reinvented it, so each feels slightly different.
5. **Picking the wrong thing.** `_grab_candidate` scores distance plus angle within ~2 m. In a warehouse aisle or
   next to your half-built mech, you'll grab the leg you already attached instead of the box you looked at. It
   needs a "what's under the crosshair" ray first, and a clear highlight.
6. **The carried part is a force spring** (`_carry`: 120·m stiffness, capped by strength). Heavy parts swing and
   lag, and **bump into the mech you're building on**, knocking it about. Building needs the held part to go
   non-colliding ("ghosty") near your own build stand.
7. **A red ghost drops the thing.** `put_down` with no room just lets go. In a build game, red must mean "nope,
   still in your hands".
8. **Tape picks the nearest centre, not what you aimed at**, and anchors the joint halfway between the two
   centres. Chaotic, which is fine for Bridge, but not for attaching an arm. Also `taped_group` scans every joint
   for every body (O(n²)): fine for 20 joints, not for 100.
9. **Missing hooks.** Siege's notes ask for `on_grab` / `on_release`, and for `on_use_held` to be called even when
   `allow_tape` is false. Modes currently diff `grab_target` every tick to notice a pickup.
10. **Puppets snap toward the newest snapshot** (`prop.gd`: exponential smoothing at 18/s, no time buffer).
    Under packet jitter, carried things and fast heavy bodies stutter. A ~100 ms interpolation buffer would make
    everything look smoother, mechs most of all.
11. **Bots use the legacy hand path.** A mech-building bot should call a server `attach()` directly, not fake
    button presses.

**Verdict:** the *grab* half is close (the overhaul fixed the worst of it). The *place* half is maybe 50% of the
way for a build-centred game. Items 1, 2, 3, 5 and 7 are the ones a player would feel in the first 10 seconds,
and they're all fixable in shared code. That's milestone 0, and it improves Bridge, Siege, Moving Day and Fire
Wars too.

---


### Proposed foundation milestone (M0) from that design pass — critique it

Owned by whoever owns `player.gd` at the time (coordinate with the orchestrator; it's a core file).
1. **Client-side ghost.** Compute `place_plan` on the holder's own computer every frame from synced state
   plus the local camera (Bridge already does this); the server re-runs it on commit and accepts within a
   tolerance. Drop the 20 Hz ghost stream.
2. **A shared snap module** (`scripts/snap.gd`): sockets (pos, normal, region, mirror partner, allowed turns)
   declared in prop data; one `plan()` that tries sockets first, then the surface fallback; one `commit()`.
   Port Bridge's stakes/piers and Siege's hut slots to it, so all build modes feel the same.
3. **Real-model ghost** (the part's mesh in translucent green/red), not the AABB box.
4. **Red never drops.** A tap on a red ghost keeps it in your hands with a "bonk".
5. **Ray-first picking** with a clear outline on the grab target.
6. **Placement juice:** 0.12 s zip-to-ghost tween, a snap sound, a tiny settle bounce.
7. **"Build hands":** a mode can flag areas where a held part ignores collisions with certain bodies.
8. **Hooks:** `on_grab`, `on_release(thrown)`, and `on_use_held` called whenever the mode has it.
9. **Puppet interpolation buffer** (~100 ms) for props and players.
10. Labs `place_latency`, `place_pick`, plus re-running every existing mode's labs.

Gate: a playtest of Bridge and Siege where nobody complains about placing.


## 6. The game that needs this most: flat-pack mech building

Planned game "KLÖNK / Some Assembly Required": crews raid a flat-pack furniture warehouse, snap furniture onto a
fridge "core" to build a mech (legs on bottom sockets, lamp claws on side sockets, a TV head on top), then the
mechs fight on a showroom stage (ring-out wins, parts break off). Building happens **on foot, in the world**
(your body is the cursor, so stealing parts uses the same verbs). The design wants: socket snapping first, free
tape second; a ghost of the exact result; instant undo (grab it back); a test-drive lever; pitched/rolled parts
(arms sticking out sideways). During the build parts are frozen; at fight start the mech is baked into one rigid
body, with real joints only for weapons. The user's words: "The building/grabbing/placing will all have to be
perfect for this to work."

## 7. The real code (Godot 4 GDScript)

Below is the server-side player simulation from `scripts/entities/player.gd` (the grab / carry / place / throw /
tape / ghost parts, verbatim), then the client-side smoothing of props. `game.inputs[peer_id]` holds the latest
input dictionary from that client. `scripted` is true for bots/test scripts (they use older simpler paths kept
for compatibility; you can ignore `_legacy` functions). Physics bodies are `RigidBody3D` (props) and the player
is a `RigidBody3D` too.

```gdscript
extends RigidBody3D
## Wobbly player. The server simulates it as a self-righting rigid body;
## clients show a frozen puppet that follows snapshots.

const Build = preload("res://scripts/build.gd")
const Audio = preload("res://scripts/audio.gd")
const Models = preload("res://scripts/models.gd")
const Looks = preload("res://scripts/looks.gd")
const Cosmetics = preload("res://scripts/cosmetics.gd")
const HandFx = preload("res://scripts/entities/hand_fx.gd")
var look := ""
var outfit := {}   # bought wearables: {"head": id, "face": id, "back": id}
const BODY_H := 1.7   # capsule height: feet at -0.85
const SPEED := 5.5
const ACCEL := 14.0
const AIR_ACCEL := 3.0
const STRENGTH := 420.0  # max grab force (N): ~40 kg alone, heavier stuff needs friends
const JUMP := 5.2
const PLAYER_GRAB_LIMIT := 5.0   # seconds you can hold a person (they shorten it by mashing jump)
const REACH := 2.0               # grab reach: from your chest to the near side of the thing
const TAP := 0.3                 # a grab press shorter than this keeps the thing in your hands
const CHARGE_T := 0.6            # throw wind-up to full power
const THROW_MIN := 3.5           # throw speed (m/s) for a tap ...
const THROW_MAX := 15.0          # ... and a full wind-up (light things; heavy ones go slower)
const PLACE_REACH := 3.0         # how far away you can set something down
const ROT_STEP := PI / 4.0       # rotate key turns what you carry by 45 degrees
## Labs: use the real multiplayer grab strength even when playing alone.
# ... (fields)
const SPRINT := 1.45
var knocked := 0.0
var slap_cd := 0.0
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

func _physics_process(dt: float) -> void:
	_t += dt
	if puppet:
		var a := 1.0 - exp(-18.0 * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))
	else:
		_server_step(dt)
		net_flags = (1 if grab_target else 0) | (2 if knocked > 0 else 0) | (4 if slap_anim > 0 else 0) | (8 if eliminated else 0) | (16 if vehicle != null else 0)
		# High bits: what you're holding (while holding) or what you'd grab. Modes read it client-side.
		var shown = grab_target if is_instance_valid(grab_target) else grab_cand
		if is_instance_valid(shown) and shown.get("eid") != null:
			net_flags |= int(shown.eid) << 8
	_animate(dt)


func _server_step(dt: float) -> void:
	var inp: Dictionary = game.inputs.get(peer_id, {})
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	var b: int = inp.get("b", 0)
	if inp.has("a"):
		aim = inp["a"]
		var af := Vector3(aim.x, 0, aim.z)
		if af.length() > 0.1:
			aim_flat = af.normalized()
	else:
		aim = facing
		aim_flat = facing
	var pressed := b & ~prev_buttons
	prev_buttons = b
	var mv := Vector3(m.x, 0, m.y)
	knocked = maxf(knocked - dt, 0.0)
	slap_cd = maxf(slap_cd - dt, 0.0)
	slap_anim = maxf(slap_anim - dt, 0.0)
	grab_cand = null

	if vehicle != null:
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
	var dv := (linear_velocity - last_v).length()
	last_v = linear_velocity
	if dv > 9.0 and knocked <= 0.0:
		knock(1.0)

	var ground = _ground()
	if knocked <= 0.0:
		var av := angular_velocity
		# Self-righting spring on pitch/roll only. Loose on purpose: the wobble is the game.
		apply_torque(global_basis.y.cross(Vector3.UP) * 1400.0 - Vector3(av.x, 0, av.z) * 140.0)
		var hauling: bool = grab_target != null and is_instance_valid(grab_target) and grab_target.has_meta("haul")
		if hauling:
			# Ropes: keep facing the rope and walk backwards while you pull.
			var to: Vector3 = grab_target.to_global(grab_local) - global_position
			to.y = 0.0
			if to.length() > 0.1:
				facing = to.normalized()
		elif grab_target != null and is_instance_valid(grab_target) and inp.has("a"):
			facing = aim_flat   # carrying: face where you aim, walk any direction
		elif mv.length_squared() > 0.01:
			facing = mv.normalized()
		# Yaw is driven directly so turning feels instant.
		var fwd := -global_basis.z
		fwd.y = 0.0
		if fwd.length_squared() > 0.01:
			var err := fwd.normalized().signed_angle_to(facing, Vector3.UP)
			angular_velocity = Vector3(av.x, lerpf(av.y, clampf(err * 14.0, -16.0, 16.0), 0.5), av.z)
		var spd := SPEED * (0.7 if grab_target else 1.0)
		if (b & 16) and grab_target == null and ground != null:
			spd *= SPRINT
		var hv := Vector3(linear_velocity.x, 0, linear_velocity.z)
		# Standing on something that moves (a truck bed): move relative to it, so you ride along.
		if ground is RigidBody3D and not ground.has_meta("is_player"):
			var gb: RigidBody3D = ground
			var base: Vector3 = gb.linear_velocity + gb.angular_velocity.cross(global_position - gb.global_position)
			hv -= Vector3(base.x, 0, base.z)
		var accel := ACCEL
		if ground == null:
			accel = AIR_ACCEL
		elif ground.get_meta("slippery", false):
			accel = 0.8
		apply_central_force((mv * spd - hv) * accel * mass)
		if (pressed & 1) and ground != null:
			apply_central_impulse(Vector3.UP * JUMP * mass)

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
	if not (b & 2):
		grab_lock = false
	if grab_target != null and knocked > 0.0:
		_release()
	elif grab_target != null:
		if grab_mode == 1:
			if not (b & 2):
				if scripted:
					_release()
				else:
					grab_mode = 3
			elif scripted or grab_time > TAP:
				grab_mode = 2
		elif grab_mode == 2 and not (b & 2):
			_release()
		elif grab_mode == 3 and (pressed & 2):
			put_down()
	elif (b & 2) and knocked <= 0.0 and not grab_lock:
		# Keep reaching while the button is held, so you can walk into things (or catch them).
		var c = _grab_candidate()
		if c != null:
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
			elif (pressed & 8) and game.mode.allow_tape:
				_use_held()
		else:
			if (pressed & 4) and charge < 0.0:
				charge = 0.0
			if charge >= 0.0:
				if b & 4:
					charge += dt
				else:
					throw(clampf(charge / CHARGE_T, 0.0, 1.0))
			if grab_target and (pressed & (32 | 64)):
				grab_yaw += ROT_STEP   # rotate key (Q / LT): turn what you carry
			if grab_target and (pressed & 8) and game.mode.allow_tape:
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


func strength() -> float:
	# Solo players get double strength so every mode is testable alone.
	return STRENGTH * (2.0 if Net.players.size() <= 1 and not party_strength else 1.0)


func _ground() -> Object:
	var q := PhysicsRayQueryParameters3D.create(global_position, global_position + Vector3.DOWN * 1.1)
	q.exclude = [get_rid()]
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	if hit.is_empty():
		return null
	return hit["collider"]


func _query(center: Vector3, r: float) -> Array:
	var q := PhysicsShapeQueryParameters3D.new()
	var s := SphereShape3D.new()
	s.radius = r
	q.shape = s
	q.transform = Transform3D(Basis(), center)
	q.exclude = [get_rid()]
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


## Coming at you fast: a catch.
func _flying_at_me(c) -> bool:
	var v: Vector3 = c.linear_velocity - linear_velocity
	return v.length() > 5.0 and v.dot(global_position - c.global_position) > 0.0


## Best thing to grab: what your camera points at, within reach (about 2 m). Things flying at you
## count from a bit further, so you can catch them. Shown to the player as a marker.
func _grab_candidate():
	if scripted:
		return _grab_candidate_legacy()
	var chest := global_position + Vector3.UP * 0.3
	var look := aim if aim.length() > 0.1 else aim_flat
	var best = null
	var bs := 1e9
	for c in _query(chest + aim_flat * 1.0, REACH + 0.9):
		if c.get_meta("nograb", false) or c.freeze or c.get("vehicle") != null and c.vehicle != null:
			continue
		var to: Vector3 = c.global_position - chest
		var d := maxf(0.0, to.length() - _size_of(c))   # about the distance to its near side
		var flying := _flying_at_me(c)
		if d > REACH + (0.6 if flying else 0.0):
			continue
		var flat := Vector3(to.x, 0, to.z)
		if flat.length() > 0.5 and aim_flat.angle_to(flat) > deg_to_rad(100.0):
			continue   # behind you
		var ang := 0.0 if to.length() < 0.05 else look.angle_to(to.normalized())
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


static func _yaw_of(dir: Vector3) -> float:
	return atan2(-dir.x, -dir.z)


func _release() -> void:
	if is_instance_valid(grab_target):
		grab_target.set_meta("grabbers", maxi(0, int(grab_target.get_meta("grabbers", 1)) - 1))
	grab_target = null
	grab_mode = 0
	charge = -1.0


func _carry(dt: float) -> void:
	grab_time += dt
	var t = grab_target
	var gp: Vector3 = t.to_global(grab_local)
	var hold := global_position + facing * 0.9 + Vector3.UP * 0.45
	# A little extra slack just after grabbing: things up to 2 m away get pulled in (magnet).
	var slack := 3.2 if t.has_meta("haul") else (REACH + 1.0 if grab_time < 0.6 else 2.4)
	if gp.distance_to(hold) > slack:
		_release()
		return
	if t.has_meta("is_player"):
		if grab_time > PLAYER_GRAB_LIMIT:
			_release()
			return
		t.knocked = maxf(t.knocked, 0.25)
	var m: float = t.mass
	var r: Vector3 = gp - t.global_position
	var rel: Vector3 = t.linear_velocity + t.angular_velocity.cross(r) - linear_velocity
	var n := maxi(1, int(t.get_meta("grabbers", 1)))
	var f := (hold - gp) * (120.0 * m) - rel * (18.0 * m) + Vector3.UP * (m * 9.8 / n)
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
	var inertia := m * 0.35
	var tq: Vector3 = (err * 40.0 - t.angular_velocity * 9.0) * inertia
	t.apply_torque(tq.limit_length(strength() * 0.6 / n))


# ------------------------------------------------------------------ throwing

## Launch velocity for a throw with wind-up c (0 = tap, 1 = full): along your camera, tipped up a bit
## so looking level gives a nice lob. Light things fly furthest; people fly well (it's a party game).
func throw_velocity(c: float, t = null) -> Vector3:
	if t == null:
		t = grab_target
	var pitch := clampf(asin(clampf(aim.y, -1.0, 1.0)) + 0.35, -0.35, 1.15)
	var dir := aim_flat * cos(pitch) + Vector3.UP * sin(pitch)
	var m: float = t.mass if t != null else 5.0
	var k := 0.75 if t != null and t.has_meta("is_player") else clampf(sqrt(10.0 / maxf(m, 0.1)), 0.35, 1.0)
	return dir * lerpf(THROW_MIN, THROW_MAX, c) * k + Vector3(linear_velocity.x, 0, linear_velocity.z) * 0.5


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
	_release()
	grab_lock = true
	t.linear_velocity = v
	t.angular_velocity *= 0.3
	if t.get("last_v") != null and not t.has_meta("is_player"):
		t.last_v = v   # the throw itself isn't a bump
	if t.has_meta("is_player"):
		t.knock(1.5)
	slap_anim = 0.25


## The old instant throw (bots and lab scripts aim for this one).
func _throw_legacy() -> void:
	var t = grab_target
	_release()
	grab_lock = true
	var m := minf(t.mass, 35.0)
	var up := 3.5 + clampf(aim.y, -0.3, 0.8) * 8.0
	t.apply_central_impulse((aim_flat * 7.0 + Vector3.UP * up) * m)
	if t.has_meta("is_player"):
		t.knock(1.5)
	slap_anim = 0.25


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
			aim = (aim_flat * cos(pi * 0.15) + Vector3.UP * sin(pi * 0.15)).normalized()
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
	return true


## Where the thing you carry would be set down: on the surface your camera points at (within 3 m),
## sitting upright, turned the way you carry it, stacked on whatever is there.
## {"xf": Transform3D, "box": AABB, "ok": bool} or {} when it can't be placed at all.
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
	var eye := global_position + Vector3.UP * 0.5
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
			break      # nothing under it within reach (a ledge, the canal)
		rest = start + motion * r[0]
		ok = true
		break
	var bottom := rest.y - box.size.y * 0.5
	if ok and (bottom - feet > 2.3 or bottom - feet < -2.0):
		ok = false
	if not ok:
		rest = Vector3(xz.x, maxf(top, feet) + box.size.y * 0.5, xz.z)
	return {"xf": Transform3D(basis, rest - off + Vector3.UP * 0.02), "box": box, "ok": ok}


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


func _slap() -> void:
	facing = aim_flat   # slap where you're looking
	slap_cd = 0.4
	slap_anim = 0.25
	for c in _query(global_position + facing * 0.8, 0.75):
		if c.has_meta("is_player"):
			if c.vehicle != null:
				continue
			c.apply_central_impulse((facing * 6.0 + Vector3.UP * 2.5) * c.mass)
			c.knock(0.8)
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
	var on: bool = grab_target != null and is_instance_valid(grab_target)
	if not on and not _hand_on:
		return
	if on and _hand_n % 3 != 0:
		return
	_hand_on = on
	var h := {"gm": grab_mode if on else 0}
	if on and grab_target.get_meta("tool", "") == "":
		if charge >= 0.0:
			var c := clampf(charge / CHARGE_T, 0.0, 1.0) if charge >= 0.0 else 0.0
			var p0: Vector3 = grab_target.global_position
			var v0 := throw_velocity(c)
			h["arc"] = [p0, v0, throw_landing(p0, v0, grab_target), c]
		elif grab_mode == 3:
			var pl := place_plan()
			if not pl.is_empty():
				h["ghost"] = [pl.xf, pl.box, pl.ok]
	if peer_id == multiplayer.get_unique_id():
		_c_hand(h)
	else:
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


```

Client-side smoothing of props (`scripts/entities/prop.gd`, `net_apply` + per-frame):

```gdscript
	freeze = true
	collision_layer = 0
	collision_mask = 0
	_tgt_pos = global_position
	_tgt_rot = global_basis.get_rotation_quaternion()


func net_apply(p: Vector3, q: Quaternion, fl: int) -> void:
	_tgt_pos = p
	_tgt_rot = q
	net_flags = fl


func _physics_process(dt: float) -> void:
	_sound_tick(dt, 3.5, mass)
	if _walker:
		Models.play(_model, "walk" if Vector2(_snd_v.x, _snd_v.z).length() > 0.4 else "idle")
	if puppet:
		var a := 1.0 - exp(-18.0 * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))
		_update_visual()
		return
	if dead:
		return
	var dv := (linear_velocity - last_v).length()
```

Client-side ghost / arc drawing (`scripts/entities/hand_fx.gd`):

```gdscript
extends Node3D
## What your hands are about to do, drawn on your own screen only (player.gd `_c_hand`):
## - a see-through GHOST where a tap of grab sets the carried thing down (green = fits, red = no room),
## - a dotted ARC and a ring where a throw lands while you wind it up.

const DOTS := 18

var _ghost: MeshInstance3D
var _ghost_mat: StandardMaterial3D
var _foot: MeshInstance3D
var _ring: MeshInstance3D
var _ring_mat: StandardMaterial3D
var _dots: Array = []
var _dot_mat: StandardMaterial3D
var _arc := []          # [p0, v0, land, charge]
var _ghost_xf := Transform3D()
var _has_ghost := false
var _t := 0.0


func _ready() -> void:
	top_level = true
	global_transform = Transform3D()
	_ghost_mat = _mat(Color(0.35, 1.0, 0.45, 0.35))
	_ghost = MeshInstance3D.new()
	_ghost.mesh = BoxMesh.new()
	_ghost.material_override = _ghost_mat
	_ghost.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_ghost)
	# A flat outline on the ground under the ghost, so you see the footprint from any angle.
	_foot = MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2.ONE
	_foot.mesh = pm
	_foot.material_override = _ghost_mat
	_foot.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_foot)
	_ring_mat = _mat(Color(1.0, 0.85, 0.2, 0.75))
	_ring = MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.32
	tm.outer_radius = 0.42
	_ring.mesh = tm
	_ring.material_override = _ring_mat
	_ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(_ring)
	_dot_mat = _mat(Color(1.0, 0.95, 0.6, 0.85))
	var sm := SphereMesh.new()
	sm.radius = 0.06
	sm.height = 0.12
	sm.radial_segments = 8
	sm.rings = 4
	for i in DOTS:
		var d := MeshInstance3D.new()
		d.mesh = sm
		d.material_override = _dot_mat
		d.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(d)
		_dots.append(d)
	show_hand({})


static func _mat(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m


func show_hand(h: Dictionary) -> void:
	var g: Array = h.get("ghost", [])
	_has_ghost = not g.is_empty()
	_ghost.visible = _has_ghost
	_foot.visible = _has_ghost
	if _has_ghost:
		var xf: Transform3D = g[0]
		var box: AABB = g[1]
		var ok: bool = g[2]
		_ghost_mat.albedo_color = Color(0.35, 1.0, 0.45, 0.33) if ok else Color(1.0, 0.3, 0.25, 0.3)
		(_ghost.mesh as BoxMesh).size = box.size
		_ghost_xf = xf * Transform3D(Basis(), box.get_center())
		_foot.global_transform = Transform3D(xf.basis * Basis.from_scale(Vector3(box.size.x + 0.12, 1, box.size.z + 0.12)),
			xf * Vector3(box.get_center().x, box.position.y + 0.015, box.get_center().z))
	_arc = h.get("arc", [])
	_ring.visible = not _arc.is_empty()
	for d in _dots:
		d.visible = false


func _process(dt: float) -> void:
	_t += dt
	if _has_ghost:
		# Slides to the new spot instead of jumping (updates arrive ~20 times a second).
		var a := 1.0 - exp(-20.0 * dt)
		var cur := _ghost.global_transform
		if cur.origin.distance_to(_ghost_xf.origin) > 2.0:
			cur = _ghost_xf
		_ghost.global_transform = Transform3D(cur.basis.slerp(_ghost_xf.basis, a), cur.origin.lerp(_ghost_xf.origin, a))
		_ghost_mat.albedo_color.a = 0.28 + sin(_t * 6.0) * 0.07
	if _arc.is_empty():
		return
	var p0: Vector3 = _arc[0]
	var v0: Vector3 = _arc[1]
	var land: Vector3 = _arc[2]
	var c: float = _arc[3]
	# Flight time to the landing point (horizontal distance / horizontal speed; straight up: solve y).
	var hv := Vector2(v0.x, v0.z).length()
	var tt := Vector2(land.x - p0.x, land.z - p0.z).length() / hv if hv > 0.5 else 1.0
	tt = maxf(tt, 0.05)
	for i in DOTS:
		var s := (i + 1.0) / (DOTS + 1.0) * tt
		var d: MeshInstance3D = _dots[i]
		d.visible = true
		d.global_position = p0 + v0 * s + Vector3.DOWN * 4.9 * s * s
	_ring.global_position = land + Vector3.UP * 0.05
	_ring.scale = Vector3.ONE * (0.8 + 0.2 * sin(_t * 8.0))
	_ring_mat.albedo_color = Color(1.0, 0.85 - c * 0.5, 0.2, 0.8)
```

## 8. Things you can assume we can build

- Client-side computation of anything from synced state (the Duct Tape Bridge ghost already works this way).
- New small RPCs, per-object metadata (e.g. socket lists in prop data), shaders/outlines on the grab target,
  sounds, tweens, camera tricks (a crosshair dot, a short camera nudge), collision-layer tricks (a held object
  that ignores certain bodies), Jolt joints (fixed, hinge, 6DOF).
- Not cheap: full client-side prediction/rollback of the player body (possible but a big project; say if you
  think it's worth it and what a cheaper middle ground is).

## 9. Questions

1. **Feel.** What makes grabbing, carrying, placing and throwing feel *great* in the games our friends know
   (Human: Fall Flat, Gang Beasts, Totally Reliable Delivery Service, Besiege, Scrap Mechanic, Fortnite/
   Minecraft building, Valheim/Rust building ghosts, Half-Life 2 gravity gun, Portal pickups, Zelda TOTK
   Ultrahand)? Which specific techniques transfer to us?
2. **Diagnosis.** Reading the code and numbers, what will still feel bad to a human after the overhaul?
   Rank by how soon a new player notices it (first 10 seconds, first minute, first match).
3. **Grab.** Target choice (aim cone vs crosshair ray vs sticky), the marker/outline, reach, catch window,
   strength and multi-person carrying, grabbing players. Recommended values.
4. **Carry.** Force spring vs kinematic hold vs hybrid; how heavy should feel heavy without being annoying;
   what the held object should collide with; camera/body behaviour while carrying.
5. **Place.** Ghost authority (client vs server) under 30-120 ms ping; the "red ghost drops it" problem;
   rotation (yaw only vs full orientation without new buttons); snapping (surfaces, grids, sockets) and one
   unified snap system across modes; placement juice. What does "perfect" mean for the mech game, concretely?
6. **Throw.** Wind-up timing, speed range, arc preview, aim assist (if any), how to make throws readable and
   satisfying for basketball/bowling/cornhole and for chaotic fights.
7. **Network feel.** The local player and held objects are puppets with no prediction. What's the cheapest set
   of tricks that makes it feel responsive (interpolation buffer, local-only visual leads, client-side ghost,
   optimistic place with server correction, etc.)?
8. **Teaching.** How should the game teach these verbs without a tutorial screen (lobby toys, prompts,
   feedback)?
9. **Critique** the internal assessment and the proposed M0 milestone (section 5): what's missing, what's
   wrong, what order.

## 10. Output format (please follow it)

1. A 10-line executive summary.
2. A **prioritised change list** (most impact per effort first). For each item: the problem, the change, exact
   numbers/thresholds, which function(s) above it touches, pseudo-code where helpful, effort (S/M/L), and how
   to test it (what a human should feel; what an automated check could measure).
3. A **"perfect placing" spec** for the mech game: the full interaction from looking at a part to it being
   snapped on, including sockets, orientation without new buttons, undo, red/green, and network handling.
4. Throwing tuning table (light/medium/heavy objects) and the arc/assist rules.
5. Risks and things you'd want a human playtest to confirm.
