# SmuckoDome review 3: the game-feel merges

Dec 8, 2026 · external design review (another model)

## Summary

Nothing found will break a game night, and the party modes look unchanged. Three things are worth fixing before v0.27.0 because players will notice them in the first session.

This review read master at commit `14d9d8d`. Nothing was run. Paintball's client code and the parkour step in `player.gd` were only partly read; each section says where.

| # | Area | Finding | Severity |
| --- | --- | --- | --- |
| 1 | Shooters | The client and the server roll hip-fire spread separately, so your own tracer and predicted marker show a different shot from the one the server fired | Minor, but it is the desync this work set out to avoid |
| 2 | Movement | The crisp controller cancels forces on a moving player: the ADRENAL SHOT perk drops to about a quarter of its effect and the stink cloud no longer slows anyone | Minor, a paid perk stops working |
| 3 | Climbing | The generator's "great player" limits are stale: a sprint jump is now about 6.7 m against a 5.5 m limit, so dead ends may reach exits | Minor, makes the tower easier |
| 4 | Shooters | A predicted hit marker plays its whole 0.28 s before the 0.35 s cancel arrives | Minor |
| 5 | Shooters | A sprint tap skips the last 25 to 35% of every reload | Exploit, minor (or a feature to confirm) |
| 6 | Shooters | Recoil exists only on the client | Exploit, modified client |
| 7 | Shooters | While downed, your own gun is predicted as the gun you had, not the loaner P9 | Minor, needs one check |

## 1a. Shooter feel: Deadline and paintball

The server keeps authority over fire rate, magazines, aim-down-sights spread and reloads, and a shot cannot be drawn twice on a real client. The gaps are in what the shooter is shown and in two things the server does not check.

Deadline's client and server paths were read in full. In paintball only the server fire and refusal code was read.

### Findings, ranked

**1. The client and the server roll spread separately.** Severity: minor, but visible on every hip-fire burst. Confidence: high.

- Where: `_wobble` in `games/deadline/game.gd:2038` uses unseeded `randf()`. The client calls it for its own ray and tracer (`_gf_shoot`, `:6444`), and the server calls it again for the real shot. Paintball draws the shooter's own ball locally and flies the server's copy unseen.
- Scenario: firing from the hip while moving, the cone is up to about 3 degrees. The tracer on your screen goes through a zombie's head and the tick plays, while the server's shot went 0.5 m wide. In paintball you watch your ball hit a player and the splat appears on the wall behind them.
- Aimed down sights the Deadline cone is zero, so both agree.
- Fix: seed the spread for each shot from the peer id and the shot count. Both sides already keep that count (`s.fired` and the local shot number), so the client and the server roll the same deviation.

**2. A wrong predicted marker is never really cancelled.** Severity: minor.

- Where: `scripts/feel/hitmarker.gd`: `confirm_window` is 0.35 s and neither mode changes it, while a hit marker draws for 0.28 s.
- Scenario: the client's ray hits and the server's does not. The marker and its tick play to the end, and the cancel arrives after it has faded. Only a refused shot cancels early.
- Fix: set the window to the round trip plus about 80 ms, and draw a predicted marker thinner until the server confirms it. Finding 1's fix removes most wrong predictions.

**3. A sprint tap skips the rest of a reload.** Severity: exploit, minor, or a feature to confirm.

- Where: rounds count at the "in" stage, 65 to 80% of the reload (`_reload_tick`, `:1379`). `_cancel_reload` (`:1315`) clears the timer with no cost, and starting a sprint calls it (`_sprint_tick`, `:1288`).
- Scenario: reload, tap sprint the moment the rounds land, release. The only cost is the raise time of 0.15 to 0.3 s. A 3 s reload becomes about 2.2 s, every time, with no downside.
- This is the classic reload cancel from the games this copies. If it is not wanted: on a cancel after "in", hold `s.cd` for the smaller of the time left and 0.4 s.

**4. Recoil is enforced nowhere.** Severity: exploit, needs a modified client.

- Where: `scripts/feel/recoil.gd` moves the client's camera and the server fires along whatever camera ray arrives.
- Scenario: a client that never applies the kick has a recoil-free gun. Spread and bloom are still the server's.
- Fix: none worth doing in Godot. In the Unity port, apply the pattern on the server and show it on the client.

**5. Downed, the client predicts with the wrong gun.** Severity: minor. Confidence: medium, check it once.

- Where: `_gun_local` takes the weapon name from the synced slot code (`:6305`) and for a downed player only swaps the cooldown and the shot kind (`:6405-6407`). The server fires the loaner P9 (`_down_tick`, `:3795`).
- Scenario: you go down holding the LMG. Your own shots play the LMG's sound and recoil and a predicted reload uses the LMG's time, while everyone else hears a pistol.
- Fix: when the state is DOWN, predict with `P9 PISTOL` throughout.

**6. First pull at arm's length can go silent.** Severity: minor.

- Where: the client decides "shove or shoot" from zombies as it draws them (`_gf_melee_near`, `:6574`); the server decides from where they are now (`_melee_target`, `:1528`).
- Scenario: a zombie steps into reach during your ping. The client shoved and the server shot, so the shot arrives as a late tracer with no sound; or the reverse, and a drawn shot is cut.
- Fix: give the client's check the same 0.1 s plus ping lead the hit test already uses.

**7. A refill during a burst is seen late.** Severity: minor.

- Where: `_gf_reconcile` (`:6508-6511`) only lowers the predicted magazine while you are firing.
- Scenario: a SUPPLY ORDER fills the gun mid-spray. The client runs dry on its old count, clicks and starts a reload it then abandons, while the server keeps firing silent late shots.
- Fix: take the server's magazine whenever it is higher by more than the shots in flight.

### Looked fine

- **Drawn twice.** On a dedicated server `_fx_skip` never sends the shooter its own sound or tracer, and `_c_fired` is ignored unless its count is ahead of the client's.
- **Never cut.** Every trigger-up and every refusal carries the server's total, and `refuse_at` renumbers the client's shots to it, so the two counts cannot drift for longer than one burst. A cut that arrives after the next pull leaves that pull alone, because shots newer than the release are kept. At pings near 200 ms with very fast tapping the release matched can be the wrong one; not a concern on a home server.
- **Fire rate and spread.** Cooldown, raise time, the buffer and the aim-down-sights blend (`ads_k`) are all computed on the server from input bits. Movement and air spread use the server's velocity. The cooldown is shared between slots, so swapping does not beat it.
- **Timer drift.** TRIGGER TONIC and QUICKDRAW RYE are mirrored from the synced perk list. An upgrade, a box weapon or a swap changes the slot code, which resets the predicted gun to the server's numbers. A late joiner starts empty and takes the first state.
- **Sprint mask.** `button_mask`, `mods` and `face_aim` are set on the body each tick and cleared in the downed and benched states. Bodies are rebuilt on every mode load, so nothing carries into another mode.

## 1b. Movement and camera profiles

Party movement is unchanged on the paths read, and the profile cannot go stale. The crisp controller's one real flaw is that it overwrites any velocity it did not create.

### Findings, ranked

**1. Forces on a moving player are cancelled.** Severity: minor, but a paid perk stops working. Confidence: high.

- Where: `_crisp_push` in `scripts/entities/player.gd:972-983` sets the ground velocity to the profile's target every tick. Anything a mode adds with `apply_central_force` is removed on the next tick.
- Scenario A: ADRENAL SHOT pushes a sprinting player with 9 m/s² (`games/deadline/game.gd:1228-1230`). Under the old spring that settled at about +0.64 m/s. Now it adds about +0.15 m/s, one tick's worth.
- Scenario B: the MICROWAVED FISH cloud drags on players inside it (`:2832`). The controller re-accelerates at 48 m/s², so nobody slows down.
- Scenario C: a teammate's cone weapon no longer shoves a moving player (`:1677`).
- Fix: express these as speed changes, not forces. Give the perk `mods.speed` of about 1.1 while sprinting and the cloud about 0.8. That works under both controllers.

**2. A knock is turned into speed along the stick.** Severity: minor.

- Where: the same function, `nv = want.normalized() * s` (`:977-979`), where `s` is the current speed whatever caused it.
- Scenario: a blast throws a running player backwards at 8 m/s without knocking them down. On the next tick that 8 m/s points the way the stick does. It bleeds off in about 0.1 s, so the result is a short forward lurch of under a metre, where the old body was pushed back.
- Fix: only redirect speed up to the profile's target; leave any excess pointing where the hit sent it and let it decay.

**3. A standing shooter is hard to move.** Severity: minor, a behaviour change to be aware of.

- Where: with no stick and more than 0.3 m/s of drift, the controller brakes at walk speed per `t_stop`, which is 60 m/s² for the shooter profile.
- Scenario: body-pushing a still player in paintball barely moves them. Shoves that knock down are unaffected.

### Looked fine

- **Party is unchanged.** Party has `t_full` of 0, so `crisp` is false and every branch falls through to the old spring expression with the same 5.5, 1.45 and 14. The strafe scaling and the fast turn only apply to profiles that set them. Carry speed and `mods` multiply the same way as before. The carry, vehicle and knock-down code was not changed by this merge.
- **Slippery ground and paintball's slide.** Crisp control switches off on slippery ground and whenever a mode sets a grip mod below 1, so the slide still coasts.
- **Stale profile.** `Profiles.move(game.mode)` and `Profiles.cam(game.mode)` are read from the current mode every tick and frame. Nothing is cached, so a mode switch, a late join, practice and the pre-match screen all get the right one.
- **Friction while moving.** A knock-down goes to the branch that restores friction. Standing on a moving body uses velocity relative to it. On a slope the controller sets horizontal speed each tick and friction returns below 0.3 m/s with no stick.
- **Camera.** `reset_for` clears zoom, the lead and the spectate target on every mode load. Both shooters set zoom to 0 when the player is not up, so aiming through a death does not stick.

## 1c. Climbing: Floor Is Lava

The climb table itself is careful about height: the catch stays at 0.95 m over centre, so the 3.4 m walls and teaser shelves remain out of reach from a jump. The problem is sideways and from climbs, where the generator's idea of a great player is now too small.

Only the climb table, the ground step and `reach.gd` were read. The mantle and climb state code in `_parkour_step` was not, so the "stuck" questions are answered only in part.

### Findings, ranked

**1. The generator's upper limits are stale.** Severity: minor, makes the tower easier and may open shortcuts. Confidence: the arithmetic is from the constants; nothing was run.

- Where: `best()` in `scripts/procgen/reach.gd:66-84` is the rule that proves a decoy leads nowhere. `theory()` (`:25-44`) still computes from `Player.SPEED` and `Player.SPRINT`, the party values.
- Flat jumps: the jump stays in the air about 0.81 s. At the old 8.0 m/s sprint that measured 6.15 m. At 8.5 m/s it is about 6.7 m, and the wider catch adds up to 0.95 m more for a ledge at hand height. `best()` allows 5.5 m.
- Off the top of a climb: `best()` allows a surface 1.0 m up (`off_up`). A 1.5 m lunge plus hands 0.95 m over centre reaches well past that.
- Climb to climb: `best()` allows a 1.8 m hop. The side leap leaves at 5.0 m/s along the wall and stays up about 0.55 s, which is about 2.7 m before any air steering.
- Scenario: a decoy shelf 6.5 m from an exit rim passed the check as a dead end. A sprint jump now reaches the rim, and the floor has a route the designer did not intend.
- Fix: steps 1 and 2 of the generator changes in Part 2.

**2. The safe table is unchanged while bots move faster.** Severity: minor, check the labs.

- Where: `safe()` (`:47-62`) was calibrated on routes climbed at party speed.
- The routes lab reported 22 of 22 after the climbing merge. Confirm it was run again after the movement merge, since 6.0 m/s walking changes every bot jump.

**3. The running-jump bonus now starts while walking.** Severity: minor.

- Where: `_jump` in `player.gd` scales `PK_JUMP_RUN` by speed above the party walk of 5.5 m/s. Platformer walk is 6.0, so a walking jump already gets part of the sprint bonus.
- Fix: scale from the profile's walk to its sprint.

### Looked fine

- **Height.** `catch_up` is 0.95 with a comment and a lab (`no_34_sprint`) pinning the 3.4 m limit: 0.85 + 1.52 + 0.95 is 3.32 m.
- **Knock-down mid-climb.** The knocked branch of the server step calls `_parkour_off()` and restores friction.
- **Frictionless while falling.** It needs a fall faster than 2 m/s. With no stick held on the ground the crisp controller brakes regardless, so a body cannot stay sliding.

### Not checked

- Being grabbed by another player mid-mantle, and a round ending mid-mantle. Bodies are rebuilt on a mode load, so the second cannot outlive the match.

## Part 2. Tower design

Build every link from three fixed moves, forbid the distances in between, and let the lava's speed carry the difficulty. Easier climbing is fine as long as the clock is tighter.

### 1. The three gap lengths

The limits these come from, worked out from the constants and not yet measured: the jump rises 1.48 m and lasts about 0.81 s; a sprint jump covers about 6.7 m flat and a walking jump about 4.6 m; hands catch a ledge up to 0.95 m above the body's centre and 0.95 m out. Run `lava_jump_feel` to replace these with measured values, then set each design length at about three quarters of the measured limit. That margin is what keeps a 60 ms connection from turning a designed jump into a coin flip.

| Move | Gap, edge to edge | Lands on feet up to | Catches by hand up to | Needs |
| --- | --- | --- | --- | --- |
| Short: standing jump | 2.5 m | +1.0 m | +2.2 m | Nothing |
| Long: running jump | 5.0 m | +0.5 m | +1.5 m | 3 m of runway before the edge |
| Lunge: between climbs | 1.5 m up, or 2.0 m sideways | n/a | The next climb | A climb on both sides |

Two rules make the grid readable at speed:

- **No gaps between 3.0 and 4.5 m.** A gap is either clearly a hop or clearly a sprint jump.
- **Every drop counts as its flat length.** Do not shorten or stretch a gap because the landing is lower; the extra air time is the player's margin.

### 2. Changes to `reach.gd` and the floor generator

1. **Read the real numbers.** Make `theory()` take speeds from the platformer row of `scripts/feel/profiles.gd` and reaches from `scripts/feel/climb.gd`, and add the lunge and side leap to it.
2. **Rebuild `best()` from measurement.** Set its flat jump, `off_up` and `hop` from `lava_jump_feel` and the climbing lab results, plus 5%. This is the table that proves decoys are dead ends, so it must never be smaller than what a player can do.
3. **Add a third table, `designed()`.** It holds the three moves above with a tolerance of 0.25 m. The generator may only create a link whose gap and rise match one of them, and it rejects any pair of surfaces in the forbidden band.
4. **Tag every link** with its move (short, long, lunge, climb, mantle) when the graph is built.
5. **Require two routes per floor.** A safe route using only short jumps, climbs and mantles, and a fast route with at least two long jumps or lunges that is at least 30% quicker by estimated time. Regenerate the floor if either is missing.
6. **Extend the labs.** The routes lab climbs the safe route with the normal bot and the fast route with a bot that sprints. The decoy lab asserts no exit is reachable from a decoy under the new `best()`.

### 3. Keeping the tower hard

The owner's last playtest found it too easy before climbing got easier. Raise the pressure, not the awkwardness:

- **Tie the lava to the routes.** Set the rise rate per floor from the route times: the safe route should clear with about 15% to spare and the fast route with about 40%. A player who hesitates on the safe route gets burned; a player who commits to the fast one earns breathing room.
- **Take the safe route away as the tower climbs.** Floors 1 and 2 have a fully safe route. From the middle floors the safe route includes one long jump. The top floors have no route without two.
- **Make landings smaller, not gaps longer.** A long jump onto a 1 m perch with no runway beyond it is harder than a longer jump onto a wide floor, and it stays readable.
- **Use things that change.** Planks that drop a second after you land, ropes that burn through once the lava is near, platforms that move on a fixed beat. Each one is a timing test the new movement makes fair.
- **Let the other players be the hazard.** Narrow the fast route so only one body fits at a time. Twelve people racing for one beam is harder than any gap.
- **Keep the catch generous.** Do not claw difficulty back by shrinking catch windows or adding landing stun. That returns the mode to feeling stiff, which is what this work fixed.
