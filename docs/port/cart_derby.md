> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every file:line citation was taken directly from reading the code at this commit; verify before relying on a detail.

# Cart Derby — Unity Port Notes

## Summary

Shopping-cart demolition derby on the roof of a parking garage (`scripts/modes/cart_derby.gd:2`). Players drive shopping carts (and ride-on mowers) around a shrinking roof and try to ram everyone else off the edge.

- **One life** (`LIVES := 1`, `cart_derby.gd:24`). Fall off the roof (below `kill_y = -5.0`, `cart_derby.gd:117`) and you are out for the round: you are benched on the "WRECKED" balcony and throw pies at the survivors (`cart_derby.gd:352-355`, `cart_derby.gd:458-462`).
- **Round win:** last cart rolling wins. Round time is 120 s (`ROUND_TIME`, `cart_derby.gd:25`); if several carts are still rolling at the buzzer, the survivor with the most knock-offs this round takes it (ties share) (`cart_derby.gd:820-825`).
- **Match:** best of 3 rounds, first to 2 (`WINS_NEEDED := 2`, `cart_derby.gd:26`, `cart_derby.gd:831-837`). 4 s between rounds (`BETWEEN`, `cart_derby.gd:27`).
- **The arena fights back:** two rings of edge slabs crumble away over the round (outer ring from 22 s, inner from 76 s, one slab every 2.6 s; `cart_derby.gd:53-56`), a center lift rises to mezzanine height and drops again (`cart_derby.gd:520-555`), a heavy SECURITY car patrols the lane around the lift and never brakes (`cart_derby.gd:559-582`), and power-up crates (OIL SLICK, ROCKET, SHOCKWAVE, PIE CANNON) spawn on the roof (`cart_derby.gd:35-39`, `cart_derby.gd:585-634`).
- Hard crashes throw the driver out of the cart (velocity-change > 11 m/s, `scripts/entities/vehicle.gd:436-442`).

**Status:** the mode is parked — it is not in the lobby's vote list (`scripts/modes/lobby.gd:6-15` has no `derby`; DESIGN.md:79-80 says it left the vote list after the 2026-11-28 playtest, replaced by Yoga Ball Sumo, "its code stays in `scripts/modes/cart_derby.gd`"). It still runs via `--mode=derby` and the labs (`scripts/main.gd:10`, `lab.sh:41`).

---

## Files

The mode is one self-contained file plus shared infrastructure:

| File | Role |
|------|------|
| `scripts/modes/cart_derby.gd` (1320 lines) | The whole mode: arena build, round machine, crumble/lift/cop/crates/abilities, knock-off credit, HUD, results, bots, and all lab scenarios. Extends `res://scripts/modes/mode.gd` (`cart_derby.gd:1`). Registered as `"derby"` in `game.gd`'s MODES table (`scripts/game.gd:34`). |
| `scripts/modes/mode.gd` | Base class: `lives`/`time_left` (`mode.gd:33,37`), `respawn()` (`mode.gd:207-215`), `give_vehicle()` (`mode.gd:561-564`), `wall_in()` hard walls (`mode.gd:227-244`), `stock_pies()`/`count_pie_hit()` heckler pies (`mode.gd:666-687`), `award()`/`note()` (`mode.gd:359-384`), `alive_count()` (`mode.gd:544-549`), `lab_report()` (`mode.gd:721-729`), unstuck hooks (`mode.gd:739-754`), ghost voice for eliminated players (`mode.gd:573-577`). |
| `scripts/game.gd` | The match host on every peer: entity spawn/despawn + replay for late joiners (`game.gd:240-335`), input collection (`game.gd:620-705`), 30 Hz snapshots (`game.gd:718-799`), HUD broadcast (`game.gd:397-422`), fall checks (`game.gd:599-607`), announce/fx/sfx (`game.gd:1073-1129`), `finish_match()` (`game.gd:427-438`). |
| `scripts/net.gd` | `Net` autoload: player roster (`net.gd:27`), `Net.lab` scenario name (`net.gd:39`), `audience()` (`net.gd:372-373`). |
| `scripts/entities/vehicle.gd` | `RigidBody3D` vehicles. The `"cart"` and `"mower"` presets (`vehicle.gd:11-23`, `vehicle.gd:35-46`), arcade driving, boost, ram, crash ejection, engine/crash sounds. |
| `scripts/entities/player.gd` | `RigidBody3D` player body: seating (`seat_in`/`unseat`, `player.gd:2119-2141`), hop in with Use (`player.gd:585-586`, `player.gd:2095-2116`), get out / ram while driving (`player.gd:360-382`), `eliminated` flag (`player.gd:127`), net_flags (`player.gd:311`), HUD prompts (`player.gd:2487-2546`). |
| `scripts/entities/prop.gd` | `RigidBody3D` props: crates, pies, oil slicks, badges, junk, parked cars, the security car. Splat logic (`prop.gd:258-273`), lifetime (`prop.gd:245-250`), status labels (`prop.gd:165-178`), model-hull colliders (`prop.gd:89-106`). |
| `scripts/entities/kinematic.gd` | `AnimatableBody3D` for the roof slabs and the lift; yellow warn tint via net_flags (`kinematic.gd:60-65`). |
| `scripts/build.gd` | `Build.box/ramp/model/label/paint/hint/surround/barrier/collider/add_parts` — all world construction (`build.gd:284-716`). |
| `scripts/models.gd` | Kenney .glb loading by name: `res://models/<kit>/<name>.glb` (`models.gd:14-15`). |
| `scripts/model_hull.gd` | Convex-hull colliders generated from a model's triangles, built on every peer including the server (`model_hull.gd:1-7`, `model_hull.gd:29+`). Used by the parked cars and the cop via `CAR_HULL` (`cart_derby.gd:23`). |
| `scripts/fx.gd` | One-shot effects: `poof`, `boom`, `splash`, `fire`, `splat` (`fx.gd:135-205`). |
| `scripts/audio.gd` | Sound events, voice caps, and `tally` (event counts used headless by the labs) (`audio.gd:44`, `audio.gd:132-141`). |
| `scripts/music.gd` | `"derby"` plays the `"racing"` music set (`music.gd:24`). |
| `scripts/intros.gd` | The how-to-play card text (`intros.gd:67-77`). |
| `scripts/controls.gd` | Input action map built in code (`controls.gd:9-36`). |
| `scripts/bots.gd` | Generic filler bots (BOTS ON). Derby is **not** in `NATIVE` (`bots.gd:30-31`), so filler bots get the wandering AI, not the mode's driving AI (`bots.gd:128-146`). |
| `scripts/pad_lab.gd` | The `pad_derby` controller lab (`pad_lab.gd:278-314`). |
| `scripts/press_track.gd` | Client-side press counters so a lost packet can't hide a tap (`press_track.gd:1-9`). |
| `scripts/camera_rig.gd` | Orbit camera; reads the mode's `cam_dist`/`cam_pitch` (`camera_rig.gd:112-114`). |
| `scripts/bugs.gd` | UNSTUCK flow: calls the mode's `unstuck_point`/`unstuck_allowed`/`unstuck` (`bugs.gd:494-496`, `bugs.gd:525`). |
| `lab.sh` | Lab runner; maps `derby*` scenarios to this mode (`lab.sh:41`), `pad_derby` (`lab.sh:35`), `hitbox_fit_*` (`lab.sh:64`). |

There is no `scripts/modes/cart_derby/` helper folder and no other file named after the mode (only `cart_derby.gd` + its `.uid`).

---

## State (server-side variables that matter)

All in `cart_derby.gd` unless noted. Everything below is server-only; clients see the world through spawns + snapshots + HUD.

### Match / round
| Var | Line | Meaning |
|-----|------|---------|
| `round_n` | 58 | Current round number (1-based). |
| `round_wins` | 59 | peer -> rounds won. |
| `_round_ko` | 60 | peer -> knock-offs this round (buzzer tiebreak). |
| `_between` | 61 | > 0: seconds left before the next round. |
| `_match_over` | 62 | Match finished (drives `is_over()`, `cart_derby.gd:801-802`). |
| `_begun` / `started_with` | 63-64 | First tick flag / how many players started the round. |
| `_clock` | 68 | Seconds of play this round (crumble/lift schedule is relative to it). |
| `lives` (base) | `mode.gd:37` | peer -> lives left (1 in normal play; 3 in the `derby_abilities` lab, `cart_derby.gd:347`). |
| `time_left` (base) | `mode.gd:33` | Round clock; set to `ROUND_TIME` at start and each new round (`cart_derby.gd:266`, `cart_derby.gd:854`), ticked down by `mode.gd:83-85`. |

### Arena
| Var | Line | Meaning |
|-----|------|---------|
| `tiles` | 70 | `{node, ring, state("solid"/"warn"/"fall"/"gone"), t, base}` per slab. |
| `_order` | 71 | Shuffled crumble order per ring (tile indexes). |
| `_next_crumble`, `_crumble_every`, `_ring_announced`, `_ring2_at` | 72-75 | Crumble schedule state. |
| `lift`, `lift_h`, `_lift_phase`, `_lift_t`, `lift_cycles` | 77-81 | The center lift: node, current height, phase machine (`down/warn/up/top/drop`), timer, cycles done. |
| `cop`, `_cop_wp`, `_cop_respawn` | 83-85 | Security car node, next patrol waypoint, respawn timer. |
| `tiles_fallen` | 105 | Count of slabs dropped (lab metric). |

### Power-ups / abilities
| Var | Line | Meaning |
|-----|------|---------|
| `crates`, `_crate_t`, `_frenzy` | 87-89 | Live crate props, spawn timer, final-30 s frenzy flag. |
| `held` | 90 | peer -> ability index (0 = none; `ABILITIES` table at `cart_derby.gd:35`). |
| `badges` | 91 | peer -> floating label prop over the head. |
| `_prev_b` | 92 | peer -> buttons last tick (edge detection for Sprint). |
| `slicks` | 93 | `{pos, t, owner_p, node}` per oil slick. |
| `oiled`, `_oil_immune` | 94-95 | vehicle eid -> active oil effect / immunity clock. |
| `rockets` | 96 | vehicle eid -> `{t, mass, v, fx}` active rocket boost. |

### Credit / stats
| Var | Line | Meaning |
|-----|------|---------|
| `last_hit` | 97 | victim peer -> `[attacker peer (-1 = security), clock]`; the 5 s window that decides "knocked off by" credit (`cart_derby.gd:365-376`). |
| `knockoffs` / `self_falls` / `cannon_hits` | 98-100 | Per-peer stats for awards. |
| `used`, `crates_taken`, `cop_hits`, `_cop_touch` | 101-104 | Ability uses, crates taken, security touches. |
| `pie_hits` (base) | `mode.gd:663` | Per-peer pie hits from the balcony. |

### Bots
| Var | Line | Meaning |
|-----|------|---------|
| `bots` | 108 | peer -> `{prev, stuck, rev, crate}` AI state. |
| `BOT_NAMES` | 109 | Bot display names. |

---

## Flow

### Setup (every peer, then server)

1. **`_c_load_mode("derby")`** (`game.gd:213-235`): each peer creates the mode node and calls `build_static()`. `build_static()` (`cart_derby.gd:138-195`) must be deterministic (mode.gd:2-3): hard player-only walls (`wall_in((-15,-30,-21),(15,0,15), 75)`, `cart_derby.gd:139`), the inner deck with a hole for the lift (`cart_derby.gd:142-147`), painted lane + hazard frame (`cart_derby.gd:149-162`), two mezzanines with ramps (`cart_derby.gd:164-172`), pillars, the garage below, the balcony, the street and suburban surround (seeded RNG, `build.gd:329-330`).
2. **`server_start()`** (`cart_derby.gd:220-222`) = `_build_tiles()` + `_server_start_rest()`:
   - `_build_tiles()` (`cart_derby.gd:226-262`): builds the two crumbling rings from `_ring_tiles()` (`cart_derby.gd:200-217`: ring 0 = outer 12..15 m, 6+4 slabs; ring 1 = inner 9..12 m, 6+3 slabs), each a `kinematic` entity with parking-bay paint and (on most ring-0 slabs) a low curb. Crumble order is shuffled (`cart_derby.gd:258`); schedule reset relative to `_clock` (`cart_derby.gd:259-260`).
   - `_server_start_rest()` (`cart_derby.gd:265-306`): `time_left = 120`, spawns the lift (`cart_derby.gd:267`), the security car (`cart_derby.gd:268`), 8 cones + 4 boxes + 4 barrels of junk (`cart_derby.gd:270-280`), 4 heavy parked cars on the edge slabs (`cart_derby.gd:282-287`), one spare mower on the mezzanine (`cart_derby.gd:288`), and lab/demo bots (`cart_derby.gd:290-305`).
3. **Players:** `game.spawn_player()` (`game.gd:301-309`) -> `on_player_spawned()` (`cart_derby.gd:337-349`): `held = 0`, a badge prop with the ability status label, `lives = LIVES` (3 in `derby_abilities`), and a fresh **cart** seated via `give_vehicle()` (`mode.gd:561-564`). Spawn points are a ring of radius 10.4 (`cart_derby.gd:122-124`), facing the center (`_face_center`, `cart_derby.gd:333-334`). Mid-round joiners are benched immediately (`cart_derby.gd:343-346`).

### Per tick (`server_tick`, `cart_derby.gd:420-462`)

1. `super.server_tick(dt)` ticks `time_left` (`mode.gd:83-85`).
2. First tick with players: `_begun = true`, `started_with = lives.size()` (`cart_derby.gd:422-426`).
3. `_match_over` -> return. `_between > 0` -> count down, then `_next_round()` (`cart_derby.gd:429-433`).
4. `_clock += dt`; if `_round_decided()` (and not a self-reporting lab) -> `_end_round()` and return (`cart_derby.gd:434-437`).
5. Sub-ticks: `_lab_tick`, `_bots_tick`, `_crumble_tick`, `_lift_tick`, `_cop_tick`, `_crates_tick`, `_abilities_tick`, `_contacts_tick` (`cart_derby.gd:438-445`).
6. Every 4 s: keep at least 2 empty carts around (alternating `mower`/`cart`) for people thrown out (`cart_derby.gd:447-457`).
7. Every 2.5 s: if someone is out, stock 5 pies on the balcony (`cart_derby.gd:458-462`, `mode.gd:666-678`).

Falls are handled outside the mode tick: `game._check_falls()` (`game.gd:599-607`) calls `mode.on_player_fell(p)` for anyone below `kill_y` (`cart_derby.gd:358-384`): decrement lives, credit the attacker if `last_hit` is within 5 s (`cart_derby.gd:365-376`), announce, then either bench (`lives <= 0`, `cart_derby.gd:377-380`) or respawn at a safe spot with a fresh cart (`cart_derby.gd:382-384`, `_safe_spot` picks the spot farthest from vehicles/cop, `cart_derby.gd:395-410`). Non-player entities below `kill_y - 10` are despawned (`game.gd:604-607` -> `mode.gd:154-155`).

### Round end (`cart_derby.gd:805-839`)

- `_round_decided()`: `time_left == 0`, or `alive_count() <= 1` when 2+ started (`cart_derby.gd:805-810`).
- `_end_round()`: winners = survivors; on a buzzer tie, the most `_round_ko` wins (ties share) (`cart_derby.gd:820-825`). `round_wins` incremented. Match over when someone reaches `need` (2 normally, 1 in the derby labs except `derby_rounds`), or `round_n >= 3`, or fewer than 2 started (`cart_derby.gd:831-837`). Otherwise announce and set `_between = 4`.
- `_next_round()` (`cart_derby.gd:843-866`): `round_n++`, clear `_round_ko`, despawn every vehicle (ejecting riders first), rebuild tiles, `time_left = 120`, everyone respawned with a fresh cart and `lives = LIVES`, `started_with` updated, one spare mower, announce.

### Match end

`is_over()` (`cart_derby.gd:801-802`) -> `game.finish_match()` (`game.gd:427-438`): `results_text()` (`cart_derby.gd:936-969`) names the derby champion ("Last cart rolling", win award, `cart_derby.gd:956`), lists rounds won, and hands out awards: **Wrecking ball** (knockoffs), **Pie cannoneer** (cannon hits), **Best heckler** (pie hits), and the shame award **Drove off all by themself** (`cart_derby.gd:965-968`). Then `match_pay()` (length + MVP, `mode.gd:446-482`) and the results card.

---

## Networking

**The mode defines no `@rpc` functions of its own.** All gameplay is server-authoritative; clients are puppets. Everything below is the shared infrastructure that carries derby.

### Server -> clients (all `@rpc("authority", "call_remote", ...)`, sent via `_bcast`/`rpc_id`, `game.gd:1113-1117`)

| RPC | Reliability | Carries | Where |
|-----|-------------|---------|-------|
| `_c_load_mode(id)` | reliable | Mode id; peer frees the old mode, builds the new one + `build_static()` | `game.gd:213-235` |
| `_c_spawn(id, kind, xf, data)` | reliable | Entity spawn: eid, kind (`player`/`prop`/`kinematic`/`vehicle`), Transform3D, data dict (all the setup params: parts, mass, model, status texts...) | `game.gd:250-253` |
| `_c_despawn(id)` | reliable | Entity eid to remove | `game.gd:289-298` |
| `_c_snap(ids, f, fl)` | unreliable, ordered, channel 1 | 30 Hz snapshot: packed entity ids, positions+quaternions (7 floats each), net_flags. Chunked at 32 entities/packet (`game.gd:712`), full refresh every 30 snapshots (`game.gd:713`), unchanged entities skipped (`game.gd:731-735`). Jumps > 8 m snap instead of lerp (`game.gd:778`, `game.gd:789-792`). | `game.gd:781-799` |
| `_c_hud(h)` | unreliable, ordered, channel 1 | HUD dict at 5 Hz (`HUD_INTERVAL = 0.2`, `game.gd:48`): title, timer, lines, `pu` (who holds which power-up, for the prompt chip), center message. Derby's `hud()` at `cart_derby.gd:906-933`. | `game.gd:1177-1180` |
| `_c_announce(text, big)` | reliable | Announcement text (falls, round results, "THE EDGE IS CRUMBLING!", crate pickups...) | `game.gd:1126-1129` |
| `_c_fx(kind, pos, size)` | unreliable | Effect kind (`poof`/`boom`/`splash`/`fire`/`splat`), position, size | `game.gd:1080-1084` |
| `_c_sfx(event, pos, size, pitch, ui)` | unreliable | Sound event + position (crash sounds are decided on the server, `vehicle.gd:520-534`) | `game.gd:1102-1107` |
| `_c_results(text)` / `_c_card(d)` | reliable | End-of-match results text / results card data | `game.gd:1154-1157`, `game.gd:1171-1174` |

### Client -> server

| RPC | Reliability | Carries | Where |
|-----|-------------|---------|-------|
| `_s_input_ex(m, r, aim, b, o, pc, d)` | unreliable, ordered, channel 1 | Move dir (camera-relative), raw stick `r` (vehicles steer with it), aim, button bitmask `b`, camera origin `o`, press counters `pc`/`gd`/`td` (loss-proof taps, `press_track.gd:1-9`). Sent every physics frame (`game.gd:620-686`). | `game.gd:697-705` |
| `_s_input(m, r, aim, b)` | unreliable, ordered, channel 1 | Legacy input without camera origin / press counters. | `game.gd:690-694` |
| `_s_have_body()` | reliable | "My own body exists here now" (gates per-tick hand state to the owner's client). | `player.gd:284-287` |
| `ask_end_match()` | reliable | Early-end vote request. | `game.gd:451-454` |
| `pregame_ask(what)` | reliable | Pre-match screen requests (ready, practice...). | `game.gd:585-588` |

Session-level roster RPCs live in `net.gd` (`register` `net.gd:244`, `_c_players` `net.gd:482`, ...). Voice RPCs exist (`voice.gd:438,518,635`) but the mode only sets a server-side effect: eliminated players get the "ghost" voice (`mode.gd:573-577`, nothing extra on the wire).

**Late joiners:** the server replays `_c_load_mode` + the whole `spawn_log` to the new peer (`game.gd:327-335`), so a joiner mid-round gets the current roof, carts, crates and cop exactly.

**No client prediction for vehicles:** the server simulates everything (driving, crashes, abilities) and clients lerp puppets toward snapshots (`vehicle.gd:421-425`, `player.gd:305-308`, `prop.gd:217-222`, `kinematic.gd:52-57`), with Godot physics interpolation between ticks (`game.gd:263`, `game.gd:864-887`).

---

## Physics and entities

Engine: **Jolt Physics at 60 Hz** (`project.godot:29-30`).

### Layers

- Layer 1: default world/vehicle/prop layer.
- Layer 2: player-only barriers (`Build.barrier`, `build.gd:705-716`: `collision_layer = 2`, `collision_mask = 0`). Players have `collision_mask = 3` (layers 1+2, `player.gd:263`) so they hit barriers; vehicles and props keep the default mask 1, so **carts, pies and junk pass through the hard walls** — only players on foot are stopped (`mode.gd:223-224` comment: "karts and carts don't collide with player-only walls"). A cart that drives through a wall simply falls off the roof.
- The derby's `wall_in()` call is **not** `solid` (`cart_derby.gd:139`), so the map-edge walls are player-only.

### No joints

The mode uses no joints (no tape: `allow_tape` defaults false, `mode.gd:38`). All interaction is contact forces and impulses.

### Vehicles (`scripts/entities/vehicle.gd`, `RigidBody3D`)

- **cart** preset (`vehicle.gd:11-23`): mass 40, top speed 9, accel 6, turn 3.4, grip 5, ride height 0.55, seat offset (0, 1.05, 0.35). Physics = one box + 4 sphere wheels; paint plate and bar are `nocol`. Body box is tinted with the driver's color (`vehicle.gd:257-258` via `give_vehicle`, `mode.gd:562`).
- **mower** preset (`vehicle.gd:35-46`): mass 120, speed 5.5, accel 4, turn 2.4, grip 8. The heavy spare (`cart_derby.gd:457` alternates cart/mower; one starts on the mezzanine, `cart_derby.gd:288`).
- Driving model (`vehicle.gd:451-510`): ground check by raycast `ride_h + 0.35` below (`vehicle.gd:576-579`); yaw lerped toward the desired rate (`vehicle.gd:495`); forward force `(target - vf) * accel * mass` along the flat forward (`vehicle.gd:496-505`); lateral grip force `-right * vr * grip * mass` (`vehicle.gd:506`); boost (Jump bit) gives `boost_t = 0.7 s`, 2.5 s cooldown, target speed x1.7 (`vehicle.gd:498`, `vehicle.gd:507-510`); self-righting torque keeps it mostly upright (`vehicle.gd:449`); `can_sleep = false`, angular damp 1.5 (`vehicle.gd:250-251`).
- **Crash ejection:** a velocity change > 11 m/s ejects the driver (fling: `unseat(true)` adds up 7 + forward 3 and knocks down 1.5 s, `player.gd:2128-2141`); passengers are flung with 60% chance (`vehicle.gd:436-442`).
- **Ram** (Slap while driving): impulse `fwd * 5 * mass + up * 1 * mass`, 1.2 s cooldown (`vehicle.gd:410-416`, triggered by `player.gd:373-375`).
- Seated players are frozen kinematic with collision off, and their transform is driven by the vehicle each tick (`player.gd:2119-2125`, `vehicle.gd:512-516`).
- net_flags bit 0 = has a driver (`vehicle.gd:517`), used by the engine sound loop (`vehicle.gd:550-553`).

### Roof slabs (`kinematic` entity, `scripts/entities/kinematic.gd`, `AnimatableBody3D`)

- Built from `_ring_tiles()` (`cart_derby.gd:200-217`): ring 0 spans radius 12..15 (6 north/south slabs + 4 east/west), ring 1 spans 9..12 (6+3). Each slab is a 1 m-thick box with `nocol` parking-bay paint lines and, on most ring-0 slabs, a low `nocol`-free curb (`cart_derby.gd:239-252`). Friction 0.8 default (`kinematic.gd:22-24`).
- State machine (`_crumble_tick`, `cart_derby.gd:466-509`): `solid` -> `warn` (2.4 s, `WARN_TIME`; shakes ±0.05 and tints yellow via `net_flags = 1` + `_tint`, `cart_derby.gd:493-497`, `kinematic.gd:60-65`) -> `fall` -> `gone`.
- **The fall is scripted, not gravity:** `drop = 0.5 * 14.0 * t²`, rotating about the outward axis via a hand-built `Basis` (`cart_derby.gd:502-509`); despawned after 30 m of drop, or earlier by the generic fall check below `kill_y - 10` (`game.gd:604-607`).
- Schedule: ring 0 from 22 s, ring 1 from 76 s, one slab every 2.6 s (`cart_derby.gd:53-56`, `cart_derby.gd:467-483`). Announcements on each ring's first slab (`cart_derby.gd:472-474`).

### Center lift (`kinematic` entity)

- 4x6x4 box (`LIFT_HALF = 2`, `cart_derby.gd:31`, `cart_derby.gd:309-317`) with `nocol` hazard stripes and a painted disc; spawns at y = -3 so its top is flush with the deck at `lift_h = 0`.
- Phase machine (`_lift_tick`, `cart_derby.gd:520-555`): `down` (5-7 s random) -> `warn` (1.2 s, tinted) -> `up` (1.6 s, eases to `MEZZ_H = 1.6`) -> `top` (5 s hold) -> `drop` (0.45 s fast fall) -> repeat. Position set directly each tick (`cart_derby.gd:555`).

### Security car (`prop` entity, `RigidBody3D`)

- Mass 380, model `car/police`, **hull colliders generated from the model mesh** (`"hull": true`, `CAR_HULL = {"slice": 1.0, "band": 0.5}`, `cart_derby.gd:23`, `cart_derby.gd:324-327`, `prop.gd:89-106`), `lock_tilt` (angular x/z locked, `prop.gd:127-129`), friction 0.2, damp 0.2 / adamp 3.0, `nograb`, "SECURITY" status label.
- Patrol: PD-style control — yaw error clamped to ±2.2 rad/s on `angular_velocity.y`, forward force `(speed - vf) * 4 * mass`, lateral scrub `-6 * mass` (`_cop_tick`, `cart_derby.gd:559-582`), waypoint loop `PATROL` around the lift (`cart_derby.gd:43`). If it falls off (generic fall check despawns it), it respawns after 6 s (`cart_derby.gd:560-566`).
- Contact credit: any driven vehicle within 2.8 m gets `last_hit[victim] = [-1, clock]` ("Security says no", `cart_derby.gd:790-798`, `cart_derby.gd:369-370`).

### Parked cars (`prop` entities)

- 4 cars (sedan/taxi/van/hatchback-sports) on the edge slabs: mass 260, hull colliders from the model, `nograb`, friction 0.5 (`cart_derby.gd:282-287`). Heavy and pushable; they fall with their slab and are despawned below `kill_y - 10`.

### Crates / badges / oil / pies / junk (`prop` entities)

- **Crate:** frozen (`FREEZE_MODE_STATIC`, `prop.gd:130-132`), `nocol` 0.75³ visual + `car/box` model, "? POWER-UP" status label, spins/bobs (`cart_derby.gd:609-616`). Target count `clamp(1 + (alive+1)/2, 2, 5)`, doubled in the final 30 s ("CRATE FRENZY", `cart_derby.gd:592-598`). Spawned only where `_ground_at()` finds solid ground and no crate is within 3 m (`cart_derby.gd:601-613`); despawned when its slab goes (`cart_derby.gd:617-618`). Pickup: a driven vehicle within 1.6 m (x/z) and 1.6 m (y) while `held == 0` gets a random ability (`cart_derby.gd:620-634`).
- **Badge:** frozen `nocol` sphere prop with a status label listing the held ability; follows the player's head (`cart_derby.gd:339-342`, `cart_derby.gd:647-649`).
- **Oil slick:** frozen `nocol` cylinders (r 1.6 / 0.9), `life = 10 s` (`cart_derby.gd:716-724`). Effect: vehicle `grip = 0.25` + ±7 rad/s spin for 1.3 s, then 1 s immunity (`cart_derby.gd:655-686`). The dropper is exempt for the first second (`cart_derby.gd:664-665`).
- **Rocket:** not a projectile — a 1.6 s state on the vehicle: mass x2.5, `boost_t = 1.6`, initial impulse `fwd * 7 * mass + up * 0.5 * mass`, then a 14*mass forward force and `fire` fx every 0.08 s (`cart_derby.gd:725-733`, `cart_derby.gd:688-704`). Mass restored after (`cart_derby.gd:695-698`).
- **Shockwave:** area impulse — vehicles within 6.5 m get `(dir * 10.5 * k + up * 4.5 * k) * mass` with `k = 1 - dist/6.5 * 0.5`; players on foot within 6.0 m get knocked (`knock(1.0)`) (`cart_derby.gd:734-755`).
- **Pie cannon:** 3 pie props (`mass 1.5`, `splat`, `bounce 0`, `life 3 s`) fired at `dir * 21 + vehicle velocity * 0.5 + up * 0.8`, with a collision exception against the firing cart and `cannon_by` meta (`cart_derby.gd:756-767`). On splat, `on_splat()` (`cart_derby.gd:869-885`) pushes the hit vehicle (`prop.last_v.normalized() * 5.5 + up * 2` times mass), credits `cannon_hits` and `last_hit`.
- **Pies (balcony):** `stock_pies()` (`mode.gd:666-678`) — same pie shape, thrown by benched players; `count_pie_hit()` (`mode.gd:681-687`) credits the thrower via the prop's `last_toucher` meta. Splat arming: only after being thrown or spawned with velocity (`prop.gd:227-233`, `prop.gd:258-273`).
- **Junk:** 8 cones (cyl r0.2 h0.7, mass 2, `car/cone`), 4 boxes (0.55³, mass 5, `survival/box`), 4 barrels (cyl r0.35 h0.9, mass 12, `survival/barrel`), all `fragility 0` (`cart_derby.gd:270-280`).

### Ground probe

`_ground_at()` (`cart_derby.gd:413-415`) and the vehicle's `_on_ground()` (`vehicle.gd:576-579`) use `PhysicsRayQueryParameters3D` + `direct_space_state.intersect_ray` with the body's own RID excluded.

---

## Player input

Button bitmask (documented at `game.gd:610-614`): 1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake, 64 rotate, 128 reload, 256 crouch. Action map (`controls.gd:9-36`): jump = Space/A, grab = LMB/RT, slap = RMB/RB, use = E/X, sprint = Shift/LB, brake = LT (pad only), move = WASD/arrows/left stick.

### While driving (the core loop)

| Input | Bit | Effect | Where |
|-------|-----|--------|-------|
| Raw stick `r` (W/S, left stick) | — | Throttle `-r.y`; steering `-r.x`, reversed when backing up (car-style) | `vehicle.gd:476-488` |
| RT / LMB (grab action) | 2 | Forces full gas | `vehicle.gd:480-481` |
| LT (brake action) | 32 | Forces brake/reverse | `vehicle.gd:482-483` |
| Space / A (jump) | 1 | Boost: 0.7 s at 1.7x target speed, 2.5 s cooldown | `vehicle.gd:507-510` |
| RMB / RB (slap) | 4 | Ram lunge (impulse 5x mass fwd + 1x mass up), 1.2 s cd | `player.gd:373-375`, `vehicle.gd:410-416` |
| E / X (use) | 8 | Get out of the cart | `player.gd:371-372` |
| Shift / LB (sprint) | 16 | **Fire the held power-up** — edge-detected by the mode from `game.inputs` each tick | `cart_derby.gd:640-646` (`SPRINT := 16`, `cart_derby.gd:40`) |

Note the mode reads `game.inputs[pid]["b"]` directly for the Sprint edge (`_prev_b`, `cart_derby.gd:641-643`) — it does not go through player.gd's press-counter path.

### On foot

- **Use (E/X)** hops into the nearest empty vehicle within 2.6 m (`player.gd:585-586`, `player.gd:2095-2116`); the prompt shows "[E] hop in" near a vehicle (`player.gd:2536-2538`).
- Benched (eliminated) players: `net_flags` bit 8 (`player.gd:311`); the mode's `prompt_for()` returns `"{grab} pie    {slap} throw"` (`cart_derby.gd:900-903`), so they grab and throw pies from the balcony.
- Press counters `pc`/`gd`/`td` make taps loss-proof over unreliable input (`game.gd:610-614`, `press_track.gd:1-9`, consumed by `player.gd:626-644`).

### HUD prompts

- Driving prompt: default chips + the mode's `drive_prompt_for()` — `"{drive}    {sprint} %s    {jump} boost    {slap} ram"` with the held power-up's name, read from the HUD's `pu` dict (`cart_derby.gd:890-897`, `cart_derby.gd:926-930`, consumed at `player.gd:2505-2508`; `{drive}` expands to gas/brake/steer chips, `hud.gd:291-294`, `hud.gd:299-312`).
- HUD lines (`cart_derby.gd:906-933`): per-player "rolling"/"OUT" + rounds won + held ability, crumble countdowns ("The edge crumbles in N s", "THE EDGE IS CRUMBLING"...), "NEXT ROUND IN N" between rounds.

---

## Visuals / audio built

### Models (Kenney .glb, `res://models/<kit>/<name>.glb`, `models.gd:14-15`)

| Model | Used for | Where |
|-------|----------|-------|
| `car/sedan`, `car/taxi`, `car/van`, `car/hatchback-sports` | Parked cars (with hull colliders) + street decor | `cart_derby.gd:282-283`, `cart_derby.gd:193-195` |
| `car/police` | Security car (hull colliders) | `cart_derby.gd:326` |
| `car/cone` | Junk cones | `cart_derby.gd:273` |
| `survival/box`, `survival/barrel` | Junk boxes / barrels | `cart_derby.gd:276`, `cart_derby.gd:280` |
| `car/box` | Power-up crate | `cart_derby.gd:611` |
| `car/tractor` | Mower look (over the box physics) | `vehicle.gd:184` |
| `car/debris-tire` | Tyres on code-built vehicles | `vehicle.gd:229` |
| suburban houses/trees/bushes | `Build.surround` scenery | `cart_derby.gd:192`, `build.gd:326-355` |

### Labels / paint

- "LEVEL 6" painted on each mezzanine (`cart_derby.gd:172`), "P ROOF" garage sign (`cart_derby.gd:189-190`), "WRECKED (throw pies!)" hint over the balcony (`cart_derby.gd:187`).
- Status labels: crate "? POWER-UP" (`cart_derby.gd:612`), cop "SECURITY" (`cart_derby.gd:327`), badge ability texts ("OIL SLICK (Sprint to fire)" etc., `cart_derby.gd:342`) — rendered by prop.gd's status label (`prop.gd:165-178`, `prop.gd:390-396`).
- Painted lane lines, hazard frame around the lift hole, parking-bay lines and curbs on the slabs (`cart_derby.gd:149-162`, `cart_derby.gd:240-252`).

### Effects (`fx.gd`) and sounds (`audio.gd`)

- `poof`: tile fall (`cart_derby.gd:501`), lift drop (`cart_derby.gd:554`), crate pickup (`cart_derby.gd:631`), ram (`vehicle.gd:416`), shockwave (`cart_derby.gd:735`), pie cannon (`cart_derby.gd:768`).
- `boom`: rocket (`cart_derby.gd:733`), shockwave (`cart_derby.gd:735`). `splash`: oil drop/slip (`cart_derby.gd:724`, `cart_derby.gd:670`). `fire`: rocket trail (`cart_derby.gd:704`). `splat`: pies (`prop.gd:272`).
- Crash sounds are **server-decided**: a sudden speed loss > 4 m/s plays `veh_crash_cart` (cart) / `veh_crash_metal` (mower) via `game.sfx`, scaled by speed lost and mass (`vehicle.gd:523-534`, `vehicle.gd:173-175`). Engine/rattle loops run per peer from drawn motion: `veh_engine_small` (mower, only while driven), `veh_rattle` (cart, when moving) (`vehicle.gd:176-180`, `vehicle.gd:550-573`). Prop bumps use `Audio.impact` (`prop.gd:465-485`).
- Music: the `"racing"` set (`music.gd:24`).
- The `derby` lab asserts crash sounds happened via `Audio.tally` (`cart_derby.gd:1141-1142`, `audio.gd:44`, `audio.gd:132-137`).

---

## Bots

### The mode's own driving bots (labs + `--derby-bots`)

- Created in `_server_start_rest()`: 7 bots for `--lab=derby`, 1 for `derby_duel`/`derby_rounds`, or N from `--derby-bots=N` (clamped 0-7) (`cart_derby.gd:290-297`). Peer ids `900 + i` (`cart_derby.gd:299`), names from `BOT_NAMES` (`cart_derby.gd:109`). In the derby labs, peer 1 (the host) also gets bot state (`cart_derby.gd:304-305`).
- `_bots_tick()` (`cart_derby.gd:974-1007`): on foot, run toward the nearest empty vehicle and press Use (bit 8) within 2.2 m; in a vehicle, delegate to `_bot_drive()`. Writes straight into `game.inputs[pid]`.
- `_bot_drive()` (`cart_derby.gd:1010-1072`):
  - Stuck detection: speed < 1 m/s for 1.3 s -> reverse for 0.9 s (turn direction alternates by peer id parity) (`cart_derby.gd:1018-1024`).
  - Target: nearest crate if holding no ability, else the nearest driven vehicle, aimed 0.3 s ahead (`cart_derby.gd:1027-1047`).
  - Edge avoidance: probes `_ground_at()` ahead; no ground -> head for the middle (`cart_derby.gd:1051-1055`).
  - Ram (bit 4) when within 3.4 m and facing > 0.8; occasional boost (bit 1) at 4-11 m (`cart_derby.gd:1057-1061`).
  - Fires abilities with Sprint: ROCKET/PIES within 12 m facing > 0.93, SHOCKWAVE within 4 m, OIL SLICK at 1% per tick (`cart_derby.gd:1062-1071`).
- Bots send `m` (direction) without `r`, so vehicles take the "steer toward a direction" path (`vehicle.gd:489-494`).

### Generic filler bots (BOTS ON)

Derby is **not** in `NATIVE` (`bots.gd:30-31`), so with BOTS ON, `Bots.fill()` spawns generic filler bodies (peer ids 800+, `bots.gd:27-28`, `bots.gd:98-124`) and `Bots.drive()` drives them with `wander()` — walk about, random jump/grab/slap (`bots.gd:128-146`). Cart Derby has no `bot_input()` method, so **filler bots wander on foot and do not use the mode's driving AI**. They count as bots for titles/pay (`mode.gd:338-343`).

---

## Labs

Runner: `lab.sh` (headless, `--fixed-fps 60`, `lab.sh:93`). `mode_of()` maps `derby|derby_*` -> derby (`lab.sh:41`), `pad_derby` -> derby (`lab.sh:35`), `hitbox_fit_*` -> the mode named after the prefix (`lab.sh:64`), `walls_*` -> that mode (`lab.sh:74`). The default scenario list (`lab.sh:91`) includes: `derby`, `derby_duel`, `derby_abilities`, `derby_crumble`, `derby_rounds`, `pad_derby`, `hitbox_fit_derby`.

| Lab | What it does | Key checks |
|-----|--------------|------------|
| `derby` | 8 bots (host + 7) brawl a full round (`cart_derby.gd:19`, `cart_derby.gd:291-292`). `_lab_brawl()` (`cart_derby.gd:1117-1143`) reports max speed, drivers, alive, falls, knockoffs, self_falls, crates_taken, ability uses, tiles_fallen, lift_cycles, cop_hits, cannon_hits, and `crash_sfx` = `Audio.tally` of `veh_crash_cart` + `veh_crash_metal`. | `ok = crash_sfx > 0` (crashes were heard, `cart_derby.gd:1141-1142`). |
| `derby_duel` | 2 players (host + 1 bot) (`cart_derby.gd:19`, `cart_derby.gd:293-294`). Same brawl report. | Same. |
| `derby_rounds` | Best-of-3 flow with 1 bot. `results_text()` reports `rounds`, `top_wins`, `tiles_now` (`cart_derby.gd:939-947`). | `ok = round_n >= 2 and (top_wins >= 2 or round_n == 3)` (`cart_derby.gd:946`). |
| `derby_abilities` | Host only; no crumble/lift/cop/crates/spares (`cart_derby.gd:1092-1101`), 3 lives (`cart_derby.gd:347`). `_lab_abilities()` (`cart_derby.gd:1182-1289`) scripts phases: SHOCKWAVE push distance, PIE CANNON push, ROCKET speed vs baseline drive speed + mass restored, OIL SLICK spin + grip restored (dummy driver peer 950). | `ok` = all 4 abilities used, shock push > 1.5 m, pie push > 0.5 m, rocket speed > 1.4x drive speed, mass restored, dummy oiled, grip restored to 5.0 (the cart preset grip) (`cart_derby.gd:1284-1286`). Losing the cart fails the lab (`cart_derby.gd:1185-1190`). |
| `derby_crumble` | Crumble sped up: clock set near `RING1_AT`, one slab every 0.35 s (`cart_derby.gd:1088-1091`). `_lab_crumble()` (`cart_derby.gd:1146-1178`) parks the host's cart on the first slab to go, zeroes input, and watches. | Host falls and is benched (one life: `respawn_ok`, `cart_derby.gd:1164-1168`); inner deck still solid, edge gone (`cart_derby.gd:1173-1175`); lift cycles and crate count reported. |
| `pad_derby` | Controller-only (`scripts/pad_lab.gd:278-314`): X hops into a spare cart, RT drives, X gets out. | `cart_in` + moved > 0.4 m, or started seated and got out (`pad_lab.gd:308-314`). |
| `hitbox_fit_derby` | Collider-vs-mesh audit via `scripts/hitbox_audit.gd` (`lab.sh:64`). | Audit report. |
| `walls_derby` (not in the default list, but supported) | Wall audit in derby (`game.gd:97-100`, `lab.sh:74`). | Players stay inside `play_areas`. |

Labs print `LAB <scenario> {json}` and quit (`mode.gd:721-729`).

---

## Port risks

1. **Jolt tuning is baked into every number.** The handling (grip 5, accel 6, forces scaled by mass, `vehicle.gd:496-506`), crash-ejection threshold (dv > 11, `vehicle.gd:436-442`), self-righting torque (`vehicle.gd:449`) and the cop's PD control (`cart_derby.gd:575-582`) are tuned on Jolt at 60 Hz (`project.godot:29-30`). Unity's default physics will not reproduce these; per `docs/designs/unity_port_plan.md:44`, carry the design and target feel, re-tune the constants.
2. **Force semantics.** `apply_central_force` / `apply_central_impulse` are mass-scaled in Godot; the code multiplies by mass again in places (`vehicle.gd:499`, `cart_derby.gd:582`, `cart_derby.gd:700`, `cart_derby.gd:745`). In Unity, `Rigidbody.AddForce` with the right `ForceMode` must reproduce the exact acceleration, or the carts will feel wrong.
3. **Kinematic platforms carrying dynamic bodies.** Tiles and the lift are `AnimatableBody3D`s moved by setting `global_position`/`global_transform` directly (`cart_derby.gd:496`, `cart_derby.gd:506`, `cart_derby.gd:555`). Jolt carries riders and parked cars on them via friction; Unity kinematic rigidbodies + dynamic riders need care (carrying, friction, and the fact that parked cars must fall with the slab).
4. **Scripted tile fall.** The `fall` state is a hand-animated drop (`0.5 * 14 * t²` + rotation from a cross-product `Basis`, `cart_derby.gd:502-509`), not a physics simulation — but the slab is still a physics body until despawned, and things standing on it react. Replicate both the animation and the body behavior.
5. **Collision layer matrix.** Barriers on layer 2, players mask 3, vehicles/props mask 1 (`build.gd:705-716`, `player.gd:263`, `mode.gd:223-224`). The "carts drive through the walls and fall" behavior depends on this exact matrix; Unity layers are 32-bit and the query masks must match.
6. **Runtime model-hull colliders.** Parked cars and the cop build convex-hull colliders from the .glb triangles on every peer, including the dedicated server (`model_hull.gd:1-7`, `prop.gd:89-106`, `CAR_HULL` opts at `cart_derby.gd:23`). In Unity you can bake these, but the shapes must match across peers and the server (the server has the meshes, no renderer).
7. **Ray queries with body exclusion.** `_ground_at` / `_on_ground` exclude the querying body's RID (`cart_derby.gd:413-415`, `vehicle.gd:576-579`). Unity: `Physics.Raycast` with the Rigidbody's collider excluded; the mask defaults to all layers here.
8. **Per-body collision exceptions.** Cannon pies ignore the firing cart via `add_collision_exception_with` (`cart_derby.gd:767`). Unity: `Physics.IgnoreCollision` per collider pair (or layer juggling).
9. **Puppet interpolation + teleport snapping.** Clients lerp with `1 - exp(-20*dt)` (`vehicle.gd:422-424`, `player.gd:306-308`, `prop.gd:218-220`, `kinematic.gd:54-56`), Godot physics interpolation draws between ticks (`game.gd:263`), an InterpGuard resets interpolation after big moves (`game.gd:864-887`), and snapshots > 8 m snap instead of lerp (`game.gd:778-792`). All of this needs an explicit Unity equivalent (Rigidbody interpolation + custom snap logic).
10. **net_flags side-channel.** Tint (kinematic bit 0, `kinematic.gd:60-65`), prop health/state packed into one int (`prop.gd:253`), player flags (`player.gd:311`), vehicle driver bit (`vehicle.gd:517`) — all ride inside the snapshot (`game.gd:743`). The Unity snapshot format must carry these.
11. **Unreliable-ordered channel.** Input, snapshots and HUD use ENet's unreliable-ordered channel 1 (`game.gd:690`, `game.gd:697`, `game.gd:781`, `game.gd:1177`), and ENet's packet throttle is disabled to stop snapshot drops (`net.gd:122-142`). The chosen Unity netcode library must support unreliable-ordered (or equivalent) traffic, or inputs/snapshots will behave differently.
12. **Loss-proof button taps.** Press counters `pc`/`gd`/`td` are timed client-side so a lost packet can't hide a tap (`press_track.gd:1-9`, `player.gd:626-644`). Derby itself uses naive edge detection for Sprint (`cart_derby.gd:641-643`) and vehicle edge detection on `prev_buttons` (`vehicle.gd:460-461`) — both can drop presses under packet loss; decide whether to port the robust path or keep the simple one.
13. **Determinism requirements are light.** `build_static()` must be identical on every peer (`mode.gd:2-3`); the only RNG in it is the seeded `Build.surround` (`build.gd:329-330`). Gameplay RNG (crumble shuffle, crate abilities, safe-spot jitter) is server-only and reaches clients through spawns/snapshots, so no lockstep determinism is needed — unlike the procgen modes.
14. **Godot-only APIs in the mode:** `PhysicsRayQueryParameters3D` / `direct_space_state` (`cart_derby.gd:413-415`), `AnimatableBody3D` (`kinematic.gd:1`), `RigidBody3D.freeze_mode = FREEZE_MODE_STATIC/KINEMATIC` (`prop.gd:130-132`, `player.gd:2122-2123`), `Label3D` with `fixed_size`/`pixel_size`/`no_depth_test` (`prop.gd:165-178`, `build.gd:527+`), `Tween`-based fx (`fx.gd:179-183`), `OS.get_cmdline_user_args()` for `--derby-bots` (`cart_derby.gd:295-297`), `Basis`/`Quaternion` math throughout (e.g. `cart_derby.gd:506`, `vehicle.gd:449`).
15. **Camera.** The orbit rig reads `cam_dist = 9`, `cam_pitch = -24`, `cam_offset = (0, 17, 14)` from the mode (`cart_derby.gd:113-119`, `camera_rig.gd:112-114`); the port needs the same fixed overview (plus the cam-blocker scenery list, `build.gd:358-363`).
16. **Voice ghost effect.** Eliminated players get the "ghost" voice effect server-side (`mode.gd:573-577`); if the Unity port keeps voice, this hook must exist.
17. **Scope decision.** Derby is parked (not votable, `lobby.gd:6-15`), and the Unity plan says to leave parked modes behind (`unity_port_plan.md:42`, owner answer at `unity_port_plan.md:200`). Confirm whether it is in scope at all before porting.