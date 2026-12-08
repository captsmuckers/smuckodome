> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Tug of War — Unity port reference

Accurate reference for porting the `tug` mode to Unity. Every claim is cited `file:line` from the
current tree. The mode is a single file, `scripts/modes/tug_of_war.gd` (1141 lines); it declares **no
`@rpc` functions of its own** — all networking rides on `scripts/game.gd` and `scripts/entities/player.gd`
(see Networking). Physics is Jolt at 60 Hz (`project.godot:29-30`).

## Summary

RED vs BLUE, one rope over a mud pit; pull the flag past your line; best of 3, first to
`wins_needed = (rounds + 1) / 2` round wins (`tug_of_war.gd:2`, `:137`; `DESIGN.md:159`).

Each round: a 3 s frozen countdown (`COUNTDOWN`, `tug_of_war.gd:18`, `:274`), then a `ROUND_TIME`
clock (50 s default, 90 s option, `tug_of_war.gd:17`, `:128`). In the last `SD_FROM = 15` s the win
lines slide from `WIN_X = 5.0` to `SD_WIN_X = 2.5` (sudden death, `tug_of_war.gd:14-16`, `:159-160`).
At 0 the side the flag is on takes the round; a dead-centre flag goes to the team with more on-beat
heaves that round (`_round_beats`), then a `randi() % 2` coin (`tug_of_war.gd:511-518`).

A drum keeps a `BEAT = 0.8` s beat (75 BPM, `tug_of_war.gd:23`). Hold the rope (grab) and press Slap
(button bit 4) = **HEAVE**, once per beat (`tug_of_war.gd:297-299`). On-beat window is
`[-EARLY = 0.12, +LATE = 0.2]` s (`tug_of_war.gd:24-25`, `:302`); off-beat is a feeble tug
(`OFF_BEAT = 0.08`, `tug_of_war.gd:27`, `:312`). A team's heave power each beat grows with the square
of the share of the team that hit it, times `FULL_CREW = 1.3` if the whole team (2+) hit it, minus
`HEAVE_NOW = 0.4 × share` already landed at once (`tug_of_war.gd:26`, `:28`, `:369`).

The middle `MUD_HALF = 3.0` m is mud: heaves count half weight there (`tug_of_war.gd:20`, `:301`) and
the ground is slippery (friction 0.05, meta `slippery`, `tug_of_war.gd:101-104`; the meta drops player
accel to 0.8, `player.gd:445`).

Water balloons (3 per pile, restocked every 2 s, `tug_of_war.gd:37`, `:242-263`, `:498-500`): let go,
throw one; enemies within `SPLASH = 1.8` m drop the rope (enemies only, `tug_of_war.gd:38`, `:541-555`).

Tape: Use (button bit 8) while holding the rope within `TAPE_REACH = 3.0` m of your stump tapes it
there (`tug_of_war.gd:19`, `:424-449`); next to theirs it rips their tape. Tape HP is
`TAPE_HP = 3 × enemy team size` (`tug_of_war.gd:36`, `:449`); enemy on-beat crews tear it
(`_tear_tape`, `tug_of_war.gd:410-421`).

Canonical design text: `DESIGN.md:158-169`. How-to-play card: `intros.gd:116-128`.

## Files

| File | Role |
|---|---|
| `scripts/modes/tug_of_war.gd` | The whole mode: constants, state, flow, heave/crew/yank/leash/tape/balloon logic, HUD + beat-bar client UI, bots, labs (1141 lines). |
| `scripts/modes/mode.gd` | Base class: hooks (`build_static`, `server_start`, `server_tick`, `is_over`, `results_text`, `hud`), teams, awards, respawn, `wall_in`, `lab_report`, `safe_spot`, `setting`. |
| `scripts/game.gd` | Server loop, all `@rpc`, spawn/despawn, snapshots, tape (`Generic6DOFJoint3D`), fx/sfx/announce, input encoding. |
| `scripts/entities/player.gd` | `RigidBody3D` player body; grab/carry/throw/knock/frozen, `net_flags`, press counters (`_edges`). |
| `scripts/entities/prop.gd` | `RigidBody3D` props: rope segments, balloons, stumps, drum, mallet; splat. |
| `scripts/entities/kinematic.gd` | `AnimatableBody3D` win lines (slide in during sudden death). |
| `scripts/bot_brain.gd` | Shared bot helpers: `skill`, `mem`, `steer`, `press`, `aim_error`. |
| `scripts/bots.gd` | Filler bots (`FIRST_ID = 800`, `FILL_TO = 4`, `bots.gd:27-28`). |
| `scripts/spectator.gd` | `drive_net_bots` / `bot_driven` for `--bot` clients (`spectator.gd:224-242`). |
| `scripts/controls.gd` | Input action defaults (`controls.gd:14-17`). |
| `scripts/build.gd` | Scenery: boxes, fences, banners, `surround`. |
| `scripts/fx.gd` | Particle effects (`boom`, `poof`, `tape`, `splash`, `impact_heavy`). |
| `scripts/audio.gd` | 3D/2D sound events. |
| `scripts/intros.gd` | Tug how-to-play card (`intros.gd:116-128`). |
| `scripts/teams.gd` | Team building that mixes people up game to game. |
| `scripts/net.gd` | Networking singleton (`Net.players`, `Net.lab`, `Net.my_id`). |
| `scripts/prematch.gd` | Pre-match screen (settings, ready-up, practice). |
| `scripts/models.gd` | Kenney model loading (`Models.place`, `models.gd:127`). |
| `lab.sh` | Lab scenario list and `mode_of` mapping (`lab.sh:13`, `:91-93`). |
| `project.godot` | Jolt Physics, 60 Hz ticks (`project.godot:29-30`). |

## State

All in `tug_of_war.gd:41-71`:

- `rope: Array` — segment entities; `joints: Array` — the `PinJoint3D` chain (`:41-42`).
- `flag_idx := SEGS / 2` — which segment carries the flag (`:43`; `SEGS = 25`, `:12`).
- `points := [0, 0]` — round wins per team (`:44`).
- `round_n := 1` (`:45`), `_pause := 0.0` (between rounds, `:46`), `_prev_b := {}` (last button state per peer, for press edges, `:47`).
- `_heaved := {}` — peer → beat index of last heave (one heave per beat, `:48`).
- `_crew := [{}, {}]` — team → {beat index: [peers on the beat]} (`:49`); `_crew_last` (HUD text, `:50`); `_crew_ann` (announce throttle, `:51`).
- `beats`, `crews`, `soaks`, `tapes`, `rips` — per-peer award counters (`:52-56`).
- `stumps: Array` (`:57`); `_tape := [{}, {}]` — team → `{"seg", "anchor", "hp"}` while taped (`:58`).
- `round_left`, `round_time` (`:59-60`); `wins_needed := 2` (`:61`); `_countdown := COUNTDOWN` (`:62`).
- `_round_beats := [0, 0]` — on-beat heaves per team this round (dead-centre tiebreak, `:63`).
- `win_lines: Array` — the two synced kinematic markers (`:64`).
- `_balloons := [[], []]` — entity ids per team pile (`:65`).
- `_drum_beat := -1` (`:66`); `_yanks: Array` — `[signed power, time left]` (`:67`).
- `_on_rope_t := {}` — peer → last time held the rope (a splat knocks them off before we hear of it, `:68`).
- `mallet` (`:69`); `_clock := 0.0` (server game clock, `:70`); `_winner := -1` (`:71`).

Lab scratch: `_dummies`, `_lab_x`, `_lab_throws` (`:795-797`). Client UI: `_ui`, `_track`, `_target`,
`_notes`, `_fb`, `_fb_t`, `_since`, `_mallet_up`, `_flash` (`:663-671`).

## Flow

- **`_init`** (`tug_of_war.gd:74-81`): `cam_dist = 11`, `cam_pitch = -28`, title/blurb, `time_left = -1`
  (a clock per round), `allow_tape = false` (the rope's tape is handled here), `cam_focus = (0,0,0)`.
- **`spawn_data` / `spawn_point`** (`:84-93`): team spawn data; slot i pairs along the rope, one each
  side (8 a side fit: x 5.0 .. 8.3).
- **`build_static`** (`:98-121`, runs on every peer): `wall_in` hard walls, grass box, slippery mud
  (friction 0.05 + `slippery` meta), wet puddles (visual), win-line marks at ±`SD_WIN_X`, team banners,
  drum base, fence walls, `Build.surround` suburban scenery.
- **`settings`** (`:125-131`): pre-match rows — `rounds` (best of 1/3/5), `round_time` (50/90), `bots`.
- **`server_start`** (`:134-151`): read settings; `wins_needed = (rounds+1)/2`; spawn stumps as frozen
  nograb props (mass 500, model `nature/stump_round`); `_make_drum`; `_make_rope`; `_stock_balloons`;
  spawn kinematic `win_lines`. Lab overrides: `tug*` labs (except `tug_clock`) set `_countdown = 0`;
  `tug_clock` sets `round_time = 18`.
- **`_make_rope`** (`:204-233`): 25 prop segments (cyl r0.11 h0.8, rot z90, mass 4, damp 0.3, adamp
  2.0, friction 0.6, fragility 0, tool `rope`, meta `rope`/`haul`); the flag segment adds a pole + flag
  (nocol); 24 `PinJoint3D` between consecutive segments (children of the mode node).
- **`_start_round`** (`:266-276`): re-rack the rope, respawn everyone at their slot, clear `_heaved` /
  `_crew`, reset `round_left` / `_round_beats`, `_countdown = COUNTDOWN`, `_freeze_round(true)`,
  announce `ROUND %d`.
- **`server_tick`** (`:462-527`): advance `_clock`, `_swing_mallet`, `_lab`; handle `_winner` /
  `_pause` / `_countdown` (freeze); tick `round_left`; slide win lines; read input edges (b&4 heave,
  b&8 use) via `_prev_b`; `_leash`; `_resolve_crews`; `_apply_yanks`; restock balloons every 2 s;
  score (flag past a line, or the clock at 0). Round end (`:519-527`): `points[t] += 1`, announce,
  `round_n += 1`, set `_winner` or `_pause = 2.0`.
- **`is_over`** (`:567-570`): `_winner >= 0` (and `tug_bots` ends via `_tug_bots_end`).
- **`results_text`** (`:597-619`): winner line + awards — drum major (`beats`), heave captain
  (`crews`), water bomber (`soaks`), rules lawyer (`tapes`, shame), tape ripper (`rips`).
- **`hud`** (`:590-594`): `{title, timer: round_left, center: countdown, chips: "RED %d - %d BLUE"}`.
- **Client prompt** `prompt_for` (`:644-660`) and `_held_kind` (`:625-641`): what the local player holds,
  judged from synced positions (clients don't know grab targets).

## Networking

The mode declares **no `@rpc`**. It runs entirely on the server's `server_tick`; clients receive state
through `game.gd` snapshots and RPCs and send input back. The RPCs tug's flow uses:

### `scripts/game.gd`

| RPC | Direction | Reliability | Payload / role in tug |
|---|---|---|---|
| `_c_load_mode` (`:213-214`) | server → clients | reliable | Loads the mode id on every peer (`build_static` runs on each). |
| `_c_spawn` (`:250-251`) | server → clients | reliable | Creates an entity (rope segments, stumps, drum, mallet, balloons, win lines) with kind + transform + data dict. |
| `_c_despawn` (`:289-290`) | server → clients | reliable | Removes an entity (rope re-rack, balloon splat). |
| `ask_end_match` (`:451-452`) | clients → server | reliable | A peer asks to end the match. |
| `pregame_ask` (`:585-586`) | clients → server | reliable | Pre-match screen queries (ready, settings). |
| `_s_input` (`:690-694`) | clients → server | unreliable, ordered, ch1 | Legacy input: `m`, `r`, `aim`, `b`. |
| `_s_input_ex` (`:697-705`) | clients → server | unreliable, ordered, ch1 | Input: `m`, `r`, `aim`, `b`, `o` (camera origin), `pc` (press counters), `d` (gd/td press lengths). Tug reads `b` bits 4 (slap/heave) and 8 (use/tape) server-side. |
| `_c_snap` (`:781-799`) | server → clients | unreliable, ordered, ch1 | Snapshot: `ids`, floats (pos+quat), `flags`. 30 Hz (`SNAP_INTERVAL`, `game.gd:47`), chunked 32 entities/packet (`SNAP_CHUNK`, `:712`), full refresh every 30 (`SNAP_FULL_EVERY`, `:713`). Players carry `net_flags` bit0 = holding (`player.gd:311`). |
| `_c_fx` (`:1080-1084`) | server → clients | unreliable | Particle + sound effect (`kind`, `pos`, `size`). Tug uses `impact_heavy`, `poof`, `tape`, `boom`, `splash`. |
| `_c_sfx` (`:1102-1107`) | server → clients | unreliable | Sound only. |
| `_c_announce` (`:1126-1129`) | server → clients | reliable | Big announcement (`ROUND %d`, `PULL!`, `FULL CREW!`, `*RRRIP*`, `%s TAKES ROUND %d`). |
| `_c_board` (`:1138-1145`) | server → clients | reliable | Lobby scoreboard (not tug). |
| `_c_results` (`:1154-1157`) | server → clients | reliable | Results text. |
| `_c_card` (`:1171-1174`) | server → clients | reliable | Results card. |
| `_c_hud` (`:1177-1180`) | server → clients | unreliable, ordered, ch1 | HUD dict (`hud()` output: timer, center, chips). |

### `scripts/entities/player.gd`

| RPC | Direction | Reliability | Payload / role in tug |
|---|---|---|---|
| `_s_have_body` (`:284-285`) | clients → server | reliable | "My body exists now" (gates `_c_hand`). |
| `_c_feedback` (`:799-811`) | server → clients | reliable | Feedback word + sound over a player's head. |
| `_c_hand` (`:2084-2092`) | server → clients | unreliable, ordered, ch2 | Per-tick hand state (what you're holding, throw arc). |

Input encoding: `b` bits are 1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake, 64 rotate, 128 reload,
256 crouch (`game.gd:610-614`, `:642-659`). Tug acts on server-side edges of `b & 4` (heave) and
`b & 8` (use) computed from `_prev_b` (`tug_of_war.gd:485-494`). Press counters `pc`/`gd`/`td`
(`press_track.gd`, `player.gd:620-644`) protect taps against lost packets.

## Physics and entities

- **Players** are `RigidBody3D` (`player.gd:1`): mass 60, capsule r0.38 h1.7, `collision_mask = 3`
  (layer 2 = player-only barriers), friction 0.8 (`player.gd:250-263`). Server simulates a self-righting
  body; clients show a frozen puppet following snapshots (`player.gd:2-3`, `:303-310`).
- **Rope**: 25 `RigidBody3D` prop segments chained by 24 `PinJoint3D` (`tug_of_war.gd:204-233`). Each
  segment mass 4, damp 0.3, angular damp 2.0, friction 0.6, fragility 0.
- **Leash** (`_leash`, `tug_of_war.gd:386-406`): a spring (`LEASH_K = 5000` N/m, capped at `GRIP = 4000`
  N, slack `LEASH_SLACK = 0.5`) between a holder and their grip point (`pos + facing*0.9 + UP*0.45`);
  the reverse force on the segment is scaled `min(big team, BIG_CREW = 3) / mine`, so a smaller team
  pulls harder per head (2 can hold 3) and big crews don't stretch the pin joints apart.
- **Yanks** (`_apply_yanks`, `tug_of_war.gd:323-349`): a heave pushes every segment and holder with the
  same impulse `dv = pw * YANK * LEG_DAMP * max(2, holders) / m`, spread over `YANK_TIME = 0.25` s, so
  nothing in the chain strains. `LEG_DAMP = 840` N per m/s (`tug_of_war.gd:29-31`).
- **Tape**: `game.tape` builds a `Generic6DOFJoint3D` between the rope segment and the stump anchor
  (`game.gd:924-946`), with optional angular flex (`tape_flex_deg`). `game.untape` removes it
  (`game.gd:999`).
- **Win lines**: synced `AnimatableBody3D` kinematics (`kinematic.gd:1`), moved by the server during
  sudden death (`tug_of_war.gd:481-483`).
- **Stumps / drum / mallet / balloons**: `RigidBody3D` props (`prop.gd`). Stumps and drum are frozen +
  nograb (`tug_of_war.gd:139-140`, `:177`); the mallet is a frozen prop swung by `_swing_mallet`
  (`:193-201`); balloons are `splat: true`, `balloon: true` props (`:259-262`).
- **Layers**: 1 static, 2 player-only barriers (`build.gd:705-714`; `mode.gd:227-244` `wall_in` uses
  `Build.barrier` on layer 2). Jolt Physics, 60 Hz (`project.godot:29-30`).

## Player input

- Action defaults (`controls.gd:14-17`): grab = LMB / RT, slap = RMB / RB, use = E / X, jump = Space / A.
- Tug mapping (`intros.gd:126-127`): move = walk away (legs pull), grab = hold the rope, slap = HEAVE
  (on the BOOM) / throw a balloon, use = tape the rope (by your stump), jump = jump.
- The mode reads button bits server-side: `b & 4` = heave, `b & 8` = use/tape, computed as edges from
  `_prev_b` (`tug_of_war.gd:485-494`). Grab is bit 2 (held, not edge). Jump is bit 1 (just jumps).
- Press counters (`pc`, `gd`, `td`) let the server tell a tap from a hold even through a lost packet
  (`player.gd:620-644`, `game.gd:610-614`).

## Visuals / audio

- **FX kinds** used by tug (`fx.gd`): `impact_heavy` (drum beat, `tug_of_war.gd:201`), `poof` (on-beat
  heave, `:310`), `tape` (off-beat heave, `:313`), `boom` (full crew `:378`, round win `:522`),
  `splash` (balloon, `:546`). `game.fx` spawns locally and broadcasts `_c_fx` + `Audio.at`
  (`game.gd:1073-1084`).
- **Audio**: 3D one-shots from `res://audio/<event>/` (`audio.gd:1-14`); gap limits for `splash`,
  `tape`, `poof` (`audio.gd:19`).
- **Beat bar (client UI)**: built in `_ready` (`tug_of_war.gd:674-716`) — a `CanvasLayer` with a track,
  4 notes that slide into the `BOOM` target, and a feedback `Label`. `_process` (`:719-745`) animates
  the notes and shows `ON THE BEAT!` / `too early` / `too late` (`:736-743`).
- **Beat tracking** (`_track_beat`, `tug_of_war.gd:756-784`): the server reads `_clock`; clients run
  their own clock and correct it on the mallet's slam (angle > `MALLET_UP*0.5` up, < `MALLET_UP*0.2` →
  `_since = 0.07`, seen ~0.07 s late through snapshot smoothing).
- **Scenery**: `Build.surround` suburban kit (`tug_of_war.gd:121`); stump model `nature/stump_round`
  (`:139`, `models.gd:127`).

## Bots

- **`bot_input(pid, t)`** (`tug_of_war.gd:1041-1094`): grab the rope on your side and lean back
  (`m = side * 0.9`); heave on the drum beat with skill-timed jitter (sigma `lerpf(0.12, 0.04, sk)`,
  skip chance `(1 - sk) * 0.2`, `beat_at = k*BEAT + 0.03 + randfn`, `:1080-1090`); tape the rope when
  `_flag_x() * side > 0.5` (via `BotBrain.press` bit 8, `:1092-1093`).
- **Skirmisher**: the last bot of a crew of 2+ takes a balloon job every 8-16 s + `(1-sk)*10`
  (`tug_of_war.gd:1053-1067`); `_bot_balloon` (`:1104-1135`) fetches from the pile and `throw_at` an
  enemy on the rope (aim error `BotBrain.aim_error(pid, 2.5)`, `:1114`).
- **Helpers** (`bot_brain.gd`): `skill` 0.35..1.0 fixed per bot (`:24-31`), `mem` per-bot dict
  (`:46-53`), `steer` with stuck handling (`:68-110`), `press` rising-edge (`:130-139`), `aim_error`
  (`:40-42`).
- **Driven by**: `bots.gd` filler (`FIRST_ID = 800`, `FILL_TO = 4`, `bots.gd:27-28`, `:98`) and
  `--bot` clients via `spectator.gd` `drive_net_bots` (`spectator.gd:224-233`) / `bot_driven`
  (`:241-242`). A mode without `bot_input()` leaves `--bot` clients on random inputs (`game.gd:627-636`).
- Bot design notes: `docs/designs/bots.md`.

## Labs

Headless control-feel scenarios, run by `lab.sh` (`lab.sh:91-93`:
`godot --headless --fixed-fps 60 -- --host --port=$LAB_PORT --mode=tug --lab=<s>`; `mode_of` maps
`tug|tug_*` → tug, `lab.sh:13`). `tug_bots` gets a 420 s timeout (`lab.sh:92`). Results print as
`LAB <name> {json}` and quit (`mode.gd:721-729`).

Mode labs (`tug_of_war.gd:787-1031`):

- **`tug`** (`:886-896`): 3v3, BLUE heaves on the beat, RED mashes off it; expects `points == [0, 1]`
  and `max_seg_gap < 1.3`.
- **`tug_even`** (`:897-901`): two full crews on the beat; a real fight, no instant win (`_clock > 8`).
- **`tug_8v8`** (`:902-916`): 16 players, ≥14 holding, rope stays together.
- **`tug_clock`** (`:917-939`): frozen countdown (no movement, rope still), 18 s round, lines slide,
  the clock decides.
- **`tug_2v3`** (`:940-952`): 2 vs 3, plain pulling holds (`pull_drift < 2.0`), then the 2 heave in sync
  and win.
- **`tug_1v1`** (`:953-963`): 1v1, 6 s of plain pulling holds near the middle, then RED heaves and wins.
- **`tug_balloon`** (`:964-1005`): a dummy holds the rope; the host throws a balloon and soaks them off.
- **`tug_tape`** (`:1006-1031`): tape holds, enemy on-beat heaves tear it, flag moves < 1.0 while taped.
- **`tug_bots`** (`:869-885`, end `:574-582`): 3v3 all-bot best-of-3; passes if `on_beat > 40`,
  `rope_share > 0.6`, `throws >= 1`.

Support: `_lab_team` spawns dummies on peer ids 900+ (`:800-818`); `_lab_pull` feeds inputs (`:821-840`);
`_lab_common` records `max_seg_gap`, `flag_x`, `points`, `on_beat`, `full_crew` (`:843-854`);
`_lab_done` → `lab_report` (`:857-860`).

Generic labs that run in tug: `tug_settings` (`mode_settings_lab.gd:16`, `:104-105`), `team_id_tug`
(`payout_lab.gd:174`), `spectate_teams` (`spectator.gd:247`, `:300`), `prematch_away`
(`prematch_lab.gd:25`, `:121`), `bots_tug` / `bots_off_tug` (`bots_lab.gd:126`, `:140`).

## Port risks

- **Jolt-specific tuning**: the leash spring (`LEASH_K = 5000`, `GRIP = 4000`), `LEG_DAMP = 840`, and
  the yank impulse distribution (`tug_of_war.gd:323-349`) are tuned for Jolt's solver at 60 Hz. Unity
  (PhysX/NVIDIA) will need re-tuning; the 25-segment `PinJoint3D` chain under 16 players is the
  stability-critical piece (`tug_8v8` lab guards it).
- **Godot-only APIs**: `RigidBody3D.freeze` / `freeze_mode` (`player.gd:270`, `tug_of_war.gd:168`),
  `PinJoint3D` (`tug_of_war.gd:228`), `Generic6DOFJoint3D` (`game.gd:927`), `physics_material_override`
  (`tug_of_war.gd:103-104`), physics interpolation + `InterpGuard` (`game.gd:864-887`), `@rpc`
  semantics (authority/any_peer, reliable/unreliable_ordered + channels), `CanvasLayer`/`ColorRect`/
  `Label` UI (`tug_of_war.gd:674-716`), `Label3D`, `GPUParticles3D` fx, `AudioStreamPlayer3D` pools.
- **Client-side beat estimation**: clients don't get the server clock; they self-clock and correct on
  the synced mallet rotation (`tug_of_war.gd:756-784`). This is timing-sensitive and will drift
  differently on a different snapshot/smoothing stack.
- **Server-authoritative input edges**: heave/use are edge-detected server-side from `_prev_b`
  (`tug_of_war.gd:485-494`); the press-counter path (`player.gd:620-644`) must be preserved or taps get
  lost on unreliable input.
- **Snapshot chunking / MTU**: 32 entities × 36 bytes per packet, full refresh every 30 (`game.gd:708-713`);
  a Unity transport with a different MTU needs the same chunking or it will fragment and drop.
- **`Net.lab` test hooks woven into gameplay**: `server_start`, `server_tick` and `bot_input` branch on
  `Net.lab` (`tug_of_war.gd:147-151`, `:466`, `:568`, `:864`); strip or gate these in the port.
- **Deterministic `build_static` on every peer**: the level is built in code on each peer
  (`tug_of_war.gd:98-121`); any per-peer randomness (puddle positions use `sin`/`fmod`, deterministic)
  must stay identical or clients desync visually.
- **Tape as a joint, not a constraint**: tape is a `Generic6DOFJoint3D` with HP tracked in mode state
  (`game.gd:924-946`, `tug_of_war.gd:449`); the port needs both the joint and the HP/tear logic.