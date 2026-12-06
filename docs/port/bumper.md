> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# Bumper (YOGA BALL SUMO) — Unity Port Notes

## Summary

**Yoga Ball Sumo** is a free-for-all last-player-standing mode. Every player rides a large exercise ball (a sphere vehicle) and tries to knock everyone else off a circular or square arena. The arena floor crumbles ring-by-ring as time passes, tilts toward the crowd of players, and eventually drops entirely in overtime. Knocked-out players move to the lawn around the arena and throw pies at survivors to help eliminate them.

The match is **best of 3 rounds**, each played on one of three rotating arenas (random order):
- **POOL COVER** — round arena, blue tones, sagging cover, 9° tilt, 0.3 bounce, 6.5 jump
- **TRAMPOLINE** — round arena, dark tones, bouncy safety net drops first, 5° tilt, 0.8 bounce, 9.5 jump
- **PATIO DECK** — square arena, wooden tones, stilts over a hillside, 6° tilt, 0.2 bounce, 6.5 jump

**Win condition:** Be the last ball still on the arena when all others have fallen below the floor plane. The match is best-of-3; win 2 rounds to win the match.

---

## Files

| File | Role |
|------|------|
| `games/bumper/game.gd` (1890 lines) | The entire game mode. Extends `res://scripts/modes/round_mode.gd`. Contains arena definitions, physics constants, ball handling, floor layout, procedural seed generation, pie system, sprinkler, junk, bots, and all 9 lab scenarios. |
| `games/bumper/level.png` | Static thumbnail / how-to-play card image for the lobby (not loaded by the game mode itself). |
| `games/bumper/level.png.import` | Godot texture import metadata (vram_texture=false, no mipmaps). |

The bumper game is unusually self-contained: all logic lives in one `game.gd`. It depends on the following shared infrastructure (not in `games/bumper/`):

| Dependency | Used for |
|------------|----------|
| `scripts/modes/round_mode.gd` | Base class: round machine (countdown, timer, overtime, match winner), `end_round()`, `server_tick()` orchestration, `timeout_winners()` |
| `scripts/modes/mode.gd` | Root mode base: `spawn()`, `despawn()`, `announce()`, `fx()`, `sfx()`, `bump()`, `count_pie_hit()`, `lab_report()`, `safe_spot()`, constants (`GRASS`, `WOOD`, `DARK_WOOD`, `WHITE`) |
| `scripts/entities/vehicle.gd` | `RigidBody3D` vehicle with the `"ball"` preset (mass=30, radius=0.8 sphere). The mode drives the ball manually via `vehicle_step()` override instead of using the built-in arcade handling. |
| `scripts/entities/prop.gd` | `RigidBody3D` for pies, junk items (beach balls, tires, grills, coolers, barrels). |
| `scripts/entities/kinematic.gd` | `AnimatableBody3D` for arena floor tiles (server-animated), the sprinkler arm, and trampoline net panels. |
| `scripts/procgen/seeded.gd` | Seeded RNG with deterministic streams (`Seeded.new(seed, salts)`), symmetry helpers (`rotate_n`, `mirror_x`, `ring`), layout hash for peer comparison. |
| `scripts/procgen/level_seed.gd` | Seed resolution: command-line args, env vars, replay keys. `LevelSeed.pick()` selects a seed; `LevelSeed.send()` distributes it to clients via RPC. |
| `scripts/registry.gd` | Discovers `games/bumper/` by scanning for `META` constant. |
| `scripts/build.gd` | `Build.box()`, `Build.cyl()`, `Build.model()`, `Build.label()`, `Build.surround()`, `Build.barrier()`, `Build.hint()` — all entity construction helpers. |
| `scripts/fx.gd` | Visual effects (`poof`, `splash`). |
| `scripts/audio.gd` | Sound playback (`veh_bump_ball` crash, `splash`, `poof`). |

---

## State (server-side variables)

### Match-level (persist across rounds)
| Variable | Type | Description |
|----------|------|-------------|
| `level_seed` | int | Procedural floor seed; 0 = classic floors. Picked via `LevelSeed.pick()` at `build_static()` time. |
| `stage_order` | Array | Shuffled `MAP_IDS` order for the 3 rounds. |
| `stages_played` | Array | Which map IDs were actually played (for results). |
| `knockoffs` | Dictionary | `pid -> count` of knock-offs per player. |
| `assists` | Dictionary | `pid -> count` of pie-assisted knock-offs. |
| `pie_ball_hits` | Dictionary | `pid -> count` of pies that hit a ball. |
| `self_falls` | Dictionary | `pid -> count` of solo self-falls. |
| `dashes` | Dictionary | `pid -> count` of dashes. |
| `_ot_rounds` | int | Overtime rounds played this match. |
| `_ended_in_ot` | bool | Whether this round ended in overtime. |
| `_ot_len` | float | Overtime duration in seconds. |

### Round-level (reset each `setup_round`)
| Variable | Type | Description |
|----------|------|-------------|
| `map_id` | String | Current arena: `"pool"`, `"tramp"`, or `"deck"`. |
| `M` | Dictionary | Current map config: name, center, y, shape, tilt, bounce, jump, colors. |
| `balls` | Dictionary | `ball_eid -> {pid, node, mass, jump_cd, dash_cd, dash_t, prev_b, yaw}` |
| `ball_of` | Dictionary | `pid -> ball_vehicle_node` |
| `_prev_v` | Dictionary | `ball_eid -> last_tick_velocity` (for ball-on-ball hit calculation). |
| `_pair_cd` | Dictionary | `"a:b"` -> clock until balls a and b can punch again (0.3s cooldown). |
| `last_hit` | Dictionary | `victim_pid -> [attacker_pid, clock, "ball"/"pie"]` |
| `out_order` | Array | Knockout order (for stats). |
| `tiles` | Array | Floor tiles: `{node, ring, state, t, xf, fall_xf}` |
| `_rings_left` | Array | Per-ring crumble order (tile indices). |
| `_ring_at` | Array | Per-ring start clock for crumbling. |
| `_ring_on` | int | Currently crumbling ring index (-1 = none). |
| `_next_tile` | float | Clock until next tile falls. |
| `_tile_every` | float | Seconds between tile falls in current ring. |
| `nets` | Array | Trampoline net panels: `{node, xf, state, t}` (pool/deck = empty). |
| `_net_at` | float | Clock when next net panel drops. |
| `arena_basis` | Basis | Arena rotation (tilt toward crowd). |
| `tilt_deg` / `max_tilt_seen` | float | Current / max tilt angle. |
| `sprinkler` | Node3D | Sprinkler arm kinematic entity (null if not active). |
| `_spr_h` / `_spr_ang` / `_spr_on` / `_spr_flip` / `_spr_dir` / `_spr_fx` | Various | Sprinkler arm state. |
| `junk` | Array | Active junk props on the arena. |
| `_junk_t` / `_pie_t` | float | Timers for junk and pie spawn intervals. |
| `_tables` | Array | 4 pie table world positions (circle around arena). |
| `_piles` | Array | Per-table pie entity IDs. |
| `_clock` | float | Round play time in seconds. |
| `_outer` | int | Outermost ring used (2 for <5 players, 3 for >=5). |
| `variant` | Dictionary | Procedural floor variant (holes, bumps, crumble order). |

---

## Flow

### Setup (on server)
1. **`build_static()`** (`game.gd:218`) — Called once when the mode loads. Spawns the static world: a 64x1x64 grass platform at each arena center, hard walls, spectator barriers, 4 pie tables per arena. Then delegates to `_build_pool()`, `_build_tramp()`, or `_build_deck()` for arena-specific decor.
2. **`server_start()`** (`game.gd:820`) — Picks the level seed via `LevelSeed.pick(game, "bumper")`. Shuffles the 3 arena order. Spawns lab bots (7 for arena-specific labs, 3 for stages, 2 for overtime, 15 for big). Calls `_begin_match()` then `_next_round()`.
3. **`setup_round(n)`** (`game.gd:904`) — Called each new round. Clears timers, builds the floor via `_build_floor()`, spawns the sprinkler arm, resets junk/pie state, drops old balls, gives every player a ball via `_give_ball()`.

### Round start
4. **`round_banner()`** (`game.gd:882`) — Returns `"ROUND n  ·  MAP_NAME"`.
5. **Countdown** (3 seconds, from `round_mode.gd:44`) — Players frozen (no move/jump/grab/slap).
6. **GO** — Phase switches to `"play"`.

### Per-tick (`server_tick`, `game.gd:952`)
7. `_bots_tick(dt)` — Drive lab bots.
8. `super.server_tick(dt)` — Round machine: countdown, timer, timeout, overtime.
9. `_clock += dt` — Round play time.
10. `_floor_tick(dt)` — Crumble tiles, drop trampoline nets, tilt the arena toward the crowd.
11. `_sprinkler_tick(dt)` — Sprinkler arm sweeps center area.
12. `_junk_tick(dt)` — Spawn rolling junk periodically.
13. `_contacts_tick()` — Manual ball-on-ball collision detection and punch resolution.
14. `_outs_tick()` — Check which balls have fallen off; eliminate them.
15. `_pies_tick(dt)` — Spawn pies at tables for eliminated players.
16. `_record_v()` — Save ball velocities for next tick's collision detection.

### Round end
17. **`round_tick(dt)`** (`game.gd:973`) — Called every tick during play. Checks: if 1 or fewer balls remain, call `end_round(alive)`. If all players are out, `end_round([])`.
18. **Knockout** (`_knocked_out`, `game.gd:1030`) — Drops the ball, plays splash/poof effect, records stats (knockoff/assist/self-fall), announces `"NAME: OFF · N LEFT"`, moves player to the lawn.
19. **Overtime** (`overtime_begin`, `game.gd:1065`) — If the clock runs out with 2+ tied on knock-offs, every ring starts crumbling within 2 seconds and the center disc drops 5 seconds after the buzzer. The floor drops entirely so someone must be left standing.
20. **`end_round(winners)`** — Called from `round_tick` or overtime. Records stats, transitions to post-phase.
21. **Match end** — After 3 rounds (or 2 wins), the match concludes. Results include arenas played, floor seed, and stat awards.

---

## Networking

### RPCs used by the bumper game itself

The bumper game does **not** define its own `@rpc` functions. It relies entirely on the shared infrastructure:

| RPC | Direction | Reliability | Carries | Defined in |
|-----|-----------|-------------|---------|------------|
| `_c_seed(s: int)` | Server -> all clients | Reliable | Procedural floor seed (int) | `level_seed.gd:108` |
| `_c_spawn(id, kind, xf, data)` | Server -> all clients | Reliable | Entity spawn: eid, kind, Transform3D, data dict | `game.gd:237-238` |
| `_c_despawn(id)` | Server -> all clients | Reliable | Entity eid to despawn | `game.gd:276-277` |
| `_c_fx(kind, pos, size)` | Server -> all clients | Unreliable | Effect type, position, size | `game.gd:1051-1052` |
| `_c_sfx(event, pos, size, pitch, ui)` | Server -> all clients | Unreliable | Sound event, position, size, pitch, ui flag | `game.gd:1073-1074` |
| `_c_announce(text, big)` | Server -> all clients | Reliable | Announcement text, bold flag | `game.gd:1097-1098` |
| `_c_snap(ids, f, fl)` | Server -> clients | Unreliable ordered | Entity positions/rotations in bulk (30 Hz) | `game.gd:752-753` |
| `_c_hud(h)` | Server -> all clients | Unreliable ordered | HUD dictionary (20 Hz) | `game.gd:1148-1149` |
| `_c_card(d)` | Server -> all clients | Reliable | Results card data | `game.gd:1142-1143` |
| `_c_results(text)` | Server -> all clients | Reliable | Results text | `game.gd:1125-1126` |
| `_c_board(text)` | Server -> all clients | Reliable | Scoreboard text | `game.gd:1109-1110` |
| `_s_input(m, r, a, b, o, pc, d)` | Client -> server | Unreliable ordered | Move vector, raw stick, aim, button bitmask, camera origin, press counters | `game.gd:668-669` |
| `_s_input` (legacy) | Client -> server | Unreliable ordered | Move, raw stick, aim, buttons (no camera origin or press counters) | `game.gd:661-662` |

### Ball state not sent via RPC
- Ball positions are included in `_c_snap` like all other synced entities.
- Ball-on-ball punch resolution is **server-authoritative**: the server calculates hits in `_contacts_tick()` and applies velocity changes directly on the server's copy of the ball. Clients see the result via the next snapshot.
- The `_pair_cd` cooldown (per ball pair) is server-side only; no handshake needed because the server's physics is authoritative.

### Floor variant synchronization
- The floor tiles are spawned as `kinematic` entities via `game.spawn()` (reliable RPC).
- The procedural variant (holes, bumps, crumble order) is computed server-side from the seed, and since the tiles are spawned as entities, clients receive the exact same geometry. No separate "layout hash" handshake is needed.

---

## Physics and Entities

### Ball vehicle (`"ball"` preset, `vehicle.gd:108-116`)
- **Type:** `RigidBody3D` (server), `KinematicBody` puppet (client)
- **Shape:** Sphere with radius 0.8m (physics + visual)
- **Mass:** 30 kg (multiplied by `BRACE_MASS = 2.6` when braced)
- **Physics material:** friction=0.9, bounce=0.35, linear_damp=0.12 (1.4 when braced+grounded)
- **Angular damp:** overridden to 0.3 (default is 1.5, which "fights the roll")
- **Driving:** Custom `vehicle_step()` (`game.gd:676`) applies central forces directly (not Godot's built-in arcade handling).
  - Acceleration: 16.0 N/kg on ground, 0.35x in air
  - Top speed: 8.0 m/s, max: 16.0 m/s
  - Dash: adds 7.5 m/s forward + 0.8 m/s upward (grounded only), 1.6s cooldown, 0.45s visual
  - Jump: adds `M.jump` m/s upward (6.5 for pool, 9.5 for tramp, 6.5 for deck), 0.55s cooldown
  - Brace: 2.6x mass, 1.4 linear_damp, slow acceleration, dash hits bounce off braced ball (0.35x force)

### Ball-on-ball collision (`_contacts_tick`, `game.gd:744`)
- **Not** handled via Godot's `body_entered`/`area_entered`. Instead, the server manually checks all ball pairs every tick.
- Distance check: `dist < BALL_R * 2.0 + 0.15` (1.75m).
- Closing speed threshold: `rel > 1.2 m/s` before a punch registers.
- Punch formula: victim gets `rel * PUNCH` m/s (PUNCH=0.55 multiplier), attacker gets `rel * RECOIL` m/s recoil.
- Dash hit multiplier: `DASH_HIT = 1.5x` for attacker, `0.5x` for victim.
- Braced victim: `BRACED = 0.35x` incoming force, plus a `soak_t` cap that limits post-hit speed for 0.15s.
- Head-on detection: if both balls have significant closing velocity toward each other, multipliers change (0.7x both ways).
- Cooldown: `_pair_cd` prevents repeated punches between the same pair for 0.3s.

### Arena floor tiles (`kinematic` entity, `kinematic.gd`)
- **Type:** `AnimatableBody3D` (server), puppet lerp (client)
- **Shape:** Varies by arena:
  - Round arenas: center disc (cylinder, radius 3.0) + concentric ring sectors (14/18/22 tiles for rings 1-3)
  - Square arena: center disc + rectangular deck boards in a grid
- **Height:** 0.5m thick, positioned at y = -0.25 in arena local space
- **Physics material:** friction=0.9, bounce = `M.bounce` (map-specific)
- **States:** `solid` -> `warn` (tinted, vibrating for 1.8s) -> `fall` (falls with gravity, 14m drop) -> `gone` (despawned)
- **Tilt:** The entire arena basis rotates toward the center of mass of all alive balls. Max tilt: `lerp(2.5, M.tilt, clock/55)`.
- **Crumble:** Rings crumble outward-to-inward. Ring 3 starts at 13s, ring 2 at 36s, ring 1 at 58s. Faster when few players remain.

### Trampoline net panels (`kinematic` entity)
- **Only** on the TRAMPOLINE arena.
- 20 panels (16 for 2-ring arenas), each 0.4m wide, 2.2m tall.
- Drop panel-by-panel at 0.7s intervals, starting 7.0s into the round.
- Physics material: friction=0.3, bounce=0.6.
- Fall animation: `y += t * t * 4.0` (quadratic drop).

### Sprinkler arm (`kinematic` entity)
- **Only** active after 32s of round play.
- Horizontal arm (5m reach) with two sphere nozzles at the ends.
- Sweeps back and forth; reverses direction every 9-14 seconds.
- Speed increases over time: `lerp(1.1, 2.2, clock/40)`.
- Water splash effect (`"splash"`) emitted at the nozzle tip.
- Announced: `"SPRINKLER!"` and `"REVERSE!"`.

### Junk props (`prop` entity, `prop.gd`)
- Spawned from arena edges at 5.5-9s intervals (after 17s into round).
- Types by arena:
  - Pool: beachball (7kg, 0.75m radius, bounce=0.7), tire (22kg, cylinder)
  - Trampoline: ball (6kg, 0.45m, bounce=0.8), tire
  - Deck: grill (45kg), cooler (30kg), tire, barrel (18kg)
- All have `nograb=true`, `life=10s`, `fragility=0.0`.
- Velocity: 7-9 m/s toward a random point on the arena.
- Despawned when they fall below the floor plane (y < M.y - 6.0).

### Pies (`prop` entity)
- **Definition:** `PIE` constant (`game.gd:91-94`): cylinder (r=0.28, h=0.1, mass=1.5) + smaller inner cylinder, `splat=true`, `bounce=0.0`.
- Spawned at 4 tables around the arena (R_MAX + 4.0 radius), 3 pies per table, replenished every 2 seconds.
- Splat on vehicle: applies `flat.normalized() * 4.5 + UP * 1.0` impulse.
- Pie hit tracking: `on_splat()` (`game.gd:1128`) calls `count_pie_hit()`. If the pie hit a ball, records `last_hit[victim] = [thrower, clock, "pie"]` and bumps `pie_ball_hits[thrower]`.
- A knock-off within 4s of a pie hit counts as an assist for the thrower.

### Static world elements
- **Grass platform:** 64x1x64 box at each arena center (`game.gd:224`).
- **Hard walls:** `wall_in()` from `mode.gd:208` — invisible walls preventing players from leaving the map.
- **Spectator barriers:** 24 vertical bars at R_MAX + 2.2 radius, 8m tall, ball-pass-through.
- **Decor:** Pool loungers, trampoline trees, patio deck stilts, house wall, barrels, rocks (all visual-only `Build` calls).

---

## Player Input

### Buttons (bitmask, `game.gd:614-628`)
| Bit | Action | In bumper |
|-----|--------|-----------|
| 1 | `jump` | Hop (adds upward velocity). Grounded only, cooldown 0.55s. |
| 2 | `grab` | Hold to brace (2.6x mass, harder to push, slower). |
| 4 | `slap` | Dash (adds 7.5 m/s forward + 0.8 m/s up). 1.6s cooldown. |
| 8 | `use` | Not used in bumper. |
| 16 | `sprint` | Not used in bumper. |
| 32 | `brake` | Not used in bumper. |
| 64 | `rotate` | Not used in bumper. |
| 128 | `reload` | Not used in bumper. |
| 256 | `crouch` | Not used in bumper. |

### Movement
- `m` (Vector2): Camera-relative move direction. Mapped to force applied in the ball's forward direction.
- `r` (Vector2): Raw stick input (not used for balls; used by cart-style vehicles).
- `a` (Vector3): Camera aim direction (not used in bumper).
- `o` (Vector3): Camera origin position (not used in bumper).

### HUD prompts
- **Drive prompt:** `"{jump} hop    {slap} dash    {grab} brace"` (`game.gd:1154`)
- **No extra HUD lines** during play (`round_lines` returns `[]` at `game.gd:1150`).
- **Announcements:** Arena name on round start, `"THE EDGE IS GOING!"`, `"NET DOWN!"`, `"SPRINKLER!"`, `"REVERSE!"`, `"INCOMING: JUNK"`, `"OFF"` on elimination, `"SURVIVOR HUNG ON!"`.

---

## Visuals and Audio

### Arena-specific visuals

**POOL COVER:**
- Above-ground pool wall (36 segments, 0.15m thick, 1.45m high) (`game.gd:253-257`)
- Water disc (radius 10.15m, 0.05m thick, semi-transparent blue) (`game.gd:258`)
- Pool ladder (2 vertical bars) (`game.gd:259-262`)
- 4 lounge chairs (`"furniture/loungeChair"`) around the pool (`game.gd:263-265`)

**TRAMPOLINE:**
- Padding ring (30 segments) (`game.gd:271-274`)
- 8 legs + 8 pole segments (`game.gd:275-279`)
- 3 oak trees (`"nature/tree_oak"`) (`game.gd:280-281`)

**PATIO DECK:**
- 16 stilts (4x4 grid) (`game.gd:287-289`)
- Hillside backdrop (`game.gd:290`)
- Glass window on house wall (`game.gd:291`)
- `"THE HOUSE"` label (`game.gd:292`)
- Barrel, rock, and tree decorations (`game.gd:293-295`)

### Floor tiles
- Round arenas: center disc (colored per-map) + ring sectors (alternating 2-color pattern, offset by ring index).
- Square arena: center disc + deck boards with wood grain lines (DARK_WOOD strips every 0.5m).
- Warn state: yellow tint via `net_flags = 1` + `_tint()` on kinematic entity (`kinematic.gd:60-65`).
- Fall state: visual rotation during drop + `poof` effect (`fx.gd`).

### Sprinkler arm
- Yellow horizontal bar (5m long, 0.3m tall) with green cylinder base and two green spheres at the ends.
- Raised to y=0.25 when active, retracted to y=-0.7 when idle.

### Pie visual
- Two concentric cylinders: outer (tan, r=0.28) + inner (white, r=0.24, offset up 0.08m).

### Effects
- `"poof"` — ball hit, dash exhaust, tile fall, knockout splash (`fx.gd`)
- `"splash"` — pool knockout, sprinkler water, pie splat (`fx.gd`)

### Audio
- **Ball crash:** `"veh_bump_ball"` (`vehicle.gd:173`) — triggered by sudden velocity loss > 2 m/s.
- **Pie splat:** `"splat"` (`prop.gd:272`) — triggered on vehicle contact.
- **Announcement sounds:** via `game.announce()` which triggers HUD text + optional audio cue.

---

## Bots

### Bot input generation (`bot_input`, `game.gd:1177`)
Bots target the nearest alive ball and try to push it outward (toward the arena edge):
1. **Movement:** Aim toward nearest ball + a vector pointing outward from center (to push them off). Add wander offset (`sin(t * 0.7 + pid)`).
2. **Danger avoidance:** If near the edge (`danger = (2.2 - inside) / 2.2`), blend toward center.
3. **Dash:** When within 3.4m of target and not in danger (12% chance per tick).
4. **Brace:** At the edge (danger > 0.6, 20% chance per tick).
5. **Hop:** To avoid the sprinkler (when within SPR_R + 0.6m and the sprinkler is sweeping ahead).
6. **Periodic hop:** Every 6 seconds (guaranteed).

### Spectator bot (`_bot_spectator`, `game.gd:1229`)
For knocked-out players on the lawn:
- Walk to nearest pie table if not holding a pie.
- Aim and throw pies at alive balls (random target selection, periodic dash to throw).

### Lab bot counts
| Lab | Bot count |
|-----|-----------|
| `bumper_pool` / `_tramp` / `_deck` | 7 bots (8 total) |
| `bumper_stages` | 3 bots |
| `bumper_overtime` | 2 bots |
| `bumper_big` | 15 bots (16 total) |
| `bumper_knock` / `_pies` | 1 bot (host + dummy) |

---

## Lab Scenarios

All labs are defined in `game.gd` and run via `--lab=bumper_*` command-line flags. They spawn 1-16 bots and verify specific behaviors:

| Lab | Purpose | Key checks |
|-----|---------|------------|
| `bumper_knock` | Knock physics | Host rolls into a still ball: plain roll, dash, dash into braced ball, head-on dash. Measures displacement of hit ball over 0.5s. |
| `bumper_pies` | Pie knock mechanics | Thrown pie hits a ball: measures ball speed increase, verifies assist credit. |
| `bumper_stages` | Match flow | Plays all 3 arenas in random order; verifies banners name the correct arena, no arena played twice, match completes. |
| `bumper_pool` / `_tramp` / `_deck` | Arena-specific full match | 8 bots play a best-of-3 on a single arena. Checks: single winner, knockoffs > 0, pies clean up between rounds. |
| `bumper_overtime` | Overtime floor drop | 3 balls sit still; clock runs out; verifies the floor drops and a single winner emerges. |
| `bumper_big` | Scale test | 16 bots (max player count). Same checks as arena labs. |
| `bumper_procgen` | Procedural floor validation | 200 seeds x 3 arenas x multiple seat counts x 2 rounds each. Validates: determinism, validator passes, seat clearance, solid floor share, crumble order completeness. |

### Lab-specific behaviors
- `bumper_knock` / `_pies`: disables floor crumbling (`_ring_at = [1e9, 1e9, 1e9, 1e9]`), disables sprinkler, sets `round_time = 999`.
- `bumper_stages`: sets `round_time = 20.0` per round.
- `bumper_overtime`: sets `round_time = 8.0` (forces buzzer with 3 balls on).
- `--bumper-map=pool|tramp|deck`: forces all 3 rounds to use a specific arena.
- `--bumper-bots=N`: overrides bot count (0 to 15).
- `--bumper-seed=N` / `--level-seed=N`: sets the procedural floor seed.
- `Net.short_rounds`: sets `round_time = min(75, 12) = 12s` (used by `bots_lab.gd`).

---

## Port Risks

### 1. Ball physics driving (`vehicle_step`, `game.gd:676`)
The ball is driven entirely by manual force application (`apply_central_force`), not by Godot's built-in vehicle handling. The force calculations use:
- Mass-dependent scaling: `force = dir * mv.length() * k * room * v.mass`
- Acceleration multiplier: `ACCEL * (1.0 if ground else AIR) * (0.3 if brace else 1.0)`
- Speed room factor: `clampf((TOP - along) / (TOP * 0.35), 0.0, 1.6)`
- Sideways grip: `-side * (1.2 if ground else 0.3) * v.mass`

In Unity, you'll need to replicate these exact force magnitudes using `Rigidbody.AddForce()` with `ForceMode.Force` (mass-included). The mass-scaling is critical — Godot's `apply_central_force` already divides by mass internally, but the bumper code multiplies by mass again, effectively making it a `ForceMode.Acceleration`-like behavior. **This is the most likely source of gameplay feel differences.**

### 2. Ball-on-ball collision (`_contacts_tick`, `game.gd:744`)
Collision detection is **manual** (not signal-based). Every tick, all ball pairs are checked with a distance threshold of `BALL_R * 2.0 + 0.15 = 1.75m`. Closing speed is calculated from the **previous tick's** velocities (`_prev_v`), not the current physics state. This avoids the problem of detecting a collision in the same tick it was created.

In Unity, you'll need a manual overlap check (SphereOverlap or `Physics.OverlapSphereNonAlloc`) instead of relying on `OnCollisionEnter`. The velocity snapshot approach (`_prev_v`) must be replicated exactly — store velocities at the end of each tick and use them for the next tick's collision decisions.

### 3. Floor tile state machine (`_floor_tick`, `game.gd:496)
Tiles go through states: `solid` -> `warn` -> `fall` -> `gone`. The warn state has a visible vibration (`j = 0.05` alternating sign). The fall state uses a custom gravitational drop (`drop = 0.5 * 14.0 * t * t`) with a rotation that increases over time (`-tl.t * 0.8` radians). The tile is despawned at 14m drop.

This is not a physics-based fall — it's a scripted animation. In Unity, you'll need to replicate this manually (no `Rigidbody.AddForce` for falling tiles).

### 4. Arena tilt (`game.gd:479-494`)
The arena basis rotates toward the center of mass of all alive balls. The tilt angle is: `minf(cm.length() * 2.2 * max_now, max_now)` where `max_now = lerpf(2.5, M.tilt, clock/55)`. The rotation is slerped each tick. This uses Godot's `Basis` and `Quaternion` math — in Unity, use `Quaternion.Slerp` with an axis derived from `Vector3.Cross(Vector3.up, center_of_mass)`.

### 5. Seeded procedural generation (`_variant`, `game.gd:1482`)
The floor variant system uses a custom `Seeded` RNG with deterministic streams keyed by `(seed, salts...)`. The `derive()` function uses a 31-bit hash (`mix`) that must be byte-identical on every platform. The `layout_hash()` uses MD5 of a canonical string representation.

**Port risk:** The `Seeded.mix()` hash (`seeded.gd:24-28`) uses 31-bit arithmetic with specific overflow behavior. In C#, ensure you use `uint` with natural overflow (no checked context). The `layout_hash()` MD5 must produce identical output. The `rotate_n()` function snaps floats to 1e-6 precision — replicate this exactly.

### 6. Client-side ball puppeting (`vehicle.gd:277-284`)
Ball puppets use `freeze_mode = KINEMATIC` with exponential lerp interpolation: `global_position = lerp(_tgt_pos, a)` where `a = 1.0 - exp(-20.0 * dt)`. This is a custom interpolation scheme, not Godot's built-in physics interpolation. In Unity, replicate with `Vector3.LerpUnscaled` using the same exponential factor.

### 7. Sprinkler water splash timing
The sprinkler emits splash effects (`"splash"`) at the nozzle tip every 0.35 seconds while active. The tip position is calculated as `_arena_xf() * (Basis(Vector3.UP, _spr_ang) * Vector3(SPR_R, 0.6, 0))`. The angle sweeps at a time-varying speed. This is purely visual — the sprinkler arm itself has no physics collision.

### 8. Pie physics and splat
Pies are spawned as `prop` entities with `splat=true` and `bounce=0.0`. The `prop.gd:_on_splat()` method checks `dv > 3.0` (velocity change threshold) and `was_held` state before splatting. The impulse applied to a vehicle hit by a pie is `flat.normalized() * 4.5 + UP * 1.0` (based on the pie's own velocity, or the vector from pie to vehicle if the pie is slow).

### 9. Timing constants (critical for gameplay feel)
| Constant | Value | Used for |
|----------|-------|----------|
| `round_time` | 75.0s | Default round duration |
| `DASH_CD` | 1.6s | Dash cooldown |
| `JUMP_CD` | 0.55s | Jump cooldown |
| `_pair_cd` | 0.3s | Ball-pair punch cooldown |
| `WARN` | 1.8s | Tile warning duration before falling |
| `_tile_every` | 1-20s | Tile fall interval (ring-dependent) |
| `_net_at` | 7.0s | Trampoline net start time |
| Sprinkler start | 32.0s | Sprinkler activation |
| Junk start | 17.0s | Junk rolling start |
| `OT_FLOOR` | 2.0s | Overtime ring drop window |
| `OT_DISC` | 5.0s | Overtime center disc drop delay |

### 10. Godot-specific APIs used
- `PhysicsShapeQueryParameters3D` for ground detection (`_on_ground`, `game.gd:656-672`)
- `PhysicsRayQueryParameters3D` for ground detection and safe spot finding
- `get_world_3d().direct_space_state.intersect_shape()` for ground probe
- `Basis` and `Quaternion` rotation math throughout
- `AnimatableBody3D` for kinematic floor tiles
- `net_flags` bitmask for client-side tinting (bit 0 = tint yellow)
- `RigidBody3D.freeze_mode = FREEZE_MODE_KINEMATIC` for puppets
- `physics_material_override` for tile bounce per-map

### 11. Matchmaking and seed distribution
The seed is picked server-side and distributed via `_c_seed` RPC (`level_seed.gd:108`). Late joiners receive the seed via `on_player_spawned` -> `LevelSeed.send()`. The seed is also embedded in `game.replay_level` for practice round replay. In Unity, you'll need an equivalent seed handshake protocol.

### 12. Player count affects arena size
`_outer` (number of rings) is set to 3 for >=5 players, 2 for fewer (`game.gd:909`). This changes the arena geometry significantly (fewer tiles, smaller radius). The `round_spawn` radius also scales with player count: `r = clampf(2.5 + n * 0.55, 4.0, RINGS[_outer] - 1.6)`.
