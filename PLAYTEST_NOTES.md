# Playtest notes

Issues from live playtests. Items marked FIXED are done on master; the rest are assigned to sessions
(one per game). Each session owns its game's section.

## 2026-11-28 playtest (v0.6.1)

### Backyard Paintball
1. FIXED. **Biscuit pinned one player the whole round.** He kept going after the same person.
   - Cause (from reading `scripts/modes/paintball.gd` `_tick_dog`): he always chases the nearest armed
     player, with no cooldown per player and no time limit on a chase. After he drops a marker, the victim
     grabs it back right next to him, and 5 s later he goes straight for them again.
   - Fix idea: after Biscuit robs someone, leave that player alone for about 20 s. Give up on any chase
     after about 6 s, and prefer players he hasn't robbed yet.
2. FIXED (with aim assist on Biscuit, plus a big OUT OF PAINT message). **Players should be able to take Biscuit out.** Today a paint hit or a slap only makes him drop the
   marker.
   - Fix idea: about 4 paint hits or slaps sends him inside for the rest of the round ("Good boy. Go
     inside."). The player who lands the last hit gets credit, plus a fame award, "Dog catcher".
   - Update the problem hint, the how-to-play card line, and add a lab (`paintball_dog`): a robbed player
     isn't robbed again within 20 s, and 4 hits send him home.

### Bomb Squad
3. CUT. Bomb Squad was removed from the vote list after this playtest ("feels like a bad idea").
   Historical notes: **The goal still isn't clear, and it didn't feel fun.** The user thinks the confusion may be most of it.
   - What the game asks today (`scripts/intros.gd` "bombs", header of `scripts/modes/bomb_squad.gd`):
     keep an abstract PARTY meter above zero for 2 minutes. Blasts drain it (more near guests and the
     house) and dunks top it up.
   - On top of that there are 5 bomb types, 4 sabotaging guests, SWISH bonuses and hot hands, all
     arriving within the first minute.
   - Likely problems:
     - The meter is invisible in the world. Nothing on screen says "you're doing well or badly".
     - The fail condition (meter hits zero) is far away from the action.
     - Too many rules arrive at once, so nobody learns the core verb.
   - Ideas to try:
     - A concrete, visible goal: a birthday CAKE (or the house) with hit points shown above it. "Don't let
       the cake get blown up." Or a count: "Dunk 20 bombs before the party is ruined".
     - Start with only normal bombs for the first 30 s. Add one new thing at a time, each with a big
       on-screen callout.
     - Cut down to 2-3 bomb types and 1-2 guests. Keep the funniest (sticky bomb, the Birthday Kid).
     - Make the pool and the danger zone obvious: a glowing pool edge, and a red ring where each bomb
       will land.
     - Give personal credit on screen ("+1 Alex DUNK!") so it feels good moment to moment.
   - Ask the user which direction they want before rebuilding: a clearer co-op goal, or turning it
     competitive (teams dunking into their own pool, or hot potato).
4. **Several players fell off the play area and got stuck down there.**
   - Cause (from the code): the deck is an 18 x 18 m platform (`HALF := 9.0`). A fall only counts when
     a player drops below `kill_y = -6`. Anyone who lands on something higher than that (the ground or
     scenery from `Build.surround` outside the deck, or maybe the pool floor at y -2.1) never "falls",
     so they never respawn and can't climb back. Blasts and Uncle Rick's dance-charges knock people
     over the edge.
   - Fix ideas:
     - An out-of-bounds check: anyone outside the deck or below y -1.5 (except in the pool) for 1.5 s
       respawns on the deck.
     - Fence or barrier walls around the deck edge, with the house wall on one side.
     - A way out of the pool: steps, or a hop-out boost when you jump at the edge. Check whether
       players can get stuck in the pool too.
     - Check every other mode for the same gap between the playable floor and `kill_y`. It could be a
       shared helper: `mode.out_of_bounds(p)` in `mode.gd`.

### Cart Derby
5. DONE, but superseded: Cart Derby is being reworked into a bumper-balls game (see below). **Cart Derby: no extra lives. One life each, free-for-all, last one standing wins.** (User confirmed.)
   - Today everyone has 3 lives. Change it to a single life: off the roof or out of your cart for good
     means you're out and throw pies from the balcony.
   - Rounds get much shorter, so consider making it a best of 3 (`round_mode.gd`, Free-for-all) to keep
     the game length up. Eliminated players are back in the next round.
   - Watch for stalemates with the last 2-3 carts: the shrinking/crumbling roof edge and hazards
     should force contact. Maybe the roof shrinks faster when few are left.
   - Update the card text ("Three lives..."), the HUD (`lives_text`), the labs (`derby`, `derby_duel`)
     and the DESIGN.md line.


## 2026-11-28 playtest, round 2 (the user's notes after playing)

### Whole game: grabbing
- Grabbing and placing feel rough everywhere. It hurt Duct Tape Bridge, Neighbor Siege (placing stuff)
  and Fire Wars (kept it from being chaotic). **Redesign the grab / carry / place / throw mechanics for
  the whole game** (`scripts/entities/player.gd` and friends), and check it in every mode that uses them.

### Duct Tape Bridge
- Add a wall between the teams so they can't mess with each other. Every 30 s it opens and lets them
  cross for 15 s. When that window ends, players on the other team's side are sent back to their own.
- Grabbing was rough here (see above).

### Neighbor Siege
- The overall mechanics need work. The upgrades weren't clear in their purpose, the catapult was hard to
  work, and placing stuff was tough.

### Hot Tub Rally
- Needs an overhaul. The goal was unclear, the teams were unclear and the driving was unclear.

### Bomb Squad
- Cut. "Just feels like a bad idea." (Removed from the vote list; the code stays in git for now.)

### Fire Wars
- The teams aren't clear. Put a wall between the teams so you can't run across: one friend took a molotov
  and lit a fire behind the other house.
- The grab mechanics hurt it and kept it from being more chaotic.
- The scoring felt off, and the game was maybe 30 s too long.

### Cul-de-sac Cup (kart)
- More track design work: maybe build 3 tracks and pick one at random. More power-ups. Better kart
  handling, and sounds. Overall it's a simple kart-racing concept, which is fine.

### Elevator of Doom
- Needs refinement. It took until the end of the game for people to understand the concept.
- A wider platform: 6 people was cramped. Then more hijinks, so a wider platform is still a challenge.

### Cart Derby
- Rework it into a bumper-balls game (everyone on a ball on a platform, knock each other off). We already
  have 2 driving games.
  - BUILT on branch claude/bumper-balls-9cb6a8: YOGA BALL SUMO, `games/bumper/` (3 arenas picked by a pre-match
    vote: pool cover, trampoline, patio deck). The user chose: all three arenas, all four hazards (shrinking
    edge, tilt, rolling junk, sprinkler), no power-ups, knocked-out players throw pies that shove balls.

### Moving Day
- Not tested this time. Review it and think about possible improvements.

### Cosmetics
- The wearables didn't fit the characters at all. (The orchestrating session is fixing this.)
