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
| Elevator of Doom | survive | **Kept, reworked as BALANCE**: the floor tilts toward where everyone stands |
| Hot Potato Bomb Squad | throw | **Reworked as Bomb Squad**: co-op, dunk the bombs in the pool before the party blows up |
| Shopping Cart Demolition Derby | ram | **Kept as the one free-for-all brawl** (palate cleanser between co-op rounds) |
| Lawnmower Sumo | ram | Merged into Cart Derby: mowers show up as the heavy option |
| Office Chair Grand Prix | race | Merged into Hot Tub Rally |
| Bathtub Rally | race | **Reworked as Hot Tub Rally**: one hot tub, four seats, crew co-op downhill run |
| Tow Truck Tug of War | pull | **Kept as Tug of War** (teams); tow trucks arrive in the final round |
| Duct Tape Bridge | build (teams) | **Reworked**: RED vs BLUE, ghost-snap placement, shared junk pile, rising water |
| Trebuchet Neighbors | launch | **Became Neighbor Siege** (a seesaw catapult that needs synced stomps) |
| Cardboard Castle Siege | build + launch | Merged: the fort-building phase of Neighbor Siege |
| Garage Rockets | build vehicle | Parked: could become a Siege ammo type |
| Furniture Mechs | build vehicle | Cut: the controls would be too complex for a party game |
| Inflatable Fight Club | brawl | Cut: same verb as Derby. A bouncy floor could become an Elevator event |
| Ragdoll Firefighters | spray | **Became Fire Wars** (teams): molotovs at their house, hoses for yours, cats to catch |

## The lineup

### 1. Moving Day (carry, co-op), built
- **Goal:** everything into the truck, paid for what survives.
- **Needs two:** the piano, fridge and couch are too heavy for one person, and the cake has to be kept level.
- **Messing with friends:** sleeping Grandma wakes up if you jostle her and slaps everyone. Throwing the TV.
- **Awards:** Employee of the Month, FIRED.

### 2. Elevator of Doom (balance, co-op)
- **Goal:** ride the open platform down 10 floors (about 72 s). Everyone still on it when it lands gets paid.
- **Pace:** floors get shorter (8.6 s down to 5.4 s) and the shaft scrolls faster every floor. The last floor is a 3 s free fall (low gravity, the platform swinging) that ends in a SLAM.
- **Needs two:** the platform tilts hard toward the group's centre of weight (12° per player-metre, up to 26°) and riders slide downhill, so the crew has to spread out and counter-balance. Run to one side and everyone slides after you.
- **Shrinking floor:** the floor is 16 tiles. From floor 8 a tile cracks every floor (often one somebody is standing on): it turns brown, wobbles and sags for 1.8 s, then drops. 8 tiles are left at the bottom.
- **Events:** one per floor, two at once from floor 5: bees, piano, tilt, earthquake, mariachi band, greased floor (the lean halves while it lasts), no railings, bowling balls, OVERWEIGHT (tilt doubled), FRIDGE DELIVERY (120 kg lands on one edge: push it off or balance it) and WIND (gusts push everyone one way). At floor 5 one railing drops for good.
- **Out players:** the balcony has pies to throw at the survivors (aimed throws).
- **Awards:** survivors (win), Counterweight (most time on the light side balancing the crowd), heckler with the most pie hits, and First off the elevator (shame).
- **Lab:** `elev_tilt` (lean from one rider at the edge, a crowd with no rails), `elev_tiles` (a crack drops the rider standing on it), `elev_run` (a full round with simple balancing bots).

### 3. Bomb Squad (throw/dunk, co-op)
- **Goal:** bombs keep dropping into a backyard birthday party. A **PARTY meter** (top-left, 100%) is the whole game: survive 2 minutes with it above 0. Blasts on the deck drain it (base 5), more for every guest launched (+3) and a lot near the house (up to +12). Dunks top it up (+2, +3 more for a **SWISH**: a lob from 6 m or farther). Meter at 0 = PARTY OVER, the round ends early. Solo drains are 20% gentler.
- **Escalation:** normal bombs only for the first 20 s, then **STICKY** (sticks to your head when you touch it; bump or slap a friend to pass it, or cannonball into the pool with it), at 40 s **SPLITTER** (bursts into 3 short-fuse minis), at 55 s **BALLOON** (floats toward the house above standing reach: jump and grab it to pop it into a normal bomb), the **MEGA BOMB** at 1:15 (70 kg, two carriers), and a bomb shower in the last 25 s. Each new kind is announced the first time it shows up.
- **Saboteur guests** (from 14 s, more often and two at a time after 50 s; each one telegraphs with a label over their head, a puff and an announcement, and they pick on whoever is holding a bomb): **Birthday Kid** grabs a loose bomb and runs off with it over their head (get within reach to tag them and it drops). **Uncle Rick** spins on the spot, then dance-charges you and knocks you over. **The Clown** lobs two pies at you (a hit knocks you down). **Aunt Deb** walks up and hugs you in place for 2.5 s (still holding a bomb? throw it to a friend). Neighbor Gary just mills about in the way.
- **Needs two:** hot hands (a bomb burns after 2 s) means pass chains for long trips, sticky bombs only leave you by being passed, hugs need a friend to throw to, and the MEGA bomb needs two carriers.
- **Skill:** throws follow the camera (look up to lob farther; from the edge of the deck the pool needs a real arc).
- **Awards:** Pool MVP (dunks), Longest lob, Launched the most guests (shame), the Clown's favourite target (shame). Win = "Party saved" for everyone.
- **Lab:** `bombs` (sticky grab/pass/cannonball, aimed SWISH lob, splitter, balloon pop, house+guest drain), `bombs_guests` (each saboteur lands on the host), `bombs_solo` / `bombs_crowd` (full round with 1 or 4 random players: idle teams lose around 1:10-1:40). `bombs_show` sets up a busy moment for `--screenshot`.

### 4. Cart Derby (ram, free-for-all), built
- **Goal:** last cart rolling (3 lives). If time runs out, the most lives left wins.
- **The roof:** a parking-garage roof with two raised **mezzanines** (ramps at both ends), a center **lift** that
  flashes, rises to mezzanine height (boost-jump across to it), holds, then drops fast, and a **security car** that
  patrols the lane round the lift and never brakes. Concrete pillars to bounce off, heavy **parked cars** on the edge
  that you can shove (onto people).
- **It gets tighter:** the outer ring of slabs starts crumbling at 0:22 (a slab shakes and flashes yellow, then
  drops, taking whatever's on it), the next ring from 1:16. The inner deck and mezzanines never go.
- **Power-ups:** drive through a ? crate to hold one, fire it with Sprint (free while driving):
  **oil slick** (dropped behind, spins out whoever drives through), **rocket** (huge boost, 2.5x mass for 1.6 s),
  **shockwave** (blasts carts within 6 m away), **pie cannon** (three pies forward that shove carts). What you hold
  floats over your head and shows in the HUD.
- **Mower Sumo:** mowers are the heavy spares; empty carts keep appearing for anyone thrown out.
- **Out players:** the WRECKED balcony has pies. Hitting a cart shoves it sideways.
- **Awards:** last cart rolling, Wrecking ball (most knocked off, credited by last hit), Pie cannoneer, Best heckler;
  shame for driving off all by yourself.
- **Lab:** `derby` (8 AI drivers, full round), `derby_abilities` (each power-up measured), `derby_crumble`.
  `--derby-bots=N` adds AI drivers to a normal round (screenshots / solo testing).

### 5. Hot Tub Rally (crew ride, co-op)
- **Goal:** a hot tub on wheels with 4 seats rolls down a winding suburban hill. Best time in 150 s, run as many heats as you like. The driver rotates every heat.
- **Needs two:** the driver drives. Passengers press Grab (left click / RT) to **PADDLE**, and a crew paddling in sync goes much faster. The finish time drops by 1.5 s for every crew member still aboard.
- **Messing with friends:** passengers can shove each other out with Slap, and big crashes fling the crew. Anyone thrown out runs downhill after the tub and climbs back in with Use.
- **Awards:** best heat, and who shoved the most crewmates overboard.

### 6. Duct Tape Bridge (build, teams)
- **Goal:** RED vs BLUE race across a storm drain. Each team has its own lane (3 stakes on each bank and a concrete pier in the middle) and its own grill + cooler. First team with **everyone across and the grill and cooler in its BBQ zone** wins. At time-out: most people across + items delivered wins (tie = draw). 240 s.
- **Building is easy:** one shared junk pile in the middle (8 planks, 3 barn doors, 2 ladders; the neighbor throws 2 more planks on it every 35 s). Carry a piece to your lane and a **ghost** shows where it'll go: it snaps from the support nearest the spot in front of you (stake, pier, or the end of a piece already taped) to a second support roughly where you aim, straight across preferred. **Green** = both ends supported, solid. **Yellow** = one end only: it snaps if someone stands on it. **Use** (E / X) puts it exactly there and tapes it at every contact.
- **Needs two:** with 2+ per team the grill is 55 kg (two carriers, so build the deck two pieces wide); a 1-person team gets a 30 kg grill.
- **Rising water:** the drain fills over the round, then a flash flood in the last 20%. Loose junk in the water is swept away for good; taped junk under water goes soggy and lets go. Fall in and you respawn on your own bank; the grill/cooler gets fished out to your yard.
- **Messing with friends:** grab the other team's taped piece + **Use** = rip the tape, then **Slap** (right click / RB) throws it in the drain. Fight over the pile.
- **Awards:** master builder (most pieces taped), saboteur (ripped most of theirs), shame for own goals (ripping your own team's) and the swimmer (most falls).

### 7. Fire Wars (spray, teams)
- **Goal:** Red and Blue houses face each other across a street, $20,000 each. Most house value left after 2.5 min wins; a house that burns down loses on the spot.
- **Attack:** grab a molotov from your team's crate (it refills; bigger teams refill faster, the team that's behind a bit faster still), aim with the camera, throw. A window hit lights that room, a wall hit lights the nearest room, a miss leaves a burning puddle that knocks people over.
- **Defend:** fires grow and spread room to room (upstairs catches more often) and burn money the whole time. Two hoses per yard, tethered to hydrants: hold the nozzle, hold slap to spray where you look. One holder wobbles a little, two hold it steady and put fires out faster.
- **Messing with people:** water knocks enemies flat (and they drop what they carry). Teammates only fall if you really keep at it. Throwing at your own house counts as an OWN GOAL.
- **Cats:** cats appear in burning windows (either house) and jump. Catch them and bring them to the cat lady at the end of the street: +$1,500 for your team.
- **Solo:** with nobody on a team, their neighbour lobs molotovs for them.
- **Awards:** win for the team, Arsonist (most of their house burned), Fire chief (fires out), Water cannon (enemies hosed flat), Human torch maker, Cat rescuer; shame for OWN GOAL and hosing teammates.
- **Labs:** `hose`, `hose_up` (fires out from the lawn / upstairs), `molotov` (a throw lights the target window, a dummy hoses it out), `fire_1v1`, `fire_3v3` (bots play a full round). `--lab=fire_demo` keeps both houses burning for screenshots.

### 8. Tug of War (pull, teams)
- **Goal:** Red vs Blue across a mud pit, best of 3 (3 minutes; if time runs out, the flag's side breaks a tie).
- **Pulling:** hold the rope (grab) and walk away from the middle: your legs make the tension (a mode-side leash, so
  you don't slide hand over hand). Even teams just pulling stay dead even. A smaller team pulls harder per head, so 2 can hold 3.
- **Needs two:** a drum keeps a 0.8 s beat (mallet by the fence + a beat bar under the timer; notes slide into the
  BOOM). Slap/throw (RMB / RB) while holding the rope = **HEAVE**, once per beat. On the beat (-0.12/+0.2 s) is
  real, off it is a feeble tug, mashing gets nothing. A team's heave power each beat grows with the **square** of
  the share of the team that hit it (x1.3 for the full crew), so one person alone barely moves a 3-player rope and
  a full crew lurches the whole rope ~0.8 m. Full crew vs full crew is a stalemate. Space just jumps.
- **Mud:** the middle 6 m is slippery: dragged in there you have no footing and your heaves count half.
- **Messing with friends:** water balloons (3 by each stump, restocked): let go of the rope, throw one, and anyone
  within the splash drops the rope. Slap still works. Tape: Use while holding the rope next to your stump (or truck)
  tapes it there; next to theirs rips their tape. On-beat heaves from the other team tear a tape loose
  (3 per enemy player).
- **Final round:** each team gets a **tow truck**; tape the rope to it.
- **Awards:** drum major (on-beat heaves), heave captain (full-crew heaves), water bomber, tape ripper, rules lawyer (shame).
- **Tests:** `./lab.sh tug` (3v3 synced crew beats mashers), `tug_1v1`, `tug_2v3` (handicap holds, then sync wins),
  `tug_even` (two full crews: stalemate), `tug_balloon`, `tug_tape`.

### 9. Neighbor Siege (launch, teams)
- **Goal:** Red and Blue yards with a tall fence between them. **Three gnomes** per yard on birdbaths in a front, middle and back row. Knock all three of theirs, or more than they knock by the bell (4 min). Downed gnomes stay down.
- **Reworked after the 2026-11-28 playtest.** The old catapult needed three stations (crank to aim, a pad where the number of synced stompers set the range, carrying junk to the bucket), the two 3-level "junk machines" paid off later and at random so nobody could tell what they did, and free taping of forts was fiddly. Now:
- **Build phase (20 s): snap-on huts.** Each gnome has 6 hut slots between four corner posts: front roof, front wall, back roof, two sides, back wall (filled in that order; see-through outlines show the free ones to your team). Carry any fort piece (box, door, plank, sandbag, bin, mattress) near one of your gnomes and press Use, or just drop it there: it snaps into the next free slot, frozen in place. Each gnome starts with a door, two boxes and a plank beside it; a mattress, a bin and a sandbag lie mid-yard. Shots aimed at a gnome cross roof height ~0.7 m in front of it, so the front roof is the slot that matters most.
- **Hits:** a snapped piece takes 2 hits (the bouncy mattress 3) before it's knocked loose; grabbing a snapped piece pulls it off (yours to move, theirs to sabotage). Loose pieces can be snapped back on at any time, so rebuilding is a job. When a gnome falls its hut collapses.
- **The gunner (one per catapult):** Use at the GUNNER post beside the catapult. Your camera jumps high behind the catapult with their whole yard in view; the stick slides the landing ring anywhere in their yard (camera-relative, 10 m/s) and the turntable follows (90°/s, so the bucket isn't swatted). **Jump fires**, Use gets off. Every peer draws the trajectory arc and the ring ("RED READY" / "reloading" / "bucket empty"). It's exact: launched things fly without drag and each one gets its own velocity aimed at the ring. A direct pass on a gnome knocks it off, however light the junk. Reload 4 s.
- **Ammo:** the bucket reloads itself from your junk pile (anything of yours within 6 m) once the arm is back. The pile tops up every 6 s (up to 10), and junk that lands in your yard becomes yours: send it back. Teammates can load anything by hand (Use while holding it near the bucket), including another teammate: **AIR MAIL**.
- **Allowance + shop:** each team earns $0.75/s, +$1 per thing landed in their yard ($2 for a person), +$3 per catch, +$2 per lid block, +$5 per gnome knocked (and +$5 pity for losing one). Four shop pads in your yard (Use to buy) sell **one shot each, dropped straight into your bucket**: WATERMELON $10 (splat: knocks people over), BOWLING BALL $20 (knocks loose hut pieces within 1 m of what it hits), WIND-UP ROBOT $25 (marches on the nearest gnome and shoves it; short enough to walk under hut walls), THE TOILET $50 (flattens every hut piece within 4 m and everyone near it).
- **Defense:** hold Grab as enemy junk arrives to **catch** it (then throw it back, or load it). Holding a **trash-can lid** bats incoming junk away and makes you immune to splashes. Rebuild the hut.
- **Messing with friends:** players can't climb the fence, so the only way over is AIR MAIL. Once over, slap their gunner off the post, grab their hut pieces off, or stop their robots.
- **Awards:** gnome slayer, hand-delivered, wrecking ball (hut pieces knocked loose), safe hands, lid lord, artillery officer (shots), frequent flyer, architect (pieces snapped on), big spender, saboteur (their pieces ripped off by hand), OWN GOAL.
- **Labs:** `siege` / `siege_solo` / `siege_aim` (a new player walks to the post, takes it, steers the ring onto the middle / front / back gnome and fires: `time_to_fire` ~1.5 s, gnome down), `siege_ride` (AIR MAIL onto the front gnome), `siege_load` (Use with a melon by the bucket loads it), `siege_fort` (3 pieces snapped with Use + 1 dropped; takes several shots), `siege_hut` (a full hut soaks recliner shots), `siege_toilet` (bought at the shop, flattens a full hut), `siege_robot`, `siege_1v1` / `siege_3v3` (scripted teams build, shoot, rebuild and shop; with perfect-aim bots and no catching a match lasts ~1-2 min). `--lab=siege_view` / `siege_gunview` set up screenshots.

### 10. Cul-de-sac Cup (kart race, free-for-all), built
- **Goal:** 3 laps round the neighbourhood in a go-kart (~600 m a lap, ~45-50 s). First across the line wins.
- **Track:** Elm St north past Dad's minivan backing out of his driveway, 240 degrees round the Maple Court
  cul-de-sac island, east down Hedge Row and over the Hendersons' hedge (ramp jump, the whole road), south on Oak
  Ave over the creek bridge, west on Birch Ln, back over the creek to the line. **Backyard shortcut** off Oak Ave:
  past the trampoline (BOING), over a 3 m footbridge with no railings, onto Birch Ln. Saves ~20 m if you don't
  swim. Grass is slow (55%); the shortcut path isn't.
- **Controls:** W/S or RT/LT gas/brake, A/D or stick steer. **Drift:** hold Shift/LB or Space/A while turning
  (it hops); while drifting the kart always curves into the drift and the stick tightens or widens it. Let go for a
  boost: 0.8 s of drift = small, 1.7 s = big. **Items:** RMB/RB (or E/X). You can't get out of a kart.
- **Items** (from spinning YARD SALE boxes, 4 rows): flying pie (thrown ahead, homes a little), lawn sprinkler
  (trap dropped behind), garden gnome (heavy roadblock dropped behind), coupon (boost), leaf blower (cone blast
  ahead), blower jetpack (3 s rocket, ignores grass, bowls karts over). Hits spin you out for about a second.
- **Rubber band:** items by position (leaders get traps, the back gets blowers and jetpacks); the back of the pack
  is up to 6% quicker. CPU neighbours (filling the grid to 4) ease off when ahead of every human, push when behind.
- **Rules:** checkpoints in order (shortcut-proof), creek or stuck = back to the last waypoint. Once someone
  finishes the rest get 30 s; the round ends when every human is done.
- **Awards:** win (best human), podium, fastest lap, Drift royalty, Menace to the neighbourhood (karts spun out);
  shame: Gnome magnet (spun out most), Took the scenic route (most checkpoint returns).
- **Lab:** `./lab.sh kart` (8 CPU-driven karts, host included, full race), `kart_solo` (1 human + 3 CPUs),
  `kart_drift` (drift charge and boost speed).

### 10. Backyard Paintball (shoot, teams)
- **Goal:** Red vs Blue in a fenced backyard, best of 3 rounds (first to 2; a round ends when a team is wiped out, or at 90 s: more players standing wins, then less paint on them).
- **Shooting:** everyone carries a marker (mode-side, no prop to hold). Hold Slap to fire paintballs (5/s, 30 per hopper) where the camera aims. They're real arcing blobs. The default camera pitch fires level; look up to lob over cover. A soft aim assist (9°) snaps onto a visible enemy and solves the arc, so it plays well on a pad. A reticle shows where the shot lands, or a [ ] on the locked target. Sprint works as everywhere (Shift / LB); Use = **dive** (ragdoll dodge).
- **Hits:** each hit shoves and staggers you and leaves paint on you. 3 hits = OUT: you get launched, then go up on a **heckler deck**. Hecklers lob **water balloons** that wash a hit off teammates and knock enemies flat. Refill paint on your base tarp; the kiddie pool washes a hit off (slowly, in the open). Trampolines bounce you over the hedges.
- **Problems (the point):** each round gets a different one at 8 s, and a second one joins at 45 s. Sprinklers (rotating jets knock you over and wash paint), Biscuit the dog (steals a marker; grab him or paint him to make him drop it, then grab the marker), the leaf blower (warning, then a gust; hide behind cover; paint drifts), the robo-mower (drives lanes, eats hedges, launches people), a thunderstorm (slippery grass, lightning rings), supply drops (touch a crate: RAPID FIRE, MEGA BALLS, or BIG HEAD: the other team's heads swell up for 15 s and are much easier to hit).
- **Awards:** sharpshooter, eliminator, heckler of the year, action hero (dives), untouchable; shame: human canvas, friendly fire, lost a marker to a dog.
- **Test:** `./lab.sh paintball_1v1 paintball_3v3 paintball paintball_bighead` (6v6 bots; bighead = host grabs a BIG HEAD crate). `--pb-problems=mower,storm` forces the problem rotation.

## Controls (orbit camera behind your character)
Keyboard + mouse / controller, everywhere on foot:

| Action | Keyboard + mouse | Controller |
|---|---|---|
| Move (relative to the camera) | WASD | left stick |
| Camera | mouse | right stick |
| Zoom | wheel | D-pad up/down |
| Jump | Space | A |
| Grab (hold) / paddle | left click | RT |
| Slap / throw where you aim / ram | right click | RB |
| Interact (get in, tape, mirror) | E | X |
| Sprint | Shift | LB |
| How to play (hold) | Tab | Back |
| Pause | Esc | Start |

On-screen prompts always show what you can do right now, with the device you last touched.

Per game:
- **Moving Day**: carry; you face where you aim while carrying, so you can walk sideways through doors.
- **Elevator**: balance; camera starts high (-40°) to see the whole platform. Pies are aimed throws.
- **Bomb Squad**: aimed throws into the pool (look up to lob); sticky bombs pass by bumping a friend.
- **Cart Derby / lobby rides**: car controls: W/S or RT/LT gas/brake, A/D or stick steer, Space boost, right click ram; chase camera.
- **Hot Tub Rally**: driver uses car controls (S brakes on the hill); crew paddles with left click / RT, together for the bonus.
- **Duct Tape Bridge**: carry a piece, aim where it should go (the ghost snaps), E tapes it; E on taped junk rips it, right click throws.
- **Fire Wars**: molotovs are aimed throws (look up = further); the hose sprays where the camera aims, up for the upstairs windows. Prompts say which.
- **Tug of War**: hold the rope with grab, right click / RB to HEAVE on the drum's BOOM (prompt while holding); Space just jumps.
- **Neighbor Siege**: E at the GUNNER post, then the stick slides the landing ring and Space fires (E gets off); E while holding a fort piece by your gnome snaps it on (or drop it there); E while holding anything by your bucket loads it; E on a shop pad buys; hold LMB/RT as junk lands to catch it; ride the bucket to invade.
- **Backyard Paintball**: hold right click / RB to fire (aim assist), Shift / LB to sprint, E / X to dive; out players grab + throw water balloons.

## Shared systems these need
- **Teams:** `mode.team_of()` and hats.
- **Multi-seat vehicles:** passengers, paddling, shoving crewmates out.
- **Tools:** held props with their own Slap action (hose).
- **Projectiles:** `splat` props (pies).
- **Frozen anchors:** posts, stumps, fires.
- **Tape:** flex, snapping, ripping.
