# CRITTER COURT (working title): rocket dodgeball where getting hit turns you into an animal

Design only, nothing built. Status: for the user to review.

> **Phase 2 changes (2026-11-29, owner playtest: "the reloading didn't make sense; in the arena I don't understand
> what is happening").** Built as `games/critter_court/`; where this doc and the code disagree, the code wins:
> - No ROCKET RACK (it was a floor pad): the launcher holds 4 and refills one rocket every 2 s by itself (1.5x
>   faster for the team with fewer humans). An ammo widget (`cc_ui.gd`: rocket pips + a refill bar) replaces the
>   ammo text and the OUT OF ROCKETS line.
> - Getting hit: a big `YOU'RE A <ANIMAL>` banner, then the Pen. In the Pen a red arrow floats over the nearest
>   enemy animal and the ring's edge glows; rules live on the Tab card. Prompts are key chips only.
> - Pete the Possum keeps one job: the stand-in enemy when no enemy animal is in the Pen (after 3 s alone); the
>   arrow marks him. He no longer plays dead.
> - A dead-even buzzer (same humans, same animals made) goes to NEXT HIT WINS for 20 s, then a draw.
> - 2-16 players (8 v 8 on the big court).
The user's idea: "Dodgeball - but instead of throwing balls it's like an rpg and when you get hit you're turned
into a random animal/insect (with attack abilities based on what you are) and sent to an arena. If you defeat an
opposing player in the arena you get to come back to the dodgeball game (Only once)".

Other names, if you don't like this one: **ZOO BALL**, **BAZOOKA DODGEBALL**, **PET SHOP PANIC**.

---

## 1. Core loop and how you win

- **Format:** Teams (RED vs BLUE, hats on), best of 3 rounds, first team to 2. About 75 s a round.
- **The court:** a backyard sport court split down the middle by a low net. You can't cross it: a player-only
  wall, like the Fire Wars fence. Rockets fly over it.
- **The loop:** grab rockets, fire them at the other team with your foam rocket launcher, and dodge theirs.
  **A direct hit turns you into a random animal.** A pet carrier whisks you off to **THE PEN**, a small fighting
  ring beside the court.
- **The Pen:** animals from both teams fight in it. **Knock an enemy animal out of the ring and you turn back
  into a human and get shot back onto your half of the court, once a round.** After that you wear the pet
  **cone of shame**. If you get hit again with the cone on, you stay an animal for the rest of the round.
- **You win the round** when the other team has nobody left on the court (everyone is an animal).
- **At the buzzer:** the team with more humans on the court wins. If that's tied, the team that turned more
  enemies into animals wins. If that's tied too, it's a draw.
- **Nobody is ever out of the game.** An animal with no comeback left still fights in the Pen. It can keep
  enemies from coming back by knocking them out first ("denying" them), and it heckles through proximity voice
  in a squeaky voice.

Why it works for this group: it has a clear goal you can see ("everyone on their side is an animal"),
physics comedy (splash knockback, rocket jumps, ring-outs), blame (human shields, catches, friendly splash),
a gambling moment (the animal roulette), and a COD-Zombies "second chance" loop.

## 2. Teams and player counts (2 to 12)

- **Bots fill the teams to at least 2 v 2 and keep them even**, the way Driveway Hockey does. Two friends get a
  2 v 2 with a bot teammate each. Bots also take the Pen so a lone animal always has someone to fight (see §6).
- **The court grows with the player count** (it's built in `setup_round`, server side, sized from
  `players().size()`; `build_static` builds the largest size and the smaller sizes slide in hedge walls):

| Players | Court (half size) | Rocket racks per side | Golden rockets in the opening rush | Pen radius |
|---|---|---|---|---|
| 2-4 | 9 x 7 m | 1 | 2 | 4.0 m |
| 5-8 | 12 x 9 m | 2 | 4 | 5.0 m |
| 9-12 | 15 x 11 m | 2 | 6 | 6.0 m |

- **Odd numbers:** bots even out the teams. If the user doesn't want a bot at 5 or 7 players, the short team gets
  **one extra comeback** instead (one of its animals can come back a second time). I recommend the bot.

## 3. The launcher: what firing feels like

Everyone holds a **foam rocket launcher** (a cardboard tube with duct tape and a drawn-on skull). It works like
Paintball's marker: it belongs to the mode and isn't a prop you can drop, so the grab button stays free.

| | Value | Why |
|---|---|---|
| Fire | tap {slap}; fires where the camera looks | same as Paintball and the molotovs |
| Rocket speed | 17 m/s, light gravity (3 m/s²) | slow enough to see coming and dodge from mid-court (about 0.8 s across a 9 m half) |
| Rocket look | fat foam dodgeball with fins and a smoke trail; a red ring on the ground marks where it will land | you can read every shot |
| Magazine | 1 in the tube + up to 3 carried | |
| Reload | 0.9 s after each shot (the player shoves a rocket into the tube) | no spam; every shot counts |
| Ammo | walk into the ring around your team's **ROCKET RACK** at your back line: +1 rocket every 0.6 s | taken from Fire Wars' crates (it worked) |
| Opening rush | at the whistle, **golden rockets** sit on the centre line; walk over one to pick it up. Golden = 1.6x splash | the classic dodgeball opening sprint |
| Aim assist | soft, 5° cone, 25 m (half of Paintball's 9°, so pads can still hit) | aim matters, but pads aren't hopeless |
| Out of ammo | "OUT OF ROCKETS: back to the rack" prompt, plus a big HUD pip that flashes once (not every second) | Paintball's OUT OF PAINT fix |

**What a hit does: clear tiers, no hidden numbers**
- **Direct hit** (the rocket's body touches you), or **inside the inner blast** (1.0 m): you **turn into an
  animal**.
- **Outer splash** (1.0-3.0 m): no transformation, but a knockback shove away from the blast (up to 7 m/s, plus
  a small hop) and a 0.8 s knockdown (`p.knock`). Splash shoves you **across the court**, but never over the
  net: the net wall stops you. It can also shove a friend into the next rocket.
- **Your own rocket never transforms you.** Its splash still shoves you: that's a **rocket jump**. Fire at your
  feet while you {jump} to get about 4 m of height. It's a comedy dodge and lets you see over hedge cover.
- **Teammates' rockets** never transform you. Their splash still shoves you (blame).
- **Rocket on rocket:** two rockets that touch in mid-air both pop (a big confetti burst). Rare and wonderful.

**Dodging**
- **Dive:** {use} throws you flat in the direction you're moving, with a 1.4 s cooldown. This is Paintball's
  dive, already built and liked. You get no invincibility frames: you dodge because you really moved.
  Divers lie low for 0.55 s, so a rocket aimed at your chest goes over you.
- {jump} + {sprint} juking, plus **cover**: two low hedges and a stack of lawn chairs on each half (props, so
  splash knocks them over and the cover changes during the round).
  Since 2026-12-05 that is the classic set (seed 0): a real match gets a seed and every round lays a new cover
  set, exactly mirrored between the halves (`games/critter_court/procgen.gd`, docs/designs/procgen.md "Critter
  Court").

**Catching (the dodgeball rule)**
- **Hold {grab} facing an incoming rocket and press it in the last 0.3 s before it reaches you** (it must come
  from within 60° of where you face). You **CATCH** it: it doesn't go off, it's added to your ammo, and **the
  player who fired it turns into an animal**. That's the classic "catch = thrower out".
- If you hold {grab} too early, the rocket explodes on you. Catching is a gamble. It's announced in the feed:
  "CATCH! Sam caught Alex's rocket. Alex is now a GOAT".
- There's no other way to deflect. {slap} is fire, so a "bat it back" move would clash with it.

**Human shield (physics comedy)**
- You can already grab a teammate with {grab}. Hold a teammate up while a rocket comes in and **the teammate takes
  the hit**: they turn into an animal and you don't. Allowed, announced, and blamed on the results screen.

## 4. The transformation moment

It's a 1.2 s beat that everyone can read:

1. **POOF** (confetti burst in the shooter's team colour, `Audio.at("poof")`, a cartoon "boing").
2. A **slot-machine roulette** of animal icons spins above the victim's head for 0.9 s, with a ticking sound,
   and lands on an animal with a "ding". This is the gambling bit: there's always a little "come on, GOAT..." moment.
3. The victim **is** that animal now, standing where they were hit, team-coloured with their hat on top.
4. A **pet carrier** (a box with a grille) drops on them, *thunk*, and a cable whisks it over to the Pen and drops
   them in.
5. Feed line (small, top-right, not a centre popup): `ALEX → CHICKEN (by Sam)`. Only these get big centre
   announcements: the **last human on a team**, a **comeback**, and a **catch**.

**Roulette rules:** the result is random but not mean. You never get the same animal twice in a row in a match,
and a team never has 3 of the same animal in the Pen at once (it re-rolls). The server rolls, so the client shows
the spin and then lands on what the server decided.

## 5. The eight animals

Every animal uses the same buttons: {move} to walk, {jump} for the animal's movement trick, and {slap} for its
attack. Nothing new to learn, and the arena card says one line per animal.

**How they're built:** we have **no Kenney animal models** (checked: `models/` has characters, furniture, food,
nature, etc., but no animals). Every animal is **built from primitives**, the same way **Biscuit the dog** is built
in `scripts/modes/paintball.gd` (`_spawn_dog`, about 10 boxes and spheres with `nocol` decoration). That fits the
toy-diorama style. Each animal is a "parts" list plus a few numbers. Physics is a simple sphere or box per animal.

| # | Animal | Weight (knockback resistance) | Speed | {jump}: trick | {slap}: attack (cooldown) | Good against | Weak against | Built from |
|---|---|---|---|---|---|---|---|---|
| 1 | **BEE** | 0.5x (very light) | fast 7.5 | **Hover**: hold {jump} to float for 1.2 s and drift back over the ring edge (saves itself from ring-outs) | **STING DASH**: a straight 5 m dash; a hit shoves hard (6 m/s) (1.3 s) | snail (gets around the shell), spider | goat, pig shockwave | yellow/black striped sphere, 2 flat translucent wing boxes that flap, stinger cone |
| 2 | **SKUNK** | 1.0x | 6.0 | Plain hop | **STINK CLOUD**: drops a green cloud 2.5 m wide that lasts 3 s. Enemies inside are **DIZZY**: their controls mirror left/right and they move at 70% (4.0 s) | goat and pig (they charge into it and walk off the edge) | bee (flies over), spider (attacks from range) | black box body, white stripe box, big fluffy tail (3 spheres) |
| 3 | **CHICKEN** | 0.7x | 6.5 | **Flutter jump**: up to 3 jumps in the air | **PECK FLURRY**: 4 quick short pecks in front (1.2 m reach, 2 m/s each); the last one shoves 4 m/s (0.9 s) | snail (pecks it out of its shell), skunk | goat, beetle's ball | white sphere, red comb boxes, orange beak cone, stubby wings |
| 4 | **GOAT** | 1.6x (heavy) | 5.0, turns slowly | Plain hop | **HEADBUTT CHARGE**: hold {slap} to wind up (up to 1 s), release to charge; full charge launches its target 11 m/s. **The ring-out king** (2.2 s) | bee, chicken, beetle | snail shell (bounces off), spider web (stopped mid-charge), skunk | grey box body, 4 leg boxes, 2 curved horn cylinders, beard |
| 5 | **SNAIL** | 2.5x | slow 3.5 | none (snails don't jump); instead it leaves a **slime trail** that makes others slide | **SHELL BUNKER**: hold {slap} to hide in the shell. It can't move but can't be shoved, and anything that hits it **bounces off at 1.5x its own speed** (up to 3 s, then 2 s cooldown) | goat, pig, bee dash (bounce them out) | chicken pecks (no bounce from slow pecks), spider (web yank works on the shell) | big swirly shell sphere (two-tone), green body capsule, eye-stalk cylinders |
| 6 | **SPIDER** | 0.9x | 6.0 | **Wall cling**: hold {jump} on the ring rail to stick for 2 s | **WEB SHOT**: a slow web glob (12 m/s, range 9 m). A hit roots the target for 1 s, **then yanks them 3 m toward the spider**. Line it up so the yank pulls them over the edge behind you (2.0 s) | goat (stops the charge), snail | bee (too fast to hit), chicken | black sphere, 8 thin leg boxes (they bob), 4 red eye dots |
| 7 | **PIG** | 1.8x | 5.0 | **Belly flop**: jump, then {slap} in the air to slam down | **SHOCKWAVE**: the flop sends out a 3 m ring that pushes everything outward (5 m/s) and pops bees and chickens out of the air (2.5 s). On the ground, {slap} is a shove | crowds (one flop clears the middle), bee | skunk (dizzy pig rolls off the edge), spider | pink sphere, snout cylinder, ear boxes, curly tail |
| 8 | **DUNG BEETLE** | 1.3x | 5.0 | Plain hop | **ROLL THE BALL**: the beetle always has a big dung ball (a 1.1 m physics ball, 25 kg). {slap} kicks it forward at 9 m/s; it rolls back to the beetle after 3 s (or walk into it). The ball is a real prop, so **everyone** gets knocked around by it, teammates too | chicken, skunk (from range), crowds | snail (the ball bounces back), bee | glossy green-black oval, 6 leg boxes, horn; the ball is a brown sphere with straw bits |

**Balance targets** (for the balance lab, §12): any pairing ends in a ring-out within **6-15 s**. No animal wins
more than **62%** or less than **38%** of its 1-on-1s. Heavy animals are slow and have long cooldowns, light ones
are fast and get thrown far. The rock-paper-scissors loop is roughly: **goat → bee/chicken → snail → goat**,
**spider → goat**, **skunk → heavy chargers**, **pig → crowds**, **beetle → anything standing in a line**.

**Knockback:** every shove is a punched-up impulse on top of the physics, the way Yoga Ball Sumo does it
(`games/bumper/`, from closing speed plus a pop upward), divided by the target's weight. So "this goat sent me 11
metres" always reads clearly.

## 6. The Pen (the arena)

**Layout**
- A round, raised **dirt ring on a wooden platform**: a farm-fair show ring with a white rail fence that is
  **knee-high** (it slows bodies but doesn't stop them, so ring-outs happen) and has gaps. It's 0.8 m off the
  ground over a **mud moat**. Radius from the table in §2.
- **Two hay bales** in the middle (light props that get knocked around), so the ring isn't a flat dish.
- **The pet carrier drop** comes in on a cable from the court side. The **LAUNCH TUBE** (a big cardboard cannon)
  sits on each team's side of the ring and fires returning players back to their half of the court.
- **The ring shrinks:** from 25 s into the round, the outer rail sinks and the dirt crumbles in one ring step
  (−1 m) every 15 s. Tiles flash yellow, then drop. It's the bumper arena's crumble code, so a long round ends
  in a tiny ring and fights end fast.

**How a fight is decided**
- **Ring-out only.** Fall into the mud = you lose that fight. There's **one rule and no health bars**. It's the
  same thing friends already understand from Yoga Ball Sumo and Elevator of Doom.
- **Credit:** the last **enemy** to shove you (attack, ball, bounce, shockwave) within 4 s gets the ring-out,
  using Yoga Ball Sumo's assist rule. If nobody touched you, you fell off by yourself: no credit, shame stat.
- **Falling in:** you climb out of the mud, back into the ring from your team's ladder after **2.5 s**, still the
  same animal. Animals never leave the Pen except through a comeback.
- **Teammates bump each other** (chaos), but only an **enemy** ring-out earns a comeback.
- **When you score a ring-out and still have your comeback:** a **COMEBACK!** sting, you hop into your launch
  tube, and 1.5 s later you're **fired** in a high arc back onto your half of the court. You land human again
  (POOF), with your launcher reloaded (1 rocket) and the **cone of shame** on, plus 1.5 s of protection from being
  turned again (flashing outline). That protection stops someone from getting hit again as they land. It's the
  only invincibility in the game.
- **When you score a ring-out but your comeback is used up** (cone wearers who got turned again): you get a
  **DENIED** credit (the enemy loses their chance to come back for a while) and a point toward the "Apex predator"
  award, but you stay an animal.
- **Fight speed:** about 6-15 s per ring-out (goal). In a 75 s round with 3-4 animals in the Pen, a team should
  get about 1-3 comebacks. That's enough to swing a round, not enough to drag it out.

**"Come back once": how everyone can see it**
- **On you:** the pet **cone of shame** (a translucent cone cylinder around your head in your team colour). Every
  player on the court can see who has used their second life.
- **In the Pen:** animals that can still come back have a small **glowing ticket** on their back ("1 UP"). Once
  it's gone, it's gone. The ticket is how you know whether a ring-out "matters".
- **On the HUD roster** (§9): your team's row of faces. Human = face, animal = animal icon, cone = face with a
  cone, animal with no comeback = grey animal icon.

**Nobody to fight?**
- If an animal is alone in the Pen (no enemy animals) for 6 s, **PETE THE POSSUM** (a bot animal, 1.4x weight,
  slow, plays dead every so often) waddles in. Ringing out Pete counts as a comeback, but it takes longer (he's
  heavy). He leaves when a real enemy animal arrives. This keeps the "come back" chance fair when one team gets
  hit first. Pete's look: grey box body, pink nose, long tail.

## 7. What players on the court see of the Pen

**Recommendation: the Pen is part of the yard, not a separate room.** It sits **raised on the long side of the
court, right at the centre line** (on the net's axis, 4 m back from the sideline). Both teams' cameras face across
the court, so it's always in the corner of your eye, and the raised platform clears the hedges.
- That's free in rendering cost and always readable. It's also funny: you can watch your friend as a chicken
  getting headbutted off a platform while you dodge.
- **Stray rockets can land in the Pen.** A rocket that flies past the sideline can splash animals: knockback only,
  never a second transformation. Shooting into the Pen on purpose to help your teammate's animal win is allowed.
  It's a great blame hijink ("I was AIMING for that").
- **Proximity voice reaches it** (RANGE is 28 m), so the animals' squeaky trash talk is heard on court.
- **Comebacks are visible**: the launch-tube arc lands you on your half, so everyone sees "Alex is back" happen
  in the world, not only in a popup.
- **Optional, M4 only: a small picture-in-picture**, 320x180 in the bottom corner, drawn by a second camera on a
  SubViewport at 15 fps, **only while one of your teammates in the Pen can still come back** and an enemy is
  within 2 m of them. It's off by default in the graphics settings if it costs too much. Recommendation: build the
  physical Pen first and add the PiP only if playtesters say they can't follow the Pen.
- **Animals' camera:** an animal's camera snaps to a Pen camera (fixed high angle, orbit-able). When you come back,
  it flies with your launch arc back to the court.

## 8. Hijinks and comedy moments

- **Human shield** (§3): grab a teammate and hold them up. The blame awards love it.
- **The catch gamble**: a failed catch explodes in your face. A good catch turns the show-off shooter into a pig.
- **Rocket jumps** off your own splash, over cover, and badly into an enemy rocket.
- **Splash shoves** your own teammate into an enemy's rocket (the "assist" goes to the enemy, the shame to you).
- **Splash knocks over** hedges and lawn-chair cover, so the court changes during the round.
- **Stray rockets in the Pen**, accidental or not.
- **The roulette**: "please not the snail" (the snail is secretly strong).
- **A dizzy goat** charging straight off the edge, a pig belly flop that clears its own teammates, a beetle ball that
  rolls back and flattens its owner.
- **Sudden-death half-time event** (one per round, from 40 s, announced with one callout):
  - **SPRINKLERS**: a water jet sweeps the court; it knocks people over (Paintball's sprinkler code).
  - **ROCKET RAIN**: 12 rockets fall in random spots across both halves (red rings first).
  - **STAMPEDE**: 4 harmless cows (built from primitives) walk across the court and knock people over. This one
    is pure chaos.
  - Recommendation: **one event a round, picked at random**, never two. The "too many rules at once" lesson from
    Bomb Squad.
- **The last human standing** on a team gets a spotlight, a drum roll and a big "LAST ONE: ALEX". It's the
  moment friends shout at the screen.

## 9. HUD and prompts

All button text uses placeholders ({slap}, {grab}, {use}, {jump}, {sprint}). Nothing names a key.

**HUD (top, small, always on):**
- Clock and score: `RED 1 – 0 BLUE · 0:52`.
- **Rosters**: two rows of icons (human / cone / animal / grey animal), team-coloured, under the clock. This is
  the whole game state at a glance: when one row is all animals, that team loses.
- **Your ammo**: a rocket in the tube plus pips for what you carry; a reload bar during the 0.9 s.
- When you're an animal: your animal's name and a line about its moves, plus whether your comeback ticket is
  still there.

**Context prompts (`prompt_for`), short and only when they apply:**
- On court, out of ammo: `OUT OF ROCKETS: back to your rack`.
- Near your rack: `Stand here to reload rockets`.
- A rocket coming at you (once, at the first incoming rocket of the round): `{grab} right before it hits = CATCH`.
- Holding a teammate: `{slap} throw · they'll take the next hit`.
- Animal, start of your first time in the Pen: `You're a GOAT. Hold {slap} to wind up a charge. Knock an enemy off to come back`.
- Animal with no ticket: `No comeback left: knock enemies off to stop THEM coming back`.
- Wearing the cone: shown once on landing: `Second life! One more hit and you're a critter for good`.

**Announcements (few, big):** round start ("TURN THEM ALL INTO ANIMALS"), the opening-rush whistle, the
half-time event, a catch, a comeback, the last human on a team, and the round result. Everything else goes in
the small top-right feed. No spam.

**How-to-play card (META.card):**
- goal: "Hit the other team with rockets. Turn all of them into animals before they do it to you."
- how:
  - "{slap} fires a rocket where you look. Reload at your rack. {use} dives out of the way."
  - "Hit? You're an animal in the Pen. Knock an enemy animal off the ring to come back, once."
  - "{grab} right before a rocket hits you to CATCH it: the shooter becomes an animal."
- tip: "Hold your teammate up as a shield. They'll understand."

## 10. Voice effects per animal

Proximity voice is in (`scripts/voice.gd`) and voice effects are being added by another session. This section
gives the presets and how the mode would use them. **The API names must be checked against that session's API
before building.** Recommended shape: **effects are applied on the speaker's own machine, before encoding** (one
effect chain per speaker, so each listener doesn't need a bus per speaker). The server tells a peer which preset
to use: `Voice.set_effect(pid, "bee")`, then `Voice.set_effect(pid, "")` on comeback, round end or results.

| Animal | Preset | Rough recipe (Godot AudioEffects) |
|---|---|---|
| Bee | `buzz` | pitch shift ×1.6 + a fast tremolo/ring modulation around 90 Hz + a light band-pass (the "kazoo" buzz) |
| Skunk | `nasal` | pitch ×1.25, band-pass around 1.2 kHz (a pinched nose) |
| Chicken | `chirp` | pitch ×1.8 (the chipmunk), slight distortion |
| Goat | `bleat` | pitch ×0.9 + a 6 Hz vibrato (the waver) |
| Snail | `slow` | pitch ×0.7, low-pass at 2 kHz, a little reverb (from inside the shell) |
| Spider | `whisper` | pitch ×1.1, high-pass at 900 Hz, a short delay (a creepy double) |
| Pig | `grunt` | pitch ×0.75, light distortion |
| Dung beetle | `radio` | band-pass 300-3000 Hz + bit-crush (a tinny bug radio) |
| Pete the Possum (bot) | none | no voice; plays a hiss sound instead |

- **Cone of shame:** a mild echo preset (`cone`, "talking into a lampshade") while you wear it. Very funny, but
  only if the user agrees; drop it if it's too much.
- The voice HUD's speaker list shows the animal icon next to the speaker's name, so you know who the squeaky voice
  is.
- If the voice-effects API isn't ready when this is built, everything above degrades to no effect and the game
  works the same.

## 11. Bots

They have to really play, because the smoke test is only as good as the bots.

**Court bots (`bot_input`):**
- Pick a target: the nearest enemy in view. Prefer one standing still, one carrying a teammate, or the last human.
- **Lead the shot**: aim where the target will be in the flight time (distance / 17 m/s), with ±0.4 m error that
  grows with distance. Fire when the reload is done.
- **Dodge**: every tick, check rockets heading at the bot (closest approach under 1.2 m within 0.7 s) and dive
  sideways to their path. Reaction time is random, 0.15-0.45 s, so bots miss some.
- **Catch**: 15% of dodgeable rockets are a catch attempt instead (timing ± random error), so bots sometimes fail
  their catches.
- **Ammo**: go to the rack when they have 0 rockets. During the opening rush, run at the nearest golden rocket.
- **Positioning**: strafe left/right along a line 3-5 m back from the net and use cover now and then.

**Pen bots (also how Pete the Possum is driven):**
- Go toward the nearest enemy animal, keeping themselves between it and the ring centre (push outward, never
  inward).
- Use the attack when the enemy is in range (goat: wind up at 4 m; spider: fire at 6-9 m; snail: shell up when an
  enemy charges or dashes at it; pig: flop when 2+ enemies are within 3 m).
- Back off from the edge (stay at least 1.2 m inside it).

## 12. Labs (headless tests that prove it works)

1. **`critter_rocket`**: the rules of a hit. A direct hit transforms the victim. Outer splash knocks them back
   about 3-6 m and doesn't transform. Your own rocket gives a rocket jump of 3.5 m or more and no transform. A
   teammate's rocket doesn't transform. A timed catch transforms the shooter and adds a rocket. A catch 0.5 s
   early explodes on the catcher. A human shield transforms the held teammate, not the holder. The net wall stops
   a splash-launched player (they never cross).
2. **`critter_pen`**: the comeback rules. An enemy ring-out within 4 s of a shove gives credit. A comeback puts
   the player on their own half, human, with a cone and 1.5 s of protection. A second hit with the cone gives a
   permanent animal. Ring-outs by an animal with no ticket count as DENIED and don't bring it back. A teammate's
   ring-out gives nothing. Pete shows up after 6 s alone and leaves when an enemy arrives.
3. **`critter_balance`**: a round-robin of every pair of the 8 animals, 1-on-1 Pen bots, 20 fights per pairing
   with random starting spots. Pass: every animal's win rate is 38-62%, the median fight is 6-15 s, and no fight
   lasts over 30 s (the shrinking ring guarantees an end). Prints a win-rate table for tuning.
4. **`critter_match`**: full matches with bots at **1 v 1 (filled to 2 v 2), 3 v 3 and 6 v 6**. Each must end
   with a winner or a draw, every round must take 40-75 s, and the 6 v 6 must see at least one comeback and at
   least one catch over the match. It also checks that the roulette never repeats a player's last animal.

Plus the kit's own `--lab=smoke` (from `tools/check_game.sh`).

## 13. Build plan

It's a kit game: `games/critter_court/game.gd`, `extends "res://scripts/modes/round_mode.gd"`, Teams.

**M0: engine checks (half a day, no gameplay)**
- **How an animal moves.** Recommended: **each animal is a vehicle the player is seated in with `no_exit`**,
  driven by the mode through the `vehicle_step(v, dt)` hook (`scripts/entities/vehicle.gd:401`, the same way
  Yoga Ball Sumo drives its balls). The mode then owns speed, weight, jumps and attacks, and the player's own
  movement code isn't touched. The rider's visual is hidden on clients (the mode already resizes player visuals
  in Paintball's BIG HEAD, `_scale_head`). The animal's parts are its look, and the hat goes on top.
- Check whether `give_vehicle` can take a parts/mass override from the mode. If it can't, that needs **one small
  shared change**: a generic `"critter"` preset in `vehicle.gd` that accepts `parts`/`mass`/`ride_h` from the
  spawn data. Ask the orchestrator; it's the only core change this game needs.
- Check the voice-effects API (names, whether the effect is on the speaker's or listener's side).

**M1: rocket dodgeball (playable without animals)**
- Court (3 sizes), net wall, racks, cover props, the opening rush.
- Launcher: fire, reload, ammo, arc, landing ring, splash tiers, rocket jump, dive, catch, human shield.
  Reuse Paintball's shot code (`aim_shot`, `_tick_shots`, the segment-hit test) as a pattern; copy it into the
  game, don't import across modes.
- When hit you're simply "out" on a bench for now. The win condition, HUD rosters, card and court bots.
- Labs: `critter_rocket`, `critter_match` (court only). **Playtest point: is the rocket dodgeball alone fun?**

**M2: the Pen with 3 animals (goat, chicken, snail)**
- The Pen platform, mud, rails, hay bales, shrinking ring, carrier drop, launch-tube comeback, cone, ticket,
  credit rule, Pete the Possum, Pen bots, animal camera.
- The roulette (only those 3 animals).
- Lab: `critter_pen`. **Playtest point: does the comeback loop feel good, and do the court players follow the Pen?**

**M3: all 8 animals and balance**
- Bee, skunk, spider, pig and dung beetle, with their looks.
- Lab: `critter_balance`; tune until it passes.

**M4: polish**
- Voice presets, the half-time events (sprinklers, rocket rain, stampede), awards, sounds, feed, the optional PiP,
  `level.png`, controller wording check (`--pad` screenshots), DESIGN.md entry.

**Awards** (`award(...)`): **Zookeeper** (most players turned into animals), **Butterfingers** (failed catches,
shame), **Human shield** (shame for the holder, sympathy for the shield), **Comeback kid** (came back and was still
human at the end), **Apex predator** (most Pen ring-outs), **Fell off all on their own** (shame: Pen self-falls),
**Friendly fire** (shame: teammates shoved into enemy rockets).

## 14. Risks and open questions (each with my recommendation)

1. **Can a hidden rider in a vehicle feel like being an animal (camera, hitbox, name tag)?**
   → Prototype it first in M0. If the vehicle approach fights us, the fallback is a mode-side "critter" prop the
   player's input drives (Biscuit-style), with the player parked out of sight. The vehicle approach is preferred:
   `vehicle_step` exists and is proven in Yoga Ball Sumo.
2. **Will people understand two places at once (court + Pen)?** This is the Bomb Squad risk.
   → Keep each place to **one rule**: court = "hit them", Pen = "knock them off". The Pen sits physically next to
   the court, the roster icons show the whole state, and the card says it in 3 lines. Build M1 and M2 separately
   and playtest each.
3. **Direct hits only, or any splash, to transform?**
   → Direct hit or the 1 m inner blast. With any splash, rounds would end in 20 s and dodging wouldn't matter.
4. **Should a catch send the shooter to the Pen (harsh)?**
   → Yes. It's the famous dodgeball rule and the timing window is tight (0.3 s), so it stays rare and memorable.
   If playtests show catch spam, shrink the window to 0.2 s.
5. **Snowballing: the team that gets hit first has fewer shooters.**
   → The comeback is the catch-up mechanic, and more of the losing team's animals are in the Pen, so they get more
   chances at it. Pete makes sure a lone animal isn't stuck. If it still snowballs, the rack refills faster for
   the team with fewer humans (+50%).
6. **Rounds that stall with 1 v 1 hiding behind cover.**
   → The shrinking Pen forces comebacks to resolve, the half-time event (rocket rain / stampede) flushes cover,
   and from 60 s the net slides 2 m toward the side with more humans ("SUDDEN DEATH: the court shrinks").
7. **Is a random animal unfair?**
   → The balance lab holds every animal to 38-62%. Short fights mean a bad roll doesn't last. The no-repeat rule
   keeps it fresh. The gambling feel is part of the fun this group likes.
8. **Performance at 12 players: rockets, splash, 6+ animals with many parts.**
   → Each animal is about 10 cheap primitives (Biscuit's budget). There are at most about 12 rockets in flight.
   Splash is one distance check per player. The PiP is optional and off by default. Measure in `critter_match` 6 v 6.
9. **Voice effects may be annoying or not ready.**
   → Ship them behind the existing voice settings (a "Silly voice effects" toggle, default on). The game doesn't
   depend on them.
10. **Can friendly animals ruin their teammates' comeback?**
    → They can bump them (chaos) but never "score" on them, so it's a joke, not a grief tool. If it becomes a
    grief tool, cut friendly knockback in the Pen to 50%.

---

## Pitch (for your phone)

1. Rocket-launcher dodgeball, RED vs BLUE: tap to fire foam rockets over the net, dive to dodge, catch one to send the shooter away.
2. Get hit and a slot machine turns you into a random animal: bee, skunk, chicken, goat, snail, spider, pig or dung beetle.
3. Animals fight in a little show ring next to the court: knock an enemy into the mud and you're cannoned back into the game, once.
4. Comeback players wear the cone of shame; human shields, rocket jumps and squeaky animal voices do the rest.
5. Last team with a human on the court wins; best of 3, about 75 s a round, 2-12 players.
