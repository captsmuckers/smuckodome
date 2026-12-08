> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every file:line citation below was read
> against the code at draft time. Verify before relying on a detail.

# Neighbor Siege (`siege`) — Unity Port Notes

## Summary

Two teams (RED on -x, BLUE on +x; `scripts/modes/neighbor_siege.gd:135-137`) face each other across one tall
fence in a 42x24 m strip of two back yards (`neighbor_siege.gd:252`). Each yard holds one brick **TOWER**
(1.3x2.2x1.3 m, 100 HP; `neighbor_siege.gd:41-44`) set off to one side, a seesaw **catapult** near the fence,
and a hut of snap-on fort pieces around the tower.

What the players do:

- **BUILD phase (first 20 s, `neighbor_siege.gd:19`):** carry fort pieces (box, door, plank, sandbag, bin,
  mattress; `neighbor_siege.gd:588-599`) from the kit lying round the tower to your own tower and press Use
  (or just drop them there): each snaps into the next free of 8 slots (roofs first, then walls;
  `neighbor_siege.gd:68-69`, `_snap` `neighbor_siege.gd:689-713`). Snapped pieces stay frozen until a shot
  knocks them loose; grabbing one pulls it off again (`neighbor_siege.gd:794-809`).
- **SIEGE phase:** one GUNNER per catapult takes the post (world button "MAN IT", `neighbor_siege.gd:275-277`,
  `on_button` `neighbor_siege.gd:434-441`). The stick slides a landing ring anywhere in the enemy yard
  (`neighbor_siege.gd:1035-1037`), Jump or the throw button fires (`neighbor_siege.gd:997-1000`). The bucket
  reloads itself from the team's junk pile (`neighbor_siege.gd:1105-1123`); teammates hand-load special ammo
  with Use (`neighbor_siege.gd:770-790`). People can never be fired (`neighbor_siege.gd:971-972`).
- **Damage:** anything of the enemy's that reaches your tower at >= 4 m/s takes `mass x speed x 0.05` HP
  (min 2, max 30; `neighbor_siege.gd:45-48`, `_tower_tick` `neighbor_siege.gd:1386-1423`). Hut pieces in the
  way soak the hit (25% bleeds through, `HUT_BLEED` `neighbor_siege.gd:51`, `_fort_hits`
  `neighbor_siege.gd:1145-1162`).
- **Economy:** team allowance from time, deliveries, damage dealt/taken, catches and lid blocks
  (`neighbor_siege.gd:52-58`, `_money_tick` `neighbor_siege.gd:1312-1320`, `_damage` `neighbor_siege.gd:1446-1447`).
  The SHOP counter sells one-shot specials (watermelon $10, bowling ball $20, wind-up robot $25, THE TOILET
  $50; `neighbor_siege.gd:71-76`) dropped straight into the bucket; the UPGRADES counter sells team upgrades
  (BRICK PATCH +15 HP up to 3x, QUICK RELOAD 4 s -> 2.5 s, SPIKED JUNK +50% damage; `neighbor_siege.gd:79-88`).
  The BRACE plunger restores every hut piece, 40 s team cooldown (`neighbor_siege.gd:54`, `_brace`
  `neighbor_siege.gd:1478-1494`).
- **No crossing:** a 14 m player-only invisible wall stands over the fence (`BARRIER_H` `neighbor_siege.gd:32`,
  built `neighbor_siege.gd:258`), and anyone who ends up in the other yard anyway is respawned at home
  (`HOME_X` `neighbor_siege.gd:33`, `_home_tick` `neighbor_siege.gd:1526-1538`).

**Win condition:** the tower reduced to 0 HP loses on the spot (`_tower_down` `neighbor_siege.gd:1457-1473`);
at the bell (default 180 s, `ROUND_TIME` `neighbor_siege.gd:20`) the tower with more HP wins, equal HP is a
draw (`results_text` `neighbor_siege.gd:1864-1881`). One round per match — there is no best-of. 2-16 players
(`scripts/modes/lobby.gd:26`).

---

## Files

| File | Role |
|------|------|
| `scripts/modes/neighbor_siege.gd` (3200 lines) | The entire mode. Extends `res://scripts/modes/mode.gd` (`neighbor_siege.gd:1`). Contains constants, state, geometry helpers, world building, world-button handlers, catapult/ammo/fort logic, tower damage, economy, client-side arcs/ghosts/HP bars/UI, all ~20 lab scenarios, and the bot AI. |
| `scripts/modes/mode.gd` | Base class: `time_left` countdown (`mode.gd:83-85`), `is_over` (`mode.gd:88-89`), `respawn` (`mode.gd:207-216`), `wall_in` (`mode.gd:227-246`), `reset_prop` (`mode.gd:276-281`), team helpers `team_of`/`team_spawn_data`/`team_players` (`mode.gd:623-659`), `award`/`note_all` (`mode.gd:359`, `388`), `setting()` pre-match settings (`mode.gd:107-112`), lab plumbing `lab_m`/`lab_report` (`mode.gd:694-731`), the `buttons` world-buttons node (`mode.gd:813-818`) and `wb_pre`/`wb_post` input masking (`mode.gd:826-844`). |
| `scripts/game.gd` | Server/client core: mode registry (`game.gd:39`), entity spawn/despawn + snapshots (`game.gd:240-296`, `718-800`), input RPCs (`game.gd:690-706`), fx/sfx/announce/results RPCs (`game.gd:1073-1180`), the physics-tick loop that calls `mode.server_tick` (`game.gd:355-422`), `finish_match` (`game.gd:427-438`). |
| `scripts/world_buttons.gd` | The aim-and-click world button system every Siege interaction uses (shop, upgrades, MAN IT, BRACE): hover picking on physics layer 23, reach/sight/team/rate checks, input masking, LEDs (`world_buttons.gd:1-56`, `361-494`, `591-667`). |
| `scripts/entities/prop.gd` | `prop` entity (RigidBody3D): fort pieces, ammo, junk. `setup` (`prop.gd:109-195`), puppet interpolation (`prop.gd:198-220`), splat/fragility logic (`prop.gd:225-243`). |
| `scripts/entities/kinematic.gd` | `kinematic` entity (AnimatableBody3D): the catapult arm and turntable. `net_flags` sideband (`kinematic.gd:11`, `39-42`), puppet lerp (`kinematic.gd:52-57`). |
| `scripts/entities/player.gd` | Player entity (RigidBody3D capsule): grab/carry (`player.gd:511-555`), `knock` (`player.gd:296-298`), `on_use_held` hook (`player.gd:1973`), `grab_frozen` handling (`player.gd:1445`). |
| `scripts/build.gd` | Construction helpers used by `build_static`: `box` (`build.gd:433`), `cyl` (`build.gd:462`), `model` (`build.gd:284`), `label` (`build.gd:527`), `board` (`build.gd:574`), `banner` (`build.gd:600`), `hint` (`build.gd:616`), `fence_wall` (`build.gd:418`), `surround` (`build.gd:326`), `barrier` (player-only layer-2 wall, `build.gd:705-717`), `add_parts` (multi-part shapes, `build.gd` `add_parts`). |
| `scripts/bot_brain.gd` | Shared bot helpers: `skill` (`bot_brain.gd:24-33`), `reaction` (`bot_brain.gd:35-37`), `aim_error` (`bot_brain.gd:40-43`), `mem` (`bot_brain.gd:46-57`), `driven` (`bot_brain.gd:59-66`), `steer` (`bot_brain.gd:68-112`), `press` (`bot_brain.gd:130-141`). |
| `scripts/ui/theme.gd` | `UI.bold()` font for the mode's client UI (`neighbor_siege.gd:2785`, `2824`; `theme.gd:17`). |
| `scripts/intros.gd` | The how-to-play card for `siege` (`intros.gd:129-141`). |
| `scripts/mode_settings_lab.gd` | `siege_settings` lab: sets `round_time` 120 and checks the clock (`mode_settings_lab.gd:17`, probe `:100-101`). |
| `lab.sh` (repo root) | Lab runner: `siege|siege_*` map to mode `siege` (`lab.sh:24`), `unstuck_siege` (`lab.sh:54`), `team_id_siege` (`lab.sh:70`), `walls_siege` (`lab.sh:74`), `siege_settings` (`lab.sh:87`), `bots_siege` (`lab.sh:9`); runs `godot --headless ... --mode=siege --lab=<name>` (`lab.sh:93`). |
| `tools/test_changed.sh` | Changes to `neighbor_siege.gd` trigger the siege labs + wall audit + net smoke (`test_changed.sh:132`). |
| Docs (not code) | `DESIGN.md:171-190` (design + tuning history), `docs/briefs/PADS_AUDIT.md:181-224` (the pads -> world-buttons conversion), `docs/designs/bots.md:72,78,91` (bot lab results). |

There are **no** `neighbor_siege/` helper folders and no other files named after the mode: everything lives
in the single 3200-line file. It preloads only `scripts/ui/theme.gd` (`neighbor_siege.gd:2785`) and
`scripts/bot_brain.gd` (`neighbor_siege.gd:3003`); world buttons come in through `mode.gd:807`.

---

## State (server-side variables that matter)

All in `neighbor_siege.gd:90-118` unless noted.

### Per-catapult (`cats[t]`, built at `neighbor_siege.gd:572-573`)
| Key | Meaning |
|-----|---------|
| `arm`, `base` | The catapult arm and turntable, `kinematic` entities spawned in `server_start` (`neighbor_siege.gd:552-569`). |
| `r` | Arm angle in degrees; rests at `REST_R` 17 (`neighbor_siege.gd:27`), swings to `FIRE_R` -28 (`neighbor_siege.gd:28`). |
| `swing` | Seconds left of the 1.8 s fire animation (`neighbor_siege.gd:1070`, `1082-1090`). |
| `cd` | Reload cooldown seconds left (`RELOAD` 4 s or `QUICK_RELOAD` 2.5 s; `neighbor_siege.gd:30`, `87`, `1071`). |
| `aim`, `aim_want` | Turntable yaw offset in degrees from `_base_yaw(t)`; follows `aim_want` at `TURN_SPEED` 90 deg/s (`neighbor_siege.gd:36`, `1092`). |
| `dist` | Landing-ring distance from the pivot, metres (`_aim_at_tgt` `neighbor_siege.gd:948-952`). |
| `tgt` | Landing-ring world position, clamped to the enemy yard (`_clamp_tgt` `neighbor_siege.gd:179-181`: 2.5-19.5 m from the fence, +/-10.5 m sideways; `neighbor_siege.gd:37-39`). |
| `gunner` | Peer id manning the catapult, 0 = free (`on_button` `neighbor_siege.gd:434-441`). |
| `yaw_prev` | Last tick's yaw, so the turntable can carry the bucket's contents round (`neighbor_siege.gd:1094-1102`). |
| `load_t` | Auto-reload timer (0.5 s cadence; `neighbor_siege.gd:1106-1123`). |
| `pull` | (added dynamically, `neighbor_siege.gd:440`) seconds of "pulled onto the post" grace after MAN IT from up to 3 m (`neighbor_siege.gd:1022-1025`). |

### Match state
| Variable | Line | Meaning |
|----------|------|---------|
| `hp` | 91 | `[TOWER_HP, TOWER_HP]` = 100 each (`neighbor_siege.gd:44`). |
| `slots` | 92 | `[team][slot]` -> snapped fort piece or null (8 slots, `SLOTS` `neighbor_siege.gd:68-69`). |
| `owned` | 93 | Per team: upgrade id -> true (`patch` counts 1..3). |
| `brace_cd` | 94 | Per team BRACE cooldown seconds (`BRACE_CD` 40, `neighbor_siege.gd:54`). |
| `_tower_col` | 95 | The tower's collider; `collision_layer = 0` when the tower falls (`neighbor_siege.gd:1460`, client mirror `1669-1670`). |
| `_vmem` | 96 | `eid -> velocity last tick`, for tower hit speed (the hit has already slowed the body; `neighbor_siege.gd:1402-1410`). |
| `money` | 97 | Per team allowance (`INCOME` 0.75/s, `BUILD_INCOME` 0.25/s, `neighbor_siege.gd:56-57`). |
| `_build_t` | 98 | Build-phase seconds left (starts at `BUILD_TIME` 20; `neighbor_siege.gd:19`, `1506-1509`). |
| `_clock` | 99 | Round play time in seconds. |
| `_prev_b` | 100 | `peer -> last button bitmask`, for press edges (`neighbor_siege.gd:991-992`). |
| `_raw` | 101 | `peer -> {m, b}` input read before the gunner's input was pinned (`neighbor_siege.gd:978-984`). |
| `_held_prev` | 102 | `peer -> what they held last tick` (drop-by-tower snapping; `neighbor_siege.gd:794-809`). |
| `_junk_t` | 103 | Per team junk-pile refill timer (`JUNK_EVERY` 6 s, `AMMO_CAP` 10; `neighbor_siege.gd:59-60`). |
| `_winner` | 104 | Winning team, -1 while playing. |
| `_flying` | 105 | `[body, launch time, team]` for everything airborne (`neighbor_siege.gd:1064`, `1127-1142`). |
| `_shot_id` | 106 | Shot counter; stamped on launched bodies as meta `live` (`neighbor_siege.gd:1055`, `1060`). |
| Awards | 108-118 | `damage`, `braces`, `snaps`, `wrecks`, `rips`, `shots`, `catches`, `blocks`, `spenders`, `robot_dmg`, `sent_home` — peer -> count/amount, shown by `results_text` (`neighbor_siege.gd:1883-1891`). |

### Entity meta (the mode's real state carrier on bodies)
- `fort` = team (`neighbor_siege.gd:608`), `ammo` = team (`neighbor_siege.gd:845`), `slot` = `[team, k]` (`neighbor_siege.gd:706`), `hp` = hits a snapped piece can take (`neighbor_siege.gd:708`, `717-718`), `grab_frozen` (`neighbor_siege.gd:707`), `shield` (trash-can lid; `neighbor_siege.gd:610`), `boom` = special kind (`neighbor_siege.gd:849`), `live` = shot id (`neighbor_siege.gd:1060`), `live_team` (`neighbor_siege.gd:1061`), `last_toucher` = peer (`neighbor_siege.gd:1059`), `robot` = seconds marched (`neighbor_siege.gd:847`), `robot_team` (`neighbor_siege.gd:1186`), `tower_t` = last tower-hit clock (`neighbor_siege.gd:1418`), `bonk_t` (`neighbor_siege.gd:1357`), `hit` = already-hit piece eids per shot (`neighbor_siege.gd:1151-1162`).

---

## Flow

### Setup (every peer)
1. **`build_static()`** (`neighbor_siege.gd:248-319`):
   - Server: `time_left = setting("round_time")` (`neighbor_siege.gd:250`; pre-match choices 120/180/300, default 180, `neighbor_siege.gd:240-245`).
   - Hard player-only walls round the whole map via `wall_in(Vector3(-21,-3,-12), Vector3(21,0,12))` (`neighbor_siege.gd:251`, `mode.gd:227-246`).
   - Grass ground box 42x1x24 (`neighbor_siege.gd:252`); the fence (2 m box + 13 posts) and the 14 m player-only `Build.barrier` over it (`neighbor_siege.gd:254-258`); low 0.8 m yard-edge fences you can fall over (`neighbor_siege.gd:259-263`).
   - Per team: yard banner, "BUCKET" hint, the gunner post with wheel + **MAN IT** world button + LED + "GUNNER" hint (`neighbor_siege.gd:265-281`), the BRACE plunger button (`_build_brace` `neighbor_siege.gd:400-413`), the tower (brick box, team band, battlements, door, flag; `_tower_col[t]` is its collider) plus hidden rubble and hut posts (`neighbor_siege.gd:283-307`), the UPGRADES and SHOP counters (`_build_counter` `neighbor_siege.gd:336-395`) with their boards (`neighbor_siege.gd:308-312`).
   - Kenney neighbourhood scenery, visual only (`Build.surround` `neighbor_siege.gd:314`).
   - Clients only (`not Net.dedicated`): trajectory arcs (`_build_arcs` `neighbor_siege.gd:1565-1596`), slot ghost outlines (`_build_ghosts` `neighbor_siege.gd:1600-1624`), floating tower HP bars (`_build_bars` `neighbor_siege.gd:1628-1651`), the client UI (`_build_ui` `neighbor_siege.gd:2838-2916`).

### `server_start()` (`neighbor_siege.gd:549-583`)
2. Per team: spawn the catapult **arm** (7-part kinematic entity, `neighbor_siege.gd:552-560`) with
   `sync_to_physics = false` so teleporting it never sweeps people (`neighbor_siege.gd:561`), and the
   **turntable base** (4-part, no colliders, `neighbor_siege.gd:564-569`). Create the `cats[t]` entry, aim at
   a default target 12 m into the enemy yard (`neighbor_siege.gd:571-576`), reset `slots[t]` to 8 nulls,
   lay the 13-piece fort kit round the tower (`KIT` `neighbor_siege.gd:615-617`, `_fort_kit`
   `neighbor_siege.gd:620-623`), and drop 5 pieces of junk ammo per team (`neighbor_siege.gd:581-582`).
3. `_sync_flags()` (`neighbor_siege.gd:583`, `1369-1379`) so clients see the initial state.

### Per-tick (`server_tick`, `neighbor_siege.gd:1499-1522`), 60 Hz on the server
Order of operations:
1. `super.server_tick(dt)` — decrements `time_left` (`mode.gd:83-85`).
2. `_clock += dt`; `_home_tick()` — send anyone over the fence home (`neighbor_siege.gd:1526-1538`).
3. `_lab_siege(dt)` — lab scenarios only (`neighbor_siege.gd:1933-1971`).
4. If `_winner >= 0`, stop (the match is decided; `game.gd:386-387` ends it).
5. Build countdown: `_build_t -= dt`; at 0 announce "SIEGE!" (`neighbor_siege.gd:1506-1509`).
6. `_input_tick(dt)` — press edges: Use (bit 8) with nothing held gets the gunner off the post
   (`neighbor_siege.gd:995-996`, `1007-1013`); Jump (1) or slap (4) fires if you're the gunner
   (`neighbor_siege.gd:997-1000`); then `_gun_tick` per team (`neighbor_siege.gd:1017-1041`).
7. `_cat_tick(t, dt)` per team — cooldowns, arm swing animation, turntable follow (carrying the bucket round),
   transforms, auto-reload from the junk pile (`neighbor_siege.gd:1078-1123`).
8. `_hands_tick()` — grabbing a snapped piece pulls it off; dropping a fort piece by your tower snaps it on
   (`neighbor_siege.gd:794-809`).
9. `_tower_tick()` — sphere query round each tower, damage from enemy stuff at speed (`neighbor_siege.gd:1386-1423`).
10. `_flight_tick()` — landings, fort hits, catch/defend (`neighbor_siege.gd:1127-1142`).
11. `_robot_tick(dt)` — wind-up robots march and bonk (`neighbor_siege.gd:1328-1361`).
12. `_money_tick(dt)` — income + junk pile top-up (`neighbor_siege.gd:1312-1320`).
13. BRACE cooldowns down; `_sync_flags()`; `_led_tick()` every 15 physics frames (`neighbor_siege.gd:1518-1522`).

### Firing (`_fire`, `neighbor_siege.gd:1044-1075`)
Blocked during the build (flashes "BUILD n" on that gunner's LED only, `neighbor_siege.gd:1046-1049`);
needs `cd <= 0` and `swing <= 0`. Everything in the bucket (sphere query r 0.95 at the bucket, excluding
players and held things; `neighbor_siege.gd:960-974`) gets `last_toucher`, `live`, `live_team`, zero linear
damp (`DAMP_MODE_REPLACE`), a per-body ballistic velocity aimed at the ring (`_vel_to`
`neighbor_siege.gd:196-203`, 55 deg launch angle, no drag), random spin, and joins `_flying`. `swing = 1.8`,
`cd = 2.5 if QUICK_RELOAD else 4.0`, the arm's collision layer goes to 0 so it doesn't bat the payload
(`neighbor_siege.gd:1070-1072`, restored at 35% of the swing, `neighbor_siege.gd:1089-1090`). Empty bucket:
announce (`neighbor_siege.gd:1074-1075`).

### Flight, landing, defence
- `_flight_tick` (`neighbor_siege.gd:1127-1142`): a body lands when older than 0.5 s and (slower than 3 m/s
  or older than 6 s). After 0.3 s airborne it checks fort hits and defences each tick.
- `_fort_hits` (`neighbor_siege.gd:1145-1162`): sphere query r 0.55; each snapped piece hit takes a hit
  (`_hit_piece` `neighbor_siege.gd:739-748`: 2 hits, mattress 3, then `_unslot` with push `v*0.35 + up*2`);
  the first hut hit of a shot also bleeds 25% of the tower damage.
- `_landed` (`neighbor_siege.gd:1177-1192`): restore damping, remove `live`, pay the delivery
  (`DELIVERY` $1, x2 for a player — defensive, players never fly), and flip a landed junk piece's `ammo`
  meta to whichever yard it landed in (`neighbor_siege.gd:1190-1192`).
- `_defend` (`neighbor_siege.gd:1197-1247`): a defender holding a trash-can lid (`_shielded`
  `neighbor_siege.gd:937-938`) bats incoming junk away (bounce 0.45, +$2, "BLOCKED!"); any defender holding
  Grab within `CATCH_R` 1.2 m and facing the shot (`CATCH_FACE` 0.5 = 60 deg, `neighbor_siege.gd:21-22`,
  `1220-1221`) catches it (+$3, "CAUGHT!") — a special bursts in your hands instead (bowling: knock 1.6 s +
  impulse; melon/toilet: `_burst`; `neighbor_siege.gd:1222-1236`).
- `_burst` (`neighbor_siege.gd:889-933`): sphere query (melon r 1.6 push 5; toilet r 4.5 push 10, smashes
  huts within 4 m and splashes +12 HP on a tower within 4 m, `TOILET_DMG` `neighbor_siege.gd:50`); knocks
  players over (`b.knock(knock_t)` + impulse) and shoves props.
- `_ammo_contact` (`neighbor_siege.gd:857-886`): specials go off on contact when they were launched
  (`live`) or thrown (`was_held`, no grabbers) and moving >= 4 m/s; bowling smashes huts within 1 m
  ("STRIKE!"); the toilet survives its burst, the others despawn.

### Towers
- `_tower_tick` (`neighbor_siege.gd:1386-1423`): sphere query r 3.4 (mask: layer 1) round each standing
  tower; skip frozen/players/dead; `_roll_off` slides slow junk off the sloped roof
  (`neighbor_siege.gd:1427-1435`); AABB-ish reach test (`_reach` `neighbor_siege.gd:1166-1174`); speed is
  `max(this tick, last tick)` via `_vmem`; needs >= `MIN_HIT_V` 4 m/s and 0.8 s since that body last hit
  this tower; only the enemy team's stuff counts (by `live_team` or the toucher's team); damage
  `clamp(mass*speed*DMG_K, MIN_DMG, MAX_DMG)` -> `_damage`.
- `_damage` (`neighbor_siege.gd:1439-1454`): x1.5 if the attacker's team owns SPIKED JUNK; capped at current
  HP; money `PAY_PER_HP` 0.3 to the attacker's team and `PITY_PER_HP` 0.1 to the defender; "BIG HIT!"
  announce at >= 12; 0 HP -> `_tower_down`.
- `_tower_down` (`neighbor_siege.gd:1457-1473`): `_winner = 1-t`, tower collider off, boom+poof, whole hut
  unslotted, "X's TOWER IS DOWN! Y WINS!" announce.

### Match end
- `is_over()` (`neighbor_siege.gd:1849-1852`): labs never self-end; otherwise `_winner >= 0` or
  `time_left == 0`. `game.gd:386-387` then calls `finish_match()` (`game.gd:427-438`): results text +
  awards + pay + results card (`_c_card`, reliable).
- `results_text()` (`neighbor_siege.gd:1864-1892`): at the bell the winner is the higher `ceili(hp)`;
  equal is "A DRAW"; then the nine awards (`neighbor_siege.gd:1883-1891`).
- Falling below `kill_y = -6` respawns the player (`neighbor_siege.gd:127`, `on_player_fell`
  `neighbor_siege.gd:1541-1542`, `game.gd:599-605`).

---

## Networking

**The mode defines no `@rpc` functions of its own** (verified: no `@rpc` in `neighbor_siege.gd`). Everything
runs over the shared infrastructure. Direction/reliability as declared in the RPC annotations:

### Server -> clients (authority)
| RPC | Reliability | Carries | Where |
|-----|-------------|---------|-------|
| `_c_spawn(id, kind, xf, data)` | reliable | Entity spawn: eid, kind (`"prop"`/`"kinematic"`/`"player"`), Transform3D, data dict (fort/ammo definitions, catapult parts) | `game.gd:250-252` (sent by `spawn()` `game.gd:240-248`) |
| `_c_despawn(id)` | reliable | Entity eid to remove | `game.gd:289-290` |
| `_c_snap(ids, f, fl)` | unreliable_ordered, channel 1 | 30 Hz bulk snapshot: eids, positions+quats, **net_flags** — the mode's main state channel (see below) | `game.gd:781-782`, sent by `_send_snapshot` `game.gd:718-760` at `SNAP_INTERVAL = 1/30` (`game.gd:47`, `393-396`) |
| `_c_fx(kind, pos, size)` | unreliable | Effect kind (`"poof"`, `"tape"`, `"boom"`, `"splash"`, `"splat"`) + position + size | `game.gd:1080-1084` (from `fx()` `game.gd:1073-1078`) |
| `_c_sfx(event, pos, size, pitch, ui)` | unreliable | Sound event | `game.gd:1102-1106` |
| `_c_announce(text, big)` | reliable | Announcement text (SIEGE!, CAUGHT!, TOWER IS DOWN!, ...) | `game.gd:1126-1130` |
| `_c_hud(h)` | unreliable_ordered, channel 1 | HUD dict at 5 Hz: title, timer, the two tower HP bars (`hud()` `neighbor_siege.gd:1857-1861`) | `game.gd:1177-1180`, `397-422` |
| `_c_results(text)` / `_c_card(d)` | reliable | Results text / results card at match end | `game.gd:1154-1158`, `1171-1175` |
| `_c_board(text)` | reliable | Scoreboard Label3D (lobby only; unused here) | `game.gd:1138-1146` |

### Clients -> server (any_peer)
| RPC | Reliability | Carries | Where |
|-----|-------------|---------|-------|
| `_s_input(m, r, aim, b)` (legacy) | unreliable_ordered, channel 1 | Move vector, raw stick, aim, button bitmask | `game.gd:690-695` |
| `_s_input_ex(m, r, aim, b, o, pc, d)` | unreliable_ordered, channel 1 | Same + camera origin `o`, press counters `pc` (grab/use nibbles), client-timed press lengths `gd`/`td` | `game.gd:697-706` |
| `s_press(tid, bid)` (WorldButtons) | reliable | "I pressed the button I'm aiming at" | `world_buttons.gd:591-596` |
| `s_hover(key)` | reliable | What the client's crosshair aims at (button key) | `world_buttons.gd:599-602` |
| `s_hello()` | reliable | Late-join handshake: ask for all LED texts | `world_buttons.gd:605-608` |

### WorldButtons server -> clients (authority, all reliable)
| RPC | Carries | Where |
|-----|---------|-------|
| `_c_press(key, pid)` | Button pressed (dip animation + click sound; skipped for the presser who predicted it) | `world_buttons.gd:641-647` |
| `_c_nope(key, why)` | Refusal clunk for one player | `world_buttons.gd:649-654` |
| `_c_led(key, text, col)` | An LED's text change | `world_buttons.gd:656-658` |
| `_c_leds(d)` | All LED texts, to a late joiner | `world_buttons.gd:661-663` |
| `_c_flash(key, text, secs, col)` | A short refusal/buy flash on one player's LED | `world_buttons.gd:667-674` |

### The net_flags sideband (important)
Clients cannot see server state, so the mode packs it into the two kinematic catapult entities' `net_flags`
integers, which ride along in every `_c_snap` (`_sync_flags` `neighbor_siege.gd:1369-1379`, documented
`neighbor_siege.gd:1364-1368`):
- **Turntable base:** bit 5 build-locked, bit 6 reloading, bit 7 gunner seated, bits 8-17 allowance (0-999),
  bits 18-25 tower HP rounded up (0-255), bit 26 QUICK RELOAD, bit 27 SPIKED JUNK, bit 28 BRACE ready,
  bits 29-30 patches bought.
- **Arm:** bits 1-15 range in decimetres (0-32767), bits 16-21 build seconds left. (Bit 0 stays clear: it
  tints kinematics yellow; `kinematic.gd:3`, `60-65`.)

Clients decode these everywhere: button lighting (`button_lit` `neighbor_siege.gd:467-483`), LED text
(`led_text` `neighbor_siege.gd:496-522`), HP bars (`_bar_tick` `neighbor_siege.gd:1655-1670`), prompts
(`prompt_for` `neighbor_siege.gd:1818-1846`), the HUD money/upgrade chips and phase label (`_ui_tick`
`neighbor_siege.gd:2941-2993`), the arc state label (`_process` `neighbor_siege.gd:1767-1774`). The client
finds the two entities by position (`_cl_find` `neighbor_siege.gd:1674-1688`) and reads the turntable yaw
from its basis (`_cl_yaw` `neighbor_siege.gd:1696-1701`).

### Input masking (world buttons)
A `{grab}`/`{use}` press that starts while aiming at a button in reach belongs to the button: `filter()`
strips those bits (and their press-counter nibbles) out of `game.inputs` before player.gd and the mode read
them (`world_buttons.gd:380-421`), run from `mode.wb_pre`/`wb_post` (`mode.gd:826-844`, called at
`game.gd:368`, `380`). So a click on MAN IT never grabs the fort piece lying in front of it (lab-checked:
`neighbor_siege.gd:2568-2602`).

### Late joiners
`spawn_log` (`game.gd:55`) replays every entity to a peer that joins mid-match (`spawn_player`
`game.gd:301`); LED texts arrive via `s_hello` -> `_c_leds`.

---

## Physics and entities used

### Bodies and shapes
- **Players** (`player.gd`): RigidBody3D, capsule r 0.38 h 1.7, mass 60, friction 0.8,
  `collision_mask = 3` (layer 1 + the layer-2 player-only barriers; `player.gd:242-265`).
- **Fort pieces** (`FORT` `neighbor_siege.gd:588-599`): `prop` entities (RigidBody3D; `prop.gd:1`). Box
  0.9^3 3 kg (box, model `furniture/cardboardBoxClosed`), 0.75x0.32x0.45 25 kg friction 1.0 (sandbag),
  2.4x0.12x0.4 10 kg (plank), 2.0x0.08x0.9 16 kg (door), cylinder r 0.35 h 0.9 8 kg (bin,
  `furniture/trashcan`), multi-part lid 2 kg `shield: true` (`neighbor_siege.gd:594-597`), 1.0x0.3x2.0 18 kg
  bounce 0.9 (mattress, `furniture/bedSingle`). All get `fragility = 0.0` (unbreakable; `neighbor_siege.gd:604`).
- **Ammo** (`AMMO` `neighbor_siege.gd:814-833`): cinder block 0.45x0.22x0.22 15 kg; tire cylinder r 0.35
  h 0.25 9 kg bounce 0.5 (`car/debris-tire`); flamingo multi-part 2 kg; recliner 0.9^3 30 kg
  (`furniture/loungeChair`); watermelon sphere r 0.26 6 kg `boom: melon` (`food/watermelon`); bowling ball
  sphere r 0.2 12 kg `boom: bowling`; wind-up robot multi-part 6 kg friction 0.4 `lock_tilt` (angular
  x/z locked; `prop.gd:127-129`) `robot: true`; THE TOILET 0.7x0.8x0.9 30 kg `boom: toilet`
  (`furniture/toilet`). `fragility = 0.0`, `ammo = true` (`neighbor_siege.gd:839-840`).
- **Catapult arm + turntable** (`kinematic` entities, AnimatableBody3D; `kinematic.gd:1`): the arm is a
  7-part multi-box (`neighbor_siege.gd:552-560`), the turntable a 4-part visual-only frame (`nocol: true`,
  `neighbor_siege.gd:564-569`). Both `sync_to_physics = false` (`neighbor_siege.gd:561`, `570`) — they are
  teleported every tick (`neighbor_siege.gd:1103-1104`), and a sweeping kinematic would swat people.
- **Tower**: `Build.box` static body (layer 1) (`neighbor_siege.gd:288`); collider switched off on fall
  (`neighbor_siege.gd:1460`). Hut posts are visual boxes (`neighbor_siege.gd:305-307`).
- **Fence / walls**: fence is static boxes (`neighbor_siege.gd:255-257`); the no-crossing wall is
  `Build.barrier` — StaticBody3D on **layer 2**, mask 0, so only players (mask 3) are stopped, junk flies
  over (`build.gd:704-717`, `neighbor_siege.gd:258`). `wall_in` adds four more layer-2 barriers 45 m tall
  round the map (`neighbor_siege.gd:251`, `mode.gd:227-246`).

### No joints, no vehicles
The mode uses no joints at all (`game.untape` exists for tape joints, `game.gd:999-1008`, and is called to
*remove* tape from snapped/loaded pieces, `neighbor_siege.gd:697`, `783`, `1058`; `allow_tape = true` is set
only so Use-while-holding reaches `on_use_held`, `neighbor_siege.gd:128`). No vehicles are given or used.

### Manual physics queries (the mode's collision style)
Everything dynamic is resolved with sphere queries, not collision signals (except specials):
- `_burst` splash: `PhysicsShapeQueryParameters3D` + `SphereShape3D` r 1.6/4.5, `intersect_shape(q, 48)`
  (`neighbor_siege.gd:907-914`).
- `_bucket` contents: sphere r 0.95 at the bucket, `intersect_shape(q, 32)` (`neighbor_siege.gd:960-967`).
- `_fort_hits`: sphere r 0.55 round the flying body, `intersect_shape(q, 8)` (`neighbor_siege.gd:1146-1152`).
- `_tower_tick`: sphere r 3.4 with `collision_mask = 1`, `intersect_shape(q, 48)` (`neighbor_siege.gd:1392-1398`).
- World-button sight lines: `PhysicsRayQueryParameters3D` from the head (EYE 0.65 above centre), mask 1,
  players excluded (`world_buttons.gd:497-511`).
- Special ammo additionally uses `contact_monitor` + `body_entered` (`neighbor_siege.gd:850-852` ->
  `_ammo_contact`).

### Ballistics
- `_vel_to(from, target)` (`neighbor_siege.gd:196-203`): closed-form launch speed at `LAUNCH_ANGLE` 55 deg,
  no drag, using project gravity `_g()` read from `ProjectSettings.get_setting("physics/3d/default_gravity")`
  (`neighbor_siege.gd:206-207`).
- `_shot(t, yaw, dist)` (`neighbor_siege.gd:186-192`): deterministic `[start, velocity, landing, flight time]`
  so every peer draws the arc exactly where the junk goes (comment `neighbor_siege.gd:184-185`).
- In flight: `linear_damp_mode = DAMP_MODE_REPLACE`, `linear_damp = 0` (`neighbor_siege.gd:1062-1063`);
  on landing damping is restored (`neighbor_siege.gd:1178-1179`).
- The turntable carries the bucket's contents round when it turns: positions and bases rotated about the
  pivot (`neighbor_siege.gd:1094-1102`).
- `_roll_off` (`neighbor_siege.gd:1427-1435`): scripted — slow junk resting on the roof gets a direct
  velocity `(0, 1.5, +/-3)` so it slides off (not physics).
- Robots (`_robot_tick` `neighbor_siege.gd:1328-1361`): self-righting torque, march force
  `(dir*1.3 - hv) * 8 * mass` via `apply_central_force`, yaw steering by `signed_angle_to`, bonk every 0.8 s
  within `TOWER_W*0.5 + 0.55` of the tower (`ROBOT_DMG` 1.0, `ROBOT_WIND` 20 s, `neighbor_siege.gd:49`,
  `1325`).

### Snap / freeze behaviour
`_snap` (`neighbor_siege.gd:689-713`): teleport first, then `freeze_mode = FREEZE_MODE_STATIC`, `freeze =
true`, zero velocities — "a kinematic freeze would sweep it into the slot and swat people"
(`neighbor_siege.gd:698`). Meta `grab_frozen` lets players still grab it (that pulls it off;
`player.gd:1445` skips frozen bodies unless `grab_frozen`). `_unslot` (`neighbor_siege.gd:722-734`) unfreezes
with a push capped at 9 m/s and random spin.

### Puppet interpolation (clients)
Props and players are frozen kinematic puppets lerped toward snapshots with `a = 1 - exp(-18*dt)`
(`prop.gd:217-220`, `player.gd:305-308`); kinematics use `1 - exp(-20*dt)` (`kinematic.gd:52-57`). Snapshot
jumps over 8 m count as teleports (`SNAP_JUMP` `game.gd:778`, `790-794`).

---

## Player input used

Button bitmask (documented at `game.gd:610-613`): 1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake,
64 rotate, 128 reload, 256 crouch.

| Input | Where used | What it does |
|-------|-----------|--------------|
| `m` (move stick) | `neighbor_siege.gd:1035-1037` | Gunner: slides the landing ring (camera-relative, `AIM_SPEED` 10 m/s, clamped to the enemy yard). Everyone: walk (player.gd). |
| `a` (aim) | `neighbor_siege.gd:1220-1221` | Catch facing test (`aim_flat` vs the shot's origin); world-button hover is aimed with the crosshair (client-side ray). |
| 1 (jump) | `neighbor_siege.gd:997` | **Fires** the catapult when you're the gunner (review 3.7 N1: "the throw button fires; jump still does too"). Cleared from the gunner's masked input so it doesn't hop you off the post (`neighbor_siege.gd:1034`). |
| 4 (slap/throw) | `neighbor_siege.gd:997` | Also fires the gunner; otherwise throws held junk (player.gd). |
| 2 (grab, hold) | `neighbor_siege.gd:1222`, `1237` | Hold as enemy junk arrives to catch it (within 1.2 m, facing it). Also carries (`player.gd:511-555`); grabbing a snapped piece pulls it off (`neighbor_siege.gd:799-804`). |
| 8 (use) | `neighbor_siege.gd:995-996`, `770-790` | Gunner: get off the post (`_use_pressed` `neighbor_siege.gd:1007-1013`). Holding: load into the bucket (within 2.6 m of it) or snap onto the tower (within `SNAP_R` 2.8 m) via `on_use_held` (`player.gd:1973`). |
| `{grab}`/`{use}` click on a world button | `world_buttons.gd:52` (`MASK = 2|8`) | Presses MAN IT / BUY / BRACE. The press is masked out of the input stream while aimed at a button (`world_buttons.gd:382-421`). |
| 16 (sprint) | not used by the mode (player.gd generic) | — |
| 32/64/128/256 | not used | — |

Gunner input pinning (`_gun_tick` `neighbor_siege.gd:1029-1041`): while seated, the server rewrites the
gunner's input dict — `m` zeroed, jump bit cleared, `_gun` flag set — and pins the body to the post
(velocity toward the seat, capped 6 m/s; `facing = _f(t)`). `_read` (`neighbor_siege.gd:978-984`) returns
the raw copy saved before pinning, so the gunner's own stick still steers the ring. The gunner is dropped
if knocked, holding something, in a vehicle, or more than 1.8 m from the post (3.6 m during the MAN IT
pull; `neighbor_siege.gd:1024-1028`).

Prompts (`prompt_for` `neighbor_siege.gd:1818-1846`): "{use} load" by the bucket, "{use} snap on" /
"carry to TOWER" with a fort piece, "carry to BUCKET {slap} throw" with ammo, "SHIELD UP" with the lid,
"{aim} aim {jump} FIRE {use} get off" at your post, "{slap} knock gunner off" at an enemy post,
"{grab} grab a piece" during the build. The how-to card is `intros.gd:129-141`.

---

## Visuals and audio built

### World (all peers, `build_static` + helpers)
- Grass ground, fence + posts, yard-edge fences, neighbourhood scenery (`Build.surround`
  `neighbor_siege.gd:313-314`; Kenney models under `res://models`, `models.gd:8`).
- Per team: "RED YARD"/"BLUE YARD" banner (`Build.banner` `neighbor_siege.gd:268`), "BUCKET" and "GUNNER"
  hint labels (`neighbor_siege.gd:269`, `281`), gunner post + wheel + MAN IT cap + LED, BRACE plunger
  (hazard-striped box; `neighbor_siege.gd:400-413`), tower with team band/battlements/door/flag, hidden
  rubble pile shown when HP hits 0 (`neighbor_siege.gd:296-303`, `_bar_tick` `neighbor_siege.gd:1667-1668`),
  tower ground paint, hut posts.
- SHOP and UPGRADES counters (`_build_counter` `neighbor_siege.gd:336-395`): slanted console, one BUY
  button per item with an LED (name + price; green/red by affordability, `led_text` `neighbor_siege.gd:496-522`),
  the item itself standing behind (models: `food/watermelon` `neighbor_siege.gd:364`, bowling-ball cylinder
  `:366`, robot box `:368-369`, `furniture/toilet` `:371`, brick stack `:373-374`, reload spool `:376-377`,
  spiked box `:379-381`), and a `Label3D` info card per item (`neighbor_siege.gd:382-395`). Boards:
  "UPGRADES last the whole round", "SHOP drops into your bucket" (`neighbor_siege.gd:310`, `312`).

### Client-only overlays
- Trajectory arc per team: 30 unshaded sphere dots along the predicted parabola + a torus landing ring +
  a state label ("RED READY" / "LOCKED (build)" / "reloading" / "bucket empty"; `_build_arcs`
  `neighbor_siege.gd:1565-1596`, drawn in `_process` `neighbor_siege.gd:1750-1774`).
- Slot ghost outlines round your own tower, hidden when a piece is near (`_build_ghosts`
  `neighbor_siege.gd:1600-1624`, `_ghost_tick` `neighbor_siege.gd:1789-1814`).
- Floating billboarded tower HP bars (team colour, yellow under 30%) + "RED TOWER 78" labels, drawn on top
  (`_build_bars` `neighbor_siege.gd:1628-1651`, `_bar_tick` `neighbor_siege.gd:1655-1670`).
- Client UI (`_build_ui` `neighbor_siege.gd:2838-2916`, `_ui_tick` `neighbor_siege.gd:2941-2993`): money
  and upgrade chips under each HP bar, the phase box ("BUILD YOUR HUT · n s" / "SIEGE · knock their tower
  down"), and the prompt pill with a team+role chip (GUNNER/CARRYING/BUILDER/CREW, `_cl_role`
  `neighbor_siege.gd:2932-2937`). All fed by the net_flags sideband, so it works on every client.
- Gunner camera: `rig.override_xf` high behind the catapult looking over the enemy yard
  (`neighbor_siege.gd:1776-1786`; `camera_rig.gd:29`, `188-197`).

### Effects and sounds
- `game.fx` kinds used: `"poof"` (fires, snaps, hits, blocks, reloads), `"tape"` (snaps, patches, braces),
  `"boom"` + `"splash"` (toilet), `"splat"` (melon) — `neighbor_siege.gd:710`, `734`, `785`, `878`, `895`,
  `904-905`, `1213`, `1264`, `1303`, `1342`, `1359`, `1450`, `1462-1463`, `1489`, `1492`.
- `game.fx` also plays the matching sound on every peer (`game.gd:1073-1078` -> `Audio.at(kind, ...)`):
  `audio/poof` (woosh files), `audio/boom` (explosion files), `audio/splash` (water), `audio/splat` (slime),
  `audio/tape` (card slide) — folders under `res://audio` (`audio.gd:14`, `227-245`).
- World buttons: "click" on press, "clunk" on refusal (`world_buttons.gd:641-654`, `anim` `world_buttons.gd:679-697`;
  `audio/click`, `audio/clunk`).
- Announcements via `game.announce` (HUD text + announce sound): "SIEGE!", "CAUGHT!", "BLOCKED!",
  "STRIKE! ...", "THE TOILET HAS LANDED", "BIG HIT! ...", "BOING! The mattress roof held", "X got sent
  home", "X is ripping up the Y fort!", "X fired an empty bucket! ...", "No AIR MAIL ...", "X's TOWER IS
  DOWN! Y WINS!" (`neighbor_siege.gd:744`, `777`, `789`, `804`, `875`, `906`, `933`, `1075`, `1214`, `1245`,
  `1454`, `1471`, `1509`, `1537`).
- Music: `Audio.music(Audio.Music.set_for(id, mode))` at mode load (`game.gd:231`); siege has no dedicated
  track unless the manifest has one (`music.gd:10-13`).

---

## Bots

The mode has a full bot AI (`bot_input` `neighbor_siege.gd:3006-3032`, documented `neighbor_siege.gd:2996-3002`),
driven server-side by `Bots.drive` (filler bots; `bots.gd:128-141`) and by `Spectator.drive_net_bots`
(`--bot` clients; `spectator.gd:224-234`). Siege is not in `Bots.NATIVE` (`bots.gd:30-31`), so the generic
filler can add bots that use this AI.

Roles (by team order, `BotBrain.driven` `bot_brain.gd:59-66`):
- **Gunner** (first bot on the team, or the only bot): takes MAN IT by walking to the button and pressing it
  (`_bot_gun` `neighbor_siege.gd:3080-3101` via `_bot_press` `neighbor_siege.gd:3036-3060`), then picks an
  aim point on the enemy tower with per-shot skill error (`BotBrain.aim_error(pid, 4.0)`
  `neighbor_siege.gd:3091`, `bot_brain.gd:40-43`), waits a reaction beat (`BotBrain.reaction`
  `neighbor_siege.gd:3092`, `bot_brain.gd:35-37`), steers the ring with the stick, and fires when the ring
  is within 0.4 m, the turntable settled, cooldown done and the bucket loaded (`neighbor_siege.gd:3099-3101`).
- **Shopper** (second bot, or the gunner's mate when the team is small): every 4-8 s picks a buy
  (`_bot_shop_pick` `neighbor_siege.gd:3064-3077`: QUICK RELOAD, then SPIKED JUNK, then a patch when hurt,
  then the most expensive affordable shot, always keeping $5 spare) and walks to the button to press it.
- **Builders** (everyone during BUILD, the rest afterwards): `_bot_build` `neighbor_siege.gd:3146-3191`:
  catch incoming shots first (`_bot_catch` below); carry the nearest loose own fort piece (that no teammate
  carries, and that isn't in the enemy yard) to the tower and press Use to snap it (`b = 2 | press(8)`,
  `neighbor_siege.gd:3155-3158`); BRACE when at least half the hut is gone (`neighbor_siege.gd:3161-3164`);
  hang about between tower and fence when the hut is full.
- **Catching** (`_bot_catch` `neighbor_siege.gd:3107-3143`): predicts each enemy shot's arc 0.8 s ahead in
  0.05 s steps; specials make everyone step away (`neighbor_siege.gd:3131-3132`); bots with skill > 0.5 try
  to catch (80% chance per shot): step under it, face where it comes from, hold Grab within 1.8 m
  (`neighbor_siege.gd:3133-3142`).

Bots read only what a player could see (comment `bot_brain.gd:10-11`). `unstuck_allowed` refuses to unstick
a seated gunner (`neighbor_siege.gd:3196-3200`).

---

## Labs

Runner: `lab.sh` (`lab.sh:24` maps `siege|siege_*` to mode `siege`; `lab.sh:93` runs
`godot --headless --path . --fixed-fps 60 -- --host --port=$LAB_PORT --name=Lab --mode=siege --lab=<name>`
and greps `^LAB` lines). Dispatch: `_lab_siege` `neighbor_siege.gd:1933-1971`; the scenario list is
documented in the comment block `neighbor_siege.gd:1896-1922`. Results print via `lab_report()`
(`mode.gd:721-731`: `LAB <name> <json>` then quit).

| Lab | What it checks | Code |
|-----|----------------|------|
| `siege` | A new player walks to the post, takes MAN IT through the server path, steers the ring onto their tower, fires a cinder block: `time_to_fire`, `land_err`, `tower_dmg` (~9-11). | `_lab_gunner` `neighbor_siege.gd:2062-2123` |
| `siege_solo` | Same with a tire (lighter, less damage). | same, `neighbor_siege.gd:2074` |
| `siege_aim` | Same at the far back corner of the yard: the arc stays honest (`land_err`). | same, `neighbor_siege.gd:2064-2065` |
| `siege_ride` | Host sits in the bucket; a teammate gunner fires: the host is not launched (`rider_flew` false), tower untouched. | `_lab_shot` `neighbor_siege.gd:2127-2213` |
| `siege_load` | Grab a watermelon by the bucket, press Use: it loads (`loaded`), then fires and bursts (`melon_burst`). | same |
| `siege_toilet` | Buy THE TOILET at the SHOP button (server path); a full hut round the tower gets flattened, + splash. | same, `neighbor_siege.gd:2149-2154`, `2180-2191` |
| `siege_fort` | BLUE snaps 3 pieces with Use and drops a 4th (snaps on drop); RED shells with blocks: the hut soaks the first hits (dmg list starts with zeros). | `_lab_fort` `neighbor_siege.gd:2270-2310` |
| `siege_hut` | A full 8-piece hut vs 8 recliners: far less tower damage than bare. | `_lab_hut` `neighbor_siege.gd:2314-2324` |
| `siege_robot` | A wind-up robot dropped in the enemy yard marches and bonks the tower (`first_bonk`, `robot_dmg`). | `_lab_robot` `neighbor_siege.gd:2366-2378` |
| `siege_tower` | Damage table: each ammo kind thrown at the bare tower at 14 m/s; the synced HP (net_flags bits 18-25) matches; the last HP falls, RED wins, collider off. | `_lab_tower` `neighbor_siege.gd:2385-2428` |
| `siege_upgrade` | QUICK RELOAD, SPIKED JUNK, a BRICK PATCH, a refused rebuy, BRACE and a refused second BRACE — all through real button presses. | `_lab_upgrade` `neighbor_siege.gd:2432-2468` |
| `siege_buttons` | Every world button picked from an orbit-camera pose; team/money/owned/taken/cooldown refusals change nothing; MAN IT from 2.5 m pulls you onto the post; a click on the SHOP button never grabs the box in front of it. | `_lab_buttons` `neighbor_siege.gd:2481-2603` |
| `siege_catch` | Grabbing a snapped piece pulls it off (`grab_frozen`); catching works facing the shot, not facing away; a caught melon bursts and knocks the catcher. | `_lab_catch` `neighbor_siege.gd:1980-2025` |
| `siege_home` | Three ways into the enemy yard (sprinting, flung at the fence, dropped mid-air): each ends back home fast (`back_s`), tower untouched. | `_lab_home` `neighbor_siege.gd:2328-2363` |
| `siege_1v1` / `siege_3v3` | Scripted teams build, fire (with aim wobble), rebuild, BRACE, shop and upgrade until a tower falls or the bell. | `_lab_match` `neighbor_siege.gd:2652-2732` |
| `siege_bots` | 3v3 where every player (host included) is driven by `bot_input`: both huts built by hand in BUILD, both towers hit, upgrades bought; 420 s timeout (`lab.sh:92`). | `_lab_bots_match` `neighbor_siege.gd:2737-2764` |
| `siege_view` / `siege_gunview` / `siege_buttons_view` | Screenshot setups (never report): mid-siege scene / host on the gunner post / host at a counter (`--wb-at=` picks which). | `_lab_view` `neighbor_siege.gd:2626-2646`, `_lab_buttons_view` `neighbor_siege.gd:2607-2622` |
| `siege_settings` | Pre-match setting: `round_time` 120 changes the clock (`mode_settings_lab.gd:17`, probe `:100-101`). | — |
| `unstuck_siege`, `walls_siege`, `team_id_siege`, `bots_siege` | Shared harnesses: unstuck, wall audit, team identity, bots-off box (`lab.sh:54`, `74`, `70`, `9`). | — |

Lab helpers: `_lab_track` (landing error vs prediction; `neighbor_siege.gd:2034-2049`), `_lab_done`
(`neighbor_siege.gd:2052-2058`), `_lab_red_gunner` (a peer-900 gunner aimed at BLUE; `neighbor_siege.gd:2231-2241`),
`_lab_volley` (fire n shots of a kind, record per-shot damage; `neighbor_siege.gd:2245-2266`),
`_lab_full_hut` (`neighbor_siege.gd:2225-2227`), `_lab_press` (walk + press through the server path;
`neighbor_siege.gd:2472-2474`). `is_over` returns false for every `siege*` lab so the lab reports and quits
itself (`neighbor_siege.gd:1849-1852`). `tools/test_changed.sh:132` runs these labs when the file changes.

---

## Port risks

### 1. The net_flags sideband is load-bearing
The mode's entire client-visible state (money, tower HP, upgrades, gunner, build/reload/brace flags,
aim range, build countdown) is packed into two integers that ride the entity snapshot
(`_sync_flags` `neighbor_siege.gd:1369-1379`), and clients decode them in a dozen places
(`button_lit` `:467`, `led_text` `:496`, `_bar_tick` `:1655`, `prompt_for` `:1818`, `_ui_tick` `:2941`,
`_process` `:1730`). A Unity port needs an equivalent low-bandwidth sideband per synced object (e.g. a
custom field on the transform sync message, or a small state event), and the client must find the arm/base
by position (`_cl_find` `:1674-1688`) and read yaw from the transform basis (`_cl_yaw` `:1696-1701`) —
there are no named references on clients.

### 2. Deterministic ballistics vs engine physics
`_vel_to` (`neighbor_siege.gd:196-203`) solves the launch speed in closed form using
`ProjectSettings.get_setting("physics/3d/default_gravity")` (`:206-207`), and the arc preview assumes the
body flies with **zero drag** (`DAMP_MODE_REPLACE`, damp 0; `:1062-1063`). In flight the body is a plain
RigidBody3D under Jolt. In Unity: set the projectile rigidbodies' drag to 0 during flight, use the same
gravity (9.8), and make sure the solver doesn't add noticeable drag or bounce; otherwise `land_err` (the
lab's key metric, `:2045-2049`) drifts and the "the arc is honest" promise breaks. The landing test is
time/speed-based (`age > 0.5 and (speed < 3 or age > 6)`, `:1134`), not contact-based.

### 3. Manual overlap queries instead of collision events
Tower damage, fort hits, splashes and bucket contents are all resolved by sphere queries against the
physics world (`:907-914`, `:960-967`, `:1146-1152`, `:1392-1398`), with specific radii, a layer mask (1)
for the tower query, and per-body dedupe (`hit` meta `:1151-1162`, `tower_t` 0.8 s cooldown `:1411`).
Unity equivalents: `Physics.OverlapSphereNonAlloc` with the right layer masks; keep the per-shot `hit`
list and the `_vmem` previous-velocity trick (`:96`, `:1402-1410`) — the hit speed is `max(now, last)`
because the impact has already slowed the body by the time the server sees it.

### 4. Snap = teleport + freeze, with a grab exception
`_snap` (`:689-713`) teleports the body, zeroes velocities, then `FREEZE_MODE_STATIC`. The comment
(`:698`) is explicit: freezing *before* teleporting sweeps people. The `grab_frozen` meta
(`:707`, `player.gd:1445`) is the one exception that lets players pull snapped pieces off. In Unity:
`isKinematic` + teleport ordering matters the same way (kinematic interpolation can push dynamic bodies),
and the grab system needs the same "frozen but grabbable" flag.

### 5. Kinematic catapult teleporting and layer toggling
The arm/base are `AnimatableBody3D` with `sync_to_physics = false` (`:561`, `:570`) — they are teleported
every tick (`:1103-1104`) and must not sweep characters. The arm's `collision_layer` goes to 0 during the
swing so it doesn't bat the payload (`:1072`), restored at 35% of the swing (`:1089-1090`). The turntable
also *carries* the bucket's contents by rotating their positions/bases about the pivot (`:1094-1102`) —
this is scripted, not friction. Unity: kinematic rigidbody teleport semantics and `MovePosition` differ
from Godot's; plan for explicit "don't sweep" handling and the same scripted bucket carry.

### 6. World-button input masking
A click aimed at a button has its grab/use bits (and press-counter nibbles) stripped from the input dict
before the mode and player.gd read it (`world_buttons.gd:382-421`, run at `game.gd:368`, `380`). The mode's
press-edge detection (`pressed = b & ~prev`, `:991-992`) and the gunner's fire-on-press (`:997-1000`)
depend on seeing the *masked* stream, while `_read` uses the *raw* copy (`:978-984`). A Unity input layer
must reproduce this two-stream behaviour or clicks will double-act (grab + press, fire + hop).

### 7. Gunner input pinning
While seated, the server rewrites the gunner's input (m zeroed, jump cleared, `_gun` flag; `:1030-1034`)
and pins the body to the post (`:1038-1041`), while the ring still follows the raw stick (`:1029`,
`:1035-1037`). The pin/unpin conditions (knocked, holding, vehicle, 1.8/3.6 m radius; `:1024-1028`) and
the MAN IT "pull" grace (`:440`, `:1022-1025`) are all server-side. Replicate the raw/pinned split
exactly; the lab `siege` measures `post_drift` against it (`:2100`).

### 8. Godot-only APIs in use
- `ProjectSettings.get_setting("physics/3d/default_gravity")` (`:207`).
- `PhysicsShapeQueryParameters3D` / `PhysicsRayQueryParameters3D` /
  `get_world_3d().direct_space_state.intersect_shape/intersect_ray` (`:907-914`, `:961-967`, `:1146-1152`,
  `:1392-1398`; `world_buttons.gd:503-511`).
- `RigidBody3D.FREEZE_MODE_STATIC` / `FREEZE_MODE_KINEMATIC`, `freeze`, `axis_lock_angular_x/z`
  (`:704`, `prop.gd:127-132`, `prop.gd:198-204`).
- `AnimatableBody3D.sync_to_physics` (`kinematic.gd:32`).
- `DAMP_MODE_REPLACE` / `DAMP_MODE_COMBINE` (`:1062`, `:1178`).
- Node `meta` system (`set_meta`/`get_meta`/`has_meta`) — the mode's per-entity state store (see State
  section); Unity needs a component or dictionary keyed by entity id.
- `net_flags` on entity nodes (`kinematic.gd:11`, `prop.gd:12`, `player.gd:122`).
- `Label3D` with `billboard_mode`, `no_depth_test`, `render_priority` (`:1636-1639`), `StandardMaterial3D`
  unshaded/alpha (`:1568-1571`), `MeshInstance3D` pools.
- Control-based UI: `StyleBoxFlat`, anchors, `HBoxContainer`, theme font overrides (`:2802-2916`),
  `UI.bold()` (`theme.gd:17`).
- `Tween` for button press animation (`world_buttons.gd:688-694`).
- `Engine.get_physics_frames() % 15` LED cadence (`:1521`).
- `OS.get_cmdline_user_args()` (`:2617`, `:2945`).
- `PackedInt32Array`/`PackedFloat32Array` snapshot packing (`game.gd:735-760`).
- `Basis`/`Quaternion`/`Transform3D` math throughout (`_arm_xf_y` `:170-171`, `_slot_xf` `:642-671`
  including the determinant-flip fix `:667-668`, `signed_angle_to` `:1356`).
- `PhysicsMaterial` override per prop (friction/bounce; `prop.gd:121-124`).

### 9. Puppet interpolation is custom
Clients lerp props/players with `1 - exp(-18*dt)` and kinematics with `1 - exp(-20*dt)` toward the last
snapshot (`prop.gd:217-220`, `player.gd:305-308`, `kinematic.gd:52-57`), with an 8 m teleport threshold
(`game.gd:778`). Unity's built-in Rigidbody interpolation behaves differently; the exponential-lerp scheme
(or an equivalent) should be reproduced to keep the feel, especially for the catapult arm which is
teleported every tick.

### 10. Scripted (non-physical) motions
- `_roll_off` sets a direct velocity to slide junk off the roof (`:1427-1435`).
- Robot self-righting/marching uses `apply_torque`/`apply_central_force` scaled by mass with specific
  gains (`:1346-1356`) plus angular axis locks (`prop.gd:127-129`).
- The catch resolution (`_defend` `:1197-1247`) copies the catcher's velocity onto the caught body and
  calls `p._grab(b)` — a hand-off, not a physics event.
- `_unslot`'s push is capped at 9 m/s with random spin (`:731-732`).

### 11. Timing constants (gameplay feel)
| Constant | Value | Where |
|----------|-------|-------|
| `BUILD_TIME` | 20 s | `:19` |
| `ROUND_TIME` | 180 s (pre-match 120/180/300) | `:20`, `:242` |
| `RELOAD` / `QUICK_RELOAD` | 4 s / 2.5 s | `:30`, `:87` |
| `AIM_SPEED` / `TURN_SPEED` | 10 m/s / 90 deg/s | `:35-36` |
| `LAUNCH_ANGLE` | 55 deg | `:29` |
| `REST_R` / `FIRE_R` | 17 / -28 deg | `:27-28` |
| swing duration | 1.8 s (fire at 12%, collision back at 35%) | `:1070`, `:1082-1090` |
| `DMG_K` / `MIN_HIT_V` / `MIN_DMG` / `MAX_DMG` | 0.05 / 4 m/s / 2 / 30 | `:45-48` |
| `HUT_BLEED` | 0.25 | `:51` |
| `CATCH_R` / `CATCH_FACE` | 1.2 m / cos 60 deg | `:21-22` |
| `SNAP_R` | 2.8 m | `:62` |
| `LOAD_R` / `JUNK_EVERY` / `AMMO_CAP` | 6 m / 6 s / 10 | `:59-61` |
| `BRACE_CD` | 40 s | `:54` |
| `ROBOT_WIND` / bonk interval | 20 s / 0.8 s | `:1325`, `:1357` |
| tower-hit per-body cooldown | 0.8 s | `:1411` |
| landing test | age > 0.5 s and (speed < 3 or age > 6 s) | `:1134` |
| `kill_y` | -6 | `:127` |
| snapshot / HUD rate | 30 Hz / 5 Hz | `game.gd:47-48` |

### 12. Small traps
- `_landed` pays delivery x2 for players (`:1189`) but players can never be in the bucket
  (`:971-972`) — dead path, don't "fix" it.
- Junk ownership flips by yard side on landing (`:1190-1192`): x < 0 belongs to RED (team 0).
- The tower query uses `collision_mask = 1` (`:1397`): layer-2 barriers don't count, and the tower's own
  collider is on layer 1 but is switched off when the tower falls (`:1460`).
- `allow_tape = true` (`:128`) is *only* a routing flag so Use-while-holding reaches `on_use_held`
  (`player.gd:737-739`); there is no free taping in this mode (`:790`).
- The build phase blocks firing (`:1046-1049`) and BRACE (`:453`); the gunner button is enabled only when
  free or yours (`:450-451`).
- `_led_tick` runs on a 15-physics-frame cadence plus on events (`:1521-1522`, `:441`, `:526-535`); LED
  text is server-authoritative except where `led_text` overrides it client-side (`:496-522`).
- `Net.short_rounds` cuts `time_left` to 15 s (`game.gd:191-192`) — labs/CI use it.