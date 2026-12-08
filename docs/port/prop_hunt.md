> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every claim was read from the code;
> citations are `file:line` (line numbers from the current tree). Verify before relying on a detail.

# JUST A LAMP (prop_hunt) — Unity Port Notes

> 1 vs All hide-and-seek add-on game at `games/prop_hunt/`. 3–16 players, best-of-3 rounds, ~90 s each.
> Design refs: `docs/designs/procgen.md:165-185` (the per-round house generator), `docs/designs/bots.md:73`
> (bot expectations). This document maps everything to what a Unity/C# port must reproduce.

---

## 1. Summary

**What the players do:** A crowd of "props" (3–16 players, `game.gd:58`) scatters across a suburban
house + yard and *becomes furniture*: look at a chair / lamp / gnome / toilet / fridge / cone… and press
{use} to disguise into it (`game.gd:107-109`, `game.gd:920-1000`). A disguised prop's body collider,
mass and client visual are swapped for the copied object's (`game.gd:949-1000`). {grab} locks you in
place (`game.gd:895-896`, `game.gd:1015-1025`), {slap} taunts early (`game.gd:897-898`).

One or two players are the **IT / hunters** (2 ITs from 8 players up, `round_mode.gd:58`,
`round_mode.gd:374-381`). Hunters count blind for a head start (`HEADSTART := 16.0` s after GO,
`game.gd:96`; blackout screen `game.gd:1439-1464`), then hunt: {grab} a suspect. Grabbing a disguised
prop **tags** it — the tagged prop joins the hunters as a helper (`game.gd:1094-1113`,
`credit_helper` `round_mode.gd:241-243`). Grabbing *real* scenery **stuns** the hunter
(`STUN_BASE := 1.5` + `0.75` per earlier miss, capped `STUN_MAX := 4.5`, `game.gd:101-103`,
`game.gd:1080-1091`).

Props are hunted by three tells:
- **Taunts** — every prop is forced to make a noise every `TAUNT_T := 20` s (`TAUNT_FAST := 10` s for the
  last quarter alive or the last `LATE_T := 20` s), `game.gd:97-99`, `game.gd:1124-1133`.
- **Scrapes** — moving faster than `SCRAPE_SPEED := 1.3` within `SCRAPE_R := 10` m of a hunter, or with
  voice level above `TALK_LEVEL := 0.03`, scrapes (a noise bots hear), `game.gd:104-106`, `game.gd:112`,
  `game.gd:1153-1174`.
- **Probe balls** — 6 tennis balls (`N_BALLS := 6`, `game.gd:113`) sit at `BALLS_AT` (`game.gd:169`,
  spawned `game.gd:766-776`). A ball hitting a prop at ≥ `BALL_HIT_V := 5.5` speed squeaks + knocks it
  (`game.gd:110`, `game.gd:1183-1204`); a ball hitting *real* scenery stuns the thrower
  (`BALL_MISS_STUN := 0.75`, `game.gd:111`, `game.gd:1206-1221`).

**Win condition (per round):** all props tagged → hunters win (`game.gd:1058-1060`); clock runs out →
every prop still hidden wins (`timeout_winners` `game.gd:632-636`). **Match:** best-of-3 rounds
(`ROUNDS := 3`, `round_mode.gd:51`; setting row 1/3/5, `game.gd:76`), points add up: an IT win gives each
IT `IT_WIN_POINTS := 2` + each tag-making helper `HELPER_POINTS := 1` (`round_mode.gd:56-57`,
`round_mode.gd:210-217`); a crowd win gives 1 to each surviving prop (`round_mode.gd:202-217`).

Mode identity: id `prop_hunt`, name "JUST A LAMP", type "1 vs All", players [3, 16], music "sneaky"
(`game.gd:52-58`) — but `audio/music.txt:15` gives prop_hunt its own manifest track
(Marty Gots a Plan, CC BY), and `Music.set_for` prefers manifest tracks over the shared set
(`scripts/music.gd:39-51`). How-to-play card: `META.card` (`game.gd:60-72`), rendered by `scripts/intros.gd`.

## 2. Files

| File | Role |
|---|---|
| `games/prop_hunt/game.gd` (2582 lines) | The whole mode: META, constants, level build, round logic, RPCs, client visuals, bots, all labs. Extends `scripts/modes/round_mode.gd` (`game.gd:1`). |
| `games/prop_hunt/procgen.gd` (892 lines) | Per-round house plan: cluster/slide/relocate generator + validator (`generate` `procgen.gd:419-434`, `validate` `procgen.gd:814-863`). Seed 0 = the classic `LAYOUT`. |
| `games/prop_hunt/*.ogg` (8 files) | Mode's own sounds: `taunt_squeak/giggle/honk/boing/kazoo`, `scrape`, `buzz`, `ding` (loaded from raw bytes, `game.gd:1299-1323`). |
| `scripts/modes/round_mode.gd` | Base class: round machine (countdown→play→post), 1 vs All points, IT picking, `end_round`, timeout, settings-lab hook. |
| `scripts/game.gd` | Entity spawn/despawn, 30 Hz snapshots, input RPCs + button bits, `_check_falls`, `fx`, `announce`. |
| `scripts/entities/player.gd` | Player body (RigidBody3D, mass 60, capsule r0.38 h1.7, `setup` `player.gd:241-263`), grab/knock/throw, `net_flags`. |
| `scripts/entities/prop.gd` | Prop entity (`setup` `prop.gd:109-147`): mass, friction, bounce, parts, model. |
| `scripts/build.gd` | Static geometry helpers: `box` `build.gd:433`, `wall` `build.gd:514`, `collider` `build.gd:291`, `barrier` `build.gd:705`, `fence_wall` `build.gd:418`. |
| `scripts/models.gd`, `scripts/model_hull.gd` | GLB model lookup + mesh-fitted convex colliders (`ModelHull.solid`, used via `_fitted`/`_deco` `game.gd:317-325`). |
| `scripts/audio.gd`, `scripts/fx.gd`, `scripts/music.gd` | Sound from raw OGG bytes (`audio.gd:1-16`, `Audio.at` `audio.gd:132`), particle one-shots (`fx.gd:86-110`, kinds incl. "poof" `fx.gd:162`), music sets. |
| `scripts/interp.gd` | Physics interpolation — where bodies are drawn (`interp.gd:13-27`, preloaded `game.gd:51`). |
| `scripts/bot_brain.gd` | Per-bot skill/reaction/aim_error (`bot_brain.gd:24-40`). |
| `scripts/bots.gd`, `scripts/spectator.gd` | Generic bot filler (`fill` `bots.gd:98`, `drive` `bots.gd:128`) and `drive_net_bots` (`spectator.gd:224`). prop_hunt is **not** in `NATIVE` (`bots.gd:30`) — it has its own bot AI via `bot_input`. |
| `scripts/procgen/{level_seed,seeded,walk}.gd` | Seed resolution (`level_seed.gd:79-95`), deterministic RNG, walkability checks (used by procgen validation). |
| `scripts/controls.gd` | Input action defaults (`controls.gd:8-33`). |
| `scripts/hitbox_audit.gd`, `scripts/bots_lab.gd`, `scripts/modes/round_settings_lab.gd` | Shared labs used by prop_hunt (see §10). |
| `lab.sh`, `tools/check_game.sh`, `tools/seed_sweep.py`, `tools/bot_match.sh` | Test harnesses (see §10). |

## 3. State (server-side variables)

All in `game.gd:234-272` unless noted:

- `found: Array` — tagged props this round; they help hunt (`game.gd:234`).
- `_disg: {pid → kind}` — disguised props and which KIND they copied (`game.gd:235`).
- `_locked: {pid → true}` — locked-in-place props (`game.gd:236`).
- `_orig_shape: {pid → [Shape3D, Vector3]}` — the player's real capsule + offset, saved before disguise
  (`game.gd:237`, swapped in `_disguise` `game.gd:949-1000`, restored in `_undisguise` `game.gd:1002-1013`).
- `_taunt_t / _last_taunt: {pid → seconds}` — forced-taunt timers (`game.gd:238-239`).
- `_use_cd / _scrape_cd: {pid → seconds}` — {use} cooldown (`USE_CD := 0.8`, `game.gd:109`) and scrape
  cooldown (`SCRAPE_CD := 0.8`, `game.gd:106`) (`game.gd:240-241`).
- `_miss: {pid → int}` — wrong grabs this round (drives stun escalation, `game.gd:242`).
- `_raw_b: {pid → buttons}` — last raw buttons, for edge detection (`game.gd:243`).
- `_decoys: Array` — entity ids of the real scenery (`game.gd:244`); `_balls: Array` — the 6 probe balls
  (`game.gd:245`); `_noises: Array` — recent `{pos, t}` taunts/scrapes/squeaks that bot hunters listen to
  (`game.gd:246`).
- `_bs: {}` — bot brains (`game.gd:247`); `_slots: {pid → pos}` — bot props' chosen hiding spots
  (`game.gd:248`).
- `_play_t / _now / _st_t: float` — round clock, mode clock, stun timer (`game.gd:249-252`).
- `_released: bool` — head start over; props may move (`game.gd:250`).
- `_headstart: float` — this round's head start (constant or lab-forced) (`game.gd:255`).
- `_raw_m: {pid → Vector2}` — last fresh unscaled move input (`game.gd:256`).
- `_orig_mass: {pid → float}` — body mass before the disguise (`game.gd:257`).
- `layout: Array` — this round's real scenery rows `[kind, x, z, yaw, base_y]`; seed 0 = the classic
  `LAYOUT` constant (`game.gd:180-216`, `game.gd:259`).
- `ph_seed: int` — the match seed (`--level-seed` / `--ph-seed` / `PH_SEED`; labs: 0) (`game.gd:260`,
  resolved via `LevelSeed.forced("ph", …)` `scripts/procgen/level_seed.gd:79-95`, called from
  `procgen()` `game.gd:699-711`).
- `round_seeds: Array` — each round's layout seed, shown in results (`game.gd:261`).
- `_gen` — the `Procgen` instance (server, made once) (`game.gd:262`); `plan: Array` — this round's house
  plan (9 small ints; `Procgen.CLASSIC_PLAN` default) (`game.gd:263`, `procgen.gd:149`).
- Results tallies: `tags_by`, `survived`, `wrong_by`, `taunts_by`, `hit_by`, `_side` (`game.gd:267-272`).

Client-side state (`game.gd:275-286`): `_cl` (last state packet), `_blind`/`_blind_lbl` (hunter blackout
CanvasLayer), `_cones` (hunter cone hats), `_tag_hidden`, `_looks` (pid → [kind, holder]), `_me_arrow`,
`_streams`/`_sfx_players`/`_sfx_i` (the mode's own sound pool).

## 4. Flow

### 4.1 Level build (every peer, deterministic)

`build_static` (`game.gd:301-312`) builds the classic shell: ground/grass, floors, `_build_walls`
(`game.gd:327-337`, `Build.wall`), `_build_fixtures` (`game.gd:341-352`: bookcase, bathtub, kitchen
counters, shelves; mesh-fitted colliders via `_fitted`/`_deco` `game.gd:317-325`), `_build_yard`
(`game.gd:423-434`: fence, patio, car, bushes), and `_build_dressing` (`game.gd:359-414`) — which is
**re-run every round** from the plan packet (§5). House bounds: `X0/X1 = ∓17`, `ZB = -13`, `ZF = -1`,
`ZY = 13`, wall height `H = 2.4` (`game.gd:159-164`). `kill_y = -6.0` (`game.gd:296`); falls are handled
by `scripts/game.gd:599-607` → `on_player_fell` / `on_prop_fell` (`game.gd:656-663`).

### 4.2 server_start (`game.gd:575-598`)

Reads the `round_time` setting, applies lab overrides (`_lab_bots` `game.gd:601-606`: 1/2/7 bots per
lab, head start forced to 3.0 s, `ph_hide` round = headstart+25, `ph_taunt` = headstart+66), spawns
`--ph-bots=N` bot players, and picks the first ITs. Debug args parsed at `game.gd:519-525`
(`--ph-bots`, `--ph-it`, `--ph-auto`, `--ph-kind`, `--ph-headstart`, `--ph-host-bot`, `--ph-me`,
`--ph-lab-n`; header docs `game.gd:43-45`).

### 4.3 Round machine (base class)

`round_mode.gd` runs: countdown (3 s) → play → post (3 s) → next round or match end (`server_tick`
`round_mode.gd:440-483`). `_pick_its` (`round_mode.gd:374-381`) chooses ITs — "fair" (fewest turns as IT
first) or "random" per the `it` setting (`game.gd:74`); forced via `_forced_its` (`game.gd:608-620`,
`--ph-it`). `setup_round(n)` (`game.gd:665-683`): undisguise everyone, clear state, generate the round's
layout (`_new_layout` `game.gd:713-723` — round seed `1 + Seeded.derive(seed, ["ph_round", n]) % 999999`,
`game.gd:707-710`), `_reset_scenery` (`game.gd:731-776`: despawn old decoys/balls, spawn the layout as
prop entities, spawn the 6 balls at `BALLS_AT`), then `_broadcast_state`.

### 4.4 server_tick (`game.gd:796-824`)

Per tick: `_ensure_its` (`game.gd:780-793` — keeps IT count right when players join/leave; 2 ITs from
8 players), `--ph-auto` instant-disguise debug, `super.server_tick(dt)` (round machine), then a 10 Hz
`_broadcast_state` (`game.gd:1250-1260`). `_drive_bots` (`game.gd:838-848`) feeds bot inputs through
`game.inputs` each tick. `_physics_process` (`game.gd:830-835`, priority 50 `game.gd:291`) clears the
players' `net_flags` bit 0 for props so the mode can re-read buttons.

### 4.5 Round tick (`game.gd:1042-1060`)

Once `_released` (head start over): `_tick_checks` (`game.gd:1064-1077` — grab results: `_tag`
`game.gd:1094-1113` / `_wrong` `game.gd:1080-1091`), `_tick_taunts` (`game.gd:1124-1133`),
`_tick_scrapes` (`game.gd:1153-1174`), `_tick_balls` (`game.gd:1178-1221`), then the win check:
all props tagged → hunters (`game.gd:1058-1060`). `end_round(winners)` (`game.gd:1028-1037`) tallies
`survived` and hands out points via the base class (`round_mode.gd:202-217`). Timeout →
`timeout_winners` = all remaining props (`game.gd:632-636`).

## 5. Networking

Transport: ENet, server-authoritative. Entity sync is shared: `_c_spawn`/`_c_despawn` reliable,
`_c_snap` 30 Hz `unreliable_ordered` in MTU-sized chunks with a full refresh every 30 snapshots
(`scripts/game.gd:708-757`, `SNAP_CHUNK := 32` `scripts/game.gd:712`). Client input: `_s_input` /
`_s_input_ex`, `any_peer`, `unreliable_ordered` (`scripts/game.gd:690-706`).

The mode's own RPCs — all `@rpc("authority", "call_remote", …)` (server → clients only):

| RPC | Reliability | Payload / effect |
|---|---|---|
| `_c_tell` (`game.gd:1279-1282`) | reliable | `text: String` — per-player instruction line ("HIDE!", "GO!", …) via `_tell` `game.gd:1272-1277`. |
| `_c_state` (`game.gd:1285-1289`) | unreliable_ordered | `d: Dictionary` `{its, f, d, lk, tt, hl, hide, ph, n, hp}` — ITs, found list, disguise map, locked list, taunt timers, head-start countdown, hiding flag, phase, round number, **house plan** `hp`. Sent 10 Hz + on change (`_broadcast_state` `game.gd:1250-1260`). Clients rebuild the round's floors/walls/big furniture from `hp` every packet (`game.gd:1288-1289` → `_build_dressing`), so late joiners catch up. |
| `_c_sound` (`game.gd:1292-1294`) | unreliable | `event, pos, size, pitch` — generic sounds via `Audio.at` (`scripts/audio.gd:132`). |
| `_c_sfx` (`game.gd:1299-1323`) | unreliable | `name, pos, pitch` — the mode's own .ogg files, loaded from raw bytes (`FileAccess.get_file_as_bytes` + `AudioStreamOggVorbis.load_from_buffer`) into a pool of 6 `AudioStreamPlayer3D` (unit_size 7, max_distance 45). |
| `_c_puff` (`game.gd:1326-1349`) | unreliable | `pos, kind` — `Fx.emitter` one-shot `GPUParticles3D` (kinds note/dust/poof/tag). |

Plus the shared `game.fx` → `_c_fx` broadcast (`scripts/game.gd:1073-1080`) and the mode's `_fx_all`
helper (`game.gd:528-533`). No client→server RPCs beyond the shared input path.

## 6. Physics and entities

Engine: Godot 4.7.2 with **Jolt Physics** at 60 Hz (`project.godot`).

- **Players** are `RigidBody3D`: mass 60, capsule `radius 0.38, height 1.7`, `collision_mask = 3`
  (layer 2 = player-only barriers), `meta "is_player"`, friction 0.8, `angular_damp 1.0`,
  `can_sleep = false` (`scripts/entities/player.gd:241-263`).
- **Disguise** swaps the player's `CollisionShape3D.shape` at runtime to a chamfered
  `ConvexPolygonShape3D` of the copied kind (`disguise_shape` `game.gd:988-999`, `CHAMFER := 0.12`
  `game.gd:987`; bottom edges cut so the disguise can ride 5 cm lips — playtest note `game.gd:984-986`), repositions it
  to `(0, -0.85 + size.y*0.5, 0)` (`game.gd:958`), and sets body mass to the KIND's mass (`game.gd:965`).
  Server-side only; clients get the visual via the state packet (§8).
- **Lock** = `axis_lock_angular_x/y/z` on the body (`_set_lock` `game.gd:1015-1025`).
- **Decoys and balls** are `"prop"` entities (`scripts/entities/prop.gd`, `setup` `prop.gd:109-147`):
  `RigidBody3D` with mass/friction/bounce from the spawn dict. Balls: sphere r0.12, mass 0.6,
  bounce 0.55 (`game.gd:766-776`). The `"ball": true` flag on balls (`game.gd:772`) is **inert** —
  nothing reads it.
- **Statics**: `Build.box`/`wall`/`collider` make `StaticBody3D` on layer 1 (`scripts/build.gd:291`,
  `433`, `514`); `Build.barrier` is layer 2, mask 0 — players collide, flying things pass
  (`scripts/build.gd:705-707`). Mesh-fitted colliders from GLB models via `ModelHull.solid`
  (`scripts/model_hull.gd:148-175`) for bathtub/sofa/car/bushes (`game.gd:317-318`, `345`, `396`, `414`,
  `432`).
- **No joints, no vehicles** anywhere in this mode.
- **Queries**: `intersect_shape` (mask 1) in `find_slot` (`game.gd:1749-1758`) to check a hiding spot is
  free; `intersect_ray` for hunter line-of-sight in `_bot_look` (`game.gd:1999-2002`).
- **Falls**: `kill_y = -6.0` (`game.gd:296`); `scripts/game.gd:599-607` calls `on_player_fell` /
  `on_prop_fell` (`game.gd:656-663`).
- **KINDS** (`game.gd:135-157`): 19 disguise kinds, each `{model, size, mass, speed}` — furniture
  (chair, lampRoundFloor, toilet, trashcan, pottedPlant, cardboardBoxClosed, kitchenFridge, kitchenStove,
  washer, televisionVintage, speaker, loungeChair, kitchenMicrowave), survival (barrel, bucket), car
  (cone, debris-tire), plus **gnome** and **grill** assembled from part lists (`GNOME_PARTS`
  `game.gd:117-125`, `GRILL_PARTS` `game.gd:126-134`).

## 7. Player input

Button bits (shared, `scripts/game.gd:612`): 1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake,
64 rotate, 128 reload, 256 crouch. Actions/defaults (`scripts/controls.gd:8-33`): WASD/arrows move,
Space jump, LMB grab, RMB slap, E use, Shift sprint.

`_filter_inputs` (`game.gd:871-917`) is where the mode redefines the controls:

- **Props**: {use} (bit 8) → disguise attempt (`_try_disguise` `game.gd:920-940`, reach `USE_R 4.5`,
  cone `USE_ANG 26°`, cooldown `USE_CD 0.8`); {grab} (bit 2) → toggle lock; {slap} (bit 4) → taunt now
  (min gap `TAUNT_MIN_GAP := 2.0`, `game.gd:100`). Bits 2|4|8 are then **cleared** so the shared player
  script doesn't also grab/slap. Move is scaled by the KIND's `speed` (fridge < 0.7 → no jump); locked →
  zero move + clear bits 1|16.
- **Hunters**: {grab} passes through (bit 2 kept); {slap} bit 4 cleared when empty-handed
  (`game.gd:886-891`).
- Edge detection uses `_raw_b` (`game.gd:243`); prompts per role via `prompt_for` (`game.gd:1368-1408`).

## 8. Visuals / audio built

- **Disguise visuals**: `make_look` (`game.gd:1574-1591`) builds the kind's model under the puppet and
  hides `player._visual`; `_update_looks` (`game.gd:1497-1547`) keeps them in sync from the state
  packet; `_update_marker` (`game.gd:1550-1571`) repositions the name marker above the disguise.
- **Hunter cone hats** (`_update_cones`/`_make_cone` `game.gd:1595-1637`) mark ITs and tagged helpers;
  `_me_arrow` (`game.gd:1524-1544`) points the local player at their target.
- **Tag hiding**: tagged props' `Label3D` name tags get `layers = 0` so hunters can't see them
  (`_update_tags` `game.gd:1469-1485`, restored in `_exit_tree` `game.gd:1640-1645`).
- **Hunter blackout**: `_update_blind` (`game.gd:1439-1464`) — a CanvasLayer covering the screen while
  the head start counts.
- **Camera**: per-role rig yaw/pitch (`_process` `game.gd:1411-1436`); `cam_dist = 8`, `cam_pitch = -42`
  (`game.gd:293-294`). Vote-menu shot cam: `META.shot_cam` `game.gd:80`.
- **HUD**: round_lines "PROPS LEFT %d" (`game.gd:1224-1226`), center "HIDE! %d" countdown
  (`game.gd:1229-1233`), awards via `extra_results` (`game.gd:1236-1245`: tags, survives, wrong grabs,
  taunts, ball hits).
- **Audio**: the mode's 8 .ogg files played through the raw-bytes pool (§5 `_c_sfx`); generic sounds
  (`poof`, jingles) via `Audio.at` (`scripts/audio.gd:132`, loads from `res://audio/<event>/` at
  runtime — `audio.gd:1-16` explains why: content.pck updates without a new .exe). Music: "sneaky"
  request (`game.gd:56`) but the manifest gives prop_hunt its own track (`audio/music.txt:15`;
  `Music.set_for` `scripts/music.gd:39-51`).
- **Particles**: `Fx.emitter` one-shot `GPUParticles3D` for note/dust/poof/tag (`game.gd:1326-1349`,
  `scripts/fx.gd:86-110`, `162`).

## 9. Bots

All bot AI lives in `game.gd:1650-2100`, driven through the shared input path: `bot_input(pid, t)`
(`game.gd:1650-1657`) is called by `Spectator.drive_net_bots` (`scripts/spectator.gd:224`) /
`_drive_bots` (`game.gd:838-848`), same input format as a person (`m`, `a`, `b`). prop_hunt is **not** in
`Bots.NATIVE` (`scripts/bots.gd:30`), so generic filler (`bots.gd:98`) doesn't touch it; the mode's own
AI fills in (`server_start` `--ph-bots`, `game.gd:575-598`).

- **Skill**: `BotBrain.skill(pid)` 0.35–1.0 (`scripts/bot_brain.gd:24`); labs pin 0.7 except `ph_bots`
  (`game.gd:1785`, `game.gd:1868`).
- **Bot props** (`_bot_prop` `game.gd:1783-1838`): pick a hiding slot with `find_slot` (`game.gd:1713-1763`
  — a cluster of 2+ look-alikes within `SPOT_R 3.5`, checked with a physics shape query), disguise, walk
  to it, lock. After a taunt they may relocate (skill×0.7 chance); bolt if a hunter comes within 3 m
  ((1−skill)×0.02 chance per tick).
- **Bot hunters** (`_bot_hunt` `game.gd:1866-1959`):
  - `_bot_listen` (`game.gd:1963-1982`) — hears noises ≤ 22 m with skill-based position error.
  - `_bot_look` (`game.gd:1986-2007`) — LOS raycast; moving props are suspects.
  - `_bot_suspect` (`game.gd:2011-2048`) — scores candidates: hot (recent noise) −10/m, moving −7,
    noise, classic off-spot −2.5; thresholds `HOT := -3.5` (grab), `WARM := -0.8` (ball probe)
    (`game.gd:1853-1854`).
  - **Ball probes**: throws a ball at a lukewarm suspect with `BotBrain.aim_error` (`game.gd:1927-1935`).
    ⚠ The header comment at `game.gd:49` says "Bot hunters never throw balls" — that is **stale**; the
    code throws them every match (`docs/designs/bots.md:73` confirms "balls used every match").
  - `_bot_sweep` (`game.gd:2065-2086`) patrols `SWEEP` points (`game.gd:1851-1852`) when nothing turns up.
- **Navigation**: `_route` via `DOORS`/`BATH_DOOR` waypoints (`game.gd:1666-1683`, `174-175`), `_steer`
  with stuck handling (`game.gd:1686-1700`).

## 10. Labs

prop_hunt has **no dedicated `*_lab.gd` files** — every `ph_*` lab is a function inside `game.gd`,
driven by `Net.lab` (set by `--lab=`). Shared labs live in `scripts/`.

Mode labs (dispatch in `server_start` `game.gd:577-590`; `META.labs` list `game.gd:81`):

| Lab | What it does |
|---|---|
| `ph_disguise` | become a chair, change into a plant, lock; collider + speed + client visual (`_lab_drive` `game.gd:2102-2181`). |
| `ph_wrong` | grabbing real scenery stuns the hunter, nobody tagged. |
| `ph_tag` | grabbing a disguised prop tags it, the hunter wins. |
| `ph_taunt` | taunts fire on their own, faster for the last prop. |
| `ph_hide` | a still, locked prop next to its cluster survives a hunter circling 3 m away and wins. |
| `ph_match` | 8 players, 2 hunters, a whole bot match ends with a winner (`_lab_round_end` `game.gd:2277-2356`). |
| `ph_rules` | disguise mass, single move scaling, talk scrape, ball-on-scenery stun, helper credit, card (`_lab_rules` `game.gd:2374-2455`; fake talker via `_lab_talk` `game.gd:258`, `2406-2411`). |
| `ph_procgen` | generator + validator over 200 seeds (`_lab_procgen` `game.gd:2461-2582`, sweep size via `PH_SWEEP_N` env, default 200). |
| `ph_step` | small disguises (gnome, bucket, microwave, box, cone) walk grass→patio (`_lab_step` `game.gd:2189-2214`). |
| `ph_bots` | 8 players on generated houses; bot quality check (`_lab_bots` `game.gd:601-606`; `PROCGEN_LABS` `game.gd:726`). |
| `prop_hunt_settings` | delegates to the shared `scripts/modes/round_settings_lab.gd` (hook `round_mode.gd:444-447`). |

Shared labs: `bots_prop_hunt` → `scripts/bots_lab.gd` (match must end within `END_BY := 225.0` s,
`bots_lab.gd:14-15`); `hitbox_fit_prop_hunt` → `scripts/hitbox_audit.gd` (visual budget
`FIT_BUDGET` `hitbox_audit.gd:38`).

Harnesses: `lab.sh:82` maps `ph_procgen` → mode `prop_hunt`; `tools/check_game.sh` runs the smoke match
+ every `META.labs` entry headless (`tools/check_game.sh:36-66`); `tools/seed_sweep.py` sweeps a mode's
labs over seeds (`--mode=prop_hunt --labs=ph_procgen`, `seed_sweep.py:142-146`); `tools/bot_match.sh`
plays a bots-only ENet match.

### Procgen (`games/prop_hunt/procgen.gd`)

Seed 0 = the classic `LAYOUT` (`game.gd:180-216`). Each round derives a seed
(`game.gd:707-710`); the match seed comes from `LevelSeed.forced("ph", …)`
(`scripts/procgen/level_seed.gd:79-95`: `--level-seed` / `--ph-seed` / `PH_SEED`). `generate`
(`procgen.gd:419-434`, `MAX_ATT := 16` attempts, falls back to classic): clusters classic pieces
(`_make_clusters` `procgen.gd:193-243`, same-kind pieces within `LINK := 1.4` m), swaps kinds within
`FAMILIES` (`procgen.gd:75`), jitters counts ±`COUNT_VAR := 0.15`, slides/relocates clusters
(`RELOC_P := 0.35`, `MOVE_ROOM_P := 0.3`), then `validate` (`procgen.gd:814-863`): kind counts
(`MIN_COPIES := 2`), total ±`TOTAL_VAR := 0.12`, spot coverage ≥ `SPOTS_MIN := 0.7`, OBB overlap checks,
walkability via `scripts/procgen/walk.gd`, and hunter reach (`REACH_R := 1.6`). The 9-int plan rides in
the state packet (`"hp"`); every peer rebuilds dressing from it (`game.gd:1288-1289`).

## 11. Port risks

Things a Unity/C# port must reproduce carefully — mostly engine-specific behaviour:

1. **Runtime collider swap (Jolt).** Disguise replaces the player's `CollisionShape3D.shape` under a
   live `RigidBody3D` (`game.gd:949-1000`) and changes mass (`game.gd:965`). Jolt must accept the swap
   without a body rebuild; the chamfered `ConvexPolygonShape3D` (`game.gd:988-999`) has to behave —
   the 5 cm bottom-edge cut exists specifically so disguises ride small lips (playtest note
   `game.gd:984-986`). Unity equivalent: swap a `PhysX`/`BoxCollider`-derived convex on a `Rigidbody`,
   re-tune mass/inertia, and re-test resting contact on lips.
2. **Axis locks.** `_set_lock` uses `axis_lock_angular_x/y/z` (`game.gd:1015-1025`) — a Jolt/Godot
   rigidbody feature; Unity needs `Rigidbody.constraints = FreezeRotation` (and the lock must be
   network-visible, it is: `lk` in the state packet).
3. **Knock/impulse feel.** Stuns and ball knocks apply impulses to disguised bodies whose mass now
   equals the copied kind's (`game.gd:965`, `game.gd:1188-1221`). Mass changes make impulse responses
   very different per kind — retune, don't port numbers blindly.
4. **Grab reach on fakes.** `player.gd` decides grab reach from the target's size (`REACH := 2.0`
   `scripts/entities/player.gd:30`, `_size_of` `player.gd:1410`). The mode header flags this as
   **"Not done: grab reach on a fake vs the real thing"** (`game.gd:49`) — a disguised player's hitbox
   and its visual size disagree; the port should decide deliberately whether reach uses the capsule or
   the disguise.
5. **`Label3D.layers = 0` tag hiding** (`game.gd:1469-1485`) is a render-layer trick; Unity needs the
   equivalent (layer culling or disabling the renderer) and must restore it on mode exit
   (`game.gd:1640-1645`).
6. **Raw-bytes OGG loading.** `_c_sfx` loads `.ogg` from bytes at runtime
   (`FileAccess.get_file_as_bytes` + `AudioStreamOggVorbis.load_from_buffer`, `game.gd:1299-1323`) so
   sounds ship in content updates (`scripts/audio.gd:1-16`). Unity: `AudioClip.Create` from bytes or a
   similar hot-load path; the 6-player pool with unit_size 7 / max_distance 45 is the tuning to keep.
7. **RPC reliability mix.** State is `unreliable_ordered` at 10 Hz and self-heals (the plan rides in
   every packet, `game.gd:1285-1289`); sounds/puffs are lossy `unreliable`; tells are `reliable`
   (§5). Snapshots are chunked to fit one MTU (`scripts/game.gd:708-712`). A Unity transport (Netcode
   for Unity / Mirror / NGO) must keep the same lossy-vs-reliable split or the mode will stutter or
   desync.
8. **Physics interpolation.** Bodies are drawn at interpolated positions (`scripts/interp.gd:13-27`,
   `game.gd:51`) with teleport detection on snapshots > 8 m (`scripts/game.gd:775-790`). Port the
   interpolation, not the raw physics transforms, or 30 Hz snapshots will look choppy.
9. **Deterministic procgen.** `ph_procgen` validates 200 seeds (`game.gd:2461-2582`); the generator is
   pure integer/float math over `Seeded` RNG (`scripts/procgen/seeded.gd`). Port it bit-exact (same RNG
   algorithm, same float order) or the validated seed corpus is meaningless.
10. **Godot-only APIs to replace:** `OS.get_cmdline_user_args`/`get_environment` (debug args + `PH_SEED`
    / `PH_SWEEP_N`, `game.gd:519-525`, `game.gd:2461+`), `CanvasLayer` blackout (`game.gd:1439-1464`),
    `GPUParticles3D` pools (`scripts/fx.gd:86-110`), `AudioStreamPlayer3D` pooling, `Label3D`,
    `MeshInstance3D` + GLB loading via `scripts/models.gd`, and `ModelHull` mesh-fitted colliders
    (`scripts/model_hull.gd:148-175`).
11. **Shared-file dependencies.** The mode leans on `scripts/entities/player.gd` (grab/throw/knock,
    `net_flags`), `scripts/modes/round_mode.gd` (the whole round machine + 1 vs All points),
    `voice_level` for the talk scrape (`scripts/voice.gd:590`, `game.gd:1161`) and the shared input
    RPCs. A port must bring those along or re-implement them — the mode file alone is not enough.
12. **Voice-driven scrape.** `voice_level(pid) > TALK_LEVEL` near a hunter scrapes like moving does
    (`game.gd:112`, `game.gd:1153-1174`) — requires a working voice-loudness pipeline on the client
    side (relay + RMS, `scripts/voice.gd:588-594`).