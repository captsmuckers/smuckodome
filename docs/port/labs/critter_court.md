> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# CRITTER COURT — lab scenarios (test specification)

> Mode: `critter_court` (games/critter_court/). Every citation is `file:line` into this repo.
> `game.gd` = `games/critter_court/game.gd` unless stated. This file describes the labs as they are; it does not
> judge or change them.

## Where the labs are declared

- `META.labs` (game.gd:78): `critter_rocket`, `critter_pen`, `critter_reload`, `critter_ui`, `critter_balance`,
  `critter_match`, `critter_match_2`, `critter_match_3`, `critter_match_16`, `cc_procgen`, `cc_seed_net`,
  `critter_court_settings`.
- `lab.sh` maps `cc_procgen` / `cc_seed_net` to this mode (lab.sh:86) and `bots_*` / `bots_off_*` to the mode
  named by the suffix (lab.sh:8-10), so `bots_critter_court` and `bots_off_critter_court` also run here.
- `critter_court_settings` is **not** in lab.sh (neither the `mode_of` list at lab.sh:87 nor the default scenario
  list at lab.sh:91); it is only run by `tools/check_game.sh`, which runs every lab in `META.labs`.
- The other mode labs (`critter_rocket` … `critter_match_16`) are likewise only run by `tools/check_game.sh`;
  run through `lab.sh` by name they would fall through to `--mode=lab` (lab.sh:88).
- `cc_seed_net` spawns its own child processes with `--lab=cc_seed_client` (game.gd:4340); that lab name is a
  helper, not a scenario you run yourself. It is also listed in `SEED_LABS` (game.gd:87).
- Dead reference: `Net.lab == "critter_event"` is checked at game.gd:4039 (deterministic event order) but no lab
  with that name exists in `META.labs` or lab.sh.

## How a lab is run

Two runners, both headless hosts on their own port:

1. `tools/check_game.sh critter_court` — for each lab in `META.labs` (check_game.sh:55-64):
   `timeout 800 godot --headless --path . --fixed-fps 60 -- --host --port="$PORT" --name=Check --mode=critter_court --lab=<lab>`
   (check_game.sh:36-40; `PORT` = `LAB_PORT`, default 7899, check_game.sh:15). A lab passes when its log has a
   `LAB <lab>` line that contains no "fail" (case-insensitive) and no script errors (check_game.sh:59-63).
   check_game.sh also runs the generic `smoke` lab first (check_game.sh:44-53; see "Also run against this mode").
2. `./lab.sh <lab>` — `timeout 240 godot --headless --path . --fixed-fps 60 -- --host --port="${LAB_PORT:-7799}"
   --name=Lab --mode=critter_court --lab=<lab>`, output filtered to `^LAB|SCRIPT ERROR|ERROR:` lines minus Jolt
   (lab.sh:91-93). Used for `cc_procgen`, `cc_seed_net`, `bots_critter_court`, `bots_off_critter_court`.

Every lab ends by printing one line and quitting: `lab_report()` prints `LAB <lab name> <JSON of lab_m>` (floats
snapped to 0.01, `_`-prefixed keys dropped) then `game.get_tree().quit()` (scripts/modes/mode.gd:721-729).
`bots_lab.gd` prints the same shape itself (scripts/bots_lab.gd:98).

## What the "solo" labs share

`_solo_lab()` (game.gd:604-606) is true for `critter_rocket`, `critter_pen`, `critter_balance`, `critter_reload`,
`critter_ui`, `cc_procgen`. In those labs:

- no filler bots (`_balance` returns early, game.gd:494-495);
- no cover props laid (`setup_round`, game.gd:659-660);
- no start protection (`prot` stays 0, game.gd:656-657);
- no win check (`round_tick`, game.gd:752-753);
- no half-time events (`_tick_event`, game.gd:4035-4036).

`server_start` gives them long clocks (game.gd:609-615): `round_time = 999.0` for `critter_rocket`,
`critter_pen`, `critter_reload`, `critter_ui`, `cc_procgen`; `1e6` for `critter_balance`.

The match labs (`critter_match*`) and `cc_seed_net` are **not** solo labs: filler, cover, events, win checks and
start protection all run.

## Debug environment variables

- `CC_LOG=1` — trace prints: round end (game.gd:784-785), transformations (game.gd:1263-1264), mud falls in the
  balance lab (game.gd:1747-1748), pen lab step 1 (game.gd:3586-3587), each balance fight (game.gd:3968-3969).
- `CC_TRACE` — balance lab: a state trace every 0.25 s (game.gd:3932-3935).
- `CC_BAL_N` — fights per animal pair in `critter_balance` (default `BAL_FIGHTS = 4`, game.gd:3873, 3972).
- `CC_BAL_ONLY` — only the pairs containing this animal (game.gd:3890-3894).
- `CC_SEEDS` — seed count for `cc_procgen` (default 200, game.gd:4213).

## Shared numbers used by the labs

- Rocket speed `R_SPEED = 17.0` m/s (game.gd:102); rocket hit radius `R_RAD = 0.5` (game.gd:105).
- Launcher: `CARRY_MAX = 3`, `MAG = 1 + CARRY_MAX = 4`, `REFILL_T = 2.0` s, `START_AMMO = 2`, `BEHIND_K = 1.5`
  (game.gd:110-114). Refill: one rocket every `REFILL_T` while below MAG, `BEHIND_K`x faster when the team has
  fewer humans than the other (game.gd:899-902).
- Blasts: inner `INNER = 1.0` m (transforms), outer splash `OUTER = 3.0` m (shove + knockdown), splash speed
  `SPLASH_V = 9.0`, own-rocket jump push `JUMP_V = 7.5` (game.gd:115-118). Catch window `CATCH_WIN = 0.3` s
  (game.gd:121).
- Court: `SIZES` small/mid/big = {hx 9, hz 7, gold 2, pen_r 4} / {12, 9, 4, 5} / {15, 11, 6, 6} (game.gd:92-96);
  sideline `EDGE_Z = -11.0` (game.gd:97); goldens at `GOLD_X = 2.6` from the net (game.gd:120).
- Pen: centre `PEN = (0, 0, -20)`, platform top `PEN_Y = 1.4`, mud radius `MUD_R = 9.5` (game.gd:130-132).
  Ring shrinks 1 m at 20 s then every 12 s (`SHRINK_AT`, `SHRINK_EVERY`, game.gd:135-136, 1854-1859); stalemate
  (no ring-out for `STALE_T = 10` s) runs the shrink clock `STALE_RATE = 4`x faster (game.gd:147-148, 1873).
- Rounds: `ROUND_TIME = 75.0` s, overtime `OT_T = 20.0` s (game.gd:133-134).
- Pen timings: credit window `CREDIT_T = 4.0` s, `DENY_T = 8.0` s, launch tube `TUBE_T = 1.5` s, flight back
  `FLY_T = 1.7` s, alone-for-Pete `ALONE_T = 3.0` s (game.gd:139-143). Landing protection `PROTECT = 1.5` s
  (game.gd:125). Shove scale `SHOVE_K = 1.2` (game.gd:150). Balance ring `BAL_R = 5.0` (game.gd:146).
- Animals (roulette order): `["bee", "skunk", "chicken", "goat", "snail", "spider", "pig", "beetle"]`
  (games/critter_court/animals.gd:11). So kind 0 = bee, 2 = chicken, 3 = goat, 4 = snail.
- Teams: `TEAM_NAMES = ["RED", "BLUE"]` (scripts/modes/mode.gd:71); team 0 (RED) is on the x < 0 side
  (`side(0) = -1`, game.gd:279-280).

---

## critter_rocket

**Run:** `--mode=critter_court --lab=critter_rocket` (check_game.sh only).

**Setup** (game.gd:3293-3317): solo lab, `round_time = 999` (game.gd:610-611). Spawns three stand-in players at
(0, -50, 0): peer 960 "Mate" (team 0), 961 "Mate2" (team 0), 962 "Enemy" (team 1) (game.gd:3296-3303). The host
(peer 1) is forced onto team 0 / RED (game.gd:3314-3317). The host's input is scripted every tick (no movement,
no buttons except where a step says otherwise, game.gd:3313). Eight scenes run in order; each scene's clock `t`
resets when the scene advances (`_lab_next`, game.gd:3444-3446), and each scene first resets the bodies involved
(`_lab_reset`, game.gd:3449-3463).

**Scene 0 — direct hit** (game.gd:3318-3329): host at (-6, 1, 0), enemy at (6, 1, 0) (Mate2 is reset too because
its round spawn can stand in the line of fire, game.gd:3320-3323). At t > 0.5 the enemy fires a rocket from
(5, 1, 0) with velocity (-17, 0, 0) straight at the host (game.gd:3324-3326).
- Check at t > 1.6: `direct_transforms` — the host's form is 1 (turned into an animal by the direct hit)
  (game.gd:3327-3328).

**Scene 1 — outer splash** (game.gd:3330-3345): host at (-6, 1, 0), enemy at (6, 1, 0). At t > 0.6 the host's
position is recorded and a hand-made explosion goes off at (-8.0, 0.1, 0) — 2 m from the host, i.e. inside the
outer splash (3.0 m) but outside the inner blast (1.0 m) (game.gd:3335-3340; game.gd:115-116).
- Check at t > 2.6: `splash_m` — the horizontal distance the host was shoved — must be **>= 3.0 and <= 6.5**
  (game.gd:3342-3343, 3470-3471), and `splash_human` — the host's form is still 0 (game.gd:3344, 3470-3471).

**Scene 2 — rocket jump** (game.gd:3346-3365): host at (-6, 1, 0). Between t = 0.5 and 0.6 the lab presses jump
(button bit 1) (game.gd:3352-3353); `y0` = the host's y is recorded (game.gd:3354-3355) and the maximum y is
tracked (game.gd:3361). At t > 0.75 the host aims straight down ((0.05, -1, 0)) and fires a rocket from its own
position 0.2 m below, at 17 m/s (game.gd:3356-3360); the own-rocket splash pushes with `JUMP_V = 7.5`
(game.gd:118, 1218-1226).
- Check at t > 2.8: `rocket_jump_m` = ymax - y0 must be **>= 3.5** and `rocket_jump_human` — form still 0
  (game.gd:3362-3364, 3472-3473).

**Scene 3 — teammate's rocket** (game.gd:3366-3376): host at (-3, 1, 0), mate at (-9, 1, 0). At t > 0.5 the mate
fires from (-8.2, 1, 0) with velocity (+17, 0, 0) toward the host (game.gd:3371-3373). A teammate is never an
inner-blast victim (game.gd:1191-1192).
- Check at t > 1.6: `teammate_safe` — the host's form is still 0 (game.gd:3374-3375, 3474-3475).

**Scenes 4 and 5 — catch, timed vs early** (game.gd:3377-3405): host at (-4, 1, 0) facing +x, enemy at (6, 1, 0);
`spare0` = the host's spare rockets before the scene (fresh state: tube 1, spare 1 = `START_AMMO - 1`,
game.gd:589, 3384). At t > 0.4 the enemy fires from (5.2, 1, 0) with velocity (-17, 0, 0) (game.gd:3385-3388).
The lab computes `eta`, the seconds until the rocket reaches the host's capsule
(`(rocket.x - (host.x + R_RAD + 0.2)) / R_SPEED`, game.gd:3389-3391), and presses grab (button bit 2, aimed +x)
when `eta` drops below the press point (game.gd:3392-3396):
- Scene 4 (timed): press at `eta < 0.15` s — inside the `CATCH_WIN = 0.3` s window (game.gd:121).
  - Check at t > 1.8: `catch_turns_shooter` — the enemy's form is 1 and the host's form is 0 (game.gd:3401);
    `catch_adds_rocket` — the host's (tube + spare) after the catch is **> spare0 + 1 - 1** (the expression as
    written; the catch gives the catcher a rocket via `_give_rocket`, game.gd:1161, 934-946, and turns the
    shooter, game.gd:1167-1168) (game.gd:3402, 3476-3477).
- Scene 5 (early): press at `eta < 0.5` s — too early, outside the catch window.
  - Check at t > 1.8: `early_catch_explodes` — the host's form is 1 (the rocket explodes on the catcher) and the
    enemy's form is 0 (game.gd:3398-3399, 3478-3479).

**Scene 6 — human shield** (game.gd:3406-3420): host at (-5, 1, 0), mate at (-3.9, 1, 0) (directly in front,
between host and enemy), host facing +x (game.gd:3407-3411). From t > 0.2 the host holds grab (button bit 2)
(game.gd:3412). At t > 1.0: `shield_held` — the host's grab target is the mate (game.gd:3413-3415) — and the
enemy fires from (5, 1, 0) with velocity (-17, 0, 0) (game.gd:3416).
- Check at t > 2.2: `shield_mate_turned` — the mate's form is 1; `shield_holder_safe` — the host's form is 0
  (game.gd:3417-3419, 3480-3481). (`shield_held` is recorded but not part of the pass/fail list.)

**Scene 7 — the net wall** (game.gd:3421-3435): host at (-1.4, 1, 0), just left of the net at x = 0 (the net
barrier, game.gd:314). At t > 0.4 a hand-made explosion goes off at (-2.9, 0.3, 0), next to the net
(game.gd:3426-3430). The host's maximum x is tracked (game.gd:3431).
- Check at t > 2.4: `net_max_x` recorded; `net_holds` — the host's max x is **< 0.0**, i.e. the splash never
  pushes anyone across the net (game.gd:3432-3434, 3482-3483).

**Verdict** (game.gd:3466-3488): fails are collected from the checks above ("direct hit didn't transform",
"splash should shove 3-6 m and not transform", "rocket jump under 3.5 m or transformed", "teammate rocket
transformed", "timed catch didn't turn the shooter / add a rocket", "early catch didn't explode on the catcher",
"human shield", "splash pushed someone across the net"); `result` = "ok" or "FAIL: …".

**Prints:** `LAB critter_rocket {direct_transforms, splash_m, splash_human, rocket_jump_m, rocket_jump_human,
teammate_safe, catch_turns_shooter, catch_adds_rocket, early_catch_explodes, shield_held, shield_mate_turned,
shield_holder_safe, net_max_x, net_holds, result}`.

---

## critter_pen

**Run:** `--mode=critter_court --lab=critter_pen` (check_game.sh only).

**Setup** (game.gd:3533-3558): solo lab, `round_time = 999`. Peers: 960 "Mate" (team 0), 961 "Enemy" (team 1),
962 "Enemy2" (team 1); host forced to team 0. `r` = the pen ring radius for the current court size
(`_pen_r()`, game.gd:3557, 1850-1859; pen_r 4/5/6 by court, game.gd:93-95). Six scenes, same step machinery as
`critter_rocket`. `_lab_animal(p, kind, ticket, at)` makes a player an animal with/without a ticket standing in
the Pen (game.gd:3851-3864).

**Scene 0 — comeback** (game.gd:3560-3576): host is an animal (kind 3 = goat) **with** a ticket, in the Pen at
PEN + (r - 2.0, PEN_Y + 0.6, 0); e1 is an animal (kind 2 = chicken) with a ticket at PEN + (r - 0.7, …)
(game.gd:3561-3564). At t > 0.5 the host shoves e1: direction (1, 0, 0), speed 9.0, up 3.0, credit to the host
(game.gd:3565-3567; `_shove` scales by `SHOVE_K = 1.2`, game.gd:1713). e1 falls in the mud; the fall is credited
to the host because the shove was within `CREDIT_T = 4.0` s (game.gd:1749-1750) and the host holds a ticket
(`_ringout` → `_comeback`, game.gd:1771-1772, 1784-1794): launch tube `TUBE_T = 1.5` s, ticket spent, then
`_fire_back` puts the host human on its own half with the cone, tube 1, spare 1, protection `PROTECT + FLY_T`
= 3.2 s (game.gd:1798-1821, 125, 142).
- When the host lands (form 0, not flying, after the shove) (game.gd:3568-3572): `prot_on_land` — protection is
  still > 0 (game.gd:3570); `landed_on_court` — z > EDGE_Z (-11.0) and y < 2.5 (game.gd:3572); `landed_x`
  recorded (game.gd:3571).
- Check at t > 5.0: `comeback` — form 0 and wearing the cone (game.gd:3573-3574); `comeback_own_half` —
  x < 0.0 (game.gd:3575). Both in the fail list (game.gd:3650-3654).

**Scene 1 — hit while wearing the cone** (game.gd:3577-3591): host respawned at (-6, 1, 0) with protection 0,
still wearing the cone from scene 0 (game.gd:3578-3582); e2 at (6, 1, 0). At t > 0.5 e2 fires from (5, 1, 0)
with velocity (-17, 0, 0) at the host (game.gd:3583-3585). `_turn` sets form 1 and `ticket = not cone` → no
ticket while the cone is on (game.gd:1246-1248).
- Check at t > 2.0: `cone_hit_animal` — form 1 (game.gd:3588-3589); `cone_hit_no_ticket` — ticket is false
  (game.gd:3590). Both in the fail list.

**Scene 2 — ring-out with no ticket → DENIED** (game.gd:3592-3607): host made an animal of its current kind
(the roulette kind from scene 1), `in_pen = true`, `beat = 0`, respawned in the Pen at PEN + (r - 2.0, …); the
host has no ticket (lost in scene 1) (game.gd:3593-3598). e2 is an animal (chicken) **with** a ticket in the Pen
at PEN + (r - 0.7, …) (game.gd:3599). At t > 0.5 the host shoves e2 (1, 0, 0), 9.0 / 3.0, credit to host
(game.gd:3600-3602). e2 falls; `_ringout` takes the DENIED branch because the shover has no ticket:
`denied[host] += 1` and the victim's `denied_t = now + DENY_T (8.0 s)` (game.gd:1774-1779).
- Check at t > 2.5 (game.gd:3603-3606): `denied_stays_animal` — the host's form is 1 and `launch_t <= 0` (the
  shover does not come back); `denied_counted` — `denied[1] >= 1`; `denied_victim_blocked` — e2's `denied_t` is
  still in the future (the victim's own comeback is blocked for `DENY_T`; `denied_t` is read at game.gd:1771 and
  sent to clients at game.gd:2884). All three in the fail list.

**Scene 3 — a teammate's ring-out gives nothing** (game.gd:3608-3619): host animal (goat) with ticket in the Pen;
mate animal (chicken) with ticket in the Pen (game.gd:3609-3612). At t > 0.5 the host shoves the mate
(game.gd:3613-3615). `_shove` only records credit when the shover and victim are on different teams
(game.gd:1716-1722), so the mate's fall is a self-fall, no ring-out (game.gd:1751-1753).
- Check at t > 2.5 (game.gd:3616-3618): `teammate_no_comeback` — the host's form is 1, `launch_t <= 0`, and the
  ticket is still held; `teammate_fell` — the mate's `mud_t > 0` or the mate's y < PEN_Y (it really fell). Both
  in the fail list.

**Scene 4 — a shove more than 4 s before the fall gives no credit** (game.gd:3620-3633): host animal (goat) with
ticket at PEN + (r - 2.5, PEN_Y + 0.6, 1.5); e1 animal (chicken) with ticket (game.gd:3621-3624). At t > 0.3 a
weak shove of e1: direction (0, 0, 1), speed 0.3, up 0.0, credit to the host — this sets e1's `last_shove`
(game.gd:3625-3627). At t > 4.8 a strong shove of e1: (1, 0, 0), 9.0 / 3.0, `by = null` (no credit recorded)
(game.gd:3628-3630). e1 falls more than `CREDIT_T = 4.0` s after the credited shove → no ring-out
(game.gd:1749-1753).
- Check at t > 6.5: `late_fall_no_credit` — the host's form is 1, `launch_t <= 0`, ticket still held
  (game.gd:3631-3632). In the fail list.

**Scene 5 — alone in the Pen → Pete** (game.gd:3634-3647): host animal (kind 4 = snail) with ticket, alone in
the Pen at PEN + (-1.0, …); `_alone_t` reset (game.gd:3635-3638). Pete appears when exactly one team has animals
in the Pen for `ALONE_T = 3.0` s (`_tick_pete`, game.gd:2012-2033; spawn game.gd:2036-2048).
- Check while t is in (2.0, 2.1) (= ALONE_T - 1.0 … ALONE_T - 0.9): `no_pete_before_alone_t` — Pete does not
  exist yet (game.gd:3639-3640).
- Check at t > 3.8 (ALONE_T + 0.8): `pete_after_alone_t` — Pete exists (game.gd:3641-3643); then e1 is made an
  enemy animal in the Pen (game.gd:3644).
- Check at t > 4.6 (ALONE_T + 1.6): `pete_leaves` — Pete is gone again (a real enemy animal arrived;
  `_tick_pete` despawns him when it is not lonely, game.gd:2019-2024) (game.gd:3645-3646). All three in the
  fail list.

**Verdict** (game.gd:3648-3656): all 15 keys must be true — `comeback`, `comeback_own_half`, `prot_on_land`,
`landed_on_court`, `cone_hit_animal`, `cone_hit_no_ticket`, `denied_stays_animal`, `denied_counted`,
`denied_victim_blocked`, `teammate_no_comeback`, `teammate_fell`, `late_fall_no_credit`,
`no_pete_before_alone_t`, `pete_after_alone_t`, `pete_leaves`; `result` = "ok" or "FAIL: <joined keys>".

**Prints:** `LAB critter_pen {comeback, comeback_own_half, prot_on_land, landed_x, landed_on_court,
cone_hit_animal, cone_hit_no_ticket, denied_stays_animal, denied_counted, denied_victim_blocked,
teammate_no_comeback, teammate_fell, late_fall_no_credit, no_pete_before_alone_t, pete_after_alone_t,
pete_leaves, result}`.

---

## critter_reload

**Run:** `--mode=critter_court --lab=critter_reload` (check_game.sh only).

**Setup** (game.gd:3666-3679): solo lab, `round_time = 999`, host only (team 0), no stand-ins; the host's
protection is forced to 0 every tick (game.gd:3679). `ammo` = tube + spare (game.gd:3677).

**Steps** (game.gd:3680-3735):
- Step 0 (t > 0.5): empty the launcher — tube 0, spare 0, refill 0, reload 0 (game.gd:3681-3688).
- Step 1: wait, recording the time of the first rocket (`first`, when ammo >= 1) and of a full launcher
  (`full`, when ammo >= MAG = 4); track the maximum ammo seen (game.gd:3689-3699). Moves on 3.0 s after full,
  or at t > 20 (game.gd:3695-3699).
- Step 2: fire one shot (button bit 4, aim (1, 0.2, 0)) (game.gd:3700-3702). At t > 0.3: `after_shot` = ammo
  (a shot takes one, so MAG - 1 = 3 expected) (game.gd:3703-3704); then two BLUE humans (peers 962, 963,
  "Blue0"/"Blue1") are spawned at (8, 1, 0) and (8, 1, 2), so the host's RED team (1 human) is behind (fewer
  humans than the enemy) (game.gd:3705-3712); the host's ammo is emptied again (game.gd:3713-3718).
- Step 3: wait for the first rocket while behind (`behind_s` = t at that moment) (game.gd:3719-3725). While
  behind, the refill accumulates `BEHIND_K = 1.5`x faster (game.gd:899-902, 114).

**Checks** (game.gd:3727-3735), all in one `ok` expression (game.gd:3728-3730):
- `first_s` (time from empty to the first rocket, even team) is within **0.2 s of REFILL_T = 2.0**.
- `full_s` (time from empty to MAG = 4 rockets) is within **0.4 s of REFILL_T * MAG = 8.0**.
- `max` (max ammo ever seen) equals **MAG = 4** — never more.
- `after_shot` equals **MAG - 1 = 3**.
- `behind_s` (time from empty to the first rocket while the team is behind) is within **0.2 s of
  REFILL_T / BEHIND_K = 1.33…**.
- `no_rack` — the mode has no `rack_points` method (there is no rack to walk to) (game.gd:3726).
- `card` — the card's first "how" line contains "4 in the launcher" (MAG) and "every 2 s" (REFILL_T), i.e. the
  printed numbers are the constants (game.gd:3727; card text game.gd:62).
- If no rocket arrives within 10 s while behind: `result` = "FAIL: no rocket while behind" (game.gd:3733-3735).
- Otherwise `result` = "ok" or "FAIL" (game.gd:3731).

**Prints:** `LAB critter_reload {first_s, full_s, max, after_shot, behind_s, no_rack, card, result}`.

---

## critter_ui

**Run:** `--mode=critter_court --lab=critter_ui` (check_game.sh only).

**Setup** (game.gd:3742-3756): solo lab, `round_time = 999`. Host team 0; peers 960 "Mate" (team 0), 961
"Enemy" (team 1), 962 "Enemy2" (team 1), spawned at (6, 1, -2), (6, 1, 0), (6, 1, 2). The lab reads the
client-side widgets on the host: `ui` (cc_ui.gd), `_edge` (the Pen ring's glowing edge, game.gd:239, 2471-2472),
`arrow_target` (where the Pen arrow points, game.gd:240, 2443-2465). Failures accumulate in a list and are
reported at the end (game.gd:3763, 3848).

**Step 0** (t > 0.6) (game.gd:3765-3771): host → animal kind 4 (snail) with ticket, in the Pen at PEN +
(0, PEN_Y + 0.5, 0); mate → animal kind 0 (bee) with ticket at PEN + (1.0, …) (close, same team); enemy →
animal kind 2 (chicken) with ticket at PEN + (-2.5, …, 1.0) (far, enemy team).

**Step 1** (t > 0.5) (game.gd:3772-3791):
- `banner` — `ui.banner` must equal **"YOU'RE A SNAIL"** and `ui.banner_t > 0` (the banner is set when the form
  flips to an animal, cc_ui.gd:45-47, shown `BANNER_T = 2.4` s, cc_ui.gd:10; fed via `_ammo_alert`,
  game.gd:2706-2711). Failure: "banner '<text>'" (game.gd:3778-3779).
- `edge` — the glowing Pen edge is visible (game.gd:3775, 3780-3781).
- `arrow_on_enemy` — `arrow_target` is set and within **1.0 m** (horizontally) of the enemy animal: the arrow
  marks the nearest *enemy* animal in the Pen, not the nearby teammate (game.gd:3776-3777, 3782-3783; arrow
  logic game.gd:2451-2465).
- `animal_prompt` = `prompt_for(host)` recorded (game.gd:3784).
- Then the enemy is made human again and respawned on the court at (8, 1, 0), so only the teammate's animal is
  left in the Pen (game.gd:3785-3791).

**Step 2** (game.gd:3792-3812): with only a teammate animal in the Pen, Pete waddles in after `ALONE_T = 3.0` s
alone.
- When Pete appears: `pete_after` = the time he appeared (snapped 0.1); `arrow_on_pete` — `arrow_target` within
  **1.5 m** of Pete (with no enemy animal, the arrow marks Pete, game.gd:2463-2464). Failure: "arrow not on
  Pete" (game.gd:3793-3797).
- If Pete has not appeared by t > ALONE_T + 4.0 = 7.0 s: failure "no Pete" (game.gd:3809-3812).
- Then host and mate are made human again (tube 1, spare 1, no ticket, no cone) and respawned at (-6, 1, …)
  (game.gd:3798-3806).

**Step 3** (t > 0.5) (game.gd:3813-3835): human again —
- `human_arrow` must be false and `human_edge` false: no arrow, no glowing edge while human (game.gd:3815-3821).
- `pips` — `ui.loaded` (the widget's rocket count) must equal tube + spare (game.gd:3817, 3822-3823;
  cc_ui.gd:50). Failure: "pips <n>".
- `prompt` = `prompt_for(host)` (game.gd:3818-3819): must **not contain "rack"**, must be **<= 50 characters**,
  and `round_lines()` must be empty (game.gd:3824-3825; `prompt_for` returns the short key chips
  "= {slap} fire    {use} dive", plus "{grab} CATCH" when an enemy rocket is incoming, game.gd:3137-3152;
  `round_lines()` is always empty for this mode, game.gd:2138-2139). Failure: "prompt '<text>'".
- Overtime: force a dead-even buzzer — `turned = [0, 0]`, `round_left = 0.0`, `end_round([])` (game.gd:3826-3829).
  `end_round` turns a dead-even buzzer into NEXT HIT WINS: `cc_ot = true`, `round_left = OT_T = 20.0`
  (game.gd:768-778). `ot` — `cc_ot` is true, phase is "play" and `|round_left - 20.0| < 0.1` (game.gd:3830).
  Failure: "no overtime (…)" (game.gd:3831-3832).
- Then RED makes an animal: `turned[0] += 1` (game.gd:3833).

**Step 4** (t > 0.2) (game.gd:3836-3847):
- `ot_winner` — "RED" if `team_wins[0] == 1`: the next animal made decides the overtime round (the round ends
  for the team that made the animal, game.gd:754-759). Failure: "overtime didn't end on the next hit"
  (game.gd:3838-3843). `tw`, `lw`, `rn` recorded (game.gd:3839-3841).
- `result` = "ok" if the failure list is empty, else "FAIL: <joined failures>" (game.gd:3844).

**Prints:** `LAB critter_ui {banner, edge, arrow_on_enemy, animal_prompt, pete_after, arrow_on_pete,
human_arrow, human_edge, pips, prompt, ot, ot_winner, tw, lw, rn, result}` (the running `problems` list is
erased before the report, game.gd:3845; its contents are joined into `result`).

---

## critter_balance

**Run:** `--mode=critter_court --lab=critter_balance` (check_game.sh only). Tunables: `CC_BAL_N` (fights per
pair, default 4), `CC_BAL_ONLY` (one animal), `CC_LOG=1` (print every fight), `CC_TRACE` (per-0.25 s trace).

**Setup** (game.gd:3878-3895): solo lab, `round_time = 1e6` (game.gd:612-613). Host (team 0) and rival peer 970
("Rival", team 1) spawned in the Pen at PEN + (0, PEN_Y + 1, 0). The pair list is every unordered pair of the 8
animals (28 pairs), narrowed to the pairs containing `CC_BAL_ONLY` when set (game.gd:3889-3894; KINDS
animals.gd:11). Each pair is fought `CC_BAL_N` times (default `BAL_FIGHTS = 4`, game.gd:3873, 3972) — 112
fights by default.

**Each fight** (game.gd:3906-3928): random starting spots — random angle, 1.6-3.0 m from the Pen centre, on
opposite sides; the two animals swap sides every other fight (game.gd:3908-3912); clouds/webs/slime cleared;
`_pen_t` randomised to 0-20 s so fights start at any time of the shrinking-ring schedule (game.gd:3917); fresh
states; both animals get a ticket; knocked reset. Both fighters are driven by the Pen bot AI
(`bot_input` → `_pen_bot`, game.gd:3930-3931, 3174+). The ring radius in this lab is `BAL_R = 5.0`
(game.gd:146, 1852-1853, 1866) and shrinks per the normal schedule (game.gd:1854-1859), with the stalemate
acceleration (game.gd:1873).

**Fight end** (game.gd:3936-3975): a fight ends when one animal is out (fell in the mud, `mud_t > 0`) or at
t > BAL_MAX + 5 = 35 s. Winner: the animal that did not fall; both out or timeout → a draw (0.5 win each)
(game.gd:3946-3955). Wins/games/times are tallied per animal; a fight lasting over `BAL_MAX = 30.0` s is counted
as "long" (game.gd:3956-3958, 3874). With `CC_LOG=1` each fight is printed (game.gd:3968-3969).

**Report checks** (`_lab_balance_report`, game.gd:3978-4000):
- Win rate per animal = wins / games (percent, snapped 0.1). Tolerance = **max(0.12, 3 * 0.5 / sqrt(games))** —
  12 points or 3 standard errors of a 50/50 sample, whichever is larger (game.gd:3987-3989). A fight over fails
  when |rate - 0.5| > tol: "<animal> wins <n>%" (game.gd:3989). (The header comment: 4 a pair → ~22-78%,
  16 a pair → ~36-64%, game.gd:3868-3870.)
- Median fight time (middle of the sorted times) must be **6.0-15.0 s** (game.gd:3990-3994).
- **No fight over 30 s**: the "long" count must be 0 (game.gd:3995-3996).
- `result` = "ok" or "FAIL: <joined>" (game.gd:3999).

**Prints:** `LAB critter_balance {win_pct {animal: pct}, median_s, p90_s, max_s, fights, pairs {"a-b": [wins a,
wins b]}, result}` (game.gd:3997-4000).

---

## critter_match

**Run:** `--mode=critter_court --lab=critter_match` (check_game.sh only).

**Setup:** not a solo lab — a whole bot match with filler, cover, events, win checks and start protection.
`_team_goal()` returns **6** per team for `critter_match` (game.gd:480-488); `_balance` fills both teams to that
with filler bots (peers 940+, game.gd:491-531), so 12 players total (host + 11 bots). The host (peer 1) is
driven by `bot_input` every tick (game.gd:718-719). Court size from head count (`_size_for`, game.gd:283-286):
12 players → big court. The match is a best-of-3 with `ROUND_TIME = 75` s rounds, one half-time event per round
from 40 s (`EVENT_AT`, game.gd:4009, 4037-4048), and NEXT HIT WINS overtime (`OT_T = 20` s) on a dead-even
buzzer (game.gd:134, 768-778).

**Check** (`_lab_match_tick`, runs once when the match reaches phase "done", game.gd:3498-3529):
- Records: `players`, `rounds` (rounds played), `team_wins`, `round_s` (every round's length), `shots`,
  `catches`, `comebacks`, `repeat_rolls`, `events`, `pen_outs`, `petes`, `winner` (team name or "draw")
  (game.gd:3502-3505).
- Every round length must be within **[40.0, 95.5] s** — floor `MATCH_MIN_ROUND = 40.0` (game.gd:3493),
  ceiling `ROUND_TIME + OT_T + 0.5 = 95.5` (game.gd:3514-3515). Failure: "a round took <x> s (want 40-75)"
  (game.gd:3516). (Skipped when `Net.short_rounds` is set — the bots labs set it, the match labs do not.)
- `repeat_rolls` must be **0**: the animal roulette never repeats a player's last animal (game.gd:3523-3524;
  counted in `_roll`, game.gd:1288-1289). Failure: "the roulette repeated a player's last animal".
- `critter_match` only: **at least one comeback and at least one catch** in the match
  (`comebacks_total >= 1 and catches_total >= 1`, game.gd:3525-3526). Failure: "6 v 6 needs at least one
  comeback and one catch".
- `result` = "FAIL: <joined>" if any failure; no `result` key when it passes (game.gd:3527-3529).

**Prints:** `LAB critter_match {players, rounds, team_wins, round_s, shots, catches, comebacks, repeat_rolls,
events, pen_outs, petes, winner, result?}`.

## critter_match_2

**Run:** `--mode=critter_court --lab=critter_match_2` (check_game.sh only).

**Setup:** as `critter_match`, but `_team_goal()` falls through to **2** per team (game.gd:488; header comment
"1 player filled to 2 v 2", game.gd:40): host + 1 bot vs 2 bots, small court (4 players, game.gd:283-286).

**Checks** (same `_lab_match_tick`, game.gd:3498-3529), with the small-team rules:
- Every round length must be within **[4.0, 95.5] s** — floor 4.0 for `_2`/`_3` (game.gd:3514). Failure text is
  the same "a round took <x> s (want 40-75)" (game.gd:3516).
- The **average** round length must be **>= SMALL_MIN_AVG = 30.0 s** (game.gd:3494, 3519-3520). Failure:
  "rounds averaged <x> s (want 30-75)". (Comment: two ordinary quick rounds can average ~37 s, so the
  small-team floor is 30 s, game.gd:3518.)
- `repeat_rolls` must be 0 (game.gd:3523-3524). No comeback/catch requirement (that is `critter_match` only,
  game.gd:3525).

**Prints:** same keys as `critter_match`.

## critter_match_3

**Run:** `--mode=critter_court --lab=critter_match_3` (check_game.sh only).

**Setup:** as `critter_match_2`, but `_team_goal()` returns **3** per team (game.gd:484-485): 6 players, mid
court (game.gd:283-286).

**Checks:** identical to `critter_match_2` (round floor 4.0 s, average floor 30.0 s, no repeated roulette
rolls; game.gd:3514, 3519-3520, 3523-3524).

**Prints:** same keys as `critter_match`.

## critter_match_16

**Run:** `--mode=critter_court --lab=critter_match_16` (check_game.sh only).

**Setup:** `_team_goal()` returns **8** per team (game.gd:486-487): 16 players (the mode maximum), big court.
16 bots firing at once can clear a side early, so one short round is tolerated (game.gd:3508-3510;
docs/HANDOFF.md:106).

**Checks** (game.gd:3511-3524):
- Every round length must be within **[BIG_MIN_ROUND = 20.0, 95.5] s** (game.gd:3495, 3514-3515). Failure:
  "a round took <x> s (want 40-75)".
- The **average** round length must be **>= MATCH_MIN_ROUND = 40.0 s** (game.gd:3521-3522). Failure:
  "rounds averaged <x> s (want 40-75)".
- `repeat_rolls` must be 0 (game.gd:3523-3524).

**Prints:** same keys as `critter_match`.

---

## cc_procgen

**Run:** `--mode=critter_court --lab=cc_procgen` (check_game.sh; also in lab.sh's default list, lab.sh:86, 91).

**Setup** (game.gd:614-618, 4204-4205): solo lab, `round_time = 999`, **nothing built** — the lab runs in
`server_start` and validates the generator + validator in memory (no cover props are laid; solo labs skip
`_lay_cover`, game.gd:659-660). Seed count `n` = `CC_SEEDS` if set to a valid int, else **200** (game.gd:4213).

**Checks:**
1. **Court constants agree** (game.gd:4206-4212): procgen.gd's `SIZES[i]` must string-match game.gd's
   `size_of(i)` for i = 0..2 (procgen.gd:28-32 vs game.gd:92-96), and `EDGE_Z`, `GOLD_X`, `PEN`, `MUD_R` must
   match (procgen.gd:33-36 vs game.gd:97, 120, 130, 132). Failures: "procgen.gd SIZES[i] differs from game.gd",
   "procgen.gd court constants differ from game.gd".
2. **Classic set verdict (recorded, not pass/fail)** (game.gd:4229-4233): for each court size,
   `CcGen.check(classic(geom(i)), i)` plus `sight_of` go into `classic_check` (the classic set predates the
   validator, game.gd:4202-4203).
3. **The validator must reject bad sets** (game.gd:4234-4251), each mirrored, on the big court:
   - "spawn": the classic set plus a crate at (-8.25, cz) sitting on a spawn point;
   - "lane": a wall of 4 bushes at x = -12, z = -10, -8, -6, -4 (yaw PI/2), mirrored — a hedge across a lane;
   - "symmetry": the classic set with item 5 replaced by a chair at (9.0, cz) — lopsided.
   Each rejection verdict must **begin with** the expected word ("spawn"/"lane"/"symmetry"); otherwise failure
   "the validator let a bad set through (<kind>): '<verdict>'". The verdicts are recorded in `rejects`.
   (`check()` itself, procgen.gd:281-343, verifies: even piece count; exact mirror halves by footprint hash;
   pieces inside the court; nothing within `MUD_R + 1.5` of the Pen; every spawn point for team sizes
   1..TEAM_MAX with ±0.6 m jitter free; goldens free; comeback landing free; spawns/golds/landing connected (no
   "cut off"); no sealed cells; mirrored walking distances equal; three lanes per half passable from net to
   baseline.)
4. **The sweep** (game.gd:4252-4288): seeds 1..n × 3 court sizes × rounds 1-3, through `CcGen.generate` +
   `CcGen.check`:
   - **Determinism**: round 1 of every seed and court is generated twice; the two `Seeded.layout_hash` values
     (md5 of the canonical layout, seeded.gd:99-102) must be equal, else the seed is "nondeterministic"
     (game.gd:4262-4263).
   - Fallback sets (`fallback: true`, game.gd:4265-4267; generate falls back to the classic set after
     `TRIES = 30` attempts, procgen.gd:160-172) are counted and skipped from validation.
   - Every non-fallback set must pass `check()` (verdict ""), else it is "invalid" with seed/size/round and the
     verdict (game.gd:4268-4271).
   - **Exact mirroring** (the lab's own check, game.gd:4272-4279): for each half item h, the mirrored item at
     `half.size() + h` must have x = -x, z = z, same kind, yaw = -yaw; else "not mirrored".
   - Recorded stats: tries histogram, reroll reasons (`why`), distinct layout hashes, pieces per half, kind
     histogram, and per-court `sight` — the share of RED-spawn → BLUE-spawn sight lines (4-player teams) the
     cover leaves open (procgen.gd:346-358).
5. **Seed 0 is the classic set** (game.gd:4306-4307): `CcGen.generate(0, 1, 2).items` must equal
   `CcGen.classic(geom(2))`. Failure: "seed 0 isn't the classic set".

**Fail thresholds** (game.gd:4308-4315):
- any nondeterministic seed (first 5 listed);
- any invalid set (first 4 listed);
- fallbacks **> sets / 50** (i.e. more than 2%): "<n> fallbacks to the classic set (max 2%)";
- distinct hashes **< (sets - falls) * 9 / 10** (at least 90% distinct): "only <n> distinct sets".

**Prints:** `LAB cc_procgen {classic_check, rejects, seeds, sets, fallbacks, first_try ("N%"), mean_tries,
rerolls, distinct, pieces_per_half, kinds, enemy_line_seen [per court], ms_per_set, slowest_ms ("x.x (seed n)"),
FAIL?}` (game.gd:4233, 4251, 4294-4305, 4316-4318).

---

## cc_seed_net

**Run:** `--mode=critter_court --lab=cc_seed_net` (check_game.sh; also in lab.sh's default list, lab.sh:86, 91).
The lab spawns its own child processes; it needs a real multiplayer host.

**Setup** (game.gd:4321-4326): not a solo lab — the host plays a real match. `cc_seed_net` is in `SEED_LABS`
(game.gd:87), so the host picks a **random generated seed 1..999999** (`LevelSeed.pick` → `Seeded.random_seed()`,
level_seed.gd:43-48, 65-75; a forced seed via `--critter-seed=` / `CRITTER_SEED` / `--level-seed=` /
`LEVEL_SEED` wins, level_seed.gd:79-95). The seed is sent to every peer (`_c_seed`, game.gd:325, 329-331, 555).

**Flow** (`_lab_seed_tick`, game.gd:4328-4394):
- At t > 1.0 with no children yet: spawn client 0 as a child process:
  `godot --headless --fixed-fps 60 --log-file user://lab_ccseed0<tag>.log [--path <project> in the editor] --
  --join=127.0.0.1 --port=<host port> --name=Seed0 --lab=cc_seed_client` (game.gd:4332-4341; `<tag>` =
  `Wallet.lab_tag()` = "_lab_<port>" in labs, wallet.gd:30-38).
- 10 s after the first client reports (`rep.size() >= 1` and t > t1 + 10.0): spawn the **late joiner** client 1
  the same way (`Seed1`) (game.gd:4332, 4342-4343).
- Wait until both clients reported (`rep.size() >= 2`) or t >= 200 s (game.gd:4346-4347); then kill the
  children (game.gd:4351-4353).

**Client side** (`--lab=cc_seed_client`, `_seed_client_tick`, game.gd:4403-4422): once the seed arrived, a
round's cover is in (`_cl_round >= 1`, `_cl_size >= 0` from the state sync, game.gd:2222, 2227-2231) and every
cover prop exists (`props.size() >= want.size()`, game.gd:4416-4418), it reports once via RPC
`_lab_seed_rep` (game.gd:4397-4400): the seed it got, the round and court size it sees, the
`Seeded.layout_hash` of the set it regenerates from (seed, round, size), the **first-seen (x, z)** of every
cover prop by its "cc" index, and its Tab card's "team" string (the chip).

**Host checks** (game.gd:4354-4389):
- `level_seed > 0` — the host must have played a generated set, not the classic one. Failure: "the host played
  the classic set (want a generated one)" (game.gd:4355-4356).
- Both clients reported. Failure: "only <n> of 2 clients reported" (game.gd:4357-4358).
- Per client:
  - the seed it got equals the host's seed (game.gd:4363-4364);
  - the hash it reported equals the hash the host recomputes from the client's (seed, round, size) — the
    client's generator produced the same set (game.gd:4365-4367);
  - if the client's round and size equal the host's current round/size, its hash must equal the host's actual
    laid-cover hash (game.gd:4368-4369);
  - the number of cover props it saw equals the set's item count (game.gd:4373-4375);
  - every prop's first-seen position is within tolerance of the set's (x, z): **0.35 m** for the first client to
    report, **1.5 m** for the second (the late joiner — bots may have shoved props) (game.gd:4370-4371,
    4376-4383);
  - its Tab chip contains `court_name()` ("Court <seed>", game.gd:350-352) (game.gd:4384-4385).
- Neither client's log file may contain "SCRIPT ERROR" (game.gd:4386-4389).

**Prints:** `LAB cc_seed_net {seed, round, size, set (first 8 chars of the host's cover hash), pieces, clients,
late_join_at_s, max_off_m {client: max deviation}, FAIL? (first 8 failures)}` (game.gd:4390-4394).

---

## critter_court_settings

**Run:** `--mode=critter_court --lab=critter_court_settings` — **only via check_game.sh** (it is in `META.labs`,
game.gd:78, but not in lab.sh). The generic round-settings lab is started by round_mode when the lab name equals
`<mode id>_settings` (scripts/modes/round_mode.gd:444-447). (The other settings-lab runner,
scripts/mode_settings_lab.gd, does **not** handle this lab: its `LABS` table has no `critter_court_settings`
entry, mode_settings_lab.gd:13-27, 38-39.)

**Setup:** the mode's pre-match settings rows (game.gd:72-76): `level`, `rounds`, `bots` (shared rows,
scripts/prematch_settings.gd:40-44). The lab (scripts/modes/round_settings_lab.gd) starts after 0.5 s
(round_settings_lab.gd:30-38), records the rows (line 65), and runs the checks below; each `_check` records
`m[what] = ok/got` and appends "<what> (got <got>)" to the failure list on a miss (lines 53-56).

**Checks — `rounds` row** (round_settings_lab.gd:66-67, 95-121):
- `rounds_default` — `round_count() == 3` (the schema default) (line 96; round_mode.gd:398-400).
- Simulates the state after round 2 of a best-of-3: `round_n = 2`, `round_wins = {1: 2}`, `team_wins = [2, 0]`,
  `sudden_death = false` (lines 97-103).
- `best_of_3_decided` — with rounds = 3, `_match_decided()` is true (Teams: `team_wins.max() = 2 >=
  wins_needed() = 3/2 + 1 = 2`) (lines 104-105; round_mode.gd:404-405, 548-555).
- `best_of_5_goes_on` — with rounds = 5, the match is **not** decided (wins_needed = 3 > 2) (lines 106-107).
- `hud_of_5` — if the HUD has a line starting with "ROUND " (this mode has one: round_mode.gd:638), it must
  contain "of 5" (lines 108-110).
- `one_round_decided` — with rounds = 1 and state round 1 / one win (`round_n = 1`, `round_wins = {1: 1}`,
  `team_wins = [1, 0]`), the match **is** decided (wins_needed = 1) (lines 111-115).
- `best_of_3_goes_on_after_1` — back at rounds = 3 with one win, **not** decided (lines 116-117).
- The original match state is restored (lines 118-121).

**Checks — `level` row** (round_settings_lab.gd:71-73, 87-92, 153-159):
- The lab puts `level = 4242` (SEED) into the pre-match store, then reloads the mode the way the pre-match does
  (`prematch.switching = true`, `request_mode`, lines 87-92). After the reload: `level_seed_4242` — the new
  mode's `level_seed` property equals **4242** (lines 153-159). The mode reads the row through
  `level_seed_for` → `setting("level")` (game.gd:324; round_mode.gd:411-415; mode.gd:107-111).

**Not checked by this lab:** the `bots` row is declared (game.gd:75) but the generic lab has no code for it
(round_settings_lab.gd handles only `rounds`, `it`, `level`, `difficulty`, `round_time`, lines 66-83). The
`it` / `difficulty` / `round_time` rows are not declared by this mode, so those checks are skipped.

**Prints:** `LAB critter_court_settings {rows, rounds_default, best_of_3_decided, best_of_5_goes_on, hud_of_5,
one_round_decided, best_of_3_goes_on_after_1, level_seed_4242, reloaded, ok, FAIL?}` (round_settings_lab.gd:
63-121, 147-173; `ok` = no failures, `FAIL` = the failure list).

---

## bots_critter_court

**Run:** `./lab.sh bots_critter_court` → `--mode=critter_court --lab=bots_critter_court` (lab.sh:9 maps
`bots_*` to the mode by suffix; command at lab.sh:93, 240 s timeout).

**Setup** (scripts/bots_lab.gd:2-7; scripts/game.gd:94-95, 118-121): the host (peer 1) plays alone and stays
idle; `Net.short_rounds = true`, which clamps `round_time` to at most **12 s** (round_mode.gd:307-309) and means
no pre-match screen (prematch.gd:121-125). Bots are ON (`Bots.on()`, bots.gd:56-66). critter_court is a NATIVE filler
game (bots.gd:30), so the generic filler does not run (bots.gd:104); the mode's own `_balance` fills the teams
(it checks `Bots.on()`, game.gd:491-493) to `_team_goal() = 2` per team (game.gd:480-488): host + 1 bot vs
2 bots, driven by `bot_input` (game.gd:715-717).

**Checks** (scripts/bots_lab.gd:78-99):
- `bots_max > 0` — at least one bot body (a player not in `Net.players`) appeared (lines 36-42, 83, 90-91).
  Failure: "no bots".
- `moved_m >= 1.5` — at least one bot moved at least **1.5 m** horizontally from where it stood at t = 4 s
  (lines 63-70, 88, 92-93). Failure: "bots didn't move (<x> m)".
- `ended_s` — the match reached the "results" state within **END_BY = 225 s** (lines 15, 71-75, 94-95;
  critter_court is not in `LONG_OK`, line 14). Failure: "the match didn't end in 225 s".

**Prints:** `LAB bots_critter_court {setting, mode, bots_max, moved_m, fillers (generic-filler count; 0 for a
NATIVE game), ended_s, FAIL?}` (lines 29-30, 83-98).

## bots_off_critter_court

**Run:** `./lab.sh bots_off_critter_court` → `--mode=critter_court --lab=bots_off_critter_court` (lab.sh:8 maps
`bots_off_*` to the mode; command at lab.sh:93).

**Setup:** as above but BOTS OFF: `Bots.on()` is false for `bots_off*` labs (bots.gd:64-65), so the mode's
`_balance` adds no filler (game.gd:492-493) and the generic filler does not run (NATIVE, bots.gd:104).

**Check** (scripts/bots_lab.gd:59-62, 84-86): **no bot body ever appears within 25 s** (`bots_max` must be 0).
Failure: "bots appeared with BOTS OFF (<n>)".

**Prints:** `LAB bots_off_critter_court {setting, mode, bots_max, FAIL?}` (lines 29-30, 83-86, 98).

---

## Also run against this mode (generic, not in META.labs)

- **smoke** — check_game.sh runs `--lab=smoke` before the mode's own labs (check_game.sh:44-53). Generic
  round_mode lab: spawns 3 filler bots (peers 900-902) and drives them plus the host with `bot_input`
  (round_mode.gd:310-311, 685-700); prints `LAB smoke {winners, t, results_chars}` when the best-of-3 ends, or
  `LAB smoke FAIL: the match never ended (<t> s)` after `(round_count() + 1) * (round_time + COUNTDOWN + POST)
  + OVERTIME_MAX + 30.0` seconds (round_mode.gd:701-713). For FFA it also checks 1 or 2 winners; critter_court
  is Teams, so that check does not apply (round_mode.gd:704-705).