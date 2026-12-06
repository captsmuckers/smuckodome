# Adult re-theme: every mode off the suburban yard (design only)

Status: **design only, 2026-12-05.** No code changed. For the owner to pick from.

## Why

Owner, 2026-12-05:
- "I want to move away from this suburban/yard/child theme."
- "I want [Deadline] to be more adult and with actual weapons, not office supplies."
- "Might as well do this for all game modes, I don't want the games to be limited by some artificial design like this."

And earlier (art direction, 2026-12-04): "I'd like it if we moved off the cheap blocky look and the kids/toys design.
This is a game for me and my friend to play on a weekend while drinking, not for children."

This doc covers **theme, setting, names, weapons, text, sounds and dressing**. Models, lighting and the art style are
the separate art overhaul (docs/designs/art_direction.md), tabled until game work is done and maybe moved to Unity. So
every change here is written to work with the art we have now (primitives, Kenney and Quaternius CC0, code-built boxes)
and to be swapped for better models later without touching the rules.

**Ground rules for every re-theme:**
- Keep the fun core and the controls. A re-theme changes what things *are*, not what they *do*, unless the old theme
  was the whole joke.
- Adult = mature themes, real weapons where there's combat, dark humour, drinking jokes. **No sexual content, no
  real-world brands or trademarked names** (generic weapon names only: "pump shotgun", "revolver", not a maker or model).
- No kids as characters, no toys as the main weapon. Toys can survive only as a deliberate gag.
- The owner's other rules still apply: no floor pads, diegetic info, buttons on machines.

**Effort scale** (agent time, one mode): **S** = names, card text, awards, announcer lines, sounds, recolours of props we
have (under a day). **M** = S plus new props / map dressing from primitives or CC0 (1-3 days). **L** = new kits, many
models, maps rebuilt or voice lines regenerated (3+ days).

---

## 0. The short version

| Mode now | Recommended re-theme | New name (suggested) | Effort | Kid-factor today |
|---|---|---|---|---|
| Grandma's Nap | Steal bottles from the bar while Earl sleeps | AFTER HOURS | M | very high |
| Lunch Wars | Two crime crews fight over a city block | TURF WAR | L | very high |
| Tower Wars | Hold the line: an outpost against enemy waves, factions with real weapons | HOLD THE LINE (keep TOWER WARS as the vote tile) | L | high |
| Bucket Brigade | Fill your team's tub with beer from the tap | BEER BATH | S | high |
| Critter Court | Mad-science lab war: mutagen rockets turn you into lab animals | LAB RATS | M | high |
| Lawn Chairs | Musical chairs with bar stools and a jukebox | LAST STOOL | S | high |
| Patio Panic | Nightclub light-up dance floor over a rooftop pool | DANCE FLOOR | S | high |
| Cul-de-sac Cup | Midnight street race in a run-down harbour town | MIDNIGHT RUN | S now, L tracks | high |
| Neighbor Siege | Two scrapyard crews fling junk with catapults | SCRAPYARD SIEGE | M | high |
| Backyard Paintball | Round-based PvP with real guns (owner's call; paintball venue as the fallback) | FIREFIGHT (or PAINTBALL) | M | medium |
| Yard Sale | Smash-and-grab in a mansion during a blackout | SMASH & GRAB | M | medium |
| Sprinkler Jump | Vault laser sweep in a heist | TRIPWIRE | S-M | medium |
| Driveway Avalanche | Bartender rolls kegs down the loading dock | LOADING DOCK | M | medium |
| Driveway Hockey | Night hockey in a parking garage, a crushed can for a puck | GARAGE HOCKEY | S | medium |
| Mow Your Stripes | Rival groundskeepers on a golf course at night | GROUNDSKEEPERS | S | medium |
| Yoga Ball Sumo | Hangover sumo on a hotel rooftop, a pier and a crane | HANGOVER SUMO | S-M | medium |
| Just a Lamp | Prop hunt in a pawn shop and its back office | JUST A LAMP (keep) | M | medium |
| Sentai vs Kaiju | Keep the parody, make it a late-night show: salaryman rangers vs vice kaiju | OVERTIME SENTAI vs KAIJU | M | medium |
| Floor is Lava | A supervillain's tower self-destructs | THE FLOOR IS LAVA (keep) | M | low-medium |
| Elevator of Doom | A work cage down a gutted high-rise on demolition day | ELEVATOR OF DOOM (keep) | S | low |
| Fire Wars | Two rival dive bars torch each other | FIRE WARS (keep) or BAR FIRE | M | low |
| Duct Tape Bridge | Moonshiners bridge a flooding creek with the still | DUCT TAPE BRIDGE (keep) | S-M | low |
| Tug of War | Mud pit at a biker rally | TUG OF WAR (keep) | S | low |
| Big Rick | Keep Rick; move him from a cookout to a roadhouse beer garden | BIG RICK (keep) | S | low |
| Cookout Line | 2 AM food-truck war for a drunk crowd | FOOD TRUCK WAR | S | low |
| Fuse Box | Bomb defusal: cut a wire on your turn | CUT THE WIRE | S-M | low |
| Deadline | **In progress (another agent):** real guns, adult outbreak tone | (theirs) | - | - |

A new Worms-like artillery mode is being designed separately; it's noted where it overlaps (Neighbor Siege).

---

## 1. Per mode

Voteable modes only (`scripts/modes/lobby.gd` GAMES + `games/*/` add-ons, minus PARKED). Built-ins first, then add-ons
alphabetically. Parked modes are listed at the end.

### 1.1 Elevator of Doom (`elevator`, Free-for-all, balance)

**Now:** an open elevator platform drops 10 floors; it tilts toward the weight; last rider on wins. A crash-test-dummy
safety demo, a floor event every floor (bees, piano, mariachi band, LARGE UNCLE, fridge delivery, beach balls, bouncy
floor...), hecklers on a balcony throw pies and press DOOM buttons.

**What's kid/suburban:** not much. Beach balls, bouncy floor, pies and bees read a bit cartoon-family. The building
itself is generic.

| | A. Demolition day | B. The mine cage |
|---|---|---|
| Setting | A gutted high-rise rigged for implosion. The crew rides the open work cage down while charges go off floor by floor | A rusty cage lift dropping down a mine shaft into the dark |
| Characters | The crew; THE FOREMAN (replaces LARGE UNCLE, drunk, 140 kg); the demolition guy on the balcony radio | Miners; the pit boss |
| Event names | WRECKING BALL, REBAR RAIN, VENDING MACHINE (replaces fridge), LOOSE CHARGE (a lit bundle rolls across: kick it off), PIGEONS (replaces bees), THE FOREMAN, CEMENT SPILL (greased floor), BOOMBOX (replaces mariachi) | CAVE-IN, BATS, GAS LEAK, DYNAMITE CRATE, CART OFF THE RAILS, CANARY DIES (lights out) |
| Hecklers throw | Empty beer cans (same pie physics) | Lumps of coal |
| Tone | Dark slapstick: the building is coming down either way | Grimy, claustrophobic |

**Pick: A.** The floor dial (10 to G), the balcony and the shaft already fit a building. The safety demo dummy stays
(adults find crash-test dummies funny).
**Changes:** event names and props (pigeon swarm reuses the bee swarm; vending machine reuses the fridge; a lit
dynamite bundle is a new small prop), hecklers throw cans not pies, shaft walls dressed as bare concrete with spray-
painted floor numbers and red X demolition marks, a distant BOOM as each floor goes by.
**Sounds:** demolition booms, radio chatter, crumbling concrete.
**Effort: S.**
**Mechanic changes:** none. LOOSE CHARGE is a new event option (kick it off before it blows: a shove on whoever is near),
optional.

### 1.2 Fire Wars (`fire`, Teams, spray)

**Now:** RED and BLUE family houses across a street; throw molotovs at theirs, hose your own. Cats jump out of burning
windows; carry them to the cat lady's basket for +3%.

**What's kid/suburban:** the family houses and the cat lady. The core (molotovs, arson) is already adult.

| | A. Bar fire | B. Chop-shop feud |
|---|---|---|
| Setting | Two rival dive bars face each other across a dirty street on the edge of town | Two rival chop shops / garages across an industrial lot |
| Heal objective | Carry the **bar cats** (keep them: every dive bar has one) or the TOP-SHELF BOTTLES out of burning rooms to the **insurance adjuster** at the end of the street (+3%) | Carry the **cash box** from the office to the bagman |
| Names | THE RUSTY NAIL vs THE LAST DROP (made-up names, team-coloured neon) | RED's GARAGE vs BLUE's BODY SHOP |
| Weapons | Molotovs (already), fire hoses | Molotovs, fire extinguishers |
| Tone | Two bar owners settling a grudge before closing time | Gang war, more grim |

**Pick: A.** It keeps the cats (a funny, adult-friendly mechanic) and puts the whole thing on a bar street, which also
feeds the hub's roadhouse look.
**Changes:** house facades become bar fronts (neon signs, barred windows, a dumpster, bar stools visible inside),
the cat lady becomes a bored INSURANCE ADJUSTER with a clipboard, pennants become bar banners, award "Cat rescuer"
stays.
**Sounds:** bottles smashing (already), a jukebox playing inside the burning bar until it melts.
**Effort: M** (the two facades).
**Mechanic changes:** none.

### 1.3 Duct Tape Bridge (`bridge`, Teams, build)

**Now:** RED vs BLUE race across a storm drain in a yard: tape junk planks and doors into a bridge, carry the grill and
cooler to the BBQ, the neighbour throws planks over, a wall drops every 30 s for raids, then a flash flood.

**What's kid/suburban:** the yard, the storm drain, the BBQ. Duct tape itself is a grown-up joke.

| | A. Moonshiners | B. Combat engineers |
|---|---|---|
| Setting | Backwoods creek in a storm. Two rival moonshine families must get the **still** (the heavy two-person load) and the **mash barrel** across before the flood and the law arrive | A river under fire; two engineer squads race to bridge it |
| Cargo | THE STILL (55 kg) + THE BARREL | the ammo crate + the radio |
| Junk | planks, barn doors, a ladder, corrugated tin, pallets | steel plates, pontoons |
| Tone | Hillbilly feud, drinking jokes | Military, drier |

**Pick: A.** It keeps the scrappy duct-tape feel; B makes the junk look wrong.
**Changes:** grass to mud and roots, drain to a creek with rocks, grill/cooler to still/barrel, "BBQ" zones to each
family's shack ("RED SHACK"), the neighbour who throws planks becomes Grandpa on the porch with a jug, a banjo sting
when the wall drops.
**Effort: S-M.**
**Mechanic changes:** none.

### 1.4 Tug of War (`tug`, Teams, pull)

**Now:** RED vs BLUE over a mud pit, drum beat for heaves, water balloons to knock the other team off the rope, tape the
rope to a stump.

**What's kid/suburban:** water balloons, backyard fence. Tug of war is a bar / county-fair adult staple already.

| | A. Biker rally mud pit | B. Harbour dock |
|---|---|---|
| Setting | A mud pit at a biker rally, crowd of bikers around it, a stage with the drummer | Two ship crews haul a hawser across a dock gap |
| Balloons become | SHAKEN BEER CANS: pop it at them, the foam spray knocks them off the rope | buckets of fish guts |
| Drummer | A metal drummer on the stage (same beat) | the bosun's drum |
| Tone | Rowdy, loud | Salty |

**Pick: A.** Same mud pit, louder crowd.
**Changes:** fence to crash barriers and parked bikes, drum to a drum kit on a stage, balloons to cans (foam burst
particle reuses the splash), tape stays (duct tape is a biker's best friend).
**Sounds:** engines revving on each on-beat heave, crowd chanting.
**Effort: S.**
**Mechanic changes:** none.

### 1.5 Neighbor Siege (`siege`, Teams, launch)

**Now:** RED and BLUE yards, a brick tower each, snap-on huts, a one-gunner catapult, junk ammo (flamingo, watermelon,
tire, bowling ball, cinder block, recliner), a **lemonade-stand** SHOP (watermelon, bowling ball, WIND-UP ROBOT, THE
TOILET) and upgrades.

**What's kid/suburban:** neighbours, flamingos, the lemonade stand, the wind-up robot.

| | A. Scrapyard siege | B. Hillbilly feud |
|---|---|---|
| Setting | Two rival scrapyards across a chain-link fence; the "tower" is each crew's office trailer | Two farms; the tower is each family's outhouse-topped silo |
| Ammo | hubcaps, car batteries, tires, engine blocks, cinder blocks, a car seat (replaces recliner) | hay bales, anvils, pumpkins |
| SHOP (the scrap dealer's window) | **PAINT CAN** (replaces the watermelon: splat), BOWLING BALL stays (it's a bar-league ball), **RC BOMB CAR** (replaces the wind-up robot: drives to their trailer and bonks it), **THE PORTA-POTTY** (replaces the toilet) | the BULL, the OUTHOUSE |
| Tone | Junkyard war | Feud |

**Pick: A.** Keep the catapult (it's the verb) and the toilet joke (as a porta-potty). Keep it physical and junky so it
doesn't compete with the separate Worms-like artillery mode, which owns real explosive weapons and turns.
**Changes:** grass to gravel, fence to chain link and car stacks, brick tower to a dented office trailer on blocks
(same HP, same hut slots: hut pieces become car doors, hoods, tyres, a mattress, sheet metal), lemonade stand to a scrap
dealer's window, flamingos out.
**Effort: M.**
**Mechanic changes:** none. The robot's "grab it" counter stays (grab the RC car).

### 1.6 Cul-de-sac Cup (`kart`, Free-for-all, race)

**Now:** go-karts round three suburban tracks (Maple Court, Pinecone Park, Back Alley 500). Items from YARD SALE boxes:
flying pie, runaway cart, leaf blower, air horn, HOA letter, lawn sprinkler, garden gnome, lemonade spill, fake yard
sale, pool floatie, coupon, blower jetpack. Dad's minivan, the park mower, the garbage truck.

**What's kid/suburban:** almost every item and every track.

| | A. Midnight run | B. Back nine |
|---|---|---|
| Setting | Illegal night street racing through a run-down harbour town | A drunk golf-cart derby round a country club after hours |
| Vehicles | Stripped-down street karts with neon underglow | Golf carts |
| Items (same behaviours) | pie -> **BEER BOTTLE** (thrown, homes a little); runaway cart -> **SHOPPING CART** (keep, it's adult enough); leaf blower -> **FIRE EXTINGUISHER** blast; air horn stays; HOA letter -> **SPEED CAMERA** (everyone ahead slowed: they got flashed); sprinkler -> **SPIKE STRIP**; gnome -> **TRAFFIC CONE STACK**; lemonade spill -> **OIL SLICK**; fake box stays; pool floatie -> **BULL BAR** (blocks one hit); coupon -> **NITROUS**; blower jetpack -> **ROCKET NITRO** | golf ball, beverage cart, divot, sand trap, ... |
| Tracks | Maple Court -> **THE DOCKS**, Pinecone Park -> **QUARRY ROAD**, Back Alley 500 keeps its name (alleys fit a night race) | the course, the car park, the marina |
| Tone | Fast, neon, a bit criminal | Silly, boozy |

**Pick: A.** Items and names can change now (S). The tracks' *geometry* stays (roads, jumps, shortcuts); their dressing
moves from houses to warehouses, containers and shopfronts later, together with the art overhaul (L).
**Changes now:** name MIDNIGHT RUN, item names and icons, CPU drivers named as racers not "neighbours", Dad's minivan
-> a backing-out delivery van, park mower -> a road sweeper, the Duck Pond Jump -> the Canal Jump. Night lighting is a
lighting preset, cheap.
**Effort: S now (items, names, lighting); L later (track dressing).**
**Mechanic changes:** none.

### 1.7 Backyard Paintball (`paintball`, Teams, shoot)

**Now:** a third-person, round-based team shooter with paint markers (MARKER / SLUGGER / SPLATTER), paint health that
washes off in a kiddie pool, trampolines, heckler water balloons. Maps: The Backyard, Cul-de-sac Showdown, Pinecone
Park, Half-built House, Mall Parking Lot. Problems: sprinklers, Biscuit the dog stealing paint, leaf blower, robo-mower,
thunderstorm.

**What's kid/suburban:** the yard maps, kiddie pool, trampolines, water balloons. Paintball itself is an adult hobby.

| | A. Paintball, adult venue | B. Real guns: FIREFIGHT |
|---|---|---|
| Setting | A real paintball park and its themed fields: the warehouse, the construction site, the car park, the junkyard | Elimination rounds between two crews in the same maps re-dressed: the docks, the construction site (Half-built House), the car park (Mall Lot), the trailer park (Cul-de-sac) |
| Weapons | Markers as now (paintball guns are real gear) | MARKER -> **assault rifle**, SLUGGER -> **bolt-action rifle**, SPLATTER -> **pump shotgun**; sidearm optional |
| Health | Paint health; a **wash station** hose replaces the kiddie pool | **Armour + health**: regen after 4.5 s stays (call it "catching your breath"), the wash spots become **first-aid kits** |
| Out players | Heckle from the deck with paint grenades | Heckle from a rooftop with bottles |
| Problems | sprinklers -> fire sprinklers, the dog stays (a guard dog that steals your ammo), robo-mower -> a runaway forklift, leaf blower -> a big industrial fan, storm stays | same |
| Tone | Bruises and beer after | Action movie |

**Pick: B, if the owner agrees** (open question 1). The owner asked for actual weapons; Deadline is the only real-gun
mode and it's co-op. This is the PvP one. The numbers in `guns.gd` (damage, rate, spread, magazine, headshot) stay; only
the look, sounds and names change. Splats on walls become bullet holes and sparks. If the owner prefers paintball, A is
the fallback and costs less.
**Changes (B):** name FIREFIGHT, gun models (we have Deadline's gun look, `games/deadline/gunlook.gd`, to share),
gunshot / reload sounds (Deadline's set once its re-theme lands), hit markers stay, kill feed icons, awards ("human
canvas" -> "swiss cheese"), drop "Backyard" from map names: THE YARD (keep the old one as a scrapyard), TRAILER PARK
(Cul-de-sac Showdown), THE PARK stays (Pinecone Park, a city park at night), HALF-BUILT HOUSE stays, MALL PARKING LOT
stays.
**Effort: M.**
**Mechanic changes:** trampolines only make sense in a backyard. Swap them for **ladders, ramps or stacked containers**
on the maps that have them (the Backyard, Cul-de-sac); the arena-cage rule can go with them. Water balloons as heckler
ammo become bottles (same physics: a hit gives the friendly +30 heal in A, nothing in B; B's hecklers only distract).

### 1.8 Lunch Wars (`lunch`, Teams, MOBA, the long main event)

**Now:** a 3v3-6v6 MOBA in a neighbourhood: 8 **kid heroes** (BOX KEV, BAND-AID BRI, SLINGSHOT SADIE, PJ PIP, FIZZY FINN,
BUILDER BEA, BUBBLES BO, WOOF WES with Biscuit), automatic **toy waves** on the MAIN ROAD and BACK ALLEY, TOY CHEST sends,
the SNACK SHACK shop, towers and a roof sprinkler, the **ICE CREAM TRUCK** objective, clubhouse walls, steal the
**LUNCH BOX** to your **PICNIC BLANKET**, **naps** when you die.

**What's kid/suburban:** everything. This is the most childish mode and the longest one, so it matters most.

| | A. Turf War | B. Tailgate war |
|---|---|---|
| Setting | Two crime crews fight over a city block at night: the main street, the back alley, a park in the middle | Two rival fan tailgates in a stadium car park before the big game |
| Heroes (same kits) | BOX KEV -> **THE BOUNCER** (tank, a riot shield); BAND-AID BRI -> **DOC** (back-alley medic, stim shots); SLINGSHOT SADIE -> **SHARPSHOOTER** (scoped rifle); PJ PIP -> **KNUCKLES** (brawler, brass knuckles and a machete); FIZZY FINN -> **DEMO** (grenades, molotovs: the area hero); BUILDER BEA -> **WRENCH** (mechanic: deploys a turret / barricade, the pusher); BUBBLES BO -> **SMOKE** (smoke and flashbangs, the control hero); WOOF WES -> **THE HANDLER** (attack dogs; Biscuit becomes a pit bull, GOOD AS NEW patches up wrecked goons) | Drunk superfans: the grill master, the face-painted guy, the cooler guy... |
| Waves | **Hired goons** (thugs with bats, then pistols, then shotguns; the old tiers) | Rival fans |
| Sends (TOY CHEST) | **THE PHONE BOOTH / burner phone**: call in a crew down that lane | |
| Towers | **Sentry posts** (sandbagged MG nests); roof sprinkler -> **rooftop sniper** | |
| Shop | SNACK SHACK -> **THE FENCE** (arms dealer in a van) | |
| Mid objective | ICE CREAM TRUCK -> **THE ARMOURED TRUCK** (crack it for cash, same rules) | |
| Base | clubhouse -> the crew's **hideout** (walls repaired the same way) | |
| Win | steal their **STASH** (a duffel of cash, same carry) to your **GETAWAY VAN** (replaces the picnic blanket) | the trophy |
| Death | nap -> **patched up at the clinic** (same timer; "wake up now" -> "bribe the doctor") | |
| Tone | Crime-movie, dark jokes, real weapons | Drinking-heavy, sillier |

**Pick: A, TURF WAR.** It fits a long, tactical main event, it lets heroes have real weapons, and it shares a city-
street kit with Midnight Run, Firefight and Garage Hockey. B is funnier but would feel like a reskinned kids' game with
beer cans.
**Changes:** mode name, all 8 hero names, ability names and VFX (shield, stims, scoped shot, smoke, grenade arcs), the 15
items renamed (body armour, stim pack, scope, brass knuckles...), wave unit models (goons from the Quaternius base
characters), map dressing (houses -> shopfronts, bars, a pawn shop; sandbox -> a vacant lot; kiddie pool -> a fountain),
announcer and ping lines, Tab card, the award names. All numbers stay.
**Effort: L** (the biggest re-theme; do it in two passes: names, text, sounds and existing-model swaps first, then the
hero looks with the art overhaul).
**Mechanic changes:** none required. Optional: THE HANDLER's dogs could stay "Biscuit" for continuity.

### 1.9 Tower Wars (`towers` -> `ltw` free-for-all / `tltw` teams, lane defence)

**Now:** WC3-style line tower wars in back yards: **pests** walk your lawn grid, you maze them with gadgets, send pests to
others, lives are plastic **FLAMINGOS**. Builder races: BACKYARD (sprinkler, ball launcher, BBQ, kiddie pool, trampoline),
GREEN THUMB, GARAGE, KITCHEN, POOL PARTY. RUSH HOUR / BLOCK PARTY late-game events.

**What's kid/suburban:** yards, flamingos, kiddie pool, pool party, trampoline.

| | A. Hold the Line (military) | B. Pest control (adult gross-out) |
|---|---|---|
| Setting | Each player holds a fortified trench lane; enemy waves come in from no-man's-land | Each player is an exterminator clearing a floor of a filthy motel; pests come in from the walls |
| Creeps / sends | infantry, dogs, motorbikes, jeeps, armoured cars, drones (air), a tank boss | rats, roaches, raccoons, possums, pigeons (air), the RAT KING boss |
| Lives | **SANDBAGS** at the bunker (or "the line breaks") | the motel's **STAR RATING** |
| Races (5 towers each, same slots: wall / anti-air / splash / slow / special) | **INFANTRY** (MG nest, flak gun, mortar, barbed wire, sniper tower); **DEMOLITION** (claymore wall, rocket pod, grenade launcher, tar pit, flamethrower); **SURVIVALIST** (spike wall, crossbow, bear-trap field, tangle wire, moonshine still: gold every payout); **MAD SCIENCE** (tesla coil, laser, plasma mortar, freeze ray, the doomsday device); **MERCENARY** (sandbags, auto-turret, RPG nest, tear gas, the bribe: haste aura) | FLAMETHROWERS, CHEMICALS, TRAPS, ELECTRIC, THE COOK |
| Late events | RUSH HOUR -> **BARRAGE**, BLOCK PARTY -> **TOTAL WAR** | HEALTH INSPECTION |
| Tone | WWII-to-modern war movie, real weapons | Disgusting and funny |

**Pick: A.** It gives Tower Wars real weapons and matches what the owner loves about WC3. The damage types map cleanly
(water -> chemical/tear gas, impact -> ballistic, fire -> fire, zap -> electric, toxic -> gas). B is the cheaper
fallback (pests and gross-out stay, only the setting moves) and is also funnier; offer it as open question 4 if A feels
too heavy.
**Changes:** `ltw_races.gd` names, descriptions and models for 25 towers + 40 branches, the send cards (18 solo, 15
team), lawn grid -> dirt and duckboards between trench walls, back gate -> a gap in the wire, patio -> the bunker,
flamingo lawn -> the sandbag wall, tooltips, Tab cards, awards, SFX (`ltw_sfx.gd`: gunfire, explosions instead of
splashes and boings).
**Effort: L** (many tower models; code-built from primitives first, they're small).
**Mechanic changes:** none. Keep "the gate admits one at a time" (it's a checkpoint gap now).

### 1.10 Big Rick (`big_rick`, Co-op, boss)

**Now:** a 30-foot drunk sunburnt uncle at a backyard cookout. Feed him food, spray beer down him from a keg hose (one
pumps, one sprays), cake to finish. He swats, burps, stomps, eats people.

**What's kid/suburban:** the backyard cookout and the birthday cake. Rick himself is already the adult joke.

| | A. Roadhouse beer garden | B. Stag-do on a party boat |
|---|---|---|
| Setting | The beer garden behind a roadhouse (could be behind Smucko's, see the hub) | A party barge on a lake, Rick at the bow |
| Finisher | THE WHOLE ROAST PIG (replaces the cake, 2-4 carry it) | THE LAST KEG |
| Tone | Same drunk uncle, bigger bar tab | Wetter: fall off = swim |

**Pick: A.** Least change; ties Rick to the hub.
**Changes:** grill props to a smoker and picnic benches with beer jugs, the cake to a roast pig on a board, "KISS THE
COOK" apron stays (no brand), AWAKE bar keeps its name.
**Effort: S.**
**Mechanic changes:** none.

### 1.11 Bucket Brigade (`bucket_brigade`, Teams, carry/fill)

**Now:** fill your team's **kiddie pool** with water from a spigot in the middle; buckets spill, get thrown, get stolen.

**What's kid/suburban:** kiddie pool, garden spigot.

| | A. Beer bath | B. Saloon fire line |
|---|---|---|
| Setting | A beer festival: a giant tap in the middle, each team's **party tub** to fill | Wild-west town, each team's saloon on fire |
| Carry | Pitchers / buckets of beer (foam, not water) | fire buckets |
| Tone | Drinking joke front and centre | Overlaps Fire Wars |

**Pick: A, BEER BATH.**
**Changes:** spigot to a big brass tap on a barrel stack, kiddie pools to wooden half-barrels / hot-tub tubs, water to
amber beer with foam (a material change), splash knock-down becomes a beer shower, crowd at the fence with steins.
**Effort: S.**
**Mechanic changes:** none.

### 1.12 Yoga Ball Sumo (`bumper`, Free-for-all, bump)

**Now:** ride a yoga ball, knock everyone off. Arenas: POOL COVER, TRAMPOLINE, PATIO DECK; out players throw pies.

**What's kid/suburban:** trampoline and patio arenas, pies, the back-yard pool.

| | A. Hangover sumo | B. Buoy brawl |
|---|---|---|
| Setting | The morning after: exercise balls from a cheap hotel gym, ridden on the hotel's rooftop pool cover, a pier over the harbour and a crane platform on a building site | Riding giant harbour buoys on the docks |
| Out players throw | Empty bottles / cans | fish |
| Tone | Hungover and stupid | Salty |

**Pick: A.** The yoga ball stays (a grown man on a yoga ball is the joke).
**Changes:** arenas: POOL COVER -> ROOFTOP POOL (cheap hotel, neon sign), TRAMPOLINE -> **CRANE PLATFORM** (high, swinging,
no bounce: see below), PATIO DECK -> **THE PIER** (junk that rolls out = barrels and crates), pie tables -> coolers of
cans, sprinkler arm -> a swinging crane hook.
**Effort: S-M.**
**Mechanic changes:** the trampoline arena's bounce only made sense in a backyard. Either keep the bounce as a
**bouncy-castle on the rooftop** (a stag party left it; still adult if dressed right) or replace it with the crane platform
that swings with the crowd. Owner's choice; the cheapest is keeping it as the bouncy castle.

### 1.13 Cookout Line (`cookout_line`, Teams, assemble)

**Now:** RED and BLUE burger stations, a shared grill, order boards, serve through your window, steal and throw.

**What's kid/suburban:** "cookout", the backyard setting. The cooking chaos is adult already.

| | A. Food truck war | B. Last call (cocktails) |
|---|---|---|
| Setting | 2 AM outside the clubs: two food trucks side by side, one shared flat-top, a drunk crowd at the windows | Two bars, build cocktails in order: glass, ice, spirit, mixer, garnish |
| Orders | burgers (same) with drunk-crowd requests | drinks |
| Tone | Greasy, loud | Drinking joke, but the stacking reads less well (a cocktail isn't a tower) |

**Pick: A, FOOD TRUCK WAR.** Same burgers, same tower-stacking physics.
**Changes:** stations dressed as truck sides with serving hatches (the window), crowd becomes swaying drunks (the crowd
already exists: `cookout_crowd` lab), order boards hand-written chalkboards.
**Effort: S.**
**Mechanic changes:** none.

### 1.14 Critter Court (`critter_court`, Teams, rocket dodgeball)

**Now:** foam rocket launchers; a hit turns you into a random **animal**; animals go to THE PEN and ring out enemy animals
to come back; catches flip the shooter; the cone of shame.

**What's kid/suburban:** foam rockets, cute animals, the show ring, the cone of shame.

| | A. Lab rats | B. Witch hunt |
|---|---|---|
| Setting | A secret lab's test chamber; two teams of test subjects in hazmat suits | Two covens in a burning village |
| Weapon | A real-looking **rocket launcher** firing **mutagen rounds** (green glow; same slow rocket, same catch) | hex wands |
| Animals | lab animals: rats, chickens, goats, pigs, monkeys | toads |
| Pen | THE CAGE (a glass containment pen) | |
| Cone of shame | stays (it's a lab: the cone is the vet cone) | |
| Tone | Mad-science, dark | Fantasy |

**Pick: A, LAB RATS.** The transformation is the joke and it survives; a lab makes it adult and gives a reason.
**Changes:** court to a white-tiled test chamber with observation glass, net to a laser fence (same player-only barrier),
foam rockets to steel rockets with a green warhead (no damage, same knock-back), animal set swapped (the animals code is
data: `animals.gd`), PA voice reads the scores.
**Effort: M.**
**Mechanic changes:** none.

### 1.15 Deadline (`deadline`, Co-op, wave survival)

**Now:** an office zombie mode: coworkers climb through windows, toner grenades, snack-machine perks, SECRET SANTA box,
THE BIG COPIER upgrade, the elevator out at 5 PM.

**Being re-themed right now by another agent:** real guns, adult outbreak tone. Nothing in this doc changes it. When it
lands, Firefight (1.7) and Turf War (1.8) should reuse its gun models and sounds.

### 1.16 Driveway Avalanche (`driveway_avalanche`, 1 vs All, climb)

**Now:** the IT at the top of a driveway rolls junk down (BIN / TYRE / BEACH BALL / GRILL) and drops the FRIDGE; climbers
use a car and a fence for cover and must tag the IT.

**What's kid/suburban:** driveway, beach ball, the suburban car.

| | A. Loading dock | B. Quarry road |
|---|---|---|
| Setting | The steep loading ramp behind a brewery; the IT is the bartender up on the dock | A quarry haul road; the IT is the foreman on the ledge |
| Junk (same slots) | KEG / TYRE / **EMPTY KEG** (light, bouncy: the beach ball's role) / **OIL DRUM**; the FRIDGE -> **THE PALLET** (a whole pallet of cases: flattens its lane) | boulders, barrels, the dump truck |
| Cover | a parked delivery truck, a stack of crates | |
| Tone | Bar slapstick | Industrial |

**Pick: A, LOADING DOCK.**
**Changes:** asphalt to a concrete ramp with yellow stripes, car to a delivery truck, fence to a chain-link side with a
dumpster, prop swaps, the IT's chip becomes "THE BARTENDER".
**Effort: M** (keg and drum props are simple cylinders).
**Mechanic changes:** none.

### 1.17 Driveway Hockey (`driveway_hockey`, Teams, shoot a puck)

**Now:** street hockey with a soup can into coloured garages; bin goalie, oil, and Gary's car backing out.

**What's kid/suburban:** driveway, Gary the neighbour.

| | A. Garage hockey | B. Frozen pond behind the bar |
|---|---|---|
| Setting | Level 3 of a parking garage at night | An iced-over pond behind a roadhouse |
| Puck | a crushed beer can | a real puck |
| Goals | two roll-up loading shutters in team colours | nets |
| Hazards | the bin goalie stays, oil stays, Gary's car -> **the drunk valet** in someone's car | thin ice, the drunk on the ice machine |
| Tone | Grimy, after-hours | Wintry |

**Pick: A.** Same flat geometry, minimal work.
**Changes:** paint the ground concrete with bay lines, pillars as cover, garage doors to shutters, "Gary" to "the valet"
(card tip: "The valet has had six. Stand in his lane and blame the valet.").
**Effort: S.**
**Mechanic changes:** none.

### 1.18 The Floor is Lava (`floor_is_lava`, Free-for-all, climb)

**Now:** lava fills a house from the garage up; 7 enclosed rooms + a roof; hatches open by lava height; pants catch
fire; toasted players lurk in the lava.

**What's kid/suburban:** the name comes from a kids' game, and the building is a family house. The pants-on-fire joke is
fine for adults.

| | A. Villain's tower | B. Chemical plant |
|---|---|---|
| Setting | A supervillain's skyscraper lair, self-destructing from the reactor up. Floors: the reactor, the shark tank room, the server farm, the casino, the trophy room, the boardroom, the penthouse, then the helipad | Toxic sludge rising through a plant: tanks, catwalks, control room |
| Lava | molten reactor slag (same lava) | green sludge |
| Tone | Spy-movie spoof | Grim |

**Pick: A.** Keep the name: adults saying "the floor is lava" is the joke. The procgen floors (`games/floor_is_lava/
procgen.gd`) already make each floor distinct, so each gets a theme.
**Changes:** per-floor furniture sets (desks, server racks, card tables, display cases, a shark tank you can climb on),
a countdown voice ("SELF-DESTRUCT IN..." flavour only; owner rule: no GO text, so voice, not text), helipad roof.
**Effort: M.**
**Mechanic changes:** none.

### 1.19 Fuse Box (`fuse_box`, Free-for-all, nerve)

**Now:** take turns flipping breaker switches in a garage; one is wired wrong: ZAP, blackout, you're out. Everyone else
heckles from behind the glass.

**What's kid/suburban:** the garage. The game itself is adult (it's roulette).

| | A. Cut the wire | B. Hot-shot roulette |
|---|---|---|
| Setting | A bomb-disposal bunker. On your turn you're sent to a bomb; cut a wire (same "aim and press"). Wrong one: BOOM (a cartoon blast, blackened face, you're out) | A bar: a tray of shots, one is the deadly ghost-pepper shot |
| Tone | Tense, darkly funny | Drinking joke, but the "out" moment is weaker than an explosion |

**Pick: A, CUT THE WIRE.** Same rules: cut wires stay cut, so every safe cut makes the next one riskier; the panel resets
after a blast. We stay away from a revolver version: it reads too much like self-harm.
**Changes:** panels to bombs on the wall (a timer face is the turn light), switches to coloured wires with cutters, ZAP to
a blast and soot, blackout stays, bleachers become a blast-proof viewing room.
**Effort: S-M.**
**Mechanic changes:** none.

### 1.20 Grandma's Nap (`grandmas_nap`, 1 vs All, sneak)

**Now:** **Kids** sneak cookies from the jar to the blanket fort while **Grandma** naps; she opens her eyes, fakes a snort,
pokes with her cane; moving in her sight sends you **to bed**; the cat and creaky boards wake her.

**What's kid/suburban:** all of it. With Lunch Wars, the most childish mode.

| | A. After hours | B. The night guard |
|---|---|---|
| Setting | Smucko's (or any dive bar) after closing. **EARL** the bartender dozes in his chair behind the bar. Everyone else sneaks bottles from the top shelf to the stash in the back booth | A museum or bank at night; a guard naps at his desk; the crew sneaks gold bars to the van |
| IT | EARL: {use} opens his eyes, {jump} fake snore, {slap} the broom (a knock, not a bust) | THE GUARD: flashlight, baton |
| Caught | "**86'd**" (thrown out to the curb; same as sent to bed) | arrested |
| Noise | creaky floorboards, the bar cat, knocked-over glasses, the jukebox if you bump it | alarms |
| Tone | Drinking joke and Earl is already a character in the casino | Heist |

**Pick: A, AFTER HOURS.** It's the same game exactly, it ties into the hub, and "86'd" is a grown-up joke. B overlaps with
Smash & Grab and Tripwire (both heists).
**Changes:** procgen house (`games/grandmas_nap/procgen.gd`) to a bar layout (bar, booths, pool table, storeroom), cookie
jar to the top shelf, fort to the back booth, cat stays (a bar cat), Grandma model to Earl (casino already has him),
snort to a snore with a bottle in hand, "Kids" to "regulars".
**Effort: M.**
**Mechanic changes:** none.

### 1.21 Lawn Chairs (`lawn_chairs`, Free-for-all, musical chairs)

**Now:** musical chairs with lawn chairs and a radio; drag sitters off; Biscuit the dog steals chairs; out players throw
chairs over the fence.

**What's kid/suburban:** lawn chairs, the backyard. Musical chairs is also a wedding / bar game for adults.

| | A. Last stool | B. Wedding after-party |
|---|---|---|
| Setting | A dive bar; bar stools round the room; the jukebox cuts out | A wedding reception at 1 AM, folding chairs, the DJ |
| Dog | Biscuit the bar dog steals a stool | the best man |
| Out players | heckle from the bar, throw peanuts / stools | |
| Tone | Bar fight energy | Messy family do |

**Pick: A, LAST STOOL.**
**Changes:** chairs to stools (same seat logic), radio to a jukebox, fence to the bar counter.
**Effort: S.**
**Mechanic changes:** none.

### 1.22 Mow Your Stripes (`mow_your_stripes`, Teams, paint by driving)

**Now:** ride-on mowers paint the lawn in your colour; ram to stall; gnomes and a dog; the sprinkler regrows grass.

**What's kid/suburban:** the lawn, gnomes, Dad's job.

| | A. Groundskeepers | B. Graffiti crews |
|---|---|---|
| Setting | Two rival groundskeeping crews mowing the 18th green at night before the tournament | Two crews on scooters tag a city plaza in their colour |
| Hazards | gnomes -> **drunk golfers** and golf balls; dog -> the club's **geese**; sprinkler stays (it regrows grass) | the street sweeper washes paint off, a cop car |
| Tone | Petty, boozy | Street |

**Pick: A.** Same grass-cutting logic and visuals, just a golf course. B is bolder but needs a new paint system on hard
ground.
**Changes:** lawn shape to a fairway with a bunker and a flag, gnome props to stumbling golfers (still roadblocks),
dog to a pair of angry geese.
**Effort: S.**
**Mechanic changes:** none.

### 1.23 Patio Panic (`patio_panic`, Free-for-all, stand on the colour)

**Now:** coloured boards over a backyard pool; **Dad** calls a colour; the rest drop; last one dry wins.

**What's kid/suburban:** Dad, the backyard pool.

| | A. Dance floor | B. Game show |
|---|---|---|
| Setting | A light-up nightclub dance floor on a hotel roof; the tiles drop into the rooftop pool | A cheesy TV game show with trapdoors over a foam pit |
| Caller | the DJ (calls the colour over the beat) | the host |
| Tone | Club night | Retro TV |

**Pick: A, DANCE FLOOR.**
**Changes:** boards to glowing floor tiles (emissive colours: the boards already have colours and shapes), corner flags to
DJ light rigs, music cuts on each call, pool lit from below.
**Effort: S.**
**Mechanic changes:** none.

### 1.24 Just a Lamp (`prop_hunt`, 1 vs All, prop hunt)

**Now:** prop hunt in a suburban house with no roof; taunts are squeaks, giggles, honks, boings and kazoos; the hunter
throws tennis balls.

**What's kid/suburban:** the house, the gnome garden, the cutesy taunts.

| | A. Pawn shop | B. Mob boss mansion |
|---|---|---|
| Setting | A cluttered pawn shop and its back office and storeroom (guitars, TVs, lamps, safes, a stuffed bear) | A gaudy mansion: gold statues, a bar, a cigar room |
| Taunts | a burp, a belch, a drunk "WOOOO", a phone ringing, a cough, a slurred bit of song | |
| Hunter throws | **beanbag rounds from a riot shotgun** (same stun on a real prop) | |
| Tone | Junk-shop comedy | Gangster |

**Pick: A.** Pawn shops are the most varied piles of stuff, so the most hiding spots. Name stays (it's the joke).
**Changes:** procgen house (`games/prop_hunt/procgen.gd`) to shop / office / storeroom, prop list swapped, the five taunt
sounds re-recorded or regenerated, tennis-ball pile to a shotgun with a beanbag box, tagged players wear a "SOLD" tag
instead of a cone hat.
**Effort: M.**
**Mechanic changes:** none.

### 1.25 Sentai vs Kaiju (`sentai`, 1 vs All, brawl + giant robot)

**Now:** a loving tokusatsu parody: TEIEN SENTAI **YARDRANGER** ("Garden Squad") vs suburban junk kaiju (MOWGARON,
BINBORAGON, SPRINKLOID, GNOMEGUL, HOSEDRA, GRILLGANTUA) on a cardboard city TV set; DAI-YARDOH robot; VOICEVOX voices.

**What's kid/suburban:** the garden squad and the junk kaiju. The parody of kids' TV is the joke and should stay.

| | A. Overtime Sentai (late-night parody) | B. Kaiju disaster film |
|---|---|---|
| Setting | Same cardboard city set, but the show is a late-night adult parody: **ZANGYO SENTAI OVERTIMER** ("Overtime Squad"), five exhausted salarymen in suits | 1970s monster movie: the army (tanks, jets) supports the robot |
| Monsters | vices and adult nightmares in rubber suits with back zippers: **HANGOVRA** (a giant hangover), **TAXGORA** (made of tax forms), **LANDLORDON**, **COMMUTRON** (a train kaiju), **KARAOKEN**, **BOSSGALAX** (the boss from hell) | classic giant beasts |
| Robot | **DAI-OVERTIMER** | the army's mech |
| Tone | Dry office-worker misery, very funny in Japanese parody | Straight homage |

**Pick: A.** The format, the robot, the phases and the cardboard set stay; only who they are changes. It's adult because
the jokes are about work, debt and drinking. Note: Deadline is leaving the office theme, so the office joke is free.
**Changes:** squad, robot, attack and kaiju names, card text, kaiju looks (`look.gd`), the voice lines regenerated with
VOICEVOX (`gen_voices.py`) and the theme song lyrics (`gen_theme.py`).
**Effort: M.**
**Mechanic changes:** none.

### 1.26 Sprinkler Jump (`sprinkler_jump`, Free-for-all, jump)

**Now:** jump a giant sprinkler arm as it sweeps; two arms in round 2; a high blue arm to duck in round 3; puddles are
slippery; last one dry wins.

**What's kid/suburban:** sprinkler, lawn, staying dry.

| | A. Tripwire (vault lasers) | B. Flame sweep |
|---|---|---|
| Setting | A bank vault; a rotating laser bar sweeps the floor; touch it = alarm, you're out | An oil rig deck; a flare arm sweeps a jet of fire |
| High arm | a high laser: stay DOWN | a high flame |
| Puddles | spilled oil / champagne from a broken bottle | oil |
| Out = | "busted" (spotlight on you) | singed (pants on fire, again) |
| Tone | Heist movie | Dangerous |

**Pick: A, TRIPWIRE.** Same arm, it just glows red and hums instead of hissing. B is fine but repeats Floor is Lava's
fire joke.
**Changes:** arm to a laser emitter on a pivot (a thin emissive bar), grass to a vault floor with gold stacks round the
edge, hiss to a rising hum, splash to an alarm and a spotlight.
**Effort: S-M.**
**Mechanic changes:** none.

### 1.27 Yard Sale (`yard_sale`, Free-for-all, grab and bank)

**Now:** grab price-tagged junk off tables and bank it on your blanket; steal from others' blankets; HALF PRICE,
Bargain Barb buying off tables, rain makes junk soggy.

**What's kid/suburban:** the yard sale itself, picnic blankets.

| | A. Smash & grab | B. Storage auction day |
|---|---|---|
| Setting | A rich guy's mansion during a blackout; each player's getaway car boot is their bank | Storage units opened one by one; your truck bed is your bank |
| Barb becomes | **the fence** who buys from the tables | the auctioneer |
| Half price | **HOT** (a stolen item goes hot: worth half) | |
| Rain becomes | **the sprinklers** (fire system: soggy loot worth less) | |
| Tone | Crime caper | Dusty junk |

**Pick: A, SMASH & GRAB.** Note it overlaps in feel with AFTER HOURS and TRIPWIRE (all "crime"); they're different
verbs (grab-and-bank, sneak, jump) so that's fine, and the three can share a mansion / vault kit.
**Changes:** tables to plinths and shelves (art, jewellery, a gold toilet), blankets to car boots (open trunk with a
coloured car), Barb to the fence, rain to ceiling sprinklers.
**Effort: M.**
**Mechanic changes:** "standing on your blanket guards it" becomes standing at your car; same code.

---

## 2. The hub: "The Yard"

**Now:** the players' hangout between games, renamed "**The Yard**" (the owner picked the name about an hour before this
doc was written). It's a 64 x 48 m sandbox: a garage of go-karts, office chair, mower and hot tub; a toy rack (helium
balloons, paint markers, a foam rocket launcher, a leaf blower, frisbees); a trampoline; basketball, bowling, cornhole,
tin cans. **SMUCKO'S**, the basement casino, is down the cellar doors, with Earl's bar, the snug and a jukebox.

**This is a question for the owner, not a change.** They just chose "The Yard". The options below keep or change what the
yard *is*; several of them keep the name.

| Option | What it is | Keeps "The Yard" name? | Fits the casino? | Effort |
|---|---|---|---|---|
| **1. Roadhouse back lot** | The walled back lot of SMUCKO'S, a roadhouse bar on a desert highway: beer garden, fire pit, the garage, the gravel lot. The casino is the bar's basement (already) | **Yes** ("out in the yard") | Perfectly: one building | M |
| 2. Scrapyard compound | A fenced junkyard with crushed cars, a trailer office and a bonfire; the casino in a shipping container / under the trailer | Yes (it's a yard) | OK | M |
| 3. Biker clubhouse | A clubhouse with a forecourt, bikes and a bar | No ("the Clubhouse") | Good | M |
| 4. Penthouse | A rooftop penthouse with a pool and a helipad; the casino is a private floor | No | Good, but toys are odd here | L |
| 5. Bunker | An underground bunker with a firing range and a bar | No | Good, but no sky / weather | L |
| 6. Prison yard | A (comedy) prison exercise yard; the casino is the contraband ring in the laundry | Yes | Funny but bleak | M |

**Recommendation: option 1, the roadhouse back lot.** It keeps the name (the owner's fresh choice), makes the casino
literally "downstairs at Smucko's", gives a home to Earl, Biscuit and Big Rick, and makes AFTER HOURS and BIG RICK feel
like they happen next door. Desert highway at dusk is also a cheap, moody look.

**What changes in the hub** (when the owner agrees):
- **Garage:** keep the karts (street karts), the office chair (a gag), the mower (golf-course mower); the hot tub stays
  (it's adult).
- **Toy rack -> the shed / the gun locker:** balloons can stay (party balloons from someone's birthday at the bar);
  paint markers stay; foam rocket launcher -> a **fireworks launcher** (same harmless big knock-back blast); leaf blower
  stays; frisbees stay.
- **Trampoline:** keep or swap for a mechanical bull (an owner question; a mechanical bull is very on-theme for a
  roadhouse and could be its own little toy).
- **Courts:** basketball and bowling stay (bar-league sports). Cornhole and the tin cans stay (adults play them drunk). New
  ideas for later, all on existing verbs: **axe throwing** (the charged throw at a target), **horseshoes**, **darts**,
  **beer pong** (the throw lane into cups), a **shooting gallery** with an air rifle at cans.
- **Titles:** the champion crown and the dunce cap stay.
- Dressing: picket fences to a cinder-block wall and chain link, the house to the roadhouse's back wall (neon, kitchen
  door, dumpster, empties), grass to gravel and dry grass, string lights.

---

## 3. Cross-cutting: one world or one setting per mode?

| Frame | What it means | For | Against |
|---|---|---|---|
| A. One shared fiction (e.g. a mercenary company: every mode is a "contract") | All modes are jobs for the same outfit | Strong identity | Forces musical chairs and burger stacking to be "missions"; exactly the artificial limit the owner doesn't want |
| B. A reality show / underground broadcast | SmuckoDome is a shady late-night channel; every mode is an "event" | Explains the announcer, title cards, awards and blame | Gets in the way if every card has to justify itself |
| C. The bar's back-room games | Everything is a game played at / behind Smucko's | Cozy, drinking-first | Only works for small modes; Turf War and Hold the Line don't fit in a bar |
| **D. Each mode its own setting + an optional light frame** | Every mode picks the setting that suits it best; the only shared layer is the SmuckoDome "brand" | No limits; each mode gets its best joke | Less cohesion (fine for a party pack) |

**Recommendation: D.** The owner's words were "I don't want the games to be limited by some artificial design". Each mode
gets whatever setting suits it. The light frame, used only where it costs nothing:

- **SmuckoDome is the show.** The announcer (on hold for the owner's voice pick), the vote cards, the results screen and
  the awards already act like a late-night TV broadcast. Keep that tone: "Tonight on SmuckoDome...". Nothing in a mode
  has to explain why it's on the show.
- **Smucko's is home.** The hub and the casino are at Smucko's. Earl, Biscuit (the bar dog) and Big Rick are the recurring
  cast and can cameo in modes (Earl in AFTER HOURS, Biscuit in LAST STOOL and Turf War, Rick as an event in Elevator).
- **Smuckbucks** stay the currency.

**Two practical rules that fall out of this:**
1. **Group settings into a handful of shared kits** so the future art overhaul buys and builds once and reuses
   everywhere: **Roadhouse / bar** (hub, After Hours, Last Stool, Big Rick, Fire Wars, Beer Bath), **City street at
   night** (Turf War, Midnight Run, Firefight, Garage Hockey, Food Truck War), **Industrial / docks / scrapyard** (Siege,
   Loading Dock, Sumo pier, Firefight docks, Tug rally), **Building site** (Elevator, Sumo crane, Half-built House),
   **Mansion / vault / villain tower** (Smash & Grab, Tripwire, Floor is Lava), **Military** (Hold the Line), plus the
   one-offs (lab, golf course, nightclub roof, bomb bunker, cardboard TV set, pawn shop, backwoods creek).
2. **Shared heckler ammo:** pies are the out-player throwable in several modes (Elevator, Sumo, Big Rick's food). Swap
   them for **crushed beer cans** everywhere for the same physics and a drinking joke (open question 6).

---

## 4. Order of work

Sort: the most childish first, the least effort first, and the owner's must-haves (real weapons) early. Names and text
first everywhere, models later with the art overhaul.

**Batch 0 (one agent, half a day): the groundwork.**
- A kid-word audit: grep all card text, awards, announcer lines, HUD chips, item names, prop names for kid / yard words
  (kid, kiddie, toy, grandma, dad, cookie, nap, yard, lawn, backyard, gnome, flamingo, lemonade, HOA, pie, kazoo...) and
  list every hit per mode, so each batch below has a checklist.
- Confirm the owner's answers to the open questions (section 5) first; Batch 3 waits on them.

**Batch 1: text, names and sounds only (S). Parallel: 3 agents, each takes a group, separate branches.**
| Agent | Modes |
|---|---|
| 1 | Lawn Chairs -> LAST STOOL, Patio Panic -> DANCE FLOOR, Bucket Brigade -> BEER BATH, Mow Your Stripes -> GROUNDSKEEPERS |
| 2 | Driveway Hockey -> GARAGE HOCKEY, Cookout Line -> FOOD TRUCK WAR, Big Rick (roadhouse), Tug of War (biker rally) |
| 3 | Elevator (demolition day events), Cul-de-sac Cup -> MIDNIGHT RUN (items, names, night lighting only), Duct Tape Bridge (moonshiners), Fuse Box -> CUT THE WIRE |

These are mostly recolours and swaps of props we have, plus text. Each ends with its existing labs passing (no rule
changes, so no new labs needed beyond `*_rules` checking card text matches constants).

**Batch 2: new props and dressing (M). Parallel: 3-4 agents.**
| Agent | Modes |
|---|---|
| 4 | Grandma's Nap -> AFTER HOURS (procgen bar layout, Earl), Just a Lamp (pawn shop procgen, taunts) |
| 5 | Critter Court -> LAB RATS, Sprinkler Jump -> TRIPWIRE, Yard Sale -> SMASH & GRAB (shares the vault kit with Tripwire) |
| 6 | Neighbor Siege -> SCRAPYARD SIEGE, Driveway Avalanche -> LOADING DOCK, Yoga Ball Sumo arenas |
| 7 | Floor is Lava (villain tower floors), Fire Wars (bar fronts), Sentai -> OVERTIME SENTAI (names, looks, VOICEVOX lines, theme song) |

**Batch 3: the big three (L), one agent each, after the owner signs off.**
- **Lunch Wars -> TURF WAR** (pass 1: names, items, abilities' VFX, waves, map dressing; pass 2 with the art overhaul:
  hero models).
- **Tower Wars -> HOLD THE LINE** (races, sends, towers from primitives, SFX).
- **Paintball -> FIREFIGHT** (or the adult-venue paintball): after Deadline's re-theme lands, so it reuses Deadline's gun
  models and sounds.

**Batch 4: the hub**, once the owner answers the hub question. One agent, M. Last, because it depends on the owner and
on the bar kit from Batches 1-2.

Later, with the art overhaul: Midnight Run's tracks, Turf War's heroes, and the kits listed in section 3.

---

## 5. Open questions for the owner

1. **Paintball: real guns or paintball?** FIREFIGHT gives you a PvP mode with actual weapons (Deadline is co-op). Or keep
   paintball in an adult venue. Recommendation: real guns.
2. **The hub:** keep "The Yard" as the back lot of Smucko's roadhouse (recommended, the name stays), or something else
   (clubhouse, penthouse, bunker, scrapyard)?
3. **Lunch Wars:** TURF WAR (crime crews, real weapons) or the tailgate war (drunk fans, sillier)?
4. **Tower Wars:** military HOLD THE LINE (real weapons, factions) or the cheaper PEST CONTROL (exterminators in a filthy
   motel, keeps the pests)?
5. **Renames:** happy to rename modes (LAST STOOL, DANCE FLOOR, BEER BATH...), or keep the old names where they still
   work? Some names are worth keeping either way: Floor is Lava, Just a Lamp, Elevator of Doom, Fire Wars, Duct Tape
   Bridge, Tug of War, Big Rick.
6. **Pies:** swap the slapstick pies for crushed beer cans everywhere, or keep pies as a classic gag?
7. **Is Grandma's Nap -> AFTER HOURS with Earl** the right replacement, or do you want a heist (a sleeping night guard)?
8. **How dark is too dark?** Fuse Box as a bomb is in; a revolver version is deliberately out. Any other lines you don't
   want crossed (e.g. drugs, gang names)?

---

## 6. Parked modes (not re-themed now)

| Mode | One line |
|---|---|
| Hot Tub Rally (`hottub`) | Crew race down a hill in a hot tub; the hot tub is already adult, re-theme if it comes back (a stag-do run). |
| Hose Down (`hose_down`) | Runners ring a doorbell while the IT hoses them; would become a night raid past a guard with a water cannon. |
| Backyard Poker (`poker`) | Now a casino table; drop "Backyard" from the name if the old mode is ever voteable again. |
| Backyard Blackjack (`blackjack`) | Now a casino table; the card still says "against Grandma": make the dealer Earl or a house dealer. |
| Ready or Not (`ready_or_not`) | Hide and seek, replaced by Just a Lamp; nothing to do. |
| Duck Duck Goose (`duck_duck_goose`) | Parked for a rework ("made no sense"); a kids' game at its core, so the rework should drop it or find an adult version (a drinking game round the table). |
| Moving Day (`moving`) | Parked ("just not a good core idea"); its sleeping-Grandma item would go too if it ever returns. |
