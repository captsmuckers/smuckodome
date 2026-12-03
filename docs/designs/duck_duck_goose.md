# DUCK DUCK GOOSE: picnic-blanket races, and the loser gets roasted (design only, nothing built)

Add-on game `games/duck_duck_goose/`, **Free-for-all**, best of 3, 2-16 players (16 since phase 2, 2026-11-29; the build notes at the top of `game.gd` list what changed then). Written 2026-11-28 by a
design-only session from a friend's idea: *"duck duck goose, 3-4 rounds of a goose in play, final goose gets
roasted"*. Grounded in `games/lawn_chairs/game.gd` (seat spring, collision exceptions, yank-off tug, slap-back
for sitters), `scripts/entities/player.gd` (SPEED 5.5, sprint x1.45 = 8 m/s, JUMP 5.2, REACH 2.0, STRENGTH
420 N, grab limit on people 5 s, slap = 6 m/s shove + `knock(0.8)`), `games/ready_or_not/game.gd` (grab-to-tag,
`_fx_all` client RPC pattern, per-viewer tag hiding), `scripts/voice.gd` / `mode.gd` (`voice_effect`,
`voice_level`, `voice_range_boost`), `round_mode.gd` (`end_round(ids)` accepts several winners; first to 2
round wins), and the Kenney kits on disk.

---

## 0. Decisions in one screen

| Question | Decision |
|---|---|
| Format | Free-for-all, best of 3 (the kit's normal round machine). **Each round is one whole picnic:** 4 goose races, then the roast. |
| Strikes or points? | **Strikes** in the circle (they only decide who gets roasted), **roast points** in the finale (they decide who wins the round). Two numbers, never at the same time. |
| Who wins a round | **The top roaster**, unless **the Goose escapes** into the kiddie pool, then the Goose wins the round. Pure hybrid of the sketch's A and B. |
| The race | Changed from the sketch: **both run home in opposite directions** ("RACE HOME"). First butt in the empty spot wins. Fixes seat-camping, adds a head-on crossing at mid-lap. |
| Catching | No tag-catch. You *physically* stop the other runner: slap them over at the crossing, grab and hold them, or yank them off the seat in the 0.5 s settle window. |
| Seated players | Locked in their spot. Can **flinch** ({jump}) and **stick a leg out** ({slap}, once per race). Can't grab, can't leave, can't be shoved out. |
| 9-12 players | **Two blankets** racing side by side, 4 races each, then **two Final Geese** on one grill. |
| 2-3 players | Filler seats (a lawn gnome, Biscuit the dog) so there's something to duck. |
| Voice | New `honk` preset (engine ask). Racing Goose and Final Goose honk. Fallback until it lands: `helium`. |

---

## 1. The one-liner and the verb

**Verb: react, then race.** Everyone knows the rule from kindergarten, so nobody has to read: *sit in the
circle, get slapped on the head, run*. The SmuckoDome twist is in the two words the friend gave us:

1. It's a **physics** race around a crowded picnic blanket with friends sticking their legs out.
2. The worst player isn't just "out", they're **dressed as a goose and put on a giant barbecue**, and the
   whole lobby throws condiments at them while they try to waddle to the kiddie pool.

Why it isn't a copy of Lawn Chairs (the closest game): Lawn Chairs is a scramble for too few chairs at a
random signal. Here **one person controls the signal** (the Picker) and only two people move at a time, so
it's a spotlight game: 10 friends watching 2 friends sprint, then everyone gets to be violent at the end.

---

## 2. Format, scoring and who wins

### A round (about 75-85 s)
```
SIT DOWN (3 s)  ->  4 x [ PICK (5-12 s)  ->  RACE (4-7 s)  ->  RESULT (1.5 s) ]  ->  REVEAL (3 s)  ->  ROAST (15 s)  ->  round winner
```
That's 60-90 s depending on how much the Pickers stall. A bit over the kit's 75 s guideline; worth it,
because the roast is the payoff (see Risks).

### Strikes (the circle)
- **The Picker loses a race: +1 strike**, and they pick again.
- **The Goose loses a race: no strike**, but they become the new Picker (the risky job).
- **Stalling** (the pick timer runs out, see 4.4): +1 strike.
- **Left standing**: whoever is Picker when the 4th race ends takes +1 strike. Every race matters, and
  being Picker at the end is a hot potato.
- Strikes are **visible on your body** (feathers, see 7), and on the HUD.

### The Final Goose
- **Most strikes this round.** Tie: whoever got their last strike most recently ("freshest goose").
- Strikes reset every round, so a bad round 1 doesn't doom you for the match.
- 9-12 players (two blankets): the top striker **of each blanket** is a Final Goose. Two geese, one grill.

### Roast points (the finale) and the round winner
- Bottle hit on a Goose **1**, pie hit **2**, throwing a grabbed Goose back onto the grill **3**.
- **The Goose reaches the kiddie pool: the Goose wins the round** (with two geese, whoever gets there).
- **Otherwise the top roaster wins the round** (phase 2, 2026-11-29: a tie goes to whoever reached the score first; nobody sauced it = the roaster with the fewest strikes, then most races won, so every round has one winner).
- **Race wins buy roast ammo.** Every race you win (Picker home safe, or Goose home first) puts **a pie** by
  your spot on the blanket, max 3. Bottles are free from the condiment tables, **pies only come from your own
  stash**. So playing the circle well is how you win the roast, and the circle isn't just "avoid losing".

### The match
Kit standard: first to 2 round wins. Round 3 is always played if nobody has 2.

---

## 3. Scaling 2 to 12

Seats are spaced **1.6 m apart** around the circle (room for a running lane between neighbours' knees), with
a minimum radius so small circles still have a real lap.

| Players | Blankets | Seats per blanket (players + fillers) | Seat radius | Lane radius | Lap length | Races per round |
|---|---|---|---|---|---|---|
| 2 | 1 | 1 + 2 fillers | 2.6 m | 3.8 m | 24 m | 4 |
| 3 | 1 | 2 + 2 fillers | 2.6 m | 3.8 m | 24 m | 4 |
| 4-5 | 1 | 3-4 + 1 filler (4 only) | 2.6 m | 3.8 m | 24 m | 4 |
| 6-8 | 1 | 5-7 | 2.6-2.8 m | 3.8-4.0 m | 24-25 m | 4 |
| 9-12 | 2 | 4-6 each (the Picker stands) | 2.6 m | 3.8 m | 24 m | 4 per blanket, at the same time |

- Seated count = players - 1 (the Picker stands). `ring_radius(c) = max(2.6, c * 1.6 / TAU)`.
- A lap at full sprint (8 m/s) is ~3 s; with the Goose's get-up, a crossing and the sit, a race lasts ~4-6 s.
- 2 players: the Picker always gooses the one person, but they still tap gnomes first, and the *timing* of the
  slap is the whole game (plus flinch baiting, 5.3). Fine for a duel.
- Two blankets: placed 14 m apart, each with its own Picker and HUD line; you only see your own blanket's
  prompts. The camera frames your blanket. They finish at about the same time; whichever finishes first waits
  with a "waiting for the other blanket" line (max 10 s, then its last race is skipped).
- The grill tuning (rim height, pool distance, heat) scales with roasters too: see 6.6.

---

## 4. The circle

### 4.1 The yard and blanket (physically)
A summer backyard: fence, `Build.surround` houses, two picnic tables with condiment bottles (they also serve
as the roast ammo tables), the giant kettle grill and the kiddie pool(s) off to one side, already visible the
whole round, smoking. Everyone can see where this is going.

- **The blanket**: a red-and-white check disc (a flat `Build.cyl` with a checker shader or ground paint),
  seat cushions at each spot (flat `Build.cyl`, colour-matched to the sitter's player colour so you can find
  "your" spot).
- **The running lane**: a mown grass ring just outside the cushions (radius seat+0.6 to seat+2.0), a slightly
  lighter green with **painted chevrons** (`Build.paint`) pointing clockwise. Outside the lane: a low hedge or
  a ring of picnic junk (coolers, baskets) so runners don't drift out wide.
- **No cutting through the middle.** An invisible ring of 2 m tall pillars sits between the cushions (static
  colliders) and a big picnic spread (pies, watermelon, a cake, all from `models/food`) fills the centre. The
  seated players have collision exceptions with the pillars. You physically can't cut, so we never need a
  "NO CUTTING" rule.

### 4.2 Sitting (reused from Lawn Chairs)
- Each seat is a **seat point** on a static cushion instead of a chair prop. Reuse `_seat` / `_unseat` /
  `_seat_tick` / `_sep_tick` from `games/lawn_chairs/game.gd` almost as-is: snap the body to the seat point,
  a spring (`K_SEAT`, `D_SEAT`) holds it there limited to a grip force, collision exceptions for the cushion,
  `_sep` cleanup once they're apart.
- Differences from Lawn Chairs:
  - **Grip is much higher** (GRIP 900 N, above any single grab) once the seat is *settled*: seated players
    can't be dragged out by bored friends. Only during the 0.5 s settle window (4.6) is the Lawn Chairs grip
    (370 N) and its yank-off tug used.
  - The seat point is lower (cross-legged on the ground, body centre ~0.55 m), facing the circle centre.
  - Lawn Chairs' "sit pose" engine ask (pose bit 32) is what makes this look right; until then sitters
    stand on their cushion, which is fine.
- At SIT DOWN each player is placed on a seat (no scramble): random order, but never next to the same
  neighbours two rounds running. The first Picker of the round: whoever has the **fewest round wins**
  (round 1: random), spawned standing in the lane.

### 4.3 The Picker
- Walks the lane **clockwise** (the chevron way). Walking only: sprint is disabled for the Picker while
  picking, so they can't sprint-then-goose for a free head start. (They get sprint back the moment they
  goose.)
- **{grab} on a seated head = "DUCK."** A soft quack, a squash-and-stretch pop on the head, a little feather
  puff. The mode catches the grab-button press itself (button bit 2 edge + nearest seated player within 1.6 m
  in front) and immediately releases any real grab on a seated player, so it never depends on how the grab
  overhaul ends up holding things.
- **{slap} on a seated head = "GOOSE!"** A big honk, a feather explosion, the screen shakes for the goosed
  player, and the race starts.
- **At least 2 ducks before a goose** (the first slap before that is just a slap: a wobble and "Duck first!").
  Tapping the same head twice counts once.
- Fillers (2-4 players): the lawn gnome and **Biscuit** sit in the circle. You can duck them (gnome: a
  ceramic "tonk"; Biscuit: a happy bark). Slapping them does nothing except Biscuit licks you (0.5 s
  stagger). They count as ducks.

### 4.4 The pick timer (the Picker never picking)
- The Picker has **10 s** from taking the job to goose someone. At 6 s a ticking sound starts and the
  prompt shows a countdown. At 10 s: **STALLING**: +1 strike, and the Picker's next tap is forced to be a
  goose (the mode treats the next {grab} as a {slap}; if they tap nothing for 2 more seconds, the nearest
  seated head is goosed for them).
- The race then runs normally: a stalled Picker still has to win the race.

### 4.5 The Goose gets up
- When goosed, you're **popped half-up** (feathers fly) but still on the cushion. **Press {jump} to get up
  and run.** Fast reactions are the skill.
- If you don't press it within 0.7 s, you're auto-launched up anyway (no AFK can stall a race).
- Getting up releases the seat; your empty cushion **locks** (a red ring around it) until a runner has
  almost done a lap (4.6).
- The Goose gets a **GOOSE RUSH**: x1.10 run speed for the race (feathers trailing), to offset the
  Picker's head start. Tuned by the `ddg_balance` lab.

### 4.6 The race: RACE HOME
- **Picker runs clockwise, Goose runs counter-clockwise** (the other way round), both a full lap back to the
  Goose's empty cushion. First to sit in it wins.
- The lap is tracked by **unwrapped angle** around the blanket centre, per runner, only counting progress in
  *your* direction. Running the wrong way gives "WRONG WAY" and no progress.
- **The seat unlocks for a runner at 85% of their lap.** Before that, {use} at the seat does nothing ("Go
  all the way around!"). This is what kills seat camping: the Goose can't just stand at their own cushion.
- **{use} within 1.4 m of the unlocked seat: SIT.** (`SIT_R` from Lawn Chairs.)
- **The crossing.** Running opposite ways, the two meet around halfway, at full speed, in a 1.4 m lane.
  Everything is legal: a slap there knocks the other over for 0.8 s (that's ~6 m of lap at sprint, so it
  decides races), a grab holds them back (but you're not running either, and they mash {jump} to break free,
  the normal 5 s person-grab limit shortened by mashing), or you just dodge round each other. This is the
  moment people will scream on voice.
- **Max race time 10 s.** If nobody sits by then: whoever has **more lap progress** wins ("photo finish").

### 4.7 Edge cases
| Case | Rule |
|---|---|
| **Tackle right at the seat**: both arrive at once | Same tick: the one closer to the cushion centre sits; still equal: the Picker sits ("tie goes to the Picker"). |
| Arriving a moment late | The first sitter is in a **0.5 s settle window** with Lawn Chairs grip: the loser can grab and yank them off (Lawn Chairs' `TUG_MIN` 0.8 s rule shortened to 0.3 s, or 3 fast slaps). If they're yanked off and the yanker sits, the yanker wins. After 0.5 s: "SAFE!", the seat locks. |
| Goose grabs the Picker and holds them past the time limit | The 10 s race timer and photo-finish rule still apply. Holding someone also means you aren't running. |
| A runner gets knocked out of the lane (over the hedge) | Nothing special: they run back. Below `kill_y` or outside the yard for 1.5 s: respawned at the lane spot where they left, with their progress. |
| Picker disconnects mid-pick | Next Picker is a random seated player, no strike given. |
| Goose / Picker disconnects mid-race | The other one wins the race; their seat is removed and the ring re-spaced at the next pick. |
| A seated player disconnects | Their cushion disappears at the next pick (never mid-race). |
| Somebody joins mid-round | They spectate the circle from the side (they can heckle in the roast as a roaster, with no stash). |
| AFK | Picker AFK: the pick timer (4.4) handles it. Goose AFK: auto-launch, then the bot brain runs their race (shown "(autopilot)"). Two AFK races in a row: bot brain for the rest of the round. |

### 4.8 What seated players can and can't do
**Can:**
- Talk (proximity voice, everyone's close on a blanket) and look around.
- **Flinch: {jump}** (5.3). Do it at the wrong time and you're the Goose.
- **Stick a leg out: {slap}** while a runner passes behind you. A sneaker pokes outward into the lane for
  0.35 s; a runner whose feet cross it is **tripped**: a faceplant (`knock(0.7)` plus a forward stumble
  impulse) and a "WHUMP". Rules:
  - Once per race per seated player. A whiff (nobody tripped) still uses it.
  - Each runner can only be tripped **once per race** (after that they're "feathered up" and hop over legs),
    so 10 seated friends can't keep someone down.
  - The leg is drawn with a big sneaker so everybody sees who did it.
  - You can't trip during the pick (the Picker walks behind you all the time).

**Can't:**
- Leave the seat (only a goose slap or a flinch gets you up), grab anyone, be dragged off a settled seat, or
  block the lane with your body (seated players are outside the lane, the pillars do the rest).

---

## 5. Readability

### 5.1 Who's who
- **The Picker**: wears an oversized yellow **foam finger** (box + cylinder, attached to the right hand) and
  has a **yellow ring** on the ground under them. Their name shows big in the HUD ("PICKER: Sam").
- **The Goose** (during a race): a **red ring** under them, a puff trail of feathers, a red outline/tint, honk
  voice. Plus the GOOSE RUSH speed.
- **The empty cushion**: a pulsing **red ring** while locked, which turns **green** for each runner once
  they hit 85% (each client sees it green only for themselves when they're the runner; spectators see a
  green ring once *either* runner can sit).
- **Strikes**: feathers on your body (section 7) and in the HUD.

### 5.2 Which way to run
- Lane chevrons painted clockwise (the Picker's way). The Goose's direction is shown on the Goose's own
  screen by a **big red arrow** stuck in the ground in front of them at the moment they get up, and in their
  prompt ("RUN THE OTHER WAY").
- While racing, **the chevrons ahead of each runner light up** in their colour (yellow for the Picker, red for
  the Goose), so a spectator can see both directions at once. Client-side: the mode sends the two runners'
  ids and directions once at race start (a `_fx_all` call, like Ready or Not), and each client lights the
  chevrons from the runners' positions.
- The HUD race line shows both progress bars.

### 5.3 Voice fake-outs and the flinch
Proximity voice is on, the whole circle is within earshot, and the Picker will shout "GOOSE!" while tapping
a duck. The rule that makes that matter:
- **Only the {slap} is a goose.** If you press **{jump}** when you weren't goosed, that's a **FLINCH**: you pop
  up, and **you're the Goose now**, with the Picker already sprinting (they get the race start with no
  get-up delay for you). "You asked for it."
- A flinch only counts while the Picker is within 4 m of you (so a nervous hop on the far side of the
  blanket while nobody is near is just a little hop).
- That makes the Picker's voice a weapon, and makes reaction speed (press {jump} the instant you're slapped)
  a skill. Shame award: "Flinched".

---

## 6. The roast finale

### 6.1 The reveal (3 s)
"THE FINAL GOOSE IS... **ALEX**!" (big announce). A drumroll, a spotlight, a feather burst, and the Goose
costume pops on (section 7). Their voice switches to `honk`. The Goose is placed in the middle of the
**giant kettle grill**; everyone else is placed at the **SAUCE LINE** (a painted ring 4 m from the grill rim)
next to their own pie stash, which is brought over from their spot on the blanket.

### 6.2 The grill
- A huge black kettle grill: 6 m across, the cooking surface 1.0 m off the ground, a rim 0.5 m above the bars,
  the lid open and standing up behind it (a wall on one side). Built as static boxes and cylinders with the
  look on top; glowing orange grill bars (an emission material) and smoke (`Fx` steam puffs).
- **Heat**: standing on the grill bars cooks you: **doneness +5 per second**, sizzling feet, and you do little
  automatic hot-foot hops every 0.6 s (small 2 m/s pops) that make running on the grill clumsy.
- The rim is easy to hop out over (with {jump}), so getting off the grill is easy; staying off it is the hard
  part.
- **The meat thermometer**: a giant thermometer is stuck in the Goose's back (a model attached to them), with a
  red column that rises with doneness. That's the doneness meter, readable from anywhere without floating text.
  It's also a HUD bar.
- Optional (M4): **Uncle Rick** in a KISS THE COOK apron behind the lid with a huge spatula, a normal-size
  cameo from the Big Rick boss design. He shouts the reveal and "ORDER UP!", and swats a Goose that climbs onto
  the lid back down. Decoration plus one swat; nothing depends on him.

### 6.3 The Goose's job: get to the pool
- **Win: touch the water of a kiddie pool** (2 pools on opposite sides of the yard at 4+ players, 1 pool at
  2-3 players; 10-14 m from the grill, see 6.6). Splash, "THE GOOSE IS LOOSE!", round won.
- **Lose: doneness reaches 100** (ROASTED) or **the 15 s clock runs out** (the lid slams: "DINNER'S READY!").
- The Goose's moves (no new buttons):
  - **{use} HONK**: a shockwave that shoves everyone within 3 m away (5 m/s) and breaks any grab on you. 3 s
    cooldown. **Your real voice makes it bigger**: the radius grows to up to 4.5 m with your `voice_level()`
    at the moment you press it, so screaming into your mic is a strategy. Bots and players without mics get
    the base honk.
  - **{slap} WING SMACK**: a normal slap at 1.5x the shove.
  - **{jump} in the air again: FLAP**, one extra small jump (3 m/s) per airtime. Gets you over a roaster's
    head, or over the rim.
  - **Wriggle**: any grab on the Goose breaks after 1.2 s on its own (with a honk), and that roaster can't grab
    the Goose again for 3 s.
- Doneness from roasting **stays**: it doesn't go down on its own.

### 6.4 The roasters' job: keep it on the grill and sauce it
- **Ammo**:
  - **Ketchup and mustard bottles** (`food/bottle-ketchup`, a yellow-tinted copy for mustard), free from the
    two condiment tables (8 on each, they refill one every second). A hit on the Goose: **+6 doneness**, a
    small shove, a splat of sauce on them, **1 roast point**.
  - **Pies** (`food/pie`), from **your own stash** only (the races you won, max 3): a hit **knocks the Goose
    over** for 0.8 s and adds **+10 doneness**, **2 roast points**.
  - **Water balloons** (a blue sphere, 4 on each table): a hit **launches** the Goose hard (9 m/s) but
    **cools it, -12 doneness**. Throw it from the pool side to blast the Goose back toward the grill, or
    hand the Goose a free cool-down by accident. Shame award "Accidental Firefighter".
- **Body-blocking and grabbing**: roasters may step over the sauce line. Grab the Goose and **throw it back
  onto the grill** (a charged throw that lands on the bars): **3 roast points** and "BACK ON THE GRILL!".
  The 1.2 s wriggle limit means you have to grab and throw fast.
- Throws use the normal aim and arc preview. Hits are counted on the server with `on_splat` and the props'
  `last_toucher` meta.

### 6.5 The end of the roast
- **ROASTED**: the Goose goes golden brown (tint), a puff of smoke, an apple (a red sphere) pops into their
  beak, they lie on a giant platter for the results card. The top roaster's name in the announcement:
  "ROASTED! Chef of the round: SAM (9)".
- **ESCAPED**: splash, honks, the Goose wins the round. The roasters' points don't matter this time (they still
  count for the match awards).
- With **two geese**: either goose escaping wins the round for that goose (both escape: both win). Both
  roasted: top roaster. Geese can help each other (smack a roaster off the other one) or fling each other
  into the bars. The roast clock goes to 18 s.

### 6.6 Roast scaling (target: the Goose escapes about 1 time in 4)
| Roasters | Pools | Pool distance from grill | Roast time | Heat per second | Bottle doneness |
|---|---|---|---|---|---|
| 1-2 | 1 | 14 m, and the rim is 1.0 m (needs a jump + flap to clear) | 15 s | 5 | +10 |
| 3-5 | 2 | 12 m | 15 s | 5 | +7 |
| 6-8 | 2 | 11 m | 15 s | 5 | +6 |
| 9-11 (2 geese) | 2 | 10 m | 18 s | 5 | +5 |
The `ddg_roast` lab measures the escape rate with bots per row and these numbers are the knobs.

As built (2026-12-03 tuning): two geese (9+ players) have their own rows, picked by the number of geese, with
**one pool** and a **9 s** roast: up to 11 roasters the pool is 18 m out with a 1.1 m rim, 12+ roasters 14 m and
0.8 m. Bot labs: either goose escaping in 27-40% of roasts at 9-16 players (it was 52% at 12 and 85% at 9-10).

---

## 7. The goose costume and the strike feathers

There's no goose model in the Kenney kits on disk (checked `models/*`), so it's built from primitives plus a
few wearables we already have, attached to the player's body on every client:
- **Strike 1**: one white feather stuck in your hair (a flattened white `Build` box, tilted).
- **Strike 2**: a duck bill: `wear/snout` tinted orange on your face.
- **Strike 3+**: little white wings on your arms (flat boxes on `_arm_l` / `_arm_r`), more feathers.
- **Final Goose**: the full costume: the body tinted white, the orange bill, orange flipper feet (flat boxes),
  a tail tuft (`wear/tail_a` tinted white), the wings, and the meat thermometer in the back.

Sync: the mode sends `strikes[pid]` and "goose" to clients with a mode RPC (`_fx_all`, the Ready or Not
pattern) whenever they change, and late joiners get the full table on spawn. The client attaches the pieces
as children of the player's visual node. Ask the look-characters session for the right bone/attachment
point names once their character rework lands; until then the pieces sit on the body node (they'll be a
bit off on custom looks, which is still funny).

---

## 8. Hijinks and blame

The moments we're designing for:
- **The crossing slap**: both runners meet mid-lap at full speed. One slaps, one eats grass.
- **Leg out at the seat**: the Picker is a metre from the cushion and a friend trips them. The Goose wins by a
  hair. Everyone saw whose sneaker it was.
- **The bait**: "goose... goose... GOOSE!" on voice, and the nervous friend flinches into a race they're
  already losing.
- **Revenge goosing**: the new Picker gooses the person who just gooses them, every time.
- **Settle-window yank**: the loser arrives 0.2 s late and rips the winner off the cushion.
- **Back on the grill**: a roaster catches the Goose at the rim and hurls them back onto the bars.
- **The firefighter**: a water balloon meant to blast the Goose back instead cools them and they reach the
  pool.
- **Screaming honk**: the Goose screams into the mic, the honk clears 4 roasters.

### Awards (results card)
| Award | For | Kind |
|---|---|---|
| Top Chef: %s (%d roast points) | most roast points over the match | fame |
| The Goose Is Loose: %s | escaped the grill | fame |
| Quick Draw: %s (%.2f s) | fastest {jump} after a goose | fame |
| Lap Legend: %s (%d races won) | most race wins | fame |
| Christmas Dinner: %s (%d roasts) | roasted the most times | shame |
| Leg Day: %s (%d trips) | most successful trips | shame |
| Flinched: %s (%d) | most flinches | shame |
| Accidental Firefighter: %s (%d) | most cooling of a Goose | shame |
| Stalling: %s | pick timer ran out | shame |
| Sandbagger: %s | lost a race while walking (avg speed under 4 m/s) | shame |
| Revenge Goose: %s | gooses the player who gooses them, most often | fame |

Plus the standard blame lines from `mode.gd`. Max 6 awards shown (pick the ones that happened).

---

## 9. Voice effects

| Who | When | Effect |
|---|---|---|
| The racing Goose | from the goose slap until the race result | `honk` (fallback `helium`) |
| The Final Goose | the reveal through the results card | `honk` |
| The Picker | while picking | normal (they need to be heard for fake-outs) |
| Seated players, roasters | always | normal; they're all within proximity range anyway |

The mode implements `voice_fx(pid)` (the server polls it 5x a second) returning "honk" for the current Goose(s)
and "" otherwise, so nothing needs clearing by hand.

### Proposed `honk` preset (engine ask, `scripts/voice.gd` `fx_bus()`)
A goose honk is nasal and squeezed: a narrow band around 1-2 kHz, pushed into distortion, pitched up a bit,
with a fast flutter.
```gdscript
"honk":
	fxs.append(_pitch(1.3))
	var hp := AudioEffectHighPassFilter.new()
	hp.cutoff_hz = 700.0
	var lp := AudioEffectLowPassFilter.new()
	lp.cutoff_hz = 2400.0
	lp.resonance = 0.9            # a peak at the top of the band: the "nasal" bit
	var d := AudioEffectDistortion.new()
	d.mode = AudioEffectDistortion.MODE_OVERDRIVE
	d.drive = 0.55
	d.post_gain = -4.0
	var ch := _chorus(2, 0.8, 0.45, 9.0, 1.5)   # fast flutter
	fxs.append_array([hp, lp, d, ch])
	vol = -2.0
```
Plus adding "honk" to `EFFECTS`. It's ~12 lines in a core file, so the orchestrator decides. Tune by ear with
the voice lab.

### Sounds (engine ask)
`Audio.at` only plays events from `res://audio/<event>/` (a game folder's own `.ogg` files aren't played; see
the Lawn Chairs findings). Ask for two new CC0 event folders: `audio/quack` and `audio/honk`. Fallbacks
until then: duck tap = `kart_pop`, goose slap and HONK = `kart_horn` (it honks; good enough), trip = `oof`,
pies and bottles = `splat`, pool = `splash`, grill = `steam` + `fire`.

---

## 10. HUD and prompts (placeholders only)

### How-to-play card
```
"card": {
	"goal": "Don't be the Goose. Whoever loses the most races gets roasted on the grill. Best roaster wins, unless the Goose escapes to the pool.",
	"how": [
		"Picker: walk round the circle. {grab} a head = duck, {slap} a head = GOOSE!",
		"Goosed? {jump} to get up, run the other way round, {use} to sit in your spot first. Losing as Picker = a strike.",
		"Most strikes = the Goose on the grill. Throw sauce with {slap}. Goose: reach the pool! {use} honks.",
	],
	"tip": "Only the slap is a goose. Your friend's mouth is a liar.",
	"team": "Free-for-all",
}
```

### HUD lines (`round_lines()`)
- Always: `ROUND 2   RACE 3 of 4` and `PICKER: Sam`
- Strikes (top 3 plus you): `Strikes: Jo 2 · Alex 1 · you 0`
- In a race: `RACE HOME!  Sam 70%  vs  Jo 55%`
- Golden race: `GOLDEN GOOSE: loser takes 2 strikes`
- Two blankets: your blanket only, plus `Other blanket: race 2 of 4`
- Roast: `ROAST 0:11   ALEX is 64% done   Top chef: Sam 7`

### Prompts (`prompt_for(player)`)
| Who / situation | Prompt |
|---|---|
| Picker, fewer than 2 ducks | `{grab} a head: duck (2 first)` |
| Picker, ready | `{grab} duck   {slap} GOOSE!` |
| Picker, 6 s+ | `Pick a goose! 4...` |
| Seated, idle | `Wait for the goose. Only a {slap} is a goose.` |
| Seated, just goosed | `GOOSE! {jump} GET UP!` |
| Seated, a runner passing behind you | `{slap} stick a leg out` |
| Runner, lap under 85% | `Run! (the arrows / the other way)  70%` |
| Runner, wrong way | `WRONG WAY` |
| Runner, seat unlocked and close | `{use} SIT!` |
| Runner, beaten at the seat, in the settle window | `{grab} yank them off!` |
| Final Goose | `Get to the pool! {use} honk  {slap} smack  {jump} in the air: flap` |
| Roaster, empty hands | `{grab} sauce from the table` |
| Roaster, holding ammo | `{slap} throw it at the Goose` |
| Roaster, holding the Goose | `{slap} throw it back on the grill!` |

### Announcements (the only ones; no other popups)
1. `GOOSE!` (big, only to the two runners; everyone else gets a small line) at every goose.
2. Race result, one line: `Jo got home! Sam takes a strike.` / `Sam is safe. Jo picks.`
3. Once per match, the first golden race: `GOLDEN GOOSE!`
4. `THE FINAL GOOSE IS... ALEX!` (big).
5. Roast result (big): `ROASTED!` or `THE GOOSE IS LOOSE!`

---

## 11. Twists

- **Golden Goose** (round 3 only, the 4th race): the Picker gets a golden foam finger. The race loser takes **2
  strikes**, the winner gets **2 pies**. Announced once. Big comeback swing at the end of the match.
- **Two blankets** at 9-12 players (section 3): two Pickers at once, two Final Geese.
- **Voice fake-outs**: built into the flinch rule (5.3).
- **Leg out**: section 4.8.
- Parked (not in the first build): a "mush pot" where the caught Picker sits in the middle and heckles; ducks
  that quack in your voice; rain.

---

## 12. Bots (`bot_input`)

- **Picker**: walks the lane clockwise toward the next seated head, taps 2-5 ducks (random), then gooses a
  random seated player (60% a human). 15% of the time it "stalls" for 3-6 s to test the timer.
- **Seated**: on a goose, presses {jump} after a 0.25-0.6 s reaction delay. Flinches 3% of the time when the
  Picker is next to them. When a runner is within 1.2 m behind them: 40% chance to stick a leg out.
- **Runner**: steers along waypoints on the lane circle in its direction, sprints, at the crossing slaps if
  the other runner is within 1.2 m (50%), presses {use} when the seat is unlocked and within 1.4 m. If beaten
  at the seat, grabs the sitter in the settle window.
- **Final Goose**: picks the pool on the side with fewer roasters, jumps the rim (and flaps), sprints, honks
  when 2+ roasters are within 3 m or it's grabbed, wing-smacks a roaster in its path.
- **Roaster**: grabs the nearest ammo (pie first if it has stash), throws at the Goose with `throw_at` and a
  small lead. 30% of roasters play "blocker": stand between the Goose and its closest pool and grab it when in
  reach, then throw it at the grill centre.
- The smoke test (you + 3 bots) runs a full match: 3 rounds, 4 races each, 3 roasts, results.

---

## 13. Labs (`META.labs`, kept on one line)

1. **`ddg_pick`**: scripted Picker and 3 bots. Checks: a {grab} on a head counts a duck and leaves nobody
   grabbed; a {slap} before 2 ducks isn't a goose; a {slap} after 2 ducks gooses and starts a race; a
   scripted early {jump} with the Picker 2 m away is a flinch and makes that bot the Goose; the Picker idle
   for 12 s gets a stalling strike and an auto-goose. Reports the counts.
2. **`ddg_race`**: scripted runners. Checks: the seat stays locked under 85% lap; running the wrong way gives
   no progress; a same-tick double sit goes to the closer one (and then the Picker); a yank in the settle
   window unseats and the yanker can sit; after 0.5 s a settled sitter can't be yanked; the 10 s timeout
   goes to more progress. Reports race lengths at 4, 8 and 12 players (target 4-7 s).
3. **`ddg_balance`**: 40 bot races each at 4, 8 and 12 players (two blankets). Reports the Goose-home rate
   (target 40-55%), trips per race (target under 1.2), crossings with a slap. Tunes GOOSE_RUSH, the get-up
   delay and the trip rules.
4. **`ddg_roast`**: 20 bot roasts at 2, 4, 8 and 12 players. Reports the escape rate per size (target 20-35%),
   roast points per roaster, back-on-the-grill throws, early ROASTED ends, and that a pool touch ends the round
   with the Goose as the winner (and both geese at 12). Tunes the 6.6 table.

---

## 14. Milestone build plan (add-on kit, `games/duck_duck_goose/`)

Everything below lives in `game.gd` (~1,500 lines, like Lawn Chairs) plus `level.png`. Nothing outside the
folder except the engine asks (separate, optional).

| Milestone | Contents | Done when |
|---|---|---|
| **M0 Skeleton** | `tools/new_game.sh duck_duck_goose "DUCK DUCK GOOSE" "Free-for-all"`; META + card; `title = META.name` in `_init` (the kit bug); the yard, blanket, lane, pillars, tables, grill, pools in `build_static`; round phases as a state machine (sit, pick, race, result, reveal, roast) with stub timers. | `check_game.sh` smoke passes with an empty game loop. |
| **M1 The circle** | Seats (Lawn Chairs seat code, the settle window), Picker role, duck/goose taps, get-up and auto-launch, flinch, pick timer, RACE HOME with lap tracking and seat unlock, photo finish, strikes, "left standing", HUD lines and prompts, bots. Labs `ddg_pick`, `ddg_race`. | A round plays 4 races and names the Final Goose (roast stubbed as "the Goose is roasted"). |
| **M2 The roast** | Reveal, grill heat + hot-foot hops, doneness and the thermometer, Goose moves (honk with `voice_level`, smack, flap, wriggle), ammo tables, pie stashes, water balloons, grab-and-throw onto the grill, pools, roast points, round winner. Lab `ddg_roast`. | A full match is playable and the roast decides rounds. |
| **M3 Scale + twists** | Fillers for 2-4 players, two blankets and two geese for 9-12, legs out (trips), golden race, all awards, disconnect/AFK rules. Lab `ddg_balance`. | All 4 labs pass at 2, 4, 8 and 12 players. |
| **M4 Look + sound** | Strike feathers and the goose costume, rings and lit chevrons, the foam finger, Uncle Rick cameo, sounds (fallbacks, then the asked-for events), `honk` voice once it lands, `level.png`. | Screenshots of the circle, a race and a roast look like the toy diorama. |

### Engine asks (not part of the add-on; the orchestrator decides)
1. `honk` voice preset in `scripts/voice.gd` (section 9). Fallback: `helium`.
2. Audio event folders `audio/quack`, `audio/honk`. Fallback: `kart_pop`, `kart_horn`.
3. The Lawn Chairs sit pose (pose bit 32 in player.gd). Fallback: sitters stand on the cushion.
4. A per-player visual attachment point from the look-characters session. Fallback: attach to the body node.

---

## 15. Risks and open questions (each with my recommendation)

1. **Tanking: is being the Goose better than roasting?** The Goose's 25% escape chance beats a 1-in-11 shot at
   top roaster in a 12-player lobby, so a sneaky friend could lose races on purpose. **Recommendation:** accept
   it, with brakes: you can't choose to be goosed, losing as the Goose gives no strike, the Sandbagger shame
   award names walkers, and the roast tuning targets ~20% escapes at 12 players. If it happens in playtests,
   make an escape worth the round only when the Goose also finished above 50% doneness ("earned it").
2. **The race is too short or too one-sided.** A 24 m lap is ~3 s at sprint. **Recommendation:** keep it short
   (snappy is good with 10 people watching) and tune the balance with GOOSE_RUSH and the get-up delay in
   `ddg_balance`; if one side wins >60% after tuning, add one more picnic-junk obstacle per lane.
3. **Opposite directions vs the classic chase.** The friend's idea is "goose chases". **Recommendation:**
   RACE HOME (opposite ways). A same-direction chase makes the Goose camp their own seat or needs fiddly rules;
   opposite ways needs one rule (85% unlock) and adds the head-on crossing. If the friend misses the chase,
   a classic-chase variant for round 3 is a small change (same lap tracker, one direction, grab = catch).
4. **The round is longer than the kit's 75 s.** **Recommendation:** fine (Lawn Chairs runs to 95 s). If the
   match drags, drop to 3 races per round at 2-5 players first.
5. **Spotlight boredom: 10 people watch 2 run.** **Recommendation:** seated players always have something:
   legs out, flinch baiting on voice, the pie stash, and the knowledge that the roast is coming. Two blankets
   at 9+ halve the waiting. Measure in a playtest; the next lever is a third runner (the Picker's neighbour)
   at 8+.
6. **Leg-out griefing.** **Recommendation:** the once-per-race limits (each seated, each runner) are enough;
   cut legs to rounds 2-3 only if round 1 feels like a minefield.
7. **The roast becomes a pile-on that never lets anyone escape (or always does).** **Recommendation:** the
   wriggle (1.2 s), the honk and the regrab cooldown keep the Goose alive; `ddg_roast` tunes the 6.6 table.
   Water balloons are the release valve.
8. **Grab overhaul in progress.** The mode only reads button edges and calls `_release()` on seated grabs, and
   the roast uses normal grab/throw. **Recommendation:** build M1 on button bits only; re-run `ddg_race` and
   `ddg_roast` after the overhaul lands (throw-the-Goose depends on how people-throws feel after it).
9. **Is the costume a "copy" of anything?** No: a generic goose made of primitives. **Recommendation:** keep
   it toon-simple; no famous video-game geese, and the name "DUCK DUCK GOOSE" is the public-domain playground
   game.
10. **Two blankets: do people miss the other blanket's drama?** **Recommendation:** fine; the roast reunites
    everyone. Add a short line in the HUD ("Other blanket: Jo is the Goose!") so they know who's coming.
11. **Mic-loud honk could hurt ears.** The honk radius reads `voice_level`, but the voice itself isn't
    amplified. **Recommendation:** no extra volume; the honk filter's -2 dB keeps it level with normal voices.

---

## Decisions made (overnight, on the user's behalf)
- Free-for-all best of 3; a round = 4 races + 1 roast; strikes pick the Goose, roast points pick the winner,
  the Goose wins by escaping to the pool. (Hybrid of options A and B.)
- RACE HOME in opposite directions instead of a chase; seat unlocks at 85% of a lap; ties go to the Picker;
  0.5 s settle window for yank-offs.
- Race wins buy pies for the roast, so the circle matters for winning, not just for avoiding the grill.
- Flinch rule (early {jump} makes you the Goose) to make voice fake-outs matter.
- Two blankets and two geese at 9-12; gnome and Biscuit fillers at 2-4.
- `honk` voice preset and quack/honk sounds are engine asks with working fallbacks.

## Phone pitch (5 lines)
1. Duck Duck Goose on a picnic blanket: tap heads with {grab}, slap the Goose with {slap}.
2. The Goose jumps up and you both race home opposite ways round the circle, crashing head-on halfway.
3. Lose as the Picker and you get a feather; friends stick their legs out to trip you.
4. After 4 races, the most-feathered player is dressed as a goose and put on a giant barbecue, honking.
5. Everyone throws ketchup and pies; best roaster wins, unless the Goose waddles into the kiddie pool.
