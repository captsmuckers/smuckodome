> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# SENTAI vs KAIJU — Unity Port Notes

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Names and file:line citations were
> checked against the code; verify before relying on a detail. This is a text-only reading of the repo —
> no binary assets (.ogg/.png/.import) were opened.

Add-on mini-game at `games/sentai/`. A 1-vs-All physics party game: one player is the **kaiju** (a giant
rubber-suit monster), everyone else is the **squad** (six colour-coded "TEIEN SENTAI YARDRANGER" heroes on
foot who can GATTAI into a giant robot, DAI-YARDOH). One match = one fight in three phases (street → giant →
final form). Design: `docs/designs/sentai_kaiju.md`. Base class: `scripts/modes/round_mode.gd`
(`games/sentai/game.gd:1`).

---

## 1. Summary

**What the players do.** The kaiju starts human-size, grows into a 13 m giant, then a 17 m final form, and
tries to flatten the procedurally-built cardboard city. The squad fights it on foot (punch chains, heavy
charge, dive kick, blaster, dodge roll, per-colour specials, team attacks), then presses **use** on the beat
together to GATTAI into a robot whose limbs are the pilots' bodies. The robot punches, guards/parries, fires
head beam / cannon / leg stomps, fills an EMBLEM gauge for a chest-buster, and opens a FINAL ATTACK window.

**Win conditions** (`games/sentai/game.gd`):
- **Kaiju wins** when the flattened share of the city reaches `CITY_TARGET` = 0.7 (`:79`, checked in
  `_check_end` `:968`), or when the clock burns the city down (see below).
- **Squad wins** by landing the FINAL ATTACK (`K[tp].st = 4`, defeated, `:2152`–`:2165`).
- **Clock:** after `MATCH_T` = 420 s (`:76`) the city starts burning — one building per `BURN_EVERY` = 0.8 s
  (`:77`, `:981`–`:995`) — so the match always ends on a win condition. `HARD_CAP` = 540 s (`:78`) is a
  backstop only; `timeout_winners()` returns the kaiju (`:329`–`:330`).

**Match shape.** "1 vs All": the kaiju is IT for the whole match and rotates between matches (fewest turns
first, handled by the round machine). Filler bots top the squad up to `FILL_TO` = 6 total (`:212`,
`server_start` `:627`).

---

## 2. Files

| File | Role |
|------|------|
| `games/sentai/game.gd` | The whole mode: state, RPCs, all gameplay, bots. `extends round_mode.gd` (`:1`). |
| `games/sentai/look.gd` | Procedural model builders (kaiju, robot, suits, FX). All code-built primitives. |
| `games/sentai/view.gd` | Client-side drawing from synced state, camera pull-out, hit-stop/shake/FOV, sky, theme song. |
| `games/sentai/ui.gd` | Control-based HUD, captions, impact frames, speed lines, cut-ins, sync pips/beat ring. |
| `games/sentai/labs.gd` | Lab scenarios + screenshot setups (`sentai_*` labs). |
| `games/sentai/procgen.gd` | Procedural city generator + validator (deterministic, seed-driven). |
| `games/sentai/practice_lab.gd` | `prematch_sentai_*` practice labs. |
| `games/sentai/theme.ogg` | Theme song (binary; loaded at runtime, see §8). |
| `audio/st_*/` | 103 `st_*` SFX event directories (binary). |
| `audio/music/sentai_street.ogg` | Street music (binary; `audio/music.txt:52`). |

Supporting infrastructure read for this report: `scripts/modes/round_mode.gd`, `scripts/game.gd`,
`scripts/entities/player.gd`, `scripts/net.gd`, `scripts/build.gd`, `scripts/modes/mode.gd`,
`scripts/procgen/level_seed.gd`, `scripts/procgen/seeded.gd`, `scripts/interp.gd`, `scripts/cosmetics.gd`,
`scripts/audio.gd`, `scripts/music.gd`, `scripts/fx.gd`, `scripts/bots.gd`, `scripts/bot_brain.gd`,
`scripts/camera_rig.gd`, `lab.sh`.

---

## 3. State

All gameplay state lives in plain dictionaries on the mode instance (server-authoritative). No scene-tree
state is authoritative; the client only draws.

### 3.1 Kaiju — `K[pid]` (dict built in `setup_round`, `:777`–`:780`)

| Field | Meaning |
|-------|---------|
| `st` | State machine: 0 human / 1 growing / 2 giant (form 1 or 2) / 3 kneeling (final-attack window) / 4 defeated / 5 falling+rising (comment `:236`–`:238`). |
| `wind` | Current wind-up kind: 1 claw, 2 sneeze, 3 slam, 4 sweep beam, 5 tail sweep. |
| `hp` | Current HP (see below). |
| `sq` | Squad index this kaiju faces. |
| `n` | Squad size (for HP scaling). |
| `pt` | Seconds into this phase's fight (drives TIRE, `:1039`). |
| `air`, `jn` | Airborne flag / juggle count (for hero juggling, `k.jn < 5`). |
| `kphase()` | Derived phase 0/1/2 (`:913`–`:921`). |

**HP** (`:88`–`:91`): `SMALL_HP = [1050, 360]`, `GIANT_HP = [1300, 100]`, `FINAL_HP = [1100, 90]` —
`[base, per-hero]`. Scaled by `_squad_w` (people weight; `PERSON_W = 0.55`, `:95`, `:2036`) and by the
`tire()` damage ramp (`:2021`–`:2023`; `TIRE` table `:97` — after N seconds of a phase the kaiju tires and
takes +1x damage per the second number of seconds more). HP is recomputed on phase change (`:1078`, `:1100`).

### 3.2 Squad / robot — `SQ[k]` (dict built in `_new_squad`, `:814`–`:819`)

| Field | Meaning |
|-------|---------|
| `open` | GATTAI sync window: 0 closed / 1 open (combining) / 2 FINAL ATTACK window. |
| `pos` | Robot anchor position. |
| `slots` | Which pilot occupies each of `SLOTS` = `["head","arm_r","arm_l","leg_r","leg_l","cannon"]` (`:215`). |
| `pips` | Sync pips (how many pilots have pressed). |
| `sup` | SUPER GATTAI flag (final form out, `:2119`–`:2134`). |
| `gauge` | EMBLEM gauge 0..1 (`GAUGE_PER_DMG = 1/70`, `:172`, filled at `:1447`). |
| `st` | Robot state; `st = 4` = defeated (squad win, `:2152`–`:2165`). |

### 3.3 Heroes on foot — `h` per player (built in `_new_hero`, `:785`)

Fields include `sq` (squad), `ci` (colour index), `armed`, `max`, `mv` (current move kind), `mv_n`,
`charge`, `invuln`, `hold` (heavy-charge hold time), `blast_cd`, `heavy_cd`, `face_t`. Move kinds map to
Kenney animations via `MV_ANIM` (`:144`–`:146`).

### 3.4 City

`_flat` (flattened value), `city_total` (total value), building list with per-building HP (`_bhp`, `:573`).
Flattened share `_flat / city_total` is the kaiju win metric (`:968`).

---

## 4. Flow

Driven by the round machine (`scripts/modes/round_mode.gd`) plus the server tick (`scripts/game.gd`).

1. **`server_start`** (`:627`–`:663`): fills bots to `FILL_TO` = 6 with filler pids from 940
   (`_fill_to`, `:695`–`:715`; names `FILLER_NAMES`, `:213`). Calls `_repick` for the kaiju after bodies
   spawn (`_repick_kaiju`, `:425`–`:461`).
2. **`setup_round`** (`:730`–`:782`): builds `K[pid]` (`:777`–`:780`) and `SQ[k]` (`:814`–`:819`), spawns
   heroes, resets city.
3. **`round_tick`** (`:926`–`:959`): computes `pressed = b & ~prev` (edge-triggered buttons), drives
   `_kaiju_tick` / `_giant_tick` / `_hero_tick` / `_squad_tick` / `_robot_tick`, sends state at 15 Hz.
4. **`server_tick`** (`:674`–`:691`): the physics tick driver (see §6).
5. **`_check_end`** (`:962`–`:995`): win conditions (city share, final attack, burn-down).
6. **`end_round`** (`:822`–`:831`): awards points (IT-win points via round machine, `round_mode.gd:202`–`:226`).
7. **`on_player_left`** (`:841`–`:856`) / **`_assign_late`** (`:793`–`:811`): handle joins/leaves mid-match.

**Round machine hooks** (`scripts/modes/round_mode.gd`): `end_round` (`:202`), `_timeout` (`:487`),
`timeout_winners()` override (`game.gd:329`), `match_winners()` (`:580`). `is_over()` is
`time_left == 0.0` (`mode.gd:88`–`:89`).

---

## 5. Networking

Server-authoritative. All mode RPCs are in `games/sentai/game.gd`. Player bodies use the generic player sync
(`net_apply`, `_s_input_ex`, `scripts/game.gd:697`–`:698`, `:781`–`:796`).

### 5.1 RPC table

| RPC | Line | Mode | Purpose |
|-----|------|------|---------|
| `_c_seed(s)` | `:396`–`:397` | authority / reliable | City seed (one per match). |
| `_c_st(d)` | `:2724`–`:2725` | authority / **unreliable_ordered** | 15 Hz state dict (see §5.2). |
| `_c_cap(text, sub, c, vo)` | `:2731`–`:2732` | authority / reliable | Caption / subtitle. |
| `_c_snd(ev, at, size, pitch, ui)` | `:2750`–`:2751` | authority / reliable | Sound event. |
| `_c_fx(kind, a, b, c, size, word)` | `:2767`–`:2768` | authority / reliable | One-off visual effect. |
| `_c_flat_all(list)` | `:2780`–`:2781` | authority / reliable | Full flattened-building list (re-sync). |
| `_lab_seed_rep(s, lh, bh)` | `:3246`–`:3247` | any_peer / reliable | Lab-only seed report. |
| `_s_net_report(d)` | `:3252`–`:3253` | any_peer / reliable | Lab-only net report. |

### 5.2 State channel `_c_st` (the hot path)

Sent by `_send_state` (`:2599`–`:2642`) at 15 Hz. Row layouts are documented at `:2606`–`:2639`. Top-level
keys: `k` (kaiju), `s` (squad), `h` (heroes), `ct` (city total), `tg` (target), `rt`/`bt` (robot), `ph`
(phase), `bn` (burn). Example rows:
- **kaiju**: `[0]pid [1]st [2]hp [3]grow [4]yaw ... [11]form [12]wind [16]kphase [17]sq`.
- **squad**: `[0]st [2]pos [5]slots [8]open [9]pips [12]sup [14]gauge`.
- **hero**: `[sq, ci, armed, max, mv, mv_n, charge, invuln]`.

This is the only unreliable channel — it's a snapshot, so dropped packets just mean a stale frame.

### 5.3 One-off fan-out `_fx_all` (`:2645`–`:2651`)

For captions/sounds/FX/flat-list: if not a dedicated server, `callv` locally; then `rpc_id` to
`Net.audience()` = players + spectators (`scripts/net.gd:372`). Reliable, so these never drop.

### 5.4 Seed handshake

City seed arrives via `_c_seed` (`:396`) and the generic level-seed handshake (`scripts/procgen/level_seed.gd`,
`_c_seed`). Both server and clients run the same deterministic `procgen.gd` from the seed, so the city is
identical everywhere without syncing geometry.

---

## 6. Physics and entities

### 6.1 Players are RigidBody3D capsules

`scripts/entities/player.gd:250`–`:263`: radius 0.38, height 1.7, mass 60, friction 0.8,
collision_mask 3. The mode interacts with them through the player API:
- `p.knock(t)` (`game.gd:296`, `player.gd:296`–`:298`) — knock-out timer + release.
- Direct `linear_velocity` writes (launches, flings, dive kicks).
- `p.freeze` / `p.freeze_mode` — parking pilots (`_park`, `:872`–`:880`, uses `FREEZE_MODE_KINEMATIC`).
- `p.frozen` (`:141`), `p.button_mask` (`:173`, `:1493`), `p.grab_immune` (`:210`).
- `p.face_aim` (`:198`, `:1495`), `p.last_v`, `p._air_t` (`:178`, ground ray for airtime), `p.aim_flat`
  (`:133`), `p.net_flags` (`:122`).

### 6.2 Buildings

StaticBody3D + BoxShape3D (`_building`, `:479`–`:515`). On flatten, the collision layer/mask is toggled
1↔0 (`_show_building`, `:588`–`:592`) so the body becomes a visual-only wreck. Building HP via `_bhp`
(`:573`); damage `_hit_building` (`:1395`), crush `_crush` (`:1409`), flatten `_flatten` (`:1417`).

### 6.3 Giants and robot are NOT physics entities

The kaiju and DAI-YARDOH have no RigidBody3D of their own. Their positions are carried by the parked pilot
bodies (kinematic-frozen at `s.pos + GIANT_Y`, `_park_pilots` `:2218`–`:2225`). This is a deliberate
simplification: the giant "is" the synced state, drawn by `view.gd`/`look.gd`, not simulated.

### 6.4 World bounds

A `wall_in` barrier on collision layer 2 keeps players in the city (`scripts/modes/mode.gd:227`,
`scripts/build.gd:705`–`:707`). `_clamp_city` (`:1331`) clamps giant positions.

### 6.5 No joints, no vehicles, no props

This mode uses none of the prop/vehicle/joint systems. Everything is either a player capsule, a static
building, or pure state.

---

## 7. Player input

Input bits are defined in `scripts/game.gd:641`–`:659` and packed into `{"m","r","a","b",...}`
(`:694`, `:701`):

| Bit | Action | Sentai use |
|-----|--------|------------|
| 1 | jump | jump / UKEMI tech / kaiju slam |
| 2 | grab | blaster / robot guard |
| 4 | slap | punch / kaiju claw / robot fire |
| 8 | use | pose / GATTAI / FINAL ATTACK / EMBLEM BUSTER / kaiju sweep-sneeze-beam |
| 16 | sprint | (unused) |
| 32 | brake | (unused) |
| 64 | rotate | (unused) |
| 128 | reload | (unused) |
| 256 | crouch | dodge roll |

`m` = move / giant legs, `a` = aim. The mode sets `p.button_mask = FOOT_MASK` (`:142`, `:1493`) to disable
the body's own grab/slap/use/crouch so the mode reads those buttons itself. Contextual prompts come from
`prompt_for` (`:2816`–`:2856`).

**Hero moveset** (`_hero_acts`, `:1476`–`:1561`):
- Punch chain 4/5/6 + LAUNCHER 9 (`:102`–`:103`; `_punch` `:1750`–`:1812`, `_launch` `:1816`–`:1829` with
  `kb.knock()` + upward velocity). Juggles while `k.air > 0` (`k.jn < 5`).
- HEAVY charge (`HEAVY_T = 0.3`, `HEAVY_FULL = 1.0`, `:126`–`:127`; `_heavy` `:1647`–`:1693`).
- DIVE KICK (`_dive` `:1698`, `_dive_tick` `:1707`–`:1747`).
- Blaster (`_blast` `:1608`–`:1643`, `BLAST_R = 16`, `:132`).
- Dodge roll (`_roll` `:1590`–`:1604`), UKEMI tech (`_tech` `:1573`–`:1586`).
- POSE + per-colour SPECIALS (`SPECIALS = ["KICK","SPLASH","THUNDER","CYCLONE","HEART ARROW","BUSTER"]`,
  `:124`; `_pose` `:1876`–`:1913`, `_special` `:1917`–`:1994`).
- Team attacks: RAINBOW BURST (`_connect` `:1834`–`:1851`, `_team_attack` `:1854`–`:1871`).

**Robot controls** (`_robot_tick`, `:2234`–`:2463`): legs agree/trip (`:2250`–`:2278`), movement
`ROBOT_SPEED = 3.4` / `ROBOT_ACCEL = 6.0` (`:158`–`:159`), arms wind `ARM_WIND = 0.42` → land
`ARM_LAND = 0.54` (`:165`–`:166`), guard/parry `PARRY_T = 0.35` (`:170`), EMBLEM BUSTER (gauge `:172`,
`BUST_WIND/BUST_T/BUST_DMG` `:173`–`:175`), head beam / cannon / leg stomps (`:2387`–`:2429`), FINAL ATTACK
window (`s.open == 2`, sync `pr & 8`, majority after `FINISH_MAJORITY_AT = 4.0`, `:209`; `FINISH_ANIM = 3.6`,
`:210`). SUPER GATTAI when final form out (`:2119`–`:2134`, `SUPER_T = 3.0`, `:155`).

**GATTAI sync** (`s.open == 1`): `_sync_ok` (`:2066`–`:2077`) requires everyone's press within `SYNC_WIN = 1.0`
(`:150`), loosens to `SYNC_WIN_LATE = 2.0` after `SYNC_LOOSEN = 12` s (`:151`–`:152`), forced at
`SYNC_FORCE = 20` s (`:153`). On success `_combine` (`:2170`–`:2215`) assigns slots by hero colour index into
`SLOTS` (`:215`) and parks the pilots (`_park`, `:872`–`:880`).

---

## 8. Visuals / audio

### 8.1 All models are code-built primitives (`look.gd`)

No imported meshes. `look.gd` builds everything from BoxMesh/SphereMesh/CylinderMesh:
- `kaiju` (`:72`–`:113`), `kaiju_final` with `OmniLight3D` (`:142`–`:174`), `pose_kaiju` (`:119`),
  `glow_kaiju` (`:178`), `breath_beam` (`:189`).
- `robot` hierarchy Body/Torso/limbs + Emblem/Saber/Super (`:235`–`:301`), `pose_robot` (`:338`),
  `buster_beam` (`:439`), `helmet` (`:481`), `belt` (`:491`).
- FX: `boom` (`:502`), `beam` (`:527`), `sparks` (`:547`), `dust_ring` (`:582`), `launch_streak` (`:608`),
  `aura` (`:629`), `pop_word` (`:646`).
- Generated window texture (`window_tex`, `:671`–`:689`), triplanar building material (`building_mat`,
  `:692`–`:703`).

Materials use `StandardMaterial3D` with emission/glow (`look.mat`, `:10`). The shared "toy diorama" look
(soft toon + ink outlines) comes from `scripts/build.gd` (`ink()` `:242`, `OUTLINE_SHADER` `:175`,
`material_overlay`).

### 8.2 Client view (`view.gd`)

- Hit-stop / shake / FOV kick **never touch physics** (`:7`–`:10`, `:109`–`:127`); they're pure client feel.
  `shake`/`fov_kick` decay at `:149`–`:150`, applied as camera jitter + `rig.extra_fov` at `:151`–`:152`.
- The camera always stays the player's; it only pulls out for giants (`dist_max = [16, 40, 50]`, `:236`).
- Painted sky per phase (day/sunset/red night, `_sky` `:581`–`:587`, colours `:45`–`:46`).
- Theme song: played via `FileAccess.get_file_as_bytes("res://games/sentai/theme.ogg")` +
  `AudioStreamOggVorbis.load_from_buffer` (`_theme`, `:706`–`:727`, esp. `:714`–`:716`); starts/stops with
  robot-out (`:243`–`:251`). Falls back to `MusicLib.set_for("sentai", m)` (`:727`).

### 8.3 HUD (`ui.gd`)

Control-based: captions, impact frames + speed lines, cut-ins, freeze frame, bars, sync pips / beat ring.

### 8.4 Audio

- 103 `st_*` event directories under `audio/` (e.g. `audio/st_kaiju_step/`). SFX are synthesized
  (`gen_sfx.py`), voices from VOICEVOX (`gen_voices.py`), music composed (`gen_music.py`).
- Street music: `audio/music/sentai_street.ogg` (`audio/music.txt:52`).
- Sound events are sent over `_c_snd` (`:2750`) and played by `_play` (`:2759`); UI sounds via `_snd_ui`
  (`:2668`); delayed sounds via `_snd_later`/`_later_tick` (`:2675`, `:2685`); hero voice lines via
  `_hero_vo` (`:2699`).

---

## 9. Bots

Filler bots are driven **server-side** via `bot_input` (`:2871`–`:2885`), which dispatches to
`_bot_kaiju` or `_bot_hero`. The bot framework is `scripts/bots.gd` (sentai is in its NATIVE list, `:31`);
`Bots.drive` calls `mode.bot_input(pid, t)` (`scripts/bots.gd:128`–`:140`). `--bot` clients use
`Spectator.drive_net_bots` (`scripts/spectator.gd:224`, `scripts/game.gd:377`).

- **`_bot_kaiju`** (`:2888`–`:2944`): fight vs wreck mode logic (`_bot_kaiju_fights`, `:2947`–`:2966`, uses
  `BotBrain.skill`, `scripts/bot_brain.gd:24`).
- **`_bot_hero`** (`:2969`–`:3084`): beat-synced presses, robot-slot behaviours, route-around-buildings
  pathing (`_route` `:3098`–`:3123`, `_steer` `:3179`–`:3193`, `STREETS` `:3092`).
- Helpers: `_jit` (jitter, `:2866`), `_pulse` (beat pulse, `:2861`), `_nearest_building` (`:3196`),
  `_nearest_small_hero` (`:3208`), `_clear_line` (`:3144`), `_seg_box` (`:3160`), `_corners` (`:3128`).

Bots produce the same input dict a human sends, so they exercise the identical simulation path.

---

## 10. Labs

Lab registry and timeouts in `lab.sh` (sentai entries at `:79`, `:92`). Lab scenarios in `labs.gd` (header
`:1`–`:25`); practice labs in `practice_lab.gd`.

**Labs:** `sentai_city`, `sentai_foot`, `sentai_hits`, `sentai_grow`, `sentai_combine`, `sentai_robot`,
`sentai_mech`, `sentai_final`, `sentai_super`, `sentai_finish`, `sentai_scale`, `sentai_match`,
`sentai_net`, `sentai_voices`, `sentai_procgen`, `sentai_seed_net`, `sentai_face`, plus `sentai_shot_*`
screenshot labs and `prematch_sentai_*` (practice). `sentai_settings` covers the settings rows.

**Timeouts:** `sentai_match` 420 s; `sentai_net` / `sentai_grow` 300 s (`lab.sh:92`).

**Net labs** spawn real `--join` clients via `OS.create_process` (`labs.gd:652`, and `:1130` for the
multi-client seed lab) to exercise the multi-client path. Lab seed/net reporting uses the any_peer RPCs `_lab_seed_rep` (`:3246`) and
`_s_net_report` (`:3252`). Lab fill count is overridable via `--sentai-fill=N` (`lab_fill`, `:667`–`:671`).
Lab results print via `lab_report` (`scripts/modes/mode.gd:721`–`:728`).

---

## 11. Port risks

Things that will not translate 1:1 to Unity/C# and need care:

1. **Jolt / RigidBody3D behaviours.** `p.knock()` impulses, freeze-kinematic parking of pilots, direct
   `linear_velocity` writes, and ground rays (`p._air_t`) all depend on Godot+Jolt specifics. Unity
   (PhysX/DOTS) will need equivalent "park a body without simulating it" and "apply an impulse + knock-out
   timer" primitives. The giant/robot having **no rigidbody** (§6.3) is a deliberate simplification that a
   port can keep or replace.

2. **Godot-only networking.** `@rpc("authority"/"any_peer", "call_remote", "reliable"/"unreliable_ordered")`,
   `rpc_id`, `callv`, and `Net.audience()` (`scripts/net.gd:372`) have no direct Unity equivalent. The
   unreliable_ordered 15 Hz snapshot channel (`_c_st`, §5.2) maps to a Unity transport with ordered-unreliable
   semantics (e.g. KCP/ENet or a custom snapshot RPC); reliable one-offs map to reliable RPCs.

3. **Deterministic procgen hashes.** `procgen.gd` and `scripts/procgen/seeded.gd` rely on Godot's integer
   `hash`/`Seeded.layout_hash` (`seeded.gd:101`) and `hash(Vector2i)` determinism. C# `int` hashing and
   `Vector2` differ; the city generator must be re-implemented with a fixed, language-stable hash (or the
   seed+layout synced explicitly) or clients will build different cities.

4. **Client-only hit-stop design.** Hit-stop/shake/FOV/impact frames are pure client feel and never touch
   physics (`view.gd:7`–`:10`, `:109`–`:127`). A port must keep them strictly client-side so they don't
   desync the authoritative sim.

5. **Godot APIs with no direct Unity twin:**
   - `Tween`, `CanvasLayer`, `Control._draw` primitives, `ThemeDB.fallback_font`, `Label3D`, `OmniLight3D`,
     `material_override`, `StandardMaterial3D` emission/triplanar, `Image`/`ImageTexture` (generated window
     texture, `look.gd:671`).
   - `FileAccess.get_file_as_bytes` + `AudioStreamOggVorbis.load_from_buffer` for the theme song
     (`view.gd:714`–`:716`) — Unity uses `AudioClip`/`UnityWebRequest` or a bundled clip.
   - `OS.create_process` (net labs, `labs.gd:642`), `OS.get_cmdline_user_args` / `OS.get_environment`
     (bot/lab flags, `scripts/bots.gd:56`–`:66`).
   - `AudioServer` buses, `BoneAttachment3D` via `Cosmetics.mount` (`scripts/cosmetics.gd`).
   - Physics interpolation `Interp.drawn_pos` (`scripts/interp.gd`) — Unity has its own
     `Rigidbody.interpolation` / `Camera.main` smoothing.

6. **Input bit packing.** The `b` bitmask (`scripts/game.gd:641`–`:659`) and `p.button_mask = FOOT_MASK`
   (`game.gd:142`) are Godot-specific; a port needs its own action→bit mapping and a way to suppress the
   character controller's default grab/slap/use/crouch.

7. **Round machine coupling.** The mode inherits `scripts/modes/round_mode.gd` (round phases, IT pick,
   `end_round`/`_timeout`/`match_winners`, `timeout_winners()` override at `game.gd:329`). A Unity port
   must reproduce the 1-vs-All scoring (IT-win points, helper points, `round_mode.gd:202`–`:226`) and the
   fewest-turns-first kaiju rotation, or re-implement the match loop directly.

8. **Asset pipeline.** All geometry is code-built (`look.gd`), and all audio is generated/synthesized
   (`gen_sfx.py`, `gen_voices.py`, `gen_music.py`). A port either re-creates these builders in code or
   bakes them to prefabs/clips up front; there are no source art files to import.