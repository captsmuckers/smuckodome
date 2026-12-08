# SmuckoDome game feel guide: movement and combat

> External design review (another model), 2026-12-07, read from commit 2e9a04c. Owner-approved as a reference; numbers are starting points to tune by feel.


## Philosophy

A mode feels like "a real shooter" or "a true platformer" when the player's own screen answers every input at once and every action has a clear start, hit and finish. Most of that is response and feedback, not new mechanics.

This guide was written from reading the code at commit `2e9a04c`. Nobody played the game for it, so every number below is a starting point from genre convention, to be tuned by feel.

Six rules apply to every mode:

1. **The local player never waits for the server to see or hear their own input.** The server still decides what happened. The client shows the attempt immediately and corrects quietly if the server disagrees.
2. **Be generous to the player.** Buffer early presses, forgive late ones, snap to ledges, and resolve near misses in the player's favour. The existing coyote time (0.12 s) and jump buffer (0.13 s) in `player.gd` are the model; every action should get the same treatment.
3. **Every action has three beats.** A fast start the player feels, a moment of impact the player sees and hears, and a short recovery. If any beat is missing the action feels weightless.
4. **Match the genre the mode borrows from.** A mode states its reference (a CoD-style shooter, a 3D platformer, a kart racer) and copies that genre's speeds, camera and timing rather than reusing the party-game defaults.
5. **One body, several tunings.** Keep the shared `player.gd` body, but let each mode pick a movement profile (party, shooter, platformer) instead of one set of constants for all 25 games.
6. **Feel is measured as a client.** A change is not done until it has been tried by a real `--join` client with 60 to 80 ms of fake lag. Host-only testing hides the delay this guide is about.

## The foundation: respond on the client first

The largest gap between this game and a modern shooter or platformer is that a client's own body only moves when the server's snapshot says so. Fixing that matters more than any tuning value.

What the code does today: the camera turns locally at render rate, which is right. Movement, jumping and shooting are sent as input, simulated on the server's `RigidBody3D`, and drawn on the client from 30 Hz snapshots (`SNAP_INTERVAL` in `scripts/game.gd`). On a 60 ms connection that is roughly 100 ms or more between pressing a key and seeing your own character react.

Do this in two tiers.

**Tier 1: instant local feedback (cheap, do it everywhere first).** On the frame of the press, the client plays everything that is only for show:

- muzzle flash, shot sound, recoil kick, tracer and shell;
- the first frames of the jump, mantle, slide, reload and melee animations;
- footstep and landing sounds driven by the local animation;
- the crosshair reaction.

The server still decides hits, damage and ammo. If it refuses the action (empty magazine, knocked down), the client cuts the effect short. A refused shot once in a while is far less noticeable than a late shot every time.

**Tier 2: predict the local player's movement (bigger, do it for shooter and platformer modes).** The client runs the same movement code on its own body from its own input and draws that. The server stays the authority and sends back its position with the number of the last input it used. The client compares, and if it is off by more than a small margin it blends toward the server over about 100 ms rather than snapping.

Rules for tier 2:

- Predict only walking, sprinting, jumping, air control, mantling and climbing. Grabs, carries, knock-downs and vehicles stay server-driven and switch prediction off while they last.
- The movement step must be one function that both sides call with the same inputs. Move the walk, jump and air code out of anything that depends on Jolt contact results that only the server has.
- Other players stay as they are: interpolated between snapshots.
- Start with one mode (Floor Is Lava), behind a per-mode switch, and compare with the switch off.

If tier 2 is too large for now, tier 1 plus the profiles in the next section still makes a clear difference.

## Movement baseline

The shared body already has good platformer jump rules; what it lacks is quick starts and stops, and a way for a mode to choose its own handling.

What exists in `scripts/entities/player.gd`: walk 5.5 m/s, sprint x1.45, ground acceleration 14 m/s² (about 0.4 s to full speed), variable jump height, apex hang, faster falling, coyote time, jump buffer, mantling and step-up. Keep all of it.

### Movement profiles

Add a small profile that a mode selects, instead of editing the shared constants per mode.

| Setting | Party (today) | Shooter | Platformer |
| --- | --- | --- | --- |
| Walk / sprint speed (m/s) | 5.5 / 8.0 | 4.8 / 6.8 | 6.0 / 8.5 |
| Time to full speed (s) | 0.4 | 0.10 | 0.15 |
| Time to stop (s) | about 0.4 | 0.08 | 0.12 |
| Strafe and backpedal | same as forward | forward x0.9, back x0.8 | same as forward |
| Body turn | follows movement | faces the aim, always | follows movement, 0.1 s |
| Air steering | current | low | high (current value is good) |
| Aiming speed | n/a | x0.55 while aiming down sights | n/a |

The party column is what the code has now. The other two are starting values.

### Rules for every profile

- **Starts and stops are short.** A character that takes 0.4 s to reach speed reads as sliding on ice in a shooter. Long acceleration is for the party modes, where the wobble is the joke.
- **Direction changes are instant on the ground.** Reversing the stick should not coast.
- **Sprint is a state, not a held strain.** Toggle or hold by setting. It ends cleanly on firing, aiming or reloading, per the mode's rules.
- **Every action is buffered.** Jump already is. Give fire, reload, weapon swap, melee, slide and mantle the same 0.1 to 0.15 s buffer, so a press just before the action becomes possible still happens.
- **Nothing snags.** Capsules slide along walls, step over anything under knee height without a pause, and never stop dead on a lip.
- **Animation follows velocity, not input.** Foot speed matches ground speed, and the upper body can aim while the legs run.

## Shooters: Deadline and paintball

Both modes already have the systems of a shooter (magazines, reloads, aiming down sights, lag-compensated hits). What makes them feel like one is the gun's response in the hand and the feedback when a shot lands.

What exists: Deadline has CoD-style magazines and reserves, aim down sights, a 2.1 m shoulder camera and server hit checks rewound for ping (`games/deadline/game.gd`). Paintball has bloom, crouch, slide and dive (`scripts/modes/paintball.gd`). A search of the Deadline script found no recoil.

### The gun in the hand

- **Fire on the press, locally.** Flash, sound, kick and tracer on the same frame (tier 1). The tracer is drawn from the muzzle to where the crosshair points.
- **Recoil the player can learn.** Each shot kicks the camera up and slightly sideways by a fixed pattern per weapon, then recovers when firing stops. The first shot after a pause is exact. Deadline needs this added; paintball should convert random bloom into pattern plus a little bloom.
- **Aim down sights in 0.15 to 0.25 s**, with field of view narrowing, movement slowing, and spread and recoil shrinking. Leaving it is slightly faster than entering.
- **Weapon handling has weight classes.** Pistols and SMGs are quick to raise, swap and aim; rifles are medium; heavy guns are slow. Time to raise after a sprint is the main lever (0.15 s light, 0.3 s heavy).
- **Reloads are staged and cancelable.** Magazine out, magazine in, chamber. Ammo counts as loaded when the magazine goes in. Sprinting, swapping or meleeing cancels the rest.
- **Crosshair tells the truth.** It widens with movement, jumping and sustained fire and narrows when still or aiming, matching the real spread.

### The hit

- **Confirmation in under 100 ms.** A hit marker on the crosshair and a short tick sound for every hit, a different mark and a sharper sound for a headshot, and a distinct sound for a kill. Show a predicted marker from the client's own ray at once, and let the server's answer confirm or cancel it.
- **The target reacts.** Flinch animation toward the shot, a paint or blood puff at the impact point, and a stagger or ragdoll on death in the direction of the shot.
- **Damage has a direction.** When you are hit, an arc on screen points at the shooter, with a short camera nudge.
- **Time to kill is a design number.** Write it down per mode. Paintball suggests 3 to 5 body hits. Deadline's zombies should take 1 to 3 hits early and scale by round, never a long spray on a basic enemy.

### Shooter movement

- Use the shooter profile from the previous section.
- **Slide, mantle and vault chain together** without returning to idle between them. Paintball's slide and dive belong in Deadline too.
- **Controller aim** gets slowdown when the crosshair crosses a target and a small pull when aiming down sights starts near one. Mouse aim gets none. Deadline switched human aim assist off; that is right for mouse and wrong for pads.

### Deadline only

- Zombies telegraph attacks with a wind-up the player can read and sidestep, and a hit on the player always comes with a sound, a screen cue and a direction.
- Melee has a short lunge toward the target in range, so it connects where it looks like it should.

## Platforming and climbing: Floor Is Lava

Climbing feels fluid when the player keeps their momentum through every transition and never has to stop, line up and press again. The jump arc is already tuned for this; the climbing around it is slow and has seams.

What exists in `player.gd`: ledge mantling, a push-to-step-up after 0.12 s, climb volumes for ladders, ropes and walls at 2.7 m/s up and 1.6 m/s sideways, and the new hand-over-hand climb pose.

### Rules

- **Momentum carries through.** Running speed carries into the jump, the jump into the grab, and the mantle exits at running speed in the direction held. No transition ends at zero speed.
- **Catching is automatic and generous.** If the hands pass within reach of a ledge or climbable surface while the player holds toward it, they catch. Widen the catch window by about 0.2 m and 0.1 s around what looks exact.
- **Mantles are fast and scale with height.** A waist-high ledge is a 0.2 s vault without breaking stride; a head-high ledge is 0.35 to 0.45 s. Measure today's mantle times against these before changing anything; the code moves at 5.5 m/s up the face with a 0.75 s cap.
- **Climbing has a jump.** From any climb: jump up for a lunge of about 1.5 m, jump away for a wall leap that keeps air control, jump sideways to cross a gap. This is what turns a ladder into platforming.
- **Climb speed has two gears.** Normal climbing near 3.5 m/s and a sprint-climb near 5 m/s. At 2.7 m/s the rising lava outpaces the feeling of control.
- **Step-up is immediate.** Remove the 0.12 s push delay for anything under knee height; keep a short delay only for waist-high steps where the player might not intend to climb.
- **Falling is recoverable.** Air steering stays high, and a missed jump that brushes a ledge with the chest still catches.
- **Landing has no stun.** A landing plays a squash and a sound, and a roll from a long fall, but control returns on the first frame.

### The level has to cooperate

- Build towers on a fixed grid of jump distances: a standing jump, a running jump and a climb lunge. Every gap should be exactly one of the three.
- Mark every climbable surface with the same visual language, so a player moving fast never has to test a wall.
- Give each floor at least two routes, one safe and one fast, so skill shows.

This mode gains the most from tier 2 prediction. Jump timing on a delay is the difference between a platformer and a guessing game.

## Camera and feedback

The camera and the feedback layer are where a mode stops feeling like the same party game with a gun added. Each genre profile gets its own camera, and every hit gets sight, sound and motion together.

### Camera

- **One camera profile per genre.** The shared rig (`scripts/camera_rig.gd`) orbits at 7.5 m with a 62 degree field of view. Shooters want a tight shoulder view with no follow lag on aim. Platformers want a pulled-back view that shows the next two jumps.
- **Aim is never smoothed.** Mouse input goes to the camera with no filtering and no acceleration. The rig already turns locally; keep it that way in every new mode.
- **Position may be smoothed, rotation may not.** The follow position can ease; anything that delays where the crosshair points makes aiming feel late.
- **The platformer camera leads.** It looks slightly ahead of travel and slightly down while falling, and it does not swing on its own while the player is steering it.
- **Shake is small and directional.** A kick along the shot or impact direction, under 0.15 s, with a setting to reduce it. No constant sway.
- **Field of view carries speed.** Widen a few degrees while sprinting or sliding, narrow for aiming.

### Feedback

Every impact, given or taken, fires all three of these within one frame:

- **See:** a mark at the impact point, a reaction on the target, and a symbol on the crosshair or screen edge.
- **Hear:** a distinct sound for fire, hit, headshot, kill and being hit. Sounds for your own actions play locally on the press.
- **Feel:** a camera kick, a 30 to 60 ms hit pause on heavy melee blows only, and controller rumble.

The owner's rule against on-screen text notices still holds. Hit markers, damage arcs and crosshair changes are symbols, not text, and they sit at the crosshair where the player is already looking.

### Animation

- Actions start on the first frame; long wind-ups belong to enemies, not to the player.
- Blend between states in 0.1 s or less, and let the upper and lower body animate separately so a player can run, aim and reload at once.
- Hands and feet meet the world: the climb pose work is the pattern, and weapons, ledges and ladders should use it too.

## How to work

Do the cheap, portable work first and save the large netcode change for the engine the game will live in.

### Order of work

1. **Movement and camera profiles.** Add the profile mechanism and give Deadline, paintball and Floor Is Lava their own. Small change, immediate difference.
2. **Tier 1 local feedback** in Deadline and paintball: fire, recoil, hit markers, sounds, reload and swap animation starts.
3. **Shooter handling:** recoil patterns, aim-down-sights timing, staged reloads, action buffering, crosshair spread.
4. **Climbing:** catch windows, climb jump, two climb speeds, momentum through mantles.
5. **Tier 2 movement prediction.** With the Unity move planned, build this there rather than in Godot. Prediction is tied to the engine's physics and networking, so a Godot version would be written twice.

Steps 1 to 4 are mostly numbers, timings and rules. Keep them in data (one table per profile and per weapon) so they carry over to Unity unchanged.

### How to tell if a change worked

- **Measure input delay.** Log the time from a key press to the first visible or audible response on a client with 60 ms of fake lag. The goal is one frame for feedback, and under 100 ms for the character's motion until prediction exists.
- **Record before and after.** A ten second clip of the same action, old and new, side by side. Feel changes that cannot be seen in a clip are usually not there.
- **Change one thing at a time** and keep every value in the profile tables, so the owner can tune without code.
- **Test as a client, with lag, with a pad and with a mouse.** A lab that drives the host proves nothing about feel.
- **Ask one question after each session:** did anything feel late, slippery or weightless? Late points at response, slippery at acceleration and stops, weightless at feedback.

### What not to do

- Do not add mechanics to fix feel. A slide or a new weapon on top of a late, floaty base is still late and floaty.
- Do not tune on the host. Values that feel right on the host feel sluggish once real latency is added.
- Do not make the party modes crisp. The wobble, the heavy carries and the knock-downs are that half of the game's character.
