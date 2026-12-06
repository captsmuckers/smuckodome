> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# Patio Panic — Unity Port Notes

> **Mode ID:** `patio_panic` &nbsp;|&nbsp; **Format:** Free-for-all, best of 3 &nbsp;|&nbsp; **Players:** 2–16 &nbsp;|&nbsp; **Author:** Claude &nbsp;|&nbsp; **Effort:** S

## 1. Summary

A backyard pool with a wooden deck on top. The deck is made of coloured boards (4–6 colours). A colour is called ("BLUE!"); after a warning, every board that **isn't** that colour shakes, flashes, and drops into the water. Players standing on a dropped board fall in and are "out" for the round. Safe boards rise back up in new colours. Calls come faster each round, and later in the round the palette of safe boards shrinks (the "squeeze" mechanic). Last one dry wins the round; first to 2 round wins takes the match.

**Win condition:** Be the last player whose centre-of-mass stays above `OUT_Y` (−0.4) on a board of the called colour that hasn't dropped yet.

**Round length:** 60 s default; sudden-death round is 36 s (`SUDDEN_DEATH_TIME = 0.6 × round_time`).

**Music:** `Jaunty_Gumption.ogg` (Kevin MacLeod, CC BY 4.0) — tagged for `patio_panic` and `bumper` via `audio/music.txt:17`.

---

## 2. Files

| File | Role |
|------|------|
| `games/patio_panic/game.gd` | The entire game: META, level, rules, bots, labs (1099 lines). Extends `res://scripts/modes/round_mode.gd` (line 1). |
| `games/patio_panic/level.png` | Vote-menu thumbnail. |
| `games/patio_panic/game.gd.uid` | Godot resource UID. |

The game is a **single-file add-on** — all logic lives in one `game.gd`. No extra audio, model, or texture files.

---

## 3. State (server-side variables that matter)

### Board grid state
| Variable | Type | Description |
|----------|------|-------------|
| `grid` | `int` | Grid dimension (5–8), computed from player count via `_grid_for()` (line 218). |
| `tiles` | `Array` | Kinematic entity refs for each board (line 88). |
| `tcol` | `Array` | Colour index (0–5) per board (line 89). |
| `tstate` | `Array` | Board state: 0=up, 1=shaking, 2=falling, 3=down, 4=rising (line 90). |
| `tt` | `Array` | Time-in-state per board (line 91). |
| `call_col` | `int` | Currently called colour index (−1 when none) (line 93). |
| `cyc` | `String` | Call cycle phase: `"calm"`, `"warn"`, `"drop"`, `"rise"` (line 94). |
| `cyc_t` | `float` | Timer within the current cycle phase (line 95). |
| `calls` | `int` | Total calls in this round (line 96). |
| `_clock` | `float` | Round clock (seconds elapsed) (line 97). |

### Player elimination state
| Variable | Type | Description |
|----------|------|-------------|
| `out` | `{}` | `pid -> true` for players eliminated this round (line 98). |
| `_pending` | `{}` | `pid -> seconds` until a player is sent to the lounge after falling (line 99). |
| `_fell_now` | `Array` | PIDs of players who fell this tick (line 100). |
| `last_shove` | `{}` | `victim -> [shover_pid, clock]` for shove tracking (line 101). |
| `shoves_in` | `{}` | `pid -> count` of people each player shoved in the pool (match stat) (line 102). |
| `survived` | `{}` | `pid -> count` of calls survived (match stat) (line 103). |
| `first_in` | `{}` | `pid -> time` first fell in the pool (line 104). |
| `_bumps` | `{}` | `pid -> [direction, seconds]` active light-bump in progress (line 114). |

### Overtime / squeeze state
| Variable | Type | Description |
|----------|------|-------------|
| `_prev_call` | `int` | Previous call colour (prevents repeats) (line 115). |
| `_judge_t` | `float` | Countdown to position judgement after a drop (line 116). |
| `_squeeze_max` | `int` | Labs: most safe boards left after squeeze (line 118). |
| `_ot_board` | `int` | Overtime: index of the last safe board (line 122). |
| `_ot_rounds` | `int` | Overtime rounds played (line 119). |

### Constants (key tuning values)
| Constant | Value | Meaning |
|----------|-------|---------|
| `T` | 2.0 | Board size in metres (line 54). |
| `BOARD_H` | 0.25 | Board thickness (line 55). |
| `POOL_H` | 9.6 | Half-size of the pool (line 56). |
| `WATER_Y` | −1.3 | Water surface Y (line 57). |
| `FLOOR_Y` | −3.2 | Pool floor Y (line 58). |
| `DOWN_Y` | −3.8 | Dropped board Y (line 59). |
| `OUT_Y` | −0.4 | Player centre below this = in the water (line 60). |
| `DOWN_HOLD` | 1.8 | Seconds dropped boards stay down (line 61). |
| `RISE` | 1.1 | Seconds for boards to rise back (line 62). |
| `FALL_G` | 16.0 | Board fall acceleration (line 63). |
| `OUT_DELAY` | 1.0 | Splash delay before lounge teleport (line 64). |
| `JUDGE_T` | 0.5 | Seconds after drop for position judgement (line 77). |
| `SQUEEZE_AT` | 40.0 | Clock seconds when squeeze starts (line 78). |
| `SQUEEZE_SAFE` | 2 | Boards of called colour kept after squeeze (line 79). |
| `OT_WARN` | 1.2 | Overtime warn time (line 80). |
| `OT_CALM` | 0.6 | Overtime calm time (line 81). |
| `BUMP_V` | 5.5 | Light-bump initial speed (line 72). |
| `BUMP_T` | 0.7 | Light-bump duration in seconds (line 73). |
| `BUMP_UP` | 1.0 | Light-bump upward hop (line 74). |
| `EDGE_KEEP` | 0.5 | Minimum distance from deck edge during bump (line 75). |
| `COLS` | `Array` | 6 colours: RED, BLUE, GREEN, PURPLE, PINK, WHITE (line 66). |
| `SHAPES` | `Array` | 6 shapes per colour: circle, square, plus, diamond, ring, bars (line 83). |

---

## 4. Flow

### Setup (`_init()`, `setup_round()`)
1. `_init()` sets `round_time = 60.0`, `cam_dist = 13.0`, `cam_pitch = −42.0`, `spawn_center = Vector3(0, 1, 0)` (lines 126–131).
2. `setup_round(n)` (line 309): spawns filler bots for labs, despawns old tiles/flags, computes grid size from player count (line 327), assigns random colours from `colours_now(0)` palette (lines 329–337), spawns kinematic board entities via `game.spawn("kinematic", ...)` (line 337), sets initial state to calm with `cyc_t = 1.5` (line 341).

### `server_start()` (inherited from `round_mode.gd:298`)
Calls `_next_round()` which:
- Increments `round_n`
- Reshuffles teams for team games (not used here)
- Spawns players at `round_spawn()` positions (line 301: circular spawn pattern)
- Calls `setup_round(round_n)` (line 348)
- Sets phase to `"countdown"` for 3 seconds
- Announces the round banner

### `server_tick(dt)` (line 420)
1. Drives bot inputs (line 422).
2. Calls `super.server_tick(dt)` (line 440) which runs the round machine countdowns, phase transitions, etc.
3. Calls `_tiles_tick(dt)` (line 441) — updates board animations.
4. Calls `_bump_tick(dt)` (line 442) — updates active light-bumps.
5. Calls `_pending_tick(dt)` (line 443) — processes lounge teleports.

### `round_tick(dt)` (line 446)
1. Increments `_clock` (line 447).
2. Calls `_cycle_tick(dt)` (line 449) — the core call cycle: calm → warn → drop → rise → calm.
3. Calls `_judge_tick(dt)` (line 450) — position judgement after drops.
4. Calls `_out_tick()` (line 451) — checks if players fell below `OUT_Y` or outside pool bounds.
5. **Round end conditions** (lines 461–467): if `everyone().size() >= 2` and `alive_ids().size() <= 1`, the round ends with the last survivor(s). If all players fell, ends with empty winners.

### Call cycle (`_cycle_tick()`, line 470)
| Phase | What happens |
|-------|-------------|
| **calm** → warn | Pick a colour (`_pick_call()`, line 399). Set non-called boards to state 1 (shaking). Update corner flags. Announce the colour. Transition to warn. |
| **warn** → drop | After `warn_time(calls)` seconds, set all shaking boards to state 2 (falling). Play splash SFX staggered. Set `JUDGE_T` timer. |
| **drop** → rise | After `DOWN_HOLD + 0.5` seconds, set all down boards to state 4 (rising). |
| **rise** → calm | Increment `survived` for all alive players. Increment `calls`. Reset `call_col`. Clear flags. Transition to calm. |

### Squeeze mechanic (`_squeeze()`, line 530)
After `SQUEEZE_AT` (40 s) into the round, each call leaves only `SQUEEZE_SAFE` (2) boards of the called colour that are up. Extra boards of that colour are re-skinned to a different colour. In overtime, only 1 safe board remains.

### Overtime (lines 715–723)
Triggered when the 60 s clock runs out with 2+ players still alive:
- `overtime_begin()` returns `true` → game runs its own sudden-death phase.
- Calls come faster (`OT_WARN = 1.2 s` warn, `OT_CALM = 0.6 s` calm).
- Only 1 safe board per call.
- Last player standing wins. If they all fall together, `overtime_pick()` picks the one nearest the safe board / middle.

### `end_round(winners)` (line 726)
Records overtime state, calls `super.end_round()` which:
- Awards round wins
- Sets phase to `"post"` for 3 seconds
- After post: if no match winner, starts next round or sudden death

---

## 5. Networking

This mode uses the **standard SmuckoDome networking model** — no custom `@rpc` functions. All communication goes through the shared infrastructure in `game.gd`:

| RPC | Direction | Reliability | What it carries | Defined in |
|-----|-----------|-------------|-----------------|------------|
| `_c_spawn(id, kind, xf, data)` | Server → all | Reliable | Entity spawn: id, type, transform, part data | `game.gd:237` |
| `_c_despawn(id)` | Server → all | Reliable | Entity removal id | `game.gd:276` |
| `_c_snap(ids, f, fl)` | Server → clients | Unreliable ordered | Position/rotation snapshots for entities (30 Hz, chunked) | `game.gd:752` |
| `_c_announce(text, big)` | Server → all | Reliable | HUD announcements ("BLUE!", "SPLASH") | `game.gd:1097` |
| `_c_hud(h)` | Server → all | Unreliable ordered | HUD data (title, timer, lines) at 5 Hz | `game.gd:1148` |
| `_c_fx(kind, pos, size)` | Server → all | Unreliable | Visual/SFX events (splash) | `game.gd:1051` |
| `_c_sfx(event, pos, size, pitch, ui)` | Server → all | Unreliable | Sound events (creak) | `game.gd:1073` |
| `_c_load_mode(id)` | Server → all | Reliable | Mode load request | `game.gd:201` |
| `_c_feedback(word, snd)` | Server → client | Reliable | Player feedback text | `player.gd:757` |
| `_s_input_ex(m, r, aim, b, o, pc, d)` | Client → server | Unreliable ordered | Player input (move, buttons, camera, press counters) | `game.gd:668` |
| `_s_have_body()` | Client → server | Reliable | "I have my body" ack | `player.gd:266` |

**Kinematic board sync:** Board transforms are sent via `_c_snap` (line 752). The `kinematic.gd` entity uses `AnimatableBody3D` (line 1) and lerp-interpolates on clients (`_physics_process`, line 52). `net_flags` bit 0 tints boards yellow when flashing (line 61–65).

**Player sync:** Player puppet positions sent via `_c_snap` at 30 Hz. Clients interpolate between snapshots (`interp_guard`). Teleports (respawns) are handled via `_apply_jumps` / `_ramps`.

---

## 6. Physics and Entities

### Static level (built in `build_static()`, line 136)
| Element | Type | Details |
|---------|------|---------|
| Hard walls | `Build.wall_in()` | AABB (−60,−8,−60) to (60,0,60), 55 m tall (line 137). |
| Yard slabs | `Build.box()` | Four grass slabs around the pool hole (lines 141–144). |
| Stone coping | `Build.box()` | 4 stone slabs at pool edges (lines 146–148). |
| Pool basin | `Build.box()` | Tiled floor at `FLOOR_Y`, see-through water at `WATER_Y` (lines 152–156). |
| Deck posts | `Build.cyl()` | 9 wooden posts in the water (visual only) (lines 158–160). |
| Rim walls | `Build.collider()` | 4 invisible walls on pool rim, 8 m tall (lines 162–164). |
| Flagpoles | `Build.cyl()` | 4 white poles at corners (lines 166–168). |
| Lifeguard chair | `Build.box()` | White frame with red accents (lines 170–178). |
| Score board | `Build.board()` | "PATIO PANIC" and "NO RUNNING" signs (lines 179–180). |
| Lounge | `Build.box()` + `Build.model()` | Wooden platform with 4 `furniture/loungeChair` models (lines 182–185). |
| Lounge sign | `Build.board()` | "DRIP DRY" (line 183). |
| Scenery | `Build.model()` | Procedural houses, trees, bushes around the yard (lines 189–208, dedicated-skip). |

### Dynamic boards (spawned in `setup_round()`, line 337)
- **Type:** `kinematic` entity (`AnimatableBody3D`, line 1 of `kinematic.gd`).
- **Shape:** Box `T − 0.08` × `BOARD_H` × `T − 0.08` (line 253).
- **Shape overlay:** A flat shape (circle/square/plus/diamond/ring/bars) on top, colour-matched (line 254, `_shape_parts()` at line 260).
- **Collision:** BoxShape3D from the size (via `Build.add_parts`).
- **Physics:** `can_sleep = false`, `gravity_scale = 1.0` (default). Falls with `FALL_G = 16.0` acceleration during state 2.
- **Friction:** Default 0.8 (from `kinematic.gd:24`).

### Player entity
- **Type:** `player.gd` extends `RigidBody3D` (line 1).
- **Collision:** CapsuleShape3D (radius 0.38, height 1.7) (line 238–242).
- **Collision layer:** 3 (line 245: layer 1 for world + layer 2 for player barriers).
- **Mass:** 60.0 kg (line 232).
- **Out detection:** `pos.y < OUT_Y (−0.4)` or `abs(pos.x) > POOL_H + 0.6` or `abs(pos.z) > POOL_H + 0.6` (line 659).

### Shove / bump mechanic
- **Triggered by:** `on_slap(a, b)` (line 751) → `_light_bump(a, b)` (line 760).
- **Mechanics:** Applies impulse `-(dir * SLAP_V + UP * SLAP_UP) * mass` (line 766), then upward hop `UP * BUMP_UP * mass` (line 767). Clears knockdown (`b.knocked = 0.0`). Starts a `BUMP_T` (0.7 s) velocity glide (line 769, `_bump_tick` at line 772).
- **Edge guard:** During the glide, if the player is within `EDGE_KEEP` (0.5 m) of the deck edge and moving outward, the outward velocity component is zeroed (lines 785–789).
- **Stock slap override:** Takes back the stock slap's 6 m/s + 0.8 s knockdown and replaces it with this lighter bump (~1.2 m displacement, no knockdown).

### Judge mechanic (`_judge_tick()`, line 555)
After `DOWN_HOLD + 0.5 + JUDGE_T (0.5)` seconds from a drop, any player not standing over a board of the called colour that is in state 0 (up) is eliminated. Jumping doesn't save you — position is checked all at once.

---

## 7. Player Input

| Input | Button bit | Used by patio_panic |
|-------|-----------|---------------------|
| `{move}` (WASD / left stick) | — | Bot movement toward safe boards (line 866: move stick toward target). |
| `{sprint}` (Shift / LB) | 16 | Bots sprint when target > 3.0 m away (line 869). |
| `{slap}` (right click / RB) | 4 | Bots slap neighbours during warn/drop (line 881). The stock slap is overridden by `_light_bump()`. |
| `{jump}` (Space / A) | 1 | Lab `pp_judge` uses continuous jumping (line 429). |

**Bot input format:** `{"m": Vector2, "a": Vector3, "b": int}` (line 884). Move vector is camera-relative. Aim vector is used for shove direction.

---

## 8. Visuals / Audio

### Visual elements
| Element | How built | Notes |
|---------|-----------|-------|
| Boards | `game.spawn("kinematic", ...)` with `parts` array (line 337) | Each part has shape, size, color, offset. Colours from `COLS` array (line 66). Shapes from `SHAPES` (line 83). |
| Flag colour flash | `net_flags` bit 0 on kinematic entity (line 624–628) | `kinematic.gd:_tint()` lerps albedo to yellow (65% lerp) when flag bit is set (line 65). |
| Board shake | Sinusoidal jitter + tilt in `_tiles_tick()` state 1 (lines 580–585) | Increasing amplitude with state time. |
| Board flash (blink) | `_flag()` toggles `net_flags` (line 620–628) | Frequency increases with state progress: `fmod(tt[i] * (2.5 + 5.0 * k) + i * 0.37, 1.0) < 0.22` (line 585). |
| Corner flags | 4 kinematic entities spawned in `_set_flags()` (line 371) | Rectangle + shape overlay, face the pool. |
| HUD | Inherited from `round_mode.gd:588` | Shows round number, timer, scores. `round_lines()` returns `[]` (line 799) — no extra HUD lines. |
| Announcements | `game.announce(text, big)` (line 491, 676) | Big banner for colour calls, splash announcements. |
| Splash particles | `game.fx("splash", pos, 1.4)` (line 669) | 3D effect + sound. |

### Audio
| Event | Sound | Details |
|-------|-------|---------|
| Boards start shaking | `game.sfx("creak", pos, 1.6, randf_range(0.85, 1.15))` (line 495) | 3D sound at board position, random pitch. |
| Board drops | `game.fx("splash", pos, 1.6)` staggered (line 505) | Every 4th board gets a splash SFX during warn→drop. |
| Player falls | `game.fx("splash", pos, 1.4)` (line 669) | 3D splash effect. |
| Music | `Jaunty_Gumption.ogg` | Set via `Audio.music()` in `_c_load_mode` (game.gd:218), music.txt maps `patio_panic` to "party" set. |

### Player voice
| State | Voice effect |
|-------|-------------|
| In the water (`pos.y < OUT_Y` and inside pool bounds) | `"muffled"` (line 699–705) |
| Out of round (lounge) | `"ghost"` (inherited from `round_mode.gd:286`) |

---

## 9. Bots

### Bot brain (line 826, `bot_input()`)
Bots use a custom `bot_input()` function (not the default `bot_brain.gd` steering). They:

1. **Identify safe boards:** During the warn phase, bots find boards of the called colour that are in state 0 (up). They compute the nearest and second-nearest safe boards (lines 844–856).
2. **React with delay:** `react = (0.3 + 0.6 * hash) * lerpf(1.3, 0.6, skill)` — sharp bots react faster (line 837).
3. **Move to safe boards:** If already on a safe board, stay there. Otherwise, head for the nearest safe board. Sloppy bots sometimes pick the second-nearest (30% × (1 − skill) chance, line 861).
4. **Sprint:** If target > 3.0 m away, set sprint bit (line 868–869).
5. **Shove neighbours:** During warn/drop, 35% chance per bot per tick to slap a nearby player (within 1.3 m) (lines 872–882). Aims toward the shove direction.
6. **Idle movement:** Out-of-round bots idle with sinusoidal movement (line 831).

### Bot skills
- `BotBrain.skill(pid)` gives each bot a skill from 0.35 (sloppy) to 1.0 (sharp) (bot_brain.gd:24).
- Skill affects reaction time, aim accuracy, and probability of picking the second-nearest safe board.

### Bot names (line 84)
`["Noodle", "Floatie", "Cannonball", "Chlorine", "Lifeguard", "Belly Flop", "Sunscreen", "Goggles", "Splash", "Towel", "Deep End", "Inflatable", "Snorkel", "Dive", "Ripple"]`

---

## 10. Labs

| Lab ID | Description | Key checks |
|--------|-------------|------------|
| `pp_call` | Host on board A (called colour), bot on board B (different colour). Call is A's colour. | Wrong boards drop, host survives, bot gets out, dropped boards come back (line 904–954). |
| `pp_match` | 8 bots. Full best-of-3 match ends with a winner. | One winner, enough outs, no repeated calls, squeeze works, round lengths in range (line 1049). |
| `pp_shove` | Host bumps a standing bot: mid-deck trial and edge-outward trial. | Bump distance ~1–1.5 m, no knockdown, edge bump doesn't push over deck (line 986–1044). |
| `pp_judge` | Host hops on a non-called board; bot stands on called board. Tests JUDGE_T position check. | Host eliminated after JUDGE_T regardless of being airborne; bot stays in (line 957–983). |
| `pp_overtime` | 2 bots + host. 3 dry at buzzer → overtime. Tests one-safe-board calls until one winner. | Overtime runs, ends with one winner (line 430–435). |
| `pp_big` | 15 bots + host = 16 players (lobby cap). Tests grid scaling to 8×8. | Match ends, one winner (line 317–318). |

### Unstuck lab (`unstuck_patio`, bugs_lab.gd:338)
- **Not-allowed case:** When `cyc != "calm"` (boards are moving), unstuck is refused with "Not while the boards are moving!" (line 1098).
- **Pending case:** When a player is pending lounge teleport, refused with "Too late: you're going in the pool!" (line 1096).
- **Allowed spot:** If out/eliminated → lounge spots. If in-round and calm → nearest up board (lines 1078–1089).

---

## 11. Port Risks

### 11.1 Jolt-specific behaviour
- **Kinematic entities:** The game uses Godot 4's `AnimatableBody3D` for boards, not `RigidBody3D`. The server sets `global_transform` directly each tick, and clients lerp the transform. In Unity, you'd need a custom `NetworkTransform` that interpolates position + rotation from server snapshots. The `net_flags` tint (yellow flash) is a per-frame albedo lerp based on a bit flag — straightforward to port.
- **Board fall physics:** Boards fall at `FALL_G = 16.0` m/s² (double gravity) via manual position update: `y = base.y − 0.5 * FALL_G * tt²` (line 588). This is **not** using Jolt gravity — it's a hand-coded抛物线. Easy to port: just replicate the formula.
- **Self-righting player:** The player rigid body has `angular_damp = 1.0` and a self-righting torque `apply_torque(global_basis.y.cross(Vector3.UP) * 1400.0)` (player.gd:387). This creates the "wobbly" feel. In Unity/Jolt, this needs a custom angular spring or continuous torque application.
- **Upright lock:** `axis_lock_angular_x = true` and `axis_lock_angular_z = true` lock pitch/roll while standing (player.gd:912–913). Jolt doesn't have per-axis angular locks — you'd need a custom constraint or damping.

### 11.2 Godot-specific APIs
- **Build helper:** `Build.box()`, `Build.cyl()`, `Build.collider()`, `Build.board()`, `Build.model()` are all custom helpers (scripts/build.gd). They create `StaticBody3D` + `CollisionShape3D` + `MeshInstance3D` trees. The surface materials use Godot's `StandardMaterial3D` with triplanar UVs and toon lighting (`Build.toon()`, line 142). In Unity, you'd need to recreate the material graph (toon + rim + triplanar texture).
- **Ink outline shader:** `Build.OUTLINE_SHADER` (line 175) is an inline GLSL shader for the "toy diorama" look. It's a custom unlit back-face offset shader. Must be ported as a custom Shader (Unity URP/HDRP shader).
- **Water shader:** `Build.WATER_SHADER` (line 204) is a custom fragment shader with noise ripples and fresnel highlights. Must be ported.
- **Surface gradient:** `Build.grade()` (line 94) shifts all colours toward a warmer, softer palette. This is a per-colour transformation applied to every material.
- **`game.spawn("kinematic", ...)`**: The `game.spawn()` method (game.gd:227) creates entities by loading from `KINDS` dictionary, calling `setup()`, adding to `mode`, and broadcasting via `_c_spawn` RPC. The `kinematic.gd:setup()` calls `Build.add_parts()` to create collision + visual parts from a parts array. This is a custom entity factory — not a standard Godot node.

### 11.3 Multiplayer model
- **Server-authoritative:** The server simulates everything (physics, game logic). Clients show puppets interpolated from server snapshots.
- **Snapshot format:** 30 Hz, 7 floats per entity (origin x,y,z + quaternion x,y,z,w) + net_flags int, chunked to 32 entities per packet (game.gd:683).
- **Late joiner catch-up:** `spawn_log` stores every spawn; late joiners get replayed via `_c_spawn` RPCs (game.gd:318–320).
- **Input model:** `{"m": Vector2, "a": Vector3, "b": int, "pc": int, "gd": int, "td": int}` — move, aim, button bits, press counters, client-timed durations. Press counters prevent lost packets from hiding taps (scripts/press_track.gd).

### 11.4 Grid scaling
- Grid size (5×5 to 8×8) is computed from player count (line 218–225). The deck is always square, but the pool is fixed at `POOL_H = 9.6` half-size. For 16 players the 8×8 grid (16 m wide) fits exactly inside the pool (19.2 m). For smaller grids the deck is smaller. This is a **hard-coded relationship** — if Unity uses a different deck size, the pool-to-deck ratio changes.

### 11.5 Position-based elimination
- `OUT_Y = −0.4` is a **Y-coordinate threshold** for elimination, not a physics event. This is simple to port: just check `player.position.y < OUT_Y` each tick.
- The pool rim wall (lines 162–164) is a simple 4-sided invisible collider. In Unity, this is a BoxCollider or 4 EdgeColliders.

### 11.6 Bot AI specifics
- Bots are **not** using the shared `bot_brain.gd` steering. They have a custom `bot_input()` with game-specific logic (lines 826–884). This is good for portability (no engine-specific dependencies) but means the AI logic is deeply coupled to the game state arrays (`tiles`, `tcol`, `tstate`, `call_col`).

### 11.7 Shape overlay rendering
- Each board has a flat shape (circle, square, plus, diamond, ring, bars) rendered as additional geometry parts on top (line 254, `_shape_parts()` at line 260). These are `BoxMesh`/`CylinderMesh` primitives with the same colour as the board, darkened by 55%. The ring shape uses two concentric cylinders (outer dark, inner board-colour). In Unity, these would be simple mesh overlays or shader-based decals.

### 11.8 No Godot-specific dependencies
- The game does **not** use Godot's built-in animation, tween, or state machine systems. All timing is manual (`cyc_t -= dt` comparisons).
- No GDNative, no custom shaders beyond the inline `OUTLINE_SHADER` and `WATER_SHADER` (which are portable GLSL).
- No Godot-specific node types beyond `Node3D`, `StaticBody3D`, `CollisionShape3D`, `MeshInstance3D`, `AnimatableBody3D`, `Label3D`, `Camera3D`, `AudioStreamPlayer3D`, `AudioStreamPlayer`.

---

## 12. Port Checklist

- [ ] Reproduce the board grid system (5×5 to 8×8, player-count-scaled).
- [ ] Implement the call cycle (calm → warn → drop → rise) with timing that shrinks per call.
- [ ] Implement the squeeze mechanic (reduce safe boards after 40 s, then 1 per call in overtime).
- [ ] Implement the position-based judgement (JUDGE_T seconds after drop).
- [ ] Implement the light-bump shove (override stock slap).
- [ ] Port the colour palette (6 colours) and shape system (6 shapes).
- [ ] Port the visual style: toon shader, ink outline, water shader, surface gradient.
- [ ] Port the bot AI (custom `bot_input()`, not generic steering).
- [ ] Port the network snapshot format (7 floats + flags per entity, 30 Hz).
- [ ] Port the lobby music (`Jaunty_Gumption.ogg` → "party" music set).
- [ ] Handle the lounge teleport for eliminated players.
- [ ] Handle overtime (one safe board, quick calls, buzzer with 2+ survivors).
