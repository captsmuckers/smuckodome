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

## Sound pass (2026-12-04)
Owner: "the more ridiculous and anime styled the better." 47 events, 118 files (2-4 variants for anything that
repeats, plus the engine's pitch wobble), ~2.3 MB, all in `audio/st_<event>/`. Made by
`games/sentai/gen_sfx.py` (numpy + scipy; `--kenney <All-in-1>/Audio`), deterministic. **Licence: everything is
CC0**: synthesized here, with some layers taken from Kenney's CC0 packs and re-processed (pitched, layered,
distorted, reverbed). No anime/tokusatsu audio, no other samples. The shouted words come from a small formant
synthesizer (a buzzy pulse through vowel resonances, an octave-down double, drive, a crushed slapback, a hall):
a stylized robot announcer, not an impression of anyone.

**Network:** one-off actions are reliable `_c_snd` messages from the server (`_snd` positional, `_snd_ui`
interface), so every client hears them. Anything a client already draws from the 15 Hz state is timed on the
client: footsteps (from the drawn stride), buildings falling (`_show_building`), the robot's limbs and fanfare,
the saber, the beat ring and the sync pips. Captions carry their own sting (`_cap(..., vo)`); the old
`announce_big` / `boom` / `steam` calls are gone. Levels: the heaviest hits peak with the shared `boom` set;
stingers and voices sit 2-4 dB under the announcer (`announce_big`).

| Phase | Event (`st_...`) | When | What it is | Sources |
|---|---|---|---|---|
| Captions | `telop` (3) | every caption (UI) | whoosh + taiko + brass stab + cymbal | synth |
| | `vo_*` | every caption's shout, the heroes' own lines, the kaiju, the narrator | VOICEVOX voices: see **Voices** below | VOICEVOX |
| | `alarm` | "NOW! FINAL ATTACK!" | urgent brass triplet + taiko | synth |
| Heroes | `punch` (4) | punch lands; pitch 1.0 / 1.14 up the combo | punch + snap + whoosh | Kenney impactPunch_medium + synth |
| | `whiff` (3) | punch hits nothing | small whoosh | Kenney woosh + synth |
| | `combo` (3) | 3rd hit = COMBO | heavy punch, boom, bell, sparkle, "COMBO!" | Kenney impactPunch_heavy, Voiceover Fighter `combo` + synth |
| | `pose_boom` (4) | the coloured explosion behind the pose | explosion + sparkle arpeggio + chime | Kenney explosionCrunch + synth |
| | `team_pose` (2) | team pose | 6 stacked explosions, gong, cymbal, crowd cheer, sparkle | Kenney explosionCrunch + synth crowd/gong |
| | `hero_hit` (3) | a hero gets knocked (0.8 s gap per hero) | punch + grunt + slide whistle | Kenney impactPunch_heavy + synth voice |
| Kaiju | `kaiju_step` (4) | each drawn footfall (small: quiet, high; giant: loud, low) | sub thump + cardboard crunch | Kenney impactSoft_heavy + synth |
| | `roar` (4) | small swipe 1 in 3 (high), giant claw 1 in 3, giant arrives, back up; a high whimper when it kneels | rubber-suit roar: rough throat vowels + screech + growl | synth |
| | `swipe` (3) | small claw swipe | whoosh + rubber flap + scrape | Kenney woosh + synth |
| | `tail_stomp` (2) | tail stomp | thud, crunch, rubber boing | Kenney impactSoft_heavy + synth |
| | `bhit` (3) | building damaged | cardboard thump | Kenney impactPlank + synth |
| | `collapse` (4) | building flattened (bigger = louder, lower) | cardboard crumple + toy-city plastic rubble | Kenney impactPlank + synth |
| | `ko` (2) | the heroes beat the small kaiju | bonk, slide-whistle fall, boing, dizzy birdies | Kenney impactPunch_heavy + synth |
| | `grow` (2) | KYODAIKA (3 s) | rising power-up swell over a rumble, sparkle, sub drop | Kenney lowFrequency_explosion + synth |
| | `claw` (3) | giant claw | big whoosh + crash + rubble | Kenney woosh, explosionCrunch + synth |
| | `sneeze` (2) | ATOMIC SNEEZE | "aah... AAH... CHOO!" + beam + blast | Kenney laserLarge + synth voice |
| | `slam` (2) | body slam | whoosh down, huge sub thud, rumble, rubble | Kenney lowFrequency_explosion + synth |
| GATTAI | `beat` (2) | each beat while my squad's sync window is open (UI) | woodblock tick | synth |
| | `sync` (4) | a sync pip lights (UI) | chime | synth |
| | `limb_fly` (3) | each limb sets off (limbs now fly in one after another: `Look.limb_fly_at`) | jet whoosh | synth |
| | `limb_lock` (4) | each limb locks on; pitch rises legs -> cannon | metal clunk + servo + hydraulic hiss | Kenney impactMetal_heavy, Sci-Fi impactMetal + synth |
| | `gattai_hit` (2) | the robot is whole | brass chord, gong, cymbal, taiko, sparkle | Kenney impactMetal_heavy + synth |
| Robot | `robot_step` (4) | each drawn stride | servo whine + heavy metal footfall + hiss | Kenney impactMetal_heavy + synth |
| | `robot_punch` (3), `robot_swing` (3) | arm punch lands / misses | servo + metal punch + blast / servo swing | Kenney impactMetal_heavy, impactPunch_heavy, woosh + synth |
| | `double_punch` (2) | DOUBLE PUNCH | double metal hit, blast, bell, chorus "DABURU!" | Kenney impactMetal_heavy + synth |
| | `visor_beam` (3), `cannon` (3), `hit_boom` (3) | head beam / shoulder cannon / either one hits | laser charge + zap / cannon boom / small explosion | Kenney laserLarge, lowFrequency_explosion, explosionCrunch + synth |
| | `robot_stomp` (2) | leg stomp | metal thud + rubble | Kenney impactMetal_heavy + synth |
| | `trip` (2) | the legs disagree: TRIP | slide whistle down, metal clatter, crash, boing | Kenney impactMetal_heavy + synth |
| | `robot_down` (2) | robot at 0 HP | power-down + explosion + falling metal | Kenney impactMetal_heavy + synth |
| Finale | `final_charge` (2) | FINAL ATTACK starts | the squad screaming "HAAAA" over a rising swell | synth voices |
| | `saber_shing` (2), `slash` (2) | the saber comes out / comes down (timed from the drawn animation) | scrape + ringing blade + sparkle / huge whoosh + slice + taiko | Kenney swordMetal, woosh + synth |
| | `final_boom` (2) | the kaiju explodes | 5 stacked explosions, sub, gong, crackle | Kenney explosionCrunch, lowFrequency_explosion + synth |
| | `victory` (2), `defeat` (2) | kaiju defeated (UI) / THE CITY HAS FALLEN | brass fanfare + gong + cheering / sad descending brass (+ a gloating roar) | synth |

## Voices (VOICEVOX, 2026-12-04)
The robot-announcer placeholders (`vo_*`, `pose_vo`) are replaced by real voice lines from the VOICEVOX ENGINE,
cast by the owner from two rounds of samples. `games/sentai/gen_voices.py` makes every clip (start the engine,
run it, then `godot --headless --path . --import`): hand-accented kana, the approved delivery settings, lead
silence cut so a line lands on its cue, -14 LUFS mono Ogg. 58 clips in 46 events, about 0.75 MB. Credits:
`audio/CREDITS.txt` (shown under Settings > Credits) with each voice's `VOICEVOX:<name>`.

| Who | Voice | Lines (`st_...`) | When |
|---|---|---|---|
| The squad (RED's voice) | 青山龍星 熱血 | `vo_henshin` "HENSHIN!", `vo_gattai_q` "MINNA, GATTAI DA!", `vo_gattai` "GATTAI!", `vo_kansei` "DAI-YARDOH, KANSEI!", `vo_final` "FINAL ATTACK, HEDGE-CLIPPER SABER!", `vo_team` "TEIEN SENTAI... YARDRANGER!" | the captions; `vo_kansei` when the robot is whole |
| Each hero (own voice per colour slot, both squads) | RED/BLACK 青山龍星 熱血, BLUE/WHITE 白上虎太郎, YELLOW/ORANGE 九州そら, GREEN/PURPLE 冥鳴ひまり, PINK/SILVER 四国めたん, GOLD 青山龍星 不機嫌 | `vo_call_<colour>` roll call ("AKARANGER!"), `vo_<slot>_kiai` (3: TOH!/HAA!/SEIYA!), `vo_<slot>_yatta`, `vo_<slot>_nani` | pose: the roll call on a hero's first pose and 35% after, else a kiai; YATTA from up to 3 pilots when the kaiju blows up; NANI from one hero as the kaiju grows. Positional, from the hero; the second squad a touch lower |
| The kaiju | 玄野武宏 ツンギレ (pitched down, driven) | `vo_summon_<kaiju>` "IDEYO, MOWGARON!", `vo_kyodaika`, `vo_laugh`, `vo_kaiju_nani` | summon after HENSHIN; KYODAIKA caption; laugh when the robot falls or the city does; NANI when it's knocked to its knees |
| The narrator | 麒ヶ島宗麟 | `vo_title` "TEIEN SENTAI... YARDRANGER!!", `vo_jikai` "JIKAI... OTANOSHIMI NI!" | title over the first countdown; jikai in the break after each episode but the last |

Hero lines are capped in `scripts/audio.gd` (`GROUP_CAP` `st_vo_`: 3 at once, so pose spam can't stack) and
keep their pitch (`STEADY`: 1.5% wobble instead of 8%). Lab `sentai_voices` (14 players: two full squads)
checks each colour's call / kiai / yatta / nani goes out as that colour's voice, is played, and has clips.

Labs: `sentai_match` (the host's own screen must play the core set `SND_MATCH`) and `sentai_net` (the real
`--join` client must hear `SND_NET`, every phase from HENSHIN to the robot's footsteps); both print the counts.
