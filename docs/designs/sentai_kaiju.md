# TEIEN SENTAI YARDRANGER vs KAIJU (game id `sentai`)

Owner's shortlist pick from `going_japanese_ideas.md` (2026-12-04). A loving parody of Saturday-morning
tokusatsu TV: original squad, original monsters, original robot, original theme song. Add-on game in
`games/sentai/`, format **1 vs All** (the kaiju is IT; it rotates every round, fewest turns first).

**The squad:** TEIEN SENTAI YARDRANGER ("Garden Squad"). Spandex suits in RED, BLUE, YELLOW, GREEN, PINK,
plus a GOLD sixth ranger. Helmets with a black visor. **The robot:** DAI-YARDOH, five limbs in the pilots'
colours plus a gold shoulder cannon. **The monsters** are suburban junk kaiju in rubber suits (visible back
zipper): MOWGARON, BINBORAGON, SPRINKLOID, GNOMEGUL, HOSEDRA, GRILLGANTUA. **The set:** a cardboard model
city on a TV studio stage (painted streets, cardboard towers with drawn windows, a backdrop of painted
mountains). The city is a miniature: buildings are 2-7 m, a human-size hero is 1.7 m, the giants 12-13 m.

## One episode = one round (120 s, best of 3, all three always played)
1. **CITY ATTACK + ON-FOOT FIGHT** (human size). The kaiju (2.6 m rubber suit) smashes buildings; the
   heroes punch it, chain combos and strike poses. A **GROW meter** fills with time (full at ~45 s), with
   every building flattened, and instantly when the heroes knock its HP to 0 (the TV beat: "defeated",
   then it grows back).
2. **KYODAIKA!** (giant growth, 3 s). Caption, smoke, the kaiju scales up to 13 m. Its body is parked
   inside the giant; its camera pulls out.
3. **GATTAI!** (combine). Every hero in the squad presses {use} within 1 s of each other. A beat ring pulses
   every 1.5 s so people (and bots, who press on it) have something to sync to. Lit pips show who pressed.
   After 12 s the window widens to 2 s; at 20 s the producer gives up and the robot combines anyway (with a
   wobble). The theme song starts and plays through the robot fight.
4. **ROBOT FIGHT.** DAI-YARDOH vs the giant kaiju, among the cardboard towers. Each hero drives one limb.
   Anything a giant walks through falls over, the robot included ("COLLATERAL!" counts for the kaiju).
5. **FINAL ATTACK!** The kaiju's giant HP hits 0: it kneels, dizzy, for 8 s. All pilots press {use} within
   1 s: the robot draws the HEDGE-CLIPPER SABER, slashes, the kaiju explodes (big coloured explosion),
   squad wins. Miss the window and it gets up with 30% HP.
6. **Results** (the kit's results card) with awards.

The robot can lose: at 0 HP it falls apart, the heroes drop out at human size and can GATTAI again after
10 s.

## Win conditions
- **Kaiju:** the city's flattened share reaches the target (55%, any phase, any culprit).
- **Squad:** the FINAL ATTACK lands on every kaiju this round.
- **Clock runs out:** the squad (the kit default for 1 vs All: the monster has to *do* it). The city meter
  and the grow meter make sure the kaiju has a real shot inside 120 s.

## Controls (no new buttons; placeholders on the card)
| Role | {move} | {slap} | {use} | {grab} | {jump} |
|---|---|---|---|---|---|
| Kaiju, human size | walk | claw swipe (buildings, heroes) | TAIL STOMP (area, 3 s cooldown) | grab | jump |
| Kaiju, giant | stomp around (flattens) | claw swipe | ATOMIC SNEEZE breath cone (8 s) | - | BODY SLAM (area, 4 s) |
| Hero, on foot | run | punch (3 in 1.2 s = COMBO) | POSE (explosion, power-up 4 s, 4 s cooldown) | grab | jump |
| Hero, combine | - | - | GATTAI (in sync) | - | - |
| Pilot: LEG (green / pink) | push the robot; the two legs average, opposite pushes TRIP it | stomp | finisher sync | - | - |
| Pilot: ARM (blue / yellow) | - | punch on that side (both arms within 0.4 s = DOUBLE PUNCH) | finisher sync | block | - |
| Pilot: HEAD (red) | - | VISOR BEAM where you aim | finisher sync | - | - |
| Pilot: CANNON (gold) | - | shoulder cannon where you aim | finisher sync | - | - |

Arm punches kick the robot's yaw (recoil), and legs that disagree make it lean and stumble, so the robot
fights itself. Limbs with no pilot run on a weak autopilot (legs walk to the kaiju, arms jab when close),
so 2 heroes still get a working robot.

## Player counts (lobby holds 12)
| Players | Kaiju | Squads |
|---|---|---|
| 1 human | bots fill to 6 (1 kaiju + 5 heroes) | 1 |
| 2-6 | 1 (bots fill to 6) | 1 squad, up to 5 |
| 7 | 1 | 1 squad of 6 (GOLD sixth ranger on the cannon) |
| 8-12 | 2 (the kit's two ITs: a tag-team double episode) | 2 squads (heroes split evenly, up to 5 each), 2 robots |

Filler bots are TV crew ("Suit Actor", "Boom Mic"...). They leave at the next round when a person joins.
Kaiju HP scales with the squad size (`60 + 16 n` small, `120 + 40 n` giant).

## Bots
- Kaiju: small = walk to the nearest standing building, swipe it, swipe/stomp heroes close by; giant = fight
  the robot when it's within 16 m, else wade through the densest block and sneeze at towers.
- Hero on foot: chase and punch the kaiju, pose every ~5 s. Combine: press {use} on the beat (with a little
  human-like jitter, so a combine takes 1-3 tries). Pilot: legs walk to the kaiju and stop at 5 m, arms
  jab when in reach (alternating, sometimes together), head and cannon fire at it; finisher on the beat.
- Humans vs bots: `Net.is_peer(pid)` and not `Net.is_bot(pid)`; never peer id thresholds.

## Art and audio direction
- Suits: the player body recoloured flat (spandex), white belt band, helmet + black visor. Poses set off a
  burst in the hero's colour behind them (always behind, for no reason). Team pose (3+ within 1 s): a
  rainbow wall of explosions.
- Captions: variety/tokusatsu telop, big slanted outlined text with a small English subtitle ("GATTAI!!" /
  COMBINE!). Only this game uses screen captions (owner exception). Other UI stays small: a city meter and
  HP bars along the top, sync pips while a sync window is open, key chips.
- Music: the shared set until the combine, then our own synthesized theme ("DAI-YARDOH, GO!", CC0, made by
  `games/sentai/gen_theme.py`) for the robot fight.

## Milestones
- **M1 (this build):** the full loop, rough: city, both kaiju sizes, on-foot combat with poses, grow, sync
  combine, limb-driven robot, finisher, win/lose, results, bots for every role, 2-kaiju scaling, labs + net
  smoke, screenshots.
- **M2:** feel. Real physics joints on the robot's arms (wobble you can see), building chunks as props that
  fly, kaiju grabbing the robot, robot hitboxes small heroes collide with, camera shake, better poses
  (arm pose animation hooks in player.gd: needs a shared-file change).
- **M3:** content. Squad weapons that combine into a bazooka at human size, 3 city layouts, kaiju with
  different specials, sung theme (if the owner wants vocals), the "next episode" preview on results.

## Risks / open questions (my recommendation)
1. **Length.** 3 x 120 s episodes is ~7 min with countdowns: long for a party game. *Keep 3 for M1 (every
   player gets a go as the kaiju); try 2 episodes if it drags.*
2. **The robot fighting itself vs. being playable.** Too wobbly and nobody lands a hit. *Auto-face toward
   the kaiju and keep recoil small; tune in playtest.*
3. **Collateral counting for the kaiju.** Funny and true to the shows, but it can feel unfair. *Keep it;
   it's the reason the legs matter.*
4. **Giants have no collision with small heroes** in M1 (they're drawn, not bodies). *M2 adds kinematic
   foot/leg colliders.*
5. **Pose animation:** M1 shows the pose as a freeze + explosion; a real arm pose needs a hook in
   player.gd. *Ask before touching the shared file.*
6. **Second squad colours** (8+ players): M1 uses a second palette (BLACK, WHITE, ORANGE, PURPLE, SILVER).

## M1 as built (2026-12-04)
- Files: `games/sentai/game.gd` (rules, sync, bots, labs), `look.gd` (kaiju, robot, suits, explosions, cardboard
  city materials), `ui.gd` (telops, top bars, sync pips + beat ring), `theme.ogg` + `gen_theme.py` (the theme).
- Numbers that came out of the bot match lab: episodes run ~65-75 s, the kaiju took 1 of 3 (city 40-57%).
  Giant attacks only damage the nearest 2-4 buildings each (flattening everything in range ended episodes in
  30 s); walking flattens anything within 2 m of the feet.
- Kaiju HP: `60 + 16 n` small, `120 + 40 n` giant. Robot 100 HP.
- The finisher: the robot charges to 6.5 m of the kneeling kaiju during the slash, so a ranged takedown
  still lands. After 4 s on its knees, a majority of the pilots in sync is enough (an AFK person can't block
  the ending).
- Labs (`./lab.sh sentai_<x>`, also META.labs): city, foot, grow, combine (out-of-sync presses must not
  combine), robot (legs walk, opposite legs trip, arms land), finish, scale (12 players: 2 kaiju, 2 robots),
  match (full 3-episode bot match, 1 person + crew), net (a real `--join` client that is not a bot plays a
  hero; checks it sees the giant, the robot, captions and the city falling, and is a network peer).
- `check_game.sh sentai` flags `lab.sh` and this doc as files outside `games/sentai/` (expected: asked for).
