# SmuckoDome: mode design

## The rule
Each mode gets **one core verb** that no other mode uses as its main verb.
If two ideas share a verb, they become one mode, or one of them becomes an item or event inside another mode.

## What makes it co-op chaos
Every mode is checked against the same four questions:

1. **Shared goal.** The group wins or loses together. Teams are the exception, and even then the chaos comes from your own teammates.
2. **Needs two people.** Something in the mode only works when people coordinate: heavy items, holding a hose steady, syncing a heave, filling the passenger seats. Coordination under physics is where the comedy comes from.
3. **Easy to mess with friends.** You can sabotage, but it's never required: slap, throw a friend, rip tape, hose your buddy, shove a passenger out. The round's awards make the troublemaker famous.
4. **Out players stay in.** Nobody spends a round staring at a wall. Eliminated players become hecklers with pies, or they respawn and run back.

The results screen always blames someone by name (FIRED, MVP, "most guests launched").

## Re-assessment of every idea

| Original idea | Verb | Verdict |
|---|---|---|
| Ragdoll Moving Company | carry | **Kept as Moving Day** |
| Wedding Cake | carry | Merged: it's an item in Moving Day |
| Grandma Transport | carry | Merged: sleeping Grandma is an item in Moving Day |
| Aquarium Transfer | carry | Merged: the fish tank is in Moving Day |
| Elevator of Doom | survive | **Kept, reworked as BALANCE**: the floor tilts toward where everyone stands; grows with the crew |
| Hot Potato Bomb Squad | throw | **Reworked as Bomb Squad**: co-op, dunk the bombs in the pool before the party blows up |
| Shopping Cart Demolition Derby | ram | **Kept as the one free-for-all brawl** (palate cleanser between co-op rounds) |
| Lawnmower Sumo | ram | Merged into Cart Derby: mowers show up as the heavy option |
| Office Chair Grand Prix | race | Merged into Hot Tub Rally |
| Bathtub Rally | race | **Reworked as Hot Tub Rally**: one hot tub, four seats, crew co-op downhill run |
| Tow Truck Tug of War | pull | **Kept as Tug of War** (teams); tow trucks arrive in the final round |
| Duct Tape Bridge | build (teams) | **Reworked**: RED vs BLUE, ghost-snap placement, a wall that drops every 30 s, rising water |
| Trebuchet Neighbors | launch | **Became Neighbor Siege** (a seesaw catapult that needs synced stomps) |
| Cardboard Castle Siege | build + launch | Merged: the fort-building phase of Neighbor Siege |
| Garage Rockets | build vehicle | Parked: could become a Siege ammo type |
| Furniture Mechs | build vehicle | Cut: the controls would be too complex for a party game |
| Inflatable Fight Club | brawl | Cut: same verb as Derby. A bouncy floor could become an Elevator event |
| Ragdoll Firefighters | spray | **Became Fire Wars** (teams, fence down the street): molotov ammo at their house, hoses for yours, cats to catch |

## The lineup

### 1. Moving Day (carry, teams), built
- **Goal:** RED vs BLUE movers (team vs team, not co-op: the review's N1). Load your own truck from your two-story house, steal from theirs (their house or straight out of their truck), then race to the new houses. **Paid for what's in your truck when it arrives** (counted at the moment it arrives, and then its cargo is locked: frozen, nobody can grab it out, review 3.1 S4), +$2000 for arriving first. **A truck that never arrives pays half** of what's in it at the end (S1: parking used to pay in full).
- **Phases:** LOAD 120 s (150 before, N2), then DRIVE 100 s. HUD: the phase clock and one chip (`LOAD · RED $3400 · BLUE $2100`, ARRIVED when a truck is in).
- **Leave early:** a team's driver sits in the cab during loading and holds gas for 1.5 s: that truck hits the road (crew pulled into the back) and the other team gets at most 30 s more to load. **Only your own team can sit in your cab** (an enemy who climbs in is thrown out at once, S3). Lab: `movers_leave`.
- **Needs two:** the piano (100 kg), fridge (60 kg) and couch are too heavy for one person, and the cake has to be kept level. Small crews grip harder: strength x clamp(3 / team size, 1, 2) (S2, through player `mods.strength`), so a team of one or two can still move the piano.
- **Messing with friends:** sleeping Grandma (60 kg) wakes up if you jostle her and slaps everyone near her, **at most 3 times a match**, and not while she rides in a moving truck (S5). She's worth $300 less every time. Throwing the TV.
- **Players:** 2-16 (8 a side: two rows of spawns on each lawn, 8 bed spots).
- **Awards:** Employee of the Month, Grand Theft Furniture, Road Rage, FIRED.
- **Seeded furnishing (2026-12-05):** each match puts the furniture in different rooms and spots (same items and values; both houses mirror one plan; door / stair fit and walkability checked). Seed 0 = the classic house. docs/designs/procgen.md "Batch D", lab `movers_procgen`.
- **Labs:** `movers`, `movers_ride` (autopilot drive with boxes / a rider), `movers_leave`, `movers_rules` (a RED player in BLUE's cab is thrown out, a crew of one grips x2, Grandma wakes 3 times out of 5 tries, RED's truck arrives: counted and its 6 boxes locked; BLUE's never leaves: half pay).

### 2. Elevator of Doom (balance, free-for-all)
- **Goal (2026-11-29, owner: "everyone is fighting to be the last remaining on the elevator"):** ride the open platform down 10 floors (about 78 s). **The last rider on board wins**: the round ends the moment one is left. Still 2+ on at G: **SUDDEN DEATH** (railings gone, the lean doubled, a tile cracks every 0.7 s on the 4x4 floor, faster on bigger ones, down to one tile) until one is left; after 20 s the rider nearest the middle wins. Everyone falling in the same moment: the last to fall, then the one nearest the middle. A solo rider wins by reaching G. It was co-op until then.
- **Fighting:** slaps work on the platform but are shoves here (a rider keeps 60% of a slap's push, `SLAP_KEEP`, and barely leaves the floor), so the lean and the slide do the killing: crowd one side to tip a rival off, shove them downhill. No slapping on the first floor (the start and the safety demo). A fall within 4 s of your slap or shove counts for you (Bouncer).
- **Size:** the floor grows with the crew: 4x4 tiles (5.2 m) for up to 4 riders, 5x5 for 5-6, 6x6 for 7-9, 7x7 (9.1 m) for 10-16. The camera starts farther out on the bigger floors; the balcony is 12 m wide.
- **Teaching it in 10 seconds:** a **red dot** on the floor shows where the weight is pulling (at the edge = full lean) and a **green ring** in the middle is under `SAFE_DEG` (8°); the back wall repeats it on a LEAN gauge and has a FLOOR dial whose needle creeps from 10 to G. No instruction text in the level. The first floor is a 9 s **SAFETY DEMO** with no hazards: a crash-test dummy (110 kg) lands on the right edge and the floor tips toward it ("IT TIPS TOWARD THE WEIGHT"), the right railing drops and he is shoved off ("FALL OFF = YOU'RE OUT"), and he reappears on the balcony; then "LAST ONE ON WINS". Riders slide only a little while it tips and not at all while that railing is down.
- **HUD:** a chip with the floor and how many are still on (`FLOOR 7 · 3 ON`), FREE FALL / SUDDEN DEATH in the centre, the sudden-death clock as the timer. Hecklers get a `[LMB] pie [RMB] throw  BACK ON 1/2` prompt while their comeback is still open (hidden when it isn't).
- **Pace:** floors get shorter (8.6 s down to 5.4 s) and the shaft scrolls faster every floor. The last floor is a 3 s free fall (low gravity, the platform swinging) that ends in a SLAM; no lean and no slide during the 2.5 s settle after it.
- **Lean:** the platform tilts toward the centre of weight: 4° per player-metre on the 4x4 floor (`TILT_PER_M` 12 with a /3 in the code; the old doc said 12, the code always did 4: tune in a playtest), scaled down on bigger floors so one rider at the edge leans every size the same; up to 26°. Riders slide downhill.
- **Shrinking floor:** from floor 8 one tile cracks every floor (two on the 6x6 and 7x7), often one somebody is standing on: it turns brown, wobbles and sags for 1.8 s, then drops. It stops at 35% of the tiles (sudden death goes on to one).
- **Events:** one per floor, two from floor 5, three on the last three floors when 7+ riders are left. Bees, piano, tilt, earthquake, mariachi band, greased floor, no railings, bowling balls, OVERWEIGHT, FRIDGE DELIVERY, WIND, LOW BEAM, TRAP DOOR, BOUNCY FLOOR, BEACH BALLS, LARGE UNCLE, THE FLOOR IS LAVA, TELEPORTER MALFUNCTION (only riders standing on the floor swap spots) and SEESAW. At floor 5 one railing drops for good.
- **Out players (hecklers):** the balcony has pies (aimed throws; hecklers get the crosshair, riders the fixed overview). **2 pie hits on riders puts you back on the platform, once**, only if you started the round as a rider (a late joiner can't pie their way to a win) and not from floor 2 down. Three **DOOM buttons** at the back of the balcony are world buttons (aim at the big red cap, click): DROP STUFF, SHAKE IT and CHAOS. Each recharges for 12 s (the cap sits pressed in), any press locks all three for 8 s, a press waits while 3 hijinks are running, and they don't work during the demo or the free fall. The LED on each block shows its name (green), the seconds left (red), WAIT, or a dash. Riders can't press them.
- **Awards:** the win (Last one on the elevator), Bouncer (riders knocked off), Heckler of the day (pie hits), Agent of doom (buttons pressed), Comeback kid, and First off the elevator (shame). The results list everyone in finishing order with the floor they fell at.
- **Players:** 2-16 (the vote tag is Free-for-all).
- **Lab:** `elev_tilt` (lean from one rider at the edge, a crowd with no rails), `elev_tiles` (a crack drops the rider standing on it), `elev_run` / `elev_mid` / `elev_crowd` (a full round with 4 / 6 / 16 balancing bots on the 4x4 / 5x5 / 7x7 floor: exactly one winner), `elev_ffa` (4 shoving bots: one winner, Bouncer credited), `elev_ot` (three riders land together: sudden death picks one), `elev_demo` (the safety demo), `elev_events` (each new hijink in turn with 6 bots), `elev_heckle` (fall off, press a DOOM button through the world-button path, the recharge and the shared lock block the next presses, a rider can't press, 2 pie hits put you back on).

### 3. Bomb Squad (throw/dunk, co-op)
- **Goal:** bombs keep dropping into a backyard birthday party. A **PARTY meter** (top-left, 100%) is the whole game: survive 2 minutes with it above 0. Blasts on the deck drain it (base 5), more for every guest launched (+3) and a lot near the house (up to +12). Dunks top it up (+2, +3 more for a **SWISH**: a lob from 6 m or farther). Meter at 0 = PARTY OVER, the round ends early. Solo drains are 20% gentler.
- **Escalation:** normal bombs only for the first 20 s, then **STICKY** (sticks to your head when you touch it; bump or slap a friend to pass it, or cannonball into the pool with it), at 40 s **SPLITTER** (bursts into 3 short-fuse minis), at 55 s **BALLOON** (floats toward the house above standing reach: jump and grab it to pop it into a normal bomb), the **MEGA BOMB** at 1:15 (70 kg, two carriers), and a bomb shower in the last 25 s. Each new kind is announced the first time it shows up.
- **Saboteur guests** (from 14 s, more often and two at a time after 50 s; each one telegraphs with a label over their head, a puff and an announcement, and they pick on whoever is holding a bomb): **Birthday Kid** grabs a loose bomb and runs off with it over their head (get within reach to tag them and it drops). **Uncle Rick** spins on the spot, then dance-charges you and knocks you over. **The Clown** lobs two pies at you (a hit knocks you down). **Aunt Deb** walks up and hugs you in place for 2.5 s (still holding a bomb? throw it to a friend). Neighbor Gary just mills about in the way.
- **Needs two:** hot hands (a bomb burns after 2 s) means pass chains for long trips, sticky bombs only leave you by being passed, hugs need a friend to throw to, and the MEGA bomb needs two carriers.
- **Skill:** throws follow the camera (look up to lob farther; from the edge of the deck the pool needs a real arc).
- **Awards:** Pool MVP (dunks), Longest lob, Launched the most guests (shame), the Clown's favourite target (shame). Win = "Party saved" for everyone.
- **Lab:** `bombs` (sticky grab/pass/cannonball, aimed SWISH lob, splitter, balloon pop, house+guest drain), `bombs_guests` (each saboteur lands on the host), `bombs_solo` / `bombs_crowd` (full round with 1 or 4 random players: idle teams lose around 1:10-1:40). `bombs_show` sets up a busy moment for `--screenshot`.

### 4. Yoga Ball Sumo (bump, free-for-all), built: replaced Cart Derby
- **Seeded floors (2026-12-05):** every round's floor can start with tiles / deck boards missing, bollards or pool noodles on the ring seams and its own crumble pattern, symmetric for the seat count, every seat 2 m clear. Seed 0 = the classic floors. docs/designs/procgen.md "Batch D", lab `bumper_procgen`.
Add-on game `games/bumper/` (kit format, `META.card` is the how-to-play card). Cart Derby left the vote list after
the 2026-11-28 playtest ("we've already got 2 driving games"); its code stays in `scripts/modes/cart_derby.gd`.
- **Goal:** everyone rides a big exercise ball. Knock everyone else off; last one on wins the round, best of 3.
  If the last few go off in the same moment, whoever hung on best wins it (and isn't shamed for rolling off).
  At the buzzer: most knock-offs among the survivors; still tied, **overtime**: the whole floor drops (every ring
  within 2 s, the centre disc 5 s after the buzzer), so the last one on takes it. 2-16 players.
- **The arenas:** best of 3, so a match plays the three arenas in a random order, one per round (each at most
  once; no vote since the 2026-11-28 playtest). The round banner names it ("ROUND 2 · TRAMPOLINE"). A tie-break
  round replays the last arena. The HUD has only the round and the timer (phase 2: no "still on" / "next" /
  "most knock-offs" lines; the calls are short: "ANN: OFF · 3 LEFT", "SPRINKLER!", "NET DOWN!").
  - **POOL COVER:** a round above-ground pool with a striped cover. It sags hardest toward the crowd (up to 9°).
    Off = splash.
  - **TRAMPOLINE:** bouncy mat, much higher hops. A safety net rings it at the start and comes down panel by
    panel from 0:07.
  - **PATIO DECK:** a square deck on stilts by the house. Junk rolls out of the sliding door.
- **Ball handling:** move rolls (camera-relative; real momentum, quick to turn around, slidey). {jump} hops.
  {slap} dashes (+7.5 m/s, 1.6 s cooldown): a dash hit lands about 1.5x harder. Hold {grab} to **brace**: 2.6x
  heavier, slow, and a hit can't knock you faster than a fraction of its force (dashing into a braced ball bounces
  you back). Hits are punched up on top of the physics (extra speed from closing speed, with a small pop upward).
- **It gets nastier:** the edge crumbles ring by ring (outer ring from 0:13, then 0:36 and 0:58; with 4 or fewer
  players the arena starts one ring smaller). Tiles flash yellow and shake, then drop; it's faster with 2-3 left.
  The floor **tilts** toward wherever the balls are (more as the round goes on). **Junk** rolls across from 0:17
  (beach balls, tires, a grill, a cooler, a barrel). A pop-up **sprinkler** arm starts sweeping the middle at
  0:32; hop it. It speeds up and sometimes reverses.
- **Knocked out:** you land on the lawn (a player-only wall keeps you off the arena) with four pie tables.
  A pie hitting a ball shoves it about 4 m/s, and if that ball goes off within 4 s you get the assist. Every pie
  is cleared at the next round's start. Benched players (mid-round joiners, onlookers of a tie-break) wait on the
  lawn and can throw pies; a ball that rolls off before GO is put back on.
- **Awards:** Sumo champion (knock-offs, credited by the last hit within 4 s), Heckler of the year (pie
  knock-offs), Pie artillery (balls hit); shame for rolling off by yourself.
- **Engine bits:** a `ball` preset in `vehicle.gd`, and a `vehicle_step(v, dt)` mode hook (vehicle.gd asks the
  mode first, so the handling lives in the game). Riders are seated (`no_exit`).
- **Lab:** `bumper_knock` (how far a hit ball travels in 0.5 s: plain bump ~2.2 m, dash ~5.4 m, dash into a
  braced ball ~1.7 m), `bumper_pies` (a pie shoves a ball and is credited), `bumper_stages` (4 balls play a
  match: every round on a different arena, the order a shuffle of all three, each banner names its arena),
  `bumper_pool` / `bumper_tramp` / `bumper_deck` (8 bots play a whole match on that arena; must end with
  one winner, knock-offs and no pies left from the round before), `bumper_big` (16 players, random arenas),
  `bumper_overtime` (three still balls reach the buzzer: overtime drops the floor, one winner, not shamed).
  `--bumper-map=pool|tramp|deck` plays every round there; `--bumper-bots=N` adds bots.

### 5. Hot Tub Rally (crew race, teams)
- **Goal:** the RED tub vs the BLUE tub, side by side down a suburban hill. First tub over the finish line wins the run; best of 3 (first to 2). If neither makes it down in 70 s, the tub further down wins the run. Teams are the usual RED/BLUE (hats), and each tub wears its team colour (skirt, flag, a floating RED/BLUE tag, headlights at the front).
- **One job per seat:** the **DRIVER** drives like a car (gas/brake + steer, Jump = boost, Slap = RAM: a lunge to shove the other tub). The driver changes every run. Everyone else is **CREW**: Grab (left click / RT) = **PADDLE** on the STROKE beat (one beat a second, a bar on screen slides into STROKE, with a click and STROKE!/too early/too late feedback). On the beat is a real surge (+0.75 m/s, +0.4 more for every crewmate already on that beat); off the beat is a feeble splash, so mashing doesn't pay.
- **Big guidance:** a banner under the HUD says your job ("YOU: RED DRIVER" / "YOU: BLUE CREW"), the HUD shows the score, who's driving, metres to go and who leads, the start pad has a RED and a BLUE lane and "FIRST TO THE BOTTOM WINS".
- **Messing with friends:** crew can shove each other out with Slap, the drivers ram, big crashes fling the crew. Overboard? You climb back into your own tub after 2 s (no running after a tub rolling downhill). Hopping into the other team's tub gets you tossed out.
- **CPU fill:** if a team has fewer people (or nobody: solo play), the Henderson family fills seats. A CPU drives only if the team has no human. CPU drivers ease off when well ahead.
- **Three courses** (`scripts/modes/hot_tub_tracks.gd`), one per match, taking turns (MAPLE HILL -> STORM DRAIN -> BACK NINE -> ...; a fresh server starts on a random one; `--track=hill|creek|golf` picks one, the vote picture always shows MAPLE HILL). The name is on a banner over the start line, in the HUD title, the results and the run-1 announcement. All about 225-255 m and 20-30 m of drop:
  - **MAPLE HILL DRIVE** (`hill`, the original): an 11 m street with curbs (gaps = shortcuts into the void), cars backing across the road, giant lawn sprinklers, garbage bins rolling down the hill, parked cars, ramps, a kiddie pool.
  - **STORM DRAIN RUN** (`creek`): a 10 m concrete creek with sloped banks you ride up in the bends. A full-width kicker throws everyone off the top of a steep spillway (a JUMP), then a concrete island splits the channel: the RAMP side (left, a little ramp) or the PIPE side (right, under a ribbed culvert). Then three tight hairpins (a footbridge pier and a straight wall fill the inside of each, so corner-cutters glance off instead of wedging in the V of the banks). Tyre swings hang across the creek from oak branches, storm pipes in the banks gurgle and then blast tubs sideways (every 3.4 s), tyres roll down at you, and dumped tyres, shopping carts and rubber ducks lie about. CPU drivers carry more speed into the banked hairpins.
  - **THE BACK NINE** (`golf`): a wide (16 m fairway + 2.5 m of rough each side), steeper country-club fairway with long gentle bends and hedges round the outside of them. Sand traps (heavy drag), the pond (the water hazard, drag), the rough (a little drag), parked and crossing golf carts, sprinklers, the driving range lobbing balls across, trees on the rough; the finish is the 18th green under the clubhouse.
- **Awards:** win for the team, Wheelman (runs won at the wheel), Stroke captain (on-beat strokes), Mutineer (shoves, shame), Man overboard (most times thrown out, shame).
- **Labs:** every tub lab runs on MAPLE HILL; add `_creek` / `_golf` (or `_hill`) for another course (`tub_crew_golf`, `tub_speed_creek`...). `tub_finish_creek` / `tub_finish_golf` (4v4 on-beat CPU crews, the same autopilot: every run both tubs reach the bottom, at most one un-wedge or fall per tub per run on average), `tub_rotate` (six matches in a row through the real picker: no course twice in a row, all three show up). `tub` (solo vs the Hendersons, full best-of-3), `tub_crew` (4v4, same autopilot drivers: the on-beat crew takes the best of 3 from the mashing crew), `tub_speed` (no hazards: an on-beat crew covers 20%+ more road in 12 s than a crew sitting still; mashing gets ~5%), `tub_reboard` (a shoved crewmate is back aboard within 2.5 s; a stowaway gets thrown out). `--lab=tub_show` puts the host in a RED crew seat for `--screenshot`.
- **Tuning:** the tub's engine alone tops out at 6 m/s and drag is low, so the crew's strokes are where the speed comes from (strokes fade toward 20 m/s). If a tub makes no progress for 3 s the neighbours lift it 6 m down the road; off the edge = back on the road a few metres up. Race times (labs): 4v4 on-beat crews MAPLE HILL ~30-39 s, STORM DRAIN ~26-32 s, THE BACK NINE ~26-32 s; a lone driver per tub ~39-48 / ~35-40 / ~38-41 s.

### 6. Duct Tape Bridge (build, teams)
- **Goal:** RED vs BLUE race across a storm drain. RED owns the left half of the yard, BLUE the right (the grass is tinted, big RED SIDE / BLUE SIDE signs). Each team has its own lane (3 stakes on each bank and a thin concrete post in the middle), its own junk pile and its own grill + cooler. First team with **everyone across and the grill and cooler in its BBQ zone** wins. At time-out: the bigger **share of the team across** wins, +0.5 each for the grill and the cooler at the BBQ (it counted heads, so the bigger team won uneven matches; review 3.4 S3). Tie = draw. 240 s.
- **The bridge is required (review 3.4 S1, 2026-11-29):** the mid-drain post is only 0.3 m deep: it holds taped pieces, but anyone standing on it (not on a plank over it) slips off into the drain. In the air over open water with no taped deck under you, you keep at most 3.5 m/s of horizontal speed (`OPEN_MAX_V`) and fall twice as fast, so even a sprint jump lands in the 6 m drain (a per-mode jump scale was tried first: it broke climbing onto the deck with the grill). Someone carrying something is exempt (carrying is already too slow to clear it). The grill and cooler can't be thrown: a throw just drops them (N1). The flash flood starts at 2:30 (it was 3:12, S4).
- **HUD (owner rule):** the clock, one chip (`WALL UP 23 · RED 1/3 · BLUE 0/3 +BBQ`) and the wall's last 5 s in the centre. Short prompts by your hands (WRONG SIDE, need GRILL + COOLER, carry to BBQ, {use} tape). The YOU ARE RED banner and camera turn say which side is yours; no painted "build here" and no BBQ instructions on the boards (just RED BBQ / BLUE BBQ).
- **The wall:** a 5 m translucent wall down the middle (x = 0) keeps the teams apart. It is up for **30 s**, then sinks into the ground for **15 s** (raid time), repeat (first drop at 0:30 into the round). HUD chip: `WALL UP 23` / `WALL DOWN 9`. 5 s before it closes: a WALL CLOSES IN 5 callout; before each change a big centre countdown and a tick every second; a thud when it drops, a slam when it comes back up. When it closes, everyone on the other team's half is **sent home** to their own bank (they let go of whatever they were carrying, so stolen junk stays where it was dropped), people standing on the line are stepped off it to their own side, and loose junk lying across the line is pushed off it. A grill or cooler on the wrong half when the wall closes is sent home too (S6).
- **Building is easy:** each pile has 4 planks, 2 barn doors and a ladder; the neighbor throws one more plank onto each pile every 35 s. Carry a piece to your lane and a **ghost** shows where it'll go: it snaps from the support nearest the spot in front of you (stake, pier, or the end of a piece already taped) to a second support roughly where you aim, straight across preferred. **Green** = both ends supported, solid. **Yellow** = one end only: it snaps if someone stands on it. **Use** (E / X) puts it exactly there and tapes it at every contact.
- **Needs two:** a team of 3+ gets a 55 kg grill (two carriers, so build the deck two pieces wide); a team of 1-2 gets 30 kg (by the team's own size, checked every second; it went by the whole match before, S2).
- **Rising water:** the drain fills over the round, then a flash flood from 2:30. Loose junk in the water is swept away for good; taped junk under water goes soggy and lets go. Fall in and you respawn on your own bank; the grill/cooler gets fished out to your yard.
- **Messing with friends (wall down only):** run over and steal from their pile, or grab their taped piece + **Use** = rip the tape, then **Slap** (right click / RB) throws it in the drain. Then get home before the wall slams up.
- **Awards:** master builder (most pieces taped), saboteur (ripped most of theirs), shame for own goals (ripping your own team's), the swimmer (most falls) and Left behind enemy lines (sent home by the wall the most).
- **Players:** 2-16.
- **Labs:** `bridge`, `bridge_cantilever`, `bridge_idle` (a pre-built span holds / a one-end plank snaps / stays put), `bridge_place` (ghost-snap placement, walk across), `bridge_1v1`, `bridge_3v3` (bots play a round), `bridge_wall` (the wall blocks a running, jumping player), `bridge_wall_open` (drops on time, sinks fully, you can walk across), `bridge_wall_home` (a trespasser holding a plank is sent home and lets go, someone on the line is stepped off, your own side is left alone, the wall blocks again). `bridge_rules` (review 3.4: dropped on the post you slip into the drain, a sprint jump off the bank lands in the drain, a thrown cooler only drops, a team of 2 gets the 30 kg grill, the wall sends a stolen grill home, the timeout score is the share across).

### 7. Fire Wars (spray, teams)
- **Goal:** Red and Blue houses face each other across a street. Each house has **100% health**. Most house left after **90 s** wins (unrounded health; exactly equal = a draw); a house at 0% burns down and loses on the spot (both in the same tick = a draw). The HUD is the timer and the two house bars, nothing else.
- **Teams you can't miss:** a tall chain-link fence with team pennants runs down the middle of the street. Players can't cross it (anyone launched over is sent home); molotovs fly over, water goes through, cats squeeze through. Houses, roofs, curbs, door paths, "RED SIDE" road paint, hats, and the ring and name under each player are in the team colour. The YOU ARE RED banner and camera turn (home_dir: toward your own house) at the start; big callouts only for the start, a half-burned house, one minute, 15 s, a cat, an own goal and a burned house (the old play-by-play lines are gone).
- **Attack (no grabbing):** everyone starts with 3 bottles. The **MOLOTOVS crate** is a world button (no pads, 2026-11-29): aim at the bottles in your team's crate and click for one, hold to keep filling (one every 0.45 s, up to 3); the LED on its street side says MOLOTOVS, a click when full flashes FULL 3/3, the other team's crate is dark. Tap slap to lob one where the camera looks (look up = higher = further; an orange ring shows where it lands). While you carry bottles, slap doesn't slap people. A window hit lights that room, a wall hit lights the nearest room, a miss leaves a burning puddle that knocks people over.
- **Defend:** fires grow (0.08/s) and spread room to room (upstairs catches more often). Every burning room drains 0.25%/s, rising to 0.6%/s fully ablaze. A hose takes 0.4 intensity a second off a room, so a fully grown room takes 2.5 s of spraying (review 3.3 S1: it used to go out in under a second). **Hoses scale with the team: clamp(ceil(team / 2), 1, 3) per yard** (1 for 1-2 players, 2 for 3-4, 3 for 5+), tethered to hydrants: Use next to one takes it (your team's only), hold slap to spray where you look (look up for upstairs), Use again puts it down; getting knocked down drops it.
- **Messing with people:** water knocks enemies flat through the fence after 0.8 s of soaking (0.3 s before review 3.3 N1: hoses shut offence down), and a hosed thrower's bottle smashes at their own feet. Teammates fall after 0.9 s. Throwing at your own house counts as an OWN GOAL.
- **Cats:** cats appear in burning windows and jump into that yard. The cat lady stands at the end of the street holding a **wicker basket** out over the fence: carry a cat into it or throw one in, from either side: +3% for the team of whoever touched the cat last (up to 100%). An LED on her post says +3%. (It was a pink mat on each side; the review's "either pad heals the last toucher's team" is now one basket that does exactly that.)
- **Solo:** with nobody on a team, their neighbour lobs molotovs for them.
- **Players:** 2-16 (up to 8 a side; the neighbour throws for an empty team).
- **Awards:** win for the team, Arsonist (most % of their house burned), Fire chief (fires out), Water cannon (enemies hosed flat), Human torch maker, Cat rescuer; shame for OWN GOAL and hosing teammates.
- **Labs:** `hose`, `hose_up` (Use takes the hose, fires out from the lawn / upstairs), `molotov` (a throw over the fence lights the target window, a dummy hoses it out), `fire_wall` (sprinting and jumping at the fence never crosses it; standing at the crate gives nothing, BLUE's crate refuses RED, a click gives one, holding fills to 3, a click when full is refused), `fire_cat` (a cat on the ground does nothing; one thrown into the basket gives +3% and the award), `fire_1v1`, `fire_3v3`, `fire_8v8` (bots play a full round, stocking at the crate buttons; hoses per team match the team size). `--lab=fire_demo` keeps both houses burning for screenshots.

### 8. Tug of War (pull, teams)
- **Goal:** Red vs Blue across a mud pit, best of 3 (first to 2 rounds).
- **Rounds (review 3.6, 2026-11-29):** every round starts with a **3 s countdown** (everyone and the rope frozen, the count in the centre), then a **50 s clock** of its own (it used to be one 180 s clock for the whole match). In the last 15 s the two team-coloured **win lines slide in** from ±5 m to ±2.5 m (sudden death; the dark marks at ±2.5 m show where they stop). At 0 the side the flag is on takes the round; a dead-centre flag goes to the team with more on-beat heaves that round, then a coin. So every round ends, and the match always has a winner.
- **HUD:** the round clock, a `RED 1 - 0 BLUE` chip and the drum's beat bar; nothing else (no flag bar, no crew lines).
- **Pulling:** hold the rope (grab) and walk away from the middle: your legs make the tension (a mode-side leash, so you don't slide hand over hand). Each team's grips add up to the pull of min(bigger team, 3) players: a smaller team pulls harder per head (2 can hold 3), and 6-8 a side don't stretch the rope apart. Even teams just pulling stay dead even. Players line up in pairs, one each side of the rope (8 a side fit).
- **Needs two:** a drum keeps a 0.8 s beat (mallet by the fence + a beat bar under the timer; notes slide into the BOOM). Slap/throw (RMB / RB) while holding the rope = **HEAVE**, once per beat. On the beat (-0.12/+0.2 s) is real, off it is a feeble tug, mashing gets nothing. A team's heave power each beat grows with the **square** of the share of the team that hit it (x1.3 for the full crew). Full crew vs full crew is a stalemate. Space just jumps. (The review's N2, judging the beat by the client's own time stamp, needs the server-clock estimate from the networking review and is not done.)
- **Mud:** the middle 6 m is slippery: dragged in there you have no footing and your heaves count half.
- **Messing with friends:** water balloons (3 on a pile by each stump, restocked; only balloons lying on the pile count, so held ones don't block it): let go of the rope, throw one, and **enemies** within the splash drop the rope (your own team is never splashed). Slap still works. Tape: Use while holding the rope within 3 m of your stump tapes it there (2.3 m before: the rope rests 2.5 m from it); next to theirs rips their tape. On-beat heaves from the other team tear a tape loose (3 per enemy player).
- **Gone:** the round-3 tow trucks (review 3.6 S4), the painted "pull the flag past this line" and the floating "water balloons" / "HEAVE ON THE BOOM" hints (the card explains).
- **Players:** 2-16.
- **Awards:** drum major (on-beat heaves), heave captain (full-crew heaves), water bomber, tape ripper, rules lawyer (shame).
- **Tests:** `./lab.sh tug` (3v3 synced crew beats mashers), `tug_1v1`, `tug_2v3` (handicap holds, then sync wins), `tug_even` (two full crews: stalemate), `tug_balloon`, `tug_tape`, `tug_clock` (the frozen countdown: no movement, rope still; an 18 s lab round where nobody heaves: the lines slide to 2.5 m and the clock gives the round to one team), `tug_8v8` (16 players all get a grip, two full crews heave, the rope stays together).

### 9. Neighbor Siege (launch, teams)
- **Goal:** Red and Blue yards with a tall fence between them. **One brick TOWER per yard, 100 HP**, off to one side of the yard (so the gunner has to aim). Knock theirs to 0 and you win on the spot; at the bell (**3 min**; 4 before the review's pacing note) the tower with more HP left wins (equal = draw). An HP bar with "RED TOWER 78" floats over each tower (drawn on top, readable from the normal camera), and the HUD shows both bars, the allowance and the team's upgrades.
- **History.** After the first 2026-11-28 playtest the old catapult (crank, stomp pad, junk machines) became the one-gunner catapult with snap-on huts and a shop. After the second playtest notes the three knock-over gnomes became one tower with HP (a direct pass knocked a gnome off however light the junk, so a round was decided by three lucky passes; now heavy, fast junk matters and every hit shows), AIR MAIL was cut and a no-crossing rule added (a friend launched into the other yard knocked the gnomes over by hand), and team upgrades and the BRACE ability were added.
- **Build phase (20 s): snap-on hut.** The tower has 8 hut slots: front roof, front wall, back roof, porch roof, two sides, outer front wall, back wall (filled in that order; see-through outlines show the free ones to your team). Carry any fort piece (box, door, plank, sandbag, bin, mattress) near your tower and press Use, or just drop it there: it snaps into the next free slot, frozen in place. Twelve kit pieces lie round the tower. Shots aimed at the tower cross roof height ~0.7 m in front of its middle, so the front roof matters most.
- **Damage:** anything of theirs (a shot, or something one of them threw) that reaches the tower at 4 m/s or more takes `mass x speed x 0.05` HP off it (min 2, max 30): at catapult speed (~15 m/s) a flamingo 2, a watermelon ~4, a tire ~7, a bowling ball ~9, a cinder block ~11, a recliner ~22. A shot that hits a hut piece instead does 25% of that to the tower and the piece takes the hit: a snapped piece takes 2 hits (the bouncy mattress 3) before it's knocked loose. Hut roofs are sloped: junk that comes to rest on one slides off (a pile of junk on the roof would be a free shield). When the tower falls its hut collapses. Grabbing a snapped piece pulls it off; loose pieces can be snapped back on any time.
- **The gunner (one per catapult):** aim at the big red **MAN IT** button on the GUNNER post's wheel and click (a world button; its LED says FREE or the gunner's name). Pressed from up to 3 m away it pulls you onto the post. Your camera jumps high behind the catapult with their whole yard in view; the stick slides the landing ring anywhere in their yard (camera-relative, 10 m/s) and the turntable follows (90°/s, so the bucket isn't swatted). **The throw button fires** (review 3.7 N1: jump, which nobody guessed, still works too), Use gets off. A fire in the build phase flashes BUILD 12 on the post's LED for that gunner only (it was an announcement on everyone's screen, S4). Every peer draws the trajectory arc and the ring ("RED READY" / "reloading" / "bucket empty"). It's exact: launched things fly without drag and each one gets its own velocity aimed at the ring. Reload 4 s.
- **Ammo:** the bucket reloads itself from your junk pile (anything of yours within 6 m) once the arm is back. The pile tops up every 6 s (up to 10), and junk that lands in your yard becomes yours: send it back. Teammates can load anything by hand (Use while holding it near the bucket). People can't be loaded or fired.
- **No crossing:** a player-only wall (14 m, invisible) stands over the fence, so nobody walks, jumps or gets flung over; junk isn't blocked by it. Anyone who still ends up in the other yard is **sent home** at once ("<name> got sent home"; Border jumper shame award).
- **Allowance:** each team earns $0.75/s ($0.25/s in the build), +$1 per thing landed in their yard, +$0.3 per HP of damage dealt (+$0.1 per HP taken), +$3 per catch, +$2 per lid block.
- **The SHOP counter (one shot each, dropped straight into your bucket):** a lemonade-stand counter at the yard's -z edge, the four things standing on it, a BUY button for each on its slanted console and an LED under it with the name and price (green when the team can pay, red when it can't; a press you can't afford flashes `NEED $6`, a buy flashes `IN BUCKET` for the team). No pads (2026-11-29). WATERMELON $10 (splat: knocks people over), BOWLING BALL $20 (knocks loose hut pieces within 1 m of what it hits), WIND-UP ROBOT $25 (marches to their tower and bonks it, 1 HP a bonk, ~19 HP if nobody grabs it in its 20 s; short enough to walk under hut walls), THE TOILET $50 (flattens every hut piece within 4 m, knocks everyone near it over, +12 HP splash on a tower within 4 m).
- **The UPGRADES counter (whole round, per team; the same kind of counter at the +z edge, LEDs show `$30`, `OWNED`, `BRICK PATCH 2/3 $25`, `SOLD OUT`):** BRICK PATCH +15 HP (3 per round, $15 / $25 / $35), QUICK RELOAD $30 (reload 4 s -> 2.5 s), SPIKED JUNK $35 (+50% tower damage from everything you send).
- **BRACE (the builders' ability):** a hazard-striped plunger on a post beside your hut (after the build): every snapped hut piece is back to full strength. Team cooldown 40 s, counted down on its LED (`BUILD` in the build phase, then `READY` / `23`).
- **Buttons:** every Siege button is a world button (DESIGN "World buttons"): only your team's light up and work, a click on one never grabs the fort piece next to it, refusals flash on the LED and clunk, nothing is a line on screen.
- **Defense:** hold Grab as enemy junk arrives to **catch** it (then throw it back, or load it): within 1.2 m and facing it (within 60° of where it comes from; it was 1.7 m and any direction, so defenders caught nearly everything, S5). A special caught bursts in your hands: the watermelon splats, the toilet lands on you, the bowling ball flattens you. Snapped hut pieces can be grabbed (prop meta `grab_frozen`, player.gd: frozen bodies were skipped, S2): that pulls the piece off. Holding a **trash-can lid** bats incoming junk away and makes you immune to splashes. Rebuild and BRACE the hut, grab their robots.
- **Awards:** tower buster (HP of damage), wrecking ball (hut pieces knocked loose), safe hands, lid lord, artillery officer (shots), architect (pieces snapped on), big spender, foreman (BRACEs), border jumper (sent home; shame).
- **Tuning (bot labs, perfect aim with ±0.9 m wobble, no catching):** before the tower (3 gnomes) matches ended at 44-160 s or ran past the bell; now 1v1 ends at 70-110 s and 3v3 at 64 s or the bell (three builders who rebuild and BRACE make a sturdy hut).
- **Players:** 2-16 (8 a side). Review 3.7 S1 (robot_team) was already fixed; S3 and S6 were about the gnomes, which the tower replaced.
- **Labs:** `siege` / `siege_solo` (a new player walks to the post, takes it, steers the ring onto their tower and fires a cinder block / a tire: `time_to_fire` ~1.3 s, `tower_dmg` ~11 / ~7), `siege_aim` (the far back corner: `land_err` < 1 m), `siege_ride` (a player in the bucket is not fired: stays home, tower untouched), `siege_home` (dropped in their yard, flung at the fence, dropped mid-air over their yard: back in ~0.02 s, tower at 100), `siege_load` (Use with a melon by the bucket loads it), `siege_fort` (3 pieces snapped with Use + 1 dropped; the first block shots only bleed through), `siege_hut` (a full 8-piece hut vs 8 recliners), `siege_toilet` (bought with the SHOP counter's button, flattens a full hut, ~30 HP), `siege_robot` (~19 HP), `siege_tower` (damage table per ammo kind at 14 m/s; the synced HP matches; the last HP falls, RED wins, collider off), `siege_upgrade` (QUICK RELOAD, SPIKED JUNK, a patch, a refused rebuy, BRACE and a refused second BRACE, all button presses through the server path), `siege_buttons` (every Siege button picked from an orbit-camera pose; team / money / owned / taken / cooldown refusals change nothing; MAN IT from 2.5 m pulls you onto the post, again lets you off; a click on the SHOP button doesn't grab the box in front of it), `siege_catch` (a snapped wall piece comes off in your hands; catch facing vs away; a melon bursts and knocks the catcher), `siege_1v1` / `siege_3v3` (scripted teams build, shoot, rebuild, BRACE, upgrade and shop until a tower falls or the bell; the bots press the buttons). `--lab=siege_view` / `siege_gunview` / `siege_buttons_view` set up screenshots.

### 10. Cul-de-sac Cup (kart race, free-for-all), built
- **Seeded box rows (2026-12-05):** the tracks never change; each race picks 4 of 6-8 candidate item-box rows per track, jitters them, gives them a pattern (full / staggered / split / bunched by a shortcut mouth) and flips trash cans between curbs. Seed 0 = the classic rows. docs/designs/procgen.md "Batch D", lab `kart_procgen`.
- **Goal:** 3 laps in a go-kart (~550-625 m a lap, ~45-55 s). The best-placed human across the line wins; alone with
  the CPU neighbours, only 1st place overall wins (review 3.8 S1). 2-16 players (CPU karts fill the grid to 4; a solo
  player can race the neighbours).
- **Tracks:** one of three, picked at random each race (never the same one twice in a row; the server picks and
  tells every client, late joiners too). Code: `scripts/modes/kart/` (`track.gd` base, one file per track).
  The host's DEFAULT track (vote card) replaces the random pick, and the pre-game's MAP VOTE (2026-12-03, same as
  Backyard Paintball's "Which map"; cards `ui/levels/kart_<id>.png`) can switch it before the race. Lab: `pregame_map_kart`.
  - **Maple Court** (the classic, wide and fast): Elm St north past Dad's minivan backing out of his driveway
    (beep beep beep), 240 degrees round the cul-de-sac island, east down Hedge Row and over the Hendersons' hedge
    (ramp jump), south on Oak Ave over the creek, west on Birch Ln. Shortcut: the backyard (trampoline, footbridge
    with no railings).
  - **Pinecone Park** (the hillside): a heightmap hill built in code with the road pressed into it. Two switchback
    hairpins up the hill (drift them), the ridge past the lookout, the long descent down Sledding Hill over the
    whoops (the park mower crosses it), round the duck pond and the bandstand hairpin. Shortcuts: the BMX dirt trail
    straight up between the switchbacks (rollers, 80% speed), and the **Duck Pond Jump**: a plywood ramp over the
    pond that you only clear with a boost (drift boost, coupon, jetpack); without one you swim.
  - **Back Alley 500** (backyards and alleys, tight): 8 m alleys between fences, nine right-angle corners, a chicane
    and a side alley, garbage day (truck parked half across the long alley, bins everywhere). Shortcuts: through the
    Kowalskis' garage (doors open 4 s, shut 2.5 s: time it or bonk), and along the Nguyens' pool deck (cuts the
    chicane; fall in the pool = back to the deck's start).
- **Controls** (keyboard / pad): gas W or LMB / RT (or stick up), brake + reverse S / LT (or stick down), steer A-D /
  left stick, **hop + drift** Shift or Space / LB or A, **item** RMB or E / RB or X, look round with the mouse / right
  stick. W + A/D is full gas *and* full lock (the move vector is stretched back from the circle to the square). You
  can't get out of a kart.
- **Handling** (2026-12-04 rework, `scripts/modes/kart/kart_drive.gd`, the same code on the server and in the
  driver's own client; mechanics modelled on the big kart racers, everything else ours):
  - **Body:** still a RigidBody3D (props, pies and items push it), but the code sets its velocity and spin every tick.
    Four raycast probes hold it 0.42 m over the ground on a critically damped spring; the only collider is one smooth
    box 35 cm off the ground, so curbs, kerbs and rims slide under it and the probes climb them (curb row: 100% of
    the speed kept, 0.5 m/s of bounce; it was 27% and 3.6 m/s). It always lines up with the ground under it, or in
    the air with the ground it will land on: no flips (0 in every lab). Arcade gravity (1.7 g): short hops, clean
    landings (no bounce, all the speed kept).
  - **Speed:** 90% of top speed in 1.4 s, 95% in 1.65 s (it used to be 0.38 s: no sense of speed building), brakes
    hard, coasts, reverses at 6 m/s. Boosts push past top and fade out over ~0.5 s.
  - **Steering:** sets the yaw rate directly, so it's instant (0.1 s to 63% on the server). Speed-sensitive: 2.5 rad/s
    at 5 m/s down to 1.45 at top speed (turn radius 9.4 m at full speed, 3.5 m at half; it was 5.6 / 2.4: twitchy).
    High grip (about 5 degrees of slide in a full-lock turn) and grip turns the velocity toward the nose rather than
    scrubbing it, so turning costs almost no speed. A little air control.
  - **Hop + drift:** press the drift button for a hop; steer while hopping (or within 0.25 s of landing) to start a
    drift that way. The kart slides ~25 degrees and always curves into the drift; the stick tightens it (into) or
    widens it (out). Mini-turbo charge builds faster steering into it: **blue** at 0.75, **orange** 1.6, **purple**
    2.6 (0.6 s / 1.3 s / 2.1 s holding it in); let go for a 0.55 / 1.0 / 1.6 s boost at 1.3x top speed. Sparks at the
    rear wheels in the tier colour, tyre smoke, a squeal, a charge blip per tier.
  - **Walls:** a glancing hit (under ~67 degrees) slides you along the wall and swings your nose round to it (30
    degrees: 88% of the speed kept at worst, back to full in 0.5 s); only a near head-on hit bounces you off (60
    degrees: 59% at worst). It used to stop you dead at 60 degrees.
  - **Kart vs kart:** no physics contact between karts (no pile-ups, no climbing on each other); overlapping karts
    are pushed apart and share the closing speed, so a side bump nudges you over. A boosting kart is the heavier one.
  - **Boost pads:** orange arrows on the road (one on each of the three longest straights; a track can list its own:
    `pads` in `track.gd`): 1 s at 1.38x. **Rocket start:** gas pressed with 0.15-1.15 s of the countdown left (as the
    1 shows) and held = 1.1 s boost at GO; pressed earlier than 2.2 s = a flooded engine (slow start, a puff).
    **Slipstream:** 1.6 s tucked in 3-12 m behind another kart at speed = 0.9 s boost (speed lines while you draft).
    Coupon / jetpack boosts are 1.45x. Grass: top speed x0.55 and slower pickup, but a boost ignores it.
- **Own-kart prediction (netcode):** the server owns every kart, but your own client drives your kart locally with
  the same code the moment you press a key, numbering every tick's input (`_s_kin`). The server plays those inputs back
  one per tick and answers with where the kart really is after each (`_c_ack`); the client compares that with its own
  history for the same input and eases the difference out (a bump, a pie, a boost it didn't know about; > 4 m = snap,
  e.g. a respawn). Everyone else's kart is a normal puppet. At 120 ms round trip (`kart_net`): the kart visibly turns
  in ~40-60 ms on your screen (it was 260 ms), 5 degrees in ~100-140 ms (352 ms), prediction error ~4 cm average.
- **Camera:** a chase cam (`chase_cam`, asked by camera_rig.gd): swings in behind fast (rate 7/s, it was 2.5),
  looks a little into the turn, shows some of the drift angle, widens with speed (+5 degrees FOV) and kicks out on
  a boost (+12). Mouse / right stick look round as everywhere. Speed lines round the screen edge while you boost
  (fainter while you draft). Engine pitch follows speed, revs on the grid while you hold the gas, lifts on a boost.
- **Items** (12, from spinning YARD SALE boxes; a 0.9 s "rummaging" roll first): flying pie (thrown ahead, homes a
  little), runaway cart (rolls straight, bounces off walls, bowls through up to 3 karts), leaf blower (cone blast
  ahead), air horn (blasts everyone within 8 m and clears traps round you), HOA letter (everyone ahead is fined: 70%
  speed for 3 s), lawn sprinkler (trap behind), garden gnome (heavy roadblock behind), lemonade spill (puddle behind:
  no grip for 1.4 s, 3 uses), fake yard sale (a decoy box behind), pool floatie (blocks one hit for 12 s), coupon
  (boost), blower jetpack (3 s rocket, ignores grass, bowls karts over). Hits spin you out for about a second.
- **Items in the Unity port (2026-12-21) are new:** weapons snatched off hooks over the road, two carried, twelve of them
  (`port/core/Kart/KartItems.cs`, `KartItemRules.cs`). The list above is the Godot game's.
- **Rubber band:** items by position (leaders get traps and floaties, the back gets jetpacks, carts and HOA letters);
  the back of the pack is up to 6% quicker. CPU neighbours (filling the grid to 4) ease off when ahead of every human,
  push when behind. They drive the same kart code as people (stick, gas, drift button): they follow the road with a
  look-ahead point (steering damped by how fast they're already turning), hop-drift corners that turn hard over the
  next 15-25 m and cash the mini-turbo in on the exit, use pads and slipstreams, steer round the van/mower/truck,
  take shortcuts now and then, half of them nail the rocket start, and fire items at karts actually in front of them.
  Bot top speed is 0.90-0.97 of a human's before the rubber band (was 0.87-0.95, when bots got a free fake-drift
  boost on every tight corner; now they have to earn their mini-turbos). 1-lap bot times (kart_court / park / alley,
  6 karts, over several runs): 42-54 / 43-48 / 40-51 s (fields within 3-8 s of each other), were 49-57 / 56-59 / 48-59.
- **Sound and effects:** every kart has an engine (a putter whose pitch follows its speed) and a tyre squeal when it
  slides or drifts (client-side from each kart's own motion and its snapshot flags: drift tier, boost, airborne,
  drafting, grass; sparks, smoke, flames and dust come from the same flags, no per-spark messages); drift charge blips, boost whoosh, item pickup, spin-out and hit sounds,
  air horn, countdown beeps, the minivan's reverse beeper, the garage doors. `audio/kart_*`.
- **Pop-ups:** only the countdown, GO, "<CPU> CROSSES FIRST" and "<you> WINS!" (or "<you>: 3RD" when the neighbours
  beat a lone human). The HUD is the clock; no standings list (2026-11-29: "it just needs a timer"). Everything else is
  in your own chip row: position, lap (FINAL LAP), item, drift level, floatie, WHOA / NO GRIP / FINED.
- **Grid:** two staggered columns up to 8 karts, four columns from 9 (16 within 17 m of the line; it used to put
  slot 8+ 21 m back, review 3.8 S2). The server picks the columns from the head count and sends them with the track.
- **Rules:** checkpoints in order (shortcut-proof), water or stuck = back to the last waypoint. Once a HUMAN finishes
  the rest get 30 s (a CPU crossing first doesn't start it, review 3.8 S3); the round ends when every human is done.
  Finished karts are out of the fight: no spin-outs, pies, carts, traps, fines or slips (S6). **Overtime:** the match
  clock (330 s) running out mid-race ends it there; the furthest-along human wins ("furthest along at the bell").
- **Awards:** win (best human), podium, fastest lap, Drift royalty, Menace to the neighbourhood (karts spun out by your
  items: an HOA fine or a lemonade slip doesn't count, S5), Knows a shortcut; shame: Gnome magnet (spun out most; a
  slip isn't a spin), Took the scenic route (most trips back to a checkpoint).
- **Labs:** `kart` (8 CPU-driven karts, host included, full race on Maple Court), `kart_solo` (1 human + 3 CPUs),
  `kart_drift` (drift reaches orange, boost speed), `kart_feel` (handling numbers on a flat test field off the track:
  0-top, turn radius, steering response, mini-turbo tiers and boosts, wall glance at 30/60 degrees, a curb row, a ramp
  landing, a side bump, flips; `scripts/modes/kart/feel_lab.gd`), `kart_net` (a real client at 120 ms / 1% loss:
  input-to-turn latency on its screen and the prediction error; `net_lab.gd`; on the serial list), `kart_court` / `kart_park` / `kart_alley` (6 karts, 1 lap, half of
  them take every shortcut; all must finish), `kart_jump` (the pond jump: boosted kart lands, unboosted one swims),
  `kart_items` (every item against a parked target), `kart_grid16` (16 karts: 4 columns, all on the road, none
  overlapping, everyone gets away), `kart_rules` (a CPU first doesn't start the 30 s; a finished kart can't be spun;
  a slip and a fine aren't hits; the clock running out: a lone human behind a CPU doesn't win, ahead does; the card's
  numbers match the constants). Screenshots: `--track=court|park|alley` forces a track; `--kart-shot=drift|boost`
  (chase cam) or `--kart-shot=drift_side` with `--cam=12,2.2,38,6,0.4,28` puts the host's kart in a purple drift or
  a boost.

### 10. Backyard Paintball (shoot, teams)
- **Goal:** Red vs Blue in a fenced backyard, best of 3 rounds (first to 2; a round ends when a team is wiped out). 2-16 players (8 a side on the large maps); alone, a bot fills the other team (as many as the other side has people, up to 3; gone once both teams have people; review 3.9 S2).
- **Overtime** (review 3.9 S6: no more winning by hiding at base): the round clock runs out with both teams standing -> OVERTIME (the score bar says so, red): no regen, no washing, everyone's paint health drips away at 6/s, so in ~17 s someone is out. A team wiped = the other takes it; both wiped on the same tick, or 20 s gone = the team that dealt more damage this round takes it (then more paint health left). Elimination rounds, not respawns: being out is short (you heckle from the deck with water balloons) and a wipe is the climax of the round.
- **A cartoony third-person shooter.** Over-the-shoulder camera with a centre crosshair. **LMB / RT fires** where the crosshair points, **RMB / LT aims down sights** (FOV zoom per weapon, 60% walk speed, much tighter spread, softer recoil). The crosshair is four ticks that open with your spread (bloom per shot, movement, air, sprint) and turn red over an enemy. Recoil kicks the camera up and mostly recovers. **R / X reloads** (also automatic when the magazine runs dry). **C / Ctrl / B crouches** (65% spread, half speed); crouch while sprinting = **slide**, jump mid-slide = **dive** (the old ragdoll dodge). Firing or aiming cancels the sprint.
- **Shots are hitscan with a paint tracer** (a fast ball + streak with a slight visual arc, then a splat that stays on walls and the ground; up to 450). The server resolves each pellet the tick it arrives: down the camera ray (with spread) to what is under the crosshair, then from the marker to that point (cover right in front of you still blocks), against where the targets were when the shooter saw them (**lag compensation**: rewind = round trip + 50 ms puppet smoothing, capped at 250 ms; 0.5 s of history per player).
- **Weapons** (scripts/modes/paintball/guns.gd, our own numbers): **MARKER** (start: 20 dmg, ~8/s, 20 / 60 paint, 1.5 s reload), **SLUGGER** (55 dmg, slow, 5 / 15, pin-point when aimed, big zoom), **SPLATTER** (8 pellets x 13, close range, 6 / 18). Headshots x1.6 (x1.25 for the splatter), damage falls off with range. Weapon pickups (THE BACKYARD: SLUGGER behind the shed, SPLATTER behind the table, respawn 20 s) and supply drops.
- **The hold** (pb_grip.gd, 2026-11-29: the marker floated by the hip, arms hanging): two hands, shouldered. A SkeletonModifier3D on each character puts the marker off the right shoulder along the aim (body yaw + the aim pitch, synced in the state packet) and solves both arms with a two-bone IK: right hand on the grip, left hand on the foregrip, elbows down. Legs and head keep animating. Off when knocked or out.
- **Trampolines** (BOING, THE BACKYARD and CUL-DE-SAC): a bounce (10.5 m/s up, ~5.6 m) never knocks you down: the mode keeps your velocity history in step while you're in the air and just after you land, so the "hit hard = knocked" check sees no jolt (it used to knock you on take-off and landing). Every map with trampolines has an **arena cage** (pb_map.cage: player-only walls 40 m tall on the fence lines, frictionless; balloons and paint fly through), the CUL-DE-SAC houses a player-only block from the top of the walls up (no roofs), and tree trunks a player-only cap (no standing on a 4 m trunk in the canopy).
- **Health:** 100 paint health; back at 14/s after 4.5 s without a hit; the kiddie pool (25/s), a sprinkler soak and a friendly water balloon (+30) wash it off faster. 0 = OUT: launched, then up on a **heckler deck**. Hits shove a little (no more stagger on every hit).
- **Ammo:** magazine + reserve per weapon. More paint: your base's **PAINT BUCKET** is a world button (its lid, in your team colour): aim at it and hold LMB to dunk the marker, +40 reserve a second (the click is the bucket's, the marker doesn't fire). An LED on its side shows your own reserve (green when full; a click when full flashes FULL; the other team's bucket refuses). No refill zone (no pads, 2026-11-29). Or a **paint jug** pickup (full; respawn 15 s). Bots walk to the bucket and dunk the same way.
- **HUD** (scripts/modes/paintball/pb_ui.gd, widgets only): crosshair, hit marker X (yellow = headshot, big red = elimination) + its sound for the shooter only (tick, headshot tink, kill confirm; docs/designs/sound_audit.md), floating damage numbers, paint-splat hit indicators round the centre pointing at the shooter, paint drips at the edges when low, a health bar (bottom left), the AMMO widget (bottom right: magazine big, reserve small, a pip per ball, reload bar, low-ammo flash), the score bar (top: points, round, clock, a pip per player), problem chips, a kill feed (top right: "Ann [marker] Bob", target icon = headshot) and a scoreboard (hold Tab / Back, after you're out, between rounds). The prompt is at most one key chip.
- **Problems (the point):** each round gets a different one at 8 s, and a second one joins at 45 s. Sprinklers (rotating jets knock you over and wash paint off), Biscuit the dog (steals your RESERVE paint; paint or slap him and he drops it as a jug anyone can grab; 4 hits and he goes inside), the leaf blower (a GUST chip warns, then the wind shoves you and makes paint drift), the robo-mower (drives lanes, eats hedges, launches people), a thunderstorm (slippery grass, lightning rings: a strike every 3.5-5.5 s, 35% of them aimed near someone, never the same person twice in a row, nobody struck or aimed at twice within 15 s, the yellow ring shows 2.4 s before it hits, and a strike is a shove out of the ring, never a knock-down: playtest 2026-11-29, "6 or 7 times in a row"), supply drops (SLUGGER, SPLATTER, a paint refill, or BIG HEAD: the other team's heads swell up for 15 s, big easy headshots). (RAPID FIRE and MEGA BALLS were folded into the weapons.)
- **Bots** (pb_bots.gd, lab teams and --bot clients): the same inputs as a player. They pick the nearest enemy they can see, react after a beat, aim with an error that settles while they track, fire in bursts, aim down sights at range, crouch sometimes, reload when dry or alone, duck behind cover to reload or when hurt, go for jugs / weapons nearby, and heckle when out. Hecklers: a pile of 5 water balloons per deck, one back every 3 s; after a throw you wait 4 s for the next (review 3.9 S1). A balloon nobody threw (rolled off the deck) does nothing (S4).
- **Maps** (scripts/modes/paintball/maps.gd + maps/<id>.gd, extends pb_map.gd): a map is data (bases, spawns, decks, jugs, weapon pickups, cover spots, bot waypoints, hedges, pool / trampolines / sprinklers / mower lanes, crate area, size, round time, max team) plus build() (every peer) and props() (server); shared pieces in maps/pb_kit.gd (walls with door / window holes, stairs, decks, framed stud walls, mounds, a MultiMesh batcher for repeated models). Every map is mirrored on x = 0 (RED west, BLUE east), has wall_in hard walls and decks for the eliminated.
  - **THE BACKYARD** (medium, 90 s): the original fenced lawn, kiddie pool, shed, hedges, trampolines.
  - **CUL-DE-SAC SHOWDOWN** (small, 80 s): two rival family houses across a dead-end street. Each house: front / back / side doors, many windows, stairs to an upstairs with a street balcony. A moving van in the turning circle, parked cars, bins; fenced backyards (the bases) with gates to the side yards, a trampoline and a treehouse each (SLUGGER up there). Fights come fast: through the house or round the side.
  - **PINECONE PARK** (large, 120 s, up to 8 a side): a gazebo in the middle, a duck pond (wade in to wash paint off), a playground each side (climbing tower with a slippery slide, SLUGGER on top), picnic shelters, hedges, trees, benches. Long lawns, broken up by trees and hedges.
  - **HALF-BUILT HOUSE** (medium, 95 s): a framed house in the middle (shoot between the studs, not walk), a half second floor (stairs inside), scaffolding on both ends, lumber stacks, concrete pipes, a cement mixer, a dirt pile to run up, port-a-potties.
  - **MALL PARKING LOT** (large, 120 s, up to 8 a side): rows of parked cars, cart corrals, light poles, a bus shelter, the shop fronts along the north (hecklers on the mall walkway), a parking deck in the middle north with ramps up both sides (SLUGGER on top, a car and a SPLATTER underneath).
  - **Which map** (map vote 2026-12-03, owner: "we need an option to pick the map"): the mode loads the host's DEFAULT map if one is set (vote menu, paintball card, host only: MAP: ROTATION / each map; saved in the host's settings.cfg), else the least recently played map that suits the head count (small: 10 players at most, large: 6 at least). The **pre-game shows a MAP VOTE** (scripts/map_vote.gd): a row of map cards (picture `ui/levels/paintball_<id>.png`, name, head-count range, vote bubble; your vote framed yellow, the one winning tagged WINNING / HOST; maps that don't suit the head count are dimmed and can't be voted) plus RANDOM. {move_left}/{move_right} (A/D, arrows, left stick) move your vote; the host's {sprint} (Shift / LB) LOCKS the host's pick (again: unlock). At the end of the pre-game the most votes win (a tie keeps the loaded map; no votes = the loaded map; RANDOM rolls among the maps that suit). Another map: the mode reloads on it with the same teams and the match (or the practice round) starts at once; after a practice round the same map plays for real (no second vote). The map is on round 1 ("CUL-DE-SAC SHOWDOWN / ROUND 1") and over the scoreboard. `--pb-map=<id>` still forces one. Labs: `pregame_map_keys`, `pregame_map_host`, `pregame_map_random`, `pregame_map_default`, `pregame_map_6v6`, `pregame_map_net` (a real client votes with D; a client joining after the switch builds the winner).
  - **Bots** walk straight when the way is clear, else along the map's waypoints (linked where two of them can walk to each other: doors, stairs, ramps).
  - **Hitboxes match what you see** (playtest 2026-12-04: the CUL-DE-SAC moving van was one 2.6 x 3 x 7.2 m box, 1.7 m above its hood, and ate shots). Paint hits layer 1 only (`paintball.gd paint_ray`); player-only walls (layer 2: the cage, deck barriers, the barricade, cart corrals) let it through. Models get colliders from their own mesh (`scripts/model_hull.gd`, on every peer incl. the dedicated server): `Kit.solid` / `Kit.car` = the exact triangles for paint, balls and props, plus smooth convex pieces round them on a players-only body (no snagging, no tunnelling); trees = the trunk only (canopies, bushes and lily pads are foliage: paint goes through); furniture props (lounge chair, table) are boxes that follow the model; code-built details that look solid collide (roof gables, trims, posts, shelter roofs, swings, the mixer's parts, corral rails), invisible boxes became player-only walls where they only kept people out (barricade, scaffold rails, cart corrals). Picket fences stop paint up to the top of the boards (`Kit.fence_wall`). The bus shelter glass and the site's chain link stay solid on purpose (see-through).
  - **Audit:** `scripts/hitbox_audit.gd` (`./lab.sh hitbox_paintball_<map>`, any mode: `--lab=hitbox_<mode>`, all modes report-only: `tools/hitbox_audit.sh`) copies every visible mesh to an audit layer and fires ray grids at every collider and mesh: FAIL when a collider sticks out > 10 cm with no mesh near (phantom) or a solid-looking mesh has no collider within 10 cm (thru), over >= 0.04 m2. `paintball_hitbox_culdesac`: paint rays 10 cm over / beside the van's silhouette pass, 10 cm inside hit within 10 cm of the drawn surface (746 lines), and real shots over the hood pass, into the side splat on it. Screenshots: `--show-hitboxes` draws what paint hits in magenta (players-only shapes faint cyan).
- **Network:** a 10 Hz state packet (11 bytes per player: + the aim pitch for the hold), tracers batched per tick (25 bytes each), hit markers / hurt notes to one peer, kill feed and scoreboard only on change. Mode traffic per client at 6v6 bots (this mode's messages + its HUD dictionary): ~10.6 KB/s before the redesign, ~2.7-2.9 KB/s after (`paintball_net` fails above 4 KB/s).
- **Awards:** eliminator, sharpshooter, headhunter, heckler of the year, action hero (slides and dives), untouchable, dog catcher; shame: human canvas, friendly fire, robbed by a dog.
- **Test:** per map: `paintball_map_<id>` (4v4 bots play a whole match on it: a normal end, bots reach cover, nobody stuck 8 s; `_6v6` on park and mall), `walls_paintball_<id>`, `unstuck_paintball_<id>`. `BOTS=4 SERVER_ARGS=--pb-map=<id> tools/net_smoke.sh 40 paintball`. Mechanics: `./lab.sh paintball_1v1 paintball_3v3 paintball paintball_bighead paintball_dog paintball_bots paintball_net paintball_spread paintball_aim paintball_lag paintball_reload paintball_elim` (bot matches; hip vs ADS spread; shots land on the crosshair; lag compensation hit vs miss; magazine / reserve / reload / refills; damage, headshot, elimination, feed, regen). `paintball_tramp_backyard` / `_culdesac` (every trampoline, 12 directions at sprint and at 12 m/s, and bouncing in place: never knocked, never tipped in the air, never outside the cage, never resting on a roof), `paintball_storm` (150 s of storm on 4 players), `paintball_bucket` (hold on the bucket refills, no shot, FULL and team refusals, no zone), `paintball_overtime` (a 1v1 nobody fights: overtime ends it inside 20 s, RED takes it on damage; the card's numbers match), `paintball_fill` (alone: a bot fills BLUE and plays), `paintball_map_park_8v8` (16 players), `team_id_paintball`. `--pb-problems=mower,storm` forces the problem rotation. Screenshots: `--pb-pose=hip|ads|hit|reload|board` (pb_lab.gd).

### 11. Lunch Wars (MOBA, teams, the long main event)
A MOBA with a bit of economy (owner, 2026-11-29). Full design and the owner's answers: docs/designs/lunch_wars_moba.md.
Code: `scripts/modes/lunch_wars.gd` (map, waves, towers, economy, sends, pets, bots, net, labs), `lunch_heroes.gd`
(heroes, levels, abilities, statuses), `lunch_items.gd` (the SNACK SHACK), `lunch_ui.gd` (HUD, shop, effects). Mode id `lunch`.
- **Goal (20 min):** take a lane's 2 towers (the lane is BROKEN), break the clubhouse walls, steal their LUNCH BOX and carry
  it to your PICNIC BLANKET. By the bell: more walls standing, then more towers, then more KOs; else a draw.
- **Teams:** 3v3 by default, up to 6v6 (`--team-size=N` / `LunchWars.next_team_size`). Bots fill every empty slot; a
  joining player takes over a bot's hero, level, items and wallet.
- **Pick (0:00-0:45):** HERO LOCKERS behind the clubhouse (world buttons; aim + {grab}); RANDOM = +$50. Each hero once per
  team (both teams may take the same one). Yard gates open at 0:45; no hero by then = a random one.
- **Heroes (8):** BOX KEV (tank), BAND-AID BRI (healer), SLINGSHOT SADIE (ranged), PJ PIP (melee), FIZZY FINN (area),
  BUILDER BEA (pusher), BUBBLES BO (control), WOOF WES (summoner: BISCUIT the dog follows him; FETCH! / heel, GOOD BOY!,
  GOOD AS NEW raises broken toys of either team, the ult brings the street's dogs; 6 units at most). Kits and numbers:
  the design doc section 6. Props from primitives on each kid (KEV's cardboard box, BEA's hard hat...).
- **Controls:** {slap} held = basic attack (melee arc, or ranged throws at what's nearest the crosshair). Q / E / R =
  abilities ({rotate} / {use} / reload): hold to aim (a strip / ring on the ground), release to cast. F = ultimate (same).
  Ctrl + the key = learn (a point a level; the signature basic from level 3, the ultimate at 6 / 11 / 15; 15 = all maxed).
  1-6 item actives, G or middle click = ping (GO on enemies, DEFEND on your buildings, HERE elsewhere; your bots answer), B = recall (3 s, moving or a hit cancels) / wake up now while napping ($50 + $10 x level, 3 min), P = shop,
  Alt = free mouse (tooltips; click an ability to learn). R reads the existing reload bit; F, 1-6, B, P are raw keys sent
  as a reliable mode RPC. **Controller:** Q = LT, E = X, R = B, ultimate = Y, LB + the button learns, D-pad left / right picks an
  item slot and R-stick click uses it (LB + R-stick click pings), L-stick click = recall / wake up / (in your yard) the shop, where the D-pad moves and
  R-stick click buys. The only shared change: game.gd asks the mode's optional `local_input_bits(b)` (pad R off X).
  Hold {scores} after the pick: the Tab scoreboard (this card is in the pause menu then).
- **Waves:** every 30 s from 1:00 per lane per team out of the TOY CHESTS: 3 robots + 2 lobbers (more at 4v4+), a tank every
  3rd wave, a MEGA ROBOT (700 HP siege toy, rallies toys within 6 m +25% damage) on a broken lane, MEGA WAVES (+50% HP and
  damage) once both enemy lanes are broken, SUGARED waves (+40% damage, -35% damage taken, +20% speed) for 120 s after the
  ICE CREAM TRUCK, +2 robots in SUDDEN RECESS; +4% HP/damage a minute from 5:00. Toys hit toys first,
  then buildings, then kids (x0.6); a kid who hits a kid near them draws them for 2 s; toys near their own lunch carrier go for enemy kids
  within 6 m of it.
- **Towers:** OUTER (dart) and INNER (sprinkler, splash) on each lane, ROOF SPRINKLER behind the clubhouse (2 targets, reaches
  enemy kids anywhere in its yard). Toys first; switch to a kid who hits one of their kids in range; +30% a shot in a row on
  a kid. Fortified (half damage) before 3:00, backdoor protection (-75% with no attacking toys within 10 m). Inner after the
  outer; walls and the roof after a broken lane. Walls 500 HP, taped back at 50% (not with an enemy kid within 6 m).
- **Economy (one wallet):** $150 start, $6 / 10 s + send income, toy bounties shared by kids within 12 m (+25% last hit; sent
  toys pay 40%), KO $60 + $6 x level + streak (+$50 first KO), assists share $40, towers $120 a kid (+$50 last hit), walls $30
  a kid. XP: toys within 14 m, KOs, towers, 30 a minute passive, +20% catch-up.
- **SENDS:** 7 buttons on each TOY CHEST (PUPS, BRICKS, PLANES, GUNNERS, TEDDY, MAGNET, BOSS): queued into that lane's next
  wave, +$1-8 allowance for good, unlocks over time, BOSS on a 90 s chest cooldown, 24 sent toys alive a lane.
- **SNACK SHACK:** the SHOP button (or P) opens the shop panel; buy in your yard only. 6 parts, 12 finished items (2-step recipes:
  owned parts count), BAND-AIDS; actives on 1-6 (SOAK, BRACE, ZOOM, COMING!, PATCH UP, TIME OUT, BAND-AID). Sell for half.
  Round 5 build choices: LUCKY PENNY (crits), SOUR WARHEADS (anti-heal), TIME-OUT CARD (1.5 s stasis), SPIKY BACKPACK
  (thorns); FOAM BAT splashes melee hits onto nearby toys.
- **Combat feel (round 5, `lunch_feel.gd`):** basic attacks wind up (0.12 s melee / 0.1 s throws: the hit lands at the
  release, a melee release lunges), crits (x1.75: LUCKY PENNY, SADIE's every 5th shot), hit flashes, hit stop, toy
  squash, sparks, impact sounds, punchy numbers (white / orange crit / violet ability / gold killing blow / red on you), a
  red screen edge when hurt, screen shake on big moments only (Screen effects setting), a bigger +$ and coin sound on
  last hits, KO banners (FIRST BLOOD, DOUBLE / TRIPLE KO, SHUT DOWN, ON A ROLL), cast rings, shot trails, a target ring
  under what your attack would hit, and SUPER SLINGSHOT's 0.4 s line telegraph. KEV's E is the taunt NYAH NYAH!.
- **Toy models:** the lane wave and the animal sends are CC0 Quaternius models (`models/lunch`, models/CREDITS.txt) on
  team-coloured stands; bricks, teddies, paper toys, gnomes and the truck keep their block looks.
- **Home:** the fountain (within 9.5 m of your NAP TENT: the tent and SNACK SHACK corner, not the clubhouse) heals 8% HP and
  energy a second; nap = 4 s + 1.4 s x level + 3.5 s a minute from 10:00 (+3 s in recess),
  x1.1 a kid a side above 3 (6v6 x1.3), so late fights decide games; MOM'S PICK-UP (buyback) $100 + $10 x level + net
  worth / 15; alarm bell on a steal. The lunch carrier walks at 63% (x0.9 on top of the 70% for holding
  anything) with their clubhouse whole, lighter with each wall piece torn off: full speed with all 12 gone; at least 70% in
  SUDDEN RECESS.
- **HUD:** portrait (level, XP, unspent points), 4 ability squares (key chips, rank pips, cooldowns, energy, learn plus, lock
  chip), HP + shield + energy, 6 items, wallet + income, BISCUIT card for Wes; teammates on the left; towers, KOs and the
  waves sent and the next one's countdown under the clock; kill feed top right; minimap with vision (enemies show only near
  your kids, toys, towers, yard, and WES's pets, which scout 15 m); nap card with the buyback key; hero cards at the
  lockers; projectile, ground-ring and coin-pop effects; bars with level badges over kids, thin bars over toys; sent toys
  wear their sender's colour ribbon; every ability has a cast sound. **Tab:** scoreboard per team (KOs, towers, walls) and
  per kid (hero, name, level, K / D / A, 6 items, net worth). The generic key-hint line is hidden under this HUD.
- **Bots:** pick missing roles, lane behind their wave (last hits 70% of the time), fight with the numbers, go home under 30%
  (recall when quiet), shop at home (role builds: BAND-AIDS, boots first, six finished items, GOALIE PADS sooner against a
  fed enemy; item actives used), send from the chests (any send when rich, late too). Team strength = levels + items:
  they push together after a won fight (what's up of ours 1.5x theirs: the whole team), or on a timer / a big wave unless
  behind (a team under 80% farms its half and defends); towers when their toys tank, walls, the roof with a wave on it or
  while they nap; back off after a lost fight; with a gap open they take the fight to the defenders. A thief goes in from
  10:00 when more of us are at their clubhouse than they can bring to the carry; escorts block behind the carrier, who goes
  home down the lane with fewer of their towers. A team 1 up after a won fight takes the ICE CREAM TRUCK. Bots use
  COMING! like a TP scroll (a job 45 m+ away: back to lane, a push, defending home) and answer people's pings (the two
  nearest go there for 15 s and answer ON MY WAY). Defenders chase thieves and tape walls back (one bot a slab); napping bots
  buy back only to save the lunch or join a won push.
- **Network:** FAST 4 Hz per recipient (clocks, your record, per kid HP / nap / status bits) + SLOW on change (towers, chests,
  per kid hero / level / K-D-A / items), the 10 Hz toy stream (pets ride it), effect RPCs. `lunch_net`: ~19 KB/s per
  player with 160 toys.
- **Labs:** `lunch_pick` (lockers through the button path), `lunch_combat` (rank rules; every hero casts every ability),
  `lunch_pot` (shop: recipes, sell, actives, slots, home only), `lunch_tower` (aggro switch, fortify, backdoor, locks),
  `lunch_sends`, `lunch_siege` (wave makeup, they meet and fight, tanks), `lunch_lane` (pace at 4:00; `LW_FULL=1` a whole
  match, which must end in a steal: first tower, broken lane, steal, levels a minute, sides and builds), `lunch_heist`,
  `lunch_repair`, `lunch_steal`, `lunch_net`, `lunch_jungle`, `lunch_endgame` (by hand: bots at 10:00 with a lane broken must steal
  before the bell; `LW_DEBUG=2` prints every bot), `lunch` / `lunch_bots` / `lunch_6v6` (bot matches; `LW_FULL=1` whole).
  Screenshots: `--lunch-at=x,z [--lunch-hero=id] [--lunch-clock=s] [--lunch-board] [--pad]`.
- **Bigger teams:** tower HP +20% and shared XP / (1 + 0.1) per kid a side above 3 (6v6: +60% HP, XP x0.77), so 6v6 paces
  like 3v3.

### 12. Team Line Tower Wars (lane defense, teams), first playable
Our take on the team versions of the Warcraft III "Line Tower Wars" custom maps (and the Legion-TD style of team lane
defense). Code: `scripts/modes/team_line_tower_wars.gd` (mode id `tltw`). Original names and art only.
- **Research, the genre's core loop:** every player owns a lane; creeps walk it toward an exit; you build towers that both
  shoot and *maze* (creeps take the shortest open path, blocking is forbidden); you *send* creeps at an opponent, which costs
  gold now but permanently raises your income, paid on a timer; every creep that leaks costs lives; stronger sends unlock
  with time; last one with lives wins. **Team versions** add shared lives, sends that go to the opposing team's lanes,
  helping a teammate's lane (defending it, pooled upgrades/king-style team buys), sender/builder roles and saving up for a
  combined big send.
- **Goal (no clock, round 4):** RED vs BLUE, 1-8 yards per side (3 by default, more if more people, up to 16 players; `--team-size=N` or
  `TeamLineTowerWars.next_team_size`). Pests that reach your patio knock over the team's plastic **FLAMINGOS** (shared lives,
  20 + 15 per yard). Out of flamingos = lose: the last team standing wins (WC3; the 20:00 "more flamingos wins" end is
  gone, owner 2026-12-03). Bot matches end by flamingos in 15.8-20.9 min at 3v3 and 17.4-20.4 at 6v6.
- **Builder races (round 4, both modes; docs/designs/tower_wars_wc3.md "Round 4", `scripts/modes/ltw_races.gd`):** each
  player picks a race on the race card in the match's first 20 s: BACKYARD (the four towers below), GREEN THUMB, GARAGE,
  KITCHEN, POOL PARTY (five towers each, Team units). Your card builds / researches your race's towers; you can still
  upgrade a teammate's tower of another race to level 3, but only its own race researches its branches.
- **Map:** yards side by side on each team's half (RED -x, BLUE +x), the street between them. Each yard: a 7 x 16 lawn grid
  (1.5 m squares), the back gate on the alley (pests come in) and a patio (pests go out; you spawn here).
  The sidewalk joins every patio and the street. The street has each team's flamingo lawn. No pads anywhere.
  Unused yards are fenced off with a SOLD sign; a person who finds every bot yard taken opens a new pair of yards.
- **Controls (RTS style, both Tower Wars modes, 2026-11-29 playtest):** the owner's verdict on the old {use} text menu was
  "unacceptable, unintuitive": they asked for Warcraft 3-style hotkey + mouse placing with a ghost and hover tooltips.
  So the mouse is **free** in these modes (`cursor_mode = true`: hud.gd doesn't capture it, the camera rig stops
  orbiting, the crosshair hides); the rest of the game keeps the captured orbit camera. Why a free cursor rather than
  "hold a key to free it": in Tower Wars you point at the lawn all match, and a held key would be held all match.
  - **Camera:** a high RTS view that follows your kid, resting a few metres up your yard (`HOME_PAN`) so the whole maze
    and your kid both fit. Wheel zooms (out to 40 m), middle-drag turns and tilts, the screen edges pan, a minimap click
    looks there, F1 comes back. {move} still walks your kid (WASD).
  - **Build:** a build button (or its hotkey) picks the tower: a see-through **ghost** of it follows the cursor over the
    lawn with its range ring, **green** if it can go there, **red** with the reason next to the cursor (would close the
    path, a pest is there, taken, not your yard, can't pay). LMB builds, Shift+LMB keeps placing, RMB / Esc cancels.
    **You build anywhere in your own yard (Team: any yard of your team) without walking there:** WC3 builders walk, but
    here you'd be steering the kid with WASD while aiming with the mouse for every tower of a 60-tower maze; the cursor
    already says where. The kid stays for slapping pests (Team) and being there.
  - **Select:** click your own tower: the card's top row becomes UPGRADE / SELL (press twice) / BACK and the middle
    panel shows its stats and range; click empty ground, RMB or Esc deselects.
  - **Command card:** 6 x 2 (bottom right). Top row: build (keys 1-6) or the selected tower's commands; bottom row:
    the sends (keys 7, 8, 9, 0, -, =), always there. There are no pads.
  - **Tooltips:** hover a tower, a pest, a card button or the minimap: a compact popup (name, what it does, stats /
    cost). Those and short key chips ("LMB place · Shift keep placing · RMB cancel") are the only text.
  - **Controller:** the right stick moves an on-screen cursor (pushed against a screen edge it pans), {grab} clicks,
    {slap} cancels; D-pad left/right walks the card and {use} presses it; D-pad up/down zooms; R-stick click comes
    back to your kid (F1); LB switches the send tier.
  - **Server authority:** the client only asks: `_s_req(action, arg)` = build kind at a cell / upgrade / sell a cell /
    send a pest / chip in. The server checks yard, cell, gold, path (and who built it, for sells) and rate-limits
    (about 12 a second, bursts of 20); refusals come back as the red note by the cursor. Grab and use are masked off
    people's bodies (`button_mask`) so clicks don't make the kid grab the air.
- **Towers:** **GARDEN HOSE** $10 (blocker, single target, hits drones), **SPRINKLER** $30 (soaks everything near:
  damage + slow, hits drones), **BBQ GRILL** $45 (big damage + splash, ground only), **TRAMPOLINE** $35 (bounces a walker
  2-4 squares back up the yard; the HOA President is too heavy and just gets hurt). Three levels each; anyone on the team
  may pay to upgrade, only the builder's yard can sell (75% back, WC3). **Damage types vs armour** (WC3 attack / armour
  types, the solo table): hose + sprinkler water, grill fire, trampoline impact; gnomes ceramic, raccoons fur, mower +
  drones metal (the mower keeps 10% flat armour too), the HOA President plain. Tooltips say what's strong / weak.
- **Tech tree (WC3 research + branches, 2026-12-03):** the build row's 6th button opens RESEARCH (per player: hose $120,
  sprinkler $150, grill $200, trampoline $160; 20 s). Whoever pays for a level-3 tower's next upgrade picks one of two
  level-4 branches (if THEY researched it): GARDEN HOSE -> FIRE HOSE (70 water) / SOAKER CANNON (chills); SPRINKLER ->
  IMPACT SPRINKLER (harder soak) / ICE MISTER (72% slow); BBQ GRILL -> SMOKER (1.8 m splash) / BUG ZAPPER (zap, jumps to
  3, hits drones); TRAMPOLINE -> BOUNCE HOUSE (bounces all in range) / SUPER TRAMPOLINE (7 squares). Level byte 4 / 5
  (`_ts()`, `_spent_at()`); each branch has a topper and a star. Bots research and branch once their yard is all level 3. Towers belong to the builder's **yard**, so a bot or
  person who takes the yard over keeps them (review S1).
- **Pests (sends):** GARDEN GNOMES (3 for $10, +1 income), RACCOONS (2 fast, $20, +2), RIDING MOWER (tank, armour,
  $40 +3, from 2:00), DELIVERY DRONES (2 fliers that ignore the maze, $55 +4, from 4:00), HOA PRESIDENT (boss, $130 +8,
  from 7:00, takes 5 flamingos). **Send tiers (WC3 LTW Reforged, round 2):** the card header's I / II / III tabs
  (click, ` / LB) switch the five sends: TIER II 7:00-9:00 (GNOME KINGS x2 $70, RACCOON GANG x4 $120, LAWN TRACTOR $200,
  CARGO DRONES x2 $220, CODE INSPECTOR boss $650), TIER III 10:00-12:00 (GARDEN GIANT $350, BLACK BEAR $500, COMBINE
  HARVESTER $900, BLIMP $800, THE WHOLE HOA BOARD boss $2600, 12 flamingos); the tier-I models scaled up / recoloured,
  heavy ones (tractor, giant, bear, combine) can't be bounced and take half the slow. Bots send from the top two open
  tiers and often save for the newest; a 3v3 bot game now spends its gold and swings on stolen flamingos to the end
  (the match stays 20 minutes). **Stock (WC3):** each player banks a few sends of each kind (gnomes 15, refilling one a
  second; raccoons 10 / 1.5 s; mower 6 / 3 s; drones 5 / 4 s; president 2 / 30 s): the number in the button's corner and a
  dark refill sweep. A send goes into the enemy yard *straight across from the team yard your kid stands in*
  (your own, normally), so you can walk into a teammate's yard to pile on one enemy yard. **Leaks steal lives (WC3):** a
  player-sent pest that gets in stands one of the sending team's knocked-over flamingos back up per flamingo it took (up
  to the team's max); neighborhood waves steal for nobody (this replaced the little gold a leak used to pay). Kills pay a bounty to the tower's builder
  (or the slapper: Slap does 12 to pests in your team's yards).
- **Money:** income every 12 s (start $80, +10 base). **Neighborhood waves** every 45 s from 1:00 hit every yard of both
  teams (gnomes, raccoons, mowers, drones, later a president; each costs 1 flamingo) so even quiet yards get tested.
  14:00 **BLOCK PARTY**: waves every 25 s, income x1.5, pests +8% HP per minute; from 20:00 that compounds (+15% a
  minute) and every wave adds tier-II pests (tier III from 25:00), so the match ends. A yard that opens
  mid-match (a 7th+ person) starts with $80 + $40 per minute played (review S4).
- **HOA BOARD (team chip-in, $40 a press; the last button of the card's bottom row opens it, BACK returns):** prices
  are for 3-yard teams and scale with team size (x size / 3, review S2): WATER PRESSURE (+15% damage for all team towers, 3 levels), MORE FLAMINGOS
  (+6, three times), BLOCK PARTY (from 3:00, $180: 5 gnomes + 2 raccoons (+ a mower late) into EVERY enemy yard; chipping in
  raises your income), HELP A NEIGHBOR (gives $25 to your poorest teammate).
- **HUD:** the shared LTW HUD (scripts/ui/ltw_hud.gd, both modes), laid out like the classic console: top bar = both teams' flamingos | the clock | gold, income, pests at your gate, status (BLOCK PARTY countdown); NEXT INCOME box and a scoreboard on the right (B folds it); bottom: minimap (yards, towers, pests, players; click to look), the selected thing (you, the tower you selected or the one you're placing) and the 6 x 2 command card with little 3D-rendered icons. Top left: the last sends.
- **Build time, cancel, group orders (WC3, round 3):** as solo: a tower is a construction site for 1.5 s and an upgrade
  takes 2 / 3 / 4 s (scaffold poles on the prop, which carries the state as the 6th `tw` byte), blocking but not
  shooting; SELL while it works is CANCEL and whoever paid gets it all back (so a teammate can cancel the upgrade they
  paid for). Drag box / double-click / Ctrl+click / SELECT ALL select every tower of a kind and level in one yard;
  UPGRADE ALL / SELL ALL (your own) go as one request.
- **Bots:** every empty yard is a bot (a real body, peer id < 0; they walk to the square before building, server side). They build the classic WC3
  maze (round 3: a wall on every other row, 1-13, open at alternate ends, so pests walk a one-square corridor across the
  yard seven times; grills in the middle of each wall, sprinklers by the gaps, two trampolines), then upgrade; send about
  a third of what they spend (less while leaking, a lot when rich), picking pests whose armour the yard across is weak
  against, and chip in at the HOA board. A joining player takes over a bot's yard.
- **Network:** towers are frozen props with `net_sync` off (in the spawn log for late joiners, never in snapshots). Pests are
  not entities: the server walks them on the grid (BFS flow field per yard) and sends 10 bytes per pest 8 times a second
  (chunks of 140); clients interpolate. Deaths/leaks are one reliable batched list; tower shots ride with the snapshot as
  int pairs and are drawn as hose/flame streams. A 3v3 peaks around 100-200 pests.
- **Awards:** Pest control, Landscaper, Mail-order menace (sent), Tycoon (income), Good neighbor (chipped in / gifts);
  shame: Left the gate open.
- **Labs:** `./lab.sh tltw_path` (a full wall is refused, a maze stays open, tough gnomes walk 45+ squares and get in),
  `tltw_build` (requests: own and teammate yards ok, enemy refused, a teammate upgrades but can't sell, towers survive a
  takeover), `tltw_work` (round 3: build time, no shots while building, cancel refunds, group box / upgrade / sell /
  double-click through the HUD), `tltw_keys` (the RTS controls through the HUD: hotkey, ghost, click to build / select, upgrade, sell, Shift,
  RMB, a send, the HOA page; a controller send), `tltw_ghost` (green / red for the right reasons, the server refuses the
  same, floods dropped), `tltw_tips` (tooltips over a tower, a pest, the minimap, a card button), `tltw_towers` (a bot
  maze stops a stack of sends; grills can't hit drones, hoses can), `tltw_send` (card sends land across, from a
  teammate's yard too; a BLOCK PARTY fills every enemy yard; HOA prices scale), `tltw_3v3` (bots, 2x clock: a team wins),
  `tltw_6v6` (8 v 8 perf), `tltw_econ` (stock: the 16th gnome send refused, refills; a leak steals a flamingo back;
  fire vs fur / ceramic), `tltw_branch` (no branch before research; a BUG ZAPPER zaps 3 incl. a drone, a BOUNCE HOUSE
  bounces 2, a SOAKER CANNON chills). Screenshots: `--tltw-demo`, plus `--tltw-shot=ghost|tower|pest|select|hoa|research` to point the cursor.
- **Goal (no clock, 1-16 players):** last yard standing (WC3; the 20:00 "most lives" end is gone, owner 2026-12-03). Every
  pest that reaches your back door costs lives (20 to start; mowers 2, the ice cream truck 5). If every human yard is
  overrun the match ends (the bots "split the block"). Bot matches end by elimination in 14.5-17.1 min with 4 yards (12 matches on the final numbers, 39 earlier ones 14.8-17.1) and 16.7-17.8 min with 8 (3).
- **Builder races (round 4):** the match starts with the race card (20 s, or until every human locked in; the clock
  waits): BACKYARD (the five gadgets below), GREEN THUMB (thorn hedge, bee hive, compost heap, tangle vines, sunflower:
  toxic poison and gold), GARAGE (nail gun, jumper cables, paint sprayer, oil slick, workbench: chain zaps, paint, a
  damage aura), KITCHEN (toaster, popcorn popper, hot sauce, freezer, frying pan: burns, splash, the hardest slow, stuns),
  POOL PARTY (squirt gun, super soaker, cannonball, wave machine, lifeguard chair: range, push-back, a haste aura). Each
  gadget has 3 levels and 2 researched branches. Full table, specials and balance: docs/designs/tower_wars_wc3.md
  "Round 4". Kinds `1 + 5 * race + slot`; the card's buttons are slots, mapped to your race by the server.
- **Map:** one fenced backyard per player side by side (4 by default, more if more humans join, up to 16; `--lanes=N`).
  Each yard: a GATE at the far end (pests come in), an 11 x 18 checkered lawn grid (1.3 m tiles), a patio and the house
  (back door = the exit), a driveway. Fences keep everyone in their own yard. Humans are seated as far apart round the
  ring as possible (two humans in 4 yards: yards 0 and 2, review S4).
- **Controls:** the RTS controls of section 12 (free cursor, ghost placing, select, 6 x 2 card, tooltips, controller
  cursor, server-checked requests). Top row: the 5 gadgets (keys 1-5); bottom row: the 6 sends (keys 7-=).
- **Mazing rule:** gadgets block their tile. A build that would cut the gate off from the door, trap a pest, or land on
  a pest is refused (with the reason). Pests path with 8-direction Dijkstra, no corner cutting. Flying drones ignore it.
- **Gadgets:** SPRINKLER $15 (cheap maze filler, water; was $10, review S3), BALL LAUNCHER $35 (long range, the only anti-air, impact),
  BBQ GRILL $45 (splash fire), KIDDIE POOL $30 (slows 35-60% + a little water), TRAMPOLINE $40 (bounces a pest 2-4
  tiles back up the path; not the truck; a bounced pest can't be bounced again for 3 s, review S5). Damage vs armour (`MULT`): water shorts metal, impact cracks ceramic,
  fire roasts fur, zap fries metal and fur (and fizzles on ceramic). Tooltips say what each is strong / weak against.
- **Tech tree (WC3 LTW research + branching upgrades, 2026-12-03):** the build row's 6th button opens RESEARCH: one
  research per gadget (sprinkler $120, launcher $180, grill $200, pool $150, trampoline $180; 20 s, a timer on the button
  and the portrait). A researched level-3 gadget upgrades in place into one of two level-4 branches (the card's slots 1
  and 3; sell stays on 2): SPRINKLER -> PRESSURE WASHER (110 water, single) / SNOW CONE MACHINE (chills what it hits);
  BALL LAUNCHER -> PITCHING MACHINE (rapid) / BALLOON CANNON (water splash, air too); BBQ GRILL -> SMOKER (2.4 m
  splash) / BUG ZAPPER (zap, jumps to 3 pests, hits drones); KIDDIE POOL -> WAVE POOL (75% slow) / HOT TUB (fire aura);
  TRAMPOLINE -> BOUNCE HOUSE (bounces every pest in range) / SUPER TRAMPOLINE (7 tiles). Each branch has its own look
  (a pump, a snow cone, wheels, a balloon, a chimney, a lantern, a slide, a tub rim, a castle, a net) and a star pip.
  Grid level byte 4 / 5 = branch 0 / 1 (`stat()`, `spent_at()`). Bots research once everything is level 3, then branch.
- **Stock + stealing + catch-up (WC3 LTW, 2026-12-03):** every send has a STOCK per player that refills one at a
  time once unlocked (gnome 20 / 0.5 s, raccoon 12 / 1 s, mower 8 / 2 s, drone 6 / 2.5 s, flock 5 / 3 s, truck 3 / 12 s),
  shown as the number in the button's corner plus a dark refill sweep. A pest that gets in STEALS the lives it took for
  its sender (up to 40; rush-hour pests steal for nobody). When your attacker is knocked out and the next one round the
  ring has more income than they had, you get the difference once as gold.
- **Pests (sends):** GARDEN GNOME $6 (+1 income, ceramic), RACCOON $12 (+2, fast, fur, 0:45), ROBO MOWER $25 (+3,
  tank, metal, 2:30), DELIVERY DRONE $30 (+3, flies, 4:00), FLAMINGO FLOCK $45 (+4, five at once, 5:30), ICE CREAM
  TRUCK $200 (+12, boss, 9:00). Bigger sends give less income per dollar. A full gate (40 queued) refuses sends.
  Sends go round the ring to the next yard still standing; the HUD shows the ring with everyone's lives. Sends work
  from anywhere (no pads).
- **Send tiers (WC3 LTW Reforged's tier buttons, round 2, 2026-12-03):** the card's header has I / II / III tabs
  (click, or ` / LB cycles the open ones; a newly opened tab glows) that switch the bottom row. TIER II opens 7:00-10:00:
  GNOME KING $70, RACCOON GANG (4) $110, RIDING MOWER $180, CARGO DRONE $170 (flies), FLAMINGO PARADE (6) $220, GARBAGE
  TRUCK $650 (boss, 8 lives). TIER III 10:00-13:00: GARDEN GIANT $320, BLACK BEAR $480, TRACTOR $800, BLIMP $750 (flies),
  FLAMINGO STAMPEDE (8) $900, MONSTER TRUCK $2600 (boss, 12 lives). They are the tier-I models scaled up (some
  recoloured, kings crowned) with far more HP per gold, because the gate lets one pest in at a time: late gold buys
  HP per pest, not more pests. HEAVY ones (riding mower, garbage truck, giant, bear, tractor, monster truck) can't be
  bounced and take half the slow. Income per gold drops a little per tier. The server picks the kind from the slot +
  the tab (`_srv_req` arg). Bots send from the top two open tiers and often save for the newest one. From the 4th
  RUSH HOUR wave (~14:00) one more of each wave's pests is its tier-II version every wave. Bot matches (4, 6, 8 yards)
  now end by elimination around 15-18 min with little gold left over (were: the clock at 20:00, 10-48k unspent, 0-1
  yards out); `ltw_bots` / `ltw_bots8` assert it.
- **Grid hotkeys (option):** Settings > Controls > "Tower Wars: grid hotkeys" lays the card out as Warcraft 3's 4x3
  (QWER / ASDF / ZXCV, the same 12 slots read left to right, top to bottom). While the card is up those letters belong
  to it (WASD stops walking the kid, arrows still do; E / Q / R / C / V lose their usual jobs) and come back after.
  1-= stays the default (both modes).
- **Build time + cancel (WC3, round 3, both modes):** a new gadget is a construction site for 1.5 s (wooden scaffold,
  the model squashed inside it, a green progress bar over it); an upgrade takes 2 s (to level 2), 3 s (level 3) or 4 s
  (a branch) under scaffolding. The tile is blocked at once (no instant panic walls), but it doesn't shoot until the
  work is done. While it works the card shows BUILDING / UPGRADING with the seconds left and SELL becomes CANCEL:
  the whole price of the construction / upgrade back (WC3 cancel; a finished gadget still sells for 75%). The level
  byte sent to clients carries the state (`| busy << 4`), so it costs no bandwidth; a levels-only change sends no tiles.
- **Group orders (WC3 box select, round 3, both modes):** drag a box over your gadgets (LMB drag on the lawn), or
  double-click / Ctrl+click one, or press the card's SELECT ALL (slot 4, the controller's way in): the group is every
  gadget of that kind and level (a box takes the most common kind + level inside it; gold squares mark the group).
  The card becomes UPGRADE ALL (branches: ALL to X) / SELL ALL (press twice) / BACK with the total; one request
  (`_s_req_many`) upgrades as many as the gold covers, skipping ones still working. Up to 64 gadgets (Team 48).
- **Economy:** start $60, income 10 + sends, paid every 12 s. Bounty for every pest you knock out. Pests get BOLDER
  (+100% HP every 5 minutes) so late sends hurt; RUSH HOUR from 13:00 sends free mowers (then trucks and drones) to
  every yard every 20 s, so matches end; with no clock (round 4) tier-III pests join every other wave from 20:00
  and from 20:00 pest HP also doubles every 5 minutes. Rush-hour pests have their own queue, so they never block a player's send, and
  ramp more gently (2 + n/2 mowers, n/3 trucks, drones from the 4th); if the last yards fall on the same tick, whoever
  held out longest wins (review S1, S2).
- **HUD:** the shared LTW HUD (scripts/ui/ltw_hud.gd, both modes), laid out like the classic console: top bar = your lives and the yard you send to | the clock | gold, income, pests at your gate, status (RUSH HOUR countdown); NEXT INCOME box and a scoreboard on the right (B folds it); bottom: minimap (click to look), the selected thing and the 6 x 2 command card. Pests have health bars; gadgets shoot visible water / balls / flames.
- **Bots** fill every empty yard (player bodies that walk to the tile or the driveway before acting, server side; a joining human takes over a
  bot yard, a leaver's yard goes back to a bot). They build the classic WC3 LTW maze (round 3): a wall on every other
  row (2-16) open at alternate ends, one wall at a time from the middle out, a special in each wall's middle (it
  covers the corridors on both sides) and more at the walls' third points, so pests walk ~100 tiles instead of 18 (80
  gadgets). They keep about half their spending in gadgets (more when sent at / leaking), add launchers when drones
  show up, and send the rest: income sends early (tier I weighted by income per gold), drones if the target has no air
  defence, and pests whose armour the target's gadgets are weak against (damage-weighted `MULT` of its maze); when the
  target is leaking or low they pile on (up to 9 a trip instead of 4). They never order a gadget that's still working.
- **Network:** pests are not entities. The server sends one packed byte array 10x/s (10 bytes per pest + 4 per shot);
  every peer draws them itself (and interpolates). Gadgets are a per-yard byte grid sent reliably on change; late joiners
  get the setup + every grid. 16 yards at peak: ~16 entities (the players), ~8 kB/s per client (ltw_load).
- **Awards:** win, Tycoon (income), Exterminator (pests), Worst neighbor (lives taken by your sends), Architect
  (longest maze); shame: Leaky (pests that got in).
- **Labs:** `ltw_path` (a full wall is refused, the bot maze is 2.5x the straight path, a gnome walks it to the door),
  `ltw_kill` (a maze with upgrades stops 20 gnomes + 6 raccoons + 3 mowers, nothing gets in), `ltw_send` (gold, income,
  payout, the next yard gets them, a locked pest is refused, a knocked-out yard is skipped), `ltw_keys` (the RTS controls
  through the HUD: hotkey, ghost, click to build, click to select, upgrade, sell twice, Shift keeps placing, RMB cancels, a
  send from mid-lawn, a controller send), `ltw_ghost` (green / red for the right reasons; the server refuses the same;
  floods dropped), `ltw_tips` (tooltips over a gadget, a pest, the minimap, a card button), `ltw_bots` (4 bots incl. the
  host, 6x sim speed: must end by elimination, last yard standing, between 8 and 21 min, half the yards knocked out and
  tier II used; `ltw_bots8` the same with 8 yards; LTW_SIM=n / LTW_LANES=n / LTW_DEBUG=1 for tuning runs),
  `ltw_tiers` (tier tabs: locked until their time and refused by the server, ` cycles the open ones and wraps, a click
  picks one, the bottom row sends that tier; grid hotkeys: 4x3 card, Q places, D sends, W is lifted off walking and
  comes back), `ltw_load` (16 yards, 600 s in, rich bots: entity count + packet size).
  `ltw_build` (round 3: a construction site blocks its tile and doesn't shoot a gnome beside it, then does; cancelling a
  construction / an upgrade gives it all back; an upgrade lands after its time; through the HUD a drag box selects six
  sprinklers past a launcher, 1 upgrades all six in one request, 2 2 sells them, a double-click selects both launchers),
  `ltw_econ` (stock: the 21st gnome refused, refills; a leak steals 2 lives for the sender; the 40 cap; catch-up gold),
  `ltw_branch` (no branch before research; research through the card request; a BUG ZAPPER zaps 3 incl. a drone, a
  BOUNCE HOUSE bounces 2, a SNOW CONE MACHINE chills).
  `--ltw-demo` (screenshots / the vote card) starts 4 minutes in with half-built mazes, some branches and pests on the way;
  `--ltw-shot=ghost|tower|pest|select|research|branch` points the cursor for a screenshot.

### The yard (mode id `lobby`): the toy yard (hang out between games)
**Names (owner, 2026-12-05):** players see two words, never "lobby". A **server** is the room you pick or start on the
first screen ("Taco Night" server, "Start a server", the server host, Leave server). **The yard** is the hangout every
match returns to (HUD title THE YARD, vote from there). Code, mode id, file paths, lab names and RPCs still say lobby.
**Pause menu:** Resume, How to play, Settings, **Back to the yard** (the host ends the match for everyone; anyone else
starts the >half vote, "X wants to go BACK TO THE YARD"; hidden in the yard). In practice a **Start match** button
sits above it (host: MATCH IN 5; others: Ready / Unready), and Back to the yard ends practice with no real match
(labs `pregame_practice_yard`, `pregame_practice_yardvote`), **Leave server** (red, to the server list), then Unstuck, Report a bug, voice mutes.
**The vote menu** (2026-11-29, games review): one **TOWER WARS** tile for both Tower Wars games, whose voters pick
FREE-FOR-ALL or TEAMS on its card (`towers:ltw` / `towers:tltw`; the type most of its voters picked plays, a tie =
teams from 4 players). Every tile is tagged with its type, its length (QUICK / MEDIUM / LONG, `lobby.LENGTH` or the
add-on's META "length" / "quick") and, when the lobby doesn't fit it, why (NEEDS 3+ / MAX 12): out-of-range games are
greyed and only the host can still pick them (testing). Plain Random never lands on a LONG game or one out of range.
Poker and Blackjack are out of the list (they're casino tables now). Voting closes 20 s after the first vote; the
pre-game follows (scripts/pregame.gd): 30 s over a fly-over of the level (5 s once everyone is ready, {jump}), a
PRACTICE vote ({vote}; the host decides with {vote} and starts with {use}; host switch PRACTICE ON / OFF in the
vote menu), the how-to-play card on Tab.

**Practice = a warm-up** (2026-12-04, owner: "it always ended suddenly, we never got a full practice"; like the CS /
Overwatch / Fall Guys warm-ups). The players end it, not a hidden rule: it runs on the real level until every person is
READY ({vote} = V / Y, a toggle: the key that voted for practice; never Space or another play button, since practice
is live play; the pause menu has READY too; bots never block),
the host starts it (pause menu Start match; Back to the yard ends practice instead, no real match), or the cap runs out (`mode.practice_time()`,
5 min; big PRACTICE 1:00 and 0:10 warnings). Then a big MATCH IN 5..1 while play goes on (an un-ready stops a READY
countdown, not the host's or the cap's), then the same level reloads with the same teams and the real match starts at
once (no second pre-game: everyone has just seen the level). The game's own end never ends practice: a best-of-3
(round_mode) starts over at round 1 with clean scores (`mode.practicing`; a game with match-long state resets it in
`practice_reset()`); any other mode whose `is_over()` fires reloads the level and practice goes on ("PRACTICE AGAIN",
same clock, ready-ups and teams). Practice pays nothing and records nothing (no results, ledger, titles; 1 vs All IT
turns are put back). On screen (under the game's own clock): PRACTICE m:ss (orange, yellow from 1:00, red from 0:10),
READY n/N (people; green once you're ready), key chips {vote} Ready / Unready · {scores} How to play · (host) {menu}
Start match (the glyphs follow the device); Tab shows the how-to-play card in practice even in modes with their own Tab
scoreboard. In practice {vote} goes to READY before anything else (the end-match vote can't start in practice: the pause
menu's button readies instead). Modes that use {vote} in play give it up in practice: Deadline (V toner -> G; pad Y swap
-> D-pad right, an extra binding that always works), Lunch Wars (pad Y ultimate -> D-pad up in practice; the ability bar
shows UP), Tower Wars with the WC3 grid (V slot -> click it). Late joiners get the
same HUD and count in READY n/N. Labs: `pregame_practice` (the mode's end restarts it; 3 of 4 ready + a bot: no
countdown; all: MATCH IN 5; an un-ready stops it; the real match starts at once and records 1 round),
`pregame_practice_rounds` (Lawn Chairs: outlives a round and a match win in place; host start), `pregame_practice_cap`
(warnings, then the cap), `pregame_replay` (kart: host start, same track and teams), `pregame_practice_net` (a real
`--join` client sees the badge, presses V, sees MATCH IN), `pregame_practice_keys` (Deadline: V readies with no toner,
pad Y un-readies with no swap, D-pad right swaps, the chip says V / Y per device). `--lab=pregame_practice_soak` (any `--mode`, not in lab.sh)
forces the game's end for 40 s of practice in that mode: the per-mode survey. Modes with several maps (Backyard Paintball, Cul-de-sac Cup; add others in `scripts/map_vote.gd`) add a MAP VOTE
row to the pre-game and a host DEFAULT MAP button on their vote card (see Backyard Paintball "Which map"). The fly-over
follows the vote (2026-12-04): once another map has led for 2 s (RANDOM never does; not in the last 4 s), the mode reloads
on it mid-pre-game with the clock, ready-ups, votes and teams kept, so the camera tours the map that's winning (lab
`pregame_map_preview`). A tie then keeps that previewed map. The lobby takes up to 16
players (`Net.MAX_PLAYERS`; games keep their own ranges). Lab: `vote_towers`.

The yard players spawn in, vote from (vote menu) and wait in. It is a sandbox with no score: toys to mess with
friends. There is no tutorial: the hoop, the lane, cornhole and the cans are how people learn tap-to-keep and
the charged throw, and each has a short hint sign naming the buttons for your device (`key_hint`, e.g. "Hold {slap} to
throw further"). 64 x 48 m, laid out round the spawn so the spawn, the mirror booth and the
signpost stay in the middle (`scripts/lobby/yard.gd` has the map and every position):

| Where | What | Code |
|---|---|---|
| SW | **Garage**: 4 go-karts plus the cart, office chair and mower in painted bays (tub + hot tub outside). Use to hop in. A vehicle upside down for 3 s, or left empty away from its bay for 25 s, drives itself home. A dirt oval with a tyre island to lap. | `toys.gd` |
| E of spawn | **Toy rack**: a workbench of toys. Anything left lying around for 15 s goes back to the rack. Gone (popped, fell off the world) = a fresh one in 3 s. | `toys.gd` |
| | *Helium balloons* (4 on a post): grab one and it ties itself to you. 1 floats you up slowly, 2 faster, 3 (the limit) fastest; you hover at a hard ceiling (8 m). Use lets one go (it floats off and comes back); with none left you come down gently. A slap, a paint ball or a rocket pops one. | |
| | *Paint markers* (2): Backyard Paintball's aim and paint. Hold Slap to fire. Cosmetic splats plus a nudge, nothing else. 25 shots; put it back on the rack to refill (OUT OF PAINT tells you). The kiddie pool washes paint off. | |
| | *Foam rocket launcher*: a slow rocket, a big comedy knock-back blast (5 m, launches people, pops balloons), 2.5 s reload. No damage. Rocket jumps work. | |
| | *Leaf blower*: hold Slap to push people and stuff in a cone (blows balloon people sideways). *Frisbees* (2): light, glide. | |
| E of spawn | **Trampoline**: everything bounces. | `toys.gd` |
| NE | **Basketball half-court**: 2 balls, a slightly big rim. A ball dropping through the rim scores (SWISH if it touches nothing, else BUCKET) with a personal streak; a shot that hits the ground first ends it. A chalkboard shows the best streak. | `courts.gd` |
| E | **Bowling**: a 6-pin lane with bumpers (no gutter balls). Roll or throw the ball: pins are counted after it reaches them, fallen pins are swept for the second ball, STRIKE / SPARE get a moment, then the pins reset. Pins knocked over by hand reset after 4 s; the ball comes back to the return. | `courts.gd` |
| NW | **Throw games**, thrown at from one line with 4 beanbags (they walk back to the line by themselves). *Cornhole*: a raised board with a hole, in the hole +3, on the board +1, first to 21 (personal tally). *Tin cans*: 5 cans on a plank; knock them all off for a little moment, then they stand back up (also after 8 s of nothing). | `throws.gd` |

- **Networking**: everything is server-side; toys are ordinary props/vehicles in the snapshots (about 45 entities
  plus players; only moving ones are sent). Each area is a child node of the lobby (`Toys`, `Courts`, `Throws`)
  with the same name on every peer, so their client RPCs (paint, boards, your own ammo/balloon count) line up.
- **Never leaks**: the whole lobby (toys, balloons on people, paint) is freed when a match loads (`yard_cleanup` lab).
- **Prompts** use placeholders only ({grab} {slap} {use} {rotate}); a held tool replaces the default carry prompt.
- Labs (`./lab.sh yard_*`): kart, balloon, rpg, paint, hoop, bowl, cornhole, cans, cleanup. `--lab=yard_show` (not in
  lab.sh, never quits) floats the host on 3 balloons for screenshots.

#### SMUCKO'S, the basement casino (docs/designs/casino.md; `scripts/lobby/casino.gd` + `scripts/lobby/casino/`)
Cellar doors with a neon marquee in the yard (9.6, -18): {use} takes you down to a room built far away at
(0, 0, -160) (its own voice room, moody lighting on your camera only, open-top diorama box); the door on the stairs
landing brings you back up. **Casino chips** are a second balance in the server wallet (signed with the backup):
a daily top-up to 1,000 (06:00 server day, only for profiles that have finished a match), a 100-chip pity stack
every 10 min, a capped nightly High Rollers payout of Smuckbucks (40/25/15, DOWN BAD 20, THE HOUSE THANKS YOU 15,
needs 2 players). Chips can't be given. The CASHIER window (north wall, between the prize cage and the
stage; `casino/cashier.gd`, owner's call 2026-11-28) buys chips with Smuckbucks (10:1, 500 a day) and cashes chips
above the free 1,000 back out (20:1, 100 a day): BUY / CASH OUT buttons on the counter pick an amount, CONFIRM does it.
**Machine buttons** (`casino/buttons.gd`, `casino/keypad.gd`, 2026-11-29: "interact with the machines themselves",
no floor mats): every table is played with chunky 3D buttons on the machine (wave A: the slots, the Big Spin,
blackjack, the cashier; wave B: roulette, craps, the Snail Derby, pachinko, the Peg Drop, Earl's drink rail, the
prize counter).
**Enter to play** (2026-11-29, the owner: "Looking at a game the only prompt should be 'Play'... and only then
should I be able to look closer at the buttons"): outside a game, aiming at a machine (its console, a slot cabinet,
the Big Spin's wheel: a PLAY zone per place) shows one chip under the crosshair, "[LMB] Play   ROULETTE", and nothing
else. {grab} enters: the server puts you at that place (a console / machine / station; a taken one gives you the
nearest free place of that table in reach, else a clunk), the table's camera takes over, and only now do that
place's buttons hover and press. The server knows who's in which machine (`btn.inside`) and refuses a press anywhere
else ("outside"); bots and labs enter through `btn.use()`.
Inside, aim at a button (within 3 m): it glows and "SPIN BUTTON / [LMB] press" shows under the crosshair; {grab}
(left click) presses it, {use} does too (2026-11-29, the owner: "I'd rather use the left mouse button"). While you aim
at a button the server masks your body's grab (`button_mask`), so a click never grabs or drops anything. Presses are
server-checked: reach, line of sight, enabled, 8 a second. A bet keypad (1-9, C, 0, 000, MIN 1/4 1/2
ALL) and an LED hold your pending bet per machine; results and errors show on the LED or over the machine, never as
screen text, and no table shows a game card or a prompt line (holding a drink, {use} still sips). Entering frames the machine (the camera at your eyes, your
own body and your floating title hidden, you still aim); a `[LMB] press  [Space] leave` chip shows while you're in. **{jump} leaves**, walking
away does too, and so does UNSTUCK or any teleport (the server tells your client: `casino.let_go`), back to "Play". A table you left
keeps its camera to itself, its spin / race / dice views included, until you enter it again; those
views only take the camera of a player who is playing there, never a bystander with a bet down.
**No floating text** (same day): no key-hint signs over the tables, no floating status boards (Big Spin, roulette,
craps, blackjack), no rules plaques or how-to lines on the felt or consoles; the rules are on the {scores} card.
Kept: LEDs, prices and pay lines on the machines, name signs and neon, blackjack's totals (flat on the felt), the
craps POINT puck, the High Rollers board.
**Results** (`casino/win_fx.gd`): `casino.settle()` batches every table's results, one per player per table, and
sends them once a tick. A win flashes coloured lamps, bursts confetti and floats "+250" at the table (the table's
`fx_pos()`: the roulette wheel, the Big Spin's face, the derby's finish line; else over the button you pressed), for
everyone, with the slot-win sound. A BIG win (5x the stake, or 500+) gets more of everything. Your own win also pops
in front of your camera when the table's spot isn't in view. Losses ("-50", a red pulse, a trombone past 100) and
pushes show only to you.
**Wallet card** (`scripts/ui/wallet_hud.gd`, top right): a coin and your SMUCKBUCKS; in the casino also a chip and your
CHIPS, and the BUZZ as four mugs once you've had a drink. The numbers count, every change pops "+N" / "-N", and a win
flashes the chip row gold. The top title reads SMUCKO'S down here, and **{scores}** (or pause > How to play) shows the
casino's card, or the card for the table you're at (`casino/help.gd`, `lobby.tab_card()`).
Every bet goes through `casino.try_bet()` (window, range, legal kind, chip step, balance, table
limit, 8/s) into the table's escrow; a match load refunds every open bet.

| Where | What | Code |
|---|---|---|
| East wall | **EARL'S bar**: the drink rail on the counter front, a button per drink with its price (or shout), the BELL buys a round, three LEDs show your buzz and tab; mugs slide down the slick counter, {use} sips; Scratchers. **Buzz** 0-100: TIPSY 20 / BUZZED 45 / WASTED 70 / LEGLESS 90 (8 s nap, cut off 60 s). Drunk movement (player.mods: sway, lag, grip, upright, turn, aim jitter), drunk voices (tipsy/drunk/wasted effects), drunk vision (client shader + tiny roll/FOV, Settings > Video > Screen effects Full/Reduced/Off), hiccups, air grabs, wasted haymakers that whiff, trips, toasts (+10 chips), Uncle Rick throws brawlers out (86'd 60 s). Buzz never leaves the lobby: WASTED players only hiccup for 20 s of the next match. | `bar.gd`, `vision.gd` |
| West wall | **Slots** x4 (cut from 8, 2026-11-29; the freed wall south of them, x -15..-11 z 0..6.6, is for new tables). A console on each: keypad bet 10-100, a big green SPIN, and the lever's ball is a button too; PLAY takes a free machine, walking away frees it; cookout picture reels, one payline, ~94.6% with a win on 31% of spins; the progressive jackpot pays bet/100 of the pot and sprays 20% across the floor as chips anyone walks over), **Pachinko** x3 (a deck under each glass: a keypad for balls a FIRE loads (1-40, 1 chip each), FIRE (hold {grab} on it to keep firing), POWER - / + on an LED, NUDGE (3 = TILT), FEVER; PLAY takes the cabinet, walking away frees it). SW corner: **The Big Spin** (25 segments 2x/4x/6x/GRANDMA 12x/SMUCK 24x, each 96%; a stand in front of it: keypad bet 10-250, a button per segment puts your bet on it (500 riding at most), the big SPIN spins once everyone with chips riding has pressed it, or 8 s after the first press: a 4-5 s spin at a random speed) (moved here from the NE corner, next to the Peg Drop, 2026-11-28). | `slots.gd`, `pachinko.gd`, `wheel.gd` |
| Middle | **Roulette**: 19 pockets; a felt betting table with four consoles on its rail (keypad bet 10-100, a 0-18 number pick, RED BLACK ODD EVEN 1-9 10-18, SPIN NOW, a clock LED); everyone's bets stand on the felt as chip stacks in their colour; nobody can touch anyone's bets. | `roulette.gd` |
| North-east floor (craps, moved 2026-11-29: it blocked the way to the Rec Room) / South (blackjack) | **Craps** with two real fuzzy dice (the casino's only always-there entities; a valid roll is thrown hard, hits the back wall and tumbles), two consoles on the rail: keypad bet 10-100, PASS / DON'T PASS, ROLL (the presser shoots until they seven out; Dale's tray throws the dice), a point / result LED. **Grandma's blackjack** (6 places, each with a console on the rail: keypad bet 10-250 and PLAY / HIT / STAND / DOUBLE lit only when legal; LED shows YOUR TURN / WIN +50; totals flat on the felt; games/blackjack/rules.gd, hole card never sent; no splits). | `craps.gd`, `blackjack.gd` |
| East / NE | **Snail Derby** on the bar top (a console by the finish: keypad bet 10-100, a button per snail with its odds on an LED; slap the bar to rig it), the **Peg Drop** (a stand: keypad bet 25-100, DROP AT 1-5 where it goes in, DROP drops a big bowling ball; it bounces down the 9 m board into 0x 1x 3x 10x 3x 1x 0x, ~94% back; the camera follows it down). | `derby.gd`, `pegdrop.gd` |
| North | **Prize counter** (5 chip-only wearables in cosmetics.gd; a BUY / WEAR / OFF button under each on the counter, your chips on its LED), **karaoke stage** (whole-room voice range, echo, tomatoes), the High Rollers board, three ambient Regulars. | `cage.gd`, `stage.gd` |
| **THE REC ROOM** (the annex behind the south wall, through a wide archway east of the stairs; "THE REC ROOM" in neon over it; same closed walls and ceiling, the casino's lighting and zone) | Five one-console machines, each with a keypad bet + LED, PLAY, CASH OUT where it has one, a status LED with BET / multiplier / result, results popping up over the machine; outcomes rolled on the server, chips through `try_bet` / `settle`. **HI-LO** (west: a big card; HIGHER / LOWER buttons beside it labelled with what you'd hold and your chance, ties push, 95% any strategy), **KENO** (west: 40 number buttons, pick up to 10 / QUICK PICK / CLEAR, 10 balls blown into the tray, pay table on the cabinet follows your picks, 93-96% per pick count), **TREEHOUSE CLIMB** (east: 8 rows of boards up a tree, EASY 4 boards 1 rotten / MEDIUM 3-1 / HARD 4-2, a BOARD button steps the kid up, rotten = into the leaves, 95%), **CROSS THE STREET** (east: a toy street under glass, STEP hops the kid one lane (10% to 35% bonk chance), the multiplier's painted on each lane, a cartoon BONK, 95%), **BALLOON POP** (south: one shared round, 4 stations; a 6 s betting window, the balloon inflates and the multiplier climbs, CASH OUT before it pops; the pop point is rolled when it starts, P(> x) = 0.95 / x, never sent early; everyone's cash-outs pop up over it; confetti). Walking away mid-round cashes out. **COSMIC COOKOUT** (north wall, east of the archway, 2026-12-04): a real pinball machine, space-barbecue theme. PLAY 10 / 25 / 50 chips for 3 balls; flippers LMB/A/Left Shift and RMB/D/Right Shift (pad LB/LT, RB/RT), hold S (pad L-stick down) to plunge, W nudges; skill shot, pop bumpers, drop targets, orbit, SKY RAMP, GRILL saucer, kickback, missions and ranks, 2-ball lock -> 3-ball multiball with ramp jackpots, extra ball, ball save, tilt, bonus x; the score pays 115k x1 / 270k x2 / 625k x3 (~92% for an average player); top-5 high scores. A deterministic 2D sim the player's client predicts (server-authoritative, rewinds on a mismatch); watchers get view packets. docs/designs/casino.md 3.18. | `wing.gd`, `wing_machine.gd`, `hilo.gd`, `keno.gd`, `climb.gd`, `cross.gd`, `balloon.gd`, `pinball.gd`, `pinball_sim.gd` |

- **Networking** (per the network review): the server decides every outcome with its own RNG and sends one event per
  play; clients animate reels, the roulette ball, pachinko balls, the Big Spin and the snails to land on it. Table
  state goes on change plus a 3 s refresh. Seats freeze your own body (no seat entities). Synced casino entities:
  the 2 dice, at most 4 bar props (mugs/scratchers) and 3 stage pies; everything carries a `zone` meta.
- **Visuals** are simple-shape placeholders, each machine's look built in one place (`Layout.MODELS` + `visual()`),
  so a bought model can replace it without touching the logic.
- **Fair play** (2026-12-03, the owner: "Nothing in the casino should be open to be messed with by others", `casino/fair.gd`,
  docs/designs/casino.md "Fair play"): a player in a game (every place but Earl's rail) can't be slapped, grabbed, pushed or
  hit by anything thrown (player.gd meta `touch_only` + collision exceptions); nobody standing in front of your machine camera
  shows on your screen; the craps dice are untouchable; nobody steps into someone else's place; shared SPIN buttons wait for
  everyone riding; no snail slapping; scratchers and jackpot spray belong to their winner; poker: free chips stay free when
  they change hands (`chips_gift`, the cashier floor is 1,000 + it). Labs `casino_fair_touch` / `_dice` / `_places` /
  `_shared` / `_poker` / `_view`.
- Labs: `casino_wallet`, `casino_door`, `drunk`, `casino_odds`, `casino_tables`, `casino_dice`, `casino_games`,
  `casino_spectacle`, `casino_load`, `casino_buttons` (hover picking, refusals, keypad, then every table played by
  its buttons), `casino_pachinko`, `casino_pegdrop`, `casino_camera`, `casino_ui`, `casino_layout`, `casino_pay`,
  `casino_hints` (no floating text over any table; no grab chip while aiming at a machine), `casino_leave` (grab masked while aiming at a button; LEAVE and UNSTUCK give the camera back for good; a bystander keeps their camera; a result reaches the client and the wallet; the Tab card and title),
  `casino_enter` (outside only "[LMB] Play"; presses refused until you enter; {jump} / walking away / UNSTUCK take you out; a taken place gives you the next one). `casino_layout` also checks 2 m walkways from the stairs to the Rec Room, the bar, the cashier and the exit.
  The Rec Room: `casino_hilo`, `casino_balloon`, `casino_keno`, `casino_climb`, `casino_cross` (RTP over 200k
  simulated rounds, a full round by buttons that pays exactly, a bust, walking off mid-round, the camera;
  `casino/wing_lab.gd`); `casino_pay` and `casino_layout` cover them too. `--wing=TID` sets up a mid-round screenshot.
  `casino_ride` (a disconnect with a bet already riding settles it into the wallet file; only an undecided bet comes
  back) and `casino_net` (roulette stacks reliable and packed; a late joiner's Big Spin wheel) in `casino/pass_lab.gd`.
  `--lab=casino_show --buzz=N --at=x,z --face=x,z --press=tid:bid,... --play=tid:bid --aim=x,y,z` (not in lab.sh) for
  screenshots. `tools/casino_smoke.sh` runs bot clients round every table over real ENet (they never vote, so the
  lobby stays up for the whole run).

## World buttons (every mode: `scripts/world_buttons.gd`, 2026-11-29)
The owner, 2026-11-29: "Pads are a terrible design across the board. Replace this everywhere." Anything you used to
trigger by standing somewhere becomes a **button on the object**: aim the crosshair at it, **left click** ({grab};
{use} works too). It's the casino's idea in a general form; the casino keeps its own buttons (`casino/buttons.gd`,
`keypad.gd`: bets, chips, the focus camera), "meant for gambling", and doesn't use this one. Pad audit and the
per-mode plan: `docs/briefs/PADS_AUDIT.md`. **First mode converted: Neighbor Siege** (SHOP / UPGRADES counters,
MAN IT on the gunner post, the BRACE plunger).
- **What you see:** chunky caps (0.22-0.35 m outdoors, default 0.26) on dark bezels, an optional word on the cap
  (BUY, MAN IT), and LEDs on the object (a dark panel with glowing text: the price, `NEED $6`, `OWNED`, a
  cooldown, a name). Aiming at one (within **3 m** of your body, not behind a wall, from the front) outlines it in
  gold and shows its NAME and a `[LMB] press` key chip under the crosshair; the bottom prompt goes away and the prop
  beside it isn't outlined as the thing you'd grab. Not your team's: dark, `RED ONLY`. Not now: dark, `not now`.
  Works with the normal orbit camera (no focus camera: the audit found no mode that needs one).
- **Pressing:** the click animates at once (prediction) and sends one reliable RPC; the server checks the button
  exists, reach (3 m), line of sight from your head, the team, the button's cooldown, the handler's
  `button_enabled`, and 8 presses a second; then **one broadcast** dips the cap for everyone with a click. A
  refused press clunks and can flash a word on the button's LED.
- **Input masking (core):** a {grab}/{use} press that *starts* while you aim at a button in reach belongs to the
  button until you let go. The server takes those bits (and their press counters) out of `game.inputs` before
  player.gd and the mode read them (`mode.wb_pre` from game.gd, before the mode's tick, and `wb_post` after it, for
  labs that write inputs during the tick), so a click never grabs, throws, fires a paintball marker or triggers the
  mode's own {use}. A button already down when you aim at one stays where it started (carrying keeps carrying),
  and the press counters are offset, not frozen, so letting go never replays a grab.
- **Hold-to-use:** `hold: true` buttons call the handler's `on_hold(pid, bid, dt)` every tick while you keep the
  button down on it (in reach, still aimed): crates, keg pumps, window boarding.
- **Network:** hover = one reliable RPC when what you aim at changes; press = one RPC up, one broadcast down;
  server LEDs (`set_led`) go out only when they change, late joiners ask for them once. LED text a client can
  work out itself (prices from synced state) costs nothing.
- **Bots and labs:** `buttons.press(pid, tid, bid)` is the one way in (clients, bots, labs), returning "" or the
  refusal (unknown / rate / player / range / sight / team / cooldown / disabled). `spot_for(key)` is where to stand,
  `near(pos)` lists buttons in reach, `aim_at(pid, key)` is what a client's hover would say (for masking and holds).
- **Labs:** `wbtn_basic` (lab mode: orbit-camera pick, behind-the-board / out-of-reach / off-ray picks find nothing,
  every refusal, cooldown, rate, the mask with plain bits and with press counters (no grab, no phantom grab, the
  same press elsewhere grabs), hold-to-use for 1 s, server LED + per-player flash), `wbtn_paintball` (LMB held on a
  button never fires; off it, it fires), `siege_buttons` and the converted Siege labs.
- **API** (any mode, `buttons` on mode.gd; add-on games the same, see docs/MINIGAMES.md):
  `buttons.add(handler, bid, parent, WorldButtons.face(pos, normal, text_up), {"label", "glyph", "color", "size",
  "round", "team", "cooldown", "hold", "led", "visual", "sphere"})`, `buttons.led(handler, lid, parent, xf,
  {"size", "text", "text_h"})`; handler hooks `on_button(pid, bid)`, `button_enabled(pid, bid)`,
  `button_refused(pid, bid, why)`, `on_hold(pid, bid, dt)` (server), `button_lit(bid)`, `button_label(bid)`,
  `button_chip(bid, lit)` (the key chip under the name, prompt form: `"{use} buy $500"`; "" = "[LMB] press"; Deadline
  uses it for what a press does and costs), `led_text(lid)` (client); `set_led(tid, lid, text, col)`, `flash(pid, tid, lid, text, secs, col)` (server).

## Controls (orbit camera behind your character)
Keyboard + mouse / controller, everywhere on foot:

| Action | Keyboard + mouse | Controller |
|---|---|---|
| Move (relative to the camera) | WASD | left stick |
| Camera | mouse | right stick |
| Zoom | wheel | D-pad up/down |
| Jump / boost / ready up | Space | A |
| Grab (hold) / paddle / gas / press a world button | left click | RT |
| Slap / throw where you aim / ram / kart item | right click | RB |
| Turn what you carry / brake + reverse / aim (paintball) | Q (driving: S) | LT |
| Interact (get in / out, tape, mirror) / host start | E | X |
| Reload (shooters) | R | X (tap; Deadline: CoD's layout, see Per game) |
| Crouch / slide (shooters) | C / Ctrl | B |
| Sprint / drift / derby power-up | Shift | LB |
| Vote / practice vote / READY (practice) / agree to end | V | Y |
| How to play (hold) | Tab | Back |
| Pause (+ per-player voice mute) | Esc | Start |
| Text chat / team chat | Enter / Y | - (typing) |
| Push to talk | T (hold) | D-pad left (hold) |
| Menus | mouse | D-pad / left stick move the focus, A presses, B backs out, LB / RB tabs |

**Every game is played on both.** The rule (2026-12-03, the owner: "every mini-game designed around the control
scheme for KB+M AND controller"): a new game reads actions (`Input.is_action_*` or the `b` bits), never raw keys,
unless it also handles the pad (Tower Wars and Lunch Wars read raw D-pad / stick clicks for their command cards);
any cursor UI needs a pad cursor or focus navigation; prompts use `{grab}`-style tokens so the chips follow the
device. Pad inputs left for a new game: none spare on foot, so reuse what the context frees (vehicles free LT, RT,
the shooters free LT). Overlaps on purpose: X = Interact + Reload (tap reloads, hold uses), LT = turn + brake (never
at once). `./lab.sh pad_coverage` checks the map (scripts/pad_lab.gd: every action has a pad binding, no two
actions of one context share a button, any pad slot matches, menu confirm / back exist, prompt tokens show pad
names); `pad_vehicles` / `pad_derby` get in, drive and get out of every vehicle with pad events only; `pad_menu`
and `pad_vote` work the pause menu, Settings and the vote menu with pad events only.

Voice is proximity (3D, ~28 m) by default in every mode, so it doubles as a game mechanic: shout across the yard and
only the people near you hear it. Team games can switch to team-only or team + nearby (Settings > Voice). The lobby is
proximity too; the results screen lets everyone hear everyone.

Voice effects (heard by everyone else; Settings > Voice can turn them off): out of the round in any round game = ghost;
Patio Panic in the pool and Hot Tub Rally overboard = muffled; Fuse Box zapped = robotic; Yard Sale's helium balloon
(a $5 item) = helium while you hold it. The Fuse Box garage and the Ready or Not shed echo. Voice as a mechanic:
in Grandma's Nap, kids talking loudly within 9 m of her chair fill a wake-up meter (full = a "*whispering*" ping; a
shout startles her awake); in Ready or Not a hider talking within 10 m of a seeker rustles.

On-screen prompts always show what you can do right now, with the device you last touched.

Per game:
- **Moving Day**: carry; you face where you aim while carrying, so you can walk sideways through doors.
- **Elevator**: balance; camera starts high (-42°, farther out on the bigger floors) to see the whole platform. Pies are aimed throws.
- **Bomb Squad**: aimed throws into the pool (look up to lob); sticky bombs pass by bumping a friend.
- **Cart Derby / lobby rides**: car controls: W/S or RT/LT gas/brake, A/D or stick steer, Space boost, right click ram; chase camera.
- **Hot Tub Rally**: driver uses car controls (S brakes on the hill); crew paddles with left click / RT, together for the bonus.
- **Duct Tape Bridge**: carry a piece, aim where it should go (the ghost snaps), E tapes it; E on taped junk rips it, right click throws.
- **Fire Wars**: no grabbing. Stock molotovs at your crate, slap throws one where the camera aims (look up = further, a ring shows the landing). Use takes / puts down a hose; hold slap to spray, look up for the upstairs windows. Prompts say which.
- **Tug of War**: hold the rope with grab, right click / RB to HEAVE on the drum's BOOM (prompt while holding); Space just jumps.
- **Neighbor Siege**: aim at MAN IT on the GUNNER post and click (LMB/RT, or E), then the stick slides the landing ring and Space fires (E gets off, or MAN IT again); E while holding a fort piece by your tower snaps it on (or drop it there); E while holding anything by your bucket loads it; click BUY on the SHOP / UPGRADES counters; click the BRACE plunger; hold LMB/RT as junk lands to catch it. You can't cross into their yard.
- **Backyard Paintball**: left click / RT fires, right click or Q / LT aims down sights, R / X reloads, C / Ctrl / B crouches (sprint + crouch slides, jump mid-slide dives), Shift / LB sprints, Tab / Back scoreboard; hold left click on your base's PAINT BUCKET for paint; out players grab + throw water balloons.
- **Line Tower Wars / Team Line Tower Wars** (RTS, section 12): the mouse points, LMB places / selects, LMB drag box-selects your towers, double-click / Ctrl+click selects every one like it, Shift+LMB keeps placing, RMB / Esc cancels, 1-= (or the QWER grid) the card, wheel zoom, edges pan, F1 back. Controller: the right stick moves a cursor (at a screen edge it pans), RT clicks, RB cancels / back, D-pad left/right walks the card, X presses it, LB send tier, D-pad up/down zoom, R-stick click back to your kid, L-stick click folds the YARDS board (B on the keyboard), Back holds Help (Tab).
- **Lunch Wars**: hold RMB/RB attacks; Q / E / R abilities (hold to aim, release to cast), F ultimate, Ctrl + key learns; 1-6 items, G / middle click ping, B recall / wake up, P shop, Alt frees the mouse; aim + LMB presses the lockers, chests and the shop button; hold LMB to carry the lunch or a fallen wall. Controller: LT / X / B abilities, Y ultimate (in an end-match vote the first Y agrees), LB + the button learns (LB + R-stick click pings), D-pad right picks an item and R-stick click uses it, L-stick click recall / shop (in the shop D-pad down reaches your items: R-stick click sells).
- **DEADLINE** (add-on, games/deadline): CoD's layout on both devices (`local_input_bits`, `button_actions` in games/deadline/game.gd). Keyboard + mouse: LMB fires (up close it melees; aimed at a world button it presses it and doesn't fire until let go), RMB aims down sights, V or G throws a TONER grenade, C or F grabs (junk, drag a friend, a balcony pie), R reloads, Q swaps guns, E presses / hold E revives, Shift sprints. Controller: RT fires, LT aims down sights, RB melee / shove, LB throws toner, B grabs, X reloads (aimed at a button: presses it; by a downed friend: hold to revive; such a press never reloads), Y swaps guns (Y agrees to an end-match vote while one runs, then it doesn't swap), L-stick click sprints. G, F and the stick click are Deadline-only actions (not in Settings). Lab: `deadline_pad` (real pad, mouse and key events: fire, aim, melee, throw, grab, reload, swap, buy a wall gun with X and with LMB, revive, the card's words).

## Shared systems these need
- **Carry by weight class** (`player.gd` `_carry` / `carry_class`, grab review change 7, 2026-12-03): plain props
  (not people, ropes or mode tools) are held by a critically damped spring whose stiffness and your walking speed
  depend on the load each carrier takes (mass / carriers): **light** under 8 kg (wn 24 rad/s, x1.0 speed and sprint works: glued
  to the hands), **medium** 8-25 kg (16, x0.85; the old speed was x0.7 for everything), **heavy** 25 kg up to what the carriers can lift
  (10, x0.6: it swings). The weight is held up apart from the spring (it used to share one force cap, so a 35 kg
  box sagged onto the floor and shoved its carrier). **Too heavy** for its carriers (more than their combined
  strength, 420 N each in a real game): dragged along the floor at x0.4 (most of its weight taken off, sideways
  pull only; it can't be lifted onto anything), and lost only when it trails 2.4 m behind you. People, ropes and
  tools keep the old spring and x0.7. With several carriers each pulls with 1/n of the spring (one critically
  damped spring in total; n full springs went unstable with many grabbers). Speeds owner-approved 2026-12-03
  (Lunch Wars steals and Cookout Line carries got faster). Lab: `carry_class` (2 / 15 / 35 / 60 kg at real
  strength, sprint with 2 and 15 kg).
- **Camera vs scenery** (`Build.cam_block` / `Build.cam_clear`, `camera_rig.gd`, 2026-12-03): the orbit camera's
  spring arm only hits colliders (layer 1), so after a shove it could end up inside a background tree or house
  (Big Rick: one green leaf over the whole screen). `Build.surround` registers every house and tree it places
  as a camera blocker (its model box; trees at 80 % width), and the rig shortens the arm to stop 0.4 m before
  the first one. Not physics bodies (nothing else is affected, the dedicated server has none). Scenery placed
  some other way can call `Build.cam_block(Build.model(...))`. Lab: `cam_block`.
- **Teams:** `mode.team_of()` and hats. **Team identity** (every team game, `scripts/teams.gd` +
  `scripts/ui/team_banner.gd`): every body with a team (spawn data `team`) is tinted in the team colour (a 38%
  see-through overlay, so the chosen look and clothes still show) with a team-colour outline; at the start a 3 s
  **YOU ARE RED** banner (a team-colour HUD panel, after the how-to-play card) and the camera swings toward
  your own goal or base: `mode.home_dir(team, from) -> Vector3` (client side; default `Vector3.ZERO` = no turn).
  Built in: Moving Day (your house), Duct Tape Bridge (your BBQ), Neighbor Siege (your tower), Fire Wars
  (your house), Driveway Hockey (your garage), Bucket Brigade (your pool). `mode.team_name(t)` names the
  banner. Labs: `team_id_siege`, `team_id_moving`, `team_id_fire`, `team_id_bridge`, `team_id_tug` (no
  turn), `team_id_driveway_hockey`.
- **Payouts** (`scripts/wallet.gd`, `mode.gd` "match pay"; owner, 2026-11-29). Per finished match, per
  player: PLAYED 10 + win 30 + fame **20** + shame **10** (was 15 / 20: chaos still pays, but below fame) +
  **length pay** + the **MVP bonus**; an award row of kind `"pay:N"` pays exactly N and is not a title (no
  party points, no ledger entry).
  - **Length pay** = 5 x (full minutes you were in play - 2), from 0 to 20 of those minutes (so 0-100).
    Counted per player from the play state only (not the how-to-play card or results).
  - **MVP**: every match with 2+ humans names one MVP (one per team when humans are on both teams):
    the best human by `mode.mvp_score(pid)`, which must be above 0. Default score: party points from this
    match's awards (win 3, fame 1, shame 0) plus up to 0.5 from `mode.mvp_tiebreak()` (`scores`, else
    `credit_by`; round games: points over the whole match). The bonus is 10 + half the MVP's length pay
    (10-60). It shows on the results screen (`MVP: Ann (+12 Smuckbucks)`, `RED MVP` / `BLUE MVP`).
  - **Bots never take a title or the MVP** (`mode.is_bot_id`: `--bot` clients and mode-made bodies not in
    the roster). `top_of` picks the best human; ties go to whoever reached the value first (count a stat
    with `mode.bump(d, pid, n)` to keep that order; `d[pid] += 1` keeps first-scored order).
  - A mode that pays its own way (Floor Is Lava's coming time pay) sets `pays_length` / `pays_mvp` = false.
  - Lab: `payout`. Screenshot: `--mode=lobby --lab=payout_show`.

  | Typical match (play time) | Length pay | MVP bonus | Nobody special, before / after | Winner + 1 fame, before / after | Same + MVP (after) | 1 shame, no win, before / after |
  |---|---|---|---|---|---|---|
  | Quick FFA best of 3 (Patio Panic, Sumo...; ~3 min) | 5 | 12 | 10 / 15 | 55 / 65 | 77 | 30 / 25 |
  | Fire Wars (~2 min) | 0 | 10 | 10 / 10 | 55 / 60 | 70 | 30 / 20 |
  | Team games (Hockey, Bucket Brigade, Siege, Moving Day, Bridge; ~4-5 min) | 10-15 | 15-17 | 10 / 20-25 | 55 / 70-75 | 85-92 | 30 / 30-35 |
  | DEADLINE (a full shift, ~13 min) | 55 | 37 | 10 / 65 | 55 / 115 | 152 | 30 / 75 |
  | Lunch Wars / Line Tower Wars / Team LTW (~20 min) | 90 | 55 | 10 / 100 | 55 / 150 | 205 | 30 / 110 |
- **Multi-seat vehicles:** passengers, paddling, shoving crewmates out.
- **Tools:** held props with their own Slap action (hose).
- **Projectiles:** `splat` props (pies).
- **Frozen anchors:** posts, stumps, fires.
- **Tape:** flex, snapping, ripping.
- **Slaps (`player.gd`):** a slap knocks you down for 0.8 s; once a slap knock-down ends you can't be knocked
  by another slap for `KNOCK_IMMUNE` = 1.0 s (you're still shoved), and a slap while you're already down from
  one doesn't extend it. No stun-locks.
- **The round machine (`round_mode.gd`, every best-of-3 add-on game; API in docs/MINIGAMES.md):**
  - *Countdown:* `countdown_freeze` (default on): frozen, no slaps, until GO (hide-and-seek games freeze only the seekers).
  - *Ties:* a Free-for-all match tied on round wins after the last round plays one sudden-death round (60% of
    the round clock) between only the tied players; the rest are benched and heckle. Teams: a 1-1 or 0-0
    series plays one sudden-death round instead of a draw. Still tied: FFA shares, Teams draws.
  - *Timeouts (FFA):* no shared rounds. 2+ survivors at the buzzer go to the game's own sudden-death phase
    (`overtime_begin`) or, without one, to the survivor closest to the centre (`overtime_pick`).
  - *1 vs All:* points, not rounds (crowd win 1 each; IT win 2 for the IT, 1 for each helper who tagged);
    two ITs from 8 players; who has been IT is remembered for the whole session (by name, every 1-vs-All game).
  - *Leavers:* purged from round points, round wins and winners lists; the game's `recompute_target()` resizes
    targets. Winners are always connected players.
  - *Mid-round joiners* are benched (eliminated, slaps don't knock players) until the next round and never
    counted in targets, chairs or alive counts; a countdown joiner plays.
  - Labs: `round_tie`, `round_share`, `round_teams`, `round_leave`, `round_points`, `round_freeze`,
    `round_join`, `knock_immune` (scripts/modes/round_lab.gd); the smoke test fails a FFA match with 0 or 3+ winners.
