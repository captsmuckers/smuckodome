# DEADLINE: co-op wave survival (design only)

Session: design-wave-survival, 2026-11-28. **Nothing is built.** This is a design for the user to review.
It started from "Gnome Invasion". The user asked to keep the Call of Duty Zombies feel and drop the lawn theme.

**The short version.** You are 1-12 coworkers trapped on Floor 13 of SMUCKCORP TOWER, and the rest of the staff
has turned. Each round is one hour of the working day. Survive from 9 AM to 5 PM, then get into the elevator to
**clock out**. You can also stay for **overtime**: more pay, more risk, and the elevator only comes back every
second round. One match is one work shift: about 13 minutes, or up to about 25 with overtime.

---

## 1. What makes COD Zombies loved (research)

| Pillar | How COD does it | Why players love it | What we keep |
|---|---|---|---|
| **Round-based waves that escalate** | Round 1 has a handful of slow walkers. Health grows linearly to about round 9, then by roughly 10% per round. The zombie count grows with the round and the player count, but **at most 24 are alive at once**: the rest wait in a queue. Walkers become joggers, then sprinters. | You always know where you stand ("we made it to 15!"). The danger creeps up slowly, so every run tells a story. | Yes: the round is the hour on the clock. Same curve, same cap of 24 alive. |
| **Points per hit and kill** | +10 per hit, about +60 per kill, more for a melee or headshot kill, +10 per barricade board. | Every bullet feels like it pays. Players milk the early rounds for points. | Yes, as dollars ("$10 a hit"). |
| **Spending points** | Doors (750-1250+), wall weapons drawn as chalk outlines, ammo rebuys, the mystery box (950). | Every round is a choice: open the map, gear up, or gamble. | Yes. Doors open rooms; sticky-note outlines on the walls; the Secret Santa box. |
| **Mystery box** | Gives a random weapon, sometimes a superweapon. A teddy bear pops out now and then and the box moves somewhere else on the map. | A slot machine inside a shooter: pure gambling dopamine. "I GOT THE RAY GUN." | Yes. Our friends love gambling games. |
| **Perks** | Vending machines (more health, faster reload, quick revive, double fire rate, an extra weapon slot). Up to about 4, all lost when you go down. | Permanent upgrades you can see, and something to lose. | Yes, as break-room snacks you can see on your character. |
| **Pack-a-Punch** | One expensive machine (about 5000) upgrades your weapon into a silly-named, much stronger version. | The late-game power fantasy: "it's upgraded now". | Yes: THE BIG COPIER. |
| **Power switch** | It sits far from the start. Turning it on enables perks, Pack-a-Punch and traps. | It gives the early game a clear goal: "get to the power". | Yes: the breaker in the IT Closet. |
| **Downs and revives** | When you go down you get a pistol and about 30 s to bleed out. A teammate holds the button to revive you. Solo players get a self-revive from the Quick Revive perk. A bled-out player comes back next round. | It produces both clutch moments and blame. | Yes, plus our physics: **drag your downed friend** to safety. |
| **Traps** | Pay about 1000 for an electric barrier or a fire trap. They kill zombies, and sometimes teammates. | They let you kill a crowd at once, and blame a friend for "accidentally" triggering one. | Yes, three traps, all physics comedy. |
| **Power-ups** | Kills drop power-ups: Max Ammo, Insta-Kill, Double Points, Nuke, Carpenter (repairs every barricade). | Jackpot moments that everyone shares. | Yes, as office-themed drops. |
| **Special rounds** | Dog rounds every 5-8 rounds: a fast pack, then a free Max Ammo. | They break the rhythm and are a scary, recognisable beat. | Yes: the FIRE DRILL round. |
| **Easter eggs and secrets** | Hidden songs (find 3 teddy bears), main quests over many steps, and lore. | Mastery for regulars, word-of-mouth ("did you know if you..."). | Yes, light and optional, never required. |
| **"One more round"** | No natural end: you play until you die. Every extra round pays more and risks everything. | Greed. | **Formalised as OVERTIME**: a real cash-out choice, like a crash-gambling game. |
| **Training / kiting** | Players circle a big room, herding the horde into a "train". The last zombie is often kept alive as a crawler so the team can set up for the next round. | A skill ceiling, plus small rituals the group shares. | Allowed. The Cubicle Farm loop is designed for it. The last zombie speeds up after 60 s. |

**The lesson for us.** The objective is always one simple sentence (survive the round), and everything else is
choice and greed layered on top. That is exactly what Bomb Squad lacked. In Deadline the main objective never
changes: **the clock**. The rules arrive one at a time, each with a single callout.

---

## 2. Setting pitches

| # | Name | Setting and enemies | Hook | Assets | Risk |
|---|---|---|---|---|---|
| A | **DEADLINE** (pick) | SmuckCorp Tower, floor 13, after the staff turned into zombie coworkers. | **The working day is the clock**: rounds are hours, survive 9 to 5, then ride the elevator out, or gamble on **overtime**. Office supplies are weapons; the break room holds the perks. | Kenney furniture (desks, desk chairs, monitors, fridges, microwave, toilet, coat rack, bookcases, plants), business-suit character skins, food kit (donut, soda, pizza, cake = perks and drops), holiday presents (= the mystery box). | Low. Everything we need exists. |
| B | **AFTER HOURS** | A shopping mall at midnight, with possessed mannequins (Kenney characters with a white plastic material). | Mannequins only move while the mall lights flicker. The power is the mall lights: once it's on they stay mostly frozen, but it also turns on the escalators and the food court traps. Mall-cop segway for the boss. | Characters as mannequins are easy. | Storefronts, escalators and signage all need building from boxes. The "freeze when lit" rule fights the pure-horde fun. |
| C | **FLAT-PACK** | A huge Scandinavian-style furniture warehouse. The furniture assembled itself and is hungry. | Destroyed enemies drop flat-pack panels you can **duct-tape into barricades** (the tape system already exists). Maze aisles of shelves, a showroom, a ball pit, a food court with meatballs. | The furniture kit as enemies. | Furniture enemies need custom walk animation. Tape-built barricades risk the "placing is rough" complaint from the playtest. |
| D | **SUNNY PINES** | A retirement home on bingo night, with residents possessed by expired pudding. | Enemies ride walkers and mobility scooters (we have vehicles). Grandma, wide awake, runs the mystery box ("Grandma's purse"). | Characters, vehicle code. | Tone (punching grandparents) and overlap with Grandma's Nap. Better as a later map or a special round. |

**Why A.**
- It has the clearest objective in the whole pitch list: a clock on the wall.
- It has the best fit with our assets, the funniest weapons (staple guns and fire extinguishers), and the most
  relatable comedy (coworkers).
- Overtime gives our friends a real gamble.
- It has natural crossovers: the office chair vehicle, the elevator, the hose tool for the extinguisher, and
  pies for hecklers.

Mall (B) is the best **second map** if Deadline lands. It shares every system.

---

## 3. DEADLINE: overview

- **Type:** Co-op, 1-12 players. A "main event" like Lunch Wars and Line Tower Wars, not best of 3.
- **Verb:** *hold out*. You shoot, throw, spend and revive; it's the only mode where the group defends against
  waves. Paintball's verb is shooting other people; Line Tower Wars is building a maze.
- **Win:** reach 5 PM (end of round 8). The elevator arrives, and everyone aboard when the doors close has
  **clocked out**. That counts as a win.
- **Lose:** everyone is down or benched at the same moment: **"EVERYONE GOT LAID OFF."**
- **Overtime:** whoever stays when the doors close keeps playing. The elevator comes back after every second
  round (7 PM, 9 PM, ...). There is a hard stop at **midnight** (round 16), when the building closes and whoever
  is still standing clocks out.
- **Length:** the shift is about 13 min. Each overtime round adds about 2.5-3 min. Recommended vote card tag:
  **MAIN EVENT, about 15 min**.
- **Card** (placeholders only):
  - goal: "Survive the work day: hold out until 5 PM, then get in the elevator."
  - how: "{slap} fires your weapon. {grab} picks up office junk, and {slap} throws it."
  - how: "Hits and kills earn $. Press {use} to buy doors, weapons, snacks and the Secret Santa box."
  - how: "Hold {use} on a downed coworker to revive them. Use {grab} to drag them out of danger first."
  - tip: "The elevator leaves at 5. Nobody said you had to wait for Kevin."

---

## 4. Map: SmuckCorp Tower, floor 13

About 48 x 34 m, one floor (round 4: 80 x 48 m, see below). The Cubicle Farm is double height, with a glass **atrium balcony** above it for
benched players. Windows on the outer walls are the zombies' entry points: window-washer platforms bring them up
the outside of the tower. Other entry points are ceiling vents, the stairwell door and the elevator shaft.

```
                         N  (outer glass wall; window-washer rigs hang outside)
 +--------------+--------------+--------------+--------------+
 | CORNER OFFICE| CONFERENCE   | COPY ROOM    | IT CLOSET    |
 |  box spot    |  box spot    | THE BIG      |  POWER       |
 |  golf club   |  (box start) | COPIER       |  breaker     |
 |  egg safe    |  projector   | toner wall   |  server rack |
 |      W   W   |      W       |      W       |   vent       |
 +-----[$1250]--+-----[$1000]--+-----[$1000]--+--[$1250]-----+
 |                                               (from copy) |
 |  W                CUBICLE FARM (start)                 W  |   <- 2 windows per side
 |  W   staple gun        loop around the            W     |
 |      extinguisher      cubicle islands       FIRE ALARM  |      (sprinkler trap)
 |      (atrium balcony overhead: hecklers)                  |
 +-----[$750]------------------+------------[$750]-----------+
 | BREAK ROOM   |   RECEPTION / ELEVATOR LOBBY  | RESTROOMS   |
 |  coffee      |   elevator (exfil)            |  box spot   |
 |  vending     |   PA desk mic                 |  vent       |
 |  MICROWAVE   |   SHAFT DOORS trap            |  stall      |
 |  trap, box   |   stairwell door (spawn)      |  stairs     |
 +--------------+-------------------------------+-------------+
       ^ reception opens from the Cubicle Farm with the second $750 door.
```

**Round 4 (2026-12-03, the owner: "the level itself isn't large enough"): the floor is now 80 x 48 m**, about 2x
the playable area (7 new rooms). The core above is unchanged; around it:

```
 +------------------------+-------------------------+-------------+-------------+
 | ARCHIVES   shelves,box | EXECUTIVE SUITE  boardrm| SERVER ROOM | SALES FLOOR |
 |   W        W        W  | LABEL MAKER wall, box W | racks     W | 4 cubicle   |
 +--[$1000]-+--[debris]---+-[$1500]------[$1500]---+--[$1250]----+ islands,    |
 | ACCOUNT- | CORNER      | CONFERENCE | COPY ROOM  | IT CLOSET [$1250]  HOLE    |
 | ING  W   |[debris]     |            |            |            | PUNCH wall  |
 | toner wall| OFFICE     |            |            |            | box   W  W  |
 +----------+-------------+------------+------------+------------+-------------+
   light well (outside)   |       CUBICLE FARM (start)           |  light well
 +----------+-------------+--------------------------------------+-------------+
 | HUMAN    |[$1000] BREAK|      RECEPTION / ELEVATOR | RESTROOMS [$1000]MAIL- |
 | RESOURCES| ROOM        |                           |           |  ROOM      |
 | staple gun, box       |                           |           | extinguisher|
 +----------+-------------+---------------------------+-----------+------------+
```
- **Progression (CoD):** $750 next to the Farm, $1000 a room further, $1250-1500 for the wings and the north
  band; **debris** heaps (CoD's "clear debris", same rules, a junk pile instead of a door) on 4 of the new gaps.
- **Loops to train in and several ways round:** Farm > Conference > Exec Suite > Copy Room > Farm; Corner >
  Archives > Exec; Copy > IT > Sales > Server > Exec. HR and the Mailroom are dead ends with a wall gun.
- **Why go out there:** the LABEL MAKER (a new $1200 wall rifle, the M16 spot) in the Exec Suite, second copies of
  the STAPLE GUN / HOLE PUNCH / FIRE EXTINGUISHER / toner walls, and 4 more Secret Santa spots (8 in all).
- The Copy Room, Conference Room and Corner Office lost their outer windows to the north band: a ceiling vent
  each. The Farm's 4 windows face two light wells (open drops beside it), so the spawn room still has windows.
- Tick cost: the walk grid is 80 x 52 cells (4160, was 1824); coworkers only spawn in open rooms, and the
  flow field is still one BFS at 4 Hz (deadline_scale checks the packet and cap).

**The path to the power:** Cubicle Farm, then Copy Room ($1000), then IT Closet ($1250). That's two doors, about
$2250. A four-person team can afford it by about round 3-4, the same pacing as COD.

| Room | Door | What's there | Zombie entries (active once the room is open) |
|---|---|---|---|
| **Cubicle Farm** | start | Free STAPLER for everyone. STAPLE GUN and FIRE EXTINGUISHER wall buys. Fire alarm (sprinkler trap, needs power). A loop of 6 cubicle islands for training. Lots of throwable desk junk. | 4 windows (2 on the west wall, 2 on the east) |
| **Break Room** | $750 | Coffee machine and vending machine (perks). MICROWAVE trap. Fridge (throwable, heavy). A box spot. | 1 window, 1 vent |
| **Reception / Elevator Lobby** | $750 | The **elevator** (exfil at 5 PM), the PA desk mic, the SHAFT DOORS trap, TONER GRENADES wall buy. | stairwell door, elevator shaft |
| **Restrooms** | $750 (from the Lobby) | Box spot (the box in a toilet stall is the joke). The vent shortcut. | 1 vent |
| **Copy Room** | $1000 | **THE BIG COPIER** (needs power). Paper reams to throw. | 1 window |
| **IT Closet** | $1250 (from the Copy Room) | **The POWER breaker**. Server racks. One more perk machine (SECOND MONITOR). | 1 vent |
| **Conference Room** | $1000 | The **Secret Santa box** starts here. A long table to vault over. Spinning desk chairs. | 2 windows |
| **Corner Office** | $1250 (from Conference) | GOLF CLUB wall buy. Box spot. The boss's desk safe (Easter egg). A trophy shelf. | 2 windows |

**Barricades.**
- Every window starts with 5 boards. Zombies tear them off one at a time.
- Hold {use} at a window to put boards back: +$10 per board, up to $200 per round per player.
- Physics bonus: shove a desk or a filing cabinet against a broken window and zombies have to push it out of the
  way (they shove props with a small impulse). Furniture barricades are slower for them but not a wall.
- No placing precision is needed: the boards are part of the window, so the grab complaints don't bite here.

**The power.**
- Flipping the breaker is free; the price was getting there.
- Turning it on lights the floor (warm office lights instead of the emergency red), powers the perk machines,
  the copier and the traps, and turns the elevator call panel from "OUT OF ORDER" to a countdown.
- It gets one big announcement: "THE LIGHTS ARE ON. THE COFFEE MACHINE IS ON. THE COPIER IS... WARMING UP."
- Before the power is on the floor is dark: red emergency lights, flashlights on the players' heads (cheap spot
  lights, look-lighting's area to bless).

**Static vs props.**
- Walls, cubicle partitions, big desks and the conference table are static colliders built in `build_static()`.
- About 60-80 **throwables** are real props: monitors, keyboards, staplers, potted plants, coffee pots, paper
  reams, chairs, the water-cooler jug, the fridge.
- A **supply cabinet** in each room refills thrown junk over time, so the floor never runs dry.

---

## 5. Enemies: "the coworkers"

**How they are built.**
- Kenney character models with the business skins (`character-male-b_businessMaleA`, `-male-f_businessMaleB`,
  and the casual skins).
- A grey-green tint, arms raised forward by a bone offset (no new animation files), and a slumped head.
- Glowing dot eyes (two tiny emissive spheres).
- Variety from the `models/wear/` items: glasses, a hard hat for Facilities, a ballcap for the intern.
- Scale sets the type: Intern 0.9x, Manager 1.25x, CEO 2.5x.
- Deaths make **no blood**: a coworker bursts into a poof of paperwork and coffee, and tumbles as a cosmetic
  ragdoll (see Performance).

| Type | From round | HP | Behaviour | Counter |
|---|---|---|---|---|
| **INTERN** | 1 | 1.0x | The basic shambler. Walks in rounds 1-3. From round 4 a growing share jogs, and from round 7 some sprint. Tears boards, then swipes (one hit). | Anything. |
| **REPLY-ALL** | 3 | 1.5x | Bloated, glowing, with envelopes orbiting him. When he dies or reaches you he **REPLIES ALL**: a paper blast knocks everyone within 4 m flying, friends and coworkers alike. It does no damage but sends people sprawling, maybe down the elevator shaft. | Shoot him at range. Or don't, and blame whoever popped him. |
| **IT GUY** | 4 | 1.2x | Rides a desk chair (`chairDesk`). When he can see a player he **charges in a straight line** and bowls over everyone in the way. When he hits a wall he falls off and crawls. | Sidestep, or put a desk in the way. Physics comedy. |
| **MIDDLE MANAGER** | 5 | 4x, slow | "Let's circle back." He **grabs a player** (using the player-grab mechanic) and drags them backwards toward a window. Slap or shoot him to free them (30% of his HP breaks the grab). | Teamwork. Friends decide whether to save you. |
| **TEMPS** (special round) | Fire Drill rounds | 0.5x, fast | They come in packs from every open entry at once. The sprinklers run all round, so the floor is wet and slippery. | Group up and hold a corner. The round ends with a free SUPPLY ORDER (max ammo). |
| **THE CEO** (boss) | Round 8, the 4 PM board meeting; then every even overtime round | 25x + 10x per player | Huge (2.5x), slow. **Throws desks and chairs** (real props launched at players), **stomps** (a knockback ring), and calls in 4 interns. The elevator won't come until he's down. | Everyone, everything. The kill drops the CORPORATE CARD (one free box spin for everyone). |

**One new thing at a time.**
- Each new type gets a single callout card when it first appears (title + one line), e.g. "REPLY-ALL: don't pop
  him near your friends."
- After that, nothing more is said about it.
- No round introduces more than one new rule.

**Spawning and pathing.**
- Zombies only spawn at entries of rooms that are open (the COD rule), weighted toward entries near players.
- Pathing is a **flow field** on a 1 m grid (48 x 34 = about 1600 cells). The server does a breadth-first search
  from every living player's cell 4 times a second, the same approach as Line Tower Wars' `compute_dist` grid.
  Closed doors are walls, broken windows are passable, and boarded windows are "attack this".
- Neighbouring zombies push apart with a simple separation force (24² checks per tick is nothing).
- A zombie that hasn't moved for 6 s, or is more than 30 m from every player, despawns and re-queues at a good
  entry. COD does the same quietly.

---

## 6. Weapons and our physics

**One weapon in hand**, fired with {slap}, like the paintball marker. If you {grab} a prop, {slap} throws the prop
instead and the weapon is holstered until you drop the prop. When you aren't carrying anything, {rotate} swaps
weapons, if you have a second slot (the SECOND MONITOR perk). No new buttons.

**Shots.**
- Shots reuse the paintball code path: blobs simulated on the server, with the visuals simulated by each client
  from a single broadcast at fire time (`_fx_all("_c_shot", ...)`).
- Aim assist reuses the paintball one (enemies in front, about 9°).
- Hit tests are server-side sphere checks against the zombie list.

| Item | Where | Price | What it does |
|---|---|---|---|
| **STAPLER** | everyone starts with one | free | A weak pistol, infinite slow ammo. Also what you fire while downed. |
| **STAPLE GUN** | Cubicle Farm wall | $500 (ammo $250) | Fast semi-auto staples. The workhorse. |
| **FIRE EXTINGUISHER** | Cubicle Farm wall | $750 (refill $300) | The hose tool reused. A cone of foam that **pushes** zombies back (and friends) and leaves slippery foam. Low damage, huge crowd control. |
| **TONER GRENADES** | Reception wall | $250 for 3 | Thrown with the normal throw arc. An ink blast: damage + knockback, and a black cloud that confuses zombies. |
| **GOLF CLUB** | Corner Office wall | $1500 | Replaces the slap: melee does 5x damage and launches coworkers. Kills with it pay $130. |
| **Thrown junk** | everywhere | free | Damage = mass x speed. A stapler tickles, a monitor stuns, the **water-cooler jug** bowls over a line, and the **fridge** (two people carry it) flattens anything. Thrown-prop kills pay $100, more than a gun kill, to push the physics comedy. |
| **Desk chair** | everywhere | free | Grab it and run: a battering ram. Let go to send it rolling into a crowd. |

### The SECRET SANTA box (the mystery box)

- It's a wrapped present (`holiday/present-a-cube`, with a team-coloured bow) that costs **$950**.
- When opened it spins through item icons for 4 s and settles on one.
- Take it with {use} within 8 s. After that, anyone can take it: **"RE-GIFTED"**. That's on purpose; friends will
  steal each other's rolls.
- After 6-10 uses, the box spits out a sticky note reading "OUT OF OFFICE" instead of an item, refunds the money,
  floats up through a ceiling tile and reappears at another box spot.

| Roll | Weight | What it does |
|---|---|---|
| **T-SHIRT CANNON** | common | Fires rolled shirts with big knockback. Bowls lines of interns. |
| **THE FAX MACHINE** | common | A heavy throwable that **comes back to you** like a boomerang (it "faxes itself home"). |
| **BIRTHDAY CAKE** | common | Throw it: every coworker within 12 m stops to eat it for 6 s, then it explodes in frosting. Our decoy grenade. |
| **SPEAKERPHONE** | uncommon | Hold {slap}: a sonic cone knocks back everything in front of you. **While you hold it, your voice goes to the whole floor with a megaphone effect** (see Voice). |
| **LASER POINTER** | uncommon | Coworkers within the beam's end chase the red dot for as long as you hold it. Walk them into the shaft. |
| **PAPER SHREDDER** | rare | A spinning, held tool: zombies touching it get shredded. It overheats after 8 s. |
| **THE COFFEE CANNON** | rare (wonder weapon) | Our "ray gun": scalding splash, big damage, about 20 shots. |
| **PARTICIPATION TROPHY** | joke, common-ish | Does nothing. When thrown, it does 1 damage and shouts "YOU TRIED". Gets everyone laughing. |

### THE BIG COPIER (Pack-a-Punch)

- It's in the Copy Room, needs power, and costs **$3000**.
- Put your weapon in and it copies for 5 s, then you get back an upgraded "COPY": white and slightly jagged,
  with double damage, more ammo and a twist:

| Weapon | Its COPY |
|---|---|
| STAPLE GUN | DOUBLE-SIDED STAPLER (2 staples per shot) |
| FIRE EXTINGUISHER | FOAM PARTY (the foam sticks zombies in place) |
| T-SHIRT CANNON | XXL (pierces) |
| BIRTHDAY CAKE | TIERED CAKE (3 explosions) |
| COFFEE CANNON | DECAF... no, QUAD ESPRESSO |

- **The jam:** 10% of the time the copier jams ("PC LOAD... something"). Two people slap it 3 times and it spits
  your weapon back upgraded, plus paper everywhere. It's never a loss, only a delay and a laugh.

### Power-up drops

About 2% of kills drop one, at most one per 30 s. Each gets a single big icon and one line, no spam.

| Drop | Model | Effect |
|---|---|---|
| **SUPPLY ORDER** | pizza box | Full ammo for everyone. |
| **CASUAL FRIDAY** | ballcap | Double $ for 30 s. |
| **PINK SLIP** | paper | One-hit kills for 30 s ("YOU'RE ALL FIRED"). |
| **ALL-HANDS MEETING** | coffee mug | Every coworker on the floor drops dead (+$400 each player). |
| **FACILITIES** | hard hat | Every window fully reboarded (+$200). |

### Traps (need power, $1000, 25 s active, 60 s cooldown)

| Trap | Where | What it does | Blame |
|---|---|---|---|
| **FIRE ALARM** (sprinklers) | Cubicle Farm | Sprinklers soak the floor: everyone slides, coworkers fall and slide, and damage-over-time applies to the soaked. | Friends slide into the horde. |
| **MICROWAVED FISH** | Break Room | A stink cloud in the doorway that damages coworkers. Players inside it gag (slowed). | "Who microwaved fish." |
| **SHAFT DOORS** | Reception | The elevator doors open on an empty shaft for 25 s. Anything shoved in drops: coworkers die, players go down (and respawn in the lobby, see Downs). | Slap, chair, Reply-All. Prime blame. |

- Trap kills pay whoever bought the trap.
- Friends knocked down by a trap count toward that player's shame award.

---

## 7. The money ($)

In-game dollars only. They never turn into Smuckbucks, so the economies stay separate. Everyone starts at $500.

| Earn | $ |
|---|---|
| Hit | +10 |
| Kill (gun) | +60 |
| Kill (thrown prop, desk chair) | +100 |
| Kill (slap, golf club) | +130 |
| Board repaired | +10 (cap $200 per round) |
| Revive a coworker | +50 |
| ALL-HANDS / FACILITIES drop | +400 / +200 to everyone |
| CEO kill | +1000 to everyone alive |

| Spend | $ |
|---|---|
| Doors | 750 / 1000 / 1250 |
| Wall weapons | 250-1500 (ammo about half price) |
| Secret Santa box | 950 |
| Perks | 500-4000 |
| Big Copier | 3000 |
| Trap | 1000 |
| Going down | lose 10% of your $ |

- **Chip-in doors** (our addition): hold {use} at a door to add $250 at a time; the door opens when the total is
  in. That's co-op, and it gives a little blame: "I put in 750 and you put in 250."
- No other transfers.
- **Late joiners** arrive at the next round start as "THE NEW HIRE" with $500 + $150 per round played.

**Pacing check.** Four players earn about $1500-2500 each by round 4 (compare COD), enough for the power (one or
two chip-ins), one perk each and a box spin. The Copier comes into reach around round 6-7, ready for the CEO at 4 PM.

---

## 8. Perks: break-room snacks

- You can see them: each perk shows on your character as a wearable.
- The donut uses the existing `wear/donut` item; the others are small food-kit props on the shoulder or hat.
  look-characters owns the bone mounting.
- **Max 4 perks.** All are **lost when you go down** (the COD rule: there's something to lose).
- They're bought at the Break Room coffee machine and vending machine, plus one machine in the IT Closet. All
  need power, except ENERGY DRINK in solo.

| Perk | Model | Price | Effect |
|---|---|---|---|
| **DONUT** | donut | $2500 | Take 5 hits instead of 3 before going down. |
| **ESPRESSO** | coffee | $2000 | +30% sprint speed and +30% fire rate. |
| **ENERGY DRINK** | soda can | $1500 ($500 solo) | Revive others twice as fast. **Solo:** you revive yourself when you go down, 3 times per match. |
| **OFFICE BURRITO** | burger | $2000 | When you go down or land a big fall, you let out a stink blast that knocks back every coworker within 5 m. |
| **SECOND MONITOR** | monitor | $4000, IT Closet | A second weapon slot; {rotate} swaps. |

---

## 9. Downs and revives

- **Health:** 3 hits (5 with DONUT). Your health refills after 4 s without being hit. The screen edge goes red at
  the last hit.
- **Going down = OUT COLD.**
  - You fall over (a ragdoll: the existing knocked state, held), then crawl slowly with {move} and can fire the
    STAPLER with {slap}.
  - A ring around your name counts down **30 s** to bleed out.
  - Coworkers walk past downed players: they only attack the standing.
  - Your voice range grows (see Voice), so you can yell for help.
- **Revive:** hold {use} within 1.5 m for 4 s (2 s with ENERGY DRINK). Getting hit interrupts it, and the revive
  bar is shown to both players. The revived player stands up at 1 hit of health.
- **Drag:** {grab} a downed friend and drag or carry them (the player-grab mechanic already exists). Pull them out
  of a horde, revive them behind a desk... or throw them into the shaft (it's on the results screen).
- **Bleed out = BENCHED.**
  - You go to the **atrium balcony** above the Cubicle Farm as a heckler with pies (the existing `stock_pies`).
  - Pies knock coworkers over (a bit of help) and splat friends (no damage, just knockdown: comedy, not grief).
  - At the next round start you're back in the Reception lobby with a STAPLER and your remaining $, and no perks.
  - Nobody sits out more than about a round. That's DESIGN.md rule 4: out players stay in.
- **The shaft** is the exception: falling in is an instant down (you're dropped back in the lobby, OUT COLD,
  with 30 s for someone to revive you).
- **Game over:** at any moment when no player is standing (everyone is out cold or benched), it's
  "EVERYONE GOT LAID OFF". Show the round reached, then the results.

---

## 10. Rounds and scaling (1-12 players)

Round `r` is the hour: round 1 = 9 AM, round 4 = 12 PM, round 8 = 4 PM, and 5 PM is clock-out.

- **Coworkers per round:** `count(r, n) = round((4 + 3r) * pm(n))`, where `pm(n) = 0.6 + 0.3n`
  (so 1 player = 0.9x, 4 players = 1.8x, 12 players = 4.2x).
- **Alive at once:** `min(24, 6 + 2n)`. Twenty-four is COD's cap and our budget too (see Performance). The rest
  queue and trickle in as others die.
- **HP:** `100 + 60*(r-1)` up to round 8 (520), then x1.12 per overtime round. A staple does 25 (a COPY does 50).
- **Speed mix:**
  - rounds 1-3: walk;
  - round 4: 25% jog;
  - round 6: 50% jog;
  - round 7+: 15% sprint, growing to 50% at round 12.
- **Last-zombie rule:** if the round's last coworker is alive after 60 s, it turns sprinter and heads for the
  nearest player. Crawler setups stay possible but short.
- **Between rounds:** 8 s break. The clock chimes ("10:00 AM") and the next wave begins.

| Round | Time | New thing (one callout) | n=1 | n=4 | n=12 |
|---|---|---|---|---|---|
| 1 | 9 AM | Interns (the basics) | 6 | 13 | 29 |
| 2 | 10 AM | (none) | 9 | 18 | 42 |
| 3 | 11 AM | **REPLY-ALL** | 12 | 23 | 55 |
| 4 | 12 PM | **IT GUY**; "MADE IT TO LUNCH" award | 14 | 29 | 67 |
| 5 | 1 PM | **FIRE DRILL** (Temps, special round) | 10 temps | 20 | 48 |
| 6 | 2 PM | **MIDDLE MANAGER** | 20 | 40 | 92 |
| 7 | 3 PM | sprinters appear | 23 | 45 | 105 |
| 8 | 4 PM | **THE CEO** (board meeting) + escort | boss + 12 | boss + 25 | boss + 60 |
| exfil | 5 PM | **ELEVATOR** (60 s, a horde floods in) | endless trickle | | |
| 9+ | 6 PM... | overtime: all types, x1.12 HP, a Fire Drill at round 9 and 13, the CEO again at 10, 12, 14 | | | |

**Round length estimate (4 players):** round 1 about 40 s, round 4 about 80 s, round 8 about 2.5 min. With the
breaks, 9 AM to 5 PM takes **about 13 min**. Each overtime round takes about 2.5-3 min.

---

## 11. How a session ends: clock-out and overtime

**5 PM: the elevator arrives in Reception.**
- Big callout: "5:00 PM. THE ELEVATOR IS HERE. CLOCK OUT."
- A ring on the floor of the elevator cab and a 60 s countdown over its doors.
- A horde keeps flooding in from every entry: the COD exfil feel.

**When the doors close:**
- Everyone inside **clocks out**: a win. Those riders now ride down to the lobby "security office": they watch the
  stayers on the security cameras (spectator view) and can still talk to everyone (see Voice).
- If at least one player stayed out of the cab, **OVERTIME** begins for them. Each player chooses alone. It's a
  crash-gambling decision made with your body: stand in the cab or don't.
- The elevator comes back at the end of **every second overtime round** (7 PM, 9 PM, 11 PM). Each ride out banks
  more pay (below).
- If the overtime crew wipes, they lose the clock-out win. They keep their awards, but not "CLOCKED OUT".
- At **midnight** (after round 16) the building closes. Anyone still standing auto-clocks out with the
  "WORKAHOLIC" award.

**If nobody gets in at 5 PM**, the whole team is in overtime. That's a legitimate gamble too.

**Match flow fit.**
- One match is one shift. There are no rounds of best-of-3: it's a single long game like Lunch Wars.
- Results show the time reached ("Made it to 9 PM"), who clocked out when, and the blame lines.
- Then it's back to the lobby.
- The existing end-match vote (`ask_end_match`) still works for groups who want out early.

---

## 12. Smuckbucks payout (no wallet change needed)

The engine pays +10 for playing and then per award: win +30, fame +15, shame +20. Deadline pays through awards
only, so `Wallet.earnings` stays untouched.

| Award | Kind | Who |
|---|---|---|
| **CLOCKED OUT** | win (+30) | Rode an elevator out (or stood at midnight). |
| **MADE IT TO LUNCH** | fame (+15) | Everyone alive or benched at 12 PM. Pays the team even on a bad run. |
| **OVERTIME** | fame (+15) each | Per overtime elevator ridden (7 PM rider = 1, 9 PM = 2, 11 PM = 3). |
| **EMPLOYEE OF THE MONTH** | fame | Most kills. |
| **TEAM PLAYER** | fame | Most revives. |
| **HIGH ROLLER** | fame | Most Secret Santa spins. |
| **THE PROMOTION** | fame | Everyone, when the Easter egg is finished. |
| **FIRED** | shame (+20) | Most times down. |
| **REPLY ALL** | shame | Most friends knocked down by your traps, throws or Reply-All pops. |
| **LEFT BEHIND** | shame | Alive at 5 PM but not in the cab, and then wiped in overtime. |
| **WORKAHOLIC** | shame | The last one standing in overtime, or at midnight. |

**Typical payout:**
- A 4-player team that clocks out at 5 PM: 10 + 30 + 15 (lunch) + maybe one more award = **55-70**.
- A 7 PM overtime rider gets +15 more; a midnight hero about 115.
- A wipe at 2 PM pays 10 + 15 + awards (about 25-45).
- That's in line with two or three quick games for the same time. It's fair, and greed is rewarded only a little.

---

## 13. HUD and prompts

All text uses placeholders ({use}, {slap}, {grab}, {rotate}...), never key names.

| Where | What |
|---|---|
| **Top centre** | A big wall-clock style line: "11:00 AM · ROUND 3", and under it "14 coworkers left" (small). In overtime: "OVERTIME · 8 PM". At 5 PM: "ELEVATOR: 0:42". |
| **Top left** | The team list: name, $, perk icons, and a red OUT COLD ring with a countdown. Benched players are greyed with "(balcony)". |
| **Bottom right** | Weapon name + ammo: "STAPLE GUN 18 / 96". |
| **Near the crosshair, only for you** | "+$60". Gains within 0.5 s merge into one number; it fades in 0.8 s. **Not** shown for other players. That respects the "spammy popups" note. |
| **World markers** | A downed friend gets a red bobbing icon visible through walls (no text). The box gets a soft beam (where is it?). After the power, small lit icons show on the perk machines. |
| **Announcements** | Only: each round start (one line), a new enemy type (once, with a one-line tip), the power, a power-up drop, the CEO, the elevator, game over. At most one big announcement every 4 s; the others queue. |

**Prompts** (`prompt_for(p)`, nearest wins):
- "{use} Open door: $1000" / "{use} Chip in $250 (750 / 1000)"
- "{use} Buy STAPLE GUN: $500" / "{use} Ammo: $250"
- "Hold {use} Fix window (+$10)"
- "Hold {use} Revive Jess" / "{grab} Drag Jess"
- "{use} Secret Santa: $950" / "{use} Take T-SHIRT CANNON" / "{use} Take it (re-gift!)"
- "{use} Copy your STAPLE GUN: $3000" / "{slap} Unjam the copier"
- "{use} Flip the breaker"
- "{use} FIRE ALARM: $1000" (or "Needs power" / "Cooling down 0:40")
- "{use} Speak on the PA"
- "{rotate} Swap to EXTINGUISHER"
- When you can't afford something: "{use} Open door: $1000 (need $240 more)". It's never silent.

---

## 14. Proximity voice and voice effects

Proximity voice (28 m) is half the horror-comedy here. The floor is 48 m long, so a friend two rooms away can't
hear you yell "I'M DOWN", and that's the point.

| Feature | How | Needs |
|---|---|---|
| **Yelling for help** | Out-cold players are heard to **40 m** instead of 28 m. | A small core hook: `mode.voice_range(pid)` in `voice.gd` (the relay already checks distance). Ask the orchestrator. |
| **The PA system** | The Reception desk mic: {use} to talk to **the whole floor**, flat, with a "PA" effect (band-pass + slight echo). The voice session's effects would make this land. Max 10 s per use. | `mode.voice_route(pid)` to force "everyone"; a voice effect id. |
| **SPEAKERPHONE** (box item) | While you hold it your voice goes to everyone with a megaphone effect. | Same hooks. |
| **Balcony hecklers** | Benched players sound slightly "on hold": muffled, with a little reverb. They're still proximity-based from the balcony, which overlooks the Cubicle Farm. | A voice effect id. |
| **Security office** | Clocked-out players hear everyone flat, and are heard by the stayers through a "walkie" effect ("go left, GO LEFT"). | Route + effect. |
| **Coworker groans** | Positional groans and glass knocks at windows tell you where a wave is coming from. | `audio/` events (no voice). |

- **Fallback if voice effects aren't ready:** all routes still work without effects (plain flat voice), so
  nothing blocks on the voice session.
- **Recommended: no "noise attracts zombies".** It punishes open-mic players unevenly, and it's a privacy
  smell (the mic deciding gameplay).

---

## 15. Bots

Bots fill nothing automatically: it's co-op, and the scaling covers small groups. They exist for Watch Bots, the
labs, and anyone who asks for "add bots" in the future. `bot_input(pid, t)`, priority order:

1. **Revive** a downed friend within 12 m when no coworker is within 3 m of them.
2. **Fight:** aim at the nearest visible coworker within 18 m (the aim assist does the rest), and fire. If a
   Manager is dragging a friend, target him.
3. **Repair** the nearest broken window in their room when no coworker is within 8 m.
4. **Spend**, in this order:
   - the next door on the path to power (chip-in when $ > 500);
   - STAPLE GUN;
   - the breaker;
   - DONUT;
   - ENERGY DRINK;
   - the box (only when $ > 2500, so they don't starve);
   - the Copier after round 6.
5. **Exfil:** always get in the elevator at 5 PM, except one "workaholic" bot per match (30% chance) that stays,
   for watch-bot drama.
6. **Hang out:** stand in the room's centre and drift toward other players. The Cubicle Farm loop gives them a
   kiting path.

Bots never use traps, except the FIRE ALARM when 8+ coworkers are in the Cubicle Farm. They also never throw
friends into the shaft.

---

## 16. Performance: coworkers vs the 32-entity snapshot chunks

**What the engine does today (`scripts/game.gd`).**
- Every `net_sync` entity that moved is sent 30 times a second, in chunks of **32 entities per packet**
  (36 bytes each, under the 1392-byte MTU).
- Everything is re-sent once a second.
- One chunk is about 1.2 KB, so it costs about **35 KB/s per client**.

**If coworkers were entities:**
- 24 coworkers + 12 players + about 15 flying props = 51 entities, so 2 chunks.
- That's about 70 KB/s per client, or **about 6.7 Mbit/s of upload at 12 players**, before voice (up to about
  2.3 Mbit/s).
- Too much for a home connection, and every coworker would also be a full Jolt rigid body.

**Recommended: coworkers are data, the Line Tower Wars way (`_send_creeps`).**
- The server keeps a dictionary per coworker and moves it kinematically on the flow field, with ground snap. A
  separation force keeps them apart, and a knockback velocity plus a stagger timer makes hits feel physical.
- 15 times a second it sends one packed byte array: **12 bytes per coworker**:

  | Bytes | Field |
  |---|---|
  | 2 | id |
  | 1 | type |
  | 2 + 2 + 2 | x, y, z (s16 cm) |
  | 1 | yaw |
  | 1 | hp |
  | 1 | state: walk / jog / sprint / attack / stagger / climb / grab / dead |

- 24 x 12 = 288 B + header, so about **4.5 KB/s per client** (about 0.4 Mbit/s total at 12 players). Every peer
  interpolates and animates its own copies.
- Snapshot entities stay at players + flying props: **about 1 chunk**.
- The furniture at rest costs nothing between the full refreshes. Keep it to 80 or fewer throwables: the full
  refresh sends every synced entity, so about 3 extra chunks once a second is fine.

**Physics comedy without rigid bodies.**
- **Hits:** server sphere checks against coworker positions. That covers paintball-style blobs, thrown props
  faster than 4 m/s (checked only while they fly), slaps and extinguisher cones.
- **Knockback:** the server adds velocity to the coworker's data. It slides, staggers, and can be shoved off the
  shaft edge or into another coworker (a domino stagger).
- **Deaths:** each client spawns a **cosmetic ragdoll** (a pose plus a simple tumble, or a short-lived local rigid
  body) flung along the hit direction, then poofs it into paper after 3 s. At most 12 at once, local only, never
  synced. It's the cheapest way to get "I hit him with a fridge and he flew across the room".
- **Coworkers touching props:** the server applies a small impulse to props within 0.6 m of a walking coworker.
  That covers furniture barricades and knocking over a monitor tower.
- **Coworkers vs players:** the attack is a mode-side hit (with `p.knock(0.4)`). A Manager grab uses the
  existing hold logic, with the coworker as the "holder" (a server-only position lock toward the window).

**Server CPU:**
- The flow field is a breadth-first search over about 1600 cells, 4 times a second.
- 24 coworkers' worth of separation, hit and prop checks per tick.
- Both are trivial next to Jolt.
- Clients draw 24 skinned Kenney characters from one shared mesh per type. Low risk; look-characters should
  confirm the cost of animated skeletons on low-end PCs.

---

## 17. Labs

| Lab | Proves |
|---|---|
| `deadline_path` | With each set of doors open, coworkers spawned at every active entry reach a dummy player in every open room within 25 s. Closed doors stop them. None stays stuck longer than 6 s (stuck ones re-queue). Boarded windows get attacked, not walked through. |
| `deadline_scale` | Rounds 1-10 run with scripted bots at n = 1, 4 and 12. Checks: coworker counts match the formula; never more than 24 alive; the coworker packet is 400 B or less; snapshot chunks per tick average 1.5 or less. Prints KB/s per client. |
| `deadline_down` | 3 hits put a player down. The downed player crawls and fires. A teammate holding {use} for 4 s revives them (2 s with ENERGY DRINK). A hit interrupts the revive. 30 s bleeds out to the balcony. They're back at the next round start. Everyone down = game over. A solo ENERGY DRINK self-revives 3 times. |
| `deadline_shift` | 4 bots play a full shift: power by round 5, at least one box spin by round 4, a Copier use by round 8, the CEO killed, and the elevator taken at 5 PM. Payout awards are correct (CLOCKED OUT, MADE IT TO LUNCH). With a forced workaholic bot: the overtime flow, the elevator at 7 PM, and an overtime wipe that doesn't pay CLOCKED OUT. |

Later, small ones: `deadline_box` (the roll weights; the box moves after 6-10 uses; re-gift after 8 s) and
`deadline_trap` (shaft kills and blame credit).

---

## 18. Milestone build plan

The mode is a **core mode** (`scripts/modes/deadline.gd`), like Lunch Wars and LTW, not a `games/` add-on: the
add-on kit requires best of 3 and short rounds. The orchestrator registers it in `MODES` and adds the lobby pad.

| Milestone | Contents | Playtest question |
|---|---|---|
| **M0: the loop** (about 1 day) | The Cubicle Farm only, 4 windows with boards, interns as data (flow field, packet, client visuals, cosmetic death ragdoll), the STAPLER and STAPLE GUN (paintball code), $, rounds 1-6 scaling, downs/revives/bleed-out/balcony, game over. Labs `deadline_down` and a first `deadline_scale`. | Is shooting and fixing windows with friends fun for 5 minutes? Does it feel like COD zombies? |
| **M1: the floor** | All 8 rooms and doors (with chip-in), multi-room flow field, wall buys (EXTINGUISHER via the hose tool, TONER, GOLF CLUB), power, the 5 perks as wearables, HUD and prompts, throwable junk + supply cabinets. Lab `deadline_path`. | Do people understand "get to the power"? Is the money pacing right? |
| **M2: the gamble** | The Secret Santa box (all rolls), the Big Copier, the 5 power-ups, the 3 traps, Reply-All, IT Guy, Manager, the Fire Drill round. | Does the box get the gambling cheers? Do the traps produce blame? |
| **M3: the shift** | The clock and 9-5 rounds, the CEO, the 5 PM elevator exfil, overtime, midnight, the award payout, the results screen, bots. Lab `deadline_shift`. Watch-bots support. | Does the overtime choice create tension? Is about 13 min the right length? |
| **M4: the polish** | Voice hooks (yelling range, PA, speakerphone, effects), the Easter egg, the "MADE IT TO LUNCH" callouts, the art pass (lighting before/after power), sounds, the how-to-play card, the vote card picture. | Did anyone find the egg without being told? |

**Easter egg (M4), light and optional:**
- Find 3 keycards, dropped by Middle Managers (1 in 3 chance each) and glowing.
- Put them into the Corner Office safe. Then defend the IT Closet's "data upload" for 45 s (stand in the ring).
- Reward: everyone gets every perk free until they next go down, plus a GOLDEN STAPLER (a COPY-tier pistol)
  and the "THE PROMOTION" award.
- Side secret: slap the 3 hidden desk radios, and every coworker dances to elevator music for 10 s.
- The only hint is a sticky note on the boss's desk. The HUD never nags about it.

---

## 19. Risks and open questions (with my recommended answer)

1. **Core mode or `games/` add-on?** Core mode (`scripts/modes/deadline.gd`). The add-on rules (best of 3, short
   rounds, no engine hooks) don't fit a 13-25 minute survival game. The orchestrator owns the lobby pad and the
   `MODES` entry.
2. **Coworkers as entities or data?** Data (the LTW model), with client cosmetic death ragdolls. That keeps us
   at about 1 snapshot chunk, against about 2 chunks plus 24 rigid bodies. Physics comedy comes from data
   knockback, cosmetic ragdolls and real thrown props.
3. **Unclear objective (the Bomb Squad lesson)?** The clock is the objective, always on screen. Each new rule
   gets one callout, at most one new rule per round. The Easter egg is hidden, not a second objective.
4. **Friendly fire?** No damage between players, but full knockback (extinguisher, throws, pies, Reply-All,
   traps, the shaft). Blame goes to the awards.
5. **Too long?** The shift is about 13 min, overtime is opt-in per player, midnight is a hard stop, and the
   end-match vote still works. If playtests say it drags, cut to **10 AM-4 PM** (6 rounds + boss).
6. **12 players overcrowding one room early?** The alive cap of 18-24 plus 4 windows can feel thin. Open the
   Break Room and Reception doors for free at 9+ players (more entries and space), and raise the rounds 1-2
   counts by the `pm(n)` factor.
7. **Solo / 2 players too hard?** `pm(1) = 0.9` and an alive cap of 8, a $500 ENERGY DRINK self-revive, and
   bots never auto-fill. Tune with `deadline_scale` at n=1.
8. **One weapon slot vs COD's two?** One, plus SECOND MONITOR, with {rotate} to swap. That's simpler on a pad and
   needs no new button.
9. **Controller aim?** The paintball aim assist (9°), plus a slightly bigger hit radius on coworkers (0.45 m).
10. **Late joiners?** They arrive at the next round start as THE NEW HIRE with $500 + $150 per round played. They
    never join mid-round.
11. **Hecklers griefing from the balcony?** Pies can't down players: knockdown only, 1 pie per 2 s. Their pies
    also topple coworkers, so the nice play exists too.
12. **"Office zombies" tone?** No blood. Coworkers burst into paperwork and coffee, the jokes are about office
    life, and our friends' names never appear on enemies. Zombie skins are generic Kenney characters, never
    player looks.
13. **Voice hooks touch `voice.gd` (core).** Ask the orchestrator for `mode.voice_range(pid)` and
    `mode.voice_route(pid)` (two small hooks). Everything else works without them. Effects come from the
    voice-effects session when ready; fall back to plain voice.
14. **Audio for an add-on?** Not an issue for a core mode (`audio/<event>/` works). Noted only because the
    sibling Grandma's Nap design found that add-on `.ogg` files aren't loaded.
15. **Rest props in the full refresh?** Keep throwables at 80 or fewer and the big furniture static. Supply
    cabinets respawn junk instead of leaving hundreds of props lying around. Broken props despawn after 20 s.
16. **Second map later?** AFTER HOURS (the mall) on the same systems: a new `build_static`, enemy skins and
    trap set. Pitch it after M3 if Deadline is a hit.
17. **Should in-game $ ever turn into Smuckbucks?** No. Award-based payout only, so the shop economy doesn't
    inflate and `wallet.gd` stays untouched.

---

## Decisions made (overnight, on the user's behalf)

- Picked the **office** setting (DEADLINE) over mall, warehouse and retirement home.
- **9-to-5 shift + elevator clock-out + per-player overtime gamble**, with a midnight cap. One match is one
  shift.
- Coworkers are **network data, not entities**; the alive cap is 24.
- **Core mode**, not an add-on game.
- Payout through **awards only**: no wallet change.

---

## Phone pitch (5 lines)

**DEADLINE:** co-op zombie survival on floor 13 of SmuckCorp Tower, where your coworkers have turned.
Every round is an hour of the work day. Hold out from 9 to 5 with staple guns, fire extinguishers and thrown monitors.
Spend your hit money on doors, break-room snack perks, the Secret Santa mystery box and the Big Copier upgrade.
Drag your downed friends to safety (or into the elevator shaft) and revive them before they get sent home.
At 5 PM the elevator comes: clock out and get paid, or stay for overtime and gamble it all on one more round.

---

## CoD Zombies parity (2026-12-03)

The owner's direction: mechanics and design as close to Call of Duty Zombies as possible; names, characters, art,
map, weapons and perks stay original and office-themed. What the built game (v0.11.0) did against each CoD rule,
and what changes. **Built** = in this pass; **kept** = ours already matches (or is a deliberate office twist).

| CoD mechanic | Ours before | Change |
|---|---|---|
| Endless rounds; you play until everyone is down | 9-5 shift, elevator at 5 PM and every 2nd overtime round, hard stop at midnight (round 16) | **Built:** no midnight stop. The clock keeps going (1 AM, 2 AM... DAY 2). The elevator stays as the optional cash-out every 2nd round after 5 PM; the run ends when everyone is down or every person (not bot) has clocked out. WORKAHOLIC is now passing midnight standing. |
| Horde size and HP scale per round; max 24 alive | (4+3r) x players, HP linear to r8 then x1.12; cap 24 | Kept (same shape as CoD's curve). **Built:** the spawn delay shrinks 5% a round like CoD's. |
| Round-change cue: the chalk tally in the corner, a sting | a big "11:00 AM · ROUND 3" banner + a top line with the clock and coworkers left | **Built:** a CoD-style red tally (strokes to 5, numerals after) in the bottom-left corner that flashes and redraws at each round change, the hour under it; the sting plays at round start and end; no "left" counter (CoD has none). |
| Points: +10 a hit, 50 body kill, 100 headshot, 130 melee | +10 hit, 60 gun kill, 100 thrown, 130 melee; no headshots | **Built:** headshots (the crosshair's camera ray through the head: 2x damage, +100 kill), body kills +50. Thrown-junk kills keep +100 (our physics twist). |
| Points per barrier plank, capped per round | +$10 a board, $200 cap | Kept. |
| Barriers: zombies tear planks, then climb in | 5 boards, tear, climb | Kept. |
| Two weapon slots; magazine + reserve; reload | ONE slot (2 with SECOND MONITOR), one ammo pool, no reload, infinite stapler, empty box guns thrown away | **Built:** 2 slots (STAPLER + one), {rotate} swaps; every gun has a magazine and a reserve; {reload} reloads (auto on empty); the STAPLER has finite ammo (CoD's start pistol); empty guns stay in your hands until refilled. |
| Wall buys + cheaper ammo from the same wall | yes (ammo about half) | Kept. **Built:** ammo for an upgraded (COPY) wall gun costs more ($1500), like CoD's 4500. |
| Mystery box: random gun, take it or leave it, teddy bear moves it after some uses | Secret Santa (8 joke weapons), OUT OF OFFICE moves it after 6-10 uses, RE-GIFT after 8 s | Kept the box. **Built:** it never offers a gun you already hold; real "guns" join the pool (the HOLE PUNCH shotgun, the RUBBER BAND GATLING LMG) plus the wall guns. |
| Perk machines (Juggernog, Speed Cola, Quick Revive, Double Tap, Stamin-Up, PhD, Mule Kick), limit 4, all lost on down | 5 snacks; ESPRESSO was fire rate + sprint; no reload perk; SECOND MONITOR = the 2nd slot | **Built:** 7 snacks: DONUT (5 hits), ESPRESSO (fire rate), ENERGY DRINK (revive / solo self-revive), DRIVE-THRU FRIES (2x reload, new, Restrooms), SUGAR RUSH (sprint, new, Conference Room), OFFICE BURRITO (stink blast when downed and when you reload an empty mag), SECOND MONITOR (a 3rd slot). Limit 4, all lost on down (and the 3rd gun with SECOND MONITOR). HUD perk icons. |
| Pack-a-Punch: needs power, doubles damage/ammo, take it from the machine | THE BIG COPIER (power, $3000, 2x dmg/ammo, jams), the copy went straight to your hands | **Built:** the COPY waits in the tray: press TAKE within 15 s or it's shredded. |
| Power switch turns on machines | the breaker in the IT Closet | Kept. |
| Buyable doors/debris open the map | 7 doors, chip-in $250 | Kept (chip-in is our co-op twist). |
| Power-ups (Max Ammo, Insta-Kill, Double Points, Nuke, Carpenter, Fire Sale), timers, a cap per round | 5 drops, 2% a kill, one per 30 s | **Built:** CoD's cap of 4 a round instead of the 30 s gap, blinking before they vanish, BUDGET SURPLUS (Fire Sale: the box costs $10 for 30 s), active timers as HUD icons. |
| Special rounds (dogs) every few rounds, ending in a Max Ammo | FIRE DRILL at 5, 9, 13 | **Built:** every 4 rounds forever (5, 9, 13, 17...); the last temp drops a SUPPLY ORDER on the floor. |
| Last stand: pistol, crawl, bleed out, revive, spectate until next round | down: crawl + infinite stapler, 30 s, revive 4 s, bench on the balcony (pies) | **Built:** last stand fires YOUR stapler with its ammo (a fresh mag; a loaner if you swapped it out). Kept the balcony (spectating + heckling is our twist). |
| Traps cost points, need power | 3 traps, $1000 | Kept. |
| Enemies climb in through windows, then path to you | yes (flow field) | Kept. |
| Easter egg | keycards -> safe -> upload -> THE PROMOTION | Kept. |
| Co-op squad of 4 | bots only in labs | **Built:** filler bots top the team up to 4; a person who joins takes a bot's place at the next round. Bots reload, swap, take box rolls, buy the new perks, collect power-ups, take their copy, and ride the elevator only when no person is staying. |

**Not copied on purpose:** points into Smuckbucks (awards only, as before), friendly fire (knockback only), the
balcony instead of a spectator camera, chip-in doors, junk throwing, REPLY-ALL / IT GUY / MIDDLE MANAGER / CEO
(our special enemies stay).

**Still different from CoD (left for later):**
- ~~No aim-down-sights~~, ~~TONER GRENADES take a gun slot~~, ~~no crawlers~~: done in round 3 (games/deadline/COD_PARITY.md):
  LMB fires / RMB aims (LT on a pad), toner on its own key (V / G, LB), blasts make CRAWLERS.
- ~~BUDGET SURPLUS doesn't put a box at every spot; coworkers can't swipe through boards~~: done in round 2.
- No tactical grenades (CoD's monkey bomb is our BIRTHDAY CAKE, still a box gun in a slot); no prone / dolphin dive.
- Late-round health: ours is 100 + 60 a round to round 8, then x1.12 a round; CoD's is 150 + 100 a round to round 9,
  then x1.1. Against round 1 that's about 20x at round 20 either way, and 63x (ours) vs 47x at round 30: close
  enough that it was left alone (a squad of bots falls in rounds 10-20 anyway, the owner's target).
- Lab coverage: `deadline_cod` (the rules above), `deadline_hud` (a screenshot scene, `--lab=deadline_hud`, never reports).

## Playtest fixes, 2026-12-06 (owner, live v0.25.1 with real players)

- **Taking the box gun / the Augmentor's upgrade:** the only pressable target was the small button low on the
  machine; people aimed at the floating gun and their click fired instead. While a gun waits for you, a
  pick-only volume round the crate and the floating gun (the copier's front and tray) is that machine's
  button: aim anywhere at it, LMB or E. A jam clears with three presses on START (people can't slap in Deadline).
- **Rebuilding:** hold E at a window (no aiming), or hold LMB / E on FIX (a held LMB never reached the server
  before). Per board: hammer sound, the plank swings home, dust, +$10 in the world, a small camera kick; the
  missing boards glow while you're in reach.
- **Shooting (people):** the camera ray through the crosshair is the shot; no aim assist; lag-compensated; head
  zone measured on the zombie models; headshot hits get their own marker and sound.
- **Last stand:** a loaner P9 only (half damage, one magazine + 12). **Bled out:** spectate a teammate over the
  shoulder (LMB / RMB), body hidden, back next hour. (This replaces the balcony hecklers above.)
- **Elevator:** a panel over its doors (arrival time, OPEN + countdown + who's in, CLOSING), lamps, a glowing car
  floor, chimes and doors; CLOCK OUT inside sends it down in 5 s.
- **Break:** 22 s between hours (12 s before the first) with a NEXT 0:xx countdown by the HUD clock, ticks in the
  last 5 s and a bell; an all-bot squad starts 6 s in.
- Labs: `deadline_human` (a real `--join` client aiming its camera), `deadline_spectate`, `deadline_elevator`.
