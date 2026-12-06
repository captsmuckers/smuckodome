> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# Bucket Brigade — Unity Port Notes

> Mode ID: `bucket_brigade` &middot; Type: Teams, best of 3 &middot; 2–16 players &middot; Author: Claude &middot; Quick mode

## Summary

Two teams (RED on the west, -x; BLUE on the east, +x) compete to fill their kiddie pool with water drawn from a central spigot post with four taps. Players grab a bucket, hold it under a tap to fill it, carry it back to their pool and hold it over the water to pour. Water behaves physically: walking spills, sprinting spills more, bumps and slaps spill, tipping empties, and throwing splashes all the water where it lands (60 % keeps if it lands in a pool). Players can grab buckets out of enemy hands, slap enemy carriers, and slap the enemy pool to slosh water out. The team whose pool is fuller when the 60-second clock runs out wins the round; filling a pool to the brim wins early. Best of 3 rounds.

## Files

| File | Role |
|------|------|
| `games/bucket_brigade/game.gd` (1281 lines) | Everything: META, constants, level building, round state, bucket physics, spilling/pouring logic, splash knockback, bot AI, lab scenarios, HUD, prompts, stats/awards, and the single RPC. Extends `res://scripts/modes/round_mode.gd`. |
| `games/bucket_brigade/level.png` | Static screenshot for the level picker (not loaded at runtime). |

No separate lab files — all four lab scenarios are embedded as methods in `game.gd` (`_lab_deliver`, `_lab_spill`, `_lab_rules`, `_once`).

## State (server-side)

### Per-round state (cleared in `setup_round`)

| Variable | Type | Meaning |
|----------|------|---------|
| `pool` | `[float, float]` | Litres in each team's pool (index 0 = RED, 1 = BLUE). |
| `cap` | `float` | Pool capacity in litres: `POOL_CAP_BASE + POOL_CAP_PER * max(team_sizes)`. Default 120 L. |
| `buckets` | `Array` | List of prop entity IDs (RigidBody3D children of the mode node). |
| `lvl` | `Dictionary` (eid -> float) | Current water litres in each bucket. |
| `holder` | `Dictionary` (eid -> int) | Peer ID of the player holding the bucket last tick. |
| `thrower` | `Dictionary` (eid -> int) | Peer ID of the player who threw the bucket (while it flies). |
| `fly_t` | `Dictionary` (eid -> float) | Seconds the bucket has been in the air. |
| `_pv` | `Dictionary` (eid -> Vector3) | Bucket velocity last tick (for delta-V jolt calculation). |
| `_rel_t` | `Dictionary` (eid -> float) | Seconds since the bucket was released (for throw detection). |
| `_rel_by` | `Dictionary` (eid -> int) | Peer who last released the bucket. |
| `_idle` | `Dictionary` (eid -> float) | Seconds an empty bucket has been idle far from everything. |
| `_fx_acc` | `Dictionary` (eid -> float) | Cumulative litres spilled since last splash puff VFX. |
| `_fx_t` | `Dictionary` (eid -> float) | Time of last splash puff VFX. |
| `_wob` | `[float, float]` | Pool water wobble amplitude for client visual. |
| `_slosh_cd` | `Dictionary` (pid -> float) | Per-player slosh cooldown timer. |
| `_steal_t` | `Dictionary` (eid -> float) | Time the bucket was last stolen (for steal lock). |
| `my_bots` | `Array` | Peer IDs of filler bots spawned by this mode. |
| `_bstate` | `Dictionary` (pid -> dict) | Per-bot AI state (`raid_at`, `raid_end`, `go`). |
| `poured`, `spilled`, `stolen`, `sloshed`, `splashed` | `Dictionary` (pid -> float/int) | Per-player stats for MVP awards. |
| `total` | `[float, float]` | Total litres each team poured (for results). |
| `_fill_snd`, `_fill_glug` | `Dictionary` (eid -> float) | Tap sound scheduling per bucket. |
| `_pool_q` | `[int, int]` | Quarters of each pool already chimed (ding sound). |

### Client-side state

| Variable | Type | Meaning |
|----------|------|---------|
| `_cl` | `Dictionary` | Last received `_c_state` RPC payload (pool levels, bucket levels, wobble). |
| `_pool_water` | `[Node3D?, Node3D?]` | Cylinder mesh instances for pool water (client scales Y to show level). |
| `_gauge` | `[Node3D?, Node3D?]` | Gauge bar mesh instances behind each pool (client scales Y). |
| `_discs` | `Dictionary` (eid -> MeshInstance3D) | Water disc meshes inside each bucket (client creates on demand). |

### Lab state

| Variable | Type | Meaning |
|----------|------|---------|
| `_lab` | `Dictionary` | Current lab scenario state (steps, timers, temp data). |
| `_lab_done` | `bool` | Lab completed. |
| `_lab_tw` | `Array` | Override for `timeout_winners()` in labs. |

## Flow

### Setup (`server_start` -> `server_tick` -> `setup_round`)

1. `server_start()` (game.gd:223) checks `Net.short_rounds` (clamps to 12 s) and `Net.lab` (sets `round_time = 999.0` for lab scenarios). Calls `_balance()` then `_next_round()`.
2. `_next_round()` (round_mode.gd:321) increments `round_n`, respawns players at `round_spawn()`, calls `setup_round(round_n)`.
3. `setup_round()` (game.gd:332):
   - Resets `pool = [0,0]`, `_wob`, `_pool_q`.
   - Computes `cap = POOL_CAP_BASE + POOL_CAP_PER * max(team_sizes)`.
   - Despawns old buckets, spawns `clampi(players().size() + 2, 4, 12)` new bucket props in a ring around the spigot.
   - Each bucket: `prop` entity with `{"name": "BUCKET", "parts": [{"shape": "cyl", "radius": 0.24, "height": 0.36, ...}], "mass": 1.5, "model": "survival/bucket"}`. Inertia set to `mass * 0.35` on all axes.
   - If shot-run (`--screenshot`): sets pools partially full and buckets with preset water levels for a photo.

### Round start (`_next_round` -> countdown)

The round_mode base class handles the 3-second countdown, then sets `phase = "play"` and announces "GO!".

### Round play (`round_tick`)

Called every server tick (game.gd:403):

1. Dampens `_wob` (pool wobble decay).
2. Determines who holds which bucket by checking `player.grab_target` for all players.
3. Calls `_player_tick(p, dt)` for each player (sprint boost, slosh check).
4. Calls `_bucket_tick(b, hands, dt)` for each bucket (filling, spilling, throwing, idle reset).
5. Checks if any pool reached capacity (`pool[t] >= cap`): announces and calls `end_round()`.

#### `_player_tick` (game.gd:429)

- Tracks grab button state changes to detect presses.
- Applies sprint force if carrying a bucket and holding sprint (bit 16 of `b`): `apply_central_force(mv * (SPRINT_V - 5.5 * 0.7) * 14.0 * p.mass)` — overrides the normal carry speed.
- Checks for pool slosh: if not carrying, `{slap}` pressed, and cooldown expired, and standing near enemy pool within range, sloshes `SLOSH_L` (1.0 L) out of the enemy pool, plays splash VFX, sets cooldown.

#### `_bucket_tick` (game.gd:463) — the core simulation

1. **Steal detection**: If two players of different teams hold the same bucket, the newest grabber wins (unless within `STEAL_LOCK` seconds of a previous steal). Steal spills `STEAL_SPILL` (20 %) of the water.
2. **Throw detection**: If the bucket has been held, then released, then moving faster than `THROWN_V` (4.5 m/s) over the enemy pool, it's flagged as thrown. If released over own pool, it's a pour, not a throw.
3. **Splash on landing**: When the thrown bucket slows or hits something, `_splash()` empties all water, knocks over enemies within `SPLASH_R` (1.9 m), and plays splash VFX.
4. **Mass follows water**: `mass = 1.5 + 0.35 * L` (full bucket = 5.0 kg). Inertia updated to match.
5. **Pouring**: If over a pool (`_pool_at()` returns team index), pours at `POUR_RATE` (16 L/s).
6. **Tipping**: If `up.y < TIP_UP` (0.5), spills at `TIP_RATE` (14 L/s).
7. **Walking spill**: If carried, spills based on walking speed above `WALK_FREE` (2.6 m/s) at `WALK_SPILL` (0.45 L/s per m/s). Sprinting adds `SPRINT_SPILL` (0.8 L/s).
8. **Jolt spill**: If velocity delta > `JOLT_DV` (3.0 m/s) in one tick, spills `(dv - JOLT_DV) * JOLT_K` litres.
9. **Filling**: If upright (`up.y > 0.75`) and near a tap (within `NOZ_FILL_R`), fills at `FILL_RATE` (5 L/s). Plays tap/glug sounds.
10. **Idle reset**: If empty and far from everything for `IDLE_RESET` (12 s), or out of bounds, resets to home position.

### Round/match end

- **Early win** (game.gd:422): Pool reaches capacity -> `end_round(team_ids(t))`.
- **Timeout** (round_mode.gd:418): `round_left <= 0` -> `_timeout()` -> `timeout_winners()` (game.gd:721): team with more water wins; if within 0.5 L, no winner (draw).
- **Match**: Best of 3 (`ROUNDS = 3`). If tied 1-1, sudden death round (`SUDDEN_DEATH_TIME` = 0.6 * `round_time`).
- **Stats**: `extra_results()` (game.gd:837) shows MVP awards: Bucket Brigadier (most poured), Pickpocket (most steals), Pool Shark (most sloshed), Leaky Bucket (most spilled).

## Networking

### RPCs in `game.gd`

| RPC | Direction | Reliability | Payload | Purpose |
|-----|-----------|-------------|---------|---------|
| `_c_state(d)` | Server -> All clients | `unreliable_ordered` | `{"p": [pool0, pool1], "cap": float, "b": {eid: level, ...}, "w": [wob0, wob1]}` | Pool levels, per-bucket water levels, pool wobble. Sent every 100 ms from `_broadcast_state()` (game.gd:729). |

### Client-side processing

- `_c_state` (game.gd:746): Stores dict in `_cl`.
- `_process` (game.gd:750): Every frame, reads `_cl` and:
  - Scales `_pool_water[t]` Y to show water level (game.gd:761).
  - Scales `_gauge[t]` Y bar (game.gd:766).
  - Applies wobble rotation to pool water (game.gd:770).
  - Creates/updates water disc `MeshInstance3D` inside each bucket prop (game.gd:773-795).

### Other networked data (from round_mode / mode base)

- Player positions/velocities via standard Godot multiplayer interpolation.
- Prop states (health, state bits) via `prop.net_flags` (prop.gd:253).
- Player grab state via `player.net_flags` (player.gd:293): bit 0 = holding something, high bits = grab_target eid.

## Physics and Entities

### Bucket props

- **Type**: `RigidBody3D` (prop.gd:1).
- **Shape**: Cylinder (`radius: 0.24`, `height: 0.36`) — defined at game.gd:348-350.
- **Mass**: Dynamic: `1.5 + 0.35 * water_litres` (game.gd:535). Full bucket = 5.0 kg.
- **Inertia**: `Vector3.ONE * mass * 0.35` (game.gd:351) — isotropic, matches player.gd carry torque assumptions.
- **Model**: `survival/bucket` Kenney model (game.gd:350).
- **Friction**: 0.8, `adamp` (angular damp): 1.0, `fragility`: 0.0.
- **Water disc**: Client-side `CylinderMesh` inside the bucket, scaled/positioned to show fill level (game.gd:785-795).

### Kiddie pools

- **Floor**: Cylinder mesh (non-colliding, `collide: false`) at game.gd:201.
- **Rim**: 16 box segments forming an inflatable ring (colliding, `collide: true`) — players can hop over them (game.gd:204-207).
- **Water**: Cylinder mesh, scaled Y to show fill level (game.gd:208-209). Color: team color.
- **Gauge bar**: Box behind the pool, scales Y with fill level (game.gd:215).

### Level geometry (build_static, game.gd:164)

| Element | Type | Details |
|---------|------|---------|
| Hard walls | `wall_in()` | `(-40, -3, -40)` to `(40, 0, 40)` — invisible player-only barriers (layer 2). |
| Grass floor | `Build.box()` | 80 x 1 x 80 plane at y=-0.5. |
| Surround | `Build.surround()` | HX=13, HZ=8 yard boundary. |
| Fence walls | `Build.fence_wall()` | Two on x-axis, two on z-axis, at y=0.6. |
| Team tint | `Build.box()` | Faint team-colored tint on each half of the lawn. |
| Spigot post | `Build.box()` | 0.22 x 1.7 x 0.22 at center, wood color. |
| Tap post cap | `Build.cyl()` | Concrete cylinder on top of post. |
| 4 taps | `Build.cyl()` each | Pipes from post (radius 0.045, height NOZ_R), red handles (0.08 radius), downward spouts (0.03 x 1.51), wet patches (0.5 radius). Tap height NOZ_Y = 1.55 m. |
| "SPIGOT" sign | `Build.board()` | Text board at z=-2.4. |
| 2 trees | `Build.model()` | `suburban/tree-large` and `suburban/tree-small`. |
| Pool banners | `Build.banner()` | "RED POOL" / "BLUE POOL" on tall poles. |

### Collision layers

- **Layer 1**: Static bodies (floor, fences, pool rim) — default physics layer.
- **Layer 2**: Player-only barrier walls (prop passes through).
- **Bucket collision**: Cylinder shape on the RigidBody3D prop.
- **Player collision**: Capsule (player.gd uses BODY_H = 1.8, radius 0.36).

### Key physics constants

| Constant | Value | Meaning |
|----------|-------|---------|
| `BUCKET_L` | 10.0 L | Bucket capacity. |
| `FILL_RATE` | 5.0 L/s | Fill speed under tap. |
| `POUR_RATE` | 16.0 L/s | Pour speed over pool. |
| `JOLT_DV` | 3.0 m/s | Velocity delta threshold for spill. |
| `JOLT_K` | 0.6 L/(m/s) | Spill rate above threshold. |
| `THROWN_V` | 4.5 m/s | Speed to be considered thrown. |
| `SPLASH_R` | 1.9 m | Splash knockback radius. |
| `SLOSH_L` | 1.0 L | Water sloshed per slap. |
| `SLOSH_CD` | 2.0 s | Slosh cooldown. |
| `STEAL_LOCK` | 1.0 s | Buckets can't be stolen back immediately. |
| `IDLE_RESET` | 12.0 s | Empty bucket auto-resets. |
| `POOL_R` | 1.7 m | Pool radius. |
| `POOL_X` | 9.0 m | Pool center X distance from origin. |
| `POOL_CAP_BASE` | 30.0 L | Base capacity. |
| `POOL_CAP_PER` | 30.0 L | Per-player capacity adder. |

## Player Input

| Input | Button Bit | Behavior in Bucket Brigade |
|-------|-----------|---------------------------|
| `{grab}` | Bit 1 (`b & 1`) | Grab a bucket. Hold to carry. Tap to keep in hands. Hold to drop. |
| `{slap}` | Bit 2 (`b & 4`) | While carrying: throw the bucket (if moving fast enough). While empty near enemy pool: slosh water out (2 s cooldown). |
| Sprint | Bit 4 (`b & 16`) | Normally jump. In this mode: sprint boost when carrying a bucket. Mode applies extra force: `apply_central_force(mv * (SPRINT_V - 5.5 * 0.7) * 14.0 * p.mass)` (game.gd:446). |
| Movement | `m` (Vector2) | Standard movement input. |
| Aim | `a` (Vector3) | Standard aim direction (used for slosh target direction). |

Note: The sprint bit is repurposed from jump to sprint specifically for this mode (game.gd:442). The mode applies the sprint force directly rather than relying on the player script's normal sprint behavior.

## Visuals / Audio

### Visuals

- **Pool water**: Cylinder mesh scaled on Y axis to show fill level (game.gd:761). Color: team color (RED `Color(0.95, 0.25, 0.2)`, BLUE `Color(0.25, 0.5, 1.0)`).
- **Pool wobble**: Sinusoidal rotation on X/Z axes proportional to `_wob` amplitude (game.gd:770).
- **Gauge bar**: Box mesh behind each pool, fills with team color (game.gd:766).
- **Bucket water disc**: `CylinderMesh` inside each bucket prop, positioned at fill level, colored with `Build.water_mat(WATER)` (game.gd:785-795).
- **Splash VFX**: `game.fx("splash", pos, size)` — splash particle effect (game.gd:640, 658, 681).
- **Poof VFX**: `game.fx("poof", pos, 0.5)` — steal/reset effect (game.gd:497, 606).
- **Team halves**: Faint team-colored tint on the lawn (game.gd:175).

### Audio

| Sound | Type | When |
|-------|------|------|
| `"spigot"` | 3D SFX (Audio.at) | Tap turns on when a bucket arrives (game.gd:570). |
| `"glug"` | 3D SFX (Audio.at) | Looping glug while filling, every 0.8 s (game.gd:572-574). Pitch rises with fill level. |
| `"ding"` | 3D SFX (Audio.at) | Pool reaches each quarter-full milestone (game.gd:633). Pitch increases per quarter. |
| `"splash"` | 3D SFX + VFX | Spilling, splashing, sloshing (game.gd:459, 640, 658, 681). |
| `"poof"` | 3D SFX + VFX | Bucket stolen, idle reset (game.gd:497, 606). |

### Music

- Set: `"sporty"` (game.gd:27) — the "Teams" music set (music.gd:25).

### HUD

- **Pool bars** (game.gd:804): Two progress bars showing "RED X L" and "BLUE X L" with team colors.
- **Prompt** (game.gd:815): Dynamic context-sensitive prompts: "pour", "WRONG POOL", "fill at a tap", "EMPTY", "{sprint} run", "{slap} SPLASH", "{slap} slosh".

## Bots

### Filler bots (`_balance`, game.gd:235)

- Ensures at least 2 v 2, even teams. Adds bots to the smaller team.
- Bot peer IDs start at 940, names from `BOT_NAMES` array (11 names: Chet, Deb, Lou, Kit, Moe, Ida, Sal, Viv, Ray, Fay, Hal).
- Humans who join mid-match take a bot's place; the bot is removed (game.gd:279).
- Balance re-checked every 0.5 s during play (game.gd:376-377).
- In `bucket_bots` lab: 4 v 4 bots. In other labs: no filler bots.

### Bot AI (`bot_input`, game.gd:873)

Three states with timed transitions:

1. **Fetch & Deliver** (default): Finds nearest bucket not held by a teammate. Grabs it, fills at the nearest tap under the spigot, carries it to own pool.
   - Tap selection: `_best_tap()` picks the tap with fewest nearby players (game.gd:980).
   - Decision to deliver: if bucket is full (`L >= BUCKET_L - 0.4`) or has >= 3 L and is far from spigot.
   - Rarely throws full bucket at an enemy carrier in range (0.4 % per tick, game.gd:914).

2. **Raid** (periodic, 5-8 s duration): Moves toward enemy team, slaps nearby carriers, sloshes enemy pool.
   - Enabled when `t > raid_at` (random 8-22 s interval between raids).
   - Targets nearest enemy carrier within 3.5 m for slap.
   - Slaps enemy pool when close enough.
   - Sprints when more than 4 m from target.

3. **Idle timer**: Each bot has `raid_at` and `raid_end` timestamps (game.gd:882).

Bot input returns `{"m": Vector2, "a": Vector3, "b": int}` where `b` bits are: 2 = grab, 4 = throw, 16 = sprint.

## Labs

Four lab scenarios, registered in META.labs (game.gd:43):

### `bucket_deliver` (game.gd:1026)
Tests the core loop: fill a bucket at a tap, walk it to the pool, pour.
- Step 0: Host grabs a bucket under a tap, waits until full (verifies `filled_L` and `fill_s`).
- Step 1: Host walks to pool, holds it over water. Verifies `arrived_L`, `walk_spilt_L`, and that `pool_L` rose by what was poured.
- Passes if pool rises by >= 95 % of arrived water and enemy pool stayed at 0.

### `bucket_spill` (game.gd:1075)
Tests spilling mechanics across five sub-scenarios:
- Step 0: Tipped bucket on its side empties (verifies `tipped_left_L < 2.0`).
- Step 1: Walk 6 m with full bucket (verifies walk spill amount).
- Step 2: Sprint 6 m with full bucket (verifies sprint spills more and is faster).
- Step 3: Slap a carrier (verifies `slapped_left_L` matches `HIT_SPILL` = 35 %).
- Step 4: Throw a full bucket at an enemy (verifies splash empties bucket and knocks enemy).

### `bucket_bots` (game.gd:389)
Full bot match: filler bots play until the match ends. Reports stats (rounds, team wins, litres, poured, spilled, steals, sloshed, splashes, winner).

### `bucket_rules` (game.gd:1184)
Tests specific rules:
- Step 0: Slosh amount and cooldown (presses slosh 3 times at 0.5 s, 1.0 s, and 2.0 + SLOSH_CD s intervals; verifies `SLOSH_L` and cooldown).
- Step 1: Steal lock (bot grabs, host steals, bot tries to grab back immediately — verifies lock prevents re-grab).
- Step 2: Fast release over own pool pours (verifies bucket empties into own pool without counting as a throw/splash).

## Port Risks

### Jolt Physics specifics

1. **Bucket inertia** (game.gd:351, 538): Set to `Vector3.ONE * mass * 0.35` — an isotropic scalar inertia. This is not the default for a cylinder; it's tuned so the player.gd carry torque (which assumes this value) doesn't cause wobbling. Unity's default cylinder inertia differs; you must match this or the held bucket will wobble.
2. **Mass changes at runtime** (game.gd:535-538): Bucket mass changes every tick as water is added/removed. In Unity, changing `Rigidbody.mass` mid-simulation can cause energy spikes. Consider interpolating mass changes or using a fixed timestep.
3. **Velocity delta spill** (game.gd:467, 556): `dv = (v - _pv[e]).length()` — compares current velocity to last tick's. This is a per-tick delta, not a continuous integral. Unity would need an equivalent per-frame velocity comparison.
4. **Bucket knockback on splash** (game.gd:688-691): `apply_central_impulse((away * 4.0 + Vector3.UP * 2.0) * p.mass)` — impulse scales by target mass. Unity's `AddForce(..., ForceMode.Impulse)` with `force = impulse / mass` gives the same result.

### Godot-specific APIs

1. **`Build.*` helpers** (game.gd:164-193): All level geometry is built through the `Build` singleton (`res://scripts/build.gd`). Functions like `Build.box()`, `Build.cyl()`, `Build.fence_wall()`, `Build.banner()`, `Build.board()`, `Build.surround()` create StaticBody3D + MeshInstance3D pairs with surface textures. These need to be reimplemented or ported.
2. **`Build.water_mat()`** (game.gd:790): Returns a material with a cartoon water shader (build.gd:204). The shader is a custom GLSL shader for animated translucent blue water.
3. **`Build.add_parts()`** (game.gd:348-350): Spawns bucket props from a part list dictionary. Creates a RigidBody3D with collision shapes and meshes from `{"shape": "cyl", "radius": ..., "height": ...}` dictionaries.
4. **`game.spawn("prop", ...)`** (game.gd:348): The mode uses `game.spawn()` (game.gd) to create bucket props. This is a generic entity factory. In Unity, you'd need a similar prefab instantiation system.
5. **`game.despawn()`** (game.gd:287): Destroys entities. The mode calls this for bucket cleanup.
6. **Godot `@rpc`** (game.gd:745): The single RPC uses Godot 4's `@rpc` decorator with `"authority", "call_remote", "unreliable_ordered"`. Unity would use Mirror/Netcode or a custom RPC system.
7. **`game.sfx()` / `game.fx()`** (game.gd:570, 640): These call into the audio and VFX systems. Audio loads OGG files from `res://audio/<event>/` at runtime (audio.gd:229). VFX spawns from `Fx.spawn()` (fx.gd).
8. **`game.inputs[pid]`** (game.gd:379): The mode feeds input directly into `game.inputs` dictionary for bots and labs. This is a custom input injection system.
9. **`player.gd` carry torque** (player.gd:391): The mode relies on player.gd's carry physics (torque applied to keep the bucket hanging level). The bucket's inertia must match what player.gd expects (game.gd:538 comment).

### Engine-specific behaviour

1. **Godot 4.7.2 fixed timestep**: The game uses `server_tick(dt)` called at the physics tick rate. `dt` is typically 0.05 s (20 Hz). All rates (FILL_RATE, POUR_RATE, WALK_SPILL) are calibrated for this. Unity's default fixed timestep is also 0.02 s (50 Hz) — you'd need to adjust all rate constants proportionally or match Godot's 20 Hz.
2. **`_flat()` helper** (game.gd:158): A custom 2D distance function (`Vector2(a.x - b.x, a.z - b.z).length()`) used everywhere for horizontal distance. Not a standard library call.
3. **`B_NAME := "BUCKET"`** (game.gd:86): Bucket props are identified by name string `"BUCKET"`. The mode scans `game.players_by_peer[].grab_target` and checks `lvl.has(g.eid)` to determine holding. This name-based identification is fragile — the prop must keep its name.
4. **`handle` offset** (game.gd:87): `HANDLE := Vector3(0, 0.08, 0)` — the grab point in local bucket space. This determines how the bucket hangs when carried (low enough for taps to reach).
5. **`tap` angles** (game.gd:146-148): Taps are at 45° + 90° * k around the post. This is a hardcoded layout, not configurable.
6. **`pool_c()`** (game.gd:141): Pool positions at `side(t) * POOL_X` = ±9.0 on X axis. Fixed layout.
7. **`spawn_point()` / `round_spawn()`** (game.gd:317-329): Players spawn in rows of 4 between their pool and the spigot. The spawning is team-dependent and position-dependent on team roster size.
8. **`bench_spot()`** (game.gd:308): Mid-round joiners are benched at `Vector3(0, 1, -HZ - 1.5)` — behind the back fence.

### Networking considerations

1. **Single RPC only** (game.gd:745): The entire game state sync relies on one `unreliable_ordered` RPC with bucket levels and pool levels. No position/rotation sync for buckets beyond the standard player/prop sync. The client interpolates bucket water levels from this single data stream.
2. **`_sync_t` interval** (game.gd:386-388): State broadcast every 0.1 s (10 Hz). If a bucket's water level changes rapidly (filling at 5 L/s), the client sees updates at most 10 times per second.
3. **`Net.dedicated`** checks: Several visual paths (water discs, VFX) skip on dedicated servers (game.gd:751, 738).

### Miscellaneous

1. **`BUCKET_LOG` environment variable** (game.gd:854): Enables debug logging to stdout. Not a toggleable in-game setting.
2. **`Net.short_rounds`** (game.gd:224): Global flag that clamps round time to 12 s. Mode-agnostic.
3. **`Net.lab`** (game.gd:226): Lab mode detection via a global string. Used to disable filler bots and extend round time.
4. **`TEAM_COLORS` and `TEAM_NAMES`** (mode.gd:68-69): Shared constants `["RED", "BLUE"]` and `[Color(0.95, 0.25, 0.2), Color(0.25, 0.5, 1.0)]`.
5. **`ROUND_T = 60.0`** (game.gd:47): Hardcoded 60-second round timer. Overrideable via `Net.short_rounds` or `Net.lab`.
6. **`MAX_PLAYERS = 16`** (game.gd:68): Hard cap on player count.
7. **`CAMERA` settings** (game.gd:131-133): `cam_dist = 9.5`, `cam_pitch = -34.0`. Fixed camera distance and angle for this mode.
8. **`shot_cam`** (game.gd:42): `"0,13,13.5,0,0,0.5"` — camera settings for screenshot runs.
