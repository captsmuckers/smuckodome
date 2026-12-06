# Bots that play

Goal (owner, 2026-12-05): you can playtest every game alone. Bots pursue the objective with the mode's
own mechanics, cover every role, are beatable but not braindead, and a bots-only match feels like a match.

## How bots are driven
- **Networked bots** (`--bot` clients, and the server-side bots the "Bots: on" toggle adds: any
  `Net.players` entry with `"bot": true`): every tick the server calls `mode.bot_input(pid, t)` and uses
  the result as that player's input (`scripts/spectator.gd` `drive_net_bots`). Same input format as a
  person (`m`, `a`, `b`); bots without `"r"` use the old hold-to-carry grabs and instant throws.
  A mode without `bot_input()` leaves `--bot` clients on random client-side inputs (`game.gd`), which is
  what Tug, Elevator, Bridge, Fire Wars and Siege had before 2026-12-05.
- **Self-driven modes** (`lunch`, `ltw`, `tltw`: `Spectator.SELF_DRIVEN`): the mode's own AI fills
  every empty slot with a bot body and plays any `Net.is_bot` peer too.
- **Shared helpers**: `scripts/bot_brain.gd`
  - `skill(pid)` 0.35..1.0, fixed per bot (or `Net.players[pid].skill` if something sets it);
    `reaction(pid)`, `aim_error(pid, worst)`;
  - `mem(mode, pid)`: per-bot memory that lives with the mode;
  - `driven(mode, bodies)`: which of these bodies bots drive (roles go to bots, never to people);
  - `steer(mode, p, to)`: a move stick with stuck handling (sidestep, hop, then the mode's UNSTUCK);
  - `press(mem, bit, want)`: button edges.
- Bots don't read what a player couldn't see: no hidden roles, no "which switch is wired wrong".
  Known exception: paintball bots head for the nearest enemy even out of sight (they only shoot what
  they see).
- Net play: everything runs on the server; bots press world buttons through `buttons.press` (the same
  reach / sight / team / cooldown checks as a click), throw with `player.throw_at`.

## Audit (2026-12-05)
Run with `tools/bot_match.sh MODE 4` (a headless server + 4 `--bot` clients over ENet, the match to the
end) on the code before this pass, plus the code and the existing labs.

| Mode | Bots before | What they did | Quality before | Now | Gaps left |
|---|---|---|---|---|---|
| Tug of War | none | random wandering (client-side); a 4-bot match ended in 59 s on the clock coin | none | grab the rope, lean back, heave on the drum beat (timing by skill, missed beats), tape it home when ahead, one skirmisher a side throws water balloons at enemies on the rope | decent | balloons are thrown from range at whoever is on the rope; nobody rips tape on purpose |
| Elevator of Doom | lab-only balancing bots | random: everyone off at floor 10 in 20 s | none | riders lean against the tilt, dodge cracked / trap / hot tiles (after a reaction time), hop the low beam, pick fights near the edge; hecklers pie riders (2 hits = back on) and press DOOM buttons | decent | fights are simple (walk in, slap outward) |
| Duct Tape Bridge | lab-only brain | random; 0-0 draw after 4 min | none | the lab brain (fetch, tape a 2/4-piece bridge, haul grill + cooler), plus a raider who rips a piece off the other bridge while the wall is down and runs home; lone walkers use a taped strip, not the gap between strips | dumb -> decent | carrying the grill over a 0.5 m plank still drops it into the drain a lot |
| Fire Wars | lab-only brain | random; a house burned down in 57 s | none | the lab brain (hoses per burning room, crate, lobs, hose enemies at the fence) with skill-scaled aim, plus a cat runner who lobs cats into the basket | decent | a team that falls behind snowballs (fires keep its bots on hoses) |
| Neighbor Siege | lab-only scripted (teleports) | nothing: a draw | none | everyone builds the hut in BUILD (carry pieces, Use), a gunner mans the catapult (walks to MAN IT) and steers the ring onto their tower with skill-based error, one shopper buys upgrades then shots, BRACE when half the hut is gone, sharp builders step under enemy shots and catch them (and dodge specials) | decent | nobody loads special ammo by hand (bought shots drop into the bucket anyway) |
| Paintball | yes (pb_bots.gd) | 2-1 match, cover, reloads, refills, heckle | good | + per-bot reaction and aim error by skill | good | chases enemies it can't see |
| Lunch Wars | yes (self-driven) | push lanes, break walls, steal, items, pings | good | unchanged | good | BRI (healer) bots weak (see HANDOFF) |
| Tower Wars (FFA / Teams) | yes (self-driven) | mazes, sends, races, HOA | good | unchanged | good | |
| Big Rick | yes | feed Rick, keg jobs, throws | decent | unchanged | decent | 4 bots lost (25% awake): tuned to win ~half |
| Bucket Brigade | yes | fetch, fill, pour, raid, steal | good | unchanged | good | |
| Yoga Ball Sumo | yes | chase + push outward, brace at the edge, hop the sprinkler, pies when out | decent | unchanged | decent | |
| Cookout Line | yes | build burgers in order, serve | decent | unchanged | decent | slow with big teams |
| Critter Court | yes | animal roles, pen, comebacks, catches | decent | unchanged | decent | 4-bot match 1-0 in 5 min (long rounds) |
| Driveway Avalanche | yes | IT throws junk, climbers climb and tag | good | unchanged | good | |
| Driveway Hockey | yes (+ filler to 2v2) | skate, pass, shoot, goalie | decent | unchanged | decent | 6-1 goals in one 4-bot match |
| Fuse Box | yes | random safe pick after a think (no peeking) | good | unchanged | good | (a chance game) |
| Lawn Chairs | yes | ring walk, grab chairs, drag sitters off | decent | + react to SIT after a reaction time; sloppy bots sometimes bite on a fake stop | decent | |
| Mow Your Stripes | yes | mow, spread out, ram | good | unchanged | good | |
| Patio Panic | yes | react to calls, nearest safe board, bump | decent | + reaction and panic picks by skill | decent | |
| Sprinkler Jump | yes | time jumps, duck the high arm, shove | decent | + jump timing error by skill | decent | |
| Yard Sale | yes | grab, haul, steal | decent | unchanged | decent | |
| Just a Lamp | yes | props hide by a cluster and lock; hunters guessed (a random score with a hidden nudge toward real props), ~30 wrong grabs a round, never threw a ball | dumb | hunters hear taunts / scrapes / squeaks at a spot off by 1-3 m (skill, distance, walls; some missed), see disguised props moving in plain view, remember the classic house only, probe lukewarm suspects with tennis balls, grab only hot ones, sweep the rooms; props move on to another cluster after their own taunt when no hunter is within 15 m, lock where they are when one comes in sight, sloppy ones sometimes bolt | decent | many wrong grabs when found props pile in as helpers |
| Grandma's Nap | yes | kids froze for any stir anywhere (12 players: 2 cookies a round); Grandma looked at random | dumb | kids freeze when an awake Grandma's wedge covers them (careful kids: anywhere in her range) after their reaction time, sometimes miss a stir (sloppy ones more), sprint only out of earshot; Grandma reacts to pings after a reaction time and otherwise watches the doors kids must use (Grandpa the hallway) | decent | balance moves with the IT count (see below) |

| Floor Is Lava | yes (its agent: generated routes) | climb a real route per floor perfectly, wait at the last perch while the hatches are shut, shove now and then | good (too perfect) | + skill in live play: sloppy climbers sometimes try a dead end first, dither on perches, take off early or late for jumps (labs and fil_sweep keep the expert climbers; `--lava-bot-skill` turns it on in a lab) | good | |
| Sentai vs Kaiju | yes (its agent: v3 moveset) | heroes use blaster, heavy, dive kick, roll, ukemi, pilot the robot; the giant kaiju fought or wrecked by a per-match random "mood" that decided most matches | decent | the giant kaiju decides from the fight: city nearly down -> finish it; the robot on top of it -> hit back while it can take it; losing -> break off and wreck; a change of plan sticks 1.5-4.5 s by skill | decent | heroes' variety is their per-pid jitter, not bot_brain skill |

| Cul-de-Sac Cup (kart, 12 tracks) | yes (CPU neighbours) | follow the line with look-ahead, steer round obstacles and hazards (bot_hold), hop-drift for mini-turbos, take shortcuts by each shortcut's odds, fire items when a target lines up; pace 0.9-0.97; --bot clients in a seat drove at random | good | live races: pace, shortcut use (0.4-1.4x the odds), drifting, a steadier or wobblier line and item patience by bot skill; --bot clients / server bots in a person's seat drive with the CPU brain (labs keep the tuned CPUs unless --kart-bot-skill) | good | |
| Deadline (re-themed) | yes | full squad brain (revive, fight, buy, box, perks, traps, elevator); no camera: flat aim, aim assist, 20 % headshots, aim counts as aimed down sights | good | live play: aim wanders up to ~16 degrees for a sloppy bot (past the 10 degree assist), a reaction beat before opening fire, headshots 10-30 % by skill (labs keep the CoD-tuned squad unless --deadline-bot-skill) | good | |

All voteable modes are covered.
Parked modes and casino tables: out of scope.

## Labs (bots-only, `bot_input` for every player, host included)
- `tug_bots`: a 3v3 best of 3 is decided, mostly on-beat heaves, crews on the rope, balloons thrown.
- `elev_bots`: 6 riders: a winner, riders into the lower floors, pies thrown.
- `bridge_bots`: 3v3: both teams build, 3+ across, a team wins outright.
- `fire_bots`: 3v3: both teams throw, hose and put fires out; nobody crosses the fence.
- `siege_bots`: 3v3: both huts built by hand in BUILD, both towers hit, upgrades bought.
- `ph_bots` (Just a Lamp, games/prop_hunt META labs): 8 players on generated houses; hunters find 3+ props a match with few wrong grabs and use balls.
- `gn_bots` (Grandma's Nap): N players (default 6), Grandma rotates; kids bring cookies home and Grandma catches someone.
- Who won, repeated runs on 2026-12-05 (skills are dealt fresh each run): tug RED 2 / BLUE 3, fire RED 2 /
  BLUE 4, siege RED 2 / BLUE 2 (one over ENet), bridge RED 1 / BLUE 4 since the strip fix (watch it),
  elevator 3 different winners in 3 runs. Bot-only rounds: tug ~20-30 s, fire 40-55 s (a house burns
  down), siege 85-100 s (a tower falls), bridge 25-60 s, elevator 55-70 s.
- Just a Lamp `ph_bots` (8 players, generated houses, bot skills): hunters won 4 of 6 rounds over two
  matches, 7-8 wrong grabs a match (was ~30 a round), balls used every match; `ph_match` (classic house)
  went props 2 / hunters 1. Rounds the hunters win take 50-90 s of the 90.
- Grandma's Nap `gn_bots` (`--gn-lab-n=N`), kid rounds : Grandma rounds: 3 players 2:1, 6 players 2:1,
  9 players 2:1, 12 players 0:3 (10 kids jam the kitchen; they got 4-7 of 8). Before: kids won every round
  at 3 and 6 players, Grandma every round at 9 and 12.
- Sentai `sentai_match` (6 bots): before, kaiju 2 / squad 1 with the winner following the mood coin (mood 0.5 / 0.57 kaiju,
  0.6 squad). With the fight-or-wreck rule: squad 3 / kaiju 1 (it fought too often: the city stalled at 7-14% by
  phase 3), then kaiju 3 / squad 1 after it broke off sooner; the final thresholds sit between the two. Most
  matches end close (city 0.64-0.75 at the end).
- Floor Is Lava `lava_climb` with `--lava-bot-skill`: 5 of 8 bots topped out (as without), toasts moved to the
  first floors (7 on floors 0-1 against 2).
- Over ENet (a dedicated server + 4 `--bot` clients, `tools/bot_match.sh`): tug, elevator, siege, bridge
  and fire all played to a result with no script errors.
- Watch any mode: `tools/watch.sh MODE 6` (a window) or `LAB_PORT=78xx tools/bot_match.sh MODE 4` (headless,
  prints the results).
