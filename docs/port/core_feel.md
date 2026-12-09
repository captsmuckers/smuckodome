> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Core feel — Unity port notes

> Written 2026-12-08 by reading the code (no game runs were done). Every claim cites `file:line`.
> Scope: `scripts/feel/*.gd` and where `scripts/entities/player.gd`, `scripts/camera_rig.gd` and the
> modes (`scripts/modes/paintball.gd`, `games/deadline/game.gd`, `games/floor_is_lava/game.gd`) use them.
> Design source: `docs/designs/game_feel_guide.md`; port plan: `docs/designs/unity_port_plan.md`.

---

## 1. Summary

"Feel" is the set of systems that make the game answer the player's input at once and read like its
genre. It has three layers:

1. **Movement / camera profiles** (`scripts/feel/profiles.gd`): one shared player body
   (`scripts/entities/player.gd`) and one camera rig (`scripts/camera_rig.gd`), tuned per genre by a
   mode picking a profile name (`move_profile`: "party" default, "shooter", "platformer"). All the
   numbers are data in one table so they can be tuned or carried to another engine without touching
   code (`scripts/feel/profiles.gd:2-11`). The climb / mantle / step-up numbers live in one table too
   (`scripts/feel/climb.gd:2-8`).
2. **Shooter handling as data** (`scripts/feel/weapon_feel.gd`): per-weapon recoil patterns, weight
   classes (raise / swap / ads times), reload stages, input buffer, spread and bloom — read on the
   **server** (spread, reload stages, timers) and on the **client** (recoil kicks, crosshair, the same
   timers predicted so the local shot happens on the frame of the press)
   (`scripts/feel/weapon_feel.gd:2-6`).
3. **Client feedback** (`scripts/feel/recoil.gd`, `hitmarker.gd`, `local_shot.gd`): camera recoil and
   recovery, the hit-nudge, controller aim slowdown; predicted / confirmed / cancelled hit markers and
   damage arcs; own-shot effects (sound, tracer, flash) kept on a leash so a shot the server refuses
   can be cut short (`scripts/feel/recoil.gd:2-5`, `scripts/feel/hitmarker.gd:2-7`,
   `scripts/feel/local_shot.gd:2-9`).

The game is server-authoritative: the server simulates the body and decides hits, damage and ammo.
The client turns the camera locally at render rate, and in the two shooter modes predicts its own
shots on the physics frame of the press (game feel guide "tier 1",
`docs/designs/game_feel_guide.md:29-36`). Movement itself is **not** predicted today — the client's
own body is drawn from 30 Hz snapshots (`docs/designs/game_feel_guide.md:25`,
`scripts/feel/profile_lab.gd:460` "no prediction yet").

---

## 2. Files

| File | Role |
|---|---|
| `scripts/feel/profiles.gd` (71 lines) | Movement (`MOVE`) and camera (`CAM`) profile tables + the three static lookups `name_of` / `move` / `cam`. Pure data + tiny functions. |
| `scripts/feel/climb.gd` (52 lines) | Climb / mantle / step-up / landing numbers in one table `T`. Pure data (only `Vector2`), read by `player.gd` and `scripts/procgen/reach.gd`. |
| `scripts/feel/weapon_feel.gd` (194 lines) | Shooter handling as data: constants (buffer, recoil recovery, ADS), weight classes, reload stages, Deadline spread constants, per-weapon tables `DEADLINE` / `PAINTBALL`, and static helpers (kick, reload plan, ads step, spread, input buffer, seeded shot RNG, lab deviation helpers). |
| `scripts/feel/recoil.gd` (87 lines) | Client: gun kick on the camera, recovery drift, hit nudge, controller aim slowdown. Works on the rig's `pitch` / `yaw` from the outside (no `camera_rig.gd` change). |
| `scripts/feel/hitmarker.gd` (248 lines) | Client: crosshair symbols (predicted / hit / kill / headshot / headshot-kill), red damage arcs, optional spread ticks. A `Control` under a `CanvasLayer`; runs headless too (labs read `stats`). |
| `scripts/feel/local_shot.gd` (159 lines) | Client: effects of my own shots (sound, tracer / flash nodes), numbered per shot, cut short when the server refuses. |
| `scripts/feel/profile_lab.gd` (524 lines) | Lab: measures movement / camera profiles in the real mode, server-side and with a real lagged `--join` client. |
| `scripts/camera_rig.gd` (322 lines) | The third-person orbit camera. Reads the camera profile (`Profiles.cam`), eases follow / lead / drop / speed-FOV, owns shoulder + zoom (ADS), mouse / pad look, settings load. |
| `scripts/entities/player.gd` (2734 lines) | The shared player body (server-simulated `RigidBody3D`). Reads `Profiles.move` (turn, speed, strafe / back, crisp vs spring control, air steering) and `Climb.T` (mantle, step-up, climb volumes). |
| `scripts/modes/mode.gd` | Base mode: declares `move_profile` (line 30), `cam_dist` / `cam_pitch` / `cam_yaw` (25-27), `feel_off` (51). |
| `scripts/game.gd` | Creates the rig (156-159), calls `rig.reset_for(mode)` on mode load (230), builds the input dict sent to the server (620-686), dispatches feel labs (126-134). |
| `scripts/modes/paintball.gd` | Shooter mode 1: uses `WF`, `Recoil`, `Hitmarker`, `LocalShot` on both peers (server timers + client prediction). |
| `games/deadline/game.gd` | Shooter mode 2: same stack, plus the shoulder camera and the state reconciliation. |
| `games/floor_is_lava/game.gd` | Platformer mode: `move_profile = "platformer"` (299), camera dist / pitch from the profile (300-301), turns `parkour` on (4073, 4218). |
| `scripts/procgen/reach.gd` | Level generator: reads `Profiles.MOVE["platformer"]` and `Climb.T` to report what the movement constants allow on paper (67-96). |
| `scripts/feel_lab.gd` (359 lines) | Lab: platformer feel (jumps, launches, drops, knocks) in any mode. |
| `games/deadline/gunfeel_lab.gd`, `scripts/modes/paintball/pb_feel_lab.gd` | Labs: gun feel with a real lagged client (see §8). |
| `games/floor_is_lava/pk_lab.gd` | Lab: climb / mantle feel (`lava_pk_feel`, `lava_pk_net`). |

---

## 3. Public API

Everything other code calls. All `static` unless noted.

### profiles.gd

| Call | Params | Does |
|---|---|---|
| `Profiles.name_of(mode)` | `mode` (Node, may be null) | The profile name a mode picks: `mode.move_profile` if it is a key of `MOVE`, else "party" (`scripts/feel/profiles.gd:59-63`). |
| `Profiles.move(mode)` | `mode` | The movement row (a `Dictionary`) for the mode (`scripts/feel/profiles.gd:66-67`). |
| `Profiles.cam(mode)` | `mode` | The camera row (`Dictionary`) (`scripts/feel/profiles.gd:70-71`). |
| `Profiles.MOVE` / `Profiles.CAM` | — | The raw tables, read directly by `profile_lab.gd:132,134,462`, `reach.gd:70`, `paintball.gd:55`, `deadline/game.gd:1288,5957-5958`, `floor_is_lava/game.gd:300-301`. |

### climb.gd

| Call | Does |
|---|---|
| `Climb.T` | The whole table (one `Dictionary`, `scripts/feel/climb.gd:9-52`). Read key by key; `player.gd` aliases the important ones as consts (`scripts/entities/player.gd:103-114`) and reads the rest inline (`player.gd:1076,1092,1101,1106,1108,1118,1184,1221,1229,1233,1239,1315,1317,1320,1338,1358,1384`). `reach.gd:76-95` reads it for the generator's theory. |

### weapon_feel.gd

| Call | Params | Does |
|---|---|---|
| `WF.row(table, wname)` | table (`DEADLINE`/`PAINTBALL`), weapon name | The weapon's handling row; default `{"class": "medium", "pattern": []}` (`scripts/feel/weapon_feel.gd:92-93`). |
| `WF.cls(table, wname)` | table, weapon name | The weapon's weight-class row (`raise` / `swap` / `ads_in` / `ads_out`) (`weapon_feel.gd:96-97`). |
| `WF.kick(table, wname, i)` | table, weapon name, shot index `i` | The kick of shot `i` of a burst as `Vector2(up, right)` degrees; past the pattern's end the last `LOOP` entries repeat (`weapon_feel.gd:101-109`). |
| `WF.reload_plan(table, wname, total)` | table, weapon name, total seconds | `{"t": total, "in": seconds until the ammo counts, "out": seconds until the magazine is out}` (`weapon_feel.gd:113-115`). |
| `WF.ads_step(k, want, table, wname, dt)` | current blend 0..1, want-aimed bool, table, weapon name, dt | One step of the aim-down-sights blend: in over `ads_in`, out over `ads_out` (`weapon_feel.gd:119-123`). |
| `WF.dl_spread(wname, ads, speed, air, bloom)` | weapon name, ads 0..1, horizontal m/s, airborne, bloom | Deadline's hip-fire cone in radians (`weapon_feel.gd:128-130`). |
| `WF.dl_bloom_add(wname)` | weapon name | Bloom added per shot (weapon's `bloom` or `DL_SPREAD.bloom`) (`weapon_feel.gd:133-134`). |
| `WF.buf_press(buf, action, now)` | buffer dict, action name, clock | Remember a press (`weapon_feel.gd:138-139`). |
| `WF.buf_want(buf, action, now)` | buffer dict, action name, clock | True if the press is within `BUFFER_T` (`weapon_feel.gd:142-143`). |
| `WF.buf_take(buf, action)` | buffer dict, action name | Use the buffered press up (`weapon_feel.gd:146-147`). |
| `WF.shot_rng(pid, n, k)` | peer id, shot number, ray number | A `RandomNumberGenerator` seeded identically on server and shooter's client, so the tracer and the predicted marker show the shot the server really fired (`weapon_feel.gd:154-157`). |
| `WF.dev_of(aim, d)` | aim vector, shot direction | (labs) How far `d` points off `aim` in the aim's own frame (`weapon_feel.gd:162-170`). |
| `WF.dev_match(srv_log, pid, cl)` | server log, peer id, client log | (labs) Match client-predicted rays against the server's real ones (`weapon_feel.gd:175-194`). |
| Constants | — | `BUFFER_T` (32), `RECOVER_DELAY` (33), `RECOVER_RATE` (34), `RESET_T` (35), `ADS_RECOIL` (36), `LOOP` (37), `CLASSES` (41-45), `STAGES` (50), `DL_SPREAD` (56), `DL_BLOOM_HOLD` (57), `DL_BLOOM_DECAY` (58), `DEADLINE` (59-80), `PAINTBALL` (85-89). |

### recoil.gd (instance, one per client)

| Call | Params | Does |
|---|---|---|
| `Recoil.new()` | — | Fresh state (`scripts/feel/recoil.gd`). |
| `shot(rig, table, wname, now, scale)` | camera rig, weapon table, weapon name, clock seconds, kick scale | A shot left the gun: kick the camera by the pattern's next row (x `scale`), return the kick. Resets the pattern after `RESET_T` off (`recoil.gd:22-36`). Called by `paintball.gd:2770`, `deadline/game.gd:6526`. |
| `tick(rig, dt, now)` | rig, dt, clock | Every frame: drift the camera back once the trigger is off (never past where the burst began), play out a hit nudge (`recoil.gd:40-62`). Called by `paintball.gd:2510`, `deadline/game.gd:6721`. |
| `nudge(rig, me_pos, from, deg)` | rig, my position, hit world position, degrees | Got hit: a small push of the view away from the hit, back within `NUDGE_T` (0.14 s) (`recoil.gd:66-73`). Called by `paintball.gd:2101`, `deadline/game.gd:6710`. |
| `Recoil.aim_slowdown(rig, dt, over_target, k)` | rig, dt, bool, kept-share | **static.** Controller only: while the crosshair is over a target, undo part of this frame's stick turn (`recoil.gd:78-87`). Called by `paintball.gd:2512`, `deadline/game.gd:6739`. |

### hitmarker.gd (Control, one per client)

| Call | Params | Does |
|---|---|---|
| `Hitmarker.attach(parent, layer)` | parent Node, canvas layer | Create the marker under a new `CanvasLayer`, return it (`hitmarker.gd:32-41`). Called by `paintball.gd:2566` (layer 2), `deadline/game.gd:6289` (layer 3). |
| `Hitmarker.window_for(rtt)` | round-trip seconds | How long to wait for the server's word: `rtt + MARGIN + one physics tick` (`hitmarker.gd:60-61`). |
| `predict(window)` | seconds to wait (< 0: `confirm_window`) | My own ray hit something: show a thin marker now, tick (`hitmarker.gd:66-71`). |
| `confirm(kind)` | `Hitmarker.HIT / KILL / HEAD_KILL / HEAD` | The server says my shot hit: turn the predicted marker solid (or show one), sound on top for head / kill (`hitmarker.gd:75-98`). |
| `cancel_pending()` | — | The server refused: drop any waiting prediction (`hitmarker.gd:102-109`). |
| `hurt(from)` | world position | An arc points at whoever hit me for a second (`hitmarker.gd:113-117`). |
| `pulse()` | — | My own shot: the spread ticks jump open for a moment (`hitmarker.gd:121-122`). |
| `set_shown(on)` | bool | Show / hide the whole layer (`hitmarker.gd:53-55`). |
| `pending()` / `showing()` | — | (labs / debug) Count of waiting predictions; state of the shown marker (`hitmarker.gd:125-132`). |
| Fields | — | `sound_cb` (Callable, `hitmarker.gd:11`), `confirm_window` (12), `ticks_on` (16), `spread_px` (17), `dim` (18), `view_cam` (19), `view_me` (20), `stats` (21). |

### local_shot.gd (Node, one per client)

| Call | Params | Does |
|---|---|---|
| `begin()` | — | A new shot of mine: effects that follow belong to it; returns the shot number `n` (`local_shot.gd:43-51`). |
| `end()` | — | Effects that aren't a shot (dry click, reload) from here on (`local_shot.gd:55-56`). |
| `sound(event, vol, pitch)` | audio event name, volume, pitch | A sound of mine, flat (gun at my shoulder), stoppable while it belongs to a shot; counts in `Audio.tally` for labs (`local_shot.gd:60-81`). |
| `track(nd, what, life)` | Node or null, label, seconds | A tracer / flash node of the current shot (it frees itself; a cut frees it early) (`local_shot.gd:85-89`). |
| `refuse(server_n, in_flight)` | server's shot count, in-flight seconds | The server refused a pull and has fired `server_n` shots for me in all: cut the newest shots it never fired; returns how many were cut (`local_shot.gd:100-101`). |
| `refuse_at(server_n, lim)` | server's shot count, cut-off clock (usec) | The same with the cut-off given as a clock (`local_shot.gd:105-135`). |
| `alive(shot)` | shot number (0 = all) | (labs) Effects of mine still playing (`local_shot.gd:153-159`). |
| Fields | — | `stats` (13), `log` (14), `n` (15, comparable with the server's count). |

### camera_rig.gd (the parts other code touches)

| Call / field | Params | Does |
|---|---|---|
| `rig.reset_for(mode)` | mode Node | A new mode's preferred starting view: clears overrides, reads `mode.cam_dist_max` / `cam_dist` / `cam_pitch` / `cam_yaw`, clears profile state (`camera_rig.gd:88-119`). Called by `game.gd:230`. |
| `rig.zoom_now(z)` | 0..1 | Aim down sights on the caller's own curve (the rig doesn't ease it a second time) (`camera_rig.gd:273-275`). Called by `paintball.gd:2508`, `deadline/game.gd:5990`. |
| `rig.to_world(stick)` | stick `Vector2` | Stick / WASD -> world direction on the ground, relative to the camera (`camera_rig.gd:306-308`). Called by `game.gd:639`. |
| `rig.aim()` | — | Where the camera looks (`-cam.global_basis.z`) (`camera_rig.gd:312-313`). Called by `game.gd:641,666`. |
| `rig.save_settings()` | — | Write `sens` / `pad_sens` / `invert_y` to `user://settings.cfg` (`camera_rig.gd:316-322`). Note: the Settings UI writes the file itself and sets the rig's properties live instead (`scripts/ui/settings.gd:314-321`); `save_settings` has no caller in the repo. |
| `rig.view(body_pos, yaw, pitch, arm)` | position, yaw rad, pitch deg, arm metres | **static.** [camera position, aim] for labs and bots, open ground (`camera_rig.gd:280-285`). |
| Fields read by modes | — | `yaw`, `pitch` (recoil writes these directly), `cam` (Camera3D), `shoulder`, `zoom`, `zoom_fov`, `extra_roll`, `extra_fov`, `watch_peer`, `override_xf`, `override_look`, `focus_offset`, `dist_max`, `pad_sens`, `invert_y`, `sens` (`camera_rig.gd:21-58`). |

### player.gd (the feel-facing parts)

| Call / field | Does |
|---|---|
| `p.prof()` | This mode's movement profile row (`player.gd:974-975`). |
| `p.feel(part)` | The platformer feel is on unless the mode (or this player's meta) lists the part in `feel_off` (`player.gd:895-901`). |
| `p.parkour` | Opt-in per mode (server sets it true: Floor Is Lava) (`player.gd:175`, `floor_is_lava/game.gd:4073,4218`). |
| `p.has_cam`, `p.cam_o` | Where this player's camera is (input "o"), when trusted (`player.gd:208-209,334-339`). |
| Consts `MANTLE_UP` … `CLIMB_REGRAB` | Aliases of `Climb.T` kept for `reach.gd` and the labs (`player.gd:103-114`). |

### mode.gd (what a mode declares)

| Field | Does |
|---|---|
| `move_profile` | "party" (default) / "shooter" / "platformer"; every peer reads it (`mode.gd:28-30`). |
| `cam_dist` / `cam_pitch` / `cam_yaw` | The mode's preferred starting view (`mode.gd:24-27`, read by `camera_rig.gd:113-115`). `cam_dist_max` is not in the base mode: a mode that wants it declares it itself (e.g. `deadline/game.gd:5936`, `line_tower_wars.gd:157`) and the rig reads it via `mode.get` (`camera_rig.gd:112`). |
| `feel_off` | List the platformer-feel parts this mode turns off: "jump", "upright", "shadow" (`mode.gd:48-51`). |

---

## 4. State

### Server (the body, `player.gd`)

| Variable | Where | Notes |
|---|---|---|
| `_crisp_own`, `_crisp_nv`, `_crisp_frame`, `_crisp_dv` | `player.gd:199-202` | Crisp ground control's memory: the part of the ground velocity that is my own walking, the velocity it set last tick, that tick's frame number, and the change it asked for (the knock check leaves it out, `player.gd:385`). |
| `parkour` | `player.gd:175` | Mantle / climb / step-up on (Floor Is Lava only). |
| `climbing`, `_mantle`, `_push_t`, `_regrab`, `_leap_from`, `_leap_from_t`, `_catch_t`, `_catch_dir`, `_lunge`, `_pk_mv`, `_pk_sprint`, `_air_cap`, `_air_t`, `_air_kind`, `_pk_rise` | `player.gd:1056-1112,1181-1200,1289-1367` | Parkour state: what I'm on, the running mantle, push timer, regrab / catch grace, the climb I leapt from, air kind (own jump / fall / launch). |
| `mods` (speed / boost / grip / turn / upright) | `player.gd:407,426,439` | Modes multiply the body's speed / turn / grip through this (e.g. Deadline's ADS `speed`, `ADRENAL SHOT` `boost`, `game.gd:1294-1297,1266-1276`). |
| `face_aim` | `player.gd:415` | Always face where the camera aims (a shooter profile or ADS). |
| `has_cam`, `cam_o` | `player.gd:208-209,334-339` | The camera origin from input "o", trusted within `CAM_ORIGIN_MAX` (18 m, `player.gd:39`). |

### Server (the modes' gun state)

Per-player dictionaries (`s` / `pl[pid]`), all server-side:

| Key | Paintball | Deadline | Notes |
|---|---|---|---|
| `cd` | `paintball.gd:680,860` | `game.gd:1597` (server), `game.gd:6363` (client) | Fire cooldown. |
| `mag`, `res` | `paintball.gd:861` | `game.gd:1599` | Magazine / reserve. |
| `fired` | `paintball.gd:862` | `game.gd:1601` | Shots the server has fired for this player in all (the client's count is matched against it). |
| `bloom`, `bt` | `paintball.gd:865-866` | `game.gd:1608-1609` | Sustained-fire spread; clock of the last shot. |
| `ads`, `ads_k` | `paintball.gd:685,689` | `game.gd:1291-1292` | Aiming bool and the 0..1 blend. |
| `rl`, `rl_in`, `rl_in_done` | `paintball.gd:744-758` | `game.gd:1424` | Staged reload: time left, when the ammo counts, whether it has. |
| `raise`, `run`, `sprint`, `nosprint` | `paintball.gd:699-705` | `game.gd:1306-1316` | The gun is down while sprinting; the first shot after a run waits for the class's `raise`. |
| `buf` | `paintball.gd:690` | `game.gd:1230` | The input buffer (action -> clock). |
| `_roll` / `_sroll` | `paintball.gd:112,868` | `game.gd:2249` | The shot being fired: `[pid, its number (s.fired)]` (+ next ray), seeds its spread (`WF.shot_rng`). |

### Client

| Variable | Where | Notes |
|---|---|---|
| Recoil: `shot_i`, `last_t`, `acc`, `base`, `_nudge`, `_nudge_t`, `_nudge_amp`, `kicks`, `last_kick` | `recoil.gd:9-17` | Burst pattern index, clock of the last shot, degrees kicked not yet recovered, where the burst began, the nudge being played out. |
| Hitmarker: `_pending`, `_gave_up`, `_mk`, `_arcs`, `_pulse`, `stats` | `hitmarker.gd:21-27` | Predictions waiting for the server, predictions given up on, the shown marker `[t0, kind, state]`, damage arcs, counters for labs. |
| LocalShot: `n`, `_shots`, `_players`, `_fx`, `_bank`, `_np`, `_cur`, `stats`, `log` | `local_shot.gd:13-21` | My shot count (comparable with the server's), recent shots, the audio pool, tracked effect nodes with their end clocks. |
| Predicted gun state `_g` | `paintball.gd:2547`, `game.gd:6267` | The client's own copy of the gun timers (cd, mag, ads, bloom, raise, rl, buf, fly, rels) so it fires when the server will. |
| Camera profile state: `_body_prev`, `_body_v`, `_lead`, `_drop`, `_sfov`, `_sh`, `_zm` | `camera_rig.gd:43-58` | The body's drawn velocity (smoothed), the lead / drop / speed-FOV eased toward the profile's numbers, the eased shoulder / zoom. |
| `yaw`, `pitch` | `camera_rig.gd:21-22` | The view angles. Recoil moves these directly (`recoil.gd:33-34`), so the server's camera-ray shots follow the kick. |

Server vs client, in one line: **the server owns the body, the hits, the damage and the ammo; the
client owns the camera angles, the predicted gun timers, the recoil, the markers and the own-shot
effects.** Nothing in `scripts/feel/` is sent over the network except the shot-seed inputs (peer id,
shot number, ray number) and the confirm / refuse messages (§6).

---

## 5. Flow

### Movement (every mode)

1. The client reads input every frame: stick `r` (raw), `m` (world direction via `rig.to_world`),
   aim `a` (`rig.aim()`), buttons `b`, camera position `o` (`game.gd:637-670`).
2. It is sent to the server (`_s_input_ex`, unreliable_ordered, `game.gd:686,697-705`); the server
   stores it in `game.inputs[pid]` (`game.gd:701-705`).
3. The server's physics tick (`player.gd`) reads the profile row `pf = prof()` (`player.gd:404,974`):
   - **Turning**: "move" profiles face the movement direction, "aim" profiles always face
     `aim_flat`; yaw is driven toward `facing` at `turn_gain` rad per radian of error, capped at
     `turn_max` (`player.gd:415-425`).
   - **Speed**: `walk * sprint (if held) * carry * mods`, then `strafe` / `back` multipliers blended
     by the angle to the aim (`player.gd:426-432`).
   - **Ground control**: crisp profiles (`t_full > 0`) use `_crisp_push` (exact start / stop times,
     instant turns, outside drift dies at `accel` per second); party uses the old spring
     `(want - v) * accel * mass` (`player.gd:442,467,989-1020`).
   - **Parkour** (if on): `_parkour_step` may mantle / climb / step up instead (`player.gd:461,1056`).
   - **Air**: own jumps and falls keep momentum and steer at `air_steer` (`_pk_air`,
     `player.gd:472-489,962-970`); launches fly on plain physics (`_air_kind`, `player.gd:97-100`).
   - **Vertical**: platformer gravity (heavier up, hang at apex, heavier down, fall cap, jump cut on
     release) as a force on top of the engine's (`_pk_vertical`, `player.gd:1026-1048`).
4. The client's camera (`camera_rig.gd:_process`, 139-223) follows the body's **drawn** position
   (`Interp.drawn_pos`, not the physics position, `camera_rig.gd:62-63,160`): the pivot eases toward
   the focus at the profile's `follow` rate (`camera_rig.gd:185`), plus the profile's lead / drop /
   speed-FOV (`_profile_follow`, `camera_rig.gd:228-241`), the FOV is
   `(profile fov + extra_fov + speed fov) * zoom multiplier` (`camera_rig.gd:218`), and a
   `SpringArm3D` keeps it out of walls (`camera_rig.gd:65-71,221`).
5. The client's own body is drawn from 30 Hz snapshots — movement is **not** predicted
   (`docs/designs/game_feel_guide.md:25`; `profile_lab.gd:460`).

### Climbing / mantling (parkour modes)

1. `_parkour_step` runs each tick (`player.gd:461,1056`).
2. **Grab a climb volume**: a sphere query on `CLIMB_LAYER` (layer 24) around the chest finds a
   ladder / rope / hold; pushing into it grabs (`_climb_find`, `player.gd:1082-1089,1257-1274`).
3. **On a climb**: push toward = up at `climb_speed` (sprint: `climb_sprint`), away = down,
   sideways along a ladder at `climb_side`; jump = a climb jump (lunge up / side leap / wall leap,
   `player.gd:1303-1335`); at the top, `_top_out` finds a place to stand and mantles onto it
   (`player.gd:1347-1353,1372-1387`).
4. **Ledge catch**: on the ground, anything up to `step_knee` is walked up at once, waist-high
   (to `step_max`) at once when running at it (`step_run_v`) or after pushing `step_push_t`
   (`player.gd:1097-1111`). In the air the catch is wider (`catch_*`: further out, a little higher,
   down to the chest) and only if not falling faster than `catch_fall_max` (`player.gd:1090-1096,1117`).
5. **The mantle**: duration scales with the rise (`mantle_t_waist` 0.2 s .. `mantle_t_head` 0.4 s);
   up the face, then over the lip, out at the speed you came in (at least `mantle_fwd_min`, at most
   `mantle_exit_max`); a narrow perch (no floor `mantle_edge_look` ahead) slows you to
   `mantle_edge_v`; never longer than `mantle_max_t` (`_start_mantle` / `_mantle_tick`,
   `player.gd:1181-1253`).

### Shooting (the two shooter modes)

Server (authoritative):

1. A press is buffered (`WF.buf_press`, `paintball.gd:691-694`, `game.gd:1231-1233`).
2. The fire tick checks cooldown / raise / reload / knocked / magazine, then fires
   (`paintball.gd:761-768`, `game.gd:1444-1465`).
3. `_fire` (`paintball.gd:858-891`) / the Deadline fire path: bump `cd`, `mag`, `fired`, add bloom,
   set `_roll` / `_sroll` (the shot's seed), roll the spread (`Guns.spread` / `WF.dl_spread`),
   resolve the shot with lag compensation (`shoot`, `paintball.gd:913-1017`; `_cam_shot`,
   `game.gd:2253-2299`), apply damage, and send the shooter a hit marker (`_hit_mark` / `_c_mark`).
4. The server's echo of the shot (sound, tracer) must not reach the shooter twice (they predicted
   it). Deadline skips the predicting peer for the echo: `_fx_skip` (`game.gd:1487-1504`) with
   `_echo_skip` set per shot (`game.gd:1472,1606`). Paintball sends its tracer batch to everyone
   (`_send_all`, `paintball.gd:1101`) and the shooter's own ball comes back invisible — it only
   splats where the paint really landed, and the fire sound plays for everyone but the shooter
   (`paintball.gd:2138-2153`).

Client (prediction, on the physics frame of the press):

1. `local_input_bits` runs the prediction the frame the input is read (`game.gd:660-661`;
   `paintball.gd:2581-2583`, `game.gd:5672`).
2. `_pb_local` / `_gun_local` run the server's gun timers locally (cooldown, magazine, staged reload,
   class raise / swap, ads blend, input buffer) so the client fires when the server will
   (`paintball.gd:2594-2692`, `game.gd:6321-6451`).
3. `_pb_shoot` / `_gf_shoot` (`paintball.gd:2707-2775`, `game.gd:6473-6529`): `LocalShot.begin()`
   numbers the shot; the spread is rolled from `WF.shot_rng(my_id, n, k)` — the **same seed the
   server uses** (`paintball.gd:2728`, `game.gd:6508`); the tracer / flash / sound are played and
   tracked; if my own ray hits an enemy, `Hitmarker.predict(window_for(rtt))`; `Recoil.shot` kicks
   the camera; bloom is added.
4. Reconciliation: the server tells the client how many shots it really fired
   (`_tell_count` / `_refuse`, `paintball.gd:1107-1116`, `game.gd:1509-1532`) via `_c_refuse`; the
   client cuts the shots it drew that never happened (`LocalShot.refuse` / `refuse_at`) and cancels
   pending markers (`paintball.gd:2791-2816`, `game.gd:6659-6683`). A shot the server fired that the
   client didn't predict shows late via `_c_fired` (`game.gd:6688-6698`). Deadline also reconciles
   magazine / reserve against the state packet (`_gf_reconcile`, `game.gd:6559-6590`).
5. Every frame the client eases the recoil back (`Recoil.tick`), shows the crosshair spread ticks
   (`Hitmarker.spread_px`, projected from the real spread, `game.gd:6733-6736`), and applies
   controller aim slowdown (`game.gd:6739`).

### Getting hit

1. The server sends the victim `_c_hurt` (from-position, damage) (`paintball.gd:1039,1123-1124`,
   `game.gd:3766-3770`).
2. The client shows a damage arc (`Hitmarker.hurt`) and nudges the view away from the hit
   (`Recoil.nudge`) (`paintball.gd:2092-2103`, `game.gd:6702-6710`).

---

## 6. Networking

Every `@rpc` the feel system uses. "Direction" is who sends to whom.

### Paintball (`scripts/modes/paintball.gd`)

| RPC | Direction | Reliability | Payload | Purpose |
|---|---|---|---|---|
| `_c_hm(dmg, flags, at)` | server -> shooter only | reliable | `dmg: int`, `flags: int` (bit 1 head, bit 2 kill), `at: Vector3` | The server's word on my hit: confirms the predicted marker or shows one; the damage number floats up from where it landed (`paintball.gd:2079-2087`, sent by `_hit_mark`, `paintball.gd:1119-1120`). |
| `_c_hurt(from, dmg)` | server -> victim | reliable | `from: Vector3`, `dmg: int` | Hit: splat, damage arc, view nudge (`paintball.gd:2092-2103`). |
| `_c_refuse(why, mag, fired, res)` | server -> shooter | reliable | `why: int` (0 trigger up, 1 knocked, 2 reloading, 4 empty), `mag: int`, `fired: int` (server's shot count), `res: int` (-1 = ignore) | Cuts the shots I drew that the server never fired (`paintball.gd:2791-2816`, sent by `_tell_count`, `paintball.gd:1107-1116`). |
| `_c_tr(b)` | server -> all | unreliable | `PackedByteArray`: 25 bytes per tracer (from / to halves, normal s8, flags u8, shooter u32, hit u32; +6 for the local hit point) | Tracers / balls. My own ball comes back invisible and only splats where the paint really landed; a shot I never drew shows its ball late, no sound (`paintball.gd:2112-2153`). |
| `_lab_heard(d)` | client -> server | reliable | `Dictionary` | (lab only) the `--join` client's sound tally (`paintball.gd:2047-2050`). |

### Deadline (`games/deadline/game.gd`)

| RPC | Direction | Reliability | Payload | Purpose |
|---|---|---|---|---|
| `_c_mark(k)` | server -> shooter only | unreliable | `k: int` (1 hit, 2 kill, 3 headshot kill, 4 headshot) | Confirms the predicted marker or shows one (`game.gd:4254-4259`, sent at `game.gd:4240-4242`). |
| `_c_refuse(why, mag, fired)` | server -> shooter | reliable | `why: int` (0 trigger up, 1 knocked / carrying, 2 reloading, 3 melee, 4 empty), `mag: int`, `fired: int` | Cuts predicted shots the server never fired (`game.gd:6659-6683`, sent by `_tell_count` / `_refuse`, `game.gd:1509-1532`). |
| `_c_fired(n, to, vis)` | server -> shooter | unreliable | `n: int` (the shot's count), `to: Vector3`, `vis: int` | A shot of mine the server fired that I didn't predict: its tracer shows now, late, no sound (`game.gd:6688-6698`, sent at `game.gd:1498-1504`). |
| `_c_hurt(from)` | server -> victim | reliable | `from: Vector3` | Damage arc + view nudge (`game.gd:6702-6710`, sent at `game.gd:3766-3770`). |
| `_c_shot(from, to, vis)` | server -> all except the shooter | unreliable | `from: Vector3`, `to: Vector3`, `vis: int` | The gunshot echo (tracer + flash) for everyone who didn't predict it (`game.gd:4822-4829`, routed by `_fx_skip`, `game.gd:1487-1504`). |

### The input that carries all of this (`scripts/game.gd`)

| RPC | Direction | Reliability | Payload |
|---|---|---|---|
| `_s_input_ex(m, r, aim, b, o, pc, d)` | client -> server | unreliable_ordered | stick (world), stick (raw), aim, buttons, camera origin, press counters (`game.gd:697-705`). |

### Lab-only RPCs (`scripts/feel/profile_lab.gd`)

| RPC | Direction | Reliability | Payload |
|---|---|---|---|
| `_c_go(_at)` | server -> lab client | reliable | start position (`profile_lab.gd:445-447`). |
| `_s_report(d)` | lab client -> server | reliable | `{profile, steady, t90_ms, anim_speed, fov_walk, fov_sprint, cam_follow}` (`profile_lab.gd:450-466,523-524`). |

Note the asymmetry: paintball's `_c_hm` is **reliable**, Deadline's `_c_mark` is **unreliable**
(a lost confirmation just means the marker stays thin until its window ends,
`hitmarker.gd:135-144`). The refuse messages are reliable on both (a cut must not be lost).

---

## 7. Data formats

### Tables (pure data, carry over unchanged)

- **`Profiles.MOVE`** (`profiles.gd:27-34`): `{row: {walk: float, sprint: float (x), accel: float,
  t_full: float, t_stop: float, strafe: float, back: float, turn: "move"|"aim", turn_gain: float,
  turn_max: float, air_steer: float, ads: float}}`. Three rows: party / shooter / platformer.
- **`Profiles.CAM`** (`profiles.gd:48-55`): `{row: {fov: float, follow: float (1/s), speed_fov:
  float, lead: float, fall_drop: float, dist: float, pitch: float, shoulder: Vector2,
  shoulder_ads: Vector2}}`.
- **`Climb.T`** (`climb.gd:9-52`): one flat dictionary; numbers are metres / seconds / m/s, some
  entries are arrays (`mantle_reach`, `catch_reach`, `topout_reach`: distances in front of the
  centre) and two are `Vector2` (`leap`, `leap_side`: out / up m/s). Heights are "over centre" (a
  standing body's centre is 0.85 m over its feet, `climb.gd:7`).
- **Weapon rows** (`weapon_feel.gd:59-89`): `{class: "light"|"medium"|"heavy", pattern: [[up_deg,
  right_deg], ...], bloom?: float, stages?: {out: float, in: float}}`. Recoil is degrees of camera
  kick per shot; Deadline spread is radians, paintball spread degrees (`weapon_feel.gd:8-9`).
- **`WF.CLASSES`** (`weapon_feel.gd:41-45`): `{class: {raise, swap, ads_in, ads_out}}` in seconds.
- **`WF.STAGES`** (`weapon_feel.gd:50`): `{out: 0.3, in: 0.65}` — fractions of the reload time.
- **`WF.DL_SPREAD`** (`weapon_feel.gd:56`): `{hip, move, air, bloom, bloom_max, ads}` radians.

### Dictionaries over the network

- Input dict (`game.gd:672,701-704`): `{"m": Vector2, "r": Vector2, "a": Vector3, "b": int,
  "pc": int, "gd": int, "td": int, "o"?: Vector3}`.
- `_c_hm` flags: bit 1 head, bit 2 kill (`paintball.gd:1120`).
- `_c_refuse` / `_c_mark` / `_c_fired` payloads: see §6.
- `_c_tr` byte layout: 25 bytes per tracer + optional 6 (`paintball.gd:2122-2135`).
- `_s_report` (lab): `{profile: String, steady: float, t90_ms: float, anim_speed: float,
  fov_walk: float, fov_sprint: float, cam_follow: float}` (`profile_lab.gd:523-524`).
- `WF.dev_match` result (lab): `{matched, wide, bad, client, server, worst}` (`weapon_feel.gd:180`).

### Counters / stats (labs read them)

- `Hitmarker.stats`: `{pred, confirmed, cancelled, server, hurt, upgraded, late}` (`hitmarker.gd:21`).
- `LocalShot.stats`: `{shots, cut, cut_shots, sounds, nodes}` (`local_shot.gd:13`).
- Mode lab counters: `gf_echo`, `gf_late`, `gf_refused`, `gf_press`, `gf_delays`, `gf_dev`
  (`paintball.gd:2551-2556`, `game.gd:6271-6276`), `refusals` (`paintball.gd:1106`, `game.gd:1474`),
  `dev_log` / `blast_log` (`game.gd:2248-2250`, `paintball.gd:113`).

### Saved files

- `user://settings.cfg` (`camera_rig.gd:13`): `[controls] mouse_sens` (deg / pixel), `pad_sens`
  (deg / s at full stick), `invert_y` (bool). Read at `_ready` (`camera_rig.gd:80-84`); the Settings
  UI writes it and sets the running rig's properties live (`scripts/ui/settings.gd:308-321`).
- Lab logs: `user://lab_profile_net<tag>.log`, `user://lab_dlgunfeel<tag>.log`,
  `user://lab_pbgunfeel<tag>.log` (`profile_lab.gd:377`, `gunfeel_lab.gd:44`, `pb_feel_lab.gd:55`).

### The shot seed (the one number that must match across the network)

`WF.shot_rng(pid, n, k)` seeds a `RandomNumberGenerator` with
`(pid * 73856093) ^ (n * 19349663) ^ ((k + 1) * 83492791)` (`weapon_feel.gd:154-157`), where `n` is
the server's `s.fired` and the client's `LocalShot.n` (kept in step by the trigger-up / refusal
messages) and `k` is the ray within the shot (a burst round, a pellet). Server: `paintball.gd:868,942`,
`game.gd:2258`. Client: `paintball.gd:2728`, `game.gd:6508`.

---

## 8. Labs that test it

| Lab | File | What it checks |
|---|---|---|
| `profile_lobby`, `profile_deadline`, `profile_paintball`, `profile_floor_is_lava` | `scripts/feel/profile_lab.gd:3` | In the real mode on a private platform: steady walk / sprint speed, time to 95 % of walk, time to stop, reversal time, strafe / backpedal speed, which way the body faces while strafing, outside pushes. Party must match master's measured numbers (`PARTY_BASE`, `profile_lab.gd:31`) to the tick; crisp rows must hit their `t_full` / `t_stop` and be crisper than party (`profile_lab.gd:155-190`). The lobby measures every row (`profile_lab.gd:123`). |
| `profile_net_deadline` (+ `profile_net_client`) | `profile_lab.gd:9-14,362-524` | A real headless `--join` client with `--fake-lag=60,10,0` holds W through Input: the client and server agree on the profile, the client sees its body reach the shooter walk speed, how long that took on screen (lag + snapshot interpolation, no prediction yet), and its camera runs the shooter camera row (sprint widens the view by `speed_fov`) (`profile_lab.gd:456-464`). |
| `feel_lobby`, `feel_deadline`, `feel_tltw` (any mode: `feel_<id>`) | `scripts/feel_lab.gd:2` | Platformer feel: held jump ~1.45 m and under 1 s in the air, tap = short hop, sprint jump keeps its speed, bot one-tick jump is still full, launches fly on plain gravity, trampoline bounces never knock, drops never knock, slaps / hard hits knock and the body falls over then stands straight, held / drunk unlock the upright lock, net flags carry shadow + pose bits (`feel_lab.gd:6-20`). |
| `deadline_gunfeel` | `games/deadline/gunfeel_lab.gd:2-24` | A real lagged client aims and clicks like a person: fire (effect on the press frame, <= 1 physics frame, one local shot = one server shot, no echo, predicted marker confirmed), miss, head (confirmed as headshot), refuse (server empties the gun just before the press: the client cuts it), known (empty and known: dry click only), hold (1.2 s of trigger: client's shots = server's), reload (local sound, no echo), hurt (one damage arc), spread (every round's deviation identical client vs server), wrong (a phantom hit's marker cancelled within rtt + margin), down (last stand predicts the loaner P9). Also prints the TTK table from the live numbers (`gunfeel_lab.gd:24`). |
| `paintball_gunfeel` | `scripts/modes/paintball/pb_feel_lab.gd:2-21` | The same steps for paintball (fire / miss / head / refuse / known / hold / reload / hurt / spread / wrong) plus the TTK table from `guns.gd`. |
| `lava_pk_feel`, `lava_pk_net` | `games/floor_is_lava/pk_lab.gd:2-10` | Climb feel: mantle times (waist-high vault, head-high pull-up), speed in / out of a mantle, step-up delay, the catch window (reach and time), climb speeds in both gears, the three climb jumps, landing control; `lava_pk_net` runs a real lagged client through a vault / rope / climb / pull-up and checks it never snapped. |
| `cam_block` | `scripts/cam_lab.gd:2-6` | The orbit camera stays out of scenery that has no collider (`Build.cam_clear`, used by `camera_rig.gd:221`). |
| Hitmarker screenshots | `scripts/feel/hitmarker.gd:152-182` | `--feel-demo=hit|head|kill|headkill|pred|hurt` keeps that symbol up for a muted `--screenshot` run. |

Run with `./lab.sh <name>`; the dispatch is in `lab.sh:71-73` (profile / feel) and the lab list
(`lab.sh:91` includes `paintball_gunfeel`, `feel_lobby`, `feel_deadline`, `feel_tltw`).

---

## 9. Port risks (Godot-specific behaviour)

1. **`RandomNumberGenerator` seeding** (`weapon_feel.gd:154-157`). The whole client / server spread
   agreement rests on Godot's RNG producing the same stream from the same integer seed. Unity's
   `System.Random` is a different algorithm. The port must ship its own deterministic PRNG (or a
   fixed seed mapping) and use it on **both** sides, or every predicted tracer deviates from the
   server's real shot.
2. **Physics frame counting** (`player.gd:994` `Engine.get_physics_frames()`, `paintball.gd:2630`,
   `game.gd:6362`). Crisp control's "own vs drift" split and the press-to-effect lab timing both key
   off the global physics frame number. Unity has no equivalent; the port needs its own monotonic
   tick counter shared by the movement code and the prediction code.
3. **Fixed 60 Hz assumption.** `dt = 1.0 / Engine.physics_ticks_per_second`
   (`paintball.gd:2604`, `game.gd:6330`), `window_for` adds `1.0 / Engine.physics_ticks_per_second`
   (`hitmarker.gd:61`), and the labs assume `DT = 1.0/60` (`profile_lab.gd:28`). A Unity port on a
   variable or different-rate physics step must re-derive all of these.
4. **Wall-clock clocks everywhere.** `Time.get_ticks_msec()` / `get_ticks_usec()` drive the recoil
   pattern reset (`recoil.gd:23`), the hitmarker windows (`hitmarker.gd:49-50`), the local-shot
   cut-off (`local_shot.gd:37,101`) and the refusal cut-offs (`paintball.gd:2800`, `game.gd:6669`).
   These are monotonic-ish but not tied to the physics clock; Unity needs a consistent
   `Time.unscaledTimeAsDouble` / stopwatch choice and the same "0.3 x rtt" fudge factors re-tuned.
5. **ENet round-trip statistic** (`paintball.gd:2586-2591`, `game.gd:6313-6318`). The prediction
   window and the refusal cut-off read `ENetPacketPeer.PEER_ROUND_TRIP_TIME`. Unity Netcode / Mirror
   expose RTT differently (or not at all); the port must supply an rtt estimate or the windows are
   wrong.
6. **RPC reliability semantics.** The `@rpc("authority", "call_remote", "reliable"|"unreliable")`
   annotations (`paintball.gd:2079,2092,2791`, `game.gd:4254,6659,6688,6702,4822`) map to Unity
   Netcode's `[ClientRpc]` / `[ServerRpc]` with different reliability options. The reliable /
   unreliable split here is deliberate (§6 note) and must be preserved.
7. **`RigidBody3D` force-based movement** (`player.gd:467,492` `apply_central_force`,
   `player.gd:1048,1252,1365`). The body is a physics rigid body driven by forces, with axis locks
   (`player.gd:955-956`) and a friction override (`_set_slick`, `player.gd:1132-1140`). Unity's
   default physics will not reproduce these numbers (`unity_port_plan.md:44` says to re-tune); a
   `CharacterController` or a different rigidbody setup changes every feel constant.
8. **`SpringArm3D` + ray queries for the camera** (`camera_rig.gd:65-71`,
   `PhysicsRayQueryParameters3D` at `camera_rig.gd:209-215`, `player.gd:1146-1177`). The camera's
   wall avoidance, the shoulder-offset wall check and the ledge / fit queries all use Godot's direct
   space state. Unity needs `Physics.Raycast` / `OverlapCapsule` equivalents with the same collision
   layers (climb volumes are layer 24, `player.gd:110`).
9. **Physics interpolation for the drawn body** (`camera_rig.gd:62-64`, `Interp.drawn_pos`). The
   camera follows where bodies are *drawn*, not their physics position, to avoid double-motion on
   120 Hz screens. Unity's interpolation model differs; the camera must follow the rendered
   transform, not the rigidbody.
10. **Input actions and `Input.get_vector`** (`camera_rig.gd:149`, `recoil.gd:81`,
    `paintball.gd:2641`, `game.gd:638`). The rig and the aim slowdown read Godot's action-mapped
    vectors. Unity's Input System / New Input differs; the action names (`look_left`, `move_up`,
    `sprint`, ...) and the `Input.mouse_mode == CAPTURED` + `relative` mouse handling
    (`camera_rig.gd:123-129`, including the 0.25 s "ignore the first fake jump" guard at
    `camera_rig.gd:124-126`) must be re-implemented.
11. **`ConfigFile` settings** (`camera_rig.gd:13,80-84,316-322`; `settings.gd:308-321`). The
    `user://settings.cfg` format and the "write the file, set the live property" pattern need a
    Unity equivalent (PlayerPrefs or a JSON file).
12. **`CanvasLayer` + `Control._draw` for the hitmarker** (`hitmarker.gd:32-41,188-248`). The
    markers, arcs and spread ticks are hand-drawn with `draw_line` / `draw_arc` /
    `draw_colored_polygon` under a `CanvasLayer` at a fixed layer number. Unity needs a UI canvas
    (or a custom mesh / IMGUI) reproducing the same geometry; the layer ordering (2 for paintball, 3
    for Deadline) must map to Unity's sorting layers.
13. **`Callable` callback** (`hitmarker.gd:11,147-149`). The marker sounds are a `Callable` the mode
    supplies; Unity maps this to a C# event / `Action<int>`.
14. **Headless detection** (`hitmarker.gd:29`, `local_shot.gd:22`, `paintball.gd:2778`).
    `DisplayServer.get_name() == "headless"` gates drawing and audio. Unity has no headless server
    build in the same sense; the port needs an explicit "no renderer / no audio" flag.
15. **Command-line user args** (`hitmarker.gd:160` `--feel-demo=`, `camera_rig.gd:117` `--pitch=`,
    `audio.gd:71` `--lab`). Labs and screenshot runs parse `OS.get_cmdline_user_args()`; Unity uses
    `Environment.GetCommandLineArgs()` and the lab harness must be rebuilt.
16. **`Vector2` / `Vector3` math types in data** (`climb.gd:46-47` `leap` / `leap_side` are
    `Vector2`; `profiles.gd:50-54` `shoulder` is `Vector2`). Trivial to port, but the tables are
    "pure data" only in the sense that they use engine vector types — a C# port should use structs
    or tuples and keep the same numbers.
17. **`preload()` constants** (`recoil.gd:7`, `paintball.gd:36-39`, `game.gd:55,64-67`). The feel
    scripts are wired together with `preload`; Unity uses direct references / assemblies.
18. **`snapf` / `snappedf` rounding in the labs** (`profile_lab.gd:151-152,330`,
    `weapon_feel.gd:191`). The pass criteria are written against Godot's snap-to-step; the port's
    test harness must reproduce the rounding or the tolerances drift.
19. **Movement is not predicted.** The biggest port gap is not in `scripts/feel/` at all: the
    client's own body only moves when a 30 Hz snapshot says so (`game_feel_guide.md:25`), and the
    guide's "tier 2" (client-side movement prediction, `game_feel_guide.md:38`) is not built. A
    Unity port that adds prediction changes the whole feel contract; the profile numbers and the
    labs (`profile_net_*`) are the acceptance tests for it.
20. **The wobble is deliberate.** The party profile must keep the pre-profile body's measured
    numbers exactly (`profile_lab.gd:29-33,164-170`: "the wobble is the joke",
    `profiles.gd:9-11`). A Unity physics re-tune that "improves" party movement will fail
    `profile_lobby`.