# THE FLOOR IS LAVA: SKYRISE (redesign, design only)

> **2026-12-03:** a simpler tower is built (docs/designs/floor_is_lava.md section 0): a ten-level house, hatches
> that open by lava height (no gauges, buttons, dumbwaiter or valve), three climbing routes a floor, one climb per
> match. What's below (the business floors, gauges, world buttons, the valve, the pay formula) is still open.

Redesign of the add-on `games/floor_is_lava/` (built 2026-11-28, design `docs/designs/floor_is_lava.md`).
Written 2026-11-29 from the owner's playtest note:

> "The level design needs improvement, there aren't enough places to go as the lava rises."
> Idea: a high-rise of about 10 floors that get harder; the winner gets more money for the floor they
> reached; each floor stays locked until a set lava height forces everyone to climb to the next floor's
> entry (a broken staircase, a vent in a wall...).

Grounded in today's code: `games/floor_is_lava/game.gd` (lava as one server number synced at 10 Hz, 9-point
buoyancy, sinkers, burners, hot-foot/toast, lurkers + swaps, hang grips, perch-graph bots), `round_mode.gd`
(round machine, `note_all(match_winners)`), `mode.gd` (`award`, `note`, `wall_in`, `unstuck_point`),
`net.gd` + `wallet.gd` (Smuckbucks: PLAYED 10, win 30, fame 15, shame 20), `player.gd` (capsule 1.7 m,
jump 5.2 m/s, about 1.4 m of clearance) and `camera_rig.gd` (spring arm on layer 1).

**Revised 2026-11-29 with the owner's answers** (one climb per match; pay milestones at floors 3, 6, 9 and the
roof, time pay, MVP boosts and 150 for the valve opener; the valve win is shared; sprinklers and splashdown stay; a new general world-button system instead of
the casino's buttons; no victory lap; no cat; keep the name; a straight box). See 11.

---

## 1. The pitch

**The lava is coming up through THE SMUCKINGHAM, a tired ten-storey building of flats and shops. Every floor's
way up is locked until the lava gets high enough to open it. Climb floor by floor, and the higher you get,
the more you're paid. Last one dry wins.**

- Verb: **climb**. Today's game is "perch". This keeps perching (floating sofas, sinking fridges) as the
  moment-to-moment play, and adds a destination: every floor has a lock, and there's always somewhere higher
  to go.
- What fixes the playtest note: in a single 3.4 m room the last 20 s had nowhere to go. Now the lava
  pushes you onto a fresh, dry floor every 15-30 s, and each floor is its own little puzzle.
- One climb is the whole match (about 3-4 minutes), not a best of 3 (see 8).

---

## 2. The building

### Shell (the same for every floor)

| Item | Value | Why |
|---|---|---|
| Footprint (inside) | 16 m wide (x) by 8 m deep (z) | about the floor area of today's 14 x 10 room; shallow, so the camera sees in (see Camera) |
| Floor to floor | **4.0 m** (0.3 m slab, **3.7 m clear**) | a 1.7 m body has to fit through side openings (doors, windows, the dumbwaiter) while it stands on furniture that floats 0.3 m above the lava. With 2.9 m of headroom every side exit would close almost at once (see 4) |
| Floor k surface | y = 4.0 x (k - 1): F1 0, F2 4, ... F9 32, roof deck 36 | |
| Front (+z) | **open**: the dollhouse cutaway, with a waist-high rail plus a player-only barrier (layer 2) up to the ceiling | you can't fall out of the front, but props you slap or throw can (the TV out of the 6th floor is part of the show) |
| Back and side walls | solid, with windows painted on | the routes on F3 and F9 go outside through the side walls |
| Around it | the **lava sea**: one lava plane, 90 x 90 m, with a ring of low suburban houses (`Build.surround`) and a church steeple, a radio mast and a billboard | the lava swallows the neighbourhood as you climb: a progress bar you can see without reading anything |

Floors **zig-zag**: you arrive on one side of each floor and the next lock is on the other side, so every
floor makes you cross the lava with floating furniture.

### The tower (seen from the open front; `*` = where you arrive, `^` = the way up, `[h]` = its lock height)

```
  y (m)   x: -8 (left)                                         +8 (right)
  43 ..                                   .----.   water tower: tank top 43.0
  39 ..                                   | () |<- VALVE on the catwalk (39.5)      [roof 1.0]
  36 ==ROOF==*=====[AC]====(dish)=========|_||_|====[AC]====  parapet 0.6   <~ WIND ~>
     |  ^ roof stair deck  |  gap  |   :plank:      *  skylight                     |  [0.6]
  32 +-F9 PENTHOUSES COMING SOON (40% of the slab missing, I-beam swinging)----------+ scaffold ^ (7+)
     |                         *  hole            dive tower ^ springboard          |  [0.5]
  28 +-F8 SWIM CLUB  (slippery tiles, steam, crust islands)  ~~ pool ~~-------------+
     |^ dumbwaiter            ^ ceiling caves in (1.4)        *                     |  [0.4]
  24 +-F7 APARTMENT 7C  (box towers, piano, narrow aisles)--------------------------+
     |                *                              climbing wall ^ atrium         |  [0.6]
  20 +-F6 GRUNT HOUSE GYM  (treadmills, exercise balls, punching bags)--------------+
     |            ^ hatch (stack blocks)            *                               |  [1.0]
  16 +-F5 LITTLE SMUCKLINGS DAYCARE  (ball pit, foam blocks, playhouse)-------------+
     |*  (in from the fire escape)              ^ cage elevator (rungs + car)       |  [0.8]
  12 +-F4 DR. MOLARSKI, DDS  (chairs go up and down, fish tank)--------------------+
  FE |^ loft window -> fire escape (outside, left wall)        *  range-hood vent  |  [0.5]
   8 +-F3 APARTMENT 3B  (sofa, fridge, bookcase, stove, fan)----------------------+
     |     *                                                  lint duct ^ (draft)   |  [0.6]
   4 +-F2 SUDZ-A-LOT LAUNDROMAT  (washers, dryer stack, soap puddles, carts)------+
     |^ broken staircase            *  (spawn line, front)                          |  [0.6]
   0 +-F1 THE LOBBY  (desk, sofas, luggage carts, palms)----------------------------+
 ~~~~~~~~~~~~~~~~~~~~~~ THE LAVA SEA: one plane, rises inside and outside ~~~~~~~~~~~~~~~~~~~~~~~~
          (the neighbours' houses, the steeple and the radio mast go under on the way up)
```

### Scaling for 2-12 players

The shell is built in `build_static` (the same on every computer), so it can't depend on the head count.
Scaling comes from what the server spawns per floor:

| Players | Furniture per floor | Second routes (7+) | Lava surge speed | Rough perch rule at the lock height |
|---|---|---|---|---|
| 2-3 | 8 | no | x1.0 | n + 3 spots |
| 4-6 | 12 | no | x1.0 | n + 2 |
| 7-9 | 16 | yes | x1.05 | n + 1 |
| 10-12 | 20 | yes | x1.1 | n |

"Second routes" are a second way up on floors where a single route would jam with 7+ people (marked 2nd in
the table in 3). With 2-3 players the floors are roomy but bare, so the lava still pushes you to the lock.

### Camera

- **Open-front dollhouse, no fading walls.** The spring arm (`camera_rig.gd`, mask 1) already keeps the
  camera's line of sight to you clear: when you're deep inside a floor and look down, the arm hits the
  ceiling slab and the camera stays under the ceiling, looking down at you (today's rooms already have an
  invisible ceiling collider at 3.4 m and play fine like this). Near the open front it swings out and above,
  showing the floor from outside like a doll's house.
- **One rule makes that work:** every slab and wall that can block the view has a layer-1 collider the same
  shape as its mesh. No visual-only slabs or overhangs, and no layer-1 colliders without a mesh. Thin
  trims stay visual-only. Then the spring arm guarantees you can see yourself.
- Default `cam_dist` 8.5, `cam_pitch` -18 (flatter than today's -30, so the first look is into the floor,
  not at the slab above).
- Exterior routes (the F3 fire escape, the F9 scaffold, the roof) are out in the open, so the camera is free.
- Rejected: wall/slab fading (a client shader trick that adds nothing once the spring arm already keeps the
  view clear), and an open-top diorama like the casino (floors are stacked, so only the roof can be open).
- Lurkers swim at lava level, which gives them a heckler's view straight across the current floor.

---

## 3. The ten floors

Heights below are local, above that floor's surface. `h_open` is the lava height that opens the lock;
"last chance" is the height after which the route can't be boarded any more.

| # | Floor | Room and props (grab, slap, ride) | New hazard (gets harder) | Way up (the lock) |
|---|---|---|---|---|
| 1 | **THE LOBBY** | lobby sofas (float, tip), a doorman's desk (static, 1.1 m), luggage carts (rolling rafts you can push), potted palms (tall, tip into bridges), a mop bucket, the mailbox wall (static ledge) | none: learn to float, hop and tip | **Broken staircase** behind a roller shutter |
| 2 | **SUDZ-A-LOT LAUNDROMAT** | a row of washers (static, 0.9 m; they shake their riders off when the lava reaches the drum, the old washer gimmick), stacked dryers (static, 1.8 m), rolling laundry carts, baskets, the folding table (burns) | **soap puddles**: patches with almost no friction near the washers | **The lint duct** in the back wall |
| 3 | **APARTMENT 3B** | today's living-room and kitchen set: sofa, loveseat, armchairs, bookcase (topples into a bridge), fridge (sinks, door flies open), stove (burners), the ceiling fan + its LOW/HIGH switch buttons | **the fall**: the way up is outside, over the lava sea | **Loft window to the fire escape** |
| 4 | **DR. MOLARSKI, DDS** | waiting-room bench (bolted), two **dentist chairs** with UP/DOWN pedal buttons (aim-click to raise one as a lift, or drop your friend off it), a fish tank (tips, shatters), a water cooler (throwable jug), magazines | **moving perches**: the chairs go up and down | **The cage elevator**: rungs and a car that floats up |
| 5 | **LITTLE SMUCKLINGS DAYCARE** | **ball pit** (16 big light balls that float and roll under your feet), **foam blocks** (0.6 m, light, grabbable, stackable), toy chests, a plastic playhouse (static roof, 1.6 m), a mini slide | **build your own way**: nothing reaches the ceiling, and the footing is wobbly | **The ceiling hatch** (stack blocks to reach it) |
| 6 | **GRUNT HOUSE GYM** | **treadmills** (belts that carry you backwards, toward the lava; a SPEED button on each), **exercise balls** (bouncy, float), dumbbells (heavy: throw or sink), punching bags (hang and swing, using today's hang grips), a weight rack along one wall (less floor) | **conveyors + bouncy footing**, a smaller floor | **The climbing wall** up into the atrium |
| 7 | **APARTMENT 7C** ("DO NOT DISTURB") | a hoarder's flat: **teetering towers of boxes** (stackable, they topple and float), newspaper bales (burn fast), an upright piano (sinks: a big flat top that goes under), a grandfather clock (tips into a bridge), narrow aisles | **narrow paths, toppling stacks**, the ceiling caves in | **The dumbwaiter**, then **the collapsed ceiling** |
| 8 | **THE SMUCKINGHAM SWIM CLUB** | an indoor pool deck: lifeguard chair (static, 2.0 m), pool loungers (float), inflatable rings and a pool noodle (light, float), the pool itself | **slippery tiles everywhere**; lava meets the pool water and puts up **steam** (you can't see) and **crust islands** (static stepping stones that crack after 5 s) | **The high dive** through the broken skylight |
| 9 | **PENTHOUSES COMING SOON** | a gutted floor under construction: **40% of the slab missing** (you see the lava coming up the floor below), scaffold planks (carry them, lay them as bridges; they seesaw), sawhorses, cement bags (heavy sinkers), a **swinging I-beam** on a chain, flapping tarps | **gaps + wind** through the open side walls; gusts are telegraphed by the tarps | **The plank bridge** to the roof stairs (2nd: the outside scaffold tower) |
| 10 | **THE ROOF** | AC units (static, 1.2 m, their fans give a little updraft hop), a **satellite dish** (a slowly turning platform), a billboard frame (tips in the wind into a bridge), clotheslines (hang grips), a pigeon coop, the **water tower** (catwalk at 3.5 m, tank top 7.0 m) | **wind gusts** toward the parapet (0.6 m), a turning floor, and too few high spots | **The valve**: open the water tower to end the climb |

Original content: the building, the businesses and the floors are ours. It avoids the office-tower look of
DEADLINE (SmuckCorp Tower) and doesn't reuse any existing game's level.

### Where each route is (zig-zag), x from -8 (left) to +8 (right)

| Floor | You arrive at | The lock is at | 2nd route for 7+ |
|---|---|---|---|
| 1 | front middle (the spawn line) | back left, x -6 | the staircase is 2.4 m wide: none needed |
| 2 | left (top of the stairs) | back right wall, x +7 | a second duct mouth at x +3 |
| 3 | right (out of the range-hood vent) | left side wall, x -8, outside | a second loft window onto the same fire escape |
| 4 | left (the fire-escape window) | middle right, x +4 | two rung columns in the cage |
| 5 | right | left, x -4 | a second hatch at x -1 |
| 6 | left (out of the hatch) | right back wall, x +5 | the wall is 4 m wide: 3 lanes of holds |
| 7 | right (top of the atrium) | dumbwaiter, left wall x -7.5; ceiling hole in the middle | the hole is the 2nd route for everyone |
| 8 | middle (out of the ceiling hole) | right, x +5 | the tower has two boards, left and right |
| 9 | right (out of the skylight) | the roof stairs deck, left, x -6, past the gap at x -2...+2 | the outside scaffold tower, right side wall |
| 10 | left (top of the roof stairs) | the water tower, middle right, x +3 | the billboard bridge, the dish |

---

## 4. The locks

### One visual language for every lock (no screen text)
- Every lock is a fire-safety device (a shutter, grate, gate, door or chain) wired to a **heat gauge**: a big
  thermometer on the wall beside it with a **red line** at the open height. Its red liquid follows the
  lava, so you can read "how long until it opens" from across the room.
- At the red line: a red beacon spins for 2 s with a klaxon (the warning), then the lock clunks open, the
  beacon turns **green** and a painted arrow on the wall lights up with the next floor's number (**▲ 5**).
- When the route can't be used any more, the beacon goes out and the gauge cracks (the "drowned" state).
- The front corner column carries the **LAVA-O-METER**: one tall LED strip with a notch per floor, lit up to
  the lava height. You can read it from anywhere, even from the lava.
- The only banners are single words: **OPEN!** when a lock opens and **SURGE!** when the pause ends.

### Lock table

`h_open` = the lava height (local) that opens the lock. **Window** = pause + time from open until the last
chance, at that floor's surge speed. "Blocking" = what stops one player holding everyone up, or why it's
allowed.

| # | Route | Locked by | What opens it at h_open | h_open | Last chance | Window | How you climb | Blocking |
|---|---|---|---|---|---|---|---|---|
| 1 | **Broken staircase**, 2.4 m wide, in an open stairwell up through the ceiling | a roller shutter ("STAIRS CLOSED FOR REPAIRS") | the shutter motor shorts out and rattles up | 0.6 | 3.4 (the top flight floods) | **17 s** | the bottom flight is rubble: the first good step is at 1.2 m (hop from the desk or a floating sofa), then two missing steps (0.8 m gaps) | too wide to block; the gaps are where the slapping happens |
| 2 | **The lint duct**: wall mouths 1.0 m wide, from 2.0 m to the ceiling, leading into a vertical duct | bolted lint grates | the dryers overheat and blow the grates off (with a burst of socks) | 0.6 | 1.7 (the mouth floods) | **10 s** | climb the dryer stack (1.8 m) or ride a laundry cart up, step in. Inside, a **hot updraft** lifts you through at 3.5 m/s and blows you out of the F3 kitchen's range-hood vent | you can't stop in the duct (the draft carries you); someone standing on the dryers at the mouth slapping people off is allowed: that's the game |
| 3 | **Loft window to the fire escape**: a tall window (0.3 m to 3.4 m) in the left side wall, onto an iron zig-zag stair outside that runs up past it to F4's window | the window is jammed by a wedged-in window AC unit | the AC unit pops out and falls into the lava sea (a big splash) | 0.5 | 1.7 | **10 s** | out of the window onto whichever flight is level with you, then up the stair (1.2 m wide, 1.0 m rail) | 1.2 m stair: you can block it, and the rail is low enough to slap someone over it (see "splashdown" in 5). Feature: the only floor where falling is the danger |
| 4 | **The cage elevator**: an open lattice shaft (2.4 x 2.4 m) through the ceiling, with a stuck car in it | a padlocked folding gate, full floor height | the padlock glows and drops | 0.8 | 1.7 (the gate opening) | **8 s** | **rungs**: staggered 0.3 m ledges 0.9 m apart up the shaft (a chimney of short hops). Or **the car**: it floats on the lava inside the shaft and slowly carries whoever is on its roof up to F5 (slow, but you're carried) | slap the climber above you and they drop back onto the car roof; the car takes 4; two rung columns for 7+ |
| 5 | **The ceiling hatch**: a 1.2 m hole in the ceiling (3.7 m up) | a big plastic child-safety latch | it pops open with a squeak | 1.0 | 3.2 | **11 s** | nothing reaches it: stack foam blocks or toy chests under it, or wait. Floating blocks rise with the lava, so a 2-block stack on a floating chest gets you in later. Early = build, late = ride | the lid is hinged: whoever is up first can slap the next head back down; two hatches for 7+ |
| 6 | **The climbing wall**: 4 m wide, holds (0.25 m deep static ledges) up the back wall and on through a 3 m atrium hole in the ceiling | the gym's after-hours shutter across the atrium | the shutter rolls back | 0.6 | 3.0 | **12 s** | board at the lowest dry hold from a floating ball or bench, hop hold to hold (0.9 m up, 0.8 m across) | 3 lanes; dropping onto someone below knocks them off: allowed |
| 7a | **The dumbwaiter**: a service lift in the kitchen wall (car 1.0 x 1.0 x 1.9, door 1.0 m off the floor) | an OUT OF ORDER sign on the lift door | the sign flips to IN SERVICE | 0.4 | 0.7 | **5 s** | aim-click **CALL**, climb in, click **UP** (or it leaves by itself 1.5 s after someone gets in); 2.5 s up, 2 s back. Takes one person | buttons on both floors: someone on F8 can CALL it back up empty, and someone inside can click **DOWN**. Sending a friend back down to the lava is a shame award ("Sent back down"). Button rate: one press every 2 s per button |
| 7b | **The collapsed ceiling**: the floor above (the pool) sags, then caves in: a 2.5 m hole in the middle | none: it falls at its height | the ceiling **collapses** (chunks drop in as props) | 1.4 | 3.0 | **+4 s** (10.8 s from 7a opening) | climb a box tower or the piano and jump into the hole; the hanging rebar is a hang grip | the main route for most people |
| 8 | **The high dive**: a dive tower (stairs to a 2.6 m board) under a broken skylight into F9 | a "POOL CLOSED" chain across the tower stairs | the chain snaps | 0.5 | 2.6 (the board floods) | **9 s** | up the tower stairs, run along the **springboard** and jump at its end: it launches you about 2x as high, through the skylight | one board is a duel spot; two boards (left/right) for 7+ |
| 9 | **The plank bridge**: the roof stairs start on a scaffold deck (1.5 m) on the far side of the missing slab | a site gate ("HARD HATS ONLY") on the deck | the gate swings open | 0.6 | 1.5 (the deck floods) | **6 s** | carry two scaffold planks across the 3 m gap and lay them down, or jump (1.8 m) between floating planks and cement-bag piles | **wind** pushes people off the planks. 2nd for 7+: the outside scaffold tower on the right wall (exposed, windier) |
| 10 | **The valve** on the water-tower catwalk (3.5 m) | the valve wheel's own gauge | the red line at roof lava 1.0 (over the parapet) | 1.0 | 3.5 (the catwalk floods) | **25 s** | climb the tower legs' ladder-steps, then aim at the wheel and press **{grab} 8 times** (a quarter turn each, at most one every 0.4 s, from anyone). When it's open, the tank dumps water over the roof, the lava crusts to stone and **the climb ends: everyone still dry wins** | slap the turner off the catwalk. Opening it shares the win with everyone dry, so a player who wants a solo win may *not* open it and hunt instead. That's a feature |

Rules that apply to every lock:
- **It never opens early.** No button, no carrying a hot thing to it: it opens at its height, period.
- **Side openings are full floor height** (3.7 m), so you can still use them standing on floating furniture
  until the lava is about 1.7 m deep. Routes up through the ceiling (stairs, hatch, wall, hole, dive) stay
  usable almost until the floor drowns. Those are the long windows.
- **Windows get shorter as you climb**: 17, 10, 10, 8, 11, 12, 11, 9, 6 s. F5 and F6 are long because the
  route itself is the hard part (build a stack, climb a wall).
- **No floor pads anywhere.** The only buttons are aim-and-{grab} machine buttons (dumbwaiter CALL/UP/DOWN,
  dentist chair UP/DOWN, treadmill SPEED, the fan switch on F3, the valve, a gag elevator button in the
  lobby that just dings "OUT OF ORDER" on its LED).

---

## 5. The lava

### Schedule: creep, open, pause, surge

Per floor: the lava **creeps** into the floor (slow: get onto furniture, the old game's fun) until it
reaches the lock height; the **lock opens and the lava pauses** (the owner's "a pause after each floor
opens"); then it **surges** (faster) until it reaches the next floor's surface. Every floor's creep, pause
and surge are tunables (`FLOORS[k]`).

| Floor | h_open | Creep (m/s) | Pause (s) | Surge (m/s) | Lock opens at | Lava reaches the next floor at | Time on the floor |
|---|---|---|---|---|---|---|---|
| 1 | 0.6 | 0.08 (after the 6 s "GET UP" grace) | 6 | 0.25 | 0:13 | 0:32 | 32 s |
| 2 | 0.6 | 0.10 | 6 | 0.27 | 0:38 | 0:57 | 25 s |
| 3 | 0.5 | 0.11 | 6 | 0.29 | 1:02 | 1:20 | 23 s |
| 4 | 0.8 | 0.12 | 5 | 0.32 | 1:26 | 1:41 | 22 s |
| 5 | 1.0 | 0.13 | 5 | 0.34 | 1:49 | 2:03 | 21 s |
| 6 | 0.6 | 0.14 | 5 | 0.36 | 2:07 | 2:22 | 19 s |
| 7 | 0.4 | 0.15 | 4 | 0.38 | 2:24 | 2:38 | 16 s |
| 8 | 0.5 | 0.16 | 4 | 0.40 | 2:41 | 2:54 | 16 s |
| 9 | 0.6 | 0.17 | 4 | 0.42 | 2:57 | 3:09 | 16 s |
| Roof | 1.0 (the valve) | 0.10, no pause | - | - | 3:19 (valve live) | the catwalk floods 3:44 | the buzzer at **4:00** (`round_time` 240) |

- The surge is scaled by head count (x1.0-1.1, table in 2), so a full lobby gets a meaner chase.
- Today's random events stay, now per floor: **lava burps** under rafts (every floor from 2), the
  **aftershock** (floors 5 and 8), and the room gimmicks (washer spin F2; stove and fridge door F3).
  The power cut goes: steam on F8 does the same job.

### What happens to the floor below
- Once the lava is more than 0.5 m over a floor's ceiling, that floor's leftover furniture is despawned with
  a steam puff (it's hidden under the lava anyway). Today's sinkers already do this.
- Furniture for floor k+1 is spawned when floor k's lock **opens** (people are on their way), asleep
  (`can_sleep` true) until the lava reaches it. So **at most two floors of props are live**.
- **The ceiling squeeze**: when the lava is within 1.9 m of a floor's ceiling, anyone still under it
  (not in a route) is toasted ("SQUISHED"), so nobody hides in the last air pocket.

### Touching, falling, being out (keep today's rules, two changes)
- Keep: first touch = **HOT FOOT** (pants on fire, a pop toward a dry perch, 1.5 s immunity), second =
  **TOAST**. Standing on burning wood or a hot stove counts.
- **New: every floor's landing has a ceiling sprinkler**: the first time you arrive on a new floor, your
  pants go out. Climbing heals you, and a 4-minute climb doesn't end on one unlucky touch at 0:20.
- **New: SPLASHDOWN.** Falling off the outside of the building (fire escape, scaffold, roof parapet) into
  the lava sea = toasted at once, with a big splash. That's the cost of the exterior routes.
- Keep: toasted players become **LAVA LURKERS**: they swim at lava level inside the footprint (they rise
  with the lava through every slab, since their physics layer only sees furniture). {grab} drags a raft
  corner down, {slap} lobs a blob, and **one swap per climb**: a hit within 3 s of a toast puts the lurker
  back at the victim's last perch. That's the heckler role, so no separate spectator pies.
- Keep: joining mid-climb = a lurker until the next match.
- **The end** (no victory lap): the climb ends the moment **one player is left dry**, as today
  (`end_round(alive_ids())`). The last one dry wins **at the floor they're on**. If the last two are toasted
  in the same tick, they share it (today's `_fell_now` rule). It also ends when the valve opens (everyone
  dry wins) or at the 4:00 buzzer (everyone dry shares it). There's no tie-break any more (today's cat
  tie-break goes with the cat).
- A side effect worth keeping: since the climb stops when you're the last one up, a leader on floor 5
  earns more by letting a rival survive to floor 6 than by slapping them in. Saving your friends pays.

---

## 6. Ranking and money

### Ranking (the results screen)
1. **Highest floor reached**: you've reached floor k when you've stood dry on its level for 0.5 s (inside
   the footprint, or on that floor's exterior route). The floor is read from your feet height, so it can't
   be skipped: the locks and slabs only allow one floor at a time.
2. Then **who lasted longer** (toasted later, or still dry at the end).
3. Then **who got there first**.

The results show one ranking line, `FLOOR  Smucko 10 · Ember 7 · Crispy 7 · ...`, followed by the awards.

### Pay (owner, 2026-11-29: "150 for valve opener. Longer matches should pay more, MVPs/key players on these matches should provide boosts.")

**The formula, per player, per climb:**

```
take-home = 10                                  played (existing PLAYED)
          + 15 x milestones reached             FLOOR 3, FLOOR 6, FLOOR 9, THE ROOF (fame notes)
          + 10 x full minutes you stayed dry    time pay, at most 3 minutes (30)
          + 30 if you're a climb winner         round_mode's note_all(match_winners) (win)
          + your ONE best boost                 15, or 20 for the valve (fame, + a 5 top-up for the valve)
          + shame awards                        20 each (existing "chaos pays")
          capped at 150                         the mode trims the time pay first
```

- **Longer climbs pay more** in two ways: you reach more milestones, and every full minute you stay dry
  pays 10. The time pay stops at 3 minutes because the roof arrives at 3:09: past that, the roof milestone
  and the win do the paying (and the valve opener's 150 stays the top).
- **The valve opener's take-home is 150**: 10 + 60 (all four milestones) + 30 (3 minutes) + 30 (the win) +
  20 (the valve boost). Nobody can beat it: a player keeps only one boost, and the other boosts are 15, so
  any other roof winner tops out at 145. The 150 cap covers shame awards too (the mode trims the time pay
  so the sum never goes over).

**MVP / key-player boosts** (each goes to the top player for it, via `award(lines, dict, ...)`; a player
keeps only their best one, the next one in line gets it instead):

| Boost | Who | Pays | How the server counts it |
|---|---|---|---|
| **Turned the valve** | whoever gave the last quarter turn | 20 (fame 15 + a 5 top-up) | the valve's `on_button` |
| **First up** | the most floors where you were first through the lock | 15 | the first pid to stand dry on floor k+1, per floor |
| **Stack builder** (F5) | the most foam blocks / toy chests carried into the stack under a hatch that somebody then climbed through | 15 | a block's last carrier, counted when a player goes up the hatch within 2 s of standing on a stack within 1.5 m of it |
| **Bridge builder** (F9) | the most scaffold planks laid across the gap that somebody else then walked over | 15 | a plank's last carrier, counted when another player is grounded on it over the gap |
| **Lift operator** (F4, F7) | the most other players carried up by your button presses (dumbwaiter UP, a dentist chair raised under someone who then made the cage) | 15 | the presser of the trip, counted when the rider reaches the next floor |
| **Lurker of the deep** (kept) | the top lurker: drags + swaps | 15 | today's code |

Shame awards (20 each, not boosts, kept from today plus one new): **Pushed a friend in**, **First one in**
(3+ players), **Sent back down** (most dumbwaiter riders sent down to the lava). Dropped: Highest perch,
Fan club, Saved the cat, Threw the cat, Pants on fire.

**What you take home** (typical minutes dry for each best floor; boosts and shame not included)

| Best floor | Minutes dry (typical) | Not a winner | Winner | Winner + a 15 boost | Valve opener |
|---|---|---|---|---|---|
| 1-2 | 0 | 10 | 40 (a 2-player climb) | 55 | - |
| 3-5 | 1-2 | 35-45 | 65-75 | 80-90 | - |
| 6-8 | 2 | 60 | 90 | 105 | - |
| 9 | 2-3 | 75-85 | 105-115 | 120-130 | - |
| Roof | 3 | 100 | 130 | 145 | **150** |

### Checked against the other games
| Match | Typical winner | Typical other player | 8-player total |
|---|---|---|---|
| A best-of-3 FFA (today's Floor is Lava, Patio Panic...) | 40-70 | 10-30 | about 250 (31 a player) |
| DEADLINE (co-op shift) | 40-100 | the same | about 320-450 (40-56 a player) |
| **Skyrise, a short climb** (over at 2:10: last one dry on F6 with a boost; 1 more reached F6; 2 reached F3-5; 4 out on F1-2 with 3 side awards) | 105 | 10-60 | **about 345** (43 a player): 105 + 60 + 2 x 35 + 4 x 10 + Stack builder 15 + side awards 55 |
| **Skyrise, a full climb** (2 on the roof share the win, one opens the valve; 1 reached F9, 1 F7, 2 F3-5, 2 out on F1-2) | 150 / 145 | 10-100 | **about 615** (77 a player): 150 + 145 + F9 85 (+ Bridge builder 15) + F7 60 (+ Lift operator 15) + 2 x 35 + 2 x 10 + side awards 55 |

So a short climb pays like a good DEADLINE shift, and a full climb pays about 2.5x a normal FFA match and
about 1.5x DEADLINE. That's what the owner asked for: long climbs and key players are paid. The worst case
(all 12 on the roof, the valve opened) is 150 + 11 x 145 at the very most, about 1745 (145 each); in
practice it's lower, because only one player gets each boost (12 x 130 + 5 x 15 + 20 = about 1655).
Ledger points follow the notes (fame 1, win 3); the time pay and the valve's 5 top-up give no ledger points.

### The one core change the payout needs
The existing kinds only pay 30 / 15 / 20, so the time pay (10 a minute), the valve's 5 top-up and the cap's
trim need a coins-only note. Exactly:
- `scripts/wallet.gd`, `earnings()`: a kind written `"pay:N"` pays N coins:
  ```gdscript
  var k := str(a[2])
  n += int(k.substr(4)) if k.begins_with("pay:") else int(PER_AWARD.get(k, 0))
  ```
- `scripts/net.gd`, `record_round()`: skip `"pay:N"` rows in the ledger loop (no points, no title):
  `if str(a[2]).begins_with("pay:"): continue`
- Nothing in `mode.gd`: the add-on calls `note(pid, "Time pay", "pay:%d" % coins)` itself.
Without the change, the fallback is fame-only: time pay as a 15 fame note per full minute (max 45), the
valve boost as a plain 15 fame note, and the cap at 150 by trimming time notes. That's coarser, but needs
no core edit.

---

## 7. UI (owner rules)

- **No sentence lines on screen.** HUD chips only (`round_lines`): `F4` (the lava's floor), `DRY 6/9`, and
  your own `BEST F5`. Everything else is on objects: the heat gauges, the beacons, the ▲ floor arrows, the
  LAVA-O-METER, the machines' LEDs (dumbwaiter `IN SERVICE`/`OUT OF ORDER`, valve turns `3/8`).
- Toasts become a short kill-feed chip (`CRISPY TOASTED`), not a sentence.
- `prompt_for` returns `""` except for the short `{grab} hang` near a grip. Buttons get the standard hover
  label from the world-button system (see 9).
- **The Tab card** (META card) holds the goals:
  - goal: "Climb the Smuckingham before the lava does. The higher you get, the more you're paid."
  - how: "Each floor's way up opens when the lava hits the red line on its gauge." / "{jump} between
    floating furniture, {grab} to carry or stack it, {slap} shoves." / "Touch the lava once: pants on fire.
    Twice: you're a lurker. {grab} drags, {slap} splashes, and you get one swap."
  - tip: "The valve ends it for everyone. You don't have to open it."

---

## 8. Rounds and match length

- **One climb = the match** (decided by the owner). The money-by-floor idea needs one tall climb, and three towers
  would be 10+ minutes. Implementation inside the add-on: override `_match_decided()` to end after round 1,
  as DEADLINE runs its own machine.
- Length: about **3:10 to the roof, 4:00 at most** (`round_time` 240). Most climbs should end between 2:00
  and 3:30 when the last player is toasted (lab target, see 9). That's about the same as today's best of 3
  (3 x 65 s + countdowns), so it stays `"quick": true`.
- Rejected: a best of 3 of short 3-floor towers (no "how high did you get" and three times the building
  code); "the first to the roof wins" (a race, and the lava stops mattering).

---

## 9. Engineering notes

### Static vs dynamic
| What | How |
|---|---|
| Shell: slabs (with holes for the stairwell, cage, hatch, atrium, ceiling hole, skylight), walls, front columns, rails | static `Build.box` (colliders match meshes, see Camera), built in `build_static` |
| Route geometry: stairs (a `Build.ramp` collider under the step meshes, cut into segments for the gaps), duct walls, fire escape, rungs, climbing holds, dive tower, scaffold deck, water-tower legs and catwalk | static |
| Big fixtures: desk, dryer stacks, washer row, counters, lifeguard chair, AC units, playhouse, weight rack | static ledges (today's `LEDGES`) |
| Slippery soap puddles and pool tiles | static boxes with a 0.05-friction `PhysicsMaterial` on their StaticBody |
| Locks (shutters, grates, gates, hatch lids, the AC unit), the dumbwaiter car, the cage car, dentist chairs, the satellite dish, the I-beam | **`kinematic` entities** (Patio Panic's), moved by the server; the engine syncs them. Grates and the AC unit become props when they blow off |
| Furniture, balls, blocks, planks, boxes, socks | props with today's lava profiles (`KINDS`: float / sink / burn / tall / grab) |
| Updraft, conveyors, springboard, wind | mode code in `server_tick`: set or add to `linear_velocity` for players in an AABB or on a collider, as the lurker code already does |

### Physics budget (Jolt)
- Live dynamic props: at most 2 floors x 8/12/16/20, plus up to 16 balls (F5) or 10 boxes (F7), and 6 socks:
  **at most about 60**. Today's rooms have 20, all floaters with `can_sleep = false`. Next-floor
  props sleep until wet, so only about 30 are awake at a time.
- Buoyancy: 9 points x up to 40 awake floaters = 360 `apply_force` calls a tick. Fine.
- Static bodies: about 40 boxes per floor x 10 = 400. If the lab shows build time or the broadphase
  hurting, merge each floor's walls and slab into fewer, bigger colliders.
- Models: the Kenney furniture kit covers F1-F3 and F7 (sofas, fridge, washer, dryer, boxes...). Gym, pool,
  daycare, dentist and construction props are primitive shapes for now, with names and colours.

### Walls, bounds, unstuck
- `wall_in(Vector3(-13, -3, -9), Vector3(13, 0, 11), 52.0)`: one play area round the tower, its exterior
  routes and the water tower (the wall audit `--lab=walls` checks it). Barriers are player-only, so
  slapped props still fly out into the sea (they're despawned below the lava).
- Bounds (generalising `_bounds_tick`): above the ceiling of the highest *open* floor = respawned at a dry
  spot (no skipping floors via physics launches). Outside the footprint and below the lava = SPLASHDOWN.
- `unstuck_point(p)`: the nearest dry perch **on the floor you're on** (from your feet height), from that
  floor's `SAFE[k]` list. Never higher. `unstuck_allowed`: refused in a route volume (duct, dumbwaiter,
  cage), as a lurker, while hanging, during hot-foot immunity, or when your floor has no dry perch left
  (ride it out).

### Network (10 Hz mode state, today's `_send_state`)
| Key | What | Notes |
|---|---|---|
| `y` | lava height | as today; clients move one big lava plane and the gauges/LAVA-O-METER from it |
| `lk` | lock states, one byte each: 0 locked, 1 warning, 2 open, 3 drowned | beacons, arrows, gauge crack; the colliders are kinematic entities |
| `bf` | pid -> best floor | for `BEST F5` and the results; resent on change only |
| `wd` | wind gust: direction, seconds left | F9 tarps, the roof windsock, client sway |
| `vt` | valve turns 0..8 | the valve's LED |
| `dw` | dumbwaiter: floor, doors, rider | LEDs; the car itself is a kinematic entity |
| `f`, `o`, `sw`, `h`, `lo`, `fa`... | pants on fire, lurkers, swaps used, hangs, fan | kept |
- Button presses go through the world-button system (below), not the mode state.

### World buttons: a new shared system (not the casino's)
The owner: the casino buttons are made for gambling (bets, keypads, chips), so they stay in the casino.
Floor is Lava needs **the same idea in a general form**, which is also what every mode losing its floor
pads needs (Lunch Wars, Line Tower Wars, Siege, Fire Wars...). Proposal: `scripts/world_buttons.gd`, a core
file built by the orchestrator, with nothing about money, bets or keypads in it.

What it does:
- **A button is part of an object**: a chunky cap on a bezel, mounted on a static or **moving** body (it
  follows its parent: a dentist chair, the dumbwaiter car), with an optional glyph on its face and an
  optional **LED** (a short text or number shown on the object, set by the server and synced).
- **Pick-only collider** on its own physics layer: it never blocks movement, the camera's spring arm or a
  throw.
- **Hover** (client): the ray through the crosshair, within reach (3 m) of your body and not behind a wall.
  The aimed button glows, and a small label under the crosshair gives its name and `{grab}` (placeholder
  wording, so pads and keyboards both work). Aiming at a button wins over grabbing the furniture next to it.
- **Press**: {grab} (left click / RT) on the hovered button sends a reliable RPC. The server checks the
  button exists, is enabled for you, is in reach with a clear line of sight, and that you're under the rate
  limit, then calls the mode's `on_button(pid, id)`. Everyone sees it dip in with a click.
- Mode hooks: `on_button(pid, id)`, `button_enabled(pid, id)` (server), `button_lit(id)` (client), plus
  `press(pid, id)` as the single way in for clients, bots and labs. Usable from an add-on in `games/`.

What Floor is Lava needs from it:
| Button(s) | Where | Rules | LED |
|---|---|---|---|
| **VALVE** wheel (one button) | roof, water-tower catwalk | enabled once the valve's gauge hits the red line; anyone; at most one turn every 0.4 s; 8 turns open it | `3/8` |
| **CALL** | F7 kitchen wall and F8 landing | one press every 2 s | `IN SERVICE` / `OUT OF ORDER`, the car's floor |
| **UP / DOWN** | inside the dumbwaiter car (a moving body) | one press every 2 s | |
| **UP / DOWN** pedals, 2 chairs | F4 dentist chairs (moving bodies) | anyone, while the chair is above the lava | chair height |
| **SPEED + / -** per treadmill | F6 | 3 speeds | `1`-`3` |
| **LOW / HIGH** fan switch | F3 living-room wall | replaces today's {use}-near-the-switch prompt | |
| elevator call (a gag) | F1 lobby | does nothing but ding | `OUT OF ORDER` |

The locks have **no buttons**: they only open at their lava height. Phase 1 (section 10) needs no buttons;
phase 2 waits for the system.

### Labs (all headless; add to META.labs)
| Lab | Proves |
|---|---|
| `lava_sched` | pure maths, no bots: `lava_at(t)` crosses every `h_open` at the times in the table (within 0.2 s), each window is at least 5 s, the roof is reached by 3:15, the lava only ever goes up |
| `lava_locks` | lava driven fast through all 40 m: every lock goes warning -> open at its height (within 0.05 m) and never before; the opening is clear (a layer-1 ray through it hits nothing); drowned after its last chance; `lk` on a client copy matches |
| `lava_routes` | for each floor, a scripted bot starts on the arrival side with the lava pinned at h_open + 0.1, follows `ROUTE[k]` waypoints and must stand dry on floor k+1 within 12 s; a "late" pass from a raft near the last chance for the through-the-ceiling routes; the F5 hatch with a 2-block stack; the F8 springboard height; FAIL names the floor |
| `lava_climb` (7 bots) and `lava_climb_12` | a full match: at least one bot reaches F7, the median bot reaches F3, the match ends before 4:05, best floors only ever go up by one at a time, nobody above the highest open ceiling (`_wall_bad` 0), live props never over 64 |
| `lava_pay` | scripted best floors [2, 3, 5, 6, 8, 9, 10, 10] with set dry times, two winners, one valve, one of each boost, a shame award on the valve opener, plus a short climb won on F6: `Wallet.earnings` gives exactly the formula in 6, the valve opener gets exactly 150, nobody gets over 150, nobody keeps two boosts |
| `lava_valve` | bots on the catwalk press the wheel 8 times through the world-button `press()`: the lava crusts, the climb ends, everyone dry is a match winner |
| `lava_unstuck` | `unstuck_point` never returns a higher floor than yours, and refuses inside routes |
| kept: `lava_float`, `lava_touch`, `lava_hang`, `lava_scale` (now per floor + the prop cap), `walls`, `smoke` | |
| not gated: `lava_shot_f1` ... `lava_shot_f10` | lava pinned on that floor with bots on perches, for screenshots and level.png |

### Bots
Today's perch graph (`_bot_pick`: hops up to 1.0 m, gaps up to 1.8 m) works per floor. Add a hand-written
`ROUTE[k]` waypoint list per lock (board, climb steps, exit point) that bots switch to when `lk[k]` is open,
plus button presses for the dumbwaiter and the valve. Lurker bots stay as they are.

---

## 10. Build plan

| Phase | What | Labs that must pass |
|---|---|---|
| **1. Shell, schedule, money** | the 10-floor shell + lava sea + LAVA-O-METER; `FLOORS[k]` schedule; lock state machine with kinematic placeholder doors; **placeholder routes** (a plain stair on every floor); single-climb match; best-floor tracking, ranking, milestones, time pay, boosts and the 150 cap (with the `pay:N` core change or its fallback); sprinkler and splashdown rules; unstuck, walls, bounds; one screenshot to check the camera | `lava_sched`, `lava_locks`, `lava_pay`, `smoke`, `walls`, `lava_unstuck` |
| **2. The real routes** | the 10 routes of section 4 (stairs with gaps, duct + updraft, fire escape, cage rungs + floating car, hatch, climbing wall, dumbwaiter + collapse, springboard, plank bridge + scaffold, the valve); the world-button system (core, the orchestrator's); bot routes | `lava_routes`, `lava_valve`, `lava_climb` |
| **3. Floors and hazards** | furniture per floor (F1-F3 first, reusing `KINDS`, then F4-F10); per-floor spawning and despawning; soap and tiles, treadmills, ball pit, box towers, steam + crust islands, the I-beam, wind; random events per floor; new awards | `lava_climb_12`, `lava_scale`, `lava_float`, `lava_touch`, `lava_hang` |
| **4. Look and feel** | gauges, beacons, ▲ arrows, LEDs; the neighbourhood going under; the lava light from below per floor; sounds (klaxon, shutter, splashdown, valve); level.png; the new card; the DESIGN.md section | `lava_shot_f*` (not gated), the full `check_game.sh` |

Phase 1 is shippable on its own (a tower with plain stairs already fixes the playtest note). Each later
phase replaces placeholders without changing the rules or the money.

What goes from today's game: the three side-by-side rooms (`ROOM_X`), the best of 3, the power cut, the
round-1/2/3 room order, the cat (and its awards and tie-break), the {use} fan switch prompt. Everything about lava physics, touching and lurking is kept.

---

## 11. Owner's answers (2026-11-29) and open questions

Decided: one climb per match; pay milestones at floors 3, 6, 9 and the roof, plus time pay and MVP boosts,
with 150 for the valve opener; the valve win is shared by
everyone dry; sprinklers put your pants out on each new floor; falling off the outside = out at once; a new
general world-button system, not the casino's; no victory lap; no cat; keep the name THE FLOOR IS LAVA; a
straight 16 x 8 box, no setbacks.

Still open (with what I'd pick):
1. **World buttons**: who builds `scripts/world_buttons.gd` and when? It's a core file, so the orchestrator;
   Floor is Lava's phase 2 waits for it. *Build it once, then convert the pad modes onto it too.*
2. **The `"pay:N"` core change** to `wallet.gd` and `net.gd` (section 6): OK for the orchestrator to make,
   or use the fame-only fallback? *Make it: other modes can use it for per-minute or per-kill pay too.*
