> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# Sprinkler Jump — Unity Port Notes

> Mode ID: `sprinkler_jump` | Type: Free-for-all, best-of-3 | Players: 2–16 | Author: Claude

## Summary

A giant lawn-sprinkler arm rotates around a central hub at shin height, sweeping players' legs. Players must **jump** (`{jump}` / Space / A) at the right moment to clear the arm. Getting hit knocks you down and eventually sends you to the drying-off porch (out for the round). Shoving neighbours into the arm's path is legal (`{slap}` / right-click / RB). The arm speeds up over time, and later rounds add a second arm and/or a high blue arm that threatens heads — forcing players to duck.

**Win condition:** Be the last dry player standing in a round. First to win 2 of 3 rounds wins the match. If the clock runs out with 2+ players still dry, an overtime "buzzer" phase activates with two arms spinning faster until only one survives.

---

## Files

| File | Role |
|---|---|
| `games/sprinkler_jump/game.gd` | Entire game logic: META, level build, round config, hit detection, bots, labs (796 lines) |
| `games/sprinkler_jump/level.png` | Vote-menu screenshot (static image, no import logic) |
| `jobs/sprinkler_jump.md` | Design doc (23 lines, high-level spec) |

**Parent classes:**
- `games/sprinkler_jump/game.gd` extends `res://scripts/modes/round_mode.gd` (line 1)
- `round_mode.gd` extends `res://scripts/modes/mode.gd`

The mode is a **single-file** add-on game, which is the standard pattern per `docs/MINIGAMES.md`.

---

## State

### Server-side variables (game.gd)

| Variable | Type | Purpose |
|---|---|---|
| `arm` (line 78) | Kinematic entity | The rotating sprinkler arm(s) |
| `cfg` (line 79) | Dictionary | Current round config (arms, start speed, step, cap, reversals) |
| `ang` (line 80) | float | Current arm angle (around +Y, same as `atan2(-z, x)`) |
| `prev_ang` (line 81) | float | Previous frame's arm angle |
| `omega` (line 82) | float | Signed angular velocity (rad/s) |
| `target_w` (line 83) | float | Unsigned target speed |
| `spin_dir` (line 84) | float | +1 or -1 (rotation direction) |
| `_clock` (line 85) | float | Round clock (seconds since round start) |
| `_events` (line 86) | int | Count of speed-up/reversal events |
| `_next_t` (line 87) | float | Next speed-change timestamp |
| `_ot_first` (line 88) | int | Event count when overtime begins |
| `_warned` (line 89) | bool | Whether a warning has been issued for the next change |
| `_next_kind` (line 90) | String | "faster", "reverse", or "none" |
| `_spray_t` (line 91) | float | Timer for splash/whoosh FX |
| `out` (line 92) | Dictionary (pid → bool) | Players eliminated this round |
| `_pending` (line 93) | Dictionary (pid → float) | Seconds until a soaked player is sent to the porch |
| `_hit_this_tick` (line 94) | Array | PIDs hit this tick |
| `last_shove` (line 95) | Dictionary (victim pid → [shover pid, clock]) | Track who shoved whom recently |
| `cleared` (line 96) | Dictionary (pid → int) | Total arms jumped by each player (whole match) |
| `shoves_in` (line 97) | Dictionary (pid → int) | Times each player shoved someone into the arm |
| `first_out` (line 98) | Dictionary (pid → int) | Times each player was first to get soaked |
| `my_bots` (line 99) | Array | Peer IDs of spawned bots |
| `_bt` (line 100) | float | Bot drive timer |
| `_round_lens` (line 101) | Array | Duration of each completed round |
| `_timeouts` (line 102) | Array | Survivor counts at each timeout |
| `_hits_total` (line 103) | int | Total hits this match |
| `_lab_phase` (line 104) | int | Lab phase state |
| `_sj_t` (line 105) | float | Lab-specific timer |
| `_ducked` (line 106) | int | Count of high-arm passes ducked by player 1 (sj_duck lab) |
| `_tick_dt` (line 107) | float | Current physics dt (stored for lab use) |
| `_travel` (line 108) | float | Total arm travel since GO (GRACE timer) |
| `_buzz_t` (line 109) | float | Overtime: seconds to next speed-up |
| `_start_clear` (line 110) | Array | Lab: start angle clearance per round |
| `_grace_hits` (line 111) | int | Lab: hits during grace period |
| `_ot_rounds` (line 112) | int | Count of overtime rounds played |
| `_ended_in_ot` (line 113) | bool | Whether the last round ended in overtime |
| `_ot_len` (line 114) | float | Length of overtime phase |

### Inherited state from round_mode.gd

| Variable | Purpose |
|---|---|
| `round_time` (line 55) | Set to 55.0 in `_init()` (line 118) |
| `round_n` (line 57) | Current round number (1–3, +1 for sudden death) |
| `round_left` (line 58) | Seconds remaining in the round |
| `round_wins` (line 59) | Round wins per player |
| `phase` (line 62) | "countdown" → "play" → "post" → "done" |
| `overtime` (line 71) | True during the overtime "buzzer" phase |
| `overtime_t` (line 72) | Seconds elapsed in overtime |
| `sudden_death` (line 70) | True during a tie-break round |
| `ROUNDS` (line 43) | Constant: 3 |
| `COUNTDOWN` (line 44) | Constant: 3.0 seconds |
| `POST` (line 45) | Constant: 3.0 seconds |
| `OVERTIME_MAX` (line 47) | Constant: 20.0 seconds |

---

## Flow

### Setup (`_init()`, lines 117–122)

Sets `round_time = 55.0`, `cam_dist = 11.0`, `cam_pitch = -36.0`, `spawn_center = Vector3(0, 1.0, 4.5)`, `kill_y = -6.0`.

### `setup_round(n)` (lines 177–218)

1. Spawns lab bots (`_spawn_my_bots`) for `sj_match` (7 bots), `sj_big` (15 bots), `sj_overtime` (2 bots).
2. Loads `cfg` from `ROUNDS_CFG` indexed by round number (clamped 0–2).
3. Resets all per-round state: `_clock`, `out`, `_pending`, `last_shove`, `_travel`.
4. Clears player `eliminated` flags.
5. Computes `ang` via `_gap_angle()` — starts the arm in the middle of the largest gap between players so nobody is under it.
6. Resets `omega = 0.0`, `target_w = cfg.w0`, randomizes `spin_dir`.
7. Calls `_spawn_arm()` to create the kinematic arm entity.

### `round_spawn(pid, i)` (lines 168–174)

Spawns players in a ring at radius 4.2 (or 3.0/5.4 for >6 players, alternating).

### `server_start()` (inherited, round_mode.gd line 298)

Calls `_next_round()` → spawns players → calls `setup_round()`.

### `server_tick(dt)` (lines 297–309)

1. Drives bot inputs via `bot_input()`.
2. Calls `super.server_tick(dt)` (round_mode machine: countdown → play → post).
3. Calls `_spin_tick(dt)` — updates arm rotation, spawns splash/whoosh FX.
4. Calls `_pending_tick(dt)` — sends soaked players to the porch.

### `round_tick(dt)` (lines 349–365)

1. Increments `_clock`.
2. Calls `_schedule_tick()` — checks for speed-up/reversal events.
3. Calls `_hits_tick()` — the core hit detection (see Physics section).
4. Calls `_escape_tick()` — checks for players out of bounds.
5. Calls `_sj_tick(dt)` — lab-specific logic.
6. Checks win condition: if 2+ players and only 1 alive, or if 1 player and 0 alive → `end_round()`.

### Round / Match End

- `end_round(winners)` (line 411): records round length, calls `super.end_round()`.
- `is_over()` (line 754): checks if the match is done. For `sj_match`/`sj_big` labs, validates results and calls `lab_report()`.
- The round machine (`round_mode.gd`) handles: sudden death for tied matches, overtime_begin for FFA timeouts, and match winner determination.

---

## Networking

### RPCs used (inherited from game.gd and round_mode.gd)

This mode does **not** define its own `@rpc` functions. It uses the infrastructure:

| RPC | Direction | Reliability | What it carries | Defined in |
|---|---|---|---|---|
| `_c_load_mode(id)` | Server → all clients | Reliable | Mode ID string | game.gd:201 |
| `_c_spawn(id, kind, xf, data)` | Server → all clients | Reliable | Entity spawn: id, kind, Transform3D, data dict | game.gd:237 |
| `_c_despawn(id)` | Server → all clients | Reliable | Entity ID to despawn | game.gd:276 |
| `_c_snap(ids, f, fl)` | Server → clients in zone | Unreliable ordered (1) | Entity snapshot: PackedInt32Array ids, PackedFloat32Array (x,y,z,qx,qy,qz,qw), PackedInt32Array flags | game.gd:752 |
| `_s_input(m, r, aim, b)` | Client → server | Unreliable ordered (1) | Move Vector2, raw stick Vector2, aim Vector3, buttons int | game.gd:661 |
| `_s_input_ex(m, r, aim, b, o, pc, d)` | Client → server | Unreliable ordered (1) | Extended input with camera origin, press counters | game.gd:668 |
| `_c_fx(kind, pos, size)` | Server → all clients | Unreliable | FX kind ("splash", "steam"), position, size | game.gd:1051 |
| `_c_sfx(event, pos, size, pitch, ui)` | Server → specific or all clients | Unreliable | Sound event, position, size, pitch, UI flag | game.gd:1073 |
| `_c_announce(text, big)` | Server → all clients | Reliable | Announcement text, big flag | game.gd:1097 |
| `_c_hud(h)` | Server → all clients | Unreliable ordered (1) | HUD dictionary (title, timer, lines, center) | game.gd:1148 |
| `_c_board(text)` | Server → all clients | Reliable | Scoreboard text | game.gd:1109 |
| `_c_results(text)` | Server → all clients | Reliable | Results text | game.gd:1125 |
| `_c_card(d)` | Server → all clients | Reliable | Results card data dictionary | game.gd:1142 |
| `_s_have_body()` | Client → server | Reliable | Acknowledge body received | player.gd:266 |

### Snapshot format (game.gd:689–728)

- 30 Hz tick rate (`SNAP_INTERVAL = 1.0/30.0`).
- Chunks of 32 entities per packet (`SNAP_CHUNK`).
- Full refresh every 30 snapshots (`SNAP_FULL_EVERY`).
- Zone-based interest: entities are grouped by net zone and sent only to peers in that zone.
- Each snapshot entry: `[id, x, y, z, qx, qy, qz, qw, flags]` — 7 floats + 2 ints per entity.

### The sprinkler arm entity

The arm is spawned as a `"kinematic"` entity (game.gd:282) with a `Transform3D` whose basis is rotated by `ang` around `+Y`. The server updates `global_transform` every tick (spin_tick line 320):

```gdscript
arm.global_transform = Transform3D(Basis(Vector3.UP, ang), Vector3.ZERO)
```

On clients, the kinematic entity lerps toward `_tgt_pos`/`_tgt_rot` in its `_physics_process` (kinematic.gd:53–57).

---

## Physics and Entities

### Hub (build_static, lines 127–163)

- **Ground:** `Build.box` at `Vector3(26, 1, 26)`, color `GRASS` (line 129).
- **Walls:** `Build.wall_in(Vector3(-13, -3, -13), Vector3(13, 0, 13))` — hard boundary (line 128).
- **Fence ring:** 28 invisible `Build.collider` segments forming a ring at radius `YARD_R = 7.7` (lines 136–148). Each collider is `Vector3(d.length() + 0.05, 2.6, 0.3)`.
- **Hub:** Three stacked cylinders — base (radius 0.6, height 0.25), riser (radius 0.6, height 1.6), top cap (radius 0.48, height 0.3) (lines 132–134).
- **Porch:** `Build.box` at PORCH `Vector3(0, 0, 11.0)` with `WOOD` color (line 158).
- **Puddles:** 6 slippery circular zones with `friction = 0.05` (lines 150–156).

### Arm construction (`_arm_parts`, lines 253–266)

Each arm is built from part dictionaries passed to `game.spawn("kinematic", ...)`:

| Part | Shape | Details |
|---|---|---|
| Main pipe | Cylinder | radius `PIPE_R = 0.17`, height `ARM_R - HUB_R = 6.4`, offset along arm axis |
| Tip sphere | Sphere | radius 0.26, at arm end |
| 3 decorative spheres | Sphere | radius 0.21, along the arm |
| High arm connector | Cylinder | radius 0.12, height 0.5, on hub top (high arm only) |

**Colors:** Low arm = yellow `Color(1.0, 0.82, 0.1)`, High arm = blue `Color(0.25, 0.5, 0.95)`, Tips = red `Color(0.9, 0.2, 0.15)`.

### Hit detection (physics-based, lines 471–500)

**No physics colliders on the arm.** Hit detection is purely angular:

1. Each tick, for every alive player, compute their polar angle `phi = atan2(-pos.z, pos.x)` and radius `r` from the hub (line 487–488).
2. Check if `r` is within `ARM_R + BODY_R` (7.35 m) and outside `HUB_R - 0.2` (0.4 m) (line 485).
3. For each arm, check if the arm swept across the player's angle: `d0 = phi - (prev_ang + arm_offset)` and `d1 = d0 - delta_ang`. A crossing occurs when `sign(d0) != sign(d1)` and `abs(d0) < 1.0` (lines 492–494).
4. If crossing, check height:
   - **Low arm:** hit if `pos.y - HALF_H < LOW_TOP` (0.33 m) — feet below the arm (line 497).
   - **High arm:** hit if `pos.y + HALF_H > HIGH_BOT` (1.9 m) — head above the arm (line 497).
5. `HALF_H = 0.85` is the player capsule centre-to-feet distance (line 54).
6. `BODY_R = 0.35` is the player body radius used for the arm's sweep width (line 53).
7. The sweep is widened by `(PIPE_R + BODY_R) / maxf(r, 0.5)` radians (line 488).

### Knock-out (lines 508–530)

When hit:
1. Mark player as `out[pid] = true`.
2. Apply a central impulse: `tangent * spd + radial * 1.5 + Vector3.UP * up` (line 521).
   - `tangent = (-sin(phi), 0, -cos(phi)) * dirn` — along the arm's direction of travel.
   - `spd = clampf(absf(omega) * r * 0.5, 4.0, 9.0)`.
   - High arm: `up = 3.0`; low arm: `up = 5.0`.
3. Call `p.knock(3.0)` (player.gd:278 — sets `knocked = max(knocked, t)`).
4. Spawn `splash` FX at player position.
5. After `OUT_DELAY = 1.4` seconds (line 66), call `_to_porch()` to respawn on the porch with `eliminated = true`.

### Arm rotation (lines 314–331)

- Angular velocity `omega` moves toward `target_w * spin_dir` at rate `SPIN_ACCEL = 2.6 rad/s²`.
- `ang` wraps to `[-PI, PI]`.
- The arm's transform is updated every tick: `Transform3D(Basis(Vector3.UP, ang), Vector3.ZERO)`.
- Splash particles and whoosh sounds spawn every 0.55 seconds at each arm tip (lines 324–331).

### Player entity

- Player is a `RigidBody3D` with capsule collision (player.gd).
- `collision_layer = 1` (player.gd:1942), `collision_mask = 3` (layer 1 + layer 2).
- Layer 2 is for player-only barriers (pies fly over them).
- Player capsule: centre-to-feet = 0.85 m, radius = 0.35 m (BODY_R).

### Puddle physics

Puddles are `StaticBody3D` cylinders with `physics_material_override.friction = 0.05` (build_static lines 150–156). When a player is on slippery ground, acceleration is reduced to `0.8` (player.gd:418).

---

## Player Input

The mode uses standard SmuckoDome controls:

| Button | Keyboard | Controller | Purpose in this mode |
|---|---|---|---|
| `m` (move) | WASD | Left stick | Move around the yard |
| `b & 1` (jump) | Space | A | Jump to clear the arm |
| `b & 4` (slap) | Right-click | RB | Shove players into the arm |
| `b & 16` (sprint) | Shift | LB | Sprint (optional) |

The button bitmask is defined in `game.gd` line 583: 1 = jump, 2 = grab, 4 = slap, 8 = use, 16 = sprint, 32 = brake, 64 = rotate, 128 = reload, 256 = crouch.

Input format (server): `game.inputs[peer] = {"m": Vector2, "a": Vector3, "b": int, ...}` (game.gd:584–585).

---

## Visuals and Audio

### Visual effects

| FX | Kind | When | Defined in |
|---|---|---|---|
| `splash` | Particle burst (water) | Every 0.55 s at each arm tip; when a player is hit (fx.gd:197–199) | game.gd:329, 523 |
| `steam` | Particle burst (white) | Warning before speed changes/reversals; overtime start (fx.gd:190–192) | game.gd:403, 433, 447 |

### Audio

| Sound | When | Details |
|---|---|---|
| `whoosh` | Every 0.55 s at each arm tip | Pitch scaled by arm speed: `clampf(0.8 + absf(omega) * 0.12, 0.8, 1.5)` (game.gd:331) |
| `splash` | When a player is hit | 3D sound at hit position (fx.gd:197) |
| `steam` | Before speed changes/reversals | 3D sound at hub (fx.gd:190) |

### Announcements

| Text | When |
|---|---|
| `"HSSSSS..."` | Warning before a speed change or reversal |
| `"FASTER!"` | Speed increase event |
| `"REVERSE!"` | Direction reversal event (rounds 2+ only) |
| `"FULL BLAST!"` | First speed-up in overtime |
| `"%PID: SOAKED"` | Player hit by the arm |
| `"%PID: SOAKED · N LEFT"` | Player hit, with remaining count (when ≤2 alive) |

### Signage

- `"DRYING OFF"` board on the porch (build_static line 159).
- `"SPRINKLER JUMP"` board at the back of the yard (build_static line 160).
- Bench models (`holiday/bench`) and a bucket (`survival/bucket`) on the porch (lines 161–163).

### Camera

- `cam_dist = 11.0`, `cam_pitch = -36.0` (set in `_init()` lines 119–120).
- `shot_cam = "0,11,13,0,0,0"` in META (line 40).

---

## Bots

### Bot brain (lines 596–661)

Bots use the shared `BotBrain` helper (`scripts/bot_brain.gd`). Each bot has a skill level (0.35–1.0) that affects timing accuracy.

### `bot_input(pid, t)` (lines 599–652)

**Movement:** Bots maintain a preferred distance from the hub (`want_r = 2.4 + fmod(pid * 1.37, 3.4)`), drifting in small circles (lines 609–613).

**Shoving:** Bots find the nearest alive player and shove them into the arm's path if the arm reaches that player in 0.3–0.7 seconds (lines 616–636).

**Jumping:** Bots compute ETA for each arm reaching the bot's angle (line 588–593). They jump when `abs(low_eta - lead) < 0.035` where `lead = 0.5 + error` (line 648–650). Error is proportional to arm speed: `err = (0.1 + 0.06 * absf(omega)) * ...` (line 646).

**High arm avoidance:** Bots **do not** jump for the high arm. They check `high_eta` and avoid jumping if the high arm is close while the low arm is far (line 649).

**Perfect jumpers in sj_jump lab:** In the `sj_jump` lab (and `sj_overtime` before the buzzer), bots use perfect timing (no error) (lines 647–648).

### Bot spawning (`_spawn_my_bots`, lines 655–665)

Creates bots with peer IDs starting at 930, names from `BOT_NAMES` array (line 75–76), and colors from HSV. Used by `sj_match` (7 bots), `sj_big` (15 bots), `sj_overtime` (2 bots).

---

## Labs

The mode defines 7 labs in META.labs (line 41). All are implemented inline in `_sj_tick()` (lines 670–751).

### `sj_jump` (lines 678–694)
- Host plays as a perfect jumper at 2 rad/s, then at 3.6 rad/s.
- Passes: 3 clears at slow speed → speeds up to 3.6.
- **Checks:** `cleared >= 7` succeeds; getting hit = FAIL; timeout at 40 s = FAIL.
- Records: `cleared`, `omega`, `t`, `jump_feet`.

### `sj_hit` (lines 712–728)
- Host stands still until hit.
- **Checks:** Must get knocked (`knocked > 0.0`), fling velocity > 3.0 m/s, end up on porch, and be eliminated.
- Records: `hit_at`, `knocked`, `fling`, `on_porch`, `eliminated`.

### `sj_duck` (lines 729–751)
- Phase 1: Host stands still under 3 high-arm passes (should not get hit).
- Phase 2: Host intentionally jumps into the high arm (should get hit).
- **Checks:** `_ducked >= 3` in phase 1; gets hit in phase 2.
- Records: `ducked`, `jump_into_high`.

### `sj_match` (lines 178, 301, 754–771)
- Full match: 8 bots, all 3 rounds.
- **Checks:** Exactly 1 winner; total cleared >= 10; arm started in biggest gap (clearance >= 0.99); round lengths in valid range.
- Records: `rounds`, `winners`, `round_lens`, `timeout_survivors`, `cleared`, `hits`, `shoved_in`, `players`, `overtimes`, `start_clear`.

### `sj_grace` (lines 695–711)
- Host stands right in front of the arm at GO (0.3 rad ahead).
- **Checks:** First pass (within GRACE = PI*0.5 travel) must NOT hit; second pass DOES hit.
- Records: `travel_at_go`, `travel_at_hit`, `grace`, `t`.

### `sj_overtime` (lines 182, 212, 303–308)
- 3 dry players at round end → overtime begins.
- **Checks:** Overtime phase runs with 2 arms; ends with 1 winner within 20 s cap.
- Records: `winners`, `overtimes`, `ended_in_overtime`, `overtime_s`, `omega`, `hits`.

### `sj_big` (lines 180, 756–771)
- Full match with 16 players (lobby cap).
- Same validation as `sj_match` but with 16 players.

---

## Port Risks

### 1. Hit detection is purely angular, not physics-based (game.gd:471–500)
The arm has **no collider**. Hit detection uses polar coordinates (angle + radius) and height checks. This is a custom algorithm, not a collision query. In Unity, you'll need to replicate this angular sweep logic rather than relying on Unity's physics engine for arm hits.

### 2. Arm is a KinematicBody3D, not a RigidBody3D (kinematic.gd)
The arm is manually positioned every tick via `global_transform = Transform3D(Basis(Vector3.UP, ang), Vector3.ZERO)` (game.gd:320). It has no mass, no velocity, no collision response. On clients, it lerps toward the target transform (kinematic.gd:53–57). In Unity, this would be a kinematic rigidbody or a manually-transformed transform with client-side interpolation.

### 3. Hit detection uses the player capsule height, not actual physics
The check `pos.y + HALF_H > HIGH_BOT` (line 497) uses the player's centre Y plus a fixed offset (0.85 m), not the actual top of the player's collider. This is a simplified height check. In Unity, you'd need to replicate this exact calculation or approximate it with the player capsule's top.

### 4. Grace period is based on total arm travel, not time (game.gd:474)
`_travel` accumulates `absf(wrapf(ang - prev_ang, -PI, PI))` (line 473). Hits don't start until `_travel >= GRACE` (PI * 0.5 ≈ 1.57 radians). This is a distance-based grace, not a time-based one.

### 5. Speed changes use `move_toward` (Godot built-in) (game.gd:316)
`omega = move_toward(omega, want, SPIN_ACCEL * dt)` smoothly approaches target speed. `SPIN_ACCEL = 2.6 rad/s²`. In Unity, replicate with `Mathf.MoveTowards` or a custom lerp.

### 6. Reversals in round 2+ (game.gd:456–458)
Every third speed-up event in rounds 2+ can reverse direction (`spin_dir = -spin_dir`). This is probabilistic: `_events % 3 == 1` triggers a reversal check, and if `target_w >= cap - 0.01`, it forces a reversal.

### 7. Overtime "buzzer" phase (game.gd:393–404, 427–434)
When the clock runs out with 2+ dry players, the mode activates its own overtime:
- Two low arms, no reversals.
- Speed increases by `BUZZER_ADD = 0.5` every `BUZZER_STEP = 1.5` seconds.
- Caps at `BUZZER_CAP = 7.0` rad/s.
- Guaranteed to end within `OVERTIME_MAX = 20.0` seconds (at 7 rad/s with two arms, the combined sweep is faster than any jump).

### 8. Puddle slippery material (game.gd:150–156)
Puddles use `PhysicsMaterial` with `friction = 0.05`. On the server, when a player is on slippery ground, their acceleration is reduced to `0.8` (player.gd:418). In Unity, you'd need to replicate both the low-friction material and the acceleration modifier.

### 9. Player upright lock (player.gd:886–913)
The player entity uses an "upright" system that locks pitch and roll while upright (axis_lock_angular_x/z = true). This is a Godot-specific feature that keeps players standing like a platformer hero. In Unity, you'd need to replicate this with custom angular velocity damping or joint constraints.

### 10. Platformer gravity and jump (player.gd:932–954)
The player uses custom gravity: heavier going up (`PK_G_UP`), lighter at apex (`PK_G_APEX`), heavier falling (`PK_G_FALL`), with a fall speed cap (`PK_FALL_MAX`). This is not standard engine gravity — it's a force applied on top of the engine's gravity. In Unity, you'd need to either disable default gravity and apply custom forces, or modify the gravity scale per phase.

### 11. Physics interpolation (game.gd:79–81, 835–858)
Godot uses `PHYSICS_INTERPOLATION_MODE_ON` for all entities (game.gd:250). The `InterpGuard` class (game.gd:835–858) resets interpolation when bodies move too far. In Unity, replicate with manual interpolation between server snapshots.

### 12. Snapshot format (game.gd:689–728)
Snapshots are packed as `[id, x, y, z, qx, qy, qz, qw, flags]` in PackedInt32Array and PackedFloat32Array, sent as chunks of 32. This is a custom binary protocol using Godot's packed arrays. In Unity, you'd need to parse this format or define a new one.

### 13. Zone-based interest (game.gd:693–728)
The mode can use `net_zones` to send snapshots only to peers in the same zone. Sprinkler jump doesn't currently use zones (no `net_zones` override), but the infrastructure is there. In Unity, implement a simple distance-based interest system.

### 14. Knock-out impulse direction is tangent-based (game.gd:516–518)
The knock impulse is calculated from the arm's tangent at the hit position: `tangent = (-sin(phi), 0, -cos(phi)) * dirn`. This gives a direction that's always perpendicular to the radius from the hub. The magnitude is `clampf(absf(omega) * r * 0.5, 4.0, 9.0)`. This is deterministic and should be easy to replicate in Unity.

### 15. `_gap_angle()` uses sorted angles (game.gd:227–250)
The arm starts in the middle of the largest gap between players. This requires sorting player angles and finding the maximum angular gap. The result is stored in `_start_clear` for lab validation. This is a deterministic algorithm that should port cleanly.

### 16. Lab state machine is inline (game.gd:670–751)
All 7 labs are implemented as a state machine in `_sj_tick()` with `match Net.lab` statements. This is tightly coupled to `Net.lab` string matching. In Unity, you'd need a similar lab/test system or a separate test runner.
