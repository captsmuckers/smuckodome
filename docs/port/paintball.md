> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# BACKYARD PAINTBALL — Unity Port Notes

> Drafted by a text-only model, 2026-12-08, from reading the code only (no Godot run). Every claim cites
> `file:line`. Abbreviations used below: **PB** = `scripts/modes/paintball.gd`, **PBD/** =
> `scripts/modes/paintball/`, **WF** = `scripts/feel/weapon_feel.gd`. Design doc: DESIGN.md section 10
> (`DESIGN.md:299-324`).

---

## 1. Summary

**What the players do.** Two teams, RED (0) vs BLUE (1), in a fenced backyard-style arena: a cartoony
third-person shooter (`PB:2`). Each player always carries a paint marker (mode-side, no prop to hold):
over-the-shoulder camera, a crosshair that blooms with movement/fire and turns red over an enemy; LMB/RT
fires where the crosshair points, RMB/LT aims down sights, R/X reloads, C/Ctrl/B crouches (crouch while
sprinting slides, jump mid-slide dives) (`PB:2-8`, `PB:219-229`). Shots are hitscan resolved on the server
with lag compensation, drawn as fast paint tracers that splat on whatever they hit (`PB:11-12`). Players
have 100 "paint health"; a few hits and they are OUT — launched to a heckler deck where eliminated players
lob water balloons (heal teammates, knock enemies flat) (`PB:6-8`, `PB:50`, `PB:1276-1333`). Paint health
regenerates after a quiet moment; the kiddie pool and sprinklers wash it off faster (`PB:51-54`,
`PB:772-782`). Ammo is a magazine + reserve per weapon; reserve refills at the team's base PAINT BUCKET
(a hold-to-use world button) or a paint jug pickup (`PB:9`, `PB:315-361`). Three weapons: MARKER (start),
SLUGGER and SPLATTER from pickups / supply drops (`PB:10`, `PBD/guns.gd:17-28`). Every round brings a
"PROBLEM" (sprinklers, the dog, the leaf blower, the robo-mower, a storm, supply drops) and halfway through
a second one joins in (`PB:13-14`, `PB:64-66`, `PB:587-597`).

**Win condition.** Elimination rounds, best of N (pre-match ROUNDS setting: best of 1/3/5; `PB:256`,
`PB:264-265` `wins_needed() = (rounds+1)/2`). A round is won when the enemy team is wiped out
(`PB:601-611`); if the round clock runs out with both teams standing, OVERTIME starts: no regen, everyone's
health drips at 6 HP/s until a team is wiped, or after 20 s the team that dealt more damage this round wins
(`PB:79-82`, `PB:612-635`). The match ends when a team reaches `wins_needed()` round wins, or after
`need*2+1` rounds (best of 3 stops after 5 rounds; a tie is a draw) (`PB:527-531`). Solo players get bots
filling the empty team so the match is a match (`PB:475-514`). 1-16 players (`scripts/modes/lobby.gd:25`).

---

## 2. Files

### The mode itself

| File | Lines | Role |
|---|---|---|
| `scripts/modes/paintball.gd` | 2920 | The whole mode: extends `scripts/modes/mode.gd` (`PB:1`). Map selection/build, round machine, server tick (movement, ammo, health, shooting with lag comp, problems, pickups, balloons, trampolines), all RPCs, client prediction (local shot, recoil, hit marker), client visuals (tracers, splats, particles, gun models, big head), HUD glue, bot hooks, results/awards, unstuck hooks. Header comment `PB:2-15` is the best one-paragraph spec. |
| `scripts/modes/paintball/guns.gd` | 152 | Weapon table (MARKER/SLUGGER/SPLATTER numbers), spread formula, cone sampling, damage falloff, capsule hit test against players, the per-player position history ring for lag compensation, rewind calculation. Pure static helpers; used by server, client and labs (`PBD/guns.gd:1-8`). |
| `scripts/modes/paintball/maps.gd` | 76 | Map registry (`MAPS`, `ORDER`), head-count size fitting (`SIZE_FITS`, `range_of`), least-recently-played rotation `pick()` honouring `--pb-map=` and lab names (`PBD/maps.gd:12-76`). |
| `scripts/modes/paintball/pb_map.gd` | 121 | Map base class: the data fields a map fills (bases, buckets, decks, jugs, weapons, cover, hedges, pool, tramps, sprinklers, mower_lanes, crate_box, dog_start, size, round_time, max_team, nav), `spawn_point`/`deck_point`, `supports()`, the invisible arena `cage()` (`PBD/pb_map.gd:1-121`). |
| `scripts/modes/paintball/maps/pb_kit.gd` | 414 | Shared build kit: walls with door/window holes, stairs, heckler decks, base marks + paint bucket, trees, picket fences, `solid()`/`car()` (mesh-derived colliders via `scripts/model_hull.gd`), a MultiMesh `Batch` class, framed stud walls, mounds, `many()` thin boxes (`PBD/maps/pb_kit.gd:1-414`). |
| `scripts/modes/paintball/maps/backyard.gd` | 145 | THE BACKYARD (medium, 90 s): the original lawn, pool, shed, hedges, 2 trampolines, 4 sprinklers, mower lanes (`PBD/maps/backyard.gd:18-51`). |
| `scripts/modes/paintball/maps/culdesac.gd` | 281 | CUL-DE-SAC SHOWDOWN (small, 80 s): two houses across a street, doors/windows/stairs/balconies, moving van, treehouses (`PBD/maps/culdesac.gd:1-7`, nav points `PBD/maps/culdesac.gd:80-99`). |
| `scripts/modes/paintball/maps/park.gd` | 263 | PINECONE PARK (large, 120 s, 8 a side): gazebo, duck pond, playground towers, shelters (`PBD/maps/park.gd:1-5`, fields `:31-46`). |
| `scripts/modes/paintball/maps/site.gd` | 250 | HALF-BUILT HOUSE (medium, 95 s): stud framing, scaffolding, dirt pile, cement mixer (`PBD/maps/site.gd:1-6`, fields `:30-49`). |
| `scripts/modes/paintball/maps/mall.gd` | 264 | MALL PARKING LOT (large, 120 s, 8 a side): car rows, parking deck with ramps, bus shelter (`PBD/maps/mall.gd:1-7`, fields `:29-50`). |
| `scripts/modes/paintball/pb_ui.gd` | 497 | Client HUD (every drawing peer): custom-drawn crosshair, damage numbers, hurt splats, health bar, ammo widget, score bar, kill feed, scoreboard; hides the default HUD bits (`PBD/pb_ui.gd:1-12`, `:84-94`). |
| `scripts/modes/paintball/pb_grip.gd` | 95 | Client-only visual: `SkeletonModifier3D` that seats the marker off the right shoulder along the aim and solves both arms with two-bone IK (`PBD/pb_grip.gd:1-27`, IK `:58-83`). |
| `scripts/modes/paintball/pb_bots.gd` | 445 | The bot brain: produces the same input dicts a human sends (`PBD/pb_bots.gd:1-10`); targeting, aim error, bursts, cover, refills, nav-graph pathing, heckling. |
| `scripts/modes/paintball/pb_lab.gd` | 1329 | Lab scenarios (bot matches + mechanic labs) and screenshot poses (`PBD/pb_lab.gd:1-19`). Called from `PB:559` (`PbLab.tick`) and `PB:585` (`PbLab.quiet()`). |
| `scripts/modes/paintball/pb_feel_lab.gd` | 405 | The `paintball_gunfeel` lab: spawns a real `--join` client with fake lag and checks the local-shot pipeline step by step (`PBD/pb_feel_lab.gd:1-26`); added as a `PbFeelLab` node on both peers (`PB:295-299`). |

### Shared systems the mode depends on (not paintball-specific, but load-bearing)

| File | Role for this mode |
|---|---|
| `scripts/modes/mode.gd` | Base class: `server_start`/`server_tick`/`build_static`/`is_over`/`hud` hooks (`scripts/modes/mode.gd:75-136`), teams (`team_of`, `team_spawn_data`, `TEAM_NAMES`/`TEAM_COLORS` `:71-72`, `:623-656`), `setting()` (`:107`), `wall_in()` (`:227`), `furniture()` (`:347-350`), `respawn()` (`:207`), awards (`:359`), `wb_pre` (`:826`). |
| `scripts/game.gd` | Host: spawns entities (`game.spawn` `scripts/game.gd:240-247`), collects inputs into `game.inputs` (`:57`, `:620-705`), calls `mode.server_start` (`:203`), `mode.build_static` (`:227`), `mode.wb_pre` (`:368`), `mode.server_tick` (`:379`), `mode.hud()` (`:400`), `mode.on_player_spawned/fell` (`:309`, `:603`), `mode.on_slap` (`:910`), `mode.on_splat` (`:1070`), `mode.local_input_bits` (`:660-661`). |
| `scripts/entities/player.gd` | The player body: RigidBody3D capsule, input handling, `button_mask`, `face_aim`, `knock()`, `mods`, `grab_target`, `last_v`, `net_flags`, puppet smoothing (`scripts/entities/player.gd:250-340`). |
| `scripts/feel/weapon_feel.gd` | Shooter handling as data: weight classes (raise/swap/ads times), reload stages, input buffer, fixed recoil patterns per weapon (`WF.PAINTBALL`), the seeded per-shot RNG (`WF.shot_rng`), ADS blend step (`WF:41-50`, `:85-89`, `:113-123`, `:138-157`). |
| `scripts/feel/recoil.gd` | Client camera kick/recovery/nudge and controller aim slowdown (`scripts/feel/recoil.gd:22-87`). |
| `scripts/feel/hitmarker.gd` | Client hit-marker symbols: predicted → confirmed/cancelled by the server (`scripts/feel/hitmarker.gd:9-108`). |
| `scripts/feel/local_shot.gd` | Client: my own shot effects on a leash so a refused shot can be cut (`scripts/feel/local_shot.gd:1-23`, `:100-135`). |
| `scripts/feel/profiles.gd` | Movement/camera profiles; paintball uses `"shooter"` (`scripts/feel/profiles.gd:30-31`, `:51-52`; picked at `PB:222`). |
| `scripts/world_buttons.gd` | The world-button system: the base PAINT BUCKET is one (`PB:318-330`); hover/hold/LED/input-filter machinery (`scripts/world_buttons.gd:52-57`, `:361-424`). |
| `scripts/build.gd` | Code-built geometry: `box`/`cyl`/`ramp`/`collider`/`barrier`/`model`/`paint`/`fence_line`/`surround` (`scripts/build.gd:284-716`). |
| `scripts/model_hull.gd`, `scripts/models.gd` | Mesh-derived colliders ("exact" trimeshes + player hulls) and Kenney model loading (`PBD/maps/pb_kit.gd:6-8`, `:165-208`). |
| `scripts/bots.gd`, `scripts/bot_brain.gd` | BOTS ON/OFF setting; paintball is a NATIVE filler game (`scripts/bots.gd:30-31`, `:56-66`); per-bot skill (`scripts/bot_brain.gd`). |
| `scripts/camera_rig.gd` | Third-person rig: `shoulder`, `zoom`, `zoom_fov`, `zoom_now()`, `aim()`, spring arm (`scripts/camera_rig.gd:37-43`, `:273-276`, `:312-314`). |
| `scripts/audio.gd` | `AudioS.at` (positional) / `AudioS.ui` (2D), per-event caps (`scripts/audio.gd:36-38`). |
| `scripts/fx.gd` | `game.fx("poof"/"splash"/"boom"/"splat", ...)` particles (`PB:802`, `:827`, `:1721`, `:2271`). |
| `scripts/aim.gd` | Only used by the legacy lobby-toy arc aim `PB:2851-2898` (`PB:17`, `:41-46`); not part of the match. |
| `scripts/controls.gd` | Input map / button actions (`scripts/controls.gd:9-36`). |

---

## 3. State (server-side variables that matter)

All in `PB:96-182` unless noted. The server is authoritative for everything below; clients keep a mirror
(`_st`, `board`, `feed`, `PB:184-216`).

### Match / round

| Var | Line | Meaning |
|---|---|---|
| `points := [0, 0]` | `PB:97` | Round wins per team. |
| `round_n`, `round_t` | `PB:98-99` | Current round number (1-based) and elapsed seconds. |
| `_pause` | `PB:100` | Countdown between rounds / before round 1; while > 0 no round logic runs (`PB:573-577`). |
| `_winner`, `_round_winner` | `PB:101-102` | Match winner (0/1, 2 = draw) and the last round's winner (-1 = draw). |
| `contested` | `PB:103` | Both teams have players; set in `_start_round` (`PB:470`). |
| `problem_order`, `active` | `PB:117-118` | The shuffled problem rotation for the match; the problems active this round. |
| `overtime`, `_ot_t`, `_round_dmg` | `PB:154-156` | Overtime flag, its timer, damage each team dealt this round (the tie-break). |
| `head_t := [0.0, 0.0]` | `PB:164` | BIG HEAD seconds left per team (enlarged enemy heads). |
| `_clock` | `PB:124` | Monotonic server clock; every timestamp in `pl` uses it. |

### Per-player loadout `pl` (pid -> dict, `PB:104-106`, fresh at `PB:430-437`)

`hp` (paint health, max `Guns.HP` = 100, `PBD/guns.gd:30`), `w` (weapon id), `mag`, `res` (reserve paint),
`rl` (reload seconds left, 0 = none), `cd` (fire cooldown, may dip below 0 within a tick, `PB:680`),
`bloom`, `bt` (last shot clock), `hurt` (last hit clock — drives regen), `crouch`, `ads`, `slide`,
`slide_cd`, `dive_cd`, `sprint`, `regen`, `rf` (fractional bucket-refill accumulator, `PB:356-360`),
`fired` (shot counter — never resets, seeds the spread RNG, `PB:435`), plus feel fields written by
`_tick_players`: `ads_k` (ADS blend 0..1, `PB:689`), `buf` (input buffer, `PB:690-694`), `nosprint`
(fire/aim sprint lockout, `PB:696`), `run`, `raise` (time until the first shot after a sprint, `PB:700-705`),
`rl_in`/`rl_in_done` (staged reload: paint counts when the hopper goes back on, `PB:744-758`), `ref_t`
(refusal throttle, `PB:1112-1114`).

### Out / elimination

| Var | Line | Meaning |
|---|---|---|
| `out` | `PB:107` | pid -> true while eliminated this round. |
| `_out_t` | `PB:108` | pid -> seconds until the out player is moved to the deck (`OUT_TO_DECK` = 2.2 s, `PB:50`, `PB:671-675`). |
| `_prev_b` | `PB:109` | Last input button mask per pid (for pressed/released edges, `PB:662-664`). |
| `_hist` | `PB:110` | pid -> lag-comp position history (30 samples, `PBD/guns.gd:48`, pushed at `PB:644-649`). |

### Shooting / net

`_rng` (`PB:111`), `_roll` (the shot being fired: `[pid, shot number]`, seeds the spread, `PB:112`,
`PB:868-870`), `_tr` (this tick's tracer bytes, `PB:114`), `lag_comp` + `_lab_rtt` (labs, `PB:115-116`),
`net_bytes` (labs, `PB:1175-1177`).

### Problems

| Var | Lines | Problem |
|---|---|---|
| `_sprk_on/_sprk_t/_sprk_phase/_soak` | `PB:126-129` | sprinklers: on 10 s / off 6 s cycle, jet phase, per-player soak time. |
| `dog/_dog_t/_dog_carry/_dog_victim/_dog_target/dog_hits/_dog_immune/_dog_chase/_dog_chase_t/dog_catchers` | `PB:130-139` | Biscuit: the body, timers, stolen jug prop, victim pid, wander target, hits taken, per-player immunity clocks, chase bookkeeping. |
| `wind/_wind_t/_wind_dir/_wind_warn` | `PB:140-143` | leaf blower: gust vector, timer, direction, warning shown. |
| `mower/_mow_lane/_mow_dir` | `PB:144-146` | robo-mower: body, current lane, direction. |
| `_bolt_t/_bolts/_bolt_last/_bolt_hit` | `PB:147-150` | storm: strike timer, live `[ring, pos, warn, log idx]` entries, last aimed-at pid, per-player strike clocks. |
| `_bounce` | `PB:152` | pid -> trampoline bounce window (suppresses the knock-down check, `PB:785-817`). |
| `_bal_cd/_bal_held/_bal_t` | `PB:157-159` | heckler balloons: pickup cooldown, held balloon, per-deck refill timers. |
| `_crate_t/_crates` | `PB:162-163` | supply drops: timer, live crates. |
| `_hedges` | `PB:119` | The cuttable hedge props (the mower eats them, `PB:1677-1686`; respawned per round, `PB:412-426`). |
| `_pickups` | `PB:121` | `[{kind, pos, ent, t}]` — jug and weapon pickup slots with respawn timers. |
| `_fill_bots` | `PB:160` | Bot players filling an empty team. |

### Stats / awards (fed to `records_stats` `PB:1919-1921` and `results_text` `PB:1924-1946`)

`tags` (hits on enemies), `outs_by`, `deaths`, `dmg_by`, `heads`, `painted`, `ff` (friendly-fire hits),
`balloon_hits`, `dog_victims`, `survived`, `dives`, and match counters `shots_fired`, `hits_landed`,
`reloads`, `big_heads`, `big_head_hits`, `balloon_splats` (`PB:166-182`).

### Client-side state (every peer, for reference)

`_st` (pid -> `{hp, mag, res, w, fl, rl}` decoded from the 10 Hz packet, `PB:185`, `:1970-1977`),
`board`, `feed` (`PB:190-191`), `_flying` (tracers in flight, `PB:193`), `_splats` (wall decals, cap 450,
`PB:194`, `:2294`), `_paint` (eid -> paint blobs on a body, cap 14, `PB:195`, `:2264`), `_guns`
(eid -> `[gun node, weapon id, grip]`, `PB:196`), `_rain`/`_leaves` particles (`PB:198-199`), and the
own-player prediction block `_g`, `pred_mag`, `_pred_*`, `_gls`, `_grc`, `_ghm` (`PB:202-216`, `:2547-2556`).

---

## 4. Flow

### Setup (before the match)

1. `build_static()` (server only, `PB:270-281`): map id = `game.replay_level` if valid (practice replay),
   else `Maps.pick(Net.players.size())` (least-recently-played that fits the head count, `PBD/maps.gd:42-69`);
   `_set_map(id)`; then `rpc_id(pid, "_c_map", id)` to every non-host peer.
2. `_set_map(id)` (`PB:288-304`): `map = Maps.make(id)`, `kill_y = map.kill_y`, `map.build(self)` (every
   peer builds the same geometry), `_build_buckets()` (the two PAINT BUCKET world buttons + LEDs,
   `PB:318-330`); on the `paintball_gunfeel` lab adds the `PbFeelLab` node on both peers (`PB:295-299`);
   on non-dedicated peers builds client FX (`_build_client_fx`, `PB:2300-2350`) and adds `PbUI` (`PB:300-304`).
3. Clients build the map when `_c_map` arrives (`PB:377-380`); late joiners and spectators get it too
   (`PB:383-384`, `PB:1824-1827`).

### `server_start()` (`PB:389-409`)

Shuffles `problem_order` (labs force a fixed order, `PB:392-397`; `--pb-problems=a,b` overrides,
`PB:398-400`), filters it to what the map supports (`PB:401`, `PBD/pb_map.gd:81-87`), respawns hedges,
calls `map.props(self)` (server-only movable furniture, e.g. `PBD/maps/backyard.gd:122-145`), and creates
the pickup slots from `map.jugs` and `map.weapons` (`PB:406-409`). Round 1 starts via the `_pause`
countdown in `server_tick` (`PB:573-577` -> `_start_round`).

### `_start_round()` (`PB:444-472`)

`round_n++`, picks `active = [problem_order[(round_n-1) % size]]`, clears `out`/overtime/soak, respawns
hedges, broadcasts `_c_clear` (client paint blobs + predicted magazine reset, `PB:2167-2174`),
`_fill_teams()` (`PB:478-514`: bots fill an empty team, up to 3, named "Gary Next Door" etc., pids 950+;
removed as soon as both teams have people), then for every player: assign team, `_fresh(pid)` loadout,
`respawn(p, spawn_point(...))`, face the enemy, clear lag-comp history. Announces "ROUND 1" with the map
name (`PB:472`).

### `server_tick(dt)` (`PB:556-641`), every physics tick

1. `PbLab.tick` (labs), fill-bot inputs via `PbBots.think` (`PB:560-562`).
2. `_record_history()` — push each player's position/orientation/crouch into the rewind ring (`PB:563`,
   `:644-649`).
3. `_tick_balloons` (deck piles refill: one balloon back every 3 s, pile of 5; held/thrown tracking;
   pickup cooldown masks the grab button, `PB:564`, `:1276-1313`), `_tick_pickups` (walk-over pickup,
   respawn timers 15 s jug / 20 s weapon, `PB:565`, `:1199-1223`, `PB:60-61`), `_tick_players`
   (`PB:566`, see below), `_tick_tramps` (always, even between rounds, `PB:567`, `:789-803`),
   `_flush_tracers` (batched `_c_tr`, `PB:568`, `:1095-1101`).
4. `_sync()` at 10 Hz (`PB:569-572`, `:1128-1172`).
5. Pause countdown -> `_start_round` (`PB:573-577`); match over -> return (`PB:578-579`).
6. `round_t += dt`; problem start times: first at 8 s (labs 2 s), second at 45 s (labs 10 s)
   (`PB:587-597`); tick each active problem once its time is up (`PB:598-600`, dispatch `:1391-1404`).
7. Round-end checks when `contested` (`PB:601-635`): both wiped -> more damage wins; one wiped -> the other
   takes it; clock out -> `overtime = true` + announce; in overtime everyone not out loses 6 HP/s (no
   regen) and is eliminated at 0; after `OT_MAX` = 20 s the damage-dealt team wins (then more health left).
8. Not contested: if both teams now have people, restart the round (`PB:636-638`); if the clock runs out
   with nobody to fight, end as a practice round with `_winner = 2` (`PB:639-641`).

### `_tick_players(dt)` (`PB:654-783`) — per player, per tick

- World-button input filter first (`_wbtn.filter`, `PB:655-656`): a click aimed at the bucket is the
  bucket's, not a shot (see §7).
- Edge detection from `_prev_b`; trigger release asks the client to reconcile its shot count
  (`_tell_count`, `PB:665-666`, `:1107-1116`).
- Out players: no face_aim, mods cleared, `_out_t` countdown then respawn to the nearer deck (`PB:667-676`).
- In play: `button_mask = ~BUTTONS_MINE` (the mode owns bits 2/4/8/32/64/128/256, `PB:63`, `:677`),
  `face_aim` on (`PB:678`), cooldowns tick, ADS from bits 4|64 (`PB:685`), ADS blend via `WF.ads_step`
  (`PB:689`), fire/reload press buffering (`PB:690-694`), sprint rules incl. fire/aim lockout
  (`PB:695-705`), sprint-cancelled reload (`PB:702-703`).
- Slide/dive: crouch pressed while sprinting at > 5.5 m/s starts a 0.65 s slide with a 3.5 m/s impulse;
  jump mid-slide is a dive (impulse + spin + 0.55 s knock, `PB:706-722`).
- Speed mods: slide = speed 0.2 / grip 0.1; ADS = `ADS_SPEED` (0.55 from the shooter profile, `PB:55`);
  crouch = 0.5; sprint cancelled by fire/aim/crouch (`PB:723-741`).
- Reload: staged — the magazine counts up at the "in" fraction of the reload time (`WF.reload_plan`,
  `PB:744-758`); auto-reload when dry or on a buffered press (`PB:754`).
- Fire: hold LMB/RT (or a buffered early press) when cooldown, raise, reload, knock, vehicle and magazine
  all allow (`PB:760-768`) -> `_fire` (`PB:858-891`); otherwise tell the client why (`PB:766-768`).
- Bloom decay after `BLOOM_HOLD` (`PB:769-771`), paint-health regen after `REGEN_DELAY` = 4.5 s at
  14 HP/s (`PB:772-776`, `PB:51-52`), kiddie-pool heal 25 HP/s inside `map.pool` radius (`PB:778-782`).

### Shooting (`_fire` -> `shoot`, `PB:858-1017`)

`_fire`: cooldown += `wd.cd`, mag--, `fired++`, spread from `Guns.spread(...)` (ads blend, crouch, speed,
air, sprint, bloom; `PBD/guns.gd:58-68`), bloom += `wd.bloom` capped, `_roll = [pid, fired]` seeds the
per-shot RNG, rewind time = `now - Guns.rewind_for(rtt)` when `lag_comp` (`PB:858-870`), recoil push on
the shooter (`PB:871`), then per victim: damage via `_damage` (`PB:876-891`); teammates get a shove and a
friendly-fire count (`PB:880-883`).

`shoot` (public for labs, `PB:913-1017`), per pellet:
1. Camera ray from the input camera origin `"o"` (validated against `PlayerScript.CAM_ORIGIN_MAX`,
   `PB:918-920`) along the aim with seeded cone spread (`PB:940-948`; wind bends it, `PB:947-948`).
2. World hit: `paint_ray` — layer 1 only (`PAINT_MASK`, `PB:894-906`); player capsules tested separately
   with `Guns.capsule_hit` against rewound history samples (`PB:928-935`, `:957-962`).
3. Second ray from the muzzle to that point (cover right in front still blocks, `PB:963-969`); nearest
   player capsule on that segment wins (`PB:974-980`).
4. Damage with falloff + headshot multiplier (`Guns.damage`, `PBD/guns.gd:87-92`); dog hit -> `_dog_hit`;
   unfrozen props get an impulse (`PB:999-1006`); hit point stored in the hit entity's local space
   (`PB:1007-1013`); one tracer queued per pellet (`PB:1016`).

`_damage` (`PB:1024-1044`): hp -= dmg, `hurt` clock, stats, `_round_dmg` for the team, headshot count,
`_hurt_note` to the victim, elimination at 0 or a small shove impulse (`PB:1043`).

`_eliminate` (`PB:1047-1071`): `out[pid] = true`, `eliminated`, launch impulse away from the killer +
spin + 2 s knock, `_c_feed` to everyone, stats.

### Round / match end

`_end_round(t, why)` (`PB:517-535`): `_round_winner = t`, pause 4 s (`PAUSE_TIME`, `PB:49`), problems
stopped, survivors counted, `points[t]++`; match over when a team reaches `wins_needed()` or after
`need*2+1` rounds (draw possible, `_winner = 2`, `PB:527-531`). `is_over()` = `_winner >= 0 and
_pause <= 1.0` (`PB:1862-1863`). `results_text()` (`PB:1924-1946`): winner line + awards (Eliminator,
Sharpshooter, Headhunter, Heckler of the year, Action hero, Untouchable, Dog catcher; shame: Human canvas,
Friendly fire, Robbed by a dog). Records: most outs / most hits (`PB:1919-1921`, consumed by
`scripts/records.gd`, lab `records`).

### Other lifecycle hooks

- `on_player_spawned` (`PB:1824-1837`): late joiners get `_c_map`, fresh loadout, take a fill bot's team;
  joining mid-round (> 5 s in) puts them straight on the deck as a heckler.
- `on_player_fell` (`PB:1840-1844`): out players to the deck, others to a random spawn point.
- `on_prop_fell` (`PB:1847-1854`): pickups reset, the dog resets to `map.dog_start`.
- `on_slap` (`PB:1857-1859`): slapping Biscuit counts as a paint hit on him.
- `on_splat` (`PB:1316-1333`): a balloon that splats (meta `"balloon"`, thrown by someone with a team):
  splash FX, teammates within 2.4 m healed 30, enemies shoved + knocked 1.2 s.
- `unstuck_point` / `unstuck_allowed` (`PB:2908-2920`): out players unstuck to the deck; no free unstuck
  to base while an enemy is within 10 m.
- `wb_pre` (`PB:309-312`): labs inject scripted host input before the world buttons read it.
- `_exit_tree` (`PB:2839-2844`): restore hidden HUD nodes, reset the rig's shoulder/zoom.

---

## 5. Networking

Transport is Godot multiplayer over ENet. Server = peer 1. `_send_all` runs the method locally when the
peer draws and `rpc_id`s every audience member (`PB:1181-1187`; audience = players + spectators,
`scripts/net.gd:372-373`); `_send_to` does the same for one peer (`PB:1190-1194`).

### RPCs defined by this mode (all in `scripts/modes/paintball.gd`)

| RPC | Line | Direction | Reliability | Carries |
|---|---|---|---|---|
| `_c_map(id)` | `PB:377-380` | server -> client (also `rpc_id` to late joiners `PB:281`, spectators `PB:384`, spawns `PB:1827`) | authority, call_remote, **reliable** | map id string; client builds the map (`_set_map`). |
| `_c_state(b)` | `PB:1958-1990` | server -> **all**, 10 Hz (`PB:569-572`) | authority, call_remote, **unreliable_ordered** | `PackedByteArray`: 9-byte header (global flags u8: slippery ground, sprinklers on, big head per team; wind x/z as i16 x100; sprinkler phase as i16 x1000; player count u16) + 11 bytes per player (pid u32, hp u8, mag u8, res u8, flags u8 (out/reloading/crouch/ads/slide/regen), weapon index u8, reload progress u8, aim pitch s8 for the marker hold). Encoded `PB:1128-1155`, decoded `PB:1962-1977`. |
| `_c_board(b)` | `PB:2053-2060` | server -> all, only when `_board_dirty` (`PB:1156-1172`) | authority, **reliable** | 12 bytes per player: pid u32, outs u8, deaths u8, hits u16, dmg u16, heads u8, team u8. |
| `_c_feed(killer, victim, widx, head, kt, vt)` | `PB:2063-2073` | server -> all, on elimination (`PB:1069`) | authority, **reliable** | kill-feed entry; client plays "splat" at the victim and the 2D "pnt_out" sting if it is the victim (`PB:2068-2073`). |
| `_c_hm(dmg, flags, at)` | `PB:2079-2088` | server -> **shooter only** (`_hit_mark`, `PB:1119-1120`) | authority, **reliable** | damage, flags (head \| kill), world position; confirms the predicted hit marker (`_ghm.confirm`), floating damage number. |
| `_c_hurt(from, dmg)` | `PB:2092-2103` | server -> **victim only** (`_hurt_note`, `PB:1123-1124`) | authority, **reliable** | hit direction source + damage; splat sound, camera nudge, hurt arc. |
| `_c_rev(dir)` | `PB:2106-2109` | server -> all, leaf-blower warning (`PB:1625`) | authority, **reliable** | gust direction; HUD "GUST v/^" chip. |
| `_c_tr(b)` | `PB:2112-2153` | server -> all, batched per tick (`_flush_tracers`, `PB:1095-1101`) | authority, call_remote, **unreliable** | concatenated tracers, 25 bytes each (+6 when it hit an entity): from/to as 3 halves each, normal as 3 s8, flags u8 (team, head, sky, on-entity, weapon << 4), shooter eid u32, hit eid u32, local hit point as 3 halves. Encoded `PB:1078-1092`. Own shots: the client already drew its ball, so the server's copy flies unseen and only splats (`PB:2138-2149`); others' shots play the fire sound once per shooter (`PB:2151-2153`). |
| `_c_wash(eid)` | `PB:2156-2164` | server -> all, on heal (`_heal`, `PB:826`) | authority, **reliable** | entity id; client frees half its paint blobs on that body. |
| `_c_clear()` | `PB:2167-2174` | server -> all, round start (`PB:458`) | authority, **reliable** | nothing; clears all paint blobs and resets `pred_mag`. |
| `_c_refuse(why, mag, fired, res)` | `PB:2791-2816` | server -> **one peer** (`_tell_count`, `PB:1107-1116`) | authority, **reliable** | why: 0 = trigger came up (client matches its shot count against the server's and cuts shots that never happened, `local_shot.gd:100-135`), 1 = knocked, 2 = reloading, 4 = empty; plus the real mag/fired/res. |
| `_lab_heard(d)` | `PB:2047-2050` | client -> server (`PB:2375-2379`) | **any_peer**, call_remote, **reliable** | lab only (`paintball_sfx_net`): the client's audio tally dict. |

### Input path (shared, not mode-specific)

Client -> server input is `game.gd`'s `_s_input_ex(m, r, aim, b, o, pc, d)` — any_peer,
**unreliable_ordered** (`scripts/game.gd:697-705`): move vector, look vector, aim direction, button mask,
camera origin, press counters. The server stores it in `game.inputs[pid]` (`scripts/game.gd:57`). The mode
reads `"m"`, `"a"`, `"b"`, `"o"` in `_tick_players`/`shoot` (`PB:660-664`, `:917-922`).

### World-button RPCs (the paint bucket rides on these, `scripts/world_buttons.gd`)

Client -> server (any_peer, reliable): `s_press(tid, bid)` (`:591-596`), `s_hover(key)` (`:599-602`),
`s_hello()` (`:605-608`). Server -> clients (authority, reliable): `_c_press` (`:641`), `_c_nope` (`:649`),
`_c_led` (`:656`), `_c_leds` (`:661`), `_c_flash` (`:667`). Bots/labs press directly via `press_key`
(`:450`) or `aim_at` (`:572`, used by `PBD/pb_bots.gd:363-370`).

### Lag compensation

- History: one sample per player per tick, 30 kept (0.5 s at 60 Hz) (`PBD/guns.gd:48`, `:126-129`;
  pushed `PB:644-649`; sampled with lerp `PBD/guns.gd:133-144`).
- Rewind = shooter's round trip + 50 ms puppet smoothing delay, capped at 250 ms
  (`PBD/guns.gd:47-50`, `:149-152`; used `PB:869`).
- RTT from `ENetPacketPeer.PEER_ROUND_TRIP_TIME` (`PB:837-847`, client side `PB:2586-2591`); labs can fake
  it (`_lab_rtt`, `PB:115`, `PB:838-839`).
- Spread determinism: the server and the shooter's client seed the same RNG from `(pid, shot number,
  pellet)` so the predicted ball and the real one roll the same cone (`WF:150-157`; server `PB:942`,
  client `PB:2728`). Shot numbers stay in step via `_tell_count`/`_c_refuse` (`PB:1104-1116`).

### Bandwidth

`net_bytes` counts this mode's message payloads per client for the `paintball_net` lab (`PB:1175-1177`;
DESIGN.md:322 quotes ~2.7-2.9 KB/s per client at 6v6, lab fails above 4 KB/s).

---

## 6. Physics and entities

### Bodies and shapes

- **Players** are `RigidBody3D` capsules: radius 0.38, height 1.7, mass 60, friction 0.8,
  `collision_mask = 3` (layer 1 world + layer 2 player-only barriers)
  (`scripts/entities/player.gd:250-263`). Feet are at -0.85 from the body centre
  (`PBD/guns.gd:37`, `PBD/pb_bots.gd:206`).
- **Shot hit capsules** (math, not physics bodies): radius 0.42, axis -0.43..+0.43 standing / +0.05
  crouched, headshot above +0.5 (+0.12 crouched), BIG HEAD adds a sphere r 0.6 at +1.05
  (`PBD/guns.gd:37-45`, test `:97-122`).
- **Static geometry**: `Build.box`/`cyl`/`ramp` make `StaticBody3D` + `BoxShape3D`/`CylinderShape3D`
  (`scripts/build.gd:433-521`); `Kit.stairs` is a ramp collider with drawn treads
  (`PBD/maps/pb_kit.gd:59-75`). Models get colliders from their own mesh via `scripts/model_hull.gd`:
  "exact" triangles for paint + smooth convex pieces on a players-only body (`Kit.solid`/`Kit.car`,
  `PBD/maps/pb_kit.gd:165-208`). Trees: trunk collider only, canopy is foliage (`PBD/maps/pb_kit.gd:118-134`).
- **Layer 1** is the world: paint rays hit it only (`PAINT_MASK := 1`, `PB:899`, `paint_ray` `:902-906`).
- **Layer 2** is player-only walls (`Build.barrier`: `collision_layer = 2`, `mask = 0`,
  `scripts/build.gd:704-708`): the arena cage (40 m tall, frictionless, `PBD/pb_map.gd:95-106`), deck
  barriers (`PBD/maps/pb_kit.gd:89-92`), tree caps (`:126`), fence player walls (`:151`). Paint and
  balloons fly through them; people can't (`PB:894-898`, `PBD/pb_map.gd:90-94`).
- **Layer 23** (`1 << 22`) is the world-button picker volume (`scripts/world_buttons.gd:52`,
  `:133-146`).
- **No joints, no vehicles** in this mode. The robo-mower is a frozen kinematic prop whose transform is
  set directly each tick (`PB:1655-1660`, `:1676`); players can't ride anything (`p.vehicle == null`
  check before firing, `PB:763`).

### Dynamic props (all via `game.spawn("prop", pos, data)`, `scripts/game.gd:240-247`)

| Prop | Line | Notes |
|---|---|---|
| Hedges | `PB:412-426` | frozen, mass 200, nograb; the mower deletes them (`PB:1677-1686`); respawned each round. |
| Paint jugs / weapon pickups | `PB:1226-1244` | frozen at map spots (no collider), or loose (mass 2, thrown up) when Biscuit drops one; meta `"pickup"`; walk-over range 1.4 m (`PB:1210`). |
| Water balloons | `PB:1293-1297` | sphere r 0.22, mass 1, meta `"balloon"` + `"splat"`; splat handled in `on_splat` (`PB:1316-1333`). |
| Biscuit the dog | `PB:1450-1461` | mass 14, `lock_tilt`, damp 0.5, meta `"assist_target"`; steered with central force + yaw (`PB:1521-1529`); 4 paint hits or slaps remove him (`PB:1552-1566`). |
| Stolen jug (carried) | `PB:1546-1547` | frozen prop glued in front of the dog each tick (`PB:1489-1490`). |
| Robo-mower | `PB:1655-1660` | frozen `FREEZE_MODE_KINEMATIC`, model `car/tractor`, mass 200; lanes from `map.mower_lanes`. |
| Supply crates | `PB:1797-1801` | 0.8 m box, mass 8, damp 2.5 (parachute feel), spawned at y = 12 over `map.crate_box`; touch range 1.3 m (`PB:1806`). |
| Storm rings | `PB:1705-1706` | frozen, no-collider cylinder, despawn on strike. |
| Furniture | `PBD/maps/backyard.gd:122-145` | via `mode.furniture` (`scripts/modes/mode.gd:347-350`): lounge chairs, trash cans, BBQs, crates, a table — RigidBody props with mass 12-45, fragility 0. |

### Forces and tricks worth porting carefully

- **Trampolines**: not physics — when a body's feet are in the tramp zone and falling, `linear_velocity.y`
  is set to `TRAMP_V` = 10.5 m/s (`PB:71`, `:789-803`). Because player.gd knocks a player down on hard
  velocity changes, the mode keeps `p.last_v` in step with the velocity through the air and just after
  landing (`_bounce`, `PB:785-817`).
- **Sprinkler jets**: `apply_central_force(dir * 2400)` on players, knock 0.9 s + up-impulse every 0.5 s
  of soak, heal 30 (`PB:1428-1438`); props get `min(mass, 25) * 25` (`PB:1440`).
- **Wind (blower)**: cover-checked with a 5 m ray (`PB:1639-1643`), then 2200 N on players (900 when
  knocked), random 0.8 knocks, props `min(mass, 30) * 14` (`PB:1644-1649`).
- **Mower**: direct transform set + launch impulse `(d*5 + (dir*3, 6, 0)) * mass` + knock 1.4
  (`PB:1687-1694`).
- **Storm**: ground `physics_material_override.friction = 0.15` while active, back to 1.0 after
  (`PB:1352-1354`, `:1367-1369`); strikes shove players out of the ring (never knock down, `last_v` kept
  in step, `PB:1729-1737`), props launched (`PB:1738`).
- **Hit pushes**: damage applies `(dir * push + up * 0.3) * mass * 0.25` (`PB:1043`); elimination launches
  `(push * 6 + up * 5) * mass` + random spin + `knock(2.0)` (`PB:1055-1061`); dive/slide impulses
  `PB:711`, `:720`.
- **kill_y**: `PB:225` (`-8`), overridden per map (`PB:292`); falling calls `on_player_fell` (`PB:1840`).
- **Hard walls**: `wall_in(...)` around every map (`PBD/maps/backyard.gd:57`,
  `scripts/modes/mode.gd:227`).
- **Physics interpolation**: entities are drawn between ticks (`scripts/game.gd:_make` sets
  `PHYSICS_INTERPOLATION_MODE_ON`); the gun nodes are posed every frame instead, so they're OFF
  (`PB:2435`).

---

## 7. Player input

### The input dict

The server sees each player as `{"m": Vector2, "r": Vector2, "a": Vector3, "b": int, "pc"/"gd"/"td": int,
"o": Vector3}` (`scripts/game.gd:672`, `:698-705`). Paintball reads `"m"` (move), `"a"` (aim direction),
`"b"` (buttons), `"o"` (camera origin, validated within `CAM_ORIGIN_MAX` = 18 m,
`scripts/entities/player.gd:39`, `PB:919-920`).

### Button bits (`scripts/game.gd:642-659`) and what paintball does with them

| Bit | Action (default) | Paintball use |
|---|---|---|
| 1 | jump (Space / A) | dive out of a slide (`PB:709-716`) |
| 2 | grab (LMB / RT) | **fire** (`PB:695`, `:762`); also the bucket dunk hold (`PB:349-361`) and balloon grab/throw (`PB:1313`, `PB:1880`) |
| 4 | slap (RMB / RB) | **aim down sights** (`PB:685`) |
| 8 | use (E / X) | masked out (`BUTTONS_MINE`, `PB:63`) |
| 16 | sprint (Shift / LB) | sprint; crouch+sprint = slide (`PB:699`, `:717`) |
| 32 | brake | masked out (`PB:63`) |
| 64 | rotate (Q / LT) | **ADS on pad** (LT is the aim trigger, `PB:685`, `:1890-1891`) |
| 128 | reload (R / X) | reload (`PB:693-694`) |
| 256 | crouch (C / Ctrl / B) | crouch / slide (`PB:697`, `:717`) |

`BUTTONS_MINE := 2 | 4 | 8 | 32 | 64 | 128 | 256` (`PB:63`): while the marker is out the mode sets
`p.button_mask = ~BUTTONS_MINE` (`PB:677`) so player.gd ignores those bits (`scripts/entities/player.gd:324`)
— no grabbing, throwing or slapping while shooting. Out players get `button_mask = -1` except the grab
bit is masked during the balloon cooldown (`PB:1313`). `face_aim = true` makes the body face the camera aim
(`PB:678`, `scripts/entities/player.gd:198`, `:415-416`).

### Client input reading

- `local_buttons()` maps InputMap actions to bits for the local client (`PB:2361-2368`): grab, slap,
  rotate, sprint, reload, crouch, jump; blocked when the HUD blocks or the window loses focus.
- `local_input_bits(b)` is the hook `game.gd` calls on the physics frame the input is sent
  (`scripts/game.gd:660-661`); paintball uses it to run the local shot prediction `_pb_local`
  (`PB:2581-2583`, `:2594-2692`) — fire timing, cooldown, magazine, staged reload, raise, ADS blend,
  input buffer — so the local shot happens on the frame of the press.
- Movement profile `"shooter"` (`PB:222`): walk 4.8 m/s, sprint x1.417, crisp start 0.10 s / stop 0.08 s,
  strafe 0.9 / back 0.8, always faces the aim, air steer 9, ADS speed x0.55 (`scripts/feel/profiles.gd:30-31`).
- Camera: `cam_dist = 4.4`, `cam_pitch = -12` (`PB:223-224`); shoulder offset `(0.62, 0.12)` and per-weapon
  `zoom_fov` set every frame (`PB:2504-2505`), ADS applied through `rig.zoom_now` on the weapon-class curve
  (`PB:2508`, `scripts/camera_rig.gd:273-276`); recoil kick/recovery via `scripts/feel/recoil.gd`
  (`PB:2509-2510`, `:2770`); hit nudge (`PB:2100-2101`); controller aim slowdown over enemies
  (`PB:2511-2512`, `scripts/feel/recoil.gd:78-87`).
- Prompts (`prompt_for`, `PB:1875-1892`): one chip max — "{grab} fire / {rotate}|{slap} aim / {crouch}
  crouch" early on, "{reload} reload" when low, "={grab} balloon {slap} throw" when out, "=NO PAINT".

### World buttons (the paint bucket)

`_build_buckets` adds one hold button per team on the bucket lid with an LED (`PB:318-330`). The button is
enabled only for a living player whose reserve is below the weapon's max (`button_enabled`, `PB:337-341`);
a refused click flashes "FULL" (`PB:344-346`). While held and aimed at, `on_hold` adds
`BUCKET_RATE` = 40 reserve/s (`PB:349-361`, `PB:85`). The world-button system masks the grab press while
you aim at a button so the marker doesn't fire (`scripts/world_buttons.gd:382-424`, called from
`PB:655-656` via `wb_pre`/`filter`; lab `wbtn_paintball`, `scripts/world_buttons_lab.gd:12-13`, `:83`).
The LED shows my own reserve, green when full (`led_text`, `PB:365-374`).

---

## 8. Visuals and audio built

### Models (all code-built part lists, no dedicated gun assets)

- **Guns**: `gun_parts(kind, color, nocol)` returns box/cylinder/sphere part lists for marker, slugger,
  splatter (`PB:1589-1610`); `_marker_parts` is the same for the lobby toy (`PB:1585-1586`). Every player's
  marker is a `Node3D` with those parts, re-created when the weapon changes, hidden when out/knocked
  (`PB:2422-2449`); positioned at `(0.36, 0.28, -0.32)` on the body, lower when crouched (`PB:2438`,
  `:2458-2465`).
- **The hold**: `pb_grip.gd` (`SkeletonModifier3D` under the character's `Skeleton3D`, `PB:2471-2482`)
  seats the gun off the right shoulder along body yaw + synced aim pitch and solves both arms with
  two-bone IK (`PBD/pb_grip.gd:27-53`, `:58-83`); per-weapon hand offsets (`:12-16`).
- **Biscuit**: 10-part box/sphere dog (`PB:1450-1461`). **Robo-mower**: model `car/tractor` + box
  (`PB:1655-1659`). **Pickups**: jug = 3 cylinders/box (`PB:1228-1231`), weapons = `gun_parts`
  (`PB:1232-1235`). **Crates**: coloured 0.8 m boxes (`PB:1797-1799`). **Balloon rings**: yellow translucent
  cylinders (`PB:1705-1706`).
- **Maps**: Kenney models via `Build.model`/`Models` — `nature/tree_oak`, `suburban/fence`,
  `furniture/*` (loungeChair, trashcan, table, box-large), `car/*`, `characters/character-male-d` /
  `character-female-c` (the neighbours on the decks, `PBD/maps/backyard.gd:113-118`), `survival/bucket`
  (`PBD/maps/pb_kit.gd:103`). Repeated models batched into MultiMeshes (`PBD/maps/pb_kit.gd:213-280`).
- **Labels**: prop status labels (`"label_h"`/`"status"`, e.g. BISCUIT / PAINT THIEF `PB:1461`,
  ROBO-MOWER `:1659`, crate names `PB:1799`), ground paint text ("RED BASE", `PBD/maps/backyard.gd:89`),
  "BOING" on trampolines (`:106`), bucket LED text (`PB:365-374`).

### Client-side effects

- **Tracers**: a `SphereMesh` ball (r 0.13, 0.19 for slugger) + a `BoxMesh` streak, team-coloured, flying
  from muzzle to hit with a slight sine arc over `dist / wd.speed` seconds (`PB:2212-2239`, `:2380-2408`);
  materials cached per colour (`_paint_mat` emissive, `_streak_mat` unshaded alpha, `PB:2186-2207`).
- **Splats**: flat `CylinderMesh` decals oriented to the surface normal, random scale, oldest freed past
  450 (`PB:2279-2297`); paint blobs stick to hit entities (local space, cap 14 each, `PB:2252-2268`),
  removed by `_c_wash`/`_c_clear`.
- **Particles**: sprinkler jets = 12 spheres per sprinkler positioned from the synced phase
  (`PB:2300-2316`, `:2409-2421`); rain = `CPUParticles3D` 500 particles, toggled by the state packet's
  slippery flag, sun dimmed while raining (`PB:2317-2333`, `:1981-1985`); leaves = `CPUParticles3D` 160,
  direction from the wind (`PB:2334-2350`, `:1986-1990`). `game.fx("poof"/"splash"/"boom"/"splat")` for
  muzzle puffs, heals, strikes, landings (`PB:802`, `:827`, `:1721`, `:2271`, `:2760`).
- **BIG HEAD**: scales the character's `head` bone pose 2.6x, eased (`PB:2820-2836`, `:2466`).
- **HUD** (`PBD/pb_ui.gd`, a `CanvasLayer` with one custom-drawn `Control`, `:40-50`): crosshair — four
  ticks whose gap is the projected spread, red over an enemy, reload arc (`:174-201`, enemy check
  `:205-230`); hit marker X from `scripts/feel/hitmarker.gd` (predicted/confirmed, `PB:2079-2088`,
  `:2559-2567`); floating damage numbers (`:233-250`); hurt splats pointing at the shooter + edge drips
  when low (`:254-291`); health bar with regen "+" (`:294-314`); ammo widget — mag big, reserve, a pip per
  ball, reload bar, low flash, "NO PAINT" (`:318-355`); score bar — points, round, clock, alive pips,
  problem chips, OVERTIME (`:359-396`); kill feed with weapon icons and headshot rings (`:400-451`);
  scoreboard on Tab/Back, after being out, between rounds (`:455-497`, `:141-144`). Hides the default
  HUD's crosshair/hint/player list and restores them on exit (`:84-104`).
- **Announcements**: `game.announce` for map/round (`PB:472`), OVERTIME (`PB:615`), problems
  (`PB:1339`), BIG HEADS (`PB:1815`).

### Audio (`audio/pnt_*`, design in `docs/designs/sound_audit.md:162-167`)

| Event | Where | Notes |
|---|---|---|
| `pnt_marker` / `pnt_slugger` / `pnt_splatter` | `FIRE_SFX` (`PB:31`) | one per gun, indexed by the weapon number on the wire; shooter hears it from the predicted shot (`PB:2762`), everyone else positionally from the tracer packet, once per shot not per pellet (`PB:2151-2153`). |
| `pnt_reload` / `pnt_reload_done` | own state (`PB:2018-2021`), others at their body quieter (`PB:2030-2043`) | hopper rattle / latch click. |
| `pnt_empty` | predicted dry shot (`PB:2692`) | dry click, shooter only. |
| `pnt_hit` / `pnt_head` / `pnt_confirm` | hit marker sounds (`PB:2571-2578`) | shooter only, 2D. |
| `pnt_out` | `_c_feed` when victim == me (`PB:2072-2073`) | the eliminated player only, 2D. |
| `splat`, `poof`, `boom`, `splash`, `clunk` | shared folders | landings, FX, refused button (`scripts/world_buttons.gd:653`). |

Caps: marker 4 concurrent, slugger/splatter 3, group `pnt_` 8 (`scripts/audio.gd:36-38`).

---

## 9. Bots

Bots exist and are the same input dicts a human sends (`PBD/pb_bots.gd:1-10`), so they obey every rule
(spread, ADS, reloads, ammo). Used three ways: lab teams (`PBD/pb_lab.gd`), `--bot` clients via
`bot_input` (`PB:1867-1871`), and fill bots for solo players (`PB:560-562`, `PB:478-514`).

**Behaviour** (`PbBots.think`, `PBD/pb_bots.gd:17-194`):
- **Targeting**: re-scan every 0.25 s; nearest enemy, +20 m score bonus if visible (LOS ray, `_los`
  `:347-352`); on a new target, a reaction delay (0.5-0.9 s scaled by skill) and an aim error of 4-7°
  (`:49-55`). Skill comes from `BotBrain.skill(pid)` in real games, fixed 0.7 in labs (`:50`).
- **Aim**: chest (12% of the time the head), error settles toward 1.3-2.6° while tracking, never zero,
  plus a slow sine wobble (`:69-84`).
- **Fire**: in bursts (1.3 s cycle; non-marker guns fire 0.6 s of it), ADS beyond 9 m (except splatter),
  crouch when settled and "crouchy" (`:154-166`).
- **Reload**: dry, or nobody visible and below 60% (`:169-171`).
- **Cover**: reload / recently hurt / mag empty while visible -> pick a `map.cover` spot between us and
  the enemy (`:392-407`), walk to it, crouch on arrival; sometimes slides in (sprint + crouch, `:190-192`).
- **Refills**: out of paint -> nearest jug or the base bucket; at the bucket it aims at it and holds LMB
  (the world-button hover, `_hover` `:363-370`) until full (`:88-105`). Low reserve -> nearby jugs
  (`:148-152`). Still on the marker -> grabs a nearby weapon pickup (`:142-147`).
- **Movement**: straight when walkable (5 rays: knee/chest/head + sides, `_walkable` `:236-251`), else a
  Dijkstra path over the map's `nav` waypoints, linked once per map where two waypoints can walk to each
  other (`_links` `:255-275`, `_path` `:279-326`, `_go` `:204-231`); strafes around the target at the
  weapon's preferred range (`RANGE_PREF` `:14`, `:125-141`).
- **Unstick**: if it wants to move but isn't, after 0.8 s it sidesteps for 0.7 s and forces nav for 2.5 s
  (`:172-189`).
- **When out (heckling)**: walk to a balloon on the deck pile, grab it, throw at the nearest enemy on a
  1.5 s cycle (`_heckle` `:410-445`).

**Fill bots** (`_fill_teams`, `PB:478-514`): when one team has no humans and the other does, spawn up to
`clamp(humans, 1, 3)` bots on the empty team (pids 950+, names "Gary Next Door", "Mrs. Henderson",
"Coach Dave", "Little Timmy"); removed as soon as the team has a human (a newcomer takes the bot's team,
`PB:1829-1830`). Gated by `Bots.on()` (the yard's BOTS box, `scripts/bots.gd:56-66`) and skipped in most
labs (`PB:479-480`; `Bots.lab_fill()` `scripts/bots.gd:75-76`). Paintball is a NATIVE filler game, so the
generic filler in `scripts/bots.gd:98-124` doesn't touch it.

---

## 10. Labs

`lab.sh` routes `paintball|paintball_*` to the paintball mode (`lab.sh:43`) and runs
`godot --headless --fixed-fps 60 -- --host --lab=<scenario>` (`lab.sh:91`). Scenario logic lives in
`PBD/pb_lab.gd` (dispatch `tick` `:42-54`); match labs spawn bot dummy teams (`_spawn_dummies` `:75-91`),
mechanic labs run the host alone with dummies and no problems/round-end (`quiet()` `:32-34`).

### Match labs (bot teams play a whole match, `PBD/pb_lab.gd:28`, `:96-183`)

| Lab | What it checks |
|---|---|
| `paintball` | 6v6 bots, a full match to a normal end. |
| `paintball_1v1`, `paintball_3v3` | small matches. |
| `paintball_bots` | 4v4: bots reload, take cover, ADS (header `PBD/pb_lab.gd:3-5`). |
| `paintball_bighead` | supply forced to bighead until it happens (`PB:1793-1794`, `PBD/pb_lab.gd:117-123`). |
| `paintball_dog` | dog-only rotation (`PB:396-397`); steal-gap metrics (`PB:1534-1539`). |
| `paintball_net` | bytes per second per client at 6v6; fails above 4 KB/s (`DESIGN.md:322`). |
| `paintball_fill` | a solo player gets a bot filling the other team (`PB:479-480`, `PBD/pb_lab.gd:48-49`, `:1073-1092`). |
| `paintball_map_<id>` (+`_6v6`, `_8v8`) | a whole match on each map: normal end, bots reach cover, nobody stuck 8 s (`PBD/pb_lab.gd:37-39`, `:57-59`, `:167-183`; `DESIGN.md:324`). |

### Mechanic labs (host + dummies, `PBD/pb_lab.gd:6-19`)

`paintball_spread` (hip vs ADS vs crouch vs moving, `:451`), `paintball_aim` (a shot lands on the
crosshair target, `:510`), `paintball_lag` (rewind: hit with lag comp, miss without, `:558`),
`paintball_reload` (mag/reserve counts, staged reload, auto reload, refills, `:605`), `paintball_elim`
(damage, headshots, elimination, kill feed, regen, `:679`), `paintball_tramp_<map>` (every trampoline,
many directions: never knocked, never out of the cage, `:839`), `paintball_storm` (strike fairness: no
repeat victim, 15 s cooldown, shove never knock-down, `:904`), `paintball_bucket` (hold refills, no shot
fired, FULL/team refusals, `:962`), `paintball_overtime` (the drip ends a no-fight 1v1 inside 20 s,
`PB:34`, `PBD/pb_lab.gd:1037`), `paintball_hitbox_culdesac` (paint vs the moving van's silhouette, `:283`),
`paintball_sfx` / `paintball_sfx_net` (sound routing on the host / over a real `--join` client, `:1124`,
`:1219`; the client reports its tally via `_lab_heard`, `PB:2047-2050`, `:2375-2379`).

### Gun-feel lab

`paintball_gunfeel` (`PBD/pb_feel_lab.gd`): spawns a real `--join` client with `--fake-lag=60,10,0` and
steps through fire/miss/head/refuse/known/hold/reload/hurt/spread/wrong, checking the local shot happens
on the press frame, one local shot = one server shot, refusals cut the drawn shot, predicted markers
confirm/cancel, and the client's and server's spread deviations match (`PBD/pb_feel_lab.gd:1-26`). The
node is added on both peers when the lab is on (`PB:295-299`).

### Cross-cutting labs that exercise paintball

- `wbtn_paintball` (`lab.sh:25`, `scripts/world_buttons_lab.gd:12-13`, `:83`): LMB held on the bucket
  never fires the marker; without the button it fires.
- `walls_paintball_<id>`, `unstuck_paintball_<id>`, `hitbox_paintball_<id>` (`lab.sh:58-60`; map from the
  lab name via `PBD/maps.gd:48-52`; hitbox audit `scripts/hitbox_audit.gd`, `DESIGN.md:321`).
- `prematch_settings_*`, `prematch_map_*`, `paintball_settings` (`lab.sh:29`, `:33`, `:87`; the settings
  store and map vote run in this mode; `paintball_settings` checks rounds=5 -> wins_needed 3 and
  round_time 60, `scripts/mode_settings_lab.gd:19`).
- `records` (`lab.sh:66`, `scripts/records_lab.gd:2-4`): a paintball match end-to-end through the records
  store (outs/hits bests, MVP).
- `team_id_paintball`, `profile_paintball` (`scripts/feel/profile_lab.gd:106` — the shooter movement
  profile numbers), `bots_paintball` / `bots_off_paintball` (`scripts/bots_lab.gd` via `lab.sh:7-9`).
- `tools/net_smoke.sh` includes paintball (`tools/net_smoke.sh:13`); `tools/level_clips.sh` /
  `tools/level_shots.sh` take per-map clips/screenshots (`tools/level_shots.sh:36-55`, card pictures
  `ui/levels/paintball_<id>.png`).

### Command-line switches the mode reads

`--pb-map=<id>` forces the map (`PBD/maps.gd:43-46`); `--pb-problems=a,b,c` forces the rotation
(`PB:398-400`); `--pb-pose=hip|ads|hit|reload|board` screenshot poses (`PB:214`, `:227-229`,
`PBD/pb_lab.gd:742`).

---

## 11. Port risks

Ordered by how much pain they are likely to cause.

1. **Jolt tuning is baked into every force number.** The sprinkler (2400 N, `PB:1431`), wind (2200 N,
   `PB:1645`), mower launch (`PB:1693`), bolt shove (`PB:1735`), hit pushes (`PB:1043`), elimination
   launch (`PB:1059`), slide/dive impulses (`PB:711`, `:720`) and the trampoline velocity (`PB:797`) are
   all tuned against Jolt's solver and the player body's mass 60 / friction 0.8
   (`scripts/entities/player.gd:250-255`). `docs/designs/unity_port_plan.md` already assumes every
   physics value gets re-tuned on Unity's physics; carry the designs, not the constants.
2. **The player body is a dynamic RigidBody3D with a "crisp" movement profile** (`PB:222`,
   `scripts/feel/profiles.gd:30-31`). The port plan recommends a kinematic character controller for
   shooters (`docs/designs/unity_port_plan.md`, "Player controller"). That changes how every impulse in
   this mode lands (they're mass-scaled `apply_central_impulse` calls) and how the knock-down check works.
3. **The knock-suppression trick is engine-specific.** Trampoline bounces and storm shoves keep
   `p.last_v` in step with the velocity so player.gd's "hit hard = knocked" check sees no jolt
   (`PB:785-817`, `:1736`). A Unity character controller with its own velocity tracking needs an
   equivalent "this velocity change was scripted" path, or trampolines will knock players down again.
4. **Layer semantics must be reproduced exactly.** Paint hits layer 1 only (`PB:899-906`); layer 2 is
   players-only (`scripts/build.gd:704-708`); layer 23 is the button picker
   (`scripts/world_buttons.gd:52`); bot walkability rays use mask 1|2 and LOS rays mask 1
   (`PBD/pb_bots.gd:247`, `:350`). Unity layers/matrix are per-build; the cage, deck barriers and
   foliage rules (`PBD/maps/pb_kit.gd:126`, `:216-223`) all depend on this split.
5. **Mesh-derived colliders.** `scripts/model_hull.gd` builds "exact" triangle colliders for paint plus
   smooth convex player hulls from Kenney models at runtime (`PBD/maps/pb_kit.gd:165-208`), and
   `scripts/hitbox_audit.gd` holds every map to "hitboxes match what you see" (`DESIGN.md:320-321`).
   Unity needs an equivalent pipeline (MeshCollider + convex decomposition, or baked colliders) or the
   van/hood shots that the culdesac lab checks (`PBD/pb_lab.gd:14-15`, `:283`) will regress.
6. **ENet-specific networking.** RTT comes from `ENetPacketPeer.PEER_ROUND_TRIP_TIME` (`PB:842-846`,
   `:2586-2591`) and drives the lag-comp rewind (`PBD/guns.gd:149-152`) and the hit-marker confirm
   window (`scripts/feel/hitmarker.gd:60-61`). The three reliability modes used here (reliable,
   unreliable, unreliable_ordered — §5) need equivalents in whatever netcode is chosen; NGO/FishNet/Mirror
   differ in how they expose ordered-unreliable and RTT.
7. **Deterministic shared RNG.** The server and the shooter's client roll the same spread cone from
   `(pid, shot number, pellet)` via `WF.shot_rng` (`WF:154-157`; server `PB:942`, client `PB:2728`).
   Godot's `RandomNumberGenerator` is not `System.Random`; the port must either reimplement Godot's RNG
   exactly or change the protocol (e.g. send the cone seed/direction). The labs (`paintball_gunfeel`
   spread step, `PBD/pb_feel_lab.gd:17-18`) assert client and server deviations match.
8. **Manual byte packing.** `_sync` and `_queue_tracer` hand-encode halves/s8/u32 into
   `PackedByteArray` (`PB:1078-1092`, `:1128-1155`); the wire format is part of the spec (bandwidth lab
   `paintball_net`, `DESIGN.md:322`). Straightforward with `BinaryWriter`, but the byte layout must match
   or the labs break.
9. **Client-side prediction stack.** `_pb_local`/`_pb_shoot` (`PB:2594-2775`) replicate the server's
   timers (cooldown, staged reload with the "in" moment, raise after sprint, ADS blend, input buffer —
   `WF:32-50`, `:113-123`, `:138-147`) and draw a predicted ball + hit marker, then reconcile with
   `_c_state` (`PB:1994-2026`) and `_c_refuse` (`PB:2791-2816`, cutting drawn shots via
   `scripts/feel/local_shot.gd:100-135`). This is the most intricate client code in the mode; the shot
   counter (`s.fired`, `PB:435`, `PB:862`) must stay in step on both sides or refusals desync.
10. **Skeleton work.** `pb_grip.gd` is a `SkeletonModifier3D` doing per-frame two-bone IK on the arms
    (`PBD/pb_grip.gd:27-83`); BIG HEAD scales the `head` bone pose (`PB:2820-2836`). Unity needs an IK
    solution (e.g. the animation IK package or hand-rolled) and bone-scale access; the modifier runs
    after the character animation each frame, which maps to an animation job / post-process.
11. **World buttons system.** The bucket depends on the shared hover/hold/LED/input-filter machinery
    (`scripts/world_buttons.gd:361-424`, incl. press-counter masking `:404-424`) and its own RPCs. It's
    a whole subsystem to port (or replace with a Unity interaction system) before the bucket works.
12. **Physics interpolation and frame timing.** Entities interpolate between ticks
    (`scripts/game.gd:_make`), gun nodes are posed per frame instead (`PB:2435`), and the local shot runs
    on the physics frame of the press (`PB:2604`, `:2629-2630`, `Engine.get_physics_frames()`). Unity's
    fixed-timestep + interpolation model differs; the "press frame" guarantee (the gunfeel lab's first
    check, `PBD/pb_feel_lab.gd:6-8`) needs a deliberate design.
13. **Particles and decals.** Rain/leaves are `CPUParticles3D` with box emission (`PB:2317-2350`);
    splats are pooled cylinder decals capped at 450 (`PB:2279-2297`) and entity paint blobs capped at 14
    (`PB:2264`). Unity Particle System + a decal approach (or the same pooled-mesh trick) will do, but
    the caps and the `_c_wash` half-removal (`PB:2156-2164`) are behaviour to keep.
14. **Custom-drawn HUD.** `pb_ui.gd` draws everything with `Control._draw` primitives
    (`PBD/pb_ui.gd:120-147`, `draw_string_outline`, arcs, polygons) on a `CanvasLayer`, and hides the
    default HUD's nodes by name (`:84-94`). In Unity this becomes uGUI/UI Toolkit or an immediate-mode
    layer; the "hide by node name" coupling (`crosshair`, `_hint`, `_players`) is Godot-specific.
15. **Godot-only APIs sprinkled through**: `OS.get_cmdline_user_args` (`PB:227`, `:398`,
    `PBD/maps.gd:43`), `DisplayServer.get_name() == "headless"` (`PB:2778-2779`), `ThemeDB.fallback_font`
    (`PBD/pb_ui.gd:41`), `get_script_constant_map()` for lab constant access (`PBD/pb_lab.gd:71-72`),
    `Time.get_ticks_msec/usec`, `Engine.physics_ticks_per_second`, `InputMap` actions built in code
    (`scripts/controls.gd:65-80`), `MultiMesh` batching (`PBD/maps/pb_kit.gd:264-280` -> Unity GPU
    instancing), `Label3D` LEDs (`scripts/world_buttons.gd:216`), `physics_material_override` friction
    swaps (`PB:1352-1354`, `PBD/pb_map.gd:102-106`).
16. **The mode is a script attached to the game, not a scene.** It reads `game.inputs`, `game.entities`,
    `game.rig`, `game.hud`, `game.spawn`, `game.fx`, `game.announce`, `game.despawn` and is instantiated
    per peer with the same script on server and clients (`PB:1`, `scripts/game.gd:203-227`). The Unity
    port needs the mode-interface equivalent (the port plan's "core interfaces" item) before any of this
    translates.
17. **Easy parts** (for balance): no joints, no vehicles, no ragdolls, no animation graphs beyond the
    character's idle/crouch overrides (`PB:2458-2465`); the weapon table, spread formula, damage
    falloff, capsule math, rewind ring and bot brain are plain data/logic that port mechanically
    (`PBD/guns.gd`, `WF`, `PBD/pb_bots.gd`); the labs are a ready-made test suite to translate first
    (`docs/designs/unity_port_plan.md`, "The labs are the specification").