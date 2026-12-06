> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# DRIVEWAY AVALANCHE — Unity Port Notes

> Generated from `games/driveway_avalanche/game.gd` (1306 lines) and the SmuckoDome engine core.

## Summary

**DRIVEWAY AVALANCHE** is a "1 vs All" mini-game (best of 3 rounds, 45 s per round). One player (the **IT**) stands at the top of a steep hillside driveway on a concrete landing in front of a garage, armed with a pile of junk. All other players (**climbers**) start at the bottom (the street) and must climb uphill to reach the IT and tag them (bump into them or use {slap} from up to 2 m away). The first climber to tag the IT wins the entire round for **all** climbers. The IT wins the round by surviving the 45-second timer.

With 8+ players, two ITs share the landing. The IT can cycle through 4 rollable junk types (BIN, TYRE, BEACH BALL, GRILL) with {use}, drop a heavy FRIDGE with {grab}, and {slap} to shove climbers who reach the landing. Junk rolls downhill and bowls over climbers it touches, sending them sliding back down the hill with a grace period before they can be hit again. Climbers can catch light junk (BIN, TYRE, BEACH BALL) with {grab} to make it harmless. Cover is provided by a parked car (junk bounces off it), a fence along the right edge, and hedges.

**Win condition:** First climber to tag the IT wins the round for all climbers. If the clock runs out, the IT(s) win the round. The match is best of 3 rounds; for "1 vs All" the scoring uses points (IT wins = 2 pts each, crowd wins = 1 pt each winner).

## Files

| File | Role |
|------|------|
| `games/driveway_avalanche/game.gd` | The entire game: META, level geometry, rules, bots, labs (1306 lines) |
| `games/driveway_avalanche/level.png` | Vote-menu thumbnail (static image only) |
| `games/driveway_avalanche/game.gd.uid` | Godot resource UID |

The game extends `res://scripts/modes/round_mode.gd` (the best-of-3 round machine).

## State

### Server-side variables (lines 123-145)

| Variable | Type | Description |
|----------|------|-------------|
| `_st` | `Dictionary` (IT pid -> state) | Per-IT state: `sel` (junk index 0-3), `cd` (cooldowns per junk type), `shove` cooldown, `pressed`/`prev` button state, `raw` input buffer (line 498) |
| `_junk` | `Array` | Live junk entity IDs, oldest first. Max 26 (line 86). |
| `_pen` | `StaticBody3D` or `null` | Countdown barrier at z=15.6 (line 97). Collision layer toggled between 2 and 0. |
| `_imm` | `Dictionary` (climber pid -> float) | Grace period (seconds) after a climber gets back up. Junk can't bowl them (line 76, 127). |
| `_slide` | `Dictionary` (climber pid -> float) | Seconds remaining of downhill slide after being bowled (line 75, 128). |
| `_prev_b` | `Dictionary` (pid -> int) | Previous button bitmask per player, for press detection (line 129). |
| `_bs` | `Dictionary` (pid -> bot brain dict) | Bot climber state: route, waypoint, wait timer, stuck timer, side preference (line 130, 1069). |
| `_bc_t` | `float` | Timer for broadcasting state (line 131). |
| `_demo_t` | `float` | Timer for solo-host "demo avalanche" (line 132). |
| `_shot_bots` | `Array` | Bot peer IDs for screenshot runs (line 133). |
| `_bot_t_shot` | `float` | Clock for bot input in screenshot runs (line 134). |
| `bowled` | `Dictionary` (IT pid -> int) | Count of climbers bowled per IT (line 136). |
| `strikes` | `Dictionary` (IT pid -> int) | Count of 3+ climbers hit by one throw (line 137). |
| `got_bowled` | `Dictionary` (climber pid -> int) | Times each climber was bowled (line 138). |
| `fringed` | `Dictionary` (climber pid -> int) | Times each climber was hit by the fridge (line 139). |
| `tags` | `Dictionary` (climber pid -> int) | Tag count per climber (line 140). |
| `catches` | `Dictionary` (climber pid -> int) | Junk caught per climber (line 141). |
| `shoves` | `Dictionary` (IT pid -> int) | Shove count per IT (line 142). |
| `_tot_rolls` | `int` | Total junk thrown this round (line 143). |
| `_tot_hits` | `int` | Total junk-climber hits this round (line 144). |
| `_side_wins` | `Dictionary` ("crowd"/"it" -> int) | Match score (line 145). |

### Client-side variables (lines 147-150)

| Variable | Type | Description |
|----------|------|-------------|
| `_cl` | `Dictionary` | Synced state from server (ITs, cooldowns, immunity, round number, phase, rate) (line 148). |
| `_cam_round` | `int` | Last round number seen; triggers camera reset (line 149). |
| `_guide` | `Array` | 10 `MeshInstance3D` spheres for the IT's roll guide (line 150). |

## Flow

### Setup (`_init()` lines 153-159)
- Sets `round_time = 45.0`, `cam_dist = 9.0`, `cam_pitch = -22.0`, `spawn_center = (0, 1, 18)`, `kill_y = -6.0`.

### Level build (`build_static()` lines 193-307)
- **Every peer** builds the level identically:
  - Hard boundary walls (line 194).
  - Street, front verge, concrete driveway slab (lines 198-200).
  - **The hill**: a rotated `Node3D` frame (line 203-206) containing a grass slab and concrete driveway, with dashed lane stripes (lines 210-214).
  - **Cover**: parked car (sedan model + collider at `(-1.9, 0, 3.0)`, line 101), fence runs along right edge (lines 232-235), hedge across right lawn (lines 237-242), bushes (lines 244-249), tree + basketball hoop on left (lines 251-257), static recycling bins (lines 259-261).
  - **The top**: landing block, garage + house with siding/trim/stone, junk pile (visual only), "THE TOP" and "JUNK PILE" signs (lines 264-289).
  - **Sides**: stepped stone retaining walls, fence lines, boundary colliders (lines 292-307).

### Round start (`server_start()` lines 422-434)
- Lab bots are spawned (lines 423-427).
- A countdown barrier is built (line 428).
- `super.server_start()` is called.
- Debug bot players are spawned via `--da-bots=N` (lines 430-434).

### Round setup (`setup_round()` line 481)
- Clears junk, immunity, slide, and bot brain state (lines 482-486).
- Re-runs IT setup (line 486).

### Server tick (`server_tick()` lines 518-528)
- Ensures ITs are picked (line 519).
- Toggles the countdown barrier collision layer (lines 520-521).
- Calls parent `server_tick` (line 522).
- Runs the solo-host demo avalanche (line 523).
- Broadcasts state every 0.1 s (lines 524-527).

### Round tick (`round_tick()` lines 596-604)
- Iterates each IT's state (`_tick_it`, lines 597-598).
- Processes junk collisions (`_tick_junk`, line 599).
- Iterates each climber (`_tick_climber`, lines 600-603).

### Round end (`end_round()` lines 582-591)
- Determines if IT won (line 585).
- Updates `_side_wins` (line 586).
- Calls parent `end_round` (line 590).
- Runs lab round-end checks (line 591).

### Match end
- `extra_results()` (lines 868-877) produces results: rounds won, summit tags, bowling league, strikes, safe hands, bowling pin shame, fridge magnet shame.

## Networking

### RPCs defined in `game.gd`

| RPC | Direction | Reliability | Parameters | Purpose |
|-----|-----------|-------------|------------|---------|
| `_c_state(Dictionary d)` | Server -> All clients | `unreliable_ordered` | `its`, `h` (per-IT: selected junk index, cooldowns, shove), `im` (per-climber immunity), `n` (round #), `ph` (phase) | Broadcasts game state for HUD prompts and roll guide (lines 897-899) |
| `_c_sound(String event, Vector3 pos, float size, float pitch)` | Server -> All clients | `unreliable` | Sound event name, position, volume size, pitch | Client-side 3D sound (lines 902-904) |

### Input from clients to server (via `game.gd`)
- `_s_input(Vector2 m, Vector2 r, Vector3 aim, int b)` — `unreliable_ordered` (line 661-662)
- `_s_input_ex(Vector2 m, Vector2 r, Vector3 aim, int b, Vector3 o, int pc, int d)` — `unreliable_ordered` (line 668-669)
  - `m`: camera-relative move
  - `r`: raw stick
  - `a`: aim direction
  - `b`: button bitmask (1=jump, 2=grab, 4=slap, 8=use, 16=sprint, 32=brake)
  - `o`: camera origin (for aim ray)
  - `pc`: press counter, `d`: press delta

### Custom input for ITs
- ITs get `{"m": Vector2, "a": Vector3, "b": int, "da": true}` (line 577). The `da` flag tells the engine this is a driveway_avalanche input, and the button bits 2/4/8 (grab/slap/use) are masked out so the IT can't grab/throw normally (line 576).

## Physics and Entities

### The hill geometry (lines 89-106)
- **Slope**: rises 9.0 m over 30.0 m horizontal (~16.7 degrees). `surface_y(z)` computes height at any z.
- **Driveway**: concrete strip x from -3.6 to +3.6.
- **Full width**: x from -8.0 to +8.0 (HALF_X).
- **Z range**: street at +15.0 to garage lip at -15.0.
- **Landing**: extends to z = -21.0 (LAND_BACK).

### Junk types (lines 65-71)

| Key | Label | Cooldown (s) | Hit Radius (m) | Knockdown (s) | Push Speed (m/s) | Launch Speed (m/s) | Mass | Bounce | Friction |
|-----|-------|-------------|----------------|---------------|-------------------|-------------------|------|--------|----------|
| `bin` | BIN | 0.85 | 0.6 | 1.2 | 7.0 | 10.0 | 8.0 | 0.2 | 0.5 |
| `tyre` | TYRE | 0.7 | 0.55 | 1.0 | 6.0 | 12.0 | 6.0 | 0.55 | 0.8 |
| `ball` | BEACH BALL | 0.4 | 0.65 | 0.6 | 3.5 | 8.0 | 1.2 | 0.8 | 0.4 |
| `grill` | GRILL | 1.6 | 0.65 | 1.5 | 8.0 | 8.0 | 25.0 | 0.15 | 0.5 |
| `fridge` | FRIDGE | 8.0 | 0.75 | 2.0 | 8.0 | 8.0 | 60.0 | 0.1 | 0.12 |

All junk is spawned as `prop` (RigidBody3D) via `game.spawn("prop", xf, d)` (line 690). Each junk type has a `parts` array defining its visual/physics shapes (lines 714-742).

### Junk shape definitions

- **BIN**: cylinder (r=0.4, h=1.0) + lid (cylinder, r=0.43, h=0.08) + handle (box) (line 718-721)
- **TYRE**: outer cylinder (r=0.45, h=0.32) + inner ring (r=0.22, h=0.34) (line 723-725)
- **BEACH BALL**: sphere (r=0.55) + stripe (cylinder, r=0.555, h=0.16) (line 728-730)
- **GRILL**: box (0.9 x 0.7 x 0.6) + handle cylinder + two legs (lines 732-736)
- **FRIDGE**: main box (1.9 x 0.8 x 0.85) + door lines + handles (lines 738-742). Lying on its back, tumbling end-over-end.

### Cover objects

- **Parked car**: `car/sedan` model with bounding box collider (1.9 x 1.35 x 4.2, line 227-230). Junk bounces off it.
- **Fence**: `suburban/fence` models with colliders along right edge (lines 232-235). Three runs with gaps (line 100).
- **Hedge**: `platformer/hedge` model with collider (lines 237-242).
- **Bushes**: `nature/plant_bushLarge` with convex hull shapes (lines 244-249).

### IT constraints (lines 612-618)
- IT must stay on the landing: `z > Z_TOP - 0.4` triggers a z-clamp (line 617).
- If IT falls below `RISE - 1.5`, they respawn at spawn point (line 615).
- `linear_velocity.z` is clamped to 0 when past the lip (line 618).

### Climber speed limits (lines 838-843)
- Uphill speed is capped: `UP_WALK = 3.2 m/s` (walk) or `UP_SPRINT = 4.0 m/s` (sprint).
- Excess speed is removed via `apply_central_force` (line 843).

### Bowled-over mechanics (lines 805-817)
- Player gets `knock(ko)` with the junk's knockdown time.
- `linear_velocity` set to downhill direction * push speed + upward impulse.
- `angular_velocity` set to random spin.
- Grace period = knockdown time + `IMMUNE` (0.8 s).
- `fx("poof", ...)` particle effect plays.

### Strike detection (lines 797-800)
- If a single piece of junk hits 3+ climbers, the IT gets a "STRIKE" announcement.

### Cooldown scaling (lines 382-390)
- `_rate()` = `rate_for(climbers_per_IT)` = `clamp(2.6 / max(climbers_per_IT, 0.5), 0.7, 1.3)` (line 390).
- All junk cooldowns are multiplied by `_rate()` (lines 638, 641).

## Player Input

### IT buttons (mapped to bit flags in `b`):
| Bit | Action | Effect |
|-----|--------|--------|
| 4 (slap) | Roll selected junk | Cycles to next junk if `{use}` also pressed; otherwise rolls the currently selected junk toward aim (lines 627-639) |
| 2 (grab) | Drop FRIDGE | Rolls the fridge (8 s cooldown) (lines 640-642) |
| 8 (use) | Cycle junk | Cycles `sel` through BIN/TYRE/BEACH BALL/GRILL (lines 627-628) |

### Climber buttons:
| Bit | Action |
|-----|--------|
| 1 | Jump |
| 2 | Grab (catch light junk, hold to catch) |
| 4 | Slap (tag the IT from up to 2 m away) |
| 16 | Sprint |

### Tag detection (lines 845-861)
- **Bump tag**: climber within `TAG_R = 1.2 m` of IT (flat distance, |dy| < 1.6).
- **Slap tag**: climber presses slap (`b & 4`) within `TAG_SLAP_R = 2.0 m`.
- Tag wins the round immediately for all climbers (line 860).

### Roll guide (lines 954-993)
- Client-side dotted yellow line from the IT's position along aim direction, projected onto the slope surface.
- Uses `PhysicsRayQueryParameters3D` from the IT's chest (line 979).
- Only visible on the client who is the IT.

## Visuals/Audio

### Level visuals (all built via `Build.*` helpers)
- **Palette**: concrete (`Color(0.66, 0.64, 0.6)`), siding (`0.86, 0.8, 0.68`), trim (`0.95, 0.95, 0.92`), stone (`0.55, 0.52, 0.48`), hedge green (`0.2, 0.45, 0.2`) (lines 108-113).
- **Ground**: grass slab, asphalt road, concrete driveway with dashed lane stripes (lines 198-214).
- **Garage**: siding box with stone foundation, door trim, window boxes (lines 268-277).
- **Signs**: "PRIVATE DRIVE" (line 220), "THE TOP" (line 288), "JUNK PILE" hint (line 289).
- **Scenery**: suburban houses/trees via `Build.surround()` (line 201), tree + basketball hoop (lines 251-257), recycling bins (lines 259-261).

### Audio events used

| Event | When | Location (line) |
|-------|------|-----------------|
| `grab` | IT cycles junk, throws non-fridge junk | 629, 710 |
| `boom` | IT throws FRIDGE | 710 |
| `slap` | IT shoves a climber, climber tags IT | 670, 855 |
| `oof` | Climber gets bowled | 813 |
| `impact` | Climber gets bowled | 814 |
| `jingle` | Climber tags IT | 856 |
| `poof` | Climber bowled (particle) | 812 |

### UI prompts (`prompt_for()` lines 907-930)
- IT: `"={slap} roll {JUNK_LABEL} {cd}    {use} next    {grab} FRIDGE {fridge_status}"` (line 919)
- Bowled climber: `"BOWLED OVER"` (line 923)
- Near IT: `"{slap} TAG {IT_NAME}"` (line 927)

### Camera
- IT camera: yaw = PI (looking downhill), pitch = -24.0 (lines 944-945).
- Climber camera: yaw = 0 (looking uphill), pitch = -22.0 (line 950).
- "YOU'RE IT" announcement when camera switches (line 947).

## Bots

### IT bot (`_bot_it()` lines 1008-1061)
- Targets the climber highest up the hill (closest Z, with distance penalty).
- Prefers beach balls up close (dist < 6), tyres far away (dist > 18), grills periodically.
- Shoves anyone within SHOVE_R on the landing.
- Drops fridge when 2+ climbers are mid-driveway or the target is past z=-4.
- Backs off sideways when a climber is on the landing.

### Climber bot (`_bot_climber()` lines 1066-1139)
- Follows one of 3 predefined routes (ROUTES, lines 117-121) with waypoints.
- Route 0: center driveway, no cover.
- Route 1: behind the parked car (uses cover at waypoint 0).
- Route 2: behind the fence on the right lawn (uses cover at waypoints 1-3).
- Waits at cover waypoints when junk is incoming (line 1117-1118).
- Sidesteps incoming junk (lines 1124-1129).
- Rushes the IT when reaching the top (lines 1078-1092).
- Gets unstuck by wiggle + jump after 1.5 s (lines 1131-1138).

### Demo avalanche (lines 531-544)
- When solo (no ITs yet), the junk pile auto-rolls random junk down the driveway.
- 9 pre-existing junk pieces at start, then new ones every 0.35-0.8 s.

## Labs

### Lab scenarios (lines 1143-1306)

| Lab | Description | What it measures |
|-----|-------------|------------------|
| `da_hit` | Bot IT at top rolls a BIN at a stationary climber at z=0, then drops the FRIDGE | Both junk types knock the climber over and slide them back (line 1217-1220) |
| `da_top` | Host starts at the lip, walks into the idle IT | Reaching the top and tagging wins the round for climbers (line 1227-1234) |
| `da_match` | 4 bots (host included) play a full match | Match ends with a winner, junk hits at least 3 times (line 1235-1249) |
| `da_scale` | 12 players: 2 ITs, faster junk | Two ITs assigned, rate scales correctly (line 1250-1259) |
| `da_rules` | Host is IT, 2 bots climb | Shove range (2.6 m), immunity protects from shoves, rate floor = 0.7, card shows 45s (line 1262-1305) |

### Lab entry in `META.labs` (line 54)
```gdscript
"labs": ["da_hit", "da_top", "da_match", "da_scale", "da_rules"]
```

### Debug flags (line 31)
- `--da-host-it` — host becomes the IT
- `--da-bots=N` — spawn N extra bot climbers
- `--da-bot-host` — a bot plays the host as IT

## Port Risks

### 1. Slope physics (Jolt-specific)
- The hill is a **single rotated physics body** (lines 203-208): a thick grass slab with a thin concrete strip on top, rotated by `atan2(RISE, LEN)` degrees around X. In Unity, this will need to be a single rotated collider or a custom slope surface. The `surface_y(z)` function (lines 168-173) is the mathematical height map; any physics engine difference in how bodies slide on slopes will change knockdown distances.
- **Risk**: Jolt's friction/rolling behavior on rotated colliders may differ from Unity's PhysX. The SLIDE_F / SLIDE_MAX constants (lines 74-75) are tuned for Jolt.

### 2. Junk collision detection
- Junk-climber hits use a **distance check** against the junk's hit radius (line 783), not a physics collision event. The fridge uses a special axis-aligned hitbox (lines 779-783) that ignores the long axis. In Unity, this simple distance check should port directly.
- **Risk**: The fridge's axis-aligned hitbox (line 781-783) uses the junk's local X axis (`o.global_basis.x`). In Unity, the orientation representation differs.

### 3. Roll direction math
- `roll_dir()` (lines 394-401) computes a spread-limited direction from the IT toward the aim target, clamped to `SPREAD_DEG = 38.0` degrees from straight down the slope. Uses `atan2` + `deg_to_rad` + `sin`/`cos` (lines 399-400).
- **Risk**: Godot's `deg_to_rad` / `rad_to_deg` and `atan2` are standard; Unity's equivalent should be fine. But the SPREAD_DEG value may feel different with Unity's physics.

### 4. Physics interpolation
- Every entity has `physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_ON` (game.gd line 250). Puppets lerp between snapshots (prop.gd lines 217-221, player.gd lines 287-290).
- **Risk**: Unity doesn't have an equivalent to Godot's physics interpolation. You'll need to implement client-side interpolation manually (the lerp factor `1.0 - exp(-18.0 * dt)` at prop.gd line 218).

### 5. Prop parts system
- Junk is built from `parts` arrays (line 714-742) with `Build.add_parts()` (build.gd lines 633-684), which creates both `CollisionShape3D` and `MeshInstance3D` children. Each part is a box, cylinder, or sphere with optional offset/rotation.
- **Risk**: This is a custom system. In Unity, you'd need to recreate the multi-shape Rigidbody setup. The fridge's tumbling behavior (spin ~0.8x normal, line 701) depends on its box shape.

### 6. Audio system
- `Audio.at()` (audio.gd line 132) loads OGG files from `res://audio/<event>/` at runtime, picks a random variant, applies pitch wobble, voice caps, and 3D positioning. No Godot AudioStreamPlayer3D in the scene tree — it's a custom audio manager.
- **Risk**: The entire audio loading pipeline is custom. In Unity, you'd use `AudioSource.PlayOneShot()` but need to recreate the random variant selection, voice cap logic, and pitch wobble.

### 7. Build helpers
- `Build.box()`, `Build.cyl()`, `Build.collider()`, `Build.fence_wall()`, `Build.surround()`, `Build.board()`, `Build.paint()`, `Build.hint()`, `Build.banner()`, `Build.label()`, `Build.cyl()` — all custom static builders (build.gd). They create Godot nodes with specific materials (StandardMaterial3D with triplanar textures, toon shading).
- **Risk**: The "toy diorama" visual style (toon shading + ink outlines, lines 142-162) uses custom shaders (`OUTLINE_SHADER`, `WATER_SHADER` baked into build.gd). In Unity, these would need to be recreated as URP shaders.

### 8. Player knockdown
- `player.knock(t)` (player.gd line 278) sets `knocked = max(knocked, t)`. The player entity's `_physics_process` checks `knocked > 0.0` to skip movement (player.gd line 285+). This is a simple boolean-ish flag, not a state machine.
- **Risk**: Straightforward to port, but the knockdown visual (spinning, falling) depends on Jolt's rigid body response.

### 9. Server-authoritative input
- All input goes through `game.inputs[pid] = {...}` and the server reads button presses from `game.inputs` (round_mode.gd). The IT's `_it_inputs()` (lines 562-579) captures raw input, masks grab/slap/use bits, and adds a `da: true` flag.
- **Risk**: The custom input format (`{"m": Vector2, "a": Vector3, "b": int, "da": true}`) needs to be mapped to Unity's input system.

### 10. Cooldown scaling
- `_rate()` formula (lines 382-390): `clamp(2.6 / max(climbers_per_IT, 0.5), 0.7, 1.3)`. This is a simple math function but affects game balance significantly. The tuned values (lines 66-70) assume Jolt physics.
- **Risk**: The entire balance (cooldowns, knockdown times, push speeds) may need rebalancing in Unity.

### 11. Bot routes
- Three hardcoded routes (ROUTES, line 117-121) with [x, z, cover] waypoints. The bot follows waypoints sequentially, waiting at cover when junk is incoming.
- **Risk**: The route coordinates are in world space. In Unity, the level geometry may have slightly different dimensions, requiring route adjustment.

### 12. Lab system
- Labs use `Net.lab` string matching and scripted bot inputs with time-based triggers (lines 1149-1306). They respawn players at specific positions and check metrics in `lab_m`.
- **Risk**: The lab system is deeply coupled to Godot's `OS.get_cmdline_user_args()` (line 369-374) and `Net.lab`. In Unity, you'd need a similar debug/scenario system.
