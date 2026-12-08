> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every file:line citation below was read
> from the code in this clone; verify before relying on a detail.

# BOMB SQUAD — Unity Port Notes

> Co-op built-in mode `bombs` (`scripts/modes/bomb_squad.gd`). 1–12 players (default range [2, 12],
> `scripts/modes/lobby.gd:27`), one 2-minute round. Not in the lobby vote list — reachable only via
> `--mode=bombs` or the labs (not in the vote list: `scripts/modes/lobby.gd:6-15`, `scripts/bots.gd:33`).
> Design text: `DESIGN.md:69-75`. This document maps everything to what a Unity/C# port must reproduce.

---

## 1. Summary

**What the players do:** A backyard birthday party on a wooden deck with a pool. Bombs keep falling out
of the sky (each with a red landing ring). Players pick them up and throw/dunk them into the pool before
their fuses run out. Every explosion on the deck drains the shared PARTY meter (more if it launches a
party guest or goes off near the house); every dunk refills it. Long lobs that land in the pool score a
SWISH bonus. The round escalates: new bomb kinds appear over time (sticky, splitter, balloon, mega), and
from 38 s in, NPC party guests start sabotaging the players (Uncle Rick dance-charges, Aunt Deb hugs you
in place, the Clown throws pies, the Birthday Kid steals bombs).

**Win condition:** Co-op survival. Keep the PARTY meter (starts at 100) above zero for 120 s
(`bomb_squad.gd:19-20`, `bomb_squad.gd:50`). Meter at 0 = "PARTY OVER", the match ends early
(`bomb_squad.gd:544-547`). Surviving the full clock = "PARTY SAVED" (`bomb_squad.gd:868`, `bomb_squad.gd:882`).
There is no loser side; results rate the party by final meter % (`bomb_squad.gd:874-881`).

**Bomb kinds** (`bomb_squad.gd:29-42`, `KINDS`):

| kind | mass kg | fuse s | blast rad m | drain | behaviour |
|---|---|---|---|---|---|
| normal | 4 | 8–12 | 4.5 | 5 | hot hands after 2 s held |
| sticky | 4 | 11–13 | 4.5 | 5 | sticks to first toucher's head; pass by bumping a friend or cannonball into the pool |
| split | 5 | 7–9 | 0 | 0 | bursts into 3 minis at fuse 0 |
| mini | 2 | 4.5–6 | 3.0 | 3 | from a splitter |
| balloon | 3 | 15–17 | 4.5 | 5 | zero gravity, floats toward the house above standing reach; jump+grab pops it into a normal bomb |
| mega | 70 | 17 | 7.0 | 10 | too heavy for one carrier; spawns once at t > 85 s (`bomb_squad.gd:187`) |

Note: the file header comment says "MEGA bomb at 1:15" (`bomb_squad.gd:5`) and `DESIGN.md:70` agrees, but
the code spawns it at `_t > 85.0` (1:25) (`bomb_squad.gd:187`). Trust the code.

---

## 2. Files

The mode is one self-contained file. Everything else is shared infrastructure it builds on.

| File | Role |
|---|---|
| `scripts/modes/bomb_squad.gd` | The whole mode (1227 lines): constants, level building, spawner, bomb/guest/player logic, HUD, results, labs, fuse audio. Extends `scripts/modes/mode.gd` (`bomb_squad.gd:1`). Preloads only `scripts/audio.gd` (`bomb_squad.gd:12`). |
| `scripts/modes/mode.gd` | Base class (`Node3D`): `build_static`/`server_start`/`server_tick`/`is_over` hooks (`mode.gd:75-89`), `respawn` (`mode.gd:207-215`), `wall_in` hard walls (`mode.gd:227-244`), `players()`/`in_box()`/`pname_of()` helpers (`mode.gd:283-299`), awards (`mode.gd:359-390`), lab harness `lab_report()` (`mode.gd:721-729`), unstuck hooks (`mode.gd:739-754`). |
| `scripts/game.gd` | The match host: entity spawn/despawn + RPCs (`game.gd:240-298`), 30 Hz snapshots (`game.gd:708-799`), input collection (`game.gd:610-705`), HUD broadcast (`game.gd:397-422`), fx/sfx/announce (`game.gd:1073-1129`), match end (`game.gd:427-438`), fall checks (`game.gd:599-607`). Registers the mode as `"bombs"` (`game.gd:33`). |
| `scripts/entities/player.gd` | Player body (RigidBody3D capsule), grab/carry/throw/knock (`player.gd:242-298`, `player.gd:508-587`, `player.gd:1436-1802`). The mode never touches buttons directly; it reads `p.grab_target`, `p.net_flags`, `p.knock()`. |
| `scripts/entities/prop.gd` | Prop body (RigidBody3D) used for bombs, guests, pies, landing rings, beach balls: spawn data → shapes/meshes (`prop.gd:109-195`), puppet sync (`prop.gd:198-221`), `net_flags` packing (`prop.gd:253`), splat contacts (`prop.gd:135-138`, `prop.gd:258-273`), wander AI (`prop.gd:324-340`), status labels (`prop.gd:390-409`). |
| `scripts/build.gd` | Geometry helpers: `box`/`cyl`/`collider`/`barrier`/`label`/`board`/`model`/`fence_wall`/`surround`/`add_parts` (`build.gd:284-716`), toon/water/outline materials (`build.gd:107-279`). |
| `scripts/audio.gd` | Sound system; `Audio.loop_player()` for the per-bomb fuse loop (`audio.gd:157-174`), `Audio.at()` one-shots (`audio.gd:132-136`). |
| `scripts/fx.gd` | One-shot particle effects: `boom`, `poof`, `splat` (`fx.gd:153-173`), `steam`, `splash` bursts (`fx.gd:186-205`). |
| `scripts/intros.gd` | The "bombs" how-to-play card shown in the pre-match screen (`intros.gd:57-66`). |
| `scripts/bots.gd` | Generic filler bots. `bombs` is in `NO_AI` (`bots.gd:33`): bots fill the match but only wander (`bots.gd:144-146`). |
| `scripts/music.gd` | Music set for the mode: `"bombs": "tense"` (`music.gd:24`). |
| `scripts/ui/hud.gd` | Renders the `hud()` dict (title/timer/lines/center, `hud.gd:767`); `announce()` plays `announce`/`announce_big` (`hud.gd:862-863`). |
| `scripts/feel/profiles.gd` | Movement/camera profile. The mode sets none, so it gets the default `"party"` profile (`mode.gd:30`, `profiles.gd:28-29`, `profiles.gd:49-50`). |
| `scripts/net.gd` | `Net.lab` scenario name (`net.gd:39`), set from `--lab=` (`scripts/main.gd:60`). |
| `scripts/bugs.gd` | Calls the mode's `unstuck_allowed()` for the UNSTUCK pause-menu action (`bugs.gd:525`). |
| `lab.sh` | Lab runner: `bombs|bombs_*` → `--mode=bombs` (`lab.sh:28`); `prematch_*` labs also run in this mode (`lab.sh:40`). |
| `tools/test_changed.sh` | Maps edits to `scripts/modes/bomb_squad.gd` onto the `bombs` labs (`tools/test_changed.sh:126`). |

There is no `scripts/modes/bomb_squad/` helper directory and no `*_lab.gd` file for this mode; all lab
scenarios live inside `bomb_squad.gd` itself (`bomb_squad.gd:895-1196`).

---

## 3. State (server-side variables that matter)

All in `bomb_squad.gd:50-73` unless noted.

### Match state
| Variable | Type | Description |
|---|---|---|
| `party` | float | The PARTY meter, 0–100 (`PARTY_MAX`, `bomb_squad.gd:20`, `bomb_squad.gd:50`). The whole win condition. |
| `_t` | float | Seconds since match start (`bomb_squad.gd:62`). Drives spawner, escalation, antics. |
| `_over_t` | float | `_t` when the party hit 0; -1 while alive (`bomb_squad.gd:64`). |
| `time_left` | float | Inherited from `mode.gd:33`; set to `ROUND` = 120 in `_init` (`bomb_squad.gd:82`), counted down by `mode.gd:83-85`. |
| `_bomb_wait` | float | Countdown to the next bomb spawn (`bomb_squad.gd:57`). |
| `_antic_wait` | float | Countdown to the next guest antic (`bomb_squad.gd:58`). |
| `_seen` | dict | Bomb kinds already announced / spawned (first-time callouts, mega one-shot) (`bomb_squad.gd:63`, `bomb_squad.gd:187`, `bomb_squad.gd:344-346`). |
| `_met` | dict | Guest antic kinds already introduced (`bomb_squad.gd:59`, `bomb_squad.gd:650-651`). |

### Bombs
| Variable | Type | Description |
|---|---|---|
| `bombs` | dict `{eid → {...}}` | Live bombs (`bomb_squad.gd:51`). Each entry: `kind` (String), `fuse` (float, counts down), `stuck` (peer id or 0 — sticky bomb owner), `held` (bool, was in hands last tick), `rel_pos` (Vector3 or null — position when last thrown, for SWISH), `cd` (float — sticky bump cooldown), `kid` (int — guest eid carrying it, else 0). |
| `_rings` | dict `{bomb eid → ring eid}` | Landing-ring prop per spawned bomb (`bomb_squad.gd:61`, `bomb_squad.gd:337-341`); cleaned up in `_tick_bombs` when the bomb lands or is grabbed (`bomb_squad.gd:215-221`). |
| `_hold` | dict `{peer → float}` | Seconds each player has been holding a hot bomb (`bomb_squad.gd:55`, `bomb_squad.gd:256-266`). Over `HOLD_LIMIT` = 2.0 s (`bomb_squad.gd:18`) → knock + grab lock. |
| `_off` | dict `{peer → float}` | Seconds spent off the deck (lawn / out of bounds) before auto-respawn (`bomb_squad.gd:60`, `bomb_squad.gd:276-287`). |

Per-bomb entity metadata (set on the prop node, replicated only as behaviour): `last_toucher` (peer id,
set by grab/carry, `player.gd:1515`, `player.gd:1617`), `grabbers` (count, `player.gd:1514`, `player.gd:1537`),
`col` (saved collision layer/mask while a sticky bomb is stuck, `bomb_squad.gd:390-393`, `bomb_squad.gd:396-401`).
The prop's `state` field (0 calm / 1 fuse < 3 s / 2 stuck) drives the status label and fuse-sound pitch
(`bomb_squad.gd:246`, `prop.gd:253`, `bomb_squad.gd:1225-1227`).

### Guests and antics
| Variable | Type | Description |
|---|---|---|
| `guests` | Array of eids | The 5 guest props, index matches `GUESTS` (`bomb_squad.gd:23`, `bomb_squad.gd:52`, `bomb_squad.gd:147`). |
| `guest_home` | dict `{eid → Vector3}` | Home position per guest, used to reset them if they fall (`bomb_squad.gd:53`, `bomb_squad.gd:551-555`). |
| `antics` | dict `{guest eid → {...}}` | Active antic (`bomb_squad.gd:54`): `kind` ("dance"/"hug"/"pie"/"steal"), `phase` ("warn"/"go"/"hug"/"carry"), `t` (phase timer), `target` (peer id), `bomb` (eid for steal), `n` (pie count). |
| `_hug` | dict `{peer → [float, Vector3, int]}` | Aunt Deb's hug: seconds left, pinned position, guest eid (`bomb_squad.gd:56`, `bomb_squad.gd:268-275`, `bomb_squad.gd:745`). |

### Results stats (per peer unless noted)
`dunks` (bombs dunked, `bomb_squad.gd:65`), `swishes` (longest lob in m, `bomb_squad.gd:66`),
`launched_by` (guests launched, `bomb_squad.gd:67`), `pied` (times pied, `bomb_squad.gd:68`);
match counters `guests_launched`, `house_hits`, `defused`, `exploded`, `antic_count` (`bomb_squad.gd:69-73`).
These feed the awards in `results_text()` (`bomb_squad.gd:888-891`).

---

## 4. Flow

### `_init()` (`bomb_squad.gd:76-84`)
Sets camera framing (`cam_dist` 9, `cam_pitch` -30, `cam_focus` (0,0,0.5), `cam_offset` (0,16,12)),
title "BOMB SQUAD", `kill_y` -6.0, `time_left` = 120.

### `build_static()` — every peer, deterministic (`bomb_squad.gd:92-132`)
- Hard walls: `wall_in((-20,-3,-11), (20,0,35), 48.0, floor=true)` (`bomb_squad.gd:93`) — player-only
  barriers on layer 2 plus a solid invisible floor whose top is at y = -3 (`mode.gd:227-244`, `build.gd:705-716`).
- Deck with a hole for the pool (`bomb_squad.gd:96-101`), pool floor + see-through water surface
  (`bomb_squad.gd:102-103`), "DUNK BOMBS HERE" board (`bomb_squad.gd:104`), white pool rim (`bomb_squad.gd:106-110`).
- The house at z = -9 (`HOUSE_Z`, `bomb_squad.gd:17`): wall, roof, windows, banner cloth, "HAPPY BIRTHDAY"
  label (`bomb_squad.gd:112-117`).
- Side fences, lawn box below the front edge, party table with cake/burger/soda models, 4 presents,
  a grill cylinder, and Kenney neighbourhood scenery via `Build.surround(..., 12, "swe")` (`bomb_squad.gd:119-132`).
- Pool volume for gameplay: `POOL_LO` (-3,-2,-1.5) to `POOL_HI` (3,-0.35,2.5) (`bomb_squad.gd:14-16`);
  `in_box()` tests against it (`mode.gd:298-299`).

### `server_start()` — server (`bomb_squad.gd:135-152`)
- Spawns the 5 guests as props: cylinder body + sphere head + no-collision hat, mass 50, fragility 0,
  `ai: "wander"`, home positions alternating front/back, Kenney character models with `model_yaw` 180,
  status labels `[name, antic_text]` (`bomb_squad.gd:136-148`, `bomb_squad.gd:23-28`).
- Spawns 3 beach balls (skipped in the `bombs`/`bombs_guests` labs) (`bomb_squad.gd:149-152`).
- Players are spawned by `game.gd:204-205` right after, at the ring of 8 spawn points
  (`bomb_squad.gd:87-89`: radius 6 around (0, 1.3, 0.5)).

### `server_tick(dt)` — server, every physics tick (`bomb_squad.gd:161-174`)
Order: if the party is already over, only advance `_t` (and keep running crowd/solo labs) and return
(`bomb_squad.gd:162-166`). Otherwise: `super.server_tick` (counts `time_left`, `mode.gd:83-85`), `_t += dt`,
lab hook, then `_spawner`, `_tick_bombs`, `_tick_players`, `_tick_guests`.

- **`_spawner`** (`bomb_squad.gd:177-190`): spawn interval lerps 5.5 s → 2.2 s over the first 100 s;
  live-bomb cap = `1 + players/2 + int(t/35)` (minis don't count, `bomb_squad.gd:206-211`); one mega bomb
  at t > 85 s; "FINAL STRETCH: BOMB SHOWER!" announced at t ≈ 95 s. Kind pick (`bomb_squad.gd:193-203`):
  normal only for the first 30 s, then sticky 22 % (t > 30), splitter 22 % (t > 50), balloon 18 % (t > 65).
- **`_spawn_bomb`** (`bomb_squad.gd:302-347`): random sky position x ∈ [-7,7], y = 9, z ∈ [-6,7], retried
  to avoid the pool column (balloons: y = 7, z ∈ [4,7]); sphere + no-collision fuse parts; per-kind extras
  (balloon string + balloon, sticky nubs); `bounce` 0.3, `fragility` 0; balloon gets `gravity` 0, `damp` 0.6;
  a frozen red/yellow landing-ring prop at the drop point (except balloons); first-time callouts (`FIRST_TIME`,
  `bomb_squad.gd:43-48`).
- **`_tick_bombs`** (`bomb_squad.gd:214-251`): ring cleanup; per bomb — track held state and record
  `rel_pos` when a bomb leaves the hands (SWISH origin, `bomb_squad.gd:229-233`); balloon: pop if grabbed,
  else float toward the house (`bomb_squad.gd:413-420`); sticky: stick/bump logic (`bomb_squad.gd:350-380`);
  inside the pool box → `_defuse` (`bomb_squad.gd:242-244`); fuse down; `state` = 1 when fuse < 3 s,
  2 when stuck (`bomb_squad.gd:246`); fuse ≤ 0 → `_split` or `_explode` (`bomb_squad.gd:247-251`).
- **`_tick_players`** (`bomb_squad.gd:254-297`): hot hands (holding a non-mega bomb > 2 s → `knock(0.6)` +
  grab lock + announce, `bomb_squad.gd:256-266`); hug pin (x/z locked, no upward velocity, `bomb_squad.gd:268-275`);
  off-deck detection → respawn after 1 s (`bomb_squad.gd:276-287`); in the pool → splash, cannonball
  defuse if a sticky bomb is stuck to you, else "went for a swim", then respawn (`bomb_squad.gd:288-297`).
- **`_tick_guests`** (`bomb_squad.gd:575-600`): antics start after t > 38 s (labs: manually), max 1 active
  before t = 75 s then 2, interval lerps 11 s → 5 s; shuffled guest order [Rick, Deb, Clown, Kid] — Gary
  (index 4) never antics (`bomb_squad.gd:27`, `bomb_squad.gd:584-588`); step each active antic
  (`_antic_step`, `bomb_squad.gd:698-809`); a guest that wanders into the pool is reset home (`bomb_squad.gd:595-600`).

### Antic details (`bomb_squad.gd:619-827`)
- **Uncle Rick "dance"** (`bomb_squad.gd:711-725`): 1.2 s warn spinning in place, then 3.5 s charge at
  speed 6.0; within 1.1 m → impulse + `knock(1.3)`.
- **Aunt Deb "hug"** (`bomb_squad.gd:734-755`): warn 1.2 s, charge 5.0 s at speed 4.6; within 1.15 m →
  2.5 s hug pin via `_hug`.
- **The Clown "pie"** (`bomb_squad.gd:726-733`): stands still, throws 2 ballistic pies 1 s apart
  (`_throw_pie`, `bomb_squad.gd:812-827`: lead the target, splat prop with `life` 4.0, meta `clown_pie`).
  Pie hitting a player → `on_splat` counts `pied` (`bomb_squad.gd:567-570`, splat physics in `prop.gd:258-273`).
- **Birthday Kid "steal"** (`bomb_squad.gd:756-809`): picks the nearest eligible bomb (not mega/balloon,
  not stuck/held, low enough, `bomb_squad.gd:625-639`); warn → charge → within 1.0 m grabs it and runs
  away (7 s), holding it overhead (+1.6 m), steering away from the nearest player and off the pool;
  a player within 1.4 m tags them into dropping it; also drops if knocked over (`_knocked_over`,
  `bomb_squad.gd:694-695`) or on timeout.
- Victim choice prefers bomb carriers (`_victim`, `bomb_squad.gd:604-616`).
- Guest movement is force/torque driven (`_drive`, `bomb_squad.gd:677-691`): walk force toward target,
  upright torque, yaw steering via `signed_angle_to` (Kenney characters face +Z after `model_yaw` 180).

### Explosions and drains
- **`_explode`** (`bomb_squad.gd:487-537`): radial impulse to players in radius (power lerps 15 → 5 by
  distance, + 0.6× up, `knock(1.8)`; players in vehicles are skipped, `bomb_squad.gd:500`); impulse to
  guests/props in radius; drain = kind base (5/3/10) if on the deck else 1.0, + 3 per guest hit (mega + 4),
  + up to 12 more scaled by proximity when it goes off near the house (`bomb_squad.gd:517-525`).
- **`_drain`** (`bomb_squad.gd:540-548`): solo games drain 20 % gentler; party ≤ 0 → `_over_t = _t`,
  "PARTY OVER. Everyone went home."
- **`_defuse`** (`bomb_squad.gd:454-476`): +2 party (+6 mega); SWISH (+3 more, recorded in `swishes`) when
  the bomb was thrown from ≥ 6 m (`SWISH_DIST`, `bomb_squad.gd:21`) and lands in the pool; splash + steam fx.
- **`_split`** (`bomb_squad.gd:441-451`): 3 minis with outward velocity, inheriting `last_toucher`.
- **`_pop_balloon`** (`bomb_squad.gd:423-438`): grabbed balloon → despawn, spawn a normal bomb at the same
  place/velocity/fuse, hand it to the holder(s).

### Falls
- Player below `kill_y` (-6) → `on_player_fell`: clear hug, respawn at a random spawn point
  (`bomb_squad.gd:562-564`; threshold checked in `game.gd:599-603`).
- Prop below `kill_y - 10` → `on_prop_fell` (`game.gd:604-607`): guest → reset home (`bomb_squad.gd:551-555`);
  bomb → despawn (`bomb_squad.gd:556-558`).

### Match end
- `is_over()`: `time_left == 0` (survived) or 1.5 s after the party hit zero (`bomb_squad.gd:155-156`).
- `game.gd:386-387` calls `finish_match()` (`game.gd:427-438`): `results_text()` + `match_pay()`, records,
  results card for 10 s (`RESULTS_TIME`, `game.gd:49`), then back to the lobby (`game.gd:388-392`).
- `results_text()` (`bomb_squad.gd:867-892`): "PARTY SAVED"/"PARTY OVER", meter %, dunk/boom/guest/house
  counts, a rating line by meter tier, `note_all(everyone(), "Party saved")` on a win, and four awards:
  Pool MVP (dunks), Longest lob (swishes), Launched the most guests (shame), Clown's favourite target (shame).
- Early exit: the standard "back to the yard" vote (`game.gd:441-530`) works unchanged.

---

## 5. Networking

**The mode defines no `@rpc` functions of its own.** All networking is the generic pipeline in
`game.gd` / `player.gd`. These are the RPCs that carry this mode's data:

### Server → clients
| RPC | Reliability | Carries | Notes |
|---|---|---|---|
| `_c_load_mode(id)` | reliable, authority (`game.gd:213-214`) | mode id | Client frees the old mode, instantiates this one, runs `build_static()` (`game.gd:214-235`). |
| `_c_spawn(id, kind, xf, data)` | reliable, authority (`game.gd:250-251`) | entity id, kind ("prop"/"player"), transform, full spawn data dict | Every bomb/guest/pie/ring/beach ball. Data includes `parts` (shapes+colors), `mass`, `status` texts, `bomb` kind, `model`, `ai`, etc. (`bomb_squad.gd:315-343`, `bomb_squad.gd:141-146`). Late joiners get the whole `spawn_log` replayed (`game.gd:331-333`). |
| `_c_despawn(id)` | reliable, authority (`game.gd:289-290`) | entity id | |
| `_c_snap(ids, f, fl)` | unreliable_ordered, authority (`game.gd:781-782`) | packed PackedInt32Array ids + PackedFloat32Array (pos xyz, quat xyzw per entity) + PackedInt32Array net_flags | 30 Hz (`SNAP_INTERVAL`, `game.gd:47`), ≤ 32 entities per packet (`SNAP_CHUNK`, `game.gd:712`), unchanged entities skipped, full refresh every 30 snapshots (`game.gd:713`, `game.gd:718-756`). Teleports > 8 m snap instead of slide (`game.gd:778`, `game.gd:789-792`). |
| `_c_fx(kind, pos, size)` | unreliable, authority (`game.gd:1080-1081`) | "boom"/"poof"/"splash"/"steam"/"splat"/"tape", position, size | `game.fx()` spawns locally on the server too (`game.gd:1073-1077`). |
| `_c_sfx(event, pos, size, pitch, ui)` | unreliable, authority (`game.gd:1102-1103`) | sound event, position, size, pitch, is-UI flag | Not used directly by this mode (sounds ride `_c_fx` + local fuse loops). |
| `_c_announce(text, big)` | reliable, authority (`game.gd:1126-1127`) | message text, big flag | All the mode's callouts go through `game.announce()` (`game.gd:1120-1123`); plays `announce`/`announce_big` UI sound (`hud.gd:862-863`). |
| `_c_hud(h)` | unreliable_ordered, authority (`game.gd:1177-1178`) | the `hud()` dict: title (PARTY meter bar), timer, lines, center message | Sent every 0.2 s (`HUD_INTERVAL`, `game.gd:48`, `game.gd:397-422`). Built by `bomb_squad.gd:832-845`. |
| `_c_results(text)` / `_c_card(d)` | reliable, authority (`game.gd:1154-1155`, `game.gd:1171-1172`) | results text / results-card dict | End of match. |

### Clients → server
| RPC | Reliability | Carries | Notes |
|---|---|---|---|
| `_s_input_ex(m, r, aim, b, o, pc, d)` | unreliable_ordered, any_peer (`game.gd:697-698`) | move Vector2 (camera-relative), raw stick, aim Vector3 (camera ray), button bitmask, camera origin, press counters | Sent every frame (`game.gd:686`). Stored in `game.inputs[pid]` (`game.gd:705`). |
| `_s_input(m, r, aim, b)` | unreliable_ordered, any_peer (`game.gd:690-691`) | legacy fallback without counters | |
| `_s_have_body()` | reliable, any_peer (`player.gd:284-285`) | — | Own-body ack on the client. |
| `pregame_ask(what)` / `ask_end_match()` | reliable, any_peer (`game.gd:585-586`, `game.gd:451-452`) | pre-match / end-vote requests | Generic. |

### State encoding on the wire
- **Player `net_flags`** (`player.gd:311-317`): bit 0 grabbing, 1 knocked, 2 slap anim, 3 eliminated,
  4 in vehicle, 5 climbing, 6 shadow, 7 jump feel; bits 8+ = eid of what you hold / would grab.
  `prompt_for()` reads bit 0 to show the throw prompt (`bomb_squad.gd:851`).
- **Prop `net_flags`** (`prop.gd:253`): `round(health * 100) | (state << 8)`. The mode sets `state`
  (0/1/2) on bombs (`bomb_squad.gd:246`); clients read it back as `net_flags >> 8` for the fuse sound
  (`bomb_squad.gd:1225`) and status label (`prop.gd:357-358`).
- Bombs are synced like any prop: position/quaternion in snapshots; the sticky bomb's collision disable
  (`bomb_squad.gd:390-393`) is server-side only — clients see a frozen puppet anyway (`prop.gd:198-204`).

---

## 6. Physics and entities

Engine: **Jolt Physics at 60 Hz** (`project.godot:29-30`). Server simulates; clients show frozen
kinematic puppets that lerp toward snapshots (`prop.gd:198-221`, `player.gd:269-308`).

### Bodies and shapes
| Thing | Body | Shapes | Notes |
|---|---|---|---|
| Player | `RigidBody3D` | Capsule r 0.38, h 1.7 (`player.gd:256-261`) | mass 60, friction 0.8, `can_sleep = false`, angular damp 1.0, `collision_mask = 3` (layers 1+2) (`player.gd:250-263`). |
| Bomb | `RigidBody3D` (prop) | SphereShape r = kind radius + no-collision decorative parts (fuse, sticky nubs, balloon string/balloon) (`bomb_squad.gd:315-327`, `build.gd:633-684`) | mass 2–70 by kind, `bounce` 0.3, `fragility` 0 (`bomb_squad.gd:328`); balloon `gravity_scale` 0, `linear_damp` 0.6 (`bomb_squad.gd:329-331`, `prop.gd:116-119`). |
| Sticky bomb (stuck) | same body | — | `collision_layer = 0`, `collision_mask = 0` while stuck; original values saved in meta `col` and restored on unstick (`bomb_squad.gd:383-401`). Position is forced to owner + UP×1.25 every tick (`bomb_squad.gd:366-368`, `HEAD` at `bomb_squad.gd:22`). |
| Guest | `RigidBody3D` (prop) | Cylinder r 0.3 h 1.1 + sphere head r 0.25 + no-collision hat cylinder (`bomb_squad.gd:141-144`) | mass 50, friction 0.9, fragility 0, `ai: "wander"` (`prop.gd:324-340`: mill near home, upright torque). Kenney character model stretched over the box (`prop.gd:51-83`). |
| Pie | `RigidBody3D` (prop) | 2 cylinders, top no-collision (`bomb_squad.gd:822-825`) | `splat: true` → contact monitor + `body_entered` (`prop.gd:135-138`); splats after being thrown fast (`prop.gd:227-233`, `prop.gd:258-273`), `life` 4.0. |
| Landing ring | `RigidBody3D` (prop) | 2 flat cylinders, both no-collision (`bomb_squad.gd:337-339`) | `frozen: true` (FREEZE_MODE_STATIC) + `nograb: true` (`bomb_squad.gd:340`, `prop.gd:125-132`). |
| Beach ball | `RigidBody3D` (prop) | Sphere r 0.4 (`bomb_squad.gd:150-152`) | mass 1, bounce 0.8. |
| Level geometry | `StaticBody3D` | BoxShape3D / CylinderShape3D (`build.gd:433-489`) | Default layer 1. Pool water surface is a non-colliding box (`bomb_squad.gd:103`). |
| Hard walls | `StaticBody3D` | BoxShape3D on **layer 2**, mask 0 (`build.gd:705-716`) | Player-only: thrown bombs and pies pass through, players can't (`mode.gd:218-224`, `player.gd:263`). Plus a solid invisible floor at y = -3 from `wall_in(..., floor=true)` (`mode.gd:242-243`). |

### Layers
- Layer 1: world/static (default) — level, floor.
- Layer 2: player-only barriers (`build.gd:707`); players mask 3 so they hit both (`player.gd:263`).
- Sticky bombs temporarily go to layer/mask 0 (`bomb_squad.gd:392-393`).

### Forces the mode applies (all server-side, per physics tick)
- Balloon steering: `apply_central_force((want - v) * 3 * mass)` toward a point above the house with a
  sine bob (`bomb_squad.gd:413-420`).
- Guest walking (`_drive`): `apply_central_force((dir*speed - hv) * 6 * mass)` + upright torque
  `up.cross(UP) * mass * 25 - ω_xz * mass * 3` + yaw steering (`bomb_squad.gd:677-691`).
- Explosions: `apply_central_impulse` on players (`bomb_squad.gd:505`), guests/props
  (`bomb_squad.gd:514`); Uncle Rick's charge hit (`bomb_squad.gd:720`).
- Sticky carry: bomb position/velocity hard-set to the owner each tick (`bomb_squad.gd:366-368`).
- Hug pin: player x/z hard-set, vertical velocity clamped (`bomb_squad.gd:270-273`).

### Grab / carry / throw (player.gd — the mode relies on all of it)
- Grab: tap = pick up and keep, hold = hang on (`player.gd:508-548`); reach 2.0 m from the chest
  (`player.gd:30`, `player.gd:1436-1465`); candidate scoring by distance + aim angle.
- Carry: critically damped spring at the grip point, weight support split by carrier count
  (`player.gd:1550-1635`). Weight classes: < 8 kg → spring 24 rad/s, speed ×1.0; < 25 kg → 16, ×0.85;
  above → 10, ×0.6 (`player.gd:61`). Grab strength 420 N (`player.gd:23`).
  - A 4 kg bomb: light class, sprintable. The 70 kg mega: 686 N of weight > 420 N → "over" class with one
    carrier (dragged at ×0.4 speed, `player.gd:1603-1608`); two carriers (840 N) can lift it — this is the
    "carry it TOGETHER" design (`bomb_squad.gd:47`).
- Throw: hold slap to wind up (0.6 s to full, `player.gd:50`), release to throw; speed lerps 3.5 → 15 m/s
  scaled by `sqrt(10/mass)` clamped 0.35–1.0 (`player.gd:51-52`, `player.gd:1677-1696`); with a camera it
  arcs to the crosshair point (`player.gd:1684-1693`), otherwise along the aim tipped up (`player.gd:1694-1696`).
  Bots/labs (input without `"r"`) are `scripted` and use the instant legacy throw
  (`player.gd:510`, `player.gd:556-558`, `player.gd:1766-1776`).
- `grab_lock` after a throw until the button is released (`player.gd:151`, `player.gd:1754`); the mode
  also sets it on hot hands (`bomb_squad.gd:262`) and on sticky stick (`bomb_squad.gd:365`, `bomb_squad.gd:386`).
- Player and held prop stop colliding with each other while held (`add_collision_exception_with`,
  `player.gd:1519-1524`), for 0.3 s after release (`player.gd:40`).
- `knock(t)`: stun timer + forced release (`player.gd:296-298`).

### Joints / vehicles
- No joints (duct tape unused; `allow_tape` left false, `mode.gd:38`).
- No vehicles. Players in vehicles are excluded from explosion impulses (`bomb_squad.gd:500`) and sticky
  bumps (`bomb_squad.gd:373`) — defensive checks only.

### Interpolation
- Every entity uses physics interpolation (`game.gd:263`); an `InterpGuard` resets interpolation for any
  body that teleported further than the tick's movement budget (`game.gd:864-887`) — this covers the mode's
  bare `global_position =` writes (sticky carry, hug pin, kid carry, respawn).

---

## 7. Player input used

Button bits (documented at `game.gd:610-614`, defaults in `controls.gd:9-36`):

| Bit | Action | Default | Used by this mode for |
|---|---|---|---|
| — | move (`m`, camera-relative) | WASD / left stick | Running around the deck. |
| — | aim (`a`, camera ray) | mouse / right stick | Throwing direction, grab candidate scoring. |
| 1 | jump | Space / A | Reaching balloons (jump + grab to pop, `bomb_squad.gd:39`, `bomb_squad.gd:1019-1032`); cannonballs. |
| 2 | grab | LMB / RT | Pick up / carry / keep bombs (`player.gd:508-548`). |
| 4 | slap | RMB / RB | **Throw** what you hold (hold to wind up, `player.gd:562-572`). |
| 16 | sprint | Shift / LB | Faster carrying (light bombs only, `player.gd:427`). |
| 8/32/64/128/256 | use/brake/rotate/reload/crouch | E / LT / Q / R / C | Not used by this mode. |

- The mode itself reads no button bits; it observes `p.grab_target` and `p.net_flags` (`bomb_squad.gd:257`,
  `bomb_squad.gd:851`).
- Client prompts (`prompt_for`, `bomb_squad.gd:849-864`): sticky bomb at head height → "STICKY BOMB! bump
  a friend jump in the POOL"; holding a bomb → "MEGA BOMB carry to the POOL" or "{slap} throw at the POOL"
  (`{slap}` renders as the player's own throw button, `intros.gd:3`).
- How-to-play card: `intros.gd:57-66` (goal, grab/slap explanation, SWISH tip, "Co-op").
- Lab/bot input is injected as `game.inputs[pid] = {"m": ..., "b": ..., "a": ...}` with no `"r"` key,
  which makes the player `scripted` (legacy throws, hold-to-carry) (`player.gd:510`, `bomb_squad.gd:956`, `bomb_squad.gd:1161`).

---

## 8. Visuals and audio built

### Level visuals (`build_static`, `bomb_squad.gd:92-132`)
- Wooden deck with pool hole, blue pool floor, see-through animated water surface (the pool colour
  `Color(0.35, 0.7, 1.0, 0.55)` matches `Build.WATERS[0]`, so it gets the cartoon water shader,
  `bomb_squad.gd:103`, `build.gd:251-279`, `build.gd:264-265`).
- "DUNK BOMBS HERE" sign board (`bomb_squad.gd:104`, `build.gd:574-596`), white pool rim (`bomb_squad.gd:106-110`).
- House wall + roof + 3 windows + banner cloth + "HAPPY BIRTHDAY" Label3D (`bomb_squad.gd:112-117`).
- Picket fences on both sides (`Build.fence_wall`, `bomb_squad.gd:119-120`, `build.gd:418-430`), lawn
  below the front edge (`bomb_squad.gd:121`), Kenney neighbourhood ring via `Build.surround`
  (`bomb_squad.gd:132`, `build.gd:326-355`; seeded, so identical on every peer).
- Party props: table + `food/cake-birthday`, `food/burger`, `food/soda-can` models, 4 `holiday/present-*`
  models, a black grill cylinder (`bomb_squad.gd:123-130`).
- All colours go through `Build.mat()`'s graded toon/triplanar-texture treatment (`build.gd:107-138`).

### Entity visuals
- Bombs: coloured sphere + fuse cylinder; balloon gets a string + red balloon sphere; sticky gets 4 green
  nubs (`bomb_squad.gd:315-327`). Landing rings: red/yellow translucent discs (`bomb_squad.gd:337-339`).
- Guests: Kenney character models `character-male-f`, `character-female-e`, `character-male-c`,
  `character-female-a`, `character-male-a` (`GUEST_LOOKS`, `bomb_squad.gd:24`), stretched over the capsule
  box, `model_yaw` 180, uniform-tinted (`bomb_squad.gd:146`, `prop.gd:51-83`); walk/idle animation driven
  by movement (`prop.gd:75-76`, `prop.gd:215-216`).
- Status labels: every bomb and guest carries a floating Label3D driven by `state`
  (`bomb_squad.gd:30-41` status arrays, `bomb_squad.gd:138-140`, `prop.gd:165-177`, `prop.gd:390-396`).
  Alarm states (text with "!", e.g. "!! BOOM SOON !!") show from anywhere and bigger (`prop.gd:403-409`).
- FX (`game.fx` → `fx.gd`): `boom` (orange growing sphere, `fx.gd:154-157`), `poof` (grey puff,
  `fx.gd:162-165`), `splat` (`fx.gd:170-173`), `steam` and `splash` particle bursts (`fx.gd:189-192`,
  `fx.gd:197-199`). Used at: explosions (`bomb_squad.gd:496`), defuses (`bomb_squad.gd:473-474`),
  balloon pop / splitter (`bomb_squad.gd:433`, `bomb_squad.gd:446`), sticky pass (`bomb_squad.gd:379`),
  swims (`bomb_squad.gd:290`, `bomb_squad.gd:598`), pie poof (`bomb_squad.gd:827`).

### HUD (`bomb_squad.gd:832-845`, rendered by `scripts/ui/hud.gd`)
- The PARTY meter **is the title**: `"PARTY  [|........]  63%"` top centre, plus timer and the lines
  "Bombs go in the POOL" / "Dunked %d Boom %d".
- Center messages: "BOMBS IN THE POOL!" for the first 7 s; flashing "THE PARTY IS DYING!" when party < 25
  (`hud.gd:767`).
- Announcements: reliable RPCs with `announce`/`announce_big` sounds (`game.gd:1120-1129`, `hud.gd:862-863`).

### Audio
- **Fuse loop**: every bomb entity gets a looping 3D `AudioStreamPlayer3D` on the "fuse" event
  (`bomb_squad.gd:1210-1227`, `audio.gd:157-174`; file `audio/fuse/fuse_0.ogg`). Client-side `_process`:
  volume lerps -18 → -8 dB and pitch 1.0 → 1.35 when the synced state is 1 (fuse < 3 s)
  (`bomb_squad.gd:1225-1227`).
- One-shots via fx: `boom` (explosion oggs, `audio/boom/`), `splash` (water sink/woosh, `audio/splash/`),
  `poof` (sink drain, `audio/poof/`), `steam` (`audio/steam/`), `splat` (slime, `audio/splat/`) — played by
  `game.fx()` on every peer (`game.gd:1073-1077`, `game.gd:1080-1084`).
- Physics impact sounds from prop motion (`prop.gd:465-485`, `audio.gd:177-184`).
- Music: the `"tense"` set (`music.gd:24`).

---

## 9. Bots

- **No mode-specific bot AI.** `bomb_squad.gd` has no `bot_input()` method, so filler bots fall back to
  `Bots.wander()`: walk in a slow circle, occasional jump/grab/slap (`bots.gd:135-140`, `bots.gd:144-146`).
- `bombs` is explicitly listed in `NO_AI` — "wandering bots that walk, jump, grab and slap at random: the
  match runs and ends, but they don't really play" (`bots.gd:13-15`, `bots.gd:33`).
- With BOTS ON, `Bots.fill()` spawns filler bodies (peer ids 800+) up to `FILL_TO` = 4 right after the
  people (`bots.gd:27`, `bots.gd:98-124`); player range defaults to [2, 12] (`lobby.gd:27`, `lobby.gd:739-745`).
- The mode is **not in the lobby vote list** (`lobby.gd:6-15`); it's "parked / --mode only" (`bots.gd:33`).
- Bot bodies are excluded from awards/MVP/pay via `is_bot_id()` (`mode.gd:338-343`).
- The labs simulate "bots" by injecting random inputs directly (`bomb_squad.gd:1151-1161`), mirroring
  `game.gd`'s own random bot input (`game.gd:627-636`).

---

## 10. Labs

Runner: `lab.sh` maps `bombs|bombs_*` to `--mode=bombs --lab=<scenario>` (`lab.sh:28`, run command at
`lab.sh:93`: headless, `--fixed-fps 60`, port 7799). `prematch_*` labs also run in this mode (`lab.sh:40`).
`tools/test_changed.sh:126` maps edits to `bomb_squad.gd` onto these labs. All scenarios are implemented
inside `bomb_squad.gd:895-1196`; results print as `LAB <name> {json}` via `lab_report()` (`mode.gd:721-729`),
which quits the game. `Net.lab` gates the spawner/antics so labs stay scripted
(`bomb_squad.gd:169-170`, `bomb_squad.gd:178-179`, `bomb_squad.gd:577-578`).

| Lab | What it tests | Code |
|---|---|---|
| `bombs` | The mechanics chain: sticky grab → sticks to head → bump-pass to a dummy → dummy cannonballs into the pool; aimed 7.5 m lob → SWISH dunk; splitter → 3 minis; balloon floats above standing reach → jump+grab pops it into a held normal bomb; bomb by the house + guests drains the party from 80. `BOMB_AIM_Y` env var tunes the lob aim (`bomb_squad.gd:947`). | `bomb_squad.gd:946-1049` |
| `bombs_guests` | Each saboteur lands on the host in turn: Rick knocks you, Deb pins you (you can't walk away, still holding your bomb), the Clown pies you, the Kid steals a bomb and you tag it back. | `bomb_squad.gd:1052-1143` |
| `bombs_solo` / `bombs_crowd` | Full 120 s rounds with 1 or 4 players (3 extra bodies, peer ids 901-903) playing random inputs with the real spawner and antics; reports party, survived time, dunks, explosions, antic count, kinds seen, max live bombs. | `bomb_squad.gd:1146-1171` |
| `bombs_show` | Sets up a busy mid-round moment (t = 60, party 63, sticky on head, balloon, splitter, falling bomb, Kid stealing, Clown aiming) for `--screenshot` runs. | `bomb_squad.gd:1178-1196` |
| `bombs_lawn` | Knocked off the front edge onto the lawn → back on the deck within ~2 s (the `_off` respawn, `bomb_squad.gd:276-287`). | `bomb_squad.gd:931-943` |

Also exercised here: the pre-match screen labs (`lab.sh:40`), since this mode has an intro card
(`prematch.gd:122-125`).

---

## 11. Port risks

### 11.1 Jolt-specific force behaviour
The whole feel is force/torque tuning against Jolt's 60 Hz solver (`project.godot:29-30`): guest walking
and uprighting (`bomb_squad.gd:677-691`), balloon steering (`bomb_squad.gd:413-420`), the grab spring with
per-carrier weight support and inertia-tensor queries (`player.gd:1577-1635`, note
`get_inverse_inertia_tensor()` at `player.gd:1598`), explosion impulses (`bomb_squad.gd:505`, `bomb_squad.gd:514`).
Unity's PhysX (or a custom solver) will step these differently: spring gains, damping, upright torques and
impulse magnitudes all need re-tuning, and the "two carriers can lift the mega but one drags it" behaviour
depends on the 420 N strength vs 686 N weight arithmetic (`player.gd:23`, `player.gd:1644-1653`) plus how
the solver handles two springs on one body.

### 11.2 Server-authoritative snapshot pipeline
Custom 30 Hz packed snapshots with per-entity `net_flags`, delta skipping, 32-per-packet chunking, full
refresh every 30 snapshots, and 8 m teleport snapping (`game.gd:708-799`). The bit layouts
(`player.gd:311-317`, `prop.gd:253`) are load-bearing: the mode reads `net_flags & 1` for prompts
(`bomb_squad.gd:851`) and `net_flags >> 8` for the fuse sound (`bomb_squad.gd:1225`). A Unity port needs
either Netcode for GameObjects with a custom transform sync or this exact scheme re-implemented; the
unreliable_ordered channel semantics (Godot RPC channels, `game.gd:690`, `game.gd:781`) have no direct
Unity equivalent.

### 11.3 Frozen-puppet clients
Clients run the same RigidBody3D scenes but frozen/kinematic with collisions off, lerping toward snapshot
targets (`prop.gd:198-221`, `player.gd:269-308`), plus physics interpolation and the InterpGuard teleport
reset (`game.gd:263`, `game.gd:864-887`). The mode writes `global_position` directly in several places
(sticky carry `bomb_squad.gd:366`, hug pin `bomb_squad.gd:272`, kid carry `bomb_squad.gd:799`, respawn
`mode.gd:211`) and relies on the guard to avoid interpolation smear. Unity: Rigidbody interpolation +
explicit teleport handling must reproduce this.

### 11.4 Collision-exception and layer tricks
- Player and held prop disable mutual collision via `add_collision_exception_with` with a 0.3 s
  re-enable window (`player.gd:1519-1524`, `player.gd:40`).
- Sticky bombs zero their layer/mask while stuck and restore from meta (`bomb_squad.gd:390-401`).
- Layer 2 = player-only barriers that thrown stuff passes through (`build.gd:705-716`, `player.gd:263`).
Unity's collision matrix is per-layer-pair, not per-body masks with exceptions; these three mechanisms
need explicit redesign (e.g. trigger colliders + a "held" filter, or physics layers per role).

### 11.5 Godot-only APIs used throughout
`set_meta`/`get_meta`/`has_meta` (everywhere: `last_toucher`, `grabbers`, `col`, `clown_pie`, `is_player`),
`is_instance_valid`, `queue_free`, `Transform3D`/`Basis`/`Quaternion`/`AABB`, `Label3D` with billboards and
visibility ranges (`build.gd:527-538`, `prop.gd:165-177`), `GPUParticles3D` bursts (`fx.gd:186-205`),
tweens (`fx.gd:179-183`), `AudioStreamPlayer3D` pooling with `unit_size`/`max_distance`
(`audio.gd:96-103`, `audio.gd:157-174`), `PhysicsRayQueryParameters3D` queries (`mode.gd:774-798`,
`player.gd:1718-1746`), `@rpc` annotations with authority/any_peer + reliable/unreliable_ordered
(`game.gd:213` etc.), `--headless` lab runs with input injection (`lab.sh:93`). All need Unity equivalents.

### 11.6 Throw feel depends on the camera-ray crosshair
Human throws arc to the crosshair point via `Aim.launch_dir` with gravity/drag of the body
(`player.gd:1677-1696`, `scripts/aim.gd`), using the client's camera origin sent in input (`game.gd:668-674`,
`player.gd:39` `CAM_ORIGIN_MAX`). Bots/labs get the simpler aim-tipped throw (`player.gd:1694-1696`,
`player.gd:1766-1776`). The SWISH mechanic (`bomb_squad.gd:461-468`) measures horizontal distance from the
release point, so throw speed/arc tuning directly changes how often SWISHes happen.

### 11.7 Sticky-bomb kinematic hack
A stuck bomb is a dynamic body whose transform is overwritten every tick to owner + 1.25 m up with the
owner's velocity (`bomb_squad.gd:366-368`), collision disabled, and released by `p._release()` +
`grab_lock` (`bomb_squad.gd:383-389`). In Unity this is cleaner as a parented/kinematic object, but the
bump-to-pass detection (1.3 m horizontal, 1.2 m vertical, 0.8 s cooldown, `bomb_squad.gd:369-380`) and the
cannonball defuse (pool box test on the *player*, `bomb_squad.gd:288-293`) must behave identically.

### 11.8 Guest AI is physics-driven, not animated
Guests are rigid bodies walked with forces and uprighted with torque (`bomb_squad.gd:677-691`); facing
uses `signed_angle_to` against the model's +Z convention (`bomb_squad.gd:686-691`). Knocked-over detection
is `basis.y · UP < 0.5` (`bomb_squad.gd:694-695`). The Kenney models' walk/idle animation switches on
horizontal speed (`prop.gd:215-216`). A Unity port can either reproduce the force-walking (and its
comedy of guests toppling) or swap in a character controller — but the antic timings and hit radii
(`bomb_squad.gd:711-809`) are tuned against the force version.

### 11.9 Hit detection is pure distance math
Everything gameplay-relevant is `in_box` / distance checks against constants (pool box `bomb_squad.gd:14-16`,
bump radii `bomb_squad.gd:376`, `bomb_squad.gd:719`, `bomb_squad.gd:742`, `bomb_squad.gd:771`, `bomb_squad.gd:802`,
blast radii `bomb_squad.gd:29-42`). Easy to port, but the numbers assume Jolt body sizes and the 0.38 m
player capsule radius (`player.gd:258`).

### 11.10 Look: toon shading, triplanar textures, ink outlines, water shader
`Build.mat()` grades every colour and applies painted triplanar textures + toon lighting + an ink-outline
overlay shader (`build.gd:107-162`, `build.gd:175-202`), and the pool uses a hand-written animated water
shader (`build.gd:204-230`, `build.gd:251-260`). Reproducing the "toy diorama" look in Unity means porting
these shaders or accepting a different look.

### 11.11 Deterministic level building
`build_static()` runs on every peer and must be deterministic (`mode.gd:2-3`); the only randomness in it
is `Build.surround`, which is seeded (12) (`bomb_squad.gd:132`, `build.gd:329-330`). Gameplay randomness
(spawn positions, fuse times, antic order) is server-only and replicated through spawn RPCs / snapshots,
so a Unity port must keep build-time RNG out of the shared path.

### 11.12 Lab infrastructure
The labs inject inputs into `game.inputs[pid]` and assert on `lab_m` results printed as JSON
(`bomb_squad.gd:918-1196`, `mode.gd:706-729`), run headless at a fixed 60 fps (`lab.sh:93`). Porting the
test harness means reproducing headless runs, deterministic fixed-step physics, and the input-injection
pattern (including the `scripted` flag that changes throw behaviour, `player.gd:510`).