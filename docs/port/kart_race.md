> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Kart Race (Cul-de-sac Cup) — Unity Port Notes

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Names and line numbers were checked
> against the code; verify before relying on a detail.

## Summary

**Cul-de-sac Cup** is a free-for-all arcade kart race. 2-16 players (CPU "neighbour" karts fill the grid
when there are fewer than 4 humans) drive go-karts round a suburban neighbourhood track for 3 laps
(2/3/5 selectable). The mode is really a **cup system**: a cup is 4 races on 4 different tracks
(PICNIC / THUNDER / INFERNO), points are awarded per finishing place (15/12/10/9/8/7/6/5/4/3/2/1),
standings are shown between races, and the cup winner is the best-placed human on points
(`scripts/modes/kart_race.gd:39-49`, `:2525-2569`).

**Win condition (single race):** the best-placed *human* who finishes wins; if you are alone with the
CPUs, only 1st place overall counts (`scripts/modes/kart_race.gd:2584-2614`). A CPU crossing the line
first does **not** start the finish window or "win" (`:1185-1190`). The first *human* to finish starts
a 30 s window for everyone else (`FINISH_WINDOW`, `:22`, `:830-832`). If the match clock (330 s, scaled
by laps, `:109`, `:721-723`) runs out, the race ends and the furthest-along human wins ("overtime",
`:839-843`, `:2598-2599`).

Core driving features: drift with mini-turbo tiers (blue/orange/purple sparks, boost on release),
boost pads, slipstream/drafting, rocket starts (gas at the right moment on the countdown) and flooded
engines (gas too early), yard-sale item boxes with 12 items and position-based rubber-band item rolls,
grass slowdown, shortcuts, water = respawn at last checkpoint, soft kart-on-kart bumps (no physics
contact between karts), and a chase camera with FOV kick (`scripts/modes/kart_race.gd:2-11`,
`DESIGN.md:190-266`).

## Files

| File | Role |
|------|------|
| `scripts/modes/kart_race.gd` (3240 lines) | The whole mode: track pick, cups, grid, race loop, driving glue, prediction, items, bots, HUD, results, labs. Extends `res://scripts/modes/mode.gd`. |
| `scripts/modes/kart/kart_drive.gd` (340 lines) | The arcade handling model (pure static functions): raycast suspension, speed/steer/grip, hop+drift+mini-turbo, wall glance, upright alignment. Runs identically on the server and on a driver's own client (prediction). |
| `scripts/modes/kart/track.gd` (608 lines) | Track base class (RefCounted): waypoint loop, checkpoints, shortcuts, boost pads, grid slots, box rows + seeded row generation/validator, shared builders (flat road, start gate, YARD SALE signs, curb props, houses), geometry helpers. |
| `scripts/modes/kart/kit.gd` (436 lines) | Shared builders for the cup tracks: ground with water holes, bridges, scenery placement (trees/shrubs/lamps/shops/parked cars), crossers (moving hazards), night lights/neon, MultiMesh boxes. Extends `track.gd`. |
| `scripts/modes/kart/court.gd` (241 lines) | MAPLE COURT track (the classic): cul-de-sac ring, creek bridges, hedge ramp jump, Dad's minivan crosser, backyard trampoline shortcut. |
| `scripts/modes/kart/park.gd` (516 lines) | PINECONE PARK: heightmap hillside (HeightMapShape3D + SurfaceTool mesh), switchbacks, duck pond jump shortcut. |
| `scripts/modes/kart/alley.gd` (308 lines) | BACK ALLEY 500: tight alleys, garage-door crosser with `bot_hold()`, pool shortcut. |
| `scripts/modes/kart/beach.gd`, `jungle.gd`, `factory.gd`, `harbour.gd`, `snow.gd`, `neon.gd`, `haunted.gd`, `volcano.gd`, `space.gd` | The other 9 cup tracks (kit.gd-based), each with a crosser hazard and its own scenery/look. |
| `scripts/modes/kart/standings_ui.gd` (63 lines) | The cup standings board shown between races (CanvasLayer + GridContainer). |
| `scripts/modes/kart/feel_lab.gd` (333 lines) | `kart_feel` lab: scripted handling measurements (accel, turn radius, drift tiers, wall/curb/ramp/bump behaviour). |
| `scripts/modes/kart/net_lab.gd` (160 lines) | `kart_net` / `kart_net_client` labs: input-to-turn latency over a laggy network, prediction error. |
| `scripts/entities/vehicle.gd` | The `"kart"` vehicle preset (mass 60, seat offset) and the puppet/physics plumbing; `vehicle_step()` hook lets the mode drive the body. |
| `scripts/entities/prop.gd` | Item props (pie, gnome, cart, sprinkler, lemonade, decoy box, floatie ring, trash cans, crossers); `splat` hook -> `game.on_splat`. |
| `scripts/game.gd` | Entity spawn/despawn RPCs, 30 Hz snapshots (`_c_snap`), input RPCs (`_s_input_ex`), mode loading (`_c_load_mode`), `fx`/`sfx`/`announce` broadcasts. |
| `scripts/modes/mode.gd` | Base class: `time_left`, `kill_y`, camera profile, `reset_prop`, `wall_in_level`, `note`/awards, `lab_report`. |
| `scripts/procgen/seeded.gd`, `level_seed.gd` | Seeded RNG for box rows; box-seed pick/label (`LevelSeed.pick(game, "kart")`). |
| `scripts/bot_brain.gd` | Per-bot skill (0.35-1.0) used for CPU pace and shortcut knowledge. |
| `scripts/map_vote.gd` | Pre-game map vote cards: 3 cups + 12 single tracks (`:59-73`). |
| `scripts/intros.gd` | The how-to-play card (`:201-215`). |
| `scripts/controls.gd` | Input map (W/S/A/D, Space, Shift, LMB/RMB, E, pad buttons). |
| `scripts/ui/hud.gd` | Prompt-line token filling (`{drive}`, `{sprint}`, `{slap}`...). |
| `scripts/ui/level_clip.gd` | Next-track clip on the standings board (`show_level("kart", id)`). |
| `scripts/music.gd` | `"kart"` -> the `"racing"` music set (`:24`). |
| `ui/levels/kart*.png` | Level/vote card pictures (12 tracks + 3 cups + kart.png). |
| `audio/kart_*` | Sound events: kart_engine, kart_skid, kart_beep, kart_beepback, kart_boost, kart_charge, kart_final, kart_finish, kart_go, kart_hit, kart_horn, kart_item, kart_lap, kart_pop, kart_spin, kart_door. |
| `lab.sh` | Lab runner; `mode_of()` maps `kart|kart_*` -> mode `kart` (`:42`). |

## State (server-side variables)

### Static (persist across the cup's 4 mode reloads)
| Variable | Description |
|----------|-------------|
| `static var last_track` | Last track played (never the same twice in a row, `:63`, `:151-152`). |
| `static var cup` | The cup in progress: `{"id", "race" (0-based), "pts": {pid: points}, "names", "cpu", "places": {pid: [place per race]}, "play": {pid: seconds}}` (`:64-66`). Each race is its own load of the mode (a reload, like the practice round's). |
| `static var last_cup` | Last cup played (not repeated when picking randomly, `:67`, `:196-197`). |
| `static var last_box_seed` | Box-row seed kept when the same track reloads (practice "same level again", `:70`, `:161-164`). |

### Per-race (instance)
| Variable | Description |
|----------|-------------|
| `T` | The track object (`track.gd` subclass): waypoints `wp`, cumulative lengths `cum`, `lap_len`, checkpoints `cps`, `shortcuts`, `pads`, `box_rows`, `grid_cols`, `look` (sky/light), `fall_y`, `offroad`, `W` (road width) (`track.gd:18-46`). |
| `track_id`, `box_seed`, `laps` | Current track, box-row seed (0 = classic), laps (default 3) (`:75-77`). |
| `racers: Array` | One dict per racer, see `_new_racer` (`:736-765`): `pid, name, cpu, p, kart, laps, next_cp, last_cp, s, prog, fin, fin_t, lap_t0, best_lap, item, roll_t, drift, drift_dir, charge, drift_lvl, spin_t, jet_t, stuck_t, respawns, pies_hit, spun, drifts, items, surface, sc, rank, lane, skill, route, narrow, sc_take, shield_t, ring, slick_t, fined_t, shortcuts, lap_times, c (handling state), inp, kin_q/kin_seq/kin_t (prediction), gas_t, draft, pad_cd, bot_gas`. |
| `by_pid` | `pid -> racer` (`:79`). |
| `state` | `"intro" -> "grid" -> "race" -> "done"` (plus `"standings"` and `"next"` between cup races) (`:80`, `:896`, `:948`). |
| `race_t`, `_grid_t`, `_clock` | Race clock, grid countdown, mode clock (`:81-82`, `:97`). |
| `_first_fin_t`, `_any_fin`, `timed_out`, `winner_pid`, `_fin_order` | Finish bookkeeping (`:83-87`). |
| `boxes`, `traps`, `gnomes`, `pies`, `carts`, `slicks`, `decoys` | Live item entities: `[prop, ...]` arrays (`:88-94`). |
| `_cpu_n`, `_me_t` | CPU counter, per-player `_c_me` send timer (0.2 s) (`:95-96`, `:852-855`). |
| Client-only: `_me`, `_own`, `_pc`, `_seq`, `_hist`, `_ack`, `_pstat`, `_eng`, `_fx`, `_lines` | Own-kart prediction state and per-kart FX/audio players (`:99-102`, `:1573-1583`). |

## Flow

### Setup (server)
1. **`build_static()`** (`:155-168`) — server only. Resolves the level (`_resolve_level`, `:174-200`:
   a track id, `--track=`, `--cup=`, `"<cup>@<race>"`, or a random cup), picks the box seed via
   `LevelSeed.pick(game, "kart")`, then `_set_track(t, cols, box_seed)` (`:263-272`): creates the track
   object, `T.setup(self)` (computes cumulative lengths, auto boost pads), `T.apply_rows(box_seed)`
   (seeded box rows), `T.build()` (scenery, start gate, signs, pads), `_apply_look(T.look)` (sky/sun),
   `wall_in_level()` (invisible walls round the whole course). Then tells every peer (spectators too)
   via `_c_track`.
2. **`server_start()`** (`:718-733`) — reads the `laps` setting, scales `time_left` by laps/3, forces
   `laps = 1` for track labs and `kart_cup`, spawns the item boxes (`game.spawn("prop", ...)` with
   `model: "survival/box"`, `nocol`, `frozen`) if the ITEMS setting is on, and calls `T.server_props()`
   (trash cans, crossers, track hazards).
3. **Players** — `on_player_spawned(p)` (`:768-771`) sends `_c_track` to late joiners and calls
   `_new_racer(p, false)`. `_new_racer` (`:736-765`) spawns the kart vehicle at the grid slot,
   `KD.fit_body(v)` (replaces the collider with the smooth chassis box), adds a collision exception
   against every other kart (karts never collide in physics; bumps are manual, `:745-747`), seats the
   player, and builds the racer dict. `on_spectator_joined` (`:775-776`) sends the track too.

### Grid phase (`state == "grid"`, 3.5 s)
4. First `server_tick` flips `intro -> grid`, `_grid_t = 3.5`, `_add_cpus(_cpu_fill())` (CPU karts up
   to 4/8 by setting, `:779-787`, `:230-254`), `_cup_grid()` (races 2-4: grid in reverse standings
   order, `:972-981`).
5. Each tick: countdown beeps (`kart_beep` + announce 3/2/1, `:804-809`), `_hold_controls(r)` (kills
   the vehicle's built-in jump-boost/ram, `:996-1001`), `_grid_gas(r)` (records when each racer floors
   it, for rocket start / flood, `:1527-1548`). Karts are `locked` until GO.
6. **GO** (`:813-821`): `state = "race"`, unlock karts, `_start_boosts()` (`:1551-1562`: gas pressed
   with 0.15-1.15 s left = rocket start 1.1 s boost at 1.35x; pressed earlier than 2.2 s = flooded,
   `c.bog_t = 0.8`), announce "GO!" + `kart_go`.

### Race phase (`server_tick`, `:792-856`)
7. Per tick: `_clock += dt`; `_drop_gone()` (remove racers whose player left, `:984-992`);
   `_lab_tick(dt)`; `T.tick(dt)` (track hazards: crossers, van, doors); `_box_tick(dt)` (item boxes
   spin/bob, pickup check, 0.9 s "rummaging" roll then `_roll_item`, `:2011-2043`); then per racer
   `_racer_tick(r, dt)`; `_shot_tick` (screenshot autopilot); `_rank()` (sort by fin then progress,
   `:1214-1223`); `_items_tick(dt)` (pie homing, sprinkler/gnome/cart/lemonade/decoy effects,
   `:2205-2340`); `_bumps()` (soft kart-on-kart push-apart, `:1489-1523`).
8. **`_racer_tick`** (`:1004-1109`): re-seat if knocked out; surface check (road / shortcut / grass via
   `T.road_dist` / `T.shortcut_dist` / `T.no_grass`, `:1018-1032`); water/off-world check
   (`y < T.fall_y` -> `_respawn(r, true)`, `:1034-1036`); `_progress(r, pos)` (arc-length progress +
   checkpoint gates, `:1134-1161`); shield ring follow; speed model (rubber band: back of pack up to
   +6%, CPU pace `BASE_SPEED * r.skill * _cpu_band(r)`, HOA fine 0.7x, grass `T.offroad` 0.55x +
   accel 0.55, shortcut speed factor, lemonade `grip_k 0.08 / steer_k 0.35`, jetpack forced boost,
   `:1057-1091`); `T.on_kart(r, pos)` (trampolines etc.); `_pads` (boost pads, `:1447-1455`);
   `_draft` (slipstream, `:1459-1482`); drive (`_bot_drive` or `_human_drive`); stuck check
   (no progress for 5 s CPU / 7 s human -> respawn, `:1099-1109`).
9. **Finish** — `_lap_done(r)` (`:1164-1199`): lap times, chimes (`kart_lap`, `kart_final` fanfare,
   `kart_finish`), first human home starts `_first_fin_t` and announces "NAME WINS!" (or place);
   CPU first = "NAME CROSSES FIRST" only. `state -> "done"` when: the first human finished and
   30 s passed (`:830-832`), all humans finished (`:833-838`), or `time_left == 0` (`:839-843`,
   `timed_out = true`, announce "TIME").
10. **Cup end** — `_cup_race_over()` (`:868-902`): points by place, standings board (`_c_standings`,
    `STANDINGS_T = 10 s`), then `_next_race()` (`:947-954`) sets `game.replay_level = "<cup>@<race+1>"`
    and `game.request_mode("kart")` — a full mode reload; `prematch.switching = true` skips the second
    pre-match screen. After race 4 the match ends (`state` stays `"done"`, `:894-895`);
    `results_text()` -> `_cup_results_text()` (`:2525-2569`) posts final standings, the cup winner
    (`winner_pid`), podium notes, and the last race's awards.
11. **Single race end** — `is_over()` (`:858-861`) -> `game.finish_match()` -> `results_text()` ->
    `_race_results_text()` (`:2572-2646`): finishing order, winner (best-placed human who finished, or
    furthest along on timeout; alone-with-CPUs needs 1st), awards (fastest lap, drift royalty, menace,
    shortcut-taker, gnome magnet, scenic route), records (`records_stats()`, `:2500-2514`).

## Networking

### RPCs defined by the mode (`scripts/modes/kart_race.gd`)

| RPC | Direction | Reliability | Carries | Lines |
|-----|-----------|-------------|---------|-------|
| `_c_track(t, cols, bs)` | server -> all clients + spectators | reliable | track id, grid columns (2/4), box-row seed. Clients build the same track (`_set_track`). Sent on load, to late joiners (`:770`) and spectators (`:776`). | `:356-359` |
| `_c_snd(ev, pos, size, pitch)` | server -> all | unreliable | 3D one-shot sound event at a position. | `:381-383` |
| `_c_snd2(ev, vol)` | server -> all | unreliable | 2D UI sound (countdown beeps, lap chimes). | `:407-409` |
| `_c_sparks(pos, lvl, size, right)` | server -> all | unreliable | drift spark / boost flame burst (lvl -1 = flame, 0-3 = tier colour; `right` = one burst per rear wheel). | `:422-428` |
| `_c_standings(d)` | server -> all | reliable | cup standings board data (cup, race, track, next track, rows, final flag); opens `standings_ui.gd`. | `:958-965` |
| `_s_kin(seq, raw, b)` | client -> server | unreliable_ordered | numbered input for own-kart prediction: seq, stick vector (clamped to 1), button bitmask. Server queues it (max 8) and plays it back one per tick. | `:1668-1679` |
| `_c_ack(a)` | server -> client | unreliable_ordered | `PackedFloat32Array` of 21 floats (`ACK_LEN`, `:1582`): kin_done seq, position, rotation (quat), velocity, boost_t, boost_pow, spin_t, top, base_top, accel_k, grip_k, steer_k, locked, drafting. Sent per predicted input (`_send_ack`, `:1682-1690`). | `:1693-1698` |
| `_c_me(d)` | server -> each client | unreliable_ordered | own-kart status for the HUD prompt: pos, n, lap, laps, item, roll, fin, drift level, state, kart eid, jet/spin/shield/fined/slick flags. Sent every 0.2 s (`:852-855`). Also triggers `_predict_on(v)` on the client (switches the kart from puppet to local physics body, `:2455-2462`). | `:2452-2462` |
| `_s_lab_net(d)` | client -> server | reliable | lab only (`kart_net`): latency/prediction results from the headless client. | `:2726-2731` |

### Shared infrastructure RPCs the mode relies on
| RPC | Direction | Reliability | Carries | Defined in |
|-----|-----------|-------------|---------|------------|
| `_c_spawn(id, kind, xf, data)` | server -> all | reliable | entity spawn (kart vehicles, item props, CPU players) | `game.gd:251-254` |
| `_c_despawn(id)` | server -> all | reliable | entity despawn | `game.gd:285-287` |
| `_c_snap(ids, f, fl)` | server -> all | unreliable_ordered | 30 Hz snapshots: entity positions/rotations + `net_flags` (drift/boost/air/draft/grass bits) | `game.gd:781-800` |
| `_s_input_ex(m, r, aim, b, o, pc, d)` | client -> server | unreliable_ordered | move vector, raw stick, aim, button bitmask, camera origin, press counters. The mode reads `game.inputs[pid]` (`r`, `b`) for non-predicted karts (host, old clients) (`kart_race.gd:1313-1315`). | `game.gd:698-705` |
| `_c_fx(kind, pos, size)` | server -> all | unreliable | particle + sound effect ("poof", "splash", "splat", "steam", "fire") | `game.gd:1079-1083` |
| `_c_announce(text, big)` | server -> all | reliable | HUD announcement ("3", "2", "1", "GO!", "TIME", "NAME WINS!") | `game.gd:1125-1128` |
| `_c_load_mode(id)` | server -> all | reliable | mode reload (cup's next race) | `game.gd:213-233` |

### Prediction protocol (own kart)
The server owns every kart. A driver's client additionally drives its OWN kart locally with the same
handling code (`_predict_on`, `:1586-1599`: `puppet = false`, `freeze = false`, `collision_layer = 0`,
`collision_mask = 1` — world colliders only). Every client tick: store history (`_hist[seq]`), apply
any new ack (`_reconcile`), sample local input (`_local_kin`), send `_s_kin(seq, raw, b)`, run
`KD.step` locally, play own sounds, apply boost pads locally too (`:1624-1665`). The server replays
the queued inputs one per tick (`_human_drive`, `:1295-1322`: pops one per tick, skips ahead keeping
button presses if > 3 behind) and answers with `_send_ack` (`:1362-1363`). `_reconcile` (`:1706-1757`)
compares the server's post-input state with the client's history for that seq: error > 4 m = snap
(respawn); otherwise ease out position/velocity/yaw error (k = 0.25 or 0.6) and shift the whole
history by the correction. Boost pads are applied on both sides (client doesn't wait, `:1638-1643`).
Fallback: if no `_s_kin` arrived for 0.5 s (`_clock - r.kin_t >= 0.5`), the server uses
`game.inputs[pid]` (the normal `_s_input_ex` path) instead (`:1300-1315`, `:1362`).

### net_flags (snapshot bits, `_flags`, `:1379-1393`)
Bit 0 = has driver; bits 1-3 = drift (1 + tier); bit 4 (16) = drifting right; bit 5 (32) = boosting;
bit 6 (64) = airborne; bit 7 (128) = drafting; bit 8 (256) = on grass (top < base_top * 0.9).
Clients draw smoke/sparks/flames/dust/engine pitch/skid from these (`_kart_fx`, `:537-568`; `_process`,
`:454-519`).

## Physics and entities

### The kart body
- **Type:** `RigidBody3D` (`scripts/entities/vehicle.gd`), `"kart"` preset: mass 60, seat
  `(0, 0.55, 0.15)` (`vehicle.gd:24-33`). The mode replaces the collider entirely:
  `KD.fit_body(v)` (`kart_drive.gd:52-72`) removes all child CollisionShape3D and adds ONE
  `BoxShape3D` 1.1 x 0.3 x 1.8 at `(0, 0.08, 0)` (bottom 0.07 under the origin -> 35 cm clearance at
  RIDE_H so curbs slide underneath), frictionless (`PhysicsMaterial` friction 0, bounce 0),
  `gravity_scale = 1.7`, no linear/angular damp, `can_sleep = false`, `continuous_cd = true`.
- **Karts do not collide with each other:** `add_collision_exception_with` between every pair
  (`kart_race.gd:745-747`). Kart-on-kart contact is the manual `_bumps()` (`:1489-1523`): overlap
  < 1.75 m and |dy| < 1.2 -> push apart along the normal, impulse = closing speed * 0.68 +
  penetration * 5 (min 2.0 if closing > 0.8), split by "heaviness" (boosting/jetpack = 0.35 weight,
  so a boosting kart shoves others). Sound `impact_light` with a 0.4 s per-pair cooldown.
- **Suspension + upright (`kart_drive.gd:87-104`, `:306-315`):** four ray probes
  (`PROBES`, `:17`) at the chassis corners cast down (only `StaticBody3D` hits count, `:75-84`);
  grounded = >= 2 hits within reach (`RIDE_H + 0.35` grounded / `+0.12` airborne, `:133-134`).
  A critically damped spring (SPRING 300, DAMP 34, clamped -30..220) holds the body at RIDE_H 0.42
  over the ground (`:259-262`). The body's angular velocity is set outright every tick:
  `align + want_up * w` where `align = up.cross(want_up) * (16 grounded / 5 air)` lines the kart up
  with the ground under it (or the ground it will land on, probed 8 m down, `:307-311`) — **no flips,
  ever**. `want_up * w` is the yaw rate.
- **Speed model (`:229-264`):** forward speed `vf` pulled toward `top * thr` with
  `ACCEL 1.25 * top * (1 - vf/(1.25*top))` per second (90% of top in ~1.3 s); boost raises top to
  `base_top * boost_pow` and pulls at BOOST_ACCEL 45; brake 24 m/s^2; coast 4; reverse 6 m/s;
  over-top decay 7 m/s^2; grass decay 12. Lateral slide `vr` decays with GRIP 13 (grip on) or
  DRIFT_GRIP 4.2 (drifting), and KEEP 0.92 of the lost lateral speed carries into forward speed
  (turns don't scrub). Drift scrubs 1 m/s^2. Arcade gravity: `vel += UP * g * 1.7 * dt` (`:264`).
- **Steering (`:205-227`):** sets yaw rate directly. Grounded: `w = -steer * lerp(TURN_LOW 2.5,
  TURN_TOP 1.45, speed factor) * clamp(spd/3) * sign`; stick moves toward the input at STEER_RATE 9/s.
  Air: AIR_TURN 1.3. Spin-out: `w = 9.0` rad/s. Lemonade fishtail: `c.wob` added, decays exp(-5t).
- **Hop + drift (`:180-203`):** drift press while grounded = hop (vn = HOP_V 2.4, hop_t 0.3,
  hop_win 0.3). Drift starts if held within the hop window with |steer| > 0.3 and spd > DRIFT_MIN_V
  7.0. Charge builds at 0.6-1.25/s (steering into it) / 0.9 neutral; tiers at DRIFT_TIER
  [0.75, 1.6, 2.6] -> blue/orange/purple; release = boost DRIFT_BOOST [0, 0.55, 1.0, 1.6] s at
  BOOST_POW 1.3. Drift yaw: `w = -dir * lerp(0.55, 2.55, into) * clamp(spd/7)`.
- **Walls (`:267-304`, `_wall` `:319-340`):** a `PhysicsShapeQueryParameters3D` box sweep
  (1.2 x 0.3 x 1.9, offset by velocity * dt * 1.5) via `get_rest_info`, world statics only, up to 3
  retries skipping non-static hits; floor/ramp normals (|ny| > 0.55) ignored. Glancing hit
  (sin(angle) < WALL_GLANCE 0.92) slides along the wall keeping speed (minus 0.5 * into^2) + 0.4
  outward; near head-on bounces (tang * 0.6 + normal * speed * 0.35) and kills the drift. For 0.3 s
  after a hit the nose swings to run along the wall (`c.wall_t/wall_dir/wall_n`) and grip can't steer
  back in. Event `"wall"` -> `impact_light` sound (0.25 s cooldown).
- **Landing (`:155-164`):** on touch down, cancel the normal velocity component (land flat, no
  bounce, keep all ground speed); event `"land"` with impact strength.
- **Grounded query:** `kart_grounded(v)` (`kart_race.gd:1112-1114`) reads `r.c.gnd` (used by feel_lab).

### Track geometry (all built in code, `track.gd` / `kit.gd`)
- **Road:** waypoint loop `wp` (Vector2, finish line at wp[0] = origin, heading -Z), road width
  `W` (11 m default). Flat asphalt = a box slab per segment + a disc at each corner + centre dashes +
  edge lines (`build_flat_road`, `track.gd:289-308`). All colliders are static `Build.box/cyl`
  (StaticBody3D, layer 1).
- **Pinecone Park** is the exception: a `HeightMapShape3D` + `SurfaceTool` mesh built from a
  `PackedFloat32Array` heightmap with the road pressed flat into it (`park.gd:22`, `:224-253`).
- **Checkpoints** `cps` (waypoint indices; 0 = finish line). Progress = arc length between the last
  and next checkpoint (`_progress`, `:1134-1161`); a gate is passed within `W/2 + 6` m of the
  checkpoint and past its line (dot with `T.dir_at`).
- **Shortcuts** (`track.gd:29-32`): `{name, pts, w, from, to, speed, bot, respawn}` — a polyline the
  surface check recognises (`shortcut_dist`), with a speed factor and a bot take-chance; respawn
  index for falling off one.
- **Boost pads** (`track.gd:37-39`, `:61-88`): `[centre Vector2, direction Vector2]`; auto-placed on
  the 3 longest straights at 40% (`auto_pads`) or hand-listed. `on_pad()` = box test
  (PAD_LEN 3.4 x PAD_W 3.2, |y - ground - 0.42| < 1.2). Visual: dark plate + 3 orange chevrons
  (no collider). Effect: 1.0 s at PAD_POW 1.38 (`kart_race.gd:1285-1286`), 0.6 s cooldown per kart.
- **Water:** `is_water(p)` per track (creek rects, lagoon, pool, lava); below `fall_y` (-1.6) =
  splash + respawn at last checkpoint (`_respawn`, `:1226-1277`: last waypoint behind on the main
  road, or the shortcut's respawn point; lateral offset by rank; water spots nudged back 8 m).
- **Ground:** kit.gd `build_ground()` (`:48-72`): one box per grid cell outside the water holes,
  bed + surface in each hole. `ground_h(p)` = 0 for flat tracks; park.gd samples the heightmap.
- **Crossers** (kit.gd `:364-419`): frozen props (mass 900) that slide across the road and back on a
  wait/move cycle (smoothstep), with an optional sound (`kart_beepback`); they are bot obstacles
  (`obstacles()`) and keep-away segments for box rows. Court's van and alley's garage doors are
  hand-rolled versions (`court.gd:210-227`, `alley.gd:268-287`; alley's doors also feed `bot_hold()`).
- **Curb props:** knock-over trash cans by the curbs (`spawn_curb_props`, `track.gd:370-374`;
  cylinder r 0.35 h 0.95 mass 8, model `furniture/trashcan`); a box seed may flip them to the other
  curb (`curb_flip`).
- **Houses:** `track.gd house()` (`:379-406`): model + `ModelHull.solid` trimesh collider (kind
  "trimesh"), driveway, mailbox, maybe a tree (`ModelHull.trunk`). Deterministic per track (seeded
  RNG drawn up front so every peer builds the same colliders).
- **Start gate:** checkered line, `toycar/gate-finish` model (fallback: posts + bar), colliders at
  the posts, track-name hint, grid slot marks (`build_start`, `:324-339`).
- **Grid:** `grid_pos(i)` (`:265-272`): 2 staggered columns for up to 8 karts, 4 columns for 9-16
  (`grid_cols` set by `_grid_cols`, `kart_race.gd:225-227`: 4 if > 8 karts). `grid_slots()` = 8 or 16.
- **Walls:** `wall_in_level()` (`mode.gd:248-250`) — invisible walls round the bounding box of every
  world collider built so far (`level_box()`, `:255`), so nobody leaves the map.

### Item entities (all `game.spawn("prop", ...)`, server-authoritative)
| Item | Spawn | Behaviour |
|------|-------|-----------|
| pie | cylinder r 0.3 h 0.12, mass 1.5, `splat: true`, `gravity: 0.25`, life 3, thrown at speed + 22 m/s (`:2089-2096`) | homes slightly onto the nearest kart ahead (`_items_tick`, `:2206-2228`); splat -> `on_splat` -> spin 1.1 s (`:2387-2394`) |
| sprinkler | frozen prop, 25 s life (`:2097-2102`) | spins, sprays; drives over (1.7 m) = spin 1.2 s + despawn (`:2229-2251`); owner immune for the first second |
| gnome | 45 kg multi-part prop, life 30 (`:2103-2113`) | heavy roadblock; hit at speed > 4 = gnome flies, kart spins 1.0 s (`:2252-2267`) |
| coupon | instant (`:2114-2115`) | 1.6 s boost at COUPON_POW 1.45 |
| blower | instant (`:2116-2134`) | cone blast: karts within 18 m and 0.7 dot = spin 0.9 + impulse; loose props within 14 m pushed |
| jet | instant (`:2135-2137`) | `jet_t = 3.0`: forced boost at 1.45x, ignores grass, bowls karts within 2.3 m (`_jet_bowl`, `:2344-2350`) |
| cart | box prop mass 30, bounce 0.75, friction 0.05, `lock_tilt`, life 6 (`:2138-2150`) | rolls straight (velocity re-normalised each tick), bounces off walls, bowls through up to 3 karts (spin 1.0 + impulse), despawns below 3 m/s (`:2268-2295`) |
| lemonade | frozen puddle prop, 20 s, 3 uses (`:2151-2156`) | drive through (2.1 m) = `slick_t 1.4` (grip 0.08, steer 0.35) + fishtail `c.wob = +-4`; not a spin/hit (`:2296-2319`) |
| floatie | instant shield 12 s + ring prop (`:2157-2164`) | blocks one hit and pops (`_shield_pop`, `:2354-2365`) |
| horn | instant (`:2165-2185`) | spins everyone within 8 m (0.8 s + impulse) and despawns all traps/gnomes/slicks/decoys/pies/carts within 8 m |
| hoa | instant (`:2186-2197`) | everyone ahead (rank < mine, not finished): `fined_t = 3.0` (0.7x speed); shield pops it; not a hit |
| decoy | frozen box prop, 30 s (`:2198-2202`) | looks like a yard-sale box; drive over = spin 1.1 s + despawn (`:2320-2340`) |
| item box | `survival/box` model, nocol/frozen, at `T.box_spots()` (`:729-732`) | spin + bob; pickup within 1.9 m / 2.2 m -> 2.5 s respawn, 0.9 s roll, then `_roll_item` (rank-based table, `:2047-2065`) |

Spin-out (`_spin`, `:2369-2384`): ignored if already spinning or finished; floatie pops instead;
sets `spin_t`, halves velocity, kills boost/jet, `kart_spin` + `kart_hit` sounds, credits the attacker's
`pies_hit`.

## Player input

Buttons are sampled into a bitmask (`_local_kin`, `:1603-1621`; same bits as game.gd's `_s_input_ex`):
1 = jump (Space/A), 2 = grab (LMB/RT), 4 = slap (RMB/RB), 8 = use (E/X), 16 = sprint (Shift/LB),
32 = brake (LT), plus move vector from WASD/arrows/left stick.

| Input | Use in kart race |
|-------|------------------|
| move vector `raw` (W/S, stick up/down) | throttle/brake: `thr = -raw.y` (`_ctl_from`, `:1326-1338`). The circle-clamped move vector is stretched back to the square so gas + full lock both read 100% (`:1327-1331`); stick curve `sign * |x|^1.2` on steering (`:1332`). |
| move vector x (A/D, stick left/right) | steer: `sx = sign(x) * |x|^1.2`. |
| grab (bit 2, LMB/RT) | full gas (`thr = max(thr, 1)`, `:1334-1335`); also "rev" on the grid (`:477`). |
| brake (bit 32, LT) | full brake/reverse (`thr = min(thr, -1)`, `:1336-1337`). |
| jump (bit 1, Space/A) **or** sprint (bit 16, Shift/LB) | drift button: `DRIFT_BTN := 1 | 16` (`:1282`). Press = hop, hold = drift. |
| slap (bit 4, RMB/RB) **or** use (bit 8, E/X) | item button: `ITEM_BTN := 4 | 8` (`:1283`); press edge (`pressed & ITEM_BTN`) uses the item (`:1316-1319`). |
| mouse / right stick look | camera look-round (camera_rig), wins over the chase cam for a moment (`chase_cam`, `:689`). |

You cannot get out of a kart (`no_exit: true` in the vehicle data, `:739`; vehicle.gd eject is
suppressed). The built-in vehicle jump-boost and ram are disabled every tick (`_hold_controls`,
`:996-1001`: `boost_cd = action_cd = 99`).

Prompt line (`drive_prompt_for`, `:2465-2494`): "1st/8  LAP 2/3", item name with `{slap}`, "FINAL
LAP", "DRIFT: BLUE/ORANGE/PURPLE!", "WHOA" (spinning), "NO GRIP" (slick), "FINED", "FLOATIE ON",
"FINISHED". Tokens filled by `hud.gd fill_prompt` (`:299-311`).

## Visuals and audio

### Models
- **Kart:** `"car/gokart"` (CC0, "Kart" by scaranto, `models/CREDITS.txt`), drawn at its own
  proportions scaled to KART_LEN 1.95, yaw 90, body panels tinted with the racer's colour via
  material names `KART_TINT = ["Material.001", "Material.016"]` (`:24-30`, `:739`; vehicle.gd
  `model_len`/`tint` handling `:204-218`). Old toy karts (`car/kart-oodi/ooli/oopi`) only for
  `--kart-compare` screenshots (`:23`, `:740-741`).
- **Track scenery:** houses (`suburban/building-type-*`, Build.HOUSES), trees (Build.TREES), bushes
  (Build.BUSHES), fences, parked cars, shop buildings, neon signs, lamps (night tracks: OmniLight3D,
  max 48, kit.gd `:175-192`), emissive glow boxes (neon/lava, `:196-212`), MultiMesh paint lines
  (`:330-345`), cones, trash cans, item boxes (`survival/box`), start gate (`toycar/gate-finish`).
- **Per-track sky/light:** `T.look` dict (sky shader params, ambient, fog, exposure, sun energy/
  colour/rotation) applied to the shared WorldEnvironment/sun after build and restored on `_exit_tree`
  (`:275-336`). `night` flag lights lamps/neon.

### Effects (client-side, from net_flags and one-shot RPCs)
- Per-kart GPU particle emitters (`_make_fx`, `:571-602`): drift smoke (2, rear wheels), drift sparks
  (2, tier-coloured ramp via `Fx.ramp`), boost flame (1, "flame" texture), grass dust (1). Emission
  toggled from net_flags each frame (`_kart_fx`, `:537-568`).
- One-shot spark/boost bursts from the server (`sparks`/`_spark_burst`, `:414-448`): jetpack flames,
  horn poof, etc.
- Speed lines: a full-screen `ColorRect` with a canvas_item shader (`LINES_SHADER`, `:605-625`),
  amount 1.0 while boosting, 0.5 while drafting (`_speed_lines`, `:629-658`).
- `game.fx` kinds used: "poof", "splash", "splat", "steam", "fire" (`:2032`, `:2117-2118`, `:2137`,
  `:2241`, `:2392`...).

### Audio
- **Loops (client, per kart):** `kart_engine` (pitch follows speed: `0.72 + f * 1.0 + rev + boost
  rev + 0.18 if boosting`, volume -13 dB + 8 dB; `:504-509`) and `kart_skid` (volume from slip angle
  and speed, min 0.75 while drifting; pitch up with drift tier; `:510-516`). Both looped
  `AudioStreamPlayer3D` (unit_size 7, max_distance 60, bus "SFX", `_loop_player`, `:698-709`).
  Grid revving while holding gas (`:476-477`, `:506`).
- **One-shots (3D, via `snd`/`snd_x`/`snd` -> `_c_snd`):** `kart_boost`, `kart_charge` (per drift
  tier), `impact_light` (wall hits, landings, bumps), `kart_finish`, `kart_item`, `kart_spin`,
  `kart_hit`, `kart_pop` (floatie), `kart_horn`, `splash`, `fire`, `jump` (trampoline),
  `kart_beepback` (van/doors). `snd_x` skips the predicting driver (they already played it,
  `:1424-1430`).
- **One-shots (2D, via `snd_to`/`snd2` -> `_c_snd2`):** `kart_beep` (countdown), `kart_go`,
  `kart_lap`, `kart_final` (FINAL LAP fanfare, per-racer only).
- **Music:** the `"racing"` set (`music.gd:24`).

### Camera
`chase_cam(rig, v, dt)` (`:668-695`, called by camera_rig.gd `:169-170`): chases the interpolated
drawn position, blends between the nose direction and the velocity direction (0.4 weight), looks into
the turn (yaw rate * 0.14, clamped +-0.3), FOV = speed/13.5 * 5 + 12 while boosting (fast in, slow
out). Mode camera profile: `cam_dist 7, cam_pitch -14, cam_offset (0,6,9), cam_focus (0,0,8)`
(`:110-113`).

## Bots

CPU karts (`_add_cpus`, `:779-787`) are real player entities with fake pids (900+), CPU names
(`:31-32`), and `_ai(r) == true` (`:1773-1774`: `r.cpu or Net.is_bot(pid)` — so server bots sitting in
a human's seat also drive as CPUs). They run the SAME driving code as humans (`_bot_drive` produces
`r.inp` = {steer, thr, drift, drift_p}, fed to `KD.step` through `_racer_tick`).

- **Pace:** `_cpu_pace(pid)` (`:1789-1792`): top-speed share 0.89-0.965 from `BotBrain.skill(pid)`
  (0.35-1.0, `bot_brain.gd:24-31`) in live races; flat 0.9-0.97 in labs. Rubber band `_cpu_band`
  (`:1118-1131`): 0.9x when > 25 m ahead of every human, 1.08x when > 25 m behind.
- **Route:** `_reroll(r)` (`:1796-1828`) each lap decides which shortcuts to take (per-shortcut
  `bot` chance, scaled by skill: sharp drivers know the shortcuts) and builds a waypoint route with
  narrow flags. `_bot_drive` (`:1833-1948`): follows the route with a speed-scaled look-ahead point
  (5-13.5 m), lane offset, steers round obstacles (track `obstacles()` + gnomes), P-term steering
  damped by current yaw rate (`err * 2.6 - turning * 0.18`), lifts off when way off line
  (|err| > 1.1 at speed), hop-drifts corners that turn hard over the next 8-26 m (cashes the
  mini-turbo on the exit; sloppy drivers skip the hop), waits at `T.bot_hold()` spots (garage doors)
  braking to a stop, never reverses.
- **Items:** fires when holding one and (`bot_t` timer expired or `_bot_item_now`, `:1988-2006`:
  attack items at a kart actually in front within 22 m / 0.85 dot, traps when someone is within 14 m
  behind, horn within 6 m, floatie/HOA always). Timer 1.5-4 s scaled by skill.
- **Start:** ~half of them floor it at a random grid moment (`bot_gas`, `:761`); some nail the rocket
  start (`_grid_gas`, `:1529-1530`).
- **Finished karts** keep driving gently (`c.top = BASE_SPEED * 0.8`, `:1046-1056`).

## Labs

Run with `./lab.sh <scenario>` (headless, `--fixed-fps 60`, `--host --mode=kart --lab=<s>`,
`lab.sh:93-94`; `mode_of` maps `kart|kart_*` -> kart, `lab.sh:42`). The host's kart is put on CPU
autopilot (`lab_auto`, `:2741-2742`). Results print as `LAB ...` lines via `lab_report()`.

| Lab | What it tests |
|-----|---------------|
| `kart` | Full race, 8 karts (CPU fill 8, `:232-233`), host on autopilot; `_lab_finish` records finishers, times, best lap, host place/max speed (`:3091-3122`). |
| `kart_solo` | 1 human + 3 CPUs (CPU fill 4 default); finish window 60 s in labs (`:831`). |
| `kart_drift` | Drift charge and boost: scripted stick input, measures drift_level >= 2 and speed gain > 4 m/s after release (`_lab_drift`, `:2893-2915`). |
| `kart_court` / `kart_park` / `kart_alley` | One-lap race on one track, 6 karts, half of them take every shortcut (`lab_sc`, `:2743-2746`); `track_lab()` (`:259-260`); ok = everyone finishes, <= 4 unstucks; compares shortcut vs main-road lap times (`:3108-3117`). |
| `kart_track_<id>` | Same one-lap bot race for each of the other 9 tracks (`:147-148`). |
| `kart_jump` | The duck pond jump: host crosses with a boost, a CPU without; boosted must land on the far bank, plain must fall in (`_lab_jump`, `:2920-2969`). |
| `kart_items` | Every item on a parked target: 12 tests (ITEM_TESTS, `:2976-2978`), each checked via spin/shield_pops/hoa_fined/slips/max_v counters (`_lab_items`, `:2981-3081`). |
| `kart_grid16` | 16 karts, 4 columns: all slots on the road, none overlapping (> 2.2 m), all within 22 m of the line, nobody respawns in the first 6 s, >= 14 get away (`_lab_grid`, `:2790-2823`). |
| `kart_rules` | Review 3.8 rules: CPU first doesn't start the window; finished karts can't be spun; lemonade slip and HOA fine aren't hits/spins; lap/final/finish sounds; timeout = furthest human wins; lone human 2nd doesn't win; intro card numbers match (`_lab_rules`, `:2829-2889`). |
| `kart_feel` | Handling measurements on a test field: accel t90/t95, top speed, turn radii, turn response, drift tier times, boost gain/length, wall 30/60 speed kept, curb tilt/vy, ramp landing bounce/kept, bump tilt, flips (must be 0), rocket start; pass criteria in `feel_lab.gd:314-333`. |
| `kart_net` / `kart_net_client` | Input-to-turn latency over `--fake-lag=120,10,1`: host spawns a headless client, client holds gas 2.5 s then full right, times until its drawn kart visibly turns (0.5 deg = lat_ms, 5 deg = turn5_ms); measures prediction error and snaps. Pass: lat_ms < 100, no snaps, speed > 8 (`net_lab.gd:1-11`, `kart_race.gd:2726-2731`). |
| `kart_cup` | Full 4-race cup: 1 lap per race, standings between races (3 s), checks 4 races ran, points total = sum of CUP_POINTS * 4, every racer has 4 places, host played > 120 s, winner is host or nobody (`:2553-2568`). |
| `kart_procgen` | Seeded box rows: 200 seeds x 12 tracks x gen_rows twice (determinism via `Seeded.layout_hash`), validator `check_rows`, seed 0 = classic rows, fallbacks < 10%, pad arrows point forward (`check_pad_arrows`), no checkpoint inside a shortcut (`_lab_procgen`, `:3169-3240`). |
| `hitbox_fit_kart_court/park/alley` | Collider-fit audit (scripts/hitbox_audit.gd `:39`: budgets 110/110/10, 110/110/10, 150/80/10 m2 of invisible collider standing clear of anything visible). |
| `bots_kart` / `bots_off_kart` | BOTS ON/OFF box (scripts/bots_lab.gd; kart is in LONG_OK, no 15 s clock, `bots_lab.gd:14`). |
| `prematch_map_kart` | Pre-game map vote for kart (scripts/map_vote.gd). |
| `kart_settings` | Pre-match settings round-trip (mode_settings_lab). |
| `unstuck_kart` | Unstuck hooks (`:3128-3155`). |

Lab-only hooks in the mode: `lab_auto` (autopilot), `lab_sc` (shortcut decision), `lab_road` (force
road surface), `lab_mv` (move override), `lab_ctl`/`lab_hold` (control override), `lab_hold_h`
(freeze human input), `lab_gas` (grid gas time), `lab_road`/`lab_t` etc. (`:1296`, `:1800-1801`,
`:1890-1899`, `:1021`, `:1542-1543`).

## Port risks

### 1. The handling model is hand-rolled on top of a RigidBody3D (`kart_drive.gd`)
The kart is a physics body, but the code **overwrites `linear_velocity` and `angular_velocity`
outright every tick** (`kart_drive.gd:314-315`) and cancels gravity with a critically damped
suspension spring (`:259-262`). In Unity this means a `Rigidbody` with `isKinematic = false` whose
velocity you set every `FixedUpdate`, or better: drive it as a kinematic body and do the collision
response yourself. The exact numbers matter (ACCEL 1.25, GRIP 13, DRIFT_GRIP 4.2, KEEP 0.92,
TURN_LOW 2.5, TURN_TOP 1.45, SPRING 300, DAMP 34, GRAV_SCALE 1.7, HOP_V 2.4, BOOST_POW 1.3,
WALL_GLANCE 0.92 — `kart_drive.gd:16-40`). The feel labs (`kart_feel`) encode the targets: 90% of
top in 0.9-2.0 s, turn radius 7-13 m at top, 0.15 s turn response, zero flips.

### 2. Raycast suspension and wall queries (`kart_drive.gd:75-104`, `:319-340`)
- `PhysicsRayQueryParameters3D` + `intersect_ray` with exclusion RIDs, and a filter that **only
  accepts StaticBody3D hits** (driving over a gnome or trash can doesn't lift the kart, `:76-84`).
  In Unity: `Physics.RaycastNonAlloc` with a layer mask for world statics, and the same "ignore
  dynamic bodies" rule.
- `PhysicsShapeQueryParameters3D` + `get_rest_info` for the wall sweep (a box swept by velocity,
  up to 3 retries skipping non-statics, floor normals |ny| > 0.55 ignored). Unity has no direct
  `get_rest_info`; you'd use `Physics.ComputePenetration` or a swept box cast (`GeometryUtility` /
  `Physics.SweepTest` variants) and replicate the retry logic.
- The upright alignment (`:306-315`) sets `angular_velocity = align + want_up * w` where align is a
  cross-product torque toward the ground normal (16 grounded / 5 in air). With a real Rigidbody this
  fights Unity's solver; with a kinematic body it's just rotation you apply. The "no flips" guarantee
  (0 flips in every lab) depends on this exact scheme.

### 3. Deterministic dual execution (server + prediction)
`kart_drive.gd` is a pure function of (body, state, input) with **no mode globals** (`:13-14`) so the
server and the predicting client compute identical results. The prediction protocol (`_s_kin` /
`_c_ack` / `_reconcile`, `kart_race.gd:1565-1757`) depends on:
- the ack being a flat `PackedFloat32Array` of 21 floats in a fixed order (`:1687-1689`);
- the client keeping 90 ticks of history (`_hist.erase(_seq - 90)`, `:1627`);
- the server popping exactly one input per tick and skipping ahead keeping button presses when > 3
  behind (`:1300-1311`);
- error thresholds: snap > 4 m, ease k = 0.25 (< 1 m) or 0.6 (`:1737-1745`);
- boost pads applied on both sides without waiting (`:1638-1643`).
In Unity/C# this is straightforward but every constant and the array layout must match; a mismatch
shows up as constant correction snaps (the `kart_net` lab measures exactly this: pred_err ~4 cm,
lat_ms < 100 at 120 ms RTT).

### 4. Karts don't collide in the physics engine
Collision exceptions between every kart pair (`kart_race.gd:745-747`) plus the manual `_bumps()`
(`:1489-1523`). In Unity you'd put karts on a layer that doesn't collide with itself and run the same
manual overlap/impulse code. Note the "heaviness" split (boosting = 0.35 weight) and the 0.4 s
per-pair sound cooldown.

### 5. Godot-specific APIs used
- `PhysicsDirectSpaceState3D.intersect_ray` / `get_rest_info` (above).
- `RigidBody3D` properties: `gravity_scale`, `linear_damp`, `angular_damp`, `can_sleep`,
  `continuous_cd`, `physics_material_override`, `freeze_mode = FREEZE_MODE_KINEMATIC` (puppets),
  `add_collision_exception_with`, `apply_central_impulse`, `get_rid()`.
- `PhysicsInterpolation`: `physics_interpolation_mode = ON` per body, `get_global_transform_interpolated()`
  (`Interp.drawn`, `interp.gd:13-15`) — the engine/skid audio and chase cam read the DRAWN position,
  not the tick position (`kart_race.gd:489`, `:669`). Unity has no built-in equivalent; you'd
  interpolate manually (the puppet lerp `a = 1 - exp(-20 dt)` in `vehicle.gd:421-424` is the same idea).
- `GPUParticles3D` + `ParticleProcessMaterial` built in code (`Fx.emitter`, `fx.gd:86-116`),
  `ColorRamp`/`GradientTexture1D` (`Fx.ramp`). Unity: ParticleSystem with the same ramps.
- A canvas_item **shader** for the speed lines (`LINES_SHADER`, `:605-625`) on a full-screen
  ColorRect. Unity: a UI shader (UI/UGUI shader or a fullscreen blit).
- `AudioStreamPlayer3D` with `unit_size`, `max_distance`, `bus = "SFX"`, looped ogg streams with
  runtime `pitch_scale`/`volume_db` per kart (`:698-709`, `:504-516`). Unity: AudioSource with
  spatialBlend, minDistance/maxDistance, pitch/volume per kart.
- `Label3D` / `Build.hint` / `Build.label` for in-world text (track names, YARD SALE signs, hints).
  Unity: TextMesh / TextMeshPro.
- `MultiMeshInstance3D` for paint lines (`kit.gd:330-345`). Unity: Graphics.DrawMeshInstanced or
  a baked mesh.
- `HeightMapShape3D` + `SurfaceTool` for Pinecone Park's hill (`park.gd:224-253`). Unity:
  `Mesh` with generated vertices + a MeshCollider (note: Unity MeshCollider is convex-only unless
  you use the terrain or a trimesh — the park's collider is a heightmap shape, so a trimesh or
  Terrain is the closest match).
- `ModelHull.solid` / `trunk`: convex/trimesh colliders generated from the loaded glb's triangles
  (`model_hull.gd:148-157`, used by `track.gd:394` for houses — "Karts only, nobody walks on them").
  Unity: MeshCollider with `convex = false` (trimesh) per house, or Unity's own import colliders.
- `WorldEnvironment` / `Environment` sky shader parameters, fog, tonemap exposure, `DirectionalLight3D`
  swapped per track and restored on exit (`:282-336`). Unity: Skybox/Fog/PostProcessing per track.
- `DisplayServer.get_name() == "headless"`, `Net.dedicated` guards everywhere (no visuals on a
  server). Unity: a headless/server build flag.
- `OS.get_cmdline_user_args()` for `--track=`, `--cup=`, `--kart-shot=`, `--standings-shot`,
  `--kart-compare`, `--clear-air`, `--bots=off`, `--fake-lag`, `--seeds=`, `--show`.
- `call_deferred("_apply_look", ...)` ordering against `Lighting.for_mode` (`:271`).
- `rpc_id` / `@rpc("authority"|"any_peer", "call_remote", "reliable"|"unreliable"|"unreliable_ordered")`
  — Unity Networking (Netcode for GameObjects / NGO, or Mirror) has equivalents but the
  unreliable_ordered + PackedFloat32Array ack layout needs care.

### 6. Seeded procedural box rows (`track.gd:409-608`)
`gen_rows(s)` uses `Seeded.new(s, ["kart_rows", id, attempt])` — a deterministic RNG with
`shuffled`, `f(a,b)`, `chance(p)`, `pick(arr)` — plus a validator (`check_rows`) and layout hash
(`Seeded.layout_hash`, MD5-based). The `kart_procgen` lab checks determinism across 200 seeds x 12
tracks. In C#, replicate the `Seeded` hash exactly (31-bit `mix`, `seeded.gd:24-28`) or the rows
diverge between server and clients; the seed rides on `_c_track` so clients rebuild the same signs,
but the boxes/cans are server props (spawned via `_c_spawn`), so only the SIGN positions and the
validator need to match — still, keep the RNG identical for the lab to pass.

### 7. Track construction is code, not scenes
Every track is built by calling `Build.box/cyl/model/collider/ramp/label/hint` at runtime from
waypoint data (`track.gd:281-285`, `kit.gd`). All randomness is drawn up front from a seeded RNG so
every peer builds identical colliders (`track.gd:378`, `court.gd:148-151` seed 4242). In Unity you
can either port the builders (keeping the determinism) or author the tracks as scenes/prefabs — but
then the "every peer builds the same colliders" invariant becomes "the server's scene is authoritative
and clients load the same prefab", which is fine, except the box rows and curb flips are seeded per
race and must still be applied on top.

### 8. Timing constants that define the feel
| Constant | Value | Where |
|----------|-------|-------|
| `BASE_SPEED` | 13.5 m/s | `kart_race.gd:20` |
| `LAPS` | 3 | `:19` |
| `FINISH_WINDOW` | 30 s | `:22` |
| `time_left` | 330 s (x laps/3) | `:109`, `:722-723` |
| grid countdown | 3.5 s | `:797` |
| rocket start window | gas at 0.15-1.15 s left | `:1288`, `:1554` |
| flood | gas earlier than 2.2 s | `:1289`, `:1558` |
| drift tiers | 0.75 / 1.6 / 2.6 s charge | `kart_drive.gd:37` |
| drift boost | 0.55 / 1.0 / 1.6 s at 1.3x | `kart_drive.gd:38-39` |
| pad boost | 1.0 s at 1.38x, 0.6 s cd | `:1285-1286`, `:1451` |
| draft | 1.6 s tucked 3-12 m behind = 0.9 s at 1.25x | `:1287`, `:1459-1482` |
| coupon/jet power | 1.45x | `:1284` |
| grass | 0.55x top, accel 0.55 | `track.gd:35`, `:1070-1071` |
| HOA fine | 0.7x for 3 s | `:1064-1065`, `:2193` |
| spin durations | 0.8-1.2 s by item | `:2127`, `:2248`, `:2264`, `:2288`, `:2336`, `:2393` |
| stuck respawn | 5 s CPU / 7 s human without +2 m progress | `:1100-1109` |
| `_c_me` rate | 0.2 s | `:853-855` |
| snapshot rate | 30 Hz | `game.gd:47` |
| standings screen | 10 s (3 s in labs) | `:49`, `:897` |

### 9. The cup is a mode reload, not a state machine
Cup state lives in **static** variables (`cup`, `last_track`, `last_cup`, `last_box_seed`,
`kart_race.gd:63-70`) because each race is a fresh load of the mode (`game.request_mode("kart")`,
`:954`; `_c_load_mode` frees the old mode node, `game.gd:214-227`). The next race is addressed by
`replay_level = "<cup>@<race>"` (`:949`) and resolved in `_resolve_level` (`:174-200`). In Unity you
can keep this as a persistent session object instead of statics, but the reload semantics (fresh
entities, fresh track build, `prematch.switching` skipping the second pre-match screen, `:950-952`)
must be preserved or the cup flow breaks.

### 10. Misc
- `kill_y = -12` (`:108`) is the mode's fall plane, but tracks use `T.fall_y = -1.6` for water
  (`track.gd:34`); `on_player_fell` respawns the racer (`:2404-2409`).
- `on_prop_fell` is overridden to not clean up item boxes (`:2397-2401`).
- The `--kart-shot=drift|boost|drift_side` screenshot autopilot (`:2664-2706`) and
  `--standings-shot` (`:906-916`) are dev-only but touch racer state directly.
- `snd_log` counts sounds in labs (`:387-390`); `lab_m` is the lab metrics dict (`mode.gd:695`).
- Records: fastest lap (any track, track as the note) and best race time per track
  (`records_stats`, `:2500-2514`; `records.gd:16`, `:26`).