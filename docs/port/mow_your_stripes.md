> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# Mow Your Stripes — Unity Port Notes

## Summary

**Mow Your Stripes** is a **Teams** mini-game (2–16 players, best of 3 rounds, ~60 s per round). Two teams (RED vs BLUE) ride ride-on mowers across a 32×20 grid lawn. Every cell the mower's deck passes over turns the team's colour; the stripe shade follows the mower's heading (longitudinal vs transverse stripes). The team with the biggest share of coloured cells when the round timer expires wins the round. First to 2 rounds wins the match.

**Twist hazards** appear during play:
- **Sprinkler** — pops up on the leading team's stripes, regrows grass (turns cells back to neutral) in a radius of 3.2 m.
- **Dog** — bolts across the lawn in a sine-wave path, stalling any mower it passes within 1.3 m.
- **Garden gnomes** — 3–6 static props scattered across the lawn; hitting one stalls the mower.

**Combat**: Driving fast into an enemy mower (closing speed > 3.2 m/s) or pressing {slap} (button 4) to lunge into it **STALLS** the victim for ~2.2 s. Head-on collisions stall both. Stalled mowers can't move or mow. A 1.4 s immunity period follows each stall.

**Win condition**: After 3 rounds (or 2 if one team sweeps), the team with the most round wins takes the match. If tied, a 0.6× round_time sudden-death round plays.

---

## Files

| File | Role |
|------|------|
| `games/mow_your_stripes/game.gd` | The entire game mode (1640 lines). Extends `scripts/modes/round_mode.gd`. Contains all state, lawn grid, mowing logic, rams, hazards (gnomes/dog/sprinkler), bots, and labs. |
| `games/mow_your_stripes/level.png` | Static level thumbnail (not used at runtime). |
| `scripts/modes/round_mode.gd` | Base class: best-of-3 round machine, countdown, timer, round winners, match winner, HUD, results, awards. |
| `scripts/entities/vehicle.gd` | Ride-on mower vehicle preset (`kind: "mower"`). RigidBody3D-based arcade controller with car-style steering (W/S gas/brake, A/D steer), boost on jump, action lunge on slap. |
| `scripts/entities/kinematic.gd` | Used for the dog entity (AnimatableBody3D, server-animated). |
| `scripts/procgen/seeded.gd` | Seeded RNG for deterministic gnome placement. |
| `scripts/procgen/level_seed.gd` | Seed selection + network handshake (server picks, sends to clients via RPC). |
| `scripts/bots.gd` | Lists `mow_your_stripes` as a bot-supported game (line 31). |
| `scripts/music.gd` + `audio/music.txt` | Music: `Master_of_the_Feast.ogg` (Kevin MacLeod, CC BY 4.0). |
| `scripts/fx.gd` | Particle effects: `poof`, `splash`, `steam`, `impact`, `kart_hit` (used for ram/dog/sprinkler). |
| `scripts/audio.gd` | Sound effects: `veh_crash_metal` (mower crash), `veh_engine_small` (mower engine loop). |
| `scripts/build.gd` | `Build.add_parts()`, `Build.box()`, `Build.fence_wall()`, `Build.banner()`, `Build.board()`, `Build.model()` — all level geometry helpers. |

---

## State (server-side variables that matter)

### Lawn grid
- `grid: PackedByteArray` — one byte per cell (N = 640 cells). Low 2 bits: team (0=grass, 1=RED, 2=BLUE). Bit 2: stripe shade (4 = longitudinal stripes). Sent deflate-compressed to clients via `_c_lawn` RPC (~7 times/sec when dirty, once/sec for late joiners).
- `counts: Array` — cell counts per team (indices 0=RED, 1=BLUE).
- `_credit_t: PackedFloat32Array` — per-cell timestamp of last credit (CREDIT_CD = 5.0 s cooldown to prevent sprinkler-farming).
- `cells_by: Dictionary` — peer → cells mowed (for "Lawn Pro" award).

### Mowers and stalls
- `mowers: Dictionary` — peer_id → vehicle instance.
- `stall: Dictionary` — peer_id → seconds remaining stalled.
- `immune: Dictionary` — peer_id → seconds remaining immune (STALL_IMMUNE = 1.4 s after stall ends).
- `_gnome_cd: Dictionary` — peer_id → gnome hit cooldown.

### Hazards
- `gnomes: Array` — prop instances (frozen props, built with `Build.add_parts` from `_spawn_gnome()`).
- `sprinkler: prop` — spawned prop, state machine (off → warn → on).
- `dog: kinematic` — AnimatableBody3D, state machine (off → warn → run).
- `_sprink_state`, `_sprink_t`, `_sprink_pos`, `_sprink_on_t` — sprinkler state machine.
- `_dog_state`, `_dog_t`, `_dog_from`, `_dog_to`, `_dog_s`, `_dog_hit` — dog state machine.

### Match state
- `_clock: float` — round timer (ROUND_T = 60.0 s).
- `round_n: int` — current round (1..3, from round_mode.gd).
- `team_wins: Array` — round wins per team (from round_mode.gd).
- `round_share: Array` — per-round cell share snapshots.
- `rams`, `stalled_n`, `gnome_hits`, `dog_hits`, `sprinkles`, `dog_runs`, `regrown` — stats.

### Bots
- `my_bots: Array` — peer_ids of filler bots.
- `_bot: Dictionary` — peer_id → bot brain (cell target, ram target, position history).

### Lab state
- `_lab: Dictionary` — lab step, timers, test data.
- `_lab_done: bool` — lab finished flag.

---

## Flow

### Setup (every load)
1. `build_static()` (line 174): Builds the arena — hard walls, grass floor, surround fence, brick mulch border, team sheds with banners, "KEEP OFF THE GRASS" and "BEWARE OF DOG" signs, trees.
2. `_build_lawn()` (line 209): Creates a `MultiMesh` with N=640 instances (one per cell). Each cell is a tall tuft (grass) or flat coloured stripe (mown). Uses `StandardMaterial3D` with vertex colours, toon-shaded via `Build.toon()`.
3. `LevelSeed.pick(game, "mow")` (line 176): Picks the gnome layout seed (server only).

### Round start (`setup_round`, line 458)
1. Reset `_clock`, fill `grid` with 0, clear `counts`, clear `stall`/`immune`/`_gnome_cd`/`_bot`.
2. Drop all mowers, re-seat all players on fresh mowers (`_seat()`).
3. Spawn gnomes via `_setup_gnomes()` (3–6 gnomes, mirrored across x=0 axis, seeded).
4. Reset sprinkler/dog timers.
5. Announce "RED vs BLUE: mow the lawn in your colour!" on round 1.
6. Screenshot runs get `_demo_paint()` for visual demo.

### During round (`round_tick`, line 658)
1. `round_tick(dt)`: For each active mower, calls `_mow()` to paint cells under the deck.
2. `_rams()`: O(n²) pairwise check of all mowers for ramming conditions.
3. `_gnomes_tick()`: Checks each mower vs each gnome for collisions.
4. `_sprink_tick(dt)`: Manages sprinkler state machine (spawn, warn, active, despawn).
5. `_dog_tick(dt)`: Manages dog state machine (park, warn, run with sine-wave path, return to park).

### Round end (`end_round`, line 739)
1. Recount cells to verify consistency.
2. Store per-round share percentages.
3. Call `super.end_round(winners)` which handles team_wins, match-decided check, and the round machine.

### Match end
- Best of 3: first to 2 round wins. If tied 1-1, sudden-death round (SUDDETIME = 0.6 × round_time).
- Results: extra_results() (line 1049) shows per-round lawn percentages and awards (Lawn Pro, Road Rage, Gnome Crusher, Speed Bump).

---

## Networking

### RPCs on the mode node

| RPC | Direction | Reliability | Payload | Purpose |
|-----|-----------|-------------|---------|---------|
| `_c_lawn(data: PackedByteArray, st: Array)` | Server → Clients | `unreliable_ordered` | Deflate-compressed grid byte array + stalled peer list | Sync lawn state to clients. Called ~7×/sec when dirty, 1×/sec for late joiners. |

### Other networked data (not RPCs)
- **Vehicle state**: The `vehicle.gd` base class handles RigidBody3D sync via `make_puppet()` / `net_apply()` for client-side interpolation.
- **Player spawn/seat**: Server spawns mowers and seats players; no RPC needed — the server sends the spawn directly.
- **Announcements**: `game.announce()` broadcasts text to all peers.

---

## Physics and Entities

### Mower vehicle (`vehicle.gd`, preset "mower", line 35)
- **Type**: `RigidBody3D` with arcade physics override (not pure physics).
- **Preset values** (line 36): mass=120 kg, speed=5.5 m/s, accel=4.0, turn=2.4, grip=8.0, ride_h=0.5 m.
- **Physics material**: friction=0.35, bounce=0.1 (set at line 252-254 of vehicle.gd).
- **Self-righting**: `apply_torque(global_basis.y.cross(Vector3.UP) * mass * 30.0 - Vector3(av.x, 0, av.z) * mass * 5.0)` (vehicle.gd line 449).
- **Crash eject**: `linear_velocity` delta > 11 m/s → eject driver (vehicle.gd line 438).
- **Visual model**: Kenney `car/tractor` (vehicle.gd line 184), yaw 180°.
- **Crash sound**: `veh_crash_metal` (vehicle.gd line 173).
- **Engine sound**: `veh_engine_small` loop, pitch/volume mapped to speed (vehicle.gd line 176).
- **Deck offset**: `DECK_FWD = 0.15 m` ahead of mower centre (game.gd line 58).
- **Cut radius**: `CUT_R = 0.85 m` (game.gd line 57).

### Lawn cells
- **Grid**: 32×20 = 640 cells, each 1.0 m square. Total lawn area: 64×40 m.
- **Visual**: `MultiMesh` with `BoxMesh` instances. Grass cells: tall (0.16–0.26 m). Mown cells: flat (0.03 m).
- **Stripe shade**: Determined by mower heading — `absf(fwd.x) > absf(fwd.z)` → longitudinal stripes (bit 4 set).

### Ramming physics (game.gd lines 752-799)
- **Distance check**: `RAM_R = 2.0 m` (flat, centre-to-centre).
- **Speed check**: `RAM_V = 3.2 m/s` closing speed.
- **Head-on**: Both stall if closing speed > RAM_V and both are fast enough (HEADON_DV = 0.9 threshold).
- **One-sided**: Faster mower stalls the slower one.
- **Knockback**: `RAM_KNOCK = 3.5 m/s` shove + 1.5 m upward impulse + 6 rad/s spin.
- **Steam effect**: `game.fx("steam", ...)` emitted every 0.45 s while stalled.

### Garden gnomes (game.gd lines 534-546)
- **Type**: Frozen `prop` (static, not a RigidBody).
- **Hit detection**: Distance < GNOME_HIT_R (1.45 m) + velocity toward gnome > GNOME_V (1.4 m/s).
- **Stall duration**: GNOME_STALL = 2.0 s.
- **Cooldown**: 3.0 s between gnome hits per player.
- **Visual**: Built from 9 parts — blue body, brown hat, pink face, red hat, white collar, sphere eyes.
- **Positioning**: `_gnome_spots()` uses seeded RNG, mirrors across x=0 for fairness. GNOME_GAP = 5.0 m minimum spacing.

### Dog (game.gd lines 922-969)
- **Type**: `kinematic` (AnimatableBody3D), server-animated.
- **Spawn**: Parked at `_dog_park()` = `(HX-3, 0.45, -HZ-3.2)`.
- **Speed**: DOG_V = 7.5 m/s.
- **Hit radius**: DOG_HIT_R = 1.3 m.
- **Stall duration**: DOG_STALL = 1.8 s.
- **Path**: Sine-wave from one side of lawn to the other, `sin(_dog_s * 0.9) * 1.6` lateral offset.
- **Visual**: Built from 10 parts — brown fur, dark legs, pink tongue, black nose, ears.
- **Announcement**: "WOOF! The dog got out!" with `kart_horn` sound.

### Sprinkler (game.gd lines 842-917)
- **Type**: Frozen `prop` at `_sprink_pos`.
- **States**: off → warn (2 s announcement) → on (4 s active) → off.
- **Radius**: SPRINK_R = 3.2 m (expanding over first 1 s).
- **Regrowth**: Turns cells within radius back to 0 (grass). Only affects non-grass cells.
- **Positioning**: Prefers leading team's stripes if lead > N/40 cells.
- **Interval**: SPRINK_FIRST = 12 s first activation, then every 13–17 s.
- **Visual**: Green base, grey stem, blue spray disc, status text "!! SPRINKLER: the grass grows back !!".

### Level geometry
- **Walls**: `wall_in(Vector3(-45, -3, -45), Vector3(45, 0, 45))` — nobody leaves the map.
- **Ground**: 90×1 m grass floor at Z=0.
- **Fence**: 4 fence walls around the lawn perimeter.
- **Mulch border**: Brick-red boxes 0.04 m thick around lawn edges.
- **Team sheds**: Coloured boxes with team-colored roofs at each end of the lawn.
- **Signs**: "KEEP OFF THE GRASS" and "BEWARE OF DOG" boards.
- **Trees**: `suburban/tree-large` and `suburban/tree-small` models.

---

## Player Input

The mower vehicle uses car-style driving (vehicle.gd lines 476-510):

| Input | Action | Button |
|-------|--------|--------|
| Left Stick (vertical) | Gas / brake + reverse | W/S keys |
| Left Stick (horizontal) | Steer left/right | A/D keys |
| {jump} | Boost (0.7 s, 2.5 s cooldown) | Space / X |
| {slap} | Ram lunge (1.2 s cooldown, +1 m/s upward impulse) | Click / Z |
| {use} | Exit mower | E / Enter |

**HUD prompt** (drive_prompt_for, line 1041): `"{drive}    {jump} boost    {slap} ram"`

**Stalled state**: `v.locked = true` — no movement, no lunging.

---

## Visuals / Audio

### Music
- **Track**: `Master_of_the_Feast.ogg` by Kevin MacLeod (CC BY 4.0).
- **Set**: `mow_your_stripes` (audio/music.txt line 18, also `sprinkler_jump`).

### Visual style
- **Toon shading**: `Build.toon()` applied to all materials.
- **Lawn**: MultiMesh with per-instance colour — grass cells use hash-based variation (0.2–0.26 green, 0.42–0.52 green, 0.13–0.17 green), team cells lerp from green to team colour (80% blend).
- **Mower deco**: Per-team coloured exhaust pipe, front/rear deck extensions (line 418-425).
- **Camera**: `shot_cam = "0,21,19,0,0,1.5"` (from round_mode.gd: cam_dist=10.5, cam_pitch=-38.0).

### Sound effects
| Effect | When | Source |
|--------|------|--------|
| `veh_crash_metal` | Mower crash/eject | vehicle.gd line 173 |
| `veh_engine_small` | Mower engine loop | vehicle.gd line 176 |
| `kart_hit` | Ram impact | game.gd line 796 |
| `poof` | Ram poof, dog hit | game.gd lines 797, 965 |
| `splash` | Sprinkler on, sprinkler spray | game.gd lines 855, 868 |
| `steam` | Stalled mower steam | game.gd line 648 |
| `oof` | Gnome hit | game.gd line 836 |
| `kart_horn` | Dog announcement | game.gd line 937 |
| `impact` | Gnome hit | game.gd line 835 |

### Announcements (text)
- "SPRINKLER! The grass is growing back!" (line 909)
- "WOOF! The dog got out!" (line 936)
- "%s RAMMED %s!" (line 795)
- "%s hit a garden gnome!" (line 834)
- "%s swerved for the dog!" (line 964)

---

## Bots

**Supported** (scripts/bots.gd line 31). Bot brain in `bot_input()` (line 1079):

### Bot behaviour
1. **Mowing**: Picks nearest unowned cell, preferring enemy stripes and cells ahead. Each bot has a "home lane" (z-band) to spread the team out.
2. **Ramming**: Periodically (every 1.2–2.2 s check) picks an enemy mower ahead and steers toward it. Lunges (button 4) when within 3.2 m with good approach angle.
3. **Gnome avoidance**: Steering weighted away from gnomes within 3.4 m.
4. **Dog avoidance**: Steering weighted away from dog within 4.0 m.
5. **Sprinkler avoidance**: Avoids cells within SPRINK_R+0.5 of active sprinkler.
6. **Stuck detection**: If moved < 1 m in 1.3 s, backs up for 0.9 s.
7. **Teammate collision**: Avoids teammate mowers and cells (5.0 cost).

### Filler bots
- `_balance()` (line 277): Maintains at least 2 bots per team (4v4 in mow_bots lab), keeps teams even.
- Human joiner takes a bot's team, bot leaves. Human leaver replaced by a bot.
- Bot names from BOT_NAMES array (line 83): "Chet", "Deb", "Lou", "Kit", "Moe", "Ida", "Sal", "Viv", "Ray", "Fay", "Hal".
- Bots fill to at least 2v2; max 16 players total.

---

## Labs

### Lab list (META.labs, line 46)
`mow_paint`, `mow_ram`, `mow_bots`, `mow_rules`, `mow_spawn`, `mow_procgen`

### Lab descriptions
| Lab | What it tests |
|-----|---------------|
| `mow_paint` | (0) RED drives east, cells turn RED. (1) BLUE drives back west, cells turn BLUE, RED loses cells. (2) Timeout winner is the team with more lawn. (3) Sprinkler regrows grass only within its circle. Verifies cell counts match recount at every step. |
| `mow_ram` | (0) RED rams BLUE at speed + lunges → BLUE stalls, host doesn't, stalled BLUE can't mow. (1) Teammate bumps don't stall. (2) Slow bumps don't stall. (3) Hitting a gnome stalls the host. |
| `mow_bots` | 4v4 bots play a full match. Verifies: lawn gets mown, rams happen, a team wins, bots mowed > 50% of lawn in round 1. |
| `mow_rules` | Cell credit cooldown (re-mowing sprinkler-regrown grass credits nobody within 5 s). Tailgating at same speed doesn't stall. Card shows correct ROUND_T. |
| `mow_spawn` | Spawn point fairness: joiners, filler bots, leaves, flipped mowers, round 2. Verifies no shared mowers, no two riders on one mower, SPOT_GAP clearance. |
| `mow_procgen` | 200 seeds × 3–6 gnomes × 3 rounds, twice each. Verifies determinism, mirroring, spacing (≥ 5 m), lawn bounds, no shortage of gnomes. |

### Lab scripts
- `LAB_SOLO` (line 86): `["mow_paint", "mow_ram", "mow_rules"]` — no filler bots, no hazards, round_time = 999 s.
- `mow_bots` (line 574): 4v4 bots play, match ends → lab_report with stats.
- `mow_spawn` (line 1516): Scripted join/leave/flip sequence at specific timestamps.
- `mow_procgen` (line 1601): Validator over 200 seeds.

### Lab.sh integration
- `mow_procgen` → `echo mow_your_stripes` (lab.sh line 79).
- `bots_mow_your_stripes` in lab.sh lab list (line 84).

---

## Port Risks

### 1. Lawn grid rendering (MultiMesh)
**Godot-specific**: Uses `MultiMesh` with `TRANSFORM_3D` and per-instance colours (game.gd lines 219-231). One instance per cell (640 total). Cells updated only when changed (`_vis` comparison).

**Unity port**: Replace with `Graphics.DrawMeshInstanced` or `Graphics.DrawMeshInstancedIndirect`. The per-cell colour lerp (line 249) and height variation (line 245) must be replicated. The stripe shade (bit 4) changes colour darkening (line 251).

### 2. Lawn sync compression
**Godot-specific**: `PackedByteArray.compress(FileAccess.COMPRESSION_DEFLATE)` / `decompress()` (game.gd lines 975, 987). 640 bytes → very small. Sent `unreliable_ordered` at ~7 Hz.

**Unity port**: Use `System.IO.Compression.DeflateStream` or a lightweight LZ4 variant. The `unreliable_ordered` delivery requires a custom UDP channel with ordering.

### 3. Mower arcade physics
**Godot-specific**: `RigidBody3D` with manual torque/force application (vehicle.gd line 449 self-righting, line 505 thrust). Car-style steering: `angular_velocity.y = steer * turn_rate * clampf(...)`. Grip force lateral to heading.

**Unity port**: `Rigidbody` with `AddForce`/`AddTorque` or `CharacterController`. The self-righting torque (`global_basis.y.cross(Vector3.UP) * mass * 30.0`) needs careful tuning in Unity's physics. The crash-eject threshold (dv > 11 m/s, vehicle.gd line 438) is Godot-specific.

### 4. Mower model override
**Godot-specific**: Kenney `car/tractor` model placed over physics shapes via `Models.place()` (vehicle.gd line 213), then hidden physics meshes. Tyres replaced with `car/debris-tire` (line 229).

**Unity port**: Same approach — hide physics collider, place a mesh. Ensure the model scale matches the physics bounds.

### 5. Lawn cell painting logic
**Godot-specific**: `paint_cell()` (line 695) uses a simple byte array with bitwise ops. The credit system (`_credit_t`) uses round timer as timestamp.

**Unity port**: Straightforward to port — just an array + timestamp comparison. The `recount()` function (line 720) is a simple scan.

### 6. Ram detection
**Godot-specific**: O(n²) pairwise distance/velocity check (game.gd line 752-783). Uses `linear_velocity.dot(n)` for closing speed, `RAM_R = 2.0 m` distance, `RAM_V = 3.2 m/s` speed threshold.

**Unity port**: Straightforward, but `linear_velocity` in Unity's Rigidbody may differ slightly from Godot's Jolt. Test the ram threshold tuning.

### 7. Sprinkler regrowth
**Godot-specific**: Iterates all 640 cells every 0.3 s while active (game.gd line 859), checks distance to sprinkler position. Only regrows non-grass cells within expanding radius.

**Unity port**: Simple to port. The `SPRINK_R = 3.2 m` and expansion timing (1 s ramp) need to match.

### 8. Dog kinematic animation
**Godot-specific**: `AnimatableBody3D` with manual `global_transform` updates each frame (game.gd line 950). Sine-wave path: `sin(_dog_s * 0.9) * 1.6` lateral offset.

**Unity port**: Use `Transform.position` updates or a `CharacterController`. The sine-wave path is trivial in Unity.

### 9. Gnome procedural placement
**Godot-specific**: `_gnome_spots()` (line 508) uses `Seeded` class for deterministic placement with mirroring. 60 iterations per gnome, 6 attempts total.

**Unity port**: Port the `Seeded` class (it's pure math, no Godot API). The `mirror_x` and `yaw_mirror_x` helpers (seeded.gd lines 142-177) are pure functions.

### 10. MultiMesh lawn on dedicated servers
**Godot-specific**: `_build_lawn()` only runs when `not Net.dedicated` (game.gd line 204). Dedicated servers skip the MultiMesh entirely.

**Unity port**: Same pattern — skip lawn rendering on headless/server builds.

### 11. Announcements
**Godot-specific**: `game.announce()` broadcasts text to all peers. Uses Godot's multiplayer RPC for broadcast.

**Unity port**: Replace with Unity's networking broadcast (NetworkManager, Mirror, or Netcode for GameObjects).

### 12. Sound effects
**Godot-specific**: `game.sfx()` and `game.fx()` use Godot's audio system (`AudioStreamPlayer3D` for 3D sounds, `GPUParticles3D` for visual effects).

**Unity port**: Replace with `AudioSource.PlayScheduled()` / `AudioSource.PlayOneShot()` and Unity particle systems. The engine sound loop (vehicle.gd `_engine_tick()`) uses pitch/volume mapped to speed — replicate with Unity's `AudioSource.pitch` and `volume`.

### 13. Toon shader
**Godot-specific**: `Build.toon()` applies a custom toon material (game.gd line 217).

**Unity port**: Use Unity's URP toon shader or a custom shader with step-based normal lighting.

### 14. Camera configuration
**Godot-specific**: `cam_dist = 10.5`, `cam_pitch = -38.0` (game.gd line 142-143). `shot_cam = "0,21,19,0,0,1.5"` (META line 45).

**Unity port**: These are tuning values, not engine-dependent. Recreate the camera rig with equivalent FOV/distance.

### 15. Jolt physics specifics
**Godot-specific**: Godot 4.7.2 uses Jolt physics. The mower's `mass = 120 kg`, `angular_damp = 1.5`, and custom `PhysicsMaterial` (friction=0.35, bounce=0.1) will behave differently in Unity's PhysX.

**Unity port**: Tuning required. The self-righting torque, grip force, and crash-eject threshold should be re-tested. The mower's `linear_velocity` is used for ram detection — Unity's velocity may differ slightly.

### 16. Late-joiner lawn sync
**Godot-specific**: Clients receive the full grid via `_c_lawn` RPC once per second (game.gd line 596). Late joiners get the full state.

**Unity port**: Same pattern — send compressed grid on connect. The `unreliable_ordered` reliability needs to be implemented manually in most Unity networking solutions.

---

## Known Unfinished Items (from game.gd line 23-24)

- Sounds are stock (kart_hit, splash, oof, kart_horn) — no custom SFX.
- No mower engine sound (the `veh_engine_small` loop is generic).
- The lawn/gnome/dog visuals were only checked in screenshots, never in a real networked game.
