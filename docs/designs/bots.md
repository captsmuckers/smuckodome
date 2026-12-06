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

Later (other agents own them now): Floor Is Lava, Sentai, Just a Lamp, Grandma's Nap, Kart, Deadline.
Parked modes and casino tables: out of scope.

## Labs (bots-only, `bot_input` for every player, host included)
- `tug_bots`: a 3v3 best of 3 is decided, mostly on-beat heaves, crews on the rope, balloons thrown.
- `elev_bots`: 6 riders: a winner, riders into the lower floors, pies thrown.
- `bridge_bots`: 3v3: both teams build, 3+ across, a team wins outright.
- `fire_bots`: 3v3: both teams throw, hose and put fires out; nobody crosses the fence.
- `siege_bots`: 3v3: both huts built by hand in BUILD, both towers hit, upgrades bought.
- Who won, repeated runs on 2026-12-05 (skills are dealt fresh each run): tug RED 2 / BLUE 3, fire RED 2 /
  BLUE 4, siege RED 2 / BLUE 2 (one over ENet), bridge RED 1 / BLUE 4 since the strip fix (watch it),
  elevator 3 different winners in 3 runs. Bot-only rounds: tug ~20-30 s, fire 40-55 s (a house burns
  down), siege 85-100 s (a tower falls), bridge 25-60 s, elevator 55-70 s.
- Over ENet (a dedicated server + 4 `--bot` clients, `tools/bot_match.sh`): tug, elevator, siege, bridge
  and fire all played to a result with no script errors.
- Watch any mode: `tools/watch.sh MODE 6` (a window) or `LAB_PORT=78xx tools/bot_match.sh MODE 4` (headless,
  prints the results).
