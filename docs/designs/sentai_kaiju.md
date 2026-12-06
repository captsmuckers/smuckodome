# TEIEN SENTAI YARDRANGER vs KAIJU (game id `sentai`)

Owner's shortlist pick from `going_japanese_ideas.md` (2026-12-04). A loving parody of Saturday-morning
tokusatsu TV: original squad, original monsters, original robot, original theme song. Add-on game in
`games/sentai/`, format **1 vs All** (the kaiju is IT; the same player is the kaiju for the whole match, and it
rotates between matches, fewest turns first).

**The squad:** TEIEN SENTAI YARDRANGER ("Garden Squad"). Spandex suits in RED, BLUE, YELLOW, GREEN, PINK,
plus a GOLD sixth ranger. Helmets with a black visor. **The robot:** DAI-YARDOH, five limbs in the pilots'
colours plus a gold shoulder cannon; SUPER DAI-YARDOH adds GOLD's twin cannon pack. **The monsters** are suburban
junk kaiju in rubber suits (visible back zipper): MOWGARON, BINBORAGON, SPRINKLOID, GNOMEGUL, HOSEDRA,
GRILLGANTUA. **The set:** a cardboard model city on a TV studio stage (painted streets, cardboard towers with drawn
windows, a backdrop of painted mountains). The city is a miniature: buildings are 2-7 m, a human-size hero is 1.7 m,
the giant 13 m, the final form 17 m.

## v2 (2026-12-04, from the owner's playtest): one match = one fight in three phases
Owner: "Suit up! makes no sense", "the 3 round model ... feels like a confusing repeat", "the combat feels bad ...
everything about it should be over the top and stylized, even the combat". The best-of-3 episodes are gone: one
match is one continuous fight, about 6-7 minutes, and nothing resets. The city meter carries through all of it.

| Phase | What happens | Ends when | Looks like |
|---|---|---|---|
| **1 STREET FIGHT** (~1.5-2 min) | "FIGHT!!" (the squad shouts HENSHIN; the villain summons the monster). The human-size kaiju (2.6 m) comes in from the north edge of town and wrecks the streets; the heroes brawl it on foot | the GROW meter fills: on its own in 100 s, faster with every building it flattens, at once when the heroes knock its HP to 0 | daylight sky, normal close camera, phase strip "STREET" lit |
| **2 GIANT BATTLE** (~1.5-2.5 min) | KYODAIKA (3 s, a low camera shot looking up as it grows), then GATTAI: everyone presses {use} on the beat together and DAI-YARDOH assembles (low shot looking up at it, "DAI-YARDOH, KANSEI!"). Robot fight with slow, telegraphed, heavy blows | the giant's HP hits 0: it **falls** (no kneeling, no finisher) | the painted sky turns sunset orange, warm screen edges, cameras pulled out to the whole city, the theme song |
| **3 FINAL FORM** (~1-2 min) | "FINAL FORM!!" ("MADA DA... MADA OWARAN!"): it topples, the city's wreckage flies into it, it rises bigger (17 m), darker, magenta, studded with rubble, glowing core and crown of horns, its own red light, and a new SWEEPING BREATH BEAM. SUPER GATTAI: GOLD's cannon pack flies in and docks (his voice: "SUPER GATTAI!"; then RED: "SUPER DAI-YARDOH, KANSEI!"), the robot heals, the cannon hits harder. At 0 HP it kneels: the FINAL ATTACK window | the FINAL ATTACK lands (squad), or the city falls (kaiju) | a red night sky, a red glow at the screen's edges, the cameras pulled out further |

**Win conditions.** The kaiju wins when the flattened share of the city reaches **60%** at any point, anyone's
collateral included. The squad wins only by landing the FINAL ATTACK in phase 3 (every kaiju, with two). If the robot
is destroyed (phase 2 or 3) the heroes drop out on foot and can GATTAI again after 10 s; in phase 3 a new robot
docks the cannon straight after it assembles.

**The clock (decision): 7:00, then THE CITY BURNS.** At 7:00 a "THE CITY BURNS!!" card goes up and from then on one
standing building burns down every 0.8 s (about 1.2% of the city a second). The match still ends only on one of the
two real win conditions: the squad has to land the FINAL ATTACK before the fire hands the city to the kaiju. Why:
a plain timeout winner felt arbitrary in a game built on two active goals (the kit's 1 vs All default gives the
crowd the timeout, which would let a squad stall a winning kaiju). Burning keeps the last minute dramatic, rewards
whoever is ahead (a kaiju near its target wins in seconds; a squad that's at the final form has time to finish), and
can't run forever: from an untouched city it takes ~70 s. The round machine's own clock (9:00) is a backstop that
gives the kaiju the match; it is never reached in practice.

## Over-the-top combat (v2)
Everything is client-side spectacle triggered by server events (`_hit` -> a "hit" effect with a strength and a
kind), so it never touches physics or desyncs: **hit-stop** (the models this screen draws, kaiju and robot, hold
their pose and shudder, and the animation clock stops for 0.04-0.4 s by strength), **camera shake** and an FOV punch,
a coloured **impact flash**, and for big hits (strength 1.2+) an anime **impact frame** (one dark, high-contrast
frame) followed by **speed lines** converging on the hit. Only hits you're part of or close to do this, so 12
players don't strobe each other from across the city.

**Street fight (human size)**
- **Punch chains:** {slap} punches; hits 1-3 of a chain (each within 1.3 s) hit harder and higher-pitched, the 4th
  is the **LAUNCHER**: the kaiju goes up in the air (a streak of the hero's colour, "LAUNCHER!"). While it's up any
  hero can **juggle** it (punch it in the air: it pops back up, "JUGGLE x3!"), up to 5 pops; a launch only once per 4 s.
- **Signature specials:** {use} POSE (the coloured explosion behind you, a spinning ring in your colour at your feet
  = your special is armed for 4 s), then {slap} is your colour's special, shouted in your colour's voice with a
  cut-in title card. **Pose right after a launcher and the special is MAX** (x1.6, bigger explosion, "RED!! MAX").
  RED KICK (flying kick, launches), BLUE SPLASH (a wave that shoves it down the street), YELLOW THUNDER (lightning
  from the sky, 9 m), GREEN CYCLONE (a spin all round, launches), PINK HEART ARROW (a shot where you aim, 15 m),
  GOLD BUSTER (a heavier shot). The second squad does the same moves under its own colours (BLACK KICK...).
- **Team attack:** three different heroes connecting within 0.8 s, or two specials within 1.5 s = **RAINBOW BURST!!**
  (RED's voice): a ring of explosions in all the squad's colours, big damage, a launch. Once per 10 s. The team pose
  (3 posing within 1 s, "YARDRANGER!!") stays.
- **The kaiju hits back theatrically:** its claw and its tail sweep (a 0.35 s spin wind-up, then 360 degrees) **fling
  heroes across the street**, tumbling (knocked down) in a spark burst with the slide-whistle "ow". A launched or
  knocked-down kaiju can't attack.

**Giant battle and final form**
- **Weight:** every giant attack has a visible wind-up: claw 0.55 s (the arm cocks back), sneeze 1.1 s (head back,
  "aah... AAH..."), body slam 0.9 s (it rises off the ground), breath beam 1.3 s (the core swells); the robot's arm
  punches wind back 0.3 s before they land. Landings bring dust rings, toppling buildings, and long hit-stop.
- **Camera (v3: none of this any more, the camera is always yours; see "v3" below).** Was: low shots looking up at the robot when it assembles and when it goes SUPER, at the kaiju when it grows
  and when it rises; a slow-motion side-on close-up on clashes (FULL BURST) and the finisher. The shot points your
  view once and you can still look round (it's not a cutscene).
- **Pilots in sync:** limbs that connect within 1 s of each other (3-4 different limbs, depending on how many are
  piloted) = **FULL BURST!!** ("DAI-YARDOH, FULL BURST!"), a named bigger move with its title card, big damage and
  the slow-motion close-up. Once per 8 s. Both arms within 0.45 s is still DOUBLE PUNCH.
- **FINAL ATTACK (phase 3 only, after SUPER GATTAI):** the kaiju kneels; all pilots press {use} together (a majority
  after 4 s). The TV sequence, 3.6 s, all live (the game keeps running, you can look round): the cut-in (the squad's
  colour stripes slash across the screen with "HEDGE-CLIPPER SABER!!") and the saber's shing (0-1 s), the robot
  charges as the saber grows out of its fist and comes up (to 1.6 s), a slow slash (1.6-2.6 s), a freeze frame
  (2.6-3.6 s: the screen holds, inverted, a white slash across it), then the huge coloured explosion. RED's
  "FINAL ATTACK, HEDGE-CLIPPER SABER!" (3.44 s) ends just before the boom (it used to be cut off at 2.6 s).

**Title cards** are big one-word flashes only (FIGHT!!, KYODAIKA!!, GATTAI!!, FINAL FORM!!, SUPER GATTAI!!,
RAINBOW BURST!!, FULL BURST!!, NOW!!, FINAL ATTACK!!, THE CITY BURNS!!); the old English subtitles under them are
gone. Specials are a cut-in band for the people in that fight and a floating word for everyone else.

## Controls (no new buttons; placeholders on the card)
| Role | {move} | {slap} | {use} | {grab} | {jump} |
|---|---|---|---|---|---|
| Kaiju, human size | walk | claw swipe (buildings, flings heroes) | TAIL SWEEP (wind-up, 360 degrees, flings far; 3 s) | grab | jump |
| Kaiju, giant | stomp around (flattens) | claw (wind-up) | ATOMIC SNEEZE (wind-up, cone; 8 s) | - | BODY SLAM (wind-up, area; 5 s) |
| Kaiju, final form | as giant, x1.3 reach | claw, x1.35 | SWEEPING BREATH BEAM (charge, then sweeps 120 degrees across the city; 10 s) | - | BODY SLAM, bigger |
| Hero, on foot | run | punch (4th of a chain = LAUNCHER; in the air = juggle); after a pose = SPECIAL | POSE (arms the special; after a launcher = MAX) | grab | jump |
| Hero, combine | - | - | GATTAI (in sync) | - | - |
| Pilot: LEG (green / pink) | push the robot; the two legs average, opposite pushes TRIP it | stomp | finisher sync | - | - |
| Pilot: ARM (blue / yellow) | - | punch (wind-up) on that side (both arms within 0.45 s = DOUBLE PUNCH) | finisher sync | block | - |
| Pilot: HEAD (red) | - | VISOR BEAM where you aim | finisher sync | - | - |
| Pilot: CANNON (gold) | - | shoulder cannon where you aim (x1.8 after SUPER GATTAI) | finisher sync | - | - |

Arm punches kick the robot's yaw (recoil), and legs that disagree make it lean and stumble, so the robot
fights itself. Limbs with no pilot run on a weak autopilot (legs walk to the kaiju, arms jab when close),
so 2 heroes still get a working robot.

## Player counts (lobby holds 12)
| Players | Kaiju | Squads |
|---|---|---|
| 1 human | bots fill to 6 (1 kaiju + 5 heroes) | 1 |
| 2-6 | 1 (bots fill to 6) | 1 squad, up to 5 |
| 7 | 1 | 1 squad of 6 (GOLD sixth ranger on the cannon) |
| 8-12 | 2 (the kit's two ITs), each with its own squad and robot; each pair goes through the phases on its own | 2 squads (heroes split evenly, up to 5 each), 2 robots |

Filler bots are TV crew ("Suit Actor", "Boom Mic"...). Kaiju HP scales with the squad size: `80 + 24 n` human
size, `150 + 45 n` giant, `170 + 50 n` final form. Robot 100 HP.

## Bots
- Kaiju: human size = walk to the nearest standing building and swipe it, swipe heroes close by, tail-sweep when
  2+ heroes crowd it; giant / final form = fight the robot about two thirds of the time when it's within 16 m, else
  wade into the city ahead and sneeze / beam at it (that's how a bot kaiju wins).
- Hero on foot: chase and punch the kaiju (chains, launchers, juggles), pose after a launcher (MAX special) or every
  ~4 s, then fire the special. Combine: press {use} on the beat with human-like jitter (1-3 tries). Pilot: legs walk
  to the kaiju, arms jab, head and cannon fire; every ~7 s they try to hit together (a FULL BURST about one try in
  two); finisher on the beat.
- Humans vs bots: `Net.is_peer(pid)` and not `Net.is_bot(pid)`; never peer id thresholds.

## Art and audio direction
- Suits: the player body recoloured flat (spandex), white belt band, helmet + black visor. Poses set off a
  burst in the hero's colour behind them (always behind, for no reason).
- Title cards: variety/tokusatsu telop, big slanted outlined text, one word (owner exception to the no-screen-text
  rule; no instructions). Other UI stays small: a three-step phase strip, a city meter and HP bars along the top,
  sync pips while a sync window is open, key chips.
- Music (v3): our own "Cardboard City Brawl" (audio/music/sentai_street.ogg) on the street, then "DAI-YARDOH, Combine!" (theme.ogg), both CC0, made by
  `games/sentai/gen_music.py` (MIDI rendered with the FluidR3_GM soundfont, MIT), for the robot fight.

## Files (v2)
`game.gd` (rules, phases, combat, robot, sync, bots), `view.gd` (everything a screen draws: models, hit-stop,
impact frames, camera shots and shake, phase sky, suits, theme), `labs.gd` (every lab and screenshot setup),
`look.gd` (kaiju, final form, robot + SUPER cannon, suits, effects), `ui.gd` (title cards, phase strip, bars, sync
pips, flashes, impact frames, speed lines, cut-ins, the finisher's freeze frame), `procgen.gd` (the procedural
city: generator + validator, data only).

## Procedural city (2026-12-05)
The shared pattern is `docs/designs/procgen.md`; this is the second mode on it after Floor Is Lava. The host picks a
seed (`LevelSeed.pick`, prefix `sentai`), builds the city and sends the seed (`_c_seed` on the mode node); clients
and spectators build nothing city-shaped until it arrives (late joiners get it in `on_player_spawned` /
`on_spectator_joined`). `level_key()` = `sentai:N`, so practice -> real match and a restart rebuild the same city.
`--level-seed=N` / `--sentai-seed=N` / `SENTAI_SEED=N` force one. **Seed 0 is the classic city exactly** (the old
loop, `RandomNumberGenerator` seed 7041, draw for draw; `sentai_procgen` checks the md5 of every position and size),
and the classic-city labs (`sentai_*`) stay on it.

**Fixed:** the 5 x 5 grid of 12 m blocks and the streets between them (the bots' `_route` / `_corners` walk them),
the plaza (YARDRANGER HQ, the heroes' spawn) in the middle, every building on its block's 8.8 m sidewalk square,
ALLEY 1.2 m between any two buildings, CITY_TARGET 70%, the city's value (within 8%) and its hit points (within 12%).

**Varies:** the kaiju's entry edge (KAIJU_SPAWN turned 0-3 quarter turns about the centre; two kaiju stand +-6 m
along it, on the streets either side of the spawn block), where SMUCKO TOWER and the two parks go, and every other
block's type: a cluster of 4 (as classic), two long buildings (6.4-8.8 m, either axis), one big office (5.2-7 m
square, 5-8.5 m tall), a car park (painted bays and an attendant's booth; at most 2). Sizes, heights and tints
vary per building; heights are trimmed (x0.85-1.15) toward the classic city's total value.

**Streams:** one plan stream `Seeded(seed, ["plan", attempt])` (rotation, tower, parks, types), then one per block
`Seeded(seed, ["block", bx, bz, attempt])`. Buildings come out block by block in the classic order (bx, then bz),
so `city` indices (what `_c_flat_all` sends) are the same on every peer.

**Validator** (`procgen.gd check`, data only; a failure rerolls the whole city with attempt + 1, after 10 attempts
the seed builds the classic city):
- `alley`: two buildings closer than 1.2 m, or one off its sidewalk square;
- `spacing`: SMUCKO TOWER and the parks at least 2 blocks apart (Chebyshev);
- `total`: the city's value within +-8% of classic; `hits`: its hit points within +-12%;
- `near`: the value within 15 m (footprint distance) of the kaiju's spawn at most 1.1 x classic's (116.9);
- `spawn`: no building within 0.5 m of a kaiju spawn spot;
- `reach`: `walk.gd` grid (0.25 m cells aligned so block-line alleys have free cells, 0.38 m body): every street
  point (1 m apart), every building face and the spawn spots reachable from the plaza.
The classic city itself breaks `spacing` (tower next to a park) and `spawn` (the two-kaiju spots at +-8 m stand in
buildings); it is never validated, only reported.

**Balance changes for generated cities only** (classic numbers unchanged):
- a long building or an office gets hit points x footprint / 10.24 m2 (a classic building's footprint), so fewer,
  bigger buildings take as many blows as the small ones they replace;
- instant flattens (a robot's step, a trip, the breath beam, the final form rising) became CRUSH damage (5, at most
  once a second per building, `_crush`). Every classic building has at most 5 hit points, so the classic city is
  flattened exactly as before; a big office takes 2-3 crushes. Before this, generated cities gave the kaiju 7 of 10
  bot matches (robot steps and the beam took whole offices).

**Numbers** (`sentai_procgen`, 200 seeds, ~31 s alone): 90.5% pass at the first try, 1.11 attempts on average,
rerolls only for `near` (22), 0 fallbacks, 200 distinct layouts, edges 48/53/45/54, 45-80 buildings (classic 85),
value 0.94-1.00 x classic, hit points 0.94-1.07 x, deterministic (each seed generated twice). `sentai_seed_net`: a
joined client and a late joiner (mid-match) report the host's seed, layout hash and collider hash.

Bot sweep (`tools/seed_sweep.py --mode=sentai`), classic vs generated seeds:

| | classic (seed 0) | generated (mean, min-max) |
|---|---|---|
| `sentai_city`: buildings flattened by the kaiju in 25 s (heroes idle) | 12 | 8.4 (6-12), 20 seeds |
| `sentai_city`: city share flattened in 25 s | 0.12 | 0.12 (0.09-0.19), 10 seeds |
| `sentai_foot`: phase 1 (the heroes beat the idle kaiju), s | 57.1 | 61.5 (48.5-80.8), 20 seeds |
| `sentai_match`: kaiju wins | 2 of 8 | 5 of 10 |
| `sentai_match`: match length, s | 311 (289-328) | 293 (224-322) |
| `sentai_match`: phase 1 (STREET) ends, s | 90 (88-93) | 89 (80-96) |
| `sentai_match`: city at phase 3 | 45% (39-54) | 48% (33-68) |

Since the routing fix (hero bots walk round the blocks) the classic city is squad-leaning in bot matches (2 of 8;
it was 3 of 6 before). The kaiju bot's random mood still decides most matches (every kaiju win had mood <= 0.7).
Watch it in playtests; if generated cities stay kaiju-leaning, tighten `NEAR_CAP` or `HITS_TOL`.

## Milestones
- **M1 (done):** the full loop, rough (best of 3 episodes; see "M1 as built").
- **v2 (this build, from the playtest):** one match in three phases, the over-the-top combat, the final form, SUPER
  GATTAI, the TV-style FINAL ATTACK, new voice lines, labs for the new structure.
- **Next:** real physics joints on the robot's arms, building chunks as props that fly, kaiju grabbing the robot,
  robot hitboxes small heroes collide with, arm pose animations for the heroes (a hook in player.gd: shared file),
  squad weapons that combine into a bazooka, more city layouts (phases could each move to a new district), kaiju
  with different specials, a sung theme, a "next episode" preview on results.

## Risks / open questions (my recommendation)
1. **Length with people.** Bot matches run 4.3-5.3 min (bot heroes punch very efficiently); people will be slower,
   which should land near the 6-7 min target. The 7:00 city fire keeps a slow match from dragging. *Playtest, then
   scale the three HP tables together.*
2. **Hit-stop with 12 players.** Only hits you're part of or close to stop your screen; a crowd of heroes on one
   kaiju still means a lot of small stops. *If it feels stuttery, raise the strength floor (0.3 punches) for
   bystanders.*
3. **The robot fighting itself vs. being playable.** *Unchanged: auto-face toward the kaiju, small recoil.*
4. **Collateral counting for the kaiju.** *Keep it.*
5. **Giants have no collision with small heroes** (they're drawn, not bodies); they fling heroes they walk through.
6. **Pose animation:** still a freeze + explosion; a real arm pose needs a hook in player.gd.
7. **Second squad colours** (8+ players): BLACK, WHITE, ORANGE, PURPLE, SILVER, with their own roll calls and
   specials.

## M1 as built (2026-12-04; history: the best-of-3 episodes, replaced by v2)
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

v2 adds no new sound files: the new moments reuse the set (the launcher plays `combo`, juggles `punch` pitched
up, specials `pose_boom` + `combo`, the tail sweep `swipe` low + `tail_stomp`, the breath beam `grow` + `visor_beam`
low, SUPER GATTAI `limb_fly` / `limb_lock` / `gattai_hit` low, the FULL BURST `final_boom` high). Wind-ups play their
sound at the start, so the sneeze's "aah... AAH..." builds through it.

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

### v2 voice lines (same voices and delivery presets, `gen_voices.py`)
| Who | Voice | Lines (`st_...`) | When |
|---|---|---|---|
| Each hero, per colour | the colour slot's voice (as above) | `vo_sp_<colour>` "RED KICK!", "BLUE SPLASH!", "YELLOW THUNDER!", "GREEN CYCLONE!", "PINK HEART ARROW!", "GOLD BUSTER!", and the second squad's "BLACK KICK!" ... "SILVER HEART ARROW!" (11) | the hero fires their special (positional) |
| The squad (RED) | 青山龍星 熱血 | `vo_rainbow` "RAINBOW BURST!", `vo_full_burst` "DAI-YARDOH, FULL BURST!", `vo_super_kansei` "SUPER DAI-YARDOH, KANSEI!" | the team attack; the pilots' synced move; the cannon has docked |
| GOLD | 青山龍星 不機嫌 | `vo_super_gattai` "SUPER GATTAI!" | the SUPER GATTAI card (the cannon pack flies in), with or without a GOLD player: the sixth ranger's TV cameo |
| The kaiju | 玄野武宏 ツンギレ | `vo_final_form` "MADA DA... MADA OWARAN!" ("not yet... it's not over!"), `vo_kaiju_beam` "HAKAI KOUSEN!" ("destruction beam!") | it falls at the end of phase 2; it charges the breath beam |

Kept and re-timed: `vo_henshin` now goes with the "FIGHT!!" card; `vo_jikai` plays once at the end of the match
(there's no break between episodes any more); `vo_final` lands before the boom (FINISH_ANIM 3.6 s). 17 new clips,
75 in all. The `sentai_voices` lab checks every colour's special line too, and every new shared line.

## v2 as built (2026-12-04)
- Bot matches (`sentai_match`, 1 person + 5 crew, 6 runs): phase 1 ends at 86-91 s (city 12-18%), phase 3 starts
  at 208-239 s (city 43-58%), matches end at 261-315 s; 3 squad wins (FINAL ATTACK) and 3 kaiju wins (the city at 70%
  in phase 3). The kaiju bot's random mood (how much of its time it spends on the robot vs. the city) decides most of
  it: a city-minded kaiju wins.
- Numbers: kaiju HP `560 + 190 n` (street), `650 + 290 n` (giant), `520 + 235 n` (final form); robot 220 HP, x1.4
  arms / beam and x1.8 cannon after SUPER GATTAI. Buildings take 2-4 hits; a walking giant knocks what's at its feet
  once per 1.7 s; claw / sneeze / slam damage only the 1 / 2 / 2 nearest buildings; the breath beam takes at most 3.
  City target 70%.
- Labs: `sentai_city`, `sentai_foot`, `sentai_hits` (new: hit-stop, impact frames, launchers, juggles, specials,
  title cards, flings, on the host's own screen), `sentai_grow`, `sentai_combine`, `sentai_robot`, `sentai_final`
  (new: the fall and rise, no kneeling in phase 2, the final model, the breath beam), `sentai_super` (new: docks only
  once the final form is out, caption + both voices, the cannon drawn, robot healed), `sentai_finish` (the FINAL
  ATTACK only after SUPER GATTAI, the boom 3.6 s later after the voice line), `sentai_scale`, `sentai_match` (one whole
  match, phases in order), `sentai_net` (a real `--join` client sees phases 1 -> 2 -> 3, the SUPER robot, every
  title card, hit effects, and hears every phase's lines), `sentai_voices`.
- `check_game.sh sentai` flags `lab.sh` and this doc as files outside `games/sentai/` (expected).

## Decisions made (v2)
1. **One continuous match, three phases, per kaiju-squad pair.** With two kaiju (8-12 players) each pair goes through
   its phases on its own; the squad must finish both. Each screen's sky, tint and phase strip follow its own fight.
2. **Phases read by look, not text:** day / sunset / red-night painted sky, warm / red screen edges, the camera pulled
   out further each phase, a three-step strip (STREET / GIANT / FINAL), and the final form's own silhouette and red
   light. Phase 1 starts at the north edge of town (its district; a generated city turns that edge); later phases use the whole city.
3. **The clock:** 7:00, then the city burns (above). The 9:00 machine clock is a backstop for the kaiju.
4. **Specials use existing buttons:** POSE ({use}) arms the special, the next {slap} fires it; posing after a
   launcher makes it MAX. That ties "poses after a combo power up your next move" to the specials.
5. **The launcher is the 4th hit of a chain** (each within 1.3 s), once per 4 s per kaiju; juggles up to 5 pops; a
   juggled or knocked kaiju can't attack (but can't be stun-locked: the launch cooldown).
6. **Team attack:** 3 heroes connecting within 0.8 s or 2 specials within 1.5 s, once per 10 s.
7. **Hit-stop is a picture effect**, not `Engine.time_scale`: on a listen host that would slow the server's physics
   for everyone. The kaiju and robot models (drawn by each screen) hold and shudder; hero bodies keep moving. Only
   hits you're in or near.
8. **Phase 2 ends by a fall, not a kneel**, and the FINAL ATTACK needs SUPER GATTAI (so it's phase 3 only). A robot
   that is rebuilt in phase 3 docks the cannon straight after it assembles.
9. **SUPER GATTAI always uses GOLD's voice**, with or without a GOLD player: the cannon pack is its own mecha.
10. **FULL BURST** needs 3-4 different limbs connecting within 1 s (all of them if fewer than 3 are piloted, so the
    autopilot helps a small squad), once per 8 s.
11. **Captions lost their English subtitles** (one-word cards only); special names are a cut-in band for that fight
    and a floating word for everyone else.
12. **Balance:** city target 70% (was 55%), sturdier buildings and wading giants so the city lasts a 5-7 minute fight.
13. **The camera shots** use the rig's `override_xf` with `override_look`: the view is pointed once and stays yours.
    `--cam` screenshots skip them.
14. **This week's monster is random per match** (was by episode number).
15. **Code split:** `view.gd` (client drawing) and `labs.gd` (labs) moved out of `game.gd`, which had grown to 2500
    lines.

## v3 (2026-12-05, owner playtest: music, foot combat, the mech, the camera)
Owner: "We need different music for this." / "combat stage needs more attacks; the fight feels way too hard with just
punches since the kaiju can launch us around." / "the mech controls and animations are terrible ... the mech's arms
move backwards." / "the constant camera movements for the announcements is jarring."

**Hero moveset (on foot).** Same buttons as every game; the body's own slap / grab / use / crouch are masked during the
fight (`FOOT_MASK`: the body's native slap used to knock teammates and the kaiju's own slap knocked heroes on top of
its claw), so the mode owns them.
| Button | Move |
|---|---|
| {slap} tap | chain: JAB, CROSS, KICK, then the LAUNCHER (4th hit; juggles as before) |
| {slap} hold 0.3 s+ | charge a HEAVY (crouch, a ring in your colour grows); let go: 11-24 damage, shoves the kaiju back and **breaks its tail-sweep wind-up**; full charge "SMASH!" |
| {slap} in the air | DIVE KICK down where you aim: 9 damage, bounces you back up; on a launched kaiju it's another juggle pop |
| {grab} (hold) | HERO BLASTER: a quick shot in your colour where you aim (3D: shoot a launched kaiju), 2.6 a shot, 16 m |
| {crouch} | DODGE ROLL: a 0.3 s dash along the stick (no stick: a back-step), invulnerable 0.42 s |
| {jump} while flung | UKEMI: flip upright in the air, control back, 0.6 s invulnerable |
| {use} | POSE (arms the colour SPECIAL, MAX after a launcher), as before |
Getting launched is gentler: tumbles last 0.55-0.9 s (were 1.35-1.55 s), the claw flings 8.5 m/s (was 10), the tail
sweep 13 (was 15), and anyone just back up from a fling can't be flung again for 0.7 s. Every attack snaps the hero
round to where they aim. Each move plays a Kenney animation on every screen (synced move kind -> `MV_ANIM` ->
the body's `anim_override`); an invulnerable hero flickers. The helmet now rides the head bone (`Cosmetics.mount`).
Bots use all of it: blaster on the way in, a heavy and a jump + dive kick in their 7 s rhythm, a roll out of 3 in 4
tail sweeps, UKEMI 0.15-0.5 s into a fling.

**DAI-YARDOH (the mech).**
- **The arm bug:** the robot faces -Z and its limb pivots hang down -Y, so a POSITIVE X rotation swings a limb
  forward. `pose_robot` used `rotation.x = -k * 1.5` for the punch (and a negative elbow bend, and a negative saber
  raise), so every punch swung the fist up behind the robot's back. Same sign error in the kaiju's claw
  (`pose_kaiju`), which swiped backwards over its shoulder. Both fixed; lab `sentai_mech` measures the drawn fist
  (in front of the shoulder: 2.96 m at guard, 1.23 m wound back, 4.24 m at the punch).
- **Rig:** a waist (Torso) pivot that twists and leans, knees (Shin pivots), elbows; a fighting guard (fists up).
- **Punch:** wind-up 0.42 s (shoulder back, elbow bent, torso turned away), snap 0.09 s, follow-through 0.16 s
  (leaning in), back to guard 0.4 s; it lands at 0.54 s with the fist all the way out (the hit-stop then holds it
  there), steps the robot 1.1 m in, and the impact is where fist meets kaiju. Damage 7 (was 6), cooldown 0.95 s.
- **Guard:** {grab} raises the forearm across the face: 40% off a blow from the front per arm. **PARRY:** guard
  pressed within 0.35 s before a blow lands = no damage, a clang and sparks, and the kaiju's attacks wait 1.4 s.
  Unpiloted arms guard when the kaiju winds up; bot pilots guard on a reaction delay (some parry).
- **EMBLEM BUSTER:** the robot's damage fills the emblem gauge (70 damage; the emblem grows and glows, the key chip
  shows "{use} EMBLEM BUSTER"); any pilot's {use}: it plants its feet, flings its arms wide and rears back (0.9 s),
  then a gold beam pours from the chest for 1.1 s: 30 damage (x1.4 SUPER), heavy hit-stop and shake.
- **Weight:** it accelerates at 6 m/s^2 (stops at 9), turns with its own angular acceleration (1.6 rad/s top), leans
  into the walk, knees bend, the body dips at each footfall, pilots feel each step (a small shake); big blows rock
  it back a little.

**Camera.** The player's camera is never taken any more: no low shots for KYODAIKA, GATTAI / KANSEI, SUPER GATTAI,
the fall and rise, FULL BURST or the FINAL ATTACK (those "shot" effects now only start the clash's slow motion and the
finisher's cut-in). Shake is capped (0.12) and the FOV punch stays. Only pulling out when you become a pilot or a
giant remains (you are 13 m tall).

**Title cards don't stack.** One card at a time: a new one waits until the one up has been readable 0.8 s (the newest
waiting wins, a repeat is ignored); a special's cut-in is dropped while a card is up and cleared by a new one; nothing
over the FINAL ATTACK cut-in; captions clear when the match ends (the result is the game's own announcement); the
round machine's "GO!" is off (`quiet_go`) since FIGHT!! is our GO.

**Music.** Two original instrumentals composed in code (`games/sentai/gen_music.py`: a stdlib MIDI writer, rendered
by fluidsynth with the FluidR3_GM soundfont, MIT, then EQ / compression / -16 LUFS with ffmpeg), CC0, no vocals:
"Cardboard City Brawl" (E minor / G major, 169 bpm, 91 s: distorted guitars, brass stabs, synth-brass lead, rock
drums) for the street (`audio/music/sentai_street.ogg`, manifest set `sentai`), and "DAI-YARDOH, Combine!" (C minor
-> Eb -> F, 145 bpm, 80 s: brass fanfare, timpani, orchestra hits, choir pad, heavy guitars) for the robot fight
(`theme.ogg`). Both loop sample-exact. `gen_theme.py` (the old 16-bar sine/saw theme) is gone.

**Labs.** `sentai_mech` (new, above). `sentai_shot_moves --shot-move=jab|kick|launcher|charge|heavy|blast|dive|roll|special`
and `sentai_shot_mech --shot-move=wind|punch|double|block|bust|walk` freeze the picture mid-move for screenshots.
`--sentai-fill=N` (labs) fills to N players instead of 6, for the squad-size balance sweeps.

**Balance (v3, bot matches, `sentai_match` with `--sentai-fill`, 8 seeds each incl. the classic city).** With the new
moves the heroes beat a v2-HP street kaiju in ~35 s, so street HP went up x1.9 (`SMALL_HP` 1050 + 360 n): phase 1 now
ends at 56-70 s with 5 heroes (by HP), ~85 s with 2-3 (the grow meter). DAI-YARDOH hits as hard with 2 pilots as
with 5 (the autopilot fills in), so a squad of 2-3 won 12 of 12 against the old per-hero giant HP; giant / final HP
are now nearly flat (`GIANT_HP` 1300 + 100 n, `FINAL_HP` 1100 + 90 n). Results: 5 heroes 4 squad / 4 kaiju,
3 heroes 3 / 5, 2 heroes 3 / 5 (all 24 matches end on a win condition, 4-5.3 min). The kaiju bot's mood still decides
most of it (mood <= 0.6, city-minded: the kaiju wins nearly always).

## v3.1 (2026-12-06, owner playtest of v0.25.1 with several people on the dedicated server)
"We tried to play and the game ended immediately. Practice works. I ended up as the kaiju and it walks backwards.
The fight took way too long, the kaiju is super tanky."

**The match ended at once.** The round machine picks the IT in `server_start` (`_next_round` -> `_pick_its`), and
game.gd `server_load_mode` spawns the people's bodies only *after* `server_start`. So the kaiju was picked from
whoever had a body then: the filler bots (BOTS ON: the kaiju was always a bot) or nobody (BOTS OFF: no kaiju, so
`_check_end` saw 0 kaiju alive and gave the squad the win 0.1 s into the fight). Practice "worked" because that
instant end, in practice, starts the rounds over in place (`_practice_again`), and that second pick had everyone.
The real match after practice (and any match without practice) reloaded the mode and hit it again. Fix: Sentai picks
the kaiju again once every person's body is in (`on_player_spawned`, or the first play tick), undoing the first
pick's IT turn; a person who joins during the pre-game is in that pick too. (Grandma's Nap has the same guard,
`_ensure_its`.) Labs `pregame_sentai_2`, `_4`, `_2_off`, `_4_off`: real `--join` clients (not `--bot`), the yard
loads SENTAI, the host calls practice, practice runs 12 s (a kaiju, heroes, no restart), the host's Start match or
everyone READY, then the real match must have a kaiju (a person with BOTS OFF), every person in a role, last 30 s
and end on the city falling. Without the fix `pregame_sentai_2_off` fails ("the real match ended after 0.0 s").

**It walked backwards.** On the street the drawn kaiju took the body's facing plus a half turn (`+ PI` in
view.gd `_draw_kaiju`), but the kaiju model faces -Z like the body: every human-size kaiju (people's and bots')
walked tail first. The giant was right. Lab `sentai_face` (2 kaiju: one driven like a person, a stick sweeping
round with the camera looking elsewhere, one by its bot) measures the drawn snout against the way it walks on the
street and as a giant: before 0.4% (person) / 0.8% (bot) of street samples ahead (mean dot -0.91 / -0.90), after 97% / 91% (giants 100% / 98%). Screenshot
setup `sentai_shot_kaiju [--shot-move=side]` (the host is the kaiju).

**Too tanky for people.** The v3 HP was tuned on bot squads; people land far fewer hits. Both changes only count
the PEOPLE in a squad, so a squad of bots plays exactly as v3 (same HP, no tiring):
- `PERSON_W` 0.55: the kaiju's HP in every phase is the v3 number x the squad's mean weight (a bot 1, a person
  0.55). 5 people: street 2850 -> 1568, giant 1800 -> 990, final 1550 -> 853. 3 people: 2130 -> 1172,
  1600 -> 880, 1370 -> 754. 3 people + 2 bots: x0.73.
- `TIRE`: after 45 s of the street (60 s of the giant, 55 s of the final form) the kaiju takes +1x damage per 12 s
  (15, 15) more, times the squad's share of people. No text; a slow squad still gets there.
Sweeps (`sentai_match --sentai-people=N --sentai-dmg=X`: N filler heroes count as people, the squad's damage x X to
stand in for people's aim) and the bot-only numbers are in the commit message.
