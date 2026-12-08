> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Grandma's Nap — Unity Port Notes

> Draft 2026-12-08, read from the code in this clone. Every claim cites file:line. All line numbers refer to
> the files as they are now; re-check after any edit.

## Summary

Grandma's Nap is a "1 vs All" hide-and-seek / cookie-raiding mini-game, best of 3 rounds, 3–16 players
(`games/grandmas_nap/game.gd:41-47`, META).

- **The kids (the crowd):** start at the FORT (a blanket tent in the bedroom, `game.gd:129-131`,
  `game.gd:431-463`). Sneak to the COOKIE JAR in the kitchen (`game.gd:127`), hold `{grab}` at it for 0.5 s
  to take a cookie (`game.gd:112`, `game.gd:1267-1272`), carry it back and drop it inside the FORT
  (`game.gd:1324-1339`). Each delivery scores 1 point for the deliverer (`game.gd:1342-1355`).
- **Grandma (the IT):** naps in a recliner in the living room (`game.gd:124`, `game.gd:724-742`). Her screen
  is dark while she naps; she hears noises as directional pings (`game.gd:1186-1211`, client side
  `game.gd:2038-2091`). `{use}` opens her eyes (after a 0.6 s "stir" warning, `game.gd:78`, `game.gd:976-993`);
  anyone she sees **moving** inside her 12 m / 35°-half-angle sight cone with clear line of sight is busted
  (`game.gd:86-87`, `game.gd:1064-1106`) and sent back to bed for 3 s (`game.gd:94`, `game.gd:1109-1146`).
  `{jump}` fakes a snort (sounds identical to a real stir, `game.gd:1014-1017`), `{slap}` pokes with the cane
  (knock only, never a bust, `game.gd:1160-1173`).
- **Win condition (per round):** the kids win when the round's cookie target is reached —
  `target = clamp(round(kids × 0.8) + 2, 3, 8)` with one IT, `+1` instead of `+2` with two ITs
  (`game.gd:750-751`, checked at `game.gd:946-948`). Grandma wins when the 90 s clock runs out
  (`game.gd:76`; `timeout_winners()` is deliberately overridden to return the ITs, `game.gd:663-664`,
  overriding the kit default at `scripts/modes/round_mode.gd:127-129` — see the note at `game.gd:16-18`).
- **Match:** best of 3 rounds by default (setting row allows 1/3/5, `game.gd:65`); "1 vs All" plays **all**
  rounds — the match is never decided early (`scripts/modes/round_mode.gd:548-555`). Points: an IT round win
  gives each IT 2 points and each "helper" (a kid who slapped a cousin into Grandma's sight) 1 point
  (`scripts/modes/round_mode.gd:56-57`, `game.gd:1130-1136`, `credit_helper` at
  `scripts/modes/round_mode.gd:241-242`); a crowd win gives 1 point per winner
  (`scripts/modes/round_mode.gd:212-213`).
- With 8+ players a second IT (Grandpa) watches the hallway end (`scripts/modes/round_mode.gd:58`
  `TWO_ITS_FROM := 8`, picked at `scripts/modes/round_mode.gd:374-381`; seats at `game.gd:124-125`). With 7+
  players a second cookie jar opens on the dining table (`game.gd:89`, `game.gd:709-720`).
- The house is 37 × 12 m: bedroom | playroom | living room | dining room | kitchen in a row, with a hallway
  along the back (`game.gd:11-14`, `game.gd:133-134`). It is procedural per match from a seed; seed 0 is the
  classic hand-built house (`games/grandmas_nap/procgen.gd:1-30`, `game.gd:32-35`).

## Files

| File | Role |
|------|------|
| `games/grandmas_nap/game.gd` (2547 lines) | The whole mode. Extends `scripts/modes/round_mode.gd` (`game.gd:1`). META card/settings (`game.gd:41-70`), tuning constants (`game.gd:76-120`), house constants (`game.gd:123-179`), server state (`game.gd:182-211`), client state (`game.gd:213-223`), level building (`game.gd:246-503`), server helpers (`game.gd:508-620`), round machine hooks (`game.gd:625-922`), the game logic (`game.gd:927-1441`), HUD/results (`game.gd:1446-1505`), bots (`game.gd:1510-1713`), labs (`game.gd:1718-2547`), client-side rendering (`game.gd:1979-2282`). |
| `games/grandmas_nap/procgen.gd` (489 lines) | Procedural house generator + validator, a plain `RefCounted` (`procgen.gd:1`). Seed → hallway silent path rows, kitchen safe column, living/playroom/dining cover pieces; grid-based sight/exposure validation (`procgen.gd:145-175`, `procgen.gd:323-408`); bot route through cover (`procgen.gd:482-489`). |
| `games/grandmas_nap/level.png` (+ `.import`) | Screenshot of the level (binary; not read here). |
| `games/grandmas_nap/game.gd.uid`, `procgen.gd.uid` | Godot resource id files. No Unity counterpart. |
| `jobs/grandmas_nap.md` | Design doc the game cites (`game.gd:3`). Not code. |

Key dependencies (not in the game folder): `scripts/modes/round_mode.gd` (best-of-3 round machine, 1 vs All
points), `scripts/modes/mode.gd` (shared mode base: `respawn`, `award`, `voice_level`, `wall_in`, lab
reporting), `scripts/game.gd` (entity spawn/despawn + netcode, input bit layout), `scripts/build.gd` +
`scripts/models.gd` (procedural level geometry and Kenney models), `scripts/audio.gd` (sound events),
`scripts/interp.gd` (physics interpolation for drawn positions), `scripts/procgen/{level_seed,seeded,walk}.gd`
(seed handshake, seeded RNG, grid validation), `scripts/bot_brain.gd` (bot skill/reaction), `scripts/bots.gd`
(generic filler bots), `scripts/entities/{player,prop,vehicle}.gd` (the three entity kinds used).

## State (server-side variables that matter)

All in `game.gd` unless noted.

### Per-IT (Grandma/Grandpa) state — `_it` (`game.gd:182`, built at `game.gd:731-733`)

`_it[pid]` is a dict with:

| Key | Meaning |
|-----|---------|
| `idx` | seat index (0 = Grandma, 1 = Grandpa) (`game.gd:124-125`) |
| `st` | state machine: `"deep"` / `"nap"` / `"stir"` / `"look"` / `"cool"` / `"snort"` (`game.gd:969-1002`) |
| `t` | timer for the current state |
| `yaw` | chair facing (radians); swiveled toward camera or noise (`game.gd:893-905`) |
| `seat` | fixed seat position (`game.gd:124`) |
| `veh` | the recliner vehicle entity (`game.gd:734-739`) |
| `look_t` | seconds eyes have been open (drives the cool-down length, `game.gd:1035`) |
| `cane` | cane cooldown timer (`game.gd:100`, `game.gd:962`) |
| `scd` | startle cooldown timer (`game.gd:103`, `game.gd:963`) |
| `startled` | whether the current stir came from a noise (`game.gd:1010`) |
| `spin` / `spin_yaw` | snap-toward-noise turn (`game.gd:1050-1051`) |
| `resume` | state to resume after a startle (`game.gd:1028-1032`, `game.gd:1043-1048`) |
| `raw` | the IT's real last input (buttons/aim), kept while the mode feeds the engine an empty input (`game.gd:883-886`) |
| `prev` / `pressed` | button edge detection (`game.gd:887-889`) |
| `heard` | last 8 noise pings `{t, pos, kind}` (`game.gd:1196-1199`) |
| `pings` | total pings heard (lab metric) (`game.gd:1200`) |

### Per-raider state — `_rs` (`game.gd:184`, defaults at `game.gd:570-573`)

`spot` (seconds seen moving, bust at `SPOT_TIME` 0.15 s, `game.gd:93`, `game.gd:936-941`), `jar` (seconds
holding grab at the jar, `game.gd:1268-1272`), `jcd` (jar cooldown), `air` (time airborne → landing thump,
`game.gd:1223-1228`), `step` (sprint-step noise timer, `game.gd:1229-1235`), `creak` (creak noise timer,
`game.gd:1236-1239`), `hide` (seconds standing still in sight → "Hiding in Plain Sight" award,
`game.gd:1105-1106`, `game.gd:1021-1025`), `prev` (button edge). Added at runtime: `talk` / `talk_peak`
(voice-chat wake-up meter, `game.gd:1247-1256`), `bed_until` (unseen-while-in-bed grace, `game.gd:1122`).

### Round state

| Variable | Purpose | Cited |
|----------|---------|-------|
| `_recliners` | recliner entity ids | `game.gd:183` |
| `_cookies` | loose cookie prop eids, oldest first (capped at `MAX_COOKIES` 30, `game.gd:115`, `game.gd:1317-1321`) | `game.gd:185` |
| `_noisy` | noisy prop eid → `{tipped, crash_t}` | `game.gd:186` |
| `_cats` / `_cat_st` | cat eids and per-cat `{held, thrown, hiss_t, creak_t}` | `game.gd:187-188` |
| `_jolt_t` | prop eid → last clatter time (0.5 s debounce) | `game.gd:189`, `game.gd:1427-1429` |
| `_slapped_by` | victim pid → `[slapper pid, time]` (snitch blame) | `game.gd:190`, `game.gd:1176-1179` |
| `_shoved` | pid → time last slapped/caned (`SHOVE_GRACE` 1.5 s: not "moving") | `game.gd:88`, `game.gd:191`, `game.gd:1097` |
| `_jar2` | second jar prop eid or -1 | `game.gd:192` |
| `cookies` | cookies delivered this round | `game.gd:193` |
| `target` | cookies needed this round | `game.gd:194`, `game.gd:754-760` |
| `restless` | last 15 s: cooldowns × 0.6 (`RESTLESS_AT`/`RESTLESS_MULT`, `game.gd:84-85`, `game.gd:928-930`, `game.gd:951-952`) | `game.gd:195` |
| `_now` | mode clock (seconds since mode start) | `game.gd:196`, `game.gd:843` |
| `_st_t` | state-broadcast timer (0.1 s) | `game.gd:197`, `game.gd:854-857` |
| `_bed_i` | bed rotation index for busts | `game.gd:198`, `game.gd:1118-1119` |
| `_bs` | bot pid → bot brain dict (route state / watch state) | `game.gd:199` |
| `_shot_bots` | debug `--gn-bots` pids | `game.gd:200` |

### Match-long awards (kept across rounds, `game.gd:202-211`)

`delivered`, `catches`, `hidden_s`, `wrangler` (cat throws that startle), `busted`, `snitch`, `eaten` (ate the
evidence), `clumsy` (crashes caused); `_tot_cookies`, `_tot_busts`. Shown by `extra_results()`
(`game.gd:1461-1472`).

### Seed / house state (every peer)

`level_seed` (-1 unknown, 0 classic), `path_rows`, `kitchen_safe`, `cover`, `routes`, `layout_hash`,
`built_hash`, `gen_info` (`game.gd:225-232`). `_creaks` is the active creaky-board rect list
(`game.gd:541`, rebuilt in `_build_level`, `game.gd:322`).

### Client-only state

`_cl` (last `_c_state`), `_pings`, `_lids`/`_lid_ui` (the dark-screen overlay), `_flash`/`_flash_t`,
`_cam_saved`, `_wedges`, `_tags`, `_cl_t` (`game.gd:214-223`).

## Flow

### Setup

1. **`build_static()`** (`game.gd:246-297`) runs on every peer: hard walls round the lawn (`wall_in`,
   `game.gd:247`, `scripts/modes/mode.gd:227`), grass, floors per room, walls from `Procgen.wall_rects()`
   (`game.gd:259-265`, `procgen.gd:126-141`), player-only barriers above the walls (`game.gd:267-270`),
   lintels and the arch (`game.gd:272-280`), then the room builders (`game.gd:281-286`: bedroom/fort,
   playroom, living room, dining room, kitchen, hallway) and room name hints (`game.gd:288-293`). On the
   server it picks the seed (`level_seed_for("gn", ...)`, `game.gd:295`, `scripts/modes/round_mode.gd:411-418`)
   builds the seed-dependent parts and sends the seed to everyone (`game.gd:296`).
2. **`_build_level(s)`** (`game.gd:314-337`) runs once per peer when the seed arrives: generates
   `{rows, safe, cover}` from `Procgen.generate` (`procgen.gd:145-175`), rebuilds `_creaks`
   (`game.gd:322`), splices the procgen bot route into route 0 (`game.gd:323-328`, `procgen.gd:482-489`),
   builds the creaky board decals (`game.gd:329`) and the living-room cover (`game.gd:330`), and records
   `layout_hash`/`built_hash` (`game.gd:332-333`). A second copy of the seed is ignored (`game.gd:315-316`).
3. **`server_start()`** (`game.gd:625-639`): spawns lab bots per `Net.lab`, then `super.server_start()`
   (`scripts/modes/round_mode.gd:307-312`) → `_next_round()` (`scripts/modes/round_mode.gd:330-365`): picks
   the ITs (`_pick_its`, overridden at `game.gd:655-660` to honor the forced-IT debug flag), respawns
   everyone at `round_spawn` (`game.gd:667-671`: ITs at the recliners, kids in 16 spots by the fort), calls
   `setup_round`, then a 3 s countdown (`scripts/modes/round_mode.gd:52`, `game.gd` inherits `phase`).
4. **`_ensure_its()`** (`game.gd:825-839`): the base class picks round 1's IT before anyone has spawned, so
   this game picks (and seats) Grandma on the first tick once there are people (`game.gd:29-31`,
   `game.gd:828-837`); if every IT left mid-round, the crowd wins (`game.gd:838-839`).
5. **`setup_round(n)`** (`game.gd:687-705`): despawns last round's recliners/cookies/cats/noisy props, clears
   all per-round dicts, then `_setup_its()` (`game.gd:724-742`: spawns one recliner vehicle per IT, frozen
   kinematic, seats the IT via `vehicle.enter`, computes the target), `_spawn_props()` (`game.gd:780-808`)
   and `_open_jar2()` (`game.gd:709-720`).

### `server_tick(dt)` (`game.gd:842-857`)

Runs every server tick in all phases: lab short-circuits first (`game.gd:844-849`), `_ensure_its()`, target
recompute during countdown (`game.gd:851-852`), then `super.server_tick(dt)` — the base phase machine
(countdown → play → post → done, `scripts/modes/round_mode.gd:440-483`) — then a 0.1 s state broadcast
(`game.gd:854-857` → `_broadcast_state`, `game.gd:1495-1505`).

The base `server_tick` calls `_drive_bots(dt)` first (`scripts/modes/round_mode.gd:441`), overridden at
`game.gd:861-869`: base bots (smoke lab), then `--gn-bots` debug bots, then `_lab_drive` (scripted lab
inputs, `game.gd:1733-1821`), then `_it_inputs` (`game.gd:876-912`).

### `_it_inputs` (`game.gd:876-912`) — Grandma's input handling

Every tick: re-seat her if needed, remember her real buttons in `raw` (unless the input was already replaced
by the mode — the `"gn"` flag, `game.gd:884`), compute button **edges** into `pressed` (`game.gd:887-889`),
then hand the engine an empty input (`m=0, r=0, b=0, gn=true`, `game.gd:891`) so the chair "never drives,
boosts or rams" (`game.gd:874-875`). The chair swivels toward her camera aim (or snaps toward a startling
noise) at `SWIVEL_NAP` 90°/s, `SWIVEL_AWAKE` 150°/s, `SWIVEL_STARTLE` 300°/s (`game.gd:95-97`,
`game.gd:893-905`), and the recliner's transform is set directly from `yaw` each tick (`game.gd:908-912`).

### `round_tick(dt)` (`game.gd:927-948`) — the game, during "play"

1. Restless announcement at 15 s left (`game.gd:928-930`).
2. `_tick_it` per IT (`game.gd:955-1004`): the state machine —
   - `"deep"` (4 s, `game.gd:77`): `{jump}` snorts; timer → `"nap"` (`game.gd:970-975`).
   - `"nap"`: `{use}` stirs (0.6 s, `game.gd:78`, `game.gd:1007-1011`); `{jump}` snorts (`game.gd:976-980`).
   - `"stir"`: timer → `"look"` for `LOOK_MAX` 2.5 s (or `STARTLE_LOOK` 1.8 s if startled, `game.gd:79`,
     `game.gd:102`, `game.gd:981-987`).
   - `"look"`: `_see()` every tick; `{use}` or timer → `_close_eyes` (`game.gd:988-993`, `game.gd:1020-1035`:
     cool-down `COOL_BASE + COOL_PER_S × look_t`, capped `COOL_MAX`, × restless multiplier).
   - `"cool"` / `"snort"`: timers back to `"nap"` (`game.gd:994-1002`).
   - `{slap}` edge anywhere → `_cane` if off cooldown (`game.gd:1003-1004`, `game.gd:1160-1173`).
3. Spot meter: each raider seen moving accumulates `spot`; at 0.15 s → `_bust` (`game.gd:931-941`).
4. `_tick_raiders(dt)` (`game.gd:1214-1282`): landing thumps, sprint steps, creaks on creaky boards, the
   voice-chat talk meter, jar grabbing, eating a held cookie.
5. `_tick_cookies()` (`game.gd:1324-1339`): cookie inside the fort and not held → `_deliver`; a raider holding
   a cookie who walks into the fort delivers it too.
6. `_tick_props()` (`game.gd:1358-1392`): tipped-prop crashes, cat hiss/creak checks.
7. Win check: `cookies >= target` → `end_round(crowd_ids())` (`game.gd:946-948`).

### Round / match end

- **Kids win:** target reached (`game.gd:946-948`) → `end_round(crowd_ids())`.
- **Grandma wins:** clock runs out → base `_timeout()` (`scripts/modes/round_mode.gd:487-499`) →
  `timeout_winners()` returns `_present_its()` (`game.gd:663-664`, `game.gd:562-567`).
- **All ITs left:** `end_round(crowd_ids())` from `_ensure_its` (`game.gd:838-839`).
- `end_round` is overridden only to record lab/smoke stats, then calls the base
  (`game.gd:915-922` → `scripts/modes/round_mode.gd:202-223`: points, "post" phase 3 s).
- Match: all rounds are played (`scripts/modes/round_mode.gd:551-552`); the winner is the highest points
  (`scripts/modes/round_mode.gd:580-594`). A leaver is purged and `recompute_target()` re-sizes the target
  (`game.gd:746-747`, `scripts/modes/round_mode.gd:317-327`).
- Mid-round joiners are benched on the front lawn (`bench_spot`, `game.gd:557-559`; base
  `scripts/modes/round_mode.gd:421-438`).

## Networking

### RPCs declared by this mode (all on the mode node)

| RPC | Direction | Reliability | Carries | Cited |
|-----|-----------|-------------|---------|-------|
| `_c_seed(s: int)` | server → each client (via `rpc_id`, `LevelSeed.send`/`send_all`) | reliable | the house seed; client runs `_build_level(s)` once | `game.gd:308-310`; senders `game.gd:296`, `game.gd:680`, `game.gd:1476`; `scripts/procgen/level_seed.gd:124-134` |
| `_c_state(d: Dictionary)` | server → all | **unreliable_ordered** | 10 Hz snapshot: per-IT `its/st/yaw/seat/tl` arrays, `cookies`, `target`, `restless`, phase `ph`, elapsed `el`, `j2` (jar 2 open) | `game.gd:1979-1981`; built by `_broadcast_state` `game.gd:1495-1505`, sent every 0.1 s `game.gd:854-857` |
| `_c_ping(text, pos, loud, room)` | server → one IT (`_send_to`) | reliable | a noise ping: caption text, world position, loud flag, room name; client shows it on Grandma's dark screen | `game.gd:1984-1988`; sent `game.gd:1201` |
| `_c_sound(event, pos, size, pitch)` | server → all | **unreliable** | play a 3D sound event at a position (`Audio.at`) | `game.gd:1991-1993`; sent via `_sound` `game.gd:610-611` |
| `_c_startle(yaw)` | server → one IT | reliable | snap the IT's camera yaw toward a startling noise | `game.gd:1996-1999`; sent `game.gd:1053` |
| `_c_flash(text)` | server → each IT | reliable | "BUSTED X!" flash on Grandma's screen | `game.gd:2002-2005`; sent `game.gd:1138-1139` |
| `_lab_seed_rep(s, lh, bh)` | any client → server (`any_peer`) | reliable | lab only: seed + layout/built hashes for the `gn_seed_net` agreement test | `game.gd:2536-2539`; sent `game.gd:2547` |

`_send_to` (`game.gd:594-599`) calls the method directly on the host (non-dedicated) or `rpc_id`s one peer;
`_fx_all` (`game.gd:602-607`) does the same for everyone. Bots get nothing.

### Engine RPCs this mode relies on (not declared here)

- Entity spawn/despawn broadcast: `scripts/game.gd:240-253` (`spawn` → `_c_spawn`, reliable).
- Client input: `_s_input` / `_s_input_ex` (`scripts/game.gd:690-705`, unreliable_ordered, ~server rate);
  the mode reads `game.inputs[pid]` dicts (`{"m", "r", "a", "b", ...}`, bit layout at `scripts/game.gd:610-614`).
- Announcements and FX: `game.announce` (`scripts/game.gd:1120`), `game.fx("poof", ...)`
  (`scripts/game.gd:1073`; used at `game.gd:1115`, `game.gd:1173`).
- Snapshot sync of entity transforms + `net_flags` is the engine's (30 Hz, `scripts/game.gd:708+`); the mode
  reads `p.net_flags` client-side for prompts (`game.gd:2198-2203`; bits: 1 = holding something, 2 = knocked,
  held eid in bits 8+, `scripts/entities/player.gd:305-311`).

### Voice

Loud talking near Grandma fills a wake-up meter: `voice_level(pid)` (mic RMS, `scripts/modes/mode.gd:594-596`)
above `TALK_LOUD` 0.06 within `TALK_HEAR` 9 m fills at up to 3× (`game.gd:116-120`, `game.gd:1242-1256`);
full meter → "chatter" ping, and a shout (≥ `TALK_SHOUT` 0.2) can startle her (`game.gd:1252-1256`).

## Physics and entities used

All entities come from `game.spawn(kind, ...)` (`scripts/game.gd:240-247`; kinds at `scripts/game.gd:19-24`).
Physics engine is **Jolt**, 60 Hz fixed tick (`project.godot:29-30`).

### Bodies and shapes

- **Players** (`scripts/entities/player.gd`, `RigidBody3D`): walk speed 5.5 m/s, sprint ×1.45
  (`scripts/entities/player.gd:20`, `:134`); `collision_mask = 3` so player-only barriers (layer 2) block
  people but thrown stuff passes (`scripts/entities/player.gd:257`, barrier at `scripts/build.gd:705-707`).
  `knock(t)` releases holds and stuns (`scripts/entities/player.gd:290-292`).
- **Props** (`scripts/entities/prop.gd`, `RigidBody3D`): built from `parts` dicts (box / cyl / sphere,
  `nocol` for visual-only parts); fields used by this mode: `mass`, `fragility`, `value`, `bounce`, `adamp`
  (angular damping), `frozen`, `nograb`, `model`, `label_h`, `ai: "wander"` + `home` (`scripts/entities/prop.gd:112-130`,
  wander AI `scripts/entities/prop.gd:304-335`). Client copies are kinematic-frozen with collision off
  (`make_puppet`, `scripts/entities/prop.gd:198-204`). Impact events call `mode.on_prop_jolt(prop, dv)`
  (`scripts/entities/prop.gd:235`); damage calls `on_prop_damaged` (`scripts/entities/prop.gd:238-240`).
- **Vehicles** (`scripts/entities/vehicle.gd`, `RigidBody3D`): the recliner uses the `"chair"` preset
  (`scripts/entities/vehicle.gd:47-56`) with `model: "furniture/loungeChair"`, then is forced
  `FREEZE_MODE_KINEMATIC` + `freeze = true` and tagged `nograb` (`game.gd:734-738`). The IT enters with
  `vehicle.enter(p)` (`game.gd:777`, `scripts/entities/vehicle.gd:292`); `no_exit` meta prevents hard-hit
  ejection (`scripts/entities/vehicle.gd:438`). The chair's transform is overwritten every tick from the
  server-side `yaw` (`game.gd:908-912`), so it is effectively a kinematic turntable.
- **Static level**: `Build.box` / `Build.cyl` (StaticBody3D, `scripts/build.gd:433`, `:462`),
  `Build.model` + `Build.collider` pairs for furniture (visual Kenney model + invisible box,
  `game.gd:416-419`, `scripts/build.gd:284`, `:291`), `Build.barrier` (layer-2 player-only,
  `scripts/build.gd:705-715`), `wall_in` hard walls (`scripts/modes/mode.gd:227+`), `Build.surround`
  background scenery (`scripts/build.gd:326`). Walls come from `Procgen.wall_rects()` so the validator walks
  exactly what is built (`procgen.gd:124-141`, `game.gd:257-265`).

### Spawns this mode makes

| Entity | Where | Details | Cited |
|--------|-------|---------|-------|
| Recliner ×1–2 | `SEATS` | vehicle "chair", frozen kinematic, `no_exit`, `nograb` | `game.gd:734-740` |
| Jar 2 (7+ players) | `JAR2` on the dining table | prop, `frozen`, `nograb`, mass 1.0, fragility 0 | `game.gd:709-720` |
| Lamp, Plates, Coat rack, Vase, Umbrellas | living room / dining / hallway | noisy props (`_noisy`), mass 2–8, fragility 0–5, `value` 25–80, models + `label_h` | `game.gd:781-799` |
| Toys ×3 (Block tower, Toy drum, Toy truck) | playroom | from `TOYS`, mass 1.0, bounce 0.4, multi-part | `game.gd:171-179`, `game.gd:801-803` |
| Cats ("Biscuit", + "Pickles" at 9+) | living room / hallway | prop, mass 4.0, bounce 0.3, `ai: "wander"`, `home`, meta `cat` | `game.gd:806-821` |
| Cookies | in front of the jar | prop, mass 0.6, bounce 0.1, `adamp` 6.0, metas `cookie`, `last_toucher`; auto-grabbed into the taker's hands via `_grab` | `game.gd:1297-1321` |

### Sight and queries

- Sight test (`_see`, `game.gd:1064-1106`): flat distance ≤ `SIGHT_RANGE` 12 m, angle within `CONE_HALF` 35°,
  then two `PhysicsRayQueryParameters3D` rays from her eyes (`EYE_UP` 1.25 m above the seat, `game.gd:126`)
  to the target's head/chest with `collision_mask = 1` (world only), excluding all ITs and recliners
  (`game.gd:1083-1090`). "Moving" = horizontal speed > `MOVE_SPEED` 0.9 or |vy| > `MOVE_VY` 2.0 or knocked
  (`game.gd:91-92`, `game.gd:1093`), with `SHOVE_GRACE` and `bed_until` exemptions (`game.gd:1096-1098`).
- Grounded check: a downward ray 1.1 m (`_grounded`, `game.gd:576-579`).
- Creak test: point-in-`Rect2` against `_creaks` (hallway boards + kitchen columns, `game.gd:384-398`,
  `game.gd:531-538`); the same rects are drawn as dark decals (`game.gd:377-380`).
- No joints, no vehicles driven, no navmesh — bots follow waypoint routes (`game.gd:144-149`).

## Player input used

Button bits (layout at `scripts/game.gd:610-614`; kids read them in `_tick_raiders`, Grandma in `_it_inputs`
/ `_tick_it`):

| Button | Bit | Kids | Grandma | Cited |
|--------|-----|------|---------|-------|
| `{jump}` | 1 | eat a held cookie (edge) | fake snort (edge; identical sound to a stir) | `game.gd:1277-1282`, `game.gd:972-973`, `game.gd:979-980`, `game.gd:1014-1017` |
| `{grab}` | 2 | hold at the jar 0.5 s → cookie (also "keep holding" the cookie); at the jar it releases a grabbed cousin first | — | `game.gd:1258-1274`, `game.gd:1585-1586` |
| `{slap}` | 4 | throw the held cookie (engine slap; the prompt says so) | cane poke: knock + impulse in a 40° arc, 2.6 m reach, 1.5 s cooldown | `game.gd:2203`, `game.gd:98-100`, `game.gd:1003-1004`, `game.gd:1160-1173` |
| `{use}` | 8 | eat the evidence (same edge as jump — see note) | open / close eyes | `game.gd:1277`, `game.gd:977-978`, `game.gd:992` |
| `{sprint}` | 16 | run; makes step noises above 6 m/s | — | `game.gd:107`, `game.gd:1229-1233` |
| move / aim | `m` / `a` | sneak, carry | aim = camera direction; the chair swivels toward it | `game.gd:890`, `game.gd:899-902` |

Note: the eat-evidence check uses `pressed & 8` (the **use** bit) at `game.gd:1277`, while the on-screen
prompt for a cookie carrier says "{slap} throw {use} eat" (`game.gd:2203`) — consistent.

Grandma's real buttons are captured into `_it[pid]["raw"]` and turned into edges (`pressed`) by the mode;
the engine meanwhile receives a zeroed input tagged `"gn": true` so the chair never reacts (`game.gd:883-891`).
The `"gn"` key is only read by this mode (`game.gd:884`).

Voice input: `voice_level(pid)` per raider near an IT (`game.gd:1242-1256`, `scripts/modes/mode.gd:594-596`).

## Visuals / audio built

### Level visuals (all procedural; `Build.*` helpers)

- Floors per room with distinct colors: carpet, playmat, wood, dining wood, tile, hallway wood
  (`game.gd:162-168`, `game.gd:251-256`).
- Walls: opaque inner walls, translucent-see-through outer walls (`WALL_SEE`, `scripts/modes/mode.gd:9`),
  door lintels, a wooden arch (`game.gd:259-280`).
- **Fort** (`game.gd:431-463`): soft floor, 4 chairs (only colliders), two-slope blanket roof, pillow walls,
  9 fairy-light bulbs, a flag on a broom handle, a "FORT" board and a "BRING COOKIES HERE" hint.
- **Cookie jar** (`game.gd:491-496`): static glass cylinder + red lid + 3 cookie discs (never grabbed — the
  jar is scenery; cookies are separate props), plus a "COOKIE JAR" hint.
- Room furniture via `_deco` (model + collider, `game.gd:416-419`): beds, bookcases (`game.gd:422-426`),
  rug + side table (`game.gd:468-471`), rug + TV cabinet + vintage TV (`game.gd:473-477`), dining table +
  chairs + hutch (`game.gd:481-485`), kitchen counter + stove + fridge (`game.gd:488-498`), hallway plants
  (`game.gd:501-503`).
- **Cover pieces** from the seed (`game.gd:341-374`): grandfather clock (built from boxes + face + pendulum),
  bookcase, plant, sofa, side table (Kenney models via `_deco`), toy chest (built from boxes).
- Creaky boards drawn as dark floor decals (`game.gd:377-380`, `CREAKY` color `game.gd:168`).
- Room name hints (`Build.hint`, `game.gd:288-293`), models from the Kenney library
  (`scripts/models.gd:127`, `Build.model` returns null on dedicated servers, `scripts/build.gd:284-286`).

### Client-side visuals (Grandma's screen + everyone's world)

- **Lids overlay** (`class Lids extends Control`, `game.gd:2231-2282`): a dark full-screen `CanvasLayer`
  while Grandma naps — a ping ring with direction arrows and captions (`*creak*`, `*CRASH*`, room names),
  side bands outside her sight cone when looking, a title ("Deep sleep... (3)", "z z z"), animated "z"s, and
  the BUSTED flash (`game.gd:2038-2091` drives alpha, band positions from camera FOV, `game.gd:2070-2074`).
- **Sight wedge**: a translucent yellow fan mesh (`_fan_mesh` via `SurfaceTool`, `game.gd:2171-2181`) on the
  floor per IT, visible when looking (alpha 0.25) and blinking when stirring/snorting (`game.gd:2126-2155`).
- **zzz tags**: `Label3D` over each IT's head ("zzz", "HM?!", "EYES OPEN", "...zzz"), positioned at the
  interpolated drawn position (`Interp.drawn_pos`, `scripts/interp.gd:17`), hidden over your own head
  (`game.gd:2158-2168`).
- **Camera**: while her eyes are open (stir/look), the camera drops to eye level (`rig.pitch = -6`,
  `rig.dist = 0.6`) and is restored afterwards (`game.gd:2104-2123`).
- HUD lines: "COOKIES n / target" (`round_lines`, `game.gd:1456-1458`); prompts: "=FREEZE!", "=GROUNDED",
  "=hold {grab} COOKIE", cookie-carrier prompt (`prompt_for`, `game.gd:2190-2212`); Grandma's seat prompt
  per state (`drive_prompt_for`, `game.gd:2216-2227`).
- Tab card shows the house seed chip (`tab_card`, `game.gd:1485-1492`; `house_name` `game.gd:1480-1481`).

### Audio

All sounds are reused engine events with pitch/size shifts — there are no dedicated creak/snore/meow assets
yet (`game.gd:29-30`). Events (folders under `res://audio/`, `scripts/audio.gd:17`, played via `Audio.at`,
`scripts/audio.gd:132-136`):

| Moment | Event | Cited |
|--------|-------|-------|
| creak / step / thump / clatter | `impact`, `impact_light` (pitch 0.55–1.3) | `game.gd:150-155` |
| crash | `impact_heavy` | `game.gd:156` |
| cat hiss / mrrp | `steam` (pitch 1.9 / 2.4) | `game.gd:157-158` |
| stir / snort | `oof` (pitch 0.5) — deliberately identical | `game.gd:1011`, `game.gd:1017` |
| eyes open | `hover` (pitch 0.6) | `game.gd:987` |
| bust | `jingle` | `game.gd:1116` |
| cane | `slap` | `game.gd:1162` |
| cookie taken / delivered / eaten | `clink` (noise table), `grab` | `game.gd:154`, `game.gd:1316`, `game.gd:1350`, `game.gd:1282` |
| chatter / shout | no sound — she hears you (voice) | `game.gd:159-160` |

Music set: `"sneaky"` (`game.gd:45`, `scripts/music.gd:19`). FX: `game.fx("poof", ...)` on bust and cane
(`game.gd:1115`, `game.gd:1173`). Announcements: `game.announce` for busts, deliveries, restless, round
results (`game.gd:930`, `game.gd:947`, `game.gd:1137`, `game.gd:1281`, `game.gd:1351`).

## Bots

Bots are server-side only, driven through `bot_input(pid, t)` (`game.gd:1510-1516`), which dispatches to
`_bot_raider` (`game.gd:1526-1633`) or `_bot_it` (`game.gd:1670-1713`).

### Bot kids (`_bot_raider`)

- **Routes:** each bot picks route 0 (through the rooms) or 1 (the hallway) by `pid % 2` (`game.gd:1530`);
  waypoints from `ROUTES` (`game.gd:144-149`), with route 0's middle spliced from the procgen cover
  (`game.gd:323-328`, `procgen.gd:482-489`). Walks toward the next waypoint; at the jar, holds `{grab}` —
  but waits politely if another raider is between it and the jar or holds a cookie within reach
  (`game.gd:1548-1562`); queues at the jar if someone is there (`game.gd:1580-1584`); waits outside a full
  kitchen (`game.gd:1573-1579`).
- **Freezing:** uses `BotBrain.skill(pid)` (0.35–1.0, `scripts/bot_brain.gd:24`) and
  `BotBrain.reaction(pid)` (`scripts/bot_brain.gd:35`): if an awake/stirring Grandma's wedge plausibly covers
  it (`_bot_watched`, `game.gd:1649-1660`), it stops moving after its reaction time, with a random "lapse"
  chance of noticing late (`game.gd:1597-1608`). Sloppy kids (skill < 0.5) sprint only when far from all ITs
  (`game.gd:1609-1610`, `_bot_far_from_its` `game.gd:1663-1667`).
- **Old lab behavior** (`_old_bot_lab`, `game.gd:1642-1643`): the `gn_*` labs (except `gn_bots`) use a
  simpler rule — freeze for *any* stir anywhere, one bot in four reckless (`game.gd:1587-1592`).
- **Anti-stuck:** if it hasn't moved in 2 s, it jumps and sets a short sidestep detour (`game.gd:1619-1632`);
  rare accidental slaps of a nearby cousin (`game.gd:1613-1618`). On being busted its route resets
  (`game.gd:1140-1142`).

### Bot Grandma (`_bot_it`)

- Aims at the latest heard ping if one is < 3 s old (`game.gd:1687-1693`); otherwise faces one of the
  `WATCH` points (the kids' ways past her) rotating every 2.5–4.5 s (`game.gd:1637-1638`, `game.gd:1677-1686`).
- While napping: if a ping is recent and she is aligned within 30°, presses `{use}` after
  `BotBrain.reaction × 0.7`; otherwise randomly fakes a snort or stirs every few seconds (`game.gd:1696-1703`).
- While looking: closes eyes after 1.5 s (`game.gd:1704-1706`). Cane (`{slap}`) whenever a raider is within
  2.4 m and inside the cane arc (`game.gd:1707-1712`).

### Filler bots

grandmas_nap is not in the `NATIVE` list, so with BOTS ON the generic filler (`scripts/bots.gd:98-123`,
`FILL_TO := 4`, ids from 800, `scripts/bots.gd:27-28`) fills empty seats up to the game's minimum (3) and
drives them through this same `bot_input` (`scripts/bots.gd:11-13`).

## Labs

Lab scenarios run headless via `lab.sh` (`--lab=<name>`, `lab.sh:91`+); results print as `LAB <name> {json}`
and quit (`lab_report`, `scripts/modes/mode.gd:721-729`; `lab_m` at `scripts/modes/mode.gd:695`). The mode's
own labs are declared in `META.labs` (`game.gd:69`).

| Lab | What it tests | Cited |
|-----|---------------|-------|
| `gn_seat` | the recliner holds: drift < 0.15 m, swivel ≤ 155°/s, IT stays seated, eyes open on `{use}` | `game.gd:1743-1751`, `game.gd:1841-1859` |
| `gn_catch` | bust rules: moving kid busted, still kid spared, hidden kid spared, slapped-into-motion spared (no snitch), cane knocks without busting | `game.gd:1752-1781`, `game.gd:1861-1884` |
| `gn_noise` | noise pings: sprinting makes ≥ 2 step pings, the silent hallway path makes 0, a crash startles her exactly once and she turns within 20° | `game.gd:1782-1812`, `game.gd:1885-1903` |
| `gn_run` | cookie pace: one uncaught bot kid delivers ≥ 1 cookie via each route (living room, hallway) in 2 rounds; target forced to 99 | `game.gd:1813-1816`, `game.gd:759-760`, `game.gd:1932-1942` |
| `gn_win` | both win paths: round 1 kids win before the clock, round 2 Grandma wins on the clock | `game.gd:1817-1821`, `game.gd:1943-1950` |
| `gn_scale` | 12 players: 2 ITs, 2 recliners, target = `target_for(10, 2)`, both ITs hear pings, round ends on time | `game.gd:1951-1974` |
| `gn_rules` | review 3.21 rules: target formula values, cane knocks but never busts + shove grace, in-bed kid unseen / up-and-moving seen, jar 2 opens, wedge mesh is `SIGHT_RANGE` long, the card says the sight range | `game.gd:2298-2370` |
| `gn_procgen` | generator sweep (`GN_SWEEP_N`, default 100 seeds): determinism, variety, fallback rate ≤ 2%, classic house passes its own validator | `game.gd:2377-2476` |
| `gn_seed_net` | host + 2 spawned `--join` clients (one late) all agree on seed, `layout_hash`, `built_hash`; no client script errors | `game.gd:2486-2533`; client side `gn_seed_client` at `game.gd:2021-2022`, `game.gd:2543-2547` |
| `gn_bots` | full bot match (`--gn-lab-n`, default 6): kids really deliver cookies and Grandma really busts someone across the match | `game.gd:632`, `game.gd:1915-1931` |
| `grandmas_nap_settings` | generic pre-match settings lab (LEVEL / IT / ROUNDS rows) via `scripts/modes/round_settings_lab.gd` | `game.gd:65-66`, `scripts/modes/round_mode.gd:444-447` |

Labs wired to this mode from outside the folder:

- `round_leave` → grandmas_nap (`lab.sh:77`): a leaver is purged from points/wins/winners and
  `recompute_target` re-sizes the target (`scripts/modes/round_lab.gd:187-209`; the mode's hook is
  `game.gd:746-747`).
- `gn_procgen` / `gn_seed_net` mode mapping (`lab.sh:83`).
- `bots_grandmas_nap` / `bots_off_grandmas_nap` (`lab.sh:8`, generic bots lab, `scripts/bots_lab.gd`).
- `walls_grandmas_nap` (`lab.sh:74`, wall audit; the mode builds hard walls at `game.gd:247`).
- `smoke` (`tools/check_game.sh:43-51`; base smoke bot match, `scripts/modes/round_mode.gd:678-713`; the
  mode records cookies/busts into it, `game.gd:918-920`).

Lab infrastructure inside the mode: `_lab_bots` spawns pids 900+ (`game.gd:642-646`); `_lab_drive` scripts
inputs per lab (`game.gd:1733-1821`); `_lab_measure` records metrics each tick (`game.gd:1828-1905`);
`_lab_round_end` judges at round end (`game.gd:1908-1974`). Debug flags: `--gn-host-it`, `--gn-it=N`,
`--gn-bots=N`, `--gn-look=T` (`game.gd:27-28`, `game.gd:614-620`, `game.gd:635-639`, `game.gd:649-652`,
`game.gd:965-968`), env `GN_DEBUG` (`game.gd:1829`), `GN_SWEEP_N` (`game.gd:2378`).

## Port risks

1. **Jolt-specific contact/jolt events.** The noise system hangs off `on_prop_jolt(prop, dv)` — a velocity
   change threshold from the physics engine (`scripts/entities/prop.gd:235`, `game.gd:1418-1430`) — and off
   `on_prop_damaged` fragility damage (`scripts/entities/prop.gd:238-240`, `game.gd:1433-1436`). Unity
   (PhysX) has no identical "jolt dv" callback; you must compute impact velocity from collision callbacks and
   re-tune the 3.0 m/s threshold (`game.gd:1419`) and the 0.5 s debounce (`game.gd:1427`).
2. **Impulse feel.** The cane applies `apply_central_impulse(dir × 3.0 + UP × 1.5) × mass` (`game.gd:1171`)
   and the bust uses `knock(0.05)` then `knock(GROUNDED)` (`game.gd:1117`, `game.gd:1120`,
   `scripts/entities/player.gd:290-292`). Impulse magnitudes are tuned to Jolt's solver at 60 Hz
   (`project.godot:30`); expect to re-tune in Unity.
3. **Kinematic chair turntable.** The recliner is a frozen kinematic `RigidBody3D` whose transform is
   overwritten every tick (`game.gd:736-737`, `game.gd:908-912`), with the player "inside" it via the
   vehicle system's `enter` (`scripts/entities/vehicle.gd:292`). In Unity you can simplify to a kinematic
   rigidbody + parented seat, but the `gn_seat` lab's drift/swivel numbers (`game.gd:1847-1858`) assume the
   current setup.
4. **Ray queries with layer masks.** Sight uses `PhysicsRayQueryParameters3D` with `collision_mask = 1` and
   per-query excludes (`game.gd:1085-1088`); the ground check at `game.gd:577-579`; player barriers live on
   layer 2 and players mask 3 (`scripts/build.gd:705-707`, `scripts/entities/player.gd:257`). Unity has
   equivalent layermask raycasts, but the layer assignments must be replicated exactly or sight will leak
   through walls / barriers.
5. **Godot-only APIs used by the mode** (no direct Unity equivalent; each needs a substitute):
   - `OS.get_cmdline_user_args()` / `OS.get_environment()` for debug flags and lab env
     (`game.gd:615`, `game.gd:1829`, `game.gd:2378`).
   - `OS.create_process()` / `OS.kill()` — the `gn_seed_net` lab spawns real Godot client processes
     (`game.gd:2499-2509`). Test-only, but if you port the lab you need a process launcher.
   - `SurfaceTool` mesh building for the sight wedge (`game.gd:2171-2181`) → Unity mesh generation or a
     prebuilt fan mesh.
   - `CanvasLayer` + `Control._draw()` custom drawing for the Lids overlay (`game.gd:2047-2054`,
     `game.gd:2231-2282`) → Unity UI (the drawing is plain 2D: rects, arcs, lines, polygons, strings).
   - `Label3D` (`Build.label`, `game.gd:2139`, `scripts/build.gd:527`) → Unity TextMesh/UI.
   - `Basis(Vector3.UP, yaw)` / `Transform3D` math and the `-Z`-forward yaw convention
     (`_yaw_of = atan2(-x, -z)`, `_fwd = (-sin, 0, -cos)`, `game.gd:508-513`) — Unity is also `-Z`-forward
     with Y-up, but `Quaternion.Euler` vs `Basis` conversions need care.
   - `PhysicsInterpolation` / `Interp.drawn_pos` (`scripts/interp.gd:17`, used `game.gd:2168`) — Godot's
     built-in interpolation; Unity needs its own (e.g. NetworkTransform interpolation).
   - `get_meta`/`set_meta`/`has_meta` used as entity tags (`cookie`, `cat`, `last_toucher`, `nograb`,
     `is_player`, `grabbers`, `game.gd:588`, `game.gd:819`, `game.gd:1306-1307`, `game.gd:1320`,
     `game.gd:1330`, `game.gd:1419`) → a metadata dictionary on the Unity entity.
   - `PackedStringArray` / `PackedInt32Array` / `PackedFloat32Array` / `Rect2` / `AABB` / `wrapf` / `lerpf` /
     `clampf` / `deg_to_rad` etc. throughout — trivial but pervasive.
6. **RPC reliability semantics.** The mode mixes reliable (`_c_seed`, `_c_ping`, `_c_startle`, `_c_flash`),
   unreliable (`_c_sound`) and unreliable_ordered (`_c_state`) channels, plus `rpc_id` unicast and
   `any_peer` with `get_remote_sender_id()` (`game.gd:308`, `game.gd:1979-2005`, `game.gd:2536-2539`). The
   Unity transport must offer per-message reliability/ordering choices and sender identity, or the 10 Hz
   state snapshot and the fire-and-forget sounds will behave differently.
7. **Deterministic procgen.** `procgen.gd` + `scripts/procgen/seeded.gd` must produce bit-identical layouts
   on every peer (`layout_hash`, `scripts/procgen/seeded.gd:101`; the `gn_seed_net` lab enforces it,
   `game.gd:2515-2522`). Port the seeded RNG exactly (including stream naming, `procgen.gd:150`,
   `procgen.gd:218`) and the grid validator (`scripts/procgen/walk.gd`: `block_rect` `:67`, `walkable` `:157`,
   `distances` `:243`, `all_connected` `:268`, `path` `:298`, `sees` `:323`) or seeds will diverge.
8. **Voice level input.** `voice_level(pid)` is mic RMS from the voice node (`scripts/modes/mode.gd:594-596`);
   the talk meter thresholds (`game.gd:116-120`) assume that scale (speech ~0.03–0.2). Unity needs a mic
   analyser producing a comparable 0..1 value.
9. **Fixed 60 Hz timestep.** Many timers assume 60 Hz ticks: the cat creak timer decrements by
   `1.0/60.0` per tick (`game.gd:1389`), the bot stuck timer by `1.0/60.0` (`game.gd:1546`, `game.gd:1619`),
   and labs run with `--fixed-fps 60` (`lab.sh:91`). Match the timestep or rescale.
10. **Grab/carry system.** Cookies are auto-grabbed into hands via the engine's `_grab`/`_release` with
    `grab_local` / `grab_lock` (`game.gd:1309-1314`, `game.gd:1262-1265`, `scripts/entities/player.gd:1450`,
    `:1496`, `:147`, `:151`), and the "grabbers" meta count gates delivery (`game.gd:1330`) and cookie
    despawning (`game.gd:1320`). This is a whole carry system in `player.gd`; the port needs an equivalent
    hold/throw/drop model, including "at the jar, grab means cookie, not cousin" (`game.gd:1260-1266`).
11. **net_flags bit packing.** Client prompts read the player's packed flags (holding bit 1, knocked bit 2,
    held eid shifted 8 bits, `scripts/entities/player.gd:305-311`, read at `game.gd:2198-2203`). Keep the
    same packing or rewrite the prompt logic.
12. **Dedicated-server headless path.** `Build.model` returns null when `Net.dedicated`
    (`scripts/build.gd:284-286`) and `Build.surround` skips scenery (`scripts/build.gd:327-328`); the mode
    branches on `Net.dedicated` for RPC fan-out (`game.gd:594-607`). If Unity ships a headless server, keep
    these branches.
13. **Peer id conventions.** Host is pid 1, lab bots 900+, debug bots 950+, filler bots 800+
    (`game.gd:595`, `game.gd:637`, `game.gd:644`, `scripts/bots.gd:28`); `_send_to` special-cases pid 1
    (`game.gd:595-597`). Any Unity netcode with different id semantics must adapt these.
14. **The `"gn"` input-flag trick.** The mode overwrites the IT's engine input with a zeroed dict tagged
    `"gn": true` and reads the real buttons from `raw` (`game.gd:883-891`). If the Unity port feeds input
    differently (e.g. a component per player), reproduce the "remember buttons, feed empty input" pattern or
    the chair will react to Grandma's inputs.