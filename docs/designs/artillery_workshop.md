# Artillery workshop: a turn-based team artillery mode (design only)

Written 2026-12-05 after the owner played Worms W.M.D with friends:

> "Let's workshop how to create this game mode with all the mechanics and amount of abilities (maybe considering
> new mechanics added by newer Worms games, but I haven't played anything other than Worms WMD)."

**Owner correction (same day):** move away from the suburban/yard/kids theme. This mode gets its **own adult
setting**, and its arsenal is built on **real-world weapon types** (generic designations, no brand names), plus
absurd, destructive super-weapons of our own.

**Status: design only, nothing built.** This is in the genre of Worms (turn-based team artillery, destructible
terrain, a huge arsenal, rope swinging, crates, wind, water), but it's **our own game**. It has its own name,
setting, characters, specials and look. Nothing here uses Worms names, the worm characters, Worms' signature
weapons (no holy grenade, sheep, banana, donkey, old woman or anything like them), or its art, sound or levels.
Generic real weapons (a bazooka, a frag grenade, an airstrike) belong to every war game. The *specials* are ours.

Sections: 1 research, 2 setting and name, 3 the 2D/3D question, 4 core loop, 5 terrain, 6 movement and utilities,
7 arsenal, 8 crafting/vehicles/buildings/guns, 9 crates/mines/barrels/wind/water, 10 schemes, 11 bots,
12 netcode, 13 scope and phasing, 14 open questions, 15 sources.

---

## 1. Research: what we're learning from

### 1.1 Worms W.M.D (2016), the game the owner played
- **Turns.** Teams take turns. Each turn one team moves one worm with a clock: 45 s is the series default, and
  hosts often pick 30-60 s. Firing your one shot (or using most weapons) ends your aiming time. Then a short
  **retreat time** (about 3 s) lets you scuttle into cover before the turn passes. Some utilities (girder, rope,
  jetpack, teleport) don't end the turn, so you can chain movement into a shot. Matches are rounds with a
  **round clock**. When it runs out, **sudden death** starts: the water rises every turn, and depending on the
  options everyone may drop to 1 HP.
- **Movement and utilities.** Walk, a forward jump, a backflip and fall damage. Utilities: ninja rope (swing,
  reel, let go and re-fire, and in the classic games you can shoot while hanging), bungee, jetpack (limited
  fuel), parachute (drifts with wind), girder (place a beam, rotate it), teleport, low gravity, fast walk, laser
  sight, invisibility, freeze, skip go, surrender, select worm, double damage, crate spy and crate shower.
  Ropes and jetpacks make up most of the skill ceiling.
- **Arsenal, about 80 weapons and utilities.** Grouped by mechanic: launched shots hit by wind (bazooka, homing
  missile, mortar, homing bird), fuse throwables with 1-5 s fuses and low/high bounce (grenade, cluster, a
  big-blast "holy" grenade, a petrol bomb, a dodgy phone battery that may go off any time), walking explosives
  (a sheep that hops, a flyable super-sheep, a mole that digs, a skunk with gas, an old woman who wanders, stampeding
  cows), guns (shotgun with 2 shots, uzi, minigun, handgun, sniper), melee (fire punch uppercut, prod, baseball
  bat, a dragon-ball punch, kamikaze, a battle-axe that halves HP), airstrikes (air strike, napalm, mine strike,
  mail strike, carpet bomb), placed explosives (dynamite, mines, a vase that shatters), terrain tools (blowtorch,
  drill, girder) and "supers" (a nuclear test that poisons everyone and raises the water, an earthquake, the
  apocalypse rain of meteors, a scales-of-justice HP equaliser, a concrete statue that bounces through
  everything).
- **Crafting (new in W.M.D).** Special crates drop **parts**, and you can also scrap weapons into parts. You craft
  upgraded versions of weapons ("electric", "pie", "holy mine" and so on) **at any time, even during someone
  else's turn**. Reviewers praised it. Its real value at a party: it gives you something to do while you wait.
- **Vehicles (a series first):** a tank, a helicopter, a mech and more. You board them, they have their own
  weapons, and they can be destroyed.
- **Mounted guns:** a machine gun, sniper, mortar, flamethrower and a craft-only "dubstep" gun stand on the map.
  You walk up and use them. They hit harder than hand weapons and can be destroyed.
- **Buildings:** enterable interiors that hide worms. IGN's complaint: it was hard to tell which buildings could be
  entered and where the doors were.
- **Map stuff:** crates (weapon, health, utility, crafting parts) parachute in. Mines are scattered, some of them
  duds. Oil drums burn. Wind changes each turn. Water or the map edge is instant death. W.M.D added night maps,
  fire, poison, and drowning as a big comedy moment.
- **Options:** turn time, retreat, round time, sudden death type, starting HP, worms per team (up to 8), teams (up to
  6), crate odds, mine fuses and duds, and per-weapon ammo and delay (some weapons are locked for the first N turns).
  AI comes in difficulty levels.
- **Why it's fun with friends:** the 30 seconds when one person is on the spot and everyone watches. Big
  slapstick deaths (knocked into the water by a pathetic prod). Revenge chains. The silly weapon you've been saving.
  Overkill. A "one HP left, cowering" worm. Drinking-game friendly downtime.

### 1.2 What the other Worms games did

| Game | What it added or did differently | Borrow? |
|---|---|---|
| **Armageddon (1999)** and its online scene | Rope mastery (shoot while swinging, chains of rope shots). Above all, a **scheme culture**: community rule sets. *Shopper* (start with almost nothing, rope round an indestructible map grabbing crates), *BnG* (bazooka and grenade only: pure aim skill, worms anchored), *Elite* (short turns, fast flood), rope races (no combat, just a race). **Forts** (each team in a castle, no crossing). The 2024 Anniversary Edition is a remaster of this, with 6-player online. | **Yes: schemes as named, one-click presets** (section 10), and the rope as the skill ceiling. |
| **Worms 3D (2003), Forts, Mayhem, Ultimate Mayhem** | True 3D deformable terrain (voxels). Reviews agree it went wrong in three ways: **the camera** (stuck behind terrain, cut away from your shot), **aiming** (hard to judge distance and power in 3D, a first-person aim view that felt wrong) and **less destruction** (tunnelling and crater play mostly gone). Worms 4 Mayhem added a **weapon factory** (build a custom weapon from a body, a payload and a trajectory). *Forts: Under Siege* added buildings you build and defend. | **Learn what not to do** (section 3). The weapon factory is a phase 3 idea. |
| **Revolution (2012)** | **Physics objects** (barrels that roll, containers of water, fire or poison, a telekinesis utility). **Dynamic water** that flows into craters (water bombs, a water pistol, a plug hole to drain it). **Four classes:** Soldier (plain), Scout (small, fast, jumps far), Heavy (slow, hard to move, hits further), Scientist (heals the whole team 5 HP a turn while alive). | **Classes: yes**, as squad roles (scheme option). **Physics props: yes**, cheap with our tech. **Water: phase 3**. |
| **Clan Wars (2013) / Battlegrounds (2014)** | Clans and leagues, a level editor, 65 weapons (10 new), more dynamic water, day/night within a level. | Day/night cosmetics only. |
| **Rumble (2020)** | **Real time**, no turns: deathmatch and battle royale, up to 32 players, respawns, loot chests, weapons dropped by the dead, a **grapple gun** you can fire weapons from while swinging, a rocket shield. Critics: no destructible terrain, far fewer weapons, the classic weapons were rebalanced but the feel was gone. Deathmatch was more fun than battle royale. | **A real-time variant for 7-12 players** (phase 3), and the grapple you can shoot from. |

### 1.3 Other artillery games
- **Scorched Earth (1991), Pocket Tanks.** Tanks, one-click arcs, money between rounds to buy weapons, and
  Pocket Tanks' **weapon draft** (players take turns picking weapons before the match). A draft is a neat fair
  way to build an arsenal.
- **GunBound.** 2 teams of up to 4. **Turn order by delay:** every shot and item adds "delay", and the lowest
  total goes next. Big shots (the SS shot) cost so much delay that your next turn comes later. Teleport and the
  dual shot have their own delay costs. This is elegant balancing for supers.
- **ShellShock Live.** 200+ weapons, an XP/upgrade loop, random weapon slots, crates for extra slots, and a
  **shot-type option (one / team / all shoot)** for simultaneous volleys. Its lesson: lots of small variations on
  "a projectile that splits" stay fun if each one looks and sounds different.
- **Angry Birds-style physics.** Structures of stacked blocks that collapse. Comedy comes from the falling
  junk, not the explosion.

### 1.4 The ideas worth taking (shortlist)
1. **Off-turn things to do** (W.M.D crafting): the biggest problem with up to 12 people is waiting.
2. **Named schemes** (Armageddon): one button picks a whole, tested rule set (Shopper, BnG, Forts).
3. **Team turns where several people act at once** (ShellShock's team-shot): makes 12 players workable.
4. **Classes** (Revolution): give each squad member a body that plays differently.
5. **Delay-priced supers** (GunBound): a big weapon pushes your next turn back, instead of the weapon just being rare.
6. **Physics junk** (Revolution, Angry Birds): loose props that tumble and crush, which our grid physics handles cheaply.

---

## 2. Setting and name

Each option is a grown-up war setting with dark humour, not a toy war. All three suit "warring teams on
destructible islands".

| Option | The pitch | Pros | Cons |
|---|---|---|---|
| **A. HOSTILE TAKEOVER** (recommended) | Rival **private military companies** bid for the same contract: a chain of disputed volcanic islands, an abandoned oil rig, a half-sunk port. The client watches from a yacht offshore and pays whoever is left standing. You play **yourself** (your SmuckoDome avatar in tactical gear) as the company's CEO-in-the-field. Your squad is generated contractors in your company's colours with call signs ("Padre", "Two-Fingers", "Dutch", "The Accountant"). | Real weapons fit naturally (PMCs buy anything). The humour is corporate-speak meets war crimes: "synergy", invoices, HR, insurance, a "golden parachute" super. Adult without being grim. Any map theme works (they go wherever the contract is). | The corporate gags need good writing to stay funny. |
| **B. THE COUP** | A tiny island dictatorship falls apart. Each team is a general's faction (medals, sunglasses, a moustache), fighting over the presidential palace islands. Cold War surplus weapons. | Strong satire, a very clear look (olive drab, gold braid, propaganda posters). | Narrower map variety (all tropical palace islands). Political satire can land badly at a party. |
| **C. SCORCHED ISLES** | After the bombs, raider crews fight over the last scraps of land in a flooded, irradiated sea. Junk-built weapons, war paint, salvage. | Crafting fits perfectly (everything is salvage). Grim, loud and adult. | Post-apocalypse is crowded (Mad Max, Fallout) and it's the bleakest tone for a drinking game. |

**Recommendation: A, HOSTILE TAKEOVER.** Every player runs a company of contractors. Your avatar leads; your
contractors wear your colours, so you can tell whose squad is whose at a glance. The gags come from corporate
war-for-profit (the sudden death is the "Scorched-Earth Clause", a health crate is "the dental plan").

**The look** (follows the art direction's "hero" stylized, detailed look, not toys): hard sun, smoke, sea spray.
Gritty, chunky military kit with real detail. A backdrop per map: the client's yacht on the horizon, a burning
tanker, circling gulls, a lighthouse. The terrain is a cross-section of the island: black volcanic rock and jungle
soil on top, then sand and clay, then old bunkers, buried pipes and bedrock. Units are your avatars and
contractors at full scale (1.7 m); the maps scale to them.

---

## 3. The key question: 2D, 3D or a hybrid

| | **Full 3D destructible** (Worms 3D style, voxels/SDF) | **2.5D side-on slice** (W.M.D's feel, rendered in 3D) | **Hybrid** (3D world, play on a few depth "lanes") |
|---|---|---|---|
| Fun | Exploration and flanking, but the crater and tunnel play mostly goes, as it did in Worms 3D | All of the genre's proven fun: tunnels, knocking people into the sea, rope swings, "I can see the shot" | Lanes add depth, but players can't tell which lane a thing is in |
| Readability | Poor: things hide behind terrain, and depth is hard to judge | **Excellent**: everyone sees everything | Medium |
| Aiming | The hard part: two angles plus power in 3D, judged by eye | **One angle plus power**: learnable, readable, and the bots can solve it | Angle plus power plus lane |
| Camera | Worms 3D's main failure: behind walls, cuts away from your shot | Side-on: follows the action and pans/zooms, nothing in the way | Has to show the lanes |
| Netcode | Big voxel deltas, collision rebuilds on every peer | **Tiny**: one crater event (x, y, r) per blast | Small |
| Destruction cost in Godot | High: voxel meshing plus concave collision rebuilds in GDScript, a hitch at every blast, Jolt trimesh rebuilds | **Low**: a 2D grid, rebuild a few mesh chunks, no physics colliders needed (section 5) | Medium |
| Bots | Hard (3D search, line-of-fire through voxels) | **Easy**: sample a 2D arc against a grid | Medium |

**Recommendation: 2.5D.** Everything is 3D-rendered (avatars, lighting, smoke, the islands, debris flying out
towards the camera), but all **play happens on one plane** (z = 0). The camera looks at the slice from the side
with a long lens (about 30° FOV, far back), so it's nearly flat, but it keeps 3D lighting and parallax in the
backdrop. Worms 3D's problems all come from the third dimension, and the genre's fun doesn't need it.

**What this costs us:** the mode doesn't use SmuckoDome's orbit camera or player.gd movement (section 5.3 says why).
Characters, looks, cosmetics, audio, world buttons, LevelSeed and the pregame are reused.

---

## 4. Core loop

### 4.1 Companies and team sizes (2-12 players)
A **company** is one human (or bot) and their contractors. The number of units is set by the scheme and scaled by
player count, so a match has about 12-24 units on the field:

| Humans | Default layout | Units each | Turn type |
|---|---|---|---|
| 2-4 | free-for-all companies | 4 | classic |
| 5-6 | free-for-all companies | 3 | classic |
| 6-8 | 2-4 teams of 2 (allied companies, a "joint venture" with shared colour trim) | 3 | classic or **tag team** |
| 9-12 | 2 teams of up to 6, or 3 teams of 4 | 2 | **tag team** |

### 4.2 Turn types
- **Classic.** Companies take turns in a fixed order. On your turn you move one unit: the next unit in your
  rotation, or any one you choose if the scheme allows it. You get one shot, then retreat. With 4 humans and
  30-second turns, you play about every 2 to 2.5 minutes.
- **Tag team (recommended when there are 7 or more people).** On a *team's* turn, **every human on that team acts
  at once**, each with one of their own units, all on the same clock. Each person fires once and retreats on
  their own. The turn ends when everyone has fired and retreated (or the clock runs out) and the world has
  settled. This is the chaos we want: six teammates firing at once, the ground vanishing under a friend you didn't
  see, friendly fire. You wait at most one or two team turns.
  - *Fairness with uneven teams:* every team gets the same number of shots per turn (the size of the biggest
    team). Extra shots go to the smaller team's players in turn (that player gets a second unit, and so a second
    shot, this turn).
- **Delay order (scheme option, GunBound).** Each weapon has a delay cost, and the company with the lowest total goes
  next. Supers cost a lot of delay, so whoever drops the Kinetic Rod waits longer for their next go.

### 4.3 The turn, step by step
1. **Start (2 s):** the camera flies to the active unit, supply drops may fall, the wind changes, and the windsock
   swings to show it.
2. **Your time (30 s default, scheme 15-60):** walk, jump, use utilities (most utilities don't end the turn), pick
   a weapon, aim, fire.
3. **Retreat (3 s default; 5 s after a placed explosive):** you can still move but not fire.
4. **Settle:** the turn waits until every projectile, unit and prop is at rest and every fuse is spent (capped at
   10 s, then everything is frozen). Damage then **pops up over heads all at once** (W.M.D's satisfying
   "tally"), and the dead do their death gag: the body drops, and a small pine box with the company logo lands on
   the spot (it stays as a bit of terrain until blown away). A unit that falls in the sea gets a shark fin
   circling it.

### 4.4 Health, death, timers, sudden death
- **100 HP a unit** (scheme 50-200). Fall damage over a 4 m drop. The sea and the map edges kill outright.
- **Round clock (12 min default).** Then **SUDDEN DEATH, "THE SCORCHED-EARTH CLAUSE":** the client shells the
  islands from the yacht and the storm surge rises 1 m every turn. Scheme options: everyone to 1 HP, a flood with
  no HP change, or a naval barrage turn (shells land at random each turn).
- **The match:** last company (or team) standing wins: the contract and the payout. Default is one long match
  (about 15-20 minutes, a LONG tile). A best of 3 with short rounds is a scheme option.

### 4.5 Diegetic information (owner rule: no screen text lines)
- **Turn clock:** a mechanical **detonator timer** clipped to the active unit's vest: its dial counts down and its
  beep speeds up for the last 5 s. The round clock is on the lighthouse clock face in the backdrop.
- **Wind:** a windsock on the airstrip pole at the top of the map, flags, drifting smoke from burning wrecks, sea
  spray. No arrows or numbers.
- **HP:** a number above each unit's head, in company colours (information on the object, like Worms; SmuckoDome
  already shows HP on towers this way).
- **Standings:** each company's **flag on a pole** in the backdrop. Its height is the company's share of the HP
  left, so flags sink as squads die. A company that's wiped out has its flag burn.
- **Whose turn:** the active unit's name tag glows and a searchlight from the backdrop follows them. In tag team,
  every active unit glows.
- **Weapon choice:** the **field locker** (RMB, or Y on a pad): your unit kicks open a weapons case and the
  weapons sit in its foam cut-outs as 3D models, with ammo as rounds or notches beside each one. Locked or empty
  slots are grey. No text list. (See open question 3.)

### 4.6 Controls (keyboard and mouse; pad in brackets)
- A/D walk (left stick). Space forward jump, Space twice backflip (A).
- **Aim with the mouse:** the angle from your unit to the cursor (right stick). **Hold LMB to charge power, release
  to fire** (RT), matching SmuckoDome's "hold to throw further". The power fill shows as your unit's arm winding
  back or the launcher's glow, plus an arc of a few dots just in front of the muzzle (scheme: no dots, or the full
  arc for a casual night).
- 1-5 sets a fuse, R flips bounce low/high (D-pad). RMB opens the locker (Y). E uses a utility (X).
- **Off turn:** pan and zoom the camera freely (mouse edge or drag, the right stick). Craft (section 8.1).

---

## 5. Terrain and destruction

### 5.1 The approach: a 2D density grid, drawn in 3D
- **The level is a 2D grid** of bytes in the x-y plane: 0.25 m cells. A 4-company map is about 180 m x 70 m,
  so 720 x 280 cells (about 200 KB). A second byte per cell is the **material**: soil and sand (normal), clay (soft),
  concrete or rock (needs twice the blast), **bedrock or armour plate (indestructible)** for schemes like Scavenger.
- **Blasts stamp the grid:** an explosion subtracts a circle (with a scorched rim drawn as a darker material ring).
  Jackhammers, cutting torches and steel plates add or subtract a shape. All stamps use integers, so every peer gets
  the same grid from the same stamp.
- **Drawing it:** the grid is split into chunks (16 x 16 m = 64 x 64 cells). Each chunk runs **marching squares**
  to make a contour, then builds a mesh: a filled front face, the contour **extruded backwards** (about 6 m deep)
  as the cut ground face, and a grass/jungle strip shader on upward-facing edges. Only the chunks a stamp touches are
  rebuilt. A GDScript marching-squares pass of one chunk is estimated at a few milliseconds, and a big blast touches
  2-4 chunks. Rebuilds are spread across frames if needed. If GDScript turns out too slow, this is the one place for
  a small GDExtension.
- **No physics colliders for the terrain.** Units, projectiles, crates and barrels all use **our own small 2D
  "ballistic body" physics** that reads the grid directly (sample the cells under and around the body). Worms-style
  physics is simple: walking with a step-up limit, falling, bouncing with friction, sliding. So we never rebuild a
  Jolt trimesh, and it's fast and close to deterministic.
- **Jolt is still used for show:** debris chunks, flying sandbags and splashes are client-only Jolt bodies against a
  cheap local collider, or just particles. They never affect play.
- **Physics props that matter** (fuel drums, ammo crates, a crashed jeep) are ballistic bodies too (circles or boxes
  on the grid), so they tumble, roll down slopes and can crush units (Revolution's physics objects, cheaply).

### 5.2 Server-authoritative crater sync
- The server sends **terrain events** in order on the reliable channel: `{seq, kind, x, y, r, material}`. Every
  peer applies them to its own grid and rebuilds the affected chunks.
- **A hash check:** after each turn settles, the server sends a hash of the grid (the `Seeded.layout_hash` idea, per
  chunk). A client whose hash differs asks for those chunks in full. It should never happen, but it heals.
- **Late joiners** get the level seed plus the compressed grid (run-length encoded, a few KB).

### 5.3 Why not player.gd and Jolt for units
player.gd is a 3D capsule tuned for free 3D movement, grabbing, slapping and the orbit camera. Here we need Worms
movement on a plane against a grid that changes every turn: a small step-up, a forward jump and backflip with fixed
arcs, slides on steep slopes, knockback that flies far and bounces. A Jolt capsule on a trimesh that's rebuilt
every blast would be the expensive, glitchy route. **The cost:** a new, small unit controller (about 300-400 lines).
The avatar model, looks, cosmetics and animations are reused.

### 5.4 Generated maps (procgen fits very well here)
Following `docs/designs/procgen.md`: the host picks a seed, every peer builds the same map from it, and **seed 0
is a hand-built classic map.** The generator:
1. **The land:** a 1D height profile (a few octaves of noise) plus 2D noise for caves and overhangs, cut into 2-4
   islands with gaps of sea between them. The seed and the scheme set the island count and how hilly it is.
2. **Stamps:** hand-made shapes are pressed into the grid at good spots: a concrete pillbox, a buried bunker
   corridor, a beached landing craft, a crashed cargo plane, a radar dish, a cave of stacked ammo crates.
3. **Theme packs** (the seed picks one, or the host does): **Volcanic Atoll** (default: black rock, jungle, a
   smoking crater), **The Rig** (an abandoned oil platform: steel decks that can't be destroyed, rusty walkways that
   can, a deep fall to the sea), **Frozen Port** (ice that's slippery, freezing water, container stacks), **Desert
   Canyon Dam** (sandstone, a dam you can breach to drown the low ground), **Drowned City** (the tops of sunken
   office towers as islands).
4. **Validate, then place.** Find standable spots (flat-ish surfaces with headroom), spread spawns out (minimum
   distance between enemies, not next to the sea, roughly the same height across companies), put mines and drums,
   check every company has about the same "exposure" (how many enemies can hit it with a straight shot). Reroll a
   part if it fails, and fall back to the classic map after N attempts. For 2-team games, a scheme option generates
   **half the map and mirrors it** (`Seeded.mirror_x`) for a perfectly fair map.

---

## 6. Movement and utilities

Starter items are in every company's locker at the start; crate items only come from supply drops. Counts are
defaults.

| Ours | Mechanic | Gag | Tag |
|---|---|---|---|
| Walk, forward jump, backflip | Step up 0.4 m, slide on steep slopes, fall damage over 4 m | Backflips are combat rolls; contractors land in a cool pose, mostly | built in |
| **Grappling Hook** (rope) | Fire a hook on a line at any surface, swing, reel in/out, let go and fire again while falling (up to 5 shots a turn); you can fire a weapon while hanging | The hook is "billed separately" | starter (5) |
| **Jump Pack** (jetpack) | Thrust in any direction, fuel for about 6 s, you can drop explosives while flying | Military surplus; it coughs smoke as fuel runs low | starter (1) |
| **Parachute** | Open mid-fall: slow fall, drifts with the wind, no fall damage | Packed by the lowest bidder (cosmetic patches) | starter (2) |
| **Steel Plate** (girder) | Place a 3 m plate anywhere near you, rotate it in 15° steps; doesn't end the turn | Stencilled "PROPERTY OF THE CLIENT" | starter (2) |
| **Helo Insertion** (teleport) | Click a spot in view: a helicopter swoops past on the backdrop, you fast-rope down there; doesn't end the turn | The pilot gives a thumbs-up and leaves fast | crate |
| **Rappel Line** (bungee) | Toggle on: a fall turns into a bounce at the line's length, then you hang there | Clipped to your belt, badly | crate |
| **Low-G Boots** (low gravity) | Low gravity for your unit this turn: big jumps, long falls | Experimental; R&D wanted "field data" | crate |
| **Combat Stims** (fast walk) | Double walk speed and jump height this turn | Your unit twitches for the rest of the turn | crate |
| **Laser Sight** | Draws a red line for guns and the first 10 m of launched shots | | crate |
| **Flak Vest** | The next 30 damage this unit takes is soaked up | "Rated for most things" | crate |
| **Squad Select** (select unit) | Pick which of your units plays this turn | The chosen one sighs | starter (2) |
| **Recon Drone** (crate spy) | See what's in every supply drop on the map, for the rest of the round | A hobby quadcopter with a camera taped on | crate |
| **Supply Run** (crate shower) | 6 supply drops fall near you | The client "values your partnership" | crate |
| **Hollow Points** (double damage) | Your next shot does double damage | | crate |
| **Overtime** (double turn time) | +30 s on the clock | Time-and-a-half | crate |
| **Dig In** (freeze) | Your whole company can't be hurt until your next turn, but you skip this one | Everyone in a foxhole with helmets over their faces | crate |
| **Hold Position** (skip turn) | End your turn | Someone lights a cigarette | starter (inf) |
| **White Flag** (surrender) | Your company gives up (in teams, a teammate inherits your units) | A white flag, then a resignation letter | starter |

---

## 7. The arsenal (68 items)

Tags: **S** = starter (in every locker from turn 1, possibly locked for the first N turns), **C** = crate only,
**R** = super-rare (low crate odds, usually one per match). Real weapon types use generic, descriptive names. Damage
is the maximum at the centre of the blast; radii are in metres. All numbers are first guesses for the bots' tuning labs.

### 7.1 Launched (wind, charge power)
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Rocket Launcher** | Backblast warning ignored, as always | The bread-and-butter launched shot: wind, 45 dmg, 2.5 m. Its **backblast** shoves anyone 2 m behind you (watch your teammates) | S |
| **Homing Missile** | A lock-on tone, then optimism | Click a target spot; fire; after 1 s it turns towards the spot with limited turning, so terrain can block it | C |
| **Field Mortar** | "Hang it!" | No charge: pick an angle, 3 rounds land in a spread round where the arc points, wind affects them, 30 dmg each | S |
| **Recoilless Rifle** | Loud enough to need a hearing claim | A fast, flat shot, wind barely moves it, 35 dmg, big knockback | C |
| **Cluster Rocket** | Area denial, in the brochure | At the top of its arc it splits into 6 bomblets that scatter and go off on contact (15 each) | C |
| **Rocket Pod** | Six for the price of five | 6 small rockets fired fast, each wobbling, 15 dmg each | C |
| **Thermobaric Rocket** | "Technically legal" | A big fireball that first **sucks** nearby units in, then blasts them out, 50 dmg, 3.5 m | C |
| **Bunker Buster** | It's in the name | **Drills through** up to 8 m of terrain, then explodes, 50 dmg | C |
| **Grenade Launcher** | The thunk is the best sound in war | A 40 mm shell that bounces once and explodes on the second hit, 35 dmg | S |
| **Gas Shell** | HR has been informed | On impact a cloud of gas (poison, 5 dmg a turn until a medkit), drifts with the wind | C |

### 7.2 Thrown with a fuse (no wind; 1-5 s fuse, low/high bounce)
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Frag Grenade** | Pin goes in your teeth, for style | The basic fused throw, 50 dmg, 2.5 m | S |
| **Cluster Grenade** | | Explodes, then scatters 5 bomblets (20 dmg each) | S |
| **Concussion Grenade** | Hurts less, embarrasses more | Almost no damage (5), huge knockback: the push-into-the-sea grenade | S |
| **Incendiary Grenade** | Legal says it's fine | Explodes into burning gel: fire on the ground for 3 turns, spreads downhill | C |
| **Molotov Cocktail** | The bottle was half full; somebody drank that half | Breaks on impact (no fuse), a pool of fire | C |
| **Sticky Grenade** | | Sticks to the first thing it touches (terrain or a unit), then the fuse runs | C |
| **Cryo Grenade** | Lab prototype, unpaid intern tested | Freezes the ground in 3 m: slippery ice for 2 turns, units on it slide | C |
| **Surplus Grenade** | Stamped 1962. Probably fine | Thrown; it goes off at a random moment 1-8 s later, or is a dud that goes off when anything touches it later | C |
| **Jumping Mine** | A grenade that waits | On landing it buries itself and becomes a mine that pops 1 m up and bursts when an enemy comes near | C |
| **Pocket Nuke** | The smallest yield on the market, still too big | Thrown, a fixed 4 s fuse, a slow-motion flash: 100 dmg, 7 m, a little mushroom cloud, and a fallout zone that poisons for 2 turns | R |

### 7.3 Placed and timed
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Satchel Charge** | "Fire in the hole!" | Drop it, 5 s fuse, 75 dmg, 3.5 m. You get 5 s retreat after placing | S |
| **Land Mine** | | Place it; arms after 1 s, triggers when a unit is within 1.5 m, 50 dmg. The map has some too. A dud chance (scheme) | S |
| **Remote C4** | | Place it, then set it off with E any time later this round, **even on someone else's turn** | C |
| **Directional Mine** | "Front toward enemy", for once | Place it facing a way: when a unit crosses its tripwire it fires a cone of steel balls that way (40 dmg) | C |
| **Sentry Gun** | Bought on subscription | Place it: during enemy turns it fires 3 bursts at the first enemy that moves in its range (10 each), then it's spent. Can be shot | C |
| **Barbed Wire** | | Lays 4 m of wire: units walking through take 10 dmg and stop; walkers (7.4) get stuck in it | C |
| **Fuel Drum** | | Place a drum (section 9) where you like | C |

### 7.4 Walking and guided
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Tracked Demo Charge** | A remote-control mini tank, an old idea that works | Drives forward, climbs 1 m walls, turns at bigger ones; fire again to blow it (45 dmg) or 8 s | S |
| **Wall Crawler** | Magnetic tracks | Crawls along any surface, **including walls and ceilings**; explodes on a unit or after 10 s | C |
| **FPV Drone** | Bought online, assembled in the field | After launch you **steer it** for 6 s; it hits for 50; terrain contact ends it | C |
| **Drone Swarm** | 5 drones, 1 shared brain cell | 5 small drones fly out and each dives at the nearest enemy (20 each); they can hit each other | C |
| **Barrel Bomb** | Crude, cheap, effective | A drum of explosives rolls with gravity, speeds up downhill, bounces off units, explodes when it stops or hits hard (60 dmg) | C |
| **The New Guy** | First day. Nobody learned his name | A rookie in a vest of explosives walks off in a random direction, trips, changes direction, hugs the first person he meets and explodes (75 dmg). You can't steer him | C |
| **Cruise Missile** | Pricier than everyone's salary combined | Launch it, then **fly it** for 6 s; a big boom (70 dmg, 4 m) | R |

### 7.5 Guns (hitscan, line of sight, no wind)
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Combat Shotgun** | | 2 shots a turn (walk between them), 25 dmg each, knockback | S |
| **SMG** | Spray and pray | A burst of 10 rounds, each 5 dmg and a small push; digs tiny holes | S |
| **Sniper Rifle** | One shot, then complain about the wind anyway | Perfectly straight, 35 dmg, knockback in the aim direction, aim zoom | C |
| **Sidearm** | The CEO's gold-plated one | 6 shots, 8 dmg each; aim between shots | C |
| **Minigun** | Rented by the minute | A long stream for 3 s, 3 dmg a round and a **huge push** | C |
| **Flamethrower** | | A short cone of fire for 2 s that lights the ground | C |
| **Riot Water Cannon** | Crowd control, re-purposed | A stream for 3 s that **pushes** units and props (no damage), puts out fires | C |
| **Taser** | | A 4 m dart: 20 dmg and the target is stunned (if it's that unit's next go, it's skipped) | C |

### 7.6 Melee (next to you)
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Rifle Butt** | | A small push, 5 dmg. Its whole point: nudging someone into the sea humiliates them | S |
| **Knuckle Uppercut** | | Launches the target straight up, 30 dmg | S |
| **Entrenching Shovel** | Digs holes, fills them | A big swing that launches at your aim angle, 30 dmg; the classic sea knock | S |
| **Sledgehammer** | Breaching, broadly | Smash down: a shockwave that pushes everyone in 3 m and caves in the ground under you, 25 dmg | C |
| **Bayonet Charge** | | Dash 6 m forward and hit the first enemy: 35 dmg and big knockback | C |
| **Last Stand** | "Tell my wife... actually, don't" | Pull every pin: 80 dmg to everyone near you, **your unit dies** | C |

### 7.7 Strikes from above (click a spot; wind moves bombs)
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Airstrike** | A jet in the backdrop, no-one says thanks | 5 bombs in a line from left or right, 30 dmg each | C |
| **Napalm Strike** | | A line of burning gel and fire on the ground | C |
| **Artillery Barrage** | Dial-a-shell | You pop a coloured smoke flare this turn; **at the start of your next turn** 8 shells land around it (25 each). Everyone can see the smoke and run | C |
| **Gunship Strafe** | | A gunship pass rakes a line with cannon fire: many small hits and pushes, digs a trench | C |
| **Mine Drop** | | A plane scatters 5 mines along a line, armed on landing | C |
| **Carpet Bombing** | Overkill, invoiced | A long line of 12 bombs across most of the map | R |
| **Supply Drop Crush** | Delivered with care | A pallet of supplies falls on a spot: 40 crush, and the pallet is a crate anyone can open | C |

### 7.8 Terrain tools
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Jackhammer** | | Dig straight down 3 m, ends the turn | S |
| **Cutting Torch** | | Tunnel sideways or at 45° for 4 s, ends the turn | S |
| **Sandbags** | | Stack a 2 m wall of sandbags in front of you (soft cover, about one rocket's worth) | S |
| **Bridge Kit** | Assembly instructions in another language | Lays 3 plates out from your feet in your aim direction, one after another | C |
| **Bunker Kit** | | Pours a small concrete dome around your unit (twice as hard to destroy) | C |

### 7.9 Specials (absurd, destructive, ours)
| Ours | Gag | Mechanic | Tag |
|---|---|---|---|
| **Kinetic Rod** | A tungsten pole dropped from orbit; no explosives, just physics | Click a spot: a rod comes straight down through **everything** to the sea, then a big blast at the impact column (80 dmg) | R |
| **Dam Breach** | Somebody left the upstream dam on the map | The sea rises 3 m at once and a wave sweeps across the map, pushing everyone one way | R |
| **Earthquake Bomb** | A huge bomb dropped deep | The map shakes: every unit and prop is thrown sideways, loose things fall into the sea, overhangs collapse | R |
| **Runaway Tank** | Autopilot, outsourced | An unmanned tank drops in on a parachute and drives across the map, firing its cannon at random every 2 s, until it's destroyed or drives into the sea | R |
| **Hostile Audit** | The accountants arrive by helicopter | Hand a dossier to a unit next to you: its **HP is halved** | C |
| **Golden Parachute** | Everyone has a price | Pay off one enemy unit with 50 HP or less: it **switches to your company** | R |
| **Arbitration** | Lawyers settle it | Every team's total HP is evened out across all teams | R |
| **Shark Bait** | The client's yacht keeps pets | 3 sharks leap from the sea and drag in anyone standing within 3 m of the water | R |

---

## 8. Crafting, vehicles, buildings, mounted guns

### 8.1 Crafting: yes, small, in phase 2
The off-turn engagement is worth it for 12-player matches. **Our version: the Armourer's Bench.** Supply drops
sometimes hold **salvage** (a battery, thermite, a spring, scrap, a scope). Off turn, your camera can go to **your
company's armoury tent**, a small 3D room beside the map, where you click world buttons on the bench to combine a
weapon and salvage into an upgraded version. Each recipe is two ingredients:
- Rocket Launcher + thermite = **Incendiary Rocket** (sets fire).
- Frag Grenade + scrap = **Shrapnel Bomb** (bigger, scatters fragments).
- Tracked Demo Charge + battery = **Shock Crawler** (stuns).
- FPV Drone + battery = **Long-Range FPV** (10 s of flight).
- Land Mine + spring = **Jumping Mine**.
- Sniper Rifle + scope = **AP Sniper** (goes through the first unit into the second).
- Scrapping a weapon gives back 1 salvage.

Phase 3 option, after Worms 4 Mayhem's weapon factory: a "build your own" shell from a casing, a payload and a
trigger. Fun to tinker with, hard to balance, so not before the rest is solid.

### 8.2 Mounted guns: yes, phase 2
Cheap to build: a fixed emplacement with an angle range and its own weapon, which can be destroyed. The map generator
places 0-2. A **heavy machine gun nest**, a **sniper tower**, a **mortar pit**, a **flamethrower bunker** and a
**flak gun** (it fires at airstrikes and drones in its range and can shoot some down: counterplay for strikes). You
walk up and click its world button.

### 8.3 Vehicles: phase 3, maybe two
W.M.D's vehicles are fun but each is a little mode of its own. Ours: a **light tank** (drives over bumps, cannon
plus coax gun, heavy armour) and an **attack helicopter** (flies, rockets, low armour, the flak gun's natural prey).
Each needs its own bot logic, so not before phase 3.

### 8.4 Buildings: no (instead, cutaway bunkers)
IGN's complaint about W.M.D (you couldn't tell which buildings you could enter) would be worse for us. Our terrain is
already the cover: tunnels, overhangs. If we want buildings: a **cutaway bunker** whose back wall is solid, whose
front wall fades while a unit is inside, and whose door is a world button. Not before phase 3.

### 8.5 Classes: a scheme option in phase 2 (from Revolution)
A company's contractors can get roles (your avatar is always the CEO):

| Role | Like | What's different |
|---|---|---|
| CEO (you) | Soldier | Normal |
| Recon | Scout | Small, fast, jumps far, takes 20% more knockback |
| Gunner | Heavy | Slow, barely moved by knockback, his melee hits twice as far |
| Medic | Scientist | While the Medic is alive the company heals 5 HP a turn; weak in a fight |

---

## 9. Crates, mines, barrels, wind, water

- **Supply drops** fall at the start of a turn (default 40% chance) under a parachute, drifting with the wind. A
  **weapons crate**, a **medkit** (+25 HP, cures poison; "the dental plan"), a **utility crate**, a **salvage crate**
  (crafting, phase 2). A crate can be shot to blow it up. Some are booby-trapped (scheme). You walk into one to take
  it, which is fine here: it's a pickup, not a pad.
- **Land mines** are scattered by the generator (8 default), 10% duds (scheme).
- **Barrels and props** (ballistic bodies): **fuel drum** (explodes, 50 dmg, lights fire), **gas cylinder** (shoots
  off like a rocket when it's hit), **ammo crate** (pops off in a chain of small blasts). All roll and can crush.
- **Wind:** a new value each turn (scheme: none / light / strong / gusting mid-shot). It affects launched shots,
  strikes, parachutes, gas clouds and supply drops. Shown by the windsock, flags, smoke and spray.
- **The sea:** dark, choppy water with an oil slick and the odd shark fin. Touching it kills (a big splash; a fin
  circles once). It rises in sudden death. It stays a flat plane until phase 3 (Revolution-style water that runs into
  craters is a phase 3 option, and the Dam Breach map is where it'd shine).
- **Fire and poison:** fire burns on the ground for a few turns and spreads downhill; poison (gas) does 5 dmg a turn
  until the unit takes a medkit.

---

## 10. Schemes and options, chosen in the yard

One button chooses a whole tested rule set (the Armageddon lesson). Custom tweaks are host-only.

**Where:** a **contract board** in the lobby yard next to the vote area: a field table with mission dossiers laid
out on it. Each dossier is a scheme; its world button "SIGN" makes it the current one, and LEDs on the table show the
choice for everyone. The host's tweak buttons sit along the edge: turn time, HP, squad size, crates, sudden death, map
theme, mirrored map. The vote-card default and the pregame MAP VOTE row work as for other modes.

| Scheme | What it is | From |
|---|---|---|
| **Standard Contract** (default) | Everything as above | the W.M.D default |
| **Rockets & Frags** | Only the Rocket Launcher, Frag Grenade, Entrenching Shovel and Steel Plate; units can't walk | BnG |
| **Scavenger** | Start with only the Grappling Hook and the Rifle Butt; the map is indestructible; lots of supply drops | Shopper |
| **Fortress** | Each company gets its own island and a concrete bunker; no crossing (a player-only wall over the sea) | Forts |
| **Blitz** | 10-second turns, 60 HP, sudden death at 5 minutes | Elite and the "very short turn" schemes |
| **Free Fire** (phase 3) | Real time: everyone moves and fires at once, cooldowns, respawns, a timed score | Rumble |
| **Hook Run** (phase 3) | No weapons; grapple from start to finish on a generated course, best time | rope races |

---

## 11. Bots

Every mode needs playable bots, and artillery bots are well understood.

- **Choosing a shot:** for each enemy unit in range, for each candidate weapon, **simulate** the shot with the
  real 2D integrator (wind included) against the grid: angles in 2° steps over the useful range, power in 5%
  steps, fuses 1-5 for grenades. Score each landing: expected damage to enemies, plus a bonus for knocking someone
  into the sea, minus damage to friends and self. Hitscan guns: line-of-sight check only. Melee: is a target
  adjacent? Strikes: the best line over clustered enemies. This is a few thousand cheap simulations: spread them over
  frames on the server (a budget of about 5 ms a frame).
- **Skill levels:** add aim error (angle and power noise), and pick from the top N shots instead of the best.
  "Rookie" bots sometimes wildly overshoot. Bots also take 2-4 s to "think", so they feel human.
- **Movement:** the generator's standable-surface data gives a walk graph (walk edges, jump and backflip edges).
  Bots walk to a better spot to shoot from (higher ground, or line of sight for the shotgun) if no good shot exists
  where they stand. Then they **retreat** to the best reachable safe spot (away from the sea, behind cover, away
  from their own fuse).
- **Utilities:** the steel plate and the parachute in MVP (bridge a gap, survive a fall). Then the helo insertion
  (teleport to the best scored spot), the jump pack (simulated jumps to a target), supply drops as goals. The
  grappling hook is the hardest: sample hook shots and simulate the swing, for "hard" bots only, phase 3.
- **Tag team:** each bot on the team picks its shot separately, and the team's bots avoid targeting the same unit
  twice.
- **Labs:** a sweep of bots vs bots on 50 seeds checks match length, that someone always wins, and that no seed
  starts a company under water or boxed in.

---

## 12. Netcode

Turn-based makes this easy, but there are real issues:
- **The active player's input:** the client sends its moves, aim and the charge as usual; the server moves the
  unit and sends snapshots. The active client predicts its own unit for snappy walking (the grid physics is cheap
  enough to run on both sides).
- **Shots:** the server sends one **launch event** (weapon, start, velocity, fuse, wind, server tick). Every
  client simulates the projectile itself on the same fixed-step integrator, so it's smooth with no snapshot
  jitter. The server is the authority for **impact events** (where, crater, damage, knockback). A client snaps its
  copy to the server's impact if they differ.
- **Steered things** (FPV drone, cruise missile): these send input like a vehicle and are server-moved with
  snapshots, so the pilot feels about one round trip of lag. Fine on a LAN or a friends' server; a little client
  prediction for the pilot if needed.
- **Remote C4 off turn:** a button press from a non-active player during someone else's turn. The server orders it
  like any other event, so it's fair, but the settle logic has to accept blasts from outside the active company.
- **Terrain:** ordered stamp events, plus the per-turn hash check (section 5.2).
- **Tag team:** several active players at once is just several input streams, as in any other SmuckoDome mode.
- **Late joiners:** seed + compressed grid + unit states. They join as spectators until the next match (or take
  over a bot's company in team play).
- **A disconnect:** the company turns into a bot.
- **Bandwidth is tiny:** usually one moving unit and one projectile.
- **Not on the network:** debris, splashes, smoke.

---

## 13. Scope and phasing

### MVP: fun in about 1-2 weeks of agent work (about 10 agent-days)
- **Terrain:** grid, marching-squares chunks, crater stamps and sync, the hash check; **one generator** (Volcanic
  Atoll) plus seed 0 (a hand-built classic map).
- **Units:** the grid-physics controller (walk, jump, backflip, falls, knockback, drowning), avatars with name tags
  and HP numbers.
- **Turns:** classic and **tag team** (so 12 players work from day one), the retreat time, settling, the round
  clock, sudden death (the surge).
- **Camera, controls, wind, the sea**, the detonator timer, the flagpole standings, the field locker.
- **Supply drops** (weapon, medkit, utility), land mines, fuel drums.
- **16 weapons:** Rocket Launcher, Homing Missile, Field Mortar, Grenade Launcher, Frag Grenade, Cluster Grenade,
  Concussion Grenade, Satchel Charge, Land Mine, Tracked Demo Charge, Combat Shotgun, SMG, Rifle Butt, Entrenching
  Shovel, Airstrike, plus one special: the **Pocket Nuke** (so there's a big moment in every match).
- **8 utilities:** Grappling Hook, Jump Pack, Parachute, Steel Plate, Helo Insertion, Squad Select, Hold Position,
  White Flag.
- **Bots:** shot search with wind and skill levels, walking, retreat, steel plate and parachute.
- **Labs:** crater determinism (same events, same hash on 2 peers), every weapon's damage and knockback table, a
  grappling test, turn and settle edges, 1v1 / 4-FFA / 6v6 tag-team bot matches, the 50-seed sweep.

### Phase 2: about 1-1.5 weeks
- About 25 more weapons (the rest of the C tags in 7.1-7.8), fire and poison status.
- The Armourer's Bench (crafting), mounted guns, classes.
- The contract board and its schemes: Rockets & Frags, Scavenger, Fortress, Blitz.
- Two more map themes (The Rig, Frozen Port), and the mirrored map option.
- Bots use the helo insertion, jump pack and supply drops.

### Phase 3: about 2 weeks
- The rest of the specials (7.9), the steered weapons (FPV, Cruise Missile).
- The vehicles (tank, helicopter), cutaway bunkers.
- Dynamic water (a cellular water sim on the grid) with the Desert Canyon Dam map.
- Free Fire (real time) and Hook Run.
- Grappling bots, more themes (Drowned City), the GunBound delay-order option, maybe the "build your own" shell.

---

## 14. Open questions for the owner

1. **Setting:** HOSTILE TAKEOVER (rival mercenary companies, you as the CEO leading generated contractors in your
   colours)? Or THE COUP or SCORCHED ISLES (section 2)?
2. **Camera:** OK to leave the orbit camera behind for a side-on 2.5D view? That's the core recommendation.
3. **The weapon picker:** is a 3D "field locker" (weapons as models in a case, no text list) diegetic enough for you?
4. **12 players:** do you like tag team (everyone on a team acts at once on its turn), or would you rather keep
   strict one-at-a-time turns and cap the mode at about 6?
5. **Length:** one long match (about 15-20 minutes) or a best of 3 of shorter rounds?

---

## 15. Sources
- Worms W.M.D: [Wikipedia](https://en.wikipedia.org/wiki/Worms_W.M.D), [Team17](https://www.team17.com/games/worms-w-m-d/),
  [Steam page](https://store.steampowered.com/app/327030/Worms_WMD/), [Worms Wiki (Fandom)](https://worms.fandom.com/wiki/Worms_W.M.D),
  [GameSpot review](https://gamespot.com/reviews/worms-wmd-review/1900-6416517/).
- Scheme settings (turn/retreat time, sudden death types, crate odds): [Worms Knowledge Base: Scheme](https://worms2d.info/Scheme),
  [Sudden Death](https://worms2d.info/Sudden_Death), [Game scheme file](https://worms2d.info/WSC), [Elite](https://worms2d.info/Elite),
  [Shopper](https://worms2d.info/Shopa), [Bungee Race](https://worms2d.info/Bungee_Race), [lee-mon Armageddon overview](https://lee-mon.neocities.org/worms-armageddon).
- Worms Armageddon Anniversary Edition: [Team17](https://www.team17.com/news/announcing-worms-armageddon-anniversary-edition),
  [Gematsu](https://www.gematsu.com/2024/08/worms-armageddon-anniversary-edition-announced-for-ps5-xbox-series-ps4-xbox-one-and-switch).
- Worms 3D / Ultimate Mayhem: [Wikipedia](https://en.wikipedia.org/wiki/Worms_3D), [Hardcore Gaming 101](https://www.hardcoregaming101.net/worms-3d/),
  [Kikizo](https://games.kikizo.com/reviews/ps2/worms3d.asp), [Destructoid (Ultimate Mayhem)](https://www.destructoid.com/reviews/review-worms-ultimate-mayhem/),
  [Team17 softography](https://dream17.abime.net/softography.php?id=45).
- Worms Revolution: [Wikipedia](https://en.wikipedia.org/wiki/Worms_Revolution), [God is a Geek: dynamic water and physics](https://www.godisageek.com/2012/05/worms-revolution-feature-dynamic-water-physics).
- Clan Wars / Battlegrounds: [Wikipedia](https://en.wikipedia.com/wiki/Worms_Clan_Wars), [Hardcore Gaming 101](https://www.hardcoregaming101.net/worms-clan-wars-worms-battlegrounds/),
  [PlayStation Blog](https://blog.eu.playstation.com/2014/05/19/worms-battlegrounds-takes-fight-ps4-month/).
- Worms Rumble: [Team17 FAQ](https://www.team17.com/news/worms-rumble-faq), [Nintendo Life review](https://www.nintendolife.com/reviews/switch-eshop/worms_rumble),
  [NME review](https://www.nme.com/reviews/worms-rumble-review-fun-90s-nostalgia-2834747), [Screen Rant review](https://screenrant.com/worms-rumble-game-review/).
- GunBound: [official gameplay guide](https://gunbound.gnjoy.asia/guides/gameplay/EN), [battle items](https://gunbound.gnjoy.asia/guides/battle-item/EN).
- ShellShock Live: [Wikipedia](https://en.wikipedia.org/wiki/ShellShock_Live), [Steam](https://store.steampowered.com/app/326460/ShellShock_Live/),
  [weapons wiki](https://shellshock-live-archive.fandom.com/wiki/Weapons?oldid=3933). Artillery genre overview: [Wikipedia](https://en.wikipedia.org/wiki/Artillery_game).
- Some W.M.D details (the full weapon list, exact default timers) come from general knowledge of the series, since
  the Fandom wiki was not reachable for this write-up. Check them in game before tuning against them.
- In repo: `docs/designs/procgen.md` (the seed pattern), `docs/designs/art_direction.md`, DESIGN.md "World buttons" and
  Neighbor Siege (an existing artillery-ish mode), `scripts/procgen/`.
