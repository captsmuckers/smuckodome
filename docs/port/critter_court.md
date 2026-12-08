> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Critter Court — Unity Port Notes

> Mode ID: `critter_court` | Type: Teams, best-of-3 | Players: 2–16 | Author: Claude
> All citations are `file:line` into this repo. game.gd = `games/critter_court/game.gd` unless stated.

## Summary

Rocket dodgeball. Two teams — RED (`x < 0`) and BLUE (`x > 0`) — on a backyard sport court split by a low net
at `x = 0` that players can't cross but rockets fly over (game.gd:2, 5–6). Everyone carries a mode-owned foam
rocket launcher: `{slap}` fires where you look (4 rockets, one comes back every 2 s by itself), `{use}` dives,
`{grab}` catches (game.gd:7, 62).

- A **direct hit** or the **1 m inner blast** of an *enemy* rocket turns you into a random animal; the outer
  splash (1–3 m) only shoves and knocks you down. Your own rocket never turns you — its splash is a **rocket
  jump** (game.gd:8–9, 115–118).
- A **catch** (`{grab}` pressed within 0.3 s before impact, rocket coming from within 60° of where you face)
  turns the *shooter* instead (game.gd:9–10, 121–122). Holding a teammate up makes them take the hit instead
  of you — a **human shield** (game.gd:11, 1194–1199).
- **Golden rockets** lying near the net give a 1.6x splash for one shot (game.gd:119–120, 662–667, 1177).
- Turned players go to **THE PEN**, a raised shrinking show ring beside the court surrounded by a mud moat
  (game.gd:12–13, 27–29, 130). In the Pen, animals fight with per-animal abilities. **Ring out an enemy animal**
  (shove it into the mud) and you come back human, launched from a tube onto your own half — **once a round**
  (the "ticket"); after that you wear the cone of shame, and a hit with the cone on keeps you an animal for the
  rest of the round ("DENIED") (game.gd:13–14, 1248, 1758–1781).
- **Round win:** a team with nobody human left on the court loses the round (game.gd:14, 800–818). At the 75 s
  buzzer the team with more humans wins; tied, the team that turned more enemies wins; still tied, **NEXT HIT
  WINS** overtime for 20 s, then a draw (game.gd:14, 133–134, 768–778, 821–827).
- **Match win:** best of 3 rounds (a `rounds` pre-match setting can change it), first team to a majority of
  round wins (`wins_needed = round_count/2 + 1`, round_mode.gd:404–405); a tied series plays one sudden-death
  round (round_mode.gd:41–44, 513–537).
- One **half-time event** per round from 40 s in: SPRINKLERS (sweeping water jet), ROCKET RAIN (12 splash-only
  rockets) or STAMPEDE (4 cow props) (game.gd:32, 4003–4010, 4034–4083).

Nobody is ever eliminated from the match: animals keep fighting in the Pen and can "deny" enemy comebacks
(game.gd:1774–1779).

---

## Files

| File | Lines | Role |
|---|---|---|
| `games/critter_court/game.gd` | 4422 | Everything: META + card, level build, rounds, launcher/rockets, animal rules, Pen, Pete, events, bots, client visuals, all labs |
| `games/critter_court/animals.gd` | 323 | The 8 animals + Pete as data: stats table, primitive part lists, look builder, per-frame animation (animals.gd:1–7) |
| `games/critter_court/cc_ui.gd` | 118 | Client-only widgets: ammo pips + refill bar, dry flash, cone icon, "YOU'RE A \<ANIMAL\>" banner (cc_ui.gd:1–8) |
| `games/critter_court/procgen.gd` | 412 | Mirrored procedural cover: generator, placement rules, walk-grid validator, classic-set baseline (procgen.gd:1–22) |
| `games/critter_court/level.png` (+ `.import`) | — | Vote-menu screenshot (static; not read by code) |

**Inheritance:** `game.gd:1` extends `res://scripts/modes/round_mode.gd` (the best-of-3 round machine), which
extends `res://scripts/modes/mode.gd` (round_mode.gd:1). The mode is discovered automatically: the registry
scans `games/<id>/game.gd` for a `const META` (scripts/registry.gd:4–6, 20–36). META is at game.gd:52–79:
id `critter_court`, type "Teams", players [2, 16], settings rows `level` / `rounds` / `bots` (game.gd:72–76),
`shot_cam "-22,15,14,0,0,-6"` (game.gd:77), and the lab list (game.gd:78).

**Design docs:** `docs/designs/animal_dodgeball.md` (the original design; "where this doc and the code
disagree, the code wins", animal_dodgeball.md:5) and `docs/designs/procgen.md` (procgen.gd:2).

---

## State

### Server-side variables that matter (game.gd)

Core (game.gd:192–227):

| Var | Line | Purpose |
|---|---|---|
| `size_i` | 193 | Court size index 0–2 (chosen from head count, `_size_for` game.gd:283–286) |
| `ps` | 194 | pid → per-player state dict (keys below) |
| `rockets` | 195 | In-flight rockets: `{id, pos, vel, team, by, t, gold, rid}` — **not entities** |
| `_rid` | 196 | Rocket/web id counter |
| `golds` | 197 | `[Vector3 pos, team]` golden rockets lying on the court |
| `covers` | 198 | Cover prop entities (spawned/despawned per round) |
| `level_seed` | 199 | Match cover seed; 0 = classic set; -1 on a client until `_c_seed` |
| `cover_items` / `cover_tries` | 200–201 | This round's cover set / per-round generator attempts |
| `_clock` | 202 | Match clock (seconds; used for credit windows) |
| `_round_t` | 203 | Round clock |
| `_raw` / `_rprev` / `_press` | 204–206 | Each player's real input, last-tick buttons, buttons pressed this tick |
| `_sync_t` / `_dirty` | 207–208 | 10 Hz state sync timer / force-sync flag |
| `feed` | 209 | `[text, time]` event feed — written (`_feed` game.gd:2127–2130) but never displayed: `round_lines()` returns `[]` (game.gd:2138–2139, "No text lines", game.gd:25) |
| `turned` | 210 | Animals made by each team this round (buzzer tiebreak, overtime) |
| `my_bots` / `_bt` | 211–212 | Filler bot pids / bot drive timer |
| `zookeeper`, `butterfingers`, `shield_holder`, `shield_taken`, `friendly_fire`, `catches`, `rocket_jumps` | 216–222 | Whole-match award stats |
| `shots`, `round_lengths`, `catches_total`, `comebacks_total`, `repeat_rolls` | 223–227 | Match stats / lab checks |

Pen state (game.gd:1833–1847): `clouds` (skunk stink clouds), `webs` (spider web shots), `slime` (snail
trail), `pete` / `pete_st` (Pete the Possum prop + its state), `_alone_t`, `_last_out` (clock of last mud
fall), `_pen_t` (ring-shrink clock), `apex`, `denied`, `self_falls`, `came_back`, `pen_outs`, `petes`.
Dung ball: `balls` (eid → beetle pid) and `_ball_hit` (game.gd:1971–1972).

Overtime (game.gd:762–765): `comeback_kid`, `cc_ot` (NEXT HIT WINS running), `_ot_turned`, `ot_rounds`.

Half-time event (game.gd:4012–4021, 4145–4147): `event`, `_event_t`, `_event_done`, `_rain_left`, `_rain_cd`,
`cows`, `_cow_hit`, `events_seen`, `soaked`, `trampled`.

Client-side mirrors (game.gd:229–256): `_cl` (pid → unpacked state array), `_cl_golds`, `_cl_pen_r`,
`_cl_warn`, `_cl_pete`, `_cl_ot`, `ui` (cc_ui instance), `_arrow`, `_edge`, `_fly` (client rocket flights),
`_looks` (animal looks), `_launchers`, `_size_nodes` / `_size_bars` (per court size), `_platform` /
`_plat_mesh` / `_plat_shape` (the shrinking Pen cylinder), `_reticle`, `_rail`, etc.

### Per-player state (`_fresh_state`, game.gd:588–595)

One dict per player, server-only. Key fields:

- **Form:** `form` (0 human / 1 animal), `kind` (animal index, -1 none), `last_kind` (roulette anti-repeat),
  `cone` (cone of shame), `ticket` (comeback available), `in_pen`, `beat` (transformation beat timer).
- **Launcher:** `tube` (0/1 loaded), `spare` (0–3 carried), `gold` (golden rockets held), `reload` (post-shot
  timer), `refill` (progress to next self-refill), `refill_q` (16-step quantized refill for the widget).
- **Defense:** `prot` (protection timer), `grab_t` (last `{grab}` press clock — catch window), `dive_cd`,
  `dive_t`.
- **Pen:** `mud_t`, `out_t` (time past the ring edge), `launch_t` (in the tube), `land_t`, `flying`,
  `last_shove` / `last_shove_t` (ring-out credit), `denied_t`, `root_t` (webbed), `yank_by`, `dizzy_t`,
  `slime_t`, `shell` / `shell_t` (snail), `charge_t` / `charge_dir` / `charge_v` / `charge_k` / `wind` (goat),
  `dash_t` / `dash_dir` (bee), `flaps` / `hover` (chicken/bee), `cling` (spider), `flop` (pig), `peck_n` /
  `peck_t` (chicken), `atk_cd` (attack cooldown), `ball` / `ball_t` (beetle's dung ball entity).

---

## Flow

### `_init` (game.gd:259–266)

`round_time = 75` (ROUND_TIME game.gd:133), `cam_dist = 8.5`, `feel_off = ["upright"]` (the mode owns the
axis lock — animals stay on their feet even knocked down; player.gd's upright torque is disabled,
player.gd:402–407, 895–901), `cam_pitch = -24`, `kill_y = -8`, `spawn_center = (-6, 1, 0)`.

### `build_static` (game.gd:291–326, every peer, deterministic)

Grass box + `Build.surround` (292–293); team-tinted court halves and white lines for the largest size (299–308);
net posts, see-through mesh and a `Build.barrier` player-only wall (310–314); "CRITTER COURT" ground paint
(315); hedges for all 3 court sizes, only the active one visible/solid (`_build_hedges` 366–386,
`_apply_size` 465–472 toggles visibility and barrier `collision_layer` 2/0); the Pen (`_build_pen` 389–457);
client FX (`_build_client_fx` 2415–2440); then the cover seed: host picks via `level_seed_for("critter", ...)`
and sends it with `LevelSeed.send_all` (323–325); clients learn it from `_c_seed` (game.gd:329–331,
`_set_seed` 335–338 ignores a second copy). Late joiners and spectators get it in `on_player_spawned` /
`on_spectator_joined` (game.gd:346–347, 554–555).

### `server_start` → `_next_round` → `setup_round`

- `server_start` (game.gd:609–618): labs stretch `round_time` (999 s or 1e6 s), then `super()` =
  round_mode.server_start (round_mode.gd:307–312: `Net.short_rounds` clamps to 15 s, then `_next_round`).
  `cc_procgen` runs `_lab_procgen()` instead of playing (617–618).
- `_next_round` (game.gd:621–626): `_balance()` (filler bots), pick `size_i` from head count, `_apply_size`,
  then round_mode._next_round (round_mode.gd:330–365): builds the round roster, respawns everyone at
  `round_spawn`, calls `setup_round`, sets `round_left`, phase "countdown" (3 s, round_mode.gd:52).
- `setup_round` (game.gd:629–668): resets round state (`turned`, `feed`, `_pen_t`, event, clouds/webs/slime,
  Pete despawned, in-flight rockets fizzled), every player `_make_human` + `_fresh_state` (keeping
  `last_kind`), `START_PROT = 2.0` protection outside solo labs (656–657), lays cover (`_lay_cover` 671–694:
  classic set for seed 0, `_lay_generated` 698–707 for a generated seed), and places the golden rockets
  (`golds`, 661–667: `GOLD_X = 2.6` m from the net, `gold` count per court size, game.gd:92–96).
- `round_spawn` (game.gd:567–578): spread along z on your half at `hx * 0.55`, two staggered rows for teams
  over 6, ±0.6 m random x jitter.

### `server_tick` (game.gd:710–731)

1. `_clock += dt`; every 0.5 s `_balance()` (713–714).
2. Drive filler bots: `game.inputs[pid] = bot_input(pid, _bt)` (715–717); in `critter_match*` labs the host
   (peer 1) is bot-driven too (718–719).
3. `super(dt)` = the round machine (round_mode.gd:440–483): countdown → play (`round_tick`) → post → next
   round / done.
4. Outside "play", inputs are filtered frozen (721–722).
5. Mode state sync at 10 Hz (`_sync_t = 0.1`) or when `_dirty` (723–727).
6. Lab hooks: `_lab_match_tick` / `_lab_seed_tick` (728–731).

### `round_tick` (game.gd:734–759)

Lab tick first (rocket/pen/balance/reload/ui, 736–745), then per physics tick (60 Hz, project.godot:30):

1. `_filter_inputs(false)` (834–864) — see Input.
2. `_tick_players` (869–926): timers down; `{grab}` press stamps `grab_t` (879–880); transformation `beat`
   counts down then `_to_pen` (881–885); animals → `_tick_animal` (886–888); comeback flight landing
   (889–891); reload (893–898); **self-refill**: below MAG one rocket every `REFILL_T = 2.0` s, `BEHIND_K =
   1.5`x faster for the team with fewer humans (899–910, `_give_rocket` 934–946); dive on `{use}` press
   (911–919); fire on `{slap}` press (920–923); fell-off respawn (924–926).
3. `_tick_rockets` (1058–1126) — see Physics.
4. `_tick_golds` (949–969): a human within 1.1 m picks one up (`st["gold"]++`, "jingle").
5. `_tick_pen` (1871–1946): ring shrink (`_pen_r` 1850–1859: -1 m every 12 s from 20 s, `STALE_RATE = 4`x
   faster after 10 s without a ring-out, down to a 0.6 m pedestal then 0.05 so everyone falls), platform
   collider radius synced (1874–1875), clouds (dizzy), webs (root + yank), slime, `_tick_balls` (1975–2005),
   `_tick_pete` (2012–2033).
6. `_tick_event` (4034–4083).
7. `_check_win` (800–818) outside solo labs: a team with 0 humans loses; "LAST ONE: \<name\>" announcement
   when a team drops to its last human (806–810).
8. NEXT HIT WINS check: first team to make an animal in overtime takes the round (754–759).

### Round / match end

- `timeout_winners` (game.gd:821–827): more humans, then more `turned`, else `[]` (draw).
- `end_round` (game.gd:768–788): a dead-even buzzer (no winners, clock out, both teams still have humans,
  not already in OT, not a solo lab) flips to `cc_ot = true`, `round_left = OT_T = 20`, announces "NEXT HIT
  WINS" and returns without ending the round (770–778). Otherwise records `comeback_kid` awards and
  `round_lengths`, then `super` (round_mode.gd:202–223: team_wins++, phase "post").
- Match end is the round machine's: `_match_decided` (round_mode.gd:548–555, Teams: `team_wins.max() >=
  wins_needed()`), results via `results_text` (round_mode.gd:597–616) + this mode's `extra_results` awards
  (game.gd:2158–2175: Zookeeper, Safe hands, Rocket jumper, Butterfingers, Human shield, Took one for the
  team, Friendly fire, Apex predator, Comeback kid, Denied, Fell off all on their own, Trampled, Soaked, and
  the court name/seed line).
- A tied Teams series plays one sudden-death round (round_mode.gd:513–537).

---

## Networking

### Mode-owned `@rpc` functions (all defined in game.gd)

| RPC | Line | Direction | Reliability | Carries |
|---|---|---|---|---|
| `_c_seed(s)` | 329–331 | server → clients | reliable | match cover seed (int); once per match (`_set_seed` 335–338) |
| `_c_tell(text)` | 2188–2191 | server → one client (`_tell` 2180–2185) | reliable | announcement text |
| `_c_sound(event, pos, size)` | 2208–2210 | server → all | **unreliable** | sound event name, position, size → `Audio.at` |
| `_c_state(d)` | 2213–2234 | server → all | **unreliable_ordered** | the 10 Hz mode state dict (below) |
| `_c_rocket(id, pos, vel, team, gold)` | 2237–2281 | server → all | **unreliable** | rocket launch: clients fly the arc themselves |
| `_c_boom(id, pos, kind)` | 2323–2337 | server → all | **unreliable** | rocket end: kind 0 explosion, 1 caught, 2 rocket-on-rocket, 3 fizzle |
| `_c_turn(pid, kind, team, why)` | 2365–2377 | server → all | reliable | someone turned: poof + roulette label |
| `_c_carrier(pid, at)` | 3015–3037 | server → all | reliable | pet carrier drop at the Pen drop point |
| `_c_cloud(at, life)` | 3040–3060 | server → all | unreliable | skunk stink cloud visual |
| `_c_web(id, at, vel)` | 3066–3077 | server → all | unreliable | spider web shot start |
| `_c_web_end(id, at, hit)` | 3080–3099 | server → all | unreliable | web shot end (hit splat) |
| `_c_wave(at)` | 3102–3111 | server → all | unreliable | pig belly-flop shockwave ring |
| `_c_launch(pid, at)` | 3114–3118 | server → all | reliable | comeback launch from the tube (boom + confetti) |
| `_lab_seed_rep(v)` | 4397–4400 | **any_peer** → server | reliable | lab only: a `cc_seed_client` reports what it sees |

Everything else is sent through `_fx_all(method, args)` (game.gd:2195–2201): runs the method locally when not
a dedicated server, then `rpc_id`s it to every connected client. `Audio_at_all` (2204–2205) is `_c_sound`.

### The 10 Hz state (`_sync`, game.gd:2869–2897)

Sent every 0.1 s or when `_dirty` (game.gd:723–727). Dict keys: `p` (pid → one packed int per player),
`s` (court size), `g` (golden rocket positions), `r` (Pen radius), `w` (shrink warning), `n` (round),
`e` (event name), `j` (sprinkler jet angle), `pt` (Pete position, optional), `ot` (overtime flag, optional).

Each player packs into **one int** (`_pack` 2844–2860, layout comment 2841–2843): form 1 bit, kind+1 4,
cone 1, ticket 1, tube 1, spare 2, reloading 1, prot 1, gold 3, beat 1, in_pen 1, act 6 (shell/wind/
charge-dash/dizzy/rooted/denied bits, built at 2873–2885), mud 1, launch 1, refill 4 (0–15). `_unpack`
(2863–2866) reverses it. Client side `_c_state` (2213–2234) also applies court size (`_apply_size`) and the
Pen collider radius, then feeds the widgets (`_ammo_alert` 2706–2711 → `cc_ui.feed` cc_ui.gd:37–58).

### Inherited infrastructure RPCs (scripts/game.gd)

- `_s_input_ex(m, r, aim, b, o, pc, d)` (scripts/game.gd:698): client → server, unreliable_ordered(1).
  Move, raw stick, aim point, button int, camera origin, press counters. Button bits: 1 jump, 2 grab,
  4 slap, 8 use, 16 sprint, 32 brake, 64 rotate, 128 reload, 256 crouch (scripts/game.gd:585–590 comment).
- `_c_snap(ids, f, fl)` (scripts/game.gd:782): server → clients, unreliable_ordered(1), 30 Hz
  (`SNAP_INTERVAL` scripts/game.gd:47), chunks of 32 entities, full refresh every 30 (scripts/game.gd:776–778).
  Used for the *prop* entities this mode spawns (cover, Pete, cows, dung ball) — rockets are **not** entities.
- `_c_spawn` / `_c_despawn` (scripts/game.gd:251, 290): reliable entity spawn/despawn with a data dict.
- `_c_fx` / `_c_sfx` (scripts/game.gd:1081, 1103), `announce` / `_c_announce` (1120, 1127), `_c_hud` (1178,
  5 Hz `HUD_INTERVAL` scripts/game.gd:48), `_c_results` (1155), `_c_card` (1172), `_c_board` (1139).
- HUD: `hud()` (game.gd:2142–2153) adds `bars` (per-team "RED 2/3" human-count bars, drawn by
  scripts/ui/hud.gd:812+) and `center = "NEXT HIT WINS"` in overtime.

### Design notes (game.gd:16–25)

- Rockets are launch/impact *events*; clients re-fly the same arc (`_process` 2482–2500) and draw a predicted
  landing ring (`_predict` 2284–2300: 140 raycast steps at 1/30 s against collision mask 1, ignoring players).
- Animals are the player's own body: the server swaps the capsule and mass and filters input; clients hide the
  body and build the animal look under the puppet from the 10 Hz state (`_update_people` 2906–2982). No extra
  entities per animal.
- Golden rockets, stink clouds and webs are mode state/events, not entities.

---

## Physics and entities

Engine: **Jolt Physics**, 60 physics ticks/s (project.godot:29–30). Server logic runs in `_physics_process`
(scripts/game.gd:355–379); client visuals run in `_process` (game.gd:2477–2509).

### Collision layers

- Layer 1: world + players. Layer 2: **player-only barriers** — `Build.barrier` is a `StaticBody3D` with
  `collision_layer = 2`, `collision_mask = 0` (scripts/build.gd:705–716); players have `collision_mask = 3`
  (scripts/entities/player.gd:263) so they collide with both, but rocket raycasts use mask 1 only
  (game.gd:1109) so rockets fly over the net and hedges.
- The net barrier (game.gd:314), hedge barriers (game.gd:385) and the Pen mud fence (game.gd:393–397) are all
  layer-2 barriers. Inactive court sizes' hedges get `collision_layer = 0` (`_apply_size` game.gd:470–472).
- Comeback flight temporarily sets `collision_mask = 1` to fly over the hedges, restored to 3 on landing
  (game.gd:1816, 1827).

### Player bodies

- Human: `RigidBody3D`, capsule r 0.38 / h 1.7, mass 60, friction 0.8, `can_sleep = false`
  (scripts/entities/player.gd:242–263).
- Animal (`_make_animal` game.gd:1325–1340): the *same* body's `CollisionShape3D` is swapped to a capsule
  r 0.42 (`ANIMAL_R` game.gd:154) / h 1.0 (`ANIMAL_H` 155), mass = `60 * weight` (animals.gd:17–42),
  `axis_lock_angular_x/z = true` (1338–1339), per-player `feel_off = ["jump"]` meta (1340 — flaps/hovers/
  clings are tuned for plain gravity; player.gd:893–901). `_make_human` (1343–1355) restores the saved shape
  (meta `cc_shape`), mass 60, unlocks the axes, removes the meta.
- Clients hide the body for animals (`_hides_body` game.gd:2901–2902, `_update_people` 2930–2931) and build
  the look under the puppet (`Animals.build`, animals.gd:250–282) with `Interp.off` (game.gd:2947–2948).

### Rockets (server-side, hand-integrated)

`_tick_rockets` (game.gd:1058–1126), per tick per rocket:

1. Rocket-on-rocket: both pop within 0.7 m (1064–1074).
2. Integrate: `vel += DOWN * R_G * dt` (`R_G = 3.0`, game.gd:103), `pos += vel * dt` (1082–1083).
3. **People first**: segment–segment distance from the flight segment to each player's capsule axis
   (`_axis` 1130–1134: lower/upper points depend on form — a diver lying flat is low) via
   `Geometry3D.get_closest_points_between_segments` (`_seg_seg_dist` 1137–1139); hit if `< R_RAD = 0.5`
   (game.gd:105, 1095–1104). The shooter is immune for 0.25 s (1090–1091).
4. Else a `PhysicsRayQueryParameters3D` from pos to nxt, mask 1, excluding the rocket's own RID
   (1106–1110); a hit on a free `RigidBody3D` gets an impulse first (1117–1118), then `explode`.
5. Fizzle after `R_LIFE = 4.0` s or below y -3 (1120–1122).

`explode` (game.gd:1175–1209): for every player within `OUTER * k` (3.0 m, gold 1.6x) of the blast measured
to the capsule axis — enemy humans within `INNER * k` (1.0 m) with no protection are turned (a held teammate
takes it instead: human shield, 1194–1199); everyone else gets `_shove_splash` (1212–1236): own rocket =
rocket jump (`JUMP_V = 7.5`, counts a `rocket_jumps` award if the up-add > 5), enemy = `SPLASH_V = 9.0`
shove + `knock(0.8)`; force divided by animal weight; teammate splash within 2 s marks `ff_by/ff_t` for the
friendly-fire award (1232–1234, 1260–1261). Cover props in range get an impulse (1204–1207).

`_fire` (game.gd:1033–1044): aim via `aim_dir` (976–1002: camera yaw, pitch + `ELEV_BIAS = 20°`, soft aim
assist — within `ASSIST_DEG = 5°` / `ASSIST_RANGE = 25 m` it snaps onto an enemy human using the ballistic
`lob_dir` solution 1006–1017), muzzle at chest + 0.55 m forward (1020–1021), speed `R_SPEED = 17` (102),
recoil `-dir * 30` impulse (1044), `RELOAD = 0.9` s (109).

### The Pen

- Platform: one `StaticBody3D` with a `CylinderShape3D` whose **radius changes every tick**
  (`_plat_shape.radius = _pen_r()`, game.gd:1874–1875; built at 402–411). Client mesh radii follow in
  `_update_pen_visual` (2594–2646), plus a white rail rebuilt when the radius changes (2621–2646).
- Mud moat: a painted box (game.gd:391) — falling below `PEN_Y - 0.3` or past the edge for `OUT_T = 1.3` s
  (149) or on a sunk ring (`_pen_r() < 0.1`) is a fall (`_tick_animal` 1427–1434).
- Launch tubes at `tube_point(t)` (game.gd:461–462), decorative cylinders (452–456).

### Shoves and ring-outs

`_shove` (game.gd:1698–1727): `linear_velocity += (flat * spd * SHOVE_K + UP * up) / weight`
(`SHOVE_K = 1.2`, game.gd:150), `knock(clamp(spd/w * 0.07, 0.3, 1.1))`, remembers `last_shove`/`last_shove_t`
for credit. A shelled snail doesn't budge — the attacker bounces off at 1.5x instead (1707–1711).
`_fell_in_mud` (1737–1754): `mud_t = MUD_T = 2.5` s, then respawn on the team's ladder point (1732–1734);
credit to the last enemy shover within `CREDIT_T = 4.0` s → `_ringout` (1758–1781): with a ticket →
`_comeback` (1784–1794: `launch_t = TUBE_T = 1.5` s in the tube, then `_fire_back` 1798–1821: human again,
cone, ballistic arc over `FLY_T = 1.7` s onto your half, `PROTECT + FLY_T` protection, `_c_launch` fx);
without → "DENIED" and the victim's own comeback is blocked for `DENY_T = 8.0` s (1774–1779).
Grounded check: a downward raycast (`_grounded` game.gd:1397–1400).

### Prop entities (networked via `_c_spawn`)

All spawned with `game.spawn("prop", xf, data)` (scripts/game.gd:240–251); data keys handled by
scripts/entities/prop.gd:109+ (`parts`, `mass`, `fragility`, `nograb`, `lock_tilt`, `damp`, `bounce`,
`status`, and this mode's own `cc` index and `model`):

- **Cover** (game.gd:688–694 classic / 706–707 generated): bush (`nature/plant_bushLarge`, 45 kg), chair
  (`furniture/loungeChair`, 14 kg) or generated kinds bush/chair/shrub/logs/crate (procgen.gd:53–59),
  `fragility: 0`, tagged `"cc": k` for the seed lab.
- **Pete the Possum** (game.gd:2036–2048): `Animals.prop_parts(8)` (animals.gd:287–303), mass `60 * 1.4`,
  `lock_tilt`, `damp 0.4`, `nograb`, status label "PETE THE POSSUM". Driven by central force toward the
  nearest enemy, shoves within 1.4 m (`_drive_pete` 2051–2095).
- **Cows** (game.gd:4094–4102): mass 300, `lock_tilt`, `nograb`, `damp 0.5`, box-part look (`_cow_parts`
  4105–4120); walked across the court by central force, bowl players over (`_tick_cows` 4123–4142).
- **Dung ball** (game.gd:1951–1959): sphere r 0.55, mass 25, `bounce 0.3`, `nograb`; rolls back to its
  beetle owner after 3 s (`_tick_balls` 1975–2005), kicks flatten anyone at speed.

### Animal abilities (server, `_tick_animal` game.gd:1404–1605)

Per kind (stats in animals.gd:17–42): bee sting dash + hover (1456–1471), skunk stink cloud → dizzy/mirrored
controls (1472–1479, 1375–1379), chicken peck flurry + flutter jumps (1480–1500), goat hold-to-charge
(1501–1520), snail shell bunker + slime trail (1521–1545), spider web shot (root + yank) + edge cling
(1546–1564, 1893–1926), pig belly-flop shockwave / ground shove (1565–1583), dung beetle ball kick / horn
butt (1584–1605). Movement scaling and input gating: `_animal_move` (1365–1386), `_animal_buttons`
(1389–1394 — animals only ever get bit 1, jump; snails never). Targeting helpers: `_fighters` (1622–1630),
`_enemies` (1643–1649), `_contact` (1664–1672), `_in_front` (1675–1684), `_near` (1688–1693).

---

## Player input

Button bits (scripts/game.gd:585–590): 1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake, 64 rotate,
128 reload, 256 crouch. Default bindings (scripts/controls.gd:8–33): move WASD/left stick; jump Space/A;
grab LMB/RT; slap RMB/RB; use E/X; sprint Shift/LB.

What this mode uses:

| Input | Human | Animal |
|---|---|---|
| `{move}` | walk | walk (scaled by animal speed / `BASE_SPEED = 5.5`, game.gd:153, 1374–1382; dizzy mirrors L/R 1375–1379; slime lerps toward velocity 1383–1385) |
| `{slap}` (4) | fire rocket (920–923) | attack (per kind, `_tick_animal`; goat/snail are *hold* buttons read from raw `b`, 1502, 1523) |
| `{grab}` (2) | catch window (`grab_t`, 879–880) / grab a teammate (human shield) | stripped (859) |
| `{use}` (8) | dive (911–919: impulse `dir*7 + UP*2.5` x mass, spin, `knock(DIVE_LOW)`) | stripped |
| `{jump}` (1) | jump | bee hover (hold), chicken flap (press, 2x), spider cling (hold near edge), pig hop, others hop |
| `{sprint}` (16) | — | stripped for animals (859) |

The mode **owns** `{slap}` and `{use}`: `_filter_inputs` (game.gd:834–864) keeps each player's real input in
`_raw`, hands player.gd a filtered copy marked `"_f"` (846), and computes press edges itself (842–843). While
holding a teammate, `{slap}` throws instead of firing (853–854, 1146). During the transformation `beat` all
input is zeroed (855–857). During the countdown only jump survives (848–850).

Catch rule (`_hit_body` game.gd:1143–1156): raw `{grab}` pressed within `CATCH_WIN = 0.3` s before impact
*and* the rocket coming from within `CATCH_ANG = 60°` of `aim_flat` → `_catch` (1159–1171: shooter turned,
catcher gets a rocket back, "CATCH!" announce); grab within 1.2 s but too early → "BUTTERFINGERS" award feed.

Aim: `aim_dir` (game.gd:976–1002) — server-side, from the client's aim vector; the client draws the same
result as a reticle (`_update_reticle` 2655–2676). Camera: `cam_pitch = -24` with `ELEV_BIAS = 20` means the
default view fires almost level; look up to lob (game.gd:106). `_aim_camera` (2680–2695) snaps the camera
toward the net at round start and toward the Pen while you're an animal.

Prompts (`prompt_for` game.gd:3137–3152, shown as key chips by player.gd:2539–2540): "{slap} fire  {use}
dive" (+ "{grab} CATCH" when an enemy rocket is inbound, `_round_incoming` 3156–3169); as an animal, the
animal's key chips from `Animals.stats(...).keys` (animals.gd:19, 22, 25, 28, 31, 34, 37, 40).

---

## Visuals / audio built

### World (all peers, `build_static`)

Court paint (team-tinted halves, white lines, game.gd:298–308), net (posts + translucent mesh + white tape,
310–313), "CRITTER COURT" ground paint (315), hedges (366–386), Pen: mud box, fence lines, platform with
unshaded yellow warn-ring and glowing edge torus, launch tubes, "THE PEN" board (389–457). Surrounding lawn
and fence via `Build.surround` (293).

### Client-built FX (game.gd)

- Rocket in flight: sphere + 4 fins mesh, particle trail (`Fx.emitter`), pulsing landing ring
  (`_c_rocket` 2237–2281; flight in `_process` 2482–2500; cleanup `_drop_fly` 2340–2352).
- Explosions: `Fx.spawn "boom"` + confetti (`_c_boom` 2323–2337, `_confetti` 2355–2361).
- Turn: poof + confetti + a roulette `Label3D` cycling animal names then "\<ANIMAL\>!" (`_c_turn`
  2365–2377, `_tick_spins` 2383–2410).
- Pet carrier drop (`_c_carrier` 3015–3037, Tween-driven), stink cloud spheres (3040–3060), web ball +
  splat (3066–3099), pig wave ring (3102–3111), comeback launch boom + confetti (3114–3118).
- Golden rocket pickups: emissive spinning spheres (`_update_golds` 2512–2534).
- Sprinkler jets: 10 blobs per half along the jet angle (`_update_event_cl` 4151–4179).
- Launcher model on every human (`_make_launcher` 2541–2571), cone of shame (`_make_cone` 2574–2591),
  "1 UP" ticket label (`_make_ticket` 2985–3003), status label: "@ DIZZY @", "WEBBED", "SHELL", "DENIED",
  "IN THE MUD" (`_make_status` 3006–3011, fed at 2968–2982).
- Pen arrow: fat downward cone over the nearest enemy animal (or Pete) while you're an animal in the Pen,
  with a bobbing/spinning animation and a pulsing glowing ring edge (`_update_pen_goal` 2445–2474);
  `arrow_target` is exposed for the labs (game.gd:240).
- Animal looks: primitives from `Animals.parts` (animals.gd:70–210), shared mesh cache per shape+size
  (animals.gd:213–246 — added after a 605 ms freeze on round change, animals.gd:213–214), team hat on top
  (animals.gd:268–281), per-frame wiggle: wings flap, legs bob with speed, tails wag (`Animals.animate`
  animals.gd:307–323, driven at game.gd:2956).

### UI (cc_ui.gd, client only, CanvasLayer 5 — game.gd:2436–2440)

Bottom-centre launcher widget: MAG rocket pips (lit = loaded, gold = golden rocket, darkened while
reloading), a thin refill bar, red flash when dry, a cone icon for your last life; and the big
"YOU'RE A \<ANIMAL\>" banner for `BANNER_T = 2.4` s (cc_ui.gd:10, 37–58, 69–109, 113–118). Drawn with
`_draw`/`queue_redraw` (immediate-mode `Control`). HUD team bars and the "NEXT HIT WINS" centre come through
`hud()` (game.gd:2142–2153).

### Audio

All events exist as OGG banks under `audio/<event>/` (verified): `click` (refill tick game.gd:905, roulette
2400), `jingle` (gold pickup 963, comeback 1793, roulette reveal 2405), `grab` (catch 1166), `kart_boost`
(rocket launch 2281, bee dash 1461, goat charge 1513), `boom` (explosion 2330, comeback launch 3117),
`poof` (turn 2372, shell pop 1539, rocket-on-rocket 2337, carrier 3037, wave 3110), `splat` (mud 1744,
Pete 2065, web 3077/3098), `slap` (peck 1494, pig shove 1574, beetle butt 1603, Pete 2095), `jump` (chicken
flap 1500), `impact` (ball kick 1598), `impact_heavy` (shell bounce 1710, carrier 3033, wave 3111), `oof`
(shove 1727, cow trample 4142), `steam` (stink cloud 3059). Sent via `Audio_at_all` → `_c_sound` →
`Audio.at` (scripts/audio.gd).

### Voice

Animals talk funny through proximity voice: `voice_fx` (game.gd:2112–2116) maps kind → preset via `VOICES`
(game.gd:2109): bee/chicken "helium", skunk/snail "muffled", goat "panic", spider "zapped", pig/beetle
"radio" (scripts/voice.gd:49, 145–176).

---

## Bots

### Filler bots (team balancing)

`_balance` (game.gd:491–510) runs every 0.5 s and at round start: gated by `Bots.on()` (492–493 — the yard's
BOTS setting, scripts/bots.gd; critter_court is listed NATIVE in scripts/bots.gd:30, so the generic filler
skips it and the game fills itself). Target is `_team_goal()` per team (480–488: 2 normally; labs 6 / 3 / 8).
Bots get pids from 940 up, names from `BOT_NAMES` (game.gd:477), HSV colors, and are spawned as "player"
entities (`_add_bot` 520–531; marked ready with `{"b": 1}` at 530). A human joining mid-game takes a bot's
team and the bot leaves (`spawn_data` 545–551, `_remove_bot` 534–541).

### Court bot (`_court_bot` game.gd:2738–2838)

- Strafes along a line ~`BOT_LINE = 6` m back from the net (2720, 2765–2768); rushes to golden rockets when
  ammo < 4 and one is within 14 m (2748–2760); backs off while empty (2761–2763).
- Targets the nearest/slowest enemy human, leads the shot by 0.8x flight time, adds aim error
  `BOT_ERR + BOT_ERR_M * dist` (1.3 m + 0.18 m/m, worse 1.8x against small teams) (2717–2718, 2787–2799).
- Fires on a randomized gap `BOT_GAP = [1.5, 3.5]` s, stretched when its team is ahead, when the enemy is at
  its last human, and in small games (2800–2806); never fires closer than `BOT_MIN_D = 7` m (2721, 2800).
- Dodges/catches incoming rockets: per-rocket reaction 0.15–0.45 s, 15% chance to attempt a catch (presses
  `{grab}` near impact), otherwise strafes perpendicular and dives when the miss is < 1.0 m (2807–2835).

### Pen bot (`_pen_bot` game.gd:3174–3284)

Per-animal tactics: bee dashes when lined up (3202–3204); skunk clouds up close then backs off (3205–3209);
chicken pecks up close (3210–3212); goat winds up at range with a random run-up goal, then charges (3213–3222);
snail shells against chargers/dashers (3223–3231); spider keeps range and webs when aligned (3232–3242); pig
belly-flops next to enemies from the air, shoves up close (3243–3252); beetle kicks the ball when lined up
with the target, else horn butts (3253–3266). Stays off the edge (3267–3269), self-saves with hover/cling/
flutter (3270–3276), and releases hold-buttons between taps except goat/snail (3277–3281).

Bots are driven by writing `game.inputs[pid]` from `bot_input(pid, t)` (game.gd:2724–2735 dispatches court
vs Pen; called at 715–719). `--bot` clients drive the same `bot_input` through
`Spectator.drive_net_bots` (scripts/game.gd:377, scripts/spectator.gd:224).

---

## Labs

`META.labs` (game.gd:78). lab.sh maps `cc_procgen` / `cc_seed_net` to this mode (lab.sh:86);
`bots_critter_court` / `bots_off_critter_court` run scripts/bots_lab.gd (bots appear/move/match ends; no bot
ever appears). `_solo_lab()` (game.gd:605–606) disables filler, win checks, events and start protection in
the scripted labs. `Net.short_rounds` clamps rounds to 15 s (round_mode.gd:308–309).

| Lab | Code | What it proves |
|---|---|---|
| `critter_rocket` | `_lab_rocket_tick` 3293–3437, verdict 3466–3488 | 8 scripted scenes: direct hit transforms; outer splash shoves 3–6 m without transforming; rocket jump ≥ 3.5 m without transforming; teammate rocket never transforms; a timed catch (0.15 s) turns the shooter and adds a rocket, a 0.5 s-early catch explodes on the catcher; human shield (mate turned, holder safe); a splash next to the net never pushes you across |
| `critter_pen` | `_lab_pen_tick` 3533–3656 | Comeback rules: ring-out within 4 s of your shove → COMEBACK, human on your own half with protection; hit with the cone → animal, no ticket; ring-out with no ticket → DENIED (stays animal, victim's comeback blocked); teammate ring-out gives nothing; a shove > 4 s before the fall gives no credit; Pete arrives after `ALONE_T` alone and leaves when a real enemy arrives |
| `critter_reload` | `_lab_reload_tick` 3666–3735 | Self-refilling launcher: first rocket at `REFILL_T`, full at `MAG * REFILL_T`, never above MAG, one per shot, `BEHIND_K` faster when behind, no rack, and the card's numbers match the constants (3727) |
| `critter_ui` | `_lab_ui_tick` 3742–3848 | Client widgets on the host: banner text, glowing edge, arrow on the nearest *enemy* (then Pete), pips = tube+spare, short prompt, no arrow/edge while human, and a dead-even buzzer goes to NEXT HIT WINS decided by the next animal made |
| `critter_balance` | `_lab_balance_tick` 3878–3975, report 3978–4000 | Every animal pair 1v1 in the Pen, both Pen-bot driven, `CC_BAL_N` fights each (default 4, `CC_BAL_ONLY` filters): every animal's win rate within 50% ± max(12%, 3 SE), median fight 6–15 s, none over `BAL_MAX = 30` s |
| `critter_match` / `_2` / `_3` / `_16` | `_lab_match_tick` 3498–3529 | Whole bot matches (6v6 / 2v2 / 3v3 / 8v8): round lengths 40–75 s (small-team average floor 30 s; 8v8 allows one 20 s round if the average is ≥ 40), no repeated roulette rolls, and 6v6 needs ≥ 1 comeback and ≥ 1 catch |
| `cc_procgen` | `_lab_procgen` 4204–4318 | procgen.gd constants agree with game.gd; 200 seeds (`CC_SEEDS`) x 3 courts x 3 rounds through generator + validator: determinism (round 1 generated twice), exact mirroring, the validator rejects bad sets (spawn block, lane wall, lopsided), fallbacks ≤ 2%, ≥ 90% distinct sets, sight-line stats; seed 0 must be the classic set |
| `cc_seed_net` (+ `cc_seed_client`) | `_lab_seed_tick` 4328–4394, `_seed_client_tick` 4404–4422 | Spawns a `--join` client and a late joiner as child processes; both must report the same seed, round, size, generated-set hash, cover prop positions (0.35 m / 1.5 m tolerance) and Tab chip as the host |
| `critter_court_settings` | scripts/modes/round_settings_lab.gd (generic; started at round_mode.gd:444–447) | Each pre-match row (`level`, `rounds`, `bots`; game.gd:72–76) changes the game when non-default |

Debug env vars: `CC_LOG=1` prints traces (game.gd:784, 1263–1264, 1747–1748, 3586–3587), `CC_TRACE` (3932),
`CC_BAL_N` / `CC_BAL_ONLY` (3890, 3972), `CC_SEEDS` (4213). Note: `Net.lab == "critter_event"` is referenced
at game.gd:4039 but the lab isn't in META.labs or lab.sh — a dead reference.

---

## Port risks

1. **Rockets are hand-integrated dictionaries, not physics bodies** (game.gd:1058–1126). Custom gravity
   (`R_G = 3.0`, not engine gravity), segment–segment distance hit tests against a *moving capsule axis*
   (`Geometry3D.get_closest_points_between_segments`, game.gd:1137–1139), a raycast fallback with RID
   exclusion, and a strict order (people before world, shooter immunity window). Unity has no equivalent of
   `Geometry3D` segment distance — implement it (closest points between segments is a standard formula), and
   replicate the integration order exactly or hits will diverge.
2. **Client-side rocket prediction** (`_predict` game.gd:2284–2300): 140 raycast steps at 1/30 s against
   mask 1 only, ignoring players, to draw the landing ring; the reticle uses the same path (2655–2676).
   Unity: `Physics.RaycastNonAlloc` with the same step size and layer mask, same gravity constant.
3. **Runtime collider shape swapping on the player body** (`_make_animal` game.gd:1325–1340): capsule
   0.38/1.7 → 0.42/1.0, mass 60 → 60*weight, `axis_lock_angular_x/z`. Unity capsules can't change radius at
   runtime; swap the whole `CapsuleCollider` (and re-center), and use `Rigidbody.centerOfMass`/angular
   damping or constraints for the axis lock. Godot's `axis_lock_angular_*` is a per-body flag with no direct
   Unity equivalent (use `RigidbodyConstraints.FreezeRotationX/Z` or angular drag).
4. **The upright feel system** (player.gd:402–407: an upright torque `apply_torque(... * 1400)` plus angular
   damping; `feel_off` gating at player.gd:893–901). This mode disables "upright" mode-wide (game.gd:263) and
   "jump" per-animal (game.gd:1340), but the rest of player.gd's platformer feel (walk accel, gravity
   shaping, air control) still applies to every body. That whole feel layer must be ported or the animals and
   humans will move differently than tuned.
5. **Shrinking cylinder collider** (game.gd:1874–1875 sets `CylinderShape3D.radius` every tick). Unity
   primitive colliders can't change size at runtime — recreate the collider, or scale a unit cylinder
   (scaling colliders is discouraged), or use a different ring representation. Jolt/Godot mutate the shape
   in place; this is a real behavioural difference.
6. **Layer-mask juggling**: rockets raycast mask 1 (fly over layer-2 barriers, game.gd:1109); the comeback
   flight flips the player's `collision_mask` 3 → 1 → 3 (game.gd:1816, 1827); inactive hedges toggle
   barrier layers (470–472). Unity's collision matrix is per-layer-pair, so "players collide with layer 2,
   rockets don't" needs matrix setup plus the runtime mask flip on the Rigidbody.
7. **The 10 Hz packed state** (`_pack`/`_unpack` game.gd:2844–2866): one int per player with a hand-rolled
   bit layout, sent as a Dictionary over an unreliable_ordered RPC. Fine to port, but the bit layout is
   load-bearing (the widget reads indices 0–14 directly, cc_ui.gd:43–54) — document it or replace with a
   proper struct on both sides.
8. **RPC reliability mix**: state is unreliable_ordered (order matters, drops OK), rockets/booms/FX are
   unreliable (a dropped `_c_boom` just loses a visual — the server is authoritative), turns/carrier/launch
   are reliable. Godot's `rpc_id`/`callv`/`_fx_all` pattern (game.gd:2195–2201) maps to NGO/Netcode RPC
   targets, but Godot's per-call reliability flags and `any_peer`/`authority` config have no 1:1 Unity
   equivalent; decide the channel model up front.
9. **Physics interpolation** (`Interp`, scripts/interp.gd:1–28): visuals place things at
   `Interp.drawn_pos` (game.gd:2392, 2462, 2665) because bodies are drawn up to one tick behind. Unity needs
   the same snapshot interpolation or everything jitters at 30 Hz snapshots vs 60 Hz physics.
10. **Prop entities with data-driven parts** (cover/cows/Pete/ball): `Build.add_parts`-style part lists with
    `nocol` visual parts, Kenney model names stretched to the collider box (scripts/entities/prop.gd:49–50,
    88–99), `fragility`, `nograb`, `lock_tilt`, `damp`, `bounce`, plus `reset_prop` (mode.gd:276). The prop
    entity itself (scripts/entities/prop.gd, 485 lines) is shared infrastructure — port it once.
11. **Grab / human shield / knock systems** live in player.gd (`grab_target`, `_release`, `knock(t)` at
    player.gd:296–298, carry logic 408–556). The mode reads `p.grab_target` (game.gd:853, 1146, 1194) and
    calls `p.knock()` everywhere; these are engine-agnostic concepts but deeply woven into player.gd.
12. **Voice effects**: proximity voice with runtime DSP presets (helium/muffled/panic/zapped/radio,
    scripts/voice.gd:49, 145–176) driven by `voice_fx` (game.gd:2112–2116). Needs an equivalent voice chain
    in Unity (this is infrastructure, not mode code).
13. **Tween-based client FX** (carrier drop game.gd:3031–3036, wave ring 3107–3109) and `Fx.emitter`
    particle configs with scale curves and color gradients (game.gd:2267–2269, 2356–2357) — recreate with
    Unity particles/tweens; the exact curves are tunable so approximate is fine.
14. **Immediate-mode UI drawing** (cc_ui.gd:69–109 `_draw`/`queue_redraw`, `ThemeDB.fallback_font`,
    `draw_string_outline`): redrawn every frame. In Unity this becomes a custom `OnGUI`/UI Toolkit panel or
    a mesh-based HUD; the layout math (pips, bar, banner) ports directly.
15. **Label3D features**: `no_depth_test`, `outline_size`, `billboard`, `fixed_size`, `pixel_size`
    (game.gd:2373–2375, 2985–3011; scripts/build.gd:527+). Unity needs TMP world-space text with an outline
    shader and billboard behaviour.
16. **Determinism matters only for procgen**: the cover generator uses a custom hash-based seeded RNG
    (`Seeded`, scripts/procgen/seeded.gd:14–45) and 0.25 m grid snapping chosen so float32 copies mirror
    exactly (procgen.gd:41–42, 258–261). The validator (`check` procgen.gd:281–343) runs a BFS walk grid
    (`Walk`, scripts/procgen/walk.gd) — pure algorithms, port cleanly. But the *gameplay* RNG is Godot's
    global `randf()`/`randi()` (e.g. `_roll` game.gd:1287, splash direction 1228) — server-side only, so
    determinism across peers isn't required, but note `randi() % size` bias if you re-implement.
17. **Lab infrastructure is Godot-specific**: `OS.create_process` spawning child Godot processes for
    `cc_seed_net` (game.gd:4334–4341), `OS.get_environment` flags, `lab_report()` printing `LAB <name> {json}`
    and quitting (scripts/modes/mode.gd:721–728), `Net.lab` string matching everywhere. A Unity port needs a
    test harness equivalent; the lab *logic* (what each scenario checks) is the valuable part.
18. **`Time.get_ticks_msec()`** drives all visual oscillation (game.gd:2469–2474, 2533–2534, 2611) — swap
    for `Time.unscaledTimeAsDouble` or similar.
19. **`callv` dynamic dispatch** (`_fx_all` game.gd:2197–2201) — in C# this becomes an interface/method table
    or reflection; straightforward but a different shape.
20. **The input filter contract** (`_filter_inputs` game.gd:834–864): the mode stores each player's real
    input in `_raw` and overwrites `game.inputs[pid]` with a filtered copy marked `"_f"` so player.gd doesn't
    re-filter it. This two-layer input model (raw vs filtered, press-edge detection at 842–843) must be
    preserved or catches/dives/charges will read the wrong buttons.
21. **Server-authoritative everything with client prediction only for rockets and visuals**: turns, ring-outs,
    shoves and the Pen all resolve on the server; clients never simulate them. Keep that split — the animals'
    abilities are pure server state machines (`_tick_animal` game.gd:1404–1605) and clients only render the
    `act` bits from the 10 Hz state (game.gd:2957–2982).