# KLÖNK: Flat-Pack Mechs (design only, nothing built)

Working title: **SOME ASSEMBLY REQUIRED**. The store is **KLÖNK Home Warehouse** (the sound a shelf makes when it
falls over). It's a parody of no real chain: orange and teal signage, a moose-free logo (a single sad allen key),
made-up product names. Mode id `mechs`.

Crews run through a giant flat-pack warehouse grabbing boxes, snap the furniture onto a fridge, and then the
fridges fight on the showroom floor until the parts fall off.

> DESIGN.md lists "Furniture Mechs: Cut, the controls would be too complex for a party game." This design is
> mostly about answering that: **no keybinding** (the thing that makes Besiege hard), **the socket a part sits
> on decides what it does**, and **the controls are split between crew seats** the way Hot Tub Rally splits
> them. Nobody learns more than move + aim + one button.

---

## 1. What the reference games teach us

The web searches were thin, so this section is mostly from what's widely known about these games, not fresh
research. The lessons are well established.

| Game | How its building works | Borrow | Avoid |
|---|---|---|---|
| **Besiege** | Blocks attach to the *faces* of other blocks; every face is a snap point. Mirror tool, undo/redo, and a one-key "simulate" toggle that resets to the blueprint. Each powered block gets its own keybind. Joints really bend and break. | Face/socket snapping (never free-floating); **instant test then reset**; the mirror tool; parts break off under stress. | Per-part keybinds; real jointed physics on every block (glorious wobble for one player, an unsyncable mess for 12). |
| **Scrap Mechanic** | A fixed block grid; bearings and pistons are separate parts; a "connect tool" wires seats to parts. Building happens while walking around in first person. | Building **on foot, in the world**: your body is the cursor, so building and stealing use the same verbs. | The connect tool (wiring) is the second-hardest thing to explain after keybinds. |
| **Main Assembly** | Part-based bots with attachment points, plus a visual logic editor. Reviewers said the tutorial only covers the bare minimum. | Parts with obvious attach points. | Programming; deep build trees nobody gets explained. |
| **Robocraft** | Cubes on a strict 3D grid in a separate garage. The bot is **one rigid body**. Anything no longer connected to the pilot seat falls off. CPU budget caps size. | **One rigid body per mech** (it syncs and doesn't wobble apart by accident). **The connectivity rule**: knock off a leg and everything hanging from it goes too. A budget cap. | A separate garage menu (it kills party chaos). |
| **Totally Reliable Delivery Service** | Floppy ragdoll couriers. Every vehicle and contraption is a physics toy you can ruin. | Low stakes, high floppiness: the joke is that it *almost* works. | Precision tasks done with a floppy body are frustrating. Building must not need precision from the body. |
| **Gang Beasts-style brawls** | Ragdolls, grabbing, edge ring-outs, hazards that do half the work. | **Ring-out wins** (clear, fast, funny). Hazards that break stalemates. Grab an enemy and drag them to the edge. | Fights that are only HP math. |

**The big takeaway:** the good builders are all **snap-to-something**, show a **ghost of the exact result**, let
you **take it back instantly**, and let you **try it right now**. The comedy comes from the physics *after* you
press play, never from the placing itself. So placing is precise and boring on purpose, and the fight is where the
floppiness lives.

---

## 2. Honest look at the current building code

The user's worry is that building, grabbing and placing must be perfect. Here's where the code stands today
(master, after the grab overhaul merged).

### What's already good
- **Tap to keep / hold to hang on** (`player.gd` `_server_step` grab modes 1-3). This is the right model for building.
- **A ghost of where it goes** (`place_plan`, drawn by `hand_fx.gd`), green/red, rotate in 45° steps with Q/LT.
- **Socket snapping exists, twice:** Duct Tape Bridge's `plan()` snaps planks between stakes, piers and taped
  junk, and its ghost is **computed on the client** from synced state (no network delay). Siege snaps fort pieces
  into numbered hut slots round a gnome.
- **Place + tape** on Use, the charged throw with an arc, catching. All useful for stealing and repairs mid-fight.

### What's between today and "perfect" (ordered by how much it would hurt a build game)
1. **The generic ghost lags.** `place_plan` runs on the server and `_send_hand` streams it to the holder every
   3rd physics tick (20 Hz) by RPC. So the ghost trails your camera by your ping plus up to 50 ms, in steps. For
   friends on the Windows server over the internet, that's 60-150 ms of "floaty" ghost. Bridge's client-side ghost
   proves the fix.
2. **The ghost is a box.** `hand_fx.gd` draws a `BoxMesh` of the collision AABB. For a chair or a lamp, a box
   doesn't tell you which way the legs point. The ghost has to be the part's real model.
3. **Placing is "set it upright on a surface" only.** Yaw only, upright only. A mech needs parts on the *sides*
   and *underneath* of other parts, and pitched/rolled orientations (an arm sticking out sideways).
4. **Three snap systems that share no code** (the generic surface ghost, Bridge's sockets, Siege's slots), and
   three different "commit the placement" paths (`set_down`, `tape_bridge.place`, `neighbor_siege._snap`). Each
   mode reinvented it, so each feels slightly different.
5. **Picking the wrong thing.** `_grab_candidate` scores distance plus angle within ~2 m. In a warehouse aisle or
   next to your half-built mech, you'll grab the leg you already attached instead of the box you looked at. It
   needs a "what's under the crosshair" ray first, and a clear highlight.
6. **The carried part is a force spring** (`_carry`: 120·m stiffness, capped by strength). Heavy parts swing and
   lag, and **bump into the mech you're building on**, knocking it about. Building needs the held part to go
   non-colliding ("ghosty") near your own build stand.
7. **A red ghost drops the thing.** `put_down` with no room just lets go. In a build game, red must mean "nope,
   still in your hands".
8. **Tape picks the nearest centre, not what you aimed at**, and anchors the joint halfway between the two
   centres. Chaotic, which is fine for Bridge, but not for attaching an arm. Also `taped_group` scans every joint
   for every body (O(n²)): fine for 20 joints, not for 100.
9. **Missing hooks.** Siege's notes ask for `on_grab` / `on_release`, and for `on_use_held` to be called even when
   `allow_tape` is false. Modes currently diff `grab_target` every tick to notice a pickup.
10. **Puppets snap toward the newest snapshot** (`prop.gd`: exponential smoothing at 18/s, no time buffer).
    Under packet jitter, carried things and fast heavy bodies stutter. A ~100 ms interpolation buffer would make
    everything look smoother, mechs most of all.
11. **Bots use the legacy hand path.** A mech-building bot should call a server `attach()` directly, not fake
    button presses.

**Verdict:** the *grab* half is close (the overhaul fixed the worst of it). The *place* half is maybe 50% of the
way for a build-centred game. Items 1, 2, 3, 5 and 7 are the ones a player would feel in the first 10 seconds,
and they're all fixable in shared code. That's milestone 0, and it improves Bridge, Siege, Moving Day and Fire
Wars too.

---

## 3. Format

**Recommended: crews.** A crew of 1-4 builds and runs **one mech**. 2 to 4 mechs per match.

| Players | Crews |
|---|---|
| 2-3 | everyone solo (2-3 mechs) |
| 4 | 2 crews of 2 |
| 5-6 | 2 or 3 crews (2-3 each) |
| 7-9 | 3 crews of ~3 |
| 10-12 | 4 crews of ~3 |

Why crews and not solo mechs: 12 solo mechs is 12 build pads, a giant arena and a lot of bodies, and a solo
player has to drive *and* aim *and* fire. Crews split those jobs (that's how the controls stay simple), and crews
mean **blame** ("who put the couch on upside down?"). Listed as **Teams** in the vote menu. Rounds are
**best of 3**, Mario-Party style.

### Round flow
| Phase | Round 1 | Rounds 2-3 |
|---|---|---|
| **BUILD** | 90 s | 35 s "REPAIR & RETURN": your mech comes back as you built it (blueprint saved), every part restored, plus one fresh bonus box per crew. |
| **FIGHT** | up to 75 s | up to 75 s |
| Results | ~6 s | ~6 s |

A whole match is about 6 minutes. The fight ring shrinks after 45 s, so fights rarely go the distance.

---

## 4. The part catalogue

Every part arrives **flat-packed in a box** you carry from the warehouse shelves. When you snap the box onto
your mech it **unpacks with a POOF** into the real part (built from the Kenney `furniture` kit we already ship).
Paired parts come in **2-PACKs** and place both sides at once (that's the symmetry tool, see 6).

### The core (pick exactly one, it's the cockpit)
The first box a crew snaps onto its build stand becomes the core. The driver sits inside it.

| Product | Model | Sockets | HP | Notes |
|---|---|---|---|---|
| **FRÏJBØRG** fridge | `kitchenFridgeLarge` | 6 | high | The default. Slow, tanky. Door flaps open when hit hard. |
| **SPINNSÅK** washing machine | `washer` | 5 | medium | Squat, stable. Its special: the whole mech does a spin cycle (Jump, see 7). |
| **HYLLVÄGG** wide bookcase | `bookcaseClosedWide` | 8 | low | Most sockets, tall, tips over easily. For big ideas. |
| **KARTÖNG** cardboard box | `cardboardBoxClosed` | 4 | very low | Light and fast. Comedy pick. |

### Locomotion (works on **bottom** sockets)
| Product | Model | What it does |
|---|---|---|
| **STÜLLBEN** chair legs (2-PACK) | `chair` | Walks. Slow, stable, good grip. Jump = STOMP (shockwave that shoves). |
| **RÜLLA** office-chair bases (2-PACK) | `chairDesk` | Wheels. Fast, slippery, spins out on hard turns. Jump = boost. |
| **GUNGA** lounge-chair rockers (2-PACK) | `loungeChair` | Bounces. Every move is a hop; Jump = big hop (can land *on* people). |
| **SLÜMPA** single bed | `bedSingle` | A sled. Can't turn well, very hard to push out of the ring. |

### Weapons and arms (work on **side** sockets)
| Product | Model | What it does |
|---|---|---|
| **LAMPGRÄBB** desk-lamp arm (2-PACK) | `lampSquareFloor` (shortened) | A grabber claw. Fire = grab: **rips off whatever enemy part it closes on** and holds it. Fire again throws it. The star weapon: it reuses the grab verb. |
| **STÅNGKLUBB** floor-lamp club (2-PACK) | `lampRoundFloor` | Swings. Lots of knockback, little damage. |
| **HÄNGSPJUT** coat rack | `coatRackStanding` | Pokes forward. Long reach, damage on the tip. |
| **SÖFFSKÖLD** couch shield | `loungeSofa` | Blocks the side it's on. Heavy. Fire = shield bash. |
| **MIKROPANG** microwave cannon | `kitchenMicrowave` | Fires whatever is loaded in it. A crew member (or the gunner) stuffs junk in: a lamp, a plant, a teammate. Uses the existing throw physics. |
| **BÖMBASTIK** speaker | `speaker` | A cone of noise that shoves everything in front. Fun with voice chat: it plays the gunner's mic (see 12). |

### Top parts (work on **top** sockets)
| Product | Model | What it does |
|---|---|---|
| **FLÄKTA** ceiling-fan rotor | built from flat boxes | Jump = a short hover-hop and a slow glide. On a *side* socket it's a spinning blade instead. |
| **TVÅHÜVUD** TV head | `televisionVintage` | The head. Shows the crew's colour and the driver's name on screen. Use = HONK. If it's knocked off, the crew gets 2 s of static on a small HUD inset (just a joke, not blindness). |
| **KRUKA** potted plant | `pottedPlant` | A hat. Does nothing. Mandatory fame award if it survives the fight ("Plant Parent"). |

### Filler
- **KARTÖNG PLATTA** flat cardboard: armour plate, sticks anywhere with **free tape** (see 5). Cheap, light, soaks one hit.
- **TRÖNSTOL** toilet: a seat for a passenger (a 4th crew member rides here and can throw stuff out of it).

### The "wrong socket" rule (why nothing is wasted)
A part on a socket it isn't meant for still does *something*: legs on the top wave and kick (a weak club),
a lamp on the bottom becomes a pogo stick, a fan on the side is a blade. The part's *job* comes from the
socket region (bottom / side / top) and is shown on the ghost before you place it, so it's never a surprise.

### Budget
The core's socket count is the hard cap, plus **weight**: every part adds mass, and a heavy mech is slow
but hard to push out. The HUD on the build stand shows a simple SPEED and WEIGHT bar (placeholders in 11).

### The AS-IS BARGAIN BIN (gambling hook)
Every 20 s of the build, a conveyor in the middle of the warehouse drops a **SURPRISE BOX**. Open it on your
mech and it's a random part: often great (a golden LAMPGRÄBB that rips twice as hard), sometimes a single
screw that does nothing ("+1 SCREW"). It's in the middle so crews collide over it.

---

## 5. The joint / attachment system

### Snap sockets first, free tape second
- **Sockets** (the main way): every core and some parts carry socket points: local position, outward normal,
  region (bottom / side / top), and a mirror partner. Every part has one **plug** (where it attaches). Placing =
  plug onto socket, with the part's orientation chosen from a short list of valid turns at that socket (usually
  4). Exact, repeatable, and the same every time.
- **Free tape** (the creative escape hatch): Use while holding a flat cardboard plate (or any part) tapes it
  anywhere on the mech's surface, like today's place + tape. Taped-on things are **armour or dead weight only**,
  never functional, and they fall off more easily. This keeps the comedy of "we taped six boxes to the front"
  without breaking clarity.

Socket trees stay shallow: **core → part → at most one accessory** (a shield on the end of a lamp arm, a plant on
the TV). Deeper chains are where Besiege-style wobble and solver trouble start.

### During the build: frozen, no joints
The mech sits on a **build stand** (a scissor-lift pallet) on its crew's pad. While building, every attached
part is a **frozen** body at its exact socket transform. No joints exist yet. Nothing sags, nothing drifts,
nothing gets knocked by a carried box (held parts don't collide with your own stand; see 6).

### At fight start: bake into one body (Robocraft-style)
The server **bakes** each mech: the core plus everything socketed becomes **one RigidBody3D** with one
CollisionShape3D per part (simple boxes/capsules as today) and the Kenney meshes as visuals. Mass and centre of
mass come from the parts. This is the key technical decision:
- one body per mech means **one snapshot entry per mech**, not 15;
- it can't explode or wobble apart by accident;
- the arcade driving of `vehicle.gd` (turn toward the stick, grip, boost) can drive it.

**Moving bits are animated, not simulated.** Legs walk, wheels spin, rockers rock, the fan turns: all of it is
client-side animation driven by the mech's speed and a few state bits in `net_flags`. The physics shape stays
put. That's how Robocraft and most car games do wheels too.

### Where real joints are used: weapons only
Weapons that swing (club, claw, spear, shield bash) are **separate rigid bodies hinged to the baked mech** with a
**Jolt-backed `HingeJoint3D` with its motor on** (target velocity + max impulse), or a `Generic6DOFJoint3D` with
one angular motor for two-axis arms. Fire = drive the motor to the strike angle, then back. That gives real
physics hits (the funny part) on at most 4 bodies per mech.
- **Mass ratio:** a 3 kg lamp hinged to an 80 kg fridge jitters. Give weapon bodies a mass floor (~15 kg)
  and extra inertia, and cap motor impulse.
- **Collision:** a weapon ignores its own mech (collision exception), so it can't punch itself.
- **Solver:** if the hinges still jitter, raise Jolt's velocity/position solver steps a little in project settings
  and test the cost. Lab `mechs_bake` measures it.

### The wobble (comedy without the cost)
A baked mech is rigid, so the jiggle is **visual**: each part's mesh hangs on a little client-side spring
(offset by the mech's acceleration and hits). Loose parts (see the allen key in 9) jiggle a lot. It costs no
physics and no network, and it reads as "this is held together with hope".

### Break-off
When a part's HP reaches 0 (or a WOBBLY part takes any big hit), the server **un-bakes it**: its shape is
removed from the mech, and a normal prop entity spawns at the same transform with the mech's velocity plus a
kick. **Robocraft rule:** everything attached through that part goes with it (an arm and the shield on it).
The mech's mass and centre of mass update, so losing a leg makes it limp and tilt.

---

## 6. The building UX in detail

This is the heart of it. Target: **look at a socket, tap, done**, with zero doubt about the result.

1. **Pick up.** Look at a box on a shelf, the crosshair outline turns white, tap grab. The box flies to your
   hands (the existing magnet). Ray-first picking: what's under the crosshair wins over what's closest.
2. **Sockets appear.** While you hold a part, every free socket on *your* mech shows a small glowing stud,
   coloured by region (bottom / side / top). Only while holding; no clutter otherwise.
3. **Ghost.** Look at your mech: the ghost **snaps to the socket nearest your crosshair ray** (within ~3 m),
   showing the part's **real model** in translucent green, plus a one-word job tag on the ghost: "WALK", "CLAW",
   "SHIELD", "CLUB (wrong spot)". Computed **on your own computer**, every frame, so it never lags.
   - Look away from the mech: the ghost falls back to "set it down on the floor" (today's behaviour).
   - Red ghost = can't go there (socket taken, too heavy, enemy mech). **Red never drops it.**
4. **Rotate.** Q / LT cycles the valid turns at that socket (usually 4). The ghost turns instantly with a tick
   sound. No free rotation on sockets; it can't be "slightly wrong".
5. **Place.** Tap grab. The part **zips from your hands to the ghost in 0.12 s** (visual tween on clients), the
   box **POOFs** open into the furniture, and a satisfying *KLÖNK* plays. The server checks the same plan with
   a small tolerance and commits it; if the server disagrees (someone took the socket first), the part stays
   in your hands with a "TAKEN!" bonk.
6. **Symmetry.** 2-PACKs place both halves on mirrored sockets in one tap. The mirror ghost shows fainter on the
   other side. If the mirror socket is taken, only one half goes on and the other half stays in your hands.
   (No mirror toggle, no new button.)
7. **Undo = grab it back.** Grab any part on your mech and it pops off into your hands (as its box again, so it
   can be re-placed). That's undo *and* rearranging. No undo button, no history to explain.
8. **Free tape.** Use while holding = tape it where the free ghost shows, anywhere on the hull (armour only).
9. **Test drive.** A big **TEST** lever on every build pad. Pull it (Use) and the stand drops the mech for
   **6 seconds**: it's baked, the driver seat is live, anyone in it can walk it around the pad (a low fence keeps
   it in) and swing weapons. Then the lift catches it and it un-bakes, exactly as built. (Besiege's simulate
   toggle, done as a physical lever.) While it's testing, nobody can attach parts.
10. **The instruction manual.** Every pad has a giant **wordless picture manual** on an easel: 6 pictogram steps
    for a sensible mech (fridge, 2 chair legs, 2 lamp claws, TV head). It's the tutorial: the next step's
    socket pulses gently if your crew is following it. Comedy:
    - step 4 shows a little stick figure crying next to the box;
    - step 6 is always "?";
    - at the end of the build, the HUD says "**3 SCREWS LEFT OVER**". They don't do anything. Probably.
11. **Held parts don't bump your mech.** While you're on your own pad, the carried box ignores collisions with
    your stand and mech. You can't accidentally knock your own build.

### Why on foot instead of a build cursor
A free-flying build camera (Besiege, Main Assembly) is more precise, but it kills the party: you can't see
your friends, steal, collide or blame. With the socket snap + client ghost + red-never-drops rules, on-foot
building is precise enough, and walking to the shelves is where the hijinks happen.

---

## 7. Controls (no new buttons)

The mech has **seats**, like Hot Tub Rally. Use at a seat to climb in; Use again climbs out.

| Seat | Who | Stick / camera | {slap} | {jump} | {grab} |
|---|---|---|---|---|---|
| **DRIVER** (in the core) | first in | stick drives (turns toward the stick, like karts and carts); camera free | ram (a short charge) | locomotion special: stomp / boost / big hop / hover | — |
| **GUNNER L / GUNNER R** | next two | camera aims that side's weapons | fire / swing | weapon special (claw throw, shield bash) | — |
| **MECHANIC** (on the back, or the TRÖNSTOL) | 4th | walks around on the mech's back deck | normal slap | jump off | grab: carry parts back on, the allen key, junk for the MIKROPANG |

- **Solo crew:** the driver also fires every weapon with {slap}, aimed by the camera.
- **Two crew:** driver + one gunner who owns all the weapons.
- An empty gunner seat means that side's weapons swing on their own when an enemy is close (weakly), so a
  missing friend never leaves a mech helpless.
- No keybinding. A part's job comes from its socket; its button comes from the seat.

The **mechanic** is the fun seat: they can hop off, run to a broken-off part, carry it back and tape it on
mid-fight (free tape only, so it's armour, not a functioning leg). Or they can jump onto an *enemy* mech and
start pulling things off (see 9).

---

## 8. Damage, arena and win condition

### Damage
- Each part has HP (shown as cracks and a darker tint, no numbers). Hits deal damage by the impact speed
  between the weapon body and the part, the way `prop.gd` already takes damage from sudden velocity changes.
- Parts at 0 HP break off (with everything hanging on them). The **core** has the most HP. Core at 0: the
  mech **flat-packs itself** (collapses back into a pile of boxes) and the crew pops out as ragdolls.
- Losing locomotion doesn't stop you: a legless fridge scoots along on its belly at quarter speed. Funny, not
  final.

### The arena: THE SHOWROOM FLOOR
A round showroom stage in the middle of the warehouse, with kitchen displays round the edge.
- **Ring-out:** off the stage edge into the **ball pit of returned items** = out. This is the main way to win
  (clear, fast, Gang-Beasts funny).
- **The ring shrinks** after 45 s: the outer floor tiles fold up into flat-pack boxes one ring at a time.
- **Hazards** (one at a time, each with a callout): a reversing **forklift** crossing the stage, a **display shelf**
  that tips over, and the **"Price drop!"** spotlight where loose parts double their value (see scoring).
- Players popped out of a dead mech run around on foot: they can grab loose parts and throw them at
  enemies, or climb onto a friendly mech as a spare mechanic. Nobody sits out.

### Winning a round
**Last mech standing** (not flat-packed and still on stage). If the timer runs out, the mech with the most
of its own HP left wins. Win 2 of 3 rounds to win the match.

Awards (fame/shame): "Most parts ripped off", "Fell off on its own", "Plant Parent" (hat survived),
"Built it backwards" (most parts on wrong sockets), "Thief of the Year" (most parts stolen in the build).

---

## 9. Hijinks

- **Steal from the shelves:** there are never quite enough of the good boxes. The bargain bin is in the middle.
- **Steal from their mech during the build:** walk onto their pad and grab a part off their mech. It pops off
  as a box and you can run off with it. Rule: you can't steal the core, and their crew sees a big
  "THIEF!" over you. Stolen parts snap onto your mech fine. (Bridge's wall lesson: an open build area is fine
  here because the build is short and stealing *is* the game.)
- **The wobbly allen key:** each pad has one **ALLEN KEY** (a tool prop, so it uses the existing tool hook:
  hold {slap} while pointing it at a part). On your own part: tightens it (gold bolts, +50% HP). On an enemy part:
  **loosens** it (it goes WOBBLY: jiggles visibly, and falls off at the first big hit). Untouched parts are fine.
  The allen key itself is slightly bent: it works 80% of the time and the other 20% it spins in your hand with a
  sad squeak. Only one per pad, so it gets stolen too.
- **Sabotage the manual:** grab the instruction manual easel and turn it upside down. Their next-step hint
  now points at the wrong socket. (Their crew can turn it back.)
- **Fight-time:** the claw rips parts off and throws them back; a mechanic can jump onto an enemy mech and pull
  a part; ejected players throw parts at enemy gunners.

---

## 10. HUD and prompts (placeholders only)

Keep it quiet: no popups for routine actions, one callout at a time for phase changes and hazards.

- Build phase top bar: `BUILD {time}  |  SPEED ▮▮▮▯▯  WEIGHT ▮▮▯▯▯  |  {crew name}`
- Prompts (via `prompt_for`, using placeholders):
  - holding a part, green ghost: `{grab} Attach (WALK)   {rotate} Turn   {use} Tape it on`
  - red ghost: `Can't go there (socket taken)`
  - looking at your own part: `{grab} Take it off`
  - looking at an enemy part: `{grab} Steal it!`
  - at a seat: `{use} Drive` / `{use} Gunner (left)`
  - at the lever: `{use} TEST DRIVE (6 s)`
  - holding the allen key: `{slap} Tighten` / `{slap} Loosen theirs`
- Fight HUD: one row per mech with its colour, a core health bar and a part count ("9/12 parts").
- Callouts: `ASSEMBLE!` (build starts), `10 SECONDS! Somebody read the manual`, `FIGHT!`, `THE FLOOR IS FOLDING`,
  `{crew} got FLAT-PACKED`.
- How-to-play card (3 lines): "Grab boxes from the shelves and snap them onto your fridge. The spot decides the
  job: legs underneath, arms on the sides. Then fight: knock the others off the stage."

---

## 11. Bots

- **Building: bots follow the instruction manual.** Literally: the manual's 6 steps (plus a couple of other
  preset blueprints) are the bot's plan. It walks to the shelf with the next part, carries it, and calls a
  server `attach(part, socket, turn)` directly (not fake button presses, so they don't depend on the hand
  path; see gap 11). Bots are slower than people on purpose (2-3 s pause per part, looking confused at the
  manual).
- Bots steal sometimes: if a bot's next part is missing from the shelves and an enemy has one, it goes and takes it.
- **Fighting:** the driver bot heads for the nearest enemy, keeps away from the edge (raycast checks at the
  stage rim), rams when lined up with an enemy that's near the edge. A gunner bot swings when an enemy part is
  in reach and aims the claw at the enemy's most-damaged part.
- Empty crews in small lobbies: one bot crew so there are always at least 2 mechs.

---

## 12. Networking and performance

What we sync and how, using what the game already does:

| Thing | How | Cost |
|---|---|---|
| Parts on shelves, carried boxes | normal prop entities in the 30 Hz snapshot | up to ~60 props; same as Moving Day |
| Parts on a mech during the build | **frozen**, so the snapshot skips them (it only sends things that moved) | ~0 |
| The blueprint (which part on which socket, which turn) | a small packed byte array per mech (3 bytes per part), sent **reliably only when it changes**, like Line Tower Wars' grids. Every peer rebuilds the visuals from it, and computes ghosts from it. | tiny |
| A baked mech in the fight | **1 snapshot entry** + state bits in `net_flags` (moving, special, which weapons are swinging) | 4 entries |
| Weapon bodies | 1 entry each, ≤4 per mech | ≤16 entries |
| Broken-off parts | normal props, despawn after 10 s or when they fall in the ball pit | ~20-40 entries at peak |
| Crew members | already synced as players | 12 |

Peak in a fight: about **50-70 moving entities**: 2-3 snapshot packets per tick, ~70 × 36 bytes × 30 Hz
≈ 75 KB/s per client, ~0.9 MB/s out of the server for 12 players. That's in line with the busiest current
modes. Physics: 4 compound bodies + 16 hinged weapons + ~40 loose props is light for Jolt.

**What we will NOT do:** simulate every part as its own jointed body (a Besiege mech of 15 parts × 4 mechs =
60 bodies and 60 joints in one constrained pile, all fighting, all in the snapshot). That's where it jitters,
explodes and lags.

**Speaker part + voice chat:** BÖMBASTIK plays the gunner's live voice through the mech (with a voice effect
from the voice-effects work that's in progress). Optional, cut it if the voice code doesn't make it easy.

**Puppet smoothing:** a baked mech is heavy and fast. If the current exponential snap stutters, a ~100 ms
interpolation buffer for puppets (in the foundation milestone) fixes it for every mode.

---

## 13. Labs

Each one a `--lab=` scenario run by `./lab.sh`:

1. **`mechs_snap`** – a scripted player carries every part type to every socket, aiming up to 20° off and at
   two distances. Pass: it lands on the intended socket every time, at the exact transform (error < 1 mm,
   < 0.5°), and the **client's ghost equals the server's result** on every try. The red-ghost case keeps the
   part in hand.
2. **`mechs_bake`** – build the manual's mech and three weird ones (bookcase on rockers, cardboard box with 4
   claws, legs on top), bake, drive 10 s on flat floor and over a ramp, swing every weapon. Pass: no NaN, no
   flip that the self-righting can't fix, top speed within ±15% of the table, weapon hinge jitter under a
   threshold, physics tick under a time budget.
3. **`mechs_breakoff`** – hit an arm with a known impulse. Pass: the arm and the shield on it detach together,
   mass and centre of mass update, a WOBBLY part falls off at the first big hit, a core at 0 flat-packs and
   ejects its crew.
4. **`mechs_brawl`** – 4 bot crews, a full best of 3. Pass: every round ends inside its time, someone wins,
   bytes per second per client under budget, no stuck mech (out-of-bounds check), bots finish a mech in the
   build time.

Plus foundation labs from milestone 0: `place_latency` (the ghost is computed client-side and matches the
server), `place_pick` (in a cluttered pile, the crosshair target is what gets grabbed).

---

## 14. Milestone build plan

### M0: "Perfect placing" foundation (shared code; helps the whole game)
Owned by whoever owns `player.gd` at the time (coordinate with the orchestrator; it's a core file).
1. **Client-side ghost.** Compute `place_plan` on the holder's own computer every frame from synced state
   plus the local camera (Bridge already does this); the server re-runs it on commit and accepts within a
   tolerance. Drop the 20 Hz ghost stream.
2. **A shared snap module** (`scripts/snap.gd`): sockets (pos, normal, region, mirror partner, allowed turns)
   declared in prop data; one `plan()` that tries sockets first, then the surface fallback; one `commit()`.
   Port Bridge's stakes/piers and Siege's hut slots to it, so all build modes feel the same.
3. **Real-model ghost** (the part's mesh in translucent green/red), not the AABB box.
4. **Red never drops.** A tap on a red ghost keeps it in your hands with a "bonk".
5. **Ray-first picking** with a clear outline on the grab target.
6. **Placement juice:** 0.12 s zip-to-ghost tween, a snap sound, a tiny settle bounce.
7. **"Build hands":** a mode can flag areas where a held part ignores collisions with certain bodies.
8. **Hooks:** `on_grab`, `on_release(thrown)`, and `on_use_held` called whenever the mode has it.
9. **Puppet interpolation buffer** (~100 ms) for props and players.
10. Labs `place_latency`, `place_pick`, plus re-running every existing mode's labs.

Gate: a playtest of Bridge and Siege where nobody complains about placing.

### M1: Build-only prototype
Warehouse shelves, 2 build pads, the fridge core, 4 part types, sockets, 2-PACK mirroring, grab-to-undo, the
TEST lever (baked drive for 6 s). No fight.
**Gate: is 90 s of building with friends fun on its own?** If not, stop here and rethink; the fight can't save
a bad build.

### M2: Bake and drive
All cores and locomotion types, driver seat, arcade driving on the baked body, the visual wobble, lab
`mechs_bake`.

### M3: Fight
Weapons with motored hinges, part HP, break-off with the connectivity rule, flat-packing, the showroom stage,
ring-out, the shrinking floor, labs `mechs_snap` and `mechs_breakoff`.

### M4: Crews and hijinks
Gunner and mechanic seats, stealing from pads, the allen key, the manual (with sabotage), the bargain bin,
MIKROPANG loading, awards.

### M5: Bots and polish
Manual-following bots, fight AI, `mechs_brawl`, how-to-play card, callouts, sounds (KLÖNK, POOF, the sad
allen-key squeak), vote-menu picture, blueprint carry-over between rounds.

---

## 15. Risks and open questions (with my recommended answers)

| # | Question / risk | Recommended answer |
|---|---|---|
| 1 | DESIGN.md cut this for complex controls. Is it still too complex? | No, if we keep the three rules: no keybinds, the socket decides the job, seats split the controls. M1's gate checks the building, M2-M3 playtests check the driving. |
| 2 | Building on foot vs a build-cursor mode? | **On foot**, with socket snapping and the client ghost. A cursor is more precise but loses the stealing and collisions. |
| 3 | Real jointed mechs (Besiege wobble) or baked rigid ones? | **Baked** body, real hinges for weapons only, visual wobble for the jiggle. Real joints everywhere won't sync or stay stable at 12 players. |
| 4 | Will building be fun or a chore? 90 s may be long. | Make M1 a pure building playtest. If 90 s drags, cut to 60 s and give fewer sockets. |
| 5 | Crews vs solo? | **Crews** (solo only at 2-3 players). Solo mechs at 12 players are too many bodies and too many controls per person. |
| 6 | Unclear objective (the Bomb Squad lesson)? | The objective is two words per phase: BUILD, then KNOCK THEM OFF. Ring-out is visible. The manual teaches building. |
| 7 | Stealing from pads could feel mean or let one thief wreck a crew. | Can't steal the core; the thief gets a big "THIEF!" label; a stolen part counts for the thief's award. If it's too strong, a stolen part comes back after 15 s. |
| 8 | Does it fit the `games/` add-on kit (one folder, 30-75 s rounds, no engine edits)? | **No**, it's a core mode (`scripts/modes/furniture_mechs.gd`, like Line Tower Wars): it needs the M0 snap module and baked bodies. Build phase 90 s is longer than the kit's rule. |
| 9 | Hinge jitter between light weapons and a heavy core. | Mass floor on weapon bodies, capped motor impulse, a collision exception with its own mech, measured in `mechs_bake`. |
| 10 | Snapshot load in the fight. | Budgeted at ~75 KB/s per client (see 12). Despawn debris after 10 s, cap loose debris at 40. |
| 11 | Mechs might stalemate (two shields bumping). | The shrinking floor after 45 s, rams, and the forklift. Time-out goes to the most HP left. |
| 12 | Should blueprints persist between matches (a saved favourite mech)? | Not in v1. Keep it between rounds of one match only. Maybe later as a cosmetic shop feature. |
| 13 | Trademark: the parody store. | Made-up name (KLÖNK), our own colours (orange/teal), no real logo or product names, made-up pseudo-Scandinavian product names. Avoid blue/yellow and meatballs. |
| 14 | M0 touches `player.gd` while other sessions are in it. | Do M0 as its own branch through the orchestrator, after tonight's look-* sessions merge. It's worth doing even if mechs never ships. |

---

## Decisions made (on the user's behalf, per CLAUDE.md "decide, don't wait")
- Store: **KLÖNK Home Warehouse**; title SOME ASSEMBLY REQUIRED.
- Format: crews, 2-4 mechs, best of 3, 90 s build then 35 s repairs, fights up to 75 s.
- Physics: baked one-body mechs, motored hinges for weapons only, visual wobble.
- Building: on foot, sockets first, free tape for armour only, the socket region decides the job.
- Win: last mech on stage; ring-out is the main kill.
- It's a core mode, not a `games/` add-on, and it starts with the shared M0 placing foundation.

---

## Pitch (for your phone)

1. **SOME ASSEMBLY REQUIRED:** crews raid the KLÖNK flat-pack warehouse and snap furniture onto a fridge.
2. Legs go underneath, lamp claws on the sides, a TV for a head; the spot decides what a part does.
3. Look at a socket, tap, KLÖNK: a real ghost, no lag, grab it back to undo, pull the lever to test drive.
4. Then the fridges brawl on the showroom stage: claws rip parts off, and the first mech off the edge loses.
5. Steal their legs, loosen their bolts with the bent allen key, and blame whoever skipped step 4.
